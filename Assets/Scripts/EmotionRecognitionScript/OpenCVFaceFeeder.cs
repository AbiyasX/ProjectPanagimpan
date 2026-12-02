using UnityEngine;
using UnityEngine.UI;
using OpenCVForUnity.CoreModule;
using OpenCVForUnity.ImgprocModule;
using OpenCVForUnity.ObjdetectModule;
using OpenCVForUnity.UnityUtils;

public class OpenCVFaceFeeder : MonoBehaviour
{
    public FERController fer;
    public RawImage display;
    [Tooltip("Seconds between emotion reads.")]
    public float readInterval = 0.2f;
    public bool useFrontCamera = true;
    public bool showFaceBox = true;
    public bool showEmotionLabel = false;

    [Header("Performance")]
    [Tooltip("Camera resolution asked for. Lower = faster (the phone may pick the closest it supports).")]
    public int requestedWidth = 640;
    public int requestedHeight = 480;
    public int requestedFPS = 30;

    [Tooltip("Seconds between face searches. In between, the last found face is reused. 0.1 = 10 searches a second.")]
    public float detectInterval = 0.1f;

    [Range(0.25f, 1f), Tooltip("Searches for faces on a smaller copy of the picture. 0.5 = half size = about 4x faster.")]
    public float detectScale = 0.5f;

    [Tooltip("Faces smaller than this (camera pixels) are ignored.")]
    public int minFaceSize = 80;

    [Tooltip("Size of the face picture given to the emotion reader (square, pixels). Keep it at 224: that's what the emotion model uses. Smaller makes the face blurry and the guesses wrong. 0 = full face crop (old behaviour).")]
    public int emotionInputSize = 224;

    [Tooltip("Forget the face if it hasn't been found for this many seconds.")]
    public float faceLostAfter = 0.5f;

    [Tooltip("Keep the phone camera open (paused) between turns, so it shows instantly next time instead of starting up again. Uses a bit more battery, and the camera light may stay on.")]
    public bool keepCameraReady = false;

    WebCamTexture webcam;
    Mat camMat, rgbaMat, grayMat, smallGray, faceSmall;
    MatOfRect facesFound;
    Texture2D displayTex, faceTex;

    // Loaded once and kept, so opening the camera again doesn't reload the file (that caused a hitch)
    static CascadeClassifier sharedCascade;

    float lastRead, lastDetect, lastSeen;
    bool hasFace;
    OpenCVForUnity.CoreModule.Rect faceRect;
    string lastLabel = "";
    bool isFrontFacing;
    Vector2 lastFitSize;

    static readonly Scalar BoxColor = new Scalar(0, 200, 0, 255);

    void OnEnable()
    {
        LoadCascade();
        hasFace = false;
        lastLabel = "";
        lastDetect = lastRead = -999f;

        // Camera kept open from last time: just resume it (no start-up wait)
        if (webcam != null)
        {
            webcam.Play();
            return;
        }

        string camName = null;
        isFrontFacing = false;
        foreach (WebCamDevice device in WebCamTexture.devices)
        {
            if (device.isFrontFacing == useFrontCamera)
            {
                camName = device.name;
                isFrontFacing = device.isFrontFacing;
                break;
            }
        }
        if (camName == null)
            Debug.LogWarning("Requested camera not found - using the default camera");

        webcam = camName != null
            ? new WebCamTexture(camName, requestedWidth, requestedHeight, requestedFPS)
            : new WebCamTexture(requestedWidth, requestedHeight, requestedFPS);
        webcam.Play();
    }

    static void LoadCascade()
    {
        if (sharedCascade != null && !sharedCascade.empty()) return;

        sharedCascade = new CascadeClassifier();
        sharedCascade.load(Utils.getFilePath("haarcascade_frontalface_alt.xml"));
        if (sharedCascade.empty())
            Debug.LogError("Cascade not found - put haarcascade_frontalface_alt.xml in Assets/StreamingAssets/");
    }

    void Update()
    {
        if (webcam == null || !webcam.isPlaying || !webcam.didUpdateThisFrame || webcam.width < 100) return;

        EnsureMats();

        // flip=true converts Unity's bottom-up pixels to a top-down Mat; skip it if the camera is already vertically mirrored
        Utils.webCamTextureToMat(webcam, camMat, !webcam.videoVerticallyMirrored);
        RotateUpright(camMat, rgbaMat, webcam.videoRotationAngle);
        if (isFrontFacing) Core.flip(rgbaMat, rgbaMat, 1); // mirror like a selfie

        float now = Time.unscaledTime;

        // ---- Find the face: not every frame, and on a smaller picture ----
        if (now - lastDetect >= detectInterval)
        {
            lastDetect = now;
            DetectFace(now);
        }
        if (hasFace && now - lastSeen > faceLostAfter)
            hasFace = false;

        if (hasFace)
        {
            // ---- Read the emotion every readInterval seconds ----
            if (fer != null && now - lastRead >= readInterval)
            {
                lastRead = now;
                ReadEmotion();
            }

            if (showFaceBox)
                Imgproc.rectangle(rgbaMat, new Point(faceRect.x, faceRect.y),
                                  new Point(faceRect.x + faceRect.width, faceRect.y + faceRect.height), BoxColor, 2);

            if (showEmotionLabel)
                Imgproc.putText(rgbaMat, lastLabel, new Point(faceRect.x, faceRect.y - 10),
                                Imgproc.FONT_HERSHEY_SIMPLEX, 0.8, BoxColor, 2);
        }
        else lastLabel = "";

        // ---- Show the picture ----
        if (display != null)
        {
            if (displayTex == null || displayTex.width != rgbaMat.cols() || displayTex.height != rgbaMat.rows())
            {
                if (displayTex != null) Destroy(displayTex);
                displayTex = new Texture2D(rgbaMat.cols(), rgbaMat.rows(), TextureFormat.RGBA32, false);
                display.texture = displayTex;
                lastFitSize = Vector2.zero; // force a re-fit
            }
            Utils.matToTexture2D(rgbaMat, displayTex);

            // Only recalculate the crop when the box size actually changes
            Vector2 boxSize = display.rectTransform.rect.size;
            if (boxSize != lastFitSize)
            {
                lastFitSize = boxSize;
                FitToDisplay();
            }
        }
    }

    void EnsureMats()
    {
        if (camMat == null || camMat.cols() != webcam.width || camMat.rows() != webcam.height)
        {
            camMat?.Dispose();
            camMat = new Mat(webcam.height, webcam.width, CvType.CV_8UC4);
        }
        if (rgbaMat == null)
        {
            rgbaMat = new Mat();
            grayMat = new Mat();
            smallGray = new Mat();
            faceSmall = new Mat();
            facesFound = new MatOfRect();
        }
    }

    void DetectFace(float now)
    {
        if (sharedCascade == null || sharedCascade.empty()) return;

        Imgproc.cvtColor(rgbaMat, grayMat, Imgproc.COLOR_RGBA2GRAY);

        float scale = Mathf.Clamp(detectScale, 0.25f, 1f);
        if (scale < 0.999f)
            Imgproc.resize(grayMat, smallGray, new Size(), scale, scale, Imgproc.INTER_LINEAR);
        else
            grayMat.copyTo(smallGray);

        Imgproc.equalizeHist(smallGray, smallGray);

        int minSize = Mathf.Max(20, Mathf.RoundToInt(minFaceSize * scale));
        sharedCascade.detectMultiScale(smallGray, facesFound, 1.2, 4, 0, new Size(minSize, minSize), new Size());
        OpenCVForUnity.CoreModule.Rect[] faces = facesFound.toArray();
        if (faces.Length == 0) return;

        // Biggest face, scaled back up to the full picture
        OpenCVForUnity.CoreModule.Rect best = faces[0];
        foreach (var f in faces) if (f.width * f.height > best.width * best.height) best = f;

        int x = Mathf.RoundToInt(best.x / scale);
        int y = Mathf.RoundToInt(best.y / scale);
        int w = Mathf.RoundToInt(best.width / scale);
        int h = Mathf.RoundToInt(best.height / scale);

        // Keep it inside the picture
        x = Mathf.Clamp(x, 0, rgbaMat.cols() - 1);
        y = Mathf.Clamp(y, 0, rgbaMat.rows() - 1);
        w = Mathf.Clamp(w, 1, rgbaMat.cols() - x);
        h = Mathf.Clamp(h, 1, rgbaMat.rows() - y);

        faceRect = new OpenCVForUnity.CoreModule.Rect(x, y, w, h);
        hasFace = true;
        lastSeen = now;
    }

    void ReadEmotion()
    {
        using (Mat faceMat = new Mat(rgbaMat, faceRect))
        {
            Mat source = faceMat;
            int texW = faceRect.width, texH = faceRect.height;

            // A small fixed size is much cheaper to copy and read, and avoids making a new texture every time
            if (emotionInputSize > 0)
            {
                Imgproc.resize(faceMat, faceSmall, new Size(emotionInputSize, emotionInputSize), 0, 0, Imgproc.INTER_LINEAR);
                source = faceSmall;
                texW = texH = emotionInputSize;
            }

            if (faceTex == null || faceTex.width != texW || faceTex.height != texH)
            {
                if (faceTex != null) Destroy(faceTex); // the old code never freed these (memory leak)
                faceTex = new Texture2D(texW, texH, TextureFormat.RGBA32, false);
            }

            Utils.matToTexture2D(source, faceTex);
            var (emotion, conf) = fer.PredictEmotion(faceTex);
            if (showEmotionLabel) lastLabel = $"{emotion} {conf * 100:F0}%";
        }
    }

    void OnDisable()
    {
        if (webcam != null)
        {
            if (keepCameraReady)
            {
                webcam.Pause(); // stays open, resumes instantly next time
            }
            else
            {
                webcam.Stop();
                Destroy(webcam);
                webcam = null;
            }
        }

        camMat?.Dispose(); camMat = null;
        rgbaMat?.Dispose(); rgbaMat = null;
        grayMat?.Dispose(); grayMat = null;
        smallGray?.Dispose(); smallGray = null;
        faceSmall?.Dispose(); faceSmall = null;
        facesFound?.Dispose(); facesFound = null;

        if (faceTex != null) Destroy(faceTex);
        if (displayTex != null) Destroy(displayTex);
        faceTex = null;
        displayTex = null;

        hasFace = false;
        lastLabel = "";
        lastFitSize = Vector2.zero;
    }

    void OnDestroy()
    {
        if (webcam != null)
        {
            webcam.Stop();
            Destroy(webcam);
            webcam = null;
        }
    }

    // Crop the camera image to the RawImage's shape so it isn't stretched or squashed
    void FitToDisplay()
    {
        Vector2 size = display.rectTransform.rect.size;
        if (size.x <= 0 || size.y <= 0 || displayTex == null) return;

        float boxAspect = size.x / size.y;
        float texAspect = (float)displayTex.width / displayTex.height;
        if (texAspect > boxAspect)
        {
            float w = boxAspect / texAspect;
            display.uvRect = new UnityEngine.Rect((1 - w) / 2, 0, w, 1);
        }
        else
        {
            float h = texAspect / boxAspect;
            display.uvRect = new UnityEngine.Rect(0, (1 - h) / 2, 1, h);
        }
    }

    // Android cameras deliver frames rotated; turn them upright so the face cascade can detect faces
    static void RotateUpright(Mat src, Mat dst, int angle)
    {
        switch (angle)
        {
            case 90: Core.rotate(src, dst, Core.ROTATE_90_CLOCKWISE); break;
            case 180: Core.rotate(src, dst, Core.ROTATE_180); break;
            case 270: Core.rotate(src, dst, Core.ROTATE_90_COUNTERCLOCKWISE); break;
            default: src.copyTo(dst); break;
        }
    }
}
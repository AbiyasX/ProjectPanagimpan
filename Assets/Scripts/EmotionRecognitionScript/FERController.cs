using System.Collections.Generic;
using Sirenix.OdinInspector;
using Unity.InferenceEngine;
using UnityEngine;

[System.Serializable]
public class ModelEmotion
{
    [ReadOnly]
    public string modelOutput;
    public Emotions emotion;
}

public class FERController : MonoBehaviour
{
    public Emotions CurrentEmotion;

    [Tooltip("Assign enet_b0_8_best_vgaf.onnx here")]
    public ModelAsset modelAsset;

    [Tooltip("Average over this many recent calls (1 = off). Stabilizes the reading. Lower = reacts faster.")]
    public int smoothingFrames = 3;

    [Header("Performance")]
    [Tooltip("GPUCompute is usually fastest. If the model is slow or doesn't run on some phones, try CPU.")]
    public BackendType backend = BackendType.GPUCompute;

    [Tooltip("EXPERIMENTAL. Prepare the face picture on the GPU instead of the CPU. Faster, but turn it off if emotions stop showing.")]
    public bool gpuPreprocess = false;

    [Tooltip("EXPERIMENTAL. Don't wait for the GPU answer (smoother). Turn it off if emotions stop showing.")]
    public bool asyncReadback = false;

    [Tooltip("With Async Readback: if an answer takes longer than this (seconds), get it the waiting way instead.")]
    public float readbackTimeout = 0.5f;

    [Tooltip("Write every detected emotion to the Console. Off on phones: logging every read is slow.")]
    public bool logEmotions = false;

    [Tooltip("Optional, for testing. A RawImage that shows exactly the face picture the model looks at. Remove before release.")]
    public UnityEngine.UI.RawImage debugPreview;

    [ShowInInspector, ReadOnly] int ReadsFinished => readsFinished;
    [ShowInInspector, ReadOnly] string LastResult => string.IsNullOrEmpty(lastLabel) ? "-" : $"{lastLabel} ({lastConfidence * 100f:F0}%)";
    [ShowInInspector, ReadOnly] string LastModelOutput => lastModelOutput;
    [ShowInInspector, ReadOnly, LabelText("Read Time (ms)")] string ReadTime => readMsAvg <= 0f ? "-" : $"{readMsAvg:F0} ms (backend: {backend})";

    /// Average time one emotion read takes, in milliseconds (use it to compare GPUCompute vs CPU on a phone).
    public float AverageReadMs => readMsAvg;
    float readMsAvg;
    readonly System.Diagnostics.Stopwatch readTimer = new System.Diagnostics.Stopwatch();

    // Wag i reorder
    static readonly string[] MODEL_OUTPUTS =
        { "Anger", "Contempt", "Disgust", "Fear", "Happiness", "Neutral", "Sadness", "Surprise" };

    public ModelEmotion[] emotionMapping = CreateDefaultMapping();

    const int SIZE = 224;
    static readonly float[] MEAN = { 0.485f, 0.456f, 0.406f };
    static readonly float[] STD = { 0.229f, 0.224f, 0.225f };

    // Loaded once and reused, so opening the camera again doesn't freeze the game
    static Model cachedBaseModel, cachedGpuModel;
    static ModelAsset cachedAsset;

    Worker worker;
    bool workerUsesGpuPreprocess;
    Tensor<float> gpuInput;           // reused input for the GPU path
    Tensor<float> cpuInput;           // input for the CPU path
    Tensor<float> pendingOutput;
    bool busy, ignoreNextResult, warnedFallback, prewarmed, warnedOutputSize;
    float requestTime;

    // CPU path buffers, reused every read (the old code made new ones each time)
    RenderTexture rt;
    Texture2D readTex;
    float[] cpuData;
    Color32[] pixels;

    int readsFinished;
    string lastLabel = string.Empty;
    float lastConfidence;
    string lastModelOutput = "-";

    readonly Queue<float[]> history = new Queue<float[]>();

    static ModelEmotion[] CreateDefaultMapping()
    {
        var mapping = new ModelEmotion[MODEL_OUTPUTS.Length];
        for (int i = 0; i < mapping.Length; i++)
        {
            mapping[i] = new ModelEmotion
            {
                modelOutput = MODEL_OUTPUTS[i],
                emotion = System.Enum.TryParse(MODEL_OUTPUTS[i], out Emotions e) ? e : Emotions.None
            };
        }
        return mapping;
    }

    void OnValidate()
    {
        if (emotionMapping == null || emotionMapping.Length != MODEL_OUTPUTS.Length)
        {
            emotionMapping = CreateDefaultMapping();
            return;
        }

        for (int i = 0; i < emotionMapping.Length; i++)
        {
            if (emotionMapping[i] == null)
                emotionMapping[i] = new ModelEmotion();
            emotionMapping[i].modelOutput = MODEL_OUTPUTS[i];
        }
    }

    void OnEnable()
    {
        if (modelAsset == null) return;
        EnsureWorker();
        if (busy) ignoreNextResult = true; // a read from the previous turn: throw it away
        ResetSmoothing();
    }

    void OnDisable()
    {
        history.Clear(); // keep the worker so the next camera open is instant
    }

    void OnDestroy()
    {
        worker?.Dispose(); worker = null;
        gpuInput?.Dispose(); gpuInput = null;
        cpuInput?.Dispose(); cpuInput = null;
        pendingOutput = null;
        busy = false;

        if (rt != null) { rt.Release(); Destroy(rt); rt = null; }
        if (readTex != null) { Destroy(readTex); readTex = null; }
    }

    // ───────────────────────── Setup ─────────────────────────

    void EnsureWorker()
    {
        if (modelAsset == null) return;

        // Rebuild if the GPU-preprocess setting was changed
        if (worker != null && workerUsesGpuPreprocess == gpuPreprocess) return;

        worker?.Dispose();
        worker = null;

        try
        {
            worker = new Worker(gpuPreprocess ? GetGpuModel() : GetBaseModel(), backend);
            workerUsesGpuPreprocess = gpuPreprocess;
        }
        catch (System.Exception e)
        {
            Debug.LogError("FERController: couldn't start the model with these settings. " + e.Message, this);
            if (gpuPreprocess)
            {
                Debug.LogWarning("FERController: turning GPU Preprocess off and trying again.", this);
                gpuPreprocess = false;
                worker = new Worker(GetBaseModel(), backend);
                workerUsesGpuPreprocess = false;
            }
        }
    }

    Model GetBaseModel()
    {
        if (cachedAsset != modelAsset) { cachedBaseModel = null; cachedGpuModel = null; cachedAsset = modelAsset; }
        if (cachedBaseModel == null) cachedBaseModel = ModelLoader.Load(modelAsset);
        return cachedBaseModel;
    }

    /// The model with the colour normalisation built in (for the GPU path).
    Model GetGpuModel()
    {
        Model baseModel = GetBaseModel();
        if (cachedGpuModel != null) return cachedGpuModel;

        var graph = new FunctionalGraph();
        FunctionalTensor input = graph.AddInput<float>(new TensorShape(1, 3, SIZE, SIZE));
        FunctionalTensor mean = Functional.Constant(new TensorShape(1, 3, 1, 1), MEAN);
        FunctionalTensor std = Functional.Constant(new TensorShape(1, 3, 1, 1), STD);
        FunctionalTensor[] outputs = Functional.Forward(baseModel, (input - mean) / std);
        cachedGpuModel = graph.Compile(outputs[0]);
        return cachedGpuModel;
    }

    /// <summary>
    /// Loads the model and runs it once, so the FIRST real read isn't slow.
    /// Safe to call while this object is off. FaceCapture calls it when the scene starts.
    /// </summary>
    public void Prewarm()
    {
        if (prewarmed || modelAsset == null) return;
        prewarmed = true;

        try
        {
            EnsureWorker();
            using (var blank = new Tensor<float>(new TensorShape(1, 3, SIZE, SIZE)))
            {
                worker.Schedule(blank);
                if (worker.PeekOutput() is Tensor<float> output)
                    using (Tensor<float> clone = output.ReadbackAndClone()) { }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("FERController: prewarm failed, the first read may be slow. " + e.Message, this);
        }
    }

    // ───────────────────────── Reading ─────────────────────────

    /// <summary>
    /// Reads the emotion from a cropped face. CurrentEmotion is updated with the result.
    /// Returns the most recent finished result (emotionLabel, confidence 0-1).
    /// </summary>
    public (string label, float confidence) PredictEmotion(Texture faceCrop)
    {
        if (modelAsset == null || faceCrop == null) return (lastLabel, lastConfidence);
        EnsureWorker();
        if (worker == null) return (lastLabel, lastConfidence);

        // Still working on the previous face: skip this one instead of piling up work
        if (busy) return (lastLabel, lastConfidence);

        Tensor<float> output;
        readTimer.Restart();

        if (gpuPreprocess)
        {
            if (gpuInput == null) gpuInput = new Tensor<float>(new TensorShape(1, 3, SIZE, SIZE));
            TextureConverter.ToTensor(faceCrop, gpuInput, new TextureTransform());
            if (debugPreview != null) debugPreview.texture = faceCrop;
            worker.Schedule(gpuInput);
            output = worker.PeekOutput() as Tensor<float>;
        }
        else
        {
            float[] data = PreprocessCPU(faceCrop);

            // Keep the input alive until the model has finished with it (freed on the next read)
            cpuInput?.Dispose();
            cpuInput = new Tensor<float>(new TensorShape(1, 3, SIZE, SIZE), data);
            worker.Schedule(cpuInput);
            output = worker.PeekOutput() as Tensor<float>;
        }

        if (output == null)
        {
            Debug.LogWarning("FERController: the model gave no output.", this);
            return (lastLabel, lastConfidence);
        }

        if (asyncReadback)
        {
            try
            {
                output.ReadbackRequest();
                pendingOutput = output;
                requestTime = Time.unscaledTime;
                busy = true;
                return (lastLabel, lastConfidence);
            }
            catch (System.Exception e)
            {
                SwitchToWaiting("ReadbackRequest failed: " + e.Message);
            }
        }

        // Waiting way (same as the original script)
        using (Tensor<float> clone = output.ReadbackAndClone())
            HandleResult(clone.DownloadToArray());

        // Rolling average of how long a read takes
        float ms = (float)readTimer.Elapsed.TotalMilliseconds;
        readMsAvg = readMsAvg <= 0f ? ms : Mathf.Lerp(readMsAvg, ms, 0.2f);

        return (lastLabel, lastConfidence);
    }

    void Update()
    {
        if (!busy || pendingOutput == null) return;

        bool done;
        try { done = pendingOutput.IsReadbackRequestDone(); }
        catch { done = false; }

        float[] raw;
        if (done)
        {
            raw = pendingOutput.DownloadToArray();
        }
        else if (Time.unscaledTime - requestTime >= readbackTimeout)
        {
            using (Tensor<float> clone = pendingOutput.ReadbackAndClone())
                raw = clone.DownloadToArray();
            SwitchToWaiting("no answer after " + readbackTimeout + "s");
        }
        else return;

        pendingOutput = null; // owned by the worker
        busy = false;

        if (ignoreNextResult) { ignoreNextResult = false; return; }
        HandleResult(raw);
    }

    void SwitchToWaiting(string reason)
    {
        asyncReadback = false;
        if (warnedFallback) return;
        warnedFallback = true;
        Debug.LogWarning($"FERController: Async Readback turned itself off ({reason}). Emotions still work.", this);
    }

    void HandleResult(float[] raw)
    {
        if (raw == null || raw.Length == 0) return;
        readsFinished++;

        // The model should give exactly one score per emotion
        if (raw.Length != MODEL_OUTPUTS.Length)
        {
            if (!warnedOutputSize)
            {
                warnedOutputSize = true;
                Debug.LogWarning($"FERController: the model gave {raw.Length} values instead of {MODEL_OUTPUTS.Length}. Using the first {MODEL_OUTPUTS.Length}.", this);
            }
            if (raw.Length < MODEL_OUTPUTS.Length) return;
            System.Array.Resize(ref raw, MODEL_OUTPUTS.Length);
        }

        float[] probs = Smooth(Softmax(raw));

        int best = 0;
        for (int i = 1; i < probs.Length; i++) if (probs[i] > probs[best]) best = i;

        lastModelOutput = best < MODEL_OUTPUTS.Length ? MODEL_OUTPUTS[best] : best.ToString();

        Emotions emotion = GetEmotion(best);
        lastLabel = emotion.ToString();
        lastConfidence = probs[best];
        EmotionFeedBack(emotion);
    }

    /// Same maths as the original script, but reuses its buffers instead of making new ones every read.
    float[] PreprocessCPU(Texture src)
    {
        if (rt == null) rt = new RenderTexture(SIZE, SIZE, 0, RenderTextureFormat.ARGB32);
        // RGBA32 is supported for reading on every phone (RGB24 isn't, which scrambled the colours on some phones)
        if (readTex == null) readTex = new Texture2D(SIZE, SIZE, TextureFormat.RGBA32, false);
        if (cpuData == null) cpuData = new float[3 * SIZE * SIZE];
        if (pixels == null) pixels = new Color32[SIZE * SIZE];

        Graphics.Blit(src, rt);
        if (debugPreview != null) debugPreview.texture = rt;
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        readTex.ReadPixels(new Rect(0, 0, SIZE, SIZE), 0, 0);
        readTex.Apply(false);
        RenderTexture.active = prev;

        // Same as the original script's GetPixels32 (Unity converts the format for us), but into a reused buffer
        Unity.Collections.NativeArray<Color32> data = readTex.GetPixelData<Color32>(0);
        if (data.Length == pixels.Length) data.CopyTo(pixels);
        else pixels = readTex.GetPixels32();

        int plane = SIZE * SIZE;
        float r0 = 1f / (255f * STD[0]), r1 = 1f / (255f * STD[1]), r2 = 1f / (255f * STD[2]);
        float m0 = MEAN[0] / STD[0], m1 = MEAN[1] / STD[1], m2 = MEAN[2] / STD[2];

        for (int y = 0; y < SIZE; y++)
        {
            int srcRow = (SIZE - 1 - y) * SIZE; // flip Y (ReadPixels is bottom-up)
            int dstRow = y * SIZE;
            for (int x = 0; x < SIZE; x++)
            {
                Color32 p = pixels[srcRow + x];
                int idx = dstRow + x;
                cpuData[idx] = p.r * r0 - m0;              // R
                cpuData[plane + idx] = p.g * r1 - m1;      // G
                cpuData[2 * plane + idx] = p.b * r2 - m2;  // B
            }
        }
        return cpuData;
    }

    // ───────────────────────── Helpers ─────────────────────────

    Emotions GetEmotion(int index)
    {
        if (emotionMapping == null || index < 0 || index >= emotionMapping.Length || emotionMapping[index] == null)
            return Emotions.None;

        return emotionMapping[index].emotion;
    }

    public void EmotionFeedBack(Emotions emotion)
    {
        if (logEmotions) Debug.Log(emotion);
        CurrentEmotion = emotion;
    }

    public void EmotionFeedBack(string getEmotion)
    {
        if (System.Enum.TryParse(getEmotion, out Emotions emotion))
            EmotionFeedBack(emotion);
    }

    float[] Smooth(float[] probs)
    {
        if (smoothingFrames <= 1) return probs;

        // Readings of a different size can't be averaged together: start over
        foreach (var h in history)
        {
            if (h.Length != probs.Length)
            {
                history.Clear();
                break;
            }
        }

        history.Enqueue(probs);
        while (history.Count > smoothingFrames) history.Dequeue();
        float[] avg = new float[probs.Length];
        foreach (var h in history)
            for (int i = 0; i < avg.Length; i++) avg[i] += h[i];
        for (int i = 0; i < avg.Length; i++) avg[i] /= history.Count;
        return avg;
    }

    public void ResetSmoothing() => history.Clear();

    static float[] Softmax(float[] z)
    {
        float max = float.NegativeInfinity;
        foreach (var v in z) if (v > max) max = v;
        float sum = 0f; var e = new float[z.Length];
        for (int i = 0; i < z.Length; i++) { e[i] = Mathf.Exp(z[i] - max); sum += e[i]; }
        for (int i = 0; i < e.Length; i++) e[i] /= sum;
        return e;
    }
}
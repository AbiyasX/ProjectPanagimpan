using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
public class EmotionDisplay
{
    public Emotions emotion;
    public Sprite image;
    public string label;
    public AudioClip switchSound;
}

public class FaceCapture : MonoBehaviour
{
    [System.Serializable]
    public class RevealGroupSettings
    {
        [Tooltip("Wait after the previous step finishes. Negative = start a bit earlier (overlap).")]
        public float startOffset = 0f;
        [Tooltip("Delay between each item in the list.")]
        public float stagger = 0.1f;
        public float duration = 0.35f;
        [Tooltip("Where each item starts, relative to its resting spot.")]
        public Vector2 offset = new Vector2(0f, -60f);
        [Tooltip("Size it starts from (1 = normal size).")]
        public float startScale = 0.8f;
        public Ease ease = Ease.OutBack;
        public bool fade = true;

        [Tooltip("Sound when this step starts. Picks a random clip.")]
        public AudioClip[] sfx;
        [Tooltip("On = play the sound for every item. Off = once per step.")]
        public bool sfxEveryItem = false;
    }

    // ───────────────────────── Screen Reveal ─────────────────────────
    [FoldoutGroup("Screen Reveal"), Tooltip("The CameraPanel that the 'open camera' button turns on. The reveal plays every time it opens.")]
    public GameObject cameraPanel;

    [FoldoutGroup("Screen Reveal"), Tooltip("Play the reveal when the Camera Panel opens (when the player presses the open camera button).")]
    public bool revealWhenCameraPanelOpens = true;

    [FoldoutGroup("Screen Reveal"), Tooltip("Only play it the FIRST time the panel opens on each camera turn. Opening it again (or clicking around) won't replay it.")]
    public bool revealOncePerTurn = true;

    private bool revealPlayedThisTurn;

    [FoldoutGroup("Screen Reveal"), Tooltip("Play the reveal when the camera screen starts (SetActive(true) – ScenarioSystem does this when the camera screen shows). Ignored while 'Reveal When Camera Panel Opens' is on and a Camera Panel is assigned.")]
    public bool revealOnCameraStart = true;

    [FoldoutGroup("Screen Reveal"), Tooltip("Play the reveal when this object is turned on.")]
    public bool revealOnEnable = false;

    [FoldoutGroup("Screen Reveal")]
    public float revealStartDelay = 0.05f;

    [FoldoutGroup("Screen Reveal"), Tooltip("Keep animating when Time.timeScale = 0.")]
    public bool revealIgnoreTimeScale = true;

    [FoldoutGroup("Screen Reveal/Polaroid"), Tooltip("The camera / polaroid frame.")]
    public RectTransform revealPolaroid;

    [FoldoutGroup("Screen Reveal/Polaroid")]
    public bool animatePolaroid = true;

    [FoldoutGroup("Screen Reveal/Polaroid"), Tooltip("Offset from the middle of the screen.")]
    public Vector2 polaroidCenterOffset = Vector2.zero;

    [FoldoutGroup("Screen Reveal/Polaroid"), Tooltip("Size while in the middle (1 = normal size).")]
    public float polaroidCenterScale = 1.2f;

    [FoldoutGroup("Screen Reveal/Polaroid"), Tooltip("Size it pops in from (1 = normal size).")]
    public float polaroidStartScale = 0.3f;

    [FoldoutGroup("Screen Reveal/Polaroid"), Tooltip("Extra Z tilt when it pops in. It straightens to its normal rotation.")]
    public float polaroidStartRotation = -15f;

    [FoldoutGroup("Screen Reveal/Polaroid")]
    public float polaroidAppearDuration = 0.45f;

    [FoldoutGroup("Screen Reveal/Polaroid")]
    public Ease polaroidAppearEase = Ease.OutBack;

    [FoldoutGroup("Screen Reveal/Polaroid"), Tooltip("How long it stays in the middle.")]
    public float polaroidHoldTime = 0.5f;

    [FoldoutGroup("Screen Reveal/Polaroid")]
    public float polaroidMoveDuration = 0.5f;

    [FoldoutGroup("Screen Reveal/Polaroid")]
    public Ease polaroidMoveEase = Ease.InOutCubic;

    [FoldoutGroup("Screen Reveal/Polaroid")]
    public AudioClip[] polaroidAppearSfx;

    [FoldoutGroup("Screen Reveal/Polaroid")]
    public AudioClip[] polaroidMoveSfx;

    [FoldoutGroup("Screen Reveal/Text Boxes"), Tooltip("In the order they should appear.")]
    public RectTransform[] revealTextBoxes;

    [FoldoutGroup("Screen Reveal/Text Boxes"), HideLabel]
    public RevealGroupSettings textBoxReveal = new RevealGroupSettings
    {
        startOffset = -0.1f,
        stagger = 0.12f,
        duration = 0.35f,
        offset = new Vector2(0f, -40f),
        startScale = 0.9f,
        ease = Ease.OutCubic,
        fade = true
    };

    [FoldoutGroup("Screen Reveal/Buttons"), Tooltip("In the order they should appear. Not clickable until they've landed.")]
    public RectTransform[] revealButtons;

    [FoldoutGroup("Screen Reveal/Buttons"), HideLabel]
    public RevealGroupSettings buttonReveal = new RevealGroupSettings
    {
        startOffset = 0.05f,
        stagger = 0.1f,
        duration = 0.35f,
        offset = new Vector2(0f, -60f),
        startScale = 0.6f,
        ease = Ease.OutBack,
        fade = true
    };

    [FoldoutGroup("Screen Reveal")]
    public UnityEngine.Events.UnityEvent onRevealFinished;

    // ───────────────────────── Face Recognition ─────────────────────────
    [Header("Face Recognition")]
    public FERController ferController;
    public OpenCVFaceFeeder faceFeeder;
    [Tooltip("The camera only runs while the Camera Panel (Screen Reveal → Camera Panel) is open. Off = it runs as soon as the camera screen shows.")]
    public bool cameraOnlyWhenPanelOpen = true;

    /// True while the camera + face reading are actually running.
    public bool CameraRunning { get; private set; }

    [Header("Detected Emotion")]
    public EmotionDisplay[] emotionDisplays;
    public Image detectedEmotionImage;
    public TextMeshProUGUI detectedEmotionText;
    public string detectedTextFormat = "{0}";
    public bool upperCaseDetectedText = true;
    public Sprite noFaceImage;
    public string noFaceText = "...";

    [Header("Switch Sound")]
    public AudioClip defaultSwitchSound;
    [Range(0f, 1f)] public float switchVolume = 0.8f;
    public bool playOnNoFace = false;
    public float switchSoundCooldown = 0.15f;

    public bool IsActive { get; private set; }

    public Emotions CurrentEmotion => ferController != null ? ferController.CurrentEmotion : Emotions.None;

    private Emotions shownEmotion;
    private bool hasShown;
    private float lastSoundTime = -999f;

    // Screen reveal runtime
    private class RevealBase
    {
        public Vector2 pos;
        public Vector3 scale;
        public Quaternion rot;
        public CanvasGroup group;
    }
    private readonly Dictionary<RectTransform, RevealBase> revealBases = new Dictionary<RectTransform, RevealBase>();
    private bool revealLayoutSettled;
    private Sequence revealSeq;

    private void Awake()
    {
        if (ferController == null)
            ferController = FindAnyObjectByType<FERController>(FindObjectsInactive.Include);
        if (faceFeeder == null)
            faceFeeder = FindAnyObjectByType<OpenCVFaceFeeder>(FindObjectsInactive.Include);

        EnsurePanelWatcher();
    }

    // ---------- Camera panel open / close ----------

    bool UsesPanelTrigger => cameraPanel != null && revealWhenCameraPanelOpens;

    PanelWatcher panelWatcher;

    /// Puts a tiny helper on the Camera Panel that tells us when it opens or closes.
    void EnsurePanelWatcher()
    {
        if (cameraPanel == null) return;
        if (panelWatcher != null && panelWatcher.gameObject == cameraPanel) return;

        panelWatcher = cameraPanel.GetComponent<PanelWatcher>();
        if (panelWatcher == null) panelWatcher = cameraPanel.AddComponent<PanelWatcher>();
        panelWatcher.owner = this;
    }

    bool PanelGatesCamera => cameraPanel != null && cameraOnlyWhenPanelOpen;

    void OnCameraPanelOpened()
    {
        if (PanelGatesCamera) SetCameraRunning(true);

        if (!revealWhenCameraPanelOpens) return;
        if (revealOncePerTurn && revealPlayedThisTurn) return; // already played this turn
        if (IsRevealing) return;                                 // already playing, don't restart

        revealPlayedThisTurn = true;
        PlayReveal();
    }

    void OnCameraPanelClosed()
    {
        if (PanelGatesCamera) SetCameraRunning(false);
        if (revealWhenCameraPanelOpens) StopReveal();
    }

    /// Turns the camera feed + face reading on or off.
    void SetCameraRunning(bool on)
    {
        if (ferController != null)
        {
            if (on) ferController.CurrentEmotion = Emotions.None; // start fresh, but keep the last emotion when turning off
            SetObjectActive(ferController.gameObject, on);
        }
        if (faceFeeder != null)
            SetObjectActive(faceFeeder.gameObject, on);

        CameraRunning = on;

        if (on) ShowEmotion(Emotions.None, false);
    }

    void SetObjectActive(GameObject go, bool on)
    {
        // Objects inside the Camera Panel already turn on/off with it
        // (and Unity doesn't allow switching them while the panel itself is switching).
        if (PanelGatesCamera && go.transform.IsChildOf(cameraPanel.transform)) return;
        if (go.activeSelf != on) go.SetActive(on);
    }

    /// Sits on the Camera Panel and reports when it's turned on / off.
    class PanelWatcher : MonoBehaviour
    {
        public FaceCapture owner;
        void OnEnable() { if (owner != null) owner.OnCameraPanelOpened(); }
        void OnDisable() { if (owner != null) owner.OnCameraPanelClosed(); }
    }

    private void OnEnable()
    {
        if (revealOnEnable) PlayReveal();
    }

    private void OnDisable()
    {
        StopReveal();
    }

    private void OnDestroy()
    {
        revealSeq?.Kill();
    }

    private void Update()
    {
        if (!CameraRunning) return;

        Emotions emotion = CurrentEmotion;
        if (hasShown && emotion == shownEmotion) return;

        ShowEmotion(emotion, true);
    }

    public void SetActive(bool active)
    {
        // FaceCapture may sit on an object that's off (so Awake never ran) - hook the panel here too
        EnsurePanelWatcher();

        // Get the emotion model ready early (ScenarioSystem calls SetActive(false) when the scene starts),
        // so the first camera open doesn't wait for it
        if (ferController != null) ferController.Prewarm();

        bool wasActive = IsActive;
        IsActive = active;

        // A new camera turn starts (or ends): the panel reveal may play again next time
        if (active != wasActive) revealPlayedThisTurn = false;

        // With the panel gate, the camera only starts if the Camera Panel is already open;
        // otherwise it starts when the player opens it (OnCameraPanelOpened).
        bool run = active && (!PanelGatesCamera || cameraPanel.activeInHierarchy);
        SetCameraRunning(run);

        if (active)
            ShowEmotion(Emotions.None, false);

        // Camera screen just opened / closed.
        // With a Camera Panel assigned, the reveal waits for the panel to open instead.
        if (active && !wasActive && revealOnCameraStart && !UsesPanelTrigger)
            PlayReveal();
        else if (!active && wasActive)
            StopReveal();
    }

    public void SetActiveIfChanged(bool active)
    {
        if (active == IsActive) return;
        SetActive(active);
    }

    public bool IsShowing(Emotions emotion)
    {
        return CurrentEmotion == emotion;
    }

    void ShowEmotion(Emotions emotion, bool playSound)
    {
        shownEmotion = emotion;
        hasShown = true;

        EmotionDisplay display = FindDisplay(emotion);
        bool noFace = emotion == Emotions.None;

        Sprite sprite = noFace ? noFaceImage : display?.image;
        if (detectedEmotionImage != null)
        {
            detectedEmotionImage.sprite = sprite;
            detectedEmotionImage.preserveAspect = true;
            detectedEmotionImage.gameObject.SetActive(sprite != null);
        }

        if (detectedEmotionText != null)
        {
            if (noFace)
            {
                detectedEmotionText.text = noFaceText;
            }
            else
            {
                string name = display != null && !string.IsNullOrWhiteSpace(display.label) ? display.label : emotion.ToString();
                string text = string.Format(detectedTextFormat, name);
                detectedEmotionText.text = upperCaseDetectedText ? text.ToUpper() : text;
            }
        }

        if (playSound && (!noFace || playOnNoFace))
            PlaySwitchSound(display);
    }

    void PlaySwitchSound(EmotionDisplay display)
    {
        if (Time.unscaledTime - lastSoundTime < switchSoundCooldown) return;

        AudioClip clip = display != null && display.switchSound != null ? display.switchSound : defaultSwitchSound;
        if (clip == null) return;

        lastSoundTime = Time.unscaledTime;
        AudioManager.Instance.PlaySFX(clip);
    }

    EmotionDisplay FindDisplay(Emotions emotion)
    {
        if (emotionDisplays == null) return null;

        foreach (EmotionDisplay display in emotionDisplays)
            if (display != null && display.emotion == emotion)
                return display;

        return null;
    }

    // ---------- Screen reveal ----------

    /// <summary>
    /// Polaroid pops in at the middle and moves to its spot, then the text boxes, then the buttons.
    /// </summary>
    public void PlayReveal() => BuildReveal(false, 0f);

    /// <summary>Plays the reveal after a delay (seconds). Works from UnityEvents / Button OnClick.</summary>
    public void PlayRevealDelayed(float delay) => BuildReveal(false, Mathf.Max(0f, delay));

    /// <summary>
    /// Hides everything in its start pose and waits. Call PlayReveal() later to animate it in.
    /// Handy when the screen shows first and the reveal should start on a later trigger.
    /// </summary>
    public void HideForReveal() => BuildReveal(true, 0f);

    /// <summary>True between the start and the end of the reveal.</summary>
    public bool IsRevealing => revealSeq != null && revealSeq.IsActive();

    void BuildReveal(bool paused, float extraDelay)
    {
        revealSeq?.Kill();
        revealSeq = null;

        // Make sure layout groups have placed everything before reading positions
        if (!revealLayoutSettled)
        {
            Canvas.ForceUpdateCanvases();
            revealLayoutSettled = true;
        }

        CacheReveal();
        SnapReveal();

        // Link the animation to the SCREEN being revealed, not to FaceCapture's own object.
        // FaceCapture often sits on an object that's switched off; DOTween kills tweens linked
        // to a switched-off object right away, which left everything hidden (blank screen).
        GameObject linkTarget = RevealLinkTarget();

        revealSeq = DOTween.Sequence()
            .SetUpdate(revealIgnoreTimeScale);
        if (linkTarget != null)
            revealSeq.SetLink(linkTarget, LinkBehaviour.KillOnDisable);

        // Safety: if the reveal is ever stopped early, put everything back on screen
        // instead of leaving it invisible.
        revealSeq.OnKill(SnapReveal);

        float t = revealStartDelay + extraDelay;
        t = AddRevealPolaroid(t);
        t = AddRevealGroup(revealTextBoxes, textBoxReveal, t, false);
        t = AddRevealGroup(revealButtons, buttonReveal, t, true);

        revealSeq.InsertCallback(Mathf.Max(t, 0f), () => onRevealFinished?.Invoke());

        if (paused) revealSeq.Pause();
    }

    /// The first revealed object that's actually on screen (falls back to nothing = no link).
    GameObject RevealLinkTarget()
    {
        if (revealPolaroid != null && revealPolaroid.gameObject.activeInHierarchy) return revealPolaroid.gameObject;
        if (revealTextBoxes != null)
            foreach (RectTransform rt in revealTextBoxes)
                if (rt != null && rt.gameObject.activeInHierarchy) return rt.gameObject;
        if (revealButtons != null)
            foreach (RectTransform rt in revealButtons)
                if (rt != null && rt.gameObject.activeInHierarchy) return rt.gameObject;
        return gameObject.activeInHierarchy ? gameObject : null;
    }

    /// <summary>Jumps straight to the end of the reveal.</summary>
    public void SkipReveal()
    {
        if (revealSeq != null && revealSeq.IsActive()) revealSeq.Complete(true);
    }

    /// <summary>Stops the reveal and puts everything back in its normal pose.</summary>
    public void StopReveal()
    {
        revealSeq?.Kill();
        revealSeq = null;
        SnapReveal();
    }

    float AddRevealPolaroid(float t)
    {
        if (revealPolaroid == null || !animatePolaroid) return t;

        RectTransform p = revealPolaroid;
        RevealBase b = GetRevealBase(p);

        // Hidden start pose in the middle
        p.anchoredPosition = RevealCenterPos(p, b.pos) + polaroidCenterOffset;
        p.localScale = b.scale * polaroidStartScale;
        p.localRotation = b.rot * Quaternion.Euler(0f, 0f, polaroidStartRotation);
        b.group.alpha = 0f;

        // Pop in at the middle
        revealSeq.InsertCallback(t, () => PlayRevealSfx(polaroidAppearSfx));
        revealSeq.Insert(t, p.DOScale(b.scale * polaroidCenterScale, polaroidAppearDuration).SetEase(polaroidAppearEase));
        revealSeq.Insert(t, p.DOLocalRotateQuaternion(b.rot, polaroidAppearDuration).SetEase(polaroidAppearEase));
        revealSeq.Insert(t, b.group.DOFade(1f, polaroidAppearDuration * 0.5f));
        t += polaroidAppearDuration + polaroidHoldTime;

        // Move to its spot
        revealSeq.InsertCallback(t, () => PlayRevealSfx(polaroidMoveSfx));
        revealSeq.Insert(t, p.DOAnchorPos(b.pos, polaroidMoveDuration).SetEase(polaroidMoveEase));
        revealSeq.Insert(t, p.DOScale(b.scale, polaroidMoveDuration).SetEase(polaroidMoveEase));
        t += polaroidMoveDuration;

        return t;
    }

    float AddRevealGroup(RectTransform[] items, RevealGroupSettings g, float t, bool lockInput)
    {
        if (items == null || items.Length == 0) return t;

        float start = Mathf.Max(0f, t + g.startOffset);
        float end = t;
        int n = 0;

        if (!g.sfxEveryItem)
            revealSeq.InsertCallback(start, () => PlayRevealSfx(g.sfx));

        foreach (RectTransform rt in items)
        {
            if (rt == null) continue;

            RevealBase b = GetRevealBase(rt);

            // Hidden start pose
            rt.anchoredPosition = b.pos + g.offset;
            rt.localScale = b.scale * g.startScale;
            if (g.fade) b.group.alpha = 0f;
            if (lockInput) b.group.blocksRaycasts = false;

            float at = start + g.stagger * n;
            n++;

            if (g.sfxEveryItem)
                revealSeq.InsertCallback(at, () => PlayRevealSfx(g.sfx));

            revealSeq.Insert(at, rt.DOAnchorPos(b.pos, g.duration).SetEase(g.ease));
            revealSeq.Insert(at, rt.DOScale(b.scale, g.duration).SetEase(g.ease));
            if (g.fade)
                revealSeq.Insert(at, b.group.DOFade(1f, g.duration * 0.6f));
            if (lockInput)
                revealSeq.InsertCallback(at + g.duration, () => b.group.blocksRaycasts = true);

            end = Mathf.Max(end, at + g.duration);
        }

        return end;
    }

    void CacheReveal()
    {
        if (revealPolaroid != null) GetRevealBase(revealPolaroid);
        if (revealTextBoxes != null) foreach (RectTransform rt in revealTextBoxes) if (rt != null) GetRevealBase(rt);
        if (revealButtons != null) foreach (RectTransform rt in revealButtons) if (rt != null) GetRevealBase(rt);
    }

    RevealBase GetRevealBase(RectTransform rt)
    {
        if (revealBases.TryGetValue(rt, out RevealBase b)) return b;

        b = new RevealBase
        {
            pos = rt.anchoredPosition,
            scale = rt.localScale,
            rot = rt.localRotation,
            group = rt.GetComponent<CanvasGroup>()
        };
        if (b.group == null) b.group = rt.gameObject.AddComponent<CanvasGroup>();

        revealBases[rt] = b;
        return b;
    }

    void SnapReveal()
    {
        foreach (KeyValuePair<RectTransform, RevealBase> pair in revealBases)
        {
            RectTransform rt = pair.Key;
            if (rt == null) continue;

            RevealBase b = pair.Value;
            rt.DOKill();
            rt.anchoredPosition = b.pos;
            rt.localScale = b.scale;
            rt.localRotation = b.rot;
            if (b.group != null)
            {
                b.group.alpha = 1f;
                b.group.blocksRaycasts = true;
            }
        }
    }

    /// anchoredPosition that puts this RectTransform in the middle of the screen.
    static Vector2 RevealCenterPos(RectTransform rt, Vector2 fallback)
    {
        Canvas canvas = rt.GetComponentInParent<Canvas>();
        if (canvas == null) return fallback;

        RectTransform root = (RectTransform)canvas.rootCanvas.transform;
        Vector2 saved = rt.anchoredPosition;

        Vector3 center = root.TransformPoint(root.rect.center);
        rt.position = new Vector3(center.x, center.y, rt.position.z);
        Vector2 result = rt.anchoredPosition;

        rt.anchoredPosition = saved;
        return result;
    }

    static void PlayRevealSfx(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0 || AudioManager.Instance == null) return;
        AudioClip clip = clips[Random.Range(0, clips.Length)];
        if (clip != null) AudioManager.Instance.PlaySFX(clip);
    }

    private bool IsPlayMode => Application.isPlaying;

    [FoldoutGroup("Screen Reveal/Debug"), ButtonGroup("Screen Reveal/Debug/Row"), Button("▶ Play", ButtonSizes.Medium), EnableIf(nameof(IsPlayMode))]
    private void DebugPlayReveal() => PlayReveal();

    [FoldoutGroup("Screen Reveal/Debug"), ButtonGroup("Screen Reveal/Debug/Row"), Button("◌ Hide", ButtonSizes.Medium), EnableIf(nameof(IsPlayMode))]
    private void DebugHideReveal() => HideForReveal();

    [FoldoutGroup("Screen Reveal/Debug"), ButtonGroup("Screen Reveal/Debug/Row"), Button("⏭ Skip", ButtonSizes.Medium), EnableIf(nameof(IsPlayMode))]
    private void DebugSkipReveal() => SkipReveal();

    [FoldoutGroup("Screen Reveal/Debug"), ButtonGroup("Screen Reveal/Debug/Row"), Button("↺ Reset", ButtonSizes.Medium), EnableIf(nameof(IsPlayMode))]
    private void DebugResetReveal() => StopReveal();
}
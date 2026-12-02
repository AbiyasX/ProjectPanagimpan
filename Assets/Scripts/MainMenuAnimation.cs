using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Main menu intro:
/// 1) Logo pops in at the middle of the screen, holds, then moves to its spot.
/// 2) The panel fades while the logo moves (fade away by default, or fade in).
/// 3) The buttons pop in one after another (not clickable until they've landed).
/// 4) Optional: the logo gently idles afterwards.
/// </summary>
public class MainMenuAnimation : MonoBehaviour
{
    // ───────────────────────── General ─────────────────────────
    [FoldoutGroup("General"), Tooltip("Play automatically when the scene starts.")]
    public bool playOnStart = true;

    [FoldoutGroup("General"), Tooltip("Wait before anything happens.")]
    public float startDelay = 0.2f;

    [FoldoutGroup("General"), Tooltip("Keep animating when Time.timeScale = 0.")]
    public bool ignoreTimeScale = true;

    [FoldoutGroup("General"), Tooltip("If the menu was reached through the cloud transition, wait for the clouds to open before playing.")]
    public bool waitForCloudTransition = true;

    [FoldoutGroup("General"), Tooltip("On = start while the clouds are opening. Off = wait until they're fully open.")]
    public bool startWhileCloudsOpen = true;

    // ───────────────────────── Logo ─────────────────────────
    [FoldoutGroup("Logo")]
    public RectTransform logo;

    [FoldoutGroup("Logo"), Tooltip("Offset from the middle of the screen.")]
    public Vector2 logoCenterOffset = Vector2.zero;

    [FoldoutGroup("Logo"), Tooltip("Size while in the middle (1 = normal size).")]
    public float logoCenterScale = 1.3f;

    [FoldoutGroup("Logo"), Tooltip("Size it pops in from (1 = normal size).")]
    public float logoStartScale = 0.3f;

    [FoldoutGroup("Logo"), Tooltip("Extra Z tilt when it pops in. It straightens to its normal rotation.")]
    public float logoStartRotation = -10f;

    [FoldoutGroup("Logo")] public float logoAppearDuration = 0.6f;
    [FoldoutGroup("Logo")] public Ease logoAppearEase = Ease.OutBack;

    [FoldoutGroup("Logo"), Tooltip("How long it stays in the middle.")]
    public float logoHoldTime = 0.8f;

    [FoldoutGroup("Logo")] public float logoMoveDuration = 0.7f;
    [FoldoutGroup("Logo")] public Ease logoMoveEase = Ease.InOutCubic;

    [FoldoutGroup("Logo")] public AudioClip[] logoAppearSfx;
    [FoldoutGroup("Logo")] public AudioClip[] logoMoveSfx;

    // ───────────────────────── Panel ─────────────────────────
    [FoldoutGroup("Panel"), Tooltip("The panel that fades while the logo moves.")]
    public GameObject panel;

    [FoldoutGroup("Panel"), Range(0f, 1f), Tooltip("Alpha at the start. 1 → 0 = fade away (default). 0 → 1 = fade in.")]
    public float panelStartAlpha = 1f;

    [FoldoutGroup("Panel"), Range(0f, 1f), Tooltip("Alpha at the end.")]
    public float panelEndAlpha = 0f;

    [FoldoutGroup("Panel"), Tooltip("Seconds relative to the logo starting to move. Negative = earlier.")]
    public float panelFadeOffset = 0f;

    [FoldoutGroup("Panel")] public float panelFadeDuration = 0.7f;
    [FoldoutGroup("Panel")] public Ease panelFadeEase = Ease.OutQuad;

    [FoldoutGroup("Panel"), Tooltip("Turn the panel off when it ends fully invisible (so it can't block clicks).")]
    public bool disablePanelWhenInvisible = true;

    // ───────────────────────── Buttons ─────────────────────────
    [FoldoutGroup("Buttons"), Tooltip("In the order they should appear.")]
    public RectTransform[] buttons;

    [FoldoutGroup("Buttons"), Tooltip("When the buttons start, relative to the logo + panel finishing. Negative = overlap.")]
    public float buttonsOffset = 0.05f;

    [FoldoutGroup("Buttons"), Tooltip("Time between each button.")]
    public float buttonsStagger = 0.1f;

    [FoldoutGroup("Buttons")] public float buttonsDuration = 0.4f;

    [FoldoutGroup("Buttons"), Tooltip("Where each button starts, relative to its resting spot.")]
    public Vector2 buttonsStartOffset = new Vector2(0f, -100f);

    [FoldoutGroup("Buttons"), Tooltip("Size it pops in from (1 = normal size).")]
    public float buttonsStartScale = 0.6f;

    [FoldoutGroup("Buttons")] public Ease buttonsEase = Ease.OutBack;

    [FoldoutGroup("Buttons")] public AudioClip[] buttonSfx;

    [FoldoutGroup("Buttons"), Tooltip("On = sound for every button. Off = once.")]
    public bool buttonSfxEach = true;

    // ───────────────────────── Logo Idle ─────────────────────────
    [FoldoutGroup("Logo Idle"), Tooltip("Gentle sway / float / breathe on the logo after the intro.")]
    public bool logoIdle = true;

    [FoldoutGroup("Logo Idle"), ShowIf(nameof(logoIdle)), Tooltip("Seconds to ease the idle in.")]
    public float idleBlendIn = 0.6f;

    [FoldoutGroup("Logo Idle"), ShowIf(nameof(logoIdle)), Tooltip("Max tilt in degrees. 0 = off.")]
    public float idleSwayAngle = 1.5f;
    [FoldoutGroup("Logo Idle"), ShowIf(nameof(logoIdle))] public float idleSwaySpeed = 0.3f;

    [FoldoutGroup("Logo Idle"), ShowIf(nameof(logoIdle)), Tooltip("Float up/down in pixels. 0 = off.")]
    public float idleBobHeight = 8f;
    [FoldoutGroup("Logo Idle"), ShowIf(nameof(logoIdle))] public float idleBobSpeed = 0.45f;

    [FoldoutGroup("Logo Idle"), ShowIf(nameof(logoIdle)), Tooltip("Grow/shrink amount (0.02 = 2%). 0 = off.")]
    public float idleBreatheAmount = 0.02f;
    [FoldoutGroup("Logo Idle"), ShowIf(nameof(logoIdle))] public float idleBreatheSpeed = 0.35f;

    // ───────────────────────── Events ─────────────────────────
    [FoldoutGroup("Events")]
    public UnityEvent onIntroFinished;

    // ───────────────────────── Runtime ─────────────────────────
    private class BaseState
    {
        public Vector2 pos;
        public Vector3 scale;
        public Quaternion rot;
        public CanvasGroup group;
    }

    private readonly Dictionary<RectTransform, BaseState> bases = new Dictionary<RectTransform, BaseState>();
    private CanvasGroup panelGroup;
    private bool layoutSettled;
    private Sequence seq;

    private bool idling;
    private float idleTime;
    private float idleWeight;

    public bool IsPlaying => seq != null && seq.IsActive();

    private System.Action cloudHandler;

    private void Start()
    {
        if (!playOnStart) return;

        if (waitForCloudTransition && TransitionScript.IsChangingScene && TransitionScript.Instance != null)
        {
            // Build it hidden now (so nothing flashes), play when the clouds open
            Build(true);

            cloudHandler = () =>
            {
                StopWaitingForClouds();
                seq?.Play();
            };

            if (startWhileCloudsOpen) TransitionScript.SceneRevealStarted += cloudHandler;
            else TransitionScript.SceneRevealFinished += cloudHandler;
            return;
        }

        Play();
    }

    void StopWaitingForClouds()
    {
        if (cloudHandler == null) return;
        TransitionScript.SceneRevealStarted -= cloudHandler;
        TransitionScript.SceneRevealFinished -= cloudHandler;
        cloudHandler = null;
    }

    private void OnDisable()
    {
        StopWaitingForClouds();
        seq?.Kill();
        seq = null;
        idling = false;
    }

    private void OnDestroy()
    {
        seq?.Kill();
    }

    // ───────────────────────── Public API ─────────────────────────

    /// Plays the whole intro from the start.
    [FoldoutGroup("Debug"), ButtonGroup("Debug/Row"), Button("▶ Play", ButtonSizes.Medium), EnableIf("@UnityEngine.Application.isPlaying")]
    public void Play()
    {
        StopWaitingForClouds();
        Build(false);
    }

    void Build(bool paused)
    {
        seq?.Kill();
        seq = null;
        StopIdle();

        if (!layoutSettled)
        {
            Canvas.ForceUpdateCanvases();
            layoutSettled = true;
        }

        CacheAll();
        SnapToEnd(); // start from the clean layout

        seq = DOTween.Sequence()
            .SetUpdate(ignoreTimeScale)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable);

        float t = startDelay;
        float moveStart = t;
        float end = t;

        // 1) Logo
        if (logo != null)
        {
            BaseState b = Get(logo);

            logo.anchoredPosition = CenterPos(logo, b.pos) + logoCenterOffset;
            logo.localScale = b.scale * logoStartScale;
            logo.localRotation = b.rot * Quaternion.Euler(0f, 0f, logoStartRotation);
            b.group.alpha = 0f;

            seq.InsertCallback(t, () => PlaySfx(logoAppearSfx));
            seq.Insert(t, logo.DOScale(b.scale * logoCenterScale, logoAppearDuration).SetEase(logoAppearEase));
            seq.Insert(t, logo.DOLocalRotateQuaternion(b.rot, logoAppearDuration).SetEase(logoAppearEase));
            seq.Insert(t, b.group.DOFade(1f, logoAppearDuration * 0.5f));
            t += logoAppearDuration + logoHoldTime;

            moveStart = t;
            seq.InsertCallback(t, () => PlaySfx(logoMoveSfx));
            seq.Insert(t, logo.DOAnchorPos(b.pos, logoMoveDuration).SetEase(logoMoveEase));
            seq.Insert(t, logo.DOScale(b.scale, logoMoveDuration).SetEase(logoMoveEase));
            end = t + logoMoveDuration;
        }

        // 2) Panel fades along with the logo moving
        if (panel != null)
        {
            panel.SetActive(true);
            panelGroup.alpha = panelStartAlpha;
            panelGroup.blocksRaycasts = true;

            float fadeAt = Mathf.Max(0f, moveStart + panelFadeOffset);
            seq.Insert(fadeAt, panelGroup.DOFade(panelEndAlpha, panelFadeDuration).SetEase(panelFadeEase));
            seq.InsertCallback(fadeAt + panelFadeDuration, ApplyPanelEndState);
            end = Mathf.Max(end, fadeAt + panelFadeDuration);
        }

        // 3) Buttons
        float buttonsEnd = AddButtons(end + buttonsOffset);
        end = Mathf.Max(end, buttonsEnd);

        // 4) Done
        seq.InsertCallback(end, () =>
        {
            StartIdle();
            onIntroFinished?.Invoke();
        });

        if (paused) seq.Pause();
    }

    /// Jumps straight to the finished menu.
    [FoldoutGroup("Debug"), ButtonGroup("Debug/Row"), Button("⏭ Skip", ButtonSizes.Medium), EnableIf("@UnityEngine.Application.isPlaying")]
    public void Skip()
    {
        if (seq != null && seq.IsActive()) seq.Complete(true);
    }

    [FoldoutGroup("Debug"), ButtonGroup("Debug/Row"), Button("↺ Reset", ButtonSizes.Medium), EnableIf("@UnityEngine.Application.isPlaying")]
    public void ResetToEnd()
    {
        seq?.Kill();
        seq = null;
        StopIdle();
        CacheAll();
        SnapToEnd();
    }

    // ───────────────────────── Steps ─────────────────────────

    float AddButtons(float startTime)
    {
        if (buttons == null || buttons.Length == 0) return startTime;

        float start = Mathf.Max(0f, startTime);
        float end = start;
        int n = 0;

        if (!buttonSfxEach)
            seq.InsertCallback(start, () => PlaySfx(buttonSfx));

        foreach (RectTransform rt in buttons)
        {
            if (rt == null) continue;

            BaseState b = Get(rt);

            // Hidden start pose
            rt.anchoredPosition = b.pos + buttonsStartOffset;
            rt.localScale = b.scale * buttonsStartScale;
            b.group.alpha = 0f;
            b.group.blocksRaycasts = false;

            float at = start + buttonsStagger * n;
            n++;

            if (buttonSfxEach)
                seq.InsertCallback(at, () => PlaySfx(buttonSfx));

            seq.Insert(at, rt.DOAnchorPos(b.pos, buttonsDuration).SetEase(buttonsEase));
            seq.Insert(at, rt.DOScale(b.scale, buttonsDuration).SetEase(buttonsEase));
            seq.Insert(at, b.group.DOFade(1f, buttonsDuration * 0.6f));
            seq.InsertCallback(at + buttonsDuration, () => b.group.blocksRaycasts = true);

            end = Mathf.Max(end, at + buttonsDuration);
        }

        return end;
    }

    // ───────────────────────── Logo idle ─────────────────────────

    void StartIdle()
    {
        if (!logoIdle || logo == null) return;
        idling = true;
        idleTime = 0f;
        idleWeight = 0f;
    }

    void StopIdle()
    {
        if (!idling) return;
        idling = false;

        if (logo != null && bases.TryGetValue(logo, out BaseState b))
        {
            logo.anchoredPosition = b.pos;
            logo.localRotation = b.rot;
            logo.localScale = b.scale;
        }
    }

    private void Update()
    {
        if (!idling || logo == null || !bases.TryGetValue(logo, out BaseState b)) return;

        float dt = ignoreTimeScale ? Time.unscaledDeltaTime : Time.deltaTime;
        idleTime += dt;
        idleWeight = idleBlendIn > 0f ? Mathf.Min(1f, idleWeight + dt / idleBlendIn) : 1f;
        float w = Mathf.SmoothStep(0f, 1f, idleWeight);

        const float TAU = Mathf.PI * 2f;
        float sway = Mathf.Sin(idleTime * idleSwaySpeed * TAU) * idleSwayAngle * w;
        float bob = Mathf.Sin(idleTime * idleBobSpeed * TAU) * idleBobHeight * w;
        float breathe = 1f + Mathf.Sin(idleTime * idleBreatheSpeed * TAU) * idleBreatheAmount * w;

        logo.anchoredPosition = b.pos + new Vector2(0f, bob);
        logo.localRotation = b.rot * Quaternion.Euler(0f, 0f, sway);
        logo.localScale = b.scale * breathe;
    }

    // ───────────────────────── Helpers ─────────────────────────

    void CacheAll()
    {
        if (logo != null) Get(logo);
        if (buttons != null) foreach (RectTransform rt in buttons) if (rt != null) Get(rt);

        if (panel != null && panelGroup == null)
        {
            panelGroup = panel.GetComponent<CanvasGroup>();
            if (panelGroup == null) panelGroup = panel.AddComponent<CanvasGroup>();
        }
    }

    BaseState Get(RectTransform rt)
    {
        if (bases.TryGetValue(rt, out BaseState b)) return b;

        b = new BaseState
        {
            pos = rt.anchoredPosition,
            scale = rt.localScale,
            rot = rt.localRotation,
            group = rt.GetComponent<CanvasGroup>()
        };
        if (b.group == null) b.group = rt.gameObject.AddComponent<CanvasGroup>();

        bases[rt] = b;
        return b;
    }

    /// Everything in its final place.
    void SnapToEnd()
    {
        foreach (KeyValuePair<RectTransform, BaseState> pair in bases)
        {
            RectTransform rt = pair.Key;
            if (rt == null) continue;

            BaseState b = pair.Value;
            rt.DOKill();
            rt.anchoredPosition = b.pos;
            rt.localScale = b.scale;
            rt.localRotation = b.rot;
            b.group.alpha = 1f;
            b.group.blocksRaycasts = true;
        }

        if (panel != null && panelGroup != null)
        {
            panelGroup.DOKill();
            panel.SetActive(true);
            panelGroup.alpha = panelEndAlpha;
            ApplyPanelEndState();
        }
    }

    void ApplyPanelEndState()
    {
        if (panel == null || panelGroup == null) return;

        bool invisible = panelEndAlpha <= 0.001f;
        panelGroup.blocksRaycasts = !invisible;
        if (invisible && disablePanelWhenInvisible) panel.SetActive(false);
    }

    /// anchoredPosition that puts this RectTransform in the middle of the screen.
    static Vector2 CenterPos(RectTransform rt, Vector2 fallback)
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

    static void PlaySfx(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0 || AudioManager.Instance == null) return;
        AudioClip clip = clips[Random.Range(0, clips.Length)];
        if (clip != null) AudioManager.Instance.PlaySFX(clip);
    }
}
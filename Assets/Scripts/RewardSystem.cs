using DG.Tweening;
using Sirenix.OdinInspector;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
public class Reward
{
    public string rewardName;
    public Texture rewardImage;
    public GameObject rewardObject;
    public bool isCollected;
    public AudioClip popSound; // optional, overrides the default pop sound

    // runtime only
    [System.NonSerialized] public bool cached;
    [System.NonSerialized] public Vector3 baseScale;
    [System.NonSerialized] public Quaternion baseRotation;
}

public class RewardSystem : MonoBehaviour
{
    public static RewardSystem Instance;

    public RewardPanelScript rewardPanel;
    public List<Reward> rewards = new List<Reward>();

    const string Anim = "Show Rewards Animation";

    [FoldoutGroup(Anim)] public bool useUnscaledTime = true;
    [FoldoutGroup(Anim)] public Color lockedColor = Color.black;
    [FoldoutGroup(Anim)] public Color collectedColor = Color.white;

    [FoldoutGroup(Anim), Tooltip("Wait before the first collected reward animates.")]
    public float startDelay = 0.5f;
    [FoldoutGroup(Anim), Tooltip("Time between each collected reward starting.")]
    public float delayBetweenItems = 0.3f;

    [FoldoutGroup(Anim), Tooltip("Black -> white fade time.")]
    public float colorDuration = 0.25f;
    [FoldoutGroup(Anim)] public Ease colorEase = Ease.OutQuad;

    [FoldoutGroup(Anim)] public float popDuration = 0.4f;
    [FoldoutGroup(Anim), Tooltip("1.35 = grows 35% at the peak.")]
    public float popScale = 1.35f;
    [FoldoutGroup(Anim)] public int popVibrato = 6;
    [FoldoutGroup(Anim), Range(0f, 1f)] public float popElasticity = 0.5f;

    [FoldoutGroup(Anim), Tooltip("Delay after the pop starts before shaking.")]
    public float shakeDelay = 0.15f;
    [FoldoutGroup(Anim)] public float shakeDuration = 0.4f;
    [FoldoutGroup(Anim), Tooltip("Max rotation in degrees.")]
    public float shakeAngle = 15f;
    [FoldoutGroup(Anim)] public int shakeVibrato = 12;
    [FoldoutGroup(Anim), Range(0f, 90f), Tooltip("0 = clean left/right wiggle, higher = messier.")]
    public float shakeRandomness = 0f;

    [FoldoutGroup(Anim)] public AudioClip defaultPopSound;

    // ───────────────────────── Intro (title + panel) ─────────────────────────
    const string Intro = "Intro (Title + Panel)";

    [FoldoutGroup(Intro), Tooltip("Play the title + panel intro before the rewards pop.")]
    public bool playIntro = true;

    [FoldoutGroup(Intro), Tooltip("The 'Congratulations!' text (or its parent).")]
    public RectTransform titleText;

    [FoldoutGroup(Intro), Tooltip("The dark panel covering the rewards. Fades away while the title moves up.")]
    public GameObject fadePanel;

    [FoldoutGroup(Intro + "/Title"), Tooltip("Offset from the middle of the screen.")]
    public Vector2 titleCenterOffset = Vector2.zero;
    [FoldoutGroup(Intro + "/Title"), Tooltip("Size while in the middle (1 = normal size).")]
    public float titleCenterScale = 1.3f;
    [FoldoutGroup(Intro + "/Title"), Tooltip("Size it pops in from (1 = normal size).")]
    public float titleStartScale = 0.3f;
    [FoldoutGroup(Intro + "/Title")] public float titleAppearDuration = 0.45f;
    [FoldoutGroup(Intro + "/Title")] public Ease titleAppearEase = Ease.OutBack;
    [FoldoutGroup(Intro + "/Title"), Tooltip("How long it stays in the middle.")]
    public float titleHoldTime = 0.8f;
    [FoldoutGroup(Intro + "/Title")] public float titleMoveDuration = 0.6f;
    [FoldoutGroup(Intro + "/Title")] public Ease titleMoveEase = Ease.InOutCubic;
    [FoldoutGroup(Intro + "/Title")] public AudioClip titleAppearSound;
    [FoldoutGroup(Intro + "/Title")] public AudioClip titleMoveSound;

    [FoldoutGroup(Intro + "/Panel"), Range(0f, 1f), Tooltip("Panel alpha at the start.")]
    public float panelStartAlpha = 1f;
    [FoldoutGroup(Intro + "/Panel"), Tooltip("Seconds relative to the title starting to move. Negative = fade earlier.")]
    public float panelFadeOffset = 0f;
    [FoldoutGroup(Intro + "/Panel")] public float panelFadeDuration = 0.6f;
    [FoldoutGroup(Intro + "/Panel")] public Ease panelFadeEase = Ease.OutQuad;
    [FoldoutGroup(Intro + "/Panel"), Tooltip("Turn the panel off once it's faded out.")]
    public bool disablePanelAfterFade = true;

    [FoldoutGroup(Intro), Tooltip("When the rewards start popping, relative to the end of the intro (plus Start Delay). Negative = overlap.")]
    public float rewardsOffset = 0f;

    // ───────────────────────── Particles ─────────────────────────
    const string Fx = "Particles";

    [FoldoutGroup(Fx), Tooltip("Played when ShowRewards starts (e.g. confetti). Add as many as you like.")]
    public ParticleSystem[] startParticles;

    [FoldoutGroup(Fx), Tooltip("Seconds after ShowRewards starts.")]
    public float particleDelay = 0f;

    [FoldoutGroup(Fx), Tooltip("Clear old particles before playing so it always starts fresh.")]
    public bool clearBeforePlay = true;

    [FoldoutGroup(Fx)] public AudioClip particleSound;

    [FoldoutGroup(Fx), Button("▶ Play Particles"), EnableIf("@UnityEngine.Application.isPlaying")]
    public void PlayStartParticles()
    {
        if (startParticles == null) return;

        foreach (ParticleSystem ps in startParticles)
        {
            if (ps == null) continue;
            if (!ps.gameObject.activeSelf) ps.gameObject.SetActive(true);
            if (clearBeforePlay) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play(true);
        }

        PlaySound(particleSound);
    }

    void StopStartParticles()
    {
        if (startParticles == null) return;
        foreach (ParticleSystem ps in startParticles)
            if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    // ───────────────────────── End Buttons ─────────────────────────
    const string Btn = "End Buttons";

    [FoldoutGroup(Btn), Tooltip("Shown after the rewards are revealed, in this order (e.g. Back To Menu, Retry, Quit). Not clickable until they've landed.")]
    public RectTransform[] endButtons;

    [FoldoutGroup(Btn), Tooltip("Wait after the last reward finishes. Negative = overlap.")]
    public float buttonsDelay = 0.3f;
    [FoldoutGroup(Btn), Tooltip("Time between each button.")]
    public float buttonsStagger = 0.12f;
    [FoldoutGroup(Btn)] public float buttonsDuration = 0.35f;
    [FoldoutGroup(Btn), Tooltip("Where each button starts, relative to its resting spot.")]
    public Vector2 buttonsOffset = new Vector2(0f, -80f);
    [FoldoutGroup(Btn), Tooltip("Size it pops in from (1 = normal size).")]
    public float buttonsStartScale = 0.6f;
    [FoldoutGroup(Btn)] public Ease buttonsEase = Ease.OutBack;
    [FoldoutGroup(Btn)] public AudioClip buttonAppearSound;
    [FoldoutGroup(Btn), Tooltip("On = sound for every button. Off = once.")]
    public bool buttonSoundEach = true;

    private class ButtonBase
    {
        public Vector2 pos;
        public Vector3 scale;
        public CanvasGroup group;
    }
    private readonly Dictionary<RectTransform, ButtonBase> buttonBases = new Dictionary<RectTransform, ButtonBase>();

    ButtonBase GetButtonBase(RectTransform rt)
    {
        if (buttonBases.TryGetValue(rt, out ButtonBase b)) return b;

        b = new ButtonBase
        {
            pos = rt.anchoredPosition,
            scale = rt.localScale,
            group = rt.GetComponent<CanvasGroup>()
        };
        if (b.group == null) b.group = rt.gameObject.AddComponent<CanvasGroup>();

        buttonBases[rt] = b;
        return b;
    }

    void AddEndButtons(Sequence s, float afterTime)
    {
        if (endButtons == null || endButtons.Length == 0) return;

        float start = Mathf.Max(0f, afterTime + buttonsDelay);
        int n = 0;

        if (!buttonSoundEach)
            s.InsertCallback(start, () => PlaySound(buttonAppearSound));

        foreach (RectTransform rt in endButtons)
        {
            if (rt == null) continue;

            rt.gameObject.SetActive(true);
            ButtonBase b = GetButtonBase(rt);

            // Hidden start pose
            rt.DOKill();
            rt.anchoredPosition = b.pos + buttonsOffset;
            rt.localScale = b.scale * buttonsStartScale;
            b.group.alpha = 0f;
            b.group.blocksRaycasts = false;

            float at = start + buttonsStagger * n;
            n++;

            if (buttonSoundEach)
                s.InsertCallback(at, () => PlaySound(buttonAppearSound));

            s.Insert(at, rt.DOAnchorPos(b.pos, buttonsDuration).SetEase(buttonsEase));
            s.Insert(at, rt.DOScale(b.scale, buttonsDuration).SetEase(buttonsEase));
            s.Insert(at, b.group.DOFade(1f, buttonsDuration * 0.6f));
            s.InsertCallback(at + buttonsDuration, () => b.group.blocksRaycasts = true);
        }
    }

    /// Buttons in place, visible and clickable.
    void SnapEndButtons()
    {
        if (endButtons == null) return;

        foreach (RectTransform rt in endButtons)
        {
            if (rt == null) continue;

            rt.gameObject.SetActive(true);
            ButtonBase b = GetButtonBase(rt);
            rt.DOKill();
            rt.anchoredPosition = b.pos;
            rt.localScale = b.scale;
            b.group.alpha = 1f;
            b.group.blocksRaycasts = true;
        }
    }

    // intro runtime
    private bool titleCached;
    private Vector2 titleBasePos;
    private Vector3 titleBaseScale;
    private CanvasGroup titleGroup;
    private CanvasGroup panelGroup;

    private Sequence showSequence;

    public int CollectedCount
    {
        get
        {
            int count = 0;
            foreach (var reward in rewards)
                if (reward.isCollected) count++;
            return count;
        }
    }

    void Awake()
    {
        Instance = this;
    }

    public bool Collect(int index)
    {
        if (index < 0 || index >= rewards.Count)
        {
            Debug.LogWarning($"Reward index {index} doesn't exist in the RewardSystem list");
            return false;
        }

        Reward reward = rewards[index];

        if (reward.isCollected)
            return false;

        reward.isCollected = true;

        if (rewardPanel != null)
            rewardPanel.ShowReward(reward.rewardImage, reward.rewardName);
        else
            Debug.LogWarning("RewardPanelScript is not assigned in RewardSystem");

        return true;
    }

    [Button("Test Collect")]
    void TestCollect(int index)
    {
        Collect(index);
    }

    /// <summary>
    /// All rewards are shown. Not collected = black. Collected = black -> white with pop + shake, one by one.
    /// </summary>
    [Button("Show Rewards")]
    public void ShowRewards()
    {
        KillSequence();

        foreach (var reward in rewards)
        {
            if (reward.rewardObject == null) continue;
            reward.rewardObject.SetActive(true);
            CacheBase(reward);
            ResetTransform(reward);
            SetColor(reward, lockedColor);
        }

        // Tweens only run in Play Mode.
        if (!Application.isPlaying)
        {
            ShowRewardsInstant();
            return;
        }

        showSequence = DOTween.Sequence()
            .SetUpdate(useUnscaledTime)
            .SetLink(gameObject);

        // Particles at the start
        showSequence.InsertCallback(Mathf.Max(0f, particleDelay), PlayStartParticles);

        // Title in the middle -> moves up, panel fades away, THEN the rewards pop
        float introEnd = AddIntro(showSequence);
        float at = Mathf.Max(0f, introEnd + rewardsOffset) + startDelay;
        float rewardsEnd = introEnd; // when the last reward finishes animating
        foreach (var reward in rewards)
        {
            if (reward.rewardObject == null || !reward.isCollected) continue;

            Reward r = reward; // capture for lambdas
            Transform t = r.rewardObject.transform;

            // Sound
            showSequence.InsertCallback(at, () =>
                PlaySound(r.popSound != null ? r.popSound : defaultPopSound));

            // Black -> White
            showSequence.Insert(at,
                DOTween.To(() => lockedColor, c => SetColor(r, c), collectedColor, colorDuration)
                       .SetEase(colorEase));

            // Pop
            showSequence.Insert(at,
                t.DOPunchScale(r.baseScale * (popScale - 1f), popDuration, popVibrato, popElasticity));

            // Shake
            showSequence.Insert(at + shakeDelay,
                t.DOShakeRotation(shakeDuration, new Vector3(0f, 0f, shakeAngle), shakeVibrato, shakeRandomness, true));

            rewardsEnd = Mathf.Max(rewardsEnd,
                Mathf.Max(at + popDuration, at + colorDuration, at + shakeDelay + shakeDuration));

            at += delayBetweenItems;
        }

        // Buttons appear after the rewards are revealed
        AddEndButtons(showSequence, rewardsEnd);

        showSequence.OnComplete(() => ShowRewardsInstant(killSequence: false));
    }

    /// <summary>Same result as ShowRewards but with no animation.</summary>
    [Button("Show Rewards (Instant)")]
    public void ShowRewardsInstant()
    {
        ShowRewardsInstant(true);
    }

    void ShowRewardsInstant(bool killSequence)
    {
        if (killSequence) KillSequence();

        SnapIntroToEnd();
        SnapEndButtons();

        foreach (var reward in rewards)
        {
            if (reward.rewardObject == null) continue;
            reward.rewardObject.SetActive(true);
            CacheBase(reward);
            ResetTransform(reward);
            SetColor(reward, reward.isCollected ? collectedColor : lockedColor);
        }
    }

    // ---------------- intro ----------------

    /// Adds the title + panel intro to the sequence. Returns when it ends.
    float AddIntro(Sequence s)
    {
        if (!playIntro || (titleText == null && fadePanel == null))
        {
            SnapIntroToEnd();
            return 0f;
        }

        CacheIntro();

        float t = 0f;
        float moveStart = 0f;
        float end = 0f;

        // Title: hidden in the middle -> pop in -> hold -> move up
        if (titleText != null)
        {
            RectTransform rt = titleText;
            rt.anchoredPosition = CenterPos(rt, titleBasePos) + titleCenterOffset;
            rt.localScale = titleBaseScale * titleStartScale;
            titleGroup.alpha = 0f;

            s.InsertCallback(t, () => PlaySound(titleAppearSound));
            s.Insert(t, rt.DOScale(titleBaseScale * titleCenterScale, titleAppearDuration).SetEase(titleAppearEase));
            s.Insert(t, titleGroup.DOFade(1f, titleAppearDuration * 0.5f));
            t += titleAppearDuration + titleHoldTime;

            moveStart = t;
            s.InsertCallback(t, () => PlaySound(titleMoveSound));
            s.Insert(t, rt.DOAnchorPos(titleBasePos, titleMoveDuration).SetEase(titleMoveEase));
            s.Insert(t, rt.DOScale(titleBaseScale, titleMoveDuration).SetEase(titleMoveEase));
            end = t + titleMoveDuration;
        }

        // Panel: visible at the start -> fades away while the title moves up
        if (fadePanel != null)
        {
            fadePanel.SetActive(true);
            panelGroup.alpha = panelStartAlpha;
            panelGroup.blocksRaycasts = true;

            float fadeAt = Mathf.Max(0f, moveStart + panelFadeOffset);
            s.Insert(fadeAt, panelGroup.DOFade(0f, panelFadeDuration).SetEase(panelFadeEase));
            s.InsertCallback(fadeAt + panelFadeDuration, () =>
            {
                panelGroup.blocksRaycasts = false;
                if (disablePanelAfterFade) fadePanel.SetActive(false);
            });
            end = Mathf.Max(end, fadeAt + panelFadeDuration);
        }

        return end;
    }

    void CacheIntro()
    {
        if (titleText != null && !titleCached)
        {
            titleBasePos = titleText.anchoredPosition;
            titleBaseScale = titleText.localScale;
            titleGroup = titleText.GetComponent<CanvasGroup>();
            if (titleGroup == null) titleGroup = titleText.gameObject.AddComponent<CanvasGroup>();
            titleCached = true;
        }

        if (fadePanel != null && panelGroup == null)
        {
            panelGroup = fadePanel.GetComponent<CanvasGroup>();
            if (panelGroup == null) panelGroup = fadePanel.AddComponent<CanvasGroup>();
        }
    }

    /// Title in its place, panel faded away.
    void SnapIntroToEnd()
    {
        CacheIntro();

        if (titleText != null)
        {
            titleText.DOKill();
            titleText.anchoredPosition = titleBasePos;
            titleText.localScale = titleBaseScale;
            titleGroup.alpha = 1f;
        }

        if (fadePanel != null && playIntro)
        {
            panelGroup.DOKill();
            panelGroup.alpha = 0f;
            panelGroup.blocksRaycasts = false;
            if (disablePanelAfterFade) fadePanel.SetActive(false);
        }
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

    // ---------------- helpers ----------------

    void SetColor(Reward reward, Color color)
    {
        // Works for UI Image / RawImage (Graphic) and SpriteRenderer.
        if (reward.rewardObject.TryGetComponent(out Graphic graphic))
            graphic.color = color;
        else if (reward.rewardObject.TryGetComponent(out SpriteRenderer sr))
            sr.color = color;
        else
            Debug.LogWarning($"Reward '{reward.rewardName}' has no Image/RawImage/SpriteRenderer to tint", reward.rewardObject);
    }

    void CacheBase(Reward reward)
    {
        if (reward.cached) return;
        reward.baseScale = reward.rewardObject.transform.localScale;
        reward.baseRotation = reward.rewardObject.transform.localRotation;
        reward.cached = true;
    }

    void ResetTransform(Reward reward)
    {
        if (!reward.cached) return;
        reward.rewardObject.transform.localScale = reward.baseScale;
        reward.rewardObject.transform.localRotation = reward.baseRotation;
    }

    void KillSequence()
    {
        if (showSequence == null) return;
        showSequence.Kill();
        showSequence = null;

        foreach (var reward in rewards)
            if (reward.rewardObject != null) ResetTransform(reward);
    }

    void OnDisable()
    {
        KillSequence();
        StopStartParticles();
    }

    void PlaySound(AudioClip clip)
    {
        if (clip != null && AudioManager.Instance != null)
            AudioManager.Instance.PlaySFX(clip);
    }
}
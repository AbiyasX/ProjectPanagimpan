using UnityEngine;
using TMPro;
using DG.Tweening;
using Sirenix.OdinInspector;

public class RoundSystem : MonoBehaviour
{
    public static RoundSystem Instance { get; private set; }

    /// True from OpenRoundScreen until the round screen has finished.
    public bool IsShowing { get; private set; }

    /// Fired when the round transition ends (or is cut short).
    public event System.Action RoundScreenFinished;

    // ───────────────────────── References ─────────────────────────
    [FoldoutGroup("References")] public AudioClip roundStartSFX;
    [FoldoutGroup("References"), SerializeField] private GameObject roundUI;
    [FoldoutGroup("References"), SerializeField] private TextMeshProUGUI roundText;
    [FoldoutGroup("References"), SerializeField] private GameObject UIPop;
    [FoldoutGroup("References"), SerializeField] private ParticleSystem popParticles;
    [FoldoutGroup("References"), SerializeField] private string roundFormat = "Round {0}";

    // ───────────────────────── Finish ─────────────────────────
    [FoldoutGroup("Finish")]
    [Tooltip("Fire RoundScreenFinished this many seconds BEFORE the round screen is fully gone, so the next animation can overlap the outro. 0 = wait until it's completely gone.")]
    [SerializeField, Min(0f)] private float finishEarly = 0f;

    [FoldoutGroup("Finish")]
    [Tooltip("Runs when the round outro has finished. Hook ScenarioPicker.ShowRandomChoicesFromPool (or ReplayIntro) here.")]
    public UnityEngine.Events.UnityEvent onRoundScreenFinished;

    // ───────────────────────── Target ─────────────────────────
    [FoldoutGroup("Target Transform")]
    [Tooltip("If on, uses the scale/rotation UIPop has in the scene. If off, uses the values below.")]
    [SerializeField] private bool useSceneTransformAsTarget = true;

    [FoldoutGroup("Target Transform"), HideIf(nameof(useSceneTransformAsTarget))]
    [SerializeField] private Vector3 customTargetScale = Vector3.one;

    [FoldoutGroup("Target Transform"), HideIf(nameof(useSceneTransformAsTarget))]
    [SerializeField] private Vector3 customTargetRotation = Vector3.zero;

    // ───────────────────────── Intro ─────────────────────────
    [FoldoutGroup("Intro")]
    [SerializeField] private float introDelay = 0f;

    [FoldoutGroup("Intro"), Tooltip("Scale it starts from (multiplied by the target scale). 0 = from nothing.")]
    [SerializeField] private Vector3 introStartScale = Vector3.zero;

    [FoldoutGroup("Intro"), Min(0.01f)]
    [SerializeField] private float introScaleDuration = 0.8f;

    [FoldoutGroup("Intro")]
    [SerializeField] private bool introUseScaleCurve = false;

    [FoldoutGroup("Intro"), HideIf(nameof(introUseScaleCurve))]
    [SerializeField] private Ease introScaleEase = Ease.OutBack;

    [FoldoutGroup("Intro"), ShowIf(nameof(introUseScaleCurve))]
    [SerializeField] private AnimationCurve introScaleCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [FoldoutGroup("Intro/Spin")]
    [SerializeField] private bool introSpin = true;

    [FoldoutGroup("Intro/Spin"), ShowIf(nameof(introSpin)), Tooltip("Total degrees per axis. Y = sideways, X = flip forward, Z = roll.")]
    [SerializeField] private Vector3 introSpinDegrees = new Vector3(0f, 720f, 0f);

    [FoldoutGroup("Intro/Spin"), ShowIf(nameof(introSpin)), Min(0.01f)]
    [SerializeField] private float introSpinDuration = 0.8f;

    [FoldoutGroup("Intro/Spin"), ShowIf(nameof(introSpin)), Tooltip("Delay relative to the scale start.")]
    [SerializeField, Min(0f)] private float introSpinOffset = 0f;

    [FoldoutGroup("Intro/Spin"), ShowIf(nameof(introSpin))]
    [SerializeField] private bool introUseSpinCurve = false;

    [FoldoutGroup("Intro/Spin"), ShowIf("@introSpin && !introUseSpinCurve")]
    [SerializeField] private Ease introSpinEase = Ease.OutCubic;

    [FoldoutGroup("Intro/Spin"), ShowIf("@introSpin && introUseSpinCurve")]
    [SerializeField] private AnimationCurve introSpinCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    // ───────────────────────── Shake ─────────────────────────
    [FoldoutGroup("Shake")]
    [SerializeField] private bool doShake = true;

    [FoldoutGroup("Shake"), ShowIf(nameof(doShake))]
    [SerializeField] private float shakeDuration = 0.4f;

    [FoldoutGroup("Shake"), ShowIf(nameof(doShake))]
    [SerializeField] private float shakeStrength = 0.1f;

    [FoldoutGroup("Shake"), ShowIf(nameof(doShake))]
    [SerializeField] private int shakeVibrato = 10;

    [FoldoutGroup("Shake"), ShowIf(nameof(doShake)), Range(0, 180)]
    [SerializeField] private float shakeRandomness = 90f;

    // ───────────────────────── Hold ─────────────────────────
    [FoldoutGroup("Hold")]
    [SerializeField, Min(0f)] private float holdTime = 1f;

    [FoldoutGroup("Hold"), Tooltip("Gentle continuous wobble while holding.")]
    [SerializeField] private bool idleWobble = false;

    [FoldoutGroup("Hold"), ShowIf(nameof(idleWobble))]
    [SerializeField] private Vector3 idleWobbleAngles = new Vector3(0f, 10f, 0f);

    [FoldoutGroup("Hold"), ShowIf(nameof(idleWobble))]
    [SerializeField] private float idleWobbleSpeed = 0.5f;

    // ───────────────────────── Outro ─────────────────────────
    [FoldoutGroup("Outro"), Tooltip("If off, the round screen stays until CloseRoundScreen() is called.")]
    [SerializeField] private bool autoClose = true;

    [FoldoutGroup("Outro"), ShowIf(nameof(autoClose)), Min(0.01f)]
    [SerializeField] private float outroDuration = 0.4f;

    [FoldoutGroup("Outro"), ShowIf(nameof(autoClose))]
    [SerializeField] private Vector3 outroEndScale = Vector3.zero;

    [FoldoutGroup("Outro"), ShowIf(nameof(autoClose))]
    [SerializeField] private Ease outroScaleEase = Ease.InBack;

    [FoldoutGroup("Outro"), ShowIf(nameof(autoClose))]
    [SerializeField] private bool outroSpin = true;

    [FoldoutGroup("Outro"), ShowIf("@autoClose && outroSpin")]
    [SerializeField] private Vector3 outroSpinDegrees = new Vector3(0f, -360f, 0f);

    [FoldoutGroup("Outro"), ShowIf("@autoClose && outroSpin")]
    [SerializeField] private Ease outroSpinEase = Ease.InCubic;

    // ───────────────────────── Particles / Audio ─────────────────────────
    [FoldoutGroup("Particles & Audio")]
    [SerializeField] private bool playParticles = true;

    [FoldoutGroup("Particles & Audio"), ShowIf(nameof(playParticles)), Tooltip("Seconds after the animation starts.")]
    [SerializeField, Min(0f)] private float particleDelay = 0f;

    [FoldoutGroup("Particles & Audio")]
    [SerializeField, Min(0f)] private float sfxDelay = 0f;

    // ───────────────────────── General ─────────────────────────
    [FoldoutGroup("General"), Tooltip("Keep animating when Time.timeScale = 0 (e.g. paused).")]
    [SerializeField] private bool ignoreTimeScale = false;

    // ───────────────────────── Runtime ─────────────────────────
    private bool cached;
    private Vector3 sceneScale;
    private Quaternion sceneRotation;
    private Sequence roundSeq;
    private Tween idleTween;
    private System.Action pendingCallback;

    private Vector3 TargetScale => useSceneTransformAsTarget ? sceneScale : customTargetScale;
    private Quaternion TargetRotation => useSceneTransformAsTarget ? sceneRotation : Quaternion.Euler(customTargetRotation);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        CacheTarget();
    }

    private void CacheTarget()
    {
        if (cached || UIPop == null) return;
        sceneScale = UIPop.transform.localScale;
        sceneRotation = UIPop.transform.localRotation;
        cached = true;
    }

    [FoldoutGroup("Debug"), Button("Preview"), EnableIf("@UnityEngine.Application.isPlaying")]
    private void Preview(int round = 1) => OpenRoundScreen(round);

    /// Plays the round transition.
    public void OpenRoundScreen(int round) => OpenRoundScreen(round, null);

    /// Plays the round transition and calls onFinished when it's done.
    public void OpenRoundScreen(int round, System.Action onFinished)
    {
        CacheTarget();

        if (roundText != null)
            roundText.text = string.Format(roundFormat, round);

        // Cancel any previous round screen WITHOUT firing its finished event
        IsShowing = false;
        pendingCallback = null;
        KillTweens();

        IsShowing = true;
        pendingCallback = onFinished;

        roundUI.SetActive(true);
        Transform t = UIPop.transform;

        Vector3 targetScale = TargetScale;
        Quaternion targetRot = TargetRotation;

        t.localScale = Vector3.Scale(introStartScale, targetScale);
        t.localRotation = targetRot;

        roundSeq = DOTween.Sequence()
            .SetUpdate(ignoreTimeScale)
            .SetLink(roundUI, LinkBehaviour.KillOnDisable);

        if (introDelay > 0f) roundSeq.AppendInterval(introDelay);

        float introStart = roundSeq.Duration(false);

        // SFX + particles
        roundSeq.InsertCallback(introStart + sfxDelay, () =>
        {
            if (roundStartSFX != null && AudioManager.Instance != null)
                AudioManager.Instance.PlaySFX(roundStartSFX);
        });

        if (playParticles && popParticles != null)
        {
            roundSeq.InsertCallback(introStart + particleDelay, () =>
            {
                popParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                popParticles.Play(true);
            });
        }

        // Intro scale
        var scaleTween = t.DOScale(targetScale, introScaleDuration);
        if (introUseScaleCurve) scaleTween.SetEase(introScaleCurve);
        else scaleTween.SetEase(introScaleEase);
        roundSeq.Insert(introStart, scaleTween);

        // Intro spin
        float introEnd = introStart + introScaleDuration;
        if (introSpin && introSpinDegrees != Vector3.zero)
        {
            var spinTween = t.DOLocalRotate(introSpinDegrees, introSpinDuration, RotateMode.LocalAxisAdd);
            if (introUseSpinCurve) spinTween.SetEase(introSpinCurve);
            else spinTween.SetEase(introSpinEase);
            roundSeq.Insert(introStart + introSpinOffset, spinTween);
            introEnd = Mathf.Max(introEnd, introStart + introSpinOffset + introSpinDuration);
        }

        roundSeq.InsertCallback(introEnd, () => t.localRotation = targetRot);

        // Shake
        float cursor = introEnd;
        if (doShake && shakeDuration > 0f)
        {
            roundSeq.Insert(cursor, t.DOShakeScale(shakeDuration, shakeStrength, shakeVibrato, shakeRandomness));
            cursor += shakeDuration;
        }

        // Hold (+ optional wobble)
        if (idleWobble)
            roundSeq.InsertCallback(cursor, () => StartIdleWobble(t, targetRot));
        cursor += holdTime;

        // If killed early (e.g. roundUI disabled), still let listeners continue
        roundSeq.OnKill(NotifyFinished);

        if (!autoClose)
        {
            // Stay open until CloseRoundScreen(); keep the sequence alive so OnKill doesn't fire early
            roundSeq.AppendInterval(Mathf.Max(0f, cursor - roundSeq.Duration(false)));
            roundSeq.SetAutoKill(false);
            return;
        }

        // Outro
        roundSeq.InsertCallback(cursor, () =>
        {
            idleTween?.Kill();
            t.localRotation = targetRot;
        });

        roundSeq.Insert(cursor, t.DOScale(Vector3.Scale(outroEndScale, targetScale), outroDuration).SetEase(outroScaleEase));

        if (outroSpin && outroSpinDegrees != Vector3.zero)
            roundSeq.Insert(cursor, t.DOLocalRotate(outroSpinDegrees, outroDuration, RotateMode.LocalAxisAdd).SetEase(outroSpinEase));

        float end = cursor + outroDuration;
        roundSeq.InsertCallback(Mathf.Max(0f, end - finishEarly), NotifyFinished);

        roundSeq.OnComplete(() =>
        {
            t.localRotation = targetRot;
            roundUI.SetActive(false);
            NotifyFinished(); // safety, does nothing if already fired
        });
    }

    public void CloseRoundScreen()
    {
        KillTweens(); // fires NotifyFinished through OnKill if still showing
        CacheTarget();
        UIPop.transform.localScale = TargetScale;
        UIPop.transform.localRotation = TargetRotation;
        roundUI.SetActive(false);
        NotifyFinished();
    }

    private void NotifyFinished()
    {
        if (!IsShowing) return;
        IsShowing = false;

        System.Action cb = pendingCallback;
        pendingCallback = null;

        cb?.Invoke();
        RoundScreenFinished?.Invoke();
        onRoundScreenFinished?.Invoke();
    }

    private void StartIdleWobble(Transform t, Quaternion baseRot)
    {
        idleTween?.Kill();
        t.localRotation = baseRot * Quaternion.Euler(-idleWobbleAngles * 0.5f);
        idleTween = t.DOLocalRotateQuaternion(baseRot * Quaternion.Euler(idleWobbleAngles * 0.5f), idleWobbleSpeed)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetUpdate(ignoreTimeScale)
            .SetLink(roundUI, LinkBehaviour.KillOnDisable);
    }

    private void KillTweens()
    {
        roundSeq?.Kill();
        roundSeq = null;
        idleTween?.Kill();
        idleTween = null;
        if (popParticles != null)
            popParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void OnDestroy()
    {
        IsShowing = false;
        pendingCallback = null;
        KillTweens();
    }
}
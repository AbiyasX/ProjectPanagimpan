using System;
using System.Collections;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

public class TransitionScript : MonoBehaviour
{
    public static TransitionScript Instance { get; private set; }

    [Header("Clouds")]
    public GameObject leftCloud;
    public GameObject rightCloud;
    [Tooltip("MINIMUM time the screen stays covered. If loading takes longer, the clouds wait for it.")]
    public float holdTime = 0.6f;
    [Tooltip("Safety: open the clouds anyway if loading never reports done.")]
    public float maxLoadingTime = 10f;
    [Range(0.3f, 1f), Tooltip("How far through the close the screen already LOOKS fully covered. Loading starts here.")]
    public float coveredAt = 0.65f;
    public Ease closeEase = Ease.OutCubic;
    [Tooltip("OutQuad = clouds part immediately. InCubic = slow start (feels like a pause).")]
    public Ease openEase = Ease.OutQuad;

    [Header("Dark Panel")]
    [Tooltip("Full-screen Image behind the clouds.")]
    public Graphic fadePanel;
    [Range(0, 255), Tooltip("How dark the panel gets when the clouds are closed (0-255).")]
    public int panelMaxAlpha = 200;
    public Ease panelEase = Ease.OutQuad;

    [Header("Loading Image")]
    public Graphic loadingImage;
    public bool showLoading = true;
    public float loadingFadeDuration = 0.2f;
    [Tooltip("Seconds per full spin. 0 = no spin.")]
    public float spinDuration = 1f;
    public bool spinClockwise = true;
    [Tooltip("Small pop when the loading image appears. 0 = off.")]
    public float loadingPopScale = 0.2f;

    public bool IsPlaying { get; private set; }

    RectTransform leftRect;
    RectTransform rightRect;
    Vector2 leftClosedPos;
    Vector2 rightClosedPos;
    Vector3 loadingBaseScale = Vector3.one;
    bool initialized;
    Sequence seq;
    Tween spinTween;
    Coroutine coveredRoutine;
    bool closeDone;

    void Awake()
    {
        if (Instance == null) Instance = this;

        Init();
        leftRect.anchoredPosition = LeftOpenPos();
        rightRect.anchoredPosition = RightOpenPos();
        leftCloud.SetActive(false);
        rightCloud.SetActive(false);

        SetPanelAlpha(0f);
        if (fadePanel != null) fadePanel.gameObject.SetActive(false);
        HideLoadingInstant();
    }

    void OnDestroy()
    {
        seq?.Kill();
        spinTween?.Kill();
        if (Instance == this) Instance = null;
    }

    void Init()
    {
        if (initialized) return;
        initialized = true;

        leftRect = leftCloud.GetComponent<RectTransform>();
        rightRect = rightCloud.GetComponent<RectTransform>();

        leftClosedPos = leftRect.anchoredPosition;
        rightClosedPos = rightRect.anchoredPosition;

        if (loadingImage != null)
            loadingBaseScale = loadingImage.transform.localScale;
    }

    [Button]
    public void PlayTransitionAnimation(float duration, float delay = 0f)
    {
        PlayTransitionAnimation(duration, delay, null, null);
    }

    /// <summary>Simple version: onCovered runs instantly while covered.</summary>
    public void PlayTransitionAnimation(float duration, float delay, Action onCovered, Action onFinished = null)
    {
        PlayTransitionWithLoading(duration, delay, done =>
        {
            onCovered?.Invoke();
            done();
        }, onFinished);
    }

    /// <summary>
    /// Clouds close -> load(done) runs while covered -> clouds stay closed until you call done()
    /// AND holdTime has passed -> onOpening -> clouds open -> onFinished.
    /// </summary>
    public void PlayTransitionWithLoading(float duration, float delay, Action<Action> load, Action onFinished = null, Action onOpening = null)
    {
        Init();
        StopTransition();
        IsPlaying = true;
        closeDone = false;

        leftCloud.SetActive(true);
        rightCloud.SetActive(true);
        leftRect.anchoredPosition = LeftOpenPos();
        rightRect.anchoredPosition = RightOpenPos();

        if (fadePanel != null)
        {
            fadePanel.gameObject.SetActive(true);
            SetPanelAlpha(0f);
        }

        // ---- Close ----
        seq = DOTween.Sequence().AppendInterval(delay);
        seq.Append(leftRect.DOAnchorPos(leftClosedPos, duration).SetEase(closeEase))
           .Join(rightRect.DOAnchorPos(rightClosedPos, duration).SetEase(closeEase));
        if (fadePanel != null)
            seq.Join(fadePanel.DOFade(panelMaxAlpha / 255f, duration).SetEase(panelEase));

        // Start loading as soon as the screen looks covered, not when the tween ends
        seq.InsertCallback(delay + duration * coveredAt, () =>
            coveredRoutine = StartCoroutine(CoveredRoutine(duration, load, onFinished, onOpening)));

        seq.OnComplete(() =>
        {
            seq = null;
            closeDone = true;
        });
    }

    IEnumerator CoveredRoutine(float duration, Action<Action> load, Action onFinished, Action onOpening)
    {
        float coveredStart = Time.unscaledTime;
        bool useLoading = showLoading && loadingImage != null;

        // ---- Loading image in ----
        if (useLoading)
        {
            StartLoading();
            loadingImage.DOFade(1f, loadingFadeDuration);
            if (loadingPopScale > 0f)
                loadingImage.transform.DOPunchScale(loadingBaseScale * loadingPopScale, loadingFadeDuration * 2f, 6, 0.5f);
        }

        // ---- Load ----
        bool ready = false;
        try
        {
            if (load != null) load(() => ready = true);
            else ready = true;
        }
        catch (Exception e)
        {
            Debug.LogException(e, this);
            ready = true;
        }

        // Wait until loaded AND minimum hold passed AND clouds finished closing
        while (!ready || !closeDone || Time.unscaledTime - coveredStart < holdTime)
        {
            if (Time.unscaledTime - coveredStart > maxLoadingTime)
            {
                Debug.LogWarning("TransitionScript: loading took too long, opening anyway", this);
                closeDone = true;
                break;
            }
            yield return null;
        }

        coveredRoutine = null;

        // ---- Loading image out (at the same time as the clouds start opening) ----
        if (useLoading)
            loadingImage.DOFade(0f, loadingFadeDuration).OnComplete(HideLoadingInstant);

        onOpening?.Invoke();

        // ---- Open ----
        seq = DOTween.Sequence();
        seq.Append(leftRect.DOAnchorPos(LeftOpenPos(), duration).SetEase(openEase))
           .Join(rightRect.DOAnchorPos(RightOpenPos(), duration).SetEase(openEase));
        if (fadePanel != null)
            seq.Join(fadePanel.DOFade(0f, duration).SetEase(panelEase));

        seq.OnComplete(() =>
        {
            seq = null;
            leftCloud.SetActive(false);
            rightCloud.SetActive(false);
            if (fadePanel != null) fadePanel.gameObject.SetActive(false);
            IsPlaying = false;
            onFinished?.Invoke();
        });
    }

    void StopTransition()
    {
        seq?.Kill();
        seq = null;
        if (coveredRoutine != null)
        {
            StopCoroutine(coveredRoutine);
            coveredRoutine = null;
        }
        HideLoadingInstant();
        IsPlaying = false;
        closeDone = false;
    }

    // ---------------- Loading ----------------

    void StartLoading()
    {
        if (loadingImage == null) return;

        Transform t = loadingImage.transform;
        t.localScale = loadingBaseScale;
        t.localRotation = Quaternion.identity;
        SetAlpha(loadingImage, 0f);
        loadingImage.gameObject.SetActive(true);

        spinTween?.Kill();
        if (spinDuration > 0f)
        {
            float angle = spinClockwise ? -360f : 360f;
            spinTween = t.DOLocalRotate(new Vector3(0f, 0f, angle), spinDuration, RotateMode.FastBeyond360)
                         .SetEase(Ease.Linear)
                         .SetLoops(-1, LoopType.Incremental);
        }
    }

    void HideLoadingInstant()
    {
        spinTween?.Kill();
        spinTween = null;

        if (loadingImage == null) return;
        loadingImage.DOKill();
        loadingImage.transform.DOKill();
        loadingImage.transform.localScale = loadingBaseScale;
        loadingImage.transform.localRotation = Quaternion.identity;
        SetAlpha(loadingImage, 0f);
        loadingImage.gameObject.SetActive(false);
    }

    // ---------------- Helpers ----------------

    void SetPanelAlpha(float a)
    {
        if (fadePanel != null) SetAlpha(fadePanel, a);
    }

    static void SetAlpha(Graphic g, float a)
    {
        Color c = g.color;
        c.a = a;
        g.color = c;
    }

    Vector2 LeftOpenPos()
    {
        return leftClosedPos + Vector2.left * (GetParentWidth(leftRect) * 0.5f + leftRect.rect.width);
    }

    Vector2 RightOpenPos()
    {
        return rightClosedPos + Vector2.right * (GetParentWidth(rightRect) * 0.5f + rightRect.rect.width);
    }

    float GetParentWidth(RectTransform rect)
    {
        RectTransform parent = rect.parent as RectTransform;
        return parent != null ? parent.rect.width : Screen.width;
    }
}
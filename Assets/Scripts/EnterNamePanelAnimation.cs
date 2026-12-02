using DG.Tweening;
using TMPro;
using UnityEngine;

public class EnterNamePanelAnimation : MonoBehaviour
{
    public NameSetter NSetter;

    public GameObject transitionObject;

    public float dropDuration = 0.8f;
    public float okBounceScale = 0.15f;
    public float okBounceDuration = 0.25f;
    public float exitDuration = 0.5f;
    public float offscreenPadding = 50f;

    [Header("Move Up When Typing")]
    [Tooltip("The Enter Name field. Tapping it slides the panel up above the keyboard.")]
    public TMP_InputField nameInput;
    public bool moveUpWhenTyping = true;
    [Tooltip("Where the field goes while typing, as a height on the screen. 0 = bottom, 1 = top. 0.65 keeps it above most keyboards.")]
    [Range(0.3f, 0.9f)] public float fieldScreenHeight = 0.65f;
    public float moveUpDuration = 0.3f;
    public float moveDownDuration = 0.25f;
    public Ease moveUpEase = Ease.OutCubic;
    public Ease moveDownEase = Ease.OutCubic;

    [Header("Polaroid Idle")]
    [Tooltip("Only this object idles. The panel itself doesn't move.")]
    public RectTransform polaroid;
    public bool idleEnabled = true;
    [Tooltip("Seconds to ease the idle in, so it doesn't snap.")]
    public float idleBlendIn = 0.5f;

    [Tooltip("Max tilt left/right in degrees. 0 = off.")]
    public float swayAngle = 2f;
    [Tooltip("Sways per second.")]
    public float swaySpeed = 0.35f;

    [Tooltip("How far it floats up/down in pixels. 0 = off.")]
    public float bobHeight = 6f;
    [Tooltip("Bobs per second.")]
    public float bobSpeed = 0.5f;

    [Tooltip("How much it grows/shrinks (0.02 = 2%). 0 = off.")]
    public float breatheAmount = 0.015f;
    [Tooltip("Breaths per second.")]
    public float breatheSpeed = 0.4f;

    [Tooltip("Keep idling when Time.timeScale = 0.")]
    public bool idleIgnoreTimeScale = true;

    RectTransform rect;
    Canvas canvas;
    Vector2 centerPos;
    Vector3 baseScale;
    bool initialized;
    bool isExiting;
    Sequence seq;

    // move-up runtime
    Tween liftTween;
    bool lifted;

    // polaroid idle runtime
    Vector2 polaroidBasePos;
    Vector3 polaroidBaseScale;
    Quaternion polaroidBaseRot;
    bool idling;
    float idleTime;
    float idleWeight;

    void Awake()
    {
        Init();
        rect.anchoredPosition = AbovePos();
    }

    void Start()
    {
        PlayEnter();
    }

    void OnEnable()
    {
        if (nameInput == null) return;
        nameInput.onSelect.AddListener(OnNameFieldTapped);
        nameInput.onDeselect.AddListener(OnNameFieldDone);
        nameInput.onEndEdit.AddListener(OnNameFieldDone);
    }

    void OnDisable()
    {
        if (nameInput != null)
        {
            nameInput.onSelect.RemoveListener(OnNameFieldTapped);
            nameInput.onDeselect.RemoveListener(OnNameFieldDone);
            nameInput.onEndEdit.RemoveListener(OnNameFieldDone);
        }

        liftTween?.Kill();
        lifted = false;
        StopIdle();
    }

    void OnDestroy()
    {
        seq?.Kill();
        liftTween?.Kill();
    }

    void Init()
    {
        if (initialized) return;
        initialized = true;

        rect = transitionObject.GetComponent<RectTransform>();
        canvas = rect.GetComponentInParent<Canvas>();
        centerPos = rect.anchoredPosition;
        baseScale = rect.localScale;

        if (polaroid != null)
        {
            polaroidBasePos = polaroid.anchoredPosition;
            polaroidBaseScale = polaroid.localScale;
            polaroidBaseRot = polaroid.localRotation;
        }
    }

    public void PlayEnter()
    {
        Init();
        seq?.Kill();
        liftTween?.Kill();
        lifted = false;
        StopIdle();
        isExiting = false;

        rect.localScale = baseScale;
        rect.anchoredPosition = AbovePos();
        transitionObject.SetActive(true);

        seq = DOTween.Sequence()
            .Append(rect.DOAnchorPos(centerPos, dropDuration).SetEase(Ease.OutBounce))
            .OnComplete(StartIdle); // polaroid starts idling once the panel lands
    }

    public void PlayExit()
    {
        if (!NSetter.IsNameSet()) return;
        Init();
        if (isExiting) return;
        isExiting = true;

        StopIdle();
        seq?.Kill();
        liftTween?.Kill();
        lifted = false;
        rect.anchoredPosition = centerPos;

        seq = DOTween.Sequence()
            .Append(rect.DOPunchScale(baseScale * okBounceScale, okBounceDuration, 8, 0.6f))
            .Append(rect.DOAnchorPos(LeftPos(), exitDuration).SetEase(Ease.InBack))
            .OnComplete(() =>
            {
                rect.localScale = baseScale;
                isExiting = false;
            });
    }

    // ---------- Move up when typing ----------

    void OnNameFieldTapped(string _)
    {
        if (!moveUpWhenTyping || isExiting) return;
        Init();

        // Tapped while the panel is still dropping in: finish the drop first
        if (seq != null && seq.IsActive() && seq.IsPlaying()) seq.Complete(true);

        float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;

        // Where the field is on screen with the panel in its normal spot (pixels from the bottom)
        float currentLiftPx = (rect.anchoredPosition.y - centerPos.y) * scale;
        float fieldY = FieldCenterOnScreen() - currentLiftPx;

        float movePx = Screen.height * fieldScreenHeight - fieldY;
        if (movePx <= 0f) return; // already high enough

        lifted = true;
        liftTween?.Kill();
        liftTween = rect.DOAnchorPos(centerPos + new Vector2(0f, movePx / scale), moveUpDuration)
            .SetEase(moveUpEase)
            .SetUpdate(true);
    }

    void OnNameFieldDone(string _)
    {
        if (!lifted || isExiting) return;
        lifted = false;

        liftTween?.Kill();
        liftTween = rect.DOAnchorPos(centerPos, moveDownDuration)
            .SetEase(moveDownEase)
            .SetUpdate(true);
    }

    float FieldCenterOnScreen()
    {
        RectTransform field = (RectTransform)nameInput.transform;
        Vector3[] corners = new Vector3[4];
        field.GetWorldCorners(corners);
        Vector3 center = (corners[0] + corners[2]) * 0.5f;

        Camera cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        return RectTransformUtility.WorldToScreenPoint(cam, center).y;
    }

    // ---------- Polaroid idle ----------

    public void StartIdle()
    {
        if (!idleEnabled || polaroid == null || isExiting) return;

        idling = true;
        idleTime = 0f;
        idleWeight = 0f;
    }

    /// Stops the idle and puts the polaroid back in its normal pose.
    public void StopIdle()
    {
        idling = false;

        if (polaroid != null && initialized)
        {
            polaroid.anchoredPosition = polaroidBasePos;
            polaroid.localRotation = polaroidBaseRot;
            polaroid.localScale = polaroidBaseScale;
        }
    }

    void Update()
    {
        if (!idling || polaroid == null) return;

        float dt = idleIgnoreTimeScale ? Time.unscaledDeltaTime : Time.deltaTime;
        idleTime += dt;

        // Ease in so it starts smoothly
        idleWeight = idleBlendIn > 0f ? Mathf.Min(1f, idleWeight + dt / idleBlendIn) : 1f;
        float w = Mathf.SmoothStep(0f, 1f, idleWeight);

        const float TAU = Mathf.PI * 2f;

        float sway = Mathf.Sin(idleTime * swaySpeed * TAU) * swayAngle * w;
        float bob = Mathf.Sin(idleTime * bobSpeed * TAU) * bobHeight * w;
        float breathe = 1f + Mathf.Sin(idleTime * breatheSpeed * TAU) * breatheAmount * w;

        polaroid.anchoredPosition = polaroidBasePos + new Vector2(0f, bob);
        polaroid.localRotation = polaroidBaseRot * Quaternion.Euler(0f, 0f, sway);
        polaroid.localScale = polaroidBaseScale * breathe;
    }

    // ---------- Helpers ----------

    Vector2 AbovePos()
    {
        return centerPos + Vector2.up * (GetParentSize().y * 0.5f + rect.rect.height * 0.5f + offscreenPadding);
    }

    Vector2 LeftPos()
    {
        return centerPos + Vector2.left * (GetParentSize().x * 0.5f + rect.rect.width * 0.5f + offscreenPadding);
    }

    Vector2 GetParentSize()
    {
        RectTransform parent = rect.parent as RectTransform;
        return parent != null ? parent.rect.size : new Vector2(Screen.width, Screen.height);
    }
}
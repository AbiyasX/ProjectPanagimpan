using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
public class EmotionButton
{
    public Button button;
    public Emotions emotion;
    public Sprite image;
    public string label;
}

public class EmotionPicker : MonoBehaviour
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
    [FoldoutGroup("Screen Reveal"), Tooltip("Play the reveal every time this object is turned on.")]
    public bool revealOnEnable = true;

    [FoldoutGroup("Screen Reveal")]
    public float revealStartDelay = 0.05f;

    [FoldoutGroup("Screen Reveal/Polaroid")]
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

    [FoldoutGroup("Screen Reveal/Text Boxes"), Tooltip("In the order they should appear (e.g. name strip, then synopsis).")]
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

    [FoldoutGroup("Screen Reveal/Buttons"), Tooltip("In the order they should appear (e.g. OK!, then Pick your emotion!). Not clickable until they've landed.")]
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

    [Header("Emotion Buttons")]
    public EmotionButton[] emotionButtons;

    [Header("Selected Button Animation")]
    [Tooltip("How big the selected button gets (1 = normal size).")]
    public float selectedScale = 1.15f;
    [Tooltip("Seconds to grow / shrink.")]
    public float scaleDuration = 0.25f;
    public Ease scaleEase = Ease.OutBack;
    [Tooltip("Max rotation left/right in degrees.")]
    public float wobbleAngle = 8f;
    [Tooltip("Seconds for one swing from left to right.")]
    public float wobbleDuration = 0.5f;
    public Ease wobbleEase = Ease.InOutSine;
    [Tooltip("Keep animating when Time.timeScale is 0.")]
    public bool ignoreTimeScale = true;

    [Header("Chosen Emotion")]
    public Image chosenEmotionImage;
    public TextMeshProUGUI chosenEmotionText;
    public string chosenTextFormat = "You'd Feel: {0}";
    public string noChoiceText = "You'd Feel: ";

    [Header("Confirm Panel")]
    public GameObject confirmPanel;
    public Image confirmEmotionImage;
    public TextMeshProUGUI confirmEmotionText;
    public string confirmTextFormat = "{0}";
    public bool upperCaseConfirmText = true;

    [Header("Pick Button")]
    [Tooltip("The 'Pick' button. Hidden until the player chooses an emotion.")]
    public GameObject pickButton;
    [Tooltip("Pop in / shrink out instead of just appearing.")]
    public bool animatePickButton = true;
    public float pickShowDuration = 0.3f;
    public Ease pickShowEase = Ease.OutBack;
    public float pickHideDuration = 0.15f;

    public AudioClip clickSFX;

    public event System.Action<Emotions> EmotionPicked;

    private bool pickCached;
    private bool pickShown;
    private Vector3 pickBaseScale = Vector3.one;

    [ShowInInspector, ReadOnly]
    public Emotions PickedEmotion { get; private set; }

    private EmotionButton chosen;

    // Original scale/rotation of each button so we can return to it.
    private readonly Dictionary<Transform, Vector3> originalScales = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<Transform, Vector3> originalRotations = new Dictionary<Transform, Vector3>();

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
        if (emotionButtons != null)
        {
            foreach (EmotionButton entry in emotionButtons)
            {
                if (entry == null || entry.button == null) continue;

                Transform t = entry.button.transform;
                originalScales[t] = t.localScale;
                originalRotations[t] = t.localEulerAngles;

                EmotionButton thisEntry = entry;
                entry.button.onClick.AddListener(() => Choose(thisEntry));
            }
        }

        CachePickButton();
        ClearChoiceInternal(true); // also hides the Pick button
    }

    void Choose(EmotionButton entry)
    {
        if (chosen != entry)
        {
            Deselect(chosen);
            chosen = entry;
            Select(entry);
        }

        ShowPickButton(true, false);

        SetImage(chosenEmotionImage, GetSprite(entry), GetColor(entry));

        if (chosenEmotionText != null)
            chosenEmotionText.text = string.Format(chosenTextFormat, GetLabel(entry));
    }

    // ---------- DOTween animation ----------

    void Select(EmotionButton entry)
    {
        if (entry == null || entry.button == null) return;

        Transform t = entry.button.transform;
        if (!originalScales.TryGetValue(t, out Vector3 baseScale)) return;
        Vector3 baseRot = originalRotations[t];
        AudioManager.Instance.PlaySFX(clickSFX);
        // Draw on top of neighbours WITHOUT changing its place in the layout.
        SetOnTop(t, true);

        t.DOKill();

        t.DOScale(baseScale * selectedScale, scaleDuration)
            .SetEase(scaleEase)
            .SetUpdate(ignoreTimeScale)
            .SetLink(t.gameObject);

        Vector3 right = baseRot + new Vector3(0f, 0f, -wobbleAngle);
        Vector3 left = baseRot + new Vector3(0f, 0f, wobbleAngle);

        // Swing out to one side first (half a swing), then rock left <-> right forever.
        t.DOLocalRotate(right, wobbleDuration * 0.5f)
            .SetEase(Ease.OutSine)
            .SetUpdate(ignoreTimeScale)
            .SetLink(t.gameObject)
            .OnComplete(() =>
                t.DOLocalRotate(left, wobbleDuration)
                    .SetEase(wobbleEase)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(ignoreTimeScale)
                    .SetLink(t.gameObject));
    }

    void Deselect(EmotionButton entry)
    {
        if (entry == null || entry.button == null) return;

        Transform t = entry.button.transform;
        if (!originalScales.TryGetValue(t, out Vector3 baseScale)) return;

        t.DOKill();

        t.DOScale(baseScale, scaleDuration)
            .SetEase(Ease.OutQuad)
            .SetUpdate(ignoreTimeScale)
            .SetLink(t.gameObject);

        t.DOLocalRotate(originalRotations[t], scaleDuration)
            .SetEase(Ease.OutQuad)
            .SetUpdate(ignoreTimeScale)
            .SetLink(t.gameObject)
            .OnComplete(() => SetOnTop(t, false));
    }

    // Uses a per-button Canvas with override sorting, so the button renders above
    // the others while its sibling order (and grid position) stays the same.
    void SetOnTop(Transform t, bool onTop)
    {
        if (t == null) return;

        Canvas c = t.GetComponent<Canvas>();
        if (c == null)
        {
            if (!onTop) return;
            c = t.gameObject.AddComponent<Canvas>();
            // A nested Canvas needs its own raycaster or the button stops being clickable.
            if (t.GetComponent<GraphicRaycaster>() == null)
                t.gameObject.AddComponent<GraphicRaycaster>();
        }

        if (onTop)
        {
            Canvas parent = t.parent != null ? t.parent.GetComponentInParent<Canvas>() : null;
            c.overrideSorting = true;
            c.sortingLayerID = parent != null ? parent.sortingLayerID : 0;
            c.sortingOrder = (parent != null ? parent.sortingOrder : 0) + 1;
        }
        else
        {
            c.overrideSorting = false;
        }
    }

    /// <summary>
    /// Stops every button tween and snaps all buttons back to normal size/rotation.
    /// Call this (e.g. from a UnityEvent) before showing your next panel.
    /// </summary>
    public void StopButtonAnimations()
    {
        ResetAllButtonsInstantly();
    }

    void ResetAllButtonsInstantly()
    {
        foreach (var pair in originalScales)
        {
            Transform t = pair.Key;
            if (t == null) continue;
            t.DOKill();
            t.localScale = pair.Value;
            t.localEulerAngles = originalRotations[t];
            SetOnTop(t, false);
        }
    }

    private void OnEnable()
    {
        // Nothing chosen yet when the screen opens -> no Pick button
        if (chosen == null) ShowPickButton(false, true);

        if (revealOnEnable) PlayReveal();
    }

    private void OnDisable()
    {
        // Snap buttons back to normal if the picker is hidden mid-animation.
        ResetAllButtonsInstantly();
        chosen = null;
        ShowPickButton(false, true);

        // Leave the screen in its normal pose so the next reveal starts clean
        revealSeq?.Kill();
        revealSeq = null;
        SnapReveal();
    }

    private void OnDestroy()
    {
        foreach (var pair in originalScales)
            if (pair.Key != null) pair.Key.DOKill();
        revealSeq?.Kill();
    }

    // ---------- Screen reveal ----------

    /// <summary>
    /// Polaroid pops in at the middle and moves to its spot, then the text boxes, then the buttons.
    /// Plays automatically on enable; call it yourself if the screen is shown another way.
    /// </summary>
    public void PlayReveal()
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

        revealSeq = DOTween.Sequence()
            .SetUpdate(ignoreTimeScale)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable);

        float t = revealStartDelay;
        t = AddRevealPolaroid(t);
        t = AddRevealGroup(revealTextBoxes, textBoxReveal, t, false);
        t = AddRevealGroup(revealButtons, buttonReveal, t, true);

        revealSeq.InsertCallback(Mathf.Max(t, 0f), () => onRevealFinished?.Invoke());
    }

    /// <summary>Jumps straight to the end of the reveal.</summary>
    public void SkipReveal()
    {
        if (revealSeq != null && revealSeq.IsActive()) revealSeq.Complete(true);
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

    [FoldoutGroup("Screen Reveal/Debug"), ButtonGroup("Screen Reveal/Debug/Row"), Button("⏭ Skip", ButtonSizes.Medium), EnableIf(nameof(IsPlayMode))]
    private void DebugSkipReveal() => SkipReveal();

    [FoldoutGroup("Screen Reveal/Debug"), ButtonGroup("Screen Reveal/Debug/Row"), Button("↺ Reset", ButtonSizes.Medium), EnableIf(nameof(IsPlayMode))]
    private void DebugResetReveal()
    {
        revealSeq?.Kill();
        revealSeq = null;
        SnapReveal();
    }

    // ---------- Confirm panel ----------

    public void OpenConfirmPanel()
    {
        if (chosen == null)
        {
            Debug.LogWarning($"EmotionPicker ({name}): OpenConfirmPanel was called but no emotion is chosen on this EmotionPicker.", this);
            return;
        }

        if (confirmPanel == null)
        {
            Confirm();
            return;
        }

        confirmPanel.SetActive(true);

        SetImage(confirmEmotionImage, GetSprite(chosen), GetColor(chosen));

        if (confirmEmotionText != null)
        {
            string label = string.Format(confirmTextFormat, GetLabel(chosen));
            confirmEmotionText.text = upperCaseConfirmText ? label.ToUpper() : label;
            confirmEmotionText.ForceMeshUpdate();
            Debug.Log($"EmotionPicker: set \"{GetPath(confirmEmotionText.transform)}\" to \"{confirmEmotionText.text}\" (in scene: {confirmEmotionText.gameObject.scene.IsValid()}, active: {confirmEmotionText.gameObject.activeInHierarchy})", confirmEmotionText);
            StartCoroutine(CheckTextNextFrame(confirmEmotionText.text));
        }
        else
        {
            Debug.LogWarning($"EmotionPicker ({name}): Confirm Emotion Text is not assigned.", this);
        }

        if (confirmEmotionImage == null)
            Debug.LogWarning($"EmotionPicker ({name}): Confirm Emotion Image is not assigned.", this);
    }

    System.Collections.IEnumerator CheckTextNextFrame(string expected)
    {
        yield return null;
        yield return null;

        if (confirmEmotionText != null && confirmEmotionText.text != expected)
            Debug.LogWarning($"EmotionPicker: something changed \"{GetPath(confirmEmotionText.transform)}\" back to \"{confirmEmotionText.text}\" after it was set to \"{expected}\". Check the other components on that object.", confirmEmotionText);
    }

    static string GetPath(Transform t)
    {
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }

    public void CloseConfirmPanel()
    {
        if (confirmPanel != null)
            confirmPanel.SetActive(false);
    }

    public void Confirm()
    {
        if (chosen == null) return;

        Emotions emotion = chosen.emotion;
        PickedEmotion = emotion;

        // Moving on to the next panel: kill the tweens right away, no shrink-back animation.
        ClearChoiceInternal(true);
        EmotionPicked?.Invoke(emotion);
    }

    public void ClearChoice()
    {
        ClearChoiceInternal(false);
    }

    void ClearChoiceInternal(bool instant)
    {
        if (instant)
            ResetAllButtonsInstantly();
        else
            Deselect(chosen);

        chosen = null;

        SetImage(chosenEmotionImage, null, Color.white);

        if (chosenEmotionText != null)
            chosenEmotionText.text = noChoiceText;

        ShowPickButton(false, instant || !gameObject.activeInHierarchy);

        CloseConfirmPanel();
    }

    // ---------- Pick button ----------

    void CachePickButton()
    {
        if (pickCached || pickButton == null) return;
        pickBaseScale = pickButton.transform.localScale;
        pickCached = true;
    }

    /// Shows the Pick button only when an emotion is chosen.
    void ShowPickButton(bool show, bool instant)
    {
        if (pickButton == null) return;
        CachePickButton();

        Transform t = pickButton.transform;

        // Already showing (e.g. picked another emotion) -> leave the pop alone
        if (show && pickShown && pickButton.activeSelf) return;
        pickShown = show;

        t.DOKill();

        if (show)
        {
            bool wasInactive = !pickButton.activeSelf;
            bool midHide = !wasInactive && t.localScale.x < pickBaseScale.x * 0.99f; // was shrinking away
            pickButton.SetActive(true);

            if ((wasInactive || midHide) && animatePickButton && !instant)
            {
                if (wasInactive) t.localScale = Vector3.zero; // pop from nothing (mid-hide grows from where it is)
                t.DOScale(pickBaseScale, pickShowDuration)
                    .SetEase(pickShowEase)
                    .SetUpdate(ignoreTimeScale)
                    .SetLink(pickButton);
            }
            else
            {
                t.localScale = pickBaseScale;
            }
            return;
        }

        // Hide
        if (!pickButton.activeSelf) { t.localScale = pickBaseScale; return; }

        if (instant || !animatePickButton)
        {
            t.localScale = pickBaseScale;
            pickButton.SetActive(false);
            return;
        }

        t.DOScale(Vector3.zero, pickHideDuration)
            .SetEase(Ease.InBack)
            .SetUpdate(ignoreTimeScale)
            .SetLink(pickButton)
            .OnComplete(() =>
            {
                pickButton.SetActive(false);
                t.localScale = pickBaseScale;
            });
    }

    // ---------- Helpers ----------

    void SetImage(Image image, Sprite sprite, Color color)
    {
        if (image == null) return;

        image.sprite = sprite;
        image.color = color;
        image.preserveAspect = true;
        image.gameObject.SetActive(sprite != null);
    }

    Sprite GetSprite(EmotionButton entry)
    {
        if (entry.image != null) return entry.image;

        if (entry.button == null) return null;

        foreach (Image child in entry.button.GetComponentsInChildren<Image>(true))
            if (child != entry.button.image && child.sprite != null)
                return child.sprite;

        return entry.button.image != null ? entry.button.image.sprite : null;
    }

    Color GetColor(EmotionButton entry)
    {
        if (entry.button == null) return Color.white;

        //if (entry.color.HasValue) return entry.color.Value;

        foreach (Image child in entry.button.GetComponentsInChildren<Image>(true))
            if (child != entry.button.image && child.sprite != null)
                return child.color;

        return entry.button.image != null ? entry.button.image.color : Color.white;
    }

    string GetLabel(EmotionButton entry)
    {
        return string.IsNullOrWhiteSpace(entry.label) ? entry.emotion.ToString() : entry.label;
    }
}
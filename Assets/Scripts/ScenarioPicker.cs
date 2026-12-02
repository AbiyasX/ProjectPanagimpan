using DG.Tweening;
using Sirenix.OdinInspector;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
public class ScenarioCard
{
    [Header("Content")]
    public TextMeshProUGUI titleText;
    public Image image;
    public TextMeshProUGUI sypnosisText;

    [Header("Animation / Selection")]
    [Tooltip("The polaroid frame that moves, tilts and scales.")]
    public RectTransform polaroid;
    [Tooltip("Optional. CanvasGroup on the whole card, used to fade / dim.")]
    public CanvasGroup canvasGroup;
    [Tooltip("Optional. Turned on while this card is selected (outline, glow, check mark...).")]
    public GameObject selectedHighlight;
    [Tooltip("Optional. Locked while confirming.")]
    public Button button;
    [Tooltip("Optional. The coloured title/synopsis box next to the polaroid.")]
    public RectTransform textBox;

    // runtime
    [System.NonSerialized] public bool cached;
    [System.NonSerialized] public Vector2 basePos;
    [System.NonSerialized] public Vector3 baseScale;
    [System.NonSerialized] public float baseTilt;
    [System.NonSerialized] public float restTilt;
    [System.NonSerialized] public Sequence seq;
    [System.NonSerialized] public Tween idle;
    [System.NonSerialized] public CanvasGroup textBoxGroup;
    [System.NonSerialized] public Vector2 textBoxBasePos;
    [System.NonSerialized] public Vector3 textBoxBaseScale;
}

[System.Serializable]
public class SelectedScenarioDisplay
{
    public TextMeshProUGUI scenarioText;
    public Image image;
    public TextMeshProUGUI sypnosisText;
}

[System.Serializable]
public class PolaroidAnimSettings
{
    [Header("Intro (deal in)")]
    public bool playIntro = true;
    public float introDelay = 0.1f;
    [Tooltip("Extra delay per card so they come in one after another.")]
    public float introStagger = 0.15f;
    public float introDuration = 0.6f;
    [Tooltip("Where the polaroid starts, relative to its resting spot.")]
    public Vector2 introOffset = new Vector2(300f, -150f);
    [Tooltip("Extra Z rotation at the start of the intro.")]
    public float introStartRotation = 25f;
    public float introStartScale = 0.6f;
    public Ease introEase = Ease.OutBack;
    [Tooltip("Odd cards come from the opposite side and tilt the other way.")]
    public bool alternateSides = true;

    [Header("Resting Tilt")]
    public float restTilt = 4f;
    [Tooltip("Random extra tilt (+/-) so it feels hand-placed.")]
    public float randomTilt = 1.5f;

    [Header("Idle Sway")]
    public bool idleSway = true;
    public float swayAngle = 1.5f;
    public float selectedSwayAngle = 0.5f;
    public float swayDuration = 2.5f;

    [Header("Press")]
    [Tooltip("How much it squishes when tapped (0.1 = 10%).")]
    [Range(0f, 0.5f)] public float pressSquash = 0.08f;
    public float pressDuration = 0.08f;

    [Header("Selected")]
    public float selectDuration = 0.35f;
    public float selectedScale = 1.1f;
    public Vector2 selectedLift = new Vector2(0f, 15f);
    [Tooltip("Tilt while selected (0 = straight).")]
    public float selectedTilt = 0f;
    public Ease selectEase = Ease.OutBack;

    [Header("Not Selected")]
    public float unselectedScale = 0.94f;
    [Range(0f, 1f)] public float unselectedAlpha = 0.55f;

    [Header("Confirm")]
    public float confirmPunch = 0.15f;
    public float confirmDuration = 0.4f;
    public int confirmVibrato = 8;
    public bool hideOthersOnConfirm = true;
    public float othersHideScale = 0.7f;
    public float othersHideDuration = 0.3f;
    [Tooltip("Wait after the confirm animation before firing ScenarioSelected.")]
    public float confirmCallbackDelay = 0.2f;

    [Header("Text Box")]
    public bool animateTextBox = true;
    [Tooltip("Seconds after the polaroid lands. Negative = start a bit before it fully lands.")]
    public float textBoxDelay = -0.1f;
    public float textBoxDuration = 0.4f;
    [Tooltip("Where the box starts, relative to its resting spot (behind the polaroid). Mirrored on odd cards when Alternate Sides is on.")]
    public Vector2 textBoxOffset = new Vector2(-250f, 0f);
    [Tooltip("Starting width. 1 = full width, lower = unfolds out from the polaroid.")]
    [Range(0f, 1f)] public float textBoxStartScaleX = 0.6f;
    public Ease textBoxEase = Ease.OutCubic;
    public bool textBoxFade = true;
    [Tooltip("Small bounce when the box arrives. 0 = off.")]
    public float textBoxArrivePunch = 0.05f;
    [Tooltip("Selected card's box slides a little further out (mirrored on odd cards).")]
    public Vector2 selectedTextBoxNudge = new Vector2(12f, 0f);

    [Header("Confirm Button")]
    [Tooltip("When the confirm button shows up.")]
    public ConfirmButtonShowMode confirmButtonShow = ConfirmButtonShowMode.AfterIntro;
    [Tooltip("Extra wait after the intro (or the selection) before it appears.")]
    public float confirmButtonDelay = 0.1f;
    public float confirmButtonDuration = 0.35f;
    [Tooltip("Where it starts, relative to its resting spot.")]
    public Vector2 confirmButtonOffset = new Vector2(0f, -80f);
    public float confirmButtonStartScale = 0.6f;
    public Ease confirmButtonEase = Ease.OutBack;
    [Tooltip("Hide the button again after the player confirms.")]
    public bool hideConfirmButtonOnConfirm = true;
    public float confirmButtonHideDuration = 0.2f;
}

[System.Serializable]
public class PolaroidSfx
{
    public bool enabled = true;

    [Tooltip("When each polaroid starts flying in. Picks a random clip from the list.")]
    public AudioClip[] dealWhoosh;
    [Tooltip("Seconds after the polaroid starts moving.")]
    public float dealWhooshOffset = 0f;

    [Tooltip("When each polaroid lands on the table.")]
    public AudioClip[] land;
    [Tooltip("Seconds relative to the landing. Negative = earlier (OutBack visually lands before the tween ends).")]
    public float landOffset = -0.15f;

    [Tooltip("When the text box slides out from behind the polaroid.")]
    public AudioClip[] textBoxSlide;

    [Tooltip("When the player taps a card.")]
    public AudioClip[] select;
    [Tooltip("When the player taps the selected card again to deselect it.")]
    public AudioClip[] deselect;

    [Tooltip("When the player confirms.")]
    public AudioClip[] confirm;
    [Tooltip("When the other cards fly away on confirm.")]
    public AudioClip[] othersHide;

    [Tooltip("When the confirm button pops in.")]
    public AudioClip[] confirmButtonAppear;

    [Tooltip("When the Current Player header pops in at the middle.")]
    public AudioClip[] headerAppear;
    [Tooltip("When the header moves up to the top.")]
    public AudioClip[] headerMove;
}

[System.Serializable]
public class HeaderAnimSettings
{
    public bool animate = true;
    [Tooltip("Wait before the header pops in.")]
    public float delay = 0f;

    [Header("Pop In (middle)")]
    [Tooltip("Offset from the middle of the screen.")]
    public Vector2 centerOffset = Vector2.zero;
    [Tooltip("Size while in the middle (1 = normal size).")]
    public float centerScale = 1.3f;
    [Tooltip("Size it pops in from (1 = normal size).")]
    public float appearStartScale = 0.3f;
    public float appearDuration = 0.4f;
    public Ease appearEase = Ease.OutBack;

    [Header("Hold")]
    [Tooltip("How long it stays in the middle.")]
    public float holdTime = 0.6f;

    [Header("Move To Top")]
    public float moveDuration = 0.5f;
    public Ease moveEase = Ease.InOutCubic;

    [Header("Polaroids")]
    [Tooltip("When the polaroids start, relative to the header reaching the top. Negative = overlap.")]
    public float polaroidOffset = -0.15f;
}

public enum ConfirmButtonShowMode
{
    AfterIntro,      // appears once all polaroids + text boxes have landed
    AfterSelection,  // appears when the player taps a card, hides on deselect
    Always           // never hidden
}

public class ScenarioPicker : MonoBehaviour
{
    [Header("Choice Cards")]
    [Min(1)] public int choiceCount = 2;
    public ScenarioCard[] cards;

    [Header("Polaroid Animation")]
    public PolaroidAnimSettings anim = new PolaroidAnimSettings();

    [Header("Sound Effects")]
    public PolaroidSfx sfx = new PolaroidSfx();

    [Header("Current Player Header")]
    [Tooltip("The 'Pick a Memory / Current Player' panel. Pops in at the middle, then moves to its spot at the top.")]
    public RectTransform currentPlayerHeader;
    public HeaderAnimSettings headerAnim = new HeaderAnimSettings();

    [Header("Scenario Pool")]
    [Tooltip("Used by ShowRandomChoicesFromPool(), e.g. from RoundSystem's On Round Screen Finished event.")]
    public List<ScenarioData> scenarioPool = new List<ScenarioData>();
    [Tooltip("Optional. The picker panel. Turned on right before the cards deal in.")]
    public GameObject panelRoot;

    [Header("Round Transition")]
    [Tooltip("If the round screen is playing when choices are shown, the cards stay hidden and deal in once it ends.")]
    public bool waitForRoundTransition = true;

    [Header("Selection")]
    [Tooltip("Optional. Only clickable when something is selected.")]
    public Button confirmButton;
    public bool tapAgainToDeselect = false;

    [Header("Selected Scenario")]
    public SelectedScenarioDisplay[] selectedDisplays;
    [Min(0)] public float typeDuration = 2f;
    public bool hideImageWhenEmpty = true;

    /// Fired when a card is tapped (null when deselected).
    public event System.Action<ScenarioData> SelectionChanged;
    /// Fired after ConfirmSelection finishes animating.
    public event System.Action<ScenarioData> ScenarioSelected;

    public ScenarioData CurrentScene { get; private set; }
    public int SelectedIndex { get; private set; } = -1;
    public ScenarioData SelectedChoice => HasChoice(SelectedIndex) ? choices[SelectedIndex] : null;

    private ScenarioData[] choices;
    private bool isConfirming;
    private Sequence confirmSeq;

    // confirm button runtime
    private bool confirmBtnCached;
    private RectTransform confirmBtnRect;
    private CanvasGroup confirmBtnGroup;
    private Vector2 confirmBtnBasePos;
    private Vector3 confirmBtnBaseScale;
    private Tween confirmBtnTween;
    private bool confirmBtnShown = true;

    // header runtime
    private bool headerCached;
    private CanvasGroup headerGroup;
    private Vector2 headerBasePos;
    private Vector3 headerBaseScale;
    private Sequence headerSeq;
    private float introExtraDelay; // time the polaroids wait for the header

    // round transition runtime
    private System.Action roundFinishedHandler;
    public bool IsWaitingForRound => roundFinishedHandler != null;

    // ───────────────────────── Public API ─────────────────────────

    /// No-argument version for UnityEvents (e.g. RoundSystem → On Round Screen Finished).
    public void ShowRandomChoicesFromPool() => ShowRandomChoices(scenarioPool);

    /// Replays the deal-in with the choices that are already on the cards.
    public void ReplayIntro()
    {
        if (panelRoot != null) panelRoot.SetActive(true);
        confirmSeq?.Kill();
        isConfirming = false;
        SelectedIndex = -1;
        UpdateConfirmButton();
        StartIntroWhenReady();
    }

    public void ShowRandomChoices(IEnumerable<ScenarioData> pool)
    {
        if (panelRoot != null) panelRoot.SetActive(true);
        debugForce = false;

        choices = pool != null
            ? pool.OrderBy(x => Random.value).Take(choiceCount).ToArray()
            : null;

        ShowChoices();
    }

    /// Hook each card's Button OnClick to this (0, 1, ...). Highlights the card.
    public void SelectScene(int index)
    {
        if (isConfirming || !IsLive(index)) return;

        int newIndex = (index == SelectedIndex && tapAgainToDeselect) ? -1 : index;
        bool changed = newIndex != SelectedIndex;
        SelectedIndex = newIndex;

        ApplySelectionVisuals(index);
        UpdateConfirmButton();

        PlaySfx(SelectedIndex >= 0 ? sfx.select : sfx.deselect);

        if (anim.confirmButtonShow == ConfirmButtonShowMode.AfterSelection)
        {
            if (SelectedIndex >= 0) ShowConfirmButton(anim.confirmButtonDelay);
            else HideConfirmButton(false);
        }

        if (changed) SelectionChanged?.Invoke(SelectedChoice);
    }

    /// Hook your Confirm button OnClick to this.
    public void ConfirmSelection()
    {
        if (isConfirming || !IsLive(SelectedIndex)) return;

        isConfirming = true;
        UpdateConfirmButton();

        if (anim.hideConfirmButtonOnConfirm && anim.confirmButtonShow != ConfirmButtonShowMode.Always)
            HideConfirmButton(false);

        ScenarioData scenario = SelectedChoice; // null when debugging without data

        PlaySfx(sfx.confirm);
        bool anyHidden = false;

        confirmSeq?.Kill();
        confirmSeq = DOTween.Sequence().SetLink(gameObject, LinkBehaviour.KillOnDisable);

        for (int i = 0; i < cards.Length; i++)
        {
            ScenarioCard c = cards[i];
            if (c == null || c.polaroid == null || !IsLive(i)) continue;

            c.seq?.Complete();
            KillCard(c);
            SetInteractable(c, false);

            RectTransform p = c.polaroid;

            if (i == SelectedIndex)
            {
                confirmSeq.Insert(0f, p.DOPunchScale(Vector3.one * anim.confirmPunch, anim.confirmDuration, anim.confirmVibrato, 0.5f));
                confirmSeq.Insert(0f, p.DOLocalRotate(new Vector3(0f, 0f, c.baseTilt + anim.selectedTilt), anim.confirmDuration * 0.5f));
            }
            else if (anim.hideOthersOnConfirm)
            {
                confirmSeq.Insert(0f, p.DOScale(c.baseScale * anim.othersHideScale, anim.othersHideDuration).SetEase(Ease.InBack));
                if (c.canvasGroup != null)
                    confirmSeq.Insert(0f, c.canvasGroup.DOFade(0f, anim.othersHideDuration));
                anyHidden = true;
            }
        }

        if (anyHidden) PlaySfx(sfx.othersHide);

        confirmSeq.AppendInterval(anim.confirmCallbackDelay);
        confirmSeq.OnComplete(() =>
        {
            isConfirming = false;
            UpdateConfirmButton();

            if (scenario == null) return; // debug run – no real data to commit

            CurrentScene = scenario;
            ShowSelectedScenario(scenario);
            ScenarioSelected?.Invoke(scenario);
        });
    }

    public void SelectAndConfirm(int index)
    {
        SelectScene(index);
        ConfirmSelection();
    }

    public void ClearSelection()
    {
        if (isConfirming) return;
        SelectedIndex = -1;
        ApplySelectionVisuals(-1);
        UpdateConfirmButton();

        if (anim.confirmButtonShow == ConfirmButtonShowMode.AfterSelection)
            HideConfirmButton(false);

        SelectionChanged?.Invoke(null);
    }

    // ───────────────────────── Content ─────────────────────────

    void ShowChoices()
    {
        if (cards == null) return;

        confirmSeq?.Kill();
        isConfirming = false;
        SelectedIndex = -1;

        for (int i = 0; i < cards.Length; i++)
        {
            ScenarioCard card = cards[i];
            if (card == null) continue;

            bool hasScenario = HasChoice(i);
            ScenarioData scenario = hasScenario ? choices[i] : null;

            if (card.titleText != null)
                card.titleText.text = hasScenario ? scenario.scenarioTitle : "";

            SetScenarioImage(card.image, hasScenario ? scenario.Image : null);
            SetScenarioSypnosis(card.sypnosisText, hasScenario ? scenario.scenaroSypnosis : "");
        }

        UpdateConfirmButton();
        StartIntroWhenReady();
    }

    /// Plays the deal-in now, or after the round transition if one is playing.
    void StartIntroWhenReady()
    {
        StopWaitingForRound();

        RoundSystem rs = RoundSystem.Instance;
        bool wait = waitForRoundTransition && rs != null && rs.IsShowing;

        // Builds the header + every card's intro and puts them in their hidden start pose.
        // When waiting, they are built paused.
        BuildIntro(wait);

        if (!wait)
        {
            ScheduleConfirmButtonForIntro();
            return;
        }

        HideConfirmButton(true);

        roundFinishedHandler = () =>
        {
            StopWaitingForRound();
            ResumePausedIntros();
        };
        rs.RoundScreenFinished += roundFinishedHandler;
    }

    /// Header first (middle → top), then the polaroids.
    void BuildIntro(bool paused)
    {
        introExtraDelay = PlayHeader(paused);

        if (cards != null)
            for (int i = 0; i < cards.Length; i++) PlayIntro(i, paused);
    }

    void ResumePausedIntros()
    {
        headerSeq?.Play();

        if (cards != null)
            foreach (ScenarioCard c in cards)
                if (c != null && c.seq != null) c.seq.Play();

        ScheduleConfirmButtonForIntro();
    }

    void StopWaitingForRound()
    {
        if (roundFinishedHandler != null && RoundSystem.Instance != null)
            RoundSystem.Instance.RoundScreenFinished -= roundFinishedHandler;
        roundFinishedHandler = null;
    }

    void OnDisable() => StopWaitingForRound();

    void ShowSelectedScenario(ScenarioData scenario)
    {
        if (selectedDisplays == null) return;

        foreach (SelectedScenarioDisplay display in selectedDisplays)
        {
            if (display == null) continue;

            if (display.scenarioText != null)
            {
                display.scenarioText.DOKill();
                display.scenarioText.text = "";
                if (scenario != null)
                    display.scenarioText.DOText(scenario.textScenario, typeDuration);
            }

            SetScenarioImage(display.image, scenario != null ? scenario.Image : null);
            SetScenarioSypnosis(display.sypnosisText, scenario != null ? scenario.scenaroSypnosis : "");
        }
    }

    void SetScenarioImage(Image image, Sprite sprite)
    {
        if (image == null) return;

        image.sprite = sprite;
        image.preserveAspect = true;

        if (hideImageWhenEmpty)
            image.gameObject.SetActive(sprite != null);
        else
            image.enabled = sprite != null;
    }

    void SetScenarioSypnosis(TextMeshProUGUI text, string sypnosis)
    {
        if (text == null) return;
        text.text = sypnosis ?? "";
    }

    // ───────────────────────── Animation ─────────────────────────

    void PlayIntro(int i, bool startPaused = false)
    {
        ScenarioCard c = cards[i];
        if (c == null || c.polaroid == null) return;

        Cache(c);
        KillCard(c);
        SetHighlight(c, false);

        if (!IsLive(i))
        {
            SetAlpha(c, 0f);
            SetInteractable(c, false);
            return;
        }

        float side = Side(i);
        c.restTilt = c.baseTilt + anim.restTilt * side + Random.Range(-anim.randomTilt, anim.randomTilt);

        RectTransform p = c.polaroid;

        if (!anim.playIntro)
        {
            p.anchoredPosition = c.basePos;
            p.localScale = c.baseScale;
            p.localRotation = Z(c.restTilt);
            SnapTextBox(c);
            SetAlpha(c, 1f);
            SetInteractable(c, true);
            StartIdle(c, c.restTilt, anim.swayAngle);
            return;
        }

        // Polaroid start state
        p.anchoredPosition = c.basePos + new Vector2(anim.introOffset.x * side, anim.introOffset.y);
        p.localScale = c.baseScale * anim.introStartScale;
        p.localRotation = Z(c.restTilt + anim.introStartRotation * side);
        SetAlpha(c, 0f);
        SetInteractable(c, false);

        // Text box start state (hidden behind the polaroid)
        bool doBox = anim.animateTextBox && c.textBox != null;
        if (doBox) HideTextBox(c, side);
        else SnapTextBox(c);

        float start = introExtraDelay + anim.introDelay + anim.introStagger * i;
        float land = start + anim.introDuration;

        Sequence s = DOTween.Sequence().SetLink(gameObject, LinkBehaviour.KillOnDisable);

        // Polaroid deal-in
        s.Insert(start, p.DOAnchorPos(c.basePos, anim.introDuration).SetEase(anim.introEase));
        s.Insert(start, p.DOScale(c.baseScale, anim.introDuration).SetEase(anim.introEase));
        s.Insert(start, p.DOLocalRotate(new Vector3(0f, 0f, c.restTilt), anim.introDuration).SetEase(anim.introEase));
        if (c.canvasGroup != null)
            s.Insert(start, c.canvasGroup.DOFade(1f, anim.introDuration * 0.5f));

        // Start the idle sway as soon as it lands
        s.InsertCallback(land, () => StartIdle(c, c.restTilt, anim.swayAngle));

        // SFX
        s.InsertCallback(Mathf.Max(0f, start + sfx.dealWhooshOffset), () => PlaySfx(sfx.dealWhoosh));
        s.InsertCallback(Mathf.Max(start, land + sfx.landOffset), () => PlaySfx(sfx.land));

        // Text box slides out when the polaroid lands
        float end = land;
        if (doBox)
        {
            float boxStart = Mathf.Max(start, land + anim.textBoxDelay);
            Sequence box = TextBoxIn(c);
            s.Insert(boxStart, box);
            end = Mathf.Max(end, boxStart + box.Duration());
        }

        s.InsertCallback(end, () => SetInteractable(c, true));
        if (startPaused) s.Pause();
        c.seq = s;
    }

    Sequence TextBoxIn(ScenarioCard c)
    {
        RectTransform b = c.textBox;
        Sequence t = DOTween.Sequence();
        t.AppendCallback(() => PlaySfx(sfx.textBoxSlide));
        t.Append(b.DOAnchorPos(c.textBoxBasePos, anim.textBoxDuration).SetEase(anim.textBoxEase));
        t.Join(b.DOScale(c.textBoxBaseScale, anim.textBoxDuration).SetEase(anim.textBoxEase));
        if (anim.textBoxFade && c.textBoxGroup != null)
            t.Join(c.textBoxGroup.DOFade(1f, anim.textBoxDuration * 0.6f));
        if (anim.textBoxArrivePunch > 0f)
            t.Append(b.DOPunchScale(Vector3.one * anim.textBoxArrivePunch, 0.25f, 6, 0.5f));
        return t;
    }

    void HideTextBox(ScenarioCard c, float side)
    {
        if (c.textBox == null) return;
        c.textBox.anchoredPosition = c.textBoxBasePos + new Vector2(anim.textBoxOffset.x * side, anim.textBoxOffset.y);
        Vector3 sc = c.textBoxBaseScale;
        sc.x *= anim.textBoxStartScaleX;
        c.textBox.localScale = sc;
        if (c.textBoxGroup != null) c.textBoxGroup.alpha = anim.textBoxFade ? 0f : 1f;
    }

    void SnapTextBox(ScenarioCard c)
    {
        if (c.textBox == null) return;
        c.textBox.anchoredPosition = c.textBoxBasePos;
        c.textBox.localScale = c.textBoxBaseScale;
        if (c.textBoxGroup != null) c.textBoxGroup.alpha = 1f;
    }

    void ApplySelectionVisuals(int pressedIndex)
    {
        bool any = SelectedIndex >= 0;

        for (int i = 0; i < cards.Length; i++)
        {
            ScenarioCard c = cards[i];
            if (c == null || c.polaroid == null || !IsLive(i)) continue;

            Cache(c);
            KillCard(c);
            SetInteractable(c, true);

            bool sel = i == SelectedIndex;
            float scaleMul = !any ? 1f : sel ? anim.selectedScale : anim.unselectedScale;
            Vector3 targetScale = c.baseScale * scaleMul;
            Vector2 targetPos = c.basePos + (sel ? anim.selectedLift : Vector2.zero);
            float targetTilt = sel ? c.baseTilt + anim.selectedTilt : c.restTilt;
            float targetAlpha = (!any || sel) ? 1f : anim.unselectedAlpha;
            float sway = sel ? anim.selectedSwayAngle : anim.swayAngle;

            SetHighlight(c, sel);

            RectTransform p = c.polaroid;
            Sequence s = DOTween.Sequence().SetLink(gameObject, LinkBehaviour.KillOnDisable);

            if (i == pressedIndex && anim.pressSquash > 0f)
                s.Append(p.DOScale(p.localScale * (1f - anim.pressSquash), anim.pressDuration).SetEase(Ease.OutQuad));

            s.Append(p.DOScale(targetScale, anim.selectDuration).SetEase(anim.selectEase));
            s.Join(p.DOAnchorPos(targetPos, anim.selectDuration).SetEase(anim.selectEase));
            s.Join(p.DOLocalRotate(new Vector3(0f, 0f, targetTilt), anim.selectDuration).SetEase(anim.selectEase));
            if (c.canvasGroup != null)
                s.Join(c.canvasGroup.DOFade(targetAlpha, anim.selectDuration));

            if (c.textBox != null)
            {
                Vector2 nudge = sel ? new Vector2(anim.selectedTextBoxNudge.x * Side(i), anim.selectedTextBoxNudge.y) : Vector2.zero;
                s.Join(c.textBox.DOAnchorPos(c.textBoxBasePos + nudge, anim.selectDuration).SetEase(anim.selectEase));
                s.Join(c.textBox.DOScale(c.textBoxBaseScale, anim.selectDuration).SetEase(anim.selectEase));
                if (c.textBoxGroup != null) s.Join(c.textBoxGroup.DOFade(1f, anim.selectDuration));
            }

            s.OnComplete(() => StartIdle(c, targetTilt, sway));

            c.seq = s;
        }
    }

    void StartIdle(ScenarioCard c, float center, float amplitude)
    {
        c.idle?.Kill();
        if (!anim.idleSway || amplitude <= 0f || anim.swayDuration <= 0f) return;

        RectTransform p = c.polaroid;
        c.idle = DOVirtual.Float(0f, 1f, anim.swayDuration, t =>
        {
            p.localRotation = Z(center + Mathf.Sin(t * Mathf.PI * 2f) * amplitude);
        })
            .SetEase(Ease.Linear)
            .SetLoops(-1, LoopType.Restart)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable);
    }

    // ───────────────────────── Confirm Button ─────────────────────────

    /// Total time until the last polaroid + its text box have landed.
    float IntroTotalTime()
    {
        if (!anim.playIntro || cards == null || cards.Length == 0) return introExtraDelay;

        int last = -1;
        for (int i = 0; i < cards.Length; i++)
            if (cards[i] != null && cards[i].polaroid != null && IsLive(i)) last = i;
        if (last < 0) return introExtraDelay;

        float land = introExtraDelay + anim.introDelay + anim.introStagger * last + anim.introDuration;
        float end = land;

        if (anim.animateTextBox && cards[last].textBox != null)
        {
            float boxStart = Mathf.Max(land - anim.introDuration, land + anim.textBoxDelay);
            float boxDur = anim.textBoxDuration + (anim.textBoxArrivePunch > 0f ? 0.25f : 0f);
            end = Mathf.Max(end, boxStart + boxDur);
        }

        return end;
    }

    void ScheduleConfirmButtonForIntro()
    {
        switch (anim.confirmButtonShow)
        {
            case ConfirmButtonShowMode.Always:
                ShowConfirmButton(0f, instant: true);
                break;
            case ConfirmButtonShowMode.AfterIntro:
                HideConfirmButton(true);
                ShowConfirmButton(IntroTotalTime() + anim.confirmButtonDelay);
                break;
            case ConfirmButtonShowMode.AfterSelection:
                HideConfirmButton(true);
                break;
        }
    }

    void CacheConfirmButton()
    {
        if (confirmBtnCached || confirmButton == null) return;

        confirmBtnRect = confirmButton.GetComponent<RectTransform>();
        confirmBtnBasePos = confirmBtnRect.anchoredPosition;
        confirmBtnBaseScale = confirmBtnRect.localScale;

        confirmBtnGroup = confirmButton.GetComponent<CanvasGroup>();
        if (confirmBtnGroup == null)
            confirmBtnGroup = confirmButton.gameObject.AddComponent<CanvasGroup>();

        confirmBtnCached = true;
    }

    void ShowConfirmButton(float delay, bool instant = false)
    {
        if (confirmButton == null) return;
        CacheConfirmButton();
        confirmBtnTween?.Kill();

        if (instant)
        {
            confirmBtnRect.anchoredPosition = confirmBtnBasePos;
            confirmBtnRect.localScale = confirmBtnBaseScale;
            confirmBtnGroup.alpha = 1f;
            confirmBtnGroup.blocksRaycasts = true;
            confirmBtnShown = true;
            return;
        }

        if (confirmBtnShown) return;
        confirmBtnShown = true;

        // make sure we start from the hidden pose
        confirmBtnRect.anchoredPosition = confirmBtnBasePos + anim.confirmButtonOffset;
        confirmBtnRect.localScale = confirmBtnBaseScale * anim.confirmButtonStartScale;
        confirmBtnGroup.alpha = 0f;
        confirmBtnGroup.blocksRaycasts = false;

        float d = anim.confirmButtonDuration;
        confirmBtnTween = DOTween.Sequence().SetLink(gameObject, LinkBehaviour.KillOnDisable)
            .AppendInterval(Mathf.Max(0f, delay))
            .AppendCallback(() => PlaySfx(sfx.confirmButtonAppear))
            .Append(confirmBtnRect.DOAnchorPos(confirmBtnBasePos, d).SetEase(anim.confirmButtonEase))
            .Join(confirmBtnRect.DOScale(confirmBtnBaseScale, d).SetEase(anim.confirmButtonEase))
            .Join(confirmBtnGroup.DOFade(1f, d * 0.6f))
            .OnComplete(() => confirmBtnGroup.blocksRaycasts = true);
    }

    void HideConfirmButton(bool instant)
    {
        if (confirmButton == null) return;
        CacheConfirmButton();
        confirmBtnTween?.Kill();

        confirmBtnGroup.blocksRaycasts = false;

        if (instant)
        {
            confirmBtnRect.anchoredPosition = confirmBtnBasePos + anim.confirmButtonOffset;
            confirmBtnRect.localScale = confirmBtnBaseScale * anim.confirmButtonStartScale;
            confirmBtnGroup.alpha = 0f;
            confirmBtnShown = false;
            return;
        }

        if (!confirmBtnShown) return;
        confirmBtnShown = false;

        float d = anim.confirmButtonHideDuration;
        confirmBtnTween = DOTween.Sequence().SetLink(gameObject, LinkBehaviour.KillOnDisable)
            .Append(confirmBtnRect.DOScale(confirmBtnBaseScale * anim.confirmButtonStartScale, d).SetEase(Ease.InBack))
            .Join(confirmBtnGroup.DOFade(0f, d));
    }

    // ───────────────────────── Current Player Header ─────────────────────────

    void CacheHeader()
    {
        if (headerCached || currentPlayerHeader == null) return;

        headerBasePos = currentPlayerHeader.anchoredPosition;
        headerBaseScale = currentPlayerHeader.localScale;

        headerGroup = currentPlayerHeader.GetComponent<CanvasGroup>();
        if (headerGroup == null)
            headerGroup = currentPlayerHeader.gameObject.AddComponent<CanvasGroup>();

        headerCached = true;
    }

    /// anchoredPosition that puts the header in the middle of the screen.
    Vector2 HeaderCenterPos()
    {
        RectTransform h = currentPlayerHeader;
        Canvas canvas = h.GetComponentInParent<Canvas>();
        if (canvas == null) return headerBasePos;

        RectTransform root = (RectTransform)canvas.rootCanvas.transform;
        Vector2 saved = h.anchoredPosition;

        Vector3 center = root.TransformPoint(root.rect.center);
        h.position = new Vector3(center.x, center.y, h.position.z);
        Vector2 result = h.anchoredPosition;

        h.anchoredPosition = saved;
        return result;
    }

    /// Builds the header animation. Returns how long the polaroids should wait.
    float PlayHeader(bool startPaused)
    {
        headerSeq?.Kill();
        headerSeq = null;

        if (currentPlayerHeader == null) return 0f;
        CacheHeader();

        if (!headerAnim.animate)
        {
            SnapHeader();
            return 0f;
        }

        RectTransform h = currentPlayerHeader;
        Vector2 centerPos = HeaderCenterPos() + headerAnim.centerOffset;

        // Hidden start pose in the middle
        h.anchoredPosition = centerPos;
        h.localScale = headerBaseScale * headerAnim.appearStartScale;
        headerGroup.alpha = 0f;

        Sequence s = DOTween.Sequence().SetLink(gameObject, LinkBehaviour.KillOnDisable);
        s.AppendInterval(headerAnim.delay);

        // Pop in at the middle
        s.AppendCallback(() => PlaySfx(sfx.headerAppear));
        s.Append(h.DOScale(headerBaseScale * headerAnim.centerScale, headerAnim.appearDuration).SetEase(headerAnim.appearEase));
        s.Join(headerGroup.DOFade(1f, headerAnim.appearDuration * 0.5f));

        // Hold
        s.AppendInterval(headerAnim.holdTime);

        // Move to the top
        s.AppendCallback(() => PlaySfx(sfx.headerMove));
        s.Append(h.DOAnchorPos(headerBasePos, headerAnim.moveDuration).SetEase(headerAnim.moveEase));
        s.Join(h.DOScale(headerBaseScale, headerAnim.moveDuration).SetEase(headerAnim.moveEase));

        if (startPaused) s.Pause();
        headerSeq = s;

        float total = headerAnim.delay + headerAnim.appearDuration + headerAnim.holdTime + headerAnim.moveDuration;
        return Mathf.Max(0f, total + headerAnim.polaroidOffset);
    }

    void SnapHeader()
    {
        if (currentPlayerHeader == null) return;
        CacheHeader();
        headerSeq?.Kill();
        headerSeq = null;
        currentPlayerHeader.anchoredPosition = headerBasePos;
        currentPlayerHeader.localScale = headerBaseScale;
        headerGroup.alpha = 1f;
    }

    // ───────────────────────── SFX ─────────────────────────

    void PlaySfx(AudioClip[] clips)
    {
        if (!sfx.enabled || clips == null || clips.Length == 0) return;
        if (AudioManager.Instance == null) return;

        AudioClip clip = clips[Random.Range(0, clips.Length)];
        if (clip != null) AudioManager.Instance.PlaySFX(clip);
    }

    // ───────────────────────── Helpers ─────────────────────────

    bool HasChoice(int i) => choices != null && i >= 0 && i < choices.Length && choices[i] != null;

    /// A card takes part in animation if it has data, or if we're debugging without data.
    bool IsLive(int i) =>
        cards != null && i >= 0 && i < cards.Length && cards[i] != null &&
        (HasChoice(i) || debugForce);

    float Side(int i) => anim.alternateSides && i % 2 == 1 ? -1f : 1f;

    static Quaternion Z(float z) => Quaternion.Euler(0f, 0f, z);

    static float NormalizeAngle(float a) => a > 180f ? a - 360f : a;

    void Cache(ScenarioCard c)
    {
        if (c.cached || c.polaroid == null) return;

        c.basePos = c.polaroid.anchoredPosition;
        c.baseScale = c.polaroid.localScale;
        c.baseTilt = NormalizeAngle(c.polaroid.localEulerAngles.z);

        if (c.textBox != null)
        {
            c.textBoxBasePos = c.textBox.anchoredPosition;
            c.textBoxBaseScale = c.textBox.localScale;
            c.textBoxGroup = c.textBox.GetComponent<CanvasGroup>();
            if (c.textBoxGroup == null)
                c.textBoxGroup = c.textBox.gameObject.AddComponent<CanvasGroup>();
        }

        c.cached = true;
    }

    void KillCard(ScenarioCard c)
    {
        c.seq?.Kill();
        c.idle?.Kill();
        c.seq = null;
        c.idle = null;
    }

    void SetAlpha(ScenarioCard c, float a)
    {
        if (c.canvasGroup != null) c.canvasGroup.alpha = a;
    }

    void SetInteractable(ScenarioCard c, bool on)
    {
        if (c.canvasGroup != null)
        {
            c.canvasGroup.interactable = on;
            c.canvasGroup.blocksRaycasts = on;
        }
        if (c.button != null) c.button.interactable = on;
    }

    void SetHighlight(ScenarioCard c, bool on)
    {
        if (c.selectedHighlight != null) c.selectedHighlight.SetActive(on);
    }

    void UpdateConfirmButton()
    {
        if (confirmButton != null)
            confirmButton.interactable = SelectedIndex >= 0 && !isConfirming;
    }

    // ───────────────────────── Debug ─────────────────────────

    private bool debugForce;
    private Sequence debugSeq;
    private bool IsPlaying => Application.isPlaying;

    [FoldoutGroup("Debug"), ShowInInspector, ReadOnly, HideLabel, PropertyOrder(-1)]
    private string DebugState => !Application.isPlaying
        ? "Enter Play Mode to use debug buttons"
        : $"Selected: {(SelectedIndex < 0 ? "none" : SelectedIndex.ToString())}   " +
          $"Confirming: {isConfirming}   " +
          $"Waiting for round: {IsWaitingForRound}   " +
          $"Data: {(choices == null ? "none (debug)" : choices.Length + " choices")}";

    [FoldoutGroup("Debug"), Range(0.05f, 2f), OnValueChanged(nameof(ApplyDebugTimeScale))]
    [Tooltip("Slow motion for checking animations. Resets to 1 when this object is destroyed.")]
    public float debugTimeScale = 1f;

    [FoldoutGroup("Debug"), Tooltip("Which card the Full Demo picks.")]
    public int demoPickIndex = 0;

    [FoldoutGroup("Debug"), Tooltip("Pause between steps in the Full Demo.")]
    public float demoPause = 0.6f;

    [FoldoutGroup("Debug"), Tooltip("Optional. Real data for 'Random From Pool'.")]
    public List<ScenarioData> debugPool = new List<ScenarioData>();

    [FoldoutGroup("Debug"), ButtonGroup("Debug/Play"), Button("▶ Intro", ButtonSizes.Medium), EnableIf(nameof(IsPlaying))]
    public void DebugPlayIntro()
    {
        debugSeq?.Kill();
        StopWaitingForRound();
        debugForce = true;
        confirmSeq?.Kill();
        isConfirming = false;
        SelectedIndex = -1;

        BuildIntro(false);

        UpdateConfirmButton();
        ScheduleConfirmButtonForIntro();
    }

    [FoldoutGroup("Debug"), Button("▶ Round Transition → Intro", ButtonSizes.Medium), EnableIf(nameof(IsPlaying))]
    public void DebugRoundThenIntro()
    {
        if (RoundSystem.Instance == null)
        {
            Debug.LogWarning("[ScenarioPicker] No RoundSystem in the scene.");
            return;
        }

        debugSeq?.Kill();
        debugForce = true;
        confirmSeq?.Kill();
        isConfirming = false;
        SelectedIndex = -1;

        RoundSystem.Instance.OpenRoundScreen(1);
        UpdateConfirmButton();
        StartIntroWhenReady();
    }

    [FoldoutGroup("Debug"), ButtonGroup("Debug/Play"), Button("▶ Confirm Btn", ButtonSizes.Medium), EnableIf(nameof(IsPlaying))]
    public void DebugPlayConfirmButton()
    {
        HideConfirmButton(true);
        ShowConfirmButton(0f);
    }

    [FoldoutGroup("Debug"), ButtonGroup("Debug/Play"), Button("▶ Text Boxes", ButtonSizes.Medium), EnableIf(nameof(IsPlaying))]
    public void DebugPlayTextBoxes()
    {
        debugSeq?.Kill();
        if (cards == null) return;

        for (int i = 0; i < cards.Length; i++)
        {
            ScenarioCard c = cards[i];
            if (c == null || c.textBox == null || c.polaroid == null) continue;

            Cache(c);
            c.seq?.Kill();
            HideTextBox(c, Side(i));

            c.seq = DOTween.Sequence().SetLink(gameObject, LinkBehaviour.KillOnDisable)
                .AppendInterval(anim.introStagger * i)
                .Append(TextBoxIn(c));
        }
    }

    [FoldoutGroup("Debug"), ButtonGroup("Debug/Play"), Button("▶ Full Demo", ButtonSizes.Medium), EnableIf(nameof(IsPlaying))]
    public void DebugFullDemo()
    {
        DebugPlayIntro();

        int n = cards != null ? cards.Length : 0;
        if (n == 0) return;

        float introTime = IntroTotalTime();
        if (anim.confirmButtonShow == ConfirmButtonShowMode.AfterIntro)
            introTime += anim.confirmButtonDelay + anim.confirmButtonDuration;

        int pick = Mathf.Clamp(demoPickIndex, 0, n - 1);

        debugSeq = DOTween.Sequence().SetLink(gameObject, LinkBehaviour.KillOnDisable)
            .AppendInterval(introTime + demoPause)
            .AppendCallback(() => SelectScene(pick))
            .AppendInterval(anim.pressDuration + anim.selectDuration + demoPause)
            .AppendCallback(ConfirmSelection);
    }

    [FoldoutGroup("Debug"), ButtonGroup("Debug/Select"), Button("Select 0"), EnableIf(nameof(IsPlaying))]
    public void DebugSelect0() => DebugSelect(0);

    [FoldoutGroup("Debug"), ButtonGroup("Debug/Select"), Button("Select 1"), EnableIf(nameof(IsPlaying))]
    public void DebugSelect1() => DebugSelect(1);

    [FoldoutGroup("Debug"), ButtonGroup("Debug/Select"), Button("Clear"), EnableIf(nameof(IsPlaying))]
    public void DebugClear()
    {
        debugSeq?.Kill();
        ClearSelection();
    }

    [FoldoutGroup("Debug"), Button("Select Index"), EnableIf(nameof(IsPlaying))]
    public void DebugSelect(int index)
    {
        debugSeq?.Kill();
        debugForce |= choices == null;
        SelectScene(index);
    }

    [FoldoutGroup("Debug"), ButtonGroup("Debug/Confirm"), Button("✔ Confirm", ButtonSizes.Medium), EnableIf(nameof(IsPlaying))]
    public void DebugConfirm()
    {
        debugSeq?.Kill();
        debugForce |= choices == null;

        if (SelectedIndex < 0)
        {
            int n = cards != null ? cards.Length : 0;
            if (n == 0) return;
            SelectScene(Mathf.Clamp(demoPickIndex, 0, n - 1));
        }

        ConfirmSelection();
    }

    [FoldoutGroup("Debug"), ButtonGroup("Debug/Confirm"), Button("↺ Reset", ButtonSizes.Medium), EnableIf(nameof(IsPlaying))]
    public void DebugReset()
    {
        debugSeq?.Kill();
        confirmSeq?.Kill();
        isConfirming = false;
        SelectedIndex = -1;

        if (cards != null)
        {
            foreach (ScenarioCard c in cards)
            {
                if (c == null || c.polaroid == null) continue;
                Cache(c);
                KillCard(c);
                SnapTextBox(c);
                c.polaroid.anchoredPosition = c.basePos;
                c.polaroid.localScale = c.baseScale;
                c.polaroid.localRotation = Z(c.baseTilt);
                SetAlpha(c, 1f);
                SetInteractable(c, true);
                SetHighlight(c, false);
            }
        }

        SnapHeader();
        introExtraDelay = 0f;
        ShowConfirmButton(0f, instant: true);
        UpdateConfirmButton();
    }

    [FoldoutGroup("Debug"), ButtonGroup("Debug/Play"), Button("▶ Header", ButtonSizes.Medium), EnableIf(nameof(IsPlaying))]
    public void DebugPlayHeader()
    {
        debugSeq?.Kill();
        PlayHeader(false);
    }

    [FoldoutGroup("Debug"), Button("🎲 Random From Pool (real data)"), EnableIf("@IsPlaying && debugPool != null && debugPool.Count > 0")]
    public void DebugShowRandomFromPool()
    {
        debugSeq?.Kill();
        ShowRandomChoices(debugPool);
    }

    void ApplyDebugTimeScale()
    {
        if (Application.isPlaying) DOTween.timeScale = debugTimeScale;
    }

    void Start() => ApplyDebugTimeScale();

    void OnDestroy()
    {
        if (!Mathf.Approximately(debugTimeScale, 1f))
            DOTween.timeScale = 1f;
    }
}
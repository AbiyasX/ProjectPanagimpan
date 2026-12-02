using System.Collections;
using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(NameSetter))]
public class ScenarioSystem : MonoBehaviour
{
    [Header("Parts")]
    public ScreenChanger screenChanger;
    public ScenarioPicker scenarioPicker;
    public EmotionPicker emotionPicker;
    public FaceCapture faceCapture;
    public ProgressTracker progressTracker;

    [Header("Map")]
    public MapSystem mapSystem;
    public GameObject[] hideDuringMap;

    [Header("Cloud Transition")]
    public TransitionScript transitionScript;
    [MinValue(0)]
    public float cloudTransitionDuration = 1f;
    [Tooltip("Start the dialogue while the clouds are still opening, so characters are there as the scene appears.")]
    public bool startDialogueWhileOpening = true;
    [Range(0f, 1f), Tooltip("How far through the cloud opening the dialogue starts (0 = as they start to part).")]
    public float dialogueOpenPoint = 0.3f;
    [MinValue(0), Tooltip("Pause after the clouds fully open before dialogue starts (only when not starting while opening).")]
    public float revealDelay = 0.3f;
    [MinValue(0), Tooltip("Frames to wait under the clouds after loading so layout/sprites settle.")]
    public int settleFrames = 2;
    [MinValue(0), Tooltip("Max seconds to wait for the next area's music to load.")]
    public float audioLoadTimeout = 5f;

    [Header("GameUI")]
    public TextMeshProUGUI[] currentplayerText;
    public GameObject endResult;
    public ResultPanel resultPanel;
    [MinValue(0)]
    public int cameraScreenIndex = 2;

    [Header("Dialogue")]
    public DialogueSystem dialogueSystem;
    [Tooltip("Fallback ending dialogue, used when no outcome matches the reward result.")]
    public DialogueData endingDialogue;

    [Header("Outcome")]
    public RewardOutcomeSystem rewardOutcomeSystem;

    [Header("Area Background")]
    public Image backgroundImage;
    public SpriteRenderer backgroundRenderer;
    [MinValue(0)]
    public float backgroundFadeDuration = 0.5f;
    public bool keepBackgroundOnEnd = true;

    [Header("Game Settings")]
    [MinValue(1)]
    public int roundsPerArea = 3;
    [MinValue(1)]
    public int correctGuessesForReward = 2;

    [Header("Datas")]
    public AreasData[] SceneArea;

    private string currentPlayer;
    private bool playerSwitcher = true;
    private int startingPlayer;
    private int emotionPickerIndex;
    public bool gameStarted = false;

    bool isEmotionCorrect = false;
    bool isPLayerEmotionCorrect = false;

    private int Area_Index;
    private int rounds;
    private int correctGuesses;
    private string areaResultMessage;
    private bool isChangingArea;
    private bool dialoguePrepared;
    private bool holdOverallForTravel; // overall bar waits for the map traveler to fill it

    private NameSetter nameSetterScript;

    private void Awake()
    {
        if (screenChanger == null)
            screenChanger = FindAnyObjectByType<ScreenChanger>(FindObjectsInactive.Include);
        if (scenarioPicker == null)
            scenarioPicker = FindAnyObjectByType<ScenarioPicker>(FindObjectsInactive.Include);
        if (emotionPicker == null)
            emotionPicker = FindAnyObjectByType<EmotionPicker>(FindObjectsInactive.Include);
        if (faceCapture == null)
            faceCapture = FindAnyObjectByType<FaceCapture>(FindObjectsInactive.Include);
        if (mapSystem == null)
            mapSystem = FindAnyObjectByType<MapSystem>(FindObjectsInactive.Include);
        if (progressTracker == null)
            progressTracker = FindAnyObjectByType<ProgressTracker>(FindObjectsInactive.Include);
        if (resultPanel == null)
            resultPanel = FindAnyObjectByType<ResultPanel>(FindObjectsInactive.Include);
        if (transitionScript == null)
            transitionScript = FindAnyObjectByType<TransitionScript>(FindObjectsInactive.Include);
        if (rewardOutcomeSystem == null)
            rewardOutcomeSystem = FindAnyObjectByType<RewardOutcomeSystem>(FindObjectsInactive.Include);
    }

    private void OnEnable()
    {
        if (scenarioPicker != null) scenarioPicker.ScenarioSelected += OnScenarioSelected;
        if (emotionPicker != null) emotionPicker.EmotionPicked += OnEmotionPicked;
    }

    private void OnDisable()
    {
        if (scenarioPicker != null) scenarioPicker.ScenarioSelected -= OnScenarioSelected;
        if (emotionPicker != null) emotionPicker.EmotionPicked -= OnEmotionPicked;
    }

    private void Start()
    {
        nameSetterScript = GetComponent<NameSetter>();

        if (dialogueSystem == null)
            dialogueSystem = FindAnyObjectByType<DialogueSystem>(FindObjectsInactive.Include);

        screenChanger.SetVisible(false);
        if (faceCapture != null)
            faceCapture.SetActive(false);
        else
            Debug.LogWarning("ScenarioSystem: no FaceCapture in the scene. Add the FaceCapture component so the camera can read the player's face.", this);
        UpdateProgress(true);
    }

    void Update()
    {
        if (!gameStarted) return;

        if (faceCapture != null)
        {
            faceCapture.SetActiveIfChanged(RequiresCamera());
            if (scenarioPicker.CurrentScene != null && faceCapture.IsActive) emotionChecker();
        }

        foreach (TextMeshProUGUI text in currentplayerText)
            text.text = nextPlayer();
    }

    bool RequiresCamera()
    {
        return gameStarted && screenChanger.IsVisible && screenChanger.CurrentIndex == cameraScreenIndex;
    }

    void PlayDialogue(DialogueData dialogue, System.Action onFinished)
    {
        if (dialogueSystem == null || dialogue == null)
        {
            onFinished?.Invoke();
            return;
        }

        dialogueSystem.SetTextReplacement("{player1}", nameSetterScript.p1Name);
        dialogueSystem.SetTextReplacement("{player2}", nameSetterScript.p2Name);
        dialogueSystem.PlayDialogue(dialogue, onFinished);
    }

    /// <summary>Sets the dialogue up on screen without typing. Returns false if there's nothing to prepare.</summary>
    bool PrepareDialogue(DialogueData dialogue, System.Action onFinished)
    {
        if (dialogueSystem == null || dialogue == null) return false;

        dialogueSystem.SetTextReplacement("{player1}", nameSetterScript.p1Name);
        dialogueSystem.SetTextReplacement("{player2}", nameSetterScript.p2Name);
        return dialogueSystem.PrepareDialogue(dialogue, onFinished);
    }

    void SetCharacterSprites()
    {
        if (dialogueSystem == null || Area_Index < 0 || Area_Index >= SceneArea.Length) return;
        dialogueSystem.SetArea(SceneArea[Area_Index]);
    }

    void ShowAreaBackground(AreasData area, bool instant = false)
    {
        Sprite sprite = area != null ? area.background : null;

        if (sprite == null)
        {
            ClearBackground();
            return;
        }

        if (backgroundImage != null)
            SetImageSprite(backgroundImage, sprite, instant);

        if (backgroundRenderer != null)
            SetRendererSprite(backgroundRenderer, sprite, instant);

        if (backgroundImage == null && backgroundRenderer == null)
            Debug.LogWarning("ScenarioSystem: assign a Background Image or Background Renderer to show area backgrounds.");
    }

    void SetImageSprite(Image image, Sprite sprite, bool instant)
    {
        if (image.sprite == sprite && image.gameObject.activeSelf) return;

        image.DOKill();
        image.gameObject.SetActive(true);

        if (instant || backgroundFadeDuration <= 0f || image.sprite == null)
        {
            image.sprite = sprite;
            image.color = new Color(image.color.r, image.color.g, image.color.b, 1f);
            return;
        }

        float half = backgroundFadeDuration * 0.5f;
        DOTween.Sequence()
            .Append(image.DOFade(0f, half))
            .AppendCallback(() => image.sprite = sprite)
            .Append(image.DOFade(1f, half))
            .SetTarget(image);
    }

    void SetRendererSprite(SpriteRenderer renderer, Sprite sprite, bool instant)
    {
        if (renderer.sprite == sprite && renderer.gameObject.activeSelf) return;

        renderer.DOKill();
        renderer.gameObject.SetActive(true);

        if (instant || backgroundFadeDuration <= 0f || renderer.sprite == null)
        {
            renderer.sprite = sprite;
            renderer.color = new Color(renderer.color.r, renderer.color.g, renderer.color.b, 1f);
            return;
        }

        float half = backgroundFadeDuration * 0.5f;
        DOTween.Sequence()
            .Append(renderer.DOFade(0f, half))
            .AppendCallback(() => renderer.sprite = sprite)
            .Append(renderer.DOFade(1f, half))
            .SetTarget(renderer);
    }

    void ClearBackground()
    {
        if (backgroundImage != null)
        {
            backgroundImage.DOKill();
            backgroundImage.sprite = null;
            backgroundImage.gameObject.SetActive(false);
        }

        if (backgroundRenderer != null)
        {
            backgroundRenderer.DOKill();
            backgroundRenderer.sprite = null;
            backgroundRenderer.gameObject.SetActive(false);
        }
    }

    int ActivePlayerIndex()
    {
        return playerSwitcher ? startingPlayer : 1 - startingPlayer;
    }

    string nextPlayer()
    {
        return currentPlayer = ActivePlayerIndex() == 0 ? nameSetterScript.p1Name : nameSetterScript.p2Name;
    }

    string GetPlayerName(int index)
    {
        return index == 0 ? nameSetterScript.p1Name : nameSetterScript.p2Name;
    }

    void ShowResultPanel(int pickerIndex, Emotions pickedEmotion, Emotions faceEmotion, bool isCorrect, System.Action onContinue)
    {
        if (resultPanel == null)
        {
            Debug.LogWarning("No ResultPanel in the scene");
            onContinue?.Invoke();
            return;
        }

        Emotions p1Emotion = pickerIndex == 0 ? pickedEmotion : faceEmotion;
        Emotions p2Emotion = pickerIndex == 1 ? pickedEmotion : faceEmotion;

        resultPanel.ShowResult(nameSetterScript.p1Name, p1Emotion, nameSetterScript.p2Name, p2Emotion, isCorrect, onContinue);
    }

    /// <summary>Set up + start the current area right away (used for the very first area).</summary>
    public void CurrentArea()
    {
        screenChanger.SetVisible(false);
        if (Area_Index >= SceneArea.Length) return;

        PrepareArea(false);
        PlayAreaDialogue();
    }

    /// <summary>Everything visual/audio for the area: music, background, characters. No dialogue yet.</summary>
    void PrepareArea(bool instant)
    {
        if (Area_Index >= SceneArea.Length) return;

        AreasData area = SceneArea[Area_Index];
        AudioManager.Instance.PlayBGM(area.BackgroundMusic);
        ShowAreaBackground(area, instant);
        SetCharacterSprites();
    }

    /// <summary>Starts the area's dialogue, then gameplay (or the ending for story-only areas).</summary>
    void PlayAreaDialogue()
    {
        if (Area_Index >= SceneArea.Length) return;

        AreasData area = SceneArea[Area_Index];
        PlayDialogue(area.areaDialogue, AfterAreaDialogue());
    }

    /// <summary>Puts the area dialogue on screen (no typing) while the clouds cover the screen.</summary>
    bool PrepareAreaDialogue()
    {
        if (Area_Index >= SceneArea.Length) return false;
        return PrepareDialogue(SceneArea[Area_Index].areaDialogue, AfterAreaDialogue());
    }

    /// <summary>
    /// What happens after the area dialogue. An area with no scenarios is a story-only area
    /// (like the final one): go straight to the ending.
    /// </summary>
    System.Action AfterAreaDialogue()
    {
        AreasData area = SceneArea[Area_Index];
        bool hasGameplay = area.possbileScenarios != null && area.possbileScenarios.Length > 0;
        return hasGameplay ? (System.Action)continueButton : EndGame;
    }

    public void continueButton()
    {
        screenChanger.SetVisible(true);
        GetRandomScenario();
    }

    void nextArea()
    {
        Area_Index++;
        bool finished = Area_Index >= SceneArea.Length;
        if (!finished)
        {
            startingPlayer = Area_Index % 2;
            playerSwitcher = true;
            correctGuesses = 0;
        }
        isChangingArea = true;
        bool hasMap = mapSystem != null && Area_Index < mapSystem.NodeCount;

        // Don't fill the overall bar now; the traveler fills it on the map
        holdOverallForTravel = hasMap && progressTracker != null;

        WaitForRewardPanel(() =>
        {
            if (hasMap)
            {
                // 1) Clouds cover -> hide game UI + build the map view -> clouds open on a ready map
                // 2) Travel animation plays
                // 3) Clouds cover the map -> hide map + load next area -> clouds open on a ready scene
                PlayCloudTransition(
                    done => StartCoroutine(LoadMap(done)),
                    () => PlayMapTravel(finished));
            }
            else
            {
                // No map: one transition, load under the clouds, open on a ready scene
                TransitionIntoNextArea(finished);
            }
        });
    }

    void TransitionIntoNextArea(bool finished)
    {
        if (startDialogueWhileOpening)
        {
            PlayCloudTransition(
                done => StartCoroutine(LoadNextArea(finished, done)),
                null,
                () => StartAreaAfter(finished, cloudTransitionDuration * dialogueOpenPoint));
        }
        else
        {
            PlayCloudTransition(
                done => StartCoroutine(LoadNextArea(finished, done)),
                () => StartAreaAfter(finished, revealDelay));
        }
    }

    /// <summary>Runs while the clouds are closed: get the map on screen and the camera on the traveler.</summary>
    IEnumerator LoadMap(System.Action done)
    {
        screenChanger.SetVisible(false);
        SetGameUIVisible(false);
        mapSystem.PrepareTravel();

        // Let the camera / line renderer settle before revealing
        for (int i = 0; i < Mathf.Max(1, settleFrames); i++)
            yield return null;

        done();
    }

    /// <summary>Runs while the clouds are closed. Calls done() when everything is ready.</summary>
    IEnumerator LoadNextArea(bool finished, System.Action done)
    {
        screenChanger.SetVisible(false);
        if (mapSystem != null)
            mapSystem.HideMap();

        dialoguePrepared = false;

        if (finished)
        {
            PrepareEnding();
            dialoguePrepared = PrepareEndingDialogue();
        }
        else
        {
            AreasData area = SceneArea[Area_Index];

            // Make sure the next music is loaded before it starts
            // (cast through object so this compiles whatever type BackgroundMusic is)
            AudioClip clip = (object)area.BackgroundMusic as AudioClip;
            if (clip != null && clip.loadState != AudioDataLoadState.Loaded)
            {
                clip.LoadAudioData();
                float t = 0f;
                while (clip.loadState == AudioDataLoadState.Loading && t < audioLoadTimeout)
                {
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            PrepareArea(true); // instant swap, nobody can see it
            SetGameUIVisible(true);
            dialoguePrepared = PrepareAreaDialogue(); // panel + characters ready, text not typed yet
        }

        // Let Unity finish layout / sprite uploads before revealing
        for (int i = 0; i < settleFrames; i++)
            yield return null;

        done();
    }

    /// <summary>Starts the area dialogue (or ending) after a delay.</summary>
    void StartAreaAfter(bool finished, float delay)
    {
        DOVirtual.DelayedCall(delay, () =>
        {
            isChangingArea = false;

            if (finished)
                Debug.Log("You Finished The AREAS!!!");

            // Dialogue was already set up under the clouds -> just start typing
            if (dialoguePrepared && dialogueSystem != null && dialogueSystem.IsPrepared)
            {
                dialoguePrepared = false;
                dialogueSystem.StartPreparedDialogue();
                return;
            }

            // Nothing prepared (no dialogue) -> do the normal flow
            dialoguePrepared = false;
            if (finished)
                EndGame();
            else
                PlayAreaDialogue();
        }).SetLink(gameObject);
    }

    void PlayCloudTransition(System.Action<System.Action> load, System.Action onFinished, System.Action onOpening = null)
    {
        TransitionScript transition = transitionScript != null ? transitionScript : TransitionScript.Instance;

        if (transition == null)
        {
            Debug.LogWarning("No TransitionScript in the scene, skipping cloud transition");
            load(() =>
            {
                onOpening?.Invoke();
                onFinished?.Invoke();
            });
            return;
        }

        if (!transition.gameObject.activeInHierarchy)
        {
            Debug.LogWarning($"TransitionScript on '{transition.gameObject.name}' is inactive. Turn it (and its parents) on so the clouds can show.", transition);
            transition.gameObject.SetActive(true);
        }

        transition.PlayTransitionWithLoading(cloudTransitionDuration, 0f, load, onFinished, onOpening);
    }

    void WaitForRewardPanel(System.Action onFinished)
    {
        RewardPanelScript panel = RewardSystem.Instance != null ? RewardSystem.Instance.rewardPanel : null;

        if (panel == null || !panel.IsShowing)
        {
            onFinished?.Invoke();
            return;
        }

        screenChanger.SetVisible(false);

        System.Action handler = null;
        handler = () =>
        {
            panel.Closed -= handler;
            onFinished?.Invoke();
        };
        panel.Closed += handler;
    }

    void SetGameUIVisible(bool visible)
    {
        if (hideDuringMap == null) return;
        foreach (GameObject ui in hideDuringMap)
            if (ui != null)
                ui.SetActive(visible);
    }

    void ShowNextUI()
    {
        bool roundFinished = screenChanger.NextScreen();
        Debug.Log($"ScenarioSystem: next screen -> {screenChanger.CurrentIndex} of {screenChanger.ScreenCount} screens. Round finished: {roundFinished}. Rounds done: {(roundFinished ? rounds + 1 : rounds)}/{roundsPerArea}", this);
        if (!roundFinished) return;

        rounds++;

        if (rounds >= roundsPerArea)
        {
            areaResultMessage = CheckAreaReward();
            nextArea();
            rounds = 0;
        }
        else
        {
            startingPlayer = 1 - startingPlayer;
        }

        UpdateProgress(false);
    }

    /// <summary>Traveler moves on the map while the overall bar fills along with it.</summary>
    void PlayMapTravel(bool finished)
    {
        float fillFrom = progressTracker != null ? progressTracker.OverallValue : 0f;
        float fillTo = progressTracker != null
            ? progressTracker.GetOverall(Area_Index, 0, SceneArea.Length, roundsPerArea)
            : 0f;

        if (progressTracker == null)
            Debug.LogWarning("ScenarioSystem: no ProgressTracker assigned, the map can't fill the overall slider.", this);
        else
            Debug.Log($"ScenarioSystem: map travel fills overall {fillFrom:P0} -> {fillTo:P0}", this);

        mapSystem.PlayTravel(Area_Index,
            () =>
            {
                holdOverallForTravel = false;
                UpdateProgress(true); // snap to the exact final value
                TransitionIntoNextArea(finished);
            },
            t =>
            {
                if (progressTracker != null)
                    progressTracker.SetOverall(Mathf.Lerp(fillFrom, fillTo, t), true);
            });
    }

    void UpdateProgress(bool instant)
    {
        if (progressTracker != null)
            progressTracker.SetProgress(Area_Index, rounds, SceneArea.Length, roundsPerArea, instant, !holdOverallForTravel);
    }

    private void GetRandomScenario()
    {
        playerSwitcher = true;
        if (Area_Index >= SceneArea.Length) return;

        // Start the round screen FIRST so the picker sees it and waits for its outro
        if (screenChanger.IsVisible && RoundSystem.Instance != null)
            RoundSystem.Instance.OpenRoundScreen(rounds + 1);

        // Fills the cards now (hidden), deals them in when the round outro ends
        scenarioPicker.ShowRandomChoices(SceneArea[Area_Index].possbileScenarios);
    }

    public void SelectScene(int index)
    {
        scenarioPicker.SelectScene(index);
    }

    void OnScenarioSelected(ScenarioData scenario)
    {
        playerSwitcher = true;
        ShowNextUI();
    }

    void OnEmotionPicked(Emotions emotion)
    {
        emotionPickerIndex = ActivePlayerIndex();
        playerSwitcher = false;
        ShowNextUI();
    }

    public bool emotionChecker()
    {
        Emotions faceEmotion = faceCapture != null ? faceCapture.CurrentEmotion : Emotions.None;
        Emotions picked = emotionPicker.PickedEmotion;
        ScenarioData scene = scenarioPicker.CurrentScene;

        if (faceEmotion != Emotions.None && picked != Emotions.None &&
            scene.emotionsRequirment.HasFlag(faceEmotion) && scene.emotionsRequirment.HasFlag(picked))
        {
            return isEmotionCorrect = true;
        }

        return isEmotionCorrect = false;
    }

    public bool playerEmotionChecker()
    {
        return isPLayerEmotionCorrect = faceCapture != null && faceCapture.IsShowing(emotionPicker.PickedEmotion);
    }

    public void scenarioCondition()
    {
        if (resultPanel != null && resultPanel.IsShowing) return;

        playerEmotionChecker();
        emotionChecker();
        int pickerIndex = emotionPickerIndex;
        string pickerName = GetPlayerName(pickerIndex);
        Emotions faceEmotion = faceCapture != null ? faceCapture.CurrentEmotion : Emotions.None;
        Emotions pickedEmotion = emotionPicker.PickedEmotion;
        bool isCorrect = isPLayerEmotionCorrect;

        if (isCorrect)
            correctGuesses++;

        ShowResultPanel(pickerIndex, pickedEmotion, faceEmotion, isCorrect, () =>
        {
            ContinueAfterResult(pickerName, isCorrect);
        });
    }

    void ContinueAfterResult(string lastPlayer, bool isCorrect)
    {
        string rewardMessage = $"\nCorrect guesses: {correctGuesses}/{roundsPerArea}";

        ShowNextUI();

        // Don't load the next round's scenarios / round screen while switching areas,
        // the new area will do it after its dialogue (continueButton).
        if (!isChangingArea)
            GetRandomScenario();

        if (!string.IsNullOrEmpty(areaResultMessage))
        {
            rewardMessage = areaResultMessage;
            areaResultMessage = null;
        }

        if (NotificationSystem.Instance == null)
        {
            Debug.LogWarning("No NotificationSystem in the scene");
            return;
        }

        if (isCorrect)
            NotificationSystem.Instance.ShowCorrect($"You guessed {lastPlayer}'s emotion correctly!" + rewardMessage);
        else
            NotificationSystem.Instance.ShowWrong($"You did not guess {lastPlayer}'s emotion correctly!" + rewardMessage);
    }

    string CheckAreaReward()
    {
        string result = $"\nArea finished! Correct guesses: {correctGuesses}/{roundsPerArea}";

        if (correctGuesses < correctGuessesForReward)
            return result + $"\nYou needed {correctGuessesForReward} to get the reward.";

        AreasData area = SceneArea[Area_Index];
        area.onRewardEarned?.Invoke();

        return string.IsNullOrEmpty(area.rewardName) ? result : result + $"\nYou earned: {area.rewardName}!";
    }

    /// <summary>Hide gameplay for the ending (safe to call more than once).</summary>
    void PrepareEnding()
    {
        gameStarted = false;
        screenChanger.HideAll();
        if (faceCapture != null)
            faceCapture.SetActive(false);

        if (!keepBackgroundOnEnd)
            ClearBackground();
    }

    void EndGame()
    {
        PrepareEnding();
        DialogueData dialogue = GetEndingDialogue(out RewardOutcome outcome);
        PlayDialogue(dialogue, () => ShowEndResult(outcome));
    }

    /// <summary>Puts the ending dialogue on screen (no typing) while covered.</summary>
    bool PrepareEndingDialogue()
    {
        DialogueData dialogue = GetEndingDialogue(out RewardOutcome outcome);
        return PrepareDialogue(dialogue, () => ShowEndResult(outcome));
    }

    DialogueData GetEndingDialogue(out RewardOutcome outcome)
    {
        // Pick the ending BEFORE the dialogue so we know which dialogue to play
        int rewardResult = RewardSystem.Instance != null ? RewardSystem.Instance.CollectedCount : 0;
        outcome = rewardOutcomeSystem != null ? rewardOutcomeSystem.GetOutcome(rewardResult) : null;

        if (rewardOutcomeSystem == null)
            Debug.LogWarning("No RewardOutcomeSystem in the scene, using the fallback ending dialogue");

        // Use the outcome's dialogue, or fall back to endingDialogue
        return (outcome != null && outcome.dialogue != null) ? outcome.dialogue : endingDialogue;
    }

    // ───────────────────────── Cheats (Play Mode only) ─────────────────────────

    public enum CheatRewardMode { KeepCurrent, CollectAll, CollectNone, CollectCount }

    [FoldoutGroup("Cheats"), Tooltip("What to do with the rewards before jumping to the ending. The ending you get depends on how many are collected.")]
    public CheatRewardMode cheatRewards = CheatRewardMode.KeepCurrent;

    [FoldoutGroup("Cheats"), ShowIf("@cheatRewards == CheatRewardMode.CollectCount"), MinValue(0)]
    public int cheatRewardCount = 2;

    [FoldoutGroup("Cheats"), Tooltip("Skip the ending dialogue and go straight to the end result screen.")]
    public bool cheatSkipEndingDialogue = false;

    [FoldoutGroup("Cheats"), Button("⏭ Skip To Ending", ButtonSizes.Large), EnableIf("@UnityEngine.Application.isPlaying")]
    public void CheatSkipToEnding()
    {
        Debug.Log($"[CHEAT] Skipping to the ending (rewards: {cheatRewards}, skip dialogue: {cheatSkipEndingDialogue})", this);

        StopAllCoroutines();
        ApplyCheatRewards();

        // Close whatever is on screen right now
        if (RoundSystem.Instance != null && RoundSystem.Instance.IsShowing)
            RoundSystem.Instance.CloseRoundScreen();
        if (mapSystem != null)
            mapSystem.HideMap();

        // Pretend every area is done
        Area_Index = SceneArea.Length;
        rounds = 0;
        isChangingArea = false;
        dialoguePrepared = false;
        holdOverallForTravel = false;
        UpdateProgress(true);

        if (cheatSkipEndingDialogue)
        {
            PrepareEnding();
            GetEndingDialogue(out RewardOutcome outcome);
            ShowEndResult(outcome);
        }
        else
        {
            EndGame();
        }
    }

    /// Ends the dialogue that's playing right now; the game carries on as if it was tapped through.
    [FoldoutGroup("Cheats"), PropertySpace(10), Button("⏭ Skip Dialogue", ButtonSizes.Large), EnableIf("@UnityEngine.Application.isPlaying")]
    public void CheatSkipDialogue()
    {
        if (dialogueSystem == null || (!dialogueSystem.IsPlaying && !dialogueSystem.IsPrepared))
        {
            Debug.LogWarning("[CHEAT] No dialogue is playing.", this);
            return;
        }

        Debug.Log("[CHEAT] Skipping dialogue", this);
        dialogueSystem.SkipDialogue();
    }

    [FoldoutGroup("Cheats"), ShowInInspector, LabelText("Skip All Dialogue"), Tooltip("Testing: every dialogue ends as soon as it starts.")]
    bool CheatSkipAllDialogue
    {
        get => dialogueSystem != null && dialogueSystem.skipAllDialogue;
        set { if (dialogueSystem != null) dialogueSystem.skipAllDialogue = value; }
    }

    [FoldoutGroup("Cheats"), PropertySpace(10), Tooltip("Give the area's reward when skipping it (as if you got enough correct guesses).")]
    public bool cheatEarnAreaReward = false;

    [FoldoutGroup("Cheats"), ShowInInspector, ReadOnly, LabelText("Current Area")]
    string CheatCurrentArea => SceneArea == null ? "-" :
        Area_Index >= SceneArea.Length ? "Finished" :
        $"{Area_Index} ({(SceneArea[Area_Index] != null ? SceneArea[Area_Index].name : "empty")}), round {rounds + 1}/{roundsPerArea}";

    /// Finishes the current area right away and goes to the next one (map travel + clouds, like normal).
    [FoldoutGroup("Cheats"), Button("⏩ Skip Current Area", ButtonSizes.Large), EnableIf("@UnityEngine.Application.isPlaying")]
    public void CheatSkipArea()
    {
        if (!CanCheatChangeArea()) return;

        Debug.Log($"[CHEAT] Skipping area {Area_Index} (earn reward: {cheatEarnAreaReward})", this);
        CloseRoundForCheat();

        if (cheatEarnAreaReward)
        {
            correctGuesses = Mathf.Max(correctGuesses, correctGuessesForReward);
            areaResultMessage = CheckAreaReward(); // gives the reward (reward panel shows first)
        }

        rounds = 0;
        nextArea();
        UpdateProgress(false);
    }

    /// Jumps to any area (0 = first). The traveler moves there on the map. Rewards of skipped areas are not given.
    [FoldoutGroup("Cheats"), Button("⏩ Jump To Area"), EnableIf("@UnityEngine.Application.isPlaying")]
    public void CheatJumpToArea(int areaIndex)
    {
        if (!CanCheatChangeArea()) return;

        if (SceneArea == null || areaIndex < 0 || areaIndex >= SceneArea.Length)
        {
            Debug.LogWarning($"[CHEAT] Area {areaIndex} doesn't exist (0 to {(SceneArea != null ? SceneArea.Length - 1 : -1)}).", this);
            return;
        }

        if (areaIndex == Area_Index)
        {
            Debug.LogWarning("[CHEAT] Already in that area.", this);
            return;
        }

        Debug.Log($"[CHEAT] Jumping from area {Area_Index} to area {areaIndex}", this);
        CloseRoundForCheat();

        rounds = 0;
        Area_Index = areaIndex - 1; // nextArea() adds 1
        nextArea();
        UpdateProgress(false);
    }

    bool CanCheatChangeArea()
    {
        if (SceneArea == null || Area_Index >= SceneArea.Length)
        {
            Debug.LogWarning("[CHEAT] The game is already finished.", this);
            return false;
        }
        if (isChangingArea)
        {
            Debug.LogWarning("[CHEAT] Already moving to the next area, wait for it to finish.", this);
            return false;
        }
        return true;
    }

    /// Hides the round's screens so nothing is left open behind the clouds.
    void CloseRoundForCheat()
    {
        // Close any dialogue without letting it start a round afterwards
        if (dialogueSystem != null && (dialogueSystem.IsPlaying || dialogueSystem.IsPrepared))
            dialogueSystem.StopDialogue();

        if (RoundSystem.Instance != null && RoundSystem.Instance.IsShowing)
            RoundSystem.Instance.CloseRoundScreen();

        if (resultPanel != null && resultPanel.IsShowing)
            Debug.LogWarning("[CHEAT] A result panel is open; it will stay until it's closed.", this);

        screenChanger.SetVisible(false);
        int guard = screenChanger.ScreenCount + 1;
        while (screenChanger.CurrentIndex != 0 && guard-- > 0)
            screenChanger.NextScreen(); // back to the first screen for the next area

        if (faceCapture != null)
            faceCapture.SetActive(false);
    }

    void ApplyCheatRewards()
    {
        RewardSystem rs = RewardSystem.Instance;
        if (rs == null || cheatRewards == CheatRewardMode.KeepCurrent) return;

        // Set directly (not Collect()) so no reward pop-up panels appear
        for (int i = 0; i < rs.rewards.Count; i++)
        {
            bool collect = cheatRewards == CheatRewardMode.CollectAll ||
                           (cheatRewards == CheatRewardMode.CollectCount && i < cheatRewardCount);
            rs.rewards[i].isCollected = collect;
        }
    }

    void ShowEndResult(RewardOutcome outcome)
    {
        endResult.SetActive(true);

        // Play the reward pop/shake now that the end result UI is visible
        if (RewardSystem.Instance != null)
            RewardSystem.Instance.ShowRewards();
        else
            Debug.LogWarning("No RewardSystem in the scene");

        if (outcome != null)
            outcome.onOutcome?.Invoke();
        else if (rewardOutcomeSystem != null)
            rewardOutcomeSystem.onNoMatch?.Invoke();
    }
}
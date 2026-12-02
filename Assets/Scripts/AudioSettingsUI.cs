using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hooks 3 sliders (Master / BG / SFX) to the AudioManager.
/// Put it on your settings panel and drag the sliders in. No OnValueChanged setup needed.
/// </summary>
public class AudioSettingsUI : MonoBehaviour
{
    [Header("Sliders")]
    public Slider masterSlider;
    public Slider bgmSlider;
    public Slider sfxSlider;

    [Header("Value Labels (optional)")]
    public TextMeshProUGUI masterValueText;
    public TextMeshProUGUI bgmValueText;
    public TextMeshProUGUI sfxValueText;
    [Tooltip("{0} = 0 to 100.")]
    public string valueFormat = "{0}%";

    [Header("SFX Preview")]
    [Tooltip("Plays while dragging the SFX slider so you can hear the new volume.")]
    public AudioClip sfxPreviewClip;
    [Tooltip("Minimum seconds between preview sounds.")]
    public float previewCooldown = 0.12f;

    [Header("Pause")]
    [Tooltip("Pause the game while this settings panel is open.")]
    public bool pauseGameWhileOpen = true;
    [Tooltip("Also pause the background music while the panel is open.")]
    public bool pauseMusic = false;

    /// True while a settings panel has the game paused.
    public static bool IsPaused { get; private set; }

    float lastPreviewTime = -999f;
    AudioManager boundManager;

    bool pausedByMe;
    float timeScaleBeforePause = 1f;
    bool musicPausedByMe;

    void OnEnable()
    {
        SetupSlider(masterSlider);
        SetupSlider(bgmSlider);
        SetupSlider(sfxSlider);

        if (masterSlider != null) masterSlider.onValueChanged.AddListener(OnMasterChanged);
        if (bgmSlider != null) bgmSlider.onValueChanged.AddListener(OnBgmChanged);
        if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(OnSfxChanged);

        // If this wakes up before the scene's AudioManager, sync as soon as it's ready
        AudioManager.InstanceReady += Bind;

        Bind();
    }

    void Start()
    {
        // Second chance, after every Awake in the scene has run
        Bind();
    }

    void OnDisable()
    {
        if (masterSlider != null) masterSlider.onValueChanged.RemoveListener(OnMasterChanged);
        if (bgmSlider != null) bgmSlider.onValueChanged.RemoveListener(OnBgmChanged);
        if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(OnSfxChanged);

        AudioManager.InstanceReady -= Bind;
        Unbind();

        Resume();
    }

    void OnDestroy()
    {
        Resume(); // never leave the game frozen if the panel is destroyed while open
    }

    // ───────────────────────── Button functions ─────────────────────────

    [Header("Panel")]
    [Tooltip("The panel that opens/closes. Leave empty to use this object.")]
    public GameObject panelRoot;

    GameObject Panel => panelRoot != null ? panelRoot : gameObject;

    /// Button: open the settings panel (pauses the game).
    public void OpenSettings()
    {
        Panel.SetActive(true);
        Pause(); // in case the panel is a different object than this one
    }

    /// Button: close the settings panel (resumes the game).
    public void CloseSettings()
    {
        Resume();
        Panel.SetActive(false);
    }

    /// Button: open if closed, close if open (e.g. the pause icon).
    public void ToggleSettings()
    {
        if (Panel.activeSelf) CloseSettings();
        else OpenSettings();
    }

    /// Button: pause the game without opening anything.
    public void PauseGame() => Pause();

    /// Button: resume the game without closing anything.
    public void ResumeGame() => Resume();

    // ───────────────────────── Pause ─────────────────────────

    void Pause()
    {
        if (!pauseGameWhileOpen || pausedByMe) return;

        timeScaleBeforePause = Time.timeScale;
        Time.timeScale = 0f;
        pausedByMe = true;
        IsPaused = true;

        if (pauseMusic && AudioManager.Instance != null && AudioManager.Instance.audioSource != null
            && AudioManager.Instance.audioSource.isPlaying)
        {
            AudioManager.Instance.audioSource.Pause();
            musicPausedByMe = true;
        }
    }

    void Resume()
    {
        if (pausedByMe)
        {
            // If something else changed the time scale while paused (e.g. a scene change set it to 1), leave it
            if (Time.timeScale == 0f) Time.timeScale = timeScaleBeforePause > 0f ? timeScaleBeforePause : 1f;
            pausedByMe = false;
            IsPaused = false;
        }

        if (musicPausedByMe)
        {
            if (AudioManager.Instance != null && AudioManager.Instance.audioSource != null)
                AudioManager.Instance.audioSource.UnPause();
            musicPausedByMe = false;
        }
    }

    /// Hooks onto the current AudioManager (the one in this scene) and shows its saved volumes.
    void Bind()
    {
        AudioManager am = AudioManager.Instance;

        if (am != boundManager)
        {
            Unbind();
            boundManager = am;
            if (boundManager != null) boundManager.VolumeChanged += Refresh;
        }

        Refresh();
    }

    void Unbind()
    {
        if (boundManager != null) boundManager.VolumeChanged -= Refresh;
        boundManager = null;
    }

    /// Hook a "Reset" button to this if you want one.
    public void ResetToDefaults()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.ResetVolumes();
    }

    // ───────────────────────── Internals ─────────────────────────

    void OnMasterChanged(float v)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.MasterVolume = v;
    }

    void OnBgmChanged(float v)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.BGMVolume = v;
    }

    void OnSfxChanged(float v)
    {
        if (AudioManager.Instance == null) return;
        AudioManager.Instance.SFXVolume = v;

        if (sfxPreviewClip != null && Time.unscaledTime - lastPreviewTime >= previewCooldown)
        {
            lastPreviewTime = Time.unscaledTime;
            AudioManager.Instance.PlaySFX(sfxPreviewClip);
        }
    }

    /// Puts the sliders + labels in sync with the AudioManager.
    void Refresh()
    {
        AudioManager am = AudioManager.Instance;
        if (am == null) return;

        SetSlider(masterSlider, masterValueText, am.MasterVolume);
        SetSlider(bgmSlider, bgmValueText, am.BGMVolume);
        SetSlider(sfxSlider, sfxValueText, am.SFXVolume);
    }

    void SetSlider(Slider slider, TextMeshProUGUI label, float value)
    {
        if (slider != null) slider.SetValueWithoutNotify(value);
        if (label != null) label.text = string.Format(valueFormat, Mathf.RoundToInt(value * 100f));
    }

    static void SetupSlider(Slider slider)
    {
        if (slider == null) return;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
    }
}
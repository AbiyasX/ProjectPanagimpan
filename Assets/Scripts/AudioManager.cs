using UnityEngine;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Sources")]
    [Tooltip("Plays the background music. (Kept the old name so your scene setup still works.)")]
    public AudioSource audioSource;
    [Tooltip("Plays sound effects. Leave empty and one is created automatically.")]
    public AudioSource sfxSource;
    [Tooltip("Off (simple) = each scene uses its own AudioManager; volumes are shared through PlayerPrefs.\nOn = the first AudioManager survives scene loads (music keeps playing between scenes).")]
    public bool persistAcrossScenes = false;
    [Tooltip("Loop the background music.")]
    public bool loopBGM = true;
    [Tooltip("When a scene with its own AudioManager loads, play that scene's music (its Audio Source clip with Play On Awake) on the surviving AudioManager.")]
    public bool handOverSceneMusic = true;
    [Tooltip("If the same music is already playing, keep it going instead of restarting it.")]
    public bool dontRestartSameMusic = true;

    [Header("Audio Clips")]
    public AudioClip clickSFX;
    public AudioClip declineSFX;

    [Header("Volume (0 - 1)")]
    [Range(0f, 1f)][SerializeField] private float masterVolume = 1f;
    [Range(0f, 1f)][SerializeField] private float bgmVolume = 0.8f;
    [Range(0f, 1f)][SerializeField] private float sfxVolume = 1f;

    [Tooltip("Makes the sliders feel more natural (low values get quieter faster, like real volume knobs).")]
    public bool smoothVolumeCurve = true;
    [Tooltip("Remember the volumes between play sessions.")]
    public bool saveSettings = true;

    /// Fired whenever any volume changes (sliders use this to stay in sync).
    public event System.Action VolumeChanged;

    /// Fired when an AudioManager has loaded its saved volumes and is ready (e.g. after a scene loads).
    public static event System.Action InstanceReady;

    const string MasterKey = "Audio_Master";
    const string BgmKey = "Audio_BGM";
    const string SfxKey = "Audio_SFX";

    // Defaults, used by ResetVolumes()
    float defaultMaster, defaultBgm, defaultSfx;

    // ───────────────────────── Volumes ─────────────────────────

    public float MasterVolume
    {
        get => masterVolume;
        set { masterVolume = Mathf.Clamp01(value); OnVolumeChanged(); }
    }

    public float BGMVolume
    {
        get => bgmVolume;
        set { bgmVolume = Mathf.Clamp01(value); OnVolumeChanged(); }
    }

    public float SFXVolume
    {
        get => sfxVolume;
        set { sfxVolume = Mathf.Clamp01(value); OnVolumeChanged(); }
    }

    // For Slider "On Value Changed" (pick the Dynamic float version)
    public void SetMasterVolume(float value) => MasterVolume = value;
    public void SetBGMVolume(float value) => BGMVolume = value;
    public void SetSFXVolume(float value) => SFXVolume = value;

    public void ResetVolumes()
    {
        masterVolume = defaultMaster;
        bgmVolume = defaultBgm;
        sfxVolume = defaultSfx;
        OnVolumeChanged();
    }

    // ───────────────────────── Lifecycle ─────────────────────────

    private void Awake()
    {
        if (!persistAcrossScenes)
        {
            // Simple mode: every scene has its own AudioManager.
            // The newest one takes over; volumes come from PlayerPrefs.
            Instance = this;
            InitVolumes();
            return;
        }

        if (Instance != null && Instance != this)
        {
            // This scene has its own AudioManager, but one already survived from an earlier scene.
            // Hand this scene's music over to it, then remove this copy.
            if (handOverSceneMusic && audioSource != null && audioSource.clip != null && audioSource.playOnAwake)
            {
                audioSource.Stop();
                Instance.PlayBGM(audioSource.clip);
            }

            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        InitVolumes();
    }

    void InitVolumes()
    {
        defaultMaster = masterVolume;
        defaultBgm = bgmVolume;
        defaultSfx = sfxVolume;

        // Separate source for SFX so music and effects have their own volume
        if (sfxSource == null || sfxSource == audioSource)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
        }

        LoadVolumes();
        ApplyVolumes();

        // Let any settings UI that woke up first sync to the saved values
        InstanceReady?.Invoke();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnValidate()
    {
        // Lets you drag the volume sliders in the Inspector while playing
        if (Application.isPlaying && Instance == this)
            ApplyVolumes();
    }

    // ───────────────────────── Playback ─────────────────────────

    public void PlayBGM(AudioClip clip)
    {
        if (audioSource == null) return;

        if (dontRestartSameMusic && clip != null && audioSource.clip == clip && audioSource.isPlaying)
            return;

        audioSource.clip = clip;
        audioSource.loop = loopBGM;
        audioSource.Play();
    }

    public void StopBGM()
    {
        if (audioSource != null) audioSource.Stop();
    }

    public void PlaySFX(AudioClip clip)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.PlayOneShot(clip);
    }

    /// Play a sound effect a bit quieter/louder than normal (0 - 1). Still follows the SFX + Master volume.
    public void PlaySFX(AudioClip clip, float volumeScale)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
    }

    public void playClickSFX() => PlaySFX(clickSFX);

    public void playDeclineSFX() => PlaySFX(declineSFX);

    // ───────────────────────── Internals ─────────────────────────

    void OnVolumeChanged()
    {
        ApplyVolumes();
        SaveVolumes();
        VolumeChanged?.Invoke();
    }

    void ApplyVolumes()
    {
        float master = Curve(masterVolume);

        if (audioSource != null) audioSource.volume = master * Curve(bgmVolume);
        if (sfxSource != null) sfxSource.volume = master * Curve(sfxVolume);
    }

    float Curve(float v) => smoothVolumeCurve ? v * v : v;

    void LoadVolumes()
    {
        if (!saveSettings) return;

        masterVolume = PlayerPrefs.GetFloat(MasterKey, masterVolume);
        bgmVolume = PlayerPrefs.GetFloat(BgmKey, bgmVolume);
        sfxVolume = PlayerPrefs.GetFloat(SfxKey, sfxVolume);
    }

    void SaveVolumes()
    {
        if (!saveSettings) return;

        PlayerPrefs.SetFloat(MasterKey, masterVolume);
        PlayerPrefs.SetFloat(BgmKey, bgmVolume);
        PlayerPrefs.SetFloat(SfxKey, sfxVolume);
        PlayerPrefs.Save();
    }
}
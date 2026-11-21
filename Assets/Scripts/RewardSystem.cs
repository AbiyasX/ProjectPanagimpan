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

        float at = startDelay;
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

            at += delayBetweenItems;
        }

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

        foreach (var reward in rewards)
        {
            if (reward.rewardObject == null) continue;
            reward.rewardObject.SetActive(true);
            CacheBase(reward);
            ResetTransform(reward);
            SetColor(reward, reward.isCollected ? collectedColor : lockedColor);
        }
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
    }

    void PlaySound(AudioClip clip)
    {
        if (clip != null && AudioManager.Instance != null)
            AudioManager.Instance.PlaySFX(clip);
    }
}
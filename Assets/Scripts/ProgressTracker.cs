using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ProgressTracker : MonoBehaviour
{
    [Header("Overall Progress")]
    public Slider overallSlider;
    public TextMeshProUGUI overallText;
    public string overallTextFormat = "{0}%";
    [Tooltip("ON = the overall bar only counts finished AREAS, so it fills in one big chunk while the traveler moves on the map.\nOFF = it also creeps up after every round.")]
    public bool overallCountsAreasOnly = true;
    [Tooltip("Other overall sliders that should show the same value (e.g. the one on the map).")]
    public Slider[] extraOverallSliders;
    [Tooltip("Other overall % texts (e.g. the one on the map).")]
    public TextMeshProUGUI[] extraOverallTexts;

    [Header("Area Progress")]
    public Slider areaSlider;
    public TextMeshProUGUI areaText;
    public string areaTextFormat = "Round {0}/{1}";

    [Header("Animation")]
    [Min(0)]
    public float fillDuration = 0.5f;

    float overallValue;

    /// <summary>What the overall bar is showing right now (0-1).</summary>
    public float OverallValue => overallSlider != null ? overallSlider.value : overallValue;

    private void Awake()
    {
        SetupSlider(overallSlider);
        SetupSlider(areaSlider);
        if (extraOverallSliders != null)
            foreach (Slider s in extraOverallSliders)
                SetupSlider(s);
    }

    /// <param name="updateOverall">false = leave the overall bar alone (e.g. the map travel will fill it).</param>
    public void SetProgress(int areaIndex, int roundsDone, int areaCount, int roundsPerArea, bool instant = false, bool updateOverall = true)
    {
        if (updateOverall)
            SetOverall(GetOverall(areaIndex, roundsDone, areaCount, roundsPerArea), instant);

        bool finished = areaIndex >= areaCount;
        float area = finished ? 1f : (float)roundsDone / Mathf.Max(1, roundsPerArea);

        SetSlider(areaSlider, area, instant);
        if (areaText != null)
        {
            int round = finished ? roundsPerArea : Mathf.Min(roundsDone + 1, roundsPerArea);
            areaText.text = string.Format(areaTextFormat, round, roundsPerArea);
        }
    }

    /// <summary>Overall progress (0-1), following the Overall Counts Areas Only setting.</summary>
    public float GetOverall(int areaIndex, int roundsDone, int areaCount, int roundsPerArea)
    {
        if (overallCountsAreasOnly)
            return Mathf.Clamp01((float)areaIndex / Mathf.Max(1, areaCount));

        return CalculateOverall(areaIndex, roundsDone, areaCount, roundsPerArea);
    }

    /// <summary>Overall progress (0-1) counting every round.</summary>
    public static float CalculateOverall(int areaIndex, int roundsDone, int areaCount, int roundsPerArea)
    {
        int totalRounds = Mathf.Max(1, areaCount * roundsPerArea);
        int doneRounds = Mathf.Clamp(areaIndex * roundsPerArea + roundsDone, 0, totalRounds);
        return (float)doneRounds / totalRounds;
    }

    /// <summary>
    /// Set the overall bar + % text. Use instant = true when driving it every frame
    /// (e.g. from the map traveler).
    /// </summary>
    public void SetOverall(float value, bool instant)
    {
        value = Mathf.Clamp01(value);
        overallValue = value;

        string text = string.Format(overallTextFormat, Mathf.RoundToInt(value * 100f));

        if (overallText != null)
            overallText.text = text;
        SetSlider(overallSlider, value, instant);

        if (extraOverallTexts != null)
            foreach (TextMeshProUGUI t in extraOverallTexts)
                if (t != null) t.text = text;

        if (extraOverallSliders != null)
            foreach (Slider s in extraOverallSliders)
                SetSlider(s, value, instant);
    }

    void SetupSlider(Slider slider)
    {
        if (slider == null) return;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.interactable = false;
    }

    void SetSlider(Slider slider, float value, bool instant)
    {
        if (slider == null) return;

        slider.DOKill();

        if (instant || fillDuration <= 0f || !slider.gameObject.activeInHierarchy)
            slider.value = value;
        else
            slider.DOValue(value, fillDuration).SetTarget(slider);
    }
}
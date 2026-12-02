using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MapSystem : MonoBehaviour
{
    public MapNodes[] m_MapNodes;
    public GameObject Parent;

    [Header("Travel")]
    public GameObject TravelObject;
    public float moveDurationPerNode = 0.5f;
    public AnimationCurve ease = AnimationCurve.EaseInOut(0, 0, 1, 1);
    public Vector3 travelOffset = new Vector3(0, 0, -1);

    [ReadOnly] public GameObject travelerInstance;

    [Header("Landing Pop")]
    public bool popNode = true;
    public bool popTraveler = true;
    [Tooltip("Only pop at the destination, not every node passed on the way.")]
    public bool popOnlyOnFinalNode = false;
    [Tooltip("0.3 = grows 30% at the peak.")]
    public float popScale = 0.3f;
    public float popDuration = 0.35f;
    public int popVibrato = 6;
    [Range(0f, 1f)] public float popElasticity = 0.5f;
    [Tooltip("Extra pause on in-between nodes after landing.")]
    public float landPause = 0.1f;
    public AudioClip landSound;
    [Tooltip("Optional. Moved to the node and played on landing (turn off Play On Awake).")]
    public ParticleSystem landParticles;

    public float verticalSpacing = 150f;

    [Header("Progress Slider")]
    [Tooltip("Drag the map's progress bar here. It fills as the traveler moves: first node = empty, last node = full.")]
    public Slider progressSlider;

    [Header("Area Name")]
    [Tooltip("Drag your map TextMeshPro here. Shows the area the traveler is at.")]
    public TMP_Text areaNameText;
    [Tooltip("One name per node, same order as Map Nodes.")]
    public string[] areaNames;
    [Tooltip("{0} = area name. e.g. \"Next stop: {0}\"")]
    public string areaNameFormat = "{0}";
    [Tooltip("Pop the name when it fades back in. 0 = off.")]
    public float namePopScale = 0.25f;
    [Tooltip("Fade out when the traveler starts moving.")]
    public float nameFadeOutDuration = 0.3f;
    [Tooltip("Fade in when the traveler reaches the destination.")]
    public float nameFadeInDuration = 0.4f;

    [Header("Area Name Background")]
    [Tooltip("Optional. The Image behind the name (banner, label...). Fades and pops together with the name. Tip: make the text a child of it.")]
    public Image areaNameBackground;
    [Tooltip("Optional. A different background per node, same order as Map Nodes. Leave empty (or a slot empty) to keep the current background.")]
    public Sprite[] areaBackgrounds;

    [Header("Curve")]
    [Range(0f, 1f)] public float curveStrength = 0.5f;
    public int lineSegmentsPerNode = 20;

    [Header("Line")]
    public LineRenderer lineRenderer;
    public float lineWidth = 5f;
    public Color lineColor = Color.white;
    public Material lineMaterial;

    [Header("Camera")]
    public CameraFollow cameraFollow;
    public int currentNodeIndex = 0;

    [Header("Show Map")]
    public GameObject mapView;
    public float delayBeforeTravel = 0.5f;
    public float delayAfterTravel = 1f;

    [HideInInspector] public List<Transform> spawnedNodes = new List<Transform>();

    bool isMoving;
    Coroutine moveRoutine;
    System.Action<float> travelProgress;

    public bool IsMoving => isMoving;
    public int NodeCount => spawnedNodes.Count;

    /// <summary>Old all-in-one: show map, travel, hide map. Kept for compatibility.</summary>
    public void ShowTravel(int nodeIndex, System.Action onFinished)
    {
        PrepareTravel();
        PlayTravel(nodeIndex, () =>
        {
            HideMap();
            onFinished?.Invoke();
        });
    }

    /// <summary>
    /// Call while the screen is covered: turns the map on and snaps the traveler + camera
    /// to where the traveler currently is, so the map is fully ready when revealed.
    /// </summary>
    public void PrepareTravel()
    {
        if (mapView != null)
            mapView.SetActive(true);

        if (spawnedNodes.Count == 0) return;

        if (moveRoutine != null) StopCoroutine(moveRoutine);
        moveRoutine = null;
        isMoving = false;

        // Snap traveler + camera to the current node (no glide)
        FocusNode(currentNodeIndex, true);
        ShowAreaName(currentNodeIndex, false);
        SetProgressSlider(currentNodeIndex);
    }

    /// <summary>
    /// Call after the reveal: waits, travels to nodeIndex, waits, then onFinished. Map stays visible.
    /// onProgress gets 0 -> 1 following the traveler's position along the path (use it to fill a bar).
    /// </summary>
    public void PlayTravel(int nodeIndex, System.Action onFinished, System.Action<float> onProgress = null)
    {
        if (!isActiveAndEnabled)
        {
            Debug.LogWarning("MapSystem: this object is turned off, so the map can't animate. Put MapSystem on an object that stays on, or inside the Map View.", this);
            FocusNode(nodeIndex, true);
            onProgress?.Invoke(1f);
            onFinished?.Invoke();
            return;
        }

        StartCoroutine(TravelRoutine(nodeIndex, onFinished, onProgress));
    }

    /// <summary>Call while the screen is covered again.</summary>
    public void HideMap()
    {
        if (mapView != null)
            mapView.SetActive(false);
    }

    IEnumerator TravelRoutine(int nodeIndex, System.Action onFinished, System.Action<float> onProgress)
    {
        onProgress?.Invoke(0f);
        yield return new WaitForSeconds(delayBeforeTravel);

        travelProgress = onProgress;
        HideAreaName();                 // fade out as the traveler leaves
        FocusNode(nodeIndex, false);
        while (isMoving)
            yield return null;
        travelProgress = null;

        ShowAreaName(currentNodeIndex, true); // arrived: new name fades in + pops

        onProgress?.Invoke(1f); // make sure it ends exactly full

        yield return new WaitForSeconds(delayAfterTravel);

        onFinished?.Invoke();
    }

    [Button]
    public void GenerateAllNodes()
    {
        if (m_MapNodes == null || m_MapNodes.Length == 0) return;

        if (moveRoutine != null) StopCoroutine(moveRoutine);
        moveRoutine = null;
        isMoving = false;

        for (int c = Parent.transform.childCount - 1; c >= 0; c--)
            DestroyImmediate(Parent.transform.GetChild(c).gameObject);

        spawnedNodes.Clear();
        Vector3[] points = new Vector3[m_MapNodes.Length];

        for (int i = 0; i < m_MapNodes.Length; i++)
        {
            float x = 0f;
            float y = verticalSpacing * i;

            GameObject node = Instantiate(m_MapNodes[i].Model, Parent.transform);
            node.transform.localRotation = Quaternion.identity;

            if (node.transform is RectTransform rect)
                rect.anchoredPosition = new Vector2(x, y);
            else
                node.transform.localPosition = new Vector3(x, y, 0f);

            spawnedNodes.Add(node.transform);
            points[i] = node.transform.position;
        }

        DrawLine(points);
        SpawnTraveler();

        currentNodeIndex = 0;
        FocusNode(0, true);
        ShowAreaName(0, false);
        SetProgressSlider(0);
    }

    /// <summary>Set the map slider for a (possibly in-between) node position.</summary>
    void SetProgressSlider(float nodePosition)
    {
        if (progressSlider == null) return;

        int last = Mathf.Max(1, spawnedNodes.Count - 1);
        progressSlider.DOKill(); // nothing else may tween it at the same time
        progressSlider.minValue = 0f;
        progressSlider.maxValue = 1f;
        progressSlider.wholeNumbers = false;
        progressSlider.interactable = false;
        progressSlider.value = Mathf.Clamp01(nodePosition / last);
    }

    public string GetAreaName(int index)
    {
        return areaNames != null && index >= 0 && index < areaNames.Length ? areaNames[index] : "";
    }

    Sprite GetAreaBackground(int index)
    {
        return areaBackgrounds != null && index >= 0 && index < areaBackgrounds.Length ? areaBackgrounds[index] : null;
    }

    /// <summary>
    /// Show the name of a node in the Area Name text (with its background).
    /// animate = fade in + pop, otherwise it just appears.
    /// </summary>
    public void ShowAreaName(int index, bool animate)
    {
        if (areaNameText == null && areaNameBackground == null) return;

        if (areaNameText != null)
        {
            string name = GetAreaName(index);
            areaNameText.text = string.IsNullOrWhiteSpace(name) ? "" : string.Format(areaNameFormat, name);
        }

        // Optional per-node background picture
        Sprite bg = GetAreaBackground(index);
        if (areaNameBackground != null && bg != null)
            areaNameBackground.sprite = bg;

        if (!animate || !Application.isPlaying)
        {
            KillNameTweens();
            SetNameAlpha(1f);
            return;
        }

        FadeName(1f, nameFadeInDuration);

        if (namePopScale > 0f)
        {
            // Pop the background if there is one (the text pops with it if it's a child),
            // otherwise pop the text.
            Transform t = areaNameBackground != null ? areaNameBackground.transform : areaNameText.transform;
            Pop(t, namePopScale);

            if (areaNameBackground != null && areaNameText != null && !areaNameText.transform.IsChildOf(areaNameBackground.transform))
                Pop(areaNameText.transform, namePopScale);
        }
    }

    /// <summary>Fade the area name (and its background) out (used when the traveler leaves).</summary>
    public void HideAreaName()
    {
        FadeName(0f, nameFadeOutDuration);
    }

    void FadeName(float alpha, float duration)
    {
        if (areaNameText != null) DOTween.Kill(areaNameText);
        if (areaNameBackground != null) DOTween.Kill(areaNameBackground);

        if (duration <= 0f)
        {
            SetNameAlpha(alpha);
            return;
        }

        if (areaNameText != null)
            DOTween.To(() => areaNameText.alpha, a => areaNameText.alpha = a, alpha, duration)
                   .SetTarget(areaNameText)
                   .SetLink(areaNameText.gameObject);

        if (areaNameBackground != null)
            areaNameBackground.DOFade(alpha, duration)
                              .SetTarget(areaNameBackground)
                              .SetLink(areaNameBackground.gameObject);
    }

    void SetNameAlpha(float alpha)
    {
        if (areaNameText != null) areaNameText.alpha = alpha;

        if (areaNameBackground != null)
        {
            Color c = areaNameBackground.color;
            c.a = alpha;
            areaNameBackground.color = c;
        }
    }

    void KillNameTweens()
    {
        if (areaNameText != null)
        {
            DOTween.Kill(areaNameText);
            areaNameText.transform.DOKill(true);
        }
        if (areaNameBackground != null)
        {
            DOTween.Kill(areaNameBackground);
            areaNameBackground.transform.DOKill(true);
        }
    }

    static void Pop(Transform t, float amount)
    {
        t.DOKill(true);
        t.DOPunchScale(t.localScale * amount, 0.35f, 6, 0.5f).SetLink(t.gameObject);
    }

    void SpawnTraveler()
    {
        travelerInstance = null;
        if (TravelObject == null) return;

        travelerInstance = Instantiate(TravelObject, Parent.transform);
        travelerInstance.name = "Traveler";
        travelerInstance.transform.localRotation = Quaternion.identity;
        travelerInstance.transform.position = spawnedNodes[0].position + travelOffset;
    }

    [Button]
    public void NextNode() => FocusNode(currentNodeIndex + 1, false);

    [Button]
    public void PreviousNode() => FocusNode(currentNodeIndex - 1, false);

    public void FocusNode(int index, bool snap)
    {
        if (spawnedNodes.Count == 0) return;
        if (isMoving) return;

        int targetIndex = Mathf.Clamp(index, 0, spawnedNodes.Count - 1);

        if (!Application.isPlaying) snap = true;

        if (travelerInstance != null)
        {
            if (snap)
            {
                if (moveRoutine != null) StopCoroutine(moveRoutine);
                isMoving = false;
                travelerInstance.transform.position = spawnedNodes[targetIndex].position + travelOffset;
            }
            else if (targetIndex != currentNodeIndex)
            {
                List<int> path = new List<int>();
                int step = targetIndex > currentNodeIndex ? 1 : -1;
                for (int i = currentNodeIndex; i != targetIndex + step; i += step)
                    path.Add(i);

                moveRoutine = StartCoroutine(MoveAlong(path));
            }
        }

        currentNodeIndex = targetIndex;

        if (cameraFollow != null)
        {
            Transform camTarget = travelerInstance != null ? travelerInstance.transform : spawnedNodes[targetIndex];
            cameraFollow.SetTarget(camTarget, snap);
        }
    }

    IEnumerator MoveAlong(List<int> path)
    {
        isMoving = true;
        Transform t = travelerInstance.transform;

        for (int p = 0; p < path.Count - 1; p++)
        {
            int a = path[p];
            int b = path[p + 1];

            Vector3 from = spawnedNodes[a].position;
            Vector3 to = spawnedNodes[b].position;

            int low = Mathf.Min(a, b);
            int high = Mathf.Max(a, b);
            Vector3 control = GetControlPoint(spawnedNodes[low].position, spawnedNodes[high].position, low);

            float progress = 0f;
            int segments = Mathf.Max(1, path.Count - 1);

            while (progress < 1f)
            {
                progress += Time.deltaTime / moveDurationPerNode;
                float e = ease.Evaluate(Mathf.Clamp01(progress));
                t.position = QuadraticLerp(from, control, to, e) + travelOffset;

                // Whole-path progress, following the same ease as the traveler
                travelProgress?.Invoke((p + Mathf.Clamp01(e)) / segments);

                // Map slider follows the traveler's position between the two nodes
                SetProgressSlider(Mathf.Lerp(a, b, Mathf.Clamp01(e)));

                yield return null;
            }

            t.position = to + travelOffset;
            travelProgress?.Invoke((p + 1f) / segments);
            SetProgressSlider(b);

            bool isFinal = p == path.Count - 2;

            if (!popOnlyOnFinalNode || isFinal)
                PlayLandPop(b);

            if (!isFinal && landPause > 0f)
                yield return new WaitForSeconds(landPause);
        }

        isMoving = false;
        moveRoutine = null;
    }

    void PlayLandPop(int nodeIndex)
    {
        if (popNode && nodeIndex >= 0 && nodeIndex < spawnedNodes.Count)
            Pop(spawnedNodes[nodeIndex]);

        if (popTraveler && travelerInstance != null)
            Pop(travelerInstance.transform);

        if (landParticles != null && nodeIndex >= 0 && nodeIndex < spawnedNodes.Count)
        {
            landParticles.transform.position = spawnedNodes[nodeIndex].position + travelOffset;
            landParticles.gameObject.SetActive(true);
            landParticles.Clear(true);
            landParticles.Play(true);
        }

        if (landSound != null && AudioManager.Instance != null)
            AudioManager.Instance.PlaySFX(landSound);
    }

    void Pop(Transform target)
    {
        if (target == null || popScale <= 0f) return;

        // Finish any previous pop first so the scale snaps back and never drifts
        target.DOKill(true);
        target.DOPunchScale(target.localScale * popScale, popDuration, popVibrato, popElasticity)
              .SetLink(target.gameObject);
    }


    Vector3 QuadraticLerp(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        Vector3 ab = Vector3.Lerp(a, b, t);
        Vector3 bc = Vector3.Lerp(b, c, t);
        return Vector3.Lerp(ab, bc, t);
    }

    Vector3 GetControlPoint(Vector3 from, Vector3 to, int segmentIndex)
    {
        Vector3 mid = (from + to) * 0.5f;
        Vector3 dir = to - from;
        Vector3 side = new Vector3(-dir.y, dir.x, 0f).normalized;
        float sign = segmentIndex % 2 == 0 ? 1f : -1f;
        return mid + side * (dir.magnitude * curveStrength * sign);
    }


    void DrawLine(Vector3[] points)
    {
        if (lineRenderer == null)
        {
            lineRenderer = GetComponent<LineRenderer>();
            if (lineRenderer == null)
                lineRenderer = gameObject.AddComponent<LineRenderer>();
        }

        List<Vector3> curvePoints = new List<Vector3>();
        if (points.Length > 0) curvePoints.Add(points[0]);

        for (int i = 0; i < points.Length - 1; i++)
        {
            Vector3 control = GetControlPoint(points[i], points[i + 1], i);

            for (int s = 1; s <= lineSegmentsPerNode; s++)
            {
                float t = s / (float)lineSegmentsPerNode;
                curvePoints.Add(QuadraticLerp(points[i], control, points[i + 1], t));
            }
        }

        lineRenderer.useWorldSpace = true;
        lineRenderer.positionCount = curvePoints.Count;
        lineRenderer.SetPositions(curvePoints.ToArray());
        lineRenderer.startWidth = lineWidth;
        lineRenderer.endWidth = lineWidth;
        lineRenderer.startColor = lineColor;
        lineRenderer.endColor = lineColor;

        if (lineMaterial != null)
            lineRenderer.sharedMaterial = lineMaterial;
        else if (lineRenderer.sharedMaterial == null)
            lineRenderer.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
    }
}
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Put this on a character's Image. Every time its sprite changes (from any script),
/// the Image is resized to the new sprite's native size.
/// </summary>
[RequireComponent(typeof(Image))]
public class AutoNativeSize : MonoBehaviour
{
    [Tooltip("Multiplies the native size (e.g. 0.5 if your sprites are drawn at 2x).")]
    public float sizeMultiplier = 1f;

    [Tooltip("Also set native size once when the object turns on.")]
    public bool applyOnEnable = true;

    Image image;
    Sprite lastSprite;

    void Awake()
    {
        image = GetComponent<Image>();
    }

    void OnEnable()
    {
        if (applyOnEnable) Apply();
        else lastSprite = image.sprite;
    }

    void LateUpdate()
    {
        // Sprite switched since last frame -> resize
        if (image.sprite != lastSprite)
            Apply();
    }

    [ContextMenu("Apply Native Size")]
    public void Apply()
    {
        if (image == null) image = GetComponent<Image>();
        lastSprite = image.sprite;
        if (image.sprite == null) return;

        image.SetNativeSize();

        if (!Mathf.Approximately(sizeMultiplier, 1f))
            image.rectTransform.sizeDelta *= sizeMultiplier;
    }
}
using UnityEngine;

[RequireComponent(typeof(RectTransform))]
public class PopupUi : MonoBehaviour
{
    [SerializeField, Min(1f)] private float peakScale = 1.45f;
    [SerializeField, Min(0.01f)] private float growDuration = 0.12f;
    [SerializeField, Min(0.01f)] private float settleDuration = 0.3f;

    private RectTransform target;
    private Vector3 baseScale = Vector3.one;

    private void Awake()
    {
        target = GetComponent<RectTransform>();
        baseScale = target.localScale;
    }

    private void OnDisable()
    {
        LeanTween.cancel(gameObject);
        target.localScale = baseScale;
    }

    public void Play()
    {
        LeanTween.cancel(gameObject);
        target.localScale = baseScale;

        LeanTween.scale(gameObject, baseScale * peakScale, growDuration)
            .setEase(LeanTweenType.easeOutQuad)
            .setIgnoreTimeScale(true)
            .setOnComplete(() =>
                LeanTween.scale(gameObject, baseScale, settleDuration)
                    .setEase(LeanTweenType.easeOutBack)
                    .setIgnoreTimeScale(true));
    }
}

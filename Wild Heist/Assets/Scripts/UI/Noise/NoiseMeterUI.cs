using UnityEngine;
using UnityEngine.UI;

public class NoiseMeterUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private NoiseHearing hearing;
    [SerializeField] private Enemy enemy;
    [SerializeField] private Canvas meterCanvas;
    [Tooltip("Image com pivot/âncora à esquerda; a largura é controlada pelo anchorMax.x.")]
    [SerializeField] private Image fillImage;

    [Header("Colors")]
    [SerializeField] private Gradient fillGradient = CreateDefaultGradient();
    [SerializeField] private Color alertedColor = new Color(0.35f, 0f, 0f, 1f);

    [Header("Behavior")]
    [SerializeField, Min(0.1f)] private float fillLerpSpeed = 10f;
    [SerializeField] private bool hideWhenEmpty = true;
    [SerializeField] private bool billboard = true;

    private const float EmptyThreshold = 0.001f;

    private RectTransform fillRect;
    private float displayedFill;
    private bool isConfigured;

    private void Awake()
    {
        isConfigured = ValidateReferences();
        if (!isConfigured)
            return;

        fillRect = fillImage.rectTransform;
        ApplyFill(0f, false);
    }

    private void LateUpdate()
    {
        if (!isConfigured)
            return;

        if (enemy.IsDisabled || enemy.CurrentState == EnemyState.KnockedOut)
        {
            SetVisible(false);
            return;
        }

        bool alerted = hearing.IsAlerted;
        float target = alerted ? 1f : hearing.NormalizedLevel;
        displayedFill = Mathf.Lerp(displayedFill, target, 1f - Mathf.Exp(-fillLerpSpeed * Time.deltaTime));

        ApplyFill(displayedFill, alerted);
        SetVisible(!hideWhenEmpty || alerted || displayedFill > EmptyThreshold || target > EmptyThreshold);

        if (billboard)
        {
            Camera mainCamera = Camera.main;
            if (mainCamera != null)
                meterCanvas.transform.rotation = mainCamera.transform.rotation;
        }
    }

    private void ApplyFill(float fill, bool alerted)
    {
        Vector2 anchorMax = fillRect.anchorMax;
        anchorMax.x = Mathf.Clamp01(fill);
        fillRect.anchorMax = anchorMax;
        fillImage.color = alerted ? alertedColor : fillGradient.Evaluate(fill);
    }

    private void SetVisible(bool visible)
    {
        if (meterCanvas.enabled != visible)
            meterCanvas.enabled = visible;
    }

    private bool ValidateReferences()
    {
        if (hearing != null && enemy != null && meterCanvas != null && fillImage != null)
            return true;

        Debug.LogError($"[{nameof(NoiseMeterUI)}] '{name}' is missing references. Assign {nameof(NoiseHearing)}, {nameof(Enemy)}, Canvas and Fill Image in the Inspector.");
        if (meterCanvas != null)
            meterCanvas.enabled = false;

        return false;
    }

    private static Gradient CreateDefaultGradient()
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.2f, 0.85f, 0.25f), 0f),
                new GradientColorKey(new Color(1f, 0.85f, 0.1f), 0.5f),
                new GradientColorKey(new Color(0.95f, 0.15f, 0.1f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(1f, 1f)
            });
        return gradient;
    }
}

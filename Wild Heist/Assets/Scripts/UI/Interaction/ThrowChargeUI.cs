using UnityEngine;
using UnityEngine.UI;

public class ThrowChargeUI : MonoBehaviour
{
    #region Settings & References

    [Header("UI Elements")]
    [SerializeField] private Image backgroundTrack;
    [SerializeField] private Image progressFill;
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Colors & Styling")]
    [SerializeField] private Color trackColor = new Color(0f, 0f, 0f, 0.45f);
    [SerializeField] private Color startFillColor = new Color(1f, 1f, 1f, 0.95f);
    [SerializeField] private Color maxChargeColor = new Color(1f, 0.72f, 0.15f, 1f);
    [SerializeField] private float elementSize = 104f;

    private static Sprite cachedSemicircleSprite;
    private bool isInitialized;

    #endregion
    #region Lifecycle

    private void Awake()
    {
        InitializeIfNeeded();
        Hide();
    }

    #endregion
    #region Initialization

    public void InitializeIfNeeded()
    {
        if (isInitialized && progressFill != null && backgroundTrack != null && canvasGroup != null)
            return;

        RectTransform mainRect = GetComponent<RectTransform>();
        if (mainRect == null)
            mainRect = gameObject.AddComponent<RectTransform>();

        mainRect.anchorMin = new Vector2(0.5f, 0.5f);
        mainRect.anchorMax = new Vector2(0.5f, 0.5f);
        mainRect.pivot = new Vector2(0.5f, 0.5f);
        mainRect.sizeDelta = new Vector2(elementSize, elementSize);
        mainRect.anchoredPosition = Vector2.zero;

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;

        Sprite arcSprite = GetOrCreateSemicircleSprite();

        if (backgroundTrack == null)
        {
            Transform trackTransform = transform.Find("BackgroundTrack");
            GameObject trackObj = trackTransform != null ? trackTransform.gameObject : new GameObject("BackgroundTrack");
            if (trackTransform == null)
                trackObj.transform.SetParent(transform, false);

            backgroundTrack = trackObj.GetComponent<Image>();
            if (backgroundTrack == null)
                backgroundTrack = trackObj.AddComponent<Image>();
        }

        SetupFullRect(backgroundTrack.rectTransform);
        backgroundTrack.sprite = arcSprite;
        backgroundTrack.type = Image.Type.Simple;
        backgroundTrack.color = trackColor;
        backgroundTrack.raycastTarget = false;

        if (progressFill == null)
        {
            Transform fillTransform = transform.Find("ProgressFill");
            GameObject fillObj = fillTransform != null ? fillTransform.gameObject : new GameObject("ProgressFill");
            if (fillTransform == null)
                fillObj.transform.SetParent(transform, false);

            progressFill = fillObj.GetComponent<Image>();
            if (progressFill == null)
                progressFill = fillObj.AddComponent<Image>();
        }

        SetupFullRect(progressFill.rectTransform);
        progressFill.sprite = arcSprite;
        progressFill.type = Image.Type.Filled;
        progressFill.fillMethod = Image.FillMethod.Radial360;
        progressFill.fillOrigin = (int)Image.Origin360.Left;
        progressFill.fillClockwise = true;
        progressFill.fillAmount = 0f;
        progressFill.color = startFillColor;
        progressFill.raycastTarget = false;

        Graphic[] graphics = GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
            graphics[i].raycastTarget = false;

        isInitialized = true;
    }

    private static void SetupFullRect(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;
        rt.anchoredPosition = Vector2.zero;
        rt.localRotation = Quaternion.identity;
        rt.localScale = Vector3.one;
    }

    private static Sprite GetOrCreateSemicircleSprite()
    {
        if (cachedSemicircleSprite != null)
            return cachedSemicircleSprite;

        const int size = 256;
        const float center = (size - 1) * 0.5f;
        const float outerRadius = 118f;
        const float innerRadius = 94f;
        const float edgeSoftness = 1.5f;

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "ProceduralSemicircleArc",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float dy = y - center;
            for (int x = 0; x < size; x++)
            {
                if (dy < 0f)
                {
                    pixels[y * size + x] = new Color32(255, 255, 255, 0);
                    continue;
                }

                float dx = x - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                float innerAlpha = Mathf.Clamp01((dist - (innerRadius - edgeSoftness)) / edgeSoftness);
                float outerAlpha = Mathf.Clamp01(((outerRadius + edgeSoftness) - dist) / edgeSoftness);
                float verticalAlpha = Mathf.Clamp01(dy / edgeSoftness);
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(innerAlpha * outerAlpha * verticalAlpha) * 255f);

                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        cachedSemicircleSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        cachedSemicircleSprite.name = "ProceduralSemicircleArcSprite";

        return cachedSemicircleSprite;
    }

    #endregion
    #region Display & Progress

    public void SetProgress(float progress)
    {
        InitializeIfNeeded();

        float clamped = Mathf.Clamp01(progress);

        if (canvasGroup != null)
            canvasGroup.alpha = 1f;

        if (progressFill != null)
        {
            progressFill.fillAmount = clamped * 0.5f;
            progressFill.color = Color.Lerp(startFillColor, maxChargeColor, clamped);
        }
    }

    public void Hide()
    {
        InitializeIfNeeded();

        if (canvasGroup != null)
            canvasGroup.alpha = 0f;

        if (progressFill != null)
        {
            progressFill.fillAmount = 0f;
            progressFill.color = startFillColor;
        }
    }

    #endregion
}
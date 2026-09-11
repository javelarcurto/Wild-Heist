using UnityEngine;
using UnityEngine.UI;

public class HoldProgressUI : MonoBehaviour
{
    #region Settings & References

    [Header("UI Elements")]
    [SerializeField] private Image progressRing;
    [SerializeField] private Image backgroundRing;
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Colors & Styling")]
    [SerializeField] private Color ringColor = new Color(0.2f, 0.85f, 1f, 0.95f);
    [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.45f);
    [SerializeField] private float ringSize = 64f;
    [SerializeField] private float ringThickness = 6f;

    private bool isInitialized = false;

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
        if (isInitialized && progressRing != null && backgroundRing != null && canvasGroup != null)
            return;

        RectTransform mainRect = GetComponent<RectTransform>();
        if (mainRect == null)
            mainRect = gameObject.AddComponent<RectTransform>();

        mainRect.anchorMin = new Vector2(0.5f, 0.5f);
        mainRect.anchorMax = new Vector2(0.5f, 0.5f);
        mainRect.pivot = new Vector2(0.5f, 0.5f);
        mainRect.sizeDelta = new Vector2(ringSize, ringSize);
        mainRect.anchoredPosition = Vector2.zero;

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();

        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;

        Sprite ringSprite = CreateRingSprite((int)ringSize, ringThickness);

        if (backgroundRing == null)
        {
            Transform bgTransform = transform.Find("BackgroundRing");
            GameObject bgObj;
            if (bgTransform != null)
                bgObj = bgTransform.gameObject;
            
            else
            {
                bgObj = new GameObject("BackgroundRing");
                bgObj.transform.SetParent(transform, false);
            }

            backgroundRing = bgObj.GetComponent<Image>() ?? bgObj.AddComponent<Image>();
        }

        backgroundRing.sprite = ringSprite;
        backgroundRing.type = Image.Type.Simple;
        backgroundRing.color = backgroundColor;
        backgroundRing.raycastTarget = false;

        RectTransform bgRect = backgroundRing.rectTransform;
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.sizeDelta = Vector2.zero;
        bgRect.anchoredPosition = Vector2.zero;

        if (progressRing == null)
        {
            Transform fgTransform = transform.Find("ProgressRing");
            GameObject fgObj;
            if (fgTransform != null)
                fgObj = fgTransform.gameObject;
            
            else
            {
                fgObj = new GameObject("ProgressRing");
                fgObj.transform.SetParent(transform, false);
            }

            progressRing = fgObj.GetComponent<Image>() ?? fgObj.AddComponent<Image>();
        }

        progressRing.sprite = ringSprite;
        progressRing.type = Image.Type.Filled;
        progressRing.fillMethod = Image.FillMethod.Radial360;
        progressRing.fillOrigin = (int)Image.Origin360.Top;
        progressRing.fillClockwise = true;
        progressRing.fillAmount = 0f;
        progressRing.color = ringColor;
        progressRing.raycastTarget = false;

        RectTransform fgRect = progressRing.rectTransform;
        fgRect.anchorMin = Vector2.zero;
        fgRect.anchorMax = Vector2.one;
        fgRect.sizeDelta = Vector2.zero;
        fgRect.anchoredPosition = Vector2.zero;

        Graphic[] graphics = GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            graphics[i].raycastTarget = false;
        }

        isInitialized = true;
    }

    #endregion
    #region Display

    public void ShowIndication()
    {
        InitializeIfNeeded();

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        if (progressRing != null)
            progressRing.fillAmount = 0f;
    }

    public void SetProgress(float progress)
    {
        InitializeIfNeeded();

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        if (progressRing != null)
            progressRing.fillAmount = Mathf.Clamp01(progress);
    }

    public void ResetProgress()
    {
        if (progressRing != null)
            progressRing.fillAmount = 0f;
    }

    public void Hide()
    {
        InitializeIfNeeded();

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        if (progressRing != null)
            progressRing.fillAmount = 0f;
    }

    #endregion
    #region Sprite Generation

    private Sprite CreateRingSprite(int size, float thickness)
    {
        int texSize = Mathf.Max(size * 2, 64);
        Texture2D tex = new Texture2D(texSize, texSize, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;

        float center = (texSize - 1) / 2f;
        float outerRadius = texSize / 2f;
        float innerRadius = outerRadius - (thickness * 2f);

        for (int y = 0; y < texSize; y++)
        {
            for (int x = 0; x < texSize; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                if (dist <= outerRadius && dist >= innerRadius)
                {
                    float edgeOut = Mathf.Clamp01((outerRadius - dist) / 1.5f);
                    float edgeIn = Mathf.Clamp01((dist - innerRadius) / 1.5f);
                    float alpha = Mathf.Min(edgeOut, edgeIn);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
                else
                    tex.SetPixel(x, y, Color.clear);
            }
        }
        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, texSize, texSize), new Vector2(0.5f, 0.5f));
    }

    #endregion
}
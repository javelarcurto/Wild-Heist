using UnityEngine;
using UnityEngine.UI;

public class HoldProgressUI : MonoBehaviour
{
    #region Settings & References

    [Header("UI Elements")]
    [SerializeField] private Image progressFill;
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Colors & Styling")]
    [SerializeField] private Color fillColor = new Color(1f, 1f, 1f, 0.95f);
    [SerializeField] private float elementSize = 80f;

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
        if (isInitialized && progressFill != null && canvasGroup != null)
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
            canvasGroup = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();

        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;

        if (progressFill == null)
        {
            Transform fgTransform = transform.Find("ProgressFill") ?? transform.Find("ProgressRing");
            GameObject fgObj = (fgTransform != null) ? fgTransform.gameObject : gameObject;

            progressFill = fgObj.GetComponent<Image>() ?? fgObj.AddComponent<Image>();
        }

        if (progressFill.sprite == null)
        {
            Sprite loadedSprite = Resources.Load<Sprite>("UI/Cursor/COM_UI_CursorProgress_01");
            if (loadedSprite != null)
                progressFill.sprite = loadedSprite;
        }

        progressFill.type = Image.Type.Filled;
        progressFill.fillMethod = Image.FillMethod.Radial360;
        progressFill.fillOrigin = (int)Image.Origin360.Top;
        progressFill.fillClockwise = true;
        progressFill.fillAmount = 0f;
        progressFill.color = fillColor;
        progressFill.raycastTarget = false;

        Graphic[] graphics = GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            graphics[i].raycastTarget = false;
        }

        isInitialized = true;
    }

    #endregion
    #region Display & Progress

    public void ShowIndication()
    {
        InitializeIfNeeded();

        if (canvasGroup != null)
            canvasGroup.alpha = 1f;

        if (progressFill != null)
            progressFill.fillAmount = 0f;
    }

    public void SetProgress(float progress)
    {
        InitializeIfNeeded();

        if (canvasGroup != null)
            canvasGroup.alpha = 1f;

        if (progressFill != null)
            progressFill.fillAmount = Mathf.Clamp01(progress);
    }

    public void ResetProgress()
    {
        if (progressFill != null)
            progressFill.fillAmount = 0f;
    }

    public void Hide()
    {
        InitializeIfNeeded();

        if (canvasGroup != null)
            canvasGroup.alpha = 0f;

        if (progressFill != null)
            progressFill.fillAmount = 0f;
    }

    #endregion
}

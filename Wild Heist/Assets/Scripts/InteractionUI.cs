using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class InteractionUI : NetworkBehaviour
{
    #region Settings & References

    [Header("UI Canvas")]
    [SerializeField] private GameObject hudCanvasObject;
    [SerializeField] private Image crosshairDot;
    [SerializeField] private TextMeshProUGUI promptText;

    [Header("Crosshair Colors")]
    [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0.5f);
    [SerializeField] private Color interactableColor = new Color(0.2f, 1f, 0.4f, 0.95f);
    [SerializeField] private float normalSize = 6f;
    [SerializeField] private float interactableSize = 10f;

    private PlayerInteraction playerInteraction;
    private PlayerCarry playerCarry;

    #endregion
    #region Lifecycle

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsOwner)
        {
            if (hudCanvasObject != null)
                hudCanvasObject.SetActive(false);
            return;
        }

        playerInteraction = GetComponent<PlayerInteraction>();
        playerCarry = GetComponent<PlayerCarry>();

        SetupHUD();

        if (playerInteraction != null)
            playerInteraction.OnInteractionStateChanged += HandleInteractionStateChanged;
    }

    public override void OnNetworkDespawn()
    {
        if (playerInteraction != null)
            playerInteraction.OnInteractionStateChanged -= HandleInteractionStateChanged;

        if (hudCanvasObject != null)
            Destroy(hudCanvasObject);

        base.OnNetworkDespawn();
    }

    #endregion
    #region HUD Setup

    private void SetupHUD()
    {
        if (hudCanvasObject == null)
        {
            hudCanvasObject = new GameObject("InteractionHUD_Canvas");
            Canvas canvas = hudCanvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = hudCanvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            hudCanvasObject.AddComponent<GraphicRaycaster>();

            GameObject dotObj = new GameObject("CrosshairDot");
            dotObj.transform.SetParent(hudCanvasObject.transform, false);

            crosshairDot = dotObj.AddComponent<Image>();
            crosshairDot.color = normalColor;
            crosshairDot.sprite = CreateCircleSprite();

            RectTransform dotRect = dotObj.GetComponent<RectTransform>();
            dotRect.anchorMin = new Vector2(0.5f, 0.5f);
            dotRect.anchorMax = new Vector2(0.5f, 0.5f);
            dotRect.pivot = new Vector2(0.5f, 0.5f);
            dotRect.sizeDelta = new Vector2(normalSize, normalSize);
            dotRect.anchoredPosition = Vector2.zero;

            GameObject textObj = new GameObject("PromptText");
            textObj.transform.SetParent(hudCanvasObject.transform, false);

            promptText = textObj.AddComponent<TextMeshProUGUI>();
            promptText.alignment = TextAlignmentOptions.Center;
            promptText.fontSize = 24;
            promptText.fontStyle = FontStyles.Bold;
            promptText.color = Color.white;
            promptText.text = "";
            promptText.textWrappingMode = TextWrappingModes.NoWrap;

            RectTransform textRect = textObj.GetComponent<RectTransform>();
            textRect.anchorMin = new Vector2(0.5f, 0.5f);
            textRect.anchorMax = new Vector2(0.5f, 0.5f);
            textRect.pivot = new Vector2(0.5f, 1f);
            textRect.sizeDelta = new Vector2(500, 50);
            textRect.anchoredPosition = new Vector2(0, -25);
        }

        UpdateVisualState(null, false);
    }

    private Sprite CreateCircleSprite()
    {
        int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;

        float center = (size - 1) / 2f;
        float radius = size / 2f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                if (dist <= radius)
                {
                    float alpha = Mathf.Clamp01(1f - (dist - (radius - 1.5f)) / 1.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
                else
                    tex.SetPixel(x, y, Color.clear);
            }
        }
        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    #endregion
    #region State Updates

    private void Update()
    {
        if (!IsOwner)
            return;

        bool isCarrying = playerCarry != null && playerCarry.IsCarrying();
        IInteractable interactable = playerInteraction != null ? playerInteraction.CurrentInteractable : null;

        UpdateVisualState(interactable, isCarrying);
    }

    private void HandleInteractionStateChanged(IInteractable interactable, bool isCarrying)
    {
        UpdateVisualState(interactable, isCarrying);
    }

    private void UpdateVisualState(IInteractable interactable, bool isCarrying)
    {
        if (crosshairDot == null || promptText == null)
            return;

        if (isCarrying)
        {
            crosshairDot.color = interactableColor;
            crosshairDot.rectTransform.sizeDelta = new Vector2(interactableSize, interactableSize);
            promptText.text = "<color=#FFFF00>[E / X]</color> Drop";
            promptText.gameObject.SetActive(true);
        }
        else if (interactable != null)
        {
            string prompt = interactable.GetInteractionPrompt();
            if (!string.IsNullOrEmpty(prompt))
            {
                crosshairDot.color = interactableColor;
                crosshairDot.rectTransform.sizeDelta = new Vector2(interactableSize, interactableSize);
                promptText.text = $"<color=#FFFF00>[E / X]</color> {prompt}";
                promptText.gameObject.SetActive(true);
            }
            else
            {
                crosshairDot.color = normalColor;
                crosshairDot.rectTransform.sizeDelta = new Vector2(normalSize, normalSize);
                promptText.gameObject.SetActive(false);
            }
        }
        else
        {
            crosshairDot.color = normalColor;
            crosshairDot.rectTransform.sizeDelta = new Vector2(normalSize, normalSize);
            promptText.gameObject.SetActive(false);
        }
    }

    #endregion
}
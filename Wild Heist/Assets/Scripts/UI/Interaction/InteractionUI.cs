using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class InteractionUI : MonoBehaviour
{
    #region Singleton & References

    public static InteractionUI Instance { get; private set; }

    [Header("UI Elements")]
    [SerializeField] private Image crosshairDot;
    [SerializeField] private TextMeshProUGUI promptText;
    [SerializeField] private HoldProgressUI holdProgressUI;

    [Header("Crosshair Settings")]
    [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0.5f);
    [SerializeField] private Color interactableColor = new Color(0.2f, 1f, 0.4f, 0.95f);
    [SerializeField] private float normalSize = 6f;
    [SerializeField] private float interactableSize = 10f;

    private PlayerInteraction localPlayerInteraction;
    private PlayerCarry localPlayerCarry;
    private PlayerDisguise localPlayerDisguise;
    private bool isInitialized = false;

    private int keyLabelsVersion = -1;
    private string storeOrDropPrompt;
    private string dropPrompt;
    private string interactKeys;

    #endregion
    #region Lifecycle

    private void Awake()
    {
        if (GetComponent<RectTransform>() == null)
        {
            enabled = false;
            return;
        }

        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        EnsureUIReferences();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Start()
    {
        EnsureUIReferences();
        UpdateVisualState(null, false, false, 0f);
    }

    #endregion
    #region Verification & Setup

    private void EnsureUIReferences()
    {
        if (isInitialized && crosshairDot != null && holdProgressUI != null && promptText != null)
            return;

        if (crosshairDot == null)
        {
            Transform dotObj = transform.Find("CrosshairDot");
            if (dotObj != null)
                crosshairDot = dotObj.GetComponent<Image>();
            else
            {
                GameObject newDot = new GameObject("CrosshairDot");
                newDot.transform.SetParent(transform, false);
                crosshairDot = newDot.AddComponent<Image>();
                crosshairDot.sprite = CreateCircleSprite();

                RectTransform dotRect = newDot.GetComponent<RectTransform>();
                dotRect.anchorMin = new Vector2(0.5f, 0.5f);
                dotRect.anchorMax = new Vector2(0.5f, 0.5f);
                dotRect.pivot = new Vector2(0.5f, 0.5f);
                dotRect.sizeDelta = new Vector2(normalSize, normalSize);
                dotRect.anchoredPosition = Vector2.zero;
            }
        }

        if (crosshairDot != null)
        {
            crosshairDot.raycastTarget = false;
            crosshairDot.color = normalColor;
            crosshairDot.gameObject.SetActive(true);
        }

        if (holdProgressUI == null)
        {
            holdProgressUI = GetComponentInChildren<HoldProgressUI>(true);
            if (holdProgressUI == null)
                holdProgressUI = FindFirstObjectByType<HoldProgressUI>(FindObjectsInactive.Include);

            if (holdProgressUI == null)
            {
                Transform holdObj = transform.Find("HoldProgressUI");
                if (holdObj != null)
                    holdProgressUI = holdObj.GetComponent<HoldProgressUI>() ?? holdObj.gameObject.AddComponent<HoldProgressUI>();
                else
                {
                    GameObject newHoldObj = new GameObject("HoldProgressUI");
                    newHoldObj.transform.SetParent(transform, false);
                    holdProgressUI = newHoldObj.AddComponent<HoldProgressUI>();
                }
            }
        }

        if (holdProgressUI != null)
        {
            holdProgressUI.InitializeIfNeeded();
            holdProgressUI.Hide();
        }

        if (promptText == null)
        {
            Transform textObj = transform.Find("PromptText");
            if (textObj != null)
                promptText = textObj.GetComponent<TextMeshProUGUI>();
            else
            {
                GameObject newTextObj = new GameObject("PromptText");
                newTextObj.transform.SetParent(transform, false);
                promptText = newTextObj.AddComponent<TextMeshProUGUI>();
                promptText.alignment = TextAlignmentOptions.Center;
                promptText.fontSize = 24;
                promptText.fontStyle = FontStyles.Bold;
                promptText.color = Color.white;
                promptText.text = "";
                promptText.textWrappingMode = TextWrappingModes.NoWrap;

                RectTransform textRect = newTextObj.GetComponent<RectTransform>();
                textRect.anchorMin = new Vector2(0.5f, 0.5f);
                textRect.anchorMax = new Vector2(0.5f, 0.5f);
                textRect.pivot = new Vector2(0.5f, 1f);
                textRect.sizeDelta = new Vector2(500, 50);
                textRect.anchoredPosition = new Vector2(0, -35);
            }
        }

        if (promptText != null)
            promptText.raycastTarget = false;

        Graphic[] allGraphics = GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < allGraphics.Length; i++)
        {
            allGraphics[i].raycastTarget = false;
        }

        CanvasGroup cg = GetComponent<CanvasGroup>();
        if (cg != null)
        {
            cg.blocksRaycasts = false;
            cg.interactable = false;
        }

        isInitialized = true;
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
    #region Local Binding & Update Loop

    private void Update()
    {
        if ((SessionSetupController.Instance != null && SessionSetupController.Instance.IsSetupActive) ||
            (CharacterSelectionUI.Instance != null && CharacterSelectionUI.Instance.IsOpen))
        {
            if (crosshairDot != null)
                crosshairDot.gameObject.SetActive(false);

            if (promptText != null)
                promptText.gameObject.SetActive(false);

            if (holdProgressUI != null)
                holdProgressUI.Hide();

            return;
        }

        FindLocalPlayerIfNeeded();

        if (localPlayerInteraction == null)
        {
            UpdateVisualState(null, false, false, 0f);
            return;
        }

        bool isCarrying = localPlayerCarry != null && localPlayerCarry.IsCarrying();
        IInteractable interactable = localPlayerInteraction.CurrentInteractable;
        bool isHolding = localPlayerInteraction.IsHoldingInteract;
        float holdProgress = localPlayerInteraction.HoldProgress;

        UpdateVisualState(interactable, isCarrying, isHolding, holdProgress);
    }

    private void FindLocalPlayerIfNeeded()
    {
        if (localPlayerInteraction != null && localPlayerInteraction.gameObject != null &&
            PlayerController.LocalInstance != null && localPlayerInteraction.gameObject == PlayerController.LocalInstance.gameObject)
        {
            if (localPlayerDisguise == null)
                localPlayerDisguise = PlayerController.LocalInstance.GetComponent<PlayerDisguise>();
            return;
        }

        if (PlayerController.LocalInstance != null)
        {
            localPlayerInteraction = PlayerController.LocalInstance.GetComponent<PlayerInteraction>();
            localPlayerCarry = PlayerController.LocalInstance.GetComponent<PlayerCarry>();
            localPlayerDisguise = PlayerController.LocalInstance.GetComponent<PlayerDisguise>();
            return;
        }

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.SpawnManager != null)
        {
            NetworkObject localNetObj = NetworkManager.Singleton.SpawnManager.GetLocalPlayerObject();
            if (localNetObj != null)
            {
                localPlayerInteraction = localNetObj.GetComponent<PlayerInteraction>();
                localPlayerCarry = localNetObj.GetComponent<PlayerCarry>();
                localPlayerDisguise = localNetObj.GetComponent<PlayerDisguise>();
            }
        }
    }

    #endregion
    #region Visual State Updates

    // Monta os textos com os atalhos atuais (podem ter sido trocados na tela de controles)
    private void RefreshKeyLabels()
    {
        if (keyLabelsVersion == PlayerInputBindings.Version && interactKeys != null)
            return;

        keyLabelsVersion = PlayerInputBindings.Version;
        PlayerInputActions.PlayerActions actions = PlayerInputBindings.Editable.Player;

        string dropKey = PlayerInputBindings.GetDisplayString(actions.Drop, PlayerInputBindings.KeyboardGroup);
        string dropButton = PlayerInputBindings.GetDisplayString(actions.Drop, PlayerInputBindings.GamepadGroup);
        string slotKeys = string.Join(", ",
            PlayerInputBindings.GetDisplayString(actions.InventorySlot1, PlayerInputBindings.KeyboardGroup),
            PlayerInputBindings.GetDisplayString(actions.InventorySlot2, PlayerInputBindings.KeyboardGroup),
            PlayerInputBindings.GetDisplayString(actions.InventorySlot3, PlayerInputBindings.KeyboardGroup));

        interactKeys = $"{PlayerInputBindings.GetDisplayString(actions.Interact, PlayerInputBindings.KeyboardGroup)} / {PlayerInputBindings.GetDisplayString(actions.Interact, PlayerInputBindings.GamepadGroup)}";
        storeOrDropPrompt = $"<color=#FFFF00>[{dropKey}]</color> Drop  |  <color=#FFFF00>[{slotKeys}]</color> Store in Slot";
        dropPrompt = $"<color=#FFFF00>[{dropKey} / {dropButton}]</color> Drop";
    }

    private void UpdateVisualState(IInteractable interactable, bool isCarrying, bool isHolding, float holdProgress)
    {
        if (crosshairDot != null)
        {
            crosshairDot.gameObject.SetActive(true);
            bool hasInteractable = (interactable != null) || isCarrying;
            crosshairDot.color = hasInteractable ? interactableColor : normalColor;
            crosshairDot.rectTransform.sizeDelta = hasInteractable ? new Vector2(interactableSize, interactableSize) : new Vector2(normalSize, normalSize);
        }

        if (promptText != null)
        {
            RefreshKeyLabels();

            if (isCarrying)
            {
                Carryable carried = (localPlayerCarry != null) ? localPlayerCarry.GetCarriedObject() : null;

                if (carried != null && carried.TryGetComponent<StorableItem>(out var storable) && storable.CanStoreInInventory && storable.HasValidDefinition())
                    promptText.text = storeOrDropPrompt;
                else
                    promptText.text = dropPrompt;

                promptText.gameObject.SetActive(true);
            }
            else if (interactable != null)
            {
                string prompt = interactable.GetInteractionPrompt();
                if (!string.IsNullOrEmpty(prompt))
                {
                    if (interactable is IHoldInteractable)
                        promptText.text = $"<color=#FFFF00>[Hold {interactKeys}]</color> {prompt}";
                    else
                        promptText.text = $"<color=#FFFF00>[{interactKeys}]</color> {prompt}";

                    promptText.gameObject.SetActive(true);
                }
                else
                    promptText.gameObject.SetActive(false);
            }
            else if (localPlayerDisguise != null)
            {
                string disguisePrompt = localPlayerDisguise.GetHoldPrompt();
                if (!string.IsNullOrEmpty(disguisePrompt))
                {
                    promptText.text = $"<color=#FFFF00>[Hold {interactKeys}]</color> {disguisePrompt}";
                    promptText.gameObject.SetActive(true);
                }
                else
                    promptText.gameObject.SetActive(false);
            }
            else
                promptText.gameObject.SetActive(false);
        }

        if (holdProgressUI != null)
        {
            bool disguiseHoldAvailable = !isCarrying
                && interactable == null
                && localPlayerDisguise != null
                && localPlayerDisguise.GetAvailableAction() != PlayerDisguise.HoldAction.None;

            if (!isCarrying && interactable is IHoldInteractable)
            {
                if (isHolding)
                    holdProgressUI.SetProgress(holdProgress);
                else
                    holdProgressUI.ShowIndication();
            }
            else if (disguiseHoldAvailable || (localPlayerInteraction != null && localPlayerInteraction.IsHoldingDisguise))
            {
                if (isHolding)
                    holdProgressUI.SetProgress(holdProgress);
                else
                    holdProgressUI.ShowIndication();
            }
            else
                holdProgressUI.Hide();
        }
    }

    #endregion
}
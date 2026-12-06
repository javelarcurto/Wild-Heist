using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class InteractionUI : MonoBehaviour
{
    #region Singleton & References

    public static InteractionUI Instance { get; private set; }

    [Header("UI Elements")]
    [SerializeField] private RectTransform cursorContainer;
    [SerializeField] private Image reticleRing;
    [SerializeField] private Image reticleDot;
    [SerializeField] private Image pawClaws;
    [SerializeField] private HoldProgressUI holdProgressUI;
    [SerializeField] private ThrowChargeUI throwChargeUI;
    [SerializeField] private TextMeshProUGUI promptText;

    [Header("Cursor Settings")]
    [SerializeField] private float cursorBaseSize = 80f;
    [SerializeField] private float throwAimSizeMultiplier = 1.35f;
    [SerializeField] private Color cursorColor = Color.white;

    [Header("Animation (LeanTween)")]
    [SerializeField] private float pawPopDuration = 0.18f;
    [SerializeField] private float pawRetractDuration = 0.12f;

    private PlayerInteraction localPlayerInteraction;
    private PlayerCarry localPlayerCarry;
    private PlayerDisguise localPlayerDisguise;
    private PlayerInputHandler localPlayerInputHandler;
    private bool isInitialized = false;

    private bool isHoveringInteractable = false;
    private bool isThrowAiming = false;
    private bool wasHolding = false;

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

        if (pawClaws != null)
            LeanTween.cancel(pawClaws.gameObject);

        if (cursorContainer != null)
            LeanTween.cancel(cursorContainer.gameObject);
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
        if (isInitialized && cursorContainer != null && reticleRing != null && pawClaws != null && holdProgressUI != null && throwChargeUI != null && promptText != null)
            return;

        // Container
        if (cursorContainer == null)
        {
            Transform containerObj = transform.Find("CursorContainer");
            if (containerObj != null)
                cursorContainer = containerObj.GetComponent<RectTransform>();
            else
            {
                GameObject newContainer = new GameObject("CursorContainer");
                newContainer.transform.SetParent(transform, false);
                cursorContainer = newContainer.AddComponent<RectTransform>();
            }
        }

        cursorContainer.anchorMin = new Vector2(0.5f, 0.5f);
        cursorContainer.anchorMax = new Vector2(0.5f, 0.5f);
        cursorContainer.pivot = new Vector2(0.5f, 0.5f);
        cursorContainer.sizeDelta = new Vector2(cursorBaseSize, cursorBaseSize);
        cursorContainer.anchoredPosition = Vector2.zero;

        // Reticle Ring
        if (reticleRing == null)
        {
            Transform ringObj = cursorContainer.Find("ReticleRing");
            if (ringObj != null)
                reticleRing = ringObj.GetComponent<Image>();
            else
            {
                GameObject newRing = new GameObject("ReticleRing");
                newRing.transform.SetParent(cursorContainer, false);
                reticleRing = newRing.AddComponent<Image>();
            }
        }

        if (reticleRing.sprite == null)
            reticleRing.sprite = Resources.Load<Sprite>("UI/Cursor/COM_UI_CursorReticle_01");

        SetupImageRect(reticleRing, cursorColor);

        // Paw Claws (dedos e garras da pata)
        if (pawClaws == null)
        {
            Transform pawObj = cursorContainer.Find("PawClaws");
            if (pawObj != null)
                pawClaws = pawObj.GetComponent<Image>();
            else
            {
                GameObject newPaw = new GameObject("PawClaws");
                newPaw.transform.SetParent(cursorContainer, false);
                pawClaws = newPaw.AddComponent<Image>();
            }
        }

        if (pawClaws.sprite == null)
            pawClaws.sprite = Resources.Load<Sprite>("UI/Cursor/COM_UI_CursorPaw_01");

        SetupImageRect(pawClaws, cursorColor);
        pawClaws.rectTransform.localScale = Vector3.zero;
        pawClaws.gameObject.SetActive(false);

        // Hold Progress UI (Radial Fill)
        if (holdProgressUI == null)
        {
            holdProgressUI = GetComponentInChildren<HoldProgressUI>(true);
            if (holdProgressUI == null)
            {
                Transform holdObj = cursorContainer.Find("HoldProgressUI") ?? transform.Find("HoldProgressUI");
                if (holdObj != null)
                    holdProgressUI = holdObj.GetComponent<HoldProgressUI>() ?? holdObj.gameObject.AddComponent<HoldProgressUI>();
                else
                {
                    GameObject newHoldObj = new GameObject("HoldProgressUI");
                    newHoldObj.transform.SetParent(cursorContainer, false);
                    holdProgressUI = newHoldObj.AddComponent<HoldProgressUI>();
                }
            }
        }

        if (holdProgressUI != null)
        {
            holdProgressUI.transform.SetParent(cursorContainer, false);
            holdProgressUI.InitializeIfNeeded();
            holdProgressUI.Hide();
        }

        if (throwChargeUI == null)
        {
            throwChargeUI = GetComponentInChildren<ThrowChargeUI>(true);
            if (throwChargeUI == null)
            {
                Transform throwObj = cursorContainer.Find("ThrowChargeUI") ?? transform.Find("ThrowChargeUI");
                if (throwObj != null)
                {
                    throwChargeUI = throwObj.GetComponent<ThrowChargeUI>();
                    if (throwChargeUI == null)
                        throwChargeUI = throwObj.gameObject.AddComponent<ThrowChargeUI>();
                }
                else
                {
                    GameObject newThrowObj = new GameObject("ThrowChargeUI");
                    newThrowObj.transform.SetParent(cursorContainer, false);
                    throwChargeUI = newThrowObj.AddComponent<ThrowChargeUI>();
                }
            }
        }

        if (throwChargeUI != null)
        {
            throwChargeUI.transform.SetParent(cursorContainer, false);
            throwChargeUI.InitializeIfNeeded();
            throwChargeUI.Hide();
        }

        if (reticleRing != null)
            reticleRing.transform.SetAsLastSibling();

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
                textRect.anchoredPosition = new Vector2(0, -45);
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

    private void SetupImageRect(Image img, Color color)
    {
        if (img == null) return;
        img.raycastTarget = false;
        img.color = color;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;
        rt.anchoredPosition = Vector2.zero;
    }

    #endregion
    #region Local Binding & Update Loop

    private void Update()
    {
        if (PauseMenuController.IsPaused ||
            (SessionSetupController.Instance != null && SessionSetupController.Instance.IsSetupActive) ||
            (CharacterSelectionUI.Instance != null && CharacterSelectionUI.Instance.IsOpen))
        {
            if (cursorContainer != null)
                cursorContainer.gameObject.SetActive(false);

            if (promptText != null)
                promptText.gameObject.SetActive(false);

            if (holdProgressUI != null)
                holdProgressUI.Hide();

            if (throwChargeUI != null)
                throwChargeUI.Hide();

            SetThrowAimMode(false);
            return;
        }

        FindLocalPlayerIfNeeded();

        if (cursorContainer != null && !cursorContainer.gameObject.activeSelf)
            cursorContainer.gameObject.SetActive(true);

        if (localPlayerInteraction == null)
        {
            if (throwChargeUI != null)
                throwChargeUI.Hide();

            SetThrowAimMode(false);
            UpdateVisualState(null, false, false, 0f);
            return;
        }

        bool isCarrying = localPlayerCarry != null && localPlayerCarry.IsCarrying();
        IInteractable interactable = localPlayerInteraction.CurrentInteractable;
        bool isHolding = localPlayerInteraction.IsHoldingInteract;
        float holdProgress = localPlayerInteraction.HoldProgress;

        bool isChargingThrow = localPlayerInputHandler != null && localPlayerInputHandler.IsChargingThrow;
        float throwChargeProgress = localPlayerInputHandler != null ? localPlayerInputHandler.ThrowChargeProgress : 0f;

        if (throwChargeUI != null)
        {
            if (isChargingThrow)
                throwChargeUI.SetProgress(throwChargeProgress);
            else
                throwChargeUI.Hide();
        }

        SetThrowAimMode(isChargingThrow);

        UpdateVisualState(interactable, isCarrying, isHolding, holdProgress);
    }

    private void FindLocalPlayerIfNeeded()
    {
        if (localPlayerInteraction != null && localPlayerInteraction.gameObject != null &&
            PlayerController.LocalInstance != null && localPlayerInteraction.gameObject == PlayerController.LocalInstance.gameObject)
            return;

        if (PlayerController.LocalInstance != null)
        {
            localPlayerInteraction = PlayerController.LocalInstance.GetComponent<PlayerInteraction>();
            localPlayerCarry = PlayerController.LocalInstance.GetComponent<PlayerCarry>();
            localPlayerDisguise = PlayerController.LocalInstance.GetComponent<PlayerDisguise>();
            localPlayerInputHandler = PlayerController.LocalInstance.GetComponent<PlayerInputHandler>();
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
                localPlayerInputHandler = localNetObj.GetComponent<PlayerInputHandler>();
            }
        }
    }

    #endregion
    #region Public Controls & States

    public void SetThrowAimMode(bool isAiming)
    {
        if (isThrowAiming == isAiming) return;
        isThrowAiming = isAiming;

        if (cursorContainer != null)
        {
            LeanTween.cancel(cursorContainer.gameObject);
            Vector3 targetScale = isThrowAiming ? Vector3.one * throwAimSizeMultiplier : Vector3.one;
            LeanTween.scale(cursorContainer.gameObject, targetScale, 0.2f).setEase(LeanTweenType.easeOutQuad);
        }
    }

    #endregion
    #region Visual State Updates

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
        IHoldInteractable carriedHold = isCarrying && localPlayerInteraction != null ? localPlayerInteraction.GetCarriedHoldInteractable() : null;
        bool hasInteractable = (interactable != null) || isCarrying;

        if (hasInteractable != isHoveringInteractable)
        {
            isHoveringInteractable = hasInteractable;
            if (isHoveringInteractable)
                AnimatePawEnter();
            else
                AnimatePawExit();
        }

        UpdatePromptText(interactable, isCarrying, carriedHold);

        if (holdProgressUI != null)
        {
            bool disguiseHoldAvailable = !isCarrying
                && interactable == null
                && localPlayerDisguise != null
                && localPlayerDisguise.GetAvailableAction() != PlayerDisguise.HoldAction.None;

            bool hasHoldInteractable = carriedHold != null || (!isCarrying && interactable is IHoldInteractable);

            if (hasHoldInteractable)
            {
                if (isHolding)
                {
                    holdProgressUI.SetProgress(holdProgress);

                    if (!wasHolding)
                        wasHolding = true;

                    if (holdProgress >= 1f)
                        AnimateHoldComplete();
                }
                else
                {
                    holdProgressUI.ShowIndication();
                    wasHolding = false;
                }
            }
            else if (disguiseHoldAvailable || (localPlayerInteraction != null && localPlayerInteraction.IsHoldingDisguise))
            {
                if (isHolding)
                    holdProgressUI.SetProgress(holdProgress);
                else
                    holdProgressUI.ShowIndication();

                wasHolding = false;
            }
            else
            {
                holdProgressUI.Hide();
                wasHolding = false;
            }
        }
    }

    private void AnimatePawEnter()
    {
        if (pawClaws == null) return;

        LeanTween.cancel(pawClaws.gameObject);
        pawClaws.gameObject.SetActive(true);
        pawClaws.rectTransform.localScale = Vector3.zero;

        LeanTween.scale(pawClaws.gameObject, Vector3.one, pawPopDuration)
            .setEase(LeanTweenType.easeOutBack);

        if (cursorContainer != null && !isThrowAiming)
        {
            LeanTween.cancel(cursorContainer.gameObject);
            cursorContainer.localScale = Vector3.one;
            LeanTween.scale(cursorContainer.gameObject, Vector3.one * 1.08f, pawPopDuration * 0.7f).setEase(LeanTweenType.punch);
        }
    }

    private void AnimatePawExit()
    {
        if (pawClaws == null) return;

        LeanTween.cancel(pawClaws.gameObject);
        LeanTween.scale(pawClaws.gameObject, Vector3.zero, pawRetractDuration).setEase(LeanTweenType.easeInQuad)
            .setOnComplete(() =>
            {
                if (!isHoveringInteractable && pawClaws != null)
                    pawClaws.gameObject.SetActive(false);
            });
    }

    private void AnimateHoldComplete()
    {
        if (cursorContainer == null) return;

        LeanTween.cancel(cursorContainer.gameObject);
        LeanTween.scale(cursorContainer.gameObject, Vector3.one * 1.25f, 0.18f).setEase(LeanTweenType.punch);
    }

    private void UpdatePromptText(IInteractable interactable, bool isCarrying, IHoldInteractable carriedHold)
    {
        if (promptText == null) return;

        RefreshKeyLabels();

        if (isCarrying)
        {
            Carryable carried = (localPlayerCarry != null) ? localPlayerCarry.GetCarriedObject() : null;

            if (carriedHold != null)
            {
                string holdPrompt = carriedHold.GetInteractionPrompt();
                promptText.text = $"<color=#FFFF00>[Hold {interactKeys}]</color> {holdPrompt}  |  {dropPrompt}";
            }
            else if (carried != null && carried.TryGetComponent<Explosive>(out var carriedExplosive) && carriedExplosive.IsArmed)
                promptText.text = $"<color=#FF4444>ARMED!</color>  |  {dropPrompt}";
            else if (carried != null && carried.TryGetComponent<StorableItem>(out var storable) && storable.CanStoreInInventory && storable.HasValidDefinition())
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
        else
        {
            string disguisePrompt = localPlayerDisguise != null ? localPlayerDisguise.GetHoldPrompt() : string.Empty;
            if (!string.IsNullOrEmpty(disguisePrompt))
            {
                promptText.text = $"<color=#FFFF00>[Hold {interactKeys}]</color> {disguisePrompt}";
                promptText.gameObject.SetActive(true);
            }
            else
                promptText.gameObject.SetActive(false);
        }
    }

    #endregion
}
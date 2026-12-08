using System;
using System.Collections;
using TMPro;
using Unity.Netcode;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using WildHeist.Localization;

public class CharacterSelectionUI : MonoBehaviour
{
    #region Data Structures

    [Serializable]
    public class CharacterSlotUI
    {
        public int characterId;
        public string characterName;
        public RectTransform slotTransform;
        public Image sliceBackground;
        public Image sliceHighlight;
        public Image portraitIcon;
        public Image portraitBorder;
        public GameObject occupiedBadge;
        public Button slotButton;
        public TextMeshProUGUI statusText;
        public Color themeColor = Color.white;
    }

    #endregion
    #region Singleton & Settings

    public static CharacterSelectionUI Instance { get; private set; }

    [Header("UI Panels & Canvas")]
    [SerializeField] private GameObject selectionPanel;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform wheelContainer;
    [SerializeField] private TextMeshProUGUI feedbackText;

    [Header("Center Display")]
    [SerializeField] private RectTransform centerPanel;
    [SerializeField] private TextMeshProUGUI centerCharacterName;
    [SerializeField] private TextMeshProUGUI centerStatusText;
    [SerializeField] private TextMeshProUGUI centerInstructionText;
    [SerializeField] private Image centerIcon;

    [Header("Radial Wheel Settings")]
    [SerializeField] private float deadZoneRadius = 45f;
    [SerializeField] private Color unselectedSliceColor = new Color(0.10f, 0.14f, 0.22f, 0.78f);
    [SerializeField] private Color selectedSliceColor = new Color(1f, 1f, 1f, 0.95f);
    [SerializeField] private Color disabledSliceColor = new Color(0.18f, 0.18f, 0.20f, 0.65f);
    [SerializeField] private float minHoldDuration = 0.18f;

    [Header("Legacy Selection Outline (Optional)")]
    [SerializeField] private RectTransform selectionOutline;
    [SerializeField] private float outlineMoveSpeed = 20f;

    [Header("Character Slots")]
    [SerializeField] private CharacterSlotUI[] characterSlots;

    [Header("Visual Colors")]
    [SerializeField] private Color availableColor = Color.white;
    [SerializeField] private Color currentControlledColor = new Color(0.2f, 0.9f, 0.3f, 1f);
    [SerializeField] private Color occupiedByOtherColor = new Color(0.5f, 0.5f, 0.5f, 0.7f);

    [Header("Audio SFX")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip openSound;
    [SerializeField] private AudioClip hoverSound;
    [SerializeField] private AudioClip selectSound;
    [SerializeField] private AudioClip cancelSound;

    private int selectedIndex = 0;
    private int hoveredIndex = -1;
    private bool isOpen = false;
    private bool isHoldingTab = false;
    private float tabPressTime = 0f;
    private const float StickNavThreshold = 0.45f;
    private Coroutine feedbackCoroutine;
    private CinemachineInputAxisController cameraLookInput;
    private bool cameraLookWasEnabled;
    private bool cameraLookIsLocked;
    private Vector3 wheelBaseScale = Vector3.one;
    private Coroutine lobbyBindCoroutine;
    private bool isBoundToLobby;

    public bool IsOpen => isOpen;

    #endregion
    #region Lifecycle

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (wheelContainer != null)
            wheelBaseScale = wheelContainer.localScale;

        InitializeDefaultThemeColors();
    }

    private void Start()
    {
        CloseUI(instant: true);

        if (AvailableCharacterManager.Instance != null)
            AvailableCharacterManager.Instance.OnCharacterSwitched += HandleCharacterSwitched;

        LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
        lobbyBindCoroutine = StartCoroutine(BindLobbyEventsWhenReady());
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;

        if (lobbyBindCoroutine != null)
            StopCoroutine(lobbyBindCoroutine);

        if (isBoundToLobby && LobbyNetworkController.Instance != null)
            LobbyNetworkController.Instance.OnPlayerDataListChanged -= HandlePlayerDataListChanged;

        if (AvailableCharacterManager.Instance != null)
            AvailableCharacterManager.Instance.OnCharacterSwitched -= HandleCharacterSwitched;

        SetCameraLookLocked(false);

        if (Instance == this)
            Instance = null;
    }

    private IEnumerator BindLobbyEventsWhenReady()
    {
        while (LobbyNetworkController.Instance == null)
            yield return null;

        LobbyNetworkController.Instance.OnPlayerDataListChanged -= HandlePlayerDataListChanged;
        LobbyNetworkController.Instance.OnPlayerDataListChanged += HandlePlayerDataListChanged;
        isBoundToLobby = true;

        if (isOpen)
            RefreshSlotsVisualState();
    }

    private void HandlePlayerDataListChanged()
    {
        if (isOpen)
            RefreshSlotsVisualState();
    }

    private void HandleCharacterSwitched(ulong clientId, int oldCharId, int newCharId)
    {
        if (isOpen)
            RefreshSlotsVisualState();
    }

    private void HandleLocaleChanged(Locale _)
    {
        if (isOpen)
            RefreshSlotsVisualState();
    }

    #endregion
    #region Initialization

    private void InitializeDefaultThemeColors()
    {
        if (characterSlots == null) return;

        for (int i = 0; i < characterSlots.Length; i++)
        {
            var slot = characterSlots[i];
            if (slot.themeColor == Color.white || slot.themeColor == Color.clear)
            {
                slot.themeColor = slot.characterId switch
                {
                    0 => new Color(0.992f, 0.776f, 0.251f, 1f), // Anteater (Yellow)
                    1 => new Color(0.992f, 0.220f, 0.427f, 1f), // Jaguar (Pink)
                    2 => new Color(0.600f, 0.392f, 0.984f, 1f), // Opossum (Purple)
                    3 => new Color(0.188f, 0.784f, 0.949f, 1f), // Parrot (Cyan)
                    _ => Color.white
                };
            }
        }
    }

    #endregion
    #region Update & Input Handling

    private void Update()
    {
        HandleTabHoldAndToggle();

        if (isOpen)
        {
            HandleRadialPointerSelection();
            HandleGamepadAndKeyNav();
            HandleConfirmationAndCancelKeys();
            UpdateOutlinePosition();
        }
    }

    private void HandleTabHoldAndToggle()
    {
        if (PauseMenuController.IsPaused)
            return;

        if (!isOpen && !CanOpenSelectionWheel())
            return;

        bool tabDown = Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame;
        bool tabUp = Keyboard.current != null && Keyboard.current.tabKey.wasReleasedThisFrame;
        bool ltDown = Gamepad.current != null && Gamepad.current.leftTrigger.wasPressedThisFrame;
        bool ltUp = Gamepad.current != null && Gamepad.current.leftTrigger.wasReleasedThisFrame;

        if (tabDown || ltDown)
        {
            if (!isOpen)
            {
                tabPressTime = Time.unscaledTime;
                isHoldingTab = true;
                OpenUI();
            }
            else
            {
                CloseUI();
                return;
            }
        }

        if (isOpen && isHoldingTab && (tabUp || ltUp))
        {
            isHoldingTab = false;
            float heldDuration = Time.unscaledTime - tabPressTime;

            if (heldDuration >= minHoldDuration)
            {
                if (IsCharacterSelectable(hoveredIndex))
                {
                    selectedIndex = hoveredIndex;
                    ConfirmSelection();
                }
                else
                    CloseUI();
            }
        }
    }

    private void HandleRadialPointerSelection()
    {
        if (characterSlots == null || characterSlots.Length == 0) return;

        Vector2 pointerPos = Vector2.zero;
        bool hasPointer = false;

        if (Mouse.current != null)
        {
            pointerPos = Mouse.current.position.ReadValue();
            hasPointer = true;
        }

        Vector2 wheelCenterScreen = GetWheelCenterScreenPosition();
        Vector2 delta = pointerPos - wheelCenterScreen;

        if (hasPointer && delta.magnitude >= deadZoneRadius)
        {
            int sector = GetSectorFromAngle(delta);
            if (sector >= 0 && sector < characterSlots.Length)
            {
                SetHoveredIndex(sector);
            }
        }
        else if (Gamepad.current != null)
        {
            Vector2 stick = Gamepad.current.leftStick.ReadValue();
            if (stick.magnitude >= StickNavThreshold)
            {
                int sector = GetSectorFromAngle(stick);
                if (sector >= 0 && sector < characterSlots.Length)
                {
                    SetHoveredIndex(sector);
                }
            }
        }
    }

    private Vector2 GetWheelCenterScreenPosition()
    {
        if (wheelContainer != null)
        {
            Canvas rootCanvas = GetComponentInParent<Canvas>();
            Camera cam = (rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay) ? rootCanvas.worldCamera : null;
            return RectTransformUtility.WorldToScreenPoint(cam, wheelContainer.position);
        }

        return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
    }

    private int GetSectorFromAngle(Vector2 dir)
    {
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        if (angle < 0f) angle += 360f;

        // 4 quadrants:
        // Top (Anteater / slot 0): 45 to 135 deg
        // Left (Parrot / slot 3): 135 to 225 deg
        // Bottom (Opossum / slot 2): 225 to 315 deg
        // Right (Jaguar / slot 1): 315 to 360 or 0 to 45 deg
        if (angle >= 45f && angle < 135f)
            return 0; // Anteater (Top)
        if (angle >= 135f && angle < 225f)
            return 3; // Parrot (Left)
        if (angle >= 225f && angle < 315f)
            return 2; // Opossum (Bottom)
        
        return 1; // Jaguar (Right)
    }

    private void HandleGamepadAndKeyNav()
    {
        if (Keyboard.current != null)
        {
            if (Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame)
                SetHoveredIndex(0);
            else if (Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.numpad2Key.wasPressedThisFrame)
                SetHoveredIndex(1);
            else if (Keyboard.current.digit3Key.wasPressedThisFrame || Keyboard.current.numpad3Key.wasPressedThisFrame)
                SetHoveredIndex(2);
            else if (Keyboard.current.digit4Key.wasPressedThisFrame || Keyboard.current.numpad4Key.wasPressedThisFrame)
                SetHoveredIndex(3);
        }

        if (Gamepad.current != null)
        {
            if (Gamepad.current.dpad.up.wasPressedThisFrame)
                SetHoveredIndex(0);
            else if (Gamepad.current.dpad.right.wasPressedThisFrame)
                SetHoveredIndex(1);
            else if (Gamepad.current.dpad.down.wasPressedThisFrame)
                SetHoveredIndex(2);
            else if (Gamepad.current.dpad.left.wasPressedThisFrame)
                SetHoveredIndex(3);
        }
    }

    private void SetHoveredIndex(int index)
    {
        if (characterSlots == null || index < 0 || index >= characterSlots.Length)
            return;

        if (index == hoveredIndex) return;

        if (!IsCharacterSelectable(index))
        {
            hoveredIndex = index;
            selectedIndex = -1;
            PlaySound(cancelSound);
            ShowFeedback(LocalizationHelper.GetUI("LOBBY_ERR_CHAR_IMPRISONED", "Character is trapped in the cage!"));
            RefreshSlotsVisualState();
            AnimateSlotSelection(-1);
            return;
        }

        hoveredIndex = index;
        selectedIndex = index;

        PlaySound(hoverSound);
        RefreshSlotsVisualState();
        AnimateSlotSelection(index);
    }

    private bool CanOpenSelectionWheel()
    {
        if (SessionSetupController.Instance != null && SessionSetupController.Instance.IsSetupActive)
            return false;

        if (PlayerController.LocalInstance == null)
            return false;

        if (PlayerSpawnManager.Instance != null && PlayerSpawnManager.Instance.IsLobbyScene && LobbyNetworkController.Instance != null && NetworkManager.Singleton != null &&
            LobbyNetworkController.Instance.GetPlayerData(NetworkManager.Singleton.LocalClientId, out var myData) && !myData.HasEnteredHideout)
        {
            return false;
        }

        return true;
    }

    private bool IsCharacterSelectable(int index)
    {
        if (characterSlots == null || index < 0 || index >= characterSlots.Length)
            return false;

        return AvailableCharacterManager.Instance == null ||
               !AvailableCharacterManager.Instance.IsCharacterImprisoned(characterSlots[index].characterId);
    }

    private void HandleConfirmationAndCancelKeys()
    {
        bool enterPressed = Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame);
        bool aPressed = Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame;

        if (enterPressed || aPressed)
        {
            ConfirmSelection();
            return;
        }

        bool escPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        bool bPressed = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;

        if (escPressed || bPressed)
        {
            PlaySound(cancelSound);
            CloseUI();
        }
    }

    private void UpdateOutlinePosition()
    {
        if (selectionOutline == null || characterSlots == null || selectedIndex < 0 || selectedIndex >= characterSlots.Length)
            return;

        RectTransform targetTransform = characterSlots[selectedIndex].slotTransform;
        if (targetTransform == null)
            return;

        if (outlineMoveSpeed > 0f)
            selectionOutline.position = Vector3.Lerp(selectionOutline.position, targetTransform.position, Time.unscaledDeltaTime * outlineMoveSpeed);
        else
            selectionOutline.position = targetTransform.position;
    }

    #endregion
    #region Public Slot Callbacks (For Inspector Button Events)

    public void OnSlotClicked(int index)
    {
        if (!isOpen) return;

        SetHoveredIndex(index);
        if (selectedIndex != index)
            return;

        ConfirmSelection();
    }

    public void OnSlotHoverEnter(int index)
    {
        if (!isOpen) return;

        SetHoveredIndex(index);
    }

    public void OnSlotHoverExit(int index)
    {
        // Keep current selection intact while in radial menu
    }

    #endregion
    #region Open & Close UI

    public void OpenUI()
    {
        isOpen = true;

        if (selectionPanel != null)
            selectionPanel.SetActive(true);

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
            LeanTween.cancel(canvasGroup.gameObject);
            LeanTween.alphaCanvas(canvasGroup, 1f, 0.15f).setEaseOutQuad().setIgnoreTimeScale(true);
        }

        if (wheelContainer != null)
        {
            LeanTween.cancel(wheelContainer.gameObject);
            wheelContainer.localScale = wheelBaseScale * 0.78f;
            LeanTween.scale(wheelContainer.gameObject, wheelBaseScale, 0.22f).setEaseOutBack().setIgnoreTimeScale(true);
        }

        if (PlayerController.LocalInstance != null)
            PlayerController.LocalInstance.SetInputBlocked(true);

        SetCameraLookLocked(true);

        ulong localClientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;
        if (LobbyNetworkController.Instance != null && LobbyNetworkController.Instance.GetPlayerData(localClientId, out var myData))
        {
            for (int i = 0; i < characterSlots.Length; i++)
            {
                if (characterSlots[i].characterId == myData.CharacterId)
                {
                    selectedIndex = i;
                    hoveredIndex = i;
                    break;
                }
            }
        }

        if (AvailableCharacterManager.Instance != null && characterSlots != null && selectedIndex >= 0 && selectedIndex < characterSlots.Length)
        {
            int currentCharacterId = characterSlots[selectedIndex].characterId;
            if (AvailableCharacterManager.Instance.IsCharacterImprisoned(currentCharacterId))
            {
                int freeCharacterId = AvailableCharacterManager.Instance.GetFirstFreeCharacterId(localClientId, currentCharacterId);
                for (int i = 0; freeCharacterId >= 0 && i < characterSlots.Length; i++)
                {
                    if (characterSlots[i].characterId != freeCharacterId)
                        continue;

                    selectedIndex = i;
                    hoveredIndex = i;
                    break;
                }

                if (freeCharacterId < 0)
                {
                    selectedIndex = -1;
                    hoveredIndex = -1;
                }
            }
        }

        PlaySound(openSound);
        RefreshSlotsVisualState();
        AnimateSlotSelection(selectedIndex);
    }

    public void CloseUI(bool instant = false, bool keepInputBlocked = false)
    {
        bool wasOpen = isOpen;
        isOpen = false;
        isHoldingTab = false;
        hoveredIndex = -1;

        if (instant)
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }

            if (selectionPanel != null)
                selectionPanel.SetActive(false);
        }
        else
        {
            if (wheelContainer != null)
            {
                LeanTween.cancel(wheelContainer.gameObject);
                LeanTween.scale(wheelContainer.gameObject, wheelBaseScale * 0.82f, 0.12f).setEaseInQuad().setIgnoreTimeScale(true);
            }

            if (canvasGroup != null)
            {
                LeanTween.cancel(canvasGroup.gameObject);
                LeanTween.alphaCanvas(canvasGroup, 0f, 0.12f).setEaseInQuad().setIgnoreTimeScale(true)
                    .setOnComplete(() =>
                    {
                        if (canvasGroup != null)
                        {
                            canvasGroup.interactable = false;
                            canvasGroup.blocksRaycasts = false;
                        }

                        if (selectionPanel != null)
                            selectionPanel.SetActive(false);
                    });
            }
            else if (selectionPanel != null)
                selectionPanel.SetActive(false);
        }

        if (wasOpen && !keepInputBlocked && PlayerController.LocalInstance != null)
            PlayerController.LocalInstance.SetInputBlocked(false);

        SetCameraLookLocked(false);
    }

    #endregion

    private void SetCameraLookLocked(bool locked)
    {
        if (locked)
        {
            if (cameraLookIsLocked)
                return;

            if (cameraLookInput == null)
                cameraLookInput = FindFirstObjectByType<CinemachineInputAxisController>();

            if (cameraLookInput == null)
                return;

            cameraLookWasEnabled = cameraLookInput.enabled;
            cameraLookInput.enabled = false;
            cameraLookIsLocked = true;
            return;
        }

        if (!cameraLookIsLocked)
            return;

        if (cameraLookInput != null)
            cameraLookInput.enabled = cameraLookWasEnabled;

        cameraLookIsLocked = false;
    }

    #region Confirmation & Validation

    public void ConfirmSelection()
    {
        if (characterSlots == null || selectedIndex < 0 || selectedIndex >= characterSlots.Length)
            return;

        int targetCharacterId = characterSlots[selectedIndex].characterId;
        ulong localClientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;

        if (AvailableCharacterManager.Instance != null &&
            AvailableCharacterManager.Instance.IsCharacterImprisoned(targetCharacterId))
        {
            ShowFeedback(LocalizationHelper.GetUI("LOBBY_ERR_CHAR_IMPRISONED", "Character is trapped in the cage!"));
            PlaySound(cancelSound);
            ShakeWheel();
            return;
        }

        if (LobbyNetworkController.Instance != null && LobbyNetworkController.Instance.GetPlayerData(localClientId, out var myData))
        {
            if (myData.CharacterId == targetCharacterId)
            {
                CloseUI();
                return;
            }

            if (LobbyNetworkController.Instance.IsCharacterOccupiedByOther(targetCharacterId, localClientId))
            {
                if (LobbyNetworkController.Instance.TryGetOccupantName(targetCharacterId, out string occupant, localClientId))
                    ShowFeedback(LocalizationHelper.FormatUI("LOBBY_ERR_CHAR_OCCUPIED_BY", "Character already occupied by {0}!", occupant));
                PlaySound(cancelSound);
                ShakeWheel();
                return;
            }
        }

        PlaySound(selectSound);

        if (characterSlots[selectedIndex].slotTransform != null)
        {
            LeanTween.cancel(characterSlots[selectedIndex].slotTransform.gameObject);
            LeanTween.scale(characterSlots[selectedIndex].slotTransform.gameObject, Vector3.one * 1.25f, 0.18f).setEase(LeanTweenType.punch).setIgnoreTimeScale(true);
        }

        Vector3 currentLinearVel = Vector3.zero;
        Vector3 currentAngularVel = Vector3.zero;
        Vector3 currentPosition = Vector3.zero;
        Quaternion currentRotation = Quaternion.identity;
        bool hasTransform = false;

        if (PlayerController.LocalInstance != null)
        {
            currentPosition = PlayerController.LocalInstance.transform.position;
            currentRotation = PlayerController.LocalInstance.transform.rotation;
            hasTransform = true;

            if (PlayerController.LocalInstance.TryGetComponent<Rigidbody>(out var rb))
            {
                currentLinearVel = rb.linearVelocity;
                currentAngularVel = rb.angularVelocity;
            }
        }

        bool switchRequested = false;
        if (AvailableCharacterManager.Instance != null)
        {
            if (PlayerController.LocalInstance != null)
                PlayerController.LocalInstance.PrepareForCharacterSwitch();

            AvailableCharacterManager.Instance.RequestSwitchCharacterRpc(targetCharacterId, currentLinearVel, currentAngularVel, currentPosition, currentRotation, hasTransform);
            switchRequested = true;
        }
        else if (LobbyNetworkController.Instance != null && PlayerSpawnManager.Instance != null && PlayerSpawnManager.Instance.IsLobbyScene)
        {
            if (PlayerController.LocalInstance != null)
                PlayerController.LocalInstance.PrepareForCharacterSwitch();

            LobbyNetworkController.Instance.RequestSwitchCharacterInLobbyRpc(targetCharacterId, currentPosition, currentRotation, hasTransform);
            switchRequested = true;
        }

        CloseUI(keepInputBlocked: switchRequested);
    }

    private void ShakeWheel()
    {
        if (wheelContainer != null)
        {
            LeanTween.cancel(wheelContainer.gameObject);
            Vector3 originalPos = wheelContainer.localPosition;
            LeanTween.moveLocalX(wheelContainer.gameObject, originalPos.x + 16f, 0.25f).setEase(LeanTweenType.punch).setIgnoreTimeScale(true);
        }
    }

    #endregion
    #region Visual Feedback & LeanTween Juice

    private void AnimateSlotSelection(int selectedIdx)
    {
        if (characterSlots == null) return;

        for (int i = 0; i < characterSlots.Length; i++)
        {
            var slot = characterSlots[i];
            if (slot.slotTransform == null) continue;

            LeanTween.cancel(slot.slotTransform.gameObject);

            if (i == selectedIdx)
                LeanTween.scale(slot.slotTransform.gameObject, Vector3.one * 1.12f, 0.15f).setEaseOutBack().setIgnoreTimeScale(true);
            else
                LeanTween.scale(slot.slotTransform.gameObject, Vector3.one, 0.12f).setEaseOutQuad().setIgnoreTimeScale(true);
        }
    }

    public void RefreshSlotsVisualState()
    {
        if (characterSlots == null) return;

        ulong localClientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;
        int myCurrentCharacterId = -1;

        if (LobbyNetworkController.Instance != null && LobbyNetworkController.Instance.GetPlayerData(localClientId, out var myData))
            myCurrentCharacterId = myData.CharacterId;

        if (selectedIndex >= 0 && selectedIndex < characterSlots.Length && AvailableCharacterManager.Instance != null && AvailableCharacterManager.Instance.IsCharacterImprisoned(characterSlots[selectedIndex].characterId))
        {
            selectedIndex = -1;
            AnimateSlotSelection(-1);
        }

        for (int i = 0; i < characterSlots.Length; i++)
        {
            var slot = characterSlots[i];
            bool isControlledByMe = (slot.characterId == myCurrentCharacterId);
            bool isOccupiedByOther = LobbyNetworkController.Instance != null && LobbyNetworkController.Instance.IsCharacterOccupiedByOther(slot.characterId, localClientId);
            bool isImprisoned = AvailableCharacterManager.Instance != null && AvailableCharacterManager.Instance.IsCharacterImprisoned(slot.characterId);
            bool isSelected = (i == selectedIndex);

            if (slot.sliceBackground != null)
            {
                if (isImprisoned || isOccupiedByOther)
                    slot.sliceBackground.color = disabledSliceColor;
                
                else if (isSelected)
                {
                    Color highlightCol = slot.themeColor;
                    highlightCol.a = 0.90f;
                    slot.sliceBackground.color = highlightCol;
                }
                else
                    slot.sliceBackground.color = unselectedSliceColor;
            }

            if (slot.sliceHighlight != null)
            {
                bool showHighlight = isSelected && !isImprisoned && !isOccupiedByOther;
                slot.sliceHighlight.gameObject.SetActive(showHighlight);
                if (showHighlight)
                    slot.sliceHighlight.color = slot.themeColor;
            }

            if (slot.portraitIcon != null)
            {
                if (isImprisoned || isOccupiedByOther)
                    slot.portraitIcon.color = new Color(0.6f, 0.6f, 0.6f, 0.75f);
                else if (isControlledByMe)
                    slot.portraitIcon.color = Color.white;
                else
                    slot.portraitIcon.color = Color.white;
            }

            if (slot.portraitBorder != null)
            {
                if (isControlledByMe)
                    slot.portraitBorder.color = currentControlledColor;
                else if (isSelected)
                    slot.portraitBorder.color = slot.themeColor;
                else
                    slot.portraitBorder.color = new Color(1f, 1f, 1f, 0.35f);
            }

            if (slot.statusText != null)
            {
                if (isImprisoned)
                {
                    slot.statusText.text = LocalizationHelper.GetUI("LOBBY_IMPRISONED", "CAPTURED");
                    slot.statusText.color = new Color(1f, 0.3f, 0.3f, 1f);
                }
                else if (isControlledByMe)
                {
                    slot.statusText.text = string.Empty;
                }
                else if (isOccupiedByOther)
                {
                    if (LobbyNetworkController.Instance.TryGetOccupantName(slot.characterId, out string occupant, localClientId))
                        slot.statusText.text = occupant.ToUpperInvariant();
                    else
                        slot.statusText.text = LocalizationHelper.GetUI("LOBBY_TAKEN", "TAKEN");
                    slot.statusText.color = occupiedByOtherColor;
                }
                else
                {
                    slot.statusText.text = LocalizationHelper.GetUI("LOBBY_FREE", "FREE");
                    slot.statusText.color = availableColor;
                }
            }

            if (slot.occupiedBadge != null)
                slot.occupiedBadge.SetActive(isOccupiedByOther || isImprisoned);
        }

        UpdateCenterDisplay(myCurrentCharacterId, localClientId);
    }

    private void UpdateCenterDisplay(int myCurrentCharacterId, ulong localClientId)
    {
        if (selectedIndex < 0 || selectedIndex >= characterSlots.Length)
        {
            if (centerCharacterName != null)
                centerCharacterName.text = string.Empty;
            if (centerStatusText != null)
                centerStatusText.text = string.Empty;
            if (centerIcon != null)
                centerIcon.gameObject.SetActive(false);
            return;
        }

        var currentSlot = characterSlots[selectedIndex];
        bool isControlledByMe = (currentSlot.characterId == myCurrentCharacterId);
        bool isOccupiedByOther = LobbyNetworkController.Instance != null && LobbyNetworkController.Instance.IsCharacterOccupiedByOther(currentSlot.characterId, localClientId);
        bool isImprisoned = AvailableCharacterManager.Instance != null && AvailableCharacterManager.Instance.IsCharacterImprisoned(currentSlot.characterId);

        if (centerCharacterName != null)
        {
            centerCharacterName.text = LocalizationHelper.GetCharacterName(currentSlot.characterName);
            centerCharacterName.color = currentSlot.themeColor;
        }

        if (centerStatusText != null)
        {
            if (isControlledByMe)
            {
                centerStatusText.text = string.Empty;
            }
            else if (isImprisoned)
            {
                centerStatusText.text = LocalizationHelper.GetUI("LOBBY_IMPRISONED_CAGE", "TRAPPED IN CAGE");
                centerStatusText.color = new Color(1f, 0.3f, 0.3f, 1f);
            }
            else if (isOccupiedByOther)
            {
                if (LobbyNetworkController.Instance.TryGetOccupantName(currentSlot.characterId, out string occupant, localClientId))
                    centerStatusText.text = LocalizationHelper.FormatUI("LOBBY_WITH_PLAYER", "WITH {0}", occupant.ToUpperInvariant());
                else
                    centerStatusText.text = LocalizationHelper.GetUI("LOBBY_TAKEN", "TAKEN");
                centerStatusText.color = occupiedByOtherColor;
            }
            else
            {
                centerStatusText.text = LocalizationHelper.GetUI("LOBBY_AVAILABLE", "AVAILABLE");
                centerStatusText.color = availableColor;
            }
        }

        if (centerInstructionText != null)
            centerInstructionText.text = string.Empty;

        if (centerIcon != null && currentSlot.portraitIcon != null)
        {
            centerIcon.sprite = currentSlot.portraitIcon.sprite;
            centerIcon.color = Color.white;
            centerIcon.gameObject.SetActive(centerIcon.sprite != null);
        }
    }

    private void ShowFeedback(string message)
    {
        if (feedbackText == null) return;
        if (feedbackCoroutine != null) StopCoroutine(feedbackCoroutine);

        feedbackCoroutine = StartCoroutine(DisplayFeedbackCoroutine(message, 2.5f));
    }

    private IEnumerator DisplayFeedbackCoroutine(string message, float duration)
    {
        feedbackText.text = message;
        feedbackText.gameObject.SetActive(true);

        yield return new WaitForSecondsRealtime(duration);
        feedbackText.text = string.Empty;
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip == null) return;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayUISoundFromClip(clip, 1f, 1f);
            return;
        }

        if (audioSource != null)
            audioSource.PlayOneShot(clip);
        else
            AudioSource.PlayClipAtPoint(clip, Camera.main != null ? Camera.main.transform.position : Vector3.zero);
    }

    #endregion
}
using System;
using System.Collections;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class CharacterSelectionUI : MonoBehaviour
{
    #region Data Structures

    [Serializable]
    public class CharacterSlotUI
    {
        public int characterId;
        public string characterName;
        public RectTransform slotTransform;
        public Image portraitImage;
        public GameObject occupiedBadge;
        public Button slotButton;
        public TextMeshProUGUI statusText;
    }

    #endregion
    #region Singleton & Settings

    public static CharacterSelectionUI Instance { get; private set; }

    [Header("UI References")]
    [SerializeField] private GameObject selectionPanel;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private TextMeshProUGUI feedbackText;

    [Header("Selection Outline")]
    [SerializeField] private RectTransform selectionOutline;
    [SerializeField] private float outlineMoveSpeed = 20f;

    [Header("Character Slots")]
    [SerializeField] private CharacterSlotUI[] characterSlots;

    [Header("Visual Colors")]
    [SerializeField] private Color availableColor = Color.white;
    [SerializeField] private Color currentControlledColor = new Color(0.2f, 0.9f, 0.3f, 1f);
    [SerializeField] private Color occupiedByOtherColor = new Color(0.5f, 0.5f, 0.5f, 0.7f);
    [SerializeField] private Color imprisonedColor = new Color(0.9f, 0.2f, 0.2f, 1f);

    private Image outlineImage;
    private int selectedIndex = 0;
    private bool isOpen = false;
    private float openTime = 0f;
    private float stickNavCooldown = 0f;
    private const float StickNavInterval = 0.25f;
    private const float StickNavThreshold = 0.5f;
    private Coroutine feedbackCoroutine;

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

        if (selectionOutline != null)
            outlineImage = selectionOutline.GetComponent<Image>();

        InitializeSlots();
    }

    private void Start()
    {
        CloseUI(instant: true);

        if (AvailableCharacterManager.Instance != null)
            AvailableCharacterManager.Instance.OnCharacterSwitched += HandleCharacterSwitched;
    }

    private void OnDestroy()
    {
        if (AvailableCharacterManager.Instance != null)
            AvailableCharacterManager.Instance.OnCharacterSwitched -= HandleCharacterSwitched;

        if (Instance == this)
            Instance = null;
    }

    private void HandleCharacterSwitched(ulong clientId, int oldCharId, int newCharId)
    {
        if (isOpen)
            RefreshSlotsVisualState();
    }

    #endregion
    #region Initialization

    private void InitializeSlots()
    {
        if (characterSlots == null) return;

        for (int i = 0; i < characterSlots.Length; i++)
        {
            int index = i;
            var slot = characterSlots[i];

            if (slot.slotButton != null)
            {
                slot.slotButton.onClick.RemoveAllListeners();
                slot.slotButton.onClick.AddListener(() => OnSlotClicked(index));
            }
        }
    }

    private void OnSlotClicked(int index)
    {
        if (!isOpen) return;

        selectedIndex = index;
        RefreshSlotsVisualState();
        ConfirmSelection();
    }

    #endregion
    #region Update & Input Handling

    private void Update()
    {
        HandleToggleInput();

        if (isOpen)
        {
            HandleNavigationInput();
            HandleConfirmationAndCancelInput();
            UpdateOutlinePosition();
        }
    }

    private void HandleToggleInput()
    {
        bool tabPressed = Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame;
        bool ltPressed = Gamepad.current != null && Gamepad.current.leftTrigger.wasPressedThisFrame;

        if (tabPressed || ltPressed)
        {
            if (isOpen)
                CloseUI();
            else
                OpenUI();
        }
    }

    private void HandleNavigationInput()
    {
        if (Gamepad.current != null)
        {
            float stickX = Gamepad.current.leftStick.x.ReadValue();

            if (Time.unscaledTime >= stickNavCooldown)
            {
                if (stickX > StickNavThreshold)
                {
                    NavigateSlots(1);
                    stickNavCooldown = Time.unscaledTime + StickNavInterval;
                }
                else if (stickX < -StickNavThreshold)
                {
                    NavigateSlots(-1);
                    stickNavCooldown = Time.unscaledTime + StickNavInterval;
                }
            }
        }
    }

    private void NavigateSlots(int direction)
    {
        if (characterSlots == null || characterSlots.Length == 0) return;

        selectedIndex = (selectedIndex + direction + characterSlots.Length) % characterSlots.Length;
        RefreshSlotsVisualState();
    }

    private void HandleConfirmationAndCancelInput()
    {
        if (Time.unscaledTime < openTime + 0.2f)
            return;

        bool enterPressed = Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame);
        bool aPressed = Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame;

        if (enterPressed || aPressed)
        {
            ConfirmSelection();
            return;
        }

        bool escPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        bool bPressed = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;

        if (escPressed || bPressed)
            CloseUI();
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
    #region Open & Close UI

    public void OpenUI()
    {
        isOpen = true;
        openTime = Time.unscaledTime;

        if (selectionPanel != null)
            selectionPanel.SetActive(true);

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }

        if (PlayerController.LocalInstance != null)
            PlayerController.LocalInstance.SetInputBlocked(true);

        ulong localClientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;
        int myCharId = -1;
        if (LobbyNetworkController.Instance != null && LobbyNetworkController.Instance.GetPlayerData(localClientId, out var myData))
        {
            myCharId = myData.CharacterId;
            for (int i = 0; i < characterSlots.Length; i++)
            {
                if (characterSlots[i].characterId == myCharId)
                {
                    selectedIndex = i;
                    break;
                }
            }
        }

        if (AvailableCharacterManager.Instance != null && characterSlots != null && selectedIndex >= 0 && selectedIndex < characterSlots.Length)
        {
            int currentSelectedCharId = characterSlots[selectedIndex].characterId;
            if (AvailableCharacterManager.Instance.IsCharacterImprisoned(currentSelectedCharId))
            {
                int freeCharId = AvailableCharacterManager.Instance.GetFirstFreeCharacterId(localClientId, currentSelectedCharId);
                if (freeCharId >= 0)
                {
                    for (int i = 0; i < characterSlots.Length; i++)
                    {
                        if (characterSlots[i].characterId == freeCharId)
                        {
                            selectedIndex = i;
                            break;
                        }
                    }
                }
            }
        }

        if (selectionOutline != null && characterSlots != null && selectedIndex >= 0 && selectedIndex < characterSlots.Length)
        {
            if (characterSlots[selectedIndex].slotTransform != null)
                selectionOutline.position = characterSlots[selectedIndex].slotTransform.position;
        }

        RefreshSlotsVisualState();
    }

    public void CloseUI(bool instant = false)
    {
        isOpen = false;

        if (selectionPanel != null)
            selectionPanel.SetActive(false);

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        if (PlayerController.LocalInstance != null)
            PlayerController.LocalInstance.SetInputBlocked(false);
    }

    #endregion
    #region Confirmation & Validation

    private void ConfirmSelection()
    {
        if (characterSlots == null || selectedIndex < 0 || selectedIndex >= characterSlots.Length)
            return;

        int targetCharacterId = characterSlots[selectedIndex].characterId;
        ulong localClientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;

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
                    ShowFeedback($"Character is occupied by {occupant}!");
                else
                    ShowFeedback("Character is occupied by other player!");
                return;
            }
        }

        if (AvailableCharacterManager.Instance != null &&
            AvailableCharacterManager.Instance.IsCharacterImprisoned(targetCharacterId))
        {
            ShowFeedback("Character is imprisoned!");
            return;
        }

        if (AvailableCharacterManager.Instance != null)
        {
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

            AvailableCharacterManager.Instance.RequestSwitchCharacterRpc(targetCharacterId, currentLinearVel, 
                currentAngularVel, currentPosition, currentRotation, hasTransform);
        }

        CloseUI();
    }

    #endregion
    #region Visual Feedback

    public void RefreshSlotsVisualState()
    {
        if (characterSlots == null) return;

        ulong localClientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;
        int myCurrentCharacterId = -1;

        if (LobbyNetworkController.Instance != null && LobbyNetworkController.Instance.GetPlayerData(localClientId, out var myData))
            myCurrentCharacterId = myData.CharacterId;

        for (int i = 0; i < characterSlots.Length; i++)
        {
            var slot = characterSlots[i];
            bool isControlledByMe = (slot.characterId == myCurrentCharacterId);
            bool isOccupiedByOther = LobbyNetworkController.Instance != null && LobbyNetworkController.Instance.IsCharacterOccupiedByOther(slot.characterId, localClientId);
            bool isImprisoned = AvailableCharacterManager.Instance != null && AvailableCharacterManager.Instance.IsCharacterImprisoned(slot.characterId);

            if (isImprisoned)
            {
                if (slot.occupiedBadge != null)
                    slot.occupiedBadge.SetActive(true);

                if (slot.statusText != null)
                    slot.statusText.text = isControlledByMe ? "Captured (Current)" : "Captured";

                if (slot.slotButton != null)
                    slot.slotButton.interactable = false;
            }
            else if (isControlledByMe)
            {
                if (slot.occupiedBadge != null)
                    slot.occupiedBadge.SetActive(false);

                if (slot.statusText != null)
                    slot.statusText.text = "Atual";

                if (slot.slotButton != null)
                    slot.slotButton.interactable = true;
            }
            else if (isOccupiedByOther)
            {
                if (slot.occupiedBadge != null)
                    slot.occupiedBadge.SetActive(true);

                if (slot.statusText != null)
                {
                    if (LobbyNetworkController.Instance.TryGetOccupantName(slot.characterId, out string occupant, localClientId))
                        slot.statusText.text = occupant;
                    else
                        slot.statusText.text = "Occupied";
                }

                if (slot.slotButton != null)
                    slot.slotButton.interactable = false;
            }
            else
            {
                if (slot.occupiedBadge != null)
                    slot.occupiedBadge.SetActive(false);

                if (slot.statusText != null)
                    slot.statusText.text = "Available";

                if (slot.slotButton != null)
                    slot.slotButton.interactable = true;
            }
        }

        if (outlineImage != null && selectedIndex >= 0 && selectedIndex < characterSlots.Length)
        {
            var selectedSlot = characterSlots[selectedIndex];
            bool isSelectedControlledByMe = (selectedSlot.characterId == myCurrentCharacterId);
            bool isSelectedOccupiedByOther = LobbyNetworkController.Instance != null && LobbyNetworkController.Instance.IsCharacterOccupiedByOther(selectedSlot.characterId, localClientId);
            bool isSelectedImprisoned = AvailableCharacterManager.Instance != null && AvailableCharacterManager.Instance.IsCharacterImprisoned(selectedSlot.characterId);

            if (isSelectedImprisoned)
                outlineImage.color = imprisonedColor;
            else if (isSelectedControlledByMe)
                outlineImage.color = currentControlledColor;
            else if (isSelectedOccupiedByOther)
                outlineImage.color = occupiedByOtherColor;
            else
                outlineImage.color = availableColor;
        }
    }

    private void ShowFeedback(string message)
    {
        if (feedbackText == null) return;

        if (feedbackCoroutine != null)
            StopCoroutine(feedbackCoroutine);

        feedbackCoroutine = StartCoroutine(DisplayFeedbackCoroutine(message, 2.5f));
    }

    private IEnumerator DisplayFeedbackCoroutine(string message, float duration)
    {
        feedbackText.text = message;
        feedbackText.gameObject.SetActive(true);

        yield return new WaitForSecondsRealtime(duration);

        feedbackText.text = string.Empty;
    }

    #endregion
}
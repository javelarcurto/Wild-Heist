using System;
using System.Collections;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class SessionSetupController : MonoBehaviour
{
    #region Data Structures

    [Serializable]
    public class CharacterButtonUI
    {
        public int characterId;
        public string characterName;
        public Button selectButton;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI statusText;
        public Image backgroundOrHighlight;
        public GameObject occupiedBadge;
    }

    #endregion
    #region Singleton & References

    public static SessionSetupController Instance { get; private set; }

    [Header("Panels")]
    [SerializeField] private GameObject setupPanel;

    [Header("Player Name Input")]
    [SerializeField] private TMP_InputField nameInputField;

    [Header("Character Selection")]
    [SerializeField] private CharacterButtonUI[] characterButtons;

    [Header("Ready Button")]
    [SerializeField] private Button readyButton;
    [SerializeField] private TextMeshProUGUI readyButtonText;

    [Header("Feedback")]
    [SerializeField] private TextMeshProUGUI statusFeedbackText;

    [Header("Visual Colors")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color selectedColor = new Color(0.2f, 0.9f, 0.3f, 1f);
    [SerializeField] private Color occupiedColor = new Color(0.8f, 0.2f, 0.2f, 0.7f);

    private int selectedCharacterId = -1;
    private bool isReady = false;
    private Coroutine feedbackCoroutine;

    public bool IsSetupActive => setupPanel != null && setupPanel.activeSelf;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        InitializeButtons();

        if (nameInputField != null)
            nameInputField.onValueChanged.AddListener(OnNameInputChanged);

        if (readyButton != null)
        {
            readyButton.onClick.RemoveAllListeners();
            readyButton.onClick.AddListener(OnReadyButtonClicked);
        }

        if (setupPanel != null)
            setupPanel.SetActive(false);

        StartCoroutine(WaitForNetworkAndShowSetup());
    }

    private void OnEnable()
    {
        SubscribeNetworkEvents();
    }

    private void OnDisable()
    {
        UnsubscribeNetworkEvents();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    #endregion
    #region Network & Events

    private IEnumerator WaitForNetworkAndShowSetup()
    {
        while (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsConnectedClient)
            yield return null;

        ulong localClientId = NetworkManager.Singleton.LocalClientId;

        if (LobbyNetworkController.Instance != null &&
            LobbyNetworkController.Instance.GetPlayerData(localClientId, out NetworkPlayerData existingData) &&
            existingData.HasEnteredHideout)
        {
            string existingCode = MultiplayerUIController.Instance != null ? MultiplayerUIController.Instance.CurrentSessionCode : string.Empty;
            SessionPanelController.Instance?.ShowSessionPanel(existingCode);
            yield break;
        }

        ShowSessionSetup();
    }

    public void ShowSessionSetup()
    {
        if (setupPanel != null)
            setupPanel.SetActive(true);

        isReady = false;
        SetUIInteractable(true);

        SubscribeNetworkEvents();

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsConnectedClient)
        {
            ulong localClientId = NetworkManager.Singleton.LocalClientId;
            if (nameInputField != null && string.IsNullOrWhiteSpace(nameInputField.text))
            {
                nameInputField.text = $"Player {localClientId + 1}";
                if (LobbyNetworkController.Instance != null)
                    LobbyNetworkController.Instance.RequestSetPlayerNameRpc(new FixedString64Bytes(nameInputField.text));
            }
        }

        RefreshUI();
    }

    public void HideSessionSetup()
    {
        if (setupPanel != null)
            setupPanel.SetActive(false);
    }

    private void SubscribeNetworkEvents()
    {
        if (LobbyNetworkController.Instance != null)
        {
            LobbyNetworkController.Instance.OnPlayerDataListChanged -= RefreshUI;
            LobbyNetworkController.Instance.OnPlayerDataListChanged += RefreshUI;

            LobbyNetworkController.Instance.OnLocalCharacterSelectResult -= HandleCharacterSelectResult;
            LobbyNetworkController.Instance.OnLocalCharacterSelectResult += HandleCharacterSelectResult;
        }
    }

    private void UnsubscribeNetworkEvents()
    {
        if (LobbyNetworkController.Instance != null)
        {
            LobbyNetworkController.Instance.OnPlayerDataListChanged -= RefreshUI;
            LobbyNetworkController.Instance.OnLocalCharacterSelectResult -= HandleCharacterSelectResult;
        }
    }

    #endregion
    #region UI Handling

    private void InitializeButtons()
    {
        if (characterButtons == null) return;

        for (int i = 0; i < characterButtons.Length; i++)
        {
            var buttonUI = characterButtons[i];

            if (buttonUI.nameText != null && !string.IsNullOrEmpty(buttonUI.characterName))
                buttonUI.nameText.text = buttonUI.characterName;

            if (buttonUI.selectButton != null)
            {
                buttonUI.selectButton.onClick.RemoveAllListeners();
                buttonUI.selectButton.onClick.AddListener(() => OnCharacterButtonClicked(buttonUI.characterId));
            }
        }
    }

    private void OnNameInputChanged(string newName)
    {
        if (isReady || LobbyNetworkController.Instance == null) return;

        string trimmed = newName.Trim();
        if (!string.IsNullOrEmpty(trimmed))
        {
            LobbyNetworkController.Instance.RequestSetPlayerNameRpc(new FixedString64Bytes(trimmed));
        }
    }

    private void OnCharacterButtonClicked(int characterId)
    {
        if (isReady)
        {
            ShowFeedback("You are Ready! Unready to change character.");
            return;
        }

        if (LobbyNetworkController.Instance == null) return;

        ulong localClientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;

        if (LobbyNetworkController.Instance.IsCharacterOccupiedByOther(characterId, localClientId))
        {
            if (LobbyNetworkController.Instance.TryGetOccupantName(characterId, out string occupant, localClientId))
                ShowFeedback($"Character already occupied by {occupant}!");
            else
                ShowFeedback("Character is already occupied!");
            return;
        }

        selectedCharacterId = characterId;
        LobbyNetworkController.Instance.RequestSelectCharacterRpc(characterId);
        RefreshUI();
    }

    private void HandleCharacterSelectResult(int characterId, bool success, string message)
    {
        if (!success)
        {
            if (selectedCharacterId == characterId)
                selectedCharacterId = -1;

            ShowFeedback(message);
        }
        RefreshUI();
    }

    private void OnReadyButtonClicked()
    {
        if (selectedCharacterId < 0)
        {
            ShowFeedback("Please select a character before clicking Ready!");
            return;
        }

        if (nameInputField != null && string.IsNullOrWhiteSpace(nameInputField.text))
        {
            ShowFeedback("Please enter a player name!");
            return;
        }

        if (LobbyNetworkController.Instance == null || NetworkManager.Singleton == null)
            return;

        ulong localClientId = NetworkManager.Singleton.LocalClientId;

        if (LobbyNetworkController.Instance.IsCharacterOccupiedByOther(selectedCharacterId, localClientId))
        {
            ShowFeedback("Selected character is already taken! Pick another.");
            selectedCharacterId = -1;
            RefreshUI();
            return;
        }

        string playerName = nameInputField != null && !string.IsNullOrWhiteSpace(nameInputField.text) ? nameInputField.text.Trim() : $"Player {localClientId + 1}";
        isReady = true;
        SetUIInteractable(false);
        LobbyNetworkController.Instance.RequestReadyRpc(new FixedString64Bytes(playerName), selectedCharacterId);
    }

    #endregion
    #region UI Refresh & State

    public void RefreshUI()
    {
        if (LobbyNetworkController.Instance == null || NetworkManager.Singleton == null)
            return;

        ulong localClientId = NetworkManager.Singleton.LocalClientId;

        if (LobbyNetworkController.Instance.GetPlayerData(localClientId, out NetworkPlayerData myData))
        {
            if (myData.IsReady && myData.HasEnteredHideout)
            {
                HideSessionSetup();
                string code = MultiplayerUIController.Instance != null  ? MultiplayerUIController.Instance.CurrentSessionCode : string.Empty;
                SessionPanelController.Instance?.ShowSessionPanel(code);
                return;
            }

            if (selectedCharacterId < 0 && myData.CharacterId >= 0)
                selectedCharacterId = myData.CharacterId;
        }

        // Atualiza cada botão de personagem.
        if (characterButtons != null)
        {
            for (int i = 0; i < characterButtons.Length; i++)
            {
                var btnUI = characterButtons[i];
                bool isOccupiedByOther = LobbyNetworkController.Instance.IsCharacterOccupiedByOther(btnUI.characterId, localClientId);
                bool isSelectedByMe = selectedCharacterId == btnUI.characterId;

                if (isOccupiedByOther)
                {
                    if (btnUI.selectButton != null)
                        btnUI.selectButton.interactable = false;

                    if (btnUI.statusText != null)
                    {
                        if (LobbyNetworkController.Instance.TryGetOccupantName(btnUI.characterId, out string occupant, localClientId))
                            btnUI.statusText.text = $"Occupied ({occupant})";
                        else
                            btnUI.statusText.text = "Occupied";
                        btnUI.statusText.color = occupiedColor;
                    }

                    if (btnUI.backgroundOrHighlight != null)
                        btnUI.backgroundOrHighlight.color = occupiedColor;

                    if (btnUI.occupiedBadge != null)
                        btnUI.occupiedBadge.SetActive(true);
                }
                else if (isSelectedByMe)
                {
                    if (btnUI.selectButton != null)
                        btnUI.selectButton.interactable = !isReady;

                    if (btnUI.statusText != null)
                    {
                        btnUI.statusText.text = "Selected";
                        btnUI.statusText.color = selectedColor;
                    }

                    if (btnUI.backgroundOrHighlight != null)
                        btnUI.backgroundOrHighlight.color = selectedColor;

                    if (btnUI.occupiedBadge != null)
                        btnUI.occupiedBadge.SetActive(false);
                }
                else
                {
                    if (btnUI.selectButton != null)
                        btnUI.selectButton.interactable = !isReady;

                    if (btnUI.statusText != null)
                    {
                        btnUI.statusText.text = "Available";
                        btnUI.statusText.color = normalColor;
                    }

                    if (btnUI.backgroundOrHighlight != null)
                        btnUI.backgroundOrHighlight.color = normalColor;

                    if (btnUI.occupiedBadge != null)
                        btnUI.occupiedBadge.SetActive(false);
                }
            }
        }

        if (readyButton != null)
        {
            readyButton.interactable = !isReady && selectedCharacterId >= 0;
            if (readyButtonText != null)
                readyButtonText.text = isReady ? "READY" : "READY";
        }
    }

    private void SetUIInteractable(bool interactable)
    {
        if (nameInputField != null) nameInputField.interactable = interactable;
        if (readyButton != null) readyButton.interactable = interactable;

        if (characterButtons != null)
        {
            for (int i = 0; i < characterButtons.Length; i++)
            {
                if (characterButtons[i].selectButton != null)
                    characterButtons[i].selectButton.interactable = interactable;
            }
        }
    }

    private void ShowFeedback(string message)
    {
        if (statusFeedbackText == null) return;

        if (feedbackCoroutine != null)
            StopCoroutine(feedbackCoroutine);

        feedbackCoroutine = StartCoroutine(DisplayFeedbackCoroutine(message, 3.5f));
    }

    private IEnumerator DisplayFeedbackCoroutine(string message, float duration)
    {
        statusFeedbackText.text = message;
        statusFeedbackText.gameObject.SetActive(true);

        yield return new WaitForSeconds(duration);

        statusFeedbackText.text = string.Empty;
    }

    #endregion
}
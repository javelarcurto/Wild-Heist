using System;
using System.Collections;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using WildHeist.Localization;
using WildHeist.UI;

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
        public GameObject selectedBadge;
    }

    #endregion
    #region Singleton & References

    public static SessionSetupController Instance { get; private set; }

    [Header("Panels")]
    [SerializeField] private GameObject setupPanel;
    [SerializeField] private CanvasGroup setupCanvasGroup;
    [SerializeField, Min(0f)] private float fadeInDuration = 0.25f;

    [Header("Player Name Input")]
    [SerializeField] private TMP_InputField nameInputField;

    [Header("Character Selection")]
    [SerializeField] private CharacterButtonUI[] characterButtons;

    [Header("Ready Button")]
    [SerializeField] private Button readyButton;
    [SerializeField] private TextMeshProUGUI readyButtonText;
    [SerializeField] private CanvasGroup readyButtonGroup;
    [SerializeField, Range(0f, 1f)] private float disabledReadyAlpha = 0.45f;

    [Header("Session Code")]
    [SerializeField] private GameObject sessionCodeChip;
    [SerializeField] private TextMeshProUGUI sessionCodeText;

    [Header("Leave")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [Header("Feedback")]
    [SerializeField] private TextMeshProUGUI statusFeedbackText;

    [Header("Visual Colors")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color selectedColor = new Color(0.2f, 0.9f, 0.3f, 1f);
    [SerializeField] private Color occupiedColor = new Color(0.8f, 0.2f, 0.2f, 0.7f);

    private int selectedCharacterId = -1;
    private bool isReady = false;
    private bool isLeaving = false;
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

        if (setupPanel != null)
            setupPanel.SetActive(false);

        StartCoroutine(WaitForNetworkAndShowSetup());
    }

    private void OnEnable()
    {
        SubscribeNetworkEvents();
        LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
    }

    private void OnDisable()
    {
        UnsubscribeNetworkEvents();
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
    }

    private void HandleLocaleChanged(Locale _)
    {
        InitializeButtons();
        RefreshUI();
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
            SessionPanelController.Instance?.ShowSessionPanel(GetSessionCode());
            yield break;
        }

        ShowSessionSetup();
    }

    public void ShowSessionSetup()
    {
        if (setupPanel != null)
            setupPanel.SetActive(true);

        if (setupCanvasGroup != null)
        {
            LeanTween.cancel(setupCanvasGroup.gameObject);
            setupCanvasGroup.alpha = 0f;
            LeanTween.alphaCanvas(setupCanvasGroup, 1f, fadeInDuration)
                .setEase(LeanTweenType.easeOutQuad)
                .setIgnoreTimeScale(true);
        }

        isReady = false;
        SetUIInteractable(true);
        RefreshSessionCode();

        SubscribeNetworkEvents();

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsConnectedClient)
        {
            ulong localClientId = NetworkManager.Singleton.LocalClientId;
            if (nameInputField != null && string.IsNullOrWhiteSpace(nameInputField.text))
            {
                nameInputField.SetTextWithoutNotify($"Player {localClientId + 1}");
                if (LobbyNetworkController.Instance != null)
                    LobbyNetworkController.Instance.RequestSetPlayerNameRpc(new FixedString64Bytes(nameInputField.text));
            }
        }

        RefreshUI();
    }

    public void HideSessionSetup()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem != null && setupPanel != null)
        {
            GameObject selected = eventSystem.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(setupPanel.transform))
                eventSystem.SetSelectedGameObject(null);
        }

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
                buttonUI.nameText.text = LocalizationHelper.GetCharacterName(buttonUI.characterName);
        }
    }

    public void SetPlayerName(string newName)
    {
        if (isReady || LobbyNetworkController.Instance == null) return;

        string trimmed = newName.Trim();
        if (!string.IsNullOrEmpty(trimmed))
        {
            LobbyNetworkController.Instance.RequestSetPlayerNameRpc(new FixedString64Bytes(trimmed));
        }
    }

    public void SelectCharacter(int characterId)
    {
        if (isReady)
        {
            ShowFeedback(LocalizationHelper.GetUI("LOBBY_ERR_READY_LOCKED", "You are Ready! Unready to change character."));
            return;
        }

        if (LobbyNetworkController.Instance == null) return;

        ulong localClientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;

        if (LobbyNetworkController.Instance.IsCharacterOccupiedByOther(characterId, localClientId))
        {
            if (LobbyNetworkController.Instance.TryGetOccupantName(characterId, out string occupant, localClientId))
                ShowFeedback(LocalizationHelper.FormatUI("LOBBY_ERR_CHAR_OCCUPIED_BY", "Character already occupied by {0}!", occupant));
            else
                ShowFeedback(LocalizationHelper.GetUI("LOBBY_ERR_CHAR_OCCUPIED", "Character is already occupied!"));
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

            ShowFeedback(LocalizationHelper.GetUI(message, message));
        }
        RefreshUI();
    }

    public void ConfirmReady()
    {
        if (selectedCharacterId < 0)
        {
            ShowFeedback(LocalizationHelper.GetUI("LOBBY_ERR_SELECT_CHAR_FIRST", "Please select a character before clicking Ready!"));
            return;
        }

        if (nameInputField != null && string.IsNullOrWhiteSpace(nameInputField.text))
        {
            ShowFeedback(LocalizationHelper.GetUI("LOBBY_ERR_ENTER_NAME", "Please enter a player name!"));
            return;
        }

        if (LobbyNetworkController.Instance == null || NetworkManager.Singleton == null)
            return;

        ulong localClientId = NetworkManager.Singleton.LocalClientId;

        if (LobbyNetworkController.Instance.IsCharacterOccupiedByOther(selectedCharacterId, localClientId))
        {
            ShowFeedback(LocalizationHelper.GetUI("LOBBY_ERR_CHAR_TAKEN", "Selected character is already taken! Pick another."));
            selectedCharacterId = -1;
            RefreshUI();
            return;
        }

        string playerName = nameInputField != null && !string.IsNullOrWhiteSpace(nameInputField.text) ? nameInputField.text.Trim() : $"Player {localClientId + 1}";
        isReady = true;
        SetUIInteractable(false);
        LobbyNetworkController.Instance.RequestReadyRpc(new FixedString64Bytes(playerName), selectedCharacterId);
    }

    public void CopySessionCode()
    {
        string code = GetSessionCode();
        if (string.IsNullOrEmpty(code))
            return;

        GUIUtility.systemCopyBuffer = code;
        ShowFeedback(LocalizationHelper.GetUI("LOBBY_MSG_CODE_COPIED", "Match code copied!"));
    }

    public void LeaveLobby()
    {
        if (isLeaving)
            return;

        isLeaving = true;
        SetUIInteractable(false);
        ShowFeedback(LocalizationHelper.GetUI("LOBBY_MSG_LEAVING", "Leaving the hideout..."));

        if (MultiplayerUIController.Instance != null)
        {
            MultiplayerUIController.Instance.LeaveSessionToMainMenu();
            return;
        }

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            bool isHost = NetworkManager.Singleton.IsHost || NetworkManager.Singleton.IsServer;
            NetworkManager.Singleton.Shutdown();
            if (isHost)
                MainMenuUIController.ShowConnectionLostPopupOnLoad = true;
        }

        SceneManager.LoadScene(mainMenuSceneName);
    }

    #endregion
    #region UI Refresh & State

    public void RefreshUI()
    {
        if (isLeaving || LobbyNetworkController.Instance == null || NetworkManager.Singleton == null)
            return;

        ulong localClientId = NetworkManager.Singleton.LocalClientId;

        if (LobbyNetworkController.Instance.GetPlayerData(localClientId, out NetworkPlayerData myData))
        {
            if (myData.IsReady && myData.HasEnteredHideout)
            {
                HideSessionSetup();
                SessionPanelController.Instance?.ShowSessionPanel(GetSessionCode());
                return;
            }

            if (selectedCharacterId < 0 && myData.CharacterId >= 0)
                selectedCharacterId = myData.CharacterId;
        }

        // Atualiza cada card de personagem.
        if (characterButtons != null)
        {
            for (int i = 0; i < characterButtons.Length; i++)
            {
                var btnUI = characterButtons[i];
                bool isOccupiedByOther = LobbyNetworkController.Instance.IsCharacterOccupiedByOther(btnUI.characterId, localClientId);
                bool isSelectedByMe = selectedCharacterId == btnUI.characterId;

                if (btnUI.selectedBadge != null)
                    btnUI.selectedBadge.SetActive(isSelectedByMe && !isOccupiedByOther);

                if (isOccupiedByOther)
                {
                    if (btnUI.selectButton != null)
                        btnUI.selectButton.interactable = false;

                    if (btnUI.statusText != null)
                    {
                        if (LobbyNetworkController.Instance.TryGetOccupantName(btnUI.characterId, out string occupant, localClientId))
                            btnUI.statusText.text = LocalizationHelper.FormatUI("LOBBY_TAKEN_BY", "TAKEN BY {0}", occupant.ToUpperInvariant());
                        else
                            btnUI.statusText.text = LocalizationHelper.GetUI("LOBBY_TAKEN", "TAKEN");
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
                        btnUI.statusText.text = LocalizationHelper.GetUI("LOBBY_SELECTED", "SELECTED");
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
                        btnUI.statusText.text = LocalizationHelper.GetUI("LOBBY_AVAILABLE", "AVAILABLE");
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
                readyButtonText.text = LocalizationHelper.GetUI("LOBBY_READY", "READY");
        }

        RefreshReadyVisual();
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

        RefreshReadyVisual();
    }

    private void RefreshReadyVisual()
    {
        if (readyButtonGroup != null && readyButton != null)
            readyButtonGroup.alpha = readyButton.interactable ? 1f : disabledReadyAlpha;
    }

    private void RefreshSessionCode()
    {
        string code = GetSessionCode();
        bool hasCode = !string.IsNullOrEmpty(code);

        if (sessionCodeChip != null)
            sessionCodeChip.SetActive(hasCode);

        if (sessionCodeText != null && hasCode)
            sessionCodeText.text = code;
    }

    private static string GetSessionCode()
    {
        return MultiplayerUIController.Instance != null ? MultiplayerUIController.Instance.CurrentSessionCode : string.Empty;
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

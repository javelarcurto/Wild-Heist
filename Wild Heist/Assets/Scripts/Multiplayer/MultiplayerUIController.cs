using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Multiplayer;
using Unity.Services.Multiplayer.Components;
using UnityEngine.SceneManagement;

public class MultiplayerUIController : MonoBehaviour
{
    #region Singleton & Lifecycle
    public static MultiplayerUIController Instance { get; private set; }

    [Header("Panels")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject hostPanel;
    [SerializeField] private GameObject clientPanel;

    [Header("Main Menu Buttons")]
    [SerializeField] private Button mainMenuCreateButton;
    [SerializeField] private Button mainMenuJoinButton;

    [Header("Host Panel UI Elements")]
    [SerializeField] private Button hostCreateButton;
    [SerializeField] private Button hostBackButton;

    [Header("Client Panel UI Elements")]
    [SerializeField] private TMP_InputField joinCodeInput;
    [SerializeField] private Button clientJoinButton;
    [SerializeField] private Button clientBackButton;

    [Header("Status Feedback")]
    [SerializeField] private TextMeshProUGUI hostStatusText;
    [SerializeField] private TextMeshProUGUI clientStatusText;

    [Header("Multiplayer Connectors")]
    [SerializeField] private SessionConnector createSessionConnector;
    [SerializeField] private SessionConnector joinSessionConnector;
    [SerializeField] private SessionConnectorBehaviour sessionConnectorBehaviour;

    [Header("Scenes")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [SerializeField, Min(0.5f)] private float leaveShutdownTimeout = 3f;

    private string currentSessionCode = string.Empty;
    private bool networkEventsBound;
    private bool isLeavingSession;
    public string CurrentSessionCode => currentSessionCode;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        InitializeUI();
    }

    private void OnEnable()
    {
        SubscribeConnectorEvents();
        SubscribeNetworkEvents();
    }

    private void Start()
    {
        // O NetworkManager pode ser habilitado depois deste objeto
        SubscribeNetworkEvents();
    }

    private void OnDisable()
    {
        UnsubscribeConnectorEvents();
        UnsubscribeNetworkEvents();
    }

    #endregion
    #region UI Initialization

    private void InitializeUI()
    {
        ShowMainMenuPanel();

        if (mainMenuCreateButton != null)
        {
            mainMenuCreateButton.onClick.RemoveAllListeners();
            mainMenuCreateButton.onClick.AddListener(OnMainMenuCreateMatchClicked);
        }

        if (mainMenuJoinButton != null)
        {
            mainMenuJoinButton.onClick.RemoveAllListeners();
            mainMenuJoinButton.onClick.AddListener(OnMainMenuJoinMatchClicked);
        }

        if (hostCreateButton != null)
        {
            hostCreateButton.onClick.RemoveAllListeners();
            hostCreateButton.onClick.AddListener(OnCreateSessionButtonClicked);
        }

        if (hostBackButton != null)
        {
            hostBackButton.onClick.RemoveAllListeners();
            hostBackButton.onClick.AddListener(ShowMainMenuPanel);
        }

        if (clientJoinButton != null)
        {
            clientJoinButton.onClick.RemoveAllListeners();
            clientJoinButton.onClick.AddListener(OnJoinSessionButtonClicked);
        }

        if (clientBackButton != null)
        {
            clientBackButton.onClick.RemoveAllListeners();
            clientBackButton.onClick.AddListener(ShowMainMenuPanel);
        }
    }

    public void ShowMainMenuPanel()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        if (hostPanel != null) hostPanel.SetActive(false);
        if (clientPanel != null) clientPanel.SetActive(false);
    }

    public void HideAllPanels()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (hostPanel != null) hostPanel.SetActive(false);
        if (clientPanel != null) clientPanel.SetActive(false);
    }

    public void OnMainMenuCreateMatchClicked()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (hostPanel != null) hostPanel.SetActive(true);
        if (clientPanel != null) clientPanel.SetActive(false);
    }

    public void OnMainMenuJoinMatchClicked()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (hostPanel != null) hostPanel.SetActive(false);
        if (clientPanel != null) clientPanel.SetActive(true);
    }

    #endregion
    #region Event Subscriptions

    private void SubscribeConnectorEvents()
    {
        if (createSessionConnector != null)
        {
            createSessionConnector.ExecutionStarted.AddListener(OnCreateExecutionStarted);
            createSessionConnector.SuccessfulExecution.AddListener(OnCreateSuccessfulExecution);
            createSessionConnector.FailedExecution.AddListener(OnCreateFailedExecution);
        }

        if (joinSessionConnector != null)
        {
            joinSessionConnector.ExecutionStarted.AddListener(OnJoinExecutionStarted);
            joinSessionConnector.SuccessfulExecution.AddListener(OnJoinSuccessfulExecution);
            joinSessionConnector.FailedExecution.AddListener(OnJoinFailedExecution);
        }
    }

    private void UnsubscribeConnectorEvents()
    {
        if (createSessionConnector != null)
        {
            createSessionConnector.ExecutionStarted.RemoveListener(OnCreateExecutionStarted);
            createSessionConnector.SuccessfulExecution.RemoveListener(OnCreateSuccessfulExecution);
            createSessionConnector.FailedExecution.RemoveListener(OnCreateFailedExecution);
        }

        if (joinSessionConnector != null)
        {
            joinSessionConnector.ExecutionStarted.RemoveListener(OnJoinExecutionStarted);
            joinSessionConnector.SuccessfulExecution.RemoveListener(OnJoinSuccessfulExecution);
            joinSessionConnector.FailedExecution.RemoveListener(OnJoinFailedExecution);
        }
    }

    private void SubscribeNetworkEvents()
    {
        if (networkEventsBound || NetworkManager.Singleton == null)
            return;

        NetworkManager.Singleton.OnClientConnectedCallback += OnNGOClientConnected;
        NetworkManager.Singleton.OnClientDisconnectCallback += OnNGOClientDisconnected;
        networkEventsBound = true;
    }

    private void UnsubscribeNetworkEvents()
    {
        if (!networkEventsBound)
            return;

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnNGOClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnNGOClientDisconnected;
        }

        networkEventsBound = false;
    }

    #endregion
    #region Host Flow

    public async void OnCreateSessionButtonClicked()
    {
        if (!string.IsNullOrEmpty(currentSessionCode))
        {
            Debug.Log($"Sessão já existente encontrada! Código: {currentSessionCode}");
            return;
        }

        SetButtonsInteractable(false);

        bool authenticated = await EnsureAuthenticatedAsync();
        if (!authenticated)
        {
            SetButtonsInteractable(true);
            return;
        }

        if (createSessionConnector != null)
            createSessionConnector.Execute();
        else if (sessionConnectorBehaviour != null)
            sessionConnectorBehaviour.Execute();
        else
            SetButtonsInteractable(true);
    }

    private void OnCreateExecutionStarted(string sessionType)
    {
        SetStatus("Creating...");
    }

    private void OnCreateSuccessfulExecution(ISession session)
    {
        currentSessionCode = session.Code;
        Debug.Log($"Sessão criada! ID: {session.Id} | Código: {session.Code}");

        SetButtonsInteractable(true);
        TransitionToLobby();
    }

    private void OnCreateFailedExecution(string errorMessage)
    {
        SetButtonsInteractable(true);
    }

    #endregion
    #region Client Flow

    public async void OnJoinSessionButtonClicked()
    {
        if (joinCodeInput == null || string.IsNullOrWhiteSpace(joinCodeInput.text))
            return;

        string sanitizedCode = joinCodeInput.text.Trim().ToUpper();
        if (string.IsNullOrEmpty(sanitizedCode) || sanitizedCode.Length < 3)
            return;

        currentSessionCode = sanitizedCode;

        SetButtonsInteractable(false);

        bool authenticated = await EnsureAuthenticatedAsync();
        if (!authenticated)
        {
            SetButtonsInteractable(true);
            return;
        }

        if (joinSessionConnector != null)
        {
            joinSessionConnector.WithJoinByCode(sanitizedCode);
            joinSessionConnector.Execute();
        }
        else
            ExecuteJoinDirectAsync(sanitizedCode);
    }

    private async void ExecuteJoinDirectAsync(string code)
    {
        try
        {
            var session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
            OnJoinSuccessfulExecution(session);
        }
        catch (SessionException se)
        {
            string localizedError = MapSessionErrorToMessage(se.Error, se.Message);
            OnJoinFailedExecution(localizedError);
        }
        catch (Exception e)
        {
            Debug.LogError($"Falha ao entrar diretamente na sessão: {e.Message}");
            OnJoinFailedExecution("Connection Failed");
        }
    }

    private void OnJoinExecutionStarted(string sessionType)
    {
        SetStatus("Connecting...");
    }

    private void OnJoinSuccessfulExecution(ISession session)
    {
        currentSessionCode = session.Code;
        Debug.Log($"Entrou na sessão! ID: {session.Id} | Código: {session.Code}");
        SetButtonsInteractable(true);
    }

    private void OnJoinFailedExecution(string errorMessage)
    {
        Debug.LogError($"Falha ao entrar na sessão: {errorMessage}");
        string formattedStatus = FormatErrorMessage(errorMessage);
        SetStatus(formattedStatus);
        SetButtonsInteractable(true);
    }

    #endregion
    #region NGO Event Callbacks

    private void OnNGOClientConnected(ulong clientId)
    {
        if (NetworkManager.Singleton == null)
            return;

        if (NetworkManager.Singleton.LocalClientId != clientId)
            return;

        Debug.Log("Cliente NGO local conectado com sucesso via Relay e Unity Transport!");
    }

    public void TransitionToLobby()
    {
        HideAllPanels();

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost)
            SceneLoaderManager.Instance.LoadNetworkScene("Lobby");
    }

    private void OnNGOClientDisconnected(ulong clientId)
    {
        if (NetworkManager.Singleton == null || NetworkManager.Singleton.LocalClientId != clientId)
            return;

        if (isLeavingSession)
            return;

        Debug.LogWarning($"Cliente desconectado: {clientId}. Retornando ao menu principal.");

        if (SceneManager.GetActiveScene().name != mainMenuSceneName)
            LeaveSessionToMainMenu();
        else
            ShowMainMenuPanel();
    }

    #endregion
    #region Leave Session

    public async void LeaveSessionToMainMenu()
    {
        if (isLeavingSession)
            return;

        isLeavingSession = true;

        await LeaveActiveSessionsAsync();

        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager != null && (networkManager.IsListening || networkManager.ShutdownInProgress))
        {
            networkManager.Shutdown();

            float timeout = Time.realtimeSinceStartup + leaveShutdownTimeout;
            while (networkManager != null && networkManager.ShutdownInProgress && Time.realtimeSinceStartup < timeout)
                await Task.Yield();
        }

        currentSessionCode = string.Empty;
        ReturnToMainMenuScene();
    }

    private async Task LeaveActiveSessionsAsync()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
            return;

        try
        {
            List<ISession> sessions = new List<ISession>(MultiplayerService.Instance.Sessions.Values);
            foreach (ISession session in sessions)
                await session.LeaveAsync();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Falha ao sair da sessão: {e.Message}");
        }
    }

    private void ReturnToMainMenuScene()
    {
        // Os objetos persistentes saem junto para a cena do menu usar as próprias instâncias
        UnsubscribeNetworkEvents();

        if (LobbyNetworkController.Instance != null)
            Destroy(LobbyNetworkController.Instance.gameObject);

        if (SceneLoaderManager.Instance != null)
            Destroy(SceneLoaderManager.Instance.gameObject);

        foreach (NetworkManager manager in FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            Destroy(manager.gameObject);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SceneManager.LoadScene(mainMenuSceneName);
        Destroy(gameObject);
    }

    #endregion
    #region Utilities

    private async Task<bool> EnsureAuthenticatedAsync()
    {
        if (AuthenticationManager.Instance != null)
            return await AuthenticationManager.Instance.EnsureAuthenticatedAsync();

        try
        {
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
                await UnityServices.InitializeAsync();

            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();

            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("Erro de autenticação: " + e.Message);
            return false;
        }
    }

    private void SetStatus(string message)
    {
        if (hostStatusText != null)
            hostStatusText.text = message;

        if (clientStatusText != null && clientStatusText != hostStatusText)
            clientStatusText.text = message;
    }

    private void SetButtonsInteractable(bool interactable)
    {
        if (mainMenuCreateButton != null) mainMenuCreateButton.interactable = interactable;
        if (mainMenuJoinButton != null) mainMenuJoinButton.interactable = interactable;
        if (hostCreateButton != null) hostCreateButton.interactable = interactable;
        if (clientJoinButton != null) clientJoinButton.interactable = interactable;
    }

    private string MapSessionErrorToMessage(SessionError error, string fallbackMessage)
    {
        return error switch
        {
            SessionError.SessionNotFound => "Match Not Found",
            SessionError.InvalidSessionIdentifier => "Invalid Code",
            SessionError.InvalidParameter => "Invalid Code",
            SessionError.NotAuthorized => "Connection Failed",
            SessionError.NetworkSetupFailed => "Connection Failed",
            SessionError.NetworkManagerStartFailed => "Connection Failed",
            _ => FormatErrorMessage(fallbackMessage)
        };
    }

    private string FormatErrorMessage(string message)
    {
        if (string.IsNullOrEmpty(message)) return "Connection Failed";

        string lower = message.ToLowerInvariant();
        if (lower.Contains("not found") || lower.Contains("notfound") || lower.Contains("404"))
            return "Match Not Found";

        if (lower.Contains("full") || lower.Contains("max players") || lower.Contains("capacity"))
            return "Match Full";

        if (lower.Contains("invalid") || lower.Contains("code"))
            return "Invalid Code";

        if (lower.Contains("timeout") || lower.Contains("network") || lower.Contains("connect"))
            return "Connection Failed";

        return "Connection Failed";
    }

    #endregion
}
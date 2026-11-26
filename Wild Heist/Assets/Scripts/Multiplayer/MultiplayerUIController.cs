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
using WildHeist.UI;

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
        // Os cliques dos botões ficam no On Click () de cada um no Inspector.
        // Registrar aqui de novo fazia CREATE/JOIN rodarem duas vezes por clique.
        ShowMainMenuPanel();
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
        currentSessionCode = string.Empty;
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
        // Os botões seguem travados até o host levar o cliente para o Lobby
    }

    private void OnJoinFailedExecution(string errorMessage)
    {
        Debug.LogError($"Falha ao entrar na sessão: {errorMessage}");
        string formattedStatus = FormatErrorMessage(errorMessage);
        SetStatus(formattedStatus);
        currentSessionCode = string.Empty;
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
        {
            LeaveSessionToMainMenu(showConnectionLostPopup: true);
        }
        else
        {
            if (NetworkManager.Singleton != null && (NetworkManager.Singleton.IsListening || NetworkManager.Singleton.ShutdownInProgress))
                NetworkManager.Singleton.Shutdown();

            currentSessionCode = string.Empty;
            SetButtonsInteractable(true);
            ShowMainMenuPanel();

            MainMenuUIController mainMenu = FindAnyObjectByType<MainMenuUIController>();
            if (mainMenu != null)
                mainMenu.ShowConnectionLostPanel();
            
            else
                MainMenuUIController.ShowConnectionLostPopupOnLoad = true;
        }
    }

    #endregion
    #region Leave Session

    public bool DetermineIfLocalPlayerIsHost()
    {
        if (NetworkManager.Singleton != null && (NetworkManager.Singleton.IsHost || NetworkManager.Singleton.IsServer))
            return true;

        if (UnityServices.State == ServicesInitializationState.Initialized)
        {
            try
            {
                if (MultiplayerService.Instance != null && MultiplayerService.Instance.Sessions != null)
                {
                    foreach (ISession session in MultiplayerService.Instance.Sessions.Values)
                    {
                        if (session.IsHost)
                            return true;
                    }
                }
            }
            catch (Exception)
            {
              
            }
        }

        return false;
    }

    public async void LeaveSessionToMainMenu(bool showConnectionLostPopup = false)
    {
        if (isLeavingSession)
            return;

        isLeavingSession = true;

        if (DetermineIfLocalPlayerIsHost())
            showConnectionLostPopup = true;

        await LeaveActiveSessionsAsync();

        // Saiu do Play Mode no meio da saída: não tem cena para carregar
        if (!Application.isPlaying || this == null)
            return;

        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager != null && (networkManager.IsListening || networkManager.ShutdownInProgress))
        {
            networkManager.Shutdown();

            float timeout = Time.realtimeSinceStartup + leaveShutdownTimeout;
            while (networkManager != null && networkManager.ShutdownInProgress && Time.realtimeSinceStartup < timeout)
                await Task.Yield();
        }

        if (!Application.isPlaying || this == null)
            return;

        currentSessionCode = string.Empty;
        ReturnToMainMenuScene(showConnectionLostPopup);
    }

    private async Task LeaveActiveSessionsAsync()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
            return;

        try
        {
            List<ISession> sessions = new List<ISession>(MultiplayerService.Instance.Sessions.Values);
            foreach (ISession session in sessions)
            {
                // O host fecha a sessão para ninguém entrar com um código morto
                if (session.IsHost)
                    await session.AsHost().DeleteAsync();
                else
                    await session.LeaveAsync();
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Falha ao sair da sessão: {e.Message}");
        }
    }

    private void ReturnToMainMenuScene(bool showConnectionLostPopup = false)
    {
        // Os objetos persistentes saem junto para a cena do menu usar as próprias instâncias
        UnsubscribeNetworkEvents();

        Scene currentScene = SceneManager.GetActiveScene();

        if (LobbyNetworkController.Instance != null)
            ReleasePersistentObject(LobbyNetworkController.Instance.gameObject, currentScene);

        if (SceneLoaderManager.Instance != null)
            ReleasePersistentObject(SceneLoaderManager.Instance.gameObject, currentScene);

        foreach (NetworkManager manager in FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            ReleasePersistentObject(manager.gameObject, currentScene);

        ReleasePersistentObject(gameObject, currentScene);
        Instance = null;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        MainMenuUIController.ShowConnectionLostPopupOnLoad = showConnectionLostPopup;

        SceneManager.LoadScene(mainMenuSceneName);
    }

    // O Destroy só acontece no fim do frame e o menu pode acordar antes disso, achando os singletons
    // antigos e se destruindo. Voltando o objeto para a cena atual, ele some junto com ela no carregamento.
    private static void ReleasePersistentObject(GameObject target, Scene currentScene)
    {
        if (target == null)
            return;

        if (target.transform.parent == null && target.scene != currentScene)
            SceneManager.MoveGameObjectToScene(target, currentScene);

        Destroy(target);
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

    // Enquanto cria ou entra numa partida o BACK também trava (inclusive o B/Esc do controle),
    // senão o jogador volta para o menu e a sala abre do mesmo jeito quando a conexão termina.
    private void SetButtonsInteractable(bool interactable)
    {
        if (mainMenuCreateButton != null) mainMenuCreateButton.interactable = interactable;
        if (mainMenuJoinButton != null) mainMenuJoinButton.interactable = interactable;
        if (hostCreateButton != null) hostCreateButton.interactable = interactable;
        if (hostBackButton != null) hostBackButton.interactable = interactable;
        if (clientJoinButton != null) clientJoinButton.interactable = interactable;
        if (clientBackButton != null) clientBackButton.interactable = interactable;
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
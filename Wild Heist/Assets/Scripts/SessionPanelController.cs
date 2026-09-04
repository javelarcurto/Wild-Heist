using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class SessionPanelController : MonoBehaviour
{
    #region Singleton & Lifecycle
    
    public static SessionPanelController Instance { get; private set; }

    [Header("UI References")]
    [SerializeField] private GameObject sessionPanel;
    [SerializeField] private TextMeshProUGUI sessionCodeText;
    [SerializeField] private Button copyCodeButton;
    [SerializeField] private Transform playerListContainer;
    [SerializeField] private GameObject playerListItemPrefab;
    [SerializeField] private Button startButton;

    private readonly Dictionary<ulong, PlayerListItem> activePlayerItems = new Dictionary<ulong, PlayerListItem>();
    private string currentSessionCode = string.Empty;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (copyCodeButton != null)
        {
            copyCodeButton.onClick.RemoveAllListeners();
            copyCodeButton.onClick.AddListener(OnCopyCodeClicked);
        }

        if (startButton != null)
        {
            startButton.onClick.RemoveAllListeners();
            startButton.onClick.AddListener(OnStartButtonClicked);
        }
    }

    private void OnEnable() => SubscribeNetworkEvents();
    private void OnDisable() => UnsubscribeNetworkEvents();

    #endregion
    #region Session Panel

    public void ShowSessionPanel(string sessionCode)
    {
        currentSessionCode = sessionCode;

        if (sessionCodeText != null)
            sessionCodeText.text = sessionCode;

        if (sessionPanel != null)
            sessionPanel.SetActive(true);

        UpdateStartButtonVisibility();
        RefreshPlayerList();
    }

    public void HideSessionPanel()
    {
        if (sessionPanel != null)
            sessionPanel.SetActive(false);
    }

    #endregion
    #region Network Events

    private void SubscribeNetworkEvents()
    {
        if (LobbyNetworkController.Instance != null)
            LobbyNetworkController.Instance.OnPlayerListChanged += OnPlayerListUpdated;
    }

    private void UnsubscribeNetworkEvents()
    {
        if (LobbyNetworkController.Instance != null)
            LobbyNetworkController.Instance.OnPlayerListChanged -= OnPlayerListUpdated;
    }

    private void OnPlayerListUpdated()
    {
        RefreshPlayerList();
        UpdateStartButtonVisibility();
    }

    private void UpdateStartButtonVisibility()
    {
        if (startButton == null)
            return;

        bool isHost =
            NetworkManager.Singleton != null &&
            NetworkManager.Singleton.IsHost;

        startButton.gameObject.SetActive(isHost);
        startButton.interactable = isHost;
    }

    #endregion
    #region Player List

    public void RefreshPlayerList()
    {
        if (LobbyNetworkController.Instance == null)
            return;

        IReadOnlyList<ulong> connectedClients =
            LobbyNetworkController.Instance.PlayerIds;

        HashSet<ulong> connectedSet =
            new HashSet<ulong>(connectedClients);

        int playerIndex = 1;

        foreach (ulong clientId in connectedClients)
        {
            if (!activePlayerItems.ContainsKey(clientId))
                AddPlayerItem(clientId, playerIndex);
            
            else
                activePlayerItems[clientId].Setup(clientId, playerIndex, $"ClientID - {clientId}");

            playerIndex++;
        }

        List<ulong> toRemove = new List<ulong>();

        foreach (var kvp in activePlayerItems)
        {
            if (!connectedSet.Contains(kvp.Key))
                toRemove.Add(kvp.Key);
        }

        foreach (ulong clientId in toRemove)
        {
            RemovePlayerItem(clientId);
        }
    }

    private void AddPlayerItem(ulong clientId, int playerIndex)
    {
        if (playerListContainer == null)
            return;

        GameObject itemObj = null;

        if (playerListItemPrefab != null)
            itemObj = Instantiate(playerListItemPrefab, playerListContainer);
            
        else
        {
            itemObj = new GameObject($"PlayerItem_{clientId}",typeof(RectTransform));
            itemObj.transform.SetParent(playerListContainer, false);

            TextMeshProUGUI tmp = itemObj.AddComponent<TextMeshProUGUI>();

            tmp.fontSize = 24;
            tmp.color = Color.white;
        }

        PlayerListItem itemComp = itemObj.GetComponent<PlayerListItem>();

        if (itemComp == null)
            itemComp = itemObj.AddComponent<PlayerListItem>();

        itemComp.Setup(clientId, playerIndex, $"ClientID - {clientId}");
        activePlayerItems[clientId] = itemComp;
    }

    private void RemovePlayerItem(ulong clientId)
    {
        if (activePlayerItems.TryGetValue(
            clientId,
            out PlayerListItem item))
        {
            if (item != null && item.gameObject != null)
                Destroy(item.gameObject);

            activePlayerItems.Remove(clientId);
        }
    }

    #endregion
    #region Session Actions

    private void OnCopyCodeClicked()
    {
        if (!string.IsNullOrEmpty(currentSessionCode))
        {
            GUIUtility.systemCopyBuffer = currentSessionCode;
            Debug.Log($"Código {currentSessionCode} copiado!");
        }
    }

    private void OnStartButtonClicked()
    {
        if (NetworkManager.Singleton == null || NetworkManager.Singleton.LocalClient == null)
            return;

        NetworkObject localPlayerObj =
            NetworkManager.Singleton.LocalClient.PlayerObject;

        if (localPlayerObj != null && localPlayerObj.TryGetComponent<PlayerController>(out var playerController))
            playerController.RequestStartGame();
    }

    #endregion
}
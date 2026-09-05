using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;

public class SessionPanelController : MonoBehaviour
{
    #region Singleton & Lifecycle

    public static SessionPanelController Instance { get; private set; }

    [Header("UI References")]
    [SerializeField] private GameObject sessionPanel;
    [SerializeField] private TextMeshProUGUI sessionCodeText;
    [SerializeField] private Transform playerListContainer;
    [SerializeField] private GameObject playerListItemPrefab;

    private readonly HashSet<ulong> processedJoinedClients = new HashSet<ulong>();
    private string currentSessionCode = string.Empty;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        SetupSessionCodeClick();
    }

    private void OnEnable() => SubscribeNetworkEvents();
    private void OnDisable() => UnsubscribeNetworkEvents();

    private void Start()
    {
        UpdateSessionCodeDisplay();
    }

    private void Update()
    {
        if (string.IsNullOrEmpty(currentSessionCode) && MultiplayerUIController.Instance != null && !string.IsNullOrEmpty(MultiplayerUIController.Instance.CurrentSessionCode))
            UpdateSessionCodeDisplay();
    }

    private void UpdateSessionCodeDisplay()
    {
        string code = MultiplayerUIController.Instance != null ? MultiplayerUIController.Instance.CurrentSessionCode : currentSessionCode;
        ShowSessionPanel(code);
    }

    #endregion
    #region Session Panel

    public void ShowSessionPanel(string sessionCode)
    {
        currentSessionCode = sessionCode;

        if (sessionCodeText != null && !string.IsNullOrEmpty(sessionCode))
            sessionCodeText.text = sessionCode;

        if (sessionPanel != null)
            sessionPanel.SetActive(true);

        InitializeFeed();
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
        {
            LobbyNetworkController.Instance.OnPlayerJoinedLobby += OnPlayerJoined;
            LobbyNetworkController.Instance.OnPlayerLeftLobby += OnPlayerLeft;
        }
    }

    private void UnsubscribeNetworkEvents()
    {
        if (LobbyNetworkController.Instance != null)
        {
            LobbyNetworkController.Instance.OnPlayerJoinedLobby -= OnPlayerJoined;
            LobbyNetworkController.Instance.OnPlayerLeftLobby -= OnPlayerLeft;
        }
    }

    private void InitializeFeed()
    {
        if (LobbyNetworkController.Instance == null)
            return;

        ulong localClientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;

        foreach (ulong clientId in LobbyNetworkController.Instance.PlayerIds)
        {
            if (!processedJoinedClients.Contains(clientId))
            {
                if (clientId == localClientId)
                    OnPlayerJoined(clientId);
                else
                    processedJoinedClients.Add(clientId);
            }
        }
    }

    private void OnPlayerJoined(ulong clientId)
    {
        if (processedJoinedClients.Contains(clientId))
            return;

        processedJoinedClients.Add(clientId);
        string name = GetPlayerDisplayName(clientId);
        AddFeedEntry($"{name} entered the hideout.");
    }

    private void OnPlayerLeft(ulong clientId)
    {
        if (!processedJoinedClients.Contains(clientId))
            return;

        processedJoinedClients.Remove(clientId);
        string name = GetPlayerDisplayName(clientId);
        AddFeedEntry($"{name} left the hideout.");
    }

    #endregion
    #region Event Feed
    
    private string GetPlayerDisplayName(ulong clientId)
    {
        return $"Player {clientId + 1}";
    }

    private void AddFeedEntry(string message)
    {
        if (playerListContainer == null)
            return;

        GameObject itemObj = null;

        if (playerListItemPrefab != null)
            itemObj = Instantiate(playerListItemPrefab, playerListContainer);
        else
        {
            itemObj = new GameObject("FeedEntry", typeof(RectTransform));
            itemObj.transform.SetParent(playerListContainer, false);
            TextMeshProUGUI tmp = itemObj.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = 22;
            tmp.color = Color.white;
        }

        PlayerListItem itemComp = itemObj.GetComponent<PlayerListItem>();
        if (itemComp != null)
            itemComp.SetupMessage(message);

        else
        {
            TextMeshProUGUI tmp = itemObj.GetComponent<TextMeshProUGUI>();
            if (tmp != null)
                tmp.text = message;
        }

        StartCoroutine(RemoveFeedEntryAfterDelay(itemObj, 5f));
    }

    private IEnumerator RemoveFeedEntryAfterDelay(GameObject entry, float delay)
    {
        yield return new WaitForSeconds(delay);

        if (entry != null)
            Destroy(entry);
    }

    private void SetupSessionCodeClick()
    {
        if (sessionCodeText == null)
            return;

        EventTrigger trigger = sessionCodeText.GetComponent<EventTrigger>();

        if (trigger == null)
            trigger = sessionCodeText.gameObject.AddComponent<EventTrigger>();

        trigger.triggers.Clear();

        EventTrigger.Entry clickEntry = new EventTrigger.Entry
        {
            eventID = EventTriggerType.PointerClick
        };

        clickEntry.callback.AddListener((eventData) => CopySessionCode());

        trigger.triggers.Add(clickEntry);
    }

    private void CopySessionCode()
    {
        if (string.IsNullOrEmpty(currentSessionCode))
            return;

        GUIUtility.systemCopyBuffer = currentSessionCode;
        Debug.Log($"Código da sessão {currentSessionCode} copiado para a área de transferência!");
    }

    #endregion
}
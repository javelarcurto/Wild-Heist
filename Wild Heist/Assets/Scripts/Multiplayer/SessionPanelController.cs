using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using WildHeist.Localization;

public class SessionPanelController : MonoBehaviour
{
    #region Singleton & Lifecycle

    public static SessionPanelController Instance { get; private set; }

    [Header("UI References")]
    [SerializeField] private GameObject sessionPanel;
    [SerializeField] private GameObject sessionCodeChip;
    [SerializeField] private TextMeshProUGUI sessionCodeText;
    [SerializeField] private Transform playerListContainer;
    [SerializeField] private GameObject playerListItemPrefab;

    private readonly HashSet<ulong> processedEnteredClients = new HashSet<ulong>();
    private string currentSessionCode = string.Empty;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (sessionPanel != null)
            sessionPanel.SetActive(false);
    }

    private void Start()
    {
        StartCoroutine(WaitForSessionInitialization());
    }

    private void OnEnable() => SubscribeNetworkEvents();
    private void OnDisable() => UnsubscribeNetworkEvents();

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    #endregion
    #region Network

    private IEnumerator WaitForSessionInitialization()
    {
        while (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsConnectedClient || LobbyNetworkController.Instance == null)
        {
            yield return null;
        }

        SubscribeNetworkEvents();

        ulong localClientId = NetworkManager.Singleton.LocalClientId;
        if (LobbyNetworkController.Instance.GetPlayerData(localClientId, out NetworkPlayerData myData))
        {
            if (myData.HasEnteredHideout)
            {
                string code = MultiplayerUIController.Instance != null ? MultiplayerUIController.Instance.CurrentSessionCode : currentSessionCode;
                ShowSessionPanel(code);
            }
        }
    }

    private void SubscribeNetworkEvents()
    {
        if (LobbyNetworkController.Instance != null)
        {
            LobbyNetworkController.Instance.OnPlayerEnteredHideout -= HandlePlayerEnteredHideout;
            LobbyNetworkController.Instance.OnPlayerEnteredHideout += HandlePlayerEnteredHideout;

            LobbyNetworkController.Instance.OnPlayerLeftHideout -= HandlePlayerLeftHideout;
            LobbyNetworkController.Instance.OnPlayerLeftHideout += HandlePlayerLeftHideout;
        }
    }

    private void UnsubscribeNetworkEvents()
    {
        if (LobbyNetworkController.Instance != null)
        {
            LobbyNetworkController.Instance.OnPlayerEnteredHideout -= HandlePlayerEnteredHideout;
            LobbyNetworkController.Instance.OnPlayerLeftHideout -= HandlePlayerLeftHideout;
        }
    }

    #endregion
    #region Session Panel

    public void ShowSessionPanel(string sessionCode)
    {
        currentSessionCode = sessionCode;

        if (sessionCodeText != null && !string.IsNullOrEmpty(sessionCode))
            sessionCodeText.text = sessionCode;

        if (sessionCodeChip != null)
            sessionCodeChip.SetActive(!string.IsNullOrEmpty(sessionCode));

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
    #region Event Feed

    private void InitializeFeed()
    {
        if (LobbyNetworkController.Instance == null)
            return;

        foreach (var player in LobbyNetworkController.Instance.Players)
        {
            if (player.HasEnteredHideout && !processedEnteredClients.Contains(player.ClientId))
                HandlePlayerEnteredHideout(player.ClientId, player.PlayerName.ToString());
        }
    }

    private void HandlePlayerEnteredHideout(ulong clientId, string playerName)
    {
        if (processedEnteredClients.Contains(clientId))
            return;

        processedEnteredClients.Add(clientId);
        string displayName = !string.IsNullOrEmpty(playerName)
            ? playerName
            : LocalizationHelper.FormatUI("NET_PLAYER_INDEX", "Player {0}", clientId + 1);
        AddFeedEntry(LocalizationHelper.FormatUI("NET_FEED_ENTERED", "{0} entered the hideout.", displayName));
    }

    private void HandlePlayerLeftHideout(ulong clientId, string playerName)
    {
        if (!processedEnteredClients.Contains(clientId))
            return;

        processedEnteredClients.Remove(clientId);
        string displayName = !string.IsNullOrEmpty(playerName)
            ? playerName
            : LocalizationHelper.FormatUI("NET_PLAYER_INDEX", "Player {0}", clientId + 1);
        AddFeedEntry(LocalizationHelper.FormatUI("NET_FEED_LEFT", "{0} left the hideout.", displayName));
    }

    private void AddFeedEntry(string message)
    {
        if (playerListContainer == null)
            return;

        GameObject itemObj;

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

    #endregion
    #region Session Code Copy

    public void CopySessionCode()
    {
        if (string.IsNullOrEmpty(currentSessionCode))
            return;

        GUIUtility.systemCopyBuffer = currentSessionCode;
        Debug.Log($"Session code '{currentSessionCode}' copied to clipboard!");
    }

    #endregion
}
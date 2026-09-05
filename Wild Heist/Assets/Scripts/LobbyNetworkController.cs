using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class LobbyNetworkController : NetworkBehaviour
{
    #region Singleton & Lifecycle

    public static LobbyNetworkController Instance { get; private set; }

    public event Action OnLobbyStarted;
    private NetworkList<ulong> connectedPlayerIds;

    public IReadOnlyList<ulong> PlayerIds
    {
        get
        {
            List<ulong> playerIds = new List<ulong>();

            if (connectedPlayerIds == null)
                return playerIds;

            foreach (ulong clientId in connectedPlayerIds)
                playerIds.Add(clientId);

            return playerIds;
        }
    }

    public event Action OnPlayerListChanged;
    public event Action<ulong> OnPlayerJoinedLobby;
    public event Action<ulong> OnPlayerLeftLobby;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        connectedPlayerIds = new NetworkList<ulong>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        connectedPlayerIds.OnListChanged += HandlePlayerListChanged;

        if (IsServer)
        {
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;

                foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
                {
                    AddPlayer(clientId);
                }
            }
        }

        OnPlayerListChanged?.Invoke();
    }

    public override void OnNetworkDespawn()
    {
        if (connectedPlayerIds != null)
            connectedPlayerIds.OnListChanged -= HandlePlayerListChanged;

        if (IsServer && NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
        }

        base.OnNetworkDespawn();
    }

    public override void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
    
    #endregion
    #region Player List

    private void OnClientConnected(ulong clientId)
    {
        AddPlayer(clientId);
    }

    private void OnClientDisconnected(ulong clientId)
    {
        RemovePlayer(clientId);
    }

    private void AddPlayer(ulong clientId)
    {
        if (!IsServer || connectedPlayerIds == null)
            return;

        if (connectedPlayerIds.Contains(clientId))
            return;

        connectedPlayerIds.Add(clientId);
    }

    private void RemovePlayer(ulong clientId)
    {
        if (!IsServer || connectedPlayerIds == null)
            return;

        if (!connectedPlayerIds.Contains(clientId))
            return;

        connectedPlayerIds.Remove(clientId);
    }

    private void HandlePlayerListChanged(NetworkListEvent<ulong> changeEvent)
    {
        switch (changeEvent.Type)
        {
            case NetworkListEvent<ulong>.EventType.Add:
                OnPlayerJoinedLobby?.Invoke(changeEvent.Value);
                break;

            case NetworkListEvent<ulong>.EventType.Remove:
            case NetworkListEvent<ulong>.EventType.RemoveAt:
                OnPlayerLeftLobby?.Invoke(changeEvent.Value);
                break;
        }

        OnPlayerListChanged?.Invoke();
    }

    #endregion
    #region Start Game

    public void RequestStartGame()
    {
        bool isHostOrServer = (NetworkManager.Singleton != null &&
             (NetworkManager.Singleton.IsHost || NetworkManager.Singleton.IsServer))
            || IsHost || IsServer;

        if (!isHostOrServer)
            return;

        OnLobbyStarted?.Invoke();

        if (IsSpawned)
            StartGameClientRpc();
    }

    [ClientRpc]
    private void StartGameClientRpc()
    {
        OnLobbyStarted?.Invoke();
    }

    #endregion
}
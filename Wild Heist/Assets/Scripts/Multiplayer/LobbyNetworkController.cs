using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class LobbyNetworkController : NetworkBehaviour
{
    #region Singleton & Lifecycle

    public static LobbyNetworkController Instance { get; private set; }

    private static int fallbackReservedAmount = 0;
    private readonly NetworkVariable<int> reservedAmount = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public int ReservedAmount => (IsSpawned) ? reservedAmount.Value : fallbackReservedAmount;
    public event Action<int, int> OnReservedAmountChanged;
    private NetworkList<NetworkPlayerData> connectedPlayers;

    public IReadOnlyList<NetworkPlayerData> Players
    {
        get
        {
            List<NetworkPlayerData> list = new List<NetworkPlayerData>();
            if (connectedPlayers != null)
            {
                for (int i = 0; i < connectedPlayers.Count; i++)
                {
                    list.Add(connectedPlayers[i]);
                }
            }
            return list;
        }
    }

    public event Action OnPlayerDataListChanged;
    public event Action<ulong, string> OnPlayerEnteredHideout;
    public event Action<ulong, string> OnPlayerLeftHideout;
    public event Action<int, bool, string> OnLocalCharacterSelectResult;
    public event Action OnLobbyStarted;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        connectedPlayers = new NetworkList<NetworkPlayerData>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        connectedPlayers.OnListChanged += HandlePlayerListChanged;
        reservedAmount.OnValueChanged += HandleReservedAmountChanged;

        if (IsServer)
        {
            if (fallbackReservedAmount > 0)
                reservedAmount.Value = fallbackReservedAmount;

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback += OnServerClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback += OnServerClientDisconnected;

                foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
                {
                    AddPlayerToServerList(clientId);
                }
            }
        }

        OnPlayerDataListChanged?.Invoke();
        OnReservedAmountChanged?.Invoke(reservedAmount.Value, reservedAmount.Value);
    }

    public override void OnNetworkDespawn()
    {
        if (connectedPlayers != null)
            connectedPlayers.OnListChanged -= HandlePlayerListChanged;

        reservedAmount.OnValueChanged -= HandleReservedAmountChanged;

        if (IsServer && NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnServerClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnServerClientDisconnected;
        }

        base.OnNetworkDespawn();
    }

    public override void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            fallbackReservedAmount = 0;
        }

        base.OnDestroy();
    }

    #endregion
    #region Server Management

    private void OnServerClientConnected(ulong clientId) => AddPlayerToServerList(clientId);
    private void OnServerClientDisconnected(ulong clientId) => RemovePlayerFromServerList(clientId);

    private void AddPlayerToServerList(ulong clientId)
    {
        if (!IsServer || connectedPlayers == null)
            return;

        for (int i = 0; i < connectedPlayers.Count; i++)
        {
            if (connectedPlayers[i].ClientId == clientId)
                return;
        }

        string defaultName = $"Player {clientId + 1}";
        connectedPlayers.Add(new NetworkPlayerData(clientId, new FixedString64Bytes(defaultName), -1, false, false));
    }

    private void RemovePlayerFromServerList(ulong clientId)
    {
        if (!IsServer || connectedPlayers == null)
            return;

        for (int i = 0; i < connectedPlayers.Count; i++)
        {
            if (connectedPlayers[i].ClientId == clientId)
            {
                NetworkPlayerData leavingPlayer = connectedPlayers[i];

                if (leavingPlayer.CharacterId >= 0 && AvailableCharacterManager.Instance != null)
                    AvailableCharacterManager.Instance.HandlePlayerDisconnect(clientId, leavingPlayer.CharacterId);

                if (PlayerSpawnManager.Instance != null)
                    PlayerSpawnManager.Instance.RemoveSpawnedClient(clientId);

                connectedPlayers.RemoveAt(i);

                if (leavingPlayer.HasEnteredHideout)
                    NotifyPlayerLeftClientRpc(clientId, leavingPlayer.PlayerName.ToString());

                break;
            }
        }
    }

    private void HandlePlayerListChanged(NetworkListEvent<NetworkPlayerData> changeEvent)
    {
        OnPlayerDataListChanged?.Invoke();
    }

    #endregion
    #region Character Selection

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestSetPlayerNameRpc(FixedString64Bytes name, RpcParams rpcParams = default)
    {
        ulong senderClientId = rpcParams.Receive.SenderClientId;
        int index = GetPlayerIndex(senderClientId);
        if (index < 0) return;

        NetworkPlayerData data = connectedPlayers[index];
        if (data.IsReady) return;

        data.PlayerName = name;
        connectedPlayers[index] = data;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestSelectCharacterRpc(int characterId, RpcParams rpcParams = default)
    {
        ulong senderClientId = rpcParams.Receive.SenderClientId;
        int index = GetPlayerIndex(senderClientId);
        if (index < 0) return;

        NetworkPlayerData currentData = connectedPlayers[index];
        if (currentData.IsReady)
        {
            SendSelectResultToClient(senderClientId, characterId, false, "Cannot change character while Ready.");
            return;
        }

        if (characterId >= 0 && IsCharacterOccupiedByOther(characterId, senderClientId))
        {
            SendSelectResultToClient(senderClientId, characterId, false, "Character is already occupied!");
            return;
        }

        currentData.CharacterId = characterId;
        connectedPlayers[index] = currentData;
        SendSelectResultToClient(senderClientId, characterId, true, "Character selected.");
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestReadyRpc(FixedString64Bytes playerName, int characterId, RpcParams rpcParams = default)
    {
        ulong senderClientId = rpcParams.Receive.SenderClientId;
        int index = GetPlayerIndex(senderClientId);
        if (index < 0) return;

        NetworkPlayerData data = connectedPlayers[index];

        if (characterId < 0)
        {
            SendSelectResultToClient(senderClientId, characterId, false, "Please select a character first.");
            return;
        }

        if (IsCharacterOccupiedByOther(characterId, senderClientId))
        {
            SendSelectResultToClient(senderClientId, characterId, false, "Character was taken by another player!");
            return;
        }

        if (!string.IsNullOrEmpty(playerName.ToString().Trim()))
            data.PlayerName = playerName;

        data.CharacterId = characterId;
        data.IsReady = true;
        data.HasEnteredHideout = true;
        connectedPlayers[index] = data;

        if (PlayerSpawnManager.Instance != null)
            PlayerSpawnManager.Instance.SpawnOrRepositionPlayer(senderClientId, characterId, data.PlayerName.ToString());

        NotifyPlayerEnteredClientRpc(senderClientId, data.PlayerName.ToString());
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestCancelReadyRpc(RpcParams rpcParams = default)
    {
        ulong senderClientId = rpcParams.Receive.SenderClientId;
        int index = GetPlayerIndex(senderClientId);
        if (index < 0) return;

        NetworkPlayerData data = connectedPlayers[index];
        data.IsReady = false;
        connectedPlayers[index] = data;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestSwitchCharacterInLobbyRpc(int targetCharacterId, Vector3 lastPosition = default, Quaternion lastRotation = default, bool hasClientTransform = false, RpcParams rpcParams = default)
    {
        ulong senderClientId = rpcParams.Receive.SenderClientId;

        if (targetCharacterId < 0 || targetCharacterId > 3)
            return;

        if (PlayerSpawnManager.Instance == null || !PlayerSpawnManager.Instance.IsLobbyScene)
            return;

        int index = GetPlayerIndex(senderClientId);
        if (index < 0)
            return;

        NetworkPlayerData data = connectedPlayers[index];
        if (!data.HasEnteredHideout || !data.IsReady)
            return;

        if (data.CharacterId == targetCharacterId)
            return;

        if (IsCharacterOccupiedByOther(targetCharacterId, senderClientId))
        {
            SendSelectResultToClient(senderClientId, targetCharacterId, false, "Personagem já ocupado por outro jogador!");
            return;
        }

        data.CharacterId = targetCharacterId;
        connectedPlayers[index] = data;
        PlayerSpawnManager.Instance.SwitchPlayerCharacterInLobby(senderClientId, targetCharacterId, data.PlayerName.ToString(), lastPosition, lastRotation, hasClientTransform);
    }

    private void SendSelectResultToClient(ulong clientId, int characterId, bool success, string message)
    {
        ClientRpcParams clientRpcParams = new ClientRpcParams
        {
            Send = new ClientRpcSendParams
            {
                TargetClientIds = new ulong[] { clientId }
            }
        };
        CharacterSelectResultClientRpc(characterId, success, message, clientRpcParams);
    }

    [ClientRpc]
    private void CharacterSelectResultClientRpc(int characterId, bool success, string message, ClientRpcParams rpcParams = default)
    {
        OnLocalCharacterSelectResult?.Invoke(characterId, success, message);
    }

    [ClientRpc]
    private void NotifyPlayerEnteredClientRpc(ulong clientId, string playerName)
    {
        OnPlayerEnteredHideout?.Invoke(clientId, playerName);
    }

    [ClientRpc]
    private void NotifyPlayerLeftClientRpc(ulong clientId, string playerName)
    {
        OnPlayerLeftHideout?.Invoke(clientId, playerName);
    }

    #endregion
    #region Helpers

    public int GetPlayerIndex(ulong clientId)
    {
        if (connectedPlayers == null) return -1;
        for (int i = 0; i < connectedPlayers.Count; i++)
        {
            if (connectedPlayers[i].ClientId == clientId)
                return i;
        }
        return -1;
    }

    public bool GetPlayerData(ulong clientId, out NetworkPlayerData playerData)
    {
        playerData = default;
        int index = GetPlayerIndex(clientId);
        if (index >= 0 && connectedPlayers != null)
        {
            playerData = connectedPlayers[index];
            return true;
        }
        return false;
    }

    public void SetPlayerDataDirectly(int index, NetworkPlayerData playerData)
    {
        if (!IsServer || connectedPlayers == null)
            return;

        if (index >= 0 && index < connectedPlayers.Count)
            connectedPlayers[index] = playerData;
    }

    public bool IsCharacterOccupied(int characterId, ulong ignoreClientId = ulong.MaxValue)
    {
        if (connectedPlayers == null || characterId < 0) return false;
        for (int i = 0; i < connectedPlayers.Count; i++)
        {
            if (connectedPlayers[i].ClientId != ignoreClientId && connectedPlayers[i].CharacterId == characterId)
                return true;
        }
        return false;
    }

    public bool IsCharacterOccupiedByOther(int characterId, ulong myClientId)
    {
        return IsCharacterOccupied(characterId, myClientId);
    }

    public bool TryGetOccupantName(int characterId, out string occupantName, ulong ignoreClientId = ulong.MaxValue)
    {
        occupantName = string.Empty;
        if (connectedPlayers == null || characterId < 0) return false;

        for (int i = 0; i < connectedPlayers.Count; i++)
        {
            if (connectedPlayers[i].ClientId != ignoreClientId && connectedPlayers[i].CharacterId == characterId)
            {
                occupantName = connectedPlayers[i].PlayerName.ToString();
                return true;
            }
        }
        return false;
    }

    #endregion
    #region Reserved Amount

    private void HandleReservedAmountChanged(int previousValue, int newValue)
    {
        fallbackReservedAmount = newValue;
        OnReservedAmountChanged?.Invoke(previousValue, newValue);
    }

    public void AddReservedAmountServer(int amount)
    {
        if (amount <= 0)
            return;

        if (IsServer && IsSpawned)
        {
            reservedAmount.Value += amount;
            fallbackReservedAmount = reservedAmount.Value;
        }
        else
            fallbackReservedAmount += amount;
    }

    public void SetReservedAmountServer(int amount)
    {
        int clamped = Mathf.Max(0, amount);
        if (IsServer && IsSpawned)
        {
            reservedAmount.Value = clamped;
            fallbackReservedAmount = clamped;
        }
        else
            fallbackReservedAmount = clamped;
    }

    public static void AddFallbackReservedAmount(int amount)
    {
        if (amount <= 0)
            return;

        if (Instance != null && Instance.IsSpawned && Instance.IsServer)
            Instance.AddReservedAmountServer(amount);
        else
            fallbackReservedAmount += amount;
    }

    public static int GetCurrentReservedAmount()
    {
        if (Instance != null && Instance.IsSpawned)
            return Instance.ReservedAmount;

        return fallbackReservedAmount;
    }

    #endregion
    #region Start Game

    public void RequestStartGame()
    {
        bool isHostOrServer = (NetworkManager.Singleton != null && (NetworkManager.Singleton.IsHost || NetworkManager.Singleton.IsServer)) || IsHost || IsServer;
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
using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class AvailableCharacterManager : NetworkBehaviour
{
    #region Data Structures

    [Serializable]
    public struct CharacterSpawnPoint
    {
        public int characterId;
        public string characterName;
        public Transform spawnPoint;
    }

    #endregion
    #region Singleton & Settings

    public static AvailableCharacterManager Instance { get; private set; }

    [Header("Scene Settings")]
    [SerializeField] private SceneData sceneData;

    [Header("VAN Spawn Points")]
    [SerializeField] private CharacterSpawnPoint[] vanSpawnPoints;

    private readonly NetworkObject[] characterObjects = new NetworkObject[4];
    public event Action<ulong, int, int> OnCharacterSwitched;

    #endregion
    #region Lifecycle

    /// <summary>A instância da cena recém-carregada assume o singleton, mesmo enquanto a cena anterior ainda está descarregando.</summary>
    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            return;

        if (sceneData == null || sceneData.SceneType != SceneType.Gameplay)
            return;

        StartCoroutine(InitializeAvailableCharactersCoroutine());
    }

    public override void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        base.OnDestroy();
    }

    #endregion
    #region Spawning & Registration

    public void RegisterCharacter(int characterId, NetworkObject netObj)
    {
        if (characterId >= 0 && characterId < characterObjects.Length && netObj != null)
            characterObjects[characterId] = netObj;
    }

    public NetworkObject GetCharacterObject(int characterId)
    {
        if (characterId >= 0 && characterId < characterObjects.Length)
        {
            if (characterObjects[characterId] != null && characterObjects[characterId].IsSpawned)
                return characterObjects[characterId];
        }

        PlayerController[] allPlayers = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        foreach (var pc in allPlayers)
        {
            if (ResolveCharacterId(pc) == characterId && pc.TryGetComponent<NetworkObject>(out var netObj) && netObj.IsSpawned)
            {
                if (characterId >= 0 && characterId < characterObjects.Length)
                    characterObjects[characterId] = netObj;
                return netObj;
            }
        }

        return null;
    }

    private static int ResolveCharacterId(PlayerController playerController)
    {
        if (playerController == null)
            return -1;

        if (playerController.CharacterId >= 0 && playerController.CharacterId < 4)
            return playerController.CharacterId;

        // CharacterId is assigned by the server and may still be -1 on remote prefab replicas.
        // The hide index is part of each animal prefab, so it remains available on every client.
        return playerController.AnimalHideIndex switch
        {
            4 => 0, // Anteater
            1 => 1, // Jaguar
            3 => 2, // Opossum
            2 => 3, // Parrot
            _ => -1
        };
    }

    public void HandlePlayerDisconnect(ulong disconnectedClientId, int characterId)
    {
        if (!IsServer) return;
        if (sceneData == null || sceneData.SceneType != SceneType.Gameplay) return;
        if (characterId < 0 || characterId >= characterObjects.Length) return;

        SpawnAvailableCharacterInVan(characterId);
        NotifyCharacterReleasedClientRpc(disconnectedClientId, characterId);
    }

    [ClientRpc]
    private void NotifyCharacterReleasedClientRpc(ulong disconnectedClientId, int characterId)
    {
        if (CharacterSelectionUI.Instance != null)
            CharacterSelectionUI.Instance.RefreshSlotsVisualState();
    }

    private IEnumerator InitializeAvailableCharactersCoroutine()
    {
        yield return new WaitForSeconds(0.5f);

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            yield break;

        RegisterExistingPlayerObjects();

        HashSet<int> chosenCharacters = new HashSet<int>();
        if (LobbyNetworkController.Instance != null)
        {
            foreach (var player in LobbyNetworkController.Instance.Players)
            {
                if (player.CharacterId >= 0)
                    chosenCharacters.Add(player.CharacterId);
            }
        }

        PlayerController[] existingPlayers = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        foreach (var pc in existingPlayers)
        {
            if (pc.CharacterId >= 0 && pc.CharacterId < characterObjects.Length)
            {
                if (pc.TryGetComponent<NetworkObject>(out var netObj) && netObj.IsSpawned)
                {
                    bool isPlayerControlled = pc.IsControlled;
                    characterObjects[pc.CharacterId] = netObj;

                    if (isPlayerControlled)
                        chosenCharacters.Add(pc.CharacterId);
                }
            }
        }

        for (int charId = 0; charId < 4; charId++)
        {
            if (chosenCharacters.Contains(charId))
                continue;

            if (characterObjects[charId] != null && characterObjects[charId].IsSpawned)
                continue;

            SpawnAvailableCharacterInVan(charId);
        }
    }

    private void RegisterExistingPlayerObjects()
    {
        if (LobbyNetworkController.Instance == null || NetworkManager.Singleton == null)
            return;

        foreach (var player in LobbyNetworkController.Instance.Players)
        {
            if (player.CharacterId >= 0 && player.CharacterId < characterObjects.Length)
            {
                if (NetworkManager.Singleton.ConnectedClients.TryGetValue(player.ClientId, out var client))
                {
                    if (client.PlayerObject != null)
                        characterObjects[player.CharacterId] = client.PlayerObject;
                }
            }
        }
    }

    private void SpawnAvailableCharacterInVan(int characterId)
    {
        Transform spawnPoint = GetVanSpawnPoint(characterId);

        if (spawnPoint == null)
        {
            Debug.LogError($"[{nameof(AvailableCharacterManager)}] Van spawn point for character {characterId} not found.");
            return;
        }

        GameObject prefab = null;
        if (PlayerSpawnManager.Instance != null)
            prefab = PlayerSpawnManager.Instance.GetPrefabForCharacterId(characterId);

        if (prefab == null) return;

        GameObject instance = Instantiate(prefab, spawnPoint.position, spawnPoint.rotation);
        NetworkObject netObj = instance.GetComponent<NetworkObject>();

        if (netObj == null)
        {
            Destroy(instance);
            return;
        }

        netObj.Spawn(destroyWithScene: true);
        characterObjects[characterId] = netObj;

        if (instance.TryGetComponent<PlayerController>(out var playerController))
        {
            playerController.CharacterId = characterId;
            playerController.SetControllingClientServer(ulong.MaxValue);
            playerController.SetPlayerNameServer(string.Empty);
        }
    }

    private Transform GetVanSpawnPoint(int characterId)
    {
        if (vanSpawnPoints != null)
        {
            for (int i = 0; i < vanSpawnPoints.Length; i++)
            {
                if (vanSpawnPoints[i].characterId == characterId && vanSpawnPoints[i].spawnPoint != null)
                    return vanSpawnPoints[i].spawnPoint;
            }

            if (characterId >= 0 && characterId < vanSpawnPoints.Length && vanSpawnPoints[characterId].spawnPoint != null)
                return vanSpawnPoints[characterId].spawnPoint;
        }

        return null;
    }

    #endregion
    #region Character Switching & Server Authority

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestSwitchCharacterRpc(int targetCharacterId, Vector3 lastLinearVelocity = default, Vector3 lastAngularVelocity = default, 
        Vector3 lastPosition = default, Quaternion lastRotation = default, bool hasClientTransform = false, RpcParams rpcParams = default)
    {
        ulong senderClientId = rpcParams.Receive.SenderClientId;

        if (targetCharacterId < 0 || targetCharacterId > 3) return;
        if (LobbyNetworkController.Instance == null) return;
        if (!LobbyNetworkController.Instance.GetPlayerData(senderClientId, out NetworkPlayerData senderData)) return;

        int currentCharacterId = senderData.CharacterId;
        if (currentCharacterId == targetCharacterId) return;

        if (LobbyNetworkController.Instance.IsCharacterOccupiedByOther(targetCharacterId, senderClientId)) return;

        NetworkObject oldCharacterObj = GetCharacterObject(currentCharacterId);
        NetworkObject newCharacterObj = GetCharacterObject(targetCharacterId);

        if (oldCharacterObj == null && NetworkManager.Singleton.ConnectedClients.TryGetValue(senderClientId, out var senderClient))
        {
            oldCharacterObj = senderClient.PlayerObject;
            if (currentCharacterId >= 0 && currentCharacterId < 4)
                characterObjects[currentCharacterId] = oldCharacterObj;
        }

        if (newCharacterObj == null || !newCharacterObj.IsSpawned)
            return;

        if (newCharacterObj.TryGetComponent(out PlayerController targetController) && targetController.IsImprisoned)
            return;

        ExecuteCharacterSwitchServer(senderClientId, senderData, currentCharacterId, targetCharacterId, oldCharacterObj,
            newCharacterObj, lastLinearVelocity, lastAngularVelocity, lastPosition, lastRotation, hasClientTransform);
    }

    private void ExecuteCharacterSwitchServer(ulong clientId, NetworkPlayerData playerData, int oldCharacterId, int newCharacterId, NetworkObject oldCharacterObj, NetworkObject newCharacterObj, 
        Vector3 oldLinearVelocity = default, Vector3 oldAngularVelocity = default, Vector3 oldPosition = default, Quaternion oldRotation = default, bool hasClientTransform = false)
    {
        if (oldCharacterObj != null && oldCharacterObj.IsSpawned)
        {
            if (oldCharacterObj.TryGetComponent<PlayerCarry>(out var carry) && carry.IsCarrying())
                carry.ForceDropServer();

            if (oldCharacterObj.OwnerClientId == clientId && clientId != NetworkManager.ServerClientId)
                oldCharacterObj.RemoveOwnership();

            if (oldCharacterObj.TryGetComponent<Rigidbody>(out var oldRb))
            {
                if (clientId != NetworkManager.ServerClientId)
                {
                    if (hasClientTransform)
                    {
                        oldCharacterObj.transform.SetPositionAndRotation(oldPosition, oldRotation);
                        if (oldCharacterObj.TryGetComponent<Unity.Netcode.Components.NetworkTransform>(out var netTransform))
                        {
                            if (netTransform.CanCommitToTransform)
                                netTransform.Teleport(oldPosition, oldRotation, oldCharacterObj.transform.localScale);
                        }
                    }

                    oldRb.linearVelocity = oldLinearVelocity;
                    oldRb.angularVelocity = oldAngularVelocity;
                }

                bool isImprisoned = oldCharacterObj.TryGetComponent<PlayerController>(out var oldPcCheck) && oldPcCheck.IsImprisoned;
                oldRb.isKinematic = isImprisoned;
                oldRb.useGravity = true;
            }

            if (oldCharacterObj.TryGetComponent<PlayerController>(out var oldPlayerController))
            {
                oldPlayerController.SetControllingClientServer(ulong.MaxValue);
                oldPlayerController.SetPlayerNameServer(string.Empty);
            }
        }

        Vector3 newLinearVelocity = Vector3.zero;
        Vector3 newAngularVelocity = Vector3.zero;

        if (newCharacterObj != null && newCharacterObj.IsSpawned)
        {
            if (newCharacterObj.TryGetComponent<Rigidbody>(out var newRb))
            {
                newLinearVelocity = newRb.linearVelocity;
                newAngularVelocity = newRb.angularVelocity;
            }

            if (newCharacterObj.OwnerClientId != clientId)
                newCharacterObj.ChangeOwnership(clientId);

            if (newCharacterObj.TryGetComponent<PlayerController>(out var newPlayerController))
            {
                newPlayerController.SetControllingClientServer(clientId);
                newPlayerController.SetPlayerNameServer(playerData.PlayerName.ToString());
            }
        }

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out var client))
            client.PlayerObject = newCharacterObj;

        if (oldCharacterId >= 0 && oldCharacterId < characterObjects.Length)
            characterObjects[oldCharacterId] = oldCharacterObj;

        if (newCharacterId >= 0 && newCharacterId < characterObjects.Length)
            characterObjects[newCharacterId] = newCharacterObj;

        int playerIndex = LobbyNetworkController.Instance.GetPlayerIndex(clientId);
        if (playerIndex >= 0)
        {
            playerData.CharacterId = newCharacterId;
            LobbyNetworkController.Instance.SetPlayerDataDirectly(playerIndex, playerData);
        }

        NotifyCharacterSwitchedClientRpc(clientId, oldCharacterId, newCharacterId, newLinearVelocity, newAngularVelocity);
    }

    [ClientRpc]
    private void NotifyCharacterSwitchedClientRpc(ulong clientId, int oldCharacterId, int newCharacterId, Vector3 newLinearVelocity = default, Vector3 newAngularVelocity = default)
    {
        OnCharacterSwitched?.Invoke(clientId, oldCharacterId, newCharacterId);

        ulong localClientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : ulong.MaxValue;
        if (clientId == localClientId)
        {
            NetworkObject oldObj = GetCharacterObject(oldCharacterId);
            if (oldObj != null && oldObj.TryGetComponent<PlayerController>(out var oldPc))
                oldPc.ForceReleaseLocalControl();

            NetworkObject newObj = GetCharacterObject(newCharacterId);
            if (newObj != null && newObj.TryGetComponent<PlayerController>(out var newPc))
            {
                newPc.SetVelocity(newLinearVelocity, newAngularVelocity);
                newPc.ForceLocalControl();
            }
        }
    }

    #endregion
    #region Helpers

    /// <summary>Server: true se os quatro corpos (0..3) estão spawnados e IsImprisoned.</summary>
    public bool AreAllCharactersImprisoned()
    {
        for (int characterId = 0; characterId < 4; characterId++)
        {
            NetworkObject netObj = GetCharacterObject(characterId);
            if (netObj == null || !netObj.IsSpawned)
                return false;

            if (!netObj.TryGetComponent(out PlayerController playerController) || !playerController.IsImprisoned)
                return false;
        }

        return true;
    }

    public int GetImprisonedCharactersCount()
    {
        int count = 0;
        for (int charId = 0; charId < 4; charId++)
        {
            if (IsCharacterImprisoned(charId))
                count++;
        }
        return count;
    }

    public bool HasAnyFreeCharacter(ulong clientId, int currentCharacterId = -1)
    {
        for (int charId = 0; charId < 4; charId++)
        {
            if (charId == currentCharacterId)
                continue;

            if (IsCharacterImprisoned(charId))
                continue;

            if (LobbyNetworkController.Instance != null && 
                LobbyNetworkController.Instance.IsCharacterOccupiedByOther(charId, clientId))
                continue;

            return true;
        }
        return false;
    }

    public int GetFirstFreeCharacterId(ulong clientId, int currentCharacterId = -1)
    {
        for (int charId = 0; charId < 4; charId++)
        {
            if (charId == currentCharacterId)
                continue;

            if (IsCharacterImprisoned(charId))
                continue;

            if (LobbyNetworkController.Instance != null && 
                LobbyNetworkController.Instance.IsCharacterOccupiedByOther(charId, clientId))
                continue;

            return charId;
        }
        return -1;
    }

    public bool IsCharacterImprisoned(int characterId)
    {
        if (characterId < 0 || characterId >= characterObjects.Length)
            return false;

        NetworkObject netObj = GetCharacterObject(characterId);
        if (netObj == null || !netObj.IsSpawned)
            return false;

        return netObj.TryGetComponent(out PlayerController playerController) && playerController.IsImprisoned;
    }

    public bool IsCharacterAvailable(int characterId, ulong localClientId)
    {
        if (characterId < 0 || characterId > 3)
            return false;

        if (LobbyNetworkController.Instance == null)
            return false;

        return !LobbyNetworkController.Instance.IsCharacterOccupiedByOther(characterId, localClientId);
    }

    public bool IsCharacterControlledByMe(int characterId, ulong localClientId)
    {
        if (LobbyNetworkController.Instance == null)
            return false;

        if (LobbyNetworkController.Instance.GetPlayerData(localClientId, out var data))
            return data.CharacterId == characterId;

        return false;
    }

    #endregion
}

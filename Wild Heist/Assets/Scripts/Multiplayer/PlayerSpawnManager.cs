using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class PlayerSpawnManager : MonoBehaviour
{
    #region Data Structures

    [Serializable]
    public struct CharacterPrefabEntry
    {
        public int characterId;
        public string characterName;
        public GameObject prefab;
    }

    #endregion
    #region Singleton & Settings

    public static PlayerSpawnManager Instance { get; private set; }

    [Header("Scene Settings")]
    [SerializeField] private SceneData sceneData;

    [Header("Character Prefabs")]
    [SerializeField] private CharacterPrefabEntry[] characterPrefabs;

    [Header("Spawn Settings")]
    [SerializeField] private Transform[] spawnPoints;

    private readonly HashSet<ulong> spawnedClients = new HashSet<ulong>();
    private readonly Dictionary<ulong, int> clientSpawnIndices = new Dictionary<ulong, int>();
    private int nextSpawnIndex = 0;
    private bool gameplayInitialized = false;

    #endregion
    #region Lifecycle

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
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            return;

        if (sceneData == null)
            return;

        if (sceneData.SceneType == SceneType.Lobby)
            CheckAndSpawnReadyPlayers();
        else
            StartCoroutine(InitializeGameplaySpawningCoroutine());
    }

    private void OnEnable()
    {
        if (LobbyNetworkController.Instance != null)
        {
            LobbyNetworkController.Instance.OnPlayerDataListChanged -= CheckAndSpawnReadyPlayers;
            LobbyNetworkController.Instance.OnPlayerDataListChanged += CheckAndSpawnReadyPlayers;
        }

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
            NetworkManager.Singleton.OnClientConnectedCallback += HandleClientConnected;
        }
    }

    private void OnDisable()
    {
        if (LobbyNetworkController.Instance != null)
            LobbyNetworkController.Instance.OnPlayerDataListChanged -= CheckAndSpawnReadyPlayers;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    #endregion
    #region Specific Triggers

    private void HandleClientConnected(ulong clientId)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            return;

        if (sceneData == null)
            return;

        if (sceneData.SceneType == SceneType.Gameplay && !gameplayInitialized)
            return;

        if (sceneData.SceneType == SceneType.Gameplay)
            StartCoroutine(SpawnDelayed(clientId));
    }

    private IEnumerator SpawnDelayed(ulong clientId)
    {
        yield return new WaitForSeconds(0.1f);
        SpawnOrRepositionPlayer(clientId);
    }

    private IEnumerator InitializeGameplaySpawningCoroutine()
    {
        yield return null;
        yield return new WaitForSeconds(0.1f);

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            yield break;

        foreach (KeyValuePair<ulong, NetworkClient> clientPair in NetworkManager.Singleton.ConnectedClients)
        {
            ulong clientId = clientPair.Key;
            SpawnOrRepositionPlayer(clientId);
        }

        gameplayInitialized = true;
    }

    public void CheckAndSpawnReadyPlayers()
    {
        if (NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsServer ||
            LobbyNetworkController.Instance == null)
            return;

        foreach (var player in LobbyNetworkController.Instance.Players)
        {
            if (player.IsReady && player.HasEnteredHideout && !spawnedClients.Contains(player.ClientId))
                SpawnOrRepositionPlayer(player.ClientId, player.CharacterId, player.PlayerName.ToString());
        }
    }

    #endregion
    #region Spawning & Repositioning

    public void SpawnOrRepositionPlayer(
        ulong clientId,
        int characterId = -1,
        string playerName = null)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            return;

        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(
            clientId,
            out NetworkClient client))
            return;

        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogError($"Client {clientId} cannot be spawned at the correct position.");
            return;
        }

        if (!clientSpawnIndices.TryGetValue(clientId, out int spawnIndex))
        {
            spawnIndex = nextSpawnIndex % spawnPoints.Length;
            clientSpawnIndices[clientId] = spawnIndex;
            nextSpawnIndex++;
        }

        Transform spawnPoint = spawnPoints[spawnIndex];

        if (spawnPoint == null)
        {
            Debug.LogError($"[{nameof(PlayerSpawnManager)}] Player spawn point at index {spawnIndex} is null.");
            return;
        }

        if (characterId < 0 || string.IsNullOrEmpty(playerName))
        {
            if (LobbyNetworkController.Instance != null &&
                LobbyNetworkController.Instance.GetPlayerData(
                    clientId,
                    out var playerData))
            {
                if (characterId < 0 && playerData.CharacterId >= 0)
                    characterId = playerData.CharacterId;

                if (string.IsNullOrEmpty(playerName) && !string.IsNullOrEmpty(playerData.PlayerName.ToString()))
                    playerName = playerData.PlayerName.ToString();
            }
        }

        if (characterId < 0)
            characterId = 0;

        if (string.IsNullOrEmpty(playerName))
            playerName = $"Player {clientId + 1}";

        if (client.PlayerObject != null && client.PlayerObject.IsSpawned)
        {
            RepositionExistingPlayer(client.PlayerObject, spawnPoint, playerName);
            spawnedClients.Add(clientId);
            return;
        }

        SpawnNewPlayer(clientId, characterId, playerName, spawnPoint);
    }

    private void RepositionExistingPlayer(NetworkObject playerObject, Transform spawnPoint, string playerName)
    {
        if (playerObject.TryGetComponent<PlayerController>(out PlayerController playerController))
        {
            playerController.SetControllingClientServer(playerObject.OwnerClientId);
            playerController.SetPlayerNameServer(playerName);
            playerController.Teleport(spawnPoint.position, spawnPoint.rotation);
        }
        else
            playerObject.transform.SetPositionAndRotation(spawnPoint.position, spawnPoint.rotation);
    }

    private void SpawnNewPlayer(ulong clientId, int characterId, string playerName, Transform spawnPoint)
    {
        GameObject prefabToSpawn = GetPrefabForCharacter(characterId);

        if (prefabToSpawn == null)
            return;

        GameObject playerInstance = Instantiate(prefabToSpawn, spawnPoint.position, spawnPoint.rotation);
        NetworkObject netObj = playerInstance.GetComponent<NetworkObject>();

        if (netObj == null)
        {
            Destroy(playerInstance);
            return;
        }

        netObj.SpawnAsPlayerObject(clientId, true);
        spawnedClients.Add(clientId);

        if (AvailableCharacterManager.Instance != null)
            AvailableCharacterManager.Instance.RegisterCharacter(characterId, netObj);

        if (playerInstance.TryGetComponent<PlayerController>(out PlayerController playerController))
        {
            playerController.SetControllingClientServer(clientId);
            playerController.SetPlayerNameServer(playerName);
            playerController.Teleport(spawnPoint.position, spawnPoint.rotation);
        }
    }

    public GameObject GetPrefabForCharacterId(int characterId)
    {
        return GetPrefabForCharacter(characterId);
    }

    private GameObject GetPrefabForCharacter(int characterId)
    {
        if (characterPrefabs != null)
        {
            for (int i = 0; i < characterPrefabs.Length; i++)
            {
                if (characterPrefabs[i].characterId == characterId && characterPrefabs[i].prefab != null)
                    return characterPrefabs[i].prefab;
            }
        }

        if (characterPrefabs != null && characterPrefabs.Length > 0 && characterPrefabs[0].prefab != null)
            return characterPrefabs[0].prefab;

        return null;
    }

    public void RemoveSpawnedClient(ulong clientId)
    {
        spawnedClients.Remove(clientId);
    }

    #endregion
}
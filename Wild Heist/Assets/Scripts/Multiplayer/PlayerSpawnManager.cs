using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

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
    private NetworkSceneManager subscribedSceneManager;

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

        if (sceneData == null)
            return;

        if (sceneData.SceneType == SceneType.Lobby)
            CheckAndSpawnReadyPlayers();
    }

    private void OnEnable()
    {
        if (LobbyNetworkController.Instance != null)
        {
            LobbyNetworkController.Instance.OnPlayerDataListChanged -= CheckAndSpawnReadyPlayers;
            LobbyNetworkController.Instance.OnPlayerDataListChanged += CheckAndSpawnReadyPlayers;
        }

        NetworkManager networkManager = NetworkManager.Singleton;

        if (networkManager == null || !networkManager.IsServer)
            return;

        networkManager.OnClientConnectedCallback -= HandleClientConnected;
        networkManager.OnClientConnectedCallback += HandleClientConnected;

        if (networkManager.SceneManager == null)
            return;

        subscribedSceneManager = networkManager.SceneManager;
        subscribedSceneManager.OnLoadEventCompleted -= HandleLoadEventCompleted;
        subscribedSceneManager.OnLoadEventCompleted += HandleLoadEventCompleted;
    }

    private void OnDisable()
    {
        if (LobbyNetworkController.Instance != null)
            LobbyNetworkController.Instance.OnPlayerDataListChanged -= CheckAndSpawnReadyPlayers;

        if (NetworkManager.Singleton != null)
            NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;

        if (subscribedSceneManager != null)
        {
            subscribedSceneManager.OnLoadEventCompleted -= HandleLoadEventCompleted;
            subscribedSceneManager = null;
        }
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

        if (sceneData.SceneType != SceneType.Gameplay || !gameplayInitialized)
            return;

        SpawnOrRepositionPlayer(clientId);
    }

    /// <summary>Server: só spawna os jogadores de uma cena Gameplay depois que todos os clientes terminaram de carregá-la.</summary>
    private void HandleLoadEventCompleted(
        string sceneName,
        LoadSceneMode loadSceneMode,
        List<ulong> clientsCompleted,
        List<ulong> clientsTimedOut)
    {
        if (gameplayInitialized || sceneData == null || sceneData.SceneType != SceneType.Gameplay)
            return;

        if (sceneName != gameObject.scene.name)
            return;

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            return;

        if (clientsTimedOut != null && clientsTimedOut.Count > 0)
            Debug.LogWarning($"[{nameof(PlayerSpawnManager)}] {clientsTimedOut.Count} client(s) timed out loading '{sceneName}'.");

        gameplayInitialized = true;

        List<ulong> connectedClientIds = new List<ulong>(NetworkManager.Singleton.ConnectedClients.Keys);

        for (int i = 0; i < connectedClientIds.Count; i++)
            SpawnOrRepositionPlayer(connectedClientIds[i]);
    }

    public void CheckAndSpawnReadyPlayers()
    {
        if (NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsServer ||
            LobbyNetworkController.Instance == null ||
            (sceneData != null && sceneData.SceneType == SceneType.Gameplay))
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

        NetworkObject existingPlayer = client.PlayerObject;

        if (existingPlayer != null && existingPlayer.IsSpawned)
        {
            if (existingPlayer.gameObject.scene == gameObject.scene)
            {
                if (spawnedClients.Contains(clientId))
                    return;

                RepositionExistingPlayer(existingPlayer, spawnPoint, playerName);
                spawnedClients.Add(clientId);
                return;
            }

            Debug.Log($"[{nameof(PlayerSpawnManager)}] Despawning player of client {clientId} left over from scene '{existingPlayer.gameObject.scene.name}' before spawning in '{gameObject.scene.name}'.");
            existingPlayer.Despawn(true);
        }

        SpawnNewPlayer(clientId, characterId, playerName, spawnPoint);
    }

    private void RepositionExistingPlayer(NetworkObject playerObject, Transform spawnPoint, string playerName)
    {
        Debug.Log($"[{nameof(PlayerSpawnManager)}] Repositioning existing player of client {playerObject.OwnerClientId} to '{spawnPoint.name}' {spawnPoint.position} in scene '{gameObject.scene.name}'.");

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
        {
            Debug.LogError($"[{nameof(PlayerSpawnManager)}] No prefab configured for character {characterId}; client {clientId} was not spawned.");
            return;
        }

        GameObject playerInstance = Instantiate(prefabToSpawn, spawnPoint.position, spawnPoint.rotation);
        SceneManager.MoveGameObjectToScene(playerInstance, gameObject.scene);
        NetworkObject netObj = playerInstance.GetComponent<NetworkObject>();

        if (netObj == null)
        {
            Debug.LogError($"[{nameof(PlayerSpawnManager)}] Prefab '{prefabToSpawn.name}' has no NetworkObject; client {clientId} was not spawned.");
            Destroy(playerInstance);
            return;
        }

        if (playerInstance.TryGetComponent<PlayerNetworkController>(out PlayerNetworkController spawnPoseController))
            spawnPoseController.SetSpawnPoseServer(spawnPoint.position, spawnPoint.rotation);

        netObj.SpawnAsPlayerObject(clientId, true);
        Debug.Log($"[{nameof(PlayerSpawnManager)}] Spawned character {characterId} for client {clientId} at '{spawnPoint.name}' {spawnPoint.position} in scene '{gameObject.scene.name}'.");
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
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
    public bool IsLobbyScene => sceneData != null && sceneData.SceneType == SceneType.Lobby;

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

    private void HandleLoadEventCompleted(string sceneName, LoadSceneMode loadSceneMode, List<ulong> clientsCompleted, List<ulong> clientsTimedOut)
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
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || LobbyNetworkController.Instance == null || (sceneData != null && sceneData.SceneType == SceneType.Gameplay))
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
            return;

        if (!clientSpawnIndices.TryGetValue(clientId, out int spawnIndex))
        {
            spawnIndex = nextSpawnIndex % spawnPoints.Length;
            clientSpawnIndices[clientId] = spawnIndex;
            nextSpawnIndex++;
        }

        Transform spawnPoint = spawnPoints[spawnIndex];

        if (spawnPoint == null)
            return;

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

        SpawnNewPlayer(clientId, characterId, playerName, spawnPoint.position, spawnPoint.rotation, spawnPoint.name);
    }

    public void SwitchPlayerCharacterInLobby(ulong clientId, int newCharacterId, string playerName, Vector3 lastPosition = default, Quaternion lastRotation = default, bool hasClientTransform = false)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || !IsLobbyScene)
            return;

        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out NetworkClient client))
            return;

        NetworkObject existingPlayer = client.PlayerObject;
        Vector3 targetPos;
        Quaternion targetRot;

        if (hasClientTransform)
        {
            targetPos = lastPosition;
            targetRot = lastRotation;
        }
        else if (existingPlayer != null && existingPlayer.IsSpawned)
        {
            targetPos = existingPlayer.transform.position;
            targetRot = existingPlayer.transform.rotation;
        }
        else if (spawnPoints != null && spawnPoints.Length > 0)
        {
            int spawnIndex = clientSpawnIndices.TryGetValue(clientId, out int idx) ? idx : 0;
            Transform fallbackPoint = spawnPoints[spawnIndex % spawnPoints.Length];
            targetPos = fallbackPoint != null ? fallbackPoint.position : Vector3.zero;
            targetRot = fallbackPoint != null ? fallbackPoint.rotation : Quaternion.identity;
        }
        else
        {
            targetPos = Vector3.zero;
            targetRot = Quaternion.identity;
        }

        if (existingPlayer != null && existingPlayer.IsSpawned)
            existingPlayer.Despawn(true);

        if (string.IsNullOrEmpty(playerName))
            playerName = $"Player {clientId + 1}";

        SpawnNewPlayer(clientId, newCharacterId, playerName, targetPos, targetRot, "LobbySwitch");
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

    private void SpawnNewPlayer(ulong clientId, int characterId, string playerName, Vector3 spawnPosition, Quaternion spawnRotation, string spawnLabel = "Spawn")
    {
        GameObject prefabToSpawn = GetPrefabForCharacter(characterId);

        if (prefabToSpawn == null)
            return;

        GameObject playerInstance = Instantiate(prefabToSpawn, spawnPosition, spawnRotation);
        SceneManager.MoveGameObjectToScene(playerInstance, gameObject.scene);
        NetworkObject netObj = playerInstance.GetComponent<NetworkObject>();

        if (netObj == null)
        {
            Destroy(playerInstance);
            return;
        }

        if (playerInstance.TryGetComponent<PlayerNetworkController>(out PlayerNetworkController spawnPoseController))
            spawnPoseController.SetSpawnPoseServer(spawnPosition, spawnRotation);

        netObj.SpawnAsPlayerObject(clientId, true);
        spawnedClients.Add(clientId);

        if (AvailableCharacterManager.Instance != null)
            AvailableCharacterManager.Instance.RegisterCharacter(characterId, netObj);

        if (playerInstance.TryGetComponent<PlayerController>(out PlayerController playerController))
        {
            playerController.CharacterId = characterId;
            playerController.SetControllingClientServer(clientId);
            playerController.SetPlayerNameServer(playerName);
            playerController.Teleport(spawnPosition, spawnRotation);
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
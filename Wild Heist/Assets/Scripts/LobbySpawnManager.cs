using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

public class LobbySpawnManager : MonoBehaviour
{
    #region Data

    [Serializable]
    public struct CharacterPrefabEntry
    {
        public int characterId;
        public string characterName;
        public GameObject prefab;
    }

    #endregion
    #region Singleton & Settings

    public static LobbySpawnManager Instance { get; private set; }

    [Header("Character Prefabs")]
    [SerializeField] private CharacterPrefabEntry[] characterPrefabs;
    [SerializeField] private GameObject fallbackPlayerPrefab;

    [Header("Spawn Points")]
    [SerializeField] private Transform[] spawnPoints;

    private readonly Dictionary<ulong, int> clientSpawnIndices = new Dictionary<ulong, int>();
    private readonly HashSet<ulong> spawnedClients = new HashSet<ulong>();
    private int nextSpawnIndex = 0;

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
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            CheckAndSpawnReadyPlayers();
    }

    private void OnEnable()
    {
        if (LobbyNetworkController.Instance != null)
        {
            LobbyNetworkController.Instance.OnPlayerDataListChanged -= CheckAndSpawnReadyPlayers;
            LobbyNetworkController.Instance.OnPlayerDataListChanged += CheckAndSpawnReadyPlayers;
        }
    }

    private void OnDisable()
    {
        if (LobbyNetworkController.Instance != null)
            LobbyNetworkController.Instance.OnPlayerDataListChanged -= CheckAndSpawnReadyPlayers;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    #endregion
    #region Player Spawning

    public void CheckAndSpawnReadyPlayers()
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || LobbyNetworkController.Instance == null)
            return;

        foreach (var player in LobbyNetworkController.Instance.Players)
        {
            if (player.IsReady && player.HasEnteredHideout && !spawnedClients.Contains(player.ClientId))
                SpawnPlayerCharacter(player.ClientId, player.CharacterId, player.PlayerName.ToString());
        }
    }

    public void SpawnPlayerCharacter(ulong clientId, int characterId, string playerName)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            return;

        StartCoroutine(SpawnPlayerCoroutine(clientId, characterId, playerName));
    }

    private IEnumerator SpawnPlayerCoroutine(ulong clientId, int characterId, string playerName)
    {
        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out NetworkClient client))
            yield break;

        if (client.PlayerObject != null && client.PlayerObject.IsSpawned)
        {
            client.PlayerObject.Despawn(true);
            yield return null;
        }

        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogWarning("[LobbySpawnManager] No spawn points assigned!");
            yield break;
        }

        if (!clientSpawnIndices.TryGetValue(clientId, out int spawnIndex))
        {
            spawnIndex = nextSpawnIndex % spawnPoints.Length;
            clientSpawnIndices[clientId] = spawnIndex;
            nextSpawnIndex++;
        }

        Transform spawnPoint = spawnPoints[spawnIndex];
        if (spawnPoint == null)
            yield break;

        GameObject prefabToSpawn = GetPrefabForCharacter(characterId);
        if (prefabToSpawn == null)
            yield break;

        GameObject playerInstance = Instantiate(prefabToSpawn, spawnPoint.position, spawnPoint.rotation);
        NetworkObject netObj = playerInstance.GetComponent<NetworkObject>();

        if (netObj == null)
        {
            Destroy(playerInstance);
            yield break;
        }

        netObj.SpawnAsPlayerObject(clientId, true);
        spawnedClients.Add(clientId);

        if (playerInstance.TryGetComponent<PlayerController>(out var playerController))
        {
            playerController.SetPlayerNameServer(playerName);
            playerController.TeleportClientRpc(spawnPoint.position, spawnPoint.rotation);
        }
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

        if (fallbackPlayerPrefab != null)
            return fallbackPlayerPrefab;

        if (characterPrefabs != null && characterPrefabs.Length > 0 && characterPrefabs[0].prefab != null)
            return characterPrefabs[0].prefab;

        return null;
    }

    #endregion
}
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

public class LobbySpawnManager : MonoBehaviour
{
    #region Singleton & Lifecycle
    public static LobbySpawnManager Instance { get; private set; }

    [SerializeField] private Transform[] spawnPoints;

    private readonly Dictionary<ulong, int> clientSpawnIndices = new Dictionary<ulong, int>();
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
        if (NetworkManager.Singleton == null)
            return;

        NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;

        if (NetworkManager.Singleton.IsServer)
        {
            foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
            {
                PositionPlayer(clientId);
            }
        }
    }

    private void OnDestroy()
    {
        if (NetworkManager.Singleton != null)
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
    }
    
    #endregion
    #region Network Events

    private void OnClientConnected(ulong clientId)
    {
        Debug.Log($"Player conectado! ClientID: {clientId}");
        if (NetworkManager.Singleton == null)
            return;

        if (!NetworkManager.Singleton.IsServer)
            return;

        StartCoroutine(WaitAndPositionPlayerCoroutine(clientId));
    }

    #endregion
    #region Player Spawning

    public void PositionPlayer(ulong clientId)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            return;

        StartCoroutine(WaitAndPositionPlayerCoroutine(clientId));
    }

    private IEnumerator WaitAndPositionPlayerCoroutine(ulong clientId)
    {
        float timeout = 5f;
        float elapsed = 0f;

        NetworkClient client = null;
        while (elapsed < timeout)
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out client))
            {
                if (client != null && client.PlayerObject != null && client.PlayerObject.IsSpawned)
                    break;
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        if (client == null || client.PlayerObject == null)
            yield break;

        NetworkObject playerObject = client.PlayerObject;
        if (spawnPoints == null || spawnPoints.Length == 0)
            yield break;

        if (!clientSpawnIndices.TryGetValue(clientId, out int spawnIndex))
        {
            spawnIndex = nextSpawnIndex % spawnPoints.Length;
            clientSpawnIndices[clientId] = spawnIndex;
            nextSpawnIndex++;
        }

        Transform spawnPoint = spawnPoints[spawnIndex];

        if (spawnPoint == null)
            yield break;

        ApplySpawnTransform(playerObject, spawnPoint);

        yield return null;
        if (playerObject != null)
            ApplySpawnTransform(playerObject, spawnPoint);

        Debug.Log($"Player spawnado! {spawnPoint.name} (Índice: {spawnIndex}, Pos: {spawnPoint.position})");
    }

    private void ApplySpawnTransform(NetworkObject playerObject, Transform spawnPoint)
    {
        if (playerObject.TryGetComponent<PlayerController>(out var playerController))
            playerController.TeleportClientRpc(spawnPoint.position, spawnPoint.rotation);

        if (playerObject.TryGetComponent<NetworkTransform>(out var netTransform))
        {
            if (netTransform.CanCommitToTransform)
                netTransform.Teleport(spawnPoint.position, spawnPoint.rotation, playerObject.transform.localScale);

            else
                playerObject.transform.SetPositionAndRotation(spawnPoint.position, spawnPoint.rotation);
        }
        else
            playerObject.transform.SetPositionAndRotation(spawnPoint.position, spawnPoint.rotation);
    }

    #endregion
}
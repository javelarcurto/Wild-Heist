using Unity.Netcode;
using UnityEngine;

public class LootSpawnPoint : MonoBehaviour
{
    #region Settings & References

    [Header("Loot Settings")]
    [SerializeField] private LootTableData lootTable;
    [SerializeField, Range(0f, 1f)] private float spawnProbability = 1.0f;
    [SerializeField] private bool spawnOnStart = true;

    private bool hasSpawned = false;
    private GameObject spawnedInstance;

    public bool HasSpawned => hasSpawned;
    public GameObject SpawnedInstance => spawnedInstance;

    #endregion
    #region Lifecycle

    private void Start()
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            return;

        if (spawnOnStart && !hasSpawned)
            SpawnLootServer();
    }

    #endregion
    #region Server Spawning

    public TreasureItem SpawnLootServer()
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || hasSpawned)
            return null;

        hasSpawned = true;

        if (Random.value > spawnProbability)
            return null;

        TreasureItemData dataToSpawn = null;
        if (lootTable != null)
            dataToSpawn = lootTable.GetRandomItem();

        if (dataToSpawn == null || dataToSpawn.ItemPrefab == null)
            return null;

        spawnedInstance = Instantiate(dataToSpawn.ItemPrefab, transform.position, transform.rotation);

        if (spawnedInstance.TryGetComponent<NetworkObject>(out var netObj))
            netObj.Spawn(true);

        if (spawnedInstance.TryGetComponent<TreasureItem>(out var treasureItem))
        {
            treasureItem.InitializeServer(dataToSpawn);
            return treasureItem;
        }

        return null;
    }

    #endregion
}
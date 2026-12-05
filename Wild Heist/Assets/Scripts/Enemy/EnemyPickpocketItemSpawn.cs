using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(EnemyPickpocketTarget))]
public class EnemyPickpocketItemSpawn : NetworkBehaviour
{
    [Header("Pickpocket Item Spawn")]
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private EnemyPickpocketTarget pickpocketTarget;

    private readonly NetworkVariable<bool> isVisualSpawned = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private GameObject cachedVisualPrefab;
    private GameObject spawnedVisualInstance;

    private void Awake()
    {
        ResolveTargetAndTemplate();
    }

    private void Start()
    {
        if (IsSpawned)
            SyncVisualInstance();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (pickpocketTarget == null)
            pickpocketTarget = GetComponent<EnemyPickpocketTarget>();
    }
#endif

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        ResolveTargetAndTemplate();

        isVisualSpawned.OnValueChanged += HandleVisualSpawnedChanged;
        if (pickpocketTarget != null)
            pickpocketTarget.OnStolenStateChanged += HandleTargetStolenChanged;

        EvaluateServerSpawnState();
        SyncVisualInstance();
    }

    protected override void OnNetworkPostSpawn()
    {
        base.OnNetworkPostSpawn();
        ResolveTargetAndTemplate();
        EvaluateServerSpawnState();
        SyncVisualInstance();
    }

    public override void OnNetworkDespawn()
    {
        isVisualSpawned.OnValueChanged -= HandleVisualSpawnedChanged;

        if (pickpocketTarget != null)
            pickpocketTarget.OnStolenStateChanged -= HandleTargetStolenChanged;

        DestroyVisualInstance();
        base.OnNetworkDespawn();
    }

    public override void OnDestroy()
    {
        DestroyVisualInstance();
        base.OnDestroy();
    }

    private void ResolveTargetAndTemplate()
    {
        if (pickpocketTarget == null)
            pickpocketTarget = GetComponent<EnemyPickpocketTarget>();

        if (cachedVisualPrefab == null && pickpocketTarget != null)
        {
            GameObject candidate = pickpocketTarget.ItemVisualObject;
            if (candidate != null && candidate != spawnedVisualInstance)
                cachedVisualPrefab = candidate;
        }
    }

    private void EvaluateServerSpawnState()
    {
        if (!IsServer || !IsSpawned)
            return;

        bool shouldSpawn = cachedVisualPrefab != null && spawnPoint != null && pickpocketTarget != null && pickpocketTarget.HasStealableItem && !pickpocketTarget.IsStolen;

        if (isVisualSpawned.Value != shouldSpawn)
            isVisualSpawned.Value = shouldSpawn;
    }

    private void HandleVisualSpawnedChanged(bool previous, bool current)
    {
        SyncVisualInstance();
    }

    private void HandleTargetStolenChanged(bool stolen)
    {
        if (IsServer && stolen && isVisualSpawned.Value)
            isVisualSpawned.Value = false;

        SyncVisualInstance();
    }

    private void SyncVisualInstance()
    {
        if (!IsSpawned)
            return;

        ResolveTargetAndTemplate();

        if (!isVisualSpawned.Value || cachedVisualPrefab == null || spawnPoint == null || pickpocketTarget == null || !pickpocketTarget.HasStealableItem || pickpocketTarget.IsStolen)
        {
            DestroyVisualInstance();
            return;
        }

        if (spawnedVisualInstance != null)
            return;

        spawnedVisualInstance = Instantiate(cachedVisualPrefab, spawnPoint);
        spawnedVisualInstance.transform.localPosition = Vector3.zero;
        spawnedVisualInstance.transform.localRotation = Quaternion.identity;
        spawnedVisualInstance.transform.localScale = cachedVisualPrefab.transform.localScale;
        spawnedVisualInstance.SetActive(true);

        SanitizeVisualInstance(spawnedVisualInstance);
        pickpocketTarget.SetItemVisualObject(spawnedVisualInstance);
    }

    private void DestroyVisualInstance()
    {
        if (spawnedVisualInstance != null)
        {
            Destroy(spawnedVisualInstance);
            spawnedVisualInstance = null;
        }

        if (pickpocketTarget != null && cachedVisualPrefab != null)
            pickpocketTarget.SetItemVisualObject(cachedVisualPrefab);
    }

    private static void SanitizeVisualInstance(GameObject instance)
    {
        Collider[] colliders = instance.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
            colliders[i].enabled = false;

        Rigidbody[] rigidbodies = instance.GetComponentsInChildren<Rigidbody>(true);
        for (int i = 0; i < rigidbodies.Length; i++)
        {
            rigidbodies[i].isKinematic = true;
            rigidbodies[i].detectCollisions = false;
        }

        MonoBehaviour[] behaviours = instance.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] != null)
                behaviours[i].enabled = false;
        }
    }
}
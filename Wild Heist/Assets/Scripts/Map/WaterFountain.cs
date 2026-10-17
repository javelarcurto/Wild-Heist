using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(Collider))]
public class WaterFountain : NetworkBehaviour, IInteractable
{
    #region Settings & References

    [Header("Interaction Settings")]
    [SerializeField] private string promptMessage = "";
    [SerializeField] private float maxInteractionDistance = 5f;
    [SerializeField] private bool isInteractable = true;

    [Header("Water Area Spawn Settings")]
    [SerializeField] private GameObject waterAreaPrefab;
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private Vector3 spawnPositionOffset = new Vector3(0f, 0f, 1.5f);
    [SerializeField] private Vector3 spawnRotationEuler = Vector3.zero;

    [Header("Timing Settings")]
    [SerializeField] private float activeDuration = 5f;
    [SerializeField] private float cooldownDuration = 0f;
    [SerializeField] private bool canBeReactivated = true;

    [Header("Events")]
    [SerializeField] private UnityEvent onWaterActivated;
    [SerializeField] private UnityEvent onWaterExpired;

    private readonly NetworkVariable<bool> isTrapActive = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private bool isLocalRunning;
    private bool isInCooldown;
    private GameObject spawnedAreaInstance;
    private GameObject clientVisualInstance;
    private Coroutine activeRoutine;

    public string PromptMessage
    {
        get => promptMessage;
        set => promptMessage = value;
    }

    public bool IsInteractable
    {
        get => isInteractable;
        set => isInteractable = value;
    }

    public bool IsActive => (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) ? isTrapActive.Value : isLocalRunning;
    public bool IsInCooldown => isInCooldown;
    public float ActiveDuration => activeDuration;

    private bool PrefabHasNetworkObject => waterAreaPrefab != null && waterAreaPrefab.GetComponent<NetworkObject>() != null;

    #endregion
    #region Network Lifecycle

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        isTrapActive.OnValueChanged += HandleTrapStateChanged;

        if (!IsServer && isTrapActive.Value)
            SpawnClientVisual();
    }

    public override void OnNetworkDespawn()
    {
        isTrapActive.OnValueChanged -= HandleTrapStateChanged;
        CleanUpInstances();
        base.OnNetworkDespawn();
    }

    private void OnDisable()
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            CleanUpInstances();
    }

    private void HandleTrapStateChanged(bool previousValue, bool newValue)
    {
        if (newValue)
        {
            onWaterActivated?.Invoke();
            if (!IsServer)
                SpawnClientVisual();
        }
        else
        {
            onWaterExpired?.Invoke();
            if (!IsServer)
                DestroyClientVisual();
        }
    }

    #endregion
    #region Interactable

    public string GetInteractionPrompt()
    {
        return promptMessage;
    }

    public bool CanInteract(GameObject interactor)
    {
        if (!isInteractable || !enabled || !gameObject.activeInHierarchy)
            return false;

        if (IsActive || isInCooldown)
            return false;

        return true;
    }

    public void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
            return;

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
        {
            StartCoroutine(OfflineTrapRoutine());
            return;
        }

        if (IsServer)
            ActivateTrapServer();
        else
            RequestActivateTrapServerRpc();
    }

    #endregion
    #region Server Execution

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestActivateTrapServerRpc(RpcParams rpcParams = default)
    {
        ulong senderId = rpcParams.Receive.SenderClientId;

        if (!CanActivateServer(senderId))
            return;

        ActivateTrapServer();
    }

    private bool CanActivateServer(ulong senderClientId)
    {
        if (!isInteractable || !enabled || !gameObject.activeInHierarchy)
            return false;

        if (isTrapActive.Value || isInCooldown)
            return false;

        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.ConnectedClients.TryGetValue(senderClientId, out var client) &&
            client.PlayerObject != null)
        {
            float dist = Vector3.Distance(client.PlayerObject.transform.position, transform.position);
            if (dist > maxInteractionDistance + 2f)
                return false;
        }

        return true;
    }

    private void ActivateTrapServer()
    {
        if (isTrapActive.Value || isInCooldown)
            return;

        isTrapActive.Value = true;
        onWaterActivated?.Invoke();

        Vector3 spawnPos = GetSpawnPosition();
        Quaternion spawnRot = GetSpawnRotation();

        if (waterAreaPrefab != null)
        {
            spawnedAreaInstance = Instantiate(waterAreaPrefab, spawnPos, spawnRot);

            if (spawnedAreaInstance.TryGetComponent<NetworkObject>(out var netObj))
                netObj.Spawn(true);
        }

        if (activeRoutine != null)
            StopCoroutine(activeRoutine);

        activeRoutine = StartCoroutine(ServerTrapRoutine());
    }

    private IEnumerator ServerTrapRoutine()
    {
        yield return new WaitForSeconds(activeDuration);

        if (spawnedAreaInstance != null)
        {
            if (spawnedAreaInstance.TryGetComponent<NetworkObject>(out var netObj) && netObj.IsSpawned)
                netObj.Despawn(true);
            else
                Destroy(spawnedAreaInstance);
            
            spawnedAreaInstance = null;
        }

        isTrapActive.Value = false;
        onWaterExpired?.Invoke();

        if (cooldownDuration > 0f)
        {
            isInCooldown = true;
            yield return new WaitForSeconds(cooldownDuration);
            isInCooldown = false;
        }

        if (!canBeReactivated)
            isInteractable = false;

        activeRoutine = null;
    }

    #endregion
    #region Client & Visuals

    private void SpawnClientVisual()
    {
        if (PrefabHasNetworkObject) return;
        if (clientVisualInstance != null) return;

        if (waterAreaPrefab != null)
        {
            clientVisualInstance = Instantiate(waterAreaPrefab, GetSpawnPosition(), GetSpawnRotation());
            Collider[] colliders = clientVisualInstance.GetComponentsInChildren<Collider>();

            for (int i = 0; i < colliders.Length; i++)
                colliders[i].enabled = false;
        }
    }

    private void DestroyClientVisual()
    {
        if (clientVisualInstance != null)
        {
            Destroy(clientVisualInstance);
            clientVisualInstance = null;
        }
    }

    private IEnumerator OfflineTrapRoutine()
    {
        isLocalRunning = true;
        onWaterActivated?.Invoke();

        if (waterAreaPrefab != null)
            spawnedAreaInstance = Instantiate(waterAreaPrefab, GetSpawnPosition(), GetSpawnRotation());

        yield return new WaitForSeconds(activeDuration);

        if (spawnedAreaInstance != null)
        {
            Destroy(spawnedAreaInstance);
            spawnedAreaInstance = null;
        }

        isLocalRunning = false;
        onWaterExpired?.Invoke();

        if (cooldownDuration > 0f)
        {
            isInCooldown = true;
            yield return new WaitForSeconds(cooldownDuration);
            isInCooldown = false;
        }

        if (!canBeReactivated)
            isInteractable = false;
    }

    private void CleanUpInstances()
    {
        if (activeRoutine != null)
        {
            StopCoroutine(activeRoutine);
            activeRoutine = null;
        }

        if (spawnedAreaInstance != null)
        {
            if (spawnedAreaInstance.TryGetComponent<NetworkObject>(out var netObj) && netObj.IsSpawned)
                netObj.Despawn(true);
            else
                Destroy(spawnedAreaInstance);

            spawnedAreaInstance = null;
        }

        DestroyClientVisual();
        isLocalRunning = false;
        isInCooldown = false;
    }

    #endregion
    #region Position & Gizmos

    public Vector3 GetSpawnPosition()
    {
        if (spawnPoint != null)
            return spawnPoint.TransformPoint(spawnPositionOffset);

        return transform.TransformPoint(spawnPositionOffset);
    }

    public Quaternion GetSpawnRotation()
    {
        Quaternion baseRotation = spawnPoint != null ? spawnPoint.rotation : transform.rotation;
        return baseRotation * Quaternion.Euler(spawnRotationEuler);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Vector3 pos = GetSpawnPosition();
        Quaternion rot = GetSpawnRotation();

        Gizmos.color = new Color(0.15f, 0.65f, 1f, 0.5f);
        Matrix4x4 old = Gizmos.matrix;
        Gizmos.matrix = Matrix4x4.TRS(pos, rot, Vector3.one);
        Gizmos.DrawCube(Vector3.zero, new Vector3(2f, 0.1f, 2f));
        Gizmos.color = new Color(0.1f, 0.45f, 0.9f, 0.9f);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(2f, 0.1f, 2f));
        Gizmos.matrix = old;

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(transform.position, pos);
    }
#endif

    #endregion
}
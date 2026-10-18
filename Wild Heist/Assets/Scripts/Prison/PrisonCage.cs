using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Server: jaula spawnada no catch. Hold de interação libera o preso; minigame de timing entra no lugar do hold depois.</summary>
public class PrisonCage : NetworkBehaviour, IHoldInteractable
{
    [Header("Hold Settings")]
    [SerializeField] private float holdDuration = 3f;
    [SerializeField] private string promptMessage = "Free";
    [SerializeField] private bool isInteractable = true;

    [Header("Server Validation")]
    [SerializeField] private float maxReleaseDistance = 4f;

    [Header("Pin")]
    [SerializeField, Min(0.05f)] private float resnapDistance = 0.35f;

    private NetworkObject prisonerObject;
    private Enemy assignedGuard;
    private PatrolPath patrolPath;
    private bool isReleased;

    public float HoldDuration => holdDuration;
    public PatrolPath PatrolPath => patrolPath;
    public Enemy AssignedGuard => assignedGuard;
    public NetworkObject PrisonerObject => prisonerObject;

    public bool IsInteractable
    {
        get => isInteractable;
        set => isInteractable = value;
    }

    public void InitializeServer(NetworkObject prisoner, Enemy guard)
    {
        if (!IsServer)
            return;

        prisonerObject = prisoner;
        assignedGuard = guard;
        isReleased = false;
    }

    /// <summary>Server: teleporta o preso para o centro da jaula.</summary>
    public void PinPrisonerServer()
    {
        if (!IsServer || prisonerObject == null || !prisonerObject.IsSpawned)
            return;

        Vector3 pinPosition = ResolvePinPosition();

        if (prisonerObject.TryGetComponent(out PlayerController prisonerController))
            prisonerController.Teleport(pinPosition, prisonerObject.transform.rotation);
        else
            prisonerObject.transform.position = pinPosition;
    }

    public void AssignGuard(Enemy guard)
    {
        if (!IsServer)
            return;

        assignedGuard = guard;
    }

    public void DetachGuard()
    {
        if (!IsServer)
            return;

        assignedGuard = null;
    }

    private void Update()
    {
        if (!IsServer || isReleased || prisonerObject == null || !prisonerObject.IsSpawned)
            return;

        Vector3 pinPosition = ResolvePinPosition();
        Vector3 delta = prisonerObject.transform.position - pinPosition;
        delta.y = 0f;
        if (delta.sqrMagnitude <= resnapDistance * resnapDistance)
            return;

        PinPrisonerServer();
    }

    private Vector3 ResolvePinPosition()
    {
        Vector3 pinPosition = transform.position;
        if (prisonerObject != null)
            pinPosition.y = prisonerObject.transform.position.y;
        return pinPosition;
    }

    public bool TryBuildPatrolPath(float radius, float sampleRadius)
    {
        if (!IsServer)
            return false;

        ClearPatrolPath();

        Vector3 center = transform.position;
        Vector3[] offsets =
        {
            new Vector3(radius, 0f, 0f),
            new Vector3(0f, 0f, radius),
            new Vector3(-radius, 0f, 0f),
            new Vector3(0f, 0f, -radius)
        };

        Vector3[] sampled = new Vector3[offsets.Length];
        for (int i = 0; i < offsets.Length; i++)
        {
            if (!NavMesh.SamplePosition(center + offsets[i], out NavMeshHit hit, sampleRadius, NavMesh.AllAreas))
            {
                Debug.LogError($"[{nameof(PrisonCage)}] '{name}' failed NavMesh sample for post waypoint {i} near {center + offsets[i]}.");
                return false;
            }

            sampled[i] = hit.position;
        }

        GameObject pathRoot = new GameObject("CagePatrolPath");
        pathRoot.transform.SetParent(transform, false);
        pathRoot.transform.localPosition = Vector3.zero;

        for (int i = 0; i < sampled.Length; i++)
        {
            GameObject waypoint = new GameObject($"Waypoint_{i}");
            waypoint.transform.SetParent(pathRoot.transform, true);
            waypoint.transform.position = sampled[i];
        }

        patrolPath = pathRoot.AddComponent<PatrolPath>();
        patrolPath.CollectChildWaypoints();
        return true;
    }

    public string GetInteractionPrompt()
    {
        return promptMessage;
    }

    public bool CanInteract(GameObject interactor)
    {
        if (!isInteractable || !enabled || !gameObject.activeInHierarchy || isReleased)
            return false;

        if (interactor == null || !interactor.TryGetComponent(out PlayerController interactorController))
            return false;

        if (interactorController.IsImprisoned)
            return false;

        if (prisonerObject != null && interactor.TryGetComponent(out NetworkObject interactorNet) &&
            interactorNet.NetworkObjectId == prisonerObject.NetworkObjectId)
            return false;

        return true;
    }

    public void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
            return;

        if (!interactor.TryGetComponent(out NetworkObject interactorNetObj))
        {
            Debug.LogError($"[{nameof(PrisonCage)}] '{name}': interactor '{interactor.name}' has no {nameof(NetworkObject)}.");
            return;
        }

        RequestReleaseRpc(interactorNetObj);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestReleaseRpc(NetworkObjectReference interactorRef, RpcParams rpcParams = default)
    {
        if (isReleased)
            return;

        if (!interactorRef.TryGet(out NetworkObject interactorNetObj))
            return;

        GameObject interactor = interactorNetObj.gameObject;
        if (!IsValidReleaser(interactor, rpcParams.Receive.SenderClientId))
            return;

        ReleaseServer();
    }

    /// <summary>Server: libera o preso, devolve o guarda à rota original e despawna a jaula.</summary>
    public void ReleaseServer()
    {
        if (!IsServer || isReleased)
            return;

        isReleased = true;
        isInteractable = false;

        if (prisonerObject != null && prisonerObject.TryGetComponent(out PlayerController prisonerController))
            prisonerController.SetImprisonedServer(false);

        Enemy guard = assignedGuard;
        assignedGuard = null;
        prisonerObject = null;

        if (guard != null)
            guard.ReturnFromPrisonPost(this);

        ClearPatrolPath();

        if (NetworkObject != null && NetworkObject.IsSpawned)
            NetworkObject.Despawn(true);
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && !isReleased && assignedGuard != null)
        {
            Enemy guard = assignedGuard;
            assignedGuard = null;
            guard.ReturnFromPrisonPost(this);
        }

        ClearPatrolPath();
        base.OnNetworkDespawn();
    }

    private bool IsValidReleaser(GameObject interactor, ulong senderClientId)
    {
        if (!CanInteract(interactor))
            return false;

        if (!interactor.TryGetComponent(out PlayerNetworkController networkController) ||
            networkController.ControllingClientId != senderClientId)
            return false;

        return Vector3.Distance(interactor.transform.position, transform.position) <= maxReleaseDistance;
    }

    private void ClearPatrolPath()
    {
        if (patrolPath != null)
        {
            Destroy(patrolPath.gameObject);
            patrolPath = null;
        }
    }
}

using Unity.Netcode;
using UnityEngine;

public class Hackable : NetworkBehaviour, IHoldInteractable
{
    #region Settings & References

    [Header("Hold Settings")]
    [SerializeField] private float holdDuration = 3f;
    [SerializeField] private string promptMessage = "Hack";
    [SerializeField] private bool isInteractable = true;

    [Header("Target")]
    [Tooltip("Object with an IHackTarget component (e.g. DigitalPanel, EnemyHackTarget). Empty = IHackTarget on this GameObject.")]
    [SerializeField] private Component hackTarget;

    [Header("Server Validation")]
    [SerializeField] private float maxHackDistance = 6f;

    private IHackTarget target;

    public float HoldDuration => holdDuration;

    public bool IsInteractable
    {
        get => isInteractable;
        set => isInteractable = value;
    }

    #endregion
    #region Lifecycle

    private void Awake()
    {
        target = ResolveTarget(hackTarget != null ? hackTarget : this);

        if (target == null)
        {
            string owner = hackTarget != null ? hackTarget.gameObject.name : name;
            Debug.LogError($"[{nameof(Hackable)}] '{name}': '{owner}' has no {nameof(IHackTarget)} component (DigitalPanel, EnemyHackTarget, DoorHackTarget).");
        }
    }

    private void OnValidate()
    {
        if (hackTarget == null || hackTarget is IHackTarget)
            return;

        if (hackTarget.GetComponent<IHackTarget>() is Component resolved)
            hackTarget = resolved;
    }

    private static IHackTarget ResolveTarget(Component source)
    {
        if (source is IHackTarget direct)
            return direct;

        return source.GetComponent<IHackTarget>();
    }

    #endregion
    #region IHoldInteractable

    public string GetInteractionPrompt()
    {
        return promptMessage;
    }

    public bool CanInteract(GameObject interactor)
    {
        if (!isInteractable || !enabled || !gameObject.activeInHierarchy)
            return false;

        if (target == null || !target.CanReceiveHack)
            return false;

        return PlayerHacker.IsHacker(interactor);
    }

    public void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
            return;

        if (!interactor.TryGetComponent<NetworkObject>(out NetworkObject interactorNetObj))
        {
            Debug.LogError($"[{nameof(Hackable)}] '{name}': interactor '{interactor.name}' has no {nameof(NetworkObject)}.");
            return;
        }

        RequestHackRpc(interactorNetObj);
    }

    #endregion
    #region Server

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestHackRpc(NetworkObjectReference interactorRef, RpcParams rpcParams = default)
    {
        if (!interactorRef.TryGet(out NetworkObject interactorNetObj))
            return;

        GameObject hacker = interactorNetObj.gameObject;
        if (!IsValidHacker(hacker, rpcParams.Receive.SenderClientId))
            return;

        if (target == null || !target.CanReceiveHack)
            return;

        target.ApplyHack(hacker);
    }

    private bool IsValidHacker(GameObject hacker, ulong senderClientId)
    {
        if (!PlayerHacker.IsHacker(hacker))
            return false;

        if (!hacker.TryGetComponent<PlayerNetworkController>(out PlayerNetworkController networkController) ||
            networkController.ControllingClientId != senderClientId)
            return false;

        return Vector3.Distance(hacker.transform.position, transform.position) <= maxHackDistance;
    }

    #endregion
}

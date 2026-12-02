using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
[RequireComponent(typeof(NetworkObject))]
public class Trapdoor : NetworkBehaviour
{
    private readonly NetworkVariable<bool> isOpen = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    [SerializeField] Vector3 openAngle;
    private Interactable interactable;
    private Rigidbody rb;

    public bool IsOpen => isOpen.Value;

    private void Awake()
    {
        interactable = GetComponent<Interactable>();
        rb = GetComponent<Rigidbody>();

        if (rb != null)
        {
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.interpolation = RigidbodyInterpolation.None;
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (interactable != null)
            interactable.OnInteracted.AddListener(AttemptOpenDoor);

        isOpen.OnValueChanged += HandleOpenStateChanged;
        ApplyOpenState(isOpen.Value);
    }

    public override void OnNetworkDespawn()
    {
        if (interactable != null)
            interactable.OnInteracted.RemoveListener(AttemptOpenDoor);

        isOpen.OnValueChanged -= HandleOpenStateChanged;
        base.OnNetworkDespawn();
    }

    private void HandleOpenStateChanged(bool previousValue, bool newValue)
    {
        Debug.Log("Attempt Open");
        ApplyOpenState(newValue);
    }

    private void ApplyOpenState(bool opened)
    {
        Debug.Log(opened);
        if (interactable != null)
            interactable.IsInteractable = !opened;

        if (opened)
        {
            LeanTween.rotate(gameObject, openAngle, 1f);
        }
    }

    private float lastColLogTime;

    private void OnCollisionStay(Collision collision)
    {
        if (IsServer && Time.time > lastColLogTime + 0.2f)
            lastColLogTime = Time.time;
    }

    public void AttemptOpenDoor(GameObject interactor)
    {
        if (isOpen.Value)
            return;

        if (IsServer)
            OpenTrapdoor();
        else
            RequestTransitionServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestTransitionServerRpc(RpcParams rpcParams = default)
    {
        if (isOpen.Value)
            return;

        OpenTrapdoor();
    }

    public void OpenTrapdoor()
    {
        if (!IsServer)
            return;

        isOpen.Value = true;
        //TODO add click sound
    }
}

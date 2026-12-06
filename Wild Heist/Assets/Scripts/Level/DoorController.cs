using UnityEngine;
using Unity.Netcode;
using UnityEngine.AI;

[RequireComponent(typeof(NetworkObject))]
public class DoorController : NetworkBehaviour
{
    private readonly NetworkVariable<bool> isLocked = new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    [SerializeField] NavMeshObstacle navObstacle;
    private string unlockSoundName = "DoorUnlock";
    private HoldInteractable holdInteractable;
    private Rigidbody rb;
    private NetworkAudioEmitter networkAudioEmitter;

    public bool IsLocked => isLocked.Value;

    private void Awake()
    {
        holdInteractable = GetComponent<HoldInteractable>();
        rb = GetComponent<Rigidbody>();
        networkAudioEmitter = GetComponent<NetworkAudioEmitter>();

        if (rb != null)
        {
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.interpolation = RigidbodyInterpolation.None;
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (holdInteractable != null)
            holdInteractable.OnHoldCompleted.AddListener(AttemptOpenDoor);

        isLocked.OnValueChanged += HandleLockStateChanged;
        ApplyDoorLockState(isLocked.Value);
    }

    public override void OnNetworkDespawn()
    {
        if (holdInteractable != null)
            holdInteractable.OnHoldCompleted.RemoveListener(AttemptOpenDoor);

        isLocked.OnValueChanged -= HandleLockStateChanged;
        base.OnNetworkDespawn();
    }

    private void HandleLockStateChanged(bool previousValue, bool newValue)
    {
        ApplyDoorLockState(newValue);
    }

    private void ApplyDoorLockState(bool locked)
    {
        if (holdInteractable != null)
            holdInteractable.IsInteractable = locked;

        if (rb != null)
        {
            rb.detectCollisions = true;

            if (IsServer)
                rb.isKinematic = locked;
        }

        if (navObstacle != null)
            navObstacle.enabled = locked;
    }

    private float lastColLogTime;

    private void OnCollisionStay(Collision collision)
    {
        if (IsServer && Time.time > lastColLogTime + 0.2f)
            lastColLogTime = Time.time;
    }

    public void AttemptOpenDoor(GameObject interactor)
    {
        if (!isLocked.Value)
            return;

        if (IsServer)
            Unlock();
        else
            RequestTransitionServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestTransitionServerRpc(RpcParams rpcParams = default)
    {
        if (!isLocked.Value)
            return;

        Unlock();
    }

    public void Unlock()
    {
        if (!IsServer || !isLocked.Value)
            return;

        isLocked.Value = false;

        if (!string.IsNullOrEmpty(unlockSoundName))
        {
            if (networkAudioEmitter != null)
                networkAudioEmitter.PlaySharedSoundServer(unlockSoundName, transform.position, true, 1f, 1f);
            
            else if (NetworkAudio.Instance != null)
                NetworkAudio.Instance.Play3DSoundAtPositionServer(unlockSoundName, transform.position, 1f, 1f);
        }
    }
}
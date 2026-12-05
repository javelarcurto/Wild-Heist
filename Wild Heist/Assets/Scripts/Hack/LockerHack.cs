using Unity.Netcode;
using UnityEngine;
using UnityEngine.ProBuilder.Shapes;

public class LockerHack : NetworkBehaviour, IHackTarget
{
    private readonly NetworkVariable<bool> isOpen = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    [SerializeField] Vector3 openAngle;
    [SerializeField] GameObject hinge;
    public bool CanReceiveHack => !isOpen.Value;

    public bool IsOpen => isOpen.Value;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();


        isOpen.OnValueChanged += HandleOpenStateChanged;
        ApplyOpenState(isOpen.Value);
    }

    public override void OnNetworkDespawn()
    {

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

        if (opened)
        {
            LeanTween.rotate(hinge, openAngle, 1f);
        }
    }

    private float lastColLogTime;

    private void OnCollisionStay(Collision collision)
    {
        if (IsServer && Time.time > lastColLogTime + 0.2f)
            lastColLogTime = Time.time;
    }

    public void ApplyHack(GameObject interactor)
    {
        if (!CanReceiveHack)
            return;

        if (IsServer)
            OpenLocker();
        else
            RequestTransitionServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestTransitionServerRpc(RpcParams rpcParams = default)
    {
        if (isOpen.Value)
            return;

        OpenLocker();
    }

    public void OpenLocker()
    {
        if (!IsServer)
            return;

        isOpen.Value = true;
        //TODO add click sound
    }
}

using Unity.Netcode;
using Unity.VisualScripting.Antlr3.Runtime;
using UnityEngine;

public class RopeTrigger : NetworkBehaviour
{
    private NetworkVariable<bool> isThrown = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    [SerializeField] GameObject rope;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        ApplyThrowState(isThrown.Value);
        isThrown.OnValueChanged += HandleStateChanged;
    }
    private void HandleStateChanged(bool previousValue, bool newValue)
    {
        Debug.Log("Attempt Open");
        ApplyThrowState(newValue);
    }

    private void OnTriggerEnter(Collider other)
    {
        Debug.Log("Try find rope");
        if (other.TryGetComponent<Rope>(out Rope rope))
        {
            rope.ToggleDrop(true, this);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.TryGetComponent<Rope>(out Rope rope))
        {
            rope.ToggleDrop(false, null);
        }
    }

    public void ThrowRope()
    {
        if (isThrown.Value)
            return;

        if (IsServer)
            isThrown.Value = true;
        else
            RequestTransitionServerRpc();
    }
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestTransitionServerRpc(RpcParams rpcParams = default)
    {
        if (isThrown.Value)
            return;

        isThrown.Value = true;
    }

    private void ApplyThrowState(bool thrown)
    {
        rope.SetActive(thrown);
    }
}

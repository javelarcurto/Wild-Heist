using Unity.Netcode;
using UnityEngine;

/// <summary>Hold-to-trigger on an <see cref="AlarmPoint"/>; any player can raise the alarm (server).</summary>
[RequireComponent(typeof(AlarmPoint))]
public class AlarmPointPlayerInteract : NetworkBehaviour, IHoldInteractable
{
    [SerializeField] private AlarmPoint alarmPoint;
    [SerializeField] private string promptMessage = "Pull alarm";
    [SerializeField, Min(1f)] private float holdTimeMultiplier = 3f;
    [SerializeField, Min(0.5f)] private float maxActivationDistance = 4f;

    private void Awake()
    {
        if (alarmPoint == null)
            alarmPoint = GetComponent<AlarmPoint>();

        if (alarmPoint == null)
            Debug.LogError($"[{nameof(AlarmPointPlayerInteract)}] '{name}' has no {nameof(AlarmPoint)}.");
    }

    public float HoldDuration =>
        alarmPoint != null
            ? Mathf.Max(0.01f, alarmPoint.InteractDuration * holdTimeMultiplier)
            : 2.25f;

    public string GetInteractionPrompt() => promptMessage;

    public bool CanInteract(GameObject interactor)
    {
        if (!enabled || !gameObject.activeInHierarchy || alarmPoint == null)
            return false;

        if (IsMultiplayerActive && !IsSpawned)
            return false;

        if (AlarmSystem.Instance == null || !AlarmSystem.Instance.CanRaise)
            return false;

        return true;
    }

    public void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
            return;

        if (!interactor.TryGetComponent(out NetworkObject interactorNetObj))
        {
            Debug.LogError($"[{nameof(AlarmPointPlayerInteract)}] '{name}': interactor '{interactor.name}' has no {nameof(NetworkObject)}.");
            return;
        }

        RequestPlayerActivateRpc(interactorNetObj);
    }

    public void ServerPlayActivationEffects()
    {
        if (!IsServer)
            return;

        PlayActivationEffectsClientRpc();
    }

    [ClientRpc]
    private void PlayActivationEffectsClientRpc()
    {
        alarmPoint?.PlayActivationSoundLocal();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestPlayerActivateRpc(NetworkObjectReference interactorRef, RpcParams rpcParams = default)
    {
        if (!interactorRef.TryGet(out NetworkObject interactorNetObj))
            return;

        GameObject interactor = interactorNetObj.gameObject;
        if (!interactor.TryGetComponent(out PlayerNetworkController networkController) ||
            networkController.ControllingClientId != rpcParams.Receive.SenderClientId)
            return;

        if (AlarmSystem.Instance == null || !AlarmSystem.Instance.CanRaise)
            return;

        Vector3 delta = interactor.transform.position - transform.position;
        delta.y = 0f;
        if (delta.sqrMagnitude > (maxActivationDistance + 0.5f) * (maxActivationDistance + 0.5f))
            return;

        alarmPoint.Activate(null);
    }

    private static bool IsMultiplayerActive =>
        NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
}

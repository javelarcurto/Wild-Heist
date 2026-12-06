using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(NetworkObject))]
public class SoundOpossum : NetworkBehaviour, IHoldInteractable
{
    #region Settings & References

    [Header("Hold Settings")]
    [SerializeField] private float holdDuration = 3f;
    [SerializeField] protected string promptMessage = "Desactive SoundBox";
    [SerializeField] private bool isInteractable = true;

    [Header("Events")]
    [SerializeField] private UnityEvent<GameObject> onHoldCompleted;

    [Header("SoundBox References")]
    [SerializeField] private Collider trigger;
    [SerializeField] private GameObject area;

    public SoundOpossum sound;

    [Header("Audio")]
    [SerializeField] private AudioSource soundBoxAudioSource;
    [SerializeField] private string loopSoundName;
    [SerializeField] private string deactivateSoundName;

    private readonly NetworkVariable<bool> isDeactivated = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private AudioSource activeLoopSource;

    public float HoldDuration
    {
        get => holdDuration;
        set => holdDuration = value;
    }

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

    public UnityEvent<GameObject> OnHoldCompleted => onHoldCompleted;
    public System.Func<GameObject, bool> CanInteractValidator { get; set; }
    public bool IsDeactivated => isDeactivated.Value;

    #endregion
    #region Lifecycle

    public void Awake()
    {
        isInteractable = true;
        if (trigger == null)
            trigger = GetComponent<Collider>();
        if (soundBoxAudioSource == null)
            soundBoxAudioSource = GetComponentInChildren<AudioSource>(true);

        promptMessage = "Desactive SoundBox";
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        isDeactivated.OnValueChanged += HandleDeactivatedChanged;
        ApplyState(isDeactivated.Value);
    }

    public override void OnNetworkDespawn()
    {
        isDeactivated.OnValueChanged -= HandleDeactivatedChanged;
        StopAudio();
        base.OnNetworkDespawn();
    }

    private void OnDisable()
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            StopAudio();
    }

    #endregion
    #region IHoldInteractable Implementation

    public virtual string GetInteractionPrompt()
    {
        return promptMessage;
    }

    public virtual bool CanInteract(GameObject interactor)
    {
        if (!isInteractable || !enabled || !gameObject.activeInHierarchy)
            return false;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && IsSpawned && isDeactivated.Value)
            return false;

        if (CanInteractValidator != null && !CanInteractValidator(interactor))
            return false;

        return true;
    }

    public virtual void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
            return;

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || !IsSpawned)
        {
            onHoldCompleted?.Invoke(interactor);
            Control();
            PlayDeactivateSoundLocal();
            return;
        }

        if (IsServer)
            DeactivateServer(interactor);
        else
            RequestDeactivateServerRpc();
    }

    public void Control()
    {
        ApplyState(true);
    }

    #endregion
    #region Network Sync

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestDeactivateServerRpc(RpcParams rpcParams = default)
    {
        if (!isInteractable || !enabled || !gameObject.activeInHierarchy || isDeactivated.Value)
            return;

        GameObject interactor = null;
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.ConnectedClients.TryGetValue(rpcParams.Receive.SenderClientId, out var client) &&
            client.PlayerObject != null)
        {
            interactor = client.PlayerObject.gameObject;
        }

        DeactivateServer(interactor);
    }

    private void DeactivateServer(GameObject interactor)
    {
        if (!IsServer || isDeactivated.Value)
            return;

        isDeactivated.Value = true;

        NetworkObjectReference interactorRef = default;
        if (interactor != null && interactor.TryGetComponent<NetworkObject>(out var netObj) && netObj.IsSpawned)
            interactorRef = new NetworkObjectReference(netObj);

        NotifyDeactivatedClientRpc(interactorRef);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void NotifyDeactivatedClientRpc(NetworkObjectReference interactorRef)
    {
        GameObject interactor = interactorRef.TryGet(out NetworkObject netObj) ? netObj.gameObject : null;
        onHoldCompleted?.Invoke(interactor);
        PlayDeactivateSoundLocal();
    }

    private void HandleDeactivatedChanged(bool previousValue, bool newValue)
    {
        ApplyState(newValue);
    }

    private void ApplyState(bool deactivated)
    {
        isInteractable = !deactivated;

        if (trigger != null)
            trigger.isTrigger = deactivated;

        if (area != null)
            area.SetActive(!deactivated);

        if (deactivated)
            StopAudio();
        else
            StartAudio();
    }

    private void StartAudio()
    {
        if (soundBoxAudioSource != null && !soundBoxAudioSource.isPlaying)
            soundBoxAudioSource.Play();

        if (!string.IsNullOrEmpty(loopSoundName) && activeLoopSource == null && AudioManager.Instance != null)
            activeLoopSource = AudioManager.Instance.PlayLoopingSound(loopSoundName, transform, 1f, 1f);
    }

    private void StopAudio()
    {
        if (soundBoxAudioSource != null && soundBoxAudioSource.isPlaying)
            soundBoxAudioSource.Stop();

        if (activeLoopSource != null)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.StopLoopingSound(activeLoopSource);

            activeLoopSource = null;
        }
    }

    private void PlayDeactivateSoundLocal()
    {
        if (!string.IsNullOrEmpty(deactivateSoundName) && AudioManager.Instance != null)
            AudioManager.Instance.Play3DSound(deactivateSoundName, transform.position, 1f, 1f);
    }

    #endregion
}
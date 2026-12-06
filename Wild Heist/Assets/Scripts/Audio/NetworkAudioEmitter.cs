using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(NetworkObject))]
public class NetworkAudioEmitter : NetworkBehaviour
{
    [Header("Authority & Rate Limiting")]
    [SerializeField, Min(0f)] private float minClientRpcInterval = 0.05f;

    private PlayerNetworkController playerNetworkController;
    private float lastClientRpcTime = -10f;
    private AudioSource activeLoopSource;

    private void Awake()
    {
        playerNetworkController = GetComponent<PlayerNetworkController>();
        if (playerNetworkController == null)
            playerNetworkController = GetComponentInParent<PlayerNetworkController>();
    }

    public override void OnNetworkDespawn()
    {
        StopSharedLoopLocal();
        base.OnNetworkDespawn();
    }

    public bool IsLocalAuthority()
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || !IsSpawned)
            return true;

        if (playerNetworkController != null)
            return playerNetworkController.IsLocallyControlled;

        return IsOwner;
    }

    public void PlaySharedSoundFromController(string soundName, Vector3 position, bool is3D = true, float volume = 1f, float pitch = 1f)
    {
        if (string.IsNullOrEmpty(soundName))
            return;

        if (!IsLocalAuthority())
            return;

        PlayLocal(soundName, position, is3D, volume, pitch);

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || !IsSpawned)
            return;

        ulong localClientId = NetworkManager.Singleton.LocalClientId;
        if (IsServer)
            BroadcastSoundClientRpc(soundName, position, is3D, volume, pitch, localClientId);
        else
            RequestPlaySoundServerRpc(soundName, position, is3D, volume, pitch);
    }

    public void PlaySharedSoundServer(string soundName, Vector3 position, bool is3D = true, float volume = 1f, float pitch = 1f)
    {
        if (string.IsNullOrEmpty(soundName))
            return;

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || !IsSpawned)
        {
            PlayLocal(soundName, position, is3D, volume, pitch);
            return;
        }

        if (!IsServer)
            return;

        BroadcastSoundClientRpc(soundName, position, is3D, volume, pitch, ulong.MaxValue);
    }

    public void StartSharedLoopServer(string soundName, float volume = 1f, float pitch = 1f)
    {
        if (string.IsNullOrEmpty(soundName))
            return;

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || !IsSpawned)
        {
            StartSharedLoopLocal(soundName, volume, pitch);
            return;
        }

        if (!IsServer)
            return;

        StartLoopClientRpc(soundName, volume, pitch);
    }

    public void StopSharedLoopServer()
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || !IsSpawned)
        {
            StopSharedLoopLocal();
            return;
        }

        if (!IsServer)
            return;

        StopLoopClientRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestPlaySoundServerRpc(string soundName, Vector3 position, bool is3D, float volume, float pitch, RpcParams rpcParams = default)
    {
        ulong senderId = rpcParams.Receive.SenderClientId;
        if (!ValidateSenderAuthority(senderId))
            return;

        float now = Time.unscaledTime;
        if (now - lastClientRpcTime < minClientRpcInterval)
            return;
        
        lastClientRpcTime = now;

        BroadcastSoundClientRpc(soundName, position, is3D, volume, pitch, senderId);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void BroadcastSoundClientRpc(string soundName, Vector3 position, bool is3D, float volume, float pitch, ulong originClientId)
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClientId == originClientId)
            return;

        PlayLocal(soundName, position, is3D, volume, pitch);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void StartLoopClientRpc(string soundName, float volume, float pitch)
    {
        StartSharedLoopLocal(soundName, volume, pitch);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void StopLoopClientRpc()
    {
        StopSharedLoopLocal();
    }

    private bool ValidateSenderAuthority(ulong senderClientId)
    {
        if (playerNetworkController != null)
            return playerNetworkController.ControllingClientId == senderClientId;

        return OwnerClientId == senderClientId;
    }

    private void PlayLocal(string soundName, Vector3 position, bool is3D, float volume, float pitch)
    {
        if (AudioManager.Instance == null)
            return;

        if (is3D)
            AudioManager.Instance.Play3DSound(soundName, position, volume, pitch);
        else
            AudioManager.Instance.Play2DSound(soundName, volume, pitch);
    }

    private void StartSharedLoopLocal(string soundName, float volume, float pitch)
    {
        StopSharedLoopLocal();
        if (AudioManager.Instance != null)
            activeLoopSource = AudioManager.Instance.PlayLoopingSound(soundName, transform, volume, pitch);
    }

    private void StopSharedLoopLocal()
    {
        if (activeLoopSource != null)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.StopLoopingSound(activeLoopSource);
            
            activeLoopSource = null;
        }
    }
}
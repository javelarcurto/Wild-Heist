using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(NetworkObject))]
public class NetworkAudio : NetworkBehaviour
{
    public static NetworkAudio Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this && Instance.gameObject.scene == gameObject.scene)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public override void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        base.OnDestroy();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        Instance = this;
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this)
            Instance = null;

        base.OnNetworkDespawn();
    }

    public void Play3DSoundAtPositionServer(string soundName, Vector3 position, float volume = 1f, float pitch = 1f)
    {
        if (string.IsNullOrEmpty(soundName))
            return;

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || !IsSpawned)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play3DSound(soundName, position, volume, pitch);
            
            return;
        }

        if (!IsServer)
        {
            Debug.LogWarning("[NetworkAudioManager] Client tried to call Play3DSoundAtPositionServer directly. Ignored.");
            return;
        }

        Play3DSoundClientRpc(soundName, position, volume, pitch, ulong.MaxValue);
    }

    public void Play2DSoundGlobalServer(string soundName, float volume = 1f, float pitch = 1f)
    {
        if (string.IsNullOrEmpty(soundName))
            return;

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || !IsSpawned)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play2DSound(soundName, volume, pitch);
            
            return;
        }

        if (!IsServer)
        {
            Debug.LogWarning("[NetworkAudioManager] Client tried to call Play2DSoundGlobalServer directly. Ignored.");
            return;
        }

        Play2DSoundClientRpc(soundName, volume, pitch, ulong.MaxValue);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void Play3DSoundClientRpc(string soundName, Vector3 position, float volume, float pitch, ulong skipClientId)
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClientId == skipClientId)
            return;

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play3DSound(soundName, position, volume, pitch);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void Play2DSoundClientRpc(string soundName, float volume, float pitch, ulong skipClientId)
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClientId == skipClientId)
            return;

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play2DSound(soundName, volume, pitch);
    }
}
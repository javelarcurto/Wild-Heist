using Unity.Netcode;
using UnityEngine;

/// <summary>Server decides the spotting progress and reaction; clients read <see cref="Progress"/> to draw the secondary fan and play clips through ClientRpc.</summary>
[RequireComponent(typeof(AudioSource))]
[AddComponentMenu("Wild Heist/NPC/Senses/Sight Confirm")]
public class SightConfirmBehavior : NetworkBehaviour
{
    [SerializeField, Min(0.1f)] private float confirmDuration = 2f;
    [SerializeField, Min(1f)] private float turnSpeed = 180f;
    [SerializeField] private string  spottingStartedClip = "PlayerSpotted";
    [SerializeField] private string  playerConfirmedClip = "PlayerSeen";

    private NetworkAudioEmitter networkAudioEmitter;

    private readonly NetworkVariable<float> progress = new(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private AudioSource audioSource;
    private bool loggedMissingSpottingClip;
    private bool loggedMissingConfirmClip;

    public float ConfirmDuration => confirmDuration;
    public float TurnSpeed => turnSpeed;
    public float Progress => progress.Value;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        networkAudioEmitter = GetComponent<NetworkAudioEmitter>();
    }

    public void BeginSpotting()
    {
        if (!IsServer)
            return;

        progress.Value = 0f;
        PlaySpottingStartedClientRpc();
    }

    public void SetProgress(float value)
    {
        if (IsServer)
            progress.Value = Mathf.Clamp01(value);
    }

    public void EndSpotting()
    {
        if (IsServer)
            progress.Value = 0f;
    }

    public void AnnounceConfirmed()
    {
        if (IsServer)
            PlayPlayerConfirmedClientRpc();
    }

    [ClientRpc]
    public void PlaySpottingStartedClientRpc()
    {
        PlayClip(spottingStartedClip, ref loggedMissingSpottingClip, nameof(spottingStartedClip));
    }

    [ClientRpc]
    public void PlayPlayerConfirmedClientRpc()
    {
        PlayClip(playerConfirmedClip, ref loggedMissingConfirmClip, nameof(playerConfirmedClip));
    }

    private void PlayClip(string clip, ref bool loggedMissing, string fieldName)
    {
        if (!string.IsNullOrEmpty(clip))
        {
            if (clip != null)
                networkAudioEmitter.PlaySharedSoundServer(clip, transform.position, true, 1f, 1f);

            else if (NetworkAudio.Instance != null)
                NetworkAudio.Instance.Play3DSoundAtPositionServer(clip, transform.position, 1f, 1f);
        }
    }
}

using Unity.Netcode;
using UnityEngine;

public enum PlayerNoiseType : byte
{
    SneakStep,
    WalkStep,
    RunStep,
    Land
}

public enum InteractionNoisePhase : byte
{
    Begin,
    Cancel,
    Complete,
    Instant
}

[RequireComponent(typeof(SoundEmitter))]
[RequireComponent(typeof(PlayerController))]
[RequireComponent(typeof(PlayerNetworkController))]
public class PlayerNoiseEmitter : NetworkBehaviour
{
    #region Settings

    [Header("Sneak (Stealth)")]
    [SerializeField, Min(0f)] private float sneakStepNoise = 4f;
    [SerializeField, Min(0.05f)] private float sneakStepInterval = 0.6f;

    [Header("Walk")]
    [SerializeField, Min(0f)] private float walkStepNoise = 14f;
    [SerializeField, Min(0.05f)] private float walkStepInterval = 0.45f;

    [Header("Run")]
    [SerializeField, Min(0f)] private float runStepNoise = 30f;
    [SerializeField, Min(0.05f)] private float runStepInterval = 0.3f;

    [Header("Jump - Landing)")]
    [SerializeField, Min(0f)] private float landNoise = 35f;
    [SerializeField, Min(0f)] private float minAirTimeForLanding = 0.2f;

    [Header("Carry")]
    [Tooltip("Perfil usado quando o Carryable não define o próprio.")]
    [SerializeField] private NoiseProfile defaultCarryProfile;

    [Header("Debug")]
    [SerializeField] private bool logNoise;

    [Header("Audio Playback")]
    [SerializeField] private string footstepSoundName = "Footstep";
    [SerializeField] private string landSoundName = "Land";

    private SoundEmitter soundEmitter;
    private PlayerController playerController;
    private PlayerNetworkController networkController;
    private PlayerCarry playerCarry;
    private NetworkAudioEmitter networkAudioEmitter;
    private float stepTimer;
    private readonly float[] lastServerReportTime = { -10f, -10f, -10f, -10f };
    private bool hasLoggedMissingCarryProfile;

    private InteractionNoise activeInteraction;
    private ulong activeInteractionClientId;
    private float activeInteractionElapsed;
    private float activeInteractionPulseTimer;

    #endregion
    #region Lifecycle

    private void Awake()
    {
        soundEmitter = GetComponent<SoundEmitter>();
        playerController = GetComponent<PlayerController>();
        networkController = GetComponent<PlayerNetworkController>();
        playerCarry = GetComponent<PlayerCarry>();
        networkAudioEmitter = GetComponent<NetworkAudioEmitter>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        playerController.OnLanded += HandleLanded;
    }

    public override void OnNetworkDespawn()
    {
        playerController.OnLanded -= HandleLanded;
        EndInteractionActivity("despawn");
        base.OnNetworkDespawn();
    }

    private void Update()
    {
        if (!IsSpawned)
            return;

        if (IsServer)
            TickInteractionActivity(Time.deltaTime);

        if (networkController.IsLocallyControlled)
            TickFootsteps(Time.deltaTime);
    }

    #endregion
    #region Local

    private void TickFootsteps(float deltaTime)
    {
        PlayerMoveMode mode = playerController.CurrentMoveMode;

        if (mode == PlayerMoveMode.Idle || playerController.IsHidden || !playerController.IsGrounded)
        {
            stepTimer = 0f;
            return;
        }

        float interval = GetStepInterval(mode);
        stepTimer += deltaTime;
        if (stepTimer < interval)
            return;

        stepTimer -= interval;
        ReportNoiseRpc(ToNoiseType(mode));

        if (networkAudioEmitter != null && !string.IsNullOrEmpty(footstepSoundName))
            networkAudioEmitter.PlaySharedSoundFromController(footstepSoundName, transform.position, true, 1f, 1f);
    }

    private void HandleLanded(float airTime)
    {
        if (!IsSpawned || !networkController.IsLocallyControlled)
            return;

        if (airTime < minAirTimeForLanding || playerController.IsHidden)
            return;

        ReportNoiseRpc(PlayerNoiseType.Land);

        if (networkAudioEmitter != null && !string.IsNullOrEmpty(landSoundName))
            networkAudioEmitter.PlaySharedSoundFromController(landSoundName, transform.position, true, 1f, 1f);
    }

    public void SendInteractionNoise(InteractionNoise target, InteractionNoisePhase phase)
    {
        if (target == null || !IsSpawned || !networkController.IsLocallyControlled)
            return;

        if (!target.IsSpawned)
        {
            Debug.LogError($"[{nameof(PlayerNoiseEmitter)}] {nameof(InteractionNoise)} on '{target.name}' is not spawned. It needs a {nameof(NetworkObject)} on its GameObject or a parent.");
            return;
        }

        InteractionNoiseRpc(new NetworkBehaviourReference(target), phase);
    }

    public void BeginInteractionNoise(InteractionNoise target) => SendInteractionNoise(target, InteractionNoisePhase.Begin);

    public void EndInteractionNoise(InteractionNoise target, bool completed) =>
        SendInteractionNoise(target, completed ? InteractionNoisePhase.Complete : InteractionNoisePhase.Cancel);

    #endregion
    #region Server — Footsteps

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void ReportNoiseRpc(PlayerNoiseType type, RpcParams rpcParams = default)
    {
        if (networkController.ControllingClientId != rpcParams.Receive.SenderClientId)
            return;

        int typeIndex = (int)type;
        if (typeIndex < 0 || typeIndex >= lastServerReportTime.Length)
            return;

        if (Time.time - lastServerReportTime[typeIndex] < GetMinServerInterval(type))
            return;

        lastServerReportTime[typeIndex] = Time.time;

        float carryMultiplier = GetCarryFootstepMultiplier();
        float noise = GetNoise(type) * carryMultiplier;
        if (logNoise)
            Debug.Log($"[{nameof(PlayerNoiseEmitter)}] '{name}' {type} -> {noise:0.#} (carry x{carryMultiplier:0.00})");

        soundEmitter.EmitServer(noise, transform.position);
    }

    private float GetCarryFootstepMultiplier()
    {
        Carryable carryable = null;
        bool isCoop = false;

        if (playerCarry != null)
        {
            if (playerCarry.IsCarrying())
                carryable = playerCarry.GetCarriedObject();

            else if (playerCarry.IsCoopCarrying())
            {
                carryable = playerCarry.GetCoopCarriedObject();
                isCoop = true;
            }
        }

        if (carryable == null)
        {
            if (TryGetComponent<PlayerController>(out var pc))
            {
                float invWeight = pc.GetInventoryWeight();
                if (invWeight > 0f && defaultCarryProfile != null)
                    return defaultCarryProfile.GetFootstepMultiplier(invWeight);
            }

            return 1f;
        }

        NoiseProfile profile = carryable.CarryNoiseProfile != null ? carryable.CarryNoiseProfile : defaultCarryProfile;

        if (profile == null)
        {
            if (!hasLoggedMissingCarryProfile)
                hasLoggedMissingCarryProfile = true;

            return 1f;
        }

        float weight = carryable.GetWeight();
        if (isCoop)
            weight *= 0.5f;

        if (TryGetComponent<PlayerController>(out var playerController))
            weight += playerController.GetInventoryWeight();

        return profile.GetFootstepMultiplier(weight);
    }

    #endregion
    #region Server — Interaction Activity

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void InteractionNoiseRpc(NetworkBehaviourReference targetRef, InteractionNoisePhase phase, RpcParams rpcParams = default)
    {
        ulong senderClientId = rpcParams.Receive.SenderClientId;
        if (networkController.ControllingClientId != senderClientId)
            return;

        if (!targetRef.TryGet(out InteractionNoise target) || target.Profile == null)
            return;

        switch (phase)
        {
            case InteractionNoisePhase.Begin:
                if (!IsWithinDistance(target))
                    return;

                activeInteraction = target;
                activeInteractionClientId = senderClientId;
                activeInteractionElapsed = 0f;
                activeInteractionPulseTimer = 0f;
                LogActivity($"begin '{target.name}'");
                break;

            case InteractionNoisePhase.Cancel:
                if (activeInteraction == target)
                    EndInteractionActivity("cancel");
                break;

            case InteractionNoisePhase.Complete:
                if (activeInteraction == target)
                    EndInteractionActivity("complete");

                if (IsWithinDistance(target))
                    EmitAtTarget(target, target.Profile.CompleteNoise);
                break;

            case InteractionNoisePhase.Instant:
                if (IsWithinDistance(target))
                    EmitAtTarget(target, target.Profile.CompleteNoise);
                break;
        }
    }

    private void TickInteractionActivity(float deltaTime)
    {
        if (activeInteraction == null)
        {
            activeInteraction = null;
            return;
        }

        if (networkController.ControllingClientId != activeInteractionClientId)
        {
            EndInteractionActivity("control lost");
            return;
        }

        activeInteractionElapsed += deltaTime;
        if (activeInteractionElapsed > activeInteraction.MaxActivityDuration)
        {
            EndInteractionActivity("timeout");
            return;
        }

        if (!IsWithinDistance(activeInteraction))
        {
            EndInteractionActivity("out of range");
            return;
        }

        NoiseProfile profile = activeInteraction.Profile;
        if (profile.PulseNoise <= 0f)
            return;

        activeInteractionPulseTimer += deltaTime;
        if (activeInteractionPulseTimer < profile.PulseInterval)
            return;

        activeInteractionPulseTimer -= profile.PulseInterval;
        EmitAtTarget(activeInteraction, profile.PulseNoise);
    }

    private void EndInteractionActivity(string reason)
    {
        if (activeInteraction == null)
            return;

        LogActivity($"end '{activeInteraction.name}' ({reason})");
        activeInteraction = null;
        activeInteractionElapsed = 0f;
        activeInteractionPulseTimer = 0f;
    }

    private bool IsWithinDistance(InteractionNoise target)
    {
        float maxDistance = target.MaxDistance;
        return (target.transform.position - transform.position).sqrMagnitude <= maxDistance * maxDistance;
    }

    private void EmitAtTarget(InteractionNoise target, float noise)
    {
        if (noise <= 0f)
            return;

        LogActivity($"'{target.name}' -> {noise:0.#}");
        soundEmitter.EmitServer(noise, target.transform.position);
    }

    private void LogActivity(string message)
    {
        if (logNoise)
            Debug.Log($"[{nameof(PlayerNoiseEmitter)}] '{name}' interaction {message}");
    }

    #endregion
    #region Values

    private float GetStepInterval(PlayerMoveMode mode)
    {
        switch (mode)
        {
            case PlayerMoveMode.Sneak: return sneakStepInterval;
            case PlayerMoveMode.Run: return runStepInterval;
            default: return walkStepInterval;
        }
    }

    private static PlayerNoiseType ToNoiseType(PlayerMoveMode mode)
    {
        switch (mode)
        {
            case PlayerMoveMode.Sneak: return PlayerNoiseType.SneakStep;
            case PlayerMoveMode.Run: return PlayerNoiseType.RunStep;
            default: return PlayerNoiseType.WalkStep;
        }
    }

    private float GetNoise(PlayerNoiseType type)
    {
        switch (type)
        {
            case PlayerNoiseType.SneakStep: return sneakStepNoise;
            case PlayerNoiseType.WalkStep: return walkStepNoise;
            case PlayerNoiseType.RunStep: return runStepNoise;
            case PlayerNoiseType.Land: return landNoise;
            default: return 0f;
        }
    }

    private float GetMinServerInterval(PlayerNoiseType type)
    {
        const float tolerance = 0.5f;
        switch (type)
        {
            case PlayerNoiseType.SneakStep: return sneakStepInterval * tolerance;
            case PlayerNoiseType.WalkStep: return walkStepInterval * tolerance;
            case PlayerNoiseType.RunStep: return runStepInterval * tolerance;
            default: return minAirTimeForLanding;
        }
    }

    #endregion
}
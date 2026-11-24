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

    [Header("Jump (landing)")]
    [SerializeField, Min(0f)] private float landNoise = 35f;
    [SerializeField, Min(0f)] private float minAirTimeForLanding = 0.2f;

    [Header("Carry")]
    [Tooltip("Perfil usado quando o Carryable não define o próprio.")]
    [SerializeField] private NoiseProfile defaultCarryProfile;

    [Header("Debug")]
    [SerializeField] private bool logNoise;

    private SoundEmitter soundEmitter;
    private PlayerController playerController;
    private PlayerNetworkController networkController;
    private PlayerCarry playerCarry;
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
    #region Local (controlling client)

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
    }

    private void HandleLanded(float airTime)
    {
        if (!IsSpawned || !networkController.IsLocallyControlled)
            return;

        if (airTime < minAirTimeForLanding || playerController.IsHidden)
            return;

        ReportNoiseRpc(PlayerNoiseType.Land);
    }

    /// <summary>
    /// Cliente que controla o jogador. Usado pelo PlayerInteraction e por minijogos (ex.: lockpick) que não passam por ele.
    /// </summary>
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
    #region Server — footsteps

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void ReportNoiseRpc(PlayerNoiseType type, RpcParams rpcParams = default)
    {
        if (networkController.ControllingClientId != rpcParams.Receive.SenderClientId)
            return;

        int typeIndex = (int)type;
        if (typeIndex < 0 || typeIndex >= lastServerReportTime.Length)
            return;

        // O cliente só informa o tipo; o server limita a cadência para impedir spam de ruído.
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
        if (playerCarry == null || !playerCarry.IsCarrying())
        {
            if (TryGetComponent<PlayerController>(out var pc))
            {
                float invWeight = pc.GetInventoryWeight();
                if (invWeight > 0f && defaultCarryProfile != null)
                    return defaultCarryProfile.GetFootstepMultiplier(invWeight);
            }

            return 1f;
        }

        Carryable carryable = playerCarry.GetCarriedObject();
        NoiseProfile profile = carryable != null && carryable.CarryNoiseProfile != null
            ? carryable.CarryNoiseProfile
            : defaultCarryProfile;

        if (profile == null)
        {
            if (!hasLoggedMissingCarryProfile)
            {
                Debug.LogError($"[{nameof(PlayerNoiseEmitter)}] '{name}' is carrying but has no {nameof(defaultCarryProfile)} and the {nameof(Carryable)} has no profile. Assign NoiseProfile_Carry.");
                hasLoggedMissingCarryProfile = true;
            }

            return 1f;
        }

        float weight = carryable != null ? carryable.GetWeight() : 0f;
        if (TryGetComponent<PlayerController>(out var playerController))
            weight += playerController.GetInventoryWeight();

        return profile.GetFootstepMultiplier(weight);
    }

    #endregion
    #region Server — interaction activity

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

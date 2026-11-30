using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

[AddComponentMenu("Wild Heist/NPC/Senses/Noise Hearing")]
public class NoiseHearing : NetworkBehaviour
{
    private struct PendingNoise
    {
        public Vector3 Position;
        public float Remaining;
    }

    [Header("Hearing")]
    [SerializeField, Min(0.1f)] private float hearingRange = 12f;
    [SerializeField, Min(0.1f)] private float alertThreshold = 100f;

    [Header("Bar")]
    [Tooltip("Noise/s com que o ruído recebido entra na barra.")]
    [SerializeField, Min(0.1f)] private float riseRate = 150f;
    [Tooltip("Noise/s de queda quando não há ruído pendente.")]
    [SerializeField, Min(0f)] private float decayRate = 15f;

    [Header("Areas")]
    [Tooltip("Multiplicador do ruído emitido em área restrita (NavMesh area Restricted).")]
    [SerializeField, Min(0f)] private float restrictedAreaMultiplier = 1.5f;

    [Header("Debug")]
    [SerializeField] private bool logNoise;

    private const float EdgeMultiplier = 0.5f;
    private const float RemainingEpsilon = 0.0001f;

    private readonly List<PendingNoise> pending = new List<PendingNoise>();
    private readonly NetworkVariable<byte> replicatedLevel = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<bool> replicatedAlerted = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private Enemy enemy;
    private float currentNoise;
    private Vector3 lastSourcePosition;
    private bool isFrozen;
    private bool listeningEnabled = true;
    private bool hasPendingTrigger;
    private Vector3 triggerPosition;

    public float HearingRange => hearingRange;
    public float AlertThreshold => alertThreshold;
    public float NormalizedLevel => replicatedLevel.Value / 255f;
    public bool IsAlerted => replicatedAlerted.Value;

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
            NoiseHearingRegistry.Register(this);
    }

    public override void OnNetworkDespawn()
    {
        NoiseHearingRegistry.Unregister(this);
        base.OnNetworkDespawn();
    }

    private void OnEnable()
    {
        if (IsSpawned && IsServer)
            NoiseHearingRegistry.Register(this);
    }

    private void OnDisable()
    {
        NoiseHearingRegistry.Unregister(this);
    }

    public void SetListeningEnabled(bool enabled)
    {
        if (!IsServer)
            return;

        listeningEnabled = enabled;
        if (!enabled)
            ResetNoise();
    }

    public void Receive(in NoiseEvent noiseEvent)
    {
        if (!IsServer || isFrozen || !listeningEnabled)
            return;

        if (enemy != null && enemy.IsDisabled)
            return;

        if (noiseEvent.Source != null && noiseEvent.Source.TryGetComponent(out PlayerInfiltrator infiltrator) && infiltrator.HasActiveDisguise)
            return;

        Vector3 delta = noiseEvent.Position - transform.position;
        delta.y = 0f;
        float multiplier = GetDistanceMultiplier(delta.magnitude);
        if (multiplier <= 0f)
            return;

        float areaMultiplier = GameArea.IsRestricted(noiseEvent.Position) ? restrictedAreaMultiplier : 1f;
        float amount = noiseEvent.Noise * areaMultiplier * multiplier;
        pending.Add(new PendingNoise { Position = noiseEvent.Position, Remaining = amount });

        if (logNoise)
            Debug.Log($"[{nameof(NoiseHearing)}] '{name}' heard {noiseEvent.Noise:0.#} x{areaMultiplier:0.##} (area) x{multiplier:0.00} = {amount:0.#} (bar {currentNoise:0.#}/{alertThreshold:0.#}).");
    }

    /// <summary>Server. <paramref name="canTrigger"/> = o estado atual consome o gatilho (Patrol com Investigate).</summary>
    public void Tick(float deltaTime, bool canTrigger)
    {
        if (!IsServer || isFrozen)
            return;

        float budget = riseRate * deltaTime;
        while (budget > 0f && pending.Count > 0)
        {
            PendingNoise entry = pending[0];
            float take = Mathf.Min(budget, entry.Remaining);
            currentNoise += take;
            budget -= take;
            entry.Remaining -= take;
            lastSourcePosition = entry.Position;

            if (entry.Remaining <= RemainingEpsilon)
                pending.RemoveAt(0);
            else
                pending[0] = entry;

            if (currentNoise >= alertThreshold)
                break;
        }

        if (pending.Count == 0)
            currentNoise = Mathf.Max(0f, currentNoise - decayRate * deltaTime);

        if (currentNoise >= alertThreshold)
        {
            currentNoise = alertThreshold;

            if (canTrigger && !hasPendingTrigger)
            {
                hasPendingTrigger = true;
                triggerPosition = lastSourcePosition;
                replicatedAlerted.Value = true;

                if (logNoise)
                    Debug.Log($"[{nameof(NoiseHearing)}] '{name}' threshold reached. Source {triggerPosition}.");
            }
        }

        UpdateReplicatedLevel();
    }

    public bool TryConsumeTrigger(out Vector3 sourcePosition)
    {
        sourcePosition = triggerPosition;
        if (!hasPendingTrigger)
            return false;

        hasPendingTrigger = false;
        return true;
    }

    /// <summary>Congela a barra: não recebe nem perde ruído até <see cref="ResetNoise"/>.</summary>
    public void Freeze()
    {
        if (!IsServer)
            return;

        isFrozen = true;
        pending.Clear();
    }

    public void ResetNoise()
    {
        if (!IsServer)
            return;

        isFrozen = false;
        hasPendingTrigger = false;
        pending.Clear();
        currentNoise = 0f;
        replicatedAlerted.Value = false;
        UpdateReplicatedLevel();
    }

    private float GetDistanceMultiplier(float distance)
    {
        if (distance > hearingRange)
            return 0f;

        float halfRange = hearingRange * 0.5f;
        if (distance <= halfRange)
            return 1f;

        return Mathf.Lerp(1f, EdgeMultiplier, (distance - halfRange) / halfRange);
    }

    private void UpdateReplicatedLevel()
    {
        byte level = (byte)Mathf.RoundToInt(Mathf.Clamp01(currentNoise / alertThreshold) * 255f);
        if (replicatedLevel.Value != level)
            replicatedLevel.Value = level;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Vector3 origin = transform.position;
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.6f);
        DrawWireCircle(origin, hearingRange);
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 1f);
        DrawWireCircle(origin, hearingRange * 0.5f);
    }

    private static void DrawWireCircle(Vector3 center, float radius, int segments = 48)
    {
        Vector3 previous = center + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            Vector3 next = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
    }
#endif
}

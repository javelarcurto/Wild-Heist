using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

[Serializable]
public class AlarmLevelConfig
{
    [SerializeReference, SubclassSelector] public List<AlarmConsequence> consequences = new();
}

public class AlarmSystem : NetworkBehaviour
{
    public static AlarmSystem Instance { get; private set; }

    [Header("Alarm Levels (1..N)")]
    [SerializeField] private AlarmLevelConfig[] levels;

    private readonly NetworkVariable<int> replicatedLevel = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<int> replicatedRemainingSeconds = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<bool> replicatedTimerRunning = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly List<AlarmPoint> alarmPoints = new();
    private float remainingTime;
    private bool hasRequestedDefeat;

    public int Level => replicatedLevel.Value;
    public int MaxLevel => levels?.Length ?? 0;
    public bool CanRaise => replicatedLevel.Value < MaxLevel;
    public bool IsTimerRunning => replicatedTimerRunning.Value;
    public int RemainingSeconds => replicatedRemainingSeconds.Value;

    /// <summary>Server: invoked after a successful <see cref="Raise"/> with the new level (1..N).</summary>
    public event Action<int> AlarmLevelChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError($"[{nameof(AlarmSystem)}] Duplicate instance on '{name}'. Keep one per gameplay scene.");
            return;
        }

        Instance = this;

        if (MaxLevel == 0)
            Debug.LogError($"[{nameof(AlarmSystem)}] '{name}' has no alarm levels configured. Add levels in the Inspector (or use Reset for the default timer setup).");
    }

    private void Reset()
    {
        levels = new[]
        {
            CreateLevel(new PhaseTimerConsequence(PhaseTimerAction.Start, 900f)),
            CreateLevel(new PhaseTimerConsequence(PhaseTimerAction.Reduce, 300f)),
            CreateLevel(new PhaseTimerConsequence(PhaseTimerAction.ClampTo, 60f))
        };
    }

    private static AlarmLevelConfig CreateLevel(params AlarmConsequence[] consequences)
    {
        AlarmLevelConfig level = new AlarmLevelConfig();
        level.consequences.AddRange(consequences);
        return level;
    }

    public override void OnDestroy()
    {
        base.OnDestroy();

        if (Instance == this)
            Instance = null;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsServer)
            return;

        replicatedLevel.Value = 0;
        remainingTime = 0f;
        hasRequestedDefeat = false;
        replicatedTimerRunning.Value = false;
        SyncRemainingSeconds();
    }

    private void Update()
    {
        if (!IsServer || !replicatedTimerRunning.Value)
            return;

        remainingTime = Mathf.Max(0f, remainingTime - Time.deltaTime);
        SyncRemainingSeconds();

        if (remainingTime <= 0f)
            ExpireTimer();
    }

    public void Register(AlarmPoint point)
    {
        if (point != null && !alarmPoints.Contains(point))
            alarmPoints.Add(point);
    }

    public void Unregister(AlarmPoint point)
    {
        alarmPoints.Remove(point);
    }

    public bool TryGetNearest(Vector3 position, out AlarmPoint nearest)
    {
        nearest = null;
        float bestSqrDistance = float.MaxValue;

        foreach (AlarmPoint point in alarmPoints)
        {
            if (point == null)
                continue;

            Vector3 delta = point.transform.position - position;
            delta.y = 0f;
            float sqrDistance = delta.sqrMagnitude;
            if (sqrDistance >= bestSqrDistance)
                continue;

            bestSqrDistance = sqrDistance;
            nearest = point;
        }

        return nearest != null;
    }

    public bool Raise(Enemy source)
    {
        if (!IsServer)
            return false;

        if (!CanRaise)
            return false;

        int newLevel = replicatedLevel.Value + 1;
        replicatedLevel.Value = newLevel;

        string sourceName = source != null ? source.name : "unknown";
        Debug.Log($"[{nameof(AlarmSystem)}] Alarm level {newLevel}/{MaxLevel} raised by '{sourceName}'.");

        ApplyConsequences(newLevel);
        AlarmLevelChanged?.Invoke(newLevel);
        return true;
    }

    public void StartPhaseTimer(float seconds)
    {
        if (!IsServer)
            return;

        remainingTime = Mathf.Max(0f, seconds);
        replicatedTimerRunning.Value = true;
        SyncRemainingSeconds();

        if (remainingTime <= 0f)
            ExpireTimer();
    }

    public void ReduceRemainingTime(float seconds)
    {
        if (!IsServer)
            return;

        if (!replicatedTimerRunning.Value)
        {
            Debug.LogError($"[{nameof(AlarmSystem)}] '{name}' tried to reduce the phase timer, but it is not running. Start it on an earlier alarm level.");
            return;
        }

        remainingTime = Mathf.Max(0f, remainingTime - Mathf.Max(0f, seconds));
        SyncRemainingSeconds();

        if (remainingTime <= 0f)
            ExpireTimer();
    }

    public void ClampRemainingTime(float maxSeconds)
    {
        if (!IsServer)
            return;

        if (!replicatedTimerRunning.Value)
        {
            Debug.LogError($"[{nameof(AlarmSystem)}] '{name}' tried to clamp the phase timer, but it is not running. Start it on an earlier alarm level.");
            return;
        }

        if (remainingTime <= maxSeconds)
            return;

        remainingTime = Mathf.Max(0f, maxSeconds);
        SyncRemainingSeconds();

        if (remainingTime <= 0f)
            ExpireTimer();
    }

    private void ApplyConsequences(int level)
    {
        AlarmLevelConfig config = levels[level - 1];

        if (config == null || config.consequences == null || config.consequences.Count == 0)
        {
            Debug.LogError($"[{nameof(AlarmSystem)}] '{name}' has no consequences for level {level}. Add them in the Inspector.");
            return;
        }

        for (int i = 0; i < config.consequences.Count; i++)
        {
            AlarmConsequence consequence = config.consequences[i];
            if (consequence == null)
            {
                Debug.LogError($"[{nameof(AlarmSystem)}] '{name}' level {level} has an empty consequence at index {i}. Pick a type in the Inspector.");
                continue;
            }

            consequence.Apply(this);
        }
    }

    private void SyncRemainingSeconds()
    {
        int seconds = Mathf.CeilToInt(remainingTime);
        if (replicatedRemainingSeconds.Value != seconds)
            replicatedRemainingSeconds.Value = seconds;
    }

    private void ExpireTimer()
    {
        remainingTime = 0f;
        replicatedTimerRunning.Value = false;
        SyncRemainingSeconds();

        if (hasRequestedDefeat)
            return;

        hasRequestedDefeat = true;

        if (PhaseObjectiveManager.Instance != null)
        {
            PhaseObjectiveManager.Instance.TriggerDefeatServer("O tempo de fuga acabou!");
            return;
        }

        if (NpcDefeatTransition.Instance == null)
        {
            Debug.LogError($"[{nameof(AlarmSystem)}] Phase timer expired but no {nameof(NpcDefeatTransition)} is in the scene. Add one and assign LobbyData.");
            return;
        }

        NpcDefeatTransition.Instance.TriggerDefeat("phase timer expired");
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

[Serializable]
public abstract class NpcAlarmReaction
{
    public abstract void Apply(Enemy enemy);
    public abstract void Revert(Enemy enemy);
}

[Serializable]
public class EnemyAlarmLevelConfig
{
    [SerializeReference, SubclassSelector]
    public List<NpcAlarmReaction> reactions = new();
}

/// <summary>Placeholder: reacts to AlarmSystem level changes. No concrete reactions yet.</summary>
[AddComponentMenu("Wild Heist/NPC/Modifiers/Enemy Alarm Response")]
public class EnemyAlarmResponse : NetworkBehaviour
{
    [SerializeField] private EnemyAlarmLevelConfig[] levels = Array.Empty<EnemyAlarmLevelConfig>();

    private Enemy enemy;
    private AlarmSystem subscribedAlarm;
    private int appliedLevel;

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (IsServer)
            StartCoroutine(SubscribeWhenReady());
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && subscribedAlarm != null)
            subscribedAlarm.AlarmLevelChanged -= HandleAlarmLevelChanged;

        base.OnNetworkDespawn();
    }

    private IEnumerator SubscribeWhenReady()
    {
        while (IsServer)
        {
            if (AlarmSystem.Instance != null)
            {
                subscribedAlarm = AlarmSystem.Instance;
                subscribedAlarm.AlarmLevelChanged += HandleAlarmLevelChanged;
                HandleAlarmLevelChanged(subscribedAlarm.Level);
                yield break;
            }

            yield return null;
        }
    }

    private void HandleAlarmLevelChanged(int newLevel)
    {
        if (!IsServer || enemy == null)
            return;

        Debug.Log($"[{nameof(EnemyAlarmResponse)}] '{name}' alarm level {appliedLevel} -> {newLevel} (placeholder, no reactions applied).");
        appliedLevel = newLevel;

        if (levels == null || newLevel <= 0 || newLevel > levels.Length)
            return;

        EnemyAlarmLevelConfig config = levels[newLevel - 1];
        if (config?.reactions == null)
            return;

        for (int i = 0; i < config.reactions.Count; i++)
            config.reactions[i]?.Apply(enemy);
    }
}

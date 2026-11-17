using UnityEngine;

public static class EnemyReaction
{
    private static bool hasLoggedMissingAlarmSystem;
    private static bool hasLoggedMissingGuardCall;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        hasLoggedMissingAlarmSystem = false;
        hasLoggedMissingGuardCall = false;
    }

    /// <summary>Server: routes sight reaction by <see cref="NpcArchetype"/>.</summary>
    public static bool TryReactToSight(Enemy enemy, ulong clientId, Vector3 playerPosition)
    {
        if (enemy == null)
            return false;

        switch (NpcArchetypeRules.SightResponse(enemy.Archetype))
        {
            case NpcSightResponse.Chase:
                if (enemy.Chase == null)
                    return false;
                enemy.ChangeState(EnemyState.Chase, clientId);
                return true;

            case NpcSightResponse.RaiseAlarm:
                return TryRaiseAlarm(enemy, clientId);

            case NpcSightResponse.ReportToGuard:
                return TryReportToGuard(enemy, clientId, playerPosition);

            case NpcSightResponse.None:
            default:
                return false;
        }
    }

    /// <summary>Server: Chase or RaiseAlarm based on components (Investigate / Talk Alerted path).</summary>
    public static bool TryReact(Enemy enemy, ulong clientId)
    {
        return TryReactToSight(enemy, clientId, enemy != null ? enemy.transform.position : Vector3.zero);
    }

    private static bool TryRaiseAlarm(Enemy enemy, ulong clientId)
    {
        if (enemy.Alarm == null)
            return false;

        if (AlarmSystem.Instance == null)
        {
            if (!hasLoggedMissingAlarmSystem)
            {
                Debug.LogError($"[{nameof(EnemyReaction)}] '{enemy.name}' detected a player but no {nameof(AlarmSystem)} is in the scene. Add one per gameplay scene.");
                hasLoggedMissingAlarmSystem = true;
            }

            return false;
        }

        if (!AlarmSystem.Instance.CanRaise)
            return false;

        enemy.ChangeState(EnemyState.RaiseAlarm, clientId);
        return true;
    }

    private static bool TryReportToGuard(Enemy enemy, ulong clientId, Vector3 playerPosition)
    {
        if (enemy.GuardReport == null)
            return false;

        if (!GuardDispatchSystem.TryFindNearestReceiver(playerPosition, enemy, out Enemy guard))
        {
            if (!hasLoggedMissingGuardCall)
            {
                Debug.LogError($"[{nameof(EnemyReaction)}] '{enemy.name}' could not find a dispatch receiver. Add {nameof(GuardDispatchSystem)} and Patroller/Alarmist guards.");
                hasLoggedMissingGuardCall = true;
            }

            return false;
        }

        enemy.ChangeState(EnemyState.ReportToGuard, new GuardReportContext(guard, playerPosition, clientId));
        return true;
    }
}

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

    /// <summary>Retorna true se o NPC trocou de estado (Chase ou RaiseAlarm).</summary>
    public static bool TryReact(Enemy enemy, ulong clientId)
    {
        if (enemy.Chase != null)
        {
            enemy.ChangeState(EnemyState.Chase, clientId);
            return true;
        }

        // Sem Chase nem Alarm: o NPC não reage à detecção.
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

    /// <summary>Passive NPCs: call nearest dispatchable guard (implemented with <see cref="GuardDispatchSystem"/>).</summary>
    public static bool TryCallGuard(Enemy enemy, ulong clientId, Vector3 playerPosition)
    {
        if (GuardDispatchSystem.TryDispatchNearest(playerPosition, out _))
            return true;

        if (!hasLoggedMissingGuardCall)
        {
            Debug.LogError($"[{nameof(EnemyReaction)}] '{enemy.name}' uses {EnemySightReaction.CallGuard} but dispatch failed. Add {nameof(GuardDispatchSystem)} to the scene and dispatchable guards.");
            hasLoggedMissingGuardCall = true;
        }

        return false;
    }
}

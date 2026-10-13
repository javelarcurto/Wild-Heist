using UnityEngine;

public static class EnemyReaction
{
    private static bool hasLoggedMissingAlarmSystem;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        hasLoggedMissingAlarmSystem = false;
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
}

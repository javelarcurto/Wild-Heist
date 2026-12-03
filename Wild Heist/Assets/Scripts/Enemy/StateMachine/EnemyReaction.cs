using UnityEngine;

public static class EnemyReaction
{
    private static bool hasLoggedMissingAlarmSystem;
    private static bool hasLoggedMissingGuardCall;
    private static bool hasLoggedMissingSightConfirm;
    private static bool hasLoggedMissingGuardReport;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        hasLoggedMissingAlarmSystem = false;
        hasLoggedMissingGuardCall = false;
        hasLoggedMissingSightConfirm = false;
        hasLoggedMissingGuardReport = false;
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
                return TryRaiseAlarm(enemy, clientId, playerPosition);

            case NpcSightResponse.ReportToGuard:
                return TryReportToGuard(enemy, clientId, playerPosition);

            case NpcSightResponse.None:
            default:
                return false;
        }
    }

    /// <summary>Server: the only sight gateway. Enters Spotting; the archetype reaction runs only after the secondary fan reaches the player.</summary>
    public static bool TryBeginSpotting(Enemy enemy, ulong clientId, PlayerDetectionFilter filter)
    {
        if (enemy == null)
            return false;

        if (enemy.SightConfirm == null)
        {
            if (!hasLoggedMissingSightConfirm)
            {
                Debug.LogError($"[{nameof(EnemyReaction)}] '{enemy.name}' sees players but has no {nameof(SightConfirmBehavior)}. Add it to the NPC prefab.");
                hasLoggedMissingSightConfirm = true;
            }

            return false;
        }

        if (!TryResolveSpottingReturn(enemy, clientId, filter, out SpottingContext context))
            return false;

        enemy.ChangeState(EnemyState.Spotting, context);
        return enemy.CurrentState == EnemyState.Spotting;
    }

    private static bool TryResolveSpottingReturn(Enemy enemy, ulong clientId, PlayerDetectionFilter filter, out SpottingContext context)
    {
        switch (enemy.CurrentState)
        {
            case EnemyState.Patrol:
            case EnemyState.ReceiveReport:
                context = new SpottingContext(clientId, filter, EnemyState.Patrol, PatrolEntry.Resume);
                return true;

            case EnemyState.Talk:
                context = new SpottingContext(clientId, filter, EnemyState.Patrol, PatrolEntry.ResumeAfterTalk);
                return true;

            case EnemyState.CagePatrol:
                context = new SpottingContext(clientId, filter, EnemyState.CagePatrol, null);
                return true;

            case EnemyState.Investigate:
                if (enemy.Investigate != null && enemy.Investigate.IsActive)
                    context = new SpottingContext(clientId, filter, EnemyState.Investigate, enemy.Investigate.SourcePosition);
                else
                    context = new SpottingContext(clientId, filter, EnemyState.Patrol, PatrolEntry.Resume);
                return true;

            default:
                context = default;
                return false;
        }
    }

    /// <summary>Server: Chase or RaiseAlarm based on components (Investigate / Talk Alerted path).</summary>
    public static bool TryReact(Enemy enemy, ulong clientId)
    {
        return TryReactToSight(enemy, clientId, enemy != null ? enemy.transform.position : Vector3.zero);
    }

    private static bool TryRaiseAlarm(Enemy enemy, ulong clientId, Vector3 playerPosition)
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
            return CallGuardsWhenAlarmMaxed(enemy, clientId, playerPosition);

        enemy.ChangeState(EnemyState.RaiseAlarm, clientId);
        return true;
    }

    private static bool CallGuardsWhenAlarmMaxed(Enemy enemy, ulong clientId, Vector3 playerPosition)
    {
        if (enemy.Archetype == NpcArchetype.Camera)
            return GuardDispatchSystem.TryAttractNearestInvestigate(playerPosition, enemy, out _);

        return TryReportToGuard(enemy, clientId, playerPosition);
    }

    private static bool TryReportToGuard(Enemy enemy, ulong clientId, Vector3 playerPosition)
    {
        if (enemy.GuardReport == null)
        {
            if (!hasLoggedMissingGuardReport)
            {
                Debug.LogError($"[{nameof(EnemyReaction)}] '{enemy.name}' must report to guards but has no {nameof(GuardReportBehavior)}. Add it to the NPC prefab.");
                hasLoggedMissingGuardReport = true;
            }

            return false;
        }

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

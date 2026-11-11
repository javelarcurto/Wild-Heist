using UnityEngine;

public class PatrolStateHandler : IEnemyStateHandler
{
    private bool holdUntilDetectionClears;

    public void Enter(Enemy enemy, object context)
    {
        if (context is PatrolEntry entry && entry == PatrolEntry.Resume)
        {
            enemy.Patrol.ResumePatrol();
            // Player ainda no cone ao voltar do alarme: sem isso a mesma detecção subiria vários níveis.
            holdUntilDetectionClears = true;
            return;
        }

        if (context is PatrolEntry talkEntry && talkEntry == PatrolEntry.ResumeAfterTalk)
        {
            enemy.Patrol.ResumePatrol();
            holdUntilDetectionClears = false;
            return;
        }

        enemy.Patrol.StartPatrol();
        holdUntilDetectionClears = false;
    }

    public void Tick(Enemy enemy)
    {
        enemy.Patrol.TickPatrol(Time.deltaTime);

        if (TryReactToSight(enemy))
            return;

        TryInvestigateNoise(enemy);
    }

    public void Exit(Enemy enemy)
    {
        enemy.Patrol.StopPatrol();
    }

    private bool TryReactToSight(Enemy enemy)
    {
        if (enemy.Detection == null)
            return false;

        if (!enemy.Detection.TryDetectPlayer(out ulong clientId, out Vector3 playerPosition))
        {
            holdUntilDetectionClears = false;
            return false;
        }

        if (holdUntilDetectionClears)
            return false;

        EnemyPatrolPolicy policy = enemy.PatrolPolicy;
        if (policy != null && !policy.ReactOnSight)
            return false;

        EnemySightReaction reaction = policy != null ? policy.SightReaction : EnemySightReaction.ChaseOrAlarm;

        switch (reaction)
        {
            case EnemySightReaction.None:
                return false;
            case EnemySightReaction.ChaseOrAlarm:
                return EnemyReaction.TryReact(enemy, clientId);
            case EnemySightReaction.InvestigateOnly:
                if (enemy.Investigate == null)
                    return false;
                enemy.ChangeState(EnemyState.Investigate, playerPosition);
                return true;
            case EnemySightReaction.CallGuard:
                return EnemyReaction.TryCallGuard(enemy, clientId, playerPosition);
            default:
                return false;
        }
    }

    private static void TryInvestigateNoise(Enemy enemy)
    {
        if (enemy.Investigate == null || enemy.Hearing == null)
            return;

        EnemyPatrolPolicy policy = enemy.PatrolPolicy;
        if (policy != null && !policy.InvestigateNoise)
            return;

        if (enemy.Hearing.TryConsumeTrigger(out Vector3 sourcePosition))
            enemy.ChangeState(EnemyState.Investigate, sourcePosition);
    }
}

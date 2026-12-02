using UnityEngine;

public class PatrolStateHandler : IEnemyStateHandler
{
    private bool holdUntilDetectionClears;

    public void Enter(Enemy enemy, object context)
    {
        if (context is PatrolEntry entry && entry == PatrolEntry.Resume)
        {
            enemy.Patrol.ResumePatrol();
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

        if (TryBeginSpottingFromSight(enemy))
            return;

        TryInvestigateNoise(enemy);
    }

    public void Exit(Enemy enemy)
    {
        enemy.Patrol.StopPatrol();
    }

    private bool TryBeginSpottingFromSight(Enemy enemy)
    {
        if (enemy.Detection == null)
            return false;

        if (!enemy.Detection.TryDetectPlayer(out ulong clientId, out _))
        {
            holdUntilDetectionClears = false;
            return false;
        }

        if (holdUntilDetectionClears)
            return false;

        return EnemyReaction.TryBeginSpotting(enemy, clientId, PlayerDetectionFilter.Standard);
    }

    private static void TryInvestigateNoise(Enemy enemy)
    {
        if (enemy.Investigate == null || enemy.Hearing == null)
            return;

        if (!NpcArchetypeRules.ListensToNoise(enemy.Archetype))
            return;

        if (enemy.Rest != null && enemy.Rest.SuppressesNoise)
            return;

        if (enemy.Hearing.TryConsumeTrigger(out Vector3 sourcePosition))
            enemy.ChangeState(EnemyState.Investigate, sourcePosition);
    }
}

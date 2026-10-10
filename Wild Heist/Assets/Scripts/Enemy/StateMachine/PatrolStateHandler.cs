using UnityEngine;

public class PatrolStateHandler : IEnemyStateHandler
{
    private bool holdUntilDetectionClears;
    private bool hasLoggedMissingAlarmSystem;

    public void Enter(Enemy enemy, object context)
    {
        if (context is PatrolEntry entry && entry == PatrolEntry.Resume)
        {
            enemy.Patrol.ResumePatrol();
            // Player ainda no cone ao voltar do alarme: sem isso a mesma detecção subiria vários níveis.
            holdUntilDetectionClears = true;
            return;
        }

        enemy.Patrol.StartPatrol();
        holdUntilDetectionClears = false;
    }

    public void Tick(Enemy enemy)
    {
        enemy.Patrol.TickPatrol(Time.deltaTime);

        if (enemy.Detection == null)
            return;

        if (!enemy.Detection.TryDetectPlayer(out ulong clientId, out _))
        {
            holdUntilDetectionClears = false;
            return;
        }

        if (holdUntilDetectionClears)
            return;

        if (enemy.Chase != null)
        {
            enemy.ChangeState(EnemyState.Chase, clientId);
            return;
        }

        // Sem Chase nem Alarm: permanece em Patrol.
        if (enemy.Alarm == null)
            return;

        if (AlarmSystem.Instance == null)
        {
            if (!hasLoggedMissingAlarmSystem)
            {
                Debug.LogError($"[{nameof(PatrolStateHandler)}] '{enemy.name}' detected a player but no {nameof(AlarmSystem)} is in the scene. Add one per gameplay scene.");
                hasLoggedMissingAlarmSystem = true;
            }

            return;
        }

        if (AlarmSystem.Instance.CanRaise)
            enemy.ChangeState(EnemyState.RaiseAlarm, clientId);
    }

    public void Exit(Enemy enemy)
    {
        enemy.Patrol.StopPatrol();
    }
}

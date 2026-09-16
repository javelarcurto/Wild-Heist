using UnityEngine;

public class PatrolStateHandler : IEnemyStateHandler
{
    public void Enter(Enemy enemy, object context)
    {
        enemy.Patrol.StartPatrol();
    }

    public void Tick(Enemy enemy)
    {
        enemy.Patrol.TickPatrol(Time.deltaTime);

        if (enemy.Detection == null)
            return;

        if (!enemy.Detection.TryDetectPlayer(out ulong clientId, out _))
            return;

        if (enemy.Chase != null)
        {
            enemy.ChangeState(EnemyState.Chase, clientId);
            return;
        }

        if (enemy.Alarm != null)
            enemy.ChangeState(EnemyState.RaiseAlarm, clientId);
        // Sem Chase nem Alarm: permanece em Patrol.
    }

    public void Exit(Enemy enemy)
    {
        enemy.Patrol.StopPatrol();
    }
}

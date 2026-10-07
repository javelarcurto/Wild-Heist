using UnityEngine;

public class AlarmStateHandler : IEnemyStateHandler
{
    public void Enter(Enemy enemy, object context)
    {
        enemy.Movement?.StopMoving();

        if (enemy.Alarm == null)
        {
            Debug.LogError($"[{nameof(AlarmStateHandler)}] '{enemy.name}' entered RaiseAlarm without an {nameof(AlarmBehavior)}.");
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
            return;
        }

        if (!enemy.Alarm.Begin())
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
    }

    public void Tick(Enemy enemy)
    {
        if (enemy.Alarm == null)
        {
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
            return;
        }

        AlarmTickResult result = enemy.Alarm.Tick(Time.deltaTime);
        if (result != AlarmTickResult.Continue)
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
    }

    public void Exit(Enemy enemy)
    {
        enemy.Alarm?.Stop();
    }
}

using UnityEngine;

public class AlarmStateHandler : IEnemyStateHandler
{
    public void Enter(Enemy enemy, object context)
    {
        enemy.Movement?.StopMoving();

        if (enemy.Alarm == null)
        {
            Debug.LogError($"[{nameof(AlarmStateHandler)}] '{enemy.name}' entered RaiseAlarm without an {nameof(AlarmBehavior)}.");
            return;
        }

        enemy.Alarm.Trigger();
    }

    public void Tick(Enemy enemy)
    {
    }

    public void Exit(Enemy enemy)
    {
    }
}

using UnityEngine;

public class KnockedOutStateHandler : IEnemyStateHandler
{
    private float remainingDuration;

    public void Enter(Enemy enemy, object context)
    {
        enemy.Movement?.StopMoving();
        enemy.Chase?.StopChase();
        enemy.Patrol?.StopPatrol();

        if (context is float duration && duration > 0f)
            remainingDuration = duration;
        else
            remainingDuration = enemy.DefaultKnockoutDuration;

        enemy.TriggerKnockedOutAnimation();
    }

    public void Tick(Enemy enemy)
    {
        enemy.Movement?.StopMoving();

        remainingDuration -= Time.deltaTime;
        if (remainingDuration <= 0f)
        {
            enemy.TriggerRecoverAnimation();

            if (enemy.HasAssignedPost)
                enemy.ChangeState(EnemyState.CagePatrol);
            else
                enemy.ChangeState(EnemyState.Patrol);
        }
    }

    public void Exit(Enemy enemy)
    {
        enemy.SetKnockedOutEnded();
    }
}
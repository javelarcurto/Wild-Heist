public interface IEnemyStateHandler
{
    void Enter(Enemy enemy, object context);
    void Tick(Enemy enemy);
    void Exit(Enemy enemy);
}

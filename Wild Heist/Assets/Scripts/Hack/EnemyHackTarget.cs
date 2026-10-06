using UnityEngine;

[RequireComponent(typeof(Enemy))]
public class EnemyHackTarget : MonoBehaviour, IHackTarget
{
    [Tooltip("Only permanent disable is implemented for now.")]
    [SerializeField] private bool disablePermanently = true;

    private Enemy enemy;

    public bool CanReceiveHack => enemy != null && enemy.Kind == EnemyKind.Camera && !enemy.IsDisabled;

    private void Awake()
    {
        enemy = GetComponent<Enemy>();

        if (enemy.Kind != EnemyKind.Camera)
            Debug.LogError($"[{nameof(EnemyHackTarget)}] '{name}' is {enemy.Kind}. Only {EnemyKind.Camera} enemies can be hacked.");

        if (!disablePermanently)
            Debug.LogError($"[{nameof(EnemyHackTarget)}] '{name}': temporary disable is not implemented yet; hack will disable permanently.");
    }

    public void ApplyHack(GameObject hacker)
    {
        if (!CanReceiveHack)
            return;

        enemy.SetDisabled(true);
    }
}

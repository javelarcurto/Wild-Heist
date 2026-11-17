using UnityEngine;

public class PuzzleCameras : MonoBehaviour, IHackTarget
{
    [SerializeField] private Enemy[] enemies;

    public bool CanReceiveHack => true;

    public void ApplyHack(GameObject hacker)
    {
        if (!CanReceiveHack)
            return;

        foreach (Enemy enemy in enemies)
        {
            enemy.SetDisabled(!enemy.IsDisabled);
        }
    }
}

using UnityEngine;

public interface IHackTarget
{
    bool CanReceiveHack { get; }
    void ApplyHack(GameObject hacker);
}

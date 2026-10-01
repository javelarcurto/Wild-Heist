using UnityEngine;

[RequireComponent(typeof(DoorController))]
public class DoorHackTarget : MonoBehaviour, IHackTarget
{
    private DoorController door;

    public bool CanReceiveHack => door != null && door.IsLocked;

    private void Awake()
    {
        door = GetComponent<DoorController>();
    }

    public void ApplyHack(GameObject hacker)
    {
        door.Unlock();
    }
}

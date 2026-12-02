using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(NetworkTransform))]
[RequireComponent(typeof(NetworkRigidbody))]
public class Rope : Carryable
{
    private bool canDrop = false;
    [SerializeField] private RopeTrigger trigger;
    public override void Drop(Vector3 dropPosition, Quaternion dropRotation)
    {
        base.Drop(dropPosition, dropRotation);
        if (canDrop)
        {
            Debug.Log("Rope Dropped");            
            trigger.ThrowRope();
            Destroy(gameObject);
        }
    }

    public void ToggleDrop(bool drop, RopeTrigger trigger)
    {
        Debug.Log("Rope found: " + drop);
        canDrop = drop;
        this.trigger = trigger;
    }
}

using UnityEngine;

/// <summary>Optional volume that unlocks a dialogue special when the infiltrator stands inside.</summary>
[RequireComponent(typeof(Collider))]
public class DialogueContextVolume : MonoBehaviour
{
    [SerializeField] private Collider volumeCollider;

    private void Awake()
    {
        if (volumeCollider == null)
            volumeCollider = GetComponent<Collider>();

        if (volumeCollider == null)
            Debug.LogError($"[{nameof(DialogueContextVolume)}] '{name}' needs a Collider assigned.");
    }

    public bool ContainsPoint(Vector3 worldPosition)
    {
        if (volumeCollider == null)
            return false;

        Vector3 closest = volumeCollider.ClosestPoint(worldPosition);
        return (closest - worldPosition).sqrMagnitude < 0.0001f;
    }
}

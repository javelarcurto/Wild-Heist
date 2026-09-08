using UnityEngine;

public abstract class Movement : MonoBehaviour
{
    [SerializeField] protected float speed = 3.5f;

    public float Speed => speed;

    public abstract void Walk(Vector3 destination);
}

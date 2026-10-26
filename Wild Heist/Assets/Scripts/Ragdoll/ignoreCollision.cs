using UnityEngine;

public class ignoreCollision : MonoBehaviour
{
    [SerializeField]
    Collider thisCollider;
    [SerializeField]
    Collider[] colliderToIgnore; 
    void Start()
    {
        foreach(Collider otherCollider in colliderToIgnore)
        {
            Physics.IgnoreCollision(thisCollider,otherCollider,true);
        }
    }

   
}

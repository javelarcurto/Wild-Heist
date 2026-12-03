using UnityEngine;
using UnityEngine.Assertions.Must;

public class ragdollActive : MonoBehaviour
{

    [SerializeField] GameObject [] joints;
    [SerializeField] Animator animator;
    [SerializeField] bool die= false;
    void Awake()
    {
        foreach(GameObject joint in joints)
        {
            joint.GetComponent<Rigidbody>().isKinematic= true;
        }

        
    }

    void Update()
    {
        if (die!)
        {
            Die();
        }
    }
    public void Die()
    {   
        animator.enabled=false;
        foreach(GameObject joint in joints)
        {
            joint.GetComponent<Rigidbody>(). isKinematic= false;
        }
        Debug.Log("RagdollAtivado");
    }
    public void Live()
    {
    {   
        animator.enabled=true;
        foreach(GameObject joint in joints)
        {
            joint.GetComponent<Rigidbody>(). isKinematic= true;
        }
    }
    }

 
}

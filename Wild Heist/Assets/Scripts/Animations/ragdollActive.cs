using UnityEngine;
using UnityEngine.Assertions.Must;

public class ragdollActive : MonoBehaviour
{

    [SerializeField] GameObject [] joints;
    [SerializeField] Animator animator;
    [SerializeField] bool die= false;
    Vector3 [] posicao;
    void Awake()
    {
        foreach(GameObject joint in joints)
        {
            joint.GetComponent<Rigidbody>().isKinematic= true;
            
        }
        posicao= new Vector3[joints.Length];
       
        for (int i = 0; i < joints.Length; i++)
        {
            posicao[i]= joints[i].transform.localPosition;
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
        
        for (int i = 0; i < joints.Length; i++)
        {
            joints[i].transform.localPosition= posicao[i];
        }
        

    }
    }

 
}

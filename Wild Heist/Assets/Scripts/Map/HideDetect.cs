using UnityEngine;

public class HideDetect : MonoBehaviour
{
    public Collider boxCollider{ get; private set;}

        void Start()
        {
                boxCollider = GetComponent<Collider>();
        }
        public void OnTriggerEnter(Collider other)
        {
            if (other.gameObject.CompareTag("Player"))
            {
             //   boxCollider.enabled = false;
            }
        }
            
        public void OnTriggerExit(Collider other)
        {
            if (other.gameObject.CompareTag("Player"))
            {
                boxCollider.enabled = true;
            }
        }
}

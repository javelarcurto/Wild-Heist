using UnityEngine;

public class KeyHold : HoldInteractable
{
    public void Awake()
    {
        isInteractable = false;
    }


    public void OnTriggerEnter (Collider other)
    {

        if(other.gameObject.CompareTag("Player") && other.gameObject.CompareTag("Key"))
        {
            isInteractable = true;
        }
    }

        public void OnTriggerExit (Collider other)
    {
        if(other.gameObject.CompareTag("Player") || other.gameObject.CompareTag("Key") )
        {
            isInteractable = false;
        }
    }

}

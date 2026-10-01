using UnityEngine;
using UnityEngine.Events;

public class KeyHold : HoldInteractable
{   
    public GameObject door;
    public GameObject lockDoor;
    public GameObject key;


    public void Awake()
    {
        isInteractable = false;
    }
    public UnityEvent<GameObject> OnHoldCompleted => onHoldCompleted;

        public override void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
            return;
            Destroy(door);
        onHoldCompleted?.Invoke(interactor);
    }


    public void OnTriggerEnter (Collider other)
    {

        if(other.gameObject.CompareTag("Key"))
        {
            isInteractable = true;
            key = other.gameObject;
            key.transform.position = lockDoor.transform.position;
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

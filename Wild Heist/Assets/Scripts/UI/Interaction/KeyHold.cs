using UnityEngine;
using UnityEngine.Events;

public class KeyHold : HoldInteractable
{   
    public GameObject door;
    public GameObject lockDoor;
    public Rigidbody  key;

    private bool cntrlDoor;


    public void Awake()
    {
        isInteractable = false;
    }
        public void Start()
    {
        isInteractable = false;
        Debug.Log(isInteractable);
    }
    public UnityEvent<GameObject> OnHoldCompleted => onHoldCompleted;

        public override void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
            return;
            Destroy(door);
            Destroy(key.gameObject);
        onHoldCompleted?.Invoke(interactor);
    }


    public void OnTriggerEnter (Collider other)
    {
        if(other.gameObject.CompareTag("Key"))
        {
            isInteractable = true;
            key = other.GetComponent<Rigidbody>();

            if (key != null)
            {
                key.useGravity = false;
                key.isKinematic = true; 
                key.transform.position = lockDoor.transform.position;
                key.transform.rotation = lockDoor.transform.rotation * Quaternion.Euler(0f, 90f, 0f);
            }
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

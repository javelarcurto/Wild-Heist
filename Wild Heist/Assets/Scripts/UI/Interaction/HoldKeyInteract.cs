using UnityEngine;

public class HoldKeyInteract : HoldInteractable
{
    [Header("Key & Door References")]
    public GameObject door;
    public GameObject lockDoor;
    public Rigidbody key;

    private Collider isColilder;
    private bool cntrlDoor;

    public  void Awake()
    {
        IsInteractable = false;
        isColilder = GetComponent<Collider>();
    }

    public void Start()
    {
        IsInteractable = false;
    }

    public override void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
            return;

        if (door != null)
        {
            Destroy(door);
        }

        if (key != null)
        {
            Destroy(key.gameObject);
            isColilder.isTrigger = false;
        }

        base.Interact(interactor);
    }

    public void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.CompareTag("Key"))
        {
            IsInteractable = true;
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

    public void OnTriggerExit(Collider other)
    {
        if (other.gameObject.CompareTag("Player") || other.gameObject.CompareTag("Key"))
        {
            IsInteractable = false;
        }
    }
}

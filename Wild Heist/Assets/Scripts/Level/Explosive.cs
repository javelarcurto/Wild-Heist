using UnityEngine;
using Unity.Netcode;

public class Explosive : NetworkBehaviour
{
    [SerializeField] private GameObject explosion;

    private ExplosiveTarget target;
    [SerializeField] private Interactable interactable;
    private HoldInteractable holdInteractable;


    private void Awake()
    {
        holdInteractable = GetComponent<HoldInteractable>();
    }
    public void ReadyExplosive(ExplosiveTarget t)
    {
        target = t;
        Debug.Log(t.name);
        if (interactable != null)
        {
            //interactable.enabled = false;
            t.RequestExplosiveEnter(this);
            interactable.OnInteracted.AddListener(Detonate);
        }

        if (holdInteractable != null)
        {
            holdInteractable.enabled = true;
            holdInteractable.OnHoldCompleted.AddListener(Detonate);
            print(holdInteractable.OnHoldCompleted);
        }
    }

    public void DisableExplosive(ExplosiveTarget t)
    {
        target = null;

        if (interactable != null)
        {
            //interactable.enabled = true;
            t.RequestExplosiveExit(this);
            interactable.OnInteracted.RemoveListener(Detonate);
        }

        if (holdInteractable != null)
        {
            holdInteractable.enabled = false;
            holdInteractable.OnHoldCompleted.RemoveListener(Detonate);
            print(holdInteractable.OnHoldCompleted);
        }
    }

    public void Detonate(GameObject interactor)
    {
        if (!target.CanDetonate())
            return;
        Instantiate(explosion, transform.position, Quaternion.identity);
        Destroy(gameObject);
        target.RequestDetonate();
    }
    public void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("ExplosiveRange"))
        {
            if (other.TryGetComponent<ExplosiveTarget>(out ExplosiveTarget t))
            {
                print("Enter");
                ReadyExplosive(t);
            }
            else
            {
                Debug.LogError(other.name + " has no ExplosiveTarget");
            }
        }
    }

    public void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("ExplosiveRange"))
        {
            if (other.TryGetComponent<ExplosiveTarget>(out ExplosiveTarget t))
            {
                print("Exit");
                DisableExplosive(t);
            }
        }
    }
}

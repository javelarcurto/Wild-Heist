using UnityEngine;
using Unity.Netcode;

public class Explosive : NetworkBehaviour
{
    [SerializeField] private GameObject explosion;
    public GameObject Explosion => explosion;

    private ExplosiveTarget target;
    [SerializeField] private Interactable interactable;
    private HoldInteractable holdInteractable;

    private void Awake()
    {
        holdInteractable = GetComponent<HoldInteractable>();
        if (interactable == null)
            interactable = GetComponent<Interactable>();
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();

        if (target != null)
        {
            target.RequestExplosiveExit(this);
            target = null;
        }

        if (interactable != null)
            interactable.OnInteracted.RemoveListener(Detonate);

        if (holdInteractable != null)
            holdInteractable.OnHoldCompleted.RemoveListener(Detonate);
    }

    public void ReadyExplosive(ExplosiveTarget t)
    {
        target = t;
        Debug.Log(t != null ? t.name : "null target");

        if (t != null && explosion != null)
            t.RegisterExplosionPrefab(explosion);

        if (interactable != null)
        {
            if (t != null)
                t.RequestExplosiveEnter(this);

            interactable.OnInteracted.RemoveListener(Detonate);
            interactable.OnInteracted.AddListener(Detonate);
        }

        if (holdInteractable != null)
        {
            holdInteractable.enabled = true;
            holdInteractable.OnHoldCompleted.RemoveListener(Detonate);
            holdInteractable.OnHoldCompleted.AddListener(Detonate);
            print(holdInteractable.OnHoldCompleted);
        }
    }

    public void DisableExplosive(ExplosiveTarget t)
    {
        if (interactable != null)
        {
            if (t != null)
                t.RequestExplosiveExit(this);

            interactable.OnInteracted.RemoveListener(Detonate);
        }

        if (holdInteractable != null)
        {
            holdInteractable.enabled = false;
            holdInteractable.OnHoldCompleted.RemoveListener(Detonate);
            print(holdInteractable.OnHoldCompleted);
        }

        if (target == t)
            target = null;
    }

    public void Detonate(GameObject interactor)
    {
        if (target == null || !target.CanDetonate())
            return;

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

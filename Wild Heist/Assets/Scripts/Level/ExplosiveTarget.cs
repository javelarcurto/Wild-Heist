using UnityEngine;
using Unity.Netcode;
using Unity.VisualScripting;

public class ExplosiveTarget : NetworkBehaviour
{
    [SerializeField] private GameObject target;
    [SerializeField] private int explosivesToDetonate = 4;
    [SerializeField] NetworkVariable<int> explosivesAround = new NetworkVariable<int>();
    NetworkVariable<bool> readyToDetonate = new NetworkVariable<bool>(false);
    public void ExplodeTarget()
    {
        Destroy(target);
        print("Exploded");
    }

    public void ExplosiveUpdate(int change)
    {
        explosivesAround.Value += change;
        readyToDetonate.Value = explosivesAround.Value >= explosivesToDetonate;
        Debug.Log(explosivesAround.Value + "/" + explosivesToDetonate);
    }

    public bool CanDetonate()
    {
        return readyToDetonate.Value;
    }
    
}

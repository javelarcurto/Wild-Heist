using UnityEngine;
using Unity.Netcode;
using Unity.VisualScripting;
using System.Collections.Generic;

public class ExplosiveTarget : NetworkBehaviour
{
    [SerializeField] private GameObject target;
    [SerializeField] private int explosivesToDetonate = 4;
    [SerializeField] List<Explosive> explosivesAround = new List<Explosive>();
    NetworkVariable<bool> readyToDetonate = new NetworkVariable<bool>(false);
    Explosive explosive;

    private void Awake()
    {
        explosivesAround = new List<Explosive>();
    }
    public void RequestDetonate()
    {
        if (IsServer)
            DetonateTarget();
        else
            RequestDetonateServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestDetonateServerRpc(RpcParams rpcParams = default)
    {
        DetonateTarget();
    }
    private void DetonateTarget()
    {
        foreach (Explosive i in explosivesAround)
        {
            Destroy(i.gameObject);
        }
        Destroy(target);
        print("Exploded");
    }

    public void RequestExplosiveEnter(Explosive explosive)
    {
        this.explosive = explosive;
        if (IsServer)
            ExplosiveEnter();
        else
            RequestExplosiveEnterServerRpc();
    }

    public void RequestExplosiveExit(Explosive explosive)
    {
        this.explosive = explosive;
        if (IsServer)
            ExplosiveExit();
        else
            RequestExplosiveExitServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestExplosiveEnterServerRpc(RpcParams rpcParams = default)
    {
        ExplosiveEnter();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestExplosiveExitServerRpc(RpcParams rpcParams = default)
    {
        ExplosiveExit();
    }

    private void ExplosiveEnter()
    {
        if (explosivesAround.Contains(explosive))
        {
            readyToDetonate.Value = explosivesAround.Count >= explosivesToDetonate;
            return;
        }
        explosivesAround.Add(explosive);
        readyToDetonate.Value = explosivesAround.Count >= explosivesToDetonate;
        Debug.Log(explosivesAround + "/" + explosivesToDetonate);
    }

    private void ExplosiveExit()
    {
        explosivesAround.Remove(explosive);
        readyToDetonate.Value = explosivesAround.Count >= explosivesToDetonate;
        Debug.Log(explosivesAround + "/" + explosivesToDetonate);
    }

    public bool CanDetonate()
    {
        return readyToDetonate.Value;
    }
    
}

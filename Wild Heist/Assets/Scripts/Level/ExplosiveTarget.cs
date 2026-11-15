using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class ExplosiveTarget : NetworkBehaviour
{
    [SerializeField] private GameObject target;
    [SerializeField] private GameObject explosion;
    [SerializeField] private int explosivesToDetonate = 4;
    [SerializeField] private List<Explosive> explosivesAround = new List<Explosive>();

    private readonly NetworkVariable<bool> readyToDetonate = new NetworkVariable<bool>(false);
    private readonly NetworkVariable<bool> isDetonated = new NetworkVariable<bool>(false);

    private GameObject cachedExplosionPrefab;

    private void Awake()
    {
        if (explosivesAround == null)
            explosivesAround = new List<Explosive>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        isDetonated.OnValueChanged += HandleDetonatedChanged;

        if (isDetonated.Value)
            ApplyDetonatedState();
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
        isDetonated.OnValueChanged -= HandleDetonatedChanged;
    }

    private void HandleDetonatedChanged(bool previousValue, bool newValue)
    {
        if (newValue)
            ApplyDetonatedState();
    }

    private void ApplyDetonatedState()
    {
        if (target != null && target != gameObject)
            Destroy(target);

        if (TryGetComponent<Collider>(out var col))
            col.enabled = false;
    }

    public void RegisterExplosionPrefab(GameObject prefab)
    {
        if (prefab != null && cachedExplosionPrefab == null)
            cachedExplosionPrefab = prefab;
    }

    public void RequestDetonate()
    {
        if (isDetonated.Value)
            return;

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
        if (!IsServer || isDetonated.Value)
            return;

        isDetonated.Value = true;
        readyToDetonate.Value = false;

        explosivesAround.RemoveAll(e => e == null);

        List<Vector3> explosionPositions = new List<Vector3>();
        foreach (Explosive exp in explosivesAround)
        {
            if (exp != null)
            {
                explosionPositions.Add(exp.transform.position);
                if (cachedExplosionPrefab == null && exp.Explosion != null)
                    cachedExplosionPrefab = exp.Explosion;
            }
        }

        if (explosionPositions.Count == 0)
            explosionPositions.Add(transform.position);

        DetonateTargetRpc(explosionPositions.ToArray());

        foreach (Explosive exp in explosivesAround)
        {
            if (exp != null && exp.gameObject != null)
            {
                if (exp.NetworkObject != null && exp.NetworkObject.IsSpawned)
                    exp.NetworkObject.Despawn(true);
                
                else
                    Destroy(exp.gameObject);
            }
        }
        explosivesAround.Clear();

        if (target != null && target == gameObject)
        {
            if (NetworkObject != null && NetworkObject.IsSpawned)
                NetworkObject.Despawn(true);
            
            else
                Destroy(gameObject);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void DetonateTargetRpc(Vector3[] explosionPositions)
    {
        ApplyDetonatedState();

        GameObject prefabToSpawn = GetExplosionPrefab();
        if (prefabToSpawn != null && explosionPositions != null)
        {
            for (int i = 0; i < explosionPositions.Length; i++)
            {
                Instantiate(prefabToSpawn, explosionPositions[i], Quaternion.identity);
            }
        }

        print("Exploded");
    }

    public void RequestExplosiveEnter(Explosive exp)
    {
        if (exp == null)
            return;

        RegisterExplosionPrefab(exp.Explosion);

        if (IsServer)
            ExplosiveEnter(exp);
        else
            RequestExplosiveEnterServerRpc(exp);
    }

    public void RequestExplosiveExit(Explosive exp)
    {
        if (exp == null)
            return;

        if (IsServer)
            ExplosiveExit(exp);
        else
            RequestExplosiveExitServerRpc(exp);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestExplosiveEnterServerRpc(NetworkBehaviourReference explosiveRef, RpcParams rpcParams = default)
    {
        if (explosiveRef.TryGet(out Explosive exp))
        {
            ExplosiveEnter(exp);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestExplosiveExitServerRpc(NetworkBehaviourReference explosiveRef, RpcParams rpcParams = default)
    {
        if (explosiveRef.TryGet(out Explosive exp))
            ExplosiveExit(exp);
    }

    private void ExplosiveEnter(Explosive exp)
    {
        if (exp == null)
            return;

        RegisterExplosionPrefab(exp.Explosion);

        explosivesAround.RemoveAll(e => e == null);

        if (explosivesAround.Contains(exp))
        {
            readyToDetonate.Value = explosivesAround.Count >= explosivesToDetonate;
            return;
        }

        explosivesAround.Add(exp);
        readyToDetonate.Value = explosivesAround.Count >= explosivesToDetonate;
        Debug.Log(explosivesAround.Count + "/" + explosivesToDetonate);
    }

    private void ExplosiveExit(Explosive exp)
    {
        if (exp == null)
            return;

        explosivesAround.Remove(exp);
        explosivesAround.RemoveAll(e => e == null);
        readyToDetonate.Value = explosivesAround.Count >= explosivesToDetonate;
        Debug.Log(explosivesAround.Count + "/" + explosivesToDetonate);
    }

    public bool CanDetonate()
    {
        return !isDetonated.Value && readyToDetonate.Value;
    }

    private GameObject GetExplosionPrefab()
    {
        if (explosion != null)
            return explosion;

        if (cachedExplosionPrefab != null)
            return cachedExplosionPrefab;

        Explosive anyExplosive = FindAnyObjectByType<Explosive>();
        if (anyExplosive != null && anyExplosive.Explosion != null)
            return anyExplosive.Explosion;

        return null;
    }
}

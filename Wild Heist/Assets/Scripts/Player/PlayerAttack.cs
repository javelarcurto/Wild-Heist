using Unity.Netcode;
using UnityEngine;

public class PlayerAttack : NetworkBehaviour
{
    [Header("References")]
    private PlayerInputHandler inputHandler;
    private PlayerController playerController;

    [Header("Attack Settings")]
    [SerializeField] private GameObject attackPrefab;
    [SerializeField] private Transform attackSpawn;
    [SerializeField] private float attackDuration = 0.2f;
    [SerializeField] private float attackRecharge = 5f;

    private float timeAttack;
    private bool isAttack;
    private GameObject attack;

    private void Awake()
    {
        inputHandler = GetComponent<PlayerInputHandler>();
        playerController = GetComponent<PlayerController>();
    }

    private void Update()
    {
        timeAttack += Time.deltaTime;
        if (attack != null && attackDuration <= timeAttack)
            DespawnOrDestroyAttack();
        
        if (attackRecharge <= timeAttack)
            isAttack = true;
        
        if (!IsOwner)
            return;

        HandleAttackInput();
    }

    private void HandleAttackInput()
    {
        if (playerController != null)
        {
            if (playerController.IsImprisoned || playerController.IsInputBlocked || playerController.IsHidden)
                return;
        }

        if (inputHandler != null && inputHandler.ConsumeAttack())
        {
            if (attackPrefab != null)
            {
                Vector3 spawnPos = attackSpawn != null ? attackSpawn.position : transform.position + transform.forward * 1.5f + Vector3.up * 1f;
                Quaternion spawnRot = attackSpawn != null ? attackSpawn.rotation : transform.rotation;

                SubmitAttackServerRpc(spawnPos, spawnRot);
            }
        }
    }

    [ServerRpc]
    private void SubmitAttackServerRpc(Vector3 spawnPosition, Quaternion spawnRotation)
    {
        if (attackPrefab == null || !isAttack)
            return;

        isAttack = false;
        timeAttack = 0f;

        GameObject attackInstance = Instantiate(attackPrefab, spawnPosition, spawnRotation);
        attack = attackInstance;

        if (attackInstance.TryGetComponent<AttackArea>(out var attackArea))
            attackArea.SetOwner(this);

        if (attackInstance.TryGetComponent<NetworkObject>(out var netObject))
            netObject.Spawn();
    }

    public void NotifyBreakableDestroyedServer(GameObject target)
    {
        if (!IsServer || target == null)
            return;

        if (target.TryGetComponent<NetworkObject>(out var netObj) && netObj.IsSpawned)
        {
            netObj.Despawn(true);
            return;
        }

        Vector3 targetPosition = target.transform.position;
        string targetName = target.name;
        Destroy(target);

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && IsSpawned)
            DestroyBreakableClientRpc(targetPosition, targetName);
    }

    [Rpc(SendTo.NotServer)]
    private void DestroyBreakableClientRpc(Vector3 position, string objectName)
    {
        Collider[] hits = Physics.OverlapSphere(position, 0.5f, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < hits.Length; i++)
        {
            GameObject candidate = hits[i].gameObject;
            if (candidate != null && candidate.name == objectName && (candidate.transform.position - position).sqrMagnitude < 0.05f)
            {
                Destroy(candidate);
                return;
            }

            Transform parent = hits[i].transform.parent;
            if (parent != null && parent.name == objectName && (parent.position - position).sqrMagnitude < 0.05f)
            {
                Destroy(parent.gameObject);
                return;
            }
        }
    }

    private void DespawnOrDestroyAttack()
    {
        if (attack == null)
            return;

        if (attack.TryGetComponent<NetworkObject>(out var netObj) && netObj.IsSpawned)
            netObj.Despawn(true);
        else
            Destroy(attack);

        attack = null;
    }
}
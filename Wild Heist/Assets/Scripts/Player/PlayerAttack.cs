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
        if(attackDuration <= timeAttack)
        {
            Destroy(attack);
        }
        if(attackRecharge <= timeAttack)
        {
            isAttack = true;
        }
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
        if (attackPrefab != null)
        {
            if(isAttack == true)
            {
            isAttack = false;
            timeAttack =0;
            GameObject attackInstance = Instantiate(attackPrefab, spawnPosition, spawnRotation);
            attack = attackInstance;
            
            NetworkObject netObject = attackInstance.GetComponent<NetworkObject>();
            
            if (netObject != null)
            {
                netObject.Spawn();
            }
            }

        }
    }
}
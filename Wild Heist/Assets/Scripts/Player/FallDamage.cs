using Unity.Netcode;
using UnityEngine;

public class FallDamage : NetworkBehaviour
{
    private Rigidbody rb;
    private PlayerController playerController;

    [Header("Configurações de Queda")]
    [SerializeField] private float safeHeight = 3.0f;
    

    [Header("Configurações de Queda Pesada (Ragdoll/Stun)")]

    [Tooltip("Tempo que o jogador fica incapacitado/caído no chão.")]
    [SerializeField] private float upDelay = 2.0f;

    private float highestPoint;
    private bool isFalling;

    public ragdollActive ragdoll;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        playerController = GetComponent<PlayerController>();
        ragdoll = GetComponent<ragdollActive>();
    }

    private void Update()
    {

        if (!IsServer && !IsOwner) return;
        bool grounded = playerController != null && playerController.IsGrounded;

        if (!grounded)
        {
            if (!isFalling)
            {
                isFalling = true;
                highestPoint = transform.position.y;
            }
            else
            {
                if (transform.position.y > highestPoint)
                {
                    highestPoint = transform.position.y;
                }
            }
        }
        else
        {
            if (isFalling)
            {
                isFalling = false;
                CalculateFallDamage();
            }
        }
    }

    private void CalculateFallDamage()
    {
        float fallDistance = highestPoint - transform.position.y;

        if (fallDistance > safeHeight)
        {
            float excessHeight = fallDistance - safeHeight;
            if(fallDistance >= safeHeight)
            ApplyFallDamageServerRpc();
        }
    }

    [ServerRpc]
    private void ApplyFallDamageServerRpc()
    {
        FallTriggerClientRpc(true);
        StartCoroutine(RecoverFall());
    }

    [ClientRpc]
    private void FallTriggerClientRpc(bool activate)
    {
        if (activate)
        {
            Debug.Log("Ativando ragdoll / animação de queda pesada.");
            ragdoll.Die();
            rb.constraints = RigidbodyConstraints.FreezeAll;
        }
        else
        {
            Debug.Log("Levantando do ragdoll / restaurando controle.");
            ragdoll.Live();
            rb.constraints = RigidbodyConstraints.None;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
        }
    }

    private System.Collections.IEnumerator RecoverFall()
    {
        yield return new WaitForSeconds(upDelay);
        FallTriggerClientRpc(false);
    }
}
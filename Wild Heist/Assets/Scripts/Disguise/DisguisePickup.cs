using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Disfarce coletável posicionado no cenário.
/// O jogador coleta com a tecla E e o disfarce vai diretamente para o inventário exclusivo de disfarces do Papagaio.
/// </summary>
[RequireComponent(typeof(Collider))]
public class DisguisePickup : NetworkBehaviour, IInteractable
{
    [Header("Disguise Data")]
    [SerializeField] private DisguiseDefinition disguiseDefinition;
    [SerializeField] private int disguiseIdOverride = 0;
    [SerializeField] private string promptAction = "Pegar Disfarce";

    public int EffectiveDisguiseId => disguiseDefinition != null ? disguiseDefinition.DisguiseId : disguiseIdOverride;
    public string DisguiseName => disguiseDefinition != null ? disguiseDefinition.DisguiseName : $"Disfarce {EffectiveDisguiseId}";

    public string GetInteractionPrompt()
    {
        return $"{promptAction} ({DisguiseName})";
    }

    public bool CanInteract(GameObject interactor)
    {
        if (!enabled || !gameObject.activeInHierarchy)
            return false;

        if (EffectiveDisguiseId <= 0)
            return false;

        // O prompt aparece para qualquer jogador que se aproxime.
        // A validação de quem é o Papagaio ocorre apenas no Interact.
        return true;
    }

    public void Interact(GameObject interactor)
    {
        if (!enabled || !gameObject.activeInHierarchy)
            return;

        // Apenas o Papagaio (PlayerInfiltrator) pode efetivamente coletar o disfarce
        if (!PlayerInfiltrator.TryGetInfiltrator(interactor, out PlayerInfiltrator infiltrator))
            return;

        // Já possui esse disfarce
        if (infiltrator.HasDisguise(EffectiveDisguiseId))
            return;

        int disguiseId = EffectiveDisguiseId;
        if (disguiseId <= 0)
            return;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            if (IsServer)
            {
                CollectServer(infiltrator, disguiseId);
            }
            else
            {
                ulong netId = TryGetComponent<NetworkObject>(out var netObj) && netObj.IsSpawned ? netObj.NetworkObjectId : 0;
                infiltrator.RequestAddDisguiseRpc(disguiseId, netId);
            }
        }
        else
        {
            infiltrator.AddDisguiseServer(disguiseId);
            Destroy(gameObject);
        }
    }

    private void CollectServer(PlayerInfiltrator infiltrator, int disguiseId)
    {
        if (infiltrator == null)
            return;

        bool added = infiltrator.AddDisguiseServer(disguiseId);
        if (added)
        {
            if (TryGetComponent<NetworkObject>(out var netObj) && netObj.IsSpawned)
            {
                netObj.Despawn(true);
            }
            else
            {
                Destroy(gameObject);
            }
        }
    }
}

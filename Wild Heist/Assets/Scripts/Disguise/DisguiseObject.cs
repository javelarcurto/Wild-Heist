using Unity.Netcode;
using UnityEngine;
using WildHeist.Localization;

[RequireComponent(typeof(Collider))]
public class DisguiseObject : NetworkBehaviour, IInteractable
{
    [Header("Disguise Data")]
    [SerializeField] private DisguiseData disguiseDefinition;
    [SerializeField] private int disguiseIdOverride = 0;
    [SerializeField] private string promptAction = "";

    public int EffectiveDisguiseId => disguiseDefinition != null ? disguiseDefinition.DisguiseId : disguiseIdOverride;
    public string DisguiseName => disguiseDefinition != null ? disguiseDefinition.GetLocalizedDisguiseName() : LocalizationHelper.Format("Items", "DISGUISE_GENERIC", "Disguise {0}", EffectiveDisguiseId);

    public string GetInteractionPrompt()
    {
        string action = string.IsNullOrEmpty(promptAction) ? LocalizationHelper.GetUI("INTERACT_EQUIP_DISGUISE", "Equip Disguise") : LocalizationHelper.LocalizeInteractionPrompt(promptAction);
        return $"{action} ({DisguiseName})";
    }

    public bool CanInteract(GameObject interactor)
    {
        if (!enabled || !gameObject.activeInHierarchy)
            return false;

        if (EffectiveDisguiseId <= 0)
            return false;

        return true;
    }

    public void Interact(GameObject interactor)
    {
        if (!enabled || !gameObject.activeInHierarchy)
            return;

        if (!PlayerInfiltrator.TryGetInfiltrator(interactor, out PlayerInfiltrator infiltrator))
            return;

        if (infiltrator.HasDisguise(EffectiveDisguiseId))
            return;

        int disguiseId = EffectiveDisguiseId;
        if (disguiseId <= 0)
            return;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            if (IsServer)
                CollectServer(infiltrator, disguiseId);
            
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
                netObj.Despawn(true);
            
            else
                Destroy(gameObject);
        }
    }
}
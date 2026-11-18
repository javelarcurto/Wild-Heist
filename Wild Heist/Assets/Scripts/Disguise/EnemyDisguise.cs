using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Permite ao Infiltrado (Papagaio) obter um disfarce a partir de um inimigo nocauteado.
/// Apenas elegível quando o Enemy estiver em estado KnockedOut e ainda não tiver sido saqueado.
/// </summary>
[RequireComponent(typeof(Enemy))]
public class EnemyDisguise : NetworkBehaviour, IInteractable
{
    [Header("Disguise Data")]
    [SerializeField] private DisguiseDefinition disguiseDefinition;
    [SerializeField] private int disguiseIdOverride = 0;
    [SerializeField] private string promptAction = "Roubar Disfarce";

    private readonly NetworkVariable<bool> isStripped = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private bool localIsStripped = false;
    private Enemy enemy;

    public int EffectiveDisguiseId => disguiseDefinition != null ? disguiseDefinition.DisguiseId : disguiseIdOverride;
    public string DisguiseName => disguiseDefinition != null ? disguiseDefinition.DisguiseName : $"Disfarce {EffectiveDisguiseId}";
    public bool IsStripped => IsSpawned ? isStripped.Value : localIsStripped;

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
    }

    public string GetInteractionPrompt()
    {
        return $"{promptAction} ({DisguiseName})";
    }

    private PlayerInfiltrator ResolveInfiltrator(GameObject interactor)
    {
        if (interactor != null)
        {
            var inf = interactor.GetComponentInParent<PlayerInfiltrator>() ?? interactor.GetComponentInChildren<PlayerInfiltrator>();
            if (inf != null)
                return inf;
        }

        return Object.FindAnyObjectByType<PlayerInfiltrator>();
    }

    public bool CanInteract(GameObject interactor)
    {
        if (!enabled || !gameObject.activeInHierarchy)
            return false;

        if (IsStripped || enemy == null || enemy.IsDisabled)
            return false;

        if (enemy.CurrentState != EnemyState.KnockedOut)
            return false;

        if (EffectiveDisguiseId <= 0)
            return false;

        PlayerInfiltrator infiltrator = ResolveInfiltrator(interactor);
        if (infiltrator == null)
            return false;

        // Se o Infiltrado já tem esse disfarce, não precisa roubar de novo
        if (infiltrator.HasDisguise(EffectiveDisguiseId))
            return false;

        return true;
    }

    public void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
            return;

        PlayerInfiltrator infiltrator = ResolveInfiltrator(interactor);
        if (infiltrator == null)
            return;

        int disguiseId = EffectiveDisguiseId;
        if (disguiseId <= 0)
            return;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            if (IsServer)
            {
                LootDisguiseServer(infiltrator);
            }
            else
            {
                RequestLootRpc();
            }
        }
        else
        {
            infiltrator.AddDisguiseServer(disguiseId);
            localIsStripped = true;
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestLootRpc(RpcParams rpcParams = default)
    {
        ulong senderId = rpcParams.Receive.SenderClientId;
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.ConnectedClients.TryGetValue(senderId, out var client) && client.PlayerObject != null)
        {
            PlayerInfiltrator infiltrator = ResolveInfiltrator(client.PlayerObject.gameObject);
            if (infiltrator != null)
            {
                LootDisguiseServer(infiltrator);
            }
        }
    }

    private void LootDisguiseServer(PlayerInfiltrator infiltrator)
    {
        if (IsStripped || enemy == null || enemy.CurrentState != EnemyState.KnockedOut)
            return;

        if (infiltrator == null)
            return;

        int disguiseId = EffectiveDisguiseId;
        if (disguiseId <= 0)
            return;

        bool added = infiltrator.AddDisguiseServer(disguiseId);
        if (added)
        {
            if (IsSpawned)
                isStripped.Value = true;
            else
                localIsStripped = true;
        }
    }
}

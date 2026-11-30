using Unity.Netcode;
using UnityEngine;

/// <summary>Server: um por cena de gameplay. Prende o jogador capturado, spawna a jaula e escala o guarda no posto.</summary>
public class PrisonSystem : NetworkBehaviour
{
    public static PrisonSystem Instance { get; private set; }

    private const float NavMeshSampleRadius = 2f;

    [Header("Cage")]
    [SerializeField] private NetworkObject cagePrefab;

    [Header("Guard Post")]
    [SerializeField, Min(0.1f)] private float patrolRadius = 4f;
    [SerializeField, Min(0.1f)] private float leashDistance = 12f;

    public float LeashDistance => leashDistance;
    public float PatrolRadius => patrolRadius;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError($"[{nameof(PrisonSystem)}] Duplicate instance on '{name}'. Keep one per gameplay scene.");
            return;
        }

        Instance = this;
    }

    public override void OnDestroy()
    {
        base.OnDestroy();

        if (Instance == this)
            Instance = null;
    }

    /// <summary>Server: drop, incapacidade, jaula e posto do guarda. False = não prendeu (guarda deve voltar a Patrol).</summary>
    public bool Imprison(Enemy guard, ulong clientId)
    {
        if (!IsServer)
            return false;

        if (guard == null)
        {
            Debug.LogError($"[{nameof(PrisonSystem)}] Imprison called with a null guard.");
            return false;
        }

        if (cagePrefab == null)
        {
            Debug.LogError($"[{nameof(PrisonSystem)}] '{name}' has no cage prefab. Assign {nameof(PrisonCage)} prefab in the Inspector.");
            return false;
        }

        if (NetworkManager == null || !NetworkManager.ConnectedClients.TryGetValue(clientId, out NetworkClient client))
        {
            Debug.LogError($"[{nameof(PrisonSystem)}] Client {clientId} is not connected. Cannot imprison.");
            return false;
        }

        if (client.PlayerObject == null || !client.PlayerObject.IsSpawned)
        {
            Debug.LogError($"[{nameof(PrisonSystem)}] Client {clientId} has no spawned player object.");
            return false;
        }

        NetworkObject playerObject = client.PlayerObject;
        if (!playerObject.TryGetComponent(out PlayerController playerController))
        {
            Debug.LogError($"[{nameof(PrisonSystem)}] '{playerObject.name}' has no {nameof(PlayerController)}.");
            return false;
        }

        if (playerController.IsImprisoned)
        {
            if (guard.HasAssignedPost && NpcArchetypeRules.AssignsToCage(guard.Archetype))
                guard.ChangeState(EnemyState.CagePatrol);
            else
                guard.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);

            return true;
        }

        if (playerObject.TryGetComponent(out PlayerCarry playerCarry))
            playerCarry.ForceDropServer();

        if (playerObject.TryGetComponent(out PlayerDrag playerDrag))
            playerDrag.ForceReleaseServer();

        playerController.SetImprisonedServer(true);

        Vector3 cagePosition = playerObject.transform.position;
        NetworkObject cageInstance = Instantiate(cagePrefab, cagePosition, Quaternion.identity);
        cageInstance.Spawn(true);

        if (!cageInstance.TryGetComponent(out PrisonCage cage))
        {
            Debug.LogError($"[{nameof(PrisonSystem)}] Cage prefab '{cagePrefab.name}' has no {nameof(PrisonCage)}. Despawning.");
            cageInstance.Despawn(true);
            playerController.SetImprisonedServer(false);
            return false;
        }

        DetachGuardFromCurrentPost(guard);
        cage.InitializeServer(playerObject, guard);
        cage.PinPrisonerServer();

        if (!NpcArchetypeRules.AssignsToCage(guard.Archetype))
        {
            cage.DetachGuard();
            ClearGuardPost(guard);
            guard.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
            TryTriggerDefeatIfAllImprisoned();
            return true;
        }

        bool hasPost = cage.TryBuildPatrolPath(patrolRadius, NavMeshSampleRadius);
        if (!hasPost)
        {
            Debug.LogError($"[{nameof(PrisonSystem)}] Could not sample four NavMesh points around cage at {cagePosition}. Guard returns to original route; player stays imprisoned.");
            cage.DetachGuard();
            ClearGuardPost(guard);
            guard.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
            TryTriggerDefeatIfAllImprisoned();
            return true;
        }

        AssignGuardPost(guard, cage);
        guard.ChangeState(EnemyState.CagePatrol);
        TryTriggerDefeatIfAllImprisoned();
        return true;
    }

    public void AssignGuardPost(Enemy guard, PrisonCage cage)
    {
        if (!IsServer || guard == null || cage == null)
            return;

        DetachGuardFromCurrentPost(guard);
        cage.AssignGuard(guard);
        guard.SetAssignedPost(cage);
    }

    private static void DetachGuardFromCurrentPost(Enemy guard)
    {
        if (guard.AssignedPost == null)
            return;

        PrisonCage previous = guard.AssignedPost;
        guard.ClearAssignedPost();
        previous.DetachGuard();
    }

    public void ClearGuardPost(Enemy guard)
    {
        if (!IsServer || guard == null)
            return;

        guard.ClearAssignedPost();
    }

    /// <summary>Server: contrato de soltura (hold hoje; minigame no futuro).</summary>
    public void ReleaseCageServer(PrisonCage cage)
    {
        if (!IsServer || cage == null)
            return;

        cage.ReleaseServer();
    }

    private void TryTriggerDefeatIfAllImprisoned()
    {
        if (PhaseObjectiveManager.Instance != null)
        {
            if (PhaseObjectiveManager.Instance.AreAllActivePlayersImprisonedServer())
            {
                PhaseObjectiveManager.Instance.TriggerDefeatServer("Toda a equipe foi capturada pelos guardas!");
                return;
            }
            return;
        }

        if (AvailableCharacterManager.Instance == null)
        {
            Debug.LogError($"[{nameof(PrisonSystem)}] Cannot check all-characters defeat: no {nameof(AvailableCharacterManager)} in the scene.");
            return;
        }

        if (!AvailableCharacterManager.Instance.AreAllCharactersImprisoned())
            return;

        if (NpcDefeatTransition.Instance == null)
        {
            Debug.LogError($"[{nameof(PrisonSystem)}] All characters are imprisoned but no {nameof(NpcDefeatTransition)} is in the scene. Add one and assign LobbyData.");
            return;
        }

        NpcDefeatTransition.Instance.TriggerDefeat("all characters imprisoned");
    }
}

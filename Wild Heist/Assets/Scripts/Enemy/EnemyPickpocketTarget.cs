using Unity.Netcode;
using UnityEngine;
using WildHeist.Localization;

[RequireComponent(typeof(Enemy))]
public class EnemyPickpocketTarget : NetworkBehaviour, IHoldInteractable
{
    #region Lifecycle & Properties

    [Header("Pickpocket Item")]
    [SerializeField] private ItemData stealableItem;
    [SerializeField] private GameObject itemVisualObject;

    [Header("Pickpocket Settings")]
    [SerializeField, Min(0.1f)] private float pickpocketDuration = 2.0f;
    [SerializeField, Min(0.5f)] private float maxDistance = 2.2f;
    [SerializeField, Range(5f, 175f)] private float maxBehindAngle = 70f;
    [SerializeField] private LayerMask obstructionMask = ~0;
    [SerializeField, Min(0.2f)] private float lineOfSightHeight = 1.1f;
    [SerializeField] private string promptFormat = "Pickpocket {0}";

    private readonly NetworkVariable<bool> isStolen = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<ulong> activeThiefNetId = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private Enemy enemy;
    private bool localIsStolen;
    public ItemData StealableItem => stealableItem;
    public GameObject ItemVisualObject => itemVisualObject;
    public bool HasStealableItem => stealableItem != null && stealableItem.ItemId > 0;
    public bool IsStolen => IsSpawned ? isStolen.Value : localIsStolen;
    public ulong ActiveThiefNetId => IsSpawned ? activeThiefNetId.Value : 0;
    public float HoldDuration => pickpocketDuration;
    public float MaxDistance => maxDistance;

    public event System.Action<bool> OnStolenStateChanged;

    public void SetStealableItem(ItemData item)
    {
        stealableItem = item;
        UpdateVisualState();
    }

    public void SetItemVisualObject(GameObject visualObject)
    {
        itemVisualObject = visualObject;
        UpdateVisualState();
    }

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
        UpdateVisualState();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        isStolen.OnValueChanged += HandleIsStolenChanged;
        UpdateVisualState();
    }

    public override void OnNetworkDespawn()
    {
        isStolen.OnValueChanged -= HandleIsStolenChanged;
        base.OnNetworkDespawn();
    }

    private void HandleIsStolenChanged(bool previous, bool current)
    {
        UpdateVisualState();
        OnStolenStateChanged?.Invoke(current);
    }

    private void UpdateVisualState()
    {
        if (itemVisualObject == null || !itemVisualObject.scene.IsValid())
            return;

        bool shouldShow = HasStealableItem && !IsStolen;
        if (itemVisualObject.activeSelf != shouldShow)
            itemVisualObject.SetActive(shouldShow);
    }

    public string GetInteractionPrompt()
    {
        if (!HasStealableItem)
            return string.Empty;

        return LocalizationHelper.FormatUI("INTERACT_PICKPOCKET_FORMAT", promptFormat, stealableItem.GetLocalizedName());
    }

    public bool CanInteract(GameObject interactor)
    {
        return CanPickpocket(interactor, allowCurrentThief: true, distanceMargin: 0.15f);
    }

    public void Interact(GameObject interactor)
    {
        if (interactor == null || !CanInteract(interactor))
            return;

        if (interactor.TryGetComponent<PlayerPickpocket>(out var pickpocket))
            pickpocket.CompletePickpocket(this);
    }

    #endregion
    #region Pickpocket Validation

    public bool CanStartPickpocketServer(GameObject interactor)
    {
        return CanPickpocket(interactor, allowCurrentThief: false, distanceMargin: 0.25f);
    }

    public bool CanContinuePickpocketServer(GameObject interactor)
    {
        return CanPickpocket(interactor, allowCurrentThief: true, distanceMargin: 0.4f);
    }

    public void BeginThiefServer(ulong thiefNetId)
    {
        if (!IsServer || !IsSpawned)
            return;

        activeThiefNetId.Value = thiefNetId;
    }

    public void ClearThiefServer(ulong thiefNetId)
    {
        if (!IsServer || !IsSpawned)
            return;

        if (activeThiefNetId.Value == thiefNetId)
            activeThiefNetId.Value = 0;
    }

    public bool TryCompleteStealServer(ulong thiefNetId)
    {
        if (!IsServer || !IsSpawned || IsStolen || !HasStealableItem)
            return false;

        if (activeThiefNetId.Value != 0 && activeThiefNetId.Value != thiefNetId)
            return false;

        isStolen.Value = true;
        activeThiefNetId.Value = 0;
        UpdateVisualState();
        return true;
    }

    private bool CanPickpocket(GameObject interactor, bool allowCurrentThief, float distanceMargin)
    {
        if (!enabled || !gameObject.activeInHierarchy || !IsSpawned)
            return false;

        if (!HasStealableItem || IsStolen || enemy == null || enemy.IsDisabled)
            return false;

        if (!IsValidGuardState(enemy.CurrentState))
            return false;

        if (interactor == null || !PlayerInfiltrator.IsInfiltrator(interactor))
            return false;

        if (interactor.TryGetComponent<PlayerController>(out var pc))
        {
            if (pc.IsImprisoned || pc.isHidde)
                return false;
        }
        else
        {
            return false;
        }

        if (interactor.TryGetComponent<PlayerCarry>(out var carry) && (carry.IsCarrying() || carry.IsCoopCarrying()))
            return false;

        if (!interactor.TryGetComponent<PlayerInventory>(out var inventory) || !inventory.CanStoreAdditionalItem(stealableItem))
            return false;

        ulong interactorNetId = interactor.TryGetComponent<NetworkObject>(out var netObj) ? netObj.NetworkObjectId : 0;
        if (interactorNetId == 0)
            return false;

        if (activeThiefNetId.Value != 0 && (!allowCurrentThief || activeThiefNetId.Value != interactorNetId))
            return false;

        return IsInValidBehindPosition(interactor.transform, distanceMargin);
    }

    private static bool IsValidGuardState(EnemyState state)
    {
        return state == EnemyState.Patrol
            || state == EnemyState.Investigate
            || state == EnemyState.CagePatrol
            || state == EnemyState.ReceiveReport;
    }

    #endregion
    #region Position Validation

    private bool IsInValidBehindPosition(Transform thiefTransform, float distanceMargin)
    {
        if (enemy.Detection != null && !enemy.Detection.SharesFloor(transform.position, thiefTransform.position))
            return false;

        Vector3 toThiefFlat = thiefTransform.position - transform.position;
        toThiefFlat.y = 0f;

        float allowedDistance = maxDistance + distanceMargin;
        if (toThiefFlat.sqrMagnitude > allowedDistance * allowedDistance || toThiefFlat.sqrMagnitude < 0.0001f)
            return false;

        Vector3 guardForwardFlat = transform.forward;
        guardForwardFlat.y = 0f;
        if (guardForwardFlat.sqrMagnitude < 0.0001f)
            return false;

        guardForwardFlat.Normalize();
        Vector3 dirToThief = toThiefFlat.normalized;

        float angleFromBack = Vector3.Angle(-guardForwardFlat, dirToThief);
        if (angleFromBack > maxBehindAngle)
            return false;

        if (enemy.Detection != null && enemy.Detection.DetectionShape == DetectionShapeType.Cone)
        {
            float halfViewAngle = enemy.Detection.ViewAngleDegrees * 0.5f;
            float angleFromFront = Vector3.Angle(guardForwardFlat, dirToThief);
            if (angleFromFront <= halfViewAngle)
                return false;
        }

        return !HasLineOfSightObstruction(thiefTransform);
    }

    #endregion
    #region Line Of Sight

    private bool HasLineOfSightObstruction(Transform thiefTransform)
    {
        Vector3 origin = transform.position + Vector3.up * lineOfSightHeight;
        Vector3 target = thiefTransform.position + Vector3.up * lineOfSightHeight;
        Vector3 delta = target - origin;
        float distance = delta.magnitude;
        if (distance <= 0.01f)
            return false;

        LayerMask mask = enemy.Detection != null ? enemy.Detection.ObstacleMask : obstructionMask;
        LayerMask seeThrough = enemy.Detection != null ? enemy.Detection.SeeThroughMask : 0;
        int effectiveMask = mask.value & ~seeThrough.value;
        if (effectiveMask == 0)
            return false;

        RaycastHit[] hits = Physics.RaycastAll(origin, delta / distance, distance, effectiveMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Transform hitTransform = hits[i].collider.transform;
            if (hitTransform == transform || hitTransform.IsChildOf(transform))
                continue;
            if (hitTransform == thiefTransform || hitTransform.IsChildOf(thiefTransform))
                continue;

            return true;
        }

        return false;
    }

    #endregion
}
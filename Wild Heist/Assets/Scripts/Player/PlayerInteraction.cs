using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInteraction : NetworkBehaviour
{
    #region Settings & References

    [Header("Detection Settings")]
    [SerializeField] private float interactionDistance = 3.5f;
    [SerializeField] private float detectionRadius = 0.35f;
    [SerializeField] private LayerMask interactLayer = ~0;
    [SerializeField] private LayerMask obstructionMask;
    [SerializeField] private float wallFlushSlack = 0.25f;
    [SerializeField] private float chestHeight = 1.0f;

    private IInteractable currentInteractable;
    private PlayerCarry playerCarry;
    private PlayerInputActions inputActions;
    private bool isHoldingInteract;
    private float holdTimer;
    private IHoldInteractable activeHoldInteractable;
    private PlayerNoiseEmitter noiseEmitter;
    private InteractionNoise activeHoldNoise;
    private PlayerSuspicion suspicion;
    private SuspiciousInteraction activeHoldSuspicion;
    private PlayerPickpocket playerPickpocket;

    public IInteractable CurrentInteractable => currentInteractable;
    public float InteractionDistance => interactionDistance;
    public bool IsHoldingInteract => isHoldingInteract;
    public float HoldProgress
    {
        get
        {
            if (activeHoldInteractable != null && activeHoldInteractable.HoldDuration > 0f)
                return Mathf.Clamp01(holdTimer / activeHoldInteractable.HoldDuration);

            return 0f;
        }
    }

    public event System.Action<IInteractable, bool> OnInteractionStateChanged;
    public event System.Action<float, bool> OnHoldProgressChanged;
    private PlayerController playerController;

    #endregion
    #region Network & Lifecycle

    private void Awake()
    {
        EnsureInteractLayers();
        EnsureObstructionMask();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        playerCarry = GetComponent<PlayerCarry>();
        playerController = GetComponent<PlayerController>();
        noiseEmitter = GetComponent<PlayerNoiseEmitter>();
        suspicion = GetComponent<PlayerSuspicion>();
        playerPickpocket = GetComponent<PlayerPickpocket>();

        if (playerController != null && playerController.IsLocallyControlled)
            EnableInput();
    }

    public override void OnGainedOwnership()
    {
        base.OnGainedOwnership();
        playerCarry = GetComponent<PlayerCarry>();
        playerController = GetComponent<PlayerController>();

        if (playerController != null && playerController.IsLocallyControlled)
            EnableInput();
            
        else
            DisableInput();
    }

    public override void OnLostOwnership()
    {
        base.OnLostOwnership();
        DisableInput();
        CancelHold();
        currentInteractable = null;
    }

    public void EnableInput()
    {
        if (inputActions == null)
        {
            inputActions = new PlayerInputActions();
            PlayerInputBindings.Register(inputActions);
            inputActions.Player.Interact.performed += HandleInteractPerformed;
            inputActions.Player.Interact.canceled += HandleInteractCanceled;
            inputActions.Enable();
        }
    }

    public void DisableInput()
    {
        if (inputActions != null)
        {
            inputActions.Player.Interact.performed -= HandleInteractPerformed;
            inputActions.Player.Interact.canceled -= HandleInteractCanceled;
            inputActions.Disable();
            inputActions.Dispose();
            inputActions = null;
        }
    }

    public override void OnNetworkDespawn()
    {
        DisableInput();
        CancelHold();
        currentInteractable = null;

        base.OnNetworkDespawn();
    }

    private void EnsureInteractLayers()
    {
        int enemiesLayer = LayerMask.NameToLayer("Enemies");
        if (enemiesLayer < 0)
            Debug.LogError($"[{nameof(PlayerInteraction)}] '{name}': project layer 'Enemies' is missing. NPC dialogue and guards will not be interactable.");
        else
            interactLayer |= 1 << enemiesLayer;

        int interactablesLayer = LayerMask.NameToLayer("Interactables");
        if (interactablesLayer < 0)
            Debug.LogError($"[{nameof(PlayerInteraction)}] '{name}': project layer 'Interactables' is missing.");
        else
            interactLayer |= 1 << interactablesLayer;

        int pushableLayer = LayerMask.NameToLayer("Pushable");
        if (pushableLayer < 0)
            Debug.LogError($"[{nameof(PlayerInteraction)}] '{name}': project layer 'Pushable' is missing.");
        else
            interactLayer |= 1 << pushableLayer;
    }

    private void EnsureObstructionMask()
    {
        int wallLayer = LayerMask.NameToLayer("Wall");
        if (wallLayer < 0)
            Debug.LogError($"[{nameof(PlayerInteraction)}] '{name}': project layer 'Wall' is missing. Interactions will not be blocked by walls.");
        else
            obstructionMask |= 1 << wallLayer;

        int groundLayer = LayerMask.NameToLayer("Ground");
        if (groundLayer < 0)
            Debug.LogError($"[{nameof(PlayerInteraction)}] '{name}': project layer 'Ground' is missing. Interactions will not be blocked by floors.");
        else
            obstructionMask |= 1 << groundLayer;
    }

    #endregion
    #region Detection & Hold Loop

    private void Update()
    {
        if (playerController == null)
            playerController = GetComponent<PlayerController>();

        if (playerController == null || !playerController.IsLocallyControlled)
            return;

        if (playerController.IsInputBlocked || playerController.IsImprisoned)
        {
            if (isHoldingInteract)
                CancelHold();
            return;
        }

        DetectInteractable();
        UpdateHoldInteraction();
    }

    public void DetectInteractable()
    {
        IInteractable previousInteractable = currentInteractable;
        IInteractable detected = null;

        Ray ray;
        Camera mainCam = Camera.main;
        if (mainCam != null)
            ray = mainCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        else
            ray = new Ray(transform.position + Vector3.up * chestHeight, transform.forward);

        float castDistance = interactionDistance + 3.0f;
        int aimMask = interactLayer | obstructionMask;

        RaycastHit[] hits = Physics.RaycastAll(ray, castDistance, aimMask, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        detected = FindUsableInteractableFromAim(hits);

        if (detected == null)
        {
            RaycastHit[] sphereHits = Physics.SphereCastAll(ray, detectionRadius, castDistance, interactLayer, QueryTriggerInteraction.Collide);
            System.Array.Sort(sphereHits, (a, b) => a.distance.CompareTo(b.distance));
            detected = FindUsableInteractableFromSphere(sphereHits, ray.origin);
        }

        currentInteractable = detected;

        bool isCarrying = playerCarry != null && playerCarry.IsCarrying();

        if (currentInteractable != previousInteractable)
        {
            if (isHoldingInteract
                && !IsCarriedObjectHoldInteractable(activeHoldInteractable)
                && (currentInteractable as IHoldInteractable) != activeHoldInteractable)
                CancelHold();

            OnInteractionStateChanged?.Invoke(currentInteractable, isCarrying);
        }
    }

    private IInteractable FindUsableInteractableFromAim(RaycastHit[] hits)
    {
        for (int i = 0; i < hits.Length; i++)
        {
            Collider hitCollider = hits[i].collider;
            if (hitCollider == null)
                continue;

            if (IsSelfCollider(hitCollider))
                continue;

            IInteractable candidate = ResolveBestInteractable(hitCollider);
            if (candidate != null)
            {
                if (!IsWithinInteractionRange(candidate, hits[i]))
                    continue;

                if (!HasClearChestLineOfSight(hits[i].point, candidate))
                    return null;

                return candidate;
            }

            if (!IsObstructionCollider(hitCollider))
                continue;

            IInteractable flushCandidate = FindFlushInteractableBeyondWall(hits, i, hitCollider, hits[i].distance);
            if (flushCandidate != null)
                return flushCandidate;

            return null;
        }

        return null;
    }

    private IInteractable FindUsableInteractableFromSphere(RaycastHit[] hits, Vector3 aimOrigin)
    {
        for (int i = 0; i < hits.Length; i++)
        {
            Collider hitCollider = hits[i].collider;
            if (hitCollider == null)
                continue;

            if (IsSelfCollider(hitCollider))
                continue;

            IInteractable candidate = ResolveBestInteractable(hitCollider);
            if (candidate == null)
                continue;

            if (!IsWithinInteractionRange(candidate, hits[i]))
                continue;

            if (IsAimPathBlocked(aimOrigin, hits[i].point, hits[i].distance, candidate))
                continue;

            if (!HasClearChestLineOfSight(hits[i].point, candidate))
                continue;

            return candidate;
        }

        return null;
    }

    private IInteractable FindFlushInteractableBeyondWall(
        RaycastHit[] hits,
        int wallHitIndex,
        Collider wallCollider,
        float wallDistance)
    {
        float flushLimit = wallDistance + wallFlushSlack;

        for (int i = wallHitIndex + 1; i < hits.Length; i++)
        {
            if (hits[i].distance > flushLimit)
                break;

            Collider hitCollider = hits[i].collider;
            if (hitCollider == null || IsSelfCollider(hitCollider))
                continue;

            IInteractable candidate = ResolveBestInteractable(hitCollider);
            if (candidate == null)
                continue;

            if (!BelongsToInteractable(wallCollider, candidate))
                continue;

            if (!IsWithinInteractionRange(candidate, hits[i]))
                continue;

            if (!HasClearChestLineOfSight(hits[i].point, candidate))
                return null;

            return candidate;
        }

        return null;
    }

    private bool IsWithinInteractionRange(IInteractable candidate, RaycastHit hit)
    {
        if (!(candidate is Component candidateComponent))
            return true;

        float distanceToHit = hit.distance;
        float distanceToPoint = Vector3.Distance(transform.position, hit.point);
        float distanceToPivot = Vector3.Distance(transform.position, candidateComponent.transform.position);
        float distanceToCollider = hit.collider != null
            ? Vector3.Distance(transform.position, hit.collider.ClosestPoint(transform.position))
            : float.MaxValue;

        float effectiveDistance = Mathf.Min(distanceToHit, distanceToPoint, distanceToPivot, distanceToCollider);
        return effectiveDistance <= interactionDistance + 1.2f;
    }

    private bool IsAimPathBlocked(
        Vector3 origin,
        Vector3 targetPoint,
        float targetDistance,
        IInteractable candidate)
    {
        if (obstructionMask.value == 0)
            return false;

        Vector3 delta = targetPoint - origin;
        float distance = delta.magnitude;
        if (distance <= 0.01f)
            return false;

        RaycastHit[] obstructionHits = Physics.RaycastAll(
            origin,
            delta / distance,
            Mathf.Min(distance, targetDistance),
            obstructionMask,
            QueryTriggerInteraction.Ignore);

        System.Array.Sort(obstructionHits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < obstructionHits.Length; i++)
        {
            Collider hitCollider = obstructionHits[i].collider;
            if (hitCollider == null || IsSelfCollider(hitCollider))
                continue;

            if (BelongsToInteractable(hitCollider, candidate))
                continue;

            return true;
        }

        return false;
    }

    private bool HasClearChestLineOfSight(Vector3 targetPoint, IInteractable candidate)
    {
        if (obstructionMask.value == 0)
            return true;

        Vector3 origin = transform.position + Vector3.up * chestHeight;
        Vector3 delta = targetPoint - origin;
        float distance = delta.magnitude;
        if (distance <= 0.01f)
            return true;

        RaycastHit[] obstructionHits = Physics.RaycastAll(
            origin,
            delta / distance,
            distance,
            obstructionMask,
            QueryTriggerInteraction.Ignore);

        System.Array.Sort(obstructionHits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < obstructionHits.Length; i++)
        {
            Collider hitCollider = obstructionHits[i].collider;
            if (hitCollider == null || IsSelfCollider(hitCollider))
                continue;

            if (BelongsToInteractable(hitCollider, candidate))
                continue;

            return false;
        }

        return true;
    }

    private bool IsSelfCollider(Collider hitCollider)
    {
        return hitCollider.transform.IsChildOf(transform) || hitCollider.gameObject == gameObject;
    }

    private bool IsObstructionCollider(Collider hitCollider)
    {
        return ((1 << hitCollider.gameObject.layer) & obstructionMask) != 0;
    }

    private static bool BelongsToInteractable(Collider hitCollider, IInteractable candidate)
    {
        if (!(candidate is Component candidateComponent))
            return false;

        Transform candidateTransform = candidateComponent.transform;
        Transform hitTransform = hitCollider.transform;

        if (hitTransform == candidateTransform
            || hitTransform.IsChildOf(candidateTransform)
            || candidateTransform.IsChildOf(hitTransform))
            return true;

        NetworkObject candidateNet = candidateComponent.GetComponentInParent<NetworkObject>();
        NetworkObject hitNet = hitCollider.GetComponentInParent<NetworkObject>();
        return candidateNet != null && hitNet != null && candidateNet == hitNet;
    }

    private IInteractable ResolveBestInteractable(Collider hitCollider)
    {
        if (hitCollider == null)
            return null;

        IInteractable fallback = null;

        IInteractable[] parentInteractables = hitCollider.GetComponentsInParent<IInteractable>(true);
        if (TryPickFromArray(parentInteractables, ref fallback, out IInteractable priority))
            return priority;

        IInteractable[] localInteractables = hitCollider.GetComponents<IInteractable>();
        if (TryPickFromArray(localInteractables, ref fallback, out priority))
            return priority;

        IInteractable[] childInteractables = hitCollider.GetComponentsInChildren<IInteractable>(true);
        if (TryPickFromArray(childInteractables, ref fallback, out priority))
            return priority;

        return fallback;
    }

    private bool TryPickFromArray(IInteractable[] candidates, ref IInteractable fallback, out IInteractable priority)
    {
        priority = null;
        if (candidates == null)
            return false;

        for (int i = 0; i < candidates.Length; i++)
        {
            IInteractable candidate = candidates[i];
            if (candidate == null || !candidate.CanInteract(gameObject))
                continue;

            if (candidate is EnemyPickpocketTarget)
            {
                priority = candidate;
                return true;
            }

            if (fallback == null)
                fallback = candidate;
        }

        return false;
    }

    private void UpdateHoldInteraction()
    {
        if (!isHoldingInteract || activeHoldInteractable == null)
            return;

        bool isCarriedTarget = IsCarriedObjectHoldInteractable(activeHoldInteractable);

        if (!isCarriedTarget && (currentInteractable == null || (currentInteractable as IHoldInteractable) != activeHoldInteractable))
        {
            CancelHold();
            return;
        }

        if (!activeHoldInteractable.CanInteract(gameObject))
        {
            CancelHold();
            return;
        }

        float duration = Mathf.Max(0.01f, activeHoldInteractable.HoldDuration);
        holdTimer += Time.deltaTime;
        float progress = Mathf.Clamp01(holdTimer / duration);

        OnHoldProgressChanged?.Invoke(progress, true);

        if (progress >= 1f)
            CompleteHold();
    }

    #endregion
    #region Interaction Execution

    private void HandleInteractPerformed(InputAction.CallbackContext context)
    {
        if (playerController == null)
            playerController = GetComponent<PlayerController>();

        if (playerController == null || !playerController.IsLocallyControlled || playerController.IsInputBlocked || playerController.IsImprisoned)
            return;

        InteractPressed();
    }

    private void HandleInteractCanceled(InputAction.CallbackContext context)
    {
        if (playerController == null)
            playerController = GetComponent<PlayerController>();

        if (playerController == null || !playerController.IsLocallyControlled)
            return;

        InteractReleased();
    }

    public void InteractPressed()
    {
        if (currentInteractable != null && currentInteractable.CanInteract(gameObject))
        {
            if (currentInteractable is IHoldInteractable holdInteractable)
                BeginHoldInteractable(holdInteractable);
            
            else
            {
                SendInteractionNoise(ResolveInteractionNoise(currentInteractable), InteractionNoisePhase.Instant);
                SendSuspicion(ResolveSuspiciousInteraction(currentInteractable), InteractionNoisePhase.Instant);
                currentInteractable.Interact(gameObject);
            }

            return;
        }

        IHoldInteractable carriedHold = GetCarriedHoldInteractable();
        if (carriedHold != null)
            BeginHoldInteractable(carriedHold);
    }

    private void BeginHoldInteractable(IHoldInteractable holdInteractable)
    {
        isHoldingInteract = true;
        activeHoldInteractable = holdInteractable;
        holdTimer = 0f;
        OnHoldProgressChanged?.Invoke(0f, true);

        activeHoldNoise = ResolveInteractionNoise(holdInteractable);
        SendInteractionNoise(activeHoldNoise, InteractionNoisePhase.Begin);

        activeHoldSuspicion = ResolveSuspiciousInteraction(holdInteractable);
        SendSuspicion(activeHoldSuspicion, InteractionNoisePhase.Begin);

        if (holdInteractable is EnemyPickpocketTarget pickpocketTarget)
        {
            if (playerPickpocket == null)
                playerPickpocket = GetComponent<PlayerPickpocket>();
            playerPickpocket?.BeginPickpocket(pickpocketTarget);
        }
    }

    public IHoldInteractable GetCarriedHoldInteractable()
    {
        if (playerCarry == null || !playerCarry.IsCarrying())
            return null;

        Carryable carried = playerCarry.GetCarriedObject();
        if (carried == null)
            return null;

        IHoldInteractable hold = carried.GetComponent<IHoldInteractable>();
        if (hold != null && hold.CanInteract(gameObject))
            return hold;

        return null;
    }

    private bool IsCarriedObjectHoldInteractable(IHoldInteractable target)
    {
        if (target == null || playerCarry == null || !playerCarry.IsCarrying())
            return false;

        Carryable carried = playerCarry.GetCarriedObject();
        return carried != null && ReferenceEquals(carried.GetComponent<IHoldInteractable>(), target);
    }

    public void InteractReleased()
    {
        if (isHoldingInteract)
            CancelHold();
    }

    public void CancelHoldFromExternal()
    {
        CancelHold(notifyPickpocketServer: false);
    }

    private void CancelHold(bool notifyPickpocketServer = true)
    {
        if (!isHoldingInteract && activeHoldInteractable == null)
            return;

        if (notifyPickpocketServer && activeHoldInteractable is EnemyPickpocketTarget)
        {
            if (playerPickpocket == null)
                playerPickpocket = GetComponent<PlayerPickpocket>();
            playerPickpocket?.CancelPickpocket();
        }

        SendInteractionNoise(activeHoldNoise, InteractionNoisePhase.Cancel);
        activeHoldNoise = null;

        SendSuspicion(activeHoldSuspicion, InteractionNoisePhase.Cancel);
        activeHoldSuspicion = null;

        isHoldingInteract = false;
        activeHoldInteractable = null;
        holdTimer = 0f;
        OnHoldProgressChanged?.Invoke(0f, false);
    }

    private void CompleteHold()
    {
        IHoldInteractable completedTarget = activeHoldInteractable;
        isHoldingInteract = false;
        activeHoldInteractable = null;
        holdTimer = 0f;

        SendInteractionNoise(activeHoldNoise, InteractionNoisePhase.Complete);
        activeHoldNoise = null;

        SendSuspicion(activeHoldSuspicion, InteractionNoisePhase.Complete);
        activeHoldSuspicion = null;

        OnHoldProgressChanged?.Invoke(1f, false);

        if (completedTarget != null && completedTarget.CanInteract(gameObject))
            completedTarget.Interact(gameObject);
    }

    private static InteractionNoise ResolveInteractionNoise(IInteractable interactable)
    {
        return interactable is Component component ? component.GetComponent<InteractionNoise>() : null;
    }

    private void SendInteractionNoise(InteractionNoise target, InteractionNoisePhase phase)
    {
        if (target == null)
            return;

        if (noiseEmitter == null)
            noiseEmitter = GetComponent<PlayerNoiseEmitter>();

        if (noiseEmitter != null)
            noiseEmitter.SendInteractionNoise(target, phase);
    }

    private static SuspiciousInteraction ResolveSuspiciousInteraction(IInteractable interactable)
    {
        return interactable is Component component ? component.GetComponent<SuspiciousInteraction>() : null;
    }

    private void SendSuspicion(SuspiciousInteraction target, InteractionNoisePhase phase)
    {
        if (target == null)
            return;

        if (suspicion == null)
            suspicion = GetComponent<PlayerSuspicion>();

        if (suspicion == null)
        {
            Debug.LogError($"[{nameof(PlayerInteraction)}] '{name}' interacted with suspicious '{target.name}' but has no {nameof(PlayerSuspicion)}.");
            return;
        }

        suspicion.ReportActivity(target, phase);
    }

    #endregion
}
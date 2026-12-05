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

    private IInteractable currentInteractable;
    private PlayerCarry playerCarry;
    private PlayerDisguise playerDisguise;
    private PlayerInputActions inputActions;
    private bool isHoldingInteract;
    private float holdTimer;
    private IHoldInteractable activeHoldInteractable;
    private PlayerDisguise.HoldAction activeDisguiseHold;
    private PlayerNoiseEmitter noiseEmitter;
    private InteractionNoise activeHoldNoise;
    private PlayerSuspicion suspicion;
    private SuspiciousInteraction activeHoldSuspicion;
    private PlayerPickpocket playerPickpocket;

    public IInteractable CurrentInteractable => currentInteractable;
    public float InteractionDistance => interactionDistance;
    public bool IsHoldingInteract => isHoldingInteract;
    public bool IsHoldingDisguise => isHoldingInteract && activeDisguiseHold != PlayerDisguise.HoldAction.None;
    public float HoldProgress
    {
        get
        {
            if (activeHoldInteractable != null && activeHoldInteractable.HoldDuration > 0f)
                return Mathf.Clamp01(holdTimer / activeHoldInteractable.HoldDuration);

            if (activeDisguiseHold != PlayerDisguise.HoldAction.None && playerDisguise != null && playerDisguise.HoldDuration > 0f)
                return Mathf.Clamp01(holdTimer / playerDisguise.HoldDuration);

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
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        playerCarry = GetComponent<PlayerCarry>();
        playerDisguise = GetComponent<PlayerDisguise>();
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
        playerDisguise = GetComponent<PlayerDisguise>();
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
        UpdateDisguiseHold();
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
            ray = new Ray(transform.position + Vector3.up * 1.0f, transform.forward);

        RaycastHit[] hits = Physics.RaycastAll(ray, interactionDistance + 3.0f, interactLayer, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        detected = FindUsableInteractable(hits);

        if (detected == null)
        {
            RaycastHit[] sphereHits = Physics.SphereCastAll(ray, detectionRadius, interactionDistance + 3.0f, interactLayer, QueryTriggerInteraction.Collide);
            System.Array.Sort(sphereHits, (a, b) => a.distance.CompareTo(b.distance));
            detected = FindUsableInteractable(sphereHits);
        }

        currentInteractable = detected;

        bool isCarrying = playerCarry != null && playerCarry.IsCarrying();

        if (currentInteractable != previousInteractable)
        {
            if (isHoldingInteract && activeDisguiseHold == PlayerDisguise.HoldAction.None
                && !IsCarriedObjectHoldInteractable(activeHoldInteractable)
                && (currentInteractable as IHoldInteractable) != activeHoldInteractable)
                CancelHold();

            if (isHoldingInteract && activeDisguiseHold != PlayerDisguise.HoldAction.None && currentInteractable != null)
                CancelHold();

            OnInteractionStateChanged?.Invoke(currentInteractable, isCarrying);
        }
    }

    private IInteractable FindUsableInteractable(RaycastHit[] hits)
    {
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider.transform.IsChildOf(transform) || hits[i].collider.gameObject == gameObject)
                continue;

            IInteractable candidate = ResolveBestInteractable(hits[i].collider);

            if (candidate == null)
                continue;

            if (candidate is Component candidateComponent)
            {
                float distanceToHit = hits[i].distance;
                float distanceToPoint = Vector3.Distance(transform.position, hits[i].point);
                float distanceToPivot = Vector3.Distance(transform.position, candidateComponent.transform.position);
                float distanceToCollider = hits[i].collider != null ? Vector3.Distance(transform.position, hits[i].collider.ClosestPoint(transform.position)) : float.MaxValue;

                float effectiveDistance = Mathf.Min(distanceToHit, distanceToPoint, distanceToPivot, distanceToCollider);
                if (effectiveDistance > interactionDistance + 1.2f)
                    continue;
            }

            return candidate;
        }

        return null;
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

    private void UpdateDisguiseHold()
    {
        if (!isHoldingInteract || activeDisguiseHold == PlayerDisguise.HoldAction.None)
            return;

        if (playerDisguise == null)
            playerDisguise = GetComponent<PlayerDisguise>();

        if (playerDisguise == null || currentInteractable != null || playerDisguise.GetAvailableAction() != activeDisguiseHold)
        {
            CancelHold();
            return;
        }

        float duration = Mathf.Max(0.01f, playerDisguise.HoldDuration);
        holdTimer += Time.deltaTime;
        float progress = Mathf.Clamp01(holdTimer / duration);
        OnHoldProgressChanged?.Invoke(progress, true);

        if (progress >= 1f)
            CompleteDisguiseHold();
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
        {
            BeginHoldInteractable(carriedHold);
            return;
        }

        if (playerDisguise == null)
            playerDisguise = GetComponent<PlayerDisguise>();

        if (playerDisguise == null)
            return;

        PlayerDisguise.HoldAction disguiseAction = playerDisguise.GetAvailableAction();
        if (disguiseAction == PlayerDisguise.HoldAction.None)
            return;

        isHoldingInteract = true;
        activeHoldInteractable = null;
        activeDisguiseHold = disguiseAction;
        holdTimer = 0f;
        OnHoldProgressChanged?.Invoke(0f, true);
    }

    private void BeginHoldInteractable(IHoldInteractable holdInteractable)
    {
        isHoldingInteract = true;
        activeHoldInteractable = holdInteractable;
        activeDisguiseHold = PlayerDisguise.HoldAction.None;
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
        if (!isHoldingInteract && activeHoldInteractable == null && activeDisguiseHold == PlayerDisguise.HoldAction.None)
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
        activeDisguiseHold = PlayerDisguise.HoldAction.None;
        holdTimer = 0f;
        OnHoldProgressChanged?.Invoke(0f, false);
    }

    private void CompleteHold()
    {
        IHoldInteractable completedTarget = activeHoldInteractable;
        isHoldingInteract = false;
        activeHoldInteractable = null;
        activeDisguiseHold = PlayerDisguise.HoldAction.None;
        holdTimer = 0f;

        SendInteractionNoise(activeHoldNoise, InteractionNoisePhase.Complete);
        activeHoldNoise = null;

        SendSuspicion(activeHoldSuspicion, InteractionNoisePhase.Complete);
        activeHoldSuspicion = null;

        OnHoldProgressChanged?.Invoke(1f, false);

        if (completedTarget != null && completedTarget.CanInteract(gameObject))
            completedTarget.Interact(gameObject);
    }

    private void CompleteDisguiseHold()
    {
        PlayerDisguise.HoldAction completed = activeDisguiseHold;
        isHoldingInteract = false;
        activeDisguiseHold = PlayerDisguise.HoldAction.None;
        holdTimer = 0f;
        OnHoldProgressChanged?.Invoke(1f, false);

        if (playerDisguise != null)
            playerDisguise.RequestCompleteHold(completed);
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
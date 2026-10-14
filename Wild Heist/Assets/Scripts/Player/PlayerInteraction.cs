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
    private PlayerInputActions inputActions;
    private bool isHoldingInteract;
    private float holdTimer;
    private IHoldInteractable activeHoldInteractable;
    private PlayerNoiseEmitter noiseEmitter;
    private InteractionNoise activeHoldNoise;
    private PlayerSuspicion suspicion;
    private SuspiciousInteraction activeHoldSuspicion;

    public IInteractable CurrentInteractable => currentInteractable;
    public float InteractionDistance => interactionDistance;
    public bool IsHoldingInteract => isHoldingInteract;
    public float HoldProgress => (activeHoldInteractable != null && activeHoldInteractable.HoldDuration > 0f) ? Mathf.Clamp01(holdTimer / activeHoldInteractable.HoldDuration) : 0f;

    public event System.Action<IInteractable, bool> OnInteractionStateChanged;
    public event System.Action<float, bool> OnHoldProgressChanged;
    private PlayerController playerController;

    #endregion
    #region Network & Lifecycle

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        playerCarry = GetComponent<PlayerCarry>();
        playerController = GetComponent<PlayerController>();
        noiseEmitter = GetComponent<PlayerNoiseEmitter>();
        suspicion = GetComponent<PlayerSuspicion>();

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

    #endregion
    #region Detection & Hold Loop

    private void Update()
    {
        if (playerController == null)
            playerController = GetComponent<PlayerController>();

        if (playerController == null || !playerController.IsLocallyControlled)
            return;

        if (playerController.IsInputBlocked)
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
            ray = new Ray(transform.position + Vector3.up * 1.0f, transform.forward);

        RaycastHit[] hits = Physics.RaycastAll(ray, interactionDistance + 3.0f, interactLayer, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider.transform.IsChildOf(transform) || hits[i].collider.gameObject == gameObject)
                continue;

            detected = hits[i].collider.GetComponentInParent<IInteractable>() ?? hits[i].collider.GetComponent<IInteractable>();
            if (detected != null)
                break;
        }

        if (detected == null)
        {
            RaycastHit[] sphereHits = Physics.SphereCastAll(ray, detectionRadius, interactionDistance + 3.0f, interactLayer, QueryTriggerInteraction.Collide);
            System.Array.Sort(sphereHits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < sphereHits.Length; i++)
            {
                if (sphereHits[i].collider.transform.IsChildOf(transform) || sphereHits[i].collider.gameObject == gameObject)
                    continue;

                detected = sphereHits[i].collider.GetComponentInParent<IInteractable>() ?? sphereHits[i].collider.GetComponent<IInteractable>();
                if (detected != null)
                    break;
            }
        }

        if (detected is Component detectedComponent)
        {
            float distanceToPlayer = Vector3.Distance(transform.position, detectedComponent.transform.position);
            if (distanceToPlayer > interactionDistance + 1.2f)
                detected = null;
        }

        if (detected != null && !detected.CanInteract(gameObject))
            detected = null;

        currentInteractable = detected;

        bool isCarrying = playerCarry != null && playerCarry.IsCarrying();

        if (currentInteractable != previousInteractable)
        {
            if (isHoldingInteract && (currentInteractable as IHoldInteractable) != activeHoldInteractable)
                CancelHold();

            OnInteractionStateChanged?.Invoke(currentInteractable, isCarrying);
        }
    }

    private void UpdateHoldInteraction()
    {
        if (!isHoldingInteract || activeHoldInteractable == null)
            return;

        if (currentInteractable == null || (currentInteractable as IHoldInteractable) != activeHoldInteractable || !activeHoldInteractable.CanInteract(gameObject))
        {
            CancelHold();
            return;
        }

        float duration = Mathf.Max(0.01f, activeHoldInteractable.HoldDuration);
        holdTimer += Time.deltaTime;
        float progress = Mathf.Clamp01(holdTimer / duration);

        OnHoldProgressChanged?.Invoke(progress, true);

        if (progress >= 1f)
        {
            CompleteHold();
        }
    }

    #endregion
    #region Interaction Execution

    private void HandleInteractPerformed(InputAction.CallbackContext context)
    {
        if (playerController == null)
            playerController = GetComponent<PlayerController>();

        if (playerController == null || !playerController.IsLocallyControlled || playerController.IsInputBlocked)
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
        if (playerCarry != null && playerCarry.IsCarrying())
        {
            playerCarry.Drop();
            return;
        }

        if (currentInteractable == null || !currentInteractable.CanInteract(gameObject))
            return;

        if (currentInteractable is IHoldInteractable holdInteractable)
        {
            isHoldingInteract = true;
            activeHoldInteractable = holdInteractable;
            holdTimer = 0f;
            OnHoldProgressChanged?.Invoke(0f, true);

            activeHoldNoise = ResolveInteractionNoise(holdInteractable);
            SendInteractionNoise(activeHoldNoise, InteractionNoisePhase.Begin);

            activeHoldSuspicion = ResolveSuspiciousInteraction(holdInteractable);
            SendSuspicion(activeHoldSuspicion, InteractionNoisePhase.Begin);
        }
        else
        {
            SendInteractionNoise(ResolveInteractionNoise(currentInteractable), InteractionNoisePhase.Instant);
            SendSuspicion(ResolveSuspiciousInteraction(currentInteractable), InteractionNoisePhase.Instant);
            currentInteractable.Interact(gameObject);
        }
    }

    public void InteractReleased()
    {
        if (isHoldingInteract)
            CancelHold();
    }

    private void CancelHold()
    {
        if (!isHoldingInteract && activeHoldInteractable == null)
            return;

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
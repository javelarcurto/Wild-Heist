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

    public IInteractable CurrentInteractable => currentInteractable;
    public float InteractionDistance => interactionDistance;
    public event System.Action<IInteractable, bool> OnInteractionStateChanged;

    #endregion
    #region Network & Lifecycle

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        playerCarry = GetComponent<PlayerCarry>();

        if (IsOwner)
        {
            inputActions = new PlayerInputActions();
            inputActions.Player.Interact.performed += HandleInteractPerformed;
            inputActions.Enable();
        }
    }

    public override void OnNetworkDespawn()
    {
        if (inputActions != null)
        {
            inputActions.Player.Interact.performed -= HandleInteractPerformed;
            inputActions.Disable();
            inputActions.Dispose();
            inputActions = null;
        }

        base.OnNetworkDespawn();
    }

    #endregion
    #region Detection

    private void Update()
    {
        if (!IsOwner)
            return;

        DetectInteractable();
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

        if (Physics.Raycast(ray, out RaycastHit hitInfo, interactionDistance, interactLayer, QueryTriggerInteraction.Collide))
            detected = hitInfo.collider.GetComponentInParent<IInteractable>() ?? hitInfo.collider.GetComponent<IInteractable>();

        if (detected == null && Physics.SphereCast(ray, detectionRadius, out RaycastHit sphereHit, interactionDistance, interactLayer, QueryTriggerInteraction.Collide))
            detected = sphereHit.collider.GetComponentInParent<IInteractable>() ?? sphereHit.collider.GetComponent<IInteractable>();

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
            OnInteractionStateChanged?.Invoke(currentInteractable, isCarrying);
    }

    #endregion
    #region Interaction Execution

    private void HandleInteractPerformed(InputAction.CallbackContext context)
    {
        if (!IsOwner)
            return;

        Interact();
    }

    public void Interact()
    {
        if (playerCarry != null && playerCarry.IsCarrying())
        {
            playerCarry.Drop();
            return;
        }

        if (currentInteractable != null && currentInteractable.CanInteract(gameObject))
            currentInteractable.Interact(gameObject);
    }

    #endregion
}
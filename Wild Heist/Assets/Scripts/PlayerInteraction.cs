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
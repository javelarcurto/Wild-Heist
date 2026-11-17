using UnityEngine;
using UnityEngine.Events;

public class Interactable : MonoBehaviour, IInteractable
{
    #region Settings & Events

    [Header("Settings")]
    [SerializeField] protected string promptMessage = "Pick up";
    [SerializeField] private bool isInteractable = true;

    [Header("Events")]
    [SerializeField] protected UnityEvent<GameObject> onInteracted;

    public string PromptMessage
    {
        get => promptMessage;
        set => promptMessage = value;
    }

    public bool IsInteractable
    {
        get => isInteractable;
        set => isInteractable = value;
    }

    public UnityEvent<GameObject> OnInteracted => onInteracted;
    #endregion
    #region IInteractable Implementation

    public virtual string GetInteractionPrompt()
    {
        if (HasInvalidCarryDragMix())
            return string.Empty;

        PlayerController localPlayer = PlayerController.LocalInstance;

        if (TryGetComponent<DraggableProp>(out var draggable) && draggable.enabled)
        {
            if (draggable.IsGrabbed)
            {
                if (localPlayer != null &&
                    localPlayer.TryGetComponent<PlayerDrag>(out var localDrag) &&
                    localDrag.IsDragging &&
                    localDrag.DraggedProp == draggable)
                    return "Release";

                return string.Empty;
            }

            if (localPlayer == null ||
                !localPlayer.TryGetComponent<PlayerDrag>(out var playerDrag) ||
                !draggable.CanPlayerDrag(localPlayer, playerDrag))
                return "Too heavy";

            return "Drag";
        }

        if (TryGetComponent<Carryable>(out var carryable) && carryable.enabled)
        {
            if (carryable.IsCarried)
                return string.Empty;

            if (localPlayer != null &&
                carryable.PickupWeightRequirement > localPlayer.weightCarried)
                return "Too heavy";
        }

        return promptMessage;
    }

    public virtual bool CanInteract(GameObject interactor)
    {
        if (!isInteractable || !enabled || !gameObject.activeInHierarchy)
            return false;

        if (HasInvalidCarryDragMix())
            return false;

        if (TryGetComponent<DraggableProp>(out var draggable) && draggable.enabled)
        {
            if (draggable.IsGrabbed)
            {
                if (interactor != null &&
                    interactor.TryGetComponent<PlayerDrag>(out var playerDrag) &&
                    playerDrag.IsDragging &&
                    playerDrag.DraggedProp == draggable)
                    return true;

                return false;
            }

            return true;
        }

        if (TryGetComponent<Carryable>(out var carryable) && carryable.enabled)
        {
            if (carryable.IsCarried)
                return false;

            if (interactor != null && interactor.TryGetComponent<PlayerCarry>(out var playerCarry))
            {
                if (playerCarry.IsCarrying())
                    return false;
            }
        }

        return true;
    }

    public virtual void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
            return;

        if (HasInvalidCarryDragMix())
            return;

        if (TryGetComponent<DraggableProp>(out var draggable) && draggable.enabled)
        {
            if (interactor != null && interactor.TryGetComponent<PlayerDrag>(out var playerDrag))
            {
                if (draggable.IsGrabbed)
                {
                    if (playerDrag.IsDragging && playerDrag.DraggedProp == draggable)
                        playerDrag.TryToggle(draggable);
                }
                else if (interactor.TryGetComponent<PlayerController>(out var playerController) &&
                         draggable.CanPlayerDrag(playerController, playerDrag))
                {
                    playerDrag.TryToggle(draggable);
                }
            }

            onInteracted?.Invoke(interactor);
            return;
        }

        if (TryGetComponent<Carryable>(out var carryable) && carryable.enabled)
        {
            if (interactor != null &&
                interactor.TryGetComponent<PlayerController>(out var playerController) &&
                carryable.PickupWeightRequirement > playerController.weightCarried)
            {
                onInteracted?.Invoke(interactor);
                return;
            }

            if (interactor != null && interactor.TryGetComponent<PlayerCarry>(out var playerCarry))
                playerCarry.TryPickup(carryable);
        }

        onInteracted?.Invoke(interactor);
    }

    private bool HasInvalidCarryDragMix()
    {
        bool hasCarryable = TryGetComponent<Carryable>(out var carryable) && carryable.enabled;
        bool hasDraggable = TryGetComponent<DraggableProp>(out var draggable) && draggable.enabled;
        if (!hasCarryable || !hasDraggable)
            return false;

        Debug.LogError($"[{nameof(Interactable)}] '{name}' has both {nameof(Carryable)} and {nameof(DraggableProp)}. They are mutually exclusive.", this);
        return true;
    }

    #endregion
}

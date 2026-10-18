using UnityEngine;
using UnityEngine.Events;

public class Interactable : MonoBehaviour, IInteractable
{
    #region Settings & Events

    [Header("Settings")]
    [SerializeField] protected string promptMessage = "Pegar Caixa";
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
        if (TryGetComponent<Carryable>(out var carryable))
        {
            if (carryable.IsCarried)
                return string.Empty;
        }

        return promptMessage;
    }

    public virtual bool CanInteract(GameObject interactor)
    {
        if (!isInteractable || !enabled || !gameObject.activeInHierarchy)
            return false;

        if (TryGetComponent<Carryable>(out var carryable))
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

        if (TryGetComponent<Carryable>(out var carryable))
        {
            if (interactor != null && interactor.TryGetComponent<PlayerCarry>(out var playerCarry))
                playerCarry.TryPickup(carryable);
        }

        onInteracted?.Invoke(interactor);
    }

    #endregion
}
using UnityEngine;
using UnityEngine.Events;
public class HoldInteractable : MonoBehaviour, IHoldInteractable
{
    #region Settings & Events

    [Header("Hold Settings")]
    [SerializeField] protected float holdDuration = 3f;
    [SerializeField] protected string promptMessage = "Activate";
    [SerializeField] protected bool isInteractable;

    [Header("Events")]
    [SerializeField] protected UnityEvent<GameObject> onHoldCompleted;

    public float HoldDuration
    {
        get => holdDuration;
        set => holdDuration = value;
    }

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

    public UnityEvent<GameObject> OnHoldCompleted => onHoldCompleted;

    #endregion
    #region Interactable Implementation

    public virtual string GetInteractionPrompt()
    {
        return promptMessage;
    }

    public virtual bool CanInteract(GameObject interactor)
    {
        if (!isInteractable || !enabled || !gameObject.activeInHierarchy)
            return false;

        return true;
    }

    public virtual void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
            return;

        onHoldCompleted?.Invoke(interactor);
    }

    #endregion


}
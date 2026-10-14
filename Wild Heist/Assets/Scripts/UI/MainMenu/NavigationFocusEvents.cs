using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace WildHeist.UI
{
    [DisallowMultipleComponent]
    public sealed class NavigationFocusEvents : MonoBehaviour, ISelectHandler, IDeselectHandler, ISubmitHandler
    {
        [SerializeField] private UnityEvent onFocused = new UnityEvent();
        [SerializeField] private UnityEvent onSubmitted = new UnityEvent();
        [SerializeField] private UnityEvent onUnfocused = new UnityEvent();

        public void OnSelect(BaseEventData eventData)
        {
            if (eventData is PointerEventData)
                return;

            onFocused.Invoke();
        }

        public void OnSubmit(BaseEventData eventData)
        {
            onSubmitted.Invoke();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            onUnfocused.Invoke();
        }
    }
}

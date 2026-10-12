using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace WildHeist.UI
{
    [DisallowMultipleComponent]
    public sealed class MenuPanelNavigation : MonoBehaviour
    {
        [Header("Focus")]
        [SerializeField] private Selectable firstSelected;
        [SerializeField] private bool rememberLastSelection;

        [Header("Cancel (B / Esc)")]
        [SerializeField] private Button backButton;
        // B dentro dessa área volta o foco pra aba em vez de sair do painel
        [SerializeField] private Transform innerArea;

        [Header("Pages (LB / RB)")]
        [SerializeField] private InputAction previousPageAction = new InputAction("Previous Page", InputActionType.Button, "<Gamepad>/leftShoulder");
        [SerializeField] private InputAction nextPageAction = new InputAction("Next Page", InputActionType.Button, "<Gamepad>/rightShoulder");
        [SerializeField] private UnityEvent onPreviousPage = new UnityEvent();
        [SerializeField] private UnityEvent onNextPage = new UnityEvent();

        private TMP_Dropdown[] dropdowns;
        private GameObject lastSelected;
        private GameObject entryPoint;
        private bool focusPending;
        private bool wasEditingText;
        private int openedFrame;

        private void Awake()
        {
            dropdowns = GetComponentsInChildren<TMP_Dropdown>(true);
        }

        private void OnEnable()
        {
            previousPageAction.Enable();
            nextPageAction.Enable();

            if (!rememberLastSelection)
                lastSelected = null;

            entryPoint = null;
            focusPending = true;
            wasEditingText = false;
            openedFrame = Time.frameCount;
        }

        private void OnDisable()
        {
            previousPageAction.Disable();
            nextPageAction.Disable();
        }

        // LateUpdate pra rodar depois do EventSystem
        private void LateUpdate()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
                return;

            GameObject selected = eventSystem.currentSelectedGameObject;
            if (IsInsidePanel(selected))
            {
                lastSelected = selected;

                if (!IsInsideInnerArea(selected))
                    entryPoint = selected;
            }

            if (focusPending)
            {
                focusPending = false;

                if (Gamepad.all.Count > 0)
                    Focus(eventSystem);
            }

            if (Time.frameCount == openedFrame || IsDropdownOpen())
                return;

            bool isEditingText = IsEditingText(selected);
            HandleInput(eventSystem, selected, isEditingText || wasEditingText);
            wasEditingText = isEditingText;
        }

        private void HandleInput(EventSystem eventSystem, GameObject selected, bool isEditingText)
        {
            InputSystemUIInputModule inputModule = eventSystem.currentInputModule as InputSystemUIInputModule;
            if (inputModule == null)
                return;

            if (!IsInsidePanel(selected) && (WasPressed(inputModule.move) || WasPressed(inputModule.submit)))
            {
                Focus(eventSystem);
                return;
            }

            if (WasPressed(inputModule.cancel))
            {
                if (isEditingText)
                    return;

                if (IsInsideInnerArea(selected) && IsInsidePanel(entryPoint))
                    eventSystem.SetSelectedGameObject(entryPoint);
                else
                    PressBackButton(eventSystem);
            }
            else if (previousPageAction.WasPressedThisFrame())
            {
                onPreviousPage.Invoke();
            }
            else if (nextPageAction.WasPressedThisFrame())
            {
                onNextPage.Invoke();
            }
        }

        private void Focus(EventSystem eventSystem)
        {
            GameObject target = IsInsidePanel(lastSelected) ? lastSelected : null;

            if (target == null && firstSelected != null && firstSelected.IsActive())
                target = firstSelected.gameObject;

            if (target != null)
                eventSystem.SetSelectedGameObject(target);
        }

        private void PressBackButton(EventSystem eventSystem)
        {
            if (backButton == null || !backButton.IsActive() || !backButton.IsInteractable())
                return;

            ExecuteEvents.Execute(backButton.gameObject, new BaseEventData(eventSystem), ExecuteEvents.submitHandler);
        }

        private bool IsInsidePanel(GameObject target)
        {
            return target != null && target.activeInHierarchy && target.transform.IsChildOf(transform);
        }

        private bool IsInsideInnerArea(GameObject target)
        {
            return innerArea != null && target != null && target.transform.IsChildOf(innerArea);
        }

        private bool IsDropdownOpen()
        {
            foreach (TMP_Dropdown dropdown in dropdowns)
            {
                if (dropdown != null && dropdown.IsExpanded)
                    return true;
            }

            return false;
        }

        private static bool IsEditingText(GameObject selected)
        {
            if (selected == null)
                return false;

            TMP_InputField inputField = selected.GetComponent<TMP_InputField>();
            return inputField != null && inputField.isFocused;
        }

        private static bool WasPressed(InputActionReference actionReference)
        {
            return actionReference != null && actionReference.action != null && actionReference.action.WasPressedThisFrame();
        }
    }
}

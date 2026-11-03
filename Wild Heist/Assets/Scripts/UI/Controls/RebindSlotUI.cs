using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace WildHeist.UI
{
    /// <summary>
    /// One rebindable binding cell (keyboard or controller) in the controls menu.
    /// The Button's On Click () calls <see cref="StartRebind"/> from the Inspector.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RebindSlotUI : MonoBehaviour
    {
        public enum Device
        {
            KeyboardMouse,
            Gamepad
        }

        [SerializeField] private ControlsRebindPanelUI owner;

        [Header("Binding")]
        [SerializeField] private InputActionReference action;
        [SerializeField] private string bindingId;
        [SerializeField] private Device device;

        [Header("Visuals")]
        [SerializeField] private RectTransform juiceTarget;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text fallbackLabel;
        [SerializeField] private TMP_Text actionLabel;
        [SerializeField] private string listeningText = "...";
        [SerializeField, Min(1f)] private float listeningScale = 1.06f;

        public Device BindingDevice => device;
        public string ActionDisplayName => actionLabel != null ? actionLabel.text : name;

        private RectTransform JuiceTarget => juiceTarget != null ? juiceTarget : (RectTransform)transform;

        public void StartRebind()
        {
            if (owner != null)
                owner.StartRebind(this);
        }

        public InputAction ResolveAction()
        {
            if (action == null || action.action == null)
                return null;

            return PlayerInputBindings.Editable.asset.FindAction(action.action.id);
        }

        public int ResolveBindingIndex(InputAction resolvedAction)
        {
            if (resolvedAction == null || string.IsNullOrEmpty(bindingId))
                return -1;

            for (int i = 0; i < resolvedAction.bindings.Count; i++)
            {
                if (string.Equals(resolvedAction.bindings[i].id.ToString(), bindingId, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
        }

        public void Refresh(InputIconDatabase icons)
        {
            InputAction resolvedAction = ResolveAction();
            int bindingIndex = ResolveBindingIndex(resolvedAction);
            if (bindingIndex < 0)
            {
                ShowText("-");
                return;
            }

            string displayString = resolvedAction.GetBindingDisplayString(bindingIndex, out string deviceLayout, out string controlPath);

            if (icons != null && icons.TryGetIcon(deviceLayout, controlPath, out Sprite sprite))
                ShowIcon(sprite);
            else
                ShowText(string.IsNullOrEmpty(displayString) ? "-" : displayString.ToUpperInvariant());
        }

        public void SetListening(bool listening)
        {
            LeanTween.cancel(JuiceTarget.gameObject);
            JuiceTarget.localScale = Vector3.one;

            if (!listening)
                return;

            ShowText(listeningText);
            LeanTween.scale(JuiceTarget, Vector3.one * listeningScale, 0.35f)
                .setEase(LeanTweenType.easeInOutSine)
                .setLoopPingPong()
                .setIgnoreTimeScale(true);
        }

        public void PlayConfirm()
        {
            LeanTween.cancel(JuiceTarget.gameObject);
            JuiceTarget.localScale = Vector3.one * 1.18f;
            LeanTween.scale(JuiceTarget, Vector3.one, 0.28f)
                .setEase(LeanTweenType.easeOutBack)
                .setIgnoreTimeScale(true);
        }

        private void OnDisable()
        {
            LeanTween.cancel(JuiceTarget.gameObject);
            JuiceTarget.localScale = Vector3.one;
        }

        private void ShowIcon(Sprite sprite)
        {
            if (icon != null)
            {
                icon.sprite = sprite;
                icon.enabled = true;
            }

            if (fallbackLabel != null)
                fallbackLabel.gameObject.SetActive(false);
        }

        private void ShowText(string text)
        {
            if (icon != null)
                icon.enabled = false;

            if (fallbackLabel != null)
            {
                fallbackLabel.text = text;
                fallbackLabel.gameObject.SetActive(true);
            }
        }
    }
}

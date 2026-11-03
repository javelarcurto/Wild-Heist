using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace WildHeist.UI
{
    /// <summary>
    /// Runs interactive rebinding for the controls page: listens for the new key or
    /// button, swaps duplicated bindings, saves to <see cref="PlayerInputBindings"/>
    /// and refreshes every <see cref="RebindSlotUI"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ControlsRebindPanelUI : MonoBehaviour
    {
        private const string KeyboardCancelPath = "<Keyboard>/escape";
        private const string GamepadCancelPath = "<Gamepad>/start";

        private static readonly string[] ExcludedKeyboardControls =
        {
            "<Keyboard>/anyKey",
            "<Keyboard>/escape",
            "<Mouse>/press",
            "<Mouse>/position",
            "<Mouse>/delta"
        };

        private static readonly string[] ExcludedGamepadControls =
        {
            "<Gamepad>/start",
            "<Gamepad>/leftStick/up",
            "<Gamepad>/leftStick/down",
            "<Gamepad>/leftStick/left",
            "<Gamepad>/leftStick/right",
            "<Gamepad>/rightStick/up",
            "<Gamepad>/rightStick/down",
            "<Gamepad>/rightStick/left",
            "<Gamepad>/rightStick/right"
        };

        [SerializeField] private InputIconDatabase icons;
        [SerializeField] private RebindSlotUI[] slots = Array.Empty<RebindSlotUI>();

        [Header("Listening Prompt")]
        [SerializeField] private CanvasGroup prompt;
        [SerializeField] private RectTransform promptCard;
        [SerializeField] private TMP_Text promptTitle;
        [SerializeField] private TMP_Text promptAction;
        [SerializeField] private GameObject keyboardCancelHint;
        [SerializeField] private GameObject gamepadCancelHint;
        [SerializeField] private string keyboardTitle = "PRESS A KEY";
        [SerializeField] private string gamepadTitle = "PRESS A BUTTON";
        [SerializeField, Min(0.01f)] private float promptFadeDuration = 0.15f;

        private readonly List<InputAction> blockedUIActions = new List<InputAction>();
        private InputActionRebindingExtensions.RebindingOperation rebindOperation;
        private Coroutine restoreRoutine;

        public bool IsRebinding => rebindOperation != null;

        private void OnEnable()
        {
            HidePromptImmediate();
            RefreshAll();
        }

        private void OnDisable()
        {
            rebindOperation?.Cancel();

            if (restoreRoutine != null)
            {
                StopCoroutine(restoreRoutine);
                restoreRoutine = null;
            }

            RestoreUIInput();
            HidePromptImmediate();
        }

        // Permite cancelar pelo outro dispositivo (ex.: abriu o slot de teclado com o controle)
        private void Update()
        {
            if (rebindOperation == null)
                return;

            bool keyboardCancel = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            bool gamepadCancel = Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame;

            if (keyboardCancel || gamepadCancel)
                rebindOperation.Cancel();
        }

        public void RefreshAll()
        {
            foreach (RebindSlotUI slot in slots)
            {
                if (slot != null)
                    slot.Refresh(icons);
            }
        }

        public void ResetAllBindings()
        {
            if (IsRebinding)
                return;

            PlayerInputBindings.ResetAll();
            RefreshAll();

            foreach (RebindSlotUI slot in slots)
            {
                if (slot != null)
                    slot.PlayConfirm();
            }
        }

        public void StartRebind(RebindSlotUI slot)
        {
            if (slot == null || IsRebinding || restoreRoutine != null || !isActiveAndEnabled)
                return;

            InputAction action = slot.ResolveAction();
            int bindingIndex = slot.ResolveBindingIndex(action);
            if (bindingIndex < 0)
                return;

            bool isGamepad = slot.BindingDevice == RebindSlotUI.Device.Gamepad;
            string previousPath = action.bindings[bindingIndex].effectivePath;

            // O rebind exige a action desabilitada
            action.Disable();

            rebindOperation = action.PerformInteractiveRebinding(bindingIndex)
                .WithExpectedControlType("Button")
                .WithCancelingThrough(isGamepad ? GamepadCancelPath : KeyboardCancelPath)
                .WithMatchingEventsBeingSuppressed()
                .OnMatchWaitForAnother(0.1f)
                .OnComplete(_ => FinishRebind(slot, action, bindingIndex, previousPath, true))
                .OnCancel(_ => FinishRebind(slot, action, bindingIndex, previousPath, false));

            if (isGamepad)
            {
                rebindOperation.WithControlsHavingToMatchPath("<Gamepad>");
                foreach (string path in ExcludedGamepadControls)
                    rebindOperation.WithControlsExcluding(path);
            }
            else
            {
                rebindOperation.WithControlsHavingToMatchPath("<Keyboard>");
                rebindOperation.WithControlsHavingToMatchPath("<Mouse>");
                foreach (string path in ExcludedKeyboardControls)
                    rebindOperation.WithControlsExcluding(path);
            }

            BlockUIInput();
            slot.SetListening(true);
            ShowPrompt(slot, isGamepad);

            rebindOperation.Start();
        }

        private void FinishRebind(RebindSlotUI slot, InputAction action, int bindingIndex, string previousPath, bool completed)
        {
            rebindOperation?.Dispose();
            rebindOperation = null;

            List<RebindSlotUI> swappedSlots = null;
            if (completed)
            {
                swappedSlots = SwapDuplicatedBindings(slot, action.bindings[bindingIndex].effectivePath, previousPath);
                PlayerInputBindings.Save();
            }

            slot.SetListening(false);
            RefreshAll();

            if (completed)
            {
                slot.PlayConfirm();
                foreach (RebindSlotUI swapped in swappedSlots)
                    swapped.PlayConfirm();
            }

            HidePrompt();

            // Espera um frame pra tecla usada no rebind nao virar Submit/Cancel no menu
            if (isActiveAndEnabled)
                restoreRoutine = StartCoroutine(RestoreUIInputNextFrame());
            else
                RestoreUIInput();
        }

        // Quem ja usava a nova tecla recebe a tecla antiga
        private List<RebindSlotUI> SwapDuplicatedBindings(RebindSlotUI changedSlot, string newPath, string previousPath)
        {
            List<RebindSlotUI> swapped = new List<RebindSlotUI>();
            string newControl = GetControlPart(newPath);

            if (string.IsNullOrEmpty(newControl) || string.Equals(newControl, GetControlPart(previousPath), StringComparison.OrdinalIgnoreCase))
                return swapped;

            foreach (RebindSlotUI other in slots)
            {
                if (other == null || other == changedSlot || other.BindingDevice != changedSlot.BindingDevice)
                    continue;

                InputAction otherAction = other.ResolveAction();
                int otherIndex = other.ResolveBindingIndex(otherAction);
                if (otherIndex < 0)
                    continue;

                string otherControl = GetControlPart(otherAction.bindings[otherIndex].effectivePath);
                if (!string.Equals(otherControl, newControl, StringComparison.OrdinalIgnoreCase))
                    continue;

                otherAction.ApplyBindingOverride(otherIndex, previousPath);
                swapped.Add(other);
            }

            return swapped;
        }

        private static string GetControlPart(string path)
        {
            if (string.IsNullOrEmpty(path))
                return string.Empty;

            int separator = path.IndexOf('/');
            return separator >= 0 ? path.Substring(separator + 1) : path;
        }

        private void BlockUIInput()
        {
            blockedUIActions.Clear();

            EventSystem eventSystem = EventSystem.current;
            InputSystemUIInputModule inputModule = eventSystem != null ? eventSystem.currentInputModule as InputSystemUIInputModule : null;
            if (inputModule == null || inputModule.actionsAsset == null)
                return;

            foreach (InputAction uiAction in inputModule.actionsAsset)
            {
                if (uiAction.enabled)
                    blockedUIActions.Add(uiAction);
            }

            foreach (InputAction uiAction in blockedUIActions)
                uiAction.Disable();
        }

        private IEnumerator RestoreUIInputNextFrame()
        {
            yield return null;
            restoreRoutine = null;
            RestoreUIInput();
        }

        private void RestoreUIInput()
        {
            foreach (InputAction uiAction in blockedUIActions)
            {
                if (uiAction != null)
                    uiAction.Enable();
            }

            blockedUIActions.Clear();
        }

        private void ShowPrompt(RebindSlotUI slot, bool isGamepad)
        {
            if (prompt == null)
                return;

            if (promptTitle != null)
                promptTitle.text = isGamepad ? gamepadTitle : keyboardTitle;

            if (promptAction != null)
                promptAction.text = slot.ActionDisplayName;

            if (keyboardCancelHint != null)
                keyboardCancelHint.SetActive(!isGamepad);

            if (gamepadCancelHint != null)
                gamepadCancelHint.SetActive(isGamepad);

            LeanTween.cancel(prompt.gameObject);
            prompt.gameObject.SetActive(true);
            prompt.alpha = 0f;
            LeanTween.alphaCanvas(prompt, 1f, promptFadeDuration)
                .setEase(LeanTweenType.easeOutQuad)
                .setIgnoreTimeScale(true);

            if (promptCard != null)
            {
                LeanTween.cancel(promptCard.gameObject);
                promptCard.localScale = Vector3.one * 0.9f;
                LeanTween.scale(promptCard, Vector3.one, promptFadeDuration * 2f)
                    .setEase(LeanTweenType.easeOutBack)
                    .setIgnoreTimeScale(true);
            }
        }

        private void HidePrompt()
        {
            if (prompt == null || !prompt.gameObject.activeSelf)
                return;

            LeanTween.cancel(prompt.gameObject);
            LeanTween.alphaCanvas(prompt, 0f, promptFadeDuration)
                .setEase(LeanTweenType.easeInQuad)
                .setIgnoreTimeScale(true)
                .setOnComplete(() => prompt.gameObject.SetActive(false));
        }

        private void HidePromptImmediate()
        {
            if (prompt == null)
                return;

            LeanTween.cancel(prompt.gameObject);
            prompt.alpha = 0f;
            prompt.gameObject.SetActive(false);
        }
    }
}

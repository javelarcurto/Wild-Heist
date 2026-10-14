using UnityEngine;
using UnityEngine.InputSystem;

namespace WildHeist.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class ControllerHintsUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private bool onlyWithGamepad = true;
        [SerializeField, Min(0.01f)] private float fadeDuration = 0.2f;
        [SerializeField] private float slideDistance = 16f;

        private RectTransform rectTransform;
        private float baseY;
        private bool isShown;

        private void Awake()
        {
            rectTransform = (RectTransform)transform;
            baseY = rectTransform.anchoredPosition.y;

            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>();
        }

        private void OnEnable()
        {
            InputSystem.onDeviceChange += HandleDeviceChange;

            isShown = false;
            canvasGroup.alpha = 0f;
            Refresh();
        }

        private void OnDisable()
        {
            InputSystem.onDeviceChange -= HandleDeviceChange;

            LeanTween.cancel(gameObject);
            SetY(baseY);
        }

        private void HandleDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is Gamepad)
                Refresh();
        }

        private void Refresh()
        {
            bool shouldShow = !onlyWithGamepad || Gamepad.all.Count > 0;
            if (shouldShow == isShown)
                return;

            isShown = shouldShow;
            LeanTween.cancel(gameObject);

            if (isShown)
            {
                SetY(baseY - slideDistance);

                LeanTween.alphaCanvas(canvasGroup, 1f, fadeDuration)
                    .setEase(LeanTweenType.easeOutQuad)
                    .setIgnoreTimeScale(true);

                LeanTween.moveY(rectTransform, baseY, fadeDuration * 1.5f)
                    .setEase(LeanTweenType.easeOutBack)
                    .setIgnoreTimeScale(true);
            }
            else
            {
                LeanTween.alphaCanvas(canvasGroup, 0f, fadeDuration)
                    .setEase(LeanTweenType.easeInQuad)
                    .setIgnoreTimeScale(true);
            }
        }

        private void SetY(float y)
        {
            rectTransform.anchoredPosition = new Vector2(rectTransform.anchoredPosition.x, y);
        }
    }
}

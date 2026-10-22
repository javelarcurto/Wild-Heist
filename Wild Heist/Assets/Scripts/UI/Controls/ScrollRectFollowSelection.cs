using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WildHeist.UI
{
    /// <summary>
    /// Keeps the selected option visible inside a vertical ScrollRect while
    /// navigating with controller or keyboard.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ScrollRect))]
    public sealed class ScrollRectFollowSelection : MonoBehaviour
    {
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField, Min(0f)] private float padding = 16f;
        [SerializeField, Min(0.01f)] private float scrollDuration = 0.18f;

        private GameObject lastSelected;

        private void Awake()
        {
            if (scrollRect == null)
                scrollRect = GetComponent<ScrollRect>();
        }

        private void OnEnable()
        {
            lastSelected = null;
            scrollRect.verticalNormalizedPosition = 1f;
        }

        private void OnDisable()
        {
            LeanTween.cancel(gameObject);
        }

        private void LateUpdate()
        {
            EventSystem eventSystem = EventSystem.current;
            GameObject selected = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
            if (selected == lastSelected)
                return;

            lastSelected = selected;

            RectTransform content = scrollRect.content;
            RectTransform viewport = scrollRect.viewport != null ? scrollRect.viewport : (RectTransform)scrollRect.transform;
            if (selected == null || content == null || !selected.transform.IsChildOf(content))
                return;

            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, selected.transform);
            Rect viewRect = viewport.rect;

            float offset = 0f;
            if (bounds.max.y + padding > viewRect.yMax)
                offset = bounds.max.y + padding - viewRect.yMax;
            else if (bounds.min.y - padding < viewRect.yMin)
                offset = bounds.min.y - padding - viewRect.yMin;

            if (Mathf.Approximately(offset, 0f))
                return;

            float maxY = Mathf.Max(0f, content.rect.height - viewRect.height);
            float targetY = Mathf.Clamp(content.anchoredPosition.y - offset, 0f, maxY);

            scrollRect.StopMovement();
            LeanTween.cancel(gameObject);
            LeanTween.value(gameObject, content.anchoredPosition.y, targetY, scrollDuration)
                .setEase(LeanTweenType.easeOutQuad)
                .setIgnoreTimeScale(true)
                .setOnUpdate(y => content.anchoredPosition = new Vector2(content.anchoredPosition.x, y));
        }
    }
}

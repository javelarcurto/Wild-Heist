using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WildHeist.UI
{
    /// <summary>
    /// Shared interaction treatment for the Wild Heist menu buttons.
    /// Sprite swaps and LeanTween feedback are intentionally kept in one component
    /// so every menu button behaves consistently for mouse and controller input.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class JuicyUIButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        [Header("Visuals")]
        [SerializeField] private Image targetImage;
        [SerializeField] private Sprite normalSprite;
        [SerializeField] private Sprite hoverSprite;
        [SerializeField, Min(1f)] private float hoverScale = 1.08f;
        [SerializeField, Min(0.01f)] private float hoverDuration = 0.16f;

        [Header("Juice Targets")]
        [SerializeField] private RectTransform iconTransform;
        [SerializeField] private RectTransform textTransform;

        [Header("UI Audio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioSource hoverAudioSource;
        [SerializeField] private AudioClip hoverClip;
        [SerializeField] private AudioClip selectClip;
        [SerializeField] private AudioClip cancelClip;
        [SerializeField] private bool useCancelClipOnClick;
        [SerializeField] private bool clickFeedbackFromInspector;

        private Button button;
        private Vector3 baseScale = Vector3.one;
        private Vector3 iconBaseScale = Vector3.one;
        private Vector3 textBaseScale = Vector3.one;
        private bool isHovered;
        private bool isSelected;
        private bool isBaseScaleInitialized;

        public void SetSelected(bool selected)
        {
            isSelected = selected;
            SetSprite(isSelected || isHovered ? hoverSprite : normalSprite);
        }

        public void Configure(
            Image image,
            Sprite normal,
            Sprite hover,
            AudioSource source,
            AudioClip hoverSound,
            AudioClip selectSound,
            AudioClip cancelSound,
            RectTransform icon,
            RectTransform text,
            bool cancelOnClick = false,
            AudioSource hoverSource = null)
        {
            targetImage = image;
            normalSprite = normal;
            hoverSprite = hover != null ? hover : normal;
            audioSource = source;
            hoverAudioSource = hoverSource != null ? hoverSource : source;
            hoverClip = hoverSound;
            selectClip = selectSound;
            cancelClip = cancelSound;
            iconTransform = icon;
            textTransform = text;
            useCancelClipOnClick = cancelOnClick;

            InitializeBaseScales();
            ResetVisualState();
        }

        private void Awake()
        {
            button = GetComponent<Button>();
            if (button != null)
                button.transition = Selectable.Transition.None;

            InitializeBaseScales();
            ResetVisualState();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (!Application.isPlaying && targetImage != null && normalSprite != null)
            {
                targetImage.sprite = normalSprite;
            }
        }
#endif

        private void OnEnable()
        {
            if (button == null)
                button = GetComponent<Button>();

            if (button != null)
            {
                button.onClick.RemoveListener(HandleClick);
                if (!clickFeedbackFromInspector)
                    button.onClick.AddListener(HandleClick);
            }

            InitializeBaseScales();
            ResetVisualState();
        }

        private void OnDisable()
        {
            if (button != null)
                button.onClick.RemoveListener(HandleClick);

            ResetVisualState();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!IsInteractable())
                return;

            TakeFocus(eventData);
            ApplyHoverState(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            ReleaseFocus(eventData);
            ApplyHoverState(false);
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (!IsInteractable())
                return;

            ApplyHoverState(true);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            ApplyHoverState(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!IsInteractable())
                return;

            CancelAllTweens();
            LeanTween.scale(gameObject, baseScale * 0.94f, 0.07f)
                .setEase(LeanTweenType.easeOutQuad)
                .setIgnoreTimeScale(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!IsInteractable())
                return;

            AnimateState(
                isHovered ? baseScale * hoverScale : baseScale,
                isHovered ? 1.08f : 1f,
                isHovered ? 1.025f : 1f,
                0.12f,
                LeanTweenType.easeOutBack);
        }

        public void HandleClick()
        {
            // Click audio is intentionally owned by the Button.onClick path only.
            // PointerDown is visual feedback and must never emit a second click sound.
            PlayClickSound();

            CancelAllTweens();
            transform.localScale = baseScale * 0.94f;
            Vector3 targetScale = isHovered ? (baseScale * hoverScale) : baseScale;
            LeanTween.scale(gameObject, targetScale, 0.18f)
                .setEase(LeanTweenType.easeOutBack)
                .setIgnoreTimeScale(true);
        }

        private void ApplyHoverState(bool hover)
        {
            if (isHovered == hover)
                return;

            isHovered = hover;
            SetSprite(isHovered || isSelected ? hoverSprite : normalSprite);

            if (isHovered)
            {
                PlayHoverSound();
                AnimateState(baseScale * hoverScale, 1.08f, 1.025f, hoverDuration, LeanTweenType.easeOutBack);
            }
            else
            {
                AnimateState(baseScale, 1f, 1f, hoverDuration, LeanTweenType.easeInOutSine);
            }
        }

        private bool IsInteractable()
        {
            return button == null || button.interactable;
        }

        private void TakeFocus(BaseEventData eventData)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null || eventSystem.alreadySelecting)
                return;

            GameObject current = eventSystem.currentSelectedGameObject;
            if (current != null && current.TryGetComponent(out TMP_InputField inputField) && inputField.isFocused)
                return;

            eventSystem.SetSelectedGameObject(gameObject, eventData);
        }

        private void ReleaseFocus(BaseEventData eventData)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem != null && !eventSystem.alreadySelecting && eventSystem.currentSelectedGameObject == gameObject)
                eventSystem.SetSelectedGameObject(null, eventData);
        }

        private void InitializeBaseScales()
        {
            if (isBaseScaleInitialized)
                return;

            baseScale = (transform.localScale != Vector3.zero && transform.localScale.x > 0.01f)
                ? transform.localScale
                : Vector3.one;

            if (iconTransform != null)
            {
                iconBaseScale = (iconTransform.localScale != Vector3.zero && iconTransform.localScale.x > 0.01f)
                    ? iconTransform.localScale
                    : Vector3.one;
            }

            if (textTransform != null)
            {
                textBaseScale = (textTransform.localScale != Vector3.zero && textTransform.localScale.x > 0.01f)
                    ? textTransform.localScale
                    : Vector3.one;
            }

            isBaseScaleInitialized = true;
        }

        public void ResetVisualState()
        {
            CancelAllTweens();
            isHovered = false;
            SetSprite(isSelected ? hoverSprite : normalSprite);

            transform.localScale = baseScale;

            if (iconTransform != null)
                iconTransform.localScale = iconBaseScale;

            if (textTransform != null)
                textTransform.localScale = textBaseScale;
        }

        private void CancelAllTweens()
        {
            if (!Application.isPlaying)
                return;

            LeanTween.cancel(gameObject);

            if (iconTransform != null)
                LeanTween.cancel(iconTransform.gameObject);

            if (textTransform != null)
                LeanTween.cancel(textTransform.gameObject);
        }

        private void SetSprite(Sprite sprite)
        {
            if (targetImage != null && sprite != null)
                targetImage.sprite = sprite;
        }

        private void AnimateState(Vector3 targetButtonScale, float iconMultiplier, float textMultiplier, float duration, LeanTweenType ease)
        {
            CancelAllTweens();

            LeanTween.scale(gameObject, targetButtonScale, duration)
                .setEase(ease)
                .setIgnoreTimeScale(true);

            if (iconTransform != null)
            {
                LeanTween.scale(iconTransform.gameObject, iconBaseScale * iconMultiplier, duration)
                    .setEase(ease)
                    .setIgnoreTimeScale(true);
            }

            if (textTransform != null)
            {
                LeanTween.scale(textTransform.gameObject, textBaseScale * textMultiplier, duration)
                    .setEase(ease)
                    .setIgnoreTimeScale(true);
            }
        }

        private void PlayClickSound()
        {
            PlayClip(useCancelClipOnClick ? cancelClip : selectClip);
        }

        private void PlayHoverSound()
        {
            if (hoverClip == null)
                return;

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayUISoundFromClip(hoverClip, 1f, 1f);
                return;
            }

            AudioSource source = hoverAudioSource != null ? hoverAudioSource : audioSource;
            if (source == null)
            {
                AudioSource parentSource = GetComponentInParent<AudioSource>();
                if (parentSource != null)
                {
                    Transform hoverChild = parentSource.transform.Find("HoverAudio");
                        source = hoverChild != null ? hoverChild.GetComponent<AudioSource>() : parentSource;
                }
            }

            if (source == null)
                source = FindSceneAudioSource("HoverAudio");

            if (source != null)
                source.PlayOneShot(hoverClip);
        }

        private void PlayClip(AudioClip clip)
        {
            if (clip == null)
                return;

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayUISoundFromClip(clip, 1f, 1f);
                return;
            }

            if (audioSource == null)
                audioSource = GetComponentInParent<AudioSource>();

            if (audioSource == null)
                audioSource = FindSceneAudioSource("UIAudio");

            if (audioSource != null)
                audioSource.PlayOneShot(clip);
        }

        private AudioSource FindSceneAudioSource(string childName)
        {
            GameObject audioObject = GameObject.Find("UIAudio");
            if (audioObject == null)
                return null;

            if (childName == "UIAudio")
                return audioObject.GetComponent<AudioSource>();

            Transform child = audioObject.transform.Find(childName);
            return child != null ? child.GetComponent<AudioSource>() : audioObject.GetComponent<AudioSource>();
        }
    }
}

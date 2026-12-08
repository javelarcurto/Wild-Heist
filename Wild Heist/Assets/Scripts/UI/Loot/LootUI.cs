using System.Collections;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using WildHeist.Localization;

public class LootUI : MonoBehaviour
{
    #region Settings & References

    public static LootUI Instance { get; private set; }

    [Header("UI Text References")]
    [SerializeField] private TextMeshProUGUI headerText;
    [SerializeField] private TextMeshProUGUI valueText;
    [SerializeField] private TextMeshProUGUI notificationText;

    [Header("Formatting")]
    [SerializeField] private string headerLabel = "STOLEN AMOUNT";
    [SerializeField] private string currencySymbol = "$";
    [SerializeField] private float notificationDuration = 3f;

    [Header("Juice & Feedback")]
    [SerializeField] private RectTransform punchTarget;
    [SerializeField, Min(1f)] private float punchScale = 1.2f;
    [SerializeField, Min(0.01f)] private float punchDuration = 0.25f;
    [SerializeField, Min(0f)] private float countDuration = 0.35f;

    private int displayedValue;
    private int countTweenId = -1;
    private Vector3 punchBaseScale = Vector3.one;
    private Coroutine notificationCoroutine;

    #endregion
    #region Lifecycle

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;

        if (punchTarget == null && valueText != null)
            punchTarget = valueText.rectTransform;

        if (punchTarget != null)
            punchBaseScale = punchTarget.localScale;
    }

    private void Start()
    {
        if (GetComponent<ObjectiveHUDUI>() == null && ObjectiveHUDUI.Instance == null)
            gameObject.AddComponent<ObjectiveHUDUI>();

        int initialValue = 0;
        if (LootValueManager.Instance != null)
            initialValue = LootValueManager.Instance.TotalLootValue;

        displayedValue = initialValue;
        UpdateLootDisplay(initialValue);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void OnEnable()
    {
        SubscribeToEvents();
        LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
    }

    private void OnDisable()
    {
        UnsubscribeFromEvents();
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;

        if (countTweenId != -1)
        {
            LeanTween.cancel(countTweenId);
            countTweenId = -1;
        }

        if (punchTarget != null)
        {
            LeanTween.cancel(punchTarget.gameObject);
            punchTarget.localScale = punchBaseScale;
        }

        if (notificationText != null)
        {
            LeanTween.cancel(notificationText.gameObject);
        }
    }

    #endregion
    #region Event Handling

    private void SubscribeToEvents()
    {
        if (LootValueManager.Instance != null)
        {
            LootValueManager.Instance.OnTotalLootValueChanged -= HandleLootValueChanged;
            LootValueManager.Instance.OnTotalLootValueChanged += HandleLootValueChanged;

            LootValueManager.Instance.OnLootDeliveredFeedback -= HandleLootDeliveredFeedback;
            LootValueManager.Instance.OnLootDeliveredFeedback += HandleLootDeliveredFeedback;
        }
    }

    private void UnsubscribeFromEvents()
    {
        if (LootValueManager.Instance != null)
        {
            LootValueManager.Instance.OnTotalLootValueChanged -= HandleLootValueChanged;
            LootValueManager.Instance.OnLootDeliveredFeedback -= HandleLootDeliveredFeedback;
        }
    }

    private void Update()
    {
        if (LootValueManager.Instance != null && valueText != null)
        {
            if (valueText.text == string.Empty || (valueText.text == $"{currencySymbol} 0" && LootValueManager.Instance.TotalLootValue != 0))
            {
                displayedValue = LootValueManager.Instance.TotalLootValue;
                UpdateLootDisplay(displayedValue);
                SubscribeToEvents();
            }
        }
    }

    private void HandleLootValueChanged(int previousValue, int newValue)
    {
        AnimateLootValue(previousValue, newValue);
    }

    private void HandleLocaleChanged(Locale _)
    {
        UpdateLootDisplay(displayedValue);
    }

    private void HandleLootDeliveredFeedback(string itemKey, int amount)
    {
        string localizedName = LocalizationHelper.Get("Loots", itemKey, itemKey);
        ShowNotification($"+ {currencySymbol} {FormatValue(amount)} ({localizedName})");
    }

    #endregion
    #region Juice & Display

    public void AnimateLootValue(int fromValue, int toValue)
    {
        PlayPunchFeedback();

        if (countTweenId != -1)
        {
            LeanTween.cancel(countTweenId);
            countTweenId = -1;
        }

        if (countDuration <= 0f || fromValue == toValue)
        {
            displayedValue = toValue;
            UpdateLootDisplay(toValue);
            return;
        }

        countTweenId = LeanTween.value(gameObject, fromValue, toValue, countDuration)
            .setEase(LeanTweenType.easeOutQuad)
            .setIgnoreTimeScale(true)
            .setOnUpdate((float val) =>
            {
                displayedValue = Mathf.RoundToInt(val);
                UpdateLootDisplay(displayedValue);
            })
            .setOnComplete(() =>
            {
                displayedValue = toValue;
                UpdateLootDisplay(toValue);
                countTweenId = -1;
            }).id;
    }

    public void PlayPunchFeedback()
    {
        if (punchTarget == null)
            return;

        LeanTween.cancel(punchTarget.gameObject);
        punchTarget.localScale = punchBaseScale * punchScale;
        LeanTween.scale(punchTarget.gameObject, punchBaseScale, punchDuration)
            .setEase(LeanTweenType.easeOutBack)
            .setIgnoreTimeScale(true);
    }

    private void UpdateLootDisplay(int totalValue)
    {
        if (headerText != null)
            headerText.text = LocalizationHelper.GetUI("HUD_STOLEN_AMOUNT", headerLabel);

        if (valueText != null)
            valueText.text = $"{currencySymbol} {FormatValue(totalValue)}";
    }

    private string FormatValue(int value)
    {
        return value.ToString("N0", new CultureInfo("pt-BR"));
    }

    public void ShowNotification(string message)
    {
        if (notificationText == null)
            return;

        if (notificationCoroutine != null)
            StopCoroutine(notificationCoroutine);

        notificationCoroutine = StartCoroutine(NotificationRoutine(message));
    }

    private IEnumerator NotificationRoutine(string message)
    {
        notificationText.text = message;
        notificationText.gameObject.SetActive(true);

        RectTransform notifRect = notificationText.rectTransform;
        LeanTween.cancel(notificationText.gameObject);
        Vector2 originalAnchored = notifRect.anchoredPosition;

        notificationText.alpha = 0f;
        notifRect.localScale = Vector3.one * 0.85f;

        LeanTween.value(notificationText.gameObject, 0f, 1f, 0.2f)
            .setEase(LeanTweenType.easeOutQuad)
            .setIgnoreTimeScale(true)
            .setOnUpdate((float a) => notificationText.alpha = a);

        LeanTween.scale(notificationText.gameObject, Vector3.one, 0.25f)
            .setEase(LeanTweenType.easeOutBack)
            .setIgnoreTimeScale(true);

        yield return new WaitForSeconds(notificationDuration * 0.7f);

        float fadeDuration = notificationDuration * 0.3f;
        LeanTween.value(notificationText.gameObject, 1f, 0f, fadeDuration)
            .setEase(LeanTweenType.easeInQuad)
            .setIgnoreTimeScale(true)
            .setOnUpdate((float a) => notificationText.alpha = a);

        LeanTween.moveY(notifRect, originalAnchored.y + 16f, fadeDuration)
            .setEase(LeanTweenType.easeInQuad)
            .setIgnoreTimeScale(true);

        yield return new WaitForSeconds(fadeDuration);

        notifRect.anchoredPosition = originalAnchored;
        notificationText.alpha = 0f;
        notificationText.gameObject.SetActive(false);
        notificationCoroutine = null;
    }

    #endregion
}

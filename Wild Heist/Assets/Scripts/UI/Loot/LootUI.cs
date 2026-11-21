using System.Collections;
using System.Globalization;
using TMPro;
using UnityEngine;

public class LootUI : MonoBehaviour
{
    #region Settings & References

    public static LootUI Instance { get; private set; }

    [Header("UI Text References")]
    [SerializeField] private TextMeshProUGUI headerText;
    [SerializeField] private TextMeshProUGUI valueText;
    [SerializeField] private TextMeshProUGUI notificationText;

    [Header("Formatting")]
    [SerializeField] private string headerLabel = "";
    [SerializeField] private string currencySymbol = "$";
    [SerializeField] private float notificationDuration = 3f;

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
    }

    private void Start()
    {
        if (GetComponent<ObjectiveHUDUI>() == null && ObjectiveHUDUI.Instance == null)
            gameObject.AddComponent<ObjectiveHUDUI>();

        UpdateLootDisplay(0);

        if (LootValueManager.Instance != null)
            UpdateLootDisplay(LootValueManager.Instance.TotalLootValue);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void OnEnable() => SubscribeToEvents();
    private void OnDisable() => UnsubscribeFromEvents();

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
            if (valueText.text == string.Empty || valueText.text == $"{currencySymbol} 0" && LootValueManager.Instance.TotalLootValue != 0)
            {
                UpdateLootDisplay(LootValueManager.Instance.TotalLootValue);
                SubscribeToEvents();
            }
        }
    }

    private void HandleLootValueChanged(int previousValue, int newValue)
    {
        UpdateLootDisplay(newValue);
    }

    private void HandleLootDeliveredFeedback(string itemName, int amount)
    {
        ShowNotification($"+ {currencySymbol} {FormatValue(amount)} ({itemName})");
    }

    #endregion
    #region Display

    private void UpdateLootDisplay(int totalValue)
    {
        if (headerText != null)
            headerText.text = headerLabel;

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
        notificationText.alpha = 1f;

        yield return new WaitForSeconds(notificationDuration * 0.7f);

        float fadeDuration = notificationDuration * 0.3f;
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            notificationText.alpha = Mathf.Clamp01(1f - (elapsed / fadeDuration));
            yield return null;
        }

        notificationText.alpha = 0f;
        notificationText.gameObject.SetActive(false);
        notificationCoroutine = null;
    }

    #endregion
}
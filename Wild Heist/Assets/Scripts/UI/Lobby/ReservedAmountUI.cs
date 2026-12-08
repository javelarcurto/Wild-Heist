using System.Collections;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using WildHeist.Localization;

[DisallowMultipleComponent]
public sealed class ReservedAmountUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI valueText;

    [Header("Display Settings")]
    [SerializeField] private string defaultTitle = "Reserved Amount";
    [SerializeField] private string currencySymbol = "$";
    [SerializeField] private bool useThousandsSeparator = true;

    private Coroutine bindCoroutine;
    private bool isBound;
    private static readonly CultureInfo BrazilianCulture = new CultureInfo("pt-BR");

    private void Awake()
    {
        RefreshTitle();
        UpdateDisplay(LobbyNetworkController.GetCurrentReservedAmount());
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
        RefreshTitle();
        UpdateDisplay(LobbyNetworkController.GetCurrentReservedAmount());

        if (bindCoroutine != null)
            StopCoroutine(bindCoroutine);

        bindCoroutine = StartCoroutine(BindWhenReady());
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;

        if (bindCoroutine != null)
        {
            StopCoroutine(bindCoroutine);
            bindCoroutine = null;
        }

        if (isBound && LobbyNetworkController.Instance != null)
            LobbyNetworkController.Instance.OnReservedAmountChanged -= HandleReservedAmountChanged;

        isBound = false;
    }

    private IEnumerator BindWhenReady()
    {
        UpdateDisplay(LobbyNetworkController.GetCurrentReservedAmount());

        while (LobbyNetworkController.Instance == null)
            yield return null;

        LobbyNetworkController.Instance.OnReservedAmountChanged -= HandleReservedAmountChanged;
        LobbyNetworkController.Instance.OnReservedAmountChanged += HandleReservedAmountChanged;
        isBound = true;

        UpdateDisplay(LobbyNetworkController.Instance.ReservedAmount);
    }

    private void HandleLocaleChanged(Locale _)
    {
        RefreshTitle();
    }

    private void RefreshTitle()
    {
        if (titleText != null)
            titleText.text = LocalizationHelper.GetUI("HUD_RESERVED_AMOUNT", defaultTitle);
    }

    private void HandleReservedAmountChanged(int previousValue, int newValue)
    {
        UpdateDisplay(newValue);
    }

    public void UpdateDisplay(int amount)
    {
        if (valueText == null)
            return;

        valueText.text = FormatValue(amount);
    }

    private string FormatValue(int amount)
    {
        string numberStr = useThousandsSeparator ? amount.ToString("N0", BrazilianCulture) : amount.ToString();
        return $"{currencySymbol}{numberStr}";
    }
}
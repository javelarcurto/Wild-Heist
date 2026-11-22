using System.Collections;
using System.Globalization;
using TMPro;
using UnityEngine;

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
        if (titleText != null && string.IsNullOrEmpty(titleText.text))
            titleText.text = defaultTitle;

        UpdateDisplay(LobbyNetworkController.GetCurrentReservedAmount());
    }

    private void OnEnable()
    {
        UpdateDisplay(LobbyNetworkController.GetCurrentReservedAmount());

        if (bindCoroutine != null)
            StopCoroutine(bindCoroutine);

        bindCoroutine = StartCoroutine(BindWhenReady());
    }

    private void OnDisable()
    {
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
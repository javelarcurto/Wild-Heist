using System.Collections;
using System.Globalization;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class EndGameResultUI : MonoBehaviour
{
    public static EndGameResultUI Instance { get; private set; }

    #region References

    [Header("Root & Panels")]
    [SerializeField] private GameObject resultPanelRoot;
    [SerializeField] private Image cardBackgroundImage;

    [Header("Title & Reason")]
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI reasonText;

    [Header("Financial Stats")]
    [SerializeField] private TextMeshProUGUI totalLootText;
    [SerializeField] private TextMeshProUGUI capturedPlayersText;
    [SerializeField] private TextMeshProUGUI penaltyText;
    [SerializeField] private TextMeshProUGUI finalMoneyText;
    [SerializeField] private TextMeshProUGUI targetMoneyText;

    [Header("Mandatory Items")]
    [SerializeField] private TextMeshProUGUI item1StatusText;
    [SerializeField] private TextMeshProUGUI item2StatusText;

    [Header("Countdown & Action")]
    [SerializeField] private TextMeshProUGUI countdownText;
    [SerializeField] private Button returnToLobbyButton;

    [Header("Styling")]
    [SerializeField] private Color victoryTitleColor = new Color(0.3f, 0.95f, 0.4f, 1f);
    [SerializeField] private Color defeatTitleColor = new Color(0.95f, 0.25f, 0.25f, 1f);
    [SerializeField] private Color victoryCardColor = new Color(0.12f, 0.16f, 0.13f, 0.96f);
    [SerializeField] private Color defeatCardColor = new Color(0.18f, 0.11f, 0.11f, 0.96f);
    [SerializeField] private string currencySymbol = "$";

    #endregion

    private Coroutine countdownCoroutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;

        if (resultPanelRoot != null)
            resultPanelRoot.SetActive(false);
    }

    private void OnEnable()
    {
        SubscribeToManager();
    }

    private void Start()
    {
        SubscribeToManager();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        UnsubscribeFromManager();
    }

    private void SubscribeToManager()
    {
        if (PhaseObjectiveManager.Instance != null)
        {
            PhaseObjectiveManager.Instance.OnEndGameResult -= HandleEndGameResult;
            PhaseObjectiveManager.Instance.OnEndGameResult += HandleEndGameResult;

            if (PhaseObjectiveManager.Instance.CurrentResult.HasValue)
                HandleEndGameResult(PhaseObjectiveManager.Instance.CurrentResult.Value);
        }
    }

    private void UnsubscribeFromManager()
    {
        if (PhaseObjectiveManager.Instance != null)
            PhaseObjectiveManager.Instance.OnEndGameResult -= HandleEndGameResult;
    }

    public void HandleEndGameResult(EndGameResultData data)
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (PlayerController.LocalInstance != null)
            PlayerController.LocalInstance.SetInputBlocked(true);

        if (titleText != null)
        {
            titleText.text = data.isVictory ? "VITÓRIA" : "DERROTA";
            titleText.color = data.isVictory ? victoryTitleColor : defeatTitleColor;
        }

        if (cardBackgroundImage != null)
            cardBackgroundImage.color = data.isVictory ? victoryCardColor : defeatCardColor;

        if (reasonText != null)
            reasonText.text = data.reasonMessage.ToString();

        string formattedLoot = data.totalLoot.ToString("N0", new CultureInfo("pt-BR"));
        string formattedPenalty = data.penaltyAmount.ToString("N0", new CultureInfo("pt-BR"));
        string formattedFinal = data.finalMoney.ToString("N0", new CultureInfo("pt-BR"));
        string formattedTarget = data.targetMoney.ToString("N0", new CultureInfo("pt-BR"));

        if (totalLootText != null)
            totalLootText.text = $"{currencySymbol} {formattedLoot}";

        if (capturedPlayersText != null)
        {
            if (data.capturedCount == 0)
                capturedPlayersText.text = "Nenhum";
            else if (data.capturedCount == 1)
                capturedPlayersText.text = "1 jogador";
            else
                capturedPlayersText.text = $"{data.capturedCount} jogadores";
        }

        if (penaltyText != null)
        {
            if (data.penaltyAmount > 0)
                penaltyText.text = $"- {currencySymbol} {formattedPenalty}";
            else
                penaltyText.text = $"{currencySymbol} 0";
        }

        if (finalMoneyText != null)
        {
            string colorHex = data.finalMoney >= data.targetMoney ? "#44EE66" : "#FF6666";
            finalMoneyText.text = $"<color={colorHex}>{currencySymbol} {formattedFinal}</color>";
        }

        if (targetMoneyText != null)
            targetMoneyText.text = $"{currencySymbol} {formattedTarget}";

        string item1 = data.item1Name.ToString();
        if (string.IsNullOrEmpty(item1)) item1 = "Pedra Ostro";

        string item2 = data.item2Name.ToString();
        if (string.IsNullOrEmpty(item2)) item2 = "Coroa da Inglaterra";

        if (item1StatusText != null)
        {
            string check = data.item1Collected ? "<color=#44EE66>[✔] Coletada</color>" : "<color=#FF5555>[✘] Não coletada</color>";
            item1StatusText.text = $"{item1}: {check}";
        }

        if (item2StatusText != null)
        {
            string check = data.item2Collected ? "<color=#44EE66>[✔] Coletada</color>" : "<color=#FF5555>[✘] Não coletada</color>";
            item2StatusText.text = $"{item2}: {check}";
        }

        if (returnToLobbyButton != null)
        {
            bool isHost = NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
            returnToLobbyButton.gameObject.SetActive(isHost);
            returnToLobbyButton.onClick.RemoveAllListeners();
            returnToLobbyButton.onClick.AddListener(OnReturnToLobbyClicked);
        }

        if (resultPanelRoot != null)
            resultPanelRoot.SetActive(true);

        if (countdownCoroutine != null)
            StopCoroutine(countdownCoroutine);

        countdownCoroutine = StartCoroutine(CountdownRoutine(10));
    }

    private IEnumerator CountdownRoutine(int totalSeconds)
    {
        for (int s = totalSeconds; s >= 0; s--)
        {
            if (countdownText != null)
                countdownText.text = $"Retornando ao Lobby em {s}s...";

            yield return new WaitForSeconds(1f);
        }
    }

    private void OnReturnToLobbyClicked()
    {
        if (PhaseObjectiveManager.Instance != null)
            PhaseObjectiveManager.Instance.RequestImmediateReturnToLobbyRpc();
    }
}
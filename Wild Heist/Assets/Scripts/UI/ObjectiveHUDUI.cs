using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ObjectiveHUDUI : MonoBehaviour
{
    public static ObjectiveHUDUI Instance { get; private set; }

    [Header("UI Text References")]
    [SerializeField] private TextMeshProUGUI financialGoalText;
    [SerializeField] private TextMeshProUGUI item1Text;
    [SerializeField] private TextMeshProUGUI item2Text;

    [Header("Styling")]
    [SerializeField] private Color pendingColor = new Color(0.9f, 0.9f, 0.9f, 1f);
    [SerializeField] private Color completedColor = new Color(0.2f, 0.95f, 0.3f, 1f);
    [SerializeField] private string currencySymbol = "$";

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        SubscribeToEvents();
        RefreshDisplay();
    }

    private void OnEnable()
    {
        SubscribeToEvents();
        RefreshDisplay();
    }

    private void OnDisable()
    {
        UnsubscribeFromEvents();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        UnsubscribeFromEvents();
    }

    private void SubscribeToEvents()
    {
        if (LootValueManager.Instance != null)
        {
            LootValueManager.Instance.OnTotalLootValueChanged -= HandleLootValueChanged;
            LootValueManager.Instance.OnTotalLootValueChanged += HandleLootValueChanged;
        }

        if (PhaseObjectiveManager.Instance != null)
        {
            PhaseObjectiveManager.Instance.OnTargetMoneyChanged -= HandleTargetMoneyChanged;
            PhaseObjectiveManager.Instance.OnTargetMoneyChanged += HandleTargetMoneyChanged;

            PhaseObjectiveManager.Instance.OnMandatoryItemsChanged -= HandleMandatoryItemsChanged;
            PhaseObjectiveManager.Instance.OnMandatoryItemsChanged += HandleMandatoryItemsChanged;
        }
    }

    private void UnsubscribeFromEvents()
    {
        if (LootValueManager.Instance != null)
            LootValueManager.Instance.OnTotalLootValueChanged -= HandleLootValueChanged;

        if (PhaseObjectiveManager.Instance != null)
        {
            PhaseObjectiveManager.Instance.OnTargetMoneyChanged -= HandleTargetMoneyChanged;
            PhaseObjectiveManager.Instance.OnMandatoryItemsChanged -= HandleMandatoryItemsChanged;
        }
    }

    private void Update()
    {
        if (PhaseObjectiveManager.Instance != null && financialGoalText != null)
            RefreshDisplay();
    }

    private void HandleLootValueChanged(int previous, int current)
    {
        RefreshDisplay();
    }

    private void HandleTargetMoneyChanged(int newTarget)
    {
        RefreshDisplay();
    }

    private void HandleMandatoryItemsChanged(bool item1Delivered, bool item2Delivered)
    {
        RefreshDisplay();
    }

    public void RefreshDisplay()
    {
        int currentLoot = LootValueManager.Instance != null ? LootValueManager.Instance.TotalLootValue : 0;
        int targetGoal = PhaseObjectiveManager.Instance != null ? PhaseObjectiveManager.Instance.TargetMoney : 10000;

        bool item1Done = PhaseObjectiveManager.Instance != null && PhaseObjectiveManager.Instance.IsItem1Delivered;
        bool item2Done = PhaseObjectiveManager.Instance != null && PhaseObjectiveManager.Instance.IsItem2Delivered;

        PhaseObjectiveData objData = PhaseObjectiveManager.Instance != null ? PhaseObjectiveManager.Instance.ObjectiveData : null;
        string name1 = objData != null ? objData.MandatoryItem1Name : "Ostro Stone";
        string name2 = objData != null ? objData.MandatoryItem2Name : "The British Crown";

        if (financialGoalText != null)
        {
            string formattedCurrent = currentLoot.ToString("N0", new CultureInfo("pt-BR"));
            string formattedTarget = targetGoal.ToString("N0", new CultureInfo("pt-BR"));
            bool metGoal = currentLoot >= targetGoal;
            string colorHex = metGoal ? "#33EE55" : "#FFFFFF";

            financialGoalText.text = $"Goal: <color={colorHex}>{currencySymbol} {formattedCurrent}</color> / {currencySymbol} {formattedTarget}";
        }

        if (item1Text != null)
        {
            string mark = item1Done ? "<color=#33EE55>[✔]</color>" : "<color=#AAAAAA>[  ]</color>";
            string textColor = item1Done ? "#33EE55" : "#EEEEEE";
            item1Text.text = $"{mark} <color={textColor}>{name1}</color>";
        }

        if (item2Text != null)
        {
            string mark = item2Done ? "<color=#33EE55>[✔]</color>" : "<color=#AAAAAA>[  ]</color>";
            string textColor = item2Done ? "#33EE55" : "#EEEEEE";
            item2Text.text = $"{mark} <color={textColor}>{name2}</color>";
        }
    }
}
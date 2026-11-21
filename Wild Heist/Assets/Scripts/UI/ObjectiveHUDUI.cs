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

    [Header("Optional Indicator References")]
    [SerializeField] private Image item1Indicator;
    [SerializeField] private Image item2Indicator;

    [Header("Styling")]
    [SerializeField] private Color pendingColor = new Color(0.9f, 0.9f, 0.9f, 1f);
    [SerializeField] private Color completedColor = new Color(0.2f, 0.95f, 0.3f, 1f);
    [SerializeField] private string currencySymbol = "$";

    private RectTransform rootPanel;
    private bool isDynamicallyCreated;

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
        EnsureUIElementsExist();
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
        {
            LootValueManager.Instance.OnTotalLootValueChanged -= HandleLootValueChanged;
        }

        if (PhaseObjectiveManager.Instance != null)
        {
            PhaseObjectiveManager.Instance.OnTargetMoneyChanged -= HandleTargetMoneyChanged;
            PhaseObjectiveManager.Instance.OnMandatoryItemsChanged -= HandleMandatoryItemsChanged;
        }
    }

    private void Update()
    {
        // Periodic check to ensure events are wired if managers spawn asynchronously
        if (PhaseObjectiveManager.Instance != null && financialGoalText != null)
        {
            RefreshDisplay();
        }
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

        string name1 = PhaseObjectiveManager.Instance != null ? PhaseObjectiveManager.Instance.Item1Name : "Pedra Ostro";
        string name2 = PhaseObjectiveManager.Instance != null ? PhaseObjectiveManager.Instance.Item2Name : "Coroa da Inglaterra";

        if (financialGoalText != null)
        {
            string formattedCurrent = currentLoot.ToString("N0", new CultureInfo("pt-BR"));
            string formattedTarget = targetGoal.ToString("N0", new CultureInfo("pt-BR"));
            bool metGoal = currentLoot >= targetGoal;
            string colorHex = metGoal ? "#33EE55" : "#FFFFFF";

            financialGoalText.text = $"Meta: <color={colorHex}>{currencySymbol} {formattedCurrent}</color> / {currencySymbol} {formattedTarget}";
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

        if (item1Indicator != null)
            item1Indicator.color = item1Done ? completedColor : pendingColor;

        if (item2Indicator != null)
            item2Indicator.color = item2Done ? completedColor : pendingColor;
    }

    private void EnsureUIElementsExist()
    {
        if (financialGoalText != null && item1Text != null && item2Text != null)
            return;

        // Try finding existing LootUI in scene to attach under it or next to it
        LootUI existingLootUI = FindFirstObjectByType<LootUI>();
        Transform parentTransform = existingLootUI != null ? existingLootUI.transform : transform;

        // Find font from scene
        TMP_FontAsset font = null;
        TextMeshProUGUI anyTmp = FindFirstObjectByType<TextMeshProUGUI>();
        if (anyTmp != null) font = anyTmp.font;

        if (financialGoalText == null)
        {
            GameObject goalObj = new GameObject("Objective_FinancialGoal", typeof(RectTransform), typeof(TextMeshProUGUI));
            goalObj.transform.SetParent(parentTransform, false);
            RectTransform rt = goalObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(1, 1);
            rt.anchoredPosition = new Vector2(-40, -110);
            rt.sizeDelta = new Vector2(400, 36);

            financialGoalText = goalObj.GetComponent<TextMeshProUGUI>();
            if (font != null) financialGoalText.font = font;
            financialGoalText.fontSize = 22;
            financialGoalText.alignment = TextAlignmentOptions.Right;
            financialGoalText.textWrappingMode = TextWrappingModes.NoWrap;
        }

        if (item1Text == null)
        {
            GameObject itemObj = new GameObject("Objective_Item1", typeof(RectTransform), typeof(TextMeshProUGUI));
            itemObj.transform.SetParent(parentTransform, false);
            RectTransform rt = itemObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(1, 1);
            rt.anchoredPosition = new Vector2(-40, -150);
            rt.sizeDelta = new Vector2(400, 32);

            item1Text = itemObj.GetComponent<TextMeshProUGUI>();
            if (font != null) item1Text.font = font;
            item1Text.fontSize = 19;
            item1Text.alignment = TextAlignmentOptions.Right;
            item1Text.textWrappingMode = TextWrappingModes.NoWrap;
        }

        if (item2Text == null)
        {
            GameObject itemObj = new GameObject("Objective_Item2", typeof(RectTransform), typeof(TextMeshProUGUI));
            itemObj.transform.SetParent(parentTransform, false);
            RectTransform rt = itemObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(1, 1);
            rt.anchoredPosition = new Vector2(-40, -185);
            rt.sizeDelta = new Vector2(400, 32);

            item2Text = itemObj.GetComponent<TextMeshProUGUI>();
            if (font != null) item2Text.font = font;
            item2Text.fontSize = 19;
            item2Text.alignment = TextAlignmentOptions.Right;
            item2Text.textWrappingMode = TextWrappingModes.NoWrap;
        }

        isDynamicallyCreated = true;
        if (isDynamicallyCreated) { }
    }
}

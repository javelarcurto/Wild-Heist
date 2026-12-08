using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using WildHeist.Localization;

/// <summary>Shows the most advanced Alarmist heading to an alarm panel, with a progress bar and the time left before the final alarm is raised.</summary>
[AddComponentMenu("Wild Heist/UI/Alarmist Threat UI")]
public class AlarmistThreatUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CanvasGroup panel;
    [SerializeField] private Image progressFill;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI countdownText;

    [Header("Texts")]
    [SerializeField] private string titleMessage = "A guard is going for the alarm panel!";
    [SerializeField] private string countdownFormat = "Intercept before the alarm is raised: {0}s";

    private bool loggedMissingReferences;

    private void Start()
    {
        if (panel == null || progressFill == null || titleText == null || countdownText == null)
        {
            if (!loggedMissingReferences)
            {
                Debug.LogError($"[{nameof(AlarmistThreatUI)}] '{name}' needs panel, progressFill, titleText and countdownText assigned.");
                loggedMissingReferences = true;
            }

            enabled = false;
            return;
        }

        RefreshTitle();
        SetVisible(false);
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
        RefreshTitle();
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
    }

    private void HandleLocaleChanged(Locale _)
    {
        RefreshTitle();
    }

    private void RefreshTitle()
    {
        if (titleText != null)
            titleText.text = LocalizationHelper.GetUI("HUD_ALARM_THREAT_TITLE", titleMessage);
    }

    private void Update()
    {
        AlarmBehavior threat = FindMostAdvancedThreat();
        bool visible = threat != null && AlarmSystem.Instance != null && AlarmSystem.Instance.CanRaise;
        SetVisible(visible);

        if (!visible)
            return;

        progressFill.fillAmount = threat.ThreatProgress;
        countdownText.text = LocalizationHelper.FormatUI(
            "HUD_ALARM_THREAT_COUNTDOWN",
            countdownFormat,
            Mathf.CeilToInt(threat.SecondsUntilRaise));
    }

    private static AlarmBehavior FindMostAdvancedThreat()
    {
        AlarmBehavior best = null;
        IReadOnlyList<AlarmBehavior> instances = AlarmBehavior.ActiveInstances;

        for (int i = 0; i < instances.Count; i++)
        {
            AlarmBehavior candidate = instances[i];
            if (candidate == null || !candidate.IsThreatening)
                continue;

            if (best == null || candidate.ThreatProgress > best.ThreatProgress)
                best = candidate;
        }

        return best;
    }

    private void SetVisible(bool visible)
    {
        if (panel == null)
            return;

        panel.alpha = visible ? 1f : 0f;
        panel.blocksRaycasts = false;
        panel.interactable = false;
    }
}

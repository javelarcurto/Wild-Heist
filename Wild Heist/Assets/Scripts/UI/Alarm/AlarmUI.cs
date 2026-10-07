using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class AlarmUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Image[] levelIndicators;
    [SerializeField] private PopupUi[] levelPopups;
    [SerializeField] private TextMeshProUGUI timerText;

    [Header("Colors")]
    [SerializeField] private Color inactiveColor = Color.white;
    [SerializeField] private Color activeColor = new Color(0.9f, 0.1f, 0.1f, 1f);

    private bool hasInitialized;
    private int displayedLevel;
    private int displayedSeconds = -1;

    private void Start()
    {
        if (levelIndicators == null || levelIndicators.Length == 0)
            Debug.LogError($"[{nameof(AlarmUI)}] '{name}' has no level indicators assigned.");

        if (timerText == null)
            Debug.LogError($"[{nameof(AlarmUI)}] '{name}' has no timer text assigned.");

        if (AlarmSystem.Instance == null)
            Debug.LogError($"[{nameof(AlarmUI)}] '{name}' found no {nameof(AlarmSystem)} in the scene.");

        ApplyLevel(0);
        SetTimerVisible(false);
    }

    private void Update()
    {
        AlarmSystem alarmSystem = AlarmSystem.Instance;
        if (alarmSystem == null || !alarmSystem.IsSpawned)
            return;

        int level = alarmSystem.Level;

        if (!hasInitialized)
        {
            hasInitialized = true;
            displayedLevel = level;
            ApplyLevel(level);
        }
        else if (level != displayedLevel)
        {
            int previousLevel = displayedLevel;
            displayedLevel = level;
            ApplyLevel(level);

            for (int i = previousLevel; i < level; i++)
                PlayPopup(i);
        }

        UpdateTimer(alarmSystem, level);
    }

    private void ApplyLevel(int level)
    {
        if (levelIndicators == null)
            return;

        for (int i = 0; i < levelIndicators.Length; i++)
        {
            if (levelIndicators[i] != null)
                levelIndicators[i].color = i < level ? activeColor : inactiveColor;
        }
    }

    private void PlayPopup(int index)
    {
        if (levelPopups == null || index < 0 || index >= levelPopups.Length || levelPopups[index] == null)
            return;

        levelPopups[index].Play();
    }

    private void UpdateTimer(AlarmSystem alarmSystem, int level)
    {
        bool visible = level > 0;
        SetTimerVisible(visible);

        if (!visible || timerText == null)
            return;

        int seconds = Mathf.Max(0, alarmSystem.RemainingSeconds);
        if (seconds == displayedSeconds)
            return;

        displayedSeconds = seconds;
        timerText.text = $"{seconds / 60:00}:{seconds % 60:00}";
    }

    private void SetTimerVisible(bool visible)
    {
        if (timerText != null && timerText.enabled != visible)
            timerText.enabled = visible;
    }
}

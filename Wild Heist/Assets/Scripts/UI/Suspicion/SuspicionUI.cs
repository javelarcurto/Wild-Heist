using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using WildHeist.Localization;

/// <summary>
/// Local: mostra ao jogador local se ele está suspeito, lendo o PlayerSuspicion replicado.
/// Pulsa enquanto algum NPC está em Chase ou RaiseAlarm contra ele.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class SuspicionUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI label;
    [SerializeField] private string inconspicuousText = "Inconspicuous";
    [SerializeField] private string suspiciousText = "Suspicious";
    [SerializeField] private Color inconspicuousColor = new Color(0.3f, 0.85f, 0.35f);
    [SerializeField] private Color suspiciousColor = new Color(0.9f, 0.2f, 0.2f);

    [Header("Pulse (NPC reacting)")]
    [Tooltip("Escala extra no pico do pulso (0.2 = 120%).")]
    [SerializeField, Min(0f)] private float pulseAmplitude = 0.2f;
    [Tooltip("Pulsos por segundo.")]
    [SerializeField, Min(0.1f)] private float pulseFrequency = 2f;

    private CanvasGroup canvasGroup;
    private PlayerController boundPlayerController;
    private PlayerSuspicion playerSuspicion;
    private bool isVisible;
    private bool? shownSuspicious;
    private bool hasLoggedMissingSuspicion;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();

        if (label == null)
            Debug.LogError($"[{nameof(SuspicionUI)}] '{name}' has no label assigned.");

        SetVisibility(false, true);
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
        shownSuspicious = null;
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
    }

    private void HandleLocaleChanged(Locale _)
    {
        shownSuspicious = null;
    }

    private void Update()
    {
        UpdateLocalPlayerReference();

        bool shouldShow = label != null && playerSuspicion != null && !IsCharacterSetupActive();
        SetVisibility(shouldShow);

        if (!shouldShow)
            return;

        bool isBeingReactedTo = playerSuspicion.IsBeingReactedTo;
        ShowState(isBeingReactedTo
            || playerSuspicion.IsSpottedByInvestigatingNpc
            || playerSuspicion.Current != SuspiciousAction.None);
        UpdatePulse(isBeingReactedTo);
    }

    private void UpdatePulse(bool pulsing)
    {
        float scale = 1f;
        if (pulsing)
        {
            float wave = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * pulseFrequency * 2f * Mathf.PI);
            scale += pulseAmplitude * wave;
        }

        label.rectTransform.localScale = Vector3.one * scale;
    }

    private void UpdateLocalPlayerReference()
    {
        PlayerController localPlayer = PlayerController.LocalInstance;
        if (localPlayer == boundPlayerController)
            return;

        boundPlayerController = localPlayer;
        playerSuspicion = null;
        shownSuspicious = null;

        if (boundPlayerController == null)
            return;

        playerSuspicion = boundPlayerController.GetComponent<PlayerSuspicion>();
        if (playerSuspicion == null && !hasLoggedMissingSuspicion)
        {
            Debug.LogError($"[{nameof(SuspicionUI)}] Local player '{boundPlayerController.name}' has no {nameof(PlayerSuspicion)}.");
            hasLoggedMissingSuspicion = true;
        }
    }

    private static bool IsCharacterSetupActive()
    {
        if (SessionSetupController.Instance != null && SessionSetupController.Instance.IsSetupActive)
            return true;

        return CharacterSelectionUI.Instance != null && CharacterSelectionUI.Instance.IsOpen;
    }

    private void ShowState(bool suspicious)
    {
        if (shownSuspicious == suspicious)
            return;

        shownSuspicious = suspicious;
        label.text = suspicious
            ? LocalizationHelper.GetUI("HUD_SUSPICIOUS", suspiciousText)
            : LocalizationHelper.GetUI("HUD_INCONSPICUOUS", inconspicuousText);
        label.color = suspicious ? suspiciousColor : inconspicuousColor;
    }

    private void SetVisibility(bool visible, bool force = false)
    {
        if (!force && isVisible == visible)
            return;

        isVisible = visible;
        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
    }
}

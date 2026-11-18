using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StaminaUI : MonoBehaviour
{
    #region References & Lifecycle

    [Header("UI Elements")]
    [SerializeField] private Slider staminaSlider;
    [SerializeField] private TextMeshProUGUI staminaText;

    private CanvasGroup canvasGroup;
    private PlayerController boundPlayerController;
    private PlayerStamina playerStamina;
    private bool isVisible;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();

        ConfigureSlider();
        SetVisibility(false, true);
    }

    private void Update()
    {
        UpdateLocalPlayerReference();

        bool isInSetup = IsCharacterSetupActive();
        bool shouldShow = !isInSetup && playerStamina != null;

        SetVisibility(shouldShow);

        if (!shouldShow)
            return;

        UpdateSlider();
        UpdateText();
    }

    #endregion
    #region Visibility

    private bool IsCharacterSetupActive()
    {
        if (SessionSetupController.Instance != null &&
            SessionSetupController.Instance.IsSetupActive)
            return true;

        if (CharacterSelectionUI.Instance != null &&
            CharacterSelectionUI.Instance.IsOpen)
            return true;

        return false;
    }

    private void SetVisibility(bool visible, bool force = false)
    {
        if (!force && isVisible == visible)
            return;

        isVisible = visible;

        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.blocksRaycasts = visible;
        canvasGroup.interactable = visible;
    }

    #endregion
    #region Local Player Binding

    private void UpdateLocalPlayerReference()
    {
        PlayerController localPlayer = PlayerController.LocalInstance;

        if (localPlayer == boundPlayerController)
            return;

        boundPlayerController = localPlayer;

        if (boundPlayerController != null)
            playerStamina = boundPlayerController.GetComponent<PlayerStamina>();
        else
            playerStamina = null;
    }

    #endregion
    #region Visual Update

    private void ConfigureSlider()
    {
        if (staminaSlider == null)
            return;

        staminaSlider.minValue = 0f;
        staminaSlider.maxValue = 1f;
        staminaSlider.value = 1f;
        staminaSlider.interactable = false;

        if (staminaText != null)
        {
            staminaText.enableWordWrapping = false;
            staminaText.overflowMode = TextOverflowModes.Overflow;
        }
    }

    private void UpdateSlider()
    {
        if (staminaSlider == null || playerStamina == null)
            return;

        staminaSlider.value = playerStamina.StaminaNormalized;
    }

    private void UpdateText()
    {
        if (staminaText == null)
            return;

        if (playerStamina == null)
        {
            staminaText.text = string.Empty;
            return;
        }

        int current = Mathf.CeilToInt(playerStamina.CurrentStamina);
        int max = Mathf.RoundToInt(playerStamina.MaxStamina);

        staminaText.text = $"{current}/{max}";
    }

    #endregion
}
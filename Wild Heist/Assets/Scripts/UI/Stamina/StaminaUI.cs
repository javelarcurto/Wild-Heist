using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StaminaUI : MonoBehaviour
{
    #region References & Lifecycle

    [Header("UI Elements")]
    [SerializeField] private Slider staminaSlider;
    [SerializeField] private TextMeshProUGUI staminaText;

    private PlayerController boundPlayerController;
    private PlayerStamina playerStamina;

    private void Awake()
    {
        ConfigureSlider();
    }

    private void Update()
    {
        UpdateLocalPlayerReference();
        UpdateSlider();
        UpdateText();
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
    }

    private void UpdateSlider()
    {
        if (staminaSlider == null)
            return;

        staminaSlider.value = playerStamina != null ? playerStamina.StaminaNormalized : 0f;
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
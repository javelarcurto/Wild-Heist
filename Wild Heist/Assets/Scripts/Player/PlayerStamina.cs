using UnityEngine;

public class PlayerStamina : MonoBehaviour
{
    #region Settings & Properties

    [Header("Stamina Settings")]
    [SerializeField] private float maxStamina = 30f;
    [SerializeField] private float sprintDrainRate = 5f;
    [SerializeField] private float staminaRegenRate = 2f;
    [SerializeField] private float sneakRegenRate = 3f;
    [SerializeField] private float staminaRegenDelay = 1f;

    private float currentStamina;
    private bool isSprinting;
    private bool isSneaking;
    private float regenTimer;

    public float CurrentStamina => currentStamina;
    public float MaxStamina => maxStamina;
    public float StaminaNormalized => maxStamina > 0f ? currentStamina / maxStamina : 0f;
    public bool CanSprint => currentStamina > 0f;

    #endregion
    #region Lifecycle

    private void Awake()
    {
        currentStamina = maxStamina;
    }

    private void Update()
    {
        RegenerateStamina();
    }

    #endregion
    #region Sprint & Sneak

    public void SetSprinting(bool sprinting)
    {
        isSprinting = sprinting;

        if (sprinting)
            regenTimer = staminaRegenDelay;
    }

    public void ConsumeSprintStamina()
    {
        if (!isSprinting || currentStamina <= 0f)
            return;

        currentStamina -= sprintDrainRate * Time.fixedDeltaTime;
        currentStamina = Mathf.Max(currentStamina, 0f);
    }
    
    public void SetSneaking(bool sneaking)
    {
        isSneaking = sneaking;
    }

    #endregion
    #region Regeneration

    private void RegenerateStamina()
    {
        if (isSprinting)
            return;

        if (currentStamina >= maxStamina)
            return;

        if (regenTimer > 0f)
        {
            regenTimer -= Time.deltaTime;
            return;
        }

        float rate = isSneaking ? sneakRegenRate : staminaRegenRate;
        currentStamina += rate * Time.deltaTime;
        currentStamina = Mathf.Min(currentStamina, maxStamina);
    }

    #endregion
    #region Public API

    public void RestoreFullStamina()
    {
        currentStamina = maxStamina;
        regenTimer = 0f;
    }

    public void SetStamina(float amount)
    {
        currentStamina = Mathf.Clamp(amount, 0f, maxStamina);
    }

    #endregion
}
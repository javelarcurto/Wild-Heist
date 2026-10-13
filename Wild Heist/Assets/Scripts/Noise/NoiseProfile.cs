using UnityEngine;

[CreateAssetMenu(fileName = "NoiseProfile", menuName = "Wild Heist/Noise Profile")]
public class NoiseProfile : ScriptableObject
{
    [Header("Activity (hold / minigame)")]
    [Tooltip("Ruído de cada pulso enquanto a atividade dura. 0 = sem pulsos.")]
    [SerializeField, Min(0f)] private float pulseNoise;
    [SerializeField, Min(0.05f)] private float pulseInterval = 0.5f;
    [Tooltip("Disparo único ao concluir (ou em interações instantâneas).")]
    [SerializeField, Min(0f)] private float completeNoise;

    [Header("Carry (footsteps)")]
    [SerializeField, Min(0f)] private float footstepMultiplier = 1f;
    [SerializeField, Min(0f)] private float footstepMultiplierPerWeight;
    [SerializeField, Min(1f)] private float maxFootstepMultiplier = 1f;

    public float PulseNoise => pulseNoise;
    public float PulseInterval => pulseInterval;
    public float CompleteNoise => completeNoise;

    public float GetFootstepMultiplier(float weight)
    {
        float multiplier = footstepMultiplier + Mathf.Max(0f, weight) * footstepMultiplierPerWeight;
        return Mathf.Clamp(multiplier, 0f, maxFootstepMultiplier);
    }
}

using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Marca um interactable como ação suspeita (hack, lockpick). Fica no mesmo GameObject do IInteractable e precisa de um NetworkObject no GO ou num pai.
/// </summary>
public class SuspiciousInteraction : NetworkBehaviour
{
    [SerializeField] private SuspiciousAction action = SuspiciousAction.Hacking;
    [Tooltip("Distância máxima jogador-objeto para o server aceitar e manter a atividade.")]
    [SerializeField, Min(0.5f)] private float maxDistance = 4f;
    [Tooltip("Duração máxima da atividade. 0 = HoldDuration do interactable + margem.")]
    [SerializeField, Min(0f)] private float maxActivityDurationOverride;

    private const float HoldDurationMargin = 1f;
    private const float FallbackMaxDuration = 10f;

    private IHoldInteractable holdInteractable;

    public SuspiciousAction Action => action;
    public float MaxDistance => maxDistance;

    public float MaxActivityDuration
    {
        get
        {
            if (maxActivityDurationOverride > 0f)
                return maxActivityDurationOverride;

            return holdInteractable != null ? holdInteractable.HoldDuration + HoldDurationMargin : FallbackMaxDuration;
        }
    }

    private void Awake()
    {
        holdInteractable = GetComponent<IHoldInteractable>();

        if (action == SuspiciousAction.None)
            Debug.LogError($"[{nameof(SuspiciousInteraction)}] '{name}' has Action = None. Pick Hacking, Lockpicking, or Freeing.");
    }
}

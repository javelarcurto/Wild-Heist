using UnityEngine;
using UnityEngine.AI;

public class AlarmPoint : MonoBehaviour
{
    private const float NavMeshSampleRadius = 2f;

    [SerializeField, Min(0f)] private float interactDuration = 0.75f;

    [Header("Activation Sound")]
    [SerializeField] private AudioClip activationClip;
    [SerializeField] private AudioSource activationAudioSource;

    private bool hasStarted;
    private bool isRegistered;

    public float InteractDuration => interactDuration;

    private void Start()
    {
        hasStarted = true;
        Register();
    }

    private void OnEnable()
    {
        if (hasStarted)
            Register();
    }

    private void OnDisable()
    {
        if (!isRegistered)
            return;

        if (AlarmSystem.Instance != null)
            AlarmSystem.Instance.Unregister(this);

        isRegistered = false;
    }

    public bool TryGetNavMeshPosition(out Vector3 position)
    {
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, NavMeshSampleRadius, NavMesh.AllAreas))
        {
            position = hit.position;
            return true;
        }

        position = transform.position;
        return false;
    }

    public bool Activate(Enemy source)
    {
        if (AlarmSystem.Instance == null)
        {
            Debug.LogError($"[{nameof(AlarmPoint)}] '{name}' activated but no {nameof(AlarmSystem)} is in the scene.");
            return false;
        }

        bool raised = AlarmSystem.Instance.Raise(source);
        if (raised)
            NotifyActivationEffects();

        return raised;
    }

    public void PlayActivationSoundLocal()
    {
        if (activationClip == null)
            return;

        if (activationAudioSource != null)
            activationAudioSource.PlayOneShot(activationClip);
        else if (AudioManager.Instance != null)
            AudioManager.Instance.Play3DSoundFromClip(activationClip, transform.position, 1f, 1f, 1f, 128);
        else
            AudioSource.PlayClipAtPoint(activationClip, transform.position);
    }

    private void NotifyActivationEffects()
    {
        if (TryGetComponent(out AlarmPointPlayerInteract playerInteract))
            playerInteract.ServerPlayActivationEffects();
        else
            PlayActivationSoundLocal();
    }

    private void Register()
    {
        if (isRegistered)
            return;

        if (AlarmSystem.Instance == null)
        {
            Debug.LogError($"[{nameof(AlarmPoint)}] '{name}' has no {nameof(AlarmSystem)} in the scene to register with. Add one per gameplay scene.");
            return;
        }

        AlarmSystem.Instance.Register(this);
        isRegistered = true;
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.15f, 0.15f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, 0.5f);
        Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 2f);
    }
#endif
}

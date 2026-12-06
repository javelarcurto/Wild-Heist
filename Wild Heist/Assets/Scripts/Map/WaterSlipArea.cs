using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class WaterSlipArea : MonoBehaviour
{
    [Header("Slip Configuration")]
    [SerializeField] private float slipDuration = 5f;

    [SerializeField] private bool onlyWhenChasing = false;

    [Header("Feedbacks")]
    [SerializeField] private ParticleSystem slipVfxPrefab;
    [SerializeField] private AudioClip slipAudioClip;
    [SerializeField] private string slipSoundName;

    [Header("Editor Visualization")]
    [SerializeField] private Color gizmoColor = new Color(0.15f, 0.65f, 1f, 0.4f);
    [SerializeField] private Color gizmoWireColor = new Color(0.1f, 0.45f, 0.9f, 0.85f);

    public float SlipDuration
    {
        get => slipDuration;
        set => slipDuration = Mathf.Max(0.1f, value);
    }

    public bool OnlyWhenChasing
    {
        get => onlyWhenChasing;
        set => onlyWhenChasing = value;
    }

    private void Reset()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
            col.isTrigger = true;
    }

    private void Awake()
    {
        Collider col = GetComponent<Collider>();
        if (col != null && !col.isTrigger)
            col.isTrigger = true;
    }

    private readonly System.Collections.Generic.HashSet<Enemy> affectedEnemies = new System.Collections.Generic.HashSet<Enemy>();

    private void OnTriggerEnter(Collider other)
    {
        if (NetworkManager.Singleton != null && !NetworkManager.Singleton.IsServer)
            return;

        if (other.CompareTag("Player") || other.GetComponentInParent<PlayerController>() != null)
            return;

        Enemy enemy = other.GetComponentInParent<Enemy>();
        if (enemy == null || affectedEnemies.Contains(enemy))
            return;

        if (onlyWhenChasing && enemy.CurrentState != EnemyState.Chase)
            return;

        if (enemy.Slip(slipDuration))
        {
            affectedEnemies.Add(enemy);
            Debug.Log($"[{nameof(WaterSlipArea)}] '{enemy.name}' pisou na água e escorregou! Incapacitado por {slipDuration} segundos.");
            PlayFeedback(enemy.transform.position);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        Enemy enemy = other.GetComponentInParent<Enemy>();
        if (enemy != null)
            affectedEnemies.Remove(enemy);
    }

    private void PlayFeedback(Vector3 position)
    {
        if (slipVfxPrefab != null)
            Instantiate(slipVfxPrefab, position, Quaternion.identity);

        if (!string.IsNullOrEmpty(slipSoundName) && NetworkAudio.Instance != null)
        {
            NetworkAudio.Instance.Play3DSoundAtPositionServer(slipSoundName, position, 1f, 1f);
            return;
        }

        if (slipAudioClip != null)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play3DSoundFromClip(slipAudioClip, position, 1f, 1f, 1f, 128);
            else
                AudioSource.PlayClipAtPoint(slipAudioClip, position);
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        DrawTriggerGizmo(false);
    }

    private void OnDrawGizmosSelected()
    {
        DrawTriggerGizmo(true);
    }

    private void DrawTriggerGizmo(bool isSelected)
    {
        Collider col = GetComponent<Collider>();
        if (col == null)
            return;

        Color fill = isSelected ? new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, 0.6f) : gizmoColor;
        Color wire = isSelected ? Color.cyan : gizmoWireColor;

        if (col is BoxCollider box)
        {
            Matrix4x4 oldMatrix = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = fill;
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = wire;
            Gizmos.DrawWireCube(box.center, box.size);
            Gizmos.matrix = oldMatrix;
        }
        else if (col is SphereCollider sphere)
        {
            float scale = Mathf.Max(transform.lossyScale.x, Mathf.Max(transform.lossyScale.y, transform.lossyScale.z));
            Vector3 center = transform.TransformPoint(sphere.center);
            float radius = sphere.radius * scale;
            Gizmos.color = fill;
            Gizmos.DrawSphere(center, radius);
            Gizmos.color = wire;
            Gizmos.DrawWireSphere(center, radius);
        }
    }
#endif
}
using Unity.Netcode;
using Unity.VisualScripting;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class AttackArea : MonoBehaviour
{
    [Header("Attack Configuration")]
    [SerializeField] private float attackDuration = 5f;

    [SerializeField] private bool onlyWhenChasing = false;

    [Header("Feedbacks")]
    [SerializeField] private ParticleSystem attackVfx;
    [SerializeField] private AudioClip attackAudioClip;
    [SerializeField] private string attackSoundName;

    [Header("Editor Visualization")]
    [SerializeField] private Color gizmoColor = new Color(0.15f, 0.65f, 1f, 0.4f);
    [SerializeField] private Color gizmoWireColor = new Color(0.1f, 0.45f, 0.9f, 0.85f);

    public NpcDialogue npc;
    public Carryable carry;

    public float AttackDuration
    {
        get => attackDuration;
        set => attackDuration = Mathf.Max(0.1f, value);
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

    private PlayerAttack ownerAttack;
    private readonly System.Collections.Generic.HashSet<Enemy> affectedEnemies = new System.Collections.Generic.HashSet<Enemy>();
    private readonly System.Collections.Generic.HashSet<GameObject> destroyedTargets = new System.Collections.Generic.HashSet<GameObject>();

    public void SetOwner(PlayerAttack owner)
    {
        ownerAttack = owner;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (NetworkManager.Singleton != null && !NetworkManager.Singleton.IsServer)
            return;

        if (other.CompareTag("Player") || other.GetComponentInParent<PlayerController>() != null)
            return;
        
        if (other.gameObject.name.StartsWith("BreakablePanelGlass"))
        {
            if (destroyedTargets.Add(other.gameObject))
            {
                PlayFeedback(other.transform.position);
                DestroyTargetServer(other.gameObject);
            }
            return;
        }
        if (other.gameObject.layer == LayerMask.NameToLayer("Interactables"))
        {
            carry = other.GetComponentInParent<Carryable>();
            if (carry != null && carry.GetWeight() <= 3f && destroyedTargets.Add(carry.gameObject))
            {
                DestroyTargetServer(carry.gameObject);
                carry = null;
            }
        }
        Enemy enemy = other.GetComponentInParent<Enemy>();
        if (enemy == null || affectedEnemies.Contains(enemy))
            return;


        if (onlyWhenChasing && enemy.CurrentState != EnemyState.Chase)
            return;



        if (enemy.Slip(attackDuration))
        {
            affectedEnemies.Add(enemy);
            Debug.Log($"[{nameof(WaterSlipArea)}] '{enemy.name}'foi nocalteado por {attackDuration} segundos.");
            npc = other.GetComponentInParent<NpcDialogue>();
            if (npc != null)
                npc.enabled = false;
            //Destroy(npc);
            other.gameObject.layer = LayerMask.NameToLayer("Pushable");
            PlayFeedback(enemy.transform.position);
        }
    }

    private void DestroyTargetServer(GameObject target)
    {
        if (target == null)
            return;

        if (ownerAttack != null)
        {
            ownerAttack.NotifyBreakableDestroyedServer(target);
            return;
        }

        if (target.TryGetComponent<NetworkObject>(out var netObj) && netObj.IsSpawned)
            netObj.Despawn(true);
        else
            Destroy(target);
    }

    private void OnTriggerExit(Collider other)
    {
        Enemy enemy = other.GetComponentInParent<Enemy>();
        if (enemy != null)
        {
            affectedEnemies.Remove(enemy);
            npc =  null;
        }
    }

    private void PlayFeedback(Vector3 position)
    {
        if (attackVfx != null)
            Instantiate(attackVfx, position, Quaternion.identity);

        if (!string.IsNullOrEmpty(attackSoundName) && NetworkAudio.Instance != null)
        {
            NetworkAudio.Instance.Play3DSoundAtPositionServer(attackSoundName, position, 1f, 1f);
            return;
        }

        if (attackAudioClip != null)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play3DSoundFromClip(attackAudioClip, position, 1f, 1f, 1f, 128);
            else
                AudioSource.PlayClipAtPoint(attackAudioClip, position);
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
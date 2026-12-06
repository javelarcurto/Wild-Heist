using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class Explosive : NetworkBehaviour
{
    [SerializeField] private GameObject explosion;
    public GameObject Explosion => explosion;
    private NetworkAudioEmitter networkAudioEmitter;

    [Header("Activation & Fuse")]
    [SerializeField] private float fuseDuration = 4f;
    [SerializeField] private string explosionAudio = "Explosion";
    [Header("Explosion Impact")]
    [SerializeField] private float explosionRadius = 6f;
    [SerializeField] private float knockbackForce = 14f;
    [SerializeField] private float upwardKnockbackForce = 5f;

    [Header("Armed Visuals")]
    [SerializeField] private Color armedTintColor = new Color(1f, 0.35f, 0.1f, 1f);
    [SerializeField] private float armedPulseSpeed = 8f;

    private ExplosiveTarget target;
    [SerializeField] private Interactable interactable;
    private HoldInteractable holdInteractable;
    private Carryable carryable;

    private readonly NetworkVariable<bool> isArmed = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<bool> isDetonated = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private Coroutine fuseCoroutine;
    private Renderer[] cachedRenderers;
    private Color[] originalColors;
    private bool hasCachedColors;

    public bool IsArmed => isArmed.Value;
    public bool IsDetonated => isDetonated.Value;

    private void Awake()
    {
        holdInteractable = GetComponent<HoldInteractable>();
        carryable = GetComponent<Carryable>();
        if (interactable == null)
            interactable = GetComponent<Interactable>();
        networkAudioEmitter = GetComponent<NetworkAudioEmitter>();
        CacheRendererColors();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        isArmed.OnValueChanged += HandleArmedChanged;
        isDetonated.OnValueChanged += HandleDetonatedChanged;

        if (holdInteractable != null)
        {
            holdInteractable.enabled = true;
            holdInteractable.CanInteractValidator = CanHoldActivate;
            holdInteractable.OnHoldCompleted.RemoveListener(OnActivateHoldCompleted);
            holdInteractable.OnHoldCompleted.AddListener(OnActivateHoldCompleted);
        }

        ApplyArmedState(isArmed.Value);
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
        isArmed.OnValueChanged -= HandleArmedChanged;
        isDetonated.OnValueChanged -= HandleDetonatedChanged;

        if (fuseCoroutine != null)
        {
            StopCoroutine(fuseCoroutine);
            fuseCoroutine = null;
        }

        if (target != null)
        {
            target.RequestExplosiveExit(this);
            target = null;
        }

        if (holdInteractable != null)
        {
            holdInteractable.CanInteractValidator = null;
            holdInteractable.OnHoldCompleted.RemoveListener(OnActivateHoldCompleted);
        }

        RestoreRendererColors();
    }

    private void Update()
    {
        if (!isArmed.Value || isDetonated.Value || !hasCachedColors)
            return;

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * armedPulseSpeed);
        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            if (cachedRenderers[i] != null && cachedRenderers[i].material.HasProperty("_Color"))
                cachedRenderers[i].material.color = Color.Lerp(originalColors[i], armedTintColor, pulse);
        }
    }

    private void CacheRendererColors()
    {
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        if (cachedRenderers == null || cachedRenderers.Length == 0)
            return;

        originalColors = new Color[cachedRenderers.Length];
        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            if (cachedRenderers[i] != null && cachedRenderers[i].material.HasProperty("_Color"))
                originalColors[i] = cachedRenderers[i].material.color;
        }

        hasCachedColors = true;
    }

    private void RestoreRendererColors()
    {
        if (!hasCachedColors || cachedRenderers == null)
            return;

        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            if (cachedRenderers[i] != null && cachedRenderers[i].material.HasProperty("_Color"))
                cachedRenderers[i].material.color = originalColors[i];
        }
    }

    private void HandleArmedChanged(bool previousValue, bool newValue)
    {
        ApplyArmedState(newValue);
    }

    private void HandleDetonatedChanged(bool previousValue, bool newValue)
    {
        ApplyArmedState(isArmed.Value);
    }

    private void ApplyArmedState(bool armed)
    {
        if (interactable != null)
            interactable.IsInteractable = !armed && !isDetonated.Value;

        if (!armed)
            RestoreRendererColors();
    }

    private bool CanHoldActivate(GameObject interactor)
    {
        if (isArmed.Value || isDetonated.Value)
            return false;

        if (carryable == null || !carryable.IsCarried)
            return false;

        if (interactor == null || !interactor.TryGetComponent<PlayerCarry>(out var playerCarry))
            return false;

        return playerCarry.NetworkObjectId == carryable.CarrierNetworkObjectId;
    }

    private void OnActivateHoldCompleted(GameObject interactor)
    {
        if (isArmed.Value || isDetonated.Value)
            return;

        if (IsServer)
        {
            if (CanHoldActivate(interactor))
                ArmConfirmedServer();
        }
        else
            RequestArmServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestArmServerRpc(RpcParams rpcParams = default)
    {
        if (!IsServer || isArmed.Value || isDetonated.Value)
            return;

        if (carryable == null || !carryable.IsCarried)
            return;

        if (NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(carryable.CarrierNetworkObjectId, out var carrierNetObj))
            return;

        ulong senderClientId = rpcParams.Receive.SenderClientId;
        bool isOwner = carrierNetObj.OwnerClientId == senderClientId;
        bool isController = carrierNetObj.TryGetComponent<PlayerController>(out var pc) && pc.ControllingClientId == senderClientId;

        if (!isOwner && !isController)
            return;

        ArmConfirmedServer();
    }

    private void ArmConfirmedServer()
    {
        if (!IsServer || isArmed.Value || isDetonated.Value)
            return;

        isArmed.Value = true;

        if (fuseCoroutine != null)
            StopCoroutine(fuseCoroutine);

        fuseCoroutine = StartCoroutine(FuseRoutine());
    }

    private IEnumerator FuseRoutine()
    {
        yield return new WaitForSeconds(Mathf.Max(0.1f, fuseDuration));
        fuseCoroutine = null;
        DetonateOnServer();
    }

    private void DetonateOnServer()
    {
        if (!IsServer || isDetonated.Value)
            return;

        isDetonated.Value = true;
        Vector3 explosionPos = transform.position;

        ApplyExplosionImpactServer(explosionPos);

        if (target != null && target.CanDetonate())
        {
            target.RequestDetonate();
            return;
        }

        SpawnExplosionVfxClientRpc(explosionPos);

        if (!string.IsNullOrEmpty(explosionAudio))
        {
            if (networkAudioEmitter != null)
                networkAudioEmitter.PlaySharedSoundServer(explosionAudio, transform.position, true, 1f, 1f);

            else if (NetworkAudio.Instance != null)
                NetworkAudio.Instance.Play3DSoundAtPositionServer(explosionAudio, transform.position, 1f, 1f);
        }
    

        if (carryable != null && carryable.IsCarried && NetworkManager.Singleton != null &&
            NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(carryable.CarrierNetworkObjectId, out var carrierObj) &&
            carrierObj.TryGetComponent<PlayerCarry>(out var carrier))
        {
            carrier.ClearCarriedObjectServer();
        }

        if (NetworkObject != null && NetworkObject.IsSpawned)
            NetworkObject.Despawn(true);
        else
            Destroy(gameObject);
    }

    private void ApplyExplosionImpactServer(Vector3 explosionPos)
    {
        if (!IsServer || explosionRadius <= 0f)
            return;

        Collider[] hits = Physics.OverlapSphere(explosionPos, explosionRadius, ~0, QueryTriggerInteraction.Ignore);
        HashSet<PlayerController> affectedPlayers = new HashSet<PlayerController>();

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null)
                continue;

            PlayerController player = hits[i].GetComponentInParent<PlayerController>();
            if (player == null || !affectedPlayers.Add(player) || player.IsImprisoned)
                continue;

            Vector3 toPlayer = player.transform.position - explosionPos;
            float distance = toPlayer.magnitude;

            Vector3 horizontalDir = new Vector3(toPlayer.x, 0f, toPlayer.z);
            if (horizontalDir.sqrMagnitude < 0.001f)
                horizontalDir = player.transform.forward;
            else
                horizontalDir.Normalize();

            float falloff = Mathf.Lerp(0.35f, 1f, 1f - Mathf.Clamp01(distance / Mathf.Max(0.01f, explosionRadius)));
            Vector3 impulse = horizontalDir * (knockbackForce * falloff) + Vector3.up * (upwardKnockbackForce * falloff);
            player.ApplyKnockbackServer(impulse);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void SpawnExplosionVfxClientRpc(Vector3 position)
    {
        if (explosion != null)
            Instantiate(explosion, position, Quaternion.identity);
    }

    public void ReadyExplosive(ExplosiveTarget t)
    {
        target = t;

        if (t != null && explosion != null)
            t.RegisterExplosionPrefab(explosion);

        if (t != null)
            t.RequestExplosiveEnter(this);
    }

    public void DisableExplosive(ExplosiveTarget t)
    {
        if (t != null)
            t.RequestExplosiveExit(this);

        if (target == t)
            target = null;
    }

    public void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("ExplosiveRange"))
        {
            if (other.TryGetComponent<ExplosiveTarget>(out ExplosiveTarget t))
                ReadyExplosive(t);
            else
                Debug.LogError(other.name + " has no ExplosiveTarget");
        }
    }

    public void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("ExplosiveRange"))
        {
            if (other.TryGetComponent<ExplosiveTarget>(out ExplosiveTarget t))
                DisableExplosive(t);
        }
    }
}
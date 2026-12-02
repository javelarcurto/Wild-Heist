using UnityEngine;

[AddComponentMenu("Wild Heist/NPC/Presentation/Detection View Mesh")]
public class DetectionViewMesh : MonoBehaviour
{
    private const int PrimaryRenderQueue = 3000;
    private const int ConfirmRenderQueue = 2999;
    private const int MaxRebuildsPerFrame = 3;
    private const int StaggerSlots = 8;
    private const float PositionChangeSqrTolerance = 0.05f * 0.05f;
    private const float ForwardDotTolerance = 0.99996f;
    private const float RadiusChangeTolerance = 0.01f;
    private const float AngleChangeTolerance = 0.25f;
    private const float DistanceRebuildTolerance = 0.005f;
    private const float MinVisibleDistance = 0.01f;

    private static int budgetFrame = -1;
    private static int rebuildsThisFrame;
    private static int nextStaggerIndex;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        budgetFrame = -1;
        rebuildsThisFrame = 0;
        nextStaggerIndex = 0;
    }

    [SerializeField] private Material viewMaterial;
    [SerializeField] private Color defaultViewColor = new Color(1f, 0.4f, 0.1f, 0.28f);
    [SerializeField] private Color alertViewColor = new Color(1f, 0.1f, 0.1f, 0.4f);
    [SerializeField] private Color suspiciousViewColor = new Color(1f, 0.85f, 0.1f, 0.35f);
    [Tooltip("Tint of the secondary fan that grows under the main fan while a guard confirms a sighting.")]
    [SerializeField] private Color confirmViewColor = new Color(1f, 0.55f, 0.05f, 0.5f);
    [SerializeField] private Color disabledViewColor = new Color(0.5f, 0.5f, 0.5f, 0.03f);
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private float heightOffset = 0.05f;
    [Tooltip("Obstacle rays follow the ground surface at this height above it.")]
    [SerializeField, Min(0.05f)] private float raycastOriginLift = 0.25f;
    [SerializeField] [Min(8)] private int rayCount = 48;
    [SerializeField] [Min(1)] private int raycastBufferSize = 16;

    [Header("Ground Following")]
    [Tooltip("Distance between rings of the fan. Smaller follows ramps more closely and costs more raycasts.")]
    [SerializeField, Min(0.25f)] private float groundStepLength = 2f;
    [Tooltip("Surfaces steeper than this stop the fan (walls, ledges).")]
    [SerializeField, Range(5f, 80f)] private float maxSlopeDegrees = 50f;
    [Tooltip("Maximum drop the fan follows before treating it as the edge of the floor.")]
    [SerializeField, Min(0.1f)] private float maxDropHeight = 1f;
    [Tooltip("How often the ground and obstacles are re-sampled when the NPC moves or turns.")]
    [SerializeField, Min(0f)] private float updateIntervalSeconds = 0.05f;
    [Tooltip("Skip surface updates when farther than this from Camera.main (0 disables distance culling).")]
    [SerializeField, Min(0f)] private float maxUpdateDistance = 35f;

    private Enemy enemy;
    private PlayerDetection detection;
    private RaycastHit[] hitsBuffer;
    private readonly DetectionViewSurface surface = new DetectionViewSurface();
    private readonly ConeDetectionViewShape coneView = new ConeDetectionViewShape();
    private readonly CircleDetectionViewShape circleView = new CircleDetectionViewShape();
    private FanSlot primaryFan;
    private FanSlot confirmFan;
    private bool hasSurface;
    private Vector3 lastSampledPosition;
    private Vector3 lastSampledForward;
    private float surfaceRadius;
    private float lastSampledAngle;
    private float nextSurfaceTime;
    private bool loggedMissingDetection;
    private bool loggedMissingMaterial;
    private bool loggedMissingGroundMask;

#if UNITY_EDITOR
    private void Reset()
    {
        groundMask = LayerMask.GetMask("Ground");
    }
#endif

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
        detection = GetComponent<PlayerDetection>();
        hitsBuffer = new RaycastHit[Mathf.Max(1, raycastBufferSize)];

        if (groundMask.value == 0)
        {
            int ground = LayerMask.GetMask("Ground");
            if (ground != 0)
                groundMask = ground;
        }

        primaryFan = CreateFanSlot("DetectionView", PrimaryRenderQueue);
        confirmFan = CreateFanSlot("DetectionViewConfirm", ConfirmRenderQueue);

        int slot = nextStaggerIndex++ % StaggerSlots;
        nextSurfaceTime = Time.time + slot * (updateIntervalSeconds / StaggerSlots);
    }

    private void LateUpdate()
    {
        if (detection == null || detection.DetectionRadius <= 0f)
        {
            HideAll();
            if (!loggedMissingDetection)
            {
                Debug.LogError($"[{nameof(DetectionViewMesh)}] '{name}' has no valid {nameof(PlayerDetection)}. Add and configure it on the same GameObject.");
                loggedMissingDetection = true;
            }

            return;
        }

        if (enemy != null && (enemy.IsDisabled || enemy.CurrentState == EnemyState.KnockedOut))
        {
            HideAll();
            return;
        }

        if (!EnsureMaterials())
        {
            HideAll();
            return;
        }

        if (!TryResolveForwardFlat(out Vector3 forwardFlat))
        {
            HideAll();
            return;
        }

        if (groundMask.value == 0 && !loggedMissingGroundMask)
        {
            Debug.LogError($"[{nameof(DetectionViewMesh)}] '{name}' has no {nameof(groundMask)}. Assign the floor layers (e.g. Ground) so the FOV follows the ground.");
            loggedMissingGroundMask = true;
        }

        float radius = detection.DetectionRadius;
        float angle = detection.ViewAngleDegrees;
        bool surfaceRebuilt = EnsureSurface(transform.position, forwardFlat, radius, angle);

        RenderFan(primaryFan, radius, ResolveViewColor(), surfaceRebuilt);

        if (TryResolveConfirmProgress(out float confirmProgress))
            RenderFan(confirmFan, radius * confirmProgress, confirmViewColor, surfaceRebuilt);
        else
            confirmFan.SetVisible(false);
    }

    private void OnDestroy()
    {
        primaryFan?.Dispose();
        confirmFan?.Dispose();
    }

    private bool TryResolveForwardFlat(out Vector3 forwardFlat)
    {
        forwardFlat = transform.forward;
        forwardFlat.y = 0f;
        if (forwardFlat.sqrMagnitude >= 0.0001f)
        {
            forwardFlat.Normalize();
            return true;
        }

        if (detection.DetectionShape == DetectionShapeType.Cone)
            return false;

        forwardFlat = Vector3.forward;
        return true;
    }

    private bool EnsureSurface(Vector3 feetPosition, Vector3 forwardFlat, float radius, float angle)
    {
        if (!IsWithinCameraRange(feetPosition, radius))
            return false;

        if (hasSurface && !HasPoseOrShapeChanged(feetPosition, forwardFlat, radius, angle))
            return false;

        if (hasSurface && Time.time < nextSurfaceTime)
            return false;

        if (!TryConsumeRebuildBudget())
            return false;

        if (!DetectionViewGroundSampler.TryFindOriginGround(feetPosition, groundMask, out float groundY))
            groundY = feetPosition.y;

        Vector3 origin = new Vector3(feetPosition.x, groundY, feetPosition.z);

        DetectionViewGroundSettings ground = new DetectionViewGroundSettings(
            groundMask,
            groundStepLength,
            maxSlopeDegrees,
            maxDropHeight,
            raycastOriginLift);

        DetectionViewContext context = new DetectionViewContext(
            transform,
            origin,
            forwardFlat,
            radius,
            angle,
            detection.ObstacleMask,
            detection.SeeThroughMask,
            ground,
            rayCount,
            hitsBuffer);

        ResolveViewShape(detection.DetectionShape).BuildSurface(in context, surface);

        hasSurface = true;
        lastSampledPosition = feetPosition;
        lastSampledForward = forwardFlat;
        surfaceRadius = radius;
        lastSampledAngle = angle;
        nextSurfaceTime = Time.time + updateIntervalSeconds;
        return true;
    }

    private bool HasPoseOrShapeChanged(Vector3 feetPosition, Vector3 forwardFlat, float radius, float angle)
    {
        if ((feetPosition - lastSampledPosition).sqrMagnitude > PositionChangeSqrTolerance)
            return true;

        if (Vector3.Dot(forwardFlat, lastSampledForward) < ForwardDotTolerance)
            return true;

        if (Mathf.Abs(radius - surfaceRadius) > RadiusChangeTolerance)
            return true;

        return Mathf.Abs(angle - lastSampledAngle) > AngleChangeTolerance;
    }

    private bool IsWithinCameraRange(Vector3 feetPosition, float radius)
    {
        if (maxUpdateDistance <= 0f)
            return true;

        Camera mainCamera = Camera.main;
        if (mainCamera == null)
            return true;

        Transform camTransform = mainCamera.transform;
        Vector3 toNpc = feetPosition - camTransform.position;
        float limit = maxUpdateDistance + radius;
        if (toNpc.sqrMagnitude > limit * limit)
            return false;

        return Vector3.Dot(toNpc, camTransform.forward) >= -radius;
    }

    private static bool TryConsumeRebuildBudget()
    {
        if (budgetFrame != Time.frameCount)
        {
            budgetFrame = Time.frameCount;
            rebuildsThisFrame = 0;
        }

        if (rebuildsThisFrame >= MaxRebuildsPerFrame)
            return false;

        rebuildsThisFrame++;
        return true;
    }

    private bool TryResolveConfirmProgress(out float progress)
    {
        progress = 0f;
        if (enemy == null || enemy.CurrentState != EnemyState.Spotting || enemy.SightConfirm == null)
            return false;

        progress = enemy.SightConfirm.Progress;
        return progress > 0.001f;
    }

    private void RenderFan(FanSlot slot, float distance, Color color, bool forceRebuild)
    {
        if (!surface.IsValid || distance <= MinVisibleDistance)
        {
            slot.SetVisible(false);
            return;
        }

        if (forceRebuild || Mathf.Abs(slot.BuiltDistance - distance) > DistanceRebuildTolerance)
        {
            DetectionViewMeshBuilder.BuildSurface(slot.Mesh, surface, distance, heightOffset, slot.Transform, ref slot.Topology);
            slot.BuiltDistance = distance;
        }

        slot.SetColor(color);
        slot.SetVisible(true);
    }

    private IDetectionViewShape ResolveViewShape(DetectionShapeType shapeType)
    {
        return shapeType == DetectionShapeType.Circle ? circleView : coneView;
    }

    private FanSlot CreateFanSlot(string objectName, int renderQueue)
    {
        GameObject meshObject = new GameObject(objectName);
        Transform meshTransform = meshObject.transform;
        meshTransform.SetParent(transform, false);

        MeshFilter meshFilter = meshObject.AddComponent<MeshFilter>();
        MeshRenderer meshRenderer = meshObject.AddComponent<MeshRenderer>();
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.enabled = false;

        Mesh mesh = new Mesh { name = objectName + "Mesh" };
        mesh.MarkDynamic();
        meshFilter.sharedMesh = mesh;

        return new FanSlot(meshTransform, meshRenderer, mesh, renderQueue);
    }

    private bool EnsureMaterials()
    {
        return EnsureMaterial(primaryFan) && EnsureMaterial(confirmFan);
    }

    private bool EnsureMaterial(FanSlot slot)
    {
        if (slot.Material != null)
            return true;

        if (viewMaterial != null)
        {
            slot.SetMaterial(new Material(viewMaterial));
            return true;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");

        if (shader == null)
        {
            if (!loggedMissingMaterial)
            {
                Debug.LogError($"[{nameof(DetectionViewMesh)}] '{name}' has no view material and no Unlit shader was found. Assign {nameof(viewMaterial)}.");
                loggedMissingMaterial = true;
            }

            return false;
        }

        Material material = new Material(shader);
        MakeTransparentIfPossible(material);
        slot.SetMaterial(material);
        return true;
    }

    private static void MakeTransparentIfPossible(Material material)
    {
        if (material.HasProperty("_Surface"))
            material.SetFloat("_Surface", 1f);

        material.SetOverrideTag("RenderType", "Transparent");
        material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite", 0);
        material.DisableKeyword("_ALPHATEST_ON");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
    }

    private Color ResolveViewColor()
    {
        if (enemy != null)
        {
            if (enemy.IsDisabled || enemy.CurrentState == EnemyState.KnockedOut)
                return disabledViewColor;

            EnemyState state = enemy.CurrentState;
            if (state == EnemyState.Chase || state == EnemyState.RaiseAlarm || state == EnemyState.CagePatrol || state == EnemyState.ReportToGuard)
                return alertViewColor;

            if (state == EnemyState.Investigate || state == EnemyState.ReceiveReport || state == EnemyState.Spotting)
                return suspiciousViewColor;
        }

        return defaultViewColor;
    }

    private void HideAll()
    {
        hasSurface = false;
        primaryFan?.SetVisible(false);
        confirmFan?.SetVisible(false);
    }

    private sealed class FanSlot
    {
        public readonly Transform Transform;
        public readonly Mesh Mesh;
        public DetectionViewMeshTopology Topology;
        public float BuiltDistance = -1f;
        private readonly MeshRenderer renderer;
        private readonly int renderQueue;
        private Material material;
        private bool hasColor;
        private Color lastColor;

        public Material Material => material;

        public FanSlot(Transform transform, MeshRenderer renderer, Mesh mesh, int renderQueue)
        {
            Transform = transform;
            this.renderer = renderer;
            Mesh = mesh;
            this.renderQueue = renderQueue;
        }

        public void SetMaterial(Material newMaterial)
        {
            material = newMaterial;
            material.renderQueue = renderQueue;
            renderer.sharedMaterial = material;
            hasColor = false;
        }

        public void SetColor(Color color)
        {
            if (material == null || (hasColor && color == lastColor))
                return;

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);

            if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);

            lastColor = color;
            hasColor = true;
        }

        public void SetVisible(bool visible)
        {
            if (!visible)
                BuiltDistance = -1f;

            if (renderer != null && renderer.enabled != visible)
                renderer.enabled = visible;
        }

        public void Dispose()
        {
            if (Mesh != null)
                Object.Destroy(Mesh);

            if (material != null)
                Object.Destroy(material);
        }
    }
}

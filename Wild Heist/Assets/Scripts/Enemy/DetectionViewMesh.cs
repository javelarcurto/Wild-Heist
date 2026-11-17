using System.Collections.Generic;
using UnityEngine;

[AddComponentMenu("Wild Heist/NPC/Presentation/Detection View Mesh")]
public class DetectionViewMesh : MonoBehaviour
{
    [SerializeField] private Material viewMaterial;
    [SerializeField] private Color defaultViewColor = new Color(1f, 0.4f, 0.1f, 0.28f);
    [SerializeField] private Color alertViewColor = new Color(1f, 0.1f, 0.1f, 0.4f);
    [SerializeField] private Color suspiciousViewColor = new Color(1f, 0.85f, 0.1f, 0.35f);
    [SerializeField] private Color disabledViewColor = new Color(0.5f, 0.5f, 0.5f, 0.03f);
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private float heightOffset = 0.05f;
    [Tooltip("Horizontal obstacle rays for the view mesh start this far above the sampled ground.")]
    [SerializeField, Min(0.05f)] private float raycastOriginLift = 0.25f;
    [SerializeField] [Min(8)] private int rayCount = 48;
    [SerializeField] [Min(1)] private int raycastBufferSize = 16;

    private Enemy enemy;
    private PlayerDetection detection;
    private Transform meshTransform;
    private MeshFilter meshFilter;
    private MeshRenderer meshRenderer;
    private Mesh mesh;
    private Material runtimeMaterial;
    private RaycastHit[] hitsBuffer;
    private readonly List<Vector3> perimeter = new List<Vector3>(64);
    private readonly ConeDetectionViewShape coneView = new ConeDetectionViewShape();
    private readonly CircleDetectionViewShape circleView = new CircleDetectionViewShape();
    private bool loggedMissingDetection;
    private bool loggedMissingMaterial;
    private bool loggedMissingGroundMask;
    private Color lastAppliedColor;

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

        CreateMeshObject();
    }

    private void LateUpdate()
    {
        if (detection == null || detection.DetectionRadius <= 0f)
        {
            SetVisible(false);
            if (!loggedMissingDetection)
            {
                Debug.LogError($"[{nameof(DetectionViewMesh)}] '{name}' has no valid {nameof(PlayerDetection)}. Add and configure it on the same GameObject.");
                loggedMissingDetection = true;
            }

            return;
        }

        if (enemy != null && (enemy.IsDisabled || enemy.CurrentState == EnemyState.KnockedOut))
        {
            SetVisible(false);
            return;
        }

        if (!EnsureMaterial())
        {
            SetVisible(false);
            return;
        }

        Vector3 forwardFlat = transform.forward;
        forwardFlat.y = 0f;
        if (forwardFlat.sqrMagnitude >= 0.0001f)
            forwardFlat.Normalize();
        else if (detection.DetectionShape == DetectionShapeType.Cone)
        {
            SetVisible(false);
            return;
        }
        else
            forwardFlat = Vector3.forward;

        if (groundMask.value == 0 && !loggedMissingGroundMask)
        {
            Debug.LogError($"[{nameof(DetectionViewMesh)}] '{name}' has no {nameof(groundMask)}. Assign the floor layers (e.g. Ground) so the FOV projects onto the ground.");
            loggedMissingGroundMask = true;
        }

        IDetectionViewShape viewShape = ResolveViewShape(detection.DetectionShape);

        Vector3 feetPosition = transform.position;
        float meshHeight = ResolveMeshHeight(feetPosition);

        Vector3 rayOrigin = feetPosition;
        if (DetectionViewGroundSampler.TrySampleGround(feetPosition, groundMask, out float groundY))
            rayOrigin.y = groundY + raycastOriginLift;
        else
            rayOrigin.y += raycastOriginLift;

        DetectionViewContext context = new DetectionViewContext(
            transform,
            rayOrigin,
            forwardFlat,
            meshHeight,
            detection.DetectionRadius,
            detection.ViewAngleDegrees,
            detection.ObstacleMask,
            rayCount,
            hitsBuffer);

        viewShape.BuildPerimeter(in context, perimeter);
        SnapPerimeterToGround(perimeter);

        Vector3 meshOrigin = feetPosition;
        meshOrigin.y = meshHeight;
        DetectionViewMeshBuilder.BuildFan(mesh, meshOrigin, perimeter, viewShape.CloseLoop, meshTransform);
        SetVisible(perimeter.Count >= 2);
    }

    private void OnDestroy()
    {
        if (mesh != null)
            Destroy(mesh);

        if (runtimeMaterial != null)
            Destroy(runtimeMaterial);
    }

    private IDetectionViewShape ResolveViewShape(DetectionShapeType shapeType)
    {
        return shapeType == DetectionShapeType.Circle ? circleView : coneView;
    }

    private void CreateMeshObject()
    {
        GameObject meshObject = new GameObject("DetectionView");
        meshTransform = meshObject.transform;
        meshTransform.SetParent(transform, false);

        meshFilter = meshObject.AddComponent<MeshFilter>();
        meshRenderer = meshObject.AddComponent<MeshRenderer>();
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.enabled = false;

        mesh = new Mesh { name = "DetectionViewMesh" };
        mesh.MarkDynamic();
        meshFilter.sharedMesh = mesh;
    }

    private bool EnsureMaterial()
    {
        if (meshRenderer.sharedMaterial != null)
        {
            Color color = ResolveViewColor();
            if (color != lastAppliedColor)
                ApplyColor(meshRenderer.sharedMaterial, color);
            return true;
        }

        Material source;
        if (viewMaterial != null)
        {
            runtimeMaterial = new Material(viewMaterial);
            source = runtimeMaterial;
        }
        else
        {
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

            runtimeMaterial = new Material(shader);
            MakeTransparentIfPossible(runtimeMaterial);
            source = runtimeMaterial;
        }

        meshRenderer.sharedMaterial = source;
        ApplyColor(source, ResolveViewColor());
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
        material.renderQueue = 3000;
    }

    private void ApplyColor(Material material, Color color)
    {
        if (material == null)
            return;

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);

        if (material.HasProperty("_Color"))
            material.SetColor("_Color", color);

        lastAppliedColor = color;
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

            if (state == EnemyState.Investigate || state == EnemyState.ReceiveReport)
                return suspiciousViewColor;
        }

        return defaultViewColor;
    }

    private void SetVisible(bool visible)
    {
        if (meshRenderer != null && meshRenderer.enabled != visible)
            meshRenderer.enabled = visible;
    }

    private float ResolveMeshHeight(Vector3 worldPosition)
    {
        if (DetectionViewGroundSampler.TrySampleGround(worldPosition, groundMask, out float groundY))
            return groundY + heightOffset;

        return worldPosition.y + heightOffset;
    }

    private void SnapPerimeterToGround(List<Vector3> points)
    {
        if (groundMask.value == 0)
            return;

        float fallbackY = ResolveMeshHeight(transform.position);

        for (int i = 0; i < points.Count; i++)
        {
            Vector3 point = points[i];
            if (DetectionViewGroundSampler.TrySampleGround(point, groundMask, out float groundY))
                point.y = groundY + heightOffset;
            else
                point.y = fallbackY;

            points[i] = point;
        }
    }
}


using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gradually dissolves environment renderers obstructing the 2D camera.
/// </summary>
[DefaultExecutionOrder(100)]
public class CameraOcclusionHider2D : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CameraFollow cameraFollow;
    [SerializeField] private Camera viewCamera;

    [Header("Occlusion Detection")]
    [SerializeField] private LayerMask occlusionMask;
    [SerializeField] private string occluderTag = "CameraOccluder";

    [SerializeField] private float targetDepthPadding = 0.1f;

    [SerializeField]
    private QueryTriggerInteraction triggerInteraction =
        QueryTriggerInteraction.Ignore;

    [Header("Transition")]
    [SerializeField] private float hideSpeed = 8f;

    [SerializeField] private float restoreSpeed = 5f;

    private const int MaxHitCount = 128;

    private static readonly int CameraCutawayId =
        Shader.PropertyToID("_Camera_Cutaway");

    private readonly Collider[] hitBuffer = new Collider[MaxHitCount];

    private readonly Plane[] frustumPlanes = new Plane[6];

    private readonly Vector3[] frustumCorners = new Vector3[4];

    private readonly Dictionary<Renderer, RendererCutawayState> cutawayStates = 
        new Dictionary<Renderer, RendererCutawayState>();

    private readonly List<Renderer> statesToRemove = new List<Renderer>();

    private readonly List<Renderer> renderersToCheck = new List<Renderer>(8);

    private MaterialPropertyBlock propertyBlock;

    private bool warnedBufferFull;

    /// <summary>
    /// Stores the original cutaway values and current transition state.
    /// </summary>
    private sealed class RendererCutawayState
    {
        public Renderer Renderer;
        public bool[] SupportsCutaway;
        public float[] OriginalCutawayValues;
        public float FadeAmount;
        public bool IsObstructing;
    }

    private void Awake()
    {
        if (cameraFollow == null)
        {
            cameraFollow = GetComponent<CameraFollow>();
        }

        if (viewCamera == null)
        {
            viewCamera = GetComponentInChildren<Camera>(true);
        }

        propertyBlock = new MaterialPropertyBlock();

        if (cameraFollow == null || viewCamera == null)
        {
            Debug.LogError(
                "CameraOcclusionHider2D needs CameraFollow "
                + "and a 2D camera reference.",
                this);

            enabled = false;
        }
    }

    private void LateUpdate()
    {
        // Restore all cutaways when the 2D camera is inactive
        if (viewCamera == null || !viewCamera.isActiveAndEnabled)
        {
            RestoreAllCutaways();
            return;
        }

        if (!cameraFollow.TryGetFocusPosition(
            out Vector3 focusPosition))
        {
            RestoreAllCutaways();
            return;
        }

        // Clear obstruction flags before scanning this frame
        foreach (RendererCutawayState state in cutawayStates.Values)
        {
            state.IsObstructing = false;
        }

        Vector3 cameraPosition = viewCamera.transform.position;
        Vector3 cameraForward = viewCamera.transform.forward;

        float focusDepth = Vector3.Dot(
            focusPosition - cameraPosition,
            cameraForward);

        float nearDepth = viewCamera.nearClipPlane;

        float farDepth = Mathf.Min(
            focusDepth + targetDepthPadding,
            viewCamera.farClipPlane);

        if (farDepth > nearDepth)
        {
            ScanCameraVolume(
                cameraPosition,
                cameraForward,
                nearDepth,
                farDepth);
        }

        UpdateCutawayTransitions();
    }

    /// <summary>
    /// Finds tagged geometry inside the camera volume.
    /// </summary>
    /// <param name="cameraPosition">The camera's world position.</param>
    /// <param name="cameraForward">The camera's forward direction.</param>
    /// <param name="nearDepth">The near clipping depth.</param>
    /// <param name="farDepth">The maximum occlusion depth.</param>
    private void ScanCameraVolume(
        Vector3 cameraPosition,
        Vector3 cameraForward,
        float nearDepth,
        float farDepth)
    {
        GeometryUtility.CalculateFrustumPlanes(viewCamera, frustumPlanes);

        // Calculate the corners of the camera's far viewing plane
        viewCamera.CalculateFrustumCorners(
            new Rect(0f, 0f, 1f, 1f),
            farDepth,
            Camera.MonoOrStereoscopicEye.Mono,
            frustumCorners);

        // Build a broad-phase world-space bounding box
        Bounds queryBounds = new Bounds(cameraPosition, Vector3.zero);

        foreach (Vector3 corner in frustumCorners)
        {
            Vector3 worldCorner = viewCamera.transform.TransformPoint(corner);

            queryBounds.Encapsulate(worldCorner);
        }

        int hitCount = Physics.OverlapBoxNonAlloc(
            queryBounds.center,
            queryBounds.extents,
            hitBuffer,
            Quaternion.identity,
            occlusionMask,
            triggerInteraction);

        if (hitCount >= hitBuffer.Length && !warnedBufferFull)
        {
            Debug.LogWarning(
                "The 2D camera occlusion query reached its collider "
                + "buffer limit. Some occluders may not be detected.",
                this);

            warnedBufferFull = true;
        }

        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = hitBuffer[i];

            if (hitCollider == null ||
                IsPlayerCollider(hitCollider) ||
                !IsCameraOccluder(hitCollider))
            {
                continue;
            }

            Bounds colliderBounds = hitCollider.bounds;

            // Reject objects outside the actual camera frustum.
            if (!GeometryUtility.TestPlanesAABB(frustumPlanes, colliderBounds))
            {
                continue;
            }

            // Reject objects outside the camera-to-player depth range.
            if (!IntersectsDepthRange(
                colliderBounds,
                cameraPosition,
                cameraForward,
                nearDepth,
                farDepth))
            {
                continue;
            }

            TrackHitRenderers(hitCollider);
        }
    }

    /// <summary>
    /// Checks whether a collider belongs to the followed player.
    /// </summary>
    /// <param name="hitCollider">The collider being checked.</param>
    /// <returns>True if the collider belongs to the player.</returns>
    private bool IsPlayerCollider(Collider hitCollider)
    {
        Transform player = cameraFollow.FollowTarget;

        if (player == null)
        {
            return false;
        }

        Transform hitTransform = hitCollider.transform;

        return hitTransform == player ||
            hitTransform.IsChildOf(player);
    }

    /// <summary>
    /// Checks whether an object or its parent has the occluder tag.
    /// </summary>
    /// <param name="hitCollider">The collider being checked.</param>
    /// <returns>True if the collider is an eligible occluder.</returns>
    private bool IsCameraOccluder(Collider hitCollider)
    {
        Transform current = hitCollider.transform;

        while (current != null)
        {
            if (current.CompareTag(occluderTag))
            {
                return true;
            }

            current = current.parent;
        }

        return false;
    }

    /// <summary>
    /// Checks whether collider bounds intersect the camera depth range.
    /// </summary>
    /// <param name="bounds">The collider's world-space bounds.</param>
    /// <param name="cameraPosition">The camera's world position.</param>
    /// <param name="cameraForward">The camera's forward direction.</param>
    /// <param name="nearDepth">The near clipping depth.</param>
    /// <param name="farDepth">The far occlusion depth.</param>
    /// <returns>True if the bounds intersect the depth range.</returns>
    private bool IntersectsDepthRange(
        Bounds bounds,
        Vector3 cameraPosition,
        Vector3 cameraForward,
        float nearDepth,
        float farDepth)
    {
        float centerDepth = Vector3.Dot(
            bounds.center - cameraPosition,
            cameraForward);

        float depthRadius =
            Mathf.Abs(cameraForward.x) * bounds.extents.x +
            Mathf.Abs(cameraForward.y) * bounds.extents.y +
            Mathf.Abs(cameraForward.z) * bounds.extents.z;

        float minimumDepth = centerDepth - depthRadius;
        float maximumDepth = centerDepth + depthRadius;

        return maximumDepth >= nearDepth &&
            minimumDepth <= farDepth;
    }

    /// <summary>
    /// Finds renderers associated with an obstructing collider.
    /// </summary>
    /// <param name="hitCollider">The obstructing collider.</param>
    private void TrackHitRenderers(Collider hitCollider)
    {
        Renderer directRenderer = hitCollider.GetComponent<Renderer>();

        if (directRenderer != null)
        {
            TrackRenderer(directRenderer);
        }

        Renderer parentRenderer = hitCollider.GetComponentInParent<Renderer>();

        if (parentRenderer != null)
        {
            TrackRenderer(parentRenderer);
        }

        renderersToCheck.Clear();

        hitCollider.GetComponentsInChildren(true, renderersToCheck);

        foreach (Renderer targetRenderer in renderersToCheck)
        {
            TrackRenderer(targetRenderer);
        }
    }

    /// <summary>
    /// Marks a compatible renderer as currently obstructing the camera.
    /// </summary>
    /// <param name="targetRenderer">The renderer to track.</param>
    private void TrackRenderer(Renderer targetRenderer)
    {
        if (targetRenderer == null || !targetRenderer.enabled)
        {
            return;
        }

        if (!cutawayStates.TryGetValue(targetRenderer, out RendererCutawayState state))
        {
            state = CreateCutawayState(targetRenderer);

            if (state == null)
            {
                return;
            }

            cutawayStates.Add(targetRenderer, state);
        }

        state.IsObstructing = true;
    }

    /// <summary>
    /// Saves the original cutaway value for every compatible material.
    /// </summary>
    /// <param name="targetRenderer">The renderer being tracked.</param>
    /// <returns>A new cutaway state, or null if unsupported.</returns>
    private RendererCutawayState CreateCutawayState(Renderer targetRenderer)
    {
        Material[] materials = targetRenderer.sharedMaterials;

        bool[] supportsCutaway = new bool[materials.Length];
        float[] originalValues = new float[materials.Length];

        bool foundCompatibleMaterial = false;

        for (int i = 0; i < materials.Length; i++)
        {
            Material material = materials[i];

            if (material == null ||
                !material.HasProperty(CameraCutawayId))
            {
                continue;
            }

            supportsCutaway[i] = true;
            originalValues[i] = material.GetFloat(CameraCutawayId);

            foundCompatibleMaterial = true;
        }

        if (!foundCompatibleMaterial)
        {
            return null;
        }

        return new RendererCutawayState
        {
            Renderer = targetRenderer,
            SupportsCutaway = supportsCutaway,
            OriginalCutawayValues = originalValues,
            FadeAmount = 0f,
            IsObstructing = false
        };
    }

    /// <summary>
    /// Updates all tracked renderers toward their target cutaway values.
    /// </summary>
    private void UpdateCutawayTransitions()
    {
        statesToRemove.Clear();

        foreach (KeyValuePair<Renderer, RendererCutawayState> entry in cutawayStates)
        {
            RendererCutawayState state = entry.Value;

            if (state.Renderer == null)
            {
                statesToRemove.Add(entry.Key);
                continue;
            }

            float targetFade = state.IsObstructing ? 1f : 0f;

            float transitionSpeed = state.IsObstructing
                ? hideSpeed
                : restoreSpeed;

            state.FadeAmount = Mathf.MoveTowards(
                state.FadeAmount,
                targetFade,
                transitionSpeed * Time.deltaTime);

            ApplyCutaway(state);

            // Remove completely restored renderers from tracking
            if (!state.IsObstructing && state.FadeAmount <= 0f)
            {
                statesToRemove.Add(entry.Key);
            }
        }

        foreach (Renderer targetRenderer in statesToRemove)
        {
            cutawayStates.Remove(targetRenderer);
        }
    }

    /// <summary>
    /// Applies the current cutaway amount to each compatible material.
    /// Preserves other per-material shader property overrides.
    /// </summary>
    /// <param name="state">The renderer's cutaway state.</param>
    private void ApplyCutaway(RendererCutawayState state)
    {
        for (int i = 0; i < state.SupportsCutaway.Length; i++)
        {
            if (!state.SupportsCutaway[i])
            {
                continue;
            }

            float cutawayValue = Mathf.Lerp(
                state.OriginalCutawayValues[i],
                1f,
                state.FadeAmount);

            // Retrieve the existing per-material property overrides
            state.Renderer.GetPropertyBlock(propertyBlock, i);

            // Change only the camera cutaway property.
            propertyBlock.SetFloat(CameraCutawayId, cutawayValue);

            // Preserve inactive, blocked, and 3D fade properties
            state.Renderer.SetPropertyBlock(propertyBlock, i);
        }
    }

    /// <summary>
    /// Restores all tracked renderers to their original cutaway values.
    /// </summary>
    private void RestoreAllCutaways()
    {
        foreach (RendererCutawayState state in cutawayStates.Values)
        {
            if (state.Renderer == null)
            {
                continue;
            }

            state.FadeAmount = 0f;
            ApplyCutaway(state);
        }

        cutawayStates.Clear();
    }

    /// <summary>
    /// Restores all cutaways when this component is disabled.
    /// </summary>
    private void OnDisable()
    {
        RestoreAllCutaways();
    }

    private void OnValidate()
    {
        hideSpeed = Mathf.Max(0f, hideSpeed);
        restoreSpeed = Mathf.Max(0f, restoreSpeed);
        targetDepthPadding = Mathf.Max(0f, targetDepthPadding);
    }
}

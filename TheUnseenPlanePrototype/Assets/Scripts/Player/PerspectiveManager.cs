using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Manages the active gameplay perspective, its camera, and geometry visuals.
/// </summary>
public class PerspectiveManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerInputReader inputReader;
    [SerializeField] private PlayerMovementController playerMovement;
    [SerializeField] private CameraFollow cameraFollow3D;
    [SerializeField] private CameraFollow cameraFollow2D;

    [Header("Cameras")]
    [SerializeField] private GameObject camera3D;
    [SerializeField] private GameObject camera2D;
    [SerializeField] private AudioListener audioListener3D;
    [SerializeField] private AudioListener audioListener2D;

    [Header("Geometry Visuals")]
    [SerializeField] private Transform twoDGeometryRoot;
    [SerializeField] private Transform threeDGeometryRoot;
    [SerializeField] private float blockedFlashDuration = 0.35f;


    [Header("Transition")]
    [SerializeField] private CanvasGroup transitionOverlay;
    [SerializeField] private float fadeDuration = 0.15f;

    [Header("Switch Cooldown")]
    [SerializeField, Min(0f)] private float switchCooldown = 0.6f;

    [Header("Settings")]
    [SerializeField]
    private PerspectiveMode startingPerspective = PerspectiveMode.TwoD;

    [Header("Cursor")]
    [SerializeField] private bool lockCursorDuringGameplay = true;

    private static readonly int InactivePropertyId =
    Shader.PropertyToID("_Inactive");

    private static readonly int BlockedPropertyId =
        Shader.PropertyToID("_Blocked");

    private static readonly int CameraCutawayPropertyId = 
        Shader.PropertyToID("_Camera_Cutaway");

    private const string CameraOccluderTag = "CameraOccluder";

    // Stores each renderer's original shadow casting configuration.
    private readonly Dictionary<Renderer, ShadowCastingMode> originalShadowModes = 
        new Dictionary<Renderer, ShadowCastingMode>();

    private Renderer[] twoDGeometryRenderers = Array.Empty<Renderer>();
    private Renderer[] threeDGeometryRenderers = Array.Empty<Renderer>();

    private MaterialPropertyBlock geometryPropertyBlock;

    private Coroutine blockedFlashCoroutine;
    private Renderer currentlyHighlightedRenderer;

    public event Action<PerspectiveMode> PerspectiveChanged;

    public PerspectiveMode CurrentPerspective { get; private set; }

    private bool isTransitioning;
    private bool perspectiveSwitchingLocked;

    private float nextSwitchAllowedTime;

    private void Awake()
    {
        geometryPropertyBlock = new MaterialPropertyBlock();

        if (cameraFollow3D == null && camera3D != null)
        {
            cameraFollow3D = camera3D.GetComponent<CameraFollow>();
        }

        if (cameraFollow2D == null && camera2D != null)
        {
            cameraFollow2D = camera2D.GetComponent<CameraFollow>();
        }

        // Cache renderers so we don't repeatedly search the hierarchy.
        if (twoDGeometryRoot != null)
        {
            twoDGeometryRenderers =
                twoDGeometryRoot.GetComponentsInChildren<Renderer>(true);
        }

        if (threeDGeometryRoot != null)
        {
            threeDGeometryRenderers =
                threeDGeometryRoot.GetComponentsInChildren<Renderer>(true);
        }
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    private void Start()
    {
        if (playerMovement == null)
        {
            Debug.LogError("Player Movement has not been assigned.", this);
            enabled = false;
            return;
        }

        // Initialize the requested starting perspective
        if (!playerMovement.TrySetPerspective(startingPerspective))
        {
            PerspectiveMode fallbackPerspective = playerMovement.CurrentPerspective;

            Debug.LogWarning(
                $"Starting perspective is blocked. Starting in {fallbackPerspective} instead.",
                this);

            startingPerspective = fallbackPerspective;
        }

        CurrentPerspective = playerMovement.CurrentPerspective;

        ApplyCameraState(CurrentPerspective);
        ApplyGeometryVisuals(CurrentPerspective);

        // Ensure the starting camera is positioned before rendering
        if (cameraFollow2D != null && 
            CurrentPerspective == PerspectiveMode.TwoD)
        {
            cameraFollow2D.SnapToTarget();
        }

        SetCursorLocked(lockCursorDuringGameplay);
    }

    // Update is called once per frame
    private void Update()
    {
        if (isTransitioning ||
            perspectiveSwitchingLocked ||
            inputReader == null || 
            Time.unscaledTime < nextSwitchAllowedTime)
        {
            return;
        }

        if (inputReader.SwitchPressedThisFrame)
        {
            SwitchPerspective();
        }
    }

    /// <summary>
    /// Requests a switch to the opposite perspective.
    /// </summary>
    public void SwitchPerspective()
    {
        if (isTransitioning || 
            perspectiveSwitchingLocked || 
            playerMovement == null ||
            Time.unscaledTime < nextSwitchAllowedTime)
        {
            return;
        }

        PerspectiveMode nextPerspective =
            CurrentPerspective == PerspectiveMode.ThreeD
                ? PerspectiveMode.TwoD
                : PerspectiveMode.ThreeD;

        StartCoroutine(SwitchToPerspective(nextPerspective));
    }

    /// <summary>
    /// Handles a perspective change and its visual transition.
    /// </summary>
    /// <param name="mode">The perspective to switch to.</param>
    /// <returns></returns>
    private IEnumerator SwitchToPerspective(PerspectiveMode mode)
    {
        // Check whether the destination is safe before starting the fade
        if (!playerMovement.CanSetPerspective(mode, out Collider blocker))
        {
            ShowBlockedGeometry(blocker);
            yield break;
        }

        isTransitioning = true;

        bool switchedPerspective = false;

        playerMovement.SetMovementLocked(true);

        // Fade the screen out
        yield return FadeTo(1f);

        // Revalidate the destination and change perspective
        if (playerMovement.TrySetPerspective(mode))
        {
            switchedPerspective = true;

            CurrentPerspective = mode;

            ApplyCameraState(mode);
            ApplyGeometryVisuals(mode);

            PerspectiveChanged?.Invoke(mode);
        }
        else
        {
            //Geometry may have changed during the transition
            ShowBlockedGeometry(blocker);

            ApplyCameraState(CurrentPerspective);
            ApplyGeometryVisuals(CurrentPerspective);
        }

        // Fade the screen back in
        yield return FadeTo(0f);

        playerMovement.SetMovementLocked(perspectiveSwitchingLocked);

        // Start the cooldown after the transition has fully completed
        if (switchedPerspective)
        {
            nextSwitchAllowedTime = Time.unscaledTime + switchCooldown;
        }

        isTransitioning = false;
    }

    /// <summary>
    /// Enables or disables perspective switching.
    /// </summary>
    /// <param name="locked">Whether perspective switching is locked.</param>
    public void SetPerspectiveSwitchingLocked(bool locked)
    {
        perspectiveSwitchingLocked = locked;

        if (locked && playerMovement != null)
        {
            playerMovement.SetMovementLocked(true);
        }
    }

    /// <summary>
    /// Updates the visual state of perspective-specific geometry.
    /// </summary>
    /// <param name="mode">The newly active perspective.</param>
    private void ApplyGeometryVisuals(PerspectiveMode mode)
    {
        // Inactive geometry receives the spectral shader appearance
        SetGeometryInactive(twoDGeometryRenderers, mode != PerspectiveMode.TwoD);
        SetGeometryInactive(threeDGeometryRenderers, mode != PerspectiveMode.ThreeD);

        // Permanently hide tagged 2D camera occluders in 2D
        ApplyTwoDForegroundCutaway(mode);
    }

    /// <summary>
    /// Hides tagged camera occluders while the 2D perspective is active.
    /// </summary>
    /// <param name="mode">The currently active perspective.</param>
    private void ApplyTwoDForegroundCutaway(PerspectiveMode mode)
    {
        float cutawayAmount = mode == PerspectiveMode.TwoD ? 1f : 0f;

        // Check both geometry categories for tagged camera occluders.
        ApplyCutawayToTaggedRenderers(twoDGeometryRenderers, cutawayAmount);
        ApplyCutawayToTaggedRenderers(threeDGeometryRenderers, cutawayAmount);
    }

    /// <summary>
    /// Applies the cutaway effect to renderers belonging to tagged occluders.
    /// </summary>
    /// <param name="renderers">The renderers to inspect.</param>
    /// <param name="cutawayAmount">The desired cutaway amount.</param>
    private void ApplyCutawayToTaggedRenderers(
        Renderer[] renderers,
        float cutawayAmount)
    {
        foreach (Renderer targetRenderer in renderers)
        {
            if (targetRenderer == null ||
                !HasCameraOccluderTag(targetRenderer.transform))
            {
                continue;
            }

            SetRendererFloat(
                targetRenderer,
                CameraCutawayPropertyId,
                cutawayAmount);
        }
    }

    /// <summary>
    /// Checks whether a renderer or one of its parents has the camera occluder tag.
    /// </summary>
    /// <param name="target">The renderer's transform.</param>
    /// <returns>True if the renderer belongs to a tagged camera occluder.</returns>
    private bool HasCameraOccluderTag(Transform target)
    {
        while (target != null)
        {
            if (target.CompareTag(CameraOccluderTag))
            {
                return true;
            }

            target = target.parent;
        }

        return false;
    }

    /// <summary>
    /// Sets the inactive appearance for a group of renderers.
    /// </summary>
    /// <param name="renderers">The renderers to update.</param>
    /// <param name="inactive">Whether the geometry is inactive.</param>
    private void SetGeometryInactive(Renderer[] renderers, bool inactive)
    {
        foreach (Renderer geometryRenderer in renderers)
        {
            SetRendererFloat(geometryRenderer, InactivePropertyId, inactive ? 1f : 0f);
            UpdateShadowCasting(geometryRenderer, inactive);
        }
    }

    /// <summary>
    /// Highlights the renderer associated with a blocking collider.
    /// </summary>
    /// <param name="blocker">The collider preventing the switch.</param>
    private void ShowBlockedGeometry(Collider blocker)
    {
        if (blocker == null)
        {
            return;
        }

        // Find the renderer associated with the blocking collider
        Renderer targetRenderer = blocker.GetComponent<Renderer>();

        if (targetRenderer == null)
        {
            targetRenderer = blocker.GetComponentInChildren<Renderer>(true);
        }

        if (targetRenderer == null)
        {
            targetRenderer = blocker.GetComponentInParent<Renderer>();
        }

        if (targetRenderer == null)
        {
            return;
        }

        if (!HasShaderProperty(targetRenderer, BlockedPropertyId))
        {
            Debug.LogWarning(
                "The blocking geometry material does not support "
                + "the _Blocked shader property.",
                targetRenderer);

            return;
        }

        ClearBlockedFlash();

        currentlyHighlightedRenderer = targetRenderer;

        blockedFlashCoroutine = StartCoroutine(FlashBlockedGeometry(targetRenderer));
    }

    /// <summary>
    /// Temporarily highlights a blocking renderer.
    /// </summary>
    /// <param name="targetRenderer">The renderer to highlight.</param>
    /// <returns></returns>
    private IEnumerator FlashBlockedGeometry(Renderer targetRenderer)
    {
        SetRendererFloat(targetRenderer, BlockedPropertyId, 1f);

        yield return new WaitForSecondsRealtime(Mathf.Max(0f, blockedFlashDuration));

        if (targetRenderer != null)
        {
            SetRendererFloat(targetRenderer, BlockedPropertyId, 0f);
        }

        currentlyHighlightedRenderer = null;
        blockedFlashCoroutine = null;
    }

    /// <summary>
    /// Checks whether any material on a renderer supports a shader property.
    /// </summary>
    /// <param name="targetRenderer">The renderer to inspect.</param>
    /// <param name="propertyId">The shader property identifier.</param>
    /// <returns>True if a material supports the property.</returns>
    private bool HasShaderProperty(Renderer targetRenderer, int propertyId)
    {
        foreach (Material material in targetRenderer.sharedMaterials)
        {
            if (material != null && material.HasProperty(propertyId))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Sets a float property without creating a material instance.
    /// </summary>
    /// <param name="targetRenderer">The renderer to modify.</param>
    /// <param name="propertyId">The shader property identifier.</param>
    /// <param name="value">The new property value.</param>
    private void SetRendererFloat(Renderer targetRenderer, int propertyId, float value)
    {
        if (targetRenderer == null)
        {
            return;
        }

        Material[] materials = targetRenderer.sharedMaterials;

        for (int i = 0; i < materials.Length; i++)
        {
            Material material = materials[i];

            if (material == null || !material.HasProperty(propertyId))
            {
                continue;
            }

            // Retrieve existing overrides for this specific material.
            targetRenderer.GetPropertyBlock(geometryPropertyBlock, i);

            // Change only the requested property.
            geometryPropertyBlock.SetFloat(propertyId, value);

            // Preserve all other overrides on this material.
            targetRenderer.SetPropertyBlock(geometryPropertyBlock, i);
        }
    }

    /// <summary>
    /// Stops an active blocking highlight and clears its shader property.
    /// </summary>
    private void ClearBlockedFlash()
    {
        if (blockedFlashCoroutine != null)
        {
            StopCoroutine(blockedFlashCoroutine);
            blockedFlashCoroutine = null;
        }

        if (currentlyHighlightedRenderer != null)
        {
            SetRendererFloat(currentlyHighlightedRenderer, BlockedPropertyId, 0f);
        }

        currentlyHighlightedRenderer = null;
    }

    /// <summary>
    /// Disables shadow casting for inactive geometry and restores the
    /// renderer's original setting when the geometry becomes active.
    /// </summary>
    private void UpdateShadowCasting(Renderer renderer, bool isInactive)
    {
        if (renderer == null)
            return;

        // Remember the original setting only once.
        if (!originalShadowModes.ContainsKey(renderer))
        {
            originalShadowModes.Add(
                renderer,
                renderer.shadowCastingMode);
        }

        renderer.shadowCastingMode = isInactive
            ? ShadowCastingMode.Off
            : originalShadowModes[renderer];
    }

    /// <summary>
    /// Activates the camera associated with the given perspective.
    /// </summary>
    /// <param name="mode">The perspective being activated.</param>
    private void ApplyCameraState(PerspectiveMode mode)
    {
        bool use3D = mode == PerspectiveMode.ThreeD;

        if (camera3D != null)
        {
            camera3D.SetActive(use3D);
        }

        if (camera2D != null)
        {
            camera2D.SetActive(!use3D);
        }

        if (audioListener3D != null)
        {
            audioListener3D.enabled = use3D;
        }

        if (audioListener2D != null)
        {
            audioListener2D.enabled = !use3D;
        }

        //if (cameraOrbitController != null)
        //{
        //    cameraOrbitController.SetLookEnabled(use3D);
        //}

        if (use3D && cameraFollow3D != null)
        {
            cameraFollow3D.SnapToTarget();
        }

        else if (!use3D && cameraFollow2D != null)
        {
            cameraFollow2D.SnapToTarget();
        }
    }

    /// <summary>
    /// Fades the transition overlay to the requested opacity.
    /// </summary>
    /// <param name="targetAlpha">The desired overlay opacity.</param>
    /// <returns></returns>
    private IEnumerator FadeTo(float targetAlpha)
    {
        if (transitionOverlay == null)
        {
            yield break;
        }

        float startAlpha = transitionOverlay.alpha;

        if (fadeDuration <= 0f)
        {
            transitionOverlay.alpha = targetAlpha;
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float progress = Mathf.Clamp01(elapsed / fadeDuration);

            transitionOverlay.alpha = Mathf.Lerp(
                startAlpha,
                targetAlpha,
                progress);

            yield return null;
        }

        transitionOverlay.alpha = targetAlpha;
    }

    /// <summary>
    /// Updates the cursor's visibility and lock state.
    /// </summary>
    /// <param name="locked">Whether the cursor should be locked.</param>
    public void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked
            ? CursorLockMode.Locked
            : CursorLockMode.None;

        Cursor.visible = !locked;
    }

    /// <summary>
    /// Updates cursor state when the application gains or loses focus.
    /// </summary>
    /// <param name="focus">Whether the application currently has focus.</param>
    private void OnApplicationFocus(bool focus)
    {
        if (lockCursorDuringGameplay)
        {
            SetCursorLocked(focus);
        }
    }

    private void OnDisable()
    {
        ClearBlockedFlash();
    }
}

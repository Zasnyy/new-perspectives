using UnityEngine;

/// <summary>
/// Controls player movement in both 2D and 3D perspectives.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerMovementController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerInputReader inputReader;
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private Transform twoDPlane;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float gravity = -20f;
    [SerializeField] private float jumpHeight = 1.25f;
    [SerializeField] private float turnSpeed = 12f;

    [Header("Geometry Layers")]
    [SerializeField] private LayerMask sharedGeometryMask;
    [SerializeField] private LayerMask twoDGeometryMask;
    [SerializeField] private LayerMask threeDGeometryMask;

    [Header("Player Collision Layers")]
    [SerializeField] private LayerMask playerTwoDLayer;
    [SerializeField] private LayerMask playerThreeDLayer;
 
    [Header("Perspective Switching")]
    [SerializeField] private float switchClearance = 0.01f;

    private CharacterController characterController;
    private PerspectiveMode currentPerspective = PerspectiveMode.ThreeD;

    private float verticalVelocity;
    private float saved3DDepth;
    private bool movementLocked;

    private int twoDPlayerLayerIndex;
    private int threeDPlayerLayerIndex;

    private bool playerCollisionLayersValid;

    /// <summary>
    /// Gets the currently active player perspective.
    /// </summary>
    public PerspectiveMode CurrentPerspective => currentPerspective;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();

        if (inputReader == null)
        {
            inputReader = GetComponent<PlayerInputReader>();
        }

        // Validate the two player collision layers.
        bool hasTwoDLayer = TryGetSingleLayerIndex(
            playerTwoDLayer,
            out twoDPlayerLayerIndex);

        bool hasThreeDLayer = TryGetSingleLayerIndex(
            playerThreeDLayer,
            out threeDPlayerLayerIndex);

        playerCollisionLayersValid = hasTwoDLayer && hasThreeDLayer;

        if (playerCollisionLayersValid &&
            twoDPlayerLayerIndex == threeDPlayerLayerIndex)
        {
            playerCollisionLayersValid = false;
        }

        if (!playerCollisionLayersValid)
        {
            Debug.LogError(
                "Player2D and Player3D must be assigned as two "
                + "different, single Unity layers.",
                this);
        }

        // Preserve the initial depth in case the game starts in 2D
        if (twoDPlane != null)
        {
            saved3DDepth = GetDepth(transform.position);
        }
    }

    /// <summary>
    /// Attempts to retrieve a single layer index from a LayerMask.
    /// </summary>
    /// <param name="mask">The layer mask to inspect.</param>
    /// <param name="layerIndex">The resulting layer index.</param>
    /// <returns>True if exactly one layer was assigned.</returns>
    private bool TryGetSingleLayerIndex(LayerMask mask, out int layerIndex)
    {
        for (int i = 0; i < 32; i++)
        {
            if (mask.value == (1 << i))
            {
                layerIndex = i;
                return true;
            }
        }

        layerIndex = -1;
        return false;
    }

    // Update is called once per frame
    private void Update()
    {
        if (inputReader == null || movementLocked)
        {
            return;
        }

        Vector2 input = inputReader.MoveInput;

        // Get movement based on the active perspective
        Vector3 movement = currentPerspective == PerspectiveMode.TwoD
            ? GetTwoDMovement(input)
            : GetThreeDMovement(input);

        movement = Vector3.ClampMagnitude(movement, 1f);

        // Maintain a small downward velocity while grounded
        bool isGrounded = characterController.isGrounded;

        if (isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        // Apply jumping in either perspective
        if (isGrounded && inputReader.JumpPressedThisFrame)
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        // Apply gravity manually
        verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = movement * moveSpeed;
        velocity.y = verticalVelocity;

        characterController.Move(velocity * Time.deltaTime);

        // Rotate the character toward the direction of movement
        RotateTowardsMovement(movement);
    }

    /// <summary>
    /// Checks whether the player can safely enter a perspective.
    /// </summary>
    /// <param name="mode">The perspective to check.</param>
    /// <returns>True if the destination is unobstructed.</returns>
    public bool CanSetPerspective(PerspectiveMode mode)
    {
        return CanSetPerspective(mode, out _);
    }

    /// <summary>
    /// Checks whether the player can safely enter a perspective.
    /// Returns the collider preventing the switch, if one exists.
    /// </summary>
    /// <param name="mode">The perspective to check.</param>
    /// <param name="blockingCollider">The blocking geometry, if found.</param>
    /// <returns>True if the destination is unobstructed.</returns>
    public bool CanSetPerspective(PerspectiveMode mode, out Collider blockingCollider)
    {
        blockingCollider = null;

        if (mode == currentPerspective)
        {
            return true;
        }

        if (twoDPlane == null)
        {
            Debug.LogError(
                "The 2D movement plane has not been assigned.",
                this);

            return false;
        }

        Vector3 targetPosition = GetPerspectivePosition(mode);

        return IsCapsuleClearAt(targetPosition, mode, out blockingCollider);
    }

    /// <summary>
    /// Attempts to change the player's active perspective.
    /// </summary>
    /// <param name="mode">The perspective to enter.</param>
    /// <returns>True if the perspective change succeeds.</returns>
    public bool TrySetPerspective(PerspectiveMode mode)
    {
        return TrySetPerspective(mode, out _);
    }

    /// <summary>
    /// Attempts to change perspective and returns any blocking collider.
    /// </summary>
    /// <param name="mode">The perspective to enter.</param>
    /// <param name="blockingCollider">The blocking collider, if any.</param>
    /// <returns>True if the perspective change succeeds.</returns>
    public bool TrySetPerspective(PerspectiveMode mode, out Collider blockingCollider)
    {
        blockingCollider = null;

        if (!playerCollisionLayersValid)
        {
            return false;
        }

        // Ensure the player's layer is correct even if the perspective
        // is already active. This is important during initialization
        if (mode == currentPerspective)
        {
            ApplyPlayerCollisionLayer(mode);
            return true;
        }

        if (!CanSetPerspective(mode, out blockingCollider))
        {
            return false;
        }

        Vector3 targetPosition = GetPerspectivePosition(mode);

        // Save the current depth before projecting onto the 2D plane
        if (mode == PerspectiveMode.TwoD)
        {
            saved3DDepth = GetDepth(transform.position);
        }

        SetPlayerPosition(targetPosition);

        currentPerspective = mode;

        // Update the CharacterController's collision layer
        ApplyPlayerCollisionLayer(mode);

        Physics.SyncTransforms();

        return true;
    }

    /// <summary>
    /// Applies the player's collision layer for the active perspective.
    /// Only the player root is changed because it contains the
    /// CharacterController.
    /// </summary>
    /// <param name="mode">The active perspective.</param>
    private void ApplyPlayerCollisionLayer(PerspectiveMode mode)
    {
        int targetLayer = mode == PerspectiveMode.TwoD
            ? twoDPlayerLayerIndex
            : threeDPlayerLayerIndex;

        gameObject.layer = targetLayer;
    }

    /// <summary>
    /// Calculates the geometry that blocks the destination perspective.
    /// </summary>
    /// <param name="mode">The destination perspective.</param>
    /// <param name="obstacleMask">The resulting collision mask.</param>
    /// <returns>True if all required geometry masks are configured.</returns>
    private bool TryGetObstacleMask(PerspectiveMode mode, out LayerMask obstacleMask)
    {
        obstacleMask = 0;

        if (sharedGeometryMask.value == 0 ||
            twoDGeometryMask.value == 0 ||
            threeDGeometryMask.value == 0)
        {
            Debug.LogError(
                "Assign SharedGeometry, TwoDGeometry, and "
                + "ThreeDGeometry to their respective masks.",
                this);

            return false;
        }

        LayerMask perspectiveMask = mode == PerspectiveMode.TwoD
            ? twoDGeometryMask
            : threeDGeometryMask;

        obstacleMask = sharedGeometryMask | perspectiveMask;

        return true;
    }

    /// <summary>
    /// Calculates the player's destination for a perspective.
    /// </summary>
    /// <param name="mode">The perspective being entered.</param>
    /// <returns>The destination position in world space.</returns>
    private Vector3 GetPerspectivePosition(PerspectiveMode mode)
    {
        Vector3 planeNormal = twoDPlane.forward.normalized;

        Vector3 offset = transform.position - twoDPlane.position;

        Vector3 positionOnPlane = Vector3.ProjectOnPlane(
            offset,
            planeNormal);

        if (mode == PerspectiveMode.TwoD)
        {
            return twoDPlane.position + positionOnPlane;
        }

        // Restore the saved depth while keeping the current X and Y
        return twoDPlane.position + positionOnPlane
            + planeNormal * saved3DDepth;
    }

    /// <summary>
    /// Gets the player's signed distance from the 2D plane.
    /// </summary>
    /// <param name="position">The world position to measure.</param>
    /// <returns>The signed depth relative to the 2D plane.</returns>
    private float GetDepth(Vector3 position)
    {
        Vector3 planeNormal = twoDPlane.forward.normalized;

        return Vector3.Dot(
            position - twoDPlane.position,
            planeNormal);
    }

    /// <summary>
    /// Checks whether the player's capsule fits at a destination.
    /// Only geometry solid in the destination perspective is checked.
    /// </summary>
    /// <param name="position">The destination root position.</param>
    /// <param name="mode">The destination perspective.</param>
    /// <param name="blockingCollider">The first blocking collider found.</param>
    /// <returns>True if no blocking geometry overlaps the capsule.</returns>
    private bool IsCapsuleClearAt(Vector3 position, PerspectiveMode mode, out Collider blockingCollider)
    {
        blockingCollider = null;

        if (!TryGetObstacleMask(mode, out LayerMask obstacleMask))
        {
            return false;
        }

        Physics.SyncTransforms();

        // The destination itself must be clear
        if (!IsCapsuleClearAtPosition(position))
        {
            return false;
        }

        // Also check the space crossed while moving between depth positions
        return IsCapsulePathClear(transform.position, position);
    }

    /// <summary>
    /// Checks whether the player's capsule overlaps geometry at one position.
    /// </summary>
    /// <param name="position">The root position being tested.</param>
    /// <returns>True if the capsule does not overlap blocking geometry.</returns>
    private bool IsCapsuleClearAtPosition(Vector3 position)
    {
        GetCapsulePoints(position, out Vector3 point1, out Vector3 point2);

        float checkRadius = Mathf.Max(0.01f, characterController.radius - switchClearance);

        Collider[] overlaps = Physics.OverlapCapsule(
            point1,
            point2,
            checkRadius,
            obstacleMask,
            QueryTriggerInteraction.Ignore);

        foreach (Collider overlap in overlaps)
        {
            if (overlap == null)
            {
                continue;
            }

            // Ignore the player and any of its child colliders
            if (overlap.transform == transform ||
                overlap.transform.IsChildOf(transform))
            {
                continue;
            }

            blockingCollider = overlap;

            return false;
        }

        return true;
    }

    /// <summary>
    /// Checks the full capsule path between the current and destination positions.
    /// </summary>
    /// <param name="startPos">The player's current root position.</param>
    /// <param name="endPos">The destination root position.</param>
    /// <returns>True if the path does not pass through blocking geometry.</returns>
    private bool IsCapsulePathClear(Vector3 startPos, Vector3 endPos)
    {
        Vector3 displacement = endPos - startPos;
        float distance = displacement.magnitude;

        if (distance <= 0.001f)
        {
            return true;
        }

        GetCapsulePoints(startPos, out Vector3 point1, out Vector3 point2);

        float checkRadius = Mathf.Max(0.01f, characterController.radius - switchClearance);

        RaycastHit[] hits = Physics.CapsuleCastAll(
            point1,
            point2,
            checkRadius,
            displacement / distance,
            distance,
            perspectiveObstacleMask,
            QueryTriggerInteraction.Ignore);

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || IsPlayerCollider(hit.collider))
            {
                continue;
            }

            Debug.Log($"Perspective switch path blocked by: {hit.collider.name}", hit.collider);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Gets the endpoints used to represent the player's upright capsule.
    /// </summary>
    /// <param name="rootPosition">The player's root position.</param>
    /// <param name="point1">The upper capsule endpoint.</param>
    /// <param name="point2">The lower capsule endpoint.</param>
    private void GetCapsulePoints(
        Vector3 rootPosition,
        out Vector3 point1,
        out Vector3 point2)
    {
        Vector3 center = rootPosition + transform.rotation *
            characterController.center;

        float halfSegment = Mathf.Max(
            0f,
            characterController.height * 0.5f - characterController.radius);

        point1 = center + transform.up * halfSegment;
        point2 = center - transform.up * halfSegment;
    }

    /// <summary>
    /// Checks whether a collider belongs to the player being moved.
    /// </summary>
    /// <param name="collider">The collider to check.</param>
    /// <returns>True if the collider is the player or one of its children.</returns>
    private bool IsPlayerCollider(Collider collider)
    {
        return collider.transform == transform ||
               collider.transform.IsChildOf(transform);
    }

    /// <summary>
    /// Moves the player to a validated destination position.
    /// </summary>
    /// <param name="position">The destination world position.</param>
    private void SetPlayerPosition(Vector3 position)
    {
        bool wasEnabled = characterController.enabled;

        characterController.enabled = false;
        transform.position = position;
        characterController.enabled = wasEnabled;

        Physics.SyncTransforms();
    }

    /// <summary>
    /// Calculates movement along the horizontal axis of the 2D plane.
    /// </summary>
    /// <param name="input">The player's movement input.</param>
    /// <returns>A world-space movement vector constrained to the 2D plane.</returns>
    private Vector3 GetTwoDMovement(Vector2 input)
    {
        Vector3 planeRight = Vector3.ProjectOnPlane(
            twoDPlane.right,
            Vector3.up).normalized;

        return planeRight * input.x;
    }

    /// <summary>
    /// Calculates movement relative to the 3D camera's orientation.
    /// </summary>
    /// <param name="input">The player's movement input.</param>
    /// <returns>A camera-relative movement vector in world space.</returns>
    private Vector3 GetThreeDMovement(Vector2 input)
    {
        Vector3 cameraForward = cameraTransform != null
            ? cameraTransform.forward
            : transform.forward;

        Vector3 forward = Vector3.ProjectOnPlane(
            cameraForward,
            Vector3.up).normalized;

        if (forward.sqrMagnitude < 0.001f)
        {
            forward = Vector3.forward;
        }

        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

        return (right * input.x) + (forward * input.y);
    }

    /// <summary>
    /// Rotates the player toward the current movement direction.
    /// </summary>
    /// <param name="movement">The current movement direction.</param>
    private void RotateTowardsMovement(Vector3 movement)
    {
        movement.y = 0f;

        if (movement.sqrMagnitude < 0.001f)
        {
            return;
        }

        Quaternion targetRotation = Quaternion.LookRotation(
            movement,
            Vector3.up);

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRotation,
            turnSpeed * Time.deltaTime);
    }

    /// <summary>
    /// Enables or disables player movement input.
    /// </summary>
    /// <param name="locked">Whether movement should be locked.</param>
    public void SetMovementLocked(bool locked)
    {
        movementLocked = locked;
    }
}

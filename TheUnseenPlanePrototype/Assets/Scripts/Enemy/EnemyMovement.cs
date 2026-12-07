
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class EnemyMovement : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform twoDPlane;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 3.5f;
    [SerializeField] private float turnSpeed = 10f;
    [SerializeField] private float gravity = -20f;

    [Header("2D Movement")]
    [SerializeField] private float depthCorrectionSpeed = 2.5f;
    [SerializeField] private float depthTolerance = 0.15f;

    [Header("Starting Depth")]
    private float startingDepth;
    private bool startingDepthInitialized;

    private CharacterController controller;

    private PerspectiveMode currentPerspective =
        PerspectiveMode.ThreeD;

    private float verticalVelocity;
    private bool movementEnabled = true;

    public PerspectiveMode CurrentPerspective => currentPerspective;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    private void Start()
    {
        if (twoDPlane == null)
        {
            Debug.LogError(
                "EnemyMovement: 2D Plane not assigned.",
                this
            );
            return;
        }

        // Save the enemy's original depth relative to Plane2D.
        Vector3 planeNormal = twoDPlane.forward.normalized;

        startingDepth = Vector3.Dot(
            transform.position - twoDPlane.position,
            planeNormal
        );

        startingDepthInitialized = true;

        Debug.Log("ENEMY STARTING POSITION: " + transform.position);
        Debug.Log("SAVED STARTING DEPTH: " + startingDepth);
        Debug.Log("PLANE POSITION: " + twoDPlane.position);
        Debug.Log("PLANE NORMAL: " + planeNormal);
    }

    private void Update()
    {
        ApplyGravity();
    }

    public void SetPerspective(PerspectiveMode mode)
    {
        currentPerspective = mode;

        Debug.Log("Enemy movement perspective: " + mode);
    }

    public void MoveTowards(Transform target)
    {
        if (!movementEnabled || target == null || !controller.enabled)
            return;

        if (currentPerspective == PerspectiveMode.TwoD)
        {
            MoveIn2D(target);
        }
        else
        {
            MoveIn3D(target);
        }
    }

    // ==========================================
    // 2D MOVEMENT AND DEPTH CORRECTION
    // ==========================================

    private void MoveIn2D(Transform target)
    {
        if (twoDPlane == null || !startingDepthInitialized)
            return;

        Vector3 planeNormal = twoDPlane.forward.normalized;

        Vector3 planeRight = Vector3.ProjectOnPlane(
            twoDPlane.right,
            Vector3.up
        ).normalized;

        // Project player position onto the 2D plane.
        Vector3 targetOffset = target.position - twoDPlane.position;

        Vector3 projectedTarget = twoDPlane.position +
            Vector3.ProjectOnPlane(targetOffset, planeNormal);

        // Calculate horizontal direction towards player.
        Vector3 planarDifference =
            projectedTarget - transform.position;

        float horizontalDifference = Vector3.Dot(
            planarDifference,
            planeRight
        );

        // Move horizontally towards player.
        if (Mathf.Abs(horizontalDifference) > 0.05f)
        {
            Vector3 horizontalMovement =
                planeRight *
                Mathf.Sign(horizontalDifference) *
                moveSpeed *
                Time.deltaTime;

            controller.Move(horizontalMovement);
        }

        // Recalculate depth after horizontal movement.
        float currentDepth = Vector3.Dot(
            transform.position - twoDPlane.position,
            planeNormal
        );

        // Compare current depth with original starting depth.
        float depthDifference = startingDepth - currentDepth;

        // Correct depth independently.
        if (Mathf.Abs(depthDifference) > depthTolerance)
        {
            float correction = Mathf.Sign(depthDifference) *
                Mathf.Min(
                    Mathf.Abs(depthDifference),
                    depthCorrectionSpeed * Time.deltaTime
                );

            Vector3 depthMovement = planeNormal * correction;

            // Collision-aware movement towards original depth.
            controller.Move(depthMovement);
        }

        // Face the player.
        RotateTowards(planeRight * horizontalDifference);
    }

    // ==========================================
    // 3D MOVEMENT
    // ==========================================

    private void MoveIn3D(Transform target)
    {
        Vector3 direction = target.position - transform.position;

        // Keep horizontal movement on the ground.
        direction.y = 0f;

        direction = direction.normalized;

        Vector3 velocity = direction * moveSpeed;

        controller.Move(velocity * Time.deltaTime);

        RotateTowards(direction);
    }

    // ==========================================
    // GRAVITY
    // ==========================================

    private void ApplyGravity()
    {
        if (!controller.enabled)
            return;

        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        verticalVelocity += gravity * Time.deltaTime;

        controller.Move(
            Vector3.up * verticalVelocity * Time.deltaTime
        );
    }

    // ==========================================
    // ROTATION
    // ==========================================

    private void RotateTowards(Vector3 direction)
    {
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            return;

        Quaternion targetRotation =
            Quaternion.LookRotation(direction, Vector3.up);

        if (currentPerspective == PerspectiveMode.TwoD)
        {
            transform.rotation = targetRotation;
            return;
        }

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRotation,
            turnSpeed * Time.deltaTime
        );
    }

    public void FaceTarget(Transform target)
    {
        if (target == null)
            return;

        Vector3 direction = target.position - transform.position;

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            return;

        transform.rotation = Quaternion.LookRotation(direction);
    }

    // ==========================================
    // DISTANCE CALCULATIONS
    // ==========================================

    public float Get2DPlanarDistance(Transform target)
    {
        if (twoDPlane == null || target == null)
            return Mathf.Infinity;

        Vector3 normal = twoDPlane.forward.normalized;

        Vector3 difference = target.position - transform.position;

        return Vector3.ProjectOnPlane(
            difference,
            normal
        ).magnitude;
    }

    public float GetDepthDifference(Transform target)
    {
        if (twoDPlane == null || target == null)
            return 0f;

        Vector3 normal = twoDPlane.forward.normalized;

        float enemyDepth = Vector3.Dot(
            transform.position - twoDPlane.position,
            normal
        );

        float targetDepth = Vector3.Dot(
            target.position - twoDPlane.position,
            normal
        );

        return Mathf.Abs(enemyDepth - targetDepth);
    }

    // ==========================================
    // MOVEMENT CONTROL
    // ==========================================

    public void SetMovementEnabled(bool enabled)
    {
        movementEnabled = enabled;
    }
}

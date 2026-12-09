
using UnityEngine;

public class EnemyCombat : MonoBehaviour
{
    [Header("Basic Attack Settings")]
    [SerializeField] private float attackDamage = 20f;
    [SerializeField] private float attackRange = 1.8f;

    [Header("2D Attack Coverage")]
    [SerializeField] private float attackWidth2D = 1.4f;
    [SerializeField] private float attackHeight2D = 1.5f;
    [SerializeField] private float attackDepth2D = 0.8f;

    [Header("3D Attack Coverage")]
    [SerializeField] private float attackRadius3D = 1.8f;
    [SerializeField, Range(0f, 180f)]
    private float attackAngle3D = 100f;

    [Header("Ground Slam Settings")]
    [SerializeField] private float slamDamage = 30f;
    [SerializeField] private float slamWidth = 5f;
    [SerializeField] private float slamHeight = 4.5f;
    [SerializeField] private float slamDepth = 1.2f;

    [Header("Slam Origin")]
    [Tooltip("Optional: assign the moving enemy root if EnemyCombat is on a stationary parent.")]
    [SerializeField] private Transform slamOrigin;

    [Header("Slam Telegraph Visual")]
    [SerializeField] private GameObject slamTelegraphVisual;

    [Header("References")]
    [SerializeField] private Transform twoDPlane;

    [Header("Collision")]
    [SerializeField] private LayerMask playerLayer;

    private PerspectiveMode currentPerspective =
        PerspectiveMode.ThreeD;

    public PerspectiveMode CurrentPerspective => currentPerspective;
    public Transform TwoDPlane => twoDPlane;
    public float AttackRange => attackRange;
    public float AttackWidth2D => attackWidth2D;
    public float AttackHeight2D => attackHeight2D;
    public float AttackDepth2D => attackDepth2D;
    public float AttackRadius3D => attackRadius3D;
    public float AttackAngle3D => attackAngle3D;

    public float SlamWidth => slamWidth;
    public float SlamHeight => slamHeight;
    public float SlamDepth => slamDepth;

    public Vector3 CurrentFacingDirection
    {
        get
        {
            if (currentPerspective == PerspectiveMode.TwoD)
            {
                if (twoDPlane == null)
                    return Vector3.zero;

                return Get2DFacingDirection(twoDPlane.forward.normalized);
            }

            Vector3 direction = Vector3.ProjectOnPlane(
                transform.forward,
                Vector3.up);

            if (direction.sqrMagnitude < 0.001f)
                return Vector3.forward;

            return direction.normalized;
        }
    }

    private bool hasAttackedThisSwing;
    private bool hasSlammedThisAttack;

    private Transform SlamPositionTransform =>
        slamOrigin != null ? slamOrigin : transform;

    public void SetPerspective(PerspectiveMode mode)
    {
        currentPerspective = mode;
    }

    // ==========================================
    // BASIC ATTACK
    // ==========================================

    public void ExecuteAttack(Transform target)
    {
        if (!isActiveAndEnabled || target == null || hasAttackedThisSwing)
            return;

        hasAttackedThisSwing = true;

        if (currentPerspective == PerspectiveMode.TwoD)
            Perform2DAttack(target);
        else
            Perform3DAttack(target);
    }

    private void Perform2DAttack(Transform target)
    {
        if (twoDPlane == null)
        {
            Debug.LogError(
                "EnemyCombat: 2D Plane not assigned.",
                this);
            return;
        }

        Vector3 planeNormal = twoDPlane.forward.normalized;
        Vector3 facingDirection = Get2DFacingDirection(planeNormal);

        Quaternion boxRotation = Quaternion.LookRotation(
            planeNormal,
            Vector3.up);

        Vector3 attackCenter =
            transform.position +
            facingDirection * (attackRange * 0.5f) +
            twoDPlane.up * 0.5f;

        Vector3 halfExtents = new Vector3(
            attackWidth2D * 0.5f,
            attackHeight2D * 0.5f,
            attackDepth2D * 0.5f);

        Collider[] hits = Physics.OverlapBox(
            attackCenter,
            halfExtents,
            boxRotation,
            GetPlayerLayerMask(),
            QueryTriggerInteraction.Ignore);

        CheckForPlayerHit(hits, target, true, facingDirection);
    }

    private void Perform3DAttack(Transform target)
    {
        Vector3 facingDirection = Vector3.ProjectOnPlane(
            transform.forward,
            Vector3.up).normalized;

        if (facingDirection.sqrMagnitude < 0.001f)
            facingDirection = Vector3.forward;

        Vector3 attackCenter =
            transform.position +
            facingDirection * (attackRange * 0.5f) +
            Vector3.up * 0.5f;

        Collider[] hits = Physics.OverlapSphere(
            attackCenter,
            attackRadius3D,
            GetPlayerLayerMask(),
            QueryTriggerInteraction.Ignore);

        CheckForPlayerHit(hits, target, false, facingDirection);
    }

    // ==========================================
    // GROUND SLAM ATTACK
    // ==========================================

    public void ExecuteSlamAttack(Transform target)
    {
        if (!isActiveAndEnabled || target == null || hasSlammedThisAttack)
            return;

        if (twoDPlane == null)
        {
            Debug.LogError(
                "EnemyCombat: 2D Plane not assigned for slam.",
                this);
            return;
        }

        HideSlamTelegraph();

        hasSlammedThisAttack = true;

        PerformSlamAttack(target);
    }

    private void PerformSlamAttack(Transform target)
    {
        GetSlamAttackGeometry(
            target,
            out Vector3 attackCenter,
            out Quaternion attackRotation);

        Vector3 halfExtents = new Vector3(
            slamWidth * 0.5f,
            slamHeight * 0.5f,
            slamDepth * 0.5f);

        Collider[] hits = Physics.OverlapBox(
            attackCenter,
            halfExtents,
            attackRotation,
            GetPlayerLayerMask(),
            QueryTriggerInteraction.Ignore);

        CheckForPlayerHit(hits, target, slamDamage);

        Debug.Log(
            "Ground Slam executed. Origin: " +
            SlamPositionTransform.position +
            " | Hitbox centre: " + attackCenter,
            this);
    }

    // ==========================================
    // SHARED SLAM POSITION CALCULATION
    // ==========================================

    private void GetSlamAttackGeometry(
        Transform target,
        out Vector3 attackCenter,
        out Quaternion attackRotation)
    {
        Vector3 planeNormal = twoDPlane.forward.normalized;

        Vector3 planeRight = Vector3.ProjectOnPlane(
            twoDPlane.right,
            Vector3.up).normalized;

        Transform originTransform = SlamPositionTransform;

        Vector3 originPosition = originTransform.position;

        // Calculate the direction from the enemy to the player.
        Vector3 directionToPlayer = target != null
            ? target.position - originPosition
            : originTransform.forward;

        // Only use the horizontal direction along the gameplay plane.
        directionToPlayer = Vector3.ProjectOnPlane(
            directionToPlayer,
            planeNormal);

        float directionDot = Vector3.Dot(
            directionToPlayer,
            planeRight);

        float directionSign;

        if (Mathf.Abs(directionDot) > 0.05f)
        {
            directionSign = Mathf.Sign(directionDot);
        }
        else
        {
            // Fallback when enemy and player have almost identical
            // horizontal positions.
            Vector3 facing = Vector3.ProjectOnPlane(
                originTransform.forward,
                planeNormal);

            directionSign = Vector3.Dot(
                facing,
                planeRight) >= 0f ? 1f : -1f;
        }

        // Project the actual enemy origin onto the gameplay plane.
        Vector3 groundPosition = originPosition;

        float depth = Vector3.Dot(
            groundPosition - twoDPlane.position,
            planeNormal);

        groundPosition -= planeNormal * depth;

        // Position the centre of the slam rectangle halfway
        // along its length, extending from the enemy toward the player.
        groundPosition += planeRight *
                          directionSign *
                          (slamWidth * 0.5f);

        // Centre the tall hitbox vertically.
        attackCenter = groundPosition;
        attackCenter.y = twoDPlane.position.y + slamHeight * 0.5f;

        attackRotation = Quaternion.LookRotation(
            planeNormal,
            Vector3.up);
    }

    // ==========================================
    // SLAM TELEGRAPH VISUAL
    // ==========================================

    public void ShowSlamTelegraph(Transform target)
    {
        if (slamTelegraphVisual == null)
        {
            Debug.LogWarning(
                "Slam Telegraph Visual is not assigned.",
                this);
            return;
        }

        slamTelegraphVisual.SetActive(true);

        UpdateSlamTelegraphVisual(target);
    }

    public void UpdateSlamTelegraphVisual(Transform target)
    {
        if (slamTelegraphVisual == null ||
            twoDPlane == null ||
            target == null)
            return;

        GetSlamAttackGeometry(
            target,
            out Vector3 attackCenter,
            out Quaternion attackRotation);

        // Put the visual on the ground while keeping
        // the same horizontal centre as the damage hitbox.
        Vector3 visualPosition = attackCenter;
        visualPosition.y = twoDPlane.position.y + 0.03f;

        slamTelegraphVisual.transform.SetPositionAndRotation(
            visualPosition,
            attackRotation);

        // The visual is slightly smaller than the actual hitbox.
        slamTelegraphVisual.transform.localScale = new Vector3(
            slamWidth * 0.7f,
            0.05f,
            slamDepth * 0.7f);
    }

    public void HideSlamTelegraph()
    {
        if (slamTelegraphVisual != null)
            slamTelegraphVisual.SetActive(false);
    }

    // ==========================================
    // DAMAGE DETECTION - BASIC ATTACKS
    // ==========================================

    private void CheckForPlayerHit(
        Collider[] hits,
        Transform target,
        bool isTwoD,
        Vector3 facingDirection)
    {
        foreach (Collider hit in hits)
        {
            if (hit == null || !IsTargetCollider(hit, target))
                continue;

            Vector3 directionToPlayer =
                hit.bounds.center - transform.position;

            if (isTwoD)
            {
                Vector3 planeNormal = twoDPlane.forward.normalized;

                float depthDifference = Mathf.Abs(Vector3.Dot(
                    directionToPlayer,
                    planeNormal));

                if (depthDifference > attackDepth2D * 0.5f)
                    continue;

                directionToPlayer = Vector3.ProjectOnPlane(
                    directionToPlayer,
                    planeNormal);
            }
            else
            {
                directionToPlayer = Vector3.ProjectOnPlane(
                    directionToPlayer,
                    Vector3.up);

                if (directionToPlayer.sqrMagnitude < 0.001f)
                    continue;

                float angle = Vector3.Angle(
                    facingDirection,
                    directionToPlayer.normalized);

                if (angle > attackAngle3D * 0.5f)
                    continue;
            }

            if (!TryGetDamageable(hit, target, out IDamageable damageable) ||
                damageable.IsDead)
                continue;

            damageable.TakeDamage(attackDamage);

            Debug.Log(
                "Enemy hit player for " + attackDamage + " damage.",
                this);

            return;
        }
    }

    // ==========================================
    // DAMAGE DETECTION - CUSTOM DAMAGE
    // ==========================================

    private void CheckForPlayerHit(
        Collider[] hits,
        Transform target,
        float damage)
    {
        foreach (Collider hit in hits)
        {
            if (hit == null || !IsTargetCollider(hit, target))
                continue;

            if (!TryGetDamageable(hit, target, out IDamageable damageable) ||
                damageable.IsDead)
                continue;

            damageable.TakeDamage(damage);

            Debug.Log(
                "Enemy hit player for " + damage + " damage.",
                this);

            return;
        }
    }

    private bool TryGetDamageable(
        Collider hit,
        Transform target,
        out IDamageable damageable)
    {
        damageable = null;

        MonoBehaviour[] hitComponents =
            hit.GetComponentsInParent<MonoBehaviour>();

        foreach (MonoBehaviour component in hitComponents)
        {
            if (component == null || !component.isActiveAndEnabled)
                continue;

            if (component is IDamageable receiver)
            {
                damageable = receiver;
                return true;
            }
        }

        MonoBehaviour[] targetComponents =
            target.GetComponentsInParent<MonoBehaviour>();

        foreach (MonoBehaviour component in targetComponents)
        {
            if (component == null || !component.isActiveAndEnabled)
                continue;

            if (component is IDamageable receiver)
            {
                damageable = receiver;
                return true;
            }
        }

        return false;
    }

    // ==========================================
    // HELPER METHODS
    // ==========================================

    private Vector3 Get2DFacingDirection(Vector3 planeNormal)
    {
        Vector3 facingDirection = Vector3.ProjectOnPlane(
            transform.forward,
            planeNormal);

        if (facingDirection.sqrMagnitude < 0.001f)
        {
            facingDirection = Vector3.ProjectOnPlane(
                twoDPlane.right,
                Vector3.up);
        }

        return facingDirection.normalized;
    }

    private int GetPlayerLayerMask()
    {
        return playerLayer.value == 0 ? ~0 : playerLayer.value;
    }

    private bool IsTargetCollider(
        Collider hit,
        Transform target)
    {
        return hit.transform == target ||
               hit.transform.IsChildOf(target);
    }

    // ==========================================
    // ATTACK RESET
    // ==========================================

    public void ResetAttack()
    {
        hasAttackedThisSwing = false;
    }

    public void ResetSlamAttack()
    {
        hasSlammedThisAttack = false;
    }

    // ==========================================
    // GIZMOS
    // ==========================================

    private void OnDrawGizmosSelected()
    {
        if (currentPerspective == PerspectiveMode.TwoD)
        {
            if (twoDPlane == null)
                return;

            Vector3 planeNormal = twoDPlane.forward.normalized;
            Vector3 facingDirection = Get2DFacingDirection(planeNormal);

            Vector3 center = transform.position +
                facingDirection * (attackRange * 0.5f) +
                twoDPlane.up * 0.5f;

            Gizmos.color = Color.yellow;

            Gizmos.matrix = Matrix4x4.TRS(
                center,
                Quaternion.LookRotation(planeNormal, Vector3.up),
                Vector3.one);

            Gizmos.DrawWireCube(
                Vector3.zero,
                new Vector3(
                    attackWidth2D,
                    attackHeight2D,
                    attackDepth2D));
        }
        else
        {
            Vector3 facingDirection = Vector3.ProjectOnPlane(
                transform.forward,
                Vector3.up).normalized;

            if (facingDirection.sqrMagnitude < 0.001f)
                facingDirection = Vector3.forward;

            Vector3 center = transform.position +
                facingDirection * (attackRange * 0.5f) +
                Vector3.up * 0.5f;

            Gizmos.color = Color.red;

            Gizmos.DrawWireSphere(
                center,
                attackRadius3D);
        }

        // Slam hitbox visualization.
        if (twoDPlane != null)
        {
            GetSlamAttackGeometry(
                null,
                out Vector3 center,
                out Quaternion rotation);

            Gizmos.color = Color.magenta;

            Matrix4x4 previousMatrix = Gizmos.matrix;

            Gizmos.matrix = Matrix4x4.TRS(
                center,
                rotation,
                Vector3.one);

            Gizmos.DrawWireCube(
                Vector3.zero,
                new Vector3(
                    slamWidth,
                    slamHeight,
                    slamDepth));

            Gizmos.matrix = previousMatrix;
        }

        Gizmos.matrix = Matrix4x4.identity;
    }
}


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

    [Header("Slam Telegraph Visual")]
    [SerializeField] private GameObject slamTelegraphVisual;

    [Header("References")]
    [SerializeField] private Transform twoDPlane;

    [Header("Collision")]
    [SerializeField] private LayerMask playerLayer;

    private PerspectiveMode currentPerspective =
        PerspectiveMode.ThreeD;

    private bool hasAttackedThisSwing;
    private bool hasSlammedThisAttack;

    public void SetPerspective(PerspectiveMode mode)
    {
        currentPerspective = mode;
    }

    // ==========================================
    // BASIC ATTACK
    // ==========================================

    public void ExecuteAttack(Transform target)
    {
        if (target == null || hasAttackedThisSwing)
            return;

        hasAttackedThisSwing = true;

        if (currentPerspective == PerspectiveMode.TwoD)
        {
            Perform2DAttack(target);
        }
        else
        {
            Perform3DAttack(target);
        }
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

        Quaternion boxRotation = Quaternion.LookRotation(
            planeNormal,
            Vector3.up);

        Vector3 planeRight = Vector3.ProjectOnPlane(
            twoDPlane.right,
            Vector3.up).normalized;

        Vector3 attackCenter =
            transform.position +
            planeRight * attackRange * 0.5f +
            Vector3.up * 0.5f;

        Vector3 halfExtents = new Vector3(
            attackWidth2D * 0.5f,
            attackHeight2D * 0.5f,
            attackDepth2D * 0.5f);

        Collider[] hits = Physics.OverlapBox(
            attackCenter,
            halfExtents,
            boxRotation,
            playerLayer,
            QueryTriggerInteraction.Ignore);

        CheckForPlayerHit(hits, target, attackDamage);
    }

    private void Perform3DAttack(Transform target)
    {
        Vector3 attackCenter =
            transform.position +
            transform.forward * attackRange * 0.5f +
            Vector3.up * 0.5f;

        Collider[] hits = Physics.OverlapSphere(
            attackCenter,
            attackRadius3D,
            playerLayer,
            QueryTriggerInteraction.Ignore);

        foreach (Collider hit in hits)
        {
            if (!IsTargetCollider(hit, target))
                continue;

            Vector3 direction = target.position - transform.position;
            direction.y = 0f;

            float angle = Vector3.Angle(
                transform.forward,
                direction);

            if (angle <= attackAngle3D * 0.5f)
            {
                ApplyPlayerDamage(target, attackDamage);
                return;
            }
        }
    }

    // ==========================================
    // GROUND SLAM ATTACK
    // ==========================================

    public void ExecuteSlamAttack(Transform target)
    {
        if (target == null || hasSlammedThisAttack)
            return;

        if (twoDPlane == null)
        {
            Debug.LogError(
                "EnemyCombat: 2D Plane not assigned for slam.",
                this);
            return;
        }

        // Hide the warning when the actual slam executes.
        HideSlamTelegraph();

        hasSlammedThisAttack = true;

        PerformSlamAttack(target);
    }

    private void PerformSlamAttack(Transform target)
    {
        Vector3 planeNormal = twoDPlane.forward.normalized;

        Vector3 planeRight = Vector3.ProjectOnPlane(
            twoDPlane.right,
            Vector3.up).normalized;

        float facingDirection = Vector3.Dot(
            transform.forward,
            planeRight);

        if (Mathf.Abs(facingDirection) < 0.01f)
        {
            facingDirection = Vector3.Dot(
                target.position - transform.position,
                planeRight);
        }

        float directionSign = Mathf.Sign(facingDirection);

        Vector3 attackCenter = transform.position;

        float currentDepth = Vector3.Dot(
            attackCenter - twoDPlane.position,
            planeNormal);

        attackCenter -= planeNormal * currentDepth;

        attackCenter += planeRight *
                        directionSign *
                        (slamWidth * 0.5f);

        attackCenter += Vector3.up * (slamHeight * 0.5f);

        Quaternion attackRotation = Quaternion.LookRotation(
            planeNormal,
            Vector3.up);

        Vector3 halfExtents = new Vector3(
            slamWidth * 0.5f,
            slamHeight * 0.5f,
            slamDepth * 0.5f);

        Collider[] hits = Physics.OverlapBox(
            attackCenter,
            halfExtents,
            attackRotation,
            playerLayer,
            QueryTriggerInteraction.Ignore);

        CheckForPlayerHit(hits, target, slamDamage);

        Debug.Log("Enemy performed Ground Slam!");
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
    if (slamTelegraphVisual == null || twoDPlane == null)
        return;

    Vector3 planeNormal = twoDPlane.forward.normalized;

    Vector3 planeRight = Vector3.ProjectOnPlane(
        twoDPlane.right,
        Vector3.up).normalized;

    float facingDirection = Vector3.Dot(
        transform.forward,
        planeRight);

    if (Mathf.Abs(facingDirection) < 0.01f && target != null)
    {
        facingDirection = Vector3.Dot(
            target.position - transform.position,
            planeRight);
    }

    float directionSign = Mathf.Sign(facingDirection);

    // Project the enemy onto the original 2D plane.
    Vector3 center = transform.position;

    float currentDepth = Vector3.Dot(
        center - twoDPlane.position,
        planeNormal);

    center -= planeNormal * currentDepth;

    // Position the warning zone in front of the enemy.
    center += planeRight *
              directionSign *
              (slamWidth * 0.5f);

    // Place the visual on the ground.
    center.y = twoDPlane.position.y + 0.03f;

    // Rotate it so it lies flat.
    slamTelegraphVisual.transform.SetPositionAndRotation(
        center,
        Quaternion.identity);

    // Visual only: 70% of the actual hitbox dimensions.
    slamTelegraphVisual.transform.localScale = new Vector3(
        slamWidth * 0.7f,
        0.05f,
        slamDepth * 0.7f);
}


    public void HideSlamTelegraph()
    {
        if (slamTelegraphVisual != null)
        {
            slamTelegraphVisual.SetActive(false);
        }
    }

    // ==========================================
    // DAMAGE DETECTION
    // ==========================================

    private void CheckForPlayerHit(
        Collider[] hits,
        Transform target,
        float damage)
    {
        foreach (Collider hit in hits)
        {
            if (IsTargetCollider(hit, target))
            {
                ApplyPlayerDamage(target, damage);
                return;
            }
        }
    }

    private bool IsTargetCollider(
        Collider hit,
        Transform target)
    {
        return hit.transform == target ||
               hit.transform.IsChildOf(target);
    }

    private void ApplyPlayerDamage(
        Transform target,
        float damage)
    {
        target.gameObject.SendMessage(
            "TakeDamage",
            damage,
            SendMessageOptions.DontRequireReceiver);

        Debug.Log(
            "Enemy hit player for " + damage + " damage.");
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
            Vector3 center =
                transform.position +
                transform.forward * attackRange * 0.5f +
                Vector3.up * 0.5f;

            Gizmos.color = Color.yellow;

            Gizmos.DrawWireCube(
                center,
                new Vector3(
                    attackWidth2D,
                    attackHeight2D,
                    attackDepth2D));
        }
        else
        {
            Vector3 center =
                transform.position +
                transform.forward * attackRange * 0.5f +
                Vector3.up * 0.5f;

            Gizmos.color = Color.red;

            Gizmos.DrawWireSphere(
                center,
                attackRadius3D);
        }

        // Slam hitbox visualization
        if (twoDPlane != null)
        {
            Vector3 normal = twoDPlane.forward.normalized;

            Vector3 right = Vector3.ProjectOnPlane(
                twoDPlane.right,
                Vector3.up).normalized;

            float facing = Vector3.Dot(
                transform.forward,
                right);

            if (Mathf.Abs(facing) < 0.01f)
                facing = 1f;

            float direction = Mathf.Sign(facing);

            Vector3 center = transform.position;

            float depth = Vector3.Dot(
                center - twoDPlane.position,
                normal);

            center -= normal * depth;

            center += right *
                      direction *
                      (slamWidth * 0.5f);

            center += Vector3.up * (slamHeight * 0.5f);

            Quaternion rotation = Quaternion.LookRotation(
                normal,
                Vector3.up);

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
    }
}


using UnityEngine;

/// <summary>
/// Displays the enemy's attack area during its telegraph state.
/// Supports basic attacks and ground slam attacks.
/// </summary>
public class EnemyAttackAreaVisuals : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private EnemyAIController enemyAI;
    [SerializeField] private EnemyCombat enemyCombat;

    [Header("Attack Area")]
    [SerializeField]
    private CombatAreaIndicator attackAreaIndicatorPrefab;

    [SerializeField] private float groundOffset = 0.03f;

    [SerializeField, Range(8, 64)]
    private int sectorSegments = 32;

    [Header("Slam Visual")]
    [SerializeField] private float slamVisualThickness = 0.05f;

    private CombatAreaIndicator attackAreaIndicator;

    private bool isShowing;
    private EnemyAIState displayedState;
    private PerspectiveMode displayedPerspective;

    private void Awake()
    {
        if (enemyAI == null)
            enemyAI = GetComponent<EnemyAIController>();

        if (enemyCombat == null)
            enemyCombat = GetComponent<EnemyCombat>();

        if (attackAreaIndicatorPrefab != null)
        {
            attackAreaIndicator = Instantiate(
                attackAreaIndicatorPrefab);

            attackAreaIndicator.name =
                "EnemyAttackAreaIndicator";

            attackAreaIndicator.Hide();
        }
    }

    private void OnEnable()
    {
        if (enemyAI != null)
            enemyAI.StateChanged += HandleStateChanged;
    }

    private void Start()
    {
        if (enemyAI != null)
            HandleStateChanged(enemyAI.CurrentState);
    }

    private void LateUpdate()
    {
        if (!isShowing || enemyCombat == null)
            return;

        // Update the indicator position and facing every frame.
        UpdateTelegraphArea();
    }

    private void OnDisable()
    {
        if (enemyAI != null)
            enemyAI.StateChanged -= HandleStateChanged;

        HideTelegraphArea();
    }

    private void OnDestroy()
    {
        if (attackAreaIndicator != null)
            Destroy(attackAreaIndicator.gameObject);
    }

    private void HandleStateChanged(EnemyAIState state)
    {
        if (state == EnemyAIState.Telegraph ||
            state == EnemyAIState.SlamTelegraph)
        {
            displayedState = state;
            ShowTelegraphArea();
        }
        else
        {
            HideTelegraphArea();
        }
    }

    private void ShowTelegraphArea()
    {
        if (enemyCombat == null ||
            attackAreaIndicator == null)
            return;

        isShowing = true;

        displayedPerspective = enemyCombat.CurrentPerspective;

        UpdateTelegraphArea();
    }

    private void UpdateTelegraphArea()
    {
        if (displayedState == EnemyAIState.SlamTelegraph)
        {
            ShowSlamAttackArea();
            return;
        }

        if (enemyCombat.CurrentPerspective == PerspectiveMode.TwoD)
        {
            Show2DAttackArea();
        }
        else
        {
            Show3DAttackArea();
        }
    }

    /// <summary>
    /// Displays the enemy's rectangular 2D basic attack area.
    /// </summary>
    private void Show2DAttackArea()
    {
        Transform plane = enemyCombat.TwoDPlane;

        if (plane == null)
        {
            Debug.LogWarning(
                "EnemyAttackAreaVisuals requires a 2D Plane.",
                this);

            HideTelegraphArea();
            return;
        }

        Vector3 facingDirection =
            enemyCombat.CurrentFacingDirection;

        Vector3 center = transform.position +
            facingDirection * (enemyCombat.AttackRange * 0.5f) +
            plane.up * 0.5f;

        Vector3 size = new Vector3(
            enemyCombat.AttackWidth2D,
            enemyCombat.AttackHeight2D,
            enemyCombat.AttackDepth2D);

        Quaternion rotation = Quaternion.LookRotation(
            plane.forward.normalized,
            Vector3.up);

        attackAreaIndicator.ShowBox(
            center,
            rotation,
            size);
    }

    /// <summary>
    /// Displays the enemy's approximate 3D basic attack danger zone.
    /// </summary>
    private void Show3DAttackArea()
    {
        Vector3 facingDirection =
            enemyCombat.CurrentFacingDirection;

        Vector3 center = transform.position +
            Vector3.up * groundOffset;

        float radius =
            enemyCombat.AttackRange * 0.5f +
            enemyCombat.AttackRadius3D;

        attackAreaIndicator.ShowSector(
            center,
            facingDirection,
            Vector3.up,
            radius,
            enemyCombat.AttackAngle3D,
            sectorSegments);
    }

    /// <summary>
    /// Displays the ground slam warning area.
    /// The indicator is projected onto the 2D plane,
    /// regardless of the current player perspective.
    /// </summary>
    private void ShowSlamAttackArea()
    {
        Transform plane = enemyCombat.TwoDPlane;

        if (plane == null)
        {
            Debug.LogWarning(
                "EnemyAttackAreaVisuals: 2D Plane not assigned.",
                this);

            HideTelegraphArea();
            return;
        }

        Vector3 planeNormal = plane.forward.normalized;

        Vector3 planeRight = Vector3.ProjectOnPlane(
            plane.right,
            Vector3.up).normalized;

        Vector3 facingDirection =
            enemyCombat.CurrentFacingDirection;

        float facing = Vector3.Dot(
            facingDirection,
            planeRight);

        if (Mathf.Abs(facing) < 0.01f)
            facing = 1f;

        float directionSign = Mathf.Sign(facing);

        // Project the enemy position onto the ground plane.
        Vector3 center = transform.position;

        float depth = Vector3.Dot(
            center - plane.position,
            planeNormal);

        center -= planeNormal * depth;

        // Move the warning area in front of the enemy.
        center += planeRight *
                  directionSign *
                  (enemyCombat.SlamWidth * 0.5f);

        // Keep the visual just above the ground.
        center.y = plane.position.y + groundOffset;

        Quaternion rotation = Quaternion.LookRotation(
            planeNormal,
            Vector3.up);

        // A thin rectangular warning area.
        Vector3 size = new Vector3(
            enemyCombat.SlamWidth,
            slamVisualThickness,
            enemyCombat.SlamDepth);

        attackAreaIndicator.ShowBox(
            center,
            rotation,
            size);
    }

    private void HideTelegraphArea()
    {
        isShowing = false;

        if (attackAreaIndicator != null)
            attackAreaIndicator.Hide();
    }
}

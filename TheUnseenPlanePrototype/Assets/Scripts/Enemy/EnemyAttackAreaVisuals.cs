
using UnityEngine;

/// <summary>
/// Displays the enemy's attack area during its telegraph state.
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

    private CombatAreaIndicator attackAreaIndicator;

    private bool isShowing;
    private PerspectiveMode displayedPerspective;

    private void Awake()
    {
        if (enemyAI == null)
        {
            enemyAI = GetComponent<EnemyAIController>();
        }

        if (enemyCombat == null)
        {
            enemyCombat = GetComponent<EnemyCombat>();
        }

        if (attackAreaIndicatorPrefab != null)
        {
            attackAreaIndicator = Instantiate(attackAreaIndicatorPrefab);

            attackAreaIndicator.name = "EnemyAttackAreaIndicator";

            attackAreaIndicator.Hide();
        }
    }

    private void OnEnable()
    {
        if (enemyAI != null)
        {
            enemyAI.StateChanged += HandleStateChanged;
        }
    }

    private void Start()
    {
        if (enemyAI != null && enemyAI.CurrentState == EnemyAIState.Telegraph)
        {
            ShowTelegraphArea();
        }
    }

    private void LateUpdate()
    {
        if (!isShowing || enemyCombat == null)
        {
            return;
        }

        // Refresh the indicator if the player changes perspective
        // while the enemy is preparing an attack
        if (displayedPerspective != enemyCombat.CurrentPerspective)
        {
            ShowTelegraphArea();
        }
    }

    private void OnDisable()
    {
        if (enemyAI != null)
        {
            enemyAI.StateChanged -= HandleStateChanged;
        }

        HideTelegraphArea();
    }

    private void OnDestroy()
    {
        if (attackAreaIndicator != null)
        {
            Destroy(attackAreaIndicator.gameObject);
        }
    }

    /// <summary>
    /// Responds to changes in the enemy's AI state.
    /// </summary>
    /// <param name="state">The newly assigned enemy AI state.</param>
    private void HandleStateChanged(EnemyAIState state)
    {
        if (state == EnemyAIState.Telegraph)
        {
            ShowTelegraphArea();
        }
        else
        {
            HideTelegraphArea();
        }
    }

    /// <summary>
    /// Displays the appropriate attack area for the current perspective.
    /// </summary>
    private void ShowTelegraphArea()
    {
        if (enemyCombat == null || attackAreaIndicator == null)
        {
            return;
        }

        displayedPerspective = enemyCombat.CurrentPerspective;

        if (displayedPerspective == PerspectiveMode.TwoD)
        {
            Show2DAttackArea();
        }
        else
        {
            Show3DAttackArea();
        }

        isShowing = true;
    }

    /// <summary>
    /// Displays the enemy's rectangular 2D attack area.
    /// </summary>
    private void Show2DAttackArea()
    {
        Transform plane = enemyCombat.TwoDPlane;

        if (plane == null)
        {
            Debug.LogWarning("EnemyAttackAreaVisuals requires a 2D Plane.", this);

            HideTelegraphArea();
            return;
        }

        Vector3 facingDirection = enemyCombat.CurrentFacingDirection;

        // Match the attack center used by EnemyCombat
        Vector3 center = transform.position +
            facingDirection * (enemyCombat.AttackRange * 0.5f) +
            plane.up * 0.5f;

        // Match the dimensions used by the 2D overlap box
        Vector3 size = new Vector3(
            enemyCombat.AttackWidth2D,
            enemyCombat.AttackHeight2D,
            enemyCombat.AttackDepth2D);

        Quaternion rotation = Quaternion.LookRotation(plane.forward.normalized, Vector3.up);

        attackAreaIndicator.ShowBox(center, rotation, size);
    }

    /// <summary>
    /// Displays the enemy's approximate 3D attack danger zone.
    /// </summary>
    private void Show3DAttackArea()
    {
        Vector3 facingDirection = enemyCombat.CurrentFacingDirection;

        // Project the attack onto the ground plane
        Vector3 center = transform.position + Vector3.up * groundOffset;

        // Account for the forward offset of the enemy's overlap sphere
        float radius = enemyCombat.AttackRange * 0.5f + enemyCombat.AttackRadius3D;

        attackAreaIndicator.ShowSector(
            center,
            facingDirection,
            Vector3.up,
            radius,
            enemyCombat.AttackAngle3D,
            sectorSegments);
    }

    /// <summary>
    /// Hides the enemy's attack-area indicator.
    /// </summary>
    private void HideTelegraphArea()
    {
        isShowing = false;

        if (attackAreaIndicator != null)
        {
            attackAreaIndicator.Hide();
        }
    }
}

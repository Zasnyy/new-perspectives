
using UnityEngine;

/// <summary>
/// Displays the enemy's attack area during basic attack telegraphs.
/// Ground slam warnings are handled separately by EnemyCombat.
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

    private void Awake()
    {
        if (enemyAI == null)
            enemyAI = GetComponent<EnemyAIController>();

        if (enemyCombat == null)
            enemyCombat = GetComponent<EnemyCombat>();

        if (attackAreaIndicatorPrefab != null)
        {
            attackAreaIndicator = Instantiate(
                attackAreaIndicatorPrefab
            );

            attackAreaIndicator.name =
                "EnemyAttackAreaIndicator";

            attackAreaIndicator.Hide();
        }
        else
        {
            Debug.LogError(
                "EnemyAttackAreaVisuals: Attack Area Indicator Prefab is missing.",
                this
            );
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

        UpdateBasicAttackArea();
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
        // Only show the orange indicator for basic attacks.
        if (state == EnemyAIState.Telegraph || state == EnemyAIState.StaggerTelegraph)
        {
            ShowTelegraphArea();
        }
        else
        {
            // This also hides the orange indicator during
            // SlamTelegraph and SlamAttack.
            HideTelegraphArea();
        }
    }

    private void ShowTelegraphArea()
    {
        if (enemyCombat == null ||
            attackAreaIndicator == null)
            return;

        isShowing = true;

        UpdateBasicAttackArea();
    }

    private void UpdateBasicAttackArea()
    {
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
                this
            );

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
            enemyCombat.AttackDepth2D
        );

        Quaternion rotation = Quaternion.LookRotation(
            plane.forward.normalized,
            Vector3.up
        );

        attackAreaIndicator.ShowBox(
            center,
            rotation,
            size
        );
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
            sectorSegments
        );
    }

    /// <summary>
    /// Hides the basic attack indicator.
    /// </summary>
    private void HideTelegraphArea()
    {
        isShowing = false;

        if (attackAreaIndicator != null)
            attackAreaIndicator.Hide();
    }
}

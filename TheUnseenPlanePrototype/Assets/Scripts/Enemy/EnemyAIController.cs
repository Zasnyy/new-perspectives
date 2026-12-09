
using System;
using UnityEngine;

public enum EnemyAIState
{
    Idle,
    Chase,
    Telegraph,
    Attack,
    SlamTelegraph,
    SlamAttack,
    StaggerTelegraph,
    StaggerAttack,
    Parried,
    Recovery,
    Dead
}

public class EnemyAIController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private EnemyDetection detection;
    [SerializeField] private EnemyMovement movement;
    [SerializeField] private EnemyCombat combat;
    [SerializeField] private EnemyHealth health;

    [Header("Attack Configuration")]
    [SerializeField] private bool enableGroundSlam = true;
    [SerializeField] private bool enableStaggerAttack = true;

    [Header("Basic Attack Timing")]
    [SerializeField] private float telegraphDuration = 0.7f;
    [SerializeField] private float attackDuration = 0.2f;
    [SerializeField] private float recoveryDuration = 1.3f;

    [Header("Basic Attack Range")]
    [SerializeField] private float attackRange = 1.8f;

    [Header("2D Alignment")]
    [SerializeField] private float maximumAttackDepthDifference = 0.3f;

    [Header("Ground Slam Settings")]
    [SerializeField] private float slamTriggerRange = 5f;
    [SerializeField] private float slamTelegraphDuration = 1.2f;
    [SerializeField] private float slamAttackDuration = 0.3f;
    [SerializeField] private float slamCooldown = 6f;

    [Header("Stagger Attack Settings")]
    [SerializeField] private float staggerTriggerRange = 2.5f;
    [SerializeField] private float staggerTelegraphDuration = 0.8f;
    [SerializeField] private float staggerAttackDuration = 0.25f;
    [SerializeField] private float staggerCooldown = 8f;

    [Header("Parry Settings")]
    [SerializeField] private float parriedDuration = 2f;

    private EnemyAIState currentState = EnemyAIState.Idle;

    private float stateTimer;
    private float nextSlamTime;
    private float nextStaggerTime;

    private Transform target;

    private bool slamExecuted;
    private bool staggerExecuted;

    public EnemyAIState CurrentState => currentState;

    public event Action<EnemyAIState> StateChanged;

    private void Awake()
    {
        if (detection == null)
            detection = GetComponent<EnemyDetection>();

        if (movement == null)
            movement = GetComponent<EnemyMovement>();

        if (combat == null)
            combat = GetComponent<EnemyCombat>();

        if (health == null)
            health = GetComponent<EnemyHealth>();
    }

    private void Update()
    {
        if (health != null && health.IsDead)
            ChangeState(EnemyAIState.Dead);

        if (currentState == EnemyAIState.Dead)
            return;

        // Keep enemy depth aligned with the player in 2D,
        // regardless of the current AI state or movement lock.
        if (movement != null && detection != null)
        {
            movement.AlignDepthToTarget(detection.Player);
        }

        switch (currentState)
        {
            case EnemyAIState.Idle:
                UpdateIdle();
                break;

            case EnemyAIState.Chase:
                UpdateChase();
                break;

            case EnemyAIState.Telegraph:
                UpdateTelegraph();
                break;

            case EnemyAIState.Attack:
                UpdateAttack();
                break;

            case EnemyAIState.SlamTelegraph:
                UpdateSlamTelegraph();
                break;

            case EnemyAIState.SlamAttack:
                UpdateSlamAttack();
                break;

            case EnemyAIState.StaggerTelegraph:
                UpdateStaggerTelegraph();
                break;

            case EnemyAIState.StaggerAttack:
                UpdateStaggerAttack();
                break;

            case EnemyAIState.Parried:
                UpdateParried();
                break;

            case EnemyAIState.Recovery:
                UpdateRecovery();
                break;
        }
    }

    // ==========================================
    // PARRY
    // ==========================================

    public bool TryParry()
    {
        if (currentState != EnemyAIState.Telegraph &&
            currentState != EnemyAIState.StaggerTelegraph)
        {
            return false;
        }

        Debug.Log("Enemy attack parried!");

        ChangeState(EnemyAIState.Parried);

        return true;
    }

    private void UpdateParried()
    {
        stateTimer += Time.deltaTime;

        if (stateTimer >= parriedDuration)
        {
            ChangeState(EnemyAIState.Recovery);
        }
    }

    // ==========================================
    // IDLE AND CHASE
    // ==========================================

    private void UpdateIdle()
    {
        if (detection == null)
            return;

        if (detection.CanDetectPlayer())
        {
            target = detection.Player;
            ChangeState(EnemyAIState.Chase);
        }
    }

    private void UpdateChase()
    {
        if (target == null)
        {
            ChangeState(EnemyAIState.Idle);
            return;
        }

        if (detection.ShouldLoseTarget())
        {
            target = null;
            ChangeState(EnemyAIState.Idle);
            return;
        }

        if (movement == null)
            return;

        movement.MoveTowards(target);

        float distance = GetAttackDistance();

        if (enableGroundSlam &&
            distance <= slamTriggerRange &&
            Time.time >= nextSlamTime)
        {
            movement.FaceTarget(target);
            ChangeState(EnemyAIState.SlamTelegraph);
            return;
        }

        if (enableStaggerAttack &&
            distance <= staggerTriggerRange &&
            Time.time >= nextStaggerTime)
        {
            movement.FaceTarget(target);
            ChangeState(EnemyAIState.StaggerTelegraph);
            return;
        }

        bool canAttack = distance <= attackRange;

        if (movement.CurrentPerspective == PerspectiveMode.TwoD)
        {
            canAttack &= movement.GetDepthDifference(target)
                         <= maximumAttackDepthDifference;
        }

        if (canAttack)
        {
            movement.FaceTarget(target);
            ChangeState(EnemyAIState.Telegraph);
        }
    }

    // ==========================================
    // BASIC ATTACK
    // ==========================================

    private void UpdateTelegraph()
    {
        stateTimer += Time.deltaTime;

        if (stateTimer >= telegraphDuration)
        {
            ChangeState(EnemyAIState.Attack);
        }
    }

    private void UpdateAttack()
    {
        if (stateTimer <= 0f)
        {
            if (combat != null && target != null)
                combat.ExecuteAttack(target);
        }

        stateTimer += Time.deltaTime;

        if (stateTimer >= attackDuration)
        {
            ChangeState(EnemyAIState.Recovery);
        }
    }

    // ==========================================
    // GROUND SLAM
    // ==========================================

    private void UpdateSlamTelegraph()
    {
        if (target != null && movement != null)
            movement.FaceTarget(target);

        if (combat != null)
            combat.UpdateSlamTelegraphVisual(target);

        stateTimer += Time.deltaTime;

        if (stateTimer >= slamTelegraphDuration)
        {
            ChangeState(EnemyAIState.SlamAttack);
        }
    }

    private void UpdateSlamAttack()
    {
        if (!slamExecuted)
        {
            if (combat != null && target != null)
                combat.ExecuteSlamAttack(target);

            slamExecuted = true;
        }

        stateTimer += Time.deltaTime;

        if (stateTimer >= slamAttackDuration)
        {
            ChangeState(EnemyAIState.Recovery);
        }
    }

    // ==========================================
    // STAGGER ATTACK
    // ==========================================

    private void UpdateStaggerTelegraph()
    {
        if (target != null && movement != null)
            movement.FaceTarget(target);

        stateTimer += Time.deltaTime;

        if (stateTimer >= staggerTelegraphDuration)
        {
            ChangeState(EnemyAIState.StaggerAttack);
        }
    }

    private void UpdateStaggerAttack()
    {
        if (!staggerExecuted)
        {
            if (combat != null && target != null)
                combat.ExecuteStaggerAttack(target);

            staggerExecuted = true;
        }

        stateTimer += Time.deltaTime;

        if (stateTimer >= staggerAttackDuration)
        {
            ChangeState(EnemyAIState.Recovery);
        }
    }

    // ==========================================
    // RECOVERY
    // ==========================================

    private void UpdateRecovery()
    {
        stateTimer += Time.deltaTime;

        if (stateTimer >= recoveryDuration)
        {
            if (combat != null)
            {
                combat.ResetAttack();
                combat.ResetSlamAttack();
                combat.ResetStaggerAttack();
            }

            if (target == null || detection.ShouldLoseTarget())
            {
                target = null;
                ChangeState(EnemyAIState.Idle);
            }
            else
            {
                ChangeState(EnemyAIState.Chase);
            }
        }
    }

    // ==========================================
    // DISTANCE
    // ==========================================

    private float GetAttackDistance()
    {
        if (target == null || movement == null)
            return Mathf.Infinity;

        if (movement.CurrentPerspective == PerspectiveMode.TwoD)
            return movement.Get2DPlanarDistance(target);

        Vector3 difference = target.position - transform.position;
        difference.y = 0f;

        return difference.magnitude;
    }

    // ==========================================
    // STATE MANAGEMENT
    // ==========================================

    private void ChangeState(EnemyAIState newState)
    {
        if (currentState == newState)
            return;

        if (currentState == EnemyAIState.SlamTelegraph &&
            newState != EnemyAIState.SlamTelegraph)
        {
            if (combat != null)
                combat.HideSlamTelegraph();
        }

        currentState = newState;
        stateTimer = 0f;

        switch (newState)
        {
            case EnemyAIState.Idle:
            case EnemyAIState.Chase:
            case EnemyAIState.Recovery:

                if (movement != null)
                    movement.SetMovementEnabled(true);

                break;

            case EnemyAIState.Telegraph:
            case EnemyAIState.Attack:
            case EnemyAIState.SlamTelegraph:
            case EnemyAIState.SlamAttack:
            case EnemyAIState.StaggerTelegraph:
            case EnemyAIState.StaggerAttack:
            case EnemyAIState.Parried:

                if (movement != null)
                    movement.SetMovementEnabled(false);

                break;
        }

        if (newState == EnemyAIState.SlamTelegraph)
        {
            nextSlamTime = Time.time + slamCooldown;
            slamExecuted = false;

            if (combat != null)
                combat.ShowSlamTelegraph(target);
        }

        if (newState == EnemyAIState.StaggerTelegraph)
        {
            nextStaggerTime = Time.time + staggerCooldown;
            staggerExecuted = false;
        }

        Debug.Log("Enemy state changed to: " + newState);

        StateChanged?.Invoke(newState);
    }
}

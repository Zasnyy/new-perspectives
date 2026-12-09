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

    private EnemyAIState currentState = EnemyAIState.Idle;

    private float stateTimer;
    private float nextSlamTime;

    private Transform target;

    private bool slamExecuted;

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
        {
            ChangeState(EnemyAIState.Dead);
        }

        if (currentState == EnemyAIState.Dead)
            return;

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

            case EnemyAIState.Recovery:
                UpdateRecovery();
                break;
        }
    }

    // ==========================================
    // IDLE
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

    // ==========================================
    // CHASE
    // ==========================================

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

        // Prioritize ground slam when available.

        if (distance <= slamTriggerRange &&
            Time.time >= nextSlamTime)
        {
            movement.FaceTarget(target);

            ChangeState(EnemyAIState.SlamTelegraph);
            return;
        }

        // Existing basic attack logic.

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
            {
                combat.ExecuteAttack(target);
            }
        }

        stateTimer += Time.deltaTime;

        if (stateTimer >= attackDuration)
        {
            ChangeState(EnemyAIState.Recovery);
        }
    }

    // ==========================================
    // GROUND SLAM TELEGRAPH
    // ==========================================

    private void UpdateSlamTelegraph()
    {
        // Keep the enemy facing the player.

        if (target != null && movement != null)
        {
            movement.FaceTarget(target);
        }

        // Keep the red visual aligned with the actual hitbox.

        if (combat != null)
        {
            combat.UpdateSlamTelegraphVisual(target);
        }

        stateTimer += Time.deltaTime;

        if (stateTimer >= slamTelegraphDuration)
        {
            ChangeState(EnemyAIState.SlamAttack);
        }
    }

    // ==========================================
    // GROUND SLAM ATTACK
    // ==========================================

    private void UpdateSlamAttack()
    {
        if (!slamExecuted)
        {
            if (combat != null && target != null)
            {
                combat.ExecuteSlamAttack(target);
            }

            slamExecuted = true;
        }

        stateTimer += Time.deltaTime;

        if (stateTimer >= slamAttackDuration)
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
    // ATTACK DISTANCE
    // ==========================================

    private float GetAttackDistance()
    {
        if (target == null || movement == null)
            return Mathf.Infinity;

        if (movement.CurrentPerspective == PerspectiveMode.TwoD)
        {
            return movement.Get2DPlanarDistance(target);
        }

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

        // Hide the visual whenever we leave the telegraph state.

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

                if (movement != null)
                    movement.SetMovementEnabled(false);

                break;

            case EnemyAIState.SlamTelegraph:

                if (movement != null)
                    movement.SetMovementEnabled(false);

                // Start cooldown.

                nextSlamTime = Time.time + slamCooldown;

                slamExecuted = false;

                // Show the red warning block.

                if (combat != null)
                    combat.ShowSlamTelegraph(target);

                break;

            case EnemyAIState.SlamAttack:

                if (movement != null)
                    movement.SetMovementEnabled(false);

                break;

            case EnemyAIState.Dead:

                if (movement != null)
                    movement.SetMovementEnabled(false);

                if (combat != null)
                    combat.HideSlamTelegraph();

                break;
        }

        Debug.Log("Enemy state changed to: " + newState);

        StateChanged?.Invoke(newState);
    }
}

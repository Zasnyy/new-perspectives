
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Handles weapon-based player combat and parrying in both perspectives.
/// </summary>
[RequireComponent(typeof(WeaponController))]
public class PlayerCombat : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerInputReader inputReader;
    [SerializeField] private PlayerMovementController playerMovement;
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private WeaponController weaponController;
    [SerializeField] private Transform twoDPlane;

    [Header("Attack Settings")]
    [SerializeField] private LayerMask targetLayers = ~0;

    private readonly HashSet<int> hitTargets = new HashSet<int>();

    private float nextAttackTime;
    private bool combatLocked;
    private bool isAttacking;

    private Coroutine attackRoutine;

    public bool IsAttacking => isAttacking;

    public WeaponData CurrentWeapon =>
        weaponController != null
            ? weaponController.CurrentWeapon
            : null;

    public Transform TwoDPlane => twoDPlane;

    public bool CanAttack =>
        !combatLocked &&
        !isAttacking &&
        CurrentWeapon != null &&
        (playerMovement == null ||
         !playerMovement.IsMovementLocked) &&
        (playerHealth == null ||
         !playerHealth.IsDead) &&
        Time.time >= nextAttackTime;

    public event Action AttackPerformed;
    public event Action<WeaponData, PerspectiveMode> AttackStarted;
    public event Action<WeaponData> AttackFinished;
    public event Action AttackCancelled;
    public event Action<MonoBehaviour> TargetHit;

    private void Awake()
    {
        if (inputReader == null)
            inputReader = GetComponent<PlayerInputReader>();

        if (playerMovement == null)
            playerMovement = GetComponent<PlayerMovementController>();

        if (playerHealth == null)
            playerHealth = GetComponent<PlayerHealth>();

        if (weaponController == null)
            weaponController = GetComponent<WeaponController>();
    }

    private void Start()
    {
        if (weaponController == null)
        {
            Debug.LogError(
                "PlayerCombat requires a WeaponController.",
                this);

            enabled = false;
            return;
        }

        if (weaponController.CurrentWeapon == null)
        {
            Debug.LogWarning(
                "No starting weapon is equipped.",
                this);
        }
    }

    private void Update()
    {
        if (inputReader != null &&
            inputReader.AttackPressedThisFrame)
        {
            TryAttack();
        }
    }

    public bool TryAttack()
    {
        if (!CanAttack)
            return false;

        WeaponData weapon = CurrentWeapon;

        PerspectiveMode attackPerspective =
            playerMovement != null
                ? playerMovement.CurrentPerspective
                : PerspectiveMode.ThreeD;

        if (attackPerspective == PerspectiveMode.TwoD &&
            twoDPlane == null)
        {
            Debug.LogError(
                "PlayerCombat requires the 2D Plane in 2D perspective.",
                this);

            return false;
        }

        Vector3 attackDirection = GetFacingDirection(
            attackPerspective);

        if (attackDirection.sqrMagnitude < 0.001f)
            return false;

        hitTargets.Clear();

        // Check for a parry immediately when J is pressed.
        // A successful parry adds the enemy to hitTargets so
        // this same swing cannot also damage that enemy.
        TryParryInAttackArea(
            weapon,
            attackPerspective,
            attackDirection);

        isAttacking = true;

        float attackDuration =
            weapon.AttackStartupDuration +
            weapon.AttackActiveDuration +
            weapon.AttackRecoveryDuration;

        nextAttackTime = Time.time + Mathf.Max(
            weapon.AttackCooldown,
            attackDuration);

        AttackPerformed?.Invoke();
        AttackStarted?.Invoke(weapon, attackPerspective);

        attackRoutine = StartCoroutine(
            ExecuteAttack(
                weapon,
                attackPerspective,
                attackDirection));

        return true;
    }

    private void TryParryInAttackArea(
        WeaponData weapon,
        PerspectiveMode perspective,
        Vector3 facingDirection)
    {
        Collider[] hits;

        if (perspective == PerspectiveMode.TwoD)
        {
            Vector3 attackCenter = transform.position +
                facingDirection * (weapon.AttackRange2D * 0.5f) +
                twoDPlane.up * weapon.AttackHeightOffset2D;

            Vector3 halfExtents = new Vector3(
                weapon.AttackRange2D * 0.5f,
                weapon.AttackHeight2D * 0.5f,
                weapon.AttackDepth2D * 0.5f);

            hits = Physics.OverlapBox(
                attackCenter,
                halfExtents,
                twoDPlane.rotation,
                targetLayers,
                QueryTriggerInteraction.Ignore);
        }
        else
        {
            Vector3 boxSize = weapon.AttackBoxSize3D;

            Quaternion boxRotation = Quaternion.LookRotation(
                facingDirection,
                Vector3.up);

            Vector3 attackCenter = transform.position +
                facingDirection * (boxSize.z * 0.5f) +
                Vector3.up * weapon.AttackHeightOffset3D;

            hits = Physics.OverlapBox(
                attackCenter,
                boxSize * 0.5f,
                boxRotation,
                targetLayers,
                QueryTriggerInteraction.Ignore);
        }

        foreach (Collider hit in hits)
        {
            if (!TryGetDamageable(
                hit,
                out MonoBehaviour targetComponent,
                out IDamageable damageable))
            {
                continue;
            }

            if (damageable.IsDead)
                continue;

            Vector3 directionToTarget =
                targetComponent.transform.position - transform.position;

            float maximumAngle;

            if (perspective == PerspectiveMode.TwoD)
            {
                Vector3 planeNormal = twoDPlane.forward.normalized;

                float depthDifference = Mathf.Abs(Vector3.Dot(
                    directionToTarget,
                    planeNormal));

                if (depthDifference > weapon.AttackDepth2D * 0.5f)
                    continue;

                directionToTarget = Vector3.ProjectOnPlane(
                    directionToTarget,
                    planeNormal);

                maximumAngle = weapon.AttackAngle2D;
            }
            else
            {
                directionToTarget = Vector3.ProjectOnPlane(
                    directionToTarget,
                    Vector3.up);

                maximumAngle = weapon.AttackAngle3D;
            }

            if (directionToTarget.sqrMagnitude < 0.001f)
                continue;

            float angle = Vector3.Angle(
                facingDirection,
                directionToTarget.normalized);

            if (angle > maximumAngle * 0.5f)
                continue;

            EnemyAIController enemyAI =
                targetComponent.GetComponentInParent<EnemyAIController>();

            if (enemyAI == null)
                continue;

            if (enemyAI.TryParry())
            {
                hitTargets.Add(targetComponent.GetInstanceID());

                Debug.Log(
                    "Successful parry! Enemy stunned.",
                    this);
            }
        }
    }

    private IEnumerator ExecuteAttack(
        WeaponData weapon,
        PerspectiveMode perspective,
        Vector3 attackDirection)
    {
        if (weapon.AttackStartupDuration > 0f)
        {
            yield return new WaitForSeconds(
                weapon.AttackStartupDuration);
        }

        float activeEndTime = Time.time +
            Mathf.Max(0.01f, weapon.AttackActiveDuration);

        do
        {
            if (perspective == PerspectiveMode.TwoD)
                Perform2DAttack(weapon, attackDirection);
            else
                Perform3DAttack(weapon, attackDirection);

            yield return null;
        }
        while (Time.time < activeEndTime && !combatLocked);

        if (weapon.AttackRecoveryDuration > 0f)
        {
            yield return new WaitForSeconds(
                weapon.AttackRecoveryDuration);
        }

        isAttacking = false;
        attackRoutine = null;

        AttackFinished?.Invoke(weapon);
    }

    private void Perform2DAttack(
        WeaponData weapon,
        Vector3 facingDirection)
    {
        Vector3 attackCenter = transform.position +
            facingDirection * (weapon.AttackRange2D * 0.5f) +
            twoDPlane.up * weapon.AttackHeightOffset2D;

        Vector3 halfExtents = new Vector3(
            weapon.AttackRange2D * 0.5f,
            weapon.AttackHeight2D * 0.5f,
            weapon.AttackDepth2D * 0.5f);

        Collider[] hits = Physics.OverlapBox(
            attackCenter,
            halfExtents,
            twoDPlane.rotation,
            targetLayers,
            QueryTriggerInteraction.Ignore);

        ApplyDamageToHits(
            hits,
            weapon,
            facingDirection,
            true);
    }

    private void Perform3DAttack(
        WeaponData weapon,
        Vector3 facingDirection)
    {
        Vector3 boxSize = weapon.AttackBoxSize3D;

        Quaternion boxRotation = Quaternion.LookRotation(
            facingDirection,
            Vector3.up);

        Vector3 attackCenter = transform.position +
            facingDirection * (boxSize.z * 0.5f) +
            Vector3.up * weapon.AttackHeightOffset3D;

        Collider[] hits = Physics.OverlapBox(
            attackCenter,
            boxSize * 0.5f,
            boxRotation,
            targetLayers,
            QueryTriggerInteraction.Ignore);

        ApplyDamageToHits(
            hits,
            weapon,
            facingDirection,
            false);
    }

    private void ApplyDamageToHits(
        Collider[] hits,
        WeaponData weapon,
        Vector3 facingDirection,
        bool isTwoD)
    {
        foreach (Collider hit in hits)
        {
            if (!TryGetDamageable(
                hit,
                out MonoBehaviour targetComponent,
                out IDamageable damageable))
            {
                continue;
            }

            int targetId = targetComponent.GetInstanceID();

            if (damageable.IsDead ||
                hitTargets.Contains(targetId))
            {
                continue;
            }

            Vector3 directionToTarget =
                targetComponent.transform.position - transform.position;

            float maximumAngle;

            if (isTwoD)
            {
                Vector3 planeNormal = twoDPlane.forward.normalized;

                float depthDifference = Mathf.Abs(Vector3.Dot(
                    directionToTarget,
                    planeNormal));

                if (depthDifference > weapon.AttackDepth2D * 0.5f)
                    continue;

                directionToTarget = Vector3.ProjectOnPlane(
                    directionToTarget,
                    planeNormal);

                maximumAngle = weapon.AttackAngle2D;
            }
            else
            {
                directionToTarget = Vector3.ProjectOnPlane(
                    directionToTarget,
                    Vector3.up);

                maximumAngle = weapon.AttackAngle3D;
            }

            if (directionToTarget.sqrMagnitude < 0.001f)
                continue;

            float angle = Vector3.Angle(
                facingDirection,
                directionToTarget.normalized);

            if (angle > maximumAngle * 0.5f)
                continue;

            hitTargets.Add(targetId);

            damageable.TakeDamage(weapon.AttackDamage);

            TargetHit?.Invoke(targetComponent);
        }
    }

    private bool TryGetDamageable(
        Collider hit,
        out MonoBehaviour targetComponent,
        out IDamageable damageable)
    {
        targetComponent = null;
        damageable = null;

        MonoBehaviour[] components =
            hit.GetComponentsInParent<MonoBehaviour>();

        foreach (MonoBehaviour component in components)
        {
            if (component == null ||
                !component.isActiveAndEnabled ||
                component.transform == transform ||
                component.transform.IsChildOf(transform))
            {
                continue;
            }

            if (component is IDamageable receiver)
            {
                targetComponent = component;
                damageable = receiver;
                return true;
            }
        }

        return false;
    }

    public Vector3 GetFacingDirection(PerspectiveMode perspective)
    {
        Vector3 direction;

        if (perspective == PerspectiveMode.TwoD)
        {
            Vector3 planeNormal = twoDPlane.forward.normalized;

            direction = Vector3.ProjectOnPlane(
                transform.forward,
                planeNormal);

            if (direction.sqrMagnitude < 0.001f)
                direction = twoDPlane.right;
        }
        else
        {
            direction = Vector3.ProjectOnPlane(
                transform.forward,
                Vector3.up);

            if (direction.sqrMagnitude < 0.001f)
                direction = Vector3.forward;
        }

        return direction.normalized;
    }

    public void SetCombatLocked(bool locked)
    {
        combatLocked = locked;

        if (!locked || attackRoutine == null)
            return;

        StopCoroutine(attackRoutine);

        attackRoutine = null;
        isAttacking = false;

        AttackCancelled?.Invoke();
    }

    private void OnDisable()
    {
        if (attackRoutine != null)
        {
            StopCoroutine(attackRoutine);

            attackRoutine = null;
            isAttacking = false;

            AttackCancelled?.Invoke();
        }
    }

    private void OnDrawGizmosSelected()
    {
        WeaponController controller = weaponController;

        if (controller == null)
            controller = GetComponent<WeaponController>();

        if (controller == null || controller.CurrentWeapon == null)
            return;

        WeaponData weapon = controller.CurrentWeapon;

        PerspectiveMode perspective = playerMovement != null
            ? playerMovement.CurrentPerspective
            : PerspectiveMode.ThreeD;

        if (perspective == PerspectiveMode.TwoD)
        {
            if (twoDPlane == null)
                return;

            Vector3 facing = GetFacingDirection(perspective);

            Vector3 center = transform.position +
                facing * (weapon.AttackRange2D * 0.5f) +
                twoDPlane.up * weapon.AttackHeightOffset2D;

            Gizmos.color = Color.yellow;

            Gizmos.matrix = Matrix4x4.TRS(
                center,
                twoDPlane.rotation,
                Vector3.one);

            Gizmos.DrawWireCube(
                Vector3.zero,
                new Vector3(
                    weapon.AttackRange2D,
                    weapon.AttackHeight2D,
                    weapon.AttackDepth2D));
        }
        else
        {
            Vector3 facing = GetFacingDirection(perspective);
            Vector3 boxSize = weapon.AttackBoxSize3D;

            Vector3 center = transform.position +
                facing * (boxSize.z * 0.5f) +
                Vector3.up * weapon.AttackHeightOffset3D;

            Gizmos.color = Color.red;

            Gizmos.matrix = Matrix4x4.TRS(
                center,
                Quaternion.LookRotation(facing, Vector3.up),
                Vector3.one);

            Gizmos.DrawWireCube(Vector3.zero, boxSize);
        }

        Gizmos.matrix = Matrix4x4.identity;
    }
}

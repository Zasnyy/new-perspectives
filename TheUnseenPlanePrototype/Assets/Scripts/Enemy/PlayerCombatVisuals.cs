
using System.Collections;
using UnityEngine;

/// <summary>
/// Handles visual feedback for player attacks and successful hits.
/// </summary>
public class PlayerCombatVisuals : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerCombat playerCombat;
    [SerializeField] private Animator playerAnimator;

    [Header("Attack Area")]
    [SerializeField]
    private CombatAreaIndicator attackAreaIndicatorPrefab;

    [SerializeField] private float minimumVisibleDuration = 0.2f;

    [Header("Animation")]
    [SerializeField] private string attackTrigger = "Attack";

    [Header("Hit Effect")]
    [SerializeField] private GameObject hitEffectPrefab;
    [SerializeField] private float hitEffectLifetime = 2f;

    private CombatAreaIndicator attackAreaIndicator;
    private Coroutine attackAreaRoutine;

    private void Awake()
    {
        if (playerCombat == null)
        {
            playerCombat = GetComponent<PlayerCombat>();
        }

        if (attackAreaIndicatorPrefab != null)
        {
            attackAreaIndicator = Instantiate(attackAreaIndicatorPrefab);

            attackAreaIndicator.name = "PlayerAttackAreaIndicator";

            attackAreaIndicator.Hide();
        }
    }

    private void OnEnable()
    {
        if (playerCombat == null)
        {
            return;
        }

        playerCombat.AttackStarted += HandleAttackStarted;
        playerCombat.AttackFinished += HandleAttackFinished;
        playerCombat.AttackCancelled += HandleAttackCancelled;
        playerCombat.TargetHit += HandleTargetHit;
    }

    private void OnDisable()
    {
        if (playerCombat != null)
        {
            playerCombat.AttackStarted -= HandleAttackStarted;
            playerCombat.AttackFinished -= HandleAttackFinished;
            playerCombat.AttackCancelled -= HandleAttackCancelled;
            playerCombat.TargetHit -= HandleTargetHit;
        }

        StopAttackAreaRoutine();
    }

    private void OnDestroy()
    {
        if (attackAreaIndicator != null)
        {
            Destroy(attackAreaIndicator.gameObject);
        }
    }

    /// <summary>
    /// Starts the visual response to a player attack.
    /// </summary>
    /// <param name="weapon">The weapon used for the attack.</param>
    /// <param name="perspective">The perspective used for the attack.</param>
    private void HandleAttackStarted(WeaponData weapon, PerspectiveMode perspective)
    {
        if (weapon == null || playerCombat == null)
        {
            return;
        }

        if (playerAnimator != null && !string.IsNullOrEmpty(attackTrigger))
        {
            playerAnimator.SetTrigger(attackTrigger);
        }

        StopAttackAreaRoutine();

        Vector3 facingDirection = playerCombat.GetFacingDirection(perspective);

        attackAreaRoutine = StartCoroutine(ShowAttackArea(weapon, perspective, facingDirection));
    }

    /// <summary>
    /// Displays the attack area during the active attack window.
    /// </summary>
    /// <param name="weapon">The weapon defining the attack dimensions.</param>
    /// <param name="perspective">The perspective used for the attack.</param>
    /// <param name="facingDirection">The captured attack direction.</param>
    /// <returns>An enumerator for the attack-area coroutine.</returns>
    private IEnumerator ShowAttackArea(
        WeaponData weapon,
        PerspectiveMode perspective,
        Vector3 facingDirection)
    {
        if (weapon.AttackStartupDuration > 0f)
        {
            yield return new WaitForSeconds(weapon.AttackStartupDuration);
        }

        if (attackAreaIndicator == null)
        {
            attackAreaRoutine = null;
            yield break;
        }

        float activeDuration = Mathf.Max(0.01f, weapon.AttackActiveDuration);

        float visibleDuration = Mathf.Max(activeDuration, minimumVisibleDuration);

        float activeEndTime = Time.time + activeDuration;

        // Keep the area aligned with the player during the active window
        do
        {
            UpdateAttackArea(weapon, perspective, facingDirection);

            yield return null;
        }
        while (Time.time < activeEndTime);

        // Briefly retain the indicator so the attack is easy to read
        float remainingDuration = visibleDuration - activeDuration;

        if (remainingDuration > 0f)
        {
            yield return new WaitForSeconds(remainingDuration);
        }

        attackAreaIndicator.Hide();
        attackAreaRoutine = null;
    }

    /// <summary>
    /// Updates the attack indicator using the weapon's hitbox dimensions.
    /// </summary>
    /// <param name="weapon">The weapon defining the attack dimensions.</param>
    /// <param name="perspective">The perspective used for the attack.</param>
    /// <param name="facingDirection">The direction the attack faces.</param>
    private void UpdateAttackArea(
        WeaponData weapon,
        PerspectiveMode perspective,
        Vector3 facingDirection)
    {
        Vector3 center;
        Vector3 size;
        Quaternion rotation;

        if (perspective == PerspectiveMode.TwoD)
        {
            Transform plane = playerCombat.TwoDPlane;

            if (plane == null)
            {
                return;
            }

            center = transform.position +
                facingDirection * (weapon.AttackRange2D * 0.5f) +
                plane.up * weapon.AttackHeightOffset2D;

            size = new Vector3(
                weapon.AttackRange2D,
                weapon.AttackHeight2D,
                weapon.AttackDepth2D);

            rotation = plane.rotation;
        }
        else
        {
            size = weapon.AttackBoxSize3D;

            center = transform.position +
                facingDirection * (size.z * 0.5f) +
                Vector3.up * weapon.AttackHeightOffset3D;

            rotation = Quaternion.LookRotation(facingDirection, Vector3.up);
        }

        attackAreaIndicator.ShowBox(center, rotation, size);
    }

    /// <summary>
    /// Hides the attack indicator when the attack finishes.
    /// </summary>
    /// <param name="weapon">The weapon that completed its attack.</param>
    private void HandleAttackFinished(WeaponData weapon)
    {
        StopAttackAreaRoutine();
    }

    /// <summary>
    /// Hides the attack indicator when an attack is cancelled.
    /// </summary>
    private void HandleAttackCancelled()
    {
        StopAttackAreaRoutine();
    }

    /// <summary>
    /// Spawns an impact effect when an attack damages a target.
    /// </summary>
    /// <param name="target">The object successfully hit by the attack.</param>
    private void HandleTargetHit(MonoBehaviour target)
    {
        if (hitEffectPrefab == null || target == null)
        {
            return;
        }

        Vector3 effectPosition = target.transform.position + Vector3.up;

        Collider targetCollider = target.GetComponentInChildren<Collider>();

        Renderer targetRenderer = target.GetComponentInChildren<Renderer>();

        if (targetCollider != null)
        {
            effectPosition = targetCollider.bounds.center;
        }
        else if (targetRenderer != null)
        {
            effectPosition = targetRenderer.bounds.center;
        }

        Vector3 effectDirection = effectPosition - transform.position;

        Quaternion effectRotation = Quaternion.identity;

        if (effectDirection.sqrMagnitude > 0.001f)
        {
            effectRotation = Quaternion.LookRotation(effectDirection.normalized, Vector3.up);
        }

        GameObject effect = Instantiate(hitEffectPrefab, effectPosition, effectRotation);

        if (hitEffectLifetime > 0f)
        {
            Destroy(effect, hitEffectLifetime);
        }
    }

    /// <summary>
    /// Stops the active attack-area coroutine and hides its indicator.
    /// </summary>
    private void StopAttackAreaRoutine()
    {
        if (attackAreaRoutine != null)
        {
            StopCoroutine(attackAreaRoutine);
            attackAreaRoutine = null;
        }

        if (attackAreaIndicator != null)
        {
            attackAreaIndicator.Hide();
        }
    }
}

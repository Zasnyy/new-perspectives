
using System.Collections;
using UnityEngine;

/// <summary>
/// Handles temporary player stun effects caused by enemy attacks.
/// </summary>
public class PlayerStagger : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerMovementController playerMovement;
    [SerializeField] private PlayerCombat playerCombat;
    [SerializeField] private PlayerHealth playerHealth;

    private Coroutine staggerRoutine;
    private bool isStaggered;

    public bool IsStaggered => isStaggered;

    private void Awake()
    {
        if (playerMovement == null)
            playerMovement = GetComponent<PlayerMovementController>();

        if (playerCombat == null)
            playerCombat = GetComponent<PlayerCombat>();

        if (playerHealth == null)
            playerHealth = GetComponent<PlayerHealth>();
    }

    /// <summary>
    /// Applies a temporary stagger. Returns false if the player
    /// is already staggered or dead.
    /// </summary>
    public bool ApplyStagger(float duration)
    {
        if (isStaggered ||
            (playerHealth != null && playerHealth.IsDead))
        {
            return false;
        }

        if (duration <= 0f)
            return false;

        isStaggered = true;

        if (playerMovement != null)
            playerMovement.SetMovementLocked(true);

        if (playerCombat != null)
            playerCombat.SetCombatLocked(true);

        staggerRoutine = StartCoroutine(
            StaggerCoroutine(duration));

        Debug.Log("Player staggered for " + duration + " seconds.");

        return true;
    }

    private IEnumerator StaggerCoroutine(float duration)
    {
        yield return new WaitForSeconds(duration);

        EndStagger();
    }

    private void EndStagger()
    {
        isStaggered = false;
        staggerRoutine = null;

        // Never unlock controls if the player died during the stagger.
        if (playerHealth != null && playerHealth.IsDead)
            return;

        if (playerMovement != null)
            playerMovement.SetMovementLocked(false);

        if (playerCombat != null)
            playerCombat.SetCombatLocked(false);

        Debug.Log("Player stagger ended.");
    }

    private void OnDisable()
    {
        if (staggerRoutine != null)
        {
            StopCoroutine(staggerRoutine);
            staggerRoutine = null;
        }

        isStaggered = false;

        // Do not restore controls after death.
        if (playerHealth != null && playerHealth.IsDead)
            return;

        if (playerMovement != null)
            playerMovement.SetMovementLocked(false);

        if (playerCombat != null)
            playerCombat.SetCombatLocked(false);
    }
}

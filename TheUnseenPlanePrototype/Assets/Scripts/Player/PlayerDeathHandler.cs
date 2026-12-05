using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Handles the player's death response, including disabling gameplay
/// and restarting the current scene.
/// </summary>
public class PlayerDeathHandler : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private PlayerInputReader inputReader;
    [SerializeField] private PlayerMovementController playerMovement;
    [SerializeField] private PlayerCombat playerCombat;
    [SerializeField] private PerspectiveManager perspectiveManager;

    [Header("Death Settings")]
    [SerializeField] private bool restartSceneAfterDeath = true;
    [SerializeField, Min(0f)] private float restartDelay = 1.5f;

    private bool isHandlingDeath;
    private Coroutine restartCoroutine;

    /// <summary>
    /// Gets whether the player has entered the death state.
    /// </summary>
    public bool IsDead => isHandlingDeath;

    /// <summary>
    /// Raised when the player dies.
    /// Can be used by a future Game Over menu.
    /// </summary>
    public event Action GameOverStarted;

    private void Awake()
    {
        if (playerHealth == null)
        {
            playerHealth = GetComponent<PlayerHealth>();
        }

        if (inputReader == null)
        {
            inputReader = GetComponent<PlayerInputReader>();
        }

        if (playerMovement == null)
        {
            playerMovement = GetComponent<PlayerMovementController>();
        }

        if (playerCombat == null)
        {
            playerCombat = GetComponent<PlayerCombat>();
        }

        if (playerHealth == null)
        {
            Debug.LogError(
                "PlayerDeathHandler requires PlayerHealth.",
                this);

            enabled = false;
        }
    }

    private void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.Died += HandlePlayerDeath;
        }
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.Died -= HandlePlayerDeath;
        }
    }

    /// <summary>
    /// Handles the player's death and initiates the configured response.
    /// </summary>
    private void HandlePlayerDeath()
    {
        if (isHandlingDeath)
        {
            return;
        }

        isHandlingDeath = true;

        // Disable further player input.
        if (inputReader != null)
        {
            inputReader.enabled = false;
        }

        // Prevent further movement.
        if (playerMovement != null)
        {
            playerMovement.SetMovementLocked(true);
        }

        // Prevent further attacks.
        if (playerCombat != null)
        {
            playerCombat.SetCombatLocked(true);
        }

        // Prevent further perspective switching.
        if (perspectiveManager != null)
        {
            perspectiveManager.SetPerspectiveSwitchingLocked(true);
        }

        // Make the cursor available for a future Game Over menu.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        Debug.Log("Player death handled.", this);

        // Notify any systems interested in the Game Over state.
        GameOverStarted?.Invoke();

        // Restart automatically for now.
        if (restartSceneAfterDeath)
        {
            restartCoroutine = StartCoroutine(RestartAfterDelay());
        }
    }

    /// <summary>
    /// Waits before restarting the current scene.
    /// Uses realtime so it still works if gameplay is paused.
    /// </summary>
    private IEnumerator RestartAfterDelay()
    {
        yield return new WaitForSecondsRealtime(restartDelay);

        RestartScene();
    }

    /// <summary>
    /// Reloads the currently active scene.
    /// Can also be connected to a future Restart button.
    /// </summary>
    public void RestartScene()
    {
        if (!isHandlingDeath)
        {
            return;
        }

        if (restartCoroutine != null)
        {
            StopCoroutine(restartCoroutine);
            restartCoroutine = null;
        }

        Scene currentScene = SceneManager.GetActiveScene();

        if (!Application.CanStreamedLevelBeLoaded(currentScene.name))
        {
            Debug.LogError(
                "Cannot restart scene. Add the current scene to "
                + "the active Build Profile's scene list.",
                this);

            return;
        }

        // Ensure gameplay is unpaused before reloading
        Time.timeScale = 1f;

        if (currentScene.buildIndex >= 0)
        {
            SceneManager.LoadScene(currentScene.buildIndex);
        }
        else
        {
            SceneManager.LoadScene(currentScene.name);
        }
    }
}

using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays either player or enemy health using a UI Image.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class CombatHealthBarUI : MonoBehaviour
{
    [Header("Health References")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private EnemyHealth enemyHealth;

    [Header("UI")]
    [SerializeField] private Image fillImage;

    [Header("Visibility")]
    [SerializeField] private bool startHidden;
    [SerializeField] private bool hideAfterChange;
    [SerializeField] private float hideDelay = 2f;
    [SerializeField] private float fadeDuration = 0.25f;

    [Header("Billboard")]
    [SerializeField] private bool faceCamera;
    [SerializeField] private Camera targetCamera;

    private CanvasGroup canvasGroup;
    private Coroutine hideRoutine;
    private Coroutine initializationRoutine;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();

        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        if (fillImage == null)
        {
            Debug.LogError("CombatHealthBarUI requires a Fill Image.", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.HealthChanged += HandleHealthChanged;
        }

        if (enemyHealth != null)
        {
            enemyHealth.HealthChanged += HandleHealthChanged;
        }

        SetVisibility(startHidden ? 0f : 1f);

        initializationRoutine = StartCoroutine(InitializeHealthBar());
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.HealthChanged -= HandleHealthChanged;
        }

        if (enemyHealth != null)
        {
            enemyHealth.HealthChanged -= HandleHealthChanged;
        }

        if (hideRoutine != null)
        {
            StopCoroutine(hideRoutine);
            hideRoutine = null;
        }

        if (initializationRoutine != null)
        {
            StopCoroutine(initializationRoutine);
            initializationRoutine = null;
        }
    }

    private void LateUpdate()
    {
        if (!faceCamera)
        {
            return;
        }

        Camera activeCamera = targetCamera;

        if (activeCamera == null || !activeCamera.isActiveAndEnabled)
        {
            activeCamera = Camera.main;
        }

        if (activeCamera == null)
        {
            return;
        }

        transform.rotation = Quaternion.LookRotation(
            -activeCamera.transform.forward, 
            activeCamera.transform.up);
    }

    private void RefreshInitialHealth()
    {
        if (playerHealth != null)
        {
            UpdateFill(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        }
        else if (enemyHealth != null)
        {
            UpdateFill(enemyHealth.CurrentHealth, enemyHealth.MaxHealth);
        }
    }

    private void HandleHealthChanged(float current, float maximum)
    {
        UpdateFill(current, maximum);

        if (hideAfterChange)
        {
            if (hideRoutine != null)
            {
                StopCoroutine(hideRoutine);
            }

            SetVisibility(1f);

            hideRoutine = StartCoroutine(HideAfterDelay());
        }
        else
        {
            SetVisibility(1f);
        }
    }

    private void UpdateFill(float current, float maximum)
    {
        if (fillImage == null)
        {
            return;
        }

        fillImage.fillAmount = maximum > 0f ? Mathf.Clamp01(current / maximum) : 0f;
    }

    private IEnumerator HideAfterDelay()
    {
        yield return new WaitForSecondsRealtime(hideDelay);

        if (fadeDuration <= 0f)
        {
            SetVisibility(0f);
            hideRoutine = null;
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            SetVisibility(Mathf.Lerp(1f, 0f, elapsed / fadeDuration));

            yield return null;
        }

        SetVisibility(0f);
        hideRoutine = null;
    }

    private void SetVisibility(float alpha)
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = alpha;
        }
    }

    /// <summary>
    /// Refreshes the health bar after other objects initialize.
    /// </summary>
    /// <returns>An enumerator for the initialization coroutine.</returns>
    private IEnumerator InitializeHealthBar()
    {
        yield return null;

        RefreshInitialHealth();

        initializationRoutine = null;
    }
}

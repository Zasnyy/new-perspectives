using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Handles visual feedback for enemy combat and damage.
/// </summary>
public class EnemyCombatVisuals : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private EnemyAIController enemyAI;
    [SerializeField] private EnemyHealth enemyHealth;
    [SerializeField] private Animator enemyAnimator;

    [Header("Telegraph Indicator")]
    [SerializeField] private GameObject telegraphIndicator;
    [SerializeField] private float pulseSpeed = 6f;
    [SerializeField] private float pulseAmount = 0.1f;

    [Header("Animation")]
    [SerializeField] private string telegraphTrigger = "Telegraph";
    [SerializeField] private string attackTrigger = "Attack";
    [SerializeField] private string hitTrigger = "Hit";

    [Header("Damage Flash")]
    [SerializeField] private Renderer[] flashRenderers;
    [SerializeField] private string flashColorProperty = "_BaseColor";
    [SerializeField]
    private Color hitFlashColor = new Color(1f, 0.8f, 0.65f, 1f);
    [SerializeField] private float hitFlashDuration = 0.08f;

    [Header("Death Effect")]
    [SerializeField] private GameObject deathEffectPrefab;
    [SerializeField] private float deathEffectLifetime = 3f;

    private MaterialPropertyBlock workingBlock;
    private MaterialPropertyBlock[] originalBlocks;

    private int flashColorId;

    private Vector3 indicatorBaseScale;
    private bool isTelegraphing;

    private Coroutine flashRoutine;

    private void Awake()
    {
        if (enemyAI == null)
        {
            enemyAI = GetComponent<EnemyAIController>();
        }

        if (enemyHealth == null)
        {
            enemyHealth = GetComponent<EnemyHealth>();
        }

        if (telegraphIndicator != null)
        {
            indicatorBaseScale = telegraphIndicator.transform.localScale;
            telegraphIndicator.SetActive(false);
        }

        if (flashRenderers == null || flashRenderers.Length == 0)
        {
            List<Renderer> renderers = new List<Renderer>();

            Renderer[] allRenderers = GetComponentsInChildren<Renderer>(true);

            foreach (Renderer candidate in allRenderers)
            {
                if (telegraphIndicator != null && 
                    (candidate.transform == telegraphIndicator.transform || 
                    candidate.transform.IsChildOf(telegraphIndicator.transform)))
                {
                    continue;
                }

                renderers.Add(candidate);
            }

            flashRenderers = renderers.ToArray();
        }

        flashColorId = Shader.PropertyToID(flashColorProperty);

        workingBlock = new MaterialPropertyBlock();

        originalBlocks = new MaterialPropertyBlock[flashRenderers.Length];

        for (int i = 0; i < flashRenderers.Length; i++)
        {
            originalBlocks[i] = new MaterialPropertyBlock();

            if (flashRenderers[i] != null)
            {
                flashRenderers[i].GetPropertyBlock(originalBlocks[i]);
            }
        }
    }

    private void OnEnable()
    {
        if (enemyAI != null)
        {
            enemyAI.StateChanged += HandleStateChanged;
        }

        if (enemyHealth != null)
        {
            enemyHealth.HealthChanged += HandleHealthChanged;
            enemyHealth.Died += HandleDied;
        }
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (enemyAI != null)
        {
            HandleStateChanged(enemyAI.CurrentState);
        }
    }

    private void OnDisable()
    {
        if (enemyAI != null)
        {
            enemyAI.StateChanged -= HandleStateChanged;
        }

        if (enemyHealth != null)
        {
            enemyHealth.HealthChanged -= HandleHealthChanged;
            enemyHealth.Died -= HandleDied;
        }

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
        }

        RestoreOriginalBlocks();
        SetTelegraphVisible(false);
    }

    // Update is called once per frame
    void Update()
    {
        if (!isTelegraphing || telegraphIndicator == null)
        {
            return;
        }

        float pulse = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmount;

        telegraphIndicator.transform.localScale = indicatorBaseScale * pulse;
    }

    private void HandleStateChanged(EnemyAIState state)
    {
        bool shouldTelegraph = state == EnemyAIState.Telegraph || 
            state == EnemyAIState.SlamTelegraph || state == EnemyAIState.StaggerTelegraph;

        SetTelegraphVisible(shouldTelegraph);

        if (state == EnemyAIState.Telegraph)
        {
            PlayAnimationTrigger(telegraphTrigger);
        }
        else if (state == EnemyAIState.Attack)
        {
            PlayAnimationTrigger(attackTrigger);
        }
    }

    private void SetTelegraphVisible(bool visible)
    {
        isTelegraphing = visible;

        if (telegraphIndicator == null)
        {
            return;
        }

        telegraphIndicator.SetActive(visible);

        telegraphIndicator.transform.localScale = indicatorBaseScale;
    }

    private void HandleHealthChanged(float currentHealth, float maximumHealth)
    {
        if (currentHealth <= 0f)
        {
            return;
        }

        PlayAnimationTrigger(hitTrigger);

        if (hitFlashDuration <= 0f)
        {
            return;
        }

        if (flashRoutine!= null)
        {
            StopCoroutine(flashRoutine);
        }

        flashRoutine = StartCoroutine(FlashDamage());
    }

    private IEnumerator FlashDamage()
    {
        foreach (Renderer targetRenderer in flashRenderers)
        {
            if (targetRenderer == null)
            {
                continue;
            }

            targetRenderer.GetPropertyBlock(workingBlock);

            workingBlock.SetColor(flashColorId, hitFlashColor);

            targetRenderer.SetPropertyBlock(workingBlock);
        }

        yield return new WaitForSeconds(hitFlashDuration);

        RestoreOriginalBlocks();

        flashRoutine = null;
    }

    private void RestoreOriginalBlocks()
    {
        if (flashRenderers == null || originalBlocks == null)
        {
            return;
        }

        for (int i = 0; i < flashRenderers.Length; i++)
        {
            if (flashRenderers[i] != null)
            {
                flashRenderers[i].SetPropertyBlock(originalBlocks[i]);
            }
        }
    }

    private void HandleDied()
    {
        SetTelegraphVisible(false);

        if (deathEffectPrefab == null)
        {
            return;
        }

        GameObject effect = Instantiate(deathEffectPrefab, transform.position, transform.rotation);

        if (deathEffectLifetime > 0f)
        {
            Destroy(effect, deathEffectLifetime);
        }
    }

    private void PlayAnimationTrigger(string triggerName)
    {
        if (enemyAnimator == null || string.IsNullOrEmpty(triggerName))
        {
            return;
        }

        enemyAnimator.SetTrigger(triggerName);
    }
}

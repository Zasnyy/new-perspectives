using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays a red screen-edge vignette when the player takes damage.
/// Generates a simple vignette sprite if none is assigned.
/// </summary>
[RequireComponent(typeof(Image))]
public class PlayerDamageVignette : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private Image vignetteImage;

    [Header("Appearance")]
    [SerializeField]
    private Color vignetteColor = new Color(0.65f, 0.04f, 0.04f, 1f);

    [SerializeField, Range(0f, 1f)]
    private float peakAlpha = 0.45f;

    [SerializeField] private float fadeDuration = 0.4f;

    private Texture2D generatedTexture;
    private Sprite generatedSprite;

    private Coroutine flashRoutine;

    private void Awake()
    {
        if (playerHealth == null)
        {
            playerHealth = FindFirstObjectByType<PlayerHealth>();
        }

        if (vignetteImage == null)
        {
            vignetteImage = GetComponent<Image>();
        }

        vignetteImage.raycastTarget = false;

        if (vignetteImage.sprite == null)
        {
            CreateVignetteSprite();
        }

        SetAlpha(0f);
    }

    private void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.HealthChanged += HandleHealthChanged;
        }
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.HealthChanged -= HandleHealthChanged;
        }

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
        }

        SetAlpha(0f);
    }

    private void OnDestroy()
    {
        if (generatedSprite != null)
        {
            Destroy(generatedSprite);
        }

        if (generatedTexture != null)
        {
            Destroy(generatedTexture);
        }
    }

    private void CreateVignetteSprite()
    {
        const int resolution = 128;

        generatedTexture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);

        generatedTexture.name = "Damage Vignette";
        generatedTexture.wrapMode = TextureWrapMode.Clamp;
        generatedTexture.filterMode = FilterMode.Bilinear;

        Color[] pixels = new Color[resolution * resolution];

        for (int y = 0; y < resolution; y++)
        {
            float normalizedY = (y / (float)(resolution - 1)) * 2f - 1f;

            for (int x = 0; x < resolution; x++)
            {
                float normalizedX = (x / (float)(resolution - 1)) * 2f - 1f;

                float distance = Mathf.Sqrt(normalizedX * normalizedX + normalizedY * normalizedY);
                float edge = Mathf.InverseLerp(0.55f, 1.1f, distance);
                float alpha = Mathf.SmoothStep(0f, 1f, edge);

                pixels[y * resolution + x] = new Color(1f, 1f, 1f, alpha);
                
            }
        }

        generatedTexture.SetPixels(pixels);
        generatedTexture.Apply(false, true);

        generatedSprite = Sprite.Create(
            generatedTexture, 
            new Rect(0f, 0f, resolution, resolution), 
            new Vector2(0.5f, 0.5f), 
            100f);

        generatedSprite.name = "Damage Vignette";

        vignetteImage.sprite = generatedSprite;
        vignetteImage.type = Image.Type.Simple;
        vignetteImage.preserveAspect = false;
    }

    private void HandleHealthChanged(float currentHealth, float maximumHealth)
    {
        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
        }

        SetAlpha(peakAlpha);

        flashRoutine = StartCoroutine(FadeVignette());
    }

    private IEnumerator FadeVignette()
    {
        if (fadeDuration <= 0f)
        {
            SetAlpha(0f);
            flashRoutine = null;
            yield break;
        }

        float elapsed = 0f;
        
        while (elapsed < fadeDuration)
        {
            float progress = elapsed / fadeDuration;

            SetAlpha(Mathf.Lerp(peakAlpha, 0f, progress));

            elapsed += Time.unscaledDeltaTime;

            yield return null;
        }

        SetAlpha(0f);

        flashRoutine = null;
    }

    private void SetAlpha(float alpha)
    {
        if (vignetteImage == null)
        {
            return;
        }

        Color color = vignetteColor;
        color.a = alpha;

        vignetteImage.color = color;
    }
}

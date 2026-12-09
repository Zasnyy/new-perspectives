using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Displaus a rectangular or fan-shaped combat area.S
/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class CombatAreaIndicator : MonoBehaviour
{
    [Header("Appearance")]
    [SerializeField] private Material indicatorMaterial;

    private MeshFilter meshFilter;
    private MeshRenderer meshRenderer;

    private Mesh boxMesh;
    private Mesh sectorMesh;

    private void Awake()
    {
        meshFilter = GetComponent<MeshFilter>();
        meshRenderer = GetComponent<MeshRenderer>();

        boxMesh = CreateUnitBoxMesh();

        if (indicatorMaterial != null)
        {
            meshRenderer.sharedMaterial = indicatorMaterial;
        }
        else
        {
            Debug.LogError("CombatAreaIndicator requires a material.", this);
        }

        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
    }

    /// <summary>
    /// Displays a rectangular combat area.
    /// </summary>
    /// <param name="center">The world-space center of the attack area.</param>
    /// <param name="rotation">The world-space rotation of the attack area.</param>
    /// <param name="size">The world-space dimensions of the attack area.</param>
    public void ShowBox(Vector3 center, Quaternion rotation, Vector3 size)
    {
        transform.SetPositionAndRotation(center, rotation);
        transform.localScale = size;

        meshFilter.sharedMesh = boxMesh;

        gameObject.SetActive(true);
    }

    /// <summary>
    /// Displays a fan-shaped area on a specific plane.
    /// </summary>
    /// <param name="center">The world-space origin of the fan.</param>
    /// <param name="facingDirection">The direction the fan should face.</param>
    /// <param name="planeNormal">The normal of the plane containing the fan.</param>
    /// <param name="radius">The maximum distance of the fan.</param>
    /// <param name="angle">The total angle of the fan in degrees.</param>
    /// <param name="segments">The number of mesh segments.</param>
    public void ShowSector(
        Vector3 center, 
        Vector3 facingDirection, 
        Vector3 planeNormal, 
        float radius, 
        float angle, 
        int segments = 32)
    {
        Vector3 normal = planeNormal.normalized;

        Vector3 facing = Vector3.ProjectOnPlane(facingDirection, normal).normalized;

        if (normal.sqrMagnitude < 0.001f || facing.sqrMagnitude < 0.001f)
        {
            Hide();
            return;
        }

        transform.SetPositionAndRotation(center, Quaternion.LookRotation(normal, facing));

        transform.localScale = Vector3.one;

        if (sectorMesh != null)
        {
            meshFilter.sharedMesh = null;
            Destroy(sectorMesh);
        }

        sectorMesh = CreateSectorMesh(radius, angle, segments);

        meshFilter.sharedMesh = sectorMesh;

        gameObject.SetActive(true);
    }

    /// <summary>
    /// Hides the combat area indicator.
    /// </summary>
    public void Hide()
    {
        gameObject.SetActive(false);
    }

    /// <summary>
    /// Generates a unit cube centered around its origin.
    /// </summary>
    /// <returns>The generated cube mesh.</returns>
    private Mesh CreateUnitBoxMesh()
    {
        Mesh mesh = new Mesh();

        mesh.name = "Combat Area Box";

        Vector3[] vertices =
        {
            new Vector3(-0.5f, -0.5f, -0.5f),
            new Vector3( 0.5f, -0.5f, -0.5f),
            new Vector3( 0.5f,  0.5f, -0.5f),
            new Vector3(-0.5f,  0.5f, -0.5f),

            new Vector3(-0.5f, -0.5f,  0.5f),
            new Vector3( 0.5f, -0.5f,  0.5f),
            new Vector3( 0.5f,  0.5f,  0.5f),
            new Vector3(-0.5f,  0.5f,  0.5f)
        };

        int[] triangles =
        {
            0, 2, 1, 0, 3, 2,
            4, 5, 6, 4, 6, 7,
            0, 1, 5, 0, 5, 4,
            2, 3, 7, 2, 7, 6,
            1, 2, 6, 1, 6, 5,
            3, 0, 4, 3, 4, 7
        };

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        return mesh;
    }

    /// <summary>
    /// Generates a flat fan-shaped mesh.
    /// </summary>
    /// <param name="radius">The maximum radius of the fan.</param>
    /// <param name="angle">The total angle of the fan.</param>
    /// <param name="segments">The number of mesh segments.</param>
    /// <returns>The generated sector mesh.</returns>
    private Mesh CreateSectorMesh(float radius, float angle, int segments)
    {
        segments = Mathf.Max(8, segments);
        radius = Mathf.Max(0.01f, radius);

        Mesh mesh = new Mesh();

        mesh.name = "Combat Area Sector";

        Vector3[] vertices = new Vector3[segments + 2];

        int[] triangles = new int[segments * 3];

        vertices[0] = Vector3.zero;

        float halfAngle = angle * 0.5f;

        for (int i = 0; i <= segments; i++)
        {
            float currentAngle = Mathf.Lerp(-halfAngle, halfAngle, i / (float)segments);

            float radians = currentAngle * Mathf.Deg2Rad;

            float x = Mathf.Sin(radians) * radius;
            float y = Mathf.Cos(radians) * radius;

            vertices[i + 1] = new Vector3(x, y, 0f);
        }

        for (int i = 0; i < segments; i++)
        {
            int triangleIndex = i * 3;

            triangles[triangleIndex] = 0;
            triangles[triangleIndex + 1] = i + 2;
            triangles[triangleIndex + 2] = i + 1;
        }

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        return mesh;
    }

    private void OnDestroy()
    {
        if (boxMesh != null)
        {
            Destroy(boxMesh);
        }

        if (sectorMesh != null)
        {
            Destroy(sectorMesh);
        }
    }
}

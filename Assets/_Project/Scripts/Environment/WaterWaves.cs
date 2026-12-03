using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Membuat mesh air/rawa dinamis (grid) dan menganimasikan ombak tenang.
/// Komponen runtime untuk simulasi gelombang air rawa/pantai.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class WaterWaves : MonoBehaviour
{
    public float size = 30f;
    [Range(10, 100)] public int resolution = 24;
    public float amplitude = 0.04f;
    public float wavelength = 6f;
    public float speed = 0.65f;

    Mesh mesh;
    Vector3[] baseVerts;
    Vector3[] verts;
    bool isFlattened;

    void OnEnable() 
    { 
        if (size <= 0f) size = 30f;
        if (resolution <= 0) resolution = 24;
        Build(); 
    }

    public void Build()
    {
        int n = resolution + 1;
        baseVerts = new Vector3[n * n];
        verts = new Vector3[n * n];
        var uv = new Vector2[n * n];
        var tris = new int[resolution * resolution * 6];

        for (int z = 0; z < n; z++)
        {
            for (int x = 0; x < n; x++)
            {
                int i = z * n + x;
                float fx = x / (float)resolution;
                float fz = z / (float)resolution;
                baseVerts[i] = new Vector3((fx - 0.5f) * size, 0f, (fz - 0.5f) * size);
                uv[i] = new Vector2(fx * 4f, fz * 4f);
            }
        }

        int t = 0;
        for (int z = 0; z < resolution; z++)
        {
            for (int x = 0; x < resolution; x++)
            {
                int i = z * n + x;
                tris[t++] = i; tris[t++] = i + n; tris[t++] = i + 1;
                tris[t++] = i + 1; tris[t++] = i + n; tris[t++] = i + n + 1;
            }
        }

        if (mesh != null)
        {
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }

        mesh = new Mesh { name = "SwampWaterMesh", indexFormat = IndexFormat.UInt16 };
        mesh.vertices = baseVerts;
        mesh.uv = uv;
        mesh.triangles = tris;
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    void Update()
    {
        if (mesh == null || baseVerts == null || verts == null || baseVerts.Length != verts.Length) return;

        if (Application.isPlaying && !NatureShaderSettings.IsMotionEnabled)
        {
            if (!isFlattened)
            {
                System.Array.Copy(baseVerts, verts, baseVerts.Length);
                mesh.vertices = verts;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                isFlattened = true;
            }
            return;
        }
        isFlattened = false;

        float t = Time.realtimeSinceStartup * speed;
        float k1 = 2f * Mathf.PI / wavelength;
        float k2 = 2f * Mathf.PI / (wavelength * 0.55f);
        float k3 = 2f * Mathf.PI / (wavelength * 2.3f);

        for (int i = 0; i < baseVerts.Length; i++)
        {
            Vector3 v = baseVerts[i];
            float h = Mathf.Sin(k1 * v.z - t + v.x * 0.05f)
                    + 0.4f * Mathf.Sin(k2 * (v.z * 0.8f + v.x * 0.6f) - t * 1.2f)
                    + 0.5f * Mathf.Sin(k3 * (v.z * 0.3f - v.x * 0.9f) - t * 0.7f);
            v.y = h * amplitude;
            verts[i] = v;
        }

        mesh.vertices = verts;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }
}

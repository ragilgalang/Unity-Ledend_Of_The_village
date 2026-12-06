using System.Collections.Generic;
using UnityEngine;

/// <summary>Satu potongan dunia (chunk): membuat mesh halus + collider.</summary>
public class CaveChunk : MonoBehaviour
{
    public Vector3Int coord;

    static readonly List<Vector3> V = new List<Vector3>();
    static readonly List<Vector3> N = new List<Vector3>();
    static readonly List<int> T = new List<int>();

    Mesh mesh;

    /// <returns>false jika chunk kosong (tidak ada permukaan)</returns>
    public bool Build(CaveDensity density, Vector3Int chunkCoord, int n, Material material, bool addVertexColors = false, float cellSize = 1f, bool castShadows = false)
    {
        coord = chunkCoord;
        V.Clear(); N.Clear(); T.Clear();

        float worldSpan = n * cellSize;
        Vector3 origin = new Vector3(coord.x * worldSpan, coord.y * worldSpan, coord.z * worldSpan);
        SurfaceNets.Build(density, origin, n, V, N, T, cellSize);
        if (V.Count < 3 || T.Count < 3) return false;

        mesh = new Mesh { name = $"CaveChunkMesh_{coord.x}_{coord.y}_{coord.z}" };
        if (V.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(V);
        mesh.SetNormals(N);

        if (addVertexColors)
        {
            var uvs = new Vector2[V.Count];
            var uv2s = new Vector2[V.Count];
            var cols = new Color[V.Count];
            for (int i = 0; i < V.Count; i++)
            {
                Vector3 wp = origin + V[i];
                uvs[i] = new Vector2(wp.x * 0.08f, wp.z * 0.08f);

                // Permukaan atas dekat bibir jurang/lubang membaur ke warna rumput/lumut permukaan,
                // sedangkan dinding tebing curam & batu gua dalam beralih mulus ke batu berlapis shader.
                float surfH = Eldara.SmoothMinecraftWorldGenerator.SampleHeight(wp.x, wp.z);
                float depthBelowSurf = surfH - wp.y;
                float grassLip = (depthBelowSurf < 1.8f && N[i].y > 0.56f)
                    ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((N[i].y - 0.56f) / 0.24f) * Mathf.Clamp01((1.8f - depthBelowSurf) / 1.4f))
                    : 0f;

                Color c = Eldara.SmoothMinecraftWorldGenerator.SampleBiomeVertexColor(wp.x, wp.z, wp.y, out float nonGrass);
                if (grassLip <= 0.05f)
                {
                    float deepDark = Mathf.Clamp01(-wp.y / 22f);
                    Color dampTint = Color.Lerp(new Color(0.76f, 0.75f, 0.72f, 1f), new Color(0.56f, 0.58f, 0.62f, 1f), deepDark);
                    c = new Color(dampTint.r, dampTint.g, dampTint.b, 1f);
                }
                else
                {
                    c.a = Mathf.Max(c.a, 1f - grassLip);
                }
                cols[i] = c;
                uv2s[i] = new Vector2(nonGrass * grassLip, 0f);
            }
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, uv2s);
            mesh.SetColors(cols);
        }

        mesh.SetTriangles(T, 0);
        mesh.RecalculateBounds();

        var mf = gameObject.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        var mr = gameObject.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = castShadows
            ? UnityEngine.Rendering.ShadowCastingMode.TwoSided
            : UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = true;
        var mc = gameObject.AddComponent<MeshCollider>();
        mc.sharedMesh = mesh;
        return true;
    }

    void OnDestroy()
    {
        if (mesh != null)
        {
#if UNITY_EDITOR
            if (UnityEditor.AssetDatabase.Contains(mesh)) return;
#endif
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }
    }
}

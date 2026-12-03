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
    public bool Build(CaveDensity density, Vector3Int chunkCoord, int n, Material material, bool addVertexColors = false)
    {
        coord = chunkCoord;
        V.Clear(); N.Clear(); T.Clear();

        Vector3 origin = new Vector3(coord.x * n, coord.y * n, coord.z * n);
        SurfaceNets.Build(density, origin, n, V, N, T);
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
                uvs[i] = new Vector2(wp.x * 0.07f, wp.z * 0.07f);
                // alpha = 1 untuk batu gua murni pada shader Eldara/MinecraftSmoothTerrainURP
                // kecuali permukaan atas yang menghadap ke atas di atas Y=0 (bercampur warna bioma)
                float topBlend = (wp.y > -0.5f && N[i].y > 0.65f) ? 0f : 1f;
                Color c = Eldara.SmoothMinecraftWorldGenerator.SampleBiomeVertexColor(wp.x, wp.z, wp.y, out float nonGrass);
                c.a = Mathf.Max(c.a, topBlend);
                cols[i] = c;
                uv2s[i] = new Vector2(nonGrass, 0f);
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
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = true;
        var mc = gameObject.AddComponent<MeshCollider>();
        mc.sharedMesh = mesh;
        return true;
    }

    void OnDestroy()
    {
        if (mesh != null)
        {
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }
    }
}

#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Generator Rumpun Rumput 3D Realistis (Realistic 3D Grass Tufts) untuk Desa Eldara.
/// Membangun padang rumput dan tanaman bunga liar berhelai 3D:
/// - 3 bilah quad saling silang (tri-star / 60 derajat) dengan alpha cutout
/// - Diperkaya bunga aster putih & dandelion keemasan
/// - Normal melengkung ke atas (spherical up-normals) agar menyerap cahaya matahari lembut
/// - Animasi hembusan angin dinamis (GrassWindSway)
/// - GPU Instancing untuk performa tinggi & FPS maksimal
/// </summary>
public static class RealisticGrassBuilder
{
    private static Mesh sharedGrassMesh;

    private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 0.0001f) return Vector2.Distance(p, a);
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
        Vector2 proj = a + t * ab;
        return Vector2.Distance(p, proj);
    }

    /// <summary>
    /// Memastikan posisi tidak berada di atas pelataran batu alun-alun, jalanan, atau di dalam rumah
    /// </summary>
    public static bool IsPositionOnStoneOrRoad(Vector3 pos)
    {
        Vector2 p = new Vector2(pos.x, pos.z);

        // 1. Alun-Alun Pusat (Central Plaza): lingkaran radius 11.0 meter (termasuk batu pembatas curb)
        if (pos.x * pos.x + pos.z * pos.z < 11.0f * 11.0f) return true;

        // 2. Jalan Lingkar Segi Delapan (Inner Ring Road, radius 23m, 8 segmen)
        const float ringR = 23.0f;
        for (int i = 0; i < 8; i++)
        {
            float a1 = (i * 45f) * Mathf.Deg2Rad;
            float a2 = ((i + 1) * 45f) * Mathf.Deg2Rad;
            Vector2 ptA = new Vector2(Mathf.Cos(a1) * ringR, Mathf.Sin(a1) * ringR);
            Vector2 ptB = new Vector2(Mathf.Cos(a2) * ringR, Mathf.Sin(a2) * ringR);
            // Lebar jalan 3.6m + curb = jarak aman 2.3m dari as jalan
            if (DistToSegment(p, ptA, ptB) < 2.3f) return true;
        }

        // 3. Poros Jalan Utama (Cardinal Avenues):
        // Avenue North: (0, 10.2) s/d (0, 36) -> lebar 4.4m + curb = 2.6m
        if (DistToSegment(p, new Vector2(0f, 10.2f), new Vector2(0f, 36f)) < 2.6f) return true;
        // Civic Forecourt: (-18, 36) s/d (18, 36) -> lebar 5.0m = 2.9m
        if (DistToSegment(p, new Vector2(-18f, 36f), new Vector2(18f, 36f)) < 2.9f) return true;
        // Avenue South: (0, -10.2) s/d (0, -88) -> lebar 4.4m = 2.6m
        if (DistToSegment(p, new Vector2(0f, -10.2f), new Vector2(0f, -88f)) < 2.6f) return true;
        // Avenue East: (10.2, 0) s/d (62, 0) -> lebar 4.2m = 2.5f
        if (DistToSegment(p, new Vector2(10.2f, 0f), new Vector2(62f, 0f)) < 2.5f) return true;
        // Avenue West (East Side): (-9.2, 0) s/d (-48.4, 0) -> lebar 4.0m = 2.4m
        if (DistToSegment(p, new Vector2(-9.2f, 0f), new Vector2(-48.4f, 0f)) < 2.4f) return true;
        // Avenue West (West Side): (-61.6, 0) s/d (-80.0, 0) -> lebar 4.0m = 2.4m
        if (DistToSegment(p, new Vector2(-61.6f, 0f), new Vector2(-80.0f, 0f)) < 2.4f) return true;

        // 4. Jalan Setapak Cabang (Connecting Paths, lebar 2.8m -> clearance 1.8m):
        // Path to Gadang: (-16.2, 16.2) -> (-34, 26)
        if (DistToSegment(p, new Vector2(-16.2f, 16.2f), new Vector2(-34f, 26f)) < 1.8f) return true;
        // Path to Joglo: (16.2, 16.2) -> (24, 25)
        if (DistToSegment(p, new Vector2(16.2f, 16.2f), new Vector2(24f, 25f)) < 1.8f) return true;
        // Path East North: (36, 2) -> (36, 14)
        if (DistToSegment(p, new Vector2(36f, 2f), new Vector2(36f, 14f)) < 1.8f) return true;
        // Path East South: (36, -2) -> (36, -14)
        if (DistToSegment(p, new Vector2(36f, -2f), new Vector2(36f, -14f)) < 1.8f) return true;
        // Path South West: (-2, -34) -> (-13, -34)
        if (DistToSegment(p, new Vector2(-2f, -34f), new Vector2(-13f, -34f)) < 1.8f) return true;
        // Path South East: (2, -34) -> (13, -34)
        if (DistToSegment(p, new Vector2(2f, -34f), new Vector2(13f, -34f)) < 1.8f) return true;
        // Path West Farm: (-38, 2) -> (-38, 13)
        if (DistToSegment(p, new Vector2(-38f, 2f), new Vector2(-38f, 13f)) < 1.8f) return true;

        // 5. Sungai Eldara (X = -55) & Jembatan Lengkung:
        if (Mathf.Abs(pos.x + 55f) < 6.8f && Mathf.Abs(pos.z) < 52f) return true;
        if (Mathf.Abs(pos.x + 55f) < 8.2f && Mathf.Abs(pos.z) < 4.0f) return true;

        // 6. Gerbang Portal & Titik Tiba (Platform batu & obor):
        // Portal Rimba Belantara (-9.5, 26.5)
        if (Vector2.Distance(p, new Vector2(-9.5f, 26.5f)) < 3.4f) return true;
        if (Vector2.Distance(p, new Vector2(-7.5f, 24.0f)) < 2.0f) return true;
        // Portal Lembah Goblin (10.5, 26.0)
        if (Vector2.Distance(p, new Vector2(10.5f, 26.0f)) < 3.4f) return true;
        if (Vector2.Distance(p, new Vector2(8.5f, 24.0f)) < 2.0f) return true;

        // 7. Area Bangunan (Sesuai koordinat aktual 16 rumah di desa):
        if (Mathf.Abs(pos.x) < 9.0f && pos.z >= 35.5f && pos.z <= 48f) return true;     // Balai Desa (0, 42)
        if (Mathf.Abs(pos.x + 38f) < 8.0f && Mathf.Abs(pos.z - 28f) < 6.5f) return true; // Rumah Gadang (-38, 28)
        if (Mathf.Abs(pos.x - 26f) < 8.0f && Mathf.Abs(pos.z - 27f) < 7.5f) return true; // Pendopo Joglo (26, 27)
        if (Mathf.Abs(pos.x + 40f) < 7.0f && Mathf.Abs(pos.z - 16f) < 6.5f) return true; // Rumah Petani (-40, 16)
        if (Mathf.Abs(pos.x + 68f) < 8.0f && Mathf.Abs(pos.z - 15f) < 7.0f) return true; // Barn Gandum (-68, 15)
        if (Mathf.Abs(pos.x + 38f) < 7.0f && Mathf.Abs(pos.z + 29f) < 6.5f) return true; // Chalet Barat (-38, -29)
        if (Mathf.Abs(pos.x + 68f) < 7.5f && Mathf.Abs(pos.z + 24f) < 6.5f) return true; // Pondok Danau (-68, -24)
        if (Mathf.Abs(pos.x - 36f) < 7.0f && Mathf.Abs(pos.z - 17f) < 6.5f) return true; // Pandai Besi (36, 17)
        if (Mathf.Abs(pos.x - 49f) < 7.0f && Mathf.Abs(pos.z - 17f) < 6.5f) return true; // Storage Besi (49, 17)
        if (Mathf.Abs(pos.x - 36f) < 7.0f && Mathf.Abs(pos.z + 16f) < 6.5f) return true; // Cabin Timur (36, -16)
        if (Mathf.Abs(pos.x - 49f) < 7.0f && Mathf.Abs(pos.z + 16f) < 6.5f) return true; // Villa Modern (49, -16)
        if (Mathf.Abs(pos.x + 16f) < 7.0f && Mathf.Abs(pos.z + 34f) < 7.0f) return true; // A-Frame (-16, -34)
        if (Mathf.Abs(pos.x - 16f) < 7.0f && Mathf.Abs(pos.z + 34f) < 7.0f) return true; // Minka Dukun (16, -34)
        if (Mathf.Abs(pos.x + 14f) < 6.5f && Mathf.Abs(pos.z + 47f) < 6.5f) return true; // Gerbang Kiri (-14, -47)
        if (Mathf.Abs(pos.x - 14f) < 6.5f && Mathf.Abs(pos.z + 47f) < 6.5f) return true; // Gerbang Kanan (14, -47)

        return false;
    }

    public static GameObject BuildGrassTuft(Vector3 position, float scale, Transform parent, Material grassMat)
    {
        if (IsPositionOnStoneOrRoad(position)) return null;

        if (!sharedGrassMesh)
        {
            sharedGrassMesh = GenerateGrassMesh();
        }

        var go = new GameObject("Grass_Tuft");
        go.transform.SetParent(parent);
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
        go.transform.localScale = Vector3.one * scale;

        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = sharedGrassMesh;

        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = grassMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // Rumput kecil tidak perlu cast shadow berat
        mr.receiveShadows = true;

        var sway = go.AddComponent<GrassWindSway>();
        sway.swayIntensity = Random.Range(1.8f, 2.8f);
        sway.swaySpeed = Random.Range(1.2f, 1.8f);

        return go;
    }

    public static void BuildGrassClump(Vector3 center, int count, float radius, Transform parent, Material grassMat)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 circle = Random.insideUnitCircle * radius;
            Vector3 pos = center + new Vector3(circle.x, 0, circle.y);
            if (IsPositionOnStoneOrRoad(pos)) continue;
            float scale = Random.Range(0.85f, 1.25f);
            BuildGrassTuft(pos, scale, parent, grassMat);

            // 35% kesempatan menumbuhkan bunga 3D timbul di dalam rumpun rumput
            if (Random.value < 0.35f)
            {
                RealisticFlowerBuilder.FlowerColor col = (RealisticFlowerBuilder.FlowerColor)Random.Range(0, 5);
                RealisticFlowerBuilder.BuildFlower(pos + new Vector3(Random.Range(-0.25f, 0.25f), 0, Random.Range(-0.25f, 0.25f)),
                    col, Random.Range(0.85f, 1.20f), parent);
            }
        }
    }

    private static Mesh GenerateGrassMesh()
    {
        var mesh = new Mesh();
        mesh.name = "Shared_Realistic_Grass_Tuft";

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        // 5 quad saling silang membentuk rumpun mekar rimbun (0, 36, 72, 108, 144 derajat)
        float[] angles = { 0f, 36f, 72f, 108f, 144f };
        float width = 0.95f;
        float baseHeight = 0.85f;
        float halfW = width * 0.5f;

        for (int idxQuad = 0; idxQuad < angles.Length; idxQuad++)
        {
            float deg = angles[idxQuad];
            int baseIdx = verts.Count;
            Quaternion rot = Quaternion.Euler(0, deg, 0);

            // Variasi tinggi bilah: bilah tengah lebih tinggi dan timbul (0.95m), bilah luar melengkung (0.75m)
            float h = (idxQuad % 2 == 0) ? baseHeight * 1.12f : baseHeight * 0.88f;

            Vector3 right = rot * Vector3.right * halfW;
            Vector3 forward = rot * Vector3.forward;

            // Dasar rumput di tanah (Y = 0)
            Vector3 b0 = -right;
            Vector3 b1 =  right;

            // Puncak rumput mekar melengkung ke luar secara alami
            Vector3 t0 = -right * 1.25f + Vector3.up * h;
            Vector3 t1 =  right * 1.25f + Vector3.up * h;

            verts.Add(b0);
            verts.Add(b1);
            verts.Add(t1);
            verts.Add(t0);

            // Normal melengkung ke atas agar shading rumput cerah dan menyerap cahaya matahari lembut
            Vector3 n0 = (Vector3.up * 0.8f - right * 0.3f).normalized;
            Vector3 n1 = (Vector3.up * 0.8f + right * 0.3f).normalized;

            norms.Add(n0);
            norms.Add(n1);
            norms.Add(n1);
            norms.Add(n0);

            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(1f, 1f));
            uvs.Add(new Vector2(0f, 1f));

            // Segitiga depan
            tris.Add(baseIdx + 0);
            tris.Add(baseIdx + 2);
            tris.Add(baseIdx + 1);

            tris.Add(baseIdx + 0);
            tris.Add(baseIdx + 3);
            tris.Add(baseIdx + 2);

            // Segitiga belakang (two-sided)
            tris.Add(baseIdx + 0);
            tris.Add(baseIdx + 1);
            tris.Add(baseIdx + 2);

            tris.Add(baseIdx + 0);
            tris.Add(baseIdx + 2);
            tris.Add(baseIdx + 3);
        }

        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);

        return mesh;
    }
}
#endif


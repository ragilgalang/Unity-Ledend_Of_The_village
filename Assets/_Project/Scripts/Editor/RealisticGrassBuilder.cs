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
    private const string GrassMeshFolder = "Assets/_Project/Art/MedievalVillage/Meshes";
    private const string GrassMeshAssetPath = GrassMeshFolder + "/Shared_Realistic_Grass_Tuft.asset";
    private static Mesh sharedGrassMesh;

    public static Mesh UpdateSharedGrassMeshAsset()
    {
        if (!AssetDatabase.IsValidFolder(GrassMeshFolder))
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/MedievalVillage"))
            {
                if (!AssetDatabase.IsValidFolder("Assets/_Project/Art"))
                    AssetDatabase.CreateFolder("Assets", "_Project/Art");
                AssetDatabase.CreateFolder("Assets/_Project/Art", "MedievalVillage");
            }
            AssetDatabase.CreateFolder("Assets/_Project/Art/MedievalVillage", "Meshes");
        }

        var assetMesh = AssetDatabase.LoadAssetAtPath<Mesh>(GrassMeshAssetPath);
        if (assetMesh == null || assetMesh.bounds.min.y > -0.08f || assetMesh.vertexCount < 35)
        {
            var generated = GenerateGrassMesh();
            if (assetMesh == null)
            {
                AssetDatabase.CreateAsset(generated, GrassMeshAssetPath);
                assetMesh = AssetDatabase.LoadAssetAtPath<Mesh>(GrassMeshAssetPath);
            }
            else
            {
                EditorUtility.CopySerialized(generated, assetMesh);
            }
            AssetDatabase.SaveAssets();
        }

        sharedGrassMesh = assetMesh;
        return sharedGrassMesh;
    }

    public static void AnchorGrassToTerrain(Transform grassTransform)
    {
        if (grassTransform == null) return;
        Vector3 p = grassTransform.position;
        float scale = Mathf.Max(0.25f, grassTransform.localScale.y);

        Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(p.x, p.z, out float meshY, out Vector3 normal);
        float yaw = grassTransform.eulerAngles.y;

        if (Eldara.SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(p.x, p.z))
        {
            grassTransform.position = new Vector3(p.x, meshY - 0.015f, p.z);
            grassTransform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return;
        }

        // Di lereng bukit, miringkan 72% mengikuti normal tanah & tanamkan dasar rumput agar bebas mengambang
        float slopeDrop = Eldara.SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(p.x, p.z, 0.35f * scale);
        float sink = Mathf.Clamp(0.03f * scale + slopeDrop * 0.45f + (1f - normal.y) * 0.14f, 0.02f, 0.25f);
        grassTransform.position = new Vector3(p.x, meshY - sink, p.z);

        Vector3 tiltedUp = Vector3.Slerp(Vector3.up, normal, 0.72f).normalized;
        grassTransform.rotation = Quaternion.FromToRotation(Vector3.up, tiltedUp) * Quaternion.Euler(0f, yaw, 0f);
    }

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
        // Civic Forecourt Balai Desa: (-7.5, 35.6) s/d (7.5, 35.6) -> lebar 4.6m = 2.7m
        if (DistToSegment(p, new Vector2(-7.8f, 35.6f), new Vector2(7.8f, 35.6f)) < 2.7f) return true;
        // Avenue South: (0, -10.2) s/d (0, -88) -> lebar 4.4m = 2.6m
        if (DistToSegment(p, new Vector2(0f, -10.2f), new Vector2(0f, -88f)) < 2.6f) return true;
        // Avenue East: (10.2, 0) s/d (66, 0) -> lebar 4.2m = 2.5f
        if (DistToSegment(p, new Vector2(10.2f, 0f), new Vector2(66f, 0f)) < 2.5f) return true;
        // Avenue West (East Side): (-9.2, 0) s/d (-46.2, 0) -> lebar 4.0m = 2.4m
        if (DistToSegment(p, new Vector2(-9.2f, 0f), new Vector2(-46.2f, 0f)) < 2.4f) return true;
        // Avenue West (West Side): (-77.5, 0) s/d (-93.0, 0) -> lebar 4.0m = 2.4m
        if (DistToSegment(p, new Vector2(-77.5f, 0f), new Vector2(-93.0f, 0f)) < 2.4f) return true;

        // 4. Jalan Setapak Cabang ke seluruh 16 rumah & 3 portal (lebar 2.6..3.0m -> clearance 1.8m):
        // Path to Gadang & Joglo (simetris kiri/kanan)
        if (DistToSegment(p, new Vector2(-16.2f, 16.2f), new Vector2(-24f, 25f)) < 1.8f) return true;
        if (DistToSegment(p, new Vector2(16.2f, 16.2f), new Vector2(24f, 25f)) < 1.8f) return true;
        // Kawasan Timur (Pandai Besi, Cabin Timur, Storage Timur, Villa Modern, Treehouse)
        if (DistToSegment(p, new Vector2(36f, 1.5f), new Vector2(36f, 14f)) < 1.8f) return true;
        if (DistToSegment(p, new Vector2(36f, -1.5f), new Vector2(36f, -14f)) < 1.8f) return true;
        if (DistToSegment(p, new Vector2(49f, 1.5f), new Vector2(49f, 14f)) < 1.8f) return true;
        if (DistToSegment(p, new Vector2(49f, -1.5f), new Vector2(49f, -14f)) < 1.8f) return true;
        if (DistToSegment(p, new Vector2(65.5f, 1.5f), new Vector2(65.5f, 29.0f)) < 1.7f) return true;
        if (DistToSegment(p, new Vector2(65.5f, 29.0f), new Vector2(71.5f, 37.0f)) < 1.7f) return true;
        // Kawasan Selatan (A-Frame, Minka, Rumah Gerbang Kiri & Kanan)
        if (DistToSegment(p, new Vector2(-1.5f, -34f), new Vector2(-13f, -34f)) < 1.8f) return true;
        if (DistToSegment(p, new Vector2(1.5f, -34f), new Vector2(13f, -34f)) < 1.8f) return true;
        if (DistToSegment(p, new Vector2(-1.5f, -40.5f), new Vector2(-14f, -40.5f)) < 1.7f) return true;
        if (DistToSegment(p, new Vector2(-14f, -40.5f), new Vector2(-14f, -43.5f)) < 1.7f) return true;
        if (DistToSegment(p, new Vector2(1.5f, -40.5f), new Vector2(14f, -40.5f)) < 1.7f) return true;
        if (DistToSegment(p, new Vector2(14f, -40.5f), new Vector2(14f, -43.5f)) < 1.7f) return true;
        // Kawasan Barat & Danau (Petani, Chalet Barat, Barn Gandum, Pondok Danau, Portal Lautan)
        if (DistToSegment(p, new Vector2(-36f, 1.5f), new Vector2(-36f, 14f)) < 1.8f) return true;
        if (DistToSegment(p, new Vector2(-16.26f, -16.26f), new Vector2(-27.2f, -27.2f)) < 1.8f) return true;
        if (DistToSegment(p, new Vector2(-85f, 1.5f), new Vector2(-85f, 14f)) < 1.9f) return true;
        if (DistToSegment(p, new Vector2(-85.0f, -1.5f), new Vector2(-85.0f, -11.5f)) < 1.8f) return true;
        if (DistToSegment(p, new Vector2(-85.0f, -11.5f), new Vector2(-78.8f, -11.5f)) < 1.8f) return true;
        if (DistToSegment(p, new Vector2(-78.8f, -11.5f), new Vector2(-78.8f, -14.1f)) < 1.8f) return true;
        if (DistToSegment(p, new Vector2(-28f, -1.5f), new Vector2(-28f, -9.8f)) < 1.8f) return true;

        // 5. Danau Desa Eldara (-62, 0) & Jembatan Lengkung:
        if (Eldara.SmoothMinecraftWorldGenerator.SampleVillageLakeNormDist(pos.x, pos.z) <= 1.08f) return true;
        if (Mathf.Abs(pos.x + 62f) < 17.5f && Mathf.Abs(pos.z) < 4.0f) return true;

        // 6. Gerbang Portal & Titik Tiba (Platform batu & obor):
        // Portal Rimba Belantara (-9.5, 26.5)
        if (Vector2.Distance(p, new Vector2(-9.5f, 26.5f)) < 3.4f) return true;
        if (Vector2.Distance(p, new Vector2(-7.5f, 24.0f)) < 2.0f) return true;
        // Portal Lembah Goblin (10.5, 26.0)
        if (Vector2.Distance(p, new Vector2(10.5f, 26.0f)) < 3.4f) return true;
        if (Vector2.Distance(p, new Vector2(8.5f, 24.0f)) < 2.0f) return true;
        // Portal Dunia Lautan (-28, -12) & Sawah Villager Desa (-37.6, -10.5)
        if (Vector2.Distance(p, new Vector2(-28f, -12f)) < 3.6f) return true;
        if (pos.x >= -43.4f && pos.x <= -32.8f && pos.z >= -14.2f && pos.z <= -6.6f) return true;

        // 7. Area Bangunan (Sesuai koordinat simetris aktual 16 rumah di desa):
        if (Mathf.Abs(pos.x) < 9.0f && pos.z >= 35.5f && pos.z <= 48f) return true;     // Balai Desa (0, 42)
        if (Mathf.Abs(pos.x + 26f) < 8.0f && Mathf.Abs(pos.z - 27f) < 7.0f) return true; // Rumah Gadang (-26, 27)
        if (Mathf.Abs(pos.x - 26f) < 8.0f && Mathf.Abs(pos.z - 27f) < 7.5f) return true; // Pendopo Joglo (26, 27)
        if (Mathf.Abs(pos.x + 36f) < 7.0f && Mathf.Abs(pos.z - 17f) < 6.5f) return true; // Rumah Petani (-36, 17)
        if (Mathf.Abs(pos.x + 85f) < 8.0f && Mathf.Abs(pos.z - 17f) < 7.0f) return true; // Barn Gandum (-85, 17)
        if (Mathf.Abs(pos.x + 30f) < 7.0f && Mathf.Abs(pos.z + 30f) < 7.0f) return true; // Chalet Barat (-30, -30)
        if (Mathf.Abs(pos.x + 81.1f) < 7.5f && Mathf.Abs(pos.z + 17.7f) < 6.8f) return true; // Pondok Danau (-81.1, -17.7)
        if (Mathf.Abs(pos.x + 91.5f) < 3.6f && Mathf.Abs(pos.z + 8.5f) < 3.6f) return true;  // Menara Sayap Barat (-91.5, -8.5)
        if (Mathf.Abs(pos.x - 36f) < 7.0f && Mathf.Abs(pos.z - 17f) < 6.5f) return true; // Pandai Besi (36, 17)
        if (Mathf.Abs(pos.x - 49f) < 7.0f && Mathf.Abs(pos.z - 17f) < 6.5f) return true; // Storage Besi (49, 17)
        if (Mathf.Abs(pos.x - 36f) < 7.0f && Mathf.Abs(pos.z + 17f) < 6.5f) return true; // Cabin Timur (36, -17)
        if (Mathf.Abs(pos.x - 49f) < 7.0f && Mathf.Abs(pos.z + 17f) < 6.5f) return true; // Villa Modern (49, -17)
        if (Mathf.Abs(pos.x + 16f) < 7.0f && Mathf.Abs(pos.z + 34f) < 7.0f) return true; // A-Frame (-16, -34)
        if (Mathf.Abs(pos.x - 16f) < 7.0f && Mathf.Abs(pos.z + 34f) < 7.0f) return true; // Minka Dukun (16, -34)
        if (Mathf.Abs(pos.x + 14f) < 6.5f && Mathf.Abs(pos.z + 47f) < 6.5f) return true; // Gerbang Kiri (-14, -47)
        if (Mathf.Abs(pos.x - 14f) < 6.5f && Mathf.Abs(pos.z + 47f) < 6.5f) return true; // Gerbang Kanan (14, -47)
        if (Mathf.Abs(pos.x - 74f) < 7.5f && Mathf.Abs(pos.z - 40f) < 7.5f) return true; // Rumah Pohon (74, 40)

        return false;
    }

    public static GameObject BuildGrassTuft(Vector3 position, float scale, Transform parent, Material grassMat)
    {
        if (IsPositionOnStoneOrRoad(position)) return null;

        if (!sharedGrassMesh || sharedGrassMesh.bounds.min.y > -0.08f)
        {
            sharedGrassMesh = UpdateSharedGrassMeshAsset();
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

        if (Mathf.Abs(position.x) <= Eldara.SmoothMinecraftWorldGenerator.WorldHalfSize &&
            Mathf.Abs(position.z) <= Eldara.SmoothMinecraftWorldGenerator.WorldHalfSize)
        {
            AnchorGrassToTerrain(go.transform);
        }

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

        // 5 quad lengkung saling silang membentuk rumpun mekar rimbun (0, 36, 72, 108, 144 derajat)
        // Setiap bilah memiliki root skirt hingga Y = -0.15m & lengkungan 3 segmen agar menyatu organik di lereng curam
        float[] angles = { 0f, 36f, 72f, 108f, 144f };
        float width = 0.90f;
        float baseHeight = 0.78f;
        float halfW = width * 0.5f;

        for (int idxQuad = 0; idxQuad < angles.Length; idxQuad++)
        {
            float deg = angles[idxQuad];
            Quaternion rot = Quaternion.Euler(0, deg, 0);

            float h = (idxQuad % 2 == 0) ? baseHeight * 1.12f : baseHeight * 0.88f;
            float archDir = (idxQuad % 2 == 0) ? 1f : -1f;

            Vector3 right = rot * Vector3.right * halfW;
            Vector3 forward = rot * Vector3.forward;

            // 4 baris ketinggian (akar bawah tanah -> leher tanah -> lengkungan tengah -> pucuk mekar)
            Vector3[] leftPts = new Vector3[4];
            Vector3[] rightPts = new Vector3[4];
            Vector3[] rowNormsL = new Vector3[4];
            Vector3[] rowNormsR = new Vector3[4];
            float[] vCoords = { 0.0f, 0.06f, 0.52f, 1.0f };

            // Baris 0: akar tertanam di tanah (Y = -0.15m)
            leftPts[0]  = -right * 0.76f + Vector3.up * -0.15f;
            rightPts[0] =  right * 0.76f + Vector3.up * -0.15f;

            // Baris 1: leher permukaan tanah (Y = -0.01m)
            leftPts[1]  = -right * 0.86f + Vector3.up * -0.01f;
            rightPts[1] =  right * 0.86f + Vector3.up * -0.01f;

            // Baris 2: lengkungan tengah
            leftPts[2]  = -right * 1.08f + Vector3.up * (h * 0.52f) + forward * (0.045f * archDir);
            rightPts[2] =  right * 1.08f + Vector3.up * (h * 0.52f) + forward * (0.045f * archDir);

            // Baris 3: puncak rumput melengkung alami
            leftPts[3]  = -right * 1.28f + Vector3.up * h + forward * (0.14f * archDir);
            rightPts[3] =  right * 1.28f + Vector3.up * h + forward * (0.14f * archDir);

            for (int r = 0; r < 4; r++)
            {
                rowNormsL[r] = (Vector3.up * 0.85f - right * 0.22f + forward * (0.12f * archDir)).normalized;
                rowNormsR[r] = (Vector3.up * 0.85f + right * 0.22f + forward * (0.12f * archDir)).normalized;
            }

            int baseIdx = verts.Count;
            for (int r = 0; r < 4; r++)
            {
                verts.Add(leftPts[r]);
                verts.Add(rightPts[r]);
                norms.Add(rowNormsL[r]);
                norms.Add(rowNormsR[r]);
                uvs.Add(new Vector2(0f, vCoords[r]));
                uvs.Add(new Vector2(1f, vCoords[r]));
            }

            for (int r = 0; r < 3; r++)
            {
                int l0 = baseIdx + r * 2;
                int r0 = l0 + 1;
                int l1 = l0 + 2;
                int r1 = l0 + 3;

                // Sisi depan
                tris.Add(l0); tris.Add(r1); tris.Add(r0);
                tris.Add(l0); tris.Add(l1); tris.Add(r1);

                // Sisi belakang (two-sided)
                tris.Add(l0); tris.Add(r0); tris.Add(r1);
                tris.Add(l0); tris.Add(r1); tris.Add(l1);
            }
        }

        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);

        return mesh;
    }
}
#endif


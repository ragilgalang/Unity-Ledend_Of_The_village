#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Generator Bunga 3D Timbul Realistis (Volumetric 3D Wildflowers) untuk Desa Eldara.
/// Menghasilkan tanaman bunga 3D fisik dengan batang, daun, kelopak mekar berlapis,
/// dan goyangan angin dinamis:
/// - 5 Varietas warna: Poppy Merah, Dandelion Emas, Bluebell Biru, Lavender Ungu, Aster Putih.
/// - Berdiri tegak di atas tanah (tinggi 0.55m - 0.85m) sehingga benar-benar "timbul" dari rumput.
/// - Dilengkapi animasi goyangan angin dinamis (GrassWindSway).
/// - Material PBR dengan penerimaan bayangan lembut (soft shadows).
/// </summary>
public static class RealisticFlowerBuilder
{
    public enum FlowerColor
    {
        RedPoppy,        // Bunga Poppy Merah Cerah
        GoldenDandelion, // Bunga Dandelion / Marigold Kuning Emas
        SkyBluebell,     // Bunga Bluebell Biru Langit
        MysticPurple,    // Bunga Lavender / Violet Ungu
        WhiteDaisy       // Bunga Aster Chamomile Putih
    }

    private const string FlowerMeshFolder = "Assets/_Project/Art/MedievalVillage/Meshes";
    private const string FlowerMeshAssetPath = FlowerMeshFolder + "/Shared_Realistic_Flower_Mesh.asset";
    private static Mesh sharedFlowerMesh;
    private static Material stemMaterial;
    private static Dictionary<FlowerColor, Material> blossomMaterials = new Dictionary<FlowerColor, Material>();

    public static Mesh UpdateSharedFlowerMeshAsset()
    {
        if (!AssetDatabase.IsValidFolder(FlowerMeshFolder))
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/MedievalVillage"))
            {
                if (!AssetDatabase.IsValidFolder("Assets/_Project/Art"))
                    AssetDatabase.CreateFolder("Assets", "_Project/Art");
                AssetDatabase.CreateFolder("Assets/_Project/Art", "MedievalVillage");
            }
            AssetDatabase.CreateFolder("Assets/_Project/Art/MedievalVillage", "Meshes");
        }

        var assetMesh = AssetDatabase.LoadAssetAtPath<Mesh>(FlowerMeshAssetPath);
        if (assetMesh == null || assetMesh.bounds.min.y > -0.08f || assetMesh.vertexCount < 60)
        {
            var generated = GenerateFlowerMesh();
            if (assetMesh == null)
            {
                AssetDatabase.CreateAsset(generated, FlowerMeshAssetPath);
                assetMesh = AssetDatabase.LoadAssetAtPath<Mesh>(FlowerMeshAssetPath);
            }
            else
            {
                EditorUtility.CopySerialized(generated, assetMesh);
            }
            AssetDatabase.SaveAssets();
        }

        sharedFlowerMesh = assetMesh;
        return sharedFlowerMesh;
    }

    public static void AnchorFlowerToTerrain(Transform flowerTransform)
    {
        if (flowerTransform == null) return;
        Vector3 p = flowerTransform.position;
        float scale = Mathf.Max(0.25f, flowerTransform.localScale.y);

        Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(p.x, p.z, out float meshY, out Vector3 normal);
        float yaw = flowerTransform.eulerAngles.y;

        if (Eldara.SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(p.x, p.z))
        {
            flowerTransform.position = new Vector3(p.x, meshY - 0.015f, p.z);
            flowerTransform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return;
        }

        // Bunga lereng condong 48% mengikuti kontur tanah & pangkal batang ditanam agar tidak menggantung
        float slopeDrop = Eldara.SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(p.x, p.z, 0.25f * scale);
        float sink = Mathf.Clamp(0.025f * scale + slopeDrop * 0.45f + (1f - normal.y) * 0.12f, 0.02f, 0.20f);
        flowerTransform.position = new Vector3(p.x, meshY - sink, p.z);

        Vector3 tiltedUp = Vector3.Slerp(Vector3.up, normal, 0.48f).normalized;
        flowerTransform.rotation = Quaternion.FromToRotation(Vector3.up, tiltedUp) * Quaternion.Euler(0f, yaw, 0f);
    }

    private static Material GetStemMaterial()
    {
        if (stemMaterial) return stemMaterial;

        string matPath = "Assets/_Project/Art/MedievalVillage/Materials/M_Flower_Stem.mat";
        stemMaterial = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!stemMaterial)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            stemMaterial = new Material(shader);
            stemMaterial.name = "M_Flower_Stem";
            stemMaterial.color = new Color(0.22f, 0.58f, 0.16f, 1f); // Hijau tangkai segar
            stemMaterial.SetFloat("_Smoothness", 0.3f);
            AssetDatabase.CreateAsset(stemMaterial, matPath);
        }
        return stemMaterial;
    }

    private static Material GetBlossomMaterial(FlowerColor color)
    {
        if (blossomMaterials.TryGetValue(color, out var existingMat) && existingMat != null)
            return existingMat;

        string matName = $"M_Flower_{color}";
        string matPath = $"Assets/_Project/Art/MedievalVillage/Materials/{matName}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);

        Color blossomCol;
        switch (color)
        {
            case FlowerColor.RedPoppy:
                blossomCol = new Color(0.92f, 0.14f, 0.18f, 1f); // Merah ruby menyala
                break;
            case FlowerColor.GoldenDandelion:
                blossomCol = new Color(1.0f, 0.82f, 0.10f, 1f); // Kuning emas dandelion
                break;
            case FlowerColor.SkyBluebell:
                blossomCol = new Color(0.20f, 0.56f, 0.98f, 1f); // Biru royal cerah
                break;
            case FlowerColor.MysticPurple:
                blossomCol = new Color(0.70f, 0.35f, 0.88f, 1f); // Ungu lavender anggun
                break;
            case FlowerColor.WhiteDaisy:
            default:
                blossomCol = new Color(0.98f, 0.98f, 0.95f, 1f); // Putih bersih chamomile
                break;
        }

        if (!mat)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
            mat.name = matName;
            mat.color = blossomCol;
            mat.SetFloat("_Smoothness", 0.25f);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            mat.color = blossomCol;
        }

        blossomMaterials[color] = mat;
        return mat;
    }

    /// <summary>
    /// Membuat satu tanaman bunga 3D timbul lengkap dengan tangkai, daun, dan mahkota mekar
    /// </summary>
    public static GameObject BuildFlower(Vector3 position, FlowerColor color, float scale, Transform parent)
    {
        if (RealisticGrassBuilder.IsPositionOnStoneOrRoad(position)) return null;

        if (!sharedFlowerMesh || sharedFlowerMesh.bounds.min.y > -0.08f)
        {
            sharedFlowerMesh = UpdateSharedFlowerMeshAsset();
        }

        var go = new GameObject($"Flower_{color}");
        go.transform.SetParent(parent);
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
        go.transform.localScale = Vector3.one * scale;

        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = sharedFlowerMesh;

        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = new Material[] { GetStemMaterial(), GetBlossomMaterial(color) };
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = true;

        var sway = go.AddComponent<GrassWindSway>();
        sway.swayIntensity = Random.Range(3.0f, 4.5f);
        sway.swaySpeed = Random.Range(1.4f, 2.0f);

        if (Mathf.Abs(position.x) <= Eldara.SmoothMinecraftWorldGenerator.WorldHalfSize &&
            Mathf.Abs(position.z) <= Eldara.SmoothMinecraftWorldGenerator.WorldHalfSize)
        {
            AnchorFlowerToTerrain(go.transform);
        }

        return go;
    }

    /// <summary>
    /// Menanam serumpun bunga liar 3D (3 s/d 8 tangkai) mekar bersama
    /// </summary>
    public static void BuildFlowerClump(Vector3 center, int count, float radius, Transform parent, FlowerColor? preferredColor = null)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 circle = Random.insideUnitCircle * radius;
            Vector3 pos = center + new Vector3(circle.x, 0, circle.y);
            if (RealisticGrassBuilder.IsPositionOnStoneOrRoad(pos)) continue;

            FlowerColor color = preferredColor ?? (FlowerColor)Random.Range(0, 5);
            float scale = Random.Range(0.85f, 1.25f);
            BuildFlower(pos, color, scale, parent);
        }
    }

    /// <summary>
    /// Menanam garis batas taman bunga (flower border / bed) di tepi jalan atau pekarangan
    /// </summary>
    public static void BuildFlowerBorder(Vector3 start, Vector3 end, int count, float width, Transform parent, FlowerColor? preferredColor = null)
    {
        Vector3 dir = end - start;
        Vector3 right = Vector3.Cross(Vector3.up, dir.normalized);

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / (float)Mathf.Max(1, count - 1);
            float offset = Random.Range(-width * 0.5f, width * 0.5f);
            Vector3 pos = Vector3.Lerp(start, end, t) + right * offset;

            if (RealisticGrassBuilder.IsPositionOnStoneOrRoad(pos)) continue;

            FlowerColor color = preferredColor ?? (FlowerColor)Random.Range(0, 5);
            float scale = Random.Range(0.85f, 1.25f);
            BuildFlower(pos, color, scale, parent);
        }
    }

    /// <summary>
    /// Menanam lengkungan taman bunga (flower arc) melingkar rapi membingkai portal, plaza, atau pohon
    /// </summary>
    public static void BuildFlowerArc(Vector3 center, float radius, float startAngleDeg, float endAngleDeg, int count, float radialWidth, Transform parent, FlowerColor? preferredColor = null)
    {
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / (float)Mathf.Max(1, count - 1);
            float ang = Mathf.Lerp(startAngleDeg, endAngleDeg, t) * Mathf.Deg2Rad;
            float r = radius + Random.Range(-radialWidth * 0.5f, radialWidth * 0.5f);
            Vector3 pos = center + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);

            if (RealisticGrassBuilder.IsPositionOnStoneOrRoad(pos)) continue;

            FlowerColor color = preferredColor ?? (FlowerColor)Random.Range(0, 5);
            float scale = Random.Range(0.85f, 1.25f);
            BuildFlower(pos, color, scale, parent);
        }
    }

    /// <summary>
    /// Menghasilkan Mesh Bunga Wildflower Rumpun Ganda 3D Prosedural:
    /// Submesh 0 = 2 Tangkai Melengkung + Pangkal Akar Bawah Tanah (Y=-0.16m) + 5 Daun Basal & Batang
    /// Submesh 1 = 2 Mahkota Kelopak Mekar Cupped & Putik Alami
    /// </summary>
    private static Mesh GenerateFlowerMesh()
    {
        var mesh = new Mesh();
        mesh.name = "Shared_Realistic_Flower_Mesh";
        mesh.subMeshCount = 2;

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();

        var trisStem = new List<int>();
        var trisBlossom = new List<int>();

        void AddDoubleSidedQuad(List<int> trisTarget, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
                                Vector3 n0, Vector3 n1, Vector3 n2, Vector3 n3,
                                Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
        {
            int b = verts.Count;
            verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
            norms.Add(n0); norms.Add(n1); norms.Add(n2); norms.Add(n3);
            uvs.Add(uv0); uvs.Add(uv1); uvs.Add(uv2); uvs.Add(uv3);

            trisTarget.Add(b + 0); trisTarget.Add(b + 2); trisTarget.Add(b + 1);
            trisTarget.Add(b + 0); trisTarget.Add(b + 3); trisTarget.Add(b + 2);
            trisTarget.Add(b + 0); trisTarget.Add(b + 1); trisTarget.Add(b + 2);
            trisTarget.Add(b + 0); trisTarget.Add(b + 2); trisTarget.Add(b + 3);
        }

        void AddCurvedStem(Vector3 rootPos, Vector3 midPos, Vector3 topPos, float halfWidth)
        {
            float[] stemAngles = { 0f, 90f };
            foreach (float deg in stemAngles)
            {
                Quaternion rot = Quaternion.Euler(0, deg, 0);
                Vector3 r = rot * Vector3.right * halfWidth;
                Vector3 n = (rot * Vector3.forward + Vector3.up * 0.35f).normalized;

                AddDoubleSidedQuad(
                    trisStem,
                    rootPos - r, rootPos + r, midPos + r, midPos - r,
                    n, n, n, n,
                    new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 0.5f), new Vector2(0, 0.5f)
                );
                AddDoubleSidedQuad(
                    trisStem,
                    midPos - r, midPos + r, topPos + r, topPos - r,
                    n, n, n, n,
                    new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 1), new Vector2(0, 1)
                );
            }
        }

        void AddLeafBlade(Vector3 origin, Vector3 tipOffset, float halfWidth)
        {
            Vector3 tip = origin + tipOffset;
            Vector3 flatDir = new Vector3(tipOffset.x, 0f, tipOffset.z);
            Vector3 side = flatDir.sqrMagnitude > 1e-5f
                ? Vector3.Cross(Vector3.up, flatDir).normalized * halfWidth
                : Vector3.right * halfWidth;
            Vector3 n = (Vector3.up * 0.85f + flatDir.normalized * 0.35f).normalized;

            Vector3 mid = origin + tipOffset * 0.55f + Vector3.up * 0.02f;
            int b = verts.Count;
            verts.Add(origin);
            verts.Add(mid + side);
            verts.Add(tip);
            verts.Add(mid - side);
            norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
            uvs.Add(new Vector2(0.5f, 0f));
            uvs.Add(new Vector2(1f, 0.5f));
            uvs.Add(new Vector2(0.5f, 1f));
            uvs.Add(new Vector2(0f, 0.5f));

            trisStem.Add(b + 0); trisStem.Add(b + 2); trisStem.Add(b + 1);
            trisStem.Add(b + 0); trisStem.Add(b + 3); trisStem.Add(b + 2);
            trisStem.Add(b + 0); trisStem.Add(b + 1); trisStem.Add(b + 2);
            trisStem.Add(b + 0); trisStem.Add(b + 2); trisStem.Add(b + 3);
        }

        void AddBlossomHead(Vector3 headCenter, Vector3 tiltUp, float petalRadius, float cupHeight)
        {
            Quaternion tiltRot = Quaternion.FromToRotation(Vector3.up, tiltUp.normalized);
            float[] petalAngles = { 0f, 45f, 90f, 135f };
            foreach (float deg in petalAngles)
            {
                Quaternion rot = tiltRot * Quaternion.Euler(0, deg, 0);
                Vector3 r = rot * Vector3.right * petalRadius;
                Vector3 upDir = rot * Vector3.up;

                Vector3 b0 = headCenter - r * 0.24f;
                Vector3 b1 = headCenter + r * 0.24f;
                Vector3 t0 = headCenter - r + upDir * cupHeight;
                Vector3 t1 = headCenter + r + upDir * cupHeight;

                Vector3 n0 = (upDir * 0.82f - r.normalized * 0.45f).normalized;
                Vector3 n1 = (upDir * 0.82f + r.normalized * 0.45f).normalized;

                AddDoubleSidedQuad(
                    trisBlossom,
                    b0, b1, t1, t0,
                    n0, n1, n1, n0,
                    new Vector2(0.25f, 0f), new Vector2(0.75f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
                );
            }

            // Piringan pusat putik bunga
            int cBase = verts.Count;
            float diskR = petalRadius * 0.36f;
            int segs = 8;
            Vector3 diskUp = tiltUp.normalized;
            verts.Add(headCenter + diskUp * 0.025f);
            norms.Add(diskUp);
            uvs.Add(new Vector2(0.5f, 0.5f));

            for (int i = 0; i <= segs; i++)
            {
                float ang = (i % segs) * Mathf.PI * 2f / segs;
                Vector3 radial = tiltRot * new Vector3(Mathf.Cos(ang) * diskR, 0.028f, Mathf.Sin(ang) * diskR);
                verts.Add(headCenter + radial);
                norms.Add(diskUp);
                uvs.Add(new Vector2(0.5f + Mathf.Cos(ang) * 0.5f, 0.5f + Mathf.Sin(ang) * 0.5f));
            }
            for (int i = 1; i <= segs; i++)
            {
                trisBlossom.Add(cBase);
                trisBlossom.Add(cBase + i);
                trisBlossom.Add(cBase + i + 1);
            }
        }

        // 1. Tangkai Utama (akar -0.16m -> 0.22m -> puncak 0.48m) + Bunga Utama
        Vector3 mainRoot = new Vector3(0f, -0.16f, 0f);
        Vector3 mainMid  = new Vector3(0.015f, 0.20f, 0.01f);
        Vector3 mainTop  = new Vector3(0.035f, 0.48f, 0.03f);
        AddCurvedStem(mainRoot, mainMid, mainTop, 0.020f);

        // 2. Tangkai Pendamping Lebih Rendah (agar terlihat seperti rumpun bunga liar organik)
        Vector3 sideRoot = new Vector3(0.02f, -0.16f, -0.02f);
        Vector3 sideMid  = new Vector3(0.06f, 0.12f, -0.04f);
        Vector3 sideTop  = new Vector3(0.11f, 0.34f, -0.08f);
        AddCurvedStem(sideRoot, sideMid, sideTop, 0.016f);

        // 3. Daun Roset Basal (memeluk tanah) + Daun Batang
        AddLeafBlade(new Vector3(0f, 0.03f, 0f),  new Vector3(-0.15f, 0.04f,  0.07f), 0.055f);
        AddLeafBlade(new Vector3(0f, 0.04f, 0f),  new Vector3( 0.14f, 0.03f,  0.10f), 0.052f);
        AddLeafBlade(new Vector3(0f, 0.05f, 0f),  new Vector3(-0.04f, 0.04f, -0.15f), 0.050f);
        AddLeafBlade(mainMid + new Vector3(0f, -0.02f, 0f), new Vector3(-0.12f, 0.05f, -0.04f), 0.045f);
        AddLeafBlade(mainMid + new Vector3(0f,  0.09f, 0f), new Vector3( 0.12f, 0.04f,  0.05f), 0.042f);

        // 4. Dua Kepala Bunga Mekar Natural
        AddBlossomHead(mainTop, new Vector3(0.06f, 1.0f, 0.05f), 0.15f, 0.085f);
        AddBlossomHead(sideTop, new Vector3(0.18f, 1.0f, -0.14f), 0.105f, 0.065f);

        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);

        mesh.SetTriangles(trisStem, 0);
        mesh.SetTriangles(trisBlossom, 1);
        mesh.RecalculateBounds();

        return mesh;
    }
}
#endif


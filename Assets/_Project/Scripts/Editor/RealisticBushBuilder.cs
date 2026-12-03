#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Generator Semak Hutan & Semak Pegunungan 3D Realistis (Botanical 3D Shrubs & Ferns).
/// Menggantikan model semak low-poly bersudut / bertangkai merah agar menyatu mulus
/// dengan pohon botani realistis, rumput 3D, dan lanskap bukit/gunung Eldara.
/// Batang berkayu tertanam hingga Y = -0.55m sehingga tidak pernah melayang di lereng curam.
/// </summary>
public static class RealisticBushBuilder
{
    public enum ShrubStyle
    {
        ForestBush,
        AlpineFern,
        AutumnShrub
    }

    private const string BushMeshFolder = "Assets/_Project/Art/ProceduralTrees";
    private const int VariantCount = 3;

    public static void EnsureAllBushMeshes()
    {
        if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/ProceduralTrees"))
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art"))
                AssetDatabase.CreateFolder("Assets", "_Project/Art");
            AssetDatabase.CreateFolder("Assets/_Project/Art", "ProceduralTrees");
        }

        bool dirty = false;
        foreach (ShrubStyle style in System.Enum.GetValues(typeof(ShrubStyle)))
        {
            for (int v = 0; v < VariantCount; v++)
            {
                string trunkPath = $"{BushMeshFolder}/Mesh_ShrubTrunk_{style}_v{v}.asset";
                string leafPath = $"{BushMeshFolder}/Mesh_ShrubLeaf_{style}_v{v}.asset";

                var existingT = AssetDatabase.LoadAssetAtPath<Mesh>(trunkPath);
                var existingL = AssetDatabase.LoadAssetAtPath<Mesh>(leafPath);
                if (existingT != null && existingL != null && existingT.bounds.min.y <= -0.35f)
                    continue;

                var (genT, genL) = GenerateShrubMeshes(style, 9100 + (int)style * 97 + v * 31);

                if (existingT == null) AssetDatabase.CreateAsset(genT, trunkPath);
                else EditorUtility.CopySerialized(genT, existingT);

                if (existingL == null) AssetDatabase.CreateAsset(genL, leafPath);
                else EditorUtility.CopySerialized(genL, existingL);

                dirty = true;
            }
        }

        if (dirty)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
    }

    public static GameObject BuildForestShrub(
        Vector3 position, float scale, Transform parent,
        ShrubStyle style = ShrubStyle.ForestBush,
        Material barkMat = null, Material leafMat = null,
        bool snapAndTiltToTerrain = true)
    {
        EnsureAllBushMeshes();

        if (!barkMat) barkMat = AssetMaterialSetup.SetupProceduralBarkMaterial(birch: false);
        if (!leafMat)
        {
            string season = style == ShrubStyle.AutumnShrub ? "AUTUMN" : "SUMMER";
            leafMat = AssetMaterialSetup.SetupProceduralFoliageMaterial(season);
        }

        int v = Random.Range(0, VariantCount);
        var trunkMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{BushMeshFolder}/Mesh_ShrubTrunk_{style}_v{v}.asset");
        var leafMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{BushMeshFolder}/Mesh_ShrubLeaf_{style}_v{v}.asset");

        var root = new GameObject($"Realistic_Forest_Bush_{style}");
        root.transform.SetParent(parent, false);
        root.transform.position = position;
        root.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        root.transform.localScale = Vector3.one * scale;

        var trunkGo = new GameObject("Trunk");
        trunkGo.transform.SetParent(root.transform, false);
        trunkGo.AddComponent<MeshFilter>().sharedMesh = trunkMesh;
        var tRend = trunkGo.AddComponent<MeshRenderer>();
        tRend.sharedMaterial = barkMat;
        tRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tRend.receiveShadows = true;

        var foliageGo = new GameObject("Canopy_Foliage");
        foliageGo.transform.SetParent(root.transform, false);
        foliageGo.AddComponent<MeshFilter>().sharedMesh = leafMesh;
        var lRend = foliageGo.AddComponent<MeshRenderer>();
        lRend.sharedMaterial = leafMat;
        lRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lRend.receiveShadows = true;

        var sway = root.AddComponent<TreeWindSway>();
        sway.swayIntensity = Random.Range(1.1f, 1.75f);
        sway.swaySpeed = Random.Range(1.3f, 1.85f);

        if (snapAndTiltToTerrain &&
            Mathf.Abs(position.x) <= Eldara.SmoothMinecraftWorldGenerator.WorldHalfSize &&
            Mathf.Abs(position.z) <= Eldara.SmoothMinecraftWorldGenerator.WorldHalfSize)
        {
            AnchorShrubToTerrain(root.transform);
        }

        return root;
    }

    public static void AnchorShrubToTerrain(Transform shrubTransform)
    {
        if (shrubTransform == null) return;
        Vector3 p = shrubTransform.position;
        float scale = Mathf.Max(0.3f, shrubTransform.localScale.y);

        Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(p.x, p.z, out float centerY, out Vector3 normal);
        if (Eldara.SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(p.x, p.z))
        {
            shrubTransform.position = new Vector3(p.x, centerY - 0.05f * scale, p.z);
            shrubTransform.rotation = Quaternion.Euler(0f, shrubTransform.eulerAngles.y, 0f);
            return;
        }

        float slopeDrop = Eldara.SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(p.x, p.z, 0.55f * scale);
        float sink = Mathf.Clamp(0.08f * scale + slopeDrop * 0.50f, 0.06f, 0.55f * scale);
        shrubTransform.position = new Vector3(p.x, centerY - sink, p.z);

        float yaw = shrubTransform.eulerAngles.y;
        Vector3 tiltedUp = Vector3.Slerp(Vector3.up, normal, 0.55f).normalized;
        shrubTransform.rotation = Quaternion.FromToRotation(Vector3.up, tiltedUp) * Quaternion.Euler(0f, yaw, 0f);
    }

    private static (Mesh trunk, Mesh foliage) GenerateShrubMeshes(ShrubStyle style, int seed)
    {
        var prev = Random.state;
        Random.InitState(seed);

        var barkVerts = new List<Vector3>();
        var barkNorms = new List<Vector3>();
        var barkUvs = new List<Vector2>();
        var barkTris = new List<int>();

        var leafVerts = new List<Vector3>();
        var leafNorms = new List<Vector3>();
        var leafCols = new List<Color>();
        var leafUvs = new List<Vector2>();
        var leafTris = new List<int>();

        Color[] palette = style == ShrubStyle.AutumnShrub
            ? new[]
            {
                new Color(0.50f, 0.28f, 0.05f),
                new Color(0.62f, 0.36f, 0.06f),
                new Color(0.28f, 0.32f, 0.07f)
            }
            : style == ShrubStyle.AlpineFern
                ? new[]
                {
                    new Color(0.05f, 0.22f, 0.06f),
                    new Color(0.08f, 0.28f, 0.08f),
                    new Color(0.11f, 0.34f, 0.09f)
                }
                : new[]
                {
                    new Color(0.06f, 0.21f, 0.04f),
                    new Color(0.09f, 0.28f, 0.05f),
                    new Color(0.13f, 0.34f, 0.06f)
                };

        int stemCount = style == ShrubStyle.AlpineFern ? 7 : 6;
        Vector3 crownCenter = new Vector3(0f, 0.38f, 0f);

        // 1. Batang akar bawah tanah umum (agar menyatu di tengah & menancap hingga Y = -0.55m)
        AddTube(
            barkVerts, barkNorms, barkUvs, barkTris,
            new List<Vector3> { new Vector3(0f, -0.55f, 0f), new Vector3(0f, -0.18f, 0f), new Vector3(0f, 0.12f, 0f) },
            new List<float> { 0.09f, 0.12f, 0.07f },
            5
        );

        for (int s = 0; s < stemCount; s++)
        {
            float yaw = (s / (float)stemCount) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
            Vector3 radial = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            float len = style == ShrubStyle.AlpineFern ? Random.Range(0.75f, 1.05f) : Random.Range(0.68f, 1.02f);
            float spread = Random.Range(0.45f, 0.85f);

            Vector3 p0 = new Vector3(radial.x * 0.03f, -0.35f, radial.z * 0.03f);
            Vector3 p1 = new Vector3(radial.x * 0.12f, 0.14f, radial.z * 0.12f);
            Vector3 p2 = new Vector3(radial.x * (spread * 0.55f), len * 0.58f, radial.z * (spread * 0.55f));
            Vector3 p3 = new Vector3(radial.x * spread, len * (style == ShrubStyle.AlpineFern ? 0.72f : 0.90f), radial.z * spread);

            var pts = new List<Vector3> { p0, p1, p2, p3 };
            var rads = new List<float> { 0.038f, 0.032f, 0.022f, 0.011f };
            AddTube(barkVerts, barkNorms, barkUvs, barkTris, pts, rads, 5);

            // Tumbuhkan helai daun botani rimbun di sepanjang cabang semak
            int leafGroups = style == ShrubStyle.AlpineFern ? 10 : 12;
            for (int l = 0; l < leafGroups; l++)
            {
                float t = Mathf.Lerp(0.28f, 1.0f, l / (float)(leafGroups - 1));
                Vector3 anchor = EvaluateChain(pts, t);
                Vector3 stemDir = (p3 - p1).normalized;
                Vector3 side = Vector3.Cross(stemDir, Vector3.up);
                if (side.sqrMagnitude < 0.001f) side = Vector3.right;
                side.Normalize();

                float sideSign = (l % 2 == 0) ? 1f : -1f;
                Vector3 leafDir = (stemDir * 0.55f + side * (sideSign * 0.7f) + Vector3.up * Random.Range(0.05f, 0.45f)).normalized;
                float leafSize = style == ShrubStyle.AlpineFern ? Random.Range(0.32f, 0.48f) : Random.Range(0.24f, 0.36f);
                Color baseCol = palette[Random.Range(0, palette.Length)];

                AddShrubLeaf(leafVerts, leafNorms, leafCols, leafUvs, leafTris,
                    anchor + Random.insideUnitSphere * 0.04f, leafDir, leafSize, baseCol, crownCenter);
            }
        }

        // Tambah inti daun tengah rimbun
        int coreLeaves = 14;
        for (int c = 0; c < coreLeaves; c++)
        {
            Vector3 pos = new Vector3(Random.Range(-0.22f, 0.22f), Random.Range(0.18f, 0.58f), Random.Range(-0.22f, 0.22f));
            Vector3 dir = new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.35f, 1.0f), Random.Range(-0.8f, 0.8f)).normalized;
            AddShrubLeaf(leafVerts, leafNorms, leafCols, leafUvs, leafTris,
                pos, dir, Random.Range(0.26f, 0.38f), palette[Random.Range(0, palette.Length)], crownCenter);
        }

        var trunkMesh = new Mesh { name = $"Shrub_Trunk_{style}_{seed}" };
        trunkMesh.SetVertices(barkVerts);
        trunkMesh.SetNormals(barkNorms);
        trunkMesh.SetUVs(0, barkUvs);
        trunkMesh.SetTriangles(barkTris, 0);
        trunkMesh.RecalculateBounds();

        var foliageMesh = new Mesh { name = $"Shrub_Foliage_{style}_{seed}" };
        foliageMesh.SetVertices(leafVerts);
        foliageMesh.SetNormals(leafNorms);
        foliageMesh.SetColors(leafCols);
        foliageMesh.SetUVs(0, leafUvs);
        foliageMesh.SetTriangles(leafTris, 0);
        foliageMesh.RecalculateBounds();

        Random.state = prev;
        return (trunkMesh, foliageMesh);
    }

    private static Vector3 EvaluateChain(List<Vector3> pts, float t)
    {
        float scaled = Mathf.Clamp01(t) * (pts.Count - 1);
        int i0 = Mathf.Min(Mathf.FloorToInt(scaled), pts.Count - 2);
        return Vector3.Lerp(pts[i0], pts[i0 + 1], scaled - i0);
    }

    private static void AddTube(
        List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
        List<Vector3> pts, List<float> radii, int sides)
    {
        int n = pts.Count;
        if (n < 2) return;

        Vector3 refVec = Vector3.right;
        List<int[]> rings = new List<int[]>(n);
        float vAccum = 0f;

        for (int i = 0; i < n; i++)
        {
            Vector3 a = pts[Mathf.Max(i - 1, 0)];
            Vector3 b = pts[Mathf.Min(i + 1, n - 1)];
            Vector3 t = (b - a).sqrMagnitude > 1e-6f ? (b - a).normalized : Vector3.up;
            Vector3 normal = Vector3.Cross(t, Mathf.Abs(t.x) < 0.9f ? refVec : Vector3.forward).normalized;
            Vector3 binorm = Vector3.Cross(t, normal).normalized;

            if (i > 0) vAccum += Vector3.Distance(pts[i], pts[i - 1]);

            int[] ring = new int[sides + 1];
            float rad = radii[i];
            for (int s = 0; s <= sides; s++)
            {
                float frac = (float)s / sides;
                float angle = Mathf.PI * 2f * frac;
                Vector3 radialDir = normal * Mathf.Cos(angle) + binorm * Mathf.Sin(angle);
                ring[s] = verts.Count;
                verts.Add(pts[i] + radialDir * rad);
                norms.Add(radialDir.normalized);
                uvs.Add(new Vector2(frac, vAccum));
            }
            rings.Add(ring);
        }

        for (int i = 0; i < n - 1; i++)
        {
            for (int s = 0; s < sides; s++)
            {
                int r00 = rings[i][s], r01 = rings[i][s + 1];
                int r10 = rings[i + 1][s], r11 = rings[i + 1][s + 1];
                tris.Add(r00); tris.Add(r10); tris.Add(r01);
                tris.Add(r01); tris.Add(r10); tris.Add(r11);
            }
        }
    }

    private static void AddShrubLeaf(
        List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<Vector2> uvs, List<int> tris,
        Vector3 pos, Vector3 dir, float size, Color baseColor, Vector3 crownCenter)
    {
        const int rowsCount = 4;
        Vector3 y = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.up;
        Vector3 x = Vector3.Cross(y, Vector3.up);
        if (x.sqrMagnitude < 1e-4f) x = Vector3.right;
        x = (Quaternion.AngleAxis(Random.Range(-30f, 30f), y) * x).normalized;
        Vector3 z = Vector3.Cross(x, y).normalized;

        float width = size * Random.Range(0.46f, 0.58f);
        int[][] rows = new int[rowsCount][];

        for (int i = 0; i < rowsCount; i++)
        {
            float t = i / (float)(rowsCount - 1);
            float w = width * 0.5f * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.72f));
            float fold = w * 0.25f;
            float sag = -0.32f * size * t * t;

            Vector3 c = pos + y * (size * t) + z * sag;
            Vector3 softNorm = (z * 0.65f + (c - crownCenter).normalized * 0.35f).normalized;

            float shade = Random.Range(0.9f, 1.12f);
            Color blade = new Color(Mathf.Min(1f, baseColor.r * shade), Mathf.Min(1f, baseColor.g * shade), Mathf.Min(1f, baseColor.b * shade), 1f);
            Color vein = new Color(Mathf.Min(1f, blade.r * 1.32f + 0.02f), Mathf.Min(1f, blade.g * 1.32f + 0.02f), Mathf.Min(1f, blade.b * 1.32f + 0.02f), 1f);

            int iL = verts.Count; verts.Add(c - x * w + z * fold); norms.Add(softNorm); cols.Add(blade); uvs.Add(new Vector2(0f, t));
            int iM = verts.Count; verts.Add(c);                    norms.Add(softNorm); cols.Add(vein);  uvs.Add(new Vector2(0.5f, t));
            int iR = verts.Count; verts.Add(c + x * w + z * fold); norms.Add(softNorm); cols.Add(blade); uvs.Add(new Vector2(1f, t));
            rows[i] = new[] { iL, iM, iR };
        }

        for (int i = 0; i < rowsCount - 1; i++)
        {
            int[] a = rows[i], b = rows[i + 1];
            tris.Add(a[0]); tris.Add(b[1]); tris.Add(a[1]);
            tris.Add(a[0]); tris.Add(b[0]); tris.Add(b[1]);
            tris.Add(a[0]); tris.Add(a[1]); tris.Add(b[1]);
            tris.Add(a[0]); tris.Add(b[1]); tris.Add(b[0]);

            tris.Add(a[1]); tris.Add(b[2]); tris.Add(a[2]);
            tris.Add(a[1]); tris.Add(b[1]); tris.Add(b[2]);
            tris.Add(a[1]); tris.Add(a[2]); tris.Add(b[2]);
            tris.Add(a[1]); tris.Add(b[2]); tris.Add(b[1]);
        }
    }
}
#endif

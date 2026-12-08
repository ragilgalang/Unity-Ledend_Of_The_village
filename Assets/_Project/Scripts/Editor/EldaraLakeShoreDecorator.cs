#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Eldara;

/// <summary>
/// Dekorator tata letak bunga &amp; rumput di sekeliling Danau Desa Eldara (-62, 0).
/// Menggantikan sebaran lingkaran seragam lama (yang jatuh tepat di bibir air) dengan tata letak organik:
///   1. Tepi rumput rendah berumpun mengikuti garis pantai (ld 1.17 - 1.34)
///   2. "Drift" bunga berkelompok warna sama membentang searah pantai, warna bergantian antar sektor
///   3. Bunga tunggal tersebar jarang yang memudar ke padang rumput (ld 1.30 - 1.80)
/// Seluruh area air, bibir cekungan, koridor jembatan, dermaga timur &amp; barat, dan spot berdiri nelayan dikosongkan
/// lewat <see cref="EldaraLakeLayout.IsShoreKeepoutZone"/> sehingga tidak ada bunga yang tenggelam atau menimpa NPC.
/// </summary>
public static class EldaraLakeShoreDecorator
{
    public const string ShoreRootName = "Lake_Shore_Flora";
    private const string GrassRootName = "--- GRASS FIELDS ---";
    private const string FlowerRootName = "--- 3D WILDFLOWERS ---";

    private static readonly RealisticFlowerBuilder.FlowerColor[] DriftPalette =
    {
        RealisticFlowerBuilder.FlowerColor.SkyBluebell,
        RealisticFlowerBuilder.FlowerColor.WhiteDaisy,
        RealisticFlowerBuilder.FlowerColor.GoldenDandelion,
        RealisticFlowerBuilder.FlowerColor.MysticPurple,
        RealisticFlowerBuilder.FlowerColor.RedPoppy,
        RealisticFlowerBuilder.FlowerColor.WhiteDaisy,
    };

    public static GameObject Build(Transform flowerParent, Transform grassParent, Material grassMat, int seed = 20261207)
    {
        Transform host = grassParent != null ? grassParent : flowerParent;
        if (host == null) return null;

        var old = host.Find(ShoreRootName);
        while (old != null)
        {
            Object.DestroyImmediate(old.gameObject);
            old = host.Find(ShoreRootName);
        }

        var root = new GameObject(ShoreRootName);
        root.transform.SetParent(host, false);
        var flowerHolder = new GameObject("Shore_Flowers");
        flowerHolder.transform.SetParent(root.transform, false);
        var grassHolder = new GameObject("Shore_Grass");
        grassHolder.transform.SetParent(root.transform, false);

        var rng = new System.Random(seed);
        int flowerCount = 0;
        int grassCount = 0;

        // ─────────────────────────────────────────────
        // 1. TEPI RUMPUT RENDAH BERUMPUN MENGIKUTI PANTAI
        // ─────────────────────────────────────────────
        if (grassMat != null)
        {
            const int steps = 110;
            for (int i = 0; i < steps; i++)
            {
                float ang = (i + (float)rng.NextDouble() * 0.8f) / steps * Mathf.PI * 2f;
                float ld = 1.18f + (float)rng.NextDouble() * 0.16f;
                Vector2 c = EldaraLakeLayout.PointAtAngle(ang, ld);
                int tufts = rng.Next(3, 6);
                for (int t = 0; t < tufts; t++)
                {
                    float ox = ((float)rng.NextDouble() - 0.5f) * 1.5f;
                    float oz = ((float)rng.NextDouble() - 0.5f) * 1.5f;
                    float px = c.x + ox;
                    float pz = c.y + oz;
                    if (IsBlocked(px, pz)) continue;
                    var tuft = RealisticGrassBuilder.BuildGrassTuft(
                        new Vector3(px, 0f, pz), 0.80f + (float)rng.NextDouble() * 0.40f, grassHolder.transform, grassMat);
                    if (tuft != null) grassCount++;
                }
            }
        }

        // ─────────────────────────────────────────────
        // 2. DRIFT BUNGA BERKELOMPOK (SATU WARNA PER KELOMPOK, MEMBENTANG SEARAH PANTAI)
        // ─────────────────────────────────────────────
        const int drifts = 15;
        float angOffset = (float)rng.NextDouble() * 0.4f;
        for (int d = 0; d < drifts; d++)
        {
            float ang = angOffset + (d + 0.5f + ((float)rng.NextDouble() - 0.5f) * 0.45f) / drifts * Mathf.PI * 2f;
            float ldC = 1.26f + (float)rng.NextDouble() * 0.16f;
            Vector2 center = EldaraLakeLayout.PointAtAngle(ang, ldC);

            // Arah searah garis pantai (tangent) dan arah keluar dari danau (normal)
            Vector2 a = EldaraLakeLayout.PointAtAngle(ang - 0.03f, ldC);
            Vector2 b = EldaraLakeLayout.PointAtAngle(ang + 0.03f, ldC);
            Vector2 tangent = (b - a).normalized;
            Vector2 outward = new Vector2(tangent.y, -tangent.x);
            Vector2 toLake = new Vector2(EldaraLakeLayout.CenterX - center.x, EldaraLakeLayout.CenterZ - center.y);
            if (Vector2.Dot(outward, toLake) > 0f) outward = -outward;

            var main = DriftPalette[d % DriftPalette.Length];
            var accent = DriftPalette[(d + 2) % DriftPalette.Length];
            float halfLen = 2.4f + (float)rng.NextDouble() * 1.6f;
            float halfWid = 0.65f + (float)rng.NextDouble() * 0.55f;
            int count = rng.Next(9, 15);

            for (int k = 0; k < count; k++)
            {
                // Distribusi menumpuk di tengah drift (rata-rata dua acak) agar bentuknya padat membulat lonjong
                float u = (((float)rng.NextDouble() + (float)rng.NextDouble()) - 1f) * halfLen;
                float v = (((float)rng.NextDouble() + (float)rng.NextDouble()) - 1f) * halfWid;
                Vector2 p = center + tangent * u + outward * v;
                if (IsBlocked(p.x, p.y)) continue;

                var color = (k % 5 == 4) ? accent : main;
                float scale = 0.90f + (float)rng.NextDouble() * 0.30f;
                var f = RealisticFlowerBuilder.BuildFlower(new Vector3(p.x, 0f, p.y), color, scale, flowerHolder.transform);
                if (f != null) flowerCount++;
            }
        }

        // ─────────────────────────────────────────────
        // 3. BUNGA TUNGGAL TERSEBAR JARANG, MEMUDAR KE PADANG RUMPUT
        // ─────────────────────────────────────────────
        for (int s = 0; s < 46; s++)
        {
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float ld = 1.30f + Mathf.Pow((float)rng.NextDouble(), 1.6f) * 0.50f;
            Vector2 p = EldaraLakeLayout.PointAtAngle(ang, ld);
            if (IsBlocked(p.x, p.y)) continue;

            var color = (RealisticFlowerBuilder.FlowerColor)rng.Next(0, 5);
            var f = RealisticFlowerBuilder.BuildFlower(new Vector3(p.x, 0f, p.y), color, 0.85f + (float)rng.NextDouble() * 0.30f, flowerHolder.transform);
            if (f != null) flowerCount++;
        }

        Debug.Log($"[EldaraLakeShoreDecorator] Tata letak tepi danau selesai: {flowerCount} bunga + {grassCount} rumpun rumput (bebas air, jembatan, dermaga, & spot nelayan).");
        return root;
    }

    /// <summary>
    /// Membangun ulang seluruh bunga &amp; rumput di sekeliling danau pada scene aktif (membersihkan sisa sebaran lama
    /// yang jatuh di tepi air) tanpa harus menjalankan ulang seluruh SceneSetupTool.
    /// </summary>
    public static void RebuildInScene()
    {
        var grassRoot = GameObject.Find(GrassRootName);
        if (grassRoot == null) return;

        Transform flowerRoot = grassRoot.transform.Find(FlowerRootName);
        if (flowerRoot == null) flowerRoot = grassRoot.transform;

        Material grassMat = null;
        foreach (var mr in grassRoot.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mr == null || mr.sharedMaterial == null) continue;
            if (mr.gameObject.name.StartsWith("Grass_Tuft"))
            {
                grassMat = mr.sharedMaterial;
                break;
            }
        }

        if (grassMat == null)
            grassMat = AssetMaterialSetup.SetupGrassMaterial();

        PurgeLakeZoneChildren(grassRoot.transform);
        if (flowerRoot != grassRoot.transform) PurgeLakeZoneChildren(flowerRoot);

        Build(flowerRoot, grassRoot.transform, grassMat);
    }

    [MenuItem("Eldara/Dunia/Perbaiki Tata Letak Bunga Tepi Danau", priority = 16)]
    public static void RebuildInSceneMenu()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Hentikan Play Mode", "Silakan keluar dari Play Mode terlebih dahulu.", "OK");
            return;
        }
        RebuildInScene();
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.IsValid() && scene.isLoaded)
        {
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }
    }

    private static void PurgeLakeZoneChildren(Transform parent)
    {
        var toDestroy = new List<GameObject>();
        for (int i = 0; i < parent.childCount; i++)
        {
            var ch = parent.GetChild(i);
            if (ch == null) continue;
            if (ch.name == ShoreRootName)
            {
                toDestroy.Add(ch.gameObject);
                continue;
            }
            bool plant = ch.name.StartsWith("Grass_Tuft") || ch.name.StartsWith("Flower_");
            if (!plant) continue;
            Vector3 p = ch.position;
            if (EldaraLakeLayout.NormDist(p.x, p.z) < 2.3f)
                toDestroy.Add(ch.gameObject);
        }
        for (int i = 0; i < toDestroy.Count; i++)
            Object.DestroyImmediate(toDestroy[i]);
    }

    private static bool IsBlocked(float x, float z)
    {
        if (EldaraLakeLayout.IsShoreKeepoutZone(x, z)) return true;
        return RealisticGrassBuilder.IsPositionOnStoneOrRoad(new Vector3(x, 0f, z));
    }
}
#endif

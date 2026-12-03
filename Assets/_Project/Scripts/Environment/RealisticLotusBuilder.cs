using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Eldara
{
    /// <summary>
    /// Builder Botani 3D Realistis untuk Daun Lilypad (belahan V, urat daun timbul, tepi melengkung naik,
    /// gradasi hijau-perunggu, tangkai bawah air) dan Bunga Teratai Multi-Kelopak (3 lapis kelopak melengkung,
    /// sepal hijau, inti biji keemasan, benang sari, varian Pink / Putih / Persik / Kuncup).
    /// </summary>
    public static class RealisticLotusBuilder
    {
        public enum LotusVariant
        {
            PinkBloom  = 0,
            WhiteBloom = 1,
            PeachBloom = 2,
            PinkBud    = 3
        }

        private const string AssetDir = "Assets/_Project/Art/Environment/Lotus";
        private const string MatPath  = AssetDir + "/M_RealisticLotus.mat";

        private static Material sharedMat;
        private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();

        /// <summary>
        /// Membuat 1 rumpun alami daun lilypad beragam ukuran + bunga teratai mekar & kuncup.
        /// </summary>
        public static GameObject SpawnLotusCluster(
            Transform parent, Vector3 localPos, int seed,
            int padCount = 4, int bloomCount = 2, float scaleMul = 1.0f, string name = "LotusCluster")
        {
            var rng = new System.Random(seed);
            var root = new GameObject(name);
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            Material mat = GetOrCreateMaterial();
            var placedOffsets = new List<Vector2>();
            var placedRadii   = new List<float>();

            // 1. Daun lilypad beragam ukuran saling berdampingan rapi (tidak tumpang tindih kasar)
            for (int i = 0; i < padCount; i++)
            {
                int padVar = (i == 0) ? 0 : (rng.Next(0, 3));
                float padScale = (i == 0)
                    ? (0.95f + (float)rng.NextDouble() * 0.28f) * scaleMul
                    : (0.58f + (float)rng.NextDouble() * 0.42f) * scaleMul;
                float padRad = 0.34f * padScale;

                Vector2 off = Vector2.zero;
                if (i > 0)
                {
                    bool found = false;
                    for (int attempt = 0; attempt < 18; attempt++)
                    {
                        float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                        float d = (0.38f + (float)rng.NextDouble() * 0.72f) * scaleMul;
                        Vector2 cand = new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d);
                        bool overlaps = false;
                        for (int k = 0; k < placedOffsets.Count; k++)
                        {
                            float minDist = (padRad + placedRadii[k]) * 0.88f;
                            if ((cand - placedOffsets[k]).sqrMagnitude < minDist * minDist)
                            {
                                overlaps = true;
                                break;
                            }
                        }
                        if (!overlaps) { off = cand; found = true; break; }
                    }
                    if (!found)
                    {
                        float a = i * 2.1f;
                        off = new Vector2(Mathf.Cos(a) * 0.75f * scaleMul, Mathf.Sin(a) * 0.75f * scaleMul);
                    }
                }

                placedOffsets.Add(off);
                placedRadii.Add(padRad);

                float yaw = (float)rng.NextDouble() * 360f;
                float yOff = 0.002f * i; // perbedaan 2mm mencegah z-fighting jika tepi bersentuhan
                SpawnSingleLilyPad(root.transform, new Vector3(off.x, yOff, off.y), yaw, padScale, padVar, mat);
            }

            // 2. Bunga Teratai mekar & kuncup tumbuh anggun di celah rumpun daun
            for (int b = 0; b < bloomCount; b++)
            {
                LotusVariant variant;
                double roll = rng.NextDouble();
                if (b > 0 && roll < 0.34) variant = LotusVariant.PinkBud;
                else if (roll < 0.56)     variant = LotusVariant.PinkBloom;
                else if (roll < 0.82)     variant = LotusVariant.WhiteBloom;
                else                      variant = LotusVariant.PeachBloom;

                Vector2 bloomOff;
                if (b == 0 && placedOffsets.Count > 0)
                {
                    // Tumbuh tepat di tepi / celah daun utama
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float d = (0.24f + (float)rng.NextDouble() * 0.18f) * scaleMul;
                    bloomOff = placedOffsets[0] + new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d);
                }
                else
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float d = (0.28f + (float)rng.NextDouble() * 0.52f) * scaleMul;
                    bloomOff = new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d);
                }

                float bScale = (0.88f + (float)rng.NextDouble() * 0.32f) * scaleMul;
                float bYaw   = (float)rng.NextDouble() * 360f;
                SpawnSingleLotusBloom(root.transform, new Vector3(bloomOff.x, 0.012f, bloomOff.y), bYaw, bScale, variant, mat);
            }

            return root;
        }

        public static GameObject SpawnSingleLilyPad(
            Transform parent, Vector3 localPos, float yawDeg, float scale, int variant = 0, Material mat = null)
        {
            variant = Mathf.Clamp(variant, 0, 2);
            var go = new GameObject("LilyPad_3D");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.transform.localScale    = Vector3.one * scale;

            go.AddComponent<MeshFilter>().sharedMesh = GetOrCreatePadMesh(variant);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat != null ? mat : GetOrCreateMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        public static GameObject SpawnSingleLotusBloom(
            Transform parent, Vector3 localPos, float yawDeg, float scale, LotusVariant variant, Material mat = null)
        {
            var go = new GameObject("LotusBloom_" + variant);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.transform.localScale    = Vector3.one * scale;

            go.AddComponent<MeshFilter>().sharedMesh = GetOrCreateBloomMesh(variant);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat != null ? mat : GetOrCreateMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  MATERIAL & CACHE MESH PERMANEN
        // ─────────────────────────────────────────────────────────────────────────
        public static Material GetOrCreateMaterial()
        {
            if (sharedMat != null) return sharedMat;

            Shader sh = Shader.Find("Eldara/RealisticLotus");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

#if UNITY_EDITOR
            EnsureFolder(AssetDir);
            Material loaded = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (loaded != null)
            {
                if (loaded.shader != sh)
                {
                    loaded.shader = sh;
                    EditorUtility.SetDirty(loaded);
                }
                loaded.enableInstancing = true;
                sharedMat = loaded;
                return sharedMat;
            }
#endif

            var mat = new Material(sh)
            {
                name = "M_RealisticLotus",
                enableInstancing = true
            };
            if (mat.HasProperty("_LeafGloss"))         mat.SetFloat("_LeafGloss", 0.62f);
            if (mat.HasProperty("_PetalTranslucency")) mat.SetFloat("_PetalTranslucency", 0.72f);
            if (mat.HasProperty("_BobAmplitude"))      mat.SetFloat("_BobAmplitude", 0.012f);
            if (mat.HasProperty("_BobSpeed"))          mat.SetFloat("_BobSpeed", 1.25f);
            if (mat.HasProperty("_PetalSway"))         mat.SetFloat("_PetalSway", 0.010f);

#if UNITY_EDITOR
            AssetDatabase.CreateAsset(mat, MatPath);
            AssetDatabase.SaveAssets();
#endif
            sharedMat = mat;
            return sharedMat;
        }

        private static Mesh GetOrCreatePadMesh(int variant)
        {
            string key = "LotusPad_V" + variant;
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached) && cached != null) return cached;

#if UNITY_EDITOR
            EnsureFolder(AssetDir);
            string path = AssetDir + "/" + key + ".asset";
            Mesh loaded = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (loaded != null)
            {
                MeshCache[key] = loaded;
                return loaded;
            }
#endif

            Mesh built = BuildLilyPadMesh(key, variant);
#if UNITY_EDITOR
            AssetDatabase.CreateAsset(built, AssetDir + "/" + key + ".asset");
            AssetDatabase.SaveAssets();
#endif
            MeshCache[key] = built;
            return built;
        }

        private static Mesh GetOrCreateBloomMesh(LotusVariant variant)
        {
            string key = "LotusBloom_" + variant;
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached) && cached != null) return cached;

#if UNITY_EDITOR
            EnsureFolder(AssetDir);
            string path = AssetDir + "/" + key + ".asset";
            Mesh loaded = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (loaded != null)
            {
                MeshCache[key] = loaded;
                return loaded;
            }
#endif

            Mesh built = BuildLotusBloomMesh(key, variant);
#if UNITY_EDITOR
            AssetDatabase.CreateAsset(built, AssetDir + "/" + key + ".asset");
            AssetDatabase.SaveAssets();
#endif
            MeshCache[key] = built;
            return built;
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  1. GENERATOR MESH DAUN LILYPAD 3D BOTANIS (BELAHAN V + URAT + TEPI NAIK)
        // ─────────────────────────────────────────────────────────────────────────
        private static Mesh BuildLilyPadMesh(string meshName, int variant)
        {
            const int angSegs = 34;
            const int radSegs = 6;

            float baseRadius = variant == 0 ? 0.36f : (variant == 1 ? 0.33f : 0.28f);
            float notchHalfDeg = variant == 0 ? 17f : (variant == 1 ? 22f : 14f);
            float seed = variant * 1.9f + 0.4f;
            float notchHalfRad = notchHalfDeg * Mathf.Deg2Rad;

            Color cPetiole = new Color(0.32f, 0.56f, 0.20f);
            Color cDeep    = variant == 2 ? new Color(0.18f, 0.48f, 0.17f) : new Color(0.13f, 0.37f, 0.14f);
            Color cMid     = variant == 2 ? new Color(0.28f, 0.62f, 0.22f) : new Color(0.22f, 0.49f, 0.18f);
            Color cVein    = new Color(0.45f, 0.68f, 0.28f);
            Color cRim     = variant == 1 ? new Color(0.42f, 0.24f, 0.14f) : new Color(0.36f, 0.30f, 0.15f);

            var verts  = new List<Vector3>(320);
            var colors = new List<Color>(320);
            var uvs    = new List<Vector2>(320);
            var tris   = new List<int>(900);

            int gridStart = verts.Count;
            for (int ir = 0; ir <= radSegs; ir++)
            {
                float fr = ir / (float)radSegs; // 0 = pangkal tengah, 1 = tepi luar daun

                for (int ia = 0; ia <= angSegs; ia++)
                {
                    float fa = ia / (float)angSegs;
                    float theta = Mathf.Lerp(notchHalfRad, Mathf.PI * 2f - notchHalfRad, fa);

                    // Lekukan alami halus di kedua sisi belahan V daun lilypad
                    float edgeDist = Mathf.Min(fa, 1f - fa);
                    float cleftRound = 1f - 0.18f * Mathf.Exp(-edgeDist * 16f);

                    // Kontur tepi sedikit bergelombang organik (bukan lingkaran kaku)
                    float waveR = 1f
                                + 0.045f * Mathf.Sin(theta * 3f + seed)
                                + 0.025f * Mathf.Cos(theta * 5f - seed * 1.4f);
                    float outerR = baseRadius * waveR * cleftRound;
                    float r = Mathf.Lerp(0.014f, outerR, Mathf.Pow(fr, 0.92f));

                    // Urat daun menjari (11 urat timbul halus)
                    float veinRaw  = Mathf.Cos(theta * 11f) * 0.5f + 0.5f;
                    float veinMask = Mathf.Pow(veinRaw, 4.2f) * Mathf.Sin(fr * Mathf.PI);

                    // Profil ketinggian 3D: cekung di tengah tangkai, sedikit cembung di badan, melengkung naik di tepi!
                    float centerDimple = -0.009f * Mathf.Clamp01(1f - fr * 4.5f);
                    float bladeArch    =  0.011f * Mathf.Sin(fr * Mathf.PI * 0.85f);
                    float rimCurl      =  0.024f * Mathf.Pow(fr, 4.2f) * (0.75f + 0.25f * Mathf.Sin(theta * 6f + seed));
                    float veinRelief   =  0.0055f * veinMask;
                    float y = centerDimple + bladeArch + rimCurl + veinRelief;

                    float x = Mathf.Sin(theta) * r;
                    float z = Mathf.Cos(theta) * r;

                    verts.Add(new Vector3(x, y, z));

                    // Gradasi warna botanis daun lilypad
                    Color col = Color.Lerp(cDeep, cMid, Smooth01(0.15f, 0.80f, fr));
                    col = Color.Lerp(col, cPetiole, (1f - Smooth01(0.0f, 0.22f, fr)) * 0.65f);
                    col = Color.Lerp(col, cVein, veinMask * 0.58f);
                    float rimMask = Smooth01(0.80f, 1.00f, fr);
                    col = Color.Lerp(col, cRim, rimMask * 0.62f);

                    colors.Add(col);
                    uvs.Add(new Vector2(fr, 0.0f)); // uv.y = 0 -> mode daun berlilin basah
                }
            }

            // Segitiga menghadap atas (+Y): (i00, i10, i11) & (i00, i11, i01)
            int cols = angSegs + 1;
            for (int ir = 0; ir < radSegs; ir++)
            {
                for (int ia = 0; ia < angSegs; ia++)
                {
                    int i00 = gridStart + ir * cols + ia;
                    int i01 = i00 + 1;
                    int i10 = i00 + cols;
                    int i11 = i10 + 1;

                    tris.Add(i00); tris.Add(i10); tris.Add(i11);
                    tris.Add(i00); tris.Add(i11); tris.Add(i01);
                }
            }

            // Tangkai bawah air halus turun dari titik cekung tengah daun
            AddStemTube(
                new Vector3(0f, -0.006f, 0f),
                new Vector3(0.03f, -0.32f, -0.02f),
                0.015f, 0.010f,
                new Color(0.20f, 0.36f, 0.14f),
                new Color(0.12f, 0.22f, 0.09f),
                verts, colors, uvs, tris);

            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Bounds b = mesh.bounds;
            b.Expand(new Vector3(0.08f, 0.08f, 0.08f));
            mesh.bounds = b;
            return mesh;
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  2. GENERATOR MESH BUNGA TERATAI 3D MULTI-KELOPAK + INTI EMAS + BENANG SARI
        // ─────────────────────────────────────────────────────────────────────────
        private static Mesh BuildLotusBloomMesh(string meshName, LotusVariant variant)
        {
            Color pBase, pMid, pTip;
            switch (variant)
            {
                case LotusVariant.WhiteBloom:
                    pBase = new Color(0.98f, 0.94f, 0.72f);
                    pMid  = new Color(0.99f, 0.98f, 0.96f);
                    pTip  = new Color(0.96f, 0.84f, 0.88f);
                    break;
                case LotusVariant.PeachBloom:
                    pBase = new Color(1.00f, 0.88f, 0.56f);
                    pMid  = new Color(0.99f, 0.72f, 0.60f);
                    pTip  = new Color(0.94f, 0.44f, 0.48f);
                    break;
                case LotusVariant.PinkBud:
                    pBase = new Color(0.97f, 0.90f, 0.84f);
                    pMid  = new Color(0.95f, 0.56f, 0.70f);
                    pTip  = new Color(0.84f, 0.22f, 0.48f);
                    break;
                default: // PinkBloom
                    pBase = new Color(0.99f, 0.93f, 0.84f);
                    pMid  = new Color(0.97f, 0.62f, 0.76f);
                    pTip  = new Color(0.88f, 0.26f, 0.52f);
                    break;
            }

            Color sepalBase = new Color(0.18f, 0.42f, 0.16f);
            Color sepalTip  = new Color(0.36f, 0.54f, 0.24f);
            Color sepalEdge = Color.Lerp(sepalTip, pTip, 0.28f);

            var verts  = new List<Vector3>(1100);
            var colors = new List<Color>(1100);
            var uvs    = new List<Vector2>(1100);
            var tris   = new List<int>(2800);

            float flowerBaseY = 0.028f;

            // 1. Tangkai bunga bawah air
            AddStemTube(
                new Vector3(0f, flowerBaseY, 0f),
                new Vector3(-0.02f, -0.28f, 0.01f),
                0.018f, 0.013f,
                new Color(0.22f, 0.44f, 0.17f),
                new Color(0.12f, 0.25f, 0.10f),
                verts, colors, uvs, tris);

            // 2. Kelopak Pelindung Luar Hijau (5 Sepal) menopang dasar bunga
            int sepalCount = 5;
            for (int i = 0; i < sepalCount; i++)
            {
                float ang = (i / (float)sepalCount) * Mathf.PI * 2f;
                float tilt = variant == LotusVariant.PinkBud ? 26f : 76f;
                float len  = variant == LotusVariant.PinkBud ? 0.155f : 0.165f;
                AddSculptedPetal(
                    ang, flowerBaseY - 0.004f, 0.022f,
                    len, 0.068f, tilt, 0.020f, 0.18f,
                    sepalBase, sepalTip, sepalEdge, 0.50f,
                    verts, colors, uvs, tris);
            }

            if (variant == LotusVariant.PinkBud)
            {
                // Kuncup Teratai: 2 lapis kelopak tegak mengerucut lembut siap mekar
                for (int i = 0; i < 6; i++)
                {
                    float ang = (i / 6f) * Mathf.PI * 2f + 0.25f;
                    AddSculptedPetal(
                        ang, flowerBaseY + 0.003f, 0.018f,
                        0.175f, 0.088f, 16f, 0.032f, -0.22f,
                        pBase, pMid, pTip, 1.0f,
                        verts, colors, uvs, tris);
                }
                for (int i = 0; i < 5; i++)
                {
                    float ang = (i / 5f) * Mathf.PI * 2f + 0.62f;
                    AddSculptedPetal(
                        ang, flowerBaseY + 0.008f, 0.010f,
                        0.165f, 0.072f, 6f, 0.026f, -0.34f,
                        pBase, pMid, pTip, 1.0f,
                        verts, colors, uvs, tris);
                }
            }
            else
            {
                // 3. Lapis Kelopak Luar (8 kelopak lebar terbuka anggun)
                for (int i = 0; i < 8; i++)
                {
                    float ang = (i / 8f) * Mathf.PI * 2f + 0.18f;
                    AddSculptedPetal(
                        ang, flowerBaseY + 0.002f, 0.032f,
                        0.235f, 0.118f, 64f, 0.032f, 0.26f,
                        pBase, pMid, pTip, 1.0f,
                        verts, colors, uvs, tris);
                }

                // 4. Lapis Kelopak Tengah (8 kelopak cekung membentuk cawan teratai)
                for (int i = 0; i < 8; i++)
                {
                    float ang = ((i + 0.5f) / 8f) * Mathf.PI * 2f + 0.18f;
                    AddSculptedPetal(
                        ang, flowerBaseY + 0.008f, 0.036f,
                        0.215f, 0.106f, 43f, 0.034f, 0.08f,
                        pBase, pMid, pTip, 1.0f,
                        verts, colors, uvs, tris);
                }

                // 5. Lapis Kelopak Dalam (7 kelopak lembut melengkung memeluk inti emas)
                for (int i = 0; i < 7; i++)
                {
                    float ang = (i / 7f) * Mathf.PI * 2f + 0.42f;
                    AddSculptedPetal(
                        ang, flowerBaseY + 0.014f, 0.034f,
                        0.172f, 0.084f, 22f, 0.028f, -0.14f,
                        pBase, Color.Lerp(pBase, pMid, 0.85f), pTip, 1.0f,
                        verts, colors, uvs, tris);
                }

                // 6. Inti Tengah Teratai (Golden Seed Pod / Receptacle)
                AddLotusSeedPod(flowerBaseY + 0.012f, verts, colors, uvs, tris);

                // 7. Mahkota 18 Benang Sari Emas (Stamens) melingkari inti tengah
                AddGoldenStamens(flowerBaseY + 0.020f, 18, verts, colors, uvs, tris);
            }

            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Bounds b = mesh.bounds;
            b.Expand(new Vector3(0.10f, 0.10f, 0.10f));
            mesh.bounds = b;
            return mesh;
        }

        /// <summary>
        /// Membangun 1 kelopak teratai 3D cekung melengkung seperti sendok botanis (6x4 segmen halus).
        /// </summary>
        private static void AddSculptedPetal(
            float yawRad, float baseY, float radialOffset,
            float length, float maxWidth, float openTiltDeg, float cupDepth, float tipCurl,
            Color baseCol, Color midCol, Color tipCol, float uvPartType,
            List<Vector3> verts, List<Color> colors, List<Vector2> uvs, List<int> tris)
        {
            const int lenSegs = 6;
            const int widSegs = 4;

            Vector3 dirOut  = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
            Vector3 dirSide = new Vector3(Mathf.Cos(yawRad), 0f, -Mathf.Sin(yawRad));
            Vector3 origin  = dirOut * radialOffset + new Vector3(0f, baseY, 0f);

            float tiltRad = openTiltDeg * Mathf.Deg2Rad;
            Vector3 spineAxis = (Vector3.up * Mathf.Cos(tiltRad) + dirOut * Mathf.Sin(tiltRad)).normalized;
            Vector3 cupNormal = (Vector3.up * Mathf.Sin(tiltRad) - dirOut * Mathf.Cos(tiltRad)).normalized;

            int startIdx = verts.Count;
            for (int iu = 0; iu <= lenSegs; iu++)
            {
                float u = iu / (float)lenSegs; // 0 = pangkal, 1 = ujung runcing kelopak

                // Lebar kelopak teratai: ramping di pangkal, lebar penuh di tengah (u~0.48), meruncing anggun di ujung
                float wShape = Mathf.Sin(Mathf.Pow(u, 0.78f) * Mathf.PI);
                if (iu == 0) wShape = 0.24f;
                if (iu == lenSegs) wShape = 0.0f;
                float halfW = maxWidth * 0.5f * wShape;

                // Lengkungan memanjang: cawan lembut di badan, sedikit membuka/menutup di ujung (tipCurl)
                float arcIn = Mathf.Sin(u * Mathf.PI) * length * 0.16f - tipCurl * Mathf.Pow(u, 2.6f) * length * 0.22f;
                Vector3 spinePos = origin + spineAxis * (length * u) + cupNormal * arcIn;

                // Gradasi warna kelopak dari pangkal krem -> badan -> ujung lebih pekat
                Color rowCol = u < 0.55f
                    ? Color.Lerp(baseCol, midCol, Smooth01(0.05f, 0.55f, u))
                    : Color.Lerp(midCol, tipCol, Smooth01(0.55f, 1.00f, u));

                for (int iv = 0; iv <= widSegs; iv++)
                {
                    float v = (iv / (float)widSegs) * 2f - 1f; // -1 kiri .. +1 kanan
                    float cup = cupDepth * (v * v) * Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
                    Vector3 p = spinePos + dirSide * (halfW * v) + cupNormal * cup;

                    // Sedikit pencerahan halus di tulang tengah kelopak
                    Color c = Color.Lerp(rowCol, Color.white, (1f - Mathf.Abs(v)) * 0.08f * (1f - u * 0.6f));
                    verts.Add(p);
                    colors.Add(c);
                    uvs.Add(new Vector2(u, uvPartType));
                }
            }

            int cols = widSegs + 1;
            for (int iu = 0; iu < lenSegs; iu++)
            {
                for (int iv = 0; iv < widSegs; iv++)
                {
                    int i00 = startIdx + iu * cols + iv;
                    int i01 = i00 + 1;
                    int i10 = i00 + cols;
                    int i11 = i10 + 1;

                    tris.Add(i00); tris.Add(i10); tris.Add(i11);
                    tris.Add(i00); tris.Add(i11); tris.Add(i01);
                }
            }
        }

        private static void AddLotusSeedPod(
            float baseY,
            List<Vector3> verts, List<Color> colors, List<Vector2> uvs, List<int> tris)
        {
            const int segs = 12;
            float rBot = 0.022f;
            float rTop = 0.044f;
            float topY = baseY + 0.072f;

            Color cSide = new Color(0.76f, 0.72f, 0.18f);
            Color cTop  = new Color(0.95f, 0.82f, 0.20f);
            Color cCore = new Color(0.68f, 0.56f, 0.14f);

            int botStart = verts.Count;
            for (int s = 0; s < segs; s++)
            {
                float a = (s / (float)segs) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Sin(a) * rBot, baseY, Mathf.Cos(a) * rBot));
                colors.Add(cSide);
                uvs.Add(new Vector2(0.2f, 0.75f));
            }
            int topStart = verts.Count;
            for (int s = 0; s < segs; s++)
            {
                float a = (s / (float)segs) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Sin(a) * rTop, topY, Mathf.Cos(a) * rTop));
                colors.Add(cTop);
                uvs.Add(new Vector2(0.6f, 0.75f));
            }
            int centerTop = verts.Count;
            verts.Add(new Vector3(0f, topY + 0.008f, 0f));
            colors.Add(cCore);
            uvs.Add(new Vector2(0.4f, 0.75f));

            // Dinding luar kerucut terbalik
            for (int s = 0; s < segs; s++)
            {
                int sn = (s + 1) % segs;
                tris.Add(botStart + s);  tris.Add(botStart + sn); tris.Add(topStart + s);
                tris.Add(botStart + sn); tris.Add(topStart + sn); tris.Add(topStart + s);
                // Penutup datar atas (+Y)
                tris.Add(centerTop); tris.Add(topStart + s); tris.Add(topStart + sn);
            }
        }

        private static void AddGoldenStamens(
            float baseY, int count,
            List<Vector3> verts, List<Color> colors, List<Vector2> uvs, List<int> tris)
        {
            Color cFil   = new Color(0.98f, 0.86f, 0.28f);
            Color cAnther = new Color(1.00f, 0.68f, 0.08f);

            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * Mathf.PI * 2f;
                float r0  = 0.036f + (i % 2) * 0.009f;
                float r1  = 0.056f + (i % 3) * 0.008f;
                float h   = 0.070f + (i % 2) * 0.018f;

                Vector3 outDir  = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                Vector3 sideDir = new Vector3(Mathf.Cos(ang), 0f, -Mathf.Sin(ang));

                Vector3 p0 = outDir * r0 + new Vector3(0f, baseY, 0f);
                Vector3 p1 = outDir * r1 + new Vector3(0f, baseY + h, 0f);
                float hw0 = 0.0032f;
                float hw1 = 0.0072f;

                int idx = verts.Count;
                verts.Add(p0 - sideDir * hw0); colors.Add(cFil);    uvs.Add(new Vector2(0.2f, 0.75f));
                verts.Add(p0 + sideDir * hw0); colors.Add(cFil);    uvs.Add(new Vector2(0.2f, 0.75f));
                verts.Add(p1 - sideDir * hw1); colors.Add(cAnther); uvs.Add(new Vector2(0.9f, 0.75f));
                verts.Add(p1 + sideDir * hw1); colors.Add(cAnther); uvs.Add(new Vector2(0.9f, 0.75f));

                tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 3);
                tris.Add(idx + 0); tris.Add(idx + 3); tris.Add(idx + 1);
            }
        }

        private static void AddStemTube(
            Vector3 topPos, Vector3 botPos, float rTop, float rBot, Color cTop, Color cBot,
            List<Vector3> verts, List<Color> colors, List<Vector2> uvs, List<int> tris)
        {
            const int sides = 6;
            int tStart = verts.Count;
            for (int s = 0; s < sides; s++)
            {
                float a = (s / (float)sides) * Mathf.PI * 2f;
                verts.Add(topPos + new Vector3(Mathf.Sin(a) * rTop, 0f, Mathf.Cos(a) * rTop));
                colors.Add(cTop);
                uvs.Add(new Vector2(0.0f, 0.50f));
            }
            int bStart = verts.Count;
            for (int s = 0; s < sides; s++)
            {
                float a = (s / (float)sides) * Mathf.PI * 2f;
                verts.Add(botPos + new Vector3(Mathf.Sin(a) * rBot, 0f, Mathf.Cos(a) * rBot));
                colors.Add(cBot);
                uvs.Add(new Vector2(0.0f, 0.50f));
            }
            for (int s = 0; s < sides; s++)
            {
                int sn = (s + 1) % sides;
                tris.Add(bStart + s);  tris.Add(bStart + sn); tris.Add(tStart + s);
                tris.Add(bStart + sn); tris.Add(tStart + sn); tris.Add(tStart + s);
            }
        }

        private static float Smooth01(float edge0, float edge1, float x)
        {
            float d = edge1 - edge0;
            if (Mathf.Abs(d) < 1e-6f) return x >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / d);
            return t * t * (3f - 2f * t);
        }

#if UNITY_EDITOR
        private static void EnsureFolder(string fullPath)
        {
            if (AssetDatabase.IsValidFolder(fullPath)) return;
            int slash = fullPath.LastIndexOf('/');
            if (slash <= 0) return;
            EnsureFolder(fullPath.Substring(0, slash));
            if (!AssetDatabase.IsValidFolder(fullPath))
                AssetDatabase.CreateFolder(fullPath.Substring(0, slash), fullPath.Substring(slash + 1));
        }
#endif
    }
}

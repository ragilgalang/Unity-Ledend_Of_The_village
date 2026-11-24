#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Generator prosedural untuk pemandangan pantai tropis (Beach Scene) lengkap dengan:
/// - Medan Terrain pantai & bukit pasir (dunes)
/// - Vegetasi pesisir (Pohon kelapa, pandan, rumput pantai, semak, kayu apung, batu karang)
/// - Air laut berombak dinamis (WaterWaves)
/// - Pencahayaan & atmosfer langit tropis
/// </summary>
public static class BeachGenerator
{
    const string Root = "Assets/GeneratedBeach";
    const int HeightRes = 513;
    const int AlphaRes = 512;
    const float SizeX = 500f, SizeY = 60f, SizeZ = 500f;
    const float WaterY = 6f;   // tinggi permukaan laut (meter)

    static System.Random rng;
    static Mesh cubeMesh, cylMesh, sphereMesh;

    static Mesh GetPrimitiveMesh(PrimitiveType type)
    {
        var temp = GameObject.CreatePrimitive(type);
        var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(temp);
        return mesh;
    }

    [MenuItem("Tools/Beach/Generate Beach Scene")]
    public static void Generate()
    {
        Directory.CreateDirectory(Root);
        AssetDatabase.Refresh();
        rng = new System.Random(2024);
        cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx") ?? GetPrimitiveMesh(PrimitiveType.Cube);
        cylMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx") ?? GetPrimitiveMesh(PrimitiveType.Cylinder);
        sphereMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx") ?? GetPrimitiveMesh(PrimitiveType.Sphere);

        var parent = new GameObject("Beach");
        Terrain terrain = BuildTerrain(parent.transform);
        ScatterVegetation(terrain);
        BuildWater(parent.transform);
        BuildLighting(parent.transform);
        PlaceCamera(terrain);

        AssetDatabase.SaveAssets();
        Selection.activeGameObject = parent;
        Debug.Log("Beach generated. Aset tersimpan di " + Root);
    }

    // ------------------------------------------------------------------ TERRAIN

    // t = 0 (laut) -> 1 (daratan), nx = posisi sepanjang garis pantai. Hasil: tinggi dalam meter.
    static float ProfileHeight(float t, float nx)
    {
        // garis pantai berkelok alami
        float shoreT = 0.38f
            + 0.05f * (Mathf.PerlinNoise(nx * 3f, 10f) - 0.5f) * 2f
            + 0.012f * Mathf.Sin(nx * 30f);
        float d = t - shoreT;

        if (d < 0f)
        {
            // dasar laut: landai dekat pantai lalu makin dalam
            float k = Mathf.Clamp01(-d / 0.38f);
            return WaterY - 5.5f * Mathf.Pow(k, 1.2f);
        }

        // pantai berpasir landai (sekitar 50 m)
        float beach = 1.8f * Mathf.SmoothStep(0f, 1f, d / 0.10f);
        // daratan naik pelan + bukit pasir (dune)
        float inland = 3f * Mathf.Clamp01((d - 0.10f) / 0.5f);
        float dune = 2.5f * Mathf.PerlinNoise(nx * 6f, t * 6f) * Mathf.Clamp01((d - 0.08f) / 0.1f);
        float ripple = 0.05f * Mathf.PerlinNoise(nx * 120f, t * 120f); // tekstur kecil pasir
        return WaterY + beach + inland + dune + ripple;
    }

    static Terrain BuildTerrain(Transform parent)
    {
        var td = new TerrainData();
        AssetDatabase.CreateAsset(td, Root + "/BeachTerrain.asset");
        td.heightmapResolution = HeightRes;
        td.alphamapResolution = AlphaRes;
        td.size = new Vector3(SizeX, SizeY, SizeZ);

        var h = new float[HeightRes, HeightRes];
        for (int z = 0; z < HeightRes; z++)
            for (int x = 0; x < HeightRes; x++)
                h[z, x] = ProfileHeight(z / (HeightRes - 1f), x / (HeightRes - 1f)) / SizeY;
        td.SetHeights(0, 0, h);

        var wet = MakeLayer("WetSand", new Color(0.52f, 0.44f, 0.34f), new Color(0.42f, 0.35f, 0.27f), 0.65f, 5f);
        var dry = MakeLayer("DrySand", new Color(0.93f, 0.85f, 0.68f), new Color(0.83f, 0.74f, 0.57f), 0.05f, 4f);
        var grass = MakeLayer("GrassySand", new Color(0.52f, 0.56f, 0.28f), new Color(0.72f, 0.66f, 0.42f), 0.05f, 6f);
        td.terrainLayers = new[] { wet, dry, grass };

        // splatmap: pasir basah dekat air, pasir kering di pantai, pasir berumput di dune
        var a = new float[AlphaRes, AlphaRes, 3];
        for (int z = 0; z < AlphaRes; z++)
        {
            for (int x = 0; x < AlphaRes; x++)
            {
                float nx = x / (AlphaRes - 1f), nz = z / (AlphaRes - 1f);
                float hh = td.GetInterpolatedHeight(nx, nz);
                float n = Mathf.PerlinNoise(nx * 25f, nz * 25f);
                float w0 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WaterY + 0.1f, WaterY + 0.9f + n * 0.3f, hh));
                float w2 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WaterY + 2.6f + n * 1.2f, WaterY + 3.8f + n * 1.2f, hh));
                float w1 = Mathf.Max(0f, 1f - w0 - w2);
                float sum = w0 + w1 + w2;
                a[z, x, 0] = w0 / sum; a[z, x, 1] = w1 / sum; a[z, x, 2] = w2 / sum;
            }
        }
        td.SetAlphamaps(0, 0, a);

        var go = Terrain.CreateTerrainGameObject(td);
        go.name = "BeachTerrain";
        go.transform.position = new Vector3(-SizeX / 2f, 0f, -SizeZ / 2f);
        go.transform.SetParent(parent, true);
        var terrain = go.GetComponent<Terrain>();
        terrain.heightmapPixelError = 5f;
        terrain.treeDistance = 1500f;
        terrain.treeBillboardDistance = 1500f;
        terrain.drawInstanced = true;
        return terrain;
    }

    // tekstur pasir prosedural yang bisa di-tile (ada riak angin)
    static TerrainLayer MakeLayer(string name, Color a, Color b, float smooth, float tile)
    {
        const int N = 256;
        var tex = new Texture2D(N, N, TextureFormat.RGB24, true);
        var px = new Color[N * N];
        for (int y = 0; y < N; y++)
        {
            for (int x = 0; x < N; x++)
            {
                float u = x / (float)N, v = y / (float)N;
                float n = 0.6f * Tile(u, v, 6) + 0.3f * Tile(u, v, 24) + 0.1f * Tile(u, v, 64);
                float ripple = 0.5f + 0.5f * Mathf.Sin((v + 0.15f * n) * Mathf.PI * 2f * 6f);
                Color c = Color.Lerp(a, b, n);
                c *= 1f - 0.06f * ripple;
                c *= 1f + (Random.value - 0.5f) * 0.08f; // butiran pasir
                c.a = 1f;
                px[y * N + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        string path = Root + "/" + name + ".png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);

        var layer = new TerrainLayer
        {
            diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(path),
            tileSize = new Vector2(tile, tile),
            smoothness = smooth,
            metallic = 0f
        };
        AssetDatabase.CreateAsset(layer, Root + "/" + name + ".terrainlayer");
        return layer;
    }

    static float Tile(float u, float v, float f)
    {
        float s00 = Mathf.PerlinNoise(u * f, v * f);
        float s10 = Mathf.PerlinNoise((u - 1f) * f, v * f);
        float s01 = Mathf.PerlinNoise(u * f, (v - 1f) * f);
        float s11 = Mathf.PerlinNoise((u - 1f) * f, (v - 1f) * f);
        return s00 * (1 - u) * (1 - v) + s10 * u * (1 - v) + s01 * (1 - u) * v + s11 * u * v;
    }

    // ------------------------------------------------------------------ VEGETASI

    static void ScatterVegetation(Terrain terrain)
    {
        var td = terrain.terrainData;

        var mTrunk = Mat("PalmTrunk", new Color(0.36f, 0.29f, 0.22f), 0.1f);
        var mFrond = Mat("PalmFrond", new Color(0.18f, 0.42f, 0.12f), 0.35f);
        var mNut = Mat("Coconut", new Color(0.30f, 0.40f, 0.12f), 0.3f);
        var mPandan = Mat("Pandan", new Color(0.30f, 0.50f, 0.16f), 0.3f);
        var mGrass = Mat("BeachGrass", new Color(0.55f, 0.62f, 0.25f), 0.2f);
        var mShrub = Mat("Shrub", new Color(0.14f, 0.33f, 0.12f), 0.25f);
        var mVine = Mat("Creeper", new Color(0.22f, 0.46f, 0.16f), 0.3f);
        var mFlower = Mat("Flower", new Color(0.80f, 0.35f, 0.65f), 0.3f);
        var mWood = Mat("Driftwood", new Color(0.55f, 0.50f, 0.44f), 0.05f);
        var mRock = Mat("Rock", new Color(0.42f, 0.41f, 0.40f), 0.15f);

        // 0,1 : kelapa  2: pandan  3: rumput  4: semak  5: tapak kuda  6: kayu apung  7: batu
        var prefabs = new GameObject[]
        {
            BuildPalm("CoconutPalm_A", 1, 10.5f, 2.5f, mTrunk, mFrond, mNut),
            BuildPalm("CoconutPalm_B", 2, 8.5f, -3.5f, mTrunk, mFrond, mNut),
            BuildPandan(mTrunk, mPandan),
            BuildGrass(mGrass),
            BuildShrub(mShrub),
            BuildCreeper(mVine, mFlower),
            BuildDriftwood(mWood),
            BuildRock(mRock)
        };

        var protos = new TreePrototype[prefabs.Length];
        for (int i = 0; i < prefabs.Length; i++) protos[i] = new TreePrototype { prefab = prefabs[i] };
        td.treePrototypes = protos;

        var list = new List<TreeInstance>();
        //      proto tries   max  minAbove maxAbove freq  clust  sMin  sMax  offset
        Scatter(td, list, 0, 20000, 70, 1.2f, 9f, 7f, 0.50f, 0.8f, 1.2f, 3f);
        Scatter(td, list, 1, 20000, 50, 1.2f, 9f, 9f, 0.50f, 0.8f, 1.2f, 11f);
        Scatter(td, list, 2, 20000, 60, 2.2f, 7f, 8f, 0.50f, 0.8f, 1.3f, 21f);
        Scatter(td, list, 3, 80000, 3500, 1.6f, 9f, 10f, 0.35f, 0.7f, 1.4f, 5f);
        Scatter(td, list, 4, 30000, 160, 3.0f, 9f, 12f, 0.45f, 0.8f, 1.4f, 7f);
        Scatter(td, list, 5, 30000, 250, 0.9f, 3f, 14f, 0.50f, 0.8f, 1.5f, 9f);
        Scatter(td, list, 6, 20000, 14, 0.6f, 1.6f, 1f, 0.00f, 0.8f, 1.3f, 0f);
        Scatter(td, list, 7, 20000, 25, 0.4f, 4f, 5f, 0.65f, 0.6f, 1.6f, 13f);
        td.SetTreeInstances(list.ToArray(), true);
    }

    static void Scatter(TerrainData td, List<TreeInstance> list, int proto, int tries, int maxCount,
        float minAbove, float maxAbove, float freq, float clusterMin, float sMin, float sMax, float offset)
    {
        int count = 0;
        for (int i = 0; i < tries && count < maxCount; i++)
        {
            float nx = (float)rng.NextDouble(), nz = (float)rng.NextDouble();
            float h = td.GetInterpolatedHeight(nx, nz);
            float above = h - WaterY;
            if (above < minAbove || above > maxAbove) continue;
            if (Mathf.PerlinNoise(nx * freq + offset, nz * freq + offset) < clusterMin) continue;
            if (td.GetSteepness(nx, nz) > 25f) continue;

            float s = Mathf.Lerp(sMin, sMax, (float)rng.NextDouble());
            list.Add(new TreeInstance
            {
                position = new Vector3(nx, h / SizeY, nz),
                prototypeIndex = proto,
                rotation = (float)rng.NextDouble() * Mathf.PI * 2f,
                widthScale = s,
                heightScale = s * Mathf.Lerp(0.9f, 1.1f, (float)rng.NextDouble()),
                color = Color.white,
                lightmapColor = Color.white
            });
            count++;
        }
    }

    // ---- Pohon-pohon prosedural (satu mesh per prefab supaya ringan).

    static GameObject BuildPalm(string name, int seed, float height, float bend, Material mTrunk, Material mFrond, Material mNut)
    {
        var r = new System.Random(seed);
        var trunk = new List<CombineInstance>();
        var leaves = new List<CombineInstance>();
        var nuts = new List<CombineInstance>();

        const int segs = 16;
        Vector3 prev = Vector3.zero;
        for (int i = 1; i <= segs; i++)
        {
            float t = i / (float)segs;
            var p = new Vector3(bend * t * t, height * t, 0.4f * Mathf.Sin(t * 2f) * Mathf.Sign(bend));
            float rad = Mathf.Lerp(0.26f, 0.15f, t) * (1f + 0.6f * Mathf.Pow(1f - t, 6f));
            AddCylinder(trunk, prev, p, rad);
            prev = p;
        }
        Vector3 top = prev;

        // dua lingkar pelepah: atas (tegak) dan bawah (menjuntai)
        for (int i = 0; i < 8; i++)
            AddBlade(leaves, top, 360f * i / 8f + Rand(r, -10, 10), 60f, -10f, 9, 0.75f, 0.06f, true);
        for (int i = 0; i < 10; i++)
            AddBlade(leaves, top, 360f * i / 10f + 18f + Rand(r, -10, 10), 25f, -70f, 9, 0.75f, 0.06f, true);

        for (int i = 0; i < 6; i++)
        {
            float ang = (float)(r.NextDouble() * Mathf.PI * 2f);
            var pos = top + new Vector3(Mathf.Cos(ang) * 0.3f, -0.25f, Mathf.Sin(ang) * 0.3f);
            AddPart(nuts, sphereMesh, Matrix4x4.TRS(pos, Quaternion.identity, Vector3.one * 0.28f));
        }

        return SavePrefab(name, new[] { trunk, leaves, nuts }, new[] { mTrunk, mFrond, mNut });
    }

    static GameObject BuildPandan(Material mTrunk, Material mLeaf)
    {
        var r = new System.Random(5);
        var stem = new List<CombineInstance>();
        var leaves = new List<CombineInstance>();
        AddCylinder(stem, Vector3.zero, new Vector3(0.3f, 0.9f, 0f), 0.1f);
        for (int i = 0; i < 22; i++)
            AddBlade(leaves, new Vector3(0.3f, 0.9f, 0f), 360f * i / 22f + Rand(r, -8, 8),
                Rand(r, 30, 70), -45f, 7, 0.55f, 0.22f, false);
        return SavePrefab("PandanBush", new[] { stem, leaves }, new[] { mTrunk, mLeaf });
    }

    static GameObject BuildGrass(Material m)
    {
        var r = new System.Random(6);
        var g = new List<CombineInstance>();
        for (int i = 0; i < 28; i++)
        {
            var o = new Vector3(Rand(r, -0.25f, 0.25f), 0f, Rand(r, -0.25f, 0.25f));
            AddBlade(g, o, Rand(r, 0, 360), Rand(r, 70, 88), -20f, 4, 0.2f, 0.035f, false);
        }
        return SavePrefab("BeachGrass", new[] { g }, new[] { m });
    }

    static GameObject BuildShrub(Material m)
    {
        var r = new System.Random(7);
        var g = new List<CombineInstance>();
        for (int i = 0; i < 9; i++)
        {
            var pos = new Vector3(Rand(r, -0.9f, 0.9f), Rand(r, 0.4f, 1.1f), Rand(r, -0.9f, 0.9f));
            float s = Rand(r, 0.6f, 1.2f);
            AddPart(g, sphereMesh, Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(s, s * 0.8f, s)));
        }
        return SavePrefab("CoastalShrub", new[] { g }, new[] { m });
    }

    static GameObject BuildCreeper(Material mVine, Material mFlower)
    {
        var r = new System.Random(8);
        var g = new List<CombineInstance>();
        var f = new List<CombineInstance>();
        for (int i = 0; i < 14; i++)
        {
            var pos = new Vector3(Rand(r, -1.4f, 1.4f), 0.03f, Rand(r, -1.4f, 1.4f));
            float s = Rand(r, 0.35f, 0.6f);
            AddPart(g, sphereMesh, Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(s, 0.04f, s)));
        }
        for (int i = 0; i < 5; i++)
        {
            var pos = new Vector3(Rand(r, -1.2f, 1.2f), 0.09f, Rand(r, -1.2f, 1.2f));
            AddPart(f, sphereMesh, Matrix4x4.TRS(pos, Quaternion.identity, Vector3.one * 0.12f));
        }
        return SavePrefab("BeachMorningGlory", new[] { g, f }, new[] { mVine, mFlower });
    }

    static GameObject BuildDriftwood(Material m)
    {
        var g = new List<CombineInstance>();
        AddCylinder(g, new Vector3(-1.2f, 0.15f, 0f), new Vector3(1.2f, 0.25f, 0.2f), 0.16f);
        AddCylinder(g, new Vector3(0.2f, 0.22f, 0.1f), new Vector3(0.6f, 0.55f, 0.35f), 0.06f);
        return SavePrefab("Driftwood", new[] { g }, new[] { m });
    }

    static GameObject BuildRock(Material m)
    {
        var g = new List<CombineInstance>();
        AddPart(g, sphereMesh, Matrix4x4.TRS(new Vector3(0, 0.15f, 0), Quaternion.Euler(0, 20, 0), new Vector3(0.9f, 0.55f, 0.7f)));
        AddPart(g, sphereMesh, Matrix4x4.TRS(new Vector3(0.5f, 0.1f, 0.3f), Quaternion.Euler(0, 70, 0), new Vector3(0.5f, 0.35f, 0.5f)));
        AddPart(g, sphereMesh, Matrix4x4.TRS(new Vector3(-0.4f, 0.08f, -0.3f), Quaternion.identity, new Vector3(0.4f, 0.25f, 0.35f)));
        return SavePrefab("BeachRock", new[] { g }, new[] { m });
    }

    // ---- helper geometri

    static float Rand(System.Random r, float a, float b) { return a + (float)r.NextDouble() * (b - a); }

    static void AddPart(List<CombineInstance> list, Mesh mesh, Matrix4x4 m)
    {
        list.Add(new CombineInstance { mesh = mesh, transform = m });
    }

    static void AddCylinder(List<CombineInstance> list, Vector3 a, Vector3 b, float radius)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        var q = Quaternion.FromToRotation(Vector3.up, d);
        AddPart(list, cylMesh, Matrix4x4.TRS((a + b) * 0.5f, q, new Vector3(radius * 2f, len * 0.51f, radius * 2f)));
    }

    // pelepah/daun melengkung: rangkaian kubus pipih, opsional dengan anak daun kiri-kanan
    static void AddBlade(List<CombineInstance> list, Vector3 origin, float yaw, float pitch0, float pitch1,
        int segs, float segLen, float width, bool leaflets)
    {
        Vector3 p = origin;
        for (int i = 0; i < segs; i++)
        {
            float k = i / (float)Mathf.Max(1, segs - 1);
            float pitch = Mathf.Lerp(pitch0, pitch1, k * k * 0.5f + k * 0.5f);
            var q = Quaternion.Euler(-pitch, yaw, 0f);
            Vector3 d = q * Vector3.forward;
            float w = width * (1f - k * 0.85f);
            AddPart(list, cubeMesh, Matrix4x4.TRS(p + d * segLen * 0.5f, q, new Vector3(w, 0.02f, segLen * 1.05f)));

            if (leaflets)
            {
                float len = 0.9f * (1f - k * 0.7f);
                for (int s = -1; s <= 1; s += 2)
                {
                    var ql = Quaternion.Euler(-pitch + 15f, yaw + 60f * s, 0f);
                    Vector3 dl = ql * Vector3.forward;
                    AddPart(list, cubeMesh, Matrix4x4.TRS(p + dl * len * 0.5f, ql, new Vector3(0.09f, 0.012f, len)));
                }
            }
            p += d * segLen;
        }
    }

    static GameObject SavePrefab(string name, List<CombineInstance>[] groups, Material[] mats)
    {
        var final = new CombineInstance[groups.Length];
        for (int i = 0; i < groups.Length; i++)
        {
            var m = new Mesh { indexFormat = IndexFormat.UInt32 };
            m.CombineMeshes(groups[i].ToArray(), true, true);
            final[i] = new CombineInstance { mesh = m, transform = Matrix4x4.identity };
        }
        var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        mesh.CombineMeshes(final, false, false);
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, Root + "/" + name + ".mesh");

        var go = new GameObject(name);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, Root + "/" + name + ".prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    // ------------------------------------------------------------------ MATERIAL

    static Shader LitShader()
    {
        var s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        return s;
    }

    static Material Mat(string name, Color c, float smooth, bool transparent = false)
    {
        var m = new Material(LitShader()) { name = name };
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
        if (transparent) MakeTransparent(m);
        AssetDatabase.CreateAsset(m, Root + "/" + name + ".mat");
        return m;
    }

    static void MakeTransparent(Material m)
    {
        if (m.HasProperty("_Surface")) // URP
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        else if (m.HasProperty("_Mode")) // Built-in Standard
        {
            m.SetFloat("_Mode", 3f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_ALPHABLEND_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
    }

    // ------------------------------------------------------------------ AIR, CAHAYA, KAMERA

    static void BuildWater(Transform parent)
    {
        var go = new GameObject("Ocean");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(0f, WaterY, 0f);
        go.AddComponent<MeshFilter>();
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = Mat("OceanWater", new Color(0.05f, 0.38f, 0.45f, 0.78f), 0.95f, true);
        mr.shadowCastingMode = ShadowCastingMode.Off;
        var w = go.AddComponent<WaterWaves>();
        w.size = SizeX;
        w.Build();
    }

    static void BuildLighting(Transform parent)
    {
        var sunGo = new GameObject("Sun");
        sunGo.transform.SetParent(parent, false);
        sunGo.transform.rotation = Quaternion.Euler(38f, -35f, 0f);
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.95f, 0.82f);
        sun.intensity = 1.2f;
        sun.shadows = LightShadows.Soft;

        var sky = new Material(Shader.Find("Skybox/Procedural")) { name = "BeachSky" };
        sky.SetFloat("_SunSize", 0.04f);
        sky.SetFloat("_AtmosphereThickness", 1.0f);
        sky.SetColor("_SkyTint", new Color(0.5f, 0.5f, 0.5f));
        sky.SetColor("_GroundColor", new Color(0.75f, 0.7f, 0.6f));
        AssetDatabase.CreateAsset(sky, Root + "/BeachSky.mat");

        RenderSettings.skybox = sky;
        RenderSettings.sun = sun;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.0012f;
        RenderSettings.fogColor = new Color(0.72f, 0.82f, 0.9f);
        DynamicGI.UpdateEnvironment();
    }

    static void PlaceCamera(Terrain terrain)
    {
        var cam = Camera.main;
        if (cam == null)
        {
            var g = new GameObject("Main Camera");
            g.tag = "MainCamera";
            cam = g.AddComponent<Camera>();
            g.AddComponent<AudioListener>();
        }
        float wz = -SizeZ / 2f + SizeZ * 0.43f;
        float y = terrain.SampleHeight(new Vector3(0f, 0f, wz)) + 1.7f;
        cam.transform.position = new Vector3(0f, y, wz);
        cam.transform.rotation = Quaternion.Euler(8f, 180f, 0f); // menghadap laut
        cam.farClipPlane = 2000f;
    }
}
#endif

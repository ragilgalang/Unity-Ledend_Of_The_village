using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Random = System.Random;

/// Generator biome lautan: terumbu karang, hutan kelp, dan palung samudra dalam (URP).
public class OceanBiomeGenerator : MonoBehaviour
{
    [Header("Dunia")]
    public int seed = 11;
    public float size = 260f;
    [Range(120, 320)] public int resolution = 260;

    [Header("Flora")]
    public int kelpCount = 420;
    public int seagrassCount = 7000;
    public int coralCount = 650;
    public int rockCount = 260;
    public int glowPlantCount = 500;

    [Header("Fauna")]
    public int fishSchools = 14;
    public int fishPerSchool = 28;
    public int jellyfishCount = 35;
    public int turtleCount = 4;
    public int whaleCount = 2;

    Random rng;
    Transform root;
    Shader lit;
    Texture2D sandTex, grainTex;

    float R() => (float)rng.NextDouble();
    float R(float a, float b) => Mathf.Lerp(a, b, R());
    static Color A(Color c, float a) { c.a = a; return c; }

    void Start()
    {
        if (Application.isPlaying) Generate();
    }

    [ContextMenu("Generate Ocean")]
    public void Generate()
    {
        Clear();
        rng = new Random(seed);
        lit = Resources.Load<Shader>("OceanLit");
        var surfaceShader = Resources.Load<Shader>("OceanSurface");
        var rayShader = Resources.Load<Shader>("OceanRays");
        if (lit == null || surfaceShader == null || rayShader == null)
        {
            Debug.LogError("Shader Ocean tidak ditemukan di folder Resources.");
            return;
        }

        root = new GameObject("Ocean World").transform;
        root.SetParent(transform, false);
        sandTex = Noise(512, 60f, 0.82f, 0.3f);
        grainTex = Noise(256, 14f, 0.78f, 0.45f);

        BuildSeabed();
        BuildSurface(new Material(surfaceShader));
        BuildRays(new Material(rayShader));
        BuildRocks();
        BuildSeagrass();
        BuildKelp();
        BuildCorals();
        BuildGlowPlants();
        BuildShipwreck();
        BuildRuins();
        BuildFauna();
        BuildParticles();
        SetupScene();
    }

    public void Clear()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i).gameObject;
            child.transform.SetParent(null);
            if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
        }
    }

    Texture2D Noise(int res, float frequency, float baseValue, float contrast)
    {
        var tex = new Texture2D(res, res, TextureFormat.RGBA32, true);
        var data = new Color[res * res];
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                float u = (float)x / res, v = (float)y / res;
                float a = Mathf.PerlinNoise(u * frequency, v * frequency);
                float b = Mathf.PerlinNoise(u * frequency * 4f, v * frequency * 4f);
                float l = Mathf.Clamp01(baseValue + (a - 0.5f) * contrast + (b - 0.5f) * contrast * 0.6f);
                data[y * res + x] = new Color(l, l, l, 1f);
            }
        tex.SetPixels(data);
        tex.wrapMode = TextureWrapMode.Mirror;
        tex.anisoLevel = 8;
        tex.Apply(true);
        return tex;
    }

    Material Mat(Texture2D tex, float sway = 0f, float caustics = 1f, float emission = 0f, float swim = 0f)
    {
        var m = new Material(lit);
        m.SetTexture("_BaseMap", tex != null ? tex : Texture2D.whiteTexture);
        m.SetFloat("_Sway", sway);
        m.SetFloat("_Caustics", caustics);
        m.SetFloat("_Emission", emission);
        m.SetFloat("_Swim", swim);
        return m;
    }

    GameObject Spawn(string name, Mesh mesh, Material mat, Transform parent = null, bool shadows = true)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent != null ? parent : root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return go;
    }

    // ---------------- Bentuk dasar laut ----------------
    // Barat: terumbu dangkal. Tengah: landas berkelp. Timur: palung dalam.
    float Height(float x, float z)
    {
        float o = seed * 7.31f;
        float wobble = (Mathf.PerlinNoise(z * 0.022f + o, 0.5f) - 0.5f) * 40f;
        float u = x + wobble;
        float h = -7f;
        h = Mathf.Lerp(h, -19f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-55f, -10f, u)));
        h = Mathf.Lerp(h, -68f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(20f, 62f, u)));
        h += (Mathf.PerlinNoise(x * 0.035f + o, z * 0.035f + o) - 0.5f) * 8f;
        h += (Mathf.PerlinNoise(x * 0.12f - o, z * 0.12f) - 0.5f) * 1.6f;
        return Mathf.Min(h, -3.5f);
    }

    Vector3 Normal(float x, float z)
    {
        const float e = 0.7f;
        return new Vector3(Height(x - e, z) - Height(x + e, z), 2f * e, Height(x, z - e) - Height(x, z + e)).normalized;
    }

    /// Titik acak di dasar laut pada rentang kedalaman tertentu.
    bool Floor(float minY, float maxY, out Vector3 p)
    {
        for (int i = 0; i < 30; i++)
        {
            float x = R(-0.47f, 0.47f) * size, z = R(-0.47f, 0.47f) * size;
            float h = Height(x, z);
            if (h >= minY && h <= maxY) { p = new Vector3(x, h, z); return true; }
        }
        p = Vector3.zero;
        return false;
    }

    void BuildSeabed()
    {
        var md = new OceanMeshBuilder();
        float step = size / resolution;
        for (int zi = 0; zi <= resolution; zi++)
            for (int xi = 0; xi <= resolution; xi++)
            {
                float x = -size / 2f + xi * step, z = -size / 2f + zi * step;
                float h = Height(x, z);
                Vector3 n = Normal(x, z);
                Color col = Color.Lerp(new Color(0.93f, 0.82f, 0.58f), new Color(0.48f, 0.46f, 0.42f), Mathf.InverseLerp(-12f, -28f, h));
                col = Color.Lerp(col, new Color(0.16f, 0.17f, 0.22f), Mathf.InverseLerp(-32f, -55f, h));
                col = Color.Lerp(col, new Color(0.30f, 0.30f, 0.31f), Mathf.InverseLerp(0.85f, 0.6f, n.y));
                md.Vertex(new Vector3(x, h, z), n, new Vector2(x / 12f, z / 12f), A(col, 0f));
            }
        int w = resolution + 1;
        for (int zi = 0; zi < resolution; zi++)
            for (int xi = 0; xi < resolution; xi++)
            {
                int i = zi * w + xi;
                md.Triangle(i, i + w, i + 1);
                md.Triangle(i + 1, i + w, i + w + 1);
            }
        var go = Spawn("Dasar Laut", md.Build("DasarLaut"), Mat(sandTex));
        go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
    }

    void BuildSurface(Material mat)
    {
        var md = new OceanMeshBuilder();
        const int res = 240;
        float extent = size * 1.8f;
        for (int z = 0; z <= res; z++)
            for (int x = 0; x <= res; x++)
                md.Vertex(new Vector3((x / (float)res - 0.5f) * extent, 0, (z / (float)res - 0.5f) * extent), Vector3.up, Vector2.zero, Color.white);
        for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                int i = z * (res + 1) + x;
                md.Triangle(i, i + res + 1, i + 1);
                md.Triangle(i + 1, i + res + 1, i + res + 2);
            }
        var mesh = md.Build("Permukaan");
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(extent, 10f, extent));
        Spawn("Permukaan Laut", mesh, mat, null, false);
    }

    void BuildRays(Material mat)
    {
        var md = new OceanMeshBuilder();
        for (int i = 0; i < 90; i++)
        {
            var top = new Vector3(R(-0.45f, 0.3f) * size, -0.5f, R(-0.45f, 0.45f) * size);
            var bottom = top + new Vector3(7f, -R(14f, 30f), 3f);
            Vector3 side = Quaternion.Euler(0, R(0, 180), 0) * Vector3.right;
            float wt = R(0.4f, 1.4f), wb = wt * 2.6f;
            md.Quad(bottom - side * wb, bottom + side * wb, top + side * wt, top - side * wt, Vector3.up, Color.white, Color.white);
        }
        Spawn("Sinar Matahari", md.Build("Sinar"), mat, null, false);
    }

    void BuildRocks()
    {
        var mat = Mat(grainTex);
        var meshes = new Mesh[5];
        for (int i = 0; i < meshes.Length; i++)
        {
            var md = new OceanMeshBuilder();
            md.Blob(new Vector3(i * 3.7f, 0, i * 1.9f) * 0.001f, Vector3.one, 0.9f, 2.2f + i * 0.2f, A(new Color(0.42f, 0.44f, 0.43f), 0));
            meshes[i] = md.Build("Batu");
            meshes[i].RecalculateNormals();
        }
        for (int i = 0; i < rockCount; i++)
        {
            if (!Floor(-75f, -4f, out var p)) continue;
            var go = Spawn("Batu", meshes[rng.Next(meshes.Length)], mat);
            float s = R(0.5f, 2.2f) * (p.y < -40f ? 2.2f : 1f);
            go.transform.localPosition = p;
            go.transform.localScale = new Vector3(s, s * R(0.5f, 1.3f), s);
            go.transform.localRotation = Quaternion.Euler(R(-20, 20), R(0, 360), R(-20, 20));
        }
    }

    void BuildSeagrass()
    {
        var mat = Mat(null, 0.22f);
        var patches = new OceanMeshBuilder[16];
        for (int i = 0; i < patches.Length; i++) patches[i] = new OceanMeshBuilder();
        for (int i = 0; i < seagrassCount; i++)
        {
            if (!Floor(-24f, -4f, out var p)) continue;
            var md = patches[Mathf.Clamp((int)((p.x / size + 0.5f) * 4), 0, 3) * 4 + Mathf.Clamp((int)((p.z / size + 0.5f) * 4), 0, 3)];
            for (int blade = 0; blade < 4; blade++)
            {
                Vector3 basePos = p + new Vector3(R(-0.3f, 0.3f), -0.1f, R(-0.3f, 0.3f));
                Vector3 side = Quaternion.Euler(0, R(0, 360), 0) * Vector3.right;
                Vector3 lean = new Vector3(R(-0.2f, 0.2f), 0, R(-0.2f, 0.2f));
                float h = R(0.4f, 1.3f);
                Vector3 prev = basePos;
                for (int s = 1; s <= 3; s++)
                {
                    float t = s / 3f, t0 = (s - 1) / 3f;
                    Vector3 next = basePos + Vector3.up * h * t + lean * t * t * 2f;
                    float w0 = 0.06f * (1f - t0 * 0.8f), w1 = 0.06f * (1f - t * 0.8f);
                    Color g0 = Color.Lerp(new Color(0.10f, 0.35f, 0.18f), new Color(0.45f, 0.80f, 0.30f), t0);
                    Color g1 = Color.Lerp(new Color(0.10f, 0.35f, 0.18f), new Color(0.45f, 0.80f, 0.30f), t);
                    md.Quad(prev - side * w0, prev + side * w0, next + side * w1, next - side * w1, Vector3.up, A(g0, t0 * t0), A(g1, t * t));
                    prev = next;
                }
            }
        }
        foreach (var md in patches)
            if (md.Count > 0) Spawn("Lamun", md.Build("Lamun"), mat, null, false);
    }

    Mesh KelpMesh(float height)
    {
        var md = new OceanMeshBuilder();
        int segments = Mathf.CeilToInt(height / 0.7f);
        Vector3 prev = Vector3.down * 0.2f;
        for (int i = 1; i <= segments; i++)
        {
            float t = i / (float)segments, t0 = (i - 1) / (float)segments;
            var next = new Vector3(Mathf.Sin(i * 0.6f) * 0.18f, height * t, Mathf.Cos(i * 0.45f) * 0.18f);
            var stem = new Color(0.23f, 0.34f, 0.10f);
            md.Tube(prev, next, 0.07f, 0.06f, A(stem, t0 * 2.5f), A(stem, t * 2.5f), 5);
            // daun: pita meruncing yang bergelombang
            Vector3 dir = Quaternion.Euler(0, i * 137.5f, 0) * Vector3.right;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            var leaf = Color.Lerp(new Color(0.30f, 0.45f, 0.10f), new Color(0.62f, 0.70f, 0.18f), R());
            float len = R(0.8f, 1.5f);
            Vector3 a = next;
            float wa = 0.03f;
            for (int s = 1; s <= 4; s++)
            {
                float q = s / 4f;
                Vector3 b = next + dir * len * q + Vector3.up * (len * 0.7f * q + Mathf.Sin(q * 9f) * 0.06f);
                float wb = 0.2f * Mathf.Sin(Mathf.PI * q * 0.92f) + 0.01f;
                md.Quad(a - side * wa, a + side * wa, b + side * wb, b - side * wb, Vector3.up, A(leaf, t * 2.5f + q * 0.2f), A(leaf, t * 2.5f + q * 0.4f));
                a = b; wa = wb;
            }
            prev = next;
        }
        return md.Build("Kelp");
    }

    void BuildKelp()
    {
        var mat = Mat(grainTex, 0.45f);
        var meshes = new Mesh[6];
        for (int i = 0; i < meshes.Length; i++) meshes[i] = KelpMesh(R(6f, 13f));
        int placed = 0;
        for (int i = 0; i < kelpCount * 6 && placed < kelpCount; i++)
        {
            if (!Floor(-26f, -14f, out var p)) continue;
            if (Mathf.PerlinNoise(p.x * 0.05f + 30f, p.z * 0.05f) < 0.48f) continue; // mengelompok jadi hutan
            var go = Spawn("Kelp", meshes[rng.Next(meshes.Length)], mat);
            go.transform.localPosition = p;
            go.transform.localRotation = Quaternion.Euler(0, R(0, 360), 0);
            go.transform.localScale = Vector3.one * R(0.7f, 1.05f);
            placed++;
        }
    }

    void Branch(OceanMeshBuilder md, Vector3 from, Vector3 dir, float len, float radius, int depth, Color color)
    {
        Vector3 to = from + dir.normalized * len;
        var tip = Color.Lerp(color, Color.white, depth == 0 ? 0.55f : 0.1f);
        md.Tube(from, to, radius, radius * 0.65f, A(color, 0), A(tip, 0), 6);
        if (depth == 0) { md.Blob(to, Vector3.one * radius * 0.8f, 0f, 1f, A(tip, 0), 4, 6); return; }
        int kids = rng.Next(2, 4);
        for (int i = 0; i < kids; i++)
            Branch(md, to, dir + new Vector3(R(-0.9f, 0.9f), R(0f, 0.6f), R(-0.9f, 0.9f)), len * 0.75f, radius * 0.65f, depth - 1, color);
    }

    Mesh CoralMesh(int kind, Color color)
    {
        var md = new OceanMeshBuilder();
        if (kind == 0) // karang bercabang
        {
            for (int i = 0; i < 4; i++) Branch(md, Vector3.zero, new Vector3(R(-0.6f, 0.6f), 1f, R(-0.6f, 0.6f)), 0.55f, 0.13f, 3, color);
        }
        else if (kind == 1) // karang otak
        {
            md.Blob(new Vector3(0, 0.25f, 0), new Vector3(0.9f, 0.65f, 0.9f), 0.35f, 9f, A(color, 0), 28, 40);
        }
        else if (kind == 2) // karang tabung
        {
            for (int i = 0; i < 9; i++)
            {
                var b = new Vector3(R(-0.5f, 0.5f), 0, R(-0.5f, 0.5f));
                var t = b + new Vector3(b.x * 0.4f, R(0.5f, 1.5f), b.z * 0.4f);
                md.Tube(b, t, 0.1f, 0.19f, A(color * 0.6f, 0), A(color, 0));
                md.Tube(t, t + Vector3.down * 0.25f, 0.19f, 0.02f, A(Color.Lerp(color, Color.white, 0.5f), 0), A(color * 0.25f, 0));
            }
        }
        else // karang kipas
        {
            for (int i = -5; i <= 5; i++)
                Branch(md, Vector3.zero, new Vector3(i * 0.2f, 1f - Mathf.Abs(i) * 0.07f, R(-0.05f, 0.05f)), 0.6f, 0.045f, 1, color);
        }
        return md.Build("Karang");
    }

    void BuildCorals()
    {
        var mat = Mat(grainTex);
        Color[] palette =
        {
            new Color(1f, 0.35f, 0.55f), new Color(1f, 0.55f, 0.15f), new Color(0.65f, 0.30f, 0.90f),
            new Color(0.25f, 0.55f, 1f), new Color(1f, 0.85f, 0.20f), new Color(0.95f, 0.18f, 0.15f),
        };
        var meshes = new Mesh[20];
        for (int i = 0; i < meshes.Length; i++) meshes[i] = CoralMesh(i % 4, palette[i % palette.Length]);
        for (int i = 0; i < coralCount; i++)
        {
            if (!Floor(-14f, -4f, out var p)) continue;
            var go = Spawn("Karang", meshes[rng.Next(meshes.Length)], mat);
            go.transform.localPosition = p + Vector3.down * 0.1f;
            go.transform.localRotation = Quaternion.Euler(R(-8, 8), R(0, 360), R(-8, 8));
            go.transform.localScale = Vector3.one * R(0.6f, 1.6f);
        }
    }

    void BuildGlowPlants()
    {
        Color[] glow = { new Color(0.15f, 0.95f, 0.85f), new Color(0.45f, 0.45f, 1f), new Color(0.95f, 0.35f, 0.85f) };
        var mat = Mat(null, 0.2f, 0f, 1.8f);
        var meshes = new Mesh[3];
        for (int m = 0; m < 3; m++)
        {
            var md = new OceanMeshBuilder();
            for (int i = 0; i < 6; i++)
            {
                var tip = new Vector3(R(-0.6f, 0.6f), R(0.6f, 1.8f), R(-0.6f, 0.6f));
                md.Tube(Vector3.zero, tip, 0.04f, 0.02f, A(glow[m] * 0.08f, 0), A(glow[m] * 0.25f, 0.8f), 5);
                md.Blob(tip, Vector3.one * R(0.07f, 0.13f), 0f, 1f, A(glow[m], 0.8f), 6, 8);
            }
            meshes[m] = md.Build("TanamanPendar");
        }
        for (int i = 0; i < glowPlantCount; i++)
        {
            if (!Floor(-80f, -40f, out var p)) continue;
            var go = Spawn("Tanaman Pendar", meshes[rng.Next(3)], mat, null, false);
            go.transform.localPosition = p;
            go.transform.localScale = Vector3.one * R(0.7f, 2f);
            go.transform.localRotation = Quaternion.Euler(0, R(0, 360), 0);
        }
    }

    void BuildShipwreck()
    {
        var md = new OceanMeshBuilder();
        var wood = A(new Color(0.36f, 0.23f, 0.13f), 0);
        var dark = A(new Color(0.22f, 0.14f, 0.09f), 0);
        const int ribs = 14;
        for (int i = 0; i < ribs; i++)
        {
            float z = (i - ribs / 2f) * 1.1f;
            float w = 3.2f * Mathf.Sqrt(Mathf.Max(0.12f, 1f - Mathf.Pow(z / 9f, 2f)));
            Vector3 prev = new Vector3(-w, 3f, z);
            for (int s = 1; s <= 8; s++)
            {
                float a = Mathf.PI + Mathf.PI * s / 8f;
                var next = new Vector3(Mathf.Cos(a) * w, 3f + Mathf.Sin(a) * 3f, z);
                md.Tube(prev, next, 0.14f, 0.14f, dark, dark, 6);
                // papan lambung, sebagian hilang
                if (i < ribs - 1 && R() > 0.22f)
                    md.Box((prev + next) * 0.5f + Vector3.forward * 0.55f, new Vector3(Vector3.Distance(prev, next), 0.09f, 1.02f),
                           Quaternion.FromToRotation(Vector3.right, next - prev), wood * R(0.75f, 1.15f));
                prev = next;
            }
            if (R() > 0.4f) md.Box(new Vector3(0, 2.6f, z), new Vector3(w * 1.7f, 0.1f, 0.9f), Quaternion.identity, wood);
        }
        md.Tube(new Vector3(0, 0.5f, 1f), new Vector3(1.5f, 10f, 2f), 0.28f, 0.18f, dark, dark);
        md.Tube(new Vector3(-2f, 7f, 1.7f), new Vector3(4.5f, 8f, 1.7f), 0.12f, 0.12f, dark, dark);
        md.Box(new Vector3(2.6f, 0.45f, -10f), new Vector3(1.2f, 0.9f, 0.8f), Quaternion.Euler(0, 25, 8), wood);
        md.Box(new Vector3(2.6f, 0.92f, -10f), new Vector3(1.26f, 0.12f, 0.86f), Quaternion.Euler(0, 25, 8), A(new Color(0.85f, 0.65f, 0.2f), 0));

        var go = Spawn("Bangkai Kapal", md.Build("Kapal"), Mat(grainTex));
        float x = -8f, pz = 22f;
        go.transform.localPosition = new Vector3(x, Height(x, pz) - 0.6f, pz);
        go.transform.localRotation = Quaternion.Euler(6f, 40f, 17f);
    }

    void BuildRuins()
    {
        var stone = new OceanMeshBuilder();
        var lamps = new OceanMeshBuilder();
        var teal = new Color(0.32f, 0.58f, 0.52f);
        stone.Box(new Vector3(0, -1f, 0), new Vector3(30, 4, 30), Quaternion.identity, A(teal * 0.6f, 0));
        for (int level = 0; level < 3; level++)
        {
            float w = 16f - level * 4.5f;
            stone.Box(new Vector3(0, 2f + level * 2.5f, 0), new Vector3(w, 2.5f, w), Quaternion.identity, A(teal * (0.75f + level * 0.12f), 0));
        }
        for (int i = 0; i < 4; i++)
            for (int j = -2; j <= 2; j++)
            {
                Vector3 p = Quaternion.Euler(0, i * 90, 0) * new Vector3(j * 6f, 0, 13.5f);
                float h = R(3f, 8f);
                stone.Box(p + Vector3.up * (h / 2f), new Vector3(1.4f, h, 1.4f), Quaternion.identity, A(teal, 0));
                if (h > 4.5f) lamps.Box(p + Vector3.up * (h + 0.45f), Vector3.one * 0.9f, Quaternion.identity, A(new Color(0.55f, 0.95f, 0.85f), 0));
            }
        lamps.Box(new Vector3(0, 10f, 0), Vector3.one * 2f, Quaternion.Euler(45, 45, 0), A(new Color(0.55f, 0.95f, 0.85f), 0));

        var parent = new GameObject("Reruntuhan Samudra").transform;
        parent.SetParent(root, false);
        float x = 82f, z = -10f;
        parent.localPosition = new Vector3(x, Height(x, z) + 0.5f, z);
        Spawn("Batu Prismarin", stone.Build("Reruntuhan"), Mat(grainTex, 0f, 0.3f), parent);
        Spawn("Lentera Laut", lamps.Build("Lentera"), Mat(null, 0f, 0f, 2.6f), parent, false);
        for (int i = 0; i < 4; i++)
        {
            var light = new GameObject("Cahaya Lentera").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = Quaternion.Euler(0, i * 90 + 45, 0) * new Vector3(0, 7f, 13f);
            light.type = LightType.Point;
            light.color = new Color(0.4f, 1f, 0.85f);
            light.range = 24f;
            light.intensity = 6f;
        }
    }

    // ---------------- Fauna ----------------
    /// Badan hewan air berbentuk lonjong, menghadap +Z. Alpha membesar ke arah ekor.
    static Mesh FishMesh(float length, float height, float width, Color back, Color belly, Color fin, bool horizontalTail)
    {
        var md = new OceanMeshBuilder();
        const int rings = 14, sides = 14;
        for (int r = 0; r <= rings; r++)
        {
            float t = r / (float)rings; // 0 = kepala
            float fat = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.7f) * 0.94f) + 0.02f;
            float z = (0.5f - t) * length;
            for (int s = 0; s <= sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides;
                var n = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                var col = Color.Lerp(belly, back, Mathf.InverseLerp(-0.4f, 0.5f, n.y));
                md.Vertex(new Vector3(n.x * width * fat, n.y * height * fat, z), n, new Vector2(s / (float)sides, t), A(col, t * t));
            }
        }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int i = r * (sides + 1) + s;
                md.Triangle(i, i + sides + 1, i + 1);
                md.Triangle(i + 1, i + sides + 1, i + sides + 2);
            }
        float tail = -length * 0.5f;
        Vector3 spread = horizontalTail ? Vector3.right * height * 1.8f : Vector3.up * height * 1.1f;
        Vector3 root0 = new Vector3(0, 0, tail + length * 0.08f);
        Vector3 end = new Vector3(0, 0, tail - length * 0.16f);
        md.Quad(root0, end - spread, end + Vector3.forward * length * 0.06f, end + spread, Vector3.right, A(fin, 1f), A(fin, 1.3f));
        md.Quad(new Vector3(0, height * 0.8f, length * 0.12f), new Vector3(0, height * 0.8f, -length * 0.2f),
                new Vector3(0, height * 1.7f, -length * 0.18f), new Vector3(0, height * 1.3f, 0), Vector3.right, A(fin, 0.1f), A(fin, 0.3f));
        for (int side = -1; side <= 1; side += 2)
            md.Quad(new Vector3(side * width * 0.8f, -height * 0.2f, length * 0.2f), new Vector3(side * width * 0.8f, -height * 0.3f, length * 0.05f),
                    new Vector3(side * width * 2.6f, -height * 0.7f, -length * 0.08f), new Vector3(side * width * 2.2f, -height * 0.5f, length * 0.06f),
                    Vector3.up, A(fin, 0f), A(fin, 0.2f));
        for (int side = -1; side <= 1; side += 2)
            md.Blob(new Vector3(side * width * 0.72f, height * 0.2f, length * 0.33f), Vector3.one * height * 0.12f, 0f, 1f, A(new Color(0.02f, 0.02f, 0.03f), 0), 6, 8);
        return md.Build("Ikan");
    }

    OceanSwimmer Swimmer(GameObject go, Vector3 center, float radius, float speed, float phase, float bob)
    {
        var s = go.AddComponent<OceanSwimmer>();
        s.center = center; s.radius = radius; s.speed = speed; s.phase = phase; s.bob = bob;
        return s;
    }

    void BuildFauna()
    {
        Color[] colors =
        {
            new Color(1f, 0.55f, 0.10f), new Color(0.20f, 0.60f, 1f), new Color(1f, 0.85f, 0.15f),
            new Color(0.75f, 0.80f, 0.88f), new Color(0.90f, 0.25f, 0.30f),
        };
        var fishMat = Mat(null, 0f, 0.6f, 0.05f, 0.09f);
        var fish = new Mesh[colors.Length];
        for (int i = 0; i < fish.Length; i++)
            fish[i] = FishMesh(0.8f, 0.19f, 0.09f, colors[i], Color.Lerp(colors[i], Color.white, 0.7f), colors[i] * 0.8f, false);

        for (int s = 0; s < fishSchools; s++)
        {
            // dua kelompok pertama dekat titik awal kamera
            Vector3 c = s < 2 ? new Vector3(-52f + s * 9f, -7f - s, -6f + s * 8f)
                              : new Vector3(R(-0.4f, 0.3f) * size, 0, R(-0.4f, 0.4f) * size);
            if (s >= 2) c.y = Mathf.Lerp(Height(c.x, c.z), -2f, R(0.3f, 0.7f));
            float radius = R(5f, 13f), speed = R(1.6f, 3f) * (R() < 0.5f ? -1f : 1f), phase = R(0, 6.28f);
            var mesh = fish[s % fish.Length];
            for (int i = 0; i < fishPerSchool; i++)
            {
                var go = Spawn("Ikan", mesh, fishMat, null, false);
                go.transform.localScale = Vector3.one * R(0.6f, 1.2f);
                var offset = new Vector3(R(-1.5f, 1.5f), R(-1.3f, 1.3f), R(-1.5f, 1.5f));
                Swimmer(go, c + offset, radius + R(-1.2f, 1.2f), speed, phase + R(-0.35f, 0.35f), 0.35f).Step(0f);
            }
        }

        var turtleMat = Mat(grainTex, 0f, 1f, 0f, 0.02f);
        var shell = new OceanMeshBuilder();
        var green = new Color(0.28f, 0.42f, 0.20f);
        var skin = new Color(0.55f, 0.65f, 0.38f);
        shell.Blob(Vector3.zero, new Vector3(0.75f, 0.32f, 0.95f), 0.12f, 6f, A(green, 0));
        shell.Blob(new Vector3(0, 0.02f, 1.15f), new Vector3(0.24f, 0.2f, 0.32f), 0f, 1f, A(skin, 0));
        for (int x = -1; x <= 1; x += 2)
        {
            shell.Blob(new Vector3(x * 0.95f, -0.08f, 0.45f), new Vector3(0.6f, 0.05f, 0.22f), 0f, 1f, A(skin, 1f), 8, 12);
            shell.Blob(new Vector3(x * 0.6f, -0.1f, -0.85f), new Vector3(0.3f, 0.05f, 0.18f), 0f, 1f, A(skin, 1f), 8, 12);
        }
        var turtle = shell.Build("Penyu");
        for (int i = 0; i < turtleCount; i++)
        {
            var go = Spawn("Penyu", turtle, turtleMat);
            var c = new Vector3(R(-85f, -35f), -4.5f, R(-40f, 40f));
            Swimmer(go, c, R(8f, 16f), R(0.7f, 1.2f), R(0, 6.28f), 0.8f).Step(0f);
        }

        var whale = FishMesh(14f, 1.9f, 1.8f, new Color(0.16f, 0.27f, 0.42f), new Color(0.65f, 0.72f, 0.78f), new Color(0.14f, 0.23f, 0.36f), true);
        var whaleMat = Mat(grainTex, 0f, 0.8f, 0f, 0f);
        for (int i = 0; i < whaleCount; i++)
        {
            var go = Spawn("Paus", whale, whaleMat);
            Swimmer(go, new Vector3(90f + i * 10f, -24f - i * 10f, -30f + i * 55f), 30f + i * 8f, 2.2f, i * 3f, 2f).Step(0f);
        }

        var jellyMat = Mat(null, 0.15f, 0f, 1.4f);
        var jelly = new OceanMeshBuilder();
        var pink = new Color(0.65f, 0.40f, 0.95f);
        jelly.Blob(Vector3.zero, new Vector3(0.6f, 0.5f, 0.6f), 0f, 1f, A(pink, 0), 10, 20, Mathf.PI * 0.55f);
        jelly.Blob(new Vector3(0, 0.12f, 0), Vector3.one * 0.18f, 0f, 1f, A(new Color(1f, 0.7f, 0.95f), 0), 6, 10);
        for (int i = 0; i < 12; i++)
        {
            Vector3 p = Quaternion.Euler(0, i * 30, 0) * new Vector3(0.45f, -0.05f, 0);
            for (int s = 1; s <= 6; s++)
            {
                var n = p + new Vector3(0, -0.3f, 0);
                jelly.Tube(p, n, 0.018f, 0.014f, A(pink * 0.6f, (s - 1) * 0.25f), A(pink * 0.6f, s * 0.25f), 4);
                p = n;
            }
        }
        var jellyMesh = jelly.Build("UburUbur");
        for (int i = 0; i < jellyfishCount; i++)
        {
            var go = Spawn("Ubur-ubur", jellyMesh, jellyMat, null, false);
            var c = new Vector3(R(30f, 110f), R(-52f, -18f), R(-100f, 100f));
            c.y = Mathf.Max(c.y, Height(c.x, c.z) + 4f);
            var s = Swimmer(go, c, R(1f, 4f), R(0.2f, 0.6f), R(0, 6.28f), 1.5f);
            s.jellyfish = true;
            s.Step(0f);
        }
    }

    // ---------------- Partikel ----------------
    void Particles(string name, Vector3 pos, Vector3 box, Mesh mesh, Material mat, float rate, float life,
                   float minSize, float maxSize, float minRise, float maxRise, float noiseStrength)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.localPosition = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = life;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = life;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.maxParticles = Mathf.CeilToInt(rate * life) + 100;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = box;

        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
        velocity.y = new ParticleSystem.MinMaxCurve(minRise, maxRise);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = noiseStrength;
        noise.frequency = 0.4f;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = mesh;
        r.enableGPUInstancing = false;
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        ps.Play();
    }

    void BuildParticles()
    {
        var bubble = new OceanMeshBuilder();
        bubble.Blob(Vector3.zero, Vector3.one * 0.5f, 0f, 1f, A(new Color(0.75f, 0.92f, 1f), 0), 6, 8);
        var bubbleMesh = bubble.Build("Gelembung");
        var bubbleMat = Mat(null, 0f, 0f, 0.35f);

        for (int i = 0; i < 26; i++)
        {
            if (!Floor(-28f, -6f, out var p)) continue;
            // umur dibatasi agar gelembung hilang sebelum mencapai permukaan
            float life = Mathf.Max(2f, (-p.y - 0.5f) / 1.6f);
            Particles("Gelembung", p, new Vector3(0.6f, 0.1f, 0.6f), bubbleMesh, bubbleMat, 4f, life, 0.04f, 0.16f, 1.2f, 1.6f, 0.25f);
        }

        var snowMat = Mat(null, 0f, 0f, 0.25f);
        Particles("Plankton", new Vector3(0, -22f, 0), new Vector3(size * 0.8f, 36f, size * 0.8f), bubbleMesh, snowMat,
                  600f, 14f, 0.02f, 0.06f, -0.12f, -0.02f, 0.15f);
    }

    // ---------------- Cahaya dan kamera ----------------
    void SetupScene()
    {
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) l.enabled = false;

        var sunGo = new GameObject("Matahari");
        sunGo.transform.SetParent(root, false);
        sunGo.transform.rotation = Quaternion.Euler(62f, 65f, 0f);
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.96f, 0.88f);
        sun.shadows = LightShadows.Soft;
        RenderSettings.sun = sun;

        Material sky = null;
        var skyShader = Shader.Find("Skybox/Procedural");
        if (skyShader != null)
        {
            sky = new Material(skyShader);
            sky.SetColor("_SkyTint", new Color(0.45f, 0.60f, 0.85f));
            RenderSettings.skybox = sky;
        }

        var volumeGo = new GameObject("Post Processing");
        volumeGo.transform.SetParent(root, false);
        var volume = volumeGo.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.Add<Tonemapping>(true).mode.value = TonemappingMode.Neutral;
        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.value = 0.85f;
        bloom.intensity.value = 1.1f;
        bloom.scatter.value = 0.75f;
        var grade = profile.Add<ColorAdjustments>(true);
        grade.contrast.value = 12f;
        grade.saturation.value = 12f;
        profile.Add<Vignette>(true).intensity.value = 0.28f;
        volume.sharedProfile = profile;

        Camera cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }
        float x = -68f, z = -14f;
        cam.transform.position = new Vector3(x, Mathf.Min(Height(x, z) + 3.5f, -2.5f), z);
        cam.transform.LookAt(new Vector3(-20f, -13f, 8f));
        cam.fieldOfView = 65f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 600f;
        cam.allowHDR = true;
        var extra = cam.GetUniversalAdditionalCameraData();
        extra.renderPostProcessing = true;
        extra.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

        var otherFly = cam.GetComponent("SakuraFlyCamera") as MonoBehaviour;
        if (otherFly != null) otherFly.enabled = false;
        if (cam.GetComponent<OceanFlyCamera>() == null) cam.gameObject.AddComponent<OceanFlyCamera>();

        var atmosphere = root.gameObject.AddComponent<OceanAtmosphere>();
        atmosphere.sun = sun;
        atmosphere.skybox = sky;
        atmosphere.Apply(cam);
        DynamicGI.UpdateEnvironment();
    }
}

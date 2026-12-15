using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Generator biome sakura (terinspirasi Cherry Grove) untuk URP.
public class SakuraBiomeGenerator : MonoBehaviour
{
    [Header("Dunia")]
    public int seed = 7;
    public float size = 200f;
    [Range(100, 300)] public int resolution = 220;
    public float hillHeight = 16f;

    [Header("Vegetasi")]
    public int treeCount = 85;
    public int blossomsPerTree = 750;
    public int grassTufts = 16000;
    public int groundPetals = 9000;
    public int rockCount = 140;

    [Header("Suasana")]
    public Color fogColor = new Color(0.86f, 0.74f, 0.82f);
    public float fogDensity = 0.0075f;
    public Vector3 sunAngle = new Vector3(28f, -35f, 0f);

    const float WaterLevel = -0.55f;

    System.Random rng;
    Transform root;
    Shader surface;

    class MeshData
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Color> c = new List<Color>();
        readonly List<int> t = new List<int>();

        public int Count => v.Count;

        public void Vertex(Vector3 p, Vector3 normal, Vector2 tex, Color color)
        {
            v.Add(p); n.Add(normal); uv.Add(tex); c.Add(color);
        }

        public void Triangle(int a, int b, int d) { t.Add(a); t.Add(b); t.Add(d); }

        /// Kartu segi empat. windBottom/windTop = seberapa kuat tertiup angin.
        public void Card(Vector3 center, Vector3 right, Vector3 up, Vector3 normal, Color color, float windBottom, float windTop)
        {
            int i = v.Count;
            Color low = color; low.a = windBottom;
            Color high = color; high.a = windTop;
            Vertex(center - right - up, normal, new Vector2(0, 0), low);
            Vertex(center + right - up, normal, new Vector2(1, 0), low);
            Vertex(center + right + up, normal, new Vector2(1, 1), high);
            Vertex(center - right + up, normal, new Vector2(0, 1), high);
            Triangle(i, i + 2, i + 1);
            Triangle(i, i + 3, i + 2);
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    float R() => (float)rng.NextDouble();
    float R(float a, float b) => Mathf.Lerp(a, b, R());
    Vector3 RandomInSphere()
    {
        Vector3 p;
        do p = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)); while (p.sqrMagnitude > 1f);
        return p;
    }

    void Start()
    {
        if (Application.isPlaying) Generate();
    }

    [ContextMenu("Generate Biome")]
    public void Generate()
    {
        Clear();
        rng = new System.Random(seed);
        surface = Resources.Load<Shader>("SakuraSurface");
        if (surface == null) { Debug.LogError("Shader SakuraSurface tidak ditemukan di folder Resources."); return; }

        root = new GameObject("Sakura World").transform;
        root.SetParent(transform, false);

        BuildGround();
        BuildWater();
        BuildTrees();
        BuildGrass();
        BuildGroundPetals();
        BuildRocks();
        BuildFallingPetals();
        SetupAtmosphere();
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

    // ---------------- Bentuk lahan ----------------
    float RiverCenter(float x) => Mathf.Sin(x * 0.035f + seed) * 18f + Mathf.Sin(x * 0.011f) * 12f;

    float Height(float x, float z)
    {
        float o = seed * 13.37f;
        float h = (Mathf.PerlinNoise(x * 0.018f + o, z * 0.018f + o) - 0.35f) * hillHeight
                + (Mathf.PerlinNoise(x * 0.06f - o, z * 0.06f + o) - 0.5f) * 2.2f;
        h = Mathf.Max(h, 0.15f + Mathf.PerlinNoise(x * 0.1f, z * 0.1f) * 0.5f);
        // bukit di tepi peta sebagai latar
        float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) / (size * 0.5f);
        h += Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1f, edge)) * hillHeight;
        // alur sungai
        float d = Mathf.Abs(z - RiverCenter(x));
        float bank = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 13f, d));
        return Mathf.Lerp(-1.8f, h, bank);
    }

    Vector3 Normal(float x, float z)
    {
        const float e = 0.6f;
        return new Vector3(Height(x - e, z) - Height(x + e, z), 2f * e, Height(x, z - e) - Height(x, z + e)).normalized;
    }

    Vector3 RandomLandPoint(float margin, float minHeight)
    {
        for (int i = 0; i < 40; i++)
        {
            float x = R(-0.5f, 0.5f) * (size - margin);
            float z = R(-0.5f, 0.5f) * (size - margin);
            float h = Height(x, z);
            if (h > minHeight) return new Vector3(x, h, z);
        }
        return new Vector3(0, Height(0, 40), 40);
    }

    Material Surface(Texture2D tex, float wind = 0f, float translucency = 0f)
    {
        var m = new Material(surface);
        m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Wind", wind);
        m.SetFloat("_Translucency", translucency);
        return m;
    }

    GameObject Spawn(string name, Mesh mesh, Material mat, bool castShadow = true)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return go;
    }

    void BuildGround()
    {
        var md = new MeshData();
        float step = size / resolution;
        for (int zi = 0; zi <= resolution; zi++)
            for (int xi = 0; xi <= resolution; xi++)
            {
                float x = -size / 2f + xi * step, z = -size / 2f + zi * step;
                float h = Height(x, z);
                Vector3 n = Normal(x, z);
                Color grass = Color.Lerp(new Color(0.34f, 0.50f, 0.20f), new Color(0.62f, 0.74f, 0.33f),
                                         Mathf.PerlinNoise(x * 0.05f, z * 0.05f));
                Color dirt = new Color(0.42f, 0.33f, 0.24f);
                Color sand = new Color(0.66f, 0.58f, 0.47f);
                Color col = Color.Lerp(grass, dirt, Mathf.InverseLerp(0.88f, 0.68f, n.y));
                col = Color.Lerp(col, sand, Mathf.InverseLerp(0.1f, -0.5f, h));
                col.a = 0f;
                md.Vertex(new Vector3(x, h, z), n, new Vector2(x / 9f, z / 9f), col);
            }

        int w = resolution + 1;
        for (int zi = 0; zi < resolution; zi++)
            for (int xi = 0; xi < resolution; xi++)
            {
                int i = zi * w + xi;
                md.Triangle(i, i + w, i + 1);
                md.Triangle(i + 1, i + w, i + w + 1);
            }

        var go = Spawn("Tanah", md.Build("Tanah"), Surface(SakuraTextures.Ground()));
        go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
    }

    void BuildWater()
    {
        var shader = Resources.Load<Shader>("SakuraWater");
        if (shader == null) return;
        var md = new MeshData();
        const int segments = 200;
        for (int i = 0; i <= segments; i++)
        {
            float x = -size / 2f + size * i / segments;
            float z = RiverCenter(x);
            md.Vertex(new Vector3(x, WaterLevel, z - 13f), Vector3.up, new Vector2(x, 0), Color.white);
            md.Vertex(new Vector3(x, WaterLevel, z + 13f), Vector3.up, new Vector2(x, 1), Color.white);
            if (i == 0) continue;
            int b = (i - 1) * 2;
            md.Triangle(b, b + 1, b + 2);
            md.Triangle(b + 2, b + 1, b + 3);
        }
        Spawn("Sungai", md.Build("Sungai"), new Material(shader), false);
    }

    // ---------------- Pohon ----------------
    static void Tube(MeshData md, Vector3 a, Vector3 b, float ra, float rb, int sides = 10)
    {
        Vector3 dir = (b - a).normalized;
        Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.95f ? Vector3.right : Vector3.up).normalized;
        Vector3 other = Vector3.Cross(dir, side);
        int start = md.Count;
        float len = Vector3.Distance(a, b);
        for (int i = 0; i <= sides; i++)
        {
            float ang = i * Mathf.PI * 2f / sides;
            Vector3 n = side * Mathf.Cos(ang) + other * Mathf.Sin(ang);
            md.Vertex(a + n * ra, n, new Vector2((float)i / sides, 0), new Color(1, 1, 1, 0));
            md.Vertex(b + n * rb, n, new Vector2((float)i / sides, len / 3f), new Color(1, 1, 1, 0));
        }
        for (int i = 0; i < sides; i++)
        {
            int k = start + i * 2;
            md.Triangle(k, k + 2, k + 1);
            md.Triangle(k + 1, k + 2, k + 3);
        }
    }

    void Limb(MeshData md, Vector3 from, Vector3 to, float r0, float r1, int segments)
    {
        Vector3 prev = from;
        float len = Vector3.Distance(from, to);
        for (int i = 1; i <= segments; i++)
        {
            float t = (float)i / segments;
            Vector3 p = Vector3.Lerp(from, to, t);
            if (i < segments) p += RandomInSphere() * len * 0.08f;
            Tube(md, prev, p, Mathf.Lerp(r0, r1, (float)(i - 1) / segments), Mathf.Lerp(r0, r1, t));
            prev = p;
        }
    }

    void BuildTreeVariant(out Mesh wood, out Mesh bloom)
    {
        var w = new MeshData();
        var f = new MeshData();

        float trunkHeight = R(3.2f, 4.6f);
        var top = new Vector3(R(-0.9f, 0.9f), trunkHeight, R(-0.9f, 0.9f));
        Limb(w, new Vector3(0, -0.5f, 0), top, 0.55f, 0.32f, 4);

        for (int i = 0; i < 5; i++) // akar
        {
            float a = i * Mathf.PI * 0.4f + R(-0.3f, 0.3f);
            Tube(w, new Vector3(0, 0.55f, 0), new Vector3(Mathf.Cos(a) * 1.3f, -0.35f, Mathf.Sin(a) * 1.3f), 0.28f, 0.03f, 7);
        }

        var lobes = new List<Vector3>();
        int branches = rng.Next(5, 8);
        for (int i = 0; i < branches; i++)
        {
            float a = i * Mathf.PI * 2f / branches + R(-0.35f, 0.35f);
            float reach = R(2.2f, 4.6f);
            Vector3 end = top + new Vector3(Mathf.Cos(a) * reach, R(0.9f, 2.8f), Mathf.Sin(a) * reach);
            Limb(w, top - Vector3.up * R(0f, 0.8f), end, 0.24f, 0.07f, 4);
            lobes.Add(end);
            Vector3 twig = Vector3.Lerp(top, end, 0.6f);
            Vector3 twigEnd = twig + new Vector3(R(-1.6f, 1.6f), R(0.8f, 1.8f), R(-1.6f, 1.6f));
            Limb(w, twig, twigEnd, 0.1f, 0.03f, 2);
            lobes.Add(twigEnd);
        }
        lobes.Add(top + Vector3.up * 2.8f);

        Vector3 crown = top + Vector3.up * 1.2f;
        for (int i = 0; i < blossomsPerTree; i++)
        {
            Vector3 lobe = lobes[rng.Next(lobes.Count)];
            Vector3 offset = RandomInSphere();
            Vector3 p = lobe + Vector3.Scale(offset, new Vector3(2.1f, 1.15f, 2.1f));
            Vector3 n = ((p - crown).normalized + Vector3.up * 0.6f).normalized;
            float depth = Mathf.InverseLerp(-1f, 1f, offset.y); // bagian bawah tajuk lebih gelap
            Color tint = Color.Lerp(new Color(0.83f, 0.66f, 0.76f), Color.white, depth);
            Quaternion q = Quaternion.Euler(R(-70, 70), R(0, 360), R(-180, 180));
            float s = R(0.32f, 0.58f);
            f.Card(p, q * Vector3.right * s, q * Vector3.up * s, n, tint, 0.5f, 0.8f);
        }

        for (int i = 0; i < 45; i++) // untaian bunga menggantung
        {
            Vector3 lobe = lobes[rng.Next(lobes.Count)];
            Vector3 p = lobe + new Vector3(R(-1.7f, 1.7f), R(-1.1f, -0.6f), R(-1.7f, 1.7f));
            int links = rng.Next(2, 6);
            Quaternion q = Quaternion.Euler(0, R(0, 180), 0);
            for (int k = 0; k < links; k++)
            {
                float s = 0.24f * (1f - k * 0.1f);
                f.Card(p - Vector3.up * (k * 0.3f), q * Vector3.right * s, Vector3.up * s,
                       Vector3.up, new Color(1f, 0.92f, 0.96f), 0.9f + k * 0.2f, 0.7f + k * 0.2f);
            }
        }

        wood = w.Build("Batang");
        bloom = f.Build("Tajuk");
    }

    void BuildTrees()
    {
        var bark = Surface(SakuraTextures.Bark());
        var leaves = new[]
        {
            Surface(SakuraTextures.BlossomCluster(seed + 1), 0.10f, 0.75f),
            Surface(SakuraTextures.BlossomCluster(seed + 2), 0.10f, 0.75f),
        };
        leaves[1].SetColor("_Color", new Color(1f, 0.90f, 0.95f));

        var woods = new Mesh[5];
        var blooms = new Mesh[5];
        for (int i = 0; i < 5; i++) BuildTreeVariant(out woods[i], out blooms[i]);

        var placed = new List<Vector3>();
        for (int i = 0; i < treeCount * 12 && placed.Count < treeCount; i++)
        {
            Vector3 p = RandomLandPoint(10f, 0.3f);
            if (Normal(p.x, p.z).y < 0.82f) continue;
            if (placed.Exists(q => Vector3.Distance(p, q) < 9f)) continue;
            placed.Add(p);

            int v = rng.Next(5);
            float scale = R(0.8f, 1.35f);
            var rot = Quaternion.Euler(0, R(0, 360), 0);
            var trunk = Spawn("Pohon Sakura", woods[v], bark);
            trunk.transform.localPosition = p;
            trunk.transform.localRotation = rot;
            trunk.transform.localScale = Vector3.one * scale;
            var crown = Spawn("Bunga", blooms[v], leaves[rng.Next(2)]);
            crown.transform.SetParent(trunk.transform, false);
            var col = trunk.AddComponent<CapsuleCollider>();
            col.radius = 0.55f; col.height = 5f; col.center = Vector3.up * 2.5f;
        }
    }

    // ---------------- Detail permukaan ----------------
    void BuildGrass()
    {
        var mat = Surface(SakuraTextures.GrassTuft(seed), 0.12f, 0.5f);
        const int chunks = 6;
        var data = new MeshData[chunks * chunks];
        for (int i = 0; i < data.Length; i++) data[i] = new MeshData();

        for (int i = 0; i < grassTufts; i++)
        {
            Vector3 p = RandomLandPoint(2f, -0.2f);
            if (Normal(p.x, p.z).y < 0.75f) continue;
            float s = R(0.22f, 0.48f);
            int cx = Mathf.Clamp((int)((p.x / size + 0.5f) * chunks), 0, chunks - 1);
            int cz = Mathf.Clamp((int)((p.z / size + 0.5f) * chunks), 0, chunks - 1);
            float a = R(0, 180);
            for (int k = 0; k < 2; k++)
            {
                Vector3 right = Quaternion.Euler(0, a + k * 90f, 0) * Vector3.right * s;
                data[cz * chunks + cx].Card(p + Vector3.up * s * 0.9f, right, Vector3.up * s, Vector3.up, Color.white, 0f, 1f);
            }
        }
        foreach (var d in data)
            if (d.Count > 0) Spawn("Rumput", d.Build("Rumput"), mat, false);
    }

    void BuildGroundPetals()
    {
        var mat = Surface(SakuraTextures.Petal(), 0f, 0.4f);
        var trees = new List<Vector3>();
        foreach (Transform t in root)
            if (t.name == "Pohon Sakura") trees.Add(t.localPosition);
        if (trees.Count == 0) return;

        var md = new MeshData();
        for (int i = 0; i < groundPetals; i++)
        {
            Vector3 center = trees[rng.Next(trees.Count)];
            Vector2 off = new Vector2(R(-1, 1), R(-1, 1)) * R(0f, 5.5f);
            float x = center.x + off.x, z = center.z + off.y;
            float y = Height(x, z);
            if (y < WaterLevel) y = WaterLevel; // kelopak mengapung di sungai
            Vector3 n = y <= WaterLevel ? Vector3.up : Normal(x, z);
            Quaternion q = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0, R(0, 360), 0);
            float s = R(0.07f, 0.13f);
            md.Card(new Vector3(x, y, z) + n * R(0.02f, 0.06f), q * Vector3.right * s, q * Vector3.forward * s, n, Color.white, 0f, 0f);
        }
        Spawn("Kelopak di Tanah", md.Build("Kelopak"), mat, false);
    }

    void BuildRocks()
    {
        var mat = Surface(SakuraTextures.Stone());
        var meshes = new Mesh[4];
        for (int m = 0; m < meshes.Length; m++)
        {
            var md = new MeshData();
            const int lat = 12, lon = 18;
            float off = R(0, 50);
            for (int y = 0; y <= lat; y++)
                for (int x = 0; x <= lon; x++)
                {
                    float theta = Mathf.PI * y / lat, phi = Mathf.PI * 2f * x / lon;
                    var d = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));
                    float bump = 0.7f + Mathf.PerlinNoise(d.x * 1.7f + off, d.z * 1.7f + d.y * 1.3f + off) * 0.6f;
                    var p = Vector3.Scale(d * bump, new Vector3(1f, 0.65f, 1f));
                    Color moss = Color.Lerp(new Color(0.78f, 0.74f, 0.72f), new Color(0.50f, 0.62f, 0.34f), Mathf.InverseLerp(0.4f, 0.9f, d.y));
                    moss.a = 0f;
                    md.Vertex(p, d, new Vector2((float)x / lon * 2f, (float)y / lat), moss);
                }
            for (int y = 0; y < lat; y++)
                for (int x = 0; x < lon; x++)
                {
                    int i = y * (lon + 1) + x;
                    md.Triangle(i, i + 1, i + lon + 1);
                    md.Triangle(i + 1, i + lon + 2, i + lon + 1);
                }
            meshes[m] = md.Build("Batu");
            meshes[m].RecalculateNormals();
        }

        for (int i = 0; i < rockCount; i++)
        {
            float x = R(-0.48f, 0.48f) * size;
            float z = i < rockCount * 2 / 3
                ? RiverCenter(x) + (R() < 0.5f ? -1f : 1f) * R(4f, 9f)
                : R(-0.48f, 0.48f) * size;
            var go = Spawn("Batu", meshes[rng.Next(meshes.Length)], mat);
            go.transform.localPosition = new Vector3(x, Height(x, z), z);
            go.transform.localRotation = Quaternion.Euler(R(-12, 12), R(0, 360), R(-12, 12));
            go.transform.localScale = Vector3.one * R(0.25f, 1.2f);
        }
    }

    void BuildFallingPetals()
    {
        var go = new GameObject("Kelopak Berguguran");
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(0, hillHeight + 4f, 0);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 20f;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = 20f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.18f);
        main.startRotation3D = true;
        main.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.maxParticles = 9000;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 420f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(size * 0.8f, 3f, size * 0.8f);

        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
        velocity.y = new ParticleSystem.MinMaxCurve(-1.3f, -0.6f);
        velocity.z = new ParticleSystem.MinMaxCurve(0.1f, 0.6f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.8f;
        noise.frequency = 0.25f;

        var spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.separateAxes = true;
        spin.x = new ParticleSystem.MinMaxCurve(-2f, 2f);
        spin.y = new ParticleSystem.MinMaxCurve(-2f, 2f);
        spin.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

        var quad = new MeshData();
        quad.Card(Vector3.zero, Vector3.right * 0.5f, Vector3.forward * 0.5f, Vector3.up, Color.white, 0f, 0f);
        var mesh = quad.Build("KartuKelopak");
        mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.alignment = ParticleSystemRenderSpace.World;
        r.mesh = mesh;
        r.enableGPUInstancing = false;
        r.sharedMaterial = Surface(SakuraTextures.Petal(), 0f, 0.8f);
        r.shadowCastingMode = ShadowCastingMode.Off;
        ps.Play();
    }

    // ---------------- Cahaya, langit, kamera ----------------
    void SetupAtmosphere()
    {
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) l.enabled = false;

        var sunGo = new GameObject("Matahari Sore");
        sunGo.transform.SetParent(root, false);
        sunGo.transform.rotation = Quaternion.Euler(sunAngle);
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.87f, 0.73f);
        sun.intensity = 1.45f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.8f;
        RenderSettings.sun = sun;

        var sky = Shader.Find("Skybox/Procedural");
        if (sky != null)
        {
            var m = new Material(sky);
            m.SetColor("_SkyTint", new Color(0.62f, 0.55f, 0.72f));
            m.SetColor("_GroundColor", new Color(0.55f, 0.45f, 0.48f));
            m.SetFloat("_AtmosphereThickness", 0.85f);
            m.SetFloat("_Exposure", 1.15f);
            m.SetFloat("_SunSize", 0.045f);
            RenderSettings.skybox = m;
        }

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.62f, 0.80f);
        RenderSettings.ambientEquatorColor = new Color(0.64f, 0.50f, 0.56f);
        RenderSettings.ambientGroundColor = new Color(0.25f, 0.24f, 0.18f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogDensity = fogDensity;
        DynamicGI.UpdateEnvironment();

        var volumeGo = new GameObject("Post Processing");
        volumeGo.transform.SetParent(root, false);
        var volume = volumeGo.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var tone = profile.Add<Tonemapping>(true);
        tone.mode.value = TonemappingMode.Neutral;
        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.value = 1.0f;
        bloom.intensity.value = 0.55f;
        bloom.scatter.value = 0.7f;
        var color = profile.Add<ColorAdjustments>(true);
        color.postExposure.value = 0.1f;
        color.contrast.value = 8f;
        color.saturation.value = 10f;
        var vignette = profile.Add<Vignette>(true);
        vignette.intensity.value = 0.22f;
        volume.sharedProfile = profile;

        Camera cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }
        float camX = -35f, camZ = RiverCenter(-35f) - 16f;
        cam.transform.position = new Vector3(camX, Mathf.Max(Height(camX, camZ), 0f) + 6f, camZ);
        cam.transform.LookAt(new Vector3(10f, 3f, RiverCenter(10f)));
        cam.fieldOfView = 60f;
        cam.farClipPlane = 600f;
        cam.allowHDR = true;
        var extra = cam.GetUniversalAdditionalCameraData();
        extra.renderPostProcessing = true;
        extra.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        if (cam.GetComponent<SakuraFlyCamera>() == null) cam.gameObject.AddComponent<SakuraFlyCamera>();
    }
}

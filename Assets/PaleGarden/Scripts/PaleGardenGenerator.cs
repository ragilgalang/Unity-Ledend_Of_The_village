using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Generator biome Pale Garden versi sendiri (URP).
public class PaleGardenGenerator : MonoBehaviour
{
    [Header("Dunia")]
    public int seed = 21;
    public float size = 180f;
    [Range(120, 320)] public int resolution = 240;
    public bool startAtNight = true;

    [Header("Kepadatan")]
    public int treeCount = 230;
    public int leavesPerTree = 420;
    public int grassTufts = 11000;
    public int flowerCount = 900;
    public int mushroomCount = 260;
    public int sentinelCount = 3;

    const float PondLevel = -0.45f;
    static readonly Vector2 Pond = new Vector2(-30f, 6f);
    const float ClearingRadius = 19f;

    System.Random rng;
    Transform root;
    Shader lit;
    Texture2D barkTex, groundTex;
    Material bark, resin, eyes;

    readonly List<Vector3> lightPos = new List<Vector3>();
    readonly List<Color> lightColor = new List<Color>();
    readonly List<float> lightRange = new List<float>();

    float R() => (float)rng.NextDouble();
    float R(float a, float b) => Mathf.Lerp(a, b, R());
    Vector3 InSphere()
    {
        Vector3 p;
        do p = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)); while (p.sqrMagnitude > 1f);
        return p;
    }

    void Start()
    {
        if (Application.isPlaying) Generate();
    }

    [ContextMenu("Generate Pale Garden")]
    public void Generate()
    {
        Clear();
        rng = new System.Random(seed);
        lit = Resources.Load<Shader>("PaleLit");
        var sky = Resources.Load<Shader>("PaleSky");
        var mist = Resources.Load<Shader>("PaleMist");
        var water = Resources.Load<Shader>("PaleWater");
        if (lit == null || sky == null || mist == null || water == null)
        {
            Debug.LogError("Shader PaleGarden tidak ditemukan di folder Resources.");
            return;
        }

        lightPos.Clear(); lightColor.Clear(); lightRange.Clear();
        root = new GameObject("Pale World").transform;
        root.SetParent(transform, false);

        barkTex = PaleTextures.Bark();
        groundTex = PaleTextures.Ground();
        bark = Mat(barkTex, 3.5f);
        resin = Mat(null, 0f, 0f, 1.6f);
        eyes = Mat(null, 0f, 0f, 4f);

        BuildGround();
        BuildPond(new Material(water));
        BuildGreatTree();   // lebih dulu agar lampunya masuk daftar 16 lampu
        BuildPath();
        BuildForest();
        BuildGrass();
        var cycle = root.gameObject.AddComponent<PaleCycle>();
        BuildFlowers(cycle);
        BuildMushrooms();
        BuildSentinels();
        BuildMist(mist);
        BuildMotes();
        SetupScene(cycle, sky);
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

    Material Mat(Texture2D tex, float bump = 0f, float wind = 0f, float emission = 0f, float translucency = 0f)
    {
        var m = new Material(lit);
        m.SetTexture("_BaseMap", tex != null ? tex : Texture2D.whiteTexture);
        m.SetFloat("_Bump", bump);
        m.SetFloat("_Wind", wind);
        m.SetFloat("_Emission", emission);
        m.SetFloat("_Translucency", translucency);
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

    void AddLight(Vector3 p, Color c, float range)
    {
        if (lightPos.Count >= 16) return;
        lightPos.Add(transform.position + p); lightColor.Add(c); lightRange.Add(range);
    }

    // ---------------- Lahan ----------------
    float PathX(float z) => Mathf.Sin(z * 0.07f) * 9f * Mathf.Clamp01((-z - 8f) / 20f);

    public float Height(float x, float z)
    {
        float o = seed * 5.17f;
        float h = (Mathf.PerlinNoise(x * 0.028f + o, z * 0.028f + o) - 0.3f) * 7f
                + (Mathf.PerlinNoise(x * 0.11f - o, z * 0.11f + o) - 0.5f) * 1.1f;
        h = Mathf.Max(h, 0.05f);
        float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) / (size * 0.5f);
        h += Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, edge)) * 9f;
        float center = Mathf.Sqrt(x * x + z * z);
        h = Mathf.Lerp(1.2f, h, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ClearingRadius * 0.6f, ClearingRadius * 1.5f, center)));
        float pond = Vector2.Distance(new Vector2(x, z), Pond);
        return Mathf.Lerp(-1.6f, h, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 14f, pond)));
    }

    Vector3 Normal(float x, float z)
    {
        const float e = 0.5f;
        return new Vector3(Height(x - e, z) - Height(x + e, z), 2f * e, Height(x, z - e) - Height(x, z + e)).normalized;
    }

    bool OnPath(float x, float z) => z < -ClearingRadius + 4f && Mathf.Abs(x - PathX(z)) < 2.4f;

    Vector3 RandomPoint(float spread = 0.48f)
    {
        float x = R(-spread, spread) * size, z = R(-spread, spread) * size;
        return new Vector3(x, Height(x, z), z);
    }

    void BuildGround()
    {
        var md = new PaleMesh();
        float step = size / resolution;
        for (int zi = 0; zi <= resolution; zi++)
            for (int xi = 0; xi <= resolution; xi++)
            {
                float x = -size / 2f + xi * step, z = -size / 2f + zi * step;
                float h = Height(x, z);
                Color moss = Color.Lerp(new Color(0.40f, 0.43f, 0.37f), new Color(0.72f, 0.75f, 0.68f),
                                        Mathf.InverseLerp(0.35f, 0.65f, Mathf.PerlinNoise(x * 0.09f, z * 0.09f)));
                Color soil = new Color(0.24f, 0.21f, 0.19f);
                Color col = Color.Lerp(soil, moss, Mathf.InverseLerp(0.3f, 0.55f, Mathf.PerlinNoise(x * 0.04f + 7f, z * 0.04f)));
                if (OnPath(x, z)) col = Color.Lerp(col, soil, 0.7f);
                col = Color.Lerp(col, soil * 0.7f, Mathf.InverseLerp(0f, -0.6f, h));
                col.a = 0f;
                md.Vertex(new Vector3(x, h, z), Normal(x, z), new Vector2(x / 7f, z / 7f), col);
            }
        int w = resolution + 1;
        for (int zi = 0; zi < resolution; zi++)
            for (int xi = 0; xi < resolution; xi++)
            {
                int i = zi * w + xi;
                md.Triangle(i, i + w, i + 1);
                md.Triangle(i + 1, i + w, i + w + 1);
            }
        var go = Spawn("Tanah Lumut", md.Build("Tanah"), Mat(groundTex, 2.5f));
        go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
    }

    void BuildPond(Material mat)
    {
        var md = new PaleMesh();
        const int sides = 48;
        var center = new Vector3(Pond.x, PondLevel, Pond.y);
        md.Vertex(center, Vector3.up, Vector2.zero, Color.white);
        for (int i = 0; i <= sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            md.Vertex(center + new Vector3(Mathf.Cos(a) * 14f, 0, Mathf.Sin(a) * 14f), Vector3.up, Vector2.zero, Color.white);
            if (i > 0) md.Triangle(0, i + 1, i);
        }
        Spawn("Kolam Cermin", md.Build("Kolam"), mat, null, false);
    }

    // ---------------- Pohon ----------------
    void Limb(PaleMesh md, Vector3 from, Vector3 to, float r0, float r1, int segments, float wobble, Color color)
    {
        Vector3 prev = from;
        float len = Vector3.Distance(from, to);
        for (int i = 1; i <= segments; i++)
        {
            float t = (float)i / segments;
            Vector3 p = Vector3.Lerp(from, to, t);
            if (i < segments) p += InSphere() * len * wobble;
            md.Tube(prev, p, Mathf.Lerp(r0, r1, (float)(i - 1) / segments), Mathf.Lerp(r0, r1, t), color);
            prev = p;
        }
    }

    void Canopy(PaleMesh leaves, PaleMesh moss, List<Vector3> lobes, int count, float spread, float cardSize, int strands)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 offset = InSphere();
            Vector3 p = lobes[rng.Next(lobes.Count)] + Vector3.Scale(offset, new Vector3(spread, spread * 0.45f, spread));
            float shade = Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(-1f, 1f, offset.y));
            Color tint = new Color(0.80f, 0.84f, 0.78f) * shade;
            Quaternion q = Quaternion.Euler(R(-65, 65), R(0, 360), R(-180, 180));
            float s = cardSize * R(0.7f, 1.2f);
            Vector3 n = (offset + Vector3.up * 0.8f).normalized;
            leaves.Card(p, q * Vector3.right * s, q * Vector3.up * s, n, tint, 0.35f, 0.55f);
        }
        for (int i = 0; i < strands; i++)
        {
            Vector3 p = lobes[rng.Next(lobes.Count)] + new Vector3(R(-spread, spread), R(-0.6f, -0.2f), R(-spread, spread)) * 0.85f;
            float len = R(0.5f, 1.8f);
            Vector3 right = Quaternion.Euler(0, R(0, 180), 0) * Vector3.right * R(0.25f, 0.5f);
            moss.Card(p - Vector3.up * len, right, Vector3.up * len, Vector3.up, new Color(0.74f, 0.78f, 0.72f), 1.2f, 0.1f);
        }
    }

    void TreeVariant(out Mesh wood, out Mesh leaves, out Mesh moss)
    {
        var w = new PaleMesh();
        var l = new PaleMesh();
        var m = new PaleMesh();
        Color pale = new Color(0.62f, 0.57f, 0.55f);
        float height = R(4.5f, 6.8f);
        var top = new Vector3(R(-0.8f, 0.8f), height, R(-0.8f, 0.8f));
        Limb(w, new Vector3(0, -0.4f, 0), top, 0.52f, 0.30f, 5, 0.07f, pale);
        Limb(w, new Vector3(R(-0.4f, 0.4f), 0, R(-0.4f, 0.4f)), top + InSphere() * 0.5f, 0.30f, 0.16f, 5, 0.09f, pale * 0.85f); // batang kembar melilit

        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f + R(-0.3f, 0.3f);
            var end = new Vector3(Mathf.Cos(a) * R(1f, 2f), -0.25f, Mathf.Sin(a) * R(1f, 2f));
            Limb(w, new Vector3(0, 0.6f, 0), end, 0.22f, 0.03f, 2, 0.06f, pale);
        }

        var lobes = new List<Vector3> { top + Vector3.up * 1.2f };
        int branches = rng.Next(4, 7);
        for (int i = 0; i < branches; i++)
        {
            float a = i * Mathf.PI * 2f / branches + R(-0.4f, 0.4f);
            Vector3 end = top + new Vector3(Mathf.Cos(a) * R(2f, 3.6f), R(-0.2f, 1.6f), Mathf.Sin(a) * R(2f, 3.6f));
            Limb(w, top - Vector3.up * R(0f, 1.2f), end, 0.22f, 0.05f, 4, 0.12f, pale);
            lobes.Add(end);
        }
        Canopy(l, m, lobes, leavesPerTree, 1.9f, 0.62f, 55);
        wood = w.Build("Batang"); leaves = l.Build("Daun"); moss = m.Build("LumutGantung");
    }

    void BuildForest()
    {
        var leafMat = Mat(PaleTextures.Leaves(seed), 0f, 0.09f, 0f, 0.7f);
        var mossMat = Mat(PaleTextures.Strands(seed + 1, true), 0f, 0.18f, 0f, 0.8f);
        var woods = new Mesh[6];
        var leaves = new Mesh[6];
        var moss = new Mesh[6];
        for (int i = 0; i < 6; i++) TreeVariant(out woods[i], out leaves[i], out moss[i]);

        // "wajah" pada sebagian batang: celah mata dan getah
        var face = new PaleMesh();
        face.Blob(new Vector3(-0.17f, 2.1f, 0.5f), new Vector3(0.09f, 0.05f, 0.05f), 0f, new Color(1f, 0.45f, 0.05f), 6, 8);
        face.Blob(new Vector3(0.17f, 2.1f, 0.5f), new Vector3(0.09f, 0.05f, 0.05f), 0f, new Color(1f, 0.45f, 0.05f), 6, 8);
        var faceMesh = face.Build("Mata");
        var drop = new PaleMesh();
        for (int i = 0; i < 7; i++)
            drop.Blob(new Vector3(R(-0.2f, 0.2f), R(0.8f, 1.8f), 0.47f), Vector3.one * R(0.05f, 0.12f), 0.3f, new Color(0.95f, 0.45f, 0.08f), 6, 8);
        var resinMesh = drop.Build("Getah");

        var placed = new List<Vector3>();
        for (int i = 0; i < treeCount * 15 && placed.Count < treeCount; i++)
        {
            Vector3 p = RandomPoint();
            if (p.y < 0f || new Vector2(p.x, p.z).magnitude < ClearingRadius + 3f || OnPath(p.x, p.z)) continue;
            if (Vector2.Distance(new Vector2(p.x, p.z), Pond) < 14f) continue;
            if (placed.Exists(q => Vector3.Distance(p, q) < 6.2f)) continue;
            placed.Add(p);

            int v = rng.Next(6);
            var trunk = Spawn("Pohon Pucat", woods[v], bark);
            trunk.transform.localPosition = p;
            trunk.transform.localRotation = Quaternion.Euler(0, R(0, 360), 0);
            trunk.transform.localScale = Vector3.one * R(0.8f, 1.3f);
            Spawn("Daun", leaves[v], leafMat, trunk.transform);
            Spawn("Lumut", moss[v], mossMat, trunk.transform, false);
            var col = trunk.AddComponent<CapsuleCollider>();
            col.radius = 0.55f; col.height = 6f; col.center = Vector3.up * 3f;
            if (R() < 0.12f) Spawn("Mata", faceMesh, eyes, trunk.transform, false);
            else if (R() < 0.15f) Spawn("Getah", resinMesh, resin, trunk.transform, false);
        }
    }

    void BuildGreatTree()
    {
        var w = new PaleMesh();
        var l = new PaleMesh();
        var m = new PaleMesh();
        var heart = new PaleMesh();
        Color pale = new Color(0.70f, 0.64f, 0.60f);
        var top = new Vector3(0, 12f, 0);

        // batang dari beberapa lilitan yang membiarkan rongga di depan untuk jantung
        for (int i = 0; i < 9; i++)
        {
            float a = -Mathf.PI / 2f + 0.55f + i * (Mathf.PI * 2f - 1.1f) / 8f;
            Vector3 from = new Vector3(Mathf.Cos(a) * 2.2f, 0f, Mathf.Sin(a) * 2.2f);
            Vector3 mid = new Vector3(Mathf.Cos(a + 0.5f) * 1.4f, 6f, Mathf.Sin(a + 0.5f) * 1.4f);
            Limb(w, from, mid, 0.85f, 0.6f, 6, 0.04f, pale * R(0.8f, 1.1f));
            Limb(w, mid, top + InSphere() * 0.6f, 0.6f, 0.4f, 4, 0.04f, pale);
            Vector3 rootEnd = from * R(2.6f, 4f); rootEnd.y = -0.5f;
            Limb(w, from + Vector3.up * 1.3f, rootEnd, 0.55f, 0.06f, 4, 0.07f, pale * 0.9f);
        }
        var lobes = new List<Vector3> { top + Vector3.up * 4f };
        for (int i = 0; i < 11; i++)
        {
            float a = i * Mathf.PI * 2f / 11f + R(-0.2f, 0.2f);
            Vector3 end = top + new Vector3(Mathf.Cos(a) * R(6f, 10f), R(-0.5f, 4f), Mathf.Sin(a) * R(6f, 10f));
            Limb(w, top - Vector3.up * R(0f, 3f), end, 0.6f, 0.08f, 6, 0.08f, pale);
            lobes.Add(end);
            lobes.Add(Vector3.Lerp(top, end, 0.55f) + Vector3.up * 1.5f);
        }
        Canopy(l, m, lobes, 3800, 3.4f, 0.9f, 520);

        heart.Blob(new Vector3(0, 3.2f, -0.2f), new Vector3(0.75f, 1f, 0.75f), 0.5f, new Color(1f, 0.42f, 0.06f), 18, 24);
        for (int i = 0; i < 14; i++)
        {
            Vector3 end = new Vector3(R(-1.6f, 1.6f), R(0.5f, 6.5f), R(-0.2f, 1.2f));
            Limb(heart, new Vector3(0, 3.2f, -0.2f), end, 0.08f, 0.02f, 3, 0.1f, new Color(0.95f, 0.35f, 0.05f));
        }

        var tree = new GameObject("Pohon Induk").transform;
        tree.SetParent(root, false);
        tree.localPosition = new Vector3(0, Height(0, 0), 0);
        Spawn("Batang", w.Build("BatangInduk"), bark, tree);
        Spawn("Daun", l.Build("DaunInduk"), Mat(PaleTextures.Leaves(seed + 9), 0f, 0.12f, 0f, 0.7f), tree);
        Spawn("Lumut", m.Build("LumutInduk"), Mat(PaleTextures.Strands(seed + 10, true), 0f, 0.25f, 0f, 0.8f), tree, false);
        Spawn("Jantung Getah", heart.Build("Jantung"), Mat(groundTex, 0f, 0f, 2.6f), tree, false);
        AddLight(tree.localPosition + new Vector3(0, 3.2f, -2f), new Color(1f, 0.45f, 0.12f), 18f);
    }

    void BuildPath()
    {
        var stone = new PaleMesh();
        var glow = new PaleMesh();
        var post = new PaleMesh();
        for (float z = -size * 0.45f; z < -ClearingRadius + 6f; z += 1.25f)
        {
            float x = PathX(z) + R(-0.5f, 0.5f);
            stone.Blob(new Vector3(x, Height(x, z), z), new Vector3(R(0.6f, 0.95f), 0.13f, R(0.45f, 0.65f)), 0.35f, new Color(0.55f, 0.57f, 0.55f));
        }
        for (int i = 0; i < 9; i++)
        {
            float z = -ClearingRadius - i * 7f;
            float x = PathX(z) + (i % 2 == 0 ? 2.6f : -2.6f);
            float y = Height(x, z);
            var b = new Vector3(x, y, z);
            post.Tube(b, b + Vector3.up * 1.7f, 0.14f, 0.09f, new Color(0.35f, 0.32f, 0.30f), 8);
            post.Blob(b + Vector3.up * 2.12f, new Vector3(0.3f, 0.1f, 0.3f), 0f, new Color(0.3f, 0.3f, 0.3f));
            glow.Blob(b + Vector3.up * 1.88f, new Vector3(0.17f, 0.2f, 0.17f), 0f, new Color(1f, 0.62f, 0.2f));
            AddLight(b + Vector3.up * 1.9f, new Color(1f, 0.55f, 0.18f), 7f);
        }
        // lingkaran batu tegak mengelilingi pohon induk
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI / 6f + Mathf.PI / 12f;
            float x = Mathf.Cos(a) * 15f, z = Mathf.Sin(a) * 15f;
            if (z < -12f && Mathf.Abs(x) < 5f) continue;
            float h = R(0.9f, 2.1f);
            stone.Blob(new Vector3(x, Height(x, z) + h * 0.7f, z), new Vector3(0.55f, h, 0.4f), 0.4f, new Color(0.50f, 0.54f, 0.50f));
        }
        Spawn("Jalan Batu", stone.Build("Batu"), Mat(groundTex, 3f));
        Spawn("Tiang Lentera", post.Build("Tiang"), bark);
        Spawn("Cahaya Lentera", glow.Build("Lentera"), Mat(null, 0f, 0f, 3f), null, false);
    }

    // ---------------- Detail ----------------
    void BuildGrass()
    {
        var mat = Mat(PaleTextures.Strands(seed + 2, false), 0f, 0.09f, 0f, 0.6f);
        const int chunks = 5;
        var data = new PaleMesh[chunks * chunks];
        for (int i = 0; i < data.Length; i++) data[i] = new PaleMesh();
        for (int i = 0; i < grassTufts; i++)
        {
            Vector3 p = RandomPoint(0.49f);
            if (p.y < -0.3f || OnPath(p.x, p.z)) continue;
            float s = R(0.2f, 0.5f);
            int cx = Mathf.Clamp((int)((p.x / size + 0.5f) * chunks), 0, chunks - 1);
            int cz = Mathf.Clamp((int)((p.z / size + 0.5f) * chunks), 0, chunks - 1);
            Color tint = new Color(0.68f, 0.72f, 0.64f) * R(0.75f, 1.15f);
            float a = R(0, 180);
            for (int k = 0; k < 2; k++)
            {
                Vector3 right = Quaternion.Euler(0, a + k * 90f, 0) * Vector3.right * s;
                data[cz * chunks + cx].Card(p + Vector3.up * s * 0.9f, right, Vector3.up * s, Vector3.up, tint, 0f, 1f);
            }
        }
        foreach (var d in data)
            if (d.Count > 0) Spawn("Rumput Pucat", d.Build("Rumput"), mat, null, false);
    }

    void BuildFlowers(PaleCycle cycle)
    {
        var stems = new PaleMesh();
        var open = new PaleMesh();
        var closed = new PaleMesh();
        Vector3 cluster = Vector3.zero;
        for (int i = 0; i < flowerCount; i++)
        {
            if (i % 9 == 0)
            {
                // sebagian rumpun di sekitar pohon induk
                if (i % 27 == 0)
                {
                    float a = R(0, 6.28f), r = R(6f, 14f);
                    cluster = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                }
                else cluster = RandomPoint(0.42f);
            }
            float x = cluster.x + R(-1.6f, 1.6f), z = cluster.z + R(-1.6f, 1.6f);
            float y = Height(x, z);
            if (y < -0.3f) continue;
            var p = new Vector3(x, y, z);
            float h = R(0.25f, 0.55f);
            var head = p + new Vector3(R(-0.06f, 0.06f), h, R(-0.06f, 0.06f));
            stems.Tube(p, head, 0.015f, 0.01f, new Color(0.40f, 0.43f, 0.36f), 4);
            Quaternion q = Quaternion.Euler(R(-20, 20), R(0, 360), R(-20, 20));
            float s = R(0.10f, 0.17f);
            open.Card(head, q * Vector3.right * s, q * Vector3.forward * s, Vector3.up, Color.white, 0f, 0f);
            closed.Blob(head, new Vector3(0.04f, 0.07f, 0.04f), 0f, new Color(0.62f, 0.62f, 0.60f), 5, 6);
        }
        Spawn("Batang Bunga", stems.Build("BatangBunga"), Mat(null), null, false);
        cycle.openFlowers = Spawn("Bunga Mata Mekar", open.Build("Mekar"), Mat(PaleTextures.Eyeblossom(), 0f, 0f, 2f), null, false);
        cycle.closedFlowers = Spawn("Bunga Mata Kuncup", closed.Build("Kuncup"), Mat(null), null, false);
    }

    void BuildMushrooms()
    {
        var md = new PaleMesh();
        for (int i = 0; i < mushroomCount; i++)
        {
            Vector3 p = RandomPoint(0.45f);
            if (p.y < -0.2f || OnPath(p.x, p.z)) continue;
            int n = rng.Next(2, 6);
            for (int k = 0; k < n; k++)
            {
                float x = p.x + R(-0.5f, 0.5f), z = p.z + R(-0.5f, 0.5f);
                var b = new Vector3(x, Height(x, z), z);
                float h = R(0.1f, 0.32f);
                md.Tube(b, b + Vector3.up * h, 0.035f, 0.025f, new Color(0.80f, 0.78f, 0.72f), 6);
                md.Blob(b + Vector3.up * h, new Vector3(h * 0.6f, h * 0.3f, h * 0.6f), 0.15f, new Color(0.86f, 0.84f, 0.80f), 6, 10);
            }
        }
        Spawn("Jamur Pucat", md.Build("Jamur"), Mat(null, 0f, 0f, 0.12f), null, false);
    }

    void BuildSentinels()
    {
        var w = new PaleMesh();
        var glow = new PaleMesh();
        Color wood = new Color(0.52f, 0.47f, 0.44f);
        for (int side = -1; side <= 1; side += 2)
        {
            Limb(w, new Vector3(side * 0.45f, 0, 0), new Vector3(side * 0.2f, 1.5f, 0), 0.11f, 0.17f, 3, 0.08f, wood);
            Limb(w, new Vector3(side * 0.3f, 2.55f, 0), new Vector3(side * 0.95f, 0.8f, 0.3f), 0.14f, 0.04f, 4, 0.1f, wood);
            // tanduk ranting
            Vector3 tip = new Vector3(side * 0.85f, 3.9f, -0.1f);
            Limb(w, new Vector3(side * 0.15f, 3.1f, 0), tip, 0.08f, 0.025f, 3, 0.08f, wood);
            Limb(w, new Vector3(side * 0.5f, 3.5f, 0), new Vector3(side * 0.45f, 4.1f, 0), 0.04f, 0.01f, 2, 0.05f, wood);
            glow.Blob(new Vector3(side * 0.09f, 3.02f, 0.25f), new Vector3(0.055f, 0.03f, 0.03f), 0f, new Color(1f, 0.5f, 0.05f), 6, 8);
        }
        Limb(w, new Vector3(0, 1.4f, 0), new Vector3(0, 2.6f, 0.05f), 0.22f, 0.34f, 3, 0.05f, wood);
        w.Blob(new Vector3(0, 3f, 0.03f), new Vector3(0.26f, 0.36f, 0.24f), 0.3f, wood);
        glow.Blob(new Vector3(0, 2.2f, 0.33f), new Vector3(0.09f, 0.16f, 0.05f), 0.4f, new Color(1f, 0.4f, 0.05f), 6, 8);

        var body = w.Build("Penjaga");
        var light = glow.Build("MataPenjaga");
        for (int i = 0; i < sentinelCount; i++)
        {
            float a = R(0, 6.28f), r = R(25f, 45f);
            var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            p.y = Height(p.x, p.z);
            var go = Spawn("Penjaga Akar", body, bark);
            go.transform.localPosition = p;
            go.transform.localRotation = Quaternion.LookRotation(new Vector3(-p.x, 0, -p.z).normalized);
            Spawn("Mata", light, eyes, go.transform, false);
            go.AddComponent<PaleSentinel>().garden = this;
        }
    }

    void BuildMist(Shader shader)
    {
        var md = new PaleMesh();
        for (int layer = 0; layer < 4; layer++)
        {
            float y = 0.25f + layer * 0.45f, half = size * 0.5f;
            int i = md.Count;
            md.Vertex(new Vector3(-half, y, -half), Vector3.up, Vector2.zero, Color.white);
            md.Vertex(new Vector3(half, y, -half), Vector3.up, Vector2.zero, Color.white);
            md.Vertex(new Vector3(half, y, half), Vector3.up, Vector2.zero, Color.white);
            md.Vertex(new Vector3(-half, y, half), Vector3.up, Vector2.zero, Color.white);
            md.Triangle(i, i + 2, i + 1);
            md.Triangle(i, i + 3, i + 2);
        }
        Spawn("Kabut Tanah", md.Build("Kabut"), new Material(shader), null, false);
    }

    void BuildMotes()
    {
        var go = new GameObject("Serpihan Pucat");
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(0, 5f, 0);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 16f;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = 16f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
        main.maxParticles = 6000;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 320f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(size * 0.7f, 9f, size * 0.7f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 0.3f;

        var mote = new PaleMesh();
        mote.Blob(Vector3.zero, Vector3.one * 0.5f, 0f, Color.white, 4, 6);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = mote.Build("Serpih");
        r.enableGPUInstancing = false;
        r.sharedMaterial = Mat(null, 0f, 0f, 0.9f);
        r.shadowCastingMode = ShadowCastingMode.Off;
        ps.Play();
    }

    // ---------------- Cahaya dan kamera ----------------
    void SetupScene(PaleCycle cycle, Shader sky)
    {
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) l.enabled = false;

        var sunGo = new GameObject("Matahari dan Bulan");
        sunGo.transform.SetParent(root, false);
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
        RenderSettings.sun = sun;
        RenderSettings.skybox = new Material(sky);

        var volumeGo = new GameObject("Post Processing");
        volumeGo.transform.SetParent(root, false);
        var volume = volumeGo.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.Add<Tonemapping>(true).mode.value = TonemappingMode.ACES;
        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.value = 0.9f;
        bloom.intensity.value = 1.2f;
        bloom.scatter.value = 0.72f;
        var grade = profile.Add<ColorAdjustments>(true);
        grade.postExposure.value = 0.35f;
        grade.contrast.value = 14f;
        grade.saturation.value = -8f;
        profile.Add<Vignette>(true).intensity.value = 0.33f;
        var grain = profile.Add<FilmGrain>(true);
        grain.intensity.value = 0.12f;
        volume.sharedProfile = profile;

        Camera cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }
        float z = -38f, x = PathX(z);
        cam.transform.position = transform.position + new Vector3(x, Height(x, z) + 2.2f, z);
        cam.transform.LookAt(transform.position + new Vector3(0, 5.5f, 0));
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.fieldOfView = 62f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 500f;
        cam.allowHDR = true;
        var extra = cam.GetUniversalAdditionalCameraData();
        extra.renderPostProcessing = true;
        extra.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

        foreach (var other in new[] { "SakuraFlyCamera", "OceanFlyCamera" })
        {
            var fly = cam.GetComponent(other) as MonoBehaviour;
            if (fly != null) fly.enabled = false;
        }
        if (cam.GetComponent<PaleFlyCamera>() == null) cam.gameObject.AddComponent<PaleFlyCamera>();

        cycle.sun = sun;
        cycle.night = startAtNight;
        cycle.lightPositions = lightPos.ToArray();
        cycle.lightColors = lightColor.ToArray();
        cycle.lightRanges = lightRange.ToArray();
        cycle.Apply(startAtNight ? 1f : 0f);
        DynamicGI.UpdateEnvironment();
    }
}

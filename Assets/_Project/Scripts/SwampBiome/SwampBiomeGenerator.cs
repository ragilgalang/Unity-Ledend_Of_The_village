using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Membangun biome rawa goblin secara prosedural: tanah berlumpur + genangan,
/// pohon raksasa dengan akar melilit, canopy gelap, batu berlumut, pakis,
/// jamur bercahaya, gubuk goblin, kabut, spora, dan pencahayaan dramatis.
/// Cara pakai: buat GameObject kosong, tambahkan skrip ini, tekan Play.
/// Bekerja di URP (disarankan) maupun Built-in (fallback ke Standard).
/// </summary>
public class SwampBiomeGenerator : MonoBehaviour
{
    [Header("Ukuran map")]
    public int seed = 11;
    public bool generateOnStart = true;
    [Tooltip("Panjang sisi map dalam meter. 70 = ukuran lama, 200 = sedang, 480 = sangat luas (~5.7x lebih luas).")]
    public float worldSize = 480f;
    [Tooltip("Ukuran minimal map saat runtime agar scene lama (200m) otomatis meluas.")]
    public float minExpandedWorldSize = 480f;
    [Tooltip("0 = otomatis mengikuti worldSize (maks 400).")]
    public int terrainResolution = 0;
    [Tooltip("Tinggi pegunungan/bukit di tepi map agar rawa terasa 'terkurung'.")]
    public float rimHeight = 9f;

    [Header("Jumlah objek (per area 70x70 m, otomatis dikali luas map)")]
    public int rockCount = 26;
    public int fernClusters = 90;
    public int smallMushrooms = 32;
    public int canopyLeaves = 210;
    public int extraTreesPer70 = 6;
    public int extraGlowMushroomsPer70 = 4;
    public float treeHeightStep = 3.5f;   // tinggi batang = step x 10 (default sekitar 35 m)
    public bool addTrunkColliders = true;

    [Header("Atmosfer")]
    public Color fogColor = new Color(0.12f, 0.24f, 0.20f);
    public float fogDensity = 0.026f;
    public Color mushroomColor = new Color(0.18f, 0.91f, 0.77f);
    public float mushroomEmission = 2.2f;

    [Header("Kamera")]
    public bool setupCamera = true;

    // x = posisi x, y = posisi z, z = radius genangan
    readonly List<Vector3> pools = new List<Vector3>();

    // faktor luas relatif terhadap map 70x70 m
    float AreaScale { get { return Mathf.Max(1f, worldSize / 70f); } }

    void BuildPools()
    {
        pools.Clear();
        pools.Add(new Vector3(0.5f, 3f, 5f));
        pools.Add(new Vector3(-6f, 5f, 3.2f));
        pools.Add(new Vector3(7f, 4.5f, 3f));
        pools.Add(new Vector3(-3f, -5f, 4f));
        pools.Add(new Vector3(5f, -6f, 3.5f));
        float a = AreaScale;
        int extra = Mathf.Min(Mathf.RoundToInt(6f * (a * a - 1f)), 120);
        float lim = worldSize * .44f;
        for (int i = 0, tries = 0; i < extra && tries < extra * 20; tries++)
        {
            float x = R(-lim, lim), z = R(-lim, lim);
            if (Mathf.Sqrt(x * x + z * z) < 14f) continue;   // jaga area tengah tetap seperti desain awal
            if (IsInsideSanctuary(x, z, 28f)) continue;      // jaga pelataran Kuil Relic Rawa tetap kering
            pools.Add(new Vector3(x, z, R(3f, 6.5f)));
            i++;
        }
    }

    Transform root;
    Material barkMat, mossBarkMat, groundMat, waterMat, rockMat, mossMat, fernMat, mushCapMat, mushStemMat, vineMat, hutMat;
    Mesh sphereMesh, cylinderMesh;

    void Start()
    {
        if (generateOnStart) Generate();
    }

    [ContextMenu("Generate")]
    public void Generate()
    {
        if (worldSize < minExpandedWorldSize)
            worldSize = minExpandedWorldSize;
        Clear();
        Random.InitState(seed);
        root = new GameObject("SwampBiome").transform;
        root.SetParent(transform, false);
        BuildPools();

        sphereMesh = PrimMesh(PrimitiveType.Sphere);
        cylinderMesh = PrimMesh(PrimitiveType.Cylinder);
        BuildMaterials();

        SetupLighting();
        BuildTerrainAndWater();

        BuildTree(new Vector3(-8.5f, 0, -1f), 2.0f, 1.0f);
        BuildTree(new Vector3(9f, 0, -2f), 2.1f, 2.3f);
        BuildTree(new Vector3(-3f, 0, -12f), 2.4f, 3.1f);
        BuildTree(new Vector3(4f, 0, -14f), 2.6f, 4.2f);
        BuildTree(new Vector3(-14f, 0, -9f), 2.1f, 5.5f);
        BuildTree(new Vector3(15f, 0, -10f), 2.2f, 6.1f);
        BuildForest();

        BuildArch(new[] { V(-7, .2f, 0), V(-5, 2.6f, -1.4f), V(-2.5f, 4, -3.5f), V(2, 3.4f, -4.5f), V(6.5f, 2.2f, -3.5f), V(8, .2f, -2) }, .6f);
        BuildArch(new[] { V(-7, .3f, 1.5f), V(-5.5f, 1.9f, 2.2f), V(-4, .9f, 1.8f), V(-2.8f, -.1f, 1) }, .4f);
        BuildArch(new[] { V(8, .3f, 0), V(6.8f, 2.1f, .4f), V(5.6f, 1.1f, 1.2f), V(4.6f, .1f, 1) }, .44f);

        BuildVines();
        BuildCanopy();
        BuildRocks();
        BuildFerns();
        BuildMushrooms();
        BuildGoblinHut();
        SwampRelicSanctuaryBuilder.BuildInSwamp(root, this);
        BuildParticles();
        SetupCamera();
    }

    [ContextMenu("Clear")]
    public void Clear()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
            DestroyObj(transform.GetChild(i).gameObject);
    }

    // ------------------------------------------------------------------ utilitas

    static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
    static float R(float a, float b) { return Random.Range(a, b); }
    static float SS(float a) { a = Mathf.Clamp01(a); return a * a * (3f - 2f * a); }

    static void DestroyObj(Object o)
    {
        if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
    }

    static Mesh PrimMesh(PrimitiveType t)
    {
        var g = GameObject.CreatePrimitive(t);
        var m = g.GetComponent<MeshFilter>().sharedMesh;
        DestroyObj(g);
        return m;
    }

    static bool IsInsideSanctuary(float x, float z, float radius)
    {
        float dx = x - SwampRelicSanctuaryBuilder.SanctuaryPosXZ.x;
        float dz = z - SwampRelicSanctuaryBuilder.SanctuaryPosXZ.y;
        return dx * dx + dz * dz < radius * radius;
    }

    public float Height(float x, float z)
    {
        float h = 0.35f + Mathf.Sin(x * .35f) * Mathf.Cos(z * .3f) * .25f
                + Mathf.Sin(x * .9f + z * .7f) * .1f + Mathf.Sin(x * 1.9f - z * 1.4f) * .04f;
        foreach (var p in pools)
        {
            float d = Mathf.Sqrt((x - p.x) * (x - p.x) + (z - p.y) * (z - p.y));
            h -= SS(1f - d / p.z);
        }
        float dist = Mathf.Sqrt(x * x + z * z);
        float edge = worldSize * .5f;
        // bukit lembut berskala besar (tengah tetap datar agar genangan terbentuk)
        h += (Mathf.PerlinNoise(x * .03f + 50f, z * .03f + 50f) - .5f) * 2.5f * SS(dist / (edge * .5f));
        // dinding bukit di tepi map
        h += rimHeight * SS((dist - edge * .55f) / (edge * .45f));

        // Ratakan teras kering untuk Kuil Suci Relic Rawa Purba di (95, -135)
        float sdx = x - SwampRelicSanctuaryBuilder.SanctuaryPosXZ.x;
        float sdz = z - SwampRelicSanctuaryBuilder.SanctuaryPosXZ.y;
        float sDist = Mathf.Sqrt(sdx * sdx + sdz * sdz);
        float flatR = SwampRelicSanctuaryBuilder.SanctuaryClearRadius;
        if (sDist < flatR + 12f)
        {
            float blend = 1f - SS((sDist - flatR) / 12f);
            h = Mathf.Lerp(h, SwampRelicSanctuaryBuilder.SanctuaryFloorY, blend);
        }
        return h;
    }

    // ------------------------------------------------------------------ material

    static Shader LitShader()
    {
        var s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        return s;
    }

    static void SetCol(Material m, Color c)
    {
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
    }

    static Material Mat(Color c, float smooth = 0.1f, Texture tex = null)
    {
        var m = new Material(LitShader());
        SetCol(m, c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
        if (tex != null)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
        }
        return m;
    }

    static void MakeTransparent(Material m, bool additive = false)
    {
        if (m.HasProperty("_Surface"))
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One
                                              : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
        }
        else if (m.HasProperty("_Mode"))
        {
            m.SetFloat("_Mode", 3f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_ALPHABLEND_ON");
        }
        m.renderQueue = 3000;
    }

    static void SetEmission(Material m, Color c)
    {
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.SetColor("_EmissionColor", c);
    }

    void BuildMaterials()
    {
        var bark = MakeBarkTexture();
        barkMat = Mat(new Color(.82f, .70f, .55f), .05f, bark);
        mossBarkMat = Mat(new Color(.64f, .75f, .44f), .05f, bark);
        groundMat = Mat(Color.white, .05f);
        waterMat = Mat(new Color(.30f, .48f, .19f, .88f), .95f);
        MakeTransparent(waterMat);
        SetEmission(waterMat, new Color(.03f, .07f, .02f));
        rockMat = Mat(new Color(.29f, .29f, .26f), .05f);
        mossMat = Mat(new Color(.35f, .48f, .17f), .05f);
        fernMat = Mat(new Color(.15f, .45f, .19f), .15f);
        if (fernMat.HasProperty("_Cull")) fernMat.SetFloat("_Cull", 0f);
        mushCapMat = Mat(new Color(.18f, .72f, .60f), .4f);
        SetEmission(mushCapMat, mushroomColor * mushroomEmission);
        mushStemMat = Mat(new Color(.81f, .86f, .75f), .2f);
        SetEmission(mushStemMat, new Color(.02f, .07f, .05f));
        vineMat = Mat(new Color(.36f, .50f, .25f), .05f);
        hutMat = Mat(new Color(.35f, .26f, .17f), .05f, bark);
    }

    Texture2D MakeBarkTexture()
    {
        const int S = 256;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, true);
        var px = new Color[S * S];
        var baseC = new Color(.42f, .32f, .21f);
        for (int i = 0; i < px.Length; i++) px[i] = baseC;
        for (int i = 0; i < 500; i++)
        {
            int x = Random.Range(0, S), y = Random.Range(0, S), len = Random.Range(50, 120);
            Color c = Random.value < .5f ? new Color(.08f, .05f, .03f) : new Color(.67f, .55f, .40f);
            float a = R(.15f, .5f);
            for (int k = 0; k < len; k++)
            {
                int xx = (x + k) % S;
                int yy = (((y + (int)(Mathf.Sin(k * .1f) * 3f)) % S) + S) % S;
                px[yy * S + xx] = Color.Lerp(px[yy * S + xx], c, a);
            }
        }
        t.SetPixels(px);
        t.wrapMode = TextureWrapMode.Repeat;
        t.Apply();
        return t;
    }

    static Texture2D MakeSoftTexture(int size = 128)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x / (size - 1f)) * 2f - 1f, dy = (y / (size - 1f)) * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                a *= a;
                t.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        t.wrapMode = TextureWrapMode.Clamp;
        t.Apply();
        return t;
    }

    GameObject Obj(string name, Mesh mesh, Material mat, Transform parent = null, bool shadows = true)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent != null ? parent : root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = true;
        return go;
    }

    // ------------------------------------------------------------------ cahaya & atmosfer

    void SetupLighting()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogDensity = fogDensity;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.28f, .43f, .38f);
        RenderSettings.ambientEquatorColor = new Color(.18f, .30f, .27f);
        RenderSettings.ambientGroundColor = new Color(.10f, .08f, .05f);

        var moon = new GameObject("Moonlight").AddComponent<Light>();
        moon.transform.SetParent(root, false);
        moon.type = LightType.Directional;
        moon.color = new Color(.66f, .85f, .91f);
        moon.intensity = 1.5f;
        moon.shadows = LightShadows.Soft;
        moon.transform.rotation = Quaternion.Euler(66f, 50f, 0f);

        var rimPos = new[] { V(-6, 3, 3), V(7, 3, 2), V(-6, 11, 3), V(7, 11, 2), V(-6, 19, 2), V(7, 19, 1) };
        for (int i = 0; i < rimPos.Length; i++)
        {
            var l = new GameObject("RimLight" + i).AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.position = rimPos[i];
            l.type = LightType.Point;
            l.color = new Color(.37f, .91f, .80f);
            l.intensity = i < 2 ? 3.8f : 3f;
            l.range = i < 2 ? 18f : 26f;
        }
    }

    void SetupCamera()
    {
        var cam = Camera.main;
        if (!setupCamera || cam == null) return;
        cam.fieldOfView = 70f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = fogColor * 0.8f;
        cam.transform.position = new Vector3(3.4f, 3f, 16.6f);
        cam.transform.LookAt(new Vector3(0f, 8f, 0f));
    }

    // ------------------------------------------------------------------ tanah & air

    void BuildTerrainAndWater()
    {
        int res = terrainResolution > 0 ? terrainResolution : Mathf.Clamp(Mathf.RoundToInt(worldSize * 2.2f), 160, 400);
        int n = res + 1;
        var verts = new Vector3[n * n];
        var uvs = new Vector2[n * n];
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float x = (i / (float)res - .5f) * worldSize;
                float z = (j / (float)res - .5f) * worldSize;
                verts[j * n + i] = new Vector3(x, Height(x, z), z);
                uvs[j * n + i] = new Vector2(i / (float)res, j / (float)res);
            }
        var tris = new int[res * res * 6];
        int t = 0;
        for (int j = 0; j < res; j++)
            for (int i = 0; i < res; i++)
            {
                int a = j * n + i, b = a + n, c = a + 1, d = b + 1;
                tris[t++] = a; tris[t++] = b; tris[t++] = c;
                tris[t++] = c; tris[t++] = b; tris[t++] = d;
            }
        var mesh = new Mesh { name = "SwampTerrain", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris;
        mesh.RecalculateNormals(); mesh.RecalculateBounds();

        groundMat.mainTexture = MakeGroundTexture();
        if (groundMat.HasProperty("_BaseMap")) groundMat.SetTexture("_BaseMap", groundMat.mainTexture);
        var g = Obj("Ground", mesh, groundMat);
        g.AddComponent<MeshCollider>().sharedMesh = mesh;

        var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
        DestroyObj(water.GetComponent<Collider>());
        water.name = "SwampWater";
        water.transform.SetParent(root, false);
        water.transform.position = Vector3.zero;
        water.transform.localScale = Vector3.one * (worldSize / 10f);
        var mr = water.GetComponent<MeshRenderer>();
        mr.sharedMaterial = waterMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    Texture2D MakeGroundTexture()
    {
        int S = worldSize > 120f ? 1024 : 512;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, true);
        var px = new Color[S * S];
        Color mud = new Color(.23f, .17f, .11f), wet = new Color(.14f, .17f, .10f), moss = new Color(.24f, .35f, .17f);
        for (int j = 0; j < S; j++)
            for (int i = 0; i < S; i++)
            {
                float x = (i / (float)S - .5f) * worldSize;
                float z = (j / (float)S - .5f) * worldSize;
                float h = Height(x, z);
                float n = Mathf.PerlinNoise(x * .15f + 100f, z * .15f + 100f);
                float n2 = Mathf.PerlinNoise(x * 1.2f, z * 1.2f);
                Color c = Color.Lerp(mud, moss, Mathf.SmoothStep(.45f, .65f, n));
                c = Color.Lerp(wet, c, SS((h - .0f) / .25f));
                c *= .88f + .24f * n2;
                c.a = 1f;
                px[j * S + i] = c;
            }
        tex.SetPixels(px);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply();
        return tex;
    }

    // ------------------------------------------------------------------ tube (batang, akar, sulur)

    static Vector3 CR(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    static List<Vector3> Spline(Vector3[] c, int per)
    {
        var l = new List<Vector3>();
        for (int i = 0; i < c.Length - 1; i++)
        {
            var p0 = c[Mathf.Max(i - 1, 0)]; var p1 = c[i]; var p2 = c[i + 1]; var p3 = c[Mathf.Min(i + 2, c.Length - 1)];
            for (int s = 0; s < per; s++) l.Add(CR(p0, p1, p2, p3, s / (float)per));
        }
        l.Add(c[c.Length - 1]);
        return l;
    }

    static Mesh Tube(List<Vector3> path, float radius, int radial, System.Func<float, float, float> scale)
    {
        int n = path.Count, rv = radial + 1;
        var verts = new Vector3[n * rv];
        var uvs = new Vector2[verts.Length];
        var acc = new float[n];
        for (int i = 1; i < n; i++) acc[i] = acc[i - 1] + Vector3.Distance(path[i], path[i - 1]);
        Vector3 prevN = Vector3.zero;
        for (int i = 0; i < n; i++)
        {
            Vector3 tg = (path[Mathf.Min(i + 1, n - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
            Vector3 nrm;
            if (i == 0)
            {
                nrm = Vector3.Cross(tg, Vector3.up);
                if (nrm.sqrMagnitude < 0.01f) nrm = Vector3.Cross(tg, Vector3.right);
            }
            else nrm = prevN - tg * Vector3.Dot(prevN, tg);
            nrm.Normalize(); prevN = nrm;
            Vector3 bin = Vector3.Cross(tg, nrm);
            float tn = i / (float)(n - 1);
            for (int j = 0; j <= radial; j++)
            {
                float u = j / (float)radial, ang = u * Mathf.PI * 2f;
                Vector3 dir = nrm * Mathf.Cos(ang) + bin * Mathf.Sin(ang);
                verts[i * rv + j] = path[i] + dir * (radius * scale(tn, u));
                uvs[i * rv + j] = new Vector2(acc[i] / 4f, u * 3f);
            }
        }
        var tris = new List<int>();
        for (int i = 0; i < n - 1; i++)
            for (int j = 0; j < radial; j++)
            {
                int a = i * rv + j, b = a + rv;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
            }
        var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.vertices = verts; m.uv = uvs; m.triangles = tris.ToArray();
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    void BuildTree(Vector3 basePos, float r, float sd)
    {
        float by = Height(basePos.x, basePos.z);
        var holder = new GameObject("Swamp_Willow_Tree").transform;
        holder.SetParent(root, false);

        var ctrl = new Vector3[11];
        for (int i = 0; i <= 10; i++)
            ctrl[i] = new Vector3(basePos.x + Mathf.Sin(i * .9f + sd) * 1.1f, by + i * treeHeightStep - 1f, basePos.z + Mathf.Cos(i * 1.1f + sd) * 1.1f);
        var trunk = Tube(Spline(ctrl, 12), r, 20, (t, u) =>
            (1.45f - .55f * Mathf.Pow(t, .7f)) *
            (1f + .2f * Mathf.Sin(u * 6.28f * 5f + sd) + .1f * Mathf.Sin(t * 28f + sd) + .12f * Mathf.Sin(u * 6.28f * 2f + t * 8f)));
        var tr = Obj("Trunk", trunk, barkMat, holder);
        if (addTrunkColliders) tr.AddComponent<MeshCollider>().sharedMesh = trunk;

        float bx0 = basePos.x + Mathf.Sin(sd) * 1.1f, bz0 = basePos.z + Mathf.Cos(sd) * 1.1f;
        for (int k = 0; k < 10; k++)
        {
            float a = k / 10f * 6.28f + R(-.3f, .3f), len = R(5f, 9.5f), rr = R(.7f, 1.15f);
            var p = new Vector3[6];
            for (int i = 0; i <= 5; i++)
            {
                float t = i / 5f, d = t * len + r * .7f, w = Mathf.Sin(t * 5f + k) * .5f;
                float x = bx0 + Mathf.Cos(a) * d + Mathf.Cos(a + 1.57f) * w;
                float z = bz0 + Mathf.Sin(a) * d + Mathf.Sin(a + 1.57f) * w;
                float y = Mathf.Max(Height(x, z) - .25f, by + 2.4f * (1 - t) * (1 - t) * (1 - t * .2f) + .15f * Mathf.Sin(t * 9f + k) - .1f);
                p[i] = new Vector3(x, y, z);
            }
            var rm = Tube(Spline(p, 8), rr, 12, (t, u) => 1f - .82f * t);
            Obj("Root", rm, k % 2 == 0 ? mossBarkMat : barkMat, holder);
        }
    }

    void BuildForest()
    {
        float a = AreaScale;
        int n = Mathf.Min(Mathf.RoundToInt(extraTreesPer70 * (a * a - 1f)), 110);
        float lim = worldSize * .45f;
        int made = 0, tries = 0;
        while (made < n && tries < n * 25)
        {
            tries++;
            float x = R(-lim, lim), z = R(-lim, lim);
            if (Mathf.Sqrt(x * x + z * z) < 22f) continue;       // pusat dibiarkan lapang
            if (IsInsideSanctuary(x, z, 26f)) continue;          // jangan tumbuh di dalam Kuil Relic Rawa
            if (Height(x, z) < .15f) continue;                   // jangan tumbuh di air
            BuildTree(new Vector3(x, 0, z), R(1.8f, 2.8f), R(0f, 20f));
            made++;
        }
    }

    void BuildArch(Vector3[] pts, float r)
    {
        var m = Tube(Spline(pts, 12), r, 12, (t, u) => .55f + .45f * Mathf.Sin(t * 3.14f));
        Obj("ArchRoot", m, mossBarkMat);
    }

    void BuildVines()
    {
        int vineCount = Mathf.Min(Mathf.RoundToInt(22f * AreaScale * AreaScale), 340);
        float vl = Mathf.Max(11f, worldSize * .40f);
        for (int i = 0; i < vineCount; i++)
        {
            float x = R(-vl, vl), z = R(-vl, vl), top = R(19f, 22f), bot = R(6f, 14f);
            if (IsInsideSanctuary(x, z, 20f)) continue;
            var c = new[] { V(x, top, z), V(x + R(-.4f, .4f), (top + bot) / 2f, z + R(-.4f, .4f)), V(x + R(-.5f, .5f), bot, z) };
            Obj("Vine", Tube(Spline(c, 8), .1f, 5, (t, u) => 1f - .5f * t), vineMat, null, false);
        }
    }

    // ------------------------------------------------------------------ canopy

    void BuildCanopy()
    {
        var mats = new[]
        {
            Mat(new Color(.07f, .16f, .09f), .05f),
            Mat(new Color(.09f, .20f, .11f), .05f),
            Mat(new Color(.06f, .13f, .10f), .05f)
        };
        var groups = new List<CombineInstance>[3];
        for (int g = 0; g < 3; g++) groups[g] = new List<CombineInstance>();
        int leafCount = Mathf.Min(Mathf.RoundToInt(canopyLeaves * Mathf.Pow(AreaScale, 1.6f)), 1800);
        float cl = Mathf.Max(28f, worldSize * .44f);
        for (int i = 0; i < leafCount; i++)
        {
            float x = R(-cl, cl), z = R(-cl, cl);
            if (IsInsideSanctuary(x, z, 20f)) continue;
            var pos = new Vector3(x, R(19f, 25f) + Mathf.Sin(x * .3f) * .8f, z);
            float sx = R(3f, 6f);
            var scale = new Vector3(sx, R(1f, 2f), sx * R(.8f, 1.2f)) * 2f;
            var rot = Quaternion.Euler(R(-17f, 17f), R(0f, 360f), R(-17f, 17f));
            groups[i % 3].Add(new CombineInstance { mesh = sphereMesh, transform = Matrix4x4.TRS(pos, rot, scale) });
        }
        for (int g = 0; g < 3; g++)
        {
            var m = new Mesh { name = "Canopy" + g, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.CombineMeshes(groups[g].ToArray(), true, true);
            Obj("Canopy" + g, m, mats[g]);
        }
    }

    // ------------------------------------------------------------------ batu

    void BuildRocks()
    {
        int rc = Mathf.Min(Mathf.RoundToInt(rockCount * AreaScale * AreaScale), 360);
        float rl = Mathf.Max(14f, worldSize * .43f);
        for (int i = 0; i < rc + 4; i++)
        {
            float x, z, r;
            if (i < rc) { x = R(-rl, rl); z = R(-rl, rl); r = R(.4f, 1.5f); if (IsInsideSanctuary(x, z, 22f)) continue; }
            else
            {
                var fixedPos = new[] { new Vector3(-2.2f, 1.6f, 1.1f), new Vector3(2.4f, .8f, .8f), new Vector3(-5f, -.5f, 1.4f), new Vector3(6f, 1f, 1.1f) };
                var f = fixedPos[i - rc]; x = f.x; z = f.y; r = f.z;
            }
            var m = Instantiate(sphereMesh);
            var v = m.vertices;
            for (int k = 0; k < v.Length; k++)
            {
                var p = v[k] * 2f;
                float nz = 1f + .28f * Mathf.Sin(p.x * 3.1f + r) * Mathf.Cos(p.z * 2.7f) + .12f * Mathf.Sin(p.y * 5f);
                v[k] = p * nz * .5f;
            }
            m.vertices = v; m.RecalculateNormals(); m.RecalculateBounds();
            var go = Obj("Rock", m, rockMat);
            go.transform.position = new Vector3(x, Height(x, z) + r * .15f, z);
            go.transform.rotation = Quaternion.Euler(0, R(0, 360f), 0);
            go.transform.localScale = new Vector3(r * 2f, r * 1.4f, r * 2f);
            go.AddComponent<MeshCollider>().sharedMesh = m;

            var moss = Obj("Moss", sphereMesh, mossMat, go.transform);
            moss.transform.localPosition = new Vector3(0, .24f, 0);
            moss.transform.localScale = new Vector3(.85f, .32f, .85f);
        }
    }

    // ------------------------------------------------------------------ pakis

    void BuildFerns()
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        int placed = 0, tries = 0;
        int fc = Mathf.Min(Mathf.RoundToInt(fernClusters * AreaScale * AreaScale), 1400);
        float fl = Mathf.Max(14f, worldSize * .43f);
        while (placed < fc && tries < fc * 12)
        {
            tries++;
            float x = R(-fl, fl), z = R(-fl, fl), y = Height(x, z);
            if (y < .1f || IsInsideSanctuary(x, z, 19f)) continue;
            placed++;
            int k = Random.Range(6, 10);
            for (int i = 0; i < k; i++)
                AddFrond(verts, tris, new Vector3(x, y - .05f, z), R(0f, 6.28f), R(.7f, 1.5f), R(.5f, 1.3f), R(.12f, .2f));
        }
        int cnt = verts.Count;
        var vAll = new List<Vector3>(verts);
        vAll.AddRange(verts);                           // salinan untuk sisi belakang
        var tAll = new List<int>(tris);
        for (int i = 0; i < tris.Count; i += 3)         // winding dibalik
        {
            tAll.Add(tris[i] + cnt); tAll.Add(tris[i + 2] + cnt); tAll.Add(tris[i + 1] + cnt);
        }
        var m = new Mesh { name = "Ferns", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(vAll); m.SetTriangles(tAll, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        Obj("Ferns", m, fernMat);
    }

    static void AddFrond(List<Vector3> v, List<int> tr, Vector3 c, float yaw, float len, float h, float wd)
    {
        const int n = 7;
        float dx = Mathf.Cos(yaw), dz = Mathf.Sin(yaw), px = -dz, pz = dx;
        int start = v.Count;
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n, d = len * t;
            float y = c.y + h * t * (1.6f - 1.3f * t);
            float w = wd * Mathf.Sin(Mathf.PI * Mathf.Pow(t, .75f)) * (1f - .2f * t) + .01f;
            v.Add(new Vector3(c.x + dx * d - px * w, y, c.z + dz * d - pz * w));
            v.Add(new Vector3(c.x + dx * d + px * w, y, c.z + dz * d + pz * w));
        }
        for (int i = 0; i < n; i++)
        {
            int a = start + i * 2;
            tr.Add(a); tr.Add(a + 1); tr.Add(a + 2);
            tr.Add(a + 1); tr.Add(a + 3); tr.Add(a + 2);
        }
    }

    // ------------------------------------------------------------------ jamur

    void BuildMushrooms()
    {
        MakeMushroom(-2.2f, -1.2f, 2.3f, true);
        MakeMushroom(3.2f, -2.2f, 1.7f, true);
        MakeMushroom(-4.5f, 2.5f, 1.3f, true);
        MakeMushroom(5f, 2.5f, 1.1f, true);
        MakeMushroom(-.5f, -3.5f, 1f, true);
        float a = AreaScale, ml = Mathf.Max(13f, worldSize * .43f);
        int sm = Mathf.Min(Mathf.RoundToInt(smallMushrooms * a * a), 420);
        for (int i = 0; i < sm; i++)
        {
            float x = R(-ml, ml), z = R(-ml, ml);
            if (Height(x, z) < .05f) continue;
            MakeMushroom(x, z, R(.3f, .8f), false);
        }
        // jamur raksasa bercahaya tambahan di seluruh map sebagai "penunjuk" arah
        int glow = Mathf.Min(Mathf.RoundToInt(extraGlowMushroomsPer70 * (a * a - 1f)), 48);
        for (int i = 0, tries = 0; i < glow && tries < glow * 20; tries++)
        {
            float x = R(-ml, ml), z = R(-ml, ml);
            if (Mathf.Sqrt(x * x + z * z) < 16f || Height(x, z) < .1f) continue;
            MakeMushroom(x, z, R(1.2f, 2.4f), true);
            i++;
        }
    }

    void MakeMushroom(float x, float z, float sz, bool withLight)
    {
        var g = new GameObject("Mushroom").transform;
        g.SetParent(root, false);
        g.position = new Vector3(x, Height(x, z), z);
        g.rotation = Quaternion.Euler(R(-5f, 5f), R(0f, 360f), R(-5f, 5f));

        var stem = Obj("Stem", cylinderMesh, mushStemMat, g);
        stem.transform.localPosition = new Vector3(0, .45f * sz, 0);
        stem.transform.localScale = new Vector3(.2f * sz, .45f * sz, .2f * sz);

        var cap = Obj("Cap", sphereMesh, mushCapMat, g);
        cap.transform.localPosition = new Vector3(0, .88f * sz, 0);
        cap.transform.localScale = new Vector3(1.2f * sz, .7f * sz, 1.2f * sz);

        if (withLight)
        {
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(g, false);
            l.transform.localPosition = new Vector3(0, 1.1f * sz, 0);
            l.type = LightType.Point;
            l.color = mushroomColor;
            l.intensity = 2.5f;
            l.range = 11f * Mathf.Min(sz, 1.6f);
            l.gameObject.AddComponent<LightFlicker>();
        }
    }

    // ------------------------------------------------------------------ gubuk goblin

    static Mesh ConeMesh(float r, float h, int seg)
    {
        var v = new List<Vector3> { new Vector3(0, h, 0) };
        for (int i = 0; i < seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            v.Add(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
        }
        var t = new List<int>();
        for (int i = 0; i < seg; i++)
        {
            int a = 1 + i, b = 1 + (i + 1) % seg;
            t.Add(0); t.Add(b); t.Add(a);
        }
        var m = new Mesh();
        m.SetVertices(v); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    void BuildGoblinHut()
    {
        var h = new GameObject("GoblinHut").transform;
        h.SetParent(root, false);
        h.position = new Vector3(5.5f, Height(5.5f, -8f), -8f);
        h.rotation = Quaternion.Euler(0, -30f, 0);

        var body = Obj("Body", cylinderMesh, hutMat, h);
        body.transform.localPosition = new Vector3(0, .7f, 0);
        body.transform.localScale = new Vector3(2.4f, .7f, 2.4f);

        var roof = Obj("Roof", ConeMesh(1.9f, 1.6f, 10), Mat(new Color(.25f, .33f, .15f), .05f), h);
        roof.transform.localPosition = new Vector3(0, 1.4f, 0);

        var doorMat = Mat(new Color(1f, .63f, .25f), .1f);
        SetEmission(doorMat, new Color(1f, .55f, .15f) * 2f);
        var door = GameObject.CreatePrimitive(PrimitiveType.Quad);
        DestroyObj(door.GetComponent<Collider>());
        door.transform.SetParent(h, false);
        door.transform.localPosition = new Vector3(0, .5f, 1.22f);
        door.transform.localScale = new Vector3(.5f, .8f, 1f);
        door.GetComponent<MeshRenderer>().sharedMaterial = doorMat;

        var fx = 4.3f; var fz = -6.8f;
        var pole = Obj("Pole", cylinderMesh, hutMat);
        pole.transform.position = new Vector3(fx, Height(fx, fz) + .8f, fz);
        pole.transform.localScale = new Vector3(.12f, .8f, .12f);

        var fire = new GameObject("Campfire").AddComponent<Light>();
        fire.transform.SetParent(root, false);
        fire.transform.position = new Vector3(fx, Height(fx, fz) + 1f, fz);
        fire.type = LightType.Point;
        fire.color = new Color(1f, .54f, .16f);
        fire.intensity = 3f;
        fire.range = 12f;
        fire.gameObject.AddComponent<LightFlicker>().amplitude = 0.2f;
    }

    // ------------------------------------------------------------------ partikel

    Material ParticleMat(Texture2D tex, bool additive)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Particles/Standard Unlit");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        var m = new Material(sh);
        m.mainTexture = tex;
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        MakeTransparent(m, additive);
        return m;
    }

    void BuildParticles()
    {
        var soft = MakeSoftTexture();

        // kabut tanah
        var fog = new GameObject("GroundFog");
        fog.transform.SetParent(root, false);
        fog.transform.position = new Vector3(0, 1f, -2f);
        var ps = fog.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.prewarm = true;
        main.startLifetime = 18f; main.startSpeed = .15f;
        main.startSize = new ParticleSystem.MinMaxCurve(7f, 14f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.startColor = new Color(.65f, .78f, .72f, .12f);
        float A2 = AreaScale * AreaScale;
        main.maxParticles = Mathf.Min(Mathf.RoundToInt(120f * A2), 1200);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = Mathf.Min(7f * A2, 70f);
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(Mathf.Max(36f, worldSize * .8f), 1.2f, Mathf.Max(30f, worldSize * .8f));
        var col = ps.colorOverLifetime; col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                     new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .25f), new GradientAlphaKey(1, .75f), new GradientAlphaKey(0, 1) });
        col.color = grad;
        fog.GetComponent<ParticleSystemRenderer>().sharedMaterial = ParticleMat(soft, false);
        ps.Play();

        // spora / kunang-kunang
        var sp = new GameObject("Spores");
        sp.transform.SetParent(root, false);
        sp.transform.position = new Vector3(0, 3f, -2f);
        var ps2 = sp.AddComponent<ParticleSystem>();
        ps2.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m2 = ps2.main;
        m2.loop = true; m2.prewarm = true;
        m2.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
        m2.startSpeed = .15f;
        m2.startSize = new ParticleSystem.MinMaxCurve(.12f, .3f);
        m2.startColor = new Color(.6f, 1f, .85f, .9f);
        m2.maxParticles = Mathf.Min(Mathf.RoundToInt(350f * A2), 2800);
        m2.simulationSpace = ParticleSystemSimulationSpace.World;
        var e2 = ps2.emission; e2.rateOverTime = Mathf.Min(30f * A2, 220f);
        var s2 = ps2.shape; s2.shapeType = ParticleSystemShapeType.Box;
        s2.scale = new Vector3(Mathf.Max(28f, worldSize * .7f), 8f, Mathf.Max(22f, worldSize * .7f));
        var vel = ps2.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
        vel.y = new ParticleSystem.MinMaxCurve(0.1f, 0.35f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
        var noise = ps2.noise; noise.enabled = true; noise.strength = .4f; noise.frequency = .3f;
        sp.GetComponent<ParticleSystemRenderer>().sharedMaterial = ParticleMat(soft, true);
        ps2.Play();
    }
}

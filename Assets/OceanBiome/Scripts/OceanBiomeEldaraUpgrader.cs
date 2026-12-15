using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Random = System.Random;

/// <summary>
/// Integrasi penuh seluruh konten OceanBiome-Unity.zip ke Bioma Ocean di SampleScene:
/// - Permukaan laut bergelombang Gerstner 4-lapis (OceanSurface.shader) dari atas maupun bawah air.
/// - Sinar matahari bawah air / God Rays (OceanRays.shader).
/// - Terumbu karang 4 jenis (Karang Bercabang, Karang Otak, Karang Tabung, Karang Kipas), Hutan Kelp,
///   6.000 helai Lamun (Seagrass), 240 Batu laut, &amp; 420 Tanaman Pendar bioluminesen di laut dalam (OceanLit.shader).
/// - Bangkai Kapal tenggelam (-315, 45) &amp; Reruntuhan Samudra Prismarin bercahaya (-455, -25).
/// - Fauna berenang (OceanSwimmer): 14 kawanan ikan tropis, 6 penyu laut, 3 paus raksasa, &amp; 36 ubur-ubur pendar.
/// - Partikel gelembung dasar laut &amp; plankton melayang + atmosfer kabut bawah air otomatis saat menyelam!
/// </summary>
public class OceanBiomeEldaraUpgrader : MonoBehaviour
{
    public const string RootName = "--- OCEAN BIOME HD (OCEANBIOME-UNITY) ---";
    public static readonly Vector2 ShipwreckPosXZ = new Vector2(-315f, 45f);
    public static readonly Vector2 RuinsPosXZ     = new Vector2(-455f, -25f);

    private static OceanBiomeEldaraUpgrader instance;

    private Random rng;
    private Transform root;
    private Shader litShader;
    private Texture2D sandTex, grainTex;
    private float seaLevel;

    // Batas wilayah Samudra Barat di SampleScene
    private const float MinX = -860f, MaxX = -205f;
    private const float MinZ = -460f, MaxZ = 440f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureInActiveScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureInActiveScene();
    }

    private static void EnsureInActiveScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.name.Contains("SampleScene")) return;
        if (GameObject.Find(Eldara.SmoothMinecraftWorldGenerator.TerrainRootName) == null) return;
        if (instance != null || GameObject.Find(RootName) != null) return;

        var go = new GameObject(RootName);
        instance = go.AddComponent<OceanBiomeEldaraUpgrader>();
        instance.UpgradeOceanBiome();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private float R() => (float)rng.NextDouble();
    private float R(float a, float b) => Mathf.Lerp(a, b, R());
    private static Color A(Color c, float a) { c.a = a; return c; }

    private void UpgradeOceanBiome()
    {
        litShader = Resources.Load<Shader>("OceanLit");
        var surfaceShader = Resources.Load<Shader>("OceanSurface");
        var rayShader = Resources.Load<Shader>("OceanRays");
        if (litShader == null || surfaceShader == null || rayShader == null)
        {
            Debug.LogWarning("[OceanBiomeHD] Shader OceanLit / OceanSurface / OceanRays tidak ditemukan di Resources.");
            return;
        }

        seaLevel = Eldara.SmoothMinecraftWorldGenerator.OceanSeaLevel;
        rng = new Random(1107);
        root = new GameObject("OceanWorld_HD").transform;
        root.SetParent(transform, false);

        sandTex = NoiseTex(512, 60f, 0.82f, 0.3f);
        grainTex = NoiseTex(256, 14f, 0.78f, 0.45f);

        // 0. Perdalam mesh dasar laut pada TerrainChunk yang sudah ter-bake agar langsung terasa dalam (-52m) tanpa perlu re-bake!
        DeepenBakedOceanTerrainChunks();

        // 1. Upgrade permukaan air Samudra Barat dengan shader ombak Gerstner (OceanSurface.shader)
        BuildOceanSurface(new Material(surfaceShader));

        // 2. Sinar matahari bawah air (God Rays)
        BuildRays(new Material(rayShader));

        // 3. Flora & prop dasar laut (Batu, Lamun, Hutan Kelp, 4 Jenis Terumbu Karang, Tanaman Pendar)
        BuildRocks();
        BuildSeagrass();
        BuildKelp();
        BuildCorals();
        BuildGlowPlants();

        // 4. Struktur ikonik bawah laut: Bangkai Kapal & Reruntuhan Samudra Prismarin
        BuildShipwreck();
        BuildRuins();

        // 5. Fauna berenang: 14 kawanan ikan, 6 penyu, 3 paus raksasa, 36 ubur-ubur pendar
        BuildFauna();

        // 6. Partikel gelembung dasar laut & plankton melayang
        BuildParticles();

        // 7. Atmosfer bawah air pintar (aktif otomatis saat kamera menyelam di bawah permukaan Ocean)
        var atmo = gameObject.AddComponent<EldaraOceanUnderwaterAtmosphere>();
        atmo.seaLevel = seaLevel;

        Debug.Log("<color=#48E5FF>[OceanBiomeHD] Seluruh ekosistem OceanBiome-Unity.zip (ombak Gerstner, God Rays, 4 jenis karang, kelp, lamun, bangkai kapal, reruntuhan prismarin, ikan, penyu, paus, ubur-ubur, gelembung) terpasang di Samudra Barat!</color>");
    }

    private float SampleSeabedY(float x, float z)
    {
        Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float y, out _);
        return y;
    }

    private void DeepenBakedOceanTerrainChunks()
    {
        var terrainRoot = GameObject.Find(Eldara.SmoothMinecraftWorldGenerator.TerrainRootName);
        if (terrainRoot == null) return;

        int deepenedChunks = 0;
        var mfs = terrainRoot.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < mfs.Length; i++)
        {
            var mf = mfs[i];
            if (mf == null) continue;
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr != null && mr.bounds.min.x > -170f) continue;

            var mc = mf.GetComponent<MeshCollider>();
            // Hindari error static batching ('Combined Mesh' isReadable == false) — ambil mesh asli yang readable dari MeshCollider bila perlu!
            Mesh src = (mf.sharedMesh != null && mf.sharedMesh.isReadable)
                ? mf.sharedMesh
                : (mc != null && mc.sharedMesh != null && mc.sharedMesh.isReadable ? mc.sharedMesh : null);
            if (src == null) continue;

            var verts = src.vertices;
            bool changed = false;
            Transform tr = mf.transform;

            for (int v = 0; v < verts.Length; v++)
            {
                Vector3 wp = tr.TransformPoint(verts[v]);
                if (wp.y >= seaLevel - 0.1f) continue;
                float targetH = Eldara.SmoothMinecraftWorldGenerator.SampleHeight(wp.x, wp.z);
                if (targetH < wp.y - 0.25f)
                {
                    wp.y = targetH;
                    verts[v] = tr.InverseTransformPoint(wp);
                    changed = true;
                }
            }

            if (changed)
            {
                Mesh copy = Instantiate(src);
                copy.vertices = verts;
                copy.RecalculateNormals();
                copy.RecalculateBounds();
                mf.sharedMesh = copy;
                if (mc != null) mc.sharedMesh = copy;
                deepenedChunks++;
            }
        }
        if (deepenedChunks > 0)
            Debug.Log($"[OceanBiomeHD] Deepened {deepenedChunks} baked ocean terrain chunks down to -52m.");
    }

    private bool SampleOceanFloor(float minDepth, float maxDepth, out Vector3 pos, float xMin = MinX, float xMax = MaxX, float zMin = MinZ, float zMax = MaxZ)
    {
        for (int i = 0; i < 36; i++)
        {
            float x = R(xMin, xMax);
            float z = R(zMin, zMax);
            if (!Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(x, z, 2f)) continue;
            float y = SampleSeabedY(x, z);
            float depth = seaLevel - y;
            if (depth >= minDepth && depth <= maxDepth)
            {
                pos = new Vector3(x, y, z);
                return true;
            }
        }
        pos = Vector3.zero;
        return false;
    }

    private Texture2D NoiseTex(int res, float frequency, float baseValue, float contrast)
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

    private Material Mat(Texture2D tex, float sway = 0f, float caustics = 1f, float emission = 0f, float swim = 0f)
    {
        var m = new Material(litShader);
        m.SetTexture("_BaseMap", tex != null ? tex : Texture2D.whiteTexture);
        m.SetFloat("_Sway", sway);
        m.SetFloat("_Caustics", caustics);
        m.SetFloat("_Emission", emission);
        m.SetFloat("_Swim", swim);
        return m;
    }

    private GameObject Spawn(string name, Mesh mesh, Material mat, Transform parent = null, bool shadows = true)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent != null ? parent : root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return go;
    }

    // ── 1. PERMUKAAN LAUT BERGELOMBANG GERSTNER ──────────────────────────
    private void BuildOceanSurface(Material mat)
    {
        // Sembunyikan mesh air laut lama agar tidak bertumpuk (Z-fighting) dengan ombak Gerstner baru
        var lakesRoot = GameObject.Find("--- NATURAL LAKES & WATER ---");
        if (lakesRoot != null)
        {
            for (int i = 0; i < lakesRoot.transform.childCount; i++)
            {
                var ch = lakesRoot.transform.GetChild(i);
                string cn = ch.name.ToLowerInvariant();
                if (cn.Contains("ocean") || cn.Contains("sea"))
                    ch.gameObject.SetActive(false);
            }
        }

        // Bangun hamparan permukaan laut bergelombang Gerstner mengikuti garis pantai organik Samudra Barat
        // (TIDAK menembus/muncul sebagai genangan di daratan pasir pantai!)
        const int resX = 180, resZ = 210;
        const float x0 = -940f, x1 = -185f;
        const float z0 = -540f, z1 = 510f;

        int w = resX + 1;
        bool[] inOcean = new bool[(resX + 1) * (resZ + 1)];

        var md = new OceanMeshBuilder();
        for (int z = 0; z <= resZ; z++)
        {
            float wz = Mathf.Lerp(z0, z1, z / (float)resZ);
            float coastX = Eldara.SmoothMinecraftWorldGenerator.GetOceanCoastlineX(wz);
            float zWin = Eldara.SmoothMinecraftWorldGenerator.GetOceanZWindow(wz);

            for (int x = 0; x <= resX; x++)
            {
                float wx = Mathf.Lerp(x0, x1, x / (float)resX);
                bool inside = zWin > 0.14f && wx <= coastX + 5.5f;
                inOcean[z * w + x] = inside;

                // Turunkan halus tepi paling timur tepat di bibir pantai agar puncak ombak Gerstner tidak pernah mencuat di tengah pasir kering!
                float shoreTuck = Mathf.InverseLerp(coastX - 3.5f, coastX + 5.5f, wx);
                float vy = Mathf.Lerp(seaLevel, seaLevel - 1.45f, shoreTuck);
                md.Vertex(new Vector3(wx, vy, wz), Vector3.up, Vector2.zero, Color.white);
            }
        }

        for (int z = 0; z < resZ; z++)
            for (int x = 0; x < resX; x++)
            {
                int i = z * w + x;
                // Hanya buat segitiga di sisi laut (potong habis seluruh mesh yang masuk ke daratan pantai)
                if (!inOcean[i] && !inOcean[i + 1] && !inOcean[i + w] && !inOcean[i + w + 1])
                    continue;
                md.Triangle(i, i + w, i + 1);
                md.Triangle(i + 1, i + w, i + w + 1);
            }

        var mesh = md.Build("PermukaanLaut_GerstnerHD");
        mesh.bounds = new Bounds(new Vector3((x0 + x1) * 0.5f, seaLevel, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 12f, z1 - z0));
        var go = Spawn("Ocean_Surface_GerstnerHD", mesh, mat, null, false);
        go.layer = 4; // Water
    }

    // ── 2. SINAR MATAHARI BAWAH AIR (GOD RAYS) ───────────────────────────
    private void BuildRays(Material mat)
    {
        var md = new OceanMeshBuilder();
        for (int i = 0; i < 110; i++)
        {
            float wx = R(-600f, -225f);
            float wz = R(-360f, 360f);
            if (!Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(wx, wz, 5f)) continue;

            var top = new Vector3(wx, seaLevel - 0.35f, wz);
            var bottom = top + new Vector3(-7f, -R(12f, 28f), 3f);
            Vector3 side = Quaternion.Euler(0f, R(0f, 180f), 0f) * Vector3.right;
            float wt = R(0.45f, 1.45f), wb = wt * 2.6f;
            md.Quad(bottom - side * wb, bottom + side * wb, top + side * wt, top - side * wt, Vector3.up, Color.white, Color.white);
        }
        if (md.Count > 0) Spawn("Ocean_GodRays_HD", md.Build("OceanGodRays"), mat, null, false);
    }

    // ── 3. FLORA & PROP DASAR LAUT ───────────────────────────────────────
    private void BuildRocks()
    {
        var mat = Mat(grainTex);
        var meshes = new Mesh[5];
        for (int i = 0; i < meshes.Length; i++)
        {
            var md = new OceanMeshBuilder();
            md.Blob(new Vector3(i * 3.7f, 0f, i * 1.9f) * 0.001f, Vector3.one, 0.9f, 2.2f + i * 0.2f, A(new Color(0.42f, 0.44f, 0.43f), 0f));
            meshes[i] = md.Build("BatuLaut_" + i);
            meshes[i].RecalculateNormals();
        }
        for (int i = 0; i < 240; i++)
        {
            if (!SampleOceanFloor(2.5f, 75f, out var p)) continue;
            var go = Spawn($"Ocean_Rock_{i:D3}", meshes[rng.Next(meshes.Length)], mat);
            float s = R(0.6f, 2.3f) * (p.y < -18f ? 1.8f : 1f);
            go.transform.position = p;
            go.transform.localScale = new Vector3(s, s * R(0.5f, 1.3f), s);
            go.transform.rotation = Quaternion.Euler(R(-20f, 20f), R(0f, 360f), R(-20f, 20f));
        }
    }

    private void BuildSeagrass()
    {
        var mat = Mat(null, 0.22f);
        var patches = new OceanMeshBuilder[16];
        for (int i = 0; i < patches.Length; i++) patches[i] = new OceanMeshBuilder();

        for (int i = 0; i < 6000; i++)
        {
            if (!SampleOceanFloor(1.8f, 24f, out var p, -620f, -210f, -380f, 380f)) continue;
            int gx = Mathf.Clamp((int)((p.x - (-620f)) / 410f * 4f), 0, 3);
            int gz = Mathf.Clamp((int)((p.z - (-380f)) / 760f * 4f), 0, 3);
            var md = patches[gx * 4 + gz];

            for (int blade = 0; blade < 4; blade++)
            {
                Vector3 basePos = p + new Vector3(R(-0.3f, 0.3f), -0.1f, R(-0.3f, 0.3f));
                Vector3 side = Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.right;
                Vector3 lean = new Vector3(R(-0.2f, 0.2f), 0f, R(-0.2f, 0.2f));
                float h = R(0.45f, 1.35f);
                Vector3 prev = basePos;
                for (int s = 1; s <= 3; s++)
                {
                    float t = s / 3f, t0 = (s - 1) / 3f;
                    Vector3 next = basePos + Vector3.up * (h * t) + lean * (t * t * 2f);
                    float w0 = 0.06f * (1f - t0 * 0.8f), w1 = 0.06f * (1f - t * 0.8f);
                    Color g0 = Color.Lerp(new Color(0.10f, 0.35f, 0.18f), new Color(0.45f, 0.80f, 0.30f), t0);
                    Color g1 = Color.Lerp(new Color(0.10f, 0.35f, 0.18f), new Color(0.45f, 0.80f, 0.30f), t);
                    md.Quad(prev - side * w0, prev + side * w0, next + side * w1, next - side * w1, Vector3.up, A(g0, t0 * t0), A(g1, t * t));
                    prev = next;
                }
            }
        }

        for (int i = 0; i < patches.Length; i++)
            if (patches[i].Count > 0) Spawn($"Ocean_Seagrass_{i:D2}", patches[i].Build($"Seagrass_{i}"), mat, null, false);
    }

    private Mesh KelpMesh(float height)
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
            Vector3 dir = Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.right;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            var leaf = Color.Lerp(new Color(0.30f, 0.45f, 0.10f), new Color(0.62f, 0.70f, 0.18f), R());
            float len = R(0.8f, 1.5f);
            Vector3 a = next;
            float wa = 0.03f;
            for (int s = 1; s <= 4; s++)
            {
                float q = s / 4f;
                Vector3 b = next + dir * (len * q) + Vector3.up * (len * 0.7f * q + Mathf.Sin(q * 9f) * 0.06f);
                float wb = 0.2f * Mathf.Sin(Mathf.PI * q * 0.92f) + 0.01f;
                md.Quad(a - side * wa, a + side * wa, b + side * wb, b - side * wb, Vector3.up, A(leaf, t * 2.5f + q * 0.2f), A(leaf, t * 2.5f + q * 0.4f));
                a = b; wa = wb;
            }
            prev = next;
        }
        return md.Build("Kelp_HD");
    }

    private void BuildKelp()
    {
        var mat = Mat(grainTex, 0.45f);
        var meshes = new Mesh[6];
        for (int i = 0; i < meshes.Length; i++) meshes[i] = KelpMesh(R(5.5f, 12.5f));

        int placed = 0;
        for (int i = 0; i < 2400 && placed < 380; i++)
        {
            if (!SampleOceanFloor(7.0f, 28f, out var p, -660f, -240f, -380f, 380f)) continue;
            if (Mathf.PerlinNoise(p.x * 0.045f + 30f, p.z * 0.045f) < 0.44f) continue;

            // Batasi tinggi agar tidak mencuat keluar permukaan air
            float maxScale = Mathf.Clamp((seaLevel - p.y - 1.2f) / 11f, 0.45f, 1.05f);
            var go = Spawn($"Ocean_Kelp_{placed:D3}", meshes[rng.Next(meshes.Length)], mat);
            go.transform.position = p;
            go.transform.rotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
            go.transform.localScale = Vector3.one * R(0.55f, maxScale);
            placed++;
        }
    }

    private void Branch(OceanMeshBuilder md, Vector3 from, Vector3 dir, float len, float radius, int depth, Color color)
    {
        Vector3 to = from + dir.normalized * len;
        var tip = Color.Lerp(color, Color.white, depth == 0 ? 0.55f : 0.1f);
        md.Tube(from, to, radius, radius * 0.65f, A(color, 0f), A(tip, 0f), 6);
        if (depth == 0) { md.Blob(to, Vector3.one * (radius * 0.8f), 0f, 1f, A(tip, 0f), 4, 6); return; }
        int kids = rng.Next(2, 4);
        for (int i = 0; i < kids; i++)
            Branch(md, to, dir + new Vector3(R(-0.9f, 0.9f), R(0f, 0.6f), R(-0.9f, 0.9f)), len * 0.75f, radius * 0.65f, depth - 1, color);
    }

    private Mesh CoralMesh(int kind, Color color)
    {
        var md = new OceanMeshBuilder();
        if (kind == 0) // karang bercabang
        {
            for (int i = 0; i < 4; i++)
                Branch(md, Vector3.zero, new Vector3(R(-0.6f, 0.6f), 1f, R(-0.6f, 0.6f)), 0.55f, 0.13f, 3, color);
        }
        else if (kind == 1) // karang otak
        {
            md.Blob(new Vector3(0f, 0.25f, 0f), new Vector3(0.9f, 0.65f, 0.9f), 0.35f, 9f, A(color, 0f), 22, 32);
        }
        else if (kind == 2) // karang tabung
        {
            for (int i = 0; i < 9; i++)
            {
                var b = new Vector3(R(-0.5f, 0.5f), 0f, R(-0.5f, 0.5f));
                var t = b + new Vector3(b.x * 0.4f, R(0.5f, 1.5f), b.z * 0.4f);
                md.Tube(b, t, 0.1f, 0.19f, A(color * 0.6f, 0f), A(color, 0f));
                md.Tube(t, t + Vector3.down * 0.25f, 0.19f, 0.02f, A(Color.Lerp(color, Color.white, 0.5f), 0f), A(color * 0.25f, 0f));
            }
        }
        else // karang kipas
        {
            for (int i = -5; i <= 5; i++)
                Branch(md, Vector3.zero, new Vector3(i * 0.2f, 1f - Mathf.Abs(i) * 0.07f, R(-0.05f, 0.05f)), 0.6f, 0.045f, 1, color);
        }
        return md.Build("Karang_HD");
    }

    private void BuildCorals()
    {
        var mat = Mat(grainTex);
        Color[] palette =
        {
            new Color(1f, 0.35f, 0.55f), new Color(1f, 0.55f, 0.15f), new Color(0.65f, 0.30f, 0.90f),
            new Color(0.25f, 0.55f, 1f), new Color(1f, 0.85f, 0.20f), new Color(0.95f, 0.18f, 0.15f),
        };
        var meshes = new Mesh[20];
        for (int i = 0; i < meshes.Length; i++) meshes[i] = CoralMesh(i % 4, palette[i % palette.Length]);

        for (int i = 0; i < 580; i++)
        {
            if (!SampleOceanFloor(2.2f, 16f, out var p, -520f, -212f, -340f, 340f)) continue;
            var go = Spawn($"Ocean_Coral_{i:D3}", meshes[rng.Next(meshes.Length)], mat);
            go.transform.position = p + Vector3.down * 0.12f;
            go.transform.rotation = Quaternion.Euler(R(-8f, 8f), R(0f, 360f), R(-8f, 8f));
            go.transform.localScale = Vector3.one * R(0.65f, 1.65f);
        }
    }

    private void BuildGlowPlants()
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
                md.Tube(Vector3.zero, tip, 0.04f, 0.02f, A(glow[m] * 0.08f, 0f), A(glow[m] * 0.25f, 0.8f), 5);
                md.Blob(tip, Vector3.one * R(0.07f, 0.13f), 0f, 1f, A(glow[m], 0.8f), 6, 8);
            }
            meshes[m] = md.Build("TanamanPendar_" + m);
        }
        for (int i = 0; i < 420; i++)
        {
            if (!SampleOceanFloor(14f, 85f, out var p, -840f, -360f, -420f, 400f)) continue;
            var go = Spawn($"Ocean_GlowPlant_{i:D3}", meshes[rng.Next(3)], mat, null, false);
            go.transform.position = p;
            go.transform.localScale = Vector3.one * R(0.75f, 2.0f);
            go.transform.rotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
        }
    }

    // ── 4. BANGKAI KAPAL & RERUNTUHAN SAMUDRA PRISMARIN ──────────────────
    private void BuildShipwreck()
    {
        var md = new OceanMeshBuilder();
        var wood = A(new Color(0.36f, 0.23f, 0.13f), 0f);
        var dark = A(new Color(0.22f, 0.14f, 0.09f), 0f);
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
                if (i < ribs - 1 && R() > 0.22f)
                    md.Box((prev + next) * 0.5f + Vector3.forward * 0.55f, new Vector3(Vector3.Distance(prev, next), 0.09f, 1.02f),
                           Quaternion.FromToRotation(Vector3.right, next - prev), wood * R(0.75f, 1.15f));
                prev = next;
            }
            if (R() > 0.4f) md.Box(new Vector3(0f, 2.6f, z), new Vector3(w * 1.7f, 0.1f, 0.9f), Quaternion.identity, wood);
        }
        md.Tube(new Vector3(0f, 0.5f, 1f), new Vector3(1.5f, 10f, 2f), 0.28f, 0.18f, dark, dark);
        md.Tube(new Vector3(-2f, 7f, 1.7f), new Vector3(4.5f, 8f, 1.7f), 0.12f, 0.12f, dark, dark);
        md.Box(new Vector3(2.6f, 0.45f, -10f), new Vector3(1.2f, 0.9f, 0.8f), Quaternion.Euler(0f, 25f, 8f), wood);
        md.Box(new Vector3(2.6f, 0.92f, -10f), new Vector3(1.26f, 0.12f, 0.86f), Quaternion.Euler(0f, 25f, 8f), A(new Color(0.85f, 0.65f, 0.2f), 0f));

        var mesh = md.Build("BangkaiKapal_HD");
        var go = Spawn("Ocean_Shipwreck_HD", mesh, Mat(grainTex));
        float gy = SampleSeabedY(ShipwreckPosXZ.x, ShipwreckPosXZ.y);
        go.transform.position = new Vector3(ShipwreckPosXZ.x, gy - 0.5f, ShipwreckPosXZ.y);
        go.transform.rotation = Quaternion.Euler(6f, 40f, 17f);
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    private void BuildRuins()
    {
        var stone = new OceanMeshBuilder();
        var lamps = new OceanMeshBuilder();
        var teal = new Color(0.28f, 0.58f, 0.54f);
        var darkTeal = new Color(0.16f, 0.34f, 0.34f);
        var goldTrim = new Color(0.92f, 0.76f, 0.28f);

        // Hitung titik terendah di seluruh tapak 30x30m agar fondasi tertanam dalam & TIDAK PERNAH mengapung di lereng palung!
        float centerY = SampleSeabedY(RuinsPosXZ.x, RuinsPosXZ.y);
        float minCornerY = centerY;
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
                minCornerY = Mathf.Min(minCornerY, SampleSeabedY(RuinsPosXZ.x + sx * 15f, RuinsPosXZ.y + sz * 15f));

        float baseY = Mathf.Max(centerY, minCornerY + 1.5f);
        float skirtDepth = Mathf.Max(16f, (baseY - minCornerY) + 10f);

        // 1. Fondasi batu prismarin sangat dalam (tertanam kokoh ke dasar laut di keempat sisi!)
        stone.Box(new Vector3(0f, -skirtDepth * 0.5f, 0f), new Vector3(30f, skirtDepth, 30f), Quaternion.identity, A(darkTeal, 0f));
        // 4 pilar penopang sudut tebal menancap ke palung
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
                stone.Box(new Vector3(sx * 14.5f, -skirtDepth * 0.5f, sz * 14.5f), new Vector3(3.4f, skirtDepth + 1.2f, 3.4f), Quaternion.identity, A(teal * 0.72f, 0f));

        // 2. Dek utama + Piramida Kuil Prismarin 3 tingkat bertangga keliling 4 sisi
        stone.Box(new Vector3(0f, 0.6f, 0f), new Vector3(28f, 1.2f, 28f), Quaternion.identity, A(teal * 0.80f, 0f));
        for (int level = 0; level < 3; level++)
        {
            float w = 18f - level * 4.2f;
            float y = 2.0f + level * 2.1f;
            stone.Box(new Vector3(0f, y, 0f), new Vector3(w, 2.1f, w), Quaternion.identity, A(teal * (0.82f + level * 0.08f), 0f));
            // Anak tangga 4 sisi naik ke puncak kuil
            for (int side = 0; side < 4; side++)
            {
                Vector3 fwd = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
                Vector3 stepPos = fwd * (w * 0.5f + 0.65f) + Vector3.up * (y - 0.5f);
                Vector3 stepSize = (side % 2 == 0) ? new Vector3(4.6f, 1.0f, 1.4f) : new Vector3(1.4f, 1.0f, 4.6f);
                stone.Box(stepPos, stepSize, Quaternion.identity, A(darkTeal * 1.15f, 0f));
            }
        }

        // 3. Altar puncak berlapis emas tempat Relic Samudra melayang
        stone.Box(new Vector3(0f, 7.65f, 0f), new Vector3(4.2f, 0.9f, 4.2f), Quaternion.identity, A(darkTeal, 0f));
        stone.Box(new Vector3(0f, 8.22f, 0f), new Vector3(3.0f, 0.28f, 3.0f), Quaternion.identity, A(goldTrim, 0f));

        // 4. Pilar-pilar koloni Prismarin + balok gerbang & Lentera Laut bercahaya
        for (int i = 0; i < 4; i++)
            for (int j = -2; j <= 2; j++)
            {
                if (j == 0) continue; // bukaan pintu masuk di tengah setiap sisi!
                Vector3 p = Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(j * 5.6f, 1.2f, 12.6f);
                float h = (Mathf.Abs(j) == 1) ? 7.2f : 5.2f;
                stone.Box(p + Vector3.up * (h * 0.5f), new Vector3(1.5f, h, 1.5f), Quaternion.identity, A(teal, 0f));
                stone.Box(p + Vector3.up * (h + 0.25f), new Vector3(1.9f, 0.4f, 1.9f), Quaternion.identity, A(goldTrim, 0f));
                lamps.Box(p + Vector3.up * (h + 0.85f), Vector3.one * 0.95f, Quaternion.identity, A(new Color(0.45f, 0.98f, 0.92f), 0f));
            }

        var parent = new GameObject("Ocean_PrismarineRuins_HD").transform;
        parent.SetParent(root, false);
        parent.position = new Vector3(RuinsPosXZ.x, baseY, RuinsPosXZ.y);

        var stoneMesh = stone.Build("ReruntuhanPrismarin_HD");
        var stoneGo = Spawn("Batu_Prismarin", stoneMesh, Mat(grainTex, 0f, 0.35f), parent);
        stoneGo.AddComponent<MeshCollider>().sharedMesh = stoneMesh;
        Spawn("Lentera_Laut", lamps.Build("LenteraLaut_HD"), Mat(null, 0f, 0f, 2.6f), parent, false);

        for (int i = 0; i < 4; i++)
        {
            var light = new GameObject("Cahaya_Lentera").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = Quaternion.Euler(0f, i * 90f + 45f, 0f) * new Vector3(0f, 8.5f, 12.5f);
            light.type = LightType.Point;
            light.color = new Color(0.32f, 0.96f, 0.95f);
            light.range = 28f;
            light.intensity = 7f;
            light.shadows = LightShadows.None;
        }
    }

    // ── 5. FAUNA BERENANG (IKAN, PENYU, PAUS, UBUR-UBUR) ─────────────────
    private static Mesh FishMesh(float length, float height, float width, Color back, Color belly, Color fin, bool horizontalTail)
    {
        var md = new OceanMeshBuilder();
        const int rings = 14, sides = 14;
        for (int r = 0; r <= rings; r++)
        {
            float t = r / (float)rings;
            float fat = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.7f) * 0.94f) + 0.02f;
            float z = (0.5f - t) * length;
            for (int s = 0; s <= sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides;
                var n = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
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
        Vector3 spread = horizontalTail ? Vector3.right * (height * 1.8f) : Vector3.up * (height * 1.1f);
        Vector3 root0 = new Vector3(0f, 0f, tail + length * 0.08f);
        Vector3 end = new Vector3(0f, 0f, tail - length * 0.16f);
        md.Quad(root0, end - spread, end + Vector3.forward * (length * 0.06f), end + spread, Vector3.right, A(fin, 1f), A(fin, 1.3f));
        md.Quad(new Vector3(0f, height * 0.8f, length * 0.12f), new Vector3(0f, height * 0.8f, -length * 0.2f),
                new Vector3(0f, height * 1.7f, -length * 0.18f), new Vector3(0f, height * 1.3f, 0f), Vector3.right, A(fin, 0.1f), A(fin, 0.3f));
        for (int side = -1; side <= 1; side += 2)
            md.Quad(new Vector3(side * width * 0.8f, -height * 0.2f, length * 0.2f), new Vector3(side * width * 0.8f, -height * 0.3f, length * 0.05f),
                    new Vector3(side * width * 2.6f, -height * 0.7f, -length * 0.08f), new Vector3(side * width * 2.2f, -height * 0.5f, length * 0.06f),
                    Vector3.up, A(fin, 0f), A(fin, 0.2f));
        for (int side = -1; side <= 1; side += 2)
            md.Blob(new Vector3(side * width * 0.72f, height * 0.2f, length * 0.33f), Vector3.one * (height * 0.12f), 0f, 1f, A(new Color(0.02f, 0.02f, 0.03f), 0f), 6, 8);
        return md.Build("Ikan_HD");
    }

    private static OceanSwimmer AddSwimmer(GameObject go, Vector3 center, float radius, float speed, float phase, float bob)
    {
        var s = go.AddComponent<OceanSwimmer>();
        s.center = center; s.radius = radius; s.speed = speed; s.phase = phase; s.bob = bob;
        return s;
    }

    private static GameObject BuildHDWhaleModel(string name, Material backMat, Material bellyMat, Material finMat, Material eyeMat,
        out Transform tailPivot, out Transform finLPivot, out Transform finRPivot)
    {
        var root = new GameObject(name);

        void MakePart(PrimitiveType pt, Transform p, Vector3 lp, Vector3 rot, Vector3 sc, Material m)
        {
            var g = GameObject.CreatePrimitive(pt);
            g.transform.SetParent(p, false);
            g.transform.localPosition = lp;
            g.transform.localRotation = Quaternion.Euler(rot);
            g.transform.localScale = sc;
            Destroy(g.GetComponent<Collider>());
            g.GetComponent<Renderer>().sharedMaterial = m;
        }

        // Badan utama ramping organik (kepala bulat, punggung melengkung, perut putih beralur)
        MakePart(PrimitiveType.Sphere,  root.transform, new Vector3(0f,  0.18f,  1.2f), Vector3.zero,            new Vector3(2.8f, 2.3f, 6.2f), backMat);
        MakePart(PrimitiveType.Sphere,  root.transform, new Vector3(0f,  0.10f,  3.4f), new Vector3(6f, 0f, 0f), new Vector3(2.3f, 1.75f, 3.8f), backMat);
        MakePart(PrimitiveType.Sphere,  root.transform, new Vector3(0f, -0.45f,  1.4f), Vector3.zero,            new Vector3(2.4f, 1.35f, 5.8f), bellyMat);
        MakePart(PrimitiveType.Sphere,  root.transform, new Vector3(0f,  0.02f, -2.2f), Vector3.zero,            new Vector3(1.9f, 1.55f, 4.4f), backMat);

        // Sirip punggung melengkung HD
        MakePart(PrimitiveType.Sphere,  root.transform, new Vector3(0f,  1.45f, -0.6f), new Vector3(-28f, 0f, 0f), new Vector3(0.32f, 1.45f, 1.85f), finMat);

        // Sepasang mata gelap mengkilap di kedua sisi kepala
        MakePart(PrimitiveType.Sphere,  root.transform, new Vector3(-1.12f, 0.12f, 3.65f), Vector3.zero, new Vector3(0.24f, 0.24f, 0.26f), eyeMat);
        MakePart(PrimitiveType.Sphere,  root.transform, new Vector3( 1.12f, 0.12f, 3.65f), Vector3.zero, new Vector3(0.24f, 0.24f, 0.26f), eyeMat);

        // Sirip dada panjang kiri & kanan (beranimasi mengepak pelan)
        finLPivot = new GameObject("PectoralFinL").transform;
        finLPivot.SetParent(root.transform, false);
        finLPivot.localPosition = new Vector3(-1.25f, -0.35f, 1.45f);
        MakePart(PrimitiveType.Sphere, finLPivot, new Vector3(-1.45f, -0.15f, -0.45f), new Vector3(8f, 24f, 12f), new Vector3(3.1f, 0.24f, 1.15f), finMat);

        finRPivot = new GameObject("PectoralFinR").transform;
        finRPivot.SetParent(root.transform, false);
        finRPivot.localPosition = new Vector3( 1.25f, -0.35f, 1.45f);
        MakePart(PrimitiveType.Sphere, finRPivot, new Vector3( 1.45f, -0.15f, -0.45f), new Vector3(8f, -24f, -12f), new Vector3(3.1f, 0.24f, 1.15f), finMat);

        // Pangkal ekor + kipas ekor flukes horizontal 2-lobus (beranimasi naik-turun lembut!)
        tailPivot = new GameObject("TailPivot").transform;
        tailPivot.SetParent(root.transform, false);
        tailPivot.localPosition = new Vector3(0f, 0.0f, -4.0f);
        MakePart(PrimitiveType.Sphere, tailPivot, new Vector3(0f, 0f, -1.2f), Vector3.zero, new Vector3(1.1f, 0.95f, 2.8f), backMat);
        MakePart(PrimitiveType.Sphere, tailPivot, new Vector3(-1.35f, 0f, -2.55f), new Vector3(0f,  26f, 0f), new Vector3(2.7f, 0.22f, 1.35f), finMat);
        MakePart(PrimitiveType.Sphere, tailPivot, new Vector3( 1.35f, 0f, -2.55f), new Vector3(0f, -26f, 0f), new Vector3(2.7f, 0.22f, 1.35f), finMat);

        return root;
    }

    private void BuildFauna()
    {
        // 14 Kawanan Ikan Tropis (336 ekor berenang dengan kibasan ekor shader _Swim!)
        Color[] colors =
        {
            new Color(1f, 0.55f, 0.10f), new Color(0.20f, 0.60f, 1f), new Color(1f, 0.85f, 0.15f),
            new Color(0.75f, 0.80f, 0.88f), new Color(0.90f, 0.25f, 0.30f),
        };
        var fishMat = Mat(null, 0f, 0.6f, 0.05f, 0.09f);
        var fishMeshes = new Mesh[colors.Length];
        for (int i = 0; i < fishMeshes.Length; i++)
            fishMeshes[i] = FishMesh(0.8f, 0.19f, 0.09f, colors[i], Color.Lerp(colors[i], Color.white, 0.7f), colors[i] * 0.8f, false);

        for (int s = 0; s < 14; s++)
        {
            Vector3 c;
            if (s < 2)
            {
                // 2 kawanan langsung dekat pantai /tp ocean (-214, 18) agar langsung terlihat!
                float fx = -255f - s * 18f, fz = 10f + s * 22f;
                c = new Vector3(fx, Mathf.Lerp(SampleSeabedY(fx, fz), seaLevel - 1.4f, 0.55f), fz);
            }
            else if (SampleOceanFloor(4.5f, 34f, out var floor, -660f, -245f, -340f, 340f))
            {
                c = new Vector3(floor.x, Mathf.Lerp(floor.y + 1.5f, seaLevel - 1.8f, R(0.3f, 0.7f)), floor.z);
            }
            else continue;

            float radius = R(5f, 13f), speed = R(1.6f, 3f) * (R() < 0.5f ? -1f : 1f), phase = R(0f, 6.28f);
            var mesh = fishMeshes[s % fishMeshes.Length];
            for (int i = 0; i < 24; i++)
            {
                var go = Spawn("Ocean_Fish", mesh, fishMat, null, false);
                go.transform.localScale = Vector3.one * R(0.6f, 1.2f);
                var offset = new Vector3(R(-1.5f, 1.5f), R(-1.2f, 1.2f), R(-1.5f, 1.5f));
                AddSwimmer(go, c + offset, radius + R(-1.2f, 1.2f), speed, phase + R(-0.35f, 0.35f), 0.35f).Step(0f);
            }
        }

        // 6 Penyu Laut Berenang di Terumbu Dangkal
        var turtleMat = Mat(grainTex, 0f, 1f, 0f, 0.02f);
        var shell = new OceanMeshBuilder();
        var green = new Color(0.28f, 0.42f, 0.20f);
        var skin = new Color(0.55f, 0.65f, 0.38f);
        shell.Blob(Vector3.zero, new Vector3(0.75f, 0.32f, 0.95f), 0.12f, 6f, A(green, 0f));
        shell.Blob(new Vector3(0f, 0.02f, 1.15f), new Vector3(0.24f, 0.2f, 0.32f), 0f, 1f, A(skin, 0f));
        for (int x = -1; x <= 1; x += 2)
        {
            shell.Blob(new Vector3(x * 0.95f, -0.08f, 0.45f), new Vector3(0.6f, 0.05f, 0.22f), 0f, 1f, A(skin, 1f), 8, 12);
            shell.Blob(new Vector3(x * 0.6f, -0.1f, -0.85f), new Vector3(0.3f, 0.05f, 0.18f), 0f, 1f, A(skin, 1f), 8, 12);
        }
        var turtleMesh = shell.Build("PenyuLaut_HD");
        for (int i = 0; i < 6; i++)
        {
            if (!SampleOceanFloor(4.5f, 16f, out var fl, -420f, -245f, -220f, 220f)) continue;
            var go = Spawn($"Ocean_SwimTurtle_{i:D2}", turtleMesh, turtleMat);
            var c = new Vector3(fl.x, Mathf.Min(seaLevel - 2.2f, fl.y + 3.2f), fl.z);
            AddSwimmer(go, c, R(8f, 15f), R(0.7f, 1.2f), R(0f, 6.28f), 0.7f).Step(0f);
        }

        // 3 Paus Raksasa Samudra Dalam (14m)
        // 3 Paus / Ikan Raksasa Samudra HD Organik (dengan sirip dada bergerak, sirip punggung, mata mengkilap, & ekor kipas melambai!)
        Shader litSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var whaleBackMat = new Material(litSh) { name = "M_OceanWhale_Back_HD", enableInstancing = true };
        if (whaleBackMat.HasProperty("_BaseColor")) whaleBackMat.SetColor("_BaseColor", new Color(0.14f, 0.30f, 0.52f));
        if (whaleBackMat.HasProperty("_Smoothness")) whaleBackMat.SetFloat("_Smoothness", 0.68f);

        var whaleBellyMat = new Material(litSh) { name = "M_OceanWhale_Belly_HD", enableInstancing = true };
        if (whaleBellyMat.HasProperty("_BaseColor")) whaleBellyMat.SetColor("_BaseColor", new Color(0.76f, 0.84f, 0.90f));
        if (whaleBellyMat.HasProperty("_Smoothness")) whaleBellyMat.SetFloat("_Smoothness", 0.55f);

        var whaleFinMat = new Material(litSh) { name = "M_OceanWhale_Fin_HD", enableInstancing = true };
        if (whaleFinMat.HasProperty("_BaseColor")) whaleFinMat.SetColor("_BaseColor", new Color(0.10f, 0.22f, 0.38f));
        if (whaleFinMat.HasProperty("_Smoothness")) whaleFinMat.SetFloat("_Smoothness", 0.62f);

        var whaleEyeMat = new Material(litSh) { name = "M_OceanWhale_Eye_HD", enableInstancing = true };
        if (whaleEyeMat.HasProperty("_BaseColor")) whaleEyeMat.SetColor("_BaseColor", new Color(0.06f, 0.08f, 0.12f));
        if (whaleEyeMat.HasProperty("_Smoothness")) whaleEyeMat.SetFloat("_Smoothness", 0.96f);

        for (int i = 0; i < 3; i++)
        {
            float wx = -475f - i * 85f, wz = -110f + i * 115f;
            float wy = Mathf.Lerp(SampleSeabedY(wx, wz) + 8f, seaLevel - 8f, 0.55f);
            var go = BuildHDWhaleModel($"Ocean_Whale_{i:D2}", whaleBackMat, whaleBellyMat, whaleFinMat, whaleEyeMat,
                out Transform tailPiv, out Transform finLPiv, out Transform finRPiv);
            go.transform.SetParent(root, false);
            var sw = AddSwimmer(go, new Vector3(wx, wy, wz), 32f + i * 8f, 2.4f, i * 2.2f, 1.4f);
            sw.bodyRadius = 3.2f;
            sw.tailPivot = tailPiv;
            sw.finLPivot = finLPiv;
            sw.finRPivot = finRPiv;
            sw.Step(0f);
        }

        // 36 Ubur-ubur Pendar Bioluminesen
        var jellyMat = Mat(null, 0.15f, 0f, 1.4f);
        var jelly = new OceanMeshBuilder();
        var pink = new Color(0.65f, 0.40f, 0.95f);
        jelly.Blob(Vector3.zero, new Vector3(0.6f, 0.5f, 0.6f), 0f, 1f, A(pink, 0f), 10, 20, Mathf.PI * 0.55f);
        jelly.Blob(new Vector3(0f, 0.12f, 0f), Vector3.one * 0.18f, 0f, 1f, A(new Color(1f, 0.7f, 0.95f), 0f), 6, 10);
        for (int i = 0; i < 12; i++)
        {
            Vector3 p = Quaternion.Euler(0f, i * 30f, 0f) * new Vector3(0.45f, -0.05f, 0f);
            for (int s = 1; s <= 6; s++)
            {
                var n = p + new Vector3(0f, -0.3f, 0f);
                jelly.Tube(p, n, 0.018f, 0.014f, A(pink * 0.6f, (s - 1) * 0.25f), A(pink * 0.6f, s * 0.25f), 4);
                p = n;
            }
        }
        var jellyMesh = jelly.Build("UburUbur_HD");
        for (int i = 0; i < 36; i++)
        {
            if (!SampleOceanFloor(9f, 75f, out var fl, -780f, -310f, -360f, 360f)) continue;
            var go = Spawn($"Ocean_Jellyfish_{i:D2}", jellyMesh, jellyMat, null, false);
            var c = new Vector3(fl.x, Mathf.Lerp(fl.y + 4.0f, seaLevel - 4.0f, R(0.25f, 0.75f)), fl.z);
            var sw = AddSwimmer(go, c, R(1.2f, 4f), R(0.2f, 0.6f), R(0f, 6.28f), 1.4f);
            sw.jellyfish = true;
            sw.Step(0f);
        }
    }

    // ── 6. PARTIKEL GELEMBUNG & PLANKTON ─────────────────────────────────
    private void SpawnParticles(string name, Vector3 pos, Vector3 box, Mesh mesh, Material mat, float rate, float life,
                                float minSize, float maxSize, float minRise, float maxRise, float noiseStrength)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = life;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = life;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.maxParticles = Mathf.CeilToInt(rate * life) + 80;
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

    private void BuildParticles()
    {
        var bubble = new OceanMeshBuilder();
        bubble.Blob(Vector3.zero, Vector3.one * 0.5f, 0f, 1f, A(new Color(0.75f, 0.92f, 1f), 0f), 6, 8);
        var bubbleMesh = bubble.Build("Gelembung_HD");
        var bubbleMat = Mat(null, 0f, 0f, 0.35f);

        for (int i = 0; i < 28; i++)
        {
            if (!SampleOceanFloor(4f, 26f, out var p, -580f, -225f, -300f, 300f)) continue;
            float life = Mathf.Max(2f, (seaLevel - p.y - 0.5f) / 1.5f);
            SpawnParticles($"Ocean_Bubbles_{i:D2}", p, new Vector3(0.6f, 0.1f, 0.6f), bubbleMesh, bubbleMat, 4f, life, 0.04f, 0.16f, 1.2f, 1.6f, 0.25f);
        }

        var snowMat = Mat(null, 0f, 0f, 0.25f);
        SpawnParticles("Ocean_Plankton_HD", new Vector3(-420f, seaLevel - 14f, 0f), new Vector3(420f, 24f, 520f),
                       bubbleMesh, snowMat, 420f, 14f, 0.02f, 0.06f, -0.12f, -0.02f, 0.15f);
    }
}

/// <summary>
/// Atmosfer bawah air pintar (adaptasi OceanAtmosphere.cs untuk dunia terbuka SampleScene):
/// Hanya mengubah kabut &amp; warna air saat kamera benar-benar menyelam di bawah permukaan Samudra,
/// dan langsung memulihkan langit/kabut dunia utama begitu pemain naik ke permukaan!
/// </summary>
public class EldaraOceanUnderwaterAtmosphere : MonoBehaviour
{
    public float seaLevel = -0.55f;

    private bool wasUnderwater;
    private CameraClearFlags savedClearFlags;
    private Color savedBgColor;
    private bool savedFog;
    private FogMode savedFogMode;
    private Color savedFogColor;
    private float savedFogDensity;

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 cp = cam.transform.position;
        bool isUnderwater = cp.y < seaLevel - 0.05f &&
                            Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(cp.x, cp.z, 2f);

        if (isUnderwater)
        {
            if (!wasUnderwater)
            {
                savedClearFlags = cam.clearFlags;
                savedBgColor = cam.backgroundColor;
                savedFog = RenderSettings.fog;
                savedFogMode = RenderSettings.fogMode;
                savedFogColor = RenderSettings.fogColor;
                savedFogDensity = RenderSettings.fogDensity;
                wasUnderwater = true;
            }

            float depth = Mathf.Clamp01((seaLevel - cp.y) / 48f);
            Color water = depth < 0.45f
                ? Color.Lerp(new Color(0.06f, 0.36f, 0.48f), new Color(0.015f, 0.13f, 0.28f), depth / 0.45f)
                : Color.Lerp(new Color(0.015f, 0.13f, 0.28f), new Color(0.002f, 0.012f, 0.04f), (depth - 0.45f) / 0.55f);

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = water;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = water;
            RenderSettings.fogDensity = Mathf.Lerp(0.018f, 0.030f, depth);
        }
        else if (wasUnderwater)
        {
            wasUnderwater = false;
            cam.clearFlags = savedClearFlags;
            cam.backgroundColor = savedBgColor;
            RenderSettings.fog = savedFog;
            RenderSettings.fogMode = savedFogMode;
            RenderSettings.fogColor = savedFogColor;
            RenderSettings.fogDensity = savedFogDensity;
        }
    }
}

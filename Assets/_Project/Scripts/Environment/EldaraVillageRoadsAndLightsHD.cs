using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Upgrader Runtime Jalan &amp; Penerangan Desa Eldara HD:
/// - Mengganti jaringan jalan lama dengan Alun-Alun Mozaik Batu 512x512, 4 Poros Jalan Utama berbatu
///   dengan trotoar batu granit mengikuti kontur tanah (anti-melayang &amp; anti-z-fighting),
///   serta jalan setapak rapi yang terhubung tepat ke teras 13 Rumah HD Desa Eldara.
/// - Mengganti lampu jalan lama dengan 26 Lentera Jalan Besi-Kayu HD bergaya fantasi Nusantara
///   dengan cahaya keemasan hangat yang otomatis menyala &amp; berkedip lembut saat malam hari!
/// </summary>
public class EldaraVillageRoadsAndLightsHD : MonoBehaviour
{
    public const string RootName = "--- ELDARA VILLAGE ROADS & LIGHTS HD ---";

    private struct LanternEntry
    {
        public Light pointLight;
        public Renderer glassRend;
        public Renderer haloRend;
        public float flickerPhase;
    }

    private readonly List<LanternEntry> lanterns = new List<LanternEntry>(32);

    private static Material matCobbleMain, matCobblePath, matPlazaMosaic, matCurbGranite;
    private static Material matIronPost, matWoodPost, matBrassTrim, matStonePedestal;
    private static Material matGlassDay, matGlassNight, matHaloNight;
    private static bool sMatsBuilt;

    private bool lastNightState = false;
    private float nextNightCheck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        TrySpawnInActiveScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.IsValid() && (scene.name == "SampleScene" || scene.name == "MainWorld"))
            TrySpawnInActiveScene();
    }

    private static void TrySpawnInActiveScene()
    {
        string scene = SceneManager.GetActiveScene().name;
        if (scene != "SampleScene" && scene != "MainWorld") return;
        var existing = GameObject.Find(RootName);
        if (existing != null)
        {
            if (existing.transform.childCount >= 2) return;
            Destroy(existing);
        }
        var go = new GameObject(RootName);
        go.AddComponent<EldaraVillageRoadsAndLightsHD>();
    }

    /// <summary>Dipanggil langsung oleh SceneSetupTool (Edit Mode) agar jalan &amp; lentera HD langsung terlihat di Scene View!</summary>
    public static void BuildAllNowInEditor()
    {
        var existing = GameObject.Find(RootName);
        if (existing != null)
        {
            if (Application.isPlaying) Destroy(existing);
            else DestroyImmediate(existing);
        }
        var go = new GameObject(RootName);
        var comp = go.AddComponent<EldaraVillageRoadsAndLightsHD>();
        comp.BuildRoadsAndLightsImmediate();
    }

    private void Start()
    {
        if (!Application.isPlaying) return;
        // Selalu bangun ulang mesh & tekstur jalan/lentera HD bersih saat Play Mode dimulai
        for (int i = transform.childCount - 1; i >= 0; i--)
            Destroy(transform.GetChild(i).gameObject);
        lanterns.Clear();
        StartCoroutine(BuildRoadsAndLightsRoutine());
    }

    private System.Collections.IEnumerator BuildRoadsAndLightsRoutine()
    {
        yield return null;
        BuildRoadsAndLightsImmediate();
    }

    public void BuildRoadsAndLightsImmediate()
    {
        EnsureMaterials();
        RemoveLegacyRoadsAndLamps();
        BuildHDPlazaAndAvenues();
        BuildHDStreetLanterns();
        ApplyDayNightLighting(force: true);

        Debug.Log($"[EldaraVillageRoadsHD] Upgraded village roads, plaza mosaic, and {lanterns.Count} HD street lanterns.");
    }

    private void RebindExistingLanterns()
    {
        EnsureMaterials();
        lanterns.Clear();
        var lights = GetComponentsInChildren<Light>(true);
        for (int i = 0; i < lights.Length; i++)
        {
            var lt = lights[i];
            if (lt == null || lt.transform.parent == null) continue;
            var post = lt.transform.parent;
            Renderer glassR = null, haloR = null;
            var rends = post.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < rends.Length; r++)
            {
                if (rends[r].sharedMaterial == matGlassDay || rends[r].sharedMaterial == matGlassNight) glassR = rends[r];
                else if (rends[r].sharedMaterial == matHaloNight) haloR = rends[r];
            }
            lanterns.Add(new LanternEntry { pointLight = lt, glassRend = glassR, haloRend = haloR, flickerPhase = i * 1.37f });
        }
    }

    private void RemoveLegacyRoadsAndLamps()
    {
        var all = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            var t = all[i];
            if (t == null || t.IsChildOf(transform)) continue;
            string n = t.name;
            if (n == "Village_Road_Network" || n == "Central_Plaza_Stone" || n == "Central_Plaza_Curb" || n == "TraditionalVillageLamp")
                SafeDestroy(t.gameObject);
        }
    }

    private static void SafeDestroy(Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  1. ALUN-ALUN MOZAIK BATU & 4 POROS JALAN UTAMA + SETAPAK RUMAH HD
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildHDPlazaAndAvenues()
    {
        var roadRoot = new GameObject("HD_Road_Network").transform;
        roadRoot.SetParent(transform, false);

        // A. Alun-Alun Pusat Mozaik Batu Granit (radius 12.2m) + Cincin Trotoar Berbukaan 4 Arah
        BuildCircularMosaicPlaza(roadRoot, Vector2.zero, 12.2f, 40);

        // B. 4 Poros Jalan Utama Lebar (5.4m) dengan Trotoar Granit Kiri-Kanan
        BuildTerrainRoadRibbon(roadRoot, "Avenue_North", new Vector2(0f,  11.6f), new Vector2(0f,  38.5f), 5.4f, 14, matCobbleMain, withCurbs: true);
        BuildTerrainRoadRibbon(roadRoot, "Avenue_South", new Vector2(0f, -11.6f), new Vector2(0f, -59.0f), 5.4f, 22, matCobbleMain, withCurbs: true);
        BuildTerrainRoadRibbon(roadRoot, "Avenue_East",  new Vector2(11.6f, 0f),  new Vector2(63.0f, 0f),  5.4f, 22, matCobbleMain, withCurbs: true);
        BuildTerrainRoadRibbon(roadRoot, "Avenue_West",  new Vector2(-11.6f, 0f), new Vector2(-48.0f, 0f), 5.4f, 16, matCobbleMain, withCurbs: true);

        // C. Jalan Setapak Batu (2.8m) menghubungkan poros utama ke setiap teras 13 Rumah HD!
        // Poros Utara (Kepala Desa & Pendopo Joglo)
        BuildTerrainRoadRibbon(roadRoot, "Path_KepalaDesa", new Vector2(0f, 24f),  new Vector2(-24.5f, 30.5f), 2.9f, 10, matCobblePath, withCurbs: false);
        BuildTerrainRoadRibbon(roadRoot, "Path_Joglo",      new Vector2(0f, 24f),  new Vector2( 24.5f, 30.5f), 2.9f, 10, matCobblePath, withCurbs: false);

        // Poros Barat (Petani & Warga Barat)
        BuildTerrainRoadRibbon(roadRoot, "Path_Petani",     new Vector2(-34f,  2.2f), new Vector2(-34f,  10.2f), 2.8f, 5, matCobblePath, withCurbs: false);
        BuildTerrainRoadRibbon(roadRoot, "Path_WargaBarat", new Vector2(-34f, -2.2f), new Vector2(-34f, -12.0f), 2.8f, 5, matCobblePath, withCurbs: false);

        // Poros Timur (Pandai Besi, Pengrajin Timur, Pengrajin Kayu, Villa Saudagar)
        BuildTerrainRoadRibbon(roadRoot, "Path_PandaiBesi",    new Vector2(34f,  2.2f), new Vector2(34f,  10.0f), 2.8f, 5, matCobblePath, withCurbs: false);
        BuildTerrainRoadRibbon(roadRoot, "Path_PengrajinTimur",new Vector2(53f,  2.2f), new Vector2(53f,  10.2f), 2.8f, 5, matCobblePath, withCurbs: false);
        BuildTerrainRoadRibbon(roadRoot, "Path_PengrajinKayu", new Vector2(34f, -2.2f), new Vector2(34f, -10.0f), 2.8f, 5, matCobblePath, withCurbs: false);
        BuildTerrainRoadRibbon(roadRoot, "Path_VillaModern",   new Vector2(53f, -2.2f), new Vector2(53f,  -9.8f), 2.8f, 5, matCobblePath, withCurbs: false);

        // Poros Selatan (Penginapan, Tabib, Penjaga Barat, Penjaga Timur)
        BuildTerrainRoadRibbon(roadRoot, "Path_Penginapan",  new Vector2(-2.2f, -32f), new Vector2(-13.0f, -32f), 2.8f, 5, matCobblePath, withCurbs: false);
        BuildTerrainRoadRibbon(roadRoot, "Path_Tabib",       new Vector2( 2.2f, -32f), new Vector2( 13.0f, -32f), 2.8f, 5, matCobblePath, withCurbs: false);
        BuildTerrainRoadRibbon(roadRoot, "Path_PenjagaBarat",new Vector2(-2.2f, -51f), new Vector2(-13.0f, -51f), 2.8f, 5, matCobblePath, withCurbs: false);
        BuildTerrainRoadRibbon(roadRoot, "Path_PenjagaTimur",new Vector2( 2.2f, -51f), new Vector2( 13.0f, -51f), 2.8f, 5, matCobblePath, withCurbs: false);
    }

    private void BuildCircularMosaicPlaza(Transform parent, Vector2 center, float radius, int segs)
    {
        var verts = new List<Vector3>(segs * 2 + 2);
        var uvs   = new List<Vector2>(segs * 2 + 2);
        var tris  = new List<int>(segs * 6);

        float cy = SampleGroundY(center.x, center.y) + 0.055f;
        verts.Add(new Vector3(center.x, cy, center.y));
        uvs.Add(new Vector2(0.5f, 0.5f));

        for (int i = 0; i <= segs; i++)
        {
            float a = (i / (float)segs) * Mathf.PI * 2f;
            float px = center.x + Mathf.Cos(a) * radius;
            float pz = center.y + Mathf.Sin(a) * radius;
            float py = SampleGroundY(px, pz) + 0.055f;
            verts.Add(new Vector3(px, py, pz));
            uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
        }

        for (int i = 0; i < segs; i++)
        {
            tris.Add(0);
            tris.Add(i + 2);
            tris.Add(i + 1);
        }

        var mesh = new Mesh { name = "HD_CentralPlaza_Mosaic" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var go = new GameObject("HD_Central_Plaza");
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = matPlazaMosaic;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = true;

        // Cincin batu trotoar mengelilingi Alun-Alun dengan 4 bukaan lebar ke jalan Utara/Selatan/Timur/Barat
        for (int q = 0; q < 4; q++)
        {
            float startDeg = q * 90f + 16f;
            float endDeg   = (q + 1) * 90f - 16f;
            int arcSteps = 7;
            for (int s = 0; s < arcSteps; s++)
            {
                float a0 = Mathf.Lerp(startDeg, endDeg, s / (float)arcSteps) * Mathf.Deg2Rad;
                float a1 = Mathf.Lerp(startDeg, endDeg, (s + 1) / (float)arcSteps) * Mathf.Deg2Rad;
                Vector2 p0 = center + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * (radius + 0.22f);
                Vector2 p1 = center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * (radius + 0.22f);
                PlaceCurbSegment(parent, $"PlazaCurb_{q}_{s}", p0, p1, 0.44f, 0.22f);
            }
        }
    }

    private void BuildTerrainRoadRibbon(Transform parent, string name, Vector2 start, Vector2 end, float width, int segs, Material mat, bool withCurbs)
    {
        Vector2 delta = end - start;
        float totalLen = delta.magnitude;
        if (totalLen < 0.2f) return;
        Vector2 fwd = delta / totalLen;
        // Vektor kanan sejati di bidang XZ Unity: untuk fwd=(0,1) [+Z], right=(1,0) [+X] agar normal menghadap ATAS (+Y)!
        Vector2 right = new Vector2(fwd.y, -fwd.x);
        float halfW = width * 0.5f;

        var verts = new List<Vector3>((segs + 1) * 2);
        var uvs   = new List<Vector2>((segs + 1) * 2);
        var tris  = new List<int>(segs * 6);

        for (int i = 0; i <= segs; i++)
        {
            float t = i / (float)segs;
            Vector2 c = Vector2.Lerp(start, end, t);
            Vector2 l = c - right * halfW;
            Vector2 r = c + right * halfW;
            float ly = SampleGroundY(l.x, l.y) + 0.085f;
            float ry = SampleGroundY(r.x, r.y) + 0.085f;
            verts.Add(new Vector3(l.x, ly, l.y));
            verts.Add(new Vector3(r.x, ry, r.y));
            uvs.Add(new Vector2(0f, t * totalLen * 0.32f));
            uvs.Add(new Vector2(width * 0.32f, t * totalLen * 0.32f));
        }

        for (int i = 0; i < segs; i++)
        {
            int a = i * 2;
            int b = a + 1;
            int c = a + 2;
            int d = a + 3;
            tris.Add(a); tris.Add(c); tris.Add(b);
            tris.Add(b); tris.Add(c); tris.Add(d);
        }

        var mesh = new Mesh { name = $"Mesh_{name}" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = true;

        if (withCurbs)
        {
            int curbSegs = Mathf.Max(4, segs / 2);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < curbSegs; i++)
                {
                    Vector2 p0 = Vector2.Lerp(start, end, i / (float)curbSegs) + right * (side * (halfW + 0.18f));
                    Vector2 p1 = Vector2.Lerp(start, end, (i + 1) / (float)curbSegs) + right * (side * (halfW + 0.18f));
                    PlaceCurbSegment(parent, $"{name}_Curb_{side}_{i}", p0, p1, 0.36f, 0.19f);
                }
            }
        }
    }

    private void PlaceCurbSegment(Transform parent, string name, Vector2 p0, Vector2 p1, float width, float height)
    {
        Vector2 mid = (p0 + p1) * 0.5f;
        Vector2 d = p1 - p0;
        float len = d.magnitude;
        if (len < 0.05f) return;

        float y0 = SampleGroundY(p0.x, p0.y);
        float y1 = SampleGroundY(p1.x, p1.y);
        float my = (y0 + y1) * 0.5f + height * 0.32f;

        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.position = new Vector3(mid.x, my, mid.y);
        float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
        float pitch = -Mathf.Atan2(y1 - y0, len) * Mathf.Rad2Deg;
        g.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        g.transform.localScale = new Vector3(width, height, len + 0.08f);
        SafeDestroy(g.GetComponent<Collider>());
        var r = g.GetComponent<Renderer>();
        r.sharedMaterial = matCurbGranite;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = true;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  2. 26 LENTERA JALAN BESI-KAYU HD + CAHAYA DINAMIS SIANG/MALAM
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildHDStreetLanterns()
    {
        var lampRoot = new GameObject("HD_Street_Lanterns").transform;
        lampRoot.SetParent(transform, false);

        (Vector2 pos, float yaw)[] specs =
        {
            // 8 Lentera mengelilingi Alun-Alun Pusat (mengapit 4 bukaan jalan utama)
            (new Vector2(-4.2f,  12.4f),  160f), (new Vector2( 4.2f,  12.4f), -160f),
            (new Vector2(-4.2f, -12.4f),   20f), (new Vector2( 4.2f, -12.4f),  -20f),
            (new Vector2(12.4f,   4.2f), -110f), (new Vector2(12.4f,  -4.2f),  -70f),
            (new Vector2(-12.4f,  4.2f),  110f), (new Vector2(-12.4f, -4.2f),   70f),

            // 4 Lentera Poros Utara menuju Balai Desa Agung
            (new Vector2(-3.8f,  23.5f),   90f), (new Vector2( 3.8f,  23.5f),  -90f),
            (new Vector2(-4.2f,  35.5f),   90f), (new Vector2( 4.2f,  35.5f),  -90f),

            // 6 Lentera Poros Selatan menuju Gerbang Selatan
            (new Vector2(-3.8f, -24.0f),   90f), (new Vector2( 3.8f, -24.0f),  -90f),
            (new Vector2(-3.8f, -41.5f),   90f), (new Vector2( 3.8f, -41.5f),  -90f),
            (new Vector2(-4.2f, -57.0f),   90f), (new Vector2( 4.2f, -57.0f),  -90f),

            // 4 Lentera Poros Timur (di antara rumah Pandai Besi & Saudagar)
            (new Vector2(24.0f,   3.8f),  180f), (new Vector2(24.0f,  -3.8f),    0f),
            (new Vector2(43.5f,   3.8f),  180f), (new Vector2(43.5f,  -3.8f),    0f),

            // 4 Lentera Poros Barat (di antara rumah Petani & Warga Barat)
            (new Vector2(-24.0f,  3.8f),  180f), (new Vector2(-24.0f, -3.8f),    0f),
            (new Vector2(-43.5f,  3.8f),  180f), (new Vector2(-43.5f, -3.8f),    0f)
        };

        for (int i = 0; i < specs.Length; i++)
            SpawnSingleHDLantern(lampRoot, i, specs[i].pos, specs[i].yaw);
    }

    private void SpawnSingleHDLantern(Transform parent, int idx, Vector2 xz, float yawDeg)
    {
        float gy = SampleGroundY(xz.x, xz.y);
        var root = new GameObject($"VillageLantern_HD_{idx + 1:D2}");
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(xz.x, gy, xz.y);
        root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

        // 1. Alas Batu Granit Berundak (tertanam -0.45m anti-melayang)
        Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, -0.08f, 0f), Vector3.zero, new Vector3(0.56f, 0.38f, 0.56f), matStonePedestal);
        Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f,  0.34f, 0f), Vector3.zero, new Vector3(0.40f, 0.14f, 0.40f), matStonePedestal);

        // 2. Tiang Kayu Jati & Cincin Besi Tempa
        Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 1.98f, 0f), Vector3.zero, new Vector3(0.15f, 1.65f, 0.15f), matWoodPost);
        Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.62f, 0f), Vector3.zero, new Vector3(0.21f, 0.08f, 0.21f), matIronPost);
        Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 2.55f, 0f), Vector3.zero, new Vector3(0.20f, 0.07f, 0.20f), matIronPost);
        Part(PrimitiveType.Sphere,   root.transform, new Vector3(0f, 3.68f, 0f), Vector3.zero, new Vector3(0.24f, 0.28f, 0.24f), matBrassTrim);

        // 3. Lengan Gantungan Besi Tempa Melengkung + Penopang Diagonal (+Z menghadap jalan)
        Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 3.40f, 0.44f), Vector3.zero, new Vector3(0.08f, 0.09f, 0.92f), matIronPost);
        Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 3.04f, 0.28f), new Vector3(-44f, 0f, 0f), new Vector3(0.06f, 0.07f, 0.72f), matIronPost);
        Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 3.24f, 0.80f), Vector3.zero, new Vector3(0.045f, 0.14f, 0.045f), matBrassTrim);

        // 4. Rumah Lentera Heksagonal Bertudung Pagoda + Inti Kaca Bercahaya
        float lz = 0.80f;
        Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 3.08f, lz), Vector3.zero, new Vector3(0.46f, 0.08f, 0.46f), matIronPost);
        Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 3.16f, lz), Vector3.zero, new Vector3(0.24f, 0.07f, 0.24f), matBrassTrim);
        var glassGo = Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 2.84f, lz), Vector3.zero, new Vector3(0.32f, 0.22f, 0.32f), matGlassDay);
        Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 2.58f, lz), Vector3.zero, new Vector3(0.38f, 0.06f, 0.38f), matIronPost);

        // 4 rusuk pelindung besi di sekeliling kaca lentera
        for (int k = 0; k < 4; k++)
        {
            float a = k * Mathf.PI * 0.5f + 0.785f;
            Part(PrimitiveType.Cube, root.transform,
                new Vector3(Mathf.Cos(a) * 0.17f, 2.84f, lz + Mathf.Sin(a) * 0.17f),
                Vector3.zero, new Vector3(0.032f, 0.46f, 0.032f), matIronPost);
        }

        // Halo lembut (hanya aktif saat malam hari)
        var haloGo = Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 2.84f, lz), Vector3.zero, Vector3.one * 0.62f, matHaloNight);
        var haloMr = haloGo.GetComponent<Renderer>();
        haloMr.shadowCastingMode = ShadowCastingMode.Off;

        // 5. PointLight Hangat Keemasan (menyala kuat saat malam, redup saat siang)
        var lGo = new GameObject("LanternLight");
        lGo.transform.SetParent(root.transform, false);
        lGo.transform.localPosition = new Vector3(0f, 2.75f, lz);
        var lt = lGo.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.color = new Color(1.00f, 0.76f, 0.36f);
        lt.range = 15.5f;
        lt.intensity = 3.6f;
        lt.shadows = LightShadows.None;

        // Collider ramping agar tiang solid & tidak bisa ditembus
        var col = root.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 1.8f, 0f);
        col.radius = 0.24f;
        col.height = 3.6f;

        lanterns.Add(new LanternEntry
        {
            pointLight = lt,
            glassRend = glassGo.GetComponent<Renderer>(),
            haloRend = haloMr,
            flickerPhase = idx * 1.37f
        });
    }

    private void Update()
    {
        if (lanterns.Count == 0) return;

        if (Time.time >= nextNightCheck)
        {
            nextNightCheck = Time.time + 1.0f;
            ApplyDayNightLighting(force: false);
        }

        // Kedipan hangat lembut seperti nyala api lentera asli saat malam hari
        if (lastNightState)
        {
            float t = Time.time;
            for (int i = 0; i < lanterns.Count; i++)
            {
                var e = lanterns[i];
                if (e.pointLight != null)
                    e.pointLight.intensity = 3.65f + Mathf.Sin(t * 3.4f + e.flickerPhase) * 0.28f + Mathf.Sin(t * 7.1f + e.flickerPhase) * 0.12f;
            }
        }
    }

    private void ApplyDayNightLighting(bool force)
    {
        bool isNight = DayNightCycle.Instance != null &&
                       (DayNightCycle.Instance.Hour >= 17.5f || DayNightCycle.Instance.Hour < 6.0f);
        if (!force && isNight == lastNightState) return;
        lastNightState = isNight;

        for (int i = 0; i < lanterns.Count; i++)
        {
            var e = lanterns[i];
            if (e.pointLight != null) e.pointLight.intensity = isNight ? 3.65f : 0.18f;
            if (e.glassRend != null)  e.glassRend.sharedMaterial = isNight ? matGlassNight : matGlassDay;
            if (e.haloRend != null)   e.haloRend.enabled = isNight;
        }
    }

    private static GameObject Part(PrimitiveType pt, Transform parent, Vector3 lp, Vector3 rot, Vector3 sc, Material mat)
    {
        var g = GameObject.CreatePrimitive(pt);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localRotation = Quaternion.Euler(rot);
        g.transform.localScale = sc;
        SafeDestroy(g.GetComponent<Collider>());
        var r = g.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = true;
        return g;
    }

    private static float SampleGroundY(float wx, float wz)
    {
        var hits = Physics.RaycastAll(new Vector3(wx, 40f, wz), Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i].collider;
            if (c == null) continue;
            string n = c.name.ToLowerInvariant();
            if (c is TerrainCollider || n.Contains("terrain") || n.Contains("chunk") || n.Contains("ground"))
                if (hits[i].point.y > best) best = hits[i].point.y;
        }
        if (best > float.NegativeInfinity) return best;
        return EldaraGoblinRaidDirector.SampleSafeGroundY(wx, wz);
    }

    private static void EnsureMaterials()
    {
        if (sMatsBuilt && matCobbleMain != null) return;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        matCobbleMain    = MakeMat(sh, "M_RoadCobble_HD",    Color.white, 0.24f, 0f, null, MakeCobbleTex(512, false));
        matCobblePath    = MakeMat(sh, "M_PathCobble_HD",    new Color(0.95f, 0.92f, 0.86f), 0.20f, 0f, null, MakeCobbleTex(256, true));
        matPlazaMosaic   = MakeMat(sh, "M_PlazaMosaic_HD",   Color.white, 0.28f, 0f, null, MakePlazaMosaicTex(512));
        matCurbGranite   = MakeMat(sh, "M_CurbGranite_HD",   new Color(0.76f, 0.74f, 0.70f), 0.26f, 0f);
        matStonePedestal = MakeMat(sh, "M_LampPedestal_HD",  new Color(0.56f, 0.55f, 0.52f), 0.22f, 0f);
        matIronPost      = MakeMat(sh, "M_LampIron_HD",      new Color(0.16f, 0.18f, 0.22f), 0.62f, 0.80f);
        matWoodPost      = MakeMat(sh, "M_LampWood_HD",      new Color(0.28f, 0.17f, 0.10f), 0.22f, 0f);
        matBrassTrim     = MakeMat(sh, "M_LampBrass_HD",     new Color(0.84f, 0.66f, 0.26f), 0.74f, 0.82f);
        matGlassDay      = MakeMat(sh, "M_LampGlassDay_HD",  new Color(0.94f, 0.86f, 0.64f), 0.80f, 0f, new Color(0.35f, 0.28f, 0.14f));
        matGlassNight    = MakeMat(sh, "M_LampGlassNight_HD",new Color(1.00f, 0.88f, 0.46f), 0.85f, 0f, new Color(1.00f, 0.78f, 0.30f) * 3.8f);

        // Halo transparan keemasan lembut
        matHaloNight = new Material(sh) { name = "M_LampHalo_HD", enableInstancing = true };
        if (matHaloNight.HasProperty("_Surface")) matHaloNight.SetFloat("_Surface", 1f);
        matHaloNight.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        matHaloNight.SetInt("_DstBlend", (int)BlendMode.One);
        matHaloNight.SetInt("_ZWrite", 0);
        matHaloNight.renderQueue = 3000;
        if (matHaloNight.HasProperty("_BaseColor")) matHaloNight.SetColor("_BaseColor", new Color(1.0f, 0.76f, 0.30f, 0.16f));
        matHaloNight.EnableKeyword("_EMISSION");
        if (matHaloNight.HasProperty("_EmissionColor")) matHaloNight.SetColor("_EmissionColor", new Color(1.0f, 0.72f, 0.24f) * 1.4f);

        sMatsBuilt = true;
    }

    private static Material MakeMat(Shader sh, string name, Color col, float smooth, float metal, Color? emission = null, Texture2D tex = null)
    {
        var m = new Material(sh) { name = name, enableInstancing = true };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        if (tex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission.Value);
        }
        return m;
    }

    private static Texture2D MakeCobbleTex(int s, bool warmer)
    {
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            float u = x / (float)s, v = y / (float)s;
            int row = Mathf.FloorToInt(v * 8f);
            float uOff = (row % 2 == 0) ? 0f : 0.5f;
            float cx = (u * 6f + uOff) % 1f;
            float cy = (v * 8f) % 1f;
            float edge = Mathf.Min(Mathf.Min(cx, 1f - cx), Mathf.Min(cy, 1f - cy));
            bool mortar = edge < 0.065f;
            float stoneHash = Mathf.PerlinNoise(Mathf.Floor(u * 6f + uOff) * 3.7f, row * 5.3f);
            float grain = Mathf.PerlinNoise(u * 36f + 1.3f, v * 36f + 2.9f);

            Color mortarCol = new Color(0.32f, 0.30f, 0.26f);
            Color stoneA = warmer ? new Color(0.64f, 0.58f, 0.48f) : new Color(0.56f, 0.55f, 0.52f);
            Color stoneB = warmer ? new Color(0.76f, 0.70f, 0.58f) : new Color(0.70f, 0.68f, 0.64f);
            Color col = mortar ? mortarCol : Color.Lerp(stoneA, stoneB, stoneHash * 0.65f + grain * 0.35f) * Mathf.Lerp(0.86f, 1.06f, Mathf.Clamp01(edge * 4f));
            px[y * s + x] = col;
        }
        tex.SetPixels(px); tex.Apply(true, false); return tex;
    }

    private static Texture2D MakePlazaMosaicTex(int s)
    {
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            float u = (x / (float)s - 0.5f) * 2f;
            float v = (y / (float)s - 0.5f) * 2f;
            float r = Mathf.Sqrt(u * u + v * v);
            float ang = Mathf.Atan2(v, u);

            float ring = (r * 9f) % 1f;
            float radial = ((ang / (Mathf.PI * 2f) + 0.5f) * Mathf.Max(8f, Mathf.Round(r * 28f))) % 1f;
            bool mortar = ring < 0.06f || radial < 0.05f;
            bool goldBand = (r > 0.44f && r < 0.50f) || (r > 0.88f && r < 0.94f);
            float n = Mathf.PerlinNoise((u + 1f) * 14f, (v + 1f) * 14f);

            Color c = mortar
                ? new Color(0.30f, 0.29f, 0.26f)
                : (goldBand
                    ? Color.Lerp(new Color(0.76f, 0.66f, 0.46f), new Color(0.88f, 0.78f, 0.56f), n)
                    : Color.Lerp(new Color(0.58f, 0.57f, 0.54f), new Color(0.74f, 0.72f, 0.68f), n));
            px[y * s + x] = c;
        }
        tex.SetPixels(px); tex.Apply(true, false); return tex;
    }
}

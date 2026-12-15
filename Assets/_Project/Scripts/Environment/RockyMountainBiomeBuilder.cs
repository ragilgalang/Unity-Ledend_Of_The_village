using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Eldara;

/// <summary>
/// Bioma Pegunungan Bebatuan HD Prosedural (Rocky Mountains) di Timur Jauh (pusat XZ: 580, 80):
/// - Mesh Pegunungan Ridged-Multifractal HD asli (96x96 grid, 260m x 260m, punggung tajam, tebing curam,
///   gradasi lumut -> granit -> basal gelap -> puncak bersalju, BUKAN tumpukan bola, &amp; tidak bisa ditambang!).
/// - 4 Gerbang Portal Goa Kuno Bercahaya (3 di kaki/lereng gunung + 1 di puncak tinggi) yang bisa dimasuki
///   langsung atau ditekan [E] menuju Goa Bawah Tanah Raksasa!
/// - Goa Bawah Tanah Raksasa (~220m x 220m, Y = -36m) berisi Kubah Utama luas, pilar stalaktit/stalagmit,
///   kristal bercahaya, &amp; Portal Keluar kembali ke lereng gunung!
/// </summary>
public class RockyMountainBiomeBuilder : MonoBehaviour
{
    public const string RootName = "RockyMountains_Biome_HD";
    public static readonly Vector2 MountainCenterXZ = new Vector2(580f, 80f);
    public const float CaveFloorY = -36.0f;
    public const float CaveCeilingY = -12.0f;
    public const float CaveOuterRadius = 108.0f;

    public static RockyMountainBiomeBuilder Instance { get; private set; }
    public static readonly List<Vector3> CaveOreSpawnPoints = new List<Vector3>();
    public static readonly List<Vector3> CaveMobSpawnPoints = new List<Vector3>();
    public static readonly List<Vector3> SurfaceEntrancePoints = new List<Vector3>();

    private static Material matMountainSurface, matGranite, matDarkBasalt, matPortalFrame, matPortalVortex, matExitVortex, matCaveWall, matCaveFloor, matGlowCrystal, matTorchFlame;
    private static Mesh facetedCragMesh;
    private static bool sMatsBuilt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBoot() => TryBuildInScene();

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.IsValid() && (scene.name == "SampleScene" || scene.name == "MainWorld"))
            TryBuildInScene();
    }

    public static void TryBuildInScene()
    {
        string scene = SceneManager.GetActiveScene().name;
        if (scene != "SampleScene" && scene != "MainWorld") return;
        if (GameObject.Find(RootName) != null) return;

        var rootGo = new GameObject(RootName);
        var builder = rootGo.AddComponent<RockyMountainBiomeBuilder>();
        builder.BuildAll();
    }

    private void OnEnable() => Instance = this;
    private void OnDisable() { if (Instance == this) Instance = null; }

    private void BuildAll()
    {
        EnsureMaterialsAndMeshes();
        CaveOreSpawnPoints.Clear();
        CaveMobSpawnPoints.Clear();
        SurfaceEntrancePoints.Clear();

        var rng = new System.Random(20261216);

        // 1. Bangun Mesh Pegunungan Bebatuan Ridged-Multifractal HD (punggung & tebing tajam, bukan bola!)
        BuildProceduralMountainRange(rng);

        // 2. Bangun 4 Gerbang Portal Goa Bercahaya di lereng & puncak gunung (terhubung ke Goa Raksasa!)
        BuildCavePortals();

        // 3. Bangun Goa Bawah Tanah Raksasa (~220m x 220m)
        BuildGiantUndergroundCave(rng);

        // 4. Aktifkan sistem Ore Langka & Mob Zombie/Skeleton alami di dalam goa
        MountainCaveMobAndOreSystem.EnsureActive();

        Debug.Log($"<color=#9BEBFF>[RockyMountainsHD] Pegunungan Bebatuan HD Prosedural & 4 Portal Goa terpasang di ({MountainCenterXZ.x}, {MountainCenterXZ.y})!</color>");
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  1. MESH PEGUNUNGAN BEBATUAN HD PROSEDURAL (RIDGED MULTIFRACTAL)
    // ═══════════════════════════════════════════════════════════════════════
    private static float SampleMountainElevationOffset(float localX, float localZ)
    {
        float distFromCenter = Mathf.Sqrt(localX * localX + localZ * localZ);
        float outerMask = Mathf.Clamp01(1f - Mathf.SmoothStep(75f, 128f, distFromCenter));
        if (outerMask <= 0.001f) return 0f;

        // 5 Puncak Gunung Tinggi Hijau Berbatu (puncak utama menjulang ~82m!)
        float h = 0f;
        h = Mathf.Max(h, EvalSharpPeak(localX, localZ,   0f,   0f, 88f, 82f)); // Puncak Utama Tengah Tinggi
        h = Mathf.Max(h, EvalSharpPeak(localX, localZ, -52f,  42f, 62f, 58f)); // Puncak Barat Laut
        h = Mathf.Max(h, EvalSharpPeak(localX, localZ,  56f,  36f, 64f, 64f)); // Puncak Timur Laut
        h = Mathf.Max(h, EvalSharpPeak(localX, localZ, -46f, -48f, 56f, 48f)); // Puncak Barat Daya
        h = Mathf.Max(h, EvalSharpPeak(localX, localZ,  50f, -44f, 58f, 54f)); // Puncak Tenggara

        // Ridged multifractal noise untuk punggungan gunung tajam & celah tebing realistis!
        float wx = (localX + MountainCenterXZ.x) * 0.018f;
        float wz = (localZ + MountainCenterXZ.y) * 0.018f;
        float r1 = 1f - Mathf.Abs(Mathf.PerlinNoise(wx + 11.3f, wz + 7.1f) * 2f - 1f);
        float r2 = 1f - Mathf.Abs(Mathf.PerlinNoise(wx * 2.3f + 31.7f, wz * 2.3f + 19.4f) * 2f - 1f);
        float r3 = 1f - Mathf.Abs(Mathf.PerlinNoise(wx * 5.1f + 53.2f, wz * 5.1f + 41.8f) * 2f - 1f);
        float ridge = (r1 * r1 * 0.58f + r2 * r2 * 0.28f + r3 * 0.14f);

        float shaped = h * (0.68f + ridge * 0.52f) + ridge * 14f * outerMask;
        return shaped * outerMask;
    }

    private static float EvalSharpPeak(float lx, float lz, float px, float pz, float radius, float height)
    {
        float dx = lx - px;
        float dz = lz - pz;
        float d = Mathf.Sqrt(dx * dx + dz * dz);
        if (d >= radius) return 0f;
        float t = 1f - (d / radius);
        // Pangkat 1.45 membentuk lereng curam & puncak gunung meruncing alami!
        return Mathf.Pow(t, 1.45f) * height;
    }

    private static float SampleMountainSurfaceWorldY(float wx, float wz)
    {
        float baseY = SmoothMinecraftWorldGenerator.SampleHeight(wx, wz);
        float off = SampleMountainElevationOffset(wx - MountainCenterXZ.x, wz - MountainCenterXZ.y);
        return baseY + off;
    }

    private void BuildProceduralMountainRange(System.Random rng)
    {
        const int res = 96;
        const float halfSize = 132f;
        float step = (halfSize * 2f) / res;

        int vCount = (res + 1) * (res + 1);
        var verts = new Vector3[vCount];
        var uvs   = new Vector2[vCount];
        var cols  = new Color[vCount];
        var tris  = new int[res * res * 6];

        // Buat peta tekstur 256x256 langsung berdasarkan ketinggian & kemiringan gunung (100% pasti tampil hijau subur -> tebing batu -> puncak salju di URP/Lit!)
        const int texSz = 256;
        var mtnTex = new Texture2D(texSz, texSz, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var texPx = new Color[texSz * texSz];

        Color colGrassLush  = new Color(0.24f, 0.50f, 0.20f);
        Color colGrassHigh  = new Color(0.32f, 0.56f, 0.24f);
        Color colGranite    = new Color(0.44f, 0.46f, 0.50f);
        Color colDarkBasalt = new Color(0.24f, 0.26f, 0.30f);
        Color colSnow       = new Color(0.92f, 0.96f, 1.00f);

        for (int ty = 0; ty < texSz; ty++)
        for (int tx = 0; tx < texSz; tx++)
        {
            float u = tx / (float)(texSz - 1);
            float v = ty / (float)(texSz - 1);
            float lx = Mathf.Lerp(-halfSize, halfSize, u);
            float lz = Mathf.Lerp(-halfSize, halfSize, v);
            float elev = SampleMountainElevationOffset(lx, lz);
            float elevX = SampleMountainElevationOffset(lx + 2.5f, lz);
            float elevZ = SampleMountainElevationOffset(lx, lz + 2.5f);
            float slope = Mathf.Sqrt((elevX - elev) * (elevX - elev) + (elevZ - elev) * (elevZ - elev)) / 2.5f;

            float n = Mathf.PerlinNoise((lx + 400f) * 0.08f, (lz + 400f) * 0.08f);
            Color grassC = Color.Lerp(colGrassLush, colGrassHigh, n);
            Color rockC  = Color.Lerp(colDarkBasalt, colGranite, n);

            // Kaki & lereng gunung hijau subur; tebing curam (slope > 0.62) & ketinggian > 44m jadi batu granit; puncak > 68m salju tipis!
            float rockBlend = Mathf.Clamp01(Mathf.Max((slope - 0.58f) * 2.2f, (elev - 42f) / 16f));
            Color c = Color.Lerp(grassC, rockC, rockBlend);
            if (elev > 66f)
                c = Color.Lerp(c, colSnow, Mathf.Clamp01((elev - 66f) / 14f));

            texPx[ty * texSz + tx] = c;
        }
        mtnTex.SetPixels(texPx);
        mtnTex.Apply(true, false);

        for (int z = 0; z <= res; z++)
        for (int x = 0; x <= res; x++)
        {
            int idx = z * (res + 1) + x;
            float u = x / (float)res;
            float v = z / (float)res;
            float lx = -halfSize + x * step;
            float lz = -halfSize + z * step;
            float wx = MountainCenterXZ.x + lx;
            float wz = MountainCenterXZ.y + lz;

            float baseY = SmoothMinecraftWorldGenerator.SampleHeight(wx, wz);
            float elev  = SampleMountainElevationOffset(lx, lz);
            float edgeSink = elev < 0.2f ? -1.4f : 0f;
            verts[idx] = new Vector3(lx, baseY + elev + edgeSink, lz);
            uvs[idx]   = new Vector2(u, v);
            cols[idx]  = Color.white;
        }

        int ti = 0;
        for (int z = 0; z < res; z++)
        for (int x = 0; x < res; x++)
        {
            int v00 = z * (res + 1) + x;
            int v10 = v00 + 1;
            int v01 = v00 + (res + 1);
            int v11 = v01 + 1;

            tris[ti++] = v00; tris[ti++] = v01; tris[ti++] = v11;
            tris[ti++] = v00; tris[ti++] = v11; tris[ti++] = v10;
        }

        var mesh = new Mesh { name = "RockyMountainRange_HD_Mesh", indexFormat = IndexFormat.UInt32 };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.colors = cols;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var mtnGo = new GameObject("MountainTerrain_HD_Unminable");
        mtnGo.transform.SetParent(transform, false);
        mtnGo.transform.position = new Vector3(MountainCenterXZ.x, 0f, MountainCenterXZ.y);

        var mf = mtnGo.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        var mr = mtnGo.AddComponent<MeshRenderer>();
        Shader litSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mtnMat = MakeMat(litSh, "M_GreenRockyMountain_HD", Color.white, 0.14f, 0.02f, null, mtnTex);
        mr.sharedMaterial = mtnMat;
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;

        var mc = mtnGo.AddComponent<MeshCollider>();
        mc.sharedMesh = mesh;

        // Tambahkan 24 tebing batu runcing bersudut (faceted polyhedron, BUKAN bola, & tidak bisa ditambang!)
        var cragsRoot = new GameObject("MountainCrag_Outcrops").transform;
        cragsRoot.SetParent(transform, false);
        for (int i = 0; i < 24; i++)
        {
            float ang = (i / 24f) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.25f;
            float dist = 62f + (float)rng.NextDouble() * 52f;
            float wx = MountainCenterXZ.x + Mathf.Cos(ang) * dist;
            float wz = MountainCenterXZ.y + Mathf.Sin(ang) * dist;
            float wy = SampleMountainSurfaceWorldY(wx, wz);

            var cg = new GameObject($"MountainCrag_{i:D2}");
            cg.transform.SetParent(cragsRoot, false);
            cg.transform.position = new Vector3(wx, wy - 0.8f, wz);
            cg.transform.rotation = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 18f, (float)rng.NextDouble() * 360f, (float)(rng.NextDouble() - 0.5) * 18f);
            cg.transform.localScale = new Vector3(
                2.8f + (float)rng.NextDouble() * 4.5f,
                3.2f + (float)rng.NextDouble() * 6.5f,
                2.8f + (float)rng.NextDouble() * 4.5f);

            cg.AddComponent<MeshFilter>().sharedMesh = facetedCragMesh;
            var r = cg.AddComponent<MeshRenderer>();
            r.sharedMaterial = (i % 2 == 0) ? matGranite : matDarkBasalt;
            cg.AddComponent<MeshCollider>().sharedMesh = facetedCragMesh;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  2. SATU GERBANG PORTAL GOA KUNO BERCAHAYA (MASUK & KELUAR GOA)
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildCavePortals()
    {
        var portalsRoot = new GameObject("CavePortal_Gates_HD").transform;
        portalsRoot.SetParent(transform, false);

        // Hanya 1 Portal Goa utama di kaki lereng barat pegunungan (menghadap arah datang pemain!)
        Vector2 surfXZ = MountainCenterXZ + new Vector2(-84f, 6f);
        float yawDeg = -90f;
        float gy = SampleMountainSurfaceWorldY(surfXZ.x, surfXZ.y);
        Vector3 surfPos = new Vector3(surfXZ.x, gy, surfXZ.y);
        Vector3 caveDest = new Vector3(MountainCenterXZ.x, CaveFloorY + 1.4f, MountainCenterXZ.y);

        SurfaceEntrancePoints.Add(surfPos);

        // A. 1 Gerbang Portal Permukaan -> masuk ke Goa Bawah Tanah Raksasa
        var gateGo = BuildPortalMonument(portalsRoot, "CavePortal_Surface_Main", surfPos, yawDeg, matPortalVortex, new Color(0.22f, 0.90f, 1.00f));
        var passage = gateGo.AddComponent<MountainCavePassage>();
        passage.destinationWorldPos = caveDest;
        passage.prompt = "Tekan E / Masuk — Portal Goa Pegunungan Raksasa";
        passage.isGoingDown = true;

        // B. 1 Gerbang Portal Keluar di dalam Goa -> kembali ke lereng Pegunungan
        Vector3 exitPos = caveDest + new Vector3(0f, -1.2f, 0f);
        var exitGo = BuildPortalMonument(portalsRoot, "CavePortal_Exit_Main", exitPos, yawDeg + 180f, matExitVortex, new Color(1.00f, 0.78f, 0.24f));
        var exitPassage = exitGo.AddComponent<MountainCavePassage>();
        Vector3 safeOut = surfPos + Quaternion.Euler(0f, yawDeg, 0f) * new Vector3(0f, 1.2f, -5.5f);
        exitPassage.destinationWorldPos = safeOut;
        exitPassage.prompt = "Tekan E / Masuk — Kembali ke Lereng Pegunungan";
        exitPassage.isGoingDown = false;
    }

    private GameObject BuildPortalMonument(Transform parent, string name, Vector3 pos, float yawDeg, Material vortexMat, Color lightCol)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

        // Alas batu tangga datar
        MakeBox(root.transform, "CavePortal_Base", new Vector3(0f, 0.25f, 0f), new Vector3(6.6f, 0.6f, 3.2f), matPortalFrame, true);

        // 2 Pilar monolit batu obsidian-granit kiri & kanan
        MakeBox(root.transform, "CavePortal_PillarL", new Vector3(-2.35f, 3.0f, 0f), new Vector3(1.15f, 5.4f, 1.35f), matPortalFrame, true);
        MakeBox(root.transform, "CavePortal_PillarR", new Vector3( 2.35f, 3.0f, 0f), new Vector3(1.15f, 5.4f, 1.35f), matPortalFrame, true);

        // Ambang atas gerbang + puncak runcing bertingkat
        MakeBox(root.transform, "CavePortal_Lintel", new Vector3(0f, 5.85f, 0f), new Vector3(6.4f, 0.95f, 1.55f), matPortalFrame, true);
        MakeBox(root.transform, "CavePortal_Crown",  new Vector3(0f, 6.65f, 0f), new Vector3(4.2f, 0.75f, 1.30f), matDarkBasalt, true);

        // 2 Kristal rune menyala di puncak pilar
        for (int s = -1; s <= 1; s += 2)
        {
            var rune = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rune.name = "CavePortal_Rune";
            rune.transform.SetParent(root.transform, false);
            rune.transform.localPosition = new Vector3(s * 2.35f, 6.75f, 0f);
            rune.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
            rune.transform.localScale = Vector3.one * 0.55f;
            Destroy(rune.GetComponent<Collider>());
            rune.GetComponent<Renderer>().sharedMaterial = vortexMat;
        }

        // Tirai energi portal bercahaya di tengah gerbang!
        var curtain = GameObject.CreatePrimitive(PrimitiveType.Cube);
        curtain.name = "CavePortal_VortexCurtain";
        curtain.transform.SetParent(root.transform, false);
        curtain.transform.localPosition = new Vector3(0f, 3.0f, 0f);
        curtain.transform.localScale = new Vector3(3.6f, 4.9f, 0.24f);
        Destroy(curtain.GetComponent<Collider>());
        curtain.GetComponent<Renderer>().sharedMaterial = vortexMat;

        // Trigger berjalan masuk ke portal
        var col = root.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.center = new Vector3(0f, 2.8f, 0f);
        col.size = new Vector3(3.4f, 4.6f, 1.8f);

        // Cahaya portal lembut
        var lGo = new GameObject("CavePortal_Light");
        lGo.transform.SetParent(root.transform, false);
        lGo.transform.localPosition = new Vector3(0f, 3.2f, 0f);
        var lt = lGo.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.color = lightCol;
        lt.range = 18f;
        lt.intensity = 2.6f;
        lt.shadows = LightShadows.None;

        return root;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  3. GOA BAWAH TANAH RAKSASA (~220m x 220m, KUBAH + PILAR + KRISTAL)
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildGiantUndergroundCave(System.Random rng)
    {
        var caveRoot = new GameObject("GiantUndergroundCave_HD").transform;
        caveRoot.SetParent(transform, false);
        Vector3 center = new Vector3(MountainCenterXZ.x, CaveFloorY, MountainCenterXZ.y);
        caveRoot.position = center;

        // Lantai & Langit-langit raksasa (tidak bisa ditambang!)
        MakeBox(caveRoot, "CaveGiantFloor",   new Vector3(0f, -1.2f, 0f), new Vector3(220f, 2.4f, 220f), matCaveFloor, true);
        MakeBox(caveRoot, "CaveGiantCeiling", new Vector3(0f, (CaveCeilingY - CaveFloorY) + 1.5f, 0f), new Vector3(224f, 3.0f, 224f), matCaveWall, true);

        float caveH = CaveCeilingY - CaveFloorY;

        // Dinding keliling melingkar (24 segmen)
        int wallSegs = 24;
        for (int i = 0; i < wallSegs; i++)
        {
            float ang = (i / (float)wallSegs) * Mathf.PI * 2f;
            float r = 102f + Mathf.Sin(i * 1.7f) * 4.5f;
            Vector3 wp = new Vector3(Mathf.Cos(ang) * r, caveH * 0.5f, Mathf.Sin(ang) * r);
            var wObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wObj.name = $"CaveOuterWall_{i:D2}";
            wObj.transform.SetParent(caveRoot, false);
            wObj.transform.localPosition = wp;
            wObj.transform.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f);
            wObj.transform.localScale = new Vector3(12f, caveH + 4f, 32f);
            wObj.GetComponent<Renderer>().sharedMaterial = (i % 2 == 0) ? matCaveWall : matDarkBasalt;
        }

        // 24 Pilar Stalaktit/Stalagmit bersudut (tidak bisa ditambang!)
        for (int i = 0; i < 24; i++)
        {
            float ang = (i / 24f) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.25f;
            float dist = (i < 8) ? (24f + (float)rng.NextDouble() * 16f) : (48f + (float)rng.NextDouble() * 44f);
            Vector3 pPos = new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
            if (pPos.magnitude < 12f) continue;

            float thick = 3.0f + (float)rng.NextDouble() * 3.5f;
            var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillar.name = $"CavePillar_{i:D2}";
            pillar.transform.SetParent(caveRoot, false);
            pillar.transform.localPosition = new Vector3(pPos.x, caveH * 0.5f, pPos.z);
            pillar.transform.localScale = new Vector3(thick, caveH * 0.52f, thick);
            pillar.GetComponent<Renderer>().sharedMaterial = (i % 3 == 0) ? matGranite : matCaveWall;
        }

        // 32 Gugus Kristal Bercahaya & lampu gua
        for (int i = 0; i < 32; i++)
        {
            float ang = (i / 32f) * Mathf.PI * 2f;
            float dist = 16f + (i % 4) * 22f + (float)rng.NextDouble() * 8f;
            Vector3 cPos = new Vector3(Mathf.Cos(ang) * dist, 0.9f, Mathf.Sin(ang) * dist);

            var crys = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            crys.name = $"CaveGlowCrystal_{i:D2}";
            crys.transform.SetParent(caveRoot, false);
            crys.transform.localPosition = cPos;
            crys.transform.localRotation = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 30f, i * 40f, (float)(rng.NextDouble() - 0.5) * 30f);
            crys.transform.localScale = new Vector3(0.55f, 1.45f, 0.55f);
            Destroy(crys.GetComponent<Collider>());
            crys.GetComponent<Renderer>().sharedMaterial = matGlowCrystal;

            if (i % 3 == 0)
            {
                var lGo = new GameObject($"CaveLight_{i}");
                lGo.transform.SetParent(caveRoot, false);
                lGo.transform.localPosition = cPos + Vector3.up * 2.5f;
                var lt = lGo.AddComponent<Light>();
                lt.type = LightType.Point;
                lt.color = new Color(0.45f, 0.88f, 1.00f);
                lt.range = 42f;
                lt.intensity = 2.4f;
                lt.shadows = LightShadows.None;
            }
        }

        // 120 titik spawn Ore & 48 titik spawn Mob Zombie/Skeleton alami
        for (int i = 0; i < 120; i++)
        {
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float dist = 14f + Mathf.Sqrt((float)rng.NextDouble()) * 82f;
            CaveOreSpawnPoints.Add(center + new Vector3(Mathf.Cos(ang) * dist, 0.5f, Mathf.Sin(ang) * dist));
        }
        for (int i = 0; i < 48; i++)
        {
            float ang = (i / 48f) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.15f;
            float dist = 18f + (float)rng.NextDouble() * 76f;
            CaveMobSpawnPoints.Add(center + new Vector3(Mathf.Cos(ang) * dist, 0.2f, Mathf.Sin(ang) * dist));
        }
    }

    private static void MakeBox(Transform p, string n, Vector3 lp, Vector3 sc, Material m, bool col)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = n;
        g.transform.SetParent(p, false);
        g.transform.localPosition = lp;
        g.transform.localScale = sc;
        if (!col) Destroy(g.GetComponent<Collider>());
        g.GetComponent<Renderer>().sharedMaterial = m;
    }

    /// <summary>Membuat mesh batu tebing bersudut (faceted crag polyhedron — bukan bola licin!).</summary>
    private static Mesh BuildFacetedCragMesh()
    {
        var m = new Mesh { name = "MountainCrag_Faceted" };
        Vector3[] v =
        {
            new Vector3( 0.00f,  1.20f,  0.00f), // 0 puncak runcing
            new Vector3( 0.85f,  0.35f,  0.45f), // 1 bahu
            new Vector3(-0.75f,  0.42f,  0.60f), // 2 bahu
            new Vector3(-0.80f,  0.28f, -0.55f), // 3 bahu
            new Vector3( 0.72f,  0.32f, -0.65f), // 4 bahu
            new Vector3( 1.05f, -0.55f,  0.55f), // 5 dasar
            new Vector3(-0.95f, -0.55f,  0.80f), // 6 dasar
            new Vector3(-1.00f, -0.55f, -0.75f), // 7 dasar
            new Vector3( 0.90f, -0.55f, -0.85f), // 8 dasar
        };
        int[] t =
        {
            0,2,1,  0,3,2,  0,4,3,  0,1,4,
            1,2,6,  1,6,5,  2,3,7,  2,7,6,
            3,4,8,  3,8,7,  4,1,5,  4,5,8,
            5,6,7,  5,7,8
        };
        // Split vertices per triangle for crisp flat-shaded rocky facets!
        var flatV = new Vector3[t.Length];
        var flatT = new int[t.Length];
        for (int i = 0; i < t.Length; i++) { flatV[i] = v[t[i]]; flatT[i] = i; }
        m.vertices = flatV;
        m.triangles = flatT;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static void EnsureMaterialsAndMeshes()
    {
        if (sMatsBuilt && matMountainSurface != null) return;
        facetedCragMesh = BuildFacetedCragMesh();

        // Pakai shader vertex color URP jika ada (sama seperti terrain utama) atau URP Lit dengan tekstur granit HD
        Shader vtxSh = Shader.Find("Eldara/VertexColorLit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Shader litSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        Texture2D rockTex = MakeRockTex(128, new Color(0.76f, 0.78f, 0.80f), new Color(1.00f, 1.00f, 1.00f));
        matMountainSurface = MakeMat(vtxSh, "M_Mtn_Surface_HD", Color.white, 0.16f, 0.04f, null, rockTex);
        matGranite         = MakeMat(litSh, "M_Mtn_Granite_HD", new Color(0.46f, 0.48f, 0.52f), 0.18f, 0.05f, null, rockTex);
        matDarkBasalt      = MakeMat(litSh, "M_Mtn_Basalt_HD",  new Color(0.24f, 0.26f, 0.30f), 0.22f, 0.08f, null, rockTex);
        matPortalFrame     = MakeMat(litSh, "M_Mtn_PortalFrame",new Color(0.18f, 0.20f, 0.26f), 0.35f, 0.22f, null, rockTex);
        matPortalVortex    = MakeMat(litSh, "M_Mtn_PortalVortex", new Color(0.20f, 0.88f, 1.00f, 0.85f), 0.90f, 0.10f, new Color(0.18f, 0.86f, 1.00f) * 2.8f);
        matExitVortex      = MakeMat(litSh, "M_Mtn_ExitVortex",   new Color(1.00f, 0.80f, 0.26f, 0.85f), 0.90f, 0.10f, new Color(1.00f, 0.74f, 0.20f) * 2.6f);
        matCaveWall        = MakeMat(litSh, "M_Mtn_CaveWall_HD",  new Color(0.22f, 0.23f, 0.27f), 0.18f, 0.06f, null, rockTex);
        matCaveFloor       = MakeMat(litSh, "M_Mtn_CaveFloor_HD", new Color(0.28f, 0.29f, 0.32f), 0.22f, 0.05f, null, rockTex);
        matGlowCrystal     = MakeMat(litSh, "M_Mtn_GlowCrys_HD",  new Color(0.32f, 0.88f, 1.00f), 0.90f, 0.15f, new Color(0.26f, 0.86f, 1.00f) * 2.6f);
        matTorchFlame      = MakeMat(litSh, "M_Mtn_TorchFlame_HD",new Color(1.00f, 0.72f, 0.20f), 0.85f, 0f,    new Color(1.00f, 0.62f, 0.12f) * 3.0f);
        sMatsBuilt = true;
    }

    private static Material MakeMat(Shader sh, string name, Color col, float smooth, float metal, Color? em = null, Texture2D tex = null)
    {
        var m = new Material(sh) { name = name, enableInstancing = true };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        if (tex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        if (em.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", em.Value);
        }
        return m;
    }

    private static Texture2D MakeRockTex(int s, Color cA, Color cB)
    {
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            float n = Mathf.PerlinNoise(x * 0.14f + 3.1f, y * 0.14f + 7.4f) * 0.60f
                    + Mathf.PerlinNoise(x * 0.40f + 1.9f, y * 0.40f + 4.2f) * 0.40f;
            px[y * s + x] = Color.Lerp(cA, cB, n);
        }
        tex.SetPixels(px); tex.Apply(true, false); return tex;
    }
}

/// <summary>Portal Goa Pegunungan (bisa dimasuki langsung dengan berjalan ke tirai portal maupun tekan [E]).</summary>
public class MountainCavePassage : Interactable
{
    public Vector3 destinationWorldPos;
    public bool isGoingDown = true;

    private static float lastWarpTime = -10f;

    public override void Interact(PlayerController player)
    {
        TryWarp(player);
    }

    private void OnTriggerEnter(Collider other)
    {
        var pc = other.GetComponent<PlayerController>() ?? other.GetComponentInParent<PlayerController>();
        if (pc != null) TryWarp(pc);
    }

    private void TryWarp(PlayerController pc)
    {
        if (pc == null || Time.time - lastWarpTime < 2.2f) return;
        lastWarpTime = Time.time;

        var cc = pc.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        pc.transform.position = destinationWorldPos;
        if (cc != null) cc.enabled = true;

        EldaraGameplayFx.SpawnBurst(destinationWorldPos + Vector3.up * 1.0f,
            isGoingDown ? new Color(0.22f, 0.90f, 1.00f) : new Color(1.00f, 0.80f, 0.26f), Color.white, 24, 4.6f, 0.12f, 0.65f);

        InventoryUI.ShowToast(isGoingDown
            ? "<color=#9BEBFF>⛏ Memasuki Goa Bawah Tanah Pegunungan Raksasa!</color> Waspadai Zombie & Skeleton!"
            : "<color=#FFE066>☀ Kembali ke Lereng Pegunungan Bebatuan!</color>");
    }
}

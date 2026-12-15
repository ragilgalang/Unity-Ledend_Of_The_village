using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Pohon Kelapa Pantai HD (Coconut Palm) — prosedural organik dengan:
/// - Batang melengkung beruas (ringed leaf-scar bark) + pangkal akar melebar tertanam dalam (anti-melayang)
/// - 14 pelepah daun kelapa 2 tingkat (5 tunas atas + 9 pelepah dewasa melengkung lebar)
///   dengan tulang pelepah (rachis) dan puluhan helai daun berlipat-V (V-folded feathered leaflets)
/// - Tandan 6–7 buah kelapa organik (campuran kelapa hijau segar & kelapa cokelat keemasan) menggantung di bawah mahkota
/// - Goyang angin pantai lembut (CoconutPalmWindSway) & otomatis meng-upgrade semua Tropical_Palm_Tree di scene!
/// </summary>
public class BeachCoconutPalmHD : MonoBehaviour
{
    private const int VariantCount = 3;

    private static Mesh[] trunkMeshes;
    private static Mesh[] frondMeshes;
    private static Mesh[] coconutMeshes;
    private static Vector3[] crownTips;

    private static Material matPalmBark;
    private static Material matPalmFrond;
    private static Material matCoconut;

    private static bool sAssetsBuilt;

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
        if (GameObject.Find("[BeachCoconutPalmHD_Upgrader]") != null) return;

        var host = new GameObject("[BeachCoconutPalmHD_Upgrader]");
        host.AddComponent<BeachCoconutPalmHD>();
    }

    /// <summary>Dipanggil oleh SceneSetupTool (Edit Mode) agar pohon kelapa pantai HD langsung terlihat di Scene View.</summary>
    public static void UpgradeAllNowInEditor()
    {
        EnsureAssets();
        int upgraded = 0;
        var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform t = allTransforms[i];
            if (t == null) continue;
            if (t.name == "Tropical_Palm_Tree" || t.name == "IslandPalmTree")
            {
                if (t.GetComponent<CoconutPalmUpgradedMarker>() != null) continue;
                int variant = Mathf.Abs(Mathf.RoundToInt(t.position.x * 7.3f + t.position.z * 13.7f)) % VariantCount;
                UpgradePalmTransform(t, variant);
                upgraded++;
            }
        }
        if (upgraded > 0)
            Debug.Log($"[BeachCoconutPalmHD] Upgraded {upgraded} beach coconut palm trees in Editor.");
    }

    private void Start()
    {
        StartCoroutine(UpgradeAllBeachPalmsRoutine());
    }

    private System.Collections.IEnumerator UpgradeAllBeachPalmsRoutine()
    {
        // Tunggu 2 frame agar ChunkRenderDistance & OceanBiomeEldaraUpgrader selesai menata scene
        yield return null;
        yield return null;

        EnsureAssets();

        int upgraded = 0;
        var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform t = allTransforms[i];
            if (t == null) continue;
            string n = t.name;
            if (n == "Tropical_Palm_Tree" || n == "IslandPalmTree")
            {
                var marker = t.GetComponent<CoconutPalmUpgradedMarker>();
                var mf = t.GetComponentInChildren<MeshFilter>(true);
                if (marker != null && mf != null && mf.sharedMesh != null) continue;
                int variant = Mathf.Abs(Mathf.RoundToInt(t.position.x * 7.3f + t.position.z * 13.7f)) % VariantCount;
                UpgradePalmTransform(t, variant);
                upgraded++;
            }
        }

        // Cache template HD langsung ke PlantedSapling agar bibit kelapa yang ditanam juga tumbuh jadi versi HD ini!
        var firstUpgraded = FindFirstObjectByType<CoconutPalmUpgradedMarker>();
        if (firstUpgraded != null)
            PlantedSapling.CacheTemplateFromTree(firstUpgraded.transform);

        if (upgraded > 0)
            Debug.Log($"[BeachCoconutPalmHD] Upgraded {upgraded} beach coconut palm trees to HD organic meshes.");
    }

    /// <summary>
    /// Meng-upgrade pohon kelapa lama (atau membuat pohon kelapa baru) menjadi versi HD organik lengkap.
    /// </summary>
    public static void UpgradePalmTransform(Transform root, int variant)
    {
        if (root == null) return;
        EnsureAssets();

        variant = Mathf.Abs(variant) % VariantCount;

        // Bersihkan child lama (batang/daun/bola kelapa lama)
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            if (Application.isPlaying) Destroy(root.GetChild(i).gameObject);
            else DestroyImmediate(root.GetChild(i).gameObject);
        }

        // Hapus MeshFilter/Renderer di root bila ada
        var rootMr = root.GetComponent<MeshRenderer>();
        if (rootMr != null) { if (Application.isPlaying) Destroy(rootMr); else DestroyImmediate(rootMr); }
        var rootMf = root.GetComponent<MeshFilter>();
        if (rootMf != null) { if (Application.isPlaying) Destroy(rootMf); else DestroyImmediate(rootMf); }

        Vector3 tip = crownTips[variant];

        // 1. Batang Kelapa Beruas HD
        var trunkGo = new GameObject("Trunk");
        trunkGo.transform.SetParent(root, false);
        trunkGo.AddComponent<MeshFilter>().sharedMesh = trunkMeshes[variant];
        var tMr = trunkGo.AddComponent<MeshRenderer>();
        tMr.sharedMaterial = matPalmBark;
        tMr.shadowCastingMode = ShadowCastingMode.On;
        tMr.receiveShadows = true;

        // 2. Mahkota 14 Pelepah Daun Kelapa Berhelai HD (pivot tepat di ujung batang agar bisa bergoyang angin)
        var frondGo = new GameObject("Canopy_Fronds");
        frondGo.transform.SetParent(root, false);
        frondGo.transform.localPosition = tip;
        frondGo.AddComponent<MeshFilter>().sharedMesh = frondMeshes[variant];
        var fMr = frondGo.AddComponent<MeshRenderer>();
        fMr.sharedMaterial = matPalmFrond;
        fMr.shadowCastingMode = ShadowCastingMode.TwoSided;
        fMr.receiveShadows = true;

        // 3. Tandan 6–7 Buah Kelapa Organik (hijau muda & cokelat keemasan) menggantung di pangkal pelepah
        var nutsGo = new GameObject("Coconut_Cluster_HD");
        nutsGo.transform.SetParent(frondGo.transform, false);
        nutsGo.AddComponent<MeshFilter>().sharedMesh = coconutMeshes[variant];
        var nMr = nutsGo.AddComponent<MeshRenderer>();
        nMr.sharedMaterial = matCoconut;
        nMr.shadowCastingMode = ShadowCastingMode.On;
        nMr.receiveShadows = true;

        // 4. Collider batang agar bisa ditebang (HarvestableWorldSystem) dan solid
        var col = root.GetComponent<CapsuleCollider>();
        if (col == null) col = root.gameObject.AddComponent<CapsuleCollider>();
        col.center = new Vector3(tip.x * 0.42f, tip.y * 0.46f, tip.z * 0.42f);
        col.radius = 0.34f;
        col.height = Mathf.Max(5.8f, tip.y);

        // 5. Goyang angin pantai lembut pada mahkota pelepah
        var sway = root.GetComponent<CoconutPalmWindSway>();
        if (sway == null) sway = root.gameObject.AddComponent<CoconutPalmWindSway>();
        sway.crownTransform = frondGo.transform;
        sway.phase = (root.position.x * 0.17f + root.position.z * 0.23f);

        if (root.GetComponent<CoconutPalmUpgradedMarker>() == null)
            root.gameObject.AddComponent<CoconutPalmUpgradedMarker>();
    }

    /// <summary>
    /// Membangun GameObject pohon kelapa HD baru (dipakai oleh OceanChunkDecorator untuk pulau-pulau laut).
    /// </summary>
    public static GameObject SpawnNewPalmTree(Transform parent, Vector3 localPos, Quaternion localRot, float scale, int variant)
    {
        EnsureAssets();
        var root = new GameObject("Tropical_Palm_Tree");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;
        root.transform.localRotation = localRot;
        root.transform.localScale = Vector3.one * scale;
        UpgradePalmTransform(root.transform, variant);
        return root;
    }

    public static void EnsureAssets()
    {
        if (sAssetsBuilt && trunkMeshes != null && trunkMeshes[0] != null && matPalmBark != null)
            return;

        BuildMaterials();

        trunkMeshes   = new Mesh[VariantCount];
        frondMeshes   = new Mesh[VariantCount];
        coconutMeshes = new Mesh[VariantCount];
        crownTips     = new Vector3[VariantCount];

        for (int v = 0; v < VariantCount; v++)
        {
            trunkMeshes[v]   = BuildRingedPalmTrunkMesh(v, out crownTips[v]);
            frondMeshes[v]   = BuildFeatheredPalmFrondsMesh(v);
            coconutMeshes[v] = BuildCoconutClusterMesh(v);
        }

        sAssetsBuilt = true;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  1. MATERIAL & TEKSTUR PROSEDURAL HD (256x256)
    // ═══════════════════════════════════════════════════════════════════════
    private static void BuildMaterials()
    {
        Shader litSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        // Tekstur Kulit Batang Kelapa Beruas (Horizontal Ringed Bark)
        Texture2D barkTex = MakePalmBarkTexture(256, 256);
        matPalmBark = new Material(litSh) { name = "M_BeachPalmBark_HD", enableInstancing = true };
        matPalmBark.SetTexture("_BaseMap", barkTex);
        matPalmBark.SetColor("_BaseColor", Color.white);
        matPalmBark.SetFloat("_Smoothness", 0.14f);
        matPalmBark.SetFloat("_Metallic", 0f);

        // Tekstur Pelepah Daun Kelapa Berserat Hijau Tropis Segar
        Texture2D frondTex = MakePalmFrondTexture(256, 256);
        matPalmFrond = new Material(litSh) { name = "M_BeachPalmFrond_HD", enableInstancing = true };
        matPalmFrond.SetTexture("_BaseMap", frondTex);
        matPalmFrond.SetColor("_BaseColor", Color.white);
        matPalmFrond.SetFloat("_Smoothness", 0.34f);
        matPalmFrond.SetFloat("_Metallic", 0f);
        matPalmFrond.SetFloat("_Cull", 0f); // Double-sided agar daun tetap padat dilihat dari bawah

        // Tekstur Buah Kelapa Organik (Campuran Hijau Segar & Cokelat Keemasan berserat)
        Texture2D cocoTex = MakeCoconutTexture(128, 128);
        matCoconut = new Material(litSh) { name = "M_BeachCoconut_HD", enableInstancing = true };
        matCoconut.SetTexture("_BaseMap", cocoTex);
        matCoconut.SetColor("_BaseColor", Color.white);
        matCoconut.SetFloat("_Smoothness", 0.42f);
        matCoconut.SetFloat("_Metallic", 0f);
    }

    private static Texture2D MakePalmBarkTexture(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "T_PalmBark_HD", wrapMode = TextureWrapMode.Repeat };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = y / (float)h;
            // Pola ruas horizontal khas pohon kelapa (10 cincin per tile)
            float ringPhase = (v * 10f) % 1f;
            float ringRidge = Mathf.Pow(1f - ringPhase, 2.2f);
            float ringCrease = ringPhase < 0.14f ? Mathf.Lerp(0.55f, 1.0f, ringPhase / 0.14f) : 1.0f;

            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w;
                float n1 = Mathf.PerlinNoise(u * 14f + 3.1f, v * 26f + 1.7f);
                float n2 = Mathf.PerlinNoise(u * 38f + 7.4f, v * 12f + 5.2f);
                float fiber = Mathf.Lerp(0.84f, 1.14f, n1 * 0.65f + n2 * 0.35f);

                Color baseCol = Color.Lerp(new Color(0.46f, 0.36f, 0.25f), new Color(0.64f, 0.54f, 0.40f), ringRidge * 0.65f + n1 * 0.35f);
                // Sedikit rona abu-abu pantai terkena matahari
                baseCol = Color.Lerp(baseCol, new Color(0.56f, 0.50f, 0.42f), 0.18f * n2);
                baseCol *= ringCrease * fiber;
                baseCol.a = 1f;
                px[y * w + x] = baseCol;
            }
        }
        tex.SetPixels(px);
        tex.Apply(true, false);
        return tex;
    }

    private static Texture2D MakePalmFrondTexture(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "T_PalmFrond_HD", wrapMode = TextureWrapMode.Clamp };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = y / (float)h; // 0 = pangkal pelepah, 1 = ujung daun
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w;
                float vein = 1f - Mathf.Abs(u - 0.5f) * 2f;
                float rib = Mathf.Pow(Mathf.Clamp01(vein), 6f);
                float streak = Mathf.PerlinNoise(u * 42f + 2.3f, v * 8f + 1.1f);

                // Gradasi hijau zamrud pekat di pangkal -> hijau tropis segar -> kuning-hijau cerah di ujung matahari
                Color cBase = Color.Lerp(new Color(0.14f, 0.44f, 0.12f), new Color(0.28f, 0.66f, 0.17f), v);
                Color cTip  = Color.Lerp(cBase, new Color(0.52f, 0.78f, 0.22f), Mathf.SmoothStep(0.55f, 1f, v) * 0.65f);
                // Tulang daun (lidi) berwarna hijau-kekuningan lebih cerah
                Color col = Color.Lerp(cTip, new Color(0.58f, 0.76f, 0.28f), rib * 0.55f);
                col *= Mathf.Lerp(0.88f, 1.12f, streak);
                col.a = 1f;
                px[y * w + x] = col;
            }
        }
        tex.SetPixels(px);
        tex.Apply(true, false);
        return tex;
    }

    private static Texture2D MakeCoconutTexture(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "T_Coconut_HD", wrapMode = TextureWrapMode.Repeat };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = y / (float)h;
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w;
                float streak = Mathf.PerlinNoise(u * 24f + 4.1f, v * 6f + 2.7f);
                // Bagian atas (kelopak) agak gelap kecokelatan, bagian tengah hijau-keemasan segar
                Color greenNut = Color.Lerp(new Color(0.24f, 0.50f, 0.14f), new Color(0.46f, 0.62f, 0.18f), streak);
                Color huskCap  = new Color(0.32f, 0.24f, 0.12f);
                Color col = v > 0.80f ? Color.Lerp(greenNut, huskCap, (v - 0.80f) / 0.20f) : greenNut;
                // Sedikit rona cokelat hangat di bagian bawah buah
                col = Color.Lerp(col, new Color(0.48f, 0.34f, 0.16f), (1f - v) * 0.35f);
                col.a = 1f;
                px[y * w + x] = col;
            }
        }
        tex.SetPixels(px);
        tex.Apply(true, false);
        return tex;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  2. MESH BATANG KELAPA MELENGKUNG BERUAS (RINGED TRUNK + ROOT FLARE)
    // ═══════════════════════════════════════════════════════════════════════
    private static Mesh BuildRingedPalmTrunkMesh(int variant, out Vector3 crownTip)
    {
        float height = variant == 0 ? 7.8f : (variant == 1 ? 8.8f : 7.0f);
        float leanX  = variant == 0 ? 1.85f : (variant == 1 ? 2.45f : -1.55f);
        float leanZ  = variant == 0 ? 0.55f : (variant == 1 ? -0.75f : 1.15f);

        const int segs = 26;
        const int sides = 10;
        var verts = new List<Vector3>((segs + 2) * (sides + 1));
        var uvs   = new List<Vector2>((segs + 2) * (sides + 1));
        var tris  = new List<int>(segs * sides * 6);

        Vector3 SampleCurve(float t)
        {
            // Mulai dari y = -1.15m di bawah tanah agar tidak pernah melayang di lereng pantai!
            float y = Mathf.Lerp(-1.15f, height, t);
            float bend = Mathf.Sin(t * Mathf.PI * 0.72f) * 0.65f + t * t * 0.55f;
            float sWave = Mathf.Sin(t * Mathf.PI * 1.35f) * 0.22f;
            return new Vector3(leanX * bend + sWave * 0.35f, y, leanZ * bend);
        }

        for (int i = 0; i <= segs; i++)
        {
            float t = i / (float)segs;
            Vector3 p = SampleCurve(t);
            Vector3 pNext = SampleCurve(Mathf.Min(1f, t + 0.02f));
            Vector3 pPrev = SampleCurve(Mathf.Max(0f, t - 0.02f));
            Vector3 tangent = (pNext - pPrev).normalized;
            Vector3 right = Vector3.Cross(tangent, Vector3.forward);
            if (right.sqrMagnitude < 0.001f) right = Vector3.Cross(tangent, Vector3.right);
            right.Normalize();
            Vector3 fwd = Vector3.Cross(right, tangent).normalized;

            // Akar melebar kuat di dasar, lalu ramping mulus, lalu sedikit menggembung di kerah mahkota (crownshaft)
            float baseFlare = t < 0.18f ? Mathf.Lerp(0.56f, 0.31f, t / 0.18f) : Mathf.Lerp(0.31f, 0.17f, (t - 0.18f) / 0.82f);
            float crownCollar = t > 0.90f ? Mathf.Sin(((t - 0.90f) / 0.10f) * Mathf.PI) * 0.065f : 0f;
            // Ruas cincin gergaji (sawtooth leaf scars) setiap segmen!
            float ringBump = (i > 2 && i < segs - 1) ? ((i % 2 == 0) ? 0.024f : -0.010f) : 0f;
            float rad = baseFlare + crownCollar + ringBump;

            for (int s = 0; s <= sides; s++)
            {
                float u = s / (float)sides;
                float a = u * Mathf.PI * 2f;
                // Akar sedikit bergelombang di bagian paling bawah
                float rootFlute = t < 0.16f ? (1f + Mathf.Sin(a * 5f + variant) * 0.12f * (1f - t / 0.16f)) : 1f;
                Vector3 dir = Mathf.Cos(a) * right + Mathf.Sin(a) * fwd;
                verts.Add(p + dir * (rad * rootFlute));
                uvs.Add(new Vector2(u * 2f, t * 3.2f));
            }
        }

        int stride = sides + 1;
        for (int i = 0; i < segs; i++)
        {
            for (int s = 0; s < sides; s++)
            {
                int a = i * stride + s;
                int b = a + 1;
                int c = a + stride;
                int d = c + 1;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
        }

        crownTip = SampleCurve(1f);

        var mesh = new Mesh { name = $"PalmTrunk_HD_v{variant}" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  3. MESH 14 PELEPAH DAUN KELAPA 3D BERHELAI (FEATHERED V-FOLDED FRONDS)
    // ═══════════════════════════════════════════════════════════════════════
    private static Mesh BuildFeatheredPalmFrondsMesh(int variant)
    {
        var verts = new List<Vector3>(3600);
        var uvs   = new List<Vector2>(3600);
        var tris  = new List<int>(4200);

        var rng = new System.Random(4217 + variant * 919);

        // Tingkat 1: 5 pelepah muda menjulang tinggi di bagian atas mahkota
        AddFrondTier(verts, uvs, tris, rng,
            count: 5,
            yawOffset: variant * 0.42f,
            lenMin: 2.55f, lenMax: 3.15f,
            riseAmp: 1.55f, droopAmp: 1.05f,
            yBase: 0.16f, leafletPairs: 14, maxLeafletLen: 0.62f);

        // Tingkat 2: 9 pelepah dewasa melengkung lebar anggun ke sekeliling
        AddFrondTier(verts, uvs, tris, rng,
            count: 9,
            yawOffset: variant * 0.42f + 0.35f,
            lenMin: 3.35f, lenMax: 4.15f,
            riseAmp: 1.15f, droopAmp: 2.35f,
            yBase: 0.02f, leafletPairs: 17, maxLeafletLen: 0.78f);

        var mesh = new Mesh { name = $"PalmFronds_HD_v{variant}" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void AddFrondTier(
        List<Vector3> verts, List<Vector2> uvs, List<int> tris, System.Random rng,
        int count, float yawOffset, float lenMin, float lenMax,
        float riseAmp, float droopAmp, float yBase, int leafletPairs, float maxLeafletLen)
    {
        for (int f = 0; f < count; f++)
        {
            float yaw = yawOffset + (f / (float)count) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.24f;
            float len = Mathf.Lerp(lenMin, lenMax, (float)rng.NextDouble());
            float rise = riseAmp * Mathf.Lerp(0.86f, 1.14f, (float)rng.NextDouble());
            float droop = droopAmp * Mathf.Lerp(0.88f, 1.15f, (float)rng.NextDouble());
            float roll = ((float)rng.NextDouble() - 0.5f) * 0.24f;

            Vector3 fwd = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            Vector3 right = new Vector3(-Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));

            Vector3 EvalSpine(float t)
            {
                float r = t * len;
                float y = yBase + Mathf.Sin(t * Mathf.PI * 0.78f) * rise - t * t * droop;
                return fwd * r + Vector3.up * y;
            }

            // A. Tulang tengah pelepah (Rachis) 3D tipis meruncing
            const int spineSegs = 10;
            int spineStart = verts.Count;
            for (int i = 0; i <= spineSegs; i++)
            {
                float t = i / (float)spineSegs;
                Vector3 p = EvalSpine(t);
                float halfW = Mathf.Lerp(0.062f, 0.014f, t);
                verts.Add(p - right * halfW + Vector3.up * 0.02f);
                verts.Add(p + right * halfW + Vector3.up * 0.02f);
                uvs.Add(new Vector2(0.45f, t));
                uvs.Add(new Vector2(0.55f, t));
            }
            for (int i = 0; i < spineSegs; i++)
            {
                int a = spineStart + i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }

            // B. Pasangan helai daun kelapa (V-folded individual pointed leaflets) di kiri & kanan tulang
            for (int pIdx = 0; pIdx < leafletPairs; pIdx++)
            {
                float t = Mathf.Lerp(0.14f, 0.97f, pIdx / (float)(leafletPairs - 1));
                Vector3 baseP = EvalSpine(t);
                Vector3 tang = (EvalSpine(Mathf.Min(1f, t + 0.04f)) - EvalSpine(Mathf.Max(0f, t - 0.04f))).normalized;
                Vector3 sideVec = Vector3.Cross(Vector3.up, tang);
                if (sideVec.sqrMagnitude < 0.001f) sideVec = right;
                sideVec.Normalize();
                Vector3 upVec = Vector3.Cross(tang, sideVec).normalized;

                // Profil panjang helai daun: pendek di pangkal, paling panjang di tengah, meruncing di ujung
                float env = Mathf.Sin(Mathf.Clamp01((t - 0.08f) / 0.92f) * Mathf.PI);
                float leafLen = maxLeafletLen * Mathf.Lerp(0.32f, 1.0f, Mathf.Pow(env, 0.72f));
                float leafW = Mathf.Lerp(0.095f, 0.055f, t);

                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 outDir = (sideVec * side * 0.86f + tang * 0.36f + upVec * (0.20f + roll * side)).normalized;
                    Vector3 midPt = baseP + outDir * (leafLen * 0.54f) + upVec * (leafLen * 0.08f);
                    // Ujung helai daun melengkung turun alami mengikuti gravitasi!
                    Vector3 tipPt = baseP + outDir * leafLen - Vector3.up * (leafLen * 0.42f);

                    Vector3 bLeft  = baseP - tang * (leafW * 0.5f);
                    Vector3 bRight = baseP + tang * (leafW * 0.5f);
                    Vector3 mLeft  = midPt - tang * (leafW * 0.62f) - Vector3.up * 0.025f;
                    Vector3 mRight = midPt + tang * (leafW * 0.62f) - Vector3.up * 0.025f;

                    int v0 = verts.Count;
                    verts.Add(bLeft);   uvs.Add(new Vector2(0.18f, t * 0.4f));
                    verts.Add(bRight);  uvs.Add(new Vector2(0.82f, t * 0.4f));
                    verts.Add(mLeft);   uvs.Add(new Vector2(0.10f, Mathf.Clamp01(t * 0.7f + 0.15f)));
                    verts.Add(mRight);  uvs.Add(new Vector2(0.90f, Mathf.Clamp01(t * 0.7f + 0.15f)));
                    verts.Add(tipPt);   uvs.Add(new Vector2(0.50f, Mathf.Clamp01(0.75f + t * 0.25f)));

                    // 3 segitiga membentuk helai daun runcing melengkung
                    tris.Add(v0 + 0); tris.Add(v0 + 2); tris.Add(v0 + 1);
                    tris.Add(v0 + 1); tris.Add(v0 + 2); tris.Add(v0 + 3);
                    tris.Add(v0 + 2); tris.Add(v0 + 4); tris.Add(v0 + 3);
                }
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  4. MESH TANDAN 6–7 BUAH KELAPA ORGANIK (3-LOBED OVOID COCONUTS)
    // ═══════════════════════════════════════════════════════════════════════
    private static Mesh BuildCoconutClusterMesh(int variant)
    {
        var verts = new List<Vector3>(700);
        var uvs   = new List<Vector2>(700);
        var tris  = new List<int>(1200);

        int count = variant == 1 ? 7 : 6;
        for (int c = 0; c < count; c++)
        {
            float ang = (c / (float)count) * Mathf.PI * 2f + variant * 0.55f;
            float ringR = (c % 2 == 0) ? 0.24f : 0.30f;
            float dropY = (c % 2 == 0) ? -0.26f : -0.40f;
            Vector3 center = new Vector3(Mathf.Cos(ang) * ringR, dropY, Mathf.Sin(ang) * ringR);
            Quaternion rot = Quaternion.Euler(Mathf.Sin(ang) * 14f, ang * Mathf.Rad2Deg, -Mathf.Cos(ang) * 14f);
            float sz = (c % 3 == 0) ? 0.165f : 0.145f;

            AddOrganicCoconut(verts, uvs, tris, center, rot, sz, sz * 1.24f);
        }

        var mesh = new Mesh { name = $"PalmCoconuts_HD_v{variant}" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void AddOrganicCoconut(
        List<Vector3> verts, List<Vector2> uvs, List<int> tris,
        Vector3 center, Quaternion rot, float radiusXZ, float radiusY)
    {
        const int rings = 6;
        const int slices = 9;
        int baseIdx = verts.Count;

        for (int r = 0; r <= rings; r++)
        {
            float v = r / (float)rings;
            float phi = v * Mathf.PI; // 0 = puncak atas, PI = ujung bawah agak runcing
            float sinP = Mathf.Sin(phi);
            float cosP = Mathf.Cos(phi);
            // Bentuk kelapa asli: agak bulat penuh di atas dan sedikit meruncing ke bawah
            float taper = Mathf.Lerp(1.06f, 0.84f, v);

            for (int s = 0; s <= slices; s++)
            {
                float u = s / (float)slices;
                float theta = u * Mathf.PI * 2f;
                // 3 tonjolan lembut khas kulit buah kelapa (3-lobed husked coconut)
                float lobe = 1f + Mathf.Cos(theta * 3f) * 0.065f * sinP;
                Vector3 local = new Vector3(
                    Mathf.Cos(theta) * sinP * radiusXZ * taper * lobe,
                    cosP * radiusY,
                    Mathf.Sin(theta) * sinP * radiusXZ * taper * lobe);

                verts.Add(center + rot * local);
                uvs.Add(new Vector2(u, 1f - v));
            }
        }

        int stride = slices + 1;
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < slices; s++)
            {
                int a = baseIdx + r * stride + s;
                int b = a + 1;
                int c = a + stride;
                int d = c + 1;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
        }
    }
}

/// <summary>Penanda agar pohon kelapa yang sudah di-upgrade tidak diproses ulang.</summary>
public class CoconutPalmUpgradedMarker : MonoBehaviour { }

/// <summary>Goyang angin laut lembut khusus mahkota pelepah pohon kelapa pantai.</summary>
public class CoconutPalmWindSway : MonoBehaviour
{
    public Transform crownTransform;
    public float phase;

    private void Update()
    {
        if (crownTransform == null || !NatureShaderSettings.IsMotionEnabled) return;
        float t = Time.time * 1.45f + phase;
        float sx = Mathf.Sin(t) * 2.6f + Mathf.Sin(t * 2.1f) * 0.9f;
        float sz = Mathf.Cos(t * 0.85f) * 2.2f;
        crownTransform.localRotation = Quaternion.Euler(sx, 0f, sz);
    }
}

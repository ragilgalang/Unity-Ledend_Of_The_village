using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Eldara;
using Eldara.AI.BehaviourTree;

/// <summary>
/// Integrasi penuh seluruh konten PaleGarden-Unity.zip ke Bioma Pale Garden di SampleScene:
/// - Menghapus seluruh pohon/semak Pale Garden lama (termasuk di chunk nonaktif ChunkRenderDistance).
/// - Pohon Induk (Great Pale Tree) di (-155, -245) dengan Jantung Getah bercahaya &amp; Lingkaran 12 Batu Tegak.
/// - Jalan batu berlentera menyala, Kolam Cermin (PaleWater.shader), 260 Pohon Pale Oak HD (batang kembar melilit,
///   daun cutout, lumut gantung, serta sebagian bermata/getah menyala).
/// - 10.000 rumpun Rumput Pucat, 950 Bunga Mata (Eyeblossoms: kuncup saat siang, mekar menyala oranye saat malam
///   mengikuti siklus siang/malam SampleScene!), 280 rumpun Jamur Pucat.
/// - 6 Penjaga Akar (Creaking-style Sentinel): hanya melangkah mendekat saat tidak dilihat kamera, membeku saat dipandang!
/// - Kabut tanah rendah (PaleMist.shader) &amp; partikel Serpihan Pucat melayang.
/// </summary>
public class PaleGardenEldaraUpgrader : MonoBehaviour
{
    public const string RootName = "--- PALE GARDEN HD (PALEGARDEN-UNITY) ---";
    public static readonly Vector2 GreatTreePosXZ = new Vector2(-155f, -245f);
    private static readonly Vector2 PaleVillageCenter = new Vector2(-240f, -298f);
    private static readonly Vector2 PondOffsetXZ = new Vector2(-28f, 6f);
    private const float ClearingRadius = 18f;

    private static PaleGardenEldaraUpgrader instance;

    private System.Random rng;
    private Transform root;
    private Shader lit;
    private Texture2D barkTex, groundTex;
    private Material bark, resin, eyes;

    private GameObject openFlowersObj, closedFlowersObj;
    private readonly List<Vector3> lightPos = new List<Vector3>(16);
    private readonly List<Color> lightColor = new List<Color>(16);
    private readonly List<float> lightRange = new List<float>(16);
    private readonly List<PaleCreakingHeart> allHearts = new List<PaleCreakingHeart>(12);
    private readonly List<Transform> paleOakTrees = new List<Transform>(270);
    private readonly List<EldaraPaleSentinel> activeSentinels = new List<EldaraPaleSentinel>(12);
    private Mesh sentinelBodyMesh, sentinelEyeMesh, treeHeartMesh;
    private Material treeHeartMat;
    private PlayerController cachedPlayer;
    private float autoSpawnTimer = 14f;
    private int sentinelSpawnCounter;
    private bool didLateSweep;
    private Vector3 paleRelicAltarPos;
    private bool rootMonstersSpawned;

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
        instance = go.AddComponent<PaleGardenEldaraUpgrader>();
        instance.UpgradePaleGarden();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private float R() => (float)rng.NextDouble();
    private float R(float a, float b) => Mathf.Lerp(a, b, R());

    private Vector3 InSphere()
    {
        Vector3 p;
        do p = new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f)); while (p.sqrMagnitude > 1f);
        return p;
    }

    public static float SampleGroundY(float x, float z)
    {
        var hits = Physics.RaycastAll(new Vector3(x, 140f, z), Vector3.down, 260f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = float.MinValue;
        for (int i = 0; i < hits.Length; i++)
        {
            var col = hits[i].collider;
            if (col == null || col is CapsuleCollider) continue;
            if (hits[i].point.y > bestY) bestY = hits[i].point.y;
        }
        if (bestY > float.MinValue + 1f) return bestY;
        Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float sy, out _);
        return sy;
    }

    private static float PathOffsetX(float localZ) => Mathf.Sin(localZ * 0.07f) * 8.5f * Mathf.Clamp01((-localZ - 8f) / 20f);
    private static bool IsOnGreatTreePath(float wx, float wz)
    {
        float lx = wx - GreatTreePosXZ.x;
        float lz = wz - GreatTreePosXZ.y;
        return lz < -ClearingRadius + 4f && lz > -78f && Mathf.Abs(lx - PathOffsetX(lz)) < 2.8f;
    }

    private void UpgradePaleGarden()
    {
        lit = Resources.Load<Shader>("PaleLit");
        var mistShader = Resources.Load<Shader>("PaleMist");
        var waterShader = Resources.Load<Shader>("PaleWater");
        if (lit == null || mistShader == null || waterShader == null)
        {
            Debug.LogWarning("[PaleGardenHD] Shader PaleLit / PaleMist / PaleWater belum ditemukan di Resources.");
            return;
        }

        rng = new System.Random(2121);
        lightPos.Clear(); lightColor.Clear(); lightRange.Clear();

        float gtY = SampleGroundY(GreatTreePosXZ.x, GreatTreePosXZ.y);
        transform.position = new Vector3(GreatTreePosXZ.x, gtY, GreatTreePosXZ.y);

        root = new GameObject("PaleGarden_World_HD").transform;
        root.SetParent(transform, false);
        root.position = Vector3.zero; // world-space container

        barkTex = PaleTextures.Bark();
        groundTex = PaleTextures.Ground();
        bark = Mat(barkTex, 3.5f);
        resin = Mat(null, 0f, 0f, 1.6f);
        eyes = Mat(null, 0f, 0f, 4f);

        // 1. Hapus semua pohon & semak Pale Garden lama (termasuk chunk nonaktif ChunkRenderDistance!)
        var legacySpots = new List<Vector3>(260);
        HideAllLegacyPaleFlora(legacySpots);

        // 2. Pohon Induk dengan Jantung Getah bercahaya + Lingkaran 12 Batu Tegak
        BuildGreatTree();

        // 3. Jalan batu berlentera menuju Pohon Induk + Kolam Cermin (PaleWater.shader)
        BuildPathAndStandingStones();
        BuildMirrorPond(new Material(waterShader));

        // 4. 260 Pohon Pale Oak HD (batang kembar melilit, lumut gantung, mata/getah menyala)
        BuildForest(legacySpots);

        // 5. 10.000 Rumput Pucat, 950 Bunga Mata (Eyeblossoms), 280 Jamur Pucat
        BuildGrass();
        BuildFlowers();
        BuildMushrooms();

        // 6. 6 Penjaga Akar (Creaking-style Sentinel)
        BuildSentinels();

        // 7. Kabut Tanah Rendah (PaleMist.shader) & Partikel Serpihan Pucat
        BuildMist(mistShader);
        BuildMotes();

        // Sinkronisasi awal global shader uniforms
        SyncPaleShaderUniforms();

        Debug.Log($"<color=#C8D6C8>[PaleGardenHD] Seluruh ekosistem PaleGarden-Unity.zip terpasang! Pohon Induk di ({GreatTreePosXZ.x:F0}, {GreatTreePosXZ.y:F0}), 260 Pale Oak HD, Bunga Mata, Kolam Cermin, &amp; 6 Penjaga Akar!</color>");
    }

    private void Update()
    {
        if (!didLateSweep)
        {
            didLateSweep = true;
            HideAllLegacyPaleFlora(null);
        }
        SyncPaleShaderUniforms();

        // Sistem auto-spawn Jantung Inti & Penjaga Akar otomatis di Bioma Pale Garden
        autoSpawnTimer -= Time.deltaTime;
        if (autoSpawnTimer <= 0f)
        {
            autoSpawnTimer = 20f;
            MaintainAutoCreakingSpawns();
        }

        // Trigger Ambush 4 Monster Akar Baru HD saat pemain mendekati Altar Relic Taman Pucat (<= 20m)!
        if (!rootMonstersSpawned && paleRelicAltarPos != Vector3.zero)
        {
            if (cachedPlayer == null) cachedPlayer = FindFirstObjectByType<PlayerController>();
            if (cachedPlayer != null && (cachedPlayer.transform.position - paleRelicAltarPos).sqrMagnitude <= 20f * 20f)
            {
                rootMonstersSpawned = true;
                SpawnPaleRelicRootMonsters();
            }
        }
    }

    private void SpawnPaleRelicRootMonsters()
    {
        Vector2[] offsets =
        {
            new Vector2( 0.0f, -6.5f), // Raja Monster Akar (Mini-Boss) di depan altar
            new Vector2(-6.8f, -1.5f), // Monster Akar kiri
            new Vector2( 6.8f, -1.5f), // Monster Akar kanan
            new Vector2( 0.0f,  5.5f), // Monster Akar belakang
        };

        for (int i = 0; i < offsets.Length; i++)
        {
            float sx = paleRelicAltarPos.x + offsets[i].x;
            float sz = paleRelicAltarPos.z + offsets[i].y;
            float sy = SampleGroundY(sx, sz);
            Vector3 pos = new Vector3(sx, sy, sz);

            PaleRootMonsterAI.Spawn(isBoss: i == 0, idx: i, worldPos: pos, homeAnchor: paleRelicAltarPos, barkMat: bark, glowMat: eyes, parent: root);
            EldaraGameplayFx.SpawnBurst(pos + Vector3.up * 1.1f,
                new Color(1.00f, 0.50f, 0.10f), new Color(0.46f, 0.44f, 0.40f), i == 0 ? 28 : 18, 4.2f, 0.12f, 0.8f);
        }

        InventoryUI.ShowToast("<color=#FF9933>🌿 RAJA & MONSTER AKAR MUNCUL DARI DALAM TANAH MELINDUNGI RELIC!</color>");
    }

    private void MaintainAutoCreakingSpawns()
    {
        if (cachedPlayer == null) cachedPlayer = FindFirstObjectByType<PlayerController>();
        if (cachedPlayer == null) return;

        Vector3 playerPos = cachedPlayer.transform.position;
        if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(playerPos.x, playerPos.z) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden)
            return;

        // Bersihkan referensi yang sudah hancur/mati
        for (int i = allHearts.Count - 1; i >= 0; i--)
            if (allHearts[i] == null || allHearts[i].IsDestroyed) allHearts.RemoveAt(i);
        for (int i = activeSentinels.Count - 1; i >= 0; i--)
            if (activeSentinels[i] == null || activeSentinels[i].IsMobDead) activeSentinels.RemoveAt(i);

        // 1. Jika jumlah Jantung Inti aktif < 5, tumbuhkan Jantung Inti baru secara otomatis di batang Pohon Pale Oak dekat pemain!
        if (allHearts.Count < 5 && paleOakTrees.Count > 0)
        {
            for (int attempt = 0; attempt < 25; attempt++)
            {
                Transform treeTr = paleOakTrees[rng.Next(paleOakTrees.Count)];
                if (treeTr == null || !treeTr.gameObject.activeInHierarchy) continue;
                if (treeTr.GetComponentInChildren<PaleCreakingHeart>() != null) continue;

                float distPlayer = Vector3.Distance(treeTr.position, playerPos);
                if (distPlayer < 16f || distPlayer > 68f) continue;

                bool tooCloseHeart = false;
                for (int h = 0; h < allHearts.Count; h++)
                    if (Vector3.Distance(allHearts[h].GetHeartWorldPos(), treeTr.position) < 22f) { tooCloseHeart = true; break; }
                if (tooCloseHeart) continue;

                var newHeart = EmbedHeartInPaleTree(treeTr);
                if (newHeart != null && activeSentinels.Count < 7)
                    SpawnSentinelForHeart(newHeart);
                break;
            }
        }

        // 2. Jika jumlah Penjaga Akar aktif < 6 dan masih ada Jantung Inti hidup, spawn Penjaga Akar baru otomatis!
        if (activeSentinels.Count < 6 && allHearts.Count > 0)
        {
            var chosenHeart = allHearts[rng.Next(allHearts.Count)];
            if (chosenHeart != null && !chosenHeart.IsDestroyed)
                SpawnSentinelForHeart(chosenHeart);
        }
    }

    private void SyncPaleShaderUniforms()
    {
        // Deteksi siang/malam dari arah matahari utama SampleScene agar Bunga Mata & kabut Pale Garden sinkron alami!
        float nightFactor = 0.65f;
        Light sun = RenderSettings.sun;
        if (sun != null)
        {
            float sunY = -sun.transform.forward.y; // > 0 saat siang, <= 0 saat malam
            nightFactor = Mathf.Clamp01(Mathf.InverseLerp(0.28f, -0.08f, sunY));
        }

        Color fog = Color.Lerp(new Color(0.56f, 0.59f, 0.58f), new Color(0.055f, 0.075f, 0.11f), nightFactor);
        Color zenith = Color.Lerp(new Color(0.38f, 0.42f, 0.45f), new Color(0.01f, 0.016f, 0.036f), nightFactor);

        Shader.SetGlobalColor("_PaleFogColor", fog);
        Shader.SetGlobalColor("_PaleZenith", zenith);
        Shader.SetGlobalVector("_PaleFog", new Vector4(Mathf.Lerp(0.007f, 0.012f, nightFactor), 1.8f, 0f, 0f));
        Shader.SetGlobalFloat("_PaleNight", nightFactor);

        var positions = new Vector4[16];
        var colors = new Vector4[16];
        float flicker = 0.92f + 0.08f * Mathf.PerlinNoise(Time.time * 3f, 0.3f);
        for (int i = 0; i < 16 && i < lightPos.Count; i++)
        {
            Vector3 p = lightPos[i];
            positions[i] = new Vector4(p.x, p.y, p.z, lightRange[i]);
            float k = Mathf.Lerp(0.55f, 2.35f, nightFactor) * flicker;
            colors[i] = new Vector4(lightColor[i].r * k, lightColor[i].g * k, lightColor[i].b * k, 1f);
        }
        Shader.SetGlobalVectorArray("_PaleLightPos", positions);
        Shader.SetGlobalVectorArray("_PaleLightColor", colors);

        // Bunga Mata (Eyeblossoms): mekar menyala oranye saat senja/malam, kuncup saat siang!
        bool isNight = nightFactor > 0.42f;
        if (openFlowersObj != null && openFlowersObj.activeSelf != isNight) openFlowersObj.SetActive(isNight);
        if (closedFlowersObj != null && closedFlowersObj.activeSelf == isNight) closedFlowersObj.SetActive(!isNight);
    }

    private void HideAllLegacyPaleFlora(List<Vector3> spots)
    {
        var activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid()) return;
        var roots = activeScene.GetRootGameObjects();
        for (int r = 0; r < roots.Length; r++)
        {
            var go = roots[r];
            if (go == null || go == gameObject) continue;
            string rn = go.name.ToLowerInvariant();
            if (rn.Contains("terrain") || rn.Contains("ocean") || rn.Contains("lake") ||
                rn.Contains("player") || rn.Contains("camera") || rn.Contains("canvas") ||
                rn.Contains("event") || rn.Contains("light") || rn.Contains("cloud") ||
                rn.Contains("weather") || rn.Contains("village") || rn.Contains("temple") ||
                rn.Contains("manager") || rn.Contains("audio") || rn.Contains("ui") ||
                rn.Contains("hud") || rn.Contains("sky") || rn.Contains("water") ||
                rn.Contains("sakura") || rn.Contains("shrine") || rn.Contains("dungeon") ||
                rn.Contains("goblin") || rn.Contains("swamp") || rn.Contains("desert") ||
                rn.Contains("palegarden-unity"))
                continue;

            HideLegacyRecursive(go.transform, spots);
        }
    }

    private static void HideLegacyRecursive(Transform parent, List<Vector3> spots)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform ch = parent.GetChild(i);
            if (ch == null) continue;
            string cn = ch.name.ToLowerInvariant();
            if (cn.Contains("pale_oakhd") || cn.Contains("pale_greattree")) continue;

            bool isFlora = cn.Contains("tree") || cn.Contains("oak") || cn.Contains("pale") ||
                           cn.Contains("bush") || cn.Contains("shrub") || cn.Contains("moss") || cn.Contains("eyeblossom");
            if (isFlora)
            {
                Vector3 p = ch.position;
                if (!Eldara.SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(p.x, p.z) &&
                    Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(p.x, p.z) == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden)
                {
                    if (spots != null && cn.Contains("tree") && Vector2.Distance(new Vector2(p.x, p.z), PaleVillageCenter) >= 26f)
                        spots.Add(p);
                    Destroy(ch.gameObject);
                    continue;
                }
            }
            if (ch.childCount > 0)
                HideLegacyRecursive(ch, spots);
        }
    }

    private Material Mat(Texture2D tex, float bump = 0f, float wind = 0f, float emission = 0f, float translucency = 0f)
    {
        var m = new Material(lit);
        m.SetTexture("_BaseMap", tex != null ? tex : Texture2D.whiteTexture);
        m.SetFloat("_Bump", bump);
        m.SetFloat("_Wind", wind);
        m.SetFloat("_Emission", emission);
        m.SetFloat("_Translucency", translucency);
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

    private void AddLight(Vector3 worldPos, Color c, float range)
    {
        if (lightPos.Count >= 16) return;
        lightPos.Add(worldPos); lightColor.Add(c); lightRange.Add(range);
    }

    private void Limb(PaleMesh md, Vector3 from, Vector3 to, float r0, float r1, int segments, float wobble, Color color)
    {
        Vector3 prev = from;
        float len = Vector3.Distance(from, to);
        for (int i = 1; i <= segments; i++)
        {
            float t = (float)i / segments;
            Vector3 p = Vector3.Lerp(from, to, t);
            if (i < segments) p += InSphere() * (len * wobble);
            md.Tube(prev, p, Mathf.Lerp(r0, r1, (float)(i - 1) / segments), Mathf.Lerp(r0, r1, t), color);
            prev = p;
        }
    }

    private void Canopy(PaleMesh leaves, PaleMesh moss, List<Vector3> lobes, int count, float spread, float cardSize, int strands)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 offset = InSphere();
            Vector3 p = lobes[rng.Next(lobes.Count)] + Vector3.Scale(offset, new Vector3(spread, spread * 0.45f, spread));
            float shade = Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(-1f, 1f, offset.y));
            Color tint = new Color(0.80f, 0.84f, 0.78f) * shade;
            Quaternion q = Quaternion.Euler(R(-65f, 65f), R(0f, 360f), R(-180f, 180f));
            float s = cardSize * R(0.7f, 1.2f);
            Vector3 n = (offset + Vector3.up * 0.8f).normalized;
            leaves.Card(p, q * Vector3.right * s, q * Vector3.up * s, n, tint, 0.35f, 0.55f);
        }
        for (int i = 0; i < strands; i++)
        {
            Vector3 p = lobes[rng.Next(lobes.Count)] + new Vector3(R(-spread, spread), R(-0.6f, -0.2f), R(-spread, spread)) * 0.85f;
            float len = R(0.5f, 1.8f);
            Vector3 right = Quaternion.Euler(0f, R(0f, 180f), 0f) * Vector3.right * R(0.25f, 0.5f);
            moss.Card(p - Vector3.up * len, right, Vector3.up * len, Vector3.up, new Color(0.74f, 0.78f, 0.72f), 1.2f, 0.1f);
        }
    }

    // ── 1. POHON INDUK & JANTUNG GETAH (CREAKING HEART) ──────────────────
    private void BuildGreatTree()
    {
        var w = new PaleMesh();
        var l = new PaleMesh();
        var m = new PaleMesh();
        var heart = new PaleMesh();
        Color pale = new Color(0.70f, 0.64f, 0.60f);
        var top = new Vector3(0f, 12f, 0f);

        for (int i = 0; i < 9; i++)
        {
            float a = -Mathf.PI / 2f + 0.55f + i * (Mathf.PI * 2f - 1.1f) / 8f;
            Vector3 from = new Vector3(Mathf.Cos(a) * 2.2f, -0.8f, Mathf.Sin(a) * 2.2f);
            Vector3 mid = new Vector3(Mathf.Cos(a + 0.5f) * 1.4f, 6f, Mathf.Sin(a + 0.5f) * 1.4f);
            Limb(w, from, mid, 0.85f, 0.6f, 6, 0.04f, pale * R(0.8f, 1.1f));
            Limb(w, mid, top + InSphere() * 0.6f, 0.6f, 0.4f, 4, 0.04f, pale);
            Vector3 rootEnd = from * R(2.6f, 4f); rootEnd.y = -1.2f;
            Limb(w, new Vector3(from.x, 1.3f, from.z), rootEnd, 0.55f, 0.06f, 4, 0.07f, pale * 0.9f);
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
        Canopy(l, m, lobes, 3200, 3.4f, 0.9f, 460);

        heart.Blob(new Vector3(0f, 3.2f, -0.2f), new Vector3(0.75f, 1f, 0.75f), 0.5f, new Color(1f, 0.42f, 0.06f), 18, 24);
        for (int i = 0; i < 14; i++)
        {
            Vector3 end = new Vector3(R(-1.6f, 1.6f), R(0.5f, 6.5f), R(-0.2f, 1.2f));
            Limb(heart, new Vector3(0f, 3.2f, -0.2f), end, 0.08f, 0.02f, 3, 0.1f, new Color(0.95f, 0.35f, 0.05f));
        }

        float gy = SampleGroundY(GreatTreePosXZ.x, GreatTreePosXZ.y);
        var tree = new GameObject("Pale_GreatTree_HD").transform;
        tree.SetParent(root, false);
        tree.position = new Vector3(GreatTreePosXZ.x, gy, GreatTreePosXZ.y);
        Spawn("BatangInduk", w.Build("BatangInduk_HD"), bark, tree);
        Spawn("DaunInduk", l.Build("DaunInduk_HD"), Mat(PaleTextures.Leaves(30), 0f, 0.14f, 0f, 0.7f), tree);
        Spawn("LumutInduk", m.Build("LumutInduk_HD"), Mat(PaleTextures.Strands(31, true), 0f, 0.25f, 0f, 0.8f), tree, false);
        var heartGo = Spawn("JantungGetah_GreatTree", heart.Build("JantungGetah_HD"), Mat(groundTex, 0f, 0f, 2.8f), tree, false);
        var heartComp = heartGo.AddComponent<PaleCreakingHeart>();
        heartComp.Initialize(isGreatHeart: true, maxHp: 140f, hitCenterLocal: new Vector3(0f, 2.3f, -0.45f), hitRadius: 1.85f);
        allHearts.Add(heartComp);

        // Collider batang di sisi belakang/samping saja agar rongga depan Jantung Getah bisa langsung dipukul pemain!
        var col = tree.gameObject.AddComponent<CapsuleCollider>();
        col.radius = 1.6f; col.height = 12f; col.center = new Vector3(0f, 6f, 1.4f);

        AddLight(tree.position + new Vector3(0f, 3.2f, -2f), new Color(1f, 0.45f, 0.12f), 20f);
        var heartLight = new GameObject("HeartPointLight").AddComponent<Light>();
        heartLight.transform.SetParent(heartGo.transform, false);
        heartLight.transform.localPosition = new Vector3(0f, 3.2f, -1.5f);
        heartLight.type = LightType.Point;
        heartLight.color = new Color(1f, 0.48f, 0.12f);
        heartLight.range = 20f;
        heartLight.intensity = 4.2f;
        heartLight.shadows = LightShadows.None;
        heartComp.heartLight = heartLight;

        // Altar Suci & Relic Taman Pucat ("relic_pale") di depan rongga Pohon Induk (terbuka setelah Jantung Inti dihancurkan!)
        BuildPaleRelicAltar(tree, heartComp);
    }

    private void BuildPaleRelicAltar(Transform greatTree, PaleCreakingHeart greatHeart)
    {
        Shader litSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (litSh == null) return;

        Material stoneM = new Material(litSh) { name = "M_PaleAltar_Stone" };
        Color sc = new Color(0.50f, 0.53f, 0.50f);
        if (stoneM.HasProperty("_BaseColor")) stoneM.SetColor("_BaseColor", sc); stoneM.color = sc;
        if (stoneM.HasProperty("_Smoothness")) stoneM.SetFloat("_Smoothness", 0.24f);
        if (groundTex != null) { if (stoneM.HasProperty("_BaseMap")) stoneM.SetTexture("_BaseMap", groundTex); stoneM.mainTexture = groundTex; }

        Material darkStoneM = new Material(litSh) { name = "M_PaleAltar_DarkStone" };
        Color dc = new Color(0.32f, 0.34f, 0.35f);
        if (darkStoneM.HasProperty("_BaseColor")) darkStoneM.SetColor("_BaseColor", dc); darkStoneM.color = dc;
        if (darkStoneM.HasProperty("_Smoothness")) darkStoneM.SetFloat("_Smoothness", 0.30f);
        if (groundTex != null) { if (darkStoneM.HasProperty("_BaseMap")) darkStoneM.SetTexture("_BaseMap", groundTex); darkStoneM.mainTexture = groundTex; }

        Material amberGlow = new Material(litSh) { name = "M_PaleRelic_Amber" };
        Color ac = new Color(1.00f, 0.54f, 0.14f);
        if (amberGlow.HasProperty("_BaseColor")) amberGlow.SetColor("_BaseColor", ac); amberGlow.color = ac;
        if (amberGlow.HasProperty("_Smoothness")) amberGlow.SetFloat("_Smoothness", 0.92f);
        amberGlow.EnableKeyword("_EMISSION");
        if (amberGlow.HasProperty("_EmissionColor")) amberGlow.SetColor("_EmissionColor", ac * 3.2f);

        Material silverTrim = new Material(litSh) { name = "M_PaleRelic_Silver" };
        Color tc = new Color(0.80f, 0.83f, 0.81f);
        if (silverTrim.HasProperty("_BaseColor")) silverTrim.SetColor("_BaseColor", tc); silverTrim.color = tc;
        if (silverTrim.HasProperty("_Smoothness")) silverTrim.SetFloat("_Smoothness", 0.68f);
        if (silverTrim.HasProperty("_Metallic")) silverTrim.SetFloat("_Metallic", 0.55f);

        // Hitung tinggi tanah persis di titik altar (Z = -5.4m di depan Pohon Induk) agar 100% menapak & tidak pernah melayang!
        float ax = greatTree.position.x;
        float az = greatTree.position.z - 5.4f;
        float ay = SampleGroundY(ax, az);

        var altar = new GameObject("PaleRelic_Altar_HD").transform;
        altar.SetParent(root, false);
        altar.position = new Vector3(ax, ay, az);
        paleRelicAltarPos = altar.position;

        void AltarBox(string n, Vector3 lp, Vector3 ls, Material m, bool col = true)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = n; g.transform.SetParent(altar, false);
            g.transform.localPosition = lp; g.transform.localScale = ls;
            g.GetComponent<Renderer>().sharedMaterial = m;
            if (!col) Destroy(g.GetComponent<Collider>());
        }

        // Fondasi dalam menancap ke tanah lereng (anti-melayang di segala sisi!)
        AltarBox("AltarFoundationDeep", new Vector3(0f, -1.25f, 0f), new Vector3(4.2f, 2.6f, 4.2f), darkStoneM, true);
        // Podium batu lumut pucat 2 tingkat bertangga
        AltarBox("AltarTier1",          new Vector3(0f,  0.14f, 0f), new Vector3(4.0f, 0.28f, 4.0f), stoneM, true);
        AltarBox("AltarTier2",          new Vector3(0f,  0.38f, 0f), new Vector3(2.9f, 0.24f, 2.9f), darkStoneM, true);
        // Pedestal tengah berukir + lis perak & garis cahaya oranye
        AltarBox("AltarPedestal",       new Vector3(0f,  0.90f, 0f), new Vector3(1.26f, 0.84f, 1.26f), stoneM, true);
        AltarBox("AltarRuneBand",       new Vector3(0f,  0.90f, 0f), new Vector3(1.30f, 0.14f, 1.30f), amberGlow, false);
        AltarBox("AltarCap",            new Vector3(0f,  1.38f, 0f), new Vector3(1.52f, 0.14f, 1.52f), silverTrim, false);

        // 4 pilar obor getah oranye mini di 4 sudut podium
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                AltarBox($"CornerPillar_{sx}_{sz}", new Vector3(sx * 1.65f, 0.72f, sz * 1.65f), new Vector3(0.36f, 1.10f, 0.36f), darkStoneM, true);
                AltarBox($"CornerCap_{sx}_{sz}",    new Vector3(sx * 1.65f, 1.30f, sz * 1.65f), new Vector3(0.46f, 0.10f, 0.46f), silverTrim, false);
                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = $"CornerEmber_{sx}_{sz}";
                orb.transform.SetParent(altar, false);
                orb.transform.localPosition = new Vector3(sx * 1.65f, 1.48f, sz * 1.65f);
                orb.transform.localScale = Vector3.one * 0.26f;
                Destroy(orb.GetComponent<Collider>());
                orb.GetComponent<Renderer>().sharedMaterial = amberGlow;
            }

        // Relic Taman Pucat melayang di atas pedestal
        var relicGo = new GameObject("PaleRelic_Pickup");
        relicGo.transform.SetParent(altar, false);
        relicGo.transform.localPosition = new Vector3(0f, 2.38f, 0f);
        var pickup = relicGo.AddComponent<PaleRelicPickup>();
        pickup.BuildVisuals(amberGlow, silverTrim, greatHeart);
        if (greatHeart != null) greatHeart.linkedRelic = pickup;
    }

    // ── 2. JALAN BATU BERLENTERA & LINGKARAN BATU TEGAK ──────────────────
    private void BuildPathAndStandingStones()
    {
        var stone = new PaleMesh();
        var glow = new PaleMesh();
        var post = new PaleMesh();

        for (float lz = -74f; lz < -ClearingRadius + 6f; lz += 1.35f)
        {
            float wx = GreatTreePosXZ.x + PathOffsetX(lz) + R(-0.5f, 0.5f);
            float wz = GreatTreePosXZ.y + lz;
            float wy = SampleGroundY(wx, wz);
            stone.Blob(new Vector3(wx, wy + 0.04f, wz), new Vector3(R(0.6f, 0.95f), 0.14f, R(0.45f, 0.65f)), 0.35f, new Color(0.55f, 0.57f, 0.55f));
        }

        for (int i = 0; i < 9; i++)
        {
            float lz = -ClearingRadius - i * 6.5f;
            float wx = GreatTreePosXZ.x + PathOffsetX(lz) + (i % 2 == 0 ? 2.6f : -2.6f);
            float wz = GreatTreePosXZ.y + lz;
            float wy = SampleGroundY(wx, wz);
            var b = new Vector3(wx, wy, wz);
            post.Tube(b + Vector3.down * 0.3f, b + Vector3.up * 1.7f, 0.14f, 0.09f, new Color(0.35f, 0.32f, 0.30f), 8);
            post.Blob(b + Vector3.up * 2.12f, new Vector3(0.3f, 0.1f, 0.3f), 0f, new Color(0.3f, 0.3f, 0.3f));
            glow.Blob(b + Vector3.up * 1.88f, new Vector3(0.17f, 0.2f, 0.17f), 0f, new Color(1f, 0.62f, 0.2f));
            AddLight(b + Vector3.up * 1.9f, new Color(1f, 0.55f, 0.18f), 8f);
        }

        // Lingkaran 12 batu tegak mengelilingi Pohon Induk
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI / 6f + Mathf.PI / 12f;
            float lx = Mathf.Cos(a) * 15f, lz = Mathf.Sin(a) * 15f;
            if (lz < -12f && Mathf.Abs(lx) < 5f) continue;
            float wx = GreatTreePosXZ.x + lx, wz = GreatTreePosXZ.y + lz;
            float wy = SampleGroundY(wx, wz);
            float h = R(0.95f, 2.2f);
            stone.Blob(new Vector3(wx, wy + h * 0.65f, wz), new Vector3(0.58f, h, 0.42f), 0.4f, new Color(0.50f, 0.54f, 0.50f));
        }

        Spawn("Pale_LanternPath_Stones", stone.Build("PaleJalanBatu"), Mat(groundTex, 3f));
        Spawn("Pale_LanternPosts", post.Build("PaleTiangLentera"), bark);
        Spawn("Pale_LanternGlows", glow.Build("PaleCahayaLentera"), Mat(null, 0f, 0f, 3f), null, false);
    }

    // ── 3. KOLAM CERMIN (PALEWATER.SHADER) ───────────────────────────────
    private void BuildMirrorPond(Material mat)
    {
        float px = GreatTreePosXZ.x + PondOffsetXZ.x;
        float pz = GreatTreePosXZ.y + PondOffsetXZ.y;
        float py = SampleGroundY(px, pz) + 0.14f;

        var md = new PaleMesh();
        const int sides = 40;
        var center = new Vector3(px, py, pz);
        md.Vertex(center, Vector3.up, Vector2.zero, Color.white);
        for (int i = 0; i <= sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            md.Vertex(center + new Vector3(Mathf.Cos(a) * 9.5f, 0f, Mathf.Sin(a) * 9.5f), Vector3.up, Vector2.zero, Color.white);
            if (i > 0) md.Triangle(0, i + 1, i);
        }
        Spawn("Pale_MirrorPond_HD", md.Build("PaleKolamCermin"), mat, null, false);
    }

    // ── 4. 260 POHON PALE OAK HD ─────────────────────────────────────────
    private void TreeVariant(out Mesh wood, out Mesh leaves, out Mesh moss)
    {
        var w = new PaleMesh();
        var l = new PaleMesh();
        var m = new PaleMesh();
        Color pale = new Color(0.62f, 0.57f, 0.55f);
        float height = R(4.8f, 7.2f);
        var top = new Vector3(R(-0.8f, 0.8f), height, R(-0.8f, 0.8f));
        Limb(w, new Vector3(0f, -0.6f, 0f), top, 0.52f, 0.30f, 5, 0.07f, pale);
        Limb(w, new Vector3(R(-0.4f, 0.4f), -0.4f, R(-0.4f, 0.4f)), top + InSphere() * 0.5f, 0.30f, 0.16f, 5, 0.09f, pale * 0.85f);

        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f + R(-0.3f, 0.3f);
            var end = new Vector3(Mathf.Cos(a) * R(1f, 2f), -0.55f, Mathf.Sin(a) * R(1f, 2f));
            Limb(w, new Vector3(0f, 0.6f, 0f), end, 0.22f, 0.03f, 2, 0.06f, pale);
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
        Canopy(l, m, lobes, 360, 1.9f, 0.62f, 52);
        wood = w.Build("PaleBatang"); leaves = l.Build("PaleDaun"); moss = m.Build("PaleLumut");
    }

    private void BuildForest(List<Vector3> legacySpots)
    {
        var leafMat = Mat(PaleTextures.Leaves(21), 0f, 0.14f, 0f, 0.7f);
        var mossMat = Mat(PaleTextures.Strands(22, true), 0f, 0.24f, 0f, 0.8f);
        var woods = new Mesh[6];
        var leaves = new Mesh[6];
        var moss = new Mesh[6];
        for (int i = 0; i < 6; i++) TreeVariant(out woods[i], out leaves[i], out moss[i]);

        // Tarik Mata & Getah hias lebih rapat ke pusat batang agar tidak pernah melayang di samping pohon miring!
        var face = new PaleMesh();
        face.Blob(new Vector3(-0.15f, 1.45f, 0.34f), new Vector3(0.09f, 0.05f, 0.06f), 0f, new Color(1f, 0.45f, 0.05f), 6, 8);
        face.Blob(new Vector3( 0.15f, 1.45f, 0.34f), new Vector3(0.09f, 0.05f, 0.06f), 0f, new Color(1f, 0.45f, 0.05f), 6, 8);
        var faceMesh = face.Build("PaleMata");

        var drop = new PaleMesh();
        for (int i = 0; i < 6; i++)
            drop.Blob(new Vector3(R(-0.16f, 0.16f), R(0.75f, 1.45f), 0.32f), Vector3.one * R(0.05f, 0.11f), 0.3f, new Color(0.95f, 0.45f, 0.08f), 6, 8);
        var resinMesh = drop.Build("PaleGetah");

        // Mesh & material Jantung Inti tertanam tepat di tengah batang (0, 1.35, 0) sehingga 100% menyatu & tidak melayang!
        var thMesh = new PaleMesh();
        thMesh.Blob(new Vector3(0f, 1.35f, 0f), new Vector3(0.58f, 0.74f, 0.58f), 0.25f, new Color(1f, 0.46f, 0.06f), 14, 18);
        treeHeartMesh = thMesh.Build("TreeCreakingHeart_Embedded");
        treeHeartMat = Mat(groundTex, 0f, 0f, 3.0f);

        var placed = new List<Vector3>(270);
        Vector2 pondCenter = GreatTreePosXZ + PondOffsetXZ;

        bool TryPlace(float wx, float wz)
        {
            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden) return false;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(wx, wz)) return false;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(wx, wz, 8f)) return false;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(wx, wz, 12f)) return false;
            var p2 = new Vector2(wx, wz);
            if (Vector2.Distance(p2, GreatTreePosXZ) < ClearingRadius + 2f) return false;
            if (Vector2.Distance(p2, PaleVillageCenter) < 26f) return false;
            if (Vector2.Distance(p2, pondCenter) < 12f) return false;
            if (IsOnGreatTreePath(wx, wz)) return false;

            float wy = SampleGroundY(wx, wz);
            if (wy < 0.4f) return false;
            var p = new Vector3(wx, wy, wz);
            for (int k = 0; k < placed.Count; k++)
                if ((placed[k] - p).sqrMagnitude < 7.2f * 7.2f) return false;

            placed.Add(p);
            int v = rng.Next(6);
            var trunk = Spawn($"Pale_OakHD_Tree_{placed.Count:D3}", woods[v], bark);
            trunk.transform.position = p;
            trunk.transform.rotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
            trunk.transform.localScale = Vector3.one * R(0.85f, 1.32f);
            Spawn("Daun", leaves[v], leafMat, trunk.transform);
            Spawn("Lumut", moss[v], mossMat, trunk.transform, false);
            var col = trunk.AddComponent<CapsuleCollider>();
            col.radius = 0.55f; col.height = 6.2f; col.center = Vector3.up * 3f;
            paleOakTrees.Add(trunk.transform);

            // Tanam 3 Jantung Inti (Creaking Heart) tersembunyi tertanam di tengah batang Pohon Pale Oak sekitar hutan
            float distToGreat = Vector2.Distance(p2, GreatTreePosXZ);
            if (allHearts.Count < 4 && distToGreat >= 24f && distToGreat <= 65f)
            {
                bool farFromOtherHearts = true;
                for (int h = 0; h < allHearts.Count; h++)
                    if (Vector3.Distance(allHearts[h].GetHeartWorldPos(), p) < 26f) { farFromOtherHearts = false; break; }

                if (farFromOtherHearts)
                    EmbedHeartInPaleTree(trunk.transform);
            }
            else if (R() < 0.12f) Spawn("Mata", faceMesh, eyes, trunk.transform, false);
            else if (R() < 0.14f) Spawn("Getah", resinMesh, resin, trunk.transform, false);
            return true;
        }

        for (int i = 0; i < legacySpots.Count && placed.Count < 260; i++)
            TryPlace(legacySpots[i].x, legacySpots[i].z);

        for (int attempt = 0; attempt < 3200 && placed.Count < 260; attempt++)
            TryPlace(R(-440f, 10f), R(-455f, -88f));
    }

    // ── 5. RUMPUT PUCAT, BUNGA MATA (EYEBLOSSOMS), & JAMUR PUCAT ─────────
    private void BuildGrass()
    {
        var mat = Mat(PaleTextures.Strands(23, false), 0f, 0.14f, 0f, 0.6f);
        var md = new PaleMesh();
        for (int i = 0; i < 10000; i++)
        {
            float wx = R(-410f, 0f);
            float wz = R(-440f, -95f);
            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden) continue;
            if (IsOnGreatTreePath(wx, wz)) continue;
            if (Vector2.Distance(new Vector2(wx, wz), PaleVillageCenter) < 22f) continue;

            float wy = SampleGroundY(wx, wz);
            if (wy < 0.3f) continue;
            var p = new Vector3(wx, wy, wz);
            float s = R(0.22f, 0.50f);
            Color tint = new Color(0.68f, 0.72f, 0.64f) * R(0.75f, 1.15f);
            float a = R(0f, 180f);
            for (int k = 0; k < 2; k++)
            {
                Vector3 right = Quaternion.Euler(0f, a + k * 90f, 0f) * Vector3.right * s;
                md.Card(p + Vector3.up * (s * 0.9f), right, Vector3.up * s, Vector3.up, tint, 0f, 1f);
            }
        }
        if (md.Count > 0) Spawn("Pale_Grass_HD", md.Build("PaleRumput"), mat, null, false);
    }

    private void BuildFlowers()
    {
        var stems = new PaleMesh();
        var open = new PaleMesh();
        var closed = new PaleMesh();
        Vector2 cluster = GreatTreePosXZ;

        for (int i = 0; i < 950; i++)
        {
            if (i % 9 == 0)
            {
                if (i % 27 == 0)
                {
                    float a = R(0f, 6.28f), r = R(5f, 15f);
                    cluster = GreatTreePosXZ + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                }
                else cluster = new Vector2(R(-380f, -10f), R(-420f, -100f));
            }
            float wx = cluster.x + R(-1.8f, 1.8f), wz = cluster.y + R(-1.8f, 1.8f);
            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden) continue;

            float wy = SampleGroundY(wx, wz);
            if (wy < 0.3f) continue;
            var p = new Vector3(wx, wy, wz);
            float h = R(0.26f, 0.56f);
            var head = p + new Vector3(R(-0.06f, 0.06f), h, R(-0.06f, 0.06f));
            stems.Tube(p, head, 0.015f, 0.01f, new Color(0.40f, 0.43f, 0.36f), 4);
            Quaternion q = Quaternion.Euler(R(-20f, 20f), R(0f, 360f), R(-20f, 20f));
            float s = R(0.11f, 0.18f);
            open.Card(head, q * Vector3.right * s, q * Vector3.forward * s, Vector3.up, Color.white, 0f, 0f);
            closed.Blob(head, new Vector3(0.045f, 0.075f, 0.045f), 0f, new Color(0.62f, 0.62f, 0.60f), 5, 6);
        }

        if (stems.Count > 0) Spawn("Pale_Eyeblossom_Stems", stems.Build("BatangBungaMata"), Mat(null), null, false);
        if (open.Count > 0) openFlowersObj = Spawn("Pale_Eyeblossom_Open", open.Build("BungaMataMekar"), Mat(PaleTextures.Eyeblossom(), 0f, 0f, 2.2f), null, false);
        if (closed.Count > 0) closedFlowersObj = Spawn("Pale_Eyeblossom_Closed", closed.Build("BungaMataKuncup"), Mat(null), null, false);
    }

    private void BuildMushrooms()
    {
        var md = new PaleMesh();
        for (int i = 0; i < 280; i++)
        {
            float wx = R(-390f, -5f), wz = R(-430f, -95f);
            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden) continue;
            if (IsOnGreatTreePath(wx, wz)) continue;

            int n = rng.Next(2, 6);
            for (int k = 0; k < n; k++)
            {
                float x = wx + R(-0.5f, 0.5f), z = wz + R(-0.5f, 0.5f);
                var b = new Vector3(x, SampleGroundY(x, z), z);
                float h = R(0.10f, 0.34f);
                md.Tube(b, b + Vector3.up * h, 0.035f, 0.025f, new Color(0.80f, 0.78f, 0.72f), 6);
                md.Blob(b + Vector3.up * h, new Vector3(h * 0.6f, h * 0.3f, h * 0.6f), 0.15f, new Color(0.86f, 0.84f, 0.80f), 6, 10);
            }
        }
        if (md.Count > 0) Spawn("Pale_Mushrooms_HD", md.Build("PaleJamur"), Mat(null, 0f, 0f, 0.16f), null, false);
    }

    // ── 6. 6 PENJAGA AKAR (CREAKING-STYLE SENTINEL) ──────────────────────
    private void BuildSentinels()
    {
        var w = new PaleMesh();
        var glow = new PaleMesh();
        Color wood = new Color(0.52f, 0.47f, 0.44f);
        for (int side = -1; side <= 1; side += 2)
        {
            Limb(w, new Vector3(side * 0.45f, 0f, 0f), new Vector3(side * 0.2f, 1.5f, 0f), 0.11f, 0.17f, 3, 0.08f, wood);
            Limb(w, new Vector3(side * 0.3f, 2.55f, 0f), new Vector3(side * 0.95f, 0.8f, 0.3f), 0.14f, 0.04f, 4, 0.1f, wood);
            Vector3 tip = new Vector3(side * 0.85f, 3.9f, -0.1f);
            Limb(w, new Vector3(side * 0.15f, 3.1f, 0f), tip, 0.08f, 0.025f, 3, 0.08f, wood);
            Limb(w, new Vector3(side * 0.5f, 3.5f, 0f), new Vector3(side * 0.45f, 4.1f, 0f), 0.04f, 0.01f, 2, 0.05f, wood);
            glow.Blob(new Vector3(side * 0.09f, 3.02f, 0.25f), new Vector3(0.055f, 0.03f, 0.03f), 0f, new Color(1f, 0.5f, 0.05f), 6, 8);
        }
        Limb(w, new Vector3(0f, 1.4f, 0f), new Vector3(0f, 2.6f, 0.05f), 0.22f, 0.34f, 3, 0.05f, wood);
        w.Blob(new Vector3(0f, 3f, 0.03f), new Vector3(0.26f, 0.36f, 0.24f), 0.3f, wood);
        glow.Blob(new Vector3(0f, 2.2f, 0.33f), new Vector3(0.09f, 0.16f, 0.05f), 0.4f, new Color(1f, 0.4f, 0.05f), 6, 8);

        sentinelBodyMesh = w.Build("PenjagaAkar_Body");
        sentinelEyeMesh = glow.Build("PenjagaAkar_Mata");

        for (int i = 0; i < 6; i++)
        {
            PaleCreakingHeart heart = allHearts.Count > 0 ? allHearts[i % allHearts.Count] : null;
            SpawnSentinelForHeart(heart);
        }
    }

    private PaleCreakingHeart EmbedHeartInPaleTree(Transform trunkTr)
    {
        if (trunkTr == null || treeHeartMesh == null || treeHeartMat == null) return null;
        var hGo = Spawn($"JantungGetah_Tree_{allHearts.Count}", treeHeartMesh, treeHeartMat, trunkTr, false);
        var hComp = hGo.AddComponent<PaleCreakingHeart>();
        // Tepat di pusat batang (0, 1.35, 0) dengan SphereCollider 0.74m (lebih luar dari CapsuleCollider batang 0.55m) agar langsung terbidik!
        hComp.Initialize(isGreatHeart: false, maxHp: 85f, hitCenterLocal: new Vector3(0f, 1.35f, 0f), hitRadius: 0.74f);
        var hl = new GameObject("TreeHeartLight").AddComponent<Light>();
        hl.transform.SetParent(hGo.transform, false);
        hl.transform.localPosition = new Vector3(0f, 1.35f, 0f);
        hl.type = LightType.Point; hl.color = new Color(1f, 0.48f, 0.10f); hl.range = 10f; hl.intensity = 2.6f; hl.shadows = LightShadows.None;
        hComp.heartLight = hl;
        allHearts.Add(hComp);
        return hComp;
    }

    private EldaraPaleSentinel SpawnSentinelForHeart(PaleCreakingHeart heart)
    {
        if (sentinelBodyMesh == null || sentinelEyeMesh == null) return null;
        Vector3 anchor = heart != null ? heart.GetHeartWorldPos() : new Vector3(GreatTreePosXZ.x, 0f, GreatTreePosXZ.y);
        float a = R(0f, Mathf.PI * 2f);
        float rad = heart != null && !heart.isGreatHeart ? R(9f, 17f) : R(20f, 36f);
        float wx = anchor.x + Mathf.Cos(a) * rad;
        float wz = anchor.z + Mathf.Sin(a) * rad;
        float wy = SampleGroundY(wx, wz);

        sentinelSpawnCounter++;
        var go = Spawn($"Pale_Sentinel_HD_{sentinelSpawnCounter:D2}", sentinelBodyMesh, bark);
        go.transform.position = new Vector3(wx, wy, wz);
        go.transform.rotation = Quaternion.LookRotation(new Vector3(anchor.x - wx, 0f, anchor.z - wz).normalized);
        Spawn("Mata", sentinelEyeMesh, eyes, go.transform, false);
        var col = go.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 1.7f, 0f); col.radius = 0.52f; col.height = 3.5f;
        var sentinel = go.AddComponent<EldaraPaleSentinel>();
        sentinel.BindHeart(heart);
        activeSentinels.Add(sentinel);
        return sentinel;
    }

    // ── 7. KABUT TANAH (PALEMIST.SHADER) & SERPIHAN PUCAT ────────────────
    private void BuildMist(Shader shader)
    {
        float baseY = SampleGroundY(GreatTreePosXZ.x, GreatTreePosXZ.y);
        var md = new PaleMesh();
        for (int layer = 0; layer < 4; layer++)
        {
            float y = baseY + 0.35f + layer * 0.55f;
            const float half = 120f;
            int i = md.Count;
            md.Vertex(new Vector3(GreatTreePosXZ.x - half, y, GreatTreePosXZ.y - half), Vector3.up, Vector2.zero, Color.white);
            md.Vertex(new Vector3(GreatTreePosXZ.x + half, y, GreatTreePosXZ.y - half), Vector3.up, Vector2.zero, Color.white);
            md.Vertex(new Vector3(GreatTreePosXZ.x + half, y, GreatTreePosXZ.y + half), Vector3.up, Vector2.zero, Color.white);
            md.Vertex(new Vector3(GreatTreePosXZ.x - half, y, GreatTreePosXZ.y + half), Vector3.up, Vector2.zero, Color.white);
            md.Triangle(i, i + 2, i + 1);
            md.Triangle(i, i + 3, i + 2);
        }
        Spawn("Pale_GroundMist_HD", md.Build("PaleKabut"), new Material(shader), null, false);
    }

    private void BuildMotes()
    {
        var go = new GameObject("Pale_Motes_HD");
        go.transform.SetParent(root, false);
        go.transform.position = new Vector3(GreatTreePosXZ.x, SampleGroundY(GreatTreePosXZ.x, GreatTreePosXZ.y) + 5.5f, GreatTreePosXZ.y);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 16f;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = 16f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
        main.maxParticles = 4000;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 240f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(220f, 10f, 220f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 0.3f;

        var mote = new PaleMesh();
        mote.Blob(Vector3.zero, Vector3.one * 0.5f, 0f, Color.white, 4, 6);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = mote.Build("PaleSerpih");
        r.enableGPUInstancing = false;
        r.sharedMaterial = Mat(null, 0f, 0f, 0.95f);
        r.shadowCastingMode = ShadowCastingMode.Off;
        ps.Play();
    }
}

/// <summary>
/// Jantung Inti (Creaking Heart) yang tersembunyi di dalam batang Pohon Pale Garden:
/// - Cara menghancurkannya seperti menebang pohon di Minecraft: arahkan kursor &amp; TAHAN KLIK KIRI (lebih cepat pakai Kapak!).
/// - Selama tombol ditekan/ditahan, partikel cahaya oranye mengalir terus-menerus dari Jantung Inti menuju
///   Penjaga Akar (EldaraPaleSentinel) yang terhubung sebagai penanda monster mana yang akan mati!
/// - Begitu progres 100%, Jantung Inti hancur &amp; seluruh Penjaga Akar yang terhubung langsung musnah!
/// </summary>
public class PaleCreakingHeart : MonoBehaviour
{
    public bool isGreatHeart;
    public float maxHealth = 85f;
    public Light heartLight;
    public PaleRelicPickup linkedRelic;
    public bool IsDestroyed { get; private set; }

    private Vector3 hitCenterLocal;
    private SphereCollider hitCol;
    private readonly List<EldaraPaleSentinel> linkedSentinels = new List<EldaraPaleSentinel>();

    private bool isLookedAt;
    private bool isMining;
    private float mineProgress;
    private float trailEmitTimer;
    private float chipFxTimer;
    private static PaleCreakingHeart activeFocusedHeart;
    private static GUIStyle titleStyle, hintStyle;
    private static Texture2D whiteTex;

    public void Initialize(bool isGreatHeart, float maxHp, Vector3 hitCenterLocal, float hitRadius)
    {
        this.isGreatHeart = isGreatHeart;
        this.maxHealth = maxHp;
        this.hitCenterLocal = hitCenterLocal;

        hitCol = gameObject.AddComponent<SphereCollider>();
        hitCol.center = hitCenterLocal;
        hitCol.radius = hitRadius;
    }

    public void RegisterSentinel(EldaraPaleSentinel s)
    {
        if (s != null && !linkedSentinels.Contains(s)) linkedSentinels.Add(s);
    }

    public Vector3 GetHeartWorldPos() => transform.TransformPoint(hitCenterLocal);

    private void OnDisable()
    {
        if (activeFocusedHeart == this) activeFocusedHeart = null;
        // Jika Pohon Induk/Pale Oak ditebang langsung oleh sistem tebang pohon, otomatis hancurkan Jantung Inti & buka segel Relic!
        if (!IsDestroyed && Application.isPlaying && gameObject.scene.isLoaded)
            DestroyHeart();
    }

    private void OnDestroy()
    {
        if (activeFocusedHeart == this) activeFocusedHeart = null;
    }

    private void Update()
    {
        if (IsDestroyed)
        {
            if (activeFocusedHeart == this) activeFocusedHeart = null;
            return;
        }

        isLookedAt = false;
        isMining = false;

        Camera cam = Camera.main;
        if (cam != null && hitCol != null)
        {
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (Physics.Raycast(ray, out RaycastHit hit, 5.8f, ~0, QueryTriggerInteraction.Ignore) && hit.collider == hitCol)
            {
                isLookedAt = true;
                activeFocusedHeart = this;

                bool holdLeft = Mouse.current != null && Mouse.current.leftButton.isPressed;
                if (holdLeft)
                {
                    isMining = true;
                    string heldId = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;
                    bool hasAxe = !string.IsNullOrEmpty(heldId) && EldaraMinecraftCatalog.IsAxe(heldId);
                    float duration = hasAxe
                        ? EldaraMinecraftCatalog.GetAxeChopDuration(heldId) * (isGreatHeart ? 1.65f : 1.15f)
                        : (isGreatHeart ? 4.2f : 2.85f);
                    duration = Mathf.Max(0.45f, duration);

                    mineProgress += Time.deltaTime / duration;

                    // Getar halus saat sedang ditebang
                    transform.localPosition = new Vector3(
                        Random.Range(-0.045f, 0.045f),
                        Random.Range(-0.035f, 0.035f),
                        Random.Range(-0.045f, 0.045f));

                    // Percikan getah oranye saat menebang
                    chipFxTimer -= Time.deltaTime;
                    if (chipFxTimer <= 0f)
                    {
                        chipFxTimer = 0.22f;
                        EldaraGameplayFx.SpawnBurst(GetHeartWorldPos(),
                            new Color(1.00f, 0.52f, 0.08f), new Color(1.00f, 0.85f, 0.26f), 8, 2.8f, 0.09f, 0.42f);
                    }

                    // PARTIKEL PENANDA: alirkan bola cahaya oranye dari Jantung Inti -> Penjaga Akar yang terhubung!
                    trailEmitTimer -= Time.deltaTime;
                    if (trailEmitTimer <= 0f)
                    {
                        trailEmitTimer = 0.16f;
                        EmitLinkTrailsToSentinels();
                    }

                    if (mineProgress >= 1f)
                    {
                        DestroyHeart();
                        return;
                    }
                }
            }
        }

        if (!isLookedAt && activeFocusedHeart == this)
            activeFocusedHeart = null;

        if (!isMining)
        {
            mineProgress = Mathf.MoveTowards(mineProgress, 0f, Time.deltaTime * 2.5f);
            if (transform.localPosition != Vector3.zero)
                transform.localPosition = Vector3.zero;
        }
    }

    private void EmitLinkTrailsToSentinels()
    {
        Vector3 heartPos = GetHeartWorldPos();
        for (int i = 0; i < linkedSentinels.Count; i++)
        {
            var s = linkedSentinels[i];
            if (s == null || s.IsMobDead) continue;
            CreakingResinTrail.Spawn(heartPos, s.transform.position + Vector3.up * 2.1f, delay: 0f);
        }
    }

    private void DestroyHeart()
    {
        IsDestroyed = true;
        if (activeFocusedHeart == this) activeFocusedHeart = null;
        if (hitCol != null) hitCol.enabled = false;
        if (heartLight != null) heartLight.enabled = false;
        transform.localPosition = Vector3.zero;

        Vector3 wp = GetHeartWorldPos();
        EldaraGameplayFx.SpawnBurst(wp,
            new Color(1.00f, 0.45f, 0.05f), new Color(0.85f, 0.82f, 0.78f), 42, 5.6f, 0.14f, 0.95f);

        // Semua Penjaga Akar yang terhubung ke Jantung Inti ini langsung hancur/mati seperti di Minecraft!
        int killed = 0;
        for (int i = 0; i < linkedSentinels.Count; i++)
        {
            if (linkedSentinels[i] != null && !linkedSentinels[i].IsMobDead)
            {
                linkedSentinels[i].ShatterFromHeartBreak();
                killed++;
            }
        }

        if (Inventory.Instance != null)
        {
            Inventory.Instance.Add("wood", isGreatHeart ? 6 : 3, showToast: false);
            Inventory.Instance.Add("gold_ingot", isGreatHeart ? 3 : 1, showToast: false);
        }
        HotbarHUD.AddExperience(isGreatHeart ? 180f : 90f);
        InventoryUI.ShowToast($"<color=#FF9933>🔥 Jantung Inti Pohon Pale hancur!</color> ({killed} Penjaga Akar musnah! +{(isGreatHeart ? 180 : 90)} XP)");

        if (linkedRelic != null) linkedRelic.OnSealBroken();

        var mr = GetComponent<MeshRenderer>();
        if (mr != null) mr.enabled = false;
    }

    private void OnGUI()
    {
        if (IsDestroyed || activeFocusedHeart != this || !isLookedAt) return;
        if (whiteTex == null) { whiteTex = Texture2D.whiteTexture; }
        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 16,
                fontStyle = FontStyle.Bold
            };
            titleStyle.normal.textColor = new Color(1.00f, 0.76f, 0.30f);
        }
        if (hintStyle == null)
        {
            hintStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 13
            };
            hintStyle.normal.textColor = new Color(0.95f, 0.96f, 0.98f);
        }

        float w = 390f, h = isMining ? 74f : 56f;
        float x = (Screen.width - w) * 0.5f;
        float y = Screen.height * 0.56f;

        Color prev = GUI.color;
        GUI.color = new Color(0.06f, 0.05f, 0.05f, 0.78f);
        GUI.DrawTexture(new Rect(x, y, w, h), whiteTex);
        GUI.color = prev;

        string title = isGreatHeart ? "Jantung Inti Pohon Induk" : "Jantung Inti Pohon Pale";
        GUI.Label(new Rect(x, y + 6f, w, 22f), title, titleStyle);

        string heldId = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;
        bool hasAxe = !string.IsNullOrEmpty(heldId) && EldaraMinecraftCatalog.IsAxe(heldId);
        string hint = isMining
            ? "Menghancurkan Jantung Inti... (Partikel oranye menandai Penjaga Akar!)"
            : (hasAxe ? "[Tahan Klik Kiri] Tebang Jantung Inti dengan Kapak (Cepat!)"
                      : "[Tahan Klik Kiri] Hancurkan Jantung Inti (Lebih cepat dengan Kapak)");
        GUI.Label(new Rect(x, y + 28f, w, 20f), hint, hintStyle);

        if (isMining || mineProgress > 0.01f)
        {
            float bw = w - 36f, bh = 10f, bx = x + 18f, by = y + 54f;
            GUI.color = new Color(0.18f, 0.14f, 0.12f, 0.95f);
            GUI.DrawTexture(new Rect(bx, by, bw, bh), whiteTex);
            GUI.color = new Color(1.00f, 0.54f, 0.10f, 1f);
            GUI.DrawTexture(new Rect(bx, by, bw * Mathf.Clamp01(mineProgress), bh), whiteTex);
            GUI.color = prev;
        }
    }
}

/// <summary>
/// Penjaga Akar (The Creaking ala Minecraft Pale Garden):
/// - Membeku menjadi patung saat dipandang kamera, dan mengendap + menyerang saat kamu membelakanginya!
/// - KEBAL terhadap serangan langsung selama Jantung Inti (PaleCreakingHeart) di Pohon Pale masih hidup;
///   setiap pukulan justru memancarkan jejak bola cahaya oranye menuju lokasi Pohon yang menyembunyikan Jantung Inti!
/// - Menggunakan Behaviour Tree (Eldara.AI.BehaviourTree), HostileMobBase, &amp; IDamageable.
/// </summary>
public class EldaraPaleSentinel : HostileMobBase, IDamageable
{
    public float speed = 4.2f;
    public float wakeDistance = 42f;
    public float attackRange = 3.2f;
    public float attackDamage = 14f;
    public float attackCooldown = 1.35f;

    [Header("Status Behaviour Tree (Debug)")]
    [SerializeField] private string currentActiveBranch = "IdleWait";

    private PaleCreakingHeart linkedHeart;
    private BTNode rootBT;
    private Transform playerTr;
    private Health playerHealth;
    private bool isDead;
    private float attackTimer, rattleTimer, lastHintTime = -10f;
    private float frameDt, frameDist;
    private bool frameSeen, frameCanTarget;

    public override bool IsMobDead => isDead;

    public void BindHeart(PaleCreakingHeart heart)
    {
        linkedHeart = heart;
        if (linkedHeart != null) linkedHeart.RegisterSentinel(this);
        BuildBehaviourTree();
    }

    private void Start()
    {
        if (rootBT == null) BuildBehaviourTree();
    }

    private void BuildBehaviourTree()
    {
        rootBT = new BTSelector(
            // 1. Membeku total jika sedang dipandang kamera (Weeping Angel / Creaking!)
            new BTSequence(
                new BTCondition(() => frameSeen),
                new BTAction(() =>
                {
                    currentActiveBranch = "FrozenByGaze";
                    return NodeState.SUCCESS;
                })),

            // 2. Serang pemain dari belakang jika tidak dipandang & dalam jarak serang
            new BTSequence(
                new BTCondition(() => frameCanTarget && frameDist <= attackRange),
                new BTAction(() =>
                {
                    currentActiveBranch = "BackstabStrike";
                    FacePlayer(frameDt);
                    if (attackTimer <= 0f)
                    {
                        attackTimer = attackCooldown;
                        EldaraGameplayFx.SpawnBurst(playerTr.position + Vector3.up * 1.1f,
                            new Color(1.00f, 0.45f, 0.06f), new Color(0.55f, 0.50f, 0.46f), 10, 3.0f, 0.09f, 0.4f);
                        GoblinWildAI.ApplyDamageToPlayer(playerHealth, playerTr.position + Vector3.up * 1.0f, attackDamage, isPoison: false);
                    }
                    return NodeState.SUCCESS;
                })),

            // 3. Mengendap cepat mendekati pemain saat tidak dipandang
            new BTSequence(
                new BTCondition(() => frameCanTarget && frameDist <= wakeDistance),
                new BTAction(() =>
                {
                    currentActiveBranch = "StalkUnseen";
                    Vector3 toPlayer = playerTr.position - transform.position;
                    toPlayer.y = 0f;
                    if (toPlayer.sqrMagnitude > 0.01f)
                    {
                        Vector3 dir = toPlayer.normalized;
                        Vector3 next = transform.position + dir * (speed * frameDt);
                        next.y = PaleGardenEldaraUpgrader.SampleGroundY(next.x, next.z);
                        transform.position = next;
                        transform.rotation = Quaternion.LookRotation(dir);
                    }
                    return NodeState.RUNNING;
                })),

            // 4. Diam menyamar seperti pohon mati
            new BTAction(() =>
            {
                currentActiveBranch = "DisguisedAsTree";
                return NodeState.RUNNING;
            })
        );
    }

    private void FacePlayer(float dt)
    {
        if (playerTr == null) return;
        Vector3 d = playerTr.position - transform.position; d.y = 0f;
        if (d.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), dt * 10f);
    }

    private void Update()
    {
        if (isDead) return;
        float dt = Time.deltaTime;
        if (attackTimer > 0f) attackTimer -= dt;

        if (rattleTimer > 0f)
        {
            rattleTimer -= dt;
            float j = Mathf.Sin(Time.time * 55f) * 3.5f * (rattleTimer / 0.35f);
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, j);
            if (rattleTimer <= 0f) transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        }

        if (playerTr == null || playerHealth == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) { playerTr = pc.transform; playerHealth = pc.GetComponent<Health>(); }
        }

        var cam = Camera.main;
        frameDt = dt;
        frameSeen = cam != null && IsSeen(cam);
        frameCanTarget = playerTr != null && playerHealth != null && playerHealth.Current > 0f
                         && !ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode;
        frameDist = playerTr != null ? Vector3.Distance(transform.position, playerTr.position) : 999f;

        rootBT?.Evaluate();
    }

    public void TakeDamage(float amount)
    {
        if (isDead || amount <= 0f) return;

        // Jika Jantung Inti sudah hancur / tidak terhubung, langsung musnah
        if (linkedHeart == null || linkedHeart.IsDestroyed)
        {
            ShatterFromHeartBreak();
            return;
        }

        // KEBAL ala The Creaking Minecraft! Bergetar & memancarkan jejak cahaya oranye menuju Pohon Jantung Inti!
        rattleTimer = 0.35f;
        Vector3 startPos = transform.position + Vector3.up * 2.1f;
        Vector3 heartPos = linkedHeart.GetHeartWorldPos();

        EldaraGameplayFx.SpawnBurst(startPos,
            new Color(1.00f, 0.50f, 0.08f), new Color(0.65f, 0.62f, 0.58f), 14, 3.2f, 0.10f, 0.5f);

        // Luncurkan 6 bola cahaya oranye terbang beriringan menuju Jantung Inti agar pemain bisa melacak pohonnya!
        for (int i = 0; i < 6; i++)
            CreakingResinTrail.Spawn(startPos, heartPos, delay: i * 0.07f);

        if (Time.time - lastHintTime > 4.0f)
        {
            lastHintTime = Time.time;
            InventoryUI.ShowToast("<color=#FFAA44>✦ Penjaga Akar kebal! Ikuti jejak cahaya oranye untuk menghancurkan Jantung Inti di Pohon Pale!</color>");
        }
    }

    public void ShatterFromHeartBreak()
    {
        if (isDead) return;
        isDead = true;
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 1.8f,
            new Color(1.00f, 0.48f, 0.06f), new Color(0.60f, 0.58f, 0.54f), 32, 4.8f, 0.12f, 0.85f);
        Destroy(gameObject);
    }

    private bool IsSeen(Camera cam)
    {
        for (int i = 0; i < 3; i++)
        {
            Vector3 v = cam.WorldToViewportPoint(transform.position + Vector3.up * (0.5f + i * 1.4f));
            if (v.z > 0f && v.x > -0.08f && v.x < 1.08f && v.y > -0.08f && v.y < 1.08f) return true;
        }
        return false;
    }
}

/// <summary>Jejak partikel cahaya oranye yang terbang dari Penjaga Akar menuju Jantung Inti di dalam Pohon Pale.</summary>
public class CreakingResinTrail : MonoBehaviour
{
    private Vector3 startPos, targetPos;
    private float delay, elapsed, duration;
    private static Material trailMat;

    public static void Spawn(Vector3 from, Vector3 to, float delay)
    {
        if (trailMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (sh != null)
            {
                trailMat = new Material(sh) { name = "M_CreakingTrail" };
                Color c = new Color(1.00f, 0.56f, 0.10f);
                if (trailMat.HasProperty("_BaseColor")) trailMat.SetColor("_BaseColor", c);
                trailMat.color = c;
            }
        }

        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "CreakingResinGuide";
        go.transform.position = from;
        go.transform.localScale = Vector3.one * 0.24f;
        Destroy(go.GetComponent<Collider>());
        if (trailMat != null) go.GetComponent<Renderer>().sharedMaterial = trailMat;

        var tr = go.AddComponent<CreakingResinTrail>();
        tr.startPos = from;
        tr.targetPos = to;
        tr.delay = delay;
        tr.duration = Mathf.Clamp(Vector3.Distance(from, to) / 14f, 0.7f, 2.8f);
    }

    private void Update()
    {
        if (delay > 0f) { delay -= Time.deltaTime; return; }
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        Vector3 pos = Vector3.Lerp(startPos, targetPos, t);
        pos.y += Mathf.Sin(t * Mathf.PI) * 1.4f;
        transform.position = pos;
        transform.localScale = Vector3.one * Mathf.Lerp(0.28f, 0.08f, t);
        if (t >= 1f) Destroy(gameObject);
    }
}

/// <summary>
/// Altar Relic Taman Pucat ("relic_pale") di depan Pohon Induk Pale Garden:
/// - Tersegel selama Jantung Inti Pohon Induk masih hidup (menekan E memberi petunjuk &amp; jejak cahaya oranye ke Jantung Inti).
/// - Begitu Jantung Inti Pohon Induk dihancurkan, segel terbuka dan Relic Taman Pucat dapat diambil dengan [E]!
/// </summary>
public class PaleRelicPickup : Interactable
{
    private Transform crystalPivot, ringA, ringB;
    private Light glowLight;
    private PaleCreakingHeart sealHeart;
    private bool collected;
    private bool wasSealed;
    private float phase;

    private static string GetKey()
    {
        string wid = EldaraWorldStore.ActiveWorld != null && !string.IsNullOrEmpty(EldaraWorldStore.ActiveWorld.id)
            ? EldaraWorldStore.ActiveWorld.id : "default";
        return $"Eldara_RelicPale_{wid}_Collected";
    }

    public void BuildVisuals(Material amberGlow, Material silverTrim, PaleCreakingHeart heart)
    {
        sealHeart = heart;
        var box = gameObject.AddComponent<BoxCollider>();
        box.size = new Vector3(2.8f, 3.2f, 2.8f);

        crystalPivot = new GameObject("PaleRelic_Core").transform;
        crystalPivot.SetParent(transform, false);

        var core = GameObject.CreatePrimitive(PrimitiveType.Cube);
        core.transform.SetParent(crystalPivot, false);
        core.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
        core.transform.localScale = new Vector3(0.52f, 0.86f, 0.52f);
        Destroy(core.GetComponent<Collider>());
        core.GetComponent<Renderer>().sharedMaterial = amberGlow;

        ringA = BuildRing("PaleRing_A", 0.82f, silverTrim);
        ringB = BuildRing("PaleRing_B", 1.06f, amberGlow);

        var lGo = new GameObject("PaleRelic_Light");
        lGo.transform.SetParent(transform, false);
        glowLight = lGo.AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.color = new Color(1.00f, 0.56f, 0.16f);
        glowLight.intensity = 4.0f;
        glowLight.range = 16f;
        glowLight.shadows = LightShadows.None;

        collected = PlayerPrefs.GetInt(GetKey(), 0) == 1;
        ApplyState();
    }

    private Transform BuildRing(string name, float radius, Material mat)
    {
        var pivot = new GameObject(name).transform;
        pivot.SetParent(transform, false);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 2f / 8f;
            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.transform.SetParent(pivot, false);
            seg.transform.localPosition = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            seg.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
            seg.transform.localScale = new Vector3(0.06f, 0.06f, radius * 0.60f);
            Destroy(seg.GetComponent<Collider>());
            seg.GetComponent<Renderer>().sharedMaterial = mat;
        }
        return pivot;
    }

    public void OnSealBroken()
    {
        if (collected) return;
        ApplyState();
        EldaraGameplayFx.SpawnBurst(transform.position,
            new Color(1.00f, 0.58f, 0.16f), new Color(0.92f, 0.94f, 0.90f), 32, 4.8f, 0.12f, 0.85f);
        InventoryUI.ShowToast("<color=#FFAA44>◈ Segel Relic Taman Pucat terbuka! Ambil Relic di Altar depan Pohon Induk!</color>");
    }

    private bool IsSealed() => !collected && sealHeart != null && sealHeart.gameObject.activeInHierarchy && !sealHeart.IsDestroyed;

    private void Update()
    {
        if (collected) return;
        bool nowSealed = IsSealed();
        if (wasSealed && !nowSealed)
        {
            wasSealed = false;
            ApplyState();
        }
        else wasSealed = nowSealed;

        float dt = Time.deltaTime;
        phase += dt;
        float spd = nowSealed ? 0.5f : 1.0f;
        if (crystalPivot != null)
        {
            crystalPivot.localPosition = Vector3.up * (Mathf.Sin(phase * 2.2f) * 0.18f);
            crystalPivot.Rotate(0f, 50f * spd * dt, 0f, Space.Self);
        }
        if (ringA != null) ringA.Rotate(20f * spd * dt, -44f * spd * dt, 12f * spd * dt, Space.Self);
        if (ringB != null) ringB.Rotate(-18f * spd * dt, 38f * spd * dt, -20f * spd * dt, Space.Self);
    }

    private void ApplyState()
    {
        if (crystalPivot != null) crystalPivot.gameObject.SetActive(!collected);
        if (ringA != null) ringA.gameObject.SetActive(!collected);
        if (ringB != null) ringB.gameObject.SetActive(!collected);
        if (glowLight != null) glowLight.enabled = !collected;
        if (collected)
            prompt = "Altar Relic Taman Pucat (Sudah Diambil)";
        else if (IsSealed())
            prompt = "Relic Taman Pucat [Tersegel] — Hancurkan Jantung Inti Pohon Induk dulu!";
        else
            prompt = "Tekan E untuk mengambil Relic Taman Pucat";
    }

    public override void Interact(PlayerController player)
    {
        if (collected) return;

        if (IsSealed())
        {
            // Arahkan pemain dengan jejak partikel oranye ke Jantung Inti Pohon Induk!
            Vector3 heartPos = sealHeart.GetHeartWorldPos();
            for (int i = 0; i < 5; i++)
                CreakingResinTrail.Spawn(transform.position, heartPos, delay: i * 0.08f);
            InventoryUI.ShowToast("<color=#FFAA44>◈ Relic Taman Pucat masih tersegel! Tebang Jantung Inti oranye di dalam Pohon Induk dulu!</color>");
            return;
        }

        collected = true;
        PlayerPrefs.SetInt(GetKey(), 1);
        PlayerPrefs.Save();
        ApplyState();

        EldaraGameplayFx.SpawnBurst(transform.position,
            new Color(1.00f, 0.56f, 0.16f), new Color(1.00f, 0.88f, 0.34f), 46, 5.6f, 0.14f, 1.0f);

        if (Inventory.Instance != null)
        {
            Inventory.Instance.Add("relic_pale", 1, showToast: false);
            Inventory.Instance.Add("gold_ingot", 5, showToast: false);
            Inventory.Instance.Add("wood", 6, showToast: false);
        }
        HotbarHUD.AddExperience(320f);
        InventoryUI.ShowToast("<color=#FFAA44>◈ RELIC TAMAN PUCAT BERHASIL DIAMBIL!</color> (+1 Relic Taman Pucat, +5 Emas, +6 Kayu, +320 XP)");
    }
}

/// <summary>
/// Mob Jahat Baru HD Khusus Penjaga Relic Pale Garden: "Monster Akar" &amp; "Raja Monster Akar" (Mini-Boss).
/// - Desain 100% organik dari lilitan akar kayu pucat (PaleMesh) dengan cakar akar panjang, mahkota ranting tajam,
///   rusuk akar bercahaya getah oranye, &amp; 3 mata menyala.
/// - Agresif (tidak membeku saat dipandang), menyerang dengan hantaman akar jarak dekat + lemparan Duri Akar (PaleRootThornProjectile).
/// - Menggunakan Behaviour Tree (Eldara.AI.BehaviourTree), HostileMobBase, &amp; IDamageable.
/// </summary>
public class PaleRootMonsterAI : HostileMobBase, IDamageable
{
    public bool isBoss;
    public float maxHealth = 105f;
    public float chaseSpeed = 4.3f;
    public float attackRange = 3.1f;
    public float attackDamage = 14f;
    public float attackCooldown = 1.40f;

    [Header("Status Behaviour Tree (Debug)")]
    [SerializeField] private string currentActiveBranch = "GuardRelicAltar";

    private enum AIState { Patrol, Chase, Attack, Returning, Dead }
    private AIState state = AIState.Patrol;
    public override bool IsMobDead => state == AIState.Dead;

    private BTNode rootBT;
    private Vector3 homePos, patrolTarget;
    private float patrolWait;
    private Transform playerTr;
    private Health playerHealth;
    private CapsuleCollider bodyCol;
    private Transform modelRoot, leftArm, rightArm, leftLeg, rightLeg, hpBarRoot, hpBarFill;

    private float currentHealth, attackTimer, thornCooldown, slamAnimTimer, deathTimer, walkCycle, currentSpeed;
    private float frameDt, frameDist, frameHomeDist;
    private bool frameCanTarget;

    private static Material matThornGlow;

    public static PaleRootMonsterAI Spawn(bool isBoss, int idx, Vector3 worldPos, Vector3 homeAnchor, Material barkMat, Material glowMat, Transform parent)
    {
        var go = new GameObject(isBoss ? "Pale_RootMonsterBoss_HD" : $"Pale_RootMonster_HD_{idx}");
        go.transform.SetParent(parent, true);
        go.transform.position = worldPos;
        var ai = go.AddComponent<PaleRootMonsterAI>();
        ai.isBoss = isBoss;
        ai.homePos = homeAnchor;
        ai.maxHealth = isBoss ? 210f : 105f;
        ai.chaseSpeed = isBoss ? 4.4f : 4.2f;
        ai.attackDamage = isBoss ? 18f : 13f;
        ai.attackRange = isBoss ? 3.6f : 3.0f;
        ai.Init(barkMat, glowMat);
        return ai;
    }

    private void Init(Material barkMat, Material glowMat)
    {
        currentHealth = maxHealth;
        if (homePos == Vector3.zero) homePos = transform.position;
        patrolTarget = transform.position;
        thornCooldown = Random.Range(2.2f, 4.0f);

        float s = isBoss ? 1.38f : 1.04f;
        bodyCol = gameObject.AddComponent<CapsuleCollider>();
        bodyCol.center = new Vector3(0f, 1.30f * s, 0f);
        bodyCol.radius = 0.62f * s;
        bodyCol.height = 2.60f * s;

        BuildRootMonsterModel(s, barkMat, glowMat);
        BuildHpBar(s);
        BuildBehaviourTree();
    }

    private void BuildBehaviourTree()
    {
        rootBT = new BTSelector(
            // 1. Hantaman Cakar Akar Jarak Dekat
            new BTSequence(
                new BTCondition(() => frameCanTarget && frameDist <= attackRange),
                new BTAction(() =>
                {
                    currentActiveBranch = "RootClawSlam";
                    state = AIState.Attack;
                    currentSpeed = 0f;
                    Face(playerTr.position, frameDt, 10f);
                    if (attackTimer <= 0f)
                    {
                        PerformRootSlam();
                        attackTimer = attackCooldown;
                    }
                    return NodeState.SUCCESS;
                })),

            // 2. Lemparan Duri Akar Menyala (Jarak Menengah 6.5m - 17m)
            new BTSequence(
                new BTCondition(() => frameCanTarget && frameDist >= 6.5f && frameDist <= 17.5f && thornCooldown <= 0f),
                new BTAction(() =>
                {
                    currentActiveBranch = "RootThornBarrage";
                    state = AIState.Attack;
                    currentSpeed = 0f;
                    Face(playerTr.position, frameDt, 11f);
                    FireRootThorns();
                    thornCooldown = isBoss ? 3.8f : 5.2f;
                    slamAnimTimer = 0.45f;
                    return NodeState.SUCCESS;
                })),

            // 3. Kejar Penyusup di Sekitar Altar Relic
            new BTSequence(
                new BTCondition(() => frameCanTarget && frameDist <= 30f && frameHomeDist <= 42f),
                new BTAction(() =>
                {
                    currentActiveBranch = "ChaseIntruder";
                    state = AIState.Chase;
                    MoveToward(playerTr.position, chaseSpeed, frameDt);
                    return NodeState.RUNNING;
                })),

            // 4. Kembali Menjaga Altar Relic
            new BTSequence(
                new BTCondition(() => frameHomeDist > 16f),
                new BTAction(() =>
                {
                    currentActiveBranch = "ReturnToRelic";
                    state = AIState.Returning;
                    MoveToward(homePos, chaseSpeed * 0.78f, frameDt);
                    return NodeState.RUNNING;
                })),

            // 5. Patroli Mengelilingi Altar Relic Taman Pucat
            new BTAction(() =>
            {
                currentActiveBranch = "GuardRelicAltar";
                state = AIState.Patrol;
                UpdatePatrol(frameDt);
                return NodeState.RUNNING;
            })
        );
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (state == AIState.Dead)
        {
            deathTimer += dt;
            if (modelRoot != null)
                modelRoot.localRotation = Quaternion.Slerp(modelRoot.localRotation, Quaternion.Euler(86f, 0f, 0f), dt * 5f);
            if (deathTimer >= 2.2f) Destroy(gameObject);
            return;
        }

        if (playerTr == null || playerHealth == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) { playerTr = pc.transform; playerHealth = pc.GetComponent<Health>(); }
        }

        if (attackTimer > 0f) attackTimer -= dt;
        if (thornCooldown > 0f) thornCooldown -= dt;
        if (slamAnimTimer > 0f) slamAnimTimer -= dt;

        frameDt = dt;
        frameCanTarget = playerTr != null && playerHealth != null && playerHealth.Current > 0f
                         && !ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode;
        frameDist = playerTr != null ? Vector3.Distance(transform.position, playerTr.position) : 999f;
        frameHomeDist = Vector3.Distance(transform.position, homePos);

        rootBT?.Evaluate();
        SnapToGround(dt);
        UpdateAnim(dt);
        UpdateHpBar();
    }

    private void UpdatePatrol(float dt)
    {
        if (Vector3.Distance(transform.position, patrolTarget) < 1.8f)
        {
            currentSpeed = 0f;
            patrolWait -= dt;
            if (patrolWait <= 0f)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                float r = Random.Range(6f, 11f);
                patrolTarget = homePos + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                patrolWait = Random.Range(1.4f, 3.0f);
            }
        }
        else MoveToward(patrolTarget, chaseSpeed * 0.45f, dt);
    }

    private void MoveToward(Vector3 target, float spd, float dt)
    {
        Vector3 dir = target - transform.position; dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) { currentSpeed = 0f; return; }
        dir.Normalize();
        transform.position += dir * (spd * dt);
        currentSpeed = spd;
        Face(target, dt, 7.5f);
    }

    private void Face(Vector3 target, float dt, float rotSpd)
    {
        Vector3 dir = target - transform.position; dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * rotSpd);
    }

    private void SnapToGround(float dt)
    {
        Vector3 p = transform.position;
        float gy = PaleGardenEldaraUpgrader.SampleGroundY(p.x, p.z);
        p.y = Mathf.Lerp(p.y, gy, Mathf.Clamp01(dt * 15f));
        transform.position = p;
    }

    private void PerformRootSlam()
    {
        slamAnimTimer = 0.48f;
        Vector3 fxPos = transform.position + transform.forward * 1.4f + Vector3.up * 0.6f;
        EldaraGameplayFx.SpawnBurst(fxPos, new Color(1.00f, 0.50f, 0.10f), new Color(0.45f, 0.42f, 0.38f), 16, 4.0f, 0.11f, 0.45f);
        if (playerHealth != null && frameDist <= attackRange + 0.9f)
            GoblinWildAI.ApplyDamageToPlayer(playerHealth, playerTr.position + Vector3.up * 1.0f, attackDamage, isPoison: false);
    }

    private void FireRootThorns()
    {
        if (playerTr == null) return;
        EnsureThornMat();
        Vector3 origin = transform.position + Vector3.up * 1.6f + transform.forward * 1.0f;
        Vector3 dir = (playerTr.position + Vector3.up * 1.0f - origin).normalized;

        if (isBoss)
        {
            float[] angs = { -15f, 0f, 15f };
            for (int i = 0; i < angs.Length; i++)
                PaleRootThornProjectile.Spawn(origin, Quaternion.Euler(0f, angs[i], 0f) * dir, attackDamage * 0.80f, matThornGlow);
        }
        else
        {
            PaleRootThornProjectile.Spawn(origin, dir, attackDamage * 0.78f, matThornGlow);
        }
    }

    public void TakeDamage(float amount)
    {
        if (state == AIState.Dead || amount <= 0f) return;
        currentHealth -= amount;
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 1.3f,
            new Color(1.00f, 0.50f, 0.10f), new Color(0.50f, 0.46f, 0.42f), 12, 3.2f, 0.09f, 0.45f);
        if (currentHealth <= 0f) Die();
    }

    private void Die()
    {
        state = AIState.Dead;
        if (bodyCol != null) bodyCol.enabled = false;
        if (hpBarRoot != null) hpBarRoot.gameObject.SetActive(false);

        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 1.3f,
            new Color(1.00f, 0.50f, 0.10f), new Color(0.56f, 0.54f, 0.50f), isBoss ? 38 : 20, 4.8f, 0.12f, 0.85f);

        if (Inventory.Instance != null)
        {
            if (isBoss)
            {
                Inventory.Instance.Add("wood", 6, showToast: false);
                Inventory.Instance.Add("gold_ingot", 3, showToast: false);
                HotbarHUD.AddExperience(165f);
                InventoryUI.ShowToast("<color=#FF9933>🌿 Raja Monster Akar dikalahkan!</color> (+6 Kayu, +3 Emas, +165 XP)");
            }
            else
            {
                Inventory.Instance.Add("wood", 3, showToast: false);
                HotbarHUD.AddExperience(60f);
            }
        }
    }

    private void UpdateAnim(float dt)
    {
        float ratio = Mathf.Clamp01(currentSpeed / Mathf.Max(0.1f, chaseSpeed));
        walkCycle += dt * (2.2f + ratio * 6.5f);
        float sw = Mathf.Sin(walkCycle) * 28f * ratio;
        if (leftLeg != null)  leftLeg.localRotation  = Quaternion.Euler(sw, 0f, 0f);
        if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-sw, 0f, 0f);

        if (slamAnimTimer > 0f)
        {
            float t = 1f - (slamAnimTimer / 0.48f);
            float armPitch = Mathf.Lerp(-120f, 45f, t);
            if (leftArm != null)  leftArm.localRotation  = Quaternion.Euler(armPitch, 0f, 10f);
            if (rightArm != null) rightArm.localRotation = Quaternion.Euler(armPitch, 0f, -10f);
        }
        else
        {
            if (leftArm != null)  leftArm.localRotation  = Quaternion.Euler(-14f - sw * 0.8f, 0f, 8f);
            if (rightArm != null) rightArm.localRotation = Quaternion.Euler(-14f + sw * 0.8f, 0f, -8f);
        }
    }

    private void BuildRootMonsterModel(float s, Material barkMat, Material glowMat)
    {
        modelRoot = new GameObject("RootMonsterModel_HD").transform;
        modelRoot.SetParent(transform, false);
        modelRoot.localScale = Vector3.one * s;

        Color rootCol = isBoss ? new Color(0.42f, 0.38f, 0.36f) : new Color(0.50f, 0.46f, 0.43f);
        Color glowCol = new Color(1.00f, 0.48f, 0.06f);

        // 1. Torso & Kepala Lilitan Akar Organik + Mahkota Ranting + Inti Getah Oranye di Dada
        var bodyMesh = new PaleMesh();
        var glowMesh = new PaleMesh();

        // 6 sulur akar melilit membentuk dada kekar berongga
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI * 2f / 6f;
            Vector3 p0 = new Vector3(Mathf.Cos(a) * 0.28f, 0.95f, Mathf.Sin(a) * 0.22f);
            Vector3 p1 = new Vector3(Mathf.Cos(a + 0.45f) * 0.44f, 1.50f, Mathf.Sin(a + 0.45f) * 0.30f);
            Vector3 p2 = new Vector3(Mathf.Cos(a + 0.7f) * 0.34f, 1.98f, Mathf.Sin(a + 0.7f) * 0.24f);
            bodyMesh.Tube(p0, p1, 0.14f, 0.17f, rootCol, 7);
            bodyMesh.Tube(p1, p2, 0.17f, 0.12f, rootCol, 7);
        }
        // Punggung berduri ranting & bahu besar
        bodyMesh.Blob(new Vector3(0f, 1.55f, -0.05f), new Vector3(0.56f, 0.48f, 0.36f), 0.32f, rootCol, 10, 14);
        bodyMesh.Blob(new Vector3(0f, 2.24f,  0.10f), new Vector3(0.32f, 0.36f, 0.30f), 0.35f, rootCol, 10, 12);

        // Mahkota ranting tajam di kepala (lebih megah untuk Raja Monster Akar)
        int horns = isBoss ? 5 : 3;
        for (int i = 0; i < horns; i++)
        {
            float t = horns == 1 ? 0f : (i / (float)(horns - 1)) * 2f - 1f;
            Vector3 b = new Vector3(t * 0.24f, 2.48f, 0.05f);
            Vector3 tip = new Vector3(t * (isBoss ? 0.85f : 0.58f), isBoss ? 3.25f : 2.95f, -0.10f);
            bodyMesh.Tube(b, tip, 0.075f, 0.02f, rootCol, 6);
        }

        // Inti getah oranye menyala di dalam rongga dada + 3 mata menyala!
        glowMesh.Blob(new Vector3(0f, 1.52f, 0.18f), new Vector3(0.24f, 0.32f, 0.18f), 0.35f, glowCol, 8, 10);
        glowMesh.Blob(new Vector3(-0.11f, 2.26f, 0.34f), new Vector3(0.065f, 0.042f, 0.04f), 0f, glowCol, 6, 8);
        glowMesh.Blob(new Vector3( 0.11f, 2.26f, 0.34f), new Vector3(0.065f, 0.042f, 0.04f), 0f, glowCol, 6, 8);
        glowMesh.Blob(new Vector3( 0.00f, 2.38f, 0.34f), new Vector3(0.050f, 0.048f, 0.04f), 0f, glowCol, 6, 8);

        AddMeshObj(modelRoot, "TorsoAndHead", bodyMesh.Build("RootMonsterTorso"), barkMat);
        AddMeshObj(modelRoot, "ResinCoreAndEyes", glowMesh.Build("RootMonsterGlow"), glowMat);

        // 2. Kaki Akar Kekar Kiri & Kanan
        Mesh legMesh = BuildLimbMesh(rootCol, isArm: false);
        leftLeg = MakePivot(modelRoot, "LeftLeg", new Vector3(-0.30f, 1.00f, 0f));
        AddMeshObj(leftLeg, "LegL", legMesh, barkMat);
        rightLeg = MakePivot(modelRoot, "RightLeg", new Vector3(0.30f, 1.00f, 0f));
        AddMeshObj(rightLeg, "LegR", legMesh, barkMat);

        // 3. Lengan Cakar Akar Panjang Kiri & Kanan
        Mesh armMesh = BuildLimbMesh(rootCol, isArm: true);
        leftArm = MakePivot(modelRoot, "LeftArm", new Vector3(-0.62f, 1.88f, 0.04f));
        AddMeshObj(leftArm, "ArmL", armMesh, barkMat);
        rightArm = MakePivot(modelRoot, "RightArm", new Vector3(0.62f, 1.88f, 0.04f));
        AddMeshObj(rightArm, "ArmR", armMesh, barkMat);
    }

    private static Mesh BuildLimbMesh(Color col, bool isArm)
    {
        var m = new PaleMesh();
        if (isArm)
        {
            m.Tube(Vector3.zero, new Vector3(0f, -0.62f, 0.12f), 0.18f, 0.14f, col, 7);
            m.Tube(new Vector3(0f, -0.62f, 0.12f), new Vector3(0f, -1.28f, 0.28f), 0.14f, 0.10f, col, 7);
            // 3 cakar akar runcing di ujung lengan
            for (int c = -1; c <= 1; c++)
                m.Tube(new Vector3(c * 0.08f, -1.24f, 0.26f), new Vector3(c * 0.16f, -1.68f, 0.42f), 0.055f, 0.015f, col, 5);
        }
        else
        {
            m.Tube(Vector3.zero, new Vector3(0f, -0.52f, 0.04f), 0.20f, 0.16f, col, 7);
            m.Tube(new Vector3(0f, -0.52f, 0.04f), new Vector3(0f, -1.00f, 0.06f), 0.16f, 0.22f, col, 7);
        }
        return m.Build(isArm ? "RootMonsterArm" : "RootMonsterLeg");
    }

    private static void AddMeshObj(Transform p, string n, Mesh mesh, Material mat)
    {
        var g = new GameObject(n);
        g.transform.SetParent(p, false);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        g.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    private static Transform MakePivot(Transform p, string n, Vector3 lp)
    {
        var g = new GameObject(n).transform; g.SetParent(p, false); g.localPosition = lp; return g;
    }

    private static void EnsureThornMat()
    {
        if (matThornGlow != null) return;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (sh == null) return;
        matThornGlow = new Material(sh) { name = "M_RootThornGlow" };
        Color c = new Color(1.00f, 0.50f, 0.08f);
        if (matThornGlow.HasProperty("_BaseColor")) matThornGlow.SetColor("_BaseColor", c); matThornGlow.color = c;
        matThornGlow.EnableKeyword("_EMISSION");
        if (matThornGlow.HasProperty("_EmissionColor")) matThornGlow.SetColor("_EmissionColor", c * 3.4f);
    }

    private void BuildHpBar(float s)
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        if (unlit == null) return;
        hpBarRoot = new GameObject("HpBarRoot").transform;
        hpBarRoot.SetParent(transform, false);
        hpBarRoot.localPosition = new Vector3(0f, 3.35f * s, 0f);

        var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
        bg.transform.SetParent(hpBarRoot, false);
        bg.transform.localScale = new Vector3(1.25f, 0.13f, 1f);
        Destroy(bg.GetComponent<Collider>());
        var bgM = new Material(unlit); bgM.color = new Color(0.09f, 0.06f, 0.04f, 0.88f);
        if (bgM.HasProperty("_BaseColor")) bgM.SetColor("_BaseColor", bgM.color);
        bg.GetComponent<Renderer>().sharedMaterial = bgM;

        var fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
        fill.transform.SetParent(hpBarRoot, false);
        fill.transform.localPosition = new Vector3(0f, 0f, -0.01f);
        fill.transform.localScale = new Vector3(1.16f, 0.09f, 1f);
        Destroy(fill.GetComponent<Collider>());
        var fM = new Material(unlit); fM.color = new Color(1.00f, 0.54f, 0.12f);
        if (fM.HasProperty("_BaseColor")) fM.SetColor("_BaseColor", fM.color);
        fill.GetComponent<Renderer>().sharedMaterial = fM;
        hpBarFill = fill.transform;
        hpBarRoot.gameObject.SetActive(false);
    }

    private void UpdateHpBar()
    {
        if (hpBarRoot == null || hpBarFill == null) return;
        bool show = state != AIState.Dead && currentHealth < maxHealth - 0.5f;
        if (hpBarRoot.gameObject.activeSelf != show) hpBarRoot.gameObject.SetActive(show);
        if (!show) return;
        var cam = Camera.main;
        if (cam != null) hpBarRoot.rotation = cam.transform.rotation;
        float r = Mathf.Clamp01(currentHealth / Mathf.Max(1f, maxHealth));
        hpBarFill.localScale = new Vector3(1.16f * r, 0.09f, 1f);
        hpBarFill.localPosition = new Vector3(-0.58f * (1f - r), 0f, -0.01f);
    }
}

/// <summary>Proyektil Duri Akar Menyala dari Monster Akar Pale Garden.</summary>
public class PaleRootThornProjectile : MonoBehaviour
{
    private Vector3 velocity;
    private float damage;
    private float life = 2.5f;

    public static void Spawn(Vector3 origin, Vector3 dir, float dmg, Material mat)
    {
        var go = new GameObject("PaleRootThorn");
        go.transform.position = origin;
        go.transform.rotation = Quaternion.LookRotation(dir);

        var spike = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        spike.transform.SetParent(go.transform, false);
        spike.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        spike.transform.localScale = new Vector3(0.16f, 0.65f, 0.16f);
        Destroy(spike.GetComponent<Collider>());
        if (mat != null) spike.GetComponent<Renderer>().sharedMaterial = mat;

        var p = go.AddComponent<PaleRootThornProjectile>();
        p.velocity = dir.normalized * 14.2f;
        p.damage = dmg;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        life -= dt;
        if (life <= 0f) { Destroy(gameObject); return; }

        transform.position += velocity * dt;

        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null && !EldaraWorldStore.IsCreativeMode)
        {
            Vector3 pPos = pc.transform.position + Vector3.up * 1.0f;
            if ((pPos - transform.position).sqrMagnitude <= 1.35f * 1.35f)
            {
                var hp = pc.GetComponent<Health>();
                if (hp != null && hp.Current > 0f)
                    GoblinWildAI.ApplyDamageToPlayer(hp, pPos, damage, isPoison: false);
                EldaraGameplayFx.SpawnBurst(transform.position,
                    new Color(1.00f, 0.50f, 0.10f), new Color(0.55f, 0.50f, 0.45f), 14, 3.6f, 0.09f, 0.4f);
                Destroy(gameObject);
            }
        }
    }
}

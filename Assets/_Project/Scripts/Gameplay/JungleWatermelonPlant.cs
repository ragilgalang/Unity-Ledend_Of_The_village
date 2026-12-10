using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tumbuhan Semangka 3D (Watermelon Plant) khas Bioma Jungle gaya Minecraft:
/// - Memiliki sulur menjalar, daun bergelombang tropis, bunga kuning, dan 2 buah semangka belang hijau 3D.
/// - Tumbuh liar di Bioma Jungle dan OTOMATIS berbuah kembali (respawn) setelah dipanen!
/// - Dapat ditanam sendiri oleh Ki Wira di desa atau di mana saja (kecuali pasir) memakai Benih Semangka (`melon_seeds`).
/// - Mendukung panen via Klik Kiri maupun tombol [E], serta penyiraman Ember Air agar berbuah 2x lebih cepat.
/// </summary>
public class JungleWatermelonPlant : Interactable
{
    public const int MaxStage = 2;
    public static readonly List<JungleWatermelonPlant> AllMelons = new List<JungleWatermelonPlant>();

    [SerializeField] private bool isWildPatch = true;
    [SerializeField] private int stage = MaxStage;

    public bool IsWildPatch => isWildPatch;
    public int Stage => stage;
    public bool IsRipe => stage >= MaxStage;
    public bool IsWatered { get; private set; }
    public float GrowthProgress01 => IsRipe
        ? 1f
        : Mathf.Clamp01((stage + stageTimer / StageDuration) / MaxStage);

    private float StageDuration => IsWatered ? 12f : 18f;
    private float stageTimer;
    private Transform vineRoot;
    private Transform fruitsRoot;
    private readonly List<Transform> fruitTransforms = new List<Transform>();
    private float swayPhase;

    private static Mesh sharedVineMesh;
    private static Mesh sharedFruitMesh;
    private static Material sharedRindMat;
    private static Material sharedVineMat;
    private static Texture2D sharedRindTex;
    private static Texture2D sharedVineTex;
    private const int VisualMeshVersion = 2;
    private int appliedVisualVersion;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoEnsureOnBoot()
    {
        TryEnsureWildJungleWatermelons(SceneManager.GetActiveScene());
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryEnsureWildJungleWatermelons(scene);
    }

    private void OnEnable()
    {
        if (!AllMelons.Contains(this)) AllMelons.Add(this);
    }

    private void OnDisable()
    {
        AllMelons.Remove(this);
    }

    private void Awake()
    {
        swayPhase = Mathf.Abs(transform.position.x * 9.3f + transform.position.z * 5.7f);
        EnsureVisualsBuilt();
        ApplyStageVisual();
        RefreshPrompt();
    }

    private void Update()
    {
        if (!IsRipe)
        {
            stageTimer += Time.deltaTime;
            if (stageTimer >= StageDuration)
            {
                stageTimer = 0f;
                stage++;
                ApplyStageVisual();
                RefreshPrompt();

                if (IsRipe)
                {
                    EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.45f,
                        new Color(0.28f, 0.86f, 0.24f), new Color(0.96f, 0.34f, 0.34f), 10, 1.8f, 0.06f, 0.2f);
                }
            }
        }

        if (vineRoot != null && NatureShaderSettings.IsMotionEnabled)
        {
            float sway = Mathf.Sin(Time.time * 1.65f + swayPhase) * 1.35f;
            vineRoot.localRotation = Quaternion.Euler(sway * 0.35f, 0f, sway * 0.65f);
        }
    }

    public static JungleWatermelonPlant PlantAt(Vector3 worldPos, Vector3 groundNormal, bool isWild, Transform parent = null)
    {
        var go = new GameObject(isWild ? "Jungle_Watermelon_Wild" : "Planted_Watermelon");
        if (parent != null) go.transform.SetParent(parent, false);

        float sink = Mathf.Clamp((1f - groundNormal.y) * 0.16f, 0f, 0.12f);
        go.transform.position = worldPos - Vector3.up * sink;
        Quaternion tilt = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, groundNormal, 0.35f).normalized);
        go.transform.rotation = tilt * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        var col = go.AddComponent<SphereCollider>();
        col.center = new Vector3(0f, 0.26f, 0f);
        col.radius = 0.68f;

        var plant = go.AddComponent<JungleWatermelonPlant>();
        plant.isWildPatch = isWild;
        plant.stage = isWild ? MaxStage : 0;
        plant.stageTimer = 0f;
        plant.EnsureVisualsBuilt();
        plant.ApplyStageVisual();
        plant.RefreshPrompt();
        return plant;
    }

    private void EnsureVisualsBuilt()
    {
        if (vineRoot != null && fruitsRoot != null && appliedVisualVersion == VisualMeshVersion) return;

        // Bersihkan visual lama (jika berasal dari versi low-poly sebelumnya) agar langsung naik ke versi HD!
        if (appliedVisualVersion != VisualMeshVersion)
        {
            var oldVine = transform.Find("MelonVineMesh");
            if (oldVine != null)
            {
                if (Application.isPlaying) Destroy(oldVine.gameObject);
                else DestroyImmediate(oldVine.gameObject);
            }
            var oldFruits = transform.Find("MelonFruitsRoot");
            if (oldFruits != null)
            {
                if (Application.isPlaying) Destroy(oldFruits.gameObject);
                else DestroyImmediate(oldFruits.gameObject);
            }
            vineRoot = null;
            fruitsRoot = null;
        }

        Material vineMat = GetOrCreateSharedVineMaterial();
        Material rindMat = GetOrCreateSharedRindMaterial();

        var vGo = new GameObject("MelonVineMesh");
        vGo.transform.SetParent(transform, false);
        vineRoot = vGo.transform;
        var vMf = vGo.AddComponent<MeshFilter>();
        vMf.sharedMesh = GetOrCreateSharedVineMesh();
        var vMr = vGo.AddComponent<MeshRenderer>();
        vMr.sharedMaterial = vineMat;
        vMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        vMr.receiveShadows = true;

        fruitTransforms.Clear();
        var fRootGo = new GameObject("MelonFruitsRoot");
        fRootGo.transform.SetParent(transform, false);
        fruitsRoot = fRootGo.transform;

        Mesh fruitMesh = GetOrCreateSharedFruitMesh();
        // Posisi buah terhampar alami di atas tanah, terpisah rapi dari pangkal daun sehingga tidak tertusuk daun!
        Vector3[] offsets =
        {
            new Vector3(-0.32f, 0.005f,  0.18f),
            new Vector3( 0.34f, 0.005f, -0.15f)
        };
        float[] yaws   = { 38f, -124f };
        float[] pitches = { 2f, -3f };
        float[] scales = { 1.05f, 0.86f };

        for (int i = 0; i < offsets.Length; i++)
        {
            var fGo = new GameObject($"WatermelonFruit_{i}");
            fGo.transform.SetParent(fruitsRoot, false);
            fGo.transform.localPosition = offsets[i];
            fGo.transform.localRotation = Quaternion.Euler(pitches[i], yaws[i], 2f);
            fGo.transform.localScale = Vector3.one * scales[i];

            var mf = fGo.AddComponent<MeshFilter>();
            mf.sharedMesh = fruitMesh;
            var mr = fGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = rindMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            fruitTransforms.Add(fGo.transform);
        }

        appliedVisualVersion = VisualMeshVersion;
    }

    public bool TryWater()
    {
        if (IsRipe)
        {
            InventoryUI.ShowToast("Buah Semangka sudah matang & siap dipanen!");
            return false;
        }
        if (IsWatered)
        {
            InventoryUI.ShowToast("Tumbuhan Semangka ini sudah disiram.");
            return false;
        }

        IsWatered = true;
        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlantSeed, 0.56f);
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.25f,
            new Color(0.32f, 0.78f, 1f), new Color(0.76f, 0.94f, 1f), 12, 2.2f, 0.07f, 1.1f);
        InventoryUI.ShowToast("<color=#66DDFF>Tumbuhan Semangka disiram!</color> Berbuah 2x lebih cepat.");
        RefreshPrompt();
        return true;
    }

    public bool TryHarvestOrUproot(bool allowUprootPlanted = true)
    {
        if (IsRipe)
        {
            int sliceQty = Random.Range(3, 7);
            int seedQty  = Random.Range(1, 4);
            Vector3 dropPos = transform.position + Vector3.up * 0.45f;

            EldaraWorldDrop.Spawn("melon_slice", sliceQty, dropPos, Random.insideUnitSphere, 0.35f);
            EldaraWorldDrop.Spawn("melon_seeds", seedQty,  dropPos, Random.insideUnitSphere, 0.35f);

            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.CropHarvest, 0.78f);
            EldaraGameplayFx.SpawnBurst(dropPos,
                new Color(0.96f, 0.24f, 0.30f), new Color(0.24f, 0.72f, 0.20f), 18, 3.0f, 0.08f, 0.9f);

            InventoryUI.ShowToast(isWildPatch
                ? $"<color=#FF7878>Panen Semangka! +{sliceQty} Potongan Semangka & +{seedQty} Benih</color> (akan tumbuh ulang!)"
                : $"<color=#FF7878>Panen Semangka! +{sliceQty} Potongan Semangka & +{seedQty} Benih</color>");

            if (PlayerHunger.Instance != null) PlayerHunger.Instance.Consume(0.22f);

            stage = 0;
            stageTimer = 0f;
            IsWatered = false;
            ApplyStageVisual();
            RefreshPrompt();
            return true;
        }

        if (!isWildPatch && allowUprootPlanted)
        {
            Vector3 dropPos = transform.position + Vector3.up * 0.35f;
            EldaraWorldDrop.Spawn("melon_seeds", 1, dropPos, Vector3.up, 0.25f);
            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.CropHarvest, 0.55f);
            EldaraGameplayFx.SpawnBurst(dropPos,
                new Color(0.28f, 0.78f, 0.24f), new Color(0.45f, 0.30f, 0.16f), 10, 2.2f, 0.07f, 0.8f);
            InventoryUI.ShowToast("<color=#9AF58A>Mencabut Tumbuhan Semangka (+1 Benih Semangka).</color>");
            Destroy(gameObject);
            return true;
        }

        int pct = Mathf.RoundToInt(GrowthProgress01 * 100f);
        InventoryUI.ShowToast($"Semangka sedang tumbuh ulang ({pct}%). Tunggu atau siram Ember Air!");
        return false;
    }

    public override void Interact(PlayerController player)
    {
        string held = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;
        if (held == "water_bucket" && !IsRipe)
        {
            TryWater();
            return;
        }

        if (player != null)
        {
            var ki = player.GetComponent<KiWiraIdle>();
            if (ki != null) ki.TriggerActionSwing(PlayerActionStyle.PlantSeed);
        }

        TryHarvestOrUproot(allowUprootPlanted: false);
    }

    public string GetStatusTitle()
    {
        if (IsRipe) return "Tumbuhan Semangka (Siap Panen!)";
        int pct = Mathf.RoundToInt(GrowthProgress01 * 100f);
        return isWildPatch ? $"Sulur Semangka Rimba (Tumbuh Ulang {pct}%)" : $"Tumbuhan Semangka ({pct}%)";
    }

    public string GetActionHint()
    {
        if (IsRipe) return "[Klik Kiri / E] Panen Potongan & Benih Semangka";
        if (isWildPatch) return "[Klik Kanan Ember Air] Siram agar cepat berbuah ulang";
        return "[Klik Kiri] Cabut Benih  •  [Klik Kanan Ember Air] Siram";
    }

    private void ApplyStageVisual()
    {
        if (vineRoot != null)
        {
            float vScale = stage switch
            {
                0 => isWildPatch ? 0.90f : 0.55f,
                1 => 0.94f,
                _ => 1.08f
            };
            vineRoot.localScale = Vector3.one * vScale;
        }

        if (fruitsRoot != null)
        {
            bool showFruit = stage >= 1;
            fruitsRoot.gameObject.SetActive(showFruit);
            if (showFruit)
            {
                float fScale = stage == 1 ? 0.34f : 1.0f;
                for (int i = 0; i < fruitTransforms.Count; i++)
                {
                    if (fruitTransforms[i] != null)
                    {
                        float mul = i == 0 ? 1.05f : 0.86f;
                        fruitTransforms[i].localScale = Vector3.one * (fScale * mul);
                    }
                }
            }
        }
    }

    private void RefreshPrompt()
    {
        // Info & petunjuk panen semangka ditampilkan rapi oleh EldaraGameplayHUD di bawah crosshair agar tidak bertumpuk
        prompt = "";
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  POPULASI OTOMATIS DI BIOMA JUNGLE (CADANGAN RUNTIME JIKA BELUM ADA DI SCENE)
    // ═══════════════════════════════════════════════════════════════════════════
    public static int PopulateWildJungleWatermelons(Transform parentRoot = null)
    {
        if (SceneManager.GetActiveScene().name != "SampleScene") return 0;

        if (parentRoot == null)
        {
            var jungleBiomeRoot = GameObject.Find("--- JUNGLE BIOME ---");
            if (jungleBiomeRoot != null)
            {
                var existingHolder = jungleBiomeRoot.transform.Find("Jungle_WildWatermelons");
                if (existingHolder != null) parentRoot = existingHolder;
                else
                {
                    var holder = new GameObject("Jungle_WildWatermelons");
                    holder.transform.SetParent(jungleBiomeRoot.transform, false);
                    parentRoot = holder.transform;
                }
            }
            else
            {
                var holder = GameObject.Find("Jungle_WildWatermelons") ?? new GameObject("Jungle_WildWatermelons");
                parentRoot = holder.transform;
            }
        }

        var rng = new System.Random(20261210);
        var placed = new List<Vector2>(300);
        int count = 0;

        bool TrySpawnWildAt(float x, float z, float minSpacing)
        {
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(x, z)) return false;
            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(x, z) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Jungle) return false;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(x, z, 3.0f)) return false;

            // Hindari Kolam Teratai Jungle_Pond (312, 345)
            float dxPond = x - 312f;
            float dzPond = z - 345f;
            if (dxPond * dxPond + dzPond * dzPond < 16f * 16f) return false;

            Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float y, out Vector3 n);
            if (n.y < 0.70f) return false;

            Vector3 rawPos = new Vector3(x, y, z);

            // RaycastAll agar tembus kanopi daun & hanya memakai permukaan tanah/terrain asli
            var gHits = Physics.RaycastAll(new Vector3(x, y + 6f, z), Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore);
            if (gHits != null && gHits.Length > 0)
            {
                System.Array.Sort(gHits, (a, b) => a.distance.CompareTo(b.distance));
                for (int h = 0; h < gHits.Length; h++)
                {
                    var gc = gHits[h].collider;
                    if (gc == null) continue;
                    string gn = gc.name.ToLowerInvariant();
                    if (gn.Contains("chunk") || gn.Contains("terrain") || gn.Contains("ground"))
                    {
                        rawPos = gHits[h].point;
                        n = gHits[h].normal;
                        break;
                    }
                    if (gn.Contains("road") || gn.Contains("path") || gn.Contains("cobble") || gn.Contains("temple") ||
                        gn.Contains("kuil") || gn.Contains("wall") || gn.Contains("bridge") || gn.Contains("stair") ||
                        gn.Contains("gate") || gn.Contains("floor") || gn.Contains("deck") || gn.Contains("water"))
                    {
                        return false;
                    }
                }
                if (n.y < 0.70f) return false;
            }

            Vector2 p2 = new Vector2(x, z);
            float minSq = minSpacing * minSpacing;
            for (int i = 0; i < placed.Count; i++)
            {
                if ((placed[i] - p2).sqrMagnitude < minSq) return false;
            }

            // Pastikan tidak bertabrakan dengan batang pohon, batu, NPC, atau semangka lain
            var cols = Physics.OverlapSphere(rawPos + Vector3.up * 0.6f, 1.15f, ~0, QueryTriggerInteraction.Ignore);
            for (int c = 0; c < cols.Length; c++)
            {
                if (cols[c] == null) continue;
                string cn = cols[c].name.ToLowerInvariant();
                if (cn.Contains("chunk") || cn.Contains("ground") || cn.Contains("terrain") || cn.Contains("bush") ||
                    cn.Contains("grass") || cn.Contains("flower") || cn.Contains("melon"))
                    continue;
                return false;
            }

            PlantAt(rawPos, n, isWild: true, parent: parentRoot);
            placed.Add(p2);
            count++;
            return true;
        }

        // 1. 18 rumpun di sekitar titik teleport /tp jungle (350, 282) agar langsung terlihat saat tiba!
        int spawnAreaCount = 0;
        for (int attempt = 0; attempt < 260 && spawnAreaCount < 18; attempt++)
        {
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float dist = 6f + (float)rng.NextDouble() * 44f;
            float x = 350f + Mathf.Cos(ang) * dist;
            float z = 282f + Mathf.Sin(ang) * dist;
            if (TrySpawnWildAt(x, z, 8.5f)) spawnAreaCount++;
        }

        // 2. 62 rumpun tambahan di jantung Hutan Rimba (190..510, 190..510)
        int coreCount = 0;
        for (int attempt = 0; attempt < 700 && coreCount < 62; attempt++)
        {
            float x = 190f + (float)rng.NextDouble() * 320f;
            float z = 190f + (float)rng.NextDouble() * 320f;
            if (TrySpawnWildAt(x, z, 11.0f)) coreCount++;
        }

        // 3. 200 rumpun lainnya di seluruh perluasan Bioma Jungle (total 280 rumpun!)
        for (int attempt = 0; attempt < 3200 && count < 280; attempt++)
        {
            float x = -148f + (float)rng.NextDouble() * 998f;
            float z = -102f + (float)rng.NextDouble() * 952f;
            TrySpawnWildAt(x, z, 12.0f);
        }

        return count;
    }

    public static int RemoveJungleBuildingsInScene(bool immediate = false)
    {
        int removed = 0;
        string[] exactTargets = { "Jungle_Temple", "Jungle_Sanctuary_Arch", "Jungle_Ancient_Path", "AncientRelic" };
        for (int i = 0; i < exactTargets.Length; i++)
        {
            var go = GameObject.Find(exactTargets[i]);
            if (go != null)
            {
                go.SetActive(false);
                if (immediate) DestroyImmediate(go);
                else Destroy(go);
                removed++;
            }
        }

        var groundPatches = GameObject.Find("Jungle_Ground_Patches");
        if (groundPatches != null)
        {
            var gpTr = groundPatches.transform;
            for (int i = gpTr.childCount - 1; i >= 0; i--)
            {
                var ch = gpTr.GetChild(i);
                if (ch != null && (ch.name == "Jungle_Flank_W" || ch.name == "Jungle_Flank_E"))
                {
                    ch.gameObject.SetActive(false);
                    if (immediate) DestroyImmediate(ch.gameObject);
                    else Destroy(ch.gameObject);
                    removed++;
                }
            }
        }

        return removed;
    }

    private static void TryEnsureWildJungleWatermelons(Scene scene)
    {
        if (!Application.isPlaying || !scene.IsValid() || scene.name != "SampleScene") return;

        // Pastikan Bioma Jungle bersih dari bangunan kuil/gapura meskipun scene belum disimpan ulang
        RemoveJungleBuildingsInScene(immediate: false);

        var existingWild = FindObjectsByType<JungleWatermelonPlant>(FindObjectsSortMode.None);
        int wildCount = 0;
        bool hasNearTpSpawn = false;
        Vector2 tpJungle = new Vector2(350f, 282f);

        for (int i = 0; i < existingWild.Length; i++)
        {
            var m = existingWild[i];
            if (m != null && m.IsWildPatch)
            {
                wildCount++;
                Vector2 mp = new Vector2(m.transform.position.x, m.transform.position.z);
                if ((mp - tpJungle).sqrMagnitude <= 55f * 55f)
                    hasNearTpSpawn = true;
            }
        }

        if (wildCount >= 200 && hasNearTpSpawn) return;

        // Hapus rumpun liar lama yang terlalu sedikit lalu sebar penuh 280 rumpun semangka respawn
        for (int i = 0; i < existingWild.Length; i++)
        {
            if (existingWild[i] != null && existingWild[i].IsWildPatch)
                Destroy(existingWild[i].gameObject);
        }
        PopulateWildJungleWatermelons();
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  PEMBANGUN TEKSTUR & MESH HD REALISTIS (KULIT BELANG, DAUN BERURAT, SULUR MELINGKAR)
    // ═══════════════════════════════════════════════════════════════════════════
    private static Texture2D GetOrCreateRindTexture()
    {
        if (sharedRindTex != null) return sharedRindTex;
        const int sz = 256;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true)
        {
            name = "T_Jungle_Watermelon_RindHD",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear
        };

        Color baseDeep   = new Color(0.055f, 0.235f, 0.082f, 1f); // Hijau zamrud tua
        Color baseMid    = new Color(0.105f, 0.345f, 0.115f, 1f);
        Color stripeHi   = new Color(0.560f, 0.785f, 0.295f, 1f); // Hijau muda kekuningan bercorak
        Color stripeMid  = new Color(0.320f, 0.595f, 0.195f, 1f);
        Color sunSpotCol = new Color(0.845f, 0.815f, 0.455f, 1f); // Bercak kuning krem sisi menyentuh tanah
        Color stemWood   = new Color(0.34f, 0.42f, 0.14f, 1f);    // Pangkal tangkai hijau-kayu
        Color scarCol    = new Color(0.42f, 0.31f, 0.16f, 1f);    // Titik pusar ujung bunga

        var pixels = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)(sz - 1); // 0 = ujung bawah/tangkai, 1 = ujung depan
            for (int x = 0; x < sz; x++)
            {
                float u = x / (float)(sz - 1);

                // Koordinat UV untuk loreng memanjang sepanjang v (atau theta=u)
                float angle = u * Mathf.PI * 2f;
                float nCoarse = Mathf.PerlinNoise(12.3f + Mathf.Cos(angle) * 2.2f + v * 6.5f, 44.1f + Mathf.Sin(angle) * 2.2f + v * 6.5f);
                float nFine   = Mathf.PerlinNoise(88.7f + Mathf.Cos(angle) * 6.8f + v * 16f, 19.4f + Mathf.Sin(angle) * 6.8f + v * 16f);
                float nSpeck  = Mathf.PerlinNoise(u * 48f + 5f, v * 48f + 9f);

                // 10 garis belang semangka bergelombang & bertepi gerigi organik seperti semangka sungguhan
                float jag = (nCoarse - 0.5f) * 0.85f + (nFine - 0.5f) * 0.42f;
                float stripeWave = Mathf.Cos(u * Mathf.PI * 2f * 10f + Mathf.Sin(v * 14f) * 0.35f + jag * 1.45f);
                float stripeMask = Mathf.SmoothStep(-0.18f, 0.36f, stripeWave);

                Color darkSkin  = Color.Lerp(baseDeep, baseMid, nCoarse * 0.7f + nSpeck * 0.3f);
                Color lightBand = Color.Lerp(stripeMid, stripeHi, nFine * 0.65f + (1f - nSpeck) * 0.35f);
                Color col = Color.Lerp(darkSkin, lightBand, stripeMask);

                // Bintik sel alami di kulit semangka
                if (nSpeck > 0.72f)
                    col = Color.Lerp(col, stripeHi, (nSpeck - 0.72f) * 1.15f);

                // Bercak krem-keemasan lembut di salah satu sisi perut bawah (ground spot)
                float bellyMask = Mathf.Exp(-Mathf.Pow((u - 0.75f) * 6.2f, 2f) - Mathf.Pow((v - 0.50f) * 3.4f, 2f));
                col = Color.Lerp(col, sunSpotCol, bellyMask * 0.62f * (0.75f + 0.25f * nCoarse));

                // Kutub tangkai (v mendekati 0) & kutub pusar bunga (v mendekati 1)
                if (v < 0.08f)
                    col = Color.Lerp(stemWood, col, Mathf.SmoothStep(0.015f, 0.08f, v));
                else if (v > 0.94f)
                    col = Color.Lerp(col, scarCol, Mathf.SmoothStep(0.94f, 0.995f, v));

                pixels[y * sz + x] = col;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(true);
        sharedRindTex = tex;
        return tex;
    }

    private static Texture2D GetOrCreateVineTexture()
    {
        if (sharedVineTex != null) return sharedVineTex;
        const int sz = 256;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true)
        {
            name = "T_Jungle_Watermelon_VineLeafHD",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        // Atlas 4 kuadran sederhana di 1 tekstur 256x256:
        // Kiri-bawah (u < 0.5, v < 0.5): Kulit sulur hijau tua berserat
        // Kanan-bawah (u >= 0.5, v < 0.5): Mahkota bunga kuning cerah + putik jingga
        // Atas (v >= 0.5): Tekstur daun semangka berurat halus (tulang daun tengah + urat menyirip!)
        var pixels = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)(sz - 1);
            for (int x = 0; x < sz; x++)
            {
                float u = x / (float)(sz - 1);
                float noise = Mathf.PerlinNoise(u * 26f + 3f, v * 26f + 7f);
                Color col;

                if (v >= 0.50f)
                {
                    // Daun hijau tua-tengah kaya klorofil + urat daun terang
                    float lu = u * 2f - 1f; // -1..1 (0 = tulang tengah)
                    float lv = (v - 0.50f) * 2f; // 0..1 (pangkal ke ujung daun)
                    float midrib = Mathf.Exp(-Mathf.Abs(lu) * 34f) * (1f - lv * 0.45f);
                    float latCoord = lv * 5.2f - Mathf.Abs(lu) * 3.1f;
                    float latVein = Mathf.Exp(-Mathf.Pow(Mathf.Repeat(latCoord, 1f) - 0.5f, 2f) * 90f)
                                  * Mathf.Clamp01(1f - Mathf.Abs(lu) * 1.15f);
                    float vein = Mathf.Clamp01(Mathf.Max(midrib, latVein * 0.72f));

                    Color leafDeep = new Color(0.105f, 0.345f, 0.115f, 1f);
                    Color leafRich = new Color(0.195f, 0.505f, 0.165f, 1f);
                    Color veinCol  = new Color(0.455f, 0.725f, 0.255f, 1f);
                    col = Color.Lerp(leafDeep, leafRich, noise * 0.65f + (1f - Mathf.Abs(lu)) * 0.25f);
                    col = Color.Lerp(col, veinCol, vein * 0.72f);
                }
                else if (u < 0.50f)
                {
                    // Sulur batang hijau berbulu halus + nuansa keputihan lembut
                    Color stemA = new Color(0.155f, 0.385f, 0.125f, 1f);
                    Color stemB = new Color(0.320f, 0.560f, 0.195f, 1f);
                    col = Color.Lerp(stemA, stemB, noise);
                }
                else
                {
                    // Bunga kuning keemasan & serbuk sari jingga hangat
                    float fu = (u - 0.75f) * 4f;
                    float fv = (v - 0.25f) * 4f;
                    float dist = Mathf.Sqrt(fu * fu + fv * fv);
                    Color petal = new Color(0.99f, 0.85f, 0.18f, 1f);
                    Color stamen = new Color(0.95f, 0.48f, 0.08f, 1f);
                    col = Color.Lerp(stamen, petal, Mathf.SmoothStep(0.18f, 0.52f, dist));
                }
                pixels[y * sz + x] = col;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(true);
        sharedVineTex = tex;
        return tex;
    }

    private static Material GetOrCreateSharedRindMaterial()
    {
        if (sharedRindMat != null) return sharedRindMat;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        sharedRindMat = new Material(sh)
        {
            name = "M_Jungle_Watermelon_RindHD",
            mainTexture = GetOrCreateRindTexture(),
            enableInstancing = true
        };
        if (sharedRindMat.HasProperty("_BaseMap"))    sharedRindMat.SetTexture("_BaseMap", sharedRindMat.mainTexture);
        if (sharedRindMat.HasProperty("_BaseColor"))  sharedRindMat.SetColor("_BaseColor", Color.white);
        if (sharedRindMat.HasProperty("_Color"))      sharedRindMat.SetColor("_Color", Color.white);
        if (sharedRindMat.HasProperty("_Smoothness")) sharedRindMat.SetFloat("_Smoothness", 0.56f);
        if (sharedRindMat.HasProperty("_Glossiness")) sharedRindMat.SetFloat("_Glossiness", 0.56f);
        if (sharedRindMat.HasProperty("_Metallic"))   sharedRindMat.SetFloat("_Metallic", 0f);
        return sharedRindMat;
    }

    private static Material GetOrCreateSharedVineMaterial()
    {
        if (sharedVineMat != null) return sharedVineMat;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        sharedVineMat = new Material(sh)
        {
            name = "M_Jungle_Watermelon_VineHD",
            mainTexture = GetOrCreateVineTexture(),
            enableInstancing = true
        };
        if (sharedVineMat.HasProperty("_BaseMap"))    sharedVineMat.SetTexture("_BaseMap", sharedVineMat.mainTexture);
        if (sharedVineMat.HasProperty("_BaseColor"))  sharedVineMat.SetColor("_BaseColor", Color.white);
        if (sharedVineMat.HasProperty("_Color"))      sharedVineMat.SetColor("_Color", Color.white);
        if (sharedVineMat.HasProperty("_Smoothness")) sharedVineMat.SetFloat("_Smoothness", 0.24f);
        if (sharedVineMat.HasProperty("_Glossiness")) sharedVineMat.SetFloat("_Glossiness", 0.24f);
        return sharedVineMat;
    }

    private static Mesh GetOrCreateSharedVineMesh()
    {
        if (sharedVineMesh != null) return sharedVineMesh;

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs   = new List<Vector2>();
        var tris  = new List<int>();

        // 1. 4 Sulur utama yang menjalar melengkung mengitari buah (bukan lurus kaku!)
        float[] runnerAngles = { -35f, 68f, 148f, -135f };
        float[] runnerLens   = { 0.74f, 0.62f, 0.72f, 0.58f };

        for (int r = 0; r < runnerAngles.Length; r++)
        {
            float baseAng = runnerAngles[r] * Mathf.Deg2Rad;
            Vector3 fwd  = new Vector3(Mathf.Cos(baseAng), 0f, Mathf.Sin(baseAng));
            Vector3 side = new Vector3(-fwd.z, 0f, fwd.x);
            int segs = 9;
            int sides = 6;
            int baseV = verts.Count;

            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float curve = Mathf.Sin(t * Mathf.PI * 1.15f) * 0.13f * (r % 2 == 0 ? 1f : -1f);
                Vector3 center = fwd * (t * runnerLens[r]) + side * curve + Vector3.up * (0.025f + Mathf.Sin(t * Mathf.PI) * 0.028f);
                float rad = Mathf.Lerp(0.028f, 0.010f, t);

                for (int s = 0; s <= sides; s++)
                {
                    float a = (s / (float)sides) * Mathf.PI * 2f;
                    Vector3 n = (side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)).normalized;
                    verts.Add(center + n * rad);
                    norms.Add(n);
                    uvs.Add(new Vector2(Mathf.Lerp(0.08f, 0.42f, s / (float)sides), Mathf.Lerp(0.08f, 0.42f, t)));
                }
            }
            for (int i = 0; i < segs; i++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = baseV + i * (sides + 1) + s;
                    int b = a + sides + 1;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
            }

            // Daun melengkung 3D di sepanjang sulur (di luar posisi 2 semangka!)
            float yawDeg = baseAng * Mathf.Rad2Deg;
            AddSculptedWatermelonLeaf(verts, norms, uvs, tris,
                fwd * (runnerLens[r] * 0.44f) + side * (0.14f * (r % 2 == 0 ? 1f : -1f)) + Vector3.up * 0.10f,
                yawDeg + (r % 2 == 0 ? 28f : -28f), 0.19f, 14f);
            AddSculptedWatermelonLeaf(verts, norms, uvs, tris,
                fwd * (runnerLens[r] * 0.86f) + Vector3.up * 0.07f,
                yawDeg - (r % 2 == 0 ? 18f : -18f), 0.16f, 18f);

            // Sulur spiral mungil melingkar di cabang sulur (ciri khas tanaman semangka asli!)
            AddCoiledTendril(verts, norms, uvs, tris,
                fwd * (runnerLens[r] * 0.65f) + Vector3.up * 0.06f,
                side * (r % 2 == 0 ? 1f : -1f));
        }

        // 2. Rumpun daun pangkal di tengah (tetap di pusat ~0.08-0.16m sehingga aman dari buah di ±0.32m!)
        for (int k = 0; k < 5; k++)
        {
            float yaw = k * 72f + 16f;
            float rad = yaw * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Cos(rad) * 0.09f, 0.11f + (k % 2) * 0.035f, Mathf.Sin(rad) * 0.09f);
            AddSculptedWatermelonLeaf(verts, norms, uvs, tris, p, yaw, 0.17f, 22f);
        }

        // 3. 3 Bunga kuning 5 kelopak bercup lembut
        AddMelonFlower(verts, norms, uvs, tris, new Vector3( 0.04f, 0.11f,  0.22f), 0.042f);
        AddMelonFlower(verts, norms, uvs, tris, new Vector3(-0.08f, 0.10f, -0.20f), 0.038f);
        AddMelonFlower(verts, norms, uvs, tris, new Vector3( 0.15f, 0.09f,  0.14f), 0.036f);

        sharedVineMesh = new Mesh { name = "JungleShared_WatermelonVine_HD" };
        sharedVineMesh.SetVertices(verts);
        sharedVineMesh.SetNormals(norms);
        sharedVineMesh.SetUVs(0, uvs);
        sharedVineMesh.SetTriangles(tris, 0);
        sharedVineMesh.RecalculateBounds();
        return sharedVineMesh;
    }

    private static void AddSculptedWatermelonLeaf(
        List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
        Vector3 basePos, float yawDeg, float scale, float pitchLiftDeg)
    {
        Quaternion rot = Quaternion.Euler(-pitchLiftDeg, yawDeg, 0f);

        // Tangkai daun pendek melengkung dari tanah ke pangkal helai daun
        Vector3 petStart = new Vector3(basePos.x, 0.02f, basePos.z);
        Vector3 petEnd   = basePos;
        int petB = verts.Count;
        for (int i = 0; i <= 2; i++)
        {
            float t = i / 2f;
            Vector3 c = Vector3.Lerp(petStart, petEnd, t);
            Vector3 r = rot * Vector3.right * 0.011f;
            Vector3 u = Vector3.up * 0.008f;
            verts.Add(c - r); norms.Add(-Vector3.right); uvs.Add(new Vector2(0.18f, 0.18f));
            verts.Add(c + r); norms.Add( Vector3.right); uvs.Add(new Vector2(0.32f, 0.18f));
            verts.Add(c + u); norms.Add( Vector3.up);    uvs.Add(new Vector2(0.25f, 0.32f));
        }
        for (int i = 0; i < 2; i++)
        {
            int a = petB + i * 3;
            tris.Add(a); tris.Add(a + 3); tris.Add(a + 2);
            tris.Add(a + 2); tris.Add(a + 3); tris.Add(a + 5);
            tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 4);
            tris.Add(a + 2); tris.Add(a + 5); tris.Add(a + 4);
        }

        // Helai daun semangka 3D melengkung 16 segmen keliling (bentuk bercupuk/lobus lembut!)
        const int rimCount = 16;
        int leafB = verts.Count;

        // Titik tengah tulang daun (agak cekung di pangkal & melengkung lembut di tengah)
        Vector3 midLocal = new Vector3(0f, scale * 0.12f, scale * 0.42f);
        verts.Add(basePos + rot * midLocal);
        norms.Add((rot * Vector3.up).normalized);
        uvs.Add(new Vector2(0.50f, 0.72f));

        for (int i = 0; i < rimCount; i++)
        {
            float t = (i / (float)rimCount) * Mathf.PI * 2f; // 0 = ujung depan, PI = pangkal tangkai
            // Bentuk daun semangka berlekuk 3-5 lobus lembut (tidak bersudut tajam!)
            float lobe = 0.74f + 0.26f * Mathf.Cos(t * 3f) + 0.10f * Mathf.Cos(t * 5f);
            float lx = Mathf.Sin(t) * scale * 0.88f * lobe;
            float lz = (Mathf.Cos(t) * 0.65f + 0.38f) * scale * lobe;
            float archY = Mathf.Sin(Mathf.Clamp01(lz / Mathf.Max(0.05f, scale)) * Mathf.PI) * scale * 0.14f
                        - Mathf.Abs(lx) * 0.12f; // Tepi kiri/kanan sedikit terkulai alami

            Vector3 p = basePos + rot * new Vector3(lx, archY, lz);
            Vector3 n = (rot * new Vector3(lx * 0.35f, 1f, 0.12f)).normalized;
            float u = Mathf.Clamp(0.5f + (lx / (scale * 1.9f)), 0.04f, 0.96f);
            float v = Mathf.Clamp(0.54f + (lz / (scale * 2.4f)) * 0.44f, 0.52f, 0.98f);

            verts.Add(p);
            norms.Add(n);
            uvs.Add(new Vector2(u, v));
        }

        for (int i = 0; i < rimCount; i++)
        {
            int next = (i + 1) % rimCount;
            tris.Add(leafB); tris.Add(leafB + 1 + i); tris.Add(leafB + 1 + next);
            // Sisi bawah daun
            tris.Add(leafB); tris.Add(leafB + 1 + next); tris.Add(leafB + 1 + i);
        }
    }

    private static void AddCoiledTendril(
        List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
        Vector3 origin, Vector3 outDir)
    {
        Vector3 dir = outDir.normalized;
        Vector3 ortho = Vector3.Cross(Vector3.up, dir).normalized;
        const int steps = 14;
        int b = verts.Count;

        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float ang = t * Mathf.PI * 5.0f; // 2.5 putaran spiral lentur!
            float r = Mathf.Lerp(0.018f, 0.008f, t);
            Vector3 center = origin + dir * (t * 0.11f) + ortho * (Mathf.Cos(ang) * r) + Vector3.up * (Mathf.Sin(ang) * r + t * 0.04f);
            Vector3 w = Vector3.up * 0.004f;
            verts.Add(center - ortho * 0.004f); norms.Add(Vector3.up); uvs.Add(new Vector2(0.22f, 0.22f));
            verts.Add(center + ortho * 0.004f + w); norms.Add(Vector3.up); uvs.Add(new Vector2(0.32f, 0.32f));
        }
        for (int i = 0; i < steps; i++)
        {
            int a = b + i * 2;
            tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
            tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
            tris.Add(a); tris.Add(a + 1); tris.Add(a + 2);
            tris.Add(a + 1); tris.Add(a + 3); tris.Add(a + 2);
        }
    }

    private static void AddMelonFlower(
        List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
        Vector3 center, float rad)
    {
        int b = verts.Count;
        verts.Add(center + Vector3.up * (rad * 0.18f));
        norms.Add(Vector3.up);
        uvs.Add(new Vector2(0.75f, 0.25f)); // Putik jingga tengah

        const int pts = 15;
        for (int i = 0; i < pts; i++)
        {
            float a = (i / (float)pts) * Mathf.PI * 2f;
            float petalShape = 0.65f + 0.35f * Mathf.Cos(a * 5f); // 5 kelopak bunga melengkung!
            float r = rad * petalShape;
            verts.Add(center + new Vector3(Mathf.Cos(a) * r, rad * 0.38f * petalShape, Mathf.Sin(a) * r));
            norms.Add(Vector3.up);
            uvs.Add(new Vector2(0.75f + Mathf.Cos(a) * 0.18f, 0.25f + Mathf.Sin(a) * 0.18f));
        }
        for (int i = 0; i < pts; i++)
        {
            int next = (i + 1) % pts;
            tris.Add(b); tris.Add(b + 1 + next); tris.Add(b + 1 + i);
            tris.Add(b); tris.Add(b + 1 + i); tris.Add(b + 1 + next);
        }
    }

    private static Mesh GetOrCreateSharedFruitMesh()
    {
        if (sharedFruitMesh != null) return sharedFruitMesh;

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs   = new List<Vector2>();
        var tris  = new List<int>();

        // Semangka lonjong montok (Citrullus lanatus) berbaring alami di atas tanah (sumbu Z memanjang!)
        const int rings = 24;
        const int sides = 40;
        float radX = 0.205f;
        float radY = 0.192f;
        float radZ = 0.268f;
        float centerY = 0.175f;

        int baseV = verts.Count;
        for (int r = 0; r <= rings; r++)
        {
            float v = r / (float)rings; // 0 = pangkal tangkai (-Z), 1 = ujung bunga (+Z)
            float phi = v * Mathf.PI;
            float sinPhi = Mathf.Sin(phi);
            float cosPhi = Mathf.Cos(phi);

            for (int s = 0; s <= sides; s++)
            {
                float u = s / (float)sides;
                float theta = u * Mathf.PI * 2f;

                // Hanya lekuk halus nyaris tak terasa (bukan alur tajam seperti labu!)
                float subtle = 1f + Mathf.Cos(theta * 10f) * 0.005f * sinPhi;

                float x = Mathf.Cos(theta) * sinPhi * radX * subtle;
                float y = centerY + Mathf.Sin(theta) * sinPhi * radY * subtle;
                // Ratakan tipis sisi perut bawah yang duduk di atas tanah
                if (y < 0.018f) y = Mathf.Lerp(y, 0.015f, 0.65f);
                float z = -cosPhi * radZ;

                Vector3 n = new Vector3(x / radX, (y - centerY) / radY, z / radZ).normalized;

                // Bercak krem bawah berada tepat di theta = -PI/2 (u = 0.75)
                float uvU = u;
                float uvV = v;

                verts.Add(new Vector3(x, y, z));
                norms.Add(n);
                uvs.Add(new Vector2(uvU, uvV));
            }
        }

        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < sides; s++)
            {
                int a = baseV + r * (sides + 1) + s;
                int b = a + sides + 1;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
            }
        }

        // Tangkai sulur hijau melengkung halus dari kutub belakang (-Z) menyatu ke tanah (bukan duri coklat di atas!)
        int stemV = verts.Count;
        const int stemSegs = 5;
        const int stemSides = 6;
        for (int i = 0; i <= stemSegs; i++)
        {
            float t = i / (float)stemSegs;
            Vector3 cPos = new Vector3(
                Mathf.Sin(t * 2.2f) * 0.03f,
                Mathf.Lerp(centerY + 0.02f, 0.03f, t * t),
                -radZ + 0.01f - t * 0.13f);
            float sr = Mathf.Lerp(0.026f, 0.011f, t);
            for (int s = 0; s <= stemSides; s++)
            {
                float a = (s / (float)stemSides) * Mathf.PI * 2f;
                Vector3 n = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f).normalized;
                verts.Add(cPos + n * sr);
                norms.Add(n);
                uvs.Add(new Vector2(0.05f, 0.04f));
            }
        }
        for (int i = 0; i < stemSegs; i++)
        {
            for (int s = 0; s < stemSides; s++)
            {
                int a = stemV + i * (stemSides + 1) + s;
                int b = a + stemSides + 1;
                tris.Add(a); tris.Add(b); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
            }
        }

        sharedFruitMesh = new Mesh { name = "JungleShared_WatermelonFruit_HD" };
        sharedFruitMesh.SetVertices(verts);
        sharedFruitMesh.SetNormals(norms);
        sharedFruitMesh.SetUVs(0, uvs);
        sharedFruitMesh.SetTriangles(tris, 0);
        sharedFruitMesh.RecalculateBounds();
        return sharedFruitMesh;
    }
}

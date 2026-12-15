using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Sistem Penebangan Pohon, Penambangan Batu/Bijih, dan Pengumpulan Semak bergaya Minecraft.
/// - Bekerja otomatis pada seluruh pohon (Realistic_*_Tree), batu (NaturalBoulderCluster / Boulder_*),
///   semak hutan (Realistic_Forest_Bush_*), dan lahan kebun matang tanpa perlu mengubah scene!
/// - Tahan Klik Kiri (LMB) untuk menebang/menambang dengan progres melingkar di crosshair,
///   serpihan kayu/batu, suara prosedural, goyangan batang, dan animasi pohon tumbang realistis.
/// - Memegang alat yang sesuai (Kapak untuk kayu, Beliung untuk batu/bijih) mempercepat ~3x dan membuka drop bijih langka.
/// </summary>
public class HarvestableWorldSystem : MonoBehaviour
{
    public static HarvestableWorldSystem Instance { get; private set; }

    public enum HarvestKind { None, Tree, Rock, Bush, MatureCrop, CocoaPod, Sapling, Watermelon, Sand }

    public bool HasTarget { get; private set; }
    public bool IsActivelyHarvesting { get; private set; }
    public HarvestKind CurrentKind { get; private set; }
    public string CurrentTargetName { get; private set; }
    public string CurrentActionHint { get; private set; }
    public float Progress01 { get; private set; }

    private const float HarvestReach     = 5.2f;
    private const float TreeHarvestReach = 6.2f;

    private PlayerController player;
    private Transform activeTarget;
    private HarvestKind activeKind;
    private Vector3 activeHitPoint;
    private float harvestProgress;
    private float nextSwingFxTime;

    private readonly HashSet<Transform> harvestedTargets = new HashSet<Transform>();
    private readonly List<Transform> cachedBushes = new List<Transform>();
    private float nextBushScanTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInit()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        if (SceneManager.GetActiveScene().name != "MainMenu") EnsureExists();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu") return;
        var sys = EnsureExists();
        if (sys != null) sys.ResetForNewScene();
    }

    public static HarvestableWorldSystem EnsureExists()
    {
        if (!Application.isPlaying) return Instance;
        if (Instance != null && Instance.gameObject != null) return Instance;

        var existing = FindFirstObjectByType<HarvestableWorldSystem>();
        if (existing != null) { Instance = existing; return Instance; }

        var go = new GameObject("[HarvestableWorldSystem]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<HarvestableWorldSystem>();
        return Instance;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void ResetForNewScene()
    {
        harvestedTargets.Clear();
        cachedBushes.Clear();
        PlantedSapling.ResetTemplates();
        PlantedSapling.WarmCacheFromScene();
        nextBushScanTime = 0f;
        ResetHarvestProgress();
    }

    private void Update()
    {
        HasTarget = false;
        IsActivelyHarvesting = false;
        CurrentKind = HarvestKind.None;
        CurrentTargetName = null;
        CurrentActionHint = null;
        Progress01 = 0f;

        if (SceneManager.GetActiveScene().name == "MainMenu" || Time.timeScale <= 0.001f)
        {
            ResetHarvestProgress();
            return;
        }

        if (BuildMode.Active ||
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) ||
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            EldaraWorldMapUI.IsFullMapOpen)
        {
            ResetHarvestProgress();
            return;
        }

        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (player == null || player.inputLocked) { ResetHarvestProgress(); return; }

        // Jika pemain memegang Busur / Crossbow, tombol mouse difokuskan untuk memanah
        string heldId = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;
        if (EldaraMinecraftCatalog.IsRangedBow(heldId))
        {
            ResetHarvestProgress();
            return;
        }

        Camera cam = Camera.main;
        if (cam == null) { ResetHarvestProgress(); return; }

        if (Time.time >= nextBushScanTime && cachedBushes.Count == 0)
        {
            ScanSceneBushes();
            nextBushScanTime = Time.time + 5f;
        }

        // Cari target yang sedang dibidik di tengah layar (crosshair)
        Transform foundTarget;
        HarvestKind foundKind;
        Vector3 foundHitPoint;
        FarmPlot foundPlot;

        if (!TryFindAimedHarvestable(cam, out foundTarget, out foundKind, out foundHitPoint, out foundPlot))
        {
            ResetHarvestProgress();
            return;
        }

        HasTarget = true;
        CurrentKind = foundKind;
        CurrentTargetName = GetDisplayName(foundTarget, foundKind);
        CurrentActionHint = GetActionHint(foundKind, heldId);

        bool holdingLmb = EldaraInputBindings.IsPressed(ControlAction.AttackDestroy) && Cursor.lockState == CursorLockMode.Locked;
        if (!holdingLmb)
        {
            if (activeTarget != null) ResetHarvestProgress();
            return;
        }

        // Jika ganti target di tengah jalan, reset progres
        if (activeTarget != foundTarget || activeKind != foundKind)
        {
            activeTarget = foundTarget;
            activeKind = foundKind;
            harvestProgress = 0f;
            nextSwingFxTime = 0f;
        }

        activeHitPoint = foundHitPoint;
        IsActivelyHarvesting = true;

        // Di kamera Orang Ketiga, hadapkan badan Ki Wira dengan halus ke arah pohon/batu yang sedang ditebang/ditambang!
        if (CameraRig.Instance != null && !CameraRig.Instance.IsFirstPerson && foundTarget != null)
        {
            Vector3 toTarget = foundHitPoint - player.transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.04f)
            {
                Quaternion faceRot = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                player.transform.rotation = Quaternion.Slerp(player.transform.rotation, faceRot, Time.deltaTime * 12f);
            }
        }

        float duration = GetHarvestDuration(foundTarget, foundKind, heldId);
        harvestProgress += Time.deltaTime / Mathf.Max(0.12f, duration);
        Progress01 = Mathf.Clamp01(harvestProgress);

        // Umpan balik pukulan berirama (ayunan tangan 3-fase sesuai aktivitas, partikel, suara, getar objek)
        if (Time.time >= nextSwingFxTime)
        {
            float cadence = foundKind == HarvestKind.Rock ? 0.42f : (foundKind == HarvestKind.Tree ? 0.40f : 0.34f);
            nextSwingFxTime = Time.time + cadence;
            PlayStrikeFeedback(foundTarget, foundKind, foundHitPoint, heldId);
        }

        if (harvestProgress >= 1f)
        {
            CompleteHarvest(foundTarget, foundKind, foundHitPoint, heldId, foundPlot);
            ResetHarvestProgress();
        }
    }

    private bool TryFindAimedHarvestable(Camera cam, out Transform target, out HarvestKind kind, out Vector3 hitPoint, out FarmPlot farmPlot)
    {
        target = null;
        kind = HarvestKind.None;
        hitPoint = Vector3.zero;
        farmPlot = null;

        Vector3 playerChest = player.transform.position + Vector3.up * 1.15f;
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        // 1. Raycast standar (mengenai pohon ber-CapsuleCollider, batu ber-Mesh/SphereCollider, dan FarmPlot)
        var hits = Physics.RaycastAll(ray, 15f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            var h = hits[i];
            if (h.collider == null) continue;
            if (h.collider.GetComponentInParent<PlayerController>() != null) continue;

            // Jika musuh di depan mata, biarkan PlayerCombat yang memukul musuh
            if (h.collider.GetComponentInParent<IDamageable>() != null) return false;

            float distFromPlayer = Vector3.Distance(playerChest, h.point);
            if (distFromPlayer > TreeHarvestReach) continue;

            // Cek Buah Kakao Rimba (Biji Coklat) yang menempel di batang Pohon Rimba
            var cocoa = h.collider.GetComponentInParent<JungleCocoaPod>();
            if (cocoa != null)
            {
                if (distFromPlayer > HarvestReach) continue;
                target = cocoa.transform;
                kind = HarvestKind.CocoaPod;
                hitPoint = h.point;
                return true;
            }

            // Cek Bibit Pohon (PlantedSapling) agar bisa dicabut & diambil kembali dengan Klik Kiri
            var plantedSapling = h.collider.GetComponentInParent<PlantedSapling>();
            if (plantedSapling != null)
            {
                if (distFromPlayer > HarvestReach) continue;
                target = plantedSapling.transform;
                kind = HarvestKind.Sapling;
                hitPoint = h.point;
                return true;
            }

            // Cek Tumbuhan Semangka (JungleWatermelonPlant)
            var melonPlant = h.collider.GetComponentInParent<JungleWatermelonPlant>();
            if (melonPlant != null)
            {
                if (distFromPlayer > HarvestReach) continue;
                target = melonPlant.transform;
                kind = HarvestKind.Watermelon;
                hitPoint = h.point;
                return true;
            }

            // Cek FarmPlot matang
            var plot = h.collider.GetComponentInParent<FarmPlot>();
            if (plot != null)
            {
                if (distFromPlayer > HarvestReach) continue;
                if (plot.IsMature)
                {
                    target = plot.transform;
                    kind = HarvestKind.MatureCrop;
                    hitPoint = h.point;
                    farmPlot = plot;
                    return true;
                }
                return false;
            }

            if (ClassifyCollider(h.collider, out Transform rootTarget, out HarvestKind k))
            {
                if (k != HarvestKind.Tree && distFromPlayer > HarvestReach) continue;
                if (harvestedTargets.Contains(rootTarget)) continue;
                target = rootTarget;
                kind = k;
                hitPoint = h.point;
                return true;
            }

            // Jika mengenai dinding bangunan / tanah di depan, stop ray kecuali kita cek semak di sepanjang sinar di langkah 2
            break;
        }

        // 2. Cek semak hutan di dekat jalur bidikan (karena sebagian semak dekoratif tidak memiliki collider)
        Transform bestBush = null;
        float bestScore = float.MaxValue;
        Vector3 bestPt = Vector3.zero;

        for (int i = cachedBushes.Count - 1; i >= 0; i--)
        {
            var b = cachedBushes[i];
            if (b == null || !b.gameObject.activeInHierarchy) continue;
            if (harvestedTargets.Contains(b)) continue;

            Vector3 bCenter = b.position + Vector3.up * 0.45f;
            float pDist = Vector3.Distance(playerChest, bCenter);
            if (pDist > 4.2f) continue;

            // Jarak titik semak ke garis pandang tengah kamera
            Vector3 toBush = bCenter - ray.origin;
            float proj = Vector3.Dot(toBush, ray.direction);
            if (proj < 0.3f || proj > 12f) continue;

            Vector3 closestOnRay = ray.origin + ray.direction * proj;
            float perpDist = Vector3.Distance(closestOnRay, bCenter);
            if (perpDist <= 0.85f && pDist < bestScore)
            {
                bestScore = pDist;
                bestBush = b;
                bestPt = bCenter;
            }
        }

        if (bestBush != null)
        {
            target = bestBush;
            kind = HarvestKind.Bush;
            hitPoint = bestPt;
            return true;
        }

        return false;
    }

    private bool ClassifyCollider(Collider col, out Transform targetRoot, out HarvestKind kind)
    {
        targetRoot = null;
        kind = HarvestKind.None;

        // Jangan pernah menebang/menambang bangunan desa, NPC, sumur, menara, gerbang, atau pemain
        if (col.GetComponentInParent<NpcMover>() != null) return false;
        var inter = col.GetComponentInParent<Interactable>();
        if (inter != null && !(inter is ResourcePickup)) return false;

        Transform cur = col.transform;
        for (int depth = 0; depth < 4 && cur != null; depth++, cur = cur.parent)
        {
            string n = cur.name.ToLowerInvariant();
            if (n.Contains("house") || n.Contains("rumah") || n.Contains("tower") || n.Contains("menara") ||
                n.Contains("wall") || n.Contains("benteng") || n.Contains("gate") || n.Contains("gerbang") ||
                n.Contains("well") || n.Contains("sumur") || n.Contains("fence") || n.Contains("pagar") ||
                n.Contains("bridge") || n.Contains("jembatan") || n.Contains("portal") || n.Contains("lamp") ||
                n.Contains("lantern") || n.Contains("street") || n.Contains("road") || n.Contains("plaza") ||
                n.Contains("rockymountain") || n.Contains("mountainterrain") || n.Contains("mountaincrag") ||
                n.Contains("caveportal") || n.Contains("cavegiant") || n.Contains("caveouterwall") || n.Contains("cavepillar") ||
                n.Contains("stall") || n.Contains("pendopo") || n.Contains("gazebo") || n.Contains("station") ||
                n.Contains("anvil") || n.Contains("chopping"))
            {
                return false;
            }

            if (n.Contains("realistic_oak") || n.Contains("realistic_pine") || n.Contains("realistic_birch") ||
                n.Contains("realistic_autumn") || n.Contains("gianttree") || n.Contains("midtree") ||
                n.Contains("junglebiome_giant") || n.Contains("junglebiome_mid") || n.Contains("bamboo") ||
                n.EndsWith("_tree") || n.Contains("pohon") ||
                (n.Contains("tree") && !n.Contains("treehouse")))
            {
                targetRoot = cur;
                kind = HarvestKind.Tree;
                return true;
            }

            if (n.Contains("desert_sand_mound"))
            {
                targetRoot = cur;
                kind = HarvestKind.Sand;
                return true;
            }

            if (n.Contains("_stone_boulder") || n.Contains("_copperore_vein") || n.Contains("_ironore_vein") || n.Contains("_coalore_vein") || n.Contains("_goldore_vein") || n.Contains("_emeraldore_vein") || n.Contains("_diamondore_vein") || n.Contains("_lapisore_vein"))
            {
                targetRoot = cur;
                kind = HarvestKind.Rock;
                return true;
            }

            if (n.StartsWith("boulder") || n.Contains("naturalboulder") || n.Contains("ore") ||
                n.Contains("bijih") || n.Contains("hoodoo") || n.Contains("icespike") || n.Contains("crystal") ||
                (n.Contains("rock") && !n.Contains("trim") && !n.Contains("curb")))
            {
                // Jika Boulder_0 adalah anak dari NaturalBoulderCluster, tambang langsung batu individunya agar terasa realistis!
                targetRoot = col.transform;
                kind = HarvestKind.Rock;
                return true;
            }

            if (n.Contains("bush") || n.Contains("fern") || n.Contains("shrub") || n.Contains("semak"))
            {
                targetRoot = cur;
                kind = HarvestKind.Bush;
                return true;
            }
        }

        return false;
    }

    private void ScanSceneBushes()
    {
        cachedBushes.Clear();
        var allRends = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
        for (int i = 0; i < allRends.Length; i++)
        {
            var r = allRends[i];
            if (r == null) continue;
            string n = r.name.ToLowerInvariant();
            if (n.Contains("bush") || n.Contains("fern") || n.Contains("shrub"))
            {
                Transform root = r.transform;
                if (root.parent != null && root.parent.name.ToLowerInvariant().Contains("realistic_forest_bush"))
                    root = root.parent;
                if (!cachedBushes.Contains(root))
                    cachedBushes.Add(root);
            }
        }
    }

    private static float GetHarvestDuration(Transform target, HarvestKind kind, string heldId)
    {
        if (EldaraWorldStore.IsCreativeMode) return 0.14f;

        switch (kind)
        {
            case HarvestKind.Tree:
                if (target != null && target.name.ToLowerInvariant().Contains("bamboo"))
                    return 0.42f;
                return EldaraMinecraftCatalog.IsAxe(heldId)
                    ? EldaraMinecraftCatalog.GetAxeChopDuration(heldId)
                    : 2.85f;

            case HarvestKind.CocoaPod:
                return 0.14f;

            case HarvestKind.Sapling:
                return 0.20f;

            case HarvestKind.Watermelon:
                return 0.20f;

            case HarvestKind.Rock:
                return EldaraMinecraftCatalog.IsPickaxe(heldId)
                    ? EldaraMinecraftCatalog.GetPickaxeMineDuration(heldId)
                    : 4.2f;

            case HarvestKind.Sand:
                return EldaraMinecraftCatalog.IsShovel(heldId) ? 0.34f : 1.05f;

            case HarvestKind.Bush:
                return 0.30f;

            case HarvestKind.MatureCrop:
                return 0.14f;

            default:
                return 2.0f;
        }
    }

    private static string GetDisplayName(Transform target, HarvestKind kind)
    {
        string n = target != null ? target.name.ToLowerInvariant() : "";
        switch (kind)
        {
            case HarvestKind.Tree:
                if (n.Contains("goblin_cursed")) return "Pohon Kutukan Goblin";
                if (n.Contains("bamboo"))   return "Rumpun Bambu Rimba";
                if (n.Contains("gianttree") || n.Contains("ancientgiant")) return "Pohon Rimba Raksasa";
                if (n.Contains("midtree") || n.Contains("jungle")) return "Pohon Rimba";
                if (n.Contains("datepalm")) return "Pohon Kurma Gurun";
                if (n.Contains("palm"))     return "Pohon Kelapa Pantai";
                if (n.Contains("cherry"))   return "Pohon Sakura";
                if (n.Contains("pale"))     return "Pohon Pale Oak";
                if (n.Contains("pine"))     return "Pohon Pinus Rimba";
                if (n.Contains("birch"))    return "Pohon Birch Putih";
                if (n.Contains("autumn"))   return "Pohon Oak Gugur";
                return "Pohon Oak Eldara";

            case HarvestKind.CocoaPod:
            {
                var pod = target != null ? target.GetComponent<JungleCocoaPod>() : null;
                return pod != null ? pod.GetStatusTitle() : "Buah Kakao Rimba";
            }

            case HarvestKind.Sapling:
            {
                var sap = target != null ? target.GetComponent<PlantedSapling>() : null;
                return sap != null ? sap.GetStatusSummary() : "Bibit Pohon";
            }

            case HarvestKind.Watermelon:
            {
                var melon = target != null ? target.GetComponent<JungleWatermelonPlant>() : null;
                return melon != null ? melon.GetStatusTitle() : "Tumbuhan Semangka";
            }

            case HarvestKind.Rock:
                if (n.Contains("_copperore")) return "Urat Bijih Tembaga";
                if (n.Contains("_ironore"))   return "Urat Bijih Besi";
                if (n.Contains("_coalore"))   return "Urat Batu Bara";
                if (n.Contains("_goldore"))    return "Urat Bijih Emas";
                if (n.Contains("_emeraldore")) return "Urat Bijih Zamrud";
                if (n.Contains("_diamondore")) return "Urat Bijih Berlian";
                if (n.Contains("_lapisore"))   return "Urat Lapis Lazuli";
                if (n.Contains("_stone_boulder")) return "Batu Tambang";
                if (n.Contains("toxiccrystal"))     return "Kristal Racun Goblin";
                if (n.Contains("ore"))              return "Urat Bijih Mineral";
                return "Batu Gunung Eldara";

            case HarvestKind.Sand:
                return "Gundukan Pasir Gurun";

            case HarvestKind.Bush:
                if (n.Contains("desertscrub")) return "Semak Kering Gurun";
                return "Semak Rimba";

            case HarvestKind.MatureCrop:
                return "Gandum Eldara (Matang!)";

            default:
                return "";
        }
    }

    private static string GetActionHint(HarvestKind kind, string heldId)
    {
        switch (kind)
        {
            case HarvestKind.Tree:
                if (EldaraMinecraftCatalog.IsAxe(heldId))
                {
                    int axeTier = EldaraMinecraftCatalog.GetTierRank(heldId);
                    return axeTier >= 3
                        ? "[Tahan Klik Kiri] Tebang dengan Kapak (Cepat + Bonus Kayu!)"
                        : "[Tahan Klik Kiri] Tebang dengan Kapak (Cepat!)";
                }
                return "[Tahan Klik Kiri] Tebang Pohon (Tangan kosong lambat • Buat Kapak di Meja Kerajinan)";

            case HarvestKind.Rock:
                if (!EldaraMinecraftCatalog.IsPickaxe(heldId))
                    return "[Butuh Beliung] Tangan kosong tidak menghasilkan batu/bijih — buat Beliung Kayu dulu!";
                int pickTier = EldaraMinecraftCatalog.GetTierRank(heldId);
                if (pickTier <= 1) return "[Beliung Kayu] Tambang Batu & Batu Bara (Upgrade Beliung Batu untuk Besi/Tembaga)";
                if (pickTier == 2) return "[Beliung Batu] Tambang Batu, Bara, Tembaga & Bijih Besi";
                if (pickTier == 3) return "[Beliung Tembaga] Tambang Tembaga, Besi & Bijih Emas";
                if (pickTier <= 5) return "[Beliung Besi/Emas] Tambang Emas, Berlian & Kristal Eldara";
                return "[Beliung Puncak] Tambang Cepat + Bonus Berlian & Kristal Eldara!";

            case HarvestKind.Bush:
                return "[Klik Kiri] Cari Benih Gandum & Daun Obat";

            case HarvestKind.CocoaPod:
                return "[Klik Kiri / E] Panen Biji Coklat (Kakao)";

            case HarvestKind.Sapling:
                return "[Klik Kiri] Cabut & Ambil Kembali  •  [Klik Kanan Ember Air] Siram";

            case HarvestKind.Watermelon:
                return "[Klik Kiri / E] Panen Semangka (tumbuh ulang otomatis)";

            case HarvestKind.MatureCrop:
                return "[Klik Kiri / E] Panen Gandum";

            case HarvestKind.Sand:
                return EldaraMinecraftCatalog.IsShovel(heldId)
                    ? "[Tahan Klik Kiri] Gali Pasir Gurun dengan Sekop (Cepat!)"
                    : "[Tahan Klik Kiri] Ambil Pasir Gurun (Pakai Sekop 3x lebih cepat)";

            default:
                return "";
        }
    }

    private void PlayStrikeFeedback(Transform target, HarvestKind kind, Vector3 hitPt, string heldId)
    {
        PlayerActionStyle animStyle = kind switch
        {
            HarvestKind.Tree       => PlayerActionStyle.ChopWood,
            HarvestKind.Rock       => PlayerActionStyle.MineRock,
            HarvestKind.Bush       => PlayerActionStyle.PlantSeed,
            HarvestKind.MatureCrop => PlayerActionStyle.PlantSeed,
            _                      => PlayerActionStyle.Punch
        };

        if (player != null)
        {
            var ki = player.GetComponent<KiWiraIdle>();
            if (ki != null) ki.TriggerActionSwing(animStyle);
            var heldVis = player.GetComponent<PlayerHeldToolVisual>();
            if (heldVis != null) heldVis.TriggerSwing(animStyle);
        }

        if (kind == HarvestKind.Tree)
        {
            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.WoodChop, 0.70f);
            EldaraGameplayFx.SpawnBurst(hitPt, new Color(0.68f, 0.45f, 0.22f), new Color(0.40f, 0.24f, 0.10f), 11, 3.0f, 0.08f, 1.3f);
            if (target != null && harvestProgress < 1f) StartCoroutine(ShakeTransformRoutine(target, 0.16f, 2.2f));
        }
        else if (kind == HarvestKind.Rock)
        {
            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.StoneMine, 0.68f);
            EldaraGameplayFx.SpawnBurst(hitPt, new Color(0.76f, 0.78f, 0.84f), new Color(1.00f, 0.86f, 0.42f), 12, 3.6f, 0.07f, 1.4f);
            if (target != null && harvestProgress < 1f) StartCoroutine(ShakeTransformRoutine(target, 0.14f, 1.5f));
        }
        else if (kind == HarvestKind.Sand)
        {
            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.SoilTill, 0.62f);
            EldaraGameplayFx.SpawnBurst(hitPt, new Color(0.95f, 0.84f, 0.54f), new Color(0.76f, 0.64f, 0.36f), 12, 2.5f, 0.08f, 1.0f);
            if (target != null && harvestProgress < 1f) StartCoroutine(ShakeTransformRoutine(target, 0.14f, 2.0f));
        }
        else if (kind == HarvestKind.Bush || kind == HarvestKind.Sapling || kind == HarvestKind.Watermelon)
        {
            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.CropHarvest, 0.55f);
            EldaraGameplayFx.SpawnBurst(hitPt, new Color(0.28f, 0.72f, 0.24f), new Color(0.65f, 0.86f, 0.30f), 12, 2.4f, 0.07f, 0.8f);
            if ((kind == HarvestKind.Sapling || kind == HarvestKind.Watermelon) && target != null && harvestProgress < 1f)
                StartCoroutine(ShakeTransformRoutine(target, 0.14f, 3.5f));
        }
    }

    private void CompleteHarvest(Transform target, HarvestKind kind, Vector3 hitPt, string heldId, FarmPlot plot)
    {
        if (kind == HarvestKind.MatureCrop && plot != null)
        {
            plot.TryHarvest();
            return;
        }

        if (kind == HarvestKind.CocoaPod)
        {
            var cocoa = target != null ? target.GetComponent<JungleCocoaPod>() : null;
            if (cocoa != null) cocoa.TryHarvest();
            return;
        }

        if (kind == HarvestKind.Sapling)
        {
            var sap = target != null ? target.GetComponent<PlantedSapling>() : null;
            if (sap != null) sap.TryUprootAndCollect();
            return;
        }

        if (kind == HarvestKind.Watermelon)
        {
            var melon = target != null ? target.GetComponent<JungleWatermelonPlant>() : null;
            if (melon != null) melon.TryHarvestOrUproot(allowUprootPlanted: true);
            return;
        }

        if (target == null) return;
        if (!harvestedTargets.Add(target)) return;

        if (kind == HarvestKind.Tree)
        {
            // Simpan template mesh/material pohon SEBELUM pohon ditebang agar Sapling dapat tumbuh kembali menjadi pohon asli!
            PlantedSapling.CacheTemplateFromTree(target);

            PlantedSapling.TreeSpecies species = PlantedSapling.ParseSpecies(target);
            string saplingId = PlantedSapling.GetSaplingItemId(species);

            bool isBamboo = species == PlantedSapling.TreeSpecies.Bamboo;
            bool isGiantJungle = target.name.ToLowerInvariant().Contains("giant");
            bool hasAxe = EldaraMinecraftCatalog.IsAxe(heldId);
            int axeTier = hasAxe ? EldaraMinecraftCatalog.GetTierRank(heldId) : 0;
            int axeBonus = (!isBamboo && axeTier >= 5) ? 2 : ((!isBamboo && axeTier >= 3) ? 1 : 0);
            int woodQty    = (isBamboo ? Random.Range(4, 8) : (isGiantJungle ? Random.Range(6, 10) : Random.Range(3, 6))) + axeBonus;
            int saplingQty = isBamboo ? 0 : (Random.value < 0.25f ? 2 : 1);

            // Khusus pohon Oak: peluang kecil (~10%) menjatuhkan 1 Apel Segar — tidak terlalu sering seperti Minecraft!
            bool isOakTree = species == PlantedSapling.TreeSpecies.Oak || species == PlantedSapling.TreeSpecies.AutumnOak;
            bool gotApple  = isOakTree && Random.value < 0.10f;

            // Pohon Rimba dapat menjatuhkan Biji Coklat (+ dari Buah Kakao yang menempel di batangnya!)
            int cocoaQty = 0;
            if (species == PlantedSapling.TreeSpecies.Jungle)
            {
                var attachedPods = target.GetComponentsInChildren<JungleCocoaPod>(true);
                for (int c = 0; c < attachedPods.Length; c++)
                {
                    if (attachedPods[c] != null && attachedPods[c].IsRipe) cocoaQty += Random.Range(2, 4);
                }
                if (cocoaQty == 0 && Random.value < 0.45f)
                    cocoaQty = Random.Range(1, 3);
            }

            // Pohon Kurma Gurun menjatuhkan Buah Kurma (2-5 buah) + Sapling Kurma!
            int dateQty = species == PlantedSapling.TreeSpecies.DatePalm ? Random.Range(2, 6) : 0;

            if (hasAxe && Inventory.Instance != null)
            {
                float wear = axeTier >= 6 ? 0.008f : (axeTier >= 4 ? 0.011f : 0.015f);
                Inventory.Instance.DamageDurability(heldId, wear);
            }

            if (PlayerHunger.Instance != null) PlayerHunger.Instance.Consume(isBamboo ? 0.25f : 0.55f);

            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.TreeFall, 0.78f);
            EldaraGameplayFx.SpawnBurst(hitPt + Vector3.up * 0.8f,
                new Color(0.26f, 0.65f, 0.22f), new Color(0.66f, 0.44f, 0.22f), 22, 4.0f, 0.12f, 0.9f);

            Vector3 away = player != null ? (target.position - player.transform.position) : target.forward;
            FallingTreeAnimator.SpawnAndPlay(target, hitPt, away, woodQty, saplingId, saplingQty, gotApple,
                primaryItemId: isBamboo ? "bamboo" : "wood", extraCocoaQty: cocoaQty, extraDateQty: dateQty);
        }
        else if (kind == HarvestKind.Rock)
        {
            bool hasPick = EldaraMinecraftCatalog.IsPickaxe(heldId);
            int pickTier = hasPick ? EldaraMinecraftCatalog.GetTierRank(heldId) : 0;
            bool crystalOrTopPick = pickTier >= 6;
            var caveOrePickup = target.GetComponentInParent<ResourcePickup>();

            // Jalur menambang ala Minecraft (+ sentuhan Tembaga & Kristal Eldara):
            // - Tangan kosong (tanpa Beliung) tidak menghasilkan batu/bijih kecuali di Mode Kreatif!
            if (!hasPick && !EldaraWorldStore.IsCreativeMode)
            {
                if (PlayerHunger.Instance != null) PlayerHunger.Instance.Consume(0.45f);
                EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.RockBreak, 0.65f);
                EldaraGameplayFx.SpawnBurst(hitPt,
                    new Color(0.58f, 0.60f, 0.66f), new Color(0.32f, 0.34f, 0.40f), 14, 3.0f, 0.09f, 1.2f);
                InventoryUI.ShowToast("<color=#FFB85C>Butuh Beliung Kayu!</color> Memecah batu dengan tangan kosong tidak menghasilkan batu atau bijih.");
                StartCoroutine(HideAndRegrowPropRoutine(target, regrowDelay: 120f));
                return;
            }

            int effectiveTier = EldaraWorldStore.IsCreativeMode ? Mathf.Max(pickTier, 6) : pickTier;
            string rockName = target.name.ToLowerInvariant();
            bool isDesertCopperVein = rockName.Contains("_copperore");
            bool isDesertIronVein   = rockName.Contains("_ironore");
            bool isCoalVein         = rockName.Contains("_coalore");
            bool isGoldVein         = rockName.Contains("_goldore");
            bool isEmeraldVein      = rockName.Contains("_emeraldore");
            bool isDiamondVein      = rockName.Contains("_diamondore");
            bool isLapisVein        = rockName.Contains("_lapisore");
            bool isDesertStone      = rockName.Contains("_stone_boulder");

            bool isDedicatedOreVein = isDesertCopperVein || isDesertIronVein || isCoalVein || isGoldVein || isEmeraldVein || isDiamondVein || isLapisVein;
            int addedStone = (caveOrePickup != null || isDedicatedOreVein) ? Random.Range(1, 3) : Random.Range(3, 5);

            // Tier 1 (Kayu): Batu + Batu Bara (dijamin melimpah pada Urat Batu Bara di Plains!)
            int coalQty    = isCoalVein
                ? Random.Range(3, 6)
                : (!isDedicatedOreVein && Random.value < (effectiveTier >= 2 ? 0.58f : 0.48f) ? Random.Range(1, 3) : 0);
            // Tier 2 (Batu): + Bijih Tembaga, Bijih Besi, & Lapis Lazuli
            int copperQty  = isDesertCopperVein
                ? (effectiveTier >= 2 ? Random.Range(2, 5) : 0)
                : (effectiveTier >= 2 && !isDedicatedOreVein && Random.value < (effectiveTier >= 3 ? 0.62f : 0.44f) ? Random.Range(1, 3) : 0);
            int ironQty    = isDesertIronVein
                ? (effectiveTier >= 2 ? Random.Range(2, 5) : 0)
                : (effectiveTier >= 2 && !isDedicatedOreVein && Random.value < (effectiveTier >= 3 ? 0.62f : 0.42f) ? Random.Range(1, 3) : 0);
            int lapisQty   = isLapisVein
                ? (effectiveTier >= 2 ? Random.Range(3, 7) : 0)
                : 0;
            // Tier 3 (Tembaga Eldara / Besi): + Bijih Emas & Zamrud
            int goldQty    = isGoldVein
                ? (effectiveTier >= 3 ? Random.Range(2, 5) : 0)
                : (effectiveTier >= 3 && !isDedicatedOreVein && Random.value < (effectiveTier >= 4 ? 0.34f : 0.20f) ? Random.Range(1, 2) : 0);
            int emeraldQty = isEmeraldVein
                ? (effectiveTier >= 3 ? Random.Range(1, 4) : 0)
                : 0;
            // Tier 4+ (Besi / Emas / Berlian / Kristal / Netherite): + Berlian & Kristal Eldara
            int diamondQty = isDiamondVein
                ? (effectiveTier >= 4 ? Random.Range(1, 3) : 0)
                : (effectiveTier >= 4 && !isDedicatedOreVein && Random.value < (crystalOrTopPick ? 0.24f : 0.12f) ? 1 : 0);
            int crystalQty = effectiveTier >= 4 && !isDedicatedOreVein && Random.value < (crystalOrTopPick ? 0.30f : 0.14f) ? 1 : 0;

            if ((isDesertCopperVein || isDesertIronVein || isLapisVein) && effectiveTier < 2)
                InventoryUI.ShowToast("<color=#FFB85C>Butuh Beliung Batu!</color> Upgrade ke Beliung Batu agar bisa menambang Tembaga, Besi, & Lapis Lazuli.");
            else if ((isGoldVein || isEmeraldVein) && effectiveTier < 3)
                InventoryUI.ShowToast("<color=#52F29A>Butuh Beliung Tembaga / Besi!</color> Upgrade beliung agar bisa menambang Emas & Zamrud.");
            else if (isDiamondVein && effectiveTier < 4)
                InventoryUI.ShowToast("<color=#64E8FF>Butuh Beliung Besi ke atas!</color> Upgrade beliung agar bisa menambang Bijih Berlian.");

            float regrowTime = isDiamondVein ? 170f : (isEmeraldVein ? 150f : (isGoldVein ? 140f : (isLapisVein ? 125f : (isDesertCopperVein ? 110f : (isDesertIronVein ? 120f : (isCoalVein ? 90f : (isDesertStone ? 95f : 180f)))))));

            if (Inventory.Instance != null)
            {
                if (caveOrePickup != null && !string.IsNullOrEmpty(caveOrePickup.itemId))
                {
                    int veinQty = caveOrePickup.amount + (hasPick ? 1 : 0) + (crystalOrTopPick ? 1 : 0);
                    Inventory.Instance.Add(caveOrePickup.itemId, veinQty);
                    Inventory.Instance.Add("stone", addedStone);
                    if (QuestManager.Instance != null)
                        QuestManager.Instance.Report(QuestObjective.Type.Collect, caveOrePickup.itemId, veinQty);
                }
                else
                {
                    Inventory.Instance.Add("stone", addedStone);
                    if (coalQty > 0)    Inventory.Instance.Add("coal", coalQty);
                    if (copperQty > 0)  Inventory.Instance.Add("copper_ore", copperQty);
                    if (ironQty > 0)    Inventory.Instance.Add("iron_ore", ironQty);
                    if (lapisQty > 0)   Inventory.Instance.Add("lapis_lazuli", lapisQty);
                    if (goldQty > 0)    Inventory.Instance.Add("gold_ore", goldQty);
                    if (emeraldQty > 0) Inventory.Instance.Add("emerald", emeraldQty);
                    if (diamondQty > 0) Inventory.Instance.Add("diamond", diamondQty);
                    if (crystalQty > 0) Inventory.Instance.Add("crystal_ore", crystalQty);
                }
                if (hasPick)
                {
                    float wear = crystalOrTopPick ? 0.008f : (effectiveTier >= 4 ? 0.012f : 0.016f);
                    Inventory.Instance.DamageDurability(heldId, wear);
                }
            }
            if (QuestManager.Instance != null)
            {
                QuestManager.Instance.Report(QuestObjective.Type.Collect, "stone", addedStone);
                if (caveOrePickup == null && ironQty > 0) QuestManager.Instance.Report(QuestObjective.Type.Collect, "iron_ore", ironQty);
            }
            if (PlayerHunger.Instance != null) PlayerHunger.Instance.Consume(0.55f);

            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.RockBreak, 0.76f);
            EldaraGameplayFx.SpawnBurst(hitPt,
                new Color(0.58f, 0.60f, 0.66f), new Color(0.32f, 0.34f, 0.40f), 22, 4.2f, 0.11f, 1.5f);

            StartCoroutine(HideAndRegrowPropRoutine(target, regrowDelay: regrowTime));
        }
        else if (kind == HarvestKind.Sand)
        {
            bool hasShovel = EldaraMinecraftCatalog.IsShovel(heldId);
            int sandQty = hasShovel ? Random.Range(3, 6) : Random.Range(2, 4);

            if (Inventory.Instance != null)
            {
                Inventory.Instance.Add("sand", sandQty);
                if (hasShovel) Inventory.Instance.DamageDurability(heldId, 0.010f);
            }
            if (PlayerHunger.Instance != null) PlayerHunger.Instance.Consume(0.25f);

            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.SoilTill, 0.72f);
            EldaraGameplayFx.SpawnBurst(hitPt,
                new Color(0.95f, 0.84f, 0.54f), new Color(0.76f, 0.64f, 0.36f), 20, 3.2f, 0.09f, 1.1f);

            StartCoroutine(HideAndRegrowPropRoutine(target, regrowDelay: 75f));
        }
        else if (kind == HarvestKind.Bush)
        {
            int seedQty = Random.Range(1, 4);
            bool gotHerb = Random.value < 0.30f;

            if (Inventory.Instance != null)
            {
                Inventory.Instance.Add("wheat_seeds", seedQty);
                if (gotHerb) Inventory.Instance.Add("rare_herb", 1);
            }
            if (PlayerHunger.Instance != null) PlayerHunger.Instance.Consume(0.20f);

            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.CropHarvest, 0.65f);
            EldaraGameplayFx.SpawnBurst(hitPt,
                new Color(0.28f, 0.74f, 0.24f), new Color(0.84f, 0.90f, 0.34f), 16, 2.8f, 0.08f, 0.8f);

            StartCoroutine(HideAndRegrowPropRoutine(target, regrowDelay: 120f));
        }
    }

    private IEnumerator ShakeTransformRoutine(Transform tr, float duration, float angleAmp)
    {
        if (tr == null || harvestedTargets.Contains(tr)) yield break;
        Quaternion origRot = tr.localRotation;
        float elapsed = 0f;
        while (elapsed < duration && tr != null && !harvestedTargets.Contains(tr))
        {
            elapsed += Time.deltaTime;
            float decay = 1f - (elapsed / duration);
            float wobble = Mathf.Sin(elapsed * 52f) * angleAmp * decay;
            tr.localRotation = origRot * Quaternion.Euler(wobble, 0f, wobble * 0.7f);
            yield return null;
        }
        if (tr != null && !harvestedTargets.Contains(tr)) tr.localRotation = origRot;
    }

    private IEnumerator HideAndRegrowPropRoutine(Transform prop, float regrowDelay)
    {
        if (prop == null) yield break;
        Vector3 origScale = prop.localScale;
        prop.gameObject.SetActive(false);

        yield return new WaitForSeconds(regrowDelay);

        if (prop != null)
        {
            prop.localScale = origScale;
            prop.gameObject.SetActive(true);
        }
        harvestedTargets.Remove(prop);
    }

    private void ResetHarvestProgress()
    {
        activeTarget = null;
        activeKind = HarvestKind.None;
        harvestProgress = 0f;
        Progress01 = 0f;
        IsActivelyHarvesting = false;
    }
}

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Sistem Berkebun (Farming) bergaya Minecraft untuk Legenda Desa Eldara:
/// - Pegang Cangkul (hoe_iron) -> arahkan ke tanah rumput (tampil bingkai pratinjau grid halus) -> Klik Kanan untuk membajak.
/// - Pegang Benih Gandum (wheat_seeds) -> Klik Kanan pada Lahan Kebun untuk menanam.
/// - Pegang Ember Air (water_bucket) -> Klik Kanan pada Lahan Kebun untuk menyiram (tumbuh 2x lebih cepat).
/// - Panen gandum matang dengan Klik Kiri atau [E].
/// Otomatis aktif di semua scene gameplay.
/// </summary>
[DefaultExecutionOrder(-10)]
public class EldaraFarmingSystem : MonoBehaviour
{
    public static EldaraFarmingSystem Instance { get; private set; }
    private static int consumedUseFrame = -1;
    public static bool ConsumedUseThisFrame => Time.frameCount == consumedUseFrame;

    public string CurrentFarmLabel { get; private set; }
    public string CurrentFarmHint  { get; private set; }

    private const float FarmReach              = 5.8f;
    private const float SaplingReach           = 6.4f;
    private const float GridStep               = 1.45f;
    private const float MaxHoeSlopeNormalY     = 0.56f; // ~56 deg agar tanah & bukit Bioma Jungle selalu bisa dicangkul!
    private const float MaxSaplingSlopeNormalY = 0.42f; // ~65 deg agar lereng bukit bisa ditanami pohon & bambu

    private PlayerController player;
    private GameObject tillPreviewGo;
    private Material tillPreviewMat;
    private Vector3 previewPos;
    private Vector3 previewNormal;
    private bool canTillAtPreview;
    private FarmPlot lookedPlot;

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
        EnsureExists();
    }

    public static EldaraFarmingSystem EnsureExists()
    {
        if (!Application.isPlaying) return Instance;
        if (Instance != null && Instance.gameObject != null) return Instance;

        var existing = FindFirstObjectByType<EldaraFarmingSystem>();
        if (existing != null) { Instance = existing; return Instance; }

        var go = new GameObject("[EldaraFarmingSystem]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<EldaraFarmingSystem>();
        return Instance;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        CurrentFarmLabel = null;
        CurrentFarmHint  = null;
        lookedPlot = null;
        canTillAtPreview = false;

        if (SceneManager.GetActiveScene().name == "MainMenu" || Time.timeScale <= 0.001f)
        {
            HidePreview();
            return;
        }

        if (BuildMode.Active ||
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) ||
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            EldaraWorldMapUI.IsFullMapOpen)
        {
            HidePreview();
            return;
        }

        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (player == null || player.inputLocked || Cursor.lockState != CursorLockMode.Locked) { HidePreview(); return; }

        Camera cam = Camera.main;
        if (cam == null) { HidePreview(); return; }

        string heldId = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;
        bool holdingHoe        = EldaraMinecraftCatalog.IsHoe(heldId);
        bool holdingSeeds      = heldId == "wheat_seeds";
        bool holdingMelonSeeds = heldId == "melon_seeds";
        bool holdingWater      = heldId == "water_bucket";
        bool holdingSapling    = PlantedSapling.IsSaplingItemId(heldId);
        bool holdingCocoa      = heldId == "cocoa_beans";
        bool wantsGroundRay    = holdingHoe || holdingSapling || holdingSeeds || holdingMelonSeeds;

        // Raycast dari tengah layar (abaikan collider pemain & vegetasi penutup seperti semak/rumput saat membidik tanah!)
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 playerChest = player.transform.position + Vector3.up * 1.1f;

        var rayHits = Physics.RaycastAll(ray, 14f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(rayHits, (a, b) => a.distance.CompareTo(b.distance));

        bool hasHit = false;
        RaycastHit hit = default;
        for (int i = 0; i < rayHits.Length; i++)
        {
            var c = rayHits[i].collider;
            if (c == null) continue;
            if (c.GetComponentInParent<PlayerController>() != null) continue;
            if (wantsGroundRay && IsDecorativeFoliageCollider(c)) continue;
            hit = rayHits[i];
            hasHit = true;
            break;
        }

        float maxReach = holdingSapling ? SaplingReach : FarmReach;
        if (hasHit)
        {
            float distFromPlayer = Vector3.Distance(playerChest, hit.point);
            if (distFromPlayer <= maxReach)
            {
                // 1. Apakah membidik FarmPlot yang sudah ada?
                var plot = hit.collider.GetComponentInParent<FarmPlot>();
                if (plot != null)
                {
                    lookedPlot = plot;
                    CurrentFarmLabel = plot.GetStatusSummary();
                    CurrentFarmHint  = plot.GetActionHint();
                    HidePreview();

                    if (EldaraInputBindings.WasPressedThisFrame(ControlAction.UsePlaceItem))
                    {
                        if (holdingWater)
                        {
                            if (plot.TryWater())
                            {
                                consumedUseFrame = Time.frameCount;
                                TriggerArmSwing(PlayerActionStyle.PlantSeed, plot.transform.position);
                            }
                        }
                        else if (holdingSeeds || (!holdingSapling && !holdingMelonSeeds && !holdingHoe && !holdingCocoa && !plot.HasCrop))
                        {
                            if (plot.TryPlantSeed())
                            {
                                consumedUseFrame = Time.frameCount;
                                TriggerArmSwing(PlayerActionStyle.PlantSeed, plot.transform.position);
                            }
                        }
                    }
                    return;
                }

                // 1B. Apakah membidik Bibit Pohon (PlantedSapling) yang sedang tumbuh?
                var sapling = hit.collider.GetComponentInParent<PlantedSapling>();
                if (sapling != null)
                {
                    CurrentFarmLabel = sapling.GetStatusSummary();
                    CurrentFarmHint  = sapling.GetActionHint();
                    HidePreview();

                    if (EldaraInputBindings.WasPressedThisFrame(ControlAction.UsePlaceItem) && holdingWater)
                    {
                        if (sapling.TryWater())
                        {
                            consumedUseFrame = Time.frameCount;
                            TriggerArmSwing(PlayerActionStyle.PlantSeed, sapling.transform.position);
                        }
                    }
                    return;
                }

                // 1C. Apakah membidik Buah Kakao (JungleCocoaPod) atau Batang Pohon Rimba untuk menanam Biji Coklat?
                var existingCocoa = hit.collider.GetComponentInParent<JungleCocoaPod>();
                if (existingCocoa != null)
                {
                    CurrentFarmLabel = existingCocoa.GetStatusTitle();
                    CurrentFarmHint  = holdingWater && !existingCocoa.IsRipe
                        ? "[Klik Kanan dengan Ember Air] Siram agar 2x lebih cepat matang"
                        : existingCocoa.GetStatusHint();
                    HidePreview();

                    if (EldaraInputBindings.WasPressedThisFrame(ControlAction.UsePlaceItem))
                    {
                        if (holdingWater && !existingCocoa.IsRipe)
                        {
                            if (existingCocoa.TryWater())
                            {
                                consumedUseFrame = Time.frameCount;
                                TriggerArmSwing(PlayerActionStyle.PlantSeed, existingCocoa.transform.position);
                            }
                        }
                        else if (existingCocoa.IsRipe)
                        {
                            if (existingCocoa.TryHarvest())
                            {
                                consumedUseFrame = Time.frameCount;
                                TriggerArmSwing(PlayerActionStyle.PlantSeed, existingCocoa.transform.position);
                            }
                        }
                    }
                    return;
                }

                if (holdingCocoa && JungleCocoaPod.IsJungleTreeTrunkCollider(hit.collider, out Transform jungleTreeRoot))
                {
                    bool verticalSide = Mathf.Abs(hit.normal.y) < 0.55f && hit.point.y >= jungleTreeRoot.position.y + 0.8f;
                    bool podNearby = HasCocoaPodNear(hit.point, 0.58f);
                    bool canPlantCocoa = verticalSide && !podNearby;
                    CurrentFarmLabel = "Batang Pohon Rimba";
                    CurrentFarmHint  = canPlantCocoa
                        ? "[Klik Kanan] Tanam Biji Coklat (Kakao)"
                        : (podNearby ? "Sudah ada Buah Kakao di titik ini" : "Arahkan ke sisi samping batang pohon");
                    HidePreview();

                    if (canPlantCocoa && EldaraInputBindings.WasPressedThisFrame(ControlAction.UsePlaceItem))
                    {
                        if (Inventory.Instance != null && Inventory.Instance.Remove("cocoa_beans", 1))
                        {
                            consumedUseFrame = Time.frameCount;
                            JungleCocoaPod.PlantOnTree(jungleTreeRoot, hit.point, hit.normal, initialStage: 0, isPlayerPlanted: true);
                            TriggerArmSwing(PlayerActionStyle.PlantSeed, hit.point);
                            InventoryUI.ShowToast("<color=#D98B4C>Menanam Biji Coklat!</color> Tunggu hingga coklat matang atau siram Ember Air.");
                        }
                    }
                    return;
                }

                // 1D. Apakah membidik Tumbuhan Semangka (JungleWatermelonPlant)?
                var existingMelon = hit.collider.GetComponentInParent<JungleWatermelonPlant>();
                if (existingMelon != null)
                {
                    CurrentFarmLabel = existingMelon.GetStatusTitle();
                    CurrentFarmHint  = holdingWater && !existingMelon.IsRipe
                        ? "[Klik Kanan dengan Ember Air] Siram agar 2x lebih cepat berbuah"
                        : existingMelon.GetActionHint();
                    HidePreview();

                    if (EldaraInputBindings.WasPressedThisFrame(ControlAction.UsePlaceItem))
                    {
                        if (holdingWater && !existingMelon.IsRipe)
                        {
                            if (existingMelon.TryWater())
                            {
                                consumedUseFrame = Time.frameCount;
                                TriggerArmSwing(PlayerActionStyle.PlantSeed, existingMelon.transform.position);
                            }
                        }
                        else if (existingMelon.IsRipe)
                        {
                            if (existingMelon.TryHarvestOrUproot(allowUprootPlanted: false))
                            {
                                consumedUseFrame = Time.frameCount;
                                TriggerArmSwing(PlayerActionStyle.PlantSeed, existingMelon.transform.position);
                            }
                        }
                    }
                    return;
                }

                // 2. Jika memegang Cangkul, Sapling/Bambu, Benih Gandum, atau Benih Semangka di permukaan tanah
                if ((holdingHoe || holdingSapling || holdingSeeds || holdingMelonSeeds) && IsNaturalGroundCollider(hit.collider))
                {
                    Vector3 snapped = hit.point;
                    Collider groundCol = hit.collider;
                    previewNormal = hit.normal;

                    if (holdingHoe)
                    {
                        snapped = SnapToFarmGrid(hit.point);
                        // Sample ulang tinggi permukaan khusus grid cangkul agar petak duduk rata
                        var downHits = Physics.RaycastAll(snapped + Vector3.up * 2.5f, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore);
                        System.Array.Sort(downHits, (a, b) => a.distance.CompareTo(b.distance));
                        for (int i = 0; i < downHits.Length; i++)
                        {
                            if (IsNaturalGroundCollider(downHits[i].collider))
                            {
                                snapped = downHits[i].point;
                                previewNormal = downHits[i].normal;
                                groundCol = downHits[i].collider;
                                break;
                            }
                        }
                    }

                    previewPos = snapped;
                    bool usesSlopeWide = holdingSapling || holdingMelonSeeds;
                    float minNormalY = usesSlopeWide ? MaxSaplingSlopeNormalY : MaxHoeSlopeNormalY;
                    bool slopeOk = previewNormal.y >= minNormalY;
                    bool onSandGround = IsSandGround(snapped, groundCol);
                    bool canGrowOnSand = holdingSapling && (heldId == "sapling_palm" || heldId == "sapling_date_palm");
                    bool sandBlocks = onSandGround && !canGrowOnSand;
                    float minClearance = holdingSapling ? 2.4f : (holdingMelonSeeds ? 1.55f : 1.12f);
                    bool blocked = !slopeOk
                        || sandBlocks
                        || HasPlotNear(snapped, 1.12f)
                        || HasSaplingNear(snapped, minClearance)
                        || HasMelonNear(snapped, holdingMelonSeeds ? 1.55f : 0.95f)
                        || IsBlockedByObstacle(snapped, previewNormal, groundCol, usesSlopeWide);
                    canTillAtPreview = !blocked;

                    ShowPreview(previewPos, previewNormal, canTillAtPreview);
                    if (holdingSapling)
                    {
                        var sapDef = ItemDatabase.Get(heldId);
                        string sapName = sapDef != null ? sapDef.name : "Bibit Pohon";
                        if (sandBlocks)
                        {
                            CurrentFarmLabel = "Pasir (Tidak Dapat Ditanami)";
                            CurrentFarmHint  = "Pohon ini butuh tanah subur! (Hanya Bibit Kelapa & Kurma yang bisa ditanam di pasir.)";
                        }
                        else if (!slopeOk)
                        {
                            CurrentFarmLabel = "Lereng Terlalu Curam";
                            CurrentFarmHint  = "Cari lereng atau permukaan tanah yang sedikit lebih landai";
                        }
                        else
                        {
                            CurrentFarmLabel = canTillAtPreview ? (onSandGround ? "Pasir Pantai / Oasis" : "Tanah Subur") : "Area Terlalu Sempit / Terhalang";
                            CurrentFarmHint  = canTillAtPreview ? $"[Klik Kanan] Tanam {sapName}" : "Beri jarak sedikit dari pohon/bangunan lain";
                        }

                        if (canTillAtPreview && EldaraInputBindings.WasPressedThisFrame(ControlAction.UsePlaceItem))
                        {
                            consumedUseFrame = Time.frameCount;
                            PerformPlantSapling(heldId, previewPos, previewNormal);
                        }
                    }
                    else if (holdingMelonSeeds)
                    {
                        if (onSandGround)
                        {
                            CurrentFarmLabel = "Pasir (Tidak Dapat Ditanami)";
                            CurrentFarmHint  = "Semangka tidak bisa ditanam di pasir! Tanam di tanah subur desa, Jungle, atau mana saja.";
                        }
                        else if (!slopeOk)
                        {
                            CurrentFarmLabel = "Lereng Terlalu Curam";
                            CurrentFarmHint  = "Cari permukaan tanah yang sedikit lebih landai";
                        }
                        else
                        {
                            CurrentFarmLabel = canTillAtPreview ? "Tanah Subur" : "Area Terlalu Sempit / Terhalang";
                            CurrentFarmHint  = canTillAtPreview ? "[Klik Kanan] Tanam Benih Semangka" : "Beri jarak dari tumbuhan lain atau bangunan";
                        }

                        if (canTillAtPreview && EldaraInputBindings.WasPressedThisFrame(ControlAction.UsePlaceItem))
                        {
                            consumedUseFrame = Time.frameCount;
                            PerformPlantMelonSeeds(previewPos, previewNormal);
                        }
                    }
                    else if (holdingSeeds)
                    {
                        HidePreview();
                        CurrentFarmLabel = onSandGround ? "Pasir (Tidak Dapat Ditanami)" : "Tanah Belum Dibajak";
                        CurrentFarmHint  = onSandGround
                            ? "Pasir tidak dapat ditanami! Cari tanah subur desa atau tepi hijau Oasis."
                            : "Bajak tanah ini dengan Cangkul terlebih dahulu sebelum menanam benih";
                    }
                    else
                    {
                        if (onSandGround)
                        {
                            CurrentFarmLabel = "Pasir (Tidak Dapat Ditanami)";
                            CurrentFarmHint  = "Pasir tidak bisa dibajak jadi kebun! Cari tanah subur atau tepi hijau Oasis.";
                        }
                        else if (!slopeOk)
                        {
                            CurrentFarmLabel = "Lereng Terlalu Miring untuk Kebun";
                            CurrentFarmHint  = "Cari area tanah yang lebih datar untuk membajak";
                        }
                        else
                        {
                            CurrentFarmLabel = canTillAtPreview ? "Tanah Subur" : "Terhalang / Sudah Dibajak";
                            CurrentFarmHint  = canTillAtPreview ? "[Klik Kanan] Bajak jadi Lahan Kebun" : "Cari area tanah lapang";
                        }

                        if (canTillAtPreview && EldaraInputBindings.WasPressedThisFrame(ControlAction.UsePlaceItem))
                        {
                            consumedUseFrame = Time.frameCount;
                            PerformTill(previewPos, previewNormal);
                        }
                    }
                    return;
                }
            }
        }

        HidePreview();
    }

    private void PerformTill(Vector3 pos, Vector3 normal)
    {
        FarmPlot.CreateAt(pos, normal);
        TriggerArmSwing(PlayerActionStyle.TillFarm, pos);
        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.SoilTill, 0.72f);
        EldaraGameplayFx.SpawnBurst(pos + Vector3.up * 0.14f,
            new Color(0.42f, 0.28f, 0.15f), new Color(0.24f, 0.16f, 0.08f), 16, 2.8f, 0.09f, 1.3f);

        string heldHoe = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;
        if (!EldaraMinecraftCatalog.IsHoe(heldHoe)) heldHoe = "hoe_wood";
        int hoeTier = EldaraMinecraftCatalog.GetTierRank(heldHoe);
        float wear = hoeTier >= 6 ? 0.006f : (hoeTier >= 4 ? 0.009f : 0.014f);
        if (Inventory.Instance != null) Inventory.Instance.DamageDurability(heldHoe, wear);
        if (PlayerHunger.Instance != null) PlayerHunger.Instance.Consume(0.32f);
    }

    private void PerformPlantSapling(string saplingItemId, Vector3 pos, Vector3 normal)
    {
        if (Inventory.Instance == null || !Inventory.Instance.Remove(saplingItemId, 1)) return;

        PlantedSapling.TreeSpecies species = PlantedSapling.ParseSpecies(saplingItemId);
        PlantedSapling.PlantAt(species, pos, normal);
        TriggerArmSwing(PlayerActionStyle.PlantSeed, pos);

        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlantSeed, 0.68f);
        EldaraGameplayFx.SpawnBurst(pos + Vector3.up * 0.2f,
            new Color(0.32f, 0.78f, 0.26f), new Color(0.42f, 0.28f, 0.14f), 14, 2.5f, 0.08f, 1.1f);

        InventoryUI.ShowToast($"<color=#7CFF88>Menanam {PlantedSapling.GetDisplayName(species)}!</color> Siram Ember Air untuk cepat tumbuh.");
    }

    private void PerformPlantMelonSeeds(Vector3 pos, Vector3 normal)
    {
        if (Inventory.Instance == null || !Inventory.Instance.Remove("melon_seeds", 1)) return;

        JungleWatermelonPlant.PlantAt(pos, normal, isWild: false);
        TriggerArmSwing(PlayerActionStyle.PlantSeed, pos);

        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlantSeed, 0.68f);
        EldaraGameplayFx.SpawnBurst(pos + Vector3.up * 0.2f,
            new Color(0.28f, 0.80f, 0.24f), new Color(0.95f, 0.34f, 0.34f), 14, 2.5f, 0.08f, 1.0f);

        InventoryUI.ShowToast("<color=#7CFF88>Menanam Benih Semangka!</color> Siram Ember Air agar lebih cepat berbuah.");
    }

    private void TriggerArmSwing(PlayerActionStyle style, Vector3 lookTarget)
    {
        if (player == null) return;

        if (CameraRig.Instance != null && !CameraRig.Instance.IsFirstPerson)
        {
            Vector3 toPt = lookTarget - player.transform.position;
            toPt.y = 0f;
            if (toPt.sqrMagnitude > 0.04f)
                player.transform.rotation = Quaternion.LookRotation(toPt.normalized, Vector3.up);
        }

        var ki = player.GetComponent<KiWiraIdle>();
        if (ki != null) ki.TriggerActionSwing(style);
        var heldVis = player.GetComponent<PlayerHeldToolVisual>();
        if (heldVis != null) heldVis.TriggerSwing(style);
    }

    private static bool IsNaturalGroundCollider(Collider col)
    {
        if (col == null) return false;
        if (col.gameObject.layer == 4) return false; // Water

        if (col.GetComponentInParent<PlayerController>() != null) return false;
        if (col.GetComponentInParent<NpcMover>() != null) return false;
        if (col.GetComponentInParent<GoblinAI>() != null) return false;
        if (col.GetComponentInParent<FarmPlot>() != null) return false;
        if (col.GetComponentInParent<PlantedSapling>() != null) return false;
        if (col.GetComponentInParent<JungleWatermelonPlant>() != null) return false;

        string n = col.name.ToLowerInvariant();
        string parentN = col.transform.parent != null ? col.transform.parent.name.ToLowerInvariant() : "";

        // Tolak jalan batu, bangunan, pagar, sumur, gua, pohon, batu, portal, air
        if (n.Contains("road") || n.Contains("path") || n.Contains("cobble") || n.Contains("wall") ||
            n.Contains("house") || n.Contains("roof") || n.Contains("floor") || n.Contains("deck") ||
            n.Contains("tower") || n.Contains("well") || n.Contains("boulder") || n.Contains("rock") ||
            n.Contains("tree") || n.Contains("stump") || n.Contains("fence") || n.Contains("bridge") ||
            n.Contains("portal") || n.Contains("water") || n.Contains("lake") || n.Contains("river") ||
            n.Contains("cave") || n.Contains("entryramp"))
            return false;

        if (col is TerrainCollider) return true;

        return n.Contains("ground") || n.Contains("terrain") || n.Contains("grass") ||
               n.Contains("yard") || n.Contains("chunk") || n.Contains("dirt") ||
               n.Contains("tanah") || n.Contains("sand") || n.Contains("meadow") ||
               n.Contains("moss") || n.Contains("loam") || n.Contains("earth") ||
               parentN.Contains("terrain") || parentN.Contains("ground");
    }

    private static bool IsDecorativeFoliageCollider(Collider col)
    {
        if (col == null) return false;
        if (col.GetComponentInParent<JungleCocoaPod>() != null) return false;
        if (col.GetComponentInParent<FarmPlot>() != null) return false;
        if (col.GetComponentInParent<PlantedSapling>() != null) return false;
        if (col.GetComponentInParent<JungleWatermelonPlant>() != null) return false;
        string n = col.name.ToLowerInvariant();
        string pn = col.transform.parent != null ? col.transform.parent.name.ToLowerInvariant() : "";
        return n.Contains("bush") || n.Contains("fern") || n.Contains("shrub") || n.Contains("semak") ||
               n.Contains("grass") || n.Contains("flower") || n.Contains("vine") || n.Contains("kelp") ||
               n.Contains("lotus") || n.Contains("petal") ||
               pn.Contains("bush") || pn.Contains("shrub") || pn.Contains("lotus");
    }

    private static bool HasCocoaPodNear(Vector3 pos, float minDist)
    {
        float sq = minDist * minDist;
        var cols = Physics.OverlapSphere(pos, minDist, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] == null) continue;
            var pod = cols[i].GetComponentInParent<JungleCocoaPod>();
            if (pod != null && (pod.transform.position - pos).sqrMagnitude < sq) return true;
        }
        return false;
    }

    private static Vector3 SnapToFarmGrid(Vector3 pos)
    {
        return new Vector3(
            Mathf.Round(pos.x / GridStep) * GridStep,
            pos.y,
            Mathf.Round(pos.z / GridStep) * GridStep
        );
    }

    /// <summary>
    /// Mengembalikan true bila titik berada di pasir gurun kering (Bioma Desert di luar sabuk rumput hijau Oasis).
    /// Pasir gurun kering tidak dapat ditanami pohon maupun dibajak menjadi kebun.
    /// </summary>
    private static bool IsDryDesertSand(Vector3 pos)
    {
        if (SceneManager.GetActiveScene().name != "SampleScene") return false;
        if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(pos.x, pos.z) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert)
            return false;

        // Sabuk rumput hijau tepat di tepi 5 Danau Oasis tetap subur & bisa ditanami Sapling Kurma/pohon!
        Vector2 p2 = new Vector2(pos.x, pos.z);
        var lakes = Eldara.SmoothMinecraftWorldGenerator.NaturalLakes;
        for (int i = 0; i < lakes.Length; i++)
        {
            if (!lakes[i].name.Contains("Oasis")) continue;
            float fertileR = lakes[i].radius + 18.5f;
            if ((p2 - lakes[i].centerXZ).sqrMagnitude <= fertileR * fertileR)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Mengembalikan true bila titik berada di permukaan pasir (Pasir Gurun kering maupun Pantai pasir),
    /// sehingga tumbuhan semangka, pohon, atau kebun tidak bisa ditanam di pasir.
    /// </summary>
    private static bool IsSandGround(Vector3 pos, Collider groundCol)
    {
        if (groundCol != null)
        {
            string cn = groundCol.name.ToLowerInvariant();
            if (cn.Contains("sand") || cn.Contains("pasir")) return true;
        }
        if (IsDryDesertSand(pos)) return true;

        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            var biome = Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(pos.x, pos.z);
            if (biome == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Ocean ||
                Eldara.SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(pos.x, pos.z, 2.0f))
            {
                Eldara.SmoothMinecraftWorldGenerator.SampleBiomeVertexColor(pos.x, pos.z, pos.y, out float nonGrass, out float matType);
                if (nonGrass >= 0.50f && matType <= 0.42f) return true;
            }
        }
        return false;
    }

    private static bool HasMelonNear(Vector3 pos, float minDist)
    {
        float sq = minDist * minDist;
        for (int i = 0; i < JungleWatermelonPlant.AllMelons.Count; i++)
        {
            var m = JungleWatermelonPlant.AllMelons[i];
            if (m == null) continue;
            Vector3 d = m.transform.position - pos;
            d.y = 0f;
            if (d.sqrMagnitude < sq) return true;
        }
        return false;
    }

    private static bool HasPlotNear(Vector3 pos, float minDist)
    {
        float sq = minDist * minDist;
        for (int i = 0; i < FarmPlot.AllPlots.Count; i++)
        {
            var p = FarmPlot.AllPlots[i];
            if (p == null) continue;
            Vector3 d = p.transform.position - pos;
            d.y = 0f;
            if (d.sqrMagnitude < sq) return true;
        }
        return false;
    }

    private static bool HasSaplingNear(Vector3 pos, float minDist)
    {
        float sq = minDist * minDist;
        for (int i = 0; i < PlantedSapling.AllSaplings.Count; i++)
        {
            var s = PlantedSapling.AllSaplings[i];
            if (s == null) continue;
            Vector3 d = s.transform.position - pos;
            d.y = 0f;
            if (d.sqrMagnitude < sq) return true;
        }
        return false;
    }

    private static bool IsBlockedByObstacle(Vector3 pos, Vector3 normal, Collider groundCol, bool forSapling)
    {
        Vector3 upN = normal.sqrMagnitude > 0.01f ? normal.normalized : Vector3.up;
        // Sejajarkan kotak deteksi mengikuti kemiringan lereng agar sisi menanjak bukit tidak terhitung halangan!
        Vector3 boxCenter = pos + upN * (forSapling ? 0.90f : 0.72f);
        Vector3 halfExtents = forSapling ? new Vector3(0.42f, 0.55f, 0.42f) : new Vector3(0.38f, 0.42f, 0.38f);
        Quaternion boxRot = Quaternion.FromToRotation(Vector3.up, upN);

        var hits = Physics.OverlapBox(boxCenter, halfExtents, boxRot, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i];
            if (c == null || c == groundCol) continue;
            if (c.GetComponentInParent<PlayerController>() != null) continue;
            if (IsNaturalGroundCollider(c) || IsDecorativeFoliageCollider(c)) continue;
            return true;
        }
        return false;
    }

    private void ShowPreview(Vector3 pos, Vector3 normal, bool valid)
    {
        if (tillPreviewGo == null)
        {
            tillPreviewGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tillPreviewGo.name = "FarmTillPreview";
            Destroy(tillPreviewGo.GetComponent<Collider>());
            tillPreviewGo.transform.localScale = new Vector3(1.32f, 0.04f, 1.32f);

            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            tillPreviewMat = new Material(sh);
            if (tillPreviewMat.HasProperty("_Surface")) tillPreviewMat.SetFloat("_Surface", 1f);
            tillPreviewMat.renderQueue = 3000;
            tillPreviewGo.GetComponent<Renderer>().sharedMaterial = tillPreviewMat;
        }

        tillPreviewGo.SetActive(true);
        tillPreviewGo.transform.position = pos + normal * 0.045f;
        tillPreviewGo.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal);

        Color c = valid ? new Color(0.45f, 0.96f, 0.42f, 0.42f) : new Color(0.95f, 0.28f, 0.26f, 0.42f);
        if (tillPreviewMat.HasProperty("_BaseColor")) tillPreviewMat.SetColor("_BaseColor", c);
        if (tillPreviewMat.HasProperty("_Color")) tillPreviewMat.SetColor("_Color", c);
    }

    private void HidePreview()
    {
        if (tillPreviewGo != null && tillPreviewGo.activeSelf)
            tillPreviewGo.SetActive(false);
    }
}

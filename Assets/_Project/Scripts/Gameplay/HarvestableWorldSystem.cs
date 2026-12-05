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

    public enum HarvestKind { None, Tree, Rock, Bush, MatureCrop }

    public bool HasTarget { get; private set; }
    public bool IsActivelyHarvesting { get; private set; }
    public HarvestKind CurrentKind { get; private set; }
    public string CurrentTargetName { get; private set; }
    public string CurrentActionHint { get; private set; }
    public float Progress01 { get; private set; }

    private const float HarvestReach = 5.0f;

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
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen))
        {
            ResetHarvestProgress();
            return;
        }

        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (player == null || player.inputLocked) { ResetHarvestProgress(); return; }

        // Jika pemain memegang Busur Pemburu, tombol mouse difokuskan untuk memanah
        string heldId = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;
        if (heldId == "bow_hunter")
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

        var ms = Mouse.current;
        bool holdingLmb = ms != null && ms.leftButton.isPressed && Cursor.lockState == CursorLockMode.Locked;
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

        float duration = GetHarvestDuration(foundKind, heldId);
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
            if (distFromPlayer > HarvestReach) continue;

            // Cek FarmPlot matang
            var plot = h.collider.GetComponentInParent<FarmPlot>();
            if (plot != null)
            {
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
        if (col.GetComponentInParent<Interactable>() != null) return false;

        Transform cur = col.transform;
        for (int depth = 0; depth < 4 && cur != null; depth++, cur = cur.parent)
        {
            string n = cur.name.ToLowerInvariant();
            if (n.Contains("house") || n.Contains("rumah") || n.Contains("tower") || n.Contains("menara") ||
                n.Contains("wall") || n.Contains("benteng") || n.Contains("gate") || n.Contains("gerbang") ||
                n.Contains("well") || n.Contains("sumur") || n.Contains("fence") || n.Contains("pagar") ||
                n.Contains("bridge") || n.Contains("jembatan") || n.Contains("portal") || n.Contains("lamp") ||
                n.Contains("stall") || n.Contains("pendopo") || n.Contains("gazebo") || n.Contains("station") ||
                n.Contains("anvil") || n.Contains("chopping"))
            {
                return false;
            }

            if (n.Contains("realistic_oak") || n.Contains("realistic_pine") || n.Contains("realistic_birch") ||
                n.Contains("realistic_autumn") || n.EndsWith("_tree") || n.Contains("pohon") ||
                (n.Contains("tree") && !n.Contains("treehouse")))
            {
                targetRoot = cur;
                kind = HarvestKind.Tree;
                return true;
            }

            if (n.StartsWith("boulder") || n.Contains("naturalboulder") || n.Contains("ore") ||
                n.Contains("bijih") || n.Contains("hoodoo") ||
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

    private static float GetHarvestDuration(HarvestKind kind, string heldId)
    {
        switch (kind)
        {
            case HarvestKind.Tree:
                if (heldId == "axe_iron") return 1.05f;
                return 3.0f;

            case HarvestKind.Rock:
                if (heldId == "pickaxe_crystal") return 0.78f;
                if (heldId == "pickaxe_iron")    return 1.15f;
                return 3.4f;

            case HarvestKind.Bush:
                return 0.32f;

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
                if (n.Contains("pine"))  return "Pohon Pinus Rimba";
                if (n.Contains("birch")) return "Pohon Birch Putih";
                if (n.Contains("autumn")) return "Pohon Oak Gugur";
                return "Pohon Oak Eldara";

            case HarvestKind.Rock:
                if (n.Contains("ore")) return "Urat Bijih Mineral";
                return "Batu Gunung Eldara";

            case HarvestKind.Bush:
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
                return heldId == "axe_iron"
                    ? "[Tahan Klik Kiri] Tebang dengan Kapak (Cepat!)"
                    : "[Tahan Klik Kiri] Tebang Pohon (Pakai Kapak 3x lebih cepat)";

            case HarvestKind.Rock:
                return (heldId == "pickaxe_iron" || heldId == "pickaxe_crystal")
                    ? "[Tahan Klik Kiri] Tambang Batu & Bijih Besi"
                    : "[Tahan Klik Kiri] Pecahkan Batu (Pakai Beliung untuk Bijih Besi & Emas)";

            case HarvestKind.Bush:
                return "[Klik Kiri] Cari Benih Gandum & Daun Obat";

            case HarvestKind.MatureCrop:
                return "[Klik Kiri / E] Panen Gandum";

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
            if (target != null) StartCoroutine(ShakeTransformRoutine(target, 0.16f, 2.2f));
        }
        else if (kind == HarvestKind.Rock)
        {
            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.StoneMine, 0.68f);
            EldaraGameplayFx.SpawnBurst(hitPt, new Color(0.76f, 0.78f, 0.84f), new Color(1.00f, 0.86f, 0.42f), 12, 3.6f, 0.07f, 1.4f);
            if (target != null) StartCoroutine(ShakeTransformRoutine(target, 0.14f, 1.5f));
        }
        else if (kind == HarvestKind.Bush)
        {
            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.CropHarvest, 0.55f);
            EldaraGameplayFx.SpawnBurst(hitPt, new Color(0.28f, 0.72f, 0.24f), new Color(0.65f, 0.86f, 0.30f), 12, 2.4f, 0.07f, 0.8f);
        }
    }

    private void CompleteHarvest(Transform target, HarvestKind kind, Vector3 hitPt, string heldId, FarmPlot plot)
    {
        if (kind == HarvestKind.MatureCrop && plot != null)
        {
            plot.TryHarvest();
            return;
        }

        if (target == null) return;
        if (!harvestedTargets.Add(target)) return;

        if (kind == HarvestKind.Tree)
        {
            int woodQty = Random.Range(3, 6);
            bool gotApple = target.name.ToLowerInvariant().Contains("oak") && Random.value < 0.32f;

            if (Inventory.Instance != null)
            {
                Inventory.Instance.Add("wood", woodQty);
                if (gotApple) Inventory.Instance.Add("apple", Random.Range(1, 3));
                if (heldId == "axe_iron") Inventory.Instance.DamageDurability("axe_iron", 0.015f);
            }
            if (QuestManager.Instance != null)
                QuestManager.Instance.Report(QuestObjective.Type.Collect, "wood", woodQty);
            if (PlayerHunger.Instance != null) PlayerHunger.Instance.Consume(0.55f);
            HotbarHUD.AddExperience(15f);

            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.TreeFall, 0.78f);
            EldaraGameplayFx.SpawnBurst(hitPt + Vector3.up * 0.8f,
                new Color(0.26f, 0.65f, 0.22f), new Color(0.66f, 0.44f, 0.22f), 22, 4.0f, 0.12f, 0.9f);

            StartCoroutine(FallAndRegrowTreeRoutine(target));
        }
        else if (kind == HarvestKind.Rock)
        {
            bool hasPick = heldId == "pickaxe_iron" || heldId == "pickaxe_crystal";
            bool crystalPick = heldId == "pickaxe_crystal";

            int stoneQty = hasPick ? Random.Range(3, 5) : Random.Range(2, 4);
            int ironQty  = hasPick && Random.value < (crystalPick ? 0.75f : 0.55f) ? Random.Range(1, 3) : 0;
            int goldQty  = hasPick && Random.value < (crystalPick ? 0.30f : 0.18f) ? 1 : 0;

            if (Inventory.Instance != null)
            {
                Inventory.Instance.Add("stone", stoneQty);
                if (ironQty > 0) Inventory.Instance.Add("iron_ore", ironQty);
                if (goldQty > 0) Inventory.Instance.Add("gold_ingot", goldQty);
                if (hasPick) Inventory.Instance.DamageDurability(heldId, 0.016f);
            }
            if (QuestManager.Instance != null)
            {
                QuestManager.Instance.Report(QuestObjective.Type.Collect, "stone", stoneQty);
                if (ironQty > 0) QuestManager.Instance.Report(QuestObjective.Type.Collect, "iron_ore", ironQty);
            }
            if (PlayerHunger.Instance != null) PlayerHunger.Instance.Consume(0.60f);
            HotbarHUD.AddExperience(hasPick ? 18f : 10f);

            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.RockBreak, 0.76f);
            EldaraGameplayFx.SpawnBurst(hitPt,
                new Color(0.58f, 0.60f, 0.66f), new Color(0.32f, 0.34f, 0.40f), 22, 4.2f, 0.11f, 1.5f);

            StartCoroutine(HideAndRegrowPropRoutine(target, regrowDelay: 180f));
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
            HotbarHUD.AddExperience(6f);

            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.CropHarvest, 0.65f);
            EldaraGameplayFx.SpawnBurst(hitPt,
                new Color(0.28f, 0.74f, 0.24f), new Color(0.84f, 0.90f, 0.34f), 16, 2.8f, 0.08f, 0.8f);

            StartCoroutine(HideAndRegrowPropRoutine(target, regrowDelay: 120f));
        }
    }

    private IEnumerator ShakeTransformRoutine(Transform tr, float duration, float angleAmp)
    {
        if (tr == null) yield break;
        Quaternion origRot = tr.localRotation;
        float elapsed = 0f;
        while (elapsed < duration && tr != null)
        {
            elapsed += Time.deltaTime;
            float decay = 1f - (elapsed / duration);
            float wobble = Mathf.Sin(elapsed * 52f) * angleAmp * decay;
            tr.localRotation = origRot * Quaternion.Euler(wobble, 0f, wobble * 0.7f);
            yield return null;
        }
        if (tr != null) tr.localRotation = origRot;
    }

    private IEnumerator FallAndRegrowTreeRoutine(Transform tree)
    {
        if (tree == null) yield break;

        Quaternion origRot = tree.rotation;
        Vector3 origScale = tree.localScale;
        var sway = tree.GetComponent<TreeWindSway>();
        bool hadSway = sway != null && sway.enabled;
        if (sway != null) sway.enabled = false;

        // Tumbang ke arah menjauh dari pemain
        Vector3 away = player != null ? (tree.position - player.transform.position) : tree.forward;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
        Vector3 fallAxis = Vector3.Cross(Vector3.up, away.normalized);

        float t = 0f;
        const float fallDur = 0.88f;
        while (t < fallDur && tree != null)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / fallDur);
            float ease = u * u * u; // makin cepat saat jatuh oleh gravitasi
            tree.rotation = Quaternion.AngleAxis(ease * 84f, fallAxis) * origRot;
            yield return null;
        }

        if (tree != null)
        {
            EldaraGameplayFx.SpawnBurst(tree.position + away.normalized * 2.2f + Vector3.up * 0.5f,
                new Color(0.24f, 0.58f, 0.20f), new Color(0.54f, 0.36f, 0.18f), 20, 3.2f, 0.14f, 0.6f);
            tree.gameObject.SetActive(false);
            tree.rotation = origRot;
        }

        // Tumbuh kembali diam-diam setelah 3 menit agar hutan desa tidak habis selamanya
        yield return new WaitForSeconds(180f);

        if (tree != null)
        {
            tree.rotation = origRot;
            tree.localScale = origScale * 0.2f;
            tree.gameObject.SetActive(true);
            float g = 0f;
            while (g < 1.2f && tree != null)
            {
                g += Time.deltaTime;
                tree.localScale = Vector3.Lerp(origScale * 0.2f, origScale, Mathf.SmoothStep(0f, 1f, g / 1.2f));
                yield return null;
            }
            if (tree != null)
            {
                tree.localScale = origScale;
                if (sway != null && hadSway) sway.enabled = true;
            }
        }
        harvestedTargets.Remove(tree);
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

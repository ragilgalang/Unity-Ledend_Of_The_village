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
public class EldaraFarmingSystem : MonoBehaviour
{
    public static EldaraFarmingSystem Instance { get; private set; }

    public string CurrentFarmLabel { get; private set; }
    public string CurrentFarmHint  { get; private set; }

    private const float FarmReach = 5.2f;
    private const float GridStep  = 1.45f;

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
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen))
        {
            HidePreview();
            return;
        }

        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (player == null || player.inputLocked) { HidePreview(); return; }

        Camera cam = Camera.main;
        if (cam == null) { HidePreview(); return; }

        string heldId = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;
        bool holdingHoe   = heldId == "hoe_iron";
        bool holdingSeeds = heldId == "wheat_seeds";
        bool holdingWater = heldId == "water_bucket";

        // Raycast dari tengah layar (crosshair)
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 playerChest = player.transform.position + Vector3.up * 1.1f;

        if (Physics.Raycast(ray, out RaycastHit hit, 14f, ~0, QueryTriggerInteraction.Ignore))
        {
            float distFromPlayer = Vector3.Distance(playerChest, hit.point);
            if (distFromPlayer <= FarmReach)
            {
                // 1. Apakah membidik FarmPlot yang sudah ada?
                var plot = hit.collider.GetComponentInParent<FarmPlot>();
                if (plot != null)
                {
                    lookedPlot = plot;
                    CurrentFarmLabel = plot.GetStatusSummary();
                    CurrentFarmHint  = plot.GetActionHint();
                    HidePreview();

                    var ms = Mouse.current;
                    if (ms != null && ms.rightButton.wasPressedThisFrame)
                    {
                        if (holdingWater)
                        {
                            if (plot.TryWater()) TriggerArmSwing(PlayerActionStyle.PlantSeed, plot.transform.position);
                        }
                        else if (holdingSeeds || !plot.HasCrop)
                        {
                            if (plot.TryPlantSeed()) TriggerArmSwing(PlayerActionStyle.PlantSeed, plot.transform.position);
                        }
                    }
                    return;
                }

                // 2. Jika memegang Cangkul, periksa apakah permukaan tanah rumput valid untuk dibajak
                if (holdingHoe && IsTillableGround(hit))
                {
                    Vector3 snapped = SnapToFarmGrid(hit.point);
                    // Sample ulang tinggi permukaan di titik grid agar petak duduk rata sempurna
                    if (Physics.Raycast(snapped + Vector3.up * 2.5f, Vector3.down, out RaycastHit gHit, 5f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        snapped = gHit.point;
                        previewNormal = gHit.normal;
                    }
                    else
                    {
                        previewNormal = hit.normal;
                    }

                    previewPos = snapped;
                    canTillAtPreview = !HasPlotNear(snapped, 1.12f) && !IsBlockedByObstacle(snapped);

                    ShowPreview(previewPos, previewNormal, canTillAtPreview);
                    CurrentFarmLabel = canTillAtPreview ? "Tanah Rumput" : "Terhalang / Sudah Dibajak";
                    CurrentFarmHint  = canTillAtPreview ? "[Klik Kanan] Bajak jadi Lahan Kebun" : "Cari area tanah lapang";

                    var ms = Mouse.current;
                    if (canTillAtPreview && ms != null && ms.rightButton.wasPressedThisFrame)
                    {
                        PerformTill(previewPos, previewNormal);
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

        if (Inventory.Instance != null) Inventory.Instance.DamageDurability("hoe_iron", 0.012f);
        if (PlayerHunger.Instance != null) PlayerHunger.Instance.Consume(0.35f);
        HotbarHUD.AddExperience(4f);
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

    private static bool IsTillableGround(RaycastHit hit)
    {
        if (hit.normal.y < 0.86f) return false; // terlalu curam
        if (hit.collider.gameObject.layer == 4) return false; // Water

        string n = hit.collider.name.ToLowerInvariant();
        string parentN = hit.collider.transform.parent != null ? hit.collider.transform.parent.name.ToLowerInvariant() : "";

        // Tolak jalan batu, bangunan, pagar, sumur, pohon, batu, NPC
        if (n.Contains("road") || n.Contains("path") || n.Contains("cobble") || n.Contains("wall") ||
            n.Contains("house") || n.Contains("roof") || n.Contains("floor") || n.Contains("deck") ||
            n.Contains("tower") || n.Contains("well") || n.Contains("boulder") || n.Contains("rock") ||
            n.Contains("tree") || n.Contains("fence") || n.Contains("bridge") || n.Contains("portal") ||
            n.Contains("water") || n.Contains("lake"))
            return false;

        if (hit.collider.GetComponentInParent<PlayerController>() != null) return false;
        if (hit.collider.GetComponentInParent<NpcMover>() != null) return false;
        if (hit.collider.GetComponentInParent<GoblinAI>() != null) return false;

        return n.Contains("ground") || n.Contains("terrain") || n.Contains("grass") ||
               n.Contains("yard") || n.Contains("chunk") || n.Contains("dirt") ||
               parentN.Contains("terrain") || parentN.Contains("ground");
    }

    private static Vector3 SnapToFarmGrid(Vector3 pos)
    {
        return new Vector3(
            Mathf.Round(pos.x / GridStep) * GridStep,
            pos.y,
            Mathf.Round(pos.z / GridStep) * GridStep
        );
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

    private static bool IsBlockedByObstacle(Vector3 pos)
    {
        var hits = Physics.OverlapBox(pos + Vector3.up * 0.75f, new Vector3(0.55f, 0.55f, 0.55f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i];
            if (c.GetComponentInParent<PlayerController>() != null) continue;
            string n = c.name.ToLowerInvariant();
            if (n.Contains("ground") || n.Contains("terrain") || n.Contains("yard") || n.Contains("chunk") || n.Contains("grass"))
                continue;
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

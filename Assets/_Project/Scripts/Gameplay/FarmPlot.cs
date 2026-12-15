using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Petak Lahan Kebun 3D realistis (bukan kotak datar polos):
/// - Gundukan tanah gembur bergalur 4 baris yang menggelap saat disiram / dekat air.
/// - Tanaman gandum 3D tumbuh dalam 4 tahap (Tunas -> Tumbuh -> Berbulir -> Siap Panen Emas)
///   dan bergoyang lembut tertiup angin.
/// - Mendukung tanam & panen lewat Klik Kanan / Klik Kiri (gaya Minecraft) maupun tombol [E].
/// </summary>
public class FarmPlot : Interactable
{
    public static readonly List<FarmPlot> AllPlots = new List<FarmPlot>();

    public bool HasCrop { get; private set; }
    public bool IsWatered { get; private set; }
    public int GrowthStage { get; private set; } // 0..3 (3 = matang siap panen)
    public float GrowthProgress01 => HasCrop ? Mathf.Clamp01(growthTimer / TotalGrowthSeconds) : 0f;
    public bool IsMature => HasCrop && GrowthStage >= 3;

    private float TotalGrowthSeconds => IsWatered ? 42f : 78f;
    private float growthTimer = 0f;

    private readonly List<Renderer> soilRenderers = new List<Renderer>();
    private Transform cropRoot;
    private readonly List<Transform> stalkGroups = new List<Transform>();
    private readonly List<Renderer> stalkRenderers = new List<Renderer>();
    private readonly List<Renderer> earRenderers = new List<Renderer>();
    private float swayPhase;

    private static Material drySoilMat;
    private static Material wetSoilMat;
    private static Material sproutMat;
    private static Material midWheatMat;
    private static Material ripeGoldMat;
    private static Material earGoldMat;

    public static FarmPlot CreateAt(Vector3 worldPos, Vector3 groundNormal)
    {
        var go = new GameObject("Eldara_FarmPlot");
        go.transform.position = worldPos;
        Quaternion tilt = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, groundNormal, 0.35f).normalized);
        go.transform.rotation = tilt;

        var plot = go.AddComponent<FarmPlot>();
        plot.BuildVisuals();
        plot.CheckNearbyWater();
        plot.RefreshPrompt();
        return plot;
    }

    private void OnEnable()
    {
        if (!AllPlots.Contains(this)) AllPlots.Add(this);
    }

    private void OnDisable()
    {
        AllPlots.Remove(this);
    }

    private void BuildVisuals()
    {
        EnsureSharedMaterials();
        swayPhase = Random.Range(0f, Mathf.PI * 2f);

        // Collider petak untuk raycast bidikan & interaksi [E]
        var col = gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.16f, 0f);
        col.size   = new Vector3(1.34f, 0.36f, 1.34f);

        // Dasar gundukan tanah gembur (cukup tebal agar selalu tampil tegas di atas petak lumut Rimba)
        var baseBed = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseBed.name = "SoilBed";
        baseBed.transform.SetParent(transform, false);
        baseBed.transform.localPosition = new Vector3(0f, 0.045f, 0f);
        baseBed.transform.localScale    = new Vector3(1.30f, 0.09f, 1.30f);
        Destroy(baseBed.GetComponent<Collider>());
        var baseRend = baseBed.GetComponent<Renderer>();
        baseRend.sharedMaterial = drySoilMat;
        soilRenderers.Add(baseRend);

        // 4 galur tanah membulat halus (furrows)
        for (int i = 0; i < 4; i++)
        {
            float zOff = -0.42f + i * 0.28f;
            var ridge = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            ridge.name = "SoilFurrow_" + i;
            ridge.transform.SetParent(transform, false);
            ridge.transform.localPosition = new Vector3(0f, 0.068f, zOff);
            ridge.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            ridge.transform.localScale    = new Vector3(0.14f, 0.60f, 0.16f);
            Destroy(ridge.GetComponent<Collider>());
            var r = ridge.GetComponent<Renderer>();
            r.sharedMaterial = drySoilMat;
            soilRenderers.Add(r);
        }

        // Wadah tanaman gandum 3D (9 rumpun tersebar alami di sepanjang 4 galur)
        var cropGo = new GameObject("WheatCrop");
        cropGo.transform.SetParent(transform, false);
        cropRoot = cropGo.transform;

        for (int row = 0; row < 3; row++)
        {
            for (int colIdx = 0; colIdx < 3; colIdx++)
            {
                float gx = (-0.38f + colIdx * 0.38f) + Random.Range(-0.05f, 0.05f);
                float gz = (-0.38f + row * 0.38f) + Random.Range(-0.05f, 0.05f);

                var clump = new GameObject($"WheatClump_{row}_{colIdx}");
                clump.transform.SetParent(cropRoot, false);
                clump.transform.localPosition = new Vector3(gx, 0.08f, gz);
                clump.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

                // 3 batang halus per rumpun
                for (int b = 0; b < 3; b++)
                {
                    float ang = b * 120f + Random.Range(-18f, 18f);
                    Vector3 offset = Quaternion.Euler(0f, ang, 0f) * new Vector3(0.055f, 0f, 0f);

                    var stalk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    stalk.name = "Stalk_" + b;
                    stalk.transform.SetParent(clump.transform, false);
                    stalk.transform.localPosition = offset + new Vector3(0f, 0.36f, 0f);
                    stalk.transform.localRotation = Quaternion.Euler(Random.Range(-7f, 7f), ang, Random.Range(-7f, 7f));
                    stalk.transform.localScale    = new Vector3(0.032f, 0.38f, 0.032f);
                    Destroy(stalk.GetComponent<Collider>());
                    var sr = stalk.GetComponent<Renderer>();
                    sr.sharedMaterial = sproutMat;
                    stalkRenderers.Add(sr);

                    // Bulir gandum montok di ujung batang (muncul pada tahap 2 & 3)
                    var ear = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    ear.name = "Ear_" + b;
                    ear.transform.SetParent(stalk.transform, false);
                    ear.transform.localPosition = new Vector3(0f, 1.08f, 0f);
                    ear.transform.localScale    = new Vector3(2.2f, 0.34f, 2.2f);
                    Destroy(ear.GetComponent<Collider>());
                    var er = ear.GetComponent<Renderer>();
                    er.sharedMaterial = earGoldMat;
                    earRenderers.Add(er);
                }

                stalkGroups.Add(clump.transform);
            }
        }

        cropRoot.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!HasCrop) return;

        // Tumbuh real-time selama permainan berjalan
        if (GrowthStage < 3)
        {
            growthTimer += Time.deltaTime;
            float frac = Mathf.Clamp01(growthTimer / TotalGrowthSeconds);
            int nextStage = frac >= 1f ? 3 : (frac >= 0.66f ? 2 : (frac >= 0.33f ? 1 : 0));
            if (nextStage != GrowthStage)
            {
                GrowthStage = nextStage;
                ApplyCropVisualStage();
                RefreshPrompt();

                if (GrowthStage == 3)
                {
                    EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.65f,
                        new Color(1f, 0.88f, 0.30f), new Color(1f, 0.98f, 0.72f), 10, 1.8f, 0.07f, 0.1f);
                }
            }
        }

        // Hujan otomatis menyiram & melembapkan lahan kebun (kecuali di bioma Desert)
        if (!IsWatered && WeatherSystem.Instance != null &&
            (WeatherSystem.Instance.Current == WeatherSystem.WeatherType.Rain ||
             WeatherSystem.Instance.Current == WeatherSystem.WeatherType.Storm) &&
            WeatherSystem.Instance.Intensity > 0.25f &&
            Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(transform.position.x, transform.position.z) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert)
        {
            SetWatered(true, withFx: false);
        }

        // Goyang lembut mengikuti angin (menghormati pengaturan Shader & Gerak Alam!)
        if (NatureShaderSettings.IsMotionEnabled && cropRoot != null && cropRoot.gameObject.activeSelf)
        {
            float amp = GrowthStage == 0 ? 2.5f : (GrowthStage == 1 ? 4.5f : 7.0f);
            float t = Time.time * 1.9f + swayPhase;
            for (int i = 0; i < stalkGroups.Count; i++)
            {
                var tr = stalkGroups[i];
                if (tr == null) continue;
                float s = Mathf.Sin(t + i * 0.55f) * amp;
                tr.localRotation = Quaternion.Euler(s, i * 47f, s * 0.5f);
            }
        }
    }

    public void CheckNearbyWater()
    {
        // Otomatis subur/lembap jika dibangun di dekat air, danau, oasis, sungai, atau sumur (<= 8.0m)
        var cols = Physics.OverlapSphere(transform.position, 8.0f, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < cols.Length; i++)
        {
            string n = cols[i].name.ToLowerInvariant();
            if (n.Contains("water") || n.Contains("lake") || n.Contains("oasis") || n.Contains("river") || n.Contains("well") || n.Contains("sumur") || cols[i].gameObject.layer == 4)
            {
                SetWatered(true, withFx: false);
                return;
            }
        }
    }

    public bool TryWater()
    {
        if (IsWatered)
        {
            InventoryUI.ShowToast("Lahan kebun ini sudah lembap dan subur.");
            return false;
        }
        SetWatered(true, withFx: true);
        InventoryUI.ShowToast("<color=#66DDFF>Lahan disiram!</color> Tanaman tumbuh 2x lebih cepat.");
        return true;
    }

    private void SetWatered(bool watered, bool withFx)
    {
        IsWatered = watered;
        Material mat = watered ? wetSoilMat : drySoilMat;
        for (int i = 0; i < soilRenderers.Count; i++)
        {
            if (soilRenderers[i] != null) soilRenderers[i].sharedMaterial = mat;
        }
        if (withFx)
        {
            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlantSeed, 0.55f);
            EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.22f,
                new Color(0.32f, 0.74f, 1f), new Color(0.70f, 0.92f, 1f), 14, 2.4f, 0.08f, 1.3f);
        }
        RefreshPrompt();
    }

    public bool TryPlantSeed()
    {
        if (HasCrop) return false;
        if (Inventory.Instance == null || !Inventory.Instance.Has("wheat_seeds", 1))
        {
            InventoryUI.ShowToast("Butuh <color=#B8F268>Benih Gandum</color>! Tebas semak hutan untuk mendapatkannya.");
            return false;
        }

        Inventory.Instance.Remove("wheat_seeds", 1);
        HasCrop = true;
        GrowthStage = 0;
        growthTimer = 0f;
        ApplyCropVisualStage();
        RefreshPrompt();

        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlantSeed, 0.62f);
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.2f,
            new Color(0.45f, 0.82f, 0.28f), new Color(0.82f, 0.90f, 0.36f), 10, 2.0f, 0.06f, 0.9f);
        return true;
    }

    public bool TryHarvest()
    {
        if (!HasCrop) return false;
        if (!IsMature)
        {
            int pct = Mathf.RoundToInt(GrowthProgress01 * 100f);
            InventoryUI.ShowToast($"Gandum masih tumbuh ({pct}%). Tunggu hingga menguning keemasan!");
            return false;
        }

        string heldId = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;
        int hoeTier = EldaraMinecraftCatalog.IsHoe(heldId) ? EldaraMinecraftCatalog.GetTierRank(heldId) : 0;
        int hoeBonus = hoeTier >= 3 ? 1 : 0;

        int wheatQty = Random.Range(2, 5) + hoeBonus;
        int seedQty  = Random.Range(1, 4);
        HotbarHUD.AddExperience(5f);

        HasCrop = false;
        GrowthStage = 0;
        growthTimer = 0f;
        if (cropRoot != null) cropRoot.gameObject.SetActive(false);
        RefreshPrompt();

        if (Inventory.Instance != null)
        {
            Inventory.Instance.Add("wheat", wheatQty);
            Inventory.Instance.Add("wheat_seeds", seedQty);
        }
        if (QuestManager.Instance != null)
            QuestManager.Instance.Report(QuestObjective.Type.Collect, "wheat", wheatQty);

        if (PlayerHunger.Instance != null) PlayerHunger.Instance.Consume(0.35f);

        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.CropHarvest, 0.72f);
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.45f,
            new Color(0.98f, 0.82f, 0.26f), new Color(0.84f, 0.64f, 0.18f), 18, 3.0f, 0.09f, 0.9f);
        InventoryUI.ShowToast($"<color=#FFD76A>Panen! +{wheatQty} Gandum & +{seedQty} Benih</color>");
        return true;
    }

    public string GetStatusSummary()
    {
        if (!HasCrop)
            return IsWatered ? "Lahan Kebun (Subur)" : "Lahan Kebun";
        if (IsMature)
            return "Gandum Eldara (Siap Panen!)";
        int pct = Mathf.RoundToInt(GrowthProgress01 * 100f);
        return IsWatered ? $"Gandum Tumbuh {pct}% (Subur)" : $"Gandum Tumbuh {pct}%";
    }

    public string GetActionHint()
    {
        if (!HasCrop) return "[Klik Kanan / E] Tanam Benih Gandum";
        if (IsMature) return "[Klik Kiri / E] Panen Gandum";
        return IsWatered ? "Sedang tumbuh cepat..." : "Siram dengan Ember Air agar 2x lebih cepat";
    }

    public override void Interact(PlayerController player)
    {
        bool acted = false;
        if (IsMature)
        {
            acted = TryHarvest();
        }
        else if (!HasCrop)
        {
            acted = TryPlantSeed();
        }
        else
        {
            string held = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;
            if (held == "water_bucket" && !IsWatered)
                acted = TryWater();
            else
            {
                int pct = Mathf.RoundToInt(GrowthProgress01 * 100f);
                InventoryUI.ShowToast($"Gandum masih tumbuh ({pct}%).");
            }
        }

        if (acted && player != null)
        {
            var ki = player.GetComponent<KiWiraIdle>();
            if (ki != null) ki.TriggerActionSwing(PlayerActionStyle.PlantSeed);
            var vis = player.GetComponent<PlayerHeldToolVisual>();
            if (vis != null) vis.TriggerSwing(PlayerActionStyle.PlantSeed);
        }
    }

    private void ApplyCropVisualStage()
    {
        if (cropRoot == null) return;
        cropRoot.gameObject.SetActive(HasCrop);
        if (!HasCrop) return;

        float scaleY = GrowthStage switch
        {
            0 => 0.24f,
            1 => 0.56f,
            2 => 0.85f,
            _ => 1.12f
        };
        float scaleXZ = GrowthStage switch
        {
            0 => 0.65f,
            1 => 0.88f,
            2 => 1.00f,
            _ => 1.12f
        };

        Material stalkMat = GrowthStage switch
        {
            0 => sproutMat,
            1 => sproutMat,
            2 => midWheatMat,
            _ => ripeGoldMat
        };
        bool showEars = GrowthStage >= 2;

        for (int i = 0; i < stalkGroups.Count; i++)
        {
            if (stalkGroups[i] != null)
                stalkGroups[i].localScale = new Vector3(scaleXZ, scaleY, scaleXZ);
        }
        for (int i = 0; i < stalkRenderers.Count; i++)
        {
            if (stalkRenderers[i] != null) stalkRenderers[i].sharedMaterial = stalkMat;
        }
        for (int i = 0; i < earRenderers.Count; i++)
        {
            if (earRenderers[i] != null)
            {
                earRenderers[i].enabled = showEars;
                earRenderers[i].sharedMaterial = GrowthStage >= 3 ? earGoldMat : midWheatMat;
            }
        }
    }

    private void RefreshPrompt()
    {
        if (!HasCrop)
            prompt = "Tekan E / Klik Kanan untuk menanam Benih Gandum";
        else if (IsMature)
            prompt = "Tekan E / Klik Kiri untuk memanen Gandum Matang";
        else
            prompt = $"Gandum sedang tumbuh ({Mathf.RoundToInt(GrowthProgress01 * 100f)}%)";
    }

    private static void EnsureSharedMaterials()
    {
        if (drySoilMat == null)  drySoilMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.36f, 0.24f, 0.14f), 0.08f);
        if (wetSoilMat == null)  wetSoilMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.19f, 0.12f, 0.07f), 0.32f);
        if (sproutMat == null)   sproutMat   = EldaraGameplayFx.CreateLitMaterial(new Color(0.28f, 0.68f, 0.22f), 0.18f);
        if (midWheatMat == null) midWheatMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.58f, 0.72f, 0.22f), 0.16f);
        if (ripeGoldMat == null) ripeGoldMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.88f, 0.70f, 0.20f), 0.22f);
        if (earGoldMat == null)  earGoldMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.98f, 0.80f, 0.22f), 0.28f);
    }
}

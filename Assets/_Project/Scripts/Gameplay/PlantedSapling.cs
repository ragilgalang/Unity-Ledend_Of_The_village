using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bibit Pohon (Sapling) 3D yang ditanam pemain di tanah:
/// - Bergoyang lembut tertiup angin, dapat disiram Ember Air (tumbuh 2x lebih cepat).
/// - Setelah matang (~32 detik biasa / ~16 detik jika disiram), tumbuh membesar mulus menjadi
///   pohon realistis penuh (Oak / Pinus / Birch / Oak Gugur) lengkap dengan collider & TreeWindSway,
///   dan kelak bisa ditebang kembali!
/// </summary>
public class PlantedSapling : Interactable
{
    public enum TreeSpecies { Oak, Pine, Birch, AutumnOak }

    public class TreeTemplate
    {
        public Mesh trunkMesh;
        public Material trunkMat;
        public Mesh foliageMesh;
        public Material foliageMat;
        public float typicalScale = 1f;
        public float colHeight = 8.5f;
        public float colRadius = 0.55f;
    }

    public static readonly List<PlantedSapling> AllSaplings = new List<PlantedSapling>();
    private static readonly Dictionary<TreeSpecies, TreeTemplate> CachedTemplates = new Dictionary<TreeSpecies, TreeTemplate>();

    public TreeSpecies Species { get; private set; }
    public bool IsWatered { get; private set; }
    public float GrowthProgress01 => Mathf.Clamp01(growthTimer / TotalGrowthSeconds);

    private float TotalGrowthSeconds => IsWatered ? 16f : 32f;
    private float growthTimer;
    private bool growingIntoTree;
    private Transform sproutRoot;
    private float swayPhase;

    private static Material soilMat;
    private static Material wetSoilMat;
    private static Material stemMat;
    private static Material birchStemMat;
    private static Material oakLeafMat;
    private static Material pineLeafMat;
    private static Material birchLeafMat;
    private static Material autumnLeafMat;
    private Renderer soilRenderer;

    public static void ResetTemplates() => CachedTemplates.Clear();

    public static TreeSpecies ParseSpecies(string nameOrItemId)
    {
        string s = (nameOrItemId ?? "").ToLowerInvariant();
        if (s.Contains("pine"))   return TreeSpecies.Pine;
        if (s.Contains("birch"))  return TreeSpecies.Birch;
        if (s.Contains("autumn")) return TreeSpecies.AutumnOak;
        return TreeSpecies.Oak;
    }

    public static bool IsSaplingItemId(string itemId) =>
        !string.IsNullOrEmpty(itemId) && (itemId == "sapling" || itemId.StartsWith("sapling_"));

    public static string GetSaplingItemId(TreeSpecies sp) => sp switch
    {
        TreeSpecies.Pine      => "sapling_pine",
        TreeSpecies.Birch     => "sapling_birch",
        TreeSpecies.AutumnOak => "sapling_autumn",
        _                     => "sapling_oak"
    };

    public static string GetDisplayName(TreeSpecies sp) => sp switch
    {
        TreeSpecies.Pine      => "Bibit Pohon Pinus",
        TreeSpecies.Birch     => "Bibit Pohon Birch",
        TreeSpecies.AutumnOak => "Bibit Pohon Oak Gugur",
        _                     => "Bibit Pohon Oak"
    };

    public static void CacheTemplateFromTree(Transform treeRoot)
    {
        if (treeRoot == null) return;
        TreeSpecies sp = ParseSpecies(treeRoot.name);
        if (CachedTemplates.ContainsKey(sp)) return;

        Transform trunkTr = treeRoot.Find("Trunk");
        Transform canopyTr = treeRoot.Find("Canopy_Foliage");
        if (trunkTr == null || canopyTr == null) return;

        var trunkMf = trunkTr.GetComponent<MeshFilter>();
        var trunkMr = trunkTr.GetComponent<MeshRenderer>();
        var canopyMf = canopyTr.GetComponent<MeshFilter>();
        var canopyMr = canopyTr.GetComponent<MeshRenderer>();
        if (trunkMf == null || trunkMf.sharedMesh == null || canopyMf == null || canopyMf.sharedMesh == null) return;

        var cap = treeRoot.GetComponent<CapsuleCollider>();
        CachedTemplates[sp] = new TreeTemplate
        {
            trunkMesh    = trunkMf.sharedMesh,
            trunkMat     = trunkMr != null ? trunkMr.sharedMaterial : null,
            foliageMesh  = canopyMf.sharedMesh,
            foliageMat   = canopyMr != null ? canopyMr.sharedMaterial : null,
            typicalScale = Mathf.Clamp(treeRoot.localScale.y, 0.78f, 1.25f),
            colHeight    = cap != null ? cap.height : (sp == TreeSpecies.Pine ? 11f : 8.5f),
            colRadius    = cap != null ? cap.radius : (sp == TreeSpecies.Pine ? 0.45f : 0.60f)
        };
    }

    public static void WarmCacheFromScene()
    {
        var trees = FindObjectsByType<TreeWindSway>(FindObjectsSortMode.None);
        for (int i = 0; i < trees.Length; i++)
        {
            if (trees[i] != null) CacheTemplateFromTree(trees[i].transform);
            if (CachedTemplates.Count >= 4) break;
        }
    }

    public static PlantedSapling PlantAt(TreeSpecies species, Vector3 worldPos, Vector3 groundNormal)
    {
        WarmCacheFromScene();

        var go = new GameObject($"PlantedSapling_{species}");
        // Benamkan sedikit di tanah miring agar gundukan tanah akar tidak melayang di sisi menurun
        float slopeSink = Mathf.Clamp((1f - groundNormal.y) * 0.20f, 0f, 0.14f);
        go.transform.position = worldPos - Vector3.up * slopeSink;
        Quaternion tilt = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, groundNormal, 0.25f).normalized);
        go.transform.rotation = tilt * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        var sapling = go.AddComponent<PlantedSapling>();
        sapling.Species = species;
        sapling.BuildVisuals();
        sapling.CheckNearbyWater();
        sapling.RefreshPrompt();
        return sapling;
    }

    private void OnEnable()
    {
        if (!AllSaplings.Contains(this)) AllSaplings.Add(this);
    }

    private void OnDisable()
    {
        AllSaplings.Remove(this);
    }

    private void BuildVisuals()
    {
        EnsureMaterials();
        swayPhase = Random.Range(0f, Mathf.PI * 2f);

        var col = gameObject.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 0.48f, 0f);
        col.radius = 0.38f;
        col.height = 1.0f;

        // Gundukan tanah gembur mungil di akar
        var soil = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        soil.name = "RootSoil";
        soil.transform.SetParent(transform, false);
        soil.transform.localPosition = new Vector3(0f, 0.01f, 0f);
        soil.transform.localScale    = new Vector3(0.58f, 0.22f, 0.58f);
        Destroy(soil.GetComponent<Collider>());
        soilRenderer = soil.GetComponent<Renderer>();
        soilRenderer.sharedMaterial = soilMat;

        var spr = new GameObject("SproutRoot");
        spr.transform.SetParent(transform, false);
        sproutRoot = spr.transform;

        Material barkM = Species == TreeSpecies.Birch ? birchStemMat : stemMat;
        Material leafM = Species switch
        {
            TreeSpecies.Pine      => pineLeafMat,
            TreeSpecies.Birch     => birchLeafMat,
            TreeSpecies.AutumnOak => autumnLeafMat,
            _                     => oakLeafMat
        };

        // Batang utama + ranting kecil
        Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3(0f, 0.34f, 0f), new Vector3(0f, 0f, 3f), new Vector3(0.065f, 0.34f, 0.065f), barkM);
        Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3(0.09f, 0.42f, 0f), new Vector3(0f, 0f, -38f), new Vector3(0.036f, 0.14f, 0.036f), barkM);

        if (Species == TreeSpecies.Pine)
        {
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3(0f, 0.56f, 0f), Vector3.zero, new Vector3(0.46f, 0.24f, 0.46f), leafM);
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3(0f, 0.74f, 0f), Vector3.zero, new Vector3(0.32f, 0.22f, 0.32f), leafM);
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3(0f, 0.90f, 0f), Vector3.zero, new Vector3(0.18f, 0.20f, 0.18f), leafM);
        }
        else
        {
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3(-0.14f, 0.64f, 0.04f), Vector3.zero, new Vector3(0.36f, 0.28f, 0.34f), leafM);
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3( 0.16f, 0.58f, -0.04f), Vector3.zero, new Vector3(0.32f, 0.26f, 0.30f), leafM);
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3( 0.00f, 0.78f, 0.00f), Vector3.zero, new Vector3(0.40f, 0.32f, 0.38f), leafM);
        }
    }

    private void CheckNearbyWater()
    {
        if (transform.position.y <= 0.4f)
        {
            var cols = Physics.OverlapSphere(transform.position, 7.5f, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < cols.Length; i++)
            {
                string n = cols[i].name.ToLowerInvariant();
                if (n.Contains("water") || n.Contains("lake") || n.Contains("river") || n.Contains("well") || n.Contains("sumur") || cols[i].gameObject.layer == 4)
                {
                    SetWatered(true, withFx: false);
                    return;
                }
            }
        }
    }

    public bool TryWater()
    {
        if (IsWatered)
        {
            InventoryUI.ShowToast("Bibit pohon ini sudah lembap dan subur.");
            return false;
        }
        SetWatered(true, withFx: true);
        InventoryUI.ShowToast("<color=#66DDFF>Bibit pohon disiram!</color> Tumbuh 2x lebih cepat.");
        return true;
    }

    private void SetWatered(bool watered, bool withFx)
    {
        IsWatered = watered;
        if (soilRenderer != null)
            soilRenderer.sharedMaterial = watered ? wetSoilMat : soilMat;
        if (withFx)
        {
            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlantSeed, 0.55f);
            EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.35f,
                new Color(0.34f, 0.78f, 1f), new Color(0.76f, 0.94f, 1f), 14, 2.4f, 0.07f, 1.2f);
        }
        RefreshPrompt();
    }

    public string GetStatusSummary()
    {
        int pct = Mathf.RoundToInt(GrowthProgress01 * 100f);
        return IsWatered ? $"{GetDisplayName(Species)} ({pct}% • Subur)" : $"{GetDisplayName(Species)} ({pct}%)";
    }

    public string GetActionHint()
    {
        return IsWatered
            ? "Segera tumbuh menjadi pohon besar..."
            : "[Klik Kanan dengan Ember Air] Siram agar 2x lebih cepat tumbuh";
    }

    public override void Interact(PlayerController player)
    {
        string held = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;
        if (held == "water_bucket" && !IsWatered)
        {
            TryWater();
            if (player != null)
            {
                var ki = player.GetComponent<KiWiraIdle>();
                if (ki != null) ki.TriggerActionSwing(PlayerActionStyle.PlantSeed);
                var vis = player.GetComponent<PlayerHeldToolVisual>();
                if (vis != null) vis.TriggerSwing(PlayerActionStyle.PlantSeed);
            }
        }
        else
        {
            int pct = Mathf.RoundToInt(GrowthProgress01 * 100f);
            InventoryUI.ShowToast($"{GetDisplayName(Species)} sedang tumbuh ({pct}%).");
        }
    }

    private void Update()
    {
        if (growingIntoTree) return;

        growthTimer += Time.deltaTime;
        float frac = GrowthProgress01;

        if (sproutRoot != null)
        {
            // Membesar bertahap sambil tumbuh
            float growScale = Mathf.Lerp(0.85f, 1.55f, frac);
            sproutRoot.localScale = Vector3.one * growScale;

            if (NatureShaderSettings.IsMotionEnabled)
            {
                float s = Mathf.Sin(Time.time * 2.2f + swayPhase) * 4.5f;
                sproutRoot.localRotation = Quaternion.Euler(s, 0f, s * 0.6f);
            }
        }

        if (growthTimer >= TotalGrowthSeconds)
        {
            growingIntoTree = true;
            StartCoroutine(TransformIntoFullTreeRoutine());
        }
    }

    private IEnumerator TransformIntoFullTreeRoutine()
    {
        WarmCacheFromScene();

        TreeTemplate tpl = null;
        CachedTemplates.TryGetValue(Species, out tpl);
        if (tpl == null)
        {
            foreach (var kv in CachedTemplates) { tpl = kv.Value; break; }
        }

        string treeName = Species switch
        {
            TreeSpecies.Pine      => "Realistic_Pine_Tree",
            TreeSpecies.Birch     => "Realistic_Birch_Tree",
            TreeSpecies.AutumnOak => "Realistic_Autumn_Oak",
            _                     => "Realistic_Oak_Tree"
        };

        var treeGo = new GameObject(treeName);
        float finalScale = tpl != null ? tpl.typicalScale * Random.Range(0.92f, 1.12f) : 1.0f;
        float centerY = SampleGroundY(transform.position.x, transform.position.z, transform.position.y);
        float slopeDrop = ComputeGroundSlopeDrop(transform.position.x, transform.position.z, centerY, 0.80f * finalScale);
        float sinkDepth = Mathf.Clamp(0.18f * finalScale + slopeDrop * 0.55f, 0.12f, 1.35f * finalScale);
        treeGo.transform.position = new Vector3(transform.position.x, centerY - sinkDepth, transform.position.z);
        treeGo.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        if (tpl != null && tpl.trunkMesh != null && tpl.foliageMesh != null)
        {
            var trunkGo = new GameObject("Trunk");
            trunkGo.transform.SetParent(treeGo.transform, false);
            trunkGo.AddComponent<MeshFilter>().sharedMesh = tpl.trunkMesh;
            var tMr = trunkGo.AddComponent<MeshRenderer>();
            tMr.sharedMaterial = tpl.trunkMat;
            tMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            tMr.receiveShadows = true;

            var canopyGo = new GameObject("Canopy_Foliage");
            canopyGo.transform.SetParent(treeGo.transform, false);
            canopyGo.AddComponent<MeshFilter>().sharedMesh = tpl.foliageMesh;
            var cMr = canopyGo.AddComponent<MeshRenderer>();
            cMr.sharedMaterial = tpl.foliageMat;
            cMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            cMr.receiveShadows = true;

            var col = treeGo.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, tpl.colHeight * 0.45f, 0f);
            col.radius = tpl.colRadius;
            col.height = tpl.colHeight;
        }
        else
        {
            // Fallback prosedural apik jika di scene tidak ada pohon referensi
            Material barkM = Species == TreeSpecies.Birch ? birchStemMat : stemMat;
            Material leafM = Species == TreeSpecies.Pine ? pineLeafMat : (Species == TreeSpecies.AutumnOak ? autumnLeafMat : oakLeafMat);
            var tr = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tr.name = "Trunk";
            tr.transform.SetParent(treeGo.transform, false);
            tr.transform.localPosition = new Vector3(0f, 2.4f, 0f);
            tr.transform.localScale = new Vector3(0.65f, 2.5f, 0.65f);
            Destroy(tr.GetComponent<Collider>());
            tr.GetComponent<Renderer>().sharedMaterial = barkM;

            var cr = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cr.name = "Canopy_Foliage";
            cr.transform.SetParent(treeGo.transform, false);
            cr.transform.localPosition = new Vector3(0f, 5.2f, 0f);
            cr.transform.localScale = new Vector3(4.2f, 3.6f, 4.2f);
            Destroy(cr.GetComponent<Collider>());
            cr.GetComponent<Renderer>().sharedMaterial = leafM;

            var col = treeGo.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 3.4f, 0f);
            col.radius = 0.55f;
            col.height = 7.2f;
        }

        // Efek suara & daun mekar saat pohon tumbuh
        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.CropHarvest, 0.72f);
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 2.0f,
            new Color(0.32f, 0.82f, 0.28f), new Color(0.95f, 0.86f, 0.34f), 22, 3.6f, 0.14f, 0.5f);

        if (sproutRoot != null) sproutRoot.gameObject.SetActive(false);

        float elapsed = 0f;
        const float growDur = 0.85f;
        while (elapsed < growDur)
        {
            elapsed += Time.deltaTime;
            float s = Mathf.SmoothStep(0.18f, 1.0f, elapsed / growDur) * finalScale;
            treeGo.transform.localScale = Vector3.one * s;
            yield return null;
        }
        treeGo.transform.localScale = Vector3.one * finalScale;

        var sway = treeGo.AddComponent<TreeWindSway>();
        sway.swayIntensity = Species == TreeSpecies.Pine ? 1.5f : 2.2f;
        sway.swaySpeed = 1.05f;

        HotbarHUD.AddExperience(12f);
        Destroy(gameObject);
    }

    private static float SampleGroundY(float x, float z, float fallbackY)
    {
        var hits = Physics.RaycastAll(new Vector3(x, fallbackY + 4f, z), Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = float.NegativeInfinity;
        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i].collider;
            if (c == null) continue;
            if (c.GetComponentInParent<PlayerController>() != null || c.GetComponentInParent<PlantedSapling>() != null) continue;
            string n = c.name.ToLowerInvariant();
            string pn = c.transform.parent != null ? c.transform.parent.name.ToLowerInvariant() : "";
            if (c is TerrainCollider || n.Contains("terrain") || n.Contains("ground") || n.Contains("chunk") || n.Contains("tanah") || pn.Contains("terrain"))
            {
                if (hits[i].point.y > bestY) bestY = hits[i].point.y;
            }
        }
        if (bestY > float.NegativeInfinity) return bestY;
        return Terrain.activeTerrain != null ? Terrain.activeTerrain.SampleHeight(new Vector3(x, 0f, z)) : fallbackY;
    }

    private static float ComputeGroundSlopeDrop(float x, float z, float centerY, float radius)
    {
        float minY = centerY;
        minY = Mathf.Min(minY, SampleGroundY(x + radius, z, centerY));
        minY = Mathf.Min(minY, SampleGroundY(x - radius, z, centerY));
        minY = Mathf.Min(minY, SampleGroundY(x, z + radius, centerY));
        minY = Mathf.Min(minY, SampleGroundY(x, z - radius, centerY));
        return Mathf.Max(0f, centerY - minY);
    }

    private void RefreshPrompt()
    {
        prompt = $"{GetDisplayName(Species)} (Sedang tumbuh...)";
    }

    private static void Prim(PrimitiveType pt, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
    {
        var g = GameObject.CreatePrimitive(pt);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(euler);
        g.transform.localScale = scale;
        Destroy(g.GetComponent<Collider>());
        g.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private static void EnsureMaterials()
    {
        if (soilMat == null)       soilMat       = EldaraGameplayFx.CreateLitMaterial(new Color(0.36f, 0.24f, 0.14f), 0.10f);
        if (wetSoilMat == null)    wetSoilMat    = EldaraGameplayFx.CreateLitMaterial(new Color(0.19f, 0.12f, 0.07f), 0.30f);
        if (stemMat == null)       stemMat       = EldaraGameplayFx.CreateLitMaterial(new Color(0.46f, 0.29f, 0.14f), 0.16f);
        if (birchStemMat == null)  birchStemMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.86f, 0.85f, 0.80f), 0.18f);
        if (oakLeafMat == null)    oakLeafMat    = EldaraGameplayFx.CreateLitMaterial(new Color(0.22f, 0.64f, 0.20f), 0.20f);
        if (pineLeafMat == null)   pineLeafMat   = EldaraGameplayFx.CreateLitMaterial(new Color(0.13f, 0.44f, 0.20f), 0.18f);
        if (birchLeafMat == null)  birchLeafMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.42f, 0.78f, 0.28f), 0.22f);
        if (autumnLeafMat == null) autumnLeafMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.90f, 0.48f, 0.12f), 0.22f);
    }
}

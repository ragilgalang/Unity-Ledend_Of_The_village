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
    public enum TreeSpecies { Oak, Pine, Birch, AutumnOak, Jungle, Bamboo, DatePalm }

    public class TreeTemplate
    {
        public Mesh trunkMesh;
        public Material trunkMat;
        public Mesh foliageMesh;
        public Material foliageMat;
        public Vector3 canopyLocalPos = Vector3.zero;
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
    private static Material jungleLeafMat;
    private static Material bambooLeafMat;
    private Renderer soilRenderer;

    public static void ResetTemplates() => CachedTemplates.Clear();

    public static TreeSpecies ParseSpecies(string nameOrItemId)
    {
        string s = (nameOrItemId ?? "").ToLowerInvariant();
        if (s.Contains("datepalm") || s.Contains("date_palm") || s.Contains("kurma")) return TreeSpecies.DatePalm;
        if (s.Contains("bamboo") || s.Contains("bambu")) return TreeSpecies.Bamboo;
        if (s.Contains("gianttree") || s.Contains("midtree") || s.Contains("jungle")) return TreeSpecies.Jungle;
        if (s.Contains("pine"))   return TreeSpecies.Pine;
        if (s.Contains("birch"))  return TreeSpecies.Birch;
        if (s.Contains("autumn")) return TreeSpecies.AutumnOak;
        return TreeSpecies.Oak;
    }

    public static bool IsSaplingItemId(string itemId) =>
        !string.IsNullOrEmpty(itemId) && (itemId == "sapling" || itemId.StartsWith("sapling_") || itemId == "bamboo");

    public static string GetSaplingItemId(TreeSpecies sp) => sp switch
    {
        TreeSpecies.Pine      => "sapling_pine",
        TreeSpecies.Birch     => "sapling_birch",
        TreeSpecies.AutumnOak => "sapling_autumn",
        TreeSpecies.Jungle    => "sapling_jungle",
        TreeSpecies.Bamboo    => "bamboo",
        TreeSpecies.DatePalm  => "sapling_date_palm",
        _                     => "sapling_oak"
    };

    public static string GetDisplayName(TreeSpecies sp) => sp switch
    {
        TreeSpecies.Pine      => "Bibit Pohon Pinus",
        TreeSpecies.Birch     => "Bibit Pohon Birch",
        TreeSpecies.AutumnOak => "Bibit Pohon Oak Gugur",
        TreeSpecies.Jungle    => "Bibit Pohon Rimba",
        TreeSpecies.Bamboo    => "Tunas Bambu Rimba",
        TreeSpecies.DatePalm  => "Sapling Kurma",
        _                     => "Bibit Pohon Oak"
    };

    public static void CacheTemplateFromTree(Transform treeRoot)
    {
        if (treeRoot == null) return;
        TreeSpecies sp = ParseSpecies(treeRoot.name);
        if (CachedTemplates.ContainsKey(sp)) return;

        Transform trunkTr = treeRoot.Find("Trunk") ?? treeRoot.Find("BambooCulms");
        Transform canopyTr = treeRoot.Find("Canopy_Foliage") ?? treeRoot.Find("Canopy") ?? treeRoot.Find("BambooLeaves") ?? treeRoot.Find("Canopy_Fronds");
        if (trunkTr == null || canopyTr == null) return;

        var trunkMf = trunkTr.GetComponent<MeshFilter>();
        var trunkMr = trunkTr.GetComponent<MeshRenderer>();
        var canopyMf = canopyTr.GetComponent<MeshFilter>();
        var canopyMr = canopyTr.GetComponent<MeshRenderer>();
        if (trunkMf == null || trunkMf.sharedMesh == null || canopyMf == null || canopyMf.sharedMesh == null) return;

        var cap = treeRoot.GetComponent<CapsuleCollider>();
        float typScale = sp == TreeSpecies.Jungle
            ? Mathf.Clamp(treeRoot.localScale.y, 0.55f, 1.15f)
            : Mathf.Clamp(treeRoot.localScale.y, 0.78f, 1.25f);
        CachedTemplates[sp] = new TreeTemplate
        {
            trunkMesh      = trunkMf.sharedMesh,
            trunkMat       = trunkMr != null ? trunkMr.sharedMaterial : null,
            foliageMesh    = canopyMf.sharedMesh,
            foliageMat     = canopyMr != null ? canopyMr.sharedMaterial : null,
            canopyLocalPos = canopyTr.localPosition,
            typicalScale   = typScale,
            colHeight      = cap != null ? cap.height : (sp == TreeSpecies.Jungle ? 14f : (sp == TreeSpecies.Pine ? 11f : 8.5f)),
            colRadius      = cap != null ? cap.radius : (sp == TreeSpecies.Jungle ? 1.10f : (sp == TreeSpecies.Pine ? 0.45f : 0.60f))
        };
    }

    public static void WarmCacheFromScene()
    {
        var trees = FindObjectsByType<TreeWindSway>(FindObjectsSortMode.None);
        for (int i = 0; i < trees.Length; i++)
        {
            if (trees[i] != null) CacheTemplateFromTree(trees[i].transform);
            if (CachedTemplates.Count >= 6) break;
        }
        if (!CachedTemplates.ContainsKey(TreeSpecies.Jungle))
        {
            var jTrees = FindObjectsByType<JungleTreeSway>(FindObjectsSortMode.None);
            for (int i = 0; i < jTrees.Length; i++)
            {
                if (jTrees[i] != null) { CacheTemplateFromTree(jTrees[i].transform); break; }
            }
        }
        if (!CachedTemplates.ContainsKey(TreeSpecies.DatePalm))
        {
            var palm = GameObject.Find("Desert_DatePalm_Tree");
            if (palm != null) CacheTemplateFromTree(palm.transform);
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

        Material barkM = Species == TreeSpecies.Birch ? birchStemMat : (Species == TreeSpecies.Bamboo ? bambooLeafMat : stemMat);
        Material leafM = Species switch
        {
            TreeSpecies.Pine      => pineLeafMat,
            TreeSpecies.Birch     => birchLeafMat,
            TreeSpecies.AutumnOak => autumnLeafMat,
            TreeSpecies.Jungle    => jungleLeafMat,
            TreeSpecies.Bamboo    => bambooLeafMat,
            _                     => oakLeafMat
        };

        if (Species == TreeSpecies.Bamboo)
        {
            // Tunas rebung & batang bambu muda beruas
            Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3(0f, 0.42f, 0f), new Vector3(0f, 0f, 2f), new Vector3(0.085f, 0.44f, 0.085f), leafM);
            Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3(0.14f, 0.24f, 0.06f), new Vector3(4f, 0f, -10f), new Vector3(0.055f, 0.25f, 0.055f), leafM);
            Prim(PrimitiveType.Cube, sproutRoot, new Vector3(0.10f, 0.72f, 0f), new Vector3(0f, 15f, -35f), new Vector3(0.28f, 0.025f, 0.08f), leafM);
            Prim(PrimitiveType.Cube, sproutRoot, new Vector3(-0.10f, 0.60f, 0.04f), new Vector3(0f, -20f, 38f), new Vector3(0.24f, 0.025f, 0.07f), leafM);
        }
        else
        {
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
            ? "[Klik Kiri] Cabut & Ambil Kembali  •  Sedang tumbuh subur..."
            : "[Klik Kiri] Cabut & Ambil  •  [Klik Kanan Ember Air] Siram 2x cepat";
    }

    /// <summary>
    /// Mencabut bibit pohon yang sudah ditanam (Klik Kiri) dan mengembalikan 1x item sapling aslinya.
    /// </summary>
    public bool TryUprootAndCollect()
    {
        if (growingIntoTree) return false;
        growingIntoTree = true;

        string itemId = GetSaplingItemId(Species);
        string label  = GetDisplayName(Species);

        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.CropHarvest, 0.65f);
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.35f,
            new Color(0.28f, 0.72f, 0.24f), new Color(0.42f, 0.28f, 0.14f), 14, 2.5f, 0.08f, 0.9f);

        EldaraWorldDrop.Spawn(itemId, 1, transform.position + Vector3.up * 0.35f, Vector3.up * 0.3f, 0.25f);
        InventoryUI.ShowToast($"<color=#7CFF88>+1 {label}</color> diambil kembali.");

        AllSaplings.Remove(this);
        Destroy(gameObject);
        return true;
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
            TreeSpecies.Jungle    => "JungleBiome_MidTree_Planted",
            TreeSpecies.Bamboo    => "Bamboo_Jungle_Tree",
            TreeSpecies.DatePalm  => "Desert_DatePalm_Tree",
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
            var trunkGo = new GameObject(Species == TreeSpecies.Bamboo ? "BambooCulms" : "Trunk");
            trunkGo.transform.SetParent(treeGo.transform, false);
            trunkGo.AddComponent<MeshFilter>().sharedMesh = tpl.trunkMesh;
            var tMr = trunkGo.AddComponent<MeshRenderer>();
            tMr.sharedMaterial = tpl.trunkMat;
            tMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            tMr.receiveShadows = true;

            var canopyGo = new GameObject(Species == TreeSpecies.Bamboo ? "BambooLeaves" : (Species == TreeSpecies.DatePalm ? "Canopy_Fronds" : (Species == TreeSpecies.Jungle ? "Canopy" : "Canopy_Foliage")));
            canopyGo.transform.SetParent(treeGo.transform, false);
            canopyGo.transform.localPosition = tpl.canopyLocalPos;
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
        else if (Species == TreeSpecies.Jungle)
        {
            // Bangun langsung Pohon Rimba prosedural asli bila template belum tersimpan di memori
            var jt = treeGo.AddComponent<JungleTree>();
            jt.height = 24f;
            jt.baseRadius = 1.05f;
            jt.topRadius = 0.34f;
            jt.canopyRadius = 7.5f;
            jt.leafClusters = 18;
            jt.Build(Random.Range(1000, 99999));
        }
        else
        {
            // Fallback prosedural apik jika di scene tidak ada pohon referensi
            Material barkM = Species == TreeSpecies.Birch ? birchStemMat : (Species == TreeSpecies.Bamboo ? bambooLeafMat : stemMat);
            Material leafM = Species == TreeSpecies.Pine ? pineLeafMat : (Species == TreeSpecies.AutumnOak ? autumnLeafMat : (Species == TreeSpecies.Bamboo ? bambooLeafMat : oakLeafMat));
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

        if (Species == TreeSpecies.Jungle)
        {
            // Munculkan 1-2 buah kakao muda di batang Pohon Rimba yang baru tumbuh
            float rApprox = (tpl != null ? tpl.colRadius : 1.0f) * finalScale;
            for (int c = 0; c < 2; c++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 podPos = treeGo.transform.position + Vector3.up * Random.Range(1.8f, 3.0f) + dir * (rApprox * 0.92f);
                JungleCocoaPod.PlantOnTree(treeGo.transform, podPos, dir, initialStage: c % 2, isPlayerPlanted: false);
            }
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
        // Biarkan kosong agar tidak bertumpukan dengan kartu info HD EldaraGameplayHUD saat dibidik
        prompt = "";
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
        if (jungleLeafMat == null) jungleLeafMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.13f, 0.48f, 0.14f), 0.18f);
        if (bambooLeafMat == null) bambooLeafMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.32f, 0.68f, 0.20f), 0.26f);
    }
}

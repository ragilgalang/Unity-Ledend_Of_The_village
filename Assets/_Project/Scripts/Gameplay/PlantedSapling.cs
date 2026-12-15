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
    public enum TreeSpecies { Oak, Pine, Birch, AutumnOak, Jungle, Bamboo, DatePalm, Sakura, PaleOak, TropicalPalm, Swamp, Goblin }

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
    private static Material sakuraStemMat;
    private static Material paleStemMat;
    private static Material palmStemMat;
    private static Material swampStemMat;
    private static Material goblinStemMat;
    private static Material oakLeafMat;
    private static Material pineLeafMat;
    private static Material birchLeafMat;
    private static Material autumnLeafMat;
    private static Material jungleLeafMat;
    private static Material bambooLeafMat;
    private static Material sakuraLeafMat;
    private static Material sakuraBloomMat;
    private static Material paleLeafMat;
    private static Material paleMossMat;
    private static Material palmLeafMat;
    private static Material dateFruitMat;
    private static Material coconutMat;
    private static Material swampLeafMat;
    private static Material goblinLeafMat;
    private static Material goblinGlowMat;
    private Renderer soilRenderer;

    public static void ResetTemplates() => CachedTemplates.Clear();

    public static TreeSpecies ParseSpecies(string nameOrItemId)
    {
        string s = (nameOrItemId ?? "").ToLowerInvariant();
        if (s.Contains("sakura") || s.Contains("cherry") || s.Contains("blossom")) return TreeSpecies.Sakura;
        if (s.Contains("pale") || s.Contains("pohon induk")) return TreeSpecies.PaleOak;
        if (s.Contains("goblin") || s.Contains("cursed")) return TreeSpecies.Goblin;
        if (s.Contains("swamp") || s.Contains("willow") || s.Contains("mangrove") || s.Contains("rawa")) return TreeSpecies.Swamp;
        if (s.Contains("datepalm") || s.Contains("date_palm") || s.Contains("kurma")) return TreeSpecies.DatePalm;
        if (s.Contains("tropical_palm") || s.Contains("islandpalm") || s.Contains("sapling_palm") || s.Contains("kelapa") || s.Contains("palm")) return TreeSpecies.TropicalPalm;
        if (s.Contains("bamboo") || s.Contains("bambu")) return TreeSpecies.Bamboo;
        if (s.Contains("gianttree") || s.Contains("midtree") || s.Contains("jungle")) return TreeSpecies.Jungle;
        if (s.Contains("pine") || s.Contains("spruce") || s.Contains("pinus")) return TreeSpecies.Pine;
        if (s.Contains("birch"))  return TreeSpecies.Birch;
        if (s.Contains("autumn")) return TreeSpecies.AutumnOak;
        return TreeSpecies.Oak;
    }

    /// <summary>
    /// Deteksi spesies pohon secara akurat dari nama objek, hirarki parent, scene aktif, hingga biome lokasi pohon.
    /// </summary>
    public static TreeSpecies ParseSpecies(Transform treeRoot)
    {
        if (treeRoot == null) return TreeSpecies.Oak;

        TreeSpecies byName = ParseSpecies(treeRoot.name);
        if (byName != TreeSpecies.Oak) return byName;

        string lowerName = treeRoot.name.ToLowerInvariant();
        bool explicitOak = lowerName.Contains("oak") && !lowerName.Contains("pale");

        // Periksa rantai parent & nama scene (misalnya pohon di SwampBiome yang bernama generik "Tree")
        Transform p = treeRoot.parent;
        while (p != null)
        {
            string pn = p.name.ToLowerInvariant();
            if (pn.Contains("swamp")) return TreeSpecies.Swamp;
            if (pn.Contains("goblin")) return TreeSpecies.Goblin;
            if (pn.Contains("pale")) return TreeSpecies.PaleOak;
            if (pn.Contains("sakura") || pn.Contains("cherry")) return TreeSpecies.Sakura;
            if (pn.Contains("jungle") && !explicitOak) return TreeSpecies.Jungle;
            if ((pn.Contains("ocean") || pn.Contains("island")) && !explicitOak) return TreeSpecies.TropicalPalm;
            p = p.parent;
        }

        string sceneName = treeRoot.gameObject.scene.name.ToLowerInvariant();
        if (sceneName.Contains("swamp")) return TreeSpecies.Swamp;
        if (sceneName.Contains("goblin")) return TreeSpecies.Goblin;
        if (sceneName.Contains("pale")) return TreeSpecies.PaleOak;
        if (sceneName.Contains("sakura") || sceneName.Contains("cherry")) return TreeSpecies.Sakura;

        if (!explicitOak)
        {
            var biome = Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(treeRoot.position.x, treeRoot.position.z);
            switch (biome)
            {
                case Eldara.SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove: return TreeSpecies.Sakura;
                case Eldara.SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden:  return TreeSpecies.PaleOak;
                case Eldara.SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome: return TreeSpecies.Goblin;
                case Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Jungle:      return TreeSpecies.Jungle;
                case Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Desert:      return TreeSpecies.DatePalm;
                case Eldara.SmoothMinecraftWorldGenerator.BiomeKind.Ocean:       return TreeSpecies.TropicalPalm;
            }
        }

        return TreeSpecies.Oak;
    }

    public static bool IsSaplingItemId(string itemId) =>
        !string.IsNullOrEmpty(itemId) && (itemId == "sapling" || itemId.StartsWith("sapling_") || itemId == "bamboo");

    public static string GetSaplingItemId(TreeSpecies sp) => sp switch
    {
        TreeSpecies.Pine         => "sapling_pine",
        TreeSpecies.Birch        => "sapling_birch",
        TreeSpecies.AutumnOak    => "sapling_autumn",
        TreeSpecies.Jungle       => "sapling_jungle",
        TreeSpecies.Bamboo       => "bamboo",
        TreeSpecies.DatePalm     => "sapling_date_palm",
        TreeSpecies.Sakura       => "sapling_sakura",
        TreeSpecies.PaleOak      => "sapling_pale_oak",
        TreeSpecies.TropicalPalm => "sapling_palm",
        TreeSpecies.Swamp        => "sapling_swamp",
        TreeSpecies.Goblin       => "sapling_goblin",
        _                        => "sapling_oak"
    };

    public static string GetDisplayName(TreeSpecies sp) => sp switch
    {
        TreeSpecies.Pine         => "Bibit Pohon Pinus",
        TreeSpecies.Birch        => "Bibit Pohon Birch",
        TreeSpecies.AutumnOak    => "Bibit Pohon Oak Gugur",
        TreeSpecies.Jungle       => "Bibit Pohon Rimba",
        TreeSpecies.Bamboo       => "Tunas Bambu Rimba",
        TreeSpecies.DatePalm     => "Bibit Pohon Kurma",
        TreeSpecies.Sakura       => "Bibit Pohon Sakura",
        TreeSpecies.PaleOak      => "Bibit Pohon Oak Pucat",
        TreeSpecies.TropicalPalm => "Bibit Pohon Kelapa",
        TreeSpecies.Swamp        => "Bibit Pohon Rawa",
        TreeSpecies.Goblin       => "Bibit Pohon Goblin",
        _                        => "Bibit Pohon Oak"
    };

    public static void CacheTemplateFromTree(Transform treeRoot)
    {
        if (treeRoot == null) return;
        TreeSpecies sp = ParseSpecies(treeRoot);
        if (CachedTemplates.ContainsKey(sp)) return;

        Transform trunkTr = treeRoot.Find("Trunk") ?? treeRoot.Find("BambooCulms") ?? (treeRoot.GetComponent<MeshFilter>() != null ? treeRoot : null);
        Transform canopyTr = treeRoot.Find("Canopy_Foliage") ?? treeRoot.Find("Canopy") ?? treeRoot.Find("BambooLeaves")
                          ?? treeRoot.Find("Canopy_Fronds") ?? treeRoot.Find("SakuraBlossom") ?? treeRoot.Find("Daun")
                          ?? treeRoot.Find("Canopy_Main");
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

        Material barkM = Species switch
        {
            TreeSpecies.Birch        => birchStemMat,
            TreeSpecies.Bamboo       => bambooLeafMat,
            TreeSpecies.Sakura       => sakuraStemMat,
            TreeSpecies.PaleOak      => paleStemMat,
            TreeSpecies.DatePalm     => palmStemMat,
            TreeSpecies.TropicalPalm => palmStemMat,
            TreeSpecies.Swamp        => swampStemMat,
            TreeSpecies.Goblin       => goblinStemMat,
            _                        => stemMat
        };
        Material leafM = Species switch
        {
            TreeSpecies.Pine         => pineLeafMat,
            TreeSpecies.Birch        => birchLeafMat,
            TreeSpecies.AutumnOak    => autumnLeafMat,
            TreeSpecies.Jungle       => jungleLeafMat,
            TreeSpecies.Bamboo       => bambooLeafMat,
            TreeSpecies.Sakura       => sakuraLeafMat,
            TreeSpecies.PaleOak      => paleLeafMat,
            TreeSpecies.DatePalm     => palmLeafMat,
            TreeSpecies.TropicalPalm => palmLeafMat,
            TreeSpecies.Swamp        => swampLeafMat,
            TreeSpecies.Goblin       => goblinLeafMat,
            _                        => oakLeafMat
        };

        if (Species == TreeSpecies.Bamboo)
        {
            // Tunas rebung & batang bambu muda beruas
            Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3(0f, 0.42f, 0f), new Vector3(0f, 0f, 2f), new Vector3(0.085f, 0.44f, 0.085f), leafM);
            Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3(0.14f, 0.24f, 0.06f), new Vector3(4f, 0f, -10f), new Vector3(0.055f, 0.25f, 0.055f), leafM);
            Prim(PrimitiveType.Cube, sproutRoot, new Vector3(0.10f, 0.72f, 0f), new Vector3(0f, 15f, -35f), new Vector3(0.28f, 0.025f, 0.08f), leafM);
            Prim(PrimitiveType.Cube, sproutRoot, new Vector3(-0.10f, 0.60f, 0.04f), new Vector3(0f, -20f, 38f), new Vector3(0.24f, 0.025f, 0.07f), leafM);
        }
        else if (Species == TreeSpecies.DatePalm || Species == TreeSpecies.TropicalPalm)
        {
            // Batang palem/kelapa melengkung hangat + 5 pelepah daun tropis menyebar
            Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3(0f, 0.24f, 0f), new Vector3(0f, 0f, 7f), new Vector3(0.085f, 0.24f, 0.085f), barkM);
            Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3(-0.04f, 0.50f, 0f), new Vector3(0f, 0f, -6f), new Vector3(0.070f, 0.20f, 0.070f), barkM);
            for (int f = 0; f < 5; f++)
            {
                float ang = f * 72f;
                Vector3 dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                Prim(PrimitiveType.Sphere, sproutRoot, new Vector3(-0.04f, 0.72f, 0f) + dir * 0.24f,
                    new Vector3(24f, ang, 0f), new Vector3(0.13f, 0.045f, 0.48f), leafM);
            }
            Material fruitM = Species == TreeSpecies.DatePalm ? dateFruitMat : coconutMat;
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3(0.03f, 0.62f, 0.06f), Vector3.zero, new Vector3(0.08f, 0.09f, 0.08f), fruitM);
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3(-0.09f, 0.61f, -0.04f), Vector3.zero, new Vector3(0.08f, 0.09f, 0.08f), fruitM);
        }
        else if (Species == TreeSpecies.Sakura)
        {
            // Batang gelap meliuk anggun + tajuk kelopak bunga sakura merah muda berlapis
            Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3(0f, 0.34f, 0f), new Vector3(0f, 0f, 8f), new Vector3(0.072f, 0.34f, 0.072f), barkM);
            Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3(0.11f, 0.44f, 0.02f), new Vector3(4f, 0f, -42f), new Vector3(0.040f, 0.16f, 0.040f), barkM);
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3(-0.18f, 0.68f, 0.04f), Vector3.zero, new Vector3(0.42f, 0.25f, 0.38f), leafM);
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3( 0.20f, 0.60f, -0.05f), Vector3.zero, new Vector3(0.38f, 0.23f, 0.35f), sakuraBloomMat);
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3( 0.00f, 0.82f, 0.00f), Vector3.zero, new Vector3(0.46f, 0.28f, 0.44f), sakuraBloomMat);
        }
        else if (Species == TreeSpecies.PaleOak)
        {
            // Batang abu-abu pucat + tajuk perak berlumut gantung khas Pale Garden
            Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3(0f, 0.36f, 0f), new Vector3(0f, 0f, 3f), new Vector3(0.080f, 0.36f, 0.080f), barkM);
            Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3(-0.09f, 0.44f, 0f), new Vector3(0f, 0f, 36f), new Vector3(0.042f, 0.15f, 0.042f), barkM);
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3(-0.15f, 0.66f, 0.03f), Vector3.zero, new Vector3(0.40f, 0.24f, 0.38f), leafM);
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3( 0.16f, 0.62f, -0.04f), Vector3.zero, new Vector3(0.36f, 0.22f, 0.34f), leafM);
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3( 0.00f, 0.78f, 0.00f), Vector3.zero, new Vector3(0.44f, 0.26f, 0.42f), leafM);
            // Sulur lumut pucat menggantung
            Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3(-0.24f, 0.48f, 0.08f), Vector3.zero, new Vector3(0.035f, 0.16f, 0.035f), paleMossMat);
            Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3( 0.22f, 0.46f, -0.08f), Vector3.zero, new Vector3(0.032f, 0.14f, 0.032f), paleMossMat);
        }
        else if (Species == TreeSpecies.Swamp)
        {
            // Batang rawa gelap + tajuk willow hijau zaitun menjuntai dengan sulur
            Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3(0f, 0.34f, 0f), new Vector3(2f, 0f, 6f), new Vector3(0.078f, 0.34f, 0.078f), barkM);
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3(-0.16f, 0.66f, 0.04f), Vector3.zero, new Vector3(0.40f, 0.24f, 0.38f), leafM);
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3( 0.17f, 0.62f, -0.04f), Vector3.zero, new Vector3(0.38f, 0.22f, 0.36f), leafM);
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3( 0.00f, 0.78f, 0.00f), Vector3.zero, new Vector3(0.46f, 0.26f, 0.44f), leafM);
            Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3(-0.25f, 0.45f, 0.06f), Vector3.zero, new Vector3(0.032f, 0.19f, 0.032f), leafM);
            Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3( 0.24f, 0.44f, -0.06f), Vector3.zero, new Vector3(0.030f, 0.18f, 0.030f), leafM);
        }
        else if (Species == TreeSpecies.Goblin)
        {
            // Batang terkutuk bengkok gelap + tajuk ungu-zamrud bercahaya mistis
            Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3(0f, 0.34f, 0f), new Vector3(4f, 0f, 11f), new Vector3(0.074f, 0.34f, 0.074f), barkM);
            Prim(PrimitiveType.Cylinder, sproutRoot, new Vector3(0.10f, 0.46f, -0.03f), new Vector3(-6f, 0f, -44f), new Vector3(0.040f, 0.16f, 0.040f), barkM);
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3(-0.16f, 0.66f, 0.04f), Vector3.zero, new Vector3(0.38f, 0.24f, 0.36f), leafM);
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3( 0.17f, 0.60f, -0.05f), Vector3.zero, new Vector3(0.34f, 0.22f, 0.32f), leafM);
            Prim(PrimitiveType.Sphere, sproutRoot, new Vector3( 0.00f, 0.80f, 0.00f), Vector3.zero, new Vector3(0.42f, 0.26f, 0.40f), goblinGlowMat);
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
            TreeSpecies.Pine         => "Realistic_Pine_Tree",
            TreeSpecies.Birch        => "Realistic_Birch_Tree",
            TreeSpecies.AutumnOak    => "Realistic_Autumn_Oak",
            TreeSpecies.Jungle       => "JungleBiome_MidTree_Planted",
            TreeSpecies.Bamboo       => "Bamboo_Jungle_Tree",
            TreeSpecies.DatePalm     => "Desert_DatePalm_Tree",
            TreeSpecies.Sakura       => "Cherry_SakuraHD_Tree_Planted",
            TreeSpecies.PaleOak      => "Pale_OakHD_Tree_Planted",
            TreeSpecies.TropicalPalm => "Tropical_Palm_Tree",
            TreeSpecies.Swamp        => "Swamp_Willow_Tree",
            TreeSpecies.Goblin       => "Goblin_Cursed_Tree_Planted",
            _                        => "Realistic_Oak_Tree"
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
            Material barkM = Species switch
            {
                TreeSpecies.Birch        => birchStemMat,
                TreeSpecies.Bamboo       => bambooLeafMat,
                TreeSpecies.Sakura       => sakuraStemMat,
                TreeSpecies.PaleOak      => paleStemMat,
                TreeSpecies.DatePalm     => palmStemMat,
                TreeSpecies.TropicalPalm => palmStemMat,
                TreeSpecies.Swamp        => swampStemMat,
                TreeSpecies.Goblin       => goblinStemMat,
                _                        => stemMat
            };
            Material leafM = Species switch
            {
                TreeSpecies.Pine         => pineLeafMat,
                TreeSpecies.Birch        => birchLeafMat,
                TreeSpecies.AutumnOak    => autumnLeafMat,
                TreeSpecies.Jungle       => jungleLeafMat,
                TreeSpecies.Bamboo       => bambooLeafMat,
                TreeSpecies.Sakura       => sakuraBloomMat,
                TreeSpecies.PaleOak      => paleLeafMat,
                TreeSpecies.DatePalm     => palmLeafMat,
                TreeSpecies.TropicalPalm => palmLeafMat,
                TreeSpecies.Swamp        => swampLeafMat,
                TreeSpecies.Goblin       => goblinLeafMat,
                _                        => oakLeafMat
            };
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
        if (soilMat == null)        soilMat        = EldaraGameplayFx.CreateLitMaterial(new Color(0.36f, 0.24f, 0.14f), 0.10f);
        if (wetSoilMat == null)     wetSoilMat     = EldaraGameplayFx.CreateLitMaterial(new Color(0.19f, 0.12f, 0.07f), 0.30f);
        if (stemMat == null)        stemMat        = EldaraGameplayFx.CreateLitMaterial(new Color(0.46f, 0.29f, 0.14f), 0.16f);
        if (birchStemMat == null)   birchStemMat   = EldaraGameplayFx.CreateLitMaterial(new Color(0.86f, 0.85f, 0.80f), 0.18f);
        if (sakuraStemMat == null)  sakuraStemMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.24f, 0.14f, 0.13f), 0.18f);
        if (paleStemMat == null)    paleStemMat    = EldaraGameplayFx.CreateLitMaterial(new Color(0.56f, 0.55f, 0.53f), 0.14f);
        if (palmStemMat == null)    palmStemMat    = EldaraGameplayFx.CreateLitMaterial(new Color(0.54f, 0.38f, 0.22f), 0.16f);
        if (swampStemMat == null)   swampStemMat   = EldaraGameplayFx.CreateLitMaterial(new Color(0.28f, 0.24f, 0.16f), 0.15f);
        if (goblinStemMat == null)  goblinStemMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.22f, 0.16f, 0.26f), 0.20f);
        if (oakLeafMat == null)     oakLeafMat     = EldaraGameplayFx.CreateLitMaterial(new Color(0.22f, 0.64f, 0.20f), 0.20f);
        if (pineLeafMat == null)    pineLeafMat    = EldaraGameplayFx.CreateLitMaterial(new Color(0.13f, 0.44f, 0.20f), 0.18f);
        if (birchLeafMat == null)   birchLeafMat   = EldaraGameplayFx.CreateLitMaterial(new Color(0.42f, 0.78f, 0.28f), 0.22f);
        if (autumnLeafMat == null)  autumnLeafMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.90f, 0.48f, 0.12f), 0.22f);
        if (jungleLeafMat == null)  jungleLeafMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.13f, 0.48f, 0.14f), 0.18f);
        if (bambooLeafMat == null)  bambooLeafMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.32f, 0.68f, 0.20f), 0.26f);
        if (sakuraLeafMat == null)  sakuraLeafMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.96f, 0.56f, 0.74f), 0.26f);
        if (sakuraBloomMat == null) sakuraBloomMat = EldaraGameplayFx.CreateLitMaterial(new Color(1.00f, 0.76f, 0.88f), 0.28f);
        if (paleLeafMat == null)    paleLeafMat    = EldaraGameplayFx.CreateLitMaterial(new Color(0.68f, 0.72f, 0.68f), 0.14f);
        if (paleMossMat == null)    paleMossMat    = EldaraGameplayFx.CreateLitMaterial(new Color(0.58f, 0.63f, 0.58f), 0.12f);
        if (palmLeafMat == null)    palmLeafMat    = EldaraGameplayFx.CreateLitMaterial(new Color(0.24f, 0.70f, 0.22f), 0.24f);
        if (dateFruitMat == null)   dateFruitMat   = EldaraGameplayFx.CreateLitMaterial(new Color(0.92f, 0.64f, 0.16f), 0.35f);
        if (coconutMat == null)     coconutMat     = EldaraGameplayFx.CreateLitMaterial(new Color(0.42f, 0.28f, 0.14f), 0.22f);
        if (swampLeafMat == null)   swampLeafMat   = EldaraGameplayFx.CreateLitMaterial(new Color(0.26f, 0.42f, 0.18f), 0.18f);
        if (goblinLeafMat == null)  goblinLeafMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.36f, 0.18f, 0.52f), 0.24f);
        if (goblinGlowMat == null)  goblinGlowMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.28f, 0.82f, 0.46f), 0.32f);
    }
}

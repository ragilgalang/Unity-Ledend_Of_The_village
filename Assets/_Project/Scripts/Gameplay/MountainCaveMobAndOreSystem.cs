using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Sistem Spawn Alami untuk Goa Bawah Tanah Pegunungan Bebatuan:
/// 1. Urat bijih tambang alami (semua ore non-portal: Coal, Copper, Iron, Gold, Lapis, Diamond, Emerald Ore,
///    dan Ore Langka Eksklusif 'mythril_ore' dengan persentase langka!) yang bisa ditambang &amp; respawn alami.
/// 2. Mob Zombie &amp; Skeleton Goa HD yang spawn secara alami di seluruh luas Goa Pegunungan.
/// </summary>
public class MountainCaveMobAndOreSystem : MonoBehaviour
{
    public static MountainCaveMobAndOreSystem Instance { get; private set; }

    public int maxActiveCaveMobs = 16;
    public float mobSpawnInterval = 4.5f;
    public float oreRespawnCheckInterval = 12.0f;

    private readonly List<HostileMobBase> activeMobs = new List<HostileMobBase>();
    private readonly List<MountainCaveOreNode> oreNodes = new List<MountainCaveOreNode>();
    private float mobSpawnTimer;
    private float oreCheckTimer;
    private Transform playerTr;
    private Transform oresRoot;
    private Transform mobsRoot;

    public static void EnsureActive()
    {
        if (Instance != null) return;
        var go = new GameObject("MountainCave_MobAndOreSystem");
        Instance = go.AddComponent<MountainCaveMobAndOreSystem>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        oresRoot = new GameObject("MountainCave_Ores").transform;
        oresRoot.SetParent(transform, false);
        mobsRoot = new GameObject("MountainCave_Mobs").transform;
        mobsRoot.SetParent(transform, false);
    }

    private void Start()
    {
        SpawnInitialCaveOres();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (playerTr == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTr = pc.transform;
        }
        if (playerTr == null) return;

        // Cek apakah pemain berada di dalam Goa Pegunungan Bawah Tanah
        Vector2 pXZ = new Vector2(playerTr.position.x, playerTr.position.z);
        bool playerInCave = (pXZ - RockyMountainBiomeBuilder.MountainCenterXZ).sqrMagnitude <= (RockyMountainBiomeBuilder.CaveOuterRadius + 15f) * (RockyMountainBiomeBuilder.CaveOuterRadius + 15f)
                         && playerTr.position.y < RockyMountainBiomeBuilder.CaveCeilingY + 2f
                         && playerTr.position.y > RockyMountainBiomeBuilder.CaveFloorY - 8f;

        // 1. Spawn alami Zombie & Skeleton di dalam goa
        if (playerInCave)
        {
            mobSpawnTimer -= dt;
            if (mobSpawnTimer <= 0f)
            {
                mobSpawnTimer = mobSpawnInterval;
                PruneDeadMobs();
                if (activeMobs.Count < maxActiveCaveMobs)
                {
                    TrySpawnNaturalCaveMob();
                }
            }
        }

        // 2. Respawn alami urat bijih yang sudah ditambang
        oreCheckTimer -= dt;
        if (oreCheckTimer <= 0f)
        {
            oreCheckTimer = oreRespawnCheckInterval;
            for (int i = 0; i < oreNodes.Count; i++)
            {
                if (oreNodes[i] != null)
                    oreNodes[i].TickRespawn(Time.time);
            }
        }
    }

    private void SpawnInitialCaveOres()
    {
        var pts = RockyMountainBiomeBuilder.CaveOreSpawnPoints;
        if (pts == null || pts.Count == 0) return;

        var rng = new System.Random(88421);
        for (int i = 0; i < pts.Count; i++)
        {
            var oreKind = RollNaturalCaveOreKind((float)rng.NextDouble());
            var node = MountainCaveOreNode.Create(oresRoot, pts[i], oreKind);
            if (node != null) oreNodes.Add(node);
        }
    }

    /// <summary>
    /// Persentase spawn alami seluruh ore non-portal + Emerald Ore (langka 8%) &amp; Mythril Langka (5%).
    /// </summary>
    public static CaveOreKind RollNaturalCaveOreKind(float roll01)
    {
        if (roll01 < 0.05f) return CaveOreKind.MythrilRare; // 5% Ore Langka (untuk Toko Penyihir!)
        if (roll01 < 0.13f) return CaveOreKind.Emerald;     // 8% Emerald Ore (langka)
        if (roll01 < 0.20f) return CaveOreKind.Diamond;     // 7% Diamond Ore
        if (roll01 < 0.29f) return CaveOreKind.Lapis;       // 9% Lapis Lazuli Ore
        if (roll01 < 0.42f) return CaveOreKind.Gold;        // 13% Gold Ore
        if (roll01 < 0.60f) return CaveOreKind.Iron;        // 18% Iron Ore
        if (roll01 < 0.78f) return CaveOreKind.Copper;      // 18% Copper Ore
        return CaveOreKind.Coal;                            // 22% Coal Ore
    }

    private void PruneDeadMobs()
    {
        for (int i = activeMobs.Count - 1; i >= 0; i--)
        {
            if (activeMobs[i] == null || activeMobs[i].IsMobDead)
                activeMobs.RemoveAt(i);
        }
    }

    private void TrySpawnNaturalCaveMob()
    {
        var pts = RockyMountainBiomeBuilder.CaveMobSpawnPoints;
        if (pts == null || pts.Count == 0 || playerTr == null) return;

        for (int tries = 0; tries < 8; tries++)
        {
            Vector3 pt = pts[Random.Range(0, pts.Count)];
            float d = Vector3.Distance(pt, playerTr.position);
            if (d < 18f || d > 72f) continue;

            // 3 Mob Goa Baru HD: Golem Kristal (Melee Tank), Pengintai Bayangan (Melee Cepat), & Penyihir Kristal (Ranged)!
            float roll = Random.value;
            HostileMobBase mob = roll < 0.34f
                ? (HostileMobBase)CaveStoneGolemAI.Spawn(mobsRoot, pt)
                : (roll < 0.68f
                    ? (HostileMobBase)CaveShadowStalkerAI.Spawn(mobsRoot, pt)
                    : (HostileMobBase)CaveCrystalMageAI.Spawn(mobsRoot, pt));

            if (mob != null)
            {
                activeMobs.Add(mob);
                return;
            }
        }
    }
}

public enum CaveOreKind
{
    Coal,
    Copper,
    Iron,
    Gold,
    Lapis,
    Diamond,
    Emerald,
    MythrilRare
}

/// <summary>Urat Bijih Tambang di dalam Goa Pegunungan (bisa ditambang dengan [E] maupun Beliung/Klik Kiri &amp; respawn alami).</summary>
public class MountainCaveOreNode : Interactable, IDamageable
{
    public CaveOreKind oreKind;
    private float hp = 30f;
    private float maxHp = 30f;
    private bool isDepleted;
    private float respawnAtTime;
    private GameObject visualGroup;
    private Collider mainCol;

    private static Material matRockBase;
    private static readonly Dictionary<CaveOreKind, Material> oreMats = new Dictionary<CaveOreKind, Material>();

    public static MountainCaveOreNode Create(Transform parent, Vector3 pos, CaveOreKind kind)
    {
        EnsureOreMaterials();
        var go = new GameObject($"CaveOre_{kind}");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        var node = go.AddComponent<MountainCaveOreNode>();
        node.oreKind = kind;
        node.prompt = $"Tekan E / Klik Kiri â€” Tambang {GetDisplayName(kind)}";
        node.maxHp = kind == CaveOreKind.MythrilRare ? 55f : (kind == CaveOreKind.Emerald || kind == CaveOreKind.Diamond ? 45f : 28f);
        node.hp = node.maxHp;

        var vis = new GameObject("OreVisual");
        vis.transform.SetParent(go.transform, false);
        node.visualGroup = vis;

        // Batu induk organik
        var rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        rock.transform.SetParent(vis.transform, false);
        rock.transform.localScale = new Vector3(1.65f, 1.25f, 1.55f);
        Destroy(rock.GetComponent<Collider>());
        rock.GetComponent<Renderer>().sharedMaterial = matRockBase;

        // 5 kristal bijih menonjol
        Material oreMat = oreMats[kind];
        for (int i = 0; i < 5; i++)
        {
            float a = (i / 5f) * Mathf.PI * 2f;
            var gem = GameObject.CreatePrimitive(PrimitiveType.Cube);
            gem.transform.SetParent(vis.transform, false);
            gem.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.56f, 0.28f + (i % 2) * 0.25f, Mathf.Sin(a) * 0.56f);
            gem.transform.localRotation = Quaternion.Euler(25f * i, a * Mathf.Rad2Deg, 18f * i);
            gem.transform.localScale = kind == CaveOreKind.MythrilRare
                ? new Vector3(0.38f, 0.62f, 0.38f)
                : new Vector3(0.32f, 0.42f, 0.32f);
            Destroy(gem.GetComponent<Collider>());
            gem.GetComponent<Renderer>().sharedMaterial = oreMat;
        }

        var col = go.AddComponent<SphereCollider>();
        col.radius = 1.15f;
        col.center = new Vector3(0f, 0.35f, 0f);
        node.mainCol = col;
        return node;
    }

    public override void Interact(PlayerController player)
    {
        if (isDepleted) return;
        HarvestNow();
    }

    public void TakeDamage(float amount)
    {
        if (isDepleted || amount <= 0f) return;
        float mult = EldaraMagicBuffSystem.GetMiningSpeedMultiplier();
        hp -= amount * mult;
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.5f, GetOreColor(oreKind), Color.white, 8, 2.8f, 0.08f, 0.35f);
        if (hp <= 0f) HarvestNow();
    }

    private void HarvestNow()
    {
        isDepleted = true;
        respawnAtTime = Time.time + (oreKind == CaveOreKind.MythrilRare ? 180f : 120f);
        if (visualGroup != null) visualGroup.SetActive(false);
        if (mainCol != null) mainCol.enabled = false;

        string itemId = GetDropItemId(oreKind);
        int qty = (oreKind == CaveOreKind.Coal || oreKind == CaveOreKind.Copper) ? Random.Range(2, 4) : Random.Range(1, 3);
        if (EldaraMagicBuffSystem.HasFortuneBuff && Random.value < 0.70f)
            qty *= 2;

        if (Inventory.Instance != null)
            Inventory.Instance.Add(itemId, qty, showToast: false);

        HotbarHUD.AddExperience(oreKind == CaveOreKind.MythrilRare ? 45f : (oreKind == CaveOreKind.Emerald ? 30f : 15f));
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.6f, GetOreColor(oreKind), Color.white, 18, 4.2f, 0.11f, 0.55f);
        InventoryUI.ShowToast($"<color=#9BEBFF>â› Mendapatkan +{qty} {GetDisplayName(oreKind)}!</color>");
    }

    public void TickRespawn(float now)
    {
        if (!isDepleted || now < respawnAtTime) return;
        isDepleted = false;
        hp = maxHp;
        if (visualGroup != null) visualGroup.SetActive(true);
        if (mainCol != null) mainCol.enabled = true;
    }

    private static string GetDropItemId(CaveOreKind k) => k switch
    {
        CaveOreKind.Coal        => "coal",
        CaveOreKind.Copper      => "copper_ore",
        CaveOreKind.Iron        => "iron_ore",
        CaveOreKind.Gold        => "gold_ore",
        CaveOreKind.Lapis       => "lapis_lazuli",
        CaveOreKind.Diamond     => "diamond",
        CaveOreKind.Emerald     => "emerald",
        CaveOreKind.MythrilRare => "mythril_ore",
        _                       => "stone"
    };

    private static string GetDisplayName(CaveOreKind k) => k switch
    {
        CaveOreKind.Coal        => "Batu Bara",
        CaveOreKind.Copper      => "Bijih Tembaga",
        CaveOreKind.Iron        => "Bijih Besi",
        CaveOreKind.Gold        => "Bijih Emas",
        CaveOreKind.Lapis       => "Lapis Lazuli",
        CaveOreKind.Diamond     => "Berlian",
        CaveOreKind.Emerald     => "Zamrud (Emerald)",
        CaveOreKind.MythrilRare => "Bijih Mythril Langka",
        _                       => "Batu"
    };

    private static Color GetOreColor(CaveOreKind k) => k switch
    {
        CaveOreKind.Coal        => new Color(0.14f, 0.14f, 0.16f),
        CaveOreKind.Copper      => new Color(0.84f, 0.46f, 0.24f),
        CaveOreKind.Iron        => new Color(0.76f, 0.72f, 0.68f),
        CaveOreKind.Gold        => new Color(1.00f, 0.82f, 0.20f),
        CaveOreKind.Lapis       => new Color(0.18f, 0.42f, 0.96f),
        CaveOreKind.Diamond     => new Color(0.28f, 0.92f, 1.00f),
        CaveOreKind.Emerald     => new Color(0.16f, 0.92f, 0.44f),
        CaveOreKind.MythrilRare => new Color(0.86f, 0.34f, 1.00f),
        _                       => Color.gray
    };

    private static void EnsureOreMaterials()
    {
        if (matRockBase != null && oreMats.Count > 0) return;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        matRockBase = new Material(sh) { name = "M_CaveOreRockBase", enableInstancing = true };
        if (matRockBase.HasProperty("_BaseColor")) matRockBase.SetColor("_BaseColor", new Color(0.26f, 0.27f, 0.31f));
        if (matRockBase.HasProperty("_Smoothness")) matRockBase.SetFloat("_Smoothness", 0.20f);

        foreach (CaveOreKind k in System.Enum.GetValues(typeof(CaveOreKind)))
        {
            var m = new Material(sh) { name = $"M_CaveOre_{k}", enableInstancing = true };
            Color c = GetOreColor(k);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.85f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", k == CaveOreKind.Coal ? 0.1f : 0.45f);
            if (k == CaveOreKind.Emerald || k == CaveOreKind.Diamond || k == CaveOreKind.MythrilRare || k == CaveOreKind.Lapis)
            {
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * (k == CaveOreKind.MythrilRare ? 2.4f : 1.5f));
            }
            oreMats[k] = m;
        }
    }
}


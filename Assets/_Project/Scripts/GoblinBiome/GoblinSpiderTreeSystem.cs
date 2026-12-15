using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Eldara.AI.BehaviourTree;

/// <summary>
/// Mengubah seluruh pohon di Bioma Goblin menjadi Pohon Khusus Bioma Goblin ("Pohon Kutukan Goblin")
/// lengkap dengan Jaring Laba-Laba 3D interaktif &amp; Laba-Laba Raksasa penjaga:
/// - Batang melilit gelap keunguan, akar banir mencengkeram tanah rawa, dahan berduri, tajuk gelap-zamrud,
///   &amp; kantong jamur ungu berpendar.
/// - Setiap pohon berjaring memiliki Jaring Laba-Laba 3D yang bisa diambil dengan [E] -> masuk Inventory ("cobweb").
/// - Jika jaringnya diambil, Laba-Laba Raksasa di pohon itu (&amp; sekitar 14m) langsung marah &amp; menyerang pemain!
/// </summary>
public class GoblinSpiderTreeSystem : MonoBehaviour
{
    public const string RootName = "--- GOBLIN BIOME CURSED TREES & SPIDERS ---";
    private static GoblinSpiderTreeSystem instance;

    private Material matGoblinBark;
    private Material matGoblinBarkDark;
    private Material matGoblinCanopy;
    private Material matGoblinCanopyDark;
    private Material matGoblinFungiGlow;
    private Material matSpiderWeb;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureInActiveScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureInActiveScene();
    }

    private static void EnsureInActiveScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.name.Contains("SampleScene")) return;
        if (GameObject.Find(Eldara.SmoothMinecraftWorldGenerator.TerrainRootName) == null) return;
        if (instance != null || GameObject.Find(RootName) != null) return;

        var go = new GameObject(RootName);
        instance = go.AddComponent<GoblinSpiderTreeSystem>();
        instance.BuildGoblinForest();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void BuildGoblinForest()
    {
        CreateMaterials();
        var replacedSpots = new List<Vector2>(90);

        // 1. Cari & ganti pohon lama di dalam Bioma Goblin dengan Pohon Kutukan Goblin khusus
        var floraRoot = GameObject.Find("--- MINECRAFT BIOME FLORA ---");
        if (floraRoot != null)
            ReplaceLegacyTreesInGoblinBiome(floraRoot.transform, replacedSpots);

        // 2. Pastikan jumlah Pohon Kutukan Goblin cukup lebat di seluruh Bioma Goblin (target 68 pohon)
        var rng = new System.Random(260914);
        int idx = replacedSpots.Count;
        for (int attempt = 0; attempt < 900 && replacedSpots.Count < 68; attempt++)
        {
            float wx = Mathf.Lerp(-710f, 15f, (float)rng.NextDouble());
            float wz = Mathf.Lerp(-775f, -478f, (float)rng.NextDouble());

            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome)
                continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(wx, wz, 14f))
                continue;
            // Hindari tepat di tengah alun-alun Benteng Goblin (-360, -605)
            if (Vector2.Distance(new Vector2(wx, wz), new Vector2(-360f, -605f)) < 24f)
                continue;

            bool tooClose = false;
            for (int u = 0; u < replacedSpots.Count; u++)
                if ((replacedSpots[u] - new Vector2(wx, wz)).sqrMagnitude < 16f * 16f) { tooClose = true; break; }
            if (tooClose) continue;

            Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(wx, wz, out float wy, out Vector3 nrm);
            if (wy < 0.8f || nrm.y < 0.65f) continue;

            replacedSpots.Add(new Vector2(wx, wz));
            BuildGoblinCursedTree(new Vector3(wx, wy, wz), 0.95f + (float)rng.NextDouble() * 0.45f, (float)rng.NextDouble() * 360f, idx, hasSpiderWeb: idx % 2 == 0, rng);
            idx++;
        }

        Debug.Log($"<color=#B48BFF>[GoblinSpiderTrees] {replacedSpots.Count} Pohon Kutukan Goblin berjaring &amp; Laba-Laba Rawa aktif di Bioma Goblin!</color>");
    }

    private void ReplaceLegacyTreesInGoblinBiome(Transform parent, List<Vector2> spots)
    {
        var rng = new System.Random(260915);
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform ch = parent.GetChild(i);
            if (ch == null || !ch.gameObject.activeSelf) continue;

            string cn = ch.name.ToLowerInvariant();
            bool isTree = cn.Contains("tree") || cn.Contains("oak") || cn.Contains("pine") || cn.Contains("birch");
            if (isTree)
            {
                Vector3 p = ch.position;
                if (p.z <= -468f && p.x <= 24f &&
                    Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(p.x, p.z) == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome)
                {
                    ch.gameObject.SetActive(false);

                    // Hindari tumpuk terlalu rapat & jaga pusat Benteng Goblin tetap lapang
                    if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(-360f, -605f)) < 22f) continue;
                    bool near = false;
                    for (int u = 0; u < spots.Count; u++)
                        if ((spots[u] - new Vector2(p.x, p.z)).sqrMagnitude < 14f * 14f) { near = true; break; }
                    if (near || spots.Count >= 68) continue;

                    spots.Add(new Vector2(p.x, p.z));
                    BuildGoblinCursedTree(p, 0.95f + (float)rng.NextDouble() * 0.45f, (float)rng.NextDouble() * 360f, spots.Count - 1, hasSpiderWeb: spots.Count % 2 == 1, rng);
                }
                continue;
            }

            if (ch.childCount > 0)
                ReplaceLegacyTreesInGoblinBiome(ch, spots);
        }
    }

    private void BuildGoblinCursedTree(Vector3 pos, float s, float yaw, int idx, bool hasSpiderWeb, System.Random rng)
    {
        var root = new GameObject($"Goblin_Cursed_Tree_{idx:D2}");
        root.transform.SetParent(transform, false);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        // 1. 5 Akar Banir Gelap Melilit mencengkeram tanah rawa goblin
        for (int r = 0; r < 5; r++)
        {
            float ang = (r / 5f) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.3f;
            float reach = (1.65f + (float)rng.NextDouble() * 0.7f) * s;
            Vector3 pTop = new Vector3(Mathf.Cos(ang) * 0.25f * s, 1.7f * s, Mathf.Sin(ang) * 0.25f * s);
            Vector3 pBot = new Vector3(Mathf.Cos(ang) * reach, -0.55f * s, Mathf.Sin(ang) * reach);
            MakeLimb(root.transform, $"Root_{r}", pTop, pBot, 0.34f * s, matGoblinBarkDark);
        }

        // 2. Batang Pohon Kutukan melengkung bengkok khas Bioma Goblin
        float leanX = ((float)rng.NextDouble() - 0.5f) * 1.1f * s;
        float leanZ = ((float)rng.NextDouble() - 0.5f) * 1.1f * s;
        Vector3 t0 = new Vector3(0f, -0.35f * s, 0f);
        Vector3 t1 = new Vector3(leanX * 0.55f, 3.0f * s, leanZ * 0.55f);
        Vector3 t2 = new Vector3(leanX, 5.8f * s, leanZ);
        MakeLimb(root.transform, "Trunk_Low", t0, t1, 0.66f * s, matGoblinBark);
        MakeLimb(root.transform, "Trunk_Top", t1, t2, 0.46f * s, matGoblinBarkDark);

        // Kantong jamur ungu bercahaya menempel di batang
        MakePart(root.transform, "FungiSac_A", PrimitiveType.Sphere, new Vector3(0.38f * s, 1.85f * s, 0.22f * s), new Vector3(0.32f * s, 0.24f * s, 0.28f * s), Quaternion.identity, matGoblinFungiGlow);
        MakePart(root.transform, "FungiSac_B", PrimitiveType.Sphere, new Vector3(-0.34f * s, 2.75f * s, -0.18f * s), new Vector3(0.26f * s, 0.20f * s, 0.24f * s), Quaternion.identity, matGoblinFungiGlow);

        // 3. 5 Dahan Berduri Menyebar + Tajuk Gelap-Zamrud Berlapis
        for (int b = 0; b < 5; b++)
        {
            float bAng = (b / 5f) * Mathf.PI * 2f + 0.3f;
            float bReach = (2.4f + (b % 2) * 0.8f) * s;
            Vector3 bStart = Vector3.Lerp(t1, t2, 0.65f);
            Vector3 bEnd = t2 + new Vector3(Mathf.Cos(bAng) * bReach, (0.4f + (b % 3) * 0.45f) * s, Mathf.Sin(bAng) * bReach);
            MakeLimb(root.transform, $"Branch_{b}", bStart, bEnd, 0.24f * s, matGoblinBarkDark);

            Material leafM = (b % 2 == 0) ? matGoblinCanopy : matGoblinCanopyDark;
            MakePart(root.transform, $"Canopy_{b}", PrimitiveType.Sphere, bEnd + Vector3.up * (0.45f * s),
                new Vector3(3.6f * s, 2.3f * s, 3.4f * s), Quaternion.Euler(0f, b * 36f, 0f), leafM);
            MakePart(root.transform, $"CanopySub_{b}", PrimitiveType.Sphere,
                bEnd + new Vector3(Mathf.Cos(bAng) * 0.9f * s, 1.25f * s, Mathf.Sin(bAng) * 0.9f * s),
                new Vector3(2.4f * s, 1.75f * s, 2.3f * s), Quaternion.identity, matGoblinCanopy);
        }
        MakePart(root.transform, "Canopy_Crown", PrimitiveType.Sphere, t2 + Vector3.up * (1.65f * s),
            new Vector3(4.5f * s, 2.8f * s, 4.3f * s), Quaternion.identity, matGoblinCanopyDark);

        var col = root.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 3.0f * s, 0f);
        col.radius = 0.62f * s;
        col.height = 6.2f * s;

        // 4. Jaring Laba-Laba 3D Interaktif + Laba-Laba Raksasa Penjaga Pohon
        if (hasSpiderWeb)
        {
            var webGo = new GameObject($"Goblin_SpiderWeb_{idx:D2}");
            webGo.transform.SetParent(root.transform, false);
            webGo.transform.localPosition = new Vector3(0f, 1.65f * s, 1.05f * s);
            webGo.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);

            var web = webGo.AddComponent<GoblinSpiderWebInteractable>();
            web.Initialize(matSpiderWeb, s);

            if (!EldaraWorldStore.IsPeacefulMode)
            {
                Vector3 spiderPos = root.transform.TransformPoint(new Vector3(0.45f * s, 0.05f, 1.85f * s));
                Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(spiderPos.x, spiderPos.z, out float sy, out _);
                spiderPos.y = Mathf.Max(0.2f, sy);
                var spider = GoblinSpiderAI.SpawnSingle(idx, spiderPos, yaw, transform);
                web.LinkGuardianSpider(spider);
            }
        }
    }

    private static void MakeLimb(Transform parent, string name, Vector3 a, Vector3 b, float thickness, Material mat)
    {
        Vector3 diff = b - a;
        float len = diff.magnitude;
        if (len < 0.02f) return;
        var g = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = (a + b) * 0.5f;
        g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, diff / len);
        g.transform.localScale = new Vector3(thickness, len * 0.54f, thickness);
        g.GetComponent<Renderer>().sharedMaterial = mat;
        Destroy(g.GetComponent<Collider>());
    }

    private static void MakePart(Transform parent, string name, PrimitiveType type, Vector3 lp, Vector3 ls, Quaternion lr, Material mat)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localRotation = lr;
        g.transform.localScale = ls;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        Destroy(g.GetComponent<Collider>());
    }

    private void CreateMaterials()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (lit == null) return;

        matGoblinBark       = MakeMat(lit, "M_GoblinTree_Bark",       new Color(0.22f, 0.16f, 0.24f), 0.14f);
        matGoblinBarkDark   = MakeMat(lit, "M_GoblinTree_BarkDark",   new Color(0.14f, 0.10f, 0.16f), 0.12f);
        matGoblinCanopy     = MakeMat(lit, "M_GoblinTree_Canopy",     new Color(0.16f, 0.34f, 0.22f), 0.16f);
        matGoblinCanopyDark = MakeMat(lit, "M_GoblinTree_CanopyDark", new Color(0.12f, 0.22f, 0.20f), 0.14f);
        matGoblinFungiGlow  = MakeMat(lit, "M_GoblinTree_Fungi",      new Color(0.68f, 0.24f, 0.92f), 0.55f, new Color(0.64f, 0.20f, 0.92f) * 2.2f);

        // Material sutra jaring laba-laba semi-transparan
        matSpiderWeb = new Material(lit) { name = "M_GoblinTree_SpiderWeb" };
        if (matSpiderWeb.HasProperty("_Surface")) matSpiderWeb.SetFloat("_Surface", 1f);
        matSpiderWeb.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        matSpiderWeb.SetOverrideTag("RenderType", "Transparent");
        matSpiderWeb.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        matSpiderWeb.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        matSpiderWeb.SetInt("_ZWrite", 0);
        matSpiderWeb.renderQueue = 3010;
        Color wc = new Color(0.94f, 0.96f, 0.98f, 0.78f);
        if (matSpiderWeb.HasProperty("_BaseColor")) matSpiderWeb.SetColor("_BaseColor", wc);
        matSpiderWeb.color = wc;
    }

    private static Material MakeMat(Shader sh, string name, Color col, float smooth, Color? emis = null)
    {
        var m = new Material(sh) { name = name };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        m.color = col;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (emis.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emis.Value);
        }
        return m;
    }
}

/// <summary>
/// Jaring Laba-Laba 3D pada Pohon Kutukan Goblin.
/// Jika diambil dengan [E], memberikan Jaring Laba-Laba ("cobweb") &amp; langsung memicu serangan Laba-Laba penjaga!
/// </summary>
public class GoblinSpiderWebInteractable : Interactable
{
    private Transform visualRoot;
    private GoblinSpiderAI guardianSpider;
    private bool harvested;
    private float regrowAt;

    public void Initialize(Material webMat, float scale)
    {
        visualRoot = new GameObject("SpiderWeb_Visual").transform;
        visualRoot.SetParent(transform, false);

        float r = 1.25f * scale;
        // 8 benang jari-jari utama jaring laba-laba
        for (int i = 0; i < 8; i++)
        {
            float ang = i * 45f;
            var spoke = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spoke.name = "WebSpoke_" + i;
            spoke.transform.SetParent(visualRoot, false);
            spoke.transform.localPosition = Vector3.zero;
            spoke.transform.localRotation = Quaternion.Euler(0f, 0f, ang);
            spoke.transform.localScale = new Vector3(0.032f, r * 2.0f, 0.015f);
            Destroy(spoke.GetComponent<Collider>());
            spoke.GetComponent<Renderer>().sharedMaterial = webMat;
        }

        // 3 cincin spiral benang melingkar
        float[] ringRadii = { 0.38f * r, 0.70f * r, 0.96f * r };
        for (int ring = 0; ring < ringRadii.Length; ring++)
        {
            float rr = ringRadii[ring];
            float segLen = (2f * Mathf.PI * rr / 8f) * 1.04f;
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) * 45f * Mathf.Deg2Rad;
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = $"WebRing_{ring}_{i}";
                seg.transform.SetParent(visualRoot, false);
                seg.transform.localPosition = new Vector3(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr, 0f);
                seg.transform.localRotation = Quaternion.Euler(0f, 0f, (i + 0.5f) * 45f + 90f);
                seg.transform.localScale = new Vector3(segLen, 0.028f, 0.014f);
                Destroy(seg.GetComponent<Collider>());
                seg.GetComponent<Renderer>().sharedMaterial = webMat;
            }
        }

        var box = gameObject.AddComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(r * 2.0f, r * 2.0f, 0.55f);
        box.isTrigger = false;

        prompt = "Tekan E untuk mengambil Jaring Laba-Laba";
    }

    public void LinkGuardianSpider(GoblinSpiderAI spider)
    {
        guardianSpider = spider;
    }

    private void Update()
    {
        if (harvested && Time.time >= regrowAt)
        {
            harvested = false;
            if (visualRoot != null) visualRoot.gameObject.SetActive(true);
            var col = GetComponent<Collider>();
            if (col != null) col.enabled = true;
            prompt = "Tekan E untuk mengambil Jaring Laba-Laba";
        }
    }

    public override void Interact(PlayerController player)
    {
        if (harvested) return;

        harvested = true;
        regrowAt = Time.time + 120f;
        if (visualRoot != null) visualRoot.gameObject.SetActive(false);
        var col = GetComponent<Collider>();
        if (col != null) col.enabled = false;
        prompt = "";

        int qty = Random.Range(2, 4);
        if (Inventory.Instance != null)
            Inventory.Instance.Add("cobweb", qty, showToast: false);
        HotbarHUD.AddExperience(15f);

        EldaraGameplayFx.SpawnBurst(transform.position,
            new Color(0.95f, 0.97f, 1.00f), new Color(0.68f, 0.74f, 0.80f), 16, 2.8f, 0.08f, 0.55f);

        // Bangunkan & marahkan Laba-Laba penjaga jaring (serta laba-laba di pohon sekitar 14m)!
        bool triggeredAttack = false;
        if (player != null && !EldaraWorldStore.IsPeacefulMode && !EldaraWorldStore.IsCreativeMode)
        {
            if (guardianSpider != null && !guardianSpider.IsMobDead)
            {
                guardianSpider.AlertFromWebTaken(player.transform);
                triggeredAttack = true;
            }
            var allSpiders = FindObjectsByType<GoblinSpiderAI>(FindObjectsSortMode.None);
            for (int i = 0; i < allSpiders.Length; i++)
            {
                var sp = allSpiders[i];
                if (sp == null || sp.IsMobDead || sp == guardianSpider) continue;
                if (Vector3.Distance(sp.transform.position, transform.position) <= 14f)
                {
                    sp.AlertFromWebTaken(player.transform);
                    triggeredAttack = true;
                }
            }
        }

        if (triggeredAttack)
            InventoryUI.ShowToast($"<color=#FF7088>Laba-Laba Rawa marah karena jaringnya diambil!</color> (+{qty} Jaring Laba-Laba)");
        else
            InventoryUI.ShowToast($"<color=#DCE8F5>+{qty} Jaring Laba-Laba</color> (+15 XP)");
    }
}

/// <summary>
/// Laba-Laba Raksasa Bioma Goblin HD Organik (8 kaki artikulasi + 8 mata menyala + taring berbisa).
/// Menjaga pohon berjaringnya; langsung menyerang agresif jika jaringnya diambil pemain!
/// </summary>
public class GoblinSpiderAI : HostileMobBase, IDamageable
{
    public float maxHealth = 52f;
    public float walkSpeed = 2.1f;
    public float chaseSpeed = 5.1f;
    public float attackRange = 2.25f;
    public float attackDamage = 9f;
    public float attackCooldown = 1.25f;
    public float leashRadius = 26f;

    private enum AIState { GuardWeb, Chase, Attack, Returning, Dead }
    private AIState state = AIState.GuardWeb;
    public override bool IsMobDead => state == AIState.Dead;

    [Header("Status Behaviour Tree (Debug)")]
    [SerializeField] private string currentActiveBranch = "GuardWeb";
    private BTNode rootBT;
    private float frameDt;
    private bool frameCanTarget;
    private float frameDistPlayer;
    private float frameDistHome;

    private Vector3 homePos;
    private Transform playerTr;
    private Health playerHealth;
    private SphereCollider bodyCol;

    private float currentHealth;
    private float attackTimer;
    private float hitFlashTimer;
    private float deathTimer;
    private float scuttlePhase;
    private float currentSpeed;
    private bool enragedByWeb;

    private Transform modelRoot;
    private Transform[] legPivots;
    private Renderer[] bodyRenderers;
    private Color[] baseColors;
    private Transform hpBarRoot;
    private Transform hpBarFill;

    private static Material matBodyDark, matAbdomenStripe, matEyeRed, matFangVenom;
    private static AudioClip hissClip;

    public static GoblinSpiderAI SpawnSingle(int idx, Vector3 worldPos, float yaw, Transform parent)
    {
        var go = new GameObject($"Goblin_Spider_{idx:D2}");
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.position = worldPos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        var ai = go.AddComponent<GoblinSpiderAI>();
        ai.homePos = worldPos;
        ai.currentHealth = ai.maxHealth;
        ai.BuildOrganicSpider();
        return ai;
    }

    public void AlertFromWebTaken(Transform target)
    {
        if (state == AIState.Dead || ShouldIgnorePlayer || EldaraWorldStore.IsCreativeMode) return;
        playerTr = target;
        if (playerTr != null && playerHealth == null) playerHealth = playerTr.GetComponent<Health>();
        enragedByWeb = true;
        state = AIState.Chase;
        PlayHiss(0.75f);
    }

    public override void OnRestoredFromPeaceful()
    {
        if (state == AIState.Dead) return;
        state = AIState.GuardWeb;
        enragedByWeb = false;
        currentSpeed = 0f;
    }

    private void BuildBehaviourTree()
    {
        var returnSeq = new BTSequence(
            new BTCondition(() =>
            {
                float maxLeash = enragedByWeb ? leashRadius * 1.45f : leashRadius;
                return state == AIState.Returning || (!frameCanTarget && frameDistHome > 1.8f) || frameDistHome > maxLeash;
            }),
            new BTAction(() =>
            {
                enragedByWeb = false;
                state = AIState.Returning;
                currentActiveBranch = "ReturnToWeb";
                if (frameDistHome < 1.5f)
                {
                    state = AIState.GuardWeb;
                    currentSpeed = 0f;
                    return NodeState.SUCCESS;
                }
                MoveToward(homePos, walkSpeed * 1.2f, frameDt);
                return NodeState.RUNNING;
            })
        );

        var biteSeq = new BTSequence(
            new BTCondition(() => frameCanTarget && frameDistPlayer <= attackRange * 1.15f),
            new BTAction(() =>
            {
                state = AIState.Attack;
                currentActiveBranch = "VenomBiteAttack";
                FaceTarget(playerTr.position, frameDt * 10f);
                currentSpeed = 0f;
                if (attackTimer <= 0f) PerformBite();
                return NodeState.RUNNING;
            })
        );

        var chaseSeq = new BTSequence(
            new BTCondition(() => frameCanTarget && (enragedByWeb || state == AIState.Chase || frameDistPlayer < 4.2f)),
            new BTAction(() =>
            {
                if (state != AIState.Chase && state != AIState.Attack) PlayHiss(0.55f);
                state = AIState.Chase;
                currentActiveBranch = enragedByWeb ? "WebRevengeChase" : "ChaseIntruder";
                MoveToward(playerTr.position, enragedByWeb ? chaseSpeed * 1.15f : chaseSpeed, frameDt);
                return NodeState.RUNNING;
            })
        );

        var guardAct = new BTAction(() =>
        {
            state = AIState.GuardWeb;
            currentActiveBranch = "GuardWeb";
            currentSpeed = 0f;
            return NodeState.RUNNING;
        });

        rootBT = new BTSelector(returnSeq, biteSeq, chaseSeq, guardAct);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (state == AIState.Dead)
        {
            deathTimer += dt;
            if (modelRoot != null)
            {
                float t = Mathf.Clamp01(deathTimer / 0.45f);
                modelRoot.localRotation = Quaternion.Euler(0f, 0f, t * 180f);
                modelRoot.localPosition = Vector3.up * (t * 0.25f);
            }
            if (deathTimer >= 2.0f) Destroy(gameObject);
            return;
        }

        if (attackTimer > 0f) attackTimer -= dt;
        if (hitFlashTimer > 0f)
        {
            hitFlashTimer -= dt;
            if (hitFlashTimer <= 0f) ApplyHitFlash(false);
        }

        EnsurePlayer();
        frameDt = dt;
        frameCanTarget = !ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode && playerTr != null && (playerHealth == null || playerHealth.Current > 0f);
        frameDistPlayer = frameCanTarget ? Vector3.Distance(transform.position, playerTr.position) : 999f;
        frameDistHome = Vector3.Distance(transform.position, homePos);

        if (rootBT == null) BuildBehaviourTree();
        rootBT.Evaluate();

        SnapToGround();
        UpdateScuttleAnimation(dt);
        UpdateHealthBar();
    }

    private readonly EldaraSmartMobSteering.SteeringState smartSteer = new EldaraSmartMobSteering.SteeringState();

    private void MoveToward(Vector3 target, float speed, float dt)
    {
        Vector3 dir = target - transform.position;
        dir.y = 0f;
        float d = dir.magnitude;
        if (d < 0.05f) { currentSpeed = 0f; return; }
        dir /= d;
        Vector3 actualDir = EldaraSmartMobSteering.StepGround2D(transform, smartSteer, dir, speed, dt, 0.72f, 0.75f, playerTr);
        FaceTarget(transform.position + (actualDir.sqrMagnitude > 0.001f ? actualDir : dir), dt * 9f);
        currentSpeed = speed;
    }

    private void FaceTarget(Vector3 target, float spd)
    {
        Vector3 dir = target - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), Mathf.Clamp01(spd));
    }

    private void SnapToGround()
    {
        Vector3 p = transform.position;
        Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(p.x, p.z, out float gy, out _);
        p.y = Mathf.Lerp(p.y, Mathf.Max(0.15f, gy), 0.35f);
        transform.position = p;
    }

    private void PerformBite()
    {
        attackTimer = attackCooldown;
        if (playerTr != null && playerHealth != null && !ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode)
        {
            if (Vector3.Distance(transform.position, playerTr.position) <= attackRange * 1.3f)
                GoblinWildAI.ApplyDamageToPlayer(playerHealth, playerTr.position + Vector3.up * 0.9f, attackDamage, isPoison: true);
        }
        PlayHiss(0.65f);
    }

    public void TakeDamage(float amount)
    {
        if (state == AIState.Dead || amount <= 0f) return;

        currentHealth -= amount;
        hitFlashTimer = 0.14f;
        ApplyHitFlash(true);
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.55f,
            new Color(0.85f, 0.18f, 0.28f), new Color(0.20f, 0.72f, 0.30f), 10, 2.6f, 0.08f, 0.45f);

        if (!ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode && playerTr != null)
            state = AIState.Chase;

        if (currentHealth <= 0f) Die();
    }

    private void Die()
    {
        state = AIState.Dead;
        currentHealth = 0f;
        deathTimer = 0f;
        if (bodyCol != null) bodyCol.enabled = false;
        if (hpBarRoot != null) hpBarRoot.gameObject.SetActive(false);

        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.5f,
            new Color(0.75f, 0.18f, 0.85f), new Color(0.22f, 0.90f, 0.40f), 18, 3.2f, 0.09f, 0.6f);

        if (Inventory.Instance != null)
        {
            Inventory.Instance.Add("cobweb", Random.Range(1, 3), showToast: false);
            Inventory.Instance.Add("spider_eye", 1, showToast: false);
            HotbarHUD.AddExperience(35f);
            InventoryUI.ShowToast("<color=#FF8AA0>Laba-Laba Rawa dikalahkan!</color> (+1 Mata Laba-Laba, +Jaring, +35 XP)");
        }
    }

    private void EnsurePlayer()
    {
        if (playerTr != null && playerHealth != null) return;
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            playerTr = pc.transform;
            playerHealth = pc.GetComponent<Health>();
        }
    }

    private void UpdateScuttleAnimation(float dt)
    {
        if (legPivots == null) return;
        float ratio = Mathf.Clamp01(currentSpeed / Mathf.Max(0.1f, chaseSpeed));
        scuttlePhase += dt * (2.5f + ratio * 16f);
        for (int i = 0; i < legPivots.Length; i++)
        {
            if (legPivots[i] == null) continue;
            float side = (i % 2 == 0) ? -1f : 1f;
            float phase = scuttlePhase + (i / 2) * 1.2f + (side > 0f ? Mathf.PI : 0f);
            float lift = Mathf.Sin(phase) * (14f * ratio + 2.5f);
            float sweep = Mathf.Cos(phase) * (16f * ratio);
            float baseYaw = ((i / 2) - 1.5f) * 24f * side;
            legPivots[i].localRotation = Quaternion.Euler(0f, baseYaw + sweep, side * (22f + lift));
        }
    }

    private void ApplyHitFlash(bool flash)
    {
        if (bodyRenderers == null || baseColors == null) return;
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            var r = bodyRenderers[i];
            if (r == null || r.name.Contains("Eye") || r.name.Contains("HpBar")) continue;
            var mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            Color c = flash ? new Color(1.0f, 0.55f, 0.65f) : baseColors[i];
            mpb.SetColor("_BaseColor", c);
            mpb.SetColor("_Color", c);
            r.SetPropertyBlock(mpb);
        }
    }

    private void BuildOrganicSpider()
    {
        EnsureMaterials();

        modelRoot = new GameObject("Spider_Model").transform;
        modelRoot.SetParent(transform, false);
        modelRoot.localPosition = new Vector3(0f, 0.42f, 0f);

        // Abdomen bulat besar belang ungu-gelap + Cephalothorax (dada/kepala)
        Part(modelRoot, "Abdomen", PrimitiveType.Sphere, new Vector3(0f, 0.14f, -0.52f), new Vector3(0.84f, 0.68f, 0.96f), Quaternion.Euler(-8f, 0f, 0f), matAbdomenStripe);
        Part(modelRoot, "Thorax",  PrimitiveType.Sphere, new Vector3(0f, 0.04f,  0.18f), new Vector3(0.56f, 0.44f, 0.62f), Quaternion.identity, matBodyDark);

        // 8 Mata Merah Menyala + 2 Taring Berbisa
        Vector3[] eyes =
        {
            new Vector3(-0.10f, 0.12f, 0.46f), new Vector3( 0.10f, 0.12f, 0.46f),
            new Vector3(-0.20f, 0.09f, 0.40f), new Vector3( 0.20f, 0.09f, 0.40f),
            new Vector3(-0.07f, 0.19f, 0.43f), new Vector3( 0.07f, 0.19f, 0.43f),
            new Vector3(-0.17f, 0.17f, 0.37f), new Vector3( 0.17f, 0.17f, 0.37f)
        };
        for (int e = 0; e < eyes.Length; e++)
            Part(modelRoot, "Eye_" + e, PrimitiveType.Sphere, eyes[e], Vector3.one * (e < 2 ? 0.085f : 0.058f), Quaternion.identity, matEyeRed);

        Part(modelRoot, "Fang_L", PrimitiveType.Capsule, new Vector3(-0.10f, -0.08f, 0.48f), new Vector3(0.06f, 0.14f, 0.06f), Quaternion.Euler(28f, 0f, 12f), matFangVenom);
        Part(modelRoot, "Fang_R", PrimitiveType.Capsule, new Vector3( 0.10f, -0.08f, 0.48f), new Vector3(0.06f, 0.14f, 0.06f), Quaternion.Euler(28f, 0f, -12f), matFangVenom);

        // 8 Kaki Laba-Laba Artikulasi (4 pasang kiri-kanan)
        legPivots = new Transform[8];
        for (int i = 0; i < 8; i++)
        {
            float side = (i % 2 == 0) ? -1f : 1f;
            int pair = i / 2;
            float zOff = 0.28f - pair * 0.18f;
            var piv = new GameObject($"LegPivot_{i}").transform;
            piv.SetParent(modelRoot, false);
            piv.localPosition = new Vector3(side * 0.24f, 0.02f, zOff);
            legPivots[i] = piv;

            Part(piv, "Femur", PrimitiveType.Capsule, new Vector3(side * 0.34f, 0.14f, 0f), new Vector3(0.085f, 0.38f, 0.085f), Quaternion.Euler(0f, 0f, side * 62f), matBodyDark);
            Part(piv, "Tibia", PrimitiveType.Capsule, new Vector3(side * 0.72f, -0.14f, 0f), new Vector3(0.065f, 0.44f, 0.065f), Quaternion.Euler(0f, 0f, side * -18f), matBodyDark);
        }

        bodyCol = gameObject.AddComponent<SphereCollider>();
        bodyCol.center = new Vector3(0f, 0.50f, -0.10f);
        bodyCol.radius = 0.72f;

        bodyRenderers = modelRoot.GetComponentsInChildren<Renderer>(true);
        baseColors = new Color[bodyRenderers.Length];
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            var m = bodyRenderers[i].sharedMaterial;
            baseColors[i] = (m != null && m.HasProperty("_BaseColor")) ? m.GetColor("_BaseColor") : Color.white;
        }

        BuildHpBar();
    }

    private void BuildHpBar()
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        if (unlit == null) return;

        hpBarRoot = new GameObject("HpBarRoot").transform;
        hpBarRoot.SetParent(transform, false);
        hpBarRoot.localPosition = new Vector3(0f, 1.35f, 0f);

        var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
        bg.name = "HpBarBg";
        bg.transform.SetParent(hpBarRoot, false);
        bg.transform.localScale = new Vector3(1.05f, 0.12f, 1f);
        Destroy(bg.GetComponent<Collider>());
        var bgM = new Material(unlit); bgM.color = new Color(0.08f, 0.05f, 0.08f, 0.85f);
        if (bgM.HasProperty("_BaseColor")) bgM.SetColor("_BaseColor", bgM.color);
        bg.GetComponent<Renderer>().sharedMaterial = bgM;

        var fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
        fill.name = "HpBarFill";
        fill.transform.SetParent(hpBarRoot, false);
        fill.transform.localPosition = new Vector3(0f, 0f, -0.01f);
        fill.transform.localScale = new Vector3(0.98f, 0.08f, 1f);
        Destroy(fill.GetComponent<Collider>());
        var fM = new Material(unlit); fM.color = new Color(0.92f, 0.22f, 0.34f);
        if (fM.HasProperty("_BaseColor")) fM.SetColor("_BaseColor", fM.color);
        fill.GetComponent<Renderer>().sharedMaterial = fM;
        hpBarFill = fill.transform;
        hpBarRoot.gameObject.SetActive(false);
    }

    private void UpdateHealthBar()
    {
        if (hpBarRoot == null || hpBarFill == null) return;
        bool show = state != AIState.Dead && currentHealth < maxHealth - 0.5f;
        if (hpBarRoot.gameObject.activeSelf != show) hpBarRoot.gameObject.SetActive(show);
        if (!show) return;
        var cam = Camera.main;
        if (cam != null) hpBarRoot.rotation = cam.transform.rotation;
        float ratio = Mathf.Clamp01(currentHealth / Mathf.Max(1f, maxHealth));
        hpBarFill.localScale = new Vector3(0.98f * ratio, 0.08f, 1f);
        hpBarFill.localPosition = new Vector3(-0.49f * (1f - ratio), 0f, -0.01f);
    }

    private static void Part(Transform parent, string name, PrimitiveType type, Vector3 lp, Vector3 ls, Quaternion lr, Material mat)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localRotation = lr;
        g.transform.localScale = ls;
        Destroy(g.GetComponent<Collider>());
        g.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private static void EnsureMaterials()
    {
        if (matBodyDark != null) return;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        matBodyDark      = MakeMat(lit, "M_Spider_Dark",   new Color(0.11f, 0.09f, 0.13f), 0.35f);
        matAbdomenStripe = MakeMat(lit, "M_Spider_Abdom",  new Color(0.22f, 0.12f, 0.26f), 0.30f);
        matEyeRed        = MakeMat(lit, "M_Spider_Eye",    new Color(0.98f, 0.16f, 0.22f), 0.90f, new Color(0.98f, 0.14f, 0.20f) * 3.2f);
        matFangVenom     = MakeMat(lit, "M_Spider_Fang",   new Color(0.24f, 0.95f, 0.42f), 0.80f, new Color(0.18f, 0.85f, 0.34f) * 1.8f);
    }

    private static Material MakeMat(Shader sh, string name, Color col, float smooth, Color? emis = null)
    {
        var m = new Material(sh) { name = name };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        m.color = col;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (emis.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emis.Value);
        }
        return m;
    }

    private void PlayHiss(float vol)
    {
        if (hissClip == null)
        {
            int sr = 16000, n = (int)(sr * 0.28f);
            var d = new float[n];
            var rng = new System.Random(1337);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                d[i] = noise * Mathf.Exp(-t * 7f) * 0.35f;
            }
            hissClip = AudioClip.Create("GoblinSpiderHiss", n, 1, sr, false);
            hissClip.SetData(d, 0);
        }
        AudioSource.PlayClipAtPoint(hissClip, transform.position + Vector3.up * 0.6f, vol);
    }
}

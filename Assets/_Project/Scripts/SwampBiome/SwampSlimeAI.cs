using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Eldara.AI.BehaviourTree;

/// <summary>
/// Mob Jahat Slime Hijau HD Organik (Non-Kotak) khusus Bioma Rawa (SwampBiome):
/// - Model 3D organik kubah jeli transparan mengkilap (SmoothDomeMesh), inti nukleus hijau gelap melayang di dalam,
///   gelembung udara internal, &amp; wajah mata/mulut menggemaskan di balik lapisan jeli.
/// - Animasi lompat elastis (squash &amp; stretch) yang memantul alami + percikan jeli saat mendarat.
/// - Mekanik Membelah Diri ala Minecraft: Slime Besar -> 2 Slime Sedang -> 2 Slime Kecil!
/// - Menggunakan Behaviour Tree (Eldara.AI.BehaviourTree), HostileMobBase, &amp; IDamageable.
/// </summary>
public class SwampSlimeAI : HostileMobBase, IDamageable
{
    [Range(0, 2)] public int sizeTier = 2; // 2 = Besar, 1 = Sedang, 0 = Kecil
    public float maxHealth = 54f;
    public float attackDamage = 10f;
    public float hopCooldown = 1.45f;

    [Header("Status Behaviour Tree (Debug)")]
    [SerializeField] private string currentActiveBranch = "WanderHop";

    private enum AIState { Idle, Hopping, Dead }
    private AIState state = AIState.Idle;
    public override bool IsMobDead => state == AIState.Dead;

    private BTNode rootBT;
    private SwampBiomeGenerator swampGen;
    private Transform playerTr;
    private Health playerHealth;
    private SphereCollider bodyCol;
    private Transform visualRoot, innerCore, hpBarRoot, hpBarFill;

    private float currentHealth, hopTimer, attackCooldownTimer, deathTimer;
    private bool isAirborne;
    private Vector3 hopVelocity;
    private float baseScale = 1f;
    private float squashVel, currentSquash = 1f;
    private float frameDt, frameDist;
    private bool frameCanTarget;

    private static Mesh meshOuterDome, meshInnerCore;
    private static Material matOuterJelly, matInnerCore, matEyeDark, matBubble;

    public static SwampSlimeAI Spawn(int tier, Vector3 worldPos, SwampBiomeGenerator gen, Transform parent = null)
    {
        tier = Mathf.Clamp(tier, 0, 2);
        string label = tier == 2 ? "Swamp_SlimeLarge_HD" : (tier == 1 ? "Swamp_SlimeMedium_HD" : "Swamp_SlimeSmall_HD");
        var go = new GameObject(label);
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.position = worldPos;
        go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        var ai = go.AddComponent<SwampSlimeAI>();
        ai.sizeTier = tier;
        ai.swampGen = gen;
        ai.Init();
        return ai;
    }

    private void Init()
    {
        baseScale    = sizeTier == 2 ? 1.48f : (sizeTier == 1 ? 0.94f : 0.54f);
        maxHealth    = sizeTier == 2 ? 56f   : (sizeTier == 1 ? 28f   : 14f);
        attackDamage = sizeTier == 2 ? 10f   : (sizeTier == 1 ? 6f    : 3f);
        hopCooldown  = sizeTier == 2 ? 1.55f : (sizeTier == 1 ? 1.25f : 0.95f);
        currentHealth = maxHealth;
        hopTimer = Random.Range(0.4f, hopCooldown);

        bodyCol = gameObject.AddComponent<SphereCollider>();
        bodyCol.center = new Vector3(0f, 0.55f * baseScale, 0f);
        bodyCol.radius = 0.62f * baseScale;

        BuildOrganicSlimeVisual();
        BuildHpBar();
        BuildBehaviourTree();
    }

    private void BuildBehaviourTree()
    {
        rootBT = new BTSelector(
            // 1. Serang sentuh jika sangat dekat pemain
            new BTSequence(
                new BTCondition(() => frameCanTarget && frameDist <= 1.25f * baseScale + 0.65f && attackCooldownTimer <= 0f),
                new BTAction(() =>
                {
                    currentActiveBranch = "SlimeBodySlam";
                    attackCooldownTimer = 1.15f;
                    GoblinWildAI.ApplyDamageToPlayer(playerHealth, playerTr.position + Vector3.up * 0.8f, attackDamage, isPoison: false);
                    EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * (0.5f * baseScale),
                        new Color(0.32f, 0.96f, 0.28f), new Color(0.62f, 1.00f, 0.45f), 10, 2.8f, 0.08f, 0.4f);
                    return NodeState.SUCCESS;
                })),

            // 2. Melompat mengejar pemain di dalam radius deteksi
            new BTSequence(
                new BTCondition(() => frameCanTarget && frameDist <= 26f),
                new BTAction(() =>
                {
                    currentActiveBranch = "ChaseHop";
                    if (!isAirborne)
                    {
                        FacePoint(playerTr.position, frameDt * 7f);
                        if (hopTimer <= 0f)
                        {
                            Vector3 dir = playerTr.position - transform.position; dir.y = 0f;
                            if (dir.sqrMagnitude > 0.01f) dir.Normalize();
                            LaunchHop(dir, isChasing: true);
                        }
                    }
                    return NodeState.RUNNING;
                })),

            // 3. Melompat santai menjelajah rawa
            new BTAction(() =>
            {
                currentActiveBranch = "WanderHop";
                if (!isAirborne && hopTimer <= 0f)
                {
                    float a = Random.Range(0f, Mathf.PI * 2f);
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    transform.rotation = Quaternion.LookRotation(dir);
                    LaunchHop(dir, isChasing: false);
                }
                return NodeState.RUNNING;
            })
        );
    }

    private void LaunchHop(Vector3 dir, bool isChasing)
    {
        isAirborne = true;
        state = AIState.Hopping;
        hopTimer = hopCooldown * Random.Range(0.82f, 1.18f);
        float horizSpd = (isChasing ? 5.2f : 3.2f) * (sizeTier == 0 ? 1.15f : 1f);
        float jumpUp = (isChasing ? 5.8f : 4.6f) * (sizeTier == 2 ? 1.08f : 0.96f);
        hopVelocity = dir * horizSpd + Vector3.up * jumpUp;
        currentSquash = 1.32f; // stretch vertikal saat meluncur naik
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (state == AIState.Dead)
        {
            deathTimer += dt;
            if (visualRoot != null)
            {
                float t = Mathf.Clamp01(deathTimer / 0.25f);
                visualRoot.localScale = new Vector3(baseScale * (1f + t * 0.5f), baseScale * (1f - t * 0.9f), baseScale * (1f + t * 0.5f));
            }
            if (deathTimer >= 0.26f) Destroy(gameObject);
            return;
        }

        if (attackCooldownTimer > 0f) attackCooldownTimer -= dt;
        if (!isAirborne && hopTimer > 0f) hopTimer -= dt;

        if (playerTr == null || playerHealth == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) { playerTr = pc.transform; playerHealth = pc.GetComponent<Health>(); }
        }

        frameDt = dt;
        frameCanTarget = !ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode && playerTr != null && (playerHealth == null || playerHealth.Current > 0f);
        frameDist = playerTr != null ? Vector3.Distance(transform.position, playerTr.position) : 999f;

        if (rootBT == null) BuildBehaviourTree();
        rootBT.Evaluate();

        UpdatePhysicsHop(dt);
        UpdateJellySquashAnim(dt);
        UpdateHpBar();
    }

    private void UpdatePhysicsHop(float dt)
    {
        float groundY = SampleSwampGroundY(transform.position.x, transform.position.z);

        if (isAirborne)
        {
            hopVelocity.y -= 15.5f * dt;
            Vector3 next = transform.position + hopVelocity * dt;

            // Cek jika menabrak tembok/pohon secara horizontal agar tidak tembus atau bergetar
            Vector3 flatStep = new Vector3(hopVelocity.x, 0f, hopVelocity.z);
            if (flatStep.sqrMagnitude > 0.01f &&
                Physics.SphereCast(transform.position + Vector3.up * (0.5f * baseScale), 0.42f * baseScale, flatStep.normalized,
                    out RaycastHit hit, flatStep.magnitude * dt + 0.35f, ~0, QueryTriggerInteraction.Ignore) &&
                hit.collider != bodyCol && !hit.transform.IsChildOf(transform))
            {
                next.x = transform.position.x;
                next.z = transform.position.z;
                hopVelocity.x *= -0.35f;
                hopVelocity.z *= -0.35f;
            }

            float nextGround = SampleSwampGroundY(next.x, next.z);
            if (next.y <= nextGround && hopVelocity.y <= 0f)
            {
                next.y = nextGround;
                isAirborne = false;
                state = AIState.Idle;
                hopVelocity = Vector3.zero;
                currentSquash = 0.62f; // memipih kenyal saat mendarat!
                EldaraGameplayFx.SpawnBurst(next + Vector3.up * 0.1f,
                    new Color(0.30f, 0.94f, 0.28f), new Color(0.55f, 1.00f, 0.42f), 5, 1.8f, 0.06f, 0.3f);
            }
            transform.position = next;
        }
        else
        {
            Vector3 p = transform.position;
            p.y = Mathf.Lerp(p.y, groundY, Mathf.Clamp01(dt * 12f));
            transform.position = p;
        }
    }

    private void UpdateJellySquashAnim(float dt)
    {
        if (visualRoot == null) return;

        // Wind-up memipih sesaat sebelum melompat
        float targetSquash = 1f;
        if (isAirborne)
            targetSquash = hopVelocity.y > 0f ? 1.24f : 0.94f;
        else if (hopTimer < 0.25f)
            targetSquash = Mathf.Lerp(0.70f, 1.0f, hopTimer / 0.25f);
        else
            targetSquash = 1f + Mathf.Sin(Time.time * 3.8f + (transform.position.x + transform.position.z) * 0.5f) * 0.055f;

        currentSquash = Mathf.SmoothDamp(currentSquash, targetSquash, ref squashVel, 0.08f, 20f, dt);
        float invXZ = 1f / Mathf.Sqrt(Mathf.Max(0.45f, currentSquash));
        visualRoot.localScale = new Vector3(baseScale * invXZ, baseScale * currentSquash, baseScale * invXZ);

        if (innerCore != null)
        {
            float bob = Mathf.Sin(Time.time * 4.5f) * 0.04f;
            innerCore.localPosition = new Vector3(0f, 0.48f + bob, 0f);
        }
    }

    private void FacePoint(Vector3 target, float spd)
    {
        Vector3 d = target - transform.position; d.y = 0f;
        if (d.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d.normalized), Mathf.Clamp01(spd));
    }

    private float SampleSwampGroundY(float x, float z)
    {
        if (swampGen != null) return Mathf.Max(0.05f, swampGen.Height(x, z));
        return 0.15f;
    }

    public void TakeDamage(float amount)
    {
        if (state == AIState.Dead || amount <= 0f) return;
        currentHealth -= amount;
        currentSquash = 0.65f;
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * (0.5f * baseScale),
            new Color(0.32f, 0.96f, 0.30f), new Color(0.68f, 1.00f, 0.48f), 12, 3.2f, 0.08f, 0.45f);
        if (currentHealth <= 0f) Die();
    }

    private void Die()
    {
        state = AIState.Dead;
        if (bodyCol != null) bodyCol.enabled = false;
        if (hpBarRoot != null) hpBarRoot.gameObject.SetActive(false);

        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * (0.5f * baseScale),
            new Color(0.30f, 0.98f, 0.28f), new Color(0.72f, 1.00f, 0.50f), 20 + sizeTier * 8, 4.0f, 0.09f, 0.65f);

        // Mekanik Membelah Diri ala Minecraft Slime!
        if (sizeTier > 0)
        {
            for (int i = 0; i < 2; i++)
            {
                Vector3 off = new Vector3((i == 0 ? -0.7f : 0.7f) * baseScale, 0.25f, Random.Range(-0.5f, 0.5f));
                var child = Spawn(sizeTier - 1, transform.position + off, swampGen, transform.parent);
                child.LaunchHop((off.normalized + Vector3.up * 0.4f).normalized, isChasing: true);
            }
        }
        else
        {
            if (Inventory.Instance != null)
                Inventory.Instance.Add("rare_herb", 1, showToast: false);
            HotbarHUD.AddExperience(22f);
        }
    }

    private void BuildOrganicSlimeVisual()
    {
        EnsureSlimeAssets();

        visualRoot = new GameObject("SlimeJelly_OrganicHD").transform;
        visualRoot.SetParent(transform, false);
        visualRoot.localScale = Vector3.one * baseScale;

        // 1. Inti nukleus hijau gelap melayang di dalam jeli
        var coreGo = new GameObject("InnerNucleus");
        coreGo.transform.SetParent(visualRoot, false);
        coreGo.transform.localPosition = new Vector3(0f, 0.48f, 0f);
        coreGo.AddComponent<MeshFilter>().sharedMesh = meshInnerCore;
        coreGo.AddComponent<MeshRenderer>().sharedMaterial = matInnerCore;
        innerCore = coreGo.transform;

        // 2. 4 Gelembung udara mengkilap melayang di dalam jeli
        Vector3[] bubbles =
        {
            new Vector3(-0.24f, 0.68f, -0.14f),
            new Vector3( 0.26f, 0.36f, -0.18f),
            new Vector3( 0.14f, 0.78f,  0.12f),
            new Vector3(-0.18f, 0.30f,  0.18f),
        };
        for (int i = 0; i < bubbles.Length; i++)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            b.name = $"Bubble_{i}";
            b.transform.SetParent(visualRoot, false);
            b.transform.localPosition = bubbles[i];
            b.transform.localScale = Vector3.one * (0.09f + (i % 2) * 0.04f);
            Destroy(b.GetComponent<Collider>());
            b.GetComponent<Renderer>().sharedMaterial = matBubble;
        }

        // 3. Wajah Slime (2 mata bulat gelap mengkilap + mulut mungil di balik permukaan depan jeli)
        Part(visualRoot, "Eye_L", PrimitiveType.Sphere, new Vector3(-0.21f, 0.56f, 0.44f), new Vector3(0.15f, 0.17f, 0.10f), matEyeDark);
        Part(visualRoot, "Eye_R", PrimitiveType.Sphere, new Vector3( 0.21f, 0.56f, 0.44f), new Vector3(0.15f, 0.17f, 0.10f), matEyeDark);
        Part(visualRoot, "Mouth", PrimitiveType.Sphere, new Vector3( 0.04f, 0.35f, 0.46f), new Vector3(0.10f, 0.08f, 0.08f), matEyeDark);

        // 4. Lapisan luar kubah jeli hijau transparan mengkilap (NON-KOTAK!)
        var outerGo = new GameObject("OuterJellyShell");
        outerGo.transform.SetParent(visualRoot, false);
        outerGo.AddComponent<MeshFilter>().sharedMesh = meshOuterDome;
        var mr = outerGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = matOuterJelly;
        mr.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static void EnsureSlimeAssets()
    {
        if (meshOuterDome == null)
        {
            meshOuterDome = BuildOrganicSlimeDome(24, 16, 0.66f, 1.02f, 0.04f);
            meshInnerCore = BuildOrganicSlimeDome(18, 12, 0.38f, 0.56f, 0.12f);
        }
        if (matOuterJelly != null) return;

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (lit == null) return;

        // Material Jeli Transparan Mengkilap (Emerald-Lime)
        matOuterJelly = new Material(lit) { name = "M_SwampSlime_OuterJelly" };
        Color jc = new Color(0.26f, 0.88f, 0.24f, 0.56f);
        if (matOuterJelly.HasProperty("_BaseColor")) matOuterJelly.SetColor("_BaseColor", jc);
        matOuterJelly.color = jc;
        if (matOuterJelly.HasProperty("_Smoothness")) matOuterJelly.SetFloat("_Smoothness", 0.94f);
        if (matOuterJelly.HasProperty("_Surface")) matOuterJelly.SetFloat("_Surface", 1f);
        if (matOuterJelly.HasProperty("_Mode")) matOuterJelly.SetFloat("_Mode", 3f);
        matOuterJelly.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        matOuterJelly.SetOverrideTag("RenderType", "Transparent");
        matOuterJelly.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        matOuterJelly.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        matOuterJelly.SetInt("_ZWrite", 0);
        matOuterJelly.renderQueue = 3000;
        matOuterJelly.EnableKeyword("_EMISSION");
        if (matOuterJelly.HasProperty("_EmissionColor")) matOuterJelly.SetColor("_EmissionColor", new Color(0.12f, 0.45f, 0.10f));

        matInnerCore = MakeOpaqueMat(lit, "M_SwampSlime_Core", new Color(0.14f, 0.56f, 0.14f), 0.78f, new Color(0.08f, 0.34f, 0.08f));
        matEyeDark   = MakeOpaqueMat(lit, "M_SwampSlime_Eye",  new Color(0.04f, 0.12f, 0.04f), 0.92f, null);
        matBubble    = MakeOpaqueMat(lit, "M_SwampSlime_Bubble", new Color(0.76f, 1.00f, 0.72f), 0.96f, new Color(0.32f, 0.75f, 0.28f));
    }

    /// <summary>Membangun kubah tetesan jeli organik mulus dengan alas rata empuk (0% kotak-kotak!).</summary>
    private static Mesh BuildOrganicSlimeDome(int lon, int lat, float radiusXZ, float height, float wobble)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        for (int y = 0; y <= lat; y++)
        {
            float v = y / (float)lat; // 0 = atas, 1 = alas bawah
            float phi = v * Mathf.PI;
            float sinP = Mathf.Sin(phi);
            float cosP = Mathf.Cos(phi);

            // Bentuk tetesan empuk: sedikit melebar di bagian bawah (gravitasi jeli), membulat halus di puncak
            float belly = Mathf.Lerp(0.86f, 1.14f, Mathf.SmoothStep(0.15f, 0.85f, v));
            float py = (cosP * 0.5f + 0.5f) * height;
            if (v > 0.85f) py *= Mathf.Lerp(1f, 0.15f, (v - 0.85f) / 0.15f); // alas rata menapak tanah

            for (int x = 0; x <= lon; x++)
            {
                float u = x / (float)lon;
                float theta = u * Mathf.PI * 2f;
                float n = 1f + wobble * Mathf.Sin(theta * 3f + v * 5f);
                float r = radiusXZ * sinP * belly * n;
                verts.Add(new Vector3(Mathf.Cos(theta) * r, py, Mathf.Sin(theta) * r));
                uvs.Add(new Vector2(u, v));
            }
        }

        int row = lon + 1;
        for (int y = 0; y < lat; y++)
            for (int x = 0; x < lon; x++)
            {
                int i = y * row + x;
                tris.Add(i); tris.Add(i + 1); tris.Add(i + row);
                tris.Add(i + 1); tris.Add(i + row + 1); tris.Add(i + row);
            }

        var m = new Mesh { name = "OrganicSlimeDome" };
        m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private void BuildHpBar()
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        if (unlit == null) return;
        hpBarRoot = new GameObject("HpBarRoot").transform;
        hpBarRoot.SetParent(transform, false);
        hpBarRoot.localPosition = new Vector3(0f, 1.45f * baseScale, 0f);

        var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
        bg.transform.SetParent(hpBarRoot, false);
        bg.transform.localScale = new Vector3(0.95f, 0.11f, 1f);
        Destroy(bg.GetComponent<Collider>());
        var bgM = new Material(unlit); bgM.color = new Color(0.05f, 0.10f, 0.05f, 0.86f);
        if (bgM.HasProperty("_BaseColor")) bgM.SetColor("_BaseColor", bgM.color);
        bg.GetComponent<Renderer>().sharedMaterial = bgM;

        var fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
        fill.transform.SetParent(hpBarRoot, false);
        fill.transform.localPosition = new Vector3(0f, 0f, -0.01f);
        fill.transform.localScale = new Vector3(0.88f, 0.075f, 1f);
        Destroy(fill.GetComponent<Collider>());
        var fM = new Material(unlit); fM.color = new Color(0.32f, 0.96f, 0.30f);
        if (fM.HasProperty("_BaseColor")) fM.SetColor("_BaseColor", fM.color);
        fill.GetComponent<Renderer>().sharedMaterial = fM;
        hpBarFill = fill.transform;
        hpBarRoot.gameObject.SetActive(false);
    }

    private void UpdateHpBar()
    {
        if (hpBarRoot == null || hpBarFill == null) return;
        bool show = state != AIState.Dead && currentHealth < maxHealth - 0.5f;
        if (hpBarRoot.gameObject.activeSelf != show) hpBarRoot.gameObject.SetActive(show);
        if (!show) return;
        var cam = Camera.main;
        if (cam != null) hpBarRoot.rotation = cam.transform.rotation;
        float r = Mathf.Clamp01(currentHealth / Mathf.Max(1f, maxHealth));
        hpBarFill.localScale = new Vector3(0.88f * r, 0.075f, 1f);
        hpBarFill.localPosition = new Vector3(-0.44f * (1f - r), 0f, -0.01f);
    }

    private static void Part(Transform p, string n, PrimitiveType t, Vector3 lp, Vector3 ls, Material m)
    {
        var g = GameObject.CreatePrimitive(t); g.name = n; g.transform.SetParent(p, false);
        g.transform.localPosition = lp; g.transform.localScale = ls;
        Destroy(g.GetComponent<Collider>()); g.GetComponent<Renderer>().sharedMaterial = m;
    }

    private static Material MakeOpaqueMat(Shader sh, string n, Color c, float sm, Color? em)
    {
        var m = new Material(sh) { name = n };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); m.color = c;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", sm);
        if (em.HasValue) { m.EnableKeyword("_EMISSION"); if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", em.Value); }
        return m;
    }
}

/// <summary>Spawner otomatis Slime Hijau HD di seluruh peta SwampBiome.</summary>
public class SwampSlimeSpawner : MonoBehaviour
{
    public const string RootName = "--- SWAMP SLIME SPAWNER HD ---";
    private static SwampSlimeSpawner instance;

    private SwampBiomeGenerator swampGen;
    private PlayerController cachedPlayer;
    private readonly List<SwampSlimeAI> activeSlimes = new List<SwampSlimeAI>(16);
    private float timer = 1.5f;
    private const int MaxSlimes = 12;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureInSwampScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureInSwampScene();

    private static void EnsureInSwampScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.name.Contains("SwampBiome")) return;
        if (instance != null || GameObject.Find(RootName) != null) return;

        var go = new GameObject(RootName);
        instance = go.AddComponent<SwampSlimeSpawner>();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = 3.8f;

        if (swampGen == null) swampGen = FindFirstObjectByType<SwampBiomeGenerator>();
        if (cachedPlayer == null) cachedPlayer = FindFirstObjectByType<PlayerController>();
        if (cachedPlayer == null) return;

        Vector3 pPos = cachedPlayer.transform.position;
        for (int i = activeSlimes.Count - 1; i >= 0; i--)
        {
            var s = activeSlimes[i];
            if (s == null || s.IsMobDead) { activeSlimes.RemoveAt(i); continue; }
            if ((s.transform.position - pPos).sqrMagnitude > 110f * 110f)
            {
                Destroy(s.gameObject);
                activeSlimes.RemoveAt(i);
            }
        }

        if (activeSlimes.Count >= MaxSlimes) return;

        float halfLimit = swampGen != null ? swampGen.worldSize * 0.45f : 205f;
        int toSpawn = Mathf.Min(3, MaxSlimes - activeSlimes.Count);
        for (int k = 0; k < toSpawn; k++)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(18f, 52f);
                float wx = pPos.x + Mathf.Cos(ang) * dist;
                float wz = pPos.z + Mathf.Sin(ang) * dist;
                if (Mathf.Abs(wx) > halfLimit || Mathf.Abs(wz) > halfLimit) continue;
                if (Vector2.Distance(new Vector2(wx, wz), new Vector2(-2f, 9f)) < 16f) continue;

                float wy = swampGen != null ? swampGen.Height(wx, wz) : 0.2f;
                if (wy < 0.05f) continue;

                float roll = Random.value;
                int tier = roll < 0.35f ? 2 : (roll < 0.75f ? 1 : 0);
                var slime = SwampSlimeAI.Spawn(tier, new Vector3(wx, wy, wz), swampGen, transform);
                activeSlimes.Add(slime);
                break;
            }
        }
    }
}

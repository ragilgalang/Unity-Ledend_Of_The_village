using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Relic Goblin HD yang melayang &amp; berkeliaran secara mistis di area Desa / Benteng Goblin (Bioma Goblin):
/// - Melayang mengikuti kontur medan di sekitar Benteng Goblin (-360, -605) dalam radius ~55m,
///   berhenti sejenak di tiap titik agar pemain bisa mengejar dan mengambilnya dengan tombol [E].
/// - Dilengkapi kristal oktahedron merah-ungu bercahaya, 4 shard mengorbit, 2 cincin rune emas-ungu,
///   dan sorot cahaya vertikal agar mudah terlihat dari kejauhan di Bioma Goblin.
/// - Memberikan +1 Relic Goblin ("relic_goblin"), +5 Batangan Emas, &amp; +250 XP (tersimpan per dunia).
/// </summary>
public class GoblinRelicWanderer : Interactable
{
    public const string RootName = "--- GOBLIN RELIC WANDERER ---";
    private static readonly Vector2 GoblinVillageCenterXZ = new Vector2(-360f, -605f);
    private const float WanderMinRadius = 10f;
    private const float WanderMaxRadius = 56f;
    private const float HoverHeight = 2.05f;
    private const float MoveSpeed = 3.1f;

    private static GoblinRelicWanderer instance;

    private Transform crystalPivot;
    private Transform outerRing;
    private Transform innerRing;
    private GameObject beaconBeam;
    private Light relicLight;

    private Vector2 targetXZ;
    private float pauseTimer;
    private float animPhase;
    private bool collected;
    private static AudioClip pickupClip;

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
        instance = go.AddComponent<GoblinRelicWanderer>();
        instance.Initialize();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private static string GetCollectedKey()
    {
        string wid = EldaraWorldStore.ActiveWorld != null && !string.IsNullOrEmpty(EldaraWorldStore.ActiveWorld.id)
            ? EldaraWorldStore.ActiveWorld.id
            : "default";
        return $"Eldara_GoblinBiomeRelic_{wid}_Collected";
    }

    private void Initialize()
    {
        collected = PlayerPrefs.GetInt(GetCollectedKey(), 0) == 1;

        Vector2 startXZ = GoblinVillageCenterXZ + new Vector2(18f, 14f);
        Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(startXZ.x, startXZ.y, out float sy, out _);
        transform.position = new Vector3(startXZ.x, Mathf.Max(0.5f, sy) + HoverHeight, startXZ.y);
        PickNextWaypoint();

        BuildVisuals();
        ApplyCollectedState();
        RefreshPrompt();
    }

    private void BuildVisuals()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (lit == null) return;

        Color arcaneCol = new Color(0.94f, 0.20f, 0.86f);
        Color flameCol  = new Color(1.00f, 0.42f, 0.18f);

        Material crystalMat = MakeMat(lit, "M_RelicGoblin_Crystal", arcaneCol, 0.95f, 0.2f, arcaneCol * 3.2f);
        Material runeMat    = MakeMat(lit, "M_RelicGoblin_Rune",    flameCol,  0.88f, 0.1f, flameCol * 2.8f);
        Material goldMat    = MakeMat(lit, "M_RelicGoblin_Gold",    new Color(0.95f, 0.74f, 0.22f), 0.82f, 0.88f, null);

        // 1. Kristal Oktahedron Inti + 4 Shard Mengorbit
        crystalPivot = new GameObject("RelicGoblin_CrystalPivot").transform;
        crystalPivot.SetParent(transform, false);

        Mesh oct = BuildOctahedronMesh(0.46f, 0.90f);
        var core = new GameObject("RelicGoblin_Core");
        core.transform.SetParent(crystalPivot, false);
        core.AddComponent<MeshFilter>().sharedMesh = oct;
        core.AddComponent<MeshRenderer>().sharedMaterial = crystalMat;

        Mesh shard = BuildOctahedronMesh(0.14f, 0.34f);
        for (int i = 0; i < 4; i++)
        {
            float a = i * 90f * Mathf.Deg2Rad;
            var s = new GameObject("Shard_" + i);
            s.transform.SetParent(crystalPivot, false);
            s.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.65f, Mathf.Sin(i * 1.4f) * 0.18f, Mathf.Sin(a) * 0.65f);
            s.transform.localRotation = Quaternion.Euler(16f, i * 90f, -14f);
            s.AddComponent<MeshFilter>().sharedMesh = shard;
            s.AddComponent<MeshRenderer>().sharedMaterial = runeMat;
        }

        // 2. 2 Cincin Rune Berputar
        outerRing = BuildSpinRing("RelicGoblin_OuterRing", 1.24f, 8, new Vector3(0.60f, 0.10f, 0.12f), goldMat);
        innerRing = BuildSpinRing("RelicGoblin_InnerRing", 0.90f, 6, new Vector3(0.45f, 0.08f, 0.09f), runeMat);

        // 3. Sorot Cahaya Vertikal Tipis agar mudah dilacak saat berkeliaran di Bioma Goblin
        beaconBeam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        beaconBeam.name = "RelicGoblin_BeaconBeam";
        beaconBeam.transform.SetParent(transform, false);
        beaconBeam.transform.localPosition = new Vector3(0f, 14f, 0f);
        beaconBeam.transform.localScale = new Vector3(0.55f, 14f, 0.55f);
        Destroy(beaconBeam.GetComponent<Collider>());
        var bMat = new Material(lit) { name = "M_RelicGoblin_Beam" };
        if (bMat.HasProperty("_Surface")) bMat.SetFloat("_Surface", 1f);
        bMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        bMat.SetOverrideTag("RenderType", "Transparent");
        bMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        bMat.SetInt("_DstBlend", (int)BlendMode.One);
        bMat.SetInt("_ZWrite", 0);
        bMat.renderQueue = 3020;
        Color bc = new Color(0.94f, 0.22f, 0.86f, 0.12f);
        if (bMat.HasProperty("_BaseColor")) bMat.SetColor("_BaseColor", bc);
        bMat.color = bc;
        bMat.EnableKeyword("_EMISSION");
        if (bMat.HasProperty("_EmissionColor")) bMat.SetColor("_EmissionColor", arcaneCol * 0.55f);
        var bMr = beaconBeam.GetComponent<MeshRenderer>();
        bMr.sharedMaterial = bMat;
        bMr.shadowCastingMode = ShadowCastingMode.Off;

        // 4. Cahaya PointLight
        var lGo = new GameObject("RelicGoblin_Light");
        lGo.transform.SetParent(transform, false);
        relicLight = lGo.AddComponent<Light>();
        relicLight.type = LightType.Point;
        relicLight.color = arcaneCol;
        relicLight.range = 18f;
        relicLight.intensity = 3.8f;
        relicLight.shadows = LightShadows.None;

        var box = gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, -0.35f, 0f);
        box.size = new Vector3(3.2f, 4.0f, 3.2f);
        box.isTrigger = false;
    }

    private void Update()
    {
        if (collected) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        animPhase += dt;

        // Animasi melayang & berputar
        if (crystalPivot != null)
        {
            crystalPivot.localPosition = Vector3.up * (Mathf.Sin(animPhase * 2.4f) * 0.22f);
            crystalPivot.Rotate(0f, 54f * dt, 0f, Space.Self);
        }
        if (outerRing != null) outerRing.Rotate(18f * dt, 36f * dt, 12f * dt, Space.Self);
        if (innerRing != null) innerRing.Rotate(-24f * dt, -56f * dt, 16f * dt, Space.Self);
        if (relicLight != null) relicLight.intensity = 3.4f + Mathf.Sin(animPhase * 3.6f) * 0.65f;

        // Berkeliaran perlahan di sekitar Desa & Benteng Goblin
        if (pauseTimer > 0f)
        {
            pauseTimer -= dt;
        }
        else
        {
            Vector2 curXZ = new Vector2(transform.position.x, transform.position.z);
            Vector2 toTarget = targetXZ - curXZ;
            float dist = toTarget.magnitude;
            if (dist < 1.2f)
            {
                pauseTimer = Random.Range(2.5f, 4.5f);
                PickNextWaypoint();
            }
            else
            {
                Vector2 nextXZ = curXZ + (toTarget / dist) * (MoveSpeed * dt);
                Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(nextXZ.x, nextXZ.y, out float gy, out _);
                float targetY = Mathf.Max(0.5f, gy) + HoverHeight;
                float smoothY = Mathf.Lerp(transform.position.y, targetY, dt * 4.5f);
                transform.position = new Vector3(nextXZ.x, smoothY, nextXZ.y);
            }
        }
    }

    private void PickNextWaypoint()
    {
        for (int tries = 0; tries < 12; tries++)
        {
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float rad = Random.Range(WanderMinRadius, WanderMaxRadius);
            Vector2 cand = GoblinVillageCenterXZ + new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad);
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(cand.x, cand.y, 14f)) continue;
            targetXZ = cand;
            return;
        }
        targetXZ = GoblinVillageCenterXZ + new Vector2(16f, 0f);
    }

    private void ApplyCollectedState()
    {
        if (crystalPivot != null) crystalPivot.gameObject.SetActive(!collected);
        if (outerRing != null) outerRing.gameObject.SetActive(!collected);
        if (innerRing != null) innerRing.gameObject.SetActive(!collected);
        if (beaconBeam != null) beaconBeam.SetActive(!collected);
        if (relicLight != null) relicLight.enabled = !collected;
        var col = GetComponent<Collider>();
        if (col != null) col.enabled = !collected;
    }

    private void RefreshPrompt()
    {
        prompt = collected ? "" : "Tekan E untuk mengambil Relic Goblin";
    }

    public override void Interact(PlayerController player)
    {
        if (collected) return;

        collected = true;
        PlayerPrefs.SetInt(GetCollectedKey(), 1);
        PlayerPrefs.Save();
        ApplyCollectedState();
        RefreshPrompt();

        Vector3 fxPos = transform.position;
        EldaraGameplayFx.SpawnBurst(fxPos,
            new Color(0.96f, 0.22f, 0.88f), new Color(1.00f, 0.62f, 0.22f), 44, 5.8f, 0.14f, 1.0f);
        AudioSource.PlayClipAtPoint(GetOrCreatePickupClip(), fxPos, 0.90f);

        if (Inventory.Instance != null)
        {
            Inventory.Instance.Add("relic_goblin", 1, showToast: false);
            Inventory.Instance.Add("gold_ingot", 5, showToast: false);
        }
        HotbarHUD.AddExperience(250f);

        InventoryUI.ShowToast(
            "<color=#F472E8>★ RELIC GOBLIN BERHASIL DIAMBIL!</color> (+1 Relic Goblin, +5 Batangan Emas, +250 XP)");
    }

    private Transform BuildSpinRing(string name, float radius, int segs, Vector3 segScale, Material mat)
    {
        var ring = new GameObject(name).transform;
        ring.SetParent(transform, false);
        for (int i = 0; i < segs; i++)
        {
            float a = i / (float)segs * Mathf.PI * 2f;
            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.name = "Seg_" + i;
            seg.transform.SetParent(ring, false);
            seg.transform.localPosition = new Vector3(Mathf.Sin(a) * radius, 0f, Mathf.Cos(a) * radius);
            seg.transform.localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
            seg.transform.localScale = segScale;
            Destroy(seg.GetComponent<Collider>());
            seg.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
        return ring;
    }

    private static Mesh BuildOctahedronMesh(float r, float h)
    {
        Vector3 top = new Vector3(0f, h, 0f), bot = new Vector3(0f, -h, 0f);
        Vector3 p0 = new Vector3(r, 0f, 0f), p1 = new Vector3(0f, 0f, r), p2 = new Vector3(-r, 0f, 0f), p3 = new Vector3(0f, 0f, -r);
        var verts = new[]
        {
            top, p1, p0,  top, p2, p1,  top, p3, p2,  top, p0, p3,
            bot, p0, p1,  bot, p1, p2,  bot, p2, p3,  bot, p3, p0
        };
        var tris = new int[verts.Length];
        for (int i = 0; i < tris.Length; i++) tris[i] = i;
        var m = new Mesh { name = "GoblinRelicOctahedron" };
        m.vertices = verts;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Material MakeMat(Shader sh, string name, Color col, float smooth, float metal, Color? emis)
    {
        var m = new Material(sh) { name = name };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        m.color = col;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        if (emis.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emis.Value);
        }
        return m;
    }

    private static AudioClip GetOrCreatePickupClip()
    {
        if (pickupClip != null) return pickupClip;
        int sr = 22050, samples = (int)(sr * 0.65f);
        var data = new float[samples];
        float[] notes = { 440f, 554.37f, 659.25f, 880f };
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)sr;
            int idx = Mathf.Min(notes.Length - 1, Mathf.FloorToInt(t / 0.13f));
            float env = Mathf.Exp(-t * 3.8f);
            data[i] = (Mathf.Sin(2f * Mathf.PI * notes[idx] * t) * 0.65f
                     + Mathf.Sin(2f * Mathf.PI * notes[idx] * 2f * t) * 0.25f) * env * 0.45f;
        }
        pickupClip = AudioClip.Create("GoblinRelicPickup", samples, 1, sr, false);
        pickupClip.SetData(data, 0);
        return pickupClip;
    }
}

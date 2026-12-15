using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Eldara.AI.BehaviourTree;

/// <summary>
/// Bangunan Altar Relic Rimba sederhana &amp; rapi di Bioma Jungle (SampleScene):
/// - Podium batu berlumut 2 tingkat (8m x 8m), 4 pilar sudut berukir, atap paviliun terbuka,
///   4 obor zamrud, dan Altar Relic Rimba ("relic_jungle") melayang &amp; berputar di tengah.
/// - Mekanisme Ambush: begitu pemain mendekati bangunan (&lt;= 18m), 4 Mob Jahat Rimba (3 Pengintai Rimba +
///   1 Tetua Rimba) otomatis muncul dari balik semak/kabut untuk melindungi Relic Rimba!
/// - Seluruh mob menggunakan Behaviour Tree (Eldara.AI.BehaviourTree), IDamageable, &amp; HostileMobBase.
/// </summary>
public class JungleBattleTowerDungeon : MonoBehaviour
{
    public const string RootName = "--- JUNGLE RELIC SHRINE ---";
    public static readonly Vector2 TowerPosXZ = new Vector2(420f, 345f);

    private static JungleBattleTowerDungeon instance;

    private Material matMossStone;
    private Material matDarkStone;
    private Material matGoldTrim;
    private Material matEmeraldGlow;
    private Material matVine;

    private Transform playerTr;
    private bool ambushTriggered;
    private JungleRelicPickup relicPickup;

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
        instance = go.AddComponent<JungleBattleTowerDungeon>();
        instance.BuildShrine();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void BuildShrine()
    {
        CreateMaterials();

        // Ambil ketinggian tanah asli (tanpa clamp ke 2.0f!) di titik pusat & 4 sudut lalu ambil nilai terendah agar bangunan menapak rata di rumput!
        float baseY = SampleActualGroundY(TowerPosXZ.x, TowerPosXZ.y);
        float c1 = SampleActualGroundY(TowerPosXZ.x + 5f, TowerPosXZ.y + 5f);
        float c2 = SampleActualGroundY(TowerPosXZ.x - 5f, TowerPosXZ.y + 5f);
        float c3 = SampleActualGroundY(TowerPosXZ.x + 5f, TowerPosXZ.y - 5f);
        float c4 = SampleActualGroundY(TowerPosXZ.x - 5f, TowerPosXZ.y - 5f);
        baseY = Mathf.Min(baseY, Mathf.Min(Mathf.Min(c1, c2), Mathf.Min(c3, c4))) + 0.15f;
        transform.position = new Vector3(TowerPosXZ.x, baseY, TowerPosXZ.y);
        transform.rotation = Quaternion.Euler(0f, -135f, 0f);

        // Bersihkan pohon/batu dalam radius 18m agar paviliun berdiri lapang tanpa tertembus pohon
        ClearNearbyTrees(transform.position, 18.0f);
        StartCoroutine(ClearTreesNextFrame());

        // 1. Pondasi & Podium Batu Berlumut 2 Tingkat (kotak solid, zero CapsuleCollider!)
        MakeBox(transform, "Shrine_Foundation", new Vector3(0f, -1.5f, 0f), new Vector3(9.4f, 3.0f, 9.4f), Quaternion.identity, matDarkStone, true);
        MakeBox(transform, "Shrine_Platform1",  new Vector3(0f,  0.18f, 0f), new Vector3(8.6f, 0.36f, 8.6f), Quaternion.identity, matMossStone, true);
        MakeBox(transform, "Shrine_Platform2",  new Vector3(0f,  0.52f, 0f), new Vector3(6.6f, 0.34f, 6.6f), Quaternion.identity, matDarkStone, true);

        // Tangga batu lebar mengelilingi seluruh 4 sisi bangunan (4 tingkat dari tanah naik mulus sampai puncak podium!)
        for (int s = 0; s < 4; s++)
        {
            float yaw = s * 90f;
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 fwd = q * Vector3.forward;

            // 4 anak tangga lebar penuh agar mudah dinaiki dari semua sisi meski di tanah miring
            MakeBox(transform, $"StairWrap_0_{s}", fwd * 5.85f + Vector3.up * -0.42f, new Vector3(11.4f, 0.34f, 0.95f), q, matDarkStone, true);
            MakeBox(transform, $"StairWrap_1_{s}", fwd * 5.05f + Vector3.up * -0.10f, new Vector3(10.0f, 0.32f, 0.92f), q, matMossStone, true);
            MakeBox(transform, $"StairWrap_2_{s}", fwd * 4.25f + Vector3.up *  0.22f, new Vector3( 8.6f, 0.32f, 0.90f), q, matMossStone, true);
            MakeBox(transform, $"StairWrap_3_{s}", fwd * 3.55f + Vector3.up *  0.50f, new Vector3( 7.2f, 0.30f, 0.85f), q, matDarkStone, true);
        }

        // 2. 4 Pilar Sudut Berlumut + Obor Zamrud + Balok Atap Paviliun Terbuka
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 p = new Vector3(sx * 2.85f, 0.68f, sz * 2.85f);
                MakeBox(transform, $"PillarBase_{sx}_{sz}", p + Vector3.up * 0.25f, new Vector3(1.15f, 0.50f, 1.15f), Quaternion.identity, matDarkStone, true);
                MakeBox(transform, $"Pillar_{sx}_{sz}",     p + Vector3.up * 2.45f, new Vector3(0.76f, 4.10f, 0.76f), Quaternion.identity, matMossStone, true);
                MakeBox(transform, $"PillarCap_{sx}_{sz}",  p + Vector3.up * 4.65f, new Vector3(1.18f, 0.42f, 1.18f), Quaternion.identity, matDarkStone, false);
                MakeBox(transform, $"PillarVine_{sx}_{sz}", p + new Vector3(sx * 0.42f, 2.5f, sz * 0.1f), new Vector3(0.14f, 3.5f, 0.22f), Quaternion.identity, matVine, false);

                // Lentera zamrud di tiap sudut luar podium (sudut tangga digeser sedikit agar tidak menghalangi naik tangga!)
                float lx = (sx == 1 && sz == 1) ? 3.25f : sx * 3.95f;
                Vector3 lp = new Vector3(lx, 0.36f, sz * 3.95f);
                MakeBox(transform, $"LanternPost_{sx}_{sz}", lp + Vector3.up * 0.65f, new Vector3(0.28f, 1.3f, 0.28f), Quaternion.identity, matDarkStone, true);
                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = $"LanternOrb_{sx}_{sz}";
                orb.transform.SetParent(transform, false);
                orb.transform.localPosition = lp + Vector3.up * 1.48f;
                orb.transform.localScale = Vector3.one * 0.36f;
                Destroy(orb.GetComponent<Collider>());
                orb.GetComponent<Renderer>().sharedMaterial = matEmeraldGlow;

                var lGo = new GameObject($"ShrineLight_{sx}_{sz}");
                lGo.transform.SetParent(transform, false);
                lGo.transform.localPosition = lp + Vector3.up * 1.65f;
                var l = lGo.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(0.28f, 0.96f, 0.46f); l.intensity = 2.4f; l.range = 12f; l.shadows = LightShadows.None;
            }
        }

        // Atap Dek Atas Terbuka (bisa dinaiki lewat tangga luar!) + Pagar Batu Rendah + Mahkota Piramida
        MakeBox(transform, "Roof_Deck",  new Vector3(0f, 5.55f, 0f), new Vector3(7.6f, 0.42f, 7.6f), Quaternion.identity, matMossStone, true);
        // Pagar rendah di tepi atap (sisi tangga dibiarkan terbuka agar bisa langsung melangkah ke atas dek!)
        MakeBox(transform, "Roof_Rail_N", new Vector3( 0.0f, 6.08f,  3.55f), new Vector3(7.4f, 0.62f, 0.45f), Quaternion.identity, matDarkStone, true);
        MakeBox(transform, "Roof_Rail_W", new Vector3(-3.55f, 6.08f,  0.0f), new Vector3(0.45f, 0.62f, 6.8f), Quaternion.identity, matDarkStone, true);
        MakeBox(transform, "Roof_Rail_E", new Vector3( 3.55f, 6.08f,  0.0f), new Vector3(0.45f, 0.62f, 6.8f), Quaternion.identity, matDarkStone, true);
        // Bagian selatan (-Z) terbuka di sisi kanan (+X) untuk pintu masuk tangga atas
        MakeBox(transform, "Roof_Rail_S_L", new Vector3(-1.45f, 6.08f, -3.55f), new Vector3(4.5f, 0.62f, 0.45f), Quaternion.identity, matDarkStone, true);

        // Hiasan Puncak Emas di tengah atap (kecil supaya dek atas luas bisa dijelajahi!)
        MakeBox(transform, "Roof_Pedestal", new Vector3(0f, 6.05f, 0f), new Vector3(1.8f, 0.56f, 1.8f), Quaternion.identity, matDarkStone, true);
        MakeBox(transform, "Roof_Finial",   new Vector3(0f, 6.65f, 0f), new Vector3(0.95f, 0.65f, 0.95f), Quaternion.Euler(0f, 45f, 0f), matGoldTrim, false);

        // Tangga Batu Luar Melingkar Mengelilingi Bangunan Naik dari TANAH (Y = 0.05) sampai Atap Dek Atas (Y = 5.55!)
        // Segmen 1 (Sisi Timur +X, Z = +5.0 -> -3.4, naik mulus dari tanah Y = 0.05 ke Y = 3.10)
        const int seg1Steps = 12;
        for (int i = 0; i < seg1Steps; i++)
        {
            float t = i / (float)(seg1Steps - 1);
            float sy = Mathf.Lerp(0.05f, 3.10f, t);
            float sz = Mathf.Lerp(5.05f, -3.45f, t);
            MakeBox(transform, $"UpperStair_E_{i}", new Vector3(4.85f, sy, sz), new Vector3(1.85f, 0.30f, 0.88f), Quaternion.identity, (i % 2 == 0) ? matMossStone : matDarkStone, true);
            // Penopang batu bawah tangga menancap ke tanah agar kokoh
            float supH = Mathf.Max(0.4f, sy + 0.8f);
            MakeBox(transform, $"UpperStairSup_E_{i}", new Vector3(4.85f, sy - supH * 0.5f - 0.10f, sz), new Vector3(1.65f, supH, 0.74f), Quaternion.identity, matDarkStone, false);
        }
        // Bordes sudut kanan-belakang (+X, -Z) di Y = 3.25
        MakeBox(transform, "UpperStair_Landing", new Vector3(4.85f, 3.25f, -4.55f), new Vector3(2.05f, 0.34f, 1.85f), Quaternion.identity, matDarkStone, true);
        MakeBox(transform, "UpperStair_LandingSup", new Vector3(4.85f, 1.35f, -4.55f), new Vector3(1.85f, 3.6f, 1.65f), Quaternion.identity, matDarkStone, false);

        // Segmen 2 (Sisi Belakang -Z, X = +3.5 -> +1.5, naik dari Y = 3.40 ke Y = 5.55 tepat masuk ke bukaan pagar atap!)
        const int seg2Steps = 8;
        for (int i = 0; i < seg2Steps; i++)
        {
            float t = (i + 0.5f) / seg2Steps;
            float sy = Mathf.Lerp(3.45f, 5.55f, t);
            float sx = Mathf.Lerp(3.55f, 1.65f, t);
            MakeBox(transform, $"UpperStair_S_{i}", new Vector3(sx, sy, -4.55f), new Vector3(0.90f, 0.30f, 1.75f), Quaternion.identity, (i % 2 == 0) ? matMossStone : matDarkStone, true);
            MakeBox(transform, $"UpperStairSup_S_{i}", new Vector3(sx, sy * 0.5f - 0.15f, -4.55f), new Vector3(0.75f, sy, 1.55f), Quaternion.identity, matDarkStone, false);
        }

        // 3. Pedestal Tengah + Relic Rimba Interaktif
        MakeBox(transform, "Altar_Pedestal", new Vector3(0f, 1.25f, 0f), new Vector3(1.55f, 1.15f, 1.55f), Quaternion.identity, matDarkStone, true);
        MakeBox(transform, "Altar_GoldPlate", new Vector3(0f, 1.88f, 0f), new Vector3(1.25f, 0.14f, 1.25f), Quaternion.Euler(0f, 45f, 0f), matGoldTrim, false);

        var relicGo = new GameObject("JungleRelic_Pickup");
        relicGo.transform.SetParent(transform, false);
        relicGo.transform.localPosition = new Vector3(0f, 2.75f, 0f);
        relicPickup = relicGo.AddComponent<JungleRelicPickup>();
        relicPickup.Initialize(matEmeraldGlow, matGoldTrim);

        Debug.Log($"<color=#58F28A>[JungleRelicShrine] Altar Relic Rimba sederhana terpasang di ({TowerPosXZ.x}, {TowerPosXZ.y}). Mendekat akan memunculkan mob jahat rimba!</color>");
    }

    private static float SampleActualGroundY(float x, float z)
    {
        if (Physics.Raycast(new Vector3(x, 120f, z), Vector3.down, out RaycastHit hit, 220f))
            return hit.point.y;
        Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float gy, out _);
        return gy;
    }

    private void Update()
    {
        if (ambushTriggered) return;
        if (EldaraWorldStore.IsPeacefulMode) return;
        if (relicPickup != null && relicPickup.IsCollected) return;

        if (playerTr == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTr = pc.transform;
            return;
        }

        // Jika pemain mendekati bangunan altar (<= 18m), mob jahat rimba langsung muncul menyergap!
        float dist = Vector3.Distance(playerTr.position, transform.position);
        if (dist <= 18.0f)
        {
            ambushTriggered = true;
            SpawnJungleAmbushMobs();
        }
    }

    private void SpawnJungleAmbushMobs()
    {
        Vector3[] offsets =
        {
            new Vector3( 7.5f, 0f,  5.5f),
            new Vector3(-7.5f, 0f,  5.5f),
            new Vector3( 6.8f, 0f, -6.5f),
            new Vector3(-6.8f, 0f, -6.5f)
        };

        for (int i = 0; i < offsets.Length; i++)
        {
            Vector3 wp = transform.position + offsets[i];
            Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(wp.x, wp.z, out float gy, out _);
            wp.y = Mathf.Max(1.0f, gy);

            bool isChief = (i == 0);
            JungleAmbushMobAI.Spawn(isChief, i, wp, transform);
            EldaraGameplayFx.SpawnBurst(wp + Vector3.up * 1.1f,
                new Color(0.28f, 0.96f, 0.42f), new Color(0.14f, 0.42f, 0.16f), 18, 3.6f, 0.10f, 0.65f);
        }

        InventoryUI.ShowToast("<color=#FF7A6B>★ WASPADA!</color> Penjaga Rimba bermunculan melindungi <color=#58FF8A>Relic Rimba</color>!");
    }

    private System.Collections.IEnumerator ClearTreesNextFrame()
    {
        yield return null;
        ClearNearbyTrees(transform.position, 18.0f);
    }

    private void ClearNearbyTrees(Vector3 center, float radius)
    {
        var activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid()) return;
        float rSq = radius * radius;
        var roots = activeScene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            var go = roots[i];
            if (go == null || go == gameObject) continue;
            string rn = go.name.ToLowerInvariant();
            if (rn.Contains("terrain") || rn.Contains("lake") || rn.Contains("ocean") ||
                rn.Contains("player") || rn.Contains("camera") || rn.Contains("canvas") ||
                rn.Contains("event") || rn.Contains("light") || rn.Contains("cloud") ||
                rn.Contains("weather") || rn.Contains("village") || rn.Contains("temple") ||
                rn.Contains("manager") || rn.Contains("audio") || rn.Contains("ui") ||
                rn.Contains("hud") || rn.Contains("sky") || rn.Contains("water") ||
                rn.Contains("shrine") || rn.Contains("infinite"))
                continue;
            DisablePropsRecursive(go.transform, center, rSq);
        }
    }

    private static void DisablePropsRecursive(Transform parent, Vector3 center, float rSq)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform ch = parent.GetChild(i);
            if (ch == null || !ch.gameObject.activeSelf) continue;
            string n = ch.name.ToLowerInvariant();
            bool isProp = n.Contains("tree") || n.Contains("bamboo") || n.Contains("rock") || n.Contains("boulder")
                       || n.Contains("bush") || n.Contains("cocoa") || n.Contains("palm") || n.Contains("melon");
            Renderer rend = ch.GetComponent<Renderer>();
            if (isProp || rend != null)
            {
                Vector3 p = rend != null ? rend.bounds.center : ch.position;
                Vector2 d = new Vector2(p.x - center.x, p.z - center.z);
                if (d.sqrMagnitude < rSq) { ch.gameObject.SetActive(false); continue; }
            }
            if (ch.childCount > 0) DisablePropsRecursive(ch, center, rSq);
        }
    }

    private static GameObject MakeBox(Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat, bool keepCol)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = rot;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        if (!keepCol) Destroy(g.GetComponent<Collider>());
        return g;
    }

    private void CreateMaterials()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        matMossStone   = MakeMat(lit, "M_JungleShrine_Moss",  new Color(0.32f, 0.42f, 0.30f), 0.18f, 0.0f);
        matDarkStone   = MakeMat(lit, "M_JungleShrine_Dark",  new Color(0.20f, 0.24f, 0.21f), 0.22f, 0.1f);
        matGoldTrim    = MakeMat(lit, "M_JungleShrine_Gold",  new Color(0.95f, 0.76f, 0.20f), 0.84f, 0.88f);
        matVine        = MakeMat(lit, "M_JungleShrine_Vine",  new Color(0.16f, 0.46f, 0.16f), 0.15f, 0.0f);
        matEmeraldGlow = MakeMat(lit, "M_JungleShrine_Glow",  new Color(0.28f, 0.98f, 0.46f), 0.94f, 0.15f, new Color(0.22f, 0.94f, 0.40f) * 3.0f);
    }

    private static Material MakeMat(Shader sh, string n, Color c, float sm, float mt, Color? em = null, Texture2D tex = null)
    {
        var m = new Material(sh) { name = n };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); m.color = c;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", sm);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", mt);
        if (tex != null) { if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex); m.mainTexture = tex; }
        if (em.HasValue) { m.EnableKeyword("_EMISSION"); if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", em.Value); }
        return m;
    }
}

/// <summary>Relic Rimba interaktif di tengah Altar Rimba sederhana.</summary>
public class JungleRelicPickup : Interactable
{
    public bool IsCollected => collected;
    private Transform crystalPivot, ringPivot;
    private Light glowLight;
    private bool collected;
    private float phase;

    private static string GetKey()
    {
        string wid = EldaraWorldStore.ActiveWorld != null && !string.IsNullOrEmpty(EldaraWorldStore.ActiveWorld.id)
            ? EldaraWorldStore.ActiveWorld.id : "default";
        return $"Eldara_JungleShrineRelic_{wid}_Collected";
    }

    public void Initialize(Material crystalMat, Material goldMat)
    {
        collected = PlayerPrefs.GetInt(GetKey(), 0) == 1;

        crystalPivot = new GameObject("RelicJungle_Crystal").transform;
        crystalPivot.SetParent(transform, false);
        var core = GameObject.CreatePrimitive(PrimitiveType.Cube);
        core.transform.SetParent(crystalPivot, false);
        core.transform.localScale = new Vector3(0.55f, 0.85f, 0.55f);
        core.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
        Destroy(core.GetComponent<Collider>());
        core.GetComponent<Renderer>().sharedMaterial = crystalMat;

        ringPivot = new GameObject("RelicJungle_Ring").transform;
        ringPivot.SetParent(transform, false);
        for (int i = 0; i < 6; i++)
        {
            float a = i * 60f * Mathf.Deg2Rad;
            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.transform.SetParent(ringPivot, false);
            seg.transform.localPosition = new Vector3(Mathf.Sin(a) * 0.95f, 0f, Mathf.Cos(a) * 0.95f);
            seg.transform.localRotation = Quaternion.Euler(0f, i * 60f, 0f);
            seg.transform.localScale = new Vector3(0.50f, 0.08f, 0.10f);
            Destroy(seg.GetComponent<Collider>());
            seg.GetComponent<Renderer>().sharedMaterial = goldMat;
        }

        var lGo = new GameObject("RelicJungle_Light");
        lGo.transform.SetParent(transform, false);
        glowLight = lGo.AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.color = new Color(0.28f, 0.98f, 0.46f);
        glowLight.intensity = 3.6f;
        glowLight.range = 16f;
        glowLight.shadows = LightShadows.None;

        var box = gameObject.AddComponent<BoxCollider>();
        box.size = new Vector3(2.8f, 3.2f, 2.8f);
        ApplyState();
    }

    private static float SampleActualGroundY(float x, float z)
    {
        if (Physics.Raycast(new Vector3(x, 120f, z), Vector3.down, out RaycastHit hit, 220f))
            return hit.point.y;
        Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float gy, out _);
        return gy;
    }

    private void Update()
    {
        if (collected) return;
        float dt = Time.deltaTime;
        phase += dt;
        if (crystalPivot != null)
        {
            crystalPivot.localPosition = Vector3.up * (Mathf.Sin(phase * 2.2f) * 0.18f);
            crystalPivot.Rotate(0f, 48f * dt, 0f, Space.Self);
        }
        if (ringPivot != null) ringPivot.Rotate(16f * dt, -42f * dt, 10f * dt, Space.Self);
    }

    private void ApplyState()
    {
        if (crystalPivot != null) crystalPivot.gameObject.SetActive(!collected);
        if (ringPivot != null) ringPivot.gameObject.SetActive(!collected);
        if (glowLight != null) glowLight.enabled = !collected;
        prompt = collected ? "Altar Relic Rimba (Sudah Diambil)" : "Tekan E untuk mengambil Relic Rimba";
    }

    public override void Interact(PlayerController player)
    {
        if (collected) return;
        collected = true;
        PlayerPrefs.SetInt(GetKey(), 1);
        PlayerPrefs.Save();
        ApplyState();

        EldaraGameplayFx.SpawnBurst(transform.position,
            new Color(0.28f, 0.98f, 0.46f), new Color(1.00f, 0.84f, 0.24f), 40, 5.2f, 0.13f, 0.95f);

        if (Inventory.Instance != null)
        {
            Inventory.Instance.Add("relic_jungle", 1, showToast: false);
            Inventory.Instance.Add("emerald", 3, showToast: false);
            Inventory.Instance.Add("gold_ingot", 4, showToast: false);
        }
        HotbarHUD.AddExperience(250f);
        InventoryUI.ShowToast("<color=#58FF8A>★ RELIC RIMBA BERHASIL DIAMBIL!</color> (+1 Relic Rimba, +3 Zamrud, +4 Emas, +250 XP)");
    }
}

/// <summary>
/// Mob Jahat Rimba (Penjaga Rimba / Jungle Stalker &amp; Tetua Rimba) yang muncul saat pemain mendekati Altar Relic Rimba.
/// Menggunakan Behaviour Tree (Eldara.AI.BehaviourTree), IDamageable, &amp; HostileMobBase.
/// </summary>
public class JungleAmbushMobAI : HostileMobBase, IDamageable
{
    public bool isChief;
    public float maxHealth = 74f;
    public float chaseSpeed = 4.4f;
    public float attackRange = 2.4f;
    public float attackDamage = 11f;
    public float attackCooldown = 1.35f;

    [Header("Status Behaviour Tree (Debug)")]
    [SerializeField] private string currentActiveBranch = "ChaseIntruder";

    private enum AIState { Patrol, Chase, Attack, Returning, Dead }
    private AIState state = AIState.Chase;
    public override bool IsMobDead => state == AIState.Dead;

    private BTNode rootBT;
    private Vector3 homePos;
    private Transform playerTr;
    private Health playerHealth;
    private CapsuleCollider bodyCol;
    private Transform modelRoot, leftArm, rightArm, leftLeg, rightLeg, hpBarRoot, hpBarFill;

    private float currentHealth, attackTimer, attackAnimTimer, deathTimer, walkCycle, currentSpeed;
    private float frameDt, frameDist, frameHomeDist;
    private bool frameCanTarget;

    private static Material matSkin, matWoodArmor, matLeafCloak, matGoldMask, matObsidian, matEyeGlow, matEmeraldGem, matFeatherRed, matFeatherTeal, matLeather;

    public static JungleAmbushMobAI Spawn(bool chief, int idx, Vector3 worldPos, Transform parent)
    {
        var go = new GameObject(chief ? "Jungle_ChiefGuardian" : $"Jungle_Stalker_{idx}");
        go.transform.SetParent(parent, true);
        go.transform.position = worldPos;
        var ai = go.AddComponent<JungleAmbushMobAI>();
        ai.isChief = chief;
        ai.maxHealth = chief ? 145f : 74f;
        ai.attackDamage = chief ? 15f : 11f;
        ai.chaseSpeed = chief ? 4.1f : 4.55f;
        ai.homePos = worldPos;
        ai.currentHealth = ai.maxHealth;
        ai.BuildVisual(chief ? 1.28f : 1.0f);
        return ai;
    }

    public override void OnRestoredFromPeaceful()
    {
        if (state == AIState.Dead) return;
        state = AIState.Patrol;
        currentSpeed = 0f;
    }

    private void BuildBehaviourTree()
    {
        var returnSeq = new BTSequence(
            new BTCondition(() => state == AIState.Returning || (!frameCanTarget && frameHomeDist > 2.0f) || frameHomeDist > 30f),
            new BTAction(() =>
            {
                state = AIState.Returning;
                currentActiveBranch = "ReturnToShrine";
                if (frameHomeDist <= 1.6f) { state = AIState.Patrol; currentSpeed = 0f; return NodeState.SUCCESS; }
                MoveToward(homePos, chaseSpeed * 0.85f, frameDt);
                return NodeState.RUNNING;
            })
        );

        var attackSeq = new BTSequence(
            new BTCondition(() => frameCanTarget && frameDist <= attackRange * 1.15f),
            new BTAction(() =>
            {
                state = AIState.Attack;
                currentActiveBranch = isChief ? "JungleChief_SpearStrike" : "JungleStalker_Strike";
                FaceTarget(playerTr.position, frameDt * 10f);
                currentSpeed = 0f;
                if (attackTimer <= 0f) PerformStrike();
                return NodeState.RUNNING;
            })
        );

        var chaseSeq = new BTSequence(
            new BTCondition(() => frameCanTarget && frameDist <= 28f),
            new BTAction(() =>
            {
                state = AIState.Chase;
                currentActiveBranch = "ChaseIntruder";
                MoveToward(playerTr.position, chaseSpeed, frameDt);
                return NodeState.RUNNING;
            })
        );

        var patrolAct = new BTAction(() =>
        {
            state = AIState.Patrol;
            currentActiveBranch = "GuardShrine";
            currentSpeed = 0f;
            return NodeState.RUNNING;
        });

        rootBT = new BTSelector(returnSeq, attackSeq, chaseSeq, patrolAct);
    }

    private static float SampleActualGroundY(float x, float z)
    {
        if (Physics.Raycast(new Vector3(x, 120f, z), Vector3.down, out RaycastHit hit, 220f))
            return hit.point.y;
        Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float gy, out _);
        return gy;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (state == AIState.Dead)
        {
            deathTimer += dt;
            if (modelRoot != null)
                modelRoot.localRotation = Quaternion.Euler(Mathf.Clamp01(deathTimer / 0.55f) * 88f, 0f, 0f);
            if (deathTimer >= 2.0f) Destroy(gameObject);
            return;
        }

        if (attackTimer > 0f) attackTimer -= dt;
        if (attackAnimTimer > 0f) attackAnimTimer -= dt;

        if (playerTr == null || playerHealth == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) { playerTr = pc.transform; playerHealth = pc.GetComponent<Health>(); }
        }

        frameDt = dt;
        frameCanTarget = playerTr != null && (playerHealth == null || playerHealth.Current > 0f) && !ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode;
        frameDist = frameCanTarget ? Vector3.Distance(transform.position, playerTr.position) : 999f;
        frameHomeDist = Vector3.Distance(transform.position, homePos);

        if (rootBT == null) BuildBehaviourTree();
        rootBT.Evaluate();

        SnapToGround();
        UpdateAnim(dt);
        UpdateHpBar();
    }

    private readonly EldaraSmartMobSteering.SteeringState smartSteer = new EldaraSmartMobSteering.SteeringState();

    private void MoveToward(Vector3 target, float speed, float dt)
    {
        Vector3 dir = target - transform.position; dir.y = 0f;
        float d = dir.magnitude;
        if (d < 0.05f) { currentSpeed = 0f; return; }
        dir /= d;
        Vector3 actualDir = EldaraSmartMobSteering.StepGround2D(transform, smartSteer, dir, speed, dt, 0.58f, 0.95f, playerTr);
        FaceTarget(transform.position + (actualDir.sqrMagnitude > 0.001f ? actualDir : dir), dt * 9f);
        currentSpeed = speed;
    }

    private void FaceTarget(Vector3 target, float spd)
    {
        Vector3 dir = target - transform.position; dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), Mathf.Clamp01(spd));
    }

    private void SnapToGround()
    {
        Vector3 p = transform.position;
        Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(p.x, p.z, out float gy, out _);
        p.y = Mathf.Lerp(p.y, Mathf.Max(0.5f, gy), 0.35f);
        transform.position = p;
    }

    private void PerformStrike()
    {
        attackTimer = attackCooldown;
        attackAnimTimer = 0.40f;
        if (playerTr != null && playerHealth != null && frameCanTarget && frameDist <= attackRange * 1.25f)
            GoblinWildAI.ApplyDamageToPlayer(playerHealth, playerTr.position + Vector3.up * 1.0f, attackDamage, isPoison: true);
    }

    public void TakeDamage(float amount)
    {
        if (state == AIState.Dead || amount <= 0f) return;
        currentHealth -= amount;
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 1.2f,
            new Color(0.28f, 0.96f, 0.42f), new Color(0.32f, 0.22f, 0.12f), 10, 2.8f, 0.09f, 0.45f);
        if (currentHealth <= 0f) Die();
    }

    private void Die()
    {
        state = AIState.Dead;
        if (bodyCol != null) bodyCol.enabled = false;
        if (hpBarRoot != null) hpBarRoot.gameObject.SetActive(false);

        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 1.2f,
            new Color(0.28f, 0.98f, 0.46f), new Color(1.00f, 0.80f, 0.22f), isChief ? 30 : 16, 4.0f, 0.10f, 0.7f);

        if (Inventory.Instance != null)
        {
            if (isChief)
            {
                Inventory.Instance.Add("emerald", 2, showToast: false);
                Inventory.Instance.Add("gold_ingot", 3, showToast: false);
                HotbarHUD.AddExperience(120f);
                InventoryUI.ShowToast("<color=#58FF8A>Tetua Penjaga Rimba dikalahkan!</color> (+2 Zamrud, +3 Emas, +120 XP)");
            }
            else
            {
                Inventory.Instance.Add("emerald", 1, showToast: false);
                HotbarHUD.AddExperience(45f);
            }
        }
    }

    private void UpdateAnim(float dt)
    {
        float ratio = Mathf.Clamp01(currentSpeed / Mathf.Max(0.1f, chaseSpeed));
        walkCycle += dt * (2.2f + ratio * 7f);
        float sw = Mathf.Sin(walkCycle) * 30f * ratio;
        if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(sw, 0f, 0f);
        if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-sw, 0f, 0f);
        if (attackAnimTimer > 0f && rightArm != null)
            rightArm.localRotation = Quaternion.Euler(-110f * Mathf.Sin((1f - attackAnimTimer / 0.40f) * Mathf.PI), 0f, 0f);
        else
        {
            if (leftArm != null) leftArm.localRotation = Quaternion.Euler(-sw * 0.7f, 0f, 8f);
            if (rightArm != null) rightArm.localRotation = Quaternion.Euler(sw * 0.7f, 0f, -8f);
        }
    }

    private void BuildVisual(float s)
    {
        if (matSkin == null)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Texture2D woodTex = CreateTribalWoodTex(128);
            matSkin        = MakeMat(lit, "M_JGuard_Skin",    new Color(0.24f, 0.34f, 0.20f), 0.28f, 0.0f);
            matWoodArmor   = MakeMat(lit, "M_JGuard_Wood",    new Color(0.42f, 0.28f, 0.16f), 0.22f, 0.05f, null, woodTex);
            matLeather     = MakeMat(lit, "M_JGuard_Leather", new Color(0.24f, 0.15f, 0.09f), 0.25f, 0.0f);
            matLeafCloak   = MakeMat(lit, "M_JGuard_Leaf",    new Color(0.14f, 0.44f, 0.18f), 0.18f, 0.0f);
            matGoldMask    = MakeMat(lit, "M_JGuard_Gold",    new Color(0.94f, 0.74f, 0.20f), 0.80f, 0.86f);
            matObsidian    = MakeMat(lit, "M_JGuard_Obsid",   new Color(0.12f, 0.13f, 0.16f), 0.75f, 0.45f);
            matFeatherRed  = MakeMat(lit, "M_JGuard_FRed",    new Color(0.86f, 0.22f, 0.16f), 0.22f, 0.0f);
            matFeatherTeal = MakeMat(lit, "M_JGuard_FTeal",   new Color(0.16f, 0.78f, 0.56f), 0.25f, 0.0f);
            matEmeraldGem  = MakeMat(lit, "M_JGuard_Gem",     new Color(0.22f, 0.96f, 0.48f), 0.92f, 0.20f, new Color(0.18f, 0.88f, 0.42f) * 1.8f);
            matEyeGlow     = MakeMat(lit, "M_JGuard_Eye",     new Color(1.00f, 0.86f, 0.22f), 0.92f, 0.0f,  new Color(1.00f, 0.76f, 0.14f) * 3.2f);
        }

        modelRoot = new GameObject("JungleMob_Model").transform;
        modelRoot.SetParent(transform, false);
        modelRoot.localScale = Vector3.one * s;

        // 1. Kaki Artikulasi Tersambung Rapi (Paha + Lutut + Betis + Sepatu Kulit Rimba)
        leftLeg  = MakePivot(modelRoot, "LegL", new Vector3(-0.18f, 0.92f, 0f));
        BuildLegVisual(leftLeg);
        rightLeg = MakePivot(modelRoot, "LegR", new Vector3( 0.18f, 0.92f, 0f));
        BuildLegVisual(rightLeg);

        // 2. Pinggul, Rok Perang Suku Rimba, & Sabuk Emas Permata Zamrud
        Part(modelRoot, "Pelvis",     PrimitiveType.Capsule, new Vector3(0f, 0.96f, 0f), new Vector3(0.46f, 0.18f, 0.34f), matLeather);
        Part(modelRoot, "Belt",       PrimitiveType.Cylinder, new Vector3(0f, 1.03f, 0f), new Vector3(0.48f, 0.07f, 0.36f), matGoldMask);
        Part(modelRoot, "BeltGem",    PrimitiveType.Sphere,  new Vector3(0f, 1.03f, 0.19f), new Vector3(0.12f, 0.12f, 0.07f), matEmeraldGem);
        PartRot(modelRoot, "LoinFront", PrimitiveType.Cube, new Vector3(0f, 0.76f, 0.15f), new Vector3(0.24f, 0.38f, 0.05f), Quaternion.Euler(-8f, 0f, 0f), matLeafCloak);
        PartRot(modelRoot, "LoinBack",  PrimitiveType.Cube, new Vector3(0f, 0.76f, -0.15f), new Vector3(0.28f, 0.42f, 0.05f), Quaternion.Euler(8f, 0f, 0f), matLeafCloak);

        // 3. Dada Berotot + Zirah Kayu-Batu Ukir + Pelindung Bahu Berduri + Jubah Daun Rimba
        Part(modelRoot, "Waist",      PrimitiveType.Cylinder, new Vector3(0f, 1.18f, 0f), new Vector3(0.42f, 0.16f, 0.30f), matSkin);
        Part(modelRoot, "Chest",      PrimitiveType.Capsule,  new Vector3(0f, 1.44f, 0.02f), new Vector3(0.58f, 0.28f, 0.38f), matSkin);
        Part(modelRoot, "ChestPlate", PrimitiveType.Cube,     new Vector3(0f, 1.45f, 0.04f), new Vector3(0.52f, 0.36f, 0.34f), matWoodArmor);
        Part(modelRoot, "ChestTrim",  PrimitiveType.Cube,     new Vector3(0f, 1.56f, 0.21f), new Vector3(0.46f, 0.07f, 0.05f), matGoldMask);
        Part(modelRoot, "ChestGem",   PrimitiveType.Sphere,   new Vector3(0f, 1.42f, 0.22f), new Vector3(0.14f, 0.16f, 0.08f), matEmeraldGem);
        PartRot(modelRoot, "LeafCape", PrimitiveType.Cube, new Vector3(0f, 1.24f, -0.22f), new Vector3(0.54f, 0.74f, 0.05f), Quaternion.Euler(12f, 0f, 0f), matLeafCloak);

        // Pelindung bahu (Pauldrons) + paku tulang/emas
        for (int side = -1; side <= 1; side += 2)
        {
            PartRot(modelRoot, $"Pauldron_{side}", PrimitiveType.Sphere, new Vector3(side * 0.38f, 1.62f, 0.02f), new Vector3(0.30f, 0.22f, 0.30f), Quaternion.Euler(0f, 0f, -side * 18f), isChief ? matGoldMask : matWoodArmor);
            PartRot(modelRoot, $"Spike_{side}",    PrimitiveType.Capsule, new Vector3(side * 0.46f, 1.74f, 0.02f), new Vector3(0.05f, 0.14f, 0.05f), Quaternion.Euler(0f, 0f, -side * 38f), matGoldMask);
        }

        // 4. Leher + Kepala Bertopeng Suku Maya/Tiki Ukir + Mahkota Bulu Rimba
        Part(modelRoot, "Neck", PrimitiveType.Cylinder, new Vector3(0f, 1.74f, 0.02f), new Vector3(0.18f, 0.10f, 0.18f), matSkin);
        var head = MakePivot(modelRoot, "HeadGroup", new Vector3(0f, 1.92f, 0.04f));
        Part(head, "Cranium",  PrimitiveType.Sphere, new Vector3(0f, 0.04f, -0.02f), new Vector3(0.38f, 0.42f, 0.40f), matSkin);
        // Topeng kayu/emas ukir di depan wajah
        Material maskMat = isChief ? matGoldMask : matWoodArmor;
        Part(head, "MaskFace", PrimitiveType.Cube,   new Vector3(0f, 0.02f,  0.15f), new Vector3(0.36f, 0.44f, 0.12f), maskMat);
        Part(head, "MaskBrow", PrimitiveType.Cube,   new Vector3(0f, 0.16f,  0.21f), new Vector3(0.40f, 0.09f, 0.08f), matGoldMask);
        Part(head, "MaskNose", PrimitiveType.Cube,   new Vector3(0f, 0.00f,  0.23f), new Vector3(0.08f, 0.16f, 0.07f), matGoldMask);
        Part(head, "MaskJaw",  PrimitiveType.Cube,   new Vector3(0f, -0.15f, 0.20f), new Vector3(0.28f, 0.10f, 0.08f), matObsidian);
        Part(head, "EyeL",     PrimitiveType.Sphere, new Vector3(-0.09f, 0.08f, 0.22f), new Vector3(0.08f, 0.055f, 0.05f), matEyeGlow);
        Part(head, "EyeR",     PrimitiveType.Sphere, new Vector3( 0.09f, 0.08f, 0.22f), new Vector3(0.08f, 0.055f, 0.05f), matEyeGlow);

        // Mahkota bulu tropis (7 helai pada Tetua Rimba, 5 helai pada Pengintai)
        int feathers = isChief ? 7 : 5;
        for (int f = 0; f < feathers; f++)
        {
            float t = (f / (float)(feathers - 1)) * 2f - 1f;
            float ang = t * 52f;
            float len = (isChief ? 0.44f : 0.32f) * (1f - Mathf.Abs(t) * 0.25f);
            Material fMat = (f % 2 == 0) ? (isChief ? matFeatherRed : matFeatherTeal) : matLeafCloak;
            PartRot(head, $"Feather_{f}", PrimitiveType.Capsule,
                new Vector3(Mathf.Sin(ang * Mathf.Deg2Rad) * 0.24f, 0.28f + Mathf.Cos(ang * Mathf.Deg2Rad) * 0.12f, 0.06f),
                new Vector3(0.075f, len * 0.55f, 0.028f), Quaternion.Euler(-12f, 0f, -ang), fMat);
        }

        // 5. Lengan Kiri (dengan Perisai Kayu Suku Rimba berpermata Zamrud)
        leftArm = MakePivot(modelRoot, "ArmL", new Vector3(-0.38f, 1.56f, 0.02f));
        BuildArmVisual(leftArm, -1f);
        PartRot(leftArm, "ShieldBody", PrimitiveType.Cylinder, new Vector3(-0.14f, -0.58f, 0.16f), new Vector3(0.62f, 0.06f, 0.72f), Quaternion.Euler(0f, 0f, 90f), matWoodArmor);
        PartRot(leftArm, "ShieldRim",  PrimitiveType.Cylinder, new Vector3(-0.15f, -0.58f, 0.16f), new Vector3(0.42f, 0.07f, 0.48f), Quaternion.Euler(0f, 0f, 90f), matGoldMask);
        Part(leftArm,    "ShieldGem",  PrimitiveType.Sphere,   new Vector3(-0.20f, -0.58f, 0.16f), new Vector3(0.10f, 0.18f, 0.18f), matEmeraldGem);

        // 6. Lengan Kanan (memegang Tombak Perang Obsidian-Zamrud Rimba, bukan tongkat polos!)
        rightArm = MakePivot(modelRoot, "ArmR", new Vector3( 0.38f, 1.56f, 0.02f));
        BuildArmVisual(rightArm, 1f);
        PartRot(rightArm, "SpearShaft",  PrimitiveType.Cylinder, new Vector3(0.02f, -0.62f, 0.34f), new Vector3(0.048f, 0.88f, 0.048f), Quaternion.Euler(78f, 0f, 0f), matWoodArmor);
        PartRot(rightArm, "SpearWrap",   PrimitiveType.Cylinder, new Vector3(0.02f, -0.64f, 0.16f), new Vector3(0.064f, 0.16f, 0.064f), Quaternion.Euler(78f, 0f, 0f), matLeather);
        PartRot(rightArm, "SpearCollar", PrimitiveType.Cylinder, new Vector3(0.02f, -0.45f, 1.12f), new Vector3(0.088f, 0.08f, 0.088f), Quaternion.Euler(78f, 0f, 0f), matGoldMask);
        PartRot(rightArm, "SpearBlade",  PrimitiveType.Cube,     new Vector3(0.02f, -0.39f, 1.42f), new Vector3(0.045f, 0.20f, 0.52f),  Quaternion.Euler(12f, 0f, 0f), matObsidian);
        PartRot(rightArm, "SpearCore",   PrimitiveType.Cube,     new Vector3(0.02f, -0.40f, 1.38f), new Vector3(0.058f, 0.08f, 0.28f),  Quaternion.Euler(12f, 0f, 0f), matEmeraldGem);

        bodyCol = gameObject.AddComponent<CapsuleCollider>();
        bodyCol.center = new Vector3(0f, 1.15f * s, 0f);
        bodyCol.radius = 0.48f * s;
        bodyCol.height = 2.3f * s;

        BuildHpBar(s);
    }

    private static void BuildLegVisual(Transform legPivot)
    {
        Part(legPivot, "Thigh",  PrimitiveType.Capsule, new Vector3(0f, -0.22f, 0f), new Vector3(0.20f, 0.24f, 0.20f), matSkin);
        Part(legPivot, "Knee",   PrimitiveType.Sphere,  new Vector3(0f, -0.46f, 0.04f), new Vector3(0.18f, 0.15f, 0.18f), matWoodArmor);
        Part(legPivot, "Shin",   PrimitiveType.Capsule, new Vector3(0f, -0.68f, 0f), new Vector3(0.16f, 0.24f, 0.17f), matLeather);
        Part(legPivot, "Boot",   PrimitiveType.Cube,    new Vector3(0f, -0.88f, 0.05f), new Vector3(0.18f, 0.10f, 0.28f), matLeather);
    }

    private static void BuildArmVisual(Transform armPivot, float side)
    {
        Part(armPivot, "UpperArm", PrimitiveType.Capsule, new Vector3(side * 0.03f, -0.20f, 0f), new Vector3(0.17f, 0.22f, 0.17f), matSkin);
        Part(armPivot, "Bracer",   PrimitiveType.Cylinder, new Vector3(side * 0.03f, -0.48f, 0.04f), new Vector3(0.16f, 0.18f, 0.16f), matWoodArmor);
        Part(armPivot, "Hand",     PrimitiveType.Sphere,  new Vector3(side * 0.02f, -0.66f, 0.08f), new Vector3(0.14f, 0.14f, 0.15f), matSkin);
    }

    private static void PartRot(Transform p, string n, PrimitiveType t, Vector3 lp, Vector3 ls, Quaternion lr, Material m)
    {
        var g = GameObject.CreatePrimitive(t); g.name = n; g.transform.SetParent(p, false);
        g.transform.localPosition = lp; g.transform.localRotation = lr; g.transform.localScale = ls;
        Destroy(g.GetComponent<Collider>()); g.GetComponent<Renderer>().sharedMaterial = m;
    }

    private static Texture2D CreateTribalWoodTex(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var cols = new Color[size * size];
        Color dark = new Color(0.28f, 0.18f, 0.10f), light = new Color(0.56f, 0.38f, 0.22f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float grain = Mathf.PerlinNoise(x * 0.18f, y * 0.05f);
                float carve = Mathf.Sin((x / (float)size) * Mathf.PI * 8f) * 0.12f;
                cols[y * size + x] = Color.Lerp(dark, light, Mathf.Clamp01(grain + carve));
            }
        tex.SetPixels(cols);
        tex.Apply(true, true);
        return tex;
    }

    private void BuildHpBar(float s)
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        if (unlit == null) return;
        hpBarRoot = new GameObject("HpBarRoot").transform;
        hpBarRoot.SetParent(transform, false);
        hpBarRoot.localPosition = new Vector3(0f, 2.6f * s, 0f);

        var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
        bg.transform.SetParent(hpBarRoot, false);
        bg.transform.localScale = new Vector3(1.15f, 0.13f, 1f);
        Destroy(bg.GetComponent<Collider>());
        var bgM = new Material(unlit); bgM.color = new Color(0.06f, 0.08f, 0.06f, 0.85f);
        if (bgM.HasProperty("_BaseColor")) bgM.SetColor("_BaseColor", bgM.color);
        bg.GetComponent<Renderer>().sharedMaterial = bgM;

        var fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
        fill.transform.SetParent(hpBarRoot, false);
        fill.transform.localPosition = new Vector3(0f, 0f, -0.01f);
        fill.transform.localScale = new Vector3(1.08f, 0.09f, 1f);
        Destroy(fill.GetComponent<Collider>());
        var fM = new Material(unlit); fM.color = new Color(0.28f, 0.96f, 0.44f);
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
        hpBarFill.localScale = new Vector3(1.08f * r, 0.09f, 1f);
        hpBarFill.localPosition = new Vector3(-0.54f * (1f - r), 0f, -0.01f);
    }

    private static Transform MakePivot(Transform p, string n, Vector3 lp)
    {
        var g = new GameObject(n).transform; g.SetParent(p, false); g.localPosition = lp; return g;
    }

    private static void Part(Transform p, string n, PrimitiveType t, Vector3 lp, Vector3 ls, Material m)
    {
        var g = GameObject.CreatePrimitive(t); g.name = n; g.transform.SetParent(p, false);
        g.transform.localPosition = lp; g.transform.localScale = ls;
        Destroy(g.GetComponent<Collider>()); g.GetComponent<Renderer>().sharedMaterial = m;
    }

    private static Material MakeMat(Shader sh, string n, Color c, float sm, float mt, Color? em = null, Texture2D tex = null)
    {
        var m = new Material(sh) { name = n };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); m.color = c;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", sm);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", mt);
        if (tex != null) { if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex); m.mainTexture = tex; }
        if (em.HasValue) { m.EnableKeyword("_EMISSION"); if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", em.Value); }
        return m;
    }
}

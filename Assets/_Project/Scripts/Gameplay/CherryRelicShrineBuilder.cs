using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Eldara;
using Eldara.AI.BehaviourTree;

/// <summary>
/// Kuil Suci Relic Sakura HD (Sederhana &amp; Elegan) di Bioma Cherry Grove (-215, 545):
/// - Paviliun kuil Jepang sederhana 2-tingkat menapak presisi di tanah (tangga 4 sisi, 4 pilar merah vermilion,
///   atap limas gelap berlapis berujung emas, gerbang Torii mini di depan, 4 Lentera Batu Toro, &amp; Altar Relic Sakura).
/// - Saat pemain mendekat (&lt;= 26m), 4 Penjaga Mob Jahat Baru HD ("Ksatria Ronin Sakura Terkutuk":
///   1 Komandan Ronin Sakura Mini-Boss + 3 Penjaga Ronin Sakura) muncul melindungi Relic Sakura!
/// - Semua penjaga menggunakan Behaviour Tree (Eldara.AI.BehaviourTree), HostileMobBase, &amp; IDamageable.
/// </summary>
public class CherryRelicShrineBuilder : MonoBehaviour
{
    public const string RootName = "--- CHERRY RELIC SHRINE ---";
    public static readonly Vector2 ShrinePosXZ = new Vector2(-295f, 485f);

    private static CherryRelicShrineBuilder instance;
    private Transform shrineRoot;
    private Vector3 shrineCenter;
    private bool guardiansSpawned;

    // Spawner mob jahat berkeliaran di seluruh Bioma Cherry Grove
    private readonly List<SakuraSamuraiGuardianAI> roamingMobs = new List<SakuraSamuraiGuardianAI>(10);
    private PlayerController cachedPlayer;
    private float roamSpawnTimer = 2.0f;
    private int roamCounter;
    private const int MaxRoamingMobs = 8;

    // Material HD Kuil Sakura
    private Material matStoneBase, matStoneTrim, matVermilion, matDarkWood, matSlateRoof, matGold, matLanternGlow, matSakuraGlow;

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
        if (GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName) == null) return;
        if (instance != null || GameObject.Find(RootName) != null) return;

        var go = new GameObject(RootName);
        instance = go.AddComponent<CherryRelicShrineBuilder>();
        instance.BuildShrine();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    public static float SampleActualGroundY(float x, float z, float maxY = 150f)
    {
        var hits = Physics.RaycastAll(new Vector3(x, maxY, z), Vector3.down, maxY + 120f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = float.MinValue;
        for (int i = 0; i < hits.Length; i++)
        {
            var col = hits[i].collider;
            if (col == null) continue;
            // Abaikan CapsuleCollider (mob, player, batang pohon) agar tidak pernah spawn/berdiri di atas kepala mob atau pohon!
            if (col is CapsuleCollider) continue;
            if (col.GetComponentInParent<HostileMobBase>() != null || col.GetComponentInParent<PlayerController>() != null) continue;
            if (hits[i].point.y > bestY) bestY = hits[i].point.y;
        }
        if (bestY > float.MinValue + 1f) return bestY;

        SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float sy, out _);
        return sy;
    }

    private void BuildShrine()
    {
        CreateShrineMaterials();

        float gy = SampleActualGroundY(ShrinePosXZ.x, ShrinePosXZ.y);
        shrineCenter = new Vector3(ShrinePosXZ.x, gy, ShrinePosXZ.y);
        // Posisikan root utama langsung di titik kuil agar /structure tp & /structure locate tepat di depan Kuil!
        transform.position = shrineCenter;

        shrineRoot = new GameObject("Sakura_RelicShrine_HD").transform;
        shrineRoot.SetParent(transform, false);
        shrineRoot.localPosition = Vector3.zero;

        // 1. Fondasi batu dalam agar tidak pernah melayang di lereng bukit
        Box(shrineRoot, "Foundation_Deep", new Vector3(0f, -2.2f, 0f), new Vector3(11.4f, 4.4f, 11.4f), Quaternion.identity, matStoneBase, true);

        // 2. Podium Batu 2-Tingkat dengan Tangga Keliling 4 Sisi (mudah dinaiki dari segala arah)
        Box(shrineRoot, "Step_Tier1", new Vector3(0f, 0.16f, 0f), new Vector3(11.0f, 0.32f, 11.0f), Quaternion.identity, matStoneTrim, true);
        Box(shrineRoot, "Step_Tier2", new Vector3(0f, 0.48f, 0f), new Vector3(9.4f,  0.32f, 9.4f),  Quaternion.identity, matStoneBase, true);
        Box(shrineRoot, "Floor_Deck", new Vector3(0f, 0.78f, 0f), new Vector3(8.0f,  0.28f, 8.0f),  Quaternion.identity, matStoneTrim, true);

        // Lis pinggir emas-merah di tepi lantai kuil
        Box(shrineRoot, "Deck_Trim_N", new Vector3(0f, 0.94f,  3.95f), new Vector3(8.1f, 0.08f, 0.14f), Quaternion.identity, matVermilion, false);
        Box(shrineRoot, "Deck_Trim_S", new Vector3(0f, 0.94f, -3.95f), new Vector3(8.1f, 0.08f, 0.14f), Quaternion.identity, matVermilion, false);
        Box(shrineRoot, "Deck_Trim_E", new Vector3( 3.95f, 0.94f, 0f), new Vector3(0.14f, 0.08f, 8.1f), Quaternion.identity, matVermilion, false);
        Box(shrineRoot, "Deck_Trim_W", new Vector3(-3.95f, 0.94f, 0f), new Vector3(0.14f, 0.08f, 8.1f), Quaternion.identity, matVermilion, false);

        // 3. 4 Pilar Merah Vermilion dengan Alas Batu & Cincin Emas
        Vector2[] pillars = { new Vector2(-3.1f, -3.1f), new Vector2(3.1f, -3.1f), new Vector2(-3.1f, 3.1f), new Vector2(3.1f, 3.1f) };
        for (int i = 0; i < pillars.Length; i++)
        {
            float px = pillars[i].x, pz = pillars[i].y;
            Box(shrineRoot, $"Pillar_Base_{i}", new Vector3(px, 1.15f, pz), new Vector3(0.84f, 0.46f, 0.84f), Quaternion.identity, matStoneBase, true);
            Cyl(shrineRoot, $"Pillar_Shaft_{i}", new Vector3(px, 3.30f, pz), new Vector3(0.46f, 1.95f, 0.46f), matVermilion, true);
            Box(shrineRoot, $"Pillar_GoldLow_{i}", new Vector3(px, 1.44f, pz), new Vector3(0.56f, 0.12f, 0.56f), Quaternion.identity, matGold, false);
            Box(shrineRoot, $"Pillar_GoldTop_{i}", new Vector3(px, 5.05f, pz), new Vector3(0.62f, 0.16f, 0.62f), Quaternion.identity, matGold, false);
        }

        // Balok pengikat atas (Nuki) & bingkai atap kayu gelap
        Box(shrineRoot, "Beam_N", new Vector3(0f, 5.15f,  3.1f), new Vector3(7.2f, 0.34f, 0.34f), Quaternion.identity, matVermilion, false);
        Box(shrineRoot, "Beam_S", new Vector3(0f, 5.15f, -3.1f), new Vector3(7.2f, 0.34f, 0.34f), Quaternion.identity, matVermilion, false);
        Box(shrineRoot, "Beam_E", new Vector3( 3.1f, 5.15f, 0f), new Vector3(0.34f, 0.34f, 7.2f), Quaternion.identity, matVermilion, false);
        Box(shrineRoot, "Beam_W", new Vector3(-3.1f, 5.15f, 0f), new Vector3(0.34f, 0.34f, 7.2f), Quaternion.identity, matVermilion, false);

        // 4. Atap Paviliun Jepang Berlapis (Sederhana, Rapi & HD)
        Box(shrineRoot, "Roof_UnderEave", new Vector3(0f, 5.46f, 0f), new Vector3(9.4f, 0.22f, 9.4f), Quaternion.identity, matDarkWood, false);
        Box(shrineRoot, "Roof_Tier1",     new Vector3(0f, 5.76f, 0f), new Vector3(9.8f, 0.38f, 9.8f), Quaternion.identity, matSlateRoof, false);
        Box(shrineRoot, "Roof_Trim1",     new Vector3(0f, 5.98f, 0f), new Vector3(8.5f, 0.14f, 8.5f), Quaternion.identity, matVermilion, false);
        Box(shrineRoot, "Roof_Tier2",     new Vector3(0f, 6.26f, 0f), new Vector3(7.4f, 0.42f, 7.4f), Quaternion.identity, matSlateRoof, false);
        Box(shrineRoot, "Roof_Tier3",     new Vector3(0f, 6.66f, 0f), new Vector3(5.0f, 0.40f, 5.0f), Quaternion.identity, matSlateRoof, false);
        Box(shrineRoot, "Roof_Cap",       new Vector3(0f, 7.02f, 0f), new Vector3(2.4f, 0.32f, 2.4f), Quaternion.identity, matDarkWood, false);
        Box(shrineRoot, "Roof_GoldRidge", new Vector3(0f, 7.26f, 0f), new Vector3(1.1f, 0.20f, 1.1f), Quaternion.identity, matGold, false);
        Sphere(shrineRoot, "Roof_Finial", new Vector3(0f, 7.66f, 0f), new Vector3(0.54f, 0.66f, 0.54f), matSakuraGlow);
        // Pilar cahaya suci pink tipis menjulang ke langit agar Kuil Relic Sakura mudah terlihat dari kejauhan
        Cyl(shrineRoot, "Shrine_SkyBeacon", new Vector3(0f, 22f, 0f), new Vector3(0.24f, 14.5f, 0.24f), matSakuraGlow, false);

        // 5. Gerbang Torii Mini di depan tangga selatan (Z = -6.8)
        var torii = new GameObject("Shrine_FrontTorii").transform;
        torii.SetParent(shrineRoot, false);
        torii.localPosition = new Vector3(0f, 0f, -6.8f);
        Box(torii, "TBase_L",  new Vector3(-2.1f, 0.25f, 0f), new Vector3(0.68f, 0.56f, 0.68f), Quaternion.identity, matStoneBase, true);
        Box(torii, "TBase_R",  new Vector3( 2.1f, 0.25f, 0f), new Vector3(0.68f, 0.56f, 0.68f), Quaternion.identity, matStoneBase, true);
        Cyl(torii, "TPost_L",  new Vector3(-2.1f, 2.35f, 0f), new Vector3(0.36f, 2.05f, 0.36f), matVermilion, true);
        Cyl(torii, "TPost_R",  new Vector3( 2.1f, 2.35f, 0f), new Vector3(0.36f, 2.05f, 0.36f), matVermilion, true);
        Box(torii, "TNuki",    new Vector3( 0.0f, 3.70f, 0f), new Vector3(5.4f,  0.28f, 0.32f), Quaternion.identity, matVermilion, false);
        Box(torii, "TKasagi",  new Vector3( 0.0f, 4.50f, 0f), new Vector3(6.2f,  0.34f, 0.56f), Quaternion.identity, matVermilion, false);
        Box(torii, "TRoofTop", new Vector3( 0.0f, 4.74f, 0f), new Vector3(6.5f,  0.18f, 0.66f), Quaternion.identity, matDarkWood, false);
        Box(torii, "TPlaque",  new Vector3( 0.0f, 4.10f, 0f), new Vector3(0.62f, 0.68f, 0.18f), Quaternion.identity, matGold, false);

        // 6. 4 Lentera Batu Jepang (Toro) di sudut luar podium
        Vector2[] lanterns = { new Vector2(-4.8f, -4.8f), new Vector2(4.8f, -4.8f), new Vector2(-4.8f, 4.8f), new Vector2(4.8f, 4.8f) };
        for (int i = 0; i < lanterns.Length; i++)
        {
            var toro = new GameObject($"Shrine_Toro_{i}").transform;
            toro.SetParent(shrineRoot, false);
            toro.localPosition = new Vector3(lanterns[i].x, 0.32f, lanterns[i].y);
            Box(toro, "Foot",  new Vector3(0f, 0.20f, 0f), new Vector3(0.76f, 0.40f, 0.76f), Quaternion.identity, matStoneBase, true);
            Cyl(toro, "Shaft", new Vector3(0f, 0.90f, 0f), new Vector3(0.30f, 0.55f, 0.30f), matStoneTrim, false);
            Box(toro, "Lamp",  new Vector3(0f, 1.66f, 0f), new Vector3(0.42f, 0.42f, 0.42f), Quaternion.identity, matLanternGlow, false);
            Box(toro, "Roof",  new Vector3(0f, 2.02f, 0f), new Vector3(0.92f, 0.24f, 0.92f), Quaternion.Euler(0f, 45f, 0f), matSlateRoof, false);

            var lGo = new GameObject("ToroLight");
            lGo.transform.SetParent(toro, false);
            lGo.transform.localPosition = new Vector3(0f, 1.72f, 0f);
            var l = lGo.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1.0f, 0.72f, 0.82f); l.intensity = 2.6f; l.range = 14f; l.shadows = LightShadows.None;
        }

        // 7. Altar Tengah & Relic Sakura Interaktif ("relic_sakura")
        Box(shrineRoot, "Altar_Base",   new Vector3(0f, 1.18f, 0f), new Vector3(2.2f, 0.52f, 2.2f), Quaternion.identity, matStoneBase, true);
        Box(shrineRoot, "Altar_Column", new Vector3(0f, 1.72f, 0f), new Vector3(1.35f, 0.58f, 1.35f), Quaternion.identity, matStoneTrim, true);
        Box(shrineRoot, "Altar_Top",    new Vector3(0f, 2.08f, 0f), new Vector3(1.55f, 0.14f, 1.55f), Quaternion.identity, matGold, false);

        var relicGo = new GameObject("SakuraRelic_Pickup");
        relicGo.transform.SetParent(shrineRoot, false);
        relicGo.transform.localPosition = new Vector3(0f, 2.95f, 0f);
        var pickup = relicGo.AddComponent<SakuraRelicPickup>();
        pickup.BuildVisuals(matSakuraGlow, matGold);

        Debug.Log($"<color=#FF88CC>[CherryRelicShrine] Kuil Suci Relic Sakura HD terpasang di ({shrineCenter.x:F0}, {shrineCenter.y:F1}, {shrineCenter.z:F0})!</color>");
    }

    private void Update()
    {
        if (cachedPlayer == null) cachedPlayer = FindFirstObjectByType<PlayerController>();
        if (cachedPlayer == null) return;

        // 1. Trigger 4 Penjaga Kuil saat pemain mendekati Kuil Suci Relic Sakura (<= 26m)
        if (!guardiansSpawned && shrineRoot != null)
        {
            float distSq = (cachedPlayer.transform.position - shrineCenter).sqrMagnitude;
            if (distSq <= 26f * 26f)
            {
                guardiansSpawned = true;
                SpawnSakuraGuardians();
            }
        }

        // 2. Spawner mob jahat Ronin Sakura berkeliaran di seluruh Bioma Cherry Grove
        roamSpawnTimer -= Time.deltaTime;
        if (roamSpawnTimer <= 0f)
        {
            roamSpawnTimer = 4.5f;
            MaintainRoamingCherryMobs(cachedPlayer.transform.position);
        }
    }

    private void MaintainRoamingCherryMobs(Vector3 playerPos)
    {
        for (int i = roamingMobs.Count - 1; i >= 0; i--)
        {
            var m = roamingMobs[i];
            if (m == null || m.IsMobDead)
            {
                roamingMobs.RemoveAt(i);
                continue;
            }
            if ((m.transform.position - playerPos).sqrMagnitude > 105f * 105f)
            {
                Destroy(m.gameObject);
                roamingMobs.RemoveAt(i);
            }
        }

        if (SmoothMinecraftWorldGenerator.ClassifyBiome(playerPos.x, playerPos.z) != SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove)
            return;

        if (roamingMobs.Count >= MaxRoamingMobs) return;

        int toSpawn = Mathf.Min(2, MaxRoamingMobs - roamingMobs.Count);
        for (int s = 0; s < toSpawn; s++)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(22f, 48f);
                float sx = playerPos.x + Mathf.Cos(ang) * dist;
                float sz = playerPos.z + Mathf.Sin(ang) * dist;

                if (SmoothMinecraftWorldGenerator.ClassifyBiome(sx, sz) != SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove) continue;
                if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(sx, sz, 6f)) continue;
                if (SmoothMinecraftWorldGenerator.IsInsideOceanWater(sx, sz, 10f)) continue;
                if (Vector2.Distance(new Vector2(sx, sz), ShrinePosXZ) < 16f) continue;

                float sy = SampleActualGroundY(sx, sz);
                if (sy < 0.8f) continue;

                Vector3 spawnPos = new Vector3(sx, sy, sz);
                bool commander = (roamCounter % 6 == 5);
                roamCounter++;

                var mob = SakuraSamuraiGuardianAI.Spawn(isCommander: commander, idx: 100 + roamCounter, worldPos: spawnPos, homeAnchor: spawnPos, parent: transform);
                roamingMobs.Add(mob);
                break;
            }
        }
    }

    private void SpawnSakuraGuardians()
    {
        Vector2[] offsets =
        {
            new Vector2( 0.0f, -9.2f), // Komandan Ronin Sakura di depan Gerbang Torii
            new Vector2(-7.8f,  0.5f), // Penjaga kiri
            new Vector2( 7.8f,  0.5f), // Penjaga kanan
            new Vector2( 0.0f,  8.2f), // Penjaga belakang
        };

        for (int i = 0; i < offsets.Length; i++)
        {
            float sx = shrineCenter.x + offsets[i].x;
            float sz = shrineCenter.z + offsets[i].y;
            float sy = SampleActualGroundY(sx, sz);
            Vector3 pos = new Vector3(sx, sy, sz);

            SakuraSamuraiGuardianAI.Spawn(isCommander: i == 0, idx: i, worldPos: pos, homeAnchor: shrineCenter, parent: transform);
            EldaraGameplayFx.SpawnBurst(pos + Vector3.up * 1.2f,
                new Color(1.00f, 0.42f, 0.74f), new Color(0.98f, 0.82f, 0.34f), 18, 3.6f, 0.11f, 0.7f);
        }

        InventoryUI.ShowToast("<color=#FF7AC6>⚔ KOMANDAN & PENJAGA RONIN SAKURA MUNCUL MELINDUNGI KUIL RELIC!</color>");
    }

    private void CreateShrineMaterials()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (lit == null) return;

        Texture2D stoneTex = MakeStoneTex(128, new Color(0.42f, 0.43f, 0.45f), new Color(0.56f, 0.58f, 0.56f));
        Texture2D woodTex  = MakeWoodTex(128, new Color(0.20f, 0.12f, 0.10f), new Color(0.32f, 0.19f, 0.15f));

        matStoneBase   = MakeMat(lit, "M_SakuraShrine_StoneBase",  new Color(0.46f, 0.47f, 0.49f), 0.18f, 0.05f, null, stoneTex);
        matStoneTrim   = MakeMat(lit, "M_SakuraShrine_StoneTrim",  new Color(0.64f, 0.63f, 0.62f), 0.22f, 0.05f, null, stoneTex);
        matVermilion   = MakeMat(lit, "M_SakuraShrine_Vermilion",  new Color(0.76f, 0.14f, 0.13f), 0.36f, 0.08f, null, woodTex);
        matDarkWood    = MakeMat(lit, "M_SakuraShrine_DarkWood",   new Color(0.18f, 0.12f, 0.11f), 0.24f, 0.06f, null, woodTex);
        matSlateRoof   = MakeMat(lit, "M_SakuraShrine_SlateRoof",  new Color(0.16f, 0.18f, 0.25f), 0.34f, 0.18f, null, stoneTex);
        matGold        = MakeMat(lit, "M_SakuraShrine_Gold",       new Color(0.95f, 0.76f, 0.24f), 0.74f, 0.72f);
        matLanternGlow = MakeMat(lit, "M_SakuraShrine_Lantern",    new Color(1.00f, 0.86f, 0.76f), 0.82f, 0.00f, new Color(1.00f, 0.72f, 0.76f) * 2.8f);
        matSakuraGlow  = MakeMat(lit, "M_SakuraShrine_RelicGlow",  new Color(1.00f, 0.56f, 0.82f), 0.88f, 0.15f, new Color(1.00f, 0.44f, 0.78f) * 3.2f);
    }

    private static Texture2D MakeStoneTex(int sz, Color a, Color b)
    {
        var t = new Texture2D(sz, sz, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var c = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.14f + 5f, y * 0.14f + 5f) * 0.7f +
                          Mathf.PerlinNoise(x * 0.42f, y * 0.42f) * 0.3f;
                c[y * sz + x] = Color.Lerp(a, b, n);
            }
        t.SetPixels(c); t.Apply(true, true);
        return t;
    }

    private static Texture2D MakeWoodTex(int sz, Color a, Color b)
    {
        var t = new Texture2D(sz, sz, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var c = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float g = Mathf.PerlinNoise(x * 0.08f, y * 0.48f);
                c[y * sz + x] = Color.Lerp(a, b, g);
            }
        t.SetPixels(c); t.Apply(true, true);
        return t;
    }

    private static void Box(Transform p, string n, Vector3 lp, Vector3 ls, Quaternion lr, Material m, bool col)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; g.transform.SetParent(p, false);
        g.transform.localPosition = lp; g.transform.localRotation = lr; g.transform.localScale = ls;
        g.GetComponent<Renderer>().sharedMaterial = m;
        if (!col) Destroy(g.GetComponent<Collider>());
    }

    private static void Cyl(Transform p, string n, Vector3 lp, Vector3 ls, Material m, bool col)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); g.name = n; g.transform.SetParent(p, false);
        g.transform.localPosition = lp; g.transform.localScale = ls;
        g.GetComponent<Renderer>().sharedMaterial = m;
        Destroy(g.GetComponent<Collider>());
        if (col) g.AddComponent<MeshCollider>();
    }

    private static void Sphere(Transform p, string n, Vector3 lp, Vector3 ls, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); g.name = n; g.transform.SetParent(p, false);
        g.transform.localPosition = lp; g.transform.localScale = ls;
        Destroy(g.GetComponent<Collider>());
        g.GetComponent<Renderer>().sharedMaterial = m;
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

/// <summary>Altar Relic Sakura Interaktif ([E] Ambil Relic Sakura -> masuk Inventory "relic_sakura").</summary>
public class SakuraRelicPickup : Interactable
{
    private Transform crystalPivot, ringPivotA, ringPivotB;
    private Light glowLight;
    private bool collected;
    private float phase;

    private static string GetKey()
    {
        string wid = EldaraWorldStore.ActiveWorld != null && !string.IsNullOrEmpty(EldaraWorldStore.ActiveWorld.id)
            ? EldaraWorldStore.ActiveWorld.id : "default";
        return $"Eldara_RelicSakura_{wid}_Collected";
    }

    public void BuildVisuals(Material sakuraGlow, Material goldMat)
    {
        var box = gameObject.AddComponent<BoxCollider>();
        box.size = new Vector3(2.8f, 3.2f, 2.8f);

        crystalPivot = new GameObject("RelicCrystal").transform;
        crystalPivot.SetParent(transform, false);

        // Inti kristal bunga sakura 5 kelopak bercahaya
        var core = GameObject.CreatePrimitive(PrimitiveType.Cube);
        core.transform.SetParent(crystalPivot, false);
        core.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
        core.transform.localScale = new Vector3(0.46f, 0.72f, 0.46f);
        Destroy(core.GetComponent<Collider>());
        core.GetComponent<Renderer>().sharedMaterial = sakuraGlow;

        for (int i = 0; i < 5; i++)
        {
            float a = i * Mathf.PI * 2f / 5f;
            var petal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            petal.transform.SetParent(crystalPivot, false);
            petal.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.34f, 0f, Mathf.Sin(a) * 0.34f);
            petal.transform.localScale = new Vector3(0.24f, 0.14f, 0.24f);
            Destroy(petal.GetComponent<Collider>());
            petal.GetComponent<Renderer>().sharedMaterial = sakuraGlow;
        }

        // 2 Cincin orbit emas
        ringPivotA = BuildOrbitRing("OrbitRing_A", 0.72f, goldMat);
        ringPivotB = BuildOrbitRing("OrbitRing_B", 0.92f, sakuraGlow);

        var lGo = new GameObject("RelicLight");
        lGo.transform.SetParent(transform, false);
        glowLight = lGo.AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.color = new Color(1.00f, 0.52f, 0.80f);
        glowLight.intensity = 3.8f;
        glowLight.range = 14f;
        glowLight.shadows = LightShadows.None;

        collected = PlayerPrefs.GetInt(GetKey(), 0) == 1;
        ApplyState();
    }

    private Transform BuildOrbitRing(string name, float radius, Material mat)
    {
        var pivot = new GameObject(name).transform;
        pivot.SetParent(transform, false);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 2f / 8f;
            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.transform.SetParent(pivot, false);
            seg.transform.localPosition = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            seg.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
            seg.transform.localScale = new Vector3(0.06f, 0.06f, radius * 0.62f);
            Destroy(seg.GetComponent<Collider>());
            seg.GetComponent<Renderer>().sharedMaterial = mat;
        }
        return pivot;
    }

    private void Update()
    {
        if (collected) return;
        float dt = Time.deltaTime;
        phase += dt;
        if (crystalPivot != null)
        {
            crystalPivot.localPosition = Vector3.up * (Mathf.Sin(phase * 2.4f) * 0.18f);
            crystalPivot.Rotate(0f, 52f * dt, 0f, Space.Self);
        }
        if (ringPivotA != null) ringPivotA.Rotate(22f * dt, -46f * dt, 14f * dt, Space.Self);
        if (ringPivotB != null) ringPivotB.Rotate(-18f * dt, 38f * dt, -24f * dt, Space.Self);
    }

    private void ApplyState()
    {
        if (crystalPivot != null) crystalPivot.gameObject.SetActive(!collected);
        if (ringPivotA != null) ringPivotA.gameObject.SetActive(!collected);
        if (ringPivotB != null) ringPivotB.gameObject.SetActive(!collected);
        if (glowLight != null) glowLight.enabled = !collected;
        prompt = collected ? "Altar Relic Sakura (Sudah Diambil)" : "Tekan E untuk mengambil Relic Sakura";
    }

    public override void Interact(PlayerController player)
    {
        if (collected) return;
        collected = true;
        PlayerPrefs.SetInt(GetKey(), 1);
        PlayerPrefs.Save();
        ApplyState();

        EldaraGameplayFx.SpawnBurst(transform.position,
            new Color(1.00f, 0.52f, 0.80f), new Color(1.00f, 0.86f, 0.30f), 44, 5.4f, 0.14f, 1.0f);

        if (Inventory.Instance != null)
        {
            Inventory.Instance.Add("relic_sakura", 1, showToast: false);
            Inventory.Instance.Add("gold_ingot", 4, showToast: false);
            Inventory.Instance.Add("iron_ingot", 4, showToast: false);
        }
        HotbarHUD.AddExperience(280f);
        InventoryUI.ShowToast("<color=#FF88CC>✿ RELIC SAKURA BERHASIL DIAMBIL!</color> (+1 Relic Sakura, +4 Emas, +4 Besi, +280 XP)");
    }
}

/// <summary>
/// Mob Jahat Baru HD: Ksatria Ronin Sakura Terkutuk (Penjaga &amp; Komandan Mini-Boss Kuil Relic Sakura).
/// - Model 3D HD multi-bagian: Helm Kabuto + tanduk bulan sabit emas, topeng Oni bermata menyala,
///   zirah Samurai obsidian-merah berlapis (Do, Sode, Kusazuri), jubah merah (Komandan), &amp; Katana Sakura bercahaya.
/// - Menggunakan Behaviour Tree (Eldara.AI.BehaviourTree), serangan jarak dekat Katana + gelombang tebasan energi Sakura!
/// </summary>
public class SakuraSamuraiGuardianAI : HostileMobBase, IDamageable
{
    public bool isCommander;
    public float maxHealth = 95f;
    public float chaseSpeed = 4.6f;
    public float attackRange = 2.6f;
    public float attackDamage = 13f;
    public float attackCooldown = 1.25f;

    [Header("Status Behaviour Tree (Debug)")]
    [SerializeField] private string currentActiveBranch = "PatrolShrine";

    private enum AIState { Patrol, Chase, Attack, Returning, Dead }
    private AIState state = AIState.Patrol;
    public override bool IsMobDead => state == AIState.Dead;

    private BTNode rootBT;
    private Vector3 homePos;
    private Vector3 patrolTarget;
    private float patrolWait;
    private Transform playerTr;
    private Health playerHealth;
    private CapsuleCollider bodyCol;
    private Transform modelRoot, leftArm, rightArm, leftLeg, rightLeg, capePivot, hpBarRoot, hpBarFill;

    private float currentHealth, attackTimer, waveCooldown, attackAnimTimer, deathTimer, walkCycle, currentSpeed;
    private float frameDt, frameDist, frameHomeDist;
    private bool frameCanTarget;

    private static Material matObsidianArmor, matCrimsonLacquer, matGoldTrim, matDarkCloth, matSteelBlade, matSakuraEdge, matEyeGlow, matMaskDark;

    public static SakuraSamuraiGuardianAI Spawn(bool isCommander, int idx, Vector3 worldPos, Vector3 homeAnchor, Transform parent)
    {
        var go = new GameObject(isCommander ? "Sakura_RoninCommander_HD" : $"Sakura_RoninGuardian_HD_{idx}");
        go.transform.SetParent(parent, true);
        go.transform.position = worldPos;
        var ai = go.AddComponent<SakuraSamuraiGuardianAI>();
        ai.isCommander = isCommander;
        ai.homePos = homeAnchor;
        ai.maxHealth = isCommander ? 185f : 95f;
        ai.chaseSpeed = isCommander ? 4.8f : 4.4f;
        ai.attackDamage = isCommander ? 17f : 12f;
        ai.attackRange = isCommander ? 3.0f : 2.5f;
        ai.Init();
        return ai;
    }

    private void Init()
    {
        currentHealth = maxHealth;
        if (homePos == Vector3.zero) homePos = transform.position;
        patrolTarget = transform.position;
        waveCooldown = Random.Range(2.5f, 4.5f);

        float s = isCommander ? 1.24f : 1.04f;
        bodyCol = gameObject.AddComponent<CapsuleCollider>();
        bodyCol.center = new Vector3(0f, 1.02f * s, 0f);
        bodyCol.radius = 0.44f * s;
        bodyCol.height = 2.05f * s;

        BuildSamuraiModel(s);
        BuildHpBar(s);
        BuildBehaviourTree();
    }

    private void BuildBehaviourTree()
    {
        rootBT = new BTSelector(
            // 1. Tebasan Katana Jarak Dekat
            new BTSequence(
                new BTCondition(() => frameCanTarget && frameDist <= attackRange),
                new BTAction(() =>
                {
                    currentActiveBranch = "MeleeKatanaSlash";
                    state = AIState.Attack;
                    currentSpeed = 0f;
                    Face(playerTr.position, frameDt, 11f);
                    if (attackTimer <= 0f)
                    {
                        PerformMeleeSlash();
                        attackTimer = attackCooldown;
                    }
                    return NodeState.SUCCESS;
                })),

            // 2. Gelombang Tebasan Energi Sakura (Jarak Menengah 6.5m - 16.5m)
            new BTSequence(
                new BTCondition(() => frameCanTarget && frameDist >= 6.5f && frameDist <= 16.5f && waveCooldown <= 0f),
                new BTAction(() =>
                {
                    currentActiveBranch = "RangedSakuraSlashWave";
                    state = AIState.Attack;
                    currentSpeed = 0f;
                    Face(playerTr.position, frameDt, 12f);
                    FireSakuraSlashWave();
                    waveCooldown = isCommander ? 4.2f : 5.8f;
                    attackAnimTimer = 0.42f;
                    return NodeState.SUCCESS;
                })),

            // 3. Kejar Penyusup di Sekitar Kuil
            new BTSequence(
                new BTCondition(() => frameCanTarget && frameDist <= 28f && frameHomeDist <= 38f),
                new BTAction(() =>
                {
                    currentActiveBranch = "ChaseIntruder";
                    state = AIState.Chase;
                    MoveToward(playerTr.position, chaseSpeed, frameDt);
                    return NodeState.RUNNING;
                })),

            // 4. Kembali Menjaga Kuil jika terlalu jauh
            new BTSequence(
                new BTCondition(() => frameHomeDist > 16f),
                new BTAction(() =>
                {
                    currentActiveBranch = "ReturnToShrine";
                    state = AIState.Returning;
                    MoveToward(homePos, chaseSpeed * 0.78f, frameDt);
                    return NodeState.RUNNING;
                })),

            // 5. Patroli Mengelilingi Kuil Relic Sakura
            new BTAction(() =>
            {
                currentActiveBranch = "PatrolShrine";
                state = AIState.Patrol;
                UpdatePatrol(frameDt);
                return NodeState.RUNNING;
            })
        );
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (state == AIState.Dead)
        {
            deathTimer += dt;
            if (modelRoot != null)
                modelRoot.localRotation = Quaternion.Slerp(modelRoot.localRotation, Quaternion.Euler(-88f, 0f, 0f), dt * 6f);
            if (deathTimer >= 2.2f) Destroy(gameObject);
            return;
        }

        if (playerTr == null || playerHealth == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null)
            {
                playerTr = pc.transform;
                playerHealth = pc.GetComponent<Health>();
            }
        }

        if (attackTimer > 0f) attackTimer -= dt;
        if (waveCooldown > 0f) waveCooldown -= dt;
        if (attackAnimTimer > 0f) attackAnimTimer -= dt;

        frameDt = dt;
        frameCanTarget = playerTr != null && playerHealth != null && playerHealth.Current > 0f
                         && !ShouldIgnorePlayer && !EldaraWorldStore.IsCreativeMode;
        frameDist = playerTr != null ? Vector3.Distance(transform.position, playerTr.position) : 999f;
        frameHomeDist = Vector3.Distance(transform.position, homePos);

        rootBT?.Evaluate();
        SnapToGround(dt);
        UpdateAnim(dt);
        UpdateHpBar();
    }

    private void UpdatePatrol(float dt)
    {
        if (Vector3.Distance(transform.position, patrolTarget) < 1.6f)
        {
            currentSpeed = 0f;
            patrolWait -= dt;
            if (patrolWait <= 0f)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float rad = Random.Range(7.5f, 12.5f);
                patrolTarget = homePos + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                patrolWait = Random.Range(1.5f, 3.2f);
            }
        }
        else
        {
            MoveToward(patrolTarget, chaseSpeed * 0.45f, dt);
        }
    }

    private readonly EldaraSmartMobSteering.SteeringState smartSteer = new EldaraSmartMobSteering.SteeringState();

    private void MoveToward(Vector3 target, float spd, float dt)
    {
        Vector3 dir = target - transform.position; dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) { currentSpeed = 0f; return; }
        dir.Normalize();
        Vector3 actualDir = EldaraSmartMobSteering.StepGround2D(transform, smartSteer, dir, spd, dt, 0.58f, 0.95f, playerTr);
        currentSpeed = spd;
        if (actualDir.sqrMagnitude > 0.001f)
            Face(transform.position + actualDir, dt, 8.5f);
        else
            Face(target, dt, 8.5f);
    }

    private void Face(Vector3 target, float dt, float rotSpd)
    {
        Vector3 dir = target - transform.position; dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * rotSpd);
    }

    private void SnapToGround(float dt)
    {
        Vector3 p = transform.position;
        float gy = CherryRelicShrineBuilder.SampleActualGroundY(p.x, p.z, p.y + 3.2f);
        p.y = Mathf.Lerp(p.y, gy, Mathf.Clamp01(dt * 16f));
        transform.position = p;
    }

    private void PerformMeleeSlash()
    {
        attackAnimTimer = 0.42f;
        Vector3 fxPos = transform.position + transform.forward * 1.3f + Vector3.up * 1.25f;
        EldaraGameplayFx.SpawnBurst(fxPos, new Color(1.00f, 0.42f, 0.78f), new Color(1.00f, 0.88f, 0.96f), 10, 3.2f, 0.09f, 0.35f);
        if (playerHealth != null && frameDist <= attackRange + 0.9f)
            GoblinWildAI.ApplyDamageToPlayer(playerHealth, playerTr.position + Vector3.up * 1.0f, attackDamage, isPoison: false);
    }

    private void FireSakuraSlashWave()
    {
        if (playerTr == null) return;
        Vector3 origin = transform.position + Vector3.up * 1.35f + transform.forward * 0.9f;
        Vector3 baseDir = (playerTr.position + Vector3.up * 1.0f - origin).normalized;

        if (isCommander)
        {
            float[] angles = { -16f, 0f, 16f };
            for (int i = 0; i < angles.Length; i++)
            {
                Vector3 d = Quaternion.Euler(0f, angles[i], 0f) * baseDir;
                SakuraSlashWaveProjectile.Spawn(origin, d, attackDamage * 0.82f, matSakuraEdge);
            }
        }
        else
        {
            SakuraSlashWaveProjectile.Spawn(origin, baseDir, attackDamage * 0.78f, matSakuraEdge);
        }
    }

    public void TakeDamage(float amount)
    {
        if (state == AIState.Dead || amount <= 0f) return;
        currentHealth -= amount;
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 1.2f,
            new Color(1.00f, 0.48f, 0.80f), new Color(0.85f, 0.16f, 0.24f), 12, 3.0f, 0.09f, 0.45f);
        if (currentHealth <= 0f) Die();
    }

    private void Die()
    {
        state = AIState.Dead;
        if (bodyCol != null) bodyCol.enabled = false;
        if (hpBarRoot != null) hpBarRoot.gameObject.SetActive(false);

        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 1.2f,
            new Color(1.00f, 0.52f, 0.82f), new Color(1.00f, 0.84f, 0.28f), isCommander ? 34 : 18, 4.4f, 0.11f, 0.78f);

        if (Inventory.Instance != null)
        {
            if (isCommander)
            {
                Inventory.Instance.Add("gold_ingot", 3, showToast: false);
                Inventory.Instance.Add("iron_ingot", 3, showToast: false);
                HotbarHUD.AddExperience(150f);
                InventoryUI.ShowToast("<color=#FF88CC>⚔ Komandan Ronin Sakura dikalahkan!</color> (+3 Emas, +3 Besi, +150 XP)");
            }
            else
            {
                Inventory.Instance.Add("iron_ingot", 1, showToast: false);
                HotbarHUD.AddExperience(55f);
            }
        }
    }

    private void UpdateAnim(float dt)
    {
        float ratio = Mathf.Clamp01(currentSpeed / Mathf.Max(0.1f, chaseSpeed));
        walkCycle += dt * (2.4f + ratio * 7.5f);
        float sw = Mathf.Sin(walkCycle) * 32f * ratio;
        if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(sw, 0f, 0f);
        if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-sw, 0f, 0f);

        if (attackAnimTimer > 0f && rightArm != null)
        {
            float t = 1f - (attackAnimTimer / 0.42f);
            float slashX = Mathf.Lerp(-125f, 55f, t);
            float slashY = Mathf.Lerp(-28f, 34f, t);
            rightArm.localRotation = Quaternion.Euler(slashX, slashY, 0f);
            if (leftArm != null) leftArm.localRotation = Quaternion.Euler(-25f, 0f, -12f);
        }
        else
        {
            if (rightArm != null) rightArm.localRotation = Quaternion.Euler(-18f - sw * 0.6f, 0f, 8f);
            if (leftArm != null) leftArm.localRotation = Quaternion.Euler(sw * 0.7f, 0f, -8f);
        }

        if (capePivot != null)
        {
            float capeWave = 10f + ratio * 22f + Mathf.Sin(Time.time * 4.2f) * 6f;
            capePivot.localRotation = Quaternion.Euler(capeWave, 0f, 0f);
        }
    }

    private void BuildSamuraiModel(float s)
    {
        EnsureSamuraiMaterials();
        modelRoot = new GameObject("SamuraiModel_HD").transform;
        modelRoot.SetParent(transform, false);
        modelRoot.localScale = Vector3.one * s;

        // Kaki berlapis Hakama & pelindung tulang kering (Suneate)
        leftLeg = MakePivot(modelRoot, "LeftLeg", new Vector3(-0.18f, 0.78f, 0f));
        Part(leftLeg, "Hakama_L",  PrimitiveType.Cube,     new Vector3(0f, -0.22f, 0f), new Vector3(0.24f, 0.46f, 0.26f), matDarkCloth);
        Part(leftLeg, "Suneate_L", PrimitiveType.Cube,     new Vector3(0f, -0.58f, 0.02f), new Vector3(0.18f, 0.34f, 0.20f), matObsidianArmor);
        Part(leftLeg, "Boot_L",    PrimitiveType.Cube,     new Vector3(0f, -0.74f, 0.06f), new Vector3(0.20f, 0.12f, 0.28f), matCrimsonLacquer);

        rightLeg = MakePivot(modelRoot, "RightLeg", new Vector3(0.18f, 0.78f, 0f));
        Part(rightLeg, "Hakama_R",  PrimitiveType.Cube,    new Vector3(0f, -0.22f, 0f), new Vector3(0.24f, 0.46f, 0.26f), matDarkCloth);
        Part(rightLeg, "Suneate_R", PrimitiveType.Cube,    new Vector3(0f, -0.58f, 0.02f), new Vector3(0.18f, 0.34f, 0.20f), matObsidianArmor);
        Part(rightLeg, "Boot_R",    PrimitiveType.Cube,    new Vector3(0f, -0.74f, 0.06f), new Vector3(0.20f, 0.12f, 0.28f), matCrimsonLacquer);

        // Badan & Zirah Dada Samurai (Do) + Sabuk (Obi) + Rok Zirah (Kusazuri)
        Part(modelRoot, "Torso_Do",      PrimitiveType.Cube, new Vector3(0f, 1.18f, 0f),    new Vector3(0.60f, 0.66f, 0.38f), matObsidianArmor);
        Part(modelRoot, "Chest_Crimson", PrimitiveType.Cube, new Vector3(0f, 1.24f, 0.16f), new Vector3(0.50f, 0.42f, 0.10f), matCrimsonLacquer);
        Part(modelRoot, "Chest_Emblem",  PrimitiveType.Cube, new Vector3(0f, 1.32f, 0.22f), new Vector3(0.16f, 0.16f, 0.04f), matGoldTrim);
        Part(modelRoot, "Waist_Obi",     PrimitiveType.Cube, new Vector3(0f, 0.88f, 0f),    new Vector3(0.64f, 0.14f, 0.42f), matCrimsonLacquer);
        Part(modelRoot, "Kusazuri_F",    PrimitiveType.Cube, new Vector3(0f, 0.72f, 0.21f), new Vector3(0.48f, 0.26f, 0.06f), matObsidianArmor);
        Part(modelRoot, "Kusazuri_B",    PrimitiveType.Cube, new Vector3(0f, 0.72f,-0.21f), new Vector3(0.48f, 0.26f, 0.06f), matObsidianArmor);

        // Jubah Merah Berkibar untuk Komandan Mini-Boss
        if (isCommander)
        {
            capePivot = MakePivot(modelRoot, "CommanderCape", new Vector3(0f, 1.46f, -0.20f));
            Part(capePivot, "CapeCloth", PrimitiveType.Cube, new Vector3(0f, -0.58f, -0.04f), new Vector3(0.68f, 1.15f, 0.05f), matCrimsonLacquer);
            Part(capePivot, "CapeGold",  PrimitiveType.Cube, new Vector3(0f, -1.14f, -0.04f), new Vector3(0.70f, 0.08f, 0.06f), matGoldTrim);
        }

        // Lengan Kiri + Pelindung Bahu Berlapis (Sode)
        leftArm = MakePivot(modelRoot, "LeftArm", new Vector3(-0.42f, 1.44f, 0f));
        Part(leftArm, "Sode_Top_L", PrimitiveType.Cube, new Vector3(-0.08f, 0.02f, 0f), new Vector3(0.28f, 0.18f, 0.34f), matCrimsonLacquer);
        Part(leftArm, "Sode_Low_L", PrimitiveType.Cube, new Vector3(-0.10f,-0.12f, 0f), new Vector3(0.24f, 0.14f, 0.30f), matGoldTrim);
        Part(leftArm, "Arm_L",      PrimitiveType.Cube, new Vector3( 0.00f,-0.36f, 0f), new Vector3(0.18f, 0.56f, 0.18f), matObsidianArmor);

        // Lengan Kanan + Sode + Katana Sakura Terkutuk Bercahaya!
        rightArm = MakePivot(modelRoot, "RightArm", new Vector3(0.42f, 1.44f, 0f));
        Part(rightArm, "Sode_Top_R", PrimitiveType.Cube, new Vector3(0.08f, 0.02f, 0f), new Vector3(0.28f, 0.18f, 0.34f), matCrimsonLacquer);
        Part(rightArm, "Sode_Low_R", PrimitiveType.Cube, new Vector3(0.10f,-0.12f, 0f), new Vector3(0.24f, 0.14f, 0.30f), matGoldTrim);
        Part(rightArm, "Arm_R",      PrimitiveType.Cube, new Vector3(0.00f,-0.36f, 0f), new Vector3(0.18f, 0.56f, 0.18f), matObsidianArmor);

        var katana = MakePivot(rightArm, "SakuraKatana", new Vector3(0f, -0.60f, 0.12f));
        katana.localRotation = Quaternion.Euler(78f, 0f, 0f);
        Part(katana, "Hilt",      PrimitiveType.Cube, new Vector3(0f, -0.18f, 0f), new Vector3(0.06f, 0.34f, 0.06f), matDarkCloth);
        Part(katana, "Tsuba",     PrimitiveType.Cube, new Vector3(0f,  0.00f, 0f), new Vector3(0.16f, 0.03f, 0.16f), matGoldTrim);
        Part(katana, "BladeBody", PrimitiveType.Cube, new Vector3(0f,  0.66f, 0f), new Vector3(0.035f, 1.28f, 0.08f), matSteelBlade);
        Part(katana, "BladeGlow", PrimitiveType.Cube, new Vector3(0f,  0.68f, 0.045f), new Vector3(0.025f, 1.30f, 0.03f), matSakuraEdge);

        // Kepala: Topeng Oni/Kitsune + Mata Menyala + Helm Kabuto + Tanduk Bulan Sabit Emas (Kuwa-gata)
        var head = MakePivot(modelRoot, "Head_Kabuto", new Vector3(0f, 1.72f, 0f));
        Part(head, "FaceMask",     PrimitiveType.Sphere, new Vector3(0f, 0.00f, 0.02f), new Vector3(0.36f, 0.38f, 0.36f), matMaskDark);
        Part(head, "Eye_L",        PrimitiveType.Sphere, new Vector3(-0.085f, 0.03f, 0.175f), new Vector3(0.075f, 0.055f, 0.04f), matEyeGlow);
        Part(head, "Eye_R",        PrimitiveType.Sphere, new Vector3( 0.085f, 0.03f, 0.175f), new Vector3(0.075f, 0.055f, 0.04f), matEyeGlow);
        Part(head, "Kabuto_Dome",  PrimitiveType.Sphere, new Vector3(0f, 0.14f, -0.01f), new Vector3(0.46f, 0.34f, 0.46f), matObsidianArmor);
        Part(head, "Kabuto_Brim",  PrimitiveType.Cube,   new Vector3(0f, 0.06f, -0.04f), new Vector3(0.56f, 0.07f, 0.54f), matCrimsonLacquer);
        Part(head, "Shikoro_Back", PrimitiveType.Cube,   new Vector3(0f,-0.08f, -0.22f), new Vector3(0.52f, 0.24f, 0.08f), matObsidianArmor);

        // Tanduk Bulan Sabit Emas (Kuwa-gata) khas Samurai
        float hornScale = isCommander ? 1.35f : 0.95f;
        Part(head, "Crest_Center", PrimitiveType.Sphere, new Vector3(0f, 0.22f, 0.23f), new Vector3(0.11f, 0.11f, 0.06f) * hornScale, matGoldTrim);
        var hornL = GameObject.CreatePrimitive(PrimitiveType.Cube);
        hornL.transform.SetParent(head, false);
        hornL.transform.localPosition = new Vector3(-0.18f * hornScale, 0.38f * hornScale, 0.22f);
        hornL.transform.localRotation = Quaternion.Euler(0f, 0f, 34f);
        hornL.transform.localScale = new Vector3(0.06f, 0.36f, 0.04f) * hornScale;
        Destroy(hornL.GetComponent<Collider>()); hornL.GetComponent<Renderer>().sharedMaterial = matGoldTrim;

        var hornR = GameObject.CreatePrimitive(PrimitiveType.Cube);
        hornR.transform.SetParent(head, false);
        hornR.transform.localPosition = new Vector3(0.18f * hornScale, 0.38f * hornScale, 0.22f);
        hornR.transform.localRotation = Quaternion.Euler(0f, 0f, -34f);
        hornR.transform.localScale = new Vector3(0.06f, 0.36f, 0.04f) * hornScale;
        Destroy(hornR.GetComponent<Collider>()); hornR.GetComponent<Renderer>().sharedMaterial = matGoldTrim;
    }

    private static void EnsureSamuraiMaterials()
    {
        if (matObsidianArmor != null) return;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (lit == null) return;

        matObsidianArmor  = MakeMat(lit, "M_Ronin_Obsidian", new Color(0.12f, 0.11f, 0.15f), 0.58f, 0.55f);
        matCrimsonLacquer = MakeMat(lit, "M_Ronin_Crimson",  new Color(0.68f, 0.11f, 0.16f), 0.52f, 0.24f);
        matGoldTrim       = MakeMat(lit, "M_Ronin_Gold",     new Color(0.96f, 0.76f, 0.22f), 0.78f, 0.78f);
        matDarkCloth      = MakeMat(lit, "M_Ronin_Cloth",    new Color(0.18f, 0.13f, 0.19f), 0.18f, 0.04f);
        matSteelBlade     = MakeMat(lit, "M_Ronin_Steel",    new Color(0.76f, 0.78f, 0.84f), 0.85f, 0.88f);
        matMaskDark       = MakeMat(lit, "M_Ronin_Mask",     new Color(0.09f, 0.07f, 0.10f), 0.34f, 0.20f);
        matSakuraEdge     = MakeMat(lit, "M_Ronin_SakuraEdge", new Color(1.00f, 0.42f, 0.78f), 0.90f, 0.20f, new Color(1.00f, 0.32f, 0.76f) * 3.4f);
        matEyeGlow        = MakeMat(lit, "M_Ronin_EyeGlow",    new Color(1.00f, 0.26f, 0.62f), 0.95f, 0.00f, new Color(1.00f, 0.22f, 0.58f) * 3.8f);
    }

    private void BuildHpBar(float s)
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        if (unlit == null) return;
        hpBarRoot = new GameObject("HpBarRoot").transform;
        hpBarRoot.SetParent(transform, false);
        hpBarRoot.localPosition = new Vector3(0f, 2.55f * s, 0f);

        var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
        bg.transform.SetParent(hpBarRoot, false);
        bg.transform.localScale = new Vector3(1.20f, 0.13f, 1f);
        Destroy(bg.GetComponent<Collider>());
        var bgM = new Material(unlit); bgM.color = new Color(0.08f, 0.05f, 0.08f, 0.86f);
        if (bgM.HasProperty("_BaseColor")) bgM.SetColor("_BaseColor", bgM.color);
        bg.GetComponent<Renderer>().sharedMaterial = bgM;

        var fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
        fill.transform.SetParent(hpBarRoot, false);
        fill.transform.localPosition = new Vector3(0f, 0f, -0.01f);
        fill.transform.localScale = new Vector3(1.12f, 0.09f, 1f);
        Destroy(fill.GetComponent<Collider>());
        var fM = new Material(unlit); fM.color = new Color(1.00f, 0.44f, 0.76f);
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
        hpBarFill.localScale = new Vector3(1.12f * r, 0.09f, 1f);
        hpBarFill.localPosition = new Vector3(-0.56f * (1f - r), 0f, -0.01f);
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

    private static Material MakeMat(Shader sh, string n, Color c, float sm, float mt, Color? em = null)
    {
        var m = new Material(sh) { name = n };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); m.color = c;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", sm);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", mt);
        if (em.HasValue) { m.EnableKeyword("_EMISSION"); if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", em.Value); }
        return m;
    }
}

/// <summary>Proyektil Gelombang Tebasan Energi Sakura dari Katana Ronin Sakura.</summary>
public class SakuraSlashWaveProjectile : MonoBehaviour
{
    private Vector3 velocity;
    private float damage;
    private float life = 2.4f;

    public static void Spawn(Vector3 origin, Vector3 dir, float dmg, Material mat)
    {
        var go = new GameObject("SakuraSlashWave");
        go.transform.position = origin;
        go.transform.rotation = Quaternion.LookRotation(dir);

        // Bulan sabit tebasan energi pink menyala
        var arc = GameObject.CreatePrimitive(PrimitiveType.Cube);
        arc.transform.SetParent(go.transform, false);
        arc.transform.localScale = new Vector3(1.55f, 0.14f, 0.36f);
        Destroy(arc.GetComponent<Collider>());
        arc.GetComponent<Renderer>().sharedMaterial = mat;

        var p = go.AddComponent<SakuraSlashWaveProjectile>();
        p.velocity = dir.normalized * 14.5f;
        p.damage = dmg;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        life -= dt;
        if (life <= 0f) { Destroy(gameObject); return; }

        transform.position += velocity * dt;

        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null && !EldaraWorldStore.IsCreativeMode)
        {
            Vector3 pPos = pc.transform.position + Vector3.up * 1.0f;
            if ((pPos - transform.position).sqrMagnitude <= 1.35f * 1.35f)
            {
                var hp = pc.GetComponent<Health>();
                if (hp != null && hp.Current > 0f)
                    GoblinWildAI.ApplyDamageToPlayer(hp, pPos, damage, isPoison: false);
                EldaraGameplayFx.SpawnBurst(transform.position,
                    new Color(1.00f, 0.42f, 0.78f), new Color(1.00f, 0.88f, 0.96f), 14, 3.8f, 0.09f, 0.4f);
                Destroy(gameObject);
            }
        }
    }
}

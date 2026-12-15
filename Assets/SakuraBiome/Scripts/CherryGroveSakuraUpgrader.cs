using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Upgrade penuh Bioma Cherry Grove di SampleScene dengan desain HD dari SakuraBiome-Unity.zip:
/// - Menyembunyikan seluruh pohon lama di zona Cherry Grove agar 100% seragam dengan Pohon Sakura HD.
/// - 220 Pohon Sakura HD lebat (5 variasi organik + 3 palet warna bunga merah muda / sakura cerah / putih-pink,
///   680 kelopak cutout bergoyang angin + untaian bunga menggantung per pohon).
/// - 9.000 kelopak sakura jatuh di tanah &amp; 11.000 rumpun rumput angin yang menapak presisi di terrain (Raycast).
/// - 95 batu berlumut taman sakura, Gerbang Torii Merah Sakura ikonik, 14 Lentera Batu Taman (Toro) bercahaya hangat,
///   dan partikel kelopak sakura 3D yang berguguran lembut di udara.
/// </summary>
public class CherryGroveSakuraUpgrader : MonoBehaviour
{
    public const string RootName = "--- CHERRY GROVE SAKURA HD ---";
    private static readonly Vector2 CherryVillageCenter = new Vector2(-355f, 442f);
    private static readonly Vector2 CherryShrineCenter = new Vector2(-295f, 485f);
    private static readonly Vector2 GrandRelicTempleCenter = new Vector2(0f, 380f);

    private static CherryGroveSakuraUpgrader instance;

    private System.Random rng;
    private Shader surface;
    private Transform root;

    private struct TreeSwayEntry
    {
        public Transform trunk;
        public Transform crown;
        public Quaternion trunkBaseRot;
        public float phase;
        public float amp;
    }

    private readonly List<TreeSwayEntry> swayTrees = new List<TreeSwayEntry>(380);
    private Camera cachedCam;
    private bool didLateSweep;

    private class MeshData
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Color> c = new List<Color>();
        readonly List<int> t = new List<int>();

        public int Count => v.Count;

        public void Vertex(Vector3 p, Vector3 normal, Vector2 tex, Color color)
        {
            v.Add(p); n.Add(normal); uv.Add(tex); c.Add(color);
        }

        public void Triangle(int a, int b, int d) { t.Add(a); t.Add(b); t.Add(d); }

        public void Card(Vector3 center, Vector3 right, Vector3 up, Vector3 normal, Color color, float windBottom, float windTop)
        {
            int i = v.Count;
            Color low = color; low.a = windBottom;
            Color high = color; high.a = windTop;
            Vertex(center - right - up, normal, new Vector2(0, 0), low);
            Vertex(center + right - up, normal, new Vector2(1, 0), low);
            Vertex(center + right + up, normal, new Vector2(1, 1), high);
            Vertex(center - right + up, normal, new Vector2(0, 1), high);
            Triangle(i, i + 2, i + 1);
            Triangle(i, i + 3, i + 2);
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }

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
        instance = go.AddComponent<CherryGroveSakuraUpgrader>();
        instance.UpgradeCherryGrove();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        // Sapuan pengaman 1 frame setelah load agar tidak ada pohon/semak Cherry lama yang lolos
        if (!didLateSweep)
        {
            didLateSweep = true;
            HideAllLegacyTreesInCherryGrove(null, null);
        }

        if (swayTrees.Count == 0) return;
        if (cachedCam == null) cachedCam = Camera.main;
        Vector3 camPos = cachedCam != null ? cachedCam.transform.position : Vector3.zero;
        bool hasCam = cachedCam != null;

        float t = Time.time;
        float globalGust = 0.72f + 0.38f * Mathf.Sin(t * 0.62f) + 0.20f * Mathf.Sin(t * 1.45f);
        const float maxDistSq = 115f * 115f;

        for (int i = 0; i < swayTrees.Count; i++)
        {
            var e = swayTrees[i];
            if (e.trunk == null || !e.trunk.gameObject.activeInHierarchy) continue;

            if (hasCam)
            {
                Vector3 d = e.trunk.position - camPos;
                if (d.x * d.x + d.z * d.z > maxDistSq) continue;
            }

            float w1 = Mathf.Sin(t * 1.35f + e.phase) * globalGust;
            float w2 = Mathf.Cos(t * 0.95f + e.phase * 1.37f) * globalGust;
            float w3 = Mathf.Sin(t * 2.55f + e.phase * 0.8f) * 0.35f;

            // Batang & dahan utama bergoyang lembut tertiup angin dari pangkal
            float tiltX = (w1 + w3) * e.amp * 1.65f;
            float tiltZ = (w2 - w3 * 0.6f) * e.amp * 1.35f;
            e.trunk.localRotation = e.trunkBaseRot * Quaternion.Euler(tiltX, 0f, tiltZ);

            // Tajuk daun & untaian bunga punya ayunan tambahan yang lebih lentur
            if (e.crown != null)
            {
                float cX = (Mathf.Sin(t * 1.75f + e.phase - 0.45f) * globalGust + w3) * e.amp * 2.4f;
                float cZ = (Mathf.Cos(t * 1.30f + e.phase * 1.2f - 0.35f) * globalGust) * e.amp * 2.1f;
                e.crown.localRotation = Quaternion.Euler(cX, 0f, cZ);
            }
        }
    }

    private float R() => (float)rng.NextDouble();
    private float R(float a, float b) => Mathf.Lerp(a, b, R());

    private Vector3 RandomInSphere()
    {
        Vector3 p;
        do p = new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f)); while (p.sqrMagnitude > 1f);
        return p;
    }

    private static void SampleExactGround(float x, float z, out float y, out Vector3 normal)
    {
        // Hanya ambil MeshCollider terrain (abaikan CapsuleCollider/BoxCollider pohon, tiang, mob, & bangunan!)
        var hits = Physics.RaycastAll(new Vector3(x, 140f, z), Vector3.down, 260f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = float.MinValue;
        Vector3 bestN = Vector3.up;
        for (int i = 0; i < hits.Length; i++)
        {
            var col = hits[i].collider;
            if (col == null || !(col is MeshCollider)) continue;
            string n = col.gameObject.name.ToLowerInvariant();
            if (!n.Contains("terrain")) continue;
            if (hits[i].point.y > bestY)
            {
                bestY = hits[i].point.y;
                bestN = hits[i].normal;
            }
        }
        if (bestY > float.MinValue + 1f)
        {
            y = bestY;
            normal = bestN;
            return;
        }
        Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out y, out normal);
    }

    private void UpgradeCherryGrove()
    {
        surface = Resources.Load<Shader>("SakuraSurface");
        if (surface == null)
        {
            Debug.LogWarning("[CherryGroveSakuraHD] Shader 'SakuraSurface' belum ditemukan di Resources.");
            return;
        }

        rng = new System.Random(7077);
        root = new GameObject("CherryGrove_SakuraWorld_HD").transform;
        root.SetParent(transform, false);

        // 1. Hapus SEMUA pohon & semak lama (termasuk yang sedang di-cull / nonaktif oleh ChunkRenderDistance!)
        var legacySpots = new List<Vector3>(320);
        var legacyShrubSpots = new List<Vector3>(200);
        HideAllLegacyTreesInCherryGrove(legacySpots, legacyShrubSpots);

        // 2. Bangun hingga 360 Pohon Sakura HD (lebat & megah di seluruh Cherry Grove!)
        var treePositions = BuildCherryTrees(legacySpots);

        // 2b. Ganti semak lama kotak-kotak dengan Semak Berbunga Sakura HD yang halus & goyang angin!
        BuildSakuraBushesHD(legacyShrubSpots);

        // 3. Hamparan 9.000 kelopak sakura jatuh di tanah menapak presisi di bawah pohon
        BuildGroundPetals(treePositions);

        // 3b. Karpet bunga Pink Petals 5-kelopak & bunga liar tanah ala Minecraft Cherry Grove (3D + goyang angin!)
        BuildMinecraftGroundFlowers(treePositions);

        // 4. 11.000 rumpun rumput hijau segar bergoyang angin di sekitar lembah & bukit Sakura
        BuildCherryGrass();

        // 5. 95 batu berlumut khas taman sakura
        BuildCherryRocks();

        // 6. Gerbang Torii Merah Sakura + 14 Lentera Batu Jepang (Toro) bercahaya hangat
        BuildSakuraLandmarks();

        // 7. Partikel kelopak sakura 3D berguguran di seluruh Bioma Cherry Grove yang diperluas (termasuk Kuil Relic Sakura & bukit timur!)
        BuildFallingPetals(new Vector3(-350f, 19f, 440f), new Vector3(240f, 9f, 240f));
        BuildFallingPetals(new Vector3(-210f, 17f, 270f), new Vector3(220f, 9f, 210f));
        BuildFallingPetals(new Vector3(-470f, 19f, 560f), new Vector3(220f, 9f, 220f));
        BuildFallingPetals(new Vector3(-120f, 19f, 540f), new Vector3(260f, 9f, 260f));

        Debug.Log($"<color=#FF9AD5>[CherryGroveSakuraHD] Bioma Cherry Grove di-upgrade penuh: {treePositions.Count} Pohon Sakura HD, Gerbang Torii, Lentera Batu, 9000 kelopak tanah, &amp; kelopak berguguran!</color>");
    }

    private void HideAllLegacyTreesInCherryGrove(List<Vector3> spots, List<Vector3> shrubSpots)
    {
        var activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid()) return;
        var roots = activeScene.GetRootGameObjects();
        for (int r = 0; r < roots.Length; r++)
        {
            var go = roots[r];
            if (go == null || go == gameObject) continue;
            string rn = go.name.ToLowerInvariant();
            if (rn.Contains("terrain") || rn.Contains("ocean") || rn.Contains("lake") ||
                rn.Contains("player") || rn.Contains("camera") || rn.Contains("canvas") ||
                rn.Contains("event") || rn.Contains("light") || rn.Contains("cloud") ||
                rn.Contains("weather") || rn.Contains("village") || rn.Contains("temple") ||
                rn.Contains("manager") || rn.Contains("audio") || rn.Contains("ui") ||
                rn.Contains("hud") || rn.Contains("sky") || rn.Contains("water") ||
                rn.Contains("sakura hd") || rn.Contains("shrine") || rn.Contains("dungeon") ||
                rn.Contains("goblin") || rn.Contains("swamp") || rn.Contains("desert"))
                continue;

            HideLegacyTreesRecursive(go.transform, spots, shrubSpots);
        }
    }

    private static void HideLegacyTreesRecursive(Transform parent, List<Vector3> spots, List<Vector3> shrubSpots)
    {
        // PENTING: JANGAN lewati parent/chunk yang nonaktif (activeSelf == false), karena
        // ChunkRenderDistance menonaktifkan Chunk_X_Z Cherry Grove saat player masih di desa!
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform ch = parent.GetChild(i);
            if (ch == null) continue;

            string cn = ch.name.ToLowerInvariant();
            if (cn.Contains("sakurahd") || cn.Contains("sakurablossom") || cn.Contains("sakurabush")) continue;

            // Hapus 100% pohon lama Cherry_Blossom_Tree di mana pun berada (bahkan di tepi bioma!)
            bool isExactLegacyCherry = cn.Contains("cherry_blossom_tree") || cn == "cherry_blossom";
            bool isLegacyShrub = cn.Contains("cherryfloweringshrub") || cn.Contains("cherry_shrub") ||
                                 cn.Contains("cherrybush") || cn.Contains("cherry_bush");
            bool isOtherTree = cn.Contains("tree") || cn.Contains("oak") || cn.Contains("birch") || cn.Contains("pine");
            bool isOtherShrub = cn.Contains("shrub") || cn.Contains("bush");

            if (isExactLegacyCherry)
            {
                Vector3 p = ch.position;
                if (spots != null &&
                    !Eldara.SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(p.x, p.z) &&
                    Vector2.Distance(new Vector2(p.x, p.z), CherryVillageCenter) >= 24f)
                {
                    spots.Add(p);
                }
                Destroy(ch.gameObject);
                continue;
            }

            if (isLegacyShrub)
            {
                Vector3 p = ch.position;
                if (shrubSpots != null &&
                    !Eldara.SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(p.x, p.z))
                {
                    shrubSpots.Add(p);
                }
                Destroy(ch.gameObject);
                continue;
            }

            if (isOtherTree)
            {
                Vector3 p = ch.position;
                if (!Eldara.SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(p.x, p.z) &&
                    Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(p.x, p.z) == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove)
                {
                    if (spots != null && Vector2.Distance(new Vector2(p.x, p.z), CherryVillageCenter) >= 24f)
                        spots.Add(p);
                    Destroy(ch.gameObject);
                    continue;
                }
            }

            if (isOtherShrub)
            {
                Vector3 p = ch.position;
                if (!Eldara.SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(p.x, p.z) &&
                    Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(p.x, p.z) == Eldara.SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove)
                {
                    if (shrubSpots != null) shrubSpots.Add(p);
                    Destroy(ch.gameObject);
                    continue;
                }
            }

            if (ch.childCount > 0)
                HideLegacyTreesRecursive(ch, spots, shrubSpots);
        }
    }

    private Material MakeSurfaceMat(Texture2D tex, float wind = 0f, float translucency = 0f)
    {
        var m = new Material(surface);
        m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Wind", wind);
        m.SetFloat("_Translucency", translucency);
        return m;
    }

    private GameObject SpawnObj(string name, Mesh mesh, Material mat, bool castShadow = true)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return go;
    }

    private static void Tube(MeshData md, Vector3 a, Vector3 b, float ra, float rb, int sides = 9)
    {
        Vector3 dir = (b - a).normalized;
        Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.95f ? Vector3.right : Vector3.up).normalized;
        Vector3 other = Vector3.Cross(dir, side);
        int start = md.Count;
        float len = Vector3.Distance(a, b);
        // Bobot angin pada batang/dahan: akar & pangkal (y <= 1.2m) diam kokoh, dahan & ranting atas ikut melentur ditiup angin!
        float wa = Mathf.Clamp01((a.y - 1.2f) / 8.5f);
        wa *= wa * 0.85f;
        float wb = Mathf.Clamp01((b.y - 1.2f) / 8.5f);
        wb *= wb * 0.85f;
        for (int i = 0; i <= sides; i++)
        {
            float ang = i * Mathf.PI * 2f / sides;
            Vector3 n = side * Mathf.Cos(ang) + other * Mathf.Sin(ang);
            md.Vertex(a + n * ra, n, new Vector2((float)i / sides, 0), new Color(1, 1, 1, wa));
            md.Vertex(b + n * rb, n, new Vector2((float)i / sides, len / 3f), new Color(1, 1, 1, wb));
        }
        for (int i = 0; i < sides; i++)
        {
            int k = start + i * 2;
            md.Triangle(k, k + 2, k + 1);
            md.Triangle(k + 1, k + 2, k + 3);
        }
    }

    private void Limb(MeshData md, Vector3 from, Vector3 to, float r0, float r1, int segments)
    {
        Vector3 prev = from;
        float len = Vector3.Distance(from, to);
        for (int i = 1; i <= segments; i++)
        {
            float t = (float)i / segments;
            Vector3 p = Vector3.Lerp(from, to, t);
            if (i < segments) p += RandomInSphere() * len * 0.08f;
            Tube(md, prev, p, Mathf.Lerp(r0, r1, (float)(i - 1) / segments), Mathf.Lerp(r0, r1, t));
            prev = p;
        }
    }

    private void BuildTreeVariant(out Mesh wood, out Mesh bloom)
    {
        var w = new MeshData();
        var f = new MeshData();

        // Pohon Sakura tinggi anggun (5.8m – 8.2m) dengan pangkal & 6 akar tertanam dalam agar tidak melayang di lereng bukit
        float trunkHeight = R(5.8f, 8.2f);
        var top = new Vector3(R(-1.1f, 1.1f), trunkHeight, R(-1.1f, 1.1f));
        Limb(w, new Vector3(0, -1.65f, 0), top, 0.72f, 0.36f, 5);

        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f + R(-0.26f, 0.26f);
            float reach = R(1.45f, 2.05f);
            Tube(w, new Vector3(0, 0.85f, 0), new Vector3(Mathf.Cos(a) * reach, -1.55f, Mathf.Sin(a) * reach), 0.34f, 0.06f, 8);
        }

        // 8–10 cabang utama menyebar lebar + ranting sekunder membentuk kanopi payung sakura megah
        var lobes = new List<Vector3>();
        int branches = rng.Next(8, 11);
        for (int i = 0; i < branches; i++)
        {
            float a = i * Mathf.PI * 2f / branches + R(-0.28f, 0.28f);
            float reach = R(3.2f, 6.0f);
            Vector3 bStart = Vector3.Lerp(Vector3.zero, top, R(0.72f, 0.96f));
            Vector3 end = top + new Vector3(Mathf.Cos(a) * reach, R(1.2f, 3.4f), Mathf.Sin(a) * reach);
            Limb(w, bStart, end, 0.28f, 0.08f, 4);
            lobes.Add(end);

            Vector3 twig = Vector3.Lerp(bStart, end, 0.58f);
            Vector3 twigEnd = twig + new Vector3(R(-1.9f, 1.9f), R(1.0f, 2.2f), R(-1.9f, 1.9f));
            Limb(w, twig, twigEnd, 0.12f, 0.035f, 2);
            lobes.Add(twigEnd);
        }
        lobes.Add(top + Vector3.up * 3.4f);
        lobes.Add(top + new Vector3(0.9f, 2.7f, -0.8f));

        // 950 klaster bunga sakura HD berlapis & bertiup angin
        Vector3 crown = top + Vector3.up * 1.6f;
        const int blossomsPerTree = 950;
        for (int i = 0; i < blossomsPerTree; i++)
        {
            Vector3 lobe = lobes[rng.Next(lobes.Count)];
            Vector3 offset = RandomInSphere();
            Vector3 p = lobe + Vector3.Scale(offset, new Vector3(2.65f, 1.38f, 2.65f));
            Vector3 n = ((p - crown).normalized + Vector3.up * 0.65f).normalized;
            float depth = Mathf.InverseLerp(-1f, 1f, offset.y);
            Color tint = Color.Lerp(new Color(0.88f, 0.64f, 0.78f), Color.white, depth);
            Quaternion q = Quaternion.Euler(R(-70f, 70f), R(0f, 360f), R(-180f, 180f));
            float s = R(0.42f, 0.74f);
            f.Card(p, q * Vector3.right * s, q * Vector3.up * s, n, tint, 0.55f, 0.88f);
        }

        // 70 untaian bunga sakura menggantung panjang yang melambai tertiup angin
        for (int i = 0; i < 70; i++)
        {
            Vector3 lobe = lobes[rng.Next(lobes.Count)];
            Vector3 p = lobe + new Vector3(R(-2.2f, 2.2f), R(-1.2f, -0.5f), R(-2.2f, 2.2f));
            int links = rng.Next(3, 8);
            Quaternion q = Quaternion.Euler(0, R(0f, 180f), 0);
            for (int k = 0; k < links; k++)
            {
                float s = 0.30f * (1f - k * 0.08f);
                f.Card(p - Vector3.up * (k * 0.34f), q * Vector3.right * s, Vector3.up * s,
                       Vector3.up, new Color(1f, 0.90f, 0.96f), 0.95f + k * 0.2f, 0.75f + k * 0.2f);
            }
        }

        wood = w.Build("SakuraBatang");
        bloom = f.Build("SakuraTajuk");
    }

    private List<Vector3> BuildCherryTrees(List<Vector3> legacySpots)
    {
        // Batang & dahan ikut melentur lembut ditiup angin (_Wind = 0.16f), bunga & untaian lebih lentur (_Wind = 0.30f)!
        var bark = MakeSurfaceMat(SakuraTextures.Bark(), 0.16f, 0f);
        // 3 variasi warna bunga sakura: pink pastel lembut, pink cerah romantis, & putih-sakura
        var leaves = new[]
        {
            MakeSurfaceMat(SakuraTextures.BlossomCluster(11), 0.30f, 0.78f),
            MakeSurfaceMat(SakuraTextures.BlossomCluster(19), 0.30f, 0.78f),
            MakeSurfaceMat(SakuraTextures.BlossomCluster(29), 0.30f, 0.78f),
        };
        leaves[0].SetColor("_Color", new Color(1.00f, 0.93f, 0.96f));
        leaves[1].SetColor("_Color", new Color(1.00f, 0.82f, 0.90f));
        leaves[2].SetColor("_Color", new Color(0.97f, 0.94f, 0.98f));

        var woods = new Mesh[5];
        var blooms = new Mesh[5];
        for (int i = 0; i < 5; i++) BuildTreeVariant(out woods[i], out blooms[i]);

        var placed = new List<Vector3>(490);

        // Pass 1: Hutan Sakura SANGAT LEBAT di area utama /tp cherry, Desa Sakura, & sekitar Kuil Relic Sakura (-560..+45, 220..680) — target 280 pohon!
        for (int attempt = 0; attempt < 3800 && placed.Count < 280; attempt++)
        {
            float wx = R(-560f, 45f);
            float wz = R(220f, 680f);
            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove) continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(wx, wz, 8.5f)) continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(wx, wz, 14f)) continue;
            if (Vector2.Distance(new Vector2(wx, wz), CherryShrineCenter) < 15.5f) continue;
            if (Vector2.Distance(new Vector2(wx, wz), GrandRelicTempleCenter) < 28f) continue; // area Kuil Relic Sakura
            if (Vector2.Distance(new Vector2(wx, wz), new Vector2(-325f, 412f)) < 11f) continue; // area Gerbang Torii

            SampleExactGround(wx, wz, out float wy, out Vector3 nrm);
            if (wy < 1.0f || nrm.y < 0.80f) continue;

            Vector3 p = new Vector3(wx, wy, wz);
            if (IsTooClose(placed, p, 7.8f)) continue;

            PlaceSingleSakuraTree(p, woods, blooms, bark, leaves, placed.Count);
            placed.Add(p);
        }

        // Pass 2: Ganti bekas posisi pohon Cherry lama & isi seluruh Bioma Cherry Grove yang diperluas sampai 480 pohon!
        for (int i = 0; i < legacySpots.Count && placed.Count < 480; i++)
        {
            Vector3 p = legacySpots[i];
            if (Vector2.Distance(new Vector2(p.x, p.z), CherryShrineCenter) < 15.5f) continue;
            if (IsTooClose(placed, p, 8.4f)) continue;
            SampleExactGround(p.x, p.z, out float wy, out Vector3 nrm);
            if (wy < 1.0f || nrm.y < 0.80f) continue;
            p.y = wy;
            PlaceSingleSakuraTree(p, woods, blooms, bark, leaves, placed.Count);
            placed.Add(p);
        }

        for (int attempt = 0; attempt < 3400 && placed.Count < 480; attempt++)
        {
            float wx = R(-720f, 95f);
            float wz = R(75f, 845f);
            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove) continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(wx, wz)) continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(wx, wz, 9f)) continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(wx, wz, 14f)) continue;
            if (Vector2.Distance(new Vector2(wx, wz), CherryShrineCenter) < 15.5f) continue;
            if (Vector2.Distance(new Vector2(wx, wz), GrandRelicTempleCenter) < 28f) continue;

            SampleExactGround(wx, wz, out float wy, out Vector3 nrm);
            if (wy < 1.0f || nrm.y < 0.80f) continue;

            Vector3 p = new Vector3(wx, wy, wz);
            if (IsTooClose(placed, p, 8.8f)) continue;

            PlaceSingleSakuraTree(p, woods, blooms, bark, leaves, placed.Count);
            placed.Add(p);
        }

        return placed;
    }

    private void PlaceSingleSakuraTree(Vector3 p, Mesh[] woods, Mesh[] blooms, Material bark, Material[] leaves, int idx)
    {
        int v = rng.Next(woods.Length);
        float scale = R(0.98f, 1.54f);
        var rot = Quaternion.Euler(0f, R(0f, 360f), 0f);

        // Pastikan seluruh 6 akar tertanam ke lereng bukit (ambil titik terendah di radius akar ±1.6m!)
        float minRootY = p.y;
        SampleExactGround(p.x + 1.6f, p.z, out float ry1, out _); minRootY = Mathf.Min(minRootY, ry1);
        SampleExactGround(p.x - 1.6f, p.z, out float ry2, out _); minRootY = Mathf.Min(minRootY, ry2);
        SampleExactGround(p.x, p.z + 1.6f, out float ry3, out _); minRootY = Mathf.Min(minRootY, ry3);
        SampleExactGround(p.x, p.z - 1.6f, out float ry4, out _); minRootY = Mathf.Min(minRootY, ry4);
        p.y = Mathf.Min(p.y, minRootY + 0.35f);

        var trunk = SpawnObj($"Cherry_SakuraHD_Tree_{idx:D3}", woods[v], bark, true);
        trunk.transform.position = p;
        trunk.transform.rotation = rot;
        trunk.transform.localScale = Vector3.one * scale;

        var crown = new GameObject("SakuraBlossom");
        crown.transform.SetParent(trunk.transform, false);
        crown.AddComponent<MeshFilter>().sharedMesh = blooms[v];
        var cr = crown.AddComponent<MeshRenderer>();
        cr.sharedMaterial = leaves[rng.Next(leaves.Length)];
        cr.shadowCastingMode = ShadowCastingMode.On;

        var col = trunk.AddComponent<CapsuleCollider>();
        col.radius = 0.62f;
        col.height = 7.6f;
        col.center = Vector3.up * 3.6f;

        swayTrees.Add(new TreeSwayEntry
        {
            trunk = trunk.transform,
            crown = crown.transform,
            trunkBaseRot = rot,
            phase = p.x * 0.13f + p.z * 0.11f + R(0f, 6.28f),
            amp = R(0.85f, 1.30f)
        });
    }

    /// <summary>Semak Berbunga Sakura HD (pengganti semak lama yang kotak/segitiga) dengan kubah daun hijau + klaster bunga sakura cutout lembut & goyang angin.</summary>
    private void BuildSakuraBushesHD(List<Vector3> legacyShrubSpots)
    {
        var barkMat = MakeSurfaceMat(SakuraTextures.Bark(), 0.08f, 0f);
        var greenLeafMat = MakeSurfaceMat(SakuraTextures.BlossomCluster(53), 0.22f, 0.72f);
        greenLeafMat.SetColor("_Color", new Color(0.30f, 0.58f, 0.24f));
        var pinkBloomMat = MakeSurfaceMat(SakuraTextures.BlossomCluster(67), 0.25f, 0.78f);
        pinkBloomMat.SetColor("_Color", new Color(1.00f, 0.86f, 0.93f));

        // 3 variasi mesh Semak Sakura HD (batang mini organik + kubah dedaunan hijau rimbun + bunga sakura pink mekar)
        var bushWood = new Mesh[3];
        var bushGreen = new Mesh[3];
        var bushPink = new Mesh[3];

        for (int v = 0; v < 3; v++)
        {
            var mw = new MeshData();
            var mg = new MeshData();
            var mp = new MeshData();

            // 5 ranting kecil melengkung dari tanah (tidak memanjang aneh keluar kubah)
            for (int b = 0; b < 5; b++)
            {
                float a = b * Mathf.PI * 2f / 5f + R(-0.3f, 0.3f);
                float reach = R(0.45f, 0.75f);
                float h = R(0.65f, 1.05f);
                Limb(mw, new Vector3(0f, -0.15f, 0f), new Vector3(Mathf.Cos(a) * reach, h, Mathf.Sin(a) * reach), 0.06f, 0.02f, 2);
            }

            // 95 klaster daun hijau cutout membentuk kubah semak alami
            Vector3 center = new Vector3(0f, 0.72f, 0f);
            for (int i = 0; i < 95; i++)
            {
                Vector3 off = RandomInSphere();
                off.y = Mathf.Abs(off.y) * 0.85f - 0.12f;
                Vector3 p = center + Vector3.Scale(off, new Vector3(1.15f, 0.78f, 1.15f));
                Vector3 n = ((p - center).normalized + Vector3.up * 0.6f).normalized;
                Color tint = Color.Lerp(new Color(0.75f, 0.85f, 0.72f), Color.white, Mathf.Clamp01(p.y));
                Quaternion q = Quaternion.Euler(R(-65f, 65f), R(0f, 360f), R(-180f, 180f));
                float s = R(0.26f, 0.44f);
                mg.Card(p, q * Vector3.right * s, q * Vector3.up * s, n, tint, 0.25f, 0.75f);
            }

            // 75 klaster bunga sakura pink lembut mekar di bagian luar & puncak semak
            for (int i = 0; i < 75; i++)
            {
                Vector3 dir = RandomInSphere().normalized;
                dir.y = Mathf.Abs(dir.y) * 0.85f + 0.05f;
                Vector3 p = center + Vector3.Scale(dir, new Vector3(1.22f, 0.86f, 1.22f)) * R(0.75f, 1.04f);
                Vector3 n = (dir + Vector3.up * 0.7f).normalized;
                Color tint = Color.Lerp(new Color(0.95f, 0.74f, 0.86f), Color.white, R(0f, 1f));
                Quaternion q = Quaternion.Euler(R(-65f, 65f), R(0f, 360f), R(-180f, 180f));
                float s = R(0.24f, 0.42f);
                mp.Card(p, q * Vector3.right * s, q * Vector3.up * s, n, tint, 0.35f, 0.88f);
            }

            bushWood[v] = mw.Build($"SakuraBushWood_{v}");
            bushGreen[v] = mg.Build($"SakuraBushGreen_{v}");
            bushPink[v] = mp.Build($"SakuraBushPink_{v}");
        }

        var placed = new List<Vector3>(190);

        // Gunakan bekas lokasi semak lama + sebar tambahan hingga 180 semak Sakura HD di seluruh Bioma Cherry Grove yang diperluas
        for (int i = 0; i < legacyShrubSpots.Count && placed.Count < 180; i++)
        {
            Vector3 p = legacyShrubSpots[i];
            if (Vector2.Distance(new Vector2(p.x, p.z), CherryShrineCenter) < 14f) continue;
            if (IsTooClose(placed, p, 6.5f)) continue;
            SampleExactGround(p.x, p.z, out float wy, out Vector3 nrm);
            if (wy < 1.0f || nrm.y < 0.74f) continue;
            p.y = wy;
            SpawnSingleSakuraBush(p, bushWood, bushGreen, bushPink, barkMat, greenLeafMat, pinkBloomMat, placed.Count);
            placed.Add(p);
        }

        for (int attempt = 0; attempt < 1200 && placed.Count < 180; attempt++)
        {
            float wx = R(-640f, 80f);
            float wz = R(110f, 780f);
            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove) continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(wx, wz, 7f)) continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(wx, wz, 12f)) continue;
            if (Vector2.Distance(new Vector2(wx, wz), CherryShrineCenter) < 14f) continue;
            if (Vector2.Distance(new Vector2(wx, wz), GrandRelicTempleCenter) < 26f) continue;

            SampleExactGround(wx, wz, out float wy, out Vector3 nrm);
            if (wy < 1.0f || nrm.y < 0.74f) continue;

            Vector3 p = new Vector3(wx, wy, wz);
            if (IsTooClose(placed, p, 7.5f)) continue;

            SpawnSingleSakuraBush(p, bushWood, bushGreen, bushPink, barkMat, greenLeafMat, pinkBloomMat, placed.Count);
            placed.Add(p);
        }
    }

    private void SpawnSingleSakuraBush(Vector3 p, Mesh[] wood, Mesh[] green, Mesh[] pink,
        Material barkMat, Material greenMat, Material pinkMat, int idx)
    {
        int v = idx % wood.Length;
        float sc = R(0.82f, 1.32f);
        var rot = Quaternion.Euler(0f, R(0f, 360f), 0f);

        var bush = SpawnObj($"Cherry_SakuraBush_HD_{idx:D3}", wood[v], barkMat, false);
        bush.transform.position = p;
        bush.transform.rotation = rot;
        bush.transform.localScale = Vector3.one * sc;

        var gObj = new GameObject("BushLeaves");
        gObj.transform.SetParent(bush.transform, false);
        gObj.AddComponent<MeshFilter>().sharedMesh = green[v];
        var gr = gObj.AddComponent<MeshRenderer>();
        gr.sharedMaterial = greenMat;
        gr.shadowCastingMode = ShadowCastingMode.Off;

        var pObj = new GameObject("BushBlossoms");
        pObj.transform.SetParent(bush.transform, false);
        pObj.AddComponent<MeshFilter>().sharedMesh = pink[v];
        var pr = pObj.AddComponent<MeshRenderer>();
        pr.sharedMaterial = pinkMat;
        pr.shadowCastingMode = ShadowCastingMode.Off;
    }

    private void BuildGroundPetals(List<Vector3> trees)
    {
        if (trees.Count == 0) return;
        var mat = MakeSurfaceMat(SakuraTextures.Petal(), 0f, 0.45f);
        var md = new MeshData();

        const int petalCount = 9000;
        for (int i = 0; i < petalCount; i++)
        {
            Vector3 center = trees[rng.Next(trees.Count)];
            Vector2 off = new Vector2(R(-1f, 1f), R(-1f, 1f)) * R(0.4f, 6.5f);
            float x = center.x + off.x, z = center.z + off.y;
            SampleExactGround(x, z, out float y, out Vector3 n);
            Quaternion q = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0, R(0f, 360f), 0);
            float s = R(0.09f, 0.16f);
            md.Card(new Vector3(x, y, z) + n * R(0.04f, 0.09f), q * Vector3.right * s, q * Vector3.forward * s, n, Color.white, 0f, 0f);
        }
        SpawnObj("Cherry_GroundPetals_HD", md.Build("CherryGroundPetals"), mat, false);
    }

    private void BuildMinecraftGroundFlowers(List<Vector3> trees)
    {
        // 1. Karpet Bunga "Pink Petals" ala Minecraft Cherry Grove (5.600 rumpun bunga pink 5-kelopak berputik kuning + tangkai hijau pendek)
        var petalMats = new[]
        {
            MakeSurfaceMat(SakuraTextures.PinkPetalCarpet(101), 0.10f, 0.55f),
            MakeSurfaceMat(SakuraTextures.PinkPetalCarpet(202), 0.10f, 0.55f),
        };
        petalMats[0].SetColor("_Color", new Color(1.00f, 0.94f, 0.97f));
        petalMats[1].SetColor("_Color", new Color(1.00f, 0.85f, 0.92f));

        var carpetMeshes = new[] { new MeshData(), new MeshData() };
        var stemMat = MakeSurfaceMat(SakuraTextures.GrassTuft(19), 0.10f, 0.45f);
        var stemMesh = new MeshData();

        // 4.500 rumpun Pink Petals rapat di sekitar pohon sakura + 3.000 rumpun menyebar di padang rumput Cherry Grove yang diperluas
        const int aroundTrees = 4500;
        const int openMeadow = 3000;

        for (int i = 0; i < aroundTrees + openMeadow; i++)
        {
            float wx, wz;
            if (i < aroundTrees && trees.Count > 0)
            {
                Vector3 c = trees[rng.Next(trees.Count)];
                float ang = R(0f, Mathf.PI * 2f);
                float rad = R(0.9f, 7.2f);
                wx = c.x + Mathf.Cos(ang) * rad;
                wz = c.z + Mathf.Sin(ang) * rad;
            }
            else
            {
                wx = R(-660f, 80f);
                wz = R(110f, 790f);
            }

            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove) continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(wx, wz, 5f)) continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(wx, wz, 10f)) continue;
            if (Vector2.Distance(new Vector2(wx, wz), CherryShrineCenter) < 8.5f) continue;
            if (Vector2.Distance(new Vector2(wx, wz), GrandRelicTempleCenter) < 18f) continue;

            SampleExactGround(wx, wz, out float wy, out Vector3 n);
            if (wy < 1.0f || n.y < 0.72f) continue;

            float s = R(0.32f, 0.58f);
            float h = R(0.10f, 0.21f);
            Quaternion q = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(R(-8f, 8f), R(0f, 360f), R(-8f, 8f));
            Vector3 p = new Vector3(wx, wy, wz);

            int v = i & 1;
            carpetMeshes[v].Card(p + n * h, q * Vector3.right * s, q * Vector3.forward * s, n, Color.white, 0.35f, 0.55f);

            // Tangkai hijau pendek di bawah karpet bunga agar terlihat berdiri 3D dari samping seperti Pink Petals Minecraft!
            if ((i & 1) == 0)
            {
                float stW = s * 0.52f;
                float stH = h * 0.62f;
                Vector3 r1 = q * Vector3.right * stW;
                Vector3 r2 = q * Vector3.forward * stW;
                stemMesh.Card(p + n * stH, r1, n * stH, Vector3.up, new Color(0.85f, 0.95f, 0.80f), 0f, 0.35f);
                stemMesh.Card(p + n * stH, r2, n * stH, Vector3.up, new Color(0.85f, 0.95f, 0.80f), 0f, 0.35f);
            }
        }

        for (int v = 0; v < carpetMeshes.Length; v++)
            if (carpetMeshes[v].Count > 0)
                SpawnObj($"Cherry_PinkPetalsCarpet_HD_{v}", carpetMeshes[v].Build($"CherryPinkPetals_{v}"), petalMats[v], false);
        if (stemMesh.Count > 0)
            SpawnObj("Cherry_PinkPetalsStems_HD", stemMesh.Build("CherryPinkPetalsStems"), stemMat, false);

        // 2. 5.000 Rumpun Bunga Liar Tegak (Sakura Pink, Daisy Putih, Dandelion Kuning) bergoyang tertiup angin
        var wildMats = new[]
        {
            MakeSurfaceMat(SakuraTextures.SpringWildflowers(303), 0.22f, 0.62f),
            MakeSurfaceMat(SakuraTextures.SpringWildflowers(404), 0.22f, 0.62f),
        };
        var wildMeshes = new[] { new MeshData(), new MeshData() };

        for (int i = 0; i < 5000; i++)
        {
            float wx = R(-660f, 80f);
            float wz = R(110f, 790f);
            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove) continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(wx, wz, 5f)) continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(wx, wz, 10f)) continue;
            if (Vector2.Distance(new Vector2(wx, wz), CherryShrineCenter) < 8.5f) continue;
            if (Vector2.Distance(new Vector2(wx, wz), GrandRelicTempleCenter) < 18f) continue;

            SampleExactGround(wx, wz, out float wy, out Vector3 nrm);
            if (wy < 1.0f || nrm.y < 0.74f) continue;

            float s = R(0.24f, 0.44f);
            float a = R(0f, 180f);
            Vector3 p = new Vector3(wx, wy, wz);
            int v = i & 1;
            for (int k = 0; k < 2; k++)
            {
                Vector3 right = Quaternion.Euler(0f, a + k * 90f, 0f) * Vector3.right * s;
                wildMeshes[v].Card(p + Vector3.up * (s * 0.90f), right, Vector3.up * s, Vector3.up, Color.white, 0f, 1f);
            }
        }

        for (int v = 0; v < wildMeshes.Length; v++)
            if (wildMeshes[v].Count > 0)
                SpawnObj($"Cherry_Wildflowers_HD_{v}", wildMeshes[v].Build($"CherryWildflowers_{v}"), wildMats[v], false);
    }

    private void BuildCherryGrass()
    {
        var mat = MakeSurfaceMat(SakuraTextures.GrassTuft(7), 0.24f, 0.55f);
        var md = new MeshData();

        for (int i = 0; i < 14000; i++)
        {
            float wx = R(-640f, 80f);
            float wz = R(110f, 780f);
            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove) continue;
            if (Eldara.SmoothMinecraftWorldGenerator.IsInsideOceanWater(wx, wz, 10f)) continue;
            if (Vector2.Distance(new Vector2(wx, wz), CherryShrineCenter) < 8.5f) continue;
            if (Vector2.Distance(new Vector2(wx, wz), GrandRelicTempleCenter) < 18f) continue;

            SampleExactGround(wx, wz, out float wy, out Vector3 nrm);
            if (wy < 1.0f || nrm.y < 0.76f) continue;

            float s = R(0.24f, 0.52f);
            float a = R(0f, 180f);
            Vector3 p = new Vector3(wx, wy, wz);
            for (int k = 0; k < 2; k++)
            {
                Vector3 right = Quaternion.Euler(0f, a + k * 90f, 0f) * Vector3.right * s;
                md.Card(p + Vector3.up * (s * 0.88f), right, Vector3.up * s, Vector3.up, Color.white, 0f, 1f);
            }
        }
        if (md.Count > 0) SpawnObj("Cherry_GrassTufts_HD", md.Build("CherryGrass"), mat, false);
    }

    private void BuildCherryRocks()
    {
        var mat = MakeSurfaceMat(SakuraTextures.Stone());
        var meshes = new Mesh[4];
        for (int m = 0; m < meshes.Length; m++)
        {
            var md = new MeshData();
            const int lat = 12, lon = 18;
            float off = R(0f, 50f);
            for (int y = 0; y <= lat; y++)
                for (int x = 0; x <= lon; x++)
                {
                    float theta = Mathf.PI * y / lat, phi = Mathf.PI * 2f * x / lon;
                    var d = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));
                    float bump = 0.7f + Mathf.PerlinNoise(d.x * 1.7f + off, d.z * 1.7f + d.y * 1.3f + off) * 0.6f;
                    var p = Vector3.Scale(d * bump, new Vector3(1f, 0.65f, 1f));
                    Color moss = Color.Lerp(new Color(0.78f, 0.74f, 0.72f), new Color(0.50f, 0.62f, 0.34f), Mathf.InverseLerp(0.4f, 0.9f, d.y));
                    moss.a = 0f;
                    md.Vertex(p, d, new Vector2((float)x / lon * 2f, (float)y / lat), moss);
                }
            for (int y = 0; y < lat; y++)
                for (int x = 0; x < lon; x++)
                {
                    int i = y * (lon + 1) + x;
                    md.Triangle(i, i + 1, i + lon + 1);
                    md.Triangle(i + 1, i + lon + 2, i + lon + 1);
                }
            meshes[m] = md.Build("SakuraBatu_" + m);
            meshes[m].RecalculateNormals();
        }

        int placed = 0;
        for (int i = 0; i < 650 && placed < 130; i++)
        {
            float wx = R(-680f, 85f);
            float wz = R(100f, 800f);
            if (Eldara.SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz) != Eldara.SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove) continue;
            if (Vector2.Distance(new Vector2(wx, wz), CherryShrineCenter) < 14f) continue;
            if (Vector2.Distance(new Vector2(wx, wz), GrandRelicTempleCenter) < 26f) continue;

            SampleExactGround(wx, wz, out float wy, out _);
            if (wy < 1.0f) continue;

            var go = SpawnObj($"Cherry_SakuraRock_{placed:D2}", meshes[rng.Next(meshes.Length)], mat, true);
            go.transform.position = new Vector3(wx, wy, wz);
            go.transform.rotation = Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f));
            go.transform.localScale = Vector3.one * R(0.45f, 1.5f);
            placed++;
        }
    }

    private void BuildSakuraLandmarks()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (lit == null) return;

        Material vermilion = MakeLitMat(lit, "M_Torii_Red",   new Color(0.76f, 0.14f, 0.12f), 0.30f);
        Material darkWood  = MakeLitMat(lit, "M_Torii_Dark",  new Color(0.14f, 0.12f, 0.13f), 0.25f);
        Material stone     = MakeLitMat(lit, "M_Toro_Stone",  new Color(0.58f, 0.56f, 0.54f), 0.16f);
        Material lantern   = MakeLitMat(lit, "M_Toro_Glow",   new Color(1.00f, 0.84f, 0.58f), 0.85f, new Color(1.00f, 0.78f, 0.45f) * 2.8f);

        // 1. Gerbang Torii Merah Sakura di pintu masuk area Desa Sakura (-325, 412)
        SampleExactGround(-325f, 412f, out float ty, out _);
        var torii = new GameObject("Cherry_ToriiGate_HD").transform;
        torii.SetParent(root, false);
        torii.position = new Vector3(-325f, ty, 412f);
        torii.rotation = Quaternion.Euler(0f, -38f, 0f);

        MakeBox(torii, "Base_L",  new Vector3(-3.0f, 0.45f, 0f), new Vector3(0.95f, 0.9f, 0.95f), Quaternion.identity, darkWood, true);
        MakeBox(torii, "Base_R",  new Vector3( 3.0f, 0.45f, 0f), new Vector3(0.95f, 0.9f, 0.95f), Quaternion.identity, darkWood, true);
        MakeCyl(torii, "Post_L",  new Vector3(-3.0f, 3.6f,  0f), new Vector3(0.58f, 3.4f, 0.58f), vermilion, true);
        MakeCyl(torii, "Post_R",  new Vector3( 3.0f, 3.6f,  0f), new Vector3(0.58f, 3.4f, 0.58f), vermilion, true);
        MakeBox(torii, "Nuki",    new Vector3( 0.0f, 5.6f,  0f), new Vector3(7.6f,  0.42f, 0.48f), Quaternion.identity, vermilion, false);
        MakeBox(torii, "Kasagi",  new Vector3( 0.0f, 6.85f, 0f), new Vector3(8.8f,  0.52f, 0.82f), Quaternion.identity, vermilion, false);
        MakeBox(torii, "RoofTop", new Vector3( 0.0f, 7.22f, 0f), new Vector3(9.2f,  0.26f, 0.96f), Quaternion.identity, darkWood, false);
        MakeBox(torii, "Plaque",  new Vector3( 0.0f, 6.22f, 0f), new Vector3(0.85f, 0.95f, 0.24f), Quaternion.identity, darkWood, false);

        // 2. 14 Lentera Batu Jepang (Toro) menyebar di sekitar jalan & bukit Sakura
        for (int i = 0; i < 14; i++)
        {
            float ang = (i / 14f) * Mathf.PI * 2f;
            float rad = (i % 2 == 0) ? 34f : 56f;
            float lx = CherryVillageCenter.x + Mathf.Cos(ang) * rad;
            float lz = CherryVillageCenter.y + Mathf.Sin(ang) * rad;
            SampleExactGround(lx, lz, out float ly, out _);
            if (ly < 1.0f) continue;

            var toro = new GameObject($"Cherry_StoneLantern_{i:D2}").transform;
            toro.SetParent(root, false);
            toro.position = new Vector3(lx, ly, lz);

            MakeBox(toro, "Foot",  new Vector3(0f, 0.25f, 0f), new Vector3(0.90f, 0.50f, 0.90f), Quaternion.identity, stone, true);
            MakeCyl(toro, "Shaft", new Vector3(0f, 1.05f, 0f), new Vector3(0.36f, 0.65f, 0.36f), stone, true);
            MakeBox(toro, "Tray",  new Vector3(0f, 1.75f, 0f), new Vector3(0.86f, 0.18f, 0.86f), Quaternion.identity, stone, false);
            MakeBox(toro, "Lamp",  new Vector3(0f, 2.08f, 0f), new Vector3(0.48f, 0.48f, 0.48f), Quaternion.identity, lantern, false);
            MakeBox(toro, "Roof",  new Vector3(0f, 2.48f, 0f), new Vector3(1.08f, 0.28f, 1.08f), Quaternion.Euler(0f, 45f, 0f), stone, false);

            var lGo = new GameObject("LanternLight");
            lGo.transform.SetParent(toro, false);
            lGo.transform.localPosition = new Vector3(0f, 2.15f, 0f);
            var l = lGo.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1.0f, 0.80f, 0.52f); l.intensity = 2.1f; l.range = 12f; l.shadows = LightShadows.None;
        }
    }

    private static void MakeBox(Transform p, string n, Vector3 lp, Vector3 ls, Quaternion lr, Material m, bool col)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; g.transform.SetParent(p, false);
        g.transform.localPosition = lp; g.transform.localRotation = lr; g.transform.localScale = ls;
        g.GetComponent<Renderer>().sharedMaterial = m;
        if (!col) Destroy(g.GetComponent<Collider>());
    }

    private static void MakeCyl(Transform p, string n, Vector3 lp, Vector3 ls, Material m, bool col)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); g.name = n; g.transform.SetParent(p, false);
        g.transform.localPosition = lp; g.transform.localScale = ls;
        g.GetComponent<Renderer>().sharedMaterial = m;
        Destroy(g.GetComponent<Collider>());
        if (col) g.AddComponent<MeshCollider>();
    }

    private static Material MakeLitMat(Shader sh, string n, Color c, float sm, Color? emis = null)
    {
        var m = new Material(sh) { name = n };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); m.color = c;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", sm);
        if (emis.HasValue) { m.EnableKeyword("_EMISSION"); if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emis.Value); }
        return m;
    }

    private void BuildFallingPetals(Vector3 center, Vector3 boxScale)
    {
        var go = new GameObject("Cherry_FallingPetals_HD");
        go.transform.SetParent(root, false);
        go.transform.position = center;

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 20f;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = 16f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.30f);
        main.startRotation3D = true;
        main.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.maxParticles = 3600;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 220f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = boxScale;

        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
        velocity.y = new ParticleSystem.MinMaxCurve(-1.2f, -0.55f);
        velocity.z = new ParticleSystem.MinMaxCurve(0.1f, 0.6f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.8f;
        noise.frequency = 0.25f;

        var spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.separateAxes = true;
        spin.x = new ParticleSystem.MinMaxCurve(-2f, 2f);
        spin.y = new ParticleSystem.MinMaxCurve(-2f, 2f);
        spin.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

        var quad = new MeshData();
        quad.Card(Vector3.zero, Vector3.right * 0.5f, Vector3.forward * 0.5f, Vector3.up, Color.white, 0f, 0f);
        var mesh = quad.Build("KartuKelopak");
        mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.alignment = ParticleSystemRenderSpace.World;
        r.mesh = mesh;
        r.enableGPUInstancing = false;
        r.sharedMaterial = MakeSurfaceMat(SakuraTextures.Petal(), 0f, 0.85f);
        r.shadowCastingMode = ShadowCastingMode.Off;
        ps.Play();
    }

    private static bool IsTooClose(List<Vector3> list, Vector3 p, float minDist)
    {
        float sq = minDist * minDist;
        for (int i = 0; i < list.Count; i++)
        {
            float dx = list[i].x - p.x;
            float dz = list[i].z - p.z;
            if (dx * dx + dz * dz < sq) return true;
        }
        return false;
    }
}

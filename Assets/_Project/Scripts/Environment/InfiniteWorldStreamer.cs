using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldara
{
    /// <summary>
    /// Sistem Dunia Tak Terbatas (Infinite World Streamer) bergaya Minecraft untuk SampleScene:
    /// - Wilayah inti ±900m (Desa Eldara, Desert Temple, 5 Oasis, Desa Bioma) tetap utuh 100%.
    /// - Begitu pemain berjalan, terbang, atau /tp melewati batas ±900m ke arah mana pun (Utara/Selatan/Timur/Barat),
    ///   chunk terrain 150m x 150m baru terus tercipta otomatis tanpa ujung dengan bioma yang berulang
    ///   (Desert, Jungle, Cherry Grove, Pale Garden, Plains, Ocean, Goblin Swamp) beserta pohon/kaktus/batu &amp; air laut.
    /// - Chunk yang sangat jauh (> 750m) dibersihkan otomatis agar memori &amp; FPS tetap stabil 60+ FPS.
    /// </summary>
    public class InfiniteWorldStreamer : MonoBehaviour
    {
        public const string RootName = "--- INFINITE WORLD STREAMER ---";
        private const float ChunkSize = 150f;
        private const int ChunkQuads = 24;
        private const int CoreMinChunk = -6; // -6 * 150 = -900
        private const int CoreMaxChunk = 5;  // (5 + 1) * 150 = +900
        private const int LoadRadiusChunks = 3;
        private const int UnloadRadiusChunks = 5;
        private const int MaxChunksBuiltPerFrame = 2;

        private static InfiniteWorldStreamer instance;

        private readonly Dictionary<Vector2Int, StreamedChunk> loadedChunks = new Dictionary<Vector2Int, StreamedChunk>();
        private readonly Queue<Vector2Int> buildQueue = new Queue<Vector2Int>();
        private readonly HashSet<Vector2Int> queuedSet = new HashSet<Vector2Int>();
        private readonly List<Vector2Int> unloadBuffer = new List<Vector2Int>(16);

        private Transform playerTr;
        private Material cachedTerrainMat;
        private Material cachedWaterMat;
        private Material matBark;
        private Material matPaleBark;
        private Material matLeafGreen;
        private Material matLeafJungle;
        private Material matLeafCherry;
        private Material matLeafPale;
        private Material matCactus;
        private Material matRock;
        private Vector2Int lastPlayerChunk = new Vector2Int(int.MinValue, int.MinValue);

        private class StreamedChunk
        {
            public GameObject rootGo;
            public Mesh terrainMesh;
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
            if (GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName) == null) return;
            if (instance != null || GameObject.Find(RootName) != null) return;

            var go = new GameObject(RootName);
            instance = go.AddComponent<InfiniteWorldStreamer>();
        }

        private void Awake()
        {
            instance = this;
        }

        private void OnDestroy()
        {
            foreach (var kv in loadedChunks)
            {
                if (kv.Value.terrainMesh != null) Destroy(kv.Value.terrainMesh);
                if (kv.Value.rootGo != null) Destroy(kv.Value.rootGo);
            }
            loadedChunks.Clear();
            if (instance == this) instance = null;
        }

        private void Start()
        {
            CacheSceneMaterials();
            CreatePropMaterials();
        }

        private void CacheSceneMaterials()
        {
            var terrainRoot = GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName);
            if (terrainRoot != null)
            {
                var mr = terrainRoot.GetComponentInChildren<MeshRenderer>();
                if (mr != null && mr.sharedMaterial != null)
                    cachedTerrainMat = mr.sharedMaterial;
            }

            var oceanGo = GameObject.Find("Ocean_OpenSea_Main");
            if (oceanGo != null)
            {
                var omr = oceanGo.GetComponent<MeshRenderer>();
                if (omr != null && omr.sharedMaterial != null)
                    cachedWaterMat = omr.sharedMaterial;
            }
        }

        private void Update()
        {
            if (playerTr == null)
            {
                var pc = FindFirstObjectByType<PlayerController>();
                if (pc != null) playerTr = pc.transform;
                else if (Camera.main != null) playerTr = Camera.main.transform;
            }
            if (playerTr == null) return;

            Vector2Int curChunk = new Vector2Int(
                Mathf.FloorToInt(playerTr.position.x / ChunkSize),
                Mathf.FloorToInt(playerTr.position.z / ChunkSize));

            if (curChunk != lastPlayerChunk)
            {
                lastPlayerChunk = curChunk;
                ScheduleChunksAround(curChunk);
                UnloadDistantChunks(curChunk);
            }

            int built = 0;
            while (buildQueue.Count > 0 && built < MaxChunksBuiltPerFrame)
            {
                Vector2Int key = buildQueue.Dequeue();
                queuedSet.Remove(key);
                if (loadedChunks.ContainsKey(key) || IsCoreChunk(key)) continue;
                if (Mathf.Abs(key.x - curChunk.x) > UnloadRadiusChunks ||
                    Mathf.Abs(key.y - curChunk.y) > UnloadRadiusChunks)
                    continue;

                BuildStreamedChunk(key);
                built++;
            }
        }

        private static bool IsCoreChunk(Vector2Int c)
        {
            return c.x >= CoreMinChunk && c.x <= CoreMaxChunk &&
                   c.y >= CoreMinChunk && c.y <= CoreMaxChunk;
        }

        private void ScheduleChunksAround(Vector2Int center)
        {
            for (int r = 0; r <= LoadRadiusChunks; r++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                        var key = new Vector2Int(center.x + dx, center.y + dz);
                        if (IsCoreChunk(key) || loadedChunks.ContainsKey(key) || queuedSet.Contains(key))
                            continue;
                        queuedSet.Add(key);
                        buildQueue.Enqueue(key);
                    }
                }
            }
        }

        private void UnloadDistantChunks(Vector2Int center)
        {
            unloadBuffer.Clear();
            foreach (var kv in loadedChunks)
            {
                if (Mathf.Abs(kv.Key.x - center.x) > UnloadRadiusChunks ||
                    Mathf.Abs(kv.Key.y - center.y) > UnloadRadiusChunks)
                    unloadBuffer.Add(kv.Key);
            }

            for (int i = 0; i < unloadBuffer.Count; i++)
            {
                var key = unloadBuffer[i];
                if (loadedChunks.TryGetValue(key, out var sc))
                {
                    if (sc.terrainMesh != null) Destroy(sc.terrainMesh);
                    if (sc.rootGo != null) Destroy(sc.rootGo);
                    loadedChunks.Remove(key);
                }
            }
        }

        private void BuildStreamedChunk(Vector2Int key)
        {
            if (cachedTerrainMat == null) CacheSceneMaterials();

            float startX = key.x * ChunkSize;
            float startZ = key.y * ChunkSize;

            Mesh mesh = SmoothMinecraftWorldGenerator.BuildInfiniteChunkMesh(startX, startZ, ChunkSize, ChunkQuads, out float minY);

            var chunkGo = new GameObject($"InfiniteChunk_{key.x}_{key.y}");
            chunkGo.transform.SetParent(transform, false);
            chunkGo.transform.position = Vector3.zero;

            var mf = chunkGo.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            var mr = chunkGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = cachedTerrainMat != null
                ? cachedTerrainMat
                : new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));

            var mc = chunkGo.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;

            // Jika chunk memiliki perairan laut, pasang permukaan air laut di ketinggian OceanSeaLevel
            if (minY < SmoothMinecraftWorldGenerator.OceanSeaLevel + 0.2f && cachedWaterMat != null)
            {
                var water = GameObject.CreatePrimitive(PrimitiveType.Quad);
                water.name = "InfiniteOceanWater";
                water.transform.SetParent(chunkGo.transform, false);
                water.transform.position = new Vector3(startX + ChunkSize * 0.5f, SmoothMinecraftWorldGenerator.OceanSeaLevel, startZ + ChunkSize * 0.5f);
                water.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                water.transform.localScale = new Vector3(ChunkSize + 1f, ChunkSize + 1f, 1f);
                water.layer = 4; // Water
                var wr = water.GetComponent<MeshRenderer>();
                if (wr != null) wr.sharedMaterial = cachedWaterMat;
                var wc = water.GetComponent<Collider>();
                if (wc != null) Destroy(wc);
            }

            PopulateChunkFlora(chunkGo.transform, key, startX, startZ);

            loadedChunks[key] = new StreamedChunk
            {
                rootGo = chunkGo,
                terrainMesh = mesh
            };
        }

        private void PopulateChunkFlora(Transform chunkParent, Vector2Int key, float startX, float startZ)
        {
            int seed = (key.x * 73856093) ^ (key.y * 19349663) ^ 4129;
            var rng = new System.Random(seed);

            const int propAttempts = 18;
            for (int i = 0; i < propAttempts; i++)
            {
                float wx = startX + 8f + (float)rng.NextDouble() * (ChunkSize - 16f);
                float wz = startZ + 8f + (float)rng.NextDouble() * (ChunkSize - 16f);
                float wy = SmoothMinecraftWorldGenerator.SampleHeight(wx, wz);
                if (wy < SmoothMinecraftWorldGenerator.OceanSeaLevel + 0.6f) continue;

                var biome = SmoothMinecraftWorldGenerator.ClassifyBiome(wx, wz);
                Vector3 pos = new Vector3(wx, wy, wz);
                float scale = 0.85f + (float)rng.NextDouble() * 0.45f;

                if (biome == SmoothMinecraftWorldGenerator.BiomeKind.Desert)
                {
                    if (rng.NextDouble() < 0.68)
                        BuildCactus(chunkParent, pos, scale);
                    else
                        BuildBoulder(chunkParent, pos, scale);
                }
                else if (biome == SmoothMinecraftWorldGenerator.BiomeKind.Ocean)
                {
                    if (rng.NextDouble() < 0.35)
                        BuildBoulder(chunkParent, pos, scale * 0.85f);
                }
                else
                {
                    if (rng.NextDouble() < 0.22)
                        BuildBoulder(chunkParent, pos, scale);
                    else
                        BuildBiomeTree(chunkParent, biome, pos, scale);
                }
            }
        }

        private void BuildBiomeTree(Transform parent, SmoothMinecraftWorldGenerator.BiomeKind biome, Vector3 pos, float s)
        {
            string treeName = biome switch
            {
                SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove => "Infinite_Cherry_Tree",
                SmoothMinecraftWorldGenerator.BiomeKind.Jungle      => "Infinite_Jungle_Tree",
                SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden  => "Infinite_Pale_Tree",
                SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome => "Infinite_Goblin_Swamp_Tree",
                _                                                   => "Infinite_Oak_Tree"
            };

            var root = new GameObject(treeName);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            float trunkH = biome == SmoothMinecraftWorldGenerator.BiomeKind.Jungle ? 6.5f * s : 4.2f * s;
            Material bMat = biome == SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden ? matPaleBark : matBark;
            Material lMat = biome switch
            {
                SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove => matLeafCherry,
                SmoothMinecraftWorldGenerator.BiomeKind.Jungle      => matLeafJungle,
                SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden  => matLeafPale,
                _                                                   => matLeafGreen
            };

            MakePart(root.transform, "Trunk", PrimitiveType.Cylinder, new Vector3(0f, trunkH * 0.5f, 0f), new Vector3(0.55f * s, trunkH * 0.5f, 0.55f * s), bMat, keepCol: false);
            MakePart(root.transform, "Canopy_Main", PrimitiveType.Sphere, new Vector3(0f, trunkH + 1.1f * s, 0f), new Vector3(3.8f * s, 2.8f * s, 3.8f * s), lMat, keepCol: false);
            MakePart(root.transform, "Canopy_Top", PrimitiveType.Sphere, new Vector3(0.6f * s, trunkH + 2.1f * s, -0.4f * s), new Vector3(2.5f * s, 2.0f * s, 2.5f * s), lMat, keepCol: false);

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, trunkH * 0.5f, 0f);
            col.radius = 0.45f * s;
            col.height = trunkH;
        }

        private void BuildCactus(Transform parent, Vector3 pos, float s)
        {
            var root = new GameObject("Infinite_Desert_Cactus");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            MakePart(root.transform, "Stem", PrimitiveType.Capsule, new Vector3(0f, 1.4f * s, 0f), new Vector3(0.45f * s, 1.45f * s, 0.45f * s), matCactus, keepCol: false);
            MakePart(root.transform, "Arm_L", PrimitiveType.Capsule, new Vector3(-0.48f * s, 1.65f * s, 0f), new Vector3(0.32f * s, 0.65f * s, 0.32f * s), matCactus, keepCol: false);
            MakePart(root.transform, "Arm_R", PrimitiveType.Capsule, new Vector3( 0.48f * s, 1.35f * s, 0f), new Vector3(0.32f * s, 0.55f * s, 0.32f * s), matCactus, keepCol: false);

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.4f * s, 0f);
            col.radius = 0.35f * s;
            col.height = 2.8f * s;
        }

        private void BuildBoulder(Transform parent, Vector3 pos, float s)
        {
            var root = new GameObject("Boulder_Infinite");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            MakePart(root.transform, "Rock", PrimitiveType.Sphere, new Vector3(0f, 0.55f * s, 0f), new Vector3(2.0f * s, 1.3f * s, 1.8f * s), matRock, keepCol: false);
            var col = root.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 0.55f * s, 0f);
            col.radius = 1.1f * s;
        }

        private static void MakePart(Transform parent, string name, PrimitiveType type, Vector3 lp, Vector3 ls, Material mat, bool keepCol)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localScale = ls;
            var mr = go.GetComponent<Renderer>();
            if (mr != null) mr.sharedMaterial = mat;
            var col = go.GetComponent<Collider>();
            if (col != null && !keepCol) Destroy(col);
        }

        private void CreatePropMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (lit == null) return;

            matBark       = MakeMat(lit, "M_Inf_Bark",       new Color(0.38f, 0.25f, 0.14f));
            matPaleBark   = MakeMat(lit, "M_Inf_PaleBark",   new Color(0.76f, 0.75f, 0.78f));
            matLeafGreen  = MakeMat(lit, "M_Inf_LeafGreen",  new Color(0.24f, 0.56f, 0.20f));
            matLeafJungle = MakeMat(lit, "M_Inf_LeafJungle", new Color(0.16f, 0.48f, 0.16f));
            matLeafCherry = MakeMat(lit, "M_Inf_LeafCherry", new Color(0.96f, 0.62f, 0.76f));
            matLeafPale   = MakeMat(lit, "M_Inf_LeafPale",   new Color(0.68f, 0.70f, 0.74f));
            matCactus     = MakeMat(lit, "M_Inf_Cactus",     new Color(0.22f, 0.52f, 0.22f));
            matRock       = MakeMat(lit, "M_Inf_Rock",       new Color(0.54f, 0.52f, 0.48f));
        }

        private static Material MakeMat(Shader sh, string name, Color col)
        {
            var m = new Material(sh) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            m.color = col;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.14f);
            return m;
        }
    }
}

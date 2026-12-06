#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Mengubah lanskap SampleScene menjadi Dunia Terbuka bergaya Minecraft versi 3D Halus (100% Tanpa Kotak):
    /// - Kontur bukit, lembah, danau alami, gurun pasir halus, rawa, ngarai batu, & pegunungan salju
    /// - Multi-Bioma menyatu mulus (Plains, Birch Forest, Taiga & Snow Peaks, Desert/Savanna, Swamp, Badlands)
    /// - 2 Jaringan Gua Lereng dengan kubah lubang langit, 2 Jurang Ngarai terbuka, & 4 Lubang Atas alami 100% Tanpa Kotak
    /// - Desa Eldara, sungai desa, & jalan utama tetap 100% rata dan utuh di tengah peta
    /// </summary>
    public static class SmoothMinecraftWorldSetupTool
    {
        private const string PrefKey     = "Eldara_MinecraftSmoothWorld_V24";
        private const string AssetDir    = "Assets/_Project/Art/Environment/MinecraftSmooth";
        private const string TerrainMatP = AssetDir + "/M_MinecraftSmoothTerrain.mat";
        private const string CaveMatP    = AssetDir + "/M_MinecraftCaveStone.mat";
        private const string ChunksMeshP = AssetDir + "/Mesh_MinecraftSmoothChunks.asset";
        private const string CavesAssetP = AssetDir + "/Assets_MinecraftSmoothCaves.asset";
        private const string BiomeFloraRootName = "--- MINECRAFT BIOME FLORA ---";

        [InitializeOnLoadMethod]
        private static void AutoApplyOnLoad()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;

                var scene = SceneManager.GetActiveScene();
                if (!scene.IsValid() || !scene.isLoaded || !scene.name.Contains("SampleScene")) return;

                bool missingTerrain = GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName) == null;
                if (missingTerrain || !EditorPrefs.GetBool(PrefKey, false))
                {
                    BuildSmoothMinecraftWorld(saveScene: true);
                    EditorPrefs.SetBool(PrefKey, true);
                }
                else
                {
                    // Terrain sudah ada — pastikan material tidak hilang (grey/cyan fix)
                    RestoreTerrainMaterials(saveScene: false);
                }
            };
        }

        [MenuItem("Eldara/Dunia/Ubah Map Jadi Dunia Minecraft Halus (Tanpa Kotak)", priority = 14)]
        public static void BuildMenu()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Hentikan Play Mode", "Silakan keluar dari Play Mode terlebih dahulu.", "OK");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.name.Contains("SampleScene"))
            {
                EditorUtility.DisplayDialog("Buka SampleScene", "Silakan buka SampleScene (Desa Eldara) terlebih dahulu.", "OK");
                return;
            }

            BuildSmoothMinecraftWorld(saveScene: true);
            EditorPrefs.SetBool(PrefKey, true);
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  RESTORE TERRAIN MATERIALS  (perbaiki grey/cyan terrain tanpa full rebuild)
        // ─────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Memperbaiki chunk terrain yang kehilangan material (tampak abu-abu atau cyan) tanpa
        /// harus menjalankan full rebuild. Cukup re-assign material ke semua MeshRenderer
        /// di bawah root terrain. Aman dijalankan kapan saja setelah terrain di-build.
        /// </summary>
        [MenuItem("Eldara/Dunia/Perbaiki Material Terrain (Fix Abu-abu & Cyan)", priority = 15)]
        public static void RestoreTerrainMaterialsMenu()
        {
            RestoreTerrainMaterials(saveScene: true);
        }

        public static void RestoreTerrainMaterials(bool saveScene)
        {
            var terrainRoot = GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName);
            if (terrainRoot == null)
            {
                Debug.LogWarning("[Eldara] RestoreTerrainMaterials: TerrainRoot belum ada. Jalankan Build terlebih dahulu.");
                return;
            }

            Material terrainMat = GetOrCreateSmoothTerrainMaterial();
            Material waterMat   = GetOrCreateWaterMaterial();

            int fixed_count = 0;
            foreach (var mr in terrainRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null) continue;
                // Chunk terrain: MeshFilter harus ada dan mesh name mengandung "TerrainChunk"
                var mf = mr.GetComponent<MeshFilter>();
                bool isChunk = mf != null && mf.sharedMesh != null
                            && (mf.sharedMesh.name.Contains("Terrain") || mf.sharedMesh.name.Contains("terrain")
                                || mr.gameObject.name.Contains("TerrainChunk") || mr.gameObject.name.Contains("Chunk"));
                bool isWater = mr.gameObject.name.Contains("Lake") || mr.gameObject.name.Contains("Oasis")
                            || mr.gameObject.name.Contains("Water");

                if (mr.sharedMaterial == null || (isChunk && mr.sharedMaterial.shader != null
                    && mr.sharedMaterial.shader.name.StartsWith("Hidden")))
                {
                    mr.sharedMaterial = isWater ? waterMat : terrainMat;
                    fixed_count++;
                }
                else if (isChunk && terrainMat != null)
                {
                    // Re-assign untuk memastikan shader yang sudah diperbaiki dipakai
                    mr.sharedMaterial = terrainMat;
                    fixed_count++;
                }
                else if (isWater && waterMat != null)
                {
                    mr.sharedMaterial = waterMat;
                    fixed_count++;
                }
            }

            Debug.Log($"[Eldara] RestoreTerrainMaterials: {fixed_count} MeshRenderer diperbaiki.");
            AssetDatabase.SaveAssets();

            if (saveScene)
            {
                var scene = SceneManager.GetActiveScene();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }

        // ─────────────────────────────────────────────────────────────────────────

        public static void BuildSmoothMinecraftWorld(bool saveScene = false)
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.name.Contains("SampleScene")) return;

            EnsureAssetDirectory();

            Material terrainMat = GetOrCreateSmoothTerrainMaterial();
            Material caveMat    = GetOrCreateCaveStoneMaterial();
            Material waterMat   = GetOrCreateWaterMaterial();

            // 1. Sembunyikan bidang rata lama (Ground Plane & Snow/Ash/Fairy Ground datar) agar digantikan lanskap 3D mulus
            HideLegacyFlatPlanes();

            // 2. Bangun 64 Chunk Lanskap 3D Mulus + 4 Danau & Oasis Alami
            GameObject terrainRoot = SmoothMinecraftWorldGenerator.BuildSmoothWorldTerrain(terrainMat, waterMat);
            PersistSceneMeshesToAsset(terrainRoot, ChunksMeshP, persistMaterials: false);

            // 3. Bangun Gua Organik Realistis + 2 Jurang Ngarai Terbuka + 4 Lubang Langit (SurfaceNets 0.72m)
            GameObject cavesRoot = SmoothCaveAndMineBuilder.BuildAllUndergroundCaves(caveMat, waterMat);
            if (cavesRoot != null)
            {
                PersistSceneMeshesToAsset(cavesRoot, CavesAssetP, persistMaterials: true);
            }
            else if (AssetDatabase.LoadMainAssetAtPath(CavesAssetP) != null)
            {
                AssetDatabase.DeleteAsset(CavesAssetP);
            }

            // 3b. Perbarui seluruh mesh pohon dengan sistem akar dalam & akar banir + semak botani + rumput & bunga lereng
            RealisticTreeBuilder.RegenerateAllTrunkMeshesWithRoots();
            RealisticBushBuilder.EnsureAllBushMeshes();
            Mesh updatedGrassMesh  = RealisticGrassBuilder.UpdateSharedGrassMeshAsset();
            Mesh updatedFlowerMesh = RealisticFlowerBuilder.UpdateSharedFlowerMeshAsset();

            // 4. Sesuaikan ketinggian, kemiringan, dan penggantian semak low-poly untuk pohon, semak, batu, rumput, & bunga
            SnapExistingOuterNatureToTerrain(updatedGrassMesh, updatedFlowerMesh);

            // 5. Tanam vegetasi khas tiap Bioma ala Minecraft (Kaktus Gurun Halus, Akasia Savanna, Pinus Salju, Birch Danau, Batu Badlands)
            PopulateMultiBiomeSmoothFlora();

            // 6. Perbarui Kedalaman 64m (Tanah & Batu) agar tepi dunia mengikuti kontur gunung & tidak memotong ruang gua
            WorldDepthSetupTool.ApplyUndergroundDepthToActiveScene(saveScene: false);

            // 7. Segarkan sistem ChunkRenderDistance agar semua chunk bioma baru langsung dikelola bebas lag
            var chunkMgr = Object.FindFirstObjectByType<ChunkRenderDistance>();
            if (chunkMgr != null)
            {
                chunkMgr.AutoDiscoverChunks();
            }

            Physics.SyncTransforms();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (saveScene)
            {
                EditorSceneManager.SaveScene(scene);
            }

            SceneView.RepaintAll();
            Debug.Log("<color=#00FF88>✓ Dunia Eldara berhasil dibangun ulang: Lanskap 3D Halus + 2 Gua Lereng Organik + 2 Jurang Ngarai Terbuka + 4 Lubang Langit Atas (100% Tanpa Kotak)!</color>");
        }

        private static void HideLegacyFlatPlanes()
        {
            var scene = SceneManager.GetActiveScene();
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root == null) continue;
                if (root.name == "Ground" || root.name == "Tanah")
                {
                    foreach (var mr in root.GetComponentsInChildren<Renderer>(true))
                        mr.enabled = false;
                    foreach (var col in root.GetComponentsInChildren<Collider>(true))
                        col.enabled = false;
                }
            }

            // Matikan juga objek Plane besar mana pun di luar TerrainChunk yang memakai M_Ground_Grass di Y = 0 (penyebab Z-fighting!)
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mr == null || mr.gameObject.name.StartsWith("TerrainChunk_")) continue;
                if (mr.gameObject.name == "Ground" && mr.bounds.size.x > 50f)
                {
                    mr.enabled = false;
                    var col = mr.GetComponent<Collider>();
                    if (col != null) col.enabled = false;
                }
            }

            // Hapus lembaran Plane datar & gunung bola lama di zona mega agar lanskap 3D gunung asli tampil mulus
            string[] legacyMegaFlatNames = { "SnowGround", "FairyGround", "AshGround", "SnowMountain" };
            var megaRoot = GameObject.Find("--- MEGA EXPANSION ---");
            if (megaRoot != null)
            {
                var toDelete = new List<GameObject>();
                foreach (var t in megaRoot.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null) continue;
                    for (int i = 0; i < legacyMegaFlatNames.Length; i++)
                    {
                        if (t.name == legacyMegaFlatNames[i])
                        {
                            toDelete.Add(t.gameObject);
                            break;
                        }
                    }
                }
                for (int i = 0; i < toDelete.Count; i++)
                {
                    if (toDelete[i] != null) Object.DestroyImmediate(toDelete[i]);
                }
            }

            // Pastikan tidak ada dinding batas dalam ±160m yang menghalangi jelajah ke bioma luar
            var wildRoot = GameObject.Find("--- WILDERNESS ---");
            if (wildRoot != null)
            {
                var innerWall = wildRoot.transform.Find("--- OUTER BOUNDARY WALLS ---");
                if (innerWall != null) Object.DestroyImmediate(innerWall.gameObject);
            }
        }

        private static void SnapExistingOuterNatureToTerrain(Mesh updatedGrassMesh, Mesh updatedFlowerMesh)
        {
            string[] natureContainers =
            {
                "--- WILDERNESS ---",
                "--- VILLAGE SURROUNDING FOREST ---",
                "--- GRASS FIELDS ---",
                "--- WORLD OBJECTS ---"
            };

            var barkMat       = AssetMaterialSetup.SetupProceduralBarkMaterial(birch: false);
            var summerLeafMat = AssetMaterialSetup.SetupProceduralFoliageMaterial("SUMMER");
            var autumnLeafMat = AssetMaterialSetup.SetupProceduralFoliageMaterial("AUTUMN");

            // 0. Perbarui shared mesh seluruh rumput & bunga (termasuk taman desa & Jungle) ke versi melengkung & berakar
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mf == null) continue;
                string gn = mf.gameObject.name;
                if (updatedGrassMesh != null && gn == "Grass_Tuft")
                    mf.sharedMesh = updatedGrassMesh;
                else if (updatedFlowerMesh != null && gn.StartsWith("Flower_"))
                    mf.sharedMesh = updatedFlowerMesh;
            }

            // 1. Pass Pertama: Tanamkan seluruh pohon ke kontur bukit secara akurat & catat koordinat batangnya
            var validTreePositions = new List<Vector2>(2048);
            foreach (var cName in natureContainers)
            {
                var root = GameObject.Find(cName);
                if (root == null) continue;
                ProcessTreesPassRecursive(root.transform, validTreePositions);
            }

            // 2. Pass Kedua: Ganti semak low-poly/TrunkPlant yang menembus pohon, lalu sesuaikan batu, rumput, & bunga lereng
            foreach (var cName in natureContainers)
            {
                var root = GameObject.Find(cName);
                if (root == null) continue;
                SnapNaturePassRecursive(root.transform, validTreePositions, barkMat, summerLeafMat, autumnLeafMat);
            }

            // 3. Sesuaikan objek alam yang tersisa di Zona Ekspansi & Mega Ekspansi (bila ada)
            string[] zoneContainers = { "--- EXPANSION ZONES ---", "--- MEGA EXPANSION ---" };
            foreach (var zName in zoneContainers)
            {
                var zRoot = GameObject.Find(zName);
                if (zRoot == null) continue;

                for (int i = 0; i < zRoot.transform.childCount; i++)
                {
                    var zone = zRoot.transform.GetChild(i);
                    if (zone == null || zone.name.Contains("Road")) continue;

                    var toRemove = new List<GameObject>();
                    for (int j = 0; j < zone.childCount; j++)
                    {
                        var item = zone.GetChild(j);
                        if (item == null) continue;

                        string n = item.name;
                        bool isTree = n.StartsWith("Realistic_") && !n.StartsWith("Realistic_Forest_Bush");
                        bool isGrassOrFlower = n == "Grass_Tuft" || n.StartsWith("Flower_");
                        bool isBush = n.Contains("Bush") || n.Contains("TrunkPlant");
                        if (!isTree && !isGrassOrFlower && !isBush) continue;

                        Vector3 p = item.position;
                        if (SmoothMinecraftWorldGenerator.IsInsideCaveEntranceHole(p.x, p.z, 6.0f) ||
                            SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(p.x, p.z, 1.0f))
                        {
                            toRemove.Add(item.gameObject);
                            continue;
                        }

                        if (isTree) RealisticTreeBuilder.AnchorTreeToTerrain(item);
                        else if (n == "Grass_Tuft") RealisticGrassBuilder.AnchorGrassToTerrain(item);
                        else if (n.StartsWith("Flower_")) RealisticFlowerBuilder.AnchorFlowerToTerrain(item);
                        else
                        {
                            float y = SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(p.x, p.z);
                            item.position = new Vector3(p.x, y - 0.08f, p.z);
                        }
                    }

                    for (int k = 0; k < toRemove.Count; k++)
                    {
                        if (toRemove[k] != null) Object.DestroyImmediate(toRemove[k]);
                    }
                }
            }
        }

        private static void ProcessTreesPassRecursive(Transform parent, List<Vector2> validTreePositions)
        {
            var toDestroy = new List<GameObject>();

            for (int i = 0; i < parent.childCount; i++)
            {
                var ch = parent.GetChild(i);
                if (ch == null) continue;

                if (ch.name == "--- 3D WILDFLOWERS ---" || ch.name.StartsWith("Chunk_"))
                {
                    ProcessTreesPassRecursive(ch, validTreePositions);
                    continue;
                }

                string n = ch.name;
                bool isTree = n.StartsWith("Realistic_") && !n.StartsWith("Realistic_Forest_Bush") && (n.Contains("Tree") || n.Contains("Oak"));
                if (!isTree) continue;

                Vector3 p = ch.position;
                bool inVillage = SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(p.x, p.z);

                if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(p.x, p.z, 1.4f) ||
                    (!inVillage && SmoothMinecraftWorldGenerator.IsInsideCaveEntranceHole(p.x, p.z, 6.5f)))
                {
                    toDestroy.Add(ch.gameObject);
                    continue;
                }

                SmoothMinecraftWorldGenerator.SampleMeshSurface(p.x, p.z, out float meshY, out Vector3 normal);
                var biome = SmoothMinecraftWorldGenerator.ClassifyBiome(p.x, p.z);

                // Jangan biarkan pohon tumbuh menempel di dinding tebing batu terjal atau puncak es gletser ekstrem
                if (!inVillage && (normal.y < 0.62f || (biome == SmoothMinecraftWorldGenerator.BiomeKind.TaigaSnow && meshY > 44f)))
                {
                    toDestroy.Add(ch.gameObject);
                    continue;
                }

                RealisticTreeBuilder.AnchorTreeToTerrain(ch);
                validTreePositions.Add(new Vector2(p.x, p.z));
            }

            for (int i = 0; i < toDestroy.Count; i++)
            {
                if (toDestroy[i] != null) Object.DestroyImmediate(toDestroy[i]);
            }
        }

        private static void SnapNaturePassRecursive(
            Transform parent, List<Vector2> validTreePositions,
            Material barkMat, Material summerLeafMat, Material autumnLeafMat)
        {
            var toDestroy = new List<GameObject>();
            var newShrubSpawns = new List<(Vector3 pos, float scale, RealisticBushBuilder.ShrubStyle style)>();

            for (int i = 0; i < parent.childCount; i++)
            {
                var ch = parent.GetChild(i);
                if (ch == null) continue;

                string n = ch.name;
                if (n == "--- 3D WILDFLOWERS ---" || n.StartsWith("Chunk_"))
                {
                    SnapNaturePassRecursive(ch, validTreePositions, barkMat, summerLeafMat, autumnLeafMat);
                    continue;
                }

                // Lewati pohon yang sudah diproses di Pass Pertama
                if (n.StartsWith("Realistic_") && !n.StartsWith("Realistic_Forest_Bush") && (n.Contains("Tree") || n.Contains("Oak")))
                    continue;

                Vector3 p = ch.position;
                bool inVillage = SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(p.x, p.z);
                bool hasPickup = ch.GetComponent<ResourcePickup>() != null;

                // 1. Hapus seluruh TrunkPlant_01a yang menempel langsung tepat di batang pohon realistis
                if (n.Contains("TrunkPlant") && !hasPickup)
                {
                    toDestroy.Add(ch.gameObject);
                    continue;
                }

                // Cek gua & danau untuk semua objek alam luar
                if (!inVillage && !n.Contains("Altar") &&
                    (SmoothMinecraftWorldGenerator.IsInsideCaveEntranceHole(p.x, p.z, 3.8f) ||
                     SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(p.x, p.z, 1.0f)))
                {
                    toDestroy.Add(ch.gameObject);
                    continue;
                }

                SmoothMinecraftWorldGenerator.SampleMeshSurface(p.x, p.z, out float meshY, out Vector3 normal);
                SmoothMinecraftWorldGenerator.SampleBiomeVertexColor(p.x, p.z, meshY, out float nonGrassFactor);

                // 2. Ganti model semak low-poly EA03_Nature_Bush* dekoratif dengan Realistic_Forest_Bush botani
                if (n.Contains("EA03_Nature_Bush") && !hasPickup)
                {
                    toDestroy.Add(ch.gameObject);

                    if (!inVillage && (normal.y < 0.66f || nonGrassFactor > 0.60f))
                        continue;

                    Vector3 safePos = PushOutsideTreeTrunkRadius(p, validTreePositions, minTrunkDist: 1.95f);
                    if (RealisticGrassBuilder.IsPositionOnStoneOrRoad(safePos)) continue;
                    if (SmoothMinecraftWorldGenerator.IsInsideCaveEntranceHole(safePos.x, safePos.z, 3.8f) ||
                        SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(safePos.x, safePos.z, 1.0f))
                        continue;

                    var biome = SmoothMinecraftWorldGenerator.ClassifyBiome(safePos.x, safePos.z);
                    var style = biome == SmoothMinecraftWorldGenerator.BiomeKind.TaigaSnow
                        ? RealisticBushBuilder.ShrubStyle.AlpineFern
                        : (biome == SmoothMinecraftWorldGenerator.BiomeKind.SwampWetland ? RealisticBushBuilder.ShrubStyle.ForestBush : RealisticBushBuilder.ShrubStyle.ForestBush);

                    float sc = Mathf.Clamp(ch.localScale.y * 0.92f, 0.72f, 1.18f);
                    newShrubSpawns.Add((safePos, sc, style));
                    continue;
                }

                // 3. Semak botani yang sudah ada
                if (n.StartsWith("Realistic_Forest_Bush"))
                {
                    if (!inVillage && (normal.y < 0.66f || nonGrassFactor > 0.60f))
                    {
                        toDestroy.Add(ch.gameObject);
                        continue;
                    }
                    Vector3 safePos = PushOutsideTreeTrunkRadius(p, validTreePositions, minTrunkDist: 1.95f);
                    ch.position = safePos;
                    RealisticBushBuilder.AnchorShrubToTerrain(ch);
                    continue;
                }

                // 4. Rumput & Bunga di Lereng Bukit
                if (n == "Grass_Tuft")
                {
                    if (!inVillage && (normal.y < 0.66f || nonGrassFactor > 0.58f))
                    {
                        toDestroy.Add(ch.gameObject);
                        continue;
                    }
                    RealisticGrassBuilder.AnchorGrassToTerrain(ch);
                    continue;
                }

                if (n.StartsWith("Flower_"))
                {
                    if (!inVillage && (normal.y < 0.68f || nonGrassFactor > 0.54f))
                    {
                        toDestroy.Add(ch.gameObject);
                        continue;
                    }
                    RealisticFlowerBuilder.AnchorFlowerToTerrain(ch);
                    continue;
                }

                // 5. Batu & objek lingkungan di luar desa
                if (!inVillage && !n.Contains("Altar"))
                {
                    float scale = Mathf.Max(0.4f, ch.localScale.y);
                    float slopeDrop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(p.x, p.z, 0.9f * scale);
                    float sink = hasPickup
                        ? Mathf.Clamp(0.04f + slopeDrop * 0.35f, 0.03f, 0.45f)
                        : Mathf.Clamp(0.16f + slopeDrop * 0.50f, 0.12f, 1.1f);
                    ch.position = new Vector3(p.x, meshY - sink, p.z);
                }
            }

            for (int i = 0; i < toDestroy.Count; i++)
            {
                if (toDestroy[i] != null) Object.DestroyImmediate(toDestroy[i]);
            }

            for (int i = 0; i < newShrubSpawns.Count; i++)
            {
                var item = newShrubSpawns[i];
                Material leafMat = item.style == RealisticBushBuilder.ShrubStyle.AutumnShrub ? autumnLeafMat : summerLeafMat;
                RealisticBushBuilder.BuildForestShrub(item.pos, item.scale, parent, item.style, barkMat, leafMat, snapAndTiltToTerrain: true);
            }
        }

        private static Vector3 PushOutsideTreeTrunkRadius(Vector3 pos, List<Vector2> treePositions, float minTrunkDist)
        {
            Vector2 p2 = new Vector2(pos.x, pos.z);
            float minSq = minTrunkDist * minTrunkDist;

            for (int i = 0; i < treePositions.Count; i++)
            {
                Vector2 t = treePositions[i];
                Vector2 diff = p2 - t;
                float dSq = diff.sqrMagnitude;
                if (dSq < minSq)
                {
                    Vector2 pushDir = dSq > 0.001f ? diff.normalized : new Vector2(0.8f, 0.6f).normalized;
                    p2 = t + pushDir * (minTrunkDist + 0.35f);
                }
            }

            return new Vector3(p2.x, pos.y, p2.y);
        }

        private static void PopulateMultiBiomeSmoothFlora()
        {
            var old = GameObject.Find(BiomeFloraRootName);
            while (old != null)
            {
                Object.DestroyImmediate(old);
                old = GameObject.Find(BiomeFloraRootName);
            }

            // Pastikan mesh batu prosedural diregenerasi bersih agar tidak memakai cache asset lama
            cachedRockMeshes = null;
            const string rockAssetPath = AssetDir + "/Mesh_NaturalRocks.asset";
            if (AssetDatabase.LoadMainAssetAtPath(rockAssetPath) != null)
                AssetDatabase.DeleteAsset(rockAssetPath);

            var floraRoot = new GameObject(BiomeFloraRootName);
            var chunkMap = new Dictionary<Vector2Int, Transform>();

            Transform GetChunkParent(float wx, float wz)
            {
                int cx = Mathf.FloorToInt(wx / 25f);
                int cz = Mathf.FloorToInt(wz / 25f);
                var key = new Vector2Int(cx, cz);
                if (!chunkMap.TryGetValue(key, out Transform tr) || tr == null)
                {
                    var go = new GameObject($"Chunk_{cx}_{cz}");
                    go.transform.SetParent(floraRoot.transform, false);
                    tr = go.transform;
                    chunkMap[key] = tr;
                }
                return tr;
            }

            var barkMat       = AssetMaterialSetup.SetupProceduralBarkMaterial(birch: false);
            var birchBarkMat  = AssetMaterialSetup.SetupProceduralBarkMaterial(birch: true);
            var summerLeafMat = AssetMaterialSetup.SetupProceduralFoliageMaterial("SUMMER");
            var springLeafMat = AssetMaterialSetup.SetupProceduralFoliageMaterial("SPRING");
            var autumnLeafMat = AssetMaterialSetup.SetupProceduralFoliageMaterial("AUTUMN");
            var grassTuftMat  = AssetMaterialSetup.SetupGrassMaterial();

            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material cactusMat     = MakeSharedBiomeMat(AssetDir + "/M_BiomeCactus.mat", litShader, new Color(0.18f, 0.52f, 0.19f), 0.22f);
            Material sandRockMat   = MakeSharedBiomeMat(AssetDir + "/M_BiomeSandstone.mat", litShader, new Color(0.82f, 0.70f, 0.45f), 0.08f);
            Material mesaRockMat   = MakeSharedBiomeMat(AssetDir + "/M_BiomeTerracotta.mat", litShader, new Color(0.74f, 0.39f, 0.23f), 0.08f);
            Material snowRockMat   = MakeSharedBiomeMat(AssetDir + "/M_BiomeAlpineStone.mat", litShader, new Color(0.55f, 0.58f, 0.62f), 0.12f);
            Material forestRockMat = MakeSharedBiomeMat(AssetDir + "/M_BiomeForestStone.mat", litShader, new Color(0.46f, 0.45f, 0.42f), 0.10f);
            Material mossyRockMat  = MakeSharedBiomeMat(AssetDir + "/M_BiomeMossyStone.mat", litShader, new Color(0.39f, 0.44f, 0.34f), 0.12f);
            Material snowCapMat    = MakeSharedBiomeMat(AssetDir + "/M_BiomeSnowCap.mat", litShader, new Color(0.94f, 0.97f, 1.0f), 0.18f);

            Material GetBiomeRockMat(SmoothMinecraftWorldGenerator.BiomeKind b)
            {
                switch (b)
                {
                    case SmoothMinecraftWorldGenerator.BiomeKind.DesertSavanna: return sandRockMat;
                    case SmoothMinecraftWorldGenerator.BiomeKind.BadlandsMesa:  return mesaRockMat;
                    case SmoothMinecraftWorldGenerator.BiomeKind.TaigaSnow:     return snowRockMat;
                    case SmoothMinecraftWorldGenerator.BiomeKind.SwampWetland:  return mossyRockMat;
                    default:                                                   return forestRockMat;
                }
            }

            var rng = new System.Random(20260707);
            const float step = 22f;
            const float maxBound = 455f;

            void SpawnHillGroundCluster(float cx, float cz, float baseY, Vector3 normal, SmoothMinecraftWorldGenerator.BiomeKind biome, float nonGrassFactor, Transform chunkParent)
            {
                if (normal.y < 0.68f || nonGrassFactor > 0.52f) return;
                if (biome == SmoothMinecraftWorldGenerator.BiomeKind.TaigaSnow && baseY > 22.5f) return;
                if (biome == SmoothMinecraftWorldGenerator.BiomeKind.DesertSavanna || biome == SmoothMinecraftWorldGenerator.BiomeKind.BadlandsMesa) return;

                if (grassTuftMat != null)
                {
                    int tuftCount = biome == SmoothMinecraftWorldGenerator.BiomeKind.TaigaSnow ? rng.Next(4, 7) : rng.Next(5, 9);
                    for (int g = 0; g < tuftCount; g++)
                    {
                        float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                        float rad = 0.4f + (float)rng.NextDouble() * 3.6f;
                        float gx = cx + Mathf.Cos(ang) * rad;
                        float gz = cz + Mathf.Sin(ang) * rad;
                        if (SmoothMinecraftWorldGenerator.IsInsideCaveEntranceHole(gx, gz, 4f) ||
                            SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(gx, gz, 1.2f))
                            continue;
                        RealisticGrassBuilder.BuildGrassTuft(new Vector3(gx, baseY, gz), 0.85f + (float)rng.NextDouble() * 0.42f, chunkParent, grassTuftMat);
                    }
                }

                // Bunga liar alami di lereng bukit hijau & padang bunga kaki gunung
                bool allowFlowers = biome == SmoothMinecraftWorldGenerator.BiomeKind.Plains ||
                                    biome == SmoothMinecraftWorldGenerator.BiomeKind.BirchForest ||
                                    (biome == SmoothMinecraftWorldGenerator.BiomeKind.TaigaSnow && baseY < 18f);
                if (allowFlowers && rng.NextDouble() < 0.48)
                {
                    int fCount = rng.Next(3, 6);
                    RealisticFlowerBuilder.FlowerColor preferredCol = biome == SmoothMinecraftWorldGenerator.BiomeKind.Plains
                        ? (RealisticFlowerBuilder.FlowerColor)rng.Next(0, 5)
                        : (rng.Next(0, 3) == 0 ? RealisticFlowerBuilder.FlowerColor.WhiteDaisy
                          : (rng.Next(0, 2) == 0 ? RealisticFlowerBuilder.FlowerColor.SkyBluebell : RealisticFlowerBuilder.FlowerColor.MysticPurple));

                    for (int f = 0; f < fCount; f++)
                    {
                        float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                        float rad = 0.25f + (float)rng.NextDouble() * 2.6f;
                        float fx = cx + Mathf.Cos(ang) * rad;
                        float fz = cz + Mathf.Sin(ang) * rad;
                        if (SmoothMinecraftWorldGenerator.IsInsideCaveEntranceHole(fx, fz, 4f) ||
                            SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(fx, fz, 1.2f))
                            continue;
                        RealisticFlowerBuilder.BuildFlower(new Vector3(fx, baseY, fz), preferredCol, 0.82f + (float)rng.NextDouble() * 0.35f, chunkParent);
                    }
                }
            }

            void SpawnSafeShrubNearTree(Vector3 treePos, Transform chunkParent, RealisticBushBuilder.ShrubStyle style)
            {
                if (rng.NextDouble() > 0.48) return;
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float dist = 2.0f + (float)rng.NextDouble() * 1.2f;
                float sx = treePos.x + Mathf.Cos(ang) * dist;
                float sz = treePos.z + Mathf.Sin(ang) * dist;
                if (SmoothMinecraftWorldGenerator.IsInsideCaveEntranceHole(sx, sz, 4f) ||
                    SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(sx, sz, 1.2f))
                    return;

                SmoothMinecraftWorldGenerator.SampleMeshSurface(sx, sz, out float sy, out Vector3 sn);
                if (sn.y < 0.66f) return;
                SmoothMinecraftWorldGenerator.SampleBiomeVertexColor(sx, sz, sy, out float nonGrass);
                if (nonGrass > 0.58f) return;

                Material leafMat = style == RealisticBushBuilder.ShrubStyle.AutumnShrub ? autumnLeafMat : summerLeafMat;
                RealisticBushBuilder.BuildForestShrub(new Vector3(sx, sy, sz), 0.78f + (float)rng.NextDouble() * 0.38f, chunkParent, style, barkMat, leafMat);
            }

            // Pass 1: Sebar formasi batu alami di perbukitan lingkar dalam (80m..156m tepat di luar desa)
            for (float ix = -156f; ix <= 156f; ix += 20f)
            {
                for (float iz = -156f; iz <= 156f; iz += 20f)
                {
                    float rx = ix + ((float)rng.NextDouble() - 0.5f) * 14f;
                    float rz = iz + ((float)rng.NextDouble() - 0.5f) * 14f;
                    if (Mathf.Abs(rx) < 80f && Mathf.Abs(rz) < 70f) continue;
                    if (SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(rx, rz)) continue;
                    if (SmoothMinecraftWorldGenerator.ComputeWildernessMask(rx, rz) < 0.55f) continue;
                    if (SmoothMinecraftWorldGenerator.IsInsideCaveEntranceHole(rx, rz, 8.5f)) continue;
                    if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(rx, rz, 2.2f)) continue;

                    SmoothMinecraftWorldGenerator.SampleMeshSurface(rx, rz, out float ry, out Vector3 rn);
                    if (rn.y < 0.42f) continue;
                    Vector3 rPos = new Vector3(rx, ry, rz);
                    if (RealisticGrassBuilder.IsPositionOnStoneOrRoad(rPos)) continue;

                    float rockRoll = Mathf.PerlinNoise(410f + rx * 0.035f, 620f + rz * 0.035f);
                    if (rockRoll > 0.44f || rn.y < 0.66f)
                    {
                        var rBiome = SmoothMinecraftWorldGenerator.ClassifyBiome(rx, rz);
                        float rScale = 0.85f + (float)rng.NextDouble() * 1.15f;
                        BuildSmoothBoulders(GetChunkParent(rx, rz), rPos, rn, GetBiomeRockMat(rBiome), rScale, rng);
                    }
                }
            }

            for (float gx = -maxBound; gx <= maxBound; gx += step)
            {
                for (float gz = -maxBound; gz <= maxBound; gz += step)
                {
                    float x = gx + ((float)rng.NextDouble() - 0.5f) * 15f;
                    float z = gz + ((float)rng.NextDouble() - 0.5f) * 15f;

                    // Lewati area desa & sabuk hutan dalam (±155m sudah sangat lebat oleh pohon desa)
                    if (Mathf.Abs(x) < 156f && Mathf.Abs(z) < 156f) continue;

                    // Hanya isi area alam liar murni (bukan jalan raya atau hub bangunan zona ekspansi)
                    if (SmoothMinecraftWorldGenerator.ComputeWildernessMask(x, z) < 0.72f) continue;
                    if (SmoothMinecraftWorldGenerator.IsInsideCaveEntranceHole(x, z, 10f)) continue;
                    if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(x, z, 2.2f)) continue;

                    SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float y, out Vector3 n);
                    SmoothMinecraftWorldGenerator.SampleBiomeVertexColor(x, z, y, out float nonGrassFactor);
                    var parentChunk = GetChunkParent(x, z);
                    var biome = SmoothMinecraftWorldGenerator.ClassifyBiome(x, z);

                    // Tebar hamparan rumput & bunga lereng bukit alami sebelum menyeleksi kerapatan pohon
                    if (n.y >= 0.68f)
                    {
                        float herbNoise = Mathf.PerlinNoise(820f + x * 0.025f, 940f + z * 0.025f);
                        if (herbNoise > 0.34f)
                        {
                            SpawnHillGroundCluster(x, z, y, n, biome, nonGrassFactor, parentChunk);
                        }
                    }

                    // Lereng agak curam (tanpa pohon): tanam singkapan batu alami agar tebing tidak terlihat kosong
                    if (n.y < 0.66f)
                    {
                        if (n.y >= 0.38f && rng.NextDouble() < 0.58)
                        {
                            BuildSmoothBoulders(parentChunk, new Vector3(x, y, z), n, GetBiomeRockMat(biome), 1.35f + (float)rng.NextDouble() * 1.3f, rng);
                        }
                        continue;
                    }

                    float density = Mathf.PerlinNoise(300f + x * 0.015f, 500f + z * 0.015f);
                    if (density < 0.36f)
                    {
                        // Di padang terbuka dengan kerapatan pohon rendah, tetap munculkan kelompok batu alami
                        if (rng.NextDouble() < 0.42)
                        {
                            BuildSmoothBoulders(parentChunk, new Vector3(x, y, z), n, GetBiomeRockMat(biome), 0.95f + (float)rng.NextDouble() * 1.15f, rng);
                        }
                        continue;
                    }

                    Vector3 pos = new Vector3(x, y, z);
                    double roll = rng.NextDouble();

                    switch (biome)
                    {
                        case SmoothMinecraftWorldGenerator.BiomeKind.DesertSavanna:
                            if (roll < 0.40)
                                BuildSmoothDesertCactus(parentChunk, pos, 1.0f + (float)rng.NextDouble() * 0.65f, (float)rng.NextDouble() * 360f, cactusMat);
                            else if (roll < 0.68)
                                BuildSmoothBoulders(parentChunk, pos, n, sandRockMat, 1.4f + (float)rng.NextDouble() * 1.4f, rng);
                            else if (roll < 0.82 && x < 240f)
                                RealisticTreeBuilder.BuildAutumnOakTree(pos, 0.95f + (float)rng.NextDouble() * 0.4f, parentChunk, barkMat, autumnLeafMat);
                            break;

                        case SmoothMinecraftWorldGenerator.BiomeKind.TaigaSnow:
                            if (roll < 0.65 && y <= 43f)
                            {
                                float pScale = 1.15f + (float)rng.NextDouble() * 0.65f;
                                RealisticTreeBuilder.BuildPineTree(pos, pScale, parentChunk, barkMat, summerLeafMat);
                                if (y < 22f)
                                    SpawnSafeShrubNearTree(pos, parentChunk, RealisticBushBuilder.ShrubStyle.AlpineFern);

                                if (y > 22f)
                                {
                                    // Topi salju lembut mengikuti kontur kemiringan lereng gunung
                                    float driftDrop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(x, z, 1.1f);
                                    var drift = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                                    drift.name = "SnowDrift";
                                    drift.transform.SetParent(parentChunk, false);
                                    drift.transform.position = pos + new Vector3(0f, -0.14f - driftDrop * 0.55f, 0f);
                                    drift.transform.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, n, 0.85f).normalized);
                                    drift.transform.localScale = new Vector3(2.4f, 0.42f, 2.4f);
                                    drift.GetComponent<Renderer>().sharedMaterial = snowCapMat;
                                    Object.DestroyImmediate(drift.GetComponent<Collider>());
                                }
                            }
                            else if (roll < 0.90)
                            {
                                BuildSmoothBoulders(parentChunk, pos, n, snowRockMat, 1.45f + (float)rng.NextDouble() * 1.75f, rng);
                            }
                            break;

                        case SmoothMinecraftWorldGenerator.BiomeKind.BirchForest:
                            if (roll < 0.54)
                            {
                                RealisticTreeBuilder.BuildBirchTree(pos, 1.05f + (float)rng.NextDouble() * 0.5f, parentChunk, birchBarkMat, springLeafMat);
                                SpawnSafeShrubNearTree(pos, parentChunk, RealisticBushBuilder.ShrubStyle.ForestBush);
                            }
                            else if (roll < 0.78)
                            {
                                RealisticTreeBuilder.BuildOakTree(pos, 1.05f + (float)rng.NextDouble() * 0.5f, parentChunk, barkMat, summerLeafMat);
                                SpawnSafeShrubNearTree(pos, parentChunk, RealisticBushBuilder.ShrubStyle.ForestBush);
                            }
                            else
                            {
                                BuildSmoothBoulders(parentChunk, pos, n, mossyRockMat, 1.05f + (float)rng.NextDouble() * 1.15f, rng);
                            }
                            break;

                        case SmoothMinecraftWorldGenerator.BiomeKind.BadlandsMesa:
                            if (roll < 0.50)
                                BuildSmoothMesaArchOrSpire(parentChunk, pos, mesaRockMat, rng);
                            else if (roll < 0.85)
                                BuildSmoothBoulders(parentChunk, pos, n, mesaRockMat, 1.6f + (float)rng.NextDouble() * 1.8f, rng);
                            break;

                        case SmoothMinecraftWorldGenerator.BiomeKind.SwampWetland:
                            if (roll < 0.60)
                            {
                                RealisticTreeBuilder.BuildAutumnOakTree(pos, 1.0f + (float)rng.NextDouble() * 0.55f, parentChunk, barkMat, summerLeafMat);
                                SpawnSafeShrubNearTree(pos, parentChunk, RealisticBushBuilder.ShrubStyle.ForestBush);
                            }
                            else if (roll < 0.88)
                            {
                                BuildSmoothBoulders(parentChunk, pos, n, mossyRockMat, 1.0f + (float)rng.NextDouble() * 1.1f, rng);
                            }
                            break;

                        default: // Plains
                            if (roll < 0.42)
                            {
                                RealisticTreeBuilder.BuildOakTree(pos, 1.05f + (float)rng.NextDouble() * 0.45f, parentChunk, barkMat, summerLeafMat);
                                SpawnSafeShrubNearTree(pos, parentChunk, RealisticBushBuilder.ShrubStyle.ForestBush);
                            }
                            else if (roll < 0.62)
                            {
                                RealisticTreeBuilder.BuildBirchTree(pos, 1.0f + (float)rng.NextDouble() * 0.4f, parentChunk, birchBarkMat, springLeafMat);
                                SpawnSafeShrubNearTree(pos, parentChunk, RealisticBushBuilder.ShrubStyle.ForestBush);
                            }
                            else if (roll < 0.88)
                            {
                                BuildSmoothBoulders(parentChunk, pos, n, forestRockMat, 1.05f + (float)rng.NextDouble() * 1.35f, rng);
                            }
                            break;
                    }
                }
            }

            // Hiasi tepi 4 Danau & Oasis alami dengan pohon teduh, batu tepi pantai, rumput, & bunga tepian
            for (int i = 0; i < SmoothMinecraftWorldGenerator.NaturalLakes.Length; i++)
            {
                var lk = SmoothMinecraftWorldGenerator.NaturalLakes[i];
                bool isOasis = lk.name.Contains("Oasis");
                for (int a = 0; a < 10; a++)
                {
                    float ang = (a / 10f) * Mathf.PI * 2f + 0.25f;
                    float r = lk.radius + 3.2f + (a % 3) * 1.8f;
                    float lx = lk.centerXZ.x + Mathf.Cos(ang) * r;
                    float lz = lk.centerXZ.y + Mathf.Sin(ang) * r;
                    if (SmoothMinecraftWorldGenerator.ComputeWildernessMask(lx, lz) < 0.5f) continue;

                    SmoothMinecraftWorldGenerator.SampleMeshSurface(lx, lz, out float ly, out Vector3 ln);
                    var chParent = GetChunkParent(lx, lz);
                    Vector3 lPos = new Vector3(lx, ly, lz);

                    if (a % 2 == 0)
                    {
                        if (isOasis)
                            RealisticTreeBuilder.BuildBirchTree(lPos, 1.15f, chParent, barkMat, summerLeafMat);
                        else
                            RealisticTreeBuilder.BuildBirchTree(lPos, 1.25f, chParent, birchBarkMat, springLeafMat);
                    }
                    else
                    {
                        BuildSmoothBoulders(chParent, lPos, ln, isOasis ? sandRockMat : snowRockMat, 1.1f, rng);
                    }

                    if (!isOasis && ln.y >= 0.68f)
                    {
                        SmoothMinecraftWorldGenerator.SampleBiomeVertexColor(lx, lz, ly, out float lakeNonGrass);
                        if (lakeNonGrass < 0.50f && grassTuftMat != null)
                        {
                            for (int lg = 0; lg < 4; lg++)
                            {
                                Vector2 off = new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 2.5f;
                                if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(lx + off.x, lz + off.y, 1.0f)) continue;
                                RealisticGrassBuilder.BuildGrassTuft(new Vector3(lx + off.x, ly, lz + off.y), 0.95f, chParent, grassTuftMat);
                            }
                            if (!SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(lx + 0.6f, lz - 0.5f, 1.0f))
                                RealisticFlowerBuilder.BuildFlower(lPos + new Vector3(0.6f, 0f, -0.5f), RealisticFlowerBuilder.FlowerColor.SkyBluebell, 0.95f, chParent);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Kaktus Gurun 3D Halus (batang kapsul membulat + cabang melengkung mulus, tertanam kokoh di lereng bukit pasir).
        /// </summary>
        private static void BuildSmoothDesertCactus(Transform parent, Vector3 pos, float scale, float yaw, Material mat)
        {
            float slopeDrop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(pos.x, pos.z, 0.5f * scale);
            float sink = Mathf.Clamp(0.28f * scale + slopeDrop * 0.55f, 0.25f, 0.9f);

            var g = new GameObject("DesertCactus_Smooth");
            g.transform.SetParent(parent, false);
            g.transform.position = new Vector3(pos.x, pos.y - sink, pos.z);
            g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            g.transform.localScale = Vector3.one * scale;

            var trunk = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            trunk.name = "Trunk";
            trunk.transform.SetParent(g.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            trunk.transform.localScale = new Vector3(0.46f, 1.45f, 0.46f);
            trunk.GetComponent<Renderer>().sharedMaterial = mat;

            foreach (float side in new[] { -1f, 1f })
            {
                float hArm = side < 0f ? 1.15f : 1.55f;
                var elbow = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                elbow.name = "ArmHoriz";
                elbow.transform.SetParent(g.transform, false);
                elbow.transform.localPosition = new Vector3(side * 0.36f, hArm, 0f);
                elbow.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                elbow.transform.localScale = new Vector3(0.30f, 0.32f, 0.30f);
                elbow.GetComponent<Renderer>().sharedMaterial = mat;
                Object.DestroyImmediate(elbow.GetComponent<Collider>());

                var upArm = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                upArm.name = "ArmUp";
                upArm.transform.SetParent(g.transform, false);
                upArm.transform.localPosition = new Vector3(side * 0.58f, hArm + 0.42f, 0f);
                upArm.transform.localScale = new Vector3(0.30f, 0.48f, 0.30f);
                upArm.GetComponent<Renderer>().sharedMaterial = mat;
                Object.DestroyImmediate(upArm.GetComponent<Collider>());
            }
        }

        private static Mesh[] cachedRockMeshes;

        private static Mesh GetOrCreateNaturalRockMesh(int variant)
        {
            variant = Mathf.Clamp(variant, 0, 2);
            if (cachedRockMeshes != null && cachedRockMeshes[variant] != null)
                return cachedRockMeshes[variant];

            const string rockAssetPath = AssetDir + "/Mesh_NaturalRocks.asset";
            var existingAll = AssetDatabase.LoadAllAssetsAtPath(rockAssetPath);
            if (existingAll != null && existingAll.Length > 0)
            {
                cachedRockMeshes = new Mesh[3];
                foreach (var obj in existingAll)
                {
                    if (obj is Mesh m)
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            if (m.name == $"NaturalRockMesh_{k}") cachedRockMeshes[k] = m;
                        }
                    }
                }
                if (cachedRockMeshes[variant] != null) return cachedRockMeshes[variant];
            }

            cachedRockMeshes = new Mesh[3];
            for (int v = 0; v < 3; v++)
            {
                cachedRockMeshes[v] = BuildProceduralRockMesh(v);
                if (v == 0) AssetDatabase.CreateAsset(cachedRockMeshes[v], rockAssetPath);
                else AssetDatabase.AddObjectToAsset(cachedRockMeshes[v], rockAssetPath);
            }
            return cachedRockMeshes[variant];
        }

        private static Mesh BuildProceduralRockMesh(int variant)
        {
            // Ambil mesh bola bawaan Unity agar urutan segitiga (winding) 100% dijamin menghadap keluar!
            var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh baseMesh = temp.GetComponent<MeshFilter>().sharedMesh;
            var mesh = Object.Instantiate(baseMesh);
            Object.DestroyImmediate(temp);

            mesh.name = $"NaturalRockMesh_{variant}";
            var verts = mesh.vertices;
            float seedOff = variant * 37.3f + 11.7f;

            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 dir = verts[i].normalized;
                float n1 = Mathf.PerlinNoise(seedOff + dir.x * 1.4f + dir.y * 0.9f, seedOff + dir.z * 1.4f - dir.y * 0.7f);
                float n2 = Mathf.PerlinNoise(seedOff * 2.1f + dir.z * 2.5f, seedOff + dir.x * 2.5f + dir.y * 1.3f);
                float rad = 0.74f + n1 * 0.30f + n2 * 0.12f;
                // Pipihkan bagian bawah (tanpa mengecilkan lebar alas) agar batu menapak lebar di lereng
                float yMul = (variant == 2 ? 0.90f : 0.74f) * (dir.y < 0f ? 0.68f : 1.0f);

                verts[i] = new Vector3(
                    dir.x * rad * (variant == 1 ? 1.25f : 1.05f),
                    dir.y * rad * yMul,
                    dir.z * rad * (variant == 0 ? 1.15f : 0.95f)
                );
            }

            mesh.vertices = verts;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void BuildSmoothBoulders(Transform parent, Vector3 pos, Vector3 normal, Material mat, float scale, System.Random rng)
        {
            float slopeDrop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(pos.x, pos.z, 1.0f * scale);
            float sink = Mathf.Clamp(0.32f * scale + slopeDrop * 0.72f, 0.28f, 1.85f);

            var grp = new GameObject("NaturalBoulderCluster");
            grp.transform.SetParent(parent, false);
            grp.transform.position = new Vector3(pos.x, pos.y - sink, pos.z);
            grp.transform.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, normal, 0.65f).normalized);

            int count = rng.Next(2, 5); // 1 batu utama + 1..3 batu pendamping/kerikil
            for (int i = 0; i < count; i++)
            {
                var b = new GameObject($"Boulder_{i}");
                b.transform.SetParent(grp.transform, false);

                float ang = (i / (float)Mathf.Max(1, count - 1)) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.8f;
                float dist = (i == 0) ? 0f : (0.55f + (float)rng.NextDouble() * 0.65f) * scale;
                float s = (i == 0 ? 1.0f : (0.34f + (float)rng.NextDouble() * 0.36f)) * scale;

                b.transform.localPosition = new Vector3(Mathf.Cos(ang) * dist, (i == 0 ? 0.06f : -0.02f) * scale, Mathf.Sin(ang) * dist);
                b.transform.localRotation = Quaternion.Euler((float)rng.NextDouble() * 20f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 20f);
                b.transform.localScale = new Vector3(s * 1.20f, s * 0.86f, s * 1.05f);

                Mesh rockMesh = GetOrCreateNaturalRockMesh((i + rng.Next(0, 3)) % 3);
                b.AddComponent<MeshFilter>().sharedMesh = rockMesh;
                b.AddComponent<MeshRenderer>().sharedMaterial = mat;
                if (i == 0)
                {
                    var mc = b.AddComponent<MeshCollider>();
                    mc.sharedMesh = rockMesh;
                    mc.convex = true;
                }
                else if (s >= 0.45f)
                {
                    // Beri SphereCollider ringan pada batu pendamping agar pemain & kamera tidak menembus batu
                    var sc = b.AddComponent<SphereCollider>();
                    sc.radius = 0.72f;
                }
            }
        }

        private static void BuildSmoothMesaArchOrSpire(Transform parent, Vector3 pos, Material mat, System.Random rng)
        {
            float slopeDrop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(pos.x, pos.z, 1.4f);
            float sink = Mathf.Clamp(0.35f + slopeDrop * 0.70f, 0.35f, 1.8f);

            var spire = new GameObject("BadlandsHoodoo_Smooth");
            spire.transform.SetParent(parent, false);
            spire.transform.position = new Vector3(pos.x, pos.y - sink, pos.z);

            float baseH = 2.8f + (float)rng.NextDouble() * 2.6f;
            for (int lvl = 0; lvl < 3; lvl++)
            {
                var seg = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                seg.name = $"HoodooLayer_{lvl}";
                seg.transform.SetParent(spire.transform, false);
                float w = Mathf.Lerp(2.4f, 1.25f, lvl / 2f);
                seg.transform.localPosition = new Vector3(0f, lvl * (baseH * 0.42f) + 0.5f, 0f);
                seg.transform.localScale = new Vector3(w, baseH * 0.58f, w * 0.9f);
                seg.GetComponent<Renderer>().sharedMaterial = mat;
                if (lvl > 0) Object.DestroyImmediate(seg.GetComponent<Collider>());
            }
        }

        private static Material GetOrCreateSmoothTerrainMaterial()
        {
            var shader = Shader.Find("Eldara/MinecraftSmoothTerrainURP")
                      ?? Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("Standard");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(TerrainMatP);
            if (mat == null)
            {
                mat = new Material(shader) { name = "M_MinecraftSmoothTerrain" };
                AssetDatabase.CreateAsset(mat, TerrainMatP);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }

            var grassTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/SlavicWorld/Textures/Clean_Grass_Meadow.png")
                        ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/SlavicWorld/Textures/Flower_Grass.png");
            var normTex  = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/SlavicWorld/Textures/Flower_Grass_NM.png");

            if (grassTex != null && mat.HasProperty("_GrassMap"))
                mat.SetTexture("_GrassMap", grassTex);
            if (normTex != null && mat.HasProperty("_BumpMap"))
                mat.SetTexture("_BumpMap", normTex);
            if (mat.HasProperty("_BumpScale"))
                mat.SetFloat("_BumpScale", 0.75f);
            if (mat.HasProperty("_Tiling"))
                mat.SetFloat("_Tiling", 0.07f);
            if (mat.HasProperty("_CliffColor"))
                mat.SetColor("_CliffColor", new Color(0.45f, 0.44f, 0.42f, 1f));
            if (mat.HasProperty("_DeepCliffColor"))
                mat.SetColor("_DeepCliffColor", new Color(0.30f, 0.29f, 0.28f, 1f));
            if (mat.HasProperty("_SnowColor"))
                mat.SetColor("_SnowColor", new Color(0.95f, 0.97f, 1.0f, 1f));

            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateCaveStoneMaterial()
        {
            var shader = Shader.Find("Eldara/MinecraftSmoothTerrainURP")
                      ?? Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("Standard");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(CaveMatP);
            if (mat == null)
            {
                mat = new Material(shader) { name = "M_MinecraftCaveStone" };
                AssetDatabase.CreateAsset(mat, CaveMatP);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }

            var rockTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/SlavicWorld/Textures/Pobbles_Sand_Dirt.png")
                       ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/SlavicWorld/Textures/Clean_Grass_Meadow.png");
            if (rockTex != null && mat.HasProperty("_GrassMap"))
                mat.SetTexture("_GrassMap", rockTex);
            if (mat.HasProperty("_Tiling"))
                mat.SetFloat("_Tiling", 0.20f);
            if (mat.HasProperty("_CliffColor"))
                mat.SetColor("_CliffColor", new Color(0.40f, 0.39f, 0.38f, 1f));
            if (mat.HasProperty("_DeepCliffColor"))
                mat.SetColor("_DeepCliffColor", new Color(0.24f, 0.24f, 0.26f, 1f));

            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateWaterMaterial()
        {
            var waterShader = Shader.Find("Eldara/RealisticWater")
                           ?? Shader.Find("Universal Render Pipeline/Lit")
                           ?? Shader.Find("Standard");
            string path = AssetDir + "/M_MinecraftLakeWater.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(waterShader) { name = "M_MinecraftLakeWater" };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (waterShader != null && mat.shader != waterShader)
            {
                mat.shader = waterShader;
            }

            if (waterShader != null && waterShader.name == "Eldara/RealisticWater")
            {
                mat.SetColor("_DeepColor",    new Color(0.03f, 0.22f, 0.36f, 0.85f));
                mat.SetColor("_ShallowColor", new Color(0.12f, 0.58f, 0.66f, 0.42f));
                mat.SetColor("_FresnelColor", new Color(0.76f, 0.90f, 1.00f, 1.00f));
                mat.SetColor("_FoamColor",    new Color(0.94f, 0.98f, 1.00f, 1.00f));
                mat.SetFloat("_Smoothness",   0.96f);
                mat.SetFloat("_WaveSpeed",    1.15f);
                mat.SetFloat("_WaveScale",    0.65f);
                mat.SetFloat("_WaveStrength", 0.62f);
                mat.SetFloat("_WaveHeight",   0.042f);
                mat.SetFloat("_FoamAmount",   0.85f);
            }
            else if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", new Color(0.12f, 0.48f, 0.68f, 0.82f));
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material MakeSharedBiomeMat(string assetPath, Shader shader, Color albedo, float smoothness)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", albedo);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", albedo);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void PersistSceneMeshesToAsset(GameObject root, string assetPath, bool persistMaterials)
        {
            if (root == null) return;

            if (AssetDatabase.LoadMainAssetAtPath(assetPath) != null)
            {
                AssetDatabase.DeleteAsset(assetPath);
            }

            bool createdMain = false;
            var savedObjects = new HashSet<Object>();

            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                Mesh m = mf.sharedMesh;
                if (AssetDatabase.Contains(m) || savedObjects.Contains(m)) continue;

                if (!createdMain)
                {
                    AssetDatabase.CreateAsset(m, assetPath);
                    createdMain = true;
                }
                else
                {
                    AssetDatabase.AddObjectToAsset(m, assetPath);
                }
                savedObjects.Add(m);
            }

            if (persistMaterials && createdMain)
            {
                foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr == null || mr.sharedMaterial == null) continue;
                    Material mat = mr.sharedMaterial;
                    if (AssetDatabase.Contains(mat) || savedObjects.Contains(mat)) continue;
                    AssetDatabase.AddObjectToAsset(mat, assetPath);
                    savedObjects.Add(mat);
                }
            }
        }

        private static void EnsureAssetDirectory()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/Environment"))
                AssetDatabase.CreateFolder("Assets/_Project/Art", "Environment");
            if (!AssetDatabase.IsValidFolder(AssetDir))
                AssetDatabase.CreateFolder("Assets/_Project/Art/Environment", "MinecraftSmooth");
        }
    }
}
#endif

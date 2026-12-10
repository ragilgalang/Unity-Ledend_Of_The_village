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
        private const string PrefKey     = "Eldara_MinecraftSmoothWorld_V37_FastFiveBiomesHD";
        private const string AssetDir    = "Assets/_Project/Art/Environment/MinecraftSmooth";
        private const string TerrainMatP = AssetDir + "/M_MinecraftSmoothTerrain.mat";
        private const string CaveMatP    = AssetDir + "/M_MinecraftCaveStone.mat";
        private const string ChunksMeshP = AssetDir + "/Mesh_MinecraftSmoothChunks.asset";
        private const string WaterMeshP  = AssetDir + "/Mesh_MinecraftWaterMeshes.asset";
        private const string CavesAssetP = AssetDir + "/Assets_MinecraftSmoothCaves.asset";
        private const string BiomeFloraRootName = "--- MINECRAFT BIOME FLORA ---";
        private static bool isBuildingWorld;

        public static void MarkCurrentVersionBuilt()
        {
            EditorPrefs.SetBool(PrefKey, true);
        }

        [InitializeOnLoadMethod]
        private static void AutoApplyOnLoad()
        {
            EditorSceneManager.sceneOpened -= OnEditorSceneOpened;
            EditorSceneManager.sceneOpened += OnEditorSceneOpened;

            EditorApplication.delayCall += () => TryAutoUpgradeSampleScene();
        }

        private static void OnEditorSceneOpened(Scene scene, OpenSceneMode mode)
        {
            if (isBuildingWorld) return;
            EditorApplication.delayCall += () => TryAutoUpgradeSampleScene();
        }

        private static void TryAutoUpgradeSampleScene()
        {
            if (isBuildingWorld || EditorApplication.isPlayingOrWillChangePlaymode) return;

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || !scene.name.Contains("SampleScene")) return;

            bool missingTerrain = GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName) == null;
            bool hasLegacyCaves = GameObject.Find(SmoothCaveAndMineBuilder.CavesRootName) != null;

            // Hanya jalankan rebuild otomatis bila terrain benar-benar belum ada atau masih ada goa lama.
            // Jangan pernah memicu rebuild + SaveScene 465MB diam-diam saat domain reload / buka scene!
            if (missingTerrain || hasLegacyCaves)
            {
                BuildSmoothMinecraftWorld(saveScene: true);
                EditorPrefs.SetBool(PrefKey, true);
            }
            else
            {
                if (!EditorPrefs.GetBool(PrefKey, false))
                    EditorPrefs.SetBool(PrefKey, true);

                // Hanya perbaiki material jika memang ada chunk yang materialnya hilang/rusak (tanpa SaveAssets tiap reload)
                RestoreTerrainMaterialsIfNeeded();
            }
        }

        private static void RestoreTerrainMaterialsIfNeeded()
        {
            var terrainRoot = GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName);
            if (terrainRoot == null) return;

            bool needsRepair = false;
            foreach (var mr in terrainRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null) continue;
                if (mr.sharedMaterial == null ||
                    (mr.sharedMaterial.shader != null && mr.sharedMaterial.shader.name.StartsWith("Hidden")))
                {
                    needsRepair = true;
                    break;
                }
            }
            if (needsRepair)
            {
                RestoreTerrainMaterials(saveScene: false);
            }
        }

        [MenuItem("Eldara/Dunia/Munculkan Hutan & Pohon di Luar Desa", priority = 12)]
        public static void SpawnOuterForestMenu()
        {
            RemoveAllCavesAndRebuildTerrainMenu();
        }

        [MenuItem("Eldara/Dunia/Hapus Semua Goa & Jurang (Terrain Halus Utuh)", priority = 13)]
        public static void RemoveAllCavesAndRebuildTerrainMenu()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Hentikan Play Mode", "Silakan keluar dari Play Mode terlebih dahulu.", "OK");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.name.Contains("SampleScene"))
            {
                string samplePath = "Assets/Scenes/SampleScene.unity";
                if (System.IO.File.Exists(samplePath))
                    EditorSceneManager.OpenScene(samplePath);
                else
                {
                    EditorUtility.DisplayDialog("Buka SampleScene", "Silakan buka SampleScene (Desa Eldara) terlebih dahulu.", "OK");
                    return;
                }
            }

            BuildSmoothMinecraftWorld(saveScene: true);
            EditorPrefs.SetBool(PrefKey, true);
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
            if (isBuildingWorld) return;
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.name.Contains("SampleScene")) return;

            isBuildingWorld = true;
            try
            {
                EditorUtility.DisplayProgressBar("Membangun Dunia Eldara", "Menyiapkan material & terrain 5 bioma HD...", 0.12f);
                EnsureAssetDirectory();

                Material terrainMat    = GetOrCreateSmoothTerrainMaterial();
                Material caveMat       = GetOrCreateCaveStoneMaterial();
                Material waterMat      = GetOrCreateWaterMaterial();
                Material oceanWaterMat = GetOrCreateOceanWaterMaterial();

                // 1. Sembunyikan bidang rata lama & perluas batas dinding dunia ke ±890m (1800m x 1800m)
                HideLegacyFlatPlanes();
                SmoothMinecraftWorldGenerator.RelocateOuterBoundaryWallsToWorldSize();

                // 2. Bangun 144 Chunk Lanskap 3D Mulus (1800m x 1800m) + Samudra Luas Terbuka & Danau Alami
                EditorUtility.DisplayProgressBar("Membangun Dunia Eldara", "Menyusun 144 chunk terrain HD & Samudra Barat luas...", 0.28f);
                GameObject terrainRoot = SmoothMinecraftWorldGenerator.BuildSmoothWorldTerrain(terrainMat, waterMat, oceanWaterMat);
                PersistSceneMeshesToAsset(terrainRoot, ChunksMeshP, persistMaterials: false);
                var lakesRoot = GameObject.Find(SmoothMinecraftWorldGenerator.LakesRootName);
                if (lakesRoot != null)
                    PersistSceneMeshesToAsset(lakesRoot, WaterMeshP, persistMaterials: false);

                // 2b. Bangun ulang Danau Desa Eldara (-9.5m) agar tiang jembatan, dermaga, batu dasar, rumput air, & ikan pas di dasar baru
                var existingLake = GameObject.Find("Eldara_Grand_Lake") ?? GameObject.Find("Eldara_Grand_River");
                Transform lakeParent = existingLake != null ? existingLake.transform.parent : null;
                Vector3 lakePos = existingLake != null ? existingLake.transform.position : new Vector3(-62f, 0f, 0f);
                if (lakeParent == null)
                {
                    var villageRoot = GameObject.Find("--- DESA ELDARA ---") ?? GameObject.Find("Village");
                    if (villageRoot != null) lakeParent = villageRoot.transform;
                }
                EldaraRiverBuilder.BuildEldaraRiver(lakeParent, lakePos, width: 10f, length: 96f, fishCount: 36);

                // 3. Bersihkan gua lama (tanpa lubang goa)
                GameObject cavesRoot = SmoothCaveAndMineBuilder.BuildAllUndergroundCaves(caveMat, waterMat);
                if (cavesRoot != null)
                {
                    PersistSceneMeshesToAsset(cavesRoot, CavesAssetP, persistMaterials: true);
                }
                else if (AssetDatabase.LoadMainAssetAtPath(CavesAssetP) != null)
                {
                    AssetDatabase.DeleteAsset(CavesAssetP);
                }

                // 3b. Perbarui seluruh mesh pohon dengan sistem akar dalam + semak botani + rumput & bunga lereng
                EditorUtility.DisplayProgressBar("Membangun Dunia Eldara", "Menyiapkan aset pohon & flora 5 bioma HD...", 0.48f);
                RealisticTreeBuilder.RegenerateAllTrunkMeshesWithRoots();
                RealisticBushBuilder.EnsureAllBushMeshes();
                Mesh updatedGrassMesh  = RealisticGrassBuilder.UpdateSharedGrassMeshAsset();
                Mesh updatedFlowerMesh = RealisticFlowerBuilder.UpdateSharedFlowerMeshAsset();

                // 3c. Tata ulang bunga & rumput tepi Danau Desa secara organik (aman di daratan kering & bebas area nelayan)
                EldaraLakeShoreDecorator.RebuildInScene();

                // 4. Sesuaikan ketinggian, kemiringan, dan penggantian semak low-poly untuk pohon, semak, batu, rumput, & bunga
                SnapExistingOuterNatureToTerrain(updatedGrassMesh, updatedFlowerMesh);

                // 5. Tanam vegetasi khas 5 Bioma (Pale Garden, Desert, Ocean, Jungle, Cherry Grove)
                EditorUtility.DisplayProgressBar("Membangun Dunia Eldara", "Menanam pohon Sakura, Pale Oak, Kaktus, Bambu, & Karang...", 0.68f);
                PopulateMultiBiomeSmoothFlora();

                // 5b. Pasang seluruh isi Portal Jungle (Kuil Rimba Bertingkat, Relik Kuno, Kolam Teratai,
                //     148 Pohon Raksasa Rimba Inti, 20 GlowPlant, Herbal, NPC Penjelajah, & 3 Elite Guardian)
                //     langsung ke dataran datar jantung Bioma Jungle (350, 0, 350) tanpa portal/bloat!
                EditorUtility.DisplayProgressBar("Membangun Dunia Eldara", "Memasang Kuil Rimba, Kolam Teratai, & Pohon Raksasa Jungle...", 0.76f);
                EldaraJungleSanctuaryUpgradeTool.InstallJungleSanctuaryInActiveScene(saveScene: false, rebuildTerrainAndOuterForest: false);

                // 6. Perbarui Kedalaman 64m (Tanah & Batu) agar tepi dunia mengikuti kontur gunung
                EditorUtility.DisplayProgressBar("Membangun Dunia Eldara", "Menyusun lapisan bawah tanah 64m & chunk render...", 0.82f);
                WorldDepthSetupTool.ApplyUndergroundDepthToActiveScene(saveScene: false);

                // 7. Segarkan sistem ChunkRenderDistance agar semua chunk bioma baru langsung dikelola bebas lag
                var chunkMgr = Object.FindFirstObjectByType<ChunkRenderDistance>();
                if (chunkMgr != null)
                {
                    chunkMgr.AutoDiscoverChunks();
                }

                Physics.SyncTransforms();

                // 8. Sinkronkan posisi seluruh NPC Nelayan & keranjang ikannya dengan tepi danau & dermaga baru
                CraftingVillagerSetupTool.RelocateLakeFishermenInScene();

                // 9. Hapus seluruh objek Serigala yang masih ada di scene
                AnimalAssetSetup.RemoveAllWolvesInActiveScene();

                EditorUtility.DisplayProgressBar("Membangun Dunia Eldara", "Menyimpan aset & scene...", 0.94f);
                AssetDatabase.SaveAssets();
                EditorPrefs.SetBool(PrefKey, true);
                EditorSceneManager.MarkSceneDirty(scene);
                if (saveScene)
                {
                    EditorSceneManager.SaveScene(scene);
                }

                SceneView.RepaintAll();
                Debug.Log("<color=#00FF88>✓ Dunia Terbuka Desa Eldara 1800m x 1800m (Pale Garden, Desert, Ocean, Jungle, & Cherry Grove) berhasil dibangun!</color>");
            }
            finally
            {
                isBuildingWorld = false;
                EditorUtility.ClearProgressBar();
            }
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

            // Pastikan tidak ada dinding batas dalam ±162m (Barrier_West/East/North/South) yang menghalangi jelajah ke bioma luar
            SmoothMinecraftWorldGenerator.RemoveLegacyInner160Barriers();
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

                // Jangan biarkan pohon tumbuh menempel di dinding tebing batu terjal atau di dasar samudra
                if (!inVillage && (normal.y < 0.62f || (biome == SmoothMinecraftWorldGenerator.BiomeKind.Ocean && meshY < 0.5f)))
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
                    var style = biome == SmoothMinecraftWorldGenerator.BiomeKind.Jungle
                        ? RealisticBushBuilder.ShrubStyle.AlpineFern
                        : RealisticBushBuilder.ShrubStyle.ForestBush;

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

            // Pastikan mesh batu & properti bioma prosedural diregenerasi bersih agar tidak memakai cache asset lama
            cachedRockMeshes = null;
            SmoothBiomePropsBuilder.ResetMeshCaches();
            const string rockAssetPath = AssetDir + "/Mesh_NaturalRocks.asset";
            if (AssetDatabase.LoadMainAssetAtPath(rockAssetPath) != null)
                AssetDatabase.DeleteAsset(rockAssetPath);
            const string propsAssetPath = AssetDir + "/Mesh_SmoothBiomeProps.asset";
            if (AssetDatabase.LoadMainAssetAtPath(propsAssetPath) != null)
                AssetDatabase.DeleteAsset(propsAssetPath);

            var biomePropsMats = SmoothBiomePropsBuilder.CreateOrLoadMaterials();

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
            var rockBaseTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/MedievalVillage/Textures/T_RockTrim_BaseColor.png");
            var rockNormTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/MedievalVillage/Textures/T_RockTrim_Normal.png");
            EnsureNormalImporter(rockNormTex);

            Material sandRockMat   = MakeSharedBiomeMat(AssetDir + "/M_BiomeSandstone.mat",   litShader, new Color(0.92f, 0.80f, 0.56f), 0.08f, rockBaseTex, rockNormTex, 1.0f);
            Material snowRockMat   = MakeSharedBiomeMat(AssetDir + "/M_BiomeAlpineStone.mat", litShader, new Color(0.72f, 0.74f, 0.76f), 0.14f, rockBaseTex, rockNormTex, 1.1f);
            Material forestRockMat = MakeSharedBiomeMat(AssetDir + "/M_BiomeForestStone.mat", litShader, new Color(0.64f, 0.63f, 0.60f), 0.12f, rockBaseTex, rockNormTex, 1.1f);
            Material mossyRockMat  = MakeSharedBiomeMat(AssetDir + "/M_BiomeMossyStone.mat",  litShader, new Color(0.54f, 0.62f, 0.48f), 0.14f, rockBaseTex, rockNormTex, 1.1f);

            Material GetBiomeRockMat(SmoothMinecraftWorldGenerator.BiomeKind b)
            {
                switch (b)
                {
                    case SmoothMinecraftWorldGenerator.BiomeKind.Desert:
                    case SmoothMinecraftWorldGenerator.BiomeKind.Ocean:      return sandRockMat;
                    case SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden: return snowRockMat;
                    case SmoothMinecraftWorldGenerator.BiomeKind.Jungle:     return mossyRockMat;
                    default:                                                 return forestRockMat;
                }
            }

            var rng = new System.Random(20260707);

            void SpawnHillGroundCluster(float cx, float cz, float baseY, Vector3 normal, SmoothMinecraftWorldGenerator.BiomeKind biome, float nonGrassFactor, Transform chunkParent)
            {
                // Batasi rumput/bunga individu 3D hanya di ring pemandangan dekat Desa (±215m) agar ukuran scene tetap ramping & cepat dimuat!
                if (Mathf.Abs(cx) > 215f || Mathf.Abs(cz) > 215f) return;
                if (normal.y < 0.68f || nonGrassFactor > 0.56f) return;
                if (biome == SmoothMinecraftWorldGenerator.BiomeKind.Desert ||
                    biome == SmoothMinecraftWorldGenerator.BiomeKind.Ocean) return;

                if (grassTuftMat != null)
                {
                    int tuftCount = rng.Next(2, 4);
                    for (int g = 0; g < tuftCount; g++)
                    {
                        float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                        float rad = 0.4f + (float)rng.NextDouble() * 3.0f;
                        float gx = cx + Mathf.Cos(ang) * rad;
                        float gz = cz + Mathf.Sin(ang) * rad;
                        if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(gx, gz, 1.2f))
                            continue;
                        RealisticGrassBuilder.BuildGrassTuft(new Vector3(gx, baseY, gz), 0.90f + (float)rng.NextDouble() * 0.40f, chunkParent, grassTuftMat);
                    }
                }

                bool allowFlowers = biome == SmoothMinecraftWorldGenerator.BiomeKind.Plains ||
                                    biome == SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove;
                if (allowFlowers && rng.NextDouble() < 0.48)
                {
                    int fCount = rng.Next(2, 4);
                    RealisticFlowerBuilder.FlowerColor preferredCol = biome == SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove
                        ? (rng.Next(0, 2) == 0 ? RealisticFlowerBuilder.FlowerColor.RedPoppy : RealisticFlowerBuilder.FlowerColor.WhiteDaisy)
                        : (RealisticFlowerBuilder.FlowerColor)rng.Next(0, 5);

                    for (int f = 0; f < fCount; f++)
                    {
                        float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                        float rad = 0.25f + (float)rng.NextDouble() * 2.2f;
                        float fx = cx + Mathf.Cos(ang) * rad;
                        float fz = cz + Mathf.Sin(ang) * rad;
                        if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(fx, fz, 1.2f))
                            continue;
                        RealisticFlowerBuilder.BuildFlower(new Vector3(fx, baseY, fz), preferredCol, 0.85f + (float)rng.NextDouble() * 0.32f, chunkParent);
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

            // Pass 1: Sabuk pohon & batu lingkar dalam tepat di luar desa (88m..156m, hemat objek)
            var innerTreesPlaced = new List<Vector2>(256);
            for (float ix = -156f; ix <= 156f; ix += 24f)
            {
                for (float iz = -156f; iz <= 156f; iz += 24f)
                {
                    float rx = ix + ((float)rng.NextDouble() - 0.5f) * 11f;
                    float rz = iz + ((float)rng.NextDouble() - 0.5f) * 11f;
                    if (Mathf.Abs(rx) < 88f && Mathf.Abs(rz) < 74f) continue;
                    if (SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(rx, rz)) continue;
                    if (SmoothMinecraftWorldGenerator.ComputeWildernessMask(rx, rz) < 0.48f) continue;
                    if (SmoothMinecraftWorldGenerator.IsInsideCaveEntranceHole(rx, rz, 8.5f)) continue;
                    if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(rx, rz, 2.4f)) continue;

                    SmoothMinecraftWorldGenerator.SampleMeshSurface(rx, rz, out float ry, out Vector3 rn);
                    if (rn.y < 0.44f) continue;
                    Vector3 rPos = new Vector3(rx, ry, rz);
                    if (RealisticGrassBuilder.IsPositionOnStoneOrRoad(rPos)) continue;

                    var rBiome = SmoothMinecraftWorldGenerator.ClassifyBiome(rx, rz);
                    float rockRoll = Mathf.PerlinNoise(410f + rx * 0.035f, 620f + rz * 0.035f);
                    if (rn.y >= 0.58f && rng.NextDouble() < 0.42)
                    {
                        bool overlap = false;
                        Vector2 p2 = new Vector2(rx, rz);
                        for (int k = 0; k < innerTreesPlaced.Count; k++)
                        {
                            if ((innerTreesPlaced[k] - p2).sqrMagnitude < 49f) { overlap = true; break; }
                        }
                        if (!overlap)
                        {
                            innerTreesPlaced.Add(p2);
                            var cParent = GetChunkParent(rx, rz);
                            double tr = rng.NextDouble();
                            if (rBiome == SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove)
                                SmoothBiomePropsBuilder.BuildCherryBlossomTree(cParent, rPos, 1.00f + (float)rng.NextDouble() * 0.42f, rng, biomePropsMats);
                            else if (rBiome == SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden)
                                SmoothBiomePropsBuilder.BuildPaleOakTree(cParent, rPos, 0.95f + (float)rng.NextDouble() * 0.40f, rng, biomePropsMats);
                            else if (rBiome == SmoothMinecraftWorldGenerator.BiomeKind.Desert)
                                SmoothBiomePropsBuilder.BuildFlutedSaguaroCactus(cParent, rPos, 0.95f + (float)rng.NextDouble() * 0.45f, (float)rng.NextDouble() * 360f, rng, biomePropsMats);
                            else if (rBiome == SmoothMinecraftWorldGenerator.BiomeKind.Ocean)
                                BuildSmoothBoulders(cParent, rPos, rn, sandRockMat, 1.0f, rng);
                            else if (rBiome == SmoothMinecraftWorldGenerator.BiomeKind.Jungle)
                                continue; // Bioma Jungle diisi penuh pohon rimba asli oleh PopulateDedicatedJungleRainforestPass!
                            else if (tr < 0.36)
                                RealisticTreeBuilder.BuildBirchTree(rPos, 1.00f + (float)rng.NextDouble() * 0.45f, cParent, birchBarkMat, springLeafMat);
                            else
                                RealisticTreeBuilder.BuildOakTree(rPos, 1.05f + (float)rng.NextDouble() * 0.45f, cParent, barkMat, summerLeafMat);
                            continue;
                        }
                    }

                    if (rockRoll > 0.56f || rn.y < 0.62f)
                    {
                        float rScale = 0.85f + (float)rng.NextDouble() * 1.15f;
                        BuildSmoothBoulders(GetChunkParent(rx, rz), rPos, rn, GetBiomeRockMat(rBiome), rScale, rng);
                    }
                }
            }

            void PopulateCell(float x, float z, bool isOuterRing)
            {
                if (SmoothMinecraftWorldGenerator.ComputeWildernessMask(x, z) < 0.46f) return;
                if (SmoothMinecraftWorldGenerator.IsInsideCaveEntranceHole(x, z, 10f)) return;

                SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float y, out Vector3 n);
                SmoothMinecraftWorldGenerator.SampleBiomeVertexColor(x, z, y, out float nonGrassFactor, out _);
                var parentChunk = GetChunkParent(x, z);
                var biome = SmoothMinecraftWorldGenerator.ClassifyBiome(x, z);

                // Bioma Ocean (Pohon Kelapa, rumput pantai, pulau karang, batu, karang, & kelp) diisi penuh oleh PopulateDedicatedOceanCoastAndReefPass!
                if (biome == SmoothMinecraftWorldGenerator.BiomeKind.Ocean)
                    return;

                if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(x, z, 2.4f)) return;

                if (n.y >= 0.68f && rng.NextDouble() < (isOuterRing ? 0.42 : 0.55))
                {
                    float herbNoise = Mathf.PerlinNoise(820f + x * 0.025f, 940f + z * 0.025f);
                    if (herbNoise > 0.36f)
                        SpawnHillGroundCluster(x, z, y, n, biome, nonGrassFactor, parentChunk);
                }

                if (n.y < 0.56f)
                {
                    if (n.y >= 0.38f && rng.NextDouble() < 0.38)
                        BuildSmoothBoulders(parentChunk, new Vector3(x, y, z), n, GetBiomeRockMat(biome), 1.35f + (float)rng.NextDouble() * 1.3f, rng);
                    return;
                }

                float density = Mathf.PerlinNoise(300f + x * 0.014f, 500f + z * 0.014f);
                if (density < 0.22f)
                {
                    if (rng.NextDouble() < 0.28)
                        BuildSmoothBoulders(parentChunk, new Vector3(x, y, z), n, GetBiomeRockMat(biome), 0.95f + (float)rng.NextDouble() * 1.15f, rng);
                    return;
                }

                Vector3 pos = new Vector3(x, y, z);
                if (RealisticGrassBuilder.IsPositionOnStoneOrRoad(pos)) return;
                double roll = rng.NextDouble();

                switch (biome)
                {
                    case SmoothMinecraftWorldGenerator.BiomeKind.PaleGarden:
                        if (roll < 0.74)
                            SmoothBiomePropsBuilder.BuildPaleOakTree(parentChunk, pos, 1.00f + (float)rng.NextDouble() * 0.52f, rng, biomePropsMats);
                        else
                            BuildSmoothBoulders(parentChunk, pos, n, snowRockMat, 1.05f + (float)rng.NextDouble() * 1.30f, rng);
                        break;

                    case SmoothMinecraftWorldGenerator.BiomeKind.Desert:
                        // Bioma Desert & 5 Danau Oasis diisi padat oleh PopulateDedicatedDesertAndOasisPass!
                        if (roll > 0.88)
                            BuildSmoothBoulders(parentChunk, pos, n, sandRockMat, 1.35f + (float)rng.NextDouble() * 1.45f, rng);
                        break;

                    case SmoothMinecraftWorldGenerator.BiomeKind.Jungle:
                        // Bioma Jungle diisi penuh oleh PopulateDedicatedJungleRainforestPass memakai pohon rimba asli (Giant & Mid JungleTree) + Bambu!
                        if (roll > 0.88)
                            BuildSmoothBoulders(parentChunk, pos, n, mossyRockMat, 1.15f + (float)rng.NextDouble() * 1.25f, rng);
                        break;

                    case SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove:
                        // Bioma Cherry Grove diisi penuh oleh PopulateDedicatedCherryGroveLushPass agar super rimbun, HD, & terstruktur!
                        if (roll > 0.88)
                            BuildSmoothBoulders(parentChunk, pos, n, forestRockMat, 0.95f + (float)rng.NextDouble() * 1.1f, rng);
                        break;

                    default: // Plains sekitar Desa Eldara
                        if (roll < 0.52)
                        {
                            RealisticTreeBuilder.BuildOakTree(pos, 1.05f + (float)rng.NextDouble() * 0.48f, parentChunk, barkMat, summerLeafMat);
                            if (rng.NextDouble() < 0.40) SpawnSafeShrubNearTree(pos, parentChunk, RealisticBushBuilder.ShrubStyle.ForestBush);
                        }
                        else if (roll < 0.78)
                        {
                            RealisticTreeBuilder.BuildBirchTree(pos, 1.00f + (float)rng.NextDouble() * 0.45f, parentChunk, birchBarkMat, springLeafMat);
                        }
                        else if (roll < 0.92)
                        {
                            BuildSmoothBoulders(parentChunk, pos, n, forestRockMat, 1.05f + (float)rng.NextDouble() * 1.25f, rng);
                        }
                        break;
                }
            }

            // Pass 2A: Sabuk menengah (±156m..±450m, seimbang & ringan)
            for (float gx = -450f; gx <= 450f; gx += 28f)
            {
                for (float gz = -450f; gz <= 450f; gz += 28f)
                {
                    float x = gx + ((float)rng.NextDouble() - 0.5f) * 16f;
                    float z = gz + ((float)rng.NextDouble() - 0.5f) * 16f;
                    if (Mathf.Abs(x) < 156f && Mathf.Abs(z) < 156f) continue;
                    PopulateCell(x, z, isOuterRing: false);
                }
            }

            // Pass 2B: Sabuk Dunia Luar (±450m..±855m, jarak lega agar SampleScene ringan & cepat masuk Play Mode!)
            float outerLimit = SmoothMinecraftWorldGenerator.WorldHalfSize - 45f;
            for (float gx = -outerLimit; gx <= outerLimit; gx += 44f)
            {
                for (float gz = -outerLimit; gz <= outerLimit; gz += 44f)
                {
                    float x = gx + ((float)rng.NextDouble() - 0.5f) * 24f;
                    float z = gz + ((float)rng.NextDouble() - 0.5f) * 24f;
                    if (Mathf.Abs(x) <= 450f && Mathf.Abs(z) <= 450f) continue;
                    PopulateCell(x, z, isOuterRing: true);
                }
            }

            // Hiasi tepi Danau & Oasis alami secara ringkas (lewati laut luas radius > 80m)
            for (int i = 0; i < SmoothMinecraftWorldGenerator.NaturalLakes.Length; i++)
            {
                var lk = SmoothMinecraftWorldGenerator.NaturalLakes[i];
                if (lk.radius > 80f || lk.name.Contains("Jungle") || lk.name.Contains("Oasis") || lk.name.Contains("Goblin")) continue;
                bool isOasis = lk.name.Contains("Oasis");
                bool isCherry = lk.name.Contains("Cherry");
                for (int a = 0; a < 6; a++)
                {
                    float ang = (a / 6f) * Mathf.PI * 2f + 0.25f;
                    float r = lk.radius + 3.5f + (a % 2) * 2.0f;
                    float lx = lk.centerXZ.x + Mathf.Cos(ang) * r;
                    float lz = lk.centerXZ.y + Mathf.Sin(ang) * r;
                    if (SmoothMinecraftWorldGenerator.ComputeWildernessMask(lx, lz) < 0.5f) continue;

                    SmoothMinecraftWorldGenerator.SampleMeshSurface(lx, lz, out float ly, out Vector3 ln);
                    var chParent = GetChunkParent(lx, lz);
                    Vector3 lPos = new Vector3(lx, ly, lz);

                    if (a % 2 == 0)
                    {
                        if (isCherry)
                            SmoothBiomePropsBuilder.BuildCherryBlossomTree(chParent, lPos, 1.25f, rng, biomePropsMats, addRootPetals: true);
                        else
                            RealisticTreeBuilder.BuildOakTree(lPos, 1.15f, chParent, barkMat, summerLeafMat);
                    }
                    else
                    {
                        BuildSmoothBoulders(chParent, lPos, ln, isOasis ? sandRockMat : forestRockMat, 1.15f, rng);
                    }
                }
            }

            // Pass khusus Bioma Cherry Grove: Pohon Sakura lebat, karpet bunga Pink Petals 3D HD, rumput musim semi, & semak berbunga!
            PopulateDedicatedCherryGroveLushPass(floraRoot.transform, biomePropsMats, chunkMap);

            // Pass khusus Bioma Ocean: Pohon Kelapa pantai, rumput pantai, pulau karang, batu pesisir, terumbu karang, & kelp bawah laut!
            PopulateDedicatedOceanCoastAndReefPass(floraRoot.transform, biomePropsMats, sandRockMat, chunkMap);

            // Pass khusus Bioma Jungle Luas: ratusan Pohon Rimba asli (Giant & Mid JungleTree berakar banir) + Semak Rimba + Bambu + Pakis!
            PopulateDedicatedJungleRainforestPass(floraRoot.transform, biomePropsMats, mossyRockMat, chunkMap);

            // Pass khusus Bioma Padang Pasir Luas & 5 Danau Oasis: ratusan Kaktus Saguaro, Dead Bush, & Pohon Kurma Oasis!
            PopulateDedicatedDesertAndOasisPass(floraRoot.transform, biomePropsMats, sandRockMat, chunkMap);

            // Pass khusus Bioma & Benteng Rawa Goblin HD: Pohon Rawa Purba, Jamur Bercahaya, Kristal Racun, Benteng, & Pasukan Goblin!
            var goblinMats = EldaraGoblinBiomeBuilder.CreateOrLoadMaterials();
            EldaraGoblinBiomeBuilder.BuildGoblinStronghold(goblinMats);
            EldaraGoblinBiomeBuilder.PopulateDedicatedGoblinSwampForestPass(floraRoot.transform, goblinMats);
        }

        /// <summary>
        /// Membangun vegetasi Bioma Cherry Grove yang super rimbun, HD, dan realistis ala Minecraft Cherry Grove:
        /// - Ratusan Pohon Sakura berkanopi lebar-melandai (beragam tinggi + rumpun kembar alami)
        /// - Ribuan hamparan 3D Rumput Musim Semi zamrud cerah &amp; Karpet Bunga Pink Petals 5-kelopak (GPU-instanced)
        /// - Semak sakura berbunga &amp; tepian danau Cherry Spring yang romantis
        /// Seluruh objek masuk petak Chunk_X_Z agar tetap 60+ FPS &amp; ukuran scene sangat hemat.
        /// </summary>
        public static void PopulateDedicatedCherryGroveLushPass(
            Transform floraRoot,
            SmoothBiomePropsBuilder.BiomeMaterialPack biomePropsMats,
            Dictionary<Vector2Int, Transform> existingChunkMap = null)
        {
            if (floraRoot == null) return;

            var chunkMap = existingChunkMap ?? new Dictionary<Vector2Int, Transform>();
            if (existingChunkMap == null)
            {
                for (int i = 0; i < floraRoot.childCount; i++)
                {
                    var ch = floraRoot.GetChild(i);
                    if (ch == null || !ch.name.StartsWith("Chunk_")) continue;
                    var parts = ch.name.Split('_');
                    if (parts.Length >= 3 && int.TryParse(parts[1], out int cx) && int.TryParse(parts[2], out int cz))
                        chunkMap[new Vector2Int(cx, cz)] = ch;
                }
            }

            const float chunkSz = 25f;
            Transform GetChunk(float x, float z)
            {
                var key = new Vector2Int(Mathf.FloorToInt(x / chunkSz), Mathf.FloorToInt(z / chunkSz));
                if (!chunkMap.TryGetValue(key, out var tr) || tr == null)
                {
                    var go = new GameObject($"Chunk_{key.x}_{key.y}");
                    go.transform.SetParent(floraRoot, false);
                    tr = go.transform;
                    chunkMap[key] = tr;
                }
                return tr;
            }

            var rng = new System.Random(20260888);
            var placedTrees = new List<Vector2>(1400);

            bool IsValidCherryGround(float x, float z, out float y, out Vector3 n)
            {
                y = 0f;
                n = Vector3.up;
                if (SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(x, z)) return false;
                if (SmoothMinecraftWorldGenerator.ClassifyBiome(x, z) != SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove) return false;
                if (SmoothMinecraftWorldGenerator.ComputeWildernessMask(x, z) < 0.42f) return false;
                if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(x, z, 2.0f)) return false;

                SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out y, out n);
                if (y < -0.25f || n.y < 0.56f) return false;
                if (RealisticGrassBuilder.IsPositionOnStoneOrRoad(new Vector3(x, y, z))) return false;
                return true;
            }

            bool TryPlaceCherryTree(float x, float z, float minDistSq, float scaleMin, float scaleMax, bool allowTwin)
            {
                if (!IsValidCherryGround(x, z, out float y, out Vector3 n)) return false;
                if (n.y < 0.60f) return false;

                Vector2 p2 = new Vector2(x, z);
                for (int k = 0; k < placedTrees.Count; k++)
                {
                    if ((placedTrees[k] - p2).sqrMagnitude < minDistSq) return false;
                }

                placedTrees.Add(p2);
                float sc = scaleMin + (float)rng.NextDouble() * (scaleMax - scaleMin);
                var chTr = GetChunk(x, z);
                SmoothBiomePropsBuilder.BuildCherryBlossomTree(chTr, new Vector3(x, y, z), sc, rng, biomePropsMats, addRootPetals: true);

                // 26% peluang rumpun pasangan sakura (pohon muda/sedang di dekat pohon induk agar terasa seperti hutan sakura asli!)
                if (allowTwin && rng.NextDouble() < 0.26)
                {
                    float ta = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float tr = 5.4f + (float)rng.NextDouble() * 3.2f;
                    float tx = x + Mathf.Cos(ta) * tr;
                    float tz = z + Mathf.Sin(ta) * tr;
                    if (IsValidCherryGround(tx, tz, out float ty, out Vector3 tn) && tn.y >= 0.62f)
                    {
                        Vector2 tp2 = new Vector2(tx, tz);
                        bool tooClose = false;
                        for (int k = 0; k < placedTrees.Count; k++)
                        {
                            if ((placedTrees[k] - tp2).sqrMagnitude < 22f) { tooClose = true; break; }
                        }
                        if (!tooClose)
                        {
                            placedTrees.Add(tp2);
                            float tsc = 0.65f + (float)rng.NextDouble() * 0.42f;
                            SmoothBiomePropsBuilder.BuildCherryBlossomTree(GetChunk(tx, tz), new Vector3(tx, ty, tz), tsc, rng, biomePropsMats, addRootPetals: false);
                        }
                    }
                }
                return true;
            }

            // 1. Pohon Sakura Lebat — Zona Utama & Teras Cherry Grove (-580..+110, -70..+640)
            for (float gx = -580f; gx <= 110f; gx += 15.5f)
            {
                for (float gz = -70f; gz <= 640f; gz += 15.5f)
                {
                    float x = gx + ((float)rng.NextDouble() - 0.5f) * 11.5f;
                    float z = gz + ((float)rng.NextDouble() - 0.5f) * 11.5f;

                    // Sisakan celah padang bunga kecil organik agar pemandangan terasa lapang & sinematik
                    float groveNoise = Mathf.PerlinNoise(710f + x * 0.017f, 830f + z * 0.017f);
                    if (groveNoise < 0.16f) continue;

                    double sizeRoll = rng.NextDouble();
                    float sMin = sizeRoll < 0.24 ? 1.24f : (sizeRoll < 0.78 ? 0.90f : 0.62f);
                    float sMax = sizeRoll < 0.24 ? 1.66f : (sizeRoll < 0.78 ? 1.24f : 0.88f);
                    TryPlaceCherryTree(x, z, minDistSq: 48f, sMin, sMax, allowTwin: true);
                }
            }

            // 2. Pohon Sakura — Perbukitan Luar Cherry Grove hingga batas dunia (±845m)
            float outerLim = SmoothMinecraftWorldGenerator.WorldHalfSize - 55f;
            for (float gx = -outerLim; gx <= 120f; gx += 24f)
            {
                for (float gz = -80f; gz <= outerLim; gz += 24f)
                {
                    if (gx >= -580f && gx <= 110f && gz >= -70f && gz <= 640f) continue;
                    float x = gx + ((float)rng.NextDouble() - 0.5f) * 15f;
                    float z = gz + ((float)rng.NextDouble() - 0.5f) * 15f;
                    float groveNoise = Mathf.PerlinNoise(710f + x * 0.015f, 830f + z * 0.015f);
                    if (groveNoise < 0.20f) continue;
                    TryPlaceCherryTree(x, z, minDistSq: 64f, 0.92f, 1.56f, allowTwin: false);
                }
            }

            // 3. Hamparan Rimbun 3D HD Rumput Musim Semi + Karpet Bunga Pink Petals + Semak Sakura (Zona Utama)
            for (float gx = -560f; gx <= 110f; gx += 10.5f)
            {
                for (float gz = -68f; gz <= 620f; gz += 10.5f)
                {
                    float x = gx + ((float)rng.NextDouble() - 0.5f) * 7.8f;
                    float z = gz + ((float)rng.NextDouble() - 0.5f) * 7.8f;
                    if (!IsValidCherryGround(x, z, out float y, out Vector3 n)) continue;
                    if (n.y < 0.64f) continue;

                    var chTr = GetChunk(x, z);
                    Vector3 pos = new Vector3(x, y, z);

                    // Rumput musim semi HD bergoyang angin hampir menyeluruh di perbukitan Cherry Grove
                    float grassPatchN = Mathf.PerlinNoise(1240f + x * 0.028f, 1580f + z * 0.028f);
                    if (grassPatchN > 0.22f && rng.NextDouble() < 0.84)
                    {
                        float gScale = 0.92f + (float)rng.NextDouble() * 0.52f;
                        SmoothBiomePropsBuilder.BuildCherrySpringGrassPatch(chTr, pos, n, gScale, rng, biomePropsMats);
                    }

                    // Karpet Bunga Pink Petals 5-kelopak HD ala Minecraft Cherry Grove (sangat melimpah!)
                    float petalPatchN = Mathf.PerlinNoise(2410f + x * 0.024f, 2890f + z * 0.024f);
                    if (petalPatchN > 0.28f && rng.NextDouble() < 0.72)
                    {
                        float ox = x + ((float)rng.NextDouble() - 0.5f) * 3.4f;
                        float oz = z + ((float)rng.NextDouble() - 0.5f) * 3.4f;
                        if (IsValidCherryGround(ox, oz, out float oy, out Vector3 on) && on.y >= 0.66f)
                        {
                            float pScale = 0.90f + (float)rng.NextDouble() * 0.62f;
                            SmoothBiomePropsBuilder.BuildCherryPinkPetalCarpet(GetChunk(ox, oz), new Vector3(ox, oy, oz), on, pScale, rng, biomePropsMats);
                        }
                    }

                    // Semak sakura berbunga merah muda untuk lapisan tengah yang alami
                    if (rng.NextDouble() < 0.14)
                    {
                        float sx = x + ((float)rng.NextDouble() - 0.5f) * 4.5f;
                        float sz = z + ((float)rng.NextDouble() - 0.5f) * 4.5f;
                        if (IsValidCherryGround(sx, sz, out float sy, out Vector3 sn) && sn.y >= 0.66f)
                        {
                            float sScale = 0.85f + (float)rng.NextDouble() * 0.55f;
                            SmoothBiomePropsBuilder.BuildCherryFloweringShrub(GetChunk(sx, sz), new Vector3(sx, sy, sz), sn, sScale, rng, biomePropsMats);
                        }
                    }
                }
            }

            // 4. Hamparan Rumput & Karpet Bunga Pink Petals di Perbukitan Luar Cherry Grove
            for (float gx = -outerLim; gx <= 120f; gx += 18f)
            {
                for (float gz = -80f; gz <= outerLim; gz += 18f)
                {
                    if (gx >= -560f && gx <= 110f && gz >= -68f && gz <= 620f) continue;
                    float x = gx + ((float)rng.NextDouble() - 0.5f) * 11f;
                    float z = gz + ((float)rng.NextDouble() - 0.5f) * 11f;
                    if (!IsValidCherryGround(x, z, out float y, out Vector3 n) || n.y < 0.66f) continue;

                    var chTr = GetChunk(x, z);
                    Vector3 pos = new Vector3(x, y, z);
                    if (rng.NextDouble() < 0.72)
                        SmoothBiomePropsBuilder.BuildCherrySpringGrassPatch(chTr, pos, n, 1.10f + (float)rng.NextDouble() * 0.48f, rng, biomePropsMats);
                    if (rng.NextDouble() < 0.62)
                        SmoothBiomePropsBuilder.BuildCherryPinkPetalCarpet(chTr, pos, n, 1.05f + (float)rng.NextDouble() * 0.55f, rng, biomePropsMats);
                }
            }

            // 5. Titik Ikonik: Taman Bunga Tepian Danau Cherry Spring (-280, 390) & Teras Sakura (-390, 460)
            for (int i = 0; i < SmoothMinecraftWorldGenerator.NaturalLakes.Length; i++)
            {
                var lk = SmoothMinecraftWorldGenerator.NaturalLakes[i];
                if (!lk.name.Contains("Cherry")) continue;
                for (int a = 0; a < 18; a++)
                {
                    float ang = (a / 18f) * Mathf.PI * 2f + 0.14f;
                    float r = lk.radius + 3.2f + (a % 3) * 2.4f;
                    float lx = lk.centerXZ.x + Mathf.Cos(ang) * r;
                    float lz = lk.centerXZ.y + Mathf.Sin(ang) * r;
                    if (!IsValidCherryGround(lx, lz, out float ly, out Vector3 ln)) continue;

                    var chTr = GetChunk(lx, lz);
                    Vector3 lPos = new Vector3(lx, ly, lz);
                    SmoothBiomePropsBuilder.BuildCherryPinkPetalCarpet(chTr, lPos, ln, 1.15f + (float)rng.NextDouble() * 0.40f, rng, biomePropsMats);
                    SmoothBiomePropsBuilder.BuildCherrySpringGrassPatch(chTr, lPos, ln, 1.10f + (float)rng.NextDouble() * 0.35f, rng, biomePropsMats);
                    if (a % 3 == 0)
                        TryPlaceCherryTree(lx + Mathf.Cos(ang) * 3.5f, lz + Mathf.Sin(ang) * 3.5f, minDistSq: 36f, 1.15f, 1.55f, allowTwin: false);
                    else if (a % 3 == 1)
                        SmoothBiomePropsBuilder.BuildCherryFloweringShrub(chTr, lPos, ln, 1.05f, rng, biomePropsMats);
                }
            }
        }

        /// <summary>
        /// Membangun vegetasi pesisir pantai &amp; terumbu karang bawah laut untuk Bioma Ocean (Samudra Luas Barat):
        /// - Pohon Kelapa Tropis melengkung condong ke arah laut di sepanjang garis pantai pasir &amp; 2 pulau karang lepas pantai
        /// - Rumput bukit pasir pesisir (Beach Sea Grass) &amp; batu karang pantai alami
        /// - Taman Terumbu Karang warna-warni (Brain Coral, Staghorn Coral) + rumput laut Kelp di perairan dangkal toska
        /// </summary>
        public static void PopulateDedicatedOceanCoastAndReefPass(
            Transform floraRoot,
            SmoothBiomePropsBuilder.BiomeMaterialPack biomePropsMats,
            Material sandRockMat,
            Dictionary<Vector2Int, Transform> existingChunkMap = null)
        {
            if (floraRoot == null) return;

            var chunkMap = existingChunkMap ?? new Dictionary<Vector2Int, Transform>();
            if (existingChunkMap == null)
            {
                for (int i = 0; i < floraRoot.childCount; i++)
                {
                    var ch = floraRoot.GetChild(i);
                    if (ch == null || !ch.name.StartsWith("Chunk_")) continue;
                    var parts = ch.name.Split('_');
                    if (parts.Length >= 3 && int.TryParse(parts[1], out int cx) && int.TryParse(parts[2], out int cz))
                        chunkMap[new Vector2Int(cx, cz)] = ch;
                }
            }

            const float chunkSz = 25f;
            Transform GetChunk(float x, float z)
            {
                var key = new Vector2Int(Mathf.FloorToInt(x / chunkSz), Mathf.FloorToInt(z / chunkSz));
                if (!chunkMap.TryGetValue(key, out var tr) || tr == null)
                {
                    var go = new GameObject($"Chunk_{key.x}_{key.y}");
                    go.transform.SetParent(floraRoot, false);
                    tr = go.transform;
                    chunkMap[key] = tr;
                }
                return tr;
            }

            var rng = new System.Random(20260919);
            var placedPalms = new List<Vector2>(256);

            bool TryPlacePalm(float x, float z, float minDistSq, float yawTowardSea)
            {
                if (SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(x, z)) return false;
                if (SmoothMinecraftWorldGenerator.ComputeWildernessMask(x, z) < 0.45f) return false;
                SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float y, out Vector3 n);
                if (y < SmoothMinecraftWorldGenerator.OceanSeaLevel + 0.55f || y > 9.5f || n.y < 0.72f) return false;
                if (RealisticGrassBuilder.IsPositionOnStoneOrRoad(new Vector3(x, y, z))) return false;

                Vector2 p2 = new Vector2(x, z);
                for (int k = 0; k < placedPalms.Count; k++)
                {
                    if ((placedPalms[k] - p2).sqrMagnitude < minDistSq) return false;
                }
                placedPalms.Add(p2);

                float sc = 0.88f + (float)rng.NextDouble() * 0.48f;
                SmoothBiomePropsBuilder.BuildTropicalPalmTree(GetChunk(x, z), new Vector3(x, y, z), sc, yawTowardSea, rng, biomePropsMats);
                return true;
            }

            // 1. Sepanjang garis pantai barat (Z: -410 .. +390): Pohon Kelapa miring ke barat (-90°), rumput pantai, & batu pesisir
            for (float z = -410f; z <= 390f; z += 13.5f)
            {
                if (SmoothMinecraftWorldGenerator.GetOceanZWindow(z) < 0.30f) continue;
                float coastX = SmoothMinecraftWorldGenerator.GetOceanCoastlineX(z);

                // Barisan Pohon Kelapa di punggung pasir pantai (coastX + 8m .. +38m)
                if (rng.NextDouble() < 0.78)
                {
                    float px = coastX + 9f + (float)rng.NextDouble() * 28f;
                    float pz = z + ((float)rng.NextDouble() - 0.5f) * 9f;
                    if (TryPlacePalm(px, pz, minDistSq: 68f, yawTowardSea: -90f))
                    {
                        // 35% membentuk rumpun 2 pohon kelapa tropis
                        if (rng.NextDouble() < 0.35)
                        {
                            float dx = 3.6f + (float)rng.NextDouble() * 3.0f;
                            float dz = ((float)rng.NextDouble() - 0.5f) * 5.0f;
                            TryPlacePalm(px + dx, pz + dz, minDistSq: 18f, yawTowardSea: -90f);
                        }
                    }
                }

                // Rumput bukit pasir pesisir (Beach Sea Grass)
                for (int g = 0; g < 2; g++)
                {
                    float gx = coastX + 5.5f + (float)rng.NextDouble() * 38f;
                    float gz = z + ((float)rng.NextDouble() - 0.5f) * 11f;
                    SmoothMinecraftWorldGenerator.SampleMeshSurface(gx, gz, out float gy, out Vector3 gn);
                    if (gy > SmoothMinecraftWorldGenerator.OceanSeaLevel + 0.40f && gn.y >= 0.72f)
                    {
                        SmoothBiomePropsBuilder.BuildBeachSeaGrass(GetChunk(gx, gz), new Vector3(gx, gy, gz), gn, 0.90f + (float)rng.NextDouble() * 0.55f, rng, biomePropsMats);
                    }
                }

                // Batu karang pantai & tanjung berbatu alami
                if (rng.NextDouble() < 0.42 && sandRockMat != null)
                {
                    float rx = coastX + ((float)rng.NextDouble() - 0.35f) * 18f;
                    float rz = z + ((float)rng.NextDouble() - 0.5f) * 8f;
                    SmoothMinecraftWorldGenerator.SampleMeshSurface(rx, rz, out float ry, out Vector3 rn);
                    if (ry > SmoothMinecraftWorldGenerator.OceanSeaLevel - 1.1f && ry < 4.5f && rn.y >= 0.55f)
                    {
                        BuildSmoothBoulders(GetChunk(rx, rz), new Vector3(rx, ry, rz), rn, sandRockMat, 1.15f + (float)rng.NextDouble() * 1.35f, rng);
                    }
                }
            }

            // 2. Hiasi 2 Pulau Karang Lepas Pantai (-495, -75) & (-665, 135) dengan Pohon Kelapa, Rumput Pantai, & Batu
            Vector2[] islets = { new Vector2(-495f, -75f), new Vector2(-665f, 135f) };
            for (int i = 0; i < islets.Length; i++)
            {
                Vector2 ic = islets[i];
                for (int k = 0; k < 14; k++)
                {
                    float ang = (k / 14f) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.4f;
                    float rad = 4f + (float)rng.NextDouble() * 24f;
                    float ix = ic.x + Mathf.Cos(ang) * rad;
                    float iz = ic.y + Mathf.Sin(ang) * rad;
                    float yawOut = Mathf.Atan2(ix - ic.x, iz - ic.y) * Mathf.Rad2Deg;
                    if (k < 7)
                        TryPlacePalm(ix, iz, minDistSq: 36f, yawTowardSea: yawOut);
                    else
                    {
                        SmoothMinecraftWorldGenerator.SampleMeshSurface(ix, iz, out float iy, out Vector3 inorm);
                        if (iy > SmoothMinecraftWorldGenerator.OceanSeaLevel + 0.35f && inorm.y >= 0.68f)
                            SmoothBiomePropsBuilder.BuildBeachSeaGrass(GetChunk(ix, iz), new Vector3(ix, iy, iz), inorm, 1.0f + (float)rng.NextDouble() * 0.45f, rng, biomePropsMats);
                    }
                }
            }

            // 3. Taman Terumbu Karang & Rumput Laut Kelp di Perairan Dangkal Toska (X: -820..-245, Z: -410..+390)
            for (float gx = -820f; gx <= -245f; gx += 20f)
            {
                for (float gz = -410f; gz <= 390f; gz += 20f)
                {
                    if (SmoothMinecraftWorldGenerator.GetOceanZWindow(gz) < 0.35f) continue;
                    float x = gx + ((float)rng.NextDouble() - 0.5f) * 14f;
                    float z = gz + ((float)rng.NextDouble() - 0.5f) * 14f;
                    if (x > SmoothMinecraftWorldGenerator.GetOceanCoastlineX(z) - 6f) continue;

                    SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float y, out Vector3 n);
                    float depth = SmoothMinecraftWorldGenerator.OceanSeaLevel - y;
                    if (depth < 0.75f || depth > 8.2f || n.y < 0.58f) continue;

                    float reefNoise = Mathf.PerlinNoise(4300f + x * 0.022f, 5100f + z * 0.022f);
                    if (reefNoise < 0.34f) continue;

                    var chTr = GetChunk(x, z);
                    if (depth < 6.4f && rng.NextDouble() < 0.64)
                    {
                        SmoothBiomePropsBuilder.BuildCoralCluster(chTr, new Vector3(x, y, z), 0.90f + (float)rng.NextDouble() * 0.95f, rng, biomePropsMats);
                    }
                    else if (depth >= 1.8f && rng.NextDouble() < 0.70)
                    {
                        SmoothBiomePropsBuilder.BuildOceanKelpCluster(chTr, new Vector3(x, y, z), 0.90f + (float)rng.NextDouble() * 0.75f, rng, biomePropsMats);
                    }
                }
            }
        }

        /// <summary>
        /// Pass Khusus Padang Pasir Luas &amp; 5 Danau Oasis Gurun:
        /// - Ratusan Kaktus Saguaro HD (tunggal &amp; rumpun 2-3 batang) tersebar merata di seluruh gurun luas.
        /// - Ratusan Dead Bush / Semak Kering Gurun (DesertScrub_Bush) di gumuk &amp; hamparan pasir.
        /// - 5 Danau Oasis Gurun yang dikelilingi 12-16 Pohon Kurma Gurun (Desert_DatePalm_Tree), rumput oasis, &amp; batu pasir.
        /// Seluruh objek masuk petak Chunk_X_Z 25m agar tetap ringan &amp; 60+ FPS!
        /// </summary>
        public static void PopulateDedicatedDesertAndOasisPass(
            Transform floraRoot,
            SmoothBiomePropsBuilder.BiomeMaterialPack biomePropsMats,
            Material sandRockMat,
            Dictionary<Vector2Int, Transform> existingChunkMap = null)
        {
            if (floraRoot == null) return;

            var chunkMap = existingChunkMap ?? new Dictionary<Vector2Int, Transform>();
            if (existingChunkMap == null)
            {
                for (int i = 0; i < floraRoot.childCount; i++)
                {
                    var ch = floraRoot.GetChild(i);
                    if (ch == null || !ch.name.StartsWith("Chunk_")) continue;
                    var parts = ch.name.Split('_');
                    if (parts.Length >= 3 && int.TryParse(parts[1], out int cx) && int.TryParse(parts[2], out int cz))
                        chunkMap[new Vector2Int(cx, cz)] = ch;
                }
            }

            const float chunkSz = 25f;
            Transform GetChunk(float x, float z)
            {
                var key = new Vector2Int(Mathf.FloorToInt(x / chunkSz), Mathf.FloorToInt(z / chunkSz));
                if (!chunkMap.TryGetValue(key, out var tr) || tr == null)
                {
                    var go = new GameObject($"Chunk_{key.x}_{key.y}");
                    go.transform.SetParent(floraRoot, false);
                    tr = go.transform;
                    chunkMap[key] = tr;
                }
                return tr;
            }

            var rng = new System.Random(20261208);
            var placedCacti = new List<Vector2>(900);
            var placedPalms = new List<Vector2>(160);

            bool IsValidDesertSpot(float x, float z, float lakeMargin, out float y, out Vector3 n)
            {
                y = 0f; n = Vector3.up;
                float limit = SmoothMinecraftWorldGenerator.WorldHalfSize - 28f;
                if (x < 12f || x > limit || z > -20f || z < -limit) return false;
                if (SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(x, z)) return false;
                if (SmoothMinecraftWorldGenerator.ClassifyBiome(x, z) != SmoothMinecraftWorldGenerator.BiomeKind.Desert) return false;
                if (SmoothMinecraftWorldGenerator.ComputeWildernessMask(x, z) < 0.25f) return false;
                if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(x, z, lakeMargin)) return false;

                SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out y, out n);
                if (y < -0.15f || n.y < 0.56f) return false;
                if (RealisticGrassBuilder.IsPositionOnStoneOrRoad(new Vector3(x, y, z))) return false;
                return true;
            }

            bool NearAnyOasisShore(float x, float z, float extraR)
            {
                var p = new Vector2(x, z);
                var lakes = SmoothMinecraftWorldGenerator.NaturalLakes;
                for (int i = 0; i < lakes.Length; i++)
                {
                    if (!lakes[i].name.Contains("Oasis")) continue;
                    float r = lakes[i].radius + extraR;
                    if ((p - lakes[i].centerXZ).sqrMagnitude <= r * r) return true;
                }
                return false;
            }

            // 1. Pohon Gurun (Pohon Kurma Oasis) + Rumput Oasis + Batu Pasir mengelilingi SEMUA 5 Danau Oasis!
            int totalOasisPalms = 0;
            var allLakes = SmoothMinecraftWorldGenerator.NaturalLakes;
            for (int i = 0; i < allLakes.Length; i++)
            {
                var lk = allLakes[i];
                if (!lk.name.Contains("Oasis")) continue;

                int palmSlots = lk.radius >= 32f ? 18 : 14;
                for (int a = 0; a < palmSlots; a++)
                {
                    float baseAng = (a / (float)palmSlots) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.26f;
                    // Tanam tepat di pantai hijau datar Oasis (2.2m s.d. 13.5m dari tepi air) agar rimbun memeluk danau!
                    float ringDist = lk.radius + 2.4f + (a % 3) * 3.8f + (float)rng.NextDouble() * 2.0f;
                    float px = lk.centerXZ.x + Mathf.Cos(baseAng) * ringDist;
                    float pz = lk.centerXZ.y + Mathf.Sin(baseAng) * ringDist;

                    if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(px, pz, 1.4f)) continue;
                    SmoothMinecraftWorldGenerator.SampleMeshSurface(px, pz, out float py, out Vector3 pn);
                    if (py < lk.waterY - 0.15f || pn.y < 0.55f) continue;

                    var p2 = new Vector2(px, pz);
                    bool tooClose = false;
                    for (int k = 0; k < placedPalms.Count; k++)
                    {
                        if ((placedPalms[k] - p2).sqrMagnitude < 26f) { tooClose = true; break; }
                    }
                    if (tooClose) continue;
                    placedPalms.Add(p2);

                    // Condongkan Pohon Kurma secara anggun ke arah pusat air danau oasis
                    Vector2 toWater = lk.centerXZ - p2;
                    float leanYaw = Mathf.Atan2(toWater.x, toWater.y) * Mathf.Rad2Deg;
                    float sc = 0.92f + (float)rng.NextDouble() * 0.42f;

                    var chTr = GetChunk(px, pz);
                    SmoothBiomePropsBuilder.BuildDesertOasisPalmTree(chTr, new Vector3(px, py, pz), sc, leanYaw, rng, biomePropsMats);
                    totalOasisPalms++;

                    // Pasangan pohon kurma muda di dekatnya pada sebagian spot agar terlihat seperti kebun oasis alami
                    if (rng.NextDouble() < 0.35)
                    {
                        float ox = px + ((float)rng.NextDouble() - 0.5f) * 5.2f;
                        float oz = pz + ((float)rng.NextDouble() - 0.5f) * 5.2f;
                        if (!SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(ox, oz, 1.8f))
                        {
                            SmoothMinecraftWorldGenerator.SampleMeshSurface(ox, oz, out float oy, out Vector3 on);
                            if (oy >= -0.20f && on.y >= 0.55f)
                            {
                                SmoothBiomePropsBuilder.BuildDesertOasisPalmTree(GetChunk(ox, oz), new Vector3(ox, oy, oz), sc * 0.72f, leanYaw + 24f, rng, biomePropsMats);
                                totalOasisPalms++;
                            }
                        }
                    }
                }

                // Sabuk rumput oasis, semak, & batu pasir di bibir datar danau Oasis
                int shoreDecor = lk.radius >= 32f ? 32 : 24;
                for (int s = 0; s < shoreDecor; s++)
                {
                    float ang = (s / (float)shoreDecor) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.18f;
                    float r = lk.radius + 1.6f + (float)rng.NextDouble() * 11.5f;
                    float sx = lk.centerXZ.x + Mathf.Cos(ang) * r;
                    float sz = lk.centerXZ.y + Mathf.Sin(ang) * r;
                    if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(sx, sz, 0.9f)) continue;
                    SmoothMinecraftWorldGenerator.SampleMeshSurface(sx, sz, out float sy, out Vector3 sn);
                    if (sy < lk.waterY - 0.15f || sn.y < 0.55f) continue;

                    var chTr = GetChunk(sx, sz);
                    if (s % 4 == 0)
                        BuildSmoothBoulders(chTr, new Vector3(sx, sy, sz), sn, sandRockMat, 0.95f + (float)rng.NextDouble() * 0.85f, rng);
                    else
                        SmoothBiomePropsBuilder.BuildBeachSeaGrass(chTr, new Vector3(sx, sy, sz), sn, 1.05f + (float)rng.NextDouble() * 0.55f, rng, biomePropsMats);
                }
            }

            // 2. Hamparan KAKTUS SAGUARO PADAT di seluruh Bioma Desert (tunggal + rumpun 2-3 batang)
            int totalCacti = 0;
            float maxBound = SmoothMinecraftWorldGenerator.WorldHalfSize - 34f;
            for (float gx = 20f; gx <= maxBound; gx += 20f)
            {
                for (float gz = -maxBound; gz <= -24f; gz += 20f)
                {
                    bool isInner = gx < 560f && gz > -580f;
                    if (!isInner && rng.NextDouble() < 0.28) continue;

                    float x = gx + ((float)rng.NextDouble() - 0.5f) * 14f;
                    float z = gz + ((float)rng.NextDouble() - 0.5f) * 14f;
                    if (NearAnyOasisShore(x, z, 11f)) continue;
                    if (!IsValidDesertSpot(x, z, 5.5f, out float y, out _)) continue;

                    double roll = rng.NextDouble();
                    if (roll > (isInner ? 0.68 : 0.58)) continue;

                    var p2 = new Vector2(x, z);
                    bool overlap = false;
                    for (int k = 0; k < placedCacti.Count; k++)
                    {
                        if ((placedCacti[k] - p2).sqrMagnitude < 42f) { overlap = true; break; }
                    }
                    if (overlap) continue;
                    placedCacti.Add(p2);

                    float sc = 0.85f + (float)rng.NextDouble() * 0.72f;
                    SmoothBiomePropsBuilder.BuildFlutedSaguaroCactus(GetChunk(x, z), new Vector3(x, y, z), sc, (float)rng.NextDouble() * 360f, rng, biomePropsMats);
                    totalCacti++;

                    // 42% peluang muncul kaktus pendamping 2-3.5m di sebelahnya agar membentuk rumpun gurun alami!
                    if (rng.NextDouble() < 0.42)
                    {
                        float ca = (float)rng.NextDouble() * Mathf.PI * 2f;
                        float cd = 2.4f + (float)rng.NextDouble() * 2.6f;
                        float cx2 = x + Mathf.Cos(ca) * cd;
                        float cz2 = z + Mathf.Sin(ca) * cd;
                        if (IsValidDesertSpot(cx2, cz2, 5.5f, out float cy2, out _))
                        {
                            SmoothBiomePropsBuilder.BuildFlutedSaguaroCactus(GetChunk(cx2, cz2), new Vector3(cx2, cy2, cz2), sc * (0.58f + (float)rng.NextDouble() * 0.30f), (float)rng.NextDouble() * 360f, rng, biomePropsMats);
                            totalCacti++;
                        }
                    }
                }
            }

            // 3. Hamparan DEAD BUSH / SEMAK KERING GURUN SANGAT BANYAK di seluruh Bioma Desert!
            int totalDeadBushes = 0;
            for (float gx = 18f; gx <= maxBound; gx += 15f)
            {
                for (float gz = -maxBound; gz <= -22f; gz += 15f)
                {
                    bool isInner = gx < 580f && gz > -600f;
                    double chance = isInner ? 0.72 : 0.56;
                    if (rng.NextDouble() > chance) continue;

                    float x = gx + ((float)rng.NextDouble() - 0.5f) * 11f;
                    float z = gz + ((float)rng.NextDouble() - 0.5f) * 11f;
                    if (NearAnyOasisShore(x, z, 6f)) continue;
                    if (!IsValidDesertSpot(x, z, 4.0f, out float y, out _)) continue;

                    float sc = 0.80f + (float)rng.NextDouble() * 0.75f;
                    SmoothBiomePropsBuilder.BuildDesertScrub(GetChunk(x, z), new Vector3(x, y, z), sc, rng, biomePropsMats);
                    totalDeadBushes++;

                    // Pasangan dead bush kecil berdekatan agar padang pasir terasa hidup dan alami
                    if (rng.NextDouble() < 0.44)
                    {
                        float da = (float)rng.NextDouble() * Mathf.PI * 2f;
                        float dd = 1.6f + (float)rng.NextDouble() * 2.2f;
                        float dx2 = x + Mathf.Cos(da) * dd;
                        float dz2 = z + Mathf.Sin(da) * dd;
                        if (IsValidDesertSpot(dx2, dz2, 4.0f, out float dy2, out _))
                        {
                            SmoothBiomePropsBuilder.BuildDesertScrub(GetChunk(dx2, dz2), new Vector3(dx2, dy2, dz2), sc * 0.72f, rng, biomePropsMats);
                            totalDeadBushes++;
                        }
                    }
                }
            }

            Debug.Log($"[EldaraDesertPass] Padang Pasir Luas selesai: {totalCacti} Kaktus Saguaro, {totalDeadBushes} Dead Bush, & {totalOasisPalms} Pohon Kurma di sekitar 5 Danau Oasis!");
        }

        /// <summary>
        /// Pass Khusus Hutan Rimba Luas (Expanded Jungle Rainforest):
        /// Menanam ratusan Pohon Rimba asli (Giant &amp; Mid JungleTree berakar banir dari Mesh_JungleSanctuaryShared.asset),
        /// Semak Rimba (JungleBush), Rumpun Bambu, Pakis, &amp; Batu Berlumut di SELURUH hamparan Bioma Jungle yang diperluas
        /// (X: 16..875, Z: -36..875 — di luar inti Kuil Rimba 206..494 yang sudah diisi padat oleh BuildOpenWorldJungleSanctuary!).
        /// 100% memakai mesh berbagi &amp; GPU Instancing + Chunk 25m agar bebas bloat &amp; 60+ FPS!
        /// </summary>
        public static void PopulateDedicatedJungleRainforestPass(
            Transform floraRoot,
            SmoothBiomePropsBuilder.BiomeMaterialPack biomePropsMats,
            Material mossyRockMat,
            Dictionary<Vector2Int, Transform> chunkMap = null)
        {
            if (floraRoot == null) return;

            var shared = SceneSetupTool.GetOrLoadSharedJungleAssets();
            if (shared.giantVariants == null || shared.giantVariants.Length == 0 ||
                shared.midVariants   == null || shared.midVariants.Length == 0)
            {
                Debug.LogWarning("[Eldara] Shared Jungle Tree assets belum tersedia untuk PopulateDedicatedJungleRainforestPass.");
                return;
            }

            if (chunkMap == null)
            {
                chunkMap = new Dictionary<Vector2Int, Transform>();
                for (int i = 0; i < floraRoot.childCount; i++)
                {
                    var ch = floraRoot.GetChild(i);
                    if (ch == null || !ch.name.StartsWith("Chunk_")) continue;
                    string[] p = ch.name.Split('_');
                    if (p.Length >= 3 && int.TryParse(p[1], out int cx) && int.TryParse(p[2], out int cz))
                        chunkMap[new Vector2Int(cx, cz)] = ch;
                }
            }

            Transform GetChunk(float wx, float wz)
            {
                var key = new Vector2Int(Mathf.FloorToInt(wx / 25f), Mathf.FloorToInt(wz / 25f));
                if (!chunkMap.TryGetValue(key, out var tr) || tr == null)
                {
                    var cg = new GameObject($"Chunk_{key.x}_{key.y}");
                    cg.transform.SetParent(floraRoot, false);
                    tr = cg.transform;
                    chunkMap[key] = tr;
                }
                return tr;
            }

            var rng = new System.Random(20261208);
            var placedGiants    = new List<Vector2>(320);
            var placedAll       = new List<Vector2>(900);
            var cocoaCandidates = new List<Transform>(750);
            int giantIdx = 0, midIdx = 0, bushIdx = 0;

            bool IsInsideSanctuaryCore(float x, float z) => x >= 206f && x <= 494f && z >= 206f && z <= 494f;

            bool TryPlaceJungleTree(float x, float z, bool preferGiant, bool allowNearSanctuaryEdge = false)
            {
                if (!allowNearSanctuaryEdge && IsInsideSanctuaryCore(x, z)) return false;
                if (SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(x, z)) return false;
                if (SmoothMinecraftWorldGenerator.ComputeWildernessMask(x, z) < 0.25f && !allowNearSanctuaryEdge) return false;
                if (SmoothMinecraftWorldGenerator.ClassifyBiome(x, z) != SmoothMinecraftWorldGenerator.BiomeKind.Jungle) return false;
                if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(x, z, 3.8f)) return false;

                SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float y, out Vector3 n);
                if (n.y < 0.50f) return false;

                Vector3 rawPos = new Vector3(x, y, z);
                if (RealisticGrassBuilder.IsPositionOnStoneOrRoad(rawPos)) return false;

                Vector2 p2 = new Vector2(x, z);
                float minDistSq = preferGiant ? 100f : 64f;
                for (int i = 0; i < placedAll.Count; i++)
                {
                    if ((placedAll[i] - p2).sqrMagnitude < minDistSq) return false;
                }
                if (preferGiant)
                {
                    for (int i = 0; i < placedGiants.Count; i++)
                    {
                        if ((placedGiants[i] - p2).sqrMagnitude < 196f) return false;
                    }
                }

                // Tanamkan akar banir kokoh ke lereng bukit/gunung rimba agar 0% mengambang!
                float footprintR = preferGiant ? 2.4f : 1.35f;
                float slopeDrop  = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(x, z, footprintR);
                float sink       = Mathf.Clamp((preferGiant ? 0.55f : 0.35f) + slopeDrop * 0.65f, 0.35f, 3.4f);
                Vector3 plantedPos = new Vector3(x, y - sink, z);

                var chTr = GetChunk(x, z);
                Material leafMat = shared.leafMats[(giantIdx + midIdx) % shared.leafMats.Length];

                GameObject treeGo;
                if (preferGiant)
                {
                    var v = shared.giantVariants[giantIdx % shared.giantVariants.Length];
                    float h = 29f + (float)rng.NextDouble() * 23f; // 29–52m
                    treeGo = SceneSetupTool.SpawnSharedJungleTree(chTr, $"JungleBiome_GiantTree_{giantIdx}", plantedPos, v, h, shared.trunkBarkMat, leafMat, 2.0f);
                    placedGiants.Add(p2);
                    giantIdx++;
                }
                else
                {
                    var v = shared.midVariants[midIdx % shared.midVariants.Length];
                    float h = 16f + (float)rng.NextDouble() * 16f; // 16–32m
                    treeGo = SceneSetupTool.SpawnSharedJungleTree(chTr, $"JungleBiome_MidTree_{midIdx}", plantedPos, v, h, shared.trunkBarkMat, leafMat, 2.2f);
                    midIdx++;
                }

                if (treeGo != null && rng.NextDouble() < (preferGiant ? 0.58 : 0.48))
                    cocoaCandidates.Add(treeGo.transform);

                placedAll.Add(p2);

                // Semak rimba, rumpun bambu, pakis, & batu lumut alami di bawah naungan pohon rimba
                if (shared.bushVariants != null && shared.bushVariants.Length > 0 && rng.NextDouble() < 0.46)
                {
                    float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float dist = 3.0f + (float)rng.NextDouble() * 4.2f;
                    float bx = x + Mathf.Cos(ang) * dist;
                    float bz = z + Mathf.Sin(ang) * dist;
                    if (!SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(bx, bz, 2.2f) &&
                        !SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(bx, bz))
                    {
                        SmoothMinecraftWorldGenerator.SampleMeshSurface(bx, bz, out float by, out Vector3 bn);
                        if (bn.y >= 0.55f)
                        {
                            SceneSetupTool.SpawnSharedJungleBush(
                                GetChunk(bx, bz), $"JungleBiome_Bush_{bushIdx}",
                                new Vector3(bx, by - 0.12f, bz),
                                shared.bushVariants[bushIdx % shared.bushVariants.Length],
                                shared.bushMats[bushIdx % shared.bushMats.Length],
                                0.85f + (float)rng.NextDouble() * 0.55f, bn);
                            bushIdx++;
                        }
                    }
                }

                if (rng.NextDouble() < 0.32)
                {
                    float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float dist = 4.0f + (float)rng.NextDouble() * 4.8f;
                    float fx = x + Mathf.Cos(ang) * dist;
                    float fz = z + Mathf.Sin(ang) * dist;
                    if (!SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(fx, fz, 2.2f) &&
                        !SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(fx, fz))
                    {
                        SmoothMinecraftWorldGenerator.SampleMeshSurface(fx, fz, out float fy, out Vector3 fn);
                        if (fn.y >= 0.60f && !RealisticGrassBuilder.IsPositionOnStoneOrRoad(new Vector3(fx, fy, fz)))
                        {
                            if (rng.NextDouble() < 0.65)
                                SmoothBiomePropsBuilder.BuildSmoothBambooCluster(GetChunk(fx, fz), new Vector3(fx, fy, fz), 0.95f + (float)rng.NextDouble() * 0.55f, rng, biomePropsMats);
                            else
                                RealisticBushBuilder.BuildForestShrub(new Vector3(fx, fy, fz), 0.90f + (float)rng.NextDouble() * 0.45f, GetChunk(fx, fz), RealisticBushBuilder.ShrubStyle.AlpineFern);
                        }
                    }
                }
                else if (mossyRockMat != null && rng.NextDouble() < 0.14)
                {
                    float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float dist = 3.6f + (float)rng.NextDouble() * 4.5f;
                    float rx = x + Mathf.Cos(ang) * dist;
                    float rz = z + Mathf.Sin(ang) * dist;
                    if (!SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(rx, rz, 2.0f))
                    {
                        SmoothMinecraftWorldGenerator.SampleMeshSurface(rx, rz, out float ry, out Vector3 rn);
                        if (rn.y >= 0.55f)
                            BuildSmoothBoulders(GetChunk(rx, rz), new Vector3(rx, ry, rz), rn, mossyRockMat, 1.0f + (float)rng.NextDouble() * 1.1f, rng);
                    }
                }

                return true;
            }

            // 1. Sabuk Rimba Dalam & Tengah (diperluas ke Utara-Tengah X=-155 & Tenggara Z=-110 hingga perbatasan bukit 580m!)
            for (float gx = -155f; gx <= 580f; gx += 22f)
            {
                for (float gz = -110f; gz <= 580f; gz += 22f)
                {
                    float x = gx + ((float)rng.NextDouble() - 0.5f) * 16f;
                    float z = gz + ((float)rng.NextDouble() - 0.5f) * 16f;
                    if (IsInsideSanctuaryCore(x, z)) continue;
                    if (SmoothMinecraftWorldGenerator.ClassifyBiome(x, z) != SmoothMinecraftWorldGenerator.BiomeKind.Jungle) continue;

                    double roll = rng.NextDouble();
                    if (roll < 0.34)
                        TryPlaceJungleTree(x, z, preferGiant: true);
                    else if (roll < 0.82)
                        TryPlaceJungleTree(x, z, preferGiant: false);
                    else
                    {
                        if (!SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(x, z, 2.6f) &&
                            !SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(x, z))
                        {
                            SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float by, out Vector3 bn);
                            if (bn.y >= 0.62f && !RealisticGrassBuilder.IsPositionOnStoneOrRoad(new Vector3(x, by, z)))
                                SmoothBiomePropsBuilder.BuildSmoothBambooCluster(GetChunk(x, z), new Vector3(x, by, z), 1.05f + (float)rng.NextDouble() * 0.55f, rng, biomePropsMats);
                        }
                    }
                }
            }

            // 2. Sabuk Pegunungan & Rimba Luar (X -155..870m, Z -110..870m — seluruh puncak & lembah Rimba!)
            float outerMax = SmoothMinecraftWorldGenerator.WorldHalfSize - 28f;
            for (float gx = -155f; gx <= outerMax; gx += 28f)
            {
                for (float gz = -110f; gz <= outerMax; gz += 28f)
                {
                    if (gx <= 580f && gz <= 580f) continue;
                    float x = gx + ((float)rng.NextDouble() - 0.5f) * 20f;
                    float z = gz + ((float)rng.NextDouble() - 0.5f) * 20f;
                    if (SmoothMinecraftWorldGenerator.ClassifyBiome(x, z) != SmoothMinecraftWorldGenerator.BiomeKind.Jungle) continue;

                    double roll = rng.NextDouble();
                    if (roll < 0.44)
                        TryPlaceJungleTree(x, z, preferGiant: true);
                    else if (roll < 0.92)
                        TryPlaceJungleTree(x, z, preferGiant: false);
                    else
                    {
                        if (!SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(x, z, 2.6f))
                        {
                            SmoothMinecraftWorldGenerator.SampleMeshSurface(x, z, out float by, out Vector3 bn);
                            if (bn.y >= 0.60f)
                                SmoothBiomePropsBuilder.BuildSmoothBambooCluster(GetChunk(x, z), new Vector3(x, by, z), 1.05f + (float)rng.NextDouble() * 0.60f, rng, biomePropsMats);
                        }
                    }
                }
            }

            // 3. Lingkar Rimbun Pohon Rimba & Bambu Mengelilingi Laguna Timur Laut (Lagoon_Jungle_NE di 460, 460)
            Vector2 lagoonC = new Vector2(460f, 460f);
            for (int i = 0; i < 16; i++)
            {
                float ang = (i / 16f) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.25f;
                float r   = 34.5f + (float)rng.NextDouble() * 14f;
                float lx  = lagoonC.x + Mathf.Cos(ang) * r;
                float lz  = lagoonC.y + Mathf.Sin(ang) * r;
                TryPlaceJungleTree(lx, lz, preferGiant: (i % 3 == 0), allowNearSanctuaryEdge: true);
            }

            // 4. Tumbuhkan Buah Kakao (Biji Coklat) menempel alami di batang Pohon Rimba Luar!
            Physics.SyncTransforms();
            int cocoaPodsTotal = 0;
            for (int i = 0; i < cocoaCandidates.Count; i++)
            {
                var t = cocoaCandidates[i];
                if (t == null) continue;
                bool isGiant = t.name.Contains("Giant");
                cocoaPodsTotal += SceneSetupTool.SpawnCocoaPodsOnJungleTree(
                    t, shared.cocoaPodMesh, shared.cocoaStageMats,
                    minPods: 1, maxPods: isGiant ? 3 : 2, rng: rng);
            }

            Debug.Log($"<color=#44FF88>✓ Hutan Rimba Luas Bioma Jungle diisi {giantIdx} Pohon Rimba Raksasa + {midIdx} Pohon Rimba Menengah + {bushIdx} Semak Rimba + {cocoaPodsTotal} Buah Kakao Biji Coklat &amp; Bambu HD!</color>");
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
            // 1 GameObject tunggal per batu HD agar jumlah objek scene hemat 4x lipat & loading instan!
            float slopeDrop = SmoothMinecraftWorldGenerator.ComputeFootprintSlopeDrop(pos.x, pos.z, 1.0f * scale);
            float sink = Mathf.Clamp(0.32f * scale + slopeDrop * 0.72f, 0.28f, 1.85f);

            var b = new GameObject("NaturalBoulder");
            b.transform.SetParent(parent, false);
            b.transform.position = new Vector3(pos.x, pos.y - sink, pos.z);
            b.transform.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, normal, 0.65f).normalized)
                                 * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            b.transform.localScale = new Vector3(scale * 1.25f, scale * 0.90f, scale * 1.10f);

            Mesh rockMesh = GetOrCreateNaturalRockMesh(rng.Next(0, 3));
            b.AddComponent<MeshFilter>().sharedMesh = rockMesh;
            b.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var mc = b.AddComponent<MeshCollider>();
            mc.sharedMesh = rockMesh;
            mc.convex = true;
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

        public static Material GetOrCreateSmoothTerrainMaterial()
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
            var sandTex  = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/SlavicWorld/Textures/Pobbles_Sand_Dirt.png");
            var rockTex  = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/MedievalVillage/Textures/T_RockTrim_BaseColor.png");
            var rockNorm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/MedievalVillage/Textures/T_RockTrim_Normal.png");
            var mossTex  = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/GoblinBiome/Terrain/T_Goblin_Moss.png");

            EnsureNormalImporter(normTex);
            EnsureNormalImporter(rockNorm);

            if (grassTex != null && mat.HasProperty("_GrassMap")) mat.SetTexture("_GrassMap", grassTex);
            if (normTex  != null && mat.HasProperty("_BumpMap"))  mat.SetTexture("_BumpMap", normTex);
            if (sandTex  != null && mat.HasProperty("_SandMap"))  mat.SetTexture("_SandMap", sandTex);
            if (rockTex  != null && mat.HasProperty("_RockMap"))  mat.SetTexture("_RockMap", rockTex);
            if (rockNorm != null && mat.HasProperty("_RockBump")) mat.SetTexture("_RockBump", rockNorm);
            if (mossTex  != null && mat.HasProperty("_MossMap"))  mat.SetTexture("_MossMap", mossTex);

            if (mat.HasProperty("_BumpScale"))      mat.SetFloat("_BumpScale", 0.90f);
            if (mat.HasProperty("_RockBumpScale"))  mat.SetFloat("_RockBumpScale", 1.15f);
            if (mat.HasProperty("_Tiling"))         mat.SetFloat("_Tiling", 0.08f);
            if (mat.HasProperty("_CliffColor"))     mat.SetColor("_CliffColor", new Color(0.58f, 0.56f, 0.54f, 1f));
            if (mat.HasProperty("_DeepCliffColor")) mat.SetColor("_DeepCliffColor", new Color(0.34f, 0.33f, 0.32f, 1f));
            if (mat.HasProperty("_SnowColor"))      mat.SetColor("_SnowColor", new Color(0.95f, 0.98f, 1.0f, 1f));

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

        public static Material GetOrCreateWaterMaterial()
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

        public static Material GetOrCreateOceanWaterMaterial()
        {
            var waterShader = Shader.Find("Eldara/RealisticWater")
                           ?? Shader.Find("Universal Render Pipeline/Lit")
                           ?? Shader.Find("Standard");
            string path = AssetDir + "/M_OceanOpenSeaWater.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(waterShader) { name = "M_OceanOpenSeaWater" };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (waterShader != null && mat.shader != waterShader)
            {
                mat.shader = waterShader;
            }

            if (waterShader != null && waterShader.name == "Eldara/RealisticWater")
            {
                // Biru safir samudra dalam + toska kristal pantai karang + ombak samudra nyata & busa pantai
                mat.SetColor("_DeepColor",    new Color(0.015f, 0.16f, 0.34f, 0.92f));
                mat.SetColor("_ShallowColor", new Color(0.08f,  0.64f, 0.74f, 0.44f));
                mat.SetColor("_FresnelColor", new Color(0.68f,  0.88f, 1.00f, 1.00f));
                mat.SetColor("_FoamColor",    new Color(0.96f,  0.99f, 1.00f, 1.00f));
                mat.SetFloat("_Smoothness",   0.97f);
                mat.SetFloat("_WaveSpeed",    1.35f);
                mat.SetFloat("_WaveScale",    0.42f);
                mat.SetFloat("_WaveStrength", 0.78f);
                mat.SetFloat("_WaveHeight",   0.14f);
                mat.SetFloat("_FoamAmount",   1.15f);
            }
            else if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", new Color(0.04f, 0.36f, 0.62f, 0.88f));
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material GetOrCreateSandRockMaterial()
        {
            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var rockBaseTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/MedievalVillage/Textures/T_RockTrim_BaseColor.png");
            var rockNormTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/MedievalVillage/Textures/T_RockTrim_Normal.png");
            return MakeSharedBiomeMat(AssetDir + "/M_BiomeSandstone.mat", litShader, new Color(0.92f, 0.80f, 0.56f), 0.08f, rockBaseTex, rockNormTex, 1.0f);
        }

        public static Material GetOrCreateMossyRockMaterial()
        {
            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var rockBaseTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/MedievalVillage/Textures/T_RockTrim_BaseColor.png");
            var rockNormTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/MedievalVillage/Textures/T_RockTrim_Normal.png");
            return MakeSharedBiomeMat(AssetDir + "/M_BiomeMossyStone.mat", litShader, new Color(0.54f, 0.62f, 0.48f), 0.14f, rockBaseTex, rockNormTex, 1.1f);
        }

        public static void PersistWaterMeshesToAsset(GameObject lakesRoot)
        {
            if (lakesRoot != null)
                PersistSceneMeshesToAsset(lakesRoot, WaterMeshP, persistMaterials: false);
        }

        private static void EnsureNormalImporter(Texture2D tex)
        {
            // Hindari SaveAndReimport() saat InitializeOnLoad agar Editor tidak terjebak loop reimport.
        }

        private static Material MakeSharedBiomeMat(
            string assetPath, Shader shader, Color albedo, float smoothness,
            Texture2D baseTex = null, Texture2D normTex = null, float bumpScale = 1.0f)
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
            if (baseTex != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", baseTex);
                mat.SetTextureScale("_BaseMap", new Vector2(2f, 2f));
            }
            if (normTex != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normTex);
                mat.SetTextureScale("_BumpMap", new Vector2(2f, 2f));
                mat.EnableKeyword("_NORMALMAP");
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void PersistSceneMeshesToAsset(GameObject root, string assetPath, bool persistMaterials)
        {
            if (root == null) return;

            AssetDatabase.StartAssetEditing();
            try
            {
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
            finally
            {
                AssetDatabase.StopAssetEditing();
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

#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Pembaruan cepat khusus Bioma Ocean (Samudra Luas Barat &amp; Pantai Karang HD):
    /// 1. Membangun ulang HANYA chunk terrain sisi barat (cx = 0..4, X: -900..-150) agar menjadi pantai pasir landai
    ///    &amp; samudra terbuka luas hingga cakrawala (menghapus pagar gunung barat &amp; bentuk danau bulat lama!)
    /// 2. Mengganti piringan danau laut lama dengan hamparan Samudra Terbuka (Ocean_OpenSea_Main) +
    ///    Cakrawala Laut Tak Berujung (Ocean_Horizon_Endless hingga X = -2850m) + 2 Pulau Karang Tropis
    /// 3. Menanam Pohon Kelapa pantai, rumput bukit pasir, batu pesisir, terumbu karang, &amp; kelp bawah laut
    ///    tanpa menyentuh Desa Eldara, Cherry Grove HD, Jungle, Desert, maupun Pale Garden!
    /// </summary>
    public static class EldaraOceanUpgradeTool
    {
        private const string PrefKey            = "Eldara_Ocean_OpenSea_HD_V2";
        private const string ChunksMeshP        = "Assets/_Project/Art/Environment/MinecraftSmooth/Mesh_MinecraftSmoothChunks.asset";
        private const string BiomeFloraRootName = "--- MINECRAFT BIOME FLORA ---";
        private static bool isRunning;

        [InitializeOnLoadMethod]
        private static void AutoUpgradeOnceOnLoad()
        {
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorApplication.delayCall += TryAutoUpgrade;
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            EditorApplication.delayCall += TryAutoUpgrade;
        }

        private static void TryAutoUpgrade()
        {
            if (isRunning || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorPrefs.GetBool(PrefKey, false)) return;

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || !scene.name.Contains("SampleScene")) return;
            if (GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName) == null) return;

            UpgradeOceanInActiveScene(saveScene: true);
        }

        [MenuItem("Eldara/Dunia/Perbaiki Bioma Ocean (Samudra Luas HD)", priority = 20)]
        public static void UpgradeOceanMenu()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Hentikan Play Mode", "Silakan keluar dari Play Mode terlebih dahulu.", "OK");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.name.Contains("SampleScene"))
            {
                string samplePath = "Assets/Scenes/SampleScene.unity";
                if (System.IO.File.Exists(samplePath))
                    EditorSceneManager.OpenScene(samplePath);
                else
                {
                    EditorUtility.DisplayDialog("Buka SampleScene", "Silakan buka SampleScene terlebih dahulu.", "OK");
                    return;
                }
            }

            UpgradeOceanInActiveScene(saveScene: true);
        }

        public static void UpgradeOceanInActiveScene(bool saveScene)
        {
            if (isRunning) return;
            isRunning = true;
            // Tandai di awal agar tidak pernah berulang / loop saat domain reload
            EditorPrefs.SetBool(PrefKey, true);

            try
            {
                var scene = SceneManager.GetActiveScene();
                if (!scene.IsValid() || !scene.isLoaded || !scene.name.Contains("SampleScene"))
                    return;

                var terrainRoot = GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName);
                if (terrainRoot == null)
                {
                    Debug.LogWarning("[EldaraOceanUpgrade] TerrainRoot belum ditemukan di SampleScene.");
                    return;
                }

                EditorUtility.DisplayProgressBar("Memperbaiki Bioma Ocean HD", "Membentuk garis pantai & dasar Samudra Barat luas (cx 0..4)...", 0.18f);
                Material terrainMat    = SmoothMinecraftWorldSetupTool.GetOrCreateSmoothTerrainMaterial();
                Material lakeWaterMat  = SmoothMinecraftWorldSetupTool.GetOrCreateWaterMaterial();
                Material oceanWaterMat = SmoothMinecraftWorldSetupTool.GetOrCreateOceanWaterMaterial();
                Material sandRockMat   = SmoothMinecraftWorldSetupTool.GetOrCreateSandRockMaterial();

                // 1. Bangun ulang hanya 60 chunk barat (X: -900..-150) & simpan in-place ke Mesh_MinecraftSmoothChunks.asset
                var rebuiltChunks = SmoothMinecraftWorldGenerator.RebuildTerrainChunksRange(terrainRoot, terrainMat, minCx: 0, maxCx: 4);
                PersistUpdatedChunkMeshesInPlace(rebuiltChunks);

                // 2. Bangun permukaan Samudra Terbuka + Cakrawala Laut Tak Berujung (-2850m) + 5 Danau Alami
                EditorUtility.DisplayProgressBar("Memperbaiki Bioma Ocean HD", "Memasang permukaan Samudra Terbuka & cakrawala laut...", 0.42f);
                GameObject lakesRoot = SmoothMinecraftWorldGenerator.BuildNaturalLakesVisuals(lakeWaterMat, oceanWaterMat);
                SmoothMinecraftWorldSetupTool.PersistWaterMeshesToAsset(lakesRoot);

                // 3. Bersihkan pohon/batu darat lama yang kini terendam air samudra + flora Ocean lama
                EditorUtility.DisplayProgressBar("Memperbaiki Bioma Ocean HD", "Membersihkan objek terendam & flora Ocean lama...", 0.58f);
                int cleanedOld = CleanSubmergedAndOldOceanProps();

                // 4. Tanam Pohon Kelapa pantai, rumput pantai, pulau karang, batu pesisir, terumbu karang, & kelp
                EditorUtility.DisplayProgressBar("Memperbaiki Bioma Ocean HD", "Menanam Pohon Kelapa, terumbu karang, & rumput laut HD...", 0.74f);
                SmoothBiomePropsBuilder.ResetMeshCaches();
                var biomeMats = SmoothBiomePropsBuilder.CreateOrLoadMaterials();
                var floraRoot = GameObject.Find(BiomeFloraRootName) ?? new GameObject(BiomeFloraRootName);
                SmoothMinecraftWorldSetupTool.PopulateDedicatedOceanCoastAndReefPass(floraRoot.transform, biomeMats, sandRockMat);

                // 5. Perbarui dinding bawah tanah 64m agar tepi barat (-900m) ikut turun ke dasar laut (-13.5m)
                EditorUtility.DisplayProgressBar("Memperbaiki Bioma Ocean HD", "Menyelaraskan dasar laut 64m & menyimpan SampleScene...", 0.88f);
                WorldDepthSetupTool.ApplyUndergroundDepthToActiveScene(saveScene: false);

                var crd = Object.FindFirstObjectByType<ChunkRenderDistance>();
                if (crd != null)
                {
                    crd.PruneNullZones();
                    EditorUtility.SetDirty(crd);
                }

                Physics.SyncTransforms();
                AssetDatabase.SaveAssets();
                if (saveScene)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }

                SceneView.RepaintAll();
                Debug.Log($"<color=#22DDFF>✓ Bioma Ocean berhasil diubah menjadi Samudra Luas Terbuka HD! ({rebuiltChunks.Count} chunk pantai/laut diperbarui, {cleanedOld} objek lama dibersihkan, Pohon Kelapa & terumbu karang terpasang!)</color>");
            }
            finally
            {
                isRunning = false;
                EditorUtility.ClearProgressBar();
            }
        }

        private static void PersistUpdatedChunkMeshesInPlace(List<(string meshName, Mesh mesh, GameObject chunkGo)> rebuiltChunks)
        {
            if (rebuiltChunks == null || rebuiltChunks.Count == 0) return;

            var existingByName = new Dictionary<string, Mesh>();
            var allAssets = AssetDatabase.LoadAllAssetsAtPath(ChunksMeshP);
            if (allAssets != null)
            {
                for (int i = 0; i < allAssets.Length; i++)
                {
                    if (allAssets[i] is Mesh m && !string.IsNullOrEmpty(m.name))
                        existingByName[m.name] = m;
                }
            }

            bool hasMainAsset = AssetDatabase.LoadMainAssetAtPath(ChunksMeshP) != null;

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < rebuiltChunks.Count; i++)
                {
                    var item = rebuiltChunks[i];
                    Mesh finalAssetMesh;
                    if (existingByName.TryGetValue(item.meshName, out Mesh existing) && existing != null)
                    {
                        EditorUtility.CopySerialized(item.mesh, existing);
                        existing.name = item.meshName;
                        EditorUtility.SetDirty(existing);
                        Object.DestroyImmediate(item.mesh);
                        finalAssetMesh = existing;
                    }
                    else
                    {
                        if (!hasMainAsset)
                        {
                            AssetDatabase.CreateAsset(item.mesh, ChunksMeshP);
                            hasMainAsset = true;
                        }
                        else
                        {
                            AssetDatabase.AddObjectToAsset(item.mesh, ChunksMeshP);
                        }
                        finalAssetMesh = item.mesh;
                    }

                    if (item.chunkGo != null)
                    {
                        var mf = item.chunkGo.GetComponent<MeshFilter>();
                        if (mf != null) mf.sharedMesh = finalAssetMesh;
                        var mc = item.chunkGo.GetComponent<MeshCollider>();
                        if (mc != null) mc.sharedMesh = finalAssetMesh;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        private static int CleanSubmergedAndOldOceanProps()
        {
            var toDestroy = new List<GameObject>(512);
            string[] containers = { BiomeFloraRootName, "--- WILDERNESS ---", "--- VILLAGE SURROUNDING FOREST ---" };

            void Scan(Transform parent)
            {
                for (int i = 0; i < parent.childCount; i++)
                {
                    var ch = parent.GetChild(i);
                    if (ch == null) continue;
                    if (ch.name.StartsWith("Chunk_"))
                    {
                        Scan(ch);
                        continue;
                    }

                    string nm = ch.name;
                    if (nm == "OceanCoral_Reef" || nm == "Tropical_Palm_Tree" || nm == "OceanBeachGrass_HD" || nm == "OceanKelp_HD")
                    {
                        toDestroy.Add(ch.gameObject);
                        continue;
                    }

                    Vector3 p = ch.position;
                    // Hanya periksa sisi barat zona Ocean baru (X < -175)
                    if (p.x < -175f && SmoothMinecraftWorldGenerator.GetOceanZWindow(p.z) > 0.25f)
                    {
                        bool inOcean = SmoothMinecraftWorldGenerator.ClassifyBiome(p.x, p.z) == SmoothMinecraftWorldGenerator.BiomeKind.Ocean;
                        float newGroundY = SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(p.x, p.z);
                        if (inOcean || newGroundY < SmoothMinecraftWorldGenerator.OceanSeaLevel + 0.15f)
                        {
                            toDestroy.Add(ch.gameObject);
                        }
                    }
                }
            }

            for (int c = 0; c < containers.Length; c++)
            {
                var root = GameObject.Find(containers[c]);
                if (root != null) Scan(root.transform);
            }

            for (int i = 0; i < toDestroy.Count; i++)
            {
                if (toDestroy[i] != null) Object.DestroyImmediate(toDestroy[i]);
            }
            return toDestroy.Count;
        }
    }
}
#endif

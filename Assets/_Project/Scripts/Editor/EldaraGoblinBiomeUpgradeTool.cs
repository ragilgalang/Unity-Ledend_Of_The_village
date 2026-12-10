#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Pembaruan Otomatis Bioma &amp; Benteng Rawa Goblin Ultra-HD di SampleScene:
    /// 1. Memperbarui chunk terrain Selatan Jauh / Barat Daya (cx 0..6, cz 0..3) in-place + refresh MeshCollider.
    /// 2. Memasang ulang --- MINECRAFT NATURAL LAKES --- termasuk 3 Kolam Rawa Goblin.
    /// 3. Membersihkan flora Pale Garden/Wilderness lama di dalam Bioma Goblin.
    /// 4. Membangun Benteng Raja Goblin (Palisade, Gerbang, 3 Menara Pengawas + AlarmBell, 6 Gubuk, Kuali Racun, Tahta, &amp; 29 Goblin + Boss)
    ///    serta Hutan Rawa Goblin (ratusan Pohon Rawa Purba, Jamur Bercahaya, &amp; Batu Kristal Racun).
    /// </summary>
    public static class EldaraGoblinBiomeUpgradeTool
    {
        private const string PrefKey            = "Eldara_GoblinBiomeHD_V1";
        private const string ChunksMeshP        = "Assets/_Project/Art/Environment/MinecraftSmooth/Mesh_MinecraftSmoothChunks.asset";
        private const string BiomeFloraRootName = "--- MINECRAFT BIOME FLORA ---";
        private static bool isRunning;
        private static bool triedThisSession;

        [InitializeOnLoadMethod]
        private static void AutoApplyOnceOnLoad()
        {
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorApplication.delayCall += TryAutoApply;
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            triedThisSession = false;
            EditorApplication.delayCall += TryAutoApply;
        }

        private static void TryAutoApply()
        {
            if (isRunning || triedThisSession || EditorApplication.isPlayingOrWillChangePlaymode) return;

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || !scene.name.Contains("SampleScene")) return;
            if (GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName) == null) return;

            bool hasStronghold = GameObject.Find(EldaraGoblinBiomeBuilder.StrongholdRootName) != null
                              && GameObject.Find("BOSS_Raja_Goblin") != null;
            if (hasStronghold && EditorPrefs.GetBool(PrefKey, false)) return;

            triedThisSession = true;
            InstallGoblinBiomeInActiveScene(saveScene: true);
        }

        [MenuItem("Eldara/Dunia/Bangun Bioma & Benteng Goblin HD", priority = 23)]
        public static void InstallGoblinBiomeMenu()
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

            InstallGoblinBiomeInActiveScene(saveScene: true);
        }

        public static void InstallGoblinBiomeInActiveScene(bool saveScene)
        {
            if (isRunning) return;
            isRunning = true;
            EditorPrefs.SetBool(PrefKey, true);

            try
            {
                var scene = SceneManager.GetActiveScene();
                if (!scene.IsValid() || !scene.isLoaded || !scene.name.Contains("SampleScene"))
                    return;

                var terrainRoot = GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName);
                int rebuiltChunkCount = 0;

                if (terrainRoot != null)
                {
                    EditorUtility.DisplayProgressBar("Membangun Bioma Goblin HD",
                        "Membentuk lembah Benteng Goblin, tanah rawa gelap, & 3 kolam rawa (cx 0..6, cz 0..3)...", 0.18f);
                    Material terrainMat = SmoothMinecraftWorldSetupTool.GetOrCreateSmoothTerrainMaterial();
                    var rebuiltChunks = SmoothMinecraftWorldGenerator.RebuildTerrainChunksRange(
                        terrainRoot, terrainMat, minCx: 0, maxCx: 6, minCz: 0, maxCz: 3);
                    PersistUpdatedChunkMeshesInPlace(rebuiltChunks);
                    rebuiltChunkCount = rebuiltChunks.Count;
                }

                EditorUtility.DisplayProgressBar("Membangun Bioma Goblin HD",
                    "Memasang 3 Kolam Rawa Goblin & seluruh danau alami...", 0.36f);
                Material lakeWaterMat  = SmoothMinecraftWorldSetupTool.GetOrCreateWaterMaterial();
                Material oceanWaterMat = SmoothMinecraftWorldSetupTool.GetOrCreateOceanWaterMaterial();
                GameObject lakesRoot   = SmoothMinecraftWorldGenerator.BuildNaturalLakesVisuals(lakeWaterMat, oceanWaterMat);
                SmoothMinecraftWorldSetupTool.PersistWaterMeshesToAsset(lakesRoot);

                EditorUtility.DisplayProgressBar("Membangun Bioma Goblin HD",
                    "Membersihkan flora lama di wilayah Bioma Goblin...", 0.52f);
                int cleaned = ClearOldFloraInGoblinBiome();

                EditorUtility.DisplayProgressBar("Membangun Bioma Goblin HD",
                    "Membangun Benteng Raja Goblin, Menara Pengawas, Gubuk, Kuali Racun, & Pasukan Goblin HD...", 0.70f);
                EldaraGoblinBiomeBuilder.ResetCaches();
                var goblinMats = EldaraGoblinBiomeBuilder.CreateOrLoadMaterials();
                EldaraGoblinBiomeBuilder.BuildGoblinStronghold(goblinMats);

                EditorUtility.DisplayProgressBar("Membangun Bioma Goblin HD",
                    "Menanam ratusan Pohon Rawa Purba, Jamur Bercahaya, & Kristal Racun...", 0.84f);
                var floraRoot = GameObject.Find(BiomeFloraRootName) ?? new GameObject(BiomeFloraRootName);
                EldaraGoblinBiomeBuilder.PopulateDedicatedGoblinSwampForestPass(floraRoot.transform, goblinMats);

                var crd = Object.FindFirstObjectByType<ChunkRenderDistance>();
                if (crd != null)
                {
                    crd.PruneNullZones();
                    EditorUtility.SetDirty(crd);
                }

                EditorUtility.DisplayProgressBar("Membangun Bioma Goblin HD", "Menyimpan aset & SampleScene...", 0.94f);
                Physics.SyncTransforms();
                AssetDatabase.SaveAssets();
                if (saveScene)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }

                SceneView.RepaintAll();
                Debug.Log($"<color=#45FF8A>✓ Bioma &amp; Benteng Rawa Goblin HD selesai dibangun! ({rebuiltChunkCount} chunk terrain diperbarui, {cleaned} flora lama diganti, Benteng Raja Goblin di (-360, -660) + Pohon Rawa + Jamur Bercahaya + Pasukan Goblin HD terpasang!)</color>");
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

            bool hasMain = AssetDatabase.LoadMainAssetAtPath(ChunksMeshP) != null;
            for (int i = 0; i < rebuiltChunks.Count; i++)
            {
                var item = rebuiltChunks[i];
                if (item.mesh == null || item.chunkGo == null) continue;

                Mesh finalAssetMesh;
                if (existingByName.TryGetValue(item.meshName, out Mesh existingMesh) && existingMesh != null)
                {
                    EditorUtility.CopySerialized(item.mesh, existingMesh);
                    existingMesh.name = item.meshName;
                    EditorUtility.SetDirty(existingMesh);
                    Object.DestroyImmediate(item.mesh);
                    finalAssetMesh = existingMesh;
                }
                else
                {
                    item.mesh.name = item.meshName;
                    if (!hasMain) { AssetDatabase.CreateAsset(item.mesh, ChunksMeshP); hasMain = true; }
                    else AssetDatabase.AddObjectToAsset(item.mesh, ChunksMeshP);
                    existingByName[item.meshName] = item.mesh;
                    finalAssetMesh = item.mesh;
                }

                var mf = item.chunkGo.GetComponent<MeshFilter>();
                if (mf != null) mf.sharedMesh = finalAssetMesh;
                var mc = item.chunkGo.GetComponent<MeshCollider>();
                if (mc != null)
                {
                    mc.sharedMesh = null;
                    mc.sharedMesh = finalAssetMesh;
                    mc.enabled = true;
                }
                EditorUtility.SetDirty(item.chunkGo);
            }
        }

        private static int ClearOldFloraInGoblinBiome()
        {
            int removed = 0;
            var toDestroy = new List<GameObject>();

            var floraRoot = GameObject.Find(BiomeFloraRootName);
            if (floraRoot != null)
            {
                for (int c = 0; c < floraRoot.transform.childCount; c++)
                {
                    var chunk = floraRoot.transform.GetChild(c);
                    for (int i = 0; i < chunk.childCount; i++)
                    {
                        var child = chunk.GetChild(i);
                        if (child == null) continue;
                        Vector3 p = child.position;
                        bool inGoblin = SmoothMinecraftWorldGenerator.ClassifyBiome(p.x, p.z) == SmoothMinecraftWorldGenerator.BiomeKind.GoblinBiome;
                        bool isGoblinProp = child.name.StartsWith("Goblin_");
                        if (inGoblin || isGoblinProp)
                            toDestroy.Add(child.gameObject);
                    }
                }
            }

            for (int i = 0; i < toDestroy.Count; i++)
            {
                if (toDestroy[i] != null)
                {
                    Object.DestroyImmediate(toDestroy[i]);
                    removed++;
                }
            }
            return removed;
        }
    }
}
#endif

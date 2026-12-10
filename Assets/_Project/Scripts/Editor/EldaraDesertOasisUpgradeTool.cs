#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Pembaruan Otomatis Bioma Padang Pasir Luas, 5 Danau Oasis + Pohon Kurma Gurun, Kaktus &amp; Dead Bush Padat, serta Kawanan Unta:
    /// 1. Memperbarui chunk terrain sisi Selatan/Tenggara/Timur (cx 5..11, cz 0..6) in-place &amp; me-refresh MeshCollider.
    /// 2. Memasang ulang --- MINECRAFT NATURAL LAKES --- dengan 5 Danau Oasis Gurun berair yang bisa direnangi.
    /// 3. Membersihkan flora gurun lama &amp; pohon Pale Garden/Wilderness yang kini masuk area perluasan Desert.
    /// 4. Menanam ratusan Kaktus Saguaro, ratusan Dead Bush, &amp; Pohon Kurma Gurun di sekitar 5 Danau Oasis.
    /// 5. Memunculkan kawanan Unta Gurun 3D HD di padang pasir &amp; sekitar oasis.
    /// </summary>
    public static class EldaraDesertOasisUpgradeTool
    {
        private const string PrefKey            = "Eldara_DesertOasisCamel_V2";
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

            bool hasFixedOasis = false;
            var oasisInner = GameObject.Find("Oasis_Desert_Inner");
            if (oasisInner != null && oasisInner.transform.position.y > 5f)
                hasFixedOasis = GameObject.Find("Oasis_Desert_West") != null && GameObject.Find("Oasis_Desert_South") != null;
            if (hasFixedOasis && EditorPrefs.GetBool(PrefKey, false)) return;

            triedThisSession = true;
            UpgradeDesertInActiveScene(saveScene: true);
        }

        [MenuItem("Eldara/Dunia/Perluas Padang Pasir, Oasis & Unta", priority = 22)]
        public static void UpgradeDesertMenu()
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

            UpgradeDesertInActiveScene(saveScene: true);
        }

        public static void UpgradeDesertInActiveScene(bool saveScene)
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
                    EditorUtility.DisplayProgressBar("Memperluas Bioma Padang Pasir",
                        "Memperbarui terrain, gumuk pasir, & 5 cekungan Danau Oasis (cx 5..11, cz 0..6)...", 0.16f);
                    Material terrainMat = SmoothMinecraftWorldSetupTool.GetOrCreateSmoothTerrainMaterial();
                    var rebuiltChunks = SmoothMinecraftWorldGenerator.RebuildTerrainChunksRange(
                        terrainRoot, terrainMat, minCx: 5, maxCx: 11, minCz: 0, maxCz: 6);
                    PersistUpdatedChunkMeshesInPlace(rebuiltChunks);
                    rebuiltChunkCount = rebuiltChunks.Count;
                }

                EditorUtility.DisplayProgressBar("Memperluas Bioma Padang Pasir",
                    "Memasang air 5 Danau Oasis Gurun, ikan, teratai, & Samudra...", 0.36f);
                Material lakeWaterMat  = SmoothMinecraftWorldSetupTool.GetOrCreateWaterMaterial();
                Material oceanWaterMat = SmoothMinecraftWorldSetupTool.GetOrCreateOceanWaterMaterial();
                GameObject lakesRoot   = SmoothMinecraftWorldGenerator.BuildNaturalLakesVisuals(lakeWaterMat, oceanWaterMat);
                SmoothMinecraftWorldSetupTool.PersistWaterMeshesToAsset(lakesRoot);

                EditorUtility.DisplayProgressBar("Memperluas Bioma Padang Pasir",
                    "Membersihkan flora gurun lama & pohon yang masuk wilayah perluasan Desert...", 0.54f);
                int cleaned = ClearOldFloraInExpandedDesert();

                EditorUtility.DisplayProgressBar("Memperluas Bioma Padang Pasir",
                    "Menanam ratusan Kaktus Saguaro, Dead Bush, & Pohon Kurma di sekitar 5 Danau Oasis...", 0.72f);
                SmoothBiomePropsBuilder.ResetMeshCaches();
                var biomeMats   = SmoothBiomePropsBuilder.CreateOrLoadMaterials();
                var sandRockMat = SmoothMinecraftWorldSetupTool.GetOrCreateSandRockMaterial();
                var floraRoot   = GameObject.Find(BiomeFloraRootName) ?? new GameObject(BiomeFloraRootName);
                SmoothMinecraftWorldSetupTool.PopulateDedicatedDesertAndOasisPass(floraRoot.transform, biomeMats, sandRockMat);

                EditorUtility.DisplayProgressBar("Memperluas Bioma Padang Pasir",
                    "Memunculkan ulang kawanan Unta Gurun HD di permukaan pasir & Oasis baru...", 0.86f);
                Physics.SyncTransforms();
                RespawnDesertCamelsOnUpdatedTerrain();

                var crd = Object.FindFirstObjectByType<ChunkRenderDistance>();
                if (crd != null)
                {
                    crd.PruneNullZones();
                    EditorUtility.SetDirty(crd);
                }

                EditorUtility.DisplayProgressBar("Memperluas Bioma Padang Pasir", "Menyimpan aset & SampleScene...", 0.94f);
                Physics.SyncTransforms();
                AssetDatabase.SaveAssets();
                if (saveScene)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }

                SceneView.RepaintAll();
                Debug.Log($"<color=#FFD260>✓ Bioma Padang Pasir &amp; 5 Danau Oasis Landai selesai diperbarui! ({rebuiltChunkCount} chunk terrain diperbarui, {cleaned} flora lama diganti, Pohon Kurma tepat di bibir air Oasis + ratusan Kaktus &amp; Dead Bush + kawanan Unta!)</color>");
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
                    if (!hasMain)
                    {
                        AssetDatabase.CreateAsset(item.mesh, ChunksMeshP);
                        hasMain = true;
                    }
                    else
                    {
                        AssetDatabase.AddObjectToAsset(item.mesh, ChunksMeshP);
                    }
                    existingByName[item.meshName] = item.mesh;
                    finalAssetMesh = item.mesh;
                }

                var mf = item.chunkGo.GetComponent<MeshFilter>();
                if (mf != null) mf.sharedMesh = finalAssetMesh;
                var mc = item.chunkGo.GetComponent<MeshCollider>();
                if (mc != null)
                {
                    // Paksa PhysX memasak ulang MeshCollider agar tidak memakai geometri lama!
                    mc.sharedMesh = null;
                    mc.sharedMesh = finalAssetMesh;
                    mc.enabled = true;
                }
                EditorUtility.SetDirty(item.chunkGo);
            }
        }

        private static int ClearOldFloraInExpandedDesert()
        {
            int removed = 0;
            var toDestroy = new List<GameObject>();

            // 1. Bersihkan flora lama di --- MINECRAFT BIOME FLORA --- yang berada di Bioma Desert atau di dalam 5 Oasis baru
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
                        if (SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(p.x, p.z)) continue;

                        bool inDesert = SmoothMinecraftWorldGenerator.ClassifyBiome(p.x, p.z) == SmoothMinecraftWorldGenerator.BiomeKind.Desert;
                        bool inNewOasis = IsInsideOrNearDesertOasis(p.x, p.z, 18f);
                        string n = child.name;
                        bool isDesertProp = n.Contains("DesertCactus") || n.Contains("DesertScrub") || n.Contains("Desert_DatePalm");

                        if (inDesert || inNewOasis || isDesertProp)
                        {
                            toDestroy.Add(child.gameObject);
                        }
                    }
                }
            }

            // 2. Bersihkan pohon/semak wilderness lama di luar perimeter desa (> 110m) yang kini masuk perluasan Desert
            string[] legacyTreeRoots = { "--- WILDERNESS ---", "--- VILLAGE SURROUNDING FOREST ---" };
            for (int r = 0; r < legacyTreeRoots.Length; r++)
            {
                var rootGo = GameObject.Find(legacyTreeRoots[r]);
                if (rootGo == null) continue;
                var allTr = rootGo.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < allTr.Length; i++)
                {
                    var tr = allTr[i];
                    if (tr == null || tr == rootGo.transform) continue;
                    string n = tr.name;
                    if (!(n.StartsWith("Realistic_") || n.Contains("_Tree") || n.Contains("Shrub") || n.Contains("Bush")))
                        continue;

                    Vector3 p = tr.position;
                    if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) <= 110f) continue;
                    if (SmoothMinecraftWorldGenerator.ClassifyBiome(p.x, p.z) == SmoothMinecraftWorldGenerator.BiomeKind.Desert)
                    {
                        toDestroy.Add(tr.gameObject);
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

        private static void RespawnDesertCamelsOnUpdatedTerrain()
        {
            // Hapus grup Unta lama agar posisi Y seluruh Unta mengikuti tinggi pantai Oasis baru secara akurat
            var livestockRoot = GameObject.Find(EldaraLivestockSpawner.RootObjectName);
            if (livestockRoot != null)
            {
                var outer = livestockRoot.transform.Find("OuterBiomes_WildHerds");
                if (outer != null)
                {
                    for (int i = outer.childCount - 1; i >= 0; i--)
                    {
                        var ch = outer.GetChild(i);
                        if (ch != null && ch.name.StartsWith("Desert_Unta_"))
                            Object.DestroyImmediate(ch.gameObject);
                    }
                }
            }
            EldaraLivestockSpawner.EnsureDesertCamelsInScene();
        }

        private static bool IsInsideOrNearDesertOasis(float x, float z, float extraR)
        {
            var p = new Vector2(x, z);
            var lakes = SmoothMinecraftWorldGenerator.NaturalLakes;
            for (int i = 0; i < lakes.Length; i++)
            {
                if (!lakes[i].name.Contains("Oasis")) continue;
                float r = lakes[i].radius + extraR;
                if ((p - lakes[i].centerXZ).sqrMagnitude <= r * r)
                    return true;
            }
            return false;
        }
    }
}
#endif

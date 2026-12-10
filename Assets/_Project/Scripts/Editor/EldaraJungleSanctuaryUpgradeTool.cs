#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Pembaruan lengkap Bioma Jungle Luas (Expanded Jungle Rainforest + Isi Portal Jungle):
    /// 1. Memperluas wilayah Bioma Jungle di Timur Laut &amp; Timur Tengah (X: 22..900, Z: -28..900) beserta warna lumut tropis
    ///    dan lembah Kuil Rimba (200..500) dengan membangun ulang hanya chunk timur/timur laut (cx 5..11, cz 4..11).
    /// 2. Memasang seluruh isi Portal Jungle yang diperlebat di jantung Rimba (350, 0, 350): Kuil Bertingkat 3 lapis + Relik Kuno,
    ///    Jalan Batu Kuno + Gapura, Kolam Teratai, 43 Pohon Raksasa + 105 Pohon Menengah, 135 Semak Rimba, 20 GlowPlant,
    ///    3 Herbal Rimba, NPC Penjelajah Rimba, &amp; 3 Elite Jungle Guardian — tanpa portal &amp; tanpa dinding batas.
    /// 3. Mengisi SELURUH hamparan luas Bioma Jungle di sekitarnya dengan ratusan Pohon Rimba asli yang sudah ada
    ///    (Giant &amp; Mid JungleTree berakar banir dari Mesh_JungleSanctuaryShared.asset), Semak Rimba, Bambu, Pakis, &amp; Batu Lumut
    ///    — 100% mesh berbagi, GPU-instanced, &amp; chunk 25m bebas bloat!
    /// </summary>
    public static class EldaraJungleSanctuaryUpgradeTool
    {
        private const string PrefKey            = "Eldara_JungleExpanded_V5";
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

            // Pasang ulang otomatis hanya jika --- JUNGLE BIOME --- hilang dari SampleScene
            bool hasSanctuary = GameObject.Find("--- JUNGLE BIOME ---") != null;
            if (hasSanctuary && EditorPrefs.GetBool(PrefKey, false)) return;

            triedThisSession = true;
            InstallJungleSanctuaryInActiveScene(saveScene: true, rebuildTerrainAndOuterForest: true);
        }

        [MenuItem("Eldara/Dunia/Perluas & Perbanyak Hutan Bioma Jungle", priority = 21)]
        public static void InstallJungleSanctuaryMenu()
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

            InstallJungleSanctuaryInActiveScene(saveScene: true, rebuildTerrainAndOuterForest: true);
        }

        public static void InstallJungleSanctuaryInActiveScene(bool saveScene, bool rebuildTerrainAndOuterForest = true)
        {
            if (isRunning) return;
            isRunning = true;
            // Set flag di awal agar tidak pernah berulang / loop saat domain reload
            EditorPrefs.SetBool(PrefKey, true);

            try
            {
                var scene = SceneManager.GetActiveScene();
                if (!scene.IsValid() || !scene.isLoaded || !scene.name.Contains("SampleScene"))
                    return;

                int rebuiltChunkCount = 0;
                if (rebuildTerrainAndOuterForest)
                {
                    var terrainRoot = GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName);
                    if (terrainRoot != null)
                    {
                        EditorUtility.DisplayProgressBar("Memperluas Bioma Jungle", "Memperbarui terrain & warna hijau tropis area perluasan Bioma Jungle (64 chunk)...", 0.16f);
                        Material terrainMat = SmoothMinecraftWorldSetupTool.GetOrCreateSmoothTerrainMaterial();
                        var rebuiltChunks = SmoothMinecraftWorldGenerator.RebuildTerrainChunksRange(
                            terrainRoot, terrainMat, minCx: 4, maxCx: 11, minCz: 4, maxCz: 11);
                        PersistUpdatedChunkMeshesInPlace(rebuiltChunks);
                        rebuiltChunkCount = rebuiltChunks.Count;
                    }
                }

                EditorUtility.DisplayProgressBar("Memperluas Bioma Jungle",
                    rebuildTerrainAndOuterForest
                        ? "Membersihkan flora lama di seluruh wilayah perluasan Bioma Jungle..."
                        : "Membersihkan tabrakan pohon di area Kuil Rimba (350, 350)...", 0.34f);
                int clearedOverlap = ClearOverlappingBiomeFloraInJungle(clearEntireExpandedJungle: rebuildTerrainAndOuterForest);

                EditorUtility.DisplayProgressBar("Memperluas Bioma Jungle", "Membangun Kuil Rimba, Kolam Teratai, 148 Pohon Rimba Inti, GlowPlant, NPC, & Guardian...", 0.56f);
                SceneSetupTool.BuildOpenWorldJungleSanctuary();

                if (rebuildTerrainAndOuterForest)
                {
                    EditorUtility.DisplayProgressBar("Memperluas Bioma Jungle", "Menanam ratusan Pohon Rimba asli (Giant & Mid JungleTree), Semak Rimba, & Bambu di seluruh Bioma Jungle luas...", 0.78f);
                    SmoothBiomePropsBuilder.ResetMeshCaches();
                    var biomeMats    = SmoothBiomePropsBuilder.CreateOrLoadMaterials();
                    var mossyRockMat = SmoothMinecraftWorldSetupTool.GetOrCreateMossyRockMaterial();
                    var floraRoot    = GameObject.Find(BiomeFloraRootName) ?? new GameObject(BiomeFloraRootName);
                    SmoothMinecraftWorldSetupTool.PopulateDedicatedJungleRainforestPass(floraRoot.transform, biomeMats, mossyRockMat);
                }

                var crd = Object.FindFirstObjectByType<ChunkRenderDistance>();
                if (crd != null)
                {
                    crd.PruneNullZones();
                    EditorUtility.SetDirty(crd);
                }

                EditorUtility.DisplayProgressBar("Memperluas Bioma Jungle", "Menyimpan aset & SampleScene...", 0.92f);
                Physics.SyncTransforms();
                AssetDatabase.SaveAssets();
                if (saveScene)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }

                SceneView.RepaintAll();
                Debug.Log($"<color=#33FF88>✓ Bioma Jungle berhasil diperluas &amp; diperlebat memakai Pohon Rimba asli! ({rebuiltChunkCount} chunk terrain diperbarui, {clearedOverlap} flora lama diganti, ratusan Pohon Rimba raksasa + Kuil &amp; isi Portal Jungle terpasang!)</color>");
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
                        if (mc != null)
                        {
                            // Reset dulu agar PhysX selalu meng-cook ulang MeshCollider tanah untuk bercocok tanam!
                            mc.sharedMesh = null;
                            mc.sharedMesh = finalAssetMesh;
                            mc.enabled = true;
                        }
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        private static int ClearOverlappingBiomeFloraInJungle(bool clearEntireExpandedJungle)
        {
            var toDestroy = new List<GameObject>(1024);

            var floraRoot = GameObject.Find(BiomeFloraRootName);
            if (floraRoot != null)
            {
                void ScanFlora(Transform parent)
                {
                    for (int i = 0; i < parent.childCount; i++)
                    {
                        var ch = parent.GetChild(i);
                        if (ch == null) continue;
                        if (ch.name.StartsWith("Chunk_"))
                        {
                            ScanFlora(ch);
                            continue;
                        }

                        Vector3 p = ch.position;
                        bool inSanctuaryCore = p.x >= 206f && p.x <= 494f && p.z >= 206f && p.z <= 494f;
                        bool inExpandedJungle = clearEntireExpandedJungle
                            && !SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(p.x, p.z)
                            && SmoothMinecraftWorldGenerator.ClassifyBiome(p.x, p.z) == SmoothMinecraftWorldGenerator.BiomeKind.Jungle;

                        if (inSanctuaryCore || inExpandedJungle)
                        {
                            toDestroy.Add(ch.gameObject);
                        }
                    }
                }
                ScanFlora(floraRoot.transform);
            }

            // Bersihkan juga pohon Oak/Pine/Birch lama di dalam --- WILDERNESS --- / --- VILLAGE SURROUNDING FOREST ---
            // yang masuk ke dalam area perluasan Bioma Jungle (di luar ring desa > 110m) agar Jungle murni berisi Pohon Rimba!
            if (clearEntireExpandedJungle)
            {
                string[] outerForests = { "--- WILDERNESS ---", "--- VILLAGE SURROUNDING FOREST ---" };
                for (int r = 0; r < outerForests.Length; r++)
                {
                    var fRoot = GameObject.Find(outerForests[r]);
                    if (fRoot == null) continue;
                    void ScanOuter(Transform parent)
                    {
                        for (int i = 0; i < parent.childCount; i++)
                        {
                            var ch = parent.GetChild(i);
                            if (ch == null) continue;
                            if (ch.name.StartsWith("Chunk_"))
                            {
                                ScanOuter(ch);
                                continue;
                            }
                            string n = ch.name;
                            if (!n.StartsWith("Realistic_") || n.StartsWith("Realistic_Forest_Bush")) continue;
                            Vector3 p = ch.position;
                            if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) <= 110f) continue;
                            if (SmoothMinecraftWorldGenerator.ClassifyBiome(p.x, p.z) == SmoothMinecraftWorldGenerator.BiomeKind.Jungle)
                            {
                                toDestroy.Add(ch.gameObject);
                            }
                        }
                    }
                    ScanOuter(fRoot.transform);
                }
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

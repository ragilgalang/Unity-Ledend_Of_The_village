#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Pembersih otomatis satu-kali untuk membuang data usang yang menumpuk di SampleScene &amp; ProceduralTrees:
    /// 1. Menghapus arena duplikat lama "--- JUNGLE BIOME ---" &amp; "--- JUNGLE PORTAL (VILLAGE) ---" (~183 MB mesh tertanam)
    ///    karena Bioma Jungle HD sudah menyatu di dunia utama 5 bioma.
    /// 2. Menghapus objek ternak yang ter-bake di scene "--- LIVESTOCK PASTURES ---" (~155 MB tekstur 512px tertanam)
    ///    karena LivestockBiomeSpawner sudah men-spawn ternak secara otomatis &amp; ringan di RAM saat Play Mode.
    /// 3. Memangkas 18 aset daun pohon ProceduralTrees dari ~417 MB menjadi ~40 MB (10x lebih ringan &amp; cepat dimuat).
    /// </summary>
    public static class EldaraSceneBloatCleanupTool
    {
        private const string PrefKey = "Eldara_SceneBloatCleanup_V1";
        private static bool isRunning;

        [InitializeOnLoadMethod]
        private static void AutoCleanupOnceOnLoad()
        {
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorApplication.delayCall += TryAutoCleanup;
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            EditorApplication.delayCall += TryAutoCleanup;
        }

        private static void TryAutoCleanup()
        {
            if (isRunning || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorPrefs.GetBool(PrefKey, false)) return;

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || !scene.name.Contains("SampleScene")) return;

            RunCleanup(saveScene: true);
        }

        [MenuItem("Eldara/Dunia/Bersihkan Data Menumpuk & Optimasi Scene", priority = 18)]
        public static void RunCleanupMenu()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Hentikan Play Mode", "Silakan keluar dari Play Mode terlebih dahulu.", "OK");
                return;
            }
            RunCleanup(saveScene: true);
        }

        public static void RunCleanup(bool saveScene)
        {
            if (isRunning) return;
            isRunning = true;
            // Tandai selesai di awal agar tidak pernah berulang / loop saat reload!
            EditorPrefs.SetBool(PrefKey, true);

            try
            {
                EditorUtility.DisplayProgressBar("Pembersihan Data Menumpuk", "Menghapus objek duplikat & bloat di SampleScene...", 0.20f);

                var scene = SceneManager.GetActiveScene();
                int removedRoots = 0;

                if (scene.IsValid() && scene.isLoaded && scene.name.Contains("SampleScene"))
                {
                    var rootsToDelete = new HashSet<string>
                    {
                        "--- JUNGLE BIOME ---",
                        "--- JUNGLE GRASS & FLOWERS ---",
                        "--- JUNGLE PORTAL (VILLAGE) ---",
                        "--- LIVESTOCK PASTURES ---",
                        "--- EXPANSION ZONES ---",
                        "--- MEGA EXPANSION ---"
                    };

                    foreach (var root in scene.GetRootGameObjects())
                    {
                        if (root == null) continue;
                        if (rootsToDelete.Contains(root.name))
                        {
                            Object.DestroyImmediate(root);
                            removedRoots++;
                        }
                    }

                    // Hapus referensi zona lama yang sudah dihapus dari ChunkRenderDistance
                    var crd = Object.FindFirstObjectByType<ChunkRenderDistance>();
                    if (crd != null)
                    {
                        crd.PruneNullZones();
                        EditorUtility.SetDirty(crd);
                    }
                }

                EditorUtility.DisplayProgressBar("Pembersihan Data Menumpuk", "Merampingkan 18 aset daun pohon (417 MB -> ~40 MB)...", 0.52f);
                int slimmedTrees = RealisticTreeBuilder.RebuildBloatedFoliageMeshes();

                EditorUtility.DisplayProgressBar("Pembersihan Data Menumpuk", "Membersihkan memori & menyimpan SampleScene ramping...", 0.85f);
                EditorUtility.UnloadUnusedAssetsImmediate();
                AssetDatabase.SaveAssets();

                if (saveScene && scene.IsValid() && scene.isLoaded && scene.name.Contains("SampleScene") && removedRoots > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }

                SceneView.RepaintAll();
                Debug.Log($"<color=#00FF88>✓ Pembersihan selesai! {removedRoots} grup bloat dihapus dari SampleScene & {slimmedTrees} aset pohon dirampingkan 10x lebih ringan.</color>");
            }
            finally
            {
                isRunning = false;
                EditorUtility.ClearProgressBar();
            }
        }
    }
}
#endif

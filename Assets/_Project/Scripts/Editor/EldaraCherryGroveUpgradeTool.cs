#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Pembaruan cepat khusus Bioma Cherry Grove (tanpa rebuild seluruh dunia!):
    /// 1. Membangun ulang 3 varian mesh Pohon Sakura (kanopi lebar-melandai + palet 6-nada sakura HD)
    /// 2. Membuat aset instanced HD Karpet Bunga Pink Petals 5-kelopak, Rumput Musim Semi, &amp; Semak Sakura
    /// 3. Mengganti flora Cherry lama di "--- MINECRAFT BIOME FLORA ---" dengan versi ultra-rimbun &amp; realistis
    ///    sementara bioma lain (Pale Garden, Desert, Ocean, Jungle, Desa) tetap 100% utuh!
    /// </summary>
    public static class EldaraCherryGroveUpgradeTool
    {
        private const string PrefKey = "Eldara_CherryGrove_UltraHD_Lush_V1";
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

            UpgradeCherryGroveInActiveScene(saveScene: true);
        }

        [MenuItem("Eldara/Dunia/Perindah Bioma Cherry Grove (HD & Rimbun)", priority = 19)]
        public static void UpgradeCherryGroveMenu()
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

            UpgradeCherryGroveInActiveScene(saveScene: true);
        }

        public static void UpgradeCherryGroveInActiveScene(bool saveScene)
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

                EditorUtility.DisplayProgressBar("Memperindah Bioma Cherry Grove HD", "Merakit ulang 3 varian Pohon Sakura berkanopi lebar...", 0.18f);
                RealisticTreeBuilder.ForceRebuildTreeTypeMeshes(RealisticTreeBuilder.TreeType.Cherry);

                EditorUtility.DisplayProgressBar("Memperindah Bioma Cherry Grove HD", "Menyiapkan material & mesh Pink Petals + Rumput Musim Semi HD...", 0.36f);
                SmoothBiomePropsBuilder.ResetMeshCaches();
                var biomeMats = SmoothBiomePropsBuilder.CreateOrLoadMaterials();

                var floraRoot = GameObject.Find(BiomeFloraRootName);
                if (floraRoot == null)
                    floraRoot = new GameObject(BiomeFloraRootName);

                EditorUtility.DisplayProgressBar("Memperindah Bioma Cherry Grove HD", "Membersihkan flora Cherry Grove lama yang jarang...", 0.50f);
                int removedOld = RemoveOldCherryFlora(floraRoot.transform);

                EditorUtility.DisplayProgressBar("Memperindah Bioma Cherry Grove HD", "Menanam ratusan Pohon Sakura, ribuan Rumput & Karpet Bunga Pink HD...", 0.72f);
                SmoothMinecraftWorldSetupTool.PopulateDedicatedCherryGroveLushPass(floraRoot.transform, biomeMats);

                // Segarkan material terrain Cherry Grove (shader baru dengan kelopak sakura organik 2-lapis)
                var crd = Object.FindFirstObjectByType<ChunkRenderDistance>();
                if (crd != null)
                {
                    crd.PruneNullZones();
                    EditorUtility.SetDirty(crd);
                }

                EditorUtility.DisplayProgressBar("Memperindah Bioma Cherry Grove HD", "Menyimpan aset & SampleScene...", 0.92f);
                AssetDatabase.SaveAssets();
                if (saveScene)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }

                SceneView.RepaintAll();
                Debug.Log($"<color=#FF88C2>✓ Bioma Cherry Grove HD selesai diperindah! ({removedOld} objek Cherry lama diganti hutan Sakura rimbun, karpet Pink Petals 3D, rumput musim semi, & semak sakura!)</color>");
            }
            finally
            {
                isRunning = false;
                EditorUtility.ClearProgressBar();
            }
        }

        private static int RemoveOldCherryFlora(Transform floraRoot)
        {
            var toDestroy = new List<GameObject>(512);
            void CollectFrom(Transform parent)
            {
                for (int i = 0; i < parent.childCount; i++)
                {
                    var ch = parent.GetChild(i);
                    if (ch == null) continue;
                    if (ch.name.StartsWith("Chunk_"))
                    {
                        CollectFrom(ch);
                        continue;
                    }

                    string nm = ch.name;
                    bool isCherryNamed = nm == "Cherry_Blossom_Tree"
                                      || nm == "CherryPinkPetals_HD"
                                      || nm == "CherrySpringGrass_HD"
                                      || nm == "CherryFloweringShrub_HD";

                    if (isCherryNamed)
                    {
                        toDestroy.Add(ch.gameObject);
                        continue;
                    }

                    // Bersihkan juga bunga/rumput/semak lama di dalam wilayah Cherry Grove agar diganti versi HD serasi
                    Vector3 p = ch.position;
                    if (SmoothMinecraftWorldGenerator.ClassifyBiome(p.x, p.z) == SmoothMinecraftWorldGenerator.BiomeKind.CherryGrove)
                    {
                        if (nm.Contains("Flower") || nm.Contains("Grass") || nm.Contains("Bush") || nm.Contains("Shrub"))
                        {
                            toDestroy.Add(ch.gameObject);
                        }
                    }
                }
            }

            CollectFrom(floraRoot);
            for (int i = 0; i < toDestroy.Count; i++)
            {
                if (toDestroy[i] != null) Object.DestroyImmediate(toDestroy[i]);
            }
            return toDestroy.Count;
        }
    }
}
#endif

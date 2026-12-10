#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Pemasang Tumbuhan Semangka liar (`JungleWatermelonPlant`) di seluruh Bioma Jungle pada `SampleScene`:
    /// - Berjalan otomatis 1x saat SampleScene dibuka jika belum ada sulur semangka liar di scene,
    ///   dan juga tersedia melalui menu `Eldara/Dunia/Tambahkan Tumbuhan Semangka Bioma Jungle`.
    /// - Setiap tumbuhan semangka otomatis tumbuh ulang (respawn) setelah buahnya dipanen!
    /// </summary>
    public static class EldaraJungleWatermelonUpgradeTool
    {
        private const string PrefKey = "Eldara_JungleWatermelon_V5_HD";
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

            bool hasEnoughMelons = Object.FindObjectsByType<JungleWatermelonPlant>(FindObjectsSortMode.None).Length >= 220;
            bool hasOldBuildings = GameObject.Find("Jungle_Temple") != null
                                || GameObject.Find("Jungle_Sanctuary_Arch") != null
                                || GameObject.Find("Jungle_Ancient_Path") != null;
            if (hasEnoughMelons && !hasOldBuildings && EditorPrefs.GetBool(PrefKey, false)) return;

            triedThisSession = true;
            InstallWatermelonsInActiveScene(saveScene: true);
        }

        [MenuItem("Eldara/Dunia/Tambahkan Tumbuhan Semangka Bioma Jungle", priority = 22)]
        public static void InstallWatermelonsMenu()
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

            InstallWatermelonsInActiveScene(saveScene: true);
        }

        public static void InstallWatermelonsInActiveScene(bool saveScene)
        {
            if (isRunning) return;
            isRunning = true;
            EditorPrefs.SetBool(PrefKey, true);

            try
            {
                var scene = SceneManager.GetActiveScene();
                if (!scene.IsValid() || !scene.isLoaded || !scene.name.Contains("SampleScene")) return;

                int removedBuildings = JungleWatermelonPlant.RemoveJungleBuildingsInScene(immediate: true);

                var jungleRoot = GameObject.Find("--- JUNGLE BIOME ---");
                Transform parentHolder = null;
                if (jungleRoot != null)
                {
                    var old = jungleRoot.transform.Find("Jungle_WildWatermelons");
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                    var holder = new GameObject("Jungle_WildWatermelons");
                    holder.transform.SetParent(jungleRoot.transform, false);
                    parentHolder = holder.transform;
                }
                else
                {
                    var old = GameObject.Find("Jungle_WildWatermelons");
                    if (old != null) Object.DestroyImmediate(old);
                    parentHolder = new GameObject("Jungle_WildWatermelons").transform;
                }

                int placed = JungleWatermelonPlant.PopulateWildJungleWatermelons(parentHolder);
                Physics.SyncTransforms();

                if (saveScene)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }

                SceneView.RepaintAll();
                Debug.Log($"<color=#4CFF88>✓ Bioma Jungle dibersihkan ({removedBuildings} bangunan kuil/gapura/jalan dihapus) & ditambahkan {placed} rumpun Tumbuhan Semangka 3D (respawn otomatis)!</color>");
            }
            finally
            {
                isRunning = false;
            }
        }
    }
}
#endif

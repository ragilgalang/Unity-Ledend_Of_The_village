#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.IO;

namespace Eldara.EditorTools
{
    [InitializeOnLoad]
    public static class MainMenuSceneTool
    {
        public const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
        public const string GameScenePath     = "Assets/Scenes/SampleScene.unity";

        static MainMenuSceneTool()
        {
            EditorApplication.delayCall += EnsurePlayModeStartsAtMainMenu;
        }

        public static void EnsurePlayModeStartsAtMainMenu()
        {
            if (!File.Exists(MainMenuScenePath) && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                RebuildMainMenuScene();
            }

            EnsureBuildSettingsConfigured();

            var mainMenuAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuScenePath);
            if (mainMenuAsset != null)
            {
                EditorSceneManager.playModeStartScene = mainMenuAsset;
            }
        }

        [MenuItem("Eldara/Main Menu/Buka Scene Main Menu", priority = 10)]
        [MenuItem("Tools/Main Menu/Open Main Menu Scene", priority = 10)]
        public static void OpenMainMenuScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Peringatan", "Hentikan Play Mode terlebih dahulu sebelum berpindah scene.", "OK");
                return;
            }

            if (!File.Exists(MainMenuScenePath))
            {
                RebuildMainMenuScene();
            }
            else
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    EditorSceneManager.OpenScene(MainMenuScenePath);
                    EnsureBuildSettingsConfigured();
                    Debug.Log("<color=green>[Eldara] Scene MainMenu berhasil dibuka. Tekan Play untuk mencoba!</color>");
                }
            }
        }

        [MenuItem("Eldara/Main Menu/Rebuild Bersihkan Scene Main Menu", priority = 11)]
        [MenuItem("Tools/Main Menu/Rebuild Clean Main Menu Scene", priority = 11)]
        public static void RebuildMainMenuSceneMenu()
        {
            RebuildMainMenuScene();
        }

        [MenuItem("Eldara/Main Menu/Set Play Mode: Mulai dari Main Menu", priority = 12)]
        public static void SetPlayModeMainMenu()
        {
            var mainMenuAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuScenePath);
            EditorSceneManager.playModeStartScene = mainMenuAsset;
            Debug.Log("[Eldara] Play mode diatur untuk selalu mulai dari Main Menu.");
        }

        [MenuItem("Eldara/Main Menu/Set Play Mode: Mulai dari Scene Aktif (Langsung Main)", priority = 13)]
        public static void SetPlayModeCurrentScene()
        {
            EditorSceneManager.playModeStartScene = null;
            Debug.Log("[Eldara] Play mode diatur untuk langsung memainkan scene yang sedang aktif/terbuka.");
        }

        public static void OpenGameScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Peringatan", "Hentikan Play Mode terlebih dahulu sebelum berpindah scene.", "OK");
                return;
            }

            if (File.Exists(GameScenePath))
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    EditorSceneManager.OpenScene(GameScenePath);
                    Debug.Log("<color=cyan>[Eldara] Kembali ke SampleScene (Game World).</color>");
                }
            }
            else
            {
                EditorUtility.DisplayDialog("Error", $"File scene game tidak ditemukan di: {GameScenePath}", "OK");
            }
        }

        public static void RebuildMainMenuScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Peringatan", "Hentikan Play Mode terlebih dahulu sebelum membuat scene.", "OK");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            string dir = Path.GetDirectoryName(MainMenuScenePath);
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            // Buat scene kosong bersih tanpa sampah duplikat
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Main Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.06f, 0.12f);
            camGo.AddComponent<AudioListener>();

            // 2. MainMenuManager
            var manager = new GameObject("MainMenuManager");
            var menu = manager.AddComponent<EldaraMainMenu>();
            menu.gameSceneName = "SampleScene";

            // 3. EventSystem dengan InputSystemUIInputModule terkonfigurasi default actions
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            var uiMod = es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            uiMod.AssignDefaultActions();

            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
            EnsureBuildSettingsConfigured();

            AssetDatabase.Refresh();
            Debug.Log("<color=green>[Eldara] Scene MainMenu siap dan berhasil dikonfigurasi bersih! Tekan Play untuk mencoba.</color>");
            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog("Main Menu Bersih Selesai Dibuat!",
                    "Scene MainMenu telah dibersihkan dan siap digunakan.\n" +
                    "Tombol 'Mulai Petualangan' kini terhubung penuh dengan New Input System (Klik Mouse atau tekan Enter/Space).", "OK");
            }
        }

        public static void EnsureBuildSettingsConfigured()
        {
            var currentScenes = EditorBuildSettings.scenes;
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>();

            list.Add(new EditorBuildSettingsScene(MainMenuScenePath, true));

            if (File.Exists(GameScenePath))
            {
                list.Add(new EditorBuildSettingsScene(GameScenePath, true));
            }

            foreach (var s in currentScenes)
            {
                if (s.path != MainMenuScenePath && s.path != GameScenePath && !string.IsNullOrEmpty(s.path))
                {
                    list.Add(s);
                }
            }

            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
#endif

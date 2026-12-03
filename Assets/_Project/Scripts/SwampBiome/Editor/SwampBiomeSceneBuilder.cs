#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TMPro;

/// <summary>
/// Scene Builder untuk Swamp Biome (Rawa Berkabut & Pohon Purba).
/// Menggunakan SwampBiomeGenerator, LightFlicker, dan SwampPostProcessingURP.
/// Menghubungkan gameplay dan jalan cerita dengan Desa Eldara melalui sistem Cross-Scene Portal:
/// 1. Desa Eldara (SampleScene) -> Portal Rawa Berkabut -> Swamp Biome
/// 2. Swamp Biome (SwampBiome) -> Portal Kembali -> Desa Eldara
/// </summary>
public static class SwampBiomeSceneBuilder
{
    public const string ScenePath = "Assets/Scenes/SwampBiome.unity";

    [InitializeOnLoadMethod]
    static void AutoRegisterBuildScene()
    {
        RegisterSceneInBuildSettings(ScenePath);
        EditorApplication.delayCall += () =>
        {
            if (!File.Exists(ScenePath) && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                BuildScene(false);
                Debug.Log("[SwampBiomeSceneBuilder] Scene SwampBiome otomatis dibuat dan tersimpan di " + ScenePath);
            }
        };
    }

    [MenuItem("Eldara/Rebuild Swamp Biome (Ukuran Luas 200m Baru)", priority = 1)]
    [MenuItem("Tools/Swamp Biome/Rebuild Swamp Biome (Ukuran Luas 200m Baru)", priority = 1)]
    public static void BuildSceneMenu()
    {
        BuildScene(true);
    }

    [MenuItem("Eldara/Buka Scene Swamp Biome (Rawa Baru)", priority = 2)]
    [MenuItem("Tools/Swamp Biome/Open Swamp Biome Scene", priority = 2)]
    public static void OpenSwampScene()
    {
        if (File.Exists(ScenePath))
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            FocusSceneViewCamera();
            Debug.Log("[SwampBiomeSceneBuilder] Scene SwampBiome berhasil dibuka!");
        }
        else
        {
            BuildScene(true);
        }
    }

    [MenuItem("Eldara/Buka Scene Desa Eldara (SampleScene)", priority = 3)]
    public static void OpenVillageScene()
    {
        string sampleScenePath = "Assets/Scenes/SampleScene.unity";
        if (File.Exists(sampleScenePath))
        {
            EditorSceneManager.OpenScene(sampleScenePath, OpenSceneMode.Single);
            Debug.Log("[SwampBiomeSceneBuilder] Scene Desa Eldara (SampleScene) berhasil dibuka!");
        }
    }

    public static void BuildScene(bool interactive = false)
    {
        EnsureDirectories();

        // 1. Buat scene baru bersih
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 2. Buat GameObject Generator Swamp Biome
        var genGo = new GameObject("SwampBiome_Generator");
        var generator = genGo.AddComponent<SwampBiomeGenerator>();
        generator.setupCamera = false; // Matikan kamera statis generator agar kamera gameplay CameraRig yang aktif
        var postProc = genGo.AddComponent<SwampPostProcessingURP>();

        // 3. Generate seluruh biome prosedural di Edit Mode
        generator.Generate();

        // 4. Setup Volume Post-Processing URP di scene
        SetupPostProcessingVolume(genGo, postProc);

        // 5. Setup Gerbang Portal Kembali ke Desa Eldara (SampleScene) & Titik Kedatangan
        var arrival = SetupReturnPortal(generator);

        // 6. Setup Player (KiWira, CharacterController, PlayerController, PlayerCombat, dsb)
        SceneSetupTool.SetupPlayer(out var player, out var playerCtrl, out var playerHealth, out var playerInteractor);
        var cc = player.GetComponent<CharacterController>();
        if (cc) cc.enabled = false;
        player.transform.position = arrival.position;
        player.transform.rotation = arrival.rotation;
        if (cc) cc.enabled = true;

        // 7. Setup Main Camera & CameraRig (Kamera fleksibel Third-Person / First-Person yang mengikuti Player & mouse)
        SceneSetupTool.SetupCamera(player);
        var cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = generator.fogColor * 0.8f;
            var camData = cam.GetComponent<UniversalAdditionalCameraData>() ?? cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
        }

        // 8. Setup Managers (Inventory, SaveSystem, GameManager, SpawnManager)
        SceneSetupTool.SetupManagers(playerCtrl, playerHealth);
        var sp = arrival.gameObject.GetComponent<Eldara.SpawnPoint>() ?? arrival.gameObject.AddComponent<Eldara.SpawnPoint>();
        sp.jenis = Eldara.JenisSpawn.Gabungan;
        sp.offsetSpawnY = 0.2f;
        sp.offsetSpawnZ = 0f;

        var spawnMgr = Eldara.SpawnManager.Instance ?? Object.FindFirstObjectByType<Eldara.SpawnManager>();
        if (spawnMgr != null)
        {
            spawnMgr.spawnAwal = sp;
            spawnMgr.spawnRespawn = sp;
            spawnMgr.pemain = player.transform;
        }

        // 9. Setup HUD (HP Bar, Tas, Prompt Interaksi, EventSystem)
        SceneSetupTool.SetupHUD(playerInteractor, playerHealth);

        // 9b. Kedalaman bawah tanah 64m (Tanah & Batu) mengikuti kontur rawa
        Eldara.EditorTools.WorldDepthSetupTool.ApplyUndergroundDepthToActiveScene(saveScene: false);

        // 10. Simpan scene dan daftarkan ke Build Settings
        EditorSceneManager.SaveScene(scene, ScenePath);
        RegisterSceneInBuildSettings(ScenePath);

        Debug.Log("[SwampBiomeSceneBuilder] Scene SwampBiome berhasil dibangun dan tersimpan di " + ScenePath);
        if (interactive)
        {
            FocusSceneViewCamera();
            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog("Swamp Biome Selesai Dibangun!",
                    "Scene 'SwampBiome' telah berhasil dibangun dengan Player & Kamera Lengkap!\n\n" +
                    "Fitur Biome Baru:\n" +
                    "- Player KiWira dapat berjalan & berlari di dalam rawa\n" +
                    "- Kamera dinamis mengikut pemain & dapat digerakkan mouse (Tekan V untuk ganti sudut pandang)\n" +
                    "- Peta luas 200m dengan tebing pegunungan pembatas & pohon purba lebat\n" +
                    "- HUD (HP, Tas, Interaksi) & Post-Processing URP aktif\n" +
                    "- Portal kembali ke Desa Eldara (SampleScene)", "OK");
            }
        }
    }

    static void EnsureDirectories()
    {
        if (!Directory.Exists("Assets/Scenes")) Directory.CreateDirectory("Assets/Scenes");
        if (!Directory.Exists("Assets/_Project/Scripts/SwampBiome")) Directory.CreateDirectory("Assets/_Project/Scripts/SwampBiome");
        AssetDatabase.Refresh();
    }

    static void SetupPostProcessingVolume(GameObject parent, SwampPostProcessingURP ppSettings)
    {
        var volGo = new GameObject("Global Volume_Swamp");
        volGo.transform.SetParent(parent.transform, false);
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "Swamp_VolumeProfile";

        var bloom = profile.Add<Bloom>(true);
        bloom.intensity.Override(ppSettings.bloomIntensity);
        bloom.threshold.Override(ppSettings.bloomThreshold);
        bloom.scatter.Override(0.7f);

        var vig = profile.Add<Vignette>(true);
        vig.intensity.Override(ppSettings.vignetteIntensity);
        vig.smoothness.Override(0.4f);

        var ca = profile.Add<ColorAdjustments>(true);
        ca.contrast.Override(ppSettings.contrast);
        ca.saturation.Override(ppSettings.saturation);

        var tm = profile.Add<Tonemapping>(true);
        tm.mode.Override(TonemappingMode.ACES);

        vol.profile = profile;
    }

    static Transform SetupReturnPortal(SwampBiomeGenerator generator)
    {
        var root = new GameObject("--- RETURN PORTAL (TO DESA ELDARA) ---");
        float px = -2f, pz = 12.5f;
        float py = generator.Height(px, pz);
        Vector3 portalPos = new Vector3(px, py, pz);
        root.transform.position = portalPos;

        // Titik Kedatangan pemain saat tiba dari Desa Eldara
        var arrival = new GameObject("Arrival_SwampBiome");
        arrival.transform.SetParent(root.transform);
        arrival.transform.position = portalPos + new Vector3(0f, 0.1f, -3.5f);
        arrival.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // Menghadap ke arah pemandangan rawa

        // Material gerbang portal
        var darkStone = GetMaterial("M_Jungle_DarkStone",  new Color(0.20f, 0.24f, 0.21f), 0.10f);
        var runeMat   = GetMaterial("M_Goblin_Rune",       new Color(0.18f, 0.91f, 0.77f), 0.30f, new Color(0.18f, 0.91f, 0.77f) * 3f);
        var vineMat   = GetMaterial("M_Jungle_Vine",       new Color(0.12f, 0.38f, 0.10f), 0.15f);
        var stoneMat  = GetMaterial("M_Jungle_MossyStone", new Color(0.36f, 0.42f, 0.34f), 0.08f);

        var energy1 = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/JungleBiome/Materials/M_Portal_Goblin_Energy_1.mat")
                   ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/JungleBiome/Materials/M_Portal_Energy_1.mat") ?? stoneMat;
        var energy2 = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/JungleBiome/Materials/M_Portal_Goblin_Energy_2.mat")
                   ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/JungleBiome/Materials/M_Portal_Energy_2.mat") ?? darkStone;
        var glowCol = new Color(0.18f, 0.91f, 0.77f); // Pendar warna cyan toska serasi dengan jamur

        // Buat Gerbang Portal
        var gate = SceneSetupTool.BuildJunglePortalGate(root.transform, "Portal_Return_To_Village", portalPos, 180f,
            stoneMat, darkStone, runeMat, vineMat, energy1, energy2, glowCol, "Gerbang Kembali ke Desa Eldara");

        gate.targetSceneName = "SampleScene";
        gate.targetSpawnPointName = "Arrival_From_GoblinBiome";
        gate.portalLabel = "Gerbang Kembali ke Desa Eldara";
        gate.flashColor = glowCol;

        // Obor di samping gerbang dengan LightFlicker
        CreateFlickerTorch(root.transform, "Torch_L", portalPos + new Vector3(-3.2f, 0f, 0.5f));
        CreateFlickerTorch(root.transform, "Torch_R", portalPos + new Vector3( 3.2f, 0f, 0.5f));

        // Tandai TextMeshPro portal agar diabaikan NavMesh builder jika ada bake
        foreach (var tmp in root.GetComponentsInChildren<TextMeshPro>(true))
        {
            var mod = tmp.GetComponent<Unity.AI.Navigation.NavMeshModifier>() ?? tmp.gameObject.AddComponent<Unity.AI.Navigation.NavMeshModifier>();
            mod.ignoreFromBuild = true;
        }

        return arrival.transform;
    }

    static void CreateFlickerTorch(Transform parent, string name, Vector3 pos)
    {
        var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        post.name = name;
        post.transform.SetParent(parent);
        post.transform.position = pos;
        post.transform.localScale = new Vector3(0.16f, 1.1f, 0.16f);
        post.GetComponent<Renderer>().sharedMaterial = GetMaterial("M_Goblin_Wood", new Color(0.3f, 0.2f, 0.12f));

        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "FireHead";
        head.transform.SetParent(post.transform, false);
        head.transform.localPosition = new Vector3(0f, 1.0f, 0f);
        head.transform.localScale = new Vector3(1.3f, 0.9f, 1.3f);

        var fireShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
        var fireMat = new Material(fireShader) { color = new Color(0.2f, 0.95f, 0.8f) };
        head.GetComponent<Renderer>().sharedMaterial = fireMat;
        Object.DestroyImmediate(head.GetComponent<Collider>());

        var lt = head.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.color = new Color(0.2f, 0.95f, 0.8f);
        lt.range = 10f;
        lt.intensity = 2.4f;

        var fl = head.AddComponent<LightFlicker>();
        fl.amplitude = 0.2f;
        fl.speed = 3f;
    }

    static Material GetMaterial(string name, Color color, float smoothness = 0.2f, Color emission = default)
    {
        string path = $"Assets/_Project/Art/GoblinBiome/Materials/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader) { name = name };
            if (!Directory.Exists("Assets/_Project/Art/GoblinBiome/Materials"))
                Directory.CreateDirectory("Assets/_Project/Art/GoblinBiome/Materials");
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (emission != default)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    public static void FocusSceneViewCamera()
    {
        if (SceneView.lastActiveSceneView != null)
        {
            SceneView.lastActiveSceneView.pivot = new Vector3(0f, 10f, 0f);
            SceneView.lastActiveSceneView.rotation = Quaternion.Euler(20f, 180f, 0f);
            SceneView.lastActiveSceneView.size = 65f;
            SceneView.lastActiveSceneView.Repaint();
        }
    }

    static void RegisterSceneInBuildSettings(string path)
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (var s in scenes)
        {
            if (s.path == path) return;
        }
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log($"[BuildSettings] Scene '{path}' berhasil didaftarkan ke Build Settings.");
    }
}
#endif

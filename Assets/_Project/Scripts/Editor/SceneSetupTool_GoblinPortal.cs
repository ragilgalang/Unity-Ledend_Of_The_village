#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TMPro;

public static partial class SceneSetupTool
{
    // Koordinat Portal Goblin di Desa Eldara (Taman Rumput Asri di depan Ki Wira: X = 10.5, Z = 26.0, menghadap jalan & alun-alun)
    public static readonly Vector3 VillageGoblinPortalPos = new Vector3(10.5f, 0f, 26.0f);
    public static readonly float VillageGoblinPortalYaw = -120f;

    [InitializeOnLoadMethod]
    static void AutoMovePortalToLawn()
    {
        EditorApplication.delayCall += () =>
        {
            var activeScene = EditorSceneManager.GetActiveScene();
            if (activeScene.isLoaded && activeScene.name.Contains("SampleScene"))
            {
                var go = GameObject.Find("Portal_To_GoblinBiome");
                if (go == null || Vector3.Distance(go.transform.position, VillageGoblinPortalPos) > 1.0f)
                {
                    var slavicMat = AssetMaterialSetup.SetupSlavicMaterial();
                    SetupGoblinPortal(slavicMat);
                    EditorSceneManager.MarkSceneDirty(activeScene);
                    Debug.Log("[SceneSetupTool] Portal Goblin otomatis terpasang di taman depan Ki Wira (10.5, 0, 26)!");
                }
            }
        };
    }

    [MenuItem("Tools/Swamp Biome/Add Swamp Portal to Village", priority = 3)]
    public static void AddGoblinPortalMenu()
    {
        var activeScene = EditorSceneManager.GetActiveScene();
        if (!activeScene.name.Contains("SampleScene"))
        {
            if (EditorUtility.DisplayDialog("Buka SampleScene?",
                $"Scene aktif saat ini adalah '{activeScene.name}'. Buka 'SampleScene' terlebih dahulu untuk memasang portal desa?", "Ya, Buka SampleScene", "Batal"))
            {
                EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            }
            else return;
        }

        var slavicMat = AssetMaterialSetup.SetupSlavicMaterial();
        SetupGoblinPortal(slavicMat);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        if (!Application.isBatchMode)
        {
            EditorUtility.DisplayDialog("Portal Rawa Terpasang!",
                "Portal Rawa Berkabut telah dipasang tepat di taman rumput depan Ki Wira (10.5, 0, 26) menghadap jalan desa!\n" +
                "Menghubungkan langsung ke scene 'SwampBiome'.", "OK");
        }
    }

    public static void SetupGoblinPortal(Material slavicMat)
    {
        // Bersihkan portal lama jika ada
        var old = GameObject.Find("--- GOBLIN PORTAL (VILLAGE) ---");
        if (old) Object.DestroyImmediate(old);

        var root = new GameObject("--- GOBLIN PORTAL (VILLAGE) ---");

        var darkStone = JungleMat("M_Jungle_DarkStone",  new Color(0.20f, 0.24f, 0.21f), 0.10f);
        var runeMat   = JungleMat("M_Goblin_Rune",       new Color(0.85f, 0.35f, 1.00f), 0.30f, new Color(0.75f, 0.2f, 0.95f) * 3f);
        var vineMat   = JungleMat("M_Jungle_Vine",       new Color(0.12f, 0.38f, 0.10f), 0.15f);
        var stoneMat  = JungleMat("M_Jungle_MossyStone", new Color(0.36f, 0.42f, 0.34f), 0.08f);

        var tex     = GetOrCreatePortalTexture();
        var energy1 = GetOrCreatePortalEnergyMat("M_Portal_Goblin_Energy_1", tex, new Color(0.9f, 0.45f, 1f, 0.85f), new Vector2(1f, 1f));
        var energy2 = GetOrCreatePortalEnergyMat("M_Portal_Goblin_Energy_2", tex, new Color(0.4f, 0.15f, 0.85f, 0.65f), new Vector2(1.8f, 1.4f));
        var glowCol = new Color(0.75f, 0.3f, 1f);

        Vector3 fwd = Quaternion.Euler(0f, VillageGoblinPortalYaw, 0f) * Vector3.forward;
        Vector3 right = Quaternion.Euler(0f, VillageGoblinPortalYaw, 0f) * Vector3.right;

        // Titik tiba dari Goblin Biome ke Desa Eldara (di depan portal, menghadap portal)
        var villageArrival = new GameObject("Arrival_From_GoblinBiome").transform;
        villageArrival.SetParent(root.transform);
        villageArrival.position = VillageGoblinPortalPos + fwd * 3.2f + new Vector3(0f, 0.1f, 0f);
        villageArrival.rotation = Quaternion.Euler(0f, VillageGoblinPortalYaw + 180f, 0f);

        // Buat Gerbang Portal
        var gate = BuildJunglePortalGate(root.transform, "Portal_To_GoblinBiome", VillageGoblinPortalPos, VillageGoblinPortalYaw,
            stoneMat, darkStone, runeMat, vineMat, energy1, energy2, glowCol, "Gerbang Rawa Berkabut");
        
        gate.targetSceneName = "SwampBiome";
        gate.targetSpawnPointName = "Arrival_SwampBiome";
        gate.portalLabel = "Gerbang Rawa Berkabut";
        gate.flashColor = glowCol;

        // Tambahkan obor penjaga di samping portal dengan LightFlicker
        CreateTorchPost(root.transform, "Torch_GoblinPortal_L", VillageGoblinPortalPos - right * 3.0f, darkStone);
        CreateTorchPost(root.transform, "Torch_GoblinPortal_R", VillageGoblinPortalPos + right * 3.0f, darkStone);

        // NPC Penjaga Portal Goblin (berdiri di samping gerbang, menghadap jalan)
        Vector3 npcPos = VillageGoblinPortalPos - right * 3.2f + fwd * 1.2f;
        var guardGo = ProceduralNpcBuilder.BuildNpc(ProceduralNpcBuilder.NpcStyle.Guard, npcPos,
            Quaternion.Euler(0f, VillageGoblinPortalYaw - 25f, 0f), root.transform, "NPC_PenjagaPortal_Goblin");
        if (guardGo)
        {
            var diag = guardGo.GetComponent<NpcDialogue>() ?? guardGo.AddComponent<NpcDialogue>();
            diag.npcId = "penjaga_portal_goblin";
            diag.dialogue = AssetDatabase.LoadAssetAtPath<DialogueData>("Assets/_Project/Dialogues/NPC_PenjagaPortalGoblin_Dialogue.asset");
            diag.prompt = "Tekan E untuk berbicara dengan Penjaga Gerbang Lembah";
        }

        // Tandai semua TextMeshPro agar diabaikan sepenuhnya oleh NavMesh builder
        foreach (var tmp in root.GetComponentsInChildren<TextMeshPro>(true))
        {
            var mod = tmp.GetComponent<Unity.AI.Navigation.NavMeshModifier>() ?? tmp.gameObject.AddComponent<Unity.AI.Navigation.NavMeshModifier>();
            mod.ignoreFromBuild = true;
        }
    }

    static void CreateTorchPost(Transform parent, string name, Vector3 pos, Material woodMat)
    {
        var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        post.name = name;
        post.transform.SetParent(parent, false);
        post.transform.position = pos + new Vector3(0f, 1.0f, 0f);
        post.transform.localScale = new Vector3(0.18f, 1.0f, 0.18f);
        post.GetComponent<Renderer>().sharedMaterial = woodMat;

        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "FireHead";
        head.transform.SetParent(post.transform, false);
        head.transform.localPosition = new Vector3(0f, 1.0f, 0f);
        head.transform.localScale = new Vector3(1.4f, 0.8f, 1.4f);

        var fireShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
        var fireMat = new Material(fireShader);
        fireMat.color = new Color(1f, 0.5f, 0.1f);
        head.GetComponent<Renderer>().sharedMaterial = fireMat;

        var lt = head.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.color = new Color(1f, 0.65f, 0.3f);
        lt.range = 8f;
        lt.intensity = 2.2f;

        var fl = head.AddComponent<LightFlicker>();
        fl.amplitude = 0.25f;
        fl.speed = 4f;
    }
}
#endif

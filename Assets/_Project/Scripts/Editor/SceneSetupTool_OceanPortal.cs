#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TMPro;

public static partial class SceneSetupTool
{
    public static readonly Vector3 VillageOceanPortalPos = new Vector3(-28f, 0f, -12f);
    public static readonly float VillageOceanPortalYaw = 35f;

    [MenuItem("Eldara/Dunia/Pasang Portal OceanWorld di Desa", priority = 17)]
    public static void AddOceanPortalMenu()
    {
        var activeScene = EditorSceneManager.GetActiveScene();
        if (!activeScene.name.Contains("SampleScene"))
        {
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        }

        var slavicMat = AssetMaterialSetup.SetupSlavicMaterial();
        SetupOceanPortal(slavicMat);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
    }

    public static void SetupOceanPortal(Material slavicMat)
    {
        var old = GameObject.Find("--- OCEAN PORTAL (VILLAGE) ---");
        if (old != null) Object.DestroyImmediate(old);

        var root = new GameObject("--- OCEAN PORTAL (VILLAGE) ---");

        Vector3 fwd   = Quaternion.Euler(0f, VillageOceanPortalYaw, 0f) * Vector3.forward;
        Vector3 right = Quaternion.Euler(0f, VillageOceanPortalYaw, 0f) * Vector3.right;

        // Titik tiba saat kembali dari OceanWorld ke Desa Eldara
        var arrival = new GameObject("Arrival_From_OceanWorld").transform;
        arrival.SetParent(root.transform, false);
        arrival.position = VillageOceanPortalPos + fwd * 3.4f + new Vector3(0f, 0.1f, 0f);
        arrival.rotation = Quaternion.Euler(0f, VillageOceanPortalYaw + 180f, 0f);

        // Gerbang Portal menuju OceanWorld
        var gate = CreateOceanPortalGateInstance(
            root.transform, "Portal_To_OceanWorld", VillageOceanPortalPos, VillageOceanPortalYaw, "Gerbang Dunia Lautan"
        );
        gate.targetSceneName = "OceanWorld";
        gate.targetSpawnPointName = "Arrival_OceanWorld";
        gate.portalLabel = "Gerbang Dunia Lautan";
        gate.flashColor = new Color(0.15f, 0.72f, 1.0f);

        var stoneMat = JungleMat("M_Jungle_DarkStone", new Color(0.20f, 0.24f, 0.26f), 0.10f);
        CreateTorchPost(root.transform, "Torch_OceanPortal_L", VillageOceanPortalPos - right * 3.0f, stoneMat);
        CreateTorchPost(root.transform, "Torch_OceanPortal_R", VillageOceanPortalPos + right * 3.0f, stoneMat);

        foreach (var tmp in root.GetComponentsInChildren<TextMeshPro>(true))
        {
            var mod = tmp.GetComponent<Unity.AI.Navigation.NavMeshModifier>() ?? tmp.gameObject.AddComponent<Unity.AI.Navigation.NavMeshModifier>();
            mod.ignoreFromBuild = true;
        }
    }

    public static PortalGate CreateOceanPortalGateInstance(
        Transform parent, string name, Vector3 pos, float yaw, string label)
    {
        var darkStone = JungleMat("M_Jungle_DarkStone",   new Color(0.18f, 0.24f, 0.28f), 0.12f);
        var stoneMat  = JungleMat("M_Jungle_MossyStone",  new Color(0.32f, 0.42f, 0.46f), 0.10f);
        var runeMat   = JungleMat("M_Ocean_Rune",         new Color(0.15f, 0.85f, 1.00f), 0.35f, new Color(0.12f, 0.72f, 1.00f) * 3f);
        var coralMat  = JungleMat("M_Ocean_Coral",        new Color(0.10f, 0.55f, 0.65f), 0.20f);

        var tex     = GetOrCreatePortalTexture();
        var energy1 = GetOrCreatePortalEnergyMat("M_Portal_Ocean_Energy_1", tex, new Color(0.25f, 0.82f, 1.0f, 0.85f), new Vector2(1f, 1f));
        var energy2 = GetOrCreatePortalEnergyMat("M_Portal_Ocean_Energy_2", tex, new Color(0.08f, 0.35f, 0.85f, 0.65f), new Vector2(1.8f, 1.4f));
        var glowCol = new Color(0.15f, 0.72f, 1.0f);

        return BuildJunglePortalGate(parent, name, pos, yaw,
            stoneMat, darkStone, runeMat, coralMat, energy1, energy2, glowCol, label);
    }
}
#endif

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TMPro;

public static partial class SceneSetupTool
{
    public static readonly Vector3 VillageOceanPortalPos = new Vector3(-28f, 0f, -12f);
    public static readonly float VillageOceanPortalYaw = 35f;

    [MenuItem("Eldara/Dunia/Portal OceanWorld dinonaktifkan di Desa", priority = 17)]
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

    public static void RemoveOceanPortalFromVillage()
    {
        var old = GameObject.Find("--- OCEAN PORTAL (VILLAGE) ---");
        if (old != null) Object.DestroyImmediate(old);

        var oldGate = GameObject.Find("Portal_To_OceanWorld");
        if (oldGate != null)
        {
            var villageRoot = oldGate.transform.root;
            if (villageRoot != null && villageRoot.gameObject.name == "--- OCEAN PORTAL (VILLAGE) ---")
                Object.DestroyImmediate(villageRoot.gameObject);
        }

        var oldArrival = GameObject.Find("Arrival_From_OceanWorld");
        if (oldArrival != null) Object.DestroyImmediate(oldArrival);
    }

    public static void SetupOceanPortal(Material slavicMat)
    {
        RemoveOceanPortalFromVillage();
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

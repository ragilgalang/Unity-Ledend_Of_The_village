using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class OceanBiomeMenu
{
    [MenuItem("Tools/Ocean Biome/Buat Lautan")]
    static void Create()
    {
        var go = GameObject.Find("Ocean Biome");
        if (go == null) go = new GameObject("Ocean Biome");
        var gen = go.GetComponent<OceanBiomeGenerator>();
        if (gen == null) gen = go.AddComponent<OceanBiomeGenerator>();
        gen.Generate();
        Selection.activeGameObject = go;
        EditorSceneManager.MarkSceneDirty(go.scene);
    }
}

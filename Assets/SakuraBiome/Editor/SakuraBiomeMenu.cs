using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SakuraBiomeMenu
{
    [MenuItem("Tools/Sakura Biome/Buat Biome")]
    static void Create()
    {
        var existing = GameObject.Find("Sakura Biome");
        var go = existing != null ? existing : new GameObject("Sakura Biome");
        var gen = go.GetComponent<SakuraBiomeGenerator>();
        if (gen == null) gen = go.AddComponent<SakuraBiomeGenerator>();
        gen.Generate();
        Selection.activeGameObject = go;
        EditorSceneManager.MarkSceneDirty(go.scene);
    }
}

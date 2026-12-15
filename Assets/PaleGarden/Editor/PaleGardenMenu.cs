using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PaleGardenMenu
{
    [MenuItem("Tools/Pale Garden/Buat Biome")]
    static void Create()
    {
        var go = GameObject.Find("Pale Garden");
        if (go == null) go = new GameObject("Pale Garden");
        var gen = go.GetComponent<PaleGardenGenerator>();
        if (gen == null) gen = go.AddComponent<PaleGardenGenerator>();
        gen.Generate();
        Selection.activeGameObject = go;
        EditorSceneManager.MarkSceneDirty(go.scene);
    }
}

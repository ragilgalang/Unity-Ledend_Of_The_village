using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Pemuat zona aditif (Scene Streaming) saat Player mendekati perbatasan biome/zona
/// dan membongkarnya saat Player menjauh.
/// </summary>
[RequireComponent(typeof(Collider))]
public class ZoneLoader : MonoBehaviour
{
    [Tooltip("Nama scene zona, mis. Zone_02_Swamp atau Biome_Goblin")]
    public string sceneToLoad;
    public bool unloadOnExit = true;
    public float unloadDelay = 10f;      // waktu tunggu sebelum dibongkar agar tidak bolak-balik load

    bool loading, loaded;
    Coroutine unloadRoutine;

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        if (unloadRoutine != null) { StopCoroutine(unloadRoutine); unloadRoutine = null; }
        if (!loaded && !loading) StartCoroutine(Load());
    }

    void OnTriggerExit(Collider other)
    {
        if (!unloadOnExit || !other.CompareTag("Player") || !loaded) return;
        unloadRoutine = StartCoroutine(UnloadAfterDelay());
    }

    IEnumerator Load()
    {
        if (SceneManager.GetSceneByName(sceneToLoad).isLoaded) { loaded = true; yield break; }
        loading = true;
        var op = SceneManager.LoadSceneAsync(sceneToLoad, LoadSceneMode.Additive);
        while (!op.isDone) yield return null;
        loading = false; loaded = true;
    }

    IEnumerator UnloadAfterDelay()
    {
        yield return new WaitForSeconds(unloadDelay);
        var op = SceneManager.UnloadSceneAsync(sceneToLoad);
        if (op != null) while (!op.isDone) yield return null;
        loaded = false; unloadRoutine = null;
    }
}

#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Memperbarui posisi Village_Profession_Stations (Bengkel Tempa Pandai Besi, Kedai Jamu, Pos Kurir, dll.)
    /// di SampleScene secara otomatis agar tidak ada fasilitas yang menghalangi jalan batu desa.
    /// </summary>
    public static class VillageStationsLayoutFixTool
    {
        private const string PrefKey = "Eldara_Stations_RoadFix_V3";

        [InitializeOnLoadMethod]
        private static void AutoFixOnLoad()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;

                var scene = SceneManager.GetActiveScene();
                if (!scene.IsValid() || !scene.isLoaded || !scene.name.Contains("SampleScene")) return;

                bool needsFix = !EditorPrefs.GetBool(PrefKey, false);
                var forge = GameObject.Find("Station_Guard_BlacksmithForge");
                if (forge != null && Vector2.Distance(new Vector2(forge.transform.position.x, forge.transform.position.z), new Vector2(20.5f, -5.5f)) < 2.0f)
                {
                    needsFix = true;
                }

                if (needsFix)
                {
                    RebuildVillageStationsCleanly(saveScene: true);
                    EditorPrefs.SetBool(PrefKey, true);
                }
            };
        }

        [MenuItem("Eldara/Dunia/Perbaiki Tata Letak Pos Profesi Desa", priority = 17)]
        public static void RebuildMenu()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Hentikan Play Mode", "Silakan keluar dari Play Mode terlebih dahulu.", "OK");
                return;
            }
            RebuildVillageStationsCleanly(saveScene: true);
        }

        public static void RebuildVillageStationsCleanly(bool saveScene = false)
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.name.Contains("SampleScene")) return;

            var villageRoot = GameObject.Find("Village");
            Transform parent = villageRoot != null ? villageRoot.transform : null;

            // Hapus semua instance lama Village_Profession_Stations di mana pun berada di hierarki
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root == null) continue;
                if (root.name == "Village_Profession_Stations")
                {
                    Object.DestroyImmediate(root);
                    continue;
                }
                var nested = root.transform.Find("Village_Profession_Stations");
                if (nested != null)
                {
                    Object.DestroyImmediate(nested.gameObject);
                }
            }

            // Bangun ulang di posisi baru yang 100% bebas jalan raya & jalan lingkar
            var stationsRoot = EldaraVillageStationsBuilder.BuildAllProfessionsStations(parent);

            // Bersihkan pohon atau rumput liar yang kebetulan berada tepat di atas tapak pos kerja baru
            if (stationsRoot != null)
            {
                ClearOverlappingFoliageAroundStations(scene, stationsRoot.transform);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (saveScene)
            {
                EditorSceneManager.SaveScene(scene);
            }

            SceneView.RepaintAll();
            Debug.Log("<color=#00FF88>✓ Tata letak Bengkel Tempa Pandai Besi & seluruh Pos Profesi Desa berhasil dipindahkan ke halaman rumput samping jalan!</color>");
        }

        private static void ClearOverlappingFoliageAroundStations(Scene scene, Transform stationsRoot)
        {
            var stationCenters = new List<(Vector2 pos, float radius)>();
            for (int i = 0; i < stationsRoot.childCount; i++)
            {
                var st = stationsRoot.GetChild(i);
                float r = st.name.Contains("CropField") ? 4.8f : 3.4f;
                stationCenters.Add((new Vector2(st.position.x, st.position.z), r));
            }

            string[] natureRoots = { "--- VILLAGE SURROUNDING FOREST ---", "--- WILDERNESS ---", "--- GRASS FIELDS ---" };
            foreach (var rName in natureRoots)
            {
                var container = GameObject.Find(rName);
                if (container == null) continue;

                var toDestroy = new List<GameObject>();
                CollectOverlappingFoliage(container.transform, stationCenters, toDestroy);

                for (int i = 0; i < toDestroy.Count; i++)
                {
                    if (toDestroy[i] != null)
                        Object.DestroyImmediate(toDestroy[i]);
                }
            }
        }

        private static void CollectOverlappingFoliage(Transform parent, List<(Vector2 pos, float radius)> stationCenters, List<GameObject> toDestroy)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                var ch = parent.GetChild(i);
                if (ch == null) continue;

                if (ch.name == "--- 3D WILDFLOWERS ---" || ch.name.StartsWith("Chunk_"))
                {
                    CollectOverlappingFoliage(ch, stationCenters, toDestroy);
                    continue;
                }

                var p2 = new Vector2(ch.position.x, ch.position.z);
                for (int s = 0; s < stationCenters.Count; s++)
                {
                    float rad = stationCenters[s].radius;
                    if ((p2 - stationCenters[s].pos).sqrMagnitude < rad * rad)
                    {
                        toDestroy.Add(ch.gameObject);
                        break;
                    }
                }
            }
        }
    }
}
#endif

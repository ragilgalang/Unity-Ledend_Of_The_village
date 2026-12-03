#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using Eldara.OceanWorld;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Membangun scene mandiri OceanWorld (Assets/Scenes/OceanWorld.unity)
    /// lengkap dengan Player (KiWira), CameraRig, HUD, Managers, WorldManager (Surface Nets),
    /// serta Gerbang Portal Kembali ke Desa Eldara (SampleScene) — setara dengan SwampBiome.
    /// </summary>
    public static class OceanWorldSceneTool
    {
        private const string ScenePath = "Assets/Scenes/OceanWorld.unity";

        [MenuItem("Eldara/Dunia/Buat & Buka Scene OceanWorld (Surface Nets)", priority = 16)]
        public static void CreateAndOpenOceanWorldScene()
        {
            BuildScene(interactive: true);
        }

        public static void BuildScene(bool interactive = false)
        {
            if (Application.isPlaying)
            {
                if (interactive)
                    EditorUtility.DisplayDialog("Hentikan Play Mode", "Silakan keluar dari Play Mode terlebih dahulu.", "OK");
                return;
            }

            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Cahaya Matahari & Kabut
            var sunGo = new GameObject("Directional Light");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.68f, 0.82f, 0.95f);
            RenderSettings.fogStartDistance = 95f;
            RenderSettings.fogEndDistance = 240f;

            // 2. WorldManager (Surface Nets Laut, Pantai, & Benua)
            var worldGo = new GameObject("WorldManager");
            var wm = worldGo.AddComponent<WorldManager>();
            var density = new WorldDensity(wm.settings);

            // Cari daratan/pantai kering dekat pusat agar Portal Kembali & Spawn berdiri di darat
            Vector3 landPos = FindDryLandSpot(density, wm.settings);

            // 3. Setup Portal Kembali ke Desa Eldara (SampleScene) & Titik Kedatangan
            Transform arrival = SetupReturnPortal(landPos, density);

            // 4. Setup Player (KiWira, CharacterController, PlayerController, HUD) seperti SwampBiome
            SceneSetupTool.SetupPlayer(out var player, out var playerCtrl, out var playerHealth, out var playerInteractor);
            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.transform.position = arrival.position;
            player.transform.rotation = arrival.rotation;
            if (cc != null) cc.enabled = true;

            var swim = player.AddComponent<OceanWorldWaterSwim>();
            swim.worldManager = wm;
            wm.player = player.transform;

            // 5. Setup CameraRig & HUD & Managers
            SceneSetupTool.SetupCamera(player);
            SceneSetupTool.SetupManagers(playerCtrl, playerHealth);

            var sp = arrival.gameObject.GetComponent<Eldara.SpawnPoint>() ?? arrival.gameObject.AddComponent<Eldara.SpawnPoint>();
            sp.jenis = Eldara.JenisSpawn.Gabungan;
            sp.offsetSpawnY = 0.25f;
            sp.offsetSpawnZ = 0f;

            var spawnMgr = Eldara.SpawnManager.Instance ?? Object.FindFirstObjectByType<Eldara.SpawnManager>();
            if (spawnMgr != null)
            {
                spawnMgr.spawnAwal = sp;
                spawnMgr.spawnRespawn = sp;
                spawnMgr.pemain = player.transform;
            }

            SceneSetupTool.SetupHUD(playerInteractor, playerHealth);

            // 6. Pasang 2 Nelayan Pantai (Fisherman & Fisherwoman) di tepi laut pulau awal
            try { CraftingVillagerSetupTool.SpawnOceanWorldFishermen(landPos, density, wm.settings, saveScene: false); }
            catch (System.Exception ex) { Debug.LogWarning("[OceanWorldSceneTool] Catatan Nelayan Pantai: " + ex.Message); }

            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterInBuildSettings(ScenePath);

            Debug.Log($"[Eldara] Scene OceanWorld berhasil dibuat di {ScenePath} (spawn di {landPos}).");
            if (interactive && !Application.isBatchMode)
            {
                EditorUtility.DisplayDialog(
                    "OceanWorld Siap!",
                    "Scene mandiri 'OceanWorld' berhasil dibangun dengan Player, Portal Kembali ke Desa Eldara, dan mekanik berenang!\n\n" +
                    "Anda bisa masuk ke OceanWorld dari Desa Eldara lewat Gerbang Dunia Lautan.",
                    "OK"
                );
            }
        }

        private static Vector3 FindDryLandSpot(WorldDensity density, WorldSettings s)
        {
            // Cari titik pantai/daratan yang cukup datar (selisih tinggi sekitar +-4.5m < 1.1m)
            // agar portal tidak tertanam di lereng bukit curam!
            Vector3 bestPos = Vector3.zero;
            float bestFlatness = float.MaxValue;
            bool found = false;

            for (float r = 0f; r <= 260f; r += 8f)
            {
                int steps = r < 1f ? 1 : 20;
                for (int i = 0; i < steps; i++)
                {
                    float ang = (i / (float)steps) * Mathf.PI * 2f;
                    float x = Mathf.Cos(ang) * r;
                    float z = Mathf.Sin(ang) * r;
                    float h = density.SurfaceHeight(x, z);
                    if (h < s.seaLevel + 1.2f || h > s.seaLevel + 8f) continue;

                    // Cek ketinggian di 4 sisi portal & jalur depan (+Z)
                    float hL = density.SurfaceHeight(x - 4.2f, z);
                    float hR = density.SurfaceHeight(x + 4.2f, z);
                    float hF = density.SurfaceHeight(x, z + 4.5f);
                    float hB = density.SurfaceHeight(x, z - 3.0f);
                    if (hF < s.seaLevel + 0.6f) continue;

                    float maxH = Mathf.Max(h, Mathf.Max(Mathf.Max(hL, hR), Mathf.Max(hF, hB)));
                    float minH = Mathf.Min(h, Mathf.Min(Mathf.Min(hL, hR), Mathf.Min(hF, hB)));
                    float diff = maxH - minH;

                    if (diff < bestFlatness)
                    {
                        bestFlatness = diff;
                        bestPos = new Vector3(x, Mathf.Max(h, (hL + hR) * 0.5f) - 0.15f, z);
                        found = true;
                        if (diff < 0.85f) return bestPos;
                    }
                }
            }

            if (found) return bestPos;
            float fallbackH = density.SurfaceHeight(0f, 0f);
            return new Vector3(0f, Mathf.Max(fallbackH, s.seaLevel + 2f), 0f);
        }

        private static Transform SetupReturnPortal(Vector3 portalPos, WorldDensity density)
        {
            var root = new GameObject("--- OCEAN RETURN PORTAL ---");

            var arrivalGo = new GameObject("Arrival_OceanWorld");
            arrivalGo.transform.SetParent(root.transform, false);
            Vector3 spawnPos = portalPos + Vector3.forward * 4.5f;
            spawnPos.y = density.SurfaceHeight(spawnPos.x, spawnPos.z) + 0.35f;
            arrivalGo.transform.position = spawnPos;
            arrivalGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            // Yaw 180f agar bagian depan & tulisan portal menghadap +Z (ke arah pemain di Arrival_OceanWorld)
            var gate = SceneSetupTool.CreateOceanPortalGateInstance(
                root.transform, "Portal_Return_To_Village", portalPos, 180f, "Gerbang Kembali ke Desa Eldara"
            );
            gate.targetSceneName = "SampleScene";
            gate.targetSpawnPointName = "Arrival_From_OceanWorld";
            gate.portalLabel = "Gerbang Kembali ke Desa Eldara";
            gate.flashColor = new Color(0.15f, 0.72f, 1.0f);

            foreach (var tmp in root.GetComponentsInChildren<TextMeshPro>(true))
            {
                var mod = tmp.GetComponent<Unity.AI.Navigation.NavMeshModifier>() ?? tmp.gameObject.AddComponent<Unity.AI.Navigation.NavMeshModifier>();
                mod.ignoreFromBuild = true;
            }

            return arrivalGo.transform;
        }

        private static void RegisterInBuildSettings(string path)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var s in list)
            {
                if (s.path == path) return;
            }
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
#endif

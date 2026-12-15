#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Pembaruan Otomatis Bioma Padang Pasir Luas, 5 Danau Oasis + Pohon Kurma Gurun, Kaktus &amp; Dead Bush Padat, serta Kawanan Unta:
    /// 1. Memperbarui chunk terrain sisi Selatan/Tenggara/Timur (cx 5..11, cz 0..6) in-place &amp; me-refresh MeshCollider.
    /// 2. Memasang ulang --- MINECRAFT NATURAL LAKES --- dengan 5 Danau Oasis Gurun berair yang bisa direnangi.
    /// 3. Membersihkan flora gurun lama &amp; pohon Pale Garden/Wilderness yang kini masuk area perluasan Desert.
    /// 4. Menanam ratusan Kaktus Saguaro, ratusan Dead Bush, &amp; Pohon Kurma Gurun di sekitar 5 Danau Oasis.
    /// 5. Memunculkan kawanan Unta Gurun 3D HD di padang pasir &amp; sekitar oasis.
    /// </summary>
    public static class EldaraDesertOasisUpgradeTool
    {
        private const string PrefKey            = "Eldara_DesertOasisCamel_Temple_Basement_V4";
        private const string TempleFixPrefKey   = "Eldara_DesertTemple_RelicSealPuzzle_V14";
        private const string ChunksMeshP        = "Assets/_Project/Art/Environment/MinecraftSmooth/Mesh_MinecraftSmoothChunks.asset";
        private const string BiomeFloraRootName = "--- MINECRAFT BIOME FLORA ---";
        private static bool isRunning;
        private static bool triedThisSession;

        [InitializeOnLoadMethod]
        private static void AutoApplyOnceOnLoad()
        {
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorApplication.delayCall += TryAutoApply;
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            triedThisSession = false;
            EditorApplication.delayCall += TryAutoApply;
        }

        private static void TryAutoApply()
        {
            if (isRunning || triedThisSession || EditorApplication.isPlayingOrWillChangePlaymode) return;

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || !scene.name.Contains("SampleScene")) return;
            if (GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName) == null) return;

            bool hasFixedOasis = false;
            var oasisInner = GameObject.Find("Oasis_Desert_Inner");
            if (oasisInner != null && oasisInner.transform.position.y > 5f)
                hasFixedOasis = GameObject.Find("Oasis_Desert_West") != null && GameObject.Find("Oasis_Desert_South") != null;
            if (hasFixedOasis && EditorPrefs.GetBool(PrefKey, false))
            {
                if (!EditorPrefs.GetBool(TempleFixPrefKey, false))
                {
                    triedThisSession = true;
                    EditorPrefs.SetBool(TempleFixPrefKey, true);
                    var sandRockMat = SmoothMinecraftWorldSetupTool.GetOrCreateSandRockMaterial();
                    BuildDesertTemple(sandRockMat);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                return;
            }

            triedThisSession = true;
            UpgradeDesertInActiveScene(saveScene: true);
        }

        [MenuItem("Eldara/Dunia/Perluas Padang Pasir, Oasis & Unta", priority = 22)]
        public static void UpgradeDesertMenu()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Hentikan Play Mode", "Silakan keluar dari Play Mode terlebih dahulu.", "OK");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.name.Contains("SampleScene"))
            {
                string samplePath = "Assets/Scenes/SampleScene.unity";
                if (System.IO.File.Exists(samplePath))
                    EditorSceneManager.OpenScene(samplePath);
                else
                {
                    EditorUtility.DisplayDialog("Buka SampleScene", "Silakan buka SampleScene terlebih dahulu.", "OK");
                    return;
                }
            }

            UpgradeDesertInActiveScene(saveScene: true);
        }

        public static void UpgradeDesertInActiveScene(bool saveScene)
        {
            if (isRunning) return;
            isRunning = true;
            EditorPrefs.SetBool(PrefKey, true);

            try
            {
                var scene = SceneManager.GetActiveScene();
                if (!scene.IsValid() || !scene.isLoaded || !scene.name.Contains("SampleScene"))
                    return;

                var terrainRoot = GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName);
                int rebuiltChunkCount = 0;

                if (terrainRoot != null)
                {
                    EditorUtility.DisplayProgressBar("Memperluas Bioma Padang Pasir",
                        "Memperbarui terrain, gumuk pasir, & 5 cekungan Danau Oasis (cx 5..11, cz 0..6)...", 0.16f);
                    Material terrainMat = SmoothMinecraftWorldSetupTool.GetOrCreateSmoothTerrainMaterial();
                    var rebuiltChunks = SmoothMinecraftWorldGenerator.RebuildTerrainChunksRange(
                        terrainRoot, terrainMat, minCx: 5, maxCx: 11, minCz: 0, maxCz: 6);
                    PersistUpdatedChunkMeshesInPlace(rebuiltChunks);
                    rebuiltChunkCount = rebuiltChunks.Count;
                }

                EditorUtility.DisplayProgressBar("Memperluas Bioma Padang Pasir",
                    "Memasang air 5 Danau Oasis Gurun, ikan, teratai, & Samudra...", 0.36f);
                Material lakeWaterMat  = SmoothMinecraftWorldSetupTool.GetOrCreateWaterMaterial();
                Material oceanWaterMat = SmoothMinecraftWorldSetupTool.GetOrCreateOceanWaterMaterial();
                GameObject lakesRoot   = SmoothMinecraftWorldGenerator.BuildNaturalLakesVisuals(lakeWaterMat, oceanWaterMat);
                SmoothMinecraftWorldSetupTool.PersistWaterMeshesToAsset(lakesRoot);

                EditorUtility.DisplayProgressBar("Memperluas Bioma Padang Pasir",
                    "Membersihkan flora gurun lama & pohon yang masuk wilayah perluasan Desert...", 0.54f);
                int cleaned = ClearOldFloraInExpandedDesert();

                EditorUtility.DisplayProgressBar("Memperluas Bioma Padang Pasir",
                    "Menanam ratusan Kaktus Saguaro, Dead Bush, & Pohon Kurma di sekitar 5 Danau Oasis...", 0.72f);
                SmoothBiomePropsBuilder.ResetMeshCaches();
                var biomeMats   = SmoothBiomePropsBuilder.CreateOrLoadMaterials();
                var sandRockMat = SmoothMinecraftWorldSetupTool.GetOrCreateSandRockMaterial();
                var floraRoot   = GameObject.Find(BiomeFloraRootName) ?? new GameObject(BiomeFloraRootName);
                SmoothMinecraftWorldSetupTool.PopulateDedicatedDesertAndOasisPass(floraRoot.transform, biomeMats, sandRockMat);
                BuildDesertTemple(sandRockMat);

                EditorUtility.DisplayProgressBar("Memperluas Bioma Padang Pasir",
                    "Memunculkan ulang kawanan Unta Gurun HD di permukaan pasir & Oasis baru...", 0.86f);
                Physics.SyncTransforms();
                RespawnDesertCamelsOnUpdatedTerrain();

                var crd = Object.FindFirstObjectByType<ChunkRenderDistance>();
                if (crd != null)
                {
                    crd.PruneNullZones();
                    EditorUtility.SetDirty(crd);
                }

                EditorUtility.DisplayProgressBar("Memperluas Bioma Padang Pasir", "Menyimpan aset & SampleScene...", 0.94f);
                Physics.SyncTransforms();
                AssetDatabase.SaveAssets();
                if (saveScene)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }

                SceneView.RepaintAll();
                Debug.Log($"<color=#FFD260>✓ Bioma Padang Pasir &amp; 5 Danau Oasis Landai selesai diperbarui! ({rebuiltChunkCount} chunk terrain diperbarui, {cleaned} flora lama diganti, Pohon Kurma tepat di bibir air Oasis + ratusan Kaktus &amp; Dead Bush + kawanan Unta!)</color>");
            }
            finally
            {
                isRunning = false;
                EditorUtility.ClearProgressBar();
            }
        }

        private static void PersistUpdatedChunkMeshesInPlace(List<(string meshName, Mesh mesh, GameObject chunkGo)> rebuiltChunks)
        {
            if (rebuiltChunks == null || rebuiltChunks.Count == 0) return;

            var existingByName = new Dictionary<string, Mesh>();
            var allAssets = AssetDatabase.LoadAllAssetsAtPath(ChunksMeshP);
            if (allAssets != null)
            {
                for (int i = 0; i < allAssets.Length; i++)
                {
                    if (allAssets[i] is Mesh m && !string.IsNullOrEmpty(m.name))
                        existingByName[m.name] = m;
                }
            }

            bool hasMain = AssetDatabase.LoadMainAssetAtPath(ChunksMeshP) != null;

            for (int i = 0; i < rebuiltChunks.Count; i++)
            {
                var item = rebuiltChunks[i];
                if (item.mesh == null || item.chunkGo == null) continue;

                Mesh finalAssetMesh;
                if (existingByName.TryGetValue(item.meshName, out Mesh existingMesh) && existingMesh != null)
                {
                    EditorUtility.CopySerialized(item.mesh, existingMesh);
                    existingMesh.name = item.meshName;
                    EditorUtility.SetDirty(existingMesh);
                    Object.DestroyImmediate(item.mesh);
                    finalAssetMesh = existingMesh;
                }
                else
                {
                    item.mesh.name = item.meshName;
                    if (!hasMain)
                    {
                        AssetDatabase.CreateAsset(item.mesh, ChunksMeshP);
                        hasMain = true;
                    }
                    else
                    {
                        AssetDatabase.AddObjectToAsset(item.mesh, ChunksMeshP);
                    }
                    existingByName[item.meshName] = item.mesh;
                    finalAssetMesh = item.mesh;
                }

                var mf = item.chunkGo.GetComponent<MeshFilter>();
                if (mf != null) mf.sharedMesh = finalAssetMesh;
                var mc = item.chunkGo.GetComponent<MeshCollider>();
                if (mc != null)
                {
                    // Paksa PhysX memasak ulang MeshCollider agar tidak memakai geometri lama!
                    mc.sharedMesh = null;
                    mc.sharedMesh = finalAssetMesh;
                    mc.enabled = true;
                }
                EditorUtility.SetDirty(item.chunkGo);
            }
        }

        private static int ClearOldFloraInExpandedDesert()
        {
            int removed = 0;
            var toDestroy = new List<GameObject>();

            // 1. Bersihkan flora lama di --- MINECRAFT BIOME FLORA --- yang berada di Bioma Desert atau di dalam 5 Oasis baru
            var floraRoot = GameObject.Find(BiomeFloraRootName);
            if (floraRoot != null)
            {
                for (int c = 0; c < floraRoot.transform.childCount; c++)
                {
                    var chunk = floraRoot.transform.GetChild(c);
                    for (int i = 0; i < chunk.childCount; i++)
                    {
                        var child = chunk.GetChild(i);
                        if (child == null) continue;
                        Vector3 p = child.position;
                        if (SmoothMinecraftWorldGenerator.IsInsideFlatVillageCore(p.x, p.z)) continue;

                        bool inDesert = SmoothMinecraftWorldGenerator.ClassifyBiome(p.x, p.z) == SmoothMinecraftWorldGenerator.BiomeKind.Desert;
                        bool inNewOasis = IsInsideOrNearDesertOasis(p.x, p.z, 18f);
                        string n = child.name;
                        bool isDesertProp = n.Contains("DesertCactus") || n.Contains("DesertScrub") || n.Contains("Desert_DatePalm");

                        if (inDesert || inNewOasis || isDesertProp)
                        {
                            toDestroy.Add(child.gameObject);
                        }
                    }
                }
            }

            // 2. Bersihkan pohon/semak wilderness lama di luar perimeter desa (> 110m) yang kini masuk perluasan Desert
            string[] legacyTreeRoots = { "--- WILDERNESS ---", "--- VILLAGE SURROUNDING FOREST ---" };
            for (int r = 0; r < legacyTreeRoots.Length; r++)
            {
                var rootGo = GameObject.Find(legacyTreeRoots[r]);
                if (rootGo == null) continue;
                var allTr = rootGo.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < allTr.Length; i++)
                {
                    var tr = allTr[i];
                    if (tr == null || tr == rootGo.transform) continue;
                    string n = tr.name;
                    if (!(n.StartsWith("Realistic_") || n.Contains("_Tree") || n.Contains("Shrub") || n.Contains("Bush")))
                        continue;

                    Vector3 p = tr.position;
                    if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) <= 110f) continue;
                    if (SmoothMinecraftWorldGenerator.ClassifyBiome(p.x, p.z) == SmoothMinecraftWorldGenerator.BiomeKind.Desert)
                    {
                        toDestroy.Add(tr.gameObject);
                    }
                }
            }

            for (int i = 0; i < toDestroy.Count; i++)
            {
                if (toDestroy[i] != null)
                {
                    Object.DestroyImmediate(toDestroy[i]);
                    removed++;
                }
            }

            return removed;
        }

        private static void BuildDesertTemple(Material sandRockMat)
        {
            var old = GameObject.Find("Desert_Temple_HD");
            if (old != null) Object.DestroyImmediate(old);

            if (!TryFindDesertTemplePosition(out Vector3 center))
            {
                Debug.LogWarning("[EldaraDesertTemple] Tidak menemukan lokasi gurun yang aman untuk Desert Temple.");
                return;
            }

            var root = new GameObject("Desert_Temple_HD");
            root.transform.position = center;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Standard")
                         ?? Shader.Find("Legacy Shaders/Diffuse")
                         ?? Shader.Find("Diffuse");
            if (lit == null)
            {
                Debug.LogWarning("[EldaraDesertTemple] Shader Lit tidak tersedia.");
                return;
            }

            var sandstone = new Material(sandRockMat != null ? sandRockMat : new Material(lit))
            {
                name = "M_DesertTemple_Sandstone"
            };
            var sandstoneDark = new Material(sandstone) { name = "M_DesertTemple_Sandstone_Dark" };
            sandstoneDark.SetColor("_BaseColor", new Color(0.58f, 0.40f, 0.22f));
            sandstoneDark.color = new Color(0.58f, 0.40f, 0.22f);

            var sandstoneLight = new Material(sandstone) { name = "M_DesertTemple_Sandstone_Light" };
            sandstoneLight.SetColor("_BaseColor", new Color(0.98f, 0.82f, 0.52f));
            sandstoneLight.color = new Color(0.98f, 0.82f, 0.52f);

            var runeMat = new Material(lit);
            runeMat.name = "M_DesertTemple_Rune";
            runeMat.SetColor("_BaseColor", new Color(0.95f, 0.62f, 0.12f));
            runeMat.color = new Color(0.95f, 0.62f, 0.12f);
            runeMat.EnableKeyword("_EMISSION");
            if (runeMat.HasProperty("_EmissionColor")) runeMat.SetColor("_EmissionColor", new Color(1f, 0.55f, 0.08f) * 2.5f);

            var voidMat = new Material(lit);
            voidMat.name = "M_DesertTemple_Void";
            voidMat.SetColor("_BaseColor", new Color(0.025f, 0.018f, 0.012f));
            voidMat.color = new Color(0.025f, 0.018f, 0.012f);

            // Pondasi & teras melingkar berbentuk cincin berlubang di tengah (innerRadius = 5.45f)
            // agar visual & collider tidak menutupi lubang tangga menuju basement!
            BuildDesertTempleRingFloor(root.transform, "Temple_Foundation_Ring", 30f, 5.45f, -4.5f, 5.2f, sandstoneDark);
            BuildDesertTempleRingFloor(root.transform, "Temple_Plaza_Ring", 29f, 5.45f, 0.8f, 1.6f, sandstoneDark);
            BuildDesertTempleRingFloor(root.transform, "Temple_Middle_Tier_Ring", 21f, 5.45f, 2.2f, 2.8f, sandstone);
            BuildDesertTempleRingFloor(root.transform, "Temple_Upper_Tier_Ring", 14f, 5.45f, 4.5f, 2.0f, sandstoneLight);

            // Lantai utama berbentuk cincin, menyisakan lubang tengah untuk tangga ke basement.
            BuildDesertTempleRingFloor(root.transform, "Temple_Main_Hall_Floor_Ring", 15f, 5.4f, 5.8f, 0.8f, sandstoneDark);

            // Dinding melingkar berongga (18 segmen) dengan bukaan pintu lebar di sisi depan (-Z)
            const int wallSegments = 20;
            const float wallRadius = 14.5f;
            for (int i = 0; i < wallSegments; i++)
            {
                float ang = (i / (float)wallSegments) * Mathf.PI * 2f;
                float wx = Mathf.Sin(ang) * wallRadius;
                float wz = 1f + Mathf.Cos(ang) * wallRadius;
                // Sisakan celah pintu masuk lebar (~7m) di sisi depan (-Z) agar pemain leluasa berjalan masuk
                if (wz < -11.0f && Mathf.Abs(wx) < 5.0f) continue;

                DesertTemplePart(root.transform, "Temple_Main_Wall_" + i.ToString("D2"), PrimitiveType.Cube,
                    new Vector3(wx, 11.4f, wz), new Vector3(4.85f, 10.2f, 1.85f),
                    Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 0f), (i % 2 == 0) ? sandstone : sandstoneLight, true);
            }

            // 8 Altar Misi Relik Kuno berhias emas & kristal berputar mengelilingi sisi dalam Kuil Gurun
            var goldRelicMat = new Material(lit) { name = "M_DesertTemple_RelicGold" };
            goldRelicMat.SetColor("_BaseColor", new Color(0.92f, 0.72f, 0.22f));
            goldRelicMat.color = new Color(0.92f, 0.72f, 0.22f);
            if (goldRelicMat.HasProperty("_Metallic")) goldRelicMat.SetFloat("_Metallic", 0.85f);
            if (goldRelicMat.HasProperty("_Smoothness")) goldRelicMat.SetFloat("_Smoothness", 0.78f);

            string[] relicTitles =
            {
                "Relik Matahari Gurun",
                "Relik Badai Pasir",
                "Relik Oasis Abadi",
                "Relik Fajar Emas",
                "Relik Penjaga Firaun",
                "Relik Bintang Selatan",
                "Relik Angin Kuno",
                "Relik Mahkota Eldara"
            };
            bool[] isTrueRelicFlags = { true, false, false, true, false, true, false, false };
            Color[] relicColors =
            {
                new Color(1.00f, 0.78f, 0.16f), // 0: Relik Asli (Emas Murni)
                new Color(0.24f, 0.88f, 0.96f), // 1: Palsu (Cyan)
                new Color(0.84f, 0.36f, 1.00f), // 2: Palsu (Ungu)
                new Color(1.00f, 0.78f, 0.16f), // 3: Relik Asli (Emas Murni)
                new Color(0.28f, 0.92f, 0.68f), // 4: Palsu (Zamrud)
                new Color(1.00f, 0.78f, 0.16f), // 5: Relik Asli (Emas Murni)
                new Color(0.32f, 0.76f, 1.00f), // 6: Palsu (Biru)
                new Color(0.94f, 0.36f, 0.82f)  // 7: Palsu (Magenta)
            };
            float[] shrineAnglesDeg = { -138f, -100f, -62f, -22f, 22f, 62f, 100f, 138f };
            const float shrineRingRadius = 11.4f;
            const float hallFloorTopY = 6.6f;

            for (int s = 0; s < shrineAnglesDeg.Length; s++)
            {
                float rad = shrineAnglesDeg[s] * Mathf.Deg2Rad;
                float sx = Mathf.Sin(rad) * shrineRingRadius;
                float sz = 0.8f + Mathf.Cos(rad) * shrineRingRadius;

                var cMat = new Material(lit) { name = "M_DesertRelic_Crystal_" + s };
                cMat.SetColor("_BaseColor", relicColors[s]);
                cMat.color = relicColors[s];
                if (cMat.HasProperty("_Smoothness")) cMat.SetFloat("_Smoothness", 0.90f);
                cMat.EnableKeyword("_EMISSION");
                if (cMat.HasProperty("_EmissionColor")) cMat.SetColor("_EmissionColor", relicColors[s] * 2.2f);

                var shrineGo = new GameObject($"Temple_Relic_Shrine_{s + 1:D2}");
                shrineGo.transform.SetParent(root.transform, false);
                shrineGo.transform.localPosition = new Vector3(sx, hallFloorTopY, sz);
                Vector3 toCenter = new Vector3(-sx, 0f, 0.8f - sz);
                if (toCenter.sqrMagnitude > 0.01f)
                    shrineGo.transform.localRotation = Quaternion.LookRotation(toCenter.normalized, Vector3.up);

                var shrine = shrineGo.AddComponent<DesertTempleRelicShrine>();
                shrine.BuildShrineVisuals(s, relicTitles[s], isTrueRelicFlags[s], relicColors[s],
                    sandstone, sandstoneDark, sandstoneLight, goldRelicMat, cMat, addPointLight: (s % 2 == 0));
                EditorUtility.SetDirty(shrineGo);
            }

            // Segel Batu Kuno penutup lubang tengah menuju Ruang Bawah Tanah (terbuka saat 3 Relik Asli diambil)
            var sealGo = new GameObject("Temple_Shaft_Seal");
            sealGo.transform.SetParent(root.transform, false);
            sealGo.transform.localPosition = new Vector3(0f, 6.58f, 0f);
            var sealComp = sealGo.AddComponent<DesertTempleShaftSeal>();
            sealComp.BuildSealVisuals(sandstoneDark, sandstoneLight, goldRelicMat, runeMat);
            EditorUtility.SetDirty(sealGo);

            for (int p = 0; p < 4; p++)
            {
                float pAng = p * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                DesertTemplePart(root.transform, "Temple_Interior_Pillar_" + p, PrimitiveType.Cylinder,
                    new Vector3(Mathf.Cos(pAng) * 7.8f, 11.4f, 1f + Mathf.Sin(pAng) * 7.8f),
                    new Vector3(1.45f, 5.0f, 1.45f), Quaternion.identity, sandstoneDark, true);
            }

            // Kubah atap di atas ruang utama (tanpa SphereCollider raksasa yang menghalangi pintu masuk)
            DesertTemplePart(root.transform, "Temple_Dome", PrimitiveType.Sphere,
                new Vector3(0f, 17.2f, 1f), new Vector3(32f, 10.5f, 32f), Quaternion.identity, sandstoneLight, false);
            DesertTemplePart(root.transform, "Temple_Dome_Crown", PrimitiveType.Sphere,
                new Vector3(0f, 22.4f, 1f), new Vector3(12f, 5.5f, 12f), Quaternion.identity, sandstoneDark, false);

            // Bingkai lengkung pintu masuk terbuka (tanpa blocker hitam)
            DesertTemplePart(root.transform, "Temple_Door_Lintel", PrimitiveType.Cube,
                new Vector3(0f, 13.8f, -13.6f), new Vector3(8.4f, 2.4f, 2.2f), Quaternion.identity, sandstoneDark, true);

            foreach (float sx in new[] { -1f, 1f })
            {
                DesertTemplePart(root.transform, "Temple_Entrance_Column_" + (sx < 0f ? "L" : "R"), PrimitiveType.Cylinder,
                    new Vector3(sx * 4.6f, 9.8f, -13.8f), new Vector3(2.0f, 5.2f, 2.0f), Quaternion.identity, sandstoneLight, true);
                DesertTemplePart(root.transform, "Temple_Obelisk_" + (sx < 0f ? "L" : "R"), PrimitiveType.Cylinder,
                    new Vector3(sx * 17f, 9f, -12f), new Vector3(2f, 12f, 2f), Quaternion.identity, sandstoneDark, true);
                DesertTemplePart(root.transform, "Temple_Obelisk_Tip_" + (sx < 0f ? "L" : "R"), PrimitiveType.Sphere,
                    new Vector3(sx * 17f, 15.8f, -12f), new Vector3(2.8f, 2.8f, 2.8f), Quaternion.identity, sandstoneLight, false);
            }

            // Lengkungan batu melengkung di atas pintu terbuka.
            for (int i = 0; i <= 10; i++)
            {
                float a = i / 10f * Mathf.PI;
                float x = Mathf.Cos(a) * 5.2f;
                float y = 13.0f + Mathf.Sin(a) * 4.4f;
                float yaw = Mathf.Lerp(-90f, 90f, i / 10f);
                DesertTemplePart(root.transform, "Temple_Arch_Stone_" + i.ToString("D2"), PrimitiveType.Capsule,
                    new Vector3(x, y, -13.9f), new Vector3(1.05f, 2.2f, 1.05f),
                    Quaternion.Euler(0f, 0f, yaw), (i % 2 == 0) ? sandstoneLight : sandstone, true);
            }

            // Empat patung penjaga sphinx bergaya Eldara dan obor rune.
            for (int i = 0; i < 4; i++)
            {
                float ang = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                float x = Mathf.Cos(ang) * 23f;
                float z = Mathf.Sin(ang) * 23f;
                DesertTemplePart(root.transform, "Temple_Guardian_Base_" + i, PrimitiveType.Cylinder,
                    new Vector3(x, 3f, z), new Vector3(5f, 3f, 5f), Quaternion.identity, sandstoneDark, true);
                DesertTemplePart(root.transform, "Temple_Guardian_" + i, PrimitiveType.Capsule,
                    new Vector3(x, 7f, z), new Vector3(3.2f, 6.5f, 3.2f),
                    Quaternion.Euler(0f, Mathf.Atan2(-x, -z) * Mathf.Rad2Deg, 0f), sandstoneLight, true);
                DesertTemplePart(root.transform, "Temple_Guardian_Eye_" + i, PrimitiveType.Sphere,
                    new Vector3(x, 8.8f, z - 1.25f), new Vector3(0.55f, 0.55f, 0.55f), Quaternion.identity, runeMat, false);
            }

            // Ornamen rune melingkar dan pilar-pilar kecil di dinding luar.
            for (int i = 0; i < 18; i++)
            {
                float ang = i / 18f * Mathf.PI * 2f;
                float rx = Mathf.Sin(ang) * 15.6f;
                float rz = 1f + Mathf.Cos(ang) * 15.6f;
                if (rz < -11.5f && Mathf.Abs(rx) < 3.8f) continue;
                DesertTemplePart(root.transform, "Temple_Wall_Rune_" + i, PrimitiveType.Sphere,
                    new Vector3(rx, 10.5f + Mathf.Sin(ang * 2f) * 0.9f, rz),
                    new Vector3(0.65f, 0.65f, 0.65f), Quaternion.identity, runeMat, false);
            }

            // Tangga menanjak solid dari permukaan pasir luar (z = -33, y = -0.2) naik rapi menuju pintu masuk kuil (z = -14, y = 6.5)
            for (int i = 0; i < 18; i++)
            {
                float tStep = i / 17f;
                float z = Mathf.Lerp(-33.5f, -14.2f, tStep);
                float y = Mathf.Lerp(-0.35f, 6.45f, tStep);
                float width = Mathf.Lerp(9.4f, 6.4f, tStep);
                DesertTemplePart(root.transform, "Temple_Entrance_Step_" + i, PrimitiveType.Cube,
                    new Vector3(0f, y, z), new Vector3(width, 0.85f, 1.45f),
                    Quaternion.identity, i % 2 == 0 ? sandstone : sandstoneLight, true);
            }

            var interiorLightGo = new GameObject("Temple_Interior_Light");
            interiorLightGo.transform.SetParent(root.transform, false);
            interiorLightGo.transform.localPosition = new Vector3(0f, 12.2f, 1.5f);
            var intLight = interiorLightGo.AddComponent<Light>();
            intLight.type = LightType.Point;
            intLight.range = 28f;
            intLight.intensity = 4.2f;
            intLight.color = new Color(1f, 0.72f, 0.30f);

            var glow = new GameObject("Temple_Rune_Light");
            glow.transform.SetParent(root.transform, false);
            glow.transform.localPosition = new Vector3(0f, 10f, -16.5f);
            var light = glow.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 24f;
            light.intensity = 3.2f;
            light.color = new Color(1f, 0.58f, 0.15f);
            light.shadows = LightShadows.Soft;

            BuildDesertTempleBasement(root.transform, center, sandstone, sandstoneDark, sandstoneLight, runeMat);

            Debug.Log("<color=#FFD260>[EldaraDesertTemple] Desert Temple HD organik telah dipasang di biome Desert.</color>");
        }

        private static void BuildDesertTempleBasement(Transform templeRoot, Vector3 center,
            Material sandstone, Material sandstoneDark, Material sandstoneLight, Material runeMat)
        {
            const float entryZ = 0f;
            const float floorY = -25f;
            const float floorTopY = floorY + 0.7f; // Cylinder scale.y = 0.7f => tinggi 1.4f, permukaan atas = -24.3f
            const float ceilingY = -12.4f;
            const float stairBottomY = -24.0f;
            const float surfaceLocalY = 6.55f;
            const float chamberRadius = 26f;

            if (!TryCutTerrainForTempleShaft(center.x, center.z, 5.5f))
            {
                Debug.LogWarning("[EldaraDesertTemple] Shaft basement gagal memotong terrain; ruang bawah tanah tidak dipasang.");
                return;
            }

            var basement = new GameObject("Temple_Basement");
            basement.transform.SetParent(templeRoot, false);

            // Curb rendah menandai pintu masuk shaft dan melindungi bibir lubang.
            for (int i = 0; i < 20; i++)
            {
                float angle = i / 20f * Mathf.PI * 2f;
                float x = Mathf.Cos(angle) * 5.7f;
                float z = entryZ + Mathf.Sin(angle) * 5.7f;
                DesertTemplePart(basement.transform, "Basement_Entry_Curb_" + i, PrimitiveType.Capsule,
                    new Vector3(x, surfaceLocalY + 0.25f, z), new Vector3(1.0f, 0.38f, 1.0f),
                    Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f), sandstoneLight, true);
            }

            // Dinding tabung tertutup di sekeliling lubang tangga spiral (y = +7.1 turun ke -12.7) agar tidak jatuh ke void
            const int shaftSegs = 16;
            for (int i = 0; i < shaftSegs; i++)
            {
                float ang = i / (float)shaftSegs * Mathf.PI * 2f;
                float sx = Mathf.Sin(ang) * 5.65f;
                float sz = entryZ + Mathf.Cos(ang) * 5.65f;
                DesertTemplePart(basement.transform, "Basement_Shaft_Wall_" + i.ToString("D2"), PrimitiveType.Cube,
                    new Vector3(sx, -2.8f, sz), new Vector3(2.5f, 19.8f, 0.85f),
                    Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 0f), (i % 2 == 0) ? sandstone : sandstoneDark, true);
            }

            // Pencahayaan hangat di dalam lorong tangga spiral
            for (int l = 0; l < 2; l++)
            {
                var slGo = new GameObject("Basement_Shaft_Light_" + l);
                slGo.transform.SetParent(basement.transform, false);
                slGo.transform.localPosition = new Vector3(0f, l == 0 ? 1.5f : -7.2f, entryZ);
                var sl = slGo.AddComponent<Light>();
                sl.type = LightType.Point;
                sl.range = 18f;
                sl.intensity = 3.2f;
                sl.color = new Color(1f, 0.65f, 0.24f);
                sl.shadows = LightShadows.None;
            }

            // Tangga berpilin datar & lebar turun mulus ke dasar aula bawah tanah yang luas.
            const int stairCount = 60;
            for (int i = 0; i < stairCount; i++)
            {
                float t = i / (float)(stairCount - 1);
                float angle = t * Mathf.PI * 7.5f;
                float radius = Mathf.Lerp(3.75f, 1.35f, t);
                float y = Mathf.Lerp(surfaceLocalY - 0.18f, stairBottomY, t);
                float x = Mathf.Cos(angle) * radius;
                float z = entryZ + Mathf.Sin(angle) * radius;
                DesertTemplePart(basement.transform, "Basement_Spiral_Step_" + i.ToString("D2"), PrimitiveType.Cube,
                    new Vector3(x, y, z), new Vector3(2.85f, 0.42f, 1.55f),
                    Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f), i % 4 == 0 ? sandstoneLight : sandstoneDark, true);
            }

            // Aula bawah tanah luas berdiameter 52m (radius 26m, 40 sisi tertutup rapat, plafon tinggi 11.2m).
            DesertTemplePart(basement.transform, "Basement_Chamber_Floor", PrimitiveType.Cylinder,
                new Vector3(0f, floorY, 0f), new Vector3(54f, 0.7f, 54f), Quaternion.identity, sandstoneDark, true);
            BuildDesertTempleRingFloor(basement.transform, "Basement_Chamber_Ceiling_Ring", 27.2f, 5.2f, ceilingY, 0.65f, sandstone);

            // Cincin lantai hias di tengah aula (landing plaza tangga spiral)
            DesertTemplePart(basement.transform, "Basement_Center_Plaza_Ring", PrimitiveType.Cylinder,
                new Vector3(0f, floorTopY + 0.04f, 0f), new Vector3(14.5f, 0.06f, 14.5f), Quaternion.identity, sandstoneLight, true);

            const int wallSegments = 40;
            for (int i = 0; i < wallSegments; i++)
            {
                float angle = i / (float)wallSegments * Mathf.PI * 2f;
                float x = Mathf.Sin(angle) * chamberRadius;
                float z = Mathf.Cos(angle) * chamberRadius;
                DesertTemplePart(basement.transform, "Basement_Chamber_Wall_" + i.ToString("D2"), PrimitiveType.Cube,
                    new Vector3(x, -18.7f, z), new Vector3(4.65f, 13.6f, 1.65f),
                    Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f), i % 3 == 0 ? sandstoneLight : sandstone, true);
            }

            // Barisan pilar dalam (8 pilar, radius 11.5m) membentuk koridor megah mengelilingi pusat tangga
            for (int i = 0; i < 8; i++)
            {
                float angle = (i + 0.5f) / 8f * Mathf.PI * 2f;
                float px = Mathf.Cos(angle) * 11.5f;
                float pz = Mathf.Sin(angle) * 11.5f;
                DesertTemplePart(basement.transform, "Basement_InnerPillar_Base_" + i, PrimitiveType.Cylinder,
                    new Vector3(px, floorTopY + 0.35f, pz), new Vector3(2.2f, 0.35f, 2.2f), Quaternion.identity, sandstoneLight, true);
                DesertTemplePart(basement.transform, "Basement_Pillar_" + i, PrimitiveType.Cylinder,
                    new Vector3(px, -18.7f, pz), new Vector3(1.45f, 5.75f, 1.45f), Quaternion.identity,
                    i % 2 == 0 ? sandstoneDark : sandstoneLight, true);
                DesertTemplePart(basement.transform, "Basement_InnerPillar_Cap_" + i, PrimitiveType.Cylinder,
                    new Vector3(px, ceilingY - 0.95f, pz), new Vector3(2.3f, 0.35f, 2.3f), Quaternion.identity, sandstoneLight, true);

                var torch = new GameObject("Basement_Torch_Light_" + i);
                torch.transform.SetParent(basement.transform, false);
                torch.transform.localPosition = new Vector3(Mathf.Cos(angle) * 12.8f, floorTopY + 5.6f, Mathf.Sin(angle) * 12.8f);
                var torchLight = torch.AddComponent<Light>();
                torchLight.type = LightType.Point;
                torchLight.range = 19f;
                torchLight.intensity = 2.15f;
                torchLight.color = new Color(1f, 0.58f, 0.24f);
                torchLight.shadows = LightShadows.None;
            }

            // Barisan pilar luar (12 pilar, radius 21.8m) & anglo obor dinding agar aula luas tetap terang hangat
            for (int i = 0; i < 12; i++)
            {
                float angle = (i + 0.5f) / 12f * Mathf.PI * 2f;
                float ox = Mathf.Cos(angle) * 21.8f;
                float oz = Mathf.Sin(angle) * 21.8f;
                DesertTemplePart(basement.transform, "Basement_OuterPillar_" + i, PrimitiveType.Cylinder,
                    new Vector3(ox, -18.7f, oz), new Vector3(1.65f, 5.75f, 1.65f), Quaternion.identity,
                    i % 2 == 0 ? sandstone : sandstoneDark, true);

                if (i % 2 == 0)
                {
                    float bx = Mathf.Cos(angle) * 23.6f;
                    float bz = Mathf.Sin(angle) * 23.6f;
                    DesertTemplePart(basement.transform, "Basement_Brazier_Stand_" + i, PrimitiveType.Cylinder,
                        new Vector3(bx, floorTopY + 0.85f, bz), new Vector3(1.1f, 0.85f, 1.1f), Quaternion.identity, sandstoneDark, true);
                    DesertTemplePart(basement.transform, "Basement_Brazier_Flame_" + i, PrimitiveType.Sphere,
                        new Vector3(bx, floorTopY + 2.0f, bz), new Vector3(0.7f, 0.9f, 0.7f), Quaternion.identity, runeMat, false);

                    var outerLightGo = new GameObject("Basement_OuterBrazier_Light_" + i);
                    outerLightGo.transform.SetParent(basement.transform, false);
                    outerLightGo.transform.localPosition = new Vector3(bx, floorTopY + 3.2f, bz);
                    var outerLight = outerLightGo.AddComponent<Light>();
                    outerLight.type = LightType.Point;
                    outerLight.range = 20f;
                    outerLight.intensity = 1.95f;
                    outerLight.color = new Color(1f, 0.55f, 0.20f);
                    outerLight.shadows = LightShadows.None;
                }
            }

            // Podium Utama Utara: Altar Relik Agung (dipindah dari bawah tangga agar area turun lega & megah)
            const float northZ = 18.2f;
            DesertTemplePart(basement.transform, "Basement_North_Dais_Lower", PrimitiveType.Cube,
                new Vector3(0f, floorTopY + 0.28f, northZ), new Vector3(11.5f, 0.56f, 8.5f), Quaternion.identity, sandstone, true);
            DesertTemplePart(basement.transform, "Basement_North_Dais_Upper", PrimitiveType.Cube,
                new Vector3(0f, floorTopY + 0.74f, northZ + 0.8f), new Vector3(8.5f, 0.42f, 6.2f), Quaternion.identity, sandstoneLight, true);
            DesertTemplePart(basement.transform, "Basement_Altar_Base", PrimitiveType.Cylinder,
                new Vector3(0f, floorTopY + 1.35f, northZ + 1.2f), new Vector3(4.8f, 0.45f, 4.8f), Quaternion.identity, sandstoneLight, true);
            DesertTemplePart(basement.transform, "Basement_Altar_Core", PrimitiveType.Cylinder,
                new Vector3(0f, floorTopY + 2.75f, northZ + 1.2f), new Vector3(2.4f, 1.35f, 2.4f), Quaternion.identity, sandstoneDark, true);
            DesertTemplePart(basement.transform, "Basement_Relic", PrimitiveType.Sphere,
                new Vector3(0f, floorTopY + 4.9f, northZ + 1.2f), new Vector3(1.85f, 2.2f, 1.85f), Quaternion.identity, runeMat, false);

            // Dua obelisk pengawal altar utama
            for (int side = -1; side <= 1; side += 2)
            {
                DesertTemplePart(basement.transform, side < 0 ? "Basement_Obelisk_West" : "Basement_Obelisk_East", PrimitiveType.Cube,
                    new Vector3(side * 4.6f, floorTopY + 3.8f, northZ - 1.2f), new Vector3(1.25f, 7.0f, 1.25f),
                    Quaternion.identity, sandstoneDark, true);
                DesertTemplePart(basement.transform, side < 0 ? "Basement_Obelisk_Gem_W" : "Basement_Obelisk_Gem_E", PrimitiveType.Sphere,
                    new Vector3(side * 4.6f, floorTopY + 7.6f, northZ - 1.2f), new Vector3(0.85f, 1.05f, 0.85f),
                    Quaternion.identity, runeMat, false);
            }

            // 3 Sayap Ruangan Tambahan (Timur, Barat, Selatan) dengan podium batu & peti/monumen kuno
            Vector3[] wingCenters =
            {
                new Vector3(18.5f, 0f, 0f),
                new Vector3(-18.5f, 0f, 0f),
                new Vector3(0f, 0f, -18.5f)
            };
            string[] wingNames = { "EastVault", "WestVault", "SouthSanctuary" };
            for (int w = 0; w < wingCenters.Length; w++)
            {
                Vector3 wc = wingCenters[w];
                float yaw = w == 0 ? -90f : (w == 1 ? 90f : 0f);
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);

                DesertTemplePart(basement.transform, "Basement_" + wingNames[w] + "_Dais", PrimitiveType.Cube,
                    new Vector3(wc.x, floorTopY + 0.25f, wc.z), new Vector3(8.5f, 0.5f, 6.2f), rot, sandstone, true);

                // Peti/sarkofagus batu kuno di tengah podium sayap
                DesertTemplePart(basement.transform, "Basement_" + wingNames[w] + "_ChestBase", PrimitiveType.Cube,
                    new Vector3(wc.x, floorTopY + 1.05f, wc.z), new Vector3(3.2f, 1.15f, 1.85f), rot, sandstoneDark, true);
                DesertTemplePart(basement.transform, "Basement_" + wingNames[w] + "_ChestLid", PrimitiveType.Cube,
                    new Vector3(wc.x, floorTopY + 1.75f, wc.z), new Vector3(3.4f, 0.32f, 2.0f), rot, sandstoneLight, true);
                DesertTemplePart(basement.transform, "Basement_" + wingNames[w] + "_Gem", PrimitiveType.Sphere,
                    new Vector3(wc.x, floorTopY + 2.35f, wc.z), new Vector3(0.55f, 0.65f, 0.55f), Quaternion.identity, runeMat, false);
            }

            var relicLightObject = new GameObject("Basement_Relic_Light");
            relicLightObject.transform.SetParent(basement.transform, false);
            relicLightObject.transform.localPosition = new Vector3(0f, floorTopY + 5.2f, northZ + 0.6f);
            var relicLight = relicLightObject.AddComponent<Light>();
            relicLight.type = LightType.Point;
            relicLight.range = 28f;
            relicLight.intensity = 4.2f;
            relicLight.color = new Color(1f, 0.63f, 0.18f);
            relicLight.shadows = LightShadows.Soft;
        }

        private static void BuildDesertTempleRingFloor(Transform parent, string name,
            float outerRadius, float innerRadius, float centerY, float thickness, Material material)
        {
            const int segments = 64;
            float outer = outerRadius;
            float inner = innerRadius;
            float topY = centerY + thickness;
            float bottomY = centerY - thickness;
            var vertices = new Vector3[segments * 8];
            var triangles = new int[segments * 24];
            int vertex = 0;
            int triangle = 0;

            for (int i = 0; i < segments; i++)
            {
                float a0 = i / (float)segments * Mathf.PI * 2f;
                float a1 = (i + 1) / (float)segments * Mathf.PI * 2f;
                Vector3 o0t = new Vector3(Mathf.Cos(a0) * outer, topY, Mathf.Sin(a0) * outer);
                Vector3 o1t = new Vector3(Mathf.Cos(a1) * outer, topY, Mathf.Sin(a1) * outer);
                Vector3 i0t = new Vector3(Mathf.Cos(a0) * inner, topY, Mathf.Sin(a0) * inner);
                Vector3 i1t = new Vector3(Mathf.Cos(a1) * inner, topY, Mathf.Sin(a1) * inner);
                Vector3 o0b = new Vector3(o0t.x, bottomY, o0t.z);
                Vector3 o1b = new Vector3(o1t.x, bottomY, o1t.z);
                Vector3 i0b = new Vector3(i0t.x, bottomY, i0t.z);
                Vector3 i1b = new Vector3(i1t.x, bottomY, i1t.z);

                vertices[vertex] = o0t; vertices[vertex + 1] = o1t;
                vertices[vertex + 2] = i1t; vertices[vertex + 3] = i0t;
                vertices[vertex + 4] = o0b; vertices[vertex + 5] = o1b;
                vertices[vertex + 6] = i1b; vertices[vertex + 7] = i0b;

                int[] face = { 0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 4, 5, 0, 5, 1, 3, 2, 6, 3, 6, 7 };
                for (int f = 0; f < face.Length; f++) triangles[triangle++] = vertex + face[f];
                vertex += 8;
            }

            var mesh = new Mesh { name = name + "_Mesh" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static bool TryCutTerrainForTempleShaft(float worldX, float worldZ, float radius)
        {
            var terrainRoot = GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName);
            if (terrainRoot == null) return false;

            float chunkSpan = SmoothMinecraftWorldGenerator.WorldHalfSize * 2f / SmoothMinecraftWorldGenerator.ChunksPerAxis;
            int cx = Mathf.Clamp(Mathf.FloorToInt((worldX + SmoothMinecraftWorldGenerator.WorldHalfSize) / chunkSpan), 0, SmoothMinecraftWorldGenerator.ChunksPerAxis - 1);
            int cz = Mathf.Clamp(Mathf.FloorToInt((worldZ + SmoothMinecraftWorldGenerator.WorldHalfSize) / chunkSpan), 0, SmoothMinecraftWorldGenerator.ChunksPerAxis - 1);
            var chunk = terrainRoot.transform.Find($"TerrainChunk_{cx}_{cz}");
            if (chunk == null) return false;

            var filter = chunk.GetComponent<MeshFilter>();
            var collider = chunk.GetComponent<MeshCollider>();
            if (filter == null || filter.sharedMesh == null || collider == null) return false;

            string originalAssetPath = $"Assets/_Project/Art/Environment/Underground/Mesh_DesertTempleShaft_Original_TerrainChunk_{cx}_{cz}.asset";
            Mesh originalMesh = AssetDatabase.LoadAssetAtPath<Mesh>(originalAssetPath);
            if (originalMesh == null)
            {
                originalMesh = Object.Instantiate(filter.sharedMesh);
                originalMesh.name = $"Mesh_DesertTempleShaft_Original_TerrainChunk_{cx}_{cz}";
                if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/Environment/Underground"))
                {
                    System.IO.Directory.CreateDirectory("Assets/_Project/Art/Environment/Underground");
                    AssetDatabase.Refresh();
                }
                AssetDatabase.CreateAsset(originalMesh, originalAssetPath);
            }

            var cutMesh = Object.Instantiate(originalMesh);
            cutMesh.name = $"Mesh_DesertTempleShaft_TerrainChunk_{cx}_{cz}";
            Vector3 localOpening = chunk.InverseTransformPoint(new Vector3(worldX, 0f, worldZ));
            Vector2 openXZ = new Vector2(localOpening.x, localOpening.z);
            float cutRadius = radius + 1.6f;
            float cutRadiusSqr = cutRadius * cutRadius;
            int removedTriangles = 0;
            Vector3[] vertices = cutMesh.vertices;

            for (int sub = 0; sub < cutMesh.subMeshCount; sub++)
            {
                int[] triangles = cutMesh.GetTriangles(sub);
                var kept = new List<int>(triangles.Length);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = vertices[triangles[i]];
                    Vector3 b = vertices[triangles[i + 1]];
                    Vector3 c = vertices[triangles[i + 2]];
                    Vector2 va = new Vector2(a.x, a.z);
                    Vector2 vb = new Vector2(b.x, b.z);
                    Vector2 vc = new Vector2(c.x, c.z);
                    Vector2 centroid = (va + vb + vc) / 3f;
                    if ((centroid - openXZ).sqrMagnitude < cutRadiusSqr ||
                        (va - openXZ).sqrMagnitude < cutRadiusSqr ||
                        (vb - openXZ).sqrMagnitude < cutRadiusSqr ||
                        (vc - openXZ).sqrMagnitude < cutRadiusSqr)
                    {
                        removedTriangles++;
                        continue;
                    }
                    kept.Add(triangles[i]);
                    kept.Add(triangles[i + 1]);
                    kept.Add(triangles[i + 2]);
                }
                cutMesh.SetTriangles(kept, sub, false);
            }

            cutMesh.RecalculateBounds();

            if (removedTriangles == 0)
            {
                Object.DestroyImmediate(cutMesh);
                return false;
            }

            string assetPath = $"Assets/_Project/Art/Environment/Underground/{cutMesh.name}.asset";
            Mesh finalMesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (finalMesh != null)
            {
                finalMesh.Clear();
                EditorUtility.CopySerialized(cutMesh, finalMesh);
                Object.DestroyImmediate(cutMesh);
                EditorUtility.SetDirty(finalMesh);
            }
            else
            {
                AssetDatabase.CreateAsset(cutMesh, assetPath);
                finalMesh = cutMesh;
            }
            AssetDatabase.SaveAssets();

            // Nonaktifkan BatchingStatic pada chunk yang dipotong agar lubang tangga tidak tertutup static batch lama
            var flags = GameObjectUtility.GetStaticEditorFlags(chunk.gameObject);
            if ((flags & StaticEditorFlags.BatchingStatic) != 0)
                GameObjectUtility.SetStaticEditorFlags(chunk.gameObject, flags & ~StaticEditorFlags.BatchingStatic);

            filter.sharedMesh = finalMesh;
            collider.sharedMesh = null;
            collider.sharedMesh = finalMesh;
            EditorUtility.SetDirty(filter);
            EditorUtility.SetDirty(collider);
            EditorUtility.SetDirty(chunk.gameObject);
            return true;
        }

        private static bool TryFindDesertTemplePosition(out Vector3 position)
        {
            Vector2[] candidates =
            {
                new Vector2(430f, -360f), new Vector2(510f, -330f),
                new Vector2(390f, -430f), new Vector2(570f, -400f),
                new Vector2(340f, -500f), new Vector2(470f, -520f)
            };

            Vector3 bestPos = Vector3.zero;
            float bestSpread = float.MaxValue;
            bool foundAny = false;

            for (int i = 0; i < candidates.Length; i++)
            {
                Vector2 p = candidates[i];
                if (SmoothMinecraftWorldGenerator.ClassifyBiome(p.x, p.y) != SmoothMinecraftWorldGenerator.BiomeKind.Desert) continue;
                if (SmoothMinecraftWorldGenerator.IsInsideNaturalLakeWater(p.x, p.y, 32f)) continue;
                if (IsInsideOrNearDesertOasis(p.x, p.y, 38f)) continue;

                SmoothMinecraftWorldGenerator.SampleMeshSurface(p.x, p.y, out float centerY, out Vector3 normal);
                if (centerY < 4f || normal.y < 0.68f) continue;

                // Cek kontur 8 titik sekeliling plaza agar tidak diletakkan di tebing curam & jangkar Y pada titik terendah
                float minY = centerY;
                float maxY = centerY;
                for (int k = 0; k < 8; k++)
                {
                    float ang = k * Mathf.PI * 0.25f;
                    float sx = p.x + Mathf.Cos(ang) * 26f;
                    float sz = p.y + Mathf.Sin(ang) * 26f;
                    float sy = SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(sx, sz);
                    if (sy < minY) minY = sy;
                    if (sy > maxY) maxY = sy;
                }
                float frontStepY = SmoothMinecraftWorldGenerator.SampleMeshSurfaceHeight(p.x, p.y - 32f);
                if (frontStepY < minY) minY = frontStepY;

                float spread = maxY - minY;
                if (spread < bestSpread)
                {
                    bestSpread = spread;
                    // Tanam sedikit di bawah titik terendah agar seluruh sisi & tangga menapak pasir dengan kokoh
                    bestPos = new Vector3(p.x, Mathf.Min(centerY, minY + 1.2f), p.y);
                    foundAny = true;
                }
            }

            position = bestPos;
            return foundAny;
        }

        private static GameObject DesertTemplePart(Transform parent, string name, PrimitiveType type,
            Vector3 localPosition, Vector3 localScale, Quaternion localRotation, Material mat, bool collider, bool visible = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            go.transform.localScale = localScale;
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = mat;
                renderer.enabled = visible;
            }
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (!collider)
                {
                    Object.DestroyImmediate(col);
                }
                else if (type == PrimitiveType.Cylinder || type == PrimitiveType.Sphere)
                {
                    // CapsuleCollider/SphereCollider pada primitif berskala pipih/lebar membesar jadi bola tak kasatmata;
                    // ganti dengan MeshCollider presisi agar lantai rata bisa dipijak & pintu bisa dimasuki!
                    Object.DestroyImmediate(col);
                    var mc = go.AddComponent<MeshCollider>();
                    mc.convex = false;
                }
            }
            EditorUtility.SetDirty(go);
            return go;
        }

        private static void RespawnDesertCamelsOnUpdatedTerrain()
        {
            // Hapus grup Unta lama agar posisi Y seluruh Unta mengikuti tinggi pantai Oasis baru secara akurat
            var livestockRoot = GameObject.Find(EldaraLivestockSpawner.RootObjectName);
            if (livestockRoot != null)
            {
                var outer = livestockRoot.transform.Find("OuterBiomes_WildHerds");
                if (outer != null)
                {
                    for (int i = outer.childCount - 1; i >= 0; i--)
                    {
                        var ch = outer.GetChild(i);
                        if (ch != null && ch.name.StartsWith("Desert_Unta_"))
                            Object.DestroyImmediate(ch.gameObject);
                    }
                }
            }
            EldaraLivestockSpawner.EnsureDesertCamelsInScene();
        }

        private static bool IsInsideOrNearDesertOasis(float x, float z, float extraR)
        {
            var p = new Vector2(x, z);
            var lakes = SmoothMinecraftWorldGenerator.NaturalLakes;
            for (int i = 0; i < lakes.Length; i++)
            {
                if (!lakes[i].name.Contains("Oasis")) continue;
                float r = lakes[i].radius + extraR;
                if ((p - lakes[i].centerXZ).sqrMagnitude <= r * r)
                    return true;
            }
            return false;
        }
    }
}
#endif

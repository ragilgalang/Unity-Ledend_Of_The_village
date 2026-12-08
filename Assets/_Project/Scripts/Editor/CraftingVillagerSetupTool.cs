#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Eldara.NPC;
using Eldara.OceanWorld;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Merakit paket Kevin Iglesias "Human Crafting Animations FREE" menjadi 10 Prefab Villager Profesi
    /// siap pakai (Fisherman, Fisherwoman, Farmer, Miner, Blacksmith, Builder, Gatherer) dengan:
    /// - Konversi otomatis material Kevin Iglesias dari Standard ke URP Lit (anti-pink di Unity 6)
    /// - Warna pakaian unik per profesi menggunakan HumanAnimations_ColorPalette.png
    /// - Pemasangan AnimatorController & alat kerja (pancing, bajak, beliung, palu) tepat di tulang tangan B-handProp.R / B-handProp.L
    /// - Penempatan otomatis di Desa Eldara (SampleScene) dan Pantai OceanWorld lengkap dengan dialog [E]
    /// </summary>
    public static class CraftingVillagerSetupTool
    {
        private const string PrefKey = "Eldara_CraftingVillagers_Setup_V6_AxeStanding";

        private const string KevinRoot       = "Assets/Kevin Iglesias/Human Animations";
        private const string MaleIdleFbxPath = KevinRoot + "/Animations/Male/Idles/HumanM@Idle01.fbx";
        private const string LeaderCtrlPath  = "Assets/_Project/Art/Characters/AC_VillageLeader_Idle.controller";
        private const string DemoRoot        = KevinRoot + "/Unity Demo Scenes/Human Crafting Animations";
        private const string PrefabMalePath  = DemoRoot + "/Prefabs/Characters/HumanM_CrafterVillager.prefab";
        private const string PrefabFemPath   = DemoRoot + "/Prefabs/Characters/HumanF_CrafterVillager.prefab";
        private const string PaletteTexPath  = KevinRoot + "/Textures/HumanAnimations_ColorPalette.png";

        private const string ToolFishingPole = DemoRoot + "/Prefabs/Tools/Human_FishingPole.prefab";
        private const string ToolPlow        = DemoRoot + "/Prefabs/Tools/Human_Plow.prefab";
        private const string ToolPickaxe     = DemoRoot + "/Prefabs/Tools/Human_Pickaxe.prefab";
        private const string ToolHammer      = DemoRoot + "/Prefabs/Tools/Human_Hammer.prefab";
        private const string ToolAxe         = DemoRoot + "/Prefabs/Tools/Human_Axe.prefab";

        private const string PropGoldOre     = DemoRoot + "/Prefabs/Scenario/Human_GoldOre.prefab";
        private const string PropBerryBushes = DemoRoot + "/Prefabs/Scenario/Human_BerryBushes.prefab";
        private const string PropBasket      = DemoRoot + "/Prefabs/Tools/Human_Basket.prefab";

        private const string OutputPrefabDir = "Assets/_Project/Prefabs/Villagers";
        private const string OutputMatDir    = "Assets/_Project/Art/Characters/Materials";
        private const string DialogueDir     = "Assets/_Project/Dialogues";

        private struct ProfessionPrefabSpec
        {
            public string id;
            public bool isFemale;
            public string controllerRelPath;
            public string toolPrefabPath;
            public string handBoneName;
            public float paletteOffsetY;
            public string defaultSpeaker;
        }

        private struct VillageSpawnSpec
        {
            public string instanceName;
            public string prefabId;
            public string speaker;
            public Vector3 pos;
            public float yaw;
            public bool snapToGround;
            public string dialog;
            public string[] dialogLines;
            public string customPrompt;
            public string scenarioPropPath;
            public Vector3 propLocalOffset;
            public float propYawOffset;
            public bool addBasketBeside;
        }

        private static readonly ProfessionPrefabSpec[] ProfessionSpecs =
        {
            new ProfessionPrefabSpec
            {
                id = "Villager_Fisherman", isFemale = false,
                controllerRelPath = "AnimatorControllers/Male/HumanM@Fishing01.controller",
                toolPrefabPath = ToolFishingPole, handBoneName = "B-handProp.R",
                paletteOffsetY = 0.375f, defaultSpeaker = "Nelayan Eldara"
            },
            new ProfessionPrefabSpec
            {
                id = "Villager_Fisherwoman", isFemale = true,
                controllerRelPath = "AnimatorControllers/Female/HumanF@Fishing01.controller",
                toolPrefabPath = ToolFishingPole, handBoneName = "B-handProp.R",
                paletteOffsetY = 0.3125f, defaultSpeaker = "Nelayan Danau"
            },
            new ProfessionPrefabSpec
            {
                id = "Villager_Farmer_Male", isFemale = false,
                controllerRelPath = "AnimatorControllers/Male/HumanM@Farming01.controller",
                toolPrefabPath = ToolPlow, handBoneName = "B-handProp.R",
                paletteOffsetY = 0.625f, defaultSpeaker = "Petani Ladang"
            },
            new ProfessionPrefabSpec
            {
                id = "Villager_Farmer_Female", isFemale = true,
                controllerRelPath = "AnimatorControllers/Female/HumanF@Farming01.controller",
                toolPrefabPath = ToolPlow, handBoneName = "B-handProp.R",
                paletteOffsetY = 0.500f, defaultSpeaker = "Petani Gandum"
            },
            new ProfessionPrefabSpec
            {
                id = "Villager_Miner_Male", isFemale = false,
                controllerRelPath = "AnimatorControllers/Male/HumanM@MiningGround01.controller",
                toolPrefabPath = ToolPickaxe, handBoneName = "B-handProp.R",
                paletteOffsetY = 0.6875f, defaultSpeaker = "Penambang Bijih"
            },
            new ProfessionPrefabSpec
            {
                id = "Villager_Miner_Female", isFemale = true,
                controllerRelPath = "AnimatorControllers/Female/HumanF@MiningGround01.controller",
                toolPrefabPath = ToolPickaxe, handBoneName = "B-handProp.R",
                paletteOffsetY = 0.4375f, defaultSpeaker = "Penambang Batu"
            },
            new ProfessionPrefabSpec
            {
                id = "Villager_Blacksmith", isFemale = false,
                controllerRelPath = "AnimatorControllers/Male/HumanM@MiningGround01.controller",
                toolPrefabPath = ToolHammer, handBoneName = "B-handProp.R",
                paletteOffsetY = 0.750f, defaultSpeaker = "Asisten Pandai Besi"
            },
            new ProfessionPrefabSpec
            {
                id = "Villager_Builder", isFemale = true,
                controllerRelPath = "AnimatorControllers/Female/HumanF@MiningGround01.controller",
                toolPrefabPath = ToolAxe, handBoneName = "B-handProp.R",
                paletteOffsetY = 0.8125f, defaultSpeaker = "Tukang Kayu Desa"
            },
            new ProfessionPrefabSpec
            {
                id = "Villager_Gatherer_Female", isFemale = true,
                controllerRelPath = "AnimatorControllers/Female/HumanF@Gathering01.controller",
                toolPrefabPath = null, handBoneName = null,
                paletteOffsetY = 0.5625f, defaultSpeaker = "Peramu Buah & Jamu"
            },
            new ProfessionPrefabSpec
            {
                id = "Villager_Gatherer_Male", isFemale = false,
                controllerRelPath = "AnimatorControllers/Male/HumanM@Gathering02.controller",
                toolPrefabPath = null, handBoneName = null,
                paletteOffsetY = 0.250f, defaultSpeaker = "Pengumpul Rempah"
            },
            new ProfessionPrefabSpec
            {
                id = "Villager_VillageLeader", isFemale = false,
                controllerRelPath = null,
                toolPrefabPath = null, handBoneName = null,
                paletteOffsetY = 0.0625f, defaultSpeaker = "Ki Ageng Wiradarma (Pemimpin Desa)"
            }
        };

        [InitializeOnLoadMethod]
        private static void AutoRunOnceOnLoad()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying) return;
                if (EditorPrefs.GetBool(PrefKey, false))
                    return;

                if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabMalePath) == null)
                    return;

                // Hanya bangun ulang 10 Prefab asset & material URP tanpa menimpa/save scene yang sedang terbuka
                ConvertKevinIglesiasMaterialsToURP();
                BuildAllProfessionPrefabs();
                AssetDatabase.SaveAssets();
                EditorPrefs.SetBool(PrefKey, true);
            };
        }

        [MenuItem("Eldara/NPC/Pasang Pemimpin Desa di Sebelah Sumur", priority = 30)]
        public static void SpawnVillageLeaderByWellMenu()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Hentikan Play Mode", "Keluar dari Play Mode terlebih dahulu sebelum memasang Pemimpin Desa.", "OK");
                return;
            }

            Scene active = EditorSceneManager.GetActiveScene();
            if (!active.isLoaded || active.name != "SampleScene")
            {
                EditorUtility.DisplayDialog("Buka SampleScene", "Silakan buka SampleScene (Desa Eldara) terlebih dahulu.", "OK");
                return;
            }

            ConvertKevinIglesiasMaterialsToURP();
            Dictionary<string, GameObject> prefabs = BuildAllProfessionPrefabs();
            GameObject leaderPf;
            if (!prefabs.TryGetValue("Villager_VillageLeader", out leaderPf) || leaderPf == null)
            {
                Debug.LogError("[CraftingVillagerSetupTool] Gagal membuat prefab Villager_VillageLeader.");
                return;
            }

            GameObject npcRoot = GameObject.Find("--- NPCs ---");
            if (npcRoot == null) npcRoot = new GameObject("--- NPCs ---");
            Transform group = npcRoot.transform.Find("Crafting_Villagers");
            if (group == null)
            {
                var groupGo = new GameObject("Crafting_Villagers");
                groupGo.transform.SetParent(npcRoot.transform, false);
                group = groupGo.transform;
            }

            Transform existing = group.Find("Villager_PemimpinDesa_Sumur");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            VillageSpawnSpec leaderSpec = GetVillageLeaderSpawnSpec();
            SpawnSingleVillagerSpec(leaderSpec, leaderPf, group, null);

            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);
            AssetDatabase.SaveAssets();
            Debug.Log("<color=#FFD700>✓ Pemimpin Desa Eldara (Ki Ageng Wiradarma) berhasil ditempatkan berdiri di sebelah Sumur Batu!</color>");
        }

        [MenuItem("Eldara/NPC/Pasang Semua Villager Profesi (Fisherman, Farmer, Miner, dll)", priority = 31)]
        public static void SetupAllProfessionVillagersMenu()
        {
            SetupAllProfessionVillagers(interactive: true);
        }

        public static void SetupAllProfessionVillagers(bool interactive)
        {
            if (Application.isPlaying)
            {
                if (interactive)
                    EditorUtility.DisplayDialog("Hentikan Play Mode", "Keluar dari Play Mode terlebih dahulu sebelum memasang Villager.", "OK");
                return;
            }

            // 1. Konversi material Kevin Iglesias ke URP Lit agar tidak pink
            ConvertKevinIglesiasMaterialsToURP();

            // 2. Bangun 10 Prefab Villager Profesi di Assets/_Project/Prefabs/Villagers/
            Dictionary<string, GameObject> prefabs = BuildAllProfessionPrefabs();
            if (prefabs.Count == 0)
            {
                Debug.LogError("[CraftingVillagerSetupTool] Gagal membuat prefab villager. Pastikan folder Assets/Kevin Iglesias/Human Animations sudah terimpor.");
                return;
            }

            // 3. Jika scene aktif adalah SampleScene, langsung tempatkan 12 villager pekerja + 4 peasant
            Scene active = EditorSceneManager.GetActiveScene();
            if (active.isLoaded && active.name == "SampleScene")
            {
                VillagerSetupTool.SpawnPeasantVillagersInActiveScene(saveScene: false);
                SpawnVillageCraftingVillagers(prefabs, saveScene: true);
            }
            else if (active.isLoaded && active.name == "OceanWorld")
            {
                var wm = Object.FindFirstObjectByType<WorldManager>();
                if (wm != null)
                {
                    var density = new WorldDensity(wm.settings);
                    Vector3 refPos = wm.player != null ? wm.player.position : Vector3.zero;
                    SpawnOceanWorldFishermen(refPos, density, wm.settings, saveScene: true);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (interactive && !Application.isBatchMode)
            {
                EditorUtility.DisplayDialog(
                    "Villager Profesi Siap!",
                    "10 Prefab Villager Profesi (Fisherman, Fisherwoman, Farmer, Miner, Blacksmith, Builder, Gatherer) berhasil dibuat di:\n" +
                    OutputPrefabDir + "\n\n" +
                    "Material Kevin Iglesias sudah dikonversi ke URP (tidak pink) dan villager pekerja sudah dipasang di scene aktif.",
                    "OK"
                );
            }
        }

        /// <summary>
        /// Dipanggil dari SceneSetupTool.SetupScene() agar seluruh villager pekerja selalu hadir saat rebuild Desa Eldara.
        /// </summary>
        public static void PopulateSampleSceneVillagers(bool saveScene = false)
        {
            ConvertKevinIglesiasMaterialsToURP();
            Dictionary<string, GameObject> prefabs = BuildAllProfessionPrefabs();
            if (prefabs.Count > 0)
            {
                SpawnVillageCraftingVillagers(prefabs, saveScene: saveScene);
            }
        }

        /// <summary>
        /// Memasang 2 Nelayan Pantai (Fisherman & Fisherwoman) di tepi pantai pulau awal OceanWorld.
        /// </summary>
        public static void SpawnOceanWorldFishermen(Vector3 referenceLandPos, WorldDensity density, WorldSettings s, bool saveScene = false)
        {
            ConvertKevinIglesiasMaterialsToURP();
            Dictionary<string, GameObject> prefabs = BuildAllProfessionPrefabs();

            GameObject fishermanPrefab, fisherwomanPrefab;
            if (!prefabs.TryGetValue("Villager_Fisherman", out fishermanPrefab) || fishermanPrefab == null) return;
            prefabs.TryGetValue("Villager_Fisherwoman", out fisherwomanPrefab);

            GameObject root = GameObject.Find("--- OCEAN VILLAGERS ---");
            if (root != null) Object.DestroyImmediate(root);
            root = new GameObject("--- OCEAN VILLAGERS ---");

            List<Vector3> chosen = new List<Vector3>();
            List<float> chosenYaws = new List<float>();

            // Cari 2 titik pantai yang tepat di tepi laut (h = seaLevel + 0.35 .. +1.2m) menghadap air laut
            for (float r = 10f; r <= 75f && chosen.Count < 2; r += 4f)
            {
                int steps = 28;
                for (int i = 0; i < steps && chosen.Count < 2; i++)
                {
                    float ang = (i / (float)steps) * Mathf.PI * 2f;
                    float x = referenceLandPos.x + Mathf.Cos(ang) * r;
                    float z = referenceLandPos.z + Mathf.Sin(ang) * r;
                    float h = density.SurfaceHeight(x, z);
                    if (h < s.seaLevel + 0.35f || h > s.seaLevel + 1.25f) continue;

                    // Pastikan tidak terlalu berdekatan dengan nelayan pertama
                    bool tooClose = false;
                    for (int c = 0; c < chosen.Count; c++)
                    {
                        if ((chosen[c] - new Vector3(x, h, z)).sqrMagnitude < 7f * 7f) { tooClose = true; break; }
                    }
                    if (tooClose) continue;

                    // Cari arah menuju laut terdalam di sekitar titik pantai ini
                    Vector3 waterDir = Vector3.zero;
                    float lowestAhead = h;
                    for (int d = 0; d < 8; d++)
                    {
                        float da = (d / 8f) * Mathf.PI * 2f;
                        float dx = Mathf.Cos(da);
                        float dz = Mathf.Sin(da);
                        float hAhead = density.SurfaceHeight(x + dx * 5.5f, z + dz * 5.5f);
                        if (hAhead < lowestAhead)
                        {
                            lowestAhead = hAhead;
                            waterDir = new Vector3(dx, 0f, dz);
                        }
                    }

                    // Harus benar-benar menghadap laut (kedalaman di depan < seaLevel - 0.6m)
                    if (lowestAhead > s.seaLevel - 0.6f || waterDir.sqrMagnitude < 0.01f) continue;

                    chosen.Add(new Vector3(x, h - 0.04f, z));
                    chosenYaws.Add(Mathf.Atan2(waterDir.x, waterDir.z) * Mathf.Rad2Deg);
                }
            }

            string[] names = { "Villager_Fisherman_PantaiOcean", "Villager_Fisherwoman_PantaiOcean" };
            string[] speakers = { "Nelayan Lautan", "Pemancing Karang" };
            string[] dialogs =
            {
                "Lautan Eldara luas sekali! Kalau kamu menyelam di sekitar terumbu karang sana, banyak ikan badut, ikan dori, sampai ikan buntal berenang bebas.",
                "Ombak hari ini cukup tenang untuk memancing! Hati-hati kalau berenang terlalu dalam, tekan dua kali tombol W untuk berenang cepat ke permukaan."
            };

            for (int k = 0; k < chosen.Count; k++)
            {
                GameObject pf = (k == 0 || fisherwomanPrefab == null) ? fishermanPrefab : fisherwomanPrefab;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, root.transform);
                go.name = names[k];
                go.transform.position = chosen[k];
                go.transform.rotation = Quaternion.Euler(0f, chosenYaws[k], 0f);

                var work = go.GetComponent<VillagerWorkBehaviour>();
                if (work != null) work.snapToGroundOnStart = true;

                var dlg = go.GetComponent<NpcDialogue>();
                if (dlg != null)
                {
                    dlg.prompt = "Tekan E untuk berbicara";
                    dlg.dialogue = CreateOrUpdateDialogue(names[k], speakers[k], dialogs[k]);
                }

                // Taruh keranjang ikan di samping nelayan pantai
                var basketAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PropBasket);
                if (basketAsset != null)
                {
                    var bGo = (GameObject)PrefabUtility.InstantiatePrefab(basketAsset, root.transform);
                    bGo.name = names[k] + "_Basket";
                    bGo.transform.position = chosen[k] + Quaternion.Euler(0f, chosenYaws[k], 0f) * new Vector3(0.85f, 0.02f, 0.25f);
                    bGo.transform.rotation = Quaternion.Euler(0f, chosenYaws[k] + 30f, 0f);
                }
            }

            if (saveScene)
            {
                Scene sc = EditorSceneManager.GetActiveScene();
                EditorSceneManager.MarkSceneDirty(sc);
                EditorSceneManager.SaveScene(sc);
            }

            Debug.Log($"[CraftingVillagerSetupTool] {chosen.Count} Nelayan Pantai berhasil ditempatkan di OceanWorld.");
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  1. KONVERSI MATERIAL KEVIN IGLESIAS -> URP LIT (ANTI PINK)
        // ─────────────────────────────────────────────────────────────────────────
        public static void ConvertKevinIglesiasMaterialsToURP()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { KevinRoot });
            int converted = 0;

            for (int i = 0; i < matGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(matGuids[i]);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;

                string sName = mat.shader != null ? mat.shader.name : "";
                if (sName == "Universal Render Pipeline/Lit") continue;

                Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                Vector2 texOff  = mat.HasProperty("_MainTex") ? mat.GetTextureOffset("_MainTex") : Vector2.zero;
                Vector2 texScl  = mat.HasProperty("_MainTex") ? mat.GetTextureScale("_MainTex") : Vector2.one;
                Color baseCol   = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;

                mat.shader = urpLit;
                if (mainTex != null)
                {
                    mat.SetTexture("_BaseMap", mainTex);
                    mat.SetTextureOffset("_BaseMap", texOff);
                    mat.SetTextureScale("_BaseMap", texScl);
                    mat.mainTexture = mainTex;
                    mat.mainTextureOffset = texOff;
                    mat.mainTextureScale = texScl;
                }
                mat.SetColor("_BaseColor", baseCol);
                mat.SetFloat("_Smoothness", path.Contains("Water") ? 0.75f : 0.22f);
                mat.SetFloat("_Metallic", 0.0f);
                EditorUtility.SetDirty(mat);
                converted++;
            }

            if (converted > 0)
            {
                Debug.Log($"<color=#00FF88>[CraftingVillagerSetupTool] {converted} material Kevin Iglesias dikonversi ke URP Lit (anti-pink).</color>");
            }
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  2. BANGUN PREFAB VILLAGER PROFESI SIAP PAKAI
        // ─────────────────────────────────────────────────────────────────────────
        public static Dictionary<string, GameObject> BuildAllProfessionPrefabs()
        {
            var result = new Dictionary<string, GameObject>();

            GameObject maleBase = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabMalePath);
            GameObject femBase  = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFemPath);
            if (maleBase == null && femBase == null) return result;

            EnsureFolder("Assets/_Project/Prefabs");
            EnsureFolder(OutputPrefabDir);
            EnsureFolder("Assets/_Project/Art/Characters");
            EnsureFolder(OutputMatDir);
            EnsureFolder(DialogueDir);

            for (int i = 0; i < ProfessionSpecs.Length; i++)
            {
                ProfessionPrefabSpec spec = ProfessionSpecs[i];
                GameObject src = spec.isFemale ? (femBase != null ? femBase : maleBase) : (maleBase != null ? maleBase : femBase);
                if (src == null) continue;

                string outPrefabPath = OutputPrefabDir + "/" + spec.id + ".prefab";
                GameObject tempGo = (GameObject)PrefabUtility.InstantiatePrefab(src);
                try
                {
                    PrefabUtility.UnpackPrefabInstance(tempGo, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    tempGo.name = spec.id;
                    TrySetNpcTag(tempGo);

                    // Ganti manekin biru polos dengan tubuh 3D Stylized Eldara lengkap (wajah, topi, pakaian, sepatu bot)
                    StylizedVillagerDresser.DressCharacterRig(tempGo, GetOutfitForProfession(spec.id));
                    bool isLeader = spec.id == "Villager_VillageLeader";
                    if (isLeader)
                    {
                        tempGo.transform.localScale = Vector3.one * 1.05f;
                    }

                    // Pasang AnimatorController profesi (atau Idle tenang berwibawa untuk Pemimpin Desa)
                    var anim = tempGo.GetComponentInChildren<Animator>();
                    if (anim != null)
                    {
                        RuntimeAnimatorController ctrl = isLeader
                            ? GetOrCreateVillageLeaderIdleController()
                            : (!string.IsNullOrEmpty(spec.controllerRelPath)
                                ? AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(DemoRoot + "/" + spec.controllerRelPath)
                                : null);
                        if (ctrl != null) anim.runtimeAnimatorController = ctrl;
                        anim.applyRootMotion = false;
                        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    }

                    // Pasang alat kerja (pancing, bajak, beliung, palu) tepat ke tulang B-handProp.R / B-handProp.L
                    if (!string.IsNullOrEmpty(spec.toolPrefabPath) && !string.IsNullOrEmpty(spec.handBoneName))
                    {
                        Transform handBone = FindChildRecursive(tempGo.transform, spec.handBoneName);
                        GameObject toolAsset = AssetDatabase.LoadAssetAtPath<GameObject>(spec.toolPrefabPath);
                        if (handBone != null && toolAsset != null)
                        {
                            GameObject toolInst = (GameObject)PrefabUtility.InstantiatePrefab(toolAsset);
                            PrefabUtility.UnpackPrefabInstance(toolInst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                            toolInst.transform.SetParent(handBone, false);
                            toolInst.transform.localPosition = Vector3.zero;
                            toolInst.transform.localRotation = Quaternion.identity;
                            toolInst.transform.localScale = Vector3.one;

                            // Hapus collider alat agar tidak menghalangi interaksi [E]
                            var toolCols = toolInst.GetComponentsInChildren<Collider>(true);
                            for (int c = 0; c < toolCols.Length; c++)
                                Object.DestroyImmediate(toolCols[c]);
                        }
                    }

                    // Collider interaksi
                    var col = tempGo.GetComponent<CapsuleCollider>();
                    if (col == null) col = tempGo.AddComponent<CapsuleCollider>();
                    col.radius = 0.40f;
                    col.height = 1.80f;
                    col.center = new Vector3(0f, 0.90f, 0f);

                    // Komponen dialog [E]
                    var dlg = tempGo.GetComponent<NpcDialogue>();
                    if (dlg == null) dlg = tempGo.AddComponent<NpcDialogue>();
                    dlg.npcId = isLeader ? "village_leader" : spec.id;
                    dlg.prompt = isLeader ? "Tekan E untuk berbicara dengan Pemimpin Desa" : "Tekan E untuk berbicara";
                    dlg.dialogue = CreateOrUpdateDialogue(spec.id + "_Default", spec.defaultSpeaker,
                        isLeader
                            ? "Selamat datang di Desa Eldara, wahai petualang. Jagalah kedamaian tanah warisan ini."
                            : "Halo petualang! Aku sedang sibuk bekerja membantu Desa Eldara.");

                    // Komponen animasi kerja / berdiri tenang alami
                    var work = tempGo.GetComponent<VillagerWorkBehaviour>();
                    if (work == null) work = tempGo.AddComponent<VillagerWorkBehaviour>();
                    work.minAnimSpeed = isLeader ? 0.90f : 0.92f;
                    work.maxAnimSpeed = isLeader ? 1.00f : 1.08f;
                    work.randomizeStartPhase = !isLeader;
                    work.snapToGroundOnStart = false;
                    work.faceNearbyPlayer = isLeader;
                    work.greetRadius = 4.8f;
                    work.turnSpeed = 3.2f;
                    if (isLeader)
                    {
                        work.ceremonialStaff = tempGo.transform.Find("Leader_CeremonialStaff");
                        work.staffHandBone   = FindChildRecursive(tempGo.transform, "B-hand.R");
                    }

                    GameObject saved = PrefabUtility.SaveAsPrefabAsset(tempGo, outPrefabPath);
                    if (saved != null) result[spec.id] = saved;
                }
                finally
                {
                    if (tempGo != null) Object.DestroyImmediate(tempGo);
                }
            }

            Debug.Log($"<color=#00FF88>✓ {result.Count} Prefab Villager Profesi berhasil dibuat di {OutputPrefabDir}</color>");
            return result;
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  3. TEMPATKAN 12 VILLAGER PEKERJA DI DESA ELDARA (SAMPLESCENE)
        // ─────────────────────────────────────────────────────────────────────────
        private static void SpawnVillageCraftingVillagers(Dictionary<string, GameObject> prefabs, bool saveScene)
        {
            GameObject npcRoot = GameObject.Find("--- NPCs ---");
            if (npcRoot == null) npcRoot = new GameObject("--- NPCs ---");

            Transform oldGroup = npcRoot.transform.Find("Crafting_Villagers");
            if (oldGroup != null) Object.DestroyImmediate(oldGroup.gameObject);

            var groupGo = new GameObject("Crafting_Villagers");
            groupGo.transform.SetParent(npcRoot.transform, false);

            // Posisi nelayan dihitung dari EldaraLakeLayout (sumber geometri tunggal danau) agar SELALU berdiri di tanah datar kering / papan dermaga:
            //  - Bu Sari  : tanah tepi timur danau Z = +10 (ld 1.24, di luar lereng cekungan air)
            //  - Bang Jaka: tanah tepi timur danau Z = -20.5 (ld 1.24, di luar lereng cekungan air)
            //  - Pak Raka : ujung papan Dermaga Nelayan timur, sejajar bakul ikan
            Vector2 northSpot = Eldara.EldaraLakeLayout.NorthFisherSpot();
            Vector2 southSpot = Eldara.EldaraLakeLayout.SouthFisherSpot();
            Vector3 northShorePos = new Vector3(northSpot.x, 0.05f, northSpot.y);
            Vector3 southShorePos = new Vector3(southSpot.x, 0.05f, southSpot.y);
            float northYaw = Eldara.EldaraLakeLayout.YawFacingLake(northSpot);
            float southYaw = Eldara.EldaraLakeLayout.YawFacingLake(southSpot);
            Vector3 dockFishermanPos = Eldara.EldaraLakeLayout.EastDockFishermanPos();

            VillageSpawnSpec[] spawns =
            {
                // ── PEMIMPIN DESA ELDARA — BERDIRI TEGAK BERWIBAWA DI SEBELAH SUMUR BATU ALUN-ALUN ──
                GetVillageLeaderSpawnSpec(),

                // ── 3 NELAYAN (FISHERMAN & FISHERWOMAN) DI DANAU ELDARA ──
                new VillageSpawnSpec
                {
                    instanceName = "Villager_Fisherman_Dermaga",
                    prefabId = "Villager_Fisherman",
                    speaker = "Pak Raka (Nelayan Dermaga)",
                    pos = dockFishermanPos, yaw = 270f, snapToGround = false,
                    dialog = "Sssst... umpanku baru saja ditarik ikan patin besar! Kalau kamu ingin melihat lautan yang jauh lebih luas dan penuh terumbu karang, masuklah lewat Gerbang Dunia Lautan di selatan jalan barat!"
                },
                new VillageSpawnSpec
                {
                    instanceName = "Villager_Fisherwoman_DanauUtara",
                    prefabId = "Villager_Fisherwoman",
                    speaker = "Bu Sari (Pemancing Danau)",
                    pos = northShorePos, yaw = northYaw, snapToGround = true,
                    dialog = "Air Danau Eldara sejernih kaca hari ini. Ikan-ikan mas sering berkumpul di sisi utara jembatan saat matahari hangat.",
                    addBasketBeside = true
                },
                new VillageSpawnSpec
                {
                    instanceName = "Villager_Fisherman_DanauSelatan",
                    prefabId = "Villager_Fisherman",
                    speaker = "Bang Jaka (Nelayan Tepi Danau)",
                    pos = southShorePos, yaw = southYaw, snapToGround = true,
                    dialog = "Di ujung selatan danau ini ikannya jarang terganggu orang lewat. Hasil tangkapan hari ini cukup untuk makan malam warga barat!",
                    addBasketBeside = true
                },

                // ── 2 PETANI (FARMER MALE & FEMALE) DI SAWAH VILLAGER DESA (-37.6, 0, -10.5) ──
                // Berdiri di petak guludan Utara & Selatan (aman di luar saluran air irigasi tengah!)
                new VillageSpawnSpec
                {
                    instanceName = "Villager_Farmer_LadangTimur",
                    prefabId = "Villager_Farmer_Male",
                    speaker = "Pak Tani Darto",
                    pos = new Vector3(-34.9f, 0.15f, -8.8f), yaw = 235f, snapToGround = false,
                    dialog = "Membajak tanah sejak pagi bikin badan segar! Saluran irigasi di tengah sawah ini membuat gandum, wortel, dan bit Eldara tumbuh subur sekali."
                },
                new VillageSpawnSpec
                {
                    instanceName = "Villager_Farmer_LadangSelatan",
                    prefabId = "Villager_Farmer_Female",
                    speaker = "Bu Tani Lilis",
                    pos = new Vector3(-39.5f, 0.15f, -12.1f), yaw = 42f, snapToGround = false,
                    dialog = "Gandum di petak selatan sudah menguning keemasan, kentangnya juga mulai berbunga! Kamu boleh memanen gandum atau mengambilnya dari keranjang panen."
                },

                // ── 2 PENAMBANG (MINER MALE & FEMALE) DI AREA RUMPUT TERBUKA TIMUR (BEBAS RUMAH & JALAN) ──
                new VillageSpawnSpec
                {
                    instanceName = "Villager_Miner_Timur1",
                    prefabId = "Villager_Miner_Male",
                    speaker = "Bram (Penambang Bijih)",
                    pos = new Vector3(56.8f, 0.05f, 13.5f), yaw = 80f, snapToGround = true,
                    dialog = "Trang! Trang! Bongkahan bijih emas dan besi dari perbukitan timur ini sangat keras, tapi hasilnya jadi senjata terbaik buatan Pandai Besi!",
                    scenarioPropPath = PropGoldOre, propLocalOffset = new Vector3(0.05f, 0f, 0.95f), propYawOffset = 15f
                },
                new VillageSpawnSpec
                {
                    instanceName = "Villager_Miner_Timur2",
                    prefabId = "Villager_Miner_Female",
                    speaker = "Nadia (Penambang Batu)",
                    pos = new Vector3(56.5f, 0.05f, 9.2f), yaw = 105f, snapToGround = true,
                    dialog = "Kami memecah batu bijih di pinggir timur desa agar mudah diangkut langsung ke tungku bengkel tempa sebelah sana.",
                    scenarioPropPath = PropGoldOre, propLocalOffset = new Vector3(0.05f, 0f, 0.95f), propYawOffset = 75f
                },

                // ── 2 PANDAI BESI & TUKANG KAYU (BERDIRI TEGAK MENEMPA PARON & MEMBELAH KAYU DENGAN KAPAK) ──
                new VillageSpawnSpec
                {
                    instanceName = "Villager_Blacksmith_Bengkel",
                    prefabId = "Villager_Blacksmith",
                    speaker = "Guntur (Asisten Pandai Besi)",
                    // Berdiri 0.88m tepat di depan Paron Besi (AnvilBody world: 28.05, 0.74, 6.15), menghadap paron (yaw = 0)
                    pos = new Vector3(28.05f, 0.05f, 5.27f), yaw = 0f, snapToGround = true,
                    customPrompt = "Tekan E untuk berbicara dengan Pandai Besi",
                    dialog = "Aku sedang menempa pasak besi dan mata panah di atas paron ini untuk menara pengawas desa! Suara tempaan ini tanda bengkel Eldara tidak pernah padam."
                },
                new VillageSpawnSpec
                {
                    instanceName = "Villager_Builder_KayuBarat",
                    prefabId = "Villager_Builder",
                    speaker = "Rina (Tukang Kayu Desa)",
                    // Berdiri tegak 0.92m tepat di depan Talenan Kayu (ChoppingBlock world: -28.5, 0.35, 11.5) membawa KAPAK!
                    pos = new Vector3(-27.85f, 0.05f, 10.85f), yaw = 315f, snapToGround = true,
                    customPrompt = "Tekan E untuk berbicara dengan Tukang Kayu",
                    dialog = "Hup! Aku sedang membelah dan merapikan balok kayu rimba di talenan ini dengan kapak untuk memperbaiki pagar palisade utara sebelum malam datang."
                },

                // ── 3 PENGUMPUL BUAH & JAMU (GATHERER FEMALE & MALE) ──
                new VillageSpawnSpec
                {
                    instanceName = "Villager_Gatherer_KedaiJamu",
                    prefabId = "Villager_Gatherer_Female",
                    speaker = "Sinta (Peramu Buah & Jamu)",
                    pos = new Vector3(11.9f, 0.05f, -24.3f), yaw = 215f, snapToGround = true,
                    dialog = "Buah beri hutan di semak ini manis sekali dan sering dipakai Nenek Jamu untuk ramuan pemulih tenaga!",
                    scenarioPropPath = PropBerryBushes, propLocalOffset = new Vector3(0f, 0f, 0.85f), propYawOffset = 20f,
                    addBasketBeside = true
                },
                new VillageSpawnSpec
                {
                    instanceName = "Villager_Gatherer_TamanTimur",
                    prefabId = "Villager_Gatherer_Male",
                    speaker = "Damar (Pengumpul Rempah)",
                    pos = new Vector3(17.2f, 0.05f, -13.5f), yaw = 125f, snapToGround = true,
                    dialog = "Setiap pagi aku memetik dedaunan obat dan buah liar di kebun timur ini untuk persediaan dapur desa.",
                    scenarioPropPath = PropBerryBushes, propLocalOffset = new Vector3(0f, 0f, 0.85f), propYawOffset = 60f,
                    addBasketBeside = true
                },
                new VillageSpawnSpec
                {
                    instanceName = "Villager_Gatherer_KebunUtara",
                    prefabId = "Villager_Gatherer_Female",
                    speaker = "Wulan (Pengumpul Beri)",
                    pos = new Vector3(-10.2f, 0.05f, 22.0f), yaw = 195f, snapToGround = true,
                    dialog = "Di dekat Balai Desa ini semak berinya cepat sekali berbuah! Ambil saja napas sebentar kalau kamu lelah menjelajah.",
                    scenarioPropPath = PropBerryBushes, propLocalOffset = new Vector3(0f, 0f, 0.85f), propYawOffset = 10f,
                    addBasketBeside = true
                }
            };

            int spawned = 0;
            GameObject basketAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PropBasket);

            for (int i = 0; i < spawns.Length; i++)
            {
                VillageSpawnSpec sp = spawns[i];
                GameObject pf;
                if (!prefabs.TryGetValue(sp.prefabId, out pf) || pf == null) continue;
                SpawnSingleVillagerSpec(sp, pf, groupGo.transform, basketAsset);
                spawned++;
            }

            // Rapikan talenan kayu Station_Woodcutter_LogYard agar kapak statis tidak menumpuk dengan kapak animasi Tukang Kayu
            SyncWoodcutterChoppingBlockInScene();

            if (saveScene)
            {
                Scene sc = EditorSceneManager.GetActiveScene();
                EditorSceneManager.MarkSceneDirty(sc);
                EditorSceneManager.SaveScene(sc);
            }

            Debug.Log($"<color=#00FF88>✓ {spawned} Villager (1 Pemimpin Desa di sebelah sumur + 12 Villager Profesi) berhasil dipasang di SampleScene!</color>");
        }

        private static void SyncWoodcutterChoppingBlockInScene()
        {
            GameObject yard = GameObject.Find("Station_Woodcutter_LogYard");
            if (yard == null) return;

            Transform oldBlade = yard.transform.Find("EmbeddedAxeBlade");
            if (oldBlade != null) Object.DestroyImmediate(oldBlade.gameObject);
            Transform oldHandle = yard.transform.Find("EmbeddedAxeHandle");
            if (oldHandle != null) Object.DestroyImmediate(oldHandle.gameObject);

            if (yard.transform.Find("SplitLogBillet") == null)
            {
                Transform block = yard.transform.Find("ChoppingBlock");
                Renderer blockRend = block != null ? block.GetComponent<Renderer>() : null;
                Material logMat = blockRend != null ? blockRend.sharedMaterial : null;
                var billet = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                billet.name = "SplitLogBillet";
                billet.transform.SetParent(yard.transform, false);
                billet.transform.localPosition = new Vector3(0f, 0.84f, 0f);
                billet.transform.localRotation = Quaternion.Euler(0f, 20f, 4f);
                billet.transform.localScale = new Vector3(0.24f, 0.16f, 0.24f);
                if (logMat != null) billet.GetComponent<Renderer>().sharedMaterial = logMat;
                var c = billet.GetComponent<Collider>();
                if (c != null) Object.DestroyImmediate(c);
            }
        }

        private static VillageSpawnSpec GetVillageLeaderSpawnSpec()
        {
            return new VillageSpawnSpec
            {
                instanceName = "Villager_PemimpinDesa_Sumur",
                prefabId = "Villager_VillageLeader",
                speaker = "Ki Ageng Wiradarma (Pemimpin Desa Eldara)",
                // Berdiri tepat di sebelah kanan-depan Sumur Batu (radius sumur 1.65m -> jarak 2.66m, bersih & langsung menyambut pemain!)
                pos = new Vector3(2.35f, 0.05f, -1.25f),
                yaw = 205f,
                snapToGround = true,
                customPrompt = "Tekan E untuk berbicara dengan Pemimpin Desa",
                dialogLines = new[]
                {
                    "Selamat datang di jantung Desa Eldara, wahai petualang. Aku Ki Ageng Wiradarma, Pemimpin Desa yang menjaga tanah warisan ini.",
                    "Sumur batu kuno di sampingku ini adalah sumber kehidupan warga Eldara sejak generasi pertama. Di sekelilingnya, para petani, nelayan, penambang, dan pandai besi bekerja bahu-membahu setiap hari.",
                    "Bila kau hendak menjelajahi Dunia Lautan, Rimba Belantara, atau Lembah Goblin, pastikan perbekalanmu cukup — para pemanah di menara pengawas akan selalu menjaga desa selama kau berkelana."
                }
            };
        }

        private static void SpawnSingleVillagerSpec(VillageSpawnSpec sp, GameObject pf, Transform parentGroup, GameObject basketAsset)
        {
            Vector3 finalPos = sp.pos;
            if (sp.snapToGround)
            {
                finalPos.y = SampleGroundHeight(sp.pos.x, sp.pos.z, sp.pos.y);
            }

            Quaternion rot = Quaternion.Euler(0f, sp.yaw, 0f);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parentGroup);
            go.name = sp.instanceName;
            go.transform.position = finalPos;
            go.transform.rotation = rot;

            var work = go.GetComponent<VillagerWorkBehaviour>();
            if (work != null) work.snapToGroundOnStart = sp.snapToGround;

            var dlg = go.GetComponent<NpcDialogue>();
            if (dlg != null)
            {
                dlg.prompt = string.IsNullOrEmpty(sp.customPrompt) ? "Tekan E untuk berbicara" : sp.customPrompt;
                if (sp.dialogLines != null && sp.dialogLines.Length > 0)
                    dlg.dialogue = CreateOrUpdateMultiLineDialogue(sp.instanceName, sp.speaker, sp.dialogLines);
                else
                    dlg.dialogue = CreateOrUpdateDialogue(sp.instanceName, sp.speaker, sp.dialog);
            }

            // Prop kerja tambahan (Bongkahan Emas untuk Miner, Semak Beri untuk Gatherer)
            if (!string.IsNullOrEmpty(sp.scenarioPropPath))
            {
                GameObject propAsset = AssetDatabase.LoadAssetAtPath<GameObject>(sp.scenarioPropPath);
                if (propAsset != null)
                {
                    var pGo = (GameObject)PrefabUtility.InstantiatePrefab(propAsset, parentGroup);
                    pGo.name = sp.instanceName + "_Prop";
                    Vector3 pPos = finalPos + rot * sp.propLocalOffset;
                    pPos.y = SampleGroundHeight(pPos.x, pPos.z, finalPos.y);
                    pGo.transform.position = pPos;
                    pGo.transform.rotation = Quaternion.Euler(0f, sp.yaw + sp.propYawOffset, 0f);
                }
            }

            // Keranjang hasil panen/ikan di samping villager
            if (sp.addBasketBeside && basketAsset != null)
            {
                var bGo = (GameObject)PrefabUtility.InstantiatePrefab(basketAsset, parentGroup);
                bGo.name = sp.instanceName + "_Basket";
                Vector3 bPos = finalPos + rot * new Vector3(0.85f, 0f, 0.25f);
                bPos.y = SampleGroundHeight(bPos.x, bPos.z, finalPos.y);
                bGo.transform.position = bPos;
                bGo.transform.rotation = Quaternion.Euler(0f, sp.yaw + 25f, 0f);
            }
        }

        private static RuntimeAnimatorController GetOrCreateVillageLeaderIdleController()
        {
            EnsureFolder("Assets/_Project/Art/Characters");
            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(LeaderCtrlPath);

            AnimationClip idleClip = null;
            Object[] fbxAssets = AssetDatabase.LoadAllAssetsAtPath(MaleIdleFbxPath);
            for (int i = 0; i < fbxAssets.Length; i++)
            {
                var clip = fbxAssets[i] as AnimationClip;
                if (clip != null && !clip.name.StartsWith("__preview__"))
                {
                    idleClip = clip;
                    break;
                }
            }

            if (ctrl == null)
            {
                ctrl = AnimatorController.CreateAnimatorControllerAtPath(LeaderCtrlPath);
                var sm = ctrl.layers[0].stateMachine;
                var st = sm.AddState("LeaderIdle");
                st.motion = idleClip;
                sm.defaultState = st;
                EditorUtility.SetDirty(ctrl);
                return ctrl;
            }

            if (idleClip != null && ctrl.layers.Length > 0 && ctrl.layers[0].stateMachine.states.Length > 0)
            {
                ctrl.layers[0].stateMachine.states[0].state.motion = idleClip;
                EditorUtility.SetDirty(ctrl);
            }
            return ctrl;
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  KONFIGURASI KOSTUM STYLIZED ELDARA PER-PROFESI
        // ─────────────────────────────────────────────────────────────────────────
        private static StylizedVillagerDresser.OutfitConfig GetOutfitForProfession(string id)
        {
            switch (id)
            {
                case "Villager_Fisherman":
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "Fisherman", isFemale = false,
                        skinColor = Hex(0xd99b6c), hairColor = Hex(0x2b1d14),
                        shirtColor = Hex(0x26658c), vestColor = Hex(0x6b472a),
                        beltColor = Hex(0x3d2616), pantsColor = Hex(0x544a3c),
                        bootColor = Hex(0x232a30), hatColor = Hex(0xc8a45c), hatBandColor = Hex(0x1f4d6e),
                        rolledSleeves = true, hasMustache = true, hasBeard = true, hasBaitPouch = true,
                        hatStyle = StylizedVillagerDresser.HatStyle.FishermanCaping,
                        hairStyle = StylizedVillagerDresser.HairStyle.ShortMale
                    };

                case "Villager_Fisherwoman":
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "Fisherwoman", isFemale = true,
                        skinColor = Hex(0xe2a87e), hairColor = Hex(0x221610),
                        shirtColor = Hex(0x22828a), vestColor = new Color(0f, 0f, 0f, 0f),
                        beltColor = Hex(0x6e472b), pantsColor = Hex(0x2e3f52),
                        bootColor = Hex(0x3a2a1e), hatColor = Hex(0xd4b26a), hatBandColor = Hex(0x1b6a72),
                        rolledSleeves = true, hasScarf = true, scarfColor = Hex(0xeae0c2), hasBaitPouch = true,
                        hatStyle = StylizedVillagerDresser.HatStyle.FishermanCaping,
                        hairStyle = StylizedVillagerDresser.HairStyle.BraidsFemale
                    };

                case "Villager_Farmer_Male":
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "FarmerM", isFemale = false,
                        skinColor = Hex(0xd69666), hairColor = Hex(0x362316),
                        shirtColor = Hex(0xebdcb8), vestColor = Hex(0x497336),
                        beltColor = Hex(0x7c2d20), pantsColor = Hex(0x6e4f32),
                        bootColor = Hex(0x3d291a), hatColor = Hex(0xdcb452), hatBandColor = Hex(0x8e2e20),
                        rolledSleeves = true, hasMustache = true,
                        hatStyle = StylizedVillagerDresser.HatStyle.FarmerStrawHat,
                        hairStyle = StylizedVillagerDresser.HairStyle.ShortMale
                    };

                case "Villager_Farmer_Female":
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "FarmerF", isFemale = true,
                        skinColor = Hex(0xdfa378), hairColor = Hex(0x2d1b12),
                        shirtColor = Hex(0x648844), vestColor = new Color(0f, 0f, 0f, 0f),
                        beltColor = Hex(0x7a4c28), pantsColor = Hex(0x664930),
                        bootColor = Hex(0x442e1e), hatColor = Hex(0xe0bc5c), hatBandColor = Hex(0xa23828),
                        rolledSleeves = true, hasApron = true, apronColor = Hex(0xefe6cc),
                        hatStyle = StylizedVillagerDresser.HatStyle.FarmerStrawHat,
                        hairStyle = StylizedVillagerDresser.HairStyle.BunFemale
                    };

                case "Villager_Miner_Male":
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "MinerM", isFemale = false,
                        skinColor = Hex(0xd2956a), hairColor = Hex(0x2a1f19),
                        shirtColor = Hex(0x887d68), vestColor = Hex(0x4a3828),
                        beltColor = Hex(0x2e2218), pantsColor = Hex(0x3f434a),
                        bootColor = Hex(0x22201e), hatColor = Hex(0x484d54), hatBandColor = Hex(0xc2932e),
                        rolledSleeves = true, hasMustache = true,
                        hatStyle = StylizedVillagerDresser.HatStyle.MinerHelmet,
                        hairStyle = StylizedVillagerDresser.HairStyle.ShortMale
                    };

                case "Villager_Miner_Female":
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "MinerF", isFemale = true,
                        skinColor = Hex(0xdca076), hairColor = Hex(0x3a2416),
                        shirtColor = Hex(0x9a8668), vestColor = Hex(0x5e422a),
                        beltColor = Hex(0x36261a), pantsColor = Hex(0x4a4540),
                        bootColor = Hex(0x2a231e), hatColor = Hex(0xb4842c), hatBandColor = Hex(0x483824),
                        rolledSleeves = false,
                        hatStyle = StylizedVillagerDresser.HatStyle.MinerHelmet,
                        hairStyle = StylizedVillagerDresser.HairStyle.BunFemale
                    };

                case "Villager_Blacksmith":
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "Blacksmith", isFemale = false,
                        skinColor = Hex(0xce8e62), hairColor = Hex(0x1f1713),
                        shirtColor = Hex(0x3b3532), vestColor = new Color(0f, 0f, 0f, 0f),
                        beltColor = Hex(0x342014), pantsColor = Hex(0x2e2a28),
                        bootColor = Hex(0x1c1816), hatColor = Hex(0xa82820), hatBandColor = Hex(0xd49430),
                        rolledSleeves = true, hasApron = true, apronColor = Hex(0x5c361e),
                        hasMustache = true, hasBeard = true,
                        hatStyle = StylizedVillagerDresser.HatStyle.BlacksmithUdeng,
                        hairStyle = StylizedVillagerDresser.HairStyle.ShortMale
                    };

                case "Villager_Builder":
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "Builder", isFemale = true,
                        skinColor = Hex(0xdda176), hairColor = Hex(0x3b2214),
                        shirtColor = Hex(0xa64830), vestColor = Hex(0x5e3e24),
                        beltColor = Hex(0x3c2616), pantsColor = Hex(0x4a3e32),
                        bootColor = Hex(0x322216), hatColor = Hex(0x6e4a2a), hatBandColor = Hex(0xd2a858),
                        rolledSleeves = true,
                        hatStyle = StylizedVillagerDresser.HatStyle.BuilderBandana,
                        hairStyle = StylizedVillagerDresser.HairStyle.BunFemale
                    };

                case "Villager_Gatherer_Female":
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "GathererF", isFemale = true,
                        skinColor = Hex(0xe2a880), hairColor = Hex(0x241610),
                        shirtColor = Hex(0x2f7a4e), vestColor = new Color(0f, 0f, 0f, 0f),
                        beltColor = Hex(0x884228), pantsColor = Hex(0x365c42),
                        bootColor = Hex(0x483020), hatColor = Hex(0xc85468), hatBandColor = Hex(0xf2b444),
                        rolledSleeves = false, hasApron = true, apronColor = Hex(0xf2ebd6),
                        hasScarf = true, scarfColor = Hex(0xd8a842),
                        hatStyle = StylizedVillagerDresser.HatStyle.GathererRibbon,
                        hairStyle = StylizedVillagerDresser.HairStyle.BraidsFemale
                    };

                case "Villager_VillageLeader":
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "VillageLeader", isFemale = false,
                        skinColor = Hex(0xc98c60),
                        hairColor = Hex(0x888d94),       // Rambut & janggut beruban perak berwibawa
                        shirtColor = Hex(0x1b2e4b),      // Beskap biru nila gelap kebesaran
                        vestColor = Hex(0x16243d),       // Jubah kebesaran biru tua
                        beltColor = Hex(0x4a2414),       // Sabuk kulit cokelat tua + gesper emas zamrud
                        pantsColor = Hex(0x19202e),      // Celana gelap elegan
                        bootColor = Hex(0x231710),       // Sepatu bot kulit mengkilap berlis emas
                        hatColor = Hex(0x7c1620),        // Kuluk beludru merah marun kebesaran
                        hatBandColor = Hex(0xe4b838),    // Lis emas kebesaran
                        rolledSleeves = false,
                        hasScarf = true, scarfColor = Hex(0x9a1d26),
                        hasMustache = true, hasBeard = true,
                        isVillageLeader = true,
                        mantleColor = Hex(0x8a1822),     // Mantel bahu & jubah punggung merah kebesaran
                        accentGoldColor = Hex(0xebc03c), // Emas murni untuk mahkota, medali, kancing, manset, & tongkat
                        hatStyle = StylizedVillagerDresser.HatStyle.VillageLeaderCrown,
                        hairStyle = StylizedVillagerDresser.HairStyle.ShortMale
                    };

                default: // Villager_Gatherer_Male
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "GathererM", isFemale = false,
                        skinColor = Hex(0xd8996c), hairColor = Hex(0x281a12),
                        shirtColor = Hex(0x467240), vestColor = Hex(0x7c5834),
                        beltColor = Hex(0x4a2e1a), pantsColor = Hex(0x40382e),
                        bootColor = Hex(0x322418), hatColor = Hex(0x2d623c), hatBandColor = Hex(0xd8b454),
                        rolledSleeves = true,
                        hatStyle = StylizedVillagerDresser.HatStyle.BlacksmithUdeng,
                        hairStyle = StylizedVillagerDresser.HairStyle.ShortMale
                    };
            }
        }

        /// <summary>
        /// Menata ulang posisi 3 Villager Nelayan Danau (beserta keranjang ikannya) serta NPC_NelayanDesa
        /// di SampleScene agar tepat di papan dermaga dan tanah tepi danau yang kering (bebas tercebur/menabrak bunga).
        /// </summary>
        [MenuItem("Eldara/NPC/Perbaiki Tata Letak Nelayan Danau", priority = 32)]
        public static void RelocateLakeFishermenMenu()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Hentikan Play Mode", "Keluar dari Play Mode terlebih dahulu.", "OK");
                return;
            }
            Scene active = EditorSceneManager.GetActiveScene();
            if (!active.isLoaded || !active.name.Contains("SampleScene"))
            {
                EditorUtility.DisplayDialog("Buka SampleScene", "Silakan buka SampleScene terlebih dahulu.", "OK");
                return;
            }
            RelocateLakeFishermenInScene();
            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);
        }

        public static void RelocateLakeFishermenInScene()
        {
            GameObject npcRoot = GameObject.Find("--- NPCs ---");
            if (npcRoot == null) return;

            Transform craftingGroup = npcRoot.transform.Find("Crafting_Villagers");
            if (craftingGroup != null)
            {
                // 1. Pak Raka di ujung papan Dermaga Nelayan timur
                Transform dockFisher = craftingGroup.Find("Villager_Fisherman_Dermaga");
                if (dockFisher != null)
                {
                    dockFisher.position = Eldara.EldaraLakeLayout.EastDockFishermanPos();
                    dockFisher.rotation = Quaternion.Euler(0f, 270f, 0f);
                    var work = dockFisher.GetComponent<VillagerWorkBehaviour>();
                    if (work != null) work.snapToGroundOnStart = false;
                }

                // 2. Bu Sari & keranjang ikannya di tepi timur utara danau (ld = 1.24, tanah datar kering)
                Vector2 northSpot = Eldara.EldaraLakeLayout.NorthFisherSpot();
                float northYaw = Eldara.EldaraLakeLayout.YawFacingLake(northSpot);
                RelocateShoreVillagerWithBasket(
                    craftingGroup, "Villager_Fisherwoman_DanauUtara",
                    new Vector3(northSpot.x, 0.05f, northSpot.y), northYaw);

                // 3. Bang Jaka & keranjang ikannya di tepi timur selatan danau (ld = 1.24, tanah datar kering)
                Vector2 southSpot = Eldara.EldaraLakeLayout.SouthFisherSpot();
                float southYaw = Eldara.EldaraLakeLayout.YawFacingLake(southSpot);
                RelocateShoreVillagerWithBasket(
                    craftingGroup, "Villager_Fisherman_DanauSelatan",
                    new Vector3(southSpot.x, 0.05f, southSpot.y), southYaw);
            }

            // 4. NPC_NelayanDesa berpatroli di daratan kering antara pangkal dermaga & jembatan
            Transform patrolFisher = npcRoot.transform.Find("NPC_NelayanDesa");
            if (patrolFisher != null)
            {
                Vector2 p0 = Eldara.EldaraLakeLayout.ShorePointAtZ(-12.0f, true, 1.22f);
                Vector2 p1 = Eldara.EldaraLakeLayout.ShorePointAtZ( -8.6f, true, 1.24f);
                Vector2 p2 = Eldara.EldaraLakeLayout.ShorePointAtZ( -6.4f, true, 1.26f);

                Vector3 startPos = new Vector3(p0.x, SampleGroundHeight(p0.x, p0.y, 0.05f), p0.y);
                patrolFisher.position = startPos;
                patrolFisher.rotation = Quaternion.Euler(0f, 270f, 0f);

                var mover = patrolFisher.GetComponent<NpcMover>();
                if (mover != null)
                {
                    mover.SetWaypoints(new List<Vector3>
                    {
                        startPos,
                        new Vector3(p1.x, SampleGroundHeight(p1.x, p1.y, 0.05f), p1.y),
                        new Vector3(p2.x, SampleGroundHeight(p2.x, p2.y, 0.05f), p2.y),
                        startPos
                    });
                    EditorUtility.SetDirty(mover);
                }
            }
        }

        private static void RelocateShoreVillagerWithBasket(Transform group, string villagerName, Vector3 basePos, float yaw)
        {
            Transform tr = group.Find(villagerName);
            if (tr == null) return;

            basePos.y = SampleGroundHeight(basePos.x, basePos.z, basePos.y);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            tr.position = basePos;
            tr.rotation = rot;
            var work = tr.GetComponent<VillagerWorkBehaviour>();
            if (work != null) work.snapToGroundOnStart = true;

            Transform basket = group.Find(villagerName + "_Basket");
            if (basket != null)
            {
                Vector3 bPos = basePos + rot * new Vector3(0.85f, 0f, 0.25f);
                bPos.y = SampleGroundHeight(bPos.x, bPos.z, basePos.y);
                basket.position = bPos;
                basket.rotation = Quaternion.Euler(0f, yaw + 25f, 0f);
            }
        }

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  HELPER UTILITIES
        // ─────────────────────────────────────────────────────────────────────────
        private static Material GetOrCreateProfessionMaterial(string id, Shader urpLit, Texture2D paletteTex, float offsetY)
        {
            string matPath = OutputMatDir + "/M_" + id + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit) { name = "M_" + id };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            if (paletteTex != null)
            {
                mat.SetTexture("_BaseMap", paletteTex);
                mat.SetTextureOffset("_BaseMap", new Vector2(0f, offsetY));
                mat.SetTextureScale("_BaseMap", Vector2.one);
                mat.mainTexture = paletteTex;
                mat.mainTextureOffset = new Vector2(0f, offsetY);
                mat.mainTextureScale = Vector2.one;
            }
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.20f);
            mat.SetFloat("_Metallic", 0.0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static float SampleGroundHeight(float x, float z, float fallbackY)
        {
            Vector3 origin = new Vector3(x, 12f, z);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 22f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = float.MinValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var c = hits[i].collider;
                if (c == null || c.CompareTag("NPC") || c.CompareTag("Player")) continue;
                if (hits[i].point.y > bestY && hits[i].point.y < 4.0f)
                {
                    bestY = hits[i].point.y;
                    found = true;
                }
            }
            return found ? bestY : fallbackY;
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null) return null;
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChildRecursive(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        private static void TrySetNpcTag(GameObject go)
        {
            try { go.tag = "NPC"; }
            catch { /* abaikan bila tag NPC belum dibuat */ }
        }

        private static void EnsureFolder(string fullPath)
        {
            if (AssetDatabase.IsValidFolder(fullPath)) return;
            int slash = fullPath.LastIndexOf('/');
            if (slash <= 0) return;
            string parent = fullPath.Substring(0, slash);
            string child = fullPath.Substring(slash + 1);
            EnsureFolder(parent);
            if (!AssetDatabase.IsValidFolder(fullPath))
                AssetDatabase.CreateFolder(parent, child);
        }

        private static DialogueData CreateOrUpdateDialogue(string assetKey, string speaker, string text)
        {
            return CreateOrUpdateMultiLineDialogue(assetKey, speaker, new[] { text });
        }

        private static DialogueData CreateOrUpdateMultiLineDialogue(string assetKey, string speaker, string[] texts)
        {
            EnsureFolder(DialogueDir);
            string path = DialogueDir + "/" + assetKey + "_Dialogue.asset";
            var builtLines = new DialogueData.Line[texts.Length];
            for (int i = 0; i < texts.Length; i++)
                builtLines[i] = new DialogueData.Line { speaker = speaker, text = texts[i] };

            DialogueData asset = AssetDatabase.LoadAssetAtPath<DialogueData>(path);
            if (asset != null)
            {
                asset.lines = builtLines;
                EditorUtility.SetDirty(asset);
                return asset;
            }

            asset = ScriptableObject.CreateInstance<DialogueData>();
            asset.lines = builtLines;
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
#endif

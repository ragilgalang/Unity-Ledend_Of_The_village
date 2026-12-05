#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Menyatukan SELURUH warga desa Eldara (termasuk NPC patroli & penjaga gerbang yang sebelumnya
    /// menggunakan model kartun prosedural lama / Peasant statis) menjadi SATU model manusia realistis
    /// yang seragam, proporsional, tidak kotak-kotak, namun dibedakan jelas lewat kostum, topi, & perlengkapan profesi
    /// (seperti konsep Villager Minecraft versi realistis 3D!).
    /// </summary>
    public static class UnifiedVillagerSetupTool
    {
        private const string PrefKey           = "Eldara_UnifiedPatrolVillagers_V1";
        private const string KevinRoot         = "Assets/Kevin Iglesias/Human Animations";
        private const string DemoRoot          = KevinRoot + "/Unity Demo Scenes/Human Crafting Animations";
        private const string PrefabMalePath    = DemoRoot + "/Prefabs/Characters/HumanM_CrafterVillager.prefab";
        private const string PrefabFemPath     = DemoRoot + "/Prefabs/Characters/HumanF_CrafterVillager.prefab";
        private const string MaleIdleFbxPath   = KevinRoot + "/Animations/Male/Idles/HumanM@Idle01.fbx";
        private const string FemIdleFbxPath    = KevinRoot + "/Animations/Female/Idles/HumanF@Idle01.fbx";
        private const string MaleIdleCtrlPath  = "Assets/_Project/Art/Characters/AC_VillagerMale_Idle.controller";
        private const string FemIdleCtrlPath   = "Assets/_Project/Art/Characters/AC_VillagerFemale_Idle.controller";
        private const string PatrolPrefabDir   = "Assets/_Project/Prefabs/Villagers/Patrol";

        [InitializeOnLoadMethod]
        private static void RegisterBuilderOnLoad()
        {
            EnsureRegistered();

            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying) return;
                EnsureRegistered();
                if (EditorPrefs.GetBool(PrefKey, false)) return;
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabMalePath) == null) return;

                CraftingVillagerSetupTool.ConvertKevinIglesiasMaterialsToURP();
                BuildAllPatrolPrefabs();
                AssetDatabase.SaveAssets();
                EditorPrefs.SetBool(PrefKey, true);
            };
        }

        public static void EnsureRegistered()
        {
            ProceduralNpcBuilder.EditorCustomNpcBuilder = BuildUnifiedPatrolVillager;
        }

        [MenuItem("Eldara/NPC/Perbarui Semua Warga ke Model Realistis", priority = 29)]
        public static void UpgradeAllVillageNpcsToUnifiedModelMenu()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Hentikan Play Mode", "Keluar dari Play Mode terlebih dahulu sebelum memperbarui model warga.", "OK");
                return;
            }

            Scene active = EditorSceneManager.GetActiveScene();
            if (!active.isLoaded)
            {
                EditorUtility.DisplayDialog("Scene Tidak Terbuka", "Silakan buka SampleScene (Desa Eldara) terlebih dahulu.", "OK");
                return;
            }

            EnsureRegistered();
            CraftingVillagerSetupTool.ConvertKevinIglesiasMaterialsToURP();
            StylizedVillagerDresser.ForceRefreshUpdatedMeshes();

            // 1. Bangun ulang seluruh 10 Prefab Warga Patroli Profesi + seluruh Prefab Crafting/Pemimpin Desa (wajah realistis seragam!)
            Dictionary<ProceduralNpcBuilder.NpcStyle, GameObject> patrolPrefabs = BuildAllPatrolPrefabs();
            if (patrolPrefabs.Count == 0)
            {
                EditorUtility.DisplayDialog("Aset Humanoid Tidak Ditemukan",
                    "Pastikan paket Kevin Iglesias (Assets/Kevin Iglesias/Human Animations) sudah terimpor di proyek.", "OK");
                return;
            }

            CraftingVillagerSetupTool.BuildAllProfessionPrefabs();

            // 2. Perbarui seluruh NPC patroli / penjaga gerbang / peasant lama di scene aktif secara in-place
            int upgradedCount = UpgradeExistingNpcsInScene(active, patrolPrefabs);

            // 3. Perbarui pula kelompok Crafting_Villagers (termasuk Pemimpin Desa di sebelah sumur) jika berada di SampleScene
            if (active.name == "SampleScene")
            {
                CraftingVillagerSetupTool.PopulateSampleSceneVillagers(saveScene: false);
            }

            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"<color=#00FF88>✓ {upgradedCount} warga/NPC patroli berhasil disatukan ke Model Villager Realistis Berprofesi (+ seluruh Crafting Villager & Pemimpin Desa diperbarui)!</color>");

            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog(
                    "Seluruh Warga Desa Berhasil Diperbarui!",
                    $"{upgradedCount} NPC patroli & penjaga berhasil diganti ke model Villager manusia realistis yang seragam namun dibedakan kostum & perlengkapan profesinya (Penjaga, Petani, Pedagang, Dukun, Penenun, Penebang Kayu, Pemburu, Peracik Jamu, Nelayan, Kurir).\n\n" +
                    "Seluruh Crafting Villager & Pemimpin Desa juga telah diselaraskan wajah dan matanya.",
                    "Mantap!"
                );
            }
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  ENTRY POINT HOOK UNTUK ProceduralNpcBuilder.BuildNpc(...)
        // ─────────────────────────────────────────────────────────────────────────
        public static GameObject BuildUnifiedPatrolVillager(
            ProceduralNpcBuilder.NpcStyle style,
            Vector3 worldPos,
            Quaternion worldRot,
            Transform parent,
            string npcName = null)
        {
            GameObject prefab = GetOrBuildPatrolPrefab(style);
            if (prefab == null) return null;

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (go == null) go = Object.Instantiate(prefab, parent);

            go.name = string.IsNullOrEmpty(npcName) ? $"NPC_{style}" : npcName;
            go.transform.position = worldPos;
            go.transform.rotation = worldRot;
            TrySetNpcTag(go);
            return go;
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  BANGUN 10 PREFAB WARGA PATROLI PROFESI SERAGAM
        // ─────────────────────────────────────────────────────────────────────────
        public static Dictionary<ProceduralNpcBuilder.NpcStyle, GameObject> BuildAllPatrolPrefabs()
        {
            var result = new Dictionary<ProceduralNpcBuilder.NpcStyle, GameObject>();
            GameObject maleBase = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabMalePath);
            GameObject femBase  = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFemPath);
            if (maleBase == null && femBase == null) return result;

            EnsureFolder("Assets/_Project/Prefabs");
            EnsureFolder("Assets/_Project/Prefabs/Villagers");
            EnsureFolder(PatrolPrefabDir);
            EnsureFolder("Assets/_Project/Art/Characters");

            RuntimeAnimatorController maleIdleCtrl = GetOrCreateIdleController(MaleIdleCtrlPath, MaleIdleFbxPath, "VillagerMaleIdle");
            RuntimeAnimatorController femIdleCtrl  = GetOrCreateIdleController(FemIdleCtrlPath,  FemIdleFbxPath,  "VillagerFemaleIdle");

            ProceduralNpcBuilder.NpcStyle[] allStyles =
            {
                ProceduralNpcBuilder.NpcStyle.Guard,
                ProceduralNpcBuilder.NpcStyle.Farmer,
                ProceduralNpcBuilder.NpcStyle.Merchant,
                ProceduralNpcBuilder.NpcStyle.Wizard,
                ProceduralNpcBuilder.NpcStyle.Woman,
                ProceduralNpcBuilder.NpcStyle.Woodcutter,
                ProceduralNpcBuilder.NpcStyle.Hunter,
                ProceduralNpcBuilder.NpcStyle.Herbalist,
                ProceduralNpcBuilder.NpcStyle.Fisherman,
                ProceduralNpcBuilder.NpcStyle.VillageYouth
            };

            for (int i = 0; i < allStyles.Length; i++)
            {
                ProceduralNpcBuilder.NpcStyle style = allStyles[i];
                GameObject saved = BuildSinglePatrolPrefab(style, maleBase, femBase, maleIdleCtrl, femIdleCtrl);
                if (saved != null) result[style] = saved;
            }

            Debug.Log($"<color=#00FF88>✓ {result.Count} Prefab Warga Patroli Profesi Realistis siap di {PatrolPrefabDir}</color>");
            return result;
        }

        private static GameObject GetOrBuildPatrolPrefab(ProceduralNpcBuilder.NpcStyle style)
        {
            string path = PatrolPrefabDir + "/Villager_Patrol_" + style + ".prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            GameObject maleBase = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabMalePath);
            GameObject femBase  = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFemPath);
            if (maleBase == null && femBase == null) return null;

            EnsureFolder("Assets/_Project/Prefabs");
            EnsureFolder("Assets/_Project/Prefabs/Villagers");
            EnsureFolder(PatrolPrefabDir);
            EnsureFolder("Assets/_Project/Art/Characters");

            RuntimeAnimatorController maleIdleCtrl = GetOrCreateIdleController(MaleIdleCtrlPath, MaleIdleFbxPath, "VillagerMaleIdle");
            RuntimeAnimatorController femIdleCtrl  = GetOrCreateIdleController(FemIdleCtrlPath,  FemIdleFbxPath,  "VillagerFemaleIdle");
            return BuildSinglePatrolPrefab(style, maleBase, femBase, maleIdleCtrl, femIdleCtrl);
        }

        private static GameObject BuildSinglePatrolPrefab(
            ProceduralNpcBuilder.NpcStyle style,
            GameObject maleBase, GameObject femBase,
            RuntimeAnimatorController maleIdleCtrl,
            RuntimeAnimatorController femIdleCtrl)
        {
            StylizedVillagerDresser.OutfitConfig outfit = GetPatrolOutfit(style);
            GameObject src = outfit.isFemale
                ? (femBase != null ? femBase : maleBase)
                : (maleBase != null ? maleBase : femBase);
            if (src == null) return null;

            string outPath = PatrolPrefabDir + "/Villager_Patrol_" + style + ".prefab";
            GameObject tempGo = (GameObject)PrefabUtility.InstantiatePrefab(src);
            try
            {
                PrefabUtility.UnpackPrefabInstance(tempGo, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                tempGo.name = "Villager_Patrol_" + style;
                TrySetNpcTag(tempGo);

                // Terapkan tubuh manusia realistis seragam + kostum & perlengkapan profesi unik
                StylizedVillagerDresser.DressCharacterRig(tempGo, outfit);

                // Variasi tinggi badan manusia alami antar profesi (tetap realistis & proporsional)
                tempGo.transform.localScale = Vector3.one * GetNaturalHeightScale(style);

                // Animator Idle bernapas alami (langkah berjalan ditambahkan mulus di NpcMover.LateUpdate)
                var anim = tempGo.GetComponentInChildren<Animator>();
                if (anim != null)
                {
                    RuntimeAnimatorController ctrl = outfit.isFemale ? (femIdleCtrl ?? maleIdleCtrl) : (maleIdleCtrl ?? femIdleCtrl);
                    if (ctrl != null) anim.runtimeAnimatorController = ctrl;
                    anim.applyRootMotion = false;
                    anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }

                // Collider interaksi [E] & fisik
                var col = tempGo.GetComponent<CapsuleCollider>();
                if (col == null) col = tempGo.AddComponent<CapsuleCollider>();
                col.radius = 0.40f;
                col.height = 1.80f;
                col.center = new Vector3(0f, 0.90f, 0f);

                // Komponen patroli & animasi melangkah Humanoid realistis
                var mover = tempGo.GetComponent<NpcMover>();
                if (mover == null) mover = tempGo.AddComponent<NpcMover>();
                mover.moveSpeed = 1.35f;
                mover.turnSpeed = 6.0f;
                mover.stopDistance = 0.6f;
                mover.waitTimeAtWaypoint = 4.0f;
                mover.playerDetectRadius = 3.5f;
                mover.pauseWhenPlayerNear = true;
                if (outfit.hasWizardStaff)
                {
                    mover.walkingStaff = tempGo.transform.Find("Wizard_MysticStaff");
                }

                // Komponen dialog [E]
                var dlg = tempGo.GetComponent<NpcDialogue>();
                if (dlg == null) dlg = tempGo.AddComponent<NpcDialogue>();
                dlg.prompt = "Tekan E untuk berbicara";

                return PrefabUtility.SaveAsPrefabAsset(tempGo, outPath);
            }
            finally
            {
                if (tempGo != null) Object.DestroyImmediate(tempGo);
            }
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  PERBARUI SEMUA NPC LAMA DI SCENE AKTIF (MEMPERTAHANKAN DIALOG & RUTE!)
        // ─────────────────────────────────────────────────────────────────────────
        private static int UpgradeExistingNpcsInScene(
            Scene scene, Dictionary<ProceduralNpcBuilder.NpcStyle, GameObject> patrolPrefabs)
        {
            var candidates = new List<GameObject>();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                if (roots[r] == null) continue;
                CollectUpgradeableNpcs(roots[r].transform, candidates);
            }

            int upgraded = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                GameObject oldGo = candidates[i];
                if (oldGo == null) continue;

                ProceduralNpcBuilder.NpcStyle style = InferStyleFromNpcName(oldGo.name);
                GameObject pf;
                if (!patrolPrefabs.TryGetValue(style, out pf) || pf == null) continue;

                // Simpan seluruh konfigurasi identitas, posisi, dialog, & rute patroli lama
                string npcName     = oldGo.name;
                Transform parent   = oldGo.transform.parent;
                int siblingIdx     = oldGo.transform.GetSiblingIndex();
                Vector3 pos        = oldGo.transform.position;
                Quaternion rot     = oldGo.transform.rotation;

                NpcDialogue oldDlg = oldGo.GetComponent<NpcDialogue>();
                string savedNpcId  = oldDlg != null ? oldDlg.npcId : null;
                string savedPrompt = oldDlg != null ? oldDlg.prompt : "Tekan E untuk berbicara";
                DialogueData savedDialogue = oldDlg != null ? oldDlg.dialogue : null;

                NpcMover oldMover  = oldGo.GetComponent<NpcMover>();
                bool hadMover      = oldMover != null;
                List<Vector3> savedWaypoints = (oldMover != null && oldMover.waypoints != null)
                    ? new List<Vector3>(oldMover.waypoints)
                    : null;
                float savedSpeed   = oldMover != null ? oldMover.moveSpeed : 1.35f;
                float savedTurn    = oldMover != null ? oldMover.turnSpeed : 6.0f;
                float savedStop    = oldMover != null ? oldMover.stopDistance : 0.6f;
                float savedWait    = oldMover != null ? oldMover.waitTimeAtWaypoint : 4.0f;
                float savedDetect  = oldMover != null ? oldMover.playerDetectRadius : 3.5f;
                bool savedPause    = oldMover == null || oldMover.pauseWhenPlayerNear;

                Object.DestroyImmediate(oldGo);

                GameObject newGo = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
                if (newGo == null) newGo = Object.Instantiate(pf, parent);
                newGo.name = npcName;
                newGo.transform.SetSiblingIndex(siblingIdx);
                newGo.transform.position = pos;
                newGo.transform.rotation = rot;
                TrySetNpcTag(newGo);

                // Pulihkan NpcDialogue
                var newDlg = newGo.GetComponent<NpcDialogue>() ?? newGo.AddComponent<NpcDialogue>();
                if (!string.IsNullOrEmpty(savedNpcId)) newDlg.npcId = savedNpcId;
                newDlg.prompt = string.IsNullOrEmpty(savedPrompt) ? "Tekan E untuk berbicara" : savedPrompt;
                if (savedDialogue != null) newDlg.dialogue = savedDialogue;

                // Pulihkan NpcMover (atau hapus jika NPC lama memang berdiri diam tanpa NpcMover)
                var newMover = newGo.GetComponent<NpcMover>();
                if (hadMover)
                {
                    if (newMover == null) newMover = newGo.AddComponent<NpcMover>();
                    newMover.moveSpeed = savedSpeed;
                    newMover.turnSpeed = savedTurn;
                    newMover.stopDistance = savedStop;
                    newMover.waitTimeAtWaypoint = savedWait;
                    newMover.playerDetectRadius = savedDetect;
                    newMover.pauseWhenPlayerNear = savedPause;
                    if (savedWaypoints != null && savedWaypoints.Count > 0)
                        newMover.SetWaypoints(savedWaypoints);
                }
                else if (newMover != null)
                {
                    Object.DestroyImmediate(newMover);
                }

                upgraded++;
            }

            return upgraded;
        }

        private static void CollectUpgradeableNpcs(Transform cur, List<GameObject> results)
        {
            if (cur == null) return;

            // Lewati kelompok Crafting_Villagers & Villager_PemimpinDesa_Sumur (ditangani langsung oleh CraftingVillagerSetupTool)
            if (cur.name == "Crafting_Villagers" || cur.name == "Villager_PemimpinDesa_Sumur")
                return;

            // Lewati Menara Penjaga (pemanah di menara adalah bagian dari Tower.cs)
            if (cur.GetComponent<Tower>() != null || cur.name == "Villager_Archer_Guardian")
                return;

            bool hasMover    = cur.GetComponent<NpcMover>() != null;
            bool hasDialogue = cur.GetComponent<NpcDialogue>() != null;
            bool isWorkVillager = cur.GetComponent<Eldara.NPC.VillagerWorkBehaviour>() != null;
            bool looksLikeNpc = cur.name.StartsWith("NPC_") || cur.name.StartsWith("Villager_Peasant");

            if (!isWorkVillager && (hasMover || (hasDialogue && looksLikeNpc)))
            {
                results.Add(cur.gameObject);
                return; // Jangan turun ke child NPC ini
            }

            for (int i = 0; i < cur.childCount; i++)
                CollectUpgradeableNpcs(cur.GetChild(i), results);
        }

        public static ProceduralNpcBuilder.NpcStyle InferStyleFromNpcName(string npcName)
        {
            if (string.IsNullOrEmpty(npcName)) return ProceduralNpcBuilder.NpcStyle.Farmer;
            string n = npcName.ToLowerInvariant();

            if (n.Contains("dukun") || n.Contains("penyihir") || n.Contains("peri") || n.Contains("kuil") || n.Contains("wizard"))
                return ProceduralNpcBuilder.NpcStyle.Wizard;
            if (n.Contains("nenek") || n.Contains("jamu") || n.Contains("herbal"))
                return ProceduralNpcBuilder.NpcStyle.Herbalist;
            if (n.Contains("penenun") || n.Contains("gadis") || n.Contains("pedagangikan") || n.Contains("plaza") || n.Contains("woman"))
                return ProceduralNpcBuilder.NpcStyle.Woman;
            if (n.Contains("kepala") || n.Contains("pedagang") || n.Contains("merchant"))
                return ProceduralNpcBuilder.NpcStyle.Merchant;
            if (n.Contains("penjaga") || n.Contains("pandaibesi") || n.Contains("mandor") || n.Contains("gerbang") || n.Contains("guard"))
                return ProceduralNpcBuilder.NpcStyle.Guard;
            if (n.Contains("penebang") || n.Contains("penambang") || n.Contains("woodcutter"))
                return ProceduralNpcBuilder.NpcStyle.Woodcutter;
            if (n.Contains("pemburu") || n.Contains("penjelajah") || n.Contains("hunter"))
                return ProceduralNpcBuilder.NpcStyle.Hunter;
            if (n.Contains("nelayan") || n.Contains("kapten") || n.Contains("fisherman"))
                return ProceduralNpcBuilder.NpcStyle.Fisherman;
            if (n.Contains("pemuda") || n.Contains("kurir") || n.Contains("youth"))
                return ProceduralNpcBuilder.NpcStyle.VillageYouth;

            return ProceduralNpcBuilder.NpcStyle.Farmer;
        }

        private static float GetNaturalHeightScale(ProceduralNpcBuilder.NpcStyle style)
        {
            switch (style)
            {
                case ProceduralNpcBuilder.NpcStyle.Guard:        return 1.03f;
                case ProceduralNpcBuilder.NpcStyle.Woodcutter:   return 1.02f;
                case ProceduralNpcBuilder.NpcStyle.Woman:        return 0.96f;
                case ProceduralNpcBuilder.NpcStyle.Herbalist:    return 0.94f;
                case ProceduralNpcBuilder.NpcStyle.VillageYouth: return 0.97f;
                default:                                         return 1.00f;
            }
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  KOSTUM 10 PROFESI WARGA PATROLI (SATU MODEL REALISTIS, BEDA PROFESI!)
        // ─────────────────────────────────────────────────────────────────────────
        public static StylizedVillagerDresser.OutfitConfig GetPatrolOutfit(ProceduralNpcBuilder.NpcStyle style)
        {
            switch (style)
            {
                case ProceduralNpcBuilder.NpcStyle.Guard:
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "Patrol_Guard", isFemale = false,
                        skinColor = Hex(0xdca076), hairColor = Hex(0x3a2414), eyeIrisColor = Hex(0x2c4e72),
                        shirtColor = Hex(0x22427c), vestColor = new Color(0f, 0f, 0f, 0f),
                        beltColor = Hex(0x3a2214), pantsColor = Hex(0x2a2e36),
                        bootColor = Hex(0x241a12), hatColor = Hex(0x88909c), hatBandColor = Hex(0xa61e24),
                        mantleColor = Hex(0x981c24), accentGoldColor = Hex(0xdca834),
                        rolledSleeves = false, hasMustache = true,
                        hasArmorPlate = true, hasShoulderCape = true, capeLengthScale = 0.76f, hasBeltSword = true,
                        hatStyle = StylizedVillagerDresser.HatStyle.GuardHelmet,
                        hairStyle = StylizedVillagerDresser.HairStyle.ShortMale
                    };

                case ProceduralNpcBuilder.NpcStyle.Farmer:
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "Patrol_Farmer", isFemale = false,
                        skinColor = Hex(0xd69666), hairColor = Hex(0x342114), eyeIrisColor = Hex(0x4a2e16),
                        shirtColor = Hex(0xebe0be), vestColor = Hex(0x4b7438),
                        beltColor = Hex(0x6e321e), pantsColor = Hex(0x664a30),
                        bootColor = Hex(0x3b281a), hatColor = Hex(0xdfb856), hatBandColor = Hex(0x8c2e20),
                        rolledSleeves = true, hasMustache = true,
                        hatStyle = StylizedVillagerDresser.HatStyle.FarmerStrawHat,
                        hairStyle = StylizedVillagerDresser.HairStyle.ShortMale
                    };

                case ProceduralNpcBuilder.NpcStyle.Merchant:
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "Patrol_Merchant", isFemale = false,
                        skinColor = Hex(0xdba076), hairColor = Hex(0x241a14), eyeIrisColor = Hex(0x4e3218),
                        shirtColor = Hex(0x8c222a), vestColor = Hex(0x621820),
                        beltColor = Hex(0x3e2214), pantsColor = Hex(0x382820),
                        bootColor = Hex(0x261a14), hatColor = Hex(0x7c1c26), hatBandColor = Hex(0xdcb036),
                        mantleColor = Hex(0x6c1620), accentGoldColor = Hex(0xe2b63a),
                        rolledSleeves = false, hasMustache = true, hasBeard = true,
                        hasShoulderCape = true, capeLengthScale = 0.82f,
                        hasRobeSkirt = true, skirtColor = Hex(0x6e1a22),
                        hasSatchel = true, hasScrollCase = true,
                        hatStyle = StylizedVillagerDresser.HatStyle.MerchantBeret,
                        hairStyle = StylizedVillagerDresser.HairStyle.ShortMale
                    };

                case ProceduralNpcBuilder.NpcStyle.Wizard:
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "Patrol_Wizard", isFemale = false,
                        skinColor = Hex(0xe4b48e), hairColor = Hex(0xd8dce4), eyeIrisColor = Hex(0x3474a8),
                        shirtColor = Hex(0x243074), vestColor = Hex(0x1b2458),
                        beltColor = Hex(0x4a2a18), pantsColor = Hex(0x1d2448),
                        bootColor = Hex(0x2a1d14), hatColor = Hex(0x222e6c), hatBandColor = Hex(0xdcb43c),
                        accentGoldColor = Hex(0xe0b840),
                        rolledSleeves = false, hasScarf = true, scarfColor = Hex(0x32569c),
                        hasMustache = true, hasLongBeard = true,
                        hasRobeSkirt = true, skirtColor = Hex(0x222e6e),
                        hasWizardStaff = true,
                        hatStyle = StylizedVillagerDresser.HatStyle.WizardHat,
                        hairStyle = StylizedVillagerDresser.HairStyle.ShortMale
                    };

                case ProceduralNpcBuilder.NpcStyle.Woman:
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "Patrol_Woman", isFemale = true,
                        skinColor = Hex(0xe2a880), hairColor = Hex(0x261610), eyeIrisColor = Hex(0x4a2c16),
                        shirtColor = Hex(0x2c7e52), vestColor = new Color(0f, 0f, 0f, 0f),
                        beltColor = Hex(0x7c4424), pantsColor = Hex(0x286242),
                        bootColor = Hex(0x462e1e), hatColor = Hex(0xc84e62), hatBandColor = Hex(0xf2ba48),
                        rolledSleeves = false, hasApron = true, apronColor = Hex(0xf4eedc),
                        hasScarf = true, scarfColor = Hex(0xdfa83e),
                        hasRobeSkirt = true, skirtColor = Hex(0x28704a),
                        hasSatchel = true,
                        hatStyle = StylizedVillagerDresser.HatStyle.GathererRibbon,
                        hairStyle = StylizedVillagerDresser.HairStyle.BraidsFemale
                    };

                case ProceduralNpcBuilder.NpcStyle.Woodcutter:
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "Patrol_Woodcutter", isFemale = false,
                        skinColor = Hex(0xd29264), hairColor = Hex(0x281a12), eyeIrisColor = Hex(0x462c16),
                        shirtColor = Hex(0x8e3422), vestColor = Hex(0x4a3422),
                        beltColor = Hex(0x342014), pantsColor = Hex(0x382e26),
                        bootColor = Hex(0x221912), hatColor = Hex(0x78281c), hatBandColor = Hex(0xcfa044),
                        rolledSleeves = true, hasMustache = true, hasBeard = true, hasBeltAxe = true,
                        hatStyle = StylizedVillagerDresser.HatStyle.BuilderBandana,
                        hairStyle = StylizedVillagerDresser.HairStyle.ShortMale
                    };

                case ProceduralNpcBuilder.NpcStyle.Hunter:
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "Patrol_Hunter", isFemale = false,
                        skinColor = Hex(0xd89a6e), hairColor = Hex(0x3c2818), eyeIrisColor = Hex(0x2d5434),
                        shirtColor = Hex(0x2e542a), vestColor = Hex(0x523822),
                        beltColor = Hex(0x382414), pantsColor = Hex(0x423a2c),
                        bootColor = Hex(0x2c2014), hatColor = Hex(0x284c26), hatBandColor = Hex(0x704a26),
                        mantleColor = Hex(0x244622),
                        rolledSleeves = false, hasShoulderCape = true, capeLengthScale = 0.72f, hasQuiver = true,
                        hatStyle = StylizedVillagerDresser.HatStyle.HunterHood,
                        hairStyle = StylizedVillagerDresser.HairStyle.ShortMale
                    };

                case ProceduralNpcBuilder.NpcStyle.Herbalist:
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "Patrol_Herbalist", isFemale = true,
                        skinColor = Hex(0xd89e76), hairColor = Hex(0xc8ccd4), eyeIrisColor = Hex(0x4e4028),
                        shirtColor = Hex(0x4a724e), vestColor = new Color(0f, 0f, 0f, 0f),
                        beltColor = Hex(0x6e4826), pantsColor = Hex(0x3d5c40),
                        bootColor = Hex(0x3a261a), hatColor = Hex(0x6c8c58), hatBandColor = Hex(0xe2b846),
                        rolledSleeves = false, hasApron = true, apronColor = Hex(0xefe8d2),
                        hasScarf = true, scarfColor = Hex(0xd6a640),
                        hasRobeSkirt = true, skirtColor = Hex(0x446848),
                        hasSatchel = true,
                        hatStyle = StylizedVillagerDresser.HatStyle.HerbalistKerchief,
                        hairStyle = StylizedVillagerDresser.HairStyle.BunFemale
                    };

                case ProceduralNpcBuilder.NpcStyle.Fisherman:
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "Patrol_Fisherman", isFemale = false,
                        skinColor = Hex(0xd69768), hairColor = Hex(0x2b1e14), eyeIrisColor = Hex(0x2c5270),
                        shirtColor = Hex(0x246288), vestColor = Hex(0x6c482a),
                        beltColor = Hex(0x3c2616), pantsColor = Hex(0x52483c),
                        bootColor = Hex(0x222a32), hatColor = Hex(0xcba65e), hatBandColor = Hex(0x1d4c6e),
                        rolledSleeves = true, hasMustache = true, hasBeard = true, hasBaitPouch = true,
                        hatStyle = StylizedVillagerDresser.HatStyle.FishermanCaping,
                        hairStyle = StylizedVillagerDresser.HairStyle.ShortMale
                    };

                case ProceduralNpcBuilder.NpcStyle.VillageYouth:
                default:
                    return new StylizedVillagerDresser.OutfitConfig
                    {
                        key = "Patrol_VillageYouth", isFemale = false,
                        skinColor = Hex(0xe4ac84), hairColor = Hex(0x5a3218), eyeIrisColor = Hex(0x385e3c),
                        shirtColor = Hex(0xc86c28), vestColor = Hex(0x583c24),
                        beltColor = Hex(0x3e2616), pantsColor = Hex(0x384252),
                        bootColor = Hex(0x34241a), hatColor = Hex(0x664226), hatBandColor = Hex(0x3c2616),
                        rolledSleeves = true, hasScarf = true, scarfColor = Hex(0xb42c24),
                        hasSatchel = true,
                        hatStyle = StylizedVillagerDresser.HatStyle.CourierCap,
                        hairStyle = StylizedVillagerDresser.HairStyle.ShortMale
                    };
            }
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  ANIMATOR CONTROLLER IDLE PRIA & WANITA (KEVIN IGLESIAS)
        // ─────────────────────────────────────────────────────────────────────────
        private static RuntimeAnimatorController GetOrCreateIdleController(string ctrlPath, string fbxPath, string stateName)
        {
            EnsureFolder("Assets/_Project/Art/Characters");
            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);

            AnimationClip idleClip = null;
            Object[] fbxAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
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
                ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
                var sm = ctrl.layers[0].stateMachine;
                var st = sm.AddState(stateName);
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

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
        }

        private static void TrySetNpcTag(GameObject go)
        {
            try { go.tag = "NPC"; }
            catch { }
        }

        private static void EnsureFolder(string fullPath)
        {
            if (AssetDatabase.IsValidFolder(fullPath)) return;
            int slash = fullPath.LastIndexOf('/');
            if (slash <= 0) return;
            EnsureFolder(fullPath.Substring(0, slash));
            if (!AssetDatabase.IsValidFolder(fullPath))
                AssetDatabase.CreateFolder(fullPath.Substring(0, slash), fullPath.Substring(slash + 1));
        }
    }
}
#endif

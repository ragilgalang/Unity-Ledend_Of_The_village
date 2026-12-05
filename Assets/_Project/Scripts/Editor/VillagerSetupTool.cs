#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Tool untuk mengintegrasikan model 3D Peasant Nolant sebagai Villager (Warga Desa) di Legenda Desa Eldara.
    /// - Mengonfigurasi model FBX Peasant Nolant agar kompatibel dengan sistem URP.
    /// - Membangun Prefab Villager lengkap dengan Collider, NpcMover, dan NpcDialogue.
    /// - Menempatkan Warga Desa di alun-alun dan permukiman dengan rute patroli hidup.
    /// </summary>
    public static class VillagerSetupTool
    {
        private const string FbxPath = "Assets/_Project/Art/Characters/Peasant_Nolant.fbx";
        private const string PrefabDir = "Assets/_Project/Prefabs";
        private const string PrefabPath = "Assets/_Project/Prefabs/Villager_Peasant.prefab";

        [InitializeOnLoadMethod]
        private static void AutoIntegrateOnLoad()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorPrefs.GetBool("Eldara_Peasant_Colored_Applied_V3", false) && System.IO.File.Exists(PeasantTextureGenerator.TexturePath)) return;
                if (Application.isPlaying) return;

                IntegrateVillagers();
                EditorPrefs.SetBool("Eldara_Peasant_Colored_Applied_V3", true);
            };
        }

        [MenuItem("Eldara/NPC/Integrasikan Peasant Nolant Sebagai Warga Desa", priority = 30)]
        public static void IntegrateVillagers()
        {
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (modelAsset == null)
            {
                Debug.LogWarning($"[VillagerSetupTool] FBX tidak ditemukan di '{FbxPath}'. Memeriksa impor...");
                AssetDatabase.Refresh();
                modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
                if (modelAsset == null)
                {
                    Debug.LogError($"[VillagerSetupTool] Gagal memuat {FbxPath}. Pastikan file FBX ada di folder.");
                    return;
                }
            }

            // Pastikan folder prefabs tersedia
            if (!AssetDatabase.IsValidFolder(PrefabDir))
            {
                AssetDatabase.CreateFolder("Assets/_Project", "Prefabs");
            }

            // Buat / ambil Material URP dengan tekstur berwarna lengkap (Topi Jerami, Baju Hijau, Kulit, Celana, Sepatu)
            var mat = AssetDatabase.LoadAssetAtPath<Material>(PeasantTextureGenerator.MaterialPath);
            if (!mat)
            {
                PeasantTextureGenerator.GenerateTextureAndMaterial();
                mat = AssetDatabase.LoadAssetAtPath<Material>(PeasantTextureGenerator.MaterialPath);
            }

            // Bersihkan SEMUA objek sementara/stray di scene root yang tersisa di posisi (0,0,0) atau bernama Villager_Peasant
            CleanUpStrayVillagers();

            GameObject prefab = null;

            // Bangun Template GameObject untuk dijadikan Prefab
            var tempGo = Object.Instantiate(modelAsset);
            try
            {
                tempGo.name = "Villager_Peasant";
                tempGo.tag = "NPC";

                // Normalisasi Skala jika diperlukan (target tinggi ~1.75m - 1.85m)
                NormalizeScale(tempGo);

                // Terapkan material berwarna ke seluruh renderer (badan & topi jerami)
                if (mat != null)
                {
                    foreach (var r in tempGo.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = new Material[r.sharedMaterials.Length];
                        for (int m = 0; m < mats.Length; m++) mats[m] = mat;
                        r.sharedMaterials = mats;
                    }
                }

                // Pasang Capsule Collider untuk interaksi dan tabrakan fisik
                var col = tempGo.GetComponent<CapsuleCollider>();
                if (!col) col = tempGo.AddComponent<CapsuleCollider>();
                col.radius = 0.42f;
                col.height = 1.85f;
                col.center = new Vector3(0, 0.92f, 0);

                // Pasang NpcDialogue untuk percakapan interaktif tombol [E]
                var dlg = tempGo.GetComponent<NpcDialogue>();
                if (!dlg) dlg = tempGo.AddComponent<NpcDialogue>();
                dlg.prompt = "Tekan E untuk berbicara";

                // Pasang NpcMover untuk rute patroli dan keliling desa
                var mover = tempGo.GetComponent<NpcMover>();
                if (!mover) mover = tempGo.AddComponent<NpcMover>();
                mover.moveSpeed = 1.35f;
                mover.turnSpeed = 6.0f;
                mover.playerDetectRadius = 3.5f;
                mover.pauseWhenPlayerNear = true;

                // Simpan murni sebagai Prefab asset (BUKAN Connect ke scene aktif agar tidak tertinggal di 0,0,0)
                prefab = PrefabUtility.SaveAsPrefabAsset(tempGo, PrefabPath);

                Debug.Log($"<color=#00FF88>✓ Prefab Villager Peasant berhasil dibuat di:</color> {PrefabPath}");
            }
            finally
            {
                // Musnahkan tempGo dari scene sebelum operasi scene apapun
                if (tempGo != null) Object.DestroyImmediate(tempGo);
            }

            if (prefab == null)
            {
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            }

            // Bersihkan sekali lagi memastikan tidak ada instance tersisa di scene root
            CleanUpStrayVillagers();

            // Tempatkan / perbarui 4 Warga Desa di Scene yang sedang terbuka (di bawah '--- NPCs ---')
            if (prefab != null)
            {
                SpawnVillagersInScene(prefab, mat, saveScene: true);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        /// <summary>
        /// Dipanggil dari SceneSetupTool agar 4 Warga Desa patroli selalu hadir menggunakan model Villager Realistis terpadu.
        /// </summary>
        public static void SpawnPeasantVillagersInActiveScene(bool saveScene = false)
        {
            UnifiedVillagerSetupTool.EnsureRegistered();
            SpawnUnifiedTownsfolkInScene(saveScene);
        }

        private static void SpawnUnifiedTownsfolkInScene(bool saveScene)
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.isLoaded || scene.name == "MainMenu") return;

            var npcRoot = GameObject.Find("--- NPCs ---");
            if (!npcRoot) npcRoot = new GameObject("--- NPCs ---");

            var villagerData = new (string name, ProceduralNpcBuilder.NpcStyle style, Vector3 pos, float yaw, string dialog, Vector3[] waypoints)[]
            {
                (
                    "NPC_Warga_Nolant_Ladang",
                    ProceduralNpcBuilder.NpcStyle.Farmer,
                    new Vector3(-13.5f, 0.14f, 2.5f),
                    110f,
                    "Panen gandum tahun ini cukup melimpah berkat tanah subur Eldara! Tapi kami harus bergegas memasukkan karung ke lumbung sebelum malam tiba.",
                    new Vector3[] {
                        new Vector3(-13.5f, 0.14f,  2.5f),
                        new Vector3(-18.0f, 0.14f,  6.0f),
                        new Vector3(-11.0f, 0.14f,  9.5f),
                        new Vector3(-13.5f, 0.14f,  2.5f)
                    }
                ),
                (
                    "NPC_Warga_Nolant_Plaza",
                    ProceduralNpcBuilder.NpcStyle.Woman,
                    new Vector3(4.5f, 0.05f, 5.5f),
                    220f,
                    "Alun-alun desa terasa begitu damai di siang hari. Konon sumur batu di tengah plaza ini dibangun oleh pendiri pertama Eldara ratusan tahun lalu.",
                    new Vector3[] {
                        new Vector3( 4.5f, 0.05f,  5.5f),
                        new Vector3( 6.5f, 0.05f, -3.0f),
                        new Vector3(-3.5f, 0.05f, -4.5f),
                        new Vector3(-5.5f, 0.05f,  3.5f),
                        new Vector3( 4.5f, 0.05f,  5.5f)
                    }
                ),
                (
                    "NPC_Warga_Nolant_GerbangSelatan",
                    ProceduralNpcBuilder.NpcStyle.Guard,
                    new Vector3(-4.0f, 0.05f, -32.0f),
                    15f,
                    "Aku sedang memeriksa pasak pagar kayu di batas selatan. Penjaga gerbang bilang gerbang portal goblin di seberang jurang mulai bergejolak!",
                    new Vector3[] {
                        new Vector3(-4.0f, 0.05f, -32.0f),
                        new Vector3( 4.0f, 0.05f, -32.0f),
                        new Vector3( 0.0f, 0.05f, -24.0f),
                        new Vector3(-4.0f, 0.05f, -32.0f)
                    }
                ),
                (
                    "NPC_Warga_Nolant_PenebangRimba",
                    ProceduralNpcBuilder.NpcStyle.Woodcutter,
                    new Vector3(18.0f, 0.05f, 16.5f),
                    200f,
                    "Salam kawan! Jika kamu perlu balok kayu untuk memperkuat barikade menara, jangan ragu mengambil sisa tebangan kami.",
                    new Vector3[] {
                        new Vector3( 18.0f, 0.05f, 16.5f),
                        new Vector3( 24.0f, 0.05f,  8.0f),
                        new Vector3( 15.0f, 0.05f,  4.5f),
                        new Vector3( 18.0f, 0.05f, 16.5f)
                    }
                )
            };

            foreach (var (vName, style, pos, yaw, dialog, waypoints) in villagerData)
            {
                var existing = npcRoot.transform.Find(vName);
                if (existing != null) Object.DestroyImmediate(existing.gameObject);

                var go = ProceduralNpcBuilder.BuildNpc(style, pos, Quaternion.Euler(0f, yaw, 0f), npcRoot.transform, vName);
                if (go == null) continue;

                var mover = go.GetComponent<NpcMover>();
                if (mover != null)
                {
                    mover.waypoints = new List<Vector3>(waypoints);
                    mover.moveSpeed = 1.25f;
                    mover.waitTimeAtWaypoint = Random.Range(3f, 5f);
                }

                var dlg = go.GetComponent<NpcDialogue>();
                if (dlg != null)
                {
                    dlg.prompt = "Tekan E untuk berbicara";
                    dlg.dialogue = CreateDialogueAsset(vName, dialog);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (saveScene) EditorSceneManager.SaveScene(scene);
            Debug.Log($"<color=#00FF88>✓ 4 Warga Desa patroli (Model Realistis Terpadu) berhasil ditempatkan di {scene.name}!</color>");
        }

        private static void CleanUpStrayVillagers()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.isLoaded) return;

            var roots = scene.GetRootGameObjects();
            foreach (var root in roots)
            {
                if (root == null) continue;
                if (root.name == "Villager_Peasant" ||
                    (root.name.Contains("Villager_Peasant") && root.transform.parent == null) ||
                    (root.name.StartsWith("Peasant_Nolant") && root.transform.parent == null))
                {
                    Debug.Log($"[VillagerSetupTool] Membersihkan stray instance '{root.name}' di scene root.");
                    Object.DestroyImmediate(root);
                }
            }
        }

        private static void NormalizeScale(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;

            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);

            float currentHeight = b.size.y;
            if (currentHeight > 0.001f)
            {
                // Jika tinggi jauh di bawah 1m (misal 0.018m satuan cm) atau terlalu raksasa
                if (currentHeight < 1.0f || currentHeight > 3.0f)
                {
                    float factor = 1.8f / currentHeight;
                    go.transform.localScale = Vector3.one * factor;
                    Debug.Log($"[VillagerSetupTool] Skala otomatis disesuaikan dengan faktor {factor:F2} agar tinggi pas 1.8m.");
                }
            }
        }

        private static void EnsureUrpMaterials(GameObject model)
        {
            var urpShader = Shader.Find("Universal Render Pipeline/Lit");
            if (!urpShader) urpShader = Shader.Find("URP/Lit");
            if (!urpShader) urpShader = Shader.Find("Standard");
            var renderers = model.GetComponentsInChildren<Renderer>(true);

            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && mats[i].shader != null)
                    {
                        string sName = mats[i].shader.name;
                        // Jika shader Standard Built-in yang sering pink di URP, alihkan ke URP Lit
                        if (sName.Contains("Standard") && !sName.Contains("Universal") && urpShader != null)
                        {
                            mats[i].shader = urpShader;
                        }
                    }
                }
            }
        }

        private static void SpawnVillagersInScene(GameObject prefab, Material mat, bool saveScene = true)
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name == "MainMenu") return;

            var npcRoot = GameObject.Find("--- NPCs ---");
            if (!npcRoot) npcRoot = new GameObject("--- NPCs ---");

            var villagerData = new (string name, Vector3 pos, float yaw, string dialog, Vector3[] waypoints)[]
            {
                (
                    "NPC_Warga_Nolant_Ladang",
                    new Vector3(-13.5f, 0.14f, 2.5f),
                    110f,
                    "Panen gandum tahun ini cukup melimpah berkat tanah subur Eldara! Tapi kami harus bergegas memasukkan karung ke lumbung sebelum malam tiba.",
                    new Vector3[] {
                        new Vector3(-13.5f, 0.14f,  2.5f),
                        new Vector3(-18.0f, 0.14f,  6.0f),
                        new Vector3(-11.0f, 0.14f,  9.5f),
                        new Vector3(-13.5f, 0.14f,  2.5f)
                    }
                ),
                (
                    "NPC_Warga_Nolant_Plaza",
                    new Vector3(4.5f, 0.05f, 5.5f),
                    220f,
                    "Alun-alun desa terasa begitu damai di siang hari. Konon sumur batu di tengah plaza ini dibangun oleh pendiri pertama Eldara ratusan tahun lalu.",
                    new Vector3[] {
                        new Vector3( 4.5f, 0.05f,  5.5f),
                        new Vector3( 6.5f, 0.05f, -3.0f),
                        new Vector3(-3.5f, 0.05f, -4.5f),
                        new Vector3(-5.5f, 0.05f,  3.5f),
                        new Vector3( 4.5f, 0.05f,  5.5f)
                    }
                ),
                (
                    "NPC_Warga_Nolant_GerbangSelatan",
                    new Vector3(-4.0f, 0.05f, -32.0f),
                    15f,
                    "Aku sedang memeriksa pasak pagar kayu di batas selatan. Penjaga gerbang bilang gerbang portal goblin di seberang jurang mulai bergejolak!",
                    new Vector3[] {
                        new Vector3(-4.0f, 0.05f, -32.0f),
                        new Vector3( 4.0f, 0.05f, -32.0f),
                        new Vector3( 0.0f, 0.05f, -24.0f),
                        new Vector3(-4.0f, 0.05f, -32.0f)
                    }
                ),
                (
                    "NPC_Warga_Nolant_PenebangRimba",
                    new Vector3(18.0f, 0.05f, 16.5f),
                    200f,
                    "Salam kawan! Jika kamu perlu balok kayu untuk memperkuat barikade menara, jangan ragu mengambil sisa tebangan kami.",
                    new Vector3[] {
                        new Vector3( 18.0f, 0.05f, 16.5f),
                        new Vector3( 24.0f, 0.05f,  8.0f),
                        new Vector3( 15.0f, 0.05f,  4.5f),
                        new Vector3( 18.0f, 0.05f, 16.5f)
                    }
                )
            };

            foreach (var (vName, pos, yaw, dialog, waypoints) in villagerData)
            {
                var existing = npcRoot.transform.Find(vName);
                if (existing != null) Object.DestroyImmediate(existing.gameObject);

                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, npcRoot.transform);
                go.name = vName;
                go.transform.position = pos;
                go.transform.rotation = Quaternion.Euler(0, yaw, 0);

                if (mat != null)
                {
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = new Material[r.sharedMaterials.Length];
                        for (int m = 0; m < mats.Length; m++) mats[m] = mat;
                        r.sharedMaterials = mats;
                    }
                }

                var mover = go.GetComponent<NpcMover>();
                if (mover != null)
                {
                    mover.waypoints = new List<Vector3>(waypoints);
                    mover.moveSpeed = 1.25f;
                    mover.waitTimeAtWaypoint = Random.Range(3f, 5f);
                }

                var dlg = go.GetComponent<NpcDialogue>();
                if (dlg != null)
                {
                    dlg.prompt = "Tekan E untuk berbicara";
                    dlg.dialogue = CreateDialogueAsset(vName, dialog);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (saveScene) EditorSceneManager.SaveScene(scene);
            Debug.Log($"<color=#00FF88>✓ 4 Warga Desa (Villager Peasant Nolant) berhasil ditempatkan di {scene.name}!</color>");
        }

        private static DialogueData CreateDialogueAsset(string npcName, string text)
        {
            string dir = "Assets/_Project/Dialogues";
            if (!AssetDatabase.IsValidFolder(dir))
            {
                AssetDatabase.CreateFolder("Assets/_Project", "Dialogues");
            }

            string path = $"{dir}/{npcName}_Dialogue.asset";
            var existing = AssetDatabase.LoadAssetAtPath<DialogueData>(path);
            if (existing != null)
            {
                existing.lines = new[] { new DialogueData.Line { speaker = "Warga Desa Eldara", text = text } };
                EditorUtility.SetDirty(existing);
                return existing;
            }

            var asset = ScriptableObject.CreateInstance<DialogueData>();
            asset.lines = new[] { new DialogueData.Line { speaker = "Warga Desa Eldara", text = text } };
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
#endif

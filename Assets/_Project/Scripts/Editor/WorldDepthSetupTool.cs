#if UNITY_EDITOR
using System;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Editor Tool untuk membangun & menyimpan kedalaman dunia bawah tanah 64 meter (Tanah & Batu)
    /// secara otomatis pada SampleScene maupun SwampBiome tanpa membuat ukuran file scene membengkak.
    /// </summary>
    public static class WorldDepthSetupTool
    {
        private const string AssetFolder = "Assets/_Project/Art/Environment/Underground";
        private const string DirtMatPath = AssetFolder + "/M_Underground_Dirt.mat";
        private const string StoneMatPath = AssetFolder + "/M_Underground_Stone.mat";

        private static bool NeedsRebuildInActiveScene()
        {
            var existing = GameObject.Find(WorldUndergroundDepth.RootObjectName);
            if (existing == null) return true;
            var marker = existing.GetComponent<WorldUndergroundDepth>();
            if (marker == null || marker.meshVersion < WorldUndergroundDepth.CurrentMeshVersion)
                return true;
            var mf = existing.GetComponentInChildren<MeshFilter>();
            return mf == null || mf.sharedMesh == null;
        }

        [InitializeOnLoadMethod]
        private static void AutoApplyOnLoad()
        {
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.sceneOpened += OnSceneOpened;

            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;

                var scene = SceneManager.GetActiveScene();
                if (!scene.IsValid() || !scene.isLoaded || scene.name == "MainMenu") return;

                if (NeedsRebuildInActiveScene())
                {
                    ApplyUndergroundDepthToActiveScene(saveScene: true);
                }
            };
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!scene.IsValid() || scene.name == "MainMenu") return;

            if (NeedsRebuildInActiveScene())
            {
                ApplyUndergroundDepthToActiveScene(saveScene: true);
            }
        }

        [MenuItem("Eldara/Dunia/Buat Kedalaman Tanah & Batu (64m)", priority = 15)]
        public static void ApplyMenu()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Hentikan Play Mode", "Silakan keluar dari Play Mode terlebih dahulu.", "OK");
                return;
            }

            ApplyUndergroundDepthToActiveScene(saveScene: true);
        }

        public static GameObject ApplyUndergroundDepthToActiveScene(bool saveScene = false)
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name == "MainMenu") return null;

            EnsureFolder("Assets/_Project/Art", "Environment");
            EnsureFolder("Assets/_Project/Art/Environment", "Underground");

            Material dirtMat = GetOrCreateDirtMaterial();
            Material stoneMat = GetOrCreateStoneMaterial();

            Bounds groundBounds = WorldUndergroundDepth.DetectGroundBounds(out SwampBiomeGenerator swampGen);
            float sizeX = Mathf.Max(40f, groundBounds.size.x);
            float sizeZ = Mathf.Max(40f, groundBounds.size.z);
            float surfaceBaseY = swampGen != null ? 0f : groundBounds.max.y;
            float bottomY = surfaceBaseY - WorldUndergroundDepth.DefaultDepthMeters;

            Func<float, float, float> sampler = null;
            bool carveCaveZones = false;
            if (swampGen != null)
            {
                sampler = (wx, wz) => swampGen.Height(wx, wz);
            }
            else if (scene.name.Contains("SampleScene") || GameObject.Find(SmoothMinecraftWorldGenerator.TerrainRootName) != null)
            {
                sampler = SmoothMinecraftWorldGenerator.SampleHeight;
                carveCaveZones = true;
            }

            string safeSceneName = string.IsNullOrEmpty(scene.name) ? "Default" : scene.name;
            string meshPath = $"{AssetFolder}/Mesh_Underground_{safeSceneName}_64m.asset";

            Mesh generated = WorldUndergroundDepth.GenerateStrataMesh(
                groundBounds.center.x, groundBounds.center.z,
                sizeX, sizeZ,
                surfaceBaseY, bottomY,
                WorldUndergroundDepth.DefaultDirtThickness,
                sampler,
                carveCaveZones
            );

            Mesh meshAsset = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (meshAsset == null)
            {
                AssetDatabase.CreateAsset(generated, meshPath);
                meshAsset = generated;
            }
            else
            {
                meshAsset.Clear();
                EditorUtility.CopySerialized(generated, meshAsset);
                UnityEngine.Object.DestroyImmediate(generated);
                EditorUtility.SetDirty(meshAsset);
            }

            GameObject root = WorldUndergroundDepth.BuildForActiveScene(dirtMat, stoneMat, meshAsset);
            if (root != null)
            {
                var navMod = root.GetComponent<NavMeshModifier>();
                if (navMod == null) navMod = root.AddComponent<NavMeshModifier>();
                navMod.ignoreFromBuild = true;
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (saveScene)
            {
                EditorSceneManager.SaveScene(scene);
            }

            SceneView.RepaintAll();
            Debug.Log($"<color=#00FF88>✓ Kedalaman dunia 64m (Tanah & Batu) berhasil dipasang pada scene '{scene.name}' (Y = 0 s.d. -64m)!</color>");
            return root;
        }

        private static Material GetOrCreateDirtMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(DirtMatPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, DirtMatPath);
            }
            else if (mat.shader != shader && shader != null)
            {
                mat.shader = shader;
            }

            var dirtTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/SlavicWorld/Textures/Pobbles_Sand_Dirt.png")
                       ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/GoblinBiome/Terrain/T_Goblin_Mud.png");

            WorldUndergroundDepth.ApplyLitProps(
                mat,
                dirtTex,
                new Color(0.86f, 0.74f, 0.60f, 1f),
                0.05f,
                new Color(0.06f, 0.04f, 0.025f)
            );

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateStoneMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(StoneMatPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, StoneMatPath);
            }
            else if (mat.shader != shader && shader != null)
            {
                mat.shader = shader;
            }

            const string normPath = "Assets/_Project/Art/MedievalVillage/Textures/T_RockTrim_Normal.png";
            var importer = AssetImporter.GetAtPath(normPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }

            var stoneTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/GoblinBiome/Terrain/T_Goblin_Rock.png")
                        ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/MedievalVillage/Textures/T_RockTrim_BaseColor.png");
            var normTex  = AssetDatabase.LoadAssetAtPath<Texture2D>(normPath);

            WorldUndergroundDepth.ApplyLitProps(
                mat,
                stoneTex,
                new Color(0.85f, 0.86f, 0.89f, 1f),
                0.10f,
                new Color(0.05f, 0.05f, 0.055f)
            );

            if (normTex != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normTex);
                mat.EnableKeyword("_NORMALMAP");
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.75f);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string parent, string folderName)
        {
            string full = $"{parent}/{folderName}";
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }
    }
}
#endif

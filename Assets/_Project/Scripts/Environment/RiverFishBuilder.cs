using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Eldara.OceanWorld;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Eldara
{
    /// <summary>
    /// Pembangun & pemelihara aset ikan sungai/danau realistis (100% non-kotak, animasi renang GPU)
    /// terinspirasi ikan sungai Minecraft (Salmon Kecil/Sedang/Besar, Salmon Perak, Kod Sungai, & Trout Sungai).
    /// Menyimpan mesh & material secara persisten di Editor agar selalu aman saat scene disimpan & dimuat ulang.
    /// </summary>
    public static class RiverFishBuilder
    {
        private const string AssetDir = "Assets/_Project/Art/Environment/RiverFish";
        private const string MatPath  = AssetDir + "/M_River_RealisticFish.mat";

        private static readonly FishSpecies[] RiverSpecies =
        {
            FishSpecies.Salmon,
            FishSpecies.RiverSilverSalmon,
            FishSpecies.Cod,
            FishSpecies.RiverTrout
        };

        private static Material cachedMat;
        private static readonly Dictionary<FishSpecies, Mesh> CachedMeshes = new Dictionary<FishSpecies, Mesh>();

        public static Material GetOrCreateSharedFishMaterial()
        {
#if UNITY_EDITOR
            EnsureAssetFolder();
            Shader sh = Shader.Find("Eldara/OceanFish")
                     ?? Shader.Find("Universal Render Pipeline/Lit")
                     ?? Shader.Find("Standard");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null)
            {
                mat = new Material(sh) { name = "M_River_RealisticFish" };
                ConfigureFishMaterial(mat);
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            else
            {
                if (sh != null && mat.shader != sh) mat.shader = sh;
                ConfigureFishMaterial(mat);
                EditorUtility.SetDirty(mat);
            }
            cachedMat = mat;
            return mat;
#else
            if (cachedMat == null)
            {
                cachedMat = OceanFishFactory.CreateSharedFishMaterial();
                ConfigureFishMaterial(cachedMat);
            }
            return cachedMat;
#endif
        }

        private static void ConfigureFishMaterial(Material mat)
        {
            if (mat == null) return;
            mat.enableInstancing = true;
            if (mat.HasProperty("_Gloss"))            mat.SetFloat("_Gloss", 0.76f);
            if (mat.HasProperty("_SpecStrength"))     mat.SetFloat("_SpecStrength", 0.72f);
            if (mat.HasProperty("_RimStrength"))      mat.SetFloat("_RimStrength", 0.44f);
            if (mat.HasProperty("_ScaleStrength"))    mat.SetFloat("_ScaleStrength", 0.38f);
            if (mat.HasProperty("_CausticsStrength")) mat.SetFloat("_CausticsStrength", 0.34f);
            if (mat.HasProperty("_WaveFreq"))         mat.SetFloat("_WaveFreq", 5.2f);
            if (mat.HasProperty("_SwimSpeed"))        mat.SetFloat("_SwimSpeed", 7.8f);
            if (mat.HasProperty("_SwimAmp"))          mat.SetFloat("_SwimAmp", 0.085f);
        }

        public static Mesh GetOrCreatePersistentFishMesh(FishSpecies species)
        {
#if UNITY_EDITOR
            EnsureAssetFolder();
            string meshPath = AssetDir + "/RiverFish_" + species + ".asset";
            Mesh built = OceanFishFactory.GetOrBuildSpeciesMesh(species);

            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing == null)
            {
                Mesh copy = Object.Instantiate(built);
                copy.name = "RiverFish_" + species;
                AssetDatabase.CreateAsset(copy, meshPath);
                CachedMeshes[species] = copy;
                return copy;
            }

            // Perbarui isi mesh di tempat agar GUID aset tetap utuh & perubahan anatomi langsung aktif
            EditorUtility.CopySerialized(built, existing);
            existing.name = "RiverFish_" + species;
            EditorUtility.SetDirty(existing);
            CachedMeshes[species] = existing;
            return existing;
#else
            Mesh cached;
            if (CachedMeshes.TryGetValue(species, out cached) && cached != null)
                return cached;
            Mesh built = OceanFishFactory.GetOrBuildSpeciesMesh(species);
            CachedMeshes[species] = built;
            return built;
#endif
        }

        /// <summary>
        /// Melahirkan kawanan ikan sungai realistis (Salmon Minecraft ukuran Kecil/Sedang/Besar,
        /// Salmon Perak, Kod Sungai, dan Trout Sungai) ke dalam danau/sungai secara alami per-kedalaman.
        /// </summary>
        public static void SpawnLakeFishSchools(
            Transform lakeRoot,
            Transform fishGroup,
            float boundHalfX,
            float boundHalfZ,
            float waterSurfaceLocalY,
            float maxLakeDepth,
            int totalFishCount,
            bool isVillageLake,
            int seed = 4027)
        {
            Material sharedMat = GetOrCreateSharedFishMaterial();
            var rng = new System.Random(seed);

            // Siapkan seluruh mesh spesies terlebih dahulu
            for (int i = 0; i < RiverSpecies.Length; i++)
                GetOrCreatePersistentFishMesh(RiverSpecies[i]);

            int count = Mathf.Max(6, totalFishCount);
            int schoolSize = 4;
            int schoolCount = Mathf.CeilToInt(count / (float)schoolSize);

            // Daftar pola spesies per kawanan: didominasi Salmon (ikonik sungai Minecraft), lalu Perak, Kod, Trout
            FishSpecies[] schoolTypes =
            {
                FishSpecies.Salmon,
                FishSpecies.Salmon,
                FishSpecies.RiverSilverSalmon,
                FishSpecies.Salmon,
                FishSpecies.Cod,
                FishSpecies.RiverTrout,
                FishSpecies.Salmon,
                FishSpecies.RiverSilverSalmon,
                FishSpecies.Cod,
                FishSpecies.RiverTrout
            };

            int spawned = 0;
            for (int sc = 0; sc < schoolCount && spawned < count; sc++)
            {
                FishSpecies sp = schoolTypes[sc % schoolTypes.Length];
                FishSpeciesProfile prof = OceanFishFactory.GetProfile(sp);
                Mesh mesh = GetOrCreatePersistentFishMesh(sp);

                // Pusat awal kawanan berada di area air yang cukup dalam
                float schoolAng = (float)rng.NextDouble() * Mathf.PI * 2f;
                float schoolFrac = 0.16f + (float)rng.NextDouble() * 0.56f;
                float centerX = Mathf.Cos(schoolAng) * boundHalfX * schoolFrac;
                float centerZ = Mathf.Sin(schoolAng) * boundHalfZ * schoolFrac;

                // Sebar kawanan di 3 strata kedalaman proporsional terhadap kedalaman danau (dangkal, menengah, dan dalam)
                int stratum = sc % 3;
                float minD, maxD;
                if (stratum == 0)
                {
                    minD = 0.70f;
                    maxD = Mathf.Max(1.80f, maxLakeDepth * 0.30f);
                }
                else if (stratum == 1)
                {
                    minD = Mathf.Max(1.80f, maxLakeDepth * 0.30f);
                    maxD = Mathf.Max(minD + 0.8f, maxLakeDepth * 0.60f);
                }
                else
                {
                    minD = Mathf.Max(3.20f, maxLakeDepth * 0.58f);
                    maxD = Mathf.Max(minD + 0.8f, maxLakeDepth - 0.95f);
                }
                float schoolDepth = waterSurfaceLocalY - Mathf.Lerp(minD, maxD, (float)rng.NextDouble());

                float schoolYaw = (float)rng.NextDouble() * 360f;
                float schoolSpeed = Mathf.Lerp(prof.minSpeed * 0.72f, prof.maxSpeed * 0.78f, (float)rng.NextDouble());

                for (int m = 0; m < schoolSize && spawned < count; m++)
                {
                    spawned++;
                    float ox = ((float)rng.NextDouble() - 0.5f) * 2.4f;
                    float oz = ((float)rng.NextDouble() - 0.5f) * 2.8f;
                    float oy = ((float)rng.NextDouble() - 0.5f) * 0.55f;

                    float fx = Mathf.Clamp(centerX + ox, -boundHalfX * 0.86f, boundHalfX * 0.86f);
                    float fz = Mathf.Clamp(centerZ + oz, -boundHalfZ * 0.86f, boundHalfZ * 0.86f);

                    float localFloorY = SampleLocalLakeFloorY(lakeRoot, fx, fz, waterSurfaceLocalY, maxLakeDepth, isVillageLake, boundHalfX, boundHalfZ);
                    float fy = Mathf.Clamp(schoolDepth + oy, localFloorY + 0.50f, waterSurfaceLocalY - 0.48f);

                    // Khusus Salmon: gunakan 3 tingkatan ukuran seperti di sungai Minecraft (Kecil, Sedang, Besar)
                    float scale;
                    string sizeTag = "";
                    if (sp == FishSpecies.Salmon)
                    {
                        int tier = (spawned + m) % 3;
                        if (tier == 0)      { scale = 0.72f + (float)rng.NextDouble() * 0.10f; sizeTag = "_Small"; }
                        else if (tier == 1) { scale = 0.96f + (float)rng.NextDouble() * 0.14f; sizeTag = "_Medium"; }
                        else                { scale = 1.24f + (float)rng.NextDouble() * 0.16f; sizeTag = "_Large"; }
                    }
                    else
                    {
                        scale = Mathf.Lerp(prof.minScale, prof.maxScale, (float)rng.NextDouble());
                    }

                    var fishGo = new GameObject($"RiverFish_{prof.displayName}{sizeTag}_{spawned}");
                    fishGo.transform.SetParent(fishGroup, false);
                    fishGo.transform.localPosition = new Vector3(fx, fy, fz);
                    fishGo.transform.localRotation = Quaternion.Euler(0f, schoolYaw + ((float)rng.NextDouble() - 0.5f) * 28f, 0f);
                    fishGo.transform.localScale = Vector3.one * scale;

                    var mf = fishGo.AddComponent<MeshFilter>();
                    mf.sharedMesh = mesh;

                    var mr = fishGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = sharedMat;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = false;

                    float fishSpeed = schoolSpeed * (0.90f + (float)rng.NextDouble() * 0.22f);
                    float phase = (float)rng.NextDouble() * 100f;
                    float animFreq = prof.swimFreq * (0.92f + (float)rng.NextDouble() * 0.18f);

                    var swimmer = fishGo.AddComponent<RiverFishSwimmer>();
                    swimmer.Configure(
                        origin: lakeRoot,
                        halfX: boundHalfX,
                        halfZ: boundHalfZ,
                        depthY: fy,
                        speed: fishSpeed,
                        offset: phase,
                        waterSurfY: waterSurfaceLocalY,
                        maxDepth: maxLakeDepth,
                        villageLake: isVillageLake,
                        gpuSwimFreq: animFreq,
                        gpuSwimAmp: prof.swimAmp
                    );
                }
            }

#if UNITY_EDITOR
            AssetDatabase.SaveAssets();
#endif
        }

        public static float SampleLocalLakeFloorY(
            Transform lakeRoot, float localX, float localZ,
            float waterSurfaceLocalY, float maxLakeDepth,
            bool isVillageLake, float boundHalfX, float boundHalfZ)
        {
            if (isVillageLake && lakeRoot != null)
            {
                Vector3 wp = lakeRoot.TransformPoint(new Vector3(localX, 0f, localZ));
                return SmoothMinecraftWorldGenerator.SampleHeight(wp.x, wp.z) - lakeRoot.position.y;
            }

            float nx = localX / Mathf.Max(1f, boundHalfX * 1.15f);
            float nz = localZ / Mathf.Max(1f, boundHalfZ * 1.15f);
            float rNorm = Mathf.Clamp01(Mathf.Sqrt(nx * nx + nz * nz));
            return waterSurfaceLocalY - maxLakeDepth * Mathf.Cos(rNorm * Mathf.PI * 0.5f);
        }

#if UNITY_EDITOR
        private static void EnsureAssetFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art"))
                AssetDatabase.CreateFolder("Assets/_Project", "Art");
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/Environment"))
                AssetDatabase.CreateFolder("Assets/_Project/Art", "Environment");
            if (!AssetDatabase.IsValidFolder(AssetDir))
                AssetDatabase.CreateFolder("Assets/_Project/Art/Environment", "RiverFish");
        }
#endif
    }
}

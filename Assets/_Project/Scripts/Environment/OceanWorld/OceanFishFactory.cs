using System.Collections.Generic;
using UnityEngine;

namespace Eldara.OceanWorld
{
    /// <summary>
    /// Spesies ikan laut realistis (non-kotak) terinspirasi ragam ikan laut Minecraft.
    /// </summary>
    public enum FishSpecies
    {
        Cod,           // Ikan Kod (perairan sejuk / sedang)
        Salmon,        // Ikan Salmon (perairan sejuk / dalam)
        Pufferfish,    // Ikan Buntal berduri 3D (terumbu hangat)
        Clownfish,     // Ikan Badut oranye-putih bergaris hitam (terumbu dangkal)
        BlueTang,      // Ikan Dori biru safir berekor kuning (terumbu & laut terbuka)
        MoorishIdol,   // Ikan Bendera hitam-putih-emas bersirip panjang (terumbu hangat)
        Butterflyfish,     // Ikan Kupu-Kupu kuning-putih bermasker mata (terumbu hangat)
        Parrotfish,        // Ikan Kakatua toska-magenta berekor sabit (terumbu karang)
        RiverSilverSalmon, // Ikan Salmon Sungai Perak (perairan sungai/danau jernih)
        RiverTrout         // Ikan Trout Sungai berbintik dengan pita merah muda berkilau
    }

    public struct FishSpeciesProfile
    {
        public string displayName;
        public float minScale;
        public float maxScale;
        public float minSpeed;
        public float maxSpeed;
        public float swimFreq;
        public float swimAmp;
        public int schoolMin;
        public int schoolMax;
        public bool prefersWarmReef;
        public bool prefersDeepWater;
    }

    /// <summary>
    /// Generator mesh 3D organik & halus untuk 8 spesies ikan laut (nol bentuk kubus/kotak):
    /// tubuh lofted anatomis, sirip ekor/punggung/dada/perut melengkung, mata 3D mengkilap,
    /// duri kerucut 3D pada ikan buntal, dan pewarnaan pola per-vertex + GPU Instancing.
    /// </summary>
    public static class OceanFishFactory
    {
        enum TailShape
        {
            Forked,
            RoundedPaddle,
            Wedge,
            LyreCrescent
        }

        struct AnatomySpec
        {
            public float length;          // panjang badan moncong -> pangkal ekor
            public float maxHalfW;        // setengah lebar maksimum
            public float maxHalfH;        // setengah tinggi maksimum
            public float frontExp;        // posisi puncak ketebalan tubuh (0.55..0.85)
            public float widthPow;        // kelengkungan lebar
            public float heightPow;       // kelengkungan tinggi
            public float dorsalSharpness; // ketajaman punggung (0.5..1.0)
            public float bellySharpness;  // ketajaman perut (0.5..1.0)
            public float archHeight;      // lengkung punggung (+Y)
            public float peduncleW;       // setengah lebar pangkal ekor
            public float peduncleH;       // setengah tinggi pangkal ekor
            public float snoutTaper;      // panjang lancip moncong

            public TailShape tailShape;
            public float tailLength;
            public float tailHeight;
            public float tailForkDepth;

            public bool doubleDorsal;
            public float dorsalStartU;
            public float dorsalEndU;
            public float dorsalHeight;
            public float dorsalSweep;
            public bool hasStreamer;      // sirip pita panjang (Moorish Idol)
            public float streamerLength;

            public float analStartU;
            public float analEndU;
            public float analHeight;

            public float pecU;
            public float pecYRatio;
            public float pecLength;
            public float pecWidth;
            public float pecAngleDeg;

            public float eyeU;
            public float eyeYRatio;
            public float eyeRadius;
            public Color irisColor;

            public Color dorsalFinBase;
            public Color dorsalFinTip;
            public Color tailFinBase;
            public Color tailFinTip;
            public Color tailFinEdge;
            public Color pecFinBase;
            public Color pecFinTip;
            public Color analFinBase;
            public Color analFinTip;

            public bool hasSpines;
            public bool hasAdiposeFin;    // sirip lemak kecil khas Salmon & Trout di belakang sirip punggung
        }

        static readonly Dictionary<FishSpecies, Mesh> MeshCache = new Dictionary<FishSpecies, Mesh>();

        static readonly int PropPhaseOffset = Shader.PropertyToID("_PhaseOffset");
        static readonly int PropSwimSpeed   = Shader.PropertyToID("_SwimSpeed");
        static readonly int PropSwimAmp     = Shader.PropertyToID("_SwimAmp");

        public static FishSpeciesProfile GetProfile(FishSpecies species)
        {
            switch (species)
            {
                case FishSpecies.Cod:
                    return new FishSpeciesProfile
                    {
                        displayName = "Cod",
                        minScale = 0.85f, maxScale = 1.20f,
                        minSpeed = 1.9f,  maxSpeed = 2.9f,
                        swimFreq = 7.2f,  swimAmp = 0.080f,
                        schoolMin = 4,    schoolMax = 6,
                        prefersWarmReef = false, prefersDeepWater = true
                    };
                case FishSpecies.Salmon:
                    return new FishSpeciesProfile
                    {
                        displayName = "Salmon",
                        minScale = 0.90f, maxScale = 1.28f,
                        minSpeed = 2.3f,  maxSpeed = 3.4f,
                        swimFreq = 8.4f,  swimAmp = 0.088f,
                        schoolMin = 4,    schoolMax = 6,
                        prefersWarmReef = false, prefersDeepWater = true
                    };
                case FishSpecies.Pufferfish:
                    return new FishSpeciesProfile
                    {
                        displayName = "Pufferfish",
                        minScale = 0.82f, maxScale = 1.15f,
                        minSpeed = 1.1f,  maxSpeed = 1.7f,
                        swimFreq = 9.5f,  swimAmp = 0.052f,
                        schoolMin = 1,    schoolMax = 2,
                        prefersWarmReef = true, prefersDeepWater = false
                    };
                case FishSpecies.Clownfish:
                    return new FishSpeciesProfile
                    {
                        displayName = "Clownfish",
                        minScale = 0.85f, maxScale = 1.18f,
                        minSpeed = 1.5f,  maxSpeed = 2.3f,
                        swimFreq = 9.2f,  swimAmp = 0.082f,
                        schoolMin = 3,    schoolMax = 5,
                        prefersWarmReef = true, prefersDeepWater = false
                    };
                case FishSpecies.BlueTang:
                    return new FishSpeciesProfile
                    {
                        displayName = "BlueTang",
                        minScale = 0.85f, maxScale = 1.22f,
                        minSpeed = 2.0f,  maxSpeed = 3.0f,
                        swimFreq = 8.0f,  swimAmp = 0.074f,
                        schoolMin = 3,    schoolMax = 5,
                        prefersWarmReef = true, prefersDeepWater = false
                    };
                case FishSpecies.MoorishIdol:
                    return new FishSpeciesProfile
                    {
                        displayName = "MoorishIdol",
                        minScale = 0.88f, maxScale = 1.18f,
                        minSpeed = 1.6f,  maxSpeed = 2.4f,
                        swimFreq = 6.8f,  swimAmp = 0.072f,
                        schoolMin = 2,    schoolMax = 3,
                        prefersWarmReef = true, prefersDeepWater = false
                    };
                case FishSpecies.Butterflyfish:
                    return new FishSpeciesProfile
                    {
                        displayName = "Butterflyfish",
                        minScale = 0.85f, maxScale = 1.16f,
                        minSpeed = 1.6f,  maxSpeed = 2.4f,
                        swimFreq = 7.6f,  swimAmp = 0.070f,
                        schoolMin = 2,    schoolMax = 4,
                        prefersWarmReef = true, prefersDeepWater = false
                    };
                case FishSpecies.RiverSilverSalmon:
                    return new FishSpeciesProfile
                    {
                        displayName = "RiverSilverSalmon",
                        minScale = 0.78f, maxScale = 1.24f,
                        minSpeed = 2.2f,  maxSpeed = 3.3f,
                        swimFreq = 8.6f,  swimAmp = 0.088f,
                        schoolMin = 3,    schoolMax = 6,
                        prefersWarmReef = false, prefersDeepWater = true
                    };
                case FishSpecies.RiverTrout:
                    return new FishSpeciesProfile
                    {
                        displayName = "RiverTrout",
                        minScale = 0.76f, maxScale = 1.18f,
                        minSpeed = 1.9f,  maxSpeed = 2.9f,
                        swimFreq = 8.0f,  swimAmp = 0.082f,
                        schoolMin = 3,    schoolMax = 5,
                        prefersWarmReef = false, prefersDeepWater = true
                    };
                default: // Parrotfish
                    return new FishSpeciesProfile
                    {
                        displayName = "Parrotfish",
                        minScale = 0.88f, maxScale = 1.24f,
                        minSpeed = 2.0f,  maxSpeed = 3.1f,
                        swimFreq = 7.4f,  swimAmp = 0.082f,
                        schoolMin = 3,    schoolMax = 5,
                        prefersWarmReef = true, prefersDeepWater = false
                    };
            }
        }

        /// <summary>
        /// Membuat material ikan bersama memakai shader URP "Eldara/OceanFish".
        /// </summary>
        public static Material CreateSharedFishMaterial()
        {
            Shader sh = Shader.Find("Eldara/OceanFish");
            if (sh == null)
                sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            var mat = new Material(sh)
            {
                name = "M_OceanWorld_Fish",
                enableInstancing = true
            };
            if (mat.HasProperty("_Gloss"))            mat.SetFloat("_Gloss", 0.74f);
            if (mat.HasProperty("_SpecStrength"))     mat.SetFloat("_SpecStrength", 0.70f);
            if (mat.HasProperty("_RimStrength"))      mat.SetFloat("_RimStrength", 0.42f);
            if (mat.HasProperty("_ScaleStrength"))    mat.SetFloat("_ScaleStrength", 0.36f);
            if (mat.HasProperty("_CausticsStrength")) mat.SetFloat("_CausticsStrength", 0.32f);
            if (mat.HasProperty("_WaveFreq"))         mat.SetFloat("_WaveFreq", 5.2f);
            return mat;
        }

        /// <summary>
        /// Membuat 1 instance ikan 3D organik lengkap dengan MaterialPropertyBlock per-ikan.
        /// </summary>
        public static GameObject CreateFish(
            FishSpecies species,
            Transform parent,
            Material sharedMaterial,
            float phaseOffset,
            float swimSpeed,
            out MeshRenderer meshRenderer,
            out MaterialPropertyBlock mpb)
        {
            FishSpeciesProfile prof = GetProfile(species);
            var go = new GameObject("Fish_" + prof.displayName);
            go.transform.SetParent(parent, false);
            float sc = Random.Range(prof.minScale, prof.maxScale);
            go.transform.localScale = Vector3.one * sc;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetOrBuildSpeciesMesh(species);

            meshRenderer = go.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = sharedMaterial;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            meshRenderer.receiveShadows = false;

            mpb = new MaterialPropertyBlock();
            mpb.SetFloat(PropPhaseOffset, phaseOffset);
            mpb.SetFloat(PropSwimSpeed, swimSpeed);
            mpb.SetFloat(PropSwimAmp, prof.swimAmp);
            meshRenderer.SetPropertyBlock(mpb);

            return go;
        }

        public static void UpdateSwimParams(MeshRenderer mr, MaterialPropertyBlock mpb, float swimSpeed, float swimAmp)
        {
            if (mr == null || mpb == null) return;
            mpb.SetFloat(PropSwimSpeed, swimSpeed);
            mpb.SetFloat(PropSwimAmp, swimAmp);
            mr.SetPropertyBlock(mpb);
        }

        public static Mesh GetOrBuildSpeciesMesh(FishSpecies species)
        {
            Mesh cached;
            if (MeshCache.TryGetValue(species, out cached) && cached != null)
                return cached;

            Mesh built = BuildSpeciesMesh(species);
            MeshCache[species] = built;
            return built;
        }

        static Mesh BuildSpeciesMesh(FishSpecies species)
        {
            AnatomySpec spec = GetAnatomy(species);

            var verts  = new List<Vector3>(700);
            var colors = new List<Color>(700);
            var uvs    = new List<Vector2>(700);
            var tris   = new List<int>(2000);

            // 1. Tubuh organik lofted (28 cincin x 16 segmen -> lengkungan & garis warna super halus)
            BuildLoftedBody(species, spec, verts, colors, uvs, tris);

            // 2. Sirip ekor (caudal fin)
            BuildCaudalFin(spec, verts, colors, uvs, tris);

            // 3. Sirip punggung (dorsal fin, tunggal / ganda / pita panjang Moorish Idol)
            if (spec.doubleDorsal)
            {
                BuildDorsalFin(spec, spec.dorsalStartU, spec.dorsalStartU + 0.20f, spec.dorsalHeight, 0.06f, false, verts, colors, uvs, tris);
                BuildDorsalFin(spec, spec.dorsalStartU + 0.25f, spec.dorsalEndU, spec.dorsalHeight * 0.72f, 0.05f, false, verts, colors, uvs, tris);
            }
            else
            {
                BuildDorsalFin(spec, spec.dorsalStartU, spec.dorsalEndU, spec.dorsalHeight, spec.dorsalSweep, spec.hasStreamer, verts, colors, uvs, tris);
            }

            // 3b. Sirip lemak kecil (adipose fin) khas ikan Salmon & Trout sungai
            if (spec.hasAdiposeFin)
            {
                BuildDorsalFin(spec, 0.78f, 0.87f, spec.dorsalHeight * 0.34f, 0.025f, false, verts, colors, uvs, tris);
            }

            // 4. Sirip bawah belakang (anal fin)
            BuildAnalFin(spec, verts, colors, uvs, tris);

            // 5. Sepasang sirip dada (pectoral fins) & sirip perut (pelvic fins)
            BuildPectoralFin(spec,  1f, verts, colors, uvs, tris);
            BuildPectoralFin(spec, -1f, verts, colors, uvs, tris);
            BuildPelvicFin(spec,  1f, verts, colors, uvs, tris);
            BuildPelvicFin(spec, -1f, verts, colors, uvs, tris);

            // 6. Sepasang mata 3D menonjol dengan iris & pupil glossy
            BuildEyes(spec, verts, colors, uvs, tris);

            // 7. Duri 3D kerucut halus khusus Ikan Buntal (Pufferfish)
            if (spec.hasSpines)
                BuildPufferSpines(species, spec, verts, colors, uvs, tris);

            var mesh = new Mesh { name = "FishMesh_" + species };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            // Perlebar bounds sedikit untuk deformasi animasi renang di vertex shader
            Bounds b = mesh.bounds;
            b.Expand(new Vector3(0.35f, 0.15f, 0.15f));
            mesh.bounds = b;
            return mesh;
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  PROFIL ANATOMI & PEWARNAAN 8 SPESIES
        // ─────────────────────────────────────────────────────────────────────────
        static AnatomySpec GetAnatomy(FishSpecies species)
        {
            switch (species)
            {
                case FishSpecies.Cod:
                    return new AnatomySpec
                    {
                        length = 0.68f, maxHalfW = 0.088f, maxHalfH = 0.125f,
                        frontExp = 0.72f, widthPow = 0.85f, heightPow = 0.78f,
                        dorsalSharpness = 0.72f, bellySharpness = 0.82f, archHeight = 0.015f,
                        peduncleW = 0.018f, peduncleH = 0.032f, snoutTaper = 0.025f,
                        tailShape = TailShape.Forked, tailLength = 0.17f, tailHeight = 0.115f, tailForkDepth = 0.36f,
                        doubleDorsal = true, dorsalStartU = 0.28f, dorsalEndU = 0.82f, dorsalHeight = 0.088f, dorsalSweep = 0.05f,
                        analStartU = 0.56f, analEndU = 0.82f, analHeight = 0.062f,
                        pecU = 0.28f, pecYRatio = -0.22f, pecLength = 0.145f, pecWidth = 0.055f, pecAngleDeg = 38f,
                        eyeU = 0.135f, eyeYRatio = 0.22f, eyeRadius = 0.024f,
                        irisColor = new Color(0.86f, 0.78f, 0.44f),
                        dorsalFinBase = new Color(0.45f, 0.41f, 0.29f), dorsalFinTip = new Color(0.70f, 0.65f, 0.50f),
                        tailFinBase   = new Color(0.47f, 0.43f, 0.31f), tailFinTip   = new Color(0.68f, 0.63f, 0.49f), tailFinEdge = new Color(0.36f, 0.33f, 0.24f),
                        pecFinBase    = new Color(0.68f, 0.64f, 0.52f), pecFinTip    = new Color(0.84f, 0.80f, 0.70f),
                        analFinBase   = new Color(0.66f, 0.62f, 0.51f), analFinTip   = new Color(0.80f, 0.76f, 0.66f)
                    };

                case FishSpecies.Salmon:
                    return new AnatomySpec
                    {
                        length = 0.90f, maxHalfW = 0.090f, maxHalfH = 0.136f,
                        frontExp = 0.78f, widthPow = 0.82f, heightPow = 0.76f,
                        dorsalSharpness = 0.68f, bellySharpness = 0.78f, archHeight = 0.015f,
                        peduncleW = 0.020f, peduncleH = 0.036f, snoutTaper = 0.036f,
                        tailShape = TailShape.Forked, tailLength = 0.22f, tailHeight = 0.146f, tailForkDepth = 0.44f,
                        doubleDorsal = false, dorsalStartU = 0.39f, dorsalEndU = 0.61f, dorsalHeight = 0.098f, dorsalSweep = 0.062f,
                        analStartU = 0.65f, analEndU = 0.84f, analHeight = 0.068f,
                        pecU = 0.26f, pecYRatio = -0.28f, pecLength = 0.165f, pecWidth = 0.060f, pecAngleDeg = 35f,
                        eyeU = 0.118f, eyeYRatio = 0.20f, eyeRadius = 0.024f,
                        irisColor = new Color(0.84f, 0.88f, 0.76f),
                        dorsalFinBase = new Color(0.66f, 0.28f, 0.25f), dorsalFinTip = new Color(0.36f, 0.31f, 0.30f),
                        tailFinBase   = new Color(0.68f, 0.30f, 0.26f), tailFinTip   = new Color(0.38f, 0.32f, 0.31f), tailFinEdge = new Color(0.24f, 0.19f, 0.19f),
                        pecFinBase    = new Color(0.56f, 0.36f, 0.32f), pecFinTip    = new Color(0.76f, 0.62f, 0.58f),
                        analFinBase   = new Color(0.72f, 0.38f, 0.32f), analFinTip   = new Color(0.84f, 0.66f, 0.60f),
                        hasAdiposeFin = true
                    };

                case FishSpecies.RiverSilverSalmon:
                    return new AnatomySpec
                    {
                        length = 0.84f, maxHalfW = 0.084f, maxHalfH = 0.128f,
                        frontExp = 0.77f, widthPow = 0.82f, heightPow = 0.76f,
                        dorsalSharpness = 0.68f, bellySharpness = 0.80f, archHeight = 0.012f,
                        peduncleW = 0.019f, peduncleH = 0.034f, snoutTaper = 0.032f,
                        tailShape = TailShape.Forked, tailLength = 0.21f, tailHeight = 0.138f, tailForkDepth = 0.45f,
                        doubleDorsal = false, dorsalStartU = 0.40f, dorsalEndU = 0.60f, dorsalHeight = 0.092f, dorsalSweep = 0.058f,
                        analStartU = 0.66f, analEndU = 0.84f, analHeight = 0.064f,
                        pecU = 0.26f, pecYRatio = -0.27f, pecLength = 0.158f, pecWidth = 0.056f, pecAngleDeg = 35f,
                        eyeU = 0.120f, eyeYRatio = 0.21f, eyeRadius = 0.023f,
                        irisColor = new Color(0.86f, 0.90f, 0.92f),
                        dorsalFinBase = new Color(0.32f, 0.42f, 0.46f), dorsalFinTip = new Color(0.54f, 0.60f, 0.64f),
                        tailFinBase   = new Color(0.34f, 0.44f, 0.48f), tailFinTip   = new Color(0.50f, 0.56f, 0.60f), tailFinEdge = new Color(0.20f, 0.25f, 0.29f),
                        pecFinBase    = new Color(0.64f, 0.70f, 0.74f), pecFinTip    = new Color(0.84f, 0.88f, 0.90f),
                        analFinBase   = new Color(0.72f, 0.76f, 0.78f), analFinTip   = new Color(0.88f, 0.90f, 0.92f),
                        hasAdiposeFin = true
                    };

                case FishSpecies.RiverTrout:
                    return new AnatomySpec
                    {
                        length = 0.76f, maxHalfW = 0.084f, maxHalfH = 0.124f,
                        frontExp = 0.74f, widthPow = 0.82f, heightPow = 0.76f,
                        dorsalSharpness = 0.72f, bellySharpness = 0.82f, archHeight = 0.014f,
                        peduncleW = 0.020f, peduncleH = 0.036f, snoutTaper = 0.026f,
                        tailShape = TailShape.Forked, tailLength = 0.18f, tailHeight = 0.126f, tailForkDepth = 0.24f,
                        doubleDorsal = false, dorsalStartU = 0.40f, dorsalEndU = 0.62f, dorsalHeight = 0.088f, dorsalSweep = 0.052f,
                        analStartU = 0.65f, analEndU = 0.83f, analHeight = 0.062f,
                        pecU = 0.27f, pecYRatio = -0.25f, pecLength = 0.148f, pecWidth = 0.056f, pecAngleDeg = 37f,
                        eyeU = 0.126f, eyeYRatio = 0.21f, eyeRadius = 0.023f,
                        irisColor = new Color(0.90f, 0.80f, 0.42f),
                        dorsalFinBase = new Color(0.34f, 0.42f, 0.30f), dorsalFinTip = new Color(0.56f, 0.60f, 0.46f),
                        tailFinBase   = new Color(0.38f, 0.44f, 0.34f), tailFinTip   = new Color(0.54f, 0.56f, 0.44f), tailFinEdge = new Color(0.24f, 0.27f, 0.20f),
                        pecFinBase    = new Color(0.68f, 0.62f, 0.46f), pecFinTip    = new Color(0.88f, 0.84f, 0.72f),
                        analFinBase   = new Color(0.74f, 0.58f, 0.50f), analFinTip   = new Color(0.92f, 0.90f, 0.86f),
                        hasAdiposeFin = true
                    };

                case FishSpecies.Pufferfish:
                    return new AnatomySpec
                    {
                        length = 0.44f, maxHalfW = 0.155f, maxHalfH = 0.152f,
                        frontExp = 0.82f, widthPow = 0.64f, heightPow = 0.66f,
                        dorsalSharpness = 0.94f, bellySharpness = 0.96f, archHeight = -0.008f,
                        peduncleW = 0.020f, peduncleH = 0.024f, snoutTaper = 0.012f,
                        tailShape = TailShape.RoundedPaddle, tailLength = 0.12f, tailHeight = 0.082f, tailForkDepth = 0.0f,
                        doubleDorsal = false, dorsalStartU = 0.62f, dorsalEndU = 0.82f, dorsalHeight = 0.065f, dorsalSweep = 0.035f,
                        analStartU = 0.66f, analEndU = 0.84f, analHeight = 0.056f,
                        pecU = 0.38f, pecYRatio = -0.02f, pecLength = 0.105f, pecWidth = 0.062f, pecAngleDeg = 48f,
                        eyeU = 0.20f, eyeYRatio = 0.30f, eyeRadius = 0.031f,
                        irisColor = new Color(0.20f, 0.86f, 0.84f),
                        dorsalFinBase = new Color(0.92f, 0.80f, 0.42f), dorsalFinTip = new Color(0.98f, 0.93f, 0.72f),
                        tailFinBase   = new Color(0.86f, 0.68f, 0.28f), tailFinTip   = new Color(0.96f, 0.89f, 0.64f), tailFinEdge = new Color(0.74f, 0.56f, 0.22f),
                        pecFinBase    = new Color(0.94f, 0.86f, 0.54f), pecFinTip    = new Color(0.99f, 0.95f, 0.78f),
                        analFinBase   = new Color(0.94f, 0.87f, 0.64f), analFinTip   = new Color(0.98f, 0.94f, 0.80f),
                        hasSpines = true
                    };

                case FishSpecies.Clownfish:
                    return new AnatomySpec
                    {
                        length = 0.38f, maxHalfW = 0.064f, maxHalfH = 0.106f,
                        frontExp = 0.74f, widthPow = 0.76f, heightPow = 0.72f,
                        dorsalSharpness = 0.72f, bellySharpness = 0.80f, archHeight = 0.012f,
                        peduncleW = 0.016f, peduncleH = 0.032f, snoutTaper = 0.015f,
                        tailShape = TailShape.RoundedPaddle, tailLength = 0.115f, tailHeight = 0.088f, tailForkDepth = 0.0f,
                        doubleDorsal = false, dorsalStartU = 0.25f, dorsalEndU = 0.84f, dorsalHeight = 0.070f, dorsalSweep = 0.03f,
                        analStartU = 0.55f, analEndU = 0.84f, analHeight = 0.058f,
                        pecU = 0.30f, pecYRatio = -0.18f, pecLength = 0.110f, pecWidth = 0.062f, pecAngleDeg = 44f,
                        eyeU = 0.145f, eyeYRatio = 0.20f, eyeRadius = 0.021f,
                        irisColor = new Color(0.98f, 0.70f, 0.18f),
                        dorsalFinBase = new Color(0.98f, 0.38f, 0.06f), dorsalFinTip = new Color(0.08f, 0.09f, 0.11f),
                        tailFinBase   = new Color(0.98f, 0.38f, 0.06f), tailFinTip   = new Color(0.10f, 0.10f, 0.12f), tailFinEdge = new Color(0.07f, 0.07f, 0.09f),
                        pecFinBase    = new Color(0.98f, 0.42f, 0.08f), pecFinTip    = new Color(0.09f, 0.10f, 0.12f),
                        analFinBase   = new Color(0.98f, 0.38f, 0.06f), analFinTip   = new Color(0.08f, 0.09f, 0.11f)
                    };

                case FishSpecies.BlueTang:
                    return new AnatomySpec
                    {
                        length = 0.46f, maxHalfW = 0.056f, maxHalfH = 0.148f,
                        frontExp = 0.76f, widthPow = 0.82f, heightPow = 0.66f,
                        dorsalSharpness = 0.62f, bellySharpness = 0.68f, archHeight = 0.016f,
                        peduncleW = 0.015f, peduncleH = 0.030f, snoutTaper = 0.018f,
                        tailShape = TailShape.Wedge, tailLength = 0.145f, tailHeight = 0.118f, tailForkDepth = 0.10f,
                        doubleDorsal = false, dorsalStartU = 0.22f, dorsalEndU = 0.88f, dorsalHeight = 0.072f, dorsalSweep = 0.04f,
                        analStartU = 0.42f, analEndU = 0.88f, analHeight = 0.068f,
                        pecU = 0.27f, pecYRatio = -0.14f, pecLength = 0.130f, pecWidth = 0.056f, pecAngleDeg = 40f,
                        eyeU = 0.150f, eyeYRatio = 0.24f, eyeRadius = 0.022f,
                        irisColor = new Color(0.32f, 0.72f, 0.98f),
                        dorsalFinBase = new Color(0.08f, 0.36f, 0.88f), dorsalFinTip = new Color(0.07f, 0.08f, 0.12f),
                        tailFinBase   = new Color(0.98f, 0.82f, 0.10f), tailFinTip   = new Color(1.00f, 0.90f, 0.22f), tailFinEdge = new Color(0.08f, 0.09f, 0.13f),
                        pecFinBase    = new Color(0.12f, 0.42f, 0.92f), pecFinTip    = new Color(0.98f, 0.86f, 0.14f),
                        analFinBase   = new Color(0.10f, 0.38f, 0.88f), analFinTip   = new Color(0.08f, 0.09f, 0.14f)
                    };

                case FishSpecies.MoorishIdol:
                    return new AnatomySpec
                    {
                        length = 0.44f, maxHalfW = 0.048f, maxHalfH = 0.185f,
                        frontExp = 0.82f, widthPow = 0.86f, heightPow = 0.62f,
                        dorsalSharpness = 0.56f, bellySharpness = 0.58f, archHeight = 0.024f,
                        peduncleW = 0.014f, peduncleH = 0.026f, snoutTaper = 0.055f,
                        tailShape = TailShape.LyreCrescent, tailLength = 0.175f, tailHeight = 0.165f, tailForkDepth = 0.55f,
                        doubleDorsal = false, dorsalStartU = 0.28f, dorsalEndU = 0.86f, dorsalHeight = 0.115f, dorsalSweep = 0.06f,
                        hasStreamer = true, streamerLength = 0.48f,
                        analStartU = 0.46f, analEndU = 0.88f, analHeight = 0.135f,
                        pecU = 0.31f, pecYRatio = -0.16f, pecLength = 0.115f, pecWidth = 0.050f, pecAngleDeg = 40f,
                        eyeU = 0.205f, eyeYRatio = 0.26f, eyeRadius = 0.021f,
                        irisColor = new Color(0.94f, 0.86f, 0.52f),
                        dorsalFinBase = new Color(0.95f, 0.96f, 0.98f), dorsalFinTip = new Color(0.98f, 0.97f, 0.88f),
                        tailFinBase   = new Color(0.09f, 0.10f, 0.12f), tailFinTip   = new Color(0.14f, 0.15f, 0.18f), tailFinEdge = new Color(0.06f, 0.06f, 0.08f),
                        pecFinBase    = new Color(0.94f, 0.94f, 0.92f), pecFinTip    = new Color(0.86f, 0.86f, 0.82f),
                        analFinBase   = new Color(0.09f, 0.10f, 0.12f), analFinTip   = new Color(0.14f, 0.15f, 0.18f)
                    };

                case FishSpecies.Butterflyfish:
                    return new AnatomySpec
                    {
                        length = 0.40f, maxHalfW = 0.048f, maxHalfH = 0.165f,
                        frontExp = 0.78f, widthPow = 0.84f, heightPow = 0.62f,
                        dorsalSharpness = 0.58f, bellySharpness = 0.62f, archHeight = 0.016f,
                        peduncleW = 0.013f, peduncleH = 0.028f, snoutTaper = 0.036f,
                        tailShape = TailShape.RoundedPaddle, tailLength = 0.105f, tailHeight = 0.092f, tailForkDepth = 0.0f,
                        doubleDorsal = false, dorsalStartU = 0.24f, dorsalEndU = 0.90f, dorsalHeight = 0.082f, dorsalSweep = 0.045f,
                        analStartU = 0.46f, analEndU = 0.90f, analHeight = 0.082f,
                        pecU = 0.29f, pecYRatio = -0.14f, pecLength = 0.110f, pecWidth = 0.050f, pecAngleDeg = 42f,
                        eyeU = 0.170f, eyeYRatio = 0.22f, eyeRadius = 0.020f,
                        irisColor = new Color(0.95f, 0.84f, 0.30f),
                        dorsalFinBase = new Color(0.98f, 0.80f, 0.12f), dorsalFinTip = new Color(1.00f, 0.91f, 0.34f),
                        tailFinBase   = new Color(0.97f, 0.82f, 0.18f), tailFinTip   = new Color(0.96f, 0.94f, 0.78f), tailFinEdge = new Color(0.12f, 0.12f, 0.14f),
                        pecFinBase    = new Color(0.96f, 0.93f, 0.76f), pecFinTip    = new Color(0.98f, 0.97f, 0.88f),
                        analFinBase   = new Color(0.98f, 0.80f, 0.12f), analFinTip   = new Color(1.00f, 0.90f, 0.32f)
                    };

                default: // Parrotfish
                    return new AnatomySpec
                    {
                        length = 0.62f, maxHalfW = 0.084f, maxHalfH = 0.136f,
                        frontExp = 0.74f, widthPow = 0.80f, heightPow = 0.74f,
                        dorsalSharpness = 0.70f, bellySharpness = 0.78f, archHeight = 0.015f,
                        peduncleW = 0.020f, peduncleH = 0.036f, snoutTaper = 0.020f,
                        tailShape = TailShape.LyreCrescent, tailLength = 0.185f, tailHeight = 0.145f, tailForkDepth = 0.48f,
                        doubleDorsal = false, dorsalStartU = 0.24f, dorsalEndU = 0.86f, dorsalHeight = 0.075f, dorsalSweep = 0.05f,
                        analStartU = 0.54f, analEndU = 0.86f, analHeight = 0.062f,
                        pecU = 0.28f, pecYRatio = -0.18f, pecLength = 0.155f, pecWidth = 0.062f, pecAngleDeg = 38f,
                        eyeU = 0.140f, eyeYRatio = 0.24f, eyeRadius = 0.024f,
                        irisColor = new Color(0.98f, 0.56f, 0.26f),
                        dorsalFinBase = new Color(0.10f, 0.78f, 0.72f), dorsalFinTip = new Color(0.94f, 0.26f, 0.56f),
                        tailFinBase   = new Color(0.08f, 0.74f, 0.76f), tailFinTip   = new Color(0.95f, 0.30f, 0.62f), tailFinEdge = new Color(0.98f, 0.42f, 0.68f),
                        pecFinBase    = new Color(0.14f, 0.82f, 0.76f), pecFinTip    = new Color(0.96f, 0.48f, 0.72f),
                        analFinBase   = new Color(0.12f, 0.76f, 0.74f), analFinTip   = new Color(0.92f, 0.28f, 0.58f)
                    };
            }
        }

        // Profil penampang halus pada titik longitudinal u (0 = moncong, 1 = pangkal ekor)
        static void SampleBodyProfile(AnatomySpec sp, float u, out float z, out float halfW, out float halfH, out float centerY)
        {
            u = Mathf.Clamp01(u);
            float halfLen = sp.length * 0.5f;
            z = Mathf.Lerp(halfLen, -halfLen, u);

            // Kurva tetesan air organik (bulat di depan, ramping halus ke pangkal ekor)
            float s = Mathf.Sin(Mathf.Pow(u, sp.frontExp) * Mathf.PI);
            float sClamped = Mathf.Max(0f, s);

            // Tambahan ketebalan pangkal ekor agar tidak runcing patah sebelum sirip ekor
            float peduncleBlend = SmoothStep01(0.55f, 1.0f, u);
            float wCurve = Mathf.Pow(sClamped, sp.widthPow) * sp.maxHalfW;
            float hCurve = Mathf.Pow(sClamped, sp.heightPow) * sp.maxHalfH;

            // Moncong sedikit memanjang untuk spesies bermoncong runcing (Moorish Idol / Butterfly)
            float snoutMask = SmoothStep01(0.0f, 0.22f, u);
            float snoutScale = Mathf.Lerp(0.42f, 1.0f, snoutMask);
            if (sp.snoutTaper > 0.03f)
            {
                wCurve *= snoutScale;
                hCurve *= Mathf.Lerp(0.55f, 1.0f, snoutMask);
            }

            halfW = Mathf.Max(wCurve, sp.peduncleW * peduncleBlend);
            halfH = Mathf.Max(hCurve, sp.peduncleH * peduncleBlend);

            // Sedikit lengkungan punggung alami di tengah tubuh
            centerY = Mathf.Sin(u * Mathf.PI) * sp.archHeight;
        }

        static Vector3 SampleBodyPoint(AnatomySpec sp, float u, float theta)
        {
            float z, halfW, halfH, cy;
            SampleBodyProfile(sp, u, out z, out halfW, out halfH, out cy);
            float c = Mathf.Cos(theta); // +1 punggung, -1 perut
            float s = Mathf.Sin(theta); // +1 kanan, -1 kiri
            float pinch = c >= 0f
                ? Mathf.Lerp(1f, sp.dorsalSharpness, c * c)
                : Mathf.Lerp(1f, sp.bellySharpness, c * c);
            return new Vector3(s * halfW * pinch, cy + c * halfH, z);
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  1. TUBUH LOFTED ORGANIK
        // ─────────────────────────────────────────────────────────────────────────
        static void BuildLoftedBody(
            FishSpecies species, AnatomySpec sp,
            List<Vector3> verts, List<Color> colors, List<Vector2> uvs, List<int> tris)
        {
            const int rings = 44;
            const int segs  = 16;

            float halfLen = sp.length * 0.5f;

            // Titik ujung moncong (+Z)
            int noseIdx = verts.Count;
            Vector3 nosePos = new Vector3(0f, sp.archHeight * 0.1f, halfLen + sp.snoutTaper);
            verts.Add(nosePos);
            colors.Add(EvaluateBodyColor(species, 0.0f, 0.0f, 0.0f));
            uvs.Add(new Vector2(0.0f, 0.0f));

            int firstRingStart = verts.Count;
            for (int r = 0; r < rings; r++)
            {
                // Distribusi u mulai 0.03 hingga 1.00 agar moncong membulat halus
                float u = Mathf.Lerp(0.03f, 1.00f, (float)r / (rings - 1));
                float tSwim = u * 0.72f; // 0..0.72 untuk badan, 0.72..1.0 untuk sirip ekor

                for (int s = 0; s < segs; s++)
                {
                    float theta = (s / (float)segs) * Mathf.PI * 2f;
                    float cosT  = Mathf.Cos(theta);
                    float sinT  = Mathf.Sin(theta);

                    Vector3 p = SampleBodyPoint(sp, u, theta);
                    verts.Add(p);
                    colors.Add(EvaluateBodyColor(species, u, cosT, sinT));
                    uvs.Add(new Vector2(tSwim, 0.0f));
                }
            }

            // Tutup pangkal ekor (-Z, tersembunyi di dalam pangkal sirip ekor)
            int tailCapIdx = verts.Count;
            verts.Add(new Vector3(0f, 0f, -halfLen - 0.008f));
            colors.Add(EvaluateBodyColor(species, 1.0f, 0.0f, 0.0f));
            uvs.Add(new Vector2(0.72f, 0.0f));

            // Tutup moncong: winding keluar (+Z) adalah (noseIdx, i1, i0)
            for (int s = 0; s < segs; s++)
            {
                int i0 = firstRingStart + s;
                int i1 = firstRingStart + ((s + 1) % segs);
                tris.Add(noseIdx);
                tris.Add(i1);
                tris.Add(i0);
            }

            // Badan utama: winding keluar adalah (i00, i01, i10) & (i01, i11, i10)
            for (int r = 0; r < rings - 1; r++)
            {
                int r0 = firstRingStart + r * segs;
                int r1 = firstRingStart + (r + 1) * segs;
                for (int s = 0; s < segs; s++)
                {
                    int sn = (s + 1) % segs;
                    int i00 = r0 + s;
                    int i01 = r0 + sn;
                    int i10 = r1 + s;
                    int i11 = r1 + sn;

                    tris.Add(i00); tris.Add(i01); tris.Add(i10);
                    tris.Add(i01); tris.Add(i11); tris.Add(i10);
                }
            }

            // Tutup pangkal ekor: winding keluar (-Z) adalah (tailCapIdx, i0, i1)
            int lastRing = firstRingStart + (rings - 1) * segs;
            for (int s = 0; s < segs; s++)
            {
                int i0 = lastRing + s;
                int i1 = lastRing + ((s + 1) % segs);
                tris.Add(tailCapIdx);
                tris.Add(i0);
                tris.Add(i1);
            }
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  2. SIRIP EKOR (CAUDAL FIN) — FORKED / ROUNDED / WEDGE / LYRE CRESCENT
        // ─────────────────────────────────────────────────────────────────────────
        static void BuildCaudalFin(
            AnatomySpec sp,
            List<Vector3> verts, List<Color> colors, List<Vector2> uvs, List<int> tris)
        {
            const int rays  = 11; // baris vertikal (-1 bawah .. +1 atas)
            const int steps = 5;  // kolom memanjang dari pangkal ke ujung ekor

            float zStart = -sp.length * 0.5f + 0.018f; // sedikit masuk badan agar mulus tanpa celah
            float baseH  = sp.peduncleH * 0.90f;

            int gridStart = verts.Count;
            for (int iy = 0; iy <= rays; iy++)
            {
                float v = (iy / (float)rays) * 2f - 1f; // -1..+1
                float absV = Mathf.Abs(v);

                // Bentuk panjang tepi belakang ekor per tipe
                float lenProfile;
                float flareProfile;
                switch (sp.tailShape)
                {
                    case TailShape.Forked:
                        lenProfile   = Mathf.Lerp(1f - sp.tailForkDepth, 1.0f, Mathf.Pow(absV, 1.35f));
                        flareProfile = Mathf.Sin(absV * Mathf.PI * 0.5f);
                        break;
                    case TailShape.LyreCrescent:
                        lenProfile   = Mathf.Lerp(1f - sp.tailForkDepth, 1.28f, Mathf.Pow(absV, 2.2f));
                        flareProfile = Mathf.Pow(absV, 0.82f);
                        break;
                    case TailShape.Wedge:
                        lenProfile   = Mathf.Lerp(1f - sp.tailForkDepth, 1.0f, absV * absV);
                        flareProfile = absV;
                        break;
                    default: // RoundedPaddle
                        lenProfile   = Mathf.Lerp(1.0f, 0.58f, absV * absV);
                        flareProfile = Mathf.Sqrt(absV);
                        break;
                }

                for (int ix = 0; ix <= steps; ix++)
                {
                    float f = ix / (float)steps; // 0 = pangkal, 1 = ujung belakang

                    float curLen = sp.tailLength * lenProfile * f;
                    float z = zStart - curLen;

                    // Mengembang halus dari pangkal sempit ke lebar ekor
                    float spread = Mathf.Lerp(baseH * v, Mathf.Sign(v) * sp.tailHeight * flareProfile, Mathf.Pow(f, 0.85f));
                    if (iy == rays / 2 && rays % 2 == 0) spread = 0f;

                    // Efek tulang sirip bergelombang mikro (X) agar kilau cahaya tampak realistis
                    float rayRipple = Mathf.Sin(iy * 2.4f) * 0.0032f * f;

                    verts.Add(new Vector3(rayRipple, spread, z));

                    Color col = Color.Lerp(sp.tailFinBase, sp.tailFinTip, f);
                    // Tepian atas & bawah tipis (ikonik untuk Blue Tang & Clownfish)
                    if (absV > 0.82f || (sp.tailShape == TailShape.RoundedPaddle && f > 0.78f))
                        col = Color.Lerp(col, sp.tailFinEdge, Mathf.Max(Mathf.InverseLerp(0.80f, 1.0f, absV), f > 0.78f ? 0.85f : 0f));

                    colors.Add(col);
                    uvs.Add(new Vector2(Mathf.Lerp(0.70f, 1.02f, f), 1.0f));
                }
            }

            AddGridTriangles(gridStart, rays + 1, steps + 1, tris);
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  3. SIRIP PUNGGUNG (DORSAL FIN + STREAMER MOORISH IDOL)
        // ─────────────────────────────────────────────────────────────────────────
        static void BuildDorsalFin(
            AnatomySpec sp, float uStart, float uEnd, float finHeight, float sweepBack, bool hasStreamer,
            List<Vector3> verts, List<Color> colors, List<Vector2> uvs, List<int> tris)
        {
            const int lenSegs = 12;
            const int hSegs   = 4;

            int gridStart = verts.Count;
            for (int iu = 0; iu <= lenSegs; iu++)
            {
                float fu = iu / (float)lenSegs; // 0 = depan, 1 = belakang
                float u  = Mathf.Lerp(uStart, uEnd, fu);

                float zBase, hw, hh, cy;
                SampleBodyProfile(sp, u, out zBase, out hw, out hh, out cy);
                float yBase = cy + hh - 0.010f; // tertanam halus di punggung

                // Siluet lengkung organik sirip punggung
                float arch = Mathf.Sin(Mathf.Pow(fu, 0.72f) * Mathf.PI);
                float hAtU = finHeight * (0.28f + 0.72f * arch);
                if (iu == 0) hAtU = finHeight * 0.10f;
                if (iu == lenSegs) hAtU = finHeight * 0.20f;

                for (int ih = 0; ih <= hSegs; ih++)
                {
                    float fh = ih / (float)hSegs;
                    float y  = yBase + hAtU * fh;
                    float z  = zBase - sweepBack * Mathf.Pow(fh, 1.25f) * (0.5f + 0.5f * fu);
                    float x  = Mathf.Sin(iu * 2.1f) * 0.0025f * fh;

                    verts.Add(new Vector3(x, y, z));
                    colors.Add(Color.Lerp(sp.dorsalFinBase, sp.dorsalFinTip, Mathf.Pow(fh, 1.2f)));

                    float tSwim = Mathf.Lerp(u * 0.72f, Mathf.Min(0.95f, u * 0.72f + 0.08f), fh);
                    uvs.Add(new Vector2(tSwim, 1.0f));
                }
            }
            AddGridTriangles(gridStart, lenSegs + 1, hSegs + 1, tris);

            // Pita sirip punggung menjuntai panjang khas Moorish Idol
            if (hasStreamer && sp.streamerLength > 0.05f)
            {
                const int stSegs = 14;
                float z0, hw0, hh0, cy0;
                SampleBodyProfile(sp, uStart + 0.07f, out z0, out hw0, out hh0, out cy0);
                Vector3 anchor = new Vector3(0f, cy0 + hh0 + finHeight * 0.55f, z0 - 0.02f);

                int stStart = verts.Count;
                for (int i = 0; i <= stSegs; i++)
                {
                    float f = i / (float)stSegs;
                    // Melengkung naik elegan lalu menyapu ke belakang melewati ekor
                    float z = anchor.z - sp.streamerLength * f;
                    float y = anchor.y + Mathf.Sin(f * Mathf.PI * 0.72f) * 0.145f - f * f * 0.045f;
                    float ribHalfH = Mathf.Lerp(0.032f, 0.004f, Mathf.Pow(f, 0.85f));

                    float tSwim = Mathf.Lerp(0.32f, 1.15f, f);
                    Color cTop = Color.Lerp(sp.dorsalFinBase, sp.dorsalFinTip, f);
                    Color cBot = Color.Lerp(new Color(0.90f, 0.91f, 0.92f), sp.dorsalFinTip, f);

                    verts.Add(new Vector3(0f, y - ribHalfH, z));
                    colors.Add(cBot);
                    uvs.Add(new Vector2(tSwim, 1.0f));

                    verts.Add(new Vector3(0f, y + ribHalfH, z));
                    colors.Add(cTop);
                    uvs.Add(new Vector2(tSwim, 1.0f));
                }
                AddGridTriangles(stStart, stSegs + 1, 2, tris);
            }
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  4. SIRIP BAWAH BELAKANG (ANAL FIN)
        // ─────────────────────────────────────────────────────────────────────────
        static void BuildAnalFin(
            AnatomySpec sp,
            List<Vector3> verts, List<Color> colors, List<Vector2> uvs, List<int> tris)
        {
            const int lenSegs = 8;
            const int hSegs   = 3;

            int gridStart = verts.Count;
            for (int iu = 0; iu <= lenSegs; iu++)
            {
                float fu = iu / (float)lenSegs;
                float u  = Mathf.Lerp(sp.analStartU, sp.analEndU, fu);

                float zBase, hw, hh, cy;
                SampleBodyProfile(sp, u, out zBase, out hw, out hh, out cy);
                float yBase = cy - hh + 0.010f;

                float arch = Mathf.Sin(Mathf.Pow(fu, 0.80f) * Mathf.PI);
                float hAtU = sp.analHeight * (0.22f + 0.78f * arch);

                for (int ih = 0; ih <= hSegs; ih++)
                {
                    float fh = ih / (float)hSegs;
                    float y  = yBase - hAtU * fh;
                    float z  = zBase - 0.045f * fh * (0.4f + 0.6f * fu);
                    float x  = Mathf.Sin(iu * 2.3f) * 0.0020f * fh;

                    verts.Add(new Vector3(x, y, z));
                    colors.Add(Color.Lerp(sp.analFinBase, sp.analFinTip, Mathf.Pow(fh, 1.15f)));
                    uvs.Add(new Vector2(Mathf.Lerp(u * 0.72f, Mathf.Min(0.92f, u * 0.72f + 0.06f), fh), 1.0f));
                }
            }
            AddGridTriangles(gridStart, lenSegs + 1, hSegs + 1, tris);
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  5. SEPASANG SIRIP DADA (PECTORAL FINS) & SIRIP PERUT (PELVIC FINS)
        // ─────────────────────────────────────────────────────────────────────────
        static void BuildPectoralFin(
            AnatomySpec sp, float sideSign,
            List<Vector3> verts, List<Color> colors, List<Vector2> uvs, List<int> tris)
        {
            const int spanSegs  = 5;
            const int chordSegs = 4;

            float z0, hw0, hh0, cy0;
            SampleBodyProfile(sp, sp.pecU, out z0, out hw0, out hh0, out cy0);

            float yAnchor = cy0 + hh0 * sp.pecYRatio;
            float xAnchor = sideSign * (hw0 * 0.86f);
            float rad     = sp.pecAngleDeg * Mathf.Deg2Rad;
            Vector3 outDir  = new Vector3(sideSign * Mathf.Sin(rad), -0.22f, -Mathf.Cos(rad)).normalized;
            Vector3 chordUp = new Vector3(0f, 1f, 0.25f).normalized;

            int gridStart = verts.Count;
            for (int ispan = 0; ispan <= spanSegs; ispan++)
            {
                float fs = ispan / (float)spanSegs; // 0 = pangkal, 1 = ujung sirip
                // Bentuk sayap dayung membulat (lebar di 65%, meruncing lembut di ujung)
                float wProfile = Mathf.Lerp(0.32f, 1.0f, Mathf.Sin(Mathf.Pow(fs, 0.75f) * Mathf.PI * 0.88f));
                float curW = sp.pecWidth * wProfile;

                // Sedikit melengkung ke belakang & atas seperti sirip ikan asli
                Vector3 spinePos = new Vector3(xAnchor, yAnchor, z0)
                                 + outDir * (sp.pecLength * fs)
                                 + new Vector3(0f, -0.012f * fs * fs, -0.018f * fs * fs);

                for (int ic = 0; ic <= chordSegs; ic++)
                {
                    float fc = (ic / (float)chordSegs) * 2f - 1f; // -1 bawah .. +1 atas
                    Vector3 p = spinePos + chordUp * (curW * 0.5f * fc)
                              + new Vector3(sideSign * 0.004f * (1f - fc * fc) * fs, 0f, -0.010f * Mathf.Max(0f, -fc) * fs);

                    verts.Add(p);
                    colors.Add(Color.Lerp(sp.pecFinBase, sp.pecFinTip, Mathf.Pow(fs, 1.35f)));
                    uvs.Add(new Vector2(Mathf.Lerp(sp.pecU * 0.72f, sp.pecU * 0.72f + 0.16f, fs), 1.0f));
                }
            }
            AddGridTriangles(gridStart, spanSegs + 1, chordSegs + 1, tris);
        }

        static void BuildPelvicFin(
            AnatomySpec sp, float sideSign,
            List<Vector3> verts, List<Color> colors, List<Vector2> uvs, List<int> tris)
        {
            const int spanSegs  = 3;
            const int chordSegs = 2;

            float pelvU = Mathf.Clamp(sp.pecU + 0.08f, 0.28f, 0.48f);
            float z0, hw0, hh0, cy0;
            SampleBodyProfile(sp, pelvU, out z0, out hw0, out hh0, out cy0);

            Vector3 anchor = new Vector3(sideSign * hw0 * 0.25f, cy0 - hh0 * 0.88f, z0);
            Vector3 dir    = new Vector3(sideSign * 0.30f, -0.68f, -0.78f).normalized;
            Vector3 side   = new Vector3(sideSign * 0.55f, 0.25f, -0.75f).normalized;
            float len = sp.pecLength * 0.52f;
            float wid = sp.pecWidth * 0.42f;

            int gridStart = verts.Count;
            for (int ispan = 0; ispan <= spanSegs; ispan++)
            {
                float fs = ispan / (float)spanSegs;
                float w = wid * Mathf.Sin(Mathf.Clamp01(0.25f + fs * 0.75f) * Mathf.PI);
                Vector3 spine = anchor + dir * (len * fs);
                for (int ic = 0; ic <= chordSegs; ic++)
                {
                    float fc = (ic / (float)chordSegs) * 2f - 1f;
                    verts.Add(spine + side * (w * 0.5f * fc));
                    colors.Add(Color.Lerp(sp.analFinBase, sp.analFinTip, fs));
                    uvs.Add(new Vector2(pelvU * 0.72f + fs * 0.08f, 1.0f));
                }
            }
            AddGridTriangles(gridStart, spanSegs + 1, chordSegs + 1, tris);
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  6. SEPASANG MATA 3D MENGKILAP (IRIS + PUPIL)
        // ─────────────────────────────────────────────────────────────────────────
        static void BuildEyes(
            AnatomySpec sp,
            List<Vector3> verts, List<Color> colors, List<Vector2> uvs, List<int> tris)
        {
            float z, hw, hh, cy;
            SampleBodyProfile(sp, sp.eyeU, out z, out hw, out hh, out cy);

            float cosT = Mathf.Clamp(sp.eyeYRatio, -0.7f, 0.7f);
            float sinT = Mathf.Sqrt(Mathf.Max(0.05f, 1f - cosT * cosT));
            float pinch = cosT >= 0f
                ? Mathf.Lerp(1f, sp.dorsalSharpness, cosT * cosT)
                : Mathf.Lerp(1f, sp.bellySharpness, cosT * cosT);

            float surfX = sinT * hw * pinch;
            float surfY = cy + cosT * hh;
            float tSwim = sp.eyeU * 0.72f;

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 center = new Vector3(side * (surfX - sp.eyeRadius * 0.25f), surfY, z);
                Vector3 outAxis = new Vector3(side * 0.92f, 0.12f, 0.34f).normalized;
                BuildEyeHemisphere(center, outAxis, sp.eyeRadius, sp.irisColor, tSwim, verts, colors, uvs, tris);
            }
        }

        static void BuildEyeHemisphere(
            Vector3 center, Vector3 outAxis, float radius, Color irisCol, float tSwim,
            List<Vector3> verts, List<Color> colors, List<Vector2> uvs, List<int> tris)
        {
            const int rings = 4;
            const int segs  = 10;

            Vector3 upRef = Mathf.Abs(outAxis.y) < 0.9f ? Vector3.up : Vector3.forward;
            Vector3 t1 = Vector3.Cross(upRef, outAxis).normalized;
            Vector3 t2 = Vector3.Cross(outAxis, t1).normalized;

            Color pupilCol = new Color(0.03f, 0.04f, 0.06f);
            Color rimCol   = irisCol * 0.72f;

            int baseStart = verts.Count;
            for (int r = 0; r < rings; r++)
            {
                // phi: 0 di dasar (iris luar) .. mendekati PI/2 di pupil
                float fr  = r / (float)rings;
                float phi = Mathf.Lerp(0.05f, 1.18f, fr);
                float cP  = Mathf.Cos(phi);
                float sP  = Mathf.Sin(phi);

                Color ringCol = r == 0 ? rimCol : (r <= 1 ? irisCol : pupilCol);
                for (int s = 0; s < segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    Vector3 dir = (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * cP + outAxis * (sP * 0.85f);
                    verts.Add(center + dir * radius);
                    colors.Add(ringCol);
                    uvs.Add(new Vector2(tSwim, 0.50f)); // uv.y = 0.5 -> mode mata super glossy
                }
            }

            int apexIdx = verts.Count;
            verts.Add(center + outAxis * (radius * 0.88f));
            colors.Add(pupilCol);
            uvs.Add(new Vector2(tSwim, 0.50f));

            for (int r = 0; r < rings - 1; r++)
            {
                int r0 = baseStart + r * segs;
                int r1 = baseStart + (r + 1) * segs;
                for (int s = 0; s < segs; s++)
                {
                    int sn = (s + 1) % segs;
                    AddTriOutward(verts, tris, r0 + s, r0 + sn, r1 + s, center);
                    AddTriOutward(verts, tris, r0 + sn, r1 + sn, r1 + s, center);
                }
            }

            int topRing = baseStart + (rings - 1) * segs;
            for (int s = 0; s < segs; s++)
            {
                int sn = (s + 1) % segs;
                AddTriOutward(verts, tris, topRing + s, topRing + sn, apexIdx, center);
            }
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  7. DURI 3D KERUCUT HALUS KHUSUS IKAN BUNTAL (PUFFERFISH)
        // ─────────────────────────────────────────────────────────────────────────
        static void BuildPufferSpines(
            FishSpecies species, AnatomySpec sp,
            List<Vector3> verts, List<Color> colors, List<Vector2> uvs, List<int> tris)
        {
            const int spineCount = 24;
            const int sides = 5;
            const float goldenAngle = 2.39996323f;

            for (int i = 0; i < spineCount; i++)
            {
                float frac = (i + 0.5f) / spineCount;
                float u = Mathf.Lerp(0.24f, 0.80f, frac);
                float theta = (i * goldenAngle) % (Mathf.PI * 2f);
                float cosT = Mathf.Cos(theta);
                float sinT = Mathf.Sin(theta);

                // Hindari area mata dan sirip dada
                if (u < 0.34f && Mathf.Abs(sinT) > 0.55f && cosT > -0.15f) continue;

                Vector3 basePos = SampleBodyPoint(sp, u, theta);
                Vector3 approxCenter = new Vector3(0f, 0f, basePos.z);
                Vector3 normal = (basePos - approxCenter).normalized;
                if (normal.sqrMagnitude < 0.001f) normal = Vector3.up;

                // Arah duri sedikit miring ke belakang agar tampak alami
                Vector3 dir = (normal + new Vector3(0f, 0f, -0.18f)).normalized;
                Vector3 upRef = Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.forward;
                Vector3 t1 = Vector3.Cross(upRef, dir).normalized;
                Vector3 t2 = Vector3.Cross(dir, t1).normalized;

                float baseR  = 0.0115f;
                float length = 0.036f + (i % 3) * 0.006f;
                float tSwim  = u * 0.72f;

                Color baseCol = EvaluateBodyColor(species, u, cosT, sinT);
                Color tipCol  = Color.Lerp(baseCol, new Color(0.55f, 0.38f, 0.14f), 0.65f);

                Vector3 sinkCenter = basePos - normal * 0.005f;
                int ringStart = verts.Count;
                for (int s = 0; s < sides; s++)
                {
                    float a = (s / (float)sides) * Mathf.PI * 2f;
                    Vector3 p = sinkCenter + (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * baseR;
                    verts.Add(p);
                    colors.Add(baseCol);
                    uvs.Add(new Vector2(tSwim, 0.0f));
                }

                int tipIdx = verts.Count;
                verts.Add(sinkCenter + dir * length);
                colors.Add(tipCol);
                uvs.Add(new Vector2(tSwim, 0.0f));

                for (int s = 0; s < sides; s++)
                {
                    int sn = (s + 1) % sides;
                    AddTriOutward(verts, tris, ringStart + s, ringStart + sn, tipIdx, sinkCenter);
                }
            }
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  PEWARNAAN POLA & CORAK PER-SPESIES
        // ─────────────────────────────────────────────────────────────────────────
        static Color EvaluateBodyColor(FishSpecies species, float u, float cosT, float sinT)
        {
            Color col;
            switch (species)
            {
                case FishSpecies.Cod:
                {
                    Color back  = new Color(0.42f, 0.38f, 0.25f);
                    Color flank = new Color(0.68f, 0.63f, 0.48f);
                    Color belly = new Color(0.89f, 0.87f, 0.79f);
                    float tBack = SmoothStep01(-0.15f, 0.55f, cosT);
                    float tBel  = SmoothStep01(0.10f, -0.65f, cosT);
                    col = Color.Lerp(flank, back, tBack);
                    col = Color.Lerp(col, belly, tBel);

                    // Garis lateral pucat tipis khas ikan kod
                    float lat = 1f - SmoothStep01(0.0f, 0.14f, Mathf.Abs(cosT - 0.04f));
                    col = Color.Lerp(col, new Color(0.84f, 0.82f, 0.72f), lat * 0.45f * SmoothStep01(0.18f, 0.30f, u));

                    // Bintik samar alami di punggung
                    float spot = Mathf.Sin(u * 46f) * Mathf.Cos(sinT * 18f);
                    if (cosT > 0.15f && spot > 0.35f)
                        col *= 0.88f;
                    break;
                }

                case FishSpecies.Salmon:
                {
                    // Ikonik Salmon Sungai Minecraft versi realistis 3D:
                    // kepala hijau-toska gelap, punggung merah tua berbintik alami, sisi koral-salmon, perut perak
                    Color headTeal  = new Color(0.16f, 0.42f, 0.36f);
                    Color headDark  = new Color(0.11f, 0.28f, 0.24f);
                    Color backRose  = new Color(0.48f, 0.19f, 0.18f);
                    Color flankPink = new Color(0.86f, 0.34f, 0.26f);
                    Color bellySilv = new Color(0.88f, 0.86f, 0.82f);

                    float tHead = 1f - SmoothStep01(0.19f, 0.33f, u);
                    float tBack = SmoothStep01(0.06f, 0.70f, cosT);
                    float tBel  = SmoothStep01(-0.14f, -0.74f, cosT);

                    col = Color.Lerp(flankPink, backRose, tBack);
                    Color headCol = Color.Lerp(headTeal, headDark, SmoothStep01(0.15f, 0.78f, cosT));
                    col = Color.Lerp(col, headCol, tHead * SmoothStep01(-0.40f, 0.12f, cosT));
                    col = Color.Lerp(col, bellySilv, tBel);

                    // Garis lateral tipis berkilau & bintik-bintik gelap alami di punggung salmon sungai
                    float lat = 1f - SmoothStep01(0.0f, 0.10f, Mathf.Abs(cosT - 0.02f));
                    col = Color.Lerp(col, new Color(0.95f, 0.62f, 0.52f), lat * 0.28f * SmoothStep01(0.28f, 0.42f, u));

                    float spotWave = Mathf.Sin(u * 58f + sinT * 11f) * Mathf.Cos(u * 39f - cosT * 15f);
                    if (u > 0.26f && cosT > 0.20f && spotWave > 0.48f)
                        col *= 0.68f;
                    break;
                }

                case FishSpecies.RiverSilverSalmon:
                {
                    Color backSteel = new Color(0.18f, 0.30f, 0.36f);
                    Color flankSilv = new Color(0.76f, 0.82f, 0.85f);
                    Color roseSheen = new Color(0.84f, 0.70f, 0.70f);
                    Color bellyWhite = new Color(0.94f, 0.96f, 0.97f);

                    float tBack = SmoothStep01(0.08f, 0.72f, cosT);
                    float tBel  = SmoothStep01(-0.08f, -0.68f, cosT);
                    col = Color.Lerp(flankSilv, backSteel, tBack);
                    col = Color.Lerp(col, bellyWhite, tBel);

                    // Kilau merah-muda keperakan tipis sepanjang sisi tubuh
                    float band = 1f - SmoothStep01(0.0f, 0.24f, Mathf.Abs(cosT - 0.04f));
                    col = Color.Lerp(col, roseSheen, band * 0.32f * SmoothStep01(0.22f, 0.38f, u));

                    // Bintik halus gelap khas salmon perak di punggung & pangkal ekor
                    float sp = Mathf.Sin(u * 62f + sinT * 13f) * Mathf.Cos(u * 43f + cosT * 17f);
                    if (u > 0.22f && cosT > 0.18f && sp > 0.52f)
                        col *= 0.66f;
                    break;
                }

                case FishSpecies.RiverTrout:
                {
                    Color backOlive = new Color(0.24f, 0.34f, 0.22f);
                    Color flankGold = new Color(0.68f, 0.71f, 0.60f);
                    Color roseStripe = new Color(0.86f, 0.44f, 0.48f);
                    Color bellyCream = new Color(0.92f, 0.91f, 0.84f);

                    float tBack = SmoothStep01(0.05f, 0.68f, cosT);
                    float tBel  = SmoothStep01(-0.12f, -0.70f, cosT);
                    col = Color.Lerp(flankGold, backOlive, tBack);
                    col = Color.Lerp(col, bellyCream, tBel);

                    // Pita merah muda pelangi berkilau khas Rainbow River Trout
                    float stripe = 1f - SmoothStep01(0.0f, 0.22f, Mathf.Abs(cosT - 0.03f));
                    col = Color.Lerp(col, roseStripe, stripe * 0.56f * SmoothStep01(0.18f, 0.32f, u));

                    // Bintik-bintik halus hitam alami pada punggung dan sisi atas
                    float sp = Mathf.Sin(u * 68f + sinT * 14f) * Mathf.Cos(u * 49f - cosT * 19f);
                    if (u > 0.14f && cosT > -0.05f && sp > 0.44f)
                        col *= 0.55f;
                    break;
                }

                case FishSpecies.Pufferfish:
                {
                    Color backGold  = new Color(0.86f, 0.64f, 0.16f);
                    Color midGold   = new Color(0.96f, 0.78f, 0.24f);
                    Color bellyCream = new Color(0.97f, 0.94f, 0.82f);

                    float tTop = SmoothStep01(-0.08f, 0.55f, cosT);
                    float tBel = SmoothStep01(0.06f, -0.35f, cosT);
                    col = Color.Lerp(midGold, backGold, tTop);
                    col = Color.Lerp(col, bellyCream, tBel);

                    // Corak bintik cokelat lembut di punggung buntal
                    float mottle = Mathf.Sin(u * 28f + sinT * 9f) * Mathf.Cos(u * 17f - cosT * 11f);
                    if (cosT > 0.10f && mottle > 0.30f)
                        col = Color.Lerp(col, new Color(0.68f, 0.48f, 0.14f), 0.45f);
                    break;
                }

                case FishSpecies.Clownfish:
                {
                    Color orange = Color.Lerp(new Color(0.98f, 0.42f, 0.06f), new Color(0.86f, 0.26f, 0.04f), SmoothStep01(0.1f, 0.85f, cosT));
                    Color white  = new Color(0.97f, 0.98f, 0.99f);
                    Color black  = new Color(0.08f, 0.09f, 0.11f);

                    // 3 pita putih ikonik ikan badut dengan pinggiran hitam tipis
                    float midShift = Mathf.Clamp01(0.5f + cosT * 0.5f) * 0.035f; // lekukan maju khas pita tengah
                    float b1 = BandMask(u, 0.225f, 0.048f);
                    float b2 = BandMask(u + midShift, 0.535f, 0.062f);
                    float b3 = BandMask(u, 0.865f, 0.036f);
                    float whiteMask = Mathf.Max(b1, Mathf.Max(b2, b3));

                    float o1 = BandMask(u, 0.225f, 0.074f);
                    float o2 = BandMask(u + midShift, 0.535f, 0.088f);
                    float o3 = BandMask(u, 0.865f, 0.060f);
                    float borderMask = Mathf.Clamp01(Mathf.Max(o1, Mathf.Max(o2, o3)) - whiteMask);

                    col = Color.Lerp(orange, black, borderMask * 0.92f);
                    col = Color.Lerp(col, white, whiteMask);
                    break;
                }

                case FishSpecies.BlueTang:
                {
                    Color royalBlue = new Color(0.07f, 0.34f, 0.86f);
                    Color brightBlue = new Color(0.14f, 0.50f, 0.96f);
                    Color jetBlack  = new Color(0.06f, 0.07f, 0.11f);
                    Color tailYellow = new Color(0.98f, 0.84f, 0.12f);

                    col = Color.Lerp(brightBlue, royalBlue, SmoothStep01(-0.3f, 0.65f, cosT));

                    // Pola hitam melengkung ("palette" khas ikan Dori) dari mata ke pangkal ekor
                    float upperBand = SmoothStep01(0.10f, 0.22f, u) * (1f - SmoothStep01(0.86f, 0.94f, u))
                                    * SmoothStep01(-0.08f, 0.24f, cosT);
                    // Lubang oval biru di tengah sisi tubuh yang menjadi ciri khas Blue Tang
                    float du = (u - 0.52f) / 0.19f;
                    float dc = (cosT - 0.08f) / 0.28f;
                    float blueOval = 1f - SmoothStep01(0.55f, 1.0f, du * du + dc * dc);
                    float blackMask = Mathf.Clamp01(upperBand * (1f - blueOval));
                    col = Color.Lerp(col, jetBlack, blackMask * 0.95f);

                    // Transisi segitiga kuning di pangkal ekor
                    float yellowBase = SmoothStep01(0.84f, 0.96f, u) * (1f - SmoothStep01(0.35f, 0.72f, Mathf.Abs(cosT)));
                    col = Color.Lerp(col, tailYellow, yellowBase);
                    break;
                }

                case FishSpecies.MoorishIdol:
                {
                    Color white  = new Color(0.96f, 0.97f, 0.98f);
                    Color black  = new Color(0.07f, 0.08f, 0.10f);
                    Color gold   = new Color(0.96f, 0.78f, 0.14f);
                    Color orange = new Color(0.96f, 0.48f, 0.10f);

                    col = white;

                    // Moncong oranye-kuning + ujung hitam tipis
                    float snoutOrange = 1f - SmoothStep01(0.06f, 0.15f, u);
                    col = Color.Lerp(col, orange, snoutOrange * 0.9f);
                    if (u < 0.045f) col = Color.Lerp(col, black, 0.75f);

                    // Pita hitam lebar pertama melewati mata
                    float band1 = BandMask(u, 0.24f, 0.095f);
                    col = Color.Lerp(col, black, band1);

                    // Pelana emas hangat di sisi punggung tengah-belakang
                    float saddle = BandMask(u, 0.48f, 0.12f) * SmoothStep01(-0.15f, 0.35f, cosT);
                    col = Color.Lerp(col, gold, saddle * 0.92f);

                    // Pita hitam lebar kedua di bagian belakang tubuh
                    float band2 = BandMask(u, 0.72f, 0.125f);
                    col = Color.Lerp(col, black, band2);
                    break;
                }

                case FishSpecies.Butterflyfish:
                {
                    Color yellow = new Color(0.98f, 0.82f, 0.14f);
                    Color pearl  = new Color(0.97f, 0.95f, 0.86f);
                    Color black  = new Color(0.07f, 0.08f, 0.10f);

                    // Kuning cerah di punggung & belakang, mutiara putih di sisi depan
                    float yGrad = Mathf.Clamp01(SmoothStep01(0.45f, 0.85f, u) + SmoothStep01(0.20f, 0.75f, cosT) * 0.85f);
                    col = Color.Lerp(pearl, yellow, yGrad);

                    // Garis chevron keemasan halus di sisi tubuh
                    float chevron = Mathf.Sin((u * 30f - Mathf.Abs(cosT) * 6f));
                    if (u > 0.26f && u < 0.72f && chevron > 0.60f)
                        col = Color.Lerp(col, new Color(0.86f, 0.72f, 0.30f), 0.32f);

                    // Masker mata vertikal hitam tegas
                    float eyeMask = BandMask(u, 0.175f, 0.046f);
                    col = Color.Lerp(col, black, eyeMask);

                    // Ocellus (bintik mata palsu hitam berlingkar putih di belakang atas)
                    float du = (u - 0.73f) / 0.075f;
                    float dc = (cosT - 0.34f) / 0.22f;
                    float distSq = du * du + dc * dc;
                    if (distSq < 1.7f)
                    {
                        float whiteRing = 1f - SmoothStep01(1.0f, 1.65f, distSq);
                        float darkCore  = 1f - SmoothStep01(0.35f, 0.85f, distSq);
                        col = Color.Lerp(col, Color.white, whiteRing * 0.9f);
                        col = Color.Lerp(col, black, darkCore);
                    }
                    break;
                }

                default: // Parrotfish
                {
                    Color emerald  = new Color(0.06f, 0.68f, 0.64f);
                    Color cyan     = new Color(0.14f, 0.84f, 0.82f);
                    Color magenta  = new Color(0.94f, 0.26f, 0.58f);
                    Color roseBelly = new Color(0.96f, 0.56f, 0.72f);

                    col = Color.Lerp(cyan, emerald, SmoothStep01(-0.15f, 0.65f, cosT));
                    col = Color.Lerp(col, roseBelly, SmoothStep01(-0.20f, -0.78f, cosT) * 0.75f);

                    // Corak magenta cerah di wajah/pipi & pangkal ekor
                    float faceAccent = (1f - SmoothStep01(0.12f, 0.28f, u)) * SmoothStep01(-0.15f, 0.35f, -cosT);
                    float cheekWave  = BandMask(u, 0.16f, 0.045f) * SmoothStep01(0.25f, 0.75f, Mathf.Abs(sinT));
                    float tailGlow   = SmoothStep01(0.78f, 0.98f, u) * 0.65f;
                    col = Color.Lerp(col, magenta, Mathf.Clamp01(faceAccent * 0.85f + cheekWave * 0.60f + tailGlow));
                    break;
                }
            }

            // Detail anatomi mikro: bayangan tipis garis insang (operculum) & garis mulut
            float gillArc = Mathf.Abs(u - (0.24f - Mathf.Abs(cosT) * 0.03f));
            if (gillArc < 0.016f && Mathf.Abs(sinT) > 0.45f && cosT < 0.55f && cosT > -0.65f)
            {
                float gMask = 1f - gillArc / 0.016f;
                col *= Mathf.Lerp(1f, 0.74f, gMask * 0.65f);
            }
            if (u < 0.04f && cosT > -0.35f && cosT < 0.10f)
            {
                col *= 0.76f;
            }

            return col;
        }

        static float BandMask(float u, float center, float halfWidth)
        {
            float d = Mathf.Abs(u - center);
            return 1f - SmoothStep01(halfWidth * 0.65f, halfWidth, d);
        }

        // Setara fungsi HLSL smoothstep(edge0, edge1, x) -> mengembalikan 0..1
        static float SmoothStep01(float edge0, float edge1, float x)
        {
            float denom = edge1 - edge0;
            if (Mathf.Abs(denom) < 1e-6f) return x >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / denom);
            return t * t * (3f - 2f * t);
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  HELPER GEOMETRI & WINDING KELUAR
        // ─────────────────────────────────────────────────────────────────────────
        static void AddGridTriangles(int startIdx, int rows, int cols, List<int> tris)
        {
            for (int r = 0; r < rows - 1; r++)
            {
                for (int c = 0; c < cols - 1; c++)
                {
                    int i00 = startIdx + r * cols + c;
                    int i01 = i00 + 1;
                    int i10 = i00 + cols;
                    int i11 = i10 + 1;

                    tris.Add(i00); tris.Add(i10); tris.Add(i11);
                    tris.Add(i00); tris.Add(i11); tris.Add(i01);
                }
            }
        }

        static void AddTriOutward(List<Vector3> verts, List<int> tris, int a, int b, int c, Vector3 refCenter)
        {
            Vector3 va = verts[a];
            Vector3 vb = verts[b];
            Vector3 vc = verts[c];
            Vector3 n  = Vector3.Cross(vb - va, vc - va);
            Vector3 triCenter = (va + vb + vc) * (1f / 3f);
            if (Vector3.Dot(n, triCenter - refCenter) >= 0f)
            {
                tris.Add(a); tris.Add(b); tris.Add(c);
            }
            else
            {
                tris.Add(a); tris.Add(c); tris.Add(b);
            }
        }
    }
}

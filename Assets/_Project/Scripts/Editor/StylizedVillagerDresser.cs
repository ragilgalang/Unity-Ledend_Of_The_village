#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Eldara.EditorTools
{
    /// <summary>
    /// Mengganti visual manekin biru polos pada rig Humanoid Kevin Iglesias (HumanM / HumanF)
    /// dengan tubuh karakter 3D Stylized Eldara lengkap (wajah, mata, rambut, topi caping nelayan/petani,
    /// helm tambang berlentera, udeng pandai besi, kemeja, rompi, celemek, ikat pinggang, celana, sepatu bot)
    /// yang menempel presisi pada seluruh tulang animasi (B-hips .. B-head, lengan, kaki).
    /// Seluruh mesh & material disimpan permanen sebagai Asset agar aman dipakai di Prefab & Play Mode.
    /// </summary>
    public static class StylizedVillagerDresser
    {
        public enum HatStyle
        {
            None,
            FishermanCaping,
            FarmerStrawHat,
            MinerHelmet,
            BlacksmithUdeng,
            BuilderBandana,
            GathererRibbon
        }

        public enum HairStyle
        {
            ShortMale,
            BunFemale,
            BraidsFemale
        }

        public struct OutfitConfig
        {
            public string key;
            public bool isFemale;
            public Color skinColor;
            public Color hairColor;
            public Color shirtColor;
            public Color vestColor;       // alpha == 0 berarti tanpa rompi
            public Color beltColor;
            public Color pantsColor;
            public Color bootColor;
            public Color hatColor;
            public Color hatBandColor;
            public bool rolledSleeves;    // true = lengan bawah tampil kulit (Nelayan, Pandai Besi, Petani)
            public bool hasApron;         // celemek kulit / kain
            public Color apronColor;
            public bool hasScarf;         // selendang bahu
            public Color scarfColor;
            public bool hasMustache;
            public bool hasBeard;
            public bool hasBaitPouch;     // kantong umpan samping pinggang nelayan
            public HatStyle hatStyle;
            public HairStyle hairStyle;
        }

        private const string MeshAssetDir  = "Assets/_Project/Art/Characters/Meshes";
        private const string PartMatDir    = "Assets/_Project/Art/Characters/Materials/Parts";

        private static Dictionary<string, Mesh> cachedMeshes;

        /// <summary>
        /// Menyembunyikan SkinnedMeshRenderer manekin biru lalu membangun tubuh manusia stylized
        /// di atas tulang rest-pose rig Kevin Iglesias (dalam koordinat world rest-pose -> parent ke tulang).
        /// </summary>
        public static void DressCharacterRig(GameObject root, OutfitConfig cfg)
        {
            if (root == null) return;

            EnsureMeshesLoaded();

            // 1. Matikan mesh manekin biru bawaan Kevin Iglesias (tulang & Animator tetap 100% aktif!)
            var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                smrs[i].enabled = false;
            }

            // Hapus visual lama bila dipanggil ulang
            var oldVis = FindAllNamed(root.transform, "EldaraVisual");
            for (int i = 0; i < oldVis.Count; i++)
                Object.DestroyImmediate(oldVis[i]);

            // 2. Temukan tulang utama Humanoid Kevin Iglesias
            Transform bHips     = FindBone(root.transform, "B-hips");
            Transform bSpine    = FindBone(root.transform, "B-spine");
            Transform bChest    = FindBone(root.transform, "B-chest");
            Transform bNeck     = FindBone(root.transform, "B-neck");
            Transform bHead     = FindBone(root.transform, "B-head");
            Transform bUpArmL   = FindBone(root.transform, "B-upperArm.L");
            Transform bUpArmR   = FindBone(root.transform, "B-upperArm.R");
            Transform bForeL    = FindBone(root.transform, "B-forearm.L");
            Transform bForeR    = FindBone(root.transform, "B-forearm.R");
            Transform bHandL    = FindBone(root.transform, "B-hand.L");
            Transform bHandR    = FindBone(root.transform, "B-hand.R");
            Transform bThighL   = FindBone(root.transform, "B-thigh.L");
            Transform bThighR   = FindBone(root.transform, "B-thigh.R");
            Transform bShinL    = FindBone(root.transform, "B-shin.L");
            Transform bShinR    = FindBone(root.transform, "B-shin.R");
            Transform bFootL    = FindBone(root.transform, "B-foot.L");
            Transform bFootR    = FindBone(root.transform, "B-foot.R");
            Transform bToeL     = FindBone(root.transform, "B-toe.L");
            Transform bToeR     = FindBone(root.transform, "B-toe.R");

            if (bHips == null || bChest == null || bHead == null)
            {
                Debug.LogWarning("[StylizedVillagerDresser] Tulang B-hips/B-chest/B-head tidak ditemukan pada " + root.name);
                return;
            }

            // 3. Tentukan arah hadap rest-pose (+Z) secara otomatis dari vektor kaki->jari kaki
            Vector3 fwd = Vector3.forward;
            if (bFootL != null && bToeL != null)
            {
                Vector3 fd = bToeL.position - bFootL.position;
                fd.y = 0f;
                if (fd.sqrMagnitude > 0.0004f) fwd = fd.normalized;
            }
            Quaternion upright = Quaternion.LookRotation(fwd, Vector3.up);

            // 4. Siapkan material URP Lit permanen
            Material mSkin   = GetOrCreateMat(cfg.key + "_Skin",  cfg.skinColor, 0.28f, 0f);
            Material mHair   = GetOrCreateMat(cfg.key + "_Hair",  cfg.hairColor, 0.25f, 0f);
            Material mShirt  = GetOrCreateMat(cfg.key + "_Shirt", cfg.shirtColor, 0.14f, 0f);
            Material mVest   = cfg.vestColor.a > 0.05f ? GetOrCreateMat(cfg.key + "_Vest", cfg.vestColor, 0.22f, 0f) : null;
            Material mBelt   = GetOrCreateMat(cfg.key + "_Belt",  cfg.beltColor, 0.32f, 0f);
            Material mPants  = GetOrCreateMat(cfg.key + "_Pants", cfg.pantsColor, 0.14f, 0f);
            Material mBoot   = GetOrCreateMat(cfg.key + "_Boot",  cfg.bootColor, 0.34f, 0f);
            Material mHat    = GetOrCreateMat(cfg.key + "_Hat",   cfg.hatColor, 0.16f, 0f);
            Material mHatBnd = GetOrCreateMat(cfg.key + "_HatBnd", cfg.hatBandColor, 0.22f, 0f);
            Material mDark   = GetOrCreateMat("Common_DarkEye",   new Color(0.08f, 0.07f, 0.06f), 0.72f, 0f);
            Material mWhite  = GetOrCreateMat("Common_EyeGlint",  new Color(0.96f, 0.96f, 0.96f), 0.85f, 0f);
            Material mBrass  = GetOrCreateMat("Common_Brass",     new Color(0.86f, 0.68f, 0.22f), 0.68f, 0.75f);
            Material mLips   = GetOrCreateMat("Common_Mouth",     new Color(0.56f, 0.30f, 0.24f), 0.22f, 0f);
            Material mApron  = cfg.hasApron ? GetOrCreateMat(cfg.key + "_Apron", cfg.apronColor, 0.26f, 0f) : null;
            Material mScarf  = cfg.hasScarf ? GetOrCreateMat(cfg.key + "_Scarf", cfg.scarfColor, 0.16f, 0f) : null;

            float widthMul = cfg.isFemale ? 0.88f : 1.02f;

            // ── A. PINGGUL, SABUK & KELIMAN BAJU (B-hips) ──
            Transform hipsVis = MakeAnchor("EldaraVisual", bHips, bHips.position, upright);
            AddPart("Pelvis", hipsVis, GetMesh("SmoothSphere"), mPants,
                new Vector3(0f, -0.02f, 0f), Quaternion.identity,
                new Vector3(0.32f * widthMul, 0.22f, 0.23f * widthMul));
            AddPart("TunicSkirt", hipsVis, GetMesh("TunicHem"), mShirt,
                new Vector3(0f, -0.06f, 0f), Quaternion.identity,
                new Vector3(0.34f * widthMul, 0.24f, 0.25f * widthMul));
            AddPart("WaistBelt", hipsVis, GetMesh("SmoothCylinder"), mBelt,
                new Vector3(0f, 0.055f, 0f), Quaternion.identity,
                new Vector3(0.335f * widthMul, 0.068f, 0.245f * widthMul));
            AddPart("BeltBuckle", hipsVis, GetMesh("SmoothCube"), mBrass,
                new Vector3(0f, 0.055f, 0.128f * widthMul), Quaternion.identity,
                new Vector3(0.062f, 0.062f, 0.022f));

            if (cfg.hasBaitPouch)
            {
                // Kantong umpan & gulungan tali di pinggang kanan nelayan
                AddPart("BaitPouch", hipsVis, GetMesh("SmoothCube"), mBoot,
                    new Vector3(0.175f * widthMul, 0.00f, 0.03f), Quaternion.Euler(0f, 12f, -6f),
                    new Vector3(0.075f, 0.12f, 0.095f));
                AddPart("PouchFlap", hipsVis, GetMesh("SmoothCube"), mBelt,
                    new Vector3(0.180f * widthMul, 0.055f, 0.03f), Quaternion.Euler(0f, 12f, -8f),
                    new Vector3(0.082f, 0.032f, 0.102f));
            }

            if (cfg.hasApron && mApron != null)
            {
                AddPart("ApronLower", hipsVis, GetMesh("SmoothCube"), mApron,
                    new Vector3(0f, -0.14f, 0.122f * widthMul), Quaternion.Euler(4f, 0f, 0f),
                    new Vector3(0.24f * widthMul, 0.34f, 0.022f));
            }

            // ── B. PERUT / PINGGANG (B-spine) ──
            Transform spineBone = bSpine != null ? bSpine : bHips;
            float spineSpan = Mathf.Max(0.16f, bChest.position.y - spineBone.position.y);
            Transform spineVis = MakeAnchor("EldaraVisual", spineBone, spineBone.position, upright);
            AddPart("MidTorso", spineVis, GetMesh("SmoothCylinder"), mShirt,
                new Vector3(0f, spineSpan * 0.45f, 0f), Quaternion.identity,
                new Vector3(0.305f * widthMul, spineSpan + 0.12f, 0.225f * widthMul));
            if (mVest != null)
            {
                AddPart("VestWaist", spineVis, GetMesh("SmoothCylinder"), mVest,
                    new Vector3(0f, spineSpan * 0.50f, 0f), Quaternion.identity,
                    new Vector3(0.320f * widthMul, spineSpan + 0.08f, 0.238f * widthMul));
            }

            // ── C. DADA, ROMPI, KERAH & SELENDANG (B-chest) ──
            float chestTopY = (bNeck != null ? bNeck.position.y : bHead.position.y - 0.08f);
            float chestH    = Mathf.Max(0.22f, chestTopY - bChest.position.y);
            float shSpan    = (bUpArmL != null && bUpArmR != null)
                ? Vector3.Distance(bUpArmL.position, bUpArmR.position)
                : 0.34f * widthMul;

            Transform chestVis = MakeAnchor("EldaraVisual", bChest, bChest.position, upright);
            AddPart("UpperTorso", chestVis, GetMesh("TorsoChest"), mShirt,
                new Vector3(0f, chestH * 0.04f, 0f), Quaternion.identity,
                new Vector3(shSpan * 1.02f, chestH * 1.18f, 0.245f * widthMul));

            // Kerah baju rapi di pangkal leher
            AddPart("Collar", chestVis, GetMesh("SmoothCylinder"), mShirt,
                new Vector3(0f, chestH * 0.92f, 0f), Quaternion.identity,
                new Vector3(0.155f, 0.052f, 0.150f));

            if (mVest != null)
            {
                // Rompi terbuka depan (sisi kiri, sisi kanan, dan punggung) agar kemeja dalam terlihat kontras!
                float vw = shSpan * 0.45f;
                AddPart("VestLeft", chestVis, GetMesh("SmoothCube"), mVest,
                    new Vector3(-vw * 0.55f, chestH * 0.48f, 0.055f * widthMul), Quaternion.Euler(0f, 8f, 0f),
                    new Vector3(vw * 0.92f, chestH * 1.02f, 0.14f * widthMul));
                AddPart("VestRight", chestVis, GetMesh("SmoothCube"), mVest,
                    new Vector3( vw * 0.55f, chestH * 0.48f, 0.055f * widthMul), Quaternion.Euler(0f, -8f, 0f),
                    new Vector3(vw * 0.92f, chestH * 1.02f, 0.14f * widthMul));
                AddPart("VestBack", chestVis, GetMesh("SmoothCube"), mVest,
                    new Vector3(0f, chestH * 0.48f, -0.058f * widthMul), Quaternion.identity,
                    new Vector3(shSpan * 0.96f, chestH * 1.02f, 0.13f * widthMul));
                // Kancing / pengikat rompi
                AddPart("VestClasp", chestVis, GetMesh("SmoothSphere"), mBrass,
                    new Vector3(0f, chestH * 0.52f, 0.125f * widthMul), Quaternion.identity,
                    new Vector3(0.032f, 0.032f, 0.022f));
            }

            if (cfg.hasApron && mApron != null)
            {
                AddPart("ApronBib", chestVis, GetMesh("SmoothCube"), mApron,
                    new Vector3(0f, chestH * 0.45f, 0.126f * widthMul), Quaternion.identity,
                    new Vector3(0.22f * widthMul, chestH * 0.92f, 0.022f));
            }

            if (cfg.hasScarf && mScarf != null)
            {
                AddPart("ScarfSash", chestVis, GetMesh("SmoothCube"), mScarf,
                    new Vector3(0f, chestH * 0.48f, 0.126f * widthMul), Quaternion.Euler(0f, 0f, -34f),
                    new Vector3(0.075f, chestH * 1.28f, 0.026f));
                AddPart("ScarfNeck", chestVis, GetMesh("SmoothCylinder"), mScarf,
                    new Vector3(0f, chestH * 0.90f, 0f), Quaternion.identity,
                    new Vector3(0.175f, 0.048f, 0.170f));
            }

            // ── D. LEHER (B-neck) ──
            Transform neckBone = bNeck != null ? bNeck : bChest;
            Vector3 neckStart = bNeck != null ? bNeck.position - Vector3.up * 0.02f : bChest.position + Vector3.up * chestH;
            Vector3 neckEnd   = bHead.position + Vector3.up * 0.03f;
            AddLimbSegment("Neck", neckBone, neckStart, neckEnd, 0.056f, 0.050f, mSkin);

            // ── E. KEPALA, WAJAH, RAMBUT & TOPI PROFESI (B-head) ──
            Transform headVis = MakeAnchor("EldaraVisual", bHead, bHead.position, upright);
            float headCenterY = 0.095f;

            // Tengkorak & rahang membulat hangat
            AddPart("HeadSphere", headVis, GetMesh("SmoothSphere"), mSkin,
                new Vector3(0f, headCenterY, 0.008f), Quaternion.identity,
                new Vector3(0.195f, 0.225f, 0.205f));

            // Telinga kiri & kanan
            for (int s = -1; s <= 1; s += 2)
            {
                AddPart(s < 0 ? "Ear_L" : "Ear_R", headVis, GetMesh("SmoothSphere"), mSkin,
                    new Vector3(s * 0.098f, headCenterY - 0.006f, 0.002f), Quaternion.identity,
                    new Vector3(0.024f, 0.042f, 0.034f));

                // Mata hitam berkilau + titik cahaya putih agar wajah hidup
                AddPart(s < 0 ? "Eye_L" : "Eye_R", headVis, GetMesh("SmoothSphere"), mDark,
                    new Vector3(s * 0.038f, headCenterY + 0.008f, 0.098f), Quaternion.identity,
                    new Vector3(0.021f, 0.024f, 0.014f));
                AddPart(s < 0 ? "EyeGlint_L" : "EyeGlint_R", headVis, GetMesh("SmoothSphere"), mWhite,
                    new Vector3(s * 0.034f + 0.004f, headCenterY + 0.014f, 0.104f), Quaternion.identity,
                    new Vector3(0.007f, 0.007f, 0.006f));

                // Alis ekspresif
                AddPart(s < 0 ? "Brow_L" : "Brow_R", headVis, GetMesh("SmoothCube"), mHair,
                    new Vector3(s * 0.040f, headCenterY + 0.032f, 0.099f), Quaternion.Euler(0f, 0f, s * 6f),
                    new Vector3(0.038f, 0.010f, 0.012f));
            }

            // Hidung & mulut ramah
            AddPart("Nose", headVis, GetMesh("SmoothSphere"), mSkin,
                new Vector3(0f, headCenterY - 0.016f, 0.108f), Quaternion.identity,
                new Vector3(0.028f, 0.034f, 0.032f));
            AddPart("Mouth", headVis, GetMesh("SmoothCube"), mLips,
                new Vector3(0f, headCenterY - 0.052f, 0.098f), Quaternion.identity,
                new Vector3(0.038f, 0.009f, 0.012f));

            // Kumis & janggut (Nelayan pria & Pandai Besi)
            if (cfg.hasMustache)
            {
                AddPart("Mustache_L", headVis, GetMesh("SmoothCube"), mHair,
                    new Vector3(-0.020f, headCenterY - 0.038f, 0.105f), Quaternion.Euler(0f, 8f, 12f),
                    new Vector3(0.038f, 0.015f, 0.018f));
                AddPart("Mustache_R", headVis, GetMesh("SmoothCube"), mHair,
                    new Vector3( 0.020f, headCenterY - 0.038f, 0.105f), Quaternion.Euler(0f, -8f, -12f),
                    new Vector3(0.038f, 0.015f, 0.018f));
            }
            if (cfg.hasBeard)
            {
                AddPart("Beard", headVis, GetMesh("SmoothSphere"), mHair,
                    new Vector3(0f, headCenterY - 0.078f, 0.055f), Quaternion.identity,
                    new Vector3(0.115f, 0.105f, 0.095f));
            }

            // Rambut
            AddPart("HairCrown", headVis, GetMesh("HairCap"), mHair,
                new Vector3(0f, headCenterY + 0.010f, -0.004f), Quaternion.identity,
                new Vector3(0.214f, 0.232f, 0.222f));
            AddPart("HairBack", headVis, GetMesh("SmoothSphere"), mHair,
                new Vector3(0f, headCenterY - 0.025f, -0.038f), Quaternion.identity,
                new Vector3(0.185f, 0.175f, 0.165f));

            if (cfg.hairStyle == HairStyle.BunFemale)
            {
                AddPart("HairBun", headVis, GetMesh("SmoothSphere"), mHair,
                    new Vector3(0f, headCenterY + 0.020f, -0.118f), Quaternion.identity,
                    new Vector3(0.095f, 0.095f, 0.090f));
                AddPart("BunTie", headVis, GetMesh("SmoothCylinder"), mHatBnd,
                    new Vector3(0f, headCenterY + 0.020f, -0.098f), Quaternion.Euler(90f, 0f, 0f),
                    new Vector3(0.072f, 0.024f, 0.072f));
            }
            else if (cfg.hairStyle == HairStyle.BraidsFemale)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    AddPart(s < 0 ? "Braid_L" : "Braid_R", headVis, GetMesh("TaperedLimb"), mHair,
                        new Vector3(s * 0.078f, headCenterY - 0.02f, -0.088f), Quaternion.Euler(172f, 0f, s * 8f),
                        new Vector3(0.048f, 0.21f, 0.048f));
                    AddPart(s < 0 ? "BraidTie_L" : "BraidTie_R", headVis, GetMesh("SmoothSphere"), mHatBnd,
                        new Vector3(s * 0.092f, headCenterY - 0.22f, -0.105f), Quaternion.identity,
                        new Vector3(0.036f, 0.036f, 0.036f));
                }
            }

            // Penutup kepala khas profesi
            BuildHeadwear(headVis, headCenterY, cfg, mHat, mHatBnd, mBrass);

            // ── F. LENGAN KIRI & KANAN (B-upperArm, B-forearm, B-hand) ──
            Material mForearm = cfg.rolledSleeves ? mSkin : mShirt;
            BuildArm(bUpArmL, bForeL, bHandL, mShirt, mForearm, mSkin, mBelt, cfg.rolledSleeves, widthMul, -1f);
            BuildArm(bUpArmR, bForeR, bHandR, mShirt, mForearm, mSkin, mBelt, cfg.rolledSleeves, widthMul,  1f);

            // ── G. KAKI & SEPATU BOT KIRI & KANAN (B-thigh, B-shin, B-foot) ──
            BuildLeg(bThighL, bShinL, bFootL, bToeL, upright, mPants, mBoot, mBelt, widthMul);
            BuildLeg(bThighR, bShinR, bFootR, bToeR, upright, mPants, mBoot, mBelt, widthMul);
        }

        private static void BuildHeadwear(
            Transform headVis, float headCenterY, OutfitConfig cfg,
            Material mHat, Material mHatBnd, Material mBrass)
        {
            switch (cfg.hatStyle)
            {
                case HatStyle.FishermanCaping:
                case HatStyle.FarmerStrawHat:
                {
                    float hatScale = cfg.hatStyle == HatStyle.FishermanCaping ? 1.06f : 1.12f;
                    // Topi Caping anyaman bambu / jerami lebar melengkung organik
                    AddPart("CapingHat", headVis, GetMesh("CapingHat"), mHat,
                        new Vector3(0f, headCenterY + 0.088f, -0.004f), Quaternion.Euler(-5f, 0f, 0f),
                        new Vector3(hatScale, hatScale, hatScale));
                    // Pita lingkar luar mahkota caping (pas melingkari kerucut bagian tengah-atas)
                    AddPart("CapingBand", headVis, GetMesh("SmoothCylinder"), mHatBnd,
                        new Vector3(0f, headCenterY + 0.088f + 0.072f * hatScale, -0.010f), Quaternion.Euler(-5f, 0f, 0f),
                        new Vector3(0.325f * hatScale, 0.024f, 0.325f * hatScale));
                    // Puncak simpul caping tepat di ujung kerucut
                    AddPart("CapingTip", headVis, GetMesh("SmoothSphere"), mHatBnd,
                        new Vector3(0f, headCenterY + 0.088f + 0.158f * hatScale, -0.018f), Quaternion.identity,
                        new Vector3(0.044f, 0.036f, 0.044f));
                    break;
                }

                case HatStyle.MinerHelmet:
                {
                    // Helm penambang kokoh + lentera bercahaya di dahi
                    AddPart("MinerHelmet", headVis, GetMesh("MinerHelmet"), mHat,
                        new Vector3(0f, headCenterY + 0.025f, 0.002f), Quaternion.identity,
                        new Vector3(1.04f, 1.04f, 1.04f));
                    AddPart("HelmetRidge", headVis, GetMesh("SmoothCube"), mHatBnd,
                        new Vector3(0f, headCenterY + 0.152f, 0.00f), Quaternion.identity,
                        new Vector3(0.034f, 0.032f, 0.21f));
                    AddPart("LampHousing", headVis, GetMesh("SmoothCylinder"), mBrass,
                        new Vector3(0f, headCenterY + 0.076f, 0.125f), Quaternion.Euler(85f, 0f, 0f),
                        new Vector3(0.056f, 0.036f, 0.056f));
                    Material mLamp = GetOrCreateEmissiveMat("Common_MinerLamp", new Color(1.0f, 0.88f, 0.42f), new Color(1.0f, 0.82f, 0.30f) * 2.4f);
                    AddPart("LampLens", headVis, GetMesh("SmoothSphere"), mLamp,
                        new Vector3(0f, headCenterY + 0.076f, 0.142f), Quaternion.identity,
                        new Vector3(0.042f, 0.042f, 0.018f));
                    break;
                }

                case HatStyle.BlacksmithUdeng:
                case HatStyle.BuilderBandana:
                {
                    AddPart("Headband", headVis, GetMesh("SmoothCylinder"), mHat,
                        new Vector3(0f, headCenterY + 0.048f, 0.004f), Quaternion.Euler(-4f, 0f, 0f),
                        new Vector3(0.218f, 0.050f, 0.226f));
                    AddPart("HeadbandKnot", headVis, GetMesh("SmoothSphere"), mHatBnd,
                        new Vector3(0.098f, headCenterY + 0.052f, -0.055f), Quaternion.identity,
                        new Vector3(0.048f, 0.048f, 0.042f));
                    AddPart("HeadbandTail", headVis, GetMesh("SmoothCube"), mHat,
                        new Vector3(0.112f, headCenterY + 0.005f, -0.068f), Quaternion.Euler(8f, 0f, 16f),
                        new Vector3(0.036f, 0.095f, 0.014f));
                    break;
                }

                case HatStyle.GathererRibbon:
                {
                    AddPart("HairRibbon", headVis, GetMesh("SmoothCylinder"), mHat,
                        new Vector3(0f, headCenterY + 0.058f, 0.002f), Quaternion.Euler(-10f, 0f, 0f),
                        new Vector3(0.216f, 0.032f, 0.224f));
                    AddPart("FlowerAccent", headVis, GetMesh("SmoothSphere"), mHatBnd,
                        new Vector3(-0.095f, headCenterY + 0.062f, 0.048f), Quaternion.identity,
                        new Vector3(0.052f, 0.052f, 0.028f));
                    break;
                }
            }
        }

        private static void BuildArm(
            Transform bUp, Transform bFore, Transform bHand,
            Material mShirt, Material mForearm, Material mSkin, Material mCuff,
            bool rolledSleeves, float widthMul, float sideSign)
        {
            if (bUp == null || bFore == null || bHand == null) return;

            float armR = 0.058f * Mathf.Lerp(0.88f, 1.05f, widthMul - 0.85f);
            Vector3 pUp   = bUp.position;
            Vector3 pFore = bFore.position;
            Vector3 pHand = bHand.position;

            // Bahu bulat & lengan atas
            AddWorldSphere("ShoulderCap", bUp, pUp, armR * 1.18f, mShirt);
            AddLimbSegment("UpperArm", bUp, pUp, pFore, armR * 1.05f, armR * 0.90f, mShirt);

            // Lipatan gulungan lengan di siku bila lengan tergulung
            if (rolledSleeves)
            {
                Vector3 cuffDir = (pFore - pUp).normalized;
                Vector3 cuffPos = pFore - cuffDir * 0.035f;
                AddLimbSegment("SleeveCuff", bUp, cuffPos - cuffDir * 0.022f, cuffPos + cuffDir * 0.022f, armR * 1.04f, armR * 1.04f, mShirt);
            }

            // Siku & lengan bawah
            AddWorldSphere("ElbowJoint", bFore, pFore, armR * 0.86f, mForearm);
            AddLimbSegment("Forearm", bFore, pFore, pHand, armR * 0.85f, armR * 0.68f, mForearm);

            // Pergelangan & telapak tangan manusia (menggenggam pancing/palu/beliung)
            Vector3 handDir = (pHand - pFore).normalized;
            AddWorldSphere("HandPalm", bHand, pHand + handDir * 0.045f, armR * 0.82f, mSkin);
            AddLimbSegment("HandFingers", bHand, pHand, pHand + handDir * 0.088f, armR * 0.72f, armR * 0.58f, mSkin);
        }

        private static void BuildLeg(
            Transform bThigh, Transform bShin, Transform bFoot, Transform bToe,
            Quaternion upright, Material mPants, Material mBoot, Material mCuff, float widthMul)
        {
            if (bThigh == null || bShin == null || bFoot == null) return;

            float legR = 0.082f * Mathf.Lerp(0.90f, 1.05f, widthMul - 0.85f);
            Vector3 pThigh = bThigh.position;
            Vector3 pShin  = bShin.position;
            Vector3 pFoot  = bFoot.position;

            // Paha & lutut
            AddWorldSphere("HipJoint", bThigh, pThigh, legR * 1.04f, mPants);
            AddLimbSegment("Thigh", bThigh, pThigh, pShin, legR * 1.04f, legR * 0.84f, mPants);
            AddWorldSphere("KneeJoint", bShin, pShin, legR * 0.82f, mPants);

            // Betis atas (celana) + betis bawah (sepatu bot tinggi nelayan/pekerja!)
            Vector3 bootTop = Vector3.Lerp(pShin, pFoot, 0.48f);
            AddLimbSegment("UpperShin", bShin, pShin, bootTop, legR * 0.82f, legR * 0.74f, mPants);
            AddLimbSegment("BootCuff", bShin, bootTop + Vector3.up * 0.015f, bootTop - Vector3.up * 0.025f, legR * 0.82f, legR * 0.80f, mCuff);
            AddLimbSegment("BootShaft", bShin, bootTop, pFoot, legR * 0.76f, legR * 0.70f, mBoot);

            // Sepatu bot menapak rata di tanah (menghadap +Z kaki)
            Transform footVis = MakeAnchor("EldaraVisual", bFoot, pFoot, upright);
            float footLen = bToe != null ? Mathf.Max(0.18f, Vector3.Distance(pFoot, bToe.position) * 1.65f) : 0.23f;
            float soleOffset = Mathf.Max(0.02f, pFoot.y);
            AddPart("BootFoot", footVis, GetMesh("BootMesh"), mBoot,
                new Vector3(0f, -soleOffset * 0.52f, footLen * 0.20f), Quaternion.identity,
                new Vector3(legR * 1.55f, Mathf.Max(0.085f, soleOffset * 1.05f), footLen));
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  HELPER PEMBENTUK BAGIAN TUBUH & ANCHOR TULANG
        // ─────────────────────────────────────────────────────────────────────────
        private static Transform MakeAnchor(string name, Transform bone, Vector3 worldPos, Quaternion worldRot)
        {
            var go = new GameObject(name);
            go.transform.position = worldPos;
            go.transform.rotation = worldRot;
            go.transform.SetParent(bone, true);
            return go.transform;
        }

        private static GameObject AddPart(
            string name, Transform parent, Mesh mesh, Material mat,
            Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        private static void AddWorldSphere(string name, Transform bone, Vector3 worldPos, float radius, Material mat)
        {
            var go = new GameObject(name);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * (radius * 2f);
            go.transform.SetParent(bone, true);

            go.AddComponent<MeshFilter>().sharedMesh = GetMesh("SmoothSphere");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
        }

        private static void AddLimbSegment(
            string name, Transform bone, Vector3 startWorld, Vector3 endWorld,
            float rStart, float rEnd, Material mat)
        {
            Vector3 diff = endWorld - startWorld;
            float len = diff.magnitude;
            if (len < 0.005f) return;

            var go = new GameObject(name);
            go.transform.position = startWorld;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, diff / len);
            float avgR = (rStart + rEnd) * 0.5f;
            go.transform.localScale = new Vector3(avgR * 2f, len, avgR * 2f);
            go.transform.SetParent(bone, true);

            go.AddComponent<MeshFilter>().sharedMesh = GetMesh("TaperedLimb");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
        }

        private static Transform FindBone(Transform root, string boneName)
        {
            if (root == null) return null;
            if (root.name == boneName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform f = FindBone(root.GetChild(i), boneName);
                if (f != null) return f;
            }
            return null;
        }

        private static List<GameObject> FindAllNamed(Transform root, string name)
        {
            var list = new List<GameObject>();
            CollectNamed(root, name, list);
            return list;
        }

        private static void CollectNamed(Transform cur, string name, List<GameObject> list)
        {
            if (cur == null) return;
            if (cur.name == name) { list.Add(cur.gameObject); return; }
            for (int i = 0; i < cur.childCount; i++) CollectNamed(cur.GetChild(i), name, list);
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  MESH & MATERIAL ASSET PERSISTEN (TIDAK PERNAH HILANG DI PREFAB)
        // ─────────────────────────────────────────────────────────────────────────
        private static Mesh GetMesh(string name)
        {
            EnsureMeshesLoaded();
            Mesh m;
            if (cachedMeshes != null && cachedMeshes.TryGetValue(name, out m) && m != null)
                return m;

            Mesh built = CreateMeshByKey(name);
            string path = MeshAssetDir + "/VMesh_" + name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null)
                AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(built, path);
            if (cachedMeshes == null) cachedMeshes = new Dictionary<string, Mesh>();
            cachedMeshes[name] = built;
            return built;
        }

        private static readonly string[] AllMeshKeys =
        {
            "SmoothSphere", "SmoothCube", "SmoothCylinder", "TaperedLimb",
            "TorsoChest", "TunicHem", "CapingHat", "MinerHelmet", "HairCap", "BootMesh"
        };

        private static void EnsureMeshesLoaded()
        {
            EnsureFolder("Assets/_Project/Art/Characters");
            EnsureFolder(MeshAssetDir);

            if (cachedMeshes == null)
                cachedMeshes = new Dictionary<string, Mesh>();

            bool anyCreated = false;
            for (int i = 0; i < AllMeshKeys.Length; i++)
            {
                string key = AllMeshKeys[i];
                Mesh existing;
                if (cachedMeshes.TryGetValue(key, out existing) && existing != null)
                    continue;

                string path = MeshAssetDir + "/VMesh_" + key + ".asset";
                Mesh loaded = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (loaded == null)
                {
                    loaded = CreateMeshByKey(key);
                    AssetDatabase.CreateAsset(loaded, path);
                    anyCreated = true;
                }
                // Simpan berdasarkan key eksplisit (aman meskipun Unity menamai main asset sesuai nama file!)
                cachedMeshes[key] = loaded;
            }

            if (anyCreated) AssetDatabase.SaveAssets();
        }

        private static Mesh CreateMeshByKey(string key)
        {
            switch (key)
            {
                case "SmoothSphere":   return BuildSphereMesh("SmoothSphere", 18, 12);
                case "SmoothCube":     return BuildCubeMesh("SmoothCube");
                case "SmoothCylinder": return BuildCylinderMesh("SmoothCylinder", 20);
                case "TaperedLimb":    return BuildTaperedLimbMesh("TaperedLimb", 16);
                case "TorsoChest":     return BuildTorsoChestMesh("TorsoChest", 22);
                case "TunicHem":       return BuildTunicHemMesh("TunicHem", 22);
                case "CapingHat":      return BuildCapingHatMesh("CapingHat", 32);
                case "MinerHelmet":    return BuildMinerHelmetMesh("MinerHelmet", 24);
                case "HairCap":        return BuildHairCapMesh("HairCap", 22);
                case "BootMesh":       return BuildBootMesh("BootMesh", 16);
                default:               return BuildSphereMesh(key, 16, 10);
            }
        }

        private static Material GetOrCreateMat(string key, Color color, float smoothness, float metallic)
        {
            EnsureFolder("Assets/_Project/Art/Characters");
            EnsureFolder("Assets/_Project/Art/Characters/Materials");
            EnsureFolder(PartMatDir);

            string path = PartMatDir + "/M_VP_" + key + ".mat";
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urpLit) { name = "M_VP_" + key };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", color);
            mat.color = color;
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateEmissiveMat(string key, Color baseCol, Color emissiveCol)
        {
            Material mat = GetOrCreateMat(key, baseCol, 0.85f, 0.1f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissiveCol);
            EditorUtility.SetDirty(mat);
            return mat;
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

        // ─────────────────────────────────────────────────────────────────────────
        //  GENERATOR MESH LATHE / ORGANIK (WINDING KELUAR TERVERIFIKASI)
        // ─────────────────────────────────────────────────────────────────────────
        // Untuk profil (r, y) dari bawah -> atas, winding keluar adalah (i00, i01, i10) & (i01, i11, i10)
        private static Mesh BuildLatheMesh(string name, Vector2[] profile, int segs, float zScale = 1f)
        {
            var verts = new List<Vector3>();
            var tris  = new List<int>();
            int rings = profile.Length;

            for (int r = 0; r < rings; r++)
            {
                float rad = profile[r].x;
                float y   = profile[r].y;
                for (int s = 0; s < segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Sin(a) * rad, y, Mathf.Cos(a) * rad * zScale));
                }
            }

            for (int r = 0; r < rings - 1; r++)
            {
                int r0 = r * segs;
                int r1 = (r + 1) * segs;
                for (int s = 0; s < segs; s++)
                {
                    int sn = (s + 1) % segs;
                    tris.Add(r0 + s);  tris.Add(r0 + sn); tris.Add(r1 + s);
                    tris.Add(r0 + sn); tris.Add(r1 + sn); tris.Add(r1 + s);
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildSphereMesh(string name, int segs, int rings)
        {
            var prof = new Vector2[rings + 1];
            for (int i = 0; i <= rings; i++)
            {
                float phi = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, i / (float)rings);
                float r = Mathf.Max(0.001f, Mathf.Cos(phi) * 0.5f);
                float y = Mathf.Sin(phi) * 0.5f;
                prof[i] = new Vector2(r, y);
            }
            return BuildLatheMesh(name, prof, segs);
        }

        private static Mesh BuildCylinderMesh(string name, int segs)
        {
            Vector2[] prof =
            {
                new Vector2(0.001f, -0.50f),
                new Vector2(0.50f,  -0.50f),
                new Vector2(0.50f,   0.50f),
                new Vector2(0.001f,  0.50f)
            };
            return BuildLatheMesh(name, prof, segs);
        }

        private static Mesh BuildTaperedLimbMesh(string name, int segs)
        {
            // Y dari 0 (pangkal sendi) ke 1 (ujung sendi), melengkung halus di ujung
            Vector2[] prof =
            {
                new Vector2(0.001f, -0.02f),
                new Vector2(0.54f,   0.04f),
                new Vector2(0.52f,   0.35f),
                new Vector2(0.46f,   0.75f),
                new Vector2(0.42f,   0.96f),
                new Vector2(0.001f,  1.02f)
            };
            return BuildLatheMesh(name, prof, segs);
        }

        private static Mesh BuildTorsoChestMesh(string name, int segs)
        {
            // Dada anatomis: ramping di pinggang (y=0), lebar di bahu (y=0.78), mengerucut ke kerah (y=1.0)
            Vector2[] prof =
            {
                new Vector2(0.001f, -0.08f),
                new Vector2(0.41f,  -0.04f),
                new Vector2(0.44f,   0.25f),
                new Vector2(0.50f,   0.62f),
                new Vector2(0.51f,   0.82f),
                new Vector2(0.36f,   0.94f),
                new Vector2(0.22f,   1.00f),
                new Vector2(0.001f,  1.02f)
            };
            return BuildLatheMesh(name, prof, segs);
        }

        private static Mesh BuildTunicHemMesh(string name, int segs)
        {
            // Keliman bawah baju / tunik sedikit mengembang alami
            Vector2[] prof =
            {
                new Vector2(0.001f, -0.50f),
                new Vector2(0.54f,  -0.46f),
                new Vector2(0.51f,   0.00f),
                new Vector2(0.47f,   0.48f),
                new Vector2(0.001f,  0.50f)
            };
            return BuildLatheMesh(name, prof, segs);
        }

        private static Mesh BuildCapingHatMesh(string name, int segs)
        {
            // Topi Caping Nelayan / Petani Nusantara (tebal, sisi bawah & sisi atas solid!)
            Vector2[] prof =
            {
                new Vector2(0.085f,  0.005f), // rongga bawah dalam
                new Vector2(0.205f, -0.015f), // lereng bawah tengah
                new Vector2(0.295f, -0.025f), // tepi luar bawah
                new Vector2(0.300f, -0.008f), // ketebalan tepi anyaman
                new Vector2(0.220f,  0.036f), // lereng atas luar melengkung
                new Vector2(0.125f,  0.092f), // lereng atas tengah
                new Vector2(0.048f,  0.138f), // kubah puncak
                new Vector2(0.002f,  0.156f)  // puncak kerucut caping
            };
            return BuildLatheMesh(name, prof, segs);
        }

        private static Mesh BuildMinerHelmetMesh(string name, int segs)
        {
            // Helm tambang bulat kokoh dengan pinggiran tebal
            Vector2[] prof =
            {
                new Vector2(0.092f,  0.000f),
                new Vector2(0.132f, -0.006f),
                new Vector2(0.134f,  0.012f),
                new Vector2(0.118f,  0.022f),
                new Vector2(0.116f,  0.068f),
                new Vector2(0.098f,  0.104f),
                new Vector2(0.062f,  0.124f),
                new Vector2(0.002f,  0.132f)
            };
            return BuildLatheMesh(name, prof, segs);
        }

        private static Mesh BuildHairCapMesh(string name, int segs)
        {
            // Kubah rambut memeluk bagian atas dan belakang kepala
            Vector2[] prof =
            {
                new Vector2(0.47f,  0.02f),
                new Vector2(0.51f,  0.18f),
                new Vector2(0.49f,  0.34f),
                new Vector2(0.38f,  0.46f),
                new Vector2(0.20f,  0.52f),
                new Vector2(0.002f, 0.54f)
            };
            return BuildLatheMesh(name, prof, segs);
        }

        private static Mesh BuildBootMesh(string name, int segs)
        {
            // Sepatu bot kulit membulat memanjang ke depan (+Z)
            var prof = new Vector2[]
            {
                new Vector2(0.001f, -0.50f),
                new Vector2(0.46f,  -0.48f),
                new Vector2(0.50f,  -0.25f),
                new Vector2(0.47f,   0.22f),
                new Vector2(0.36f,   0.46f),
                new Vector2(0.001f,  0.50f)
            };
            return BuildLatheMesh(name, prof, segs, 1.0f);
        }

        private static Mesh BuildCubeMesh(string name)
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh copy = Object.Instantiate(tmp.GetComponent<MeshFilter>().sharedMesh);
            copy.name = name;
            Object.DestroyImmediate(tmp);
            return copy;
        }
    }
}
#endif

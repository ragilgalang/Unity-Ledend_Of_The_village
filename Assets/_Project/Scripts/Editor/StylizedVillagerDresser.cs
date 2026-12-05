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
            GathererRibbon,
            VillageLeaderCrown,
            GuardHelmet,
            MerchantBeret,
            WizardHat,
            HunterHood,
            HerbalistKerchief,
            CourierCap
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
            public Color eyeIrisColor;    // warna iris mata realistis (default cokelat hangat bila alpha == 0)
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
            public bool hasLongBeard;     // janggut panjang terawat untuk Dukun / Penyihir
            public bool hasBaitPouch;     // kantong umpan samping pinggang nelayan
            public bool isVillageLeader;  // jubah kebesaran, mantel merah-emas, medali zamrud, janggut rapi, & tongkat pemimpin
            public Color mantleColor;     // warna mantel / jubah bahu pemimpin desa atau profesi bercape
            public Color accentGoldColor; // warna emas kebesaran / aksen logam
            public bool hasShoulderCape;  // mantel bahu organik (Penjaga, Pemburu, Pedagang)
            public float capeLengthScale; // skala panjang mantel (default 0.78f bila <= 0)
            public bool hasArmorPlate;    // pelindung dada & bahu baja halus (Penjaga / Ksatria)
            public bool hasRobeSkirt;     // rok / jubah bawah berlipit elegan (Gadis Penenun, Nenek Jamu, Dukun, Pedagang)
            public Color skirtColor;      // warna rok / jubah bawah (fallback ke shirtColor bila alpha == 0)
            public bool hasSatchel;       // tas selempang kulit di pinggang (Pedagang, Jamu, Pemuda Kurir, Penenun)
            public bool hasQuiver;        // tabung anak panah di punggung (Pemburu Rimba)
            public bool hasBeltSword;     // pedang bersarung di pinggang kiri (Penjaga)
            public bool hasBeltAxe;       // kapak tempa di pinggang kanan (Penebang Kayu)
            public bool hasScrollCase;    // gulungan piagam / catatan di pinggang kiri (Pedagang / Tetua)
            public bool hasWizardStaff;   // tongkat mistis berkristal biru di samping tangan kanan (Dukun)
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
            bool needMantle  = cfg.isVillageLeader || cfg.hasShoulderCape;
            Material mMantle = needMantle ? GetOrCreateMat(cfg.key + "_Mantle", cfg.mantleColor.a > 0.05f ? cfg.mantleColor : new Color(0.54f, 0.10f, 0.14f), 0.20f, 0f) : null;
            Material mGold   = (cfg.isVillageLeader || cfg.accentGoldColor.a > 0.05f)
                ? GetOrCreateMat(cfg.key + "_AccentGold", cfg.accentGoldColor.a > 0.05f ? cfg.accentGoldColor : new Color(0.92f, 0.74f, 0.22f), 0.76f, 0.82f)
                : mBrass;
            Material mSteel  = (cfg.hasArmorPlate || cfg.hasBeltSword || cfg.hasBeltAxe || cfg.hatStyle == HatStyle.GuardHelmet)
                ? GetOrCreateMat("Common_ForgedSteel", new Color(0.68f, 0.72f, 0.78f), 0.72f, 0.80f)
                : null;
            Material mSteelDark = (cfg.hasArmorPlate || cfg.hasBeltSword || cfg.hatStyle == HatStyle.GuardHelmet)
                ? GetOrCreateMat("Common_DarkSteel", new Color(0.32f, 0.35f, 0.40f), 0.58f, 0.72f)
                : null;
            Material mLeather = GetOrCreateMat("Common_CraftLeather", new Color(0.38f, 0.23f, 0.12f), 0.32f, 0f);
            Material mWood    = GetOrCreateMat("Common_CarvedWood", new Color(0.42f, 0.26f, 0.14f), 0.26f, 0f);
            Material mSkirt   = cfg.hasRobeSkirt
                ? GetOrCreateMat(cfg.key + "_Skirt", cfg.skirtColor.a > 0.05f ? cfg.skirtColor : cfg.shirtColor, 0.16f, 0f)
                : null;
            Material mEmerald = cfg.isVillageLeader ? GetOrCreateEmissiveMat("Common_LeaderEmerald", new Color(0.10f, 0.78f, 0.48f), new Color(0.08f, 0.72f, 0.42f) * 0.85f) : null;
            Material mArcane  = cfg.hasWizardStaff ? GetOrCreateEmissiveMat("Common_WizardCrystal", new Color(0.28f, 0.84f, 1.0f), new Color(0.22f, 0.74f, 0.96f) * 0.75f) : null;
            Color irisCol     = cfg.eyeIrisColor.a > 0.05f ? cfg.eyeIrisColor : new Color(0.28f, 0.17f, 0.09f);
            Material mIris    = cfg.eyeIrisColor.a > 0.05f
                ? GetOrCreateMat(cfg.key + "_Iris", irisCol, 0.78f, 0f)
                : GetOrCreateMat("Common_WarmIris", irisCol, 0.78f, 0f);
            Material mLid     = GetOrCreateMat("Common_EyeLash", new Color(0.14f, 0.10f, 0.08f), 0.35f, 0f);

            float widthMul = cfg.isFemale ? 0.88f : (cfg.isVillageLeader ? 1.06f : 1.02f);

            // ── A. PINGGUL, SABUK & KELIMAN BAJU (B-hips) ──
            Transform hipsVis = MakeAnchor("EldaraVisual", bHips, bHips.position, upright);
            AddPart("Pelvis", hipsVis, GetMesh("SmoothSphere"), mPants,
                new Vector3(0f, -0.02f, 0f), Quaternion.identity,
                new Vector3(0.32f * widthMul, 0.22f, 0.23f * widthMul));
            if (cfg.isVillageLeader)
            {
                // Jubah kebesaran berlipit elegan menjuntai hingga betis + lis emas di tepi bawah
                AddPart("LeaderRobeSkirt", hipsVis, GetMesh("LeaderRobeSkirt"), mVest != null ? mVest : mShirt,
                    new Vector3(0f, 0.02f, 0f), Quaternion.identity,
                    new Vector3(widthMul, 1.0f, widthMul));
                AddPart("LeaderRobeGoldHem", hipsVis, GetMesh("SmoothCylinder"), mGold,
                    new Vector3(0f, -0.495f, 0f), Quaternion.identity,
                    new Vector3(0.478f * widthMul, 0.036f, 0.372f * widthMul));
                // Panel kain tengah berlis emas (tabard / kain kebesaran depan)
                AddPart("LeaderFrontPanel", hipsVis, GetMesh("SmoothCube"), mMantle,
                    new Vector3(0f, -0.22f, 0.135f * widthMul), Quaternion.Euler(-4f, 0f, 0f),
                    new Vector3(0.135f * widthMul, 0.50f, 0.026f));
                AddPart("LeaderFrontTrimL", hipsVis, GetMesh("SmoothCube"), mGold,
                    new Vector3(-0.072f * widthMul, -0.22f, 0.138f * widthMul), Quaternion.Euler(-4f, 0f, 0f),
                    new Vector3(0.016f, 0.50f, 0.028f));
                AddPart("LeaderFrontTrimR", hipsVis, GetMesh("SmoothCube"), mGold,
                    new Vector3( 0.072f * widthMul, -0.22f, 0.138f * widthMul), Quaternion.Euler(-4f, 0f, 0f),
                    new Vector3(0.016f, 0.50f, 0.028f));

                // Gulungan piagam desa berselubung emas di pinggang kiri
                AddPart("RoyalScrollCase", hipsVis, GetMesh("SmoothCylinder"), mBelt,
                    new Vector3(-0.185f * widthMul, -0.02f, 0.04f), Quaternion.Euler(22f, 0f, 18f),
                    new Vector3(0.056f, 0.22f, 0.056f));
                AddPart("RoyalScrollCapTop", hipsVis, GetMesh("SmoothCylinder"), mGold,
                    new Vector3(-0.218f * widthMul, 0.075f, 0.08f), Quaternion.Euler(22f, 0f, 18f),
                    new Vector3(0.064f, 0.028f, 0.064f));
                AddPart("RoyalScrollCapBot", hipsVis, GetMesh("SmoothCylinder"), mGold,
                    new Vector3(-0.152f * widthMul, -0.115f, 0.00f), Quaternion.Euler(22f, 0f, 18f),
                    new Vector3(0.064f, 0.028f, 0.064f));
            }
            else if (cfg.hasRobeSkirt && mSkirt != null)
            {
                // Rok / jubah bawah berlipit lembut dengan ruang gerak kaki lega saat berjalan (anti tembus lutut!)
                float skirtLen = cfg.isFemale ? 0.84f : 0.82f;
                AddPart("ProfessionRobeSkirt", hipsVis, GetMesh("LeaderRobeSkirt"), mSkirt,
                    new Vector3(0f, 0.02f, 0f), Quaternion.identity,
                    new Vector3(widthMul * 1.04f, skirtLen, widthMul * 1.16f));
                if (cfg.accentGoldColor.a > 0.05f)
                {
                    AddPart("ProfessionRobeTrim", hipsVis, GetMesh("SmoothCylinder"), mGold,
                        new Vector3(0f, -0.495f * skirtLen + 0.015f, 0f), Quaternion.identity,
                        new Vector3(0.494f * widthMul, 0.026f, 0.426f * widthMul));
                }
            }
            else
            {
                AddPart("TunicSkirt", hipsVis, GetMesh("TunicHem"), mShirt,
                    new Vector3(0f, -0.06f, 0f), Quaternion.identity,
                    new Vector3(0.34f * widthMul, 0.24f, 0.25f * widthMul));
            }
            AddPart("WaistBelt", hipsVis, GetMesh("SmoothCylinder"), mBelt,
                new Vector3(0f, 0.055f, 0f), Quaternion.identity,
                new Vector3((cfg.isVillageLeader ? 0.352f : 0.335f) * widthMul, cfg.isVillageLeader ? 0.086f : 0.068f, (cfg.isVillageLeader ? 0.262f : 0.245f) * widthMul));
            AddPart("BeltBuckle", hipsVis, GetMesh("SmoothCube"), mGold,
                new Vector3(0f, 0.055f, (cfg.isVillageLeader ? 0.138f : 0.128f) * widthMul), Quaternion.identity,
                new Vector3(cfg.isVillageLeader ? 0.086f : 0.062f, cfg.isVillageLeader ? 0.074f : 0.062f, 0.026f));
            if (cfg.isVillageLeader && mEmerald != null)
            {
                AddPart("BeltEmerald", hipsVis, GetMesh("SmoothSphere"), mEmerald,
                    new Vector3(0f, 0.055f, 0.152f * widthMul), Quaternion.identity,
                    new Vector3(0.036f, 0.036f, 0.018f));
            }

            if (cfg.hasBaitPouch)
            {
                // Kantong umpan & gulungan tali di pinggang kanan nelayan
                AddPart("BaitPouch", hipsVis, GetMesh("SmoothSphere"), mBoot,
                    new Vector3(0.175f * widthMul, -0.01f, 0.03f), Quaternion.Euler(0f, 12f, -6f),
                    new Vector3(0.085f, 0.125f, 0.105f));
                AddPart("PouchFlap", hipsVis, GetMesh("SmoothSphere"), mBelt,
                    new Vector3(0.180f * widthMul, 0.045f, 0.03f), Quaternion.Euler(0f, 12f, -8f),
                    new Vector3(0.090f, 0.038f, 0.108f));
            }

            if (cfg.hasSatchel)
            {
                // Tas selempang kulit organik membulat di pinggang kanan (Pedagang, Jamu, Kurir, Penenun)
                float sx = (cfg.hasRobeSkirt ? 0.212f : 0.185f) * widthMul;
                AddPart("SatchelBag", hipsVis, GetMesh("SmoothSphere"), mLeather,
                    new Vector3(sx, -0.04f, -0.01f), Quaternion.Euler(4f, 8f, -10f),
                    new Vector3(0.092f, 0.165f, 0.155f));
                AddPart("SatchelFlap", hipsVis, GetMesh("SmoothSphere"), mBelt,
                    new Vector3(sx + 0.009f * widthMul, 0.025f, -0.01f), Quaternion.Euler(4f, 8f, -10f),
                    new Vector3(0.096f, 0.068f, 0.158f));
                AddPart("SatchelClasp", hipsVis, GetMesh("SmoothSphere"), mGold,
                    new Vector3(sx + 0.050f * widthMul, -0.012f, -0.01f), Quaternion.identity,
                    new Vector3(0.022f, 0.028f, 0.026f));
            }

            if (cfg.hasScrollCase && !cfg.isVillageLeader)
            {
                // Tabung gulungan catatan / peta dagang di pinggang kiri
                AddPart("MerchantScrollCase", hipsVis, GetMesh("SmoothCylinder"), mLeather,
                    new Vector3(-0.180f * widthMul, -0.02f, 0.03f), Quaternion.Euler(22f, 0f, 16f),
                    new Vector3(0.052f, 0.21f, 0.052f));
                AddPart("MerchantScrollTop", hipsVis, GetMesh("SmoothCylinder"), mGold,
                    new Vector3(-0.208f * widthMul, 0.072f, 0.068f), Quaternion.Euler(22f, 0f, 16f),
                    new Vector3(0.058f, 0.024f, 0.058f));
            }

            if (cfg.hasBeltSword && mSteel != null)
            {
                // Pedang ksatria bersarung rapi di pinggang kiri (bergerak alami mengikuti langkah kaki!)
                Transform swRoot = new GameObject("BeltSword").transform;
                swRoot.SetParent(hipsVis, false);
                swRoot.localPosition = new Vector3(-0.195f * widthMul, 0.01f, 0.02f);
                swRoot.localRotation = Quaternion.Euler(28f, 0f, 10f);
                AddPart("Scabbard", swRoot, GetMesh("TaperedLimb"), mLeather,
                    new Vector3(0f, 0.04f, 0f), Quaternion.Euler(180f, 0f, 0f),
                    new Vector3(0.055f, 0.62f, 0.030f));
                AddPart("ScabbardTip", swRoot, GetMesh("SmoothCylinder"), mGold,
                    new Vector3(0f, -0.56f, 0f), Quaternion.identity,
                    new Vector3(0.042f, 0.06f, 0.028f));
                AddPart("SwordGuard", swRoot, GetMesh("SmoothSphere"), mGold,
                    new Vector3(0f, 0.06f, 0f), Quaternion.identity,
                    new Vector3(0.036f, 0.026f, 0.18f));
                AddPart("SwordGrip", swRoot, GetMesh("SmoothCylinder"), mBelt,
                    new Vector3(0f, 0.145f, 0f), Quaternion.identity,
                    new Vector3(0.030f, 0.15f, 0.030f));
                AddPart("SwordPommel", swRoot, GetMesh("SmoothSphere"), mGold,
                    new Vector3(0f, 0.23f, 0f), Quaternion.identity,
                    new Vector3(0.042f, 0.042f, 0.042f));
            }

            if (cfg.hasBeltAxe && mSteel != null)
            {
                // Kapak penebang kayu tergantung rapi di kait sabuk kanan
                Transform axeRoot = new GameObject("BeltAxe").transform;
                axeRoot.SetParent(hipsVis, false);
                axeRoot.localPosition = new Vector3(0.188f * widthMul, 0.03f, -0.01f);
                axeRoot.localRotation = Quaternion.Euler(-16f, 0f, -8f);
                AddPart("AxeHandle", axeRoot, GetMesh("SmoothCylinder"), mWood,
                    new Vector3(0f, -0.18f, 0f), Quaternion.identity,
                    new Vector3(0.030f, 0.44f, 0.038f));
                AddPart("AxeHead", axeRoot, GetMesh("SmoothSphere"), mSteel,
                    new Vector3(0f, 0.01f, 0.055f), Quaternion.identity,
                    new Vector3(0.032f, 0.135f, 0.145f));
                AddPart("AxeLoop", axeRoot, GetMesh("SmoothCylinder"), mBelt,
                    new Vector3(-0.01f, 0.01f, 0f), Quaternion.Euler(0f, 0f, 90f),
                    new Vector3(0.058f, 0.038f, 0.058f));
            }

            if (cfg.hasApron && mApron != null)
            {
                float apronZ = (cfg.hasRobeSkirt ? 0.042f : 0.014f) * widthMul;
                float apronDepth = (cfg.hasRobeSkirt ? 0.31f : 0.28f) * widthMul;
                float apronPitch = cfg.hasRobeSkirt ? -7f : 2f;
                AddPart("ApronLower", hipsVis, GetMesh("CurvedApron"), mApron,
                    new Vector3(0f, -0.14f, apronZ), Quaternion.Euler(apronPitch, 0f, 0f),
                    new Vector3((cfg.hasRobeSkirt ? 0.36f : 0.32f) * widthMul, 0.34f, apronDepth));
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
            AddPart("Collar", chestVis, GetMesh("SmoothCylinder"), cfg.isVillageLeader ? mGold : mShirt,
                new Vector3(0f, chestH * 0.92f, 0f), Quaternion.identity,
                new Vector3(0.162f, cfg.isVillageLeader ? 0.064f : 0.052f, 0.156f));

            if (cfg.isVillageLeader)
            {
                // Beskap / Jubah Kebesaran Berkerah Emas + Kancing Emas + Mantel Bahu & Jubah Punggung Merah Tua Berlis Emas
                AddPart("LeaderCollarInner", chestVis, GetMesh("SmoothCylinder"), mShirt,
                    new Vector3(0f, chestH * 0.94f, 0f), Quaternion.identity,
                    new Vector3(0.145f, 0.068f, 0.140f));

                // Lis vertikal emas di dada & 4 kancing upacara emas mengkilap
                AddPart("LeaderLapelL", chestVis, GetMesh("SmoothCube"), mGold,
                    new Vector3(-0.048f, chestH * 0.48f, 0.122f * widthMul), Quaternion.identity,
                    new Vector3(0.018f, chestH * 0.96f, 0.022f));
                AddPart("LeaderLapelR", chestVis, GetMesh("SmoothCube"), mGold,
                    new Vector3( 0.048f, chestH * 0.48f, 0.122f * widthMul), Quaternion.identity,
                    new Vector3(0.018f, chestH * 0.96f, 0.022f));
                for (int b = 0; b < 4; b++)
                {
                    float by = chestH * (0.20f + b * 0.20f);
                    AddPart("GoldButton_" + b, chestVis, GetMesh("SmoothSphere"), mGold,
                        new Vector3(0f, by, 0.130f * widthMul), Quaternion.identity,
                        new Vector3(0.022f, 0.022f, 0.016f));
                }

                // Bantalan bahu mantel (Royal Mantle Pauldrons) melingkari kedua bahu dengan tepi emas
                for (int s = -1; s <= 1; s += 2)
                {
                    AddPart(s < 0 ? "MantleShoulder_L" : "MantleShoulder_R", chestVis, GetMesh("SmoothSphere"), mMantle,
                        new Vector3(s * shSpan * 0.48f, chestH * 0.80f, -0.012f), Quaternion.Euler(0f, 0f, -s * 14f),
                        new Vector3(0.175f, 0.115f, 0.215f));
                    AddPart(s < 0 ? "MantleEpaulet_L" : "MantleEpaulet_R", chestVis, GetMesh("SmoothSphere"), mGold,
                        new Vector3(s * shSpan * 0.50f, chestH * 0.84f, -0.008f), Quaternion.Euler(0f, 0f, -s * 14f),
                        new Vector3(0.168f, 0.042f, 0.178f));
                }

                // Rantai emas ganda & Medali Zamrud Agung Eldara di dada atas
                AddPart("RoyalChainUpper", chestVis, GetMesh("SmoothCylinder"), mGold,
                    new Vector3(0f, chestH * 0.78f, 0.120f * widthMul), Quaternion.Euler(0f, 0f, 90f),
                    new Vector3(0.020f, shSpan * 0.62f, 0.020f));
                AddPart("MedallionFrame", chestVis, GetMesh("SmoothCylinder"), mGold,
                    new Vector3(0f, chestH * 0.76f, 0.132f * widthMul), Quaternion.Euler(90f, 0f, 0f),
                    new Vector3(0.082f, 0.024f, 0.082f));
                if (mEmerald != null)
                {
                    AddPart("MedallionEmerald", chestVis, GetMesh("SmoothSphere"), mEmerald,
                        new Vector3(0f, chestH * 0.76f, 0.144f * widthMul), Quaternion.identity,
                        new Vector3(0.052f, 0.052f, 0.024f));
                }

                // Jubah / Mantel belakang merah kebesaran melengkung berlipit + lis emas bawah
                AddPart("LeaderCapeCloth", chestVis, GetMesh("LeaderCape"), mMantle,
                    new Vector3(0f, chestH * 0.82f, -0.095f * widthMul), Quaternion.identity,
                    new Vector3(widthMul, 1.0f, 1.0f));
                AddPart("LeaderCapeGoldTrim", chestVis, GetMesh("LeaderCapeTrim"), mGold,
                    new Vector3(0f, chestH * 0.82f, -0.095f * widthMul), Quaternion.identity,
                    new Vector3(widthMul, 1.0f, 1.0f));
            }

            if (cfg.hasArmorPlate && !cfg.isVillageLeader && mSteel != null)
            {
                // Pelindung dada baja anatomis halus + pelindung bahu melengkung + lencana emas penjaga desa
                AddPart("GuardCuirass", chestVis, GetMesh("ArmorCuirass"), mSteel,
                    new Vector3(0f, chestH * 0.02f, 0f), Quaternion.identity,
                    new Vector3(shSpan * 1.07f, chestH * 1.15f, 0.268f * widthMul));
                if (mSteelDark != null)
                {
                    AddPart("GuardGorget", chestVis, GetMesh("SmoothCylinder"), mSteelDark,
                        new Vector3(0f, chestH * 0.90f, 0f), Quaternion.identity,
                        new Vector3(0.184f, 0.056f, 0.178f));
                }
                AddPart("GuardChestCrest", chestVis, GetMesh("SmoothSphere"), mGold,
                    new Vector3(0f, chestH * 0.56f, 0.142f * widthMul), Quaternion.identity,
                    new Vector3(0.068f, 0.082f, 0.022f));
                for (int s = -1; s <= 1; s += 2)
                {
                    AddPart(s < 0 ? "GuardPauldron_L" : "GuardPauldron_R", chestVis, GetMesh("SmoothSphere"), mSteel,
                        new Vector3(s * shSpan * 0.50f, chestH * 0.78f, 0f), Quaternion.Euler(0f, 0f, -s * 16f),
                        new Vector3(0.170f, 0.110f, 0.195f));
                    AddPart(s < 0 ? "GuardPauldronRim_L" : "GuardPauldronRim_R", chestVis, GetMesh("SmoothSphere"), mGold,
                        new Vector3(s * shSpan * 0.52f, chestH * 0.74f, 0f), Quaternion.Euler(0f, 0f, -s * 16f),
                        new Vector3(0.168f, 0.032f, 0.182f));
                }
            }

            if (cfg.hasShoulderCape && !cfg.isVillageLeader && mMantle != null)
            {
                // Mantel bahu berlipit organik (menggunakan mesh lapis ganda bebas NaN normal)
                float cLen = cfg.capeLengthScale > 0.05f ? cfg.capeLengthScale : 0.78f;
                AddPart("ProfessionCape", chestVis, GetMesh("LeaderCape"), mMantle,
                    new Vector3(0f, chestH * 0.80f, -0.092f * widthMul), Quaternion.identity,
                    new Vector3(widthMul * 0.94f, cLen, 0.94f));
                for (int s = -1; s <= 1; s += 2)
                {
                    AddPart(s < 0 ? "CapeClasp_L" : "CapeClasp_R", chestVis, GetMesh("SmoothSphere"), mGold,
                        new Vector3(s * shSpan * 0.24f, chestH * 0.78f, 0.118f * widthMul), Quaternion.identity,
                        new Vector3(0.032f, 0.032f, 0.020f));
                }
            }

            if (cfg.hasQuiver)
            {
                // Tabung kulit anak panah bersayap bulu di punggung Pemburu Rimba
                Transform qRoot = new GameObject("HunterQuiver").transform;
                qRoot.SetParent(chestVis, false);
                qRoot.localPosition = new Vector3(-0.04f, chestH * 0.44f, -0.148f * widthMul);
                qRoot.localRotation = Quaternion.Euler(6f, 0f, -24f);
                AddPart("QuiverTube", qRoot, GetMesh("SmoothCylinder"), mLeather,
                    Vector3.zero, Quaternion.identity, new Vector3(0.095f, 0.44f, 0.095f));
                AddPart("QuiverRim", qRoot, GetMesh("SmoothCylinder"), mGold,
                    new Vector3(0f, 0.21f, 0f), Quaternion.identity, new Vector3(0.104f, 0.028f, 0.104f));
                for (int a = 0; a < 4; a++)
                {
                    float ox = (a - 1.5f) * 0.017f;
                    float oz = ((a % 2) * 2 - 1) * 0.014f;
                    AddPart("ArrowShaft_" + a, qRoot, GetMesh("SmoothCylinder"), mWood,
                        new Vector3(ox, 0.27f, oz), Quaternion.identity, new Vector3(0.010f, 0.15f, 0.010f));
                    AddPart("ArrowFletch_" + a, qRoot, GetMesh("SmoothSphere"), mWhite,
                        new Vector3(ox, 0.335f, oz), Quaternion.identity, new Vector3(0.026f, 0.045f, 0.014f));
                }
            }

            if (cfg.hasSatchel)
            {
                // Tali selempang kulit diagonal melintasi dada menuju tas pinggang
                AddPart("SatchelStrap", chestVis, GetMesh("SmoothCylinder"), mBelt,
                    new Vector3(0f, chestH * 0.46f, 0.122f * widthMul), Quaternion.Euler(0f, 0f, 34f),
                    new Vector3(0.034f, chestH * 1.32f, 0.018f));
            }

            if (mVest != null && !cfg.isVillageLeader && !cfg.hasArmorPlate)
            {
                // Rompi anatomis melengkung organik berkerah-V (memeluk dada halus, 100% tidak kotak!)
                AddPart("TailoredVest", chestVis, GetMesh("TailoredVest"), mVest,
                    new Vector3(0f, chestH * 0.03f, 0f), Quaternion.identity,
                    new Vector3(shSpan * 1.07f, chestH * 1.15f, 0.264f * widthMul));
                // Kancing / pengikat rompi kuningan di dada bawah
                AddPart("VestClasp", chestVis, GetMesh("SmoothSphere"), mBrass,
                    new Vector3(0f, chestH * 0.30f, 0.132f * widthMul), Quaternion.identity,
                    new Vector3(0.026f, 0.026f, 0.018f));
            }

            if (cfg.hasApron && mApron != null)
            {
                AddPart("ApronBib", chestVis, GetMesh("CurvedApron"), mApron,
                    new Vector3(0f, chestH * 0.44f, 0.012f * widthMul), Quaternion.identity,
                    new Vector3(0.31f * widthMul, chestH * 0.88f, 0.26f * widthMul));
            }

            if (cfg.hasScarf && mScarf != null)
            {
                AddPart("ScarfSash", chestVis, GetMesh("SmoothCylinder"), mScarf,
                    new Vector3(0f, chestH * 0.48f, 0.126f * widthMul), Quaternion.Euler(0f, 0f, -34f),
                    new Vector3(0.068f, chestH * 1.24f, 0.024f));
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

                // Mata realistis seragam untuk SELURUH warga desa: sklera putih, kelopak atas halus, iris berwarna hangat, pupil gelap, & kilau cahaya
                AddPart(s < 0 ? "EyeSclera_L" : "EyeSclera_R", headVis, GetMesh("SmoothSphere"), mWhite,
                    new Vector3(s * 0.038f, headCenterY + 0.008f, 0.094f), Quaternion.identity,
                    new Vector3(0.028f, 0.020f, 0.012f));
                AddPart(s < 0 ? "EyeIris_L" : "EyeIris_R", headVis, GetMesh("SmoothSphere"), mIris,
                    new Vector3(s * 0.038f, headCenterY + 0.008f, 0.098f), Quaternion.identity,
                    new Vector3(0.019f, 0.019f, 0.010f));
                AddPart(s < 0 ? "EyePupil_L" : "EyePupil_R", headVis, GetMesh("SmoothSphere"), mDark,
                    new Vector3(s * 0.038f, headCenterY + 0.008f, 0.101f), Quaternion.identity,
                    new Vector3(0.011f, 0.012f, 0.008f));
                AddPart(s < 0 ? "EyeGlint_L" : "EyeGlint_R", headVis, GetMesh("SmoothSphere"), mWhite,
                    new Vector3(s * 0.034f + 0.004f, headCenterY + 0.013f, 0.105f), Quaternion.identity,
                    new Vector3(0.006f, 0.006f, 0.005f));
                AddPart(s < 0 ? "EyeLid_L" : "EyeLid_R", headVis, GetMesh("SmoothSphere"), mLid,
                    new Vector3(s * 0.038f, headCenterY + 0.017f, 0.097f), Quaternion.Euler(0f, 0f, -s * 4f),
                    new Vector3(0.031f, 0.006f, 0.012f));

                // Alis melengkung organik ekspresif (tidak kotak!)
                AddPart(s < 0 ? "Brow_L" : "Brow_R", headVis, GetMesh("SmoothSphere"), mHair,
                    new Vector3(s * 0.039f, headCenterY + 0.031f, 0.097f), Quaternion.Euler(0f, 0f, s * 6f),
                    new Vector3(0.039f, 0.010f, 0.013f));
            }

            // Hidung manusia membulat alami & bibir ramah
            AddPart("NoseBridge", headVis, GetMesh("SmoothSphere"), mSkin,
                new Vector3(0f, headCenterY - 0.006f, 0.103f), Quaternion.identity,
                new Vector3(0.020f, 0.034f, 0.024f));
            AddPart("Nose", headVis, GetMesh("SmoothSphere"), mSkin,
                new Vector3(0f, headCenterY - 0.020f, 0.109f), Quaternion.identity,
                new Vector3(0.028f, 0.024f, 0.028f));
            AddPart("Mouth", headVis, GetMesh("SmoothSphere"), mLips,
                new Vector3(0f, headCenterY - 0.052f, 0.096f), Quaternion.identity,
                new Vector3(0.040f, 0.011f, 0.014f));

            // Kumis & janggut organik (tidak kotak!)
            if (cfg.hasMustache)
            {
                AddPart("Mustache_L", headVis, GetMesh("SmoothSphere"), mHair,
                    new Vector3(-0.020f, headCenterY - 0.038f, 0.103f), Quaternion.Euler(0f, 8f, 14f),
                    new Vector3(0.042f, 0.017f, 0.020f));
                AddPart("Mustache_R", headVis, GetMesh("SmoothSphere"), mHair,
                    new Vector3( 0.020f, headCenterY - 0.038f, 0.103f), Quaternion.Euler(0f, -8f, -14f),
                    new Vector3(0.042f, 0.017f, 0.020f));
            }
            if (cfg.hasBeard || cfg.hasLongBeard)
            {
                if (cfg.hasLongBeard)
                {
                    // Janggut panjang anggun meruncing untuk Dukun / Tetua Mistis
                    AddPart("WizardBeardJaw", headVis, GetMesh("SmoothSphere"), mHair,
                        new Vector3(0f, headCenterY - 0.072f, 0.056f), Quaternion.identity,
                        new Vector3(0.145f, 0.100f, 0.115f));
                    AddPart("WizardBeardFlow", headVis, GetMesh("TaperedLimb"), mHair,
                        new Vector3(0f, headCenterY - 0.070f, 0.082f), Quaternion.Euler(174f, 0f, 0f),
                        new Vector3(0.118f, 0.255f, 0.084f));
                }
                else if (cfg.isVillageLeader)
                {
                    // Janggut pemimpin desa berlapis & terawat (rahang + dagu meruncing anggun)
                    AddPart("LeaderBeardJaw", headVis, GetMesh("SmoothSphere"), mHair,
                        new Vector3(0f, headCenterY - 0.070f, 0.052f), Quaternion.identity,
                        new Vector3(0.148f, 0.095f, 0.118f));
                    AddPart("LeaderBeardTip", headVis, GetMesh("TaperedLimb"), mHair,
                        new Vector3(0f, headCenterY - 0.068f, 0.072f), Quaternion.Euler(172f, 0f, 0f),
                        new Vector3(0.115f, 0.125f, 0.088f));
                    AddPart("LeaderSideburn_L", headVis, GetMesh("SmoothSphere"), mHair,
                        new Vector3(-0.082f, headCenterY - 0.032f, 0.025f), Quaternion.identity,
                        new Vector3(0.042f, 0.082f, 0.065f));
                    AddPart("LeaderSideburn_R", headVis, GetMesh("SmoothSphere"), mHair,
                        new Vector3( 0.082f, headCenterY - 0.032f, 0.025f), Quaternion.identity,
                        new Vector3(0.042f, 0.082f, 0.065f));
                }
                else
                {
                    AddPart("Beard", headVis, GetMesh("SmoothSphere"), mHair,
                        new Vector3(0f, headCenterY - 0.078f, 0.055f), Quaternion.identity,
                        new Vector3(0.115f, 0.105f, 0.095f));
                }
            }

            // Rambut (dirapikan masuk saat memakai tudung/helm tertutup agar tidak pernah tembus keluar!)
            bool tuckedUnderHood = cfg.hatStyle == HatStyle.HunterHood
                                || cfg.hatStyle == HatStyle.GuardHelmet
                                || cfg.hatStyle == HatStyle.MinerHelmet
                                || cfg.hatStyle == HatStyle.HerbalistKerchief
                                || cfg.hatStyle == HatStyle.CourierCap;
            float hairScale = tuckedUnderHood ? 0.89f : 1.0f;
            AddPart("HairCrown", headVis, GetMesh("HairCap"), mHair,
                new Vector3(0f, headCenterY + (tuckedUnderHood ? 0.002f : 0.010f), -0.004f), Quaternion.identity,
                new Vector3(0.214f, 0.232f, 0.222f) * hairScale);
            if (cfg.hatStyle != HatStyle.HunterHood)
            {
                AddPart("HairBack", headVis, GetMesh("SmoothSphere"), mHair,
                    new Vector3(0f, headCenterY - 0.025f, -0.038f), Quaternion.identity,
                    new Vector3(0.185f, 0.175f, 0.165f) * hairScale);
            }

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
            BuildHeadwear(headVis, headCenterY, cfg, mHat, mHatBnd, mGold, mEmerald, mSteel, mWhite);

            // ── F. LENGAN KIRI & KANAN (B-upperArm, B-forearm, B-hand) ──
            Material mArmOuter = (cfg.isVillageLeader && mVest != null) ? mVest : mShirt;
            Material mForearm = cfg.rolledSleeves ? mSkin : mArmOuter;
            Material mArmCuff = (cfg.isVillageLeader || cfg.hasArmorPlate) ? mGold : mBelt;
            BuildArm(bUpArmL, bForeL, bHandL, mArmOuter, mForearm, mSkin, mArmCuff, cfg.rolledSleeves, widthMul, -1f, cfg.isVillageLeader || cfg.hasArmorPlate);
            BuildArm(bUpArmR, bForeR, bHandR, mArmOuter, mForearm, mSkin, mArmCuff, cfg.rolledSleeves, widthMul,  1f, cfg.isVillageLeader || cfg.hasArmorPlate);

            // ── G. KAKI & SEPATU BOT KIRI & KANAN (B-thigh, B-shin, B-foot) ──
            BuildLeg(bThighL, bShinL, bFootL, bToeL, upright, mPants, mBoot, cfg.isVillageLeader ? mGold : mBelt, widthMul);
            BuildLeg(bThighR, bShinR, bFootR, bToeR, upright, mPants, mBoot, cfg.isVillageLeader ? mGold : mBelt, widthMul);

            // ── H. TONGKAT KEBESARAN PEMIMPIN DESA / TONGKAT MISTIS DUKUN ──
            if (cfg.isVillageLeader)
            {
                BuildLeaderCeremonialStaff(root.transform, mBelt, mGold, mMantle, mEmerald);
            }
            else if (cfg.hasWizardStaff)
            {
                BuildWizardMysticStaff(root.transform, mWood, mGold, mArcane);
            }
        }

        private static void BuildWizardMysticStaff(
            Transform characterRoot, Material mWood, Material mGold, Material mCrystal)
        {
            Transform oldStaff = characterRoot.Find("Wizard_MysticStaff");
            if (oldStaff != null) Object.DestroyImmediate(oldStaff.gameObject);

            var staffRoot = new GameObject("Wizard_MysticStaff");
            staffRoot.transform.SetParent(characterRoot, false);
            staffRoot.transform.localPosition = new Vector3(0.30f, 0f, 0.14f);
            staffRoot.transform.localRotation = Quaternion.identity;

            AddPart("StaffTipBot", staffRoot.transform, GetMesh("SmoothCylinder"), mGold,
                new Vector3(0f, 0.05f, 0f), Quaternion.identity, new Vector3(0.032f, 0.10f, 0.032f));
            AddPart("StaffShaft", staffRoot.transform, GetMesh("LeaderStaffShaft"), mWood,
                Vector3.zero, Quaternion.identity, new Vector3(0.95f, 0.96f, 0.95f));
            AddPart("StaffRing", staffRoot.transform, GetMesh("SmoothSphere"), mGold,
                new Vector3(0f, 1.58f, 0f), Quaternion.identity, new Vector3(0.080f, 0.048f, 0.080f));
            AddPart("StaffProngs", staffRoot.transform, GetMesh("LeaderStaffCrown"), mGold,
                new Vector3(0f, 1.59f, 0f), Quaternion.identity, new Vector3(0.95f, 0.95f, 0.95f));
            if (mCrystal != null)
            {
                AddPart("ArcaneCrystal", staffRoot.transform, GetMesh("SmoothSphere"), mCrystal,
                    new Vector3(0f, 1.72f, 0f), Quaternion.identity, new Vector3(0.088f, 0.125f, 0.088f));
            }
        }

        private static void BuildLeaderCeremonialStaff(
            Transform characterRoot, Material mWood, Material mGold, Material mTassel, Material mEmerald)
        {
            Transform oldStaff = characterRoot.Find("Leader_CeremonialStaff");
            if (oldStaff != null) Object.DestroyImmediate(oldStaff.gameObject);

            var staffRoot = new GameObject("Leader_CeremonialStaff");
            staffRoot.transform.SetParent(characterRoot, false);
            staffRoot.transform.localPosition = new Vector3(0.32f, 0f, 0.16f);
            staffRoot.transform.localRotation = Quaternion.identity;

            // Batang kayu ulin berukir halus + ujung bawah tembaga/emas menapak tanah (Y = 0 .. 1.66m)
            AddPart("StaffFerrule", staffRoot.transform, GetMesh("SmoothCylinder"), mGold,
                new Vector3(0f, 0.055f, 0f), Quaternion.identity, new Vector3(0.036f, 0.11f, 0.036f));
            AddPart("StaffShaft", staffRoot.transform, GetMesh("LeaderStaffShaft"), mWood,
                Vector3.zero, Quaternion.identity, Vector3.one);
            // Cincin pegangan emas di tinggi tangan (Y = 0.90m)
            AddPart("StaffGripTop", staffRoot.transform, GetMesh("SmoothCylinder"), mGold,
                new Vector3(0f, 1.02f, 0f), Quaternion.identity, new Vector3(0.048f, 0.028f, 0.048f));
            AddPart("StaffGripBot", staffRoot.transform, GetMesh("SmoothCylinder"), mGold,
                new Vector3(0f, 0.80f, 0f), Quaternion.identity, new Vector3(0.048f, 0.028f, 0.048f));

            // Mahkota kepala tongkat emas melengkung (4 cakar emas memeluk Permata Zamrud Eldara yang berpendar)
            AddPart("StaffCollar", staffRoot.transform, GetMesh("SmoothSphere"), mGold,
                new Vector3(0f, 1.66f, 0f), Quaternion.identity, new Vector3(0.088f, 0.052f, 0.088f));
            AddPart("StaffCrown", staffRoot.transform, GetMesh("LeaderStaffCrown"), mGold,
                new Vector3(0f, 1.67f, 0f), Quaternion.identity, Vector3.one);
            if (mEmerald != null)
            {
                AddPart("StaffEmeraldOrb", staffRoot.transform, GetMesh("SmoothSphere"), mEmerald,
                    new Vector3(0f, 1.80f, 0f), Quaternion.identity, new Vector3(0.095f, 0.115f, 0.095f));
            }
            // Rumbai sutra merah kebesaran menggantung anggun di bawah kepala tongkat
            AddPart("StaffTasselCord", staffRoot.transform, GetMesh("SmoothCylinder"), mGold,
                new Vector3(0f, 1.61f, 0f), Quaternion.identity, new Vector3(0.054f, 0.024f, 0.054f));
            AddPart("StaffTassel", staffRoot.transform, GetMesh("TaperedLimb"), mTassel,
                new Vector3(0.038f, 1.61f, 0.015f), Quaternion.Euler(175f, 0f, -12f),
                new Vector3(0.046f, 0.22f, 0.046f));
        }

        private static void BuildHeadwear(
            Transform headVis, float headCenterY, OutfitConfig cfg,
            Material mHat, Material mHatBnd, Material mBrass, Material mEmerald,
            Material mSteel, Material mWhite)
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

                case HatStyle.VillageLeaderCrown:
                {
                    // Kuluk / Kopiah Kebesaran Pemimpin Desa berbahan beludru merah tua & lis emas berukir + permata zamrud
                    AddPart("LeaderKuluk", headVis, GetMesh("LeaderKuluk"), mHat,
                        new Vector3(0f, headCenterY + 0.036f, -0.002f), Quaternion.Euler(-3f, 0f, 0f),
                        Vector3.one);
                    // Mahkota Diadem Emas berlekuk anggun membingkai dahi dengan puncak tengah
                    AddPart("LeaderCrownDiadem", headVis, GetMesh("LeaderCrownBand"), mBrass,
                        new Vector3(0f, headCenterY + 0.042f, 0.002f), Quaternion.Euler(-3f, 0f, 0f),
                        Vector3.one);
                    // Cincin lis emas di puncak kuluk
                    AddPart("KulukTopRing", headVis, GetMesh("SmoothCylinder"), mBrass,
                        new Vector3(0f, headCenterY + 0.175f, -0.008f), Quaternion.Euler(-3f, 0f, 0f),
                        new Vector3(0.184f, 0.016f, 0.194f));
                    // Permata Zamrud Agung di dahi mahkota
                    if (mEmerald != null)
                    {
                        AddPart("CrownJewelBezel", headVis, GetMesh("SmoothSphere"), mBrass,
                            new Vector3(0f, headCenterY + 0.098f, 0.118f), Quaternion.identity,
                            new Vector3(0.044f, 0.056f, 0.024f));
                        AddPart("CrownEmerald", headVis, GetMesh("SmoothSphere"), mEmerald,
                            new Vector3(0f, headCenterY + 0.098f, 0.126f), Quaternion.identity,
                            new Vector3(0.030f, 0.042f, 0.018f));
                    }
                    break;
                }

                case HatStyle.GuardHelmet:
                {
                    // Helm ksatria baja halus terbuka di wajah (wajah realistis tetap tampak jelas!) + jambul merah tua
                    Material mHelm = mSteel != null ? mSteel : mHat;
                    AddPart("GuardHelmetShell", headVis, GetMesh("GuardHelmet"), mHelm,
                        new Vector3(0f, headCenterY + 0.020f, -0.004f), Quaternion.Euler(-4f, 0f, 0f),
                        Vector3.one);
                    // Lis kuningan di tepi dahi & pelindung hidung halus
                    AddPart("GuardHelmetRim", headVis, GetMesh("SmoothCylinder"), mBrass,
                        new Vector3(0f, headCenterY + 0.044f, 0.002f), Quaternion.Euler(-4f, 0f, 0f),
                        new Vector3(0.236f, 0.018f, 0.244f));
                    AddPart("GuardCrestMount", headVis, GetMesh("SmoothSphere"), mBrass,
                        new Vector3(0f, headCenterY + 0.142f, -0.008f), Quaternion.identity,
                        new Vector3(0.036f, 0.034f, 0.165f));
                    // Jambul kain merah menyapu ke belakang secara organik
                    AddPart("GuardCrestPlume", headVis, GetMesh("SmoothSphere"), mHatBnd,
                        new Vector3(0f, headCenterY + 0.166f, -0.030f), Quaternion.Euler(-14f, 0f, 0f),
                        new Vector3(0.030f, 0.054f, 0.185f));
                    break;
                }

                case HatStyle.MerchantBeret:
                {
                    // Baret beludru bangsawan / pedagang miring anggun + bros emas & bulu melengkung organik
                    AddPart("MerchantBeret", headVis, GetMesh("MerchantBeret"), mHat,
                        new Vector3(0.008f, headCenterY + 0.056f, -0.004f), Quaternion.Euler(-6f, 0f, -10f),
                        Vector3.one);
                    AddPart("BeretBand", headVis, GetMesh("SmoothCylinder"), mHatBnd,
                        new Vector3(0f, headCenterY + 0.054f, 0.002f), Quaternion.Euler(-6f, 0f, -6f),
                        new Vector3(0.218f, 0.028f, 0.226f));
                    AddPart("BeretBrooch", headVis, GetMesh("SmoothSphere"), mBrass,
                        new Vector3(0.104f, headCenterY + 0.072f, 0.046f), Quaternion.identity,
                        new Vector3(0.036f, 0.040f, 0.020f));
                    AddPart("BeretFeather", headVis, GetMesh("FeatherPlume"), mWhite != null ? mWhite : mHatBnd,
                        new Vector3(0.112f, headCenterY + 0.078f, 0.038f), Quaternion.Euler(-18f, 24f, -26f),
                        Vector3.one);
                    break;
                }

                case HatStyle.WizardHat:
                {
                    // Topi mistis lebar melengkung organik dengan pita emas (100% bukan kerucut kaku!)
                    AddPart("WizardHatBody", headVis, GetMesh("WizardHat"), mHat,
                        new Vector3(0f, headCenterY + 0.068f, -0.006f), Quaternion.Euler(-6f, 0f, 0f),
                        Vector3.one);
                    AddPart("WizardHatBand", headVis, GetMesh("SmoothCylinder"), mHatBnd,
                        new Vector3(0f, headCenterY + 0.092f, -0.008f), Quaternion.Euler(-6f, 0f, 0f),
                        new Vector3(0.236f, 0.032f, 0.244f));
                    AddPart("WizardHatBuckle", headVis, GetMesh("SmoothSphere"), mBrass,
                        new Vector3(0f, headCenterY + 0.096f, 0.114f), Quaternion.identity,
                        new Vector3(0.042f, 0.042f, 0.022f));
                    break;
                }

                case HatStyle.HunterHood:
                {
                    // Tudung pemburu rimba organik memeluk kepala & bahu atas
                    AddPart("HunterHoodCowl", headVis, GetMesh("HunterHood"), mHat,
                        new Vector3(0f, headCenterY + 0.004f, -0.008f), Quaternion.identity,
                        Vector3.one);
                    AddPart("HunterHoodTrim", headVis, GetMesh("SmoothCylinder"), mHatBnd,
                        new Vector3(0f, headCenterY - 0.095f, -0.004f), Quaternion.identity,
                        new Vector3(0.228f, 0.032f, 0.228f));
                    break;
                }

                case HatStyle.HerbalistKerchief:
                {
                    // Kerudung / ikat kepala kain tenun lembut nenek peracik jamu + pin daun herbal
                    AddPart("HerbalistKerchief", headVis, GetMesh("HerbalistKerchief"), mHat,
                        new Vector3(0f, headCenterY + 0.018f, -0.008f), Quaternion.Euler(-6f, 0f, 0f),
                        Vector3.one);
                    AddPart("KerchiefPin", headVis, GetMesh("SmoothSphere"), mHatBnd,
                        new Vector3(-0.092f, headCenterY + 0.056f, 0.044f), Quaternion.identity,
                        new Vector3(0.042f, 0.032f, 0.022f));
                    break;
                }

                case HatStyle.CourierCap:
                {
                    // Topi kurir kulit & kain ramping dengan visor depan melengkung
                    AddPart("CourierCapCrown", headVis, GetMesh("CourierCap"), mHat,
                        new Vector3(0f, headCenterY + 0.038f, -0.002f), Quaternion.Euler(-4f, 0f, 0f),
                        Vector3.one);
                    AddPart("CourierCapVisor", headVis, GetMesh("SmoothSphere"), mHatBnd,
                        new Vector3(0f, headCenterY + 0.048f, 0.095f), Quaternion.Euler(14f, 0f, 0f),
                        new Vector3(0.185f, 0.020f, 0.135f));
                    break;
                }
            }
        }

        private static void BuildArm(
            Transform bUp, Transform bFore, Transform bHand,
            Material mShirt, Material mForearm, Material mSkin, Material mCuff,
            bool rolledSleeves, float widthMul, float sideSign, bool hasRoyalWristCuff = false)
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

            // Manset emas elegan di pergelangan lengan baju Pemimpin Desa
            if (hasRoyalWristCuff)
            {
                Vector3 fDir = (pHand - pFore).normalized;
                AddLimbSegment("RoyalWristCuff", bFore, pHand - fDir * 0.055f, pHand - fDir * 0.006f, armR * 0.82f, armR * 0.78f, mCuff);
            }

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
            "TorsoChest", "TunicHem", "CapingHat", "MinerHelmet", "HairCap", "BootMesh",
            "LeaderKuluk", "LeaderCrownBand", "LeaderRobeSkirt", "LeaderCape", "LeaderCapeTrim",
            "LeaderStaffShaft", "LeaderStaffCrown",
            "GuardHelmet", "MerchantBeret", "FeatherPlume", "WizardHat",
            "HunterHood", "HerbalistKerchief", "CourierCap", "ArmorCuirass",
            "TailoredVest", "CurvedApron"
        };

        private const string MeshVersionPrefKey = "Eldara_VillagerMeshes_V2_SculptedVestHood";

        public static void ForceRefreshUpdatedMeshes()
        {
            EnsureFolder("Assets/_Project/Art/Characters");
            EnsureFolder(MeshAssetDir);
            string[] updatedKeys = { "HunterHood", "TailoredVest", "CurvedApron" };
            for (int i = 0; i < updatedKeys.Length; i++)
            {
                string key = updatedKeys[i];
                string path = MeshAssetDir + "/VMesh_" + key + ".asset";
                Mesh rebuilt = CreateMeshByKey(key);
                Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(rebuilt, existing);
                    existing.name = "VMesh_" + key;
                    EditorUtility.SetDirty(existing);
                    Object.DestroyImmediate(rebuilt);
                    if (cachedMeshes != null) cachedMeshes[key] = existing;
                }
                else
                {
                    AssetDatabase.CreateAsset(rebuilt, path);
                    if (cachedMeshes != null) cachedMeshes[key] = rebuilt;
                }
            }
            AssetDatabase.SaveAssets();
        }

        [InitializeOnLoadMethod]
        private static void RepairZeroNormalLeaderMeshesOnLoad()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying) return;
                bool repairedAny = false;
                if (!EditorPrefs.GetBool(MeshVersionPrefKey, false))
                {
                    ForceRefreshUpdatedMeshes();
                    EditorPrefs.SetBool(MeshVersionPrefKey, true);
                    repairedAny = true;
                }
                for (int i = 0; i < AllMeshKeys.Length; i++)
                {
                    string key = AllMeshKeys[i];
                    string path = MeshAssetDir + "/VMesh_" + key + ".asset";
                    Mesh loaded = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (loaded == null) continue;
                    if (!HasDegenerateNormals(loaded)) continue;

                    Mesh fixedMesh = CreateMeshByKey(key);
                    EditorUtility.CopySerialized(fixedMesh, loaded);
                    loaded.name = "VMesh_" + key;
                    EditorUtility.SetDirty(loaded);
                    Object.DestroyImmediate(fixedMesh);
                    if (cachedMeshes != null) cachedMeshes[key] = loaded;
                    repairedAny = true;
                }
                if (repairedAny)
                {
                    AssetDatabase.SaveAssets();
                    SceneView.RepaintAll();
                    Debug.Log("<color=#00FF88>[StylizedVillagerDresser] Normal mesh warga desa diperbaiki otomatis (bebas silau NaN Bloom).</color>");
                }
            };
        }

        private static bool HasDegenerateNormals(Mesh mesh)
        {
            if (mesh == null) return false;
            var norms = mesh.normals;
            if (norms == null || norms.Length == 0) return true;
            for (int i = 0; i < norms.Length; i++)
            {
                if (norms[i].sqrMagnitude < 0.25f || float.IsNaN(norms[i].x))
                    return true;
            }
            return false;
        }

        private static void EnsureSafeUnitNormals(Mesh mesh)
        {
            mesh.RecalculateNormals();
            var norms = mesh.normals;
            bool fixedAny = false;
            for (int i = 0; i < norms.Length; i++)
            {
                float sq = norms[i].sqrMagnitude;
                if (sq < 0.0001f || float.IsNaN(sq) || float.IsInfinity(sq))
                {
                    norms[i] = Vector3.up;
                    fixedAny = true;
                }
                else
                {
                    norms[i] = norms[i].normalized;
                }
            }
            if (fixedAny) mesh.SetNormals(norms);
        }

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
                if (cachedMeshes.TryGetValue(key, out existing) && existing != null && !HasDegenerateNormals(existing))
                    continue;

                string path = MeshAssetDir + "/VMesh_" + key + ".asset";
                Mesh loaded = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (loaded == null)
                {
                    loaded = CreateMeshByKey(key);
                    AssetDatabase.CreateAsset(loaded, path);
                    anyCreated = true;
                }
                else if (HasDegenerateNormals(loaded))
                {
                    Mesh rebuilt = CreateMeshByKey(key);
                    EditorUtility.CopySerialized(rebuilt, loaded);
                    loaded.name = "VMesh_" + key;
                    EditorUtility.SetDirty(loaded);
                    Object.DestroyImmediate(rebuilt);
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
                case "HairCap":          return BuildHairCapMesh("HairCap", 22);
                case "BootMesh":         return BuildBootMesh("BootMesh", 16);
                case "LeaderKuluk":      return BuildLeaderKulukMesh("LeaderKuluk", 32);
                case "LeaderCrownBand":  return BuildLeaderCrownBandMesh("LeaderCrownBand", 32);
                case "LeaderRobeSkirt":  return BuildLeaderRobeSkirtMesh("LeaderRobeSkirt", 32);
                case "LeaderCape":       return BuildLeaderCapeMesh("LeaderCape", trimOnly: false);
                case "LeaderCapeTrim":   return BuildLeaderCapeMesh("LeaderCapeTrim", trimOnly: true);
                case "LeaderStaffShaft": return BuildLeaderStaffShaftMesh("LeaderStaffShaft", 16);
                case "LeaderStaffCrown": return BuildLeaderStaffCrownMesh("LeaderStaffCrown");
                case "GuardHelmet":      return BuildGuardHelmetMesh("GuardHelmet", 28);
                case "MerchantBeret":    return BuildMerchantBeretMesh("MerchantBeret", 28);
                case "FeatherPlume":     return BuildFeatherPlumeMesh("FeatherPlume");
                case "WizardHat":        return BuildWizardHatMesh("WizardHat", 28);
                case "HunterHood":       return BuildHunterHoodMesh("HunterHood", 24);
                case "HerbalistKerchief":return BuildHerbalistKerchiefMesh("HerbalistKerchief", 24);
                case "CourierCap":       return BuildCourierCapMesh("CourierCap", 24);
                case "ArmorCuirass":     return BuildArmorCuirassMesh("ArmorCuirass", 24);
                case "TailoredVest":     return BuildTailoredVestMesh("TailoredVest", 26);
                case "CurvedApron":      return BuildCurvedApronMesh("CurvedApron", 16);
                default:                 return BuildSphereMesh(key, 16, 10);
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

        // ─────────────────────────────────────────────────────────────────────────
        //  MESH KHUSUS PEMIMPIN DESA (KULUK, MAHKOTA EMAS, JUBAH, MANTEL, & TONGKAT)
        // ─────────────────────────────────────────────────────────────────────────
        private static Mesh BuildLeaderKulukMesh(string name, int segs)
        {
            // Kuluk / Songkok kebesaran Nusantara berpinggiran gulung halus & puncak rata membulat
            Vector2[] prof =
            {
                new Vector2(0.095f,  0.000f),
                new Vector2(0.118f, -0.004f),
                new Vector2(0.122f,  0.018f),
                new Vector2(0.112f,  0.036f),
                new Vector2(0.108f,  0.085f),
                new Vector2(0.102f,  0.132f),
                new Vector2(0.092f,  0.148f),
                new Vector2(0.055f,  0.156f),
                new Vector2(0.002f,  0.158f)
            };
            return BuildLatheMesh(name, prof, segs, 1.06f);
        }

        private static Mesh BuildLeaderCrownBandMesh(string name, int segs)
        {
            // Mahkota diadem emas berlekuk anggun dengan puncak tinggi di dahi (+Z) & puncak samping simetris
            var verts = new List<Vector3>();
            var tris  = new List<int>();
            const float rIn  = 0.111f;
            const float rOut = 0.123f;

            for (int s = 0; s < segs; s++)
            {
                float a = (s / (float)segs) * Mathf.PI * 2f; // a = 0 di +Z (dahi depan!)
                float cosA = Mathf.Cos(a);
                float sinA = Mathf.Sin(a);

                // Puncak depan megah di dahi (+Z), puncak samping anggun, belakang rendah rapi
                float frontPeak = Mathf.Pow(Mathf.Max(0f, cosA), 5f) * 0.056f;
                float sidePeaks = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a * 3f)), 4f) * 0.022f * Mathf.Clamp01(cosA + 0.65f);
                float topY = 0.044f + frontPeak + sidePeaks;
                float botY = -0.002f;

                float zx = 1.05f;
                verts.Add(new Vector3(sinA * rOut, botY, cosA * rOut * zx)); // 0: outer bot
                verts.Add(new Vector3(sinA * rOut, topY, cosA * rOut * zx)); // 1: outer top
                verts.Add(new Vector3(sinA * rIn,  topY, cosA * rIn  * zx)); // 2: inner top
                verts.Add(new Vector3(sinA * rIn,  botY, cosA * rIn  * zx)); // 3: inner bot
            }

            for (int s = 0; s < segs; s++)
            {
                int sn = (s + 1) % segs;
                int b0 = s * 4;
                int b1 = sn * 4;
                // Luar
                tris.Add(b0 + 0); tris.Add(b1 + 0); tris.Add(b0 + 1);
                tris.Add(b1 + 0); tris.Add(b1 + 1); tris.Add(b0 + 1);
                // Atas
                tris.Add(b0 + 1); tris.Add(b1 + 1); tris.Add(b0 + 2);
                tris.Add(b1 + 1); tris.Add(b1 + 2); tris.Add(b0 + 2);
                // Dalam
                tris.Add(b0 + 2); tris.Add(b1 + 2); tris.Add(b0 + 3);
                tris.Add(b1 + 2); tris.Add(b1 + 3); tris.Add(b0 + 3);
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildLeaderRobeSkirtMesh(string name, int segs)
        {
            // Rok jubah kebesaran berlipit halus dari pinggang (y=0.05) hingga betis bawah (y=-0.50)
            // Sisi luar & sisi dalam memakai vertex terpisah agar RecalculateNormals() 100% valid (nol normal 0 / anti NaN Bloom!)
            var verts = new List<Vector3>();
            var tris  = new List<int>();
            const int rings = 8;

            // 1. Lapis luar jubah
            for (int r = 0; r <= rings; r++)
            {
                float fr = r / (float)rings; // 0 = bawah (-0.50), 1 = atas (+0.05)
                float y  = Mathf.Lerp(-0.50f, 0.05f, fr);
                float rx = Mathf.Lerp(0.238f, 0.168f, fr);
                float rz = Mathf.Lerp(0.184f, 0.126f, fr);
                float pleatAmp = (1f - fr) * 0.012f;

                for (int s = 0; s < segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    float pleat = Mathf.Sin(a * 10f) * pleatAmp;
                    verts.Add(new Vector3(Mathf.Sin(a) * (rx + pleat), y, Mathf.Cos(a) * (rz + pleat)));
                }
            }

            // 2. Lapis dalam jubah (terpisah 4mm di dalam agar normal mengarah masuk tanpa saling meniadakan!)
            int innerStart = verts.Count;
            for (int r = 0; r <= rings; r++)
            {
                float fr = r / (float)rings;
                float y  = Mathf.Lerp(-0.50f, 0.05f, fr);
                float rx = Mathf.Lerp(0.234f, 0.164f, fr);
                float rz = Mathf.Lerp(0.180f, 0.122f, fr);
                float pleatAmp = (1f - fr) * 0.012f;

                for (int s = 0; s < segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    float pleat = Mathf.Sin(a * 10f) * pleatAmp;
                    verts.Add(new Vector3(Mathf.Sin(a) * (rx + pleat), y, Mathf.Cos(a) * (rz + pleat)));
                }
            }

            for (int r = 0; r < rings; r++)
            {
                int r0 = r * segs;
                int r1 = (r + 1) * segs;
                int ir0 = innerStart + r0;
                int ir1 = innerStart + r1;
                for (int s = 0; s < segs; s++)
                {
                    int sn = (s + 1) % segs;
                    // Winding keluar pada lapis luar
                    tris.Add(r0 + s);  tris.Add(r0 + sn); tris.Add(r1 + s);
                    tris.Add(r0 + sn); tris.Add(r1 + sn); tris.Add(r1 + s);
                    // Winding masuk pada lapis dalam (vertex berbeda -> normal unit bersih!)
                    tris.Add(ir0 + s);  tris.Add(ir1 + s);  tris.Add(ir0 + sn);
                    tris.Add(ir0 + sn); tris.Add(ir1 + s);  tris.Add(ir1 + sn);
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            EnsureSafeUnitNormals(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildLeaderCapeMesh(string name, bool trimOnly)
        {
            // Mantel / jubah punggung berlipit anggun (lapis luar & lapis dalam pakai vertex terpisah -> bebas NaN normal!)
            var verts = new List<Vector3>();
            var tris  = new List<int>();
            const int cols = 12;
            const int rows = 10;

            float vStart = trimOnly ? 0.88f : 0.0f;
            float vEnd   = trimOnly ? 1.0f  : 0.89f;
            int rowCount = trimOnly ? 2 : rows;

            // 1. Permukaan luar mantel (menghadap ke belakang -Z)
            for (int ir = 0; ir <= rowCount; ir++)
            {
                float fv = Mathf.Lerp(vStart, vEnd, ir / (float)rowCount);
                float y  = -fv * 1.12f;
                float halfW = Mathf.Lerp(0.205f, 0.365f, Mathf.Pow(fv, 0.78f));
                float drapeBack = -0.035f - fv * 0.165f - Mathf.Sin(fv * Mathf.PI) * 0.035f;

                for (int ic = 0; ic <= cols; ic++)
                {
                    float u = (ic / (float)cols) * 2f - 1f;
                    float x = u * halfW;
                    float wrapZ = (1f - u * u) * -0.055f + Mathf.Cos(u * Mathf.PI * 3.0f) * 0.014f * fv;
                    verts.Add(new Vector3(x, y, drapeBack + wrapZ));
                }
            }

            // 2. Permukaan dalam mantel (terpisah +6mm ke depan +Z sehingga kain tampak tebal solid & normal valid!)
            int innerStart = verts.Count;
            for (int ir = 0; ir <= rowCount; ir++)
            {
                float fv = Mathf.Lerp(vStart, vEnd, ir / (float)rowCount);
                float y  = -fv * 1.12f;
                float halfW = Mathf.Lerp(0.205f, 0.365f, Mathf.Pow(fv, 0.78f));
                float drapeBack = -0.035f - fv * 0.165f - Mathf.Sin(fv * Mathf.PI) * 0.035f;

                for (int ic = 0; ic <= cols; ic++)
                {
                    float u = (ic / (float)cols) * 2f - 1f;
                    float x = u * halfW;
                    float wrapZ = (1f - u * u) * -0.055f + Mathf.Cos(u * Mathf.PI * 3.0f) * 0.014f * fv;
                    verts.Add(new Vector3(x, y, drapeBack + wrapZ + 0.006f));
                }
            }

            int stride = cols + 1;
            for (int ir = 0; ir < rowCount; ir++)
            {
                for (int ic = 0; ic < cols; ic++)
                {
                    int i00 = ir * stride + ic;
                    int i01 = i00 + 1;
                    int i10 = i00 + stride;
                    int i11 = i10 + 1;
                    // Sisi luar (-Z)
                    tris.Add(i00); tris.Add(i01); tris.Add(i11);
                    tris.Add(i00); tris.Add(i11); tris.Add(i10);

                    // Sisi dalam (+Z) memakai vertex innerStart terpisah
                    int b00 = innerStart + i00;
                    int b01 = innerStart + i01;
                    int b10 = innerStart + i10;
                    int b11 = innerStart + i11;
                    tris.Add(b00); tris.Add(b11); tris.Add(b01);
                    tris.Add(b00); tris.Add(b10); tris.Add(b11);
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            EnsureSafeUnitNormals(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildLeaderStaffShaftMesh(string name, int segs)
        {
            // Batang tongkat kayu ulin berukir halus (Y = 0.08 .. 1.66m, melebar sedikit di kepala)
            Vector2[] prof =
            {
                new Vector2(0.016f, 0.06f),
                new Vector2(0.019f, 0.45f),
                new Vector2(0.022f, 0.90f),
                new Vector2(0.021f, 1.35f),
                new Vector2(0.028f, 1.58f),
                new Vector2(0.036f, 1.66f),
                new Vector2(0.002f, 1.67f)
            };
            return BuildLatheMesh(name, prof, segs);
        }

        private static Mesh BuildLeaderStaffCrownMesh(string name)
        {
            // 4 cakar emas melengkung organik memeluk bola kristal zamrud di ujung tongkat
            var verts = new List<Vector3>();
            var tris  = new List<int>();
            const int prongs = 4;
            const int steps  = 7;
            const int radSeg = 6;

            for (int p = 0; p < prongs; p++)
            {
                float baseAng = (p / (float)prongs) * Mathf.PI * 2f + Mathf.PI * 0.25f;
                Vector3 dir = new Vector3(Mathf.Cos(baseAng), 0f, Mathf.Sin(baseAng));
                Vector3 side = new Vector3(-dir.z, 0f, dir.x);

                int pStart = verts.Count;
                for (int st = 0; st <= steps; st++)
                {
                    float f = st / (float)steps;
                    // Melengkung keluar mengitari bola permata lalu meruncing ke puncak
                    float radOut = 0.028f + Mathf.Sin(f * Mathf.PI * 0.88f) * 0.056f;
                    float y = f * 0.235f;
                    Vector3 center = dir * radOut + Vector3.up * y;
                    float tubeR = Mathf.Lerp(0.015f, 0.005f, f);

                    for (int rs = 0; rs < radSeg; rs++)
                    {
                        float a = (rs / (float)radSeg) * Mathf.PI * 2f;
                        Vector3 off = (dir * Mathf.Cos(a) + side * Mathf.Sin(a)) * tubeR;
                        verts.Add(center + off);
                    }
                }
                for (int st = 0; st < steps; st++)
                {
                    int r0 = pStart + st * radSeg;
                    int r1 = pStart + (st + 1) * radSeg;
                    for (int rs = 0; rs < radSeg; rs++)
                    {
                        int rn = (rs + 1) % radSeg;
                        tris.Add(r0 + rs); tris.Add(r1 + rn); tris.Add(r0 + rn);
                        tris.Add(r0 + rs); tris.Add(r1 + rs); tris.Add(r1 + rn);
                    }
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            EnsureSafeUnitNormals(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  MESH PROFESI TERPADU (ORGANIK, HALUS, TIDAK KOTAK, & BEBAS ZERO-NORMAL)
        // ─────────────────────────────────────────────────────────────────────────
        private static Mesh BuildGuardHelmetMesh(string name, int segs)
        {
            // Helm baja ksatria / penjaga desa halus dengan pinggiran tebal & pelindung tengkuk memanjang
            var verts = new List<Vector3>();
            var tris  = new List<int>();
            Vector2[] prof =
            {
                new Vector2(0.095f,  0.015f),
                new Vector2(0.118f,  0.008f),
                new Vector2(0.126f,  0.022f),
                new Vector2(0.120f,  0.044f),
                new Vector2(0.118f,  0.082f),
                new Vector2(0.102f,  0.114f),
                new Vector2(0.064f,  0.132f),
                new Vector2(0.002f,  0.140f)
            };
            int rings = prof.Length;
            for (int r = 0; r < rings; r++)
            {
                float rad = prof[r].x;
                float y   = prof[r].y;
                for (int s = 0; s < segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    float cosA = Mathf.Cos(a); // +1 = depan dahi, -1 = belakang tengkuk
                    float sinA = Mathf.Sin(a);
                    // Turunkan sedikit bagian belakang & pelipis samping agar melindungi tengkuk namun wajah terbuka lebar
                    float neckDrop = (r <= 3) ? (Mathf.Clamp01(-cosA) * -0.052f + Mathf.Pow(Mathf.Abs(sinA), 3f) * -0.026f) : 0f;
                    float brimFlare = (r == 2) ? (Mathf.Clamp01(-cosA) * 0.018f + Mathf.Clamp01(cosA) * 0.010f) : 0f;
                    verts.Add(new Vector3(sinA * (rad + brimFlare), y + neckDrop, cosA * (rad + brimFlare) * 1.05f));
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
            EnsureSafeUnitNormals(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildMerchantBeretMesh(string name, int segs)
        {
            // Baret beludru bangsawan / pedagang mengembang lembut di atas mahkota kepala
            Vector2[] prof =
            {
                new Vector2(0.095f,  0.000f),
                new Vector2(0.112f,  0.008f),
                new Vector2(0.152f,  0.036f),
                new Vector2(0.168f,  0.068f),
                new Vector2(0.154f,  0.096f),
                new Vector2(0.112f,  0.114f),
                new Vector2(0.054f,  0.120f),
                new Vector2(0.002f,  0.122f)
            };
            Mesh m = BuildLatheMesh(name, prof, segs, 1.04f);
            EnsureSafeUnitNormals(m);
            return m;
        }

        private static Mesh BuildFeatherPlumeMesh(string name)
        {
            // Bulu hiasan topi baret melengkung anggun (2 lapis vertex depan/belakang terpisah 4mm -> bebas zero-normal!)
            var verts = new List<Vector3>();
            var tris  = new List<int>();
            const int rows = 8;
            const int cols = 4;

            for (int side = 0; side < 2; side++)
            {
                int baseIdx = verts.Count;
                float zOff = side == 0 ? 0.002f : -0.002f;
                for (int r = 0; r <= rows; r++)
                {
                    float fv = r / (float)rows;
                    float y = fv * 0.175f;
                    float curveX = Mathf.Sin(fv * Mathf.PI * 0.85f) * 0.022f + fv * fv * 0.032f;
                    float curveZ = -fv * fv * 0.045f;
                    float halfW = Mathf.Sin(fv * Mathf.PI) * 0.026f + 0.003f;

                    for (int c = 0; c <= cols; c++)
                    {
                        float u = (c / (float)cols) * 2f - 1f;
                        float arch = (1f - u * u) * 0.005f;
                        verts.Add(new Vector3(curveX + u * halfW, y, curveZ + zOff + (side == 0 ? arch : -arch)));
                    }
                }
                int stride = cols + 1;
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        int i00 = baseIdx + r * stride + c;
                        int i01 = i00 + 1;
                        int i10 = i00 + stride;
                        int i11 = i10 + 1;
                        if (side == 0)
                        {
                            tris.Add(i00); tris.Add(i01); tris.Add(i11);
                            tris.Add(i00); tris.Add(i11); tris.Add(i10);
                        }
                        else
                        {
                            tris.Add(i00); tris.Add(i11); tris.Add(i01);
                            tris.Add(i00); tris.Add(i10); tris.Add(i11);
                        }
                    }
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            EnsureSafeUnitNormals(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildWizardHatMesh(string name, int segs)
        {
            // Topi dukun / penyihir berpinggiran lebar bergelombang & ujung kerucut melengkung organik (tertutup solid)
            var verts = new List<Vector3>();
            var tris  = new List<int>();
            // (radius, y, centerOffsetX, centerOffsetZ)
            var ringsSpec = new Vector4[]
            {
                new Vector4(0.095f,  0.000f,  0.000f,  0.000f), // rongga bawah dalam
                new Vector4(0.245f, -0.018f,  0.000f,  0.000f), // pinggiran bawah luar
                new Vector4(0.254f, -0.002f,  0.000f,  0.000f), // ketebalan tepi brim
                new Vector4(0.185f,  0.016f,  0.000f,  0.000f), // pangkal mahkota brim atas
                new Vector4(0.120f,  0.042f,  0.000f, -0.004f), // pangkal badan topi
                new Vector4(0.106f,  0.115f,  0.006f, -0.014f), // tengah bawah
                new Vector4(0.082f,  0.195f,  0.018f, -0.032f), // tengah atas mulai melengkung
                new Vector4(0.052f,  0.268f,  0.038f, -0.062f), // lekukan atas
                new Vector4(0.024f,  0.315f,  0.064f, -0.095f), // ujung melengkung elegan
                new Vector4(0.003f,  0.332f,  0.082f, -0.118f)  // puncak topi
            };
            int rings = ringsSpec.Length;
            for (int r = 0; r < rings; r++)
            {
                float rad = ringsSpec[r].x;
                float y   = ringsSpec[r].y;
                float cx  = ringsSpec[r].z;
                float cz  = ringsSpec[r].w;
                float waveAmp = (r == 1 || r == 2) ? 0.012f : 0f;
                for (int s = 0; s < segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    float waveY = Mathf.Sin(a * 3f + 0.5f) * waveAmp;
                    verts.Add(new Vector3(cx + Mathf.Sin(a) * rad, y + waveY, cz + Mathf.Cos(a) * rad * 1.03f));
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
            EnsureSafeUnitNormals(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildHunterHoodMesh(string name, int segs)
        {
            // Tudung pemburu rimba organik memeluk penuh puncak kepala & tengkuk tanpa celah atas (tebal solid 6mm -> nol zero-normal)
            var verts = new List<Vector3>();
            var tris  = new List<int>();
            const int rings = 9;

            // 2 lapis terpisah: lapis 0 (luar) & lapis 1 (dalam -6mm)
            for (int layer = 0; layer < 2; layer++)
            {
                int baseIdx = verts.Count;
                float rOff = layer == 0 ? 0f : -0.006f;
                for (int r = 0; r <= rings; r++)
                {
                    float fv = r / (float)rings; // 0 = pangkal leher (-0.105), 1 = puncak tertutup (+0.158)
                    float y = Mathf.Lerp(-0.105f, 0.158f, fv);
                    // Kubah menutup rapat ke puncak (r=0.004) agar rambut tidak pernah menyembul keluar dari atas tudung!
                    float domeProfile = (r == rings) ? 0.004f : (Mathf.Sin(Mathf.Lerp(0.42f, Mathf.PI * 0.96f, fv)) * 0.130f + 0.016f);
                    float baseR = Mathf.Max(0.002f, domeProfile + rOff);

                    for (int s = 0; s <= segs; s++)
                    {
                        float frac = s / (float)segs;
                        // Bukaan wajah hanya di pipi-dahi bawah; di puncak atas (fv > 0.78) tudung menyatu penuh menutup kepala
                        float openHalf = Mathf.Lerp(0.56f, 0.02f, Mathf.Pow(fv, 1.35f));
                        float a = Mathf.Lerp(openHalf, Mathf.PI * 2f - openHalf, frac);
                        float cosA = Mathf.Cos(a);
                        float sinA = Mathf.Sin(a);
                        // Ujung tudung menjuntai elegan hanya di sisi belakang (-Z), bukan menggeser dahi ke belakang
                        float rearTailZ = Mathf.Clamp01(-cosA) * Mathf.Sin(fv * Mathf.PI) * -0.036f;
                        float x = sinA * baseR;
                        float z = cosA * baseR * 1.07f + rearTailZ;
                        verts.Add(new Vector3(x, y, z));
                    }
                }
                int stride = segs + 1;
                for (int r = 0; r < rings; r++)
                {
                    for (int s = 0; s < segs; s++)
                    {
                        int i00 = baseIdx + r * stride + s;
                        int i01 = i00 + 1;
                        int i10 = i00 + stride;
                        int i11 = i10 + 1;
                        if (layer == 0)
                        {
                            tris.Add(i00); tris.Add(i01); tris.Add(i10);
                            tris.Add(i01); tris.Add(i11); tris.Add(i10);
                        }
                        else
                        {
                            tris.Add(i00); tris.Add(i10); tris.Add(i01);
                            tris.Add(i01); tris.Add(i10); tris.Add(i11);
                        }
                    }
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            EnsureSafeUnitNormals(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildTailoredVestMesh(string name, int segs)
        {
            // Rompi anatomis melengkung halus memeluk dada & punggung dengan bukaan kerah-V elegan di depan (+Z)
            // 2 lapis vertex luar/dalam terpisah -> bebas zero-normal & 100% tidak kotak!
            var verts = new List<Vector3>();
            var tris  = new List<int>();
            Vector2[] prof =
            {
                new Vector2(0.43f, -0.02f),
                new Vector2(0.46f,  0.22f),
                new Vector2(0.51f,  0.54f),
                new Vector2(0.52f,  0.78f),
                new Vector2(0.40f,  0.90f)
            };
            int rings = prof.Length;

            for (int layer = 0; layer < 2; layer++)
            {
                int baseIdx = verts.Count;
                float rOff = layer == 0 ? 0f : -0.014f;
                for (int r = 0; r < rings; r++)
                {
                    float fv = r / (float)(rings - 1);
                    float rad = prof[r].x + rOff;
                    float y   = prof[r].y;
                    // Bukaan kerah-V di dada depan: sempit di pinggang (10°), melebar anggun di dada atas (34°)
                    float openHalf = Mathf.Lerp(0.16f, 0.58f, Mathf.Pow(fv, 1.15f));
                    for (int s = 0; s <= segs; s++)
                    {
                        float frac = s / (float)segs;
                        float a = Mathf.Lerp(openHalf, Mathf.PI * 2f - openHalf, frac);
                        verts.Add(new Vector3(Mathf.Sin(a) * rad, y, Mathf.Cos(a) * rad));
                    }
                }
                int stride = segs + 1;
                for (int r = 0; r < rings - 1; r++)
                {
                    for (int s = 0; s < segs; s++)
                    {
                        int i00 = baseIdx + r * stride + s;
                        int i01 = i00 + 1;
                        int i10 = i00 + stride;
                        int i11 = i10 + 1;
                        if (layer == 0)
                        {
                            tris.Add(i00); tris.Add(i01); tris.Add(i10);
                            tris.Add(i01); tris.Add(i11); tris.Add(i10);
                        }
                        else
                        {
                            tris.Add(i00); tris.Add(i10); tris.Add(i01);
                            tris.Add(i01); tris.Add(i10); tris.Add(i11);
                        }
                    }
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            EnsureSafeUnitNormals(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildCurvedApronMesh(string name, int segs)
        {
            // Celemek kain/kulit melengkung organik mengikuti bentuk dada/rok (2 lapis terpisah -> bebas zero-normal & tidak kotak!)
            var verts = new List<Vector3>();
            var tris  = new List<int>();
            const int rows = 5;

            for (int layer = 0; layer < 2; layer++)
            {
                int baseIdx = verts.Count;
                float rOff = layer == 0 ? 0.50f : 0.485f;
                for (int r = 0; r <= rows; r++)
                {
                    float fv = r / (float)rows;
                    float y = Mathf.Lerp(-0.50f, 0.50f, fv);
                    float arcHalf = Mathf.Lerp(0.68f, 0.52f, fv); // sedikit lebih lebar di bawah agar menjuntai alami
                    for (int s = 0; s <= segs; s++)
                    {
                        float frac = s / (float)segs;
                        float a = Mathf.Lerp(-arcHalf, arcHalf, frac);
                        verts.Add(new Vector3(Mathf.Sin(a) * rOff, y, Mathf.Cos(a) * rOff));
                    }
                }
                int stride = segs + 1;
                for (int r = 0; r < rows; r++)
                {
                    for (int s = 0; s < segs; s++)
                    {
                        int i00 = baseIdx + r * stride + s;
                        int i01 = i00 + 1;
                        int i10 = i00 + stride;
                        int i11 = i10 + 1;
                        if (layer == 0)
                        {
                            tris.Add(i00); tris.Add(i01); tris.Add(i10);
                            tris.Add(i01); tris.Add(i11); tris.Add(i10);
                        }
                        else
                        {
                            tris.Add(i00); tris.Add(i10); tris.Add(i01);
                            tris.Add(i01); tris.Add(i10); tris.Add(i11);
                        }
                    }
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            EnsureSafeUnitNormals(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildHerbalistKerchiefMesh(string name, int segs)
        {
            // Kain kerudung/ikat kepala lembut menutup atas & belakang rambut (lathe miring halus)
            Vector2[] prof =
            {
                new Vector2(0.104f,  0.008f),
                new Vector2(0.118f,  0.024f),
                new Vector2(0.120f,  0.058f),
                new Vector2(0.108f,  0.092f),
                new Vector2(0.074f,  0.116f),
                new Vector2(0.032f,  0.126f),
                new Vector2(0.002f,  0.128f)
            };
            Mesh m = BuildLatheMesh(name, prof, segs, 1.12f);
            EnsureSafeUnitNormals(m);
            return m;
        }

        private static Mesh BuildCourierCapMesh(string name, int segs)
        {
            // Topi kurir kain-kulit membulat rapi
            Vector2[] prof =
            {
                new Vector2(0.096f,  0.000f),
                new Vector2(0.115f,  0.004f),
                new Vector2(0.118f,  0.032f),
                new Vector2(0.110f,  0.068f),
                new Vector2(0.088f,  0.094f),
                new Vector2(0.048f,  0.106f),
                new Vector2(0.002f,  0.110f)
            };
            Mesh m = BuildLatheMesh(name, prof, segs, 1.06f);
            EnsureSafeUnitNormals(m);
            return m;
        }

        private static Mesh BuildArmorCuirassMesh(string name, int segs)
        {
            // Pelindung dada baja ksatria membulat anatomis (ramping di pinggang, tegas di dada)
            Vector2[] prof =
            {
                new Vector2(0.001f, -0.05f),
                new Vector2(0.43f,  -0.02f),
                new Vector2(0.47f,   0.26f),
                new Vector2(0.53f,   0.60f),
                new Vector2(0.52f,   0.82f),
                new Vector2(0.36f,   0.94f),
                new Vector2(0.24f,   0.98f),
                new Vector2(0.001f,  1.00f)
            };
            Mesh m = BuildLatheMesh(name, prof, segs);
            EnsureSafeUnitNormals(m);
            return m;
        }
    }
}
#endif

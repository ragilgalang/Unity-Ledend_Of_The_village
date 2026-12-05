#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Pembangun Menara Pelindung Batu & Kayu Desa Eldara (Guard Watchtower) lengkap dengan
/// Villager Penjaga Pemanah (bertopi tudung/jubah, busur lengkung, anak panah siap bidik,
/// dan tabung panah punggung) yang berjaga & menembakkan anak panah otomatis ke musuh malam!
/// </summary>
public static class WatchtowerBuilder
{
    private const string FortArtDir  = "Assets/_Project/Art/Environment/Fortifications";
    private const string FortMatDir  = FortArtDir + "/Materials";
    private const string FortMeshDir = FortArtDir + "/Meshes";

    public static GameObject BuildWatchtower(Vector3 pos, Quaternion rot, Transform parent, string name)
    {
        var towerObj = new GameObject(name);
        if (parent != null) towerObj.transform.SetParent(parent, false);
        towerObj.transform.position = pos;
        towerObj.transform.rotation = rot;

        // Material URP permanen (tidak akan pink di Unity 6 URP)
        Material mStoneBase = GetOrCreateMat("WT_StoneBase",   Hex(0x6e6c64), 0.12f, 0f);
        Material mStoneTrim = GetOrCreateMat("WT_StoneTrim",   Hex(0x4e4d49), 0.18f, 0f);
        Material mTimber    = GetOrCreateMat("WT_TimberDark",  Hex(0x3d2514), 0.20f, 0f);
        Material mPlank     = GetOrCreateMat("WT_PlankWood",   Hex(0x6b4423), 0.18f, 0f);
        Material mRoofSlate = GetOrCreateMat("WT_RoofSlate",   Hex(0x2c292c), 0.24f, 0f);
        Material mBannerRed = GetOrCreateMat("WT_BannerRed",   Hex(0x9e1f1b), 0.14f, 0f);
        Material mGold      = GetOrCreateMat("WT_GoldTrim",    Hex(0xe0b030), 0.70f, 0.78f);
        Material mIron      = GetOrCreateMat("WT_IronDark",    Hex(0x2a2d32), 0.62f, 0.75f);
        Material mFire      = GetOrCreateEmissiveMat("WT_FireGlow", Hex(0xff7818), new Color(1.0f, 0.48f, 0.08f) * 2.8f);

        Transform tr = towerObj.transform;

        // ── 1. PONDASI BATU KOKOH (Y = -0.15 .. 1.38m) ──────────────────────
        PartCube("Stone_Plinth", tr, mStoneTrim, new Vector3(0f, 0.12f, 0f), new Vector3(3.9f, 0.54f, 3.9f), true);
        PartCube("Stone_Base",   tr, mStoneBase, new Vector3(0f, 0.85f, 0f), new Vector3(3.3f, 0.98f, 3.3f), true);
        PartCube("Stone_Ledge",  tr, mStoneTrim, new Vector3(0f, 1.38f, 0f), new Vector3(3.6f, 0.16f, 3.6f), false);

        // Batu penguat sudut (corner quoins)
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                PartCube("CornerQuoin", tr, mStoneTrim,
                    new Vector3(sx * 1.56f, 0.85f, sz * 1.56f),
                    new Vector3(0.36f, 0.96f, 0.36f), false);
            }
        }

        // ── 2. TIANG KAYU UTAMA & PALANG SILANG (Y = 1.35 .. 4.20m) ─────────
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                PartCube("Pillar", tr, mTimber,
                    new Vector3(sx * 1.38f, 2.78f, sz * 1.38f),
                    new Vector3(0.32f, 2.95f, 0.32f), true);
            }
        }

        // Balok pengikat tengah & silang diagonal (X-bracing) di 3 sisi (depan, kiri, kanan)
        PartCube("MidBeam_F", tr, mTimber, new Vector3(0f, 2.75f,  1.38f), new Vector3(2.9f, 0.22f, 0.22f), false);
        PartCube("MidBeam_B", tr, mTimber, new Vector3(0f, 2.75f, -1.38f), new Vector3(2.9f, 0.22f, 0.22f), false);
        PartCube("MidBeam_L", tr, mTimber, new Vector3(-1.38f, 2.75f, 0f), new Vector3(0.22f, 0.22f, 2.9f), false);
        PartCube("MidBeam_R", tr, mTimber, new Vector3( 1.38f, 2.75f, 0f), new Vector3(0.22f, 0.22f, 2.9f), false);

        // Palang silang penguat (X-brace)
        PartCube("Brace_F1", tr, mPlank, new Vector3(0f, 2.78f, 1.38f), new Vector3(0.16f, 3.65f, 0.14f), false, Quaternion.Euler(0f, 0f,  43f));
        PartCube("Brace_F2", tr, mPlank, new Vector3(0f, 2.78f, 1.38f), new Vector3(0.16f, 3.65f, 0.14f), false, Quaternion.Euler(0f, 0f, -43f));
        PartCube("Brace_L1", tr, mPlank, new Vector3(-1.38f, 2.78f, 0f), new Vector3(0.14f, 3.65f, 0.16f), false, Quaternion.Euler( 43f, 0f, 0f));
        PartCube("Brace_L2", tr, mPlank, new Vector3(-1.38f, 2.78f, 0f), new Vector3(0.14f, 3.65f, 0.16f), false, Quaternion.Euler(-43f, 0f, 0f));
        PartCube("Brace_R1", tr, mPlank, new Vector3( 1.38f, 2.78f, 0f), new Vector3(0.14f, 3.65f, 0.16f), false, Quaternion.Euler( 43f, 0f, 0f));
        PartCube("Brace_R2", tr, mPlank, new Vector3( 1.38f, 2.78f, 0f), new Vector3(0.14f, 3.65f, 0.16f), false, Quaternion.Euler(-43f, 0f, 0f));

        // ── 2b. TANGGA KAYU EKSTERIOR YANG DAPAT DINAIKI (SISI BELAKANG -Z, MENGHADAP DALAM DESA) ──
        // Dibangun menempel presisi ke bibir dek belakang (Z = -2.44m) dengan pegangan pengaman naik di atas dek
        // sehingga pemain bebas memanjat mulus langsung menembus bukaan parapet menuju lantai dek atas!
        BuildClimbableTowerLadder(tr, mTimber, mPlank, mStoneTrim);

        // ── 3. DEK PENJAGA ATAS & DINDING PELINDUNG BERGIGI (Y = 4.18 .. 5.32m) ──
        // Siku penyangga dek (corbel struts)
        for (int s = -1; s <= 1; s += 2)
        {
            PartCube("Corbel_F", tr, mTimber, new Vector3(s * 1.38f, 3.88f,  1.72f), new Vector3(0.20f, 0.78f, 0.20f), false, Quaternion.Euler( 38f, 0f, 0f));
            PartCube("Corbel_B", tr, mTimber, new Vector3(s * 1.38f, 3.88f, -1.72f), new Vector3(0.20f, 0.78f, 0.20f), false, Quaternion.Euler(-38f, 0f, 0f));
            PartCube("Corbel_L", tr, mTimber, new Vector3(-1.72f, 3.88f, s * 1.38f), new Vector3(0.20f, 0.78f, 0.20f), false, Quaternion.Euler(0f, 0f,  38f));
            PartCube("Corbel_R", tr, mTimber, new Vector3( 1.72f, 3.88f, s * 1.38f), new Vector3(0.20f, 0.78f, 0.20f), false, Quaternion.Euler(0f, 0f, -38f));
        }

        // Lantai dek atas (top = Y 4.30m) + pijakan masuk tangga (LadderLanding) rata dengan dek
        PartCube("GuardDeck",     tr, mPlank,  new Vector3(0f, 4.18f,  0f),    new Vector3(4.30f, 0.24f, 4.30f), true);
        PartCube("DeckTrim",      tr, mTimber, new Vector3(0f, 4.14f,  0f),    new Vector3(4.44f, 0.14f, 4.44f), false);
        PartCube("LadderLanding", tr, mPlank,  new Vector3(0f, 4.18f, -2.26f), new Vector3(1.36f, 0.24f, 0.36f), true);
        for (int s = -1; s <= 1; s += 2)
        {
            PartCube(s < 0 ? "LandingStrut_L" : "LandingStrut_R", tr, mTimber,
                new Vector3(s * 0.54f, 3.88f, -2.06f), new Vector3(0.14f, 0.66f, 0.14f), false, Quaternion.Euler(-38f, 0f, 0f));
        }

        // Dinding pelindung setinggi pinggang (Y = 4.30..4.98m) + gigi benteng (merlon Y = 4.98..5.30m)
        // Tinggi dibuat pas pinggang pemanah agar tubuh & busur pemanah terlihat jelas dari segala sisi!
        PartCube("Parapet_F",  tr, mPlank,  new Vector3(0f, 4.64f,  2.02f), new Vector3(4.24f, 0.68f, 0.22f), true);
        PartCube("Parapet_L",  tr, mPlank,  new Vector3(-2.02f, 4.64f, 0f), new Vector3(0.22f, 0.68f, 4.24f), true);
        PartCube("Parapet_R",  tr, mPlank,  new Vector3( 2.02f, 4.64f, 0f), new Vector3(0.22f, 0.68f, 4.24f), true);
        // Sisi belakang dibuka lega 1.28m (X = -0.64 .. +0.64) tepat di mulut tangga + tiang pegangan masuk
        PartCube("Parapet_BL", tr, mPlank,  new Vector3(-1.38f, 4.64f, -2.02f), new Vector3(1.48f, 0.68f, 0.22f), true);
        PartCube("Parapet_BR", tr, mPlank,  new Vector3( 1.38f, 4.64f, -2.02f), new Vector3(1.48f, 0.68f, 0.22f), true);
        for (int s = -1; s <= 1; s += 2)
        {
            PartCube(s < 0 ? "LadderEntryPost_L" : "LadderEntryPost_R", tr, mTimber,
                new Vector3(s * 0.62f, 4.80f, -2.08f), new Vector3(0.14f, 1.00f, 0.14f), false);
            PartCube(s < 0 ? "LadderEntryCap_L" : "LadderEntryCap_R", tr, mGold,
                new Vector3(s * 0.62f, 5.33f, -2.08f), new Vector3(0.18f, 0.08f, 0.18f), false);
        }

        // Gigi benteng sudut (merlons) & bibir kayu atas
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                PartCube("MerlonCorner", tr, mStoneTrim,
                    new Vector3(sx * 1.98f, 5.14f, sz * 1.98f),
                    new Vector3(0.56f, 0.34f, 0.56f), false);
            }
        }
        PartCube("Merlon_F", tr, mTimber, new Vector3(0f, 5.10f,  2.02f), new Vector3(0.75f, 0.26f, 0.28f), false);
        PartCube("Merlon_L", tr, mTimber, new Vector3(-2.02f, 5.10f, 0f), new Vector3(0.28f, 0.26f, 0.75f), false);
        PartCube("Merlon_R", tr, mTimber, new Vector3( 2.02f, 5.10f, 0f), new Vector3(0.28f, 0.26f, 0.75f), false);

        // Panji Merah-Emas Desa Eldara menggantung di depan menara (+Z)
        PartCube("BannerRod",   tr, mGold,      new Vector3(0f, 4.02f, 2.24f), new Vector3(1.38f, 0.09f, 0.09f), false);
        PartCube("BannerCloth", tr, mBannerRed, new Vector3(0f, 3.22f, 2.24f), new Vector3(1.06f, 1.52f, 0.05f), false);
        PartCube("BannerCrest", tr, mGold,      new Vector3(0f, 3.35f, 2.28f), new Vector3(0.34f, 0.34f, 0.04f), false, Quaternion.Euler(0f, 0f, 45f));

        // Anglo Api Penjaga di sudut kanan-depan dek + Lentera Gantung Menara
        PartCylinder("BrazierStand", tr, mIron, new Vector3(1.88f, 5.38f, 1.88f), new Vector3(0.24f, 0.12f, 0.24f));
        PartCylinder("BrazierBowl",  tr, mIron, new Vector3(1.88f, 5.54f, 1.88f), new Vector3(0.52f, 0.14f, 0.52f));
        PartSphere("BrazierFire",    tr, mFire, new Vector3(1.88f, 5.66f, 1.88f), new Vector3(0.38f, 0.28f, 0.38f));
        SceneSetupTool.AddPorchLantern(tr, new Vector3(0f, 6.45f, 1.85f), new Color(1f, 0.68f, 0.24f), 14f);

        // ── 4. ATAP LIMASAN TERBUKA 4 TIANG (Y = 5.15 .. 8.85m) ─────────────
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                PartCube("RoofPost", tr, mTimber,
                    new Vector3(sx * 1.86f, 6.02f, sz * 1.86f),
                    new Vector3(0.22f, 1.85f, 0.22f), false);
            }
        }
        PartCube("RoofBeam_F", tr, mTimber, new Vector3(0f, 6.86f,  1.86f), new Vector3(4.05f, 0.20f, 0.22f), false);
        PartCube("RoofBeam_B", tr, mTimber, new Vector3(0f, 6.86f, -1.86f), new Vector3(4.05f, 0.20f, 0.22f), false);
        PartCube("RoofBeam_L", tr, mTimber, new Vector3(-1.86f, 6.86f, 0f), new Vector3(0.22f, 0.20f, 4.05f), false);
        PartCube("RoofBeam_R", tr, mTimber, new Vector3( 1.86f, 6.86f, 0f), new Vector3(0.22f, 0.20f, 4.05f), false);

        // Atap Piramida Slate Gelap (Mesh permanen) + Mahkota Emas puncak
        var roofGo = new GameObject("Watchtower_Roof");
        roofGo.transform.SetParent(tr, false);
        roofGo.transform.localPosition = new Vector3(0f, 6.84f, 0f);
        roofGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreatePyramidRoofMesh();
        var roofMr = roofGo.AddComponent<MeshRenderer>();
        roofMr.sharedMaterial = mRoofSlate;

        PartCylinder("RoofFinialPost", tr, mGold, new Vector3(0f, 8.86f, 0f), new Vector3(0.12f, 0.28f, 0.12f));
        PartSphere("RoofFinialOrb",    tr, mGold, new Vector3(0f, 9.14f, 0f), new Vector3(0.24f, 0.24f, 0.24f));

        // ── 5. VILLAGER PENJAGA PEMANAH DI ATAS DEK (Y = 4.30m, Maju +0.65 agar ruang dek belakang lega untuk pemain!) ──
        Transform archerHead, bowArmPivot, firePoint;
        BuildTowerArcherVillager(tr, new Vector3(0f, 4.30f, 0.65f), out archerHead, out bowArmPivot, out firePoint);

        // Hubungkan ke komponen Tower agar pemanah berputar membidik & menembak anak panah sungguhan
        var towerComp = towerObj.GetComponent<Tower>() ?? towerObj.AddComponent<Tower>();
        towerComp.head = archerHead;
        towerComp.bowArmPivot = bowArmPivot;
        towerComp.firePoint = firePoint;
        towerComp.yawOnlyHead = true;
        towerComp.range = 28f;
        towerComp.damage = 25f;
        towerComp.interval = 1.35f;
        towerComp.arrowSpeed = 34f;

        return towerObj;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  TANGGA EKSTERIOR MENARA PENJAGA (RAPI, JELAS, KOKOH, & BISA DINAIKI!)
    // ─────────────────────────────────────────────────────────────────────────
    private static void BuildClimbableTowerLadder(Transform towerParent, Material mTimber, Material mPlank, Material mStoneTrim)
    {
        // Anchor tangga berada di tepi luar pijakan dek belakang (tower local Z = -2.44m, menghadap +Z ke dalam menara)
        var ladderGo = new GameObject("Watchtower_Ladder");
        ladderGo.transform.SetParent(towerParent, false);
        ladderGo.transform.localPosition = new Vector3(0f, 0f, -2.44f);
        ladderGo.transform.localRotation = Quaternion.identity;
        Transform lt = ladderGo.transform;

        // Kaki tangga bertumpu di tanah di luar pondasi batu (Z = -0.46m -> tower Z = -2.90m, bebas pondasi 95cm!)
        // Puncak rel naik melewati bibir dek (Y = 4.30m, Z = -0.02m) sampai Y = 5.06m sebagai pegangan tangan pengaman
        Vector3 botCenter = new Vector3(0f, 0.00f, -0.46f);
        Vector3 topCenter = new Vector3(0f, 5.06f,  0.06f);
        Vector3 railVec   = topCenter - botCenter;
        float railLen     = railVec.magnitude;
        Quaternion railRot = Quaternion.FromToRotation(Vector3.up, railVec / railLen);
        Vector3 railMid   = (botCenter + topCenter) * 0.5f;

        // Dua rel samping kokoh berjarak 0.92m (X = +-0.46m)
        PartCube("LadderRail_L", lt, mTimber, railMid + new Vector3(-0.46f, 0f, 0f), new Vector3(0.11f, railLen, 0.13f), false, railRot);
        PartCube("LadderRail_R", lt, mTimber, railMid + new Vector3( 0.46f, 0f, 0f), new Vector3(0.11f, railLen, 0.13f), false, railRot);

        // 13 anak tangga rata dari Y = 0.30m sampai Y = 4.14m (spasi 0.32m) mengikuti kemiringan rel
        for (int r = 0; r < 13; r++)
        {
            float ry = 0.30f + r * 0.32f;
            float frac = ry / 5.06f;
            Vector3 p = Vector3.Lerp(botCenter, topCenter, frac);
            PartCube("LadderRung_" + r, lt, mPlank, p, new Vector3(0.94f, 0.08f, 0.10f), false);
        }

        // Pengikat balok belakang (tie braces) yang menautkan tangga ke pondasi & balok tengah menara agar kokoh
        float[] tieHeights = { 1.28f, 2.75f };
        float[] tieTargetZ = { 0.80f, 1.06f }; // menyentuh Stone_Base (-1.64m) & MidBeam_B (-1.38m)
        for (int t = 0; t < tieHeights.Length; t++)
        {
            float ty = tieHeights[t];
            float railZ = Mathf.Lerp(botCenter.z, topCenter.z, ty / 5.06f);
            float spanZ = tieTargetZ[t] - railZ;
            float midZ  = (railZ + tieTargetZ[t]) * 0.5f;
            for (int s = -1; s <= 1; s += 2)
            {
                PartCube(s < 0 ? $"LadderTie_L_{t}" : $"LadderTie_R_{t}", lt, mTimber,
                    new Vector3(s * 0.46f, ty, midZ), new Vector3(0.10f, 0.10f, spanZ), false);
            }
        }

        // Landasan batu di kaki tangga sebagai penanda pijakan masuk
        PartCube("LadderBasePad", lt, mStoneTrim, new Vector3(0f, 0.04f, -0.52f), new Vector3(1.28f, 0.08f, 0.58f), false);

        // Zona Trigger interaksi & auto-panjat mencakup kaki tangga (tanah) hingga mulut dek atas
        var trig = ladderGo.AddComponent<BoxCollider>();
        trig.isTrigger = true;
        trig.center = new Vector3(0f, 2.65f, -0.10f);
        trig.size   = new Vector3(1.55f, 5.50f, 1.95f);

        // Komponen panjat tangga ClimbableLadder (kompatibel [E] dari bawah/atas + auto-naik saat berjalan maju)
        var climb = ladderGo.AddComponent<ClimbableLadder>();
        climb.prompt = "Tekan E untuk naik tangga";
        climb.localBottomClimbPos = new Vector3(0f, 0.08f, -0.78f); // kaki menempel nyaman di depan rel bawah
        climb.localTopClimbPos    = new Vector3(0f, 3.88f, -0.36f); // puncak panjat sebelum melangkah ke dek
        climb.localBottomExitPos  = new Vector3(0f, 0.05f, -1.25f); // titik turun di atas tanah depan tangga
        climb.localTopExitPos     = new Vector3(0f, 4.35f,  1.15f); // titik berdiri lega di atas GuardDeck (tower Z = -1.29m)
        climb.localClimbFacingDir = Vector3.forward;
        climb.climbSpeed = 3.2f;
        climb.sprintClimbSpeed = 4.6f;
        climb.allowWalkAutoMount = true;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  VILLAGER PENJAGA PEMANAH STYLIZED (TUDUNG, JUBAH, BUSUR, PANAH, TABUNG)
    // ─────────────────────────────────────────────────────────────────────────
    private static void BuildTowerArcherVillager(
        Transform towerParent, Vector3 deckLocalPos,
        out Transform archerRoot, out Transform bowArmPivot, out Transform firePoint)
    {
        var rootGo = new GameObject("Villager_Archer_Guardian");
        rootGo.transform.SetParent(towerParent, false);
        rootGo.transform.localPosition = deckLocalPos;
        rootGo.transform.localRotation = Quaternion.identity;
        rootGo.transform.localScale = Vector3.one * 1.08f; // sedikit tegap agar terlihat jelas dari tanah
        archerRoot = rootGo.transform;

        Material mSkin    = GetOrCreateMat("WT_ArchSkin",    Hex(0xdca072), 0.28f, 0f);
        Material mHair    = GetOrCreateMat("WT_ArchHair",    Hex(0x261912), 0.25f, 0f);
        Material mTunic   = GetOrCreateMat("WT_ArchTunic",   Hex(0x255e3a), 0.16f, 0f);
        Material mCloak   = GetOrCreateMat("WT_ArchCloak",   Hex(0x8f201c), 0.16f, 0f);
        Material mLeather = GetOrCreateMat("WT_ArchLeather", Hex(0x523018), 0.30f, 0f);
        Material mPants   = GetOrCreateMat("WT_ArchPants",   Hex(0x34322e), 0.14f, 0f);
        Material mBow     = GetOrCreateMat("WT_ArchBow",     Hex(0x7c461e), 0.34f, 0f);
        Material mString  = GetOrCreateMat("WT_ArchString",  Hex(0xeae2cc), 0.10f, 0f);
        Material mSteel   = GetOrCreateMat("WT_ArchSteel",   Hex(0xd6dce6), 0.78f, 0.85f);
        Material mFeather = GetOrCreateMat("WT_ArchFeather", Hex(0xe8362b), 0.15f, 0f);
        Material mGold    = GetOrCreateMat("WT_GoldTrim",    Hex(0xe0b030), 0.70f, 0.78f);
        Material mEye     = GetOrCreateMat("WT_ArchEye",     Hex(0x121010), 0.75f, 0f);
        Material mGlint   = GetOrCreateMat("WT_ArchGlint",   Hex(0xf8f8f8), 0.85f, 0f);

        // Kaki kokoh menapak dek (kuda-kuda pemanah)
        for (int s = -1; s <= 1; s += 2)
        {
            float lx = s * 0.12f;
            float lz = s < 0 ? 0.06f : -0.06f;
            PartCylinder("Thigh", archerRoot, mPants,   new Vector3(lx, 0.64f, lz), new Vector3(0.15f, 0.22f, 0.15f));
            PartCylinder("Shin",  archerRoot, mLeather, new Vector3(lx, 0.28f, lz), new Vector3(0.13f, 0.22f, 0.13f));
            PartCube("Boot",      archerRoot, mLeather, new Vector3(lx, 0.06f, lz + 0.05f), new Vector3(0.14f, 0.12f, 0.24f), false);
        }

        // Badan, tunik hijau penjaga, sabuk kulit, selempang dada & pelindung bahu
        PartCylinder("TunicSkirt", archerRoot, mTunic,   new Vector3(0f, 0.88f, 0f), new Vector3(0.36f, 0.14f, 0.26f));
        PartCylinder("Torso",      archerRoot, mTunic,   new Vector3(0f, 1.16f, 0f), new Vector3(0.38f, 0.24f, 0.26f));
        PartCylinder("Belt",       archerRoot, mLeather, new Vector3(0f, 0.96f, 0f), new Vector3(0.38f, 0.045f, 0.27f));
        PartCube("BeltBuckle",     archerRoot, mGold,    new Vector3(0f, 0.96f, 0.14f), new Vector3(0.07f, 0.07f, 0.03f), false);
        PartCube("ChestStrap",     archerRoot, mLeather, new Vector3(0f, 1.18f, 0.13f), new Vector3(0.065f, 0.44f, 0.03f), false, Quaternion.Euler(0f, 0f, -32f));
        PartSphere("Pauldron_L",   archerRoot, mLeather, new Vector3(-0.24f, 1.34f, 0f), new Vector3(0.18f, 0.16f, 0.18f));
        PartSphere("Pauldron_R",   archerRoot, mLeather, new Vector3( 0.24f, 1.34f, 0f), new Vector3(0.18f, 0.16f, 0.18f));

        // Jubah merah penjaga di punggung
        PartCube("GuardCloak", archerRoot, mCloak, new Vector3(0f, 0.94f, -0.17f), new Vector3(0.42f, 0.86f, 0.06f), false, Quaternion.Euler(8f, 0f, 0f));

        // Tabung Anak Panah (Quiver) miring di punggung lengkap dengan 5 anak panah berbulu
        var quiverGo = new GameObject("BackQuiver");
        quiverGo.transform.SetParent(archerRoot, false);
        quiverGo.transform.localPosition = new Vector3(0.06f, 1.16f, -0.21f);
        quiverGo.transform.localRotation = Quaternion.Euler(-8f, 0f, -24f);
        PartCylinder("QuiverBody", quiverGo.transform, mLeather, Vector3.zero, new Vector3(0.13f, 0.26f, 0.13f));
        PartCylinder("QuiverRim",  quiverGo.transform, mGold,    new Vector3(0f, 0.25f, 0f), new Vector3(0.145f, 0.025f, 0.145f));
        for (int a = 0; a < 5; a++)
        {
            float ax = (a - 2) * 0.022f;
            float az = ((a % 2) - 0.5f) * 0.024f;
            PartCylinder("QuiverShaft",   quiverGo.transform, mBow,     new Vector3(ax, 0.34f, az), new Vector3(0.018f, 0.14f, 0.018f));
            PartCube("QuiverFeather",     quiverGo.transform, mFeather, new Vector3(ax, 0.43f, az), new Vector3(0.045f, 0.08f, 0.045f), false);
        }

        // Leher, Kepala, Wajah & Tudung Ranger Penjaga
        PartCylinder("Neck", archerRoot, mSkin, new Vector3(0f, 1.44f, 0f), new Vector3(0.11f, 0.07f, 0.11f));
        PartSphere("Head",   archerRoot, mSkin, new Vector3(0f, 1.58f, 0.01f), new Vector3(0.22f, 0.25f, 0.23f));
        for (int s = -1; s <= 1; s += 2)
        {
            PartSphere("Eye",   archerRoot, mEye,   new Vector3(s * 0.044f, 1.59f, 0.112f), new Vector3(0.024f, 0.026f, 0.016f));
            PartSphere("Glint", archerRoot, mGlint, new Vector3(s * 0.040f + 0.005f, 1.598f, 0.119f), new Vector3(0.008f, 0.008f, 0.007f));
            PartCube("Brow",    archerRoot, mHair,  new Vector3(s * 0.046f, 1.622f, 0.114f), new Vector3(0.042f, 0.011f, 0.012f), false, Quaternion.Euler(0f, 0f, -s * 8f));
        }
        PartSphere("Nose", archerRoot, mSkin, new Vector3(0f, 1.565f, 0.122f), new Vector3(0.030f, 0.036f, 0.032f));
        PartSphere("Hair", archerRoot, mHair, new Vector3(0f, 1.62f, -0.02f),  new Vector3(0.235f, 0.22f, 0.23f));

        // Tudung Penjaga Rimba / Helm Ringan Penjaga Menara
        PartSphere("RangerHood",     archerRoot, mTunic, new Vector3(0f, 1.63f, -0.035f), new Vector3(0.265f, 0.26f, 0.27f));
        PartCube("HoodVisor",        archerRoot, mCloak, new Vector3(0f, 1.67f,  0.085f), new Vector3(0.24f, 0.045f, 0.11f), false, Quaternion.Euler(14f, 0f, 0f));
        PartSphere("HoodTail",       archerRoot, mTunic, new Vector3(0f, 1.54f, -0.155f), new Vector3(0.14f, 0.14f, 0.18f));
        PartCylinder("HoodCollar",   archerRoot, mCloak, new Vector3(0f, 1.40f,  0.00f),  new Vector3(0.32f, 0.055f, 0.28f));

        // ── PIVOT LENGAN MEMANAH + BUSUR LENGKUNG + ANAK PANAH SIAP LEPAS ──
        var bowPivotGo = new GameObject("BowArm_Pivot");
        bowPivotGo.transform.SetParent(archerRoot, false);
        bowPivotGo.transform.localPosition = new Vector3(0f, 1.32f, 0.04f);
        bowPivotGo.transform.localRotation = Quaternion.identity;
        bowArmPivot = bowPivotGo.transform;

        // Lengan kiri terjulur lurus ke depan (+Z) memegang gagang busur
        PartCylinder("LeftArm",  bowArmPivot, mTunic,   new Vector3(-0.16f, -0.01f, 0.26f), new Vector3(0.11f, 0.28f, 0.11f), Quaternion.Euler(90f, 12f, 0f));
        PartSphere("LeftHand",   bowArmPivot, mSkin,    new Vector3(-0.06f,  0.00f, 0.56f), new Vector3(0.095f, 0.095f, 0.095f));

        // Lengan kanan menekuk menarik tali busur dekat pipi
        PartCylinder("RightUpperArm", bowArmPivot, mTunic, new Vector3(0.24f, -0.01f, 0.08f), new Vector3(0.11f, 0.16f, 0.11f), Quaternion.Euler(78f, -22f, 0f));
        PartCylinder("RightForearm",  bowArmPivot, mSkin,  new Vector3(0.14f,  0.01f, 0.18f), new Vector3(0.095f, 0.15f, 0.095f), Quaternion.Euler(86f, 38f, 0f));
        PartSphere("RightHand",       bowArmPivot, mSkin,  new Vector3(0.03f,  0.02f, 0.21f), new Vector3(0.09f, 0.09f, 0.09f));

        // Busur Panah Lengkung (Recurve Longbow) di tangan kiri
        var bowGo = new GameObject("Guardian_Longbow");
        bowGo.transform.SetParent(bowArmPivot, false);
        bowGo.transform.localPosition = new Vector3(-0.04f, 0.01f, 0.56f);
        bowGo.transform.localRotation = Quaternion.Euler(0f, 0f, -8f);
        bowGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateRecurveBowMesh();
        bowGo.AddComponent<MeshRenderer>().sharedMaterial = mBow;

        // Gagang kulit busur
        PartCylinder("BowGrip", bowGo.transform, mLeather, new Vector3(0f, 0f, 0.14f), new Vector3(0.055f, 0.09f, 0.055f));

        // Tali busur tertarik membentuk segitiga V ke tangan kanan yang menarik (nock point)
        Vector3 topTip = new Vector3(0f,  0.64f, -0.10f);
        Vector3 botTip = new Vector3(0f, -0.64f, -0.10f);
        Vector3 nockPt = new Vector3(0.04f, 0.01f, -0.35f);
        AddThinStrut("BowString_Top", bowGo.transform, mString, topTip, nockPt, 0.012f);
        AddThinStrut("BowString_Bot", bowGo.transform, mString, botTip, nockPt, 0.012f);

        // Anak Panah terpasang (Nocked Arrow) siap melesat!
        PartCylinder("NockedArrow_Shaft",   bowArmPivot, mBow,     new Vector3(-0.01f, 0.02f, 0.54f), new Vector3(0.026f, 0.42f, 0.026f), Quaternion.Euler(90f, 0f, 0f));
        PartCube("NockedArrow_Head",        bowArmPivot, mSteel,   new Vector3(-0.01f, 0.02f, 0.96f), new Vector3(0.07f, 0.024f, 0.12f), false, Quaternion.Euler(0f, 45f, 0f));
        PartCube("NockedArrow_Fletching",   bowArmPivot, mFeather, new Vector3(-0.01f, 0.02f, 0.22f), new Vector3(0.08f, 0.07f, 0.13f), false);

        // Titik keluar tembakan anak panah (firePoint)
        var fpGo = new GameObject("Arrow_FirePoint");
        fpGo.transform.SetParent(bowArmPivot, false);
        fpGo.transform.localPosition = new Vector3(-0.01f, 0.02f, 0.98f);
        firePoint = fpGo.transform;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  HELPER GEOMETRI & ASSET PERMANEN
    // ─────────────────────────────────────────────────────────────────────────
    private static void PartCube(string name, Transform parent, Material mat, Vector3 pos, Vector3 scale, bool keepCol, Quaternion? rot = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot ?? Quaternion.identity;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!keepCol) Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    private static void PartCylinder(string name, Transform parent, Material mat, Vector3 pos, Vector3 scale, Quaternion? rot = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot ?? Quaternion.identity;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    private static void PartSphere(string name, Transform parent, Material mat, Vector3 pos, Vector3 scale)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    private static void AddThinStrut(string name, Transform parent, Material mat, Vector3 a, Vector3 b, float thickness)
    {
        Vector3 diff = b - a;
        float len = diff.magnitude;
        if (len < 0.005f) return;
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = (a + b) * 0.5f;
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, diff / len);
        go.transform.localScale = new Vector3(thickness, len * 0.5f, thickness);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    private static Mesh GetOrCreatePyramidRoofMesh()
    {
        EnsureFolder(FortMeshDir);
        string path = FortMeshDir + "/WMesh_TowerPyramidRoof.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;

        const float hw = 2.65f; // lebar atap 5.3m (menaungi dek 4.3m dengan tritisan rapi)
        const float h  = 1.92f;
        Vector3 fl = new Vector3(-hw, 0f,  hw);
        Vector3 fr = new Vector3( hw, 0f,  hw);
        Vector3 br = new Vector3( hw, 0f, -hw);
        Vector3 bl = new Vector3(-hw, 0f, -hw);
        Vector3 apex = new Vector3(0f, h, 0f);

        // Sisi terpisah (flat shaded crisp roof edges) + penutup bawah agar solid dilihat dari tanah
        Vector3[] verts =
        {
            fl, fr, apex, // depan (+Z, +Y)
            fr, br, apex, // kanan (+X, +Y)
            br, bl, apex, // belakang (-Z, +Y)
            bl, fl, apex, // kiri (-X, +Y)
            fl, bl, br, fr // bawah (-Y)
        };
        int[] tris =
        {
            0, 1, 2,
            3, 4, 5,
            6, 7, 8,
            9, 10, 11,
            12, 13, 14,
            12, 14, 15
        };

        var mesh = new Mesh { name = "WMesh_TowerPyramidRoof" };
        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        AssetDatabase.SaveAssets();
        return mesh;
    }

    private static Mesh GetOrCreateRecurveBowMesh()
    {
        EnsureFolder(FortMeshDir);
        string path = FortMeshDir + "/WMesh_RecurveBow.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;

        const int steps = 16;
        const int sides = 8;
        var verts = new List<Vector3>();
        var tris  = new List<int>();
        var centers = new Vector3[steps + 1];

        for (int i = 0; i <= steps; i++)
        {
            float u = (i / (float)steps) * 2f - 1f; // -1 bawah .. +1 atas
            float absU = Mathf.Abs(u);
            float y = u * 0.66f;
            // Kurva busur recurve elegan: gagang ke depan (+Z), lengkung belakang, ujung lentik
            float z = 0.14f - 0.28f * (absU * absU) + 0.04f * Mathf.Pow(absU, 5f);
            centers[i] = new Vector3(0f, y, z);
        }

        for (int i = 0; i <= steps; i++)
        {
            float absU = Mathf.Abs((i / (float)steps) * 2f - 1f);
            float rad = Mathf.Lerp(0.026f, 0.012f, absU);
            Vector3 tan = (i == 0 ? centers[1] - centers[0] : (i == steps ? centers[steps] - centers[steps - 1] : centers[i + 1] - centers[i - 1])).normalized;
            Vector3 sideA = Vector3.right;
            Vector3 sideB = Vector3.Cross(tan, sideA).normalized;

            for (int s = 0; s < sides; s++)
            {
                float a = (s / (float)sides) * Mathf.PI * 2f;
                verts.Add(centers[i] + (sideA * Mathf.Cos(a) + sideB * Mathf.Sin(a)) * rad);
            }
        }

        for (int i = 0; i < steps; i++)
        {
            Vector3 midCenter = (centers[i] + centers[i + 1]) * 0.5f;
            int r0 = i * sides;
            int r1 = (i + 1) * sides;
            for (int s = 0; s < sides; s++)
            {
                int sn = (s + 1) % sides;
                AddTriOutward(verts, tris, r0 + s, r0 + sn, r1 + s, midCenter);
                AddTriOutward(verts, tris, r0 + sn, r1 + sn, r1 + s, midCenter);
            }
        }

        var mesh = new Mesh { name = "WMesh_RecurveBow" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        AssetDatabase.SaveAssets();
        return mesh;
    }

    private static void AddTriOutward(List<Vector3> verts, List<int> tris, int a, int b, int c, Vector3 refCenter)
    {
        Vector3 va = verts[a], vb = verts[b], vc = verts[c];
        Vector3 n = Vector3.Cross(vb - va, vc - va);
        Vector3 triC = (va + vb + vc) * (1f / 3f);
        if (Vector3.Dot(n, triC - refCenter) >= 0f) { tris.Add(a); tris.Add(b); tris.Add(c); }
        else                                         { tris.Add(a); tris.Add(c); tris.Add(b); }
    }

    private static Material GetOrCreateMat(string key, Color color, float smooth, float metal)
    {
        EnsureFolder(FortMatDir);
        string path = FortMatDir + "/M_" + key + ".mat";
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(urpLit) { name = "M_" + key };
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != urpLit) mat.shader = urpLit;

        mat.SetColor("_BaseColor", color);
        mat.color = color;
        mat.SetFloat("_Smoothness", smooth);
        mat.SetFloat("_Metallic", metal);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material GetOrCreateEmissiveMat(string key, Color baseCol, Color emissiveCol)
    {
        Material mat = GetOrCreateMat(key, baseCol, 0.5f, 0f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", emissiveCol);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Color Hex(int rgb)
    {
        return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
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

public static partial class SceneSetupTool
{
    public static void RemovePerimeterFences()
    {
        int count = 0;
        var toRemove = new List<GameObject>();

        foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
        {
            if (go == null) continue;
            string n = go.name;

            if (n.StartsWith("EA03_Village_Fence") ||
                n == "Palisade_Wall" ||
                n == "Yard_Fence" ||
                n == "Village_Yard_Fences" ||
                n.StartsWith("Yard_"))
            {
                toRemove.Add(go);
            }
        }

        foreach (var go in toRemove)
        {
            if (go != null)
            {
                count++;
                Object.DestroyImmediate(go);
            }
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log($"[Eldara] {count} objek pagar jejer-jejer berhasil dihapus dari scene.");
    }

    [MenuItem("Eldara/Benteng/Perbarui Semua Menara Penjaga (Bisa Dinaiki)", priority = 35)]
    public static void UpgradeAllWatchtowersToClimbableMenu()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Hentikan Play Mode", "Keluar dari Play Mode terlebih dahulu sebelum memperbarui Menara Penjaga.", "OK");
            return;
        }

        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.isLoaded)
        {
            EditorUtility.DisplayDialog("Scene Tidak Terbuka", "Silakan buka SampleScene terlebih dahulu.", "OK");
            return;
        }

        // Perbarui setiap Menara Penjaga (Tower) yang ada di scene secara in-place (posisi, rotasi, dan nama tetap persis!)
        Tower[] existingTowers = Object.FindObjectsByType<Tower>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int rebuilt = 0;

        if (existingTowers != null && existingTowers.Length > 0)
        {
            var specs = new List<(string name, Vector3 pos, Quaternion rot, Transform parent, int siblingIndex)>();
            for (int i = 0; i < existingTowers.Length; i++)
            {
                if (existingTowers[i] == null) continue;
                Transform t = existingTowers[i].transform;
                specs.Add((t.name, t.position, t.rotation, t.parent, t.GetSiblingIndex()));
            }
            for (int i = 0; i < existingTowers.Length; i++)
            {
                if (existingTowers[i] != null)
                    Object.DestroyImmediate(existingTowers[i].gameObject);
            }
            for (int i = 0; i < specs.Count; i++)
            {
                var sp = specs[i];
                GameObject built = WatchtowerBuilder.BuildWatchtower(sp.pos, sp.rot, sp.parent, sp.name);
                if (built != null)
                {
                    built.transform.SetSiblingIndex(sp.siblingIndex);
                    rebuilt++;
                }
            }
        }
        else
        {
            SetupFortifications(null);
            rebuilt = 8;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log($"<color=#00FF88>✓ {rebuilt} Menara Penjaga berhasil diperbarui dengan tata letak tangga baru yang bisa dinaiki & dituruni!</color>");
        if (!Application.isBatchMode)
        {
            EditorUtility.DisplayDialog(
                "Menara Penjaga Siap Dinaiki!",
                $"{rebuilt} Menara Penjaga berhasil diperbarui:\n" +
                "- Tata letak tangga dipindahkan ke sisi luar tepi dek dengan bukaan masuk 1.28m, pijakan dek atas, & pegangan pengaman.\n" +
                "- Fitur panjat tangga aktif: jalan maju ke tangga atau tekan [E] untuk naik, gunakan W/S untuk naik-turun, dan Spasi/E untuk melepas.",
                "OK"
            );
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  7. BENTENG & PERTAHANAN (8 MENARA PELINDUNG BATU-KAYU + VILLAGER PEMANAH)
    // ─────────────────────────────────────────────────────────────────────
    static void SetupFortifications(Material slavicMat)
    {
        RemovePerimeterFences();

        GameObject towerRoot = GameObject.Find("--- TOWERS ---");
        if (towerRoot) Object.DestroyImmediate(towerRoot);

        towerRoot = new GameObject("--- TOWERS ---");

        // 8 Titik Strategis Menara Pelindung Desa (pos + rotasi Y menghadap arah pertahanan luar)
        var towerSlots = new (Vector3 pos, float yawDeg, string name)[]
        {
            // 2 Menara Kembar Gerbang Selatan (mengapit poros selatan X = +-8.0m)
            (new Vector3(-8.0f, 0f, -54f), 180f, "Tower_Gate_West"),
            (new Vector3( 8.0f, 0f, -54f), 180f, "Tower_Gate_East"),

            // 4 Menara Sudut Benteng Utama (menghadap diagonal keluar benteng)
            (new Vector3(-64f,  0f,  55f), -45f, "Tower_NorthWest"),
            (new Vector3( 62f,  0f,  50f),  45f, "Tower_NorthEast"),
            (new Vector3(-62f,  0f, -54f),-135f, "Tower_SouthWest"),
            (new Vector3( 62f,  0f, -54f), 135f, "Tower_SouthEast"),

            // 2 Menara Sayap Barat & Timur (menghadap Barat = -90° & Timur = 90°)
            (new Vector3(-91.5f, 0f, -8.5f), -90f, "Tower_WestFlank"),
            (new Vector3( 62f,   0f,  7.5f),  90f, "Tower_EastFlank"),
        };

        foreach (var (pos, yawDeg, tName) in towerSlots)
        {
            WatchtowerBuilder.BuildWatchtower(pos, Quaternion.Euler(0f, yawDeg, 0f), towerRoot.transform, tName);
        }

        // Balok Gerbang Masuk Selatan Megah menghubungkan 2 Menara Gerbang (Lega 16m)
        var gateArch = GameObject.CreatePrimitive(PrimitiveType.Cube);
        gateArch.name = "SouthGate_Crossbeam";
        gateArch.transform.SetParent(towerRoot.transform);
        gateArch.transform.position = new Vector3(0f, 4.95f, -54f);
        gateArch.transform.localScale = new Vector3(13.2f, 0.50f, 0.65f);
        ApplyColor(gateArch, new Color(0.28f, 0.17f, 0.09f));
        Object.DestroyImmediate(gateArch.GetComponent<Collider>());

        AddPorchLantern(towerRoot.transform, new Vector3(-3.8f, 4.55f, -54f), new Color(1f, 0.75f, 0.35f), 14f);
        AddPorchLantern(towerRoot.transform, new Vector3( 3.8f, 4.55f, -54f), new Color(1f, 0.75f, 0.35f), 14f);

        // Spike Traps di luar gerbang selatan (trigger murni, tidak memblokir pemain)
        var trapPositions = new Vector3[]
        {
            new Vector3(-6.5f, 0.05f, -64f),
            new Vector3( 6.5f, 0.05f, -64f),
        };

        for (int i = 0; i < trapPositions.Length; i++)
        {
            var trap = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trap.name = $"SpikeTrap_{i + 1}";
            trap.transform.SetParent(towerRoot.transform);
            trap.transform.position = trapPositions[i];
            trap.transform.localScale = new Vector3(2.5f, 0.12f, 2.5f);
            ApplyColor(trap, new Color(0.25f, 0.25f, 0.35f));
            var col = trap.GetComponent<BoxCollider>();
            if (col) col.isTrigger = true;
            trap.AddComponent<SpikeTrap>();
        }
    }
}
#endif

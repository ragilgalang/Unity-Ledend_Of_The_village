using UnityEngine;

/// <summary>
/// Pembangun Model 3D & Tekstur Bulu HD khusus SAPI (Cow):
/// - 3 Varian warna realistis: Holstein Hitam-Putih, Limousin Cokelat Mahoni, & Jersey Krem.
/// - Kurva Catmull-Rom mulus tanpa lipatan samping/benjolan tempelan, leher-kepala menerus,
///   tanduk melengkung, ambing susu, telinga berlapis, kaki ramping berkuku belah 2 (Y = 0), & ekor berumbai.
/// - Tekstur PBR 512x512 (Albedo + Normal Map) bercak organik lebar & serat rambut halus.
/// </summary>
public static partial class EldaraLivestockMeshBuilder
{
    private static LivestockRigRefs BuildCow(int variant, Transform root)
    {
        var refs = new LivestockRigRefs
        {
            colliderRadius = 0.68f,
            colliderHeight = 1.50f,
            colliderCenter = new Vector3(0f, 0.75f, 0.06f)
        };

        Color baseCoat, patchCoat, muzzleCol, innerEar, hornBase, hornTip, hoofCol;
        if (variant == 0) // Holstein Hitam-Putih Klasik
        {
            baseCoat  = new Color(0.95f, 0.94f, 0.91f);
            patchCoat = new Color(0.11f, 0.11f, 0.13f);
            muzzleCol = new Color(0.88f, 0.68f, 0.66f);
            innerEar  = new Color(0.84f, 0.56f, 0.55f);
            hornBase  = new Color(0.86f, 0.80f, 0.68f);
            hornTip   = new Color(0.20f, 0.17f, 0.15f);
            hoofCol   = new Color(0.14f, 0.12f, 0.11f);
        }
        else if (variant == 1) // Limousin / Sapi Cokelat Mahoni Realistis
        {
            baseCoat  = new Color(0.54f, 0.31f, 0.16f);
            patchCoat = new Color(0.32f, 0.17f, 0.08f);
            muzzleCol = new Color(0.78f, 0.63f, 0.52f);
            innerEar  = new Color(0.76f, 0.52f, 0.45f);
            hornBase  = new Color(0.88f, 0.82f, 0.69f);
            hornTip   = new Color(0.24f, 0.19f, 0.14f);
            hoofCol   = new Color(0.16f, 0.13f, 0.10f);
        }
        else // Jersey Krem Keemasan Belang Cokelat
        {
            baseCoat  = new Color(0.90f, 0.84f, 0.72f);
            patchCoat = new Color(0.46f, 0.26f, 0.13f);
            muzzleCol = new Color(0.84f, 0.66f, 0.60f);
            innerEar  = new Color(0.82f, 0.58f, 0.53f);
            hornBase  = new Color(0.88f, 0.83f, 0.72f);
            hornTip   = new Color(0.22f, 0.18f, 0.14f);
            hoofCol   = new Color(0.16f, 0.14f, 0.12f);
        }

        Material coatMat   = GetOrCreateCowCoatMaterial(variant, baseCoat, patchCoat);
        Material legMat    = GetOrCreateFurSolidMaterial($"Cow_Leg_v{variant}", baseCoat, 0.26f);
        Material earOutMat = GetOrCreateFurSolidMaterial($"Cow_EarOut_v{variant}", variant == 0 ? patchCoat : baseCoat, 0.24f);
        Material muzzleMat = GetOrCreateMuzzleMaterial($"Cow_Muzzle_v{variant}", muzzleCol, freckled: true, smoothness: 0.44f);
        Material earInMat  = GetOrCreateMuzzleMaterial($"Cow_EarIn_v{variant}", innerEar, freckled: false, smoothness: 0.28f);
        Material hornMat   = GetOrCreateKeratinMaterial($"Cow_Horn_v{variant}", hornBase, hornTip, smoothness: 0.56f);
        Material hoofMat   = GetOrCreateKeratinMaterial($"Cow_Hoof_v{variant}", hoofCol * 1.25f, hoofCol, smoothness: 0.62f);
        Material udderMat  = GetOrCreateMuzzleMaterial("Cow_Udder", new Color(0.93f, 0.73f, 0.72f), freckled: false, smoothness: 0.34f);
        Material eyeMat    = GetOrCreateGlossyEyeMaterial("Cow_Eye", new Color(0.22f, 0.13f, 0.06f));
        Material darkMat   = GetOrCreateSolidDetailMaterial("Cow_Dark", new Color(0.11f, 0.08f, 0.08f), 0.32f);
        Material tuftMat   = GetOrCreateFurSolidMaterial($"Cow_Tuft_v{variant}", patchCoat, 0.18f);

        // 1. BodyPivot (Y = 0.94) — Torso sapi mulus 100% tanpa benjolan & tanpa lipatan samping!
        refs.bodyPivot = MakePivot("BodyPivot", root, new Vector3(0f, 0.94f, 0f));

        Mesh bodyCoatMesh = GetOrBuildMesh("Cow_BodyHD_Coat_v2", () =>
        {
            var mb = new OrganicMeshBuilder();
            Vector3[] ctrl =
            {
                new Vector3(0f,  0.07f, -0.78f), // ujung panggul belakang (tailhead)
                new Vector3(0f,  0.09f, -0.58f), // pinggul belakang halus (rump)
                new Vector3(0f,  0.06f, -0.26f), // pinggang (loin)
                new Vector3(0f,  0.03f,  0.06f), // rusuk & perut tengah dalam (barrel)
                new Vector3(0f,  0.06f,  0.40f), // bahu & dada bidang (withers & chest)
                new Vector3(0f,  0.08f,  0.64f), // dada depan
                new Vector3(0f,  0.08f,  0.76f)  // pangkal leher menyatu mulus
            };
            float[] rx = { 0.16f, 0.30f, 0.33f, 0.36f, 0.31f, 0.26f, 0.19f };
            float[] ry = { 0.17f, 0.30f, 0.35f, 0.38f, 0.36f, 0.31f, 0.23f };
            mb.AddSmoothCatmullLoft(ctrl, rx, ry, samples: 38, radialSegs: 32, uvScaleU: 1f, uvScaleV: 1f,
                crossSectionMod: (ang, t, rX, rY) =>
                {
                    // Kontur sapi mulus C-infinity: punggung agak rata elegan, perut membulat penuh, nol garis patahan!
                    float sa = Mathf.Sin(ang);
                    float ca = Mathf.Cos(ang);
                    float topBlend   = SmoothStep(0.15f, 0.95f, sa);
                    float topFlat    = Mathf.Lerp(1.0f, 0.93f, topBlend);
                    float botBlend   = SmoothStep(-0.10f, -0.95f, sa);
                    float bellyCurve = 1f + 0.08f * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * botBlend;
                    float sideTaper  = Mathf.Lerp(0.95f, 1.02f, SmoothStep(-0.75f, 0.55f, sa));
                    return new Vector2(ca * rX * sideTaper, sa * rY * topFlat * bellyCurve);
                });
            return mb.ToMesh();
        });
        AttachMesh("BodyMesh", refs.bodyPivot, bodyCoatMesh, coatMat);

        Mesh udderMesh = GetOrBuildMesh("Cow_UdderHD_v2", () =>
        {
            var mb = new OrganicMeshBuilder();
            mb.AddSculptedEllipsoid(new Vector3(0f, -0.32f, -0.26f), Quaternion.Euler(-4f, 0f, 0f),
                new Vector3(0.135f, 0.095f, 0.155f), 14, 18);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 t0 = new Vector3(sx * 0.054f, -0.38f, -0.26f + sz * 0.052f);
                    mb.AddSmoothCatmullLoft(new[] { t0, t0 + new Vector3(0f, -0.028f, 0f), t0 + new Vector3(0f, -0.060f, 0f) },
                        new[] { 0.019f, 0.016f, 0.011f }, new[] { 0.019f, 0.016f, 0.011f }, 8, 10, 1f, 1f);
                }
            return mb.ToMesh();
        });
        AttachMesh("UdderMesh", refs.bodyPivot, udderMesh, udderMat);

        // 2. HeadPivot — SATU kurva Catmull-Rom menerus dari dalam dada -> leher -> dahi -> batang hidung!
        //    Memakai material coatMat seragam agar tidak ada sambungan hitam terpotong di leher.
        refs.headPivot = MakePivot("HeadPivot", refs.bodyPivot, new Vector3(0f, 0.10f, 0.62f));

        Mesh cowNeckSkull = GetOrBuildMesh("Cow_HeadHD_Coat_v2", () =>
        {
            var mb = new OrganicMeshBuilder();
            Vector3[] neckHead =
            {
                new Vector3(0f, -0.04f, -0.18f), // masuk dalam dada -> anti bolong saat merumput!
                new Vector3(0f,  0.03f,  0.02f), // pangkal leher berotot
                new Vector3(0f,  0.14f,  0.22f), // leher atas elegan
                new Vector3(0f,  0.24f,  0.37f), // tengkuk & ubun-ubun (poll)
                new Vector3(0f,  0.22f,  0.50f), // dahi lebar (forehead)
                new Vector3(0f,  0.16f,  0.63f), // batang hidung (nasal bridge)
                new Vector3(0f,  0.10f,  0.75f)  // pangkal moncong
            };
            float[] nhRx = { 0.21f, 0.185f, 0.145f, 0.148f, 0.155f, 0.118f, 0.106f };
            float[] nhRy = { 0.25f, 0.215f, 0.175f, 0.155f, 0.152f, 0.114f, 0.095f };
            mb.AddSmoothCatmullLoft(neckHead, nhRx, nhRy, samples: 36, radialSegs: 28, uvScaleU: 1f, uvScaleV: 1f,
                crossSectionMod: (ang, t, rX, rY) =>
                {
                    // Dahi sedikit rata halus & rahang bawah rapi tanpa benjolan pipi
                    float sa = Mathf.Sin(ang);
                    float ca = Mathf.Cos(ang);
                    float browFlat = Mathf.Lerp(1.0f, 0.94f, SmoothStep(0.35f, 0.95f, sa) * SmoothStep(0.45f, 0.85f, t));
                    return new Vector2(ca * rX, sa * rY * browFlat);
                });
            return mb.ToMesh();
        });
        AttachMesh("HeadCoatMesh", refs.headPivot, cowNeckSkull, coatMat);

        // Moncong lembut lembap khas sapi (proporsional rapi di ujung batang hidung)
        Mesh cowMuzzleMesh = GetOrBuildMesh("Cow_HeadHD_Muzzle_v2", () =>
        {
            var mb = new OrganicMeshBuilder();
            mb.AddSculptedEllipsoid(new Vector3(0f, 0.088f, 0.785f), Quaternion.Euler(14f, 0f, 0f),
                new Vector3(0.122f, 0.092f, 0.095f), 18, 22,
                localDeform: p => new Vector3(p.x * (1f + 0.08f * Mathf.Clamp01(p.z * 7f)), p.y, p.z));
            mb.AddSculptedEllipsoid(new Vector3(0f, 0.015f, 0.755f), Quaternion.Euler(6f, 0f, 0f),
                new Vector3(0.082f, 0.042f, 0.078f), 12, 14);
            return mb.ToMesh();
        });
        AttachMesh("MuzzleMesh", refs.headPivot, cowMuzzleMesh, muzzleMat);

        Mesh cowNostrils = GetOrBuildMesh("Cow_HeadHD_Nostrils_v2", () =>
        {
            var mb = new OrganicMeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                mb.AddSculptedEllipsoid(new Vector3(s * 0.056f, 0.098f, 0.865f), Quaternion.Euler(10f, s * 22f, s * -16f),
                    new Vector3(0.025f, 0.018f, 0.012f), 10, 12);
                // Kelopak mata halus agar mata terlihat jelas & ekspresif pada sapi berwarna terang maupun gelap
                mb.AddSculptedEllipsoid(new Vector3(s * 0.128f, 0.233f, 0.517f), Quaternion.identity,
                    new Vector3(0.034f, 0.035f, 0.035f), 10, 12);
            }
            // Garis senyum mulut halus
            mb.AddSmoothCatmullLoft(
                new[] { new Vector3(-0.064f, 0.044f, 0.822f), new Vector3(0f, 0.036f, 0.862f), new Vector3(0.064f, 0.044f, 0.822f) },
                new[] { 0.007f, 0.009f, 0.007f }, new[] { 0.007f, 0.009f, 0.007f }, 12, 8, 1f, 1f);
            return mb.ToMesh();
        });
        AttachMesh("NostrilsMesh", refs.headPivot, cowNostrils, darkMat);

        // Tanduk melengkung elegan halus (proporsional alami di atas ubun-ubun)
        Mesh cowHorns = GetOrBuildMesh("Cow_HeadHD_Horns_v2", () =>
        {
            var mb = new OrganicMeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3[] horn =
                {
                    new Vector3(s * 0.095f, 0.340f, 0.390f),
                    new Vector3(s * 0.190f, 0.385f, 0.415f),
                    new Vector3(s * 0.255f, 0.455f, 0.460f),
                    new Vector3(s * 0.245f, 0.535f, 0.505f)
                };
                mb.AddSmoothCatmullLoft(horn, new[] { 0.038f, 0.030f, 0.019f, 0.005f }, new[] { 0.038f, 0.030f, 0.019f, 0.005f }, 18, 16, 1f, 2f);
            }
            return mb.ToMesh();
        });
        AttachMesh("HornsMesh", refs.headPivot, cowHorns, hornMat);

        // Mata berkilau HD terbuka jelas di pelipis dahi (tidak tertutup benjolan pipi!)
        Mesh cowEyes = GetOrBuildMesh("Cow_EyesHD_v2", () => BuildGlossyEyePair(new Vector3(0.135f, 0.232f, 0.520f), 0.032f));
        AttachMesh("EyesMesh", refs.headPivot, cowEyes, eyeMat);

        // Telinga cekung berlapis luar-dalam di bawah pangkal tanduk
        refs.earL = MakePivot("EarL", refs.headPivot, new Vector3(-0.138f, 0.268f, 0.39f));
        refs.earR = MakePivot("EarR", refs.headPivot, new Vector3( 0.138f, 0.268f, 0.39f));
        AttachMesh("Outer", refs.earL, GetOrBuildMesh("Cow_EarL_Out_v2", () => BuildSculptedEarOuter(-1f, 0.21f, 0.088f, 0.025f, 2f)), earOutMat);
        AttachMesh("Inner", refs.earL, GetOrBuildMesh("Cow_EarL_In_v2",  () => BuildSculptedEarInner(-1f, 0.17f, 0.058f, 0.012f, 2f)), earInMat);
        AttachMesh("Outer", refs.earR, GetOrBuildMesh("Cow_EarR_Out_v2", () => BuildSculptedEarOuter( 1f, 0.21f, 0.088f, 0.025f, 2f)), earOutMat);
        AttachMesh("Inner", refs.earR, GetOrBuildMesh("Cow_EarR_In_v2",  () => BuildSculptedEarInner( 1f, 0.17f, 0.058f, 0.012f, 2f)), earInMat);

        // 3. Empat Kaki Sapi Ramping & Anatomis (poros Y = 0.80 masuk rapi ke dalam dada & pinggul, kuku di Y = 0!)
        Mesh frontLegCoat  = GetOrBuildMesh("Cow_FrontLegHD_Coat_v2", () => BuildAnatomicalQuadrupedLegCoat(0.80f, 0.084f, 0.050f, 0.039f, isHind: false));
        Mesh backLegCoat   = GetOrBuildMesh("Cow_BackLegHD_Coat_v2",  () => BuildAnatomicalQuadrupedLegCoat(0.80f, 0.095f, 0.053f, 0.040f, isHind: true));
        Mesh cowClovenHoof = GetOrBuildMesh("Cow_ClovenHoofHD_v2",    () => BuildClovenHoof(0.80f, 0.050f, 0.072f, 0.068f));

        refs.legFL = MakePivot("LegFL", root, new Vector3(-0.175f, 0.80f,  0.43f));
        refs.legFR = MakePivot("LegFR", root, new Vector3( 0.175f, 0.80f,  0.43f));
        refs.legBL = MakePivot("LegBL", root, new Vector3(-0.175f, 0.80f, -0.48f));
        refs.legBR = MakePivot("LegBR", root, new Vector3( 0.175f, 0.80f, -0.48f));

        AttachMesh("LegCoat", refs.legFL, frontLegCoat, legMat); AttachMesh("Hoof", refs.legFL, cowClovenHoof, hoofMat);
        AttachMesh("LegCoat", refs.legFR, frontLegCoat, legMat); AttachMesh("Hoof", refs.legFR, cowClovenHoof, hoofMat);
        AttachMesh("LegCoat", refs.legBL, backLegCoat,  legMat); AttachMesh("Hoof", refs.legBL, cowClovenHoof, hoofMat);
        AttachMesh("LegCoat", refs.legBR, backLegCoat,  legMat); AttachMesh("Hoof", refs.legBR, cowClovenHoof, hoofMat);

        // 4. Ekor Sapi berumbai halus
        refs.tailPivot = MakePivot("TailPivot", refs.bodyPivot, new Vector3(0f, 0.06f, -0.76f));
        Mesh tailStem = GetOrBuildMesh("Cow_TailHD_Stem_v2", () =>
        {
            var mb = new OrganicMeshBuilder();
            Vector3[] t = { Vector3.zero, new Vector3(0f, -0.16f, -0.06f), new Vector3(0f, -0.38f, -0.08f), new Vector3(0f, -0.58f, -0.07f) };
            mb.AddSmoothCatmullLoft(t, new[] { 0.032f, 0.022f, 0.017f, 0.013f }, new[] { 0.032f, 0.022f, 0.017f, 0.013f }, 16, 12, 1f, 2f);
            return mb.ToMesh();
        });
        Mesh tailTuft = GetOrBuildMesh("Cow_TailHD_Tuft_v2", () =>
        {
            var mb = new OrganicMeshBuilder();
            mb.AddSculptedEllipsoid(new Vector3(0f, -0.65f, -0.07f), Quaternion.identity, new Vector3(0.048f, 0.108f, 0.048f), 14, 16,
                localDeform: p => new Vector3(p.x * Mathf.Lerp(1.1f, 0.45f, Mathf.Clamp01((-p.y + 0.10f) / 0.20f)), p.y, p.z * Mathf.Lerp(1.1f, 0.45f, Mathf.Clamp01((-p.y + 0.10f) / 0.20f))));
            return mb.ToMesh();
        });
        AttachMesh("Stem", refs.tailPivot, tailStem, legMat);
        AttachMesh("Tuft", refs.tailPivot, tailTuft, tuftMat);

        refs.renderers = root.GetComponentsInChildren<Renderer>(true);
        return refs;
    }

    private static Material GetOrCreateCowCoatMaterial(int seed, Color baseCol, Color patchCol)
    {
        string key = $"CowCoat_v2_{seed}";
        if (MatCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int S = 256;
        var albedoPx = new Color[S * S];
        var height   = new float[S * S];

        for (int y = 0; y < S; y++)
        {
            float v = y / (float)S;
            for (int x = 0; x < S; x++)
            {
                float u = x / (float)S;

                // Bercak organik lebar & tidak berulang khas sapi perah asli (1x wrap penuh di seluruh tubuh!)
                int salt = seed * 17 + 5;
                float warpX = (TileNoise(u * 3f, v * 3f, 3f, 3f, salt + 1) - 0.5f) * 0.24f;
                float warpY = (TileNoise(u * 3f, v * 3f, 3f, 3f, salt + 2) - 0.5f) * 0.24f;
                float patchN = TileNoise((u + warpX) * 3f, (v + warpY) * 3f, 3f, 3f, salt + 3) * 0.76f
                             + TileNoise((u + warpX) * 6f, (v + warpY) * 6f, 6f, 6f, salt + 4) * 0.24f;

                // Serat rambut sapi halus searah tubuh (anisotropic fur strands tajam 512px)
                float strand1 = TileNoise(u * 96f, v * 28f, 96f, 28f, salt + 7);
                float strand2 = TileNoise(u * 180f, v * 48f, 180f, 48f, salt + 9);
                float fur = strand1 * 0.62f + strand2 * 0.38f;

                float thresh = (seed % 3 == 1) ? 0.65f : ((seed % 3 == 2) ? 0.55f : 0.52f);
                float spotMask = SmoothStep(thresh - 0.032f, thresh + 0.032f, patchN + (fur - 0.5f) * 0.045f);

                Color c = Color.Lerp(baseCol, patchCol, spotMask);
                float strandShade = Mathf.Lerp(0.92f, 1.06f, fur);
                albedoPx[y * S + x] = ClampColor(c * strandShade);
                height[y * S + x] = fur * 0.78f + spotMask * 0.08f;
            }
        }

        return CreatePbrMaterial(key, BuildTex(albedoPx, S, false), BuildNormalTex(height, S, 1.8f), smoothness: 0.28f, bumpScale: 0.42f);
    }
}

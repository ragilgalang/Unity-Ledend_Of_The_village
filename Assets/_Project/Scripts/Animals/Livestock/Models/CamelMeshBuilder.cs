using UnityEngine;

/// <summary>
/// Pembangun Model 3D &amp; Tekstur Bulu HD khusus UNTA GURUN (Dromedary Camel):
/// - 3 Varian warna realistis padang pasir: Pasir Emas, Karamel Sahara, &amp; Krim Oasis.
/// - Anatomi Catmull-Rom mulus: punggung berpunuk tunggal ikonik, leher melengkung huruf-S elegan,
///   kepala memanjang dengan alis pelindung matahari, mata besar berkilau, hidung celah gurun,
///   telinga kecil membulat, 4 kaki jenjang bertelapak bantalan pasir lebar (Y = 0), &amp; ekor berumbai.
/// - Tekstur PBR 256x256 (Albedo + Normal Map) bulu pendek bergelombang lembut khas unta gurun.
/// </summary>
public static partial class EldaraLivestockMeshBuilder
{
    private static LivestockRigRefs BuildCamel(int variant, Transform root)
    {
        var refs = new LivestockRigRefs
        {
            colliderRadius = 0.78f,
            colliderHeight = 2.18f,
            colliderCenter = new Vector3(0f, 1.09f, 0.08f)
        };

        Color baseCoat, crestCoat, bellyCoat, muzzleCol, innerEar, padCol;
        if (variant == 0) // Pasir Emas Gurun
        {
            baseCoat  = new Color(0.84f, 0.69f, 0.46f);
            crestCoat = new Color(0.64f, 0.47f, 0.27f);
            bellyCoat = new Color(0.90f, 0.79f, 0.59f);
            muzzleCol = new Color(0.64f, 0.52f, 0.38f);
            innerEar  = new Color(0.76f, 0.58f, 0.46f);
            padCol    = new Color(0.32f, 0.26f, 0.20f);
        }
        else if (variant == 1) // Karamel Sahara
        {
            baseCoat  = new Color(0.72f, 0.50f, 0.30f);
            crestCoat = new Color(0.47f, 0.30f, 0.16f);
            bellyCoat = new Color(0.82f, 0.64f, 0.44f);
            muzzleCol = new Color(0.54f, 0.39f, 0.27f);
            innerEar  = new Color(0.68f, 0.48f, 0.36f);
            padCol    = new Color(0.28f, 0.22f, 0.16f);
        }
        else // Krim Oasis
        {
            baseCoat  = new Color(0.90f, 0.83f, 0.68f);
            crestCoat = new Color(0.72f, 0.60f, 0.42f);
            bellyCoat = new Color(0.95f, 0.90f, 0.78f);
            muzzleCol = new Color(0.72f, 0.63f, 0.50f);
            innerEar  = new Color(0.82f, 0.66f, 0.56f);
            padCol    = new Color(0.36f, 0.30f, 0.24f);
        }

        Material coatMat   = GetOrCreateCamelCoatMaterial(variant, baseCoat, crestCoat, bellyCoat);
        Material humpMat   = GetOrCreateFurSolidMaterial($"Camel_Hump_v{variant}", Color.Lerp(baseCoat, crestCoat, 0.55f), 0.18f);
        Material legMat    = GetOrCreateFurSolidMaterial($"Camel_Leg_v{variant}", Color.Lerp(baseCoat, bellyCoat, 0.35f), 0.24f);
        Material earOutMat = GetOrCreateFurSolidMaterial($"Camel_EarOut_v{variant}", crestCoat, 0.22f);
        Material earInMat  = GetOrCreateMuzzleMaterial($"Camel_EarIn_v{variant}", innerEar, freckled: false, smoothness: 0.26f);
        Material muzzleMat = GetOrCreateMuzzleMaterial($"Camel_Muzzle_v{variant}", muzzleCol, freckled: true, smoothness: 0.36f);
        Material padMat    = GetOrCreateKeratinMaterial($"Camel_Pad_v{variant}", padCol * 1.25f, padCol, smoothness: 0.38f);
        Material eyeMat    = GetOrCreateGlossyEyeMaterial("Camel_Eye", new Color(0.18f, 0.11f, 0.05f));
        Material darkMat   = GetOrCreateSolidDetailMaterial("Camel_Dark", new Color(0.12f, 0.09f, 0.07f), 0.28f);
        Material tuftMat   = GetOrCreateFurSolidMaterial($"Camel_Tuft_v{variant}", crestCoat * 0.78f, 0.16f);

        // 1. BodyPivot (Y = 1.38m) — Tubuh tinggi gagah dengan pinggang ramping & punuk tunggal ikonik!
        refs.bodyPivot = MakePivot("BodyPivot", root, new Vector3(0f, 1.38f, 0f));

        Mesh bodyCoatMesh = GetOrBuildMesh("Camel_BodyHD_Coat_v1", () =>
        {
            var mb = new OrganicMeshBuilder();
            Vector3[] ctrl =
            {
                new Vector3(0f,  0.10f, -0.84f), // ujung panggul belakang
                new Vector3(0f,  0.14f, -0.60f), // pinggul belakang miring alami
                new Vector3(0f,  0.16f, -0.26f), // pinggang ramping
                new Vector3(0f,  0.12f,  0.08f), // rusuk & perut tengah
                new Vector3(0f,  0.08f,  0.42f), // dada dalam & bahu bidang
                new Vector3(0f,  0.05f,  0.66f), // dada depan
                new Vector3(0f,  0.02f,  0.79f)  // pangkal leher bawah
            };
            float[] rx = { 0.15f, 0.28f, 0.30f, 0.38f, 0.34f, 0.26f, 0.18f };
            float[] ry = { 0.17f, 0.29f, 0.32f, 0.42f, 0.40f, 0.32f, 0.23f };
            mb.AddSmoothCatmullLoft(ctrl, rx, ry, samples: 38, radialSegs: 32, uvScaleU: 1f, uvScaleV: 1f,
                crossSectionMod: (ang, t, rX, rY) =>
                {
                    float sa = Mathf.Sin(ang);
                    float ca = Mathf.Cos(ang);
                    // Punggung agak meruncing halus ke arah punuk, perut sedikit naik di pinggang belakang
                    float crestRidge = 1f + 0.10f * SmoothStep(0.35f, 1.0f, sa) * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                    float bellyTuck  = Mathf.Lerp(1.0f, 0.86f, SmoothStep(-0.20f, -0.95f, sa) * (1f - SmoothStep(0.15f, 0.55f, t)));
                    return new Vector2(ca * rX, sa * rY * crestRidge * bellyTuck);
                });
            return mb.ToMesh();
        });
        AttachMesh("BodyMesh", refs.bodyPivot, bodyCoatMesh, coatMat);

        // Punuk tunggal (Dromedary Hump) berbulu lebat menyatu mulus di puncak punggung
        Mesh humpMesh = GetOrBuildMesh("Camel_HumpHD_v1", () =>
        {
            var mb = new OrganicMeshBuilder();
            mb.AddSculptedEllipsoid(
                new Vector3(0f, 0.46f, 0.00f),
                Quaternion.Euler(-4f, 0f, 0f),
                new Vector3(0.28f, 0.42f, 0.44f),
                20, 24,
                localDeform: p =>
                {
                    // Bentuk punuk agak meruncing lembut ke puncak dengan dasar melebar memeluk punggung
                    float hT = Mathf.Clamp01((p.y + 0.42f) / 0.84f);
                    float pinch = Mathf.Lerp(1.12f, 0.62f, hT * hT);
                    return new Vector3(p.x * pinch, p.y, p.z * Mathf.Lerp(1.08f, 0.72f, hT * hT));
                });
            // Bantalan dada (pedestal / chest callosity) di bawah dada depan
            mb.AddSculptedEllipsoid(
                new Vector3(0f, -0.32f, 0.42f),
                Quaternion.Euler(10f, 0f, 0f),
                new Vector3(0.14f, 0.08f, 0.17f),
                12, 14);
            return mb.ToMesh();
        });
        AttachMesh("HumpMesh", refs.bodyPivot, humpMesh, humpMat);

        // 2. HeadPivot — Leher Unta melengkung huruf-S panjang & kepala anggun!
        refs.headPivot = MakePivot("HeadPivot", refs.bodyPivot, new Vector3(0f, 0.04f, 0.64f));

        Mesh camelNeckSkull = GetOrBuildMesh("Camel_NeckHeadHD_v1", () =>
        {
            var mb = new OrganicMeshBuilder();
            Vector3[] neckHead =
            {
                new Vector3(0f, -0.04f, -0.18f), // masuk dalam dada -> anti bolong!
                new Vector3(0f, -0.14f,  0.10f), // lekuk bawah leher-S khas unta
                new Vector3(0f, -0.02f,  0.34f), // leher tengah naik elegan
                new Vector3(0f,  0.30f,  0.48f), // leher atas jenjang
                new Vector3(0f,  0.64f,  0.54f), // tengkuk & rahang belakang
                new Vector3(0f,  0.76f,  0.66f), // dahi & pelipis
                new Vector3(0f,  0.71f,  0.84f), // batang hidung memanjang
                new Vector3(0f,  0.63f,  1.00f)  // pangkal moncong unta
            };
            float[] rx = { 0.19f, 0.155f, 0.125f, 0.115f, 0.128f, 0.138f, 0.102f, 0.092f };
            float[] ry = { 0.23f, 0.185f, 0.150f, 0.135f, 0.145f, 0.142f, 0.112f, 0.096f };
            mb.AddSmoothCatmullLoft(neckHead, rx, ry, samples: 44, radialSegs: 26, uvScaleU: 1f, uvScaleV: 1.4f,
                crossSectionMod: (ang, t, rX, rY) =>
                {
                    float sa = Mathf.Sin(ang);
                    float ca = Mathf.Cos(ang);
                    // Sedikit surai tenggorokan (throat ruff) di sisi bawah leher
                    float throatMane = 1f + 0.18f * SmoothStep(-0.35f, -0.95f, sa) * SmoothStep(0.15f, 0.55f, t) * (1f - SmoothStep(0.55f, 0.80f, t));
                    return new Vector2(ca * rX, sa * rY * throatMane);
                });
            return mb.ToMesh();
        });
        AttachMesh("NeckHeadMesh", refs.headPivot, camelNeckSkull, coatMat);

        // Moncong lembut belah khas unta + bibir bawah menggantung santai
        Mesh camelMuzzle = GetOrBuildMesh("Camel_MuzzleHD_v1", () =>
        {
            var mb = new OrganicMeshBuilder();
            mb.AddSculptedEllipsoid(new Vector3(0f, 0.625f, 1.035f), Quaternion.Euler(12f, 0f, 0f),
                new Vector3(0.098f, 0.086f, 0.105f), 16, 20);
            mb.AddSculptedEllipsoid(new Vector3(0f, 0.552f, 1.010f), Quaternion.Euler(4f, 0f, 0f),
                new Vector3(0.072f, 0.044f, 0.085f), 12, 14);
            return mb.ToMesh();
        });
        AttachMesh("MuzzleMesh", refs.headPivot, camelMuzzle, muzzleMat);

        // Kelopak pelindung pasir, lubang hidung celah, & garis bibir
        Mesh camelDetails = GetOrBuildMesh("Camel_FaceDetailsHD_v1", () =>
        {
            var mb = new OrganicMeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                // Lubang hidung celah miring khas unta
                mb.AddSculptedEllipsoid(new Vector3(s * 0.056f, 0.655f, 1.095f), Quaternion.Euler(8f, s * 28f, s * -22f),
                    new Vector3(0.026f, 0.011f, 0.012f), 10, 12);
                // Alis & kelopak mata tebal pelindung badai pasir
                mb.AddSculptedEllipsoid(new Vector3(s * 0.122f, 0.785f, 0.710f), Quaternion.Euler(0f, 0f, s * -10f),
                    new Vector3(0.038f, 0.026f, 0.046f), 10, 12);
            }
            // Garis senyum bibir unta
            mb.AddSmoothCatmullLoft(
                new[] { new Vector3(-0.068f, 0.592f, 1.055f), new Vector3(0f, 0.580f, 1.110f), new Vector3(0.068f, 0.592f, 1.055f) },
                new[] { 0.008f, 0.010f, 0.008f }, new[] { 0.008f, 0.010f, 0.008f }, 12, 8, 1f, 1f);
            return mb.ToMesh();
        });
        AttachMesh("FaceDetailsMesh", refs.headPivot, camelDetails, darkMat);

        // Mata gelap besar berkilau khas unta
        Mesh camelEyes = GetOrBuildMesh("Camel_EyesHD_v1", () => BuildGlossyEyePair(new Vector3(0.124f, 0.760f, 0.715f), 0.032f));
        AttachMesh("EyesMesh", refs.headPivot, camelEyes, eyeMat);

        // Telinga kecil membulat di belakang dahi
        refs.earL = MakePivot("EarL", refs.headPivot, new Vector3(-0.105f, 0.815f, 0.565f));
        refs.earR = MakePivot("EarR", refs.headPivot, new Vector3( 0.105f, 0.815f, 0.565f));
        AttachMesh("Outer", refs.earL, GetOrBuildMesh("Camel_EarL_Out_v1", () => BuildSculptedEarOuter(-1f, 0.135f, 0.072f, 0.024f, 18f)), earOutMat);
        AttachMesh("Inner", refs.earL, GetOrBuildMesh("Camel_EarL_In_v1",  () => BuildSculptedEarInner(-1f, 0.105f, 0.048f, 0.012f, 18f)), earInMat);
        AttachMesh("Outer", refs.earR, GetOrBuildMesh("Camel_EarR_Out_v1", () => BuildSculptedEarOuter( 1f, 0.135f, 0.072f, 0.024f, 18f)), earOutMat);
        AttachMesh("Inner", refs.earR, GetOrBuildMesh("Camel_EarR_In_v1",  () => BuildSculptedEarInner( 1f, 0.105f, 0.048f, 0.012f, 18f)), earInMat);

        // 3. Empat Kaki Jenjang Unta (poros Y = 1.18m, telapak bantalan lebar berdiri mantap di Y = 0!)
        Mesh frontLegCoat = GetOrBuildMesh("Camel_FrontLegHD_Coat_v1", () => BuildAnatomicalQuadrupedLegCoat(1.18f, 0.090f, 0.052f, 0.040f, isHind: false));
        Mesh backLegCoat  = GetOrBuildMesh("Camel_BackLegHD_Coat_v1",  () => BuildAnatomicalQuadrupedLegCoat(1.18f, 0.102f, 0.055f, 0.041f, isHind: true));
        Mesh camelFootPad = GetOrBuildMesh("Camel_FootPadHD_v1",       () => BuildCamelFootPad(1.18f));

        refs.legFL = MakePivot("LegFL", root, new Vector3(-0.205f, 1.18f,  0.46f));
        refs.legFR = MakePivot("LegFR", root, new Vector3( 0.205f, 1.18f,  0.46f));
        refs.legBL = MakePivot("LegBL", root, new Vector3(-0.205f, 1.18f, -0.52f));
        refs.legBR = MakePivot("LegBR", root, new Vector3( 0.205f, 1.18f, -0.52f));

        AttachMesh("LegCoat", refs.legFL, frontLegCoat, legMat); AttachMesh("FootPad", refs.legFL, camelFootPad, padMat);
        AttachMesh("LegCoat", refs.legFR, frontLegCoat, legMat); AttachMesh("FootPad", refs.legFR, camelFootPad, padMat);
        AttachMesh("LegCoat", refs.legBL, backLegCoat,  legMat); AttachMesh("FootPad", refs.legBL, camelFootPad, padMat);
        AttachMesh("LegCoat", refs.legBR, backLegCoat,  legMat); AttachMesh("FootPad", refs.legBR, camelFootPad, padMat);

        // 4. Ekor Unta dengan jumbai gelap
        refs.tailPivot = MakePivot("TailPivot", refs.bodyPivot, new Vector3(0f, 0.11f, -0.82f));
        Mesh tailStem = GetOrBuildMesh("Camel_TailHD_Stem_v1", () =>
        {
            var mb = new OrganicMeshBuilder();
            Vector3[] t = { Vector3.zero, new Vector3(0f, -0.18f, -0.05f), new Vector3(0f, -0.40f, -0.07f), new Vector3(0f, -0.56f, -0.06f) };
            mb.AddSmoothCatmullLoft(t, new[] { 0.032f, 0.023f, 0.018f, 0.014f }, new[] { 0.032f, 0.023f, 0.018f, 0.014f }, 14, 12, 1f, 2f);
            return mb.ToMesh();
        });
        Mesh tailTuft = GetOrBuildMesh("Camel_TailHD_Tuft_v1", () =>
        {
            var mb = new OrganicMeshBuilder();
            mb.AddSculptedEllipsoid(new Vector3(0f, -0.63f, -0.06f), Quaternion.identity, new Vector3(0.048f, 0.115f, 0.048f), 12, 14);
            return mb.ToMesh();
        });
        AttachMesh("Stem", refs.tailPivot, tailStem, legMat);
        AttachMesh("Tuft", refs.tailPivot, tailTuft, tuftMat);

        refs.renderers = root.GetComponentsInChildren<Renderer>(true);
        return refs;
    }

    private static Mesh BuildCamelFootPad(float legLength)
    {
        var mb = new OrganicMeshBuilder();
        float padY = -legLength + 0.042f;
        // Telapak bantalan pasir lebar 2 jari khas unta (anti tenggelam di pasir!)
        for (int s = -1; s <= 1; s += 2)
        {
            mb.AddSculptedEllipsoid(
                new Vector3(s * 0.040f, padY, 0.028f),
                Quaternion.Euler(0f, s * 10f, 0f),
                new Vector3(0.046f, 0.042f, 0.078f),
                12, 14);
        }
        mb.AddSculptedEllipsoid(new Vector3(0f, padY + 0.018f, 0.005f), Quaternion.identity, new Vector3(0.068f, 0.042f, 0.065f), 10, 12);
        return mb.ToMesh();
    }

    private static Material GetOrCreateCamelCoatMaterial(int seed, Color baseCol, Color crestCol, Color bellyCol)
    {
        string key = $"CamelCoat_v1_{seed}";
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
                int salt = seed * 31 + 19;

                float wave  = TileNoise(u * 16f, v * 10f, 16f, 10f, salt + 1);
                float wool1 = TileNoise(u * 68f, v * 34f, 68f, 34f, salt + 3);
                float wool2 = TileNoise(u * 136f, v * 64f, 136f, 64f, salt + 5);
                float fur   = wool1 * 0.60f + wool2 * 0.40f;

                // Gradasi lembut antara punggung lebih gelap & perut lebih terang
                float dorsalT = Mathf.Clamp01(Mathf.Sin(u * Mathf.PI) * 0.65f + wave * 0.35f);
                Color c = Color.Lerp(bellyCol, baseCol, SmoothStep(0.15f, 0.65f, dorsalT));
                c = Color.Lerp(c, crestCol, SmoothStep(0.62f, 0.96f, dorsalT) * 0.55f);

                float shade = Mathf.Lerp(0.91f, 1.07f, fur);
                albedoPx[y * S + x] = ClampColor(c * shade);
                height[y * S + x]   = fur * 0.75f + wave * 0.25f;
            }
        }

        return CreatePbrMaterial(key, BuildTex(albedoPx, S, false), BuildNormalTex(height, S, 1.9f), smoothness: 0.20f, bumpScale: 0.46f);
    }
}

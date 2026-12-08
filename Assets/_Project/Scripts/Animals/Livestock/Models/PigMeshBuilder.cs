using UnityEngine;

/// <summary>
/// Pembangun Model 3D & Tekstur Kulit HD khusus BABI (Pig):
/// - 3 Varian warna kulit: Merah Muda Klasik, Belang Hitam-Pink, & Cokelat Hutan.
/// - Tubuh membulat mulus (kontur SmoothStep tanpa lipatan), moncong oval datar + 2 lubang hidung,
///   telinga lemas miring ke depan, kaki pendek berkuku belah 2 (Y = 0), serta ekor melingkar spiral 3D.
/// - Tekstur PBR 512x512 kulit berpori & bulu halus + Normal Map.
/// </summary>
public static partial class EldaraLivestockMeshBuilder
{
    private static LivestockRigRefs BuildPig(int variant, Transform root)
    {
        var refs = new LivestockRigRefs
        {
            colliderRadius = 0.52f,
            colliderHeight = 0.90f,
            colliderCenter = new Vector3(0f, 0.45f, 0.02f)
        };

        Color hideCol, spotCol, snoutCol, hoofCol;
        if (variant == 0)
        {
            hideCol  = new Color(0.95f, 0.69f, 0.67f);
            spotCol  = new Color(0.89f, 0.60f, 0.58f);
            snoutCol = new Color(0.96f, 0.57f, 0.59f);
            hoofCol  = new Color(0.28f, 0.20f, 0.18f);
        }
        else if (variant == 1)
        {
            hideCol  = new Color(0.94f, 0.70f, 0.67f);
            spotCol  = new Color(0.32f, 0.24f, 0.23f);
            snoutCol = new Color(0.95f, 0.57f, 0.58f);
            hoofCol  = new Color(0.22f, 0.17f, 0.15f);
        }
        else
        {
            hideCol  = new Color(0.70f, 0.50f, 0.40f);
            spotCol  = new Color(0.42f, 0.27f, 0.20f);
            snoutCol = new Color(0.84f, 0.56f, 0.52f);
            hoofCol  = new Color(0.18f, 0.14f, 0.12f);
        }

        Material hideMat  = GetOrCreatePigHideMaterial(variant, hideCol, spotCol);
        Material snoutMat = GetOrCreateMuzzleMaterial($"Pig_Snout_v{variant}", snoutCol, freckled: false, smoothness: 0.52f);
        Material hoofMat  = GetOrCreateKeratinMaterial($"Pig_Hoof_v{variant}", hoofCol * 1.25f, hoofCol, 0.58f);
        Material eyeMat   = GetOrCreateGlossyEyeMaterial("Pig_Eye", new Color(0.18f, 0.11f, 0.09f));
        Material holeMat  = GetOrCreateSolidDetailMaterial("Pig_Nostril", new Color(0.30f, 0.11f, 0.13f), 0.36f);

        refs.bodyPivot = MakePivot("BodyPivot", root, new Vector3(0f, 0.52f, 0f));
        Mesh pigBody = GetOrBuildMesh("Pig_BodyHD_v2", () =>
        {
            var mb = new OrganicMeshBuilder();
            Vector3[] sp =
            {
                new Vector3(0f,  0.00f, -0.52f),
                new Vector3(0f,  0.03f, -0.34f),
                new Vector3(0f,  0.02f,  0.00f),
                new Vector3(0f,  0.03f,  0.32f),
                new Vector3(0f,  0.04f,  0.50f)
            };
            mb.AddSmoothCatmullLoft(sp, new[] { 0.16f, 0.31f, 0.34f, 0.32f, 0.24f }, new[] { 0.16f, 0.29f, 0.32f, 0.30f, 0.23f },
                34, 28, 2f, 2f,
                crossSectionMod: (ang, t, rX, rY) =>
                {
                    float sa = Mathf.Sin(ang);
                    float belly = Mathf.Lerp(0.98f, 1.07f, SmoothStep(0.35f, -0.45f, sa));
                    return new Vector2(Mathf.Cos(ang) * rX, sa * rY * belly);
                });
            return mb.ToMesh();
        });
        AttachMesh("BodyMesh", refs.bodyPivot, pigBody, hideMat);

        refs.headPivot = MakePivot("HeadPivot", refs.bodyPivot, new Vector3(0f, 0.04f, 0.40f));
        Mesh pigHead = GetOrBuildMesh("Pig_HeadHD_v2", () =>
        {
            var mb = new OrganicMeshBuilder();
            Vector3[] nh =
            {
                new Vector3(0f,  0.00f, -0.06f),
                new Vector3(0f,  0.03f,  0.12f),
                new Vector3(0f,  0.02f,  0.26f),
                new Vector3(0f, -0.02f,  0.36f)
            };
            mb.AddSmoothCatmullLoft(nh, new[] { 0.23f, 0.23f, 0.175f, 0.12f }, new[] { 0.22f, 0.215f, 0.165f, 0.10f }, 24, 24, 1f, 1f);
            return mb.ToMesh();
        });
        AttachMesh("HeadMesh", refs.headPivot, pigHead, hideMat);

        // Moncong datar ikonik babi (disk oval bertepi halus + 2 lubang hidung)
        Mesh pigSnout = GetOrBuildMesh("Pig_SnoutHD", () =>
        {
            var mb = new OrganicMeshBuilder();
            Vector3[] sn = { new Vector3(0f, -0.02f, 0.30f), new Vector3(0f, -0.03f, 0.42f), new Vector3(0f, -0.03f, 0.47f) };
            mb.AddSmoothCatmullLoft(sn, new[] { 0.112f, 0.108f, 0.102f }, new[] { 0.090f, 0.086f, 0.078f }, 14, 22, 1f, 1f, capEndFlatness: 0.25f);
            return mb.ToMesh();
        });
        AttachMesh("SnoutMesh", refs.headPivot, pigSnout, snoutMat);

        Mesh pigNostrils = GetOrBuildMesh("Pig_NostrilsHD", () =>
        {
            var mb = new OrganicMeshBuilder();
            for (int s = -1; s <= 1; s += 2)
                mb.AddSculptedEllipsoid(new Vector3(s * 0.042f, -0.026f, 0.486f), Quaternion.Euler(0f, 0f, s * 10f), new Vector3(0.022f, 0.032f, 0.012f), 10, 12);
            return mb.ToMesh();
        });
        AttachMesh("NostrilsMesh", refs.headPivot, pigNostrils, holeMat);

        AttachMesh("EyesMesh", refs.headPivot, GetOrBuildMesh("Pig_EyesHD", () => BuildGlossyEyePair(new Vector3(0.145f, 0.088f, 0.275f), 0.027f)), eyeMat);

        refs.earL = MakePivot("EarL", refs.headPivot, new Vector3(-0.145f, 0.195f, 0.14f));
        refs.earR = MakePivot("EarR", refs.headPivot, new Vector3( 0.145f, 0.195f, 0.14f));
        AttachMesh("EarLMesh", refs.earL, GetOrBuildMesh("Pig_EarLHD", () => BuildPigFloppyEar(-1f)), hideMat);
        AttachMesh("EarRMesh", refs.earR, GetOrBuildMesh("Pig_EarRHD", () => BuildPigFloppyEar( 1f)), hideMat);

        Mesh fLeg  = GetOrBuildMesh("Pig_FrontLegHD_v2", () => BuildAnatomicalQuadrupedLegCoat(0.42f, 0.070f, 0.050f, 0.040f, isHind: false));
        Mesh bLeg  = GetOrBuildMesh("Pig_BackLegHD_v2",  () => BuildAnatomicalQuadrupedLegCoat(0.42f, 0.076f, 0.052f, 0.041f, isHind: true));
        Mesh pHoof = GetOrBuildMesh("Pig_HoofHD_v2",     () => BuildClovenHoof(0.42f, 0.048f, 0.062f, 0.056f));

        refs.legFL = MakePivot("LegFL", root, new Vector3(-0.150f, 0.42f,  0.27f));
        refs.legFR = MakePivot("LegFR", root, new Vector3( 0.150f, 0.42f,  0.27f));
        refs.legBL = MakePivot("LegBL", root, new Vector3(-0.150f, 0.42f, -0.30f));
        refs.legBR = MakePivot("LegBR", root, new Vector3( 0.150f, 0.42f, -0.30f));
        AttachMesh("Leg", refs.legFL, fLeg, hideMat); AttachMesh("Hoof", refs.legFL, pHoof, hoofMat);
        AttachMesh("Leg", refs.legFR, fLeg, hideMat); AttachMesh("Hoof", refs.legFR, pHoof, hoofMat);
        AttachMesh("Leg", refs.legBL, bLeg, hideMat); AttachMesh("Hoof", refs.legBL, pHoof, hoofMat);
        AttachMesh("Leg", refs.legBR, bLeg, hideMat); AttachMesh("Hoof", refs.legBR, pHoof, hoofMat);

        refs.tailPivot = MakePivot("TailPivot", refs.bodyPivot, new Vector3(0f, 0.07f, -0.50f));
        AttachMesh("TailMesh", refs.tailPivot, GetOrBuildMesh("Pig_CurlyTailHD", () =>
        {
            var mb = new OrganicMeshBuilder();
            const int pts = 24;
            var curl = new Vector3[pts];
            var rads = new float[pts];
            for (int i = 0; i < pts; i++)
            {
                float t = i / (float)(pts - 1);
                float ang = t * Mathf.PI * 2.6f;
                float r = Mathf.Lerp(0.012f, 0.056f, Mathf.Sin(t * Mathf.PI));
                curl[i] = new Vector3(Mathf.Sin(ang) * r, Mathf.Cos(ang) * r * 0.92f + t * 0.045f, -t * 0.145f);
                rads[i] = Mathf.Lerp(0.022f, 0.008f, t);
            }
            mb.AddSmoothCatmullLoft(curl, rads, rads, 26, 12);
            return mb.ToMesh();
        }), hideMat);

        refs.renderers = root.GetComponentsInChildren<Renderer>(true);
        return refs;
    }

    private static Mesh BuildPigFloppyEar(float side)
    {
        var mb = new OrganicMeshBuilder();
        Quaternion q = Quaternion.Euler(36f, side * 18f, side * -38f);
        Vector3 center = q * new Vector3(side * 0.085f, -0.02f, 0.065f);
        mb.AddSculptedEllipsoid(center, q, new Vector3(0.098f, 0.072f, 0.020f), 14, 16,
            localDeform: p =>
            {
                float tip = Mathf.Clamp01(Mathf.Abs(p.x) / 0.098f);
                return new Vector3(p.x, p.y * Mathf.Lerp(1.0f, 0.52f, tip * tip), p.z - tip * 0.018f);
            });
        return mb.ToMesh();
    }

    private static Material GetOrCreatePigHideMaterial(int variant, Color hideCol, Color spotCol)
    {
        string key = $"PigHide_{variant}";
        if (MatCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int S = 256;
        var albedoPx = new Color[S * S];
        var height   = new float[S * S];
        float seedOff = variant * 17.3f;

        for (int y = 0; y < S; y++)
        {
            float v = y / (float)S;
            for (int x = 0; x < S; x++)
            {
                float u = x / (float)S;
                float pore    = TileNoise(u * 64f, v * 64f, 64f, 64f);
                float bristle = TileNoise(u * 96f, v * 18f, 96f, 18f);
                float blush   = TileNoise(u * 6f + seedOff, v * 6f, 6f, 6f);

                Color c = hideCol;
                if (variant != 0)
                {
                    float sp = TileNoise(u * 3f + seedOff, v * 3f + 1.4f, 3f, 3f);
                    c = Color.Lerp(hideCol, spotCol, SmoothStep(0.58f, 0.66f, sp));
                }

                float skinTone = Mathf.Lerp(0.92f, 1.06f, blush * 0.55f + bristle * 0.45f);
                albedoPx[y * S + x] = ClampColor(c * skinTone);
                height[y * S + x] = pore * 0.52f + bristle * 0.48f;
            }
        }

        return CreatePbrMaterial(key, BuildTex(albedoPx, S, false), BuildNormalTex(height, S, 1.8f), smoothness: 0.36f, bumpScale: 0.38f);
    }
}

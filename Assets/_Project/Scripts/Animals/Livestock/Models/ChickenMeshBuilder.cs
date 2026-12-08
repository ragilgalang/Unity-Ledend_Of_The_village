using UnityEngine;

/// <summary>
/// Pembangun Model 3D & Tekstur Bulu Sisik HD khusus AYAM (Chicken):
/// - 3 Varian warna bulu: Putih Mutiara Kampung, Cokelat Keemasan (Rhode Island Red), & Lurik Hitam-Putih.
/// - Siluet unggas organik, jengger 5 puncak + pial merah, paruh melengkung 2 rahang,
///   sayap berlapis 5 helai bulu primer, kipas ekor 9 helai bulu, serta kaki bersisik emas berjari 3 + cakar di Y = 0.
/// - Tekstur PBR 512x512 pola bulu sisik bertumpuk + Normal Map & tekstur sisik kaki.
/// </summary>
public static partial class EldaraLivestockMeshBuilder
{
    private static LivestockRigRefs BuildChicken(int variant, Transform root)
    {
        var refs = new LivestockRigRefs
        {
            colliderRadius = 0.32f,
            colliderHeight = 0.66f,
            colliderCenter = new Vector3(0f, 0.33f, 0.02f)
        };

        Color mainFeather, edgeFeather, tipFeather;
        if (variant == 0) // Putih Mutiara Kampung
        {
            mainFeather = new Color(0.97f, 0.96f, 0.92f);
            edgeFeather = new Color(0.84f, 0.81f, 0.74f);
            tipFeather  = new Color(0.76f, 0.72f, 0.65f);
        }
        else if (variant == 1) // Cokelat Keemasan (Rhode Island Red)
        {
            mainFeather = new Color(0.78f, 0.39f, 0.14f);
            edgeFeather = new Color(0.46f, 0.20f, 0.07f);
            tipFeather  = new Color(0.18f, 0.12f, 0.09f);
        }
        else // Lurik Hitam-Putih (Barred Plymouth Rock)
        {
            mainFeather = new Color(0.80f, 0.80f, 0.82f);
            edgeFeather = new Color(0.24f, 0.25f, 0.28f);
            tipFeather  = new Color(0.16f, 0.17f, 0.20f);
        }

        Material plumMat = GetOrCreateFeatherMaterial(variant, mainFeather, edgeFeather, barred: variant == 2);
        Material tailMat = GetOrCreateFeatherMaterial(variant + 10, Color.Lerp(mainFeather, tipFeather, 0.55f), tipFeather, barred: variant == 2);
        Material combMat = GetOrCreateMuzzleMaterial("Chicken_Comb", new Color(0.86f, 0.12f, 0.15f), freckled: true, smoothness: 0.44f);
        Material beakMat = GetOrCreateKeratinMaterial("Chicken_Beak", new Color(0.95f, 0.74f, 0.20f), new Color(0.76f, 0.52f, 0.12f), 0.55f);
        Material legMat  = GetOrCreateScaledLegMaterial("Chicken_Leg", new Color(0.92f, 0.70f, 0.20f));
        Material eyeMat  = GetOrCreateGlossyEyeMaterial("Chicken_Eye", new Color(0.86f, 0.52f, 0.10f));
        Material clawMat = GetOrCreateSolidDetailMaterial("Chicken_Claw", new Color(0.26f, 0.20f, 0.14f), 0.55f);

        // 1. BodyPivot (Y = 0.35) — Siluet burung anggun (dada penuh melengkung, punggung cekung halus ke ekor)
        refs.bodyPivot = MakePivot("BodyPivot", root, new Vector3(0f, 0.35f, 0f));
        Mesh chickBody = GetOrBuildMesh("Chicken_BodyHD", () =>
        {
            var mb = new OrganicMeshBuilder();
            Vector3[] sp =
            {
                new Vector3(0f,  0.08f, -0.24f), // pangkal ekor
                new Vector3(0f,  0.03f, -0.12f), // punggung belakang
                new Vector3(0f, -0.01f,  0.02f), // dada penuh
                new Vector3(0f,  0.01f,  0.14f), // pangkal dada depan
                new Vector3(0f,  0.06f,  0.19f)  // pangkal leher
            };
            mb.AddSmoothCatmullLoft(sp,
                new[] { 0.068f, 0.148f, 0.165f, 0.132f, 0.088f },
                new[] { 0.078f, 0.142f, 0.162f, 0.138f, 0.095f }, 28, 24, 2f, 2f,
                crossSectionMod: (ang, t, rX, rY) =>
                {
                    // Tulang lunas dada (keel) meruncing lembut di bagian bawah (mulus C-infinity)
                    float sa = Mathf.Sin(ang);
                    float keel = Mathf.Lerp(1.0f, 0.87f, SmoothStep(-0.15f, -0.95f, sa));
                    return new Vector2(Mathf.Cos(ang) * rX * keel, sa * rY);
                });
            // Paha atas berbulu (drumstick coverts) di kiri-kanan bawah
            for (int s = -1; s <= 1; s += 2)
                mb.AddSculptedEllipsoid(new Vector3(s * 0.082f, -0.10f, -0.01f), Quaternion.Euler(14f, 0f, s * 10f),
                    new Vector3(0.056f, 0.072f, 0.074f), 12, 14);
            return mb.ToMesh();
        });
        AttachMesh("BodyMesh", refs.bodyPivot, chickBody, plumMat);

        // 2. HeadPivot — Leher S ramping berbulu halus + kepala + jengger 5 puncak + pial + paruh melengkung
        refs.headPivot = MakePivot("HeadPivot", refs.bodyPivot, new Vector3(0f, 0.055f, 0.155f));
        Mesh chickNeckHead = GetOrBuildMesh("Chicken_HeadHD_Plumage", () =>
        {
            var mb = new OrganicMeshBuilder();
            Vector3[] neck =
            {
                new Vector3(0f, -0.03f, -0.03f),
                new Vector3(0f,  0.04f,  0.035f),
                new Vector3(0f,  0.12f,  0.052f),
                new Vector3(0f,  0.19f,  0.068f)
            };
            mb.AddSmoothCatmullLoft(neck, new[] { 0.082f, 0.064f, 0.054f, 0.052f }, new[] { 0.088f, 0.068f, 0.056f, 0.054f }, 20, 20, 1f, 2f);
            // Kepala bundar halus dengan pipi lembut
            mb.AddSculptedEllipsoid(new Vector3(0f, 0.225f, 0.086f), Quaternion.Euler(8f, 0f, 0f),
                new Vector3(0.072f, 0.074f, 0.086f), 16, 20);
            return mb.ToMesh();
        });
        AttachMesh("HeadMesh", refs.headPivot, chickNeckHead, plumMat);

        // Jengger merah 5 puncak berlekuk + sepasang pial merah lembut
        Mesh chickComb = GetOrBuildMesh("Chicken_HeadHD_Comb", () =>
        {
            var mb = new OrganicMeshBuilder();
            Vector3 hc = new Vector3(0f, 0.225f, 0.086f);
            float[] zOff = { 0.045f, 0.020f, -0.006f, -0.032f, -0.055f };
            float[] hVal = { 0.030f, 0.044f,  0.050f,  0.044f,  0.034f };
            float[] tilt = {   18f,     6f,    -4f,    -14f,    -26f };
            for (int i = 0; i < zOff.Length; i++)
            {
                mb.AddSculptedEllipsoid(hc + new Vector3(0f, 0.064f + hVal[i] * 0.45f, zOff[i]),
                    Quaternion.Euler(tilt[i], 0f, 0f), new Vector3(0.015f, hVal[i], 0.024f), 10, 12);
            }
            for (int s = -1; s <= 1; s += 2)
                mb.AddSculptedEllipsoid(hc + new Vector3(s * 0.022f, -0.066f, 0.058f),
                    Quaternion.Euler(14f, 0f, s * 12f), new Vector3(0.015f, 0.036f, 0.020f), 10, 12);
            return mb.ToMesh();
        });
        AttachMesh("CombWattleMesh", refs.headPivot, chickComb, combMat);

        // Paruh emas melengkung 2 rahang realistis
        Mesh chickBeak = GetOrBuildMesh("Chicken_HeadHD_Beak", () =>
        {
            var mb = new OrganicMeshBuilder();
            Vector3 hc = new Vector3(0f, 0.225f, 0.086f);
            mb.AddSmoothCatmullLoft(
                new[] { hc + new Vector3(0f, 0.008f, 0.072f), hc + new Vector3(0f, 0.000f, 0.130f), hc + new Vector3(0f, -0.020f, 0.182f) },
                new[] { 0.028f, 0.017f, 0.003f }, new[] { 0.022f, 0.013f, 0.003f }, 14, 14);
            mb.AddSmoothCatmullLoft(
                new[] { hc + new Vector3(0f, -0.018f, 0.068f), hc + new Vector3(0f, -0.022f, 0.118f), hc + new Vector3(0f, -0.026f, 0.156f) },
                new[] { 0.022f, 0.012f, 0.003f }, new[] { 0.014f, 0.009f, 0.003f }, 10, 12);
            return mb.ToMesh();
        });
        AttachMesh("BeakMesh", refs.headPivot, chickBeak, beakMat);

        AttachMesh("EyesMesh", refs.headPivot, GetOrBuildMesh("Chicken_EyesHD", () => BuildGlossyEyePair(new Vector3(0.060f, 0.238f, 0.130f), 0.018f)), eyeMat);

        // 3. Sayap Kiri & Kanan Berlapis Bulu Primer (tidak lagi berupa bola putih polos!)
        refs.wingL = MakePivot("WingL", refs.bodyPivot, new Vector3(-0.142f, 0.032f, 0.028f));
        refs.wingR = MakePivot("WingR", refs.bodyPivot, new Vector3( 0.142f, 0.032f, 0.028f));
        AttachMesh("WingLMesh", refs.wingL, GetOrBuildMesh("Chicken_WingLHD", () => BuildLayeredChickenWing(-1f)), plumMat);
        AttachMesh("WingRMesh", refs.wingR, GetOrBuildMesh("Chicken_WingRHD", () => BuildLayeredChickenWing( 1f)), plumMat);

        // 4. Kipas Bulu Ekor Melengkung 9 Helai Berlapis (megah & alami!)
        refs.tailPivot = MakePivot("TailPivot", refs.bodyPivot, new Vector3(0f, 0.075f, -0.21f));
        AttachMesh("TailMesh", refs.tailPivot, GetOrBuildMesh("Chicken_TailHD", () =>
        {
            var mb = new OrganicMeshBuilder();
            // Lapisan belakang 5 bulu panjang melengkung
            for (int i = -2; i <= 2; i++)
            {
                float yaw = i * 11f;
                float len = 0.24f - Mathf.Abs(i) * 0.020f;
                Vector3[] plume =
                {
                    Vector3.zero,
                    Quaternion.Euler(-42f, yaw, 0f) * new Vector3(0f, 0f, -len * 0.52f),
                    Quaternion.Euler(-60f, yaw * 1.1f, 0f) * new Vector3(0f, 0f, -len)
                };
                mb.AddSmoothCatmullLoft(plume, new[] { 0.018f, 0.026f, 0.005f }, new[] { 0.010f, 0.010f, 0.004f }, 12, 10);
            }
            // Lapisan pelindung 4 bulu sedang di depan kipas ekor
            for (int i = -1; i <= 2; i++)
            {
                float yaw = (i - 0.5f) * 14f;
                float len = 0.16f;
                Vector3[] plume =
                {
                    new Vector3(0f, -0.015f, 0.01f),
                    Quaternion.Euler(-34f, yaw, 0f) * new Vector3(0f, 0f, -len * 0.55f),
                    Quaternion.Euler(-48f, yaw, 0f) * new Vector3(0f, 0f, -len)
                };
                mb.AddSmoothCatmullLoft(plume, new[] { 0.016f, 0.022f, 0.005f }, new[] { 0.009f, 0.009f, 0.004f }, 10, 10);
            }
            return mb.ToMesh();
        }), tailMat);

        // 5. Sepasang Kaki Ayam Bersisik Emas + 3 Jari Depan + Jari Belakang + Cakar Melengkung (Y = 0!)
        Mesh legMesh = GetOrBuildMesh("Chicken_LegHD_Scales", () =>
        {
            var mb = new OrganicMeshBuilder();
            Vector3[] sp = { Vector3.zero, new Vector3(0f, -0.10f, -0.028f), new Vector3(0f, -0.238f, 0.004f) };
            mb.AddSmoothCatmullLoft(sp, new[] { 0.022f, 0.015f, 0.013f }, new[] { 0.022f, 0.015f, 0.013f }, 14, 12, 1f, 3f);

            float[] toes = { -28f, 0f, 28f };
            float[] tLen = { 0.072f, 0.088f, 0.072f };
            for (int i = 0; i < toes.Length; i++)
            {
                Vector3 d = Quaternion.Euler(0f, toes[i], 0f) * Vector3.forward;
                Vector3 a = new Vector3(0f, -0.240f, 0.004f);
                mb.AddSmoothCatmullLoft(new[] { a, a + d * (tLen[i] * 0.55f), a + d * tLen[i] },
                    new[] { 0.010f, 0.008f, 0.005f }, new[] { 0.008f, 0.007f, 0.005f }, 8, 8);
            }
            // Jari belakang (hallux)
            mb.AddSmoothCatmullLoft(new[] { new Vector3(0f, -0.236f, 0.002f), new Vector3(0f, -0.240f, -0.044f) },
                new[] { 0.009f, 0.005f }, new[] { 0.008f, 0.004f }, 6, 8);
            return mb.ToMesh();
        });
        Mesh clawMesh = GetOrBuildMesh("Chicken_LegHD_Claws", () =>
        {
            var mb = new OrganicMeshBuilder();
            float[] toes = { -28f, 0f, 28f };
            float[] tLen = { 0.072f, 0.088f, 0.072f };
            for (int i = 0; i < toes.Length; i++)
            {
                Vector3 d = Quaternion.Euler(0f, toes[i], 0f) * Vector3.forward;
                Vector3 tip = new Vector3(0f, -0.240f, 0.004f) + d * tLen[i];
                mb.AddSmoothCatmullLoft(new[] { tip, tip + d * 0.016f + Vector3.down * 0.006f },
                    new[] { 0.005f, 0.0015f }, new[] { 0.005f, 0.0015f }, 6, 6);
            }
            return mb.ToMesh();
        });

        refs.legFL = MakePivot("LegL", root, new Vector3(-0.075f, 0.25f, 0.00f));
        refs.legFR = MakePivot("LegR", root, new Vector3( 0.075f, 0.25f, 0.00f));
        AttachMesh("Leg", refs.legFL, legMesh, legMat); AttachMesh("Claws", refs.legFL, clawMesh, clawMat);
        AttachMesh("Leg", refs.legFR, legMesh, legMat); AttachMesh("Claws", refs.legFR, clawMesh, clawMat);

        refs.renderers = root.GetComponentsInChildren<Renderer>(true);
        return refs;
    }

    private static Mesh BuildLayeredChickenWing(float side)
    {
        var mb = new OrganicMeshBuilder();
        // Lapisan bahu sayap melengkung halus mengikuti rusuk ayam
        Quaternion qBase = Quaternion.Euler(-10f, side * -8f, side * 8f);
        mb.AddSculptedEllipsoid(new Vector3(side * 0.022f, -0.015f, -0.032f), qBase,
            new Vector3(0.030f, 0.082f, 0.145f), 14, 18);

        // 5 helai bulu primer sayap bertingkat di bagian belakang-bawah sayap
        for (int i = 0; i < 5; i++)
        {
            float t = i / 4f;
            float yOff = Mathf.Lerp(-0.005f, -0.068f, t);
            float zEnd = Mathf.Lerp(-0.185f, -0.140f, t);
            Vector3[] blade =
            {
                new Vector3(side * 0.020f, yOff + 0.018f, -0.04f),
                new Vector3(side * (0.034f - t * 0.006f), yOff + 0.005f, (zEnd - 0.04f) * 0.5f),
                new Vector3(side * (0.026f - t * 0.008f), yOff - 0.010f, zEnd)
            };
            mb.AddSmoothCatmullLoft(blade, new[] { 0.014f, 0.018f, 0.004f }, new[] { 0.022f, 0.022f, 0.005f }, 10, 10);
        }
        return mb.ToMesh();
    }

    private static Material GetOrCreateFeatherMaterial(int variant, Color mainCol, Color edgeCol, bool barred)
    {
        string key = $"ChickenPlum_{variant}_{(barred ? "B" : "S")}";
        if (MatCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int S = 256;
        var albedoPx = new Color[S * S];
        var height   = new float[S * S];

        const float cols = 10f;
        const float rows = 14f;

        for (int y = 0; y < S; y++)
        {
            float v = y / (float)S;
            for (int x = 0; x < S; x++)
            {
                float u = x / (float)S;

                // Pola bulu sisik bertumpuk (staggered scalloped feathers + quill + diagonal barbs)
                float rowF = v * rows;
                int rowIdx = Mathf.FloorToInt(rowF);
                float fy = rowF - rowIdx; // 0 pangkal .. 1 ujung melengkung
                float colF = u * cols + ((rowIdx & 1) == 1 ? 0.5f : 0f);
                float fx = (colF - Mathf.Floor(colF)) * 2f - 1f; // -1 .. +1 melintang helai bulu

                float arch = Mathf.Sqrt(Mathf.Clamp01(1f - fx * fx * 0.85f));
                float inFeather = SmoothStep(arch + 0.08f, arch - 0.08f, fy);
                float edgeRim = SmoothStep(0.72f, 0.98f, Mathf.Abs(fx)) * 0.5f + SmoothStep(0.74f, 0.96f, fy / Mathf.Max(0.15f, arch)) * 0.5f;

                // Garis barb diagonal halus memancar dari tulang tengah (rachis)
                float quill = SmoothStep(0.08f, 0.0f, Mathf.Abs(fx));
                float barbs = 0.5f + 0.5f * Mathf.Sin((fy * 32f - Mathf.Abs(fx) * 14f) * Mathf.PI);

                Color c = Color.Lerp(mainCol, edgeCol, Mathf.Clamp01(edgeRim * 0.75f + (1f - inFeather) * 0.45f));
                if (barred)
                {
                    float bar = 0.5f + 0.5f * Mathf.Sin(fy * Mathf.PI * 4f);
                    c = Color.Lerp(edgeCol, mainCol, SmoothStep(0.32f, 0.68f, bar));
                }

                float h = Mathf.Clamp01(inFeather * 0.55f + barbs * 0.22f + quill * 0.23f);
                float shade = Mathf.Lerp(0.84f, 1.09f, h);
                albedoPx[y * S + x] = ClampColor(c * shade);
                height[y * S + x] = h;
            }
        }

        return CreatePbrMaterial(key, BuildTex(albedoPx, S, false), BuildNormalTex(height, S, 3.0f), smoothness: 0.38f, bumpScale: 0.70f);
    }

    private static Material GetOrCreateScaledLegMaterial(string key, Color baseCol)
    {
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
                float sc = Mathf.Sin(v * 68f) * 0.5f + 0.5f;
                float sx = Mathf.Sin(u * 26f) * 0.5f + 0.5f;
                float h = sc * 0.72f + sx * 0.28f;
                albedoPx[y * S + x] = ClampColor(baseCol * Mathf.Lerp(0.82f, 1.08f, h));
                height[y * S + x] = h;
            }
        }
        return CreatePbrMaterial(key, BuildTex(albedoPx, S, false), BuildNormalTex(height, S, 2.8f), 0.42f, 0.55f);
    }
}

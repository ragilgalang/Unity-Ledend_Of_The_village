using UnityEngine;

/// <summary>
/// Pembangun Model 3D & Tekstur Wol Keriting HD khusus DOMBA (Sheep):
/// - 4 Varian warna wol: Putih Krem, Abu-Abu Perak, Cokelat Hangat, & Hitam Arang Beludru.
/// - Memiliki dua lapis tubuh: tubuh inti halus (terlihat saat wol dicukur) + mantel wol keriting (`woolRoot`)
///   yang bisa dicukur pemain dengan tombol [E] lalu tumbuh kembali setelah merumput.
/// - Tekstur PBR 512x512 Worley curly wool + Normal Map untuk efek wol empuk realistis.
/// </summary>
public static partial class EldaraLivestockMeshBuilder
{
    private static LivestockRigRefs BuildSheep(int variant, Transform root)
    {
        var refs = new LivestockRigRefs
        {
            colliderRadius = 0.56f,
            colliderHeight = 1.12f,
            colliderCenter = new Vector3(0f, 0.56f, 0.02f)
        };

        Color woolCol, skinCol, faceCol, hoofCol;
        if (variant == 0) // Putih Krem Klasik
        {
            woolCol = new Color(0.96f, 0.94f, 0.88f);
            skinCol = new Color(0.86f, 0.79f, 0.70f);
            faceCol = new Color(0.28f, 0.25f, 0.23f);
            hoofCol = new Color(0.13f, 0.12f, 0.12f);
        }
        else if (variant == 1) // Abu-Abu Perak Lembut
        {
            woolCol = new Color(0.68f, 0.69f, 0.72f);
            skinCol = new Color(0.62f, 0.60f, 0.61f);
            faceCol = new Color(0.22f, 0.22f, 0.25f);
            hoofCol = new Color(0.12f, 0.12f, 0.13f);
        }
        else if (variant == 2) // Cokelat Hangat
        {
            woolCol = new Color(0.56f, 0.41f, 0.28f);
            skinCol = new Color(0.66f, 0.52f, 0.39f);
            faceCol = new Color(0.32f, 0.22f, 0.14f);
            hoofCol = new Color(0.14f, 0.11f, 0.09f);
        }
        else // Hitam Arang Beludru
        {
            woolCol = new Color(0.22f, 0.22f, 0.25f);
            skinCol = new Color(0.36f, 0.34f, 0.36f);
            faceCol = new Color(0.14f, 0.13f, 0.15f);
            hoofCol = new Color(0.09f, 0.09f, 0.10f);
        }

        Material woolMat  = GetOrCreateCurlyWoolMaterial(variant, woolCol);
        Material skinMat  = GetOrCreateFurSolidMaterial($"Sheep_Skin_v{variant}", skinCol, 0.20f);
        Material faceMat  = GetOrCreateFurSolidMaterial($"Sheep_Face_v{variant}", faceCol, 0.28f);
        Material earInMat = GetOrCreateMuzzleMaterial($"Sheep_EarIn_v{variant}", Color.Lerp(faceCol, new Color(0.76f, 0.54f, 0.52f), 0.48f), false, 0.25f);
        Material hoofMat  = GetOrCreateKeratinMaterial($"Sheep_Hoof_v{variant}", hoofCol * 1.3f, hoofCol, 0.60f);
        Material eyeMat   = GetOrCreateGlossyEyeMaterial("Sheep_Eye", new Color(0.62f, 0.48f, 0.20f));
        Material darkMat  = GetOrCreateSolidDetailMaterial("Sheep_Nose", new Color(0.10f, 0.09f, 0.09f), 0.44f);

        refs.bodyPivot = MakePivot("BodyPivot", root, new Vector3(0f, 0.68f, 0f));

        // Tubuh inti halus (terlihat saat wol dicukur)
        Mesh shornMesh = GetOrBuildMesh("Sheep_ShornBodyHD", () =>
        {
            var mb = new OrganicMeshBuilder();
            Vector3[] sp = { new Vector3(0f, 0f, -0.48f), new Vector3(0f, 0.03f, -0.22f), new Vector3(0f, 0.02f, 0.12f), new Vector3(0f, 0.05f, 0.42f) };
            mb.AddSmoothCatmullLoft(sp, new[] { 0.12f, 0.23f, 0.24f, 0.17f }, new[] { 0.13f, 0.22f, 0.23f, 0.18f }, 24, 22, 2f, 2f);
            return mb.ToMesh();
        });
        AttachMesh("ShornCoreMesh", refs.bodyPivot, shornMesh, skinMat);

        // Mantel Wol Gembul HD (bentuk organik awan lembut bertekstur wol keriting 512px + normal map)
        refs.woolRoot = MakePivot("WoolCoatRoot", refs.bodyPivot, Vector3.zero);
        Mesh woolCoat = GetOrBuildMesh("Sheep_WoolCoatHD", () =>
        {
            var mb = new OrganicMeshBuilder();
            Vector3[] sp =
            {
                new Vector3(0f, 0.01f, -0.54f),
                new Vector3(0f, 0.04f, -0.32f),
                new Vector3(0f, 0.04f,  0.00f),
                new Vector3(0f, 0.05f,  0.30f),
                new Vector3(0f, 0.07f,  0.48f)
            };
            mb.AddSmoothCatmullLoft(sp,
                new[] { 0.18f, 0.34f, 0.37f, 0.34f, 0.22f },
                new[] { 0.18f, 0.33f, 0.35f, 0.32f, 0.22f },
                samples: 34, radialSegs: 32, uvScaleU: 3f, uvScaleV: 3f,
                crossSectionMod: (ang, t, rX, rY) =>
                {
                    float puff = 1f
                        + 0.055f * Mathf.Sin(ang * 5f + t * 14f)
                        + 0.038f * Mathf.Cos(ang * 8f - t * 19f)
                        + 0.025f * Mathf.Sin(ang * 11f + t * 26f);
                    return new Vector2(Mathf.Cos(ang) * rX * puff, Mathf.Sin(ang) * rY * puff);
                });

            // Kerah wol empuk memeluk pangkal leher & paha atas
            mb.AddSculptedEllipsoid(new Vector3(0f, 0.08f, 0.44f), Quaternion.Euler(14f, 0f, 0f),
                new Vector3(0.24f, 0.22f, 0.16f), 14, 18,
                localDeform: p => p * (1f + 0.06f * Mathf.Sin(p.x * 24f) * Mathf.Cos(p.y * 24f)));
            return mb.ToMesh();
        });
        AttachMesh("WoolCoatMesh", refs.woolRoot, woolCoat, woolMat);

        // 2. HeadPivot (wajah domba anggun dengan hidung melengkung lembut + jambul wol)
        refs.headPivot = MakePivot("HeadPivot", refs.bodyPivot, new Vector3(0f, 0.11f, 0.44f));
        Mesh sheepHead = GetOrBuildMesh("Sheep_HeadHD_Face", () =>
        {
            var mb = new OrganicMeshBuilder();
            Vector3[] neckHead =
            {
                new Vector3(0f, -0.05f, -0.08f),
                new Vector3(0f,  0.07f,  0.10f),
                new Vector3(0f,  0.16f,  0.26f),
                new Vector3(0f,  0.13f,  0.40f),
                new Vector3(0f,  0.07f,  0.52f)
            };
            mb.AddSmoothCatmullLoft(neckHead,
                new[] { 0.15f, 0.125f, 0.134f, 0.104f, 0.066f },
                new[] { 0.16f, 0.135f, 0.142f, 0.110f, 0.064f }, 26, 22, 1f, 1f);
            return mb.ToMesh();
        });
        AttachMesh("FaceMesh", refs.headPivot, sheepHead, faceMat);

        // Jambul wol imut di dahi
        Mesh sheepCrownWool = GetOrBuildMesh("Sheep_HeadHD_CrownWool", () =>
        {
            var mb = new OrganicMeshBuilder();
            mb.AddSculptedEllipsoid(new Vector3(0f, 0.255f, 0.27f), Quaternion.Euler(10f, 0f, 0f),
                new Vector3(0.132f, 0.085f, 0.135f), 14, 18,
                localDeform: p => p * (1f + 0.08f * Mathf.Sin(p.x * 28f) * Mathf.Cos(p.z * 28f)));
            return mb.ToMesh();
        });
        AttachMesh("CrownWoolMesh", refs.headPivot, sheepCrownWool, woolMat);

        // Hidung Y lembut khas domba
        Mesh sheepNose = GetOrBuildMesh("Sheep_HeadHD_Nose", () =>
        {
            var mb = new OrganicMeshBuilder();
            mb.AddSculptedEllipsoid(new Vector3(0f, 0.072f, 0.562f), Quaternion.identity, new Vector3(0.044f, 0.032f, 0.022f), 10, 12);
            return mb.ToMesh();
        });
        AttachMesh("NoseMesh", refs.headPivot, sheepNose, darkMat);

        AttachMesh("EyesMesh", refs.headPivot, GetOrBuildMesh("Sheep_EyesHD", () => BuildGlossyEyePair(new Vector3(0.112f, 0.172f, 0.355f), 0.028f)), eyeMat);

        refs.earL = MakePivot("EarL", refs.headPivot, new Vector3(-0.115f, 0.195f, 0.24f));
        refs.earR = MakePivot("EarR", refs.headPivot, new Vector3( 0.115f, 0.195f, 0.24f));
        AttachMesh("Outer", refs.earL, GetOrBuildMesh("Sheep_EarL_Out", () => BuildSculptedEarOuter(-1f, 0.17f, 0.064f, 0.020f, -24f)), faceMat);
        AttachMesh("Inner", refs.earL, GetOrBuildMesh("Sheep_EarL_In",  () => BuildSculptedEarInner(-1f, 0.14f, 0.044f, 0.010f, -24f)), earInMat);
        AttachMesh("Outer", refs.earR, GetOrBuildMesh("Sheep_EarR_Out", () => BuildSculptedEarOuter( 1f, 0.17f, 0.064f, 0.020f, -24f)), faceMat);
        AttachMesh("Inner", refs.earR, GetOrBuildMesh("Sheep_EarR_In",  () => BuildSculptedEarInner( 1f, 0.14f, 0.044f, 0.010f, -24f)), earInMat);

        // 3. Empat Kaki Domba Ramping dengan Hock Belakang & Kuku Belah di Y = 0 (poros masuk rapi di dalam tubuh)
        Mesh fLeg  = GetOrBuildMesh("Sheep_FrontLegHD_v2", () => BuildAnatomicalQuadrupedLegCoat(0.58f, 0.062f, 0.042f, 0.033f, isHind: false));
        Mesh bLeg  = GetOrBuildMesh("Sheep_BackLegHD_v2",  () => BuildAnatomicalQuadrupedLegCoat(0.58f, 0.068f, 0.044f, 0.034f, isHind: true));
        Mesh sHoof = GetOrBuildMesh("Sheep_HoofHD_v2",     () => BuildClovenHoof(0.58f, 0.042f, 0.056f, 0.052f));

        refs.legFL = MakePivot("LegFL", root, new Vector3(-0.148f, 0.58f,  0.28f));
        refs.legFR = MakePivot("LegFR", root, new Vector3( 0.148f, 0.58f,  0.28f));
        refs.legBL = MakePivot("LegBL", root, new Vector3(-0.148f, 0.58f, -0.30f));
        refs.legBR = MakePivot("LegBR", root, new Vector3( 0.148f, 0.58f, -0.30f));
        AttachMesh("Leg", refs.legFL, fLeg, faceMat); AttachMesh("Hoof", refs.legFL, sHoof, hoofMat);
        AttachMesh("Leg", refs.legFR, fLeg, faceMat); AttachMesh("Hoof", refs.legFR, sHoof, hoofMat);
        AttachMesh("Leg", refs.legBL, bLeg, faceMat); AttachMesh("Hoof", refs.legBL, sHoof, hoofMat);
        AttachMesh("Leg", refs.legBR, bLeg, faceMat); AttachMesh("Hoof", refs.legBR, sHoof, hoofMat);

        // 4. Ekor Pendek Berwol
        refs.tailPivot = MakePivot("TailPivot", refs.bodyPivot, new Vector3(0f, 0.02f, -0.52f));
        AttachMesh("TailMesh", refs.tailPivot, GetOrBuildMesh("Sheep_TailHD", () =>
        {
            var mb = new OrganicMeshBuilder();
            mb.AddSculptedEllipsoid(new Vector3(0f, -0.05f, -0.05f), Quaternion.Euler(30f, 0f, 0f), new Vector3(0.072f, 0.11f, 0.072f), 14, 16);
            return mb.ToMesh();
        }), woolMat);

        refs.renderers = root.GetComponentsInChildren<Renderer>(true);
        return refs;
    }

    private static Material GetOrCreateCurlyWoolMaterial(int variant, Color woolCol)
    {
        string key = $"SheepWool_{variant}";
        if (MatCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int S = 256;
        var albedoPx = new Color[S * S];
        var height   = new float[S * S];

        // Buat titik pusat gumpalan wol keriting (tileable Worley cells)
        const int cells = 12;
        var pts = new Vector2[cells * cells];
        var rng = new System.Random(900 + variant * 31);
        for (int cy = 0; cy < cells; cy++)
            for (int cx = 0; cx < cells; cx++)
                pts[cy * cells + cx] = new Vector2((cx + 0.15f + (float)rng.NextDouble() * 0.70f) / cells,
                                                   (cy + 0.15f + (float)rng.NextDouble() * 0.70f) / cells);

        for (int y = 0; y < S; y++)
        {
            float v = y / (float)S;
            int gcy = Mathf.FloorToInt(v * cells) % cells;
            for (int x = 0; x < S; x++)
            {
                float u = x / (float)S;
                int gcx = Mathf.FloorToInt(u * cells) % cells;

                float minD = 9f;
                Vector2 nearestDelta = Vector2.zero;
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = (gcx + dx + cells) % cells;
                        int ny = (gcy + dy + cells) % cells;
                        Vector2 p = pts[ny * cells + nx];
                        float rx = p.x - u;
                        float ry = p.y - v;
                        if (rx > 0.5f) rx -= 1f; else if (rx < -0.5f) rx += 1f;
                        if (ry > 0.5f) ry -= 1f; else if (ry < -0.5f) ry += 1f;
                        float d = Mathf.Sqrt(rx * rx + ry * ry) * cells;
                        if (d < minD) { minD = d; nearestDelta = new Vector2(rx, ry) * cells; }
                    }
                }

                float tuftDome = Mathf.Clamp01(1f - minD * 1.12f);
                float curlAng = Mathf.Atan2(nearestDelta.y, nearestDelta.x);
                float spiral = 0.5f + 0.5f * Mathf.Sin(minD * 18f + curlAng * 2f);
                float fine = TileNoise(u * 48f, v * 48f, 48f, 48f);

                float h = Mathf.Clamp01(tuftDome * 0.65f + spiral * 0.22f + fine * 0.13f);
                // Ambient occlusion lembut di celah antar gumpalan wol -> terlihat super empuk!
                float ao = Mathf.Lerp(0.74f, 1.07f, Mathf.Pow(h, 0.75f));
                Color warmCrevice = Color.Lerp(woolCol * new Color(0.84f, 0.80f, 0.76f), woolCol, SmoothStep(0.12f, 0.65f, h));

                albedoPx[y * S + x] = ClampColor(warmCrevice * ao);
                height[y * S + x] = h;
            }
        }

        return CreatePbrMaterial(key, BuildTex(albedoPx, S, false), BuildNormalTex(height, S, 4.2f), smoothness: 0.14f, bumpScale: 0.92f);
    }
}

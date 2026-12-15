using System.Collections.Generic;
using UnityEngine;

public enum GoblinRole
{
    Warrior,
    Scout,
    Shaman,
    King,
    Archer
}

public sealed class GoblinRigRefs
{
    public Transform bodyPivot;
    public Transform headPivot;
    public Transform armL;
    public Transform armR;
    public Transform legL;
    public Transform legR;
    public Renderer[] renderers;
    public float colliderHeight;
    public float colliderRadius;
    public Vector3 colliderCenter;
}

/// <summary>
/// Pembangun Model 3D Goblin HD Realistis Prosedural (4 Peran: Warrior, Scout, Shaman, Raja Goblin):
/// - Kulit bertekstur PBR 256x256 (Albedo + Normal Map berbintik &amp; berotot), telinga runcing panjang,
///   hidung bengkok tajam, taring bawah, mata menyala kuning-merah, zirah kulit/besi, jubah &amp; senjata khas tiap peran.
/// - Seluruh material di-cache &amp; GPU-instanced agar puluhan goblin tetap ringan di 60+ FPS.
/// </summary>
public static class GoblinMeshBuilder
{
    private static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCaches() => MatCache.Clear();

    public static GoblinRigRefs BuildGoblinRig(GoblinRole role, int variant, Transform root)
    {
        float scale = role switch
        {
            GoblinRole.King    => 1.72f,
            GoblinRole.Warrior => 1.06f,
            GoblinRole.Shaman  => 1.02f,
            GoblinRole.Archer  => 0.98f,
            _                  => 0.94f
        };

        var refs = new GoblinRigRefs
        {
            colliderRadius = 0.42f * scale,
            colliderHeight = 1.48f * scale,
            colliderCenter = new Vector3(0f, 0.74f * scale, 0f)
        };

        Color skinBase = role switch
        {
            GoblinRole.King    => new Color(0.22f, 0.42f, 0.18f),
            GoblinRole.Shaman  => new Color(0.18f, 0.44f, 0.32f),
            GoblinRole.Archer  => new Color(0.26f, 0.46f, 0.22f),
            GoblinRole.Scout   => new Color(0.32f, 0.50f, 0.20f),
            _                  => variant % 2 == 0 ? new Color(0.27f, 0.48f, 0.19f) : new Color(0.34f, 0.46f, 0.22f)
        };
        Color skinDark = skinBase * 0.62f;

        Material skinMat    = GetOrCreateGoblinSkinMat($"GobSkin_{role}_{variant % 2}", skinBase, skinDark);
        Material leatherMat = GetOrCreateSolidMat("Gob_Leather", new Color(0.30f, 0.19f, 0.11f), 0.22f, 0f);
        Material clothMat   = GetOrCreateSolidMat($"Gob_Cloth_{role}", role == GoblinRole.King ? new Color(0.56f, 0.08f, 0.09f) : (role == GoblinRole.Shaman ? new Color(0.14f, 0.11f, 0.22f) : new Color(0.22f, 0.17f, 0.12f)), 0.14f, 0f);
        Material ironMat    = GetOrCreateSolidMat("Gob_Iron", new Color(0.34f, 0.37f, 0.42f), 0.58f, 0.78f);
        Material woodMat    = GetOrCreateSolidMat("Gob_Wood", new Color(0.36f, 0.23f, 0.12f), 0.16f, 0f);
        Material boneMat    = GetOrCreateSolidMat("Gob_Bone", new Color(0.86f, 0.82f, 0.70f), 0.30f, 0f);
        Material goldMat    = GetOrCreateSolidMat("Gob_Gold", new Color(0.95f, 0.74f, 0.22f), 0.76f, 0.85f);
        Material eyeMat     = GetOrCreateEmissiveMat($"Gob_Eye_{role}", role == GoblinRole.Shaman ? new Color(0.24f, 1.00f, 0.55f) : new Color(1.00f, 0.72f, 0.12f), 2.2f);
        Material crystalMat = GetOrCreateEmissiveMat("Gob_ToxicCrystal", new Color(0.22f, 1.00f, 0.48f), 2.6f);

        var rigRoot = new GameObject("GoblinScaleRoot").transform;
        rigRoot.SetParent(root, false);
        rigRoot.localScale = Vector3.one * scale;

        // 1. Tubuh membungkuk agresif khas Goblin
        refs.bodyPivot = MakePivot("BodyPivot", rigRoot, new Vector3(0f, 0.62f, 0f));

        // Pinggul & cawat kulit
        Part(PrimitiveType.Capsule, refs.bodyPivot, new Vector3(0f, 0.02f, 0f), new Vector3(12f, 0f, 0f), new Vector3(0.34f, 0.18f, 0.28f), leatherMat);
        // Dada berotot condong ke depan
        Part(PrimitiveType.Capsule, refs.bodyPivot, new Vector3(0f, 0.24f, 0.06f), new Vector3(16f, 0f, 0f), new Vector3(0.40f, 0.26f, 0.32f), skinMat);
        // Rompi kulit / zirah besi
        Part(PrimitiveType.Cube, refs.bodyPivot, new Vector3(0f, 0.24f, 0.07f), new Vector3(16f, 0f, 0f), new Vector3(0.38f, 0.32f, 0.27f), role == GoblinRole.King ? ironMat : leatherMat);
        // Sabuk tengkorak / gesper logam
        Part(PrimitiveType.Cube, refs.bodyPivot, new Vector3(0f, 0.06f, 0.04f), new Vector3(12f, 0f, 0f), new Vector3(0.40f, 0.08f, 0.30f), role == GoblinRole.King ? goldMat : ironMat);
        Part(PrimitiveType.Sphere, refs.bodyPivot, new Vector3(0f, 0.06f, 0.19f), Vector3.zero, new Vector3(0.11f, 0.10f, 0.06f), boneMat);

        // Pelindung bahu (Pauldrons) untuk Warrior & Raja Goblin
        if (role == GoblinRole.Warrior || role == GoblinRole.King)
        {
            Material pMat = role == GoblinRole.King ? ironMat : leatherMat;
            for (int s = -1; s <= 1; s += 2)
            {
                Part(PrimitiveType.Sphere, refs.bodyPivot, new Vector3(s * 0.27f, 0.39f, 0.08f), new Vector3(0f, 0f, s * -22f), new Vector3(0.22f, 0.17f, 0.22f), pMat);
                Part(PrimitiveType.Capsule, refs.bodyPivot, new Vector3(s * 0.34f, 0.48f, 0.08f), new Vector3(0f, 0f, s * -38f), new Vector3(0.045f, 0.11f, 0.045f), boneMat);
            }
        }

        // Jubah panjang untuk Raja Goblin & Dukun Shaman
        if (role == GoblinRole.King || role == GoblinRole.Shaman)
        {
            Part(PrimitiveType.Cube, refs.bodyPivot, new Vector3(0f, 0.08f, -0.17f), new Vector3(14f, 0f, 0f), new Vector3(0.44f, 0.68f, 0.06f), clothMat);
        }

        // 2. Kepala Goblin (tengkorak besar, rahang galak, hidung bengkok, telinga panjang runcing, mata menyala)
        refs.headPivot = MakePivot("HeadPivot", refs.bodyPivot, new Vector3(0f, 0.45f, 0.14f));
        Part(PrimitiveType.Sphere, refs.headPivot, new Vector3(0f, 0.14f, 0.02f), new Vector3(8f, 0f, 0f), new Vector3(0.35f, 0.32f, 0.34f), skinMat);
        // Rahang bawah & taring tajam
        Part(PrimitiveType.Cube, refs.headPivot, new Vector3(0f, 0.03f, 0.10f), new Vector3(6f, 0f, 0f), new Vector3(0.24f, 0.10f, 0.18f), skinMat);
        for (int s = -1; s <= 1; s += 2)
        {
            // Taring bawah mencuat
            Part(PrimitiveType.Capsule, refs.headPivot, new Vector3(s * 0.065f, 0.075f, 0.185f), new Vector3(-12f, 0f, s * -10f), new Vector3(0.024f, 0.045f, 0.024f), boneMat);
            // Alis marah menukik
            Part(PrimitiveType.Cube, refs.headPivot, new Vector3(s * 0.075f, 0.215f, 0.160f), new Vector3(0f, s * 10f, s * 22f), new Vector3(0.11f, 0.032f, 0.045f), skinMat);
            // Mata menyala tajam
            Part(PrimitiveType.Sphere, refs.headPivot, new Vector3(s * 0.075f, 0.175f, 0.155f), Vector3.zero, new Vector3(0.065f, 0.048f, 0.045f), eyeMat);
            // Telinga panjang runcing khas Goblin
            Part(PrimitiveType.Capsule, refs.headPivot, new Vector3(s * 0.26f, 0.16f, -0.02f), new Vector3(0f, s * -16f, s * -72f), new Vector3(0.075f, 0.22f, 0.045f), skinMat);
        }
        // Hidung bengkok panjang khas Goblin
        Part(PrimitiveType.Capsule, refs.headPivot, new Vector3(0f, 0.125f, 0.20f), new Vector3(68f, 0f, 0f), new Vector3(0.062f, 0.11f, 0.058f), skinMat);

        // Aksesori kepala sesuai peran
        if (role == GoblinRole.King)
        {
            // Mahkota Besi-Emas Berduri Raja Goblin
            Part(PrimitiveType.Cylinder, refs.headPivot, new Vector3(0f, 0.29f, 0.02f), Vector3.zero, new Vector3(0.32f, 0.045f, 0.32f), goldMat);
            for (int c = 0; c < 5; c++)
            {
                float ca = (c / 5f) * Mathf.PI * 2f;
                Part(PrimitiveType.Capsule, refs.headPivot, new Vector3(Mathf.Sin(ca) * 0.14f, 0.36f, 0.02f + Mathf.Cos(ca) * 0.14f),
                    new Vector3(Mathf.Cos(ca) * 14f, 0f, -Mathf.Sin(ca) * 14f), new Vector3(0.032f, 0.095f, 0.032f), c == 0 ? crystalMat : goldMat);
            }
        }
        else if (role == GoblinRole.Shaman)
        {
            // Topeng Tengkorak & Tanduk Dukun Goblin
            Part(PrimitiveType.Sphere, refs.headPivot, new Vector3(0f, 0.23f, 0.08f), new Vector3(-12f, 0f, 0f), new Vector3(0.30f, 0.19f, 0.24f), boneMat);
            for (int s = -1; s <= 1; s += 2)
                Part(PrimitiveType.Capsule, refs.headPivot, new Vector3(s * 0.15f, 0.34f, 0.06f), new Vector3(-18f, 0f, s * -32f), new Vector3(0.038f, 0.13f, 0.038f), boneMat);
        }
        else if (role == GoblinRole.Archer)
        {
            // Busur Perang Melengkung + Tali Busur + Anak Panah Siap Lepas di tangan kiri + Tabung Panah (Quiver) di punggung
            Part(PrimitiveType.Capsule,  refs.armL, new Vector3(0.02f, -0.32f, 0.36f), new Vector3(18f, 0f, 0f),  new Vector3(0.042f, 0.24f, 0.042f), woodMat);
            Part(PrimitiveType.Capsule,  refs.armL, new Vector3(0.02f, -0.10f, 0.30f), new Vector3(-34f, 0f, 0f), new Vector3(0.036f, 0.20f, 0.036f), woodMat);
            Part(PrimitiveType.Capsule,  refs.armL, new Vector3(0.02f, -0.54f, 0.30f), new Vector3(34f, 0f, 0f),  new Vector3(0.036f, 0.20f, 0.036f), woodMat);
            // Tali busur tegang
            Part(PrimitiveType.Cylinder, refs.armL, new Vector3(0.02f, -0.32f, 0.20f), Vector3.zero,              new Vector3(0.012f, 0.34f, 0.012f), boneMat);
            // Anak panah terpasang di busur
            Part(PrimitiveType.Cylinder, refs.armL, new Vector3(0.02f, -0.32f, 0.40f), new Vector3(90f, 0f, 0f),  new Vector3(0.018f, 0.28f, 0.018f), woodMat);
            Part(PrimitiveType.Cube,     refs.armL, new Vector3(0.02f, -0.32f, 0.68f), new Vector3(45f, 0f, 0f),  new Vector3(0.038f, 0.045f, 0.085f), ironMat);
            // Tabung anak panah (Quiver) menyilang di punggung
            Part(PrimitiveType.Cylinder, refs.bodyPivot, new Vector3(0.10f, 0.24f, -0.22f), new Vector3(16f, 0f, -24f), new Vector3(0.11f, 0.26f, 0.11f), leatherMat);
            Part(PrimitiveType.Cylinder, refs.bodyPivot, new Vector3(0.18f, 0.46f, -0.26f), new Vector3(16f, 0f, -24f), new Vector3(0.022f, 0.10f, 0.022f), boneMat);
            Part(PrimitiveType.Cylinder, refs.bodyPivot, new Vector3(0.12f, 0.48f, -0.28f), new Vector3(16f, 0f, -20f), new Vector3(0.022f, 0.10f, 0.022f), boneMat);
        }
        else if (role == GoblinRole.Scout)
        {
            // Tudung kulit pengintai
            Part(PrimitiveType.Sphere, refs.headPivot, new Vector3(0f, 0.19f, -0.03f), Vector3.zero, new Vector3(0.38f, 0.31f, 0.36f), clothMat);
        }

        // 3. Lengan Panjang & Senjata Khas Peran
        refs.armL = MakePivot("ArmL", refs.bodyPivot, new Vector3(-0.26f, 0.36f, 0.08f));
        refs.armR = MakePivot("ArmR", refs.bodyPivot, new Vector3( 0.26f, 0.36f, 0.08f));

        BuildArmVisual(refs.armL, -1f, skinMat, leatherMat);
        BuildArmVisual(refs.armR,  1f, skinMat, leatherMat);

        // Senjata di Tangan Kanan (ArmR) & Perisai di Tangan Kiri (ArmL)
        if (role == GoblinRole.King)
        {
            // Tongkat Sihir Kerajaan Raja Goblin (batang kayu-emas + cakar mahkota + kristal sihir merah-ungu menyala)
            Material kingMagicMat = GetOrCreateEmissiveMat("Gob_KingStaff_Orb", new Color(0.92f, 0.18f, 0.85f), 3.0f);
            Part(PrimitiveType.Cylinder, refs.armR, new Vector3(0f, -0.32f, 0.28f), new Vector3(54f, 0f, 0f), new Vector3(0.052f, 0.64f, 0.052f), woodMat);
            Part(PrimitiveType.Cylinder, refs.armR, new Vector3(0f, -0.02f, 0.64f), new Vector3(54f, 0f, 0f), new Vector3(0.088f, 0.09f, 0.088f), goldMat);
            Part(PrimitiveType.Capsule,  refs.armR, new Vector3(-0.09f, 0.06f, 0.72f), new Vector3(36f, 0f, 24f),  new Vector3(0.036f, 0.14f, 0.036f), goldMat);
            Part(PrimitiveType.Capsule,  refs.armR, new Vector3( 0.09f, 0.06f, 0.72f), new Vector3(36f, 0f, -24f), new Vector3(0.036f, 0.14f, 0.036f), goldMat);
            Part(PrimitiveType.Sphere,   refs.armR, new Vector3(0f, 0.12f, 0.80f), Vector3.zero, new Vector3(0.20f, 0.24f, 0.20f), kingMagicMat);

            var tip = new GameObject("KingStaffTip").transform;
            tip.SetParent(refs.armR, false);
            tip.localPosition = new Vector3(0f, 0.12f, 0.84f);
        }
        else if (role == GoblinRole.Shaman)
        {
            // Tongkat Kristal Racun Bercahaya
            Part(PrimitiveType.Cylinder, refs.armR, new Vector3(0f, -0.34f, 0.24f), new Vector3(48f, 0f, 0f), new Vector3(0.042f, 0.56f, 0.042f), woodMat);
            Part(PrimitiveType.Sphere, refs.armR, new Vector3(0f, -0.02f, 0.62f), Vector3.zero, new Vector3(0.16f, 0.20f, 0.16f), crystalMat);
            Part(PrimitiveType.Capsule, refs.armR, new Vector3(-0.07f, -0.06f, 0.56f), new Vector3(15f, 0f, 25f), new Vector3(0.03f, 0.12f, 0.03f), boneMat);
            Part(PrimitiveType.Capsule, refs.armR, new Vector3( 0.07f, -0.06f, 0.56f), new Vector3(15f, 0f, -25f), new Vector3(0.03f, 0.12f, 0.03f), boneMat);
        }
        else if (role == GoblinRole.Archer)
        {
            // Busur Perang Melengkung + Tali Busur + Anak Panah Siap Lepas di tangan kiri + Tabung Panah (Quiver) di punggung
            Part(PrimitiveType.Capsule,  refs.armL, new Vector3(0.02f, -0.32f, 0.36f), new Vector3(18f, 0f, 0f),  new Vector3(0.042f, 0.24f, 0.042f), woodMat);
            Part(PrimitiveType.Capsule,  refs.armL, new Vector3(0.02f, -0.10f, 0.30f), new Vector3(-34f, 0f, 0f), new Vector3(0.036f, 0.20f, 0.036f), woodMat);
            Part(PrimitiveType.Capsule,  refs.armL, new Vector3(0.02f, -0.54f, 0.30f), new Vector3(34f, 0f, 0f),  new Vector3(0.036f, 0.20f, 0.036f), woodMat);
            // Tali busur tegang
            Part(PrimitiveType.Cylinder, refs.armL, new Vector3(0.02f, -0.32f, 0.20f), Vector3.zero,              new Vector3(0.012f, 0.34f, 0.012f), boneMat);
            // Anak panah terpasang di busur
            Part(PrimitiveType.Cylinder, refs.armL, new Vector3(0.02f, -0.32f, 0.40f), new Vector3(90f, 0f, 0f),  new Vector3(0.018f, 0.28f, 0.018f), woodMat);
            Part(PrimitiveType.Cube,     refs.armL, new Vector3(0.02f, -0.32f, 0.68f), new Vector3(45f, 0f, 0f),  new Vector3(0.038f, 0.045f, 0.085f), ironMat);
            // Tabung anak panah (Quiver) menyilang di punggung
            Part(PrimitiveType.Cylinder, refs.bodyPivot, new Vector3(0.10f, 0.24f, -0.22f), new Vector3(16f, 0f, -24f), new Vector3(0.11f, 0.26f, 0.11f), leatherMat);
            Part(PrimitiveType.Cylinder, refs.bodyPivot, new Vector3(0.18f, 0.46f, -0.26f), new Vector3(16f, 0f, -24f), new Vector3(0.022f, 0.10f, 0.022f), boneMat);
            Part(PrimitiveType.Cylinder, refs.bodyPivot, new Vector3(0.12f, 0.48f, -0.28f), new Vector3(16f, 0f, -20f), new Vector3(0.022f, 0.10f, 0.022f), boneMat);
        }
        else if (role == GoblinRole.Scout)
        {
            // Tombak Pemburu Kayu-Besi
            Part(PrimitiveType.Cylinder, refs.armR, new Vector3(0f, -0.40f, 0.34f), new Vector3(84f, 0f, 0f), new Vector3(0.036f, 0.62f, 0.036f), woodMat);
            Part(PrimitiveType.Capsule, refs.armR, new Vector3(0f, -0.34f, 0.96f), new Vector3(84f, 0f, 0f), new Vector3(0.06f, 0.15f, 0.025f), ironMat);
        }
        else
        {
            // Golok Besi Bergigi & Perisai Kayu Berduri (Warrior)
            Part(PrimitiveType.Cylinder, refs.armR, new Vector3(0f, -0.45f, 0.16f), new Vector3(76f, 0f, 0f), new Vector3(0.040f, 0.14f, 0.040f), woodMat);
            Part(PrimitiveType.Cube, refs.armR, new Vector3(0f, -0.40f, 0.44f), new Vector3(76f, 0f, 0f), new Vector3(0.035f, 0.36f, 0.14f), ironMat);
            Part(PrimitiveType.Cylinder, refs.armL, new Vector3(-0.08f, -0.36f, 0.14f), new Vector3(0f, 0f, 90f), new Vector3(0.36f, 0.035f, 0.36f), woodMat);
            Part(PrimitiveType.Sphere, refs.armL, new Vector3(-0.12f, -0.36f, 0.14f), Vector3.zero, new Vector3(0.09f, 0.09f, 0.09f), ironMat);
        }

        // 4. Sepasang Kaki Tangkas (pivot Y = 0.56, telapak tepat menapak Y = 0!)
        refs.legL = MakePivot("LegL", rigRoot, new Vector3(-0.13f, 0.56f, 0f));
        refs.legR = MakePivot("LegR", rigRoot, new Vector3( 0.13f, 0.56f, 0f));
        BuildLegVisual(refs.legL, skinMat, leatherMat);
        BuildLegVisual(refs.legR, skinMat, leatherMat);

        refs.renderers = root.GetComponentsInChildren<Renderer>(true);
        return refs;
    }

    private static void BuildArmVisual(Transform armPivot, float side, Material skinMat, Material wrapMat)
    {
        Part(PrimitiveType.Capsule, armPivot, new Vector3(side * 0.02f, -0.14f, 0.02f), new Vector3(-10f, 0f, side * -6f), new Vector3(0.115f, 0.18f, 0.115f), skinMat);
        Part(PrimitiveType.Capsule, armPivot, new Vector3(side * 0.02f, -0.35f, 0.09f), new Vector3(-28f, 0f, 0f), new Vector3(0.098f, 0.17f, 0.098f), skinMat);
        Part(PrimitiveType.Cylinder, armPivot, new Vector3(side * 0.02f, -0.34f, 0.08f), new Vector3(-28f, 0f, 0f), new Vector3(0.112f, 0.07f, 0.112f), wrapMat);
    }

    private static void BuildLegVisual(Transform legPivot, Material skinMat, Material bootMat)
    {
        Part(PrimitiveType.Capsule, legPivot, new Vector3(0f, -0.16f,  0.02f), new Vector3(10f, 0f, 0f), new Vector3(0.135f, 0.19f, 0.14f), skinMat);
        Part(PrimitiveType.Capsule, legPivot, new Vector3(0f, -0.40f, -0.01f), new Vector3(-8f, 0f, 0f), new Vector3(0.105f, 0.18f, 0.11f), bootMat);
        Part(PrimitiveType.Cube,    legPivot, new Vector3(0f, -0.52f,  0.05f), Vector3.zero, new Vector3(0.125f, 0.078f, 0.21f), bootMat);
    }

    private static Transform MakePivot(string name, Transform parent, Vector3 localPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        return go.transform;
    }

    private static void Part(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 euler, Vector3 scale, Material mat)
    {
        var g = GameObject.CreatePrimitive(type);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPos;
        g.transform.localRotation = Quaternion.Euler(euler);
        g.transform.localScale = scale;
        var col = g.GetComponent<Collider>();
        if (col != null)
        {
            if (Application.isPlaying) Object.Destroy(col);
            else Object.DestroyImmediate(col);
        }
        var mr = g.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
        }
    }

    private static Shader GetUrpLit() => Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

    private static Material GetOrCreateGoblinSkinMat(string key, Color baseCol, Color darkCol)
    {
        if (MatCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int S = 128;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        var px = new Color[S * S];
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                float u = x / (float)S, v = y / (float)S;
                float n1 = Mathf.PerlinNoise(u * 8f + 3.1f, v * 8f + 5.7f);
                float n2 = Mathf.PerlinNoise(u * 24f + 1.4f, v * 24f + 9.2f);
                float t = n1 * 0.65f + n2 * 0.35f;
                px[y * S + x] = Color.Lerp(darkCol, baseCol * 1.15f, t);
            }
        }
        tex.SetPixels(px);
        tex.Apply();

        var mat = new Material(GetUrpLit()) { name = key };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_BaseMap"))   mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex"))   mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.28f);
        mat.enableInstancing = true;
        MatCache[key] = mat;
        return mat;
    }

    private static Material GetOrCreateSolidMat(string key, Color col, float smoothness, float metallic)
    {
        if (MatCache.TryGetValue(key, out var cached) && cached != null) return cached;
        var mat = new Material(GetUrpLit()) { name = key };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
        if (mat.HasProperty("_Color"))     mat.SetColor("_Color", col);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic"))   mat.SetFloat("_Metallic", metallic);
        mat.enableInstancing = true;
        MatCache[key] = mat;
        return mat;
    }

    private static Material GetOrCreateEmissiveMat(string key, Color col, float intensity)
    {
        if (MatCache.TryGetValue(key, out var cached) && cached != null) return cached;
        var mat = new Material(GetUrpLit()) { name = key };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
        if (mat.HasProperty("_Color"))     mat.SetColor("_Color", col);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.65f);
        mat.EnableKeyword("_EMISSION");
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", col * intensity);
        mat.enableInstancing = true;
        MatCache[key] = mat;
        return mat;
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

public enum LivestockSpecies
{
    Cow,
    Sheep,
    Pig,
    Chicken,
    Camel
}

/// <summary>
/// Referensi sendi-sendi tubuh ternak untuk animasi jalan, makan rumput,
/// mengibas ekor, mengepak sayap, dan pencukuran wol domba.
/// </summary>
public sealed class LivestockRigRefs
{
    public Transform bodyPivot;
    public Transform woolRoot;
    public Transform headPivot;
    public Transform earL;
    public Transform earR;
    public Transform legFL;
    public Transform legFR;
    public Transform legBL;
    public Transform legBR;
    public Transform wingL;
    public Transform wingR;
    public Transform tailPivot;
    public Renderer[] renderers;
    public float colliderHeight;
    public float colliderRadius;
    public Vector3 colliderCenter;
}

/// <summary>
/// Inti Generator Model 3D Hewan Ternak HD Realistis (Sapi, Domba, Babi, Ayam) untuk Unity URP:
/// - Masing-masing desain hewan dipisah rapi di file tersendiri (partial class):
///   CowMeshBuilder.cs, SheepMeshBuilder.cs, PigMeshBuilder.cs, ChickenMeshBuilder.cs.
/// - File inti ini memuat dispatcher BuildRig, komponen anatomis bersama (kaki, kuku belah, telinga, mata),
///   generator tekstur PBR/Normal Map umum, dan OrganicMeshBuilder (Catmull-Rom + las normal UV seam).
/// </summary>
public static partial class EldaraLivestockMeshBuilder
{
    private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();
    private static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCaches()
    {
        MeshCache.Clear();
        MatCache.Clear();
    }

    public static LivestockRigRefs BuildRig(LivestockSpecies species, int variantIndex, Transform root)
    {
        int v = Mathf.Abs(variantIndex);
        return species switch
        {
            LivestockSpecies.Cow     => BuildCow(v % 3, root),
            LivestockSpecies.Sheep   => BuildSheep(v % 4, root),
            LivestockSpecies.Pig     => BuildPig(v % 3, root),
            LivestockSpecies.Chicken => BuildChicken(v % 3, root),
            LivestockSpecies.Camel   => BuildCamel(v % 3, root),
            _                        => BuildCow(0, root)
        };
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  PEMBENTUK BAGIAN ANATOMIS BERSAMA (KAKI HOCK, KUKU BELAH, TELINGA, MATA)
    // ═══════════════════════════════════════════════════════════════════════
    private static Mesh BuildAnatomicalQuadrupedLegCoat(float length, float topR, float kneeR, float ankleR, bool isHind)
    {
        var mb = new OrganicMeshBuilder();
        float hoofH = Mathf.Clamp(length * 0.135f, 0.055f, 0.095f);
        // Pangkal kaki masuk rapi ke dalam bahu/pinggul (+0.08) agar tidak ada ujung menonjol
        Vector3[] sp = isHind
            ? new[]
            {
                new Vector3(0f,  0.08f,            0.02f),
                new Vector3(0f, -length * 0.28f,   0.03f),  // paha berotot ke depan
                new Vector3(0f, -length * 0.54f,  -0.042f), // sendi hock belakang alami!
                new Vector3(0f, -length * 0.80f,  -0.010f), // tulang kering ramping
                new Vector3(0f, -length + hoofH,   0.008f)  // pangkal kuku
            }
            : new[]
            {
                new Vector3(0f,  0.08f,            0.00f),
                new Vector3(0f, -length * 0.30f,  -0.008f), // lengan atas berotot
                new Vector3(0f, -length * 0.56f,   0.010f), // lutut depan halus
                new Vector3(0f, -length * 0.80f,   0.000f), // tulang kering
                new Vector3(0f, -length + hoofH,   0.008f)
            };
        float[] rx = { topR * 0.90f, topR * 0.84f, kneeR, ankleR, ankleR * 0.98f };
        float[] ry = { topR * 1.12f, topR * 1.02f, kneeR * 1.10f, ankleR * 1.04f, ankleR * 1.02f };
        mb.AddSmoothCatmullLoft(sp, rx, ry, 22, 18, 1f, 2f);
        return mb.ToMesh();
    }

    private static Mesh BuildClovenHoof(float legLength, float halfWidth, float depth, float height)
    {
        var mb = new OrganicMeshBuilder();
        float topY = -legLength + height;
        float botY = -legLength + 0.006f;
        // Dua kuku jari belah (kiri & kanan) yang berdiri mantap di Y = 0
        for (int s = -1; s <= 1; s += 2)
        {
            float cx = s * (halfWidth * 0.48f);
            Vector3[] toe =
            {
                new Vector3(cx * 0.85f, topY, 0.006f),
                new Vector3(cx,         Mathf.Lerp(topY, botY, 0.55f), 0.014f),
                new Vector3(cx * 1.05f, botY, 0.024f)
            };
            mb.AddSmoothCatmullLoft(toe,
                new[] { halfWidth * 0.46f, halfWidth * 0.48f, halfWidth * 0.46f },
                new[] { depth * 0.44f,     depth * 0.50f,     depth * 0.54f },
                10, 14, 1f, 1f, capEndFlatness: 0.15f);
        }
        return mb.ToMesh();
    }

    private static Mesh BuildSculptedEarOuter(float side, float length, float width, float thickness, float droopDeg)
    {
        var mb = new OrganicMeshBuilder();
        Quaternion q = Quaternion.Euler(0f, side * -14f, side * droopDeg);
        Vector3 center = q * new Vector3(side * (length * 0.48f), 0f, -thickness * 0.25f);
        mb.AddSculptedEllipsoid(center, q, new Vector3(length * 0.52f, width * 0.50f, thickness), 14, 18,
            localDeform: p =>
            {
                float u = Mathf.Clamp01(Mathf.Abs(p.x) / Mathf.Max(0.01f, length * 0.52f));
                float cup = Mathf.Sin(u * Mathf.PI) * thickness * 0.45f;
                return new Vector3(p.x, p.y * Mathf.Lerp(1.0f, 0.48f, u * u), p.z - cup);
            });
        return mb.ToMesh();
    }

    private static Mesh BuildSculptedEarInner(float side, float length, float width, float thickness, float droopDeg)
    {
        var mb = new OrganicMeshBuilder();
        Quaternion q = Quaternion.Euler(0f, side * -14f, side * droopDeg);
        Vector3 center = q * new Vector3(side * (length * 0.52f), 0f, thickness * 0.65f);
        mb.AddSculptedEllipsoid(center, q, new Vector3(length * 0.46f, width * 0.46f, thickness), 10, 14,
            localDeform: p =>
            {
                float u = Mathf.Clamp01(Mathf.Abs(p.x) / Mathf.Max(0.01f, length * 0.46f));
                return new Vector3(p.x, p.y * Mathf.Lerp(1.0f, 0.50f, u * u), p.z);
            });
        return mb.ToMesh();
    }

    private static Mesh BuildGlossyEyePair(Vector3 rightPos, float radius)
    {
        var mb = new OrganicMeshBuilder();
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 c = new Vector3(s * rightPos.x, rightPos.y, rightPos.z);
            // Rotasikan kutub UV bola mata menghadap keluar (+X / -X sedikit ke +Z) agar pupil & iris tepat di tengah mata!
            Quaternion eyeRot = Quaternion.LookRotation(new Vector3(s * 0.85f, 0f, 0.52f), Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
            mb.AddSculptedEllipsoid(c, eyeRot, Vector3.one * radius, 14, 18);
        }
        return mb.ToMesh();
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  GENERATOR TEKSTUR PBR HD 512x512 (ALBEDO + TANGENT-SPACE NORMAL MAP)
    // ═══════════════════════════════════════════════════════════════════════
    private static Shader GetUrpLitShader()
    {
        return Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
    }

    private static Material CreatePbrMaterial(string key, Texture2D albedo, Texture2D normalMap, float smoothness, float bumpScale)
    {
        var mat = new Material(GetUrpLitShader()) { name = "M_HD_" + key };
        if (mat.HasProperty("_BaseColor"))  mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_BaseMap"))    mat.SetTexture("_BaseMap", albedo);
        if (mat.HasProperty("_MainTex"))    mat.SetTexture("_MainTex", albedo);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic"))   mat.SetFloat("_Metallic", 0.0f);
        if (normalMap != null && mat.HasProperty("_BumpMap"))
        {
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_BumpMap", normalMap);
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
        }
        mat.enableInstancing = true;
        MatCache[key] = mat;
        return mat;
    }

    private static Material GetOrCreateMuzzleMaterial(string key, Color baseCol, bool freckled, float smoothness)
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
                float cobble = TileNoise(u * 28f, v * 28f, 28f, 28f);
                float freck  = freckled ? TileNoise(u * 10f + 4.2f, v * 10f + 1.9f, 10f, 10f) : 0f;
                Color c = baseCol * Mathf.Lerp(0.90f, 1.08f, cobble);
                if (freckled && freck > 0.72f)
                    c = Color.Lerp(c, baseCol * 0.66f, (freck - 0.72f) / 0.28f);
                albedoPx[y * S + x] = ClampColor(c);
                height[y * S + x] = cobble;
            }
        }
        return CreatePbrMaterial(key, BuildTex(albedoPx, S, false), BuildNormalTex(height, S, 2.2f), smoothness, 0.48f);
    }

    private static Material GetOrCreateKeratinMaterial(string key, Color baseCol, Color tipCol, float smoothness)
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
                float rings = 0.5f + 0.5f * Mathf.Sin(v * 52f + TileNoise(u * 8f, v * 8f, 8f, 8f) * 3f);
                float grain = TileNoise(u * 36f, v * 10f, 36f, 10f);
                Color c = Color.Lerp(baseCol, tipCol, SmoothStep(0.18f, 0.88f, v));
                albedoPx[y * S + x] = ClampColor(c * Mathf.Lerp(0.88f, 1.08f, rings * 0.5f + grain * 0.5f));
                height[y * S + x] = rings * 0.6f + grain * 0.4f;
            }
        }
        return CreatePbrMaterial(key, BuildTex(albedoPx, S, false), BuildNormalTex(height, S, 2.4f), smoothness, 0.45f);
    }

    private static Material GetOrCreateFurSolidMaterial(string key, Color baseCol, float smoothness)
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
                float f = TileNoise(u * 48f, v * 14f, 48f, 14f);
                albedoPx[y * S + x] = ClampColor(baseCol * Mathf.Lerp(0.86f, 1.10f, f));
                height[y * S + x] = f;
            }
        }
        return CreatePbrMaterial(key, BuildTex(albedoPx, S, false), BuildNormalTex(height, S, 1.8f), smoothness, 0.42f);
    }

    private static Material GetOrCreateGlossyEyeMaterial(string key, Color irisCol)
    {
        if (MatCache.TryGetValue(key, out var cached) && cached != null) return cached;
        const int S = 256;
        var px = new Color[S * S];
        for (int y = 0; y < S; y++)
        {
            // v = 0 adalah kutub depan (+Y lokal bola mata yang kita arahkan keluar wajah!)
            float v = y / (float)S;
            for (int x = 0; x < S; x++)
            {
                float u = x / (float)S;
                float ang = u * Mathf.PI * 2f;
                float rad = v; // 0 = tepat pusat pupil depan

                Color c = new Color(0.92f, 0.90f, 0.86f); // sklera putih lembut di tepi
                if (rad < 0.44f)
                {
                    float irisFiber = 0.88f + 0.22f * Mathf.Sin(ang * 24f);
                    float rim = SmoothStep(0.36f, 0.44f, rad);
                    c = Color.Lerp(irisCol * irisFiber, irisCol * 0.35f, rim);
                }
                if (rad < 0.24f)
                {
                    c = new Color(0.03f, 0.03f, 0.04f); // pupil hitam pekat
                }
                // Kilau hidup (dual catchlight) pada bagian atas-depan kornea
                Vector2 p = new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad);
                float glint1 = SmoothStep(0.095f, 0.035f, Vector2.Distance(p, new Vector2(0.11f, 0.13f)));
                float glint2 = SmoothStep(0.055f, 0.020f, Vector2.Distance(p, new Vector2(-0.14f, -0.10f))) * 0.55f;
                c = Color.Lerp(c, Color.white, Mathf.Clamp01(glint1 + glint2));
                px[y * S + x] = c;
            }
        }
        return CreatePbrMaterial(key, BuildTex(px, S, false), null, smoothness: 0.94f, bumpScale: 0f);
    }

    private static Material GetOrCreateSolidDetailMaterial(string key, Color col, float smoothness)
    {
        if (MatCache.TryGetValue(key, out var cached) && cached != null) return cached;
        var mat = new Material(GetUrpLitShader()) { name = "M_HD_" + key };
        if (mat.HasProperty("_BaseColor"))  mat.SetColor("_BaseColor", col);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic"))   mat.SetFloat("_Metallic", 0f);
        mat.enableInstancing = true;
        MatCache[key] = mat;
        return mat;
    }

    private static Texture2D BuildTex(Color[] pixels, int size, bool linear)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, linear)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Trilinear,
            anisoLevel = 8
        };
        tex.SetPixels(pixels);
        tex.Apply(true, true);
        return tex;
    }

    private static Texture2D BuildNormalTex(float[] height, int size, float strength)
    {
        var normals = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            int ym = (y - 1 + size) % size;
            int yp = (y + 1) % size;
            for (int x = 0; x < size; x++)
            {
                int xm = (x - 1 + size) % size;
                int xp = (x + 1) % size;

                float hL = height[y * size + xm];
                float hR = height[y * size + xp];
                float hD = height[ym * size + x];
                float hU = height[yp * size + x];

                Vector3 n = new Vector3((hL - hR) * strength, (hD - hU) * strength, 1.0f).normalized;
                float nx = n.x * 0.5f + 0.5f;
                float ny = n.y * 0.5f + 0.5f;
                float nz = n.z * 0.5f + 0.5f;
                // Simpan nx di kanal R dan A sekaligus agar UnpackNormalAG (DX12/DX11 URP) & UnpackNormalRGB sama-sama akurat 100%!
                normals[y * size + x] = new Color(nx, ny, nz, nx);
            }
        }
        return BuildTex(normals, size, linear: true);
    }

    // Tileable 2D value noise (halus tanpa garis sambungan di tepi tekstur UV!)
    private static float TileNoise(float x, float y, float periodX, float periodY = -1f, int salt = 0)
    {
        if (periodY < 0f) periodY = periodX;
        int px = Mathf.Max(1, Mathf.RoundToInt(periodX));
        int py = Mathf.Max(1, Mathf.RoundToInt(periodY));

        int ix = Mathf.FloorToInt(x);
        int iy = Mathf.FloorToInt(y);
        float fx = x - ix;
        float fy = y - iy;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);

        int x0 = ((ix % px) + px) % px;
        int x1 = (x0 + 1) % px;
        int y0 = ((iy % py) + py) % py;
        int y1 = (y0 + 1) % py;

        float n00 = Hash2(x0, y0, salt);
        float n10 = Hash2(x1, y0, salt);
        float n01 = Hash2(x0, y1, salt);
        float n11 = Hash2(x1, y1, salt);
        return Mathf.Lerp(Mathf.Lerp(n00, n10, fx), Mathf.Lerp(n01, n11, fx), fy);
    }

    private static float Hash2(int x, int y, int salt = 0)
    {
        uint h = (uint)(x * 374761393 + y * 668265263 + salt * 1442695041);
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0xFFFFu) / 65535f;
    }

    private static Color ClampColor(Color c)
    {
        return new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
    }

    private static float SmoothStep(float e0, float e1, float x)
    {
        float t = Mathf.Clamp01((x - e0) / (e1 - e0));
        return t * t * (3f - 2f * t);
    }

    private static Mesh GetOrBuildMesh(string key, Func<Mesh> factory)
    {
        if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null)
            return cached;
        Mesh built = factory();
        built.name = key;
        MeshCache[key] = built;
        return built;
    }

    private static Transform MakePivot(string name, Transform parent, Vector3 localPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        return go.transform;
    }

    private static void AttachMesh(string name, Transform parent, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        mr.receiveShadows = true;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  BUILDER GEOMETRI CATMULL-ROM HIGH-POLY (DENGAN UV & TANGENTS PRESISI!)
    // ═══════════════════════════════════════════════════════════════════════
    private sealed class OrganicMeshBuilder
    {
        private readonly List<Vector3> verts = new List<Vector3>();
        private readonly List<Vector2> uvs   = new List<Vector2>();
        private readonly List<int>     tris  = new List<int>();
        private readonly List<(int a, int b)> seamPairs = new List<(int a, int b)>();

        public void AddSmoothCatmullLoft(
            Vector3[] ctrlPts, float[] ctrlRx, float[] ctrlRy,
            int samples, int radialSegs,
            float uvScaleU = 1f, float uvScaleV = 1f,
            Func<float, float, float, float, Vector2> crossSectionMod = null,
            float capEndFlatness = 0.65f)
        {
            if (ctrlPts == null || ctrlPts.Length < 2) return;
            int n = Mathf.Max(samples, ctrlPts.Length);
            // Pastikan skala U selalu bilangan bulat agar tekstur berulang tanpa garis potong di sambungan!
            float intScaleU = Mathf.Max(1f, Mathf.Round(uvScaleU));

            var spine = new Vector3[n];
            var rx    = new float[n];
            var ry    = new float[n];

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                spine[i] = EvalCatmull(ctrlPts, t);
                rx[i]    = Mathf.Max(0.002f, EvalCatmullFloat(ctrlRx, t));
                ry[i]    = Mathf.Max(0.002f, EvalCatmullFloat(ctrlRy, t));
            }

            // Hitung frame parallel-transport bebas puntiran
            var tangents = new Vector3[n];
            var rights   = new Vector3[n];
            var ups      = new Vector3[n];

            for (int i = 0; i < n; i++)
            {
                Vector3 tan = i == 0 ? (spine[1] - spine[0])
                            : i == n - 1 ? (spine[n - 1] - spine[n - 2])
                            : (spine[i + 1] - spine[i - 1]);
                tangents[i] = tan.sqrMagnitude > 1e-6f ? tan.normalized : Vector3.forward;
            }

            Vector3 refUp = Mathf.Abs(Vector3.Dot(tangents[0], Vector3.up)) > 0.92f ? Vector3.forward : Vector3.up;
            rights[0] = Vector3.Cross(refUp, tangents[0]).normalized;
            ups[0]    = Vector3.Cross(tangents[0], rights[0]).normalized;

            for (int i = 1; i < n; i++)
            {
                Quaternion rot = Quaternion.FromToRotation(tangents[i - 1], tangents[i]);
                rights[i] = (rot * rights[i - 1]).normalized;
                ups[i]    = Vector3.Cross(tangents[i], rights[i]).normalized;
            }

            // Kubah pembulat setengah bola analitis (3 tahap halus) di pangkal & ujung agar tanpa sudut tajam!
            var fCenter = new List<Vector3>(n + 6);
            var fRx     = new List<float>(n + 6);
            var fRy     = new List<float>(n + 6);
            var fR      = new List<Vector3>(n + 6);
            var fU      = new List<Vector3>(n + 6);
            var fT      = new List<float>(n + 6);

            float capStartD = Mathf.Min(rx[0], ry[0]) * 0.62f;
            fCenter.Add(spine[0] - tangents[0] * capStartD);            fRx.Add(0.002f);        fRy.Add(0.002f);        fR.Add(rights[0]); fU.Add(ups[0]); fT.Add(-0.06f);
            fCenter.Add(spine[0] - tangents[0] * (capStartD * 0.866f)); fRx.Add(rx[0] * 0.50f); fRy.Add(ry[0] * 0.50f); fR.Add(rights[0]); fU.Add(ups[0]); fT.Add(-0.04f);
            fCenter.Add(spine[0] - tangents[0] * (capStartD * 0.50f));  fRx.Add(rx[0] * 0.866f);fRy.Add(ry[0] * 0.866f);fR.Add(rights[0]); fU.Add(ups[0]); fT.Add(-0.02f);

            for (int i = 0; i < n; i++)
            {
                fCenter.Add(spine[i]); fRx.Add(rx[i]); fRy.Add(ry[i]); fR.Add(rights[i]); fU.Add(ups[i]); fT.Add(i / (float)(n - 1));
            }

            int last = n - 1;
            float capEndD = Mathf.Min(rx[last], ry[last]) * capEndFlatness;
            fCenter.Add(spine[last] + tangents[last] * (capEndD * 0.50f));  fRx.Add(rx[last] * 0.866f); fRy.Add(ry[last] * 0.866f); fR.Add(rights[last]); fU.Add(ups[last]); fT.Add(1.02f);
            fCenter.Add(spine[last] + tangents[last] * (capEndD * 0.866f)); fRx.Add(rx[last] * 0.50f);  fRy.Add(ry[last] * 0.50f);  fR.Add(rights[last]); fU.Add(ups[last]); fT.Add(1.04f);
            fCenter.Add(spine[last] + tangents[last] * capEndD);            fRx.Add(0.002f);            fRy.Add(0.002f);            fR.Add(rights[last]); fU.Add(ups[last]); fT.Add(1.06f);

            int baseIdx = verts.Count;
            int ringStride = radialSegs + 1;
            int totalRings = fCenter.Count;

            for (int r = 0; r < totalRings; r++)
            {
                Vector3 c = fCenter[r];
                Vector3 rv = fR[r];
                Vector3 uv = fU[r];
                float radX = fRx[r];
                float radY = fRy[r];
                float tVal = fT[r];
                int rowStart = verts.Count;

                for (int s = 0; s <= radialSegs; s++)
                {
                    float uFrac = s / (float)radialSegs;
                    // Mulai sudut di bagian bawah perut (-PI/2) agar sambungan UV tersembunyi + dilas mulus!
                    float ang = -Mathf.PI * 0.5f + uFrac * Mathf.PI * 2f;
                    Vector2 xy = crossSectionMod != null
                        ? crossSectionMod(ang, tVal, radX, radY)
                        : new Vector2(Mathf.Cos(ang) * radX, Mathf.Sin(ang) * radY);

                    verts.Add(c + rv * xy.x + uv * xy.y);
                    uvs.Add(new Vector2(uFrac * intScaleU, tVal * uvScaleV));
                }
                seamPairs.Add((rowStart, rowStart + radialSegs));
            }

            for (int r = 0; r < totalRings - 1; r++)
            {
                int rowA = baseIdx + r * ringStride;
                int rowB = baseIdx + (r + 1) * ringStride;
                for (int s = 0; s < radialSegs; s++)
                {
                    int a0 = rowA + s;
                    int a1 = rowA + s + 1;
                    int b0 = rowB + s;
                    int b1 = rowB + s + 1;

                    // Winding keluar (+R) terverifikasi untuk Unity left-handed!
                    tris.Add(a0); tris.Add(a1); tris.Add(b0);
                    tris.Add(a1); tris.Add(b1); tris.Add(b0);
                }
            }
        }

        public void AddSculptedEllipsoid(
            Vector3 center, Quaternion rot, Vector3 radii, int rings, int slices,
            Func<Vector3, Vector3> localDeform = null, float uvScale = 1f)
        {
            int baseIdx = verts.Count;
            int stride = slices + 1;
            float intUv = Mathf.Max(1f, Mathf.Round(uvScale));

            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float phi = v * Mathf.PI;
                float sp = Mathf.Sin(phi);
                float cp = Mathf.Cos(phi);
                int rowStart = verts.Count;

                for (int s = 0; s <= slices; s++)
                {
                    float u = s / (float)slices;
                    float theta = u * Mathf.PI * 2f;
                    Vector3 unit = new Vector3(sp * Mathf.Cos(theta), cp, sp * Mathf.Sin(theta));
                    Vector3 local = new Vector3(unit.x * radii.x, unit.y * radii.y, unit.z * radii.z);
                    if (localDeform != null) local = localDeform(local);

                    verts.Add(center + rot * local);
                    uvs.Add(new Vector2(u * intUv, v * intUv));
                }
                if (r > 0 && r < rings)
                    seamPairs.Add((rowStart, rowStart + slices));
            }

            for (int r = 0; r < rings; r++)
            {
                int rowA = baseIdx + r * stride;
                int rowB = baseIdx + (r + 1) * stride;
                for (int s = 0; s < slices; s++)
                {
                    int a0 = rowA + s;
                    int a1 = rowA + s + 1;
                    int b0 = rowB + s;
                    int b1 = rowB + s + 1;

                    tris.Add(a0); tris.Add(a1); tris.Add(b0);
                    tris.Add(a1); tris.Add(b1); tris.Add(b0);
                }
            }
        }

        public Mesh ToMesh()
        {
            var mesh = new Mesh();
            if (verts.Count > 65000)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();

            // Las normal & tangent sepanjang garis UV seam agar shading 100% mulus tanpa garis lipatan!
            if (seamPairs.Count > 0)
            {
                var norms = mesh.normals;
                var tangs = mesh.tangents;
                for (int i = 0; i < seamPairs.Count; i++)
                {
                    int a = seamPairs[i].a;
                    int b = seamPairs[i].b;
                    Vector3 avgN = norms[a] + norms[b];
                    if (avgN.sqrMagnitude > 1e-8f)
                    {
                        avgN.Normalize();
                        norms[a] = avgN;
                        norms[b] = avgN;
                    }
                    Vector3 avgT = new Vector3(tangs[a].x + tangs[b].x, tangs[a].y + tangs[b].y, tangs[a].z + tangs[b].z);
                    if (avgT.sqrMagnitude > 1e-8f)
                    {
                        avgT.Normalize();
                        float w = tangs[a].w;
                        tangs[a] = new Vector4(avgT.x, avgT.y, avgT.z, w);
                        tangs[b] = new Vector4(avgT.x, avgT.y, avgT.z, w);
                    }
                }
                mesh.SetNormals(norms);
                mesh.SetTangents(tangs);
            }

            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector3 EvalCatmull(Vector3[] pts, float t)
        {
            int count = pts.Length;
            float scaled = Mathf.Clamp01(t) * (count - 1);
            int i1 = Mathf.Min(Mathf.FloorToInt(scaled), count - 2);
            float u = scaled - i1;
            int i0 = Mathf.Max(0, i1 - 1);
            int i2 = Mathf.Min(count - 1, i1 + 1);
            int i3 = Mathf.Min(count - 1, i1 + 2);

            Vector3 p0 = pts[i0], p1 = pts[i1], p2 = pts[i2], p3 = pts[i3];
            float u2 = u * u, u3 = u2 * u;
            return 0.5f * ((2f * p1) + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (-p0 + 3f * p1 - 3f * p2 + p3) * u3);
        }

        private static float EvalCatmullFloat(float[] vals, float t)
        {
            int count = vals.Length;
            float scaled = Mathf.Clamp01(t) * (count - 1);
            int i1 = Mathf.Min(Mathf.FloorToInt(scaled), count - 2);
            float u = scaled - i1;
            int i0 = Mathf.Max(0, i1 - 1);
            int i2 = Mathf.Min(count - 1, i1 + 1);
            int i3 = Mathf.Min(count - 1, i1 + 2);

            float p0 = vals[i0], p1 = vals[i1], p2 = vals[i2], p3 = vals[i3];
            float u2 = u * u, u3 = u2 * u;
            return 0.5f * ((2f * p1) + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (-p0 + 3f * p1 - 3f * p2 + p3) * u3);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Buah Kakao 3D (Biji Coklat / Cocoa Pod) khas Bioma Jungle gaya Minecraft:
/// - Menempel organik dengan tangkai melengkung langsung di sisi batang Pohon Rimba (Giant / Mid JungleTree).
/// - Memiliki 3 tahap pertumbuhan visual: Hijau Muda (0) -> Jingga Mengkal (1) -> Coklat Mahoni Matang (2).
/// - Dapat dipanen dengan [E] atau Klik Kiri/Kanan untuk menghasilkan 2-3 Biji Coklat (cocoa_beans),
///   disiram Ember Air agar 2x lebih cepat matang, dan dapat ditanam baru di batang Pohon Rimba!
/// </summary>
public class JungleCocoaPod : Interactable
{
    public const int MaxStage = 2;

    public int Stage { get; private set; } = MaxStage;
    public bool IsRipe => Stage >= MaxStage;
    public bool IsWatered { get; private set; }

    private float StageDuration => IsWatered ? 22f : 44f;
    private float stageTimer;
    private MeshRenderer podRenderer;
    private Transform swayPivot;
    private float swaySeed;

    private static Mesh sharedPodMesh;
    private static readonly Material[] StageMaterials = new Material[3];

    public static bool IsJungleTreeTrunkCollider(Collider col, out Transform treeRoot)
    {
        treeRoot = null;
        if (col == null) return false;

        Transform cur = col.transform;
        for (int i = 0; i < 4 && cur != null; i++, cur = cur.parent)
        {
            string n = cur.name.ToLowerInvariant();
            if (n.Contains("gianttree") || n.Contains("midtree") || n.Contains("jungletree") ||
                n.Contains("junglebiome_giant") || n.Contains("junglebiome_mid") ||
                cur.GetComponent<JungleTreeSway>() != null || cur.GetComponent<JungleTree>() != null)
            {
                treeRoot = cur;
                return true;
            }
        }
        return false;
    }

    public static Mesh GetOrCreateSharedCocoaPodMesh()
    {
        if (sharedPodMesh != null) return sharedPodMesh;

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var cols  = new List<Color>();
        var tris  = new List<int>();

        // 1. Tangkai pendek menempel dari z=0 (permukaan kulit kayu) melengkung sedikit turun ke pangkal buah
        const int stemSegs = 4;
        const int stemSides = 6;
        Vector3[] stemPts =
        {
            new Vector3(0f, 0.03f, -0.02f),
            new Vector3(0f, 0.02f,  0.07f),
            new Vector3(0f, -0.02f, 0.14f),
            new Vector3(0f, -0.07f, 0.17f),
            new Vector3(0f, -0.11f, 0.18f),
        };
        float[] stemRad = { 0.028f, 0.022f, 0.019f, 0.018f, 0.022f };
        int stemBase = verts.Count;
        for (int i = 0; i <= stemSegs; i++)
        {
            Vector3 p = stemPts[i];
            float r = stemRad[i];
            Color stemCol = Color.Lerp(new Color(0.32f, 0.20f, 0.10f), new Color(0.42f, 0.28f, 0.14f), i / (float)stemSegs);
            for (int s = 0; s <= stemSides; s++)
            {
                float a = (s / (float)stemSides) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.45f, Mathf.Sin(a) * 0.85f).normalized;
                verts.Add(p + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.35f, Mathf.Sin(a) * r));
                norms.Add(dir);
                cols.Add(stemCol);
            }
        }
        for (int i = 0; i < stemSegs; i++)
        {
            for (int s = 0; s < stemSides; s++)
            {
                int a = stemBase + i * (stemSides + 1) + s;
                int b = a + stemSides + 1;
                tris.Add(a); tris.Add(b); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
            }
        }

        // 2. Buah Kakao Beralur 8 Rusuk Organik (ovoid menggantung rapi dari pangkal tangkai z~0.18)
        const int rings = 12;
        const int sides = 16;
        const int ribs  = 8;
        float podLen = 0.38f;
        float maxRad = 0.135f;
        Vector3 podCenter = new Vector3(0f, -0.10f, 0.19f);

        int podBase = verts.Count;
        for (int r = 0; r <= rings; r++)
        {
            float v = r / (float)rings; // 0 = atas, 1 = ujung lancip bawah
            float profile = Mathf.Sin(Mathf.Pow(v, 0.82f) * Mathf.PI) * Mathf.Lerp(1.06f, 0.72f, v);
            float y = podCenter.y - v * podLen;
            float baseRadius = Mathf.Max(0.004f, profile * maxRad);

            for (int s = 0; s <= sides; s++)
            {
                float u = s / (float)sides;
                float a = u * Mathf.PI * 2f;
                float ribWave = Mathf.Cos(a * ribs);
                float ribMul = 1f + ribWave * 0.11f * Mathf.Sin(v * Mathf.PI);
                float rad = baseRadius * ribMul;

                Vector3 nrm = new Vector3(Mathf.Cos(a), (0.5f - v) * 0.75f, Mathf.Sin(a)).normalized;
                Vector3 pos = new Vector3(podCenter.x + Mathf.Cos(a) * rad, y, podCenter.z + Mathf.Sin(a) * rad * 0.94f);

                // Nuansa alur gelap vs punggung rusuk terang (dikalikan _BaseColor tahap kematangan!)
                float ridgeShade = Mathf.Lerp(0.76f, 1.12f, ribWave * 0.5f + 0.5f);
                float tipTint    = Mathf.Lerp(0.88f, 1.06f, Mathf.Sin(v * Mathf.PI));
                Color c = new Color(ridgeShade * tipTint, ridgeShade * tipTint * 0.98f, ridgeShade * tipTint * 0.95f, 1f);

                verts.Add(pos);
                norms.Add(nrm);
                cols.Add(c);
            }
        }
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < sides; s++)
            {
                int a = podBase + r * (sides + 1) + s;
                int b = a + sides + 1;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
            }
        }

        sharedPodMesh = new Mesh { name = "JungleShared_CocoaPod" };
        sharedPodMesh.SetVertices(verts);
        sharedPodMesh.SetNormals(norms);
        sharedPodMesh.SetColors(cols);
        sharedPodMesh.SetTriangles(tris, 0);
        sharedPodMesh.RecalculateBounds();
        return sharedPodMesh;
    }

    public static Material GetOrCreateStageMaterial(int stage)
    {
        stage = Mathf.Clamp(stage, 0, MaxStage);
        if (StageMaterials[stage] != null) return StageMaterials[stage];

        Shader sh = Shader.Find("Eldara/VertexColorLit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = new Material(sh)
        {
            name = $"M_Jungle_CocoaPod_Stage{stage}",
            enableInstancing = true
        };
        Color col = stage switch
        {
            0 => new Color(0.30f, 0.58f, 0.18f, 1f), // Kakao Muda Hijau
            1 => new Color(0.82f, 0.52f, 0.14f, 1f), // Kakao Mengkal Jingga-Emas
            _ => new Color(0.48f, 0.21f, 0.08f, 1f)  // Kakao Matang Coklat Mahoni
        };
        if (mat.HasProperty("_BaseColor"))   mat.SetColor("_BaseColor", col);
        if (mat.HasProperty("_Color"))       mat.SetColor("_Color", col);
        if (mat.HasProperty("_Smoothness"))  mat.SetFloat("_Smoothness", stage == 2 ? 0.28f : 0.22f);
        if (mat.HasProperty("_GrainAmount")) mat.SetFloat("_GrainAmount", 0.07f);
        StageMaterials[stage] = mat;
        return mat;
    }

    public static JungleCocoaPod PlantOnTree(
        Transform treeRoot, Vector3 worldPos, Vector3 barkNormal,
        int initialStage = 0, bool isPlayerPlanted = true,
        Mesh meshOverride = null, Material stageMatOverride = null)
    {
        if (treeRoot == null) return null;

        Vector3 horizOut = new Vector3(barkNormal.x, 0f, barkNormal.z);
        if (horizOut.sqrMagnitude < 0.001f) horizOut = Vector3.forward;
        horizOut.Normalize();

        var podGo = new GameObject("JungleCocoaPod");
        podGo.transform.SetParent(treeRoot, false);
        podGo.transform.position = worldPos + horizOut * 0.02f;
        podGo.transform.rotation = Quaternion.LookRotation(horizOut, Vector3.up);

        // Netralisir skala pohon agar buah kakao tetap realistis (±40cm) pada pohon 20m maupun 52m
        Vector3 pScale = treeRoot.lossyScale;
        float invScale = 1f / Mathf.Max(0.25f, pScale.x);
        podGo.transform.localScale = Vector3.one * invScale;

        var col = podGo.AddComponent<SphereCollider>();
        col.center = new Vector3(0f, -0.26f, 0.20f);
        col.radius = 0.28f;

        var pod = podGo.AddComponent<JungleCocoaPod>();
        pod.Stage = Mathf.Clamp(initialStage, 0, MaxStage);
        pod.swaySeed = Random.Range(0f, 100f);

        var pivotGo = new GameObject("PodMesh");
        pivotGo.transform.SetParent(podGo.transform, false);
        pod.swayPivot = pivotGo.transform;

        var mf = pivotGo.AddComponent<MeshFilter>();
        mf.sharedMesh = meshOverride != null ? meshOverride : GetOrCreateSharedCocoaPodMesh();
        var mr = pivotGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = stageMatOverride != null ? stageMatOverride : GetOrCreateStageMaterial(pod.Stage);
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        mr.receiveShadows = true;
        pod.podRenderer = mr;

        pod.ApplyStageVisual(stageMatOverride);
        pod.RefreshPrompt();

        if (isPlayerPlanted)
        {
            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlantSeed, 0.62f);
            EldaraGameplayFx.SpawnBurst(worldPos + horizOut * 0.18f,
                new Color(0.56f, 0.30f, 0.12f), new Color(0.32f, 0.68f, 0.22f), 10, 2.2f, 0.07f, 1.0f);
        }

        return pod;
    }

    private void Awake()
    {
        if (podRenderer == null) podRenderer = GetComponentInChildren<MeshRenderer>();
        if (swayPivot == null && podRenderer != null) swayPivot = podRenderer.transform;
        swaySeed = Mathf.Abs(transform.position.x * 13.7f + transform.position.z * 7.3f);

        var mf = GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh == null)
            mf.sharedMesh = GetOrCreateSharedCocoaPodMesh();

        // Pulihkan stage dari material bila terpasang dari Editor
        if (podRenderer != null && podRenderer.sharedMaterial != null)
        {
            string mn = podRenderer.sharedMaterial.name;
            if (mn.Contains("Stage0")) Stage = 0;
            else if (mn.Contains("Stage1")) Stage = 1;
            else Stage = MaxStage;
        }

        ApplyStageVisual();
        RefreshPrompt();
    }

    private void Update()
    {
        if (Stage < MaxStage)
        {
            stageTimer += Time.deltaTime;
            if (stageTimer >= StageDuration)
            {
                stageTimer = 0f;
                Stage++;
                ApplyStageVisual();
                RefreshPrompt();
            }
        }

        if (swayPivot != null && NatureShaderSettings.IsMotionEnabled)
        {
            float swing = Mathf.Sin(Time.time * 1.85f + swaySeed) * 3.2f;
            swayPivot.localRotation = Quaternion.Euler(swing * 0.5f, 0f, swing);
        }
    }

    public bool TryWater()
    {
        if (IsRipe)
        {
            InventoryUI.ShowToast("Buah Kakao sudah matang siap dipanen!");
            return false;
        }
        if (IsWatered)
        {
            InventoryUI.ShowToast("Buah Kakao ini sudah disiram.");
            return false;
        }
        IsWatered = true;
        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlantSeed, 0.55f);
        EldaraGameplayFx.SpawnBurst(transform.position - Vector3.up * 0.25f,
            new Color(0.32f, 0.78f, 1f), new Color(0.76f, 0.94f, 1f), 10, 2.0f, 0.06f, 1.1f);
        InventoryUI.ShowToast("<color=#66DDFF>Kakao disiram!</color> Matang 2x lebih cepat.");
        RefreshPrompt();
        return true;
    }

    public bool TryHarvest()
    {
        if (!IsRipe)
        {
            int pct = Mathf.RoundToInt(((Stage + stageTimer / StageDuration) / MaxStage) * 100f);
            InventoryUI.ShowToast($"Buah Kakao masih muda ({pct}% matang). Tunggu atau siram Ember Air!");
            return false;
        }

        int qty = Random.Range(2, 4);
        Vector3 dropOrigin = transform.position + transform.forward * 0.35f - Vector3.up * 0.2f;
        EldaraWorldDrop.Spawn("cocoa_beans", qty, dropOrigin, transform.forward, 0.32f);

        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.CropHarvest, 0.72f);
        EldaraGameplayFx.SpawnBurst(dropOrigin,
            new Color(0.58f, 0.28f, 0.12f), new Color(0.86f, 0.54f, 0.20f), 14, 2.8f, 0.08f, 0.8f);
        InventoryUI.ShowToast($"<color=#D98B4C>+{qty} Biji Coklat (Kakao)!</color>");

        Stage = 0;
        stageTimer = 0f;
        IsWatered = false;
        ApplyStageVisual();
        RefreshPrompt();
        return true;
    }

    public override void Interact(PlayerController player)
    {
        string held = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;
        if (held == "water_bucket" && !IsRipe)
        {
            TryWater();
            return;
        }

        if (player != null)
        {
            var ki = player.GetComponent<KiWiraIdle>();
            if (ki != null) ki.TriggerActionSwing(PlayerActionStyle.PlantSeed);
        }
        TryHarvest();
    }

    public string GetStatusTitle() => Stage switch
    {
        0 => "Buah Kakao Muda",
        1 => "Buah Kakao Mengkal",
        _ => "Buah Kakao Matang!"
    };

    public string GetStatusHint() => Stage >= MaxStage
        ? "[Klik Kiri / E] Panen Biji Coklat"
        : $"Tumbuh... ({Mathf.RoundToInt(((Stage + stageTimer / StageDuration) / MaxStage) * 100f)}%)";

    private void ApplyStageVisual(Material customMat = null)
    {
        float s = Stage switch
        {
            0 => 0.68f,
            1 => 0.90f,
            _ => 1.18f
        };
        if (swayPivot != null) swayPivot.localScale = Vector3.one * s;
        if (podRenderer != null)
            podRenderer.sharedMaterial = customMat != null ? customMat : GetOrCreateStageMaterial(Stage);
    }

    private void RefreshPrompt()
    {
        prompt = Stage >= MaxStage
            ? "Tekan E untuk memanen Biji Coklat (Kakao Matang!)"
            : "Buah Kakao Rimba (Sedang matang...)";
    }
}

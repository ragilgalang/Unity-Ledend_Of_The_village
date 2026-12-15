using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Item drop 3D fisik bergaya Minecraft di dunia Desa Eldara (Kayu, Sapling, Apel, Batu, dll.).
/// - Memantul alami dari pohon/batu yang ditebang lalu berputar ringan.
/// - Setelah jeda pantul singkat (~0.5s), tertarik otomatis (magnet) ke arah pemain dalam jarak 14m,
///   atau tetap berada di tanah dengan komponen ResourcePickup ([E] Ambil) jika pemain berdiri jauh.
/// </summary>
public class EldaraWorldDrop : MonoBehaviour
{
    private static readonly List<EldaraWorldDrop> ActiveDrops = new List<EldaraWorldDrop>();

    private string itemId;
    private int amount;
    private Vector3 velocity;
    private Transform visualRoot;
    private Transform playerTransform;
    private float age;
    private float magnetDelay;
    private bool collected;
    private bool landed;
    private float groundY;

    private static Material woodMat;
    private static Material barkWhiteMat;
    private static Material appleMat;
    private static Material oakLeafMat;
    private static Material pineLeafMat;
    private static Material autumnLeafMat;
    private static Material stemMat;

    public static void FlushPendingDrops()
    {
        for (int i = ActiveDrops.Count - 1; i >= 0; i--)
        {
            var d = ActiveDrops[i];
            if (d != null && !d.collected && d.age >= 0.01f && d.IsPlayerWithinFlushRange())
            {
                d.CollectNow();
            }
        }
    }

    public static EldaraWorldDrop Spawn(string itemId, int amount, Vector3 originPos, Vector3 horizontalDir, float magnetDelaySeconds = 0.55f)
    {
        if (string.IsNullOrEmpty(itemId) || amount <= 0) return null;

        var go = new GameObject($"WorldDrop_{itemId}_x{amount}");
        go.transform.position = originPos;

        var drop = go.AddComponent<EldaraWorldDrop>();
        drop.itemId = itemId;
        drop.amount = amount;
        drop.magnetDelay = magnetDelaySeconds;

        Vector3 horiz = horizontalDir;
        horiz.y = 0f;
        if (horiz.sqrMagnitude < 0.01f) horiz = Random.insideUnitSphere;
        horiz.y = 0f;
        horiz.Normalize();

        drop.velocity = horiz * Random.Range(1.4f, 2.8f) + Vector3.up * Random.Range(3.2f, 4.6f);
        drop.groundY = SampleGroundY(originPos);
        drop.BuildVisualModel();
        drop.AttachFallbackPickup();
        return drop;
    }

    private void OnEnable()
    {
        if (!ActiveDrops.Contains(this)) ActiveDrops.Add(this);
    }

    private void OnDisable()
    {
        ActiveDrops.Remove(this);
    }

    private void AttachFallbackPickup()
    {
        var col = gameObject.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = 0.65f;

        var def = ItemDatabase.Get(itemId);
        string nm = def != null ? def.name : itemId;
        var pickup = gameObject.AddComponent<ResourcePickup>();
        pickup.itemId = itemId;
        pickup.amount = amount;
        pickup.prompt = $"Tekan E untuk mengambil {nm}";
    }

    private void Update()
    {
        if (collected) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        age += dt;
        if (visualRoot != null)
            visualRoot.Rotate(0f, 130f * dt, 0f, Space.Self);

        if (playerTransform == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTransform = pc.transform;
        }

        Vector3 targetChest = playerTransform != null ? (playerTransform.position + Vector3.up * 1.15f) : transform.position;
        float distToPlayer = playerTransform != null ? Vector3.Distance(transform.position, targetChest) : 999f;

        // Fase 1: Jatuh parabola + pantulan lembut di atas tanah
        if (!landed && age < magnetDelay)
        {
            velocity.y -= 13.5f * dt;
            Vector3 next = transform.position + velocity * dt;
            if (next.y <= groundY + 0.24f)
            {
                next.y = groundY + 0.24f;
                if (Mathf.Abs(velocity.y) > 1.2f)
                {
                    velocity.y = -velocity.y * 0.36f;
                    velocity.x *= 0.55f;
                    velocity.z *= 0.55f;
                }
                else
                {
                    velocity = Vector3.zero;
                    landed = true;
                }
            }
            transform.position = next;
        }
        else if (visualRoot != null)
        {
            // Mengambang tipis di tanah saat menunggu diambil
            visualRoot.localPosition = new Vector3(0f, Mathf.Sin(age * 4.2f) * 0.06f, 0f);
        }

        // Fase 2: Tunggu minimal 0.28s agar pemain sempat melihat item memantul di tanah, lalu magnet masuk ke tas
        if (playerTransform != null && ((age >= 0.28f && distToPlayer <= 1.85f) || (age >= magnetDelay && distToPlayer <= 14.5f)))
        {
            float pullSpeed = Mathf.Lerp(11f, 24f, Mathf.Clamp01((age - 0.28f) * 2.2f));
            transform.position = Vector3.MoveTowards(transform.position, targetChest, pullSpeed * dt);
            if (Vector3.Distance(transform.position, targetChest) <= 0.55f || age >= magnetDelay + 1.4f)
            {
                CollectNow();
            }
        }
    }

    private bool IsPlayerWithinFlushRange()
    {
        if (playerTransform == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTransform = pc.transform;
        }
        if (playerTransform == null) return false;
        return Vector3.Distance(transform.position, playerTransform.position + Vector3.up) <= 14.5f;
    }

    private void CollectNow()
    {
        if (collected) return;
        collected = true;

        var col = GetComponent<Collider>();
        if (col != null) col.enabled = false;
        var rp = GetComponent<ResourcePickup>();
        if (rp != null) Destroy(rp);

        if (Inventory.Instance != null)
            Inventory.Instance.Add(itemId, amount, showToast: false);
        if (QuestManager.Instance != null)
            QuestManager.Instance.Report(QuestObjective.Type.Collect, itemId, amount);

        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlantSeed, 0.42f, 0.14f);
        Destroy(gameObject);
    }

    private void BuildVisualModel()
    {
        EnsureMaterials();

        var root = new GameObject("Visual");
        root.transform.SetParent(transform, false);
        visualRoot = root.transform;

        switch (itemId)
        {
            case "wood":
                Prim(PrimitiveType.Cylinder, visualRoot, Vector3.zero, new Vector3(0f, 0f, 90f), new Vector3(0.20f, 0.24f, 0.20f), woodMat);
                break;

            case "apple":
                Prim(PrimitiveType.Sphere, visualRoot, Vector3.zero, Vector3.zero, new Vector3(0.24f, 0.22f, 0.24f), appleMat);
                Prim(PrimitiveType.Cube, visualRoot, new Vector3(0.03f, 0.12f, 0f), new Vector3(0f, 0f, -24f), new Vector3(0.08f, 0.03f, 0.05f), oakLeafMat);
                break;

            case "sapling":
            case "sapling_oak":
            case "sapling_pine":
            case "sapling_birch":
            case "sapling_autumn":
            case "sapling_jungle":
            case "sapling_date_palm":
            case "sapling_palm":
            case "sapling_sakura":
            case "sapling_pale_oak":
            case "sapling_swamp":
            case "sapling_goblin":
            {
                Material bark = itemId switch
                {
                    "sapling_birch"    => barkWhiteMat,
                    "sapling_sakura"   => EldaraGameplayFx.CreateLitMaterial(new Color(0.26f, 0.15f, 0.14f), 0.18f),
                    "sapling_pale_oak" => EldaraGameplayFx.CreateLitMaterial(new Color(0.58f, 0.58f, 0.56f), 0.16f),
                    "sapling_swamp"    => EldaraGameplayFx.CreateLitMaterial(new Color(0.28f, 0.24f, 0.16f), 0.16f),
                    "sapling_goblin"   => EldaraGameplayFx.CreateLitMaterial(new Color(0.22f, 0.16f, 0.28f), 0.20f),
                    _                  => stemMat
                };
                Material leaf = itemId switch
                {
                    "sapling_pine"      => pineLeafMat,
                    "sapling_autumn"    => autumnLeafMat,
                    "sapling_jungle"    => EldaraGameplayFx.CreateLitMaterial(new Color(0.13f, 0.50f, 0.15f), 0.20f),
                    "sapling_sakura"    => EldaraGameplayFx.CreateLitMaterial(new Color(0.98f, 0.64f, 0.80f), 0.26f),
                    "sapling_pale_oak"  => EldaraGameplayFx.CreateLitMaterial(new Color(0.70f, 0.74f, 0.70f), 0.16f),
                    "sapling_swamp"     => EldaraGameplayFx.CreateLitMaterial(new Color(0.28f, 0.44f, 0.18f), 0.18f),
                    "sapling_goblin"    => EldaraGameplayFx.CreateLitMaterial(new Color(0.40f, 0.22f, 0.58f), 0.26f),
                    "sapling_palm"      => EldaraGameplayFx.CreateLitMaterial(new Color(0.26f, 0.74f, 0.24f), 0.24f),
                    "sapling_date_palm" => EldaraGameplayFx.CreateLitMaterial(new Color(0.32f, 0.72f, 0.24f), 0.24f),
                    _                   => oakLeafMat
                };
                Prim(PrimitiveType.Cylinder, visualRoot, new Vector3(0f, -0.06f, 0f), Vector3.zero, new Vector3(0.06f, 0.16f, 0.06f), bark);
                if (itemId == "sapling_pine")
                {
                    Prim(PrimitiveType.Sphere, visualRoot, new Vector3(0f, 0.06f, 0f), Vector3.zero, new Vector3(0.24f, 0.14f, 0.24f), leaf);
                    Prim(PrimitiveType.Sphere, visualRoot, new Vector3(0f, 0.16f, 0f), Vector3.zero, new Vector3(0.16f, 0.14f, 0.16f), leaf);
                }
                else if (itemId == "sapling_palm" || itemId == "sapling_date_palm")
                {
                    for (int f = 0; f < 4; f++)
                    {
                        float ang = f * 90f;
                        Vector3 d = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                        Prim(PrimitiveType.Sphere, visualRoot, new Vector3(0f, 0.11f, 0f) + d * 0.10f,
                            new Vector3(22f, ang, 0f), new Vector3(0.08f, 0.035f, 0.22f), leaf);
                    }
                }
                else
                {
                    Prim(PrimitiveType.Sphere, visualRoot, new Vector3(-0.06f, 0.09f, 0f), Vector3.zero, new Vector3(0.18f, 0.15f, 0.18f), leaf);
                    Prim(PrimitiveType.Sphere, visualRoot, new Vector3( 0.07f, 0.08f, 0.04f), Vector3.zero, new Vector3(0.17f, 0.14f, 0.17f), leaf);
                    Prim(PrimitiveType.Sphere, visualRoot, new Vector3( 0.00f, 0.17f, 0f), Vector3.zero, new Vector3(0.19f, 0.16f, 0.19f), leaf);
                }
                break;
            }

            case "cocoa_beans":
            {
                var cocoaMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.46f, 0.21f, 0.08f), 0.36f);
                Prim(PrimitiveType.Sphere, visualRoot, new Vector3(-0.05f, 0f, 0f), new Vector3(0f, 15f, 20f), new Vector3(0.12f, 0.18f, 0.12f), cocoaMat);
                Prim(PrimitiveType.Sphere, visualRoot, new Vector3( 0.06f, 0.03f, 0.03f), new Vector3(0f, -20f, -15f), new Vector3(0.11f, 0.16f, 0.11f), cocoaMat);
                break;
            }

            case "date_fruit":
            {
                var dateMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.76f, 0.40f, 0.11f), 0.44f);
                var goldDateMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.92f, 0.62f, 0.18f), 0.42f);
                Prim(PrimitiveType.Sphere, visualRoot, new Vector3(-0.05f, 0.01f, 0f), new Vector3(0f, 10f, 18f), new Vector3(0.11f, 0.17f, 0.11f), dateMat);
                Prim(PrimitiveType.Sphere, visualRoot, new Vector3( 0.06f, 0.02f, 0.03f), new Vector3(0f, -15f, -16f), new Vector3(0.10f, 0.16f, 0.10f), goldDateMat);
                Prim(PrimitiveType.Sphere, visualRoot, new Vector3( 0.00f, -0.03f, 0.05f), new Vector3(14f, 0f, 0f), new Vector3(0.11f, 0.16f, 0.11f), dateMat);
                break;
            }

            case "melon_slice":
            {
                var rindMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.16f, 0.56f, 0.16f), 0.30f);
                var fleshMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.95f, 0.24f, 0.28f), 0.45f);
                Prim(PrimitiveType.Cube, visualRoot, new Vector3(0f, -0.03f, 0f), new Vector3(8f, 18f, 0f), new Vector3(0.28f, 0.07f, 0.10f), rindMat);
                Prim(PrimitiveType.Cube, visualRoot, new Vector3(0f,  0.03f, 0f), new Vector3(8f, 18f, 0f), new Vector3(0.22f, 0.11f, 0.08f), fleshMat);
                break;
            }

            case "melon_seeds":
            {
                var seedM = EldaraGameplayFx.CreateLitMaterial(new Color(0.20f, 0.16f, 0.10f), 0.25f);
                Prim(PrimitiveType.Sphere, visualRoot, new Vector3(-0.04f, 0.01f, 0f), new Vector3(0f, 20f, 24f), new Vector3(0.08f, 0.13f, 0.05f), seedM);
                Prim(PrimitiveType.Sphere, visualRoot, new Vector3( 0.05f, 0.02f, 0.02f), new Vector3(0f, -20f, -18f), new Vector3(0.08f, 0.13f, 0.05f), seedM);
                break;
            }

            case "bamboo":
            {
                var bamMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.34f, 0.68f, 0.20f), 0.30f);
                Prim(PrimitiveType.Cylinder, visualRoot, Vector3.zero, new Vector3(12f, 0f, 76f), new Vector3(0.08f, 0.28f, 0.08f), bamMat);
                break;
            }

            case "egg":
                Prim(PrimitiveType.Sphere, visualRoot, Vector3.zero, Vector3.zero, new Vector3(0.18f, 0.24f, 0.18f),
                    EldaraGameplayFx.CreateLitMaterial(new Color(0.95f, 0.89f, 0.78f), 0.55f));
                break;

            case "wool":
            {
                var woolMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.95f, 0.93f, 0.88f), 0.12f);
                Prim(PrimitiveType.Sphere, visualRoot, Vector3.zero, Vector3.zero, new Vector3(0.24f, 0.20f, 0.24f), woolMat);
                Prim(PrimitiveType.Sphere, visualRoot, new Vector3( 0.08f, 0.06f,  0.04f), Vector3.zero, Vector3.one * 0.14f, woolMat);
                Prim(PrimitiveType.Sphere, visualRoot, new Vector3(-0.08f, 0.05f, -0.05f), Vector3.zero, Vector3.one * 0.13f, woolMat);
                break;
            }

            case "feather":
                Prim(PrimitiveType.Capsule, visualRoot, Vector3.zero, new Vector3(0f, 0f, 45f), new Vector3(0.06f, 0.18f, 0.03f),
                    EldaraGameplayFx.CreateLitMaterial(new Color(0.96f, 0.95f, 0.92f), 0.25f));
                break;

            case "raw_beef":
            case "raw_camel_meat":
            case "raw_mutton":
            case "raw_porkchop":
            case "raw_chicken":
            case "cooked_beef":
            case "cooked_camel_meat":
            case "cooked_mutton":
            case "cooked_porkchop":
            case "cooked_chicken":
            case "leather":
            {
                var meatDef = ItemDatabase.Get(itemId);
                Color mc = meatDef != null ? meatDef.iconColor : new Color(0.84f, 0.26f, 0.26f);
                Prim(PrimitiveType.Sphere, visualRoot, Vector3.zero, new Vector3(0f, 20f, 12f), new Vector3(0.26f, 0.11f, 0.20f),
                    EldaraGameplayFx.CreateLitMaterial(mc, 0.30f));
                break;
            }

            default:
                var def = ItemDatabase.Get(itemId);
                Color c = def != null ? def.iconColor : Color.white;
                Prim(PrimitiveType.Sphere, visualRoot, Vector3.zero, Vector3.zero, Vector3.one * 0.22f, EldaraGameplayFx.CreateLitMaterial(c, 0.35f));
                break;
        }
    }

    private static float SampleGroundY(Vector3 pos)
    {
        if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 12f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<PlayerController>() == null)
                return hit.point.y;
        }
        return Mathf.Max(0f, pos.y - 1.0f);
    }

    private static void Prim(PrimitiveType pt, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
    {
        var g = GameObject.CreatePrimitive(pt);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(euler);
        g.transform.localScale = scale;
        Destroy(g.GetComponent<Collider>());
        var r = g.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static void EnsureMaterials()
    {
        if (woodMat == null)       woodMat       = EldaraGameplayFx.CreateLitMaterial(new Color(0.50f, 0.31f, 0.15f), 0.18f);
        if (stemMat == null)       stemMat       = EldaraGameplayFx.CreateLitMaterial(new Color(0.46f, 0.28f, 0.13f), 0.18f);
        if (barkWhiteMat == null)  barkWhiteMat  = EldaraGameplayFx.CreateLitMaterial(new Color(0.86f, 0.85f, 0.80f), 0.18f);
        if (appleMat == null)      appleMat      = EldaraGameplayFx.CreateLitMaterial(new Color(0.92f, 0.16f, 0.18f), 0.65f);
        if (oakLeafMat == null)    oakLeafMat    = EldaraGameplayFx.CreateLitMaterial(new Color(0.24f, 0.68f, 0.20f), 0.22f);
        if (pineLeafMat == null)   pineLeafMat   = EldaraGameplayFx.CreateLitMaterial(new Color(0.14f, 0.48f, 0.22f), 0.20f);
        if (autumnLeafMat == null) autumnLeafMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.92f, 0.48f, 0.12f), 0.22f);
    }
}

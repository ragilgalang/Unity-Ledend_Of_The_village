using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Proyektil Anak Panah 3D realistis dengan lintasan gravitasi parabola,
/// deteksi tabrakan swept raycast (anti tembus), efek jejak angin halus,
/// damage + critical ke musuh (IDamageable), dan menancap di tanah/pohon agar bisa diambil kembali [E].
/// </summary>
public class EldaraArrowProjectile : MonoBehaviour
{
    private Vector3 velocity;
    private float damage;
    private bool isCritical;
    private Transform ownerRoot;
    private bool stuck;
    private float lifeTimer;
    private TrailRenderer trail;

    private static Material woodMat;
    private static Material metalMat;
    private static Material featherRedMat;
    private static Material featherWhiteMat;
    private static Material trailMat;

    public static EldaraArrowProjectile Spawn(Vector3 origin, Vector3 direction, float speed, float damage, bool isCritical, Transform ownerRoot)
    {
        var go = new GameObject("Eldara_ArrowProjectile");
        go.transform.position = origin;
        go.transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);

        var proj = go.AddComponent<EldaraArrowProjectile>();
        proj.velocity = direction.normalized * speed;
        proj.damage = damage;
        proj.isCritical = isCritical;
        proj.ownerRoot = ownerRoot;
        proj.BuildVisuals();
        return proj;
    }

    private void BuildVisuals()
    {
        EnsureMaterials();

        // 1. Batang kayu ramping sejajar sumbu +Z
        var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        shaft.name = "ArrowShaft";
        shaft.transform.SetParent(transform, false);
        shaft.transform.localPosition = new Vector3(0f, 0f, -0.04f);
        shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        shaft.transform.localScale    = new Vector3(0.022f, 0.36f, 0.022f);
        Destroy(shaft.GetComponent<Collider>());
        shaft.GetComponent<Renderer>().sharedMaterial = woodMat;

        // 2. Mata anak panah baja runcing di depan (+Z)
        var head = GameObject.CreatePrimitive(PrimitiveType.Cube);
        head.name = "ArrowHead";
        head.transform.SetParent(transform, false);
        head.transform.localPosition = new Vector3(0f, 0f, 0.34f);
        head.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        head.transform.localScale    = new Vector3(0.055f, 0.055f, 0.12f);
        Destroy(head.GetComponent<Collider>());
        head.GetComponent<Renderer>().sharedMaterial = metalMat;

        // 3. Bulu penstabil di ekor (-Z)
        var fletch1 = GameObject.CreatePrimitive(PrimitiveType.Cube);
        fletch1.name = "Fletching_H";
        fletch1.transform.SetParent(transform, false);
        fletch1.transform.localPosition = new Vector3(0f, 0f, -0.34f);
        fletch1.transform.localScale    = new Vector3(0.11f, 0.012f, 0.14f);
        Destroy(fletch1.GetComponent<Collider>());
        fletch1.GetComponent<Renderer>().sharedMaterial = featherRedMat;

        var fletch2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
        fletch2.name = "Fletching_V";
        fletch2.transform.SetParent(transform, false);
        fletch2.transform.localPosition = new Vector3(0f, 0f, -0.34f);
        fletch2.transform.localScale    = new Vector3(0.012f, 0.11f, 0.14f);
        Destroy(fletch2.GetComponent<Collider>());
        fletch2.GetComponent<Renderer>().sharedMaterial = featherWhiteMat;

        // 4. Jejak angin halus saat terbang (emas berkilau jika tarikan penuh / critical!)
        trail = gameObject.AddComponent<TrailRenderer>();
        trail.time = isCritical ? 0.24f : 0.16f;
        trail.startWidth = isCritical ? 0.065f : 0.042f;
        trail.endWidth = 0.004f;
        trail.sharedMaterial = trailMat;
        trail.startColor = isCritical ? new Color(1f, 0.88f, 0.36f, 0.78f) : new Color(0.95f, 0.96f, 1f, 0.50f);
        trail.endColor   = new Color(1f, 1f, 1f, 0f);
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
    }

    private void Update()
    {
        if (stuck) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        lifeTimer += dt;
        if (lifeTimer > 12f)
        {
            Destroy(gameObject);
            return;
        }

        Vector3 prevPos = transform.position;
        velocity += Vector3.down * (14.5f * dt); // gravitasi lengkung alami
        Vector3 step = velocity * dt;
        float dist = step.magnitude;

        if (dist > 0.0001f)
        {
            Vector3 dir = step / dist;
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            // Swept raycast untuk mendeteksi tabrakan akurat tanpa tembus
            var hits = Physics.RaycastAll(prevPos, dir, dist + 0.15f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            for (int i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit.collider == null) continue;
                if (ownerRoot != null && (hit.transform.root == ownerRoot || hit.transform == ownerRoot)) continue;

                OnImpact(hit, dir);
                return;
            }
        }

        transform.position = prevPos + step;
    }

    private void OnImpact(RaycastHit hit, Vector3 travelDir)
    {
        stuck = true;
        transform.position = hit.point - travelDir * 0.16f;
        transform.rotation = Quaternion.LookRotation(travelDir, Vector3.up);
        if (trail != null) trail.emitting = false;

        // 1. Cek apakah mengenai musuh (IDamageable -> GoblinAI, Health, dll.)
        var dmgTarget = hit.collider.GetComponentInParent<IDamageable>();
        if (dmgTarget != null)
        {
            var comp = dmgTarget as Component;
            bool isSelfOrVillager = comp != null && ((ownerRoot != null && comp.transform.root == ownerRoot) || comp.GetComponentInParent<NpcMover>() != null);
            if (!isSelfOrVillager)
            {
                dmgTarget.TakeDamage(damage);
                HotbarHUD.AddExperience(isCritical ? 18f : 12f);

                // Dorongan knockback ringan
                if (comp != null)
                {
                    var rb = comp.GetComponent<Rigidbody>();
                    if (rb != null && !rb.isKinematic)
                        rb.AddForce(travelDir * (isCritical ? 6.5f : 3.8f), ForceMode.Impulse);
                    else
                    {
                        var agent = comp.GetComponent<NavMeshAgent>();
                        if (agent != null && agent.isOnNavMesh)
                            agent.Move(travelDir * (isCritical ? 0.55f : 0.30f));
                    }
                }

                EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.HitConfirm, isCritical ? 0.85f : 0.68f);
                EldaraGameplayFx.SpawnBurst(hit.point,
                    isCritical ? new Color(1f, 0.84f, 0.24f) : new Color(0.95f, 0.34f, 0.26f),
                    new Color(1f, 0.96f, 0.78f), isCritical ? 18 : 11, 4.2f, 0.08f, 0.8f);
                EldaraGameplayHUD.FlashHitmarker(isCritical);

                transform.SetParent(hit.transform, true);
                Destroy(gameObject, 6f);
                return;
            }
        }

        // 2. Menancap di permukaan dunia (tanah/pohon/batu/dinding) & bisa diambil kembali dengan [E]!
        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.ArrowHit, 0.62f);
        EldaraGameplayFx.SpawnBurst(hit.point,
            new Color(0.76f, 0.72f, 0.62f), new Color(0.45f, 0.36f, 0.24f), 8, 2.2f, 0.06f, 1.2f);

        var pickupCol = gameObject.AddComponent<SphereCollider>();
        pickupCol.isTrigger = true;
        pickupCol.radius = 0.55f;

        var pickup = gameObject.AddComponent<ResourcePickup>();
        pickup.itemId = "arrow";
        pickup.amount = 1;
        pickup.prompt = "Tekan E untuk mengambil Anak Panah";

        Destroy(gameObject, 45f);
    }

    private static void EnsureMaterials()
    {
        if (woodMat == null)         woodMat         = EldaraGameplayFx.CreateLitMaterial(new Color(0.58f, 0.38f, 0.18f), 0.20f);
        if (metalMat == null)        metalMat        = EldaraGameplayFx.CreateLitMaterial(new Color(0.78f, 0.82f, 0.88f), 0.65f, 0.75f);
        if (featherRedMat == null)   featherRedMat   = EldaraGameplayFx.CreateLitMaterial(new Color(0.88f, 0.18f, 0.18f), 0.15f);
        if (featherWhiteMat == null) featherWhiteMat = EldaraGameplayFx.CreateLitMaterial(new Color(0.96f, 0.94f, 0.88f), 0.15f);
        if (trailMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                     ?? Shader.Find("Sprites/Default");
            trailMat = new Material(sh);
            if (trailMat.HasProperty("_BaseColor")) trailMat.SetColor("_BaseColor", Color.white);
            if (trailMat.HasProperty("_Color")) trailMat.SetColor("_Color", Color.white);
        }
    }
}

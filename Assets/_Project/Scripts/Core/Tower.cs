using UnityEngine;

public class Tower : MonoBehaviour
{
    [SerializeField] public float range = 28f;
    [SerializeField] public float damage = 25f;
    [SerializeField] public float interval = 1.35f;
    [SerializeField] public LayerMask enemyMask;
    [SerializeField] public Transform head;

    // Property aliases untuk kompatibilitas WatchtowerBuilder & sistem tempur
    public float attackRange { get => range; set => range = value; }
    public float fireInterval { get => interval; set => interval = value; }
    public float arrowDamage { get => damage; set => damage = value; }
    public float arrowSpeed = 34f;
    public Transform firePoint;
    public Transform turretHead { get => head; set => head = value; }

    [Header("Animasi Pemanah Menara")]
    public bool yawOnlyHead = true;
    public Transform bowArmPivot;
    public float turnSpeed = 7.5f;
    public float idleScanAngle = 32f;
    public float idleScanSpeed = 0.45f;

    float nextFireTime;
    float scanSeed;
    float recoilTimer;
    Quaternion initialHeadLocalRot;
    Quaternion initialBowLocalRot;
    Health currentTarget;

    static Material arrowWoodMat;
    static Material arrowSteelMat;
    static Material arrowFeatherMat;

    void Awake()
    {
        if (enemyMask == 0)
        {
            enemyMask = LayerMask.GetMask("Enemy");
            if (enemyMask == 0) enemyMask = ~0;
        }
        scanSeed = (transform.position.x * 0.37f + transform.position.z * 0.71f);
        if (head != null) initialHeadLocalRot = head.localRotation;
        if (bowArmPivot != null) initialBowLocalRot = bowArmPivot.localRotation;
    }

    void Update()
    {
        float dt = Time.deltaTime;

        // Cari musuh terdekat yang masih hidup di jangkauan menara
        if (currentTarget == null || currentTarget.IsDead ||
            (currentTarget.transform.position - transform.position).sqrMagnitude > range * range)
        {
            currentTarget = FindNearestEnemy();
        }

        if (currentTarget != null)
        {
            // Pemanah menara berputar mulus menghadap musuh (tetap tegak di dek menara)
            if (head != null)
            {
                Vector3 toEnemy = currentTarget.transform.position - head.position;
                if (yawOnlyHead) toEnemy.y = 0f;
                if (toEnemy.sqrMagnitude > 0.001f)
                {
                    Quaternion desired = Quaternion.LookRotation(toEnemy.normalized, Vector3.up);
                    head.rotation = Quaternion.Slerp(head.rotation, desired, dt * turnSpeed);
                }
            }

            // Miringkan lengan busur sedikit ke arah musuh di bawah + efek hentakan lepas anak panah
            if (bowArmPivot != null)
            {
                Vector3 aimFrom = firePoint != null ? firePoint.position : (head != null ? head.position + Vector3.up * 1.25f : transform.position + Vector3.up * 5.2f);
                Vector3 aimDiff = (currentTarget.transform.position + Vector3.up * 1.0f) - aimFrom;
                float horiz = Mathf.Max(0.5f, new Vector2(aimDiff.x, aimDiff.z).magnitude);
                float pitchDeg = Mathf.Clamp(-Mathf.Atan2(aimDiff.y, horiz) * Mathf.Rad2Deg, -18f, 38f);
                float recoilPitch = recoilTimer > 0f ? -10f * (recoilTimer / 0.18f) : 0f;
                Quaternion targetBow = initialBowLocalRot * Quaternion.Euler(pitchDeg + recoilPitch, 0f, 0f);
                bowArmPivot.localRotation = Quaternion.Slerp(bowArmPivot.localRotation, targetBow, dt * 10f);
            }

            if (Time.time >= nextFireTime)
            {
                nextFireTime = Time.time + interval;
                recoilTimer = 0.18f;
                FireArrowAt(currentTarget);
            }
        }
        else
        {
            // Mode jaga siaga: pemanah menoleh pelan memantau sekitar desa
            if (head != null)
            {
                float scanYaw = Mathf.Sin(Time.time * idleScanSpeed + scanSeed) * idleScanAngle;
                Quaternion idleRot = initialHeadLocalRot * Quaternion.Euler(0f, scanYaw, 0f);
                head.localRotation = Quaternion.Slerp(head.localRotation, idleRot, dt * 2.5f);
            }
            if (bowArmPivot != null)
            {
                bowArmPivot.localRotation = Quaternion.Slerp(bowArmPivot.localRotation, initialBowLocalRot, dt * 4f);
            }
        }

        if (recoilTimer > 0f) recoilTimer = Mathf.Max(0f, recoilTimer - dt);
    }

    Health FindNearestEnemy()
    {
        Health best = null;
        float bestDist = float.MaxValue;
        Collider[] cols = Physics.OverlapSphere(transform.position, range, enemyMask);
        for (int i = 0; i < cols.Length; i++)
        {
            var c = cols[i];
            if (c == null || !c.GetComponentInParent<EnemyAI>()) continue;
            var h = c.GetComponentInParent<Health>();
            if (h == null || h.IsDead) continue;
            float d = (h.transform.position - transform.position).sqrMagnitude;
            if (d < bestDist) { best = h; bestDist = d; }
        }
        return best;
    }

    void FireArrowAt(Health target)
    {
        if (target == null) return;
        Vector3 startPos = firePoint != null
            ? firePoint.position
            : (head != null ? head.position + head.forward * 0.6f + Vector3.up * 1.3f : transform.position + Vector3.up * 5.2f);
        Vector3 endPos = target.transform.position + Vector3.up * 1.05f;

        SpawnVisualArrow(startPos, endPos, target, damage, arrowSpeed);
    }

    static void EnsureArrowMaterials()
    {
        if (arrowWoodMat != null) return;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        arrowWoodMat    = MakeMat(sh, new Color(0.46f, 0.28f, 0.14f), 0.20f, 0f);
        arrowSteelMat   = MakeMat(sh, new Color(0.84f, 0.87f, 0.92f), 0.78f, 0.80f);
        arrowFeatherMat = MakeMat(sh, new Color(0.95f, 0.26f, 0.22f), 0.15f, 0f);
    }

    static Material MakeMat(Shader sh, Color col, float smooth, float metal)
    {
        var m = new Material(sh);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        if (m.HasProperty("_Color")) m.SetColor("_Color", col);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        return m;
    }

    static void SpawnVisualArrow(Vector3 start, Vector3 end, Health target, float dmg, float speed)
    {
        EnsureArrowMaterials();
        var root = new GameObject("TowerArrow");
        root.transform.position = start;

        // Batang anak panah kayu
        var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        shaft.transform.SetParent(root.transform, false);
        shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        shaft.transform.localScale = new Vector3(0.032f, 0.42f, 0.032f);
        shaft.GetComponent<Renderer>().sharedMaterial = arrowWoodMat;
        Destroy(shaft.GetComponent<Collider>());

        // Ujung panah baja berkilau
        var tip = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tip.transform.SetParent(root.transform, false);
        tip.transform.localPosition = new Vector3(0f, 0f, 0.45f);
        tip.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        tip.transform.localScale = new Vector3(0.075f, 0.028f, 0.11f);
        tip.GetComponent<Renderer>().sharedMaterial = arrowSteelMat;
        Destroy(tip.GetComponent<Collider>());

        // Bulu merah belakang (fletching)
        var fletch = GameObject.CreatePrimitive(PrimitiveType.Cube);
        fletch.transform.SetParent(root.transform, false);
        fletch.transform.localPosition = new Vector3(0f, 0f, -0.38f);
        fletch.transform.localScale = new Vector3(0.09f, 0.08f, 0.14f);
        fletch.GetComponent<Renderer>().sharedMaterial = arrowFeatherMat;
        Destroy(fletch.GetComponent<Collider>());

        var flight = root.AddComponent<TowerArrowFlight>();
        flight.Init(start, end, target, dmg, Mathf.Max(16f, speed));
    }
}

public class TowerArrowFlight : MonoBehaviour
{
    Vector3 startPos;
    Vector3 targetPos;
    Health targetHealth;
    float damage;
    float duration;
    float elapsed;
    float arcHeight;

    public void Init(Vector3 start, Vector3 end, Health target, float dmg, float speed)
    {
        startPos = start;
        targetPos = end;
        targetHealth = target;
        damage = dmg;
        float dist = Vector3.Distance(start, end);
        duration = Mathf.Clamp(dist / speed, 0.08f, 1.5f);
        arcHeight = Mathf.Clamp(dist * 0.06f, 0.25f, 2.2f);
        elapsed = 0f;
    }

    void Update()
    {
        if (targetHealth != null && !targetHealth.IsDead)
        {
            targetPos = targetHealth.transform.position + Vector3.up * 1.05f;
        }

        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        Vector3 prevPos = transform.position;
        Vector3 nextPos = Vector3.Lerp(startPos, targetPos, t);
        nextPos.y += Mathf.Sin(t * Mathf.PI) * arcHeight;

        Vector3 dir = nextPos - prevPos;
        if (dir.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(dir.normalized);
        transform.position = nextPos;

        if (t >= 1f)
        {
            if (targetHealth != null && !targetHealth.IsDead)
                targetHealth.Damage(damage);
            Destroy(gameObject);
        }
    }
}

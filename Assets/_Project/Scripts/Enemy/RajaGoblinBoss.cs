using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(Health))]
public class RajaGoblinBoss : HostileMobBase
{
    [Header("Serangan")]
    [SerializeField] float meleeRange = 3f, meleeDamage = 20f, meleeCooldown = 1.6f;
    [SerializeField] float detectRange = 24f, maxChaseDistance = 36f, leashRadius = 45f;

    [Header("Panggil Anak Buah")]
    [SerializeField] GameObject minionPrefab;
    [SerializeField] int minionsPerSummon = 3;
    [SerializeField] float summonCooldown = 12f;

    [SerializeField] Animator anim;

    NavMeshAgent agent;
    Health hp;
    Transform player;
    int phase = 1;
    float nextAttack, nextSummon;
    bool dead, engaged;
    Vector3 homePos;

    public override bool IsMobDead => dead;

    public override void OnRestoredFromPeaceful()
    {
        if (dead) return;
        engaged = false;
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = false;
            agent.SetDestination(homePos);
        }
    }

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        hp = GetComponent<Health>();
    }

    void Start()
    {
        homePos = transform.position;
        var p = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
        if (p) player = p.transform;
        agent.stoppingDistance = meleeRange - 0.5f;
        hp.OnChanged += OnHealth;
        hp.OnDied += OnDied;
    }

    void OnHealth(float cur, float max)
    {
        float r = cur / max;
        int p = r < 0.33f ? 3 : r < 0.66f ? 2 : 1;
        if (p == phase) return;
        phase = p;
        if (anim) anim.SetTrigger("Roar");

        if (phase == 2 && !ShouldIgnorePlayer) Summon();
        if (phase == 3)
        {
            agent.speed *= 1.5f;
            meleeCooldown *= 0.6f;
        }
    }

    void Update()
    {
        if (dead || !player) return;
        if (anim) anim.SetFloat("Speed", agent.velocity.magnitude);

        if (ShouldIgnorePlayer)
        {
            engaged = false;
            if (agent != null && agent.isOnNavMesh)
            {
                agent.isStopped = false;
                agent.SetDestination(homePos);
            }
            return;
        }

        float dist = Vector3.Distance(transform.position, player.position);
        float distHome = Vector3.Distance(transform.position, homePos);
        if (!engaged)
        {
            if (dist <= detectRange) engaged = true;
            else return;
        }
        if (dist > maxChaseDistance || distHome > leashRadius)
        {
            engaged = false;
            if (agent != null && agent.isOnNavMesh)
            {
                agent.isStopped = false;
                agent.SetDestination(homePos);
            }
            return;
        }

        if (dist > meleeRange)
        {
            agent.isStopped = false;
            agent.SetDestination(player.position);
        }
        else
        {
            agent.isStopped = true;
            Vector3 look = player.position - transform.position; look.y = 0;
            if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);

            if (Time.time >= nextAttack)
            {
                nextAttack = Time.time + meleeCooldown;
                if (anim) anim.SetTrigger("Attack");
                player.GetComponentInParent<Health>()?.Damage(meleeDamage);
            }
        }

        if (phase >= 2 && Time.time >= nextSummon) Summon();
    }

    void Summon()
    {
        nextSummon = Time.time + summonCooldown;
        if (!minionPrefab) return;

        for (int i = 0; i < minionsPerSummon; i++)
        {
            Vector3 p = transform.position + Random.insideUnitSphere * 4f;
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                Instantiate(minionPrefab, hit.position, Quaternion.identity);
        }
    }

    void OnDied(Health h)
    {
        dead = true;
        agent.enabled = false;
        if (anim) anim.SetTrigger("Die");
        HotbarHUD.AddExperience(150f);
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 1.4f,
            new Color(0.42f, 1.00f, 0.38f), new Color(1.00f, 0.90f, 0.32f), 28, 4.2f, 0.12f, 0.9f);
        InventoryUI.ShowToast("<color=#68FF8A>Raja Goblin Dikalahkan! +150 XP</color>");
        if (GameManager.Instance) GameManager.Instance.BossDefeated = true;
        QuestManager.Instance?.Report(QuestObjective.Type.Kill, "raja_goblin");
        Destroy(gameObject, 6f);
    }
}


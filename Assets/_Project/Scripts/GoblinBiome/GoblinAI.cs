using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// AI untuk Goblin Biome dengan dukungan peran:
/// - Warrior: penyerang jarak dekat agresif
/// - Scout: pengintai yang membunyikan AlarmBell saat melihat Player
/// - Thrower: penyerang jarak jauh yang menjaga jarak
/// Mengimplementasikan IDamageable.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class GoblinAI : HostileMobBase, IDamageable
{
    public enum State { Patrol, Investigate, Chase, Attack, Dead }
    public enum Role { Warrior, Scout, Thrower }

    [Header("Peran")]
    public Role role = Role.Warrior;
    public float health = 40f;

    [Header("Patroli")]
    public Transform[] patrolPoints;
    public float waitAtPoint = 2f;
    public float patrolSpeed = 1.6f;

    [Header("Deteksi")]
    public float sightRange = 18f;
    [Range(10, 180)] public float sightAngle = 110f;
    public float hearingRange = 8f;
    public LayerMask obstructionMask = ~0;          // layer yang menghalangi pandangan
    public float loseTargetTime = 4f;

    [Header("Serangan")]
    public float chaseSpeed = 4.2f;
    public float maxChaseDistance = 28f;            // berhenti mengejar jika pemain terlalu jauh
    public float leashRadius = 35f;                 // batas maksimal jarak dari pos patroli awal
    public float attackRange = 1.8f;                // thrower: isi 12
    public float attackDamage = 8f;
    public float attackCooldown = 1.2f;
    public float keepDistance = 0f;                 // thrower: isi 9 agar menjaga jarak

    [Header("Alarm (khusus Scout)")]
    public AlarmBell alarmBell;

    public State Current { get; private set; } = State.Patrol;

    public override bool IsMobDead => Current == State.Dead;

    public override void OnRestoredFromPeaceful()
    {
        if (Current == State.Dead) return;
        Current = State.Patrol;
        GoToNextPatrolPoint();
    }

    NavMeshAgent agent;
    Transform player;
    IDamageable playerDamage;
    int patrolIndex;
    float waitTimer, lostTimer, nextAttack;
    Vector3 lastKnown;
    Vector3 homePosition;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        FindPlayerTarget();
    }

    void FindPlayerTarget()
    {
        var p = GameObject.FindGameObjectWithTag("Player") ?? GameObject.Find("Player");
        if (p != null)
        {
            player = p.transform;
            playerDamage = p.GetComponent<IDamageable>() ?? p.GetComponentInChildren<IDamageable>() ?? p.GetComponentInParent<IDamageable>();
        }
    }

    void Start()
    {
        homePosition = transform.position;
        if (player == null) FindPlayerTarget();
        GoToNextPatrolPoint();
    }

    void Update()
    {
        if (Current == State.Dead) return;
        if (player == null)
        {
            FindPlayerTarget();
            if (player == null) return;
        }
        if (agent == null || !agent.isOnNavMesh) return;

        if (ShouldIgnorePlayer)
        {
            if (Current == State.Chase || Current == State.Attack || Current == State.Investigate)
            {
                Current = State.Patrol;
                GoToNextPatrolPoint();
            }
            agent.speed = patrolSpeed;
            PatrolTick();
            return;
        }

        bool sees = CanSeePlayer();
        bool hears = Vector3.Distance(transform.position, player.position) < hearingRange;

        switch (Current)
        {
            case State.Patrol:
                agent.speed = patrolSpeed;
                if (sees) OnSpotted();
                else if (hears) Investigate(player.position);
                else PatrolTick();
                break;

            case State.Investigate:
                if (sees) OnSpotted();
                else if (!agent.pathPending && agent.remainingDistance < .6f)
                {
                    waitTimer += Time.deltaTime;
                    if (waitTimer > waitAtPoint) { Current = State.Patrol; GoToNextPatrolPoint(); }
                }
                break;

            case State.Chase:
                agent.speed = chaseSpeed;
                if (sees) { lostTimer = 0; lastKnown = player.position; }
                else lostTimer += Time.deltaTime;

                float dist = Vector3.Distance(transform.position, player.position);
                float distHome = Vector3.Distance(transform.position, homePosition);
                if (dist > maxChaseDistance || distHome > leashRadius)
                {
                    Current = State.Patrol;
                    agent.speed = patrolSpeed * 1.4f;
                    agent.SetDestination(homePosition);
                    break;
                }
                if (dist <= attackRange && sees) { Current = State.Attack; agent.ResetPath(); break; }

                if (keepDistance > 0 && dist < keepDistance) FleeFromPlayer();
                else agent.SetDestination(lastKnown);

                if (lostTimer > loseTargetTime) Investigate(lastKnown);
                break;

            case State.Attack:
                FaceTarget(player.position);
                float d = Vector3.Distance(transform.position, player.position);
                if (d > attackRange * 1.2f || !sees) { Current = State.Chase; break; }
                if (Time.time >= nextAttack)
                {
                    nextAttack = Time.time + attackCooldown;
                    if (!ShouldIgnorePlayer) playerDamage?.TakeDamage(attackDamage);
                    // Panggil animasi serang / lempar proyektil (thrower) jika ada
                }
                break;
        }
    }

    // ---------- Deteksi ----------
    bool CanSeePlayer()
    {
        if (ShouldIgnorePlayer) return false;
        Vector3 eye = transform.position + Vector3.up * 1f;
        Vector3 target = player.position + Vector3.up * 1f;
        Vector3 dir = target - eye;
        if (dir.magnitude > sightRange) return false;
        if (Vector3.Angle(transform.forward, dir) > sightAngle * .5f) return false;
        if (Physics.Raycast(eye, dir.normalized, out var hit, sightRange, obstructionMask, QueryTriggerInteraction.Ignore))
            return hit.transform == player || hit.transform.IsChildOf(player);
        return false;
    }

    void OnSpotted()
    {
        lastKnown = player.position;
        lostTimer = 0;
        if (role == Role.Scout && alarmBell != null) alarmBell.Ring();
        Current = State.Chase;
    }

    // ---------- Dipanggil dari luar (AlarmBell, suara, dll.) ----------
    public void Alert(Vector3 position)
    {
        if (Current == State.Dead || ShouldIgnorePlayer) return;
        lastKnown = position;
        if (Current == State.Patrol || Current == State.Investigate) Investigate(position);
    }

    void Investigate(Vector3 pos)
    {
        Current = State.Investigate;
        waitTimer = 0;
        if (!agent || !agent.isOnNavMesh) return;
        agent.speed = patrolSpeed * 1.6f;
        agent.SetDestination(pos);
    }

    // ---------- Patroli ----------
    void PatrolTick()
    {
        if (patrolPoints == null || patrolPoints.Length == 0) return;
        if (!agent || !agent.isOnNavMesh) return;
        if (agent.pathPending || agent.remainingDistance > .6f) return;
        waitTimer += Time.deltaTime;
        if (waitTimer >= waitAtPoint) GoToNextPatrolPoint();
    }

    void GoToNextPatrolPoint()
    {
        waitTimer = 0;
        if (patrolPoints == null || patrolPoints.Length == 0) return;
        if (!agent || !agent.isOnNavMesh) return;
        agent.SetDestination(patrolPoints[patrolIndex].position);
        patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
    }

    // ---------- Util ----------
    void FleeFromPlayer()
    {
        if (!agent || !agent.isOnNavMesh) return;
        Vector3 away = (transform.position - player.position).normalized * 4f;
        if (NavMesh.SamplePosition(transform.position + away, out var hit, 4f, NavMesh.AllAreas))
            agent.SetDestination(hit.position);
    }

    void FaceTarget(Vector3 p)
    {
        Vector3 d = p - transform.position; d.y = 0;
        if (d.sqrMagnitude < .01f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 8f * Time.deltaTime);
    }

    public void TakeDamage(float amount)
    {
        if (Current == State.Dead) return;
        health -= amount;
        if (health <= 0) Die();
        else if (!ShouldIgnorePlayer && (Current == State.Patrol || Current == State.Investigate)) OnSpotted();
    }

    void Die()
    {
        Current = State.Dead;
        if (agent != null) agent.enabled = false;
        HotbarHUD.AddExperience(20f);
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.8f,
            new Color(0.45f, 1.00f, 0.38f), new Color(0.95f, 0.96f, 0.45f), 12, 2.5f, 0.08f, 0.6f);
        Destroy(gameObject, 8f);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, hearingRange);
        Gizmos.color = Color.red;    Gizmos.DrawWireSphere(transform.position, attackRange);
        Gizmos.color = new Color(1, .5f, 0);
        Vector3 l = Quaternion.Euler(0, -sightAngle * .5f, 0) * transform.forward * sightRange;
        Vector3 r = Quaternion.Euler(0,  sightAngle * .5f, 0) * transform.forward * sightRange;
        Gizmos.DrawRay(transform.position, l); Gizmos.DrawRay(transform.position, r);
    }
}

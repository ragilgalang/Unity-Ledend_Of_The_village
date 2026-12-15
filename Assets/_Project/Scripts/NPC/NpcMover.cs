using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pengendali Pergerakan & Animasi Prosedural NPC Stylized.
/// Mengatur:
/// 1. Navigasi mandiri menyusuri waypoints patroli di desa (autonomous wander/patrol).
/// 2. Animasi langkah kaki dan ayunan tangan prosedural (walking cycle swing & bounce).
/// 3. Animasi bernapas saat diam (idle breathing bobbing & head glances).
/// 4. Reaksi ramah saat pemain mendekat (berhenti dan menatap pemain).
/// 5. Penguncian pijakan tanah (anti-melayang mutlak via ground raycasting).
/// </summary>
public class NpcMover : MonoBehaviour
{
    [Header("Titik Rute Patroli (Waypoints)")]
    public List<Vector3> waypoints = new List<Vector3>();
    public float moveSpeed = 1.5f;
    public float turnSpeed = 6f;
    public float stopDistance = 0.6f;
    public float waitTimeAtWaypoint = 4f;

    [Header("Deteksi & Interaksi Pemain")]
    public float playerDetectRadius = 3.5f;
    public bool pauseWhenPlayerNear = true;

    [Header("Hierarki Sendi Animasi Prosedural (Legacy)")]
    public Transform visualRoot;
    public Transform torsoTransform;
    public Transform headTransform;
    public Transform leftLeg;
    public Transform rightLeg;
    public Transform leftArm;
    public Transform rightArm;

    [Header("Rig Humanoid Terpadu (Otomatis Terdeteksi)")]
    public Transform walkingStaff;

    private int currentWaypointIndex = 0;
    private float waitTimer = 0f;
    private bool isWaiting = false;
    private bool isPlayerNear = false;
    private bool isMovingThisFrame = false;
    private Transform playerTransform;

    private Vector3 baseTorsoLocalPos;
    private float walkCycle = 0f;
    private float idleCycle = 0f;
    private float walkBlend = 0f;
    private float currentHeadYaw = 0f;
    private float currentHeadPitch = 0f;

    // Cache tulang rig Humanoid Kevin Iglesias (B-hips .. B-shin)
    private bool useHumanoidRig = false;
    private Transform bHips;
    private Transform bSpine;
    private Transform bChest;
    private Transform bHead;
    private Transform bUpArmL;
    private Transform bUpArmR;
    private Transform bForeL;
    private Transform bForeR;
    private Transform bHandR;
    private Transform bThighL;
    private Transform bThighR;
    private Transform bShinL;
    private Transform bShinR;
    private Vector3 staffBaseLocalPos;
    private bool hasStaffBasePos = false;

    // ── Logika Masuk Rumah Saat Malam (Night Shelter AI) ──
    private enum ShelterState { DayPatrol, GoingToPorch, EnteringHouse, SleepingInside, ExitingHouse }
    private ShelterState shelterState = ShelterState.DayPatrol;
    private VillageHouseHome assignedHome;
    private int homeSlotIndex = 0;
    private int avoidSideSign = 1;
    private float nightCheckTimer = 0f;
    private static readonly RaycastHit[] npcHits = new RaycastHit[12];

    void Start()
    {
        var playerObj = GameObject.FindWithTag("Player");
        if (playerObj) playerTransform = playerObj.transform;

        DetectHumanoidRig();

        if (torsoTransform)
            baseTorsoLocalPos = torsoTransform.localPosition;

        if (walkingStaff == null)
        {
            Transform foundStaff = transform.Find("Wizard_MysticStaff");
            if (foundStaff == null) foundStaff = transform.Find("Leader_CeremonialStaff");
            walkingStaff = foundStaff;
        }
        if (walkingStaff != null)
        {
            staffBaseLocalPos = walkingStaff.localPosition;
            hasStaffBasePos = true;
        }

        // Acak fase awal agar warga tidak berjalan serempak seperti robot
        idleCycle = Random.Range(0f, Mathf.PI * 2f);
        walkCycle = Random.Range(0f, Mathf.PI * 2f);

        // Jika tidak ada waypoints, buat waypoint di sekitar posisi awal
        if (waypoints == null || waypoints.Count == 0)
        {
            waypoints = new List<Vector3>
            {
                transform.position,
                transform.position + transform.forward * 4f,
                transform.position + transform.right * 3f,
                transform.position - transform.forward * 3f
            };
        }

        ClampToGround();
    }

    void DetectHumanoidRig()
    {
        bHips   = FindChildBone(transform, "B-hips");
        bSpine  = FindChildBone(transform, "B-spine");
        bChest  = FindChildBone(transform, "B-chest");
        bHead   = FindChildBone(transform, "B-head");
        bUpArmL = FindChildBone(transform, "B-upperArm.L");
        bUpArmR = FindChildBone(transform, "B-upperArm.R");
        bForeL  = FindChildBone(transform, "B-forearm.L");
        bForeR  = FindChildBone(transform, "B-forearm.R");
        bHandR  = FindChildBone(transform, "B-hand.R");
        bThighL = FindChildBone(transform, "B-thigh.L");
        bThighR = FindChildBone(transform, "B-thigh.R");
        bShinL  = FindChildBone(transform, "B-shin.L");
        bShinR  = FindChildBone(transform, "B-shin.R");

        useHumanoidRig = (bHips != null && bThighL != null && bThighR != null);
    }

    static Transform FindChildBone(Transform root, string targetName)
    {
        if (root == null) return null;
        if (root.name == targetName) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildBone(root.GetChild(i), targetName);
            if (found != null) return found;
        }
        return null;
    }

    void Update()
    {
        isMovingThisFrame = false;
        CheckPlayerProximity();

        // ── 1. LOGIKA MASUK RUMAH SAAT MALAM & KELUAR SAAT PAGI ──
        if (UpdateNightShelterRoutine())
            return;

        if (isPlayerNear && pauseWhenPlayerNear)
        {
            FacePlayer();
            if (!useHumanoidRig) AnimateIdle(true);
            else UpdateHumanoidCycles(false);
            return;
        }

        if (waypoints.Count == 0)
        {
            if (!useHumanoidRig) AnimateIdle(false);
            else UpdateHumanoidCycles(false);
            return;
        }

        if (isWaiting)
        {
            waitTimer -= Time.deltaTime;
            if (!useHumanoidRig) AnimateIdle(false);
            else UpdateHumanoidCycles(false);

            if (waitTimer <= 0f)
            {
                isWaiting = false;
                currentWaypointIndex = (currentWaypointIndex + 1) % waypoints.Count;
            }
            return;
        }

        // Bergerak menuju waypoint aktif
        Vector3 targetPos = waypoints[currentWaypointIndex];
        Vector3 moveOffset = targetPos - transform.position;
        moveOffset.y = 0; // Abaikan perbedaan ketinggian untuk kalkulasi horizontal

        float dist = moveOffset.magnitude;
        if (dist <= stopDistance)
        {
            isWaiting = true;
            waitTimer = waitTimeAtWaypoint + Random.Range(-1f, 1.5f);
            if (!useHumanoidRig) AnimateIdle(false);
            else UpdateHumanoidCycles(false);
            return;
        }

        // Putar menghadap arah gerak
        Vector3 moveDir = moveOffset.normalized;
        Quaternion targetRot = Quaternion.LookRotation(moveDir);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * Time.deltaTime);

        // Langkah maju dengan penghindaran rintangan halus agar warga tidak menabrak tembok rumah/tiang
        Vector3 safeDir = ComputeObstacleAvoidDir(moveDir, moveSpeed * Time.deltaTime);
        transform.position += safeDir * (moveSpeed * Time.deltaTime);

        ClampToGround();
        isMovingThisFrame = true;

        if (!useHumanoidRig) AnimateWalk();
        else UpdateHumanoidCycles(true);
    }

    private bool UpdateNightShelterRoutine()
    {
        bool isNight = DayNightCycle.Instance != null &&
                       (DayNightCycle.Instance.Hour >= 18.0f || DayNightCycle.Instance.Hour < 5.75f);

        if (isNight)
        {
            if (assignedHome == null && Time.time >= nightCheckTimer)
            {
                nightCheckTimer = Time.time + 1.5f;
                assignedHome = VillageHouseHome.ClaimNearestHome(this, out homeSlotIndex);
                if (assignedHome != null && shelterState == ShelterState.DayPatrol)
                    shelterState = ShelterState.GoingToPorch;
            }
            if (assignedHome != null && shelterState == ShelterState.DayPatrol)
                shelterState = ShelterState.GoingToPorch;
        }
        else
        {
            if (shelterState == ShelterState.SleepingInside || shelterState == ShelterState.EnteringHouse)
                shelterState = ShelterState.ExitingHouse;
            else if (shelterState == ShelterState.GoingToPorch)
                shelterState = ShelterState.DayPatrol;
        }

        if (shelterState == ShelterState.DayPatrol || assignedHome == null)
            return false;

        float dt = Time.deltaTime;
        float briskSpeed = moveSpeed * 1.45f;

        if (shelterState == ShelterState.GoingToPorch)
        {
            Vector3 target = assignedHome.PorchEntryPos;
            Vector3 toTarget = target - transform.position;
            toTarget.y = 0f;
            if (toTarget.magnitude <= 0.85f)
            {
                shelterState = ShelterState.EnteringHouse;
                return true;
            }

            Vector3 dir = ComputeObstacleAvoidDir(toTarget.normalized, briskSpeed * dt);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * dt);
            transform.position += dir * (briskSpeed * dt);
            ClampToGround();
            isMovingThisFrame = true;
            if (!useHumanoidRig) AnimateWalk(); else UpdateHumanoidCycles(true);
            return true;
        }

        if (shelterState == ShelterState.EnteringHouse)
        {
            Vector3 restPos = assignedHome.GetInteriorRestPos(homeSlotIndex);
            Vector3 toRest = restPos - transform.position;
            toRest.y = 0f;
            if (toRest.magnitude <= 0.45f)
            {
                Vector3 p = transform.position;
                p.y = assignedHome.FloorY;
                transform.position = p;
                shelterState = ShelterState.SleepingInside;
                if (!useHumanoidRig) AnimateIdle(false); else UpdateHumanoidCycles(false);
                return true;
            }

            Vector3 dir = toRest.normalized;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * dt);
            Vector3 next = transform.position + dir * (briskSpeed * dt);
            next.y = Mathf.Lerp(next.y, assignedHome.FloorY, Mathf.Clamp01(dt * 8f));
            transform.position = next;
            isMovingThisFrame = true;
            if (!useHumanoidRig) AnimateWalk(); else UpdateHumanoidCycles(true);
            return true;
        }

        if (shelterState == ShelterState.SleepingInside)
        {
            // Beristirahat tenang di dalam rumah sepanjang malam
            Vector3 p = transform.position;
            p.y = Mathf.Lerp(p.y, assignedHome.FloorY, Mathf.Clamp01(dt * 8f));
            transform.position = p;
            if (isPlayerNear) FacePlayer();
            if (!useHumanoidRig) AnimateIdle(isPlayerNear); else UpdateHumanoidCycles(false);
            return true;
        }

        if (shelterState == ShelterState.ExitingHouse)
        {
            Vector3 porch = assignedHome.PorchEntryPos;
            Vector3 toPorch = porch - transform.position;
            toPorch.y = 0f;
            if (toPorch.magnitude <= 0.75f)
            {
                shelterState = ShelterState.DayPatrol;
                isWaiting = false;
                return false;
            }

            Vector3 dir = toPorch.normalized;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * dt);
            transform.position += dir * (moveSpeed * 1.15f * dt);
            ClampToGround();
            isMovingThisFrame = true;
            if (!useHumanoidRig) AnimateWalk(); else UpdateHumanoidCycles(true);
            return true;
        }

        return false;
    }

    private Vector3 ComputeObstacleAvoidDir(Vector3 desiredDir, float step)
    {
        desiredDir.y = 0f;
        if (desiredDir.sqrMagnitude < 0.0001f) return transform.forward;
        desiredDir.Normalize();

        Vector3 origin = transform.position + Vector3.up * 0.9f;
        if (!IsBlockedAhead(origin, desiredDir, step + 1.15f))
            return desiredDir;

        float[] angles = { 35f, 65f, 95f, 125f };
        for (int i = 0; i < angles.Length; i++)
        {
            for (int s = 0; s < 2; s++)
            {
                int sign = (s == 0) ? avoidSideSign : -avoidSideSign;
                Vector3 cand = Quaternion.Euler(0f, angles[i] * sign, 0f) * desiredDir;
                if (!IsBlockedAhead(origin, cand, step + 1.15f))
                {
                    avoidSideSign = sign;
                    return cand.normalized;
                }
            }
        }
        avoidSideSign = -avoidSideSign;
        return desiredDir;
    }

    private bool IsBlockedAhead(Vector3 origin, Vector3 dir, float dist)
    {
        int cnt = Physics.SphereCastNonAlloc(origin, 0.34f, dir, npcHits, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < cnt; i++)
        {
            var c = npcHits[i].collider;
            if (c == null || c.transform.root == transform.root) continue;
            if (c.GetComponentInParent<PlayerController>() != null) continue;
            if (c.GetComponentInParent<NpcMover>() != null) continue;
            if (npcHits[i].normal.y >= 0.65f) continue;
            return true;
        }
        return false;
    }

    void UpdateHumanoidCycles(bool moving)
    {
        float dt = Time.deltaTime;
        idleCycle += dt * 1.9f;
        float targetBlend = moving ? 1f : 0f;
        walkBlend = Mathf.MoveTowards(walkBlend, targetBlend, dt * 5.5f);
        if (walkBlend > 0.001f)
        {
            walkCycle += dt * (moveSpeed * 4.6f);
        }
    }

    void LateUpdate()
    {
        if (!useHumanoidRig) return;

        // Dijalankan SETELAH Animator mengevaluasi pose Idle01 setiap frame:
        // menambahkan ayunan langkah realistis di sumbu dunia karakter (kebal perbedaan roll tulang FBX).
        Vector3 rightAxis = transform.right;
        Vector3 upAxis    = transform.up;
        float dt = Time.deltaTime;

        if (walkBlend > 0.001f)
        {
            float p = walkCycle;
            float sinP = Mathf.Sin(p);
            float cosP = Mathf.Cos(p);

            // 1. Panggul & tubuh naik-turun halus + condong maju ringan + rotasi bahu berlawanan langkah
            if (bHips != null)
            {
                float bob = Mathf.Abs(sinP) * 0.024f * walkBlend;
                bHips.position += upAxis * bob;
            }
            if (bSpine != null)
            {
                RotateBoneAroundWorldAxis(bSpine, 3.2f * walkBlend, rightAxis);
                RotateBoneAroundWorldAxis(bSpine, sinP * 4.5f * walkBlend, upAxis);
            }
            if (bChest != null)
            {
                RotateBoneAroundWorldAxis(bChest, sinP * 3.5f * walkBlend, upAxis);
            }

            // 2. Paha & lutut realistis (sudut negatif = ayun maju +Z, sudut positif = ayun/tekuk belakang -Z)
            float leftThighDeg  = -sinP * 24f * walkBlend;
            float rightThighDeg =  sinP * 24f * walkBlend;
            // Lutut manusia HANYA menekuk ke belakang (+deg) terutama saat kaki mengayun maju melewati tanah
            float leftKneeDeg   = (4f + Mathf.Max(0f,  cosP) * 30f) * walkBlend;
            float rightKneeDeg  = (4f + Mathf.Max(0f, -cosP) * 30f) * walkBlend;

            if (bThighL != null) RotateBoneAroundWorldAxis(bThighL, leftThighDeg, rightAxis);
            if (bShinL  != null) RotateBoneAroundWorldAxis(bShinL,  leftKneeDeg,  rightAxis);
            if (bThighR != null) RotateBoneAroundWorldAxis(bThighR, rightThighDeg, rightAxis);
            if (bShinR  != null) RotateBoneAroundWorldAxis(bShinR,  rightKneeDeg,  rightAxis);

            // 3. Ayunan lengan alami berlawanan kaki + tekukan siku ke depan (-deg)
            float rightArmScale = walkingStaff != null ? 0.35f : 1.0f;
            float leftArmDeg    =  sinP * 18f * walkBlend;
            float rightArmDeg   = -sinP * 18f * walkBlend * rightArmScale;
            float leftElbowDeg  = -(6f + Mathf.Max(0f, -sinP) * 15f) * walkBlend;
            float rightElbowDeg = walkingStaff != null
                ? -14f * walkBlend
                : -(6f + Mathf.Max(0f, sinP) * 15f) * walkBlend;

            if (bUpArmL != null) RotateBoneAroundWorldAxis(bUpArmL, leftArmDeg,    rightAxis);
            if (bForeL  != null) RotateBoneAroundWorldAxis(bForeL,  leftElbowDeg,  rightAxis);
            if (bUpArmR != null) RotateBoneAroundWorldAxis(bUpArmR, rightArmDeg,   rightAxis);
            if (bForeR  != null) RotateBoneAroundWorldAxis(bForeR,  rightElbowDeg, rightAxis);
        }

        // 4. Tatapan kepala alami (menatap pemain saat dekat, menoleh santai saat beristirahat)
        float targetYaw = 0f;
        float targetPitch = 0f;
        if (isPlayerNear && playerTransform != null)
        {
            Vector3 toPlayer = playerTransform.position - transform.position;
            Vector3 localDir = transform.InverseTransformDirection(toPlayer.normalized);
            targetYaw = Mathf.Clamp(Mathf.Atan2(localDir.x, Mathf.Max(0.25f, localDir.z)) * Mathf.Rad2Deg, -35f, 35f);
            targetPitch = 2f;
        }
        else if (!isMovingThisFrame)
        {
            targetYaw = Mathf.Sin(idleCycle * 0.42f) * 11f;
            targetPitch = Mathf.Sin(idleCycle * 0.28f) * 2.5f;
        }
        currentHeadYaw   = Mathf.Lerp(currentHeadYaw,   targetYaw,   dt * 5f);
        currentHeadPitch = Mathf.Lerp(currentHeadPitch, targetPitch, dt * 5f);
        if (bHead != null && (Mathf.Abs(currentHeadYaw) > 0.05f || Mathf.Abs(currentHeadPitch) > 0.05f))
        {
            RotateBoneAroundWorldAxis(bHead, currentHeadYaw, upAxis);
            RotateBoneAroundWorldAxis(bHead, currentHeadPitch, rightAxis);
        }

        // 5. Tongkat jalan / mistis tetap tegak alami mengikuti genggaman tangan kanan
        if (walkingStaff != null)
        {
            if (bHandR != null)
            {
                Vector3 handLocal = transform.InverseTransformPoint(bHandR.position);
                float liftY = walkBlend > 0.01f ? Mathf.Max(0f, Mathf.Sin(walkCycle)) * 0.07f * walkBlend : 0f;
                walkingStaff.localPosition = new Vector3(
                    handLocal.x + 0.04f,
                    liftY,
                    handLocal.z + 0.05f);
            }
            else if (hasStaffBasePos)
            {
                walkingStaff.localPosition = staffBaseLocalPos;
            }
            walkingStaff.localRotation = Quaternion.Euler(walkBlend > 0.01f ? -Mathf.Sin(walkCycle) * 5f * walkBlend : 0f, 0f, 0f);
        }
    }

    static void RotateBoneAroundWorldAxis(Transform bone, float angleDeg, Vector3 worldAxis)
    {
        if (bone == null || Mathf.Abs(angleDeg) < 0.001f) return;
        bone.rotation = Quaternion.AngleAxis(angleDeg, worldAxis) * bone.rotation;
    }

    void CheckPlayerProximity()
    {
        if (!playerTransform) return;
        float dist = Vector3.Distance(transform.position, playerTransform.position);
        isPlayerNear = (dist <= playerDetectRadius);
    }

    void FacePlayer()
    {
        if (!playerTransform) return;
        Vector3 lookDir = playerTransform.position - transform.position;
        lookDir.y = 0;
        if (lookDir.sqrMagnitude > 0.01f)
        {
            Quaternion targetRot = Quaternion.LookRotation(lookDir);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * Time.deltaTime);
        }

        if (headTransform)
        {
            // Tatap pemain dengan sedikit anggukan hangat
            headTransform.localRotation = Quaternion.Slerp(
                headTransform.localRotation,
                Quaternion.Euler(4f, 0, 0),
                Time.deltaTime * 4f
            );
        }
    }

    void AnimateWalk()
    {
        walkCycle += Time.deltaTime * (moveSpeed * 4.2f);

        float legAngle = Mathf.Sin(walkCycle) * 28f;
        float armAngle = -legAngle * 0.75f;

        if (leftLeg)  leftLeg.localRotation  = Quaternion.Euler(legAngle, 0, 0);
        if (rightLeg) rightLeg.localRotation = Quaternion.Euler(-legAngle, 0, 0);

        if (leftArm)  leftArm.localRotation  = Quaternion.Euler(armAngle, 0, 0);
        if (rightArm) rightArm.localRotation = Quaternion.Euler(-armAngle, 0, 0);

        // Langkah naik-turun tubuh realistis (hip bobbing)
        if (torsoTransform)
        {
            float bob = Mathf.Abs(Mathf.Sin(walkCycle)) * 0.04f;
            torsoTransform.localPosition = baseTorsoLocalPos + Vector3.up * bob;
            torsoTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(walkCycle) * 2.2f);
        }

        if (headTransform)
        {
            headTransform.localRotation = Quaternion.Euler(Mathf.Sin(walkCycle * 2f) * 2f, 0, 0);
        }
    }

    void AnimateIdle(bool attentiveToPlayer)
    {
        idleCycle += Time.deltaTime * 2.0f;

        // Bernapas lembut
        float breathe = Mathf.Sin(idleCycle) * 0.015f;
        if (torsoTransform)
        {
            torsoTransform.localPosition = Vector3.Lerp(
                torsoTransform.localPosition,
                baseTorsoLocalPos + Vector3.up * breathe,
                Time.deltaTime * 5f
            );
            torsoTransform.localRotation = Quaternion.Slerp(torsoTransform.localRotation, Quaternion.identity, Time.deltaTime * 4f);
        }

        // Kaki kembali tegak rileks
        if (leftLeg)  leftLeg.localRotation  = Quaternion.Slerp(leftLeg.localRotation, Quaternion.identity, Time.deltaTime * 6f);
        if (rightLeg) rightLeg.localRotation = Quaternion.Slerp(rightLeg.localRotation, Quaternion.identity, Time.deltaTime * 6f);

        // Tangan beristirahat rileks di samping tubuh
        if (leftArm)  leftArm.localRotation  = Quaternion.Slerp(leftArm.localRotation, Quaternion.identity, Time.deltaTime * 6f);
        if (rightArm) rightArm.localRotation = Quaternion.Slerp(rightArm.localRotation, Quaternion.identity, Time.deltaTime * 6f);

        // Menoleh santai jika tidak sedang menatap pemain
        if (headTransform && !attentiveToPlayer)
        {
            float glance = Mathf.Sin(idleCycle * 0.45f) * 14f;
            headTransform.localRotation = Quaternion.Euler(0, glance, 0);
        }
    }

    void ClampToGround()
    {
        // Pastikan NPC tidak pernah melayang dan berdiri kokoh di atas tanah.
        // Abaikan collider milik NPC sendiri, NPC lain, Player, maupun trigger collider.
        RaycastHit[] hits = Physics.RaycastAll(transform.position + Vector3.up * 2f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (var hit in hits)
        {
            if (hit.transform.IsChildOf(transform) || hit.transform == transform)
                continue;
            if (hit.collider != null && (hit.collider.CompareTag("NPC") || hit.collider.CompareTag("Player")))
                continue;

            Vector3 p = transform.position;
            p.y = hit.point.y;
            transform.position = p;
            return;
        }
    }

    public void SetWaypoints(List<Vector3> newWaypoints)
    {
        waypoints = new List<Vector3>(newWaypoints);
        currentWaypointIndex = 0;
        isWaiting = false;
    }
}


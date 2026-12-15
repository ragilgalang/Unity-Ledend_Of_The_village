using UnityEngine;

/// <summary>
/// Engine Pergerakan Cerdas Terpadu (Anti-Tembus, Anti-Geter, Anti-Terbang, Anti-Lompat Halangan)
/// untuk seluruh mob darat maupun akuatik di Bumi Eldara:
/// 1. Memindai penghalang di depan (rumah, dinding, batu, tebing, pohon) sebelum melangkah.
/// 2. Jika target terhalang, memilih jalur memutar paling bebas dan berkomitmen (detour lock) agar tidak bergetar.
/// 3. Tidak pernah terbang, menembus, atau melompati bangunan/batu/dinding.
/// 4. Saat mentok dinding, meluncur halus mengikuti bidang dinding sambil memutar mencari jalan baru tanpa jitter.
/// </summary>
public static class EldaraSmartMobSteering
{
    public class SteeringState
    {
        public Vector3 smoothedDir;
        public Vector3 committedDetourDir;
        public float detourTimer;
        public int preferredSide = 1; // +1 kanan, -1 kiri
        public Vector3 lastStuckCheckPos;
        public float stuckTimer;
    }

    private static readonly float[] FanAnglesDeg = { 24f, -24f, 48f, -48f, 76f, -76f, 108f, -108f, 142f, -142f };
    private static readonly RaycastHit[] CastBuf = new RaycastHit[16];
    private static readonly Collider[] OverlapBuf = new Collider[16];

    private static bool IsSolidObstacle(Collider col, Transform selfRoot, Transform ignoreTarget = null)
    {
        if (col == null || col.isTrigger) return false;
        Transform ct = col.transform;
        if (selfRoot != null && (ct == selfRoot || ct.IsChildOf(selfRoot))) return false;
        if (ignoreTarget != null && (ct == ignoreTarget || ct.IsChildOf(ignoreTarget))) return false;
        if (ct.GetComponentInParent<PlayerController>() != null) return false;
        if (ct.GetComponentInParent<HostileMobBase>() != null) return false;
        if (ct.GetComponentInParent<VillageGuardianGolem>() != null) return false;
        if (ct.GetComponentInParent<OceanSwimmer>() != null) return false;

        string n = col.name;
        if (n.IndexOf("Water", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.IndexOf("SeaSurface", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return false;

        return true;
    }

    private static bool SweepBlocked(Vector3 origin, float radius, Vector3 dir, float dist, Transform selfRoot, Transform ignoreTarget, out RaycastHit nearestHit)
    {
        nearestHit = default;
        if (dist <= 0.001f || dir.sqrMagnitude < 0.0001f) return false;

        int hits = Physics.SphereCastNonAlloc(origin, radius, dir.normalized, CastBuf, dist, ~0, QueryTriggerInteraction.Ignore);
        float bestD = float.MaxValue;
        bool found = false;

        for (int i = 0; i < hits; i++)
        {
            var h = CastBuf[i];
            if (!IsSolidObstacle(h.collider, selfRoot, ignoreTarget)) continue;
            // Abaikan lantai datar normal (normal mengarah ke atas > 0.72) pada sweep horizontal
            if (Mathf.Abs(dir.y) < 0.25f && h.normal.y > 0.72f) continue;

            if (h.distance < bestD)
            {
                bestD = h.distance;
                nearestHit = h;
                found = true;
            }
        }
        return found;
    }

    /// <summary>
    /// Pergerakan Cerdas 2D Darat (Anti-Tembus, Anti-Terbang, Anti-Melompati Rumah/Batu, Anti-Geter).
    /// Mengembalikan arah gerak horizontal aktual yang sudah halus untuk rotasi mob.
    /// </summary>
    public static Vector3 StepGround2D(
        Transform tr,
        SteeringState state,
        Vector3 desiredHorizDir,
        float speed,
        float dt,
        float bodyRadius = 0.55f,
        float castHeight = 0.95f,
        Transform ignoreTarget = null)
    {
        if (tr == null || state == null || dt <= 0f || speed <= 0.001f)
            return Vector3.zero;

        desiredHorizDir.y = 0f;
        if (desiredHorizDir.sqrMagnitude < 0.0001f) return Vector3.zero;
        desiredHorizDir.Normalize();

        Vector3 origin = tr.position + Vector3.up * castHeight;
        float lookAhead = Mathf.Max(bodyRadius * 2.6f, speed * 0.55f + bodyRadius);

        // 1. Cek jika sedang berkomitmen memutar (detour lock anti-geter)
        Vector3 targetDir = desiredHorizDir;
        if (state.detourTimer > 0f)
        {
            state.detourTimer = Mathf.Max(0f, state.detourTimer - dt);
            // Hanya batal detour lebih awal jika jalur langsung ke musuh benar-benar bebas jauh!
            if (!SweepBlocked(origin, bodyRadius * 0.95f, desiredHorizDir, lookAhead * 1.15f, tr, ignoreTarget, out _))
            {
                state.detourTimer = 0f;
                targetDir = desiredHorizDir;
            }
            else if (!SweepBlocked(origin, bodyRadius * 0.90f, state.committedDetourDir, lookAhead * 0.85f, tr, ignoreTarget, out _))
            {
                targetDir = state.committedDetourDir;
            }
            else
            {
                // Detour ikut terhalang -> cari ulang sisi memutar baru
                state.detourTimer = 0f;
            }
        }

        // 2. Jika jalur depan terhalang rumah/tembok/batu, cari sudut memutar paling bebas
        if (state.detourTimer <= 0f && SweepBlocked(origin, bodyRadius * 0.95f, targetDir, lookAhead, tr, ignoreTarget, out RaycastHit frontHit))
        {
            Vector3 bestDir = Vector3.zero;
            float bestScore = -999f;

            for (int i = 0; i < FanAnglesDeg.Length; i++)
            {
                float ang = FanAnglesDeg[i] * state.preferredSide;
                Vector3 cand = Quaternion.Euler(0f, ang, 0f) * desiredHorizDir;
                cand.y = 0f;
                cand.Normalize();

                bool blocked = SweepBlocked(origin, bodyRadius * 0.88f, cand, lookAhead * 1.1f, tr, ignoreTarget, out RaycastHit ch);
                float clearDist = blocked ? ch.distance : lookAhead * 1.35f;
                float alignBonus = Vector3.Dot(cand, desiredHorizDir) * 1.1f;
                float sideConsistency = (Mathf.Sign(ang) == Mathf.Sign(state.preferredSide)) ? 0.35f : 0f;
                float score = clearDist + alignBonus + sideConsistency;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestDir = cand;
                }
            }

            if (bestDir.sqrMagnitude > 0.01f)
            {
                targetDir = bestDir;
                state.committedDetourDir = bestDir;
                state.detourTimer = 1.15f;
                float crossY = Vector3.Cross(desiredHorizDir, bestDir).y;
                if (Mathf.Abs(crossY) > 0.05f) state.preferredSide = crossY >= 0f ? 1 : -1;
            }
            else
            {
                // Meluncur halus mengikuti bidang dinding (wall-slide)
                Vector3 slide = Vector3.ProjectOnPlane(desiredHorizDir, new Vector3(frontHit.normal.x, 0f, frontHit.normal.z).normalized);
                slide.y = 0f;
                targetDir = slide.sqrMagnitude > 0.01f ? slide.normalized : -desiredHorizDir;
                state.committedDetourDir = targetDir;
                state.detourTimer = 0.95f;
            }
        }

        // 3. Smoothing arah gerak (menghilangkan 100% getaran kiri-kanan!)
        if (state.smoothedDir.sqrMagnitude < 0.01f) state.smoothedDir = targetDir;
        else state.smoothedDir = Vector3.Slerp(state.smoothedDir, targetDir, Mathf.Clamp01(dt * 7.5f));
        state.smoothedDir.y = 0f;
        if (state.smoothedDir.sqrMagnitude > 0.001f) state.smoothedDir.Normalize();

        // 4. Sweep-test langkah aktual (anti-tembus dinding/rumah/batu!)
        float stepDist = speed * dt;
        Vector3 moveVec = state.smoothedDir * stepDist;

        if (SweepBlocked(origin, bodyRadius * 0.92f, state.smoothedDir, stepDist + 0.14f, tr, ignoreTarget, out RaycastHit stepHit))
        {
            // Meluncur sepanjang dinding secara halus tanpa menembus
            Vector3 wallNorm = new Vector3(stepHit.normal.x, 0f, stepHit.normal.z);
            if (wallNorm.sqrMagnitude > 0.001f) wallNorm.Normalize();
            Vector3 slideDir = Vector3.ProjectOnPlane(state.smoothedDir, wallNorm);
            slideDir.y = 0f;

            if (slideDir.sqrMagnitude > 0.04f)
            {
                slideDir.Normalize();
                if (!SweepBlocked(origin, bodyRadius * 0.88f, slideDir, stepDist * 0.85f + 0.10f, tr, ignoreTarget, out _))
                {
                    moveVec = slideDir * (stepDist * 0.80f);
                    state.committedDetourDir = slideDir;
                    state.detourTimer = Mathf.Max(state.detourTimer, 0.85f);
                }
                else
                {
                    moveVec = Vector3.zero;
                    state.preferredSide = -state.preferredSide;
                    state.detourTimer = 0f;
                }
            }
            else
            {
                moveVec = Vector3.zero;
                state.preferredSide = -state.preferredSide;
                state.detourTimer = 0f;
            }
        }

        // 5. Terapkan pergerakan horizontal + dorongan lembut jika sedikit overlap (tanpa pantul bergetar)
        Vector3 nextPos = tr.position + moveVec;
        nextPos = ResolveHorizontalOverlapSoft(nextPos, bodyRadius * 0.85f, castHeight, tr, ignoreTarget, dt);

        // Deteksi stuck jangka panjang -> balik sisi detour
        state.stuckTimer += dt;
        if (state.stuckTimer >= 1.2f)
        {
            if (Vector3.Distance(nextPos, state.lastStuckCheckPos) < 0.35f)
            {
                state.preferredSide = -state.preferredSide;
                state.committedDetourDir = Quaternion.Euler(0f, 95f * state.preferredSide, 0f) * desiredHorizDir;
                state.detourTimer = 1.35f;
            }
            state.lastStuckCheckPos = nextPos;
            state.stuckTimer = 0f;
        }

        tr.position = nextPos;
        return state.smoothedDir;
    }

    private static Vector3 ResolveHorizontalOverlapSoft(Vector3 pos, float radius, float castHeight, Transform selfRoot, Transform ignoreTarget, float dt)
    {
        Vector3 center = pos + Vector3.up * castHeight;
        int n = Physics.OverlapSphereNonAlloc(center, radius, OverlapBuf, ~0, QueryTriggerInteraction.Ignore);
        Vector3 totalPush = Vector3.zero;

        for (int i = 0; i < n; i++)
        {
            var col = OverlapBuf[i];
            if (!IsSolidObstacle(col, selfRoot, ignoreTarget)) continue;

            // Gunakan ClosestPoint jika didukung, lalu dorong horizontal lembut (tidak pernah loncat ke atas/atap!)
            Vector3 closest = col.ClosestPoint(center);
            Vector3 diff = center - closest;
            diff.y = 0f;
            float dist = diff.magnitude;
            if (dist < radius && dist > 0.001f)
            {
                float pen = radius - dist;
                totalPush += (diff / dist) * pen;
            }
        }

        if (totalPush.sqrMagnitude > 0.0001f)
        {
            // Clamping lembut agar tidak pernah loncat/bergetar!
            float maxPush = Mathf.Min(totalPush.magnitude, Mathf.Max(0.04f, dt * 3.5f));
            pos += totalPush.normalized * maxPush;
        }
        return pos;
    }

    /// <summary>
    /// Pergerakan Cerdas 3D Akuatik (untuk Ikan, Paus, Guardian, Elder Guardian, Kraken, Mini Kraken).
    /// Anti-tembus tebing/bangunan/karang, anti-geter, dan tetap berada di dalam batas kedalaman air!
    /// </summary>
    public static Vector3 StepAquatic3D(
        Transform tr,
        SteeringState state,
        Vector3 desiredDir3D,
        float speed,
        float dt,
        float bodyRadius,
        float minY,
        float maxY,
        float maxX = -255f,
        Transform ignoreTarget = null)
    {
        if (tr == null || state == null || dt <= 0f || speed <= 0.001f)
            return Vector3.zero;

        if (desiredDir3D.sqrMagnitude < 0.0001f) return Vector3.zero;
        desiredDir3D.Normalize();

        Vector3 origin = tr.position;
        float lookAhead = Mathf.Max(bodyRadius * 2.3f, speed * 0.65f + bodyRadius);

        // 1. Cek detour lock anti-geter
        Vector3 targetDir = desiredDir3D;
        if (state.detourTimer > 0f)
        {
            state.detourTimer = Mathf.Max(0f, state.detourTimer - dt);
            if (!SweepBlocked(origin, bodyRadius * 0.90f, desiredDir3D, lookAhead * 1.15f, tr, ignoreTarget, out _))
            {
                state.detourTimer = 0f;
                targetDir = desiredDir3D;
            }
            else if (!SweepBlocked(origin, bodyRadius * 0.85f, state.committedDetourDir, lookAhead * 0.85f, tr, ignoreTarget, out _))
            {
                targetDir = state.committedDetourDir;
            }
            else
            {
                state.detourTimer = 0f;
            }
        }

        // 2. Jika arah depan terhalang tebing laut / reruntuhan / dasar karang, pindai arah 3D paling bebas
        if (state.detourTimer <= 0f && SweepBlocked(origin, bodyRadius * 0.90f, targetDir, lookAhead, tr, ignoreTarget, out RaycastHit frontHit))
        {
            Vector3 bestDir = Vector3.zero;
            float bestScore = -999f;

            // Coba kipas horizontal + sedikit variasi naik/turun dalam batas kedalaman air
            for (int i = 0; i < FanAnglesDeg.Length; i++)
            {
                float ang = FanAnglesDeg[i] * state.preferredSide;
                Vector3 hDir = Quaternion.Euler(0f, ang, 0f) * new Vector3(desiredDir3D.x, 0f, desiredDir3D.z);
                if (hDir.sqrMagnitude < 0.001f) hDir = tr.right * state.preferredSide;
                hDir.Normalize();

                float[] pitchOffsets = { 0f, 0.28f, -0.28f };
                for (int p = 0; p < pitchOffsets.Length; p++)
                {
                    float py = pitchOffsets[p];
                    if (origin.y >= maxY - 1.0f && py > 0f) continue;
                    if (origin.y <= minY + 1.0f && py < 0f) continue;

                    Vector3 cand = new Vector3(hDir.x, py, hDir.z).normalized;
                    bool blocked = SweepBlocked(origin, bodyRadius * 0.84f, cand, lookAhead * 1.05f, tr, ignoreTarget, out RaycastHit ch);
                    float clearDist = blocked ? ch.distance : lookAhead * 1.35f;
                    float align = Vector3.Dot(cand, desiredDir3D) * 1.2f;
                    float score = clearDist + align;

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestDir = cand;
                    }
                }
            }

            if (bestDir.sqrMagnitude > 0.01f)
            {
                targetDir = bestDir;
                state.committedDetourDir = bestDir;
                state.detourTimer = 1.25f;
            }
            else
            {
                Vector3 slide = Vector3.ProjectOnPlane(desiredDir3D, frontHit.normal);
                targetDir = slide.sqrMagnitude > 0.01f ? slide.normalized : frontHit.normal;
                state.committedDetourDir = targetDir;
                state.detourTimer = 1.0f;
            }
        }

        // 3. Smoothing arah 3D (menghilangkan getaran!)
        if (state.smoothedDir.sqrMagnitude < 0.01f) state.smoothedDir = targetDir;
        else state.smoothedDir = Vector3.Slerp(state.smoothedDir, targetDir, Mathf.Clamp01(dt * 4.5f)).normalized;

        // 4. Sweep-test langkah aktual + wall-slide lembut (anti-tembus!)
        float stepDist = speed * dt;
        Vector3 moveVec = state.smoothedDir * stepDist;

        if (SweepBlocked(origin, bodyRadius * 0.88f, state.smoothedDir, stepDist + 0.18f, tr, ignoreTarget, out RaycastHit stepHit))
        {
            Vector3 slide = Vector3.ProjectOnPlane(state.smoothedDir, stepHit.normal);
            if (slide.sqrMagnitude > 0.02f)
            {
                slide.Normalize();
                if (!SweepBlocked(origin, bodyRadius * 0.84f, slide, stepDist * 0.8f + 0.12f, tr, ignoreTarget, out _))
                {
                    moveVec = slide * (stepDist * 0.78f);
                    state.committedDetourDir = slide;
                    state.detourTimer = Mathf.Max(state.detourTimer, 0.9f);
                }
                else
                {
                    // Mundur sangat lembut menjauhi permukaan dinding tanpa geter
                    moveVec = stepHit.normal * (stepDist * 0.35f);
                    state.preferredSide = -state.preferredSide;
                    state.detourTimer = 0f;
                }
            }
            else
            {
                moveVec = stepHit.normal * (stepDist * 0.35f);
                state.preferredSide = -state.preferredSide;
            }
        }

        Vector3 nextPos = tr.position + moveVec;

        // Soft 3D overlap separation (lembut, anti-geter, anti-tembus)
        int ov = Physics.OverlapSphereNonAlloc(nextPos, bodyRadius * 0.82f, OverlapBuf, ~0, QueryTriggerInteraction.Ignore);
        Vector3 push = Vector3.zero;
        for (int i = 0; i < ov; i++)
        {
            var col = OverlapBuf[i];
            if (!IsSolidObstacle(col, tr, ignoreTarget)) continue;
            Vector3 closest = col.ClosestPoint(nextPos);
            Vector3 d = nextPos - closest;
            float dist = d.magnitude;
            if (dist < bodyRadius * 0.82f && dist > 0.001f)
                push += (d / dist) * (bodyRadius * 0.82f - dist);
        }
        if (push.sqrMagnitude > 0.0001f)
        {
            float maxP = Mathf.Min(push.magnitude, Mathf.Max(0.05f, dt * 3.8f));
            nextPos += push.normalized * maxP;
        }

        nextPos.y = Mathf.Clamp(nextPos.y, minY, maxY);
        if (maxX < 9999f) nextPos.x = Mathf.Min(nextPos.x, maxX);

        tr.position = nextPos;
        return state.smoothedDir;
    }
}

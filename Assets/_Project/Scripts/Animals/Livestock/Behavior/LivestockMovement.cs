using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Pergerakan, AI State Machine, Sensor Rintangan/Bioma, & Animasi Prosedural Hewan Ternak:
/// - State AI: Idle, Wandering (jalan santai), Grazing (merumput/mematuk), FollowingFood (mengikuti makanan favorit), Fleeing (kabur panik).
/// - Pergerakan halus menghadap arah gerak (+Z), menghindari tembok/air/rawa/lautan/jurang, serta menyesuaikan kemiringan lereng tanah.
/// - Animasi prosedural real-time: langkah diagonal 4 kaki / 2 kaki ayam, pernapasan, menunduk merumput, kedutan telinga, kibasan ekor, & kepakan sayap.
/// </summary>
public partial class EldaraLivestockAI
{
    private void UpdateAIState(float dt)
    {
        if (state == AIState.Fleeing)
        {
            fleeTimer -= dt;
            stateTimer -= dt;
            if (stateTimer <= 0f)
            {
                PickFleeTarget();
                stateTimer = Random.Range(0.9f, 1.5f);
            }
            if (fleeTimer <= 0f)
            {
                state = AIState.Idle;
                stateTimer = Random.Range(1.5f, 3.0f);
            }
            return;
        }

        // Cek apakah pemain memegang makanan favorit di Hotbar (ala Minecraft!)
        bool lured = IsPlayerHoldingFavoriteFood(out float distToPlayer);
        if (lured && distToPlayer <= 11f)
        {
            state = AIState.FollowingFood;
            targetPos = playerTransform.position;
            return;
        }
        else if (state == AIState.FollowingFood)
        {
            state = AIState.Idle;
            stateTimer = Random.Range(1.5f, 3.2f);
        }

        stateTimer -= dt;
        if (state == AIState.Idle)
        {
            if (stateTimer <= 0f)
            {
                float roll = Random.value;
                // Domba tercukur lebih sering merumput agar wolnya cepat tumbuh kembali
                float grazeChance = (species == LivestockSpecies.Sheep && isSheared && shearRegrowCooldown <= 0f) ? 0.58f : 0.34f;
                if (roll < grazeChance)
                {
                    state = AIState.Grazing;
                    stateTimer = species == LivestockSpecies.Chicken ? Random.Range(2.0f, 3.8f) : Random.Range(3.2f, 5.5f);
                }
                else
                {
                    PickWanderTarget();
                    state = AIState.Wandering;
                    stateTimer = Random.Range(4.5f, 9.0f);
                }
            }
        }
        else if (state == AIState.Grazing)
        {
            if (stateTimer <= 0f)
            {
                // Selesai merumput -> wol domba tumbuh kembali!
                if (species == LivestockSpecies.Sheep && isSheared && shearRegrowCooldown <= 0f)
                {
                    isSheared = false;
                    EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.7f,
                        new Color(0.96f, 0.95f, 0.90f), new Color(0.65f, 0.90f, 0.45f), 8, 1.8f, 0.08f, 0.6f);
                }
                state = AIState.Idle;
                stateTimer = Random.Range(1.4f, 3.6f);
            }
        }
        else if (state == AIState.Wandering)
        {
            Vector3 toTarget = targetPos - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.45f || stateTimer <= 0f)
            {
                state = AIState.Idle;
                stateTimer = Random.Range(2.0f, 5.2f);
            }
        }
    }

    private void UpdateMovement(float dt)
    {
        float desiredSpeed = 0f;
        Vector3 moveDir = Vector3.zero;

        if (state == AIState.Wandering || state == AIState.Fleeing)
        {
            Vector3 toT = targetPos - transform.position;
            toT.y = 0f;
            if (toT.sqrMagnitude > 0.05f)
            {
                moveDir = toT.normalized;
                desiredSpeed = state == AIState.Fleeing ? fleeSpeed : walkSpeed;
            }
        }
        else if (state == AIState.FollowingFood && playerTransform != null)
        {
            Vector3 toP = playerTransform.position - transform.position;
            toP.y = 0f;
            float dist = toP.magnitude;
            if (dist > 0.1f) moveDir = toP / dist;
            desiredSpeed = dist > 2.4f ? walkSpeed * 1.25f : 0f;
        }

        if (moveDir.sqrMagnitude > 0.001f)
        {
            Quaternion goalRot = Quaternion.LookRotation(moveDir, Vector3.up);
            float turnRate = state == AIState.Fleeing ? turnSpeedDeg * 1.8f : turnSpeedDeg;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, goalRot, turnRate * dt);

            float align = Mathf.Clamp01(Vector3.Dot(transform.forward, moveDir));
            desiredSpeed *= Mathf.Lerp(0.25f, 1.0f, align * align);
        }

        // Sensor rintangan & tepi air agar hewan tidak menabrak tembok rumah atau masuk dasar danau
        if (desiredSpeed > 0.05f)
        {
            if (IsPathBlockedOrWater(transform.forward))
            {
                if (state == AIState.Wandering)
                {
                    PickWanderTarget();
                }
                else if (state == AIState.Fleeing)
                {
                    transform.Rotate(0f, Random.value < 0.5f ? 75f : -75f, 0f);
                }
                desiredSpeed = 0f;
            }
        }

        currentSpeed = Mathf.MoveTowards(currentSpeed, desiredSpeed, dt * (state == AIState.Fleeing ? 12f : 5.5f));
        if (currentSpeed > 0.01f)
        {
            transform.position += transform.forward * (currentSpeed * dt);
        }
    }

    private bool IsPathBlockedOrWater(Vector3 dir)
    {
        float probeDist = species == LivestockSpecies.Camel ? 1.75f : (species == LivestockSpecies.Cow ? 1.45f : (species == LivestockSpecies.Chicken ? 0.75f : 1.10f));
        Vector3 rayOrigin = transform.position + Vector3.up * (rig != null ? rig.colliderHeight * 0.45f : 0.45f);

        if (Physics.Raycast(rayOrigin, dir, out RaycastHit wallHit, probeDist, ~0, QueryTriggerInteraction.Ignore))
        {
            if (wallHit.transform.root != transform.root &&
                wallHit.collider.GetComponentInParent<EldaraLivestockAI>() == null &&
                wallHit.collider.GetComponentInParent<PlayerController>() == null)
            {
                // Abaikan lereng landai yang masih bisa dinaiki (< 42 derajat)
                if (wallHit.normal.y < 0.72f)
                    return true;
            }
        }

        // Cek ketinggian tanah & kelayakan bioma di depan — hindari air, rawa, lautan, atau jurang curam
        Vector3 ahead = transform.position + dir * probeDist;
        if (!EldaraLivestockSpawner.IsPositionEligibleForLivestock(ahead.x, ahead.z))
            return true;
        if (TrySampleGroundY(ahead, out float aheadY))
        {
            if (aheadY < -0.10f) return true;
            if (Mathf.Abs(aheadY - transform.position.y) > 1.25f) return true;
        }
        return false;
    }

    private void SnapToGround(bool instant)
    {
        if (TrySampleGround(transform.position, out float gy, out Vector3 normal))
        {
            Vector3 p = transform.position;
            p.y = instant ? gy : Mathf.Lerp(p.y, gy, Mathf.Clamp01(Time.deltaTime * 14f));
            transform.position = p;

            // Sesuaikan kemiringan tubuh mengikuti lereng bukit agar seluruh kuku menapak tanah rata
            if (visualRigTransform != null)
            {
                Vector3 localNorm = transform.InverseTransformDirection(normal);
                localNorm.y = Mathf.Max(0.75f, localNorm.y);
                Quaternion slopeRot = Quaternion.FromToRotation(Vector3.up, localNorm.normalized);
                visualRigTransform.localRotation = instant
                    ? slopeRot
                    : Quaternion.Slerp(visualRigTransform.localRotation, slopeRot, Mathf.Clamp01(Time.deltaTime * 8f));
            }
        }
    }

    private bool TrySampleGroundY(Vector3 pos, out float groundY)
    {
        return TrySampleGround(pos, out groundY, out _);
    }

    private bool TrySampleGround(Vector3 pos, out float groundY, out Vector3 groundNormal)
    {
        groundY = pos.y;
        groundNormal = Vector3.up;
        Vector3 origin = new Vector3(pos.x, pos.y + 3.2f, pos.z);
        var hits = Physics.RaycastAll(origin, Vector3.down, 8.5f, ~0, QueryTriggerInteraction.Ignore);
        if (hits != null && hits.Length > 0)
        {
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                if (col.transform.root == transform.root) continue;
                if (col.GetComponentInParent<PlayerController>() != null) continue;
                if (col.GetComponentInParent<EldaraLivestockAI>() != null) continue;
                if (col.GetComponentInParent<NpcMover>() != null) continue;
                if (hits[i].normal.y < 0.45f) continue;

                groundY = hits[i].point.y;
                groundNormal = hits[i].normal;
                return true;
            }
        }

        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            Eldara.SmoothMinecraftWorldGenerator.SampleMeshSurface(pos.x, pos.z, out float sy, out Vector3 sn);
            if (sn.y >= 0.45f)
            {
                groundY = sy;
                groundNormal = sn;
                return true;
            }
        }
        return false;
    }

    private void PickWanderTarget()
    {
        for (int attempt = 0; attempt < 10; attempt++)
        {
            Vector2 rnd = Random.insideUnitCircle * wanderRadius;
            Vector3 candidate = new Vector3(homePos.x + rnd.x, transform.position.y, homePos.z + rnd.y);
            if ((candidate - transform.position).sqrMagnitude < 2.2f) continue;
            if (!EldaraLivestockSpawner.IsPositionEligibleForLivestock(candidate.x, candidate.z)) continue;
            if (TrySampleGroundY(candidate, out float y) && y >= -0.05f)
            {
                candidate.y = y;
                targetPos = candidate;
                return;
            }
        }
        targetPos = homePos;
    }

    private void PickFleeTarget()
    {
        Vector3 away = playerTransform != null
            ? (transform.position - playerTransform.position)
            : -transform.forward;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = Random.insideUnitSphere;
        away.y = 0f;
        away.Normalize();

        float jitter = Random.Range(-48f, 48f);
        Vector3 fleeDir = Quaternion.Euler(0f, jitter, 0f) * away;
        targetPos = transform.position + fleeDir * Random.Range(6.5f, 11.5f);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  ANIMASI SENDI PROSEDURAL (KAKI, KEPALA, TELINGA, EKOR, SAYAP)
    // ═══════════════════════════════════════════════════════════════════════
    private void UpdateProceduralAnimation(float dt)
    {
        if (rig == null) return;

        breathPhase += dt * (species == LivestockSpecies.Chicken ? 4.2f : 2.1f);
        float speedNorm = Mathf.Clamp01(currentSpeed / Mathf.Max(0.1f, walkSpeed));

        // 1. Ayunan kaki selaras kecepatan gerak (anti kaki meluncur)
        if (currentSpeed > 0.04f)
        {
            float strideFreq = species == LivestockSpecies.Chicken ? 9.5f : (species == LivestockSpecies.Pig ? 6.8f : (species == LivestockSpecies.Camel ? 3.8f : 5.2f));
            gaitPhase += dt * currentSpeed * strideFreq;
        }

        float legSwingDeg = species == LivestockSpecies.Chicken ? 34f : (species == LivestockSpecies.Camel ? 22f : (species == LivestockSpecies.Cow ? 26f : 30f));
        float swing = Mathf.Sin(gaitPhase) * legSwingDeg * Mathf.Clamp(speedNorm, 0f, 1.45f);

        if (species == LivestockSpecies.Chicken)
        {
            if (rig.legFL != null) rig.legFL.localRotation = Quaternion.Euler( swing, 0f, 0f);
            if (rig.legFR != null) rig.legFR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
        }
        else
        {
            // Langkah diagonal alami mamalia berkaki 4 (Depan-Kiri + Belakang-Kanan bersamaan)
            if (rig.legFL != null) rig.legFL.localRotation = Quaternion.Euler( swing, 0f, 0f);
            if (rig.legBR != null) rig.legBR.localRotation = Quaternion.Euler( swing, 0f, 0f);
            if (rig.legFR != null) rig.legFR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (rig.legBL != null) rig.legBL.localRotation = Quaternion.Euler(-swing, 0f, 0f);
        }

        // 2. Pernapasan halus + gerak naik-turun tubuh saat melangkah / senang diberi makan
        if (rig.bodyPivot != null)
        {
            float breath = Mathf.Sin(breathPhase) * 0.016f;
            float bob = Mathf.Abs(Mathf.Sin(gaitPhase)) * (species == LivestockSpecies.Chicken ? 0.025f : 0.032f) * Mathf.Min(1.2f, speedNorm);
            float hop = eatBounceTimer > 0f ? Mathf.Sin((eatBounceTimer / 0.45f) * Mathf.PI) * 0.14f : 0f;
            float baseBodyY = species switch
            {
                LivestockSpecies.Cow     => 0.94f,
                LivestockSpecies.Sheep   => 0.68f,
                LivestockSpecies.Pig     => 0.52f,
                LivestockSpecies.Camel   => 1.38f,
                _                        => 0.35f
            };
            rig.bodyPivot.localPosition = new Vector3(0f, baseBodyY + bob + hop, 0f);
            rig.bodyPivot.localScale = new Vector3(1f + breath, 1f + breath * 0.6f, 1f);
            float bodyRoll = Mathf.Sin(gaitPhase) * 2.2f * Mathf.Min(1f, speedNorm);
            rig.bodyPivot.localRotation = Quaternion.Euler(0f, 0f, bodyRoll);
        }

        // 3. Kepala (menunduk merumput/mematuk, menoleh alami, atau menatap pemain pembawa makanan)
        if (rig.headPivot != null)
        {
            float desiredPitch = 0f;
            float desiredYaw = 0f;

            if (state == AIState.Grazing)
            {
                if (species == LivestockSpecies.Chicken)
                {
                    float peck = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 8.5f)), 3f);
                    desiredPitch = Mathf.Lerp(18f, 62f, peck);
                }
                else
                {
                    float munch = Mathf.Sin(Time.time * 6.5f) * 6f;
                    desiredPitch = (species == LivestockSpecies.Camel ? 48f : (species == LivestockSpecies.Cow ? 42f : 38f)) + munch;
                }
            }
            else if (state == AIState.FollowingFood && playerTransform != null)
            {
                Vector3 localPlayer = transform.InverseTransformPoint(playerTransform.position + Vector3.up * 1.1f);
                desiredYaw = Mathf.Clamp(Mathf.Atan2(localPlayer.x, Mathf.Max(0.2f, localPlayer.z)) * Mathf.Rad2Deg, -38f, 38f);
                desiredPitch = -10f;
            }
            else if (state == AIState.Idle)
            {
                if (Random.value < dt * 0.45f)
                    targetHeadYaw = Random.Range(-28f, 28f);
                desiredYaw = targetHeadYaw;
                desiredPitch = Mathf.Sin(breathPhase * 0.6f) * 3f;
            }
            else if (species == LivestockSpecies.Chicken && currentSpeed > 0.1f)
            {
                // Ayam menganggukkan kepala ke depan-belakang saat berjalan!
                desiredPitch = Mathf.Sin(gaitPhase * 2f) * 14f;
            }

            headPitch = Mathf.Lerp(headPitch, desiredPitch, dt * 6.5f);
            headYaw   = Mathf.Lerp(headYaw, desiredYaw, dt * 5.0f);
            rig.headPivot.localRotation = Quaternion.Euler(headPitch, headYaw, 0f);
        }

        // 4. Kedutan telinga berkala (Sapi, Domba, Babi)
        if (rig.earL != null && rig.earR != null)
        {
            earFlickTimer -= dt;
            if (earFlickTimer <= 0f)
            {
                earFlickTimer = Random.Range(2.4f, 6.5f);
                earFlickPhase = 1f;
            }
            if (earFlickPhase > 0f) earFlickPhase = Mathf.Max(0f, earFlickPhase - dt * 5.0f);
            float flick = Mathf.Sin(earFlickPhase * Mathf.PI * 2f) * 18f;
            rig.earL.localRotation = Quaternion.Euler(0f, 0f,  flick);
            rig.earR.localRotation = Quaternion.Euler(0f, 0f, -flick * 0.8f);
        }

        // 5. Ekor mengibas (Sapi), menggoyang keriting (Babi), atau kipas ekor (Ayam)
        if (rig.tailPivot != null)
        {
            float swishSpeed = state == AIState.Fleeing ? 12f : (species == LivestockSpecies.Pig ? 6.5f : 2.6f);
            float swishAmp   = species == LivestockSpecies.Cow ? 20f : (species == LivestockSpecies.Pig ? 16f : 9f);
            float swish = Mathf.Sin(Time.time * swishSpeed + breathPhase) * swishAmp;
            rig.tailPivot.localRotation = Quaternion.Euler(0f, swish, swish * 0.35f);
        }

        // 6. Sayap Ayam mengepak seru saat panik / berlari cepat / bertelur
        if (species == LivestockSpecies.Chicken && rig.wingL != null && rig.wingR != null)
        {
            float targetFlap = (state == AIState.Fleeing || eatBounceTimer > 0f) ? 1f : (currentSpeed > 0.2f ? 0.12f : 0f);
            wingFlapAmount = Mathf.MoveTowards(wingFlapAmount, targetFlap, dt * 6f);
            float flapDeg = Mathf.Sin(Time.time * 24f) * 52f * wingFlapAmount + 28f * wingFlapAmount;
            rig.wingL.localRotation = Quaternion.Euler(0f, 0f, -flapDeg);
            rig.wingR.localRotation = Quaternion.Euler(0f, 0f,  flapDeg);
        }
    }
}

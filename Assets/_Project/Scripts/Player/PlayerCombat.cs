using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

/// <summary>
/// Sistem Pertarungan Ganda Pemain (Melee + Memanah / Archery) Legenda Desa Eldara:
/// - Memegang Busur (bow_hunter): Tahan Klik Kanan atau Klik Kiri untuk menarik tali busur
///   (zoom FOV halus, busur terangkat, indikator tarikan di crosshair) lalu lepaskan untuk menembak anak panah 3D!
/// - Memegang Pedang / Kapak / Beliung / Tangan Kosong: Klik Kiri melakukan serangan jarak dekat
///   dengan damage skala alat, serangan kritis saat melompat/jatuh, knockback, partikel percikan, dan hitmarker.
/// - Mendukung semua musuh berbasis IDamageable (GoblinAI, Health, dll.).
/// </summary>
public class PlayerCombat : MonoBehaviour
{
    public static PlayerCombat Instance { get; private set; }

    [SerializeField] float damage = 20f, reach = 2.6f, radius = 1.45f, cooldown = 0.44f;
    [SerializeField] LayerMask enemyMask = ~0;
    [SerializeField] Animator anim;

    public bool IsDrawingBow { get; private set; }
    public float BowCharge01 { get; private set; }

    private const float FullBowDrawTime = 0.85f;

    private PlayerController player;
    private CharacterController cc;
    private KiWiraIdle kiIdle;
    private float nextAttackTime;
    private float bowDrawElapsed;
    private float lastNoArrowToastTime = -10f;

    private int EffectiveEnemyMask => enemyMask.value == 0 ? ~0 : enemyMask.value;

    private void Awake()
    {
        Instance = this;
        player = GetComponent<PlayerController>();
        cc = GetComponent<CharacterController>();
        kiIdle = GetComponent<KiWiraIdle>();
        if (reach < 2.2f) reach = 2.5f;
        if (radius < 1.35f) radius = 1.45f;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (CameraRig.Instance != null) CameraRig.Instance.SetAimZoomOffset(0f);
    }

    private void Update()
    {
        bool blocked =
            Time.timeScale <= 0.001f ||
            BuildMode.Active ||
            (player != null && player.inputLocked) ||
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) ||
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            EldaraWorldMapUI.IsFullMapOpen;

        if (blocked)
        {
            CancelBowDraw();
            return;
        }

        var ms = Mouse.current;
        if (ms == null || Cursor.lockState != CursorLockMode.Locked)
        {
            CancelBowDraw();
            return;
        }

        string heldId = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;

        // ── MODE 1: MEMANAH (ARCHERY) SAAT MEMEGANG BUSUR / CROSSBOW ──
        if (EldaraMinecraftCatalog.IsRangedBow(heldId))
        {
            HandleBowArchery(ms);
            return;
        }

        if (IsDrawingBow) CancelBowDraw();

        // ── MODE 2: SERANGAN JARAK DEKAT (MELEE) ──
        if (!EldaraInputBindings.WasPressedThisFrame(ControlAction.AttackDestroy) || Time.time < nextAttackTime) return;

        // Jika pemain sedang membidik pohon/batu/semak/tanaman matang dan tidak ada musuh di depan mata,
        // biarkan HarvestableWorldSystem menangani tebang/tambang tanpa bunyi sabetan pedang ganda.
        bool enemyInFront = HasEnemyInMeleeRange();
        if (!enemyInFront && HarvestableWorldSystem.Instance != null && HarvestableWorldSystem.Instance.HasTarget)
            return;

        PerformMeleeAttack(heldId);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  MEMANAH (TAHAN KLIK KANAN / KIRI -> TARIK BUSUR -> LEPAS TEMBAK!)
    // ─────────────────────────────────────────────────────────────────────────
    private void HandleBowArchery(Mouse ms)
    {
        bool holdingFire = EldaraInputBindings.IsPressed(ControlAction.UsePlaceItem) || EldaraInputBindings.IsPressed(ControlAction.AttackDestroy);
        bool pressedFire = EldaraInputBindings.WasPressedThisFrame(ControlAction.UsePlaceItem) || EldaraInputBindings.WasPressedThisFrame(ControlAction.AttackDestroy);

        if (pressedFire && !IsDrawingBow)
        {
            if (Inventory.Instance == null || !Inventory.Instance.Has("arrow", 1))
            {
                if (Time.unscaledTime - lastNoArrowToastTime > 2.0f)
                {
                    lastNoArrowToastTime = Time.unscaledTime;
                    InventoryUI.ShowToast("<color=#FFAE52>Anak panah habis!</color> Tekan <b>[C]</b> untuk membuat Anak Panah (1 Kayu + 1 Batu = 8x).");
                }
                return;
            }

            IsDrawingBow = true;
            bowDrawElapsed = 0f;
            BowCharge01 = 0f;
            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.BowDraw, 0.55f);
        }

        if (IsDrawingBow)
        {
            if (holdingFire)
            {
                bowDrawElapsed += Time.deltaTime;
                BowCharge01 = Mathf.Clamp01(bowDrawElapsed / FullBowDrawTime);

                // Zoom FOV halus + hadapkan karakter ke arah bidikan kamera di 3rd-person
                if (CameraRig.Instance != null)
                {
                    CameraRig.Instance.SetAimZoomOffset(-9.5f * BowCharge01);
                    if (!CameraRig.Instance.IsFirstPerson)
                    {
                        Quaternion aimRot = Quaternion.Euler(0f, CameraRig.Instance.AimYaw, 0f);
                        transform.rotation = Quaternion.Slerp(transform.rotation, aimRot, Time.deltaTime * 16f);
                    }
                }
                if (kiIdle != null) kiIdle.SetBowDraw(BowCharge01);
            }
            else
            {
                // Lepas tombol -> tembakkan anak panah jika tarikan cukup!
                float finalCharge = BowCharge01;
                CancelBowDraw();

                if (finalCharge >= 0.14f)
                {
                    FireArrow(finalCharge);
                }
            }
        }
    }

    private void FireArrow(float charge01)
    {
        if (Inventory.Instance == null || !Inventory.Instance.Remove("arrow", 1)) return;

        Camera cam = Camera.main;
        Vector3 spawnPos;
        Vector3 shootDir;

        if (cam != null)
        {
            Ray aimRay = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 targetPoint = aimRay.origin + aimRay.direction * 90f;

            // Cari titik bidik crosshair yang sebenarnya (kompensasi paralaks 3rd-person agar akurat tepat di tengah bidikan!)
            var hits = Physics.RaycastAll(aimRay, 90f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == null) continue;
                if (hits[i].transform.root == transform.root) continue;
                if (hits[i].distance < 1.2f) continue;
                targetPoint = hits[i].point;
                break;
            }

            if (CameraRig.Instance != null && CameraRig.Instance.IsFirstPerson)
                spawnPos = cam.transform.position + cam.transform.forward * 0.65f + cam.transform.right * 0.12f - cam.transform.up * 0.08f;
            else
                spawnPos = transform.position + Vector3.up * 1.48f + transform.forward * 0.55f + transform.right * 0.22f;

            shootDir = (targetPoint - spawnPos).normalized;
        }
        else
        {
            spawnPos = transform.position + Vector3.up * 1.48f + transform.forward * 0.6f;
            shootDir = transform.forward;
        }

        bool isCrit = charge01 >= 0.90f;
        float speed = Mathf.Lerp(17f, 46f, charge01);
        float arrowDmg = isCrit ? 52f : Mathf.Lerp(14f, 42f, charge01);

        EldaraArrowProjectile.Spawn(spawnPos, shootDir, speed, arrowDmg, isCrit, transform.root);
        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.BowShoot, 0.78f);

        string activeBow = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : "bow_hunter";
        if (!EldaraMinecraftCatalog.IsRangedBow(activeBow)) activeBow = "bow_hunter";
        Inventory.Instance.DamageDurability(activeBow, 0.012f);
        if (PlayerHunger.Instance != null) PlayerHunger.Instance.Consume(0.45f);
        if (anim != null) anim.SetTrigger("Attack");
    }

    private void CancelBowDraw()
    {
        IsDrawingBow = false;
        bowDrawElapsed = 0f;
        BowCharge01 = 0f;
        if (CameraRig.Instance != null) CameraRig.Instance.SetAimZoomOffset(0f);
        if (kiIdle != null) kiIdle.SetBowDraw(0f);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  SERANGAN JARAK DEKAT (MELEE)
    // ─────────────────────────────────────────────────────────────────────────
    private bool HasEnemyInMeleeRange()
    {
        Vector3 center = GetMeleeOrigin();
        var cols = Physics.OverlapSphere(center, radius, EffectiveEnemyMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < cols.Length; i++)
        {
            var dmg = cols[i].GetComponentInParent<IDamageable>();
            if (dmg == null) continue;
            var comp = dmg as Component;
            if (comp != null && (comp.transform.root == transform.root || comp.GetComponentInParent<NpcMover>() != null)) continue;
            return true;
        }
        return false;
    }

    private Vector3 GetMeleeOrigin()
    {
        Vector3 fwd = transform.forward;
        if (CameraRig.Instance != null)
            fwd = Quaternion.Euler(0f, CameraRig.Instance.AimYaw, 0f) * Vector3.forward;
        return transform.position + Vector3.up * 1.1f + fwd * (reach * 0.55f);
    }

    private void PerformMeleeAttack(string heldId)
    {
        nextAttackTime = Time.time + cooldown;
        if (anim) anim.SetTrigger("Attack");

        PlayerActionStyle swingStyle =
            EldaraMinecraftCatalog.IsSword(heldId) || EldaraMinecraftCatalog.IsSpear(heldId) ? PlayerActionStyle.SwordSlash :
            EldaraMinecraftCatalog.IsAxe(heldId) || EldaraMinecraftCatalog.IsMace(heldId)   ? PlayerActionStyle.ChopWood :
            EldaraMinecraftCatalog.IsPickaxe(heldId) || EldaraMinecraftCatalog.IsShovel(heldId) ? PlayerActionStyle.MineRock :
            EldaraMinecraftCatalog.IsHoe(heldId) ? PlayerActionStyle.TillFarm :
            PlayerActionStyle.Punch;

        if (kiIdle != null) kiIdle.TriggerActionSwing(swingStyle);
        var heldVis = GetComponent<PlayerHeldToolVisual>();
        if (heldVis != null) heldVis.TriggerSwing(swingStyle);

        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.SwordSwing, 0.58f);
        if (PlayerHunger.Instance != null) PlayerHunger.Instance.Consume(0.35f);

        // Hitung damage berdasarkan senjata / alat yang dipegang di Hotbar
        float baseDmg = EldaraMinecraftCatalog.GetMeleeDamage(heldId, Mathf.Max(8f, damage * 0.45f));

        // Serangan Kritis saat jatuh dari lompatan (Mace memberikan bonus jatuh lebih besar!)
        bool isJumpCrit = cc != null && !cc.isGrounded && cc.velocity.y < -0.5f;
        float critMult = EldaraMinecraftCatalog.IsMace(heldId) ? 2.15f : 1.45f;
        float finalDmg = (isJumpCrit ? baseDmg * critMult : baseDmg) * EldaraMagicBuffSystem.GetAttackDamageMultiplier();

        Vector3 center = GetMeleeOrigin();
        Vector3 knockDir = CameraRig.Instance != null
            ? (Quaternion.Euler(0f, CameraRig.Instance.AimYaw, 0f) * Vector3.forward)
            : transform.forward;

        var hitSet = new HashSet<IDamageable>();
        bool landedHit = false;

        // 1. Jangkauan serang crosshair 7.5 meter (~6-8 blok Minecraft!) agar nyaman menyerang Kraken & mob besar tanpa harus menempel!
        Camera aimCam = Camera.main;
        if (aimCam != null)
        {
            Ray aimRay = aimCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            var rayHits = Physics.SphereCastAll(aimRay, 0.75f, 7.5f, EffectiveEnemyMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < rayHits.Length; i++)
            {
                var c = rayHits[i].collider;
                if (c == null) continue;
                var target = c.GetComponentInParent<IDamageable>();
                if (target == null) continue;
                var comp = target as Component;
                if (comp != null && (comp.transform.root == transform.root || comp.GetComponentInParent<NpcMover>() != null)) continue;

                if (hitSet.Add(target))
                {
                    landedHit = true;
                    target.TakeDamage(finalDmg);
                    EldaraGameplayFx.SpawnBurst(rayHits[i].point,
                        isJumpCrit ? new Color(1f, 0.86f, 0.25f) : new Color(1f, 0.92f, 0.72f),
                        new Color(0.95f, 0.32f, 0.22f), isJumpCrit ? 16 : 10, 3.8f, 0.08f, 0.9f);
                }
            }
        }

        // 2. Sapuan jarak dekat (OverlapSphere) untuk mob di dekat tubuh pemain
        foreach (var c in Physics.OverlapSphere(center, Mathf.Max(radius, 2.8f), EffectiveEnemyMask, QueryTriggerInteraction.Ignore))
        {
            var target = c.GetComponentInParent<IDamageable>();
            if (target == null) continue;
            var comp = target as Component;
            if (comp != null && (comp.transform.root == transform.root || comp.GetComponentInParent<NpcMover>() != null)) continue;

            if (hitSet.Add(target))
            {
                landedHit = true;
                target.TakeDamage(finalDmg);

                if (comp != null)
                {
                    var rb = comp.GetComponent<Rigidbody>();
                    if (rb != null && !rb.isKinematic)
                        rb.AddForce((knockDir + Vector3.up * 0.25f) * 4.5f, ForceMode.Impulse);
                    else
                    {
                        var agent = comp.GetComponent<NavMeshAgent>();
                        if (agent != null && agent.isOnNavMesh)
                            agent.Move(knockDir * 0.45f);
                    }

                    Vector3 fxPt = c.ClosestPoint(center);
                    EldaraGameplayFx.SpawnBurst(fxPt,
                        isJumpCrit ? new Color(1f, 0.86f, 0.25f) : new Color(1f, 0.92f, 0.72f),
                        new Color(0.95f, 0.32f, 0.22f), isJumpCrit ? 16 : 10, 3.8f, 0.08f, 0.9f);
                }
            }
        }

        if (landedHit)
        {
            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.HitConfirm, isJumpCrit ? 0.82f : 0.65f);
            EldaraGameplayHUD.FlashHitmarker(isJumpCrit);

            if (Inventory.Instance != null && !string.IsNullOrEmpty(heldId))
            {
                var def = ItemDatabase.Get(heldId);
                if (def != null && def.hasDurability)
                    Inventory.Instance.DamageDurability(heldId, 0.015f);
            }
        }
    }
}

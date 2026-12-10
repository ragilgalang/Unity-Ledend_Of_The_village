using UnityEngine;

/// <summary>
/// Interaksi Pemain [E], Bertelur, Damage (`IDamageable`), & Sistem Drop Loot Hewan Ternak:
/// - Memberi makan makanan favorit (Gandum / Apel / Benih Gandum) untuk memulihkan HP & mempercepat telur/wol.
/// - Memerah Susu Sapi (`milk_bucket`), mencukur Wol Domba (`wool`), mengelus ternak, & Ayam bertelur (`egg`).
/// - Saat diserang: efek kilat merah bersih (`SetPropertyBlock(null)`), panik kabur, lalu menjatuhkan daging/kulit/wol/bulu.
/// </summary>
public partial class EldaraLivestockAI
{
    // ═══════════════════════════════════════════════════════════════════════
    //  INTERAKSI [E] — MEMERAH SUSU, MENCUKUR WOL, MEMBERI MAKAN & MENGELUS
    // ═══════════════════════════════════════════════════════════════════════
    public override void Interact(PlayerController player)
    {
        if (state == AIState.Dying) return;

        string heldId = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;

        // 1. Memberi makan makanan favorit
        if (IsFavoriteFood(heldId) && Inventory.Instance != null && Inventory.Instance.Remove(heldId, 1))
        {
            currentHealth = maxHealth;
            eatBounceTimer = 0.45f;
            if (species == LivestockSpecies.Chicken) eggTimer = Mathf.Min(eggTimer, 18f);
            if (species == LivestockSpecies.Sheep && isSheared) isSheared = false;

            EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * (rig != null ? rig.colliderHeight * 0.85f : 0.9f),
                new Color(1.00f, 0.38f, 0.56f), new Color(1.00f, 0.84f, 0.34f), 10, 2.2f, 0.08f, 0.4f);
            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlantSeed, 0.6f, 0.18f);
            InventoryUI.ShowToast($"<color=#FF92B2>♥ {displayName} tampak senang!</color> Kesehatan ternak pulih penuh.");
            RefreshPrompt();
            return;
        }

        // 2. Domba: cukur wol langsung dengan [E]
        if (species == LivestockSpecies.Sheep && !isSheared)
        {
            isSheared = true;
            shearRegrowCooldown = 16f;
            eatBounceTimer = 0.35f;

            int qty = Random.Range(1, 4);
            EldaraWorldDrop.Spawn("wool", qty, transform.position + Vector3.up * 0.75f, Random.insideUnitSphere);
            EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.70f,
                new Color(0.96f, 0.94f, 0.88f), new Color(0.84f, 0.82f, 0.78f), 14, 2.6f, 0.09f, 0.8f);
            EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlantSeed, 0.55f, 0.08f);
            InventoryUI.ShowToast($"<color=#F8F2D8>Mencukur {displayName}!</color> +{qty} Wol Domba (tumbuh lagi setelah merumput).");
            RefreshPrompt();
            return;
        }

        // 3. Sapi: perah susu segar (cooldown 45 detik)
        if (species == LivestockSpecies.Cow)
        {
            if (milkCooldown <= 0f && Inventory.Instance != null)
            {
                milkCooldown = 45f;
                eatBounceTimer = 0.30f;
                Inventory.Instance.Add("milk_bucket", 1, showToast: false);
                EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.75f,
                    Color.white, new Color(0.86f, 0.95f, 1.00f), 10, 2.0f, 0.07f, 0.6f);
                EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlantSeed, 0.55f, 0.12f);
                InventoryUI.ShowToast("<color=#EAF6FF>Memerah Sapi!</color> +1 Ember Susu Segar masuk ke tas.");
                RefreshPrompt();
                return;
            }
        }

        // 4. Mengelus ternak
        eatBounceTimer = 0.35f;
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * (rig != null ? rig.colliderHeight * 0.82f : 0.8f),
            new Color(1.00f, 0.60f, 0.72f), new Color(1.00f, 0.92f, 0.55f), 7, 1.7f, 0.07f, 0.3f);
        string soundTxt = species switch
        {
            LivestockSpecies.Cow     => "Mooo~ Sapi Desa mengibas ekornya dengan tenang.",
            LivestockSpecies.Sheep   => isSheared ? "Mbee~ Wol domba sedang tumbuh kembali..." : "Mbee~ Bulu domba terasa hangat dan lembut!",
            LivestockSpecies.Pig     => "Oink! Babi mengendus riang di sekitar kakimu.",
            LivestockSpecies.Camel   => "Hmph~ Unta Gurun menganggukkan lehernya dengan tenang.",
            _                        => "Petok! Ayam mengepakkan sayapnya dengan ceria."
        };
        InventoryUI.ShowToast(soundTxt);
    }

    private void RefreshPrompt()
    {
        string heldId = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;
        if (IsFavoriteFood(heldId))
        {
            prompt = $"Tekan E untuk memberi makan {displayName}";
            return;
        }

        switch (species)
        {
            case LivestockSpecies.Cow:
                prompt = milkCooldown <= 0f
                    ? $"Tekan E untuk memerah Susu {displayName}"
                    : $"Tekan E untuk mengelus {displayName}";
                break;
            case LivestockSpecies.Sheep:
                prompt = !isSheared
                    ? $"Tekan E untuk mencukur Wol {displayName}"
                    : $"Tekan E untuk mengelus {displayName}";
                break;
            case LivestockSpecies.Pig:
                prompt = $"Tekan E untuk mengelus {displayName}";
                break;
            case LivestockSpecies.Chicken:
                prompt = $"Tekan E untuk mengelus {displayName}";
                break;
            case LivestockSpecies.Camel:
                prompt = $"Tekan E untuk mengelus {displayName}";
                break;
        }
    }

    private bool IsFavoriteFood(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return false;
        return species switch
        {
            LivestockSpecies.Cow     => itemId == "wheat",
            LivestockSpecies.Sheep   => itemId == "wheat",
            LivestockSpecies.Pig     => itemId == "apple" || itemId == "wheat",
            LivestockSpecies.Chicken => itemId == "wheat_seeds",
            LivestockSpecies.Camel   => itemId == "wheat" || itemId == "apple" || itemId == "date_fruit",
            _                        => false
        };
    }

    private bool IsPlayerHoldingFavoriteFood(out float dist)
    {
        dist = 999f;
        if (playerTransform == null) return false;
        string heldId = HotbarHUD.Instance != null ? HotbarHUD.Instance.SelectedItemId : null;
        if (!IsFavoriteFood(heldId)) return false;
        dist = Vector3.Distance(transform.position, playerTransform.position);
        return true;
    }

    private void LayEgg()
    {
        eatBounceTimer = 0.40f;
        EldaraWorldDrop.Spawn("egg", 1, transform.position + Vector3.up * 0.35f - transform.forward * 0.25f, -transform.forward, 0.85f);
        EldaraGameplayFx.PlaySfx(EldaraGameplayFx.SfxType.PlantSeed, 0.38f, 0.25f);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  DAMAGE, PANIK BERLARI & DROP ITEM ALA MINECRAFT
    // ═══════════════════════════════════════════════════════════════════════
    public void TakeDamage(float amount)
    {
        if (state == AIState.Dying || amount <= 0f) return;

        currentHealth -= amount;
        hitFlashTimer = 0.20f;
        ApplyFlashTint(new Color(1.0f, 0.40f, 0.36f, 1f));

        if (currentHealth <= 0f)
        {
            BeginDeath();
            return;
        }

        // Panik berlari menjauh dari pemain seperti hewan pasif Minecraft!
        state = AIState.Fleeing;
        fleeTimer = 4.4f;
        stateTimer = 0.9f;
        PickFleeTarget();
    }

    private void BeginDeath()
    {
        state = AIState.Dying;
        deathTimer = 0f;
        currentSpeed = 0f;
        if (bodyCollider != null) bodyCollider.enabled = false;

        // Berikan XP ala Minecraft saat berhasil mengalahkan mob!
        float killXp = species switch
        {
            LivestockSpecies.Cow     => 10f,
            LivestockSpecies.Camel   => 14f,
            LivestockSpecies.Sheep   => 8f,
            LivestockSpecies.Pig     => 8f,
            _                        => 6f
        };
        HotbarHUD.AddExperience(killXp);
        EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.65f,
            new Color(0.45f, 1.00f, 0.38f), new Color(0.96f, 0.96f, 0.45f), 8, 2.0f, 0.07f, 0.5f);

        bool allowLoot = EldaraWorldStore.ActiveWorld == null || EldaraWorldStore.ActiveWorld.mobLoot;
        if (allowLoot)
        {
            Vector3 dropPos = transform.position + Vector3.up * 0.55f;
            switch (species)
            {
                case LivestockSpecies.Cow:
                    EldaraWorldDrop.Spawn("raw_beef", Random.Range(1, 4), dropPos, Random.insideUnitSphere);
                    int leatherQty = Random.Range(0, 3);
                    if (leatherQty > 0)
                        EldaraWorldDrop.Spawn("leather", leatherQty, dropPos, Random.insideUnitSphere);
                    break;
                case LivestockSpecies.Sheep:
                    EldaraWorldDrop.Spawn("raw_mutton", Random.Range(1, 3), dropPos, Random.insideUnitSphere);
                    if (!isSheared)
                        EldaraWorldDrop.Spawn("wool", 1, dropPos, Random.insideUnitSphere);
                    break;
                case LivestockSpecies.Pig:
                    EldaraWorldDrop.Spawn("raw_porkchop", Random.Range(1, 4), dropPos, Random.insideUnitSphere);
                    break;
                case LivestockSpecies.Chicken:
                    EldaraWorldDrop.Spawn("raw_chicken", 1, dropPos, Random.insideUnitSphere);
                    EldaraWorldDrop.Spawn("feather", Random.Range(1, 3), dropPos, Random.insideUnitSphere);
                    break;
                case LivestockSpecies.Camel:
                    EldaraWorldDrop.Spawn("raw_camel_meat", Random.Range(2, 5), dropPos, Random.insideUnitSphere);
                    EldaraWorldDrop.Spawn("leather", Random.Range(1, 4), dropPos, Random.insideUnitSphere);
                    break;
            }
        }
    }

    private void UpdateDying(float dt)
    {
        deathTimer += dt;
        float t = Mathf.Clamp01(deathTimer / 0.42f);
        if (rig != null && rig.bodyPivot != null)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.Euler(0f, transform.eulerAngles.y, 82f), dt * 11f);
        }
        if (t >= 1f)
        {
            EldaraGameplayFx.SpawnBurst(transform.position + Vector3.up * 0.45f,
                new Color(0.95f, 0.95f, 0.95f), new Color(0.75f, 0.78f, 0.82f), 14, 2.4f, 0.11f, 0.35f);
            Destroy(gameObject);
        }
    }

    private void UpdateHitFlash(float dt)
    {
        if (hitFlashTimer <= 0f) return;
        hitFlashTimer -= dt;
        if (hitFlashTimer <= 0f)
            ClearFlashTint();
    }

    private void ClearFlashTint()
    {
        if (rig == null || rig.renderers == null) return;
        for (int i = 0; i < rig.renderers.Length; i++)
        {
            if (rig.renderers[i] != null)
                rig.renderers[i].SetPropertyBlock(null);
        }
    }

    private void ApplyFlashTint(Color tint)
    {
        if (rig == null || rig.renderers == null || flashMpb == null) return;
        for (int i = 0; i < rig.renderers.Length; i++)
        {
            var r = rig.renderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(flashMpb);
            flashMpb.SetColor(PropBaseColor, tint);
            r.SetPropertyBlock(flashMpb);
        }
    }
}

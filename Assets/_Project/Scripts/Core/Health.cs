using System;
using UnityEngine;

public class Health : MonoBehaviour, IDamageable
{
    public float max = 100f;
    public float maxHealth { get => max; set => max = value; }
    public float Current { get; private set; }
    public bool IsDead => Current <= 0f;

    public event Action<float, float> OnChanged; // current, max
    public event Action<Health> OnDied;

    void Awake() => Current = max;

    public void Damage(float amount)
    {
        if (IsDead || amount <= 0f) return;
        bool isPlayer = GetComponent<PlayerController>() != null;
        if (isPlayer && (EldaraWorldStore.IsCreativeMode || EldaraProtectionSystem.IsPlayerInvulnerable)) return;

        if (isPlayer)
            amount *= EldaraMagicBuffSystem.GetIncomingDamageMultiplier();

        Current = Mathf.Max(0f, Current - amount);
        if (isPlayer)
            EldaraPlayerDamageAudio.PlayDamageSfx(Current / Mathf.Max(1f, max));

        OnChanged?.Invoke(Current, max);
        if (IsDead) OnDied?.Invoke(this);
    }

    public void TakeDamage(float amount) => Damage(amount);

    public void Heal(float amount)
    {
        if (IsDead) return;
        Current = Mathf.Min(max, Current + amount);
        OnChanged?.Invoke(Current, max);
    }

    public void SetCurrent(float value)
    {
        Current = Mathf.Clamp(value, 0f, max);
        OnChanged?.Invoke(Current, max);
    }

    public void ForceKill()
    {
        if (IsDead) return;
        Current = 0f;
        OnChanged?.Invoke(0f, max);
        OnDied?.Invoke(this);
    }
}


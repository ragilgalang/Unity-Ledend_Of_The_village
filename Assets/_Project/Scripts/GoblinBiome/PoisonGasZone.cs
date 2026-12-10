using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Zona gas beracun/rawa busuk di Goblin Biome.
/// Memberikan kerusakan per detik (DoT) kepada entitas IDamageable di dalamnya.
/// </summary>
[RequireComponent(typeof(Collider))]
public class PoisonGasZone : MonoBehaviour
{
    public float damagePerSecond = 4f;
    public float tickInterval = 0.5f;
    public bool affectGoblins = false;      // goblin kebal secara default

    readonly HashSet<IDamageable> inside = new HashSet<IDamageable>();
    float timer;

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void OnTriggerEnter(Collider other)
    {
        var d = other.GetComponentInParent<IDamageable>();
        if (d == null) return;
        if (!affectGoblins && (other.GetComponentInParent<GoblinAI>() != null || other.GetComponentInParent<GoblinWildAI>() != null)) return;
        inside.Add(d);
    }

    void OnTriggerExit(Collider other)
    {
        var d = other.GetComponentInParent<IDamageable>();
        if (d != null) inside.Remove(d);
    }

    void Update()
    {
        if (inside.Count == 0) return;
        timer += Time.deltaTime;
        if (timer < tickInterval) return;
        timer = 0;

        float dmg = damagePerSecond * tickInterval;
        // Salin list agar aman jika objek mati/hancur saat iterasi
        foreach (var d in new List<IDamageable>(inside))
        {
            if (d is UnityEngine.Object uObj && uObj == null)
            {
                inside.Remove(d);
                continue;
            }
            if (d is Component comp && EldaraWorldStore.IsPlayerProtectedFromMobs(comp)) continue;
            if (d != null) d.TakeDamage(dmg);
        }
    }
}

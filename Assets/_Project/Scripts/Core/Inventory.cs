using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sistem Penyimpanan Barang / Tas Petualang (Inventory System) Legenda Desa Eldara.
/// - Menyimpan item, jumlah stack, dan metadata.
/// - Kompatibel penuh dengan SaveSystem, Quests, ResourcePickup, dan BuildMode.
/// - Mendukung konsumsi item (pemulihan HP) dan pembuangan item ke dunia permainan.
/// </summary>
public class Inventory : MonoBehaviour
{
    public static Inventory Instance { get; private set; }

    public event Action OnChanged;
    public event Action<string, int> OnItemAdded;
    public event Action<string, int> OnItemUsed;
    public event Action<string, int> OnItemDropped;

    public const int TotalSlots = 24;

    readonly Dictionary<string, int> items = new();
    readonly Dictionary<string, float> durabilities = new();
    readonly string[] slotOrder = new string[TotalSlots];

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    void Start()
    {
        // Permainan baru dimulai dengan tas & hotbar kosong (item didapat dari eksplorasi/panen)
        OnChanged?.Invoke();
    }

    public float GetDurability(string id)
    {
        if (string.IsNullOrEmpty(id)) return 1f;
        if (durabilities.TryGetValue(id, out var v)) return Mathf.Clamp01(v);
        var def = ItemDatabase.Get(id);
        return def != null ? Mathf.Clamp01(def.defaultDurability) : 1f;
    }

    public void DamageDurability(string id, float amount)
    {
        if (string.IsNullOrEmpty(id)) return;
        float next = Mathf.Clamp(GetDurability(id) - amount, 0.08f, 1f);
        durabilities[id] = next;
        OnChanged?.Invoke();
    }

    public int Count(string id) => items.TryGetValue(id, out var n) ? n : 0;
    public bool Has(string id, int n = 1) => Count(id) >= n;

    public void Add(string id, int n = 1) => Add(id, n, true);

    public void Add(string id, int n, bool showToast)
    {
        if (string.IsNullOrEmpty(id) || n <= 0) return;

        items[id] = Count(id) + n;
        SyncSlotOrder();
        OnChanged?.Invoke();
        OnItemAdded?.Invoke(id, n);

        if (showToast)
        {
            var def = ItemDatabase.Get(id);
            string itemName = def != null ? def.name : id;
            InventoryUI.ShowToast($"<color=#FFD700>+{n} {itemName}</color> masuk ke tas.");
        }
    }

    public bool Remove(string id, int n = 1)
    {
        if (!Has(id, n)) return false;
        items[id] -= n;
        if (items[id] <= 0) items.Remove(id);
        SyncSlotOrder();
        OnChanged?.Invoke();
        return true;
    }

    public bool UseItem(string id)
    {
        if (!Has(id, 1)) return false;

        var def = ItemDatabase.Get(id);
        if (def == null || !def.isUsable)
        {
            InventoryUI.ShowToast("Barang ini tidak dapat dikonsumsi.");
            return false;
        }

        var pc = FindFirstObjectByType<PlayerController>();
        Health playerHealth = pc != null ? pc.GetComponent<Health>() : null;
        if (playerHealth == null)
        {
            var pObj = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (pObj != null) playerHealth = pObj.GetComponent<Health>();
        }
        if (playerHealth == null) playerHealth = FindFirstObjectByType<Health>();

        var playerHunger = PlayerHunger.EnsureOnPlayer();

        // Ramuan & Buku Sihir Positif dari Toko Penyihir (selalu bisa dipakai langsung!)
        if (EldaraMagicBuffSystem.TryConsumeMagicItem(id, pc, playerHealth))
        {
            Remove(id, 1);
            return true;
        }

        bool needsHp     = def.healAmount > 0f && playerHealth != null && playerHealth.Current < playerHealth.max - 0.01f;
        bool needsHunger = def.hungerAmount > 0f && playerHunger != null && !playerHunger.IsFull;

        if (!needsHp && !needsHunger)
        {
            string fullMsg = (def.hungerAmount > 0f && def.healAmount > 0f)
                ? "Darah dan perut pemain sudah penuh!"
                : (def.hungerAmount > 0f ? "Perut pemain sudah kenyang!" : "Darah pemain sudah penuh!");
            InventoryUI.ShowToast(fullMsg);
            return false;
        }

        if (def.healAmount > 0f && playerHealth != null) playerHealth.Heal(def.healAmount);
        if (def.hungerAmount > 0f && playerHunger != null) playerHunger.Restore(def.hungerAmount);

        if (pc != null)
        {
            var ki = pc.GetComponent<KiWiraIdle>();
            if (ki != null) ki.TriggerActionSwing(PlayerActionStyle.EatFood);
            var vis = pc.GetComponent<PlayerHeldToolVisual>();
            if (vis != null) vis.TriggerSwing(PlayerActionStyle.EatFood);
        }

        Remove(id, 1);
        OnItemUsed?.Invoke(id, 1);

        if (def.healAmount > 0f && def.hungerAmount > 0f)
            InventoryUI.ShowToast($"<color=#58F287>+{def.healAmount:F0} HP</color> • <color=#FFBE55>+{def.hungerAmount:F0} Kenyang</color> ({def.name})");
        else if (def.hungerAmount > 0f)
            InventoryUI.ShowToast($"<color=#FFBE55>+{def.hungerAmount:F0} Kenyang!</color> Mengonsumsi {def.name}.");
        else
            InventoryUI.ShowToast($"<color=#58F287>+{def.healAmount:F0} HP!</color> Mengonsumsi {def.name}.");

        return true;
    }

    public bool DropItem(string id, int count = 1)
    {
        if (!Has(id, count)) return false;

        var def = ItemDatabase.Get(id);
        string itemName = def != null ? def.name : id;

        Remove(id, count);
        OnItemDropped?.Invoke(id, count);

        // Spawn 3D pickup di depan pemain di dalam game
        var player = FindFirstObjectByType<PlayerController>();
        if (player != null)
        {
            var drop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            drop.name = $"Pickup_Drop_{id}";
            drop.transform.position = player.transform.position + player.transform.forward * 1.4f + Vector3.up * 0.35f;
            drop.transform.localScale = Vector3.one * 0.35f;

            var r = drop.GetComponent<Renderer>();
            if (r != null && def != null)
            {
                r.material.color = def.iconColor;
            }

            var pickup = drop.AddComponent<ResourcePickup>();
            pickup.itemId = id;
            pickup.amount = count;
            pickup.prompt = $"Tekan E untuk mengambil {itemName}";
        }

        InventoryUI.ShowToast($"Membuang {count}x {itemName}.");
        return true;
    }

    public Dictionary<string, int> Snapshot() => new(items);

    public Dictionary<string, float> SnapshotDurabilities() => new(durabilities);

    public void Load(Dictionary<string, int> data, Dictionary<string, float> durData = null)
    {
        items.Clear();
        if (data != null)
        {
            foreach (var kv in data) items[kv.Key] = kv.Value;
        }
        durabilities.Clear();
        if (durData != null)
        {
            foreach (var kv in durData) durabilities[kv.Key] = Mathf.Clamp01(kv.Value);
        }
        Array.Clear(slotOrder, 0, slotOrder.Length);
        SyncSlotOrder();
        OnChanged?.Invoke();
    }

    public string GetSlotItem(int index)
    {
        if (index < 0 || index >= TotalSlots) return null;
        string id = slotOrder[index];
        return (!string.IsNullOrEmpty(id) && Count(id) > 0) ? id : null;
    }

    public void SwapOrMoveSlots(int fromIndex, int toIndex)
    {
        if (fromIndex < 0 || fromIndex >= TotalSlots || toIndex < 0 || toIndex >= TotalSlots) return;
        if (fromIndex == toIndex) return;
        SyncSlotOrder();
        (slotOrder[fromIndex], slotOrder[toIndex]) = (slotOrder[toIndex], slotOrder[fromIndex]);
        OnChanged?.Invoke();
    }

    public void SyncSlotOrder()
    {
        // 1. Bersihkan slot yang item-nya sudah habis atau duplikat
        var seen = new HashSet<string>();
        for (int i = 0; i < TotalSlots; i++)
        {
            string id = slotOrder[i];
            if (string.IsNullOrEmpty(id) || Count(id) <= 0 || !seen.Add(id))
                slotOrder[i] = null;
        }

        // 2. Masukkan item baru ke slot kosong pertama secara terurut rapi
        var missing = new List<string>();
        foreach (var kv in items)
        {
            if (kv.Value > 0 && !seen.Contains(kv.Key))
                missing.Add(kv.Key);
        }
        if (missing.Count > 1)
            missing.Sort(string.CompareOrdinal);

        int mIdx = 0;
        for (int i = 0; i < TotalSlots && mIdx < missing.Count; i++)
        {
            if (string.IsNullOrEmpty(slotOrder[i]))
                slotOrder[i] = missing[mIdx++];
        }
    }
}

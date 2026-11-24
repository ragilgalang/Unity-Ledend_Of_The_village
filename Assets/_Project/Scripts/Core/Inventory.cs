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

    readonly Dictionary<string, int> items = new();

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
        // Berikan perlengkapan petualang pemula jika tas masih kosong
        if (items.Count == 0)
        {
            items["bread"] = 2;
            items["fish"] = 1;
            items["wood"] = 5;
            OnChanged?.Invoke();
        }
    }

    public int Count(string id) => items.TryGetValue(id, out var n) ? n : 0;
    public bool Has(string id, int n = 1) => Count(id) >= n;

    public void Add(string id, int n = 1)
    {
        if (string.IsNullOrEmpty(id) || n <= 0) return;

        items[id] = Count(id) + n;
        OnChanged?.Invoke();
        OnItemAdded?.Invoke(id, n);

        var def = ItemDatabase.Get(id);
        string itemName = def != null ? def.name : id;
        InventoryUI.ShowToast($"<color=#FFD700>+{n} {itemName}</color> masuk ke tas.");
    }

    public bool Remove(string id, int n = 1)
    {
        if (!Has(id, n)) return false;
        items[id] -= n;
        if (items[id] <= 0) items.Remove(id);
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

        var playerHealth = FindFirstObjectByType<Health>();
        if (playerHealth != null)
        {
            if (playerHealth.Current >= playerHealth.max)
            {
                InventoryUI.ShowToast("Darah pemain sudah penuh!");
                return false;
            }

            playerHealth.Heal(def.healAmount);
            Remove(id, 1);
            OnItemUsed?.Invoke(id, 1);
            InventoryUI.ShowToast($"<color=#00FF88>+{def.healAmount:F0} HP!</color> Mengonsumsi {def.name}.");
            return true;
        }

        return false;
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

    public void Load(Dictionary<string, int> data)
    {
        items.Clear();
        if (data != null)
        {
            foreach (var kv in data) items[kv.Key] = kv.Value;
        }
        OnChanged?.Invoke();
    }
}

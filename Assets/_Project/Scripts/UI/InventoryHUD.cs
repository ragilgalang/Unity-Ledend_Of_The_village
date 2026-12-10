using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Mini-HUD Tas Petualang di sudut layar permainan.
/// - Menampilkan jumlah total barang dan panduan tombol [I] untuk membuka Tas.
/// - Dapat diklik langsung menggunakan mouse untuk membuka Tas Petualang.
/// </summary>
public class InventoryHUD : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] TMP_Text text;

    void Start()
    {
        if (Inventory.Instance) Inventory.Instance.OnChanged += Refresh;
        Refresh();
    }

    void Update()
    {
        if (!text) return;
        bool hide =
            EldaraVideoSettings.HideHud ||
            EldaraWorldMapUI.IsFullMapOpen ||
            (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused) ||
            (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
            (EldaraCraftingUI.Instance != null && EldaraCraftingUI.Instance.IsOpen) ||
            (DialogueManager.Instance != null && DialogueManager.Instance.IsActive);
        if (text.enabled == hide) text.enabled = !hide;
    }

    void OnDestroy()
    {
        if (Inventory.Instance) Inventory.Instance.OnChanged -= Refresh;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (InventoryUI.Instance != null)
        {
            InventoryUI.Instance.Toggle();
        }
    }

    void Refresh()
    {
        if (!text || !Inventory.Instance) return;

        var snapshot = Inventory.Instance.Snapshot();
        int totalTypes = snapshot.Count;
        int totalCount = 0;
        foreach (var kv in snapshot) totalCount += kv.Value;

        if (totalTypes == 0)
        {
            text.text = "<b><color=#FFD700>[I] Tas</color></b>\n<size=12><color=#A0A0A0>(Kosong)</color></size>";
        }
        else
        {
            text.text = $"<b><color=#FFD700>[I] Tas</color></b>\n<size=13><color=#00FF88>{totalCount} Item</color> <color=#A0A0A0>({totalTypes} Jenis)</color></size>";
        }
    }
}

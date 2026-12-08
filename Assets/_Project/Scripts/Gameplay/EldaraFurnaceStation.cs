using UnityEngine;

/// <summary>
/// Interaksi 3D Tungku Masak (Furnace) otomatis di Bengkel Pandai Besi Desa Eldara:
/// - Terpasang otomatis pada objek tungku api (Station_Guard_BlacksmithForge / ForgeBase) saat scene dimuat.
/// - Pemain dapat mendekat dan menekan [E] untuk langsung membuka tab Tungku/Furnace
///   guna memasak daging atau melebur bijih emas dan mendapatkan XP ala Minecraft.
/// </summary>
public class EldaraFurnaceStation : Interactable
{
    public static void EnsureOnVillageForge()
    {
        var forge = GameObject.Find("Station_Guard_BlacksmithForge");
        if (forge == null) return;
        Transform baseTr = forge.transform.Find("ForgeBase") ?? forge.transform;
        if (baseTr.GetComponent<EldaraFurnaceStation>() == null)
        {
            var st = baseTr.gameObject.AddComponent<EldaraFurnaceStation>();
            st.prompt = "Tekan E untuk memasak di Tungku (Furnace)";
        }
    }

    public override void Interact(PlayerController player)
    {
        var ui = EldaraCraftingUI.EnsureExists();
        if (ui != null) ui.OpenFurnaceTab();
    }
}

using UnityEngine;

/// <summary>
/// Komponen tangga yang dapat dinaiki & dituruni oleh pemain (baik otomatis saat berjalan maju
/// menghadap tangga, maupun lewat tombol interaksi [E] dari bawah atau dari atas dek menara).
/// </summary>
public class ClimbableLadder : Interactable
{
    [Header("Titik Jalur Tangga (Koordinat Lokal Objek Tangga)")]
    public Vector3 localBottomClimbPos = new Vector3(0f, 0.08f, -0.30f);
    public Vector3 localTopClimbPos    = new Vector3(0f, 3.85f,  0.14f);
    public Vector3 localBottomExitPos  = new Vector3(0f, 0.05f, -0.80f);
    public Vector3 localTopExitPos     = new Vector3(0f, 4.35f,  1.45f);

    [Header("Arah Hadap Saat Memanjat (Lokal)")]
    public Vector3 localClimbFacingDir = Vector3.forward;

    [Header("Pengaturan Kecepatan & Auto-Naik")]
    public float climbSpeed = 3.2f;
    public float sprintClimbSpeed = 4.6f;
    public bool allowWalkAutoMount = true;

    public Vector3 WorldBottomClimbPos => transform.TransformPoint(localBottomClimbPos);
    public Vector3 WorldTopClimbPos    => transform.TransformPoint(localTopClimbPos);
    public Vector3 WorldBottomExitPos  => transform.TransformPoint(localBottomExitPos);
    public Vector3 WorldTopExitPos     => transform.TransformPoint(localTopExitPos);

    public Vector3 WorldClimbFacingDir
    {
        get
        {
            Vector3 d = transform.TransformDirection(localClimbFacingDir);
            d.y = 0f;
            return d.sqrMagnitude > 0.0001f ? d.normalized : transform.forward;
        }
    }

    public float ClimbLength => Mathf.Max(0.5f, Vector3.Distance(WorldBottomClimbPos, WorldTopClimbPos));

    void Reset()
    {
        prompt = "Tekan E untuk naik tangga";
    }

    public bool IsPlayerAtTop(Vector3 playerWorldPos)
    {
        return playerWorldPos.y >= WorldTopExitPos.y - 1.15f;
    }

    public float GetProgressForWorldY(float worldY)
    {
        return Mathf.Clamp01(Mathf.InverseLerp(WorldBottomClimbPos.y, WorldTopClimbPos.y, worldY));
    }

    public Vector3 GetWorldPosAtProgress(float progress)
    {
        return Vector3.Lerp(WorldBottomClimbPos, WorldTopClimbPos, Mathf.Clamp01(progress));
    }

    public string GetPromptForPlayer(PlayerController player)
    {
        if (player == null) return "Tekan E untuk naik tangga";
        if (player.IsClimbingLadder && player.ActiveLadder == this)
            return "W/S Naik-Turun  |  Spasi / E Lepas";
        if (IsPlayerAtTop(player.transform.position))
            return "Tekan E untuk turun tangga";
        return "Tekan E untuk naik tangga";
    }

    public override void Interact(PlayerController player)
    {
        if (player == null) return;
        if (player.IsClimbingLadder && player.ActiveLadder == this)
        {
            player.DismountLadder(jumpOff: false);
        }
        else
        {
            player.MountLadder(this);
        }
    }

    void OnTriggerStay(Collider other)
    {
        if (!allowWalkAutoMount || other == null) return;
        var player = other.GetComponent<PlayerController>();
        if (player == null) player = other.GetComponentInParent<PlayerController>();
        if (player != null)
        {
            player.TryAutoMountLadder(this);
        }
    }
}

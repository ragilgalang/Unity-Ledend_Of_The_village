using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInteractor : MonoBehaviour
{
    [SerializeField] float radius = 2.5f;
    [SerializeField] TMP_Text promptText;

    PlayerController player;
    Interactable focus;

    void Awake() => player = GetComponent<PlayerController>();

    void Update()
    {
        if (player != null && player.inputLocked) { SetFocus(null); return; }

        // Saat sedang memanjat tangga, fokus langsung pada tangga aktif agar petunjuk & tombol [E] lepas bekerja mulus
        if (player != null && player.IsClimbingLadder && player.ActiveLadder != null)
        {
            SetFocus(player.ActiveLadder);
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                player.ActiveLadder.Interact(player);
            return;
        }

        Interactable best = null;
        float bestDist = float.MaxValue;
        Vector3 probeCenter = transform.position + Vector3.up * 0.9f;
        foreach (var c in Physics.OverlapSphere(probeCenter, radius, ~0, QueryTriggerInteraction.Collide))
        {
            var it = c.GetComponentInParent<Interactable>();
            if (!it || !it.isActiveAndEnabled) continue;
            // Gunakan titik terdekat pada collider agar objek tinggi seperti tangga terdeteksi akurat dari bawah & atas
            bool supportsClosest = c is BoxCollider || c is SphereCollider || c is CapsuleCollider || (c is MeshCollider mc && mc.convex);
            Vector3 closest = supportsClosest ? c.ClosestPoint(probeCenter) : c.bounds.ClosestPoint(probeCenter);
            float d = (closest - probeCenter).sqrMagnitude;
            if (d < bestDist) { best = it; bestDist = d; }
        }
        SetFocus(best);

        if (focus && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            focus.Interact(player);
    }

    void SetFocus(Interactable it)
    {
        focus = it;
        if (promptText)
        {
            promptText.gameObject.SetActive(it != null);
            if (it)
            {
                var ladder = it as ClimbableLadder;
                promptText.text = ladder != null ? ladder.GetPromptForPlayer(player) : it.prompt;
            }
        }
    }
}


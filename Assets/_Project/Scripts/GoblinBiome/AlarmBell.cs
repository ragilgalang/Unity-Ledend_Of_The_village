using UnityEngine;

/// <summary>
/// Lonceng alarm menara pengawas Goblin.
/// Dipanggil oleh Goblin Scout (atau interaksi pemain) untuk memicu peringatan ke semua Goblin dalam radius tertentu.
/// </summary>
public class AlarmBell : MonoBehaviour
{
    public float alertRadius = 60f;
    public float cooldown = 15f;
    public LayerMask goblinMask = ~0;
    public AudioSource audioSource;
    public AudioClip bellClip;

    float nextRing;

    public void Ring()
    {
        if (EldaraWorldStore.ShouldIgnorePlayerHostility) return;
        if (Time.time < nextRing) return;
        nextRing = Time.time + cooldown;

        if (audioSource != null && bellClip != null) audioSource.PlayOneShot(bellClip);

        var hits = Physics.OverlapSphere(transform.position, alertRadius, goblinMask, QueryTriggerInteraction.Ignore);
        foreach (var h in hits)
        {
            var goblin = h.GetComponentInParent<GoblinAI>();
            if (goblin != null) goblin.Alert(GetPlayerPosition());
        }
    }

    Vector3 GetPlayerPosition()
    {
        var p = GameObject.FindGameObjectWithTag("Player");
        return p != null ? p.transform.position : transform.position;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, .6f, 0f, .5f);
        Gizmos.DrawWireSphere(transform.position, alertRadius);
    }
}

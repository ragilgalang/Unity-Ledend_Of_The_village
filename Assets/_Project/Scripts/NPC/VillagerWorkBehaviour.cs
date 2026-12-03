using UnityEngine;

namespace Eldara.NPC
{
    /// <summary>
    /// Menjaga villager pekerja (Fisherman, Farmer, Miner, Blacksmith, Gatherer) tetap hidup & alami:
    /// - Mematikan Root Motion agar tidak bergeser dari dermaga/pos kerjanya
    /// - Mengacak sedikit kecepatan & fase awal animasi agar beberapa villager tidak bergerak seragam
    /// - Opsional merapatkan kaki ke permukaan tanah/dermaga saat Start
    /// </summary>
    public class VillagerWorkBehaviour : MonoBehaviour
    {
        [Tooltip("Variasi kecepatan animasi agar gerakan antar villager terasa alami")]
        public float minAnimSpeed = 0.92f;
        public float maxAnimSpeed = 1.08f;

        [Tooltip("Acak posisi fase awal animasi saat scene mulai")]
        public bool randomizeStartPhase = true;

        [Tooltip("Rapatkan posisi Y ke permukaan collider di bawah kaki saat Start")]
        public bool snapToGroundOnStart = false;

        void Start()
        {
            var anim = GetComponentInChildren<Animator>();
            if (anim != null)
            {
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.speed = Random.Range(minAnimSpeed, maxAnimSpeed);

                if (randomizeStartPhase && anim.runtimeAnimatorController != null && anim.layerCount > 0)
                {
                    var stateInfo = anim.GetCurrentAnimatorStateInfo(0);
                    if (stateInfo.fullPathHash != 0)
                    {
                        anim.Play(stateInfo.fullPathHash, 0, Random.value);
                    }
                }
            }

            if (snapToGroundOnStart)
            {
                SnapToGround();
            }
        }

        void SnapToGround()
        {
            Vector3 origin = transform.position + Vector3.up * 2.5f;
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 8.0f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = float.MinValue;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].transform == transform || hits[i].transform.IsChildOf(transform)) continue;
                if (hits[i].collider.CompareTag("NPC") || hits[i].collider.CompareTag("Player")) continue;
                if (hits[i].point.y > bestY)
                {
                    bestY = hits[i].point.y;
                    found = true;
                }
            }

            if (found)
            {
                Vector3 p = transform.position;
                p.y = bestY;
                transform.position = p;
            }
        }
    }
}

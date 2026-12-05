using UnityEngine;

namespace Eldara.NPC
{
    /// <summary>
    /// Menjaga villager pekerja & Pemimpin Desa tetap hidup & alami di posisinya:
    /// - Mematikan Root Motion agar tidak bergeser dari dermaga/sumur/pos kerjanya
    /// - Mengacak sedikit kecepatan & fase awal animasi agar gerakan terasa natural
    /// - Opsional merapatkan kaki ke permukaan tanah saat Start
    /// - Opsional menoleh ramah ke pemain saat pemain mendekat (khusus Pemimpin Desa di sebelah sumur)
    /// - Opsional menjaga tongkat kebesaran tetap tegak sempurna mengikuti gerak napas tangan kanan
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

        [Header("Postur Pemimpin Desa (Opsional)")]
        [Tooltip("Bila aktif, karakter tetap berdiri di tempat namun menoleh ramah saat pemain mendekat")]
        public bool faceNearbyPlayer = false;
        public float greetRadius = 4.8f;
        public float turnSpeed = 3.2f;

        [Tooltip("Tongkat kebesaran tegak yang menyertai tangan kanan saat animasi idle")]
        public Transform ceremonialStaff;
        public Transform staffHandBone;

        private Quaternion defaultRotation;
        private Transform cachedPlayer;
        private Vector3 staffDefaultLocalPos;
        private bool hasStaffDefault;

        void Start()
        {
            defaultRotation = transform.rotation;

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

            if (ceremonialStaff != null)
            {
                staffDefaultLocalPos = ceremonialStaff.localPosition;
                hasStaffDefault = true;
                if (staffHandBone == null)
                    staffHandBone = FindBoneRecursive(transform, "B-hand.R");
            }
        }

        void Update()
        {
            if (!faceNearbyPlayer) return;

            if (cachedPlayer == null)
            {
                var pObj = GameObject.FindWithTag("Player");
                if (pObj != null) cachedPlayer = pObj.transform;
            }

            Quaternion targetRot = defaultRotation;
            if (cachedPlayer != null)
            {
                Vector3 toPlayer = cachedPlayer.position - transform.position;
                toPlayer.y = 0f;
                float sqrDist = toPlayer.sqrMagnitude;
                if (sqrDist > 0.04f && sqrDist <= greetRadius * greetRadius)
                {
                    targetRot = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                }
            }

            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * turnSpeed);
        }

        void LateUpdate()
        {
            if (ceremonialStaff == null || !hasStaffDefault) return;

            // Jaga tongkat kebesaran tetap tegak lurus vertikal menapak tanah & mengikuti napas tangan secara halus
            Vector3 desiredLocal = staffDefaultLocalPos;
            if (staffHandBone != null)
            {
                Vector3 handLocal = transform.InverseTransformPoint(staffHandBone.position);
                desiredLocal.x = Mathf.Lerp(staffDefaultLocalPos.x, handLocal.x + 0.04f, 0.35f);
                desiredLocal.z = Mathf.Lerp(staffDefaultLocalPos.z, handLocal.z + 0.06f, 0.35f);
            }
            desiredLocal.y = 0f;
            ceremonialStaff.localPosition = desiredLocal;
            ceremonialStaff.localRotation = Quaternion.identity;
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

        private static Transform FindBoneRecursive(Transform cur, string boneName)
        {
            if (cur == null) return null;
            if (cur.name == boneName) return cur;
            for (int i = 0; i < cur.childCount; i++)
            {
                Transform f = FindBoneRecursive(cur.GetChild(i), boneName);
                if (f != null) return f;
            }
            return null;
        }
    }
}

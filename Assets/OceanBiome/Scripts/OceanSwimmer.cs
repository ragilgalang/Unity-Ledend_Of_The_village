using UnityEngine;
using Eldara;

/// <summary>
/// Gerak berenang cerdas 3D (anti-tembus tebing/bangunan, anti-geter, &amp; animasi ekor/sirip organik)
/// untuk ikan, penyu, paus, dan ubur-ubur di Bioma Samudra.
/// </summary>
public class OceanSwimmer : MonoBehaviour
{
    public Vector3 center;
    public float radius = 8f;
    public float speed = 2f;
    public float phase;
    public float bob = 0.5f;
    public bool jellyfish;
    public float bodyRadius = 0.75f;
    public Transform tailPivot;
    public Transform finLPivot;
    public Transform finRPivot;

    private readonly EldaraSmartMobSteering.SteeringState steerState = new EldaraSmartMobSteering.SteeringState();
    private float orbitAngle;
    private bool initialized;
    private float swimAnimPhase;

    void Start()
    {
        if (!initialized)
        {
            orbitAngle = phase;
            swimAnimPhase = phase * 3f;
            initialized = true;
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (!initialized)
        {
            orbitAngle = phase;
            swimAnimPhase = phase * 3f;
            initialized = true;
        }

        if (jellyfish)
        {
            float t = Time.time;
            float angle = phase + t * speed / Mathf.Max(radius, 0.1f);
            float y = Mathf.Sin(t * 0.7f + phase * 3f) * bob;
            Vector3 desired = center + new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
            Vector3 toD = desired - transform.position;
            if (toD.sqrMagnitude > 0.04f)
            {
                float seaY = SmoothMinecraftWorldGenerator.OceanSeaLevel;
                EldaraSmartMobSteering.StepAquatic3D(transform, steerState, toD.normalized, Mathf.Abs(speed), dt,
                    Mathf.Max(0.45f, bodyRadius), seaY - 46f, seaY - 1.6f, -265f);
            }
            float pulse = Mathf.Sin(t * 2.4f + phase) * 0.12f;
            transform.localScale = new Vector3(1f - pulse, 1f + pulse, 1f - pulse);
            return;
        }

        // Ikan & Paus: ikuti titik orbit halus sambil menghindari tebing/bangunan/batu secara cerdas 3D (anti-tembus!)
        float absSpd = Mathf.Max(0.4f, Mathf.Abs(speed));
        orbitAngle += (speed / Mathf.Max(radius, 1.5f)) * dt;
        float bobY = Mathf.Sin(Time.time * 0.85f + phase * 3f) * bob;
        Vector3 orbitTarget = center + new Vector3(Mathf.Cos(orbitAngle) * radius, bobY, Mathf.Sin(orbitAngle) * radius);

        Vector3 toTarget = orbitTarget - transform.position;
        Vector3 desiredDir = toTarget.sqrMagnitude > 0.15f
            ? toTarget.normalized
            : new Vector3(-Mathf.Sin(orbitAngle), 0f, Mathf.Cos(orbitAngle)) * Mathf.Sign(speed);

        float seaLevel = SmoothMinecraftWorldGenerator.OceanSeaLevel;
        float minY = seaLevel - 46f;
        float maxY = seaLevel - Mathf.Max(1.8f, bodyRadius * 1.15f);

        Vector3 actualDir = EldaraSmartMobSteering.StepAquatic3D(
            transform, steerState, desiredDir, absSpd, dt,
            Mathf.Max(0.45f, bodyRadius), minY, maxY, -275f);

        if (actualDir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(actualDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(dt * 3.8f));
        }

        // Animasi renang organik pada ekor & sirip dada
        swimAnimPhase += dt * (2.6f + absSpd * 0.85f);
        if (tailPivot != null)
            tailPivot.localRotation = Quaternion.Euler(Mathf.Sin(swimAnimPhase) * 16f, Mathf.Cos(swimAnimPhase * 0.5f) * 8f, 0f);
        if (finLPivot != null)
            finLPivot.localRotation = Quaternion.Euler(0f, -12f + Mathf.Sin(swimAnimPhase * 0.7f) * 10f, -18f + Mathf.Cos(swimAnimPhase * 0.7f) * 14f);
        if (finRPivot != null)
            finRPivot.localRotation = Quaternion.Euler(0f,  12f - Mathf.Sin(swimAnimPhase * 0.7f) * 10f,  18f - Mathf.Cos(swimAnimPhase * 0.7f) * 14f);
    }

    public void Step(float time)
    {
        float angle = phase + time * speed / Mathf.Max(radius, 0.1f);
        float y = Mathf.Sin(time * 0.7f + phase * 3f) * bob;
        transform.position = center + new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
        if (!jellyfish)
        {
            var tangent = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Mathf.Sign(speed);
            if (tangent.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(tangent);
        }
    }
}

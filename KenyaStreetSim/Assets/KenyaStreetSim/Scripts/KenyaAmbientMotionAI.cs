using UnityEngine;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Ultra-lightweight ambient motion for Kenyan lake/ocean boats &amp; ferries (gentle sail + bob)
    /// and passing helicopters (wide orbit + spinning main rotor!). Zero allocations, zero colliders.
    /// </summary>
    public sealed class KenyaAmbientMotionAI : MonoBehaviour
    {
        public enum MotionKind { BoatSail, HelicopterOrbit }
        public MotionKind kind = MotionKind.BoatSail;
        public Vector3 centerPos;
        public float radiusX = 95f;
        public float radiusZ = 55f;
        public float speedRad = 0.08f;
        public float phaseOffset;
        public Transform mainRotor;

        private float angle;

        private void Start()
        {
            angle = phaseOffset;
            if (centerPos.sqrMagnitude < 1f) centerPos = transform.position;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            angle += speedRad * dt;
            float x = centerPos.x + Mathf.Cos(angle) * radiusX;
            float z = centerPos.z + Mathf.Sin(angle) * radiusZ;
            float ax = centerPos.x + Mathf.Cos(angle + 0.04f) * radiusX;
            float az = centerPos.z + Mathf.Sin(angle + 0.04f) * radiusZ;
            Vector3 fwd = new Vector3(ax - x, 0f, az - z);
            if (fwd.sqrMagnitude > 0.0001f) fwd.Normalize(); else fwd = Vector3.forward;

            if (kind == MotionKind.BoatSail)
            {
                float bob = Mathf.Sin(Time.time * 1.4f + phaseOffset) * 0.14f;
                float roll = Mathf.Sin(Time.time * 1.1f + phaseOffset) * 2.2f;
                transform.SetPositionAndRotation(
                    new Vector3(x, centerPos.y + bob, z),
                    Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, 0f, roll));
            }
            else
            {
                float altBob = Mathf.Sin(Time.time * 0.55f + phaseOffset) * 4.5f;
                transform.SetPositionAndRotation(
                    new Vector3(x, centerPos.y + altBob, z),
                    Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(7f, 0f, -14f));
                if (mainRotor != null) mainRotor.Rotate(0f, 1180f * dt, 0f, Space.Self);
            }
        }
    }
}

using UnityEngine;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Lightweight terminal yard shuttle controller for live arriving/departing sister ENA Coach buses
    /// inside each of the 6 flagship ETS2-style mega-terminals (Nairobi, Mombasa, Kisii, Migori, Kisumu, Busia).
    /// Smoothly glides forward along its drive-through lane with spinning wheels, yields to the player's
    /// coach within 19 m, and sleeps with zero CPU cost when the player is &gt; 170 m away.
    /// </summary>
    public sealed class EnaTerminalBusShuttle : MonoBehaviour
    {
        public Vector3[] localWaypoints;
        public float cruiseSpeedMs = 3.8f;
        public float bayPauseSeconds = 12.0f;
        public float phaseOffsetSeconds = 0f;
        public bool oneWayLoop = false;
        public Transform[] wheelVisuals;
        public float wheelRadius = 0.52f;

        private int wpIdx;
        private float pauseTimer;
        private float currentSpeed;
        private bool initialized;
        private bool waitingToRespawn;

        private void Start()
        {
            if (localWaypoints == null || localWaypoints.Length < 2 || transform.parent == null)
            {
                enabled = false;
                return;
            }
            transform.localPosition = localWaypoints[0];
            Vector3 dir = localWaypoints[1] - localWaypoints[0];
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f) transform.localRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            wpIdx = 1;
            pauseTimer = Mathf.Max(0.5f, phaseOffsetSeconds);
            initialized = true;
        }

        private void Update()
        {
            if (!initialized || transform.parent == null) return;

            var bridge = EnaCoachKenyaMapBridge.Instance;
            Transform playerTr = (bridge != null && bridge.bus != null) ? bridge.bus.transform : null;
            if (playerTr != null)
            {
                Vector3 d = playerTr.position - transform.position;
                d.y = 0f;
                float d2 = d.sqrMagnitude;
                if (d2 > 170f * 170f) return; // Zero CPU sleep far from terminal
                if (d2 < 19.0f * 19.0f)
                {
                    currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, 8f * Time.deltaTime);
                    SpinWheels(currentSpeed * Time.deltaTime);
                    return; // Politely yield to player coach inside yard!
                }
            }

            float dt = Time.deltaTime;
            if (pauseTimer > 0f)
            {
                pauseTimer -= dt;
                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, 6f * dt);
                SpinWheels(currentSpeed * dt);
                return;
            }

            if (waitingToRespawn)
            {
                Vector3 spawnWorld = transform.parent.TransformPoint(localWaypoints[0]);
                if (playerTr == null || (playerTr.position - spawnWorld).sqrMagnitude > 24f * 24f)
                {
                    transform.localPosition = localWaypoints[0];
                    Vector3 d0 = localWaypoints[1] - localWaypoints[0];
                    d0.y = 0f;
                    if (d0.sqrMagnitude > 0.01f) transform.localRotation = Quaternion.LookRotation(d0.normalized, Vector3.up);
                    wpIdx = 1;
                    pauseTimer = 3.0f;
                    waitingToRespawn = false;
                }
                return;
            }

            Vector3 target = localWaypoints[wpIdx];
            Vector3 to = target - transform.localPosition;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 0.75f)
            {
                if (oneWayLoop && wpIdx == localWaypoints.Length - 1)
                {
                    pauseTimer = 4.5f;
                    waitingToRespawn = true;
                    return;
                }
                wpIdx = (wpIdx + 1) % localWaypoints.Length;
                if (wpIdx == 1) pauseTimer = bayPauseSeconds; // Board/alight pause at staging bay
                else if (wpIdx == 2) pauseTimer = 3.5f;       // Brief check before rolling to exit
                return;
            }

            float wantSpeed = dist < 6.0f ? Mathf.Lerp(1.4f, cruiseSpeedMs, dist / 6.0f) : cruiseSpeedMs;
            currentSpeed = Mathf.MoveTowards(currentSpeed, wantSpeed, 2.6f * dt);
            float step = currentSpeed * dt;
            transform.localPosition += to.normalized * step;
            Quaternion wantRot = Quaternion.LookRotation(to.normalized, Vector3.up);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, wantRot, dt * 3.2f);
            SpinWheels(step);
        }

        private void SpinWheels(float meters)
        {
            if (wheelVisuals == null || meters <= 0.0001f) return;
            float deg = (meters / Mathf.Max(0.25f, wheelRadius)) * Mathf.Rad2Deg;
            for (int i = 0; i < wheelVisuals.Length; i++)
            {
                if (wheelVisuals[i] != null)
                    wheelVisuals[i].Rotate(deg, 0f, 0f, Space.Self);
            }
        }
    }
}

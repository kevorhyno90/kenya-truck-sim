using UnityEngine;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Lightweight terminal yard shuttle controller for the 2 live arriving/departing sister ENA Coach buses
    /// inside each of the 6 flagship ETS2-style mega-terminals (Nairobi, Mombasa, Kisii, Migori, Kisumu, Busia).
    /// Smoothly departs from its bay toward the exit lane, loops gently back into the yard, yields to the player's
    /// coach within 14 m, and sleeps with zero CPU cost when the player is &gt; 170 m away.
    /// </summary>
    public sealed class EnaTerminalBusShuttle : MonoBehaviour
    {
        public Vector3[] localWaypoints;
        public float cruiseSpeedMs = 4.2f;
        public float bayPauseSeconds = 11.0f;
        public float phaseOffsetSeconds = 0f;

        private int wpIdx;
        private float pauseTimer;
        private float currentSpeed;
        private bool initialized;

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
                if (d2 < 14.5f * 14.5f)
                {
                    currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, 8f * Time.deltaTime);
                    return; // Politely yield to player coach inside yard!
                }
            }

            float dt = Time.deltaTime;
            if (pauseTimer > 0f)
            {
                pauseTimer -= dt;
                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, 6f * dt);
                return;
            }

            Vector3 target = localWaypoints[wpIdx];
            Vector3 to = target - transform.localPosition;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 0.75f)
            {
                wpIdx = (wpIdx + 1) % localWaypoints.Length;
                if (wpIdx == 1) pauseTimer = bayPauseSeconds; // Board/alight pause at assigned bay!
                else if (wpIdx == 2) pauseTimer = 2.4f;       // Brief check at exit gate before rolling
                return;
            }

            float wantSpeed = dist < 6.0f ? Mathf.Lerp(1.6f, cruiseSpeedMs, dist / 6.0f) : cruiseSpeedMs;
            currentSpeed = Mathf.MoveTowards(currentSpeed, wantSpeed, 2.8f * dt);
            transform.localPosition += to.normalized * (currentSpeed * dt);
            Quaternion wantRot = Quaternion.LookRotation(to.normalized, Vector3.up);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, wantRot, dt * 3.2f);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Lightweight terminal yard shuttle controller for live arriving/departing sister ENA Coach buses
    /// inside each of the 6 flagship ETS2-style mega-terminals (Nairobi, Mombasa, Kisii, Migori, Kisumu, Busia).
    /// Smoothly glides in through GateIN, pauses at staging, and departs through GateOUT with spinning wheels,
    /// yields strictly to hazards ahead (player coach 19 m, walking driver 12 m, sibling shuttle 19 m),
    /// conforms to road elevation outside the terminal slab, and sleeps when the player is &gt; 170 m away.
    /// </summary>
    public sealed class EnaTerminalBusShuttle : MonoBehaviour
    {
        public static readonly List<EnaTerminalBusShuttle> All = new(16);

        public Vector3[] localWaypoints;
        public float cruiseSpeedMs = 4.2f;
        public float bayPauseSeconds = 12.0f;
        public float phaseOffsetSeconds = 0f;
        public int bayPauseWaypointIndex = 1;
        public int startWaypointIndex = 0;
        public bool oneWayLoop = false;
        public Transform[] wheelVisuals;
        public float wheelRadius = 0.52f;

        private Transform homeParent;
        private int wpIdx;
        private float pauseTimer;
        private float currentSpeed;
        private bool initialized;
        private bool waitingToRespawn;
        private bool exitingOnHighway;
        private Vector3 exitWorldFwd;
        private Vector3 exitSteerDir;
        private float exitDistTraveled;
        private float nextRoadQueryTime;
        private const float ExitCruiseMs = 10.5f;
        private Renderer[] cachedRenderers;
        private bool renderersVisible = true;

        public bool IsWaitingToRespawn => waitingToRespawn;
        public bool IsExitingOnHighway => exitingOnHighway;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => All.Clear();

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }

        private void Start()
        {
            if (localWaypoints == null || localWaypoints.Length < 2 || transform.parent == null)
            {
                enabled = false;
                return;
            }
            homeParent = transform.parent;
            cachedRenderers = GetComponentsInChildren<Renderer>(true);
            int sIdx = Mathf.Clamp(startWaypointIndex, 0, localWaypoints.Length - 1);
            int nIdx = (sIdx + 1) % localWaypoints.Length;
            transform.localPosition = localWaypoints[sIdx];
            Vector3 dir = localWaypoints[nIdx] - localWaypoints[sIdx];
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f) transform.localRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            wpIdx = nIdx;
            pauseTimer = Mathf.Max(0.5f, phaseOffsetSeconds);
            ConformToRoadHeight();
            initialized = true;
        }

        private void SetVisible(bool vis)
        {
            if (renderersVisible == vis || cachedRenderers == null) return;
            renderersVisible = vis;
            for (int i = 0; i < cachedRenderers.Length; i++)
                if (cachedRenderers[i] != null) cachedRenderers[i].enabled = vis;
        }

        private void ConformToRoadHeight()
        {
            if (exitingOnHighway || homeParent == null)
            {
                Vector3 wp = transform.position;
                float roadY = KenyaNetworkData.GetElevationAt(wp.x, wp.z) + 0.04f;
                wp.y = Mathf.Lerp(wp.y, roadY, 0.35f);
                transform.position = wp;
                return;
            }
            Vector3 lp = transform.localPosition;
            if (lp.x > 21.5f)
            {
                Vector3 wp = homeParent.TransformPoint(lp);
                float roadY = KenyaNetworkData.GetElevationAt(wp.x, wp.z) + 0.04f;
                wp.y = Mathf.Lerp(wp.y, roadY, 0.35f);
                transform.localPosition = homeParent.InverseTransformPoint(wp);
            }
            else if (Mathf.Abs(lp.y - 0.10f) > 0.005f)
            {
                lp.y = Mathf.MoveTowards(lp.y, 0.10f, 0.08f);
                transform.localPosition = lp;
            }
        }

        private bool ShouldYieldTo(Vector3 otherWorldPos, Vector3 fwdWorld, float forwardDist, float laneHalfWidth)
        {
            Vector3 d = otherWorldPos - transform.position;
            d.y = 0f;
            Vector3 rightWorld = Vector3.Cross(Vector3.up, fwdWorld);
            float along = Vector3.Dot(d, fwdWorld);
            float lat = Mathf.Abs(Vector3.Dot(d, rightWorld));
            // Exact lane corridor test: stops for hazards actually ahead in our lane, never freezes for a bus parked parallel 13m away in BAY 1!
            return along > -3.0f && along < forwardDist && lat < laneHalfWidth;
        }

        private void RecycleToHomeHidden()
        {
            exitingOnHighway = false;
            waitingToRespawn = true;
            pauseTimer = 4.0f;
            currentSpeed = 0f;
            SetVisible(false);
            if (homeParent != null && transform.parent != homeParent)
                transform.SetParent(homeParent, true);
        }

        private void Update()
        {
            if (!initialized || homeParent == null) return;

            var bridge = EnaCoachKenyaMapBridge.Instance;
            Transform playerTr = (bridge != null && bridge.bus != null) ? bridge.bus.transform : null;
            Vector3 fwdW = transform.forward; fwdW.y = 0f;
            if (fwdW.sqrMagnitude > 0.001f) fwdW.Normalize(); else fwdW = Vector3.forward;

            if (playerTr != null)
            {
                Vector3 refPos = waitingToRespawn ? homeParent.TransformPoint(localWaypoints[0]) : transform.position;
                Vector3 d = playerTr.position - refPos;
                d.y = 0f;
                if (!exitingOnHighway && d.sqrMagnitude > 220f * 220f) return; // Zero CPU sleep far from terminal
                if (!waitingToRespawn && ShouldYieldTo(playerTr.position, fwdW, 19.0f, 3.8f))
                {
                    currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, 8f * Time.deltaTime);
                    SpinWheels(currentSpeed * Time.deltaTime);
                    return; // Yield to player coach if crossing our path (never freezes when parked parallel in BAY 1!)
                }
            }

            if (!waitingToRespawn && EnaDriverWalkController.IsOnFootStatic &&
                ShouldYieldTo(EnaDriverWalkController.DriverWorldPosStatic, fwdW, 12.0f, 2.8f))
            {
                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, 9f * Time.deltaTime);
                SpinWheels(currentSpeed * Time.deltaTime);
                return;
            }

            if (!waitingToRespawn)
            {
                for (int i = 0; i < EnaStationWasherAI.All.Count; i++)
                {
                    var w = EnaStationWasherAI.All[i];
                    if (w != null && w.IsBusy && ShouldYieldTo(w.transform.position, fwdW, 12.0f, 2.8f))
                    {
                        currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, 9f * Time.deltaTime);
                        SpinWheels(currentSpeed * Time.deltaTime);
                        return;
                    }
                }
            }

            if (!waitingToRespawn)
            {
                for (int i = 0; i < All.Count; i++)
                {
                    var other = All[i];
                    if (other == null || other == this || other.waitingToRespawn) continue;
                    if (ShouldYieldTo(other.transform.position, fwdW, 19.0f, 3.8f))
                    {
                        currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, 8f * Time.deltaTime);
                        SpinWheels(currentSpeed * Time.deltaTime);
                        return;
                    }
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

            if (exitingOnHighway)
            {
                float dPlayer = 999f;
                bool behindPlayer = false;
                if (playerTr != null)
                {
                    Vector3 toMe = transform.position - playerTr.position;
                    toMe.y = 0f;
                    dPlayer = toMe.magnitude;
                    Vector3 pFwd = playerTr.forward;
                    pFwd.y = 0f;
                    if (pFwd.sqrMagnitude > 0.001f) pFwd.Normalize();
                    behindPlayer = dPlayer > 120f && Vector3.Dot(toMe, pFwd) < -0.35f * dPlayer;
                }
                if (dPlayer > 330f || behindPlayer || (exitDistTraveled > 1400f && dPlayer > 175f))
                {
                    RecycleToHomeHidden();
                    return;
                }

                Vector3 wp = transform.position;
                if (Time.unscaledTime >= nextRoadQueryTime)
                {
                    nextRoadQueryTime = Time.unscaledTime + 0.22f;
                    if (KenyaNetworkData.FindNearestRoadPoint(wp, out Vector3 nearPt, out Vector3 roadFwd, out float roadDist) && roadDist < 28f)
                    {
                        if (Vector3.Dot(roadFwd, exitWorldFwd) < 0f) roadFwd = -roadFwd;
                        Vector3 roadRight = Vector3.Cross(Vector3.up, roadFwd);
                        Vector3 aim = nearPt + roadFwd * 24f - roadRight * 3.4f; // Kenya LHT left lane!
                        Vector3 steer = aim - wp;
                        steer.y = 0f;
                        if (steer.sqrMagnitude > 0.1f) exitSteerDir = steer.normalized;
                    }
                }
                exitWorldFwd = Vector3.Slerp(exitWorldFwd, exitSteerDir, dt * 2.8f).normalized;
                currentSpeed = Mathf.MoveTowards(currentSpeed, ExitCruiseMs, 2.4f * dt);
                float exitStep = currentSpeed * dt;
                transform.position = wp + exitWorldFwd * exitStep;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(exitWorldFwd, Vector3.up), dt * 3.0f);
                exitDistTraveled += exitStep;
                ConformToRoadHeight();
                SpinWheels(exitStep);
                return;
            }

            if (waitingToRespawn)
            {
                Vector3 spawnWorld = homeParent.TransformPoint(localWaypoints[0]);
                bool clear = true;
                if (playerTr != null)
                {
                    Vector3 toSpawn = spawnWorld - playerTr.position;
                    toSpawn.y = 0f;
                    float spawnDist = toSpawn.magnitude;
                    Vector3 pFwd = playerTr.forward;
                    pFwd.y = 0f;
                    if (pFwd.sqrMagnitude > 0.001f) pFwd.Normalize();
                    bool behind = spawnDist > 75f && Vector3.Dot(toSpawn, pFwd) < -0.25f * spawnDist;
                    clear = spawnDist > 155f || behind;
                }
                for (int i = 0; clear && i < All.Count; i++)
                    if (All[i] != null && All[i] != this && (All[i].transform.position - spawnWorld).sqrMagnitude <= 22f * 22f)
                        clear = false;
                if (clear)
                {
                    if (transform.parent != homeParent) transform.SetParent(homeParent, true);
                    transform.localPosition = localWaypoints[0];
                    Vector3 d0 = localWaypoints[1] - localWaypoints[0];
                    d0.y = 0f;
                    if (d0.sqrMagnitude > 0.01f) transform.localRotation = Quaternion.LookRotation(d0.normalized, Vector3.up);
                    wpIdx = 1;
                    pauseTimer = 2.0f;
                    waitingToRespawn = false;
                    ConformToRoadHeight();
                    SetVisible(true);
                }
                return;
            }

            Vector3 target = localWaypoints[wpIdx];
            Vector3 to = target - transform.localPosition;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 1.1f)
            {
                if (oneWayLoop && wpIdx == localWaypoints.Length - 1)
                {
                    // Never vanish right outside GateOUT! Keep driving smoothly onto the real highway until genuinely out of sight.
                    exitingOnHighway = true;
                    exitWorldFwd = fwdW;
                    exitSteerDir = fwdW;
                    exitDistTraveled = 0f;
                    nextRoadQueryTime = 0f;
                    SetVisible(true);
                    transform.SetParent(null, true);
                    return;
                }
                if (wpIdx == bayPauseWaypointIndex) pauseTimer = bayPauseSeconds; // Board/alight staging pause
                wpIdx = (wpIdx + 1) % localWaypoints.Length;
                return;
            }

            float wantSpeed = dist < 6.0f && wpIdx == bayPauseWaypointIndex ? Mathf.Lerp(1.2f, cruiseSpeedMs, dist / 6.0f) : cruiseSpeedMs;
            currentSpeed = Mathf.MoveTowards(currentSpeed, wantSpeed, 2.6f * dt);
            float step = currentSpeed * dt;
            transform.localPosition += to.normalized * step;
            Quaternion wantRot = Quaternion.LookRotation(to.normalized, Vector3.up);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, wantRot, dt * 3.0f);
            ConformToRoadHeight();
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

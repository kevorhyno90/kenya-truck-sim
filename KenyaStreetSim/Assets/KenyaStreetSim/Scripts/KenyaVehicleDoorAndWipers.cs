using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim
{
    /// <summary>
    /// Controls realistic player-triggered Pneumatic Passenger Door ([O] / side button),
    /// Animated Under-Floor Luggage Bay Doors (opening upward at Bus Stations for Luggage Helper!),
    /// Manual Dual 3D Windshield Wipers ([K] / side button — never auto-starts!),
    /// and Live Sweeping ETS2 3D Analog Speedometer & Tachometer Needles!
    /// </summary>
    public class KenyaVehicleDoorAndWipers : MonoBehaviour
    {
        [Header("Animated Left-Side Passenger Door")]
        public Transform passengerDoorPivot;
        public Vector3 doorClosedLocalPos;
        public Vector3 doorOpenLocalPos;
        public Vector3 doorClosedLocalEuler;
        public Vector3 doorOpenLocalEuler;
        public Light doorStepLight;
        public Transform boardingDoorPoint;

        [Header("Animated Left-Side Under-Floor Luggage Bay Doors")]
        public Transform[] luggageDoorHinges;
        public Transform luggageBayDropPoint;

        [Header("Animated Dual 3D Windshield Wipers")]
        public Transform wiperPivotL;
        public Transform wiperPivotR;
        public float wiperSweepDeg = 46f;

        [Header("Live 3D ETS2 Analog Dashboard Needles")]
        public Transform speedNeedlePivot;
        public Transform rpmNeedlePivot;

        public bool DoorOpen { get; private set; }
        public bool WipersOn { get; private set; }
        public float DoorOpen01 => doorAnim01;
        public float LuggageOpen01 => luggageAnim01;

        private KenyaStreetVehicle vehicle;
        private float doorAnim01;
        private float luggageAnim01;
        private float wiperPhase;
        private float lastSwishPhase;
        private Quaternion[] luggageClosedRots;
        private Quaternion speedNeedleRestRot = Quaternion.identity;
        private Quaternion rpmNeedleRestRot = Quaternion.identity;
        private bool savedNeedleRests;

        private void Awake()
        {
            vehicle = GetComponent<KenyaStreetVehicle>();
            if (passengerDoorPivot != null && doorClosedLocalPos == Vector3.zero && doorOpenLocalPos == Vector3.zero)
            {
                doorClosedLocalPos = passengerDoorPivot.localPosition;
                doorOpenLocalPos = doorClosedLocalPos + new Vector3(-0.24f, 0f, -0.78f);
            }
            if (doorStepLight != null) doorStepLight.enabled = false;
            AutoDiscoverLuggageAndDashboardNodes();
        }

        private void AutoDiscoverLuggageAndDashboardNodes()
        {
            var foundHinges = new List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                string nm = t.name;
                if (nm.StartsWith("LuggageHinge_L"))
                {
                    foundHinges.Add(t);
                }
                else if (speedNeedlePivot == null && nm == "SpeedNeedlePivot")
                {
                    speedNeedlePivot = t;
                }
                else if (rpmNeedlePivot == null && nm == "RpmNeedlePivot")
                {
                    rpmNeedlePivot = t;
                }
            }

            if ((luggageDoorHinges == null || luggageDoorHinges.Length == 0) && foundHinges.Count > 0)
            {
                luggageDoorHinges = foundHinges.ToArray();
            }

            if (luggageDoorHinges != null && luggageDoorHinges.Length > 0)
            {
                luggageClosedRots = new Quaternion[luggageDoorHinges.Length];
                for (int i = 0; i < luggageDoorHinges.Length; i++)
                {
                    if (luggageDoorHinges[i] != null) luggageClosedRots[i] = luggageDoorHinges[i].localRotation;
                }
            }

            if (!savedNeedleRests)
            {
                if (speedNeedlePivot != null) speedNeedleRestRot = speedNeedlePivot.localRotation;
                if (rpmNeedlePivot != null) rpmNeedleRestRot = rpmNeedlePivot.localRotation;
                savedNeedleRests = true;
            }
        }

        public void SetDoorOpen(bool open, bool silent = false)
        {
            if (DoorOpen == open) return;
            // Safety interlock: cannot open passenger door while cruising fast!
            if (open && vehicle != null && vehicle.SpeedKmh > 12f)
            {
                if (!silent) StreetGameLoop.Instance?.hud?.ShowToast("STOP THE BUS FIRST BEFORE OPENING THE DOOR!");
                return;
            }
            DoorOpen = open;
            if (!silent)
            {
                KenyaStreetAudio.Instance?.PlayDoorPneumatic(open);
                if (StreetGameLoop.Instance != null && StreetGameLoop.Instance.ActiveVehicle == vehicle && StreetGameLoop.Instance.hud != null)
                {
                    StreetGameLoop.Instance.hud.ShowToast(open
                        ? "DOOR & LUGGAGE BAY OPEN [O] — BOARDING & LOADING!"
                        : "DOOR & LUGGAGE BAY CLOSED [O] — SAFE TO DEPART!");
                }
            }
        }

        public void SetWipers(bool on, bool silent = false)
        {
            if (WipersOn == on) return;
            WipersOn = on;
            if (!silent && StreetGameLoop.Instance != null && StreetGameLoop.Instance.ActiveVehicle == vehicle && StreetGameLoop.Instance.hud != null)
            {
                StreetGameLoop.Instance.hud.ShowToast(on ? "WINDSHIELD WIPERS: ON [K]" : "WINDSHIELD WIPERS: OFF [K]");
            }
        }

        public Vector3 GetDoorWorldPoint()
        {
            if (boardingDoorPoint != null) return boardingDoorPoint.position;
            if (passengerDoorPivot != null) return passengerDoorPivot.position;
            return transform.position - transform.right * 1.45f + transform.forward * 4.5f;
        }

        public Vector3 GetLuggageBayWorldPoint()
        {
            if (luggageBayDropPoint != null) return luggageBayDropPoint.position;
            if (luggageDoorHinges != null && luggageDoorHinges.Length > 0 && luggageDoorHinges[0] != null)
                return luggageDoorHinges[0].position - Vector3.up * 0.45f;
            return transform.position - transform.right * 1.35f + transform.forward * 0.8f + Vector3.up * 1.05f;
        }

        private void Update()
        {
            var loop = StreetGameLoop.Instance;
            bool isActive = loop != null && loop.ActiveVehicle == vehicle && loop.State == StreetGameLoop.RunState.Running;

            if (isActive)
            {
                if (WasKeyPressed(KeyCode.O))
                {
                    SetDoorOpen(!DoorOpen);
                }
                if (WasKeyPressed(KeyCode.K))
                {
                    SetWipers(!WipersOn);
                }
                // Doors & Wipers are 100% PLAYER-CONTROLLED (never auto-open at stations & never auto-start wipers in rain!)
                // Auto-safety close ONLY if player accelerates above 22 km/h with door left open!
                if (DoorOpen && vehicle != null && vehicle.SpeedKmh > 22f)
                {
                    SetDoorOpen(false, silent: false);
                }
            }

            // 1. Smooth pneumatic passenger door animation
            float targetDoor = DoorOpen ? 1f : 0f;
            doorAnim01 = Mathf.MoveTowards(doorAnim01, targetDoor, Time.deltaTime * 1.75f);
            if (passengerDoorPivot != null)
            {
                passengerDoorPivot.localPosition = Vector3.Lerp(doorClosedLocalPos, doorOpenLocalPos, SmoothStep(doorAnim01));
                passengerDoorPivot.localRotation = Quaternion.Euler(Vector3.Lerp(doorClosedLocalEuler, doorOpenLocalEuler, SmoothStep(doorAnim01)));
            }
            if (doorStepLight != null)
            {
                doorStepLight.enabled = doorAnim01 > 0.15f;
            }

            // 2. Smooth Under-Floor Luggage Bay Doors swinging UP whenever Door is Open while stopped!
            bool wantLuggageOpen = DoorOpen && (vehicle == null || vehicle.SpeedKmh < 8f);
            luggageAnim01 = Mathf.MoveTowards(luggageAnim01, wantLuggageOpen ? 1f : 0f, Time.deltaTime * 1.45f);
            if (luggageDoorHinges != null && luggageClosedRots != null)
            {
                float openDeg = SmoothStep(luggageAnim01) * 102f;
                for (int i = 0; i < luggageDoorHinges.Length && i < luggageClosedRots.Length; i++)
                {
                    if (luggageDoorHinges[i] == null) continue;
                    // Hinge swings UPWARD & OUTWARD cleanly on left (-X) curb side!
                    luggageDoorHinges[i].localRotation = luggageClosedRots[i] * Quaternion.Euler(0f, 0f, -openDeg);
                }
            }

            // 3. Smooth dual 3D windshield wiper sweep animation
            if (WipersOn)
            {
                wiperPhase += Time.deltaTime * 3.8f;
                float sweep = (0.5f - 0.5f * Mathf.Cos(wiperPhase)) * wiperSweepDeg;
                ApplyWiperAngles(sweep);

                if (isActive && Mathf.Floor(wiperPhase / Mathf.PI) != Mathf.Floor(lastSwishPhase / Mathf.PI))
                {
                    KenyaStreetAudio.Instance?.PlayWiperSwish();
                }
                lastSwishPhase = wiperPhase;
            }
            else if (wiperPhase > 0.01f)
            {
                wiperPhase = Mathf.MoveTowards(wiperPhase, 0f, Time.deltaTime * 6f);
                ApplyWiperAngles(0f);
            }

            // 4. Live 3D ETS2 Analog Speedometer (0..140 KM/H) & Tachometer (0..3000 RPM) Needles!
            if (vehicle != null)
            {
                if (speedNeedlePivot != null)
                {
                    float speedNorm = Mathf.Clamp01(vehicle.SpeedKmh / 140f);
                    float ang = Mathf.Lerp(135f, -135f, speedNorm);
                    speedNeedlePivot.localRotation = speedNeedleRestRot * Quaternion.Euler(0f, 0f, ang);
                }
                if (rpmNeedlePivot != null)
                {
                    float rpmNorm = Mathf.Clamp01(vehicle.EngineRpm / 3000f);
                    float ang = Mathf.Lerp(135f, -135f, rpmNorm);
                    rpmNeedlePivot.localRotation = rpmNeedleRestRot * Quaternion.Euler(0f, 0f, ang);
                }
            }
        }

        private void ApplyWiperAngles(float sweepDeg)
        {
            if (wiperPivotL != null) wiperPivotL.localRotation = Quaternion.Euler(0f, 0f, -18f + sweepDeg);
            if (wiperPivotR != null) wiperPivotR.localRotation = Quaternion.Euler(0f, 0f, -18f + sweepDeg);
        }

        private static float SmoothStep(float t) => t * t * (3f - 2f * t);

        private static bool WasKeyPressed(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            return key == KeyCode.O ? kb.oKey.wasPressedThisFrame : kb.kKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(key);
#endif
        }
    }
}

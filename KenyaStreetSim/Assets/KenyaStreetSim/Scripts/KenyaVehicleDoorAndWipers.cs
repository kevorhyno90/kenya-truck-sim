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
        [Header("Animated Left-Side Passenger Door & Illuminated Stairs")]
        public Transform passengerDoorPivot;
        public Vector3 doorClosedLocalPos;
        public Vector3 doorOpenLocalPos;
        public Vector3 doorClosedLocalEuler;
        public Vector3 doorOpenLocalEuler;
        public Light doorStepLight;
        public Renderer[] stairLightRenderers;
        public Light luggageBayInteriorLight;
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
        public bool LuggageBayOpen { get; private set; }
        public bool WipersOn { get; private set; }
        public float WiperPhase => wiperPhase;
        public float DoorOpen01 => doorAnim01;
        public float LuggageOpen01 => luggageAnim01;
        public int LoadedLuggageCount { get; private set; }
        public int LoadedParcelCount { get; private set; }

        private KenyaStreetVehicle vehicle;
        private float doorAnim01;
        private float luggageAnim01;
        private float wiperPhase;
        private float lastSwishPhase;
        private Quaternion[] luggageClosedRots;
        private readonly List<GameObject> stowedBagVisuals = new List<GameObject>();
        private readonly List<GameObject> stowedParcelVisuals = new List<GameObject>();
        private Transform stowedBayRoot;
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
            // Opening passenger door while stopped also opens the under-floor luggage bays for passengers & loader!
            if (open && (vehicle == null || vehicle.SpeedKmh < 8f))
            {
                LuggageBayOpen = true;
            }
            else if (!open)
            {
                LuggageBayOpen = false;
            }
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

        public void SetLuggageBayOpen(bool open, bool silent = false)
        {
            if (LuggageBayOpen == open) return;
            if (open && vehicle != null && vehicle.SpeedKmh > 12f)
            {
                if (!silent) StreetGameLoop.Instance?.hud?.ShowToast("STOP THE BUS FIRST BEFORE OPENING THE LUGGAGE BAY!");
                return;
            }
            LuggageBayOpen = open;
            if (!silent)
            {
                KenyaStreetAudio.Instance?.PlayDoorPneumatic(open);
                if (StreetGameLoop.Instance != null && StreetGameLoop.Instance.ActiveVehicle == vehicle && StreetGameLoop.Instance.hud != null)
                {
                    StreetGameLoop.Instance.hud.ShowToast(open
                        ? "UNDER-FLOOR LUGGAGE BAY OPEN [Y]"
                        : "UNDER-FLOOR LUGGAGE BAY CLOSED [Y]");
                }
            }
        }

        public void AddLoadedCargoItem(bool isParcel)
        {
            EnsureStowedBayVisuals();
            if (isParcel)
            {
                LoadedParcelCount++;
                if (LoadedParcelCount - 1 < stowedParcelVisuals.Count)
                    stowedParcelVisuals[LoadedParcelCount - 1].SetActive(true);
            }
            else
            {
                LoadedLuggageCount++;
                if (LoadedLuggageCount - 1 < stowedBagVisuals.Count)
                    stowedBagVisuals[LoadedLuggageCount - 1].SetActive(true);
            }
        }

        private void EnsureStowedBayVisuals()
        {
            if (stowedBayRoot != null) return;
            stowedBayRoot = new GameObject("StowedBayBagsAndParcels").transform;
            stowedBayRoot.SetParent(transform, false);

            // Position DEEPLY INSIDE the under-floor chassis bay (>= 24cm inside outer bus skin so ZERO luggage can EVER poke outside!)
            float baySideSign = -1f;
            Vector3 bayCenter = new Vector3(-0.76f, 0.72f, 0.30f);
            if (luggageDoorHinges != null && luggageDoorHinges.Length > 0 && luggageDoorHinges[0] != null)
            {
                Vector3 avg = Vector3.zero;
                int cnt = 0;
                for (int i = 0; i < luggageDoorHinges.Length; i++)
                {
                    if (luggageDoorHinges[i] == null) continue;
                    avg += transform.InverseTransformPoint(luggageDoorHinges[i].position);
                    cnt++;
                }
                if (cnt > 0)
                {
                    avg /= cnt;
                    baySideSign = avg.x >= 0f ? 1f : -1f;
                    // Inset 0.48m inward from the outer bus wall so every 0.36m-wide suitcase stays 100% inside the chassis!
                    float insetX = avg.x - baySideSign * 0.48f;
                    bayCenter = new Vector3(Mathf.Clamp(insetX, -0.82f, 0.82f), Mathf.Clamp(avg.y - 0.64f, 0.58f, 0.86f), avg.z);
                }
            }
            stowedBayRoot.localPosition = bayCenter;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            Color[] bagColors = { new Color(0.14f, 0.24f, 0.48f), new Color(0.64f, 0.14f, 0.16f), new Color(0.16f, 0.42f, 0.24f), new Color(0.22f, 0.24f, 0.28f) };
            var matParcelCardboard = new Material(lit);
            matParcelCardboard.SetColor("_BaseColor", new Color(0.72f, 0.52f, 0.30f));
            matParcelCardboard.SetFloat("_Smoothness", 0.12f);
            var matParcelTape = new Material(lit);
            matParcelTape.SetColor("_BaseColor", new Color(0.92f, 0.82f, 0.48f));
            matParcelTape.SetFloat("_Smoothness", 0.30f);

            // 6 compact passenger suitcases stowed cleanly inside the recessed under-floor compartment (only shown while door open!)
            for (int i = 0; i < 6; i++)
            {
                var bag = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bag.name = $"StowedSuitcase_{i}";
                bag.transform.SetParent(stowedBayRoot, false);
                bag.transform.localPosition = new Vector3(-baySideSign * ((i % 2) * 0.24f), (i / 4) * 0.28f + 0.14f, 0.40f + (i % 3) * 0.46f);
                bag.transform.localScale = new Vector3(0.34f, 0.26f, 0.40f);
                Destroy(bag.GetComponent<Collider>());
                var bm = new Material(lit);
                bm.SetColor("_BaseColor", bagColors[i % bagColors.Length]);
                bm.SetFloat("_Smoothness", 0.38f);
                bag.GetComponent<Renderer>().sharedMaterial = bm;
                bag.SetActive(i < 2);
                stowedBagVisuals.Add(bag);
            }

            // 6 taped Kenyan courier parcels stowed neatly in the rear half of the recessed bay
            for (int p = 0; p < 6; p++)
            {
                var box = new GameObject($"StowedKenyaParcel_{p}");
                box.transform.SetParent(stowedBayRoot, false);
                box.transform.localPosition = new Vector3(-baySideSign * ((p % 2) * 0.24f), (p / 4) * 0.30f + 0.15f, -0.32f - (p % 3) * 0.46f);
                var carton = GameObject.CreatePrimitive(PrimitiveType.Cube);
                carton.transform.SetParent(box.transform, false);
                carton.transform.localScale = new Vector3(0.36f, 0.28f, 0.38f);
                Destroy(carton.GetComponent<Collider>());
                carton.GetComponent<Renderer>().sharedMaterial = matParcelCardboard;

                var tape = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tape.transform.SetParent(box.transform, false);
                tape.transform.localPosition = new Vector3(0f, 0.142f, 0f);
                tape.transform.localScale = new Vector3(0.37f, 0.014f, 0.09f);
                Destroy(tape.GetComponent<Collider>());
                tape.GetComponent<Renderer>().sharedMaterial = matParcelTape;

                box.SetActive(p < 1);
                stowedParcelVisuals.Add(box);
            }
            // Start hidden while luggage bay door is closed — revealed ONLY when the door swings open!
            stowedBayRoot.gameObject.SetActive(luggageAnim01 > 0.04f);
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
            bool isActive = (loop != null && loop.ActiveVehicle == vehicle && loop.State == StreetGameLoop.RunState.Running)
                         || (RealWorld.KenyaRealWorldDriveController.IsDrivingActive && RealWorld.KenyaRealWorldDriveController.ActiveVehicleStatic == vehicle);

            if (isActive)
            {
                if (WasKeyPressed(KeyCode.O))
                {
                    SetDoorOpen(!DoorOpen);
                }
                if (WasKeyPressed(KeyCode.Y))
                {
                    SetLuggageBayOpen(!LuggageBayOpen);
                }
                if (WasKeyPressed(KeyCode.K))
                {
                    SetWipers(!WipersOn);
                }
                // Auto-safety close ONLY if player accelerates above 20 km/h with door or luggage bay left open!
                if (DoorOpen && vehicle != null && vehicle.SpeedKmh > 20f)
                {
                    SetDoorOpen(false, silent: false);
                }
                if (LuggageBayOpen && vehicle != null && vehicle.SpeedKmh > 20f)
                {
                    SetLuggageBayOpen(false, silent: false);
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
                doorStepLight.enabled = doorAnim01 > 0.12f;
                doorStepLight.intensity = Mathf.Lerp(0f, 7.2f, doorAnim01);
            }
            if (stairLightRenderers != null)
            {
                bool lit = doorAnim01 > 0.10f;
                for (int i = 0; i < stairLightRenderers.Length; i++)
                {
                    if (stairLightRenderers[i] != null && stairLightRenderers[i].enabled != lit)
                        stairLightRenderers[i].enabled = lit;
                }
            }

            // 2. Smooth Under-Floor Luggage Bay Doors swinging UP whenever LuggageBayOpen (via [Y] or [O]!)
            bool wantLuggageOpen = LuggageBayOpen && (vehicle == null || vehicle.SpeedKmh < 12f);
            luggageAnim01 = Mathf.MoveTowards(luggageAnim01, wantLuggageOpen ? 1f : 0f, Time.deltaTime * 1.55f);
            if (stowedBayRoot != null)
            {
                bool showCargo = luggageAnim01 > 0.04f;
                if (stowedBayRoot.gameObject.activeSelf != showCargo)
                    stowedBayRoot.gameObject.SetActive(showCargo);
            }
            if (luggageBayInteriorLight != null)
            {
                luggageBayInteriorLight.enabled = luggageAnim01 > 0.15f;
                luggageBayInteriorLight.intensity = Mathf.Lerp(0f, 3.8f, luggageAnim01);
            }
            if (luggageDoorHinges != null && luggageClosedRots != null)
            {
                float openDeg = SmoothStep(luggageAnim01) * 102f;
                for (int i = 0; i < luggageDoorHinges.Length && i < luggageClosedRots.Length; i++)
                {
                    if (luggageDoorHinges[i] == null) continue;
                    // Swing cleanly UPWARD & OUTWARD on whichever side the hinge sits (-X or +X)!
                    float sideSign = transform.InverseTransformPoint(luggageDoorHinges[i].position).x >= 0f ? 1f : -1f;
                    luggageDoorHinges[i].localRotation = luggageClosedRots[i] * Quaternion.Euler(0f, 0f, sideSign * openDeg);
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
            if (key == KeyCode.O) return kb.oKey.wasPressedThisFrame;
            if (key == KeyCode.Y) return kb.yKey.wasPressedThisFrame;
            if (key == KeyCode.K) return kb.kKey.wasPressedThisFrame;
            return false;
#else
            return Input.GetKeyDown(key);
#endif
        }
    }
}

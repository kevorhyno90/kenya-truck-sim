using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

#pragma warning disable IDE0130 // Unity projects omit the leading Assets/Scripts folder prefix from namespaces
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Full ETS2-grade interactive coach rig, live mirrors, live GPS map, live rear CCTV,
    /// dedicated Top/Side/Head/Cabin lighting suite, realistic air-ride driver seat sway,
    /// and 9-mode official ETS2 camera controller for the ENA Coach Marcopolo Paradiso G7 1200 (KDL 166V, 6x2).
    ///
    /// Controls (100% conflict-free with MarcopoloBusController):
    ///   W/S, A/D, Space : Drive / Steer / Air Brakes
    ///   C or 1-9        : [1] Cockpit, [2] Chase Orbit, [3] Top-Down Park, [4] Roof Highway,
    ///                     [5] Lean-Out Window, [6] Bumper Dashcam, [7] Wheel Action, [8] VIP Cabin, [9] Front 3/4
    ///   Right-Mouse Drag: Look around cab / mirrors / aisle  |  V : Recenter view
    ///   F2              : Toggle ETS2 Left & Right Live Wing Mirror HUD overlays
    ///   L               : Headlights & Tail/Brake Lights
    ///   G               : Side Marker Running Lights (all 16 amber LEDs)
    ///   T               : Top Roof Deco & Clearance Lights (front brow + rear markers)
    ///   I               : Interior Cabin Mood & Aisle LEDs
    ///   K               : Dual Pantograph Windshield Wipers (low-parked when OFF!)
    ///   O / F / Y       : Passenger Door [O] / Driver Door [F] / All 6 Luggage Bays [Y]
    ///   Q / E / Z       : Left / Right / 4-Way Hazard Signals
    ///   P / J / X / H   : Park Brake [P] / Retarder [J] / Cruise [X] / Dual Air Horn [H]
    ///   B               : Cycle Daylight / Kenyan Sunset / Night (to admire all coach lights!)
    /// </summary>
    public class EnaCoachG7RigController : MonoBehaviour
    {
        [Header("Core Coach Controller")]
        public MarcopoloBusController bus;

        [Header("Built-in 3D Cockpit Nodes (from GLB)")]
        public Transform steeringWheelPivot;
        public Transform speedNeedlePivot;
        public Transform rpmNeedlePivot;
        public Transform parkBrakeLeverPivot;
        public Transform pedalAccelerator;
        public Transform pedalBrake;
        public Transform wiperLeft;
        public Transform wiperRight;

        [Header("Openable Doors & 6 Under-Floor Luggage Bays")]
        public Transform passengerDoorPivot;
        public Transform driverDoorPivot;
        public Transform[] luggageRightPivots;
        public Transform[] luggageLeftPivots;

        [Header("Camera Anchors")]
        public Transform cockpitCameraAnchor;
        public Transform cabinCameraAnchor;
        public Transform frontShowcaseAnchor;

        [Header("Live Coach Feature Toggles")]
        public bool driverDoorOpen = false;
        public bool sideLightsOn = true;
        public bool topLightsOn = true;
        public bool showEts2MirrorHud = true;
        public bool showRouteAdvisor = true;
        // 0=[1]Cockpit, 1=[2]FollowChase, 2=[3]TopDownPark, 3=[4]RoofHighway, 4=[5]LeanOutWindow,
        // 5=[6]BumperDashcam, 6=[7]WheelAction, 7=[8]VIPCabin, 8=[9]Front34Showcase
        public int cameraMode = 0;
        public bool showControlBar = true;
        public bool ets2MouseLook = true; // Direct ETS2 mouse / laptop touchpad head-look (no button hold needed! [TAB] toggle)
        public int lightingPreset = 0; // 0=Daylight, 1=Kenyan Sunset, 2=Highway Night

        // Base poses
        private Quaternion steerBaseRot;
        private Quaternion parkBrakeBaseRot;
        private Quaternion accelBaseRot;
        private Quaternion brakeBaseRot;
        private Quaternion wiperLBaseRot;
        private Quaternion wiperRBaseRot;
        private Quaternion passDoorBaseRot;
        private Vector3 passDoorBasePos;
        private Quaternion drvDoorBaseRot;
        private Quaternion[] lugRBaseRots;
        private Quaternion[] lugLBaseRots;

        // Smooth animation states
        private float passDoorAnim;
        private float drvDoorAnim;
        private float lugAnim;
        private float parkAnim;
        private float wiperPhase;
        private float wiperBlend;
        private float smoothSpeed;
        private float smoothRpm;
        private float smoothWheelAngle;

        // ETS2 Pneumatic Air-Ride Driver Seat Physics (computed in FixedUpdate to avoid 50Hz/60Hz camera vibration!)
        private Vector3 prevVelocity;
        private float filteredFwdAccel;
        private float filteredLatAccel;
        private float filteredVertVel;
        private float seatBounceY;
        private float seatPitchNod;
        private float seatRollLean;
        private float steerLookYaw;
        private float chaseHeadingYaw;
        private float chaseYawVel;
        private bool chaseHeadingInit;

        // Live RenderTexture Systems (GPS Map TV + Rear CCTV + Left/Right Side Mirrors!)
        private RenderTexture rtGpsMap;
        private RenderTexture rtRearCctv;
        private RenderTexture rtMirrorL;
        private RenderTexture rtMirrorR;
        private Camera camGpsMap;
        private Camera camRearCctv;
        private Camera camMirrorL;
        private Camera camMirrorR;
        private Transform gpsArrowTransform;
        private int rtFrameSkip;

        // Dedicated Runtime Emissive Light Material Instances, LED Glow Overlays & Real PointLights
        private readonly List<Material> sideMarkerLeftMats = new List<Material>();
        private readonly List<Material> sideMarkerRightMats = new List<Material>();
        private readonly List<Material> turnLeftMats = new List<Material>();
        private readonly List<Material> turnRightMats = new List<Material>();
        private readonly List<Material> topDecoWhiteMats = new List<Material>();
        private readonly List<Material> topDecoAmberMats = new List<Material>();
        private readonly List<Material> rearRoofRedMats = new List<Material>();
        private readonly List<Material> headlightLensMats = new List<Material>();
        private readonly List<Material> drlMats = new List<Material>();
        private readonly List<Material> tailParkMats = new List<Material>();
        private readonly List<Material> thirdBrakeMats = new List<Material>();
        private readonly List<Material> reverseLightMats = new List<Material>();
        private readonly List<Material> dashHazardMats = new List<Material>();
        private readonly List<Material> cabinLedMats = new List<Material>();

        private readonly List<Light> leftTurnLights = new List<Light>();
        private readonly List<Light> rightTurnLights = new List<Light>();
        private readonly List<Light> brakeGlowLights = new List<Light>();
        private readonly List<Light> reverseGlowLights = new List<Light>();
        private readonly List<GameObject> leftTurnGlowObjs = new List<GameObject>();
        private readonly List<GameObject> rightTurnGlowObjs = new List<GameObject>();
        private readonly List<GameObject> brakeGlowObjs = new List<GameObject>();
        private readonly List<GameObject> parkTailGlowObjs = new List<GameObject>();
        private readonly List<GameObject> reverseGlowObjs = new List<GameObject>();
        private Light sideSpillLeft;
        private Light sideSpillRight;
        private readonly List<Light> cabinInteriorLights = new List<Light>();
        private Light topHaloLight;
        private Light sceneSunLight;
        private Color defaultAmbientSky;
        private GameObject driverSeatMeshObj;

        // Camera state (10-view ETS2 Suite including Left-Side Flank [6] & Roadside Drive-By [8]!)
        private Camera mainCam;
        private float lookYaw;
        private float lookPitch;
        private float orbitYaw = 0f;
        private float orbitPitch = 10f;
        private float orbitDist = 14.8f;
        private Vector3 driveByWorldPos;
        private bool driveByInitialized;
        private float driveBySideSign = 1f;

        // HUD Styles
        private GUIStyle panelStyle;
        private GUIStyle mirrorTitleStyle;
        private GUIStyle btnOffStyle;
        private GUIStyle btnOnStyle;
        private GUIStyle btnAmberStyle;
        private GUIStyle btnWarnStyle;
        private Texture2D texBg, texOff, texOn, texAmber, texWarn, texBorder;

        // Exact windshield surface normal at wiper pivots (tilted 22.2 deg back along curved glass!)
        private static readonly Vector3 WiperGlassNormal = new Vector3(0f, 0.378f, 0.926f).normalized;

        public void ToggleDriverDoor() => driverDoorOpen = !driverDoorOpen;
        public void ToggleSideLights() { sideLightsOn = !sideLightsOn; ApplyAllCoachLights(); }
        public void ToggleTopLights() { topLightsOn = !topLightsOn; ApplyAllCoachLights(); }
        public void ToggleMirrorHud() => showEts2MirrorHud = !showEts2MirrorHud;
        public void ToggleRouteAdvisor() => showRouteAdvisor = !showRouteAdvisor;

        public void CycleLightingTime()
        {
            lightingPreset = (lightingPreset + 1) % 3;
            ApplyTimeOfDayPreset();
        }

        public void SetCameraMode(int newMode)
        {
            cameraMode = ((newMode % 10) + 10) % 10;
            lookYaw = 0f;
            lookPitch = 0f;
            if (cameraMode == 1) { orbitYaw = 0f; orbitPitch = 11f; }
            if (cameraMode == 7) PlaceDriveByTripodAhead();
            ApplyCameraFov();
        }

        private void PlaceDriveByTripodAhead()
        {
            float spdMs = bus != null ? Mathf.Abs(bus.ForwardSpeedMs) : 0f;
            float fwdLead = Mathf.Lerp(18f, 48f, Mathf.Clamp01(spdMs / 25f));
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            driveByWorldPos = transform.position + fwd * fwdLead + right * (driveBySideSign * 6.4f) + Vector3.up * 1.95f;
            driveBySideSign = -driveBySideSign;
            driveByInitialized = true;
        }

        private void Awake()
        {
            if (bus == null) bus = GetComponent<MarcopoloBusController>();
            AutoBindMissingNodes();
            CacheBasePoses();
        }

        private void Start()
        {
            mainCam = Camera.main;
            defaultAmbientSky = RenderSettings.ambientSkyColor;
            foreach (var l in FindObjectsByType<Light>())
            {
                if (l.type == LightType.Directional) { sceneSunLight = l; break; }
            }

            SetupCoachLightingRig();
            SetupLiveScreensAndMirrors();

            // Commanding, forward-balanced ETS2 RHD Driver Eye Position (full steering wheel, GPS map & centered road ahead!)
            if (cockpitCameraAnchor != null && steeringWheelPivot != null)
            {
                Vector3 swLoc = transform.InverseTransformPoint(steeringWheelPivot.position);
                cockpitCameraAnchor.localPosition = new Vector3(swLoc.x, swLoc.y + 0.54f, swLoc.z - 0.60f);
                cockpitCameraAnchor.localRotation = Quaternion.Euler(10.2f, 0f, 0f);
            }

            var seatT = FindChildDeep("Coach_Luxury_DriverSeat");
            if (seatT != null) driverSeatMeshObj = seatT.gameObject;
            ApplyAllCoachLights();
            ApplyCameraFov();
        }

        private void OnDestroy()
        {
            if (rtGpsMap != null) { rtGpsMap.Release(); Destroy(rtGpsMap); }
            if (rtRearCctv != null) { rtRearCctv.Release(); Destroy(rtRearCctv); }
            if (rtMirrorL != null) { rtMirrorL.Release(); Destroy(rtMirrorL); }
            if (rtMirrorR != null) { rtMirrorR.Release(); Destroy(rtMirrorR); }
            if (texBg != null) Destroy(texBg);
            if (texOff != null) Destroy(texOff);
            if (texOn != null) Destroy(texOn);
            if (texAmber != null) Destroy(texAmber);
            if (texWarn != null) Destroy(texWarn);
            if (texBorder != null) Destroy(texBorder);
        }

        private void AutoBindMissingNodes()
        {
            Transform Find(string nm)
            {
                foreach (var t in GetComponentsInChildren<Transform>(true))
                    if (t.name == nm) return t;
                return null;
            }
            if (steeringWheelPivot == null) steeringWheelPivot = Find("SteeringWheel_Pivot");
            if (speedNeedlePivot == null) speedNeedlePivot = Find("Needle_Speedo");
            if (rpmNeedlePivot == null) rpmNeedlePivot = Find("Needle_RPM");
            if (parkBrakeLeverPivot == null) parkBrakeLeverPivot = Find("ParkBrake_Lever_Pivot");
            if (pedalAccelerator == null) pedalAccelerator = Find("Pedal_Accelerator");
            if (pedalBrake == null) pedalBrake = Find("Pedal_Brake");
            if (wiperLeft == null) wiperLeft = Find("Wiper_L");
            if (wiperRight == null) wiperRight = Find("Wiper_R");
            if (passengerDoorPivot == null) passengerDoorPivot = Find("Door_Passenger_Pivot");
            if (driverDoorPivot == null) driverDoorPivot = Find("Door_Driver_Pivot");
            if (luggageRightPivots == null || luggageRightPivots.Length == 0 || luggageRightPivots[0] == null)
                luggageRightPivots = new[] { Find("LuggagePivot_R1"), Find("LuggagePivot_R2"), Find("LuggagePivot_R3") };
            if (luggageLeftPivots == null || luggageLeftPivots.Length == 0 || luggageLeftPivots[0] == null)
                luggageLeftPivots = new[] { Find("LuggagePivot_L1"), Find("LuggagePivot_L2"), Find("LuggagePivot_L3") };
        }

        private void CacheBasePoses()
        {
            if (steeringWheelPivot != null) steerBaseRot = steeringWheelPivot.localRotation;
            if (parkBrakeLeverPivot != null) parkBrakeBaseRot = parkBrakeLeverPivot.localRotation;
            if (pedalAccelerator != null) accelBaseRot = pedalAccelerator.localRotation;
            if (pedalBrake != null) brakeBaseRot = pedalBrake.localRotation;
            if (wiperLeft != null) wiperLBaseRot = wiperLeft.localRotation;
            if (wiperRight != null) wiperRBaseRot = wiperRight.localRotation;
            if (passengerDoorPivot != null)
            {
                passDoorBaseRot = passengerDoorPivot.localRotation;
                passDoorBasePos = passengerDoorPivot.localPosition;
            }
            if (driverDoorPivot != null) drvDoorBaseRot = driverDoorPivot.localRotation;
            lugRBaseRots = CacheRotArray(luggageRightPivots);
            lugLBaseRots = CacheRotArray(luggageLeftPivots);
        }

        private static Quaternion[] CacheRotArray(Transform[] arr)
        {
            if (arr == null || arr.Length == 0) return null;
            var res = new Quaternion[arr.Length];
            for (int i = 0; i < arr.Length; i++)
                if (arr[i] != null) res[i] = arr[i].localRotation;
            return res;
        }

        /// <summary>
        /// Splits left/right combined lamp submeshes and wires independent Left [Q], Right [E], Hazard [Z],
        /// 3-Stage Parking/Headlights [L], Brake + 3rd Brake Strip, Reverse Lights, Side Markers [G],
        /// Top Roof Deco/Clearance [T], and VIP Cabin Lights [I] with vivid daylight+night glow & real URP PointLights!
        /// </summary>
        private void SetupCoachLightingRig()
        {
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");

            // 1. Split combined Left/Right meshes cleanly into independent Left vs Right runtime materials!
            SplitSubmeshByPredicate("Lights_Headlights", "amber", p => p.x < 0f, turnLeftMats, turnRightMats);
            SplitSubmeshByPredicate("Lights_Brake", "amber", p => p.x < 0f, turnLeftMats, turnRightMats);
            SplitSubmeshByPredicate("Lights_Brake", "3rdbrake", p => p.y < 3.20f, thirdBrakeMats, rearRoofRedMats);
            SplitSubmeshByPredicate("Side_AmberMarkerLights_Body", "amber", p => p.x < 0f, sideMarkerLeftMats, sideMarkerRightMats);

            // 2. Collect all remaining dedicated lamp materials per renderer
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                string objName = r.gameObject.name;
                var mats = r.materials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    string mn = m.name.ToLowerInvariant();

                    if (objName.StartsWith("SideMarker_"))
                    {
                        if (mn.Contains("amber") || mn.Contains("turn"))
                        {
                            bool isLeft = objName.Contains("_Left") || objName.Contains("_L1") || objName.Contains("_L2") || objName.Contains("_L3");
                            if (isLeft) sideMarkerLeftMats.Add(m);
                            else sideMarkerRightMats.Add(m);
                        }
                    }
                    else if (objName == "Front_UpperDecoLights_And_Antenna")
                    {
                        if (mn.Contains("upperdeco") || mn.Contains("led")) topDecoWhiteMats.Add(m);
                        else if (mn.Contains("amber") || mn.Contains("turn")) topDecoAmberMats.Add(m);
                    }
                    else if (objName == "Lights_Headlights")
                    {
                        if (mn.Contains("xenon")) headlightLensMats.Add(m);
                        else if (mn.Contains("drl")) drlMats.Add(m);
                    }
                    else if (objName == "Lights_Brake")
                    {
                        if (mn.Contains("ruby") || mn.Contains("deep")) tailParkMats.Add(m);
                    }
                    else if (objName == "Lights_Reverse")
                    {
                        if (mn.Contains("reverse")) reverseLightMats.Add(m);
                    }
                    else if (mn.Contains("hazard_redglow"))
                    {
                        dashHazardMats.Add(m);
                    }
                    else if (mn.Contains("aisle_warmgold") || mn.Contains("ceiling_warmwhite"))
                    {
                        cabinLedMats.Add(m);
                    }
                }
            }

            // 3. Crisp 3D Unlit LED Glow Lenses (guaranteed daylight + night visibility on exact measured lamp coordinates!)
            Color hdrAmber  = new Color(1.00f, 0.72f, 0.04f, 1f);
            Color hdrBrake  = new Color(1.00f, 0.05f, 0.03f, 1f);
            Color hdrPark   = new Color(0.82f, 0.03f, 0.02f, 1f);
            Color hdrRev    = new Color(0.96f, 0.98f, 1.00f, 1f);
            Color hdrGreen  = new Color(0.15f, 1.00f, 0.35f, 1f);

            // Front & Rear Left / Right Amber Turn Indicator LED Pods (proud of brake lenses so hazards pop even while braking!)
            leftTurnGlowObjs.Add(MakeGlowPod("TurnGlow_FL", new Vector3(-1.10f, 1.125f,  6.77f), new Vector3(0.15f, 0.085f, 0.07f), hdrAmber, unlitShader));
            leftTurnGlowObjs.Add(MakeGlowPod("TurnGlow_RL", new Vector3(-1.11f, 1.20f,  -6.996f), new Vector3(0.18f, 0.095f, 0.035f), hdrAmber, unlitShader));
            rightTurnGlowObjs.Add(MakeGlowPod("TurnGlow_FR", new Vector3( 1.10f, 1.125f,  6.77f), new Vector3(0.15f, 0.085f, 0.07f), hdrAmber, unlitShader));
            rightTurnGlowObjs.Add(MakeGlowPod("TurnGlow_RR", new Vector3( 1.11f, 1.20f,  -6.996f), new Vector3(0.18f, 0.095f, 0.035f), hdrAmber, unlitShader));

            // Cockpit Glowing Green Dash Turn Signal Tell-Tales right above the speedometer & RPM dials!
            if (speedNeedlePivot != null)
            {
                Vector3 lp = transform.InverseTransformPoint(speedNeedlePivot.position) + new Vector3(0f, 0.048f, -0.032f);
                leftTurnGlowObjs.Add(MakeGlowPod("DashTurnLED_L", lp, new Vector3(0.034f, 0.015f, 0.010f), hdrGreen, unlitShader));
            }
            if (rpmNeedlePivot != null)
            {
                Vector3 rp = transform.InverseTransformPoint(rpmNeedlePivot.position) + new Vector3(0f, 0.048f, -0.032f);
                rightTurnGlowObjs.Add(MakeGlowPod("DashTurnLED_R", rp, new Vector3(0.034f, 0.015f, 0.010f), hdrGreen, unlitShader));
            }

            // Rear Tail / Parking Lights (dim ruby bars) + Blazing Crimson Brake Lights + High-Mount 3rd Brake Strip!
            parkTailGlowObjs.Add(MakeGlowPod("ParkTail_L", new Vector3(-1.10f, 1.56f, -6.970f), new Vector3(0.17f, 0.56f, 0.022f), hdrPark, unlitShader));
            parkTailGlowObjs.Add(MakeGlowPod("ParkTail_R", new Vector3( 1.10f, 1.56f, -6.970f), new Vector3(0.17f, 0.56f, 0.022f), hdrPark, unlitShader));
            brakeGlowObjs.Add(MakeGlowPod("BrakeGlowPod_L", new Vector3(-1.10f, 1.56f, -6.976f), new Vector3(0.22f, 0.68f, 0.025f), hdrBrake, unlitShader));
            brakeGlowObjs.Add(MakeGlowPod("BrakeGlowPod_R", new Vector3( 1.10f, 1.56f, -6.976f), new Vector3(0.22f, 0.68f, 0.025f), hdrBrake, unlitShader));
            brakeGlowObjs.Add(MakeGlowPod("BrakeGlowPod_3rd", new Vector3(0f, 2.71f, -6.982f), new Vector3(1.60f, 0.058f, 0.025f), hdrBrake, unlitShader));

            // Rear Pure-White Reverse Backup Lights!
            reverseGlowObjs.Add(MakeGlowPod("ReverseGlowPod_L", new Vector3(-1.16f, 1.20f, -6.982f), new Vector3(0.12f, 0.088f, 0.025f), hdrRev, unlitShader));
            reverseGlowObjs.Add(MakeGlowPod("ReverseGlowPod_R", new Vector3( 1.16f, 1.20f, -6.982f), new Vector3(0.12f, 0.088f, 0.025f), hdrRev, unlitShader));

            // 4. Real URP PointLights budgeted cleanly within URP's 8-additional-lights limit so brake & signal lights NEVER cull!
            leftTurnLights.Add(MakePointLight("IndLight_FL", new Vector3(-1.18f, 1.12f,  6.84f), new Color(1.0f, 0.58f, 0.02f), 4.8f, 6.5f));
            leftTurnLights.Add(MakePointLight("IndLight_RL", new Vector3(-1.18f, 1.22f, -7.12f), new Color(1.0f, 0.58f, 0.02f), 5.5f, 8.0f));
            rightTurnLights.Add(MakePointLight("IndLight_FR", new Vector3( 1.18f, 1.12f,  6.84f), new Color(1.0f, 0.58f, 0.02f), 4.8f, 6.5f));
            rightTurnLights.Add(MakePointLight("IndLight_RR", new Vector3( 1.18f, 1.22f, -7.12f), new Color(1.0f, 0.58f, 0.02f), 5.5f, 8.0f));

            brakeGlowLights.Add(MakePointLight("BrakeLight_Rear", new Vector3(0f, 1.65f, -7.18f), new Color(1.0f, 0.04f, 0.02f), 7.5f, 9.5f));

            reverseGlowLights.Add(MakePointLight("RevLight_Rear", new Vector3(0f, 1.20f, -7.18f), new Color(0.95f, 0.98f, 1.0f), 9.0f, 8.0f));

            // Subtle warm amber side-marker curb glow near lower skirt (separate Left & Right!)
            sideSpillLeft  = MakePointLight("SideSpill_L", new Vector3(-1.70f, 0.48f, 0.4f), new Color(1.0f, 0.52f, 0.06f), 4.2f, 0.85f);
            sideSpillRight = MakePointLight("SideSpill_R", new Vector3( 1.70f, 0.48f, 0.4f), new Color(1.0f, 0.52f, 0.06f), 4.2f, 0.85f);

            // Subtle top roof deco warm-white forehead glow light
            topHaloLight = MakePointLight("TopDecoHalo", new Vector3(0f, 3.68f, 6.20f), new Color(1.0f, 0.94f, 0.80f), 5.0f, 3.5f);

            // Single wide warm interior VIP cabin light (stays inside URP's 8-light budget!)
            cabinInteriorLights.Add(MakePointLight("CabinLight_Center", new Vector3(0f, 3.15f, -0.8f), new Color(1.0f, 0.92f, 0.78f), 11.0f, 4.5f));
        }

        private GameObject MakeGlowPod(string nm, Vector3 localPos, Vector3 localScale, Color col, Shader unlitShader)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = nm;
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var mat = new Material(unlitShader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
            var rend = go.GetComponent<Renderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            go.SetActive(false);
            return go;
        }

        /// <summary>
        /// Splits a combined mesh submesh (e.g. left+right amber turn signals or 3rd-brake + rear roof markers)
        /// into two independent runtime material slots based on bus-local triangle centroid predicate.
        /// </summary>
        private void SplitSubmeshByPredicate(
            string objName, string matContains, System.Func<Vector3, bool> isGroupA,
            List<Material> groupAMats, List<Material> groupBMats)
        {
            Transform target = FindChildDeep(objName);
            if (target == null) return;
            var mf = target.GetComponent<MeshFilter>();
            var mr = target.GetComponent<MeshRenderer>();
            if (mf == null || mf.sharedMesh == null || mr == null) return;

            var origMats = mr.materials;
            int splitIdx = -1;
            for (int i = 0; i < origMats.Length; i++)
            {
                if (origMats[i] != null && origMats[i].name.ToLowerInvariant().Contains(matContains))
                {
                    splitIdx = i;
                    break;
                }
            }
            if (splitIdx < 0 || splitIdx >= mf.sharedMesh.subMeshCount) return;

            Mesh mesh = Instantiate(mf.sharedMesh);
            var verts = mesh.vertices;
            var tris = mesh.GetTriangles(splitIdx);
            var trisA = new List<int>(tris.Length);
            var trisB = new List<int>(tris.Length);
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector3 c = (verts[tris[t]] + verts[tris[t + 1]] + verts[tris[t + 2]]) / 3f;
                Vector3 busLocal = transform.InverseTransformPoint(target.TransformPoint(c));
                if (isGroupA(busLocal))
                {
                    trisA.Add(tris[t]); trisA.Add(tris[t + 1]); trisA.Add(tris[t + 2]);
                }
                else
                {
                    trisB.Add(tris[t]); trisB.Add(tris[t + 1]); trisB.Add(tris[t + 2]);
                }
            }

            if (trisA.Count == 0 || trisB.Count == 0)
            {
                if (trisA.Count > 0) groupAMats.Add(origMats[splitIdx]);
                if (trisB.Count > 0) groupBMats.Add(origMats[splitIdx]);
                return;
            }

            int oldCount = mesh.subMeshCount;
            mesh.subMeshCount = oldCount + 1;
            mesh.SetTriangles(trisA, splitIdx);
            mesh.SetTriangles(trisB, oldCount);
            mf.sharedMesh = mesh;

            var newMats = new Material[oldCount + 1];
            for (int i = 0; i < oldCount; i++) newMats[i] = origMats[i];
            Material matA = new Material(origMats[splitIdx]) { name = origMats[splitIdx].name + "_A" };
            Material matB = new Material(origMats[splitIdx]) { name = origMats[splitIdx].name + "_B" };
            newMats[splitIdx] = matA;
            newMats[oldCount] = matB;
            mr.materials = newMats;

            groupAMats.Add(matA);
            groupBMats.Add(matB);
        }

        private Light MakePointLight(string nm, Vector3 localPos, Color col, float range, float intensity)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>
        /// Builds 4 real-time RenderTexture cameras:
        ///   1) Live Top-Down GPS Navigation Map projected onto Dash_Multimedia_Screen!
        ///   2) Live Rear Reverse/Traffic CCTV projected onto Dash_CCTV_Monitor!
        ///   3) Live Right & Left Wing Mirror Cameras projected onto BOTH the physical 3D white
        ///      cobra-neck mirror housings AND the ETS2 [F2] virtual mirror HUD overlays!
        /// </summary>
        private void SetupLiveScreensAndMirrors()
        {
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");

            // 1. LIVE GPS NAVIGATION MAP CAMERA -> Dash_Multimedia_Screen (10" dashboard display!)
            rtGpsMap = new RenderTexture(384, 288, 16, RenderTextureFormat.ARGB32) { name = "RT_GpsNavMap", filterMode = FilterMode.Bilinear };
            var gpsCamGo = new GameObject("LiveGpsMapCamera");
            gpsCamGo.transform.SetParent(transform, false);
            gpsCamGo.transform.localPosition = new Vector3(0f, 115f, 36f); // Look slightly ahead of bus like real ETS2 GPS!
            gpsCamGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            camGpsMap = gpsCamGo.AddComponent<Camera>();
            camGpsMap.orthographic = true;
            camGpsMap.orthographicSize = 58f;
            camGpsMap.nearClipPlane = 5f;
            camGpsMap.farClipPlane = 240f;
            camGpsMap.targetTexture = rtGpsMap;
            camGpsMap.clearFlags = CameraClearFlags.SolidColor;
            camGpsMap.backgroundColor = new Color(0.08f, 0.14f, 0.20f, 1f);
            camGpsMap.depth = -10;
            camGpsMap.enabled = false; // Manually rendered cleanly at 30 Hz for blazing FPS!

            // High-visibility cyan GPS arrow marker floating cleanly above roof for the top-down GPS camera!
            var arrowGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arrowGo.name = "GpsRoofMarkerArrow";
            DestroyImmediate(arrowGo.GetComponent<Collider>());
            arrowGo.transform.SetParent(transform, false);
            arrowGo.transform.localPosition = new Vector3(0f, 45f, 0f); // High enough to never show in exterior camera, crisp on 115m GPS map!
            arrowGo.transform.localScale = new Vector3(3.6f, 0.5f, 7.2f);
            var arrowMat = new Material(unlitShader) { color = new Color(0.10f, 0.86f, 1.0f, 1f) };
            arrowGo.GetComponent<Renderer>().sharedMaterial = arrowMat;
            gpsArrowTransform = arrowGo.transform;

            // Bind live GPS RenderTexture onto Dash_Multimedia_Screen!
            Transform gpsScreen = FindChildDeep("Dash_Multimedia_Screen");
            if (gpsScreen != null)
            {
                var r = gpsScreen.GetComponent<Renderer>();
                if (r != null)
                {
                    var gpsMat = new Material(unlitShader);
                    gpsMat.mainTexture = rtGpsMap;
                    if (gpsMat.HasProperty("_BaseMap")) gpsMat.SetTexture("_BaseMap", rtGpsMap);
                    if (gpsMat.HasProperty("_BaseColor")) gpsMat.SetColor("_BaseColor", Color.white);
                    r.sharedMaterial = gpsMat;
                }
            }

            // 2. LIVE REAR REVERSE / TRAFFIC CCTV CAMERA -> Dash_CCTV_Monitor (7" right A-pillar screen!)
            rtRearCctv = new RenderTexture(384, 256, 16, RenderTextureFormat.ARGB32) { name = "RT_RearCctv", filterMode = FilterMode.Bilinear };
            var cctvGo = new GameObject("LiveRearCctvCamera");
            cctvGo.transform.SetParent(transform, false);
            cctvGo.transform.localPosition = new Vector3(0f, 3.35f, -7.08f);
            cctvGo.transform.localRotation = Quaternion.Euler(15f, 180f, 0f);
            camRearCctv = cctvGo.AddComponent<Camera>();
            camRearCctv.fieldOfView = 82f;
            camRearCctv.nearClipPlane = 0.2f;
            camRearCctv.farClipPlane = 220f;
            camRearCctv.targetTexture = rtRearCctv;
            camRearCctv.depth = -10;
            camRearCctv.enabled = false;

            Transform cctvScreen = FindChildDeep("Dash_CCTV_Monitor");
            if (cctvScreen != null)
            {
                var r = cctvScreen.GetComponent<Renderer>();
                if (r != null)
                {
                    var cctvMat = new Material(unlitShader);
                    cctvMat.mainTexture = rtRearCctv;
                    if (cctvMat.HasProperty("_BaseMap")) cctvMat.SetTexture("_BaseMap", rtRearCctv);
                    if (cctvMat.HasProperty("_BaseColor")) cctvMat.SetColor("_BaseColor", Color.white);
                    r.sharedMaterial = cctvMat;
                }
            }

            // 3. LIVE LEFT & RIGHT SIDE MIRROR CAMERAS + PHYSICAL 3D MIRROR GLASS ON COBRA MIRRORS!
            rtMirrorR = new RenderTexture(320, 512, 16, RenderTextureFormat.ARGB32) { name = "RT_MirrorR", filterMode = FilterMode.Bilinear };
            rtMirrorL = new RenderTexture(320, 512, 16, RenderTextureFormat.ARGB32) { name = "RT_MirrorL", filterMode = FilterMode.Bilinear };

            camMirrorR = CreateMirrorCamera("LiveMirrorCam_R", new Vector3( 1.62f, 2.58f, 6.42f), Quaternion.Euler(5.5f, 174.0f, 0f), rtMirrorR);
            camMirrorL = CreateMirrorCamera("LiveMirrorCam_L", new Vector3(-1.62f, 2.58f, 6.42f), Quaternion.Euler(5.5f, 186.0f, 0f), rtMirrorL);

            // Physical 3D reflective mirror glass quads bolted directly onto the rear faces of BOTH white cobra mirrors!
            CreatePhysicalMirrorQuad("LiveMirrorGlass_R", new Vector3( 1.592f, 2.58f, 6.665f), Quaternion.Euler(0f, -14f, 0f), rtMirrorR, unlitShader);
            CreatePhysicalMirrorQuad("LiveMirrorGlass_L", new Vector3(-1.592f, 2.58f, 6.665f), Quaternion.Euler(0f,  14f, 0f), rtMirrorL, unlitShader);

            // Render initial frame right away so mirrors/GPS/CCTV are live on Frame 1!
            RenderUtilityCameras();
        }

        private Camera CreateMirrorCamera(string nm, Vector3 localPos, Quaternion localRot, RenderTexture rt)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var c = go.AddComponent<Camera>();
            c.fieldOfView = 44f;
            c.nearClipPlane = 0.25f;
            c.farClipPlane = 240f;
            c.targetTexture = rt;
            c.depth = -10;
            c.enabled = false;
            return c;
        }

        private void CreatePhysicalMirrorQuad(string nm, Vector3 localPos, Quaternion localRot, RenderTexture rt, Shader unlitShader)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = nm;
            DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(transform, false);
            q.transform.localPosition = localPos;
            q.transform.localRotation = localRot;
            // Quad faces -Z (toward driver!), scale.x negative flips UV horizontally for true mirror reflection!
            q.transform.localScale = new Vector3(-0.145f, 0.475f, 1f);
            var mat = new Material(unlitShader);
            mat.mainTexture = rt;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", rt);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            q.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void RenderUtilityCameras()
        {
            if (camMirrorR != null) camMirrorR.Render();
            if (camMirrorL != null) camMirrorL.Render();
            if (camGpsMap != null) camGpsMap.Render();
            if (camRearCctv != null) camRearCctv.Render();
        }

        private Transform FindChildDeep(string targetName)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == targetName) return t;
            return null;
        }

        private void ApplyCameraFov()
        {
            if (mainCam == null) mainCam = Camera.main;
            if (mainCam == null) return;
            mainCam.nearClipPlane = 0.05f;
            mainCam.fieldOfView = cameraMode switch
            {
                0 => 70f, // [1] Commanding Forward-Balanced ETS2 RHD Driver Cockpit
                1 => 56f, // [2] ETS2 Behind-Coach Follow Chase (360 Orbit)
                2 => 58f, // [3] ETS2 Top-Down Overhead Parking / Maneuver Cam
                3 => 66f, // [4] ETS2 Roof-Top Highway Cam
                4 => 62f, // [5] ETS2 Right-Side Lean-Out Window Cam
                5 => 62f, // [6] ETS2 Left-Side Flank / Curb Lean-Out Cam
                6 => 64f, // [7] ETS2 Front Bumper Highway Dashcam
                7 => 46f, // [8] ETS2 Roadside Drive-By Cam (Bus Moving on Road!)
                8 => 64f, // [9] Executive 2+1 VIP Cabin & Bus TVs
                _ => 44f  // [0] Real-Photo Front-Right 3/4 Showcase
            };
            // Hide driver's own seat backrest ONLY when seated inside ETS2 Cockpit POV (prevents headrest clipping!)
            if (driverSeatMeshObj != null) driverSeatMeshObj.SetActive(cameraMode != 0);
        }

        private void ApplyTimeOfDayPreset()
        {
            if (mainCam == null) mainCam = Camera.main;
            if (lightingPreset == 0) // Bright Kenyan Daylight
            {
                if (sceneSunLight != null)
                {
                    sceneSunLight.intensity = 2.1f;
                    sceneSunLight.color = new Color(1.0f, 0.975f, 0.93f);
                    sceneSunLight.transform.rotation = Quaternion.Euler(44f, -34f, 0f);
                }
                if (mainCam != null) mainCam.clearFlags = CameraClearFlags.Skybox;
                RenderSettings.ambientIntensity = 1.0f;
                RenderSettings.ambientSkyColor = defaultAmbientSky;
                RenderSettings.fogColor = new Color(0.72f, 0.80f, 0.88f);
            }
            else if (lightingPreset == 1) // Warm Rift Valley Golden Sunset
            {
                if (sceneSunLight != null)
                {
                    sceneSunLight.intensity = 1.05f;
                    sceneSunLight.color = new Color(1.0f, 0.56f, 0.28f);
                    sceneSunLight.transform.rotation = Quaternion.Euler(10f, -65f, 0f);
                }
                if (mainCam != null)
                {
                    mainCam.clearFlags = CameraClearFlags.SolidColor;
                    mainCam.backgroundColor = new Color(0.42f, 0.22f, 0.16f, 1f);
                }
                RenderSettings.ambientIntensity = 0.45f;
                RenderSettings.ambientSkyColor = new Color(0.38f, 0.22f, 0.20f);
                RenderSettings.fogColor = new Color(0.45f, 0.26f, 0.20f);
            }
            else // Kenyan Highway Night (Headlights, Side Markers, Top Deco & VIP Cabin shine!)
            {
                if (sceneSunLight != null)
                {
                    sceneSunLight.intensity = 0.08f;
                    sceneSunLight.color = new Color(0.24f, 0.36f, 0.68f);
                    sceneSunLight.transform.rotation = Quaternion.Euler(35f, 120f, 0f);
                }
                if (mainCam != null)
                {
                    mainCam.clearFlags = CameraClearFlags.SolidColor;
                    mainCam.backgroundColor = new Color(0.015f, 0.025f, 0.058f, 1f);
                }
                RenderSettings.ambientIntensity = 0.16f;
                RenderSettings.ambientSkyColor = new Color(0.04f, 0.06f, 0.13f);
                RenderSettings.fogColor = new Color(0.018f, 0.028f, 0.060f);
            }
        }

        private void ApplyAllCoachLights()
        {
            bool parkOn  = bus != null && bus.ParkingLightsOn;
            bool headOn  = bus != null && bus.HeadlightsOn;
            bool braking = bus != null && bus.BrakeLightsActive;
            bool revOn   = bus != null && bus.ReverseLightsActive;
            bool cabinOn = bus != null && bus.CabinLightsOn;
            bool blink   = bus != null && bus.BlinkPhaseOn;
            bool leftSig = bus != null && bus.LeftIndicatorActive && blink;
            bool rightSig = bus != null && bus.RightIndicatorActive && blink;
            bool hazBlink = bus != null && bus.HazardsActive && blink;

            Color amberEmit = new Color(1.00f, 0.48f, 0.02f);
            Color amberBaseOn = new Color(1.00f, 0.58f, 0.04f);
            Color amberBaseOff = new Color(0.28f, 0.11f, 0.01f);

            // 1. INDEPENDENT LEFT [Q], RIGHT [E] & 4-WAY HAZARD [Z] TURN INDICATORS (Front, Rear, Side Markers & Cockpit LEDs!)
            SetLampMatList(turnLeftMats,  amberEmit, leftSig  ? 9.0f : 0.0f, leftSig  ? amberBaseOn : amberBaseOff);
            SetLampMatList(turnRightMats, amberEmit, rightSig ? 9.0f : 0.0f, rightSig ? amberBaseOn : amberBaseOff);
            SetActiveList(leftTurnGlowObjs, leftSig);
            SetActiveList(rightTurnGlowObjs, rightSig);
            SetLightEnabledList(leftTurnLights, leftSig);
            SetLightEnabledList(rightTurnLights, rightSig);
            SetLampMatList(dashHazardMats, new Color(1.0f, 0.08f, 0.04f), hazBlink ? 7.0f : (parkOn ? 1.0f : 0.1f),
                hazBlink ? new Color(1.0f, 0.12f, 0.06f) : new Color(0.45f, 0.04f, 0.02f));

            // 2. SIDE MARKER RUNNING LIGHTS [G] (also blink brightly in sync with Left / Right / Hazard signals!)
            bool leftSideLit  = leftSig  || ((sideLightsOn || parkOn) && !(bus != null && bus.LeftIndicatorActive));
            bool rightSideLit = rightSig || ((sideLightsOn || parkOn) && !(bus != null && bus.RightIndicatorActive));
            SetLampMatList(sideMarkerLeftMats,  amberEmit, leftSig  ? 8.5f : (leftSideLit  ? 5.0f : 0.0f), leftSideLit  ? amberBaseOn : amberBaseOff);
            SetLampMatList(sideMarkerRightMats, amberEmit, rightSig ? 8.5f : (rightSideLit ? 5.0f : 0.0f), rightSideLit ? amberBaseOn : amberBaseOff);
            if (sideSpillLeft != null)  { sideSpillLeft.enabled  = leftSideLit;  sideSpillLeft.intensity  = leftSig  ? 2.2f : 0.85f; }
            if (sideSpillRight != null) { sideSpillRight.enabled = rightSideLit; sideSpillRight.intensity = rightSig ? 2.2f : 0.85f; }

            // 3. TOP ROOF DECO & CLEARANCE LIGHTS [T] + REAR ROOF RED MARKERS
            bool topActive = topLightsOn || parkOn;
            SetLampMatList(topDecoWhiteMats, new Color(0.95f, 0.98f, 1.0f), topLightsOn ? 7.0f : (parkOn ? 3.0f : 0.0f),
                topActive ? new Color(1f, 0.98f, 0.94f) : new Color(0.28f, 0.30f, 0.32f));
            SetLampMatList(topDecoAmberMats, amberEmit, topActive ? 6.0f : 0.0f, topActive ? amberBaseOn : amberBaseOff);
            SetLampMatList(rearRoofRedMats, new Color(1.0f, 0.04f, 0.02f), topActive ? 5.0f : 0.0f,
                topActive ? new Color(0.95f, 0.06f, 0.03f) : new Color(0.20f, 0.02f, 0.02f));
            if (topHaloLight != null) topHaloLight.enabled = topLightsOn;

            // 4. ETS2 3-STAGE HEADLIGHTS / PARKING LIGHTS [L], BRAKE LIGHTS & HIGH-MOUNT 3RD BRAKE STRIP!
            SetLampMatList(headlightLensMats, new Color(0.95f, 0.98f, 1.0f), headOn ? 8.0f : (parkOn ? 1.8f : 0.0f),
                headOn ? Color.white : (parkOn ? new Color(0.75f, 0.82f, 0.92f) : new Color(0.32f, 0.35f, 0.38f)));
            SetLampMatList(drlMats, new Color(0.95f, 0.98f, 1.0f), headOn ? 6.5f : (parkOn ? 4.8f : 1.0f),
                parkOn ? Color.white : new Color(0.65f, 0.72f, 0.80f));

            Color redEmit = new Color(1.0f, 0.04f, 0.02f);
            SetLampMatList(tailParkMats, redEmit, braking ? 9.5f : (parkOn ? 2.8f : 0.0f),
                braking ? new Color(1.0f, 0.08f, 0.04f) : (parkOn ? new Color(0.65f, 0.03f, 0.02f) : new Color(0.16f, 0.01f, 0.01f)));
            SetLampMatList(thirdBrakeMats, redEmit, braking ? 10.0f : 0.0f,
                braking ? new Color(1.0f, 0.06f, 0.03f) : new Color(0.16f, 0.01f, 0.01f));
            SetActiveList(parkTailGlowObjs, parkOn && !braking);
            SetActiveList(brakeGlowObjs, braking);
            for (int i = 0; i < brakeGlowLights.Count; i++)
            {
                var bl = brakeGlowLights[i];
                if (bl == null) continue;
                bl.enabled = braking || parkOn;
                bl.intensity = braking ? 9.5f : 2.2f;
            }

            // 5. REAR REVERSE BACKUP LIGHTS (Automatic in Reverse gear [R]!)
            SetLampMatList(reverseLightMats, new Color(0.96f, 0.98f, 1.0f), revOn ? 9.0f : 0.0f,
                revOn ? Color.white : new Color(0.42f, 0.45f, 0.48f));
            SetActiveList(reverseGlowObjs, revOn);
            SetLightEnabledList(reverseGlowLights, revOn);

            // 6. INTERIOR CABIN VIP LIGHTS [I]
            SetLampMatList(cabinLedMats, new Color(1.0f, 0.88f, 0.58f), cabinOn ? 4.2f : 0.0f,
                cabinOn ? new Color(1.0f, 0.92f, 0.70f) : new Color(0.28f, 0.25f, 0.22f));
            foreach (var cl in cabinInteriorLights) if (cl != null) cl.enabled = cabinOn;
        }

        private static void SetLampMatList(List<Material> list, Color emitCol, float intensity, Color baseCol)
        {
            Color finalEmit = emitCol * intensity;
            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                if (m == null) continue;
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", finalEmit);
                if (m.HasProperty("_EmissiveFactor")) m.SetColor("_EmissiveFactor", finalEmit);
                if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", finalEmit);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
                if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", baseCol);
            }
        }

        private static void SetActiveList(List<GameObject> list, bool active)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].activeSelf != active) list[i].SetActive(active);
        }

        private static void SetLightEnabledList(List<Light> list, bool on)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null) list[i].enabled = on;
        }

        private void FixedUpdate()
        {
            if (bus == null || bus.busRigidbody == null) return;
            float fdt = Time.fixedDeltaTime;
            if (fdt <= 0.0001f) return;

            Vector3 vel = bus.busRigidbody.linearVelocity;
            Vector3 accelWorld = (vel - prevVelocity) / fdt;
            prevVelocity = vel;

            float rawFwd = Mathf.Clamp(Vector3.Dot(accelWorld, transform.forward), -6f, 6f);
            float rawLat = Mathf.Clamp(Vector3.Dot(accelWorld, transform.right), -6f, 6f);
            float alpha = 1f - Mathf.Exp(-3.8f * fdt);
            filteredFwdAccel = Mathf.Lerp(filteredFwdAccel, rawFwd, alpha);
            filteredLatAccel = Mathf.Lerp(filteredLatAccel, rawLat, alpha);
            filteredVertVel  = Mathf.Lerp(filteredVertVel, Mathf.Clamp(vel.y, -2f, 2f), alpha);
        }

        private void Update()
        {
            if (bus == null) return;
            if (brakeGlowObjs.Count == 0) SetupCoachLightingRig();
            if (rtGpsMap == null) SetupLiveScreensAndMirrors();
            if (driverSeatMeshObj == null)
            {
                var st = FindChildDeep("Coach_Luxury_DriverSeat");
                if (st != null) { driverSeatMeshObj = st.gameObject; driverSeatMeshObj.SetActive(cameraMode != 0); }
            }
            HandleExtraKeys();
            AnimateCockpitAndRig();
            ApplyAllCoachLights();
        }

        private void HandleExtraKeys()
        {
            bool camNext = false, recenter = false, toggleBar = false, drvDoorKey = false;
            bool sideLKey = false, topLKey = false, mirrorHudKey = false, advisorKey = false, todKey = false, lookToggleKey = false;
            int directCam = -1;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                camNext = kb.cKey.wasPressedThisFrame;
                recenter = kb.vKey.wasPressedThisFrame;
                toggleBar = kb.f1Key.wasPressedThisFrame;
                mirrorHudKey = kb.f2Key.wasPressedThisFrame;
                advisorKey = kb.f3Key.wasPressedThisFrame;
                lookToggleKey = kb.tabKey.wasPressedThisFrame;
                drvDoorKey = kb.fKey.wasPressedThisFrame;
                sideLKey = kb.gKey.wasPressedThisFrame;
                topLKey = kb.tKey.wasPressedThisFrame;
                todKey = kb.bKey.wasPressedThisFrame;
                if (kb.digit1Key.wasPressedThisFrame) directCam = 0;
                else if (kb.digit2Key.wasPressedThisFrame) directCam = 1;
                else if (kb.digit3Key.wasPressedThisFrame) directCam = 2;
                else if (kb.digit4Key.wasPressedThisFrame) directCam = 3;
                else if (kb.digit5Key.wasPressedThisFrame) directCam = 4;
                else if (kb.digit6Key.wasPressedThisFrame) directCam = 5;
                else if (kb.digit7Key.wasPressedThisFrame) directCam = 6;
                else if (kb.digit8Key.wasPressedThisFrame) directCam = 7;
                else if (kb.digit9Key.wasPressedThisFrame) directCam = 8;
                else if (kb.digit0Key.wasPressedThisFrame) directCam = 9;
            }
#else
            camNext = Input.GetKeyDown(KeyCode.C);
            recenter = Input.GetKeyDown(KeyCode.V);
            toggleBar = Input.GetKeyDown(KeyCode.F1);
            mirrorHudKey = Input.GetKeyDown(KeyCode.F2);
            advisorKey = Input.GetKeyDown(KeyCode.F3);
            lookToggleKey = Input.GetKeyDown(KeyCode.Tab);
            drvDoorKey = Input.GetKeyDown(KeyCode.F);
            sideLKey = Input.GetKeyDown(KeyCode.G);
            topLKey = Input.GetKeyDown(KeyCode.T);
            todKey = Input.GetKeyDown(KeyCode.B);
            if (Input.GetKeyDown(KeyCode.Alpha1)) directCam = 0;
            else if (Input.GetKeyDown(KeyCode.Alpha2)) directCam = 1;
            else if (Input.GetKeyDown(KeyCode.Alpha3)) directCam = 2;
            else if (Input.GetKeyDown(KeyCode.Alpha4)) directCam = 3;
            else if (Input.GetKeyDown(KeyCode.Alpha5)) directCam = 4;
            else if (Input.GetKeyDown(KeyCode.Alpha6)) directCam = 5;
            else if (Input.GetKeyDown(KeyCode.Alpha7)) directCam = 6;
            else if (Input.GetKeyDown(KeyCode.Alpha8)) directCam = 7;
            else if (Input.GetKeyDown(KeyCode.Alpha9)) directCam = 8;
            else if (Input.GetKeyDown(KeyCode.Alpha0)) directCam = 9;
#endif

            if (directCam >= 0) SetCameraMode(directCam);
            else if (camNext) SetCameraMode(cameraMode + 1);
            if (recenter) { lookYaw = 0f; lookPitch = 0f; orbitYaw = 0f; orbitPitch = 11f; }
            if (toggleBar) showControlBar = !showControlBar;
            if (lookToggleKey) ets2MouseLook = !ets2MouseLook;
            if (mirrorHudKey) ToggleMirrorHud();
            if (advisorKey) ToggleRouteAdvisor();
            if (drvDoorKey) ToggleDriverDoor();
            if (sideLKey) ToggleSideLights();
            if (topLKey) ToggleTopLights();
            if (todKey) CycleLightingTime();
        }

        private void AnimateCockpitAndRig()
        {
            float dt = Time.deltaTime;
            smoothSpeed = Mathf.Lerp(smoothSpeed, bus.CurrentSpeedKmh, dt * 8f);
            smoothRpm = Mathf.Lerp(smoothRpm, bus.EngineRpm, dt * 9f);

            // 1. TRUE FLAT-PLANE SCANIA STEERING WHEEL (+/-540 deg = 1.5 turns lock-to-lock around tilted column local Y axis!)
            //    SteeringWheel_Pivot is pre-tilted -36 deg around X, so local Y IS the exact steering shaft axis!
            if (steeringWheelPivot != null)
            {
                float targetWheelDeg = bus.SmoothedSteer * 540f;
                smoothWheelAngle = Mathf.Lerp(smoothWheelAngle, targetWheelDeg, dt * 11f);
                steeringWheelPivot.localRotation = steerBaseRot * Quaternion.Euler(0f, smoothWheelAngle, 0f);
            }

            // 2. Live 3D Crimson Speedometer (0..140 km/h) & RPM (0..3000) calibrated clockwise (+122 deg = 0 -> -122 deg = max)
            if (speedNeedlePivot != null)
            {
                float spdT = Mathf.Clamp01(smoothSpeed / 140f);
                speedNeedlePivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(122f, -122f, spdT));
            }
            if (rpmNeedlePivot != null)
            {
                float rpmT = Mathf.Clamp01(smoothRpm / 3000f);
                rpmNeedlePivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(122f, -122f, rpmT));
            }

            // 3. Pneumatic Park Brake Lever [P]
            parkAnim = Mathf.MoveTowards(parkAnim, bus.ParkingBrakeOn ? 1f : 0f, dt * 5f);
            if (parkBrakeLeverPivot != null)
                parkBrakeLeverPivot.localRotation = parkBrakeBaseRot * Quaternion.Euler(-parkAnim * 38f, 0f, 0f);

            // 4. Accelerator & Brake Pedals
            float thr01 = Mathf.Clamp01(bus.ThrottleInput);
            float brk01 = bus.IsBraking ? 1f : Mathf.Clamp01(-bus.ThrottleInput);
            if (pedalAccelerator != null) pedalAccelerator.localRotation = accelBaseRot * Quaternion.Euler(thr01 * 22f, 0f, 0f);
            if (pedalBrake != null) pedalBrake.localRotation = brakeBaseRot * Quaternion.Euler(brk01 * 24f, 0f, 0f);

            // 5. Curbside Passenger Plug-Door [O]
            passDoorAnim = Mathf.MoveTowards(passDoorAnim, bus.DoorOpen ? 1f : 0f, dt * 2.2f);
            if (passengerDoorPivot != null)
            {
                float outS = Mathf.Sin(Mathf.Clamp01(passDoorAnim * 1.4f) * Mathf.PI * 0.5f);
                float slideF = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((passDoorAnim - 0.15f) / 0.85f));
                passengerDoorPivot.localPosition = passDoorBasePos + new Vector3(-0.22f * outS, 0f, 0.72f * slideF);
                passengerDoorPivot.localRotation = passDoorBaseRot * Quaternion.Euler(0f, -12f * outS, 0f);
            }

            // 6. Right-Hand Driver Door [F]
            drvDoorAnim = Mathf.MoveTowards(drvDoorAnim, driverDoorOpen ? 1f : 0f, dt * 2.4f);
            if (driverDoorPivot != null)
                driverDoorPivot.localRotation = drvDoorBaseRot * Quaternion.Euler(0f, -72f * Mathf.SmoothStep(0f, 1f, drvDoorAnim), 0f);

            // 7. All 6 Under-Floor Luggage Bay Doors [Y] (lift 88 deg cleanly OUTWARD & UPWARD!)
            lugAnim = Mathf.MoveTowards(lugAnim, bus.LuggageOpen ? 1f : 0f, dt * 2.1f);
            float lugE = Mathf.SmoothStep(0f, 1f, lugAnim);
            if (luggageRightPivots != null && lugRBaseRots != null)
                for (int i = 0; i < luggageRightPivots.Length; i++)
                    if (luggageRightPivots[i] != null)
                        luggageRightPivots[i].localRotation = lugRBaseRots[i] * Quaternion.Euler(0f, 0f, 88f * lugE);
            if (luggageLeftPivots != null && lugLBaseRots != null)
                for (int i = 0; i < luggageLeftPivots.Length; i++)
                    if (luggageLeftPivots[i] != null)
                        luggageLeftPivots[i].localRotation = lugLBaseRots[i] * Quaternion.Euler(0f, 0f, -88f * lugE);

            // 8. REAL MARCOPOLO G7 LOW-PARKED BUTTERFLY PANTOGRAPH WIPERS [K]!
            //    Rotates flat along the curved windshield glass normal WiperGlassNormal:
            //    OFF -> tucked low & out of driver sightline (+-64 deg)
            //    ON  -> smooth wide butterfly sweep across glass (+-64 deg <-> -+10 deg) without ever crossing!
            wiperBlend = Mathf.MoveTowards(wiperBlend, bus.WipersOn ? 1f : 0f, dt * 3.0f);
            if (bus.WipersOn) wiperPhase += dt * 3.6f;
            else wiperPhase = Mathf.MoveTowards(wiperPhase, 0f, dt * 4.5f);

            float sweep01 = 0.5f - 0.5f * Mathf.Cos(wiperPhase); // 0 (parked neatly along bottom brow) -> 1 (sweep to center mullion) -> 0
            float wipeDegR = Mathf.Lerp(-66f,  4f, sweep01 * wiperBlend);
            float wipeDegL = Mathf.Lerp( 66f, -4f, sweep01 * wiperBlend);
            if (wiperRight != null) wiperRight.localRotation = wiperRBaseRot * Quaternion.AngleAxis(wipeDegR, WiperGlassNormal);
            if (wiperLeft != null)  wiperLeft.localRotation  = wiperLBaseRot * Quaternion.AngleAxis(wipeDegL, WiperGlassNormal);

            // 9. ETS2 Plush Soft Pneumatic Air-Ride Driver Seat Physics (velvet coach spring, zero fast vibration!)
            if (bus.busRigidbody != null && dt > 0.0001f)
            {
                float speed01 = Mathf.Clamp01(bus.CurrentSpeedKmh / 100f);
                float seatAlpha = 1f - Mathf.Exp(-4.2f * dt);
                float lookAlpha = 1f - Mathf.Exp(-4.5f * dt);

                // Smooth pneumatic airbag cushion echoing the chassis's soft ~1 Hz suspension float!
                float targetSeatY = Mathf.Clamp(-filteredVertVel * 0.018f, -0.020f, 0.020f);
                seatBounceY = Mathf.Lerp(seatBounceY, targetSeatY, seatAlpha);

                // Plush braking nose-dip / diesel launch squat + soft corner roll + natural look-into-turn!
                float targetPitch = Mathf.Clamp(-filteredFwdAccel * 0.44f, -2.2f, 2.2f);
                float targetRoll  = Mathf.Clamp(-filteredLatAccel * 0.46f, -2.4f, 2.4f);
                seatPitchNod = Mathf.Lerp(seatPitchNod, targetPitch, seatAlpha);
                seatRollLean = Mathf.Lerp(seatRollLean, targetRoll, seatAlpha);
                steerLookYaw = Mathf.Lerp(steerLookYaw, bus.SmoothedSteer * (5.0f + speed01 * 2.5f), lookAlpha);
            }
        }

        private void LateUpdate()
        {
            if (mainCam == null) mainCam = Camera.main;
            if (mainCam == null) return;

            bool rmb = false, lmb = false, rmbDown = false;
            Vector2 delta = Vector2.zero;
            Vector2 mousePos = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float scroll = 0f;
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null)
            {
                rmb = mouse.rightButton.isPressed;
                rmbDown = mouse.rightButton.wasPressedThisFrame;
                lmb = mouse.leftButton.isPressed;
                delta = mouse.delta.ReadValue();
                mousePos = mouse.position.ReadValue();
                scroll = mouse.scroll.ReadValue().y * 0.004f;
            }
#else
            rmb = Input.GetMouseButton(1);
            rmbDown = Input.GetMouseButtonDown(1);
            lmb = Input.GetMouseButton(0);
            delta = new Vector2(Input.GetAxis("Mouse X") * 12f, Input.GetAxis("Mouse Y") * 12f);
            mousePos = Input.mousePosition;
            scroll = Input.GetAxis("Mouse ScrollWheel") * 4f;
#endif
            // Direct ETS2 mouse & laptop touchpad look whenever pointer is inside viewport & above the bottom HUD bar!
            bool pointerInView = mousePos.x >= 0f && mousePos.x <= Screen.width && mousePos.y > (showControlBar ? 46f : 0f) && mousePos.y <= Screen.height;
            bool validDelta = Time.frameCount > 4 && delta.sqrMagnitude < 4000f;
            bool freeLookActive = validDelta && ((ets2MouseLook && pointerInView && !lmb) || rmb);
            if (rmbDown && cameraMode != 1) { lookYaw = 0f; lookPitch = 0f; }

            if (!chaseHeadingInit)
            {
                chaseHeadingYaw = transform.eulerAngles.y;
                chaseHeadingInit = true;
            }
            chaseHeadingYaw = Mathf.SmoothDampAngle(chaseHeadingYaw, transform.eulerAngles.y, ref chaseYawVel, 0.22f);

            if (cameraMode == 0 && cockpitCameraAnchor != null)
            {
                // [1] Commanding Forward-Balanced ETS2 RHD Driver Cockpit (mouse/touchpad look left/right like ETS2!)
                if (freeLookActive)
                {
                    float sensX = rmb ? 0.24f : 0.16f;
                    float sensY = rmb ? 0.16f : 0.10f;
                    lookYaw = Mathf.Clamp(lookYaw + delta.x * sensX, -110f, 110f);
                    lookPitch = Mathf.Clamp(lookPitch - delta.y * sensY, -24f, 22f);
                }
                Vector3 airOffset = transform.up * seatBounceY;
                mainCam.transform.position = cockpitCameraAnchor.position + airOffset;
                mainCam.transform.rotation = cockpitCameraAnchor.rotation
                    * Quaternion.Euler(lookPitch + seatPitchNod, lookYaw + steerLookYaw, seatRollLean);
            }
            else if (cameraMode == 1)
            {
                // [2] Official ETS2 Behind-Coach Follow Chase Cam (locked to interpolated coach = ZERO jitter + 360 orbit!)
                if (rmb || lmb || (ets2MouseLook && pointerInView && Mathf.Abs(delta.x) + Mathf.Abs(delta.y) > 0.01f))
                {
                    float sens = (rmb || lmb) ? 0.30f : 0.18f;
                    orbitYaw += delta.x * sens;
                    orbitPitch = Mathf.Clamp(orbitPitch - delta.y * (sens * 0.72f), -4f, 52f);
                }
                orbitDist = Mathf.Clamp(orbitDist - scroll * 2.5f, 9.0f, 26.0f);
                Quaternion q = Quaternion.Euler(orbitPitch, chaseHeadingYaw + orbitYaw, 0f);
                Vector3 pivot = transform.position + Vector3.up * 2.25f;
                Vector3 desired = pivot - (q * Vector3.forward) * orbitDist;
                desired.y = Mathf.Max(0.85f, desired.y);
                mainCam.transform.position = desired;
                mainCam.transform.LookAt(pivot + (Quaternion.Euler(0f, chaseHeadingYaw, 0f) * Vector3.forward) * 2.5f);
            }
            else if (cameraMode == 2)
            {
                // [3] Official ETS2 Top-Down Overhead Parking / Terminal Maneuver Cam
                Quaternion hq = Quaternion.Euler(0f, chaseHeadingYaw, 0f);
                mainCam.transform.position = transform.position + hq * new Vector3(0f, 19.5f, -5.5f);
                mainCam.transform.LookAt(transform.position + hq * new Vector3(0f, 1.0f, 0.5f));
            }
            else if (cameraMode == 3)
            {
                // [4] Official ETS2 Roof-Top Highway Cam
                mainCam.transform.position = transform.TransformPoint(new Vector3(0f, 4.18f, 4.4f));
                mainCam.transform.rotation = transform.rotation * Quaternion.Euler(7.5f, 0f, 0f);
            }
            else if (cameraMode == 4)
            {
                // [5] Official ETS2 Right-Side Lean-Out Driver Window Reversing Cam (looks back along right flank & wheels!)
                if (freeLookActive)
                {
                    lookYaw = Mathf.Clamp(lookYaw + delta.x * 0.18f, -55f, 55f);
                    lookPitch = Mathf.Clamp(lookPitch - delta.y * 0.12f, -20f, 20f);
                }
                mainCam.transform.position = transform.TransformPoint(new Vector3(1.62f, 2.22f, 5.10f));
                mainCam.transform.rotation = transform.rotation * Quaternion.Euler(9.5f + lookPitch, 173.5f + lookYaw, 0f);
            }
            else if (cameraMode == 5)
            {
                // [6] NEW ETS2 Left-Side Passenger Flank / Curb Lean-Out Cam (looks back along left flank, door & rear dual wheels!)
                if (freeLookActive)
                {
                    lookYaw = Mathf.Clamp(lookYaw + delta.x * 0.18f, -55f, 55f);
                    lookPitch = Mathf.Clamp(lookPitch - delta.y * 0.12f, -20f, 20f);
                }
                mainCam.transform.position = transform.TransformPoint(new Vector3(-1.62f, 2.22f, 5.10f));
                mainCam.transform.rotation = transform.rotation * Quaternion.Euler(9.5f + lookPitch, 186.5f + lookYaw, 0f);
            }
            else if (cameraMode == 6)
            {
                // [7] Official ETS2 Front Bumper Highway Dashcam (right above KDL 166V)
                mainCam.transform.position = transform.TransformPoint(new Vector3(0f, 1.12f, 7.12f));
                mainCam.transform.rotation = transform.rotation * Quaternion.Euler(2.0f, 0f, 0f);
            }
            else if (cameraMode == 7)
            {
                // [8] NEW Official ETS2 Roadside Drive-By Cam (watches your coach springing & moving past on the road!)
                if (!driveByInitialized) PlaceDriveByTripodAhead();
                Vector3 toBus = transform.position - driveByWorldPos;
                float along = Vector3.Dot(toBus, transform.forward);
                if (along > 32f || toBus.magnitude > 95f)
                {
                    PlaceDriveByTripodAhead();
                }
                mainCam.transform.position = driveByWorldPos;
                Vector3 focusTarget = transform.position + Vector3.up * 1.85f;
                mainCam.transform.LookAt(focusTarget);
                float dist = Vector3.Distance(driveByWorldPos, focusTarget);
                mainCam.fieldOfView = Mathf.Clamp(Mathf.Lerp(54f, 36f, Mathf.InverseLerp(10f, 52f, dist)), 36f, 54f);
            }
            else if (cameraMode == 8 && cabinCameraAnchor != null)
            {
                // [9] Executive 2+1 VIP Passenger Cabin & Bus TVs Cam
                if (freeLookActive)
                {
                    lookYaw = Mathf.Clamp(lookYaw + delta.x * 0.18f, -95f, 95f);
                    lookPitch = Mathf.Clamp(lookPitch - delta.y * 0.12f, -25f, 25f);
                }
                mainCam.transform.position = cabinCameraAnchor.position;
                mainCam.transform.rotation = cabinCameraAnchor.rotation * Quaternion.Euler(lookPitch, lookYaw, 0f);
            }
            else if (frontShowcaseAnchor != null)
            {
                // [0] Real-Photo Front-Right 3/4 Highway Showcase Cam
                mainCam.transform.position = frontShowcaseAnchor.position;
                mainCam.transform.LookAt(transform.TransformPoint(new Vector3(0f, 1.85f, 0.2f)));
            }

            // Render live Mirrors, GPS Map & Rear CCTV in LateUpdate (in phase with interpolated bus transform = zero mirror jitter!)
            rtFrameSkip++;
            if (rtFrameSkip % 2 == 0)
            {
                RenderUtilityCameras();
            }
        }

        private void EnsureStyles()
        {
            if (panelStyle != null && btnAmberStyle != null && texBorder != null && mirrorTitleStyle != null) return;
            texBg = MakeTex(new Color(0.04f, 0.07f, 0.12f, 0.84f));
            texOff = MakeTex(new Color(0.11f, 0.15f, 0.22f, 0.90f));
            texOn = MakeTex(new Color(0.08f, 0.50f, 0.30f, 0.95f));
            texAmber = MakeTex(new Color(0.84f, 0.44f, 0.06f, 0.96f));
            texWarn = MakeTex(new Color(0.82f, 0.20f, 0.10f, 0.95f));
            texBorder = MakeTex(new Color(0.07f, 0.09f, 0.13f, 0.92f));

            panelStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 12, richText = true, padding = new RectOffset(10, 10, 6, 6) };
            panelStyle.normal.background = texBg;
            panelStyle.normal.textColor = Color.white;

            mirrorTitleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 10, fontStyle = FontStyle.Bold };
            mirrorTitleStyle.normal.textColor = new Color(0.75f, 0.88f, 1f);

            btnOffStyle = MakeBtn(texOff, new Color(0.90f, 0.94f, 0.99f));
            btnOnStyle = MakeBtn(texOn, Color.white);
            btnAmberStyle = MakeBtn(texAmber, Color.white);
            btnWarnStyle = MakeBtn(texWarn, Color.white);
        }

        private static GUIStyle MakeBtn(Texture2D bg, Color txt)
        {
            var s = new GUIStyle(GUI.skin.button) { fontSize = 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            s.normal.background = s.hover.background = s.active.background = bg;
            s.normal.textColor = txt; s.hover.textColor = s.active.textColor = Color.white;
            return s;
        }

        private static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.SetPixels(new[] { c, c, c, c }); t.Apply(); return t;
        }

        private void DrawEts2WingMirror(Rect frame, string label, RenderTexture rt)
        {
            if (rt == null) return;
            GUI.DrawTexture(frame, texBorder);
            Rect inner = new Rect(frame.x + 4f, frame.y + 18f, frame.width - 8f, frame.height - 22f);
            // Horizontally mirrored UV (1 -> 0) so reflection behaves just like a real glass coach mirror!
            GUI.DrawTextureWithTexCoords(inner, rt, new Rect(1f, 0f, -1f, 1f));
            GUI.Label(new Rect(frame.x, frame.y + 1f, frame.width, 16f), label, mirrorTitleStyle);
        }

        private void OnGUI()
        {
            if (bus == null) return;
            EnsureStyles();

            // ETS2 [F2] Live Left & Right Side Wing Mirror Overlays (shown in Cockpit view!)
            if (cameraMode == 0 && showEts2MirrorHud)
            {
                float mw = Mathf.Clamp(Screen.width * 0.115f, 128f, 172f);
                float mh = mw * 1.52f;
                DrawEts2WingMirror(new Rect(12f, 64f, mw, mh), "LEFT MIRROR [F2]", rtMirrorL);
                DrawEts2WingMirror(new Rect(Screen.width - mw - 12f, 64f, mw, mh), "RIGHT MIRROR [F2]", rtMirrorR);
            }

            string camLabel = cameraMode switch
            {
                0 => "[1] ETS2 RHD Cockpit",
                1 => "[2] ETS2 Chase Orbit",
                2 => "[3] ETS2 Top-Down Park",
                3 => "[4] ETS2 Roof Highway",
                4 => "[5] ETS2 Right-Side Lean",
                5 => "[6] ETS2 Left-Side Flank",
                6 => "[7] ETS2 Bumper Dashcam",
                7 => "[8] ETS2 Roadside Drive-By",
                8 => "[9] VIP 2+1 Cabin",
                _ => "[0] Front 3/4 Showcase"
            };
            string todLabel = lightingPreset == 0 ? "DAY" : (lightingPreset == 1 ? "SUNSET" : "NIGHT");
            string ltLabel = bus.LightStage == 0 ? "OFF" : (bus.LightStage == 1 ? "PARK" : "HEAD");
            string info =
                $"<b>ENA COACH • MARCOPOLO G7 (KDL 166V • SCANIA K410 6x2)</b>  |  Cam [C / 1-0]: <color=#FFD24A><b>{camLabel}</b></color>  |  Sky: <b>{todLabel}</b>\n" +
                $"W/S Drive • A/D Steer • Mouse/Touchpad Look • [V]/RMB Center • [Q/E/Z] Signals • [L] Lights({ltLabel}) • [TAB] Look";
            GUI.Box(new Rect(12f, 10f, Mathf.Min(Screen.width - 24f, 790f), 44f), info, panelStyle);

            // OFFICIAL ETS2 BOTTOM-RIGHT ROUTE ADVISOR / TELEMETRY PANEL ([F3] toggle)!
            if (showRouteAdvisor)
            {
                float rw = 304f, rh = 114f;
                float rx = Screen.width - rw - 12f;
                float ry = Screen.height - rh - (showControlBar ? 38f : 12f);
                string sigL = (bus.LeftIndicatorActive && bus.BlinkPhaseOn) ? "<color=#36FF6E><b>◄</b></color>" : "<color=#465060>◄</color>";
                string sigR = (bus.RightIndicatorActive && bus.BlinkPhaseOn) ? "<color=#36FF6E><b>►</b></color>" : "<color=#465060>►</color>";
                string ccTag = bus.CruiseControlOn ? $"  <color=#42FF7A>CC {bus.CruiseTargetKmh:0}</color>" : "";
                string retTag = bus.RetarderStage > 0 ? $"  <color=#FF9922>RET-{bus.RetarderStage}</color>" : "";
                string brkTag = bus.BrakeLightsActive ? "  <color=#FF4433><b>BRK</b></color>" : "";
                string prkTag = bus.ParkingBrakeOn ? "  <color=#FF4433><b>[P]</b></color>" : "";
                string advisorTxt =
                    $"<size=11><color=#88B4E0><b>ETS2 ROUTE ADVISOR • NAIROBI → KISUMU</b></color></size>\n" +
                    $"{sigL}   <size=20><color=#38E0FF><b>{bus.CurrentSpeedKmh:0}</b></color></size> <size=11>km/h</size>   " +
                    $"<size=17><color=#FFD24A><b>{bus.GearLabel}</b></color></size>   {sigR}{brkTag}{prkTag}\n" +
                    $"<size=11>RPM: <b>{bus.EngineRpm:0}</b>{ccTag}{retTag}   |   Air: <b>{bus.AirPressureBar:0.0} BAR</b>\n" +
                    $"Fuel: <b>{bus.FuelPercent:0}%</b>  |  LT: <b>{ltLabel}</b>  |  Odo: <b>{bus.OdometerKm:0.0} km</b></size>";
                GUI.Box(new Rect(rx, ry, rw, rh), advisorTxt, panelStyle);

                // Clean fuel & air visual bars inside bottom of Route Advisor
                float barY = ry + rh - 14f;
                GUI.DrawTexture(new Rect(rx + 10f, barY, 136f, 6f), texOff);
                GUI.DrawTexture(new Rect(rx + 10f, barY, 136f * Mathf.Clamp01(bus.FuelPercent / 100f), 6f), texOn);
                GUI.DrawTexture(new Rect(rx + 158f, barY, 136f, 6f), texOff);
                GUI.DrawTexture(new Rect(rx + 158f, barY, 136f * Mathf.Clamp01(bus.AirPressureBar / 10f), 6f), texAmber);
            }

            if (!showControlBar) return;

            // Compact ETS2 Interactive Bottom Control Bar with 3-Stage Lights [L], Signals [Q/E/Z], Side [G], Top [T], Touchpad Look [TAB]!
            float barH = 26f, y = Screen.height - barH - 6f, x = 8f, gap = 3f;
            void Btn(string label, float w, GUIStyle st, System.Action onClick)
            {
                if (x + w > Screen.width - 6f) return;
                if (GUI.Button(new Rect(x, y, w, barH), label, st)) onClick?.Invoke();
                x += w + gap;
            }

            GUIStyle ltStyle = bus.LightStage == 2 ? btnOnStyle : (bus.LightStage == 1 ? btnAmberStyle : btnOffStyle);
            Btn("CAM [C]", 60f, btnOffStyle, () => SetCameraMode(cameraMode + 1));
            Btn("LOOK [TAB]", 76f, ets2MouseLook ? btnOnStyle : btnOffStyle, () => ets2MouseLook = !ets2MouseLook);
            Btn("MIRR [F2]", 68f, showEts2MirrorHud ? btnOnStyle : btnOffStyle, ToggleMirrorHud);
            Btn($"LT:{ltLabel} [L]", 78f, ltStyle, bus.ToggleHeadlights);
            Btn("◄ [Q]", 46f, (bus.IndicatorState == -1 && bus.BlinkPhaseOn) ? btnAmberStyle : (bus.IndicatorState == -1 ? btnOnStyle : btnOffStyle), bus.ToggleLeftSignal);
            Btn("► [E]", 46f, (bus.IndicatorState == 1 && bus.BlinkPhaseOn) ? btnAmberStyle : (bus.IndicatorState == 1 ? btnOnStyle : btnOffStyle), bus.ToggleRightSignal);
            Btn("HAZ [Z]", 56f, (bus.HazardsActive && bus.BlinkPhaseOn) ? btnWarnStyle : (bus.HazardsActive ? btnAmberStyle : btnOffStyle), bus.ToggleHazards);
            Btn("SIDE [G]", 60f, sideLightsOn ? btnAmberStyle : btnOffStyle, ToggleSideLights);
            Btn("TOP [T]", 56f, topLightsOn ? btnAmberStyle : btnOffStyle, ToggleTopLights);
            Btn("CABIN [I]", 62f, bus.CabinLightsOn ? btnOnStyle : btnOffStyle, bus.ToggleCabinLights);
            Btn("WIPER [K]", 66f, bus.WipersOn ? btnOnStyle : btnOffStyle, bus.ToggleWipers);
            Btn("PASS [O]", 60f, bus.DoorOpen ? btnOnStyle : btnOffStyle, bus.ToggleDoor);
            Btn("DRV [F]", 56f, driverDoorOpen ? btnOnStyle : btnOffStyle, ToggleDriverDoor);
            Btn("BAYS [Y]", 60f, bus.LuggageOpen ? btnOnStyle : btnOffStyle, bus.ToggleLuggage);
            Btn("PARK [P]", 62f, bus.ParkingBrakeOn ? btnWarnStyle : btnOffStyle, bus.ToggleParkingBrake);
            Btn($"SKY:{todLabel} [B]", 98f, lightingPreset > 0 ? btnAmberStyle : btnOffStyle, CycleLightingTime);
            Btn("HORN [H]", 60f, btnOffStyle, () => GetComponent<VolvoBusAudioDriver>()?.PlayRealAirHorn());
        }
    }
}

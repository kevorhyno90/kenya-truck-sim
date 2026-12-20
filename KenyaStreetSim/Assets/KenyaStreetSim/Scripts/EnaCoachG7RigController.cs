using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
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
        public bool driverWindowOpen = false;
        public bool sideLightsOn = false;
        public bool topLightsOn = false;
        public bool showEts2MirrorHud = false; // Real 3D side mirrors are directly visible from driver seat; [F2] toggles optional virtual HUD overlays!
        public bool showRouteAdvisor = true;
        // 0=[1]Cockpit, 1=[2]FollowChase, 2=[3]TopDownPark, 3=[4]RoofHighway, 4=[5]RightLean,
        // 5=[6]LeftFlank, 6=[7]BumperDashcam, 7=[8]RoadsideDriveBy, 8=[9]VIPCabin, 9=[0]Front34Showcase
        public int cameraMode = 0;
        public bool showControlBar = true;
        public bool ets2MouseLook = true; // Direct ETS2 mouse / laptop touchpad head-look (no button hold needed! [TAB] toggle)
        public int lightingPreset = 0; // 0=Daylight, 1=Kenyan Sunset, 2=Highway Night
        [HideInInspector] public bool playerOnFoot = false;

        public float DriverWindowOpenAmount => drvWinAnim;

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
        private Transform driverSlidingWindowPane;
        private Vector3 drvWinClosedLocalPos;
        private Vector3 drvWinSlideLocalDelta;

        // Smooth animation states
        private float passDoorAnim;
        private float drvDoorAnim;
        private float drvWinAnim;
        private float lugAnim;
        private float parkAnim;
        private float wiperPhase;
        private float wiperBlend;
        private int lastWiperHalfCycle = -1;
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
        private float chaseSmoothY;
        private bool chaseHeadingInit;

        // Subtle physical ignition-crank shudder, fire-up catch rock, shutoff rock & parked-only idle micro-hum (zero vibration while moving!)
        private bool engineFeelInit;
        private bool prevFeelRunning;
        private Vector3 prevFeelPos;
        private float engineCatchImpulse;
        private float engineStopImpulse;

        // Live RenderTexture Mirrors (Left/Right Wing + Interior Rear-View Passenger Mirror) + Zero-Camera ETS2 GPS/Radio!
        private RenderTexture rtMirrorL;
        private RenderTexture rtMirrorR;
        private RenderTexture rtPaxMirror;
        private Camera camMirrorL;
        private Camera camMirrorR;
        private Camera camPaxMirror;
        private EnaDashScreensRenderer dashScreens;
        private int rtFrameSkip;

        // Automatic BUSSID-style side-door boarding camera (swings outside left door when parked & Door [O] opens!)
        private bool boardingCamActive;
        private bool boardingCamDismissedForThisOpen;
        private float boardingCamBlend;
        public bool IsBoardingCameraActive => boardingCamActive;
        public float BoardingCamBlend => boardingCamBlend;
        public float WiperPhase => wiperPhase;
        public bool IsRadioOn => dashScreens != null && dashScreens.IsRadioOn && (bus == null || bus.EngineRunning);
        public void SetLightingPreset(int preset) { lightingPreset = Mathf.Clamp(preset, 0, 3); ApplyTimeOfDayPreset(); }
        public void SetDecoAndTopLights(bool on)
        {
            if (on && bus != null && !bus.IsElectricalPowerOn) return;
            sideLightsOn = on;
            topLightsOn = on;
            ApplyAllCoachLights();
        }
        public void CycleRadioStation() => dashScreens?.CycleNextStation();
        public static bool IsJobBoardOpenStatic { get; private set; }
        public bool IsJobBoardOpen => jobBoardOpen;
        public void OpenJobBoard() { jobBoardOpen = true; IsJobBoardOpenStatic = true; cancelJobConfirm = false; SetMouseLookEnabled(false, showToast: false); }
        public void ToggleJobBoard() { jobBoardOpen = !jobBoardOpen; IsJobBoardOpenStatic = jobBoardOpen; cancelJobConfirm = false; }
        public void SetJobBoardOpen(bool open) { jobBoardOpen = open; IsJobBoardOpenStatic = open; cancelJobConfirm = false; }

        private int gpsSizeMode = 0; // 0 = BIG (420x298), 1 = XL (580x412), 2 = COMPACT (290x206), 3 = HIDDEN
        private bool gpsDockRight = false; // Toggleable L/R corner dock so players can view the big modern map on either side!
        private bool jobBoardOpen;
        private bool cancelJobConfirm;
        private bool dashGpsScaled;
        private int jobFilterHub = -1; // -1 = ALL starting cities
        private Vector2 jobScroll;

        // Dedicated Runtime Emissive Light Material Instances, LED Glow Overlays & Real PointLights
        private readonly List<Material> sideMarkerLeftMats = new();
        private readonly List<Material> sideMarkerRightMats = new();
        private readonly List<Material> turnLeftMats = new();
        private readonly List<Material> turnRightMats = new();
        private readonly List<Material> topDecoWhiteMats = new();
        private readonly List<Material> topDecoAmberMats = new();
        private readonly List<Material> rearRoofRedMats = new();
        private readonly List<Material> headlightLensMats = new();
        private readonly List<Material> drlMats = new();
        private readonly List<Material> tailParkMats = new();
        private readonly List<Material> thirdBrakeMats = new();
        private readonly List<Material> reverseLightMats = new();
        private readonly List<Material> dashHazardMats = new();
        private Renderer dashHazardGlowRend;
        private Material dashHazardGlowMat;
        private Transform bobbleHeadPivot;
        private float bobblePitch;
        private float bobblePitchVel;
        private float bobbleRoll;
        private float bobbleRollVel;
        private readonly List<(Material mat, Color baseCol, Color emitCol, bool hasEmit)> dashBacklightMats = new();
        private bool dashBacklightInit;
        private bool lastDashPowerOn;
        private bool lastDashParkOn;
        private readonly List<Material> cabinLedMats = new();

        private readonly List<Light> leftTurnLights = new();
        private readonly List<Light> rightTurnLights = new();
        private readonly List<Light> brakeGlowLights = new();
        private readonly List<Light> reverseGlowLights = new();
        private readonly List<Light> cabinInteriorLights = new();
        private Light sceneSunLight;
        private Color defaultAmbientSky;
        private GameObject driverSeatMeshObj;
        private bool lightsRigBuilt;

        // Camera state (10-view ETS2 Suite including Left-Side Flank [6] & Roadside Drive-By [8]!)
        private Camera mainCam;
        private float lookYaw;
        private float lookPitch;
        // ETS2 Junction Glance & Forward/Sideways Head-Lean (clears solid B-pillar at Z=4.94 so left/right junctions are crystal-clear!)
        private int glanceDir; // -2 deep L, -1 L, 0 none/free, +1 R, +2 deep R
        private bool glanceLatched;
        private bool glanceReturning;
        private float glanceHoldTimer;
        private float glanceAutoRecenterTimer;
        private Vector3 headLeanLocalOffset;
        private float glanceFovBoost;
        private bool dragStartedInView;
        public float CurrentLookYaw => lookYaw;
        private float orbitYaw = 0f;
        private float orbitPitch = 10f;
        private float orbitDist = 14.8f;
        private float targetOrbitDist = 14.8f;
        private float topDownHeight = 19.5f;
        private float targetTopDownHeight = 19.5f;
        private float showcaseZoomScale = 1.0f;
        private float targetShowcaseZoomScale = 1.0f;
        private float fovZoomOffset = 0f;
        private float targetFovZoomOffset = 0f;
        private float pendingGuiScroll = 0f;
        private float prevTouchPinchDist = -1f;
        private float scrollSuppressLookTimer = 0f;
        private bool lmbTapCandidate;
        private float lmbPressTime;
        private Vector2 lmbPressPos;
        private bool rmbTapCandidate;
        private float rmbPressTime;
        private Vector2 rmbPressPos;
        private string lookToastText;
        private float lookToastTimer;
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
        public void SetDriverDoorOpen(bool open) => driverDoorOpen = open;
        public void ToggleDriverWindow()
        {
            driverWindowOpen = !driverWindowOpen;
            GetComponent<VolvoBusAudioDriver>()?.PlayWindowSlide(driverWindowOpen);
        }
        // Unified Deco Lights [G]: toggles Side Amber Deco + Top Front Windscreen Deco + Top Rear Roof Lights together!
        public void ToggleSideLights()
        {
            if (bus != null && !bus.IsElectricalPowerOn) { ShowHudToast("BUS IS OFF — PRESS [U] TO START ENGINE", 2.2f); return; }
            sideLightsOn = !sideLightsOn;
            topLightsOn = sideLightsOn;
            ApplyAllCoachLights();
            GetComponent<VolvoBusAudioDriver>()?.PlayLightSwitch();
        }
        public void ToggleTopLights()
        {
            if (bus != null && !bus.IsElectricalPowerOn) { ShowHudToast("BUS IS OFF — PRESS [U] TO START ENGINE", 2.2f); return; }
            topLightsOn = !topLightsOn;
            ApplyAllCoachLights();
            GetComponent<VolvoBusAudioDriver>()?.PlayLightSwitch();
        }
        public void ToggleMirrorHud() => showEts2MirrorHud = !showEts2MirrorHud;
        public void ToggleRouteAdvisor() => showRouteAdvisor = !showRouteAdvisor;

        public void CycleLightingTime()
        {
            lightingPreset = (lightingPreset + 1) % 4;
            ApplyTimeOfDayPreset();
        }

        public void SetCameraMode(int newMode)
        {
            if (boardingCamActive)
            {
                boardingCamActive = false;
                boardingCamDismissedForThisOpen = true;
            }
            cameraMode = ((newMode % 10) + 10) % 10;
            lookYaw = 0f;
            lookPitch = 0f;
            glanceDir = 0;
            glanceLatched = false;
            glanceReturning = false;
            glanceHoldTimer = 0f;
            glanceAutoRecenterTimer = 0f;
            fovZoomOffset = 0f;
            targetFovZoomOffset = 0f;
            if (cameraMode == 1) { orbitYaw = 0f; orbitPitch = 11f; }
            if (cameraMode == 7) PlaceDriveByTripodAhead();
            ApplyCameraFov();
        }

        public void SetJunctionGlance(int dir, bool latch = true)
        {
            dir = Mathf.Clamp(dir, -2, 2);
            if (dir == 0)
            {
                glanceDir = 0;
                glanceLatched = false;
                glanceReturning = true;
                glanceHoldTimer = 0f;
                return;
            }
            if (cameraMode != 0) SetCameraMode(0);
            if (latch && glanceLatched && glanceDir == dir)
            {
                glanceDir = 0;
                glanceLatched = false;
                glanceReturning = true;
            }
            else
            {
                glanceDir = dir;
                glanceLatched = latch;
                glanceReturning = false;
                glanceAutoRecenterTimer = 0f;
            }
        }

        public void SetMouseLookEnabled(bool enabled, bool showToast = true)
        {
            ets2MouseLook = enabled;
            if (showToast)
            {
                lookToastText = ets2MouseLook
                    ? "LOOK ENGAGED  •  Tap once or [TAB] to Disengage"
                    : "LOOK DISENGAGED  •  Tap or [TAB] to Look  •  Pinch/Scroll to Zoom";
                lookToastTimer = 2.0f;
            }
        }

        public void ResetCameraViewAndZoom()
        {
            lookYaw = 0f;
            lookPitch = 0f;
            glanceDir = 0;
            glanceLatched = false;
            glanceReturning = false;
            glanceHoldTimer = 0f;
            glanceAutoRecenterTimer = 0f;
            orbitYaw = 0f;
            orbitPitch = 11f;
            targetOrbitDist = 14.8f;
            targetTopDownHeight = 19.5f;
            targetShowcaseZoomScale = 1.0f;
            targetFovZoomOffset = 0f;
        }

        /// <summary>
        /// Smoothly zooms IN (positive ticks: touchpad spread/enlarge, scroll up, '+') or OUT (negative ticks: pinch, scroll down, '-')
        /// across EVERY camera mode!
        /// </summary>
        public void ApplyZoomDelta(float zoomTicks)
        {
            if (Mathf.Abs(zoomTicks) < 0.0005f) return;
            scrollSuppressLookTimer = 0.14f; // Prevent 2-finger touchpad pinch/scroll from nudging look left/right!

            if (cameraMode == 1) // [2] Chase Orbit: pull closer / push farther around coach
            {
                targetOrbitDist = Mathf.Clamp(targetOrbitDist - zoomTicks * 2.2f, 5.0f, 34.0f);
            }
            else if (cameraMode == 2) // [3] Top-Down Park: lower / raise overhead height
            {
                targetTopDownHeight = Mathf.Clamp(targetTopDownHeight - zoomTicks * 2.5f, 8.0f, 38.0f);
            }
            else if (cameraMode == 9) // [0] Front 3/4 Showcase: zoom closer / farther from coach
            {
                targetShowcaseZoomScale = Mathf.Clamp(targetShowcaseZoomScale - zoomTicks * 0.14f, 0.42f, 1.85f);
            }
            else // [1] Cockpit, [4] Roof, [5] Right Lean, [6] Left Flank, [7] Bumper, [8] Drive-By, [9] VIP Cabin: optical FOV zoom
            {
                float baseFov = GetBaseCameraFov();
                float minOffset = 26f - baseFov;
                float maxOffset = 98f - baseFov;
                targetFovZoomOffset = Mathf.Clamp(targetFovZoomOffset - zoomTicks * 5.5f, minOffset, maxOffset);
            }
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
            SetupDriverSlidingWindow();
            SetupLiveScreensAndMirrors();

            // Enlarged, commanding real-bus ETS2 RHD Driver Eye Position:
            // Centered squarely behind driver windshield half, seated naturally back (-0.84m) & high (+0.68m)
            // so the driver sees FULL 52cm steering wheel, FULL wide executive dashboard & GPS,
            // BOTH panoramic windshields balanced naturally AND the "ENA Coach" name across the top!
            if (cockpitCameraAnchor != null && steeringWheelPivot != null)
            {
                Vector3 swLoc = transform.InverseTransformPoint(steeringWheelPivot.position);
                cockpitCameraAnchor.localPosition = new Vector3(swLoc.x, swLoc.y + 0.69f, swLoc.z - 0.86f);
                cockpitCameraAnchor.localRotation = Quaternion.Euler(3.4f, -1.6f, 0f);
            }

            var seatT = FindChildDeep("Coach_Luxury_DriverSeat");
            if (seatT != null) driverSeatMeshObj = seatT.gameObject;
            if (GetComponent<EnaCoachUpgradeAndEconomy>() == null) gameObject.AddComponent<EnaCoachUpgradeAndEconomy>();
            if (GetComponent<EnaCoachJourneyDirector>() == null) gameObject.AddComponent<EnaCoachJourneyDirector>();
            if (GetComponent<EnaDriverWalkController>() == null) gameObject.AddComponent<EnaDriverWalkController>();
            if (EnaCoachKenyaMapBridge.IsActiveMapBridge && GetComponent<KenyaRiverAndEdgeSafety>() == null)
                gameObject.AddComponent<KenyaRiverAndEdgeSafety>();
            var manifest = GetComponent<EnaCoachPassengerManifest>() ?? gameObject.AddComponent<EnaCoachPassengerManifest>();
            if (GetComponent<EnaCoachCabinTvAndSettings>() == null) gameObject.AddComponent<EnaCoachCabinTvAndSettings>();
            if (EnaCoachKenyaMapBridge.IsActiveMapBridge && manifest.Tickets.Count == 0 && StreetGameLoop.Instance != null)
            {
                var rt = StreetGameLoop.Instance.ActiveRoute;
                if (rt.stopHubIndices != null && rt.stopHubIndices.Length >= 2)
                {
                    manifest.GenerateForRoute(rt.stopHubIndices, rt.shortName);
                    manifest.SyncVisualCabinOccupancy();
                }
            }
            // Enforce all coach deco/top lights OFF on startup (even if serialized true in scene) — strictly player-controlled!
            sideLightsOn = false;
            topLightsOn = false;
            ApplyAllCoachLights();
            ApplyCameraFov();
        }

        private void OnDestroy()
        {
            if (rtMirrorL != null) { rtMirrorL.Release(); Destroy(rtMirrorL); }
            if (rtMirrorR != null) { rtMirrorR.Release(); Destroy(rtMirrorR); }
            if (rtPaxMirror != null) { rtPaxMirror.Release(); Destroy(rtPaxMirror); }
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
        /// Upgrades the bus's REAL sculpted 3D lamp lenses directly to URP/Lit HDR emissive materials
        /// (ZERO fake overlay blocks!) and splits left/right indicators + 3rd brake vs rear roof lights cleanly!
        /// </summary>
        private void SetupCoachLightingRig()
        {
            lightsRigBuilt = true;
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");

            // 1. Split combined Left/Right & Top/Bottom 3D lamp meshes cleanly using sharedMaterials (never orphans clones!)
            SplitSubmeshByPredicate("Lights_Headlights", "amber", p => p.x < 0f, turnLeftMats, turnRightMats, urpLit);
            SplitSubmeshByPredicate("Lights_Brake", "amber", p => p.x < 0f, turnLeftMats, turnRightMats, urpLit);
            SplitSubmeshByPredicate("Lights_Brake", "3rdbrake", p => p.y < 3.20f, thirdBrakeMats, rearRoofRedMats, urpLit);
            SplitSubmeshByPredicate("Side_AmberMarkerLights_Body", "amber", p => p.x < 0f, sideMarkerLeftMats, sideMarkerRightMats, urpLit);

            // 1b. Nudge side marker lamps slightly proud of the outer door/luggage skins (left markers were 3mm buried!)
            void NudgeMarkerOutwardX(string markerName, float busLocalDeltaX)
            {
                var t = FindChildDeep(markerName);
                if (t == null || t.parent == null) return;
                t.localPosition += t.parent.InverseTransformVector(transform.TransformVector(new Vector3(busLocalDeltaX, 0f, 0f)));
            }
            NudgeMarkerOutwardX("SideMarker_LuggageDoor_L1", -0.018f);
            NudgeMarkerOutwardX("SideMarker_LuggageDoor_L2", -0.018f);
            NudgeMarkerOutwardX("SideMarker_LuggageDoor_L3", -0.018f);
            NudgeMarkerOutwardX("SideMarker_Door_Passenger_Left", -0.018f);
            NudgeMarkerOutwardX("SideMarker_LuggageDoor_R1", +0.008f);
            NudgeMarkerOutwardX("SideMarker_LuggageDoor_R2", +0.008f);
            NudgeMarkerOutwardX("SideMarker_LuggageDoor_R3", +0.008f);

            // 2. Upgrade & collect every remaining REAL 3D bus lamp lens directly on the coach meshes!
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                string objName = r.gameObject.name;
                var shared = r.sharedMaterials;
                if (shared == null || shared.Length == 0) continue;
                bool modified = false;
                var arr = new Material[shared.Length];
                for (int i = 0; i < shared.Length; i++)
                {
                    var m = shared[i];
                    arr[i] = m;
                    if (m == null) continue;
                    string mn = m.name.ToLowerInvariant();
                    // Skip materials already split & registered as _SplitA / _SplitB
                    if (mn.Contains("_splita") || mn.Contains("_splitb")) continue;

                    List<Material> bucket = null;
                    if (objName.StartsWith("SideMarker_") && (mn.Contains("amber") || mn.Contains("turn")))
                    {
                        bool isLeft = objName.Contains("_Left") || objName.Contains("_L1") || objName.Contains("_L2") || objName.Contains("_L3");
                        bucket = isLeft ? sideMarkerLeftMats : sideMarkerRightMats;
                    }
                    else if (objName == "Front_UpperDecoLights_And_Antenna")
                    {
                        if (mn.Contains("upperdeco") || mn.Contains("led")) bucket = topDecoWhiteMats;
                        else if (mn.Contains("amber") || mn.Contains("turn")) bucket = topDecoAmberMats;
                    }
                    else if (objName == "Lights_Headlights")
                    {
                        if (mn.Contains("xenon")) bucket = headlightLensMats;
                        else if (mn.Contains("drl")) bucket = drlMats;
                    }
                    else if (objName == "Lights_Brake" && (mn.Contains("ruby") || mn.Contains("deep")))
                    {
                        bucket = tailParkMats;
                    }
                    else if (objName == "Lights_Reverse" && mn.Contains("reverse"))
                    {
                        bucket = reverseLightMats;
                    }
                    else if (mn.Contains("hazard_redglow"))
                    {
                        bucket = dashHazardMats;
                    }
                    else if (mn.Contains("aisle_warmgold") || mn.Contains("ceiling_warmwhite"))
                    {
                        bucket = cabinLedMats;
                    }

                    else if (mn.Contains("amberswitches") || mn.Contains("rightwing") || mn.Contains("backlit") || objName == "Dash_Amber_SwitchBank" || objName == "Dash_Right_ControlWing")
                    {
                        var dInst = new Material(m) { name = m.name + "_BacklightLive" };
                        Color bc = dInst.HasProperty("baseColorFactor") ? dInst.GetColor("baseColorFactor")
                            : (dInst.HasProperty("_BaseColor") ? dInst.GetColor("_BaseColor")
                            : (dInst.HasProperty("_Color") ? dInst.GetColor("_Color") : Color.white));
                        bool hasE = dInst.HasProperty("emissiveFactor") || dInst.HasProperty("_EmissionColor") || dInst.HasProperty("_EmissiveFactor");
                        Color ec = dInst.HasProperty("emissiveFactor") ? dInst.GetColor("emissiveFactor")
                            : (dInst.HasProperty("_EmissionColor") ? dInst.GetColor("_EmissionColor")
                            : (dInst.HasProperty("_EmissiveFactor") ? dInst.GetColor("_EmissiveFactor") : Color.black));
                        dashBacklightMats.Add((dInst, bc, ec, hasE));
                        arr[i] = dInst;
                        modified = true;
                        continue;
                    }

                    if (bucket != null)
                    {
                        var inst = CreateUrpLampMaterial(m, urpLit, m.name + "_Live");
                        arr[i] = inst;
                        bucket.Add(inst);
                        modified = true;
                    }
                }
                if (modified) r.sharedMaterials = arr;
            }

            // 3. Real outward-aimed directional SpotLights (illuminates road/curb ONLY — ZERO fake PointLight wash on white bus paint!)
            leftTurnLights.Add(MakeSpotLight("IndSpot_FL", new Vector3(-1.12f, 1.12f,  7.04f), Quaternion.Euler(14f, -20f, 0f), new Color(1.0f, 0.56f, 0.02f), 5.5f, 80f, 12f));
            leftTurnLights.Add(MakeSpotLight("IndSpot_RL", new Vector3(-1.12f, 1.22f, -7.08f), Quaternion.Euler(16f, 200f, 0f), new Color(1.0f, 0.56f, 0.02f), 5.5f, 80f, 14f));
            rightTurnLights.Add(MakeSpotLight("IndSpot_FR", new Vector3( 1.12f, 1.12f,  7.04f), Quaternion.Euler(14f,  20f, 0f), new Color(1.0f, 0.56f, 0.02f), 5.5f, 80f, 12f));
            rightTurnLights.Add(MakeSpotLight("IndSpot_RR", new Vector3( 1.12f, 1.22f, -7.08f), Quaternion.Euler(16f, 160f, 0f), new Color(1.0f, 0.56f, 0.02f), 5.5f, 80f, 14f));

            // Rearward-aimed Brake SpotLight (angled steeply down onto tarmac ONLY — ZERO pink wash on rear hatch or bus behind!)
            brakeGlowLights.Add(MakeSpotLight("BrakeSpot_Rear", new Vector3(0f, 1.38f, -7.06f), Quaternion.Euler(48f, 180f, 0f), new Color(1.0f, 0.05f, 0.02f), 4.5f, 86f, 10f));
            // Rearward-aimed White Reverse SpotLight (illuminates tarmac behind bus in Reverse gear R!)
            reverseGlowLights.Add(MakeSpotLight("RevSpot_Rear", new Vector3(0f, 1.20f, -7.06f), Quaternion.Euler(20f, 180f, 0f), new Color(0.95f, 0.98f, 1.0f), 12.0f, 95f, 28f));

            // Single wide warm interior VIP cabin light (stays inside URP's 8-light budget!)
            cabinInteriorLights.Add(MakePointLight("CabinLight_Center", new Vector3(0f, 3.15f, -0.8f), new Color(1.0f, 0.92f, 0.78f), 11.0f, 4.5f));
        }

        private Light MakeSpotLight(string nm, Vector3 localPos, Quaternion localRot, Color col, float range, float spotAngle, float intensity)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = col;
            l.range = range;
            l.spotAngle = spotAngle;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        private static Material CreateUrpLampMaterial(Material src, Shader urpLit, string newName)
        {
            var m = urpLit != null ? new Material(urpLit) : new Material(src);
            m.name = newName;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.08f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.92f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Off);
            m.EnableKeyword("_EMISSION");
            return m;
        }

        /// <summary>
        /// Splits a combined 3D lamp submesh (e.g. left+right amber indicators or 3rd-brake vs rear roof lights)
        /// into two independent URP/Lit HDR emissive materials using sharedMaterials so multiple splits stay intact!
        /// </summary>
        private void SplitSubmeshByPredicate(
            string objName, string matContains, System.Func<Vector3, bool> isGroupA,
            List<Material> groupAMats, List<Material> groupBMats, Shader urpLit)
        {
            Transform target = FindChildDeep(objName);
            if (target == null) return;
            var mf = target.GetComponent<MeshFilter>();
            var mr = target.GetComponent<MeshRenderer>();
            if (mf == null || mf.sharedMesh == null || mr == null) return;

            var origMats = mr.sharedMaterials;
            int splitIdx = -1;
            for (int i = 0; i < origMats.Length; i++)
            {
                if (origMats[i] != null && origMats[i].name.ToLowerInvariant().Contains(matContains)
                    && !origMats[i].name.ToLowerInvariant().Contains("_split"))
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
                Material single = CreateUrpLampMaterial(origMats[splitIdx], urpLit, origMats[splitIdx].name + "_SplitA");
                var singleArr = (Material[])origMats.Clone();
                singleArr[splitIdx] = single;
                mr.sharedMaterials = singleArr;
                if (trisA.Count > 0) groupAMats.Add(single);
                if (trisB.Count > 0) groupBMats.Add(single);
                return;
            }

            int oldCount = mesh.subMeshCount;
            mesh.subMeshCount = oldCount + 1;
            mesh.SetTriangles(trisA, splitIdx);
            mesh.SetTriangles(trisB, oldCount);
            mf.sharedMesh = mesh;

            var newMats = new Material[oldCount + 1];
            for (int i = 0; i < oldCount; i++) newMats[i] = origMats[i];
            Material matA = CreateUrpLampMaterial(origMats[splitIdx], urpLit, origMats[splitIdx].name + "_SplitA");
            Material matB = CreateUrpLampMaterial(origMats[splitIdx], urpLit, origMats[splitIdx].name + "_SplitB");
            newMats[splitIdx] = matA;
            newMats[oldCount] = matB;
            mr.sharedMaterials = newMats;

            groupAMats.Add(matA);
            groupBMats.Add(matB);
        }

        /// <summary>
        /// Cuts a genuine open-air driver window aperture and builds a real Marcopolo G7 horizontal sliding
        /// driver side window inside Door_Driver_Right with aluminum tracks, vertical sash bar & latch [F4]!
        /// </summary>
        /// <summary>
        /// Matches a real ENA Coach Marcopolo G7:
        /// 1) Hides the mirrored interior "ENA Coach" sunstrip text and adds an exact-fit curved opaque dark-charcoal
        ///    backing behind the upper front windshield band (Y >= 2.82m) so it is solid dark from inside (NOT transparent
        ///    like the glass below) while the exterior yellow "ENA Coach" lettering remains sharp on the outside.
        /// 2) Turns the upper side cab transom windows (submesh 0, Y = 2.38..3.44m) above the driver &amp; passenger doors
        ///    solid glossy-black while leaving the lower side mirror glass crystal clear.
        /// </summary>
        private void ConfigureRealisticInteriorSunstripAndUpperGlass()
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            if (urpLit == null) return;

            // Hide interior mirrored "ENA Coach" text decal so it is NOT seen from inside the cabin
            var intDecal = FindChildDeep("Decal_Interior_Sunstrip_ENA_Coach");
            if (intDecal != null) intDecal.gameObject.SetActive(false);

            // Build exact-fit curved opaque dark backing directly from Front_Windshield_Glass (Y >= 2.82m)
            var ws = FindChildDeep("Front_Windshield_Glass");
            if (ws != null)
            {
                var oldBack = ws.Find("Coach_Sunstrip_OpaqueInteriorBacking");
                if (oldBack != null) Destroy(oldBack.gameObject);
                var wsMf = ws.GetComponent<MeshFilter>();
                if (wsMf != null && wsMf.sharedMesh != null)
                {
                    Mesh src = wsMf.sharedMesh;
                    var srcVerts = src.vertices;
                    var newVerts = new List<Vector3>(256);
                    var newTris = new List<int>(512);
                    // Compute slight inward (-Z in coach space) offset in ws local space
                    Vector3 inwardLocal = ws.InverseTransformVector(transform.TransformVector(new Vector3(0f, 0f, -0.026f)));

                    // Exact horizontal plane clip at Y = 2.86m in coach-local space so the sunstrip bottom edge is RAZOR-STRAIGHT (zero sawtooth!)
                    const float clipY = 2.86f;
                    int AddV(Vector3 coachLocal)
                    {
                        // Slightly flare sunstrip outward into A-pillars & brow so zero dotted sky slit leaks along edges!
                        coachLocal.x += (coachLocal.x >= -0.115f ? 0.068f : -0.068f);
                        if (coachLocal.y > 3.38f) coachLocal.y += 0.045f;
                        Vector3 wsLocal = ws.InverseTransformPoint(transform.TransformPoint(coachLocal)) + inwardLocal;
                        int ni = newVerts.Count;
                        newVerts.Add(wsLocal);
                        return ni;
                    }
                    void AddTri(Vector3 a, Vector3 b, Vector3 c)
                    {
                        int ia = AddV(a), ib = AddV(b), ic = AddV(c);
                        newTris.Add(ia); newTris.Add(ic); newTris.Add(ib);
                    }
                    Vector3 IntersectY(Vector3 lo, Vector3 hi)
                    {
                        float t = Mathf.Clamp01((clipY - lo.y) / Mathf.Max(0.0001f, hi.y - lo.y));
                        return Vector3.Lerp(lo, hi, t);
                    }

                    for (int s = 0; s < src.subMeshCount; s++)
                    {
                        var tris = src.GetTriangles(s);
                        for (int t = 0; t + 2 < tris.Length; t += 3)
                        {
                            Vector3 p0 = transform.InverseTransformPoint(ws.TransformPoint(srcVerts[tris[t]]));
                            Vector3 p1 = transform.InverseTransformPoint(ws.TransformPoint(srcVerts[tris[t + 1]]));
                            Vector3 p2 = transform.InverseTransformPoint(ws.TransformPoint(srcVerts[tris[t + 2]]));
                            bool i0 = p0.y >= clipY, i1 = p1.y >= clipY, i2 = p2.y >= clipY;
                            int inside = (i0 ? 1 : 0) + (i1 ? 1 : 0) + (i2 ? 1 : 0);
                            if (inside == 0) continue;
                            if (inside == 3)
                            {
                                AddTri(p0, p1, p2);
                            }
                            else if (inside == 1)
                            {
                                Vector3 a = i0 ? p0 : (i1 ? p1 : p2);
                                Vector3 b = i0 ? p1 : (i1 ? p2 : p0);
                                Vector3 c = i0 ? p2 : (i1 ? p0 : p1);
                                AddTri(a, IntersectY(b, a), IntersectY(c, a));
                            }
                            else // inside == 2
                            {
                                Vector3 outP = !i0 ? p0 : (!i1 ? p1 : p2);
                                Vector3 a = !i0 ? p1 : (!i1 ? p2 : p0);
                                Vector3 b = !i0 ? p2 : (!i1 ? p0 : p1);
                                Vector3 ab = IntersectY(outP, a);
                                Vector3 bb = IntersectY(outP, b);
                                AddTri(a, b, bb);
                                AddTri(a, bb, ab);
                            }
                        }
                    }

                    if (newTris.Count >= 3)
                    {
                        var bandMesh = new Mesh { name = "Coach_Sunstrip_OpaqueBacking_Mesh" };
                        bandMesh.SetVertices(newVerts);
                        bandMesh.SetTriangles(newTris, 0);
                        bandMesh.RecalculateNormals();
                        bandMesh.RecalculateBounds();

                        var bandMat = new Material(urpLit) { name = "M_Coach_Sunstrip_InteriorDark" };
                        bandMat.SetColor("_BaseColor", new Color(0.032f, 0.034f, 0.040f, 1f));
                        bandMat.SetFloat("_Smoothness", 0.14f);
                        bandMat.SetFloat("_Metallic", 0.0f);
                        bandMat.SetFloat("_Cull", 0f); // Double-sided: opaque matte charcoal inside, crisp dark backing outside!
                        bandMat.renderQueue = 2010;

                        var bandGo = new GameObject("Coach_Sunstrip_OpaqueInteriorBacking");
                        bandGo.transform.SetParent(ws, false);
                        bandGo.AddComponent<MeshFilter>().sharedMesh = bandMesh;
                        var mr = bandGo.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = bandMat;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                    }
                }
            }

            // Solid opaque black on the upper side cab transom windows above the driver (R) & passenger (L) windows
            // (Strictly submesh 0 / Coach_Side_TintedGlass at Y = 2.38..3.44m; submesh 1 lower mirror glass stays crystal clear!)
            var blackTransomMat = new Material(urpLit) { name = "M_Coach_UpperCab_Black" };
            blackTransomMat.SetColor("_BaseColor", new Color(0.018f, 0.020f, 0.024f, 1f));
            blackTransomMat.SetFloat("_Smoothness", 0.68f);
            blackTransomMat.SetFloat("_Metallic", 0.05f);
            blackTransomMat.SetFloat("_Cull", 0f); // Solid black from both inside cockpit and outside!

            foreach (var sideName in new[] { "Cab_UpperSide_Glass_R", "Cab_UpperSide_Glass_L", "Door_Passenger_Left" })
            {
                var tr = FindChildDeep(sideName);
                if (tr == null) continue;
                var mr = tr.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                var mats = mr.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                bool changed = false;
                if (sideName.StartsWith("Cab_UpperSide_Glass"))
                {
                    mats[0] = blackTransomMat;
                    changed = true;
                }
                // Keep lower side door/quarter junction-sightline glass crystal-clear from inside cockpit!
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && mats[i].name.IndexOf("Door_TintedGlass", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var clearSide = new Material(mats[i]);
                        if (clearSide.HasProperty("_BaseColor"))
                        {
                            Color bc = clearSide.GetColor("_BaseColor");
                            bc.a = Mathf.Min(bc.a, 0.12f);
                            clearSide.SetColor("_BaseColor", bc);
                        }
                        if (clearSide.HasProperty("_Smoothness")) clearSide.SetFloat("_Smoothness", Mathf.Min(clearSide.GetFloat("_Smoothness"), 0.25f));
                        mats[i] = clearSide;
                        changed = true;
                    }
                }
                if (changed) mr.sharedMaterials = mats;
            }

            SealCoachBodyGaps(urpLit);
        }

        private void SealCoachBodyGaps(Shader urpLit)
        {
            // 1. Try enabling double-sided rendering on outer shell/arch meshes (works when shader exposes a cull property)
            foreach (var nm in new[]
            {
                "Front_CAD_RoofCorner_Arch_LR", "Side_CAD_SlantedPillars_LR",
                "Front_GlossBlack_APillars_And_Brow", "Front_CAD_FullBumper_Shell",
                "ENA_G7_Body", "Coach_DashFront_WatertightDeck"
            })
            {
                var tr = FindChildDeep(nm);
                if (tr == null) continue;
                var mr = tr.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                var mats = mr.sharedMaterials;
                bool mod = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    bool hasCull = m.HasProperty("_Cull") || m.HasProperty("_CullMode") || m.HasProperty("cullMode");
                    if (!hasCull) continue;
                    var inst = new Material(m);
                    if (inst.HasProperty("_Cull")) inst.SetFloat("_Cull", 0f);
                    if (inst.HasProperty("_CullMode")) inst.SetFloat("_CullMode", 0f);
                    if (inst.HasProperty("cullMode")) inst.SetFloat("cullMode", 0f);
                    mats[i] = inst;
                    mod = true;
                }
                if (mod) mr.sharedMaterials = mats;
            }

            // 2. Explicit thin double-sided matte interior close-out panels & grounded contact shadow
            //    (Strictly keeps driver mirror window Z=5.20..5.97, right quarter glass, and left door/quarter glass 100% clear!)
            var oldSeals = transform.Find("Coach_InteriorGapSeals");
            if (oldSeals != null) DestroyImmediate(oldSeals.gameObject);
            var root = new GameObject("Coach_InteriorGapSeals").transform;
            root.SetParent(transform, false);

            var mTrim = new Material(urpLit) { name = "M_Coach_GapSeal_Charcoal" };
            mTrim.SetColor("_BaseColor", new Color(0.042f, 0.045f, 0.052f, 1f));
            mTrim.SetFloat("_Smoothness", 0.08f);
            mTrim.SetFloat("_Metallic", 0f);
            mTrim.SetFloat("_Cull", 0f);

            void SealBox(string nm, Vector3 lp, Vector3 sc, Material mat, Vector3 eul = default)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = nm;
                var c = g.GetComponent<Collider>();
                if (c != null) DestroyImmediate(c);
                g.transform.SetParent(root, false);
                g.transform.localPosition = lp;
                g.transform.localRotation = Quaternion.Euler(eul);
                g.transform.localScale = sc;
                var r = g.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            void SealQuad(string nm, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, Material mat)
            {
                var mesh = new Mesh { name = nm + "_Mesh" };
                mesh.SetVertices(new[] { v0, v1, v2, v3 });
                mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var g = new GameObject(nm);
                g.transform.SetParent(root, false);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = g.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            // Full interior cab + cabin roof headliner & front brow bridge (recessed cleanly inside rounded white roof!)
            SealBox("Seal_RoofHeadliner",    new(-0.115f, 3.47f, -0.68f), new(2.16f, 0.06f, 12.35f), mTrim);
            SealBox("Seal_FrontBrowBridge",  new(-0.115f, 3.42f,  5.64f), new(2.12f, 0.12f,  0.36f), mTrim, new(18f, 0f, 0f));

            // Upper side transom inner seals strictly above door window headers (recessed inside rounded upper corners!)
            SealBox("Seal_UpperTransom_R",   new( 1.075f, 2.91f,  4.86f), new(0.04f, 1.12f,  1.52f), mTrim);
            SealBox("Seal_UpperTransom_L",   new(-1.305f, 2.91f,  4.86f), new(0.04f, 1.12f,  1.52f), mTrim);
            // Exact raked front-upper triangle wedges flush strictly inside the A-pillar rake (zero poke-out, zero sky triangle!)
            SealQuad("Seal_UpperWedge_R",
                new( 1.075f, 2.34f, 5.60f), new( 1.035f, 2.34f, 6.12f),
                new( 1.035f, 3.45f, 5.58f), new( 1.075f, 3.45f, 5.50f), mTrim);
            SealQuad("Seal_UpperWedge_L",
                new(-1.305f, 2.34f, 5.60f), new(-1.265f, 2.34f, 6.12f),
                new(-1.265f, 3.45f, 5.58f), new(-1.305f, 3.45f, 5.50f), mTrim);

            // Narrow horizontal door-header strips (closes sky slit right above DrvWin_TrackTop & passenger door)
            SealBox("Seal_DoorHeader_R",     new( 1.075f, 2.37f,  5.44f), new(0.07f, 0.08f,  1.36f), mTrim);
            SealBox("Seal_DoorHeader_L",     new(-1.305f, 2.37f,  5.44f), new(0.07f, 0.08f,  1.36f), mTrim);

            // Slim inner A-pillar edge backing lips (recessed behind curved glass so zero black strip shows outside!)
            SealQuad("Seal_APillarLip_R",
                new( 1.000f, 1.46f, 6.48f), new( 1.060f, 1.46f, 6.48f),
                new( 1.060f, 3.46f, 5.58f), new( 1.000f, 3.46f, 5.58f), mTrim);
            SealQuad("Seal_APillarLip_L",
                new(-1.290f, 1.46f, 6.48f), new(-1.230f, 1.46f, 6.48f),
                new(-1.230f, 3.46f, 5.58f), new(-1.290f, 3.46f, 5.58f), mTrim);

            // Lower dash-to-door corner gussets (strictly recessed INSIDE the rounded white front bumper!)
            SealBox("Seal_LowerCorner_R",    new( 0.960f, 0.99f,  5.84f), new(0.07f, 0.92f,  0.14f), mTrim);
            SealBox("Seal_LowerCorner_L",    new(-1.180f, 0.99f,  5.84f), new(0.07f, 0.92f,  0.14f), mTrim);
            SealBox("Seal_FrontBulkhead",    new(-0.115f, 0.96f,  6.06f), new(1.62f, 0.96f,  0.10f), mTrim);

            // Cabin upper window-header valances (closes sliver of daylight above blue side curtains)
            SealBox("Seal_CabinValance_R",   new( 1.080f, 3.29f, -1.25f), new(0.04f, 0.42f, 11.10f), mTrim);
            SealBox("Seal_CabinValance_L",   new(-1.310f, 3.29f, -1.25f), new(0.04f, 0.42f, 11.10f), mTrim);

            // Narrow center-tunnel underbody chassis pan (tucked above side skirts & strictly inside dual rear wheels!) + tucked rear-overhang pan
            SealBox("Seal_UnderbodyPan",     new(-0.115f, 0.56f, -0.05f), new(1.12f, 0.04f, 8.20f), mTrim);
            SealBox("Seal_RearOverhangPan",  new(-0.115f, 0.80f, -5.45f), new(1.16f, 0.04f, 1.90f), mTrim, new(-2f, 0f, 0f));

            // 6 smooth 28-segment matte-black rubber fender-arch trim lips hugging every wheel opening (zero blocky cutting slabs!)
            void BuildSmoothArchLip(string nm, float xCenter, float zCenter, float yCenter, float rIn, float rOut)
            {
                const int segs = 28;
                var verts = new Vector3[(segs + 1) * 2];
                var tris = new int[segs * 6];
                for (int s = 0; s <= segs; s++)
                {
                    float ang = Mathf.Lerp(-12f, 192f, s / (float)segs) * Mathf.Deg2Rad;
                    float cz = Mathf.Cos(ang);
                    float sy = Mathf.Sin(ang);
                    verts[s * 2] = new Vector3(xCenter, yCenter + sy * rIn, zCenter + cz * rIn);
                    verts[s * 2 + 1] = new Vector3(xCenter, yCenter + sy * rOut, zCenter + cz * rOut);
                    if (s < segs)
                    {
                        int t0 = s * 6;
                        int v0 = s * 2;
                        tris[t0] = v0; tris[t0 + 1] = v0 + 1; tris[t0 + 2] = v0 + 2;
                        tris[t0 + 3] = v0 + 1; tris[t0 + 4] = v0 + 3; tris[t0 + 5] = v0 + 2;
                    }
                }
                var mesh = new Mesh { name = nm + "_Mesh", vertices = verts, triangles = tris };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var g = new GameObject(nm);
                g.transform.SetParent(root, false);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = g.AddComponent<MeshRenderer>();
                r.sharedMaterial = mTrim;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            float[] axleZs = { 4.30f, -2.80f, -4.12f };
            for (int i = 0; i < axleZs.Length; i++)
            {
                BuildSmoothArchLip($"Seal_ArchLip_L_{i}", -1.398f, axleZs[i], 0.52f, 0.565f, 0.645f);
                BuildSmoothArchLip($"Seal_ArchLip_R_{i}", +1.168f, axleZs[i], 0.52f, 0.565f, 0.645f);
            }

            // (Original sculpted Blender rear bumper corners are already watertight — no protruding lower corner blocks!)

            // Soft grounded rounded-rect contact shadow quad right under the coach (huge realism boost, <0.01ms GPU!)
            var shTex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "ENA_BusContactShadowTex" };
            for (int y = 0; y < 64; y++)
            {
                float v = Mathf.Abs((y / 63f) * 2f - 1f);
                float fy = 1f - Mathf.SmoothStep(0.68f, 1.0f, v);
                for (int x = 0; x < 64; x++)
                {
                    float u = Mathf.Abs((x / 63f) * 2f - 1f);
                    float fx = 1f - Mathf.SmoothStep(0.56f, 1.0f, u);
                    float a = Mathf.Clamp01(fx * fy * 0.58f);
                    shTex.SetPixel(x, y, new Color(0.02f, 0.03f, 0.04f, a));
                }
            }
            shTex.Apply();
            Shader pSh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var mShad = new Material(pSh) { name = "M_Coach_ContactShadow" };
            mShad.SetTexture("_BaseMap", shTex);
            mShad.mainTexture = shTex;
            mShad.SetColor("_BaseColor", Color.white);
            mShad.SetFloat("_Surface", 1f);
            mShad.SetFloat("_Blend", 0f);
            mShad.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mShad.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mShad.SetInt("_ZWrite", 0);
            mShad.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mShad.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mShad.SetOverrideTag("RenderType", "Transparent");
            mShad.renderQueue = 2990;
            var sq = GameObject.CreatePrimitive(PrimitiveType.Quad);
            sq.name = "Coach_ContactShadow";
            DestroyImmediate(sq.GetComponent<Collider>());
            sq.transform.SetParent(root, false);
            sq.transform.localPosition = new Vector3(-0.115f, 0.04f, -0.25f);
            sq.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            sq.transform.localScale = new Vector3(3.25f, 14.95f, 1f);
            var sr = sq.GetComponent<Renderer>();
            sr.sharedMaterial = mShad;
            sr.shadowCastingMode = ShadowCastingMode.Off;
            sr.receiveShadows = false;
        }

        private void SetupDriverSlidingWindow()
        {
            Transform drvDoor = FindChildDeep("Door_Driver_Right");
            if (drvDoor == null) return;

            // 1. Cut the exact driver window rectangle out of Cab_UpperSide_Glass_R so opening reveals real open air!
            Transform upperGlass = FindChildDeep("Cab_UpperSide_Glass_R");
            if (upperGlass != null)
            {
                var ugMf = upperGlass.GetComponent<MeshFilter>();
                if (ugMf != null && ugMf.sharedMesh != null)
                {
                    Mesh ugMesh = Instantiate(ugMf.sharedMesh);
                    var v = ugMesh.vertices;
                    for (int s = 0; s < ugMesh.subMeshCount; s++)
                    {
                        var tris = ugMesh.GetTriangles(s);
                        var keep = new List<int>(tris.Length);
                        for (int t = 0; t + 2 < tris.Length; t += 3)
                        {
                            Vector3 c = (v[tris[t]] + v[tris[t + 1]] + v[tris[t + 2]]) / 3f;
                            Vector3 bl = transform.InverseTransformPoint(upperGlass.TransformPoint(c));
                            bool inOpening = bl.y >= 1.52f && bl.y <= 2.34f && bl.z >= 5.20f && bl.z <= 5.97f;
                            if (!inOpening) { keep.Add(tris[t]); keep.Add(tris[t + 1]); keep.Add(tris[t + 2]); }
                        }
                        ugMesh.SetTriangles(keep, s);
                    }
                    ugMf.sharedMesh = ugMesh;
                }
            }

            ConfigureRealisticInteriorSunstripAndUpperGlass();

            // 2. Grab Door_Driver_Right's real tinted glass material & remove static fixed door glass submesh [4]
            Material glassMat = null;
            var dMf = drvDoor.GetComponent<MeshFilter>();
            var dMr = drvDoor.GetComponent<MeshRenderer>();
            if (dMf != null && dMf.sharedMesh != null && dMr != null)
            {
                var dmats = dMr.sharedMaterials;
                int glassIdx = -1;
                for (int i = 0; i < dmats.Length; i++)
                {
                    if (dmats[i] != null && dmats[i].name.ToLowerInvariant().Contains("glass"))
                    {
                        glassIdx = i;
                        glassMat = dmats[i];
                        break;
                    }
                }
                if (glassIdx >= 0 && glassIdx < dMf.sharedMesh.subMeshCount)
                {
                    Mesh dMesh = Instantiate(dMf.sharedMesh);
                    dMesh.SetTriangles(System.Array.Empty<int>(), glassIdx);
                    dMf.sharedMesh = dMesh;
                }
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            var frameMat = new Material(urpLit);
            frameMat.SetColor("_BaseColor", new Color(0.06f, 0.06f, 0.07f, 1f));
            frameMat.SetFloat("_Metallic", 0.35f);
            frameMat.SetFloat("_Smoothness", 0.55f);

            if (glassMat == null && urpLit != null)
            {
                glassMat = new Material(urpLit);
                glassMat.SetFloat("_Surface", 1f);
                glassMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                glassMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                glassMat.SetFloat("_ZWrite", 0f);
                glassMat.SetFloat("_Cull", (float)CullMode.Off);
                glassMat.SetColor("_BaseColor", new Color(0.04f, 0.12f, 0.24f, 0.36f));
                glassMat.SetFloat("_Smoothness", 0.96f);
                glassMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                glassMat.renderQueue = 3000;
            }

            // Helper to spawn a child part at exact bus-local position & size aligned with bus axes inside Door_Driver_Right!
            GameObject MakeWinPart(string nm, Transform parentT, Vector3 busCenter, Vector3 busSize, Material mat)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = nm;
                DestroyImmediate(go.GetComponent<Collider>());
                go.transform.position = transform.TransformPoint(busCenter);
                go.transform.rotation = transform.rotation;
                go.transform.localScale = busSize;
                go.transform.SetParent(parentT, worldPositionStays: true);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                return go;
            }

            // Top & bottom satin-black horizontal sliding window tracks
            MakeWinPart("DrvWin_TrackTop", drvDoor, new Vector3(1.268f, 2.315f, 5.585f), new Vector3(0.032f, 0.022f, 0.74f), frameMat);
            MakeWinPart("DrvWin_TrackBot", drvDoor, new Vector3(1.268f, 1.545f, 5.585f), new Vector3(0.032f, 0.022f, 0.74f), frameMat);
            // Center vertical divider rail
            MakeWinPart("DrvWin_Divider",  drvDoor, new Vector3(1.268f, 1.930f, 5.585f), new Vector3(0.026f, 0.76f, 0.020f), frameMat);
            // Fixed rear glass pane (z = 5.22..5.59)
            MakeWinPart("DrvWin_RearFixedGlass", drvDoor, new Vector3(1.274f, 1.930f, 5.405f), new Vector3(0.008f, 0.75f, 0.37f), glassMat);

            // Sliding front glass pane (z = 5.58..5.95) — slides smoothly -0.33m backward along horizontal track when [F4] pressed!
            var slideRoot = new GameObject("DriverSlidingWindow_Pane").transform;
            slideRoot.position = transform.TransformPoint(new Vector3(1.262f, 1.930f, 5.765f));
            slideRoot.rotation = transform.rotation;
            slideRoot.SetParent(drvDoor, worldPositionStays: true);
            MakeWinPart("DrvWin_SlideGlass",  slideRoot, new Vector3(1.262f, 1.930f, 5.765f), new Vector3(0.008f, 0.75f, 0.37f), glassMat);
            MakeWinPart("DrvWin_SlideSash",   slideRoot, new Vector3(1.258f, 1.930f, 5.588f), new Vector3(0.018f, 0.75f, 0.022f), frameMat);
            MakeWinPart("DrvWin_SlideHandle", slideRoot, new Vector3(1.254f, 1.860f, 5.610f), new Vector3(0.016f, 0.11f, 0.018f), frameMat);

            driverSlidingWindowPane = slideRoot;
            drvWinClosedLocalPos = slideRoot.localPosition;
            drvWinSlideLocalDelta = drvDoor.InverseTransformVector(transform.TransformVector(new Vector3(0f, 0f, -0.33f)));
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

            // 1 & 2. ZERO-CAMERA ETS2 LIVE DASHBOARD SCREENS (saves 2 full URP 3D cameras for silky FPS on iGPUs!):
            //   - Top Dashboard Screen (Dash_CCTV_Monitor)         -> ETS2 GPS Navigation (BLUE active road + BRIGHT GREEN bus arrow!)
            //   - Center Dashboard Screen (Dash_Multimedia_Screen) -> Real Kenyan FM Radio (Classic 105, Radio Jambo, Kiss 100, Citizen, etc.)
            Transform topGpsScreen = FindChildDeep("Dash_CCTV_Monitor");
            Transform radioScreen = FindChildDeep("Dash_Multimedia_Screen");
            // Mount a crisp, larger physical ETS2 GPS tablet cleanly over Dash_CCTV_Housing's actual world bounds
            // (never scale Dash_CCTV_Monitor directly — its glTFast mesh pivot is at (0,0,0), which would fling it forward!)
            Transform gpsTarget = topGpsScreen;
            if (topGpsScreen != null && !dashGpsScaled)
            {
                dashGpsScaled = true;
                var housing = FindChildDeep("Dash_CCTV_Housing") ?? topGpsScreen;
                var hRend = housing.GetComponent<Renderer>();
                Vector3 centerLoc = hRend != null
                    ? transform.InverseTransformPoint(hRend.bounds.center)
                    : new Vector3(0.939f, 1.845f, 5.797f);
                // Slightly larger & nudged inward/upward so it sits proudly on the right dash facing the driver!
                centerLoc += new Vector3(-0.045f, 0.035f, -0.025f);

                var tabletRoot = new GameObject("Ets2_DashGps_Tablet").transform;
                tabletRoot.SetParent(transform, false);
                tabletRoot.localPosition = centerLoc;
                Vector3 eyeLoc = cockpitCameraAnchor != null ? cockpitCameraAnchor.localPosition : new Vector3(0.58f, 2.05f, 4.95f);
                // Unity Quad front face is -Z, so point -Z directly toward driver's eyes!
                tabletRoot.localRotation = Quaternion.LookRotation((centerLoc - eyeLoc).normalized, Vector3.up);

                var gpsBezel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                gpsBezel.name = "GpsTabletBezel";
                DestroyImmediate(gpsBezel.GetComponent<Collider>());
                gpsBezel.transform.SetParent(tabletRoot, false);
                gpsBezel.transform.localPosition = new Vector3(0f, 0f, 0.008f);
                gpsBezel.transform.localScale = new Vector3(0.36f, 0.258f, 0.014f);
                var bMat = new Material(unlitShader);
                if (bMat.HasProperty("_BaseColor")) bMat.SetColor("_BaseColor", new Color(0.06f, 0.08f, 0.11f, 1f));
                bMat.color = new Color(0.06f, 0.08f, 0.11f, 1f);
                var bMr = gpsBezel.GetComponent<Renderer>();
                bMr.sharedMaterial = bMat;
                bMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
                screen.name = "GpsTabletScreen";
                DestroyImmediate(screen.GetComponent<Collider>());
                screen.transform.SetParent(tabletRoot, false);
                screen.transform.localPosition = new Vector3(0f, 0f, -0.002f);
                screen.transform.localScale = new Vector3(0.338f, 0.238f, 1f);
                var sMr = screen.GetComponent<Renderer>();
                sMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                gpsTarget = screen.transform;
                var origMr = topGpsScreen.GetComponent<Renderer>();
                if (origMr != null) origMr.enabled = false;
            }

            // 1B. 2026 MODERN FULL-TFT DIGITAL INSTRUMENT CLUSTER (replaces old analog dials & needles over Dash_InstrumentCluster!)
            Transform clusterTarget = null;
            var oldCluster = transform.Find("Ets2_DigitalCluster_TFT");
            if (oldCluster != null) DestroyImmediate(oldCluster.gameObject);
            Transform origCluster = FindChildDeep("Dash_InstrumentCluster");
            if (origCluster != null)
            {
                Vector3 cCenter = new(0.409f, 1.595f, 5.764f);
                var cmf = origCluster.GetComponent<MeshFilter>();
                if (cmf != null && cmf.sharedMesh != null)
                {
                    var mb = cmf.sharedMesh.bounds;
                    Vector3 mn = Vector3.positiveInfinity, mx = Vector3.negativeInfinity;
                    for (int ix = 0; ix < 2; ix++)
                        for (int iy = 0; iy < 2; iy++)
                            for (int iz = 0; iz < 2; iz++)
                            {
                                Vector3 pt = transform.InverseTransformPoint(origCluster.TransformPoint(new Vector3(
                                    ix == 0 ? mb.min.x : mb.max.x,
                                    iy == 0 ? mb.min.y : mb.max.y,
                                    iz == 0 ? mb.min.z : mb.max.z)));
                                mn = Vector3.Min(mn, pt);
                                mx = Vector3.Max(mx, pt);
                            }
                    cCenter = new((mn.x + mx.x) * 0.5f, (mn.y + mx.y) * 0.5f, (mn.z + mx.z) * 0.5f - 0.010f);
                }

                var tftRoot = new GameObject("Ets2_DigitalCluster_TFT").transform;
                tftRoot.SetParent(transform, false);
                tftRoot.localPosition = cCenter;
                // Tilt front (-Z) gently upward toward driver's eyes matching Dash_InstrumentCluster's ~11.8 deg slope!
                tftRoot.localRotation = Quaternion.Euler(-11.8f, 0f, 0f);

                var cBezel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cBezel.name = "ClusterBezel";
                DestroyImmediate(cBezel.GetComponent<Collider>());
                cBezel.transform.SetParent(tftRoot, false);
                cBezel.transform.localPosition = new Vector3(0f, 0f, 0.008f);
                cBezel.transform.localScale = new Vector3(0.580f, 0.194f, 0.010f);
                var cbMat = new Material(unlitShader);
                if (cbMat.HasProperty("_BaseColor")) cbMat.SetColor("_BaseColor", new Color(0.03f, 0.04f, 0.06f, 1f));
                cbMat.color = new Color(0.03f, 0.04f, 0.06f, 1f);
                var cbMr = cBezel.GetComponent<Renderer>();
                cbMr.sharedMaterial = cbMat;
                cbMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var cScreen = GameObject.CreatePrimitive(PrimitiveType.Quad);
                cScreen.name = "ClusterTftScreen";
                DestroyImmediate(cScreen.GetComponent<Collider>());
                cScreen.transform.SetParent(tftRoot, false);
                cScreen.transform.localPosition = new Vector3(0f, 0f, -0.002f);
                cScreen.transform.localScale = new Vector3(0.566f, 0.180f, 1f);
                var csMr = cScreen.GetComponent<Renderer>();
                csMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                clusterTarget = cScreen.transform;

                var origCr = origCluster.GetComponent<Renderer>();
                if (origCr != null) origCr.enabled = false;
                foreach (var nm in new[] { "Needle_RPM", "Needle_Speedo", "Needle_RPM_Pivot", "Needle_Speedo_Pivot" })
                {
                    var nt = FindChildDeep(nm);
                    if (nt == null) continue;
                    foreach (var nr in nt.GetComponentsInChildren<Renderer>(true)) nr.enabled = false;
                }
            }
            dashScreens = GetComponent<EnaDashScreensRenderer>() ?? gameObject.AddComponent<EnaDashScreensRenderer>();
            dashScreens.Initialize(bus, this, gpsTarget, radioScreen, clusterTarget);

            Shader urpLitDash = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            EnaCoachCockpitPropsAndUniform.BuildDashboardFinishAndAccessories(
                transform, urpLitDash, unlitShader,
                out dashHazardGlowRend, out dashHazardGlowMat, out bobbleHeadPivot);

            // 2B. Photo-accurate Marcopolo G7 Left Cobra Mirror, Front V-Grille/Scania Emblem/Headlamps/Fogs/Placard & Executive Window Tint!
            Vector3 drvEyeRef = cockpitCameraAnchor != null ? cockpitCameraAnchor.localPosition : new Vector3(0.409f, 1.995f, 4.757f);
            var mirrorAnchors = EnaCoachFrontAndMirrorUpgrade.Apply(transform, urpLitDash, unlitShader, drvEyeRef);
            EnaCoachFrontAndMirrorUpgrade.UpdateDestinationPlacard(KenyaEts2JobBoard.CurrentDestinationName);

            // 3. LIVE LEFT & RIGHT SIDE MIRROR CAMERAS BOUND DIRECTLY TO BUILT-IN / REBUILT 3D COBRA MIRROR GLASS MESHES!
            //    Crisp 320x640, horizon-level pitch (2.0/2.4 deg instead of staring at ground!), 220m far view & wide 52/56 deg FOV!
            rtMirrorR = new RenderTexture(320, 640, 16, RenderTextureFormat.ARGB32) { name = "RT_MirrorR", filterMode = FilterMode.Bilinear, antiAliasing = 1, anisoLevel = 2 };
            rtMirrorL = new RenderTexture(320, 640, 16, RenderTextureFormat.ARGB32) { name = "RT_MirrorL", filterMode = FilterMode.Bilinear, antiAliasing = 1, anisoLevel = 2 };

            Transform mirGlassR = FindChildDeep("MirrorGlass_R");
            Transform mirGlassL = FindChildDeep("MirrorGlass_L");
            var rendR = mirGlassR ? mirGlassR.GetComponent<Renderer>() : null;
            var rendL = mirGlassL ? mirGlassL.GetComponent<Renderer>() : null;

            Vector3 mirRBase = rendR != null
                ? transform.InverseTransformPoint(rendR.bounds.center)
                : new Vector3(1.52f, 2.16f, 5.88f);
            Vector3 mirLBase = rendL != null
                ? transform.InverseTransformPoint(rendL.bounds.center)
                : new Vector3(-1.96f, 2.18f, 6.29f);
            // Position cleanly outside BOTH coach flanks (left cobra arm now extends cleanly to X=-1.96!) so body never blocks rear view!
            Vector3 camPosR = new(Mathf.Max(mirRBase.x + 0.14f,  1.64f), mirRBase.y + 0.04f, mirRBase.z - 0.24f);
            Vector3 camPosL = mirrorAnchors.rebuiltLeftMirror
                ? mirrorAnchors.leftCamLocalPos
                : new Vector3(Mathf.Min(mirLBase.x - 0.18f, -1.64f), mirLBase.y + 0.04f, Mathf.Min(mirLBase.z - 0.30f, 6.65f));

            camMirrorR = CreateMirrorCamera("LiveMirrorCam_R", camPosR, Quaternion.Euler(1.8f, 175.8f, 0f), rtMirrorR, 52f, 135f);
            camMirrorL = CreateMirrorCamera("LiveMirrorCam_L", camPosL, Quaternion.Euler(2.0f, 185.5f, 0f), rtMirrorL, 54f, 135f);

            Shader mirrorUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? unlitShader;
            BindLiveMirrorMesh(mirGlassR, rtMirrorR, mirrorUnlit);
            BindLiveMirrorMesh(mirGlassL, rtMirrorL, mirrorUnlit);

            // 4. BIG CRISP INTERIOR REAR-VIEW PASSENGER MIRROR (mounted above driver windscreen brow, looking straight back down VIP aisle!)
            rtPaxMirror = new RenderTexture(512, 224, 16, RenderTextureFormat.ARGB32) { name = "RT_PaxMirror", filterMode = FilterMode.Bilinear, antiAliasing = 1, anisoLevel = 4 };
            camPaxMirror = CreateMirrorCamera("LivePassengerMirrorCam", new Vector3(0.04f, 2.62f, 5.20f), Quaternion.Euler(9.5f, 180f, 0f), rtPaxMirror, 64f, 22f);
            var existingPaxMir = transform.Find("Interior_Passenger_Mirror");
            if (existingPaxMir != null) Destroy(existingPaxMir.gameObject);
            var paxMirRoot = new GameObject("Interior_Passenger_Mirror").transform;
            paxMirRoot.SetParent(transform, false);
            paxMirRoot.localPosition = new Vector3(0.14f, 2.66f, 5.56f);
            paxMirRoot.localRotation = Quaternion.Euler(10f, -18f, 0f);
            Shader litSh = Shader.Find("Universal Render Pipeline/Lit") ?? unlitShader;
            var bezelMat = new Material(litSh);
            if (bezelMat.HasProperty("_BaseColor")) bezelMat.SetColor("_BaseColor", new Color(0.07f, 0.08f, 0.09f, 1f));
            if (bezelMat.HasProperty("_Smoothness")) bezelMat.SetFloat("_Smoothness", 0.35f);
            var bezel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(bezel.GetComponent<Collider>()); // Strip collider BEFORE parenting under dynamic Rigidbody!
            bezel.name = "Bezel"; bezel.transform.SetParent(paxMirRoot, false);
            bezel.transform.localScale = new Vector3(0.68f, 0.21f, 0.024f);
            bezel.GetComponent<Renderer>().sharedMaterial = bezelMat;
            bezel.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var stalk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(stalk.GetComponent<Collider>());
            stalk.name = "MountStalk"; stalk.transform.SetParent(paxMirRoot, false);
            stalk.transform.localPosition = new Vector3(0f, 0.15f, 0.02f);
            stalk.transform.localScale = new Vector3(0.032f, 0.14f, 0.032f);
            stalk.GetComponent<Renderer>().sharedMaterial = bezelMat;
            stalk.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroyImmediate(glass.GetComponent<Collider>()); // Avoid concave MeshCollider on dynamic Rigidbody error!
            glass.name = "PaxMirrorGlass"; glass.transform.SetParent(paxMirRoot, false);
            glass.transform.localPosition = new Vector3(0f, 0f, -0.014f);
            glass.transform.localScale = new Vector3(-0.64f, 0.178f, 1f); // negative X = authentic horizontal mirror reflection!
            var pmMat = new Material(mirrorUnlit) { mainTexture = rtPaxMirror };
            if (pmMat.HasProperty("_BaseMap")) pmMat.SetTexture("_BaseMap", rtPaxMirror);
            if (pmMat.HasProperty("_BaseColor")) pmMat.SetColor("_BaseColor", new Color(1.22f, 1.22f, 1.22f, 1f)); // Gentle cabin brightness lift (below bloom threshold!)
            if (pmMat.HasProperty("_Cull")) pmMat.SetFloat("_Cull", (float)CullMode.Off);
            glass.GetComponent<Renderer>().sharedMaterial = pmMat;
            glass.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // NOTE: RenderOneUtilityCameraStaggered() populates all 3 mirrors smoothly across frames (zero GPU ring-buffer spike!).
        }

        private Camera CreateMirrorCamera(string nm, Vector3 localPos, Quaternion localRot, RenderTexture rt, float fov = 52f, float farClip = 135f)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var c = go.AddComponent<Camera>();
            c.fieldOfView = fov;
            c.nearClipPlane = 0.35f;
            c.farClipPlane = farClip;
            c.targetTexture = rt;
            c.depth = -10;
            c.enabled = false;
            ConfigureFastUtilityCamera(c);
            return c;
        }

        private static void ConfigureFastUtilityCamera(Camera c)
        {
            if (c == null) return;
            c.allowHDR = false;
            c.allowMSAA = false;
            c.useOcclusionCulling = true;
            var uac = c.GetUniversalAdditionalCameraData();
            if (uac != null)
            {
                uac.renderShadows = false;
                uac.renderPostProcessing = false;
                uac.requiresColorTexture = false;
                uac.requiresDepthTexture = false;
                uac.antialiasing = AntialiasingMode.None;
            }
        }

        private void BindLiveMirrorMesh(Transform glassMesh, RenderTexture rt, Shader mirrorShader)
        {
            if (glassMesh == null) return;
            var rend = glassMesh.GetComponent<Renderer>();
            if (rend == null) return;
            var mat = new Material(mirrorShader) { mainTexture = rt };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", rt);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Back);
            rend.sharedMaterial = mat;
        }

        private void RenderUtilityCameras()
        {
            if (camMirrorR) camMirrorR.Render();
            if (camMirrorL) camMirrorL.Render();
            if (camPaxMirror) camPaxMirror.Render();
        }

        private void RenderOneUtilityCameraStaggered()
        {
            // Skip mirror rendering in exterior cameras (Chase/Showcase/DriveBy/Boarding) for silky FPS!
            if ((cameraMode != 0 || boardingCamActive) && !showEts2MirrorHud) return;
            // Render at most 1 lightweight mirror camera every 3rd frame (prevents GPU ring-buffer pressure on iGPUs!)
            if (Time.frameCount < 10 || (rtFrameSkip % 3) != 0) return;
            int slot = (rtFrameSkip / 3) % 3;
            if (slot == 0)
            {
                if (camMirrorR) camMirrorR.Render();
            }
            else if (slot == 1)
            {
                if (camMirrorL) camMirrorL.Render();
            }
            else if (camPaxMirror)
            {
                camPaxMirror.Render();
            }
        }

        private Transform FindChildDeep(string targetName)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == targetName) return t;
            return null;
        }

        private float GetBaseCameraFov()
        {
            return cameraMode switch
            {
                0 => 79f, // [1] Wide Panoramic Real-Bus ETS2 RHD Executive Cockpit (full dash, wheel, dual windshields & top ENA name!)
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
        }

        private float speedFovCurrent;

        private void ApplyCameraFov()
        {
            if (mainCam == null) mainCam = Camera.main;
            if (mainCam == null) return;
            mainCam.nearClipPlane = (cameraMode == 0 || cameraMode == 8) ? 0.05f : 0.24f;
            float spd = bus != null ? bus.CurrentSpeedKmh : 0f;
            float maxBoost = cameraMode == 0 ? 7.5f : (cameraMode == 1 || cameraMode == 6 ? 10.5f : 4.0f);
            float targetSpeedFov = Mathf.InverseLerp(32f, 115f, spd) * maxBoost;
            speedFovCurrent = Mathf.Lerp(speedFovCurrent, targetSpeedFov, Time.deltaTime * 4.5f);
            mainCam.fieldOfView = Mathf.Clamp(GetBaseCameraFov() + fovZoomOffset + speedFovCurrent, 24f, 102f);
            // Hide driver's own seat backrest ONLY when seated inside ETS2 Cockpit POV (prevents headrest clipping!)
            if (driverSeatMeshObj) driverSeatMeshObj.SetActive(cameraMode != 0 || boardingCamActive || playerOnFoot);
        }

        private void ApplyTimeOfDayPreset()
        {
            if (mainCam == null) mainCam = Camera.main;
            // When driving inside the 41-Town First Kenya Map (KenyaTownStreets), let KenyaTimeOfDay drive the panoramic skybox, NFS post-FX & town lamps!
            if (KenyaTimeOfDay.Instance != null)
            {
                if (mainCam != null) mainCam.clearFlags = CameraClearFlags.Skybox;
                float targetHour = lightingPreset switch
                {
                    0 => 16.45f, // GOLDEN: Signature NFS/Forza late-afternoon golden Kenyan sun!
                    1 => 11.40f, // NOON: Bright equatorial Kenyan highland sun!
                    2 => 18.08f, // SUNSET: Dramatic crimson-amber NFS sunset & glowing streetlights!
                    _ => 21.40f  // NIGHT: NFS Neon Night with crisp HDR headlights, cat's-eyes & city lights!
                };
                KenyaTimeOfDay.Instance.SetClockHour(targetHour, silent: true);
                if (EnaCoachKenyaMapBridge.Instance != null)
                {
                    if (lightingPreset == 0) EnaCoachKenyaMapBridge.Instance.ConfigureNfsPostProcessing(-0.06f, 0.30f, 7f);
                    else if (lightingPreset == 1) EnaCoachKenyaMapBridge.Instance.ConfigureNfsPostProcessing(-0.08f, 0.24f, 3f);
                    else if (lightingPreset == 2) EnaCoachKenyaMapBridge.Instance.ConfigureNfsPostProcessing(0.10f, 0.56f, 20f);
                    else EnaCoachKenyaMapBridge.Instance.ConfigureNfsPostProcessing(0.24f, 0.78f, -8f);
                    EnaCoachKenyaMapBridge.Instance.RefreshSkyReflectionProbe();
                }
                return;
            }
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
            bool powerOn = bus != null && bus.IsElectricalPowerOn;
            if (!powerOn)
            {
                sideLightsOn = false;
                topLightsOn = false;
            }
            bool parkOn  = powerOn && bus.ParkingLightsOn;
            bool headOn  = powerOn && bus.HeadlightsOn;
            bool braking = powerOn && bus.BrakeLightsActive;
            bool revOn   = powerOn && bus.ReverseLightsActive;
            bool cabinOn = powerOn && bus.CabinLightsOn;
            bool blink   = powerOn && bus.BlinkPhaseOn;
            bool leftIndActive  = powerOn && bus.LeftIndicatorActive;
            bool rightIndActive = powerOn && bus.RightIndicatorActive;
            bool hazActive      = powerOn && bus.HazardsActive;
            bool leftSig  = leftIndActive && blink;
            bool rightSig = rightIndActive && blink;
            bool hazBlink = hazActive && blink;

            Color amberEmit    = new(1.00f, 0.50f, 0.02f);
            Color amberBaseOn  = new(1.00f, 0.68f, 0.06f);
            Color amberBaseOff = new(0.32f, 0.13f, 0.02f);

            // 1. REAL 3D FRONT & REAR INDEPENDENT LEFT [Q], RIGHT [E] & 4-WAY HAZARD [Z] TURN INDICATORS!
            SetLampMatList(turnLeftMats,  amberEmit, leftSig  ? 6.5f : 0.0f, leftSig  ? amberBaseOn : amberBaseOff);
            SetLampMatList(turnRightMats, amberEmit, rightSig ? 6.5f : 0.0f, rightSig ? amberBaseOn : amberBaseOff);
            SetLightEnabledList(leftTurnLights, leftSig);
            SetLightEnabledList(rightTurnLights, rightSig);
            SetLampMatList(dashHazardMats, new Color(1.0f, 0.08f, 0.04f), !powerOn ? 0.0f : (hazBlink ? 6.5f : (parkOn ? 1.2f : 0.1f)),
                hazBlink ? new Color(1.0f, 0.14f, 0.06f) : (!powerOn ? new Color(0.10f, 0.03f, 0.03f) : new Color(0.45f, 0.04f, 0.02f)));
            if (dashHazardGlowRend != null && dashHazardGlowMat != null)
            {
                bool showOverlay = powerOn && hazActive;
                if (dashHazardGlowRend.enabled != showOverlay) dashHazardGlowRend.enabled = showOverlay;
                if (showOverlay)
                {
                    Color hc = hazBlink ? new Color(1.0f, 0.96f, 0.92f, 1f) : new Color(0.32f, 0.08f, 0.06f, 1f);
                    if (dashHazardGlowMat.HasProperty("_BaseColor")) dashHazardGlowMat.SetColor("_BaseColor", hc);
                    dashHazardGlowMat.color = hc;
                }
            }

            // 2. SIDE DECO LIGHTS (controlled ONLY by DECO [G], AND ALL of them flash together during Hazard [Z] or Side Signal [Q/E]!)
            bool leftSideLit  = hazActive ? blink : (leftIndActive  ? blink : sideLightsOn);
            bool rightSideLit = hazActive ? blink : (rightIndActive ? blink : sideLightsOn);
            float leftSideEmit  = (hazActive || leftIndActive)  ? (leftSideLit  ? 7.2f : 0.0f) : (leftSideLit  ? 4.8f : 0.0f);
            float rightSideEmit = (hazActive || rightIndActive) ? (rightSideLit ? 7.2f : 0.0f) : (rightSideLit ? 4.8f : 0.0f);
            SetLampMatList(sideMarkerLeftMats,  amberEmit, leftSideEmit,  leftSideLit  ? amberBaseOn : amberBaseOff);
            SetLampMatList(sideMarkerRightMats, amberEmit, rightSideEmit, rightSideLit ? amberBaseOn : amberBaseOff);

            // 3. TOP FRONT WINDSCREEN DECO LIGHTS & TOP REAR ROOF LIGHTS (controlled ONLY by DECO [G] / TOP [T]!)
            bool topActive = powerOn && topLightsOn;
            SetLampMatList(topDecoWhiteMats, new Color(0.96f, 0.98f, 1.0f), topActive ? 7.2f : 0.0f,
                topActive ? new Color(1.0f, 0.99f, 0.95f) : new Color(0.28f, 0.30f, 0.32f));
            SetLampMatList(topDecoAmberMats, amberEmit, topActive ? 6.5f : 0.0f, topActive ? amberBaseOn : amberBaseOff);
            SetLampMatList(rearRoofRedMats, new Color(1.0f, 0.05f, 0.02f), topActive ? 6.2f : 0.0f,
                topActive ? new Color(1.0f, 0.10f, 0.04f) : new Color(0.22f, 0.02f, 0.02f));

            // 4. REAL 3D HEADLIGHTS, LOWER FOGS, EYEBROW DRLs, SCULPTED TAIL/BRAKE LIGHTS & 3RD BRAKE STRIP!
            SetLampMatList(headlightLensMats, new Color(0.96f, 0.98f, 1.0f), headOn ? 7.0f : 0.0f,
                headOn ? Color.white : new Color(0.26f, 0.29f, 0.32f));
            SetLampMatList(drlMats, new Color(0.96f, 0.98f, 1.0f), !powerOn ? 0.0f : (headOn ? 5.8f : (parkOn ? 4.6f : 0.5f)),
                !powerOn ? new Color(0.22f, 0.25f, 0.28f) : (parkOn ? Color.white : new Color(0.58f, 0.65f, 0.74f)));

            Color redEmit = new(1.0f, 0.04f, 0.02f);
            SetLampMatList(tailParkMats, redEmit, braking ? 6.5f : (parkOn ? 2.2f : 0.0f),
                braking ? new Color(1.0f, 0.12f, 0.05f) : (parkOn ? new Color(0.72f, 0.04f, 0.02f) : new Color(0.20f, 0.02f, 0.02f)));
            SetLampMatList(thirdBrakeMats, redEmit, braking ? 7.0f : 0.0f,
                braking ? new Color(1.0f, 0.10f, 0.04f) : new Color(0.20f, 0.02f, 0.02f));
            bool isDarkLights = KenyaTimeOfDay.Instance != null
                ? KenyaTimeOfDay.Instance.CurrentPreset != KenyaTimeOfDay.TimePreset.Day
                : lightingPreset >= 2;
            for (int i = 0; i < brakeGlowLights.Count; i++)
            {
                var bl = brakeGlowLights[i];
                if (bl == null) continue;
                bl.enabled = braking || (parkOn && isDarkLights);
                bl.intensity = braking ? (isDarkLights ? 14f : 4.5f) : (isDarkLights ? 3.2f : 0f);
            }

            // 5. REAL 3D REAR REVERSE BACKUP LIGHTS (Automatic in Reverse gear [R]!)
            SetLampMatList(reverseLightMats, new Color(0.98f, 0.99f, 1.0f), revOn ? 6.5f : 0.0f,
                revOn ? Color.white : new Color(0.68f, 0.72f, 0.76f));
            SetLightEnabledList(reverseGlowLights, revOn);

            // 6. INTERIOR CABIN VIP LIGHTS [I]
            SetLampMatList(cabinLedMats, new Color(1.0f, 0.88f, 0.58f), cabinOn ? 4.2f : 0.0f,
                cabinOn ? new Color(1.0f, 0.92f, 0.70f) : new Color(0.18f, 0.16f, 0.15f));
            foreach (var cl in cabinInteriorLights) if (cl != null) cl.enabled = cabinOn;

            // 7. DASHBOARD SWITCH-BANK & RIGHT-WING BACKLIGHTS (100% dark matte when ignition is OFF!)
            if (!dashBacklightInit || lastDashPowerOn != powerOn || lastDashParkOn != parkOn)
            {
                dashBacklightInit = true;
                lastDashPowerOn = powerOn;
                lastDashParkOn = parkOn;
                for (int i = 0; i < dashBacklightMats.Count; i++)
                {
                    var (m, bc, ec, hasE) = dashBacklightMats[i];
                    if (m == null) continue;
                    Color targetBase = powerOn ? bc : new Color(bc.r * 0.08f, bc.g * 0.08f, bc.b * 0.09f, bc.a);
                    Color targetEmit = powerOn ? ec * (parkOn ? 1.15f : 0.72f) : Color.black;
                    if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", targetBase);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", targetBase);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", targetBase);
                    if (hasE)
                    {
                        if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", targetEmit);
                        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", targetEmit);
                        if (m.HasProperty("_EmissiveFactor")) m.SetColor("_EmissiveFactor", targetEmit);
                    }
                }
            }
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
            if (!lightsRigBuilt) SetupCoachLightingRig();
            if (driverSlidingWindowPane == null) SetupDriverSlidingWindow();
            if (rtMirrorR == null) SetupLiveScreensAndMirrors();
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
            bool camNext = false, recenter = false, toggleBar = false, drvDoorKey = false, drvWinKey = false;
            bool sideLKey = false, topLKey = false, mirrorHudKey = false, advisorKey = false, todKey = false;
            bool lookToggleKey = false, escDisengageKey = false, gpsSizeKey = false, lkaKey = false, jobsKey = false, weatherKey = false;
            bool glanceLeftDown = false, glanceLeftHeld = false, glanceLeftUp = false;
            bool glanceRightDown = false, glanceRightHeld = false, glanceRightUp = false;
            bool glanceDeepLDown = false, glanceDeepRDown = false;
            float keyZoomTicks = 0f;
            int directCam = -1;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                camNext = kb.cKey.wasPressedThisFrame;
                recenter = kb.vKey.wasPressedThisFrame || kb.backslashKey.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame || kb.numpad8Key.wasPressedThisFrame;
                glanceLeftDown = kb.leftBracketKey.wasPressedThisFrame || kb.commaKey.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame;
                glanceLeftHeld = kb.leftBracketKey.isPressed || kb.commaKey.isPressed || kb.numpad4Key.isPressed;
                glanceLeftUp = kb.leftBracketKey.wasReleasedThisFrame || kb.commaKey.wasReleasedThisFrame || kb.numpad4Key.wasReleasedThisFrame;
                glanceRightDown = kb.rightBracketKey.wasPressedThisFrame || kb.periodKey.wasPressedThisFrame || kb.numpad6Key.wasPressedThisFrame;
                glanceRightHeld = kb.rightBracketKey.isPressed || kb.periodKey.isPressed || kb.numpad6Key.isPressed;
                glanceRightUp = kb.rightBracketKey.wasReleasedThisFrame || kb.periodKey.wasReleasedThisFrame || kb.numpad6Key.wasReleasedThisFrame;
                glanceDeepLDown = kb.numpad7Key.wasPressedThisFrame;
                glanceDeepRDown = kb.numpad9Key.wasPressedThisFrame;
                toggleBar = kb.f1Key.wasPressedThisFrame;
                mirrorHudKey = kb.f2Key.wasPressedThisFrame;
                advisorKey = kb.f3Key.wasPressedThisFrame;
                drvWinKey = kb.f4Key.wasPressedThisFrame;
                gpsSizeKey = kb.f7Key.wasPressedThisFrame;
                lkaKey = kb.f8Key.wasPressedThisFrame;
                jobsKey = kb.f9Key.wasPressedThisFrame;
                weatherKey = kb.f10Key.wasPressedThisFrame;
                if (kb.f12Key.wasPressedThisFrame)
                {
                    var eco = EnaCoachUpgradeAndEconomy.Instance;
                    if (eco != null)
                    {
                        if (eco.IsGarageOpen) eco.CloseAllModals();
                        else eco.OpenGarage(KenyaServiceGarageZone.ActivePlayerGarage);
                    }
                }
                lookToggleKey = kb.tabKey.wasPressedThisFrame;
                escDisengageKey = kb.escapeKey.wasPressedThisFrame;
                drvDoorKey = kb.fKey.wasPressedThisFrame;
                sideLKey = kb.gKey.wasPressedThisFrame;
                topLKey = kb.tKey.wasPressedThisFrame;
                todKey = kb.bKey.wasPressedThisFrame;
                if (kb.equalsKey.isPressed || kb.numpadPlusKey.isPressed) keyZoomTicks += Time.unscaledDeltaTime * 5.0f;
                if (kb.minusKey.isPressed || kb.numpadMinusKey.isPressed) keyZoomTicks -= Time.unscaledDeltaTime * 5.0f;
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
            recenter = Input.GetKeyDown(KeyCode.V) || Input.GetKeyDown(KeyCode.Backslash) || Input.GetKeyDown(KeyCode.Keypad5) || Input.GetKeyDown(KeyCode.Keypad8);
            glanceLeftDown = Input.GetKeyDown(KeyCode.LeftBracket) || Input.GetKeyDown(KeyCode.Comma) || Input.GetKeyDown(KeyCode.Keypad4);
            glanceLeftHeld = Input.GetKey(KeyCode.LeftBracket) || Input.GetKey(KeyCode.Comma) || Input.GetKey(KeyCode.Keypad4);
            glanceLeftUp = Input.GetKeyUp(KeyCode.LeftBracket) || Input.GetKeyUp(KeyCode.Comma) || Input.GetKeyUp(KeyCode.Keypad4);
            glanceRightDown = Input.GetKeyDown(KeyCode.RightBracket) || Input.GetKeyDown(KeyCode.Period) || Input.GetKeyDown(KeyCode.Keypad6);
            glanceRightHeld = Input.GetKey(KeyCode.RightBracket) || Input.GetKey(KeyCode.Period) || Input.GetKey(KeyCode.Keypad6);
            glanceRightUp = Input.GetKeyUp(KeyCode.RightBracket) || Input.GetKeyUp(KeyCode.Period) || Input.GetKeyUp(KeyCode.Keypad6);
            glanceDeepLDown = Input.GetKeyDown(KeyCode.Keypad7);
            glanceDeepRDown = Input.GetKeyDown(KeyCode.Keypad9);
            toggleBar = Input.GetKeyDown(KeyCode.F1);
            mirrorHudKey = Input.GetKeyDown(KeyCode.F2);
            advisorKey = Input.GetKeyDown(KeyCode.F3);
            drvWinKey = Input.GetKeyDown(KeyCode.F4);
            lookToggleKey = Input.GetKeyDown(KeyCode.Tab);
            escDisengageKey = Input.GetKeyDown(KeyCode.Escape);
            drvDoorKey = Input.GetKeyDown(KeyCode.F);
            sideLKey = Input.GetKeyDown(KeyCode.G);
            topLKey = Input.GetKeyDown(KeyCode.T);
            todKey = Input.GetKeyDown(KeyCode.B);
            if (Input.GetKey(KeyCode.Equals) || Input.GetKey(KeyCode.KeypadPlus)) keyZoomTicks += Time.unscaledDeltaTime * 5.0f;
            if (Input.GetKey(KeyCode.Minus) || Input.GetKey(KeyCode.KeypadMinus)) keyZoomTicks -= Time.unscaledDeltaTime * 5.0f;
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

            if (escDisengageKey)
            {
                if (EnaCoachUpgradeAndEconomy.AnyModalOpenStatic)
                {
                    EnaCoachUpgradeAndEconomy.Instance?.CloseAllModals();
                    EnaCoachPassengerManifest.Instance?.CloseAll();
                    return;
                }
                if (jobBoardOpen) { jobBoardOpen = false; IsJobBoardOpenStatic = false; return; }
                if (ets2MouseLook) SetMouseLookEnabled(false);
            }
            if (playerOnFoot || EnaCoachUpgradeAndEconomy.AnyModalOpenStatic)
            {
                if (jobsKey && EnaCoachKenyaMapBridge.IsActiveMapBridge && !EnaCoachUpgradeAndEconomy.AnyModalOpenStatic)
                    ToggleJobBoard();
                return;
            }

            if (directCam >= 0) SetCameraMode(directCam);
            else if (camNext) SetCameraMode(cameraMode + 1);
            if (recenter)
            {
                ResetCameraViewAndZoom();
                if (cameraMode == 0) ShowHudToast("LOOK FORWARD [V]", 1.0f);
            }
            // ETS2 hybrid hold/tap junction glance (quick tap latches, hold > 0.24s and release glides smoothly back to center!)
            if (cameraMode == 0 && !EnaCoachKenyaMapBridge.IsFullMapOpenStatic && !jobBoardOpen)
            {
                if (glanceLeftDown)
                {
                    if (glanceLatched && glanceDir < 0) { glanceDir = 0; glanceLatched = false; glanceReturning = true; }
                    else { glanceDir = -1; glanceLatched = false; glanceReturning = false; glanceHoldTimer = 0f; }
                }
                else if (glanceRightDown)
                {
                    if (glanceLatched && glanceDir > 0) { glanceDir = 0; glanceLatched = false; glanceReturning = true; }
                    else { glanceDir = 1; glanceLatched = false; glanceReturning = false; glanceHoldTimer = 0f; }
                }
                else if (glanceDeepLDown) SetJunctionGlance(-2, latch: true);
                else if (glanceDeepRDown) SetJunctionGlance(2, latch: true);

                if (glanceDir == -1 && glanceLeftHeld) glanceHoldTimer += Time.unscaledDeltaTime;
                else if (glanceDir == 1 && glanceRightHeld) glanceHoldTimer += Time.unscaledDeltaTime;

                if (glanceDir == -1 && glanceLeftUp && !glanceLeftHeld)
                {
                    if (glanceHoldTimer <= 0.24f) { glanceLatched = true; glanceAutoRecenterTimer = 0f; }
                    else { glanceDir = 0; glanceReturning = true; }
                }
                else if (glanceDir == 1 && glanceRightUp && !glanceRightHeld)
                {
                    if (glanceHoldTimer <= 0.24f) { glanceLatched = true; glanceAutoRecenterTimer = 0f; }
                    else { glanceDir = 0; glanceReturning = true; }
                }
            }
            if (toggleBar) showControlBar = !showControlBar;
            if (lookToggleKey) SetMouseLookEnabled(!ets2MouseLook);
            if (gpsSizeKey)
            {
                gpsSizeMode = (gpsSizeMode + 1) % 4;
                string lbl = gpsSizeMode == 0 ? "BIG" : (gpsSizeMode == 1 ? "EXTRA LARGE" : (gpsSizeMode == 2 ? "COMPACT" : "HIDDEN"));
                ShowHudToast($"GPS MAP SIZE: {lbl} [F7]", 1.8f);
            }
            if (lkaKey && bus != null)
            {
                bus.ToggleLaneKeepAssist();
                ShowHudToast(bus.laneKeepAssistEnabled ? "HIGHWAY LANE-KEEP ASSIST: ON [F8]" : "HIGHWAY LANE-KEEP ASSIST: OFF [F8]", 2.0f);
            }
            if (jobsKey && EnaCoachKenyaMapBridge.IsActiveMapBridge)
            {
                ToggleJobBoard();
            }
            if (weatherKey && KenyaWeatherSystem.Instance != null)
            {
                KenyaWeatherSystem.Instance.CycleWeatherPhase(showToast: true);
            }
            if (Mathf.Abs(keyZoomTicks) > 0.0005f) ApplyZoomDelta(keyZoomTicks);
            if (mirrorHudKey) ToggleMirrorHud();
            if (advisorKey) ToggleRouteAdvisor();
            if (drvDoorKey) ToggleDriverDoor();
            if (drvWinKey) ToggleDriverWindow();
            if (sideLKey) ToggleSideLights();
            if (topLKey) ToggleTopLights();
            if (todKey) CycleLightingTime();
        }

        private void AnimateCockpitAndRig()
        {
            float dt = Time.deltaTime;
            smoothSpeed = Mathf.Lerp(smoothSpeed, bus.CurrentSpeedKmh, dt * 8f);
            smoothRpm = Mathf.Lerp(smoothRpm, bus.EngineRpm, dt * 9f);

            // 1. TRUE FLAT-PLANE SCANIA STEERING WHEEL (proportional to real front-wheel deflection: +/-540 deg full parking lock,
            //    calm realistic turns on highways — around tilted column local Y axis!)
            if (steeringWheelPivot != null)
            {
                float targetWheelDeg = bus.Ets2Mode ? bus.VisualSteerWheelDeg : (bus.SmoothedSteer * 540f);
                smoothWheelAngle = Mathf.Lerp(smoothWheelAngle, targetWheelDeg, 1f - Mathf.Exp(-18f * dt));
                float wheelTremor = 0f;
                if (bus.IsCranking)
                    wheelTremor = Mathf.Sin(Time.time * 24f) * 0.45f;
                else if (engineCatchImpulse > 0.001f)
                    wheelTremor = Mathf.Sin(Time.time * 18f) * 0.65f * engineCatchImpulse;
                else if (engineStopImpulse > 0.001f)
                    wheelTremor = Mathf.Sin(Time.time * 16f) * 0.35f * engineStopImpulse;
                steeringWheelPivot.localRotation = steerBaseRot * Quaternion.Euler(0f, smoothWheelAngle + wheelTremor, 0f);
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

            // 6. Right-Hand Driver Door [F] + Horizontal Sliding Driver Window [F4]
            drvDoorAnim = Mathf.MoveTowards(drvDoorAnim, driverDoorOpen ? 1f : 0f, dt * 2.4f);
            if (driverDoorPivot != null)
                driverDoorPivot.localRotation = drvDoorBaseRot * Quaternion.Euler(0f, -72f * Mathf.SmoothStep(0f, 1f, drvDoorAnim), 0f);

            drvWinAnim = Mathf.MoveTowards(drvWinAnim, driverWindowOpen ? 1f : 0f, dt * 2.6f);
            if (driverSlidingWindowPane != null)
                driverSlidingWindowPane.localPosition = drvWinClosedLocalPos + drvWinSlideLocalDelta * Mathf.SmoothStep(0f, 1f, drvWinAnim);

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
            if (bus.WipersOn)
            {
                wiperPhase += dt * 3.6f;
                int halfCycle = Mathf.FloorToInt(wiperPhase / Mathf.PI);
                if (halfCycle != lastWiperHalfCycle)
                {
                    lastWiperHalfCycle = halfCycle;
                    GetComponent<VolvoBusAudioDriver>()?.PlayWiperSweep((halfCycle & 1) == 0);
                }
            }
            else
            {
                wiperPhase = Mathf.MoveTowards(wiperPhase, 0f, dt * 4.5f);
                lastWiperHalfCycle = -1;
            }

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
                float glanceSuppress = Mathf.Lerp(1f, 0f, Mathf.InverseLerp(10f, 35f, Mathf.Abs(lookYaw)));
                steerLookYaw = Mathf.Lerp(steerLookYaw, bus.DriverSteer01 * (3.2f + speed01 * 1.4f) * glanceSuppress, lookAlpha);
            }
        }

        public void ShowHudToast(string msg, float duration = 2.8f)
        {
            lookToastText = msg;
            lookToastTimer = duration;
        }

        private bool IsPointerOverHud(Vector2 mousePos)
        {
            if (EnaCoachKenyaMapBridge.IsFullMapOpenStatic || jobBoardOpen || EnaCoachUpgradeAndEconomy.AnyModalOpenStatic) return true;
            if (showControlBar && mousePos.y <= 44f) return true;
            if (mousePos.y >= Screen.height - 58f && mousePos.x <= 830f) return true;
            if (showRouteAdvisor && mousePos.x >= Screen.width - 324f && mousePos.y <= (showControlBar ? 164f : 138f)) return true;
            if (cameraMode == 0)
            {
                float pillBot = showControlBar ? 40f : 14f;
                float pillW = 218f;
                if (mousePos.x >= (Screen.width - pillW) * 0.5f && mousePos.x <= (Screen.width + pillW) * 0.5f &&
                    mousePos.y >= pillBot && mousePos.y <= pillBot + 28f)
                    return true;
            }
            if (gpsSizeMode != 3 && dashScreens != null && dashScreens.GpsTexture != null)
            {
                float gw = gpsSizeMode == 0 ? Mathf.Clamp(Screen.width * 0.305f, 360f, 480f)
                         : gpsSizeMode == 1 ? Mathf.Clamp(Screen.width * 0.435f, 490f, 680f)
                         : Mathf.Clamp(Screen.width * 0.22f, 260f, 320f);
                float baseH = showControlBar ? 38f : 12f;
                float gh = gw * (272f / 384f) + 26f;
                float extraY = (gpsDockRight && showRouteAdvisor) ? 180f : 0f;
                bool hitX = gpsDockRight ? (mousePos.x >= Screen.width - gw - 18f) : (mousePos.x <= gw + 18f);
                if (hitX && mousePos.y >= extraY && mousePos.y <= baseH + gh + extraY) return true;
            }
            return false;
        }

        private void LateUpdate()
        {
            if (mainCam == null) mainCam = Camera.main;
            if (mainCam == null) return;

            float dt = Time.deltaTime;
            float udt = Time.unscaledDeltaTime;
            if (scrollSuppressLookTimer > 0f) scrollSuppressLookTimer = Mathf.Max(0f, scrollSuppressLookTimer - udt);
            if (lookToastTimer > 0f) lookToastTimer = Mathf.Max(0f, lookToastTimer - udt);
            if (playerOnFoot)
            {
                if (driverSeatMeshObj && !driverSeatMeshObj.activeSelf) driverSeatMeshObj.SetActive(true);
                boardingCamActive = false;
                boardingCamBlend = 0f;
                return;
            }
            if (EnaCoachUpgradeAndEconomy.AnyModalOpenStatic) return;
            ApplyCameraFov();

            bool rmb = false, rmbDown = false, rmbUp = false;
            bool lmb = false, lmbDown = false, lmbUp = false;
            Vector2 delta = Vector2.zero;
            Vector2 mousePos = new(Screen.width * 0.5f, Screen.height * 0.5f);
            float scrollTicks = 0f;

#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null)
            {
                rmb = mouse.rightButton.isPressed;
                rmbDown = mouse.rightButton.wasPressedThisFrame;
                rmbUp = mouse.rightButton.wasReleasedThisFrame;
                lmb = mouse.leftButton.isPressed;
                lmbDown = mouse.leftButton.wasPressedThisFrame;
                lmbUp = mouse.leftButton.wasReleasedThisFrame;
                delta = mouse.delta.ReadValue();
                mousePos = mouse.position.ReadValue();
                float rawScroll = mouse.scroll.ReadValue().y;
                // Unity 6 UniformAcrossAllPlatforms reports ~1.0 per wheel notch (~0.15-1.5 per touchpad pinch step);
                // normalize raw Win32 WHEEL_DELTA (>=24) gracefully if a driver bypasses uniform scaling.
                scrollTicks = Mathf.Abs(rawScroll) >= 24f ? (rawScroll / 120f) : rawScroll;
            }
            // Direct 2-finger touchscreen pinch-to-zoom support if a touch digitizer is active!
            var touch = Touchscreen.current;
            if (touch != null && touch.touches.Count >= 2 && touch.touches[0].press.isPressed && touch.touches[1].press.isPressed)
            {
                float dNow = Vector2.Distance(touch.touches[0].position.ReadValue(), touch.touches[1].position.ReadValue());
                if (prevTouchPinchDist > 0f)
                {
                    float pinchDelta = (dNow - prevTouchPinchDist) / 48f;
                    if (Mathf.Abs(pinchDelta) > 0.002f) scrollTicks += pinchDelta;
                }
                prevTouchPinchDist = dNow;
            }
            else
            {
                prevTouchPinchDist = -1f;
            }
#else
            rmb = Input.GetMouseButton(1);
            rmbDown = Input.GetMouseButtonDown(1);
            rmbUp = Input.GetMouseButtonUp(1);
            lmb = Input.GetMouseButton(0);
            lmbDown = Input.GetMouseButtonDown(0);
            lmbUp = Input.GetMouseButtonUp(0);
            delta = new Vector2(Input.GetAxis("Mouse X") * 12f, Input.GetAxis("Mouse Y") * 12f);
            mousePos = Input.mousePosition;
            scrollTicks = Input.GetAxis("Mouse ScrollWheel") * 10f;
#endif
            // Fallback to IMGUI EventType.ScrollWheel (captures Windows Precision Touchpad Ctrl+Scroll pinch reliably!)
            if (Mathf.Abs(scrollTicks) < 0.001f && Mathf.Abs(pendingGuiScroll) > 0.001f)
                scrollTicks = pendingGuiScroll;
            pendingGuiScroll = 0f;

            bool mapOpen = EnaCoachKenyaMapBridge.IsFullMapOpenStatic || jobBoardOpen
                || (KenyaStreetSim.NairobiHub.EnaCoachNairobiHubBridge.Instance != null
                    && KenyaStreetSim.NairobiHub.EnaCoachNairobiHubBridge.Instance.IsMapMenuOpen);
            bool pointerInViewport = !mapOpen && mousePos.x >= 0f && mousePos.x <= Screen.width && mousePos.y >= 0f && mousePos.y <= Screen.height;
            bool pointerInView = pointerInViewport && !IsPointerOverHud(mousePos);

            // Apply universal touchpad-pinch / scroll zoom in EVERY camera mode whenever pointer is inside viewport!
            if (pointerInViewport && Mathf.Abs(scrollTicks) > 0.0005f)
            {
                ApplyZoomDelta(scrollTicks);
            }

            // ONE-TAP DISENGAGE / TOGGLE for mouse & laptop touchpad look (strictly above bottom HUD bar & off HUD panels)!
            // Single quick tap (<=0.32s, <=12px drift) disengages continuous mouse/touchpad activity immediately.
            // Deliberate click-and-drag (>12px) orbits smoothly without toggling free-look!
            if (lmbDown && pointerInView)
            {
                lmbTapCandidate = true;
                dragStartedInView = true;
                lmbPressTime = Time.unscaledTime;
                lmbPressPos = mousePos;
            }
            if (lmb && lmbTapCandidate && (mousePos - lmbPressPos).sqrMagnitude > 144f)
            {
                lmbTapCandidate = false;
            }
            if (lmbUp)
            {
                if (lmbTapCandidate && (Time.unscaledTime - lmbPressTime) <= 0.32f && pointerInView)
                {
                    SetMouseLookEnabled(!ets2MouseLook);
                }
                lmbTapCandidate = false;
                if (!rmb) dragStartedInView = false;
            }

            // Right-click quick tap recenters view & zoom cleanly; RMB-hold-drag provides instant temporary look even when disengaged!
            if (rmbDown && pointerInView)
            {
                rmbTapCandidate = true;
                dragStartedInView = true;
                rmbPressTime = Time.unscaledTime;
                rmbPressPos = mousePos;
            }
            if (rmb && rmbTapCandidate && (mousePos - rmbPressPos).sqrMagnitude > 100f)
            {
                rmbTapCandidate = false;
            }
            if (rmbUp)
            {
                if (rmbTapCandidate && (Time.unscaledTime - rmbPressTime) <= 0.28f && pointerInView)
                {
                    ResetCameraViewAndZoom();
                }
                rmbTapCandidate = false;
                if (!lmb) dragStartedInView = false;
            }

            // Smooth exponential damping for all zoom parameters (silky touchpad pinch / wheel zoom!)
            float zoomAlpha = 1f - Mathf.Exp(-12f * Mathf.Max(dt, 0.001f));
            orbitDist = Mathf.Lerp(orbitDist, targetOrbitDist, zoomAlpha);
            topDownHeight = Mathf.Lerp(topDownHeight, targetTopDownHeight, zoomAlpha);
            showcaseZoomScale = Mathf.Lerp(showcaseZoomScale, targetShowcaseZoomScale, zoomAlpha);
            fovZoomOffset = Mathf.Lerp(fovZoomOffset, targetFovZoomOffset, zoomAlpha);

            bool validDelta = Time.frameCount > 4 && delta.sqrMagnitude < 4000f && scrollSuppressLookTimer <= 0f;
            bool rmbDrag = rmb && !rmbTapCandidate && dragStartedInView;
            bool lmbDrag = lmb && !lmbTapCandidate && dragStartedInView;
            bool freeLookActive = validDelta && ((ets2MouseLook && pointerInView && !lmb) || rmbDrag);

            if (!chaseHeadingInit)
            {
                chaseHeadingYaw = transform.eulerAngles.y;
                chaseSmoothY = transform.position.y;
                chaseHeadingInit = true;
            }
            chaseHeadingYaw = Mathf.SmoothDampAngle(chaseHeadingYaw, transform.eulerAngles.y, ref chaseYawVel, 0.17f);
            chaseSmoothY = Mathf.Lerp(chaseSmoothY, transform.position.y, 1f - Mathf.Exp(-2.2f * dt));

            // BUSSID-style automatic side-door boarding view: when stopped at a station & passenger door [O] is open,
            // smoothly swing camera outside the left (door) side to watch passengers enter & loader stow luggage!
            bool doorNow = bus != null && bus.DoorOpen;
            if (!doorNow) boardingCamDismissedForThisOpen = false;
            bool wantBoardingCam = doorNow && !boardingCamDismissedForThisOpen &&
                                   bus != null && bus.CurrentSpeedKmh < 3.5f &&
                                   BusStageZone.AnyPlayerInsideStage;
            if (wantBoardingCam != boardingCamActive)
            {
                boardingCamActive = wantBoardingCam;
                if (driverSeatMeshObj) driverSeatMeshObj.SetActive(cameraMode != 0 || boardingCamActive);
            }
            boardingCamBlend = Mathf.MoveTowards(boardingCamBlend, boardingCamActive ? 1f : 0f, dt * 3.0f);

            // Track engine ignition transitions for authentic diesel crank/catch/shutdown cabin feel (ignore teleports!)
            if (bus != null)
            {
                bool runNow = bus.EngineRunning;
                bool teleported = engineFeelInit && (transform.position - prevFeelPos).sqrMagnitude > 25f;
                if (engineFeelInit && !teleported)
                {
                    if (runNow && !prevFeelRunning) engineCatchImpulse = 1f;
                    else if (!runNow && prevFeelRunning && !bus.IsCranking) engineStopImpulse = 0.8f;
                }
                engineFeelInit = true;
                prevFeelRunning = runNow;
                prevFeelPos = transform.position;
                if (engineCatchImpulse > 0f) engineCatchImpulse = Mathf.MoveTowards(engineCatchImpulse, 0f, dt * 1.85f);
                if (engineStopImpulse > 0f) engineStopImpulse = Mathf.MoveTowards(engineStopImpulse, 0f, dt * 2.4f);

                // Underdamped 2-axis harmonic spring physics for the Simba dashboard bobblehead doll!
                if (bobbleHeadPivot != null && dt > 0.0001f && cameraMode == 0)
                {
                    float sDt = Mathf.Min(dt, 0.04f);
                    float tB = Time.time;
                    float tgtPitch = -filteredFwdAccel * 3.0f - filteredVertVel * 4.2f;
                    float tgtRoll = filteredLatAccel * 3.4f;
                    if (bus.IsCranking)
                    {
                        tgtPitch += Mathf.Sin(tB * 29f) * 14f;
                        tgtRoll += Mathf.Sin(tB * 23f) * 10f;
                    }
                    else if (runNow)
                    {
                        float idleW = 1f - Mathf.InverseLerp(2f, 10f, bus.CurrentSpeedKmh);
                        tgtPitch += Mathf.Sin(tB * 5.2f) * (2.6f * idleW);
                        tgtRoll += Mathf.Sin(tB * 3.7f) * (1.8f * idleW);
                    }
                    if (engineCatchImpulse > 0.001f)
                    {
                        float imp = engineCatchImpulse * engineCatchImpulse;
                        tgtPitch += 18f * imp;
                        tgtRoll += Mathf.Sin(tB * 19f) * 12f * imp;
                    }
                    if (engineStopImpulse > 0.001f)
                    {
                        float imp = engineStopImpulse * engineStopImpulse;
                        tgtPitch += Mathf.Sin(tB * 16f) * 10f * imp;
                        tgtRoll -= 9f * imp;
                    }
                    const float stiffness = 56f;
                    const float damping = 4.0f;
                    bobblePitchVel += ((tgtPitch - bobblePitch) * stiffness - bobblePitchVel * damping) * sDt;
                    bobbleRollVel += ((tgtRoll - bobbleRoll) * stiffness - bobbleRollVel * damping) * sDt;
                    bobblePitch = Mathf.Clamp(bobblePitch + bobblePitchVel * sDt, -24f, 24f);
                    bobbleRoll = Mathf.Clamp(bobbleRoll + bobbleRollVel * sDt, -20f, 20f);
                    bobbleHeadPivot.localRotation = Quaternion.Euler(bobblePitch, bobbleRoll * 0.25f, -bobbleRoll);
                }
            }

            float lookMult = EnaCoachCabinTvAndSettings.Instance != null ? EnaCoachCabinTvAndSettings.Instance.LookSensitivity : 1.0f;
            if (cameraMode == 0 && cockpitCameraAnchor != null)
            {
                // [1] Commanding Forward-Balanced ETS2 RHD Driver Cockpit (LMB/RMB touchpad drag + mouse-look + junction glance + head-lean!)
                bool cockpitDrag = validDelta && (rmbDrag || lmbDrag);
                bool cockpitMouse = validDelta && ets2MouseLook && pointerInView && !lmb;
                if (cockpitDrag || (cockpitMouse && Mathf.Abs(delta.x) > 0.01f))
                {
                    if (glanceDir != 0 && (cockpitDrag || Mathf.Abs(delta.x) > 18f))
                    {
                        glanceDir = 0;
                        glanceLatched = false;
                        glanceReturning = false;
                    }
                    if (glanceReturning && (cockpitDrag || Mathf.Abs(delta.x) > 4f))
                        glanceReturning = false;
                    if (glanceDir == 0)
                    {
                        float sensX = (cockpitDrag ? 0.38f : 0.20f) * lookMult;
                        float sensY = (cockpitDrag ? 0.20f : 0.12f) * lookMult;
                        lookYaw = Mathf.Clamp(lookYaw + delta.x * sensX, -128f, 128f);
                        lookPitch = Mathf.Clamp(lookPitch - delta.y * sensY, -24f, 22f);
                    }
                }
                else if (cockpitMouse && glanceDir == 0 && Mathf.Abs(delta.y) > 0.01f)
                {
                    lookPitch = Mathf.Clamp(lookPitch - delta.y * 0.12f * lookMult, -24f, 22f);
                }

                // Smooth ETS2 quick-glance sweep & automatic recenter once accelerating straight past a junction
                if (glanceDir != 0)
                {
                    float targetGlance = glanceDir switch { -2 => -108f, -1 => -84f, 1 => 84f, 2 => 108f, _ => 0f };
                    float gAlpha = 1f - Mathf.Exp(-11.5f * Mathf.Max(udt, 0.001f));
                    lookYaw = Mathf.Lerp(lookYaw, targetGlance, gAlpha);
                    lookPitch = Mathf.Lerp(lookPitch, -1.5f, gAlpha);
                    if (glanceLatched && bus != null && bus.CurrentSpeedKmh > 22f && Mathf.Abs(bus.DriverSteer01) < 0.10f)
                    {
                        glanceAutoRecenterTimer += udt;
                        if (glanceAutoRecenterTimer >= 1.2f) { glanceDir = 0; glanceLatched = false; glanceReturning = true; glanceAutoRecenterTimer = 0f; }
                    }
                    else
                    {
                        glanceAutoRecenterTimer = 0f;
                    }
                }
                else if (glanceReturning)
                {
                    float gAlpha = 1f - Mathf.Exp(-10.5f * Mathf.Max(udt, 0.001f));
                    lookYaw = Mathf.Lerp(lookYaw, 0f, gAlpha);
                    lookPitch = Mathf.Lerp(lookPitch, 0f, gAlpha);
                    if (Mathf.Abs(lookYaw) < 0.4f && Mathf.Abs(lookPitch) < 0.4f)
                    {
                        lookYaw = 0f;
                        lookPitch = 0f;
                        glanceReturning = false;
                    }
                }

                // Smooth ETS2 forward/sideways head-lean past the solid B-pillar (Z=4.94) & driver curtain (Z=5.18)
                // directly into the crystal-clear side windows (Z=5.20..6.31) whenever glancing/looking left or right!
                float effYaw = lookYaw + steerLookYaw;
                float tR = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18f, 78f, effYaw));
                float deepR = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(82f, 118f, effYaw));
                float tL = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18f, 78f, -effYaw));
                float deepL = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(82f, 118f, -effYaw));
                Vector3 targetLean = new(
                    (0.54f * tR + 0.16f * deepR) - (0.68f * tL + 0.24f * deepL),
                    -0.12f * tR - 0.08f * tL,
                    Mathf.Max(0.98f * tR + 0.08f * deepR, 1.18f * tL + 0.08f * deepL));
                float leanAlpha = 1f - Mathf.Exp(-10.5f * Mathf.Max(udt, 0.001f));
                headLeanLocalOffset = Vector3.Lerp(headLeanLocalOffset, targetLean, leanAlpha);
                glanceFovBoost = Mathf.Lerp(glanceFovBoost, 10f * Mathf.Max(tR, tL), leanAlpha);

                // Plush brief ignition-crank & catch rock ONLY (rock-steady 0.000 shake while idling at station or driving!)
                float engY = 0f, engPitch = 0f, engRoll = 0f;
                if (bus != null)
                {
                    float tNow = Time.time;
                    if (bus.IsCranking)
                    {
                        engY += Mathf.Sin(tNow * 24f) * 0.0016f;
                        engRoll += Mathf.Sin(tNow * 24f + 1.0f) * 0.14f;
                        engPitch += Mathf.Cos(tNow * 24f) * 0.07f;
                    }
                    if (engineCatchImpulse > 0.001f)
                    {
                        float imp = engineCatchImpulse * engineCatchImpulse;
                        engY += Mathf.Sin(tNow * 18f) * 0.0022f * imp;
                        engRoll += Mathf.Sin(tNow * 17f) * 0.28f * imp;
                        engPitch -= 0.14f * imp;
                    }
                    if (engineStopImpulse > 0.001f)
                    {
                        float imp = engineStopImpulse * engineStopImpulse;
                        engY += Mathf.Sin(tNow * 15f) * 0.0012f * imp;
                        engRoll += Mathf.Sin(tNow * 15f) * 0.18f * imp;
                    }
                }

                Vector3 airOffset = transform.up * (seatBounceY + engY);
                mainCam.transform.position = cockpitCameraAnchor.position + transform.TransformVector(headLeanLocalOffset) + airOffset;
                mainCam.transform.rotation = cockpitCameraAnchor.rotation
                    * Quaternion.Euler(lookPitch + seatPitchNod + engPitch, lookYaw + steerLookYaw, seatRollLean + engRoll);
                mainCam.fieldOfView = Mathf.Clamp(GetBaseCameraFov() + fovZoomOffset + glanceFovBoost, 24f, 106f);
            }
            else if (cameraMode == 1)
            {
                // [2] Official ETS2 Behind-Coach Follow Chase Cam (360 orbit + smooth pinch/scroll distance zoom!)
                bool orbitActive = validDelta && ((ets2MouseLook && pointerInView && !lmb) || rmbDrag || lmbDrag);
                if (orbitActive)
                {
                    float sens = ((rmbDrag || lmbDrag) ? 0.30f : 0.18f) * lookMult;
                    orbitYaw += delta.x * sens;
                    orbitPitch = Mathf.Clamp(orbitPitch - delta.y * (sens * 0.72f), -4f, 52f);
                }
                Quaternion q = Quaternion.Euler(orbitPitch, chaseHeadingYaw + orbitYaw, 0f);
                // Keep chase pivot Y gently road-damped so the coach's plush pneumatic air-ride springing is visibly smooth from outside!
                Vector3 pivot = new(transform.position.x, chaseSmoothY + 2.25f, transform.position.z);
                Vector3 desired = pivot - (q * Vector3.forward) * orbitDist;
                desired.y = Mathf.Max(0.85f, desired.y);
                mainCam.transform.position = ResolveCameraOcclusion(pivot, desired);
                mainCam.transform.LookAt(pivot + (Quaternion.Euler(0f, chaseHeadingYaw, 0f) * Vector3.forward) * 2.5f);
                mainCam.fieldOfView = GetBaseCameraFov();
            }
            else if (cameraMode == 2)
            {
                // [3] Official ETS2 Top-Down Overhead Parking / Terminal Maneuver Cam (zoomable height!)
                Quaternion hq = Quaternion.Euler(0f, chaseHeadingYaw, 0f);
                float backOff = -5.5f * (topDownHeight / 19.5f);
                Vector3 tdPivot = transform.position + Vector3.up * 2.6f;
                Vector3 tdDesired = transform.position + hq * new Vector3(0f, topDownHeight, backOff);
                mainCam.transform.position = ResolveCameraOcclusion(tdPivot, tdDesired);
                mainCam.transform.LookAt(transform.position + hq * new Vector3(0f, 1.0f, 0.5f));
                mainCam.fieldOfView = GetBaseCameraFov();
            }
            else if (cameraMode == 3)
            {
                // [4] Official ETS2 Roof-Top Highway Cam
                mainCam.transform.position = transform.TransformPoint(new Vector3(0f, 4.18f, 4.4f));
                mainCam.transform.rotation = transform.rotation * Quaternion.Euler(7.5f, 0f, 0f);
                mainCam.fieldOfView = Mathf.Clamp(GetBaseCameraFov() + fovZoomOffset, 24f, 100f);
            }
            else if (cameraMode == 4)
            {
                // [5] Official ETS2 Right-Side Lean-Out Driver Window Reversing Cam (looks back along right flank & wheels!)
                if (freeLookActive)
                {
                    lookYaw = Mathf.Clamp(lookYaw + delta.x * 0.18f * lookMult, -55f, 55f);
                    lookPitch = Mathf.Clamp(lookPitch - delta.y * 0.12f * lookMult, -20f, 20f);
                }
                mainCam.transform.position = ResolveCameraOcclusion(transform.TransformPoint(new Vector3(0.55f, 2.22f, 5.10f)), transform.TransformPoint(new Vector3(1.62f, 2.22f, 5.10f)));
                mainCam.transform.rotation = transform.rotation * Quaternion.Euler(9.5f + lookPitch, 173.5f + lookYaw, 0f);
                mainCam.fieldOfView = Mathf.Clamp(GetBaseCameraFov() + fovZoomOffset, 24f, 100f);
            }
            else if (cameraMode == 5)
            {
                // [6] NEW ETS2 Left-Side Passenger Flank / Curb Lean-Out Cam (looks back along left flank, door & rear dual wheels!)
                if (freeLookActive)
                {
                    lookYaw = Mathf.Clamp(lookYaw + delta.x * 0.18f * lookMult, -55f, 55f);
                    lookPitch = Mathf.Clamp(lookPitch - delta.y * 0.12f * lookMult, -20f, 20f);
                }
                mainCam.transform.position = ResolveCameraOcclusion(transform.TransformPoint(new Vector3(-0.65f, 2.22f, 5.10f)), transform.TransformPoint(new Vector3(-1.62f, 2.22f, 5.10f)));
                mainCam.transform.rotation = transform.rotation * Quaternion.Euler(9.5f + lookPitch, 186.5f + lookYaw, 0f);
                mainCam.fieldOfView = Mathf.Clamp(GetBaseCameraFov() + fovZoomOffset, 24f, 100f);
            }
            else if (cameraMode == 6)
            {
                // [7] Official ETS2 Front Bumper Highway Dashcam (right above KDL 166V)
                mainCam.transform.position = transform.TransformPoint(new Vector3(0f, 1.12f, 7.12f));
                mainCam.transform.rotation = transform.rotation * Quaternion.Euler(2.0f, 0f, 0f);
                mainCam.fieldOfView = Mathf.Clamp(GetBaseCameraFov() + fovZoomOffset, 24f, 100f);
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
                Vector3 focusTarget = transform.position + Vector3.up * 1.85f;
                Vector3 safeDriveBy = ResolveCameraOcclusion(focusTarget, driveByWorldPos);
                mainCam.transform.position = safeDriveBy;
                mainCam.transform.LookAt(focusTarget);
                float dist = Vector3.Distance(safeDriveBy, focusTarget);
                float autoFov = Mathf.Clamp(Mathf.Lerp(54f, 36f, Mathf.InverseLerp(10f, 52f, dist)), 36f, 54f);
                mainCam.fieldOfView = Mathf.Clamp(autoFov + fovZoomOffset, 22f, 82f);
            }
            else if (cameraMode == 8 && cabinCameraAnchor != null)
            {
                // [9] Executive 2+1 VIP Passenger Cabin & Bus TVs Cam
                if (freeLookActive)
                {
                    lookYaw = Mathf.Clamp(lookYaw + delta.x * 0.18f * lookMult, -95f, 95f);
                    lookPitch = Mathf.Clamp(lookPitch - delta.y * 0.12f * lookMult, -25f, 25f);
                }
                mainCam.transform.position = cabinCameraAnchor.position;
                mainCam.transform.rotation = cabinCameraAnchor.rotation * Quaternion.Euler(lookPitch, lookYaw, 0f);
                mainCam.fieldOfView = Mathf.Clamp(GetBaseCameraFov() + fovZoomOffset, 24f, 100f);
            }
            else if (frontShowcaseAnchor != null)
            {
                // [0] Real-Photo Front-Right 3/4 Highway Showcase Cam (pinch/scroll smoothly zooms closer or wider!)
                Vector3 targetPt = transform.TransformPoint(new Vector3(0f, 1.85f, 0.2f));
                Vector3 ray = frontShowcaseAnchor.position - targetPt;
                Vector3 zoomedPos = targetPt + ray * showcaseZoomScale;
                zoomedPos.y = Mathf.Max(0.85f, zoomedPos.y);
                mainCam.transform.position = ResolveCameraOcclusion(targetPt, zoomedPos);
                mainCam.transform.LookAt(targetPt);
                mainCam.fieldOfView = GetBaseCameraFov();
            }

            // Smoothly blend to exterior left-side BUSSID boarding cam while door [O] is open at a station!
            if (boardingCamBlend > 0.001f)
            {
                float b = Mathf.SmoothStep(0f, 1f, boardingCamBlend);
                Vector3 boardLook = transform.TransformPoint(new Vector3(-0.90f, 1.45f, 2.2f));
                Vector3 boardPos = ResolveCameraOcclusion(boardLook, transform.TransformPoint(new Vector3(-5.0f, 2.15f, 8.6f)));
                Quaternion boardRot = Quaternion.LookRotation((boardLook - boardPos).normalized, Vector3.up);
                mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, boardPos, b);
                mainCam.transform.rotation = Quaternion.Slerp(mainCam.transform.rotation, boardRot, b);
                mainCam.fieldOfView = Mathf.Lerp(mainCam.fieldOfView, 52f, b);
            }

            // Staggered single-camera-per-frame rendering in LateUpdate (zero 4-camera frame spikes = buttery 60 FPS!)
            rtFrameSkip++;
            RenderOneUtilityCameraStaggered();
        }

        private static readonly RaycastHit[] CamOccHits = new RaycastHit[16];
        private static readonly Collider[] CamOverlapBuf = new Collider[8];

        private Vector3 ResolveCameraOcclusion(Vector3 pivot, Vector3 desired)
        {
            Vector3 diff = desired - pivot;
            float dist = diff.magnitude;
            if (dist < 0.35f) return desired;
            Vector3 dir = diff / dist;
            int count = Physics.SphereCastNonAlloc(pivot, 0.40f, dir, CamOccHits, dist, ~0, QueryTriggerInteraction.Ignore);
            float best = dist;
            for (int i = 0; i < count; i++)
            {
                var c = CamOccHits[i].collider;
                if (c == null || c.transform.IsChildOf(transform) || CamOccHits[i].distance <= 0.1f) continue;
                string cn = c.gameObject.name;
                if (cn.StartsWith("RoadClosed_") || cn.Contains("RoadClosed")) continue;
                if (CamOccHits[i].distance < best) best = CamOccHits[i].distance;
            }
            float placedDist = Mathf.Max(0.45f, best - 0.32f);
            Vector3 pos = pivot + dir * placedDist;

            // Never leave an exterior camera trapped inside a solid station building or roof (steps smoothly inward until clear!)
            for (int step = 0; step < 6 && placedDist > 0.65f; step++)
            {
                int ov = Physics.OverlapSphereNonAlloc(pos, 0.34f, CamOverlapBuf, ~0, QueryTriggerInteraction.Ignore);
                bool inside = false;
                for (int i = 0; i < ov; i++)
                {
                    var c = CamOverlapBuf[i];
                    if (c == null || c.transform.IsChildOf(transform)) continue;
                    string cn = c.gameObject.name;
                    if (cn.Contains("Terrain") || cn.Contains("Subfloor") || cn.Contains("RoadClosed") || cn.Contains("YardDriveFloor") || cn.Contains("Apron") || cn.Contains("Highway_")) continue;
                    inside = true;
                    break;
                }
                if (!inside) break;
                placedDist = Mathf.Max(0.45f, placedDist - 0.45f);
                pos = pivot + dir * placedDist;
            }
            return pos;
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
            var s = new GUIStyle(GUI.skin.button)
            {
                fontSize = 9,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(1, 1, 1, 1),
                margin = new RectOffset(0, 0, 0, 0),
                clipping = TextClipping.Overflow
            };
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
            Rect inner = new(frame.x + 4f, frame.y + 18f, frame.width - 8f, frame.height - 22f);
            // Horizontally mirrored UV (1 -> 0) so reflection behaves just like a real glass coach mirror!
            GUI.DrawTextureWithTexCoords(inner, rt, new Rect(1f, 0f, -1f, 1f));
            GUI.Label(new Rect(frame.x, frame.y + 1f, frame.width, 16f), label, mirrorTitleStyle);
        }

        public void RequestToggleStationWash()
        {
            if (bus == null) return;
            var w = EnaStationWasherAI.FindNearest(bus.transform.position, 45f);
            if (w == null)
            {
                ShowHudToast("PARK AT A MAJOR STATION (NAIROBI, MOMBASA, KISII, KISUMU...) FOR WASH!", 2.8f);
                return;
            }
            if (w.IsBusy)
            {
                w.CancelWash();
                ShowHudToast("BUS WASH STOPPED — WASHER RETURNING TO BUCKET", 2.2f);
                return;
            }
            if (bus.CurrentSpeedKmh >= 1.0f)
            {
                ShowHudToast("STOP BUS COMPLETELY BEFORE ALLOWING WASH!", 2.4f);
                return;
            }
            if (w.BeginWash(bus.transform, force: true, chargeFee: false))
                ShowHudToast("BUS WASH STARTED — CLICK WASH AGAIN TO STOP!", 2.6f);
        }

        private void OnGUI()
        {
            if (bus == null) return;
            if (EnaCoachKenyaMapBridge.IsFullMapOpenStatic) return;
            bool nrbMapOpen = KenyaStreetSim.NairobiHub.EnaCoachNairobiHubBridge.Instance != null
                           && KenyaStreetSim.NairobiHub.EnaCoachNairobiHubBridge.Instance.IsMapMenuOpen;
            if (nrbMapOpen) return;

            // Capture Windows Precision Touchpad pinch-to-zoom (Ctrl+ScrollWheel) & two-finger scroll via IMGUI Event
            // so Unity Editor Game View never hijacks the pinch gesture!
            Event ev = Event.current;
            if (ev != null && ev.type == EventType.ScrollWheel && !jobBoardOpen && !EnaCoachUpgradeAndEconomy.AnyModalOpenStatic && !playerOnFoot)
            {
                // IMGUI delta.y is negative when enlarging / scrolling up -> invert so positive = Zoom IN!
                pendingGuiScroll += -ev.delta.y / 3.0f;
                if (ev.control) ev.Use();
            }

            EnsureStyles();

            // Automatic ETS2-style smoked upper sun visor shield when driver stares directly into a low bright sun (#11)
            if (cameraMode == 0 && !boardingCamActive && !playerOnFoot && mainCam != null)
            {
                Light sunL = KenyaTimeOfDay.Instance != null && KenyaTimeOfDay.Instance.sunLight != null
                    ? KenyaTimeOfDay.Instance.sunLight : sceneSunLight;
                if (sunL != null && sunL.enabled && sunL.intensity > 0.45f)
                {
                    Vector3 toSun = -sunL.transform.forward;
                    float align = Vector3.Dot(mainCam.transform.forward, toSun);
                    float lowSun01 = 1f - Mathf.InverseLerp(8f, 34f, sunL.transform.eulerAngles.x);
                    if (align > 0.62f && lowSun01 > 0.05f)
                    {
                        float glareShield = Mathf.Clamp01((align - 0.62f) / 0.36f) * lowSun01 * 0.42f;
                        Color prev = GUI.color;
                        GUI.color = new Color(0.08f, 0.09f, 0.12f, glareShield);
                        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height * 0.34f), Texture2D.whiteTexture);
                        GUI.color = new Color(0.12f, 0.10f, 0.08f, glareShield * 0.35f);
                        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                        GUI.color = prev;
                    }
                }
            }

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
            string todLabel = lightingPreset switch
            {
                0 => "GOLDEN",
                1 => "NOON",
                2 => "SUNSET",
                _ => "NIGHT"
            };
            string wthLabel = KenyaWeatherSystem.Instance != null ? KenyaWeatherSystem.Instance.PhaseLabel : "CLEAR";
            string ltLabel = bus.LightStage == 0 ? "OFF" : (bus.LightStage == 1 ? "PARK" : "HEAD");
            string lookBadge = ets2MouseLook ? "<color=#42FF7A><b>LOOK:ON</b></color>" : "<color=#FF9944><b>LOOK:OFF</b></color>";
            string info =
                $"<b>ENA COACH • MARCOPOLO G7 (KDL 166V • 12-SPD)</b>  |  Cam [C/1-0]: <color=#FFD24A><b>{camLabel}</b></color>  |  {lookBadge}  |  Sky: <b>{todLabel}</b>  |  Wth: <b>{wthLabel}</b>\n" +
                $"<b>[U] Engine</b> • W/S Drive • A/D Steer • <b>[O] Door • [Y] Bay</b> • <b>[K] Wiper</b> • <b>[N] Radio</b> • <b>[H] Horn</b> • <b>[F8] LKA</b> • <b>[F9] Jobs</b> • <b>[F10] Weather</b> • <b>[M] Map</b>";
            GUI.Box(new Rect(12f, 10f, Mathf.Min(Screen.width - 24f, 940f), 44f), info, panelStyle);

            if (lookToastTimer > 0f && !string.IsNullOrEmpty(lookToastText))
            {
                GUI.Box(new Rect(12f, 58f, Mathf.Min(Screen.width - 24f, 540f), 26f),
                    $"<size=11><color=#FFD24A><b>{lookToastText}</b></color></size>", panelStyle);
            }

            // BIG, CRISP ETS2 LIVE HUD GPS ADVISOR (bottom-left, single shared Texture2D — ZERO Canvas rebuilds, works in BOTH Kenya & 1:1 Nairobi!)
            DrawBigEts2HudGps();

            // OFFICIAL ETS2 BOTTOM-RIGHT ROUTE ADVISOR / TELEMETRY PANEL ([F3] toggle)!
            if (showRouteAdvisor)
            {
                var dir = EnaCoachJourneyDirector.Instance;
                float rw = 326f, rh = 168f;
                float rx = Screen.width - rw - 12f;
                float ry = Screen.height - rh - (showControlBar ? 38f : 12f);
                string sigL = (bus.LeftIndicatorActive && bus.BlinkPhaseOn) ? "<size=19><color=#36FF6E><b>◄</b></color></size>" : "<size=15><color=#465060>◄</color></size>";
                string sigR = (bus.RightIndicatorActive && bus.BlinkPhaseOn) ? "<size=19><color=#36FF6E><b>►</b></color></size>" : "<size=15><color=#465060>►</color></size>";
                string hazTag = bus.HazardsActive
                    ? (bus.BlinkPhaseOn ? "  <color=#FF3B30><b>▲ HAZARD</b></color>" : "  <color=#7A201A><b>▲ HAZARD</b></color>")
                    : "";
                string ccTag = bus.CruiseControlOn ? $"  <color=#42FF7A>CC {bus.CruiseTargetKmh:0}</color>" : "";
                string retTag = bus.RetarderStage > 0 ? $"  <color=#FF9922>RET-{bus.RetarderStage}</color>" : "";
                string brkTag = bus.BrakeLightsActive ? "  <color=#FF4433><b>BRK</b></color>" : "";
                string prkTag = bus.ParkingBrakeOn ? "  <color=#FF4433><b>[P]</b></color>" : "";
                string routeHeader = EnaCoachKenyaMapBridge.IsActiveMapBridge
                    ? $"KENYA ROUTE ADVISOR • {EnaCoachKenyaMapBridge.Instance.CurrentTownLabel}"
                    : (KenyaStreetSim.NairobiHub.EnaCoachNairobiHubBridge.Instance != null
                        ? $"NAIROBI 1:1 OSM • {KenyaStreetSim.NairobiHub.EnaCoachNairobiHubBridge.Instance.CurrentSectorName}"
                        : "ETS2 ROUTE ADVISOR • KENYA");
                string engTag = bus.EngineRunning ? "" : (bus.IsCranking ? "  <color=#FFD24A><b>CRANK...</b></color>" : "  <color=#FF5544><b>ENG OFF [U]</b></color>");
                int busAc = StreetGameLoop.Instance != null ? StreetGameLoop.Instance.TotalKesEarned : 50000;
                int parcelAc = EnaCoachUpgradeAndEconomy.Instance != null ? EnaCoachUpgradeAndEconomy.Instance.ParcelAccountKes : 0;
                float mood = dir != null ? dir.PassengerMood : 92f;
                string eta = dir != null ? dir.FormatEtaLabel() : "";
                string rankLine = dir != null
                    ? $"<color=#FFE066>★{dir.AverageStars:0.0}</color> <color=#B8D4EE>{dir.RankTitle}</color>{(string.IsNullOrEmpty(eta) ? "" : "  •  " + eta)}\n"
                    : "";
                string moodCol = mood >= 75f ? "#42FF7A" : (mood >= 45f ? "#FFD24A" : "#FF5544");
                string paxLine = "";
                var pMan = EnaCoachPassengerManifest.Instance;
                if (pMan != null)
                {
                    int curHub = (StreetGameLoop.Instance != null && StreetGameLoop.Instance.CurrentStageIndex >= 0) ? StreetGameLoop.Instance.CurrentStageIndex : -1;
                    string deltaTag = "";
                    if (curHub >= 0) { pMan.GetStopCounts(curHub, out int nAl, out int nBd); deltaTag = $" (-{nAl}/+{nBd})"; }
                    paxLine = $" | Pax: <b>{pMan.OnboardCount}/{EnaCoachPassengerManifest.MaxSeats}</b>{deltaTag}";
                }
                bool powerOn = bus.IsElectricalPowerOn;
                string speedRow = powerOn
                    ? $"{sigL}   <size=20><color=#38E0FF><b>{bus.CurrentSpeedKmh:0}</b></color></size> <size=13><color=#B8F2FF><b>KM/H</b></color></size>   " +
                      $"<size=17><color=#FFD24A><b>{bus.GearLabel}</b></color></size>   {sigR}{hazTag}{brkTag}{prkTag}{engTag}\n" +
                      $"<size=10>RPM: <b>{bus.EngineRpm:0}</b>{ccTag}{retTag} | Air: <b>{bus.AirPressureBar:0.0}</b> | Cond: <b>{bus.ConditionPercent:0}%</b>{paxLine}\n\n" +
                      $"Fuel: <b>{bus.FuelPercent:0}%</b> | Mood: <color={moodCol}><b>{mood:0}%</b></color> | Odo: <b>{bus.OdometerKm:0.0} km</b>\n"
                    : $"<size=15><color=#FF6050><b>BUS OFF — PRESS [U] TO START</b></color></size>{prkTag}\n" +
                      $"<size=10><color=#8BA4BC>All lights, screens & gauges OFF • [O] Door  [Y] Bay</color>{paxLine}\n" +
                      $"<color=#8BA4BC>Fuel: {bus.FuelPercent:0}% | Cond: {bus.ConditionPercent:0}% | Odo: {bus.OdometerKm:0.0} km</color>\n";
                string advisorTxt =
                    $"<size=11><color=#88B4E0><b>{routeHeader}</b></color></size>\n" +
                    $"<size=10>{rankLine}</size>" +
                    speedRow +
                    $"<color=#42FF7A>BUS A/C: <b>KES {busAc:N0}</b></color> | <color=#42D8FF>EPH A/C: <b>KES {parcelAc:N0}</b></color></size>";
                // Modern sleek telemetry border & cyan accent header bar
                GUI.DrawTexture(new Rect(rx - 1f, ry - 1f, rw + 2f, rh + 2f), texBorder);
                GUI.Box(new Rect(rx, ry, rw, rh), advisorTxt, panelStyle);
                Color prevAcc = GUI.color;
                GUI.color = bus.ConditionPercent < 75f ? new Color(0.96f, 0.34f, 0.14f, 0.95f) : new Color(0.14f, 0.64f, 0.98f, 0.95f);
                GUI.DrawTexture(new Rect(rx, ry, rw, 2f), Texture2D.whiteTexture);
                GUI.color = prevAcc;

                // Direct Garage quick-repair alert button when coach damage needs attention (< 78%)
                if (EnaCoachKenyaMapBridge.IsActiveMapBridge && bus.ConditionPercent < 78f)
                {
                    if (GUI.Button(new Rect(rx + rw - 112f, ry + 4f, 106f, 20f), $"REPAIR {bus.ConditionPercent:0}%", btnWarnStyle))
                        EnaCoachUpgradeAndEconomy.Instance?.OpenGarage(KenyaServiceGarageZone.ActivePlayerGarage);
                }

                // Modern segmented digital RPM bar when bus is powered ON (cyan -> green ECO -> amber -> redline)
                if (powerOn)
                {
                    const int rpmSegs = 24;
                    float rpm01 = Mathf.Clamp01(bus.EngineRpm / 2500f);
                    float segW = (rw - 24f - (rpmSegs - 1) * 2f) / rpmSegs;
                    float rpmY = ry + 96f;
                    Color prevGui = GUI.color;
                    for (int s = 0; s < rpmSegs; s++)
                    {
                        float f = s / (float)rpmSegs;
                        bool lit = f <= rpm01 && rpm01 > 0.01f;
                        GUI.color = lit
                            ? (f >= 0.80f ? new Color(1f, 0.22f, 0.18f) : (f >= 0.62f ? new Color(1f, 0.72f, 0.14f) : (f >= 0.40f ? new Color(0.14f, 0.92f, 0.46f) : new Color(0.14f, 0.86f, 1f))))
                            : new Color(0.13f, 0.19f, 0.26f, 0.88f);
                        GUI.DrawTexture(new Rect(rx + 12f + s * (segW + 2f), rpmY, segW, 6f), Texture2D.whiteTexture);
                    }
                    GUI.color = prevGui;
                }

                // Labeled modern FUEL / AIR / COND / MOOD micro-gauges inside bottom of Route Advisor
                float barY = ry + rh - 10f;
                float gwBar = 72f;
                void MicroBar(float bx, float pct01, Texture2D fillTex, string lbl)
                {
                    GUI.DrawTexture(new Rect(bx, barY, gwBar, 5f), texOff);
                    if (powerOn) GUI.DrawTexture(new Rect(bx, barY, gwBar * Mathf.Clamp01(pct01), 5f), fillTex);
                    GUI.Label(new Rect(bx, barY - 12f, gwBar, 12f), $"<size=8><color=#9AB4CC>{lbl}</color></size>");
                }
                MicroBar(rx + 10f, bus.FuelPercent / 100f, bus.FuelPercent < 20f ? texWarn : texOn, "FUEL");
                MicroBar(rx + 88f, bus.AirPressureBar / 10f, bus.AirPressureBar < 5.5f ? texWarn : texAmber, "AIR");
                MicroBar(rx + 166f, bus.ConditionPercent / 100f, bus.ConditionPercent < 75f ? texWarn : texOn, "COND");
                MicroBar(rx + 244f, mood / 100f, mood >= 45f ? texOn : texWarn, "MOOD");
            }

            if (jobBoardOpen && EnaCoachKenyaMapBridge.IsActiveMapBridge)
                DrawEts2JobBoardModal();

            // Compact ETS2 Junction Safety Glance Pill (centered just above bottom bar in cockpit view!)
            bool mapClosed = !jobBoardOpen && !playerOnFoot && !EnaCoachUpgradeAndEconomy.AnyModalOpenStatic
                && !EnaCoachKenyaMapBridge.IsFullMapOpenStatic
                && (KenyaStreetSim.NairobiHub.EnaCoachNairobiHubBridge.Instance == null
                    || !KenyaStreetSim.NairobiHub.EnaCoachNairobiHubBridge.Instance.IsMapMenuOpen);
            if (cameraMode == 0 && mapClosed)
            {
                float pillH = 24f, py = Screen.height - (showControlBar ? 62f : 36f), pw = 216f;
                float px = (Screen.width - pw) * 0.5f;
                GUIStyle stL = (glanceDir < 0 || lookYaw < -28f) ? btnOnStyle : btnOffStyle;
                GUIStyle stC = (glanceDir == 0 && Mathf.Abs(lookYaw) <= 28f) ? btnOnStyle : btnOffStyle;
                GUIStyle stR = (glanceDir > 0 || lookYaw > 28f) ? btnOnStyle : btnOffStyle;
                if (GUI.Button(new Rect(px, py, 70f, pillH), "<< L [,]", stL)) SetJunctionGlance(-1, latch: true);
                if (GUI.Button(new Rect(px + 73f, py, 70f, pillH), "FWD [V]", stC)) SetJunctionGlance(0);
                if (GUI.Button(new Rect(px + 146f, py, 70f, pillH), "[.] R >>", stR)) SetJunctionGlance(1, latch: true);
            }

            // Explicit clickable WASH BUS button shown strictly when parked at a station with a Bus Washer!
            var nearWasher = (mapClosed && EnaCoachKenyaMapBridge.IsActiveMapBridge && BusStageZone.AnyPlayerInsideStage)
                ? EnaStationWasherAI.FindNearest(bus.transform.position, 42f) : null;
            if (nearWasher != null && (nearWasher.IsBusy || bus.CurrentSpeedKmh < 1.5f))
            {
                float wy = Screen.height - (showControlBar ? 228f : 202f);
                float wx = Screen.width - 178f - 12f;
                string wLbl = nearWasher.IsBusy ? "STOP BUS WASH" : $"WASH BUS ({bus.CleanlinessPercent:0}%)";
                if (GUI.Button(new Rect(wx, wy, 178f, 26f), wLbl, nearWasher.IsBusy ? btnWarnStyle : btnOnStyle))
                    RequestToggleStationWash();
            }

            if (showControlBar)
            {
                // Compact ETS2 Interactive Bottom Control Bar with WALK, GAR, WTH, WSH, 3-Stage Lights [L], Signals [Q/E/Z], Look [TAB]!
                float barH = 26f, y = Screen.height - barH - 6f, x = 6f, gap = 2f;
                float bwScale = Mathf.Clamp((Screen.width - 12f) / 1410f, 0.62f, 1.0f);
                void Btn(string label, float w, GUIStyle st, System.Action onClick)
                {
                    float sw = Mathf.Floor(w * bwScale);
                    if (x + sw > Screen.width - 4f) return;
                    if (GUI.Button(new Rect(x, y, sw, barH), label, st)) onClick?.Invoke();
                    x += sw + gap;
                }

                GUIStyle ltStyle = bus.LightStage == 2 ? btnOnStyle : (bus.LightStage == 1 ? btnAmberStyle : btnOffStyle);
                GUIStyle engStyle = bus.EngineRunning ? btnOnStyle : (bus.IsCranking ? btnAmberStyle : btnWarnStyle);
                Btn("ENG[U]", 44f, engStyle, bus.ToggleEngineIgnition);
                Btn("CAM[C]", 44f, btnOffStyle, () => SetCameraMode(cameraMode + 1));
                Btn("LOOK", 36f, ets2MouseLook ? btnOnStyle : btnOffStyle, () => SetMouseLookEnabled(!ets2MouseLook));
                Btn("MIR", 32f, showEts2MirrorHud ? btnOnStyle : btnOffStyle, ToggleMirrorHud);
                Btn($"LT:{ltLabel}", 48f, ltStyle, bus.ToggleHeadlights);
                Btn("◄[Q]", 32f, (bus.IndicatorState == -1 && bus.BlinkPhaseOn) ? btnAmberStyle : (bus.IndicatorState == -1 ? btnOnStyle : btnOffStyle), bus.ToggleLeftSignal);
                Btn("►[E]", 32f, (bus.IndicatorState == 1 && bus.BlinkPhaseOn) ? btnAmberStyle : (bus.IndicatorState == 1 ? btnOnStyle : btnOffStyle), bus.ToggleRightSignal);
                Btn("HAZ[Z]", 42f, (bus.HazardsActive && bus.BlinkPhaseOn) ? btnWarnStyle : (bus.HazardsActive ? btnAmberStyle : btnOffStyle), bus.ToggleHazards);
                Btn("DECO[G]", 46f, (sideLightsOn || topLightsOn) ? btnAmberStyle : btnOffStyle, ToggleSideLights);
                Btn("TOP[T]", 40f, topLightsOn ? btnAmberStyle : btnOffStyle, ToggleTopLights);
                Btn("CAB[I]", 40f, bus.CabinLightsOn ? btnOnStyle : btnOffStyle, bus.ToggleCabinLights);
                Btn("WPR[K]", 42f, bus.WipersOn ? btnOnStyle : btnOffStyle, bus.ToggleWipers);
                Btn("PAS[O]", 44f, bus.DoorOpen ? btnOnStyle : btnOffStyle, bus.ToggleDoor);
                Btn("DRV[F]", 42f, driverDoorOpen ? btnOnStyle : btnOffStyle, ToggleDriverDoor);
                Btn("WIN", 30f, driverWindowOpen ? btnOnStyle : btnOffStyle, ToggleDriverWindow);
                Btn("BAY[Y]", 44f, bus.LuggageOpen ? btnOnStyle : btnOffStyle, bus.ToggleLuggage);
                Btn("PRK[P]", 42f, bus.ParkingBrakeOn ? btnWarnStyle : btnOffStyle, bus.ToggleParkingBrake);
                Btn($"RET:{bus.RetarderStage}", 38f, bus.RetarderStage > 0 ? btnAmberStyle : btnOffStyle, bus.CycleRetarder);
                Btn("LKA", 32f, bus.laneKeepAssistEnabled ? btnOnStyle : btnOffStyle, bus.ToggleLaneKeepAssist);
                Btn("SKY[B]", 40f, lightingPreset > 0 ? btnAmberStyle : btnOffStyle, CycleLightingTime);
                if (KenyaWeatherSystem.Instance != null)
                    Btn("WTH", 34f, KenyaWeatherSystem.Instance.IsRaining ? btnOnStyle : btnOffStyle, () => KenyaWeatherSystem.Instance.CycleWeatherPhase(showToast: true));
                Btn("HRN[H]", 42f, btnOffStyle, () => GetComponent<VolvoBusAudioDriver>()?.PlayRealAirHorn());
                Btn("RAD[N]", 42f, (dashScreens != null && dashScreens.IsRadioOn) ? btnOnStyle : btnOffStyle, CycleRadioStation);
                Btn(bus.IsManualGear ? "MAN" : "AUTO", 36f, bus.IsManualGear ? btnAmberStyle : btnOnStyle, bus.ToggleAutoManualGear);
                Btn(playerOnFoot ? "BOARD" : "WALK", 46f, playerOnFoot ? btnOnStyle : btnAmberStyle, () => EnaDriverWalkController.Instance?.ToggleOnFoot());
                if (EnaCoachKenyaMapBridge.IsActiveMapBridge)
                {
                    var stW = EnaStationWasherAI.FindNearest(bus.transform.position, 42f);
                    Btn("WSH", 34f, (stW != null && stW.IsBusy) ? btnOnStyle : btnOffStyle, RequestToggleStationWash);
                    var actGar = KenyaServiceGarageZone.ActivePlayerGarage;
                    Btn("GAR[F12]", 52f, actGar != null ? btnOnStyle : btnOffStyle, () =>
                    {
                        EnaCoachUpgradeAndEconomy.Instance?.OpenGarage(actGar);
                    });
                    var pManBar = EnaCoachPassengerManifest.Instance;
                    Btn("PAX", 32f, (pManBar != null && pManBar.IsManifestOpen) ? btnOnStyle : btnOffStyle, () =>
                    {
                        EnaCoachUpgradeAndEconomy.Instance?.CloseAllModals();
                        jobBoardOpen = false; IsJobBoardOpenStatic = false;
                        EnaCoachPassengerManifest.Instance?.ToggleManifest();
                    });
                    Btn("BNK", 32f, (pManBar != null && pManBar.IsBankOpen) ? btnOnStyle : btnOffStyle, () =>
                    {
                        EnaCoachUpgradeAndEconomy.Instance?.CloseAllModals();
                        jobBoardOpen = false; IsJobBoardOpenStatic = false;
                        EnaCoachPassengerManifest.Instance?.ToggleBank();
                    });
                    var tv = EnaCoachCabinTvAndSettings.Instance;
                    Btn("TV", 26f, (tv != null && tv.TvChannel > 0) ? btnOnStyle : btnOffStyle, () => EnaCoachCabinTvAndSettings.Instance?.CycleTvChannel());
                    Btn("ROAM", 38f, EnaCoachJourneyDirector.IsFreeRoamMode ? btnOnStyle : btnOffStyle, () => EnaCoachJourneyDirector.SetFreeRoamMode(!EnaCoachJourneyDirector.IsFreeRoamMode));
                    Btn("JOBS[F9]", 54f, jobBoardOpen ? btnOnStyle : btnAmberStyle, ToggleJobBoard);
                    Btn("MAP[M]", 48f, btnAmberStyle, () => { jobBoardOpen = false; IsJobBoardOpenStatic = false; EnaCoachKenyaMapBridge.Instance?.ToggleKenyaRouteMap(); });
                }
            }

            EnaCoachUpgradeAndEconomy.Instance?.DrawModalsAndAdvisor(panelStyle, btnOffStyle, btnOnStyle, btnAmberStyle, btnWarnStyle);
            EnaCoachPassengerManifest.Instance?.DrawModals(panelStyle, btnOffStyle, btnOnStyle, btnAmberStyle, btnWarnStyle);
            EnaDriverWalkController.Instance?.DrawOnFootHud(panelStyle, btnAmberStyle, btnOffStyle);
        }

        private void DrawBigEts2HudGps()
        {
            if (dashScreens == null || dashScreens.GpsTexture == null || jobBoardOpen || EnaCoachUpgradeAndEconomy.AnyModalOpenStatic) return;
            if (KenyaStreetSim.NairobiHub.EnaCoachNairobiHubBridge.Instance != null &&
                KenyaStreetSim.NairobiHub.EnaCoachNairobiHubBridge.Instance.IsMapMenuOpen) return;

            float botMargin = showControlBar ? 38f : 12f;
            // While bus is OFF, keep the glowing HUD GPS screen turned OFF too — only expose compact JOBS & MAP [M] buttons!
            if (bus != null && !bus.IsElectricalPowerOn)
            {
                float py = Screen.height - botMargin - 26f;
                if (EnaCoachKenyaMapBridge.IsActiveMapBridge && GUI.Button(new Rect(12f, py, 74f, 24f), "JOBS [F9]", btnAmberStyle))
                    ToggleJobBoard();
                if (GUI.Button(new Rect(EnaCoachKenyaMapBridge.IsActiveMapBridge ? 90f : 12f, py, 74f, 24f), "MAP [M]", btnOnStyle))
                {
                    if (EnaCoachKenyaMapBridge.IsActiveMapBridge) EnaCoachKenyaMapBridge.Instance?.ToggleKenyaRouteMap();
                    else KenyaStreetSim.NairobiHub.EnaCoachNairobiHubBridge.Instance?.ToggleMapMenu();
                }
                return;
            }
            if (gpsSizeMode == 3)
            {
                if (GUI.Button(new Rect(12f, Screen.height - botMargin - 26f, 92f, 24f), "GPS [F7]", btnAmberStyle))
                    gpsSizeMode = 0;
                return;
            }

            float gw = gpsSizeMode == 0 ? Mathf.Clamp(Screen.width * 0.305f, 360f, 480f)
                     : gpsSizeMode == 1 ? Mathf.Clamp(Screen.width * 0.435f, 490f, 680f)
                     : Mathf.Clamp(Screen.width * 0.22f, 260f, 320f);
            float gh = gw * (272f / 384f);
            const float toolH = 22f;
            float gx = gpsDockRight ? (Screen.width - gw - 12f) : 12f;
            float advisorOffset = (gpsDockRight && showRouteAdvisor) ? 176f : 0f;
            float gy = Screen.height - botMargin - advisorOffset - gh - toolH - 4f;

            GUI.DrawTexture(new Rect(gx - 2f, gy - 2f, gw + 4f, gh + toolH + 4f), texBorder);
            // Sleek cyan top accent line matching the modern Route Advisor
            Color prevGpsAcc = GUI.color;
            GUI.color = new Color(0.14f, 0.64f, 0.98f, 0.95f);
            GUI.DrawTexture(new Rect(gx - 2f, gy - 3f, gw + 4f, 2f), Texture2D.whiteTexture);
            GUI.color = prevGpsAcc;
            // Compact clickable toolbar strip across top of the GPS frame
            float tx = gx + 2f;
            float bwSmall = 26f;
            if (GUI.Button(new Rect(tx, gy + 1f, bwSmall, toolH - 2f), "+", btnOffStyle)) dashScreens.AdjustGpsZoom(0.76f);
            tx += bwSmall + 2f;
            if (GUI.Button(new Rect(tx, gy + 1f, bwSmall, toolH - 2f), "-", btnOffStyle)) dashScreens.AdjustGpsZoom(1.32f);
            tx += bwSmall + 2f;
            string szLbl = gpsSizeMode == 0 ? "XL[F7]" : (gpsSizeMode == 1 ? "SM[F7]" : "LG[F7]");
            if (GUI.Button(new Rect(tx, gy + 1f, 52f, toolH - 2f), szLbl, btnOffStyle)) gpsSizeMode = (gpsSizeMode + 1) % 3;
            tx += 54f;
            if (GUI.Button(new Rect(tx, gy + 1f, 34f, toolH - 2f), gpsDockRight ? "◄L" : "R►", btnOffStyle))
                gpsDockRight = !gpsDockRight;
            tx += 36f;
            var guide = KenyaGpsRouteGuide.Instance;
            if (guide != null)
            {
                if (GUI.Button(new Rect(tx, gy + 1f, 44f, toolH - 2f), "3D", guide.Show3DRoadRibbon ? btnOnStyle : btnOffStyle))
                    guide.Show3DRoadRibbon = !guide.Show3DRoadRibbon;
                tx += 46f;
            }
            if (EnaCoachKenyaMapBridge.IsActiveMapBridge && gw >= 320f)
            {
                if (GUI.Button(new Rect(gx + gw - 122f, gy + 1f, 58f, toolH - 2f), "JOBS", btnAmberStyle)) ToggleJobBoard();
            }
            if (GUI.Button(new Rect(gx + gw - 62f, gy + 1f, 60f, toolH - 2f), "MAP [M]", btnOnStyle))
            {
                if (EnaCoachKenyaMapBridge.IsActiveMapBridge) EnaCoachKenyaMapBridge.Instance?.ToggleKenyaRouteMap();
                else KenyaStreetSim.NairobiHub.EnaCoachNairobiHubBridge.Instance?.ToggleMapMenu();
            }
            GUI.DrawTexture(new Rect(gx, gy + toolH, gw, gh), dashScreens.GpsTexture, ScaleMode.StretchToFill, false);
        }

        private void DrawEts2JobBoardModal()
        {
            float mw = Mathf.Min(Screen.width - 48f, 1040f);
            float mh = Mathf.Min(Screen.height - 64f, 610f);
            Rect r = new((Screen.width - mw) * 0.5f, (Screen.height - mh) * 0.5f, mw, mh);
            GUI.Box(r, "", panelStyle);
            GUI.Label(new Rect(r.x + 18f, r.y + 12f, mw - 420f, 30f),
                "<size=16><color=#FFD24A><b>ENA COACH DISPATCH — ETS2 JOB MARKET</b></color></size>  <size=10><color=#B8D4EE>Or click MAP [M] for any Start & End town!</color></size>",
                panelStyle);
            // 1-Click Day / Sunset / Night-Runner (+30%) departure toggle
            int depMode = EnaCoachJourneyDirector.SelectedDepartureTimeMode;
            float dx = r.x + mw - 388f;
            if (GUI.Button(new Rect(dx, r.y + 14f, 68f, 28f), "DAY", depMode == 0 ? btnOnStyle : btnOffStyle)) EnaCoachJourneyDirector.SelectedDepartureTimeMode = 0;
            if (GUI.Button(new Rect(dx + 72f, r.y + 14f, 76f, 28f), "SUNSET", depMode == 1 ? btnAmberStyle : btnOffStyle)) EnaCoachJourneyDirector.SelectedDepartureTimeMode = 1;
            if (GUI.Button(new Rect(dx + 152f, r.y + 14f, 110f, 28f), "NIGHT +30%", depMode == 2 ? btnOnStyle : btnAmberStyle)) EnaCoachJourneyDirector.SelectedDepartureTimeMode = 2;
            if (GUI.Button(new Rect(r.x + mw - 118f, r.y + 14f, 102f, 28f), "CLOSE [F9]", btnWarnStyle))
                ToggleJobBoard();

            // Starting city filter strip
            float fx = r.x + 18f, fy = r.y + 52f;
            for (int i = 0; i < KenyaEts2JobBoard.FilterHubs.Length; i++)
            {
                int fh = KenyaEts2JobBoard.FilterHubs[i];
                string nm = fh < 0 ? "ALL CITIES" : KenyaNetworkData.Hubs[fh].name.Replace(" City", "").Replace(" Town", "").Replace(" CBD", "").Replace(" / Sirare", "").ToUpperInvariant();
                float w = Mathf.Max(68f, nm.Length * 7.8f + 16f);
                if (fx + w > r.x + mw - 18f) break;
                if (GUI.Button(new Rect(fx, fy, w, 26f), nm, jobFilterHub == fh ? btnOnStyle : btnOffStyle))
                    jobFilterHub = fh;
                fx += w + 4f;
            }

            bool locked = KenyaEts2JobBoard.IsTripLockedInProgress;
            float listTopY = r.y + 88f;
            if (locked)
            {
                int pax = KenyaEts2JobBoard.OnboardPassengerCount;
                var curMan = EnaCoachUpgradeAndEconomy.Instance?.CurrentManifest;
                int pCnt = (curMan != null && curMan.loadedOnBus && !curMan.delivered) ? curMan.totalItems : 0;
                string actCode = KenyaEts2JobBoard.HasActiveJob ? KenyaEts2JobBoard.ActiveJob.code : "EXPRESS";
                Rect ban = new(r.x + 18f, listTopY, mw - 36f, 36f);
                GUI.Box(ban,
                    $"<size=11><color=#FFD24A><b>TRIP IN PROGRESS [{actCode}]:</b></color> Deliver <b>{pax} PAX</b> & <b>{pCnt} EPH PARCELS</b> to <color=#42FF7A><b>{KenyaEts2JobBoard.CurrentDestinationName}</b></color> before taking another job!</size>",
                    panelStyle);
                string cLbl = cancelJobConfirm ? "CONFIRM (-KES 2,500)?" : "CANCEL JOB";
                if (GUI.Button(new Rect(ban.xMax - 178f, ban.y + 4f, 172f, 28f), cLbl, btnWarnStyle))
                {
                    if (!cancelJobConfirm) cancelJobConfirm = true;
                    else
                    {
                        cancelJobConfirm = false;
                        KenyaEts2JobBoard.CancelActiveJobWithPenalty(2500);
                    }
                }
                listTopY += 42f;
            }
            else cancelJobConfirm = false;

            // Scrollable list of dispatch jobs (departures from your current terminal are pinned right at the top!)
            var jobs = KenyaEts2JobBoard.GetAllJobs();
            int hereHub = BusStageZone.ActiveInsideStage != null ? BusStageZone.ActiveInsideStage.stageIndex : KenyaEts2JobBoard.LastCompletedHub;
            int shown = 0;
            for (int i = 0; i < jobs.Count; i++)
                if (jobFilterHub < 0 || jobs[i].startHub == jobFilterHub) shown++;

            Rect viewRect = new(r.x + 18f, listTopY, mw - 36f, r.yMax - listTopY - 18f);
            float rowH = 54f;
            Rect contentRect = new(0f, 0f, viewRect.width - 20f, Mathf.Max(viewRect.height, shown * (rowH + 6f)));
            jobScroll = GUI.BeginScrollView(viewRect, jobScroll, contentRect);
            float cy = 0f;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < jobs.Count; i++)
                {
                    var job = jobs[i];
                    if (jobFilterHub >= 0 && job.startHub != jobFilterHub) continue;
                    bool isHere = hereHub >= 0 && job.startHub == hereHub;
                    if ((pass == 0) != isHere) continue;
                    bool active = KenyaEts2JobBoard.HasActiveJob && KenyaEts2JobBoard.ActiveJob.code == job.code;
                    string cargoTag = KenyaRegionalParcelCatalog.GetHubSpecialtyTag(job.startHub);
                    string hereTag = isHere ? "  <color=#42FF7A><b>[HERE]</b></color>" : "";
                    GUI.Box(new Rect(0f, cy, contentRect.width, rowH),
                        $"<size=13><color=#42D8FF><b>[{job.code}]</b></color>{hereTag}  <b>{job.title}</b>   <color=#FFD24A>DEP {job.departureTime}</color></size>\n" +
                        $"<size=10><color=#C8DCF0>{job.corridor}  •  ~{job.approxKm:0} km  •  {job.passengers} PAX + {job.parcels} PARCELS (<color=#FFE066>{cargoTag}</color>)</color></size>",
                        panelStyle);
                    GUI.Label(new Rect(contentRect.width - 310f, cy + 14f, 118f, 26f),
                        $"<size=14><color=#42FF7A><b>KES {job.payoutKes:N0}</b></color></size>", panelStyle);
                    string btnTxt = active ? "ACTIVE JOB" : (locked ? "DELIVER FIRST" : "TAKE JOB & BOARD");
                    GUIStyle btnSt = active ? btnOnStyle : (locked ? btnOffStyle : btnAmberStyle);
                    if (GUI.Button(new Rect(contentRect.width - 186f, cy + 11f, 174f, 32f), btnTxt, btnSt))
                    {
                        if (KenyaEts2JobBoard.AcceptJob(job))
                        {
                            jobBoardOpen = false;
                            IsJobBoardOpenStatic = false;
                            cancelJobConfirm = false;
                        }
                    }
                    cy += rowH + 6f;
                }
            }
            GUI.EndScrollView();
        }
    }
}

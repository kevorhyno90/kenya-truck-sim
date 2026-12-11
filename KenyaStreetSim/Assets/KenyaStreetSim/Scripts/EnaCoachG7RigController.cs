using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim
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

        // ETS2 Pneumatic Air-Ride Driver Seat Physics
        private Vector3 prevVelocity;
        private float seatBounceY;
        private float seatBounceVel;
        private float seatPitchNod;
        private float seatRollLean;
        private float steerLookYaw;
        private float roadWavePhase;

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

        // Dedicated Runtime Emissive Light Material Instances & Real PointLights
        private readonly List<Material> sideMarkerMats = new List<Material>();
        private readonly List<Material> topDecoWhiteMats = new List<Material>();
        private readonly List<Material> topDecoAmberMats = new List<Material>();
        private readonly List<Material> headlightLensMats = new List<Material>();
        private readonly List<Material> drlMats = new List<Material>();
        private readonly List<Material> tailBrakeMats = new List<Material>();
        private readonly List<Material> cabinLedMats = new List<Material>();
        private readonly List<Light> sideSpillLights = new List<Light>();
        private readonly List<Light> cabinInteriorLights = new List<Light>();
        private Light topHaloLight;
        private Light sceneSunLight;
        private Color defaultAmbientSky;
        private GameObject driverSeatMeshObj;

        // Camera state
        private Camera mainCam;
        private float lookYaw;
        private float lookPitch;
        private float orbitYaw = 0f;
        private float orbitPitch = 10f;
        private float orbitDist = 14.8f;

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
            cameraMode = ((newMode % 9) + 9) % 9;
            lookYaw = 0f;
            lookPitch = 0f;
            if (cameraMode == 1) { orbitYaw = 0f; orbitPitch = 11f; }
            ApplyCameraFov();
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
        /// Creates independent runtime material instances so Side Lights [G], Top Roof Lights [T],
        /// Headlights [L], Tail/Brake Lights, and Cabin Lights [I] each toggle cleanly & vividly!
        /// </summary>
        private void SetupCoachLightingRig()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                string objName = r.gameObject.name;
                var mats = r.materials; // Creates clean runtime instances per renderer
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    string mn = m.name.ToLowerInvariant();

                    if (objName.StartsWith("SideMarker_") || objName == "Side_AmberMarkerLights_Body")
                    {
                        if (mn.Contains("amber") || mn.Contains("turn")) sideMarkerMats.Add(m);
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
                    else if (mn.Contains("ruby") || mn.Contains("3rdbrake") || mn.Contains("tail"))
                    {
                        tailBrakeMats.Add(m);
                    }
                    else if (mn.Contains("aisle_warmgold") || mn.Contains("ceiling_warmwhite"))
                    {
                        cabinLedMats.Add(m);
                    }
                }
            }

            // Subtle warm amber side-marker curb glow near lower skirt (no harsh hotspot on body paint!)
            sideSpillLights.Add(MakePointLight("SideSpill_L", new Vector3(-1.70f, 0.48f, 0.4f), new Color(1.0f, 0.52f, 0.06f), 4.2f, 0.85f));
            sideSpillLights.Add(MakePointLight("SideSpill_R", new Vector3( 1.70f, 0.48f, 0.4f), new Color(1.0f, 0.52f, 0.06f), 4.2f, 0.85f));

            // Subtle top roof deco warm-white forehead glow light
            topHaloLight = MakePointLight("TopDecoHalo", new Vector3(0f, 3.68f, 6.20f), new Color(1.0f, 0.94f, 0.80f), 5.0f, 3.5f);

            // Warm interior VIP cabin illumination lights (front, mid, rear)
            cabinInteriorLights.Add(MakePointLight("CabinLight_Front", new Vector3(0f, 3.15f,  2.4f), new Color(1.0f, 0.92f, 0.78f), 6.5f, 3.8f));
            cabinInteriorLights.Add(MakePointLight("CabinLight_Mid",   new Vector3(0f, 3.15f, -1.2f), new Color(1.0f, 0.92f, 0.78f), 6.5f, 3.8f));
            cabinInteriorLights.Add(MakePointLight("CabinLight_Rear",  new Vector3(0f, 3.15f, -4.6f), new Color(1.0f, 0.92f, 0.78f), 6.5f, 3.8f));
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
                0 => 74f, // [1] Full-Dash ETS2 RHD Driver Cockpit
                1 => 56f, // [2] ETS2 Behind-Coach Follow Chase (360 Orbit)
                2 => 58f, // [3] ETS2 Top-Down Overhead Parking / Maneuver Cam
                3 => 66f, // [4] ETS2 Roof-Top Highway Cam
                4 => 62f, // [5] ETS2 Lean-Out Driver Window Reversing Cam
                5 => 64f, // [6] ETS2 Front Bumper Highway Dashcam
                6 => 54f, // [7] ETS2 Low Wheel / Alcoa Rim Action Cam
                7 => 64f, // [8] Executive 2+1 VIP Cabin & Bus TVs
                _ => 44f  // [9] Real-Photo Front-Right 3/4 Showcase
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
            bool headOn = bus != null && bus.HeadlightsOn;
            bool braking = bus != null && bus.IsBraking;
            bool cabinOn = bus != null && bus.CabinLightsOn;
            bool blink = bus != null && bus.BlinkPhaseOn;
            bool haz = bus != null && bus.HazardsActive;

            // 1. SIDE MARKER LIGHTS [G] (ALL 16 amber LED pods + subtle curb spill!)
            float sideGlow = sideLightsOn ? 5.2f : (haz && blink ? 6.0f : 0.0f);
            Color sideCol = new Color(1.0f, 0.46f, 0.02f);
            SetMatEmissionList(sideMarkerMats, sideCol, sideGlow);
            foreach (var sl in sideSpillLights) if (sl != null) sl.enabled = sideLightsOn;

            // 2. TOP ROOF DECO & CLEARANCE LIGHTS [T] (Forehead twin LED bars + triple jewels + corner pods!)
            SetMatEmissionList(topDecoWhiteMats, new Color(0.95f, 0.98f, 1.0f), topLightsOn ? 6.5f : 0.0f);
            SetMatEmissionList(topDecoAmberMats, new Color(1.0f, 0.50f, 0.04f), topLightsOn ? 5.5f : 0.0f);
            if (topHaloLight != null) topHaloLight.enabled = topLightsOn;

            // 3. HEADLIGHTS, DRL & TAIL/BRAKE LIGHTS [L]
            SetMatEmissionList(headlightLensMats, new Color(0.95f, 0.98f, 1.0f), headOn ? 6.5f : 0.35f);
            SetMatEmissionList(drlMats, new Color(0.95f, 0.98f, 1.0f), headOn ? 5.0f : 1.2f);
            SetMatEmissionList(tailBrakeMats, new Color(1.0f, 0.04f, 0.02f), braking ? 7.5f : (headOn ? 2.4f : 0.0f));

            // 4. INTERIOR CABIN VIP LIGHTS [I]
            SetMatEmissionList(cabinLedMats, new Color(1.0f, 0.88f, 0.58f), cabinOn ? 4.2f : 0.0f);
            foreach (var cl in cabinInteriorLights) if (cl != null) cl.enabled = cabinOn;
        }

        private static void SetMatEmissionList(List<Material> list, Color col, float intensity)
        {
            Color finalCol = col * intensity;
            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                if (m == null) continue;
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", finalCol);
                if (m.HasProperty("_EmissiveFactor")) m.SetColor("_EmissiveFactor", finalCol);
                if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", finalCol);
            }
        }

        private void Update()
        {
            if (bus == null) return;
            if (rtGpsMap == null) SetupLiveScreensAndMirrors();
            if (driverSeatMeshObj == null)
            {
                var st = FindChildDeep("Coach_Luxury_DriverSeat");
                if (st != null) { driverSeatMeshObj = st.gameObject; driverSeatMeshObj.SetActive(cameraMode != 0); }
            }
            HandleExtraKeys();
            AnimateCockpitAndRig();
            ApplyAllCoachLights();

            // Refresh live Mirrors, GPS Map & Rear CCTV cleanly every 2 frames (~30 Hz) for smooth FPS!
            rtFrameSkip++;
            if (rtFrameSkip % 2 == 0)
            {
                RenderUtilityCameras();
            }
        }

        private void HandleExtraKeys()
        {
            bool camNext = false, recenter = false, toggleBar = false, drvDoorKey = false;
            bool sideLKey = false, topLKey = false, mirrorHudKey = false, advisorKey = false, todKey = false;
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
            }
#else
            camNext = Input.GetKeyDown(KeyCode.C);
            recenter = Input.GetKeyDown(KeyCode.V);
            toggleBar = Input.GetKeyDown(KeyCode.F1);
            mirrorHudKey = Input.GetKeyDown(KeyCode.F2);
            advisorKey = Input.GetKeyDown(KeyCode.F3);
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
#endif

            if (directCam >= 0) SetCameraMode(directCam);
            else if (camNext) SetCameraMode(cameraMode + 1);
            if (recenter) { lookYaw = 0f; lookPitch = 0f; orbitYaw = 0f; orbitPitch = 11f; }
            if (toggleBar) showControlBar = !showControlBar;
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

            // 9. ETS2 Pneumatic Air-Ride Driver Seat Suspension Physics (gives authentic heavy coach feel!)
            if (bus.busRigidbody != null && dt > 0.0001f)
            {
                Vector3 vel = bus.busRigidbody.linearVelocity;
                Vector3 accelWorld = (vel - prevVelocity) / dt;
                prevVelocity = vel;

                float fwdAccel = Mathf.Clamp(Vector3.Dot(accelWorld, transform.forward), -10f, 8f);
                float latAccel = Mathf.Clamp(Vector3.Dot(accelWorld, transform.right), -8f, 8f);
                float speed01 = Mathf.Clamp01(bus.CurrentSpeedKmh / 100f);

                // Subtle highway tarmac air-seat cushion oscillation (increases gently with coach speed!)
                roadWavePhase += dt * (4.0f + speed01 * 9.5f);
                float roadTargetY = (Mathf.Sin(roadWavePhase) * 0.008f + Mathf.Sin(roadWavePhase * 2.3f) * 0.004f) * speed01;
                float springForce = (roadTargetY - seatBounceY) * 42f - seatBounceVel * 7.2f;
                seatBounceVel += springForce * dt;
                seatBounceY = Mathf.Clamp(seatBounceY + seatBounceVel * dt, -0.025f, 0.025f);

                // Braking nose-dive / diesel throttle squat + gentle corner body roll + natural look-into-turn!
                seatPitchNod = Mathf.Lerp(seatPitchNod, -fwdAccel * 0.42f, dt * 5.5f);
                seatRollLean = Mathf.Lerp(seatRollLean, -latAccel * 0.45f, dt * 4.5f);
                steerLookYaw = Mathf.Lerp(steerLookYaw, bus.SmoothedSteer * (5.5f + speed01 * 3.0f), dt * 4.0f);
            }
        }

        private void LateUpdate()
        {
            if (mainCam == null) mainCam = Camera.main;
            if (mainCam == null) return;

            bool rmb = false, lmb = false;
            Vector2 delta = Vector2.zero;
            float scroll = 0f;
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null)
            {
                rmb = mouse.rightButton.isPressed;
                lmb = mouse.leftButton.isPressed;
                delta = mouse.delta.ReadValue();
                scroll = mouse.scroll.ReadValue().y * 0.004f;
            }
#else
            rmb = Input.GetMouseButton(1);
            lmb = Input.GetMouseButton(0);
            delta = new Vector2(Input.GetAxis("Mouse X") * 12f, Input.GetAxis("Mouse Y") * 12f);
            scroll = Input.GetAxis("Mouse ScrollWheel") * 4f;
#endif

            if (cameraMode == 0 && cockpitCameraAnchor != null)
            {
                // [1] Official ETS2 Interior RHD Driver Cockpit (full dash + air-ride seat + free RMB head-look)
                if (rmb)
                {
                    lookYaw = Mathf.Clamp(lookYaw + delta.x * 0.24f, -115f, 115f);
                    lookPitch = Mathf.Clamp(lookPitch - delta.y * 0.18f, -32f, 24f);
                }
                Vector3 airOffset = transform.up * seatBounceY;
                mainCam.transform.position = cockpitCameraAnchor.position + airOffset;
                mainCam.transform.rotation = cockpitCameraAnchor.rotation
                    * Quaternion.Euler(lookPitch + seatPitchNod, lookYaw + steerLookYaw, seatRollLean);
            }
            else if (cameraMode == 1)
            {
                // [2] Official ETS2 Behind-Coach Follow Chase Cam (smooth spring follow + 360 mouse orbit + scroll zoom)
                if (rmb || lmb)
                {
                    orbitYaw += delta.x * 0.30f;
                    orbitPitch = Mathf.Clamp(orbitPitch - delta.y * 0.22f, -4f, 52f);
                }
                orbitDist = Mathf.Clamp(orbitDist - scroll * 2.5f, 9.0f, 26.0f);
                Quaternion q = Quaternion.Euler(orbitPitch, transform.eulerAngles.y + orbitYaw, 0f);
                Vector3 pivot = transform.position + Vector3.up * 2.25f;
                Vector3 desired = pivot - (q * Vector3.forward) * orbitDist;
                desired.y = Mathf.Max(0.85f, desired.y);
                mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, desired, Time.deltaTime * 8.5f);
                mainCam.transform.LookAt(pivot + transform.forward * 2.5f);
            }
            else if (cameraMode == 2)
            {
                // [3] Official ETS2 Top-Down Overhead Parking / Terminal Maneuver Cam
                Vector3 desired = transform.TransformPoint(new Vector3(0f, 19.5f, -5.5f));
                mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, desired, Time.deltaTime * 10f);
                mainCam.transform.LookAt(transform.TransformPoint(new Vector3(0f, 1.0f, 0.5f)));
            }
            else if (cameraMode == 3)
            {
                // [4] Official ETS2 Roof-Top Highway Cam
                mainCam.transform.position = transform.TransformPoint(new Vector3(0f, 4.18f, 4.4f));
                mainCam.transform.rotation = transform.rotation * Quaternion.Euler(7.5f, 0f, 0f);
            }
            else if (cameraMode == 4)
            {
                // [5] Official ETS2 Lean-Out Driver Window Reversing Cam (looks cleanly back along right flank & wheels!)
                if (rmb)
                {
                    lookYaw = Mathf.Clamp(lookYaw + delta.x * 0.24f, -45f, 45f);
                    lookPitch = Mathf.Clamp(lookPitch - delta.y * 0.18f, -20f, 20f);
                }
                mainCam.transform.position = transform.TransformPoint(new Vector3(1.62f, 2.22f, 5.10f));
                mainCam.transform.rotation = transform.rotation * Quaternion.Euler(9.5f + lookPitch, 173.5f + lookYaw, 0f);
            }
            else if (cameraMode == 5)
            {
                // [6] Official ETS2 Front Bumper Highway Dashcam (right above KDL 166V)
                mainCam.transform.position = transform.TransformPoint(new Vector3(0f, 1.12f, 7.12f));
                mainCam.transform.rotation = transform.rotation * Quaternion.Euler(2.0f, 0f, 0f);
            }
            else if (cameraMode == 6)
            {
                // [7] Official ETS2 Low Wheel / Suspension / Chrome Alcoa Rim Action Cam
                mainCam.transform.position = transform.TransformPoint(new Vector3(2.85f, 0.92f, 1.85f));
                mainCam.transform.LookAt(transform.TransformPoint(new Vector3(1.15f, 0.72f, 4.55f)));
            }
            else if (cameraMode == 7 && cabinCameraAnchor != null)
            {
                // [8] Executive 2+1 VIP Passenger Cabin & Bus TVs Cam
                if (rmb)
                {
                    lookYaw = Mathf.Clamp(lookYaw + delta.x * 0.24f, -95f, 95f);
                    lookPitch = Mathf.Clamp(lookPitch - delta.y * 0.18f, -25f, 25f);
                }
                mainCam.transform.position = cabinCameraAnchor.position;
                mainCam.transform.rotation = cabinCameraAnchor.rotation * Quaternion.Euler(lookPitch, lookYaw, 0f);
            }
            else if (frontShowcaseAnchor != null)
            {
                // [9] Real-Photo Front-Right 3/4 Highway Showcase Cam
                mainCam.transform.position = frontShowcaseAnchor.position;
                mainCam.transform.LookAt(transform.TransformPoint(new Vector3(0f, 1.85f, 0.2f)));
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
                4 => "[5] ETS2 Lean-Out Window",
                5 => "[6] ETS2 Bumper Dashcam",
                6 => "[7] ETS2 Wheel Action",
                7 => "[8] VIP 2+1 Cabin",
                _ => "[9] Front 3/4 Showcase"
            };
            string todLabel = lightingPreset == 0 ? "DAY" : (lightingPreset == 1 ? "SUNSET" : "NIGHT");
            string info =
                $"<b>ENA COACH • MARCOPOLO G7 (KDL 166V • SCANIA K410 6x2)</b>  |  Cam [C / 1-9]: <color=#FFD24A><b>{camLabel}</b></color>  |  Time: <b>{todLabel}</b>\n" +
                $"W/S Drive • A/D Steer • Space AirBrake • RMB Look • [V] Center • [F2] Mirrors • [F3] Advisor • [F1] Bar";
            GUI.Box(new Rect(12f, 10f, Mathf.Min(Screen.width - 24f, 760f), 44f), info, panelStyle);

            // OFFICIAL ETS2 BOTTOM-RIGHT ROUTE ADVISOR / TELEMETRY PANEL ([F3] toggle)!
            if (showRouteAdvisor)
            {
                float rw = 296f, rh = 114f;
                float rx = Screen.width - rw - 12f;
                float ry = Screen.height - rh - (showControlBar ? 38f : 12f);
                string sigL = (bus.LeftIndicatorActive && bus.BlinkPhaseOn) ? "<color=#36FF6E><b>◄</b></color>" : "<color=#465060>◄</color>";
                string sigR = (bus.RightIndicatorActive && bus.BlinkPhaseOn) ? "<color=#36FF6E><b>►</b></color>" : "<color=#465060>►</color>";
                string ccTag = bus.CruiseControlOn ? $"  <color=#42FF7A>CC {bus.CruiseTargetKmh:0}</color>" : "";
                string retTag = bus.RetarderStage > 0 ? $"  <color=#FF9922>RET-{bus.RetarderStage}</color>" : "";
                string prkTag = bus.ParkingBrakeOn ? "  <color=#FF4433><b>[P]</b></color>" : "";
                string advisorTxt =
                    $"<size=11><color=#88B4E0><b>ETS2 ROUTE ADVISOR • NAIROBI → KISUMU</b></color></size>\n" +
                    $"{sigL}   <size=20><color=#38E0FF><b>{bus.CurrentSpeedKmh:0}</b></color></size> <size=11>km/h</size>   " +
                    $"<size=17><color=#FFD24A><b>{bus.GearLabel}</b></color></size>   {sigR}{prkTag}\n" +
                    $"<size=11>RPM: <b>{bus.EngineRpm:0}</b>{ccTag}{retTag}   |   Air: <b>{bus.AirPressureBar:0.0} BAR</b>\n" +
                    $"Fuel: <b>{bus.FuelPercent:0}%</b>   |   Odo: <b>{bus.OdometerKm:0.0} km</b></size>";
                GUI.Box(new Rect(rx, ry, rw, rh), advisorTxt, panelStyle);

                // Clean fuel & air visual bars inside bottom of Route Advisor
                float barY = ry + rh - 14f;
                GUI.DrawTexture(new Rect(rx + 10f, barY, 132f, 6f), texOff);
                GUI.DrawTexture(new Rect(rx + 10f, barY, 132f * Mathf.Clamp01(bus.FuelPercent / 100f), 6f), texOn);
                GUI.DrawTexture(new Rect(rx + 154f, barY, 132f, 6f), texOff);
                GUI.DrawTexture(new Rect(rx + 154f, barY, 132f * Mathf.Clamp01(bus.AirPressureBar / 10f), 6f), texAmber);
            }

            if (!showControlBar) return;

            // Compact ETS2 Interactive Bottom Control Bar with Dedicated Side Lights [G], Top Lights [T], Mirrors [F2], Dusk/Night [B]!
            float barH = 26f, y = Screen.height - barH - 6f, x = 10f, gap = 4f;
            void Btn(string label, float w, GUIStyle st, System.Action onClick)
            {
                if (x + w > Screen.width - 8f) return;
                if (GUI.Button(new Rect(x, y, w, barH), label, st)) onClick?.Invoke();
                x += w + gap;
            }

            Btn("CAM [C]", 66f, btnOffStyle, () => SetCameraMode(cameraMode + 1));
            Btn("MIRRORS [F2]", 92f, showEts2MirrorHud ? btnOnStyle : btnOffStyle, ToggleMirrorHud);
            Btn("HEAD [L]", 68f, bus.HeadlightsOn ? btnOnStyle : btnOffStyle, bus.ToggleHeadlights);
            Btn("SIDE LT [G]", 80f, sideLightsOn ? btnAmberStyle : btnOffStyle, ToggleSideLights);
            Btn("TOP LT [T]", 76f, topLightsOn ? btnAmberStyle : btnOffStyle, ToggleTopLights);
            Btn("CABIN [I]", 70f, bus.CabinLightsOn ? btnOnStyle : btnOffStyle, bus.ToggleCabinLights);
            Btn("WIPER [K]", 72f, bus.WipersOn ? btnOnStyle : btnOffStyle, bus.ToggleWipers);
            Btn("PASS [O]", 68f, bus.DoorOpen ? btnOnStyle : btnOffStyle, bus.ToggleDoor);
            Btn("DRV [F]", 62f, driverDoorOpen ? btnOnStyle : btnOffStyle, ToggleDriverDoor);
            Btn("BAYS [Y]", 66f, bus.LuggageOpen ? btnOnStyle : btnOffStyle, bus.ToggleLuggage);
            Btn("PARK [P]", 68f, bus.ParkingBrakeOn ? btnWarnStyle : btnOffStyle, bus.ToggleParkingBrake);
            Btn("HAZ [Z]", 60f, bus.HazardsActive ? btnWarnStyle : btnOffStyle, bus.ToggleHazards);
            Btn($"SKY:{todLabel} [B]", 96f, lightingPreset > 0 ? btnAmberStyle : btnOffStyle, CycleLightingTime);
            Btn("HORN [H]", 68f, btnOffStyle, () => GetComponent<VolvoBusAudioDriver>()?.PlayRealAirHorn());
        }
    }
}

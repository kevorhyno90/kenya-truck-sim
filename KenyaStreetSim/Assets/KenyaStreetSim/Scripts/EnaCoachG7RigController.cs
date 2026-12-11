using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim
{
    /// <summary>
    /// Live interactive rig & ETS2 4-mode camera controller for the custom 8K Blender
    /// ENA Coach Marcopolo Paradiso G7 1200 (KDL 166V, 6x2, 2.60m x 13.95m x 3.80m).
    /// Drives the coach's own built-in 3D luxury wrap-around Scania cockpit:
    ///   - Walnut & leather Scania Steering Wheel (+/-420 deg)
    ///   - Live 3D crimson Speedometer & RPM needles
    ///   - Animated Accelerator/Brake pedals & Pneumatic Park-Brake lever
    ///   - Independently openable Curbside Passenger Door [O], Driver Door [U], and all 6 Luggage Bays [L]
    ///   - Dual 3D Pantograph Windshield Wipers [K]
    ///   - ETS2 4-Mode Camera [C]: [1] Wide RHD Cockpit POV, [2] 360 Chase Orbit, [3] VIP 2+1 Cabin & Bus TVs, [4] Front 3/4 Showcase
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

        [Header("Live State")]
        public bool driverDoorOpen = false;
        public int cameraMode = 0; // 0=ETS2 Cockpit, 1=Chase Orbit, 2=Executive Cabin, 3=Front 3/4 Showcase
        public bool showControlBar = true;

        private Quaternion steerBaseRot;
        private Quaternion speedNeedleBaseRot;
        private Quaternion rpmNeedleBaseRot;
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

        private float passDoorAnim;
        private float drvDoorAnim;
        private float lugAnim;
        private float parkAnim;
        private float wiperPhase;
        private float smoothSpeed;
        private float smoothRpm;

        // Camera state
        private Camera mainCam;
        private float lookYaw;
        private float lookPitch;
        private float orbitYaw = 0f;
        private float orbitPitch = 10f;
        private float orbitDist = 14.8f;

        // Compact ETS2 HUD styles
        private GUIStyle panelStyle;
        private GUIStyle btnOffStyle;
        private GUIStyle btnOnStyle;
        private GUIStyle btnWarnStyle;
        private Texture2D texBg, texOff, texOn, texWarn;

        public void ToggleDriverDoor() => driverDoorOpen = !driverDoorOpen;

        public void SetCameraMode(int newMode)
        {
            cameraMode = ((newMode % 4) + 4) % 4;
            lookYaw = 0f;
            lookPitch = 0f;
            if (cameraMode == 1) { orbitYaw = 0f; orbitPitch = 10f; }
            ApplyCameraFov();
        }

        private void Awake()
        {
            if (bus == null) bus = GetComponent<MarcopoloBusController>();
            CacheBasePoses();
        }

        private void Start()
        {
            mainCam = Camera.main;
            ApplyCameraFov();
        }

        private void OnDestroy()
        {
            if (texBg != null) Destroy(texBg);
            if (texOff != null) Destroy(texOff);
            if (texOn != null) Destroy(texOn);
            if (texWarn != null) Destroy(texWarn);
        }

        private void CacheBasePoses()
        {
            if (steeringWheelPivot != null) steerBaseRot = steeringWheelPivot.localRotation;
            if (speedNeedlePivot != null) speedNeedleBaseRot = speedNeedlePivot.localRotation;
            if (rpmNeedlePivot != null) rpmNeedleBaseRot = rpmNeedlePivot.localRotation;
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

        private void ApplyCameraFov()
        {
            if (mainCam == null) mainCam = Camera.main;
            if (mainCam == null) return;
            mainCam.nearClipPlane = 0.05f;
            mainCam.fieldOfView = cameraMode switch
            {
                0 => 66f, // Authentic commanding wide ETS2 cockpit FOV!
                2 => 64f, // Executive 2+1 cabin view
                3 => 44f, // Dramatic telephoto front-right 3/4 showcase angle!
                _ => 56f  // Chase / Orbit
            };
        }

        private void Update()
        {
            if (bus == null) return;
            HandleExtraKeys();
            AnimateCockpitAndRig();
        }

        private void HandleExtraKeys()
        {
            bool camNext = false, recenter = false, toggleBar = false, drvDoorKey = false, hornKey = false;
            int directCam = -1;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                camNext = kb.cKey.wasPressedThisFrame;
                recenter = kb.vKey.wasPressedThisFrame;
                toggleBar = kb.f1Key.wasPressedThisFrame;
                drvDoorKey = kb.uKey.wasPressedThisFrame;
                hornKey = kb.gKey.wasPressedThisFrame;
                if (kb.digit1Key.wasPressedThisFrame) directCam = 0;
                else if (kb.digit2Key.wasPressedThisFrame) directCam = 1;
                else if (kb.digit3Key.wasPressedThisFrame) directCam = 2;
                else if (kb.digit4Key.wasPressedThisFrame) directCam = 3;
            }
#else
            camNext = Input.GetKeyDown(KeyCode.C);
            recenter = Input.GetKeyDown(KeyCode.V);
            toggleBar = Input.GetKeyDown(KeyCode.F1);
            drvDoorKey = Input.GetKeyDown(KeyCode.U);
            hornKey = Input.GetKeyDown(KeyCode.G);
            if (Input.GetKeyDown(KeyCode.Alpha1)) directCam = 0;
            else if (Input.GetKeyDown(KeyCode.Alpha2)) directCam = 1;
            else if (Input.GetKeyDown(KeyCode.Alpha3)) directCam = 2;
            else if (Input.GetKeyDown(KeyCode.Alpha4)) directCam = 3;
#endif

            if (directCam >= 0) SetCameraMode(directCam);
            else if (camNext) SetCameraMode(cameraMode + 1);
            if (recenter) { lookYaw = 0f; lookPitch = 0f; orbitYaw = 0f; orbitPitch = 10f; }
            if (toggleBar) showControlBar = !showControlBar;
            if (drvDoorKey) ToggleDriverDoor();
            if (hornKey) GetComponent<VolvoBusAudioDriver>()?.PlayRealAirHorn();
        }

        private void AnimateCockpitAndRig()
        {
            float dt = Time.deltaTime;
            smoothSpeed = Mathf.Lerp(smoothSpeed, bus.CurrentSpeedKmh, dt * 8f);
            smoothRpm = Mathf.Lerp(smoothRpm, bus.EngineRpm, dt * 9f);

            // 1. Steering Wheel (tilted ~26 deg steering column; spins cleanly around local Z in glTF/Unity!)
            if (steeringWheelPivot != null)
            {
                // Steering wheel spins smoothly around its face normal (local Y in Blender -> local Z in glTF/Unity)
                float wheelDeg = -bus.SmoothedSteer * 420f;
                steeringWheelPivot.localRotation = steerBaseRot * Quaternion.Euler(0f, 0f, wheelDeg);
            }

            // 2. Live 3D Crimson Speedometer (0..140 km/h -> 240 deg clockwise sweep) & RPM (0..3000 -> 240 deg)
            if (speedNeedlePivot != null)
            {
                float spdT = Mathf.Clamp01(smoothSpeed / 140f);
                float deg = Mathf.Lerp(-120f, 120f, spdT);
                speedNeedlePivot.localRotation = speedNeedleBaseRot * Quaternion.Euler(0f, 0f, -deg);
            }
            if (rpmNeedlePivot != null)
            {
                float rpmT = Mathf.Clamp01(smoothRpm / 3000f);
                float deg = Mathf.Lerp(-120f, 120f, rpmT);
                rpmNeedlePivot.localRotation = rpmNeedleBaseRot * Quaternion.Euler(0f, 0f, -deg);
            }

            // 3. Pneumatic Park Brake Lever [P]
            parkAnim = Mathf.MoveTowards(parkAnim, bus.ParkingBrakeOn ? 1f : 0f, dt * 5f);
            if (parkBrakeLeverPivot != null)
                parkBrakeLeverPivot.localRotation = parkBrakeBaseRot * Quaternion.Euler(-parkAnim * 38f, 0f, 0f);

            // 4. Accelerator & Brake Pedals
            float thr01 = Mathf.Clamp01(bus.ThrottleInput);
            float brk01 = bus.IsBraking ? 1f : Mathf.Clamp01(-bus.ThrottleInput);
            if (pedalAccelerator != null)
                pedalAccelerator.localRotation = accelBaseRot * Quaternion.Euler(thr01 * 22f, 0f, 0f);
            if (pedalBrake != null)
                pedalBrake.localRotation = brakeBaseRot * Quaternion.Euler(brk01 * 24f, 0f, 0f);

            // 5. Curbside Passenger Plug-Door [O] (slides smoothly outward & forward along Kenyan left curb -X)
            passDoorAnim = Mathf.MoveTowards(passDoorAnim, bus.DoorOpen ? 1f : 0f, dt * 2.2f);
            if (passengerDoorPivot != null)
            {
                float outS = Mathf.Sin(Mathf.Clamp01(passDoorAnim * 1.4f) * Mathf.PI * 0.5f);
                float slideF = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((passDoorAnim - 0.15f) / 0.85f));
                passengerDoorPivot.localPosition = passDoorBasePos + new Vector3(-0.22f * outS, 0f, 0.72f * slideF);
                passengerDoorPivot.localRotation = passDoorBaseRot * Quaternion.Euler(0f, -12f * outS, 0f);
            }

            // 6. Right-Hand Driver Door [U] (swings smoothly outward around front hinge)
            drvDoorAnim = Mathf.MoveTowards(drvDoorAnim, driverDoorOpen ? 1f : 0f, dt * 2.4f);
            if (driverDoorPivot != null)
            {
                float e = Mathf.SmoothStep(0f, 1f, drvDoorAnim);
                driverDoorPivot.localRotation = drvDoorBaseRot * Quaternion.Euler(0f, -72f * e, 0f);
            }

            // 7. All 6 Under-Floor Luggage Bay Doors [L] (swing smoothly upward +88 deg on left & right sides!)
            lugAnim = Mathf.MoveTowards(lugAnim, bus.LuggageOpen ? 1f : 0f, dt * 2.1f);
            float lugE = Mathf.SmoothStep(0f, 1f, lugAnim);
            if (luggageRightPivots != null && lugRBaseRots != null)
            {
                for (int i = 0; i < luggageRightPivots.Length; i++)
                    if (luggageRightPivots[i] != null)
                        luggageRightPivots[i].localRotation = lugRBaseRots[i] * Quaternion.Euler(0f, 0f, 88f * lugE);
            }
            if (luggageLeftPivots != null && lugLBaseRots != null)
            {
                for (int i = 0; i < luggageLeftPivots.Length; i++)
                    if (luggageLeftPivots[i] != null)
                        luggageLeftPivots[i].localRotation = lugLBaseRots[i] * Quaternion.Euler(0f, 0f, -88f * lugE);
            }

            // 8. Dual 3D Pantograph Wipers [K]
            if (bus.WipersOn) wiperPhase += dt * 3.8f;
            else wiperPhase = Mathf.MoveTowards(wiperPhase, 0f, dt * 4.5f);
            float wAng = bus.WipersOn ? Mathf.Sin(wiperPhase) * 34f : 0f;
            if (wiperLeft != null) wiperLeft.localRotation = wiperLBaseRot * Quaternion.Euler(0f, 0f, wAng);
            if (wiperRight != null) wiperRight.localRotation = wiperRBaseRot * Quaternion.Euler(0f, 0f, -wAng);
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
                // ETS2 Driver Cockpit POV (RMB drags head smoothly to check mirrors, switches, or look back down aisle!)
                if (rmb)
                {
                    lookYaw = Mathf.Clamp(lookYaw + delta.x * 0.24f, -110f, 110f);
                    lookPitch = Mathf.Clamp(lookPitch - delta.y * 0.18f, -32f, 24f);
                }
                mainCam.transform.position = cockpitCameraAnchor.position;
                mainCam.transform.rotation = cockpitCameraAnchor.rotation * Quaternion.Euler(lookPitch, lookYaw, 0f);
            }
            else if (cameraMode == 1)
            {
                // 360 Free-Orbit Chase Camera
                if (rmb || lmb)
                {
                    orbitYaw += delta.x * 0.30f;
                    orbitPitch = Mathf.Clamp(orbitPitch - delta.y * 0.22f, -6f, 52f);
                }
                orbitDist = Mathf.Clamp(orbitDist - scroll * 2.5f, 8.0f, 26.0f);
                Quaternion q = Quaternion.Euler(orbitPitch, transform.eulerAngles.y + orbitYaw, 0f);
                Vector3 pivot = transform.position + Vector3.up * 2.0f;
                Vector3 desired = pivot - (q * Vector3.forward) * orbitDist;
                desired.y = Mathf.Max(0.75f, desired.y);
                mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, desired, Time.deltaTime * 10f);
                mainCam.transform.LookAt(pivot);
            }
            else if (cameraMode == 2 && cabinCameraAnchor != null)
            {
                // Executive 2+1 Cabin View looking forward at Bus TVs & red-carpet aisle
                if (rmb)
                {
                    lookYaw = Mathf.Clamp(lookYaw + delta.x * 0.24f, -95f, 95f);
                    lookPitch = Mathf.Clamp(lookPitch - delta.y * 0.18f, -25f, 25f);
                }
                mainCam.transform.position = cabinCameraAnchor.position;
                mainCam.transform.rotation = cabinCameraAnchor.rotation * Quaternion.Euler(lookPitch, lookYaw, 0f);
            }
            else if (cameraMode == 3 && frontShowcaseAnchor != null)
            {
                // Real-Photo Front-Right 3/4 Highway Showcase Angle
                mainCam.transform.position = frontShowcaseAnchor.position;
                mainCam.transform.LookAt(transform.TransformPoint(new Vector3(0f, 1.88f, 0.8f)));
            }
        }

        private void EnsureStyles()
        {
            if (panelStyle != null) return;
            texBg = MakeTex(new Color(0.04f, 0.07f, 0.12f, 0.84f));
            texOff = MakeTex(new Color(0.11f, 0.15f, 0.22f, 0.90f));
            texOn = MakeTex(new Color(0.08f, 0.50f, 0.30f, 0.95f));
            texWarn = MakeTex(new Color(0.82f, 0.22f, 0.10f, 0.95f));

            panelStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 13,
                richText = true,
                padding = new RectOffset(10, 10, 8, 8)
            };
            panelStyle.normal.background = texBg;
            panelStyle.normal.textColor = Color.white;

            btnOffStyle = MakeBtn(texOff, new Color(0.90f, 0.94f, 0.99f));
            btnOnStyle = MakeBtn(texOn, Color.white);
            btnWarnStyle = MakeBtn(texWarn, Color.white);
        }

        private static GUIStyle MakeBtn(Texture2D bg, Color txt)
        {
            var s = new GUIStyle(GUI.skin.button) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            s.normal.background = s.hover.background = s.active.background = bg;
            s.normal.textColor = txt; s.hover.textColor = s.active.textColor = Color.white;
            return s;
        }

        private static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.SetPixels(new[] { c, c, c, c }); t.Apply(); return t;
        }

        private void OnGUI()
        {
            if (bus == null) return;
            EnsureStyles();

            string camLabel = cameraMode switch
            {
                0 => "ETS2 RHD Cockpit [1]",
                1 => "360 Chase Orbit [2]",
                2 => "VIP 2+1 Cabin [3]",
                _ => "Front 3/4 Showcase [4]"
            };
            string info =
                $"<b>ENA COACH • MARCOPOLO PARADISO G7 (KDL 166V • 6x2 • 2.60m × 13.95m)</b>   |   <color=#38E0FF><b>{bus.CurrentSpeedKmh:0} km/h</b></color>   |   Gear: <color=#FFD24A><b>{bus.GearLabel}</b></color>   |   RPM: {bus.EngineRpm:0}\n" +
                $"Cam [C / 1-4]: <b>{camLabel}</b>   |   W/S Drive • A/D Steer • Space Brake • RMB Look • [V] Center • [F1] Bar";
            GUI.Box(new Rect(14, 12, 740, 48), info, panelStyle);

            if (!showControlBar) return;

            float barH = 28f, y = Screen.height - barH - 8f, x = 14f, gap = 6f;
            void Btn(string label, float w, bool active, bool warn, System.Action onClick)
            {
                var st = active ? (warn ? btnWarnStyle : btnOnStyle) : btnOffStyle;
                if (GUI.Button(new Rect(x, y, w, barH), label, st)) onClick?.Invoke();
                x += w + gap;
            }

            Btn("CAM [C]", 82f, false, false, () => SetCameraMode(cameraMode + 1));
            Btn("PASS DOOR [O]", 112f, bus.DoorOpen, false, bus.ToggleDoor);
            Btn("DRV DOOR [U]", 104f, driverDoorOpen, false, ToggleDriverDoor);
            Btn("LUGGAGE [L]", 102f, bus.LuggageOpen, false, bus.ToggleLuggage);
            Btn("WIPERS [K]", 92f, bus.WipersOn, false, bus.ToggleWipers);
            Btn("LIGHTS [H]", 92f, bus.HeadlightsOn, false, bus.ToggleHeadlights);
            Btn("PARK [P]", 84f, bus.ParkingBrakeOn, true, bus.ToggleParkingBrake);
            Btn("HAZARD [Z]", 94f, bus.HazardsActive, true, bus.ToggleHazards);
            Btn("HORN [G]", 82f, false, false, () => GetComponent<VolvoBusAudioDriver>()?.PlayRealAirHorn());
        }
    }
}

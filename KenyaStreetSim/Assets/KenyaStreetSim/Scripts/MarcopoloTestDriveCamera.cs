using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim
{
    /// <summary>
    /// ETS2-style Driver Cockpit (default) / Chase / Side Showcase camera with mouse-look
    /// and an interactive ETS2 bus controls bar for the Marcopolo Paradiso 1800 DD (8x2).
    /// Controls:
    ///   [C]       : Cycle Cockpit / Chase / Side camera
    ///   RightDrag : Look around cab & mirrors (in Cockpit view)
    ///   [V]       : Recenter cab view
    ///   [F1]      : Toggle on-screen controls bar
    /// </summary>
    public class MarcopoloTestDriveCamera : MonoBehaviour
    {
        public MarcopoloBusController bus;
        public MarcopoloEts2Cockpit cockpit;
        public Transform chaseTarget;
        public Transform cockpitAnchor;
        public Transform sideAnchor;

        [Header("Camera FOVs")]
        public float cockpitFov = 68f;
        public float exteriorFov = 58f;

        // 0 = Chase, 1 = Cockpit (default ETS2 view!), 2 = Side
        public int mode = 1;
        public bool showControlBar = true;

        private Camera cachedCam;
        private float lookYaw = 0f;
        private float lookPitch = 0f;

        private GUIStyle panelStyle;
        private GUIStyle btnOffStyle;
        private GUIStyle btnOnStyle;
        private GUIStyle btnWarnStyle;
        private Texture2D texBg;
        private Texture2D texOff;
        private Texture2D texOn;
        private Texture2D texWarn;

        private void Awake()
        {
            cachedCam = GetComponent<Camera>();
            if (cockpit == null && bus != null)
                cockpit = bus.GetComponent<MarcopoloEts2Cockpit>();
        }

        private void Start()
        {
            ApplyModeState();
        }

        private void OnDestroy()
        {
            if (texBg != null) Destroy(texBg);
            if (texOff != null) Destroy(texOff);
            if (texOn != null) Destroy(texOn);
            if (texWarn != null) Destroy(texWarn);
        }

        public void SetCameraMode(int newMode)
        {
            mode = ((newMode % 3) + 3) % 3;
            lookYaw = 0f;
            lookPitch = 0f;
            ApplyModeState();
        }

        private void ApplyModeState()
        {
            bool inCockpit = (mode == 1);
            if (cockpit != null) cockpit.SetCockpitVisible(inCockpit);
            if (cachedCam != null) cachedCam.fieldOfView = inCockpit ? cockpitFov : exteriorFov;
        }

        void LateUpdate()
        {
            if (bus == null) return;
            if (cockpit == null) cockpit = bus.GetComponent<MarcopoloEts2Cockpit>();

            bool camPressed = false;
            bool recenterPressed = false;
            bool toggleHudPressed = false;
            bool rmbHeld = false;
            Vector2 mouseDelta = Vector2.zero;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                camPressed = kb.cKey.wasPressedThisFrame;
                recenterPressed = kb.vKey.wasPressedThisFrame;
                toggleHudPressed = kb.f1Key.wasPressedThisFrame;
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                rmbHeld = mouse.rightButton.isPressed;
                mouseDelta = mouse.delta.ReadValue();
            }
#else
            camPressed = Input.GetKeyDown(KeyCode.C);
            recenterPressed = Input.GetKeyDown(KeyCode.V);
            toggleHudPressed = Input.GetKeyDown(KeyCode.F1);
            rmbHeld = Input.GetMouseButton(1);
            mouseDelta = new Vector2(Input.GetAxis("Mouse X") * 12f, Input.GetAxis("Mouse Y") * 12f);
#endif

            if (camPressed) SetCameraMode(mode + 1);
            if (toggleHudPressed) showControlBar = !showControlBar;

            if (mode == 1 && cockpitAnchor != null)
            {
                if (recenterPressed)
                {
                    lookYaw = 0f;
                    lookPitch = 0f;
                }
                else if (rmbHeld)
                {
                    lookYaw = Mathf.Clamp(lookYaw + mouseDelta.x * 0.22f, -68f, 68f);
                    lookPitch = Mathf.Clamp(lookPitch - mouseDelta.y * 0.18f, -28f, 22f);
                }

                if (cockpit != null) cockpit.SetCockpitVisible(true);
                transform.position = cockpitAnchor.position;
                transform.rotation = cockpitAnchor.rotation * Quaternion.Euler(lookPitch, lookYaw, 0f);
            }
            else if (mode == 0 && chaseTarget != null)
            {
                if (cockpit != null) cockpit.SetCockpitVisible(false);
                Vector3 desiredPos = chaseTarget.TransformPoint(new Vector3(0f, 4.8f, -15.8f));
                transform.position = Vector3.Lerp(transform.position, desiredPos, Time.deltaTime * 6f);
                transform.LookAt(chaseTarget.position + Vector3.up * 2.1f);
            }
            else if (mode == 2 && sideAnchor != null)
            {
                if (cockpit != null) cockpit.SetCockpitVisible(false);
                transform.position = sideAnchor.position;
                transform.LookAt(bus.transform.position + Vector3.up * 1.9f);
            }
        }

        private void EnsureStyles()
        {
            if (panelStyle != null) return;
            texBg = MakeTex(new Color(0.05f, 0.08f, 0.13f, 0.82f));
            texOff = MakeTex(new Color(0.11f, 0.15f, 0.22f, 0.90f));
            texOn = MakeTex(new Color(0.08f, 0.48f, 0.28f, 0.95f));
            texWarn = MakeTex(new Color(0.76f, 0.18f, 0.12f, 0.95f));

            panelStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 13,
                richText = true,
                padding = new RectOffset(10, 10, 8, 8)
            };
            panelStyle.normal.background = texBg;
            panelStyle.normal.textColor = Color.white;

            btnOffStyle = MakeBtnStyle(texOff, new Color(0.88f, 0.93f, 0.98f));
            btnOnStyle = MakeBtnStyle(texOn, Color.white);
            btnWarnStyle = MakeBtnStyle(texWarn, Color.white);
        }

        private static GUIStyle MakeBtnStyle(Texture2D bg, Color txt)
        {
            var s = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            s.normal.background = bg;
            s.hover.background = bg;
            s.active.background = bg;
            s.normal.textColor = txt;
            s.hover.textColor = Color.white;
            s.active.textColor = Color.white;
            return s;
        }

        private static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.SetPixels(new[] { c, c, c, c });
            t.Apply();
            return t;
        }

        void OnGUI()
        {
            if (bus == null) return;
            EnsureStyles();

            string camName = mode == 1 ? "ETS2 Cockpit" : (mode == 0 ? "Chase" : "Side");
            string ind = bus.IndicatorState switch
            {
                -1 => "<color=#42FF7A>LEFT</color>",
                1 => "<color=#42FF7A>RIGHT</color>",
                2 => "<color=#FF5544>HAZARD</color>",
                _ => "OFF"
            };

            string info =
                $"<b>MARCOPOLO PARADISO 1800 DD (8x2)</b>  |  <color=#38E0FF><b>{bus.CurrentSpeedKmh:0} km/h</b></color>  |  Gear: <color=#FFD24A><b>{bus.GearLabel}</b></color>  |  RPM: {bus.EngineRpm:0}\n" +
                $"Air: {bus.AirPressureBar:0.0} BAR  |  Cam [C]: <b>{camName}</b>  |  Sig: {ind}  |  RMB Drag: Look  |  [F1]: Bar";
            GUI.Box(new Rect(14, 12, 620, 48), info, panelStyle);

            if (!showControlBar) return;

            // Compact clickable ETS2 bottom control strip (ultra-slim so full steering wheel & road stay clear!)
            float barH = 28f;
            float y = Screen.height - barH - 6f;
            float w = 86f;
            float gap = 4f;
            int count = 11;
            float totalW = count * w + (count - 1) * gap;
            float x = (Screen.width - totalW) * 0.5f;

            if (GUI.Button(new Rect(x, y, w, barH), $"LIGHTS [H]", bus.HeadlightsOn ? btnOnStyle : btnOffStyle)) bus.ToggleHeadlights();
            x += w + gap;
            if (GUI.Button(new Rect(x, y, w, barH), $"< LEFT [Q]", bus.IndicatorState == -1 ? btnOnStyle : btnOffStyle)) bus.ToggleLeftSignal();
            x += w + gap;
            if (GUI.Button(new Rect(x, y, w, barH), $"RIGHT > [E]", bus.IndicatorState == 1 ? btnOnStyle : btnOffStyle)) bus.ToggleRightSignal();
            x += w + gap;
            if (GUI.Button(new Rect(x, y, w, barH), $"HAZARD [Z]", bus.HazardsActive ? btnWarnStyle : btnOffStyle)) bus.ToggleHazards();
            x += w + gap;
            if (GUI.Button(new Rect(x, y, w, barH), $"WIPER [K]", bus.WipersOn ? btnOnStyle : btnOffStyle)) bus.ToggleWipers();
            x += w + gap;
            if (GUI.Button(new Rect(x, y, w, barH), $"CABIN [I]", bus.CabinLightsOn ? btnOnStyle : btnOffStyle)) bus.ToggleCabinLights();
            x += w + gap;
            if (GUI.Button(new Rect(x, y, w, barH), $"P-BRK [P]", bus.ParkingBrakeOn ? btnWarnStyle : btnOffStyle)) bus.ToggleParkingBrake();
            x += w + gap;
            if (GUI.Button(new Rect(x, y, w, barH), $"RET:{bus.RetarderStage} [N]", bus.RetarderStage > 0 ? btnWarnStyle : btnOffStyle)) bus.CycleRetarder();
            x += w + gap;
            if (GUI.Button(new Rect(x, y, w, barH), $"CRUISE [X]", bus.CruiseControlOn ? btnOnStyle : btnOffStyle)) bus.ToggleCruiseControl();
            x += w + gap;
            if (GUI.Button(new Rect(x, y, w, barH), $"CAM [C]", btnOffStyle)) SetCameraMode(mode + 1);
            x += w + gap;
            if (GUI.Button(new Rect(x, y, w, barH), $"RESET [R]", btnOffStyle)) bus.ResetUpright();
        }
    }
}

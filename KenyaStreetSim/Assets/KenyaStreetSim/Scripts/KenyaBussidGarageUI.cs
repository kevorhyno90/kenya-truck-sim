using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim
{
    /// <summary>
    /// Complete Bus Simulator Indonesia (BUSSID) 3D Interactive Garage & Customization Showroom!
    /// - Open from Title Screen ("3D GARAGE & MODS") OR anytime while playing ([F4] or HUD Garage button).
    /// - Smooth 360-degree interactive drag-orbit turntable around your live 3D bus!
    /// - Browse & switch EVERY bus/vehicle in your fleet with live specs.
    /// - Customize 8 BUSSID/Kenyan Liveries, Animated Roof Strobe Bar, Chrome Front Bullbar,
    ///   Underbody Nganya Neon + 5 Colors, Cabin LED Mood Lighting, Window Tint, and
    ///   BUSSID Telolet Basuri Multi-Tone Air Horns (with live TEST HORN button!).
    /// </summary>
    public class KenyaBussidGarageUI : MonoBehaviour
    {
        public static KenyaBussidGarageUI Instance { get; private set; }

        public bool IsGarageOpen => garageRoot != null && garageRoot.activeSelf;

        private Canvas garageCanvas;
        private GameObject garageRoot;
        private Sprite solidSprite;

        private TextMeshProUGUI vehNameText;
        private TextMeshProUGUI vehSpecText;
        private TextMeshProUGUI liveryLabel;
        private TextMeshProUGUI strobeBtnLabel;
        private TextMeshProUGUI bullbarBtnLabel;
        private TextMeshProUGUI neonBtnLabel;
        private TextMeshProUGUI cabinBtnLabel;
        private TextMeshProUGUI tintBtnLabel;
        private TextMeshProUGUI wheelBtnLabel;
        private TextMeshProUGUI ledBtnLabel;
        private TextMeshProUGUI hornBtnLabel;

        public static System.Action<bool> OnExternalGarageToggled;
        public static System.Action<int> OnExternalFleetCycle;

        private static KenyaStreetVehicle ResolveActiveVehicle()
        {
            if (StreetGameLoop.Instance != null && StreetGameLoop.Instance.ActiveVehicle != null)
                return StreetGameLoop.Instance.ActiveVehicle;
            return RealWorld.KenyaRealWorldDriveController.ActiveVehicleStatic;
        }

        private static bool CanToggleGarageNow()
        {
            if (StreetGameLoop.Instance != null)
                return StreetGameLoop.Instance.State == StreetGameLoop.RunState.Running;
            return RealWorld.KenyaRealWorldDriveController.IsDrivingActive;
        }

        private float orbitYaw = 34f;
        private float orbitPitch = 10f;
        private float orbitDist = 13.5f;
        private bool openedFromTitle;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            BuildGarageUI();
        }

        public void OpenGarage(bool fromTitle = false)
        {
            if (garageRoot == null) BuildGarageUI();
            openedFromTitle = fromTitle;
            garageRoot.SetActive(true);
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            // Hide Title overlay & Driving HUD while browsing the clean 3D Garage Showroom!
            if (StreetGameLoop.Instance?.hud != null)
            {
                if (fromTitle) StreetGameLoop.Instance.hud.SetTitleOverlayVisible(false);
                StreetGameLoop.Instance.hud.SetDrivingHudVisible(false);
            }
            OnExternalGarageToggled?.Invoke(true);

            // Frame the vehicle cleanly at 3/4 showcase angle!
            orbitYaw = 148f;
            orbitPitch = 11f;
            orbitDist = 11.4f;
            RefreshGarageUI();
            KenyaStreetAudio.Instance?.PlayUiClick();
        }

        public void CloseGarage(bool startDriving = false)
        {
            if (garageRoot != null) garageRoot.SetActive(false);
            KenyaStreetAudio.Instance?.PlayUiClick();

            OnExternalGarageToggled?.Invoke(false);

            var loop = StreetGameLoop.Instance;
            if (startDriving && loop != null)
            {
                if (loop.State == StreetGameLoop.RunState.Ready)
                {
                    loop.StartRun();
                }
                else
                {
                    loop.hud?.SetDrivingHudVisible(true);
                    loop.streetCamera?.SnapToTarget();
                }
            }
            else if (openedFromTitle && loop != null && loop.State == StreetGameLoop.RunState.Ready)
            {
                loop.hud?.SetTitleOverlayVisible(true);
            }
            else if (loop != null)
            {
                if (loop.State == StreetGameLoop.RunState.Running)
                {
                    loop.hud?.SetDrivingHudVisible(true);
                }
                loop.streetCamera?.SnapToTarget();
            }
            else
            {
                RealWorld.KenyaRealWorldDriveController.ActiveCameraStatic?.SnapToTarget();
            }
        }

        private void Update()
        {
            if (WasGarageHotkeyPressed() && (CanToggleGarageNow() || IsGarageOpen))
            {
                if (IsGarageOpen) CloseGarage(startDriving: false);
                else OpenGarage(fromTitle: false);
                return;
            }

            if (!IsGarageOpen) return;

            // Gentle showroom turntable rotation + Left/Right mouse drag to spin 360 around your bus!
            bool dragging = false;
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null)
            {
                // Ignore drag over the right-hand UI customization panel
                Vector2 mPos = mouse.position.ReadValue();
                bool overViewport = mPos.x < Screen.width * 0.68f;
                if (overViewport && (mouse.leftButton.isPressed || mouse.rightButton.isPressed))
                {
                    Vector2 d = mouse.delta.ReadValue();
                    orbitYaw += d.x * 0.34f;
                    orbitPitch = Mathf.Clamp(orbitPitch - d.y * 0.20f, -2f, 36f);
                    dragging = true;
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (overViewport && Mathf.Abs(scroll) > 0.01f)
                {
                    orbitDist = Mathf.Clamp(orbitDist - scroll * 0.015f, 7.0f, 20.0f);
                }
            }
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                CloseGarage(startDriving: false);
                return;
            }
#else
            if (Input.mousePosition.x < Screen.width * 0.68f && (Input.GetMouseButton(0) || Input.GetMouseButton(1)))
            {
                orbitYaw += Input.GetAxis("Mouse X") * 3.5f;
                orbitPitch = Mathf.Clamp(orbitPitch - Input.GetAxis("Mouse Y") * 2.0f, -2f, 36f);
                dragging = true;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CloseGarage(startDriving: false);
                return;
            }
#endif
            if (!dragging)
            {
                orbitYaw += Time.unscaledDeltaTime * 9.5f;
            }
        }

        private void LateUpdate()
        {
            if (!IsGarageOpen) return;
            var veh = ResolveActiveVehicle();
            var cam = Camera.main;
            if (veh == null || cam == null) return;

            float baseDist = veh.isCoach ? orbitDist : Mathf.Clamp(orbitDist * 0.72f, 5.8f, 14f);
            float lookH = veh.isCoach ? 1.85f : 1.35f;
            Quaternion rot = Quaternion.Euler(orbitPitch, veh.transform.eulerAngles.y + orbitYaw, 0f);
            Vector3 pivot = veh.transform.position + Vector3.up * lookH;
            // Shift framing slightly left so the bus sits proudly beside the right-side Garage Panel!
            Vector3 camRight = rot * Vector3.right;
            Vector3 targetPos = pivot - (rot * Vector3.forward) * baseDist + camRight * (veh.isCoach ? 1.8f : 1.2f);
            float groundH = RealWorld.KenyaRealWorldDriveController.ExternalGroundHeight != null
                ? Mathf.Max(RealWorld.KenyaRealWorldDriveController.ExternalGroundHeight(targetPos), veh.transform.position.y - 0.5f)
                : KenyaNetworkData.GetElevationAt(targetPos.x, targetPos.z);
            targetPos.y = Mathf.Max(groundH + 1.0f, targetPos.y);

            cam.transform.position = Vector3.Lerp(cam.transform.position, targetPos, Time.unscaledDeltaTime * 10f);
            cam.transform.LookAt(pivot + camRight * (veh.isCoach ? 1.4f : 0.9f));
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 48f, Time.unscaledDeltaTime * 8f);
        }

        private KenyaBussidBusCustomizer GetOrAddCustomizer(KenyaStreetVehicle veh)
        {
            if (veh == null) return null;
            var c = veh.GetComponent<KenyaBussidBusCustomizer>();
            if (c == null) c = veh.gameObject.AddComponent<KenyaBussidBusCustomizer>();
            return c;
        }

        private void RefreshGarageUI()
        {
            var veh = ResolveActiveVehicle();
            if (veh == null) return;

            var cust = GetOrAddCustomizer(veh);
            var cabin = veh.GetComponent<KenyaBusPassengerCabin>();

            if (vehNameText != null) vehNameText.text = veh.displayName.ToUpperInvariant();
            if (vehSpecText != null)
            {
                string role = veh.jobRole == KenyaStreetVehicle.VehicleJobRole.BusPassenger
                    ? (veh.isCoach ? "44-SEAT INTER-CITY COACH" : "14-SEAT PSV MATATU")
                    : (veh.jobRole == KenyaStreetVehicle.VehicleJobRole.PolicePatrol ? "4x4 KENYA POLICE ESCORT" : "HEAVY PARCEL LORRY");
                vehSpecText.text = $"{role}  •  TOP {veh.maxSpeedKmh:0} KM/H  •  PLATE {veh.plateNumber}";
            }

            if (cust != null)
            {
                var liv = KenyaBussidBusCustomizer.Liveries[Mathf.Clamp(cust.LiveryIndex, 0, KenyaBussidBusCustomizer.Liveries.Length - 1)];
                if (liveryLabel != null) liveryLabel.text = $"LIVERY ({cust.LiveryIndex + 1}/{KenyaBussidBusCustomizer.Liveries.Length}): {liv.name}";
                if (strobeBtnLabel != null) strobeBtnLabel.text = cust.StrobeActive ? "ROOF STROBE BAR: ON (FLASHING)" : (cust.HasStrobeBar ? "ROOF STROBE BAR: INSTALLED (OFF)" : "ROOF STROBE BAR: NONE");
                if (bullbarBtnLabel != null) bullbarBtnLabel.text = cust.HasBullbar ? "CHROME BULLBAR + RALLY FOGS: ON" : "CHROME BULLBAR + RALLY FOGS: OFF";
                if (neonBtnLabel != null)
                {
                    string ncol = KenyaBussidBusCustomizer.NeonColors[Mathf.Clamp(cust.NeonColorIndex, 0, KenyaBussidBusCustomizer.NeonColors.Length - 1)].name;
                    neonBtnLabel.text = cust.HasUnderbodyNeon ? $"NGANYA NEON: ON ({ncol})" : "NGANYA UNDERBODY NEON: OFF";
                }
                if (wheelBtnLabel != null)
                {
                    string wf = KenyaBussidBusCustomizer.WheelFinishes[Mathf.Clamp(cust.WheelFinishIndex, 0, KenyaBussidBusCustomizer.WheelFinishes.Length - 1)].name;
                    wheelBtnLabel.text = $"WHEEL RIM FINISH: {wf}";
                }
                if (ledBtnLabel != null)
                {
                    string lp = KenyaBussidBusCustomizer.LedRoutePresets[Mathf.Clamp(cust.LedPresetIndex, 0, KenyaBussidBusCustomizer.LedRoutePresets.Length - 1)];
                    ledBtnLabel.text = $"FRONT LED SIGN: {lp}";
                }
            }

            if (cabinBtnLabel != null)
            {
                int cm = cabin != null ? cabin.CabinLightMode : 0;
                string cl = cm switch { 1 => "WARM VIP", 2 => "COOL OCEAN", 3 => "NGANYA PARTY", _ => "AUTO NIGHT" };
                cabinBtnLabel.text = $"INTERIOR CABIN LED [I]: {cl}";
            }
            if (tintBtnLabel != null)
            {
                int tl = cabin != null ? cabin.WindowTintLevel : 0;
                string ts = tl switch { 1 => "EXECUTIVE SMOKE", 2 => "VIP DARK", _ => "CRYSTAL CLEAR" };
                tintBtnLabel.text = $"PANORAMIC WINDOW TINT: {ts}";
            }
            if (hornBtnLabel != null && KenyaStreetAudio.Instance != null)
            {
                hornBtnLabel.text = $"HORN / TELOLET [H]: {KenyaStreetAudio.Instance.ActiveHornLabel}";
            }
        }

        private void BuildGarageUI()
        {
            if (garageRoot != null) return;

            var tex = new Texture2D(2, 2);
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            solidSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));

            var cGo = new GameObject("KenyaBussidGarageCanvas");
            cGo.transform.SetParent(transform, false);
            garageCanvas = cGo.AddComponent<Canvas>();
            garageCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            garageCanvas.sortingOrder = 140;
            var sc = cGo.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920f, 1080f);
            sc.matchWidthOrHeight = 0.5f;
            cGo.AddComponent<GraphicRaycaster>();

            garageRoot = new GameObject("GarageShowroomRoot", typeof(RectTransform));
            garageRoot.transform.SetParent(cGo.transform, false);
            var rootRt = garageRoot.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero; rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero; rootRt.offsetMax = Vector2.zero;

            // Top-Left Showroom Watermark Pill (leaves 65% of screen completely open for 360° 3D Bus Showcase!)
            var topBadge = MakePanel("ShowroomBadge", rootRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(610f, 92f), Palette.Hex("#121924"), Palette.UiAccentAmber, 2f);
            var bTitle = MakeTmp(topBadge, "Title", "KENYA BUSSID 3D GARAGE & MOD STUDIO", 24f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Left);
            SetAnchored(bTitle.rectTransform, 18f, -10f, 574f, 34f, new Vector2(0f, 1f));
            var bHint = MakeTmp(topBadge, "Hint", "DRAG MOUSE TO SPIN 360°  •  SCROLL TO ZOOM  •  CUSTOMIZE YOUR FLEET", 14f, FontStyles.Normal, Palette.UiTextPrimary, TextAlignmentOptions.Left);
            SetAnchored(bHint.rectTransform, 18f, -52f, 574f, 24f, new Vector2(0f, 1f));

            // Right-Side Sleek BUSSID Customizer Panel (width 540px, tall clean 1010px)
            var panel = MakePanel("GaragePanel", rootRt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(540f, 1020f), Palette.Hex("#121924"), Palette.Hex("#14E8FF"), 2.5f);

            float y = -14f;
            var sec1 = MakeTmp(panel, "SecFleet", "1. SELECT FLEET VEHICLE", 14.5f, FontStyles.Bold, Palette.Hex("#14E8FF"), TextAlignmentOptions.Left);
            SetAnchored(sec1.rectTransform, 22f, y, 496f, 22f, new Vector2(0f, 1f));
            y -= 24f;

            vehNameText = MakeTmp(panel, "VehName", "SAVANNA EXPRESS COACH", 21f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Center);
            SetAnchored(vehNameText.rectTransform, 22f, y, 496f, 28f, new Vector2(0f, 1f));
            y -= 28f;

            vehSpecText = MakeTmp(panel, "VehSpec", "44-SEAT INTER-CITY COACH • 112 KM/H", 13f, FontStyles.Normal, Palette.UiTextMuted, TextAlignmentOptions.Center);
            SetAnchored(vehSpecText.rectTransform, 22f, y, 496f, 20f, new Vector2(0f, 1f));
            y -= 24f;

            MakeBtn(panel, "PrevBus", "◄ PREV BUS", 22f, y, 240f, 38f, Palette.UiButtonNormal, () =>
            {
                var lp = StreetGameLoop.Instance;
                if (lp != null && lp.fleet != null && lp.fleet.Length > 0)
                {
                    int next = (lp.ActiveVehicleIndex - 1 + lp.fleet.Length) % lp.fleet.Length;
                    lp.SelectVehicleIndex(next);
                }
                else
                {
                    OnExternalFleetCycle?.Invoke(-1);
                }
                RefreshGarageUI();
            });
            MakeBtn(panel, "NextBus", "NEXT BUS ►", 278f, y, 240f, 38f, Palette.UiButtonNormal, () =>
            {
                var lp = StreetGameLoop.Instance;
                if (lp != null && lp.fleet != null && lp.fleet.Length > 0)
                {
                    int next = (lp.ActiveVehicleIndex + 1) % lp.fleet.Length;
                    lp.SelectVehicleIndex(next);
                }
                else
                {
                    OnExternalFleetCycle?.Invoke(+1);
                }
                RefreshGarageUI();
            });
            y -= 48f;

            // Section 2: BUSSID Livery Studio
            var sec2 = MakeTmp(panel, "SecLivery", "2. BUSSID & KENYA SACCO LIVERY PAINT", 14.5f, FontStyles.Bold, Palette.Hex("#14E8FF"), TextAlignmentOptions.Left);
            SetAnchored(sec2.rectTransform, 22f, y, 496f, 22f, new Vector2(0f, 1f));
            y -= 24f;

            liveryLabel = MakeTmp(panel, "LivLbl", "LIVERY (1/8): SAVANNA ROYAL BURGUNDY", 15f, FontStyles.Bold, Palette.UiTextPrimary, TextAlignmentOptions.Center);
            SetAnchored(liveryLabel.rectTransform, 22f, y, 496f, 24f, new Vector2(0f, 1f));
            y -= 26f;

            MakeBtn(panel, "PrevLiv", "◄ PREV LIVERY", 22f, y, 240f, 38f, Palette.Hex("#203048"), () =>
            {
                var c = GetOrAddCustomizer(ResolveActiveVehicle());
                if (c != null) { c.SetLivery(c.LiveryIndex - 1); RefreshGarageUI(); KenyaStreetAudio.Instance?.PlayUiClick(); }
            });
            MakeBtn(panel, "NextLiv", "NEXT LIVERY ►", 278f, y, 240f, 38f, Palette.Hex("#203048"), () =>
            {
                var c = GetOrAddCustomizer(ResolveActiveVehicle());
                if (c != null) { c.SetLivery(c.LiveryIndex + 1); RefreshGarageUI(); KenyaStreetAudio.Instance?.PlayUiClick(); }
            });
            y -= 48f;

            // Section 3: Real 3D BUSSID Hardware Accessories, Wheels, LED Sign & Lights
            var sec3 = MakeTmp(panel, "SecMods", "3. 3D ACCESSORIES, WHEELS, LED & LIGHTING", 14.5f, FontStyles.Bold, Palette.Hex("#14E8FF"), TextAlignmentOptions.Left);
            SetAnchored(sec3.rectTransform, 22f, y, 496f, 22f, new Vector2(0f, 1f));
            y -= 26f;

            strobeBtnLabel = MakeBtn(panel, "StrobeBtn", "ROOF STROBE BAR: ON", 22f, y, 496f, 40f, Palette.Hex("#23344A"), () =>
            {
                var c = GetOrAddCustomizer(ResolveActiveVehicle());
                if (c != null) { c.ToggleStrobeActive(showToast: false); RefreshGarageUI(); }
            });
            y -= 46f;

            bullbarBtnLabel = MakeBtn(panel, "BullbarBtn", "CHROME BULLBAR + RALLY FOGS: OFF", 22f, y, 496f, 40f, Palette.Hex("#23344A"), () =>
            {
                var c = GetOrAddCustomizer(ResolveActiveVehicle());
                if (c != null) { c.SetBullbar(!c.HasBullbar); RefreshGarageUI(); KenyaStreetAudio.Instance?.PlayUiClick(); }
            });
            y -= 46f;

            neonBtnLabel = MakeBtn(panel, "NeonBtn", "NGANYA UNDERBODY NEON: OFF", 22f, y, 368f, 40f, Palette.Hex("#23344A"), () =>
            {
                var c = GetOrAddCustomizer(ResolveActiveVehicle());
                if (c != null) { c.SetUnderbodyNeon(!c.HasUnderbodyNeon); RefreshGarageUI(); KenyaStreetAudio.Instance?.PlayUiClick(); }
            });
            MakeBtn(panel, "NeonColBtn", "COLOR", 398f, y, 120f, 40f, Palette.Hex("#364860"), () =>
            {
                var c = GetOrAddCustomizer(ResolveActiveVehicle());
                if (c != null) { c.CycleNeonColor(); RefreshGarageUI(); KenyaStreetAudio.Instance?.PlayUiClick(); }
            });
            y -= 46f;

            wheelBtnLabel = MakeBtn(panel, "WheelFinishBtn", "WHEEL RIM FINISH: FACTORY ALLOY", 22f, y, 496f, 40f, Palette.Hex("#23344A"), () =>
            {
                var c = GetOrAddCustomizer(ResolveActiveVehicle());
                if (c != null) { c.SetWheelFinish(c.WheelFinishIndex + 1); RefreshGarageUI(); KenyaStreetAudio.Instance?.PlayUiClick(); }
            });
            y -= 46f;

            ledBtnLabel = MakeBtn(panel, "LedSignBtn", "FRONT LED SIGN: AUTO GPS ROUTE", 22f, y, 496f, 40f, Palette.Hex("#23344A"), () =>
            {
                var c = GetOrAddCustomizer(ResolveActiveVehicle());
                if (c != null) { c.SetLedPreset(c.LedPresetIndex + 1); RefreshGarageUI(); KenyaStreetAudio.Instance?.PlayUiClick(); }
            });
            y -= 46f;

            cabinBtnLabel = MakeBtn(panel, "CabinBtn", "INTERIOR CABIN LED [I]: AUTO NIGHT", 22f, y, 496f, 40f, Palette.Hex("#23344A"), () =>
            {
                var cab = ResolveActiveVehicle()?.GetComponent<KenyaBusPassengerCabin>();
                if (cab != null) { cab.CycleCabinLightMode(showToast: false); RefreshGarageUI(); }
            });
            y -= 46f;

            tintBtnLabel = MakeBtn(panel, "TintBtn", "PANORAMIC WINDOW TINT: CRYSTAL CLEAR", 22f, y, 496f, 40f, Palette.Hex("#23344A"), () =>
            {
                var cab = ResolveActiveVehicle()?.GetComponent<KenyaBusPassengerCabin>();
                if (cab != null) { cab.SetWindowTintLevel((cab.WindowTintLevel + 1) % 3); RefreshGarageUI(); KenyaStreetAudio.Instance?.PlayUiClick(); }
            });
            y -= 50f;

            // Section 4: BUSSID Telolet Basuri Multi-Tone Air Horns!
            var sec4 = MakeTmp(panel, "SecHorn", "4. TELOLET BASURI & AIR HORN SOUND", 14.5f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Left);
            SetAnchored(sec4.rectTransform, 22f, y, 496f, 22f, new Vector2(0f, 1f));
            y -= 26f;

            hornBtnLabel = MakeBtn(panel, "HornCycleBtn", "HORN / TELOLET [H]: COACH AIR HORN", 22f, y, 368f, 42f, Palette.Hex("#3B2D14"), () =>
            {
                KenyaStreetAudio.Instance?.CycleHornProfile();
                RefreshGarageUI();
            });
            MakeBtn(panel, "TestHornBtn", "TEST!", 398f, y, 120f, 42f, Palette.UiAccentAmber, () =>
            {
                KenyaStreetAudio.Instance?.PlaySelectedHornOnce();
            }, Palette.Hex("#121924"));
            y -= 52f;

            // Time-of-Day Showroom Preview (admire Neon, Strobes & Cabin LEDs at Sunset/Night!)
            MakeBtn(panel, "PreviewTodBtn", "PREVIEW TIME: DAY / SUNSET / NIGHT", 22f, y, 496f, 38f, Palette.Hex("#1E293B"), () =>
            {
                KenyaTimeOfDay.Instance?.CyclePreset();
            });
            y -= 48f;

            // Bottom Action Buttons: DRIVE THIS BUS + BACK
            MakeBtn(panel, "DriveNowBtn", "HIT THE ROAD WITH THIS BUS ►", 22f, y, 496f, 48f, Palette.UiAccentGreen, () =>
            {
                CloseGarage(startDriving: true);
            }, Palette.Hex("#0B1610"));
            y -= 56f;

            MakeBtn(panel, "BackBtn", "CLOSE GARAGE [G / ESC]", 22f, y, 496f, 38f, Palette.UiAccentRed, () =>
            {
                CloseGarage(startDriving: false);
            });

            garageRoot.SetActive(false);
        }

        private RectTransform MakePanel(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color fill, Color border, float borderPx)
        {
            var outer = new GameObject(name, typeof(RectTransform), typeof(Image));
            outer.transform.SetParent(parent, false);
            var ort = outer.GetComponent<RectTransform>();
            ort.anchorMin = anchorMin; ort.anchorMax = anchorMax;
            ort.pivot = new Vector2(anchorMax.x > 0.5f ? 1f : 0f, anchorMax.y > 0.5f ? 1f : 0.5f);
            ort.anchoredPosition = pos;
            ort.sizeDelta = size;
            var oImg = outer.GetComponent<Image>();
            oImg.sprite = solidSprite;
            oImg.color = border;

            var inner = new GameObject("Inner", typeof(RectTransform), typeof(Image));
            inner.transform.SetParent(outer.transform, false);
            var irt = inner.GetComponent<RectTransform>();
            irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(borderPx, borderPx);
            irt.offsetMax = new Vector2(-borderPx, -borderPx);
            var iImg = inner.GetComponent<Image>();
            iImg.sprite = solidSprite;
            iImg.color = fill;
            return irt;
        }

        private TextMeshProUGUI MakeTmp(RectTransform parent, string name, string text, float size, FontStyles style, Color col, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = col;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.raycastTarget = false;
            return tmp;
        }

        private TextMeshProUGUI MakeBtn(RectTransform parent, string name, string label, float x, float y, float w, float h, Color bg, System.Action onClick, Color? textCol = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            SetAnchored(rt, x, y, w, h, new Vector2(0f, 1f));
            var img = go.GetComponent<Image>();
            img.sprite = solidSprite;
            img.color = bg;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var tmp = MakeTmp(rt, "Label", label, 15.5f, FontStyles.Bold, textCol ?? Palette.UiTextPrimary, TextAlignmentOptions.Center);
            tmp.rectTransform.anchorMin = Vector2.zero;
            tmp.rectTransform.anchorMax = Vector2.one;
            tmp.rectTransform.offsetMin = new Vector2(8f, 2f);
            tmp.rectTransform.offsetMax = new Vector2(-8f, -2f);
            return tmp;
        }

        private static void SetAnchored(RectTransform rt, float x, float y, float w, float h, Vector2 anchor)
        {
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = anchor;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static bool WasGarageHotkeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && (kb.gKey.wasPressedThisFrame || kb.f4Key.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.G) || Input.GetKeyDown(KeyCode.F4);
#endif
        }
    }
}

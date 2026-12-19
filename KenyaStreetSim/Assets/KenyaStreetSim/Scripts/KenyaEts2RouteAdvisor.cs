using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim
{
    /// <summary>
    /// ETS2-Class Route Advisor & Driver Simulation Manager:
    ///  - Live Journey Ahead tracker (Next Stop km + ETA, Total Remaining Journey km + ETA, visual progress bar,
    ///    and Upcoming Towns itinerary so you ALWAYS know how much journey is in front of you!).
    ///  - Visible Onboard Seated Passenger count (e.g. 32 / 44 SEATS) synced with KenyaBusPassengerCabin.
    ///  - Cruise Control [X], Exhaust Retarder [N], Driver Rest/Fatigue % ([F] Sleep at Petrol Stations/Terminals),
    ///    Passenger Comfort %, Diesel Range (km), and NTSA 80 KPH Speed-Governor Monitor!
    /// </summary>
    public class KenyaEts2RouteAdvisor : MonoBehaviour
    {
        public static KenyaEts2RouteAdvisor Instance { get; private set; }

        public float DriverRest01 { get; private set; } = 1.0f;
        public float PassengerComfort01 { get; private set; } = 0.96f;
        public bool IsAdvisorVisible { get; private set; } = true;

        private Canvas advisorCanvas;
        private GameObject advisorCard;
        private TextMeshProUGUI lineRouteHeader;
        private TextMeshProUGUI lineJourneyAhead;
        private TextMeshProUGUI lineUpcomingStops;
        private TextMeshProUGUI linePaxCruise;
        private TextMeshProUGUI lineComfortRest;
        private TextMeshProUGUI lineFuelRange;
        private TextMeshProUGUI linePrompt;
        private Image journeyBarFill;
        private Image restBarFill;
        private Image comfortBarFill;

        private float overspeedTimer;
        private float lastWarningTime = -10f;
        private float lastRestHintTime = -20f;
        private float prevSpeedKmh;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            BuildAdvisorUI();
            if (StreetGameLoop.Instance != null)
            {
                StreetGameLoop.Instance.OnStageBoarded += HandleStageBoarded;
                StreetGameLoop.Instance.OnSafetyPenalty += HandlePenalty;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (StreetGameLoop.Instance != null)
            {
                StreetGameLoop.Instance.OnStageBoarded -= HandleStageBoarded;
                StreetGameLoop.Instance.OnSafetyPenalty -= HandlePenalty;
            }
        }

        public void RestoreFullRestAndComfort()
        {
            DriverRest01 = 1.0f;
            PassengerComfort01 = 1.0f;
        }

        private void Update()
        {
            var loop = StreetGameLoop.Instance;
            bool garageOpen = KenyaBussidGarageUI.Instance != null && KenyaBussidGarageUI.Instance.IsGarageOpen;
            bool cinemaHidden = loop != null && loop.hud != null && loop.hud.CurrentHudMode == KenyaStreetHUD.HudLayoutMode.PureCinema;
            bool playing = loop != null && loop.State == StreetGameLoop.RunState.Running && loop.ActiveVehicle != null && !garageOpen;
            if (advisorCard != null)
            {
                advisorCard.SetActive(playing && IsAdvisorVisible && !cinemaHidden);
            }
            if (!playing) return;

            if (WasF3Pressed())
            {
                IsAdvisorVisible = !IsAdvisorVisible;
                KenyaStreetAudio.Instance?.PlayUiClick();
                loop.hud?.ShowToast(IsAdvisorVisible ? "ETS2 ROUTE ADVISOR: ON [F3]" : "ETS2 ROUTE ADVISOR: HIDDEN [F3]");
            }

            var veh = loop.ActiveVehicle;
            float dt = Time.deltaTime;

            // 1. Realistic Driver Rest drain while driving long Kenyan inter-county hauls
            if (veh.SpeedKmh > 6f)
            {
                DriverRest01 = Mathf.Clamp01(DriverRest01 - dt * 0.0014f);
            }

            // 2. NTSA 80 KPH PSV Speed-Governor Monitor & Harsh Braking Comfort Check
            float speedLimit = veh.isCoach ? 85f : 92f;
            if (veh.SpeedKmh > speedLimit)
            {
                overspeedTimer += dt;
                PassengerComfort01 = Mathf.Clamp01(PassengerComfort01 - dt * 0.025f);
                if (overspeedTimer > 2.8f && Time.time - lastWarningTime > 9f)
                {
                    lastWarningTime = Time.time;
                    KenyaStreetAudio.Instance?.PlayUiClick();
                    loop.hud?.ShowToast("NTSA 80 KM/H GOVERNOR ALERT! PASSENGERS: 'DEREVA POLE POLE!'");
                }
            }
            else
            {
                overspeedTimer = 0f;
                if (veh.SpeedKmh > 12f)
                {
                    PassengerComfort01 = Mathf.Clamp01(PassengerComfort01 + dt * 0.008f);
                }
            }

            float decel = (prevSpeedKmh - veh.SpeedKmh) / Mathf.Max(0.01f, dt);
            if (decel > 52f && veh.SpeedKmh > 5f)
            {
                PassengerComfort01 = Mathf.Clamp01(PassengerComfort01 - 0.03f);
            }
            prevSpeedKmh = veh.SpeedKmh;

            // 3. Petrol Station / Terminal Driver Rest check ([R] key — zero conflict with [F] Pass Flash!)
            bool canSleepHere = IsNearRestPoint(veh.transform.position) && veh.SpeedKmh < 8f;
            if (DriverRest01 < 0.28f && Time.time - lastRestHintTime > 25f)
            {
                lastRestHintTime = Time.time;
                loop.hud?.ShowToast("DRIVER FATIGUE LOW! PULL INTO ANY PETROL STATION OR TERMINAL & PRESS [R] TO REST");
            }
            if (canSleepHere && WasSleepKeyPressed())
            {
                PerformDriverRest(loop);
            }

            // 4. Refresh ETS2 Route Advisor UI (Journey Ahead + Passengers + Air Brake + Turbo + Systems!)
            if (IsAdvisorVisible && !cinemaHidden && advisorCard != null)
            {
                var gps = KenyaGpsRouteGuide.Instance;
                int pct = gps != null ? Mathf.RoundToInt(gps.JourneyProgress01 * 100f) : 0;
                int stopDone = loop.CompletedStageCount;
                int stopTotal = loop.RouteTotalStops;

                if (lineRouteHeader != null)
                {
                    string dest = gps != null ? gps.FinalDestinationName : "KENYA";
                    lineRouteHeader.text = $"TO {dest}  •  STOP {Mathf.Min(stopDone + 1, stopTotal)}/{stopTotal}  ({pct}%)";
                }
                if (journeyBarFill != null && gps != null)
                {
                    journeyBarFill.fillAmount = Mathf.Clamp01(gps.JourneyProgress01);
                }
                if (lineJourneyAhead != null && gps != null)
                {
                    string nextD = KenyaGpsRouteGuide.FormatDistance(gps.DistanceToNextStop);
                    string nextEta = KenyaGpsRouteGuide.FormatEta(gps.NextStopEtaSeconds);
                    string remD = KenyaGpsRouteGuide.FormatDistance(gps.TotalRemainingJourneyMeters);
                    string remEta = KenyaGpsRouteGuide.FormatEta(gps.TotalJourneyEtaSeconds);
                    lineJourneyAhead.text = $"NEXT {nextD} ({nextEta})  •  LEFT {remD} ({remEta})";
                }
                if (lineUpcomingStops != null && gps != null)
                {
                    lineUpcomingStops.text = $"AHEAD: {gps.UpcomingStopsSummary}";
                }

                string ccStr = veh.CruiseControlOn ? $"CC {veh.CruiseTargetKmh:0}" : "CC OFF [X]";
                string retStr = veh.RetarderStage == 0 ? "RET OFF [J]" : $"RET {veh.RetarderStage}/3";
                var cabin = veh.GetComponent<KenyaBusPassengerCabin>();
                string loadStr = cabin != null && cabin.MaxSeatCapacity > 0
                    ? $"PAX {cabin.CurrentOnboardCount}/{cabin.MaxSeatCapacity}"
                    : (loop.ActiveJobRole == KenyaStreetVehicle.VehicleJobRole.CargoParcel ? $"PARCELS {loop.PassengersBoarded}" : "PATROL");

                linePaxCruise.text = $"{loadStr}  |  {ccStr}  |  {retStr}";
                linePaxCruise.color = (veh.CruiseControlOn || veh.RetarderStage > 0) ? Palette.UiAccentGreen : Palette.UiTextPrimary;

                lineComfortRest.text = $"COMFORT {Mathf.RoundToInt(PassengerComfort01 * 100f)}%   •   REST {Mathf.RoundToInt(DriverRest01 * 100f)}%";
                if (comfortBarFill != null) comfortBarFill.fillAmount = PassengerComfort01;
                if (restBarFill != null) restBarFill.fillAmount = DriverRest01;

                string airTag = veh.LowAirWarningActive ? $"AIR {veh.AirPressureBar:0.0}B LOW!" : $"AIR {veh.AirPressureBar:0.0}B";
                string speedWarn = veh.SpeedKmh > speedLimit ? " • OVERSPEED!" : $" • TURBO {veh.TurboBoostBar:0.0}B";
                lineFuelRange.text = $"FUEL {veh.FuelPercent:0}%  •  {airTag}{speedWarn}";
                lineFuelRange.color = (veh.LowAirWarningActive || veh.SpeedKmh > speedLimit) ? Palette.UiAccentRed : Palette.UiAccentAmber;

                linePrompt.text = canSleepHere
                    ? "PARKED AT REST ZONE — PRESS [R] TO REST (+100%)"
                    : "[F1] HUD • [F2] MIRRORS • [F3] ADVISOR • [TAB] MAP";
                linePrompt.color = canSleepHere ? Palette.UiAccentGreen : Palette.UiTextMuted;
            }
        }

        private void PerformDriverRest(StreetGameLoop loop)
        {
            DriverRest01 = 1.0f;
            PassengerComfort01 = Mathf.Clamp01(PassengerComfort01 + 0.15f);
            KenyaTimeOfDay.Instance?.CyclePreset();
            KenyaStreetAudio.Instance?.PlayPickupBlip();
            loop.hud?.ShowMilestoneBanner("DRIVER RESTED — 6 HOURS", "Energy restored to 100%! Fresh Kenyan shift ready on the highway.");
        }

        private void HandleStageBoarded(BusStageZone stage)
        {
            if (PassengerComfort01 >= 0.88f && KenyaBusCareerManager.Instance != null)
            {
                KenyaBusCareerManager.Instance.AwardVipComfortTip(900);
            }
        }

        private void HandlePenalty(int penalty, string reason)
        {
            PassengerComfort01 = Mathf.Clamp01(PassengerComfort01 - 0.18f);
        }

        private static bool IsNearRestPoint(Vector3 pos)
        {
            Vector2 p = new Vector2(pos.x, pos.z);
            for (int i = 0; i < KenyaNetworkData.Hubs.Length; i++)
            {
                if (Vector2.Distance(p, KenyaNetworkData.Hubs[i].xz) < 75f) return true;
            }
            return false;
        }

        private void BuildAdvisorUI()
        {
            if (advisorCard != null) return;
            var cGo = new GameObject("KenyaEts2RouteAdvisorCanvas");
            cGo.transform.SetParent(transform, false);
            advisorCanvas = cGo.AddComponent<Canvas>();
            advisorCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            advisorCanvas.sortingOrder = 105;
            var sc = cGo.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920f, 1080f);
            sc.matchWidthOrHeight = 0.5f;

            var tex = new Texture2D(2, 2);
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));

            // Sleek dark obsidian ETS2 Route Advisor docked directly above Speedometer card (zero border bleed!)
            var border = new GameObject("Ets2AdvisorBorder", typeof(RectTransform), typeof(Image));
            border.transform.SetParent(cGo.transform, false);
            var brt = border.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(1f, 0f);
            brt.anchorMax = new Vector2(1f, 0f);
            brt.pivot = new Vector2(1f, 0f);
            brt.anchoredPosition = new Vector2(-24f, 180f);
            brt.sizeDelta = new Vector2(368f, 198f);
            var bImg = border.GetComponent<Image>();
            bImg.sprite = sp;
            bImg.color = new Color(0.050f, 0.072f, 0.115f, 0.88f); // True deep smoked obsidian glass!

            Color hairline = new Color(0.95f, 0.68f, 0.16f, 0.55f);
            MakeEdge(brt, sp, "E_T", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1.5f), Vector2.zero, hairline);
            MakeEdge(brt, sp, "E_B", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1.5f), hairline);
            MakeEdge(brt, sp, "E_L", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 1.5f), new Vector2(1.5f, -1.5f), hairline);
            MakeEdge(brt, sp, "E_R", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-1.5f, 1.5f), new Vector2(0f, -1.5f), hairline);

            var irt = brt;

            lineRouteHeader   = MakeLine(irt, "RouteHeader",   "TO MOMBASA  •  STOP 1/9  (0%)",                 14.0f, FontStyles.Bold,   Palette.UiAccentAmber, -8f);
            journeyBarFill    = MakeBar(irt, sp, "JourneyBar", 12f, -30f, 340f, 6f, Palette.UiAccentAmber);
            lineJourneyAhead  = MakeLine(irt, "JourneyAhead",  "NEXT 420 m (0:26)  •  LEFT 3.25 km (3:18)",    13.5f, FontStyles.Bold,   Palette.UiTextPrimary,  -42f);
            lineUpcomingStops = MakeLine(irt, "UpcomingStops", "AHEAD: MLOLONGO → EMALI → VOI",                11.5f, FontStyles.Normal, new Color(0.70f, 0.78f, 0.88f), -64f);
            linePaxCruise     = MakeLine(irt, "PaxCruise",     "PAX 22/44  |  CC OFF [X]  |  RET OFF [J]",     13.0f, FontStyles.Bold,   Palette.UiTextPrimary,  -88f);
            lineComfortRest   = MakeLine(irt, "ComfortRest",   "COMFORT 96%   •   REST 100%",                  12.0f, FontStyles.Bold,   Palette.UiAccentGreen,  -112f);
            comfortBarFill    = MakeBar(irt, sp, "ComfortBar", 12f, -132f, 162f, 5f, Palette.UiAccentGreen);
            restBarFill       = MakeBar(irt, sp, "RestBar",   190f, -132f, 162f, 5f, new Color(0.28f, 0.72f, 0.94f));
            lineFuelRange     = MakeLine(irt, "FuelRange",     "FUEL 88%  •  AIR 8.6B  •  TURBO 0.0B",         12.5f, FontStyles.Bold,   Palette.UiAccentAmber,  -144f);
            linePrompt        = MakeLine(irt, "Prompt",        "[F1] HUD • [F2] MIRRORS • [F3] ADVISOR • [TAB] MAP", 10.5f, FontStyles.Normal, Palette.UiTextMuted, -168f);

            advisorCard = border;
            advisorCard.SetActive(false);
        }

        private static void MakeEdge(RectTransform parent, Sprite sp, string nm, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color col)
        {
            var go = new GameObject(nm, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.offsetMin = oMin; rt.offsetMax = oMax;
            var img = go.GetComponent<Image>();
            img.sprite = sp; img.color = col; img.raycastTarget = false;
        }

        private static TextMeshProUGUI MakeLine(RectTransform parent, string name, string text, float size, FontStyles style, Color col, float yOff)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(10f, yOff - 22f);
            rt.offsetMax = new Vector2(-10f, yOff);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = col;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Truncate;
            return tmp;
        }

        private static Image MakeBar(RectTransform parent, Sprite sp, string name, float x, float y, float w, float h, Color fillCol)
        {
            var bg = new GameObject(name + "_Bg", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(parent, false);
            var rt = bg.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            var bgImg = bg.GetComponent<Image>();
            bgImg.sprite = sp;
            bgImg.color = new Color(0.22f, 0.27f, 0.36f, 1f);

            var fg = new GameObject(name + "_Fill", typeof(RectTransform), typeof(Image));
            fg.transform.SetParent(bg.transform, false);
            var frt = fg.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            var img = fg.GetComponent<Image>();
            img.sprite = sp;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillAmount = 1f;
            img.color = fillCol;
            return img;
        }

        private static bool WasF3Pressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F3);
#endif
        }

        private static bool WasSleepKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.R);
#endif
        }
    }
}

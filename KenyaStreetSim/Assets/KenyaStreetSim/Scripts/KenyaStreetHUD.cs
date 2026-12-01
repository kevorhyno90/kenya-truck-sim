using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace KenyaStreetSim
{
    /// <summary>
    /// Full palette-styled uGUI Canvas Shell & Gameplay HUD (zero OnGUI, zero default Unity gray skin).
    /// Owns Title Screen, Gameplay HUD, Boarding Bar, Animated KES/Stage/Safety counters,
    /// Milestone Banner + Floating Pickup Text + Accent Flash, Pause + Settings Sliders, End Screen, and 0.3s Fades.
    /// </summary>
    public class KenyaStreetHUD : MonoBehaviour
    {
        public enum HudLayoutMode
        {
            Ets2Clean = 0,
            FullBussidControls = 1,
            PureCinema = 2
        }

        public enum VirtualMirrorMode
        {
            Off = 0,
            BothMirrors = 1,
            LeftCurbOnly = 2
        }

        public HudLayoutMode CurrentHudMode { get; private set; } = HudLayoutMode.Ets2Clean;
        public VirtualMirrorMode CurrentVirtualMirrorMode { get; private set; } = VirtualMirrorMode.Off;

        private Canvas rootCanvas;
        private Sprite solidSprite;
        private CanvasGroup gameplayCanvasGroup;

        // Screens
        private GameObject titleScreen;
        private GameObject gameplayHud;
        private GameObject pauseScreen;
        private GameObject endScreen;

        // Modular HUD Layout Groups (ETS2 Clean vs Full BUSSID Deck vs Pure Cinema!)
        private GameObject compactTopPill;
        private TextMeshProUGUI compactTopText;
        private TextMeshProUGUI compactHintText;
        private GameObject fullTopLeftCard;
        private GameObject fullTopRightCard;
        private GameObject fullGpsBar;
        private GameObject fullCareerBar;
        private GameObject fullLeftRail;
        private GameObject fullRightRail;
        private GameObject fullPedalDeck;
        private GameObject fullAudioDeck;
        private GameObject toastPanelBg;

        // ETS2 [F2] Virtual Side Mirrors (Left Curb + Right Driver Rear-View HUD Mirrors)
        private GameObject virtualMirrorLeftPanel;
        private RawImage virtualMirrorLeftFeed;
        private GameObject virtualMirrorRightPanel;
        private RawImage virtualMirrorRightFeed;

        // Title controls: Game Modes + Playable Kenyan Coaches + Preset Routes + Custom Start->End Town Builder
        private TextMeshProUGUI titlePromptText;
        private TextMeshProUGUI modeDescText;
        private TextMeshProUGUI routeTitleText;
        private TextMeshProUGUI routeSubText;
        private TextMeshProUGUI customStartTownText;
        private TextMeshProUGUI customEndTownText;
        private int customStartHubIdx = 0;  // Default Start: Nairobi CBD
        private int customEndHubIdx = 38;   // Default End: Mombasa
        private Button[] modeSelectButtons;
        private Button[] vehicleSelectButtons;

        // Gameplay HUD widgets
        private TextMeshProUGUI gpsGuideText;
        private TextMeshProUGUI careerStatusText;
        private TextMeshProUGUI stageLabelText;
        private TextMeshProUGUI nextStageDistText;
        private Image routeFillBar;
        private TextMeshProUGUI safetyText;
        private Image safetyFillBar;
        private TextMeshProUGUI kesValueText;
        private RectTransform kesBadgeRect;
        private TextMeshProUGUI passengerValueText;
        private TextMeshProUGUI vehicleBadgeText;
        private TextMeshProUGUI speedValueText;
        private TextMeshProUGUI gearValueText;
        private Image rpmFillBar;
        private TextMeshProUGUI leftSignalIcon;
        private TextMeshProUGUI rightSignalIcon;
        private TextMeshProUGUI lightsTodStatusText;
        private GameObject boardingPanel;
        private Image boardingFillBar;
        private TextMeshProUGUI boardingLabelText;
        private TextMeshProUGUI toastText;
        // Live Dynamic Side Rail Labels & Manual 8-Speed Gear Strip!
        private TextMeshProUGUI engineBtnLabel;
        private Image engineBtnBg;
        private TextMeshProUGUI doorBtnLabel;
        private TextMeshProUGUI luggageBtnLabel;
        private Image luggageBtnBg;
        private TextMeshProUGUI lightBtnLabel;
        private TextMeshProUGUI transBtnLabel;
        private TextMeshProUGUI gfxBtnLabel;
        private GameObject manualGearStripPanel;
        private Image[] manualGearBtnBgs;
        private readonly int[] manualGearValues = { -1, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 };

        // Real Bus Floor Pedals (Holdable BRAKE + FUEL + Parking Brake toggle synced live with keyboard & mouse!)
        private Image brakePedalBg;
        private Image brakePedalFill;
        private Image fuelPedalBg;
        private Image fuelPedalFill;
        private Image parkingBrakeBg;
        private TextMeshProUGUI parkingBrakeLabel;

        // Dashboard Horn & Cabin Music Controls + Live Rear-View Reverse Backup Camera Monitor!
        private TextMeshProUGUI dashHornStyleLabel;
        private TextMeshProUGUI dashMusicGenreLabel;
        private Image dashMusicGenreBg;
        private TextMeshProUGUI dashMusicPlayLabel;
        private TextMeshProUGUI dashMusicTrackText;
        private GameObject reverseMonitorPanel;
        private RawImage reverseMonitorFeed;

        // High-Visibility ETS2 Dashboard Controls Bar (Always docked on dashboard, clickable & hotkey-labeled!)
        private GameObject ets2DashboardControlsBar;
        private Image dashBarEngineBg;
        private TextMeshProUGUI dashBarEngineLabel;
        private Image dashBarHandbrakeBg;
        private TextMeshProUGUI dashBarHandbrakeLabel;
        private Image dashBarDoorBg;
        private TextMeshProUGUI dashBarDoorLabel;
        private Image dashBarWiperBg;
        private TextMeshProUGUI dashBarWiperLabel;
        private Image dashBarLightBg;
        private TextMeshProUGUI dashBarLightLabel;
        private Image dashBarRetarderBg;
        private TextMeshProUGUI dashBarRetarderLabel;
        private Image dashBarCruiseBg;
        private TextMeshProUGUI dashBarCruiseLabel;
        private Image dashBarHazardBg;
        private TextMeshProUGUI dashBarHazardLabel;
        private Image dashBarSigLBg;
        private Image dashBarSigRBg;
        private Image dashBarGearBg;
        private TextMeshProUGUI dashBarGearLabel;
        private Image dashBarHornBg;
        private Image dashBarCamBg;
        private TextMeshProUGUI dashBarCamLabel;
        private Image dashBarHudToggleBg;
        private TextMeshProUGUI dashBarHudToggleLabel;

        // Game Feel & Transition Overlays
        private Image flashOverlay;
        private Image fadeCurtain;
        private RectTransform milestoneBannerRect;
        private TextMeshProUGUI milestoneTitleText;
        private TextMeshProUGUI milestoneSubText;
        private RectTransform floatingLayer;

        // Pause & Settings
        private Slider musicSlider;
        private Slider sfxSlider;
        private TextMeshProUGUI musicPctText;
        private TextMeshProUGUI sfxPctText;

        // End Screen
        private TextMeshProUGUI endHeadlineText;
        private TextMeshProUGUI endSubtitleText;
        private TextMeshProUGUI endStatsText;

        // Animated counters & tweens
        private float displayedKes;
        private float targetKes;
        private float displayedRouteFill;
        private float targetRouteFill;
        private float displayedSafetyFill = 1f;
        private float targetSafetyFill = 1f;
        private Coroutine routeBarRoutine;
        private Coroutine safetyBarRoutine;
        private Coroutine milestoneRoutine;
        private Coroutine toastRoutine;
        private Coroutine fadeRoutine;

        public Image RouteFillBar => routeFillBar;
        public RectTransform KesBadgeRect => kesBadgeRect;

        private void Awake()
        {
            solidSprite = CreateSolidSprite();
            EnsureEventSystem();
            BuildCanvasHierarchy();
        }

        private void Start()
        {
            if (StreetGameLoop.Instance != null)
            {
                StreetGameLoop.Instance.OnStageBoarded += HandleStageBoarded;
                StreetGameLoop.Instance.OnSafetyPenalty += HandleSafetyPenalty;
                ApplyRunState(StreetGameLoop.Instance.State);
            }
        }

        private void OnDestroy()
        {
            if (StreetGameLoop.Instance != null)
            {
                StreetGameLoop.Instance.OnStageBoarded -= HandleStageBoarded;
                StreetGameLoop.Instance.OnSafetyPenalty -= HandleSafetyPenalty;
            }
        }

        private void Update()
        {
            var loop = StreetGameLoop.Instance;
            if (loop == null) return;

            if (loop.State == StreetGameLoop.RunState.Ready && titlePromptText != null)
            {
                float alpha = Mathf.Lerp(0.45f, 1f, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (Mathf.PI * 2f / 1.6f)));
                titlePromptText.color = Palette.WithAlpha(Palette.UiTextPrimary, alpha);
            }

            if (loop.State == StreetGameLoop.RunState.Running)
            {
                if (WasVirtualMirrorKeyPressed())
                {
                    CycleVirtualMirrors();
                }
                UpdateLiveTelemetry(loop);
            }

            // Smoothly count up KES display
            if (!Mathf.Approximately(displayedKes, targetKes))
            {
                displayedKes = Mathf.MoveTowards(displayedKes, targetKes, Mathf.Max(1500f, Mathf.Abs(targetKes - displayedKes) * 4f) * Time.unscaledDeltaTime);
                if (kesValueText != null)
                {
                    kesValueText.text = $"KES {Mathf.RoundToInt(displayedKes):N0}";
                }
            }
        }

        public void CycleHudLayoutMode()
        {
            HudLayoutMode next = CurrentHudMode switch
            {
                HudLayoutMode.Ets2Clean          => HudLayoutMode.FullBussidControls,
                HudLayoutMode.FullBussidControls => HudLayoutMode.PureCinema,
                _                                => HudLayoutMode.Ets2Clean
            };
            SetHudLayoutMode(next, showToast: true);
        }

        public void SetHudLayoutMode(HudLayoutMode mode, bool showToast = false)
        {
            CurrentHudMode = mode;
            bool isFull = mode == HudLayoutMode.FullBussidControls;
            bool isClean = mode == HudLayoutMode.Ets2Clean;
            bool isCinema = mode == HudLayoutMode.PureCinema;

            if (compactTopPill != null) compactTopPill.SetActive(isClean);
            if (fullTopLeftCard != null) fullTopLeftCard.SetActive(isFull);
            if (fullTopRightCard != null) fullTopRightCard.SetActive(isFull);
            if (fullGpsBar != null) fullGpsBar.SetActive(isFull);
            if (fullCareerBar != null) fullCareerBar.SetActive(isFull);
            if (fullLeftRail != null) fullLeftRail.SetActive(isFull);
            if (fullRightRail != null) fullRightRail.SetActive(isFull);
            if (fullPedalDeck != null) fullPedalDeck.SetActive(isFull);
            if (fullAudioDeck != null) fullAudioDeck.SetActive(isFull);
            if (ets2DashboardControlsBar != null) ets2DashboardControlsBar.SetActive(!isCinema);

            if (gameplayCanvasGroup != null)
            {
                gameplayCanvasGroup.alpha = isCinema ? 0f : 1f;
                gameplayCanvasGroup.blocksRaycasts = !isCinema;
                gameplayCanvasGroup.interactable = !isCinema;
            }

            RefreshVirtualMirrorsState();

            if (showToast && !isCinema)
            {
                KenyaStreetAudio.Instance?.PlayUiClick();
                string msg = mode == HudLayoutMode.Ets2Clean
                    ? "HUD MODE: ETS2 CLEAN COCKPIT [F1]  •  [F2] MIRRORS  •  [F3] ADVISOR"
                    : "HUD MODE: FULL TOUCH / BUSSID CONTROLS [F1]";
                ShowToast(msg);
            }
        }

        public void CycleVirtualMirrors()
        {
            VirtualMirrorMode next = CurrentVirtualMirrorMode switch
            {
                VirtualMirrorMode.Off          => VirtualMirrorMode.BothMirrors,
                VirtualMirrorMode.BothMirrors  => VirtualMirrorMode.LeftCurbOnly,
                _                              => VirtualMirrorMode.Off
            };
            SetVirtualMirrors(next, showToast: true);
        }

        public void SetVirtualMirrors(VirtualMirrorMode mode, bool showToast = false)
        {
            CurrentVirtualMirrorMode = mode;
            RefreshVirtualMirrorsState();
            if (showToast)
            {
                KenyaStreetAudio.Instance?.PlayUiClick();
                string lbl = mode switch
                {
                    VirtualMirrorMode.BothMirrors  => "VIRTUAL MIRRORS [F2]: LEFT + RIGHT ON",
                    VirtualMirrorMode.LeftCurbOnly => "VIRTUAL MIRRORS [F2]: LEFT CURB MIRROR ONLY",
                    _                              => "VIRTUAL MIRRORS [F2]: OFF"
                };
                ShowToast(lbl);
            }
        }

        private void RefreshVirtualMirrorsState()
        {
            bool cinema = CurrentHudMode == HudLayoutMode.PureCinema;
            bool showL = !cinema && (CurrentVirtualMirrorMode == VirtualMirrorMode.BothMirrors || CurrentVirtualMirrorMode == VirtualMirrorMode.LeftCurbOnly);
            bool showR = !cinema && (CurrentVirtualMirrorMode == VirtualMirrorMode.BothMirrors);
            KenyaVehicleMirrors.VirtualMirrorsRequested = showL || showR;
            if (virtualMirrorLeftPanel != null) virtualMirrorLeftPanel.SetActive(showL);
            if (virtualMirrorRightPanel != null) virtualMirrorRightPanel.SetActive(showR);
        }

        private static bool WasVirtualMirrorKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F2);
#endif
        }

        public void SetTitleOverlayVisible(bool visible)
        {
            if (titleScreen != null) titleScreen.SetActive(visible);
        }

        public void SetDrivingHudVisible(bool visible)
        {
            if (gameplayHud != null) gameplayHud.SetActive(visible);
        }

        public void ApplyRunState(StreetGameLoop.RunState state)
        {
            if (titleScreen != null) titleScreen.SetActive(state == StreetGameLoop.RunState.Ready);
            if (gameplayHud != null) gameplayHud.SetActive(state == StreetGameLoop.RunState.Running || state == StreetGameLoop.RunState.Paused);
            if (pauseScreen != null) pauseScreen.SetActive(state == StreetGameLoop.RunState.Paused);
            if (endScreen != null) endScreen.SetActive(state == StreetGameLoop.RunState.Won || state == StreetGameLoop.RunState.Lost);

            if (state == StreetGameLoop.RunState.Ready)
            {
                displayedKes = 0f;
                targetKes = 0f;
                displayedRouteFill = 0f;
                targetRouteFill = 0f;
                displayedSafetyFill = 1f;
                targetSafetyFill = 1f;
                if (routeFillBar != null) routeFillBar.fillAmount = 0f;
                if (safetyFillBar != null) safetyFillBar.fillAmount = 1f;
                if (kesValueText != null) kesValueText.text = "KES 0";
                RefreshVehicleSelectorVisuals();
            }
            else if (state == StreetGameLoop.RunState.Paused)
            {
                SyncAudioSliders();
            }
            else if (state == StreetGameLoop.RunState.Won || state == StreetGameLoop.RunState.Lost)
            {
                PopulateEndScreen(state == StreetGameLoop.RunState.Won);
            }

            PlayFadeInTransition();
        }

        private void UpdateLiveTelemetry(StreetGameLoop loop)
        {
            var veh = loop.ActiveVehicle;
            if (veh != null)
            {
                if (speedValueText != null)
                    speedValueText.text = $"{Mathf.RoundToInt(veh.SpeedKmh)}";
                if (gearValueText != null)
                    gearValueText.text = veh.GearLabel;
                if (rpmFillBar != null)
                    rpmFillBar.fillAmount = veh.RpmNormalized;
                if (leftSignalIcon != null)
                    leftSignalIcon.color = (veh.BlinkPhaseOn && (veh.LeftSignalOn || veh.HazardsOn))
                        ? Palette.UiAccentGreen
                        : Palette.WithAlpha(Palette.UiTextMuted, 0.28f);
                if (rightSignalIcon != null)
                    rightSignalIcon.color = (veh.BlinkPhaseOn && (veh.RightSignalOn || veh.HazardsOn))
                        ? Palette.UiAccentGreen
                        : Palette.WithAlpha(Palette.UiTextMuted, 0.28f);
                if (lightsTodStatusText != null)
                {
                    string clockStr = KenyaTimeOfDay.Instance != null ? KenyaTimeOfDay.Instance.FormattedClock24 : "16:30";
                    string weather = (KenyaWeatherSystem.Instance != null && KenyaWeatherSystem.Instance.IsRaining) ? "STORM" : "CLEAR";
                    string beamTag = veh.HeadlightModeLabel;
                    lightsTodStatusText.text = $"{clockStr} • {veh.TransmissionLabel} • {beamTag} • {weather}";
                }
                if (engineBtnLabel != null)
                {
                    engineBtnLabel.text = veh.IsCranking ? "CRANKING..." : (veh.EngineRunning ? "ENGINE: ON" : "ENGINE: OFF");
                }
                if (engineBtnBg != null)
                {
                    engineBtnBg.color = veh.IsCranking ? Palette.Hex("#B8760C")
                                      : (veh.EngineRunning ? Palette.Hex("#0F7A42") : Palette.Hex("#9E1C1C"));
                }
                if (doorBtnLabel != null)
                {
                    var dSys = veh.GetComponent<KenyaVehicleDoorAndWipers>();
                    doorBtnLabel.text = (dSys != null && dSys.DoorOpen) ? "CLOSE [O]" : "DOOR [O]";
                    if (luggageBtnLabel != null)
                        luggageBtnLabel.text = (dSys != null && dSys.LuggageBayOpen) ? "BAY: OPEN" : "LUGGAGE [Y]";
                    if (luggageBtnBg != null)
                        luggageBtnBg.color = (dSys != null && dSys.LuggageBayOpen) ? Palette.Hex("#B8760C") : Palette.Hex("#1E4C6A");
                }
                if (lightBtnLabel != null)
                {
                    lightBtnLabel.text = $"LIGHT: {veh.HeadlightModeLabel}";
                }
                if (transBtnLabel != null)
                {
                    transBtnLabel.text = veh.IsManualTransmission ? "GEAR: MAN" : "GEAR: AUTO";
                }
                if (manualGearStripPanel != null)
                {
                    bool showMan = veh.IsManualTransmission && CurrentHudMode == HudLayoutMode.FullBussidControls;
                    if (manualGearStripPanel.activeSelf != showMan) manualGearStripPanel.SetActive(showMan);
                    if (showMan && manualGearBtnBgs != null)
                    {
                        for (int gi = 0; gi < manualGearBtnBgs.Length && gi < manualGearValues.Length; gi++)
                        {
                            if (manualGearBtnBgs[gi] == null) continue;
                            bool activeG = veh.CurrentGear == manualGearValues[gi];
                            manualGearBtnBgs[gi].color = activeG ? Palette.UiAccentAmber : Palette.Hex("#1E2C3E");
                        }
                    }
                }
                if (vehicleBadgeText != null)
                {
                    string cleanName = veh.displayName ?? "KENYA COACH";
                    int pIdx = cleanName.IndexOf('(');
                    if (pIdx > 3) cleanName = cleanName.Substring(0, pIdx).Trim();
                    vehicleBadgeText.text = $"{cleanName}  •  {veh.plateNumber}";
                }

                // Live Compact Top-Left ETS2 Telemetry Pill (replaces 4 cluttered cards in ETS2 Clean Mode!)
                if (compactTopText != null)
                {
                    string clk = KenyaTimeOfDay.Instance != null ? KenyaTimeOfDay.Instance.FormattedClock24 : "10:30";
                    string bankStr = KenyaBusCareerManager.Instance != null
                        ? $"BANK KES {KenyaBusCareerManager.Instance.BankKes:N0}"
                        : $"KES {Mathf.RoundToInt(displayedKes):N0}";
                    string stgStr = $"STOP {loop.CompletedStageCount}/{loop.RouteTotalStops}";
                    compactTopText.text = $"{clk}  •  {bankStr}  •  {stgStr}  •  SAFETY {loop.SafetyRating}%";
                }

                // Live ETS2 [F2] Virtual Side Mirror Feeds
                if (virtualMirrorLeftPanel != null && virtualMirrorLeftPanel.activeSelf && virtualMirrorLeftFeed != null)
                {
                    if (KenyaVehicleMirrors.ActiveLeftMirrorTexture != null && virtualMirrorLeftFeed.texture != KenyaVehicleMirrors.ActiveLeftMirrorTexture)
                        virtualMirrorLeftFeed.texture = KenyaVehicleMirrors.ActiveLeftMirrorTexture;
                }
                if (virtualMirrorRightPanel != null && virtualMirrorRightPanel.activeSelf && virtualMirrorRightFeed != null)
                {
                    if (KenyaVehicleMirrors.ActiveRightMirrorTexture != null && virtualMirrorRightFeed.texture != KenyaVehicleMirrors.ActiveRightMirrorTexture)
                        virtualMirrorRightFeed.texture = KenyaVehicleMirrors.ActiveRightMirrorTexture;
                }

                // Live Dashboard Horn Style & Cabin Music Player Readout
                if (dashHornStyleLabel != null && KenyaStreetAudio.Instance != null)
                {
                    dashHornStyleLabel.text = $"STYLE: {KenyaStreetAudio.Instance.ActiveHornShortLabel} [F6]";
                }
                if (gfxBtnLabel != null && KenyaUltraGraphicsController.Instance != null)
                {
                    gfxBtnLabel.text = $"{KenyaUltraGraphicsController.Instance.CurrentTierLabel} [F10]";
                }
                var music = KenyaBusMusicPlayer.Instance;
                if (music != null)
                {
                    if (dashMusicGenreLabel != null)
                        dashMusicGenreLabel.text = $"MUSIC: {music.CurrentGenreLabel} [F7]";
                    if (dashMusicGenreBg != null)
                        dashMusicGenreBg.color = music.CurrentGenre == KenyaBusMusicPlayer.MusicGenre.Off
                            ? Palette.Hex("#243140")
                            : Palette.Hex("#0F6E48");
                    if (dashMusicPlayLabel != null)
                        dashMusicPlayLabel.text = (music.CurrentGenre == KenyaBusMusicPlayer.MusicGenre.Off || music.IsPaused) ? "PLAY" : "PAUSE";
                    if (dashMusicTrackText != null)
                        dashMusicTrackText.text = music.CurrentTrackTitle;
                }

                // Live BUSSID/ETS2 Rear-View Reverse Backup Camera Monitor!
                if (reverseMonitorPanel != null)
                {
                    bool showRev = KenyaVehicleMirrors.IsReverseMonitorActive && KenyaVehicleMirrors.ActiveReverseTexture != null;
                    if (reverseMonitorPanel.activeSelf != showRev)
                        reverseMonitorPanel.SetActive(showRev);
                    if (showRev && reverseMonitorFeed != null && reverseMonitorFeed.texture != KenyaVehicleMirrors.ActiveReverseTexture)
                        reverseMonitorFeed.texture = KenyaVehicleMirrors.ActiveReverseTexture;
                }

                // Live visual travel & glow on Real Bus Floor Pedals (reflects BOTH mouse hold AND W/S/Space keys!)
                if (brakePedalFill != null)
                    brakePedalFill.fillAmount = Mathf.Clamp01(veh.BrakePressure01);
                if (brakePedalBg != null)
                    brakePedalBg.color = veh.IsBraking ? Palette.Hex("#B82018") : Palette.Hex("#3A1A1A");
                if (fuelPedalFill != null)
                    fuelPedalFill.fillAmount = Mathf.Clamp01(veh.FuelPedal01);
                if (fuelPedalBg != null)
                    fuelPedalBg.color = veh.FuelPedal01 > 0.05f ? Palette.Hex("#148A48") : Palette.Hex("#173626");
                if (parkingBrakeBg != null)
                    parkingBrakeBg.color = veh.ParkingBrakeOn ? Palette.Hex("#CC241C") : Palette.Hex("#202A38");
                if (parkingBrakeLabel != null)
                    parkingBrakeLabel.text = veh.ParkingBrakeOn ? "P-BRK: ON" : "P-BRK";

                UpdateDashboardControlsBar(veh);
            }

            if (gpsGuideText != null && KenyaGpsRouteGuide.Instance != null)
            {
                string clock = KenyaTimeOfDay.Instance != null ? $"{KenyaTimeOfDay.Instance.FormattedClock24} ({KenyaTimeOfDay.Instance.PhaseName})  |  " : "";
                gpsGuideText.text = clock + KenyaGpsRouteGuide.Instance.CurrentInstruction;
            }
            if (careerStatusText != null && KenyaBusCareerManager.Instance != null)
            {
                careerStatusText.text = KenyaBusCareerManager.Instance.GetCompactHudBadgeText();
            }

            int totalStages = loop.RouteTotalStops;
            if (stageLabelText != null)
            {
                stageLabelText.text = $"{loop.ModeObjectiveNoun}  {loop.CompletedStageCount} / {totalStages}";
            }
            if (passengerValueText != null)
            {
                var cabin = veh != null ? veh.GetComponent<KenyaBusPassengerCabin>() : null;
                if (cabin != null && cabin.MaxSeatCapacity > 0 && loop.ActiveJobRole == KenyaStreetVehicle.VehicleJobRole.BusPassenger)
                {
                    passengerValueText.text = $"{cabin.CurrentOnboardCount}/{cabin.MaxSeatCapacity} ONBOARD";
                }
                else
                {
                    passengerValueText.text = $"{loop.PassengersBoarded} {loop.ModeCounterNoun}";
                }
            }
            if (safetyText != null)
            {
                safetyText.text = loop.ActiveMode == StreetGameLoop.GameMode.FreeRoamKenya
                    ? "FREE ROAM  •  NO PENALTIES"
                    : $"SAFETY  {loop.SafetyRating}%";
            }

            var activeStage = loop.ActiveStage;
            if (activeStage != null && veh != null)
            {
                var gps = KenyaGpsRouteGuide.Instance;
                float dist = gps != null ? gps.DistanceToNextStop : Vector3.Distance(veh.transform.position, activeStage.transform.position);
                string distStr = KenyaGpsRouteGuide.FormatDistance(dist);
                string stageShort = activeStage.stageName.ToUpperInvariant().Replace(" COACH TERMINAL", "").Replace(" TERMINAL", "");
                string remSuffix = gps != null ? $"  •  {KenyaGpsRouteGuide.FormatDistance(gps.TotalRemainingJourneyMeters)} LEFT" : "";
                string prefix = loop.ActiveJobRole switch
                {
                    KenyaStreetVehicle.VehicleJobRole.PolicePatrol => "PATROL",
                    KenyaStreetVehicle.VehicleJobRole.CargoParcel => "PARCEL",
                    _ => "NEXT"
                };
                if (nextStageDistText != null)
                {
                    nextStageDistText.text = $"{prefix}: {stageShort} ({distStr}){remSuffix}";
                }

                bool showBoarding = activeStage.PlayerInside || activeStage.BoardingProgress > 0.01f;
                if (boardingPanel != null) boardingPanel.SetActive(showBoarding);
                if (showBoarding)
                {
                    if (boardingFillBar != null) boardingFillBar.fillAmount = activeStage.BoardingProgress;
                    if (boardingLabelText != null)
                    {
                        if (activeStage.ReadyForDoorClose)
                            boardingLabelText.text = $"LOADER HAND RAISED — BAGS, PARCELS & PAX READY! CLOSE DOOR [O]";
                        else if (!activeStage.IsAlignedInAssignedBay && activeStage.BoardingProgress < 0.01f)
                            boardingLabelText.text = $"AT {activeStage.stageName.ToUpperInvariant()} — PARK INSIDE YOUR ASSIGNED BAY 1 (AMBER -> GREEN)";
                        else if (activeStage.WaitingForDoorOpen)
                            boardingLabelText.text = $"PARKED IN ASSIGNED BAY 1 — PRESS DOOR [O] TO OPEN!";
                        else if (veh.SpeedKmh > 10f)
                            boardingLabelText.text = $"STOP INSIDE YOUR ASSIGNED BAY 1 AT {activeStage.stageName.ToUpperInvariant()}";
                        else
                            boardingLabelText.text = $"PASSENGERS BOARDING & LOADING BAGS/PARCELS — {Mathf.RoundToInt(activeStage.BoardingProgress * 100f)}%";
                    }
                }
            }
            else
            {
                if (boardingPanel != null) boardingPanel.SetActive(false);
            }
        }

        private void HandleStageBoarded(BusStageZone stage)
        {
            var loop = StreetGameLoop.Instance;
            if (loop == null) return;

            targetKes = loop.TotalKesEarned;
            int totalStages = Mathf.Max(1, loop.RouteTotalStops);
            targetRouteFill = Mathf.Clamp01((float)loop.CompletedStageCount / totalStages);

            if (routeBarRoutine != null) StopCoroutine(routeBarRoutine);
            routeBarRoutine = StartCoroutine(TweenBarRoutine(routeFillBar, displayedRouteFill, targetRouteFill, v => displayedRouteFill = v));

            if (kesBadgeRect != null)
            {
                StartCoroutine(PopRectRoutine(kesBadgeRect));
            }

            if (loop.ActiveJobRole == KenyaStreetVehicle.VehicleJobRole.PolicePatrol)
            {
                SpawnFloatingText($"+KES {stage.rewardKes:N0}   •   PATROL SECURED", Palette.Hex("#4CA6FF"));
                TriggerMilestoneMoment("POLICE PATROL CLEARED!", $"{stage.stageName}  •  TOWN SECURED", Palette.Hex("#4CA6FF"));
            }
            else if (loop.ActiveJobRole == KenyaStreetVehicle.VehicleJobRole.CargoParcel)
            {
                SpawnFloatingText($"+KES {stage.rewardKes:N0}   •   +{stage.passengerCount} PARCELS", Palette.Hex("#FF9E1B"));
                TriggerMilestoneMoment("FRR PARCEL DELIVERED!", $"{stage.stageName}  •  +KES {stage.rewardKes:N0}", Palette.Hex("#FF9E1B"));
            }
            else
            {
                SpawnFloatingText($"+KES {stage.rewardKes:N0}   •   +{stage.passengerCount} PAX", Palette.UiAccentAmber);
                TriggerMilestoneMoment("BUS STAGE COMPLETE!", $"{stage.stageName}  •  +KES {stage.rewardKes:N0}", Palette.UiAccentAmber);
            }
        }

        public void ShowMilestoneBanner(string title, string subtitle)
        {
            TriggerMilestoneMoment(title, subtitle, Palette.UiAccentAmber);
        }

        private void HandleSafetyPenalty(int penalty, string reason)
        {
            var loop = StreetGameLoop.Instance;
            if (loop == null) return;

            targetSafetyFill = Mathf.Clamp01(loop.SafetyRating / 100f);
            if (safetyBarRoutine != null) StopCoroutine(safetyBarRoutine);
            safetyBarRoutine = StartCoroutine(TweenBarRoutine(safetyFillBar, displayedSafetyFill, targetSafetyFill, v => displayedSafetyFill = v));

            StartCoroutine(FlashOverlayRoutine(Palette.UiAccentRed, 0.45f, 0.22f));
            SpawnFloatingText($"-{penalty}% SAFETY  •  {reason}", Palette.UiAccentRed);
            ShowToast($"{reason} (-{penalty}% Safety)");
        }

        public void TriggerMilestoneMoment(string headline, string subline, Color accentColor)
        {
            if (milestoneRoutine != null) StopCoroutine(milestoneRoutine);
            milestoneRoutine = StartCoroutine(MilestoneRoutine(headline, subline, accentColor));
        }

        private IEnumerator MilestoneRoutine(string headline, string subline, Color accentColor)
        {
            // 0ms: Brief accent flash
            StartCoroutine(FlashOverlayRoutine(accentColor, 0.42f, 0.14f));
            yield return new WaitForSecondsRealtime(0.05f);

            if (milestoneBannerRect != null)
            {
                milestoneBannerRect.gameObject.SetActive(true);
                if (milestoneTitleText != null)
                {
                    milestoneTitleText.text = headline;
                    milestoneTitleText.color = accentColor;
                }
                if (milestoneSubText != null) milestoneSubText.text = subline;

                // 50ms -> 400ms: Scale 0 -> 1 OutBack overshoot
                yield return Ease.Tween(0.35f, t =>
                {
                    milestoneBannerRect.localScale = Vector3.one * Mathf.Max(0.001f, t);
                }, Ease.OutBack, unscaled: true);

                // Hold ~1.1s
                yield return new WaitForSecondsRealtime(1.1f);

                // Scale 1 -> 0 OutCubic
                yield return Ease.Tween(0.22f, t =>
                {
                    milestoneBannerRect.localScale = Vector3.one * Mathf.Max(0.001f, 1f - t);
                }, Ease.OutCubic, unscaled: true);

                milestoneBannerRect.gameObject.SetActive(false);
            }
        }

        public void SpawnFloatingText(string message, Color color)
        {
            if (floatingLayer == null) return;
            var go = new GameObject("FloatingFeedbackText", typeof(RectTransform));
            go.transform.SetParent(floatingLayer, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.56f);
            rt.anchorMax = new Vector2(0.5f, 0.56f);
            rt.sizeDelta = new Vector2(600f, 52f);
            rt.anchoredPosition = Vector2.zero;

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = message;
            tmp.fontSize = 30f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.raycastTarget = false;

            StartCoroutine(FloatAndDestroyRoutine(rt, tmp));
        }

        private IEnumerator FloatAndDestroyRoutine(RectTransform rt, TextMeshProUGUI tmp)
        {
            Color startColor = tmp.color;
            yield return Ease.Tween(0.85f, t =>
            {
                if (rt == null || tmp == null) return;
                rt.anchoredPosition = new Vector2(0f, t * 92f);
                tmp.color = Palette.WithAlpha(startColor, 1f - t * t);
            }, Ease.OutCubic, unscaled: true);

            if (rt != null) Destroy(rt.gameObject);
        }

        public void ShowToast(string message)
        {
            if (toastText == null) return;
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine(message));
        }

        private IEnumerator ToastRoutine(string message)
        {
            if (toastPanelBg != null) toastPanelBg.SetActive(true);
            toastText.gameObject.SetActive(true);
            toastText.text = message;
            toastText.color = Palette.UiTextPrimary;
            yield return new WaitForSecondsRealtime(2.3f);
            yield return Ease.Tween(0.35f, t =>
            {
                toastText.color = Palette.WithAlpha(Palette.UiTextPrimary, 1f - t);
            }, Ease.OutCubic, unscaled: true);
            toastText.gameObject.SetActive(false);
            if (toastPanelBg != null) toastPanelBg.SetActive(false);
        }

        private IEnumerator TweenBarRoutine(Image bar, float from, float to, System.Action<float> setter)
        {
            if (bar == null) yield break;
            yield return Ease.Tween(0.32f, t =>
            {
                float v = Mathf.Lerp(from, to, t);
                bar.fillAmount = v;
                setter?.Invoke(v);
            }, Ease.OutCubic, unscaled: true);
        }

        private IEnumerator PopRectRoutine(RectTransform rect)
        {
            Vector3 baseline = Vector3.one;
            yield return Ease.Tween(0.15f, t =>
            {
                if (rect != null) rect.localScale = baseline * Mathf.Lerp(1f, 1.24f, t);
            }, Ease.OutBack, unscaled: true);
            yield return Ease.Tween(0.15f, t =>
            {
                if (rect != null) rect.localScale = baseline * Mathf.Lerp(1.24f, 1f, t);
            }, Ease.OutCubic, unscaled: true);
            if (rect != null) rect.localScale = baseline;
        }

        private IEnumerator FlashOverlayRoutine(Color color, float peakAlpha, float duration)
        {
            if (flashOverlay == null) yield break;
            flashOverlay.gameObject.SetActive(true);
            yield return Ease.Tween(duration, t =>
            {
                flashOverlay.color = Palette.WithAlpha(color, Mathf.Lerp(peakAlpha, 0f, t));
            }, Ease.OutCubic, unscaled: true);
            flashOverlay.gameObject.SetActive(false);
        }

        private void PlayFadeInTransition()
        {
            if (fadeCurtain == null) return;
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeInRoutine());
        }

        private IEnumerator FadeInRoutine()
        {
            fadeCurtain.gameObject.SetActive(true);
            yield return Ease.Tween(0.30f, t =>
            {
                fadeCurtain.color = Palette.WithAlpha(Palette.UiFadeCurtain, Mathf.Lerp(0.85f, 0f, t));
            }, Ease.OutCubic, unscaled: true);
            fadeCurtain.gameObject.SetActive(false);
        }

        private void PopulateEndScreen(bool won)
        {
            var loop = StreetGameLoop.Instance;
            if (loop == null) return;

            if (endHeadlineText != null)
            {
                endHeadlineText.text = won ? "ROUTE COMPLETE!" : "SHIFT ENDED";
                endHeadlineText.color = won ? Palette.UiAccentGreen : Palette.UiAccentRed;
            }
            if (endSubtitleText != null)
            {
                endSubtitleText.text = loop.EndReason;
            }
            if (endStatsText != null)
            {
                int mins = Mathf.FloorToInt(loop.ElapsedRunSeconds / 60f);
                int secs = Mathf.FloorToInt(loop.ElapsedRunSeconds % 60f);
                int totalStages = loop.RouteTotalStops;
                int stars = loop.SafetyRating >= 90 ? 5 : (loop.SafetyRating >= 75 ? 4 : (loop.SafetyRating >= 55 ? 3 : 2));
                string starBar = new string('★', stars) + new string('☆', 5 - stars);
                int comfortPct = KenyaEts2RouteAdvisor.Instance != null
                    ? Mathf.RoundToInt(KenyaEts2RouteAdvisor.Instance.PassengerComfort01 * 100f)
                    : 95;
                int bankKes = KenyaBusCareerManager.Instance != null ? KenyaBusCareerManager.Instance.BankKes : loop.TotalKesEarned;

                endStatsText.text =
                    $"PASSENGER RATING:  {starBar}  ({stars}.0 / 5.0)\n" +
                    $"ROUTE FARE EARNED:  KES {loop.TotalKesEarned:N0}   •   BANK: KES {bankKes:N0}\n" +
                    $"STAGES COMPLETED:  {loop.CompletedStageCount} / {totalStages}   •   PAX: {loop.PassengersBoarded}\n" +
                    $"SAFETY:  {loop.SafetyRating}%   •   COMFORT:  {comfortPct}%   •   TIME:  {mins:00}:{secs:00}";
            }

            if (won)
            {
                TriggerMilestoneMoment("KENYA ROUTE COMPLETE!", $"Earned KES {loop.TotalKesEarned:N0}", Palette.UiAccentGreen);
            }
        }

        private void RefreshVehicleSelectorVisuals()
        {
            var loop = StreetGameLoop.Instance;
            int vehIdx = loop != null ? loop.ActiveVehicleIndex : 0;
            int modeIdx = loop != null ? (int)loop.ActiveMode : 0;

            if (modeSelectButtons != null)
            {
                bool isFree = loop != null && loop.ActiveMode == StreetGameLoop.GameMode.FreeRoamKenya;
                for (int i = 0; i < modeSelectButtons.Length; i++)
                {
                    bool sel = (i == 0 && !isFree) || (i == 1 && isFree);
                    SetSelectorHighlight(modeSelectButtons[i], sel, isPoliceBlue: false);
                }
            }
            if (vehicleSelectButtons != null)
            {
                for (int i = 0; i < vehicleSelectButtons.Length; i++)
                {
                    SetSelectorHighlight(vehicleSelectButtons[i], i == vehIdx, isPoliceBlue: i == 1);
                }
            }
            if (modeDescText != null && loop != null)
            {
                modeDescText.text = loop.ActiveMode switch
                {
                    StreetGameLoop.GameMode.EnaCoachCareer => "LONG-DISTANCE COACH CAREER: Start at Off-Road Bus Stations, stop at Narok Hotel & pick up passengers across 46 Kenyan towns!",
                    StreetGameLoop.GameMode.KenyaPolicePatrol => "LONG-DISTANCE COACH CAREER: Drive Scania MF 1200 & MAN Lion's Coach across all 46 Kenyan towns!",
                    StreetGameLoop.GameMode.IsuzuCargoHaul => "LONG-DISTANCE COACH CAREER: Drive Scania MF 1200 & MAN Lion's Coach across all 46 Kenyan towns!",
                    _ => "FREE ROAM KENYA: Open-world drive across all 46 Kenyan towns & 15 highways — ALL roads open, ZERO barriers!"
                };
            }
            if (routeTitleText != null && loop != null)
            {
                var r = loop.ActiveRoute;
                string badge = r.kind == KenyaRouteCatalog.RouteKind.FrrParcelCargo ? "FRR PARCEL ROUTE"
                             : (r.kind == KenyaRouteCatalog.RouteKind.GrandKenyaTour ? "16-TOWN TOUR" : "KENYA BUS ROUTE");
                routeTitleText.text = $"{badge}:  {r.shortName}   ({r.stopHubIndices.Length} STOPS  •  +KES {r.bonusKes:N0})";
                if (routeSubText != null) routeSubText.text = r.highwaySummary;
            }
        }

        private void SetSelectorHighlight(Button btn, bool selected, bool isPoliceBlue = false)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.color = selected
                    ? (isPoliceBlue ? Palette.Hex("#2468E0") : Palette.UiAccentAmber)
                    : Palette.UiButtonNormal;
            }
            var lbl = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (lbl != null)
            {
                lbl.color = selected
                    ? (isPoliceBlue ? Palette.UiTextPrimary : Palette.UiFadeCurtain)
                    : Palette.UiTextPrimary;
            }
        }

        private void SyncAudioSliders()
        {
            var audio = KenyaStreetAudio.Instance;
            if (audio == null) return;
            if (musicSlider != null) musicSlider.SetValueWithoutNotify(audio.musicVolume);
            if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(audio.sfxVolume);
            if (musicPctText != null) musicPctText.text = $"{Mathf.RoundToInt(audio.musicVolume * 100f)}%";
            if (sfxPctText != null) sfxPctText.text = $"{Mathf.RoundToInt(audio.sfxVolume * 100f)}%";
        }

        private void BuildCanvasHierarchy()
        {
            var canvasGo = new GameObject("KenyaStreetCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);

            rootCanvas = canvasGo.GetComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.sortingOrder = 100;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var root = canvasGo.GetComponent<RectTransform>();

            BuildTitleScreen(root);
            BuildGameplayHud(root);
            BuildPauseScreen(root);
            BuildEndScreen(root);
            BuildFeedbackOverlays(root);
        }

        private void BuildTitleScreen(RectTransform root)
        {
            // Subtle directional dark vignette backdrop — leaves 62% of the right-side 3D world breathing unobstructed!
            titleScreen = CreateFullPanel("TitleScreen", root, new Color(0.03f, 0.045f, 0.07f, 0.14f));
            var tr = titleScreen.GetComponent<RectTransform>();

            // Unified ETS2-Studio Dark Obsidian Glass Sidebar docked cleanly on the left (36% width!)
            var sidebar = CreateBorderedCornerPanel("TitleStudioSidebar", tr,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(36f, 0f), new Vector2(656f, 976f),
                new Color(0.055f, 0.075f, 0.115f, 0.90f),
                new Color(0.95f, 0.68f, 0.16f, 0.52f), 2f);

            // Studio Eyebrow + Hero Title
            var eyebrow = CreateText("StudioEyebrow", sidebar, "SAVANNA LINE STUDIOS KENYA  •  ETS2 CLASS EDITION", 13f, FontStyles.Bold, new Color(0.70f, 0.78f, 0.88f), TextAlignmentOptions.Left);
            eyebrow.characterSpacing = 2.2f;
            SetBox(eyebrow.rectTransform, 28f, -26f, 600f, 20f, new Vector2(0f, 1f));

            var titleTmp = CreateText("GameTitle", sidebar, "KENYA STREET SIM", 50f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Left);
            SetBox(titleTmp.rectTransform, 26f, -48f, 604f, 60f, new Vector2(0f, 1f));

            var subTmp = CreateText("GameSubtitle", sidebar, "46 Kenyan Towns  •  15 Highways  •  12-Speed Diesel & Dual-Air Physics", 15f, FontStyles.Normal, Palette.UiTextMuted, TextAlignmentOptions.Left);
            subTmp.textWrappingMode = TextWrappingModes.NoWrap;
            SetBox(subTmp.rectTransform, 28f, -110f, 600f, 22f, new Vector2(0f, 1f));

            // Hairline divider
            CreateGuideLine(sidebar, "TitleDivider1", new Vector2(0f, 344f), new Vector2(600f, 1.5f), new Color(1f, 1f, 1f, 0.10f));

            // Section 1: Game Mode
            var modeHeader = CreateText("ModeHeader", sidebar, "01  •  GAME MODE", 13.5f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Left);
            SetBox(modeHeader.rectTransform, 28f, -152f, 260f, 20f, new Vector2(0f, 1f));

            (string label, StreetGameLoop.GameMode mode)[] modeChoices =
            {
                ("BUS CAREER", StreetGameLoop.GameMode.EnaCoachCareer),
                ("FREE ROAM KENYA", StreetGameLoop.GameMode.FreeRoamKenya)
            };
            modeSelectButtons = new Button[modeChoices.Length];
            for (int m = 0; m < modeChoices.Length; m++)
            {
                var captured = modeChoices[m].mode;
                float xPos = (m == 0) ? -152f : 152f;
                modeSelectButtons[m] = CreateButton($"ModeBtn_{m}", sidebar, modeChoices[m].label, new Vector2(xPos, 286f), new Vector2(292f, 44f), Palette.UiButtonNormal, Palette.UiTextPrimary, () =>
                {
                    StreetGameLoop.Instance?.SelectGameMode(captured, autoSelectRecommendedVehicle: false);
                    RefreshVehicleSelectorVisuals();
                });
                var lbl = modeSelectButtons[m].GetComponentInChildren<TextMeshProUGUI>();
                if (lbl != null) lbl.fontSize = 15.5f;
            }

            modeDescText = CreateText("ModeDesc", sidebar, "", 13f, FontStyles.Normal, new Color(0.72f, 0.80f, 0.88f), TextAlignmentOptions.Left);
            modeDescText.textWrappingMode = TextWrappingModes.Normal;
            SetBox(modeDescText.rectTransform, 28f, -228f, 600f, 36f, new Vector2(0f, 1f));

            // Section 2: Flagship Coach Fleet
            var fleetHeader = CreateText("FleetHeader", sidebar, "02  •  CHOOSE YOUR FLAGSHIP COACH", 13.5f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Left);
            SetBox(fleetHeader.rectTransform, 28f, -278f, 520f, 20f, new Vector2(0f, 1f));

            var loopRef = FindAnyObjectByType<StreetGameLoop>();
            int fleetCount = (loopRef != null && loopRef.fleet != null && loopRef.fleet.Length > 0) ? loopRef.fleet.Length : 3;
            string[] shortDefaults = { "SCANIA MF 1200", "MAN LION'S COACH", "MARCOPOLO G8 1800 DD" };
            vehicleSelectButtons = new Button[fleetCount];
            for (int v = 0; v < fleetCount; v++)
            {
                int capturedVeh = v;
                string rawName = (loopRef != null && loopRef.fleet != null && v < loopRef.fleet.Length && loopRef.fleet[v] != null)
                    ? loopRef.fleet[v].displayName
                    : (v < shortDefaults.Length ? shortDefaults[v] : $"KENYA FLEET {v + 1}");
                int paren = rawName.IndexOf('(');
                if (paren > 4) rawName = rawName.Substring(0, paren).Trim();
                string labelText = rawName.ToUpperInvariant();

                float cy = 160f - v * 48f;
                vehicleSelectButtons[v] = CreateButton($"SelectVehBtn_{v}", sidebar, labelText, new Vector2(0f, cy), new Vector2(598f, 40f), Palette.UiButtonNormal, Palette.UiTextPrimary, () =>
                {
                    StreetGameLoop.Instance?.SelectVehicleIndex(capturedVeh);
                    RefreshVehicleSelectorVisuals();
                });
                var lbl = vehicleSelectButtons[v].GetComponentInChildren<TextMeshProUGUI>();
                if (lbl != null)
                {
                    lbl.fontSize = 15f;
                    lbl.textWrappingMode = TextWrappingModes.NoWrap;
                    lbl.overflowMode = TextOverflowModes.Truncate;
                }
            }

            // Section 3: Preset Highway Route
            var routeHeader = CreateText("RouteHeader", sidebar, "03  •  HIGHWAY SCHEDULE", 13.5f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Left);
            SetBox(routeHeader.rectTransform, 28f, -470f, 400f, 20f, new Vector2(0f, 1f));

            var routeBox = CreateBorderedAnchoredPanel("RouteSelectorCard", sidebar, new Vector2(0.5f, 0.432f), new Vector2(598f, 88f), new Color(0.08f, 0.11f, 0.16f, 0.92f), new Color(1f, 1f, 1f, 0.14f), 1.5f);

            CreateButton("PrevRouteBtn", routeBox, "◄", new Vector2(-268f, 0f), new Vector2(44f, 64f), Palette.UiButtonNormal, Palette.UiTextPrimary, () =>
            {
                if (StreetGameLoop.Instance != null)
                {
                    int cur = StreetGameLoop.Instance.ActiveRouteIndex < 0 ? 0 : StreetGameLoop.Instance.ActiveRouteIndex;
                    StreetGameLoop.Instance.SelectRoute(cur - 1);
                    RefreshVehicleSelectorVisuals();
                }
            }).GetComponentInChildren<TextMeshProUGUI>().fontSize = 18f;

            CreateButton("NextRouteBtn", routeBox, "►", new Vector2(268f, 0f), new Vector2(44f, 64f), Palette.UiButtonNormal, Palette.UiTextPrimary, () =>
            {
                if (StreetGameLoop.Instance != null)
                {
                    int cur = StreetGameLoop.Instance.ActiveRouteIndex < 0 ? -1 : StreetGameLoop.Instance.ActiveRouteIndex;
                    StreetGameLoop.Instance.SelectRoute(cur + 1);
                    RefreshVehicleSelectorVisuals();
                }
            }).GetComponentInChildren<TextMeshProUGUI>().fontSize = 18f;

            routeTitleText = CreateText("RouteTitleText", routeBox, "KENYA BUS ROUTE: NAIROBI – MOMBASA  (9 STOPS)", 14.5f, FontStyles.Bold, Palette.UiTextPrimary, TextAlignmentOptions.Center);
            routeTitleText.textWrappingMode = TextWrappingModes.NoWrap;
            routeTitleText.enableAutoSizing = true;
            routeTitleText.fontSizeMin = 10f;
            routeTitleText.fontSizeMax = 14.5f;
            SetBox(routeTitleText.rectTransform, 0f, -12f, 476f, 26f, new Vector2(0.5f, 1f));

            routeSubText = CreateText("RouteSubText", routeBox, "Nairobi Bus Station → Mlolongo → Emali → Voi → Mombasa", 12f, FontStyles.Normal, Palette.UiTextMuted, TextAlignmentOptions.Center);
            routeSubText.textWrappingMode = TextWrappingModes.Normal;
            routeSubText.enableAutoSizing = true;
            routeSubText.fontSizeMin = 9.5f;
            routeSubText.fontSizeMax = 12f;
            SetBox(routeSubText.rectTransform, 0f, 10f, 476f, 32f, new Vector2(0.5f, 0f));

            // Section 4: Custom 46-Town Route Builder
            var customHeader = CreateText("CustomHeader", sidebar, "04  •  CUSTOM 46-TOWN ROUTE", 13.5f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Left);
            SetBox(customHeader.rectTransform, 28f, -616f, 400f, 20f, new Vector2(0f, 1f));

            var customBox = CreateBorderedAnchoredPanel("CustomRouteBuilderCard", sidebar, new Vector2(0.5f, 0.285f), new Vector2(598f, 108f), new Color(0.08f, 0.11f, 0.16f, 0.92f), new Color(1f, 1f, 1f, 0.14f), 1.5f);

            var startLbl = CreateText("CustomStartLbl", customBox, "FROM", 11.5f, FontStyles.Bold, Palette.UiTextMuted, TextAlignmentOptions.Left);
            SetBox(startLbl.rectTransform, 14f, -14f, 64f, 20f, new Vector2(0f, 1f));

            CreateButton("StartTownPrevBtn", customBox, "◄", new Vector2(-206f, 22f), new Vector2(34f, 34f), Palette.UiButtonNormal, Palette.UiTextPrimary, () =>
            {
                int n = KenyaNetworkData.Hubs.Length;
                customStartHubIdx = (customStartHubIdx - 1 + n) % n;
                if (customStartHubIdx == customEndHubIdx) customStartHubIdx = (customStartHubIdx - 1 + n) % n;
                RefreshCustomTownLabels();
                KenyaStreetAudio.Instance?.PlayUiClick();
            }).GetComponentInChildren<TextMeshProUGUI>().fontSize = 14f;

            customStartTownText = CreateText("CustomStartVal", customBox, "NAIROBI CBD", 14f, FontStyles.Bold, Palette.UiTextPrimary, TextAlignmentOptions.Center);
            customStartTownText.textWrappingMode = TextWrappingModes.NoWrap;
            customStartTownText.enableAutoSizing = true; customStartTownText.fontSizeMin = 10f; customStartTownText.fontSizeMax = 14f;
            SetBox(customStartTownText.rectTransform, -110f, 22f, 148f, 32f, new Vector2(0.5f, 0.5f));

            CreateButton("StartTownNextBtn", customBox, "►", new Vector2(-14f, 22f), new Vector2(34f, 34f), Palette.UiButtonNormal, Palette.UiTextPrimary, () =>
            {
                int n = KenyaNetworkData.Hubs.Length;
                customStartHubIdx = (customStartHubIdx + 1) % n;
                if (customStartHubIdx == customEndHubIdx) customStartHubIdx = (customStartHubIdx + 1) % n;
                RefreshCustomTownLabels();
                KenyaStreetAudio.Instance?.PlayUiClick();
            }).GetComponentInChildren<TextMeshProUGUI>().fontSize = 14f;

            var endLbl = CreateText("CustomEndLbl", customBox, "TO", 11.5f, FontStyles.Bold, Palette.UiTextMuted, TextAlignmentOptions.Center);
            SetBox(endLbl.rectTransform, 26f, 22f, 30f, 20f, new Vector2(0.5f, 0.5f));

            CreateButton("EndTownPrevBtn", customBox, "◄", new Vector2(62f, 22f), new Vector2(34f, 34f), Palette.UiButtonNormal, Palette.UiTextPrimary, () =>
            {
                int n = KenyaNetworkData.Hubs.Length;
                customEndHubIdx = (customEndHubIdx - 1 + n) % n;
                if (customEndHubIdx == customStartHubIdx) customEndHubIdx = (customEndHubIdx - 1 + n) % n;
                RefreshCustomTownLabels();
                KenyaStreetAudio.Instance?.PlayUiClick();
            }).GetComponentInChildren<TextMeshProUGUI>().fontSize = 14f;

            customEndTownText = CreateText("CustomEndVal", customBox, "MOMBASA", 14f, FontStyles.Bold, Palette.UiTextPrimary, TextAlignmentOptions.Center);
            customEndTownText.textWrappingMode = TextWrappingModes.NoWrap;
            customEndTownText.enableAutoSizing = true; customEndTownText.fontSizeMin = 10f; customEndTownText.fontSizeMax = 14f;
            SetBox(customEndTownText.rectTransform, 158f, 22f, 148f, 32f, new Vector2(0.5f, 0.5f));

            CreateButton("EndTownNextBtn", customBox, "►", new Vector2(254f, 22f), new Vector2(34f, 34f), Palette.UiButtonNormal, Palette.UiTextPrimary, () =>
            {
                int n = KenyaNetworkData.Hubs.Length;
                customEndHubIdx = (customEndHubIdx + 1) % n;
                if (customEndHubIdx == customStartHubIdx) customEndHubIdx = (customEndHubIdx + 1) % n;
                RefreshCustomTownLabels();
                KenyaStreetAudio.Instance?.PlayUiClick();
            }).GetComponentInChildren<TextMeshProUGUI>().fontSize = 14f;

            var applyCustomBtn = CreateButton("ApplyCustomRouteBtn", customBox, "APPLY CUSTOM ROUTE", new Vector2(0f, -26f), new Vector2(566f, 36f), Palette.Hex("#203248"), Palette.UiAccentAmber, () =>
            {
                StreetGameLoop.Instance?.SelectCustomTownRoute(customStartHubIdx, customEndHubIdx, moveToStartIfRunning: false);
                RefreshVehicleSelectorVisuals();
            });
            var applyTmp = applyCustomBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (applyTmp != null) applyTmp.fontSize = 14f;
            RefreshCustomTownLabels();

            // Primary Hero CTA + Sleek Restrained Secondary Actions (Clear Visual Hierarchy!)
            var startBtn = CreateButton("StartDriveBtn", sidebar, "START DRIVING  ►", new Vector2(0f, -334f), new Vector2(598f, 58f), Palette.UiAccentAmber, Palette.UiFadeCurtain, () =>
            {
                StreetGameLoop.Instance?.StartRun();
            });
            var startBtnLbl = startBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (startBtnLbl != null) { startBtnLbl.fontSize = 22f; startBtnLbl.fontStyle = FontStyles.Bold; }

            var garageBtn = CreateButton("OpenGarageBtn", sidebar, "3D GARAGE & MODS", new Vector2(-152f, -402f), new Vector2(292f, 46f), Palette.Hex("#1A293C"), Palette.UiTextPrimary, () =>
            {
                KenyaBussidGarageUI.Instance?.OpenGarage(fromTitle: true);
            });
            var garLbl = garageBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (garLbl != null) garLbl.fontSize = 15f;

            var storyBtn = CreateButton("StartStoryBtn", sidebar, "BUS BUSINESS STORY", new Vector2(152f, -402f), new Vector2(292f, 46f), Palette.Hex("#1A293C"), Palette.UiAccentGreen, () =>
            {
                if (KenyaBusCareerManager.Instance != null)
                {
                    KenyaBusCareerManager.Instance.StartChapter1MigoriStory();
                }
                else
                {
                    StreetGameLoop.Instance?.StartRun();
                }
            });
            var stLbl = storyBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (stLbl != null) stLbl.fontSize = 15f;

            titlePromptText = CreateText("PromptLine", sidebar, "PRESS ENTER OR SPACE TO DEPART  •  [F1] CLEAN HUD  •  [F2] VIRTUAL MIRRORS", 12.5f, FontStyles.Bold, Palette.UiTextMuted, TextAlignmentOptions.Center);
            titlePromptText.characterSpacing = 1.2f;
            SetBox(titlePromptText.rectTransform, 0f, 18f, 600f, 24f, new Vector2(0.5f, 0f));
        }

        private void RefreshCustomTownLabels()
        {
            if (KenyaNetworkData.Hubs == null || KenyaNetworkData.Hubs.Length == 0) return;
            int n = KenyaNetworkData.Hubs.Length;
            customStartHubIdx = Mathf.Clamp(customStartHubIdx, 0, n - 1);
            customEndHubIdx = Mathf.Clamp(customEndHubIdx, 0, n - 1);
            if (customStartTownText != null)
                customStartTownText.text = KenyaNetworkData.Hubs[customStartHubIdx].name.ToUpperInvariant();
            if (customEndTownText != null)
                customEndTownText.text = KenyaNetworkData.Hubs[customEndHubIdx].name.ToUpperInvariant();
        }

        private void BuildGameplayHud(RectTransform root)
        {
            gameplayHud = new GameObject("GameplayHUD", typeof(RectTransform), typeof(CanvasGroup));
            gameplayHud.transform.SetParent(root, false);
            StretchRect(gameplayHud.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            gameplayCanvasGroup = gameplayHud.GetComponent<CanvasGroup>();
            var gr = gameplayHud.GetComponent<RectTransform>();

            Color panelFill = new Color(0.055f, 0.075f, 0.110f, 0.84f);
            Color goldHairline = new Color(0.95f, 0.68f, 0.16f, 0.42f);

            // SLEEK TOP-LEFT ETS2 COMPACT TELEMETRY PILL (Active in Default ETS2 Clean Mode — keeps 90%+ screen open!)
            var compactRt = CreateBorderedCornerPanel("Ets2CompactTopPill", gr, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -18f), new Vector2(548f, 52f), panelFill, goldHairline, 1.5f);
            compactTopPill = compactRt.gameObject;
            compactTopText = CreateText("CompactTopTxt", compactRt, "10:30  •  BANK KES 51,340  •  STOP 0/9  •  SAFETY 100%", 14.5f, FontStyles.Bold, Palette.UiTextPrimary, TextAlignmentOptions.Left);
            compactTopText.textWrappingMode = TextWrappingModes.NoWrap;
            SetBox(compactTopText.rectTransform, 14f, -6f, 520f, 20f, new Vector2(0f, 1f));
            compactHintText = CreateText("CompactHintTxt", compactRt, "[F1] TOUCH CONTROLS  •  [F2] VIRTUAL MIRRORS  •  [F3] ADVISOR  •  [1-6] CAM  •  [B] OFFICE", 10.5f, FontStyles.Normal, Palette.UiAccentAmber, TextAlignmentOptions.Left);
            compactHintText.textWrappingMode = TextWrappingModes.NoWrap;
            SetBox(compactHintText.rectTransform, 14f, -28f, 520f, 18f, new Vector2(0f, 1f));

            // ETS2 [F2] VIRTUAL SIDE MIRRORS (Crisp Left Curb + Right Driver Live Rear-View Mirrors!)
            BuildVirtualMirrorCard(gr, "VirtualMirrorLeft",  new Vector2(0f, 1f), new Vector2(24f, -80f),  "◄ LEFT CURB MIRROR [F2]",  out virtualMirrorLeftPanel,  out virtualMirrorLeftFeed);
            BuildVirtualMirrorCard(gr, "VirtualMirrorRight", new Vector2(1f, 1f), new Vector2(-24f, -18f), "RIGHT DRIVER MIRROR [F2] ►", out virtualMirrorRightPanel, out virtualMirrorRightFeed);

            // Top-Left: Full Route Stage & Safety Card (shown in Full BUSSID Controls mode [F1])
            var topLeft = CreateBorderedCornerPanel("RouteSafetyCard", gr, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(520f, 158f), panelFill, Palette.UiPanelBorder, 2f);
            fullTopLeftCard = topLeft.gameObject;

            stageLabelText = CreateText("StageLabel", topLeft, "STAGES  0 / 10", 23f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Left);
            SetBox(stageLabelText.rectTransform, 18f, -14f, 260f, 30f, new Vector2(0f, 1f));

            nextStageDistText = CreateText("NextStageText", topLeft, "NEXT: NAIROBI CBD ENA TERMINAL (77m)", 18f, FontStyles.Normal, Palette.UiTextPrimary, TextAlignmentOptions.Left);
            nextStageDistText.textWrappingMode = TextWrappingModes.NoWrap;
            nextStageDistText.overflowMode = TextOverflowModes.Truncate;
            SetBox(nextStageDistText.rectTransform, 18f, -45f, 484f, 26f, new Vector2(0f, 1f));

            routeFillBar = CreateProgressBar("RouteProgressBar", topLeft, 18f, -78f, 480f, 14f, Palette.UiAccentAmber);

            safetyText = CreateText("SafetyText", topLeft, "SAFETY  100%", 18f, FontStyles.Bold, Palette.UiAccentGreen, TextAlignmentOptions.Left);
            safetyText.textWrappingMode = TextWrappingModes.NoWrap;
            safetyText.overflowMode = TextOverflowModes.Truncate;
            SetBox(safetyText.rectTransform, 18f, -100f, 484f, 24f, new Vector2(0f, 1f));

            safetyFillBar = CreateProgressBar("SafetyBar", topLeft, 18f, -130f, 480f, 12f, Palette.UiAccentGreen);
            safetyFillBar.fillAmount = 1f;

            // Top-Right: KES Earnings & Fleet Card (shown in Full BUSSID Controls mode [F1])
            var topRight = CreateBorderedCornerPanel("EarningsCard", gr, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(376f, 132f), panelFill, Palette.UiPanelBorder, 2f);
            fullTopRightCard = topRight.gameObject;
            kesBadgeRect = topRight;

            kesValueText = CreateText("KesValue", topRight, "KES 0", 42f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Right);
            SetBox(kesValueText.rectTransform, -18f, -12f, 340f, 50f, new Vector2(1f, 1f));

            passengerValueText = CreateText("PassengerCount", topRight, "0 BOARDED", 20f, FontStyles.Normal, Palette.UiTextPrimary, TextAlignmentOptions.Right);
            SetBox(passengerValueText.rectTransform, -18f, -66f, 340f, 26f, new Vector2(1f, 1f));

            vehicleBadgeText = CreateText("VehicleBadge", topRight, "Scania MF 1200  •  KDK 057M", 17f, FontStyles.Normal, Palette.UiTextMuted, TextAlignmentOptions.Right);
            SetBox(vehicleBadgeText.rectTransform, -18f, -96f, 340f, 24f, new Vector2(1f, 1f));

            // Bottom-Right: Sleek Unified ETS2 Speedometer, RPM Bar, Indicators & 12-Speed Gear (exact 368px width matching Route Advisor directly above!)
            var botRight = CreateBorderedCornerPanel("SpeedoCard", gr, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 22f), new Vector2(368f, 148f), panelFill, goldHairline, 1.5f);

            leftSignalIcon = CreateText("LeftSigIcon", botRight, "◄", 24f, FontStyles.Bold, Palette.WithAlpha(Palette.UiTextMuted, 0.28f), TextAlignmentOptions.Left);
            SetBox(leftSignalIcon.rectTransform, 16f, -10f, 36f, 28f, new Vector2(0f, 1f));

            lightsTodStatusText = CreateText("LightsTodStatus", botRight, "10:30 • AUTO • OFF • CLEAR", 12.5f, FontStyles.Normal, Palette.UiTextMuted, TextAlignmentOptions.Center);
            lightsTodStatusText.textWrappingMode = TextWrappingModes.NoWrap;
            SetBox(lightsTodStatusText.rectTransform, 0f, -14f, 276f, 22f, new Vector2(0.5f, 1f));

            rightSignalIcon = CreateText("RightSigIcon", botRight, "►", 24f, FontStyles.Bold, Palette.WithAlpha(Palette.UiTextMuted, 0.28f), TextAlignmentOptions.Right);
            SetBox(rightSignalIcon.rectTransform, -16f, -10f, 36f, 28f, new Vector2(1f, 1f));

            speedValueText = CreateText("SpeedVal", botRight, "0", 60f, FontStyles.Bold, Palette.UiTextPrimary, TextAlignmentOptions.Right);
            SetBox(speedValueText.rectTransform, -108f, 40f, 210f, 68f, new Vector2(1f, 0f));

            var kmhLbl = CreateText("KmhLbl", botRight, "KM/H", 15f, FontStyles.Bold, Palette.UiTextMuted, TextAlignmentOptions.Right);
            SetBox(kmhLbl.rectTransform, -108f, 22f, 210f, 20f, new Vector2(1f, 0f));

            rpmFillBar = CreateProgressBar("RpmBar", botRight, 16f, -126f, 336f, 8f, Palette.UiAccentAmber);

            var gearPill = CreateCornerPanel("GearPill", botRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, -2f), new Vector2(72f, 74f), Palette.UiAccentAmber);
            gearValueText = CreateText("GearVal", gearPill, "N", 34f, FontStyles.Bold, Palette.UiFadeCurtain, TextAlignmentOptions.Center);
            StretchRect(gearValueText.rectTransform, 0f, 0f, 0f, 0f);

            // REAL BUS PEDALS DECK (Shown in Full BUSSID Controls mode [F1])
            var pedalDeck = CreateBorderedCornerPanel("RealBusPedalsDeck", gr, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-412f, 22f), new Vector2(232f, 168f), Palette.WithAlpha(panelFill, 0.92f), Palette.UiPanelBorder, 2f);
            fullPedalDeck = pedalDeck.gameObject;
            var gearDnBtn = CreateButton("SeqGearDownBtn", pedalDeck, "GEAR - [N]", new Vector2(-56f, 64f), new Vector2(102f, 26f),
                Palette.Hex("#25364C"), Palette.UiTextPrimary, () => StreetGameLoop.Instance?.ActiveVehicle?.ShiftGearDown());
            var gearDnTmp = gearDnBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (gearDnTmp != null) { gearDnTmp.fontSize = 12f; gearDnTmp.textWrappingMode = TextWrappingModes.NoWrap; }
            var gearUpBtn = CreateButton("SeqGearUpBtn", pedalDeck, "GEAR + [M]", new Vector2(56f, 64f), new Vector2(102f, 26f),
                Palette.Hex("#8A4E0B"), Palette.UiTextPrimary, () => StreetGameLoop.Instance?.ActiveVehicle?.ShiftGearUp());
            var gearUpTmp = gearUpBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (gearUpTmp != null) { gearUpTmp.fontSize = 12f; gearUpTmp.textWrappingMode = TextWrappingModes.NoWrap; }

            BuildHoldPedal(pedalDeck, "BrakePedalBtn", "BRAKE\n[S / SPC]", new Vector2(-56f, 2f), new Vector2(96f, 84f),
                Palette.Hex("#3A1A1A"), Palette.Hex("#FF4433"),
                out brakePedalBg, out brakePedalFill,
                held => StreetGameLoop.Instance?.ActiveVehicle?.SetExternalBrakePedal(held ? 1f : 0f));
            BuildHoldPedal(pedalDeck, "FuelPedalBtn", "FUEL\n[W / UP]", new Vector2(56f, 2f), new Vector2(96f, 84f),
                Palette.Hex("#173626"), Palette.Hex("#24E07A"),
                out fuelPedalBg, out fuelPedalFill,
                held => StreetGameLoop.Instance?.ActiveVehicle?.SetExternalFuelPedal(held ? 1f : 0f));
            var pBrkBtn = CreateButton("ParkingBrakeBtn", pedalDeck, "P-BRK", new Vector2(0f, -58f), new Vector2(208f, 26f),
                Palette.Hex("#202A38"), Palette.UiTextPrimary, () => StreetGameLoop.Instance?.ActiveVehicle?.ToggleParkingBrake());
            parkingBrakeBg = pBrkBtn.GetComponent<Image>();
            parkingBrakeLabel = pBrkBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (parkingBrakeLabel != null) parkingBrakeLabel.fontSize = 13f;

            // LEFT-SIDE VERTICAL BUSSID CONTROL RAIL (Shown in Full BUSSID Controls mode [F1])
            var leftRail = CreateBorderedCornerPanel("BussidLeftControlRail", gr, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 12f), new Vector2(154f, 476f), Palette.WithAlpha(panelFill, 0.92f), Palette.UiPanelBorder, 1.5f);
            fullLeftRail = leftRail.gameObject;
            (string lbl, Color col, UnityEngine.Events.UnityAction act)[] leftActions =
            {
                ("ENGINE: ON",  Palette.Hex("#0F7A42"), () => StreetGameLoop.Instance?.ActiveVehicle?.ToggleEngineIgnition()),
                ("DOOR [O]",    Palette.Hex("#145C8A"), () => { var v = StreetGameLoop.Instance?.ActiveVehicle; var d = v != null ? v.GetComponent<KenyaVehicleDoorAndWipers>() : null; if (d != null) d.SetDoorOpen(!d.DoorOpen); }),
                ("LUGGAGE [Y]", Palette.Hex("#1E4C6A"), () => { var v = StreetGameLoop.Instance?.ActiveVehicle; var d = v != null ? v.GetComponent<KenyaVehicleDoorAndWipers>() : null; if (d != null) d.SetLuggageBayOpen(!d.LuggageBayOpen); }),
                ("LIGHT: OFF",  Palette.Hex("#1E3A5F"), () => StreetGameLoop.Instance?.ActiveVehicle?.CycleHeadlights()),
                ("PASS [F]",    Palette.Hex("#8A640C"), () => StreetGameLoop.Instance?.ActiveVehicle?.TriggerPassFlash()),
                ("WIPER [K]",   Palette.Hex("#1E2F42"), () => { var v = StreetGameLoop.Instance?.ActiveVehicle; var d = v != null ? v.GetComponent<KenyaVehicleDoorAndWipers>() : null; if (d != null) d.SetWipers(!d.WipersOn); }),
                ("HAZARD [Z]",  Palette.Hex("#5B2323"), () => StreetGameLoop.Instance?.ActiveVehicle?.ToggleHazards()),
                ("LEFT [Q]",    Palette.Hex("#213244"), () => StreetGameLoop.Instance?.ActiveVehicle?.ToggleLeftSignal()),
                ("RIGHT [E]",   Palette.Hex("#213244"), () => StreetGameLoop.Instance?.ActiveVehicle?.ToggleRightSignal()),
                ("CABIN [I]",   Palette.Hex("#2F2752"), () => StreetGameLoop.Instance?.ActiveVehicle?.GetComponent<KenyaBusPassengerCabin>()?.CycleCabinLightMode(true)),
            };
            for (int li = 0; li < leftActions.Length; li++)
            {
                var la = leftActions[li];
                float cy = 207f - li * 46f;
                var lb = CreateButton($"LeftRailBtn_{li}", leftRail, la.lbl, new Vector2(0f, cy), new Vector2(138f, 40f), la.col, Palette.UiTextPrimary, la.act);
                var ltmp = lb.GetComponentInChildren<TextMeshProUGUI>();
                if (ltmp != null) { ltmp.fontSize = 13f; ltmp.textWrappingMode = TextWrappingModes.NoWrap; }
                if (li == 0) { engineBtnLabel = ltmp; engineBtnBg = lb.GetComponent<Image>(); }
                else if (li == 1) doorBtnLabel = ltmp;
                else if (li == 2) { luggageBtnLabel = ltmp; luggageBtnBg = lb.GetComponent<Image>(); }
                else if (li == 3) lightBtnLabel = ltmp;
            }

            // RIGHT-SIDE VERTICAL BUSSID CONTROL RAIL (Shown in Full BUSSID Controls mode [F1])
            var rightRail = CreateBorderedCornerPanel("BussidRightControlRail", gr, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-26f, 126f), new Vector2(154f, 434f), Palette.WithAlpha(panelFill, 0.92f), Palette.UiPanelBorder, 1.5f);
            fullRightRail = rightRail.gameObject;
            (string lbl, Color col, UnityEngine.Events.UnityAction act)[] rightActions =
            {
                ("GEAR: AUTO",     Palette.Hex("#88281C"), () => StreetGameLoop.Instance?.ActiveVehicle?.ToggleTransmissionMode()),
                ("ULTRA 4K [F10]", Palette.Hex("#0E5A4C"), () => KenyaUltraGraphicsController.Instance?.CycleQualityTier()),
                ("CAMERA [C]",     Palette.Hex("#1E3A5F"), () => StreetGameLoop.Instance?.streetCamera?.CycleMode()),
                ("WALK [P]",       Palette.Hex("#0F5A3E"), () => KenyaDriverWalkAround.Instance?.ToggleWalkAround()),
                ("MAP [TAB]",      Palette.Hex("#0E4E64"), () => StreetGameLoop.Instance?.routeMap?.ToggleFullMap()),
                ("GARAGE [F4]",    Palette.Hex("#0E5A8A"), () => KenyaBussidGarageUI.Instance?.OpenGarage(false)),
                ("RAIN [F8]",      Palette.Hex("#233447"), () => { if (KenyaWeatherSystem.Instance != null) KenyaWeatherSystem.Instance.SetRaining(!KenyaWeatherSystem.Instance.IsRaining); }),
                ("TIME [T]",       Palette.Hex("#233447"), () => KenyaTimeOfDay.Instance?.CyclePreset()),
            };
            for (int ri = 0; ri < rightActions.Length; ri++)
            {
                var ra = rightActions[ri];
                float cy = 186f - ri * 53f;
                var rb = CreateButton($"RightRailBtn_{ri}", rightRail, ra.lbl, new Vector2(0f, cy), new Vector2(138f, 45f), ra.col, Palette.UiTextPrimary, ra.act);
                var rtmp = rb.GetComponentInChildren<TextMeshProUGUI>();
                if (rtmp != null) { rtmp.fontSize = 12.8f; rtmp.textWrappingMode = TextWrappingModes.NoWrap; }
                if (ri == 0) transBtnLabel = rtmp;
                else if (ri == 1) gfxBtnLabel = rtmp;
            }

            // DASHBOARD HORN & CABIN MUSIC DECK (Shown in Full BUSSID Controls mode [F1])
            var dashDeck = CreateBorderedCornerPanel("CoachDashAudioDeck", gr, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-132f, 22f), new Vector2(616f, 82f), Palette.WithAlpha(panelFill, 0.94f), Palette.UiPanelBorder, 2f);
            fullAudioDeck = dashDeck.gameObject;

            var bStockH = CreateButton("DashStockHornBtn", dashDeck, "STOCK HORN [H]", new Vector2(-202f, 18f), new Vector2(188f, 32f), Palette.Hex("#24486C"), Palette.UiTextPrimary, () => KenyaStreetAudio.Instance?.PlayStockHorn(true));
            bStockH.GetComponentInChildren<TextMeshProUGUI>().fontSize = 12.5f;

            var bParaH = CreateButton("DashParariraHornBtn", dashDeck, "PARARIRA [F5]", new Vector2(0f, 18f), new Vector2(194f, 32f), Palette.Hex("#A8600A"), Palette.UiTextPrimary, () => KenyaStreetAudio.Instance?.PlayCustomParariraHorn());
            bParaH.GetComponentInChildren<TextMeshProUGUI>().fontSize = 13f;

            var bHornSty = CreateButton("DashHornStyleBtn", dashDeck, "STYLE: PARARIRA [F6]", new Vector2(202f, 18f), new Vector2(188f, 32f), Palette.Hex("#1E384B"), Palette.UiTextPrimary, () => KenyaStreetAudio.Instance?.CycleCustomHornProfile());
            dashHornStyleLabel = bHornSty.GetComponentInChildren<TextMeshProUGUI>();
            if (dashHornStyleLabel != null) { dashHornStyleLabel.fontSize = 11.5f; dashHornStyleLabel.textWrappingMode = TextWrappingModes.NoWrap; }

            var bMusicGen = CreateButton("DashMusicGenreBtn", dashDeck, "MUSIC: OFF [F7]", new Vector2(-226f, -18f), new Vector2(146f, 32f), Palette.Hex("#243140"), Palette.UiTextPrimary, () => KenyaBusMusicPlayer.Instance?.CycleGenre());
            dashMusicGenreBg = bMusicGen.GetComponent<Image>();
            dashMusicGenreLabel = bMusicGen.GetComponentInChildren<TextMeshProUGUI>();
            if (dashMusicGenreLabel != null) { dashMusicGenreLabel.fontSize = 11f; dashMusicGenreLabel.textWrappingMode = TextWrappingModes.NoWrap; }

            var bMusicPrev = CreateButton("DashMusicPrevBtn", dashDeck, "◄ PREV", new Vector2(-118f, -18f), new Vector2(62f, 32f), Palette.Hex("#20384E"), Palette.UiTextPrimary, () => KenyaBusMusicPlayer.Instance?.PrevTrack());
            var prevTmp = bMusicPrev.GetComponentInChildren<TextMeshProUGUI>();
            if (prevTmp != null) { prevTmp.fontSize = 10.5f; prevTmp.textWrappingMode = TextWrappingModes.NoWrap; }

            var bMusicPlay = CreateButton("DashMusicPlayBtn", dashDeck, "PLAY", new Vector2(-54f, -18f), new Vector2(58f, 32f), Palette.Hex("#1A5440"), Palette.UiTextPrimary, () => KenyaBusMusicPlayer.Instance?.TogglePlayPause());
            dashMusicPlayLabel = bMusicPlay.GetComponentInChildren<TextMeshProUGUI>();
            if (dashMusicPlayLabel != null) { dashMusicPlayLabel.fontSize = 11f; dashMusicPlayLabel.textWrappingMode = TextWrappingModes.NoWrap; }

            var bMusicNext = CreateButton("DashMusicNextBtn", dashDeck, "NEXT ►", new Vector2(12f, -18f), new Vector2(64f, 32f), Palette.Hex("#20384E"), Palette.UiTextPrimary, () => KenyaBusMusicPlayer.Instance?.NextTrack());
            var nextTmp = bMusicNext.GetComponentInChildren<TextMeshProUGUI>();
            if (nextTmp != null) { nextTmp.fontSize = 10.5f; nextTmp.textWrappingMode = TextWrappingModes.NoWrap; }

            dashMusicTrackText = CreateText("DashMusicTrackTxt", dashDeck, "STEREO OFF", 11.5f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Left);
            dashMusicTrackText.textWrappingMode = TextWrappingModes.NoWrap;
            dashMusicTrackText.overflowMode = TextOverflowModes.Truncate;
            SetBox(dashMusicTrackText.rectTransform, 176f, -18f, 248f, 28f, new Vector2(0.5f, 0.5f));

            // ON-SCREEN MANUAL 12-SPEED SCANIA OPTICRUISE SHIFTER BAR (Full BUSSID mode when MANUAL is active!)
            var manStrip = CreateBorderedCornerPanel("Manual12SpeedShifterBar", gr, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-132f, 112f), new Vector2(656f, 52f), Palette.WithAlpha(panelFill, 0.94f), Palette.UiAccentAmber, 1.5f);
            manualGearStripPanel = manStrip.gameObject;
            manualGearBtnBgs = new Image[manualGearValues.Length];
            string[] gearLabels = { "R", "N", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12" };
            for (int gi = 0; gi < manualGearValues.Length; gi++)
            {
                int capturedG = manualGearValues[gi];
                float bx = -299f + gi * 46f;
                var gb = CreateButton($"ManualGearBtn_{gearLabels[gi]}", manStrip, gearLabels[gi], new Vector2(bx, 0f), new Vector2(41f, 36f), Palette.Hex("#1E2C3E"), Palette.UiTextPrimary, () =>
                {
                    StreetGameLoop.Instance?.ActiveVehicle?.SetManualGear(capturedG);
                });
                manualGearBtnBgs[gi] = gb.GetComponent<Image>();
                var gtmp = gb.GetComponentInChildren<TextMeshProUGUI>();
                if (gtmp != null) gtmp.fontSize = 15f;
            }
            manualGearStripPanel.SetActive(false);

            // LIVE REAR-VIEW REVERSE BACKUP CAMERA MONITOR (Auto-appears at top-center while reversing!)
            var revPanel = CreateBorderedCornerPanel("ReverseBackupMonitorPanel", gr, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(368f, 224f), Palette.Hex("#101720"), Palette.UiAccentAmber, 2f);
            reverseMonitorPanel = revPanel.gameObject;
            var revHdr = CreateText("RevCamHeader", revPanel, "◄ REVERSE BACKUP CAMERA (LIVE REAR VIEW) ►", 12.5f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Center);
            SetBox(revHdr.rectTransform, 0f, -6f, 356f, 20f, new Vector2(0.5f, 1f));

            var rawGo = new GameObject("RevCamFeed", typeof(RectTransform), typeof(RawImage));
            rawGo.transform.SetParent(revPanel, false);
            StretchRect(rawGo.GetComponent<RectTransform>(), 8f, 8f, -8f, -28f);
            reverseMonitorFeed = rawGo.GetComponent<RawImage>();
            reverseMonitorFeed.color = Color.white;
            reverseMonitorFeed.raycastTarget = false;

            CreateGuideLine(rawGo.GetComponent<RectTransform>(), "GuideGreen", new Vector2(0f, -26f), new Vector2(210f, 3f), new Color(0.15f, 0.95f, 0.40f, 0.78f));
            CreateGuideLine(rawGo.GetComponent<RectTransform>(), "GuideAmber", new Vector2(0f, -54f), new Vector2(250f, 3f), new Color(1.00f, 0.72f, 0.12f, 0.82f));
            CreateGuideLine(rawGo.GetComponent<RectTransform>(), "GuideRed",   new Vector2(0f, -78f), new Vector2(288f, 4f), new Color(1.00f, 0.22f, 0.16f, 0.88f));
            reverseMonitorPanel.SetActive(false);

            // Top-Center GPS & Career Bars (Shown in Full BUSSID Controls mode [F1])
            var gpsBar = CreateBorderedCornerPanel("GpsGuidanceBar", gr, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(44f, -24f), new Vector2(820f, 48f), panelFill, Palette.Hex("#14E8FF"), 2f);
            fullGpsBar = gpsBar.gameObject;
            gpsGuideText = CreateText("GpsGuideTxt", gpsBar, "↑ STRAIGHT → NAIROBI CBD  •  PAX PICKUP", 15.5f, FontStyles.Bold, Palette.Hex("#E8FBFF"), TextAlignmentOptions.Center);
            gpsGuideText.textWrappingMode = TextWrappingModes.NoWrap;
            gpsGuideText.enableAutoSizing = true;
            gpsGuideText.fontSizeMin = 11f;
            gpsGuideText.fontSizeMax = 15.5f;
            gpsGuideText.overflowMode = TextOverflowModes.Truncate;
            StretchRect(gpsGuideText.rectTransform, 14f, 4f, -14f, -4f);

            var careerBar = CreateBorderedCornerPanel("CareerStatusBar", gr, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(44f, -78f), new Vector2(820f, 34f), Palette.Hex("#0F1A26"), Palette.UiAccentGreen, 1.5f);
            fullCareerBar = careerBar.gameObject;
            var careerBtn = careerBar.gameObject.AddComponent<Button>();
            careerBtn.onClick.AddListener(() => KenyaBusCareerManager.Instance?.ToggleOffice());
            careerStatusText = CreateText("CareerStatusTxt", careerBar, "CH 1: SAVANNA LINE SACCO  |  BANK: KES 3,500  |  [B] OFFICE", 14f, FontStyles.Bold, Palette.UiAccentGreen, TextAlignmentOptions.Center);
            careerStatusText.textWrappingMode = TextWrappingModes.NoWrap;
            careerStatusText.overflowMode = TextOverflowModes.Truncate;
            StretchRect(careerStatusText.rectTransform, 12f, 2f, -12f, -2f);

            // TOP-CENTER Sleek Bus Stage Boarding Pill (NEVER covers the 3D steering wheel or windscreen!)
            var boardRt = CreateBorderedCornerPanel("BoardingPanel", gr, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(610f, 62f), panelFill, goldHairline, 1.5f);
            boardingPanel = boardRt.gameObject;

            boardingLabelText = CreateText("BoardingLbl", boardRt, "BOARDING PASSENGERS — CBD STAGE", 16f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Center);
            boardingLabelText.textWrappingMode = TextWrappingModes.NoWrap;
            boardingLabelText.enableAutoSizing = true; boardingLabelText.fontSizeMin = 11.5f; boardingLabelText.fontSizeMax = 16f;
            SetBox(boardingLabelText.rectTransform, 0f, -8f, 578f, 26f, new Vector2(0.5f, 1f));

            boardingFillBar = CreateProgressBar("BoardingBar", boardRt, 20f, -40f, 570f, 10f, Palette.UiAccentGreen);
            boardingPanel.SetActive(false);

            // Top-Center Sleek Smoked-Glass Toast Pill (always crisp & readable against bright equatorial sky!)
            var toastBgRt = CreateBorderedCornerPanel("ToastPillBg", gr, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(780f, 40f), new Color(0.05f, 0.07f, 0.11f, 0.86f), goldHairline, 1f);
            toastPanelBg = toastBgRt.gameObject;
            toastText = CreateText("ToastText", toastBgRt, "", 16.5f, FontStyles.Bold, Palette.UiTextPrimary, TextAlignmentOptions.Center);
            toastText.textWrappingMode = TextWrappingModes.NoWrap;
            toastText.enableAutoSizing = true; toastText.fontSizeMin = 11.5f; toastText.fontSizeMax = 16.5f;
            StretchRect(toastText.rectTransform, 16f, 4f, -16f, -4f);
            toastText.gameObject.SetActive(false);
            toastPanelBg.SetActive(false);

            // Sleek High-Visibility ETS2 Dashboard Controls Bar docked along dashboard / screen bottom!
            CreateDashboardControlsBar(gr);

            // Default straight into sleek, clean ETS2 PC Cockpit HUD!
            SetHudLayoutMode(HudLayoutMode.Ets2Clean, showToast: false);
        }

        private void CreateDashboardControlsBar(RectTransform parent)
        {
            var barRt = CreateBorderedCornerPanel(
                "Ets2DashboardControlsBar",
                parent,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 16f),
                new Vector2(1120f, 44f),
                new Color(0.045f, 0.065f, 0.095f, 0.94f),
                new Color(0.95f, 0.68f, 0.16f, 0.55f),
                1.5f);
            ets2DashboardControlsBar = barRt.gameObject;

            (string name, string label, float width, Color bg, Color text, UnityEngine.Events.UnityAction action, int tag)[] btnDefs =
            {
                ("Engine",   "ENG [U]",   88f, Palette.Hex("#0F7A42"), Palette.UiTextPrimary, () => StreetGameLoop.Instance?.ActiveVehicle?.ToggleEngineIgnition(), 0),
                ("PBrk",     "P-BRK [P]", 88f, Palette.Hex("#202A38"), Palette.UiTextPrimary, () => StreetGameLoop.Instance?.ActiveVehicle?.ToggleParkingBrake(), 1),
                ("Door",     "DOOR [O]",  82f, Palette.Hex("#1E3A5F"), Palette.UiTextPrimary, () => { var v = StreetGameLoop.Instance?.ActiveVehicle; var d = v != null ? v.GetComponent<KenyaVehicleDoorAndWipers>() : null; if (d != null) d.SetDoorOpen(!d.DoorOpen); }, 2),
                ("Wiper",    "WIPER [K]", 82f, Palette.Hex("#1E2F42"), Palette.UiTextPrimary, () => { var v = StreetGameLoop.Instance?.ActiveVehicle; var d = v != null ? v.GetComponent<KenyaVehicleDoorAndWipers>() : null; if (d != null) d.SetWipers(!d.WipersOn); }, 3),
                ("Light",    "LIGHT [L]", 84f, Palette.Hex("#1E384B"), Palette.UiTextPrimary, () => StreetGameLoop.Instance?.ActiveVehicle?.CycleHeadlights(), 4),
                ("Retarder", "RET [J]",   84f, Palette.Hex("#1A3048"), Palette.UiTextPrimary, () => StreetGameLoop.Instance?.ActiveVehicle?.CycleRetarderStage(), 5),
                ("Cruise",   "CC [X]",    80f, Palette.Hex("#153A30"), Palette.UiTextPrimary, () => StreetGameLoop.Instance?.ActiveVehicle?.ToggleCruiseControl(), 6),
                ("Hazard",   "HAZ [Z]",   76f, Palette.Hex("#3A1A1A"), Palette.UiTextPrimary, () => StreetGameLoop.Instance?.ActiveVehicle?.ToggleHazards(), 7),
                ("SigL",     "◄ [Q]",     42f, Palette.Hex("#1A2838"), Palette.UiTextPrimary, () => StreetGameLoop.Instance?.ActiveVehicle?.ToggleLeftSignal(), 8),
                ("SigR",     "► [E]",     42f, Palette.Hex("#1A2838"), Palette.UiTextPrimary, () => StreetGameLoop.Instance?.ActiveVehicle?.ToggleRightSignal(), 9),
                ("Gear",     "GEAR [G]",  86f, Palette.Hex("#1E2C3E"), Palette.UiTextPrimary, () => StreetGameLoop.Instance?.ActiveVehicle?.ToggleTransmissionMode(), 10),
                ("Horn",     "HORN [H]",  78f, Palette.Hex("#24486C"), Palette.UiTextPrimary, () => KenyaStreetAudio.Instance?.PlayCustomParariraHorn(), 11),
                ("Cam",      "CAM [C]",   78f, Palette.Hex("#1E3A5F"), Palette.UiTextPrimary, () => StreetGameLoop.Instance?.streetCamera?.CycleMode(), 12),
                ("Hud",      "HUD [F1]",  74f, Palette.Hex("#2A2038"), Palette.UiAccentAmber, () => CycleHudLayoutMode(), 13),
            };

            float totalW = 0f;
            for (int i = 0; i < btnDefs.Length; i++) totalW += btnDefs[i].width;
            float totalGap = (btnDefs.Length - 1) * 3f;
            float curX = -(totalW + totalGap) * 0.5f;

            for (int i = 0; i < btnDefs.Length; i++)
            {
                var def = btnDefs[i];
                float cx = curX + def.width * 0.5f;
                curX += def.width + 3f;

                var btn = CreateButton($"DashBarBtn_{def.name}", barRt, def.label, new Vector2(cx, 0f), new Vector2(def.width, 32f), def.bg, def.text, def.action);
                var img = btn.GetComponent<Image>();
                var tmp = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (tmp != null)
                {
                    tmp.fontSize = 11.5f;
                    tmp.fontStyle = FontStyles.Bold;
                    tmp.textWrappingMode = TextWrappingModes.NoWrap;
                    tmp.overflowMode = TextOverflowModes.Truncate;
                }

                switch (def.tag)
                {
                    case 0: dashBarEngineBg = img; dashBarEngineLabel = tmp; break;
                    case 1: dashBarHandbrakeBg = img; dashBarHandbrakeLabel = tmp; break;
                    case 2: dashBarDoorBg = img; dashBarDoorLabel = tmp; break;
                    case 3: dashBarWiperBg = img; dashBarWiperLabel = tmp; break;
                    case 4: dashBarLightBg = img; dashBarLightLabel = tmp; break;
                    case 5: dashBarRetarderBg = img; dashBarRetarderLabel = tmp; break;
                    case 6: dashBarCruiseBg = img; dashBarCruiseLabel = tmp; break;
                    case 7: dashBarHazardBg = img; dashBarHazardLabel = tmp; break;
                    case 8: dashBarSigLBg = img; break;
                    case 9: dashBarSigRBg = img; break;
                    case 10: dashBarGearBg = img; dashBarGearLabel = tmp; break;
                    case 11: dashBarHornBg = img; break;
                    case 12: dashBarCamBg = img; dashBarCamLabel = tmp; break;
                    case 13: dashBarHudToggleBg = img; dashBarHudToggleLabel = tmp; break;
                }
            }
        }

        private void UpdateDashboardControlsBar(KenyaStreetVehicle veh)
        {
            if (ets2DashboardControlsBar == null || !ets2DashboardControlsBar.activeSelf || veh == null) return;

            // 1. Engine Start/Stop Switch [U]
            if (dashBarEngineLabel != null)
            {
                dashBarEngineLabel.text = veh.IsCranking ? "CRANK..." : (veh.EngineRunning ? "ENG: ON [U]" : "ENG: OFF [U]");
            }
            if (dashBarEngineBg != null)
            {
                dashBarEngineBg.color = veh.IsCranking ? new Color(0.92f, 0.65f, 0.08f)
                                      : (veh.EngineRunning ? new Color(0.06f, 0.68f, 0.35f) : new Color(0.85f, 0.16f, 0.14f));
            }

            // 2. Parking Air Brake [P]
            if (dashBarHandbrakeLabel != null)
            {
                dashBarHandbrakeLabel.text = veh.ParkingBrakeOn ? "P-BRK: ON [P]" : "P-BRK [P]";
            }
            if (dashBarHandbrakeBg != null)
            {
                dashBarHandbrakeBg.color = veh.ParkingBrakeOn ? new Color(0.88f, 0.15f, 0.15f) : new Color(0.12f, 0.16f, 0.22f);
            }

            // 3. Passenger Door [O] & Wipers [K]
            var dw = veh.GetComponent<KenyaVehicleDoorAndWipers>();
            if (dashBarDoorLabel != null && dw != null)
            {
                dashBarDoorLabel.text = dw.DoorOpen ? "DOOR: OPEN [O]" : "DOOR [O]";
            }
            if (dashBarDoorBg != null && dw != null)
            {
                dashBarDoorBg.color = dw.DoorOpen ? new Color(0.90f, 0.55f, 0.08f) : new Color(0.12f, 0.16f, 0.22f);
            }
            if (dashBarWiperLabel != null && dw != null)
            {
                dashBarWiperLabel.text = dw.WipersOn ? "WIPER: ON [K]" : "WIPER [K]";
            }
            if (dashBarWiperBg != null && dw != null)
            {
                dashBarWiperBg.color = dw.WipersOn ? new Color(0.08f, 0.55f, 0.85f) : new Color(0.12f, 0.16f, 0.22f);
            }

            // 4. Headlights 3-Stage [L]
            if (dashBarLightLabel != null)
            {
                dashBarLightLabel.text = veh.HeadlightMode == 2 ? "HIGH [L]" : (veh.HeadlightMode == 1 ? "LOW [L]" : "LGT: OFF [L]");
            }
            if (dashBarLightBg != null)
            {
                dashBarLightBg.color = veh.HeadlightMode == 2 ? new Color(0.95f, 0.78f, 0.12f)
                                     : (veh.HeadlightMode == 1 ? new Color(0.72f, 0.52f, 0.08f) : new Color(0.12f, 0.16f, 0.22f));
            }

            // 5. Retarder [J] & Cruise Control [X]
            if (dashBarRetarderLabel != null)
            {
                dashBarRetarderLabel.text = veh.RetarderStage > 0 ? $"RET: {veh.RetarderStage} [J]" : "RET [J]";
            }
            if (dashBarRetarderBg != null)
            {
                dashBarRetarderBg.color = veh.RetarderStage > 0 ? new Color(0.15f, 0.45f, 0.92f) : new Color(0.12f, 0.16f, 0.22f);
            }
            if (dashBarCruiseLabel != null)
            {
                dashBarCruiseLabel.text = veh.CruiseControlOn ? $"CC {veh.CruiseTargetKmh:0} [X]" : "CC [X]";
            }
            if (dashBarCruiseBg != null)
            {
                dashBarCruiseBg.color = veh.CruiseControlOn ? new Color(0.08f, 0.65f, 0.38f) : new Color(0.12f, 0.16f, 0.22f);
            }

            // 6. Hazards [Z] & Turn Signals [Q]/[E]
            if (dashBarHazardBg != null)
            {
                dashBarHazardBg.color = (veh.HazardsOn && veh.BlinkPhaseOn) ? new Color(0.95f, 0.35f, 0.08f) : new Color(0.12f, 0.16f, 0.22f);
            }
            if (dashBarSigLBg != null)
            {
                dashBarSigLBg.color = (veh.LeftSignalOn && veh.BlinkPhaseOn) ? new Color(0.12f, 0.85f, 0.45f) : new Color(0.12f, 0.16f, 0.22f);
            }
            if (dashBarSigRBg != null)
            {
                dashBarSigRBg.color = (veh.RightSignalOn && veh.BlinkPhaseOn) ? new Color(0.12f, 0.85f, 0.45f) : new Color(0.12f, 0.16f, 0.22f);
            }

            // 7. Transmission Mode / Gear [G]
            if (dashBarGearLabel != null)
            {
                dashBarGearLabel.text = veh.IsManualTransmission ? $"M: {veh.GearLabel} [M/N]" : $"A: {veh.GearLabel} [G]";
            }
            if (dashBarGearBg != null)
            {
                dashBarGearBg.color = veh.IsManualTransmission ? new Color(0.68f, 0.25f, 0.10f) : new Color(0.14f, 0.24f, 0.36f);
            }

            // 8. Camera Mode [C] & HUD Mode [F1]
            if (dashBarCamLabel != null && StreetGameLoop.Instance?.streetCamera != null)
            {
                string cm = StreetGameLoop.Instance.streetCamera.CurrentMode.ToString();
                if (cm.Length > 7) cm = cm.Substring(0, 7);
                dashBarCamLabel.text = $"{cm.ToUpperInvariant()} [C]";
            }
            if (dashBarHudToggleLabel != null)
            {
                dashBarHudToggleLabel.text = CurrentHudMode == HudLayoutMode.Ets2Clean ? "ETS2 [F1]" : "TOUCH [F1]";
            }
        }

        private void BuildVirtualMirrorCard(RectTransform parent, string name, Vector2 anchor, Vector2 pos, string header, out GameObject panelObj, out RawImage feedImg)
        {
            var rt = CreateBorderedCornerPanel(name, parent, anchor, anchor, pos, new Vector2(214f, 272f), new Color(0.05f, 0.065f, 0.095f, 0.92f), new Color(0.95f, 0.68f, 0.16f, 0.45f), 1.5f);
            panelObj = rt.gameObject;
            var hdr = CreateText(name + "_Hdr", rt, header, 11f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Center);
            SetBox(hdr.rectTransform, 0f, -4f, 204f, 18f, new Vector2(0.5f, 1f));

            var rawGo = new GameObject(name + "_Feed", typeof(RectTransform), typeof(RawImage));
            rawGo.transform.SetParent(rt, false);
            StretchRect(rawGo.GetComponent<RectTransform>(), 5f, 5f, -5f, -24f);
            feedImg = rawGo.GetComponent<RawImage>();
            feedImg.color = Color.white;
            feedImg.raycastTarget = false;
            // Horizontally mirror UV so it reflects accurately like a physical side mirror!
            feedImg.uvRect = new Rect(1f, 0f, -1f, 1f);
            panelObj.SetActive(false);
        }

        private void BuildPauseScreen(RectTransform root)
        {
            pauseScreen = CreateFullPanel("PauseScreen", root, Palette.UiBackdropScrim);
            var pr = pauseScreen.GetComponent<RectTransform>();

            var modal = CreateBorderedAnchoredPanel("PauseModal", pr, new Vector2(0.5f, 0.5f), new Vector2(560f, 520f), Palette.WithAlpha(Palette.Hex("#171E29"), 0.96f), Palette.UiAccentAmber, 3f);

            var heading = CreateText("PauseTitle", modal, "PAUSED", 44f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Center);
            SetBox(heading.rectTransform, 0f, -26f, 500f, 54f, new Vector2(0.5f, 1f));

            // Audio Settings Sliders (MusicVol & SFXVol bound live to gain layer)
            BuildSliderRow(modal, "AMBIENT / MUSIC", -108f, out musicSlider, out musicPctText, val =>
            {
                KenyaStreetAudio.Instance?.SetMusicVolume(val);
                if (musicPctText != null) musicPctText.text = $"{Mathf.RoundToInt(val * 100f)}%";
            });

            BuildSliderRow(modal, "ENGINE & SFX", -168f, out sfxSlider, out sfxPctText, val =>
            {
                KenyaStreetAudio.Instance?.SetSfxVolume(val);
                if (sfxPctText != null) sfxPctText.text = $"{Mathf.RoundToInt(val * 100f)}%";
            });

            CreateButton("ResumeBtn", modal, "RESUME DRIVE", new Vector2(0f, -24f), new Vector2(360f, 56f), Palette.UiAccentGreen, Palette.UiFadeCurtain, () =>
            {
                StreetGameLoop.Instance?.ResumeRun();
            });
            CreateButton("RestartBtn", modal, "RESTART ROUTE", new Vector2(0f, -96f), new Vector2(360f, 54f), Palette.UiButtonNormal, Palette.UiTextPrimary, () =>
            {
                StreetGameLoop.Instance?.RestartRun();
            });
            CreateButton("TitleBtn", modal, "MAIN TITLE", new Vector2(0f, -164f), new Vector2(360f, 50f), Palette.UiButtonNormal, Palette.UiTextMuted, () =>
            {
                StreetGameLoop.Instance?.ReturnToTitle();
            });
        }

        private void BuildEndScreen(RectTransform root)
        {
            endScreen = CreateFullPanel("EndScreen", root, Palette.UiBackdropScrim);
            var er = endScreen.GetComponent<RectTransform>();

            var modal = CreateBorderedAnchoredPanel("EndModal", er, new Vector2(0.5f, 0.5f), new Vector2(660f, 520f), Palette.WithAlpha(Palette.Hex("#171E29"), 0.96f), Palette.UiAccentAmber, 3f);

            endHeadlineText = CreateText("EndHeadline", modal, "ROUTE COMPLETE!", 48f, FontStyles.Bold, Palette.UiAccentGreen, TextAlignmentOptions.Center);
            SetBox(endHeadlineText.rectTransform, 0f, -28f, 600f, 60f, new Vector2(0.5f, 1f));

            endSubtitleText = CreateText("EndSubtitle", modal, "All Kenyan Town Bus Stages Completed!", 22f, FontStyles.Normal, Palette.UiTextPrimary, TextAlignmentOptions.Center);
            SetBox(endSubtitleText.rectTransform, 0f, -94f, 600f, 34f, new Vector2(0.5f, 1f));

            endStatsText = CreateText("EndStats", modal, "", 24f, FontStyles.Normal, Palette.UiTextPrimary, TextAlignmentOptions.Center);
            SetBox(endStatsText.rectTransform, 0f, -148f, 580f, 195f, new Vector2(0.5f, 1f));

            CreateButton("PlayAgainBtn", modal, "NEXT TRIP", new Vector2(-195f, -182f), new Vector2(180f, 56f), Palette.UiAccentAmber, Palette.UiFadeCurtain, () =>
            {
                StreetGameLoop.Instance?.RestartRun();
            });
            CreateButton("EndGarageBtn", modal, "3D GARAGE", new Vector2(0f, -182f), new Vector2(180f, 56f), Palette.Hex("#0E6BA8"), Palette.UiTextPrimary, () =>
            {
                StreetGameLoop.Instance?.ReturnToTitle();
                KenyaBussidGarageUI.Instance?.OpenGarage(fromTitle: true);
            });
            CreateButton("EndTitleBtn", modal, "MAIN TITLE", new Vector2(195f, -182f), new Vector2(180f, 56f), Palette.UiButtonNormal, Palette.UiTextPrimary, () =>
            {
                StreetGameLoop.Instance?.ReturnToTitle();
            });
        }

        private void BuildFeedbackOverlays(RectTransform root)
        {
            // Floating pickup text container
            var floatGo = new GameObject("FloatingFeedbackLayer", typeof(RectTransform));
            floatGo.transform.SetParent(root, false);
            floatingLayer = floatGo.GetComponent<RectTransform>();
            StretchRect(floatingLayer, 0f, 0f, 0f, 0f);

            // Milestone Banner (scales 0 -> 1 OutBack)
            milestoneBannerRect = CreateBorderedAnchoredPanel("MilestoneBanner", root, new Vector2(0.5f, 0.74f), new Vector2(640f, 128f), Palette.WithAlpha(Palette.Hex("#171E29"), 0.96f), Palette.UiAccentAmber, 3f);

            milestoneTitleText = CreateText("MilestoneTitle", milestoneBannerRect, "STAGE COMPLETE!", 42f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Center);
            SetBox(milestoneTitleText.rectTransform, 0f, -18f, 600f, 52f, new Vector2(0.5f, 1f));

            milestoneSubText = CreateText("MilestoneSub", milestoneBannerRect, "+KES 1,200", 22f, FontStyles.Normal, Palette.UiTextPrimary, TextAlignmentOptions.Center);
            SetBox(milestoneSubText.rectTransform, 0f, -74f, 600f, 34f, new Vector2(0.5f, 1f));
            milestoneBannerRect.gameObject.SetActive(false);

            // Accent Flash Overlay
            var flashGo = CreateFullPanel("FlashOverlay", root, Color.clear);
            flashOverlay = flashGo.GetComponent<Image>();
            flashOverlay.raycastTarget = false;
            flashGo.SetActive(false);

            // Transition Fade Curtain
            var fadeGo = CreateFullPanel("FadeCurtain", root, Color.clear);
            fadeCurtain = fadeGo.GetComponent<Image>();
            fadeCurtain.raycastTarget = false;
            fadeGo.SetActive(false);
        }

        private void BuildSliderRow(RectTransform parent, string label, float yOffset, out Slider slider, out TextMeshProUGUI pctText, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var lbl = CreateText(label + "_Lbl", parent, label, 18f, FontStyles.Normal, Palette.UiTextMuted, TextAlignmentOptions.Left);
            SetBox(lbl.rectTransform, 38f, yOffset, 200f, 30f, new Vector2(0f, 1f));

            pctText = CreateText(label + "_Pct", parent, "80%", 19f, FontStyles.Bold, Palette.UiTextPrimary, TextAlignmentOptions.Right);
            SetBox(pctText.rectTransform, -38f, yOffset, 72f, 30f, new Vector2(1f, 1f));

            var sliderGo = new GameObject(label + "_Slider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(parent, false);
            var srt = sliderGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0f, 1f);
            srt.anchorMax = new Vector2(0f, 1f);
            srt.pivot = new Vector2(0f, 1f);
            srt.anchoredPosition = new Vector2(246f, yOffset - 4f);
            srt.sizeDelta = new Vector2(195f, 22f);

            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(sliderGo.transform, false);
            var bgImg = bg.GetComponent<Image>();
            bgImg.sprite = solidSprite;
            bgImg.color = Palette.UiBarTrack;
            StretchRect(bg.GetComponent<RectTransform>(), 0f, 6f, 0f, -6f);

            var fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            StretchRect(fillArea.GetComponent<RectTransform>(), 0f, 6f, 0f, -6f);

            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(fillArea.transform, false);
            var fillImg = fill.GetComponent<Image>();
            fillImg.sprite = solidSprite;
            fillImg.color = Palette.UiAccentAmber;
            StretchRect(fill.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);

            var handleArea = new GameObject("HandleArea", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            StretchRect(handleArea.GetComponent<RectTransform>(), 6f, 0f, -6f, 0f);

            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(handleArea.transform, false);
            var hImg = handle.GetComponent<Image>();
            hImg.sprite = solidSprite;
            hImg.color = Palette.UiTextPrimary;
            handle.GetComponent<RectTransform>().sizeDelta = new Vector2(18f, 22f);

            slider = sliderGo.GetComponent<Slider>();
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = hImg;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.8f;
            slider.onValueChanged.AddListener(onChanged);
        }

        private void CreateGuideLine(RectTransform parent, string name, Vector2 pos, Vector2 size, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = solidSprite;
            img.color = col;
            img.raycastTarget = false;
        }

        private void BuildHoldPedal(
            RectTransform parent, string name, string label, Vector2 anchoredPos, Vector2 size,
            Color baseColor, Color fillColor, out Image bgImg, out Image fillImg, System.Action<bool> onHeld)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(KenyaHoldPedalButton));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            bgImg = go.GetComponent<Image>();
            bgImg.sprite = solidSprite;
            bgImg.color = baseColor;

            // Vertical live pressure fill inside pedal
            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(go.transform, false);
            StretchRect(fillGo.GetComponent<RectTransform>(), 4f, 4f, -4f, -4f);
            fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = solidSprite;
            fillImg.color = Palette.WithAlpha(fillColor, 0.45f);
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Vertical;
            fillImg.fillOrigin = (int)Image.OriginVertical.Bottom;
            fillImg.fillAmount = 0f;
            fillImg.raycastTarget = false;

            var txt = CreateText("Label", rt, label, 15.5f, FontStyles.Bold, Palette.UiTextPrimary, TextAlignmentOptions.Center);
            txt.raycastTarget = false;
            StretchRect(txt.rectTransform, 4f, 4f, -4f, -4f);

            var hold = go.GetComponent<KenyaHoldPedalButton>();
            hold.OnHeldChanged += onHeld;
        }

        private Image CreateProgressBar(string name, RectTransform parent, float x, float y, float width, float height, Color fillColor)
        {
            var track = new GameObject(name + "_Track", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(parent, false);
            var trt = track.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(0f, 1f);
            trt.pivot = new Vector2(0f, 1f);
            trt.anchoredPosition = new Vector2(x, y);
            trt.sizeDelta = new Vector2(width, height);
            var tImg = track.GetComponent<Image>();
            tImg.sprite = solidSprite;
            tImg.color = Palette.UiBarTrack;

            var fill = new GameObject(name + "_Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            StretchRect(fill.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            var fImg = fill.GetComponent<Image>();
            fImg.sprite = solidSprite; // Required so Image.Type.Filled animates properly!
            fImg.type = Image.Type.Filled;
            fImg.fillMethod = Image.FillMethod.Horizontal;
            fImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fImg.fillAmount = 0f;
            fImg.color = fillColor;
            return fImg;
        }

        private Button CreateButton(string name, RectTransform parent, string label, Vector2 anchoredPos, Vector2 size, Color bgColor, Color textColor, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var img = go.GetComponent<Image>();
            img.sprite = solidSprite;
            img.color = bgColor;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            btn.colors = colors;
            btn.onClick.AddListener(onClick);

            var tmp = CreateText("Label", rt, label, 22f, FontStyles.Bold, textColor, TextAlignmentOptions.Center);
            StretchRect(tmp.rectTransform, 8f, 4f, -8f, -4f);
            return btn;
        }

        private GameObject CreateFullPanel(string name, RectTransform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            StretchRect(go.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            var img = go.GetComponent<Image>();
            img.sprite = solidSprite;
            img.color = color;
            return go;
        }

        private RectTransform CreateAnchoredPanel(string name, RectTransform parent, Vector2 anchor, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = solidSprite;
            img.color = color;
            return rt;
        }

        private RectTransform CreateCornerPanel(string name, RectTransform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = solidSprite;
            img.color = color;
            return rt;
        }

        private TextMeshProUGUI CreateText(string name, RectTransform parent, string text, float fontSize, FontStyles style, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private RectTransform CreateBorderedAnchoredPanel(string name, RectTransform parent, Vector2 anchor, Vector2 size, Color fillColor, Color borderColor, float borderPx)
        {
            var outer = CreateAnchoredPanel(name, parent, anchor, size, fillColor);
            AddHairlineBorder(outer, borderColor, borderPx);
            return outer;
        }

        private RectTransform CreateBorderedCornerPanel(string name, RectTransform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color fillColor, Color borderColor, float borderPx)
        {
            var outer = CreateCornerPanel(name, parent, anchor, pivot, pos, size, fillColor);
            AddHairlineBorder(outer, borderColor, borderPx);
            return outer;
        }

        private void AddHairlineBorder(RectTransform parent, Color borderColor, float px)
        {
            if (px <= 0f || borderColor.a <= 0.001f) return;
            MakeBorderEdge(parent, "B_Top",    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -px), Vector2.zero, borderColor);
            MakeBorderEdge(parent, "B_Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, px), borderColor);
            MakeBorderEdge(parent, "B_Left",   new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, px), new Vector2(px, -px), borderColor);
            MakeBorderEdge(parent, "B_Right",  new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-px, px), new Vector2(0f, -px), borderColor);
        }

        private void MakeBorderEdge(RectTransform parent, string edgeName, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color col)
        {
            var go = new GameObject(edgeName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
            var img = go.GetComponent<Image>();
            img.sprite = solidSprite;
            img.color = col;
            img.raycastTarget = false;
        }

        private static void StretchRect(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(right, top);
        }

        private static void SetBox(RectTransform rt, float x, float y, float width, float height, Vector2 anchorAndPivot)
        {
            rt.anchorMin = anchorAndPivot;
            rt.anchorMax = anchorAndPivot;
            rt.pivot = anchorAndPivot;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(width, height);
        }

        private static Sprite CreateSolidSprite()
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var px = new[] { Color.white, Color.white, Color.white, Color.white };
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }
    }
}

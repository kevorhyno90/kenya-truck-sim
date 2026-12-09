using System.Collections.Generic;
using KenyaStreetSim.RealWorld;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Runtime Driving, Sector Telemetry & Hub-and-Spoke Mini-Radar Controller for NairobiHubWorld.unity.
    /// Bridges the playable flagship coach fleet, ETS2 cockpit, weather, time-of-day, audio, and
    /// camera seamlessly with the 5-Sector Compressed Nairobi Metro world.
    /// </summary>
    public sealed class NairobiHubController : MonoBehaviour
    {
        public static NairobiHubController Instance { get; private set; }

        [Header("Scene Wiring")]
        public KenyaStreetVehicle[] fleet;
        public KenyaStreetCamera streetCamera;
        public KenyaRealWorldAssetBank assetBank;

        public NairobiHubLayoutData Layout { get; private set; }
        public int ActiveVehicleIndex { get; private set; }
        public KenyaStreetVehicle ActiveVehicle =>
            (fleet != null && fleet.Length > 0) ? fleet[Mathf.Clamp(ActiveVehicleIndex, 0, fleet.Length - 1)] : null;

        // HUD elements
        private Canvas hudCanvas;
        private TextMeshProUGUI sectorBannerText;
        private TextMeshProUGUI corridorTierText;
        private TextMeshProUGUI speedText;
        private TextMeshProUGUI gearText;
        private TextMeshProUGUI coachInfoText;
        private TextMeshProUGUI toastText;
        private Image toastBg;
        private TextMeshProUGUI hazardText;
        private Image hazardBg;
        private TextMeshProUGUI terminalPromptText;
        private Image terminalPromptBg;
        private TextMeshProUGUI economyWalletText;
        private TextMeshProUGUI economyRouteText;
        private TextMeshProUGUI gpsTurnText;
        private RectTransform radarPlayerArrow;
        private RectTransform radarTargetRing;
        private Image radarMapImage;
        private Color32[] radarBasePixels;
        private int lastRenderedGpsVersion = -1;
        private GameObject fullMapOverlay;
        private RectTransform fullMapPlayerArrow;
        private RectTransform fullMapTargetRing;
        private TextMeshProUGUI btnRadioTxt;
        private TextMeshProUGUI btnMirrorTxt;
        public bool IsFullMapOpen => fullMapOverlay != null && fullMapOverlay.activeSelf;

        private Image btnLightsImg, btnWiperImg, btnDoorImg, btnHazImg, btnParkImg, btnRainImg, btnTransImg;
        private TextMeshProUGUI btnLightsTxt, btnWiperTxt, btnDoorTxt, btnParkTxt, btnRainTxt, btnTransTxt;
        private GameObject jumpDrawerGo;
        private GameObject controlsDrawerGo;
        private TextMeshProUGUI btnJumpDrawerTxt;
        private TextMeshProUGUI btnCtrlDrawerTxt;

        private float toastTimer;
        private float nextContextPoll;
        private float fallRecoveryCooldown;
        private Sprite solidSprite;
        private Sprite arrowSprite;
        private Texture2D radarTex;
        private GameObject karuraCanopyRoot;
        private GameObject parkSavannahRoot;

        private void Awake()
        {
            Instance = this;
            Layout = NairobiHubLayoutData.GetOrBuild();
            RegisterGlobalHooks();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                UnregisterGlobalHooks();
            }
            if (radarTex != null) Destroy(radarTex);
        }

        private void RegisterGlobalHooks()
        {
            KenyaRealWorldDriveController.ExternalDrivingActive = () =>
                this != null && isActiveAndEnabled && !IsFullMapOpen
                && (NairobiSaccoCareerManager.Instance == null || !NairobiSaccoCareerManager.Instance.IsOpen);
            KenyaRealWorldDriveController.ExternalActiveVehicle = () => ActiveVehicle;
            KenyaRealWorldDriveController.ExternalActiveCamera = () => streetCamera;
            KenyaRealWorldDriveController.ExternalToast = ShowToast;
            KenyaRealWorldDriveController.ExternalGroundHeight = pos => Layout != null ? Layout.SampleTerrainHeight(pos.x, pos.z) : 0f;
            KenyaRealWorldDriveController.ExternalResetPoseProvider = pos =>
            {
                if (Layout != null && Layout.FindNearestRoadPose(pos, out Vector3 p, out Quaternion r))
                    return (p, r);
                return null;
            };
            KenyaRealWorldDriveController.ExternalIsOffRoadProvider = pos =>
                Layout != null && !Layout.IsOnPavedRoad(pos);

            KenyaBussidGarageUI.OnExternalGarageToggled = open => SetHudVisible(!open);
            KenyaBussidGarageUI.OnExternalFleetCycle = delta => CycleFleetOffset(delta);
        }

        private void UnregisterGlobalHooks()
        {
            KenyaRealWorldDriveController.ExternalDrivingActive = null;
            KenyaRealWorldDriveController.ExternalActiveVehicle = null;
            KenyaRealWorldDriveController.ExternalActiveCamera = null;
            KenyaRealWorldDriveController.ExternalToast = null;
            KenyaRealWorldDriveController.ExternalGroundHeight = null;
            KenyaRealWorldDriveController.ExternalResetPoseProvider = null;
            KenyaRealWorldDriveController.ExternalIsOffRoadProvider = null;
            KenyaBussidGarageUI.OnExternalGarageToggled = null;
            KenyaBussidGarageUI.OnExternalFleetCycle = null;
        }

        public void SetHudVisible(bool visible)
        {
            if (hudCanvas != null) hudCanvas.enabled = visible;
        }

        public void CycleFleetOffset(int delta)
        {
            var cur = ActiveVehicle;
            Vector3 pos = cur != null ? cur.transform.position + Vector3.up * 0.25f : new Vector3(0f, 0.55f, 0f);
            float yaw = cur != null ? cur.transform.eulerAngles.y : 315f;
            ActivateVehicle(ActiveVehicleIndex + delta, pos, yaw);
        }

        private static void OptimizeBorderShadows(GameObject root, bool disableAllShadows)
        {
            if (root == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (disableAllShadows || r.bounds.size.magnitude < 5.5f)
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void Start()
        {
            solidSprite = CreateSolidSprite();
            arrowSprite = CreateArrowSprite();

            // Cache natural border canopy/savannah roots for smooth distance visibility optimization!
            karuraCanopyRoot = GameObject.Find("KaruraForestReserve_Canopy");
            parkSavannahRoot = GameObject.Find("NairobiNationalPark_Savannah");
            OptimizeBorderShadows(karuraCanopyRoot, disableAllShadows: false);
            OptimizeBorderShadows(parkSavannahRoot, disableAllShadows: true);

            // Activate coach 0 at default Sector 1 CBD Uhuru Highway Lower Tier underneath Nairobi Expressway
            var startPreset = Layout.jumpPresets.Count > 0 ? Layout.jumpPresets[0] : null;
            Vector3 spawnPos = startPreset != null ? startPreset.position : new Vector3(0f, 0.55f, 0f);
            float spawnYaw = startPreset != null ? startPreset.yawDeg : 315f;
            ActivateVehicle(0, spawnPos, spawnYaw, startPreset != null && startPreset.isElevated);

            BuildHud();
            BuildFullNairobiMapOverlay();
            ShowToast("NAIROBI AAA METRO SIM • [M] GPS MAP • [F2] ETS2 MIRRORS • [G] 3D GARAGE • [J] SACCO HQ • [F6] EXPRESSWAY • [T] DAY/NIGHT");
        }

        private void Update()
        {
            if (Layout == null) return;

            if (WasKeyPressed(KeyCode.M)) ToggleFullMap();
            if (IsFullMapOpen && WasKeyPressed(KeyCode.Escape)) ToggleFullMap(forceState: false);
            if (!IsFullMapOpen)
            {
                if (WasKeyPressed(KeyCode.Tab)) ToggleJumpDrawer();
                if (WasKeyPressed(KeyCode.F1)) ToggleControlsDrawer();
                if (WasKeyPressed(KeyCode.B)) CycleNextCoach();
                if (WasKeyPressed(KeyCode.F6)) ToggleExpresswayTierInstant();
            }

            var veh = ActiveVehicle;
            if (veh != null)
            {
                // Safety net: if vehicle ever drops far below local Nairobi terrain, recover cleanly to nearest road
                if (fallRecoveryCooldown > 0f) fallRecoveryCooldown -= Time.deltaTime;
                float localBaseH = NairobiHubLayoutData.SampleNairobiBaseElevation(veh.transform.position.x, veh.transform.position.z);
                if (veh.transform.position.y < localBaseH - 7.5f && fallRecoveryCooldown <= 0f)
                {
                    fallRecoveryCooldown = 2.0f;
                    if (Layout.FindNearestRoadPose(veh.transform.position, out Vector3 rPos, out Quaternion rRot))
                    {
                        veh.ResetToPose(rPos, rRot);
                        streetCamera?.SnapToTarget();
                        ShowToast("RECOVERED ONTO NEAREST NAIROBI CARRIAGEWAY");
                    }
                }

                // Update live Nairobi Area / Neighbourhood, Street/Roundabout Name, Active Lane & Highland Grade at 4 Hz!
                if (Time.time >= nextContextPoll)
                {
                    nextContextPoll = Time.time + 0.25f;
                    var ctx = Layout.QueryDetailedNavigationContext(veh.transform.position, veh.transform.forward);
                    var corr = Layout.GetCorridorTypeAt(veh.transform.position, ctx.roadName, ctx.onElevatedTier);
                    var (badgeTxt, badgeCol) = NairobiHubEconomyManager.GetCorridorBadge(corr);

                    string gradeTag = ctx.gradePct > 1.3f
                        ? $"  •  <color=#FFD447>▲ +{ctx.gradePct:0.0}% CLIMB</color>"
                        : (ctx.gradePct < -1.3f ? $"  •  <color=#6CE0FF>▼ {ctx.gradePct:0.0}% DESCENT</color>" : "  •  LEVEL");
                    if (sectorBannerText != null)
                        sectorBannerText.text = $"{ctx.areaName}   |   {ctx.altitudeASL:N0}m ASL{gradeTag}";
                    if (corridorTierText != null)
                        corridorTierText.text = $"<color={badgeCol}><b>[{badgeTxt}]</b></color>  •  {ctx.roadName.ToUpperInvariant()}  •  <color=#78F5B2><b>{ctx.laneName}</b></color>";

                    var econ = NairobiHubEconomyManager.Instance;
                    KenyaRealWorldDriveController.SetPlaceLabels(
                        ctx.areaName,
                        econ?.TargetTerminal != null ? econ.TargetTerminal.shortLabel : (ctx.onElevatedTier ? "EXPRESSWAY" : "CBD HUB"));

                    // Smooth distance visibility for far natural border tree clusters (zero GPU waste when 1.5+ km away!)
                    float pz = veh.transform.position.z;
                    if (karuraCanopyRoot != null)
                    {
                        bool showKarura = pz > 300f;
                        if (karuraCanopyRoot.activeSelf != showKarura) karuraCanopyRoot.SetActive(showKarura);
                    }
                    if (parkSavannahRoot != null)
                    {
                        bool showPark = pz < 350f;
                        if (parkSavannahRoot.activeSelf != showPark) parkSavannahRoot.SetActive(showPark);
                    }
                }

                // Live Nairobi National Park Wildlife Crossing Hazard Alert Banner
                if (hazardBg != null)
                {
                    string hAlert = NairobiWildlifeHazardManager.Instance != null ? NairobiWildlifeHazardManager.Instance.ActiveHazardAlert : "";
                    bool showHazard = !string.IsNullOrEmpty(hAlert);
                    if (hazardBg.gameObject.activeSelf != showHazard) hazardBg.gameObject.SetActive(showHazard);
                    if (showHazard && hazardText != null)
                    {
                        hazardText.text = hAlert;
                        float pulse = 0.78f + 0.20f * Mathf.Sin(Time.time * 7.5f);
                        hazardBg.color = new Color(0.68f * pulse, 0.28f * pulse, 0.04f, 0.94f);
                    }
                }

                // Live District Terminal Boarding / Alighting Prompt Banner
                var economy = NairobiHubEconomyManager.Instance;
                if (terminalPromptBg != null)
                {
                    string tPrompt = economy != null ? economy.TerminalPrompt : "";
                    bool showTerm = !string.IsNullOrEmpty(tPrompt);
                    if (terminalPromptBg.gameObject.activeSelf != showTerm) terminalPromptBg.gameObject.SetActive(showTerm);
                    if (showTerm && terminalPromptText != null)
                    {
                        terminalPromptText.text = tPrompt;
                    }
                }

                // Live Top-Left Career Economy & Route Contract Card
                if (economy != null)
                {
                    if (economyWalletText != null)
                    {
                        economyWalletText.text = $"<color=#4CFF96><b>KSh {economy.WalletKsh:N0}</b></color>   |   PAX: <color=#FFD447><b>{economy.PassengersOnboard}/{NairobiHubEconomyManager.MaxPassengers}</b></color>   |   TRIPS: {economy.CompletedTrips}";
                    }
                    if (economyRouteText != null && economy.TargetTerminal != null)
                    {
                        float km = economy.DistanceToTargetMeters / 1000f;
                        int est = economy.EstimateContractPayout(economy.TargetTerminal);
                        economyRouteText.text = $"NEXT HUB: <color=#4CE8FF><b>{economy.TargetTerminal.shortLabel}</b></color> ({km:0.00} km)  •  FARE KSh {est:N0}";
                    }
                    if (radarTargetRing != null && economy.TargetTerminal != null)
                    {
                        float half = GetRadarHalfExtent(Layout);
                        float tx = Mathf.Clamp(economy.TargetTerminal.position.x / half, -0.96f, 0.96f);
                        float tz = Mathf.Clamp(economy.TargetTerminal.position.z / half, -0.96f, 0.96f);
                        radarTargetRing.anchoredPosition = new Vector2(tx * 102f, tz * 102f);
                        float s = 1.0f + 0.22f * Mathf.Sin(Time.time * 5.5f);
                        radarTargetRing.localScale = new Vector3(s, s, 1f);
                    }
                }

                UpdateHudLive(veh);
            }

            if (toastTimer > 0f)
            {
                toastTimer -= Time.deltaTime;
                if (toastTimer <= 0f && toastBg != null) toastBg.gameObject.SetActive(false);
            }
        }

        private static Vector3 SnapPoseToActualTarmac(Vector3 desiredPos, bool preferElevated)
        {
            // Raycast downward from high above desiredPos and strictly separate ground streets vs elevated Expressway/flyovers!
            float baseH = NairobiHubLayoutData.SampleNairobiBaseElevation(desiredPos.x, desiredPos.z);
            Vector3 origin = new Vector3(desiredPos.x, Mathf.Max(desiredPos.y + 8f, baseH + 22f), desiredPos.z);
            var hits = Physics.RaycastAll(origin, Vector3.down, 36f, ~0, QueryTriggerInteraction.Ignore);

            float bestScore = float.MaxValue;
            float bestY = desiredPos.y;
            bool foundStrict = false;
            float fallbackDist = float.MaxValue;
            float fallbackY = desiredPos.y;
            bool foundFallback = false;

            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                string cn = col.name;
                bool isGroundRoad = cn.Contains("GroundRoads") || cn.Contains("Runways");
                bool isExpDeck = cn.Contains("ExpresswayDeck");
                if (!isGroundRoad && !isExpDeck) continue;

                float hitY = hits[i].point.y;
                float aboveBase = hitY - baseH;

                // Track fallback closest to desiredPos in case no strict match exists at exact XZ
                float dRaw = Mathf.Abs(hitY - (desiredPos.y - 0.52f));
                if (!foundFallback || dRaw < fallbackDist)
                {
                    foundFallback = true;
                    fallbackDist = dRaw;
                    fallbackY = hitY + 0.52f;
                }

                if (preferElevated)
                {
                    if (!isExpDeck && aboveBase < 4.5f) continue;
                    // Prefer highest Expressway deck when jumping to elevated tier
                    float sc = (isExpDeck ? 0f : 5f) - hitY * 0.25f + Mathf.Abs(hitY - (desiredPos.y - 0.52f)) * 0.5f;
                    if (!foundStrict || sc < bestScore)
                    {
                        foundStrict = true;
                        bestScore = sc;
                        bestY = hitY + 0.52f;
                    }
                }
                else
                {
                    // Ground presets strictly reject overhead Expressway decks & high crossing flyovers (> +3.0m above terrain)!
                    if (isExpDeck || aboveBase > 3.0f) continue;
                    float sc = Mathf.Abs(hitY - (baseH + 0.35f));
                    if (!foundStrict || sc < bestScore)
                    {
                        foundStrict = true;
                        bestScore = sc;
                        bestY = hitY + 0.52f;
                    }
                }
            }
            return new Vector3(desiredPos.x, foundStrict ? bestY : (foundFallback ? fallbackY : desiredPos.y), desiredPos.z);
        }

        public void ActivateVehicle(int index, Vector3 worldPos, float yawDeg, bool? preferElevated = null)
        {
            if (fleet == null || fleet.Length == 0) return;
            ActiveVehicleIndex = ((index % fleet.Length) + fleet.Length) % fleet.Length;
            float baseH = NairobiHubLayoutData.SampleNairobiBaseElevation(worldPos.x, worldPos.z);
            bool wantElev = preferElevated ?? ((worldPos.y - baseH) > 4.2f);
            Vector3 safePos = SnapPoseToActualTarmac(worldPos, wantElev);

            for (int i = 0; i < fleet.Length; i++)
            {
                if (fleet[i] == null) continue;
                bool active = i == ActiveVehicleIndex;
                fleet[i].gameObject.SetActive(active);
                if (active)
                {
                    fleet[i].ResetToPose(safePos, Quaternion.Euler(0f, yawDeg, 0f));
                }
            }

            if (streetCamera != null && ActiveVehicle != null)
            {
                streetCamera.SetTarget(ActiveVehicle);
                streetCamera.SnapToTarget();
            }
        }

        public void JumpToPreset(int presetIndex)
        {
            if (Layout == null || presetIndex < 0 || presetIndex >= Layout.jumpPresets.Count) return;
            var preset = Layout.jumpPresets[presetIndex];
            var veh = ActiveVehicle;
            if (veh == null) return;

            Vector3 safePos = SnapPoseToActualTarmac(preset.position, preset.isElevated);
            veh.ResetToPose(safePos, Quaternion.Euler(0f, preset.yawDeg, 0f));
            streetCamera?.SnapToTarget();
            KenyaStreetAudio.Instance?.PlayUiClick();
            ShowToast($"JUMPED TO {preset.label} — {preset.subtitle.ToUpperInvariant()}");
        }

        public void ToggleJumpDrawer()
        {
            if (jumpDrawerGo == null) return;
            bool next = !jumpDrawerGo.activeSelf;
            jumpDrawerGo.SetActive(next);
            if (btnJumpDrawerTxt != null) btnJumpDrawerTxt.text = next ? "HIDE LOCATIONS [TAB]" : "LOCATIONS [TAB]";
        }

        public void ToggleControlsDrawer()
        {
            if (controlsDrawerGo == null) return;
            bool next = !controlsDrawerGo.activeSelf;
            controlsDrawerGo.SetActive(next);
            if (btnCtrlDrawerTxt != null) btnCtrlDrawerTxt.text = next ? "HIDE CONTROLS [F1]" : "CONTROLS [F1]";
        }

        public void ToggleExpresswayTierInstant()
        {
            var veh = ActiveVehicle;
            if (veh == null) return;
            float baseGroundY = NairobiHubLayoutData.SampleGroundRoadY(veh.transform.position.x, veh.transform.position.z);
            bool onUpper = (veh.transform.position.y - baseGroundY) > 4.2f;
            JumpToPreset(onUpper ? 0 : 1);
        }

        public void CycleNextCoach()
        {
            var cur = ActiveVehicle;
            Vector3 pos = cur != null ? cur.transform.position + Vector3.up * 0.4f : new Vector3(0f, 0.55f, 0f);
            float yaw = cur != null ? cur.transform.eulerAngles.y : 315f;
            ActivateVehicle(ActiveVehicleIndex + 1, pos, yaw);
            if (ActiveVehicle != null)
                ShowToast($"ACTIVE COACH: {ActiveVehicle.displayName.ToUpperInvariant()}");
        }

        public void ShowToast(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (toastText != null) toastText.text = message;
            if (toastBg != null) toastBg.gameObject.SetActive(true);
            toastTimer = 4.2f;
        }

        // =====================================================================
        // CLEAN PHASE 1 NAIROBI METRO HUD + HUB-AND-SPOKE MINI-RADAR
        // =====================================================================
        private void BuildHud()
        {
            var canvasGo = new GameObject("NairobiHubHUDCanvas");
            hudCanvas = canvasGo.AddComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.sortingOrder = 25;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            if (FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<UnityEngine.EventSystems.EventSystem>();
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
#endif
            }

            // 1) TOP-CENTER LIVE NAIROBI AREA, ALTITUDE/GRADE & STREET + LANE BANNER!
            var topCard = CreatePanel(canvasGo.transform, "SectorBanner",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(900f, 64f),
                new Color(0.05f, 0.08f, 0.13f, 0.88f));
            topCard.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            sectorBannerText = CreateText(topCard.transform, "SectorTitle",
                "NAIROBI CBD • KICC / KENYATTA AVE   |   1,655m ASL  •  LEVEL", 16.5f, FontStyles.Bold, new Color(0.95f, 0.97f, 1f),
                new Vector2(0f, 14f), new Vector2(870f, 26f), TextAlignmentOptions.Center);
            corridorTierText = CreateText(topCard.transform, "CorridorTier",
                "<color=#4CE8FF><b>LOWER GROUND TIER</b></color>  •  UHURU HIGHWAY  •  <color=#78F5B2><b>MIDDLE LANE</b></color>", 13f, FontStyles.Normal, new Color(0.84f, 0.90f, 0.96f),
                new Vector2(0f, -14f), new Vector2(870f, 24f), TextAlignmentOptions.Center);

            // 2) TOAST & WILDLIFE HAZARD BANNERS
            toastBg = CreatePanel(canvasGo.transform, "ToastBanner",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(820f, 34f),
                new Color(0.04f, 0.22f, 0.14f, 0.92f)).GetComponent<Image>();
            toastBg.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            toastText = CreateText(toastBg.transform, "ToastText", "", 13f, FontStyles.Bold, Color.white,
                Vector2.zero, new Vector2(790f, 28f), TextAlignmentOptions.Center);
            toastBg.gameObject.SetActive(false);

            hazardBg = CreatePanel(canvasGo.transform, "WildlifeHazardBanner",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -118f), new Vector2(860f, 38f),
                new Color(0.66f, 0.26f, 0.04f, 0.94f)).GetComponent<Image>();
            hazardBg.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            hazardText = CreateText(hazardBg.transform, "HazardText", "", 13.5f, FontStyles.Bold, new Color(1f, 0.96f, 0.72f),
                Vector2.zero, new Vector2(830f, 30f), TextAlignmentOptions.Center);
            hazardBg.gameObject.SetActive(false);

            // 2B) DISTRICT TERMINAL BOARDING PROMPT BANNER (bottom-center cleanly above jump strip!)
            terminalPromptBg = CreatePanel(canvasGo.transform, "TerminalPromptBanner",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 114f), new Vector2(860f, 40f),
                new Color(0.05f, 0.34f, 0.22f, 0.94f)).GetComponent<Image>();
            terminalPromptBg.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            terminalPromptText = CreateText(terminalPromptBg.transform, "TerminalPromptText", "", 13.5f, FontStyles.Bold, Color.white,
                Vector2.zero, new Vector2(830f, 32f), TextAlignmentOptions.Center);
            terminalPromptBg.gameObject.SetActive(false);

            // 2C) TOP-LEFT CAREER WALLET, PASSENGERS & ACTIVE ROUTE CONTRACT CARD
            var econCard = CreatePanel(canvasGo.transform, "EconomyContractCard",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -10f), new Vector2(410f, 76f),
                new Color(0.05f, 0.08f, 0.13f, 0.86f));
            econCard.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            economyWalletText = CreateText(econCard.transform, "WalletTxt",
                "<color=#4CFF96><b>KSh 5,000</b></color>   |   PAX: <color=#FFD447><b>24/44</b></color>   |   TRIPS: 0",
                13.5f, FontStyles.Normal, Color.white, new Vector2(0f, 16f), new Vector2(390f, 24f), TextAlignmentOptions.Left);
            economyRouteText = CreateText(econCard.transform, "RouteTxt",
                "NEXT HUB: <color=#4CE8FF><b>WESTLANDS HUB</b></color> (1.20 km)  •  FARE KSh 2,420",
                12f, FontStyles.Normal, new Color(0.86f, 0.91f, 0.97f), new Vector2(0f, -14f), new Vector2(280f, 24f), TextAlignmentOptions.Left);
            economyRouteText.rectTransform.anchoredPosition = new Vector2(-54f, -14f);
            CreateCornerButton(econCard.transform, "NEXT [N]", new Vector2(316f, 10f), new Vector2(84f, 24f),
                new Color(0.12f, 0.34f, 0.56f, 0.95f), () => NairobiHubEconomyManager.Instance?.CycleNextTargetTerminal());

            // 2D) ETS2 LIVE TURN-BY-TURN GPS NAVIGATION BAR (directly below Wallet card!)
            var gpsBar = CreatePanel(canvasGo.transform, "Ets2GpsNavBar",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -92f), new Vector2(410f, 32f),
                new Color(0.04f, 0.22f, 0.16f, 0.92f));
            gpsBar.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            gpsTurnText = CreateText(gpsBar.transform, "GpsTurnTxt",
                "GPS ROUTE >> FOLLOW GREEN PATH TO TARGET HUB", 11f, FontStyles.Bold,
                new Color(0.45f, 1f, 0.72f), Vector2.zero, new Vector2(394f, 24f), TextAlignmentOptions.Left);
            gpsTurnText.textWrappingMode = TextWrappingModes.NoWrap;

            // 3) BOTTOM-LEFT HUB-AND-SPOKE MINI-RADAR + QUICK SECTOR JUMP STRIP
            var radarCard = CreatePanel(canvasGo.transform, "NairobiRadarCard",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 16f), new Vector2(236f, 268f),
                new Color(0.05f, 0.08f, 0.13f, 0.86f));
            radarCard.GetComponent<RectTransform>().pivot = new Vector2(0f, 0f);
            CreateText(radarCard.transform, "RadarHdr", "NAIROBI 5-SECTOR HUB RADAR", 11.5f, FontStyles.Bold,
                new Color(0.32f, 0.88f, 1f), new Vector2(0f, 118f), new Vector2(220f, 20f), TextAlignmentOptions.Center);

            radarTex = BakeHubRadarTexture(Layout, 512);
            radarBasePixels = radarTex.GetPixels32();
            var mapGo = new GameObject("RadarMap");
            mapGo.transform.SetParent(radarCard.transform, false);
            var mapRt = mapGo.AddComponent<RectTransform>();
            mapRt.anchoredPosition = new Vector2(0f, -8f);
            mapRt.sizeDelta = new Vector2(214f, 214f);
            radarMapImage = mapGo.AddComponent<Image>();
            radarMapImage.sprite = Sprite.Create(radarTex, new Rect(0, 0, radarTex.width, radarTex.height), new Vector2(0.5f, 0.5f));

            var arrowGo = new GameObject("PlayerArrow");
            arrowGo.transform.SetParent(mapGo.transform, false);
            radarPlayerArrow = arrowGo.AddComponent<RectTransform>();
            radarPlayerArrow.sizeDelta = new Vector2(18f, 18f);
            var arrowImg = arrowGo.AddComponent<Image>();
            arrowImg.sprite = arrowSprite;
            arrowImg.color = new Color(0.18f, 1f, 0.42f);

            var tgtGo = new GameObject("TargetHubMarker");
            tgtGo.transform.SetParent(mapGo.transform, false);
            radarTargetRing = tgtGo.AddComponent<RectTransform>();
            radarTargetRing.sizeDelta = new Vector2(14f, 14f);
            var tgtImg = tgtGo.AddComponent<Image>();
            tgtImg.sprite = CreateRingSprite();
            tgtImg.color = new Color(1f, 0.86f, 0.16f);

            // Sleek Compact Toggle Bar beside Radar (keeps 90%+ of viewport wide-open ETS2 style; [TAB] opens full jump drawer!)
            var jumpToggleBar = CreatePanel(canvasGo.transform, "QuickActionStrip",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(262f, 16f), new Vector2(444f, 40f),
                new Color(0.05f, 0.08f, 0.13f, 0.84f));
            jumpToggleBar.GetComponent<RectTransform>().pivot = new Vector2(0f, 0f);
            (_, btnJumpDrawerTxt) = CreateToggleBtn(jumpToggleBar.transform, "LOCATIONS [TAB]", new Vector2(6f, 6f), ToggleJumpDrawer);
            CreateCornerButton(jumpToggleBar.transform, "EXPRESSWAY [F6]", new Vector2(126f, 6f), new Vector2(126f, 28f),
                new Color(0.10f, 0.36f, 0.66f, 0.95f), () => JumpToPreset(1));
            CreateCornerButton(jumpToggleBar.transform, "MAP [M]", new Vector2(258f, 6f), new Vector2(88f, 28f),
                new Color(0.07f, 0.46f, 0.40f, 0.96f), () => ToggleFullMap());
            CreateCornerButton(jumpToggleBar.transform, "CAM [C]", new Vector2(352f, 6f), new Vector2(86f, 28f),
                new Color(0.16f, 0.22f, 0.32f, 0.94f), () => streetCamera?.CycleMode());

            // Collapsible Quick Location Drawer (opens cleanly above quick bar on [TAB]!)
            var jumpBar = CreatePanel(canvasGo.transform, "SectorJumpBar",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(262f, 62f), new Vector2(656f, 82f),
                new Color(0.05f, 0.08f, 0.13f, 0.90f));
            jumpBar.GetComponent<RectTransform>().pivot = new Vector2(0f, 0f);
            jumpDrawerGo = jumpBar;
            string[] shortLabels = { "KENYATTA CBD", "EXPRESSWAY", "MOI / RAILWAYS", "WESTLANDS GTC", "UPPER HILL", "JKIA / MOMBASA", "MUSEUM HILL", "WILSON / LANGATA", "METRO MAP [M]" };
            for (int i = 0; i < shortLabels.Length; i++)
            {
                int idx = i;
                int row = i < 5 ? 0 : 1;
                int col = i < 5 ? i : (i - 5);
                float bx = 8f + col * 129f;
                float by = row == 0 ? 44f : 8f;
                Color bgCol = idx == 1 ? new Color(0.12f, 0.34f, 0.68f, 0.95f)
                            : (idx == 8 ? new Color(0.08f, 0.48f, 0.42f, 0.96f)
                                        : new Color(0.14f, 0.18f, 0.26f, 0.94f));
                CreateCornerButton(jumpBar.transform, shortLabels[i], new Vector2(bx, by), new Vector2(123f, 30f), bgCol, () =>
                {
                    if (idx < 8) JumpToPreset(idx);
                    else ToggleFullMap();
                });
            }
            jumpDrawerGo.SetActive(false);

            // 4) BOTTOM-RIGHT SLEEK ETS2 SPEEDOMETER + COLLAPSIBLE CONTROLS DRAWER ([F1])
            var speedCard = CreatePanel(canvasGo.transform, "SpeedCard",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 16f), new Vector2(264f, 134f),
                new Color(0.05f, 0.08f, 0.13f, 0.88f));
            speedCard.GetComponent<RectTransform>().pivot = new Vector2(1f, 0f);

            speedText = CreateText(speedCard.transform, "SpeedVal", "0", 48f, FontStyles.Bold, Color.white,
                new Vector2(-46f, 22f), new Vector2(140f, 56f), TextAlignmentOptions.Right);
            CreateText(speedCard.transform, "SpeedUnit", "KM/H", 13f, FontStyles.Bold, new Color(0.45f, 0.85f, 1f),
                new Vector2(58f, 12f), new Vector2(64f, 24f), TextAlignmentOptions.Left);
            gearText = CreateText(speedCard.transform, "GearVal", "D1 • AUTO", 16.5f, FontStyles.Bold, new Color(1f, 0.84f, 0.28f),
                new Vector2(0f, -20f), new Vector2(240f, 26f), TextAlignmentOptions.Center);
            coachInfoText = CreateText(speedCard.transform, "CoachInfo", "SCANIA MF 1200  •  FUEL 88%  •  8.6 BAR", 10.5f, FontStyles.Normal,
                new Color(0.76f, 0.82f, 0.90f), new Vector2(0f, -46f), new Vector2(252f, 20f), TextAlignmentOptions.Center);
            coachInfoText.textWrappingMode = TextWrappingModes.NoWrap;

            var ctrlTogglePill = CreatePanel(canvasGo.transform, "ControlsToggleBar",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 156f), new Vector2(264f, 38f),
                new Color(0.05f, 0.08f, 0.13f, 0.84f));
            ctrlTogglePill.GetComponent<RectTransform>().pivot = new Vector2(1f, 0f);
            (_, btnCtrlDrawerTxt) = CreateToggleBtn(ctrlTogglePill.transform, "CONTROLS [F1]", new Vector2(6f, 5f), ToggleControlsDrawer);
            CreateCornerButton(ctrlTogglePill.transform, "MIRROR [F2]", new Vector2(130f, 5f), new Vector2(128f, 28f),
                new Color(0.14f, 0.22f, 0.34f, 0.94f), () => NairobiAaaMirrorsHud.Instance?.ToggleMirrors());

            // Collapsible Full Bus Switchboard Drawer (opens above toggle bar on [F1]!)
            var sideCard = CreatePanel(canvasGo.transform, "BusControlsCard",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 200f), new Vector2(264f, 254f),
                new Color(0.05f, 0.08f, 0.13f, 0.90f));
            sideCard.GetComponent<RectTransform>().pivot = new Vector2(1f, 0f);
            controlsDrawerGo = sideCard;

            CreateCornerButton(sideCard.transform, "SACCO [J]", new Vector2(8f, 216f), new Vector2(120f, 30f),
                new Color(0.08f, 0.48f, 0.30f, 0.96f), () => NairobiSaccoCareerManager.Instance?.TogglePanel());
            (_, btnMirrorTxt) = CreateToggleBtn(sideCard.transform, "MIRROR [F2]", new Vector2(136f, 216f), () => NairobiAaaMirrorsHud.Instance?.ToggleMirrors());

            CreateCornerButton(sideCard.transform, "GARAGE [G]", new Vector2(8f, 180f), new Vector2(120f, 30f),
                new Color(0.76f, 0.44f, 0.06f, 0.96f), () => KenyaBussidGarageUI.Instance?.OpenGarage(false));
            CreateCornerButton(sideCard.transform, "TIME [T]", new Vector2(136f, 180f), new Vector2(120f, 30f),
                new Color(0.18f, 0.28f, 0.46f, 0.96f), () => KenyaTimeOfDay.Instance?.CyclePreset());
            (_, btnRadioTxt) = CreateToggleBtn(sideCard.transform, "RADIO [F7]", new Vector2(8f, 146f), () => KenyaBusMusicPlayer.Instance?.CycleGenre());
            CreateCornerButton(sideCard.transform, "MAP [M]", new Vector2(136f, 146f), new Vector2(120f, 28f),
                new Color(0.08f, 0.48f, 0.42f, 0.96f), () => ToggleFullMap());

            (btnLightsImg, btnLightsTxt) = CreateToggleBtn(sideCard.transform, "LIGHTS [L]", new Vector2(8f, 110f), () => ActiveVehicle?.CycleHeadlights());
            (btnWiperImg, btnWiperTxt)   = CreateToggleBtn(sideCard.transform, "WIPER [K]", new Vector2(136f, 110f), () =>
            {
                var dw = ActiveVehicle != null ? ActiveVehicle.GetComponent<KenyaVehicleDoorAndWipers>() : null;
                if (dw != null) dw.SetWipers(!dw.WipersOn);
            });
            (btnDoorImg, btnDoorTxt)     = CreateToggleBtn(sideCard.transform, "DOOR [O]", new Vector2(8f, 76f), () =>
            {
                var dw = ActiveVehicle != null ? ActiveVehicle.GetComponent<KenyaVehicleDoorAndWipers>() : null;
                if (dw != null) dw.SetDoorOpen(!dw.DoorOpen);
            });
            (btnHazImg, _)               = CreateToggleBtn(sideCard.transform, "HAZARDS", new Vector2(136f, 76f), () => ActiveVehicle?.ToggleHazards());
            (btnParkImg, btnParkTxt)     = CreateToggleBtn(sideCard.transform, "PARK [P]", new Vector2(8f, 42f), () => ActiveVehicle?.ToggleParkingBrake());
            (btnTransImg, btnTransTxt)   = CreateToggleBtn(sideCard.transform, "AUTO", new Vector2(136f, 42f), () => ActiveVehicle?.ToggleTransmissionMode());
            (btnRainImg, btnRainTxt)     = CreateToggleBtn(sideCard.transform, "SKY [F8]", new Vector2(8f, 8f), () =>
            {
                KenyaWeatherSystem.Instance?.CycleWeatherPhase(showToast: true);
            });
            CreateToggleBtn(sideCard.transform, "CAM [C]", new Vector2(136f, 8f), () => streetCamera?.CycleMode());
            controlsDrawerGo.SetActive(false);
        }

        private void UpdateHudLive(KenyaStreetVehicle veh)
        {
            if (speedText != null) speedText.text = Mathf.RoundToInt(veh.SpeedKmh).ToString();
            if (gearText != null) gearText.text = $"{veh.GearLabel}  •  {veh.TransmissionLabel}";
            if (coachInfoText != null)
            {
                string clock = KenyaTimeOfDay.Instance != null ? KenyaTimeOfDay.Instance.FormattedClock24 : "10:30";
                coachInfoText.text = $"{veh.displayName}  •  {clock}  •  {veh.FuelPercent:0}%  •  {veh.AirPressureBar:0.0}B";
            }

            if (radarPlayerArrow != null)
            {
                float half = GetRadarHalfExtent(Layout);
                float nx = Mathf.Clamp(veh.transform.position.x / half, -0.96f, 0.96f);
                float nz = Mathf.Clamp(veh.transform.position.z / half, -0.96f, 0.96f);
                radarPlayerArrow.anchoredPosition = new Vector2(nx * 102f, nz * 102f);
                radarPlayerArrow.localRotation = Quaternion.Euler(0f, 0f, -veh.transform.eulerAngles.y);
                if (fullMapPlayerArrow != null)
                {
                    fullMapPlayerArrow.anchoredPosition = new Vector2(nx * 365f, nz * 365f);
                    fullMapPlayerArrow.localRotation = Quaternion.Euler(0f, 0f, -veh.transform.eulerAngles.y);
                }
            }
            var eco = NairobiHubEconomyManager.Instance;
            if (fullMapTargetRing != null && eco?.TargetTerminal != null)
            {
                float half = GetRadarHalfExtent(Layout);
                float tx = Mathf.Clamp(eco.TargetTerminal.position.x / half, -0.96f, 0.96f);
                float tz = Mathf.Clamp(eco.TargetTerminal.position.z / half, -0.96f, 0.96f);
                fullMapTargetRing.anchoredPosition = new Vector2(tx * 365f, tz * 365f);
            }
            if (btnRadioTxt != null && KenyaBusMusicPlayer.Instance != null)
            {
                btnRadioTxt.text = $"RADIO: {KenyaBusMusicPlayer.Instance.CurrentGenreLabel}";
            }
            if (btnMirrorTxt != null && NairobiAaaMirrorsHud.Instance != null)
            {
                btnMirrorTxt.text = NairobiAaaMirrorsHud.Instance.MirrorsEnabled ? "MIRROR: ON" : "MIRROR [F2]";
            }

            // Live ETS2 Spline-Following Turn-by-Turn GPS Bar + Live Route Ribbon painted onto BOTH Mini-Radar & Full Map!
            var gps = NairobiAaaGpsAndEventsManager.Instance;
            if (gps != null)
            {
                if (gpsTurnText != null) gpsTurnText.text = gps.LiveNavInstruction;
                if (gps.RouteVersion != lastRenderedGpsVersion && radarTex != null && radarBasePixels != null)
                {
                    lastRenderedGpsVersion = gps.RouteVersion;
                    RedrawGpsRouteOnRadar(gps.CurrentRoutePoints);
                }
            }

            SetToggleVisual(btnLightsImg, btnLightsTxt, veh.HeadlightsOn, $"LGT: {veh.HeadlightModeLabel}");
            var dw = veh.GetComponent<KenyaVehicleDoorAndWipers>();
            SetToggleVisual(btnWiperImg, btnWiperTxt, dw != null && dw.WipersOn, dw != null && dw.WipersOn ? "WIPER: ON" : "WIPER [K]");
            SetToggleVisual(btnDoorImg, btnDoorTxt, dw != null && dw.DoorOpen, dw != null && dw.DoorOpen ? "DOOR: OPEN" : "DOOR [O]");
            SetToggleVisual(btnHazImg, null, veh.HazardsOn, "HAZARDS");
            SetToggleVisual(btnParkImg, btnParkTxt, veh.ParkingBrakeOn, veh.ParkingBrakeOn ? "P-BRAKE ON" : "PARK [P]");
            SetToggleVisual(btnTransImg, btnTransTxt, veh.IsManualTransmission, veh.TransmissionLabel);
            var ws = KenyaWeatherSystem.Instance;
            bool wxActive = ws != null && ws.CurrentPhase != KenyaWeatherSystem.WeatherPhase.ClearSunny;
            string wxLbl = ws != null ? $"SKY: {ws.PhaseLabel}" : "SKY [F8]";
            SetToggleVisual(btnRainImg, btnRainTxt, wxActive, wxLbl);
        }

        public void ToggleFullMap(bool? forceState = null)
        {
            if (fullMapOverlay == null) return;
            bool next = forceState ?? !fullMapOverlay.activeSelf;
            if (next) fullMapOverlay.transform.SetAsLastSibling();
            fullMapOverlay.SetActive(next);
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            KenyaStreetAudio.Instance?.PlayUiClick();
        }

        private void BuildFullNairobiMapOverlay()
        {
            if (hudCanvas == null || radarTex == null) return;
            fullMapOverlay = CreatePanel(hudCanvas.transform, "FullNairobiMetroMapOverlay",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.03f, 0.05f, 0.09f, 0.985f));
            var ort = fullMapOverlay.GetComponent<RectTransform>();
            ort.offsetMin = Vector2.zero; ort.offsetMax = Vector2.zero;

            CreateText(fullMapOverlay.transform, "MapTitle",
                "NAIROBI 5-SECTOR HUB-AND-SPOKE METRO MAP & ROUTE PLANNER  •  PRESS [M] OR [ESC] TO DRIVE",
                22f, FontStyles.Bold, new Color(0.32f, 0.90f, 1f), new Vector2(0f, 472f), new Vector2(1480f, 38f), TextAlignmentOptions.Center);

            // Left crisp 780 x 780 Vector Metro Map with Floating Sector Labels & Legend!
            var mapFrame = CreatePanel(fullMapOverlay.transform, "BigMapFrame",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-280f, -12f), new Vector2(780f, 780f),
                new Color(0.08f, 0.14f, 0.22f, 1f));
            var bigImgGo = new GameObject("BigMapImg");
            bigImgGo.transform.SetParent(mapFrame.transform, false);
            var bigRt = bigImgGo.AddComponent<RectTransform>();
            bigRt.sizeDelta = new Vector2(760f, 760f);
            var bigImg = bigImgGo.AddComponent<Image>();
            bigImg.sprite = radarMapImage.sprite;

            // Crisp on-map sector & complete Nairobi estate callouts for immediate spatial orientation!
            CreateText(bigImgGo.transform, "LblKarura", "KARURA FOREST CANOPY (NORTH)", 12.5f, FontStyles.Bold, new Color(0.58f, 0.96f, 0.58f), new Vector2(0f, 344f), new Vector2(360f, 22f), TextAlignmentOptions.Center);
            CreateText(bigImgGo.transform, "LblGigiri", "GIGIRI / UN HQ / RUNDA", 10.5f, FontStyles.Bold, new Color(0.76f, 0.92f, 1f), new Vector2(-15f, 200f), new Vector2(180f, 18f), TextAlignmentOptions.Center);
            CreateText(bigImgGo.transform, "LblWestlands", "S3 WESTLANDS", 12f, FontStyles.Bold, new Color(0.55f, 0.92f, 1f), new Vector2(-215f, 195f), new Vector2(160f, 20f), TextAlignmentOptions.Center);
            CreateText(bigImgGo.transform, "LblThika", "S4 THIKA / KASARANI", 12f, FontStyles.Bold, new Color(1f, 0.82f, 0.36f), new Vector2(215f, 215f), new Vector2(190f, 20f), TextAlignmentOptions.Center);
            CreateText(bigImgGo.transform, "LblEastleigh", "EASTLEIGH / BURUBURU", 10.5f, FontStyles.Bold, new Color(0.95f, 0.84f, 0.52f), new Vector2(175f, 65f), new Vector2(175f, 18f), TextAlignmentOptions.Center);
            CreateText(bigImgGo.transform, "LblKilimani", "KILIMANI / LAVINGTON", 10.5f, FontStyles.Bold, new Color(0.95f, 0.84f, 0.52f), new Vector2(-175f, -15f), new Vector2(175f, 18f), TextAlignmentOptions.Center);
            CreateText(bigImgGo.transform, "LblCbd", "S1 CBD HUB", 12.5f, FontStyles.Bold, Color.white, new Vector2(12f, -45f), new Vector2(130f, 20f), TextAlignmentOptions.Center);
            CreateText(bigImgGo.transform, "LblWilson", "SOUTH C / WILSON", 10f, FontStyles.Bold, new Color(0.84f, 0.92f, 1f), new Vector2(-18f, -185f), new Vector2(150f, 18f), TextAlignmentOptions.Center);
            CreateText(bigImgGo.transform, "LblNgong", "S5 NGONG / KAREN", 12f, FontStyles.Bold, new Color(1f, 0.82f, 0.36f), new Vector2(-215f, -195f), new Vector2(180f, 20f), TextAlignmentOptions.Center);
            CreateText(bigImgGo.transform, "LblJkia", "S2 JKIA / MOMBASA RD", 12f, FontStyles.Bold, new Color(0.55f, 0.92f, 1f), new Vector2(210f, -180f), new Vector2(195f, 20f), TextAlignmentOptions.Center);
            CreateText(bigImgGo.transform, "LblPark", "NAIROBI NATIONAL PARK SAVANNAH (SOUTH)", 12.5f, FontStyles.Bold, new Color(1f, 0.86f, 0.44f), new Vector2(0f, -340f), new Vector2(440f, 22f), TextAlignmentOptions.Center);

            // Live Player Arrow & Target Hub Ring on Full Map
            var pGo = new GameObject("BigPlayerArrow");
            pGo.transform.SetParent(bigImgGo.transform, false);
            fullMapPlayerArrow = pGo.AddComponent<RectTransform>();
            fullMapPlayerArrow.sizeDelta = new Vector2(28f, 28f);
            var pImg = pGo.AddComponent<Image>();
            pImg.sprite = arrowSprite;
            pImg.color = new Color(0.18f, 1f, 0.42f);

            var tGo = new GameObject("BigTargetRing");
            tGo.transform.SetParent(bigImgGo.transform, false);
            fullMapTargetRing = tGo.AddComponent<RectTransform>();
            fullMapTargetRing.sizeDelta = new Vector2(30f, 30f);
            var tImg = tGo.AddComponent<Image>();
            tImg.sprite = CreateRingSprite();
            tImg.color = new Color(1f, 0.86f, 0.16f);

            var legTxt = CreateText(fullMapOverlay.transform, "MapLegend",
                "<color=#29C7FF>■ EXPRESSWAY</color>   <color=#F2A83D>■ ARTERIALS</color>   <color=#24F57A>● 8 TERMINALS</color>   <color=#FF453A>● 5 FUEL STATIONS</color>   <color=#FFD447>● TOLLS / EATERIES</color>   <color=#D67A3D>■ KARURA OFF-ROAD</color>",
                12.5f, FontStyles.Bold, Color.white, new Vector2(-280f, -432f), new Vector2(1140f, 26f), TextAlignmentOptions.Center);
            legTxt.textWrappingMode = TextWrappingModes.NoWrap;

            // Right-Side Interactive Directory: ALL 8 District Terminals (GPS + GO) + 5 Petrol Stations + 4 Kenyan Eateries!
            var dirCard = CreatePanel(fullMapOverlay.transform, "MetroDirectory",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(465f, -12f), new Vector2(610f, 780f),
                new Color(0.06f, 0.10f, 0.16f, 0.96f));

            CreateText(dirCard.transform, "DirH1", "ALL 8 NAIROBI DISTRICT TERMINALS & HUBS", 14f, FontStyles.Bold,
                new Color(0.20f, 0.96f, 0.52f), new Vector2(0f, 362f), new Vector2(560f, 22f), TextAlignmentOptions.Left);

            for (int i = 0; i < Layout.terminals.Count; i++)
            {
                int idx = i;
                var tm = Layout.terminals[i];
                float rowY = 702f - i * 35f;
                CreateCornerButton(dirCard.transform, $"GPS: {tm.shortLabel}", new Vector2(18f, rowY), new Vector2(390f, 30f),
                    new Color(0.11f, 0.24f, 0.36f, 0.96f), () =>
                    {
                        NairobiHubEconomyManager.Instance?.SetTargetTerminal(idx);
                        ToggleFullMap(false);
                    });
                CreateCornerButton(dirCard.transform, "FAST TRAVEL", new Vector2(418f, rowY), new Vector2(174f, 30f),
                    new Color(0.08f, 0.44f, 0.26f, 0.96f), () =>
                    {
                        NairobiHubEconomyManager.Instance?.JumpToTerminal(idx);
                        ToggleFullMap(false);
                    });
            }

            CreateText(dirCard.transform, "DirH2", "KENYAN PETROL STATIONS [F] & NYAMA CHOMA EATERIES [O]", 13.5f, FontStyles.Bold,
                new Color(1f, 0.78f, 0.24f), new Vector2(0f, 36f), new Vector2(560f, 22f), TextAlignmentOptions.Left);

            for (int i = 0; i < Layout.servicePois.Count && i < 9; i++)
            {
                int idx = i;
                var poi = Layout.servicePois[i];
                int col = i % 2;
                int row = i / 2;
                float bx = 18f + col * 292f;
                float by = 374f - row * 42f;
                Color c = poi.kind == NairobiServicePoiKind.PetrolStation
                    ? new Color(0.56f, 0.14f, 0.12f, 0.94f)
                    : new Color(0.46f, 0.30f, 0.08f, 0.94f);
                CreateCornerButton(dirCard.transform, poi.displayName, new Vector2(bx, by), new Vector2(282f, 34f), c, () =>
                {
                    NairobiHubEconomyManager.Instance?.JumpToServicePoi(idx);
                    ToggleFullMap(false);
                });
            }

            CreateText(dirCard.transform, "DirH3", "NATURAL BORDERS & WILDLIFE CORRIDORS", 13.5f, FontStyles.Bold,
                new Color(0.58f, 0.92f, 0.44f), new Vector2(0f, -242f), new Vector2(560f, 22f), TextAlignmentOptions.Left);

            CreateCornerButton(dirCard.transform, "KARURA FOREST OFF-ROAD", new Vector2(18f, 84f), new Vector2(282f, 40f),
                new Color(0.12f, 0.38f, 0.16f, 0.96f), () => { JumpToPreset(6); ToggleFullMap(false); });
            CreateCornerButton(dirCard.transform, "NAIROBI NATIONAL PARK", new Vector2(310f, 84f), new Vector2(282f, 40f),
                new Color(0.54f, 0.34f, 0.10f, 0.96f), () => { JumpToPreset(7); ToggleFullMap(false); });

            CreateCornerButton(dirCard.transform, "CLOSE MAP & RETURN TO DRIVING [M]", new Vector2(18f, 22f), new Vector2(574f, 46f),
                new Color(0.76f, 0.18f, 0.16f, 0.96f), () => ToggleFullMap(false));

            fullMapOverlay.SetActive(false);
        }

        // =====================================================================
        // VECTOR HUB-AND-SPOKE MINI-RADAR TEXTURE BAKER
        // =====================================================================
        private static float GetRadarHalfExtent(NairobiHubLayoutData layout)
        {
            return (layout != null && layout.osmData != null) ? 4800f : NairobiHubLayoutData.WorldHalfExtent;
        }

        private static Texture2D BakeHubRadarTexture(NairobiHubLayoutData layout, int sz)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float half = GetRadarHalfExtent(layout);

            // Base dark navy-slate map background
            for (int y = 0; y < sz; y++)
            {
                float wz = Mathf.Lerp(-half, half, y / (float)(sz - 1));
                for (int x = 0; x < sz; x++)
                {
                    float wx = Mathf.Lerp(-half, half, x / (float)(sz - 1));
                    Color c = new Color(0.08f, 0.11f, 0.16f, 1f);
                    if (layout.osmData == null)
                    {
                        if (wz < -1600f) c = new Color(0.24f, 0.21f, 0.11f, 1f);
                        else if (wz > 1640f) c = new Color(0.07f, 0.22f, 0.12f, 1f);
                        else if (new Vector2(wx, wz).magnitude < 560f) c = new Color(0.11f, 0.15f, 0.22f, 1f);
                    }
                    tex.SetPixel(x, y, c);
                }
            }

            int scale = Mathf.Max(1, sz / 256);

            if (layout.osmData != null)
            {
                var osm = layout.osmData;
                // Draw real OSM waterways in steel-blue
                Color riverCol = new Color(0.14f, 0.42f, 0.68f, 1f);
                for (int wi = 0; wi < osm.waterways.Count; wi++)
                {
                    var pts = osm.waterways[wi].pts;
                    for (int k = 0; k < pts.Length - 1; k++)
                        DrawLineOnTex(tex, WorldToPx(pts[k].x, sz, half), WorldToPx(pts[k].y, sz, half),
                            WorldToPx(pts[k + 1].x, sz, half), WorldToPx(pts[k + 1].y, sz, half), riverCol, scale);
                }
                // Draw real OSM roads (minor -> arterial -> Expressway cyan on top!)
                for (int pass = 0; pass < 3; pass++)
                {
                    for (int r = 0; r < osm.roads.Count; r++)
                    {
                        var rd = osm.roads[r];
                        bool isExp = (rd.flags & NairobiOsmData.RoadFlags.Expressway) != 0;
                        bool isMajor = rd.roadClass <= 4;
                        if (pass == 0 && (isExp || isMajor)) continue;
                        if (pass == 1 && (!isMajor || isExp)) continue;
                        if (pass == 2 && !isExp) continue;

                        Color col = isExp ? new Color(0.16f, 0.82f, 1f, 1f)
                                  : (isMajor ? new Color(0.95f, 0.68f, 0.24f, 1f) : new Color(0.42f, 0.48f, 0.58f, 1f));
                        int rad = (isExp ? 2 : (isMajor ? 1 : 0)) * scale;
                        for (int k = 0; k < rd.pts.Length - 1; k++)
                            DrawLineOnTex(tex, WorldToPx(rd.pts[k].x, sz, half), WorldToPx(rd.pts[k].y, sz, half),
                                WorldToPx(rd.pts[k + 1].x, sz, half), WorldToPx(rd.pts[k + 1].y, sz, half), col, Mathf.Max(0, rad));
                    }
                }
            }
            else
            {
                // Draw legacy splines in priority order
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int r = 0; r < layout.roads.Count; r++)
                    {
                        var sp = layout.roads[r];
                        bool isExp = sp.kind == NairobiRoadKind.ExpresswayViaduct || sp.kind == NairobiRoadKind.ExpresswayRamp;
                        if ((pass == 0 && isExp) || (pass == 1 && !isExp)) continue;

                        Color col = isExp
                            ? new Color(0.16f, 0.78f, 1f, 1f)
                            : (sp.kind == NairobiRoadKind.OffRoadTrack ? new Color(0.84f, 0.48f, 0.24f, 1f)
                               : (sp.kind == NairobiRoadKind.FlyoverDeck ? new Color(1f, 0.78f, 0.22f, 1f)
                                  : (sp.kind == NairobiRoadKind.Superhighway ? new Color(0.95f, 0.66f, 0.24f, 1f)
                                     : new Color(0.56f, 0.62f, 0.72f, 1f))));
                        int rad = (isExp ? 2 : 1) * scale;

                        for (int s = 0; s < sp.samples.Count - 1; s++)
                        {
                            Vector3 a = sp.samples[s].position;
                            Vector3 b = sp.samples[s + 1].position;
                            DrawLineOnTex(tex, WorldToPx(a.x, sz, half), WorldToPx(a.z, sz, half),
                                WorldToPx(b.x, sz, half), WorldToPx(b.z, sz, half), col, rad);
                        }
                    }
                }
            }

            // Highlight Toll Plazas as bright gold dots & all 6 District Terminals as bright emerald circles!
            for (int i = 0; i < layout.tollPlazas.Count; i++)
            {
                int px = WorldToPx(layout.tollPlazas[i].position.x, sz, half);
                int py = WorldToPx(layout.tollPlazas[i].position.z, sz, half);
                DrawDiskOnTex(tex, px, py, 3 * scale, new Color(1f, 0.88f, 0.24f, 1f));
            }
            for (int i = 0; i < layout.terminals.Count; i++)
            {
                int px = WorldToPx(layout.terminals[i].position.x, sz, half);
                int py = WorldToPx(layout.terminals[i].position.z, sz, half);
                DrawDiskOnTex(tex, px, py, 4 * scale, new Color(0.14f, 0.96f, 0.48f, 1f));
            }
            for (int i = 0; i < layout.servicePois.Count; i++)
            {
                int px = WorldToPx(layout.servicePois[i].position.x, sz, half);
                int py = WorldToPx(layout.servicePois[i].position.z, sz, half);
                Color col = layout.servicePois[i].kind == NairobiServicePoiKind.PetrolStation
                    ? new Color(1f, 0.28f, 0.24f, 1f)
                    : new Color(1f, 0.72f, 0.18f, 1f);
                DrawDiskOnTex(tex, px, py, 3 * scale, col);
            }

            tex.Apply();
            return tex;
        }

        private void RedrawGpsRouteOnRadar(List<Vector3> pts)
        {
            if (radarTex == null || radarBasePixels == null) return;
            radarTex.SetPixels32(radarBasePixels);
            int sz = radarTex.width;
            float half = NairobiHubLayoutData.WorldHalfExtent;
            Color gpsCol = new Color(0.14f, 1.00f, 0.48f, 1f); // Luminous ETS2 emerald-lime GPS route!
            int rad = Mathf.Max(2, (sz / 256) * 2);

            if (pts != null && pts.Count >= 2)
            {
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    Vector3 a = pts[i];
                    Vector3 b = pts[i + 1];
                    DrawLineOnTex(radarTex, WorldToPx(a.x, sz, half), WorldToPx(a.z, sz, half),
                        WorldToPx(b.x, sz, half), WorldToPx(b.z, sz, half), gpsCol, rad);
                }
            }
            radarTex.Apply(false);
        }

        private static Sprite CreateRingSprite()
        {
            const int sz = 32;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float u = (x / (float)(sz - 1)) * 2f - 1f;
                    float v = (y / (float)(sz - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    bool ring = r >= 0.56f && r <= 0.96f;
                    tex.SetPixel(x, y, ring ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
        }

        private static int WorldToPx(float coord, int sz, float half)
        {
            return Mathf.Clamp(Mathf.RoundToInt(((coord + half) / (half * 2f)) * (sz - 1)), 0, sz - 1);
        }

        private static void DrawLineOnTex(Texture2D tex, int x0, int y0, int x1, int y1, Color col, int rad)
        {
            int steps = Mathf.Max(1, Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                int y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                DrawDiskOnTex(tex, x, y, rad, col);
            }
        }

        private static void DrawDiskOnTex(Texture2D tex, int cx, int cy, int rad, Color col)
        {
            int w = tex.width, h = tex.height;
            for (int dy = -rad; dy <= rad; dy++)
            {
                int py = cy + dy;
                if (py < 0 || py >= h) continue;
                for (int dx = -rad; dx <= rad; dx++)
                {
                    int px = cx + dx;
                    if (px < 0 || px >= w) continue;
                    if (dx * dx + dy * dy <= rad * rad) tex.SetPixel(px, py, col);
                }
            }
        }

        // =====================================================================
        // UI & INPUT HELPERS
        // =====================================================================
        private GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color bg)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.sprite = solidSprite;
            img.color = bg;
            return go;
        }

        private static TextMeshProUGUI CreateText(Transform parent, string name, string text, float size, FontStyles style, Color col, Vector2 pos, Vector2 dims, TextAlignmentOptions align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = dims;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = col;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private void CreateCornerButton(Transform parent, string label, Vector2 bottomLeftPos, Vector2 size, Color bg, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = bottomLeftPos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.sprite = solidSprite;
            img.color = bg;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            CreateText(go.transform, "Lbl", label, 11.5f, FontStyles.Bold, Color.white, Vector2.zero, size, TextAlignmentOptions.Center);
        }

        private (Image img, TextMeshProUGUI txt) CreateToggleBtn(Transform parent, string label, Vector2 bottomLeftPos, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Toggle_" + label);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = bottomLeftPos;
            rt.sizeDelta = new Vector2(114f, 28f);
            var img = go.AddComponent<Image>();
            img.sprite = solidSprite;
            img.color = new Color(0.14f, 0.19f, 0.27f, 0.94f);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            var txt = CreateText(go.transform, "Lbl", label, 11f, FontStyles.Bold, Color.white, Vector2.zero, new Vector2(110f, 24f), TextAlignmentOptions.Center);
            return (img, txt);
        }

        private static void SetToggleVisual(Image img, TextMeshProUGUI txt, bool active, string label)
        {
            if (img != null)
                img.color = active ? new Color(0.10f, 0.56f, 0.30f, 0.96f) : new Color(0.14f, 0.19f, 0.27f, 0.92f);
            if (txt != null)
                txt.text = label;
        }

        private static Sprite CreateSolidSprite()
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateArrowSprite()
        {
            const int sz = 32;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float u = (x / (float)(sz - 1)) * 2f - 1f;
                    float v = (y / (float)(sz - 1)) * 2f - 1f;
                    bool inside = v <= 0.85f && v >= -0.75f && Mathf.Abs(u) <= Mathf.Lerp(0.75f, 0f, (v + 0.75f) / 1.60f);
                    if (inside && v < -0.35f && Mathf.Abs(u) < 0.24f) inside = false;
                    tex.SetPixel(x, y, inside ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
        }

        private static bool WasKeyPressed(KeyCode kc)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            if (kc == KeyCode.B) return kb.bKey.wasPressedThisFrame;
            if (kc == KeyCode.F6) return kb.f6Key.wasPressedThisFrame;
            if (kc == KeyCode.M) return kb.mKey.wasPressedThisFrame;
            if (kc == KeyCode.Tab) return kb.tabKey.wasPressedThisFrame;
            if (kc == KeyCode.F1) return kb.f1Key.wasPressedThisFrame;
            if (kc == KeyCode.Escape) return kb.escapeKey.wasPressedThisFrame;
            return false;
#else
            return Input.GetKeyDown(kc);
#endif
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

#pragma warning disable IDE0130 // Unity projects omit the leading Assets/Scripts folder prefix from namespaces
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Single authoritative run-state & shell owner for KenyaStreetSim.
    /// States: Ready (Title), Running (Playing), Paused, Won, Lost.
    /// Owns bus-stage progression, KES earnings, safety rating, vehicle switching, and clean restarts.
    /// </summary>
    public class StreetGameLoop : MonoBehaviour
    {
        public enum RunState { Ready, Running, Paused, Won, Lost }
        public enum GameMode { EnaCoachCareer, KenyaPolicePatrol, IsuzuCargoHaul, FreeRoamKenya }

        public static StreetGameLoop Instance { get; private set; }

        [Header("Fleet & Stages")]
        public KenyaStreetVehicle[] fleet;
        public BusStageZone[] stages;
        public KenyaStreetCamera streetCamera;
        public KenyaStreetHUD hud;
        public KenyaRouteMapUI routeMap;
        public Vector3 startPosition = new(-3.5f, 0.28f, -18f);
        [Tooltip("When true, an external flagship coach prefab (e.g. ENA Coach Marcopolo G7) drives this map cleanly.")]
        public bool externalPlayerCoachMode;

        public RunState State { get; private set; } = RunState.Ready;
        public GameMode ActiveMode { get; private set; } = GameMode.EnaCoachCareer;
        public int ActiveVehicleIndex { get; private set; }
        public KenyaStreetVehicle ActiveVehicle =>
            (fleet != null && fleet.Length > 0) ? fleet[Mathf.Clamp(ActiveVehicleIndex, 0, fleet.Length - 1)] : null;

        public string ModeDisplayName => ActiveMode switch
        {
            GameMode.EnaCoachCareer => "ENA COACH CAREER",
            GameMode.KenyaPolicePatrol => "KENYA POLICE PATROL",
            GameMode.IsuzuCargoHaul => "ISUZU CARGO HAUL",
            _ => "FREE ROAM KENYA"
        };

        public KenyaStreetVehicle.VehicleJobRole ActiveJobRole =>
            ActiveVehicle != null ? ActiveVehicle.jobRole : KenyaStreetVehicle.VehicleJobRole.BusPassenger;

        public string ModeObjectiveNoun => ActiveJobRole switch
        {
            KenyaStreetVehicle.VehicleJobRole.PolicePatrol => "PATROLS",
            KenyaStreetVehicle.VehicleJobRole.CargoParcel => "DELIVERIES",
            _ => "STAGES"
        };

        public string ModeCounterNoun => ActiveJobRole switch
        {
            KenyaStreetVehicle.VehicleJobRole.PolicePatrol => "SECURED",
            KenyaStreetVehicle.VehicleJobRole.CargoParcel => "PARCELS",
            _ => "BOARDED"
        };

        public int ActiveRouteIndex { get; private set; }
        public KenyaRouteCatalog.RouteDef ActiveRoute => KenyaRouteCatalog.GetRoute(ActiveRouteIndex);
        public int CurrentRouteStopStep { get; private set; }
        public int RouteTotalStops => ActiveRoute.stopHubIndices != null && ActiveRoute.stopHubIndices.Length > 0
            ? ActiveRoute.stopHubIndices.Length
            : (stages != null ? stages.Length : 16);
        public int ActiveRouteStageCount => RouteTotalStops;

        private int lastNotifiedApproachStageIdx = -1;

        public const string PrefBusAccountKes = "ENA_BusAccountKes";
        public int CurrentStageIndex { get; private set; }
        public int CompletedStageCount { get; private set; }
        public int TotalKesEarned { get; private set; } = 50000; // Owner-operator wallet (player already owns ENA Coach!)
        public int PassengersBoarded { get; private set; }
        public int SafetyRating { get; private set; } = 100;
        public float ElapsedRunSeconds { get; private set; }
        public string EndReason { get; private set; } = string.Empty;

        public event Action<int> OnRouteSelected;
        public event Action<Vector3, Quaternion, int> OnExternalTeleportRequested;

        public BusStageZone ActiveStage =>
            (stages != null && CurrentStageIndex >= 0 && CurrentStageIndex < stages.Length)
                ? stages[CurrentStageIndex]
                : null;

        public event Action<RunState> OnStateChanged;
        public event Action<BusStageZone> OnStageBoarded;
        public event Action<int, string> OnSafetyPenalty;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Time.timeScale = 1f;
            TotalKesEarned = PlayerPrefs.GetInt(PrefBusAccountKes, 50000);
        }

        private void SaveBusAccount()
        {
            PlayerPrefs.SetInt(PrefBusAccountKes, TotalKesEarned);
            PlayerPrefs.Save();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        private void Start()
        {
            if (streetCamera == null && Camera.main != null)
            {
                streetCamera = Camera.main.GetComponent<KenyaStreetCamera>();
            }
            if (hud == null)
            {
                hud = FindAnyObjectByType<KenyaStreetHUD>();
            }
            if (routeMap == null)
            {
                routeMap = FindAnyObjectByType<KenyaRouteMapUI>();
            }

            // Ensure runtime world streaming optimizer is always active!
            if (KenyaWorldPerformanceManager.Instance == null && GetComponent<KenyaWorldPerformanceManager>() == null)
            {
                gameObject.AddComponent<KenyaWorldPerformanceManager>();
            }
            if (!externalPlayerCoachMode)
            {
                if (KenyaDriverWalkAround.Instance == null && GetComponent<KenyaDriverWalkAround>() == null)
                {
                    gameObject.AddComponent<KenyaDriverWalkAround>();
                }
                if (KenyaBussidGarageUI.Instance == null && GetComponent<KenyaBussidGarageUI>() == null)
                {
                    gameObject.AddComponent<KenyaBussidGarageUI>();
                }
                if (KenyaRouteRoadClosures.Instance == null && GetComponent<KenyaRouteRoadClosures>() == null)
                {
                    gameObject.AddComponent<KenyaRouteRoadClosures>();
                }
                if (KenyaBusMusicPlayer.Instance == null && GetComponent<KenyaBusMusicPlayer>() == null)
                {
                    gameObject.AddComponent<KenyaBusMusicPlayer>();
                }
                if (KenyaDynamicAccidentManager.Instance == null && GetComponent<KenyaDynamicAccidentManager>() == null)
                {
                    gameObject.AddComponent<KenyaDynamicAccidentManager>();
                }
                if (fleet != null)
                {
                    for (int i = 0; i < fleet.Length; i++)
                    {
                        if (fleet[i] == null) continue;
                        // Every playable vehicle gets a real 3D Driver (+ 44/14 real seated passengers & Makanga on Buses/Matatus!)
                        if (fleet[i].GetComponent<KenyaBusPassengerCabin>() == null)
                        {
                            fleet[i].gameObject.AddComponent<KenyaBusPassengerCabin>();
                        }
                        // Every playable vehicle supports BUSSID 3D Garage Liveries, Strobes, Bullbar & Neon!
                        if (fleet[i].GetComponent<KenyaBussidBusCustomizer>() == null)
                        {
                            fleet[i].gameObject.AddComponent<KenyaBussidBusCustomizer>();
                        }
                    }
                }
            }

            // Initialize fleet: ENA Coach active at start position, Isuzu FRR standby
            ActivateVehicle(0, resetPose: !externalPlayerCoachMode);
            ResetStagesForNewRun();
            SetState(externalPlayerCoachMode ? RunState.Running : RunState.Ready);
        }

        private void Update()
        {
            if (State == RunState.Running)
            {
                ElapsedRunSeconds += Time.deltaTime;
                HandleRunningHotkeys();
                CheckApproachingPassengerDropOffNotice();
            }
            else if (State == RunState.Paused)
            {
                if (WasEscapePressed())
                {
                    ResumeRun();
                }
            }
            else if (State == RunState.Ready)
            {
                if (KenyaStreetAudio.Instance)
                {
                    KenyaStreetAudio.Instance.UpdateEngine(0f, 0f, false);
                }
                bool garageOpen = KenyaBussidGarageUI.Instance != null && KenyaBussidGarageUI.Instance.IsGarageOpen;
                if (!garageOpen && WasAnyStartKeyPressed())
                {
                    StartRun();
                }
            }
        }

        private void CheckApproachingPassengerDropOffNotice()
        {
            if (ActiveVehicle == null || ActiveStage == null || ActiveStage.IsCompleted) return;
            if (CurrentStageIndex == lastNotifiedApproachStageIdx) return;

            float dist = Vector3.Distance(ActiveVehicle.transform.position, ActiveStage.transform.position);
            if (dist > 520f || dist < 35f) return;

            lastNotifiedApproachStageIdx = CurrentStageIndex;
            var cabin = ActiveVehicle.GetComponent<KenyaBusPassengerCabin>();
            if (cabin == null) return;

            bool isFinalStop = CurrentRouteStopStep >= RouteTotalStops - 1;
            int alighting = cabin.CountPassengersAlightingAtStep(CurrentRouteStopStep, RouteTotalStops);
            if (isFinalStop)
            {
                KenyaStreetAudio.Instance?.PlayPickupBlip();
                hud?.ShowToast($"APPROACHING FINAL TERMINAL: {ActiveStage.stageName.ToUpperInvariant()} — ALL {cabin.CurrentOnboardCount} PASSENGERS PREPARING TO ALIGHT!");
            }
            else if (alighting > 0)
            {
                KenyaStreetAudio.Instance?.PlayPickupBlip();
                hud?.ShowToast($"NEXT STOP {ActiveStage.stageName.ToUpperInvariant()} ({Mathf.RoundToInt(dist)}m) — {alighting} PASSENGERS READY TO GET OFF! ({cabin.EmptySeatCount + alighting} SEATS AVAILABLE)");
            }
        }

        private void HandleRunningHotkeys()
        {
            if (externalPlayerCoachMode) return;
            if (routeMap != null && routeMap.IsFullMapOpen) return;

            if (WasEscapePressed())
            {
                PauseRun();
                return;
            }
            // Mid-drive [V] vehicle switching intentionally removed — pick your coach in Title/Garage; other buses run as live AI traffic!
        }

        public void SetActiveStageByIndex(int hubIndex)
        {
            if (stages == null || stages.Length == 0) return;
            int idx = Mathf.Clamp(hubIndex, 0, stages.Length - 1);
            CurrentStageIndex = idx;
            for (int i = 0; i < stages.Length; i++)
            {
                if (stages[i] == null) continue;
                stages[i].SetStageState(active: i == idx && !stages[i].IsCompleted, completed: stages[i].IsCompleted);
            }
            if (stages[idx] != null && stages[idx].IsCompleted)
            {
                stages[idx].ResetStage(active: true);
            }
            hud?.ShowToast($"GPS Route Set: {stages[idx].stageName}");
        }

        public void TeleportToTownHub(int hubIndex)
        {
            if (hubIndex < 0 || hubIndex >= KenyaNetworkData.Hubs.Length || ActiveVehicle == null) return;
            var hub = KenyaNetworkData.Hubs[hubIndex];

            Vector3 spawn;
            Quaternion rot;
            BusStageZone stComp = null;
            // Always start cleanly INSIDE the town's off-road Bus Station Departure Bay when available!
            if (stages != null && hubIndex < stages.Length && stages[hubIndex] != null)
            {
                stComp = stages[hubIndex];
                if (stComp.departureSpawnAnchor != null)
                {
                    spawn = stComp.departureSpawnAnchor.position;
                    rot = stComp.departureSpawnAnchor.rotation;
                }
                else
                {
                    Transform st = stComp.transform;
                    Vector3 stageFwd = st.forward; stageFwd.y = 0f;
                    if (stageFwd.sqrMagnitude < 0.01f) stageFwd = Vector3.forward;
                    stageFwd.Normalize();
                    spawn = st.position - stageFwd * 4f;
                    rot = Quaternion.LookRotation(stageFwd, Vector3.up);
                }
            }
            else
            {
                Quaternion approxRot = Quaternion.Euler(0f, hub.roadYawDeg, 0f);
                Vector3 approxFwd = approxRot * Vector3.forward;
                Vector3 probePos = new Vector3(hub.xz.x, 0f, hub.xz.y) - approxFwd * 58f;
                Vector3 roadPt = probePos;
                Vector3 roadFwd = approxFwd;
                if (KenyaNetworkData.FindNearestRoadPoint(probePos, out Vector3 snappedPt, out Vector3 snappedFwd, out float d) && d < 28f)
                {
                    roadPt = snappedPt;
                    roadFwd = Vector3.Dot(snappedFwd, approxFwd) >= 0f ? snappedFwd : -snappedFwd;
                }
                Vector3 left = Vector3.Cross(roadFwd, Vector3.up).normalized;
                spawn = roadPt + left * 3.5f;
                rot = Quaternion.LookRotation(roadFwd, Vector3.up);
            }

            if (stComp != null && stComp.departureSpawnAnchor != null)
            {
                // Raycast downward onto the terminal's solid YardDriveFloor (ignoring overhead canopies/barriers!) so the coach never lands on a roof!
                Physics.SyncTransforms();
                float terrY = KenyaNetworkData.GetElevationAt(spawn.x, spawn.z);
                float floorY = Mathf.Max(spawn.y - 0.16f, terrY);
                float maxAllowedY = Mathf.Max(spawn.y, terrY) + 3.0f;
                var hits = Physics.RaycastAll(new Vector3(spawn.x, Mathf.Max(spawn.y, terrY) + 8f, spawn.z), Vector3.down, 24f, ~0, QueryTriggerInteraction.Ignore);
                float bestY = float.NegativeInfinity;
                for (int i = 0; i < hits.Length; i++)
                {
                    string cn = hits[i].collider.gameObject.name;
                    if (cn.Contains("Canopy") || cn.Contains("Roof") || cn.Contains("Overhead") || cn.Contains("Gantry") || cn.Contains("RoadClosed") || cn.Contains("Barrier") || cn.Contains("StationGate")) continue;
                    if (hits[i].point.y <= maxAllowedY && hits[i].point.y > bestY) bestY = hits[i].point.y;
                }
                if (bestY > -500f) floorY = bestY;
                spawn.y = floorY + 0.16f;
            }
            else
            {
                spawn.y = KenyaNetworkData.GetElevationAt(spawn.x, spawn.z) + 0.35f;
            }
            ActiveVehicle.ResetToPose(spawn, rot);
            OnExternalTeleportRequested?.Invoke(spawn, rot, hubIndex);

            if (streetCamera)
            {
                streetCamera.SnapToTarget();
            }

            SetActiveStageByIndex(hubIndex);
            hud?.ShowToast($"Arrived at {hub.name} ({hub.corridorTag})");
        }

        /// <summary>Builds & selects a custom Kenyan bus route from ANY chosen start town to ANY end destination town!</summary>
        public void SelectCustomTownRoute(int startHubIdx, int endHubIdx, bool moveToStartIfRunning = false)
        {
            BusStageZone.ClearActiveInsideStage();
            var custom = KenyaRouteCatalog.BuildCustomRoute(startHubIdx, endHubIdx);
            ActiveRouteIndex = KenyaRouteCatalog.CustomRouteId;
            CurrentRouteStopStep = 0;
            lastNotifiedApproachStageIdx = -1;

            if (State == RunState.Running)
            {
                CompletedStageCount = 0;
                ResetStagesForNewRun();
                int firstHub = (custom.stopHubIndices != null && custom.stopHubIndices.Length > 0) ? custom.stopHubIndices[0] : startHubIdx;
                if (moveToStartIfRunning) TeleportToTownHub(firstHub);
                else SetActiveStageByIndex(firstHub);
                ActiveVehicle?.GetComponent<KenyaBusPassengerCabin>()?.InitializeManifestForRoute(0, RouteTotalStops);
            }
            else
            {
                ResetStagesForNewRun();
            }

            OnRouteSelected?.Invoke(ActiveRouteIndex);
            KenyaStreetAudio.Instance?.PlayUiClick();
            hud?.ShowToast($"CUSTOM ROUTE: {custom.shortName}  ({custom.stopHubIndices.Length} STOPS)");
        }

        public void SelectRoute(int routeIndex, bool moveToStartIfRunning = false)
        {
            int count = KenyaRouteCatalog.Routes.Length;
            ActiveRouteIndex = ((routeIndex % count) + count) % count;
            var route = ActiveRoute;

            // Keep mode + vehicle nicely aligned when browsing routes on the Title Screen
            if (State == RunState.Ready)
            {
                if (route.kind == KenyaRouteCatalog.RouteKind.FrrParcelCargo && ActiveMode != GameMode.IsuzuCargoHaul)
                {
                    SelectGameMode(GameMode.IsuzuCargoHaul, autoSelectRecommendedVehicle: true);
                }
                else if (route.kind == KenyaRouteCatalog.RouteKind.BusPassenger && ActiveMode == GameMode.IsuzuCargoHaul)
                {
                    SelectGameMode(GameMode.EnaCoachCareer, autoSelectRecommendedVehicle: true);
                }
            }

            CurrentRouteStopStep = 0;
            if (State == RunState.Running)
            {
                CompletedStageCount = 0;
                ResetStagesForNewRun();
                int firstHub = (route.stopHubIndices != null && route.stopHubIndices.Length > 0) ? route.stopHubIndices[0] : 0;
                if (moveToStartIfRunning)
                {
                    TeleportToTownHub(firstHub);
                }
                else
                {
                    SetActiveStageByIndex(firstHub);
                }
            }
            else
            {
                ResetStagesForNewRun();
            }

            OnRouteSelected?.Invoke(ActiveRouteIndex);
            KenyaStreetAudio.Instance?.PlayUiClick();
            if (State == RunState.Running)
            {
                hud?.ShowToast($"ROUTE: {route.shortName}  ({route.stopHubIndices.Length} STOPS  •  FOLLOW CYAN GPS)");
            }
        }

        public void SelectGameMode(GameMode mode, bool autoSelectRecommendedVehicle = true)
        {
            ActiveMode = mode;
            if (mode == GameMode.IsuzuCargoHaul && ActiveRoute.kind != KenyaRouteCatalog.RouteKind.FrrParcelCargo)
            {
                ActiveRouteIndex = 6; // PARCEL: NAIROBI – ELDORET – MALABA
                OnRouteSelected?.Invoke(ActiveRouteIndex);
            }
            else if (mode == GameMode.EnaCoachCareer && ActiveRoute.kind == KenyaRouteCatalog.RouteKind.FrrParcelCargo)
            {
                ActiveRouteIndex = 0; // NAIROBI – KISII – MIGORI
                OnRouteSelected?.Invoke(ActiveRouteIndex);
            }

            if (autoSelectRecommendedVehicle && fleet != null && fleet.Length > 0)
            {
                int recIdx = mode switch
                {
                    GameMode.EnaCoachCareer => 0,       // Scania Touring 2026 (ENA Coach)
                    GameMode.KenyaPolicePatrol => 1,    // Kenya Police Land Cruiser 79 (KCP 380D)
                    GameMode.IsuzuCargoHaul => 2,       // Kenyan Isuzu FRR
                    _ => ActiveVehicleIndex
                };
                if (recIdx < fleet.Length)
                {
                    ActivateVehicle(recIdx, resetPose: State == RunState.Ready);
                }
            }
            KenyaStreetAudio.Instance?.PlayUiClick();
        }

        public void StartRun()
        {
            if (State != RunState.Ready) return;

            if (!PlayerPrefs.HasKey(PrefBusAccountKes) && TotalKesEarned < 50000) TotalKesEarned = 50000;
            PassengersBoarded = 0;
            CompletedStageCount = 0;
            CurrentRouteStopStep = 0;
            SafetyRating = 100;
            ElapsedRunSeconds = 0f;
            EndReason = string.Empty;

            var route = ActiveRoute;
            int firstHub = (route.stopHubIndices != null && route.stopHubIndices.Length > 0) ? route.stopHubIndices[0] : 0;
            CurrentStageIndex = firstHub;

            ResetStagesForNewRun();

            // Set realistic Kenyan automatic departure time (e.g., 16:30 / 4:30 PM evening for Mombasa-bound runs!)
            KenyaTimeOfDay.Instance?.SetClockHour(route.departureHour24, silent: true);
            KenyaRouteRoadClosures.Instance?.ApplyForCurrentRoute(force: true);
            KenyaDynamicAccidentManager.Instance?.ResetForNewRoute();
            if (EnaCoachKenyaMapBridge.IsActiveMapBridge && EnaCoachPassengerManifest.Instance != null && EnaCoachPassengerManifest.Instance.Tickets.Count == 0 && route.stopHubIndices != null && route.stopHubIndices.Length >= 2)
            {
                EnaCoachPassengerManifest.Instance.GenerateForRoute(route.stopHubIndices, route.shortName);
                EnaCoachPassengerManifest.Instance.SyncVisualCabinOccupancy();
            }
            lastNotifiedApproachStageIdx = -1;

            if (ActiveVehicle != null && !externalPlayerCoachMode)
            {
                // ALWAYS start parked neatly INSIDE the starting town's Off-Road Bus Station Departure Bay!
                if (stages != null && firstHub < stages.Length && stages[firstHub] != null && stages[firstHub].departureSpawnAnchor != null)
                {
                    Vector3 sp = stages[firstHub].departureSpawnAnchor.position;
                    sp.y = Mathf.Max(sp.y, KenyaNetworkData.GetElevationAt(sp.x, sp.z) + 0.35f);
                    ActiveVehicle.ResetToPose(sp, stages[firstHub].departureSpawnAnchor.rotation);
                }
                else if (firstHub == 0)
                {
                    ActiveVehicle.ResetToPose(startPosition, Quaternion.identity);
                }
                else
                {
                    TeleportToTownHub(firstHub);
                }
                ApplyVehicleAudioProfile(ActiveVehicle);
            }
            streetCamera?.SnapToTarget();

            Time.timeScale = 1f;
            if (KenyaStreetAudio.Instance != null)
            {
                KenyaStreetAudio.Instance.SetPausedDuck(false);
                KenyaStreetAudio.Instance.PlayUiClick();
                KenyaStreetAudio.Instance.PlayEngineStartup();
            }

            SetState(RunState.Running);
            string clockTag = KenyaTimeOfDay.Instance != null ? $"  •  DEP {KenyaTimeOfDay.Instance.FormattedClock24}" : "";
            hud?.ShowToast($"AT BUS STATION{clockTag}  •  OPEN DOOR [O] TO BOARD PASSENGERS!");
        }

        public void AwardBonusKes(int amount, string reason)
        {
            if (amount <= 0) return;
            TotalKesEarned += amount;
            SaveBusAccount();
            hud?.SpawnFloatingText($"+KES {amount:N0}  •  {reason}", Palette.UiAccentGreen);
        }

        public bool TrySpendKes(int amount)
        {
            if (amount <= 0) return true;
            if (TotalKesEarned < amount) return false;
            TotalKesEarned -= amount;
            SaveBusAccount();
            return true;
        }

        public void DeductFineKes(int amount, string reason)
        {
            if (amount <= 0) return;
            TotalKesEarned = Mathf.Max(0, TotalKesEarned - amount);
            SaveBusAccount();
            hud?.SpawnFloatingText($"-KES {amount:N0} FINE  •  {reason}", Palette.UiAccentRed);
        }

        public void RegisterSafetyViolation(int penaltyPoints, string reason)
        {
            SafetyRating = Mathf.Clamp(SafetyRating - Mathf.Abs(penaltyPoints), 0, 100);
            hud?.ShowToast($"SAFETY WARNING: {reason} (-{Mathf.Abs(penaltyPoints)}% SAFETY)");
            hud?.SpawnFloatingText($"-{Mathf.Abs(penaltyPoints)}% SAFETY • {reason}", Palette.UiAccentRed);
        }

        public void PauseRun()
        {
            if (State != RunState.Running) return;
            Time.timeScale = 0f;
            if (KenyaStreetAudio.Instance != null)
            {
                KenyaStreetAudio.Instance.SetPausedDuck(true);
                KenyaStreetAudio.Instance.PlayUiClick();
            }
            SetState(RunState.Paused);
        }

        public void ResumeRun()
        {
            if (State != RunState.Paused) return;
            Time.timeScale = 1f;
            if (KenyaStreetAudio.Instance != null)
            {
                KenyaStreetAudio.Instance.SetPausedDuck(false);
                KenyaStreetAudio.Instance.PlayUiClick();
            }
            SetState(RunState.Running);
        }

        public void SelectVehicleIndex(int index)
        {
            if (fleet == null || fleet.Length == 0) return;
            int clamped = ((index % fleet.Length) + fleet.Length) % fleet.Length;
            ActivateVehicle(clamped, resetPose: State == RunState.Ready);
            if (KenyaStreetAudio.Instance)
            {
                KenyaStreetAudio.Instance.PlayUiClick();
            }
        }

        public void SwitchVehicle()
        {
            if (fleet == null || fleet.Length < 2) return;
            int next = (ActiveVehicleIndex + 1) % fleet.Length;
            ActivateVehicle(next, resetPose: false);
            if (KenyaStreetAudio.Instance)
            {
                KenyaStreetAudio.Instance.PlayPickupBlip();
            }
            if (hud)
            {
                hud.ShowToast($"Switched to {ActiveVehicle.displayName}");
            }
        }

        private void ActivateVehicle(int index, bool resetPose)
        {
            if (fleet == null || fleet.Length == 0) return;

            Vector3 carryPos = startPosition;
            carryPos.y = Mathf.Max(carryPos.y, KenyaNetworkData.GetElevationAt(carryPos.x, carryPos.z) + 0.35f);
            Quaternion carryRot = Quaternion.identity;
            if (!resetPose && ActiveVehicle != null)
            {
                carryPos = ActiveVehicle.transform.position;
                carryPos.y = Mathf.Max(KenyaNetworkData.GetElevationAt(carryPos.x, carryPos.z) + 0.35f, carryPos.y);
                carryRot = Quaternion.Euler(0f, ActiveVehicle.transform.eulerAngles.y, 0f);
            }

            ActiveVehicleIndex = index;
            for (int i = 0; i < fleet.Length; i++)
            {
                if (fleet[i] == null) continue;
                bool active = (i == ActiveVehicleIndex);
                fleet[i].gameObject.SetActive(active);
                if (active)
                {
                    fleet[i].ResetToPose(carryPos, carryRot);
                }
            }

            if (streetCamera != null && ActiveVehicle != null)
            {
                streetCamera.SetTarget(ActiveVehicle);
            }
            if (ActiveVehicle != null)
            {
                ApplyVehicleAudioProfile(ActiveVehicle);
            }
        }

        private static void ApplyVehicleAudioProfile(KenyaStreetVehicle veh)
        {
            if (veh == null || KenyaStreetAudio.Instance == null) return;
            if (veh.plateNumber == "KCP 380D" || (veh.displayName != null && veh.displayName.IndexOf("Police", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                KenyaStreetAudio.Instance.SetVehicleAudioProfile(KenyaStreetAudio.EngineProfile.PoliceLandCruiserV8);
            }
            else if (veh.displayName != null && (veh.displayName.IndexOf("Marcopolo", StringComparison.OrdinalIgnoreCase) >= 0 || veh.displayName.IndexOf("Volvo", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                KenyaStreetAudio.Instance.SetVehicleAudioProfile(KenyaStreetAudio.EngineProfile.VolvoCoachTurbo);
            }
            else if (veh.isCoach)
            {
                KenyaStreetAudio.Instance.SetVehicleAudioProfile(KenyaStreetAudio.EngineProfile.HeavyCoachDiesel);
            }
            else
            {
                KenyaStreetAudio.Instance.SetVehicleAudioProfile(KenyaStreetAudio.EngineProfile.IsuzuCargoDiesel);
            }
        }

        public void ClearActiveStageAfterCancel()
        {
            CurrentStageIndex = -1;
            CurrentRouteStopStep = 0;
            CompletedStageCount = 0;
            if (stages != null)
            {
                for (int i = 0; i < stages.Length; i++)
                    if (stages[i] != null) stages[i].ResetStage(active: false);
            }
            KenyaRouteRoadClosures.Instance?.ApplyForCurrentRoute(force: true);
        }

        private void ResetStagesForNewRun()
        {
            if (stages == null) return;
            var route = ActiveRoute;
            int firstHub = (route.stopHubIndices != null && route.stopHubIndices.Length > 0) ? route.stopHubIndices[0] : 0;
            CurrentStageIndex = Mathf.Clamp(firstHub, 0, Mathf.Max(0, stages.Length - 1));
            for (int i = 0; i < stages.Length; i++)
            {
                if (stages[i])
                {
                    stages[i].ResetStage(active: i == CurrentStageIndex);
                }
            }
        }

        public void OnStageCompleted(BusStageZone stage)
        {
            if (State != RunState.Running) return;

            CompletedStageCount++;
            // Police Patrol increments secured checkpoints (+1); Bus boards passengers (+N); Isuzu delivers parcels (+N)
            PassengersBoarded += (ActiveJobRole == KenyaStreetVehicle.VehicleJobRole.PolicePatrol) ? 1 : stage.passengerCount;

            if (KenyaStreetAudio.Instance != null)
            {
                KenyaStreetAudio.Instance.PlayPickupBlip();
                KenyaStreetAudio.Instance.PlayMilestoneSting();
            }

            OnStageBoarded?.Invoke(stage);

            // Sequential multi-stop route progression: visit EVERY station along the job (e.g. Migori -> Kisii -> Keroka -> Bomet -> Narok -> Nairobi -> Voi -> Mombasa!)
            var route = ActiveRoute;
            int nextIdx = -1;
            if (stages != null && route.stopHubIndices != null && route.stopHubIndices.Length > 0)
            {
                for (int s = 0; s < route.stopHubIndices.Length; s++)
                {
                    int hub = route.stopHubIndices[s];
                    if (hub >= 0 && hub < stages.Length && stages[hub] != null && !stages[hub].IsCompleted)
                    {
                        nextIdx = hub;
                        CurrentRouteStopStep = s;
                        break;
                    }
                }
            }

            if (EnaCoachKenyaMapBridge.IsActiveMapBridge)
            {
                if (nextIdx >= 0)
                {
                    CurrentStageIndex = nextIdx;
                    stages[CurrentStageIndex].SetStageState(active: true, completed: false);
                    EnaDashScreensRenderer.ActiveNavigator?.ForceRebuild();
                    float remM = EnaDashScreensRenderer.ActiveNavigator != null ? EnaDashScreensRenderer.ActiveNavigator.Current.remainingMeters : 3200f;
                    string destNm = (nextIdx < KenyaNetworkData.Hubs.Length) ? KenyaNetworkData.Hubs[nextIdx].name.ToUpperInvariant() : stages[nextIdx].stageName.ToUpperInvariant();
                    bool departedOrigin = stage != null && route.stopHubIndices != null && route.stopHubIndices.Length > 0 && stage.stageIndex == route.stopHubIndices[0];
                    if (departedOrigin)
                    {
                        KenyaEts2JobBoard.EnsureActiveJobForCurrentRoute();
                        EnaCoachJourneyDirector.Instance?.OnDepartOrigin(destNm, remM);
                    }
                    else
                        EnaCoachKenyaMapBridge.Instance?.rig?.ShowHudToast($"NEXT STOP: {destNm}  ({CurrentRouteStopStep + 1}/{route.stopHubIndices.Length})", 3.6f);
                    string stopTag = (route.stopHubIndices != null) ? $"STOP {CurrentRouteStopStep + 1}/{route.stopHubIndices.Length}" : "NEXT STOP";
                    EnaCoachKenyaMapBridge.Instance?.ShowDiscoveryBanner(
                        $"ALL ABOARD! {stopTag}: {destNm}",
                        "Follow the BLUE GPS route • Boarded passenger fares credited live to BUS BANK A/C!",
                        5.0f);
                }
                else
                {
                    // Final destination arrival: passengers alighted & EPH parcels unloaded -> settle BOTH BUS A/C & EPH A/C & unlock next job!
                    bool hadJob = KenyaEts2JobBoard.HasActiveJob;
                    var prevJob = KenyaEts2JobBoard.ActiveJob;
                    int arrivedHub = stage != null ? stage.stageIndex : -1;
                    int jobBonus = stage != null ? KenyaEts2JobBoard.CompleteActiveJobIfMatching(arrivedHub) : 0;
                    KenyaEts2JobBoard.ForceMarkArrived(arrivedHub);
                    if (jobBonus == 0) jobBonus = route.bonusKes;
                    int passengerFare = (stage != null ? stage.rewardKes : 1500) + 2200;
                    int safetyBonus = Mathf.RoundToInt(SafetyRating * 12f);
                    var busRef = EnaCoachKenyaMapBridge.Instance?.bus;
                    int cleanBonus = (busRef != null && busRef.CleanlinessPercent >= 75f) ? 600 : 0;

                    int moodPct = 92, tipBonus = 0, onTimeBonus = 0, nightBonus = 0, xpEarned = 280;
                    float starsEarned = 4.6f;
                    string rankTitle = EnaCoachJourneyDirector.Instance != null ? EnaCoachJourneyDirector.Instance.RankTitle : "TRAINEE DRIVER";
                    bool rankedUp = false;
                    if (EnaCoachJourneyDirector.Instance != null)
                    {
                        EnaCoachJourneyDirector.Instance.EvaluateArrivalBonuses(
                            passengerFare + jobBonus,
                            out moodPct, out tipBonus, out onTimeBonus, out nightBonus,
                            out starsEarned, out xpEarned, out rankTitle, out rankedUp);
                    }
                    int totalBus = passengerFare + jobBonus + safetyBonus + cleanBonus + tipBonus + onTimeBonus + nightBonus;

                    TotalKesEarned += totalBus;
                    SaveBusAccount();
                    string txTitle = hadJob ? prevJob.code : "EXPRESS";
                    string txTown = stage != null ? EnaCoachPassengerManifest.ShortHubName(stage.stageIndex) : "Terminal";
                    EnaCoachPassengerManifest.RecordBankTransaction("JOB BONUS", $"{txTitle} arrived {txTown}", totalBus);
                    CurrentStageIndex = -1;

                    string lastTown = stage != null ? stage.stageName.ToUpperInvariant() : "FINAL TERMINAL";
                    var eco = EnaCoachUpgradeAndEconomy.Instance;
                    eco?.SettleLoadedManifestOnDelivery(lastTown);
                    var man = eco != null ? eco.CurrentManifest : null;
                    int manifestAlighted = EnaCoachPassengerManifest.Instance != null ? EnaCoachPassengerManifest.Instance.TotalAlightedCount : 0;
                    if (eco != null)
                    {
                        eco.ShowJobCompleteReceipt(new EnaCoachUpgradeAndEconomy.JobReceipt
                        {
                            jobCode = hadJob ? prevJob.code : "EXPRESS",
                            routeTitle = hadJob ? prevJob.title : route.shortName,
                            arrivalTown = lastTown,
                            passengersDropped = manifestAlighted > 0 ? manifestAlighted : (hadJob ? prevJob.passengers : (stage != null ? stage.LastAlightedCount : 36)),
                            passengerFareKes = passengerFare,
                            jobBonusKes = jobBonus,
                            parcelCount = man != null ? man.totalItems : 0,
                            parcelSummary = man != null ? man.shortSummary : "No regional parcels loaded",
                            parcelPaidKes = (man != null && man.paidToParcelAccount) ? man.totalFeeKes : 0,
                            safetyBonusKes = safetyBonus,
                            cleanBonusKes = cleanBonus,
                            moodPercent = moodPct,
                            tipBonusKes = tipBonus,
                            onTimeBonusKes = onTimeBonus,
                            nightBonusKes = nightBonus,
                            starsEarned = starsEarned,
                            xpEarned = xpEarned,
                            rankTitle = rankTitle,
                            rankedUp = rankedUp,
                            totalBusCreditedKes = totalBus,
                        });
                    }
                    EnaCoachKenyaMapBridge.Instance?.ShowDiscoveryBanner(
                        $"ARRIVED {lastTown} • +KES {totalBus:N0} PAID!",
                        "Credited to BUS A/C • Choose your next job [F9] or transfer PARCEL A/C!",
                        6.5f);
                }
                return;
            }

            // Legacy non-bridge mode
            TotalKesEarned += stage.rewardKes;
            if (stage != null)
                TotalKesEarned += KenyaEts2JobBoard.CompleteActiveJobIfMatching(stage.stageIndex);
            if (nextIdx >= 0)
            {
                CurrentStageIndex = nextIdx;
                stages[CurrentStageIndex].SetStageState(active: true, completed: false);
            }
            else
            {
                TotalKesEarned += route.bonusKes;
                string lastTown = stage != null ? stage.stageName.ToUpperInvariant() : "FINAL TERMINAL";
                EndReason = $"JOURNEY COMPLETE AT {lastTown}! (+KES {route.bonusKes:N0} BONUS)";
                TriggerWin();
            }
            SaveBusAccount();
        }

        public void RegisterSafetyPenalty(int amount, string reason, float shakeStrength = 0.6f)
        {
            if (State != RunState.Running) return;

            if (ActiveMode == GameMode.FreeRoamKenya)
            {
                // Free Roam mode keeps impact feedback without ending your cruise!
                KenyaStreetAudio.Instance?.PlayBump(shakeStrength * 0.7f);
                streetCamera?.TriggerImpactShake(shakeStrength * 0.55f);
                return;
            }

            SafetyRating = Mathf.Max(0, SafetyRating - amount);

            if (KenyaStreetAudio.Instance)
            {
                KenyaStreetAudio.Instance.PlayBump(shakeStrength);
            }
            if (streetCamera)
            {
                streetCamera.TriggerImpactShake(shakeStrength);
            }

            OnSafetyPenalty?.Invoke(amount, reason);

            if (SafetyRating <= 0)
            {
                TriggerLose(reason);
            }
        }

        public void TriggerWin()
        {
            if (State == RunState.Won) return;
            if (string.IsNullOrEmpty(EndReason)) EndReason = "All Kenyan Route Stops Completed!";
            if (KenyaStreetAudio.Instance)
            {
                KenyaStreetAudio.Instance.PlayMilestoneSting();
            }
            SetState(RunState.Won);
        }

        public void TriggerLose(string reason)
        {
            if (State == RunState.Lost) return;
            EndReason = string.IsNullOrEmpty(reason) ? "Safety Rating Depleted!" : reason;
            SetState(RunState.Lost);
        }

        public void RestartRun()
        {
            Time.timeScale = 1f;
            if (KenyaStreetAudio.Instance != null)
            {
                KenyaStreetAudio.Instance.SetPausedDuck(false);
                KenyaStreetAudio.Instance.PlayUiClick();
            }
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void ReturnToTitle()
        {
            Time.timeScale = 1f;
            if (KenyaStreetAudio.Instance != null)
            {
                KenyaStreetAudio.Instance.SetPausedDuck(false);
                KenyaStreetAudio.Instance.PlayUiClick();
            }
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void QuitGame()
        {
            if (KenyaStreetAudio.Instance)
            {
                KenyaStreetAudio.Instance.PlayUiClick();
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void SetState(RunState next)
        {
            State = next;
            OnStateChanged?.Invoke(next);
            if (hud)
            {
                hud.ApplyRunState(next);
            }
        }

        private static bool WasEscapePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        private static bool WasSwitchVehiclePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.V);
#endif
        }

        private static bool WasAnyStartKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            return kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W);
#endif
        }
    }
}

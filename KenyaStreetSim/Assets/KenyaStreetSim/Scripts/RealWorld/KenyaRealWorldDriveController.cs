using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim.RealWorld
{
    /// <summary>
    /// ETS2-Class Driving, Fleet & Live GPS Route Advisor Controller for KenyaRealWorld.unity.
    /// Connects the real 54 km x 61 km OpenStreetMap Kenya streamed 3D world, Floating Origin,
    /// living Kenyan AI traffic, playable 3-coach fleet (Scania MF 1200, MAN Lion's Coach,
    /// Marcopolo Paradiso 1800 DD), live corner GPS tracking minimap, and full-screen [M]
    /// zoomable National Kenya Map with A* routing and instant Fast-Travel to any Kenyan city!
    /// </summary>
    public sealed class KenyaRealWorldDriveController : MonoBehaviour
    {
        public static KenyaRealWorldDriveController Instance { get; private set; }
        public static bool IsDrivingActive => Instance != null && (Instance.nationalMap == null || !Instance.nationalMap.IsMapOpen);
        public static KenyaStreetVehicle ActiveVehicleStatic => Instance != null ? Instance.ActiveVehicle : null;
        public static KenyaStreetCamera ActiveCameraStatic => Instance != null ? Instance.streetCamera : null;
        public static string CurrentPlaceLabelStatic { get; private set; } = "NAIROBI CBD";
        public static string CurrentRouteDestinationStatic { get; private set; } = "MOMBASA";

        [Header("Scene Wiring")]
        public KenyaStreetVehicle[] fleet;
        public KenyaStreetCamera streetCamera;
        public KenyaRealWorldAssetBank assetBank;
        public KenyaFloatingOrigin floatingOrigin;
        public KenyaRealWorldTileStreamer tileStreamer;
        public KenyaRealWorldTrafficManager trafficManager;
        public KenyaNationalMapUI nationalMap;

        public int ActiveVehicleIndex { get; private set; }
        public KenyaStreetVehicle ActiveVehicle =>
            (fleet != null && fleet.Length > 0) ? fleet[Mathf.Clamp(ActiveVehicleIndex, 0, fleet.Length - 1)] : null;

        public KenyaWorldData World { get; private set; }

        // Driving HUD elements
        private Canvas hudCanvas;
        private GameObject driveHudRoot;
        private KenyaMapVectorCanvas miniMapVector;
        private RectTransform miniPlayerArrow;
        private TextMeshProUGUI speedText;
        private TextMeshProUGUI gearText;
        private TextMeshProUGUI coachNameText;
        private TextMeshProUGUI roadBadgeText;
        private TextMeshProUGUI routeAdvisorText;
        private TextMeshProUGUI locationText;
        private TextMeshProUGUI toastText;
        private Image toastBg;
        private float toastTimer;
        private float nextContextPoll;
        private float nextGateToastTime;
        private string lastAnnouncedTown = "";
        private string lastAnnouncedPoi = "";

        private Sprite solidSprite;
        private Sprite circleSprite;

        private void Awake()
        {
            Instance = this;
            World = KenyaWorldData.LoadDefault();
            if (nationalMap != null)
            {
                nationalMap.StartClosedInDriveMode = true;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (nationalMap != null)
            {
                nationalMap.OnFastTravelRequested -= HandleFastTravel;
                nationalMap.OnRoutePlanned -= HandleRoutePlanned;
                nationalMap.OnMapVisibilityChanged -= HandleMapVisibilityChanged;
            }
        }

        private void Start()
        {
            if (World == null)
            {
                Debug.LogError("[KenyaRealWorldDriveController] Missing KenyaWorldData.");
                return;
            }

            if (floatingOrigin == null) floatingOrigin = FindAnyObjectByType<KenyaFloatingOrigin>();
            if (tileStreamer == null) tileStreamer = FindAnyObjectByType<KenyaRealWorldTileStreamer>();
            if (trafficManager == null) trafficManager = FindAnyObjectByType<KenyaRealWorldTrafficManager>();
            if (nationalMap == null) nationalMap = FindAnyObjectByType<KenyaNationalMapUI>();

            solidSprite = CreateSolidSprite();
            circleSprite = CreateCircleSprite(32);

            tileStreamer.Initialize(World, assetBank, floatingOrigin);

            // Spawn right on Nairobi CBD's stately divided Uhuru Highway / Kenyatta Ave boulevard (beside Parliament, KICC, Uhuru Park & the Elevated Expressway!)
            Vector2 startWorldXZ = World.Projection != null
                ? World.Projection.LatLonToWorld(-1.2896, 36.8180)
                : Vector2.zero;
            SnapToNearestRoadPose(startWorldXZ, out Vector2 roadW, out float roadYaw, preferGround: true);

            floatingOrigin.SetOriginImmediate(roadW);
            tileStreamer.StreamImmediateAround(roadW, immediateRadius: 1);

            ActivateVehicle(0, roadW, roadYaw);

            if (trafficManager != null)
            {
                trafficManager.Initialize(World, assetBank, floatingOrigin, ActiveVehicle != null ? ActiveVehicle.transform : null);
            }

            BuildDriveHUD();

            if (nationalMap != null)
            {
                nationalMap.OnFastTravelRequested += HandleFastTravel;
                nationalMap.OnRoutePlanned += HandleRoutePlanned;
                nationalMap.OnMapVisibilityChanged += HandleMapVisibilityChanged;
                nationalMap.SetMapOpen(false);
                if (nationalMap.ActiveRoute != null) HandleRoutePlanned(nationalMap.ActiveRoute);
            }

            ShowToast("WELCOME TO REAL KENYA (1:20 ETS2) • PRESS [M] FOR FULL NATIONAL MAP • [W/A/S/D] DRIVE • [C] COCKPIT");
        }

        private void Update()
        {
            if (World == null) return;

            // Global [M] or [Tab] toggle for the full zoomable National Kenya Map!
            if (WasMapTogglePressed())
            {
                ToggleNationalMap();
            }
            else if (nationalMap != null && nationalMap.IsMapOpen && WasEscPressed())
            {
                nationalMap.SetMapOpen(false);
            }

            bool mapOpen = nationalMap != null && nationalMap.IsMapOpen;
            if (driveHudRoot != null) driveHudRoot.SetActive(!mapOpen);

            if (!mapOpen && WasNextBusPressed())
            {
                CycleNextCoach();
            }

            var veh = ActiveVehicle;
            if (veh != null && floatingOrigin != null)
            {
                // Shift floating origin cleanly when driving > 1,400 m from Unity (0,0,0)
                if (!mapOpen)
                {
                    var roots = new Transform[]
                    {
                        veh.transform,
                        streetCamera != null ? streetCamera.transform : null,
                    };
                    floatingOrigin.CheckAndShift(veh.transform, roots);
                }

                Vector2 playerW = floatingOrigin.SceneToWorldXZ(veh.transform.position);
                float heading = veh.transform.eulerAngles.y;

                // Keep streaming 512 m tiles seamlessly around the coach
                tileStreamer?.UpdateStreaming(playerW);
                nationalMap?.UpdatePlayerPose(playerW, heading);

                // Update live ETS2 corner GPS minimap & telemetry
                if (!mapOpen)
                {
                    UpdateDriveHud(veh, playerW, heading);
                }
            }

            // Toast fade
            if (toastTimer > 0f)
            {
                toastTimer -= Time.unscaledDeltaTime;
                if (toastBg != null) toastBg.gameObject.SetActive(toastTimer > 0f);
            }
        }

        public void ToggleNationalMap()
        {
            if (nationalMap == null) return;
            nationalMap.ToggleMap();
        }

        public void OpenFullMap()
        {
            if (nationalMap != null) nationalMap.SetMapOpen(true);
        }

        public void FastTravelToCity(string cityName)
        {
            if (World == null) return;
            var s = World.FindSettlementByName(cityName);
            if (s != null) HandleFastTravel(s.xz, s.name);
        }

        public void FastTravelToLatLon(double lat, double lon, string label)
        {
            if (World == null || World.Projection == null) return;
            Vector2 targetW = World.Projection.LatLonToWorld(lat, lon);
            HandleFastTravel(targetW, label);
        }

        private void HandleMapVisibilityChanged(bool mapOpen)
        {
            Time.timeScale = mapOpen ? 0f : 1f;
            if (driveHudRoot != null) driveHudRoot.SetActive(!mapOpen);
        }

        private void HandleRoutePlanned(KenyaPlannedRoute route)
        {
            if (miniMapVector != null)
            {
                miniMapVector.ActiveRoute = route;
                miniMapVector.MarkMapDirty();
            }
            if (route != null && route.IsValid)
            {
                ShowToast($"GPS ROUTE SET: {route.originLabel.ToUpperInvariant()} → {route.destinationLabel.ToUpperInvariant()} ({route.realDistanceKm:F0} KM REAL)");
            }
        }

        public void FastTravelToElevatedExpressway()
        {
            if (World == null || World.Projection == null) return;
            Vector2 targetW = World.Projection.LatLonToWorld(-1.2888, 36.8172);
            // Snap strictly onto a clean non-ramp, non-suppressed elevated Nairobi Expressway main viaduct segment (Layer >= 1)!
            int bestEdge = -1;
            int bestSeg = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < World.Edges.Length; i++)
            {
                var e = World.Edges[i];
                if (e.roadClass != RealRoadClass.Motorway || e.IsLinkRamp || e.IsMeshSuppressed || e.points == null || e.points.Length < 2) continue;
                if (World.Nodes[e.startNode].Layer <= 0 || World.Nodes[e.endNode].Layer <= 0) continue;
                for (int k = 0; k < e.points.Length - 1; k++)
                {
                    Vector2 mid = (e.points[k] + e.points[k + 1]) * 0.5f;
                    float d = Vector2.Distance(targetW, mid);
                    if (d < bestD) { bestD = d; bestEdge = i; bestSeg = k; }
                }
            }
            if (bestEdge < 0) return;
            var ed = World.Edges[bestEdge];
            Vector2 dir = (ed.points[bestSeg + 1] - ed.points[bestSeg]).normalized;
            Vector2 left = new Vector2(-dir.y, dir.x); // Keep-Left on unified 6-lane divided Expressway!
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            float medW = ed.MedianHalfWidthMeters();
            float laneOff = ed.IsDivided ? (medW + (ed.HalfWidthMeters() - medW) * 0.45f) : 0f;
            Vector2 posW = Vector2.Lerp(ed.points[bestSeg], ed.points[bestSeg + 1], 0.5f) + left * laneOff;
            float deckLift = World.Nodes[ed.startNode].DeckLiftMeters();
            trafficManager?.ClearAll();
            floatingOrigin.SetOriginImmediate(posW);
            tileStreamer.StreamImmediateAround(posW, immediateRadius: 1);
            PlaceVehicleAt(ActiveVehicle, posW, yaw, deckLift + 0.65f);
            if (streetCamera != null) streetCamera.SnapToTarget();
            ShowToast("ON ELEVATED NAIROBI EXPRESSWAY VIADUCT — CRUISING ABOVE UHURU HIGHWAY & NAIROBI CBD!");
        }

        private void HandleFastTravel(Vector2 targetWorldXZ, string label)
        {
            SnapToNearestRoadPose(targetWorldXZ, out Vector2 roadW, out float roadYaw, preferGround: true);
            trafficManager?.ClearAll();
            floatingOrigin.SetOriginImmediate(roadW);
            tileStreamer.StreamImmediateAround(roadW, immediateRadius: 1);
            PlaceVehicleAt(ActiveVehicle, roadW, roadYaw);
            if (streetCamera != null) streetCamera.SnapToTarget();
            ShowToast($"FAST TRAVELLED TO {label.ToUpperInvariant()} — ROAD STREAMED & READY TO DRIVE!");
        }

        public void CycleNextCoach()
        {
            if (fleet == null || fleet.Length <= 1) return;
            var cur = ActiveVehicle;
            Vector2 posW = cur != null ? floatingOrigin.SceneToWorldXZ(cur.transform.position) : floatingOrigin.OriginWorldXZ;
            float yaw = cur != null ? cur.transform.eulerAngles.y : 0f;
            int next = (ActiveVehicleIndex + 1) % fleet.Length;
            ActivateVehicle(next, posW, yaw);
            ShowToast($"SWITCHED COACH: {ActiveVehicle.displayName.ToUpperInvariant()}");
        }

        private void ActivateVehicle(int index, Vector2 worldXZ, float yawDeg)
        {
            if (fleet == null || fleet.Length == 0) return;
            ActiveVehicleIndex = Mathf.Clamp(index, 0, fleet.Length - 1);
            for (int i = 0; i < fleet.Length; i++)
            {
                if (fleet[i] != null) fleet[i].gameObject.SetActive(i == ActiveVehicleIndex);
            }
            var veh = ActiveVehicle;
            PlaceVehicleAt(veh, worldXZ, yawDeg);
            if (streetCamera != null)
            {
                streetCamera.SetTarget(veh);
                streetCamera.SnapToTarget();
            }
            trafficManager?.SetPlayerTransform(veh != null ? veh.transform : null);
        }

        private void PlaceVehicleAt(KenyaStreetVehicle veh, Vector2 worldXZ, float yawDeg, float extraLift = 0.55f)
        {
            if (veh == null) return;
            float y = KenyaRealWorldElevation.SampleElevationAtWorld(World, worldXZ) + extraLift;
            Vector3 scenePos = floatingOrigin.WorldToScene(worldXZ, y);
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            veh.transform.SetPositionAndRotation(scenePos, rot);
            var rb = veh.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = scenePos;
                rb.rotation = rot;
            }
        }

        private void SnapToNearestRoadPose(Vector2 targetW, out Vector2 roadW, out float roadYaw, bool preferGround = true)
        {
            roadW = targetW;
            roadYaw = 152f;
            int cx0 = Mathf.FloorToInt(targetW.x / KenyaWorldData.SpatialCellSize);
            int cz0 = Mathf.FloorToInt(targetW.y / KenyaWorldData.SpatialCellSize);

            int bestEdge = -1;
            int bestSeg = 0;
            float bestScore = float.MaxValue;

            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    var cellEdges = World.GetEdgesInCell(cx0 + dx, cz0 + dz);
                    for (int i = 0; i < cellEdges.Count; i++)
                    {
                        var e = World.Edges[cellEdges[i]];
                        if (e.points == null || e.points.Length < 2 || e.IsRoundabout || e.IsMeshSuppressed) continue;
                        // Buses, trailers & cargo spawn strictly on Open Major Bus/Cargo Routes!
                        if (!e.IsMajorHeavyRoute) continue;
                        bool isElev = World.Nodes[e.startNode].Layer > 0 || World.Nodes[e.endNode].Layer > 0;
                        if (preferGround && isElev) continue;
                        if (preferGround && e.roadClass == RealRoadClass.Motorway) continue;

                        for (int k = 0; k < e.points.Length - 1; k++)
                        {
                            Vector2 mid = (e.points[k] + e.points[k + 1]) * 0.5f;
                            if (World.FindContainingRoundabout(mid, 6f) != null) continue;
                            float d = Vector2.Distance(targetW, mid);
                            // Prefer Trunk / Primary wide boulevards cleanly near target
                            float classPenalty = e.roadClass <= RealRoadClass.Primary ? 0f : 35f;
                            float score = d + classPenalty;
                            if (score < bestScore)
                            {
                                bestScore = score;
                                bestEdge = cellEdges[i];
                                bestSeg = k;
                            }
                        }
                    }
                }
            }

            if (bestEdge < 0)
            {
                int nid = World.FindNearestNode(targetW, 12000f);
                if (nid >= 0) roadW = World.Nodes[nid].xz;
                return;
            }

            var edge = World.Edges[bestEdge];
            Vector2 p0 = edge.points[bestSeg];
            Vector2 p1 = edge.points[bestSeg + 1];
            Vector2 dir = (p1 - p0).normalized;
            Vector2 left = new Vector2(-dir.y, dir.x); // Keep-Left (Kenya LHT!)
            int lanes = edge.EffectiveLaneCount();
            float hw = edge.HalfWidthMeters();
            float medW = edge.MedianHalfWidthMeters();
            float maxSafeOff = Mathf.Max(0.4f, hw - 1.75f);
            float laneOff = edge.IsDivided
                ? Mathf.Min(maxSafeOff, medW + (hw - medW) * 0.44f)
                : (edge.IsOneWay
                    ? (lanes == 2 ? Mathf.Min(maxSafeOff, hw * 0.36f) : 0f)
                    : Mathf.Min(maxSafeOff, Mathf.Clamp(hw * 0.44f, 1.45f, 2.85f)));
            roadW = Vector2.Lerp(p0, p1, 0.48f) + left * laneOff;
            roadYaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
        }

        private void UpdateDriveHud(KenyaStreetVehicle veh, Vector2 playerW, float headingDeg)
        {
            if (speedText != null)
            {
                float kph = Mathf.Abs(veh.SpeedKmh);
                speedText.text = $"{kph:000}";
                speedText.color = kph > 84f ? new Color(1f, 0.30f, 0.26f, 1f) : Color.white;
            }
            if (gearText != null) gearText.text = $"GEAR {veh.GearLabel}";
            if (coachNameText != null) coachNameText.text = veh.displayName.ToUpperInvariant();

            if (miniMapVector != null)
            {
                miniMapVector.ViewCenterWorldXZ = playerW;
                miniMapVector.PixelsPerWorldMeter = 0.28f;
                miniMapVector.MarkMapDirty();
            }
            if (miniPlayerArrow != null)
            {
                miniPlayerArrow.localRotation = Quaternion.Euler(0f, 0f, -headingDeg);
            }

            if (Time.unscaledTime >= nextContextPoll)
            {
                nextContextPoll = Time.unscaledTime + 0.40f;
                UpdateLocationAndRouteTelemetry(playerW);
                if (tileStreamer != null && Time.unscaledTime >= nextGateToastTime && tileStreamer.IsNearRestrictedGate(playerW, 13.5f))
                {
                    nextGateToastTime = Time.unscaledTime + 6.5f;
                    ShowToast("RESTRICTED SIDE STREET (MAX 2.6m) — SMALL CARS ONLY • BUSES, TRAILERS & CARGO MUST USE MAJOR ROUTES!");
                }
            }
        }

        private void UpdateLocationAndRouteTelemetry(Vector2 playerW)
        {
            // Nearest settlement
            KenyaSettlement nearestTown = null;
            float bestTownD = float.MaxValue;
            for (int i = 0; i < World.Settlements.Length; i++)
            {
                float d = Vector2.Distance(playerW, World.Settlements[i].xz);
                if (d < bestTownD) { bestTownD = d; nearestTown = World.Settlements[i]; }
            }

            // Nearest road in current cell + check if elevated Nairobi Expressway is directly overhead / under our wheels!
            int cx = Mathf.FloorToInt(playerW.x / KenyaWorldData.SpatialCellSize);
            int cz = Mathf.FloorToInt(playerW.y / KenyaWorldData.SpatialCellSize);
            RoadEdge nearEdge = null;
            float bestEdgeD = float.MaxValue;
            bool underExpressway = false;
            float busHeightAboveGround = ActiveVehicle != null
                ? ActiveVehicle.transform.position.y - KenyaRealWorldElevation.SampleElevationAtWorld(World, playerW)
                : 0f;
            bool onElevatedDeck = busHeightAboveGround > 4.2f;

            var cellEdges = World.GetEdgesInCell(cx, cz);
            for (int i = 0; i < cellEdges.Count; i++)
            {
                var e = World.Edges[cellEdges[i]];
                bool eElev = World.Nodes[e.startNode].Layer > 0 || World.Nodes[e.endNode].Layer > 0;
                for (int k = 0; k < e.points.Length; k++)
                {
                    float d = Vector2.Distance(playerW, e.points[k]);
                    if (eElev && !onElevatedDeck && d < 24f) underExpressway = true;
                    if (eElev != onElevatedDeck && bestEdgeD < 45f) continue;
                    if (d < bestEdgeD) { bestEdgeD = d; nearEdge = e; }
                }
            }

            // Nearest recognisable Kenyan Landmark / Terminal / Hotel / District for clear place identity!
            KenyaPoi nearPoi = null;
            float bestPoiD = 420f;
            for (int i = 0; i < World.Pois.Length; i++)
            {
                var p = World.Pois[i];
                if (p.kind == KenyaPoiKind.RoadsidePickup) continue;
                float d = Vector2.Distance(playerW, p.xz);
                if (d < bestPoiD) { bestPoiD = d; nearPoi = p; }
            }

            if (roadBadgeText != null)
            {
                if (nearEdge != null)
                {
                    string code = onElevatedDeck ? "EXP"
                                : (string.IsNullOrEmpty(nearEdge.routeRef) ? nearEdge.roadClass.ToString().ToUpperInvariant() : nearEdge.routeRef);
                    string rname = string.IsNullOrEmpty(nearEdge.name) ? "Kenya Highway" : nearEdge.name;
                    string elevTag = onElevatedDeck ? " <color=#FFD644>(ELEVATED)</color>"
                                   : (underExpressway ? " <color=#6AE4FF>(UNDER EXPRESSWAY)</color>" : "");
                    roadBadgeText.text = $"<color=#4EE870>[{code}]</color>  {rname.ToUpperInvariant()}{elevTag}";
                }
                else
                {
                    roadBadgeText.text = "KENYA COUNTRYSIDE";
                }
            }

            if (locationText != null && nearestTown != null)
            {
                World.Projection.WorldToLatLon(playerW, out double lat, out double lon);
                float approxRealKm = bestTownD / Mathf.Max(0.01f, World.Projection.LocalScaleAtWorld(playerW)) / 1000f;
                var district = World.FindDistrictAt(playerW);
                var nearRbt = World.FindContainingRoundabout(playerW, 42f);
                string placePrefix = district != null
                    ? $"{district.city.ToUpperInvariant()} — {district.name.ToUpperInvariant()}"
                    : $"{nearestTown.name.ToUpperInvariant()} ({approxRealKm:F1} km)";
                CurrentPlaceLabelStatic = district != null
                    ? $"{district.name.ToUpperInvariant()}, {district.city.ToUpperInvariant()}"
                    : nearestTown.name.ToUpperInvariant();
                var activeRoute = nationalMap != null ? nationalMap.ActiveRoute : null;
                CurrentRouteDestinationStatic = (activeRoute != null && activeRoute.IsValid && !string.IsNullOrEmpty(activeRoute.destinationLabel))
                    ? activeRoute.destinationLabel.ToUpperInvariant()
                    : (nearestTown.name.Equals("Mombasa", System.StringComparison.OrdinalIgnoreCase) ? "NAIROBI" : "MOMBASA");
                string landmarkTag = (nearRbt != null && !string.IsNullOrEmpty(nearRbt.name))
                    ? $"  •  AT {nearRbt.name.ToUpperInvariant()}"
                    : (nearPoi != null ? $"  •  NEAR {nearPoi.name.ToUpperInvariant()}" : "");
                locationText.text = $"{placePrefix}{landmarkTag}  |  {nearestTown.biome}";

                if (nearPoi != null && bestPoiD < 135f && nearPoi.name != lastAnnouncedPoi)
                {
                    lastAnnouncedPoi = nearPoi.name;
                    ShowToast($"{nearPoi.name.ToUpperInvariant()}  —  {nearPoi.subtitle.ToUpperInvariant()}");
                }
                else if (bestTownD < 420f && nearestTown.name != lastAnnouncedTown)
                {
                    lastAnnouncedTown = nearestTown.name;
                    ShowToast($"ENTERING {nearestTown.name.ToUpperInvariant()} ({nearestTown.tier})");
                }
            }

            if (routeAdvisorText != null)
            {
                var route = nationalMap != null ? nationalMap.ActiveRoute : null;
                if (route != null && route.IsValid)
                {
                    // Measure exact remaining distance along the A* highway polyline!
                    var poly = route.worldPolyline;
                    int nearIdx = 0;
                    float bestSq = float.MaxValue;
                    for (int i = 0; i < poly.Count; i++)
                    {
                        float sq = (poly[i] - playerW).sqrMagnitude;
                        if (sq < bestSq) { bestSq = sq; nearIdx = i; }
                    }
                    float remWorldM = 0f;
                    for (int i = nearIdx; i < poly.Count - 1; i++)
                        remWorldM += Vector2.Distance(poly[i], poly[i + 1]);
                    float ratio = Mathf.Clamp01(remWorldM / Mathf.Max(1f, route.worldDistanceM));
                    float remRealKm = route.realDistanceKm * ratio;
                    int mins = Mathf.RoundToInt((remRealKm / 76f) * 60f);
                    routeAdvisorText.text =
                        $"GPS: <b>{route.originLabel} → {route.destinationLabel}</b>\n" +
                        $"Remaining: <b>{remRealKm:F1} km</b> real  (ETA {mins / 60}h {mins % 60:00}m)";
                }
                else
                {
                    routeAdvisorText.text = "No active GPS destination — Press <b>[M]</b> to plan any route across Kenya!";
                }
            }
        }

        public void ShowToast(string msg)
        {
            if (toastText != null) toastText.text = msg;
            if (toastBg != null) toastBg.gameObject.SetActive(true);
            toastTimer = 5.5f;
        }

        private void BuildDriveHUD()
        {
            var cgo = new GameObject("KenyaRealWorldDriveHUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            hudCanvas = cgo.GetComponent<Canvas>();
            if (Camera.main != null)
            {
                hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                hudCanvas.worldCamera = Camera.main;
                hudCanvas.planeDistance = 0.55f;
            }
            else
            {
                hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            hudCanvas.sortingOrder = 25;

            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            driveHudRoot = new GameObject("DriveHudRoot", typeof(RectTransform));
            driveHudRoot.transform.SetParent(cgo.transform, false);
            var drt = driveHudRoot.GetComponent<RectTransform>();
            drt.anchorMin = Vector2.zero;
            drt.anchorMax = Vector2.one;
            drt.offsetMin = Vector2.zero;
            drt.offsetMax = Vector2.zero;

            // TOP-CENTER TOAST BANNER
            var tPanel = CreatePanel("Toast", driveHudRoot.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-430f, -62f), new Vector2(430f, -18f), new Color(0.05f, 0.08f, 0.13f, 0.88f));
            toastBg = tPanel.GetComponent<Image>();
            toastText = CreateText("ToastTxt", tPanel.transform, "", 16f, FontStyles.Bold, new Color(1f, 0.90f, 0.35f, 1f), TextAlignmentOptions.Center);
            Stretch(toastText.rectTransform, 10f, 4f);

            // TOP-LEFT LOCATION & ROAD SHIELD STRIP (wider for Expressway & Landmark Identity!)
            var locCard = CreatePanel("RoadBanner", driveHudRoot.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -86f), new Vector2(680f, -18f), new Color(0.05f, 0.08f, 0.13f, 0.88f));
            roadBadgeText = CreateText("RoadBadge", locCard.transform, "[A8] MOMBASA ROAD", 18f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft);
            roadBadgeText.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            roadBadgeText.rectTransform.anchorMax = new Vector2(1f, 1f);
            roadBadgeText.rectTransform.offsetMin = new Vector2(14f, 0f);
            roadBadgeText.rectTransform.offsetMax = new Vector2(-12f, -4f);

            locationText = CreateText("LocSub", locCard.transform, "NAIROBI CBD • Highlands", 13f, FontStyles.Normal, new Color(0.75f, 0.86f, 0.95f, 1f), TextAlignmentOptions.MidlineLeft);
            locationText.rectTransform.anchorMin = new Vector2(0f, 0f);
            locationText.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            locationText.rectTransform.offsetMin = new Vector2(14f, 4f);
            locationText.rectTransform.offsetMax = new Vector2(-12f, 0f);

            // BOTTOM-LEFT ETS2 SPEEDOMETER & QUICK CONTROLS
            var dashCard = CreatePanel("DashCard", driveHudRoot.transform, Vector2.zero, Vector2.zero, new Vector2(18f, 18f), new Vector2(440f, 168f), new Color(0.05f, 0.08f, 0.13f, 0.88f));
            speedText = CreateText("Speed", dashCard.transform, "000", 54f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft);
            speedText.rectTransform.anchorMin = new Vector2(0f, 0.42f);
            speedText.rectTransform.anchorMax = new Vector2(0.38f, 1f);
            speedText.rectTransform.offsetMin = new Vector2(16f, 0f);
            speedText.rectTransform.offsetMax = Vector2.zero;

            var kphLbl = CreateText("Kph", dashCard.transform, "KM/H", 13f, FontStyles.Bold, new Color(0.65f, 0.78f, 0.90f, 1f), TextAlignmentOptions.MidlineLeft);
            kphLbl.rectTransform.anchorMin = new Vector2(0.36f, 0.72f);
            kphLbl.rectTransform.anchorMax = new Vector2(0.65f, 0.95f);
            kphLbl.rectTransform.offsetMin = Vector2.zero;
            kphLbl.rectTransform.offsetMax = Vector2.zero;

            gearText = CreateText("Gear", dashCard.transform, "GEAR D1", 18f, FontStyles.Bold, new Color(0.30f, 0.92f, 1f, 1f), TextAlignmentOptions.MidlineLeft);
            gearText.rectTransform.anchorMin = new Vector2(0.36f, 0.44f);
            gearText.rectTransform.anchorMax = new Vector2(0.96f, 0.74f);
            gearText.rectTransform.offsetMin = Vector2.zero;
            gearText.rectTransform.offsetMax = Vector2.zero;

            coachNameText = CreateText("Coach", dashCard.transform, "SCANIA MF 1200", 12.5f, FontStyles.Bold, new Color(1f, 0.84f, 0.30f, 1f), TextAlignmentOptions.MidlineLeft);
            coachNameText.rectTransform.anchorMin = new Vector2(0f, 0.27f);
            coachNameText.rectTransform.anchorMax = new Vector2(1f, 0.44f);
            coachNameText.rectTransform.offsetMin = new Vector2(16f, 0f);
            coachNameText.rectTransform.offsetMax = Vector2.zero;

            // Quick action bar inside bottom-left card
            var actRow = new GameObject("Actions", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            actRow.transform.SetParent(dashCard.transform, false);
            var art = actRow.GetComponent<RectTransform>();
            art.anchorMin = new Vector2(0f, 0f);
            art.anchorMax = new Vector2(1f, 0.27f);
            art.offsetMin = new Vector2(10f, 6f);
            art.offsetMax = new Vector2(-10f, -2f);
            var ahl = actRow.GetComponent<HorizontalLayoutGroup>();
            ahl.spacing = 6f;
            ahl.childControlWidth = true;
            ahl.childControlHeight = true;
            ahl.childForceExpandWidth = true;

            AddHudButton(actRow.transform, "FULL MAP [M]", new Color(0.10f, 0.50f, 0.34f, 1f), OpenFullMap);
            AddHudButton(actRow.transform, "CAMERA [C]", new Color(0.18f, 0.28f, 0.42f, 1f), () => streetCamera?.CycleMode());
            AddHudButton(actRow.transform, "EXPWAY", new Color(0.10f, 0.36f, 0.64f, 1f), FastTravelToElevatedExpressway);
            AddHudButton(actRow.transform, "MOMBASA", new Color(0.56f, 0.32f, 0.12f, 1f), () => FastTravelToCity("Mombasa"));

            // BOTTOM-RIGHT ETS2 ROUTE ADVISOR + LIVE REAL-KENYA GPS MINIMAP
            var advCard = CreatePanel("Ets2RouteAdvisor", driveHudRoot.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-392f, 18f), new Vector2(-18f, 336f), new Color(0.05f, 0.08f, 0.13f, 0.90f));

            var miniMask = CreatePanel("MiniMapViewport", advCard.transform, new Vector2(0f, 0.34f), new Vector2(1f, 1f), new Vector2(10f, 6f), new Vector2(-10f, -10f), new Color(0.06f, 0.10f, 0.15f, 1f));
            miniMask.AddComponent<RectMask2D>();

            var mvGo = new GameObject("MiniVectorMap", typeof(RectTransform), typeof(CanvasRenderer), typeof(KenyaMapVectorCanvas));
            mvGo.transform.SetParent(miniMask.transform, false);
            Stretch(mvGo.GetComponent<RectTransform>(), 0f, 0f);
            miniMapVector = mvGo.GetComponent<KenyaMapVectorCanvas>();
            miniMapVector.World = World;
            miniMapVector.PixelsPerWorldMeter = 0.28f;
            miniMapVector.raycastTarget = false;

            var arrowGo = new GameObject("MiniPlayerArrow", typeof(RectTransform), typeof(Image));
            arrowGo.transform.SetParent(miniMask.transform, false);
            miniPlayerArrow = arrowGo.GetComponent<RectTransform>();
            miniPlayerArrow.anchorMin = new Vector2(0.5f, 0.5f);
            miniPlayerArrow.anchorMax = new Vector2(0.5f, 0.5f);
            miniPlayerArrow.sizeDelta = new Vector2(14f, 14f);
            var aImg = arrowGo.GetComponent<Image>();
            aImg.sprite = circleSprite;
            aImg.color = new Color(1f, 0.25f, 0.22f, 1f);
            aImg.raycastTarget = false;
            var nose = CreatePanel("Nose", miniPlayerArrow, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-2.5f, -2f), new Vector2(2.5f, 7f), new Color(1f, 0.94f, 0.30f, 1f));
            nose.GetComponent<Image>().raycastTarget = false;

            routeAdvisorText = CreateText("RouteInfo", advCard.transform, "GPS: Nairobi → Mombasa", 13.5f, FontStyles.Normal, Color.white, TextAlignmentOptions.MidlineLeft);
            routeAdvisorText.textWrappingMode = TextWrappingModes.Normal;
            routeAdvisorText.rectTransform.anchorMin = new Vector2(0f, 0.14f);
            routeAdvisorText.rectTransform.anchorMax = new Vector2(1f, 0.34f);
            routeAdvisorText.rectTransform.offsetMin = new Vector2(12f, 2f);
            routeAdvisorText.rectTransform.offsetMax = new Vector2(-12f, -2f);

            var openMapBtn = AddHudButton(advCard.transform, "OPEN FULL KENYA MAP & ROUTE PLANNER  [M]", new Color(0.08f, 0.48f, 0.62f, 1f), OpenFullMap);
            var omrt = openMapBtn.GetComponent<RectTransform>();
            omrt.anchorMin = new Vector2(0f, 0f);
            omrt.anchorMax = new Vector2(1f, 0.14f);
            omrt.offsetMin = new Vector2(10f, 8f);
            omrt.offsetMax = new Vector2(-10f, -2f);
        }

        private GameObject CreatePanel(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
            var img = go.GetComponent<Image>();
            img.sprite = solidSprite;
            img.color = col;
            return go;
        }

        private Button AddHudButton(Transform parent, string label, Color col, System.Action onClick)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = solidSprite;
            img.color = col;
            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var t = CreateText("T", go.transform, label, 12f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            Stretch(t.rectTransform, 4f, 2f);
            return btn;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, FontStyles style, Color col, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = col;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void Stretch(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private static Sprite CreateSolidSprite()
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateCircleSprite(int sz)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            float half = (sz - 1) * 0.5f;
            float r = half - 0.8f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float d = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.8f)));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
        }

        private static bool WasMapTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && (Keyboard.current.mKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.M) || Input.GetKeyDown(KeyCode.Tab);
#endif
        }

        private static bool WasEscPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        private static bool WasNextBusPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.V);
#endif
        }
    }
}

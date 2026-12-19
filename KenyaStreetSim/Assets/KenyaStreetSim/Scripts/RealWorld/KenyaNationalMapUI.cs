using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim.RealWorld
{
    /// <summary>
    /// ETS2-Style Interactive National Kenya Map & A* Route Planner (P1 Deliverable).
    /// Driven 100% by the real OpenStreetMap-baked KenyaWorldData so Map == 3D World exactly.
    /// Features smooth cursor-anchored zoom/pan from full-Kenya (1,100 km) down to Nairobi CBD
    /// and Mombasa Island street grids, decluttered tiered city labels, KeNHA route shields,
    /// realistic Bus Terminal / Town Stage / Highway Hotel / Weighbridge / Fuel / Landmark pins,
    /// and click-to-plan A* routing across Kenya's real trunk highway network.
    /// </summary>
    public sealed class KenyaNationalMapUI : MonoBehaviour
    {
        public static KenyaNationalMapUI Instance { get; private set; }

        public KenyaWorldData World { get; private set; }
        public KenyaPlannedRoute ActiveRoute { get; private set; }
        public bool IsMapOpen { get; private set; } = true;
        public bool StartClosedInDriveMode { get; set; } = false;

        public event Action<KenyaPlannedRoute> OnRoutePlanned;
        public event Action<Vector2, string> OnFastTravelRequested;
        public event Action<bool> OnMapVisibilityChanged;

        private Canvas rootCanvas;
        private GameObject backdropRoot;
        private RectTransform mapViewport;
        private KenyaMapVectorCanvas vectorCanvas;
        private RectTransform overlayRoot;
        private Sprite solidSprite;
        private Sprite circleSprite;

        // Live player bus marker
        private bool hasPlayerPose;
        private Vector2 playerWorldXZ;
        private float playerHeadingDeg;
        private RectTransform playerArrowRt;

        // Zoom & Pan state
        private Vector2 viewCenterXZ;
        private float zoomPxPerM = 0.015f;
        private float minZoom = 0.006f;
        private float maxZoom = 2.4f;
        private bool isDragging;
        private Vector2 lastDragMouse;

        // Route selection state
        private int originNodeId = -1;
        private string originLabel = "Nairobi";
        private Vector2 originXZ;
        private int destNodeId = -1;
        private string destLabel = "";
        private Vector2 destXZ;

        private string selectedTitle = "Nairobi";
        private string selectedSubtitle = "Capital City — Major Bus Hub";
        private Vector2 selectedXZ;
        private int selectedNodeId = -1;
        private float selectedLat, selectedLon;

        // Layer filter toggles
        private bool showTerminals = true;
        private bool showStages = true;
        private bool showHotels = true;
        private bool showWeighbridges = true;
        private bool showFuel = false;
        private bool showLandmarks = true;

        // Inspector & Route HUD text
        private TextMeshProUGUI statusCursorText;
        private TextMeshProUGUI statsBadgeText;
        private TextMeshProUGUI inspectorTitleText;
        private TextMeshProUGUI inspectorBodyText;
        private TextMeshProUGUI routeSummaryText;

        // Pooled overlay markers & labels
        private sealed class LabelPoolItem
        {
            public GameObject go;
            public RectTransform rt;
            public Image bg;
            public TextMeshProUGUI tmp;
        }
        private sealed class PinPoolItem
        {
            public GameObject go;
            public RectTransform rt;
            public Image dot;
            public Button btn;
            public int targetKind; // 0 = settlement, 1 = poi
            public int targetIndex;
        }

        private readonly List<LabelPoolItem> labelPool = new List<LabelPoolItem>();
        private readonly List<PinPoolItem> pinPool = new List<PinPoolItem>();
        private readonly List<Rect> placedLabelRects = new List<Rect>(256);

        private RectTransform originPinRt;
        private RectTransform destPinRt;
        private RectTransform selectedRingRt;

        // Precomputed representative KeNHA highway shield anchors (routeRef -> list of anchor worldXZ)
        private struct RouteShieldAnchor
        {
            public string code;
            public Vector2 xz;
            public RealRoadClass roadClass;
        }
        private readonly List<RouteShieldAnchor> routeShields = new List<RouteShieldAnchor>();

        private bool overlayDirty = true;

        private void Awake()
        {
            Instance = this;
            World = KenyaWorldData.LoadDefault();
            if (World == null)
            {
                Debug.LogError("[KenyaNationalMapUI] Failed to load KenyaWorldData.");
                return;
            }

            solidSprite = CreateSolidSprite();
            circleSprite = CreateCircleSprite(32);
            BuildRouteShieldAnchors();
            BuildUI();

            // Default origin = Nairobi, default demo route = Nairobi -> Mombasa along A109
            var nairobi = World.FindSettlementByName("Nairobi");
            if (nairobi != null)
            {
                originNodeId = nairobi.nearestNodeId;
                originLabel = nairobi.name;
                originXZ = nairobi.xz;
                SelectSettlement(nairobi);
            }

            FocusAllKenya();
            PlanRouteBetweenCities("Nairobi", "Mombasa");
            if (StartClosedInDriveMode)
            {
                SetMapOpen(false);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void SetMapOpen(bool open)
        {
            IsMapOpen = open;
            if (backdropRoot != null) backdropRoot.SetActive(open);
            if (open)
            {
                overlayDirty = true;
                if (vectorCanvas != null) vectorCanvas.MarkMapDirty();
            }
            OnMapVisibilityChanged?.Invoke(open);
        }

        public void ToggleMap() => SetMapOpen(!IsMapOpen);

        public void UpdatePlayerPose(Vector2 worldXZ, float headingDeg)
        {
            hasPlayerPose = true;
            playerWorldXZ = worldXZ;
            playerHeadingDeg = headingDeg;
            if (IsMapOpen && playerArrowRt != null && mapViewport != null)
            {
                Rect r = mapViewport.rect;
                UpdateEndpointPin(playerArrowRt, true, playerWorldXZ, r.width * 0.5f, r.height * 0.5f);
                playerArrowRt.localRotation = Quaternion.Euler(0f, 0f, -playerHeadingDeg);
            }
        }

        private void Update()
        {
            if (World == null || mapViewport == null) return;
            if (!IsMapOpen) return;
            HandlePanAndZoom();
            UpdateCursorReadout();
            if (overlayDirty)
            {
                overlayDirty = false;
                RebuildOverlays();
            }
        }

        public void FocusAllKenya()
        {
            if (World == null || mapViewport == null) return;
            Vector2 mid = (World.WorldMinXZ + World.WorldMaxXZ) * 0.5f;
            Vector2 span = World.WorldMaxXZ - World.WorldMinXZ;
            Rect r = mapViewport.rect;
            float vw = Mathf.Max(400f, r.width > 10f ? r.width : 1280f);
            float vh = Mathf.Max(300f, r.height > 10f ? r.height : 720f);
            float zx = (vw * 0.88f) / Mathf.Max(1000f, span.x);
            float zy = (vh * 0.88f) / Mathf.Max(1000f, span.y);
            minZoom = Mathf.Min(zx, zy) * 0.72f;
            SetCamera(mid, Mathf.Min(zx, zy));
        }

        public void FocusCity(string cityName, float targetZoom = 0.65f)
        {
            if (World == null) return;
            var s = World.FindSettlementByName(cityName);
            if (s == null) return;
            SelectSettlement(s);
            SetCamera(s.xz, Mathf.Clamp(targetZoom, minZoom, maxZoom));
        }

        public void FocusWorldPoint(Vector2 worldXZ, float targetZoom)
        {
            SetCamera(worldXZ, Mathf.Clamp(targetZoom, minZoom, maxZoom));
        }

        public void PlanRouteBetweenCities(string fromName, string toName)
        {
            if (World == null) return;
            var a = World.FindSettlementByName(fromName);
            var b = World.FindSettlementByName(toName);
            if (a == null || b == null) return;

            originNodeId = World.FindNearestMajorNode(a.xz, 6000f);
            originLabel = a.name;
            originXZ = a.xz;
            destNodeId = World.FindNearestMajorNode(b.xz, 6000f);
            destLabel = b.name;
            destXZ = b.xz;
            RunRoutePlanner();
        }

        public void SetCamera(Vector2 centerXZ, float zoom)
        {
            viewCenterXZ = centerXZ;
            zoomPxPerM = Mathf.Clamp(zoom, minZoom, maxZoom);
            if (vectorCanvas != null)
            {
                vectorCanvas.ViewCenterWorldXZ = viewCenterXZ;
                vectorCanvas.PixelsPerWorldMeter = zoomPxPerM;
                vectorCanvas.MarkMapDirty();
            }
            overlayDirty = true;
        }

        private void RunRoutePlanner()
        {
            if (World == null || originNodeId < 0 || destNodeId < 0) return;
            ActiveRoute = KenyaRoadRouter.PlanRoute(World, originNodeId, destNodeId, originLabel, destLabel);
            if (vectorCanvas != null)
            {
                vectorCanvas.ActiveRoute = ActiveRoute;
                vectorCanvas.MarkMapDirty();
            }
            overlayDirty = true;
            UpdateRouteSummaryUI();
            OnRoutePlanned?.Invoke(ActiveRoute);
        }

        private void ClearRoute()
        {
            ActiveRoute = null;
            destNodeId = -1;
            destLabel = "";
            if (vectorCanvas != null)
            {
                vectorCanvas.ActiveRoute = null;
                vectorCanvas.MarkMapDirty();
            }
            overlayDirty = true;
            UpdateRouteSummaryUI();
            OnRoutePlanned?.Invoke(ActiveRoute);
        }

        private void HandlePanAndZoom()
        {
            Vector2 mousePos = GetMousePosition();
            Camera uiCam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
            bool overMap = RectTransformUtility.RectangleContainsScreenPoint(mapViewport, mousePos, uiCam);

            float scroll = GetMouseScrollY();
            if (overMap && Mathf.Abs(scroll) > 0.01f)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(mapViewport, mousePos, uiCam, out Vector2 localBefore);
                Vector2 worldUnderMouse = vectorCanvas.LocalToWorld(localBefore);
                float factor = scroll > 0f ? 1.24f : (1f / 1.24f);
                float newZoom = Mathf.Clamp(zoomPxPerM * factor, minZoom, maxZoom);
                Vector2 newCenter = worldUnderMouse - localBefore / newZoom;
                SetCamera(newCenter, newZoom);
            }

            // Keyboard zoom (+/-)
            if (WasKeyPressed(KeyCode.Equals, KeyCode.KeypadPlus))
                SetCamera(viewCenterXZ, zoomPxPerM * 1.35f);
            else if (WasKeyPressed(KeyCode.Minus, KeyCode.KeypadMinus))
                SetCamera(viewCenterXZ, zoomPxPerM / 1.35f);

            bool leftDown = GetMouseButtonDown(0);
            bool leftHeld = GetMouseButton(0);
            bool leftUp = GetMouseButtonUp(0);

            if (leftDown && overMap && !IsPointerOverInteractiveButton(mousePos))
            {
                isDragging = true;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(mapViewport, mousePos, uiCam, out lastDragMouse);
            }
            if (isDragging && leftHeld)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(mapViewport, mousePos, uiCam, out Vector2 curLocal);
                Vector2 delta = curLocal - lastDragMouse;
                if (delta.sqrMagnitude > 0.25f)
                {
                    lastDragMouse = curLocal;
                    SetCamera(viewCenterXZ - delta / Mathf.Max(zoomPxPerM, 1e-6f), zoomPxPerM);
                }
            }
            if (leftUp) isDragging = false;
        }

        private bool IsPointerOverInteractiveButton(Vector2 screenPos)
        {
            if (EventSystem.current == null) return false;
            var ped = new PointerEventData(EventSystem.current) { position = screenPos };
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ped, results);
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].gameObject.GetComponentInParent<Button>() != null) return true;
            }
            return false;
        }

        private void UpdateCursorReadout()
        {
            if (statusCursorText == null || World == null) return;
            Vector2 mousePos = GetMousePosition();
            Camera uiCam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
            if (!RectTransformUtility.RectangleContainsScreenPoint(mapViewport, mousePos, uiCam)) return;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(mapViewport, mousePos, uiCam, out Vector2 local);
            Vector2 wxz = vectorCanvas.LocalToWorld(local);
            World.Projection.WorldToLatLon(wxz, out double lat, out double lon);
            float localScale = World.Projection.LocalScaleAtWorld(wxz);
            float ratio = 1f / Mathf.Max(localScale, 0.001f);
            float realKmPer100Px = (100f / Mathf.Max(zoomPxPerM, 1e-5f)) / Mathf.Max(localScale, 0.001f) / 1000f;
            statusCursorText.text =
                $"GPS: {lat:F4}°, {lon:F4}°  |  Local Scale: 1:{ratio:F1}  |  100px ≈ {realKmPer100Px:F1} km  |  Map data © OpenStreetMap contributors (ODbL)";
        }

        private void BuildRouteShieldAnchors()
        {
            routeShields.Clear();
            if (World == null) return;

            // Group highway edges by KeNHA routeRef (A109, A104, A2, A1, B3, B8, C...) and pick spaced anchor points
            var placedByRef = new Dictionary<string, List<Vector2>>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < World.Edges.Length; i++)
            {
                var e = World.Edges[i];
                if (e.roadClass > RealRoadClass.Primary) continue;
                if (string.IsNullOrEmpty(e.routeRef) || e.routeRef.Length > 6) continue;
                if (e.points == null || e.points.Length < 2) continue;

                Vector2 mid = e.points[e.points.Length / 2];
                if (!placedByRef.TryGetValue(e.routeRef, out var list))
                {
                    list = new List<Vector2>();
                    placedByRef[e.routeRef] = list;
                }
                bool tooClose = false;
                for (int k = 0; k < list.Count; k++)
                {
                    if (Vector2.Distance(list[k], mid) < 4200f) { tooClose = true; break; }
                }
                if (tooClose) continue;
                list.Add(mid);
                routeShields.Add(new RouteShieldAnchor { code = e.routeRef, xz = mid, roadClass = e.roadClass });
            }
        }

        private void RebuildOverlays()
        {
            if (World == null || overlayRoot == null) return;
            Rect viewRect = mapViewport.rect;
            float halfW = viewRect.width * 0.5f - 10f;
            float halfH = viewRect.height * 0.5f - 10f;

            placedLabelRects.Clear();
            int usedLabels = 0;
            int usedPins = 0;

            // 1. Origin, Destination & Live Player Bus pins
            UpdateEndpointPin(originPinRt, originNodeId >= 0, originXZ, halfW, halfH);
            UpdateEndpointPin(destPinRt, destNodeId >= 0, destXZ, halfW, halfH);
            UpdateEndpointPin(selectedRingRt, selectedNodeId >= 0, selectedXZ, halfW, halfH);
            if (playerArrowRt != null)
            {
                UpdateEndpointPin(playerArrowRt, hasPlayerPose, playerWorldXZ, halfW, halfH);
                playerArrowRt.localRotation = Quaternion.Euler(0f, 0f, -playerHeadingDeg);
            }

            // 1b. Maritime & East Africa Cartographic Labels (INDIAN OCEAN, LAKE VICTORIA, LAKE TURKANA, neighboring nations!)
            if (World.Projection != null)
            {
                var waterLabels = new (double lat, double lon, string txt, float sz, Color col)[]
                {
                    (-3.45, 41.35, "I N D I A N   O C E A N", 17f, new Color(0.55f, 0.86f, 1.00f, 0.92f)),
                    (-1.10, 33.40, "LAKE VICTORIA",           14f, new Color(0.55f, 0.86f, 1.00f, 0.92f)),
                    ( 3.55, 36.05, "LAKE TURKANA",            11f, new Color(0.55f, 0.86f, 1.00f, 0.88f)),
                    (-3.55, 36.20, "TANZANIA",                13f, new Color(0.58f, 0.66f, 0.74f, 0.55f)),
                    ( 1.25, 33.45, "UGANDA",                  13f, new Color(0.58f, 0.66f, 0.74f, 0.55f)),
                    ( 4.65, 39.20, "ETHIOPIA",                13f, new Color(0.58f, 0.66f, 0.74f, 0.55f)),
                    ( 1.50, 41.80, "SOMALIA",                 12f, new Color(0.58f, 0.66f, 0.74f, 0.55f)),
                    ( 4.85, 34.45, "SOUTH SUDAN",             12f, new Color(0.58f, 0.66f, 0.74f, 0.55f)),
                };
                for (int i = 0; i < waterLabels.Length; i++)
                {
                    var wl = waterLabels[i];
                    Vector2 wPos = World.Projection.LatLonToWorld(wl.lat, wl.lon);
                    Vector2 lp = vectorCanvas.WorldToLocal(wPos);
                    if (Mathf.Abs(lp.x) > halfW || Mathf.Abs(lp.y) > halfH) continue;
                    TryPlaceDeclutteredLabel(ref usedLabels, lp, wl.txt, wl.sz, wl.col, new Color(0f, 0f, 0f, 0f), bold: true, force: i < 2);
                }
            }

            // 2. Settlements (tiered by zoom so full-Kenya stays super clean and cities expand smoothly!)
            SettlementTier maxTier = SettlementTier.RegionalTown;
            if (zoomPxPerM >= 0.14f) maxTier = SettlementTier.TradingCentre;
            else if (zoomPxPerM >= 0.045f) maxTier = SettlementTier.Town;

            // Major Cities first, then Regional Towns, Towns, Trading Centres
            for (int tierInt = 0; tierInt <= (int)maxTier; tierInt++)
            {
                SettlementTier tier = (SettlementTier)tierInt;
                for (int i = 0; i < World.Settlements.Length; i++)
                {
                    var s = World.Settlements[i];
                    if (s.tier != tier) continue;
                    Vector2 lp = vectorCanvas.WorldToLocal(s.xz);
                    if (Mathf.Abs(lp.x) > halfW || Mathf.Abs(lp.y) > halfH) continue;

                    float pinSize = tier switch
                    {
                        SettlementTier.MajorCity => 12f,
                        SettlementTier.RegionalTown => 8.5f,
                        SettlementTier.Town => 6.5f,
                        _ => 5f,
                    };
                    Color pinCol = tier switch
                    {
                        SettlementTier.MajorCity => new Color(1f, 0.92f, 0.35f, 1f),
                        SettlementTier.RegionalTown => new Color(0.95f, 0.96f, 0.98f, 0.95f),
                        SettlementTier.Town => new Color(0.75f, 0.84f, 0.92f, 0.85f),
                        _ => new Color(0.62f, 0.72f, 0.78f, 0.75f),
                    };

                    if (usedPins < 260)
                    {
                        PlacePin(ref usedPins, lp, pinSize, pinCol, 0, i);
                    }

                    float fontSize = tier switch
                    {
                        SettlementTier.MajorCity => 15.5f,
                        SettlementTier.RegionalTown => 12.0f,
                        SettlementTier.Town => 10.5f,
                        _ => 9.5f,
                    };
                    Color textCol = tier == SettlementTier.MajorCity
                        ? new Color(1f, 0.96f, 0.80f, 1f)
                        : (tier == SettlementTier.RegionalTown ? Color.white : new Color(0.80f, 0.86f, 0.92f, 0.92f));
                    string text = tier == SettlementTier.MajorCity ? s.name.ToUpperInvariant() : s.name;
                    Vector2 lblPos = lp + new Vector2(0f, pinSize * 0.5f + 10f);
                    TryPlaceDeclutteredLabel(ref usedLabels, lblPos, text, fontSize, textCol,
                        tier == SettlementTier.MajorCity ? new Color(0.06f, 0.09f, 0.14f, 0.78f) : new Color(0.05f, 0.07f, 0.11f, 0.55f),
                        bold: tier <= SettlementTier.RegionalTown, force: tier == SettlementTier.MajorCity);
                }
            }

            // 3. KeNHA Route Shields (A109, A104, A2, A1, B3, B8...)
            for (int i = 0; i < routeShields.Count; i++)
            {
                var sh = routeShields[i];
                if (sh.roadClass > RealRoadClass.Trunk && zoomPxPerM < 0.035f) continue;
                Vector2 lp = vectorCanvas.WorldToLocal(sh.xz);
                if (Mathf.Abs(lp.x) > halfW || Mathf.Abs(lp.y) > halfH) continue;
                Color shieldBg = sh.code.StartsWith("A")
                    ? new Color(0.08f, 0.44f, 0.22f, 0.92f)   // Authentic KeNHA dark green A-road shield!
                    : new Color(0.14f, 0.36f, 0.54f, 0.88f);  // B-road teal-blue shield
                TryPlaceDeclutteredLabel(ref usedLabels, lp, sh.code, 10.5f, Color.white, shieldBg, bold: true, force: false);
            }

            // 4. Realistic POIs (Terminals, Stages, Hotels, Weighbridges, Truck Stops, Fuel, Airports, Landmarks)
            for (int i = 0; i < World.Pois.Length; i++)
            {
                var p = World.Pois[i];
                if (!ShouldDisplayPoi(p.kind)) continue;
                Vector2 lp = vectorCanvas.WorldToLocal(p.xz);
                if (Mathf.Abs(lp.x) > halfW || Mathf.Abs(lp.y) > halfH) continue;

                Color col = GetPoiColor(p.kind);
                float sz = p.kind == KenyaPoiKind.BusTerminal ? 11f
                         : p.kind == KenyaPoiKind.Airport ? 10.5f
                         : p.kind == KenyaPoiKind.HighwayHotel ? 9.5f
                         : p.kind == KenyaPoiKind.Weighbridge ? 9f
                         : 8f;

                if (usedPins < 320)
                {
                    PlacePin(ref usedPins, lp, sz, col, 1, i);
                }

                // Show POI labels cleanly when zoomed in or for high-priority landmarks/hotels/terminals
                bool showLabel = (p.kind == KenyaPoiKind.Landmark && zoomPxPerM >= 0.30f)
                              || (p.kind == KenyaPoiKind.BusTerminal && zoomPxPerM >= 0.08f)
                              || (p.kind == KenyaPoiKind.HighwayHotel && zoomPxPerM >= 0.045f)
                              || (p.kind == KenyaPoiKind.Weighbridge && zoomPxPerM >= 0.06f)
                              || (p.kind == KenyaPoiKind.Airport && zoomPxPerM >= 0.05f)
                              || (p.kind == KenyaPoiKind.FuelStation && zoomPxPerM >= 0.28f);
                if (showLabel)
                {
                    string prefix = p.kind switch
                    {
                        KenyaPoiKind.BusTerminal => "[BUS] ",
                        KenyaPoiKind.HighwayHotel => "[HOTEL] ",
                        KenyaPoiKind.Weighbridge => "[WB] ",
                        KenyaPoiKind.Airport => "[AIR] ",
                        KenyaPoiKind.FuelStation => "[FUEL] ",
                        _ => "",
                    };
                    TryPlaceDeclutteredLabel(ref usedLabels, lp + new Vector2(0f, -12f),
                        prefix + p.name, 9.5f, col, new Color(0.04f, 0.06f, 0.10f, 0.78f), bold: p.kind == KenyaPoiKind.BusTerminal, force: false);
                }
            }

            // Hide unused pooled items
            for (int i = usedLabels; i < labelPool.Count; i++) labelPool[i].go.SetActive(false);
            for (int i = usedPins; i < pinPool.Count; i++) pinPool[i].go.SetActive(false);
        }

        private bool ShouldDisplayPoi(KenyaPoiKind kind)
        {
            return kind switch
            {
                KenyaPoiKind.BusTerminal => showTerminals,
                KenyaPoiKind.TownStage => showStages && zoomPxPerM >= 0.03f,
                KenyaPoiKind.RoadsidePickup => showStages && zoomPxPerM >= 0.12f,
                KenyaPoiKind.HighwayHotel => showHotels,
                KenyaPoiKind.Weighbridge => showWeighbridges,
                KenyaPoiKind.TruckStop => showWeighbridges && zoomPxPerM >= 0.03f,
                KenyaPoiKind.FuelStation => showFuel && zoomPxPerM >= 0.04f,
                KenyaPoiKind.Airport => zoomPxPerM >= 0.014f,
                KenyaPoiKind.Landmark => showLandmarks && zoomPxPerM >= 0.22f,
                KenyaPoiKind.Viewpoint => showHotels,
                _ => false,
            };
        }

        private static Color GetPoiColor(KenyaPoiKind kind) => kind switch
        {
            KenyaPoiKind.BusTerminal => new Color(0.14f, 0.92f, 0.56f, 1f),   // Emerald green: Major Bus Terminal
            KenyaPoiKind.TownStage => new Color(0.32f, 0.80f, 0.76f, 0.90f),
            KenyaPoiKind.RoadsidePickup => new Color(0.45f, 0.72f, 0.82f, 0.80f),
            KenyaPoiKind.HighwayHotel => new Color(1.00f, 0.62f, 0.18f, 1f),  // Warm amber: Highway Hotel
            KenyaPoiKind.Weighbridge => new Color(0.96f, 0.28f, 0.28f, 1f),   // Crimson: KeNHA Weighbridge
            KenyaPoiKind.TruckStop => new Color(0.90f, 0.44f, 0.26f, 0.95f),
            KenyaPoiKind.FuelStation => new Color(0.98f, 0.86f, 0.18f, 0.95f),
            KenyaPoiKind.Airport => new Color(0.45f, 0.78f, 1.00f, 1f),
            KenyaPoiKind.Landmark => new Color(0.88f, 0.56f, 1.00f, 1f),      // Royal violet: City Landmark
            _ => new Color(0.75f, 0.95f, 0.60f, 1f),
        };

        private void UpdateEndpointPin(RectTransform rt, bool visible, Vector2 wxz, float halfW, float halfH)
        {
            if (rt == null) return;
            if (!visible) { rt.gameObject.SetActive(false); return; }
            Vector2 lp = vectorCanvas.WorldToLocal(wxz);
            bool inside = Mathf.Abs(lp.x) <= halfW + 16f && Mathf.Abs(lp.y) <= halfH + 16f;
            rt.gameObject.SetActive(inside);
            if (inside) rt.anchoredPosition = lp;
        }

        private void PlacePin(ref int idx, Vector2 localPos, float size, Color col, int targetKind, int targetIndex)
        {
            PinPoolItem item;
            if (idx < pinPool.Count)
            {
                item = pinPool[idx];
            }
            else
            {
                var go = new GameObject($"MapPin_{idx}", typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(overlayRoot, false);
                var rt = go.GetComponent<RectTransform>();
                var img = go.GetComponent<Image>();
                img.sprite = circleSprite;
                var btn = go.GetComponent<Button>();
                btn.transition = Selectable.Transition.None;
                item = new PinPoolItem { go = go, rt = rt, dot = img, btn = btn };
                var captured = item;
                btn.onClick.AddListener(() => OnPinClicked(captured.targetKind, captured.targetIndex));
                pinPool.Add(item);
            }
            idx++;
            item.targetKind = targetKind;
            item.targetIndex = targetIndex;
            item.rt.anchoredPosition = localPos;
            item.rt.sizeDelta = new Vector2(size, size);
            item.dot.color = col;
            item.go.SetActive(true);
        }

        private void TryPlaceDeclutteredLabel(
            ref int idx, Vector2 pos, string text, float fontSize, Color textCol, Color bgCol, bool bold, bool force)
        {
            if (idx >= 260) return;
            float estW = Mathf.Clamp(text.Length * (fontSize * 0.58f) + 10f, 26f, 220f);
            float estH = fontSize + 6f;
            Rect r = new Rect(pos.x - estW * 0.5f, pos.y - estH * 0.5f, estW, estH);

            if (!force)
            {
                for (int i = 0; i < placedLabelRects.Count; i++)
                {
                    if (placedLabelRects[i].Overlaps(r)) return;
                }
            }
            placedLabelRects.Add(r);

            LabelPoolItem item;
            if (idx < labelPool.Count)
            {
                item = labelPool[idx];
            }
            else
            {
                var go = new GameObject($"MapLbl_{idx}", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(overlayRoot, false);
                var rt = go.GetComponent<RectTransform>();
                var bg = go.GetComponent<Image>();
                bg.sprite = solidSprite;
                bg.raycastTarget = false;

                var tgo = new GameObject("T", typeof(RectTransform), typeof(TextMeshProUGUI));
                tgo.transform.SetParent(go.transform, false);
                var trt = tgo.GetComponent<RectTransform>();
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = new Vector2(4f, 1f);
                trt.offsetMax = new Vector2(-4f, -1f);
                var tmp = tgo.GetComponent<TextMeshProUGUI>();
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.raycastTarget = false;

                item = new LabelPoolItem { go = go, rt = rt, bg = bg, tmp = tmp };
                labelPool.Add(item);
            }
            idx++;
            item.rt.anchoredPosition = pos;
            item.rt.sizeDelta = new Vector2(estW, estH);
            item.bg.color = bgCol;
            item.tmp.text = text;
            item.tmp.fontSize = fontSize;
            item.tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            item.tmp.color = textCol;
            item.go.SetActive(true);
        }

        private void OnPinClicked(int targetKind, int targetIndex)
        {
            if (targetKind == 0 && targetIndex >= 0 && targetIndex < World.Settlements.Length)
            {
                SelectSettlement(World.Settlements[targetIndex]);
            }
            else if (targetKind == 1 && targetIndex >= 0 && targetIndex < World.Pois.Length)
            {
                SelectPoi(World.Pois[targetIndex]);
            }
        }

        private void SelectSettlement(KenyaSettlement s)
        {
            selectedTitle = s.name;
            string popStr = s.population > 0 ? $"Pop: {s.population:N0}" : "Highway Settlement";
            selectedSubtitle = $"{s.tier} • {s.biome} • {popStr}";
            selectedXZ = s.xz;
            selectedNodeId = s.nearestNodeId;
            selectedLat = s.lat;
            selectedLon = s.lon;
            UpdateInspectorUI();
            overlayDirty = true;
        }

        private void SelectPoi(KenyaPoi p)
        {
            selectedTitle = p.name;
            selectedSubtitle = $"{p.kind} • {p.subtitle}";
            selectedXZ = p.xz;
            selectedNodeId = p.nearestNodeId;
            selectedLat = p.lat;
            selectedLon = p.lon;
            UpdateInspectorUI();
            overlayDirty = true;
        }

        private void UpdateInspectorUI()
        {
            if (inspectorTitleText != null) inspectorTitleText.text = selectedTitle;
            if (inspectorBodyText != null)
            {
                inspectorBodyText.text =
                    $"{selectedSubtitle}\nGPS: {selectedLat:F4}°, {selectedLon:F4}°\nWorld XZ: ({selectedXZ.x / 1000f:F2} km, {selectedXZ.y / 1000f:F2} km)";
            }
        }

        private void UpdateRouteSummaryUI()
        {
            if (routeSummaryText == null) return;
            if (ActiveRoute == null || !ActiveRoute.IsValid)
            {
                routeSummaryText.text =
                    $"Origin: <b>{originLabel}</b>\nSelect any Kenyan city, bus terminal or highway hotel on the map and click <b>PLAN ROUTE TO HERE</b>.";
                return;
            }
            int hrs = Mathf.FloorToInt(ActiveRoute.estimatedMinutes / 60f);
            int mins = Mathf.RoundToInt(ActiveRoute.estimatedMinutes % 60f);
            string corridors = ActiveRoute.mainCorridors.Count > 0 ? string.Join(" → ", ActiveRoute.mainCorridors) : "National Network";
            float gameDriveMin = (ActiveRoute.worldDistanceM / 1000f) / 80f * 60f;
            routeSummaryText.text =
                $"<b>{ActiveRoute.originLabel}  →  {ActiveRoute.destinationLabel}</b>\n" +
                $"Real Distance: <b>{ActiveRoute.realDistanceKm:F1} km</b>  (Real ETA: {hrs}h {mins:00}m)\n" +
                $"1:20 World Drive: <b>{ActiveRoute.worldDistanceM / 1000f:F2} km</b>  (~{gameDriveMin:F0} min @ 80 km/h)\n" +
                $"Highways: <color=#5CE8FF>{corridors}</color>";
        }

        private void BuildUI()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }

            var cgo = new GameObject("KenyaNationalMapCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            rootCanvas = cgo.GetComponent<Canvas>();
            if (Camera.main != null)
            {
                rootCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                rootCanvas.worldCamera = Camera.main;
                rootCanvas.planeDistance = 0.45f;
            }
            else
            {
                rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            rootCanvas.sortingOrder = 50;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Root dark slate ocean backdrop
            var bg = CreatePanel("Backdrop", cgo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.055f, 0.085f, 0.125f, 1f));
            backdropRoot = bg;

            // Map viewport (fills left + center, leaving 360px right inspector panel, 56px top bar, 38px footer)
            var vpObj = CreatePanel("MapViewport", bg.transform, Vector2.zero, Vector2.one, new Vector2(0f, 38f), new Vector2(-360f, -56f), new Color(0.065f, 0.105f, 0.155f, 1f));
            vpObj.AddComponent<RectMask2D>();
            mapViewport = vpObj.GetComponent<RectTransform>();

            // Vector map canvas
            var vecGo = new GameObject("VectorMap", typeof(RectTransform), typeof(CanvasRenderer), typeof(KenyaMapVectorCanvas));
            vecGo.transform.SetParent(vpObj.transform, false);
            var vecRt = vecGo.GetComponent<RectTransform>();
            vecRt.anchorMin = Vector2.zero;
            vecRt.anchorMax = Vector2.one;
            vecRt.offsetMin = Vector2.zero;
            vecRt.offsetMax = Vector2.zero;
            vectorCanvas = vecGo.GetComponent<KenyaMapVectorCanvas>();
            vectorCanvas.World = World;
            vectorCanvas.raycastTarget = false;

            // Overlay root for pins & labels
            var ovGo = new GameObject("Overlays", typeof(RectTransform));
            ovGo.transform.SetParent(vpObj.transform, false);
            overlayRoot = ovGo.GetComponent<RectTransform>();
            overlayRoot.anchorMin = new Vector2(0.5f, 0.5f);
            overlayRoot.anchorMax = new Vector2(0.5f, 0.5f);
            overlayRoot.sizeDelta = Vector2.zero;

            // Special markers (Origin green ring, Destination cyan ring, Selected amber ring, Live Player Bus arrow)
            originPinRt = CreateRingMarker("OriginPin", overlayRoot, 18f, new Color(0.15f, 0.95f, 0.45f, 1f));
            destPinRt = CreateRingMarker("DestPin", overlayRoot, 18f, new Color(0.12f, 0.92f, 1.00f, 1f));
            selectedRingRt = CreateRingMarker("SelectedRing", overlayRoot, 22f, new Color(1.00f, 0.78f, 0.18f, 0.85f));
            playerArrowRt = CreateRingMarker("PlayerBusMarker", overlayRoot, 16f, new Color(1.00f, 0.24f, 0.24f, 1f));
            var pNose = CreatePanel("Nose", playerArrowRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-3f, -2f), new Vector2(3f, 8f), new Color(1f, 0.95f, 0.3f, 1f));
            pNose.GetComponent<Image>().raycastTarget = false;

            // TOP HEADER BAR
            var topBar = CreatePanel("TopBar", bg.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -56f), Vector2.zero, new Color(0.04f, 0.06f, 0.10f, 0.96f));
            var titleTmp = CreateText("Title", topBar.transform, "REPUBLIC OF KENYA — REAL ROAD NETWORK (1:20 ETS2 SCALE)", 20f, FontStyles.Bold, new Color(0.98f, 0.82f, 0.28f, 1f));
            var titleRt = titleTmp.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 0f);
            titleRt.anchorMax = new Vector2(0f, 1f);
            titleRt.pivot = new Vector2(0f, 0.5f);
            titleRt.anchoredPosition = new Vector2(18f, 0f);
            titleRt.sizeDelta = new Vector2(640f, 0f);

            // Quick camera jump buttons in top bar
            var jumpBar = new GameObject("QuickJumps", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            jumpBar.transform.SetParent(topBar.transform, false);
            var jrt = jumpBar.GetComponent<RectTransform>();
            jrt.anchorMin = new Vector2(1f, 0f);
            jrt.anchorMax = new Vector2(1f, 1f);
            jrt.pivot = new Vector2(1f, 0.5f);
            jrt.anchoredPosition = new Vector2(-14f, 0f);
            jrt.sizeDelta = new Vector2(960f, -14f);
            var jhl = jumpBar.GetComponent<HorizontalLayoutGroup>();
            jhl.spacing = 6f;
            jhl.childControlWidth = true;
            jhl.childControlHeight = true;
            jhl.childForceExpandWidth = true;

            AddToolbarButton(jumpBar.transform, "ALL KENYA", new Color(0.16f, 0.42f, 0.26f, 1f), FocusAllKenya);
            AddToolbarButton(jumpBar.transform, "NAIROBI CBD", new Color(0.18f, 0.26f, 0.38f, 1f), () => FocusCity("Nairobi", 0.90f));
            AddToolbarButton(jumpBar.transform, "MOMBASA", new Color(0.14f, 0.34f, 0.44f, 1f), () => FocusCity("Mombasa", 0.72f));
            AddToolbarButton(jumpBar.transform, "KISUMU", new Color(0.18f, 0.26f, 0.38f, 1f), () => FocusCity("Kisumu", 0.55f));
            AddToolbarButton(jumpBar.transform, "NAKURU", new Color(0.18f, 0.26f, 0.38f, 1f), () => FocusCity("Nakuru", 0.55f));
            AddToolbarButton(jumpBar.transform, "ELDORET", new Color(0.18f, 0.26f, 0.38f, 1f), () => FocusCity("Eldoret", 0.55f));
            AddToolbarButton(jumpBar.transform, "A109 CORRIDOR", new Color(0.42f, 0.26f, 0.14f, 1f), () =>
            {
                var n = World.FindSettlementByName("Nairobi");
                var m = World.FindSettlementByName("Mombasa");
                if (n != null && m != null) SetCamera((n.xz + m.xz) * 0.5f, 0.042f);
            });
            AddToolbarButton(jumpBar.transform, "+", new Color(0.22f, 0.28f, 0.36f, 1f), () => SetCamera(viewCenterXZ, zoomPxPerM * 1.45f));
            AddToolbarButton(jumpBar.transform, "-", new Color(0.22f, 0.28f, 0.36f, 1f), () => SetCamera(viewCenterXZ, zoomPxPerM / 1.45f));
            AddToolbarButton(jumpBar.transform, "DRIVE [M]", new Color(0.68f, 0.22f, 0.18f, 1f), () => SetMapOpen(false));

            // RIGHT INSPECTOR & ROUTE PLANNER SIDEBAR
            var side = CreatePanel("RightSidebar", bg.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-360f, 38f), new Vector2(0f, -56f), new Color(0.05f, 0.075f, 0.115f, 0.98f));
            var svl = side.AddComponent<VerticalLayoutGroup>();
            svl.padding = new RectOffset(14, 14, 10, 10);
            svl.spacing = 6f;
            svl.childControlWidth = true;
            svl.childControlHeight = true;
            svl.childForceExpandWidth = true;
            svl.childForceExpandHeight = false;

            // Stats summary badge
            int termCount = 0, hotelCount = 0, wbCount = 0, fuelCount = 0;
            float totalKm = 0f;
            for (int i = 0; i < World.Edges.Length; i++) totalKm += World.Edges[i].realLengthKm;
            for (int i = 0; i < World.Pois.Length; i++)
            {
                if (World.Pois[i].kind == KenyaPoiKind.BusTerminal) termCount++;
                else if (World.Pois[i].kind == KenyaPoiKind.HighwayHotel) hotelCount++;
                else if (World.Pois[i].kind == KenyaPoiKind.Weighbridge) wbCount++;
                else if (World.Pois[i].kind == KenyaPoiKind.FuelStation) fuelCount++;
            }
            statsBadgeText = CreateSidebarCard(side.transform, "NATIONAL NETWORK DATA",
                $"Roads: <b>{totalKm:N0} km</b> real ({World.Edges.Length:N0} segments)\n" +
                $"Settlements: <b>{World.Settlements.Length}</b>  |  Major Terminals: <b>{termCount}</b>\n" +
                $"Highway Hotels: <b>{hotelCount}</b>  |  Weighbridges: <b>{wbCount}</b>  |  Fuel: <b>{fuelCount}</b>", 78f);

            // Active Route card
            routeSummaryText = CreateSidebarCard(side.transform, "ETS2 A* ROUTE PLANNER", "", 108f);

            // Selected Place / POI inspector card
            var inspCard = CreatePanel("InspectorCard", side.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.085f, 0.12f, 0.175f, 1f));
            inspCard.AddComponent<LayoutElement>().preferredHeight = 166f;
            var ivl = inspCard.AddComponent<VerticalLayoutGroup>();
            ivl.padding = new RectOffset(10, 10, 6, 6);
            ivl.spacing = 4f;
            ivl.childControlWidth = true;
            ivl.childControlHeight = true;
            ivl.childForceExpandWidth = true;
            ivl.childForceExpandHeight = false;

            inspectorTitleText = CreateText("SelTitle", inspCard.transform, "Nairobi", 17f, FontStyles.Bold, new Color(1f, 0.90f, 0.35f, 1f));
            inspectorTitleText.gameObject.AddComponent<LayoutElement>().preferredHeight = 20f;
            inspectorBodyText = CreateText("SelBody", inspCard.transform, "", 12f, FontStyles.Normal, new Color(0.84f, 0.90f, 0.95f, 1f));
            inspectorBodyText.textWrappingMode = TextWrappingModes.Normal;
            inspectorBodyText.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;

            var btnRow = new GameObject("RouteBtns", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            btnRow.transform.SetParent(inspCard.transform, false);
            btnRow.AddComponent<LayoutElement>().preferredHeight = 28f;
            var bhl = btnRow.GetComponent<HorizontalLayoutGroup>();
            bhl.spacing = 6f;
            bhl.childControlWidth = true;
            bhl.childControlHeight = true;
            bhl.childForceExpandWidth = true;
            AddToolbarButton(btnRow.transform, "SET ORIGIN", new Color(0.14f, 0.44f, 0.28f, 1f), () =>
            {
                if (selectedNodeId >= 0)
                {
                    originNodeId = selectedNodeId;
                    originLabel = selectedTitle;
                    originXZ = selectedXZ;
                    if (destNodeId >= 0) RunRoutePlanner();
                    else { overlayDirty = true; UpdateRouteSummaryUI(); }
                }
            });
            AddToolbarButton(btnRow.transform, "PLAN ROUTE", new Color(0.08f, 0.48f, 0.62f, 1f), () =>
            {
                if (selectedNodeId >= 0)
                {
                    destNodeId = selectedNodeId;
                    destLabel = selectedTitle;
                    destXZ = selectedXZ;
                    RunRoutePlanner();
                }
            });

            var ftBtn = AddToolbarButton(inspCard.transform, "FAST TRAVEL / DRIVE HERE", new Color(0.76f, 0.46f, 0.10f, 1f), () =>
            {
                if (selectedNodeId >= 0)
                {
                    OnFastTravelRequested?.Invoke(selectedXZ, selectedTitle);
                    SetMapOpen(false);
                }
            });
            ftBtn.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

            // Famous Kenyan Bus Corridors quick-test buttons
            var corrHdr = CreateText("CorrHdr", side.transform, "KENYA COACH CORRIDORS (REAL A*)", 12.5f, FontStyles.Bold, new Color(0.65f, 0.80f, 0.95f, 1f));
            corrHdr.gameObject.AddComponent<LayoutElement>().preferredHeight = 18f;

            var presets = new (string a, string b, string lbl)[]
            {
                ("Nairobi", "Mombasa", "A8 (A109): Nairobi → Mombasa"),
                ("Nairobi", "Kisumu",  "A8/B1: Nairobi → Kisumu"),
                ("Nairobi", "Eldoret", "A8 (A104): Nairobi → Eldoret"),
                ("Nairobi", "Malaba",  "A8: Nairobi → Malaba Border"),
                ("Nairobi", "Kisii",   "B3: Nairobi → Narok → Kisii"),
                ("Nairobi", "Nyeri",   "A2: Nairobi → Nyeri / Mt Kenya"),
                ("Nairobi", "Garissa", "A3: Nairobi → Garissa"),
                ("Nairobi", "Moyale",  "A2 North: Nairobi → Moyale"),
                ("Mombasa", "Malindi", "B8 Coast: Mombasa → Malindi"),
            };
            for (int i = 0; i < presets.Length; i++)
            {
                var p = presets[i];
                var b = AddToolbarButton(side.transform, p.lbl, new Color(0.11f, 0.16f, 0.24f, 1f), () => PlanRouteBetweenCities(p.a, p.b));
                b.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;
            }

            // Layer toggles
            var lyrHdr = CreateText("LyrHdr", side.transform, "MAP LAYERS", 12.5f, FontStyles.Bold, new Color(0.65f, 0.80f, 0.95f, 1f));
            lyrHdr.gameObject.AddComponent<LayoutElement>().preferredHeight = 16f;

            var grid = new GameObject("LayerGrid", typeof(RectTransform), typeof(GridLayoutGroup));
            grid.transform.SetParent(side.transform, false);
            grid.AddComponent<LayoutElement>().preferredHeight = 82f;
            var glg = grid.GetComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(160f, 23f);
            glg.spacing = new Vector2(6f, 5f);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 2;

            AddLayerToggle(grid.transform, "Terminals", () => showTerminals, v => { showTerminals = v; overlayDirty = true; });
            AddLayerToggle(grid.transform, "Town Stages", () => showStages, v => { showStages = v; overlayDirty = true; });
            AddLayerToggle(grid.transform, "Hotels", () => showHotels, v => { showHotels = v; overlayDirty = true; });
            AddLayerToggle(grid.transform, "Weighbridges", () => showWeighbridges, v => { showWeighbridges = v; overlayDirty = true; });
            AddLayerToggle(grid.transform, "Fuel Stations", () => showFuel, v => { showFuel = v; overlayDirty = true; });
            AddLayerToggle(grid.transform, "Landmarks", () => showLandmarks, v => { showLandmarks = v; overlayDirty = true; });

            var clrBtn = AddToolbarButton(side.transform, "CLEAR ROUTE", new Color(0.35f, 0.16f, 0.18f, 1f), ClearRoute);
            clrBtn.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

            // BOTTOM STATUS BAR (GPS, scale, attribution)
            var footer = CreatePanel("FooterBar", bg.transform, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 38f), new Color(0.035f, 0.055f, 0.09f, 0.98f));
            statusCursorText = CreateText("CursorReadout", footer.transform,
                "Scroll zoom • Drag pan • Gold/Blue = Open Major Bus & Cargo Routes • Grey = Small Cars Only (Max 2.6m) • © OpenStreetMap contributors",
                13f, FontStyles.Normal, new Color(0.74f, 0.84f, 0.92f, 1f));
            var frt = statusCursorText.rectTransform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(16f, 0f);
            frt.offsetMax = new Vector2(-16f, 0f);
        }

        private TextMeshProUGUI CreateSidebarCard(Transform parent, string title, string initialBody, float height)
        {
            var card = CreatePanel("Card_" + title, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.08f, 0.115f, 0.165f, 1f));
            card.AddComponent<LayoutElement>().preferredHeight = height;
            var vl = card.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(10, 10, 8, 8);
            vl.spacing = 4f;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;

            var h = CreateText("H", card.transform, title, 12f, FontStyles.Bold, new Color(0.62f, 0.80f, 0.96f, 1f));
            h.gameObject.AddComponent<LayoutElement>().preferredHeight = 16f;
            var b = CreateText("B", card.transform, initialBody, 12.5f, FontStyles.Normal, Color.white);
            b.textWrappingMode = TextWrappingModes.Normal;
            b.gameObject.AddComponent<LayoutElement>().preferredHeight = height - 32f;
            return b;
        }

        private void AddLayerToggle(Transform parent, string label, Func<bool> getter, Action<bool> setter)
        {
            var btn = AddToolbarButton(parent, "", Color.gray, null);
            var img = btn.GetComponent<Image>();
            var tmp = btn.GetComponentInChildren<TextMeshProUGUI>();
            void Refresh()
            {
                bool on = getter();
                img.color = on ? new Color(0.14f, 0.42f, 0.30f, 1f) : new Color(0.16f, 0.18f, 0.22f, 1f);
                tmp.text = (on ? "● " : "○ ") + label;
            }
            btn.onClick.AddListener(() => { setter(!getter()); Refresh(); });
            Refresh();
        }

        private Button AddToolbarButton(Transform parent, string label, Color bgCol, Action onClick)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = solidSprite;
            img.color = bgCol;
            var btn = go.GetComponent<Button>();
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            var t = CreateText("T", go.transform, label, 12f, FontStyles.Bold, Color.white);
            t.alignment = TextAlignmentOptions.Center;
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(4f, 2f);
            t.rectTransform.offsetMax = new Vector2(-4f, -2f);
            return btn;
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

        private RectTransform CreateRingMarker(string name, Transform parent, float size, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            img.sprite = circleSprite;
            img.color = col;
            img.raycastTarget = false;
            go.SetActive(false);
            return rt;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, FontStyles style, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = col;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.raycastTarget = false;
            return tmp;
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
                    float a = Mathf.Clamp01(r - d + 0.8f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
        }

        private static Vector2 GetMousePosition()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
            return Input.mousePosition;
#endif
        }

        private static float GetMouseScrollY()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
#else
            return Input.mouseScrollDelta.y;
#endif
        }

        private static bool GetMouseButtonDown(int btn)
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current == null) return false;
            return btn == 0 ? Mouse.current.leftButton.wasPressedThisFrame : Mouse.current.rightButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(btn);
#endif
        }

        private static bool GetMouseButton(int btn)
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current == null) return false;
            return btn == 0 ? Mouse.current.leftButton.isPressed : Mouse.current.rightButton.isPressed;
#else
            return Input.GetMouseButton(btn);
#endif
        }

        private static bool GetMouseButtonUp(int btn)
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current == null) return false;
            return btn == 0 ? Mouse.current.leftButton.wasReleasedThisFrame : Mouse.current.rightButton.wasReleasedThisFrame;
#else
            return Input.GetMouseButtonUp(btn);
#endif
        }

        private static bool WasKeyPressed(KeyCode a, KeyCode b)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null) return false;
            if (a == KeyCode.Equals) return Keyboard.current.equalsKey.wasPressedThisFrame || Keyboard.current.numpadPlusKey.wasPressedThisFrame;
            if (a == KeyCode.Minus) return Keyboard.current.minusKey.wasPressedThisFrame || Keyboard.current.numpadMinusKey.wasPressedThisFrame;
            return false;
#else
            return Input.GetKeyDown(a) || Input.GetKeyDown(b);
#endif
        }
    }
}

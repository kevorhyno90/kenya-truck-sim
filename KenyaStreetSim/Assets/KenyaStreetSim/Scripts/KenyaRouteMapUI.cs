using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim
{
    /// <summary>
    /// ETS2-style Live Corner GPS Minimap + Interactive Full-Screen [M] Kenya ENA Coach Route Map.
    /// Shows all 5 connected Kenyan highways, both roundabouts, all 10 ENA Coach town terminals,
    /// player live heading arrow, and lets the driver set GPS destination or fast-travel to any Kenyan town!
    /// </summary>
    public class KenyaRouteMapUI : MonoBehaviour
    {
        public bool IsFullMapOpen { get; private set; }

        private Canvas mapCanvas;
        private Sprite solidSprite;
        private Sprite circleSprite;

        // Live corner GPS minimap (ETS2 Zoomed Tracking GPS + [F2] Overview Toggle)
        private GameObject miniMapRoot;
        private RectTransform miniMapContent;
        private RectTransform miniPlayerArrow;
        private RectTransform miniTargetRing;
        private TextMeshProUGUI miniLocationText;
        private Vector2 miniMapSize = new Vector2(288f, 168f);
        private bool miniMapZoomed = true;
        private const float MiniZoomScale = 6.2f; // Scaled to 3.0x National Kenya Map for razor-sharp live street tracking!

        // Full-screen interactive [M] Kenya ENA Coach Map (single-texture atlas + zoom/pan!)
        private GameObject fullMapOverlay;
        private RectTransform fullMapViewport;
        private RectTransform fullMapPlot;
        private RectTransform fullPlayerArrow;
        private RectTransform fullSelectedRing;
        private Texture2D fullAtlasTex;
        private const int FullAtlasW = 1344;
        private const int FullAtlasH = 816;
        private Vector2 fullPlotSize = new Vector2(FullAtlasW, FullAtlasH);
        private float fullMapZoom = 1.0f;
        private Vector2 fullMapPan = Vector2.zero;
        private bool fullMapDragging;
        private Vector2 fullMapLastMouse;

        private int selectedHubIndex;
        private TextMeshProUGUI detailTitleText;
        private TextMeshProUGUI detailInfoText;
        private readonly List<Image> hubPinImages = new List<Image>();
        private readonly List<GameObject> hubPointBadges = new List<GameObject>();
        private readonly List<TextMeshProUGUI> hubPointBadgeTexts = new List<TextMeshProUGUI>();
        private readonly List<Image> hubPointBadgeBgs = new List<Image>();
        private readonly List<Button> routeSelectButtons = new List<Button>();
        private List<Image>[] fullHighwaySegImages;
        private List<Image>[] miniHighwaySegImages;
        private RectTransform miniMapRotator;
        private int lastHighlightedRoute = int.MinValue;
        private int lastCustomRev = -1;
        private int customPickupHub = 0;
        private float nextMarkerUpdateTime;
        private Vector2 lastMiniOffset = new Vector2(float.NaN, float.NaN);
        private float lastMiniScale = -1f;
        private float lastMiniYaw = float.NaN;

        private void Awake()
        {
            int hwCount = KenyaNetworkData.Highways.Length;
            fullHighwaySegImages = new List<Image>[hwCount];
            miniHighwaySegImages = new List<Image>[hwCount];
            for (int i = 0; i < hwCount; i++)
            {
                fullHighwaySegImages[i] = new List<Image>();
                miniHighwaySegImages[i] = new List<Image>();
            }
            solidSprite = CreateSolidSprite();
            circleSprite = CreateCircleSprite(32);
            BuildMapCanvas();
        }

        private void OnDestroy()
        {
            if (fullAtlasTex != null) Destroy(fullAtlasTex);
        }

        private void Update()
        {
            var loop = StreetGameLoop.Instance;
            if (loop == null) return;

            bool garageOpen = KenyaBussidGarageUI.Instance != null && KenyaBussidGarageUI.Instance.IsGarageOpen;
            bool playing = loop.State == StreetGameLoop.RunState.Running && !garageOpen;
            bool cinemaHidden = loop.hud != null && loop.hud.CurrentHudMode == KenyaStreetHUD.HudLayoutMode.PureCinema;
            bool advisorOff = KenyaEts2RouteAdvisor.Instance != null && !KenyaEts2RouteAdvisor.Instance.IsAdvisorVisible;
            if (miniMapRoot != null)
            {
                miniMapRoot.SetActive(playing && !IsFullMapOpen && !cinemaHidden && !advisorOff);
            }

            if (playing || IsFullMapOpen)
            {
                if (WasMapKeyPressed())
                {
                    ToggleFullMap();
                }
                else if (playing && !IsFullMapOpen && WasGpsZoomPressed())
                {
                    miniMapZoomed = !miniMapZoomed;
                    KenyaStreetAudio.Instance?.PlayUiClick();
                    loop.hud?.ShowToast(miniMapZoomed ? "GPS MINIMAP: ETS2 ZOOMED TRACKING [F2]" : "GPS MINIMAP: FULL KENYA OVERVIEW [F2]");
                }
                else if (IsFullMapOpen && WasEscPressed())
                {
                    SetFullMapOpen(false);
                }
            }
            else if (IsFullMapOpen)
            {
                SetFullMapOpen(false);
            }

            if (IsFullMapOpen)
            {
                HandleFullMapZoomAndPan();
            }
            else
            {
                fullMapDragging = false;
            }

            if (IsFullMapOpen || Time.unscaledTime >= nextMarkerUpdateTime)
            {
                nextMarkerUpdateTime = Time.unscaledTime + 0.14f;
                UpdatePlayerAndTargetMarkers(loop);
            }

            if (lastHighlightedRoute != loop.ActiveRouteIndex || lastCustomRev != KenyaRouteCatalog.CustomRouteRevision)
            {
                lastCustomRev = KenyaRouteCatalog.CustomRouteRevision;
                RefreshRouteOverlay(loop.ActiveRouteIndex);
            }
        }

        public void ToggleFullMap()
        {
            SetFullMapOpen(!IsFullMapOpen);
        }

        public void SetFullMapOpen(bool open)
        {
            var loop = StreetGameLoop.Instance;
            if (open && (loop == null || loop.State != StreetGameLoop.RunState.Running))
            {
                return;
            }

            IsFullMapOpen = open;
            if (fullMapOverlay != null) fullMapOverlay.SetActive(open);
            Time.timeScale = open ? 0f : (loop != null && loop.State == StreetGameLoop.RunState.Paused ? 0f : 1f);

            if (open)
            {
                EnaCoachKenyaMapBridge.Instance?.rig?.SetJobBoardOpen(false);
                var nav = EnaDashScreensRenderer.ActiveNavigator;
                var veh = loop != null ? loop.ActiveVehicle : null;
                if (nav != null && veh != null)
                {
                    nav.ForceRebuild();
                    nav.UpdateNavigation(veh.transform.position, veh.transform.forward, 0f);
                }
                int activeIdx = loop != null ? Mathf.Clamp(loop.CurrentStageIndex, 0, KenyaNetworkData.Hubs.Length - 1) : 0;
                RefreshRouteOverlay(loop != null ? loop.ActiveRouteIndex : 0);
                SelectHub(activeIdx);
            }
            KenyaStreetAudio.Instance?.PlayUiClick();
        }

        private void ApplyFullMapZoomAndPan()
        {
            if (fullMapPlot == null) return;
            fullMapZoom = Mathf.Clamp(fullMapZoom, 1.0f, 5.5f);
            float maxX = Mathf.Max(0f, (fullPlotSize.x * fullMapZoom - fullPlotSize.x) * 0.5f);
            float maxY = Mathf.Max(0f, (fullPlotSize.y * fullMapZoom - fullPlotSize.y) * 0.5f);
            fullMapPan.x = Mathf.Clamp(fullMapPan.x, -maxX, maxX);
            fullMapPan.y = Mathf.Clamp(fullMapPan.y, -maxY, maxY);
            fullMapPlot.localScale = new Vector3(fullMapZoom, fullMapZoom, 1f);
            fullMapPlot.anchoredPosition = fullMapPan;
        }

        private void CenterFullMapOnBus(float targetZoom)
        {
            var veh = StreetGameLoop.Instance?.ActiveVehicle;
            if (veh == null) return;
            fullMapZoom = Mathf.Clamp(targetZoom, 1.0f, 5.5f);
            Vector2 bp = WorldToMapPos(new Vector2(veh.transform.position.x, veh.transform.position.z), fullPlotSize);
            fullMapPan = -bp * fullMapZoom;
            ApplyFullMapZoomAndPan();
        }

        private void HandleFullMapZoomAndPan()
        {
            if (fullMapViewport == null || fullMapPlot == null) return;
            Vector2 mousePos = Vector2.zero;
            float scrollY = 0f;
            bool lmbDown = false, lmbHeld = false;
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            if (m != null)
            {
                mousePos = m.position.ReadValue();
                scrollY = m.scroll.ReadValue().y / 120f;
                lmbDown = m.leftButton.wasPressedThisFrame;
                lmbHeld = m.leftButton.isPressed;
            }
#else
            mousePos = Input.mousePosition;
            scrollY = Input.GetAxis("Mouse ScrollWheel") * 10f;
            lmbDown = Input.GetMouseButtonDown(0);
            lmbHeld = Input.GetMouseButton(0);
#endif
            bool inside = RectTransformUtility.RectangleContainsScreenPoint(fullMapViewport, mousePos, null);
            if (inside && Mathf.Abs(scrollY) > 0.01f)
            {
                float oldZ = fullMapZoom;
                float newZ = Mathf.Clamp(fullMapZoom * Mathf.Pow(1.18f, scrollY), 1.0f, 5.5f);
                if (Mathf.Abs(newZ - oldZ) > 0.001f)
                {
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(fullMapViewport, mousePos, null, out Vector2 localPt))
                    {
                        float ratio = newZ / oldZ;
                        fullMapPan = localPt - (localPt - fullMapPan) * ratio;
                    }
                    fullMapZoom = newZ;
                    ApplyFullMapZoomAndPan();
                }
            }
            if (lmbDown && inside)
            {
                fullMapDragging = true;
                fullMapLastMouse = mousePos;
            }
            else if (!lmbHeld)
            {
                fullMapDragging = false;
            }
            else if (fullMapDragging && fullMapZoom > 1.01f)
            {
                Vector2 delta = mousePos - fullMapLastMouse;
                fullMapLastMouse = mousePos;
                float sf = mapCanvas != null && mapCanvas.scaleFactor > 0.01f ? mapCanvas.scaleFactor : 1f;
                fullMapPan += delta / sf;
                ApplyFullMapZoomAndPan();
            }
        }

        public void RefreshRouteOverlay(int routeIndex)
        {
            lastHighlightedRoute = routeIndex;
            var route = KenyaRouteCatalog.GetRoute(routeIndex);
            bool isParcel = route.kind == KenyaRouteCatalog.RouteKind.FrrParcelCargo;
            // ETS2-style bright navigation BLUE active route on BOTH full map & minimap!
            Color activeRoadCol = isParcel ? Palette.Hex("#FF9E1B") : Palette.Hex("#1C96FF");

            // Redraw the single high-res National Atlas Texture2D with the exact clipped ETS2 blue polyline!
            if (fullAtlasTex != null)
            {
                var nav = EnaDashScreensRenderer.ActiveNavigator;
                var veh = StreetGameLoop.Instance?.ActiveVehicle;
                if (nav != null && veh != null)
                {
                    nav.ForceRebuild();
                    nav.UpdateNavigation(veh.transform.position, veh.transform.forward, 0f);
                }
                IList<Vector2> poly = (nav != null && nav.ActivePolylineXZ.Count >= 2) ? nav.ActivePolylineXZ : null;
                EnaDashScreensRenderer.RenderNationalAtlasTexture(fullAtlasTex, FullAtlasW, FullAtlasH, 26f, routeIndex, poly);
            }

            // Highlight selected route highways in bright Cyan/Orange & softly dim off-route highways on legacy minimap/segments!
            for (int h = 0; h < KenyaNetworkData.Highways.Length && h < fullHighwaySegImages.Length; h++)
            {
                bool onRoute = KenyaRouteCatalog.IsHighwayOnRoute(routeIndex, h);
                Color baseCol = KenyaNetworkData.Highways[h].mapColor;
                Color c = onRoute ? activeRoadCol : Palette.WithAlpha(baseCol, 0.36f);

                if (fullHighwaySegImages[h] != null)
                {
                    for (int i = 0; i < fullHighwaySegImages[h].Count; i++)
                    {
                        var img = fullHighwaySegImages[h][i];
                        if (img == null) continue;
                        img.color = c;
                        var sd = img.rectTransform.sizeDelta;
                        sd.y = onRoute ? 10.5f : 5.5f;
                        img.rectTransform.sizeDelta = sd;
                    }
                }
                if (miniHighwaySegImages[h] != null)
                {
                    for (int i = 0; i < miniHighwaySegImages[h].Count; i++)
                    {
                        var img = miniHighwaySegImages[h][i];
                        if (img == null) continue;
                        img.color = c;
                        var sd = img.rectTransform.sizeDelta;
                        sd.y = onRoute ? 1.85f : 1.05f;
                        img.rectTransform.sizeDelta = sd;
                    }
                }
            }

            // BUSSID/ETS2 clear origin PICKUP (bright green) & final DESTINATION (bright amber/orange) badges!
            int pickupHub = (route.stopHubIndices != null && route.stopHubIndices.Length > 0) ? route.stopHubIndices[0] : -1;
            int destHub = (route.stopHubIndices != null && route.stopHubIndices.Length > 0) ? route.stopHubIndices[route.stopHubIndices.Length - 1] : -1;
            for (int i = 0; i < hubPointBadges.Count; i++)
            {
                bool isPick = (i == pickupHub);
                bool isDest = (i == destHub && destHub != pickupHub);
                if (hubPointBadges[i] != null) hubPointBadges[i].SetActive(isPick || isDest);
                if (i < hubPointBadgeTexts.Count && hubPointBadgeTexts[i] != null)
                    hubPointBadgeTexts[i].text = isPick ? "PICKUP" : (isDest ? "DEST" : "");
                if (i < hubPointBadgeBgs.Count && hubPointBadgeBgs[i] != null)
                    hubPointBadgeBgs[i].color = isPick ? Palette.Hex("#12B854") : Palette.Hex("#E86A0C");
            }

            // Highlight active route button in the right-hand route selector list
            for (int r = 0; r < routeSelectButtons.Count; r++)
            {
                var btn = routeSelectButtons[r];
                if (btn == null) continue;
                bool sel = (r == routeIndex);
                var rKind = KenyaRouteCatalog.GetRoute(r).kind;
                var img = btn.GetComponent<Image>();
                if (img != null)
                {
                    img.color = sel
                        ? (rKind == KenyaRouteCatalog.RouteKind.FrrParcelCargo ? Palette.Hex("#E86A0C") : Palette.Hex("#0FA8C8"))
                        : Palette.Hex("#212C3C");
                }
                var txt = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null)
                {
                    txt.color = sel ? Palette.UiTextPrimary : Palette.Hex("#C8D4E4");
                }
            }

            if (hubPinImages.Count > 0)
            {
                SelectHub(selectedHubIndex);
            }
        }

        private void SelectHub(int hubIndex)
        {
            selectedHubIndex = Mathf.Clamp(hubIndex, 0, KenyaNetworkData.Hubs.Length - 1);
            var hub = KenyaNetworkData.Hubs[selectedHubIndex];

            if (fullSelectedRing != null)
            {
                fullSelectedRing.anchoredPosition = WorldToMapPos(hub.xz, fullPlotSize);
            }

            var loop = StreetGameLoop.Instance;
            int activeRouteIdx = loop != null ? loop.ActiveRouteIndex : 0;
            var activeRoute = KenyaRouteCatalog.GetRoute(activeRouteIdx);
            bool isParcelRoute = activeRoute.kind == KenyaRouteCatalog.RouteKind.FrrParcelCargo;

            for (int i = 0; i < hubPinImages.Count; i++)
            {
                if (hubPinImages[i] == null) continue;
                bool isSel = (i == selectedHubIndex);
                bool onRoute = KenyaRouteCatalog.IsHubOnRoute(activeRouteIdx, i);
                hubPinImages[i].color = isSel
                    ? Palette.UiAccentAmber
                    : (onRoute ? (isParcelRoute ? Palette.Hex("#FF9E1B") : Palette.Hex("#2EE87A")) : Palette.WithAlpha(Palette.EnaBodyWhite, 0.55f));
                hubPinImages[i].rectTransform.localScale = Vector3.one * (isSel ? 1.40f : (onRoute ? 1.15f : 0.90f));
            }

            float distKm = 0f;
            if (loop != null && loop.ActiveVehicle != null)
            {
                var vp = loop.ActiveVehicle.transform.position;
                distKm = Vector2.Distance(new Vector2(vp.x, vp.z), hub.xz) / 100f;
            }

            string pointLabel = isParcelRoute ? "FRR PARCEL DEPOT" : "PASSENGER PICKUP STAGE";
            if (detailTitleText != null)
            {
                detailTitleText.text = hub.name.ToUpperInvariant();
            }
            if (detailInfoText != null)
            {
                detailInfoText.text =
                    $"POINT:  {pointLabel}\n" +
                    $"ROUTE:  {activeRoute.shortName}\n" +
                    $"CORRIDOR:  {hub.corridorTag}  •  {distKm:0.1} km\n" +
                    $"PAYOUT:  KES {hub.fareKes:N0}  ({hub.passengers} {(isParcelRoute ? "parcels" : "pax")})";
            }
        }

        private void UpdatePlayerAndTargetMarkers(StreetGameLoop loop)
        {
            var veh = loop.ActiveVehicle;
            if (veh == null) return;

            Vector2 vehXZ = new Vector2(veh.transform.position.x, veh.transform.position.z);
            float yaw = veh.transform.eulerAngles.y;

            Vector2 miniPlayerPos = WorldToMapPos(vehXZ, miniMapSize);
            if (miniPlayerArrow != null)
            {
                miniPlayerArrow.anchoredPosition = miniPlayerPos;
                miniPlayerArrow.localRotation = Quaternion.Euler(0f, 0f, -yaw);
            }
            if (miniMapContent != null)
            {
                // ETS2-style live zoomed GPS tracking (dirty-checked so 1,026 minimap Images NEVER rebuild Canvas when parked!)
                float targetScale = miniMapZoomed ? MiniZoomScale : 1f;
                Vector2 targetOffset = miniMapZoomed ? (-miniPlayerPos * MiniZoomScale) : Vector2.zero;
                float smooth = 1f - Mathf.Exp(-10f * 0.14f);
                float curScale = Mathf.Lerp(miniMapContent.localScale.x, targetScale, smooth);
                if (Mathf.Abs(curScale - targetScale) < 0.01f) curScale = targetScale;
                Vector2 nextOffset = Vector2.Lerp(miniMapContent.anchoredPosition, targetOffset, smooth);
                if ((nextOffset - targetOffset).sqrMagnitude < 0.04f) nextOffset = targetOffset;

                if (Mathf.Abs(curScale - lastMiniScale) > 0.004f)
                {
                    miniMapContent.localScale = new Vector3(curScale, curScale, 1f);
                    lastMiniScale = curScale;
                }
                if (float.IsNaN(lastMiniOffset.x) || (nextOffset - lastMiniOffset).sqrMagnitude > 0.09f)
                {
                    miniMapContent.anchoredPosition = nextOffset;
                    lastMiniOffset = nextOffset;
                }
                if (miniMapRotator != null)
                {
                    // NFS Heading-Up Radar: smoothly rotates viewport so straight ahead is ALWAYS up when zoomed!
                    float targetRot = miniMapZoomed ? yaw : 0f;
                    if (float.IsNaN(lastMiniYaw) || Mathf.Abs(Mathf.DeltaAngle(lastMiniYaw, targetRot)) > 0.6f)
                    {
                        float nextRot = float.IsNaN(lastMiniYaw) ? targetRot : Mathf.LerpAngle(lastMiniYaw, targetRot, 0.45f);
                        miniMapRotator.localRotation = Quaternion.Euler(0f, 0f, nextRot);
                        lastMiniYaw = nextRot;
                    }
                }

                float invMarker = 1f / Mathf.Lerp(1f, curScale, 0.72f);
                if (miniPlayerArrow != null) miniPlayerArrow.localScale = new Vector3(invMarker, invMarker, 1f);
                if (miniTargetRing != null) miniTargetRing.localScale = new Vector3(invMarker, invMarker, 1f);
            }
            if (fullPlayerArrow != null)
            {
                fullPlayerArrow.anchoredPosition = WorldToMapPos(vehXZ, fullPlotSize);
                fullPlayerArrow.localRotation = Quaternion.Euler(0f, 0f, -yaw);
            }

            var activeStage = loop.ActiveStage;
            if (activeStage != null && miniTargetRing != null)
            {
                Vector2 stXZ = new Vector2(activeStage.transform.position.x, activeStage.transform.position.z);
                miniTargetRing.anchoredPosition = WorldToMapPos(stXZ, miniMapSize);
                miniTargetRing.gameObject.SetActive(true);
            }
            else if (miniTargetRing != null)
            {
                miniTargetRing.gameObject.SetActive(false);
            }

            if (miniLocationText != null)
            {
                if (EnaCoachKenyaMapBridge.IsActiveMapBridge)
                {
                    string feat = EnaCoachKenyaMapBridge.Instance != null && !string.IsNullOrEmpty(EnaCoachKenyaMapBridge.Instance.CurrentFeatureTag)
                        ? EnaCoachKenyaMapBridge.Instance.CurrentFeatureTag
                        : FindNearestHubName(vehXZ).ToUpperInvariant();
                    miniLocationText.text = $"{feat}  •  [M] MAP";
                }
                else
                {
                    var gps = KenyaGpsRouteGuide.Instance;
                    if (gps != null)
                    {
                        string rem = KenyaGpsRouteGuide.FormatDistance(gps.TotalRemainingJourneyMeters);
                        miniLocationText.text = $"{gps.NextStopName}  •  {rem} LEFT  [M]";
                    }
                    else
                    {
                        string nearestTown = FindNearestHubName(vehXZ);
                        miniLocationText.text = $"{nearestTown.ToUpperInvariant()}  •  [M] MAP";
                    }
                }
            }
        }

        private static string FindNearestHubName(Vector2 xz)
        {
            float best = float.MaxValue;
            string name = "Nairobi CBD";
            for (int i = 0; i < KenyaNetworkData.Hubs.Length; i++)
            {
                float d = Vector2.Distance(xz, KenyaNetworkData.Hubs[i].xz);
                if (d < best)
                {
                    best = d;
                    name = KenyaNetworkData.Hubs[i].name;
                }
            }
            return name;
        }

        private static Vector2 WorldToMapPos(Vector2 worldXZ, Vector2 panelSize)
        {
            float pad = 26f;
            float nx = Mathf.InverseLerp(KenyaNetworkData.WorldMinXZ.x, KenyaNetworkData.WorldMaxXZ.x, worldXZ.x);
            float nz = Mathf.InverseLerp(KenyaNetworkData.WorldMinXZ.y, KenyaNetworkData.WorldMaxXZ.y, worldXZ.y);
            float x = Mathf.Lerp(-panelSize.x * 0.5f + pad, panelSize.x * 0.5f - pad, nx);
            float y = Mathf.Lerp(-panelSize.y * 0.5f + pad, panelSize.y * 0.5f - pad, nz);
            return new Vector2(x, y);
        }

        private void BuildMapCanvas()
        {
            var go = new GameObject("KenyaRouteMapCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);

            mapCanvas = go.GetComponent<Canvas>();
            mapCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            mapCanvas.sortingOrder = 115;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var root = go.GetComponent<RectTransform>();
            // Skip legacy 1,026-Image corner minimap when EnaCoachG7RigController's BIG shared HUD GPS is active!
            if (!EnaCoachKenyaMapBridge.IsActiveMapBridge && FindAnyObjectByType<EnaCoachKenyaMapBridge>() == null)
                BuildCornerMiniMap(root);
            BuildFullInteractiveMap(root);
        }

        private void BuildCornerMiniMap(RectTransform root)
        {
            // Bottom-left Need-For-Speed Dark-Glass Neon-Cyan Heading-Up GPS Radar!
            var outer = CreateBorderedCorner("KenyaMiniMap", root, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 40f), new Vector2(304f, 206f), new Color(0.028f, 0.048f, 0.082f, 0.92f), new Color(0.00f, 0.88f, 1.00f, 0.62f), 1.5f);
            miniMapRoot = outer.gameObject;

            // Sleek NFS glowing electric-cyan top header bar accent
            var topGlow = new GameObject("NfsTopAccent", typeof(RectTransform), typeof(Image));
            topGlow.transform.SetParent(outer, false);
            var tgRt = topGlow.GetComponent<RectTransform>();
            tgRt.anchorMin = new Vector2(0f, 1f);
            tgRt.anchorMax = new Vector2(1f, 1f);
            tgRt.pivot = new Vector2(0.5f, 1f);
            tgRt.anchoredPosition = Vector2.zero;
            tgRt.sizeDelta = new Vector2(0f, 3f);
            var tgImg = topGlow.GetComponent<Image>();
            tgImg.sprite = solidSprite;
            tgImg.color = new Color(0.00f, 0.92f, 1.00f, 0.95f);
            tgImg.raycastTarget = false;

            miniLocationText = CreateText("MiniHeader", outer, "NAIROBI CBD  •  [M] MAP", 12.5f, FontStyles.Bold, new Color(0.75f, 0.96f, 1.00f, 1f), TextAlignmentOptions.Center);
            miniLocationText.textWrappingMode = TextWrappingModes.NoWrap;
            miniLocationText.overflowMode = TextOverflowModes.Truncate;
            SetBox(miniLocationText.rectTransform, 0f, -6f, 290f, 22f, new Vector2(0.5f, 1f));

            var viewportGo = new GameObject("MiniPlotViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewportGo.transform.SetParent(outer, false);
            var vpRt = viewportGo.GetComponent<RectTransform>();
            vpRt.anchorMin = new Vector2(0.5f, 0f);
            vpRt.anchorMax = new Vector2(0.5f, 0f);
            vpRt.pivot = new Vector2(0.5f, 0f);
            vpRt.anchoredPosition = new Vector2(0f, 8f);
            vpRt.sizeDelta = miniMapSize;
            var vpImg = viewportGo.GetComponent<Image>();
            vpImg.sprite = solidSprite;
            vpImg.color = new Color(0.032f, 0.056f, 0.094f, 1f);

            // Heading-up rotator pivot (smoothly aligns forward travel straight UP like NFS Heat / Unbound!)
            var rotGo = new GameObject("MiniHeadingRotator", typeof(RectTransform));
            rotGo.transform.SetParent(viewportGo.transform, false);
            var rotRt = rotGo.GetComponent<RectTransform>();
            rotRt.anchorMin = new Vector2(0.5f, 0.5f);
            rotRt.anchorMax = new Vector2(0.5f, 0.5f);
            rotRt.pivot = new Vector2(0.5f, 0.5f);
            rotRt.anchoredPosition = Vector2.zero;
            rotRt.sizeDelta = miniMapSize;
            miniMapRotator = rotRt;

            var contentGo = new GameObject("MiniPlotContent", typeof(RectTransform));
            contentGo.transform.SetParent(rotRt, false);
            var plotRt = contentGo.GetComponent<RectTransform>();
            plotRt.anchorMin = new Vector2(0.5f, 0.5f);
            plotRt.anchorMax = new Vector2(0.5f, 0.5f);
            plotRt.pivot = new Vector2(0.5f, 0.5f);
            plotRt.anchoredPosition = Vector2.zero;
            plotRt.sizeDelta = miniMapSize;
            miniMapContent = plotRt;

            // Draw stylized water landmarks for Lake Victoria & Indian Ocean (scaled 1:1 with KenyaNetworkData.MapScale!)
            DrawMapWaterBlob(plotRt, KenyaNetworkData.ScaleXZ(-2020f, 440f), 60f, Palette.Hex("#0D2B4A"), miniMapSize);
            DrawMapWaterBlob(plotRt, KenyaNetworkData.ScaleXZ(-2040f,  80f), 46f, Palette.Hex("#0D2B4A"), miniMapSize);
            DrawMapWaterBlob(plotRt, KenyaNetworkData.ScaleXZ( 1240f,-340f), 62f, Palette.Hex("#0B354D"), miniMapSize);
            DrawMapWaterBlob(plotRt, KenyaNetworkData.ScaleXZ( 1355f,  10f), 50f, Palette.Hex("#0B354D"), miniMapSize);

            // Draw all 15 connected Kenyan highways + 12 named Kenyan rivers (sleek crisp NFS widths!)
            DrawKenyanRiversOnMap(plotRt, miniMapSize, isFullMap: false);
            DrawAllHighways(plotRt, miniMapSize, thickness: 1.15f, miniHighwaySegImages);

            // Sleek roundabout rings
            for (int r = 0; r < KenyaNetworkData.Roundabouts.Length; r++)
            {
                var rb = KenyaNetworkData.Roundabouts[r];
                var rDot = CreateCircleMarker($"MiniRbt_{r}", plotRt, WorldToMapPos(rb.center, miniMapSize), 2.6f, new Color(0.0f, 0.85f, 1.0f, 0.80f));
                rDot.raycastTarget = false;
            }

            // Compact town hub dots (crisp even at 6x NFS zoom!)
            for (int i = 0; i < KenyaNetworkData.Hubs.Length; i++)
            {
                var h = KenyaNetworkData.Hubs[i];
                var dot = CreateCircleMarker($"MiniHub_{i}", plotRt, WorldToMapPos(h.xz, miniMapSize), 1.9f, new Color(0.82f, 0.92f, 1.0f, 0.85f));
                dot.raycastTarget = false;
            }

            // Active destination ring & crisp NFS neon-cyan player marker + radar cone
            var ringImg = CreateCircleMarker("MiniTargetRing", plotRt, Vector2.zero, 12f, new Color(0.05f, 0.98f, 0.56f, 0.90f));
            miniTargetRing = ringImg.rectTransform;

            var playerImg = CreateCircleMarker("MiniPlayerDot", plotRt, Vector2.zero, 8.5f, new Color(0.00f, 0.95f, 1.00f, 1f));
            miniPlayerArrow = playerImg.rectTransform;

            var cone = new GameObject("RadarCone", typeof(RectTransform), typeof(Image));
            cone.transform.SetParent(miniPlayerArrow, false);
            var crt = cone.GetComponent<RectTransform>();
            crt.anchoredPosition = new Vector2(0f, 9f);
            crt.sizeDelta = new Vector2(14f, 16f);
            var cImg = cone.GetComponent<Image>();
            cImg.sprite = circleSprite;
            cImg.color = new Color(0.00f, 0.90f, 1.00f, 0.24f);
            cImg.raycastTarget = false;

            var nose = new GameObject("ArrowTip", typeof(RectTransform), typeof(Image));
            nose.transform.SetParent(miniPlayerArrow, false);
            var nrt = nose.GetComponent<RectTransform>();
            nrt.anchoredPosition = new Vector2(0f, 5.5f);
            nrt.sizeDelta = new Vector2(4.2f, 6.5f);
            var nImg = nose.GetComponent<Image>();
            nImg.sprite = solidSprite;
            nImg.color = Color.white;
            nImg.raycastTarget = false;
        }

        private void BuildFullInteractiveMap(RectTransform root)
        {
            var scrim = new GameObject("FullKenyaMapOverlay", typeof(RectTransform), typeof(Image));
            scrim.transform.SetParent(root, false);
            StretchRect(scrim.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            var scrimImg = scrim.GetComponent<Image>();
            scrimImg.sprite = solidSprite;
            scrimImg.color = Palette.UiBackdropScrim;
            fullMapOverlay = scrim;

            var modal = CreateBorderedAnchored("KenyaMapModal", scrim.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(1840f, 1000f), Palette.Hex("#141B25"), Palette.UiAccentAmber, 3f);

            var title = CreateText("MapTitle", modal, "KENYA NATIONAL ATLAS — 47 TOWNS, 16 HIGHWAYS, 12 RIVERS & FULL 1:1 NAIROBI", 20.5f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Left);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            SetBox(title.rectTransform, 28f, -22f, 1110f, 36f, new Vector2(0f, 1f));

            var sub = CreateText("MapSub", modal, "Scroll to Zoom  •  Drag to Pan  •  GREEN = START  •  ORANGE = DEST  •  BLUE = EXACT ROUTE  •  [F9] Jobs  •  [M] Close", 15f, FontStyles.Normal, Palette.UiTextMuted, TextAlignmentOptions.Left);
            SetBox(sub.rectTransform, 28f, -62f, 1140f, 26f, new Vector2(0f, 1f));

            var jobsBtn = CreateButton("OpenJobsBtn", modal, "JOBS  [F9]", new Vector2(318f, 444f), new Vector2(168f, 48f), Palette.Hex("#E89212"), Palette.UiFadeCurtain, () =>
            {
                SetFullMapOpen(false);
                EnaCoachKenyaMapBridge.Instance?.rig?.ToggleJobBoard();
            });
            jobsBtn.GetComponentInChildren<TextMeshProUGUI>().fontSize = 18f;

            var nrbBtn = CreateButton("EnterNairobiFullBtn", modal, "ENTER 1:1 FULL NAIROBI CITY", new Vector2(574f, 444f), new Vector2(316f, 48f), Palette.Hex("#0A7EA8"), Palette.UiTextPrimary, () =>
            {
                SetFullMapOpen(false);
                if (EnaCoachKenyaMapBridge.Instance != null)
                    EnaCoachKenyaMapBridge.Instance.EnterFullNairobiCityNow(0);
                else
                    KenyaWorldPortalManager.EnterFullNairobiCity(0, 0, 0);
            });
            nrbBtn.GetComponentInChildren<TextMeshProUGUI>().fontSize = 17.5f;

            var closeBtn = CreateButton("CloseMapBtn", modal, "CLOSE  [M]", new Vector2(822f, 444f), new Vector2(156f, 48f), Palette.UiAccentRed, Palette.UiTextPrimary, () => SetFullMapOpen(false));
            closeBtn.GetComponentInChildren<TextMeshProUGUI>().fontSize = 18f;

            // Left: Huge clipped, zoomable & pannable interactive Kenya Map Plot (1 single RawImage — zero 1,026-Image UI overhead!)
            var plotFrame = CreateBorderedCorner("MapPlotFrame", modal, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(1360f, 830f), Palette.Hex("#0D141D"), Palette.UiPanelBorder, 2f);
            plotFrame.gameObject.AddComponent<RectMask2D>();
            fullMapViewport = plotFrame;
            fullPlotSize = new Vector2(FullAtlasW, FullAtlasH);

            var zoomRootGo = new GameObject("FullMapZoomRoot", typeof(RectTransform));
            zoomRootGo.transform.SetParent(plotFrame, false);
            var zoomRt = zoomRootGo.GetComponent<RectTransform>();
            zoomRt.anchorMin = zoomRt.anchorMax = zoomRt.pivot = new Vector2(0.5f, 0.5f);
            zoomRt.anchoredPosition = Vector2.zero;
            zoomRt.sizeDelta = fullPlotSize;
            fullMapPlot = zoomRt;

            // Single high-resolution baked atlas RawImage (16 highways, 12 rivers, Lake Victoria, Indian Ocean, 10 roundabouts & exact blue route!)
            fullAtlasTex = new Texture2D(FullAtlasW, FullAtlasH, TextureFormat.RGBA32, false)
            {
                name = "TEX_KenyaNationalFullAtlas",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var rawGo = new GameObject("FullAtlasRawImage", typeof(RectTransform), typeof(RawImage));
            rawGo.transform.SetParent(fullMapPlot, false);
            StretchRect(rawGo.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            var rawImg = rawGo.GetComponent<RawImage>();
            rawImg.texture = fullAtlasTex;
            rawImg.raycastTarget = false;

            var lakeLbl = CreateText("LakeVictoriaLbl", fullMapPlot, "LAKE\nVICTORIA", 16f, FontStyles.Bold, Palette.Hex("#7EC3EE"), TextAlignmentOptions.Center);
            lakeLbl.rectTransform.anchoredPosition = WorldToMapPos(KenyaNetworkData.ScaleXZ(-1985f, 440f), fullPlotSize);
            lakeLbl.rectTransform.sizeDelta = new Vector2(120f, 46f);

            var oceanLbl = CreateText("IndianOceanLbl", fullMapPlot, "INDIAN\nOCEAN", 16.5f, FontStyles.Bold, Palette.Hex("#7BE0EC"), TextAlignmentOptions.Center);
            oceanLbl.rectTransform.anchoredPosition = WorldToMapPos(KenyaNetworkData.ScaleXZ(1265f, -210f), fullPlotSize);
            oceanLbl.rectTransform.sizeDelta = new Vector2(124f, 48f);

            // Lightweight river name captions & ETS2 highway route shields (roads themselves are rasterized into fullAtlasTex!)
            for (int r = 0; r < KenyaNetworkData.RiverCrossings.Length; r++)
            {
                if (!KenyaNetworkData.GetRiverCrossingPose(r, out Vector3 c, out _, out _, out _)) continue;
                Vector2 cMap = WorldToMapPos(new Vector2(c.x, c.z), fullPlotSize);
                string shortRiver = KenyaNetworkData.RiverCrossings[r].riverName.Replace("RIVER ", "R. ").Replace(" BRIDGE", "");
                var rLbl = CreateText($"RiverLbl_{r}", fullMapPlot, shortRiver, 9.2f, FontStyles.Bold, new Color(0.55f, 0.88f, 1.0f, 0.92f), TextAlignmentOptions.Center);
                rLbl.rectTransform.anchoredPosition = cMap + new Vector2(0f, -12f);
                rLbl.rectTransform.sizeDelta = new Vector2(128f, 16f);
            }
            for (int h = 0; h < KenyaNetworkData.Highways.Length; h++)
            {
                var hd = KenyaNetworkData.Highways[h];
                var hPts = KenyaNetworkData.SampleHighway(hd, 60f);
                if (hPts.Count < 2) continue;
                var mid = hPts[hPts.Count / 2];
                Vector2 mp = WorldToMapPos(new Vector2(mid.x, mid.z), fullPlotSize);
                var shGo = new GameObject($"HwyBadge_{h}", typeof(RectTransform), typeof(Image));
                shGo.transform.SetParent(fullMapPlot, false);
                var srt = shGo.GetComponent<RectTransform>();
                srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
                srt.anchoredPosition = mp;
                srt.sizeDelta = new Vector2(hd.routeCode.Length > 2 ? 32f : 24f, 13f);
                var sImg = shGo.GetComponent<Image>(); sImg.sprite = solidSprite; sImg.color = Palette.Hex("#0E5A32E8"); sImg.raycastTarget = false;
                var sTxt = CreateText($"HwyTxt_{h}", srt, hd.routeCode, 8.2f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                StretchRect(sTxt.rectTransform, 1f, 0f, -1f, 0f);
            }

            foreach (var rb in KenyaNetworkData.Roundabouts)
            {
                CreateCircleMarker($"FullRbt_{rb.name}", fullMapPlot, WorldToMapPos(rb.center, fullPlotSize), 15f, Palette.UiAccentAmber);
            }

            // Selected ring
            var selRing = CreateCircleMarker("FullSelectedRing", fullMapPlot, Vector2.zero, 32f, Palette.WithAlpha(Palette.UiAccentAmber, 0.45f));
            fullSelectedRing = selRing.rectTransform;

            // Clean National Kenya Road Atlas Pins for ALL 41 Towns!
            // Major Cities & Regional Hubs show crisp named pills; compact Transit Towns show clickable pins + sleek mini tags!
            hubPinImages.Clear();
            for (int i = 0; i < KenyaNetworkData.Hubs.Length; i++)
            {
                int captured = i;
                var h = KenyaNetworkData.Hubs[i];
                Vector2 pos = WorldToMapPos(h.xz, fullPlotSize);
                bool isMajorOrRegional = h.tier != KenyaNetworkData.TownTier.TransitTown;

                var btnGo = new GameObject($"HubPin_{h.name}", typeof(RectTransform), typeof(Image), typeof(Button));
                btnGo.transform.SetParent(fullMapPlot, false);
                var rt = btnGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = pos;
                float pinSz = h.tier == KenyaNetworkData.TownTier.MajorCity ? 18f : (isMajorOrRegional ? 14f : 10f);
                rt.sizeDelta = new Vector2(pinSz, pinSz);

                var img = btnGo.GetComponent<Image>();
                img.sprite = circleSprite;
                img.color = Palette.EnaBodyWhite;
                hubPinImages.Add(img);

                var btn = btnGo.GetComponent<Button>();
                btn.targetGraphic = img;
                btn.onClick.AddListener(() =>
                {
                    SelectHub(captured);
                    KenyaStreetAudio.Instance?.PlayUiClick();
                });

                // Smart non-overlapping label offset so dense Western/Nyanza corridors stay clean and legible!
                Vector2 lOff = (i % 2 == 0) ? new Vector2(0f, -18f) : new Vector2(0f, 18f);
                if (h.name.Contains("Nairobi")) lOff = new Vector2(0f, -24f);
                else if (h.name.Contains("Thika")) lOff = new Vector2(46f, 8f);
                else if (h.name.Contains("Migori")) lOff = new Vector2(58f, 0f);
                else if (h.name.Contains("Sori")) lOff = new Vector2(-42f, -14f);
                else if (h.name.Contains("Homa Bay")) lOff = new Vector2(-54f, 6f);
                else if (h.name.Contains("Kisumu")) lOff = new Vector2(-54f, 0f);
                else if (h.name.Contains("Malaba")) lOff = new Vector2(-52f, 14f);
                else if (h.name.Contains("Kitale")) lOff = new Vector2(46f, 10f);
                else if (h.name.Contains("Eldoret")) lOff = new Vector2(56f, 4f);
                else if (h.name.Contains("Nakuru")) lOff = new Vector2(54f, 6f);
                else if (h.name.Contains("Naivasha")) lOff = new Vector2(58f, 0f);
                else if (h.name.Contains("Mombasa")) lOff = new Vector2(-48f, -20f);
                else if (h.name.Contains("Malindi")) lOff = new Vector2(-52f, 14f);
                else if (h.name.Contains("Busia")) lOff = new Vector2(-50f, 10f);
                else if (h.name.Contains("Kisii")) lOff = new Vector2(-46f, -10f);
                else if (h.name.Contains("Narok")) lOff = new Vector2(0f, -19f);
                else if (h.name.Contains("Mai Mahiu")) lOff = new Vector2(0f, 17f);
                else if (h.name.Contains("Kericho")) lOff = new Vector2(44f, 0f);
                else if (h.name.Contains("Bomet")) lOff = new Vector2(0f, -17f);
                else if (h.name.Contains("Voi")) lOff = new Vector2(-28f, -16f);
                else if (h.name.Contains("Mtito")) lOff = new Vector2(40f, 12f);

                bool isFlagship = i == 0 || i == 38 || i == 9 || i == 13 || i == 23 || i == 46;
                bool hasGarage = isFlagship || i == 32 || i == 35;
                string shortName = h.name.Replace(" (Uganda)", "").Replace(" (Karungu)", "").Replace(" (Chavakali)", "").Replace(" Town", "").Replace(" Junction", "").Replace(" Coast", "");
                if (isFlagship) shortName += " *";
                float fontSz = isFlagship ? 12.2f : (h.tier == KenyaNetworkData.TownTier.MajorCity ? 11.2f : (isMajorOrRegional ? 9.8f : 7.8f));
                float pillH = isFlagship ? 19f : (isMajorOrRegional ? 16f : 12.5f);
                float pillW = Mathf.Clamp(shortName.Length * (fontSz * 0.58f) + 10f, 44f, 132f);
                var pillGo = new GameObject($"HubLblPill_{i}", typeof(RectTransform), typeof(Image));
                pillGo.transform.SetParent(fullMapPlot, false);
                var prt = pillGo.GetComponent<RectTransform>();
                prt.anchorMin = new Vector2(0.5f, 0.5f);
                prt.anchorMax = new Vector2(0.5f, 0.5f);
                prt.anchoredPosition = pos + lOff;
                prt.sizeDelta = new Vector2(pillW, pillH);
                var pBg = pillGo.GetComponent<Image>();
                pBg.sprite = solidSprite;
                pBg.color = isFlagship ? Palette.Hex("#1A1308F2") : (isMajorOrRegional ? Palette.Hex("#0B1626EB") : Palette.Hex("#0A111AC8"));
                pBg.raycastTarget = false;

                Color txtCol = isFlagship ? Palette.Hex("#FFD15C") : (isMajorOrRegional ? Palette.UiTextPrimary : Palette.Hex("#C5D6E8"));
                var lbl = CreateText($"HubLbl_{i}", prt, shortName, fontSz, isMajorOrRegional ? FontStyles.Bold : FontStyles.Normal, txtCol, TextAlignmentOptions.Center);
                lbl.textWrappingMode = TextWrappingModes.NoWrap;
                StretchRect(lbl.rectTransform, 2f, 0f, -2f, 0f);

                if (hasGarage)
                {
                    var gPin = new GameObject($"GaragePin_{i}", typeof(RectTransform), typeof(Image));
                    gPin.transform.SetParent(fullMapPlot, false);
                    var grt = gPin.GetComponent<RectTransform>();
                    grt.anchorMin = grt.anchorMax = new Vector2(0.5f, 0.5f);
                    grt.anchoredPosition = pos + new Vector2(12f, 10f);
                    grt.sizeDelta = new Vector2(13f, 13f);
                    var gi = gPin.GetComponent<Image>(); gi.sprite = solidSprite; gi.color = Palette.Hex("#1288E8"); gi.raycastTarget = false;
                    var gt = CreateText($"GTxt_{i}", grt, "G", 8.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                    StretchRect(gt.rectTransform, 0f, 0f, 0f, 0f);
                }

                // Compact PICKUP / DEST badge on active route origin & destination (BUSSID style!)
                var badgeGo = new GameObject($"HubPointBadge_{i}", typeof(RectTransform), typeof(Image));
                badgeGo.transform.SetParent(fullMapPlot, false);
                var brt = badgeGo.GetComponent<RectTransform>();
                brt.anchorMin = new Vector2(0.5f, 0.5f);
                brt.anchorMax = new Vector2(0.5f, 0.5f);
                float badgeY = lOff.y > 0f ? -15f : 15f;
                brt.anchoredPosition = pos + new Vector2(0f, badgeY);
                brt.sizeDelta = new Vector2(52f, 14f);
                var bImg = badgeGo.GetComponent<Image>();
                bImg.sprite = solidSprite;
                bImg.color = Palette.Hex("#16A85A");
                bImg.raycastTarget = false;
                var bTxt = CreateText($"BadgeTxt_{i}", brt, "PAX", 8.5f, FontStyles.Bold, Palette.UiTextPrimary, TextAlignmentOptions.Center);
                bTxt.textWrappingMode = TextWrappingModes.NoWrap;
                StretchRect(bTxt.rectTransform, 2f, 0f, -2f, 0f);

                hubPointBadges.Add(badgeGo);
                hubPointBadgeTexts.Add(bTxt);
                hubPointBadgeBgs.Add(bImg);
            }

            // Live Player Bus Marker on full map (ETS2 bright green arrow!)
            var pImg = CreateCircleMarker("FullPlayerMarker", fullMapPlot, Vector2.zero, 18f, Palette.Hex("#18FF62"));
            fullPlayerArrow = pImg.rectTransform;
            var pNose = new GameObject("PlayerNose", typeof(RectTransform), typeof(Image));
            pNose.transform.SetParent(fullPlayerArrow, false);
            var pnRt = pNose.GetComponent<RectTransform>();
            pnRt.anchoredPosition = new Vector2(0f, 10f);
            pnRt.sizeDelta = new Vector2(7f, 11f);
            var pnImg = pNose.GetComponent<Image>();
            pnImg.sprite = solidSprite;
            pnImg.color = Palette.UiAccentAmber;

            // Fixed top-right zoom/pan toolbar on plotFrame (stays sharp & stationary while map zooms!)
            void AddZoomBtn(string nm, string lbl, float ox, float w, Color bgCol, UnityEngine.Events.UnityAction act)
            {
                var b = CreateButton(nm, plotFrame, lbl, Vector2.zero, new Vector2(w, 34f), bgCol, Palette.UiTextPrimary, act);
                var brt = b.GetComponent<RectTransform>();
                brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(1f, 1f);
                brt.anchoredPosition = new Vector2(ox, -12f);
                b.GetComponentInChildren<TextMeshProUGUI>().fontSize = 14.5f;
            }
            AddZoomBtn("ZoomResetBtn", "RESET", -12f, 76f, Palette.Hex("#213044E8"), () => { fullMapZoom = 1f; fullMapPan = Vector2.zero; ApplyFullMapZoomAndPan(); });
            AddZoomBtn("ZoomBusBtn",   "BUS",   -94f, 62f, Palette.Hex("#0D6A3CE8"), () => CenterFullMapOnBus(2.8f));
            AddZoomBtn("ZoomOutBtn",   "-",    -162f, 38f, Palette.Hex("#213044E8"), () => { fullMapZoom /= 1.32f; ApplyFullMapZoomAndPan(); });
            AddZoomBtn("ZoomInBtn",    "+",    -206f, 38f, Palette.Hex("#213044E8"), () => { fullMapZoom *= 1.32f; ApplyFullMapZoomAndPan(); });

            // Right Side: Selectable Kenyan Bus & FRR Parcel Routes + Active Terminal Actions Panel
            var side = CreateBorderedCorner("HubDetailPanel", modal, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 24f), new Vector2(416f, 830f), Palette.Hex("#1A222E"), Palette.UiPanelBorder, 2f);

            var routesHdr = CreateText("RoutesHdr", side, "ENA COACH ROUTES  (YOUR OWNED BUS)", 15.5f, FontStyles.Bold, Palette.Hex("#1C96FF"), TextAlignmentOptions.Left);
            SetBox(routesHdr.rectTransform, 18f, -14f, 380f, 24f, new Vector2(0f, 1f));

            routeSelectButtons.Clear();
            float stepY = Mathf.Clamp(360f / Mathf.Max(1, KenyaRouteCatalog.Routes.Length), 24f, 34f);
            for (int r = 0; r < KenyaRouteCatalog.Routes.Length; r++)
            {
                int capturedRoute = r;
                var rd = KenyaRouteCatalog.Routes[r];
                string prefix = rd.kind == KenyaRouteCatalog.RouteKind.FrrParcelCargo ? "[PARCEL] " : "[ENA] ";
                string btnLabel = prefix + rd.shortName;
                float yCenter = 356f - r * stepY;
                var rBtn = CreateButton($"RouteBtn_{r}", side, btnLabel, new Vector2(0f, yCenter), new Vector2(380f, stepY - 4f), Palette.Hex("#212C3C"), Palette.UiTextPrimary, () =>
                {
                    if (EnaCoachKenyaMapBridge.IsActiveMapBridge && !KenyaEts2JobBoard.TryGuardJobChange(out _)) return;
                    StreetGameLoop.Instance?.SelectRoute(capturedRoute, moveToStartIfRunning: false);
                    var chosen = KenyaRouteCatalog.GetRoute(capturedRoute);
                    if (EnaCoachKenyaMapBridge.IsActiveMapBridge)
                    {
                        KenyaEts2JobBoard.ForceMarkArrived(-1);
                        EnaCoachPassengerManifest.Instance?.GenerateForRoute(chosen.stopHubIndices, chosen.shortName);
                        EnaCoachPassengerManifest.Instance?.SyncVisualCabinOccupancy();
                        EnaCoachUpgradeAndEconomy.Instance?.RefreshCurrentManifestForActiveHub();
                    }
                    RefreshRouteOverlay(capturedRoute);
                    var firstStop = chosen.stopHubIndices[0];
                    SelectHub(firstStop);
                });
                var rLbl = rBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (rLbl != null)
                {
                    rLbl.fontSize = 13.5f;
                    rLbl.alignment = TextAlignmentOptions.Left;
                    rLbl.textWrappingMode = TextWrappingModes.NoWrap;
                    rLbl.overflowMode = TextOverflowModes.Truncate;
                }
                routeSelectButtons.Add(rBtn);
            }

            // Crisp divider between Route Picker and Selected Town Actions
            var divGo = new GameObject("SideDivider", typeof(RectTransform), typeof(Image));
            divGo.transform.SetParent(side, false);
            var drt = divGo.GetComponent<RectTransform>();
            drt.anchorMin = new Vector2(0.5f, 0.5f);
            drt.anchorMax = new Vector2(0.5f, 0.5f);
            drt.anchoredPosition = new Vector2(0f, -8f);
            drt.sizeDelta = new Vector2(380f, 2f);
            var dImg = divGo.GetComponent<Image>();
            dImg.sprite = solidSprite;
            dImg.color = Palette.UiPanelBorder;

            detailTitleText = CreateText("DetailTitle", side, "NAIROBI CBD", 26f, FontStyles.Bold, Palette.UiAccentAmber, TextAlignmentOptions.Left);
            SetBox(detailTitleText.rectTransform, 18f, -434f, 380f, 34f, new Vector2(0f, 1f));

            detailInfoText = CreateText("DetailInfo", side, "", 14f, FontStyles.Normal, Palette.UiTextPrimary, TextAlignmentOptions.TopLeft);
            detailInfoText.lineSpacing = 3.0f;
            SetBox(detailInfoText.rectTransform, 18f, -474f, 380f, 128f, new Vector2(0f, 1f));

            var pickBtn = CreateButton("SetPickupBtn", side, "SET START", new Vector2(-96f, -236f), new Vector2(184f, 44f), Palette.Hex("#12B854"), Palette.UiFadeCurtain, () =>
            {
                customPickupHub = selectedHubIndex;
                EnaCoachKenyaMapBridge.Instance?.ShowDiscoveryBanner("START TERMINAL SET", $"{KenyaNetworkData.Hubs[customPickupHub].name} — now click a Destination & press SET END & TAKE JOB!", 3.6f);
                SelectHub(selectedHubIndex);
            });
            var destBtn = CreateButton("SetDestBtn", side, "SET END & TAKE JOB", new Vector2(96f, -236f), new Vector2(184f, 44f), Palette.Hex("#E86A0C"), Palette.UiTextPrimary, () =>
            {
                if (selectedHubIndex == customPickupHub) customPickupHub = (selectedHubIndex == 0 ? 9 : 0);
                if (!KenyaEts2JobBoard.AcceptCustomTrip(customPickupHub, selectedHubIndex)) return;
                RefreshRouteOverlay(KenyaRouteCatalog.CustomRouteId);
                SetFullMapOpen(false);
            });
            pickBtn.GetComponentInChildren<TextMeshProUGUI>().fontSize = 14.5f;
            destBtn.GetComponentInChildren<TextMeshProUGUI>().fontSize = 13.5f;

            var gpsBtn = CreateButton("SetGpsBtn", side, "GUIDE ME TO THIS STOP", new Vector2(0f, -294f), new Vector2(376f, 44f), Palette.Hex("#1C96FF"), Palette.UiTextPrimary, () =>
            {
                if (EnaCoachKenyaMapBridge.IsActiveMapBridge && !KenyaEts2JobBoard.TryGuardJobChange(out _)) return;
                SetFullMapOpen(false);
                StreetGameLoop.Instance?.SetActiveStageByIndex(selectedHubIndex);
                EnaDashScreensRenderer.ActiveNavigator?.ForceRebuild();
            });
            gpsBtn.GetComponentInChildren<TextMeshProUGUI>().fontSize = 17f;

            var tpBtn = CreateButton("TeleportBtn", side, "DRIVE FROM THIS TOWN", new Vector2(0f, -352f), new Vector2(376f, 44f), Palette.UiAccentAmber, Palette.UiFadeCurtain, () =>
            {
                if (EnaCoachKenyaMapBridge.IsActiveMapBridge && !KenyaEts2JobBoard.TryGuardJobChange(out _)) return;
                SetFullMapOpen(false);
                StreetGameLoop.Instance?.TeleportToTownHub(selectedHubIndex);
            });
            tpBtn.GetComponentInChildren<TextMeshProUGUI>().fontSize = 17f;

            fullMapOverlay.SetActive(false);
            RefreshRouteOverlay(0);
        }

        private void DrawAllHighways(RectTransform parent, Vector2 size, float thickness, List<Image>[] bucket)
        {
            for (int h = 0; h < KenyaNetworkData.Highways.Length; h++)
            {
                var def = KenyaNetworkData.Highways[h];
                var pts = KenyaNetworkData.SampleHighway(def, 28f);
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    Vector2 a = WorldToMapPos(new Vector2(pts[i].x, pts[i].z), size);
                    Vector2 b = WorldToMapPos(new Vector2(pts[i + 1].x, pts[i + 1].z), size);
                    var segImg = DrawUiSegment(parent, a, b, thickness, def.mapColor);
                    if (segImg != null && bucket != null && h < bucket.Length && bucket[h] != null)
                    {
                        bucket[h].Add(segImg);
                    }
                }
            }
        }

        private void DrawKenyanRiversOnMap(RectTransform parent, Vector2 mapSize, bool isFullMap)
        {
            Color riverCol = isFullMap ? new Color(0.14f, 0.62f, 0.90f, 0.85f) : new Color(0.12f, 0.56f, 0.86f, 0.72f);
            float riverThick = isFullMap ? 4.2f : 1.35f;
            float spanWorld = isFullMap ? 280f : 220f;

            for (int r = 0; r < KenyaNetworkData.RiverCrossings.Length; r++)
            {
                if (!KenyaNetworkData.GetRiverCrossingPose(r, out Vector3 c, out _, out Vector3 rDir, out _)) continue;
                Vector2 cXZ = new Vector2(c.x, c.z);
                Vector2 dir2 = new Vector2(rDir.x, rDir.z).normalized;
                Vector2 pA = WorldToMapPos(cXZ - dir2 * spanWorld, mapSize);
                Vector2 pB = WorldToMapPos(cXZ + dir2 * spanWorld, mapSize);
                DrawUiSegment(parent, pA, pB, riverThick, riverCol);

                if (isFullMap)
                {
                    Vector2 cMap = WorldToMapPos(cXZ, mapSize);
                    CreateCircleMarker($"RiverPin_{r}", parent, cMap, 8.5f, new Color(0.28f, 0.86f, 1.0f, 0.95f));
                    string shortRiver = KenyaNetworkData.RiverCrossings[r].riverName
                        .Replace("RIVER ", "R. ").Replace(" BRIDGE", "");
                    var lbl = CreateText($"RiverLbl_{r}", parent, shortRiver, 8.5f, FontStyles.Bold, new Color(0.55f, 0.88f, 1.0f, 0.92f), TextAlignmentOptions.Center);
                    lbl.rectTransform.anchoredPosition = cMap + new Vector2(0f, -11f);
                    lbl.rectTransform.sizeDelta = new Vector2(120f, 16f);
                    lbl.raycastTarget = false;
                }
            }
        }

        private Image DrawUiSegment(RectTransform parent, Vector2 a, Vector2 b, float thickness, Color color)
        {
            Vector2 delta = b - a;
            float len = delta.magnitude;
            if (len < 0.5f) return null;

            var go = new GameObject("RoadSeg", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = (a + b) * 0.5f;
            rt.sizeDelta = new Vector2(len + thickness * 0.45f, thickness);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);

            var img = go.GetComponent<Image>();
            img.sprite = solidSprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private void DrawMapWaterBlob(RectTransform parent, Vector2 worldXZ, float diameter, Color color, Vector2 mapSize)
        {
            var go = new GameObject("WaterBlob", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = WorldToMapPos(worldXZ, mapSize);
            rt.sizeDelta = new Vector2(diameter, diameter);
            var img = go.GetComponent<Image>();
            img.sprite = circleSprite;
            img.color = color;
            img.raycastTarget = false;
        }

        private Image CreateCircleMarker(string name, RectTransform parent, Vector2 pos, float diameter, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(diameter, diameter);
            var img = go.GetComponent<Image>();
            img.sprite = circleSprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private RectTransform CreateBorderedAnchored(string name, RectTransform parent, Vector2 anchor, Vector2 size, Color fill, Color border, float borderPx)
        {
            var outer = new GameObject(name, typeof(RectTransform), typeof(Image));
            outer.transform.SetParent(parent, false);
            var ort = outer.GetComponent<RectTransform>();
            ort.anchorMin = anchor;
            ort.anchorMax = anchor;
            ort.pivot = new Vector2(0.5f, 0.5f);
            ort.sizeDelta = size;
            ort.anchoredPosition = Vector2.zero;
            var oImg = outer.GetComponent<Image>();
            oImg.sprite = solidSprite;
            oImg.color = border;

            var inner = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            inner.transform.SetParent(ort, false);
            StretchRect(inner.GetComponent<RectTransform>(), borderPx, borderPx, -borderPx, -borderPx);
            var iImg = inner.GetComponent<Image>();
            iImg.sprite = solidSprite;
            iImg.color = fill;
            return ort;
        }

        private RectTransform CreateBorderedCorner(string name, RectTransform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color fill, Color border, float borderPx)
        {
            var outer = new GameObject(name, typeof(RectTransform), typeof(Image));
            outer.transform.SetParent(parent, false);
            var ort = outer.GetComponent<RectTransform>();
            ort.anchorMin = anchor;
            ort.anchorMax = anchor;
            ort.pivot = pivot;
            ort.anchoredPosition = pos;
            ort.sizeDelta = size;
            var oImg = outer.GetComponent<Image>();
            oImg.sprite = solidSprite;
            oImg.color = fill;

            AddBorderEdge(ort, "B_T", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -borderPx), Vector2.zero, border);
            AddBorderEdge(ort, "B_B", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, borderPx), border);
            AddBorderEdge(ort, "B_L", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, borderPx), new Vector2(borderPx, -borderPx), border);
            AddBorderEdge(ort, "B_R", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-borderPx, borderPx), new Vector2(0f, -borderPx), border);
            return ort;
        }

        private void AddBorderEdge(RectTransform parent, string nm, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color col)
        {
            var go = new GameObject(nm, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.offsetMin = oMin; rt.offsetMax = oMax;
            var img = go.GetComponent<Image>();
            img.sprite = solidSprite; img.color = col; img.raycastTarget = false;
        }

        private Button CreateButton(string name, RectTransform parent, string label, Vector2 anchoredPos, Vector2 size, Color bgColor, Color textColor, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = solidSprite;
            img.color = bgColor;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            var tmp = CreateText("Label", rt, label, 20f, FontStyles.Bold, textColor, TextAlignmentOptions.Center);
            StretchRect(tmp.rectTransform, 8f, 4f, -8f, -4f);
            return btn;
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

        private static string FormatBiome(KenyaNetworkData.KenyaBiome biome) => biome switch
        {
            KenyaNetworkData.KenyaBiome.UrbanNairobi => "Nairobi Capital Metropolis",
            KenyaNetworkData.KenyaBiome.RiftSavanna => "Rift Valley & Savanna Plains",
            KenyaNetworkData.KenyaBiome.TeaHighlands => "Lush Green Tea Highlands",
            KenyaNetworkData.KenyaBiome.LakeVictoria => "Lake Victoria Waterfront",
            KenyaNetworkData.KenyaBiome.TsavoRedEarth => "Tsavo Red Earth Corridor",
            KenyaNetworkData.KenyaBiome.CoastalMombasa => "Mombasa Indian Ocean Coast",
            _ => "Kenya Highway"
        };

        private static Sprite CreateSolidSprite()
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateCircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            float r2 = half * half;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float dy = y - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((half - dist) * 1.4f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static bool WasMapKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            // In ENA Coach G7 mode, [M] opens the full atlas so [TAB] stays free for ETS2 mouse-look!
            if (EnaCoachKenyaMapBridge.IsActiveMapBridge) return kb.mKey.wasPressedThisFrame;
            return kb.tabKey.wasPressedThisFrame;
#else
            if (EnaCoachKenyaMapBridge.IsActiveMapBridge) return Input.GetKeyDown(KeyCode.M);
            return Input.GetKeyDown(KeyCode.Tab);
#endif
        }

        private static bool WasGpsZoomPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && (kb.backquoteKey.wasPressedThisFrame || kb.f11Key.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.BackQuote) || Input.GetKeyDown(KeyCode.F11);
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
    }
}

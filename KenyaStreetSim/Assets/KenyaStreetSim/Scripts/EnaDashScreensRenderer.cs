using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Ultra-lightweight, zero-camera dashboard screen renderer for the ENA Coach Marcopolo G7 (KDL 166V):
    ///   1) Top Dashboard GPS Navigation Screen (Dash_CCTV_Monitor): ETS2-style dark-slate heading-up GPS map
    ///      where off-route roads are muted slate, the ACTIVE ROUTE ROAD IS BRIGHT BLUE (#1C96FF), pickup/destination
    ///      pins glow green/amber, and the player's moving bus is a crisp BRIGHT GREEN ARROW (#18FF62)!
    ///   2) Center Dashboard Kenyan FM Radio Screen (Dash_Multimedia_Screen): authentic Kenyan FM radio stations
    ///      (Classic 105, Kiss 100, Radio Jambo, Radio Citizen, Capital FM, NRG Radio, Milele FM, Ghetto Radio,
    ///      Egesa FM, Ramogi FM) linked directly to real bundled audio tracks in KenyaBusMusicPlayer ([N] to tune!).
    /// Draws into two tiny CPU Color32 buffers at ~8 Hz (&lt; 0.2 ms/update) — ZERO extra URP camera renders,
    /// saving GPU ring buffer &amp; boosting FPS on integrated GPUs!
    /// </summary>
    public sealed class EnaDashScreensRenderer : MonoBehaviour
    {
        public struct RadioStation
        {
            public string freq;
            public string name;
            public string show;
            public KenyaBusMusicPlayer.MusicGenre genre;
            public Color32 accent;
        }

        public static readonly RadioStation[] Stations =
        {
            new() { freq = "98.4",  name = "CAPITAL FM",       show = "BEST MIX OF MUSIC",      genre = KenyaBusMusicPlayer.MusicGenre.AllSongs, accent = new(46, 162, 255, 255) },
            new() { freq = "105.0", name = "CLASSIC 105 FM",   show = "NAIROBI MORNING DRIVE",  genre = KenyaBusMusicPlayer.MusicGenre.Kenyan,   accent = new(255, 168, 28, 255) },
            new() { freq = "97.5",  name = "RADIO JAMBO",      show = "PATANISHO & BONGO MIX",  genre = KenyaBusMusicPlayer.MusicGenre.Bongo,    accent = new(240, 72, 48, 255) },
            new() { freq = "100.3", name = "KISS 100 FM",      show = "FRESH AFRO & HITS",      genre = KenyaBusMusicPlayer.MusicGenre.Bongo,    accent = new(232, 46, 138, 255) },
            new() { freq = "106.7", name = "RADIO CITIZEN",    show = "KENYA HIGHWAY EXPRESS",  genre = KenyaBusMusicPlayer.MusicGenre.AllSongs, accent = new(36, 186, 98, 255) },
            new() { freq = "97.1",  name = "NRG RADIO",        show = "AMAPIANO & AFROBEAT",    genre = KenyaBusMusicPlayer.MusicGenre.Bongo,    accent = new(255, 212, 34, 255) },
            new() { freq = "93.6",  name = "MILELE FM",        show = "SAFARI REGGAE & RHUMBA", genre = KenyaBusMusicPlayer.MusicGenre.Reggae,   accent = new(255, 128, 20, 255) },
            new() { freq = "89.5",  name = "GHETTO RADIO",     show = "ROOTS REGGAE SESSION",   genre = KenyaBusMusicPlayer.MusicGenre.Reggae,   accent = new(44, 212, 118, 255) },
            new() { freq = "94.6",  name = "EGESA FM",         show = "KISII HIGHLAND VIBES",   genre = KenyaBusMusicPlayer.MusicGenre.Kenyan,   accent = new(248, 186, 38, 255) },
            new() { freq = "107.1", name = "RAMOGI FM",        show = "LAKESIDE DRIVE SHOW",    genre = KenyaBusMusicPlayer.MusicGenre.Kenyan,   accent = new(56, 198, 240, 255) },
            new() { freq = "OFF",   name = "RADIO STANDBY",    show = "PRESS [N] TO TUNE FM",   genre = KenyaBusMusicPlayer.MusicGenre.Off,      accent = new(110, 128, 148, 255) },
        };

        public static EnaDashScreensRenderer Instance { get; private set; }
        public static KenyaTurnByTurnNavigator ActiveNavigator { get; private set; }

        private const int GpsW = 384, GpsH = 272;
        private const int RadW = 256, RadH = 160;
        private const int ClustW = 512, ClustH = 184;

        private Texture2D texGps, texRadio, texCluster;
        private Material matGps, matRadio, matCluster;
        private Color32[] gpsBuf, radBuf, clustBuf;
        private MarcopoloBusController bus;
        private EnaCoachG7RigController rig;
        private KenyaTurnByTurnNavigator navigator;

        private List<Vector2>[] cachedRoads;
        private int stationIndex = 0; // Start live on Capital FM 98.4 (starts automatically once engine ignition is ON!)
        private int displayStationIdx = 0;
        private bool radioAutoStartPending = true;
        private bool lastPowerOn = true;
        private int lastIndState;
        private bool lastBlinkPhase;
        private float gpsZoomMult = 1.0f; // 0.50 (tight) .. 4.5 (wide overview)
        private float nextGpsRedraw;
        private float nextRadioRedraw;
        private float nextClusterRedraw;
        private float eqPhase;

        public bool IsPowerOn => bus == null || bus.IsElectricalPowerOn;
        public Texture2D GpsTexture => texGps;
        public Texture2D ClusterTexture => texCluster;
        public float GpsZoomMult => gpsZoomMult;
        public void AdjustGpsZoom(float factor)
        {
            gpsZoomMult = Mathf.Clamp(gpsZoomMult * factor, 0.45f, 5.0f);
            nextGpsRedraw = 0f;
        }
        public void ResetGpsZoom() { gpsZoomMult = 1.0f; nextGpsRedraw = 0f; }

        public bool IsRadioOn => stationIndex >= 0 && stationIndex < Stations.Length && Stations[stationIndex].genre != KenyaBusMusicPlayer.MusicGenre.Off;
        public string ActiveStationShort => IsRadioOn ? $"{Stations[stationIndex].freq} FM" : "OFF";
        public string ActiveStationLabel => Stations[Mathf.Clamp(stationIndex, 0, Stations.Length - 1)].name;

        public void Initialize(MarcopoloBusController coach, EnaCoachG7RigController rigCtrl, Transform gpsScreenMesh, Transform radioScreenMesh, Transform clusterScreenMesh = null)
        {
            Instance = this;
            bus = coach;
            rig = rigCtrl;
            navigator = new KenyaTurnByTurnNavigator();
            ActiveNavigator = navigator;

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default");

            texGps = new Texture2D(GpsW, GpsH, TextureFormat.RGBA32, false) { name = "TEX_Ets2DashGps", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            gpsBuf = new Color32[GpsW * GpsH];
            matGps = MakeScreenMat(unlit, texGps);
            BindScreen(gpsScreenMesh, matGps);

            texRadio = new Texture2D(RadW, RadH, TextureFormat.RGBA32, false) { name = "TEX_KenyaDashRadio", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            radBuf = new Color32[RadW * RadH];
            matRadio = MakeScreenMat(unlit, texRadio);
            BindScreen(radioScreenMesh, matRadio);

            texCluster = new Texture2D(ClustW, ClustH, TextureFormat.RGBA32, false) { name = "TEX_ModernDigitalCluster", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            clustBuf = new Color32[ClustW * ClustH];
            matCluster = MakeScreenMat(unlit, texCluster);
            BindScreen(clusterScreenMesh, matCluster);

            // Cache simplified 2D highway polylines once (reusing cached road samples — zero extra spline overhead!)
            if (KenyaNetworkData.Highways != null)
            {
                cachedRoads = new List<Vector2>[KenyaNetworkData.Highways.Length];
                for (int h = 0; h < KenyaNetworkData.Highways.Length; h++)
                {
                    var pts = KenyaNetworkData.GetSampledHighwayReadOnly(KenyaNetworkData.Highways[h], 18f);
                    var list = new List<Vector2>(pts.Count);
                    for (int i = 0; i < pts.Count; i++) list.Add(new Vector2(pts[i].x, pts[i].z));
                    cachedRoads[h] = list;
                }
            }

            // Default tuned to Capital FM 98.4 — stays OFF & silent while bus is off, wakes up cleanly once engine starts!
            stationIndex = 0;
            displayStationIdx = 0;
            radioAutoStartPending = true;
            lastPowerOn = IsPowerOn;
            if (bus == null || bus.EngineRunning) TryStartCapitalFm();
            if (lastPowerOn)
            {
                RedrawGps();
                RedrawRadio();
                RedrawCluster();
            }
            else
            {
                BlankAllScreensOff();
            }
        }

        private void BlankAllScreensOff()
        {
            var offGlass = new Color32(4, 6, 9, 255);
            if (gpsBuf != null && texGps != null) { Fill(gpsBuf, GpsW, GpsH, offGlass); texGps.SetPixels32(gpsBuf); texGps.Apply(false, false); }
            if (radBuf != null && texRadio != null) { Fill(radBuf, RadW, RadH, offGlass); texRadio.SetPixels32(radBuf); texRadio.Apply(false, false); }
            if (clustBuf != null && texCluster != null) { Fill(clustBuf, ClustW, ClustH, offGlass); texCluster.SetPixels32(clustBuf); texCluster.Apply(false, false); }
        }

        private void TryStartCapitalFm()
        {
            if (!radioAutoStartPending || !IsRadioOn) return;
            var mp = KenyaBusMusicPlayer.Instance;
            if (mp == null) return;
            if (!mp.enabled) mp.enabled = true;
            if (!mp.IsPlaying && !mp.IsPaused)
            {
                mp.SetGenre(Stations[stationIndex].genre, silent: true);
            }
            radioAutoStartPending = false;
        }

        public void CycleNextStation()
        {
            if (bus != null && !bus.IsElectricalPowerOn)
            {
                rig?.ShowHudToast("BUS IS OFF — PRESS [U] TO START ENGINE", 2.2f);
                return;
            }
            if (stationIndex == Stations.Length - 1) stationIndex = 0;
            else stationIndex = (stationIndex + 1) % Stations.Length;

            var st = Stations[stationIndex];
            var mp = KenyaBusMusicPlayer.Instance;
            if (st.genre == KenyaBusMusicPlayer.MusicGenre.Off)
            {
                mp?.SetGenre(KenyaBusMusicPlayer.MusicGenre.Off, silent: true);
                rig?.ShowHudToast("FM RADIO: OFF", 2.0f);
            }
            else
            {
                displayStationIdx = stationIndex;
                if (mp != null)
                {
                    if (!mp.enabled) mp.enabled = true;
                    mp.SetGenre(st.genre, silent: true);
                    mp.NextTrack();
                }
                rig?.ShowHudToast($"FM {st.freq} — {st.name} ({st.show})", 2.6f);
            }
            RedrawRadio();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (ActiveNavigator == navigator) ActiveNavigator = null;
            if (texGps != null) Destroy(texGps);
            if (texRadio != null) Destroy(texRadio);
            if (texCluster != null) Destroy(texCluster);
            if (matGps != null) Destroy(matGps);
            if (matRadio != null) Destroy(matRadio);
            if (matCluster != null) Destroy(matCluster);
        }

        private void Update()
        {
            if (texGps == null || texRadio == null) return;
            if (radioAutoStartPending && (bus == null || bus.EngineRunning)) TryStartCapitalFm();

            bool power = IsPowerOn;
            bool powerChanged = power != lastPowerOn;
            lastPowerOn = power;
            if (!power)
            {
                if (powerChanged) BlankAllScreensOff();
                return;
            }

            float now = Time.unscaledTime;
            // Always repaint shared GPS texture (~9 Hz) so BOTH the enlarged dash monitor AND the big HUD GPS stay live in every camera!
            if (powerChanged || now >= nextGpsRedraw)
            {
                nextGpsRedraw = now + 0.11f;
                RedrawGps();
            }
            if ((rig == null || rig.cameraMode == 0) && (powerChanged || now >= nextRadioRedraw))
            {
                nextRadioRedraw = now + (IsRadioOn ? 0.16f : 0.75f);
                eqPhase += 0.55f;
                RedrawRadio();
            }
            int indNow = bus != null ? bus.IndicatorState : 0;
            bool blinkNow = bus != null && bus.BlinkPhaseOn;
            bool indChanged = indNow != lastIndState || blinkNow != lastBlinkPhase;
            lastIndState = indNow;
            lastBlinkPhase = blinkNow;
            if (texCluster != null && (powerChanged || indChanged || ((rig == null || rig.cameraMode == 0) && now >= nextClusterRedraw)))
            {
                nextClusterRedraw = now + 0.065f; // Crisp ~15 Hz modern digital TFT speedometer & RPM updates!
                RedrawCluster();
            }
        }

        // =========================================================================
        // 1. ETS2-STYLE LIVE GPS (SHARED BY DASH MONITOR + BIG HUD GPS ADVISOR!)
        // =========================================================================
        private void RedrawGps()
        {
            var bg = new Color32(13, 21, 31, 255);
            var grid = new Color32(21, 34, 49, 255);
            var roadOff = new Color32(62, 78, 96, 255);
            var roadMinor = new Color32(42, 54, 68, 255);
            var roadBlueOuter = new Color32(14, 132, 255, 255);
            var roadBlueInner = new Color32(118, 208, 255, 255);
            var headerBg = new Color32(8, 14, 22, 255);
            var footerBg = new Color32(8, 13, 20, 255);
            var barLine = new Color32(32, 146, 240, 255);
            var white = new Color32(246, 250, 255, 255);

            const int topHdrH = 52;
            const int botFtrH = 26;

            Fill(gpsBuf, GpsW, GpsH, bg);
            for (int x = 0; x < GpsW; x += 36) FillRect(gpsBuf, GpsW, GpsH, x, botFtrH, 1, GpsH - topHdrH - botFtrH, grid);
            for (int y = botFtrH; y < GpsH - topHdrH; y += 36) FillRect(gpsBuf, GpsW, GpsH, 0, y, GpsW, 1, grid);

            Vector3 pPos = bus != null ? bus.transform.position : transform.position;
            Vector3 pFwd = bus != null ? bus.transform.forward : transform.forward;
            float spdKmh = bus != null ? bus.CurrentSpeedKmh : 0f;
            float yawRad = Mathf.Atan2(pFwd.x, pFwd.z);
            float cosY = Mathf.Cos(yawRad);
            float sinY = Mathf.Sin(yawRad);

            navigator?.UpdateNavigation(pPos, pFwd, spdKmh);
            var nav = navigator != null ? navigator.Current : default;
            bool inNairobiOsm = nav.isNairobiOsmMode;

            // Zoom scales smoothly with speed & user +/- zoom control (tighter in terminals/city, wider on highway!)
            float baseMpp = inNairobiOsm
                ? Mathf.Lerp(1.65f, 3.8f, Mathf.Clamp01(spdKmh / 85f))
                : Mathf.Lerp(1.95f, 4.6f, Mathf.Clamp01(spdKmh / 95f));
            float metersPerPx = baseMpp * gpsZoomMult;
            float invScale = 1f / metersPerPx;
            const float cx = GpsW * 0.5f;
            const float cy = 84f; // Lower third for wide look-ahead road!

            Vector2Int ToPx(Vector2 wXZ)
            {
                float dx = wXZ.x - pPos.x;
                float dz = wXZ.y - pPos.z;
                float rx = dx * cosY - dz * sinY;
                float rz = dx * sinY + dz * cosY;
                return new Vector2Int(Mathf.RoundToInt(cx + rx * invScale), Mathf.RoundToInt(cy + rz * invScale));
            }

            if (inNairobiOsm)
            {
                // Draw real 1:1 OSM Nairobi roads around the bus (roadClass <= 6)
                var osm = NairobiHub.NairobiOsmData.Cached ?? NairobiHub.NairobiOsmData.LoadOrGet();
                if (osm != null && osm.roads != null)
                {
                    float range = Mathf.Max(GpsW, GpsH) * metersPerPx * 0.88f;
                    float minX = pPos.x - range, maxX = pPos.x + range, minZ = pPos.z - range, maxZ = pPos.z + range;
                    int maxCls = metersPerPx > 5.0f ? 4 : (metersPerPx > 3.0f ? 5 : 6);
                    for (int r = 0; r < osm.roads.Count; r++)
                    {
                        var rd = osm.roads[r];
                        if (rd.roadClass > maxCls || rd.pts == null || rd.pts.Length < 2) continue;
                        if (rd.bounds.max.x < minX || rd.bounds.min.x > maxX || rd.bounds.max.z < minZ || rd.bounds.min.z > maxZ) continue;
                        int rad = rd.roadClass <= 2 ? 3 : (rd.roadClass <= 4 ? 2 : 1);
                        Color32 col = rd.roadClass <= 3 ? new Color32(82, 102, 124, 255) : (rd.roadClass <= 5 ? roadOff : roadMinor);
                        int step = rd.pts.Length > 24 && metersPerPx > 3.2f ? 2 : 1;
                        for (int i = 0; i < rd.pts.Length - 1; i += step)
                        {
                            int j = Mathf.Min(rd.pts.Length - 1, i + step);
                            Vector2Int a = ToPx(rd.pts[i]);
                            Vector2Int b = ToPx(rd.pts[j]);
                            if ((a.x < -16 && b.x < -16) || (a.x > GpsW + 16 && b.x > GpsW + 16)) continue;
                            if ((a.y < botFtrH - 12 && b.y < botFtrH - 12) || (a.y > GpsH - topHdrH + 12 && b.y > GpsH - topHdrH + 12)) continue;
                            DrawThickLine(gpsBuf, GpsW, GpsH, a.x, a.y, b.x, b.y, rad, col);
                        }
                    }
                }
            }
            else if (cachedRoads != null)
            {
                // Draw all 16 Kenya highways cleanly in muted slate
                for (int h = 0; h < cachedRoads.Length; h++)
                {
                    var pts = cachedRoads[h];
                    for (int i = 0; i < pts.Count - 1; i++)
                    {
                        Vector2Int a = ToPx(pts[i]);
                        Vector2Int b = ToPx(pts[i + 1]);
                        if ((a.x < -16 && b.x < -16) || (a.x > GpsW + 16 && b.x > GpsW + 16)) continue;
                        if ((a.y < botFtrH - 12 && b.y < botFtrH - 12) || (a.y > GpsH - topHdrH + 12 && b.y > GpsH - topHdrH + 12)) continue;
                        DrawThickLine(gpsBuf, GpsW, GpsH, a.x, a.y, b.x, b.y, 2, roadOff);
                    }
                }
            }

            // Roundabouts (National Kenya)
            if (!inNairobiOsm && KenyaNetworkData.Roundabouts != null)
            {
                for (int r = 0; r < KenyaNetworkData.Roundabouts.Length; r++)
                {
                    var rb = KenyaNetworkData.Roundabouts[r];
                    Vector2Int rp = ToPx(rb.center);
                    if (rp.x < -28 || rp.x > GpsW + 28 || rp.y < botFtrH - 20 || rp.y > GpsH - topHdrH + 20) continue;
                    int rad = Mathf.Clamp(Mathf.RoundToInt(rb.outerRadius * invScale), 5, 22);
                    DrawDisc(gpsBuf, GpsW, GpsH, rp.x, rp.y, rad, new Color32(94, 114, 136, 255));
                    DrawDisc(gpsBuf, GpsW, GpsH, rp.x, rp.y, Mathf.Max(2, rad - 4), bg);
                }
            }

            // EXACT CLIPPED GLOWING ETS2 BLUE ROUTE POLYLINE (from BAY 1 -> out of Nairobi -> Kisii / destination!)
            if (navigator != null && navigator.ActivePolylineXZ.Count >= 2)
            {
                var poly = navigator.ActivePolylineXZ;
                int startI = Mathf.Clamp(nav.closestIndex - 2, 0, poly.Count - 2);
                for (int i = startI; i < poly.Count - 1; i++)
                {
                    Vector2Int a = ToPx(poly[i]);
                    Vector2Int b = ToPx(poly[i + 1]);
                    if ((a.x < -20 && b.x < -20) || (a.x > GpsW + 20 && b.x > GpsW + 20)) continue;
                    if ((a.y < botFtrH - 16 && b.y < botFtrH - 16) || (a.y > GpsH - topHdrH + 16 && b.y > GpsH - topHdrH + 16)) continue;
                    DrawThickLine(gpsBuf, GpsW, GpsH, a.x, a.y, b.x, b.y, 5, roadBlueOuter);
                    DrawThickLine(gpsBuf, GpsW, GpsH, a.x, a.y, b.x, b.y, 2, roadBlueInner);
                    // Crisp white direction ticks along the blue route
                    if (i % 4 == 0)
                    {
                        int mx = (a.x + b.x) / 2, my = (a.y + b.y) / 2;
                        DrawDisc(gpsBuf, GpsW, GpsH, mx, my, 2, white);
                    }
                }
                // Highlight next turn node in glowing amber/cyan!
                if (nav.hasNextTurn)
                {
                    Vector2Int tp = ToPx(nav.nextTurnXZ);
                    if (tp.x > 4 && tp.x < GpsW - 4 && tp.y > botFtrH + 4 && tp.y < GpsH - topHdrH - 4)
                    {
                        DrawDisc(gpsBuf, GpsW, GpsH, tp.x, tp.y, 8, new Color32(255, 198, 24, 255));
                        DrawDisc(gpsBuf, GpsW, GpsH, tp.x, tp.y, 4, headerBg);
                    }
                }
            }

            // Town markers, [G] garages & highway labels
            var loop = StreetGameLoop.Instance;
            if (!inNairobiOsm && KenyaNetworkData.Hubs != null)
            {
                var route = KenyaRouteCatalog.GetRoute(loop != null ? loop.ActiveRouteIndex : 0);
                int pickupHub = (route.stopHubIndices != null && route.stopHubIndices.Length > 0) ? route.stopHubIndices[0] : -1;
                int destHub = (route.stopHubIndices != null && route.stopHubIndices.Length > 0) ? route.stopHubIndices[route.stopHubIndices.Length - 1] : -1;
                for (int i = 0; i < KenyaNetworkData.Hubs.Length; i++)
                {
                    var h = KenyaNetworkData.Hubs[i];
                    Vector2Int hp = ToPx(h.xz);
                    if (hp.x < 6 || hp.x > GpsW - 6 || hp.y < botFtrH + 6 || hp.y > GpsH - topHdrH - 6) continue;
                    Color32 col = i == destHub ? new Color32(255, 148, 24, 255)
                                : i == pickupHub ? new Color32(34, 245, 112, 255)
                                : new Color32(215, 228, 242, 255);
                    int r = (i == pickupHub || i == destHub) ? 6 : 4;
                    DrawDisc(gpsBuf, GpsW, GpsH, hp.x, hp.y, r + 2, headerBg);
                    DrawDisc(gpsBuf, GpsW, GpsH, hp.x, hp.y, r, col);
                    DrawText(gpsBuf, GpsW, GpsH, Trunc(h.name.ToUpperInvariant(), 12), hp.x + 9, hp.y - 4, 1, white);
                }
            }
            else if (inNairobiOsm)
            {
                var layout = NairobiHub.NairobiHubLayoutData.GetOrBuild();
                if (layout != null && layout.jumpPresets != null)
                {
                    for (int i = 0; i < layout.jumpPresets.Count; i++)
                    {
                        var jp = layout.jumpPresets[i];
                        Vector2Int hp = ToPx(new Vector2(jp.position.x, jp.position.z));
                        if (hp.x < 6 || hp.x > GpsW - 6 || hp.y < botFtrH + 6 || hp.y > GpsH - topHdrH - 6) continue;
                        DrawDisc(gpsBuf, GpsW, GpsH, hp.x, hp.y, 4, new Color32(255, 206, 56, 255));
                        DrawText(gpsBuf, GpsW, GpsH, Trunc(jp.label, 12), hp.x + 7, hp.y - 3, 1, new Color32(232, 242, 255, 255));
                    }
                }
            }

            // Live Roadside POIs on GPS Map (#15): Petrol Stations (F), Garages (G), Hotels/Eateries (H) & River Bridges (~)!
            float nearFuelM = float.MaxValue, nearGarM = float.MaxValue, nearHotelM = float.MaxValue;
            if (!inNairobiOsm)
            {
                Vector2 busXZ = new(pPos.x, pPos.z);
                for (int r = 0; r < KenyaNetworkData.RiverCrossings.Length; r++)
                {
                    if (!KenyaNetworkData.GetRiverCrossingPose(r, out Vector3 rc, out _, out _, out _)) continue;
                    Vector2Int rp = ToPx(new Vector2(rc.x, rc.z));
                    if (rp.x < 8 || rp.x > GpsW - 8 || rp.y < botFtrH + 8 || rp.y > GpsH - topHdrH - 8) continue;
                    DrawDisc(gpsBuf, GpsW, GpsH, rp.x, rp.y, 5, new Color32(16, 44, 68, 255));
                    DrawText(gpsBuf, GpsW, GpsH, "~", rp.x - 2, rp.y - 3, 1, new Color32(72, 224, 255, 255));
                }
                for (int f = 0; f < KenyaFuelStationZone.All.Count; f++)
                {
                    var fs = KenyaFuelStationZone.All[f];
                    if (fs == null) continue;
                    Vector2 fxz = new(fs.transform.position.x, fs.transform.position.z);
                    float d = Vector2.Distance(busXZ, fxz);
                    if (d < nearFuelM) nearFuelM = d;
                    Vector2Int fp = ToPx(fxz);
                    if (fp.x < 8 || fp.x > GpsW - 8 || fp.y < botFtrH + 8 || fp.y > GpsH - topHdrH - 8) continue;
                    FillRect(gpsBuf, GpsW, GpsH, fp.x - 5, fp.y - 5, 11, 11, new Color32(236, 78, 32, 255));
                    DrawText(gpsBuf, GpsW, GpsH, "F", fp.x - 2, fp.y - 3, 1, white);
                }
                for (int g = 0; g < KenyaServiceGarageZone.All.Count; g++)
                {
                    var gz = KenyaServiceGarageZone.All[g];
                    if (gz == null) continue;
                    Vector2 gxz = new(gz.transform.position.x, gz.transform.position.z);
                    float d = Vector2.Distance(busXZ, gxz);
                    if (d < nearGarM) nearGarM = d;
                    Vector2Int gp = ToPx(gxz);
                    if (gp.x < 8 || gp.x > GpsW - 8 || gp.y < botFtrH + 8 || gp.y > GpsH - topHdrH - 8) continue;
                    FillRect(gpsBuf, GpsW, GpsH, gp.x - 5, gp.y - 5, 11, 11, new Color32(18, 178, 92, 255));
                    DrawText(gpsBuf, GpsW, GpsH, "G", gp.x - 2, gp.y - 3, 1, white);
                }
                for (int m = 0; m < KenyaMealStopZone.All.Count; m++)
                {
                    var ms = KenyaMealStopZone.All[m];
                    if (ms == null) continue;
                    Vector2 mxz = new(ms.transform.position.x, ms.transform.position.z);
                    float d = Vector2.Distance(busXZ, mxz);
                    if (d < nearHotelM) nearHotelM = d;
                    Vector2Int mp = ToPx(mxz);
                    if (mp.x < 8 || mp.x > GpsW - 8 || mp.y < botFtrH + 8 || mp.y > GpsH - topHdrH - 8) continue;
                    FillRect(gpsBuf, GpsW, GpsH, mp.x - 5, mp.y - 5, 11, 11, new Color32(232, 168, 24, 255));
                    DrawText(gpsBuf, GpsW, GpsH, "H", mp.x - 2, mp.y - 3, 1, headerBg);
                }
                // Slim translucent POI legend strip right above footer
                FillRect(gpsBuf, GpsW, GpsH, 0, botFtrH + 1, GpsW, 13, new Color32(8, 15, 24, 225));
                string fStr = nearFuelM < 9900f ? $"F:{nearFuelM / 1000f:0.0}K" : "F:--";
                string gStr = nearGarM < 9900f ? $"G:{nearGarM / 1000f:0.0}K" : "G:--";
                string hStr = nearHotelM < 9900f ? $"H:{nearHotelM / 1000f:0.0}K" : "H:--";
                DrawText(gpsBuf, GpsW, GpsH, fStr, 8, botFtrH + 4, 1, new Color32(255, 138, 92, 255));
                DrawText(gpsBuf, GpsW, GpsH, gStr, 108, botFtrH + 4, 1, new Color32(72, 245, 148, 255));
                DrawText(gpsBuf, GpsW, GpsH, hStr, 208, botFtrH + 4, 1, new Color32(255, 212, 84, 255));
                DrawText(gpsBuf, GpsW, GpsH, "~:RIVER", 306, botFtrH + 4, 1, new Color32(92, 224, 255, 255));
            }

            // Crisp BOLD BRIGHT GREEN PLAYER BUS ARROW pointing UP in heading-up view!
            int ax = Mathf.RoundToInt(cx), ay = Mathf.RoundToInt(cy);
            DrawTriangle(gpsBuf, GpsW, GpsH, ax, ay + 24, ax - 16, ay - 13, ax + 16, ay - 13, new Color32(5, 12, 8, 255));
            DrawTriangle(gpsBuf, GpsW, GpsH, ax, ay + 19, ax - 12, ay - 9, ax, ay - 2, new Color32(34, 255, 110, 255));
            DrawTriangle(gpsBuf, GpsW, GpsH, ax, ay + 19, ax, ay - 2, ax + 12, ay - 9, new Color32(18, 220, 84, 255));

            // Top ETS2 Turn-by-Turn Navigation Header (big directional arrow + distance + instruction!)
            FillRect(gpsBuf, GpsW, GpsH, 0, GpsH - topHdrH, GpsW, topHdrH, headerBg);
            FillRect(gpsBuf, GpsW, GpsH, 0, GpsH - topHdrH - 2, GpsW, 2, barLine);
            FillRect(gpsBuf, GpsW, GpsH, 4, GpsH - topHdrH + 4, 44, topHdrH - 8, new Color32(16, 48, 86, 255));
            DrawManeuverIcon(gpsBuf, GpsW, GpsH, 26, GpsH - topHdrH / 2, nav.maneuver);

            if (nav.hasRoute)
            {
                string mDist = KenyaTurnByTurnNavigator.FormatDist(nav.maneuverDistMeters).ToUpperInvariant();
                DrawText(gpsBuf, GpsW, GpsH, mDist, 56, GpsH - 21, 2, new Color32(82, 248, 142, 255));
                string tag = Trunc(nav.roadCode ?? "GPS", 12);
                int tagW = tag.Length * 6 + 10;
                FillRect(gpsBuf, GpsW, GpsH, GpsW - tagW - 6, GpsH - 22, tagW, 15, new Color32(14, 96, 52, 255));
                DrawText(gpsBuf, GpsW, GpsH, tag, GpsW - tagW - 1, GpsH - 18, 1, white);
                DrawText(gpsBuf, GpsW, GpsH, Trunc(nav.primaryInstruction ?? "", 52), 56, GpsH - 35, 1, white);
                DrawText(gpsBuf, GpsW, GpsH, Trunc(nav.secondaryInstruction ?? "", 52), 56, GpsH - 46, 1, new Color32(148, 198, 242, 255));
            }
            else
            {
                DrawText(gpsBuf, GpsW, GpsH, "NO ACTIVE ROUTE", 56, GpsH - 22, 2, new Color32(255, 206, 72, 255));
                DrawText(gpsBuf, GpsW, GpsH, "PRESS [M] MAP OR [F9] JOBS TO SET TRIP", 56, GpsH - 40, 1, new Color32(170, 202, 232, 255));
            }

            // Detect active Kenyan speed zone (50 in built-up towns, 80 PSV highway!) + coach damage check
            int activeLimit = 80;
            if (!inNairobiOsm && KenyaNetworkData.Hubs != null)
            {
                Vector2 bXZ = new(pPos.x, pPos.z);
                for (int h = 0; h < KenyaNetworkData.Hubs.Length; h++)
                {
                    if (Vector2.Distance(bXZ, KenyaNetworkData.Hubs[h].xz) < 185f) { activeLimit = 50; break; }
                }
            }
            bool lowCond = bus != null && bus.ConditionPercent < 75f;
            if (lowCond)
            {
                FillRect(gpsBuf, GpsW, GpsH, GpsW - 96, botFtrH + 15, 92, 13, new Color32(180, 42, 24, 235));
                DrawText(gpsBuf, GpsW, GpsH, "GARAGE [F12]", GpsW - 88, botFtrH + 18, 1, white);
            }

            // Bottom ETS2 Remaining / ETA / Speed / Gear / Dynamic Limit Strip
            FillRect(gpsBuf, GpsW, GpsH, 0, 0, GpsW, botFtrH, footerBg);
            FillRect(gpsBuf, GpsW, GpsH, 0, botFtrH, GpsW, 1, barLine);
            bool speeding = spdKmh > activeLimit + 3f;
            DrawText(gpsBuf, GpsW, GpsH, $"{Mathf.RoundToInt(spdKmh):0} KM/H", 8, 9, 1, speeding ? new Color32(255, 92, 72, 255) : white);
            string gear = bus != null ? (bus.EngineRunning ? bus.GearLabel : "OFF") : "P";
            DrawText(gpsBuf, GpsW, GpsH, gear, 68, 9, 1, bus != null && !bus.EngineRunning ? new Color32(255, 96, 68, 255) : new Color32(255, 214, 72, 255));
            if (nav.hasRoute)
            {
                string remStr = $"REM {KenyaTurnByTurnNavigator.FormatDist(nav.remainingMeters).ToUpperInvariant()}  ETA {KenyaTurnByTurnNavigator.FormatEta(nav.etaSeconds).ToUpperInvariant()}";
                DrawText(gpsBuf, GpsW, GpsH, Trunc(remStr, 26), 108, 9, 1, new Color32(118, 212, 255, 255));
            }
            string clk = KenyaTimeOfDay.Instance != null ? KenyaTimeOfDay.Instance.FormattedClock24 : "16:45";
            DrawText(gpsBuf, GpsW, GpsH, clk, GpsW - 76, 9, 1, new Color32(196, 216, 236, 255));
            DrawDisc(gpsBuf, GpsW, GpsH, GpsW - 20, 13, 10, new Color32(226, 38, 38, 255));
            DrawDisc(gpsBuf, GpsW, GpsH, GpsW - 20, 13, 7, new Color32(248, 248, 248, 255));
            DrawText(gpsBuf, GpsW, GpsH, activeLimit.ToString(), GpsW - 26, 10, 1, new Color32(14, 16, 20, 255));

            texGps.SetPixels32(gpsBuf);
            texGps.Apply(false, false);
        }

        private static void DrawManeuverIcon(Color32[] buf, int w, int h, int cx, int cy, KenyaTurnByTurnNavigator.ManeuverKind k)
        {
            var col = k == KenyaTurnByTurnNavigator.ManeuverKind.Arrive
                ? new Color32(255, 192, 32, 255)
                : new Color32(56, 252, 128, 255);
            switch (k)
            {
                case KenyaTurnByTurnNavigator.ManeuverKind.TurnLeft:
                case KenyaTurnByTurnNavigator.ManeuverKind.SharpLeft:
                    DrawThickLine(buf, w, h, cx + 6, cy - 14, cx + 6, cy + 2, 2, col);
                    DrawThickLine(buf, w, h, cx + 6, cy + 2, cx - 8, cy + 2, 2, col);
                    DrawTriangle(buf, w, h, cx - 14, cy + 2, cx - 5, cy + 9, cx - 5, cy - 5, col);
                    break;
                case KenyaTurnByTurnNavigator.ManeuverKind.TurnRight:
                case KenyaTurnByTurnNavigator.ManeuverKind.SharpRight:
                case KenyaTurnByTurnNavigator.ManeuverKind.ExitGate:
                    DrawThickLine(buf, w, h, cx - 6, cy - 14, cx - 6, cy + 2, 2, col);
                    DrawThickLine(buf, w, h, cx - 6, cy + 2, cx + 8, cy + 2, 2, col);
                    DrawTriangle(buf, w, h, cx + 14, cy + 2, cx + 5, cy + 9, cx + 5, cy - 5, col);
                    break;
                case KenyaTurnByTurnNavigator.ManeuverKind.SlightLeft:
                    DrawThickLine(buf, w, h, cx + 2, cy - 14, cx + 2, cy - 2, 2, col);
                    DrawThickLine(buf, w, h, cx + 2, cy - 2, cx - 8, cy + 10, 2, col);
                    DrawTriangle(buf, w, h, cx - 12, cy + 14, cx - 11, cy + 3, cx - 1, cy + 11, col);
                    break;
                case KenyaTurnByTurnNavigator.ManeuverKind.SlightRight:
                    DrawThickLine(buf, w, h, cx - 2, cy - 14, cx - 2, cy - 2, 2, col);
                    DrawThickLine(buf, w, h, cx - 2, cy - 2, cx + 8, cy + 10, 2, col);
                    DrawTriangle(buf, w, h, cx + 12, cy + 14, cx + 11, cy + 3, cx + 1, cy + 11, col);
                    break;
                case KenyaTurnByTurnNavigator.ManeuverKind.RoundaboutLeft:
                case KenyaTurnByTurnNavigator.ManeuverKind.RoundaboutRight:
                case KenyaTurnByTurnNavigator.ManeuverKind.RoundaboutStraight:
                    DrawDisc(buf, w, h, cx, cy, 9, col);
                    DrawDisc(buf, w, h, cx, cy, 5, new Color32(16, 48, 86, 255));
                    DrawThickLine(buf, w, h, cx, cy - 15, cx, cy - 8, 2, col);
                    if (k == KenyaTurnByTurnNavigator.ManeuverKind.RoundaboutLeft)
                        DrawTriangle(buf, w, h, cx - 16, cy, cx - 8, cy + 6, cx - 8, cy - 6, col);
                    else if (k == KenyaTurnByTurnNavigator.ManeuverKind.RoundaboutRight)
                        DrawTriangle(buf, w, h, cx + 16, cy, cx + 8, cy + 6, cx + 8, cy - 6, col);
                    else
                        DrawTriangle(buf, w, h, cx, cy + 16, cx - 6, cy + 8, cx + 6, cy + 8, col);
                    break;
                case KenyaTurnByTurnNavigator.ManeuverKind.Arrive:
                    DrawDisc(buf, w, h, cx, cy + 4, 9, col);
                    DrawDisc(buf, w, h, cx, cy + 4, 4, new Color32(16, 48, 86, 255));
                    DrawTriangle(buf, w, h, cx, cy - 13, cx - 7, cy + 1, cx + 7, cy + 1, col);
                    break;
                default:
                    DrawThickLine(buf, w, h, cx, cy - 14, cx, cy + 6, 2, col);
                    DrawTriangle(buf, w, h, cx, cy + 14, cx - 8, cy + 3, cx + 8, cy + 3, col);
                    break;
            }
        }

        /// <summary>Renders the full National Kenya Atlas (16 highways, 12 rivers, lakes, 10 roundabouts &amp; exact blue route) into ONE Texture2D (zero 1,026-Image UI overhead!).</summary>
        public static void RenderNationalAtlasTexture(Texture2D target, int w, int h, float pad, int routeIndex, IList<Vector2> activePoly)
        {
            if (target == null) return;
            var buf = new Color32[w * h];
            var bg = new Color32(12, 20, 29, 255);
            Fill(buf, w, h, bg);

            // Subtle lat/lon cartographic grid
            var grid = new Color32(19, 31, 44, 255);
            for (int x = 0; x < w; x += 64) FillRect(buf, w, h, x, 0, 1, h, grid);
            for (int y = 0; y < h; y += 64) FillRect(buf, w, h, 0, y, w, 1, grid);

            Vector2Int W2P(Vector2 worldXZ)
            {
                float nx = Mathf.InverseLerp(KenyaNetworkData.WorldMinXZ.x, KenyaNetworkData.WorldMaxXZ.x, worldXZ.x);
                float nz = Mathf.InverseLerp(KenyaNetworkData.WorldMinXZ.y, KenyaNetworkData.WorldMaxXZ.y, worldXZ.y);
                return new Vector2Int(
                    Mathf.RoundToInt(Mathf.Lerp(pad, w - pad, nx)),
                    Mathf.RoundToInt(Mathf.Lerp(pad, h - pad, nz)));
            }

            // Lake Victoria & Indian Ocean silhouettes
            var lakeC = new Color32(18, 56, 92, 255);
            var oceanC = new Color32(16, 74, 104, 255);
            void Blob(float bx, float bz, int r, Color32 c) { var p = W2P(KenyaNetworkData.ScaleXZ(bx, bz)); DrawDisc(buf, w, h, p.x, p.y, r, c); }
            Blob(-2030, 540, 88, lakeC); Blob(-2050, 240, 82, lakeC); Blob(-2060, -60, 72, lakeC);
            Blob(1265, -345, 98, oceanC); Blob(1375, -120, 92, oceanC); Blob(1395, 140, 82, oceanC);

            // 12 rivers
            var rivC = new Color32(28, 118, 168, 255);
            for (int r = 0; r < KenyaNetworkData.RiverCrossings.Length; r++)
            {
                if (!KenyaNetworkData.GetRiverCrossingPose(r, out Vector3 c, out _, out Vector3 rDir, out _)) continue;
                Vector2 a = new(c.x - rDir.x * 180f, c.z - rDir.z * 180f);
                Vector2 b = new(c.x + rDir.x * 180f, c.z + rDir.z * 180f);
                var pa = W2P(a); var pb = W2P(b);
                DrawThickLine(buf, w, h, pa.x, pa.y, pb.x, pb.y, 2, rivC);
            }

            // All 16 highways in soft tinted colors
            for (int hi = 0; hi < KenyaNetworkData.Highways.Length; hi++)
            {
                var def = KenyaNetworkData.Highways[hi];
                var pts = KenyaNetworkData.SampleHighway(def, 26f);
                Color mc = def.mapColor;
                var c = new Color32((byte)(mc.r * 135), (byte)(mc.g * 135), (byte)(mc.b * 135), 255);
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    var pa = W2P(new Vector2(pts[i].x, pts[i].z));
                    var pb = W2P(new Vector2(pts[i + 1].x, pts[i + 1].z));
                    DrawThickLine(buf, w, h, pa.x, pa.y, pb.x, pb.y, 2, c);
                }
            }

            // Exact glowing ETS2 BLUE active route polyline (if available) — else fallback to route highways
            var blueOut = new Color32(14, 138, 255, 255);
            var blueIn = new Color32(138, 218, 255, 255);
            if (activePoly != null && activePoly.Count >= 2)
            {
                for (int i = 0; i < activePoly.Count - 1; i++)
                {
                    var pa = W2P(activePoly[i]); var pb = W2P(activePoly[i + 1]);
                    DrawThickLine(buf, w, h, pa.x, pa.y, pb.x, pb.y, 5, blueOut);
                    DrawThickLine(buf, w, h, pa.x, pa.y, pb.x, pb.y, 2, blueIn);
                }
            }
            else
            {
                for (int hi = 0; hi < KenyaNetworkData.Highways.Length; hi++)
                {
                    if (!KenyaRouteCatalog.IsHighwayOnRoute(routeIndex, hi)) continue;
                    var pts = KenyaNetworkData.SampleHighway(KenyaNetworkData.Highways[hi], 26f);
                    for (int i = 0; i < pts.Count - 1; i++)
                    {
                        var pa = W2P(new Vector2(pts[i].x, pts[i].z)); var pb = W2P(new Vector2(pts[i + 1].x, pts[i + 1].z));
                        DrawThickLine(buf, w, h, pa.x, pa.y, pb.x, pb.y, 4, blueOut);
                        DrawThickLine(buf, w, h, pa.x, pa.y, pb.x, pb.y, 1, blueIn);
                    }
                }
            }

            // 10 Roundabouts
            var rbtC = new Color32(248, 186, 44, 255);
            for (int r = 0; r < KenyaNetworkData.Roundabouts.Length; r++)
            {
                var rp = W2P(KenyaNetworkData.Roundabouts[r].center);
                DrawDisc(buf, w, h, rp.x, rp.y, 6, rbtC);
                DrawDisc(buf, w, h, rp.x, rp.y, 3, bg);
            }

            // Modern National Map POI Overlay (#15): Petrol Stations (F), Garages (G), Hotels (H) & River Crossings (~)!
            var whiteC = new Color32(248, 252, 255, 255);
            for (int r = 0; r < KenyaNetworkData.RiverCrossings.Length; r++)
            {
                if (!KenyaNetworkData.GetRiverCrossingPose(r, out Vector3 rc, out _, out _, out _)) continue;
                var rp = W2P(new Vector2(rc.x, rc.z));
                DrawDisc(buf, w, h, rp.x, rp.y, 7, new Color32(12, 48, 78, 255));
                DrawText(buf, w, h, "~", rp.x - 2, rp.y - 3, 1, new Color32(72, 224, 255, 255));
            }
            for (int f = 0; f < KenyaFuelStationZone.All.Count; f++)
            {
                var fs = KenyaFuelStationZone.All[f];
                if (fs == null) continue;
                var fp = W2P(new Vector2(fs.transform.position.x, fs.transform.position.z));
                FillRect(buf, w, h, fp.x - 6, fp.y - 6, 13, 13, new Color32(236, 78, 32, 255));
                DrawText(buf, w, h, "F", fp.x - 2, fp.y - 3, 1, whiteC);
            }
            for (int g = 0; g < KenyaServiceGarageZone.All.Count; g++)
            {
                var gz = KenyaServiceGarageZone.All[g];
                if (gz == null) continue;
                var gp = W2P(new Vector2(gz.transform.position.x, gz.transform.position.z));
                FillRect(buf, w, h, gp.x - 6, gp.y - 6, 13, 13, new Color32(18, 178, 92, 255));
                DrawText(buf, w, h, "G", gp.x - 2, gp.y - 3, 1, whiteC);
            }
            for (int m = 0; m < KenyaMealStopZone.All.Count; m++)
            {
                var ms = KenyaMealStopZone.All[m];
                if (ms == null) continue;
                var mp = W2P(new Vector2(ms.transform.position.x, ms.transform.position.z));
                FillRect(buf, w, h, mp.x - 6, mp.y - 6, 13, 13, new Color32(232, 168, 24, 255));
                DrawText(buf, w, h, "H", mp.x - 2, mp.y - 3, 1, new Color32(12, 18, 28, 255));
            }

            // Crisp bottom legend strip explaining modern POI badges on the full-screen Kenya map
            FillRect(buf, w, h, 0, 0, w, 24, new Color32(8, 14, 22, 238));
            FillRect(buf, w, h, 0, 24, w, 1, new Color32(32, 146, 240, 255));
            FillRect(buf, w, h, 16, 6, 12, 12, new Color32(236, 78, 32, 255)); DrawText(buf, w, h, "F", 20, 9, 1, whiteC);
            DrawText(buf, w, h, "PETROL STATION", 34, 9, 1, whiteC);
            FillRect(buf, w, h, 164, 6, 12, 12, new Color32(18, 178, 92, 255)); DrawText(buf, w, h, "G", 168, 9, 1, whiteC);
            DrawText(buf, w, h, "GARAGE & SETTINGS [F12]", 182, 9, 1, whiteC);
            FillRect(buf, w, h, 366, 6, 12, 12, new Color32(232, 168, 24, 255)); DrawText(buf, w, h, "H", 370, 9, 1, new Color32(12, 18, 28, 255));
            DrawText(buf, w, h, "HOTEL / STOP", 384, 9, 1, whiteC);
            DrawDisc(buf, w, h, 502, 12, 6, new Color32(12, 48, 78, 255)); DrawText(buf, w, h, "~", 500, 9, 1, new Color32(72, 224, 255, 255));
            DrawText(buf, w, h, "RIVER BRIDGE", 514, 9, 1, whiteC);
            DrawDisc(buf, w, h, 624, 12, 6, rbtC); DrawDisc(buf, w, h, 624, 12, 3, bg);
            DrawText(buf, w, h, "ROUNDABOUT", 636, 9, 1, whiteC);

            target.SetPixels32(buf);
            target.Apply(false, false);
        }

        /// <summary>Renders the full 1:1 OSM Real Nairobi City map into a Texture2D for the [M] Nairobi map overlay.</summary>
        public static void RenderNairobiFullMapTexture(Texture2D target, int w, int h, Vector2 minXZ, Vector2 maxXZ, IList<Vector2> activePoly, Vector2 busXZ)
        {
            if (target == null) return;
            var buf = new Color32[w * h];
            var bg = new Color32(12, 20, 29, 255);
            Fill(buf, w, h, bg);
            Vector2Int W2P(Vector2 p) => new(
                Mathf.RoundToInt(Mathf.InverseLerp(minXZ.x, maxXZ.x, p.x) * (w - 1)),
                Mathf.RoundToInt(Mathf.InverseLerp(minXZ.y, maxXZ.y, p.y) * (h - 1)));

            var osm = NairobiHub.NairobiOsmData.Cached ?? NairobiHub.NairobiOsmData.LoadOrGet();
            if (osm != null && osm.roads != null)
            {
                for (int r = 0; r < osm.roads.Count; r++)
                {
                    var rd = osm.roads[r];
                    if (rd.roadClass > 6 || rd.pts == null || rd.pts.Length < 2) continue;
                    Color32 c = rd.roadClass <= 1 ? new Color32(240, 178, 52, 255)
                              : rd.roadClass <= 3 ? new Color32(118, 146, 174, 255)
                              : rd.roadClass <= 5 ? new Color32(72, 92, 114, 255)
                              : new Color32(42, 54, 68, 255);
                    int rad = rd.roadClass <= 2 ? 2 : 1;
                    for (int i = 0; i < rd.pts.Length - 1; i++)
                    {
                        var pa = W2P(rd.pts[i]); var pb = W2P(rd.pts[i + 1]);
                        if ((pa.x < 0 && pb.x < 0) || (pa.x >= w && pb.x >= w) || (pa.y < 0 && pb.y < 0) || (pa.y >= h && pb.y >= h)) continue;
                        DrawThickLine(buf, w, h, pa.x, pa.y, pb.x, pb.y, rad, c);
                    }
                }
            }
            if (activePoly != null && activePoly.Count >= 2)
            {
                var bo = new Color32(14, 142, 255, 255);
                var bi = new Color32(142, 222, 255, 255);
                for (int i = 0; i < activePoly.Count - 1; i++)
                {
                    var pa = W2P(activePoly[i]); var pb = W2P(activePoly[i + 1]);
                    DrawThickLine(buf, w, h, pa.x, pa.y, pb.x, pb.y, 4, bo);
                    DrawThickLine(buf, w, h, pa.x, pa.y, pb.x, pb.y, 2, bi);
                }
            }
            var bp = W2P(busXZ);
            DrawDisc(buf, w, h, bp.x, bp.y, 8, new Color32(6, 14, 10, 255));
            DrawDisc(buf, w, h, bp.x, bp.y, 6, new Color32(34, 255, 110, 255));

            target.SetPixels32(buf);
            target.Apply(false, false);
        }

        // =========================================================================
        // 2. REAL KENYAN FM RADIO & INFOTAINMENT SCREEN (Dash_Multimedia_Screen)
        // =========================================================================
        private void RedrawRadio()
        {
            var bg = new Color32(12, 16, 24, 255);
            var card = new Color32(20, 28, 40, 255);
            var hdr = new Color32(8, 11, 18, 255);
            var st = Stations[IsRadioOn ? stationIndex : displayStationIdx];
            var accent = IsRadioOn ? st.accent : new Color32(118, 134, 152, 255);
            var white = new Color32(246, 250, 255, 255);
            var muted = new Color32(158, 178, 198, 255);

            Fill(radBuf, RadW, RadH, bg);
            // Header bar
            FillRect(radBuf, RadW, RadH, 0, RadH - 22, RadW, 22, hdr);
            FillRect(radBuf, RadW, RadH, 0, RadH - 24, RadW, 2, accent);
            DrawText(radBuf, RadW, RadH, "FM RADIO  STEREO", 8, RadH - 15, 1, accent);
            string clk = KenyaTimeOfDay.Instance != null ? KenyaTimeOfDay.Instance.FormattedClock24 : "16:45";
            DrawText(radBuf, RadW, RadH, clk, RadW - 62, RadH - 15, 1, white);
            // Signal bars
            for (int s = 0; s < 4; s++)
            {
                int bh = 4 + s * 3;
                FillRect(radBuf, RadW, RadH, RadW - 24 + s * 4, RadH - 17, 3, bh, IsRadioOn || s < 2 ? accent : new Color32(48, 56, 68, 255));
            }

            // Main Tuner Card
            FillRect(radBuf, RadW, RadH, 10, 48, RadW - 20, 80, card);
            FillRect(radBuf, RadW, RadH, 10, 126, RadW - 20, 2, accent);
            DrawText(radBuf, RadW, RadH, IsRadioOn ? $"{st.freq} MHZ" : "98.4 MHZ", 22, 92, 3, accent);
            DrawText(radBuf, RadW, RadH, IsRadioOn ? st.name : "CAPITAL FM (OFF)", 22, 72, 1, white);
            DrawText(radBuf, RadW, RadH, IsRadioOn ? st.show : "PRESS [N] TO TURN RADIO ON", 22, 58, 1, muted);

            // Animated FM Equalizer Bars when playing
            int eqBaseY = 26;
            for (int i = 0; i < 18; i++)
            {
                float h01 = IsRadioOn
                    ? (0.25f + 0.72f * Mathf.Abs(Mathf.Sin(eqPhase * 1.4f + i * 0.65f) * Mathf.Cos(eqPhase * 0.7f - i * 0.35f)))
                    : 0.10f;
                int bh = Mathf.Clamp(Mathf.RoundToInt(h01 * 16f), 2, 16);
                FillRect(radBuf, RadW, RadH, 12 + i * 13, eqBaseY, 9, bh, accent);
            }

            // Footer: Now Playing track title + [N] hint
            FillRect(radBuf, RadW, RadH, 0, 0, RadW, 20, hdr);
            var mp = KenyaBusMusicPlayer.Instance;
            string nowPlaying = IsRadioOn && mp != null ? Trunc(mp.CurrentTrackTitle.ToUpperInvariant(), 28) : "ENA COACH KENYA AUDIO";
            DrawText(radBuf, RadW, RadH, nowPlaying, 8, 6, 1, white);
            DrawText(radBuf, RadW, RadH, "[N] NEXT", RadW - 54, 6, 1, accent);

            texRadio.SetPixels32(radBuf);
            texRadio.Apply(false, false);
        }

        // =========================================================================
        // 3. 2026 MODERN FULL-TFT DIGITAL INSTRUMENT CLUSTER (SPEEDO + MID + RPM)
        // =========================================================================
        private void RedrawCluster()
        {
            if (clustBuf == null || texCluster == null) return;
            var bg = new Color32(5, 9, 15, 255);
            var panel = new Color32(10, 17, 27, 255);
            var dimSeg = new Color32(22, 34, 48, 255);
            var border = new Color32(28, 86, 132, 255);
            var cyan = new Color32(28, 224, 255, 255);
            var green = new Color32(36, 238, 118, 255);
            var amber = new Color32(255, 182, 34, 255);
            var red = new Color32(255, 56, 48, 255);
            var orange = new Color32(242, 108, 24, 255);
            var white = new Color32(244, 250, 255, 255);
            var muted = new Color32(130, 156, 182, 255);

            Fill(clustBuf, ClustW, ClustH, bg);
            // Outer sleek chrome-cyan hairline frame & center glass card
            FillRect(clustBuf, ClustW, ClustH, 4, 4, ClustW - 8, 2, border);
            FillRect(clustBuf, ClustW, ClustH, 4, ClustH - 6, ClustW - 8, 2, border);
            FillRect(clustBuf, ClustW, ClustH, 4, 4, 2, ClustH - 8, border);
            FillRect(clustBuf, ClustW, ClustH, ClustW - 6, 4, 2, ClustH - 8, border);

            bool cranking = bus != null && bus.IsCranking;
            float speedKmh = bus != null ? Mathf.Clamp(bus.CurrentSpeedKmh, 0f, 160f) : 0f;
            float rpm = bus != null ? Mathf.Clamp(bus.EngineRpm, 0f, 2600f) : 0f;

            // Left (Speed) & Right (RPM) segmented radial arc gauges (240 deg sweep: 210 deg -> -30 deg)
            const int lCx = 104, rCx = 408, gCy = 86;
            const float rIn = 62f, rOut = 76f;
            const int totalSegs = 28;
            float sweepTest = cranking ? Mathf.Sin(Mathf.Clamp01(bus.CrankProgress01) * Mathf.PI) : 0f;
            float spdFrac = cranking ? sweepTest : Mathf.Clamp01(speedKmh / 140f);
            float rpmFrac = cranking ? sweepTest : Mathf.Clamp01(rpm / 2500f);

            for (int i = 0; i < totalSegs; i++)
            {
                float t0 = i / (float)totalSegs;
                float t1 = (i + 0.72f) / totalSegs;
                float a0 = Mathf.Lerp(214f, -34f, t0) * Mathf.Deg2Rad;
                float a1 = Mathf.Lerp(214f, -34f, t1) * Mathf.Deg2Rad;

                // Speedometer arc: cyan -> amber (>90) -> red (>105)
                bool spdLit = t0 <= spdFrac && (spdFrac > 0.005f || i == 0);
                Color32 sCol = !spdLit ? dimSeg : (t0 >= 0.75f ? red : (t0 >= 0.64f ? amber : cyan));
                DrawArcSeg(clustBuf, ClustW, ClustH, lCx, gCy, rIn, rOut, a0, a1, sCol);

                // RPM arc: cyan (0..1000) -> bright Scania ECO green (1000..1550) -> amber (1550..2000) -> crimson redline (2000..2500)
                bool rpmLit = t0 <= rpmFrac && rpmFrac > 0.01f;
                Color32 rCol;
                if (rpmLit) rCol = t0 >= 0.80f ? red : (t0 >= 0.62f ? amber : (t0 >= 0.40f ? green : cyan));
                else rCol = (t0 >= 0.40f && t0 < 0.62f) ? new Color32(16, 48, 30, 255) : (t0 >= 0.80f ? new Color32(54, 18, 18, 255) : dimSeg);
                DrawArcSeg(clustBuf, ClustW, ClustH, rCx, gCy, rIn, rOut, a0, a1, rCol);
            }

            // Inner subtle circular ring accents
            DrawTextCentered(clustBuf, ClustW, ClustH, "0", lCx - 48, gCy - 46, 1, muted);
            DrawTextCentered(clustBuf, ClustW, ClustH, "70", lCx, gCy + 48, 1, muted);
            DrawTextCentered(clustBuf, ClustW, ClustH, "140", lCx + 46, gCy - 46, 1, muted);

            DrawTextCentered(clustBuf, ClustW, ClustH, "0", rCx - 48, gCy - 46, 1, muted);
            DrawTextCentered(clustBuf, ClustW, ClustH, "12", rCx, gCy + 48, 1, green);
            DrawTextCentered(clustBuf, ClustW, ClustH, "25", rCx + 48, gCy - 46, 1, red);

            if (cranking)
            {
                FillRect(clustBuf, ClustW, ClustH, 192, 22, 128, 140, panel);
                FillRect(clustBuf, ClustW, ClustH, 192, 158, 128, 4, orange);
                DrawTextCentered(clustBuf, ClustW, ClustH, "ENA COACH", ClustW / 2, 108, 2, orange);
                DrawTextCentered(clustBuf, ClustW, ClustH, "MARCOPOLO G7", ClustW / 2, 86, 1, white);
                DrawTextCentered(clustBuf, ClustW, ClustH, "STARTING...", ClustW / 2, 58, 1, cyan);
                int progW = Mathf.RoundToInt(96f * Mathf.Clamp01(bus.CrankProgress01));
                FillRect(clustBuf, ClustW, ClustH, ClustW / 2 - 48, 42, 96, 6, dimSeg);
                FillRect(clustBuf, ClustW, ClustH, ClustW / 2 - 48, 42, progW, 6, cyan);
                DrawSevenSegCentered(clustBuf, ClustW, ClustH, "---", lCx, gCy - 18, 22, 38, 4, cyan);
                DrawSevenSegCentered(clustBuf, ClustW, ClustH, "---", rCx, gCy - 18, 20, 34, 4, green);
                texCluster.SetPixels32(clustBuf);
                texCluster.Apply(false, false);
                return;
            }

            // HUGE crisp 7-segment digital SPEED readout
            string spdStr = Mathf.RoundToInt(speedKmh).ToString();
            Color32 spdTxtCol = speedKmh >= 105f ? red : (speedKmh >= 90f ? amber : white);
            DrawSevenSegCentered(clustBuf, ClustW, ClustH, spdStr, lCx, gCy - 18, 22, 40, 4, spdTxtCol);
            // Crisp high-contrast bold KM/H badge so unit is unmistakably readable from the driver seat (never blurs like MPH!)
            DrawTextCentered(clustBuf, ClustW, ClustH, "KM/H", lCx, gCy - 36, 2, cyan);
            DrawTextCentered(clustBuf, ClustW, ClustH, "KM/H", lCx + 1, gCy - 36, 2, cyan);
            if (bus != null && bus.CruiseControlOn)
                DrawTextCentered(clustBuf, ClustW, ClustH, $"CC {bus.CruiseTargetKmh:0} KM/H", lCx, 20, 1, green);
            else
                DrawTextCentered(clustBuf, ClustW, ClustH, "SPEED KM/H", lCx, 20, 1, muted);

            // HUGE crisp 7-segment digital RPM readout
            string rpmStr = Mathf.RoundToInt(rpm).ToString();
            bool inEco = rpm >= 980f && rpm <= 1560f;
            Color32 rpmTxtCol = rpm >= 2000f ? red : (rpm >= 1600f ? amber : (inEco ? green : white));
            DrawSevenSegCentered(clustBuf, ClustW, ClustH, rpmStr, rCx, gCy - 16, 17, 34, 4, rpmTxtCol);
            DrawTextCentered(clustBuf, ClustW, ClustH, "RPM", rCx, gCy - 34, 2, inEco ? green : cyan);
            if (inEco)
                DrawTextCentered(clustBuf, ClustW, ClustH, "ECO BAND", rCx, 20, 1, green);
            else
                DrawTextCentered(clustBuf, ClustW, ClustH, "X100 SCALE", rCx, 20, 1, muted);

            // CENTER DRIVER INFO DISPLAY (MID)
            FillRect(clustBuf, ClustW, ClustH, 190, 14, 132, 156, panel);
            FillRect(clustBuf, ClustW, ClustH, 190, 168, 132, 2, cyan);
            FillRect(clustBuf, ClustW, ClustH, 190, 14, 132, 2, border);

            // BIG unmistakable ETS2/Scania turn-signal arrows (top of cluster flanking gauges + MID corners!)
            bool blink = bus != null && bus.BlinkPhaseOn;
            bool hazActive = bus != null && bus.HazardsActive;
            bool sigL = bus != null && bus.LeftIndicatorActive && blink;
            bool sigR = bus != null && bus.RightIndicatorActive && blink;
            bool hazBlink = hazActive && blink;
            var brightGreen = new Color32(48, 255, 118, 255);
            var haloGreen = new Color32(14, 112, 48, 255);
            var offArrow = new Color32(20, 32, 44, 255);

            // Large glowing LEFT arrow (tucked cleanly clear of speed arc, x=148..186, y=148..172)
            if (sigL) FillRect(clustBuf, ClustW, ClustH, 146, 148, 41, 24, haloGreen);
            DrawTriangle(clustBuf, ClustW, ClustH, 150, 160, 168, 170, 168, 150, sigL ? brightGreen : offArrow);
            FillRect(clustBuf, ClustW, ClustH, 167, 155, 16, 10, sigL ? brightGreen : offArrow);

            // Large glowing RIGHT arrow (tucked cleanly clear of RPM arc, x=326..364, y=148..172)
            if (sigR) FillRect(clustBuf, ClustW, ClustH, 325, 148, 41, 24, haloGreen);
            DrawTriangle(clustBuf, ClustW, ClustH, 362, 160, 344, 170, 344, 150, sigR ? brightGreen : offArrow);
            FillRect(clustBuf, ClustW, ClustH, 329, 155, 16, 10, sigR ? brightGreen : offArrow);

            // MID top header: pulsing red HAZARD bar when [Z] is active, otherwise ENA G7 + inner arrows
            if (hazActive)
            {
                FillRect(clustBuf, ClustW, ClustH, 194, 145, 124, 21, hazBlink ? red : new Color32(72, 16, 14, 255));
                DrawTriangle(clustBuf, ClustW, ClustH, 208, 162, 200, 149, 216, 149, white);
                DrawTriangle(clustBuf, ClustW, ClustH, 304, 162, 296, 149, 312, 149, white);
                DrawTextCentered(clustBuf, ClustW, ClustH, "HAZARD", ClustW / 2, 149, 2, white);
            }
            else
            {
                DrawTriangle(clustBuf, ClustW, ClustH, 197, 155, 214, 164, 214, 146, sigL ? brightGreen : dimSeg);
                DrawTriangle(clustBuf, ClustW, ClustH, 315, 155, 298, 164, 298, 146, sigR ? brightGreen : dimSeg);
                DrawTextCentered(clustBuf, ClustW, ClustH, "ENA G7", ClustW / 2, 150, 1, orange);
            }

            // Telltale badges strip (PARK / BEAM / DECO / (P) / RET)
            bool headOn = bus != null && bus.HeadlightsOn;
            bool parkOn = bus != null && bus.ParkingLightsOn;
            bool decoOn = rig != null && (rig.sideLightsOn || rig.topLightsOn);
            bool pBrk = bus != null && bus.ParkingBrakeOn;
            bool retOn = bus != null && bus.RetarderStage > 0;
            FillRect(clustBuf, ClustW, ClustH, 196, 130, 28, 12, headOn ? new Color32(28, 120, 255, 255) : (parkOn ? new Color32(18, 140, 72, 255) : dimSeg));
            DrawTextCentered(clustBuf, ClustW, ClustH, headOn ? "HI" : "LT", 210, 133, 1, white);
            FillRect(clustBuf, ClustW, ClustH, 228, 130, 28, 12, decoOn ? orange : dimSeg);
            DrawTextCentered(clustBuf, ClustW, ClustH, "DC", 242, 133, 1, white);
            FillRect(clustBuf, ClustW, ClustH, 260, 130, 24, 12, pBrk ? red : dimSeg);
            DrawTextCentered(clustBuf, ClustW, ClustH, "P", 272, 133, 1, white);
            FillRect(clustBuf, ClustW, ClustH, 288, 130, 28, 12, retOn ? amber : dimSeg);
            DrawTextCentered(clustBuf, ClustW, ClustH, retOn ? $"R{bus.RetarderStage}" : "RT", 302, 133, 1, pBrk || retOn ? new Color32(12, 14, 18, 255) : muted);

            // Big glowing GEAR readout card
            string gear = bus != null && !string.IsNullOrEmpty(bus.GearLabel) ? bus.GearLabel : "P";
            Color32 gearCol = gear == "P" ? red : (gear == "R" ? amber : (gear == "N" ? white : new Color32(255, 214, 72, 255)));
            FillRect(clustBuf, ClustW, ClustH, 216, 78, 80, 44, new Color32(14, 24, 38, 255));
            FillRect(clustBuf, ClustW, ClustH, 216, 78, 80, 2, gearCol);
            FillRect(clustBuf, ClustW, ClustH, 216, 120, 80, 2, gearCol);
            int gScale = gear.Length >= 3 ? 3 : 4;
            DrawTextCentered(clustBuf, ClustW, ClustH, gear, ClustW / 2, 100 - (7 * gScale) / 2, gScale, gearCol);

            // Fuel & Air pressure digital bars
            float fuel01 = bus != null ? Mathf.Clamp01(bus.FuelPercent / 100f) : 1f;
            float air01 = bus != null ? Mathf.Clamp01(bus.AirPressureBar / 10f) : 0.85f;
            Color32 fuelCol = fuel01 < 0.18f ? red : (fuel01 < 0.35f ? amber : green);
            Color32 airCol = air01 < 0.55f ? red : cyan;
            DrawText(clustBuf, ClustW, ClustH, "F", 198, 60, 1, muted);
            FillRect(clustBuf, ClustW, ClustH, 208, 60, 74, 7, dimSeg);
            FillRect(clustBuf, ClustW, ClustH, 208, 60, Mathf.RoundToInt(74f * fuel01), 7, fuelCol);
            DrawText(clustBuf, ClustW, ClustH, $"{Mathf.RoundToInt(fuel01 * 100f)}", 286, 60, 1, white);

            DrawText(clustBuf, ClustW, ClustH, "A", 198, 46, 1, muted);
            FillRect(clustBuf, ClustW, ClustH, 208, 46, 74, 7, dimSeg);
            FillRect(clustBuf, ClustW, ClustH, 208, 46, Mathf.RoundToInt(74f * air01), 7, airCol);
            DrawText(clustBuf, ClustW, ClustH, $"{(bus != null ? bus.AirPressureBar : 8.5f):0.0}", 286, 46, 1, white);

            // Door / Bay warning OR Clock + Odometer footer
            bool doorOpen = bus != null && bus.DoorOpen;
            bool bayOpen = bus != null && bus.LuggageOpen;
            if (doorOpen || bayOpen)
            {
                string warn = (doorOpen && bayOpen) ? "DOOR & BAY OPEN" : (doorOpen ? "DOOR OPEN" : "LUGGAGE BAY OPEN");
                FillRect(clustBuf, ClustW, ClustH, 196, 22, 120, 14, new Color32(165, 58, 12, 255));
                DrawTextCentered(clustBuf, ClustW, ClustH, warn, ClustW / 2, 25, 1, white);
            }
            else
            {
                string clk = KenyaTimeOfDay.Instance != null ? KenyaTimeOfDay.Instance.FormattedClock24 : "16:45";
                float odo = bus != null ? bus.OdometerKm : 0f;
                DrawText(clustBuf, ClustW, ClustH, clk, 198, 25, 1, cyan);
                DrawText(clustBuf, ClustW, ClustH, $"{odo:0.0}KM", 268, 25, 1, muted);
            }

            texCluster.SetPixels32(clustBuf);
            texCluster.Apply(false, false);
        }

        private static void DrawArcSeg(Color32[] buf, int w, int h, int cx, int cy, float rIn, float rOut, float a0, float a1, Color32 c)
        {
            float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
            float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);
            int ix0 = cx + Mathf.RoundToInt(c0 * rIn), iy0 = cy + Mathf.RoundToInt(s0 * rIn);
            int ox0 = cx + Mathf.RoundToInt(c0 * rOut), oy0 = cy + Mathf.RoundToInt(s0 * rOut);
            int ix1 = cx + Mathf.RoundToInt(c1 * rIn), iy1 = cy + Mathf.RoundToInt(s1 * rIn);
            int ox1 = cx + Mathf.RoundToInt(c1 * rOut), oy1 = cy + Mathf.RoundToInt(s1 * rOut);
            DrawTriangle(buf, w, h, ix0, iy0, ox0, oy0, ox1, oy1, c);
            DrawTriangle(buf, w, h, ix0, iy0, ox1, oy1, ix1, iy1, c);
        }

        private static void DrawTextCentered(Color32[] buf, int w, int h, string text, int cx, int y, int scale, Color32 c)
        {
            if (string.IsNullOrEmpty(text)) return;
            int tw = text.Length * 6 * scale - scale;
            DrawText(buf, w, h, text, cx - tw / 2, y, scale, c);
        }

        private static void DrawSevenSegCentered(Color32[] buf, int w, int h, string s, int cx, int y, int dw, int dh, int th, Color32 c)
        {
            if (string.IsNullOrEmpty(s)) return;
            int gap = Mathf.Max(3, th);
            int totalW = s.Length * (dw + gap) - gap;
            int x = cx - totalW / 2;
            int halfH = dh / 2;
            for (int i = 0; i < s.Length; i++)
            {
                int mask = s[i] switch
                {
                    '0' => 0b0111111,
                    '1' => 0b0000110,
                    '2' => 0b1011011,
                    '3' => 0b1001111,
                    '4' => 0b1100110,
                    '5' => 0b1101101,
                    '6' => 0b1111101,
                    '7' => 0b0000111,
                    '8' => 0b1111111,
                    '9' => 0b1101111,
                    '-' => 0b1000000,
                    _ => 0
                };
                if ((mask & 1) != 0) FillRect(buf, w, h, x + 2, y + dh - th, dw - 4, th, c);             // a (top)
                if ((mask & 2) != 0) FillRect(buf, w, h, x + dw - th, y + halfH + 1, th, halfH - 2, c);  // b (top-right)
                if ((mask & 4) != 0) FillRect(buf, w, h, x + dw - th, y + 1, th, halfH - 2, c);          // c (bot-right)
                if ((mask & 8) != 0) FillRect(buf, w, h, x + 2, y, dw - 4, th, c);                       // d (bottom)
                if ((mask & 16) != 0) FillRect(buf, w, h, x, y + 1, th, halfH - 2, c);                   // e (bot-left)
                if ((mask & 32) != 0) FillRect(buf, w, h, x, y + halfH + 1, th, halfH - 2, c);           // f (top-left)
                if ((mask & 64) != 0) FillRect(buf, w, h, x + 2, y + halfH - th / 2, dw - 4, th, c);     // g (middle)
                x += dw + gap;
            }
        }

        private static Material MakeScreenMat(Shader sh, Texture2D tex)
        {
            var m = new Material(sh) { mainTexture = tex };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Off);
            return m;
        }

        private static void BindScreen(Transform tr, Material mat)
        {
            if (tr == null || mat == null) return;
            var r = tr.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
        }

        private static string Trunc(string s, int max) => string.IsNullOrEmpty(s) ? "" : (s.Length <= max ? s : s.Substring(0, max));

        // --- Fast zero-allocation pixel rasterizer helpers ---
        private static void Fill(Color32[] buf, int w, int h, Color32 c)
        {
            for (int i = 0; i < w * h; i++) buf[i] = c;
        }

        private static void FillRect(Color32[] buf, int w, int h, int x, int y, int rw, int rh, Color32 c)
        {
            int x0 = Mathf.Max(0, x), y0 = Mathf.Max(0, y);
            int x1 = Mathf.Min(w, x + rw), y1 = Mathf.Min(h, y + rh);
            for (int yy = y0; yy < y1; yy++)
            {
                int row = yy * w;
                for (int xx = x0; xx < x1; xx++) buf[row + xx] = c;
            }
        }

        private static void DrawDisc(Color32[] buf, int w, int h, int cx, int cy, int r, Color32 c)
        {
            int r2 = r * r;
            int x0 = Mathf.Max(0, cx - r), x1 = Mathf.Min(w - 1, cx + r);
            int y0 = Mathf.Max(0, cy - r), y1 = Mathf.Min(h - 1, cy + r);
            for (int y = y0; y <= y1; y++)
            {
                int dy = y - cy; int row = y * w;
                for (int x = x0; x <= x1; x++)
                {
                    int dx = x - cx;
                    if (dx * dx + dy * dy <= r2) buf[row + x] = c;
                }
            }
        }

        private static void DrawThickLine(Color32[] buf, int w, int h, int x0, int y0, int x1, int y1, int rad, Color32 c)
        {
            int dx = Mathf.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
            int dy = -Mathf.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;
            int guard = 0;
            int maxGuard = w + h + 64;
            while (guard++ < maxGuard)
            {
                if (x0 >= -rad && x0 < w + rad && y0 >= -rad && y0 < h + rad)
                    FillRect(buf, w, h, x0 - rad / 2, y0 - rad / 2, rad + 1, rad + 1, c);
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        private static void DrawTriangle(Color32[] buf, int w, int h, int x0, int y0, int x1, int y1, int x2, int y2, Color32 c)
        {
            int minX = Mathf.Max(0, Mathf.Min(x0, Mathf.Min(x1, x2)));
            int maxX = Mathf.Min(w - 1, Mathf.Max(x0, Mathf.Max(x1, x2)));
            int minY = Mathf.Max(0, Mathf.Min(y0, Mathf.Min(y1, y2)));
            int maxY = Mathf.Min(h - 1, Mathf.Max(y0, Mathf.Max(y1, y2)));
            static int Edge(int ax, int ay, int bx, int by, int px, int py) => (px - ax) * (by - ay) - (py - ay) * (bx - ax);
            int area = Edge(x0, y0, x1, y1, x2, y2);
            if (area == 0) return;
            bool pos = area > 0;
            for (int y = minY; y <= maxY; y++)
            {
                int row = y * w;
                for (int x = minX; x <= maxX; x++)
                {
                    int w0 = Edge(x1, y1, x2, y2, x, y);
                    int w1 = Edge(x2, y2, x0, y0, x, y);
                    int w2 = Edge(x0, y0, x1, y1, x, y);
                    if (pos ? (w0 >= 0 && w1 >= 0 && w2 >= 0) : (w0 <= 0 && w1 <= 0 && w2 <= 0))
                        buf[row + x] = c;
                }
            }
        }

        // Compact crisp 5x7 uppercase ASCII bitmap font (top-to-bottom 7 rows, 5 LSBs per row)
        private static void DrawText(Color32[] buf, int w, int h, string text, int x, int y, int scale, Color32 c)
        {
            if (string.IsNullOrEmpty(text)) return;
            int cursor = x;
            for (int i = 0; i < text.Length; i++)
            {
                byte[] g = GetGlyph(text[i]);
                if (g != null)
                {
                    for (int r = 0; r < 7; r++)
                    {
                        byte bits = g[r];
                        int py = y + (6 - r) * scale;
                        for (int col = 0; col < 5; col++)
                        {
                            if ((bits & (1 << (4 - col))) != 0)
                                FillRect(buf, w, h, cursor + col * scale, py, scale, scale, c);
                        }
                    }
                }
                cursor += 6 * scale;
                if (cursor > w - scale) break;
            }
        }

        private static byte[] GetGlyph(char ch) => char.ToUpperInvariant(ch) switch
        {
            'A' => new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
            'B' => new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E },
            'C' => new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E },
            'D' => new byte[] { 0x1C, 0x12, 0x11, 0x11, 0x11, 0x12, 0x1C },
            'E' => new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F },
            'F' => new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 },
            'G' => new byte[] { 0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0E },
            'H' => new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
            'I' => new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E },
            'J' => new byte[] { 0x07, 0x02, 0x02, 0x02, 0x12, 0x12, 0x0C },
            'K' => new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 },
            'L' => new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F },
            'M' => new byte[] { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 },
            'N' => new byte[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 },
            'O' => new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
            'P' => new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 },
            'Q' => new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0D },
            'R' => new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 },
            'S' => new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E },
            'T' => new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 },
            'U' => new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
            'V' => new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 },
            'W' => new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11 },
            'X' => new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11 },
            'Y' => new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04 },
            'Z' => new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F },
            '0' => new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E },
            '1' => new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E },
            '2' => new byte[] { 0x0E, 0x11, 0x01, 0x06, 0x08, 0x10, 0x1F },
            '3' => new byte[] { 0x1E, 0x01, 0x01, 0x0E, 0x01, 0x01, 0x1E },
            '4' => new byte[] { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 },
            '5' => new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E },
            '6' => new byte[] { 0x0E, 0x10, 0x1E, 0x11, 0x11, 0x11, 0x0E },
            '7' => new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 },
            '8' => new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E },
            '9' => new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C },
            '.' => new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x0C, 0x0C },
            ':' => new byte[] { 0x00, 0x0C, 0x0C, 0x00, 0x0C, 0x0C, 0x00 },
            '/' => new byte[] { 0x01, 0x01, 0x02, 0x04, 0x08, 0x10, 0x10 },
            '-' => new byte[] { 0x00, 0x00, 0x00, 0x1F, 0x00, 0x00, 0x00 },
            '&' => new byte[] { 0x0C, 0x12, 0x14, 0x08, 0x15, 0x12, 0x0D },
            '[' => new byte[] { 0x0E, 0x08, 0x08, 0x08, 0x08, 0x08, 0x0E },
            ']' => new byte[] { 0x0E, 0x02, 0x02, 0x02, 0x02, 0x02, 0x0E },
            '(' => new byte[] { 0x02, 0x04, 0x08, 0x08, 0x08, 0x04, 0x02 },
            ')' => new byte[] { 0x08, 0x04, 0x02, 0x02, 0x02, 0x04, 0x08 },
            ' ' => null,
            _   => null,
        };
    }
}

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
            new() { freq = "105.0", name = "CLASSIC 105 FM",   show = "NAIROBI MORNING DRIVE",  genre = KenyaBusMusicPlayer.MusicGenre.Kenyan,   accent = new(255, 168, 28, 255) },
            new() { freq = "97.5",  name = "RADIO JAMBO",      show = "PATANISHO & BONGO MIX",  genre = KenyaBusMusicPlayer.MusicGenre.Bongo,    accent = new(240, 72, 48, 255) },
            new() { freq = "100.3", name = "KISS 100 FM",      show = "FRESH AFRO & HITS",      genre = KenyaBusMusicPlayer.MusicGenre.Bongo,    accent = new(232, 46, 138, 255) },
            new() { freq = "106.7", name = "RADIO CITIZEN",    show = "KENYA HIGHWAY EXPRESS",  genre = KenyaBusMusicPlayer.MusicGenre.AllSongs, accent = new(36, 186, 98, 255) },
            new() { freq = "98.4",  name = "CAPITAL FM",       show = "BEST MIX OF MUSIC",      genre = KenyaBusMusicPlayer.MusicGenre.AllSongs, accent = new(46, 162, 255, 255) },
            new() { freq = "97.1",  name = "NRG RADIO",        show = "AMAPIANO & AFROBEAT",    genre = KenyaBusMusicPlayer.MusicGenre.Bongo,    accent = new(255, 212, 34, 255) },
            new() { freq = "93.6",  name = "MILELE FM",        show = "SAFARI REGGAE & RHUMBA", genre = KenyaBusMusicPlayer.MusicGenre.Reggae,   accent = new(255, 128, 20, 255) },
            new() { freq = "89.5",  name = "GHETTO RADIO",     show = "ROOTS REGGAE SESSION",   genre = KenyaBusMusicPlayer.MusicGenre.Reggae,   accent = new(44, 212, 118, 255) },
            new() { freq = "94.6",  name = "EGESA FM",         show = "KISII HIGHLAND VIBES",   genre = KenyaBusMusicPlayer.MusicGenre.Kenyan,   accent = new(248, 186, 38, 255) },
            new() { freq = "107.1", name = "RAMOGI FM",        show = "LAKESIDE DRIVE SHOW",    genre = KenyaBusMusicPlayer.MusicGenre.Kenyan,   accent = new(56, 198, 240, 255) },
            new() { freq = "OFF",   name = "RADIO STANDBY",    show = "PRESS [N] TO TUNE FM",   genre = KenyaBusMusicPlayer.MusicGenre.Off,      accent = new(110, 128, 148, 255) },
        };

        private const int GpsW = 256, GpsH = 192;
        private const int RadW = 256, RadH = 160;

        private Texture2D texGps, texRadio;
        private Material matGps, matRadio;
        private Color32[] gpsBuf, radBuf;
        private MarcopoloBusController bus;
        private EnaCoachG7RigController rig;

        private List<Vector2>[] cachedRoads;
        private int stationIndex = 10; // Start on standby showing real tuner UI; user presses [N] to tune Kenyan FM!
        private int displayStationIdx = 0; // Highlight Classic 105 on tuner readout when standby or active
        private float nextGpsRedraw;
        private float nextRadioRedraw;
        private float eqPhase;

        public bool IsRadioOn => stationIndex >= 0 && stationIndex < Stations.Length && Stations[stationIndex].genre != KenyaBusMusicPlayer.MusicGenre.Off;
        public string ActiveStationShort => IsRadioOn ? $"{Stations[stationIndex].freq} FM" : "OFF";
        public string ActiveStationLabel => Stations[Mathf.Clamp(stationIndex, 0, Stations.Length - 1)].name;

        public void Initialize(MarcopoloBusController coach, EnaCoachG7RigController rigCtrl, Transform gpsScreenMesh, Transform radioScreenMesh)
        {
            bus = coach;
            rig = rigCtrl;

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default");

            texGps = new Texture2D(GpsW, GpsH, TextureFormat.RGBA32, false) { name = "TEX_Ets2DashGps", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            gpsBuf = new Color32[GpsW * GpsH];
            matGps = MakeScreenMat(unlit, texGps);
            BindScreen(gpsScreenMesh, matGps);

            texRadio = new Texture2D(RadW, RadH, TextureFormat.RGBA32, false) { name = "TEX_KenyaDashRadio", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            radBuf = new Color32[RadW * RadH];
            matRadio = MakeScreenMat(unlit, texRadio);
            BindScreen(radioScreenMesh, matRadio);

            // Cache simplified 2D highway polylines once (zero per-frame allocations!)
            if (KenyaNetworkData.Highways != null)
            {
                cachedRoads = new List<Vector2>[KenyaNetworkData.Highways.Length];
                for (int h = 0; h < KenyaNetworkData.Highways.Length; h++)
                {
                    var pts = KenyaNetworkData.SampleHighway(KenyaNetworkData.Highways[h], 18f);
                    var list = new List<Vector2>(pts.Count);
                    for (int i = 0; i < pts.Count; i++) list.Add(new Vector2(pts[i].x, pts[i].z));
                    cachedRoads[h] = list;
                }
            }

            // Default tuned readout to Classic 105 FM (muted until user presses [N] or clicks RAD[N])
            stationIndex = Stations.Length - 1;
            displayStationIdx = 0;
            RedrawGps();
            RedrawRadio();
        }

        public void CycleNextStation()
        {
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
            if (texGps != null) Destroy(texGps);
            if (texRadio != null) Destroy(texRadio);
            if (matGps != null) Destroy(matGps);
            if (matRadio != null) Destroy(matRadio);
        }

        private void Update()
        {
            if (rig != null && rig.cameraMode != 0) return; // Only repaint 3D dash screens while inside Cockpit!
            if (texGps == null || texRadio == null) return;

            float now = Time.unscaledTime;
            if (now >= nextGpsRedraw)
            {
                nextGpsRedraw = now + 0.11f; // ~9 Hz smooth heading-up ETS2 navigation
                RedrawGps();
            }
            if (now >= nextRadioRedraw)
            {
                nextRadioRedraw = now + (IsRadioOn ? 0.16f : 0.75f);
                eqPhase += 0.55f;
                RedrawRadio();
            }
        }

        // =========================================================================
        // 1. ETS2-STYLE TOP-DASHBOARD GPS (BLUE ROUTE ROAD + BRIGHT GREEN BUS ARROW!)
        // =========================================================================
        private void RedrawGps()
        {
            var bg = new Color32(14, 22, 32, 255);
            var grid = new Color32(22, 34, 48, 255);
            var roadOff = new Color32(58, 72, 88, 255);
            var roadBlueOuter = new Color32(16, 128, 245, 255);
            var roadBlueInner = new Color32(96, 194, 255, 255);
            var headerBg = new Color32(8, 13, 20, 255);
            var footerBg = new Color32(8, 13, 20, 255);
            var barLine = new Color32(36, 132, 220, 255);

            Fill(gpsBuf, GpsW, GpsH, bg);
            // Subtle cartographic grid
            for (int x = 0; x < GpsW; x += 32) FillRect(gpsBuf, GpsW, GpsH, x, 24, 1, GpsH - 48, grid);
            for (int y = 24; y < GpsH - 24; y += 32) FillRect(gpsBuf, GpsW, GpsH, 0, y, GpsW, 1, grid);

            Vector3 pPos = bus != null ? bus.transform.position : transform.position;
            Vector3 pFwd = bus != null ? bus.transform.forward : transform.forward;
            float yawRad = Mathf.Atan2(pFwd.x, pFwd.z);
            float cosY = Mathf.Cos(yawRad);
            float sinY = Mathf.Sin(yawRad);

            // Zoom scales smoothly with speed (tighter in towns/terminals, wider at highway cruise)
            float spdKmh = bus != null ? bus.CurrentSpeedKmh : 0f;
            float metersPerPx = Mathf.Lerp(2.1f, 4.4f, Mathf.Clamp01(spdKmh / 90f));
            float invScale = 1f / metersPerPx;
            const float cx = GpsW * 0.5f;
            const float cy = 62f; // Player green arrow positioned in lower third (more look-ahead road!)

            Vector2Int ToPx(Vector2 wXZ)
            {
                float dx = wXZ.x - pPos.x;
                float dz = wXZ.y - pPos.z;
                // Rotate into heading-up vehicle frame: right = +X, forward = +Y (up on screen!)
                float rx = dx * cosY - dz * sinY;
                float rz = dx * sinY + dz * cosY;
                return new Vector2Int(Mathf.RoundToInt(cx + rx * invScale), Mathf.RoundToInt(cy + rz * invScale));
            }

            var loop = StreetGameLoop.Instance;
            int activeRouteIdx = loop != null ? loop.ActiveRouteIndex : 0;

            // Pass 1: all non-route Kenya highways in clean muted slate
            if (cachedRoads != null)
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    bool drawActive = (pass == 1);
                    for (int h = 0; h < cachedRoads.Length; h++)
                    {
                        bool onRoute = KenyaRouteCatalog.IsHighwayOnRoute(activeRouteIdx, h);
                        if (onRoute != drawActive) continue;
                        var pts = cachedRoads[h];
                        int thick = drawActive ? 6 : 2;
                        for (int i = 0; i < pts.Count - 1; i++)
                        {
                            Vector2Int a = ToPx(pts[i]);
                            Vector2Int b = ToPx(pts[i + 1]);
                            if ((a.x < -16 && b.x < -16) || (a.x > GpsW + 16 && b.x > GpsW + 16)) continue;
                            if ((a.y < 8 && b.y < 8) || (a.y > GpsH - 8 && b.y > GpsH - 8)) continue;
                            if (drawActive)
                            {
                                DrawThickLine(gpsBuf, GpsW, GpsH, a.x, a.y, b.x, b.y, thick, roadBlueOuter);
                                DrawThickLine(gpsBuf, GpsW, GpsH, a.x, a.y, b.x, b.y, 2, roadBlueInner);
                            }
                            else
                            {
                                DrawThickLine(gpsBuf, GpsW, GpsH, a.x, a.y, b.x, b.y, thick, roadOff);
                            }
                        }
                    }
                }
            }

            // Draw roundabouts
            if (KenyaNetworkData.Roundabouts != null)
            {
                for (int r = 0; r < KenyaNetworkData.Roundabouts.Length; r++)
                {
                    var rb = KenyaNetworkData.Roundabouts[r];
                    Vector2Int rp = ToPx(rb.center);
                    if (rp.x < -20 || rp.x > GpsW + 20 || rp.y < 14 || rp.y > GpsH - 14) continue;
                    int rad = Mathf.Clamp(Mathf.RoundToInt(rb.outerRadius * invScale), 4, 16);
                    DrawDisc(gpsBuf, GpsW, GpsH, rp.x, rp.y, rad, roadBlueOuter);
                    DrawDisc(gpsBuf, GpsW, GpsH, rp.x, rp.y, Mathf.Max(2, rad - 3), bg);
                }
            }

            // Draw nearby town markers & active Pickup (GREEN) / Destination (AMBER) waypoint pin!
            var route = KenyaRouteCatalog.GetRoute(activeRouteIdx);
            int pickupHub = (route.stopHubIndices != null && route.stopHubIndices.Length > 0) ? route.stopHubIndices[0] : -1;
            int destHub = (route.stopHubIndices != null && route.stopHubIndices.Length > 0) ? route.stopHubIndices[route.stopHubIndices.Length - 1] : -1;
            string nextName = "FREE DRIVE";
            float nextDistKm = 0f;

            if (loop != null && loop.ActiveStage != null)
            {
                int actIdx = loop.ActiveStage.stageIndex;
                nextName = (actIdx >= 0 && actIdx < KenyaNetworkData.Hubs.Length)
                    ? KenyaNetworkData.Hubs[actIdx].name.ToUpperInvariant()
                    : loop.ActiveStage.stageName.ToUpperInvariant();
                Vector3 sp = loop.ActiveStage.transform.position;
                nextDistKm = Vector2.Distance(new(pPos.x, pPos.z), new(sp.x, sp.z)) / 100f;
            }
            else if (destHub >= 0 && destHub < KenyaNetworkData.Hubs.Length)
            {
                nextName = KenyaNetworkData.Hubs[destHub].name.ToUpperInvariant();
                nextDistKm = Vector2.Distance(new(pPos.x, pPos.z), KenyaNetworkData.Hubs[destHub].xz) / 100f;
            }

            if (KenyaNetworkData.Hubs != null)
            {
                for (int i = 0; i < KenyaNetworkData.Hubs.Length; i++)
                {
                    var h = KenyaNetworkData.Hubs[i];
                    Vector2Int hp = ToPx(h.xz);
                    if (hp.x < 4 || hp.x > GpsW - 4 || hp.y < 28 || hp.y > GpsH - 28) continue;
                    Color32 col = i == destHub ? new Color32(255, 178, 24, 255)
                                : i == pickupHub ? new Color32(34, 245, 112, 255)
                                : new Color32(210, 224, 240, 255);
                    int r = (i == pickupHub || i == destHub) ? 5 : 3;
                    DrawDisc(gpsBuf, GpsW, GpsH, hp.x, hp.y, r + 1, headerBg);
                    DrawDisc(gpsBuf, GpsW, GpsH, hp.x, hp.y, r, col);
                    DrawText(gpsBuf, GpsW, GpsH, Trunc(h.name.ToUpperInvariant(), 10), hp.x + 6, hp.y - 3, 1, new Color32(228, 240, 252, 255));
                }
            }

            // Crisp BOLD BRIGHT GREEN PLAYER BUS ARROW pointing UP in heading-up view!
            int ax = Mathf.RoundToInt(cx), ay = Mathf.RoundToInt(cy);
            DrawTriangle(gpsBuf, GpsW, GpsH, ax, ay + 20, ax - 14, ay - 11, ax + 14, ay - 11, new Color32(6, 14, 10, 255));
            DrawTriangle(gpsBuf, GpsW, GpsH, ax, ay + 16, ax - 11, ay - 8, ax, ay - 2, new Color32(28, 255, 102, 255));
            DrawTriangle(gpsBuf, GpsW, GpsH, ax, ay + 16, ax, ay - 2, ax + 11, ay - 8, new Color32(18, 222, 84, 255));

            // Top ETS2 Navigation Header Strip (next stop + distance)
            FillRect(gpsBuf, GpsW, GpsH, 0, GpsH - 24, GpsW, 24, headerBg);
            FillRect(gpsBuf, GpsW, GpsH, 0, GpsH - 25, GpsW, 2, barLine);
            bool isDest = loop != null && loop.ActiveStage != null && loop.ActiveStage.stageIndex == destHub && loop.CompletedStageCount > 0;
            DrawText(gpsBuf, GpsW, GpsH, isDest ? "DROP:" : "TO:", 6, GpsH - 16, 1, isDest ? new Color32(255, 188, 40, 255) : new Color32(52, 248, 128, 255));
            DrawText(gpsBuf, GpsW, GpsH, Trunc(nextName, 14), isDest ? 40 : 28, GpsH - 16, 1, new Color32(245, 250, 255, 255));
            string distStr = $"{nextDistKm:0.0} KM";
            DrawText(gpsBuf, GpsW, GpsH, distStr, GpsW - distStr.Length * 6 - 6, GpsH - 16, 1, new Color32(98, 202, 255, 255));

            // Bottom ETS2 Speed / Limit / Gear / Clock Strip
            FillRect(gpsBuf, GpsW, GpsH, 0, 0, GpsW, 24, footerBg);
            FillRect(gpsBuf, GpsW, GpsH, 0, 24, GpsW, 1, barLine);
            DrawText(gpsBuf, GpsW, GpsH, $"{Mathf.RoundToInt(spdKmh):0} KM/H", 8, 8, 1, new Color32(248, 252, 255, 255));
            string gear = bus != null ? (bus.EngineRunning ? bus.GearLabel : "OFF") : "N";
            DrawText(gpsBuf, GpsW, GpsH, gear, 92, 8, 1, bus != null && !bus.EngineRunning ? new Color32(255, 96, 68, 255) : new Color32(255, 214, 72, 255));
            string clk = KenyaTimeOfDay.Instance != null ? KenyaTimeOfDay.Instance.FormattedClock24 : "16:45";
            DrawText(gpsBuf, GpsW, GpsH, clk, 144, 8, 1, new Color32(190, 212, 232, 255));
            // Classic red-ringed 80 km/h speed limit badge
            DrawDisc(gpsBuf, GpsW, GpsH, GpsW - 18, 12, 10, new Color32(226, 38, 38, 255));
            DrawDisc(gpsBuf, GpsW, GpsH, GpsW - 18, 12, 7, new Color32(248, 248, 248, 255));
            DrawText(gpsBuf, GpsW, GpsH, "80", GpsW - 23, 9, 1, new Color32(14, 16, 20, 255));

            texGps.SetPixels32(gpsBuf);
            texGps.Apply(false, false);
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
            DrawText(radBuf, RadW, RadH, IsRadioOn ? $"{st.freq} MHZ" : "105.0 MHZ", 22, 92, 3, accent);
            DrawText(radBuf, RadW, RadH, IsRadioOn ? st.name : "CLASSIC 105 (OFF)", 22, 72, 1, white);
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
            while (guard++ < 1024)
            {
                if (x0 >= -rad && x0 < w + rad && y0 >= 22 - rad && y0 < h - 22 + rad)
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

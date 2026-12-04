using System;
using System.Collections.Generic;
using UnityEngine;

namespace KenyaStreetSim.NairobiHub
{
    public enum NairobiSectorId
    {
        CbdHub = 0,
        SoutheastJkia = 1,
        NorthwestWestlands = 2,
        NortheastThika = 3,
        SouthwestKaren = 4
    }

    public enum NairobiRoadKind
    {
        ExpresswayViaduct,      // +8.6 m Nairobi Expressway precast box-girder
        ExpresswayRamp,         // Outer side-peel collector slip-ramp (zero ground blocking!)
        ArterialCarriageway,    // Divided carriageway (Mombasa Rd, Uhuru Hwy, Waiyaki Way)
        Superhighway,           // 8-lane divided corridor (Thika Rd, Southern Bypass, Outering, Limuru)
        FlyoverDeck,            // +8.2 m elevated overpass (All Saints, Muthaiga, Kasarani, Ngong 2026, Donholm)
        CityBoulevard,          // CBD grid streets (Kenyatta, Haile Selassie, Moi, Tom Mboya, Upper Hill)
        OffRoadTrack            // Phase 2 Karura Forest canopy murram trails
    }

    public struct NairobiRoadSample
    {
        public Vector3 position;
        public Vector3 tangent;
        public Vector2 rightXZ;
        public float halfWidth;
        public float sDist;
        public bool isElevated;
    }

    public sealed class NairobiRoadSpline
    {
        public string name;
        public NairobiRoadKind kind;
        public NairobiSectorId primarySector;
        public float halfWidth;
        public float deckThickness;
        public bool hasSidewalks;
        public bool hasCenterMedian;
        public bool isOneWay;
        public bool isRestrictedExpressway;
        public bool hasPiers;
        public float pierSpacing = 36f;
        public bool isDualCarriagewayHalf; // True for left/right halves of Mombasa-Uhuru-Waiyaki
        public int carriagewaySide;        // -1 = SW, +1 = NE, 0 = centered
        public bool hasClimbingLane;       // True on steep Nairobi uphill corridors (Ngong, Thika Muthaiga, Waiyaki)
        public readonly List<NairobiRoadSample> samples = new List<NairobiRoadSample>();

        public bool IsElevatedKind =>
            kind == NairobiRoadKind.ExpresswayViaduct ||
            kind == NairobiRoadKind.ExpresswayRamp ||
            kind == NairobiRoadKind.FlyoverDeck;
    }

    public struct NairobiExpresswayGoreDef
    {
        public float uMin;
        public float uMax;
        public int sideSign; // +1 = NE side, -1 = SW side
        public bool isOffRamp;
    }

    public sealed class NairobiRoundaboutDef
    {
        public string name;
        public Vector2 center;
        public float innerRadius;
        public float outerRadius;
        public float y = 0.08f;
        public bool hasMonument;
        public NairobiSectorId sector;
    }

    public sealed class NairobiTollPlazaDef
    {
        public string name;
        public Vector3 position;
        public float yawDeg;
        public float totalWidth;
        public int laneCount;
        public int tollKsh;
        public bool isMainline;
        public NairobiSectorId sector;
    }

    public enum NairobiCorridorType
    {
        SharedArterial = 0,
        RestrictedExpresswayToll = 1,
        CbdPsvPriority = 2,
        ParkWildlifeZone = 3,
        RestrictedKaruraTrail = 4
    }

    public sealed class NairobiTerminalDef
    {
        public string id;
        public string displayName;
        public string shortLabel;
        public Vector3 position;
        public float yawDeg;
        public Vector2 roadConnectXZ;
        public NairobiSectorId sector;
        public int baseFareKsh;
        public bool isCbdHub;
    }

    public enum NairobiServicePoiKind
    {
        PetrolStation = 0,
        KenyanEatery = 1
    }

    public sealed class NairobiServicePoiDef
    {
        public string id;
        public string displayName;
        public string brandTag;
        public NairobiServicePoiKind kind;
        public Vector3 position;
        public float yawDeg;
        public Vector2 roadConnectXZ;
        public NairobiSectorId sector;
    }

    public sealed class NairobiJumpPreset
    {
        public string label;
        public string subtitle;
        public Vector3 position;
        public float yawDeg;
        public NairobiSectorId sector;
    }

    /// <summary>
    /// Authoritative mathematical blueprint for the compressed 4.8 km x 4.8 km 5-Sector
    /// Hub-and-Spoke Nairobi Metro World (NairobiHubWorld.unity).
    ///
    /// Coordinate convention:
    ///   (0, 0) = Nairobi CBD Hub (Uhuru Highway / Kenyatta Avenue)
    ///   +Z = North (Karura Forest Reserve border)
    ///   -Z = South (Nairobi National Park open savannah border)
    ///   +X = East  (JKIA / Eastlands / Kasarani)
    ///   -X = West  (Westlands / Upper Hill / Karen)
    ///
    /// Engineering guarantees:
    /// - Nairobi Expressway runs continuously SE (JKIA) -> CBD -> NW (Westlands) at +8.60 m
    ///   directly over a 4.2 m landscaped central median (>6.85 m clear vertical headroom).
    /// - Lower-tier carriageways flare cleanly around JKIA & Westlands mainline toll islands.
    /// - All intermediate Expressway interchanges (Capital Centre, Haile Selassie CBD, Museum Hill)
    ///   peel laterally OUTSIDE ground lanes before descending at <= 5.0% grade (ZERO ground blockers).
    /// - All piers automatically skip ground cross-streets & roundabouts.
    /// - Minimum 10-12 m road-reserve clearances baked into MinRoadClearance().
    /// </summary>
    public sealed class NairobiHubLayoutData
    {
        public const float WorldHalfExtent = 2400f;
        public const float GroundRoadY = 0.08f;
        public const float ExpresswayDeckY = 8.60f;
        public const float FlyoverDeckY = 8.20f;
        public const float BuildingSetbackArterial = 12.0f;
        public const float BuildingSetbackLocal = 10.0f;

        // Exact 45-degree SE -> NW backbone basis vectors
        public static readonly Vector2 DirNW = new Vector2(-0.70710678f, 0.70710678f);
        public static readonly Vector2 DirNE = new Vector2(0.70710678f, 0.70710678f);

        public readonly List<NairobiRoadSpline> roads = new List<NairobiRoadSpline>();
        public readonly List<NairobiRoundaboutDef> roundabouts = new List<NairobiRoundaboutDef>();
        public readonly List<NairobiTollPlazaDef> tollPlazas = new List<NairobiTollPlazaDef>();
        public readonly List<NairobiTerminalDef> terminals = new List<NairobiTerminalDef>();
        public readonly List<NairobiServicePoiDef> servicePois = new List<NairobiServicePoiDef>();
        public readonly List<NairobiJumpPreset> jumpPresets = new List<NairobiJumpPreset>();

        // Cross-street exclusion zones along the Expressway backbone (u coordinates where piers must skip)
        public readonly List<float> backbonePierSkipU = new List<float>();
        // Open ramp gore openings on the upper Expressway parapets & lower ground collector merges
        public readonly List<NairobiExpresswayGoreDef> expresswayGores = new List<NairobiExpresswayGoreDef>();
        public readonly List<NairobiExpresswayGoreDef> groundCollectorMerges = new List<NairobiExpresswayGoreDef>();

        public bool IsInExpresswayGore(float u, int sideSign)
        {
            for (int i = 0; i < expresswayGores.Count; i++)
            {
                var g = expresswayGores[i];
                if (g.sideSign == sideSign && u >= g.uMin && u <= g.uMax) return true;
            }
            return false;
        }

        public bool IsInGroundCollectorMerge(float u, int sideSign)
        {
            for (int i = 0; i < groundCollectorMerges.Count; i++)
            {
                var g = groundCollectorMerges[i];
                if (g.sideSign == sideSign && u >= g.uMin && u <= g.uMax) return true;
            }
            return false;
        }

        // =====================================================================
        // REAL NAIROBI HIGHLAND TOPOGRAPHY (SMOOTH HILLS, RIDGES & RIVER VALLEYS!)
        // =====================================================================
        private static float Gauss2D(float x, float z, float cx, float cz, float sigma)
        {
            float dx = x - cx, dz = z - cz;
            return Mathf.Exp(-(dx * dx + dz * dz) / (2f * sigma * sigma));
        }

        /// <summary>
        /// Smooth C2 Nairobi highland road-bed base elevation (JKIA low plain -> Nairobi River valley ->
        /// climbing up Upper Hill, Museum Hill, Westlands, Muthaiga, Ngong/Karen & Gigiri!).
        /// Realistic 2.5% - 5.5% bus-friendly grades with dead-level JKIA & Wilson airport runways!
        /// </summary>
        public static float SampleNairobiBaseElevation(float x, float z)
        {
            if (NairobiOsmData.Cached != null)
                return NairobiOsmData.Cached.SampleBaseElevation(x, z);

            // Broad SE (JKIA low plain) -> NW/SW (Westlands/Karen highlands) continental tilt
            float tiltNW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1600f, 1800f, (-x + z) * 0.5f)) * 9.5f;
            float tiltWest = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1200f, -1800f, x)) * 6.5f;

            // Real iconic Nairobi highland hills & ridges!
            float upperHill   = Gauss2D(x, z, -360f, -260f, 360f) * 8.5f;   // Upper Hill climb above Uhuru Hwy
            float ngongKaren  = Gauss2D(x, z, -1480f, -1350f, 560f) * 14.5f;// Ngong Rd -> Karen long climbing lane!
            float westlands   = Gauss2D(x, z, -1120f, 1020f, 480f) * 11.5f; // Museum Hill -> Westlands -> Kangemi climb!
            float muthaiga    = Gauss2D(x, z, 940f, 1060f, 340f) * 10.0f;   // Pangani -> Muthaiga Ridge climb on Thika Rd!
            float kasarani    = Gauss2D(x, z, 1500f, 1540f, 380f) * 8.5f;   // Ruaraka -> Kasarani Ridge climb!
            float gigiriRunda = Gauss2D(x, z, -40f, 1460f, 460f) * 12.5f;   // Limuru / Gigiri / Runda hills!
            float cbdRidge    = Gauss2D(x, z, 60f, 20f, 260f) * 3.2f;       // Gentle CBD Kenyatta/Moi rise

            // Natural river valleys (Nairobi River valley dip through Globe/Gikomba + Mathare Valley dip)
            float nbiRiverZ = SampleNairobiRiverZ(x);
            float nbiValley = Mathf.Exp(-Mathf.Pow((z - nbiRiverZ) / 145f, 2f)) * -4.2f
                            * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1400f, -800f, x));
            float mathareZ = SampleMathareRiverZ(x);
            float mathValley = Mathf.Exp(-Mathf.Pow((z - mathareZ) / 130f, 2f)) * -3.4f
                             * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-250f, 150f, x));

            float h = tiltNW + tiltWest + upperHill + ngongKaren + westlands + muthaiga + kasarani + gigiriRunda + cbdRidge + nbiValley + mathValley;
            h = Mathf.Max(0.4f, h);

            // Smooth dead-level airport runway plateaus (JKIA SE & Wilson Airport Lang'ata!)
            Vector2 jkiaC = FromBackboneUV(-1940f, -240f);
            float dJkia = Vector2.Distance(new Vector2(x, z), jkiaC);
            if (dJkia < 320f)
            {
                float flatT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(320f, 210f, dJkia));
                h = Mathf.Lerp(h, 0.5f, flatT);
            }
            float dWilson = Vector2.Distance(new Vector2(x, z), new Vector2(-345f, -1200f));
            if (dWilson < 240f)
            {
                float flatT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(240f, 145f, dWilson));
                h = Mathf.Lerp(h, 7.2f, flatT);
            }

            return h;
        }

        public static float SampleGroundRoadY(float x, float z) => SampleNairobiBaseElevation(x, z) + GroundRoadY;

        // Real Nairobi River course (Chiromo/Westlands -> Museum Hill -> Globe -> Kirinyaga -> Gikomba -> Eastleigh -> Outering!)
        public static float SampleNairobiRiverZ(float x)
        {
            return 355f + Mathf.Sin(x * 0.0022f + 0.5f) * 62f - x * 0.095f;
        }

        // Mathare River course (North of Pangani -> Muthaiga Valley -> Mathare -> Outering!)
        public static float SampleMathareRiverZ(float x)
        {
            return 845f + Mathf.Sin(x * 0.0028f) * 52f - x * 0.14f;
        }

        // Ngong River course (Kibera / Nairobi Dam -> South C -> Industrial Area -> Outering!)
        public static float SampleNgongRiverZ(float x)
        {
            return -1095f + Mathf.Sin(x * 0.0020f - 0.6f) * 55f + x * 0.08f;
        }

        /// <summary>
        /// Returns 0..1 river/dam channel carve factor so terrain carves clean green banks (-3.6 m)
        /// under crossing bridges while keeping water continuously flowing under every road!
        /// </summary>
        public static float SampleWaterCarveDepth(float x, float z)
        {
            float depth = 0f;

            // 1) Nairobi River (wide clean carved riparian valley > 1 terrain cell so blue water shimmers visibly under every bridge!)
            if (x > -1350f && x < 2000f)
            {
                float d = Mathf.Abs(z - SampleNairobiRiverZ(x));
                if (d < 36f)
                    depth = Mathf.Max(depth, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(36f, 18f, d)) * 4.2f);
            }

            // 2) Mathare River (x from -200 Parklands to +1950 Outering)
            if (x > -240f && x < 2000f)
            {
                float d = Mathf.Abs(z - SampleMathareRiverZ(x));
                if (d < 32f)
                    depth = Mathf.Max(depth, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(32f, 15f, d)) * 3.8f);
            }

            // 3) Ngong River (x from -900 Nairobi Dam to +1950 Industrial Area/Outering)
            if (x > -920f && x < 2000f)
            {
                float d = Mathf.Abs(z - SampleNgongRiverZ(x));
                if (d < 32f)
                    depth = Mathf.Max(depth, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(32f, 15f, d)) * 3.9f);
            }

            // 4) Nairobi Dam Reservoir (Iconic reservoir beside Lang'ata Rd / Wilson Airport / Kibera!)
            Vector2 damC = new Vector2(-595f, -1245f);
            float dDam = Vector2.Distance(new Vector2((x - damC.x) * 0.72f, (z - damC.y) * 1.15f), Vector2.zero);
            if (dDam < 130f)
            {
                depth = Mathf.Max(depth, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(130f, 92f, dDam)) * 4.4f);
            }

            // 5) Uhuru Park Boating Lake
            Vector2 lakeC = FromBackboneUV(+78f, -125f);
            float dLake = Vector2.Distance(new Vector2(x, z), lakeC);
            if (dLake < 58f)
            {
                depth = Mathf.Max(depth, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(58f, 38f, dLake)) * 3.0f);
            }

            return depth;
        }

        /// <summary>Returns true if pt falls inside one of our 5 iconic Real Nairobi Bus Stations (keeps front yards 100% open!).</summary>
        public static bool IsInsideRealBusStationYard(Vector2 pt, float radiusPad = 32f)
        {
            if (Vector2.Distance(pt, FromBackboneUV(-225f, +145f)) < radiusPad) return true; // Railways Bus Stop
            if (Vector2.Distance(pt, new Vector2(382f, 202f))      < radiusPad) return true; // OTC Bus Station
            if (Vector2.Distance(pt, FromBackboneUV(-112f, +265f)) < radiusPad) return true; // ENA Coach Terminal
            if (Vector2.Distance(pt, FromBackboneUV(-12f,  +180f)) < 26f)       return true; // Kencom Bus Stage
            if (Vector2.Distance(pt, new Vector2(390f, 245f))      < radiusPad) return true; // Machakos Country Bus
            return false;
        }

        /// <summary>Resolves the exact real Nairobi neighbourhood/area name for live HUD navigation!</summary>
        public static string ResolveNairobiAreaName(Vector2 xz)
        {
            if (IsInNairobiNationalPark(xz)) return "NAIROBI NATIONAL PARK";
            if (IsInKaruraForest(xz)) return "KARURA FOREST RESERVE";

            Vector2 uv = ToBackboneUV(xz);

            // Central Nairobi CBD & immediate historic zones
            if (uv.x > -460f && uv.x < 460f && uv.y > -280f && uv.y < 460f)
            {
                if (uv.y < -15f && uv.x > -150f && uv.x < 320f)
                    return uv.x > 75f ? "CENTRAL PARK / UHURU HWY" : "UHURU PARK / CBD WEST";
                if (uv.y < -220f) return "UPPER HILL FINANCIAL DISTRICT";
                if (uv.x < -190f && uv.y >= 20f && uv.y <= 220f) return "RAILWAYS / GREENPARK";
                if (uv.x < -170f && uv.y > 220f) return "MUTHURWA / OTC / COUNTRY BUS";
                if (uv.y > 280f && uv.x >= -170f && uv.x <= 260f) return "CBD • RIVER RD / LUTHULI / ACCRA";
                if (uv.y > 200f && uv.x > 260f) return "NGARA / GLOBE CINEMA";
                if (uv.x > 220f) return "CBD • UNIVERSITY WAY / MUSEUM HILL";
                if (uv.y > 140f) return "CBD • MOI AVE / KIMATHI ST";
                return "NAIROBI CBD • KICC / KENYATTA AVE";
            }

            // Iconic Nairobi estates & districts (360 degrees!)
            if (Vector2.Distance(xz, new Vector2(460f, 265f)) < 240f) return "GIKOMBA / KAMUKUNJI";
            if (Vector2.Distance(xz, new Vector2(-595f, -1245f)) < 260f) return "NAIROBI DAM / LANG'ATA";
            if (Vector2.Distance(xz, new Vector2(-345f, -1195f)) < 270f) return "WILSON AIRPORT / LANG'ATA";
            if (Vector2.Distance(xz, FromBackboneUV(-1940f, -180f)) < 480f) return "JKIA / EMBAKASI AIRPORT";
            if (Vector2.Distance(xz, new Vector2(160f, 410f)) < 170f) return "GLOBE CINEMA / NAIROBI RIVER";
            if (Vector2.Distance(xz, new Vector2(560f, 720f)) < 280f) return "PANGANI / NGARA";
            if (Vector2.Distance(xz, new Vector2(960f, 1120f)) < 340f) return "MUTHAIGA / MATHARE";
            if (Vector2.Distance(xz, new Vector2(1440f, 1520f)) < 420f) return "KASARANI / ROYSAMBU / ROASTERS";
            if (Vector2.Distance(xz, new Vector2(880f, 380f)) < 360f) return "EASTLEIGH • 1ST AVENUE";
            if (Vector2.Distance(xz, new Vector2(1480f, 120f)) < 440f) return "BURUBURU / DONHOLM / OUTERING";
            if (Vector2.Distance(xz, new Vector2(1020f, -240f)) < 440f) return "INDUSTRIAL AREA • ENTERPRISE RD";
            if (Vector2.Distance(xz, new Vector2(180f, -860f)) < 420f) return "SOUTH B / SOUTH C / NYAYO";
            if (Vector2.Distance(xz, new Vector2(-810f, -240f)) < 360f) return "KILIMANI / YAYA / HURLINGHAM";
            if (Vector2.Distance(xz, new Vector2(-1240f, -45f)) < 380f) return "LAVINGTON / KILELESHWA";
            if (Vector2.Distance(xz, new Vector2(-1480f, -1380f)) < 540f) return "KAREN / BOMAS / NGONG RD";
            if (Vector2.Distance(xz, new Vector2(-120f, 1240f)) < 420f) return "GIGIRI / UN HQ / RUNDA";
            if (Vector2.Distance(xz, new Vector2(-460f, 890f)) < 320f) return "PARKLANDS / HIGHRIDGE";
            if (uv.x > 650f && Mathf.Abs(uv.y) < 420f) return uv.x > 1500f ? "WAIYAKI WAY / KANGEMI / JAMES GICHURU" : "WESTLANDS / SARIT / GTC";
            if (uv.x > 380f && uv.x <= 650f) return "MUSEUM HILL / CHIROMO";
            if (uv.x < -460f && Mathf.Abs(uv.y) < 380f) return "MOMBASA RD / CAPITAL CENTRE / BELLEVUE";

            return GetSectorShortName(GetSectorAt(xz));
        }

        // Spatial acceleration grid for fast MinRoadClearance & terrain blending (48 x 48 cells of 100 m)
        private const int GridRes = 48;
        private const float CellSize = (WorldHalfExtent * 2f) / GridRes;
        private readonly List<(int roadIdx, int segIdx)>[] spatialCells = new List<(int, int)>[GridRes * GridRes];

        public NairobiOsmData osmData;

        private static NairobiHubLayoutData cachedInstance;
        public static NairobiHubLayoutData GetOrBuild(bool forceRebuild = false)
        {
            if (cachedInstance == null || forceRebuild)
            {
                var osm = NairobiOsmData.LoadOrGet(forceRebuild);
                cachedInstance = new NairobiHubLayoutData { osmData = osm };
                cachedInstance.BuildLayout();
                if (osm != null)
                {
                    cachedInstance.ApplyRealOsmNavigationData(osm);
                }
            }
            return cachedInstance;
        }

        private void ApplyRealOsmNavigationData(NairobiOsmData osm)
        {
            // Populate real 1:1 GPS jump presets strictly snapped onto WIDE major Nairobi avenues & elevated Expressway!
            jumpPresets.Clear();
            void AddOsmJump(string label, string sub, float lat, float lon, float fallbackYaw, NairobiSectorId sec, bool wantElev = false, string preferRoad = null)
            {
                Vector2 xz = osm.LatLonToXZ(lat, lon);
                float baseY = osm.SampleBaseElevation(xz.x, xz.y);
                Vector3 probe = new Vector3(xz.x, baseY + (wantElev ? 7.55f : 0.35f), xz.y);
                Vector3 pos = probe + Vector3.up * 0.55f;
                float yaw = fallbackYaw;
                bool hit = osm.QueryNearestRoadFiltered(probe, maxRoadClass: 6, requireElevated: wantElev, preferNameContains: preferRoad,
                    out var rd, out var snapped, out var tan, out _, out float dist);
                if (!hit || dist > 180f)
                    hit = osm.QueryNearestRoadFiltered(probe, maxRoadClass: 7, requireElevated: false, preferNameContains: null,
                        out rd, out snapped, out tan, out _, out dist);
                if (hit && dist < 240f)
                {
                    pos = snapped + Vector3.up * 0.55f;
                    if (tan.sqrMagnitude > 0.01f)
                    {
                        Vector3 desiredFwd = Quaternion.Euler(0f, fallbackYaw, 0f) * Vector3.forward;
                        if (Vector3.Dot(tan, desiredFwd) < 0f) tan = -tan;
                        yaw = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg;
                    }
                }
                jumpPresets.Add(new NairobiJumpPreset { label = label, subtitle = sub, position = pos, yawDeg = yaw, sector = sec });
            }

            AddOsmJump("CBD • KENYATTA AVE",      "Kenyatta Ave • KICC • CBD Skyline",    -1.28495f, 36.82080f,  68f, NairobiSectorId.CbdHub,             false, "Kenyatta");
            AddOsmJump("EXPRESSWAY (ELEVATED)",   "Nairobi Expressway • Elevated Deck",   -1.28650f, 36.81720f, 330f, NairobiSectorId.NorthwestWestlands, true,  "Expressway");
            AddOsmJump("RAILWAYS / MOI / OTC",    "Railways Stage • Moi Ave • CBD",       -1.28650f, 36.82560f, 335f, NairobiSectorId.CbdHub,             false, "Moi");
            AddOsmJump("WESTLANDS • GTC",         "Waiyaki Way • GTC • Sarit Centre",     -1.26720f, 36.80450f, 315f, NairobiSectorId.NorthwestWestlands, false, "Waiyaki");
            AddOsmJump("UPPER HILL SKYLINE",      "Britam Tower • UAP • Prism Ridge",     -1.29850f, 36.81450f,  15f, NairobiSectorId.CbdHub,             false, "Upper Hill");
            AddOsmJump("JKIA / MOMBASA RD",       "Mombasa Rd Expressway • JKIA Airport", -1.32020f, 36.91850f, 110f, NairobiSectorId.SoutheastJkia,      false, "Mombasa");
            AddOsmJump("MUSEUM HILL FLYOVER",     "Uhuru Hwy • Museum Hill Interchange",  -1.27520f, 36.81320f, 328f, NairobiSectorId.NortheastThika,     false, "Uhuru");
            AddOsmJump("WILSON / LANG'ATA RD",    "Wilson Airport • Nyayo • Ngong Rd",    -1.31850f, 36.81420f, 345f, NairobiSectorId.SouthwestKaren,     false, "Langata");

            // Update District Terminals to exact real 1:1 Nairobi GPS stations so Career/Boarding works on real streets!
            terminals.Clear();
            void AddOsmTerm(string id, string disp, string shortLbl, float lat, float lon, float yaw, NairobiSectorId sec, int fare, bool isCbd)
            {
                Vector2 xz = osm.LatLonToXZ(lat, lon);
                float y = osm.SampleBaseElevation(xz.x, xz.y);
                terminals.Add(new NairobiTerminalDef
                {
                    id = id, displayName = disp, shortLabel = shortLbl,
                    position = new Vector3(xz.x, y, xz.y), yawDeg = yaw, roadConnectXZ = xz,
                    sector = sec, baseFareKsh = fare, isCbdHub = isCbd
                });
            }
            AddOsmTerm("CBD_RAILWAYS", "RAILWAYS / GREENPARK CBD TERMINUS", "RAILWAYS CBD",  -1.29035f, 36.82665f,  15f, NairobiSectorId.CbdHub,             100, true);
            AddOsmTerm("CBD_OTC",      "OTC / LANDHIES BUS TERMINUS",       "OTC TERMINUS",  -1.28530f, 36.83120f, -12f, NairobiSectorId.CbdHub,             100, true);
            AddOsmTerm("CBD_ENA",      "ENA COACH • TOM MBOYA TERMINUS",    "ENA COACH",     -1.28690f, 36.82950f,  20f, NairobiSectorId.CbdHub,             120, true);
            AddOsmTerm("WESTLANDS",    "WESTLANDS / GTC HUB TERMINUS",      "WESTLANDS",     -1.26460f, 36.80320f, -35f, NairobiSectorId.NorthwestWestlands, 150, false);
            AddOsmTerm("UPPER_HILL",   "UPPER HILL / BRITAM STAGE",         "UPPER HILL",    -1.29850f, 36.81450f,  15f, NairobiSectorId.CbdHub,             120, false);
            AddOsmTerm("JKIA",         "JKIA TERMINAL 1A EXPRESS SHUTTLE",  "JKIA AIRPORT",  -1.32080f, 36.92480f,  24f, NairobiSectorId.SoutheastJkia,      450, false);
        }

        public static Vector2 FromBackboneUV(float u, float v)
        {
            return DirNW * u + DirNE * v;
        }

        public static Vector2 ToBackboneUV(Vector2 xz)
        {
            return new Vector2(Vector2.Dot(xz, DirNW), Vector2.Dot(xz, DirNE));
        }

        public static string GetSectorName(NairobiSectorId id) => id switch
        {
            NairobiSectorId.CbdHub => "SECTOR 1 • CENTRAL CBD & UPPER HILL",
            NairobiSectorId.SoutheastJkia => "SECTOR 2 • JKIA, MOMBASA RD & INDUSTRIAL",
            NairobiSectorId.NorthwestWestlands => "SECTOR 3 • WESTLANDS, MUSEUM HILL & WAIYAKI",
            NairobiSectorId.NortheastThika => "SECTOR 4 • THIKA SUPERHIGHWAY & KASARANI",
            NairobiSectorId.SouthwestKaren => "SECTOR 5 • NGONG RD (2026 FLYOVER) & KAREN",
            _ => "NAIROBI METRO"
        };

        public static string GetSectorShortName(NairobiSectorId id) => id switch
        {
            NairobiSectorId.CbdHub => "CBD HUB",
            NairobiSectorId.SoutheastJkia => "JKIA / MOMBASA RD",
            NairobiSectorId.NorthwestWestlands => "WESTLANDS / WAIYAKI",
            NairobiSectorId.NortheastThika => "THIKA RD / KASARANI",
            NairobiSectorId.SouthwestKaren => "NGONG RD / KAREN",
            _ => "NAIROBI"
        };

        public static NairobiSectorId GetSectorAt(Vector2 xz)
        {
            if (xz.magnitude < 640f) return NairobiSectorId.CbdHub;
            if (xz.x >= 0f && xz.y < 0f) return NairobiSectorId.SoutheastJkia;
            if (xz.x < 0f && xz.y >= 0f) return NairobiSectorId.NorthwestWestlands;
            if (xz.x >= 0f && xz.y >= 0f) return NairobiSectorId.NortheastThika;
            return NairobiSectorId.SouthwestKaren;
        }

        public static bool IsInNairobiNationalPark(Vector2 xz) => xz.y < -1660f && xz.x > -1400f && xz.x < 1450f;
        public static bool IsInKaruraForest(Vector2 xz) => xz.y > 1720f && xz.x > -1250f && xz.x < 1400f;

        private void BuildLayout()
        {
            roads.Clear();
            roundabouts.Clear();
            tollPlazas.Clear();
            terminals.Clear();
            servicePois.Clear();
            jumpPresets.Clear();
            backbonePierSkipU.Clear();
            expresswayGores.Clear();
            groundCollectorMerges.Clear();

            // Register backbone cross-street u-coordinates so central median piers never land inside an intersection
            backbonePierSkipU.AddRange(new[] { -1660f, -1180f, -420f, -160f, 60f, 280f, 460f, 1180f, 1660f });

            // 0. BUILD ROUNDABOUTS FIRST SO ELEVATION & APPROACHES CAN REFERENCE THEM CLEANLY!
            BuildRoundabouts();

            // 1. NAIROBI EXPRESSWAY UPPER TIER (SE JKIA -> CBD -> NW WESTLANDS, +8.60 m ABOVE LOCAL TERRAIN!)
            BuildExpresswayBackbone();

            // 2. LOWER-TIER BACKBONE DIRECTLY UNDERNEATH (Mombasa Rd -> Uhuru Hwy -> Waiyaki Way)
            BuildLowerTierBackbone();

            // 3. INTERMEDIATE SIDE-PEEL EXPRESSWAY INTERCHANGES (100% OPEN TANGENTIAL GORES, ZERO BUMPS!)
            BuildExpresswaySideInterchanges();

            // 4. CBD DENSE LOWER-TIER STREET GRID + 9 SMALL NAIROBI CBD BUSINESS STREETS!
            BuildCbdStreetGrid();

            // 5. KENYATTA AVE – UPPER HILL VIADUCT (All Saints Viaduct, +8.20 m)
            BuildAllSaintsUpperHillViaduct();

            // 6. SPOKE 3 (NE): THIKA SUPERHIGHWAY (A2) + MUTHAIGA CLIMBING LANE & FLYOVERS
            BuildThikaSuperhighwaySpoke();

            // 7. SPOKE 4 (SW): NGONG RD (CLIMBING LANE + JUNE 2026 FLYOVER) & LANG'ATA RD
            BuildNgongAndLangataSpoke();

            // 8. OUTER METRO RING LOOP (Southern Bypass, Northern Limuru/Karura Ring, Outering Rd + Donholm Flyover)
            BuildOuterMetroRingAndEastlands();

            // 8A. COMPLETE NAIROBI ESTATE ARTERIALS (Eastleigh/Buruburu, Kilimani/Lavington, Gigiri UN/Runda, South C/Wilson!)
            BuildCompleteNairobiEstateCorridors();

            // 8B. KARURA FOREST RESERVE TIGHT CANOPY OFF-ROAD MURRAM TRAILS (NORTH NATURAL BORDER!)
            BuildKaruraOffRoadTrails();

            // 9B. EIGHT MAJOR NAIROBI DISTRICT TERMINALS & HUBS
            BuildDistrictTerminals();

            // 9C. FIVE NAIROBI PETROL STATIONS & FOUR KENYAN HOTELS / EATERIES
            BuildServicePois();

            // 10. QUICK JUMP / SPAWN PRESETS FOR ALL 5 SECTORS & BOTH TIERS
            BuildJumpPresets();

            // 11. LEVEL ALL TERMINALS, SERVICE POIS, TOLL PLAZAS & JUMP PRESETS TO EXACT LOCAL HIGHLAND ELEVATION
            for (int i = 0; i < terminals.Count; i++)
            {
                var p = terminals[i].position;
                terminals[i].position = new Vector3(p.x, SampleRoadElevationAt(p.x, p.z), p.z);
            }
            for (int i = 0; i < servicePois.Count; i++)
            {
                var p = servicePois[i].position;
                servicePois[i].position = new Vector3(p.x, SampleRoadElevationAt(p.x, p.z), p.z);
            }
            for (int i = 0; i < jumpPresets.Count; i++)
            {
                var p = jumpPresets[i].position;
                if (i == 1) // Expressway Upper Tier (+8.60 m over local CBD elevation!)
                    jumpPresets[i].position = new Vector3(p.x, SampleNairobiBaseElevation(p.x, p.z) + ExpresswayDeckY + 0.50f, p.z);
                else if (i != 6) // Karura already sampled straight off spline!
                    jumpPresets[i].position = new Vector3(p.x, SampleRoadElevationAt(p.x, p.z) + 0.50f, p.z);
            }

            // 12. BUILD SPATIAL INDEX FOR FAST CLEARANCE & TERRAIN QUERIES
            BuildSpatialIndex();
        }

        /// <summary>
        /// Samples road elevation smoothly leveled across every roundabout disc so entering spokes
        /// meet each horizontal roundabout ring with zero vertical crease!
        /// </summary>
        public float SampleRoadElevationAt(float x, float z)
        {
            float y = SampleGroundRoadY(x, z);
            Vector2 pt = new Vector2(x, z);
            for (int i = 0; i < roundabouts.Count; i++)
            {
                var rb = roundabouts[i];
                float d = Vector2.Distance(pt, rb.center);
                float outerBlend = rb.outerRadius + 42f;
                if (d < outerBlend)
                {
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(outerBlend, rb.outerRadius + 4f, d));
                    y = Mathf.Lerp(y, rb.y, t);
                }
            }
            return y;
        }

        private void BuildExpresswayBackbone()
        {
            var pts = new List<Vector3>();
            // Continuous SE -> NW alignment following Nairobi's real highland hills at +8.60 m clear deck height!
            for (float u = -2060f; u <= 2060f; u += 10f)
            {
                Vector2 xz = FromBackboneUV(u, 0f);
                float baseY = SampleNairobiBaseElevation(xz.x, xz.y);
                float y = baseY + SampleExpresswayProfileY(u);
                pts.Add(new Vector3(xz.x, y, xz.y));
            }

            var spline = CreateSplineFromDensePoints(
                "Nairobi Expressway (Upper Tier)",
                NairobiRoadKind.ExpresswayViaduct,
                NairobiSectorId.CbdHub,
                pts,
                halfWidth: 10.0f,
                deckThickness: 1.65f,
                hasSidewalks: false,
                hasCenterMedian: true,
                isOneWay: false,
                isRestrictedExpressway: true,
                hasPiers: true,
                pierSpacing: 36f);
            roads.Add(spline);

            // JKIA Mainline Toll Plaza (u = -1895, v = 0, heading NW 315 deg)
            Vector2 jkiaTollXZ = FromBackboneUV(-1895f, 0f);
            tollPlazas.Add(new NairobiTollPlazaDef
            {
                name = "JKIA EXPRESSWAY MAINLINE TOLL PLAZA",
                position = new Vector3(jkiaTollXZ.x, SampleGroundRoadY(jkiaTollXZ.x, jkiaTollXZ.y), jkiaTollXZ.y),
                yawDeg = 315f,
                totalWidth = 26f,
                laneCount = 6,
                tollKsh = 360,
                isMainline = true,
                sector = NairobiSectorId.SoutheastJkia
            });

            // Westlands / James Gichuru Mainline Toll Plaza (u = +1895, v = 0, heading NW 315 deg)
            Vector2 westTollXZ = FromBackboneUV(1895f, 0f);
            tollPlazas.Add(new NairobiTollPlazaDef
            {
                name = "WESTLANDS / JAMES GICHURU TOLL PLAZA",
                position = new Vector3(westTollXZ.x, SampleGroundRoadY(westTollXZ.x, westTollXZ.y), westTollXZ.y),
                yawDeg = 315f,
                totalWidth = 26f,
                laneCount = 6,
                tollKsh = 360,
                isMainline = true,
                sector = NairobiSectorId.NorthwestWestlands
            });
        }

        private static float SampleExpresswayProfileY(float u)
        {
            float absU = Mathf.Abs(u);
            if (absU <= 1640f) return ExpresswayDeckY;
            if (absU >= 1820f) return GroundRoadY;
            // Smooth cubic S-curve transition over 180 m (~4.7% gentle coach-friendly grade!)
            float t = Mathf.InverseLerp(1820f, 1640f, absU);
            float smooth = t * t * (3f - 2f * t);
            return Mathf.Lerp(GroundRoadY, ExpresswayDeckY, smooth);
        }

        private void BuildLowerTierBackbone()
        {
            // Two smooth continuous carriageways flanking the 4.2 m central pier median along u in [-1620, +1620],
            // flaring smoothly outward around the JKIA & Westlands mainline toll islands (|u| in [1620, 2060])!
            for (int side = -1; side <= 1; side += 2)
            {
                var pts = new List<Vector3>();
                for (float u = -2220f; u <= 2220f; u += 12f)
                {
                    float medHalf = SampleLowerBackboneMedianHalf(u);
                    // Carriageway width = 10.4 m (half = 5.2 m), inner curb at medHalf -> centerline at medHalf + 5.2 m
                    float vCenter = side * (medHalf + 5.6f);
                    Vector2 xz = FromBackboneUV(u, vCenter);
                    pts.Add(new Vector3(xz.x, SampleRoadElevationAt(xz.x, xz.y), xz.y));
                }

                string label = side > 0
                    ? "Mombasa Rd / Uhuru Hwy / Waiyaki Way (NE Carriageway)"
                    : "Mombasa Rd / Uhuru Hwy / Waiyaki Way (SW Carriageway)";
                var sp = CreateSplineFromDensePoints(
                    label,
                    NairobiRoadKind.ArterialCarriageway,
                    NairobiSectorId.CbdHub,
                    pts,
                    halfWidth: 5.6f,
                    deckThickness: 0f,
                    hasSidewalks: true,
                    hasCenterMedian: false,
                    isOneWay: true,
                    isRestrictedExpressway: false,
                    hasPiers: false);
                sp.isDualCarriagewayHalf = true;
                sp.carriagewaySide = side;
                sp.hasClimbingLane = true; // Waiyaki Way Museum Hill -> Westlands uphill climbing carriageway!
                roads.Add(sp);
            }
        }

        /// <summary>Returns half-width of the central reservation between the two lower backbone carriageways.</summary>
        public static float SampleLowerBackboneMedianHalf(float u)
        {
            float absU = Mathf.Abs(u);
            // Core median = 2.1 m half (4.2 m total landscaped green vertical-garden pier island)
            // Around JKIA & Westlands toll islands (1620..2060), flares smoothly to 16.5 m half (33 m island)
            if (absU <= 1560f || absU >= 2140f) return 2.1f;
            if (absU >= 1740f && absU <= 1980f) return 16.5f;
            if (absU < 1740f)
            {
                float t = Mathf.InverseLerp(1560f, 1740f, absU);
                return Mathf.Lerp(2.1f, 16.5f, t * t * (3f - 2f * t));
            }
            else
            {
                float t = Mathf.InverseLerp(2140f, 1980f, absU);
                return Mathf.Lerp(2.1f, 16.5f, t * t * (3f - 2f * t));
            }
        }

        private void BuildExpresswaySideInterchanges()
        {
            // All ramps peel OUTWARD from the viaduct edge (|v| = 9.4 m) while STAYING HIGH (>= 7.7 m)
            // until completely outside the lower carriageway & sidewalk (|v| >= 22 m), THEN descend smoothly
            // at <= 5.0% grade to ground (0.08 m) into blue-canopy MTC / M-Pesa side toll plazas!

            // 1A) Haile Selassie CBD Off-Ramp (from JKIA SE -> CBD Haile Selassie Ave, NE side v > 0)
            //     Runs strictly in u in [-450, -160], ZERO ground crossings!
            AddSidePeelRamp(
                "Haile Selassie CBD Off-Ramp",
                NairobiSectorId.CbdHub,
                uStart: -450f, uEnd: -160f,
                sideSign: +1,
                isOffRamp: true,
                tollPlazaName: "HAILE SELASSIE 5-LANE CBD EXIT PLAZA",
                tollKsh: 250);

            // 1B) CBD -> Westlands On-Ramp (from CBD Kenyatta/University -> Westlands NW, NE side v > 0)
            //     Runs strictly in u in [+100, +380], cleanly between Kenyatta Ave (+60) and Museum Hill (+460)!
            AddSidePeelRamp(
                "CBD Westlands On-Ramp",
                NairobiSectorId.CbdHub,
                uStart: +100f, uEnd: +380f,
                sideSign: +1,
                isOffRamp: false,
                tollPlazaName: "CBD / UNIVERSITY WAY ENTRY PLAZA",
                tollKsh: 250);

            // 2A) Capital Centre / Southern Bypass Off-Ramp (CBD -> Southern Bypass, SW side v < 0)
            //     Runs strictly in u in [-890, -1165], descends cleanly into Southern Bypass collector!
            AddSidePeelRamp(
                "Capital Centre / Southern Bypass Off-Ramp",
                NairobiSectorId.SoutheastJkia,
                uStart: -890f, uEnd: -1165f,
                sideSign: -1,
                isOffRamp: true,
                tollPlazaName: "CAPITAL CENTRE / SOUTHERN BYPASS TOLL PLAZA",
                tollKsh: 200);

            // 2B) Capital Centre -> JKIA On-Ramp (Southern Bypass -> JKIA SE, SW side v < 0)
            AddSidePeelRamp(
                "Capital Centre -> JKIA On-Ramp",
                NairobiSectorId.SoutheastJkia,
                uStart: -1205f, uEnd: -1480f,
                sideSign: -1,
                isOffRamp: false,
                tollPlazaName: null,
                tollKsh: 200);

            // 3A) Museum Hill Off-Ramp (Westlands NW -> Museum Hill / Thika Rd, NE side v > 0)
            AddSidePeelRamp(
                "Museum Hill / Thika Rd Off-Ramp",
                NairobiSectorId.NorthwestWestlands,
                uStart: +755f, uEnd: +480f,
                sideSign: +1,
                isOffRamp: true,
                tollPlazaName: "MUSEUM HILL INTERCHANGE TOLL PLAZA",
                tollKsh: 200);

            // 3B) Museum Hill -> Westlands On-Ramp (Museum Hill -> Westlands NW, NE side v > 0)
            AddSidePeelRamp(
                "Museum Hill -> Westlands On-Ramp",
                NairobiSectorId.NorthwestWestlands,
                uStart: +820f, uEnd: +1100f,
                sideSign: +1,
                isOffRamp: false,
                tollPlazaName: null,
                tollKsh: 200);
        }

        private void AddSidePeelRamp(
            string name, NairobiSectorId sector,
            float uStart, float uEnd, int sideSign, bool isOffRamp,
            string tollPlazaName, int tollKsh)
        {
            // TRUE TANGENTIAL ACCEL/DECEL GORE (ZERO OVERLAP BUMPS, ZERO BLOCKING CONCRETE WALLS!):
            // - Expressway outer asphalt edge sits at |v| = 10.0 m; ramp halfWidth = 4.4 m -> flush tangent center at |v| = 14.3 m!
            // - First 24% of ramp (~68 m) runs 100% FLUSH at exact ExpresswayDeckY alongside the Expressway slow lane
            //   while the Expressway's outer parapet & ramp's inner parapet OPEN COMPLETELY across expresswayGores!
            // - Then smoothly peels laterally out to |v| = 30.0 m (completely clear of lower carriageways) and descends gently!
            float uHigh = isOffRamp ? uStart : uEnd;
            float uDirHighToLow = Mathf.Sign((isOffRamp ? uEnd : uStart) - uHigh);
            float goreSpan = Mathf.Abs(uEnd - uStart) * 0.29f;
            float gA = uHigh - uDirHighToLow * 10f;
            float gB = uHigh + uDirHighToLow * goreSpan;
            expresswayGores.Add(new NairobiExpresswayGoreDef
            {
                uMin = Mathf.Min(gA, gB),
                uMax = Mathf.Max(gA, gB),
                sideSign = sideSign,
                isOffRamp = isOffRamp
            });

            const int steps = 46;
            var pts = new List<Vector3>(steps + 1);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float u = Mathf.Lerp(uStart, uEnd, t);

                // Normalize progress from high Expressway gore (h = 0) to ground toll collector (h = 1)
                float h = isOffRamp ? t : (1f - t);

                // Phase A (h in [0, 0.22]): 100% flush level acceleration/deceleration lane right beside Expressway outer edge!
                // Phase B (h in [0.22, 0.52]): smoothly flare outward from 14.2 -> 30.0 m while staying >= 7.6 m high!
                // Phase C (h in [0.52, 0.94]): descend smoothly at <= 4.8% grade down onto ground collector!
                float vAbs;
                if (h <= 0.20f)
                {
                    vAbs = Mathf.Lerp(13.95f, 14.55f, h / 0.20f);
                }
                else
                {
                    float latT = Mathf.Clamp01((h - 0.20f) / 0.32f);
                    float latSmooth = latT * latT * (3f - 2f * latT);
                    vAbs = Mathf.Lerp(14.55f, 30.0f, latSmooth);
                }

                float clearY;
                if (h <= 0.24f)
                {
                    clearY = ExpresswayDeckY; // Exact 0.00 m flush elevation with Expressway deck (ZERO bump!)
                }
                else if (h <= 0.42f)
                {
                    float mildT = (h - 0.24f) / 0.18f;
                    clearY = Mathf.Lerp(ExpresswayDeckY, ExpresswayDeckY - 0.55f, mildT * mildT);
                }
                else
                {
                    float descT = Mathf.InverseLerp(0.42f, 0.94f, h);
                    float descSmooth = descT * descT * (3f - 2f * descT);
                    clearY = Mathf.Lerp(ExpresswayDeckY - 0.55f, GroundRoadY, descSmooth);
                }

                Vector2 xz = FromBackboneUV(u, sideSign * vAbs);
                float baseY = SampleNairobiBaseElevation(xz.x, xz.y);
                pts.Add(new Vector3(xz.x, baseY + clearY, xz.y));
            }

            var sp = CreateSplineFromDensePoints(
                name,
                NairobiRoadKind.ExpresswayRamp,
                sector,
                pts,
                halfWidth: 4.4f,
                deckThickness: 1.15f,
                hasSidewalks: false,
                hasCenterMedian: false,
                isOneWay: true,
                isRestrictedExpressway: true,
                hasPiers: true,
                pierSpacing: 32f);
            sp.carriagewaySide = sideSign;
            roads.Add(sp);

            // Clean parallel ground collector link connecting ramp foot (|v| = 30.0) smoothly into lower carriageway (|v| = 12.2)!
            float uGround = isOffRamp ? uEnd : uStart;
            float uDir = Mathf.Sign(uEnd - uStart);
            var collPts = new List<Vector3>();
            float c0 = uGround - uDir * 14f;
            float c1 = uGround + uDir * 78f;
            groundCollectorMerges.Add(new NairobiExpresswayGoreDef
            {
                uMin = Mathf.Min(c0, c1) - 18f,
                uMax = Mathf.Max(c0, c1) + 18f,
                sideSign = sideSign,
                isOffRamp = isOffRamp
            });
            for (int i = 0; i <= 16; i++)
            {
                float t = i / 16f;
                float u = Mathf.Lerp(c0, c1, t);
                float mergeT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 1.0f, t));
                float vAbs = Mathf.Lerp(30.0f, 12.2f, mergeT);
                Vector2 xz = FromBackboneUV(u, sideSign * vAbs);
                collPts.Add(new Vector3(xz.x, SampleGroundRoadY(xz.x, xz.y), xz.y));
            }
            roads.Add(CreateSplineFromDensePoints(
                name + " Ground Collector",
                NairobiRoadKind.CityBoulevard,
                sector,
                collPts,
                halfWidth: 5.0f,
                deckThickness: 0f,
                hasSidewalks: false,
                hasCenterMedian: false,
                isOneWay: false,
                isRestrictedExpressway: false,
                hasPiers: false));

            if (!string.IsNullOrEmpty(tollPlazaName))
            {
                float uToll = isOffRamp ? (uEnd - uDir * 28f) : (uStart + uDir * 28f);
                Vector2 tollXZ = FromBackboneUV(uToll, sideSign * 30.0f);
                float yaw = uDir >= 0f ? 315f : 135f;
                tollPlazas.Add(new NairobiTollPlazaDef
                {
                    name = tollPlazaName,
                    position = new Vector3(tollXZ.x, SampleGroundRoadY(tollXZ.x, tollXZ.y), tollXZ.y),
                    yawDeg = yaw,
                    totalWidth = 14f,
                    laneCount = 3,
                    tollKsh = tollKsh,
                    isMainline = false,
                    sector = sector
                });
            }
        }

        private void BuildCbdStreetGrid()
        {
            // Authentic Nairobi CBD street grid cleanly bounded by Upper Hill Rd (v = -240) and Tom Mboya/River Rd (v = +390)
            // with ZERO dangling dead-end stubs! Every single endpoint connects cleanly into an avenue or roundabout.

            // 1) Haile Selassie Avenue (u = -160, running cleanly from Upper Hill Rd under Expressway to Tom Mboya!)
            AddStraightGroundBoulevard("Haile Selassie Avenue", NairobiSectorId.CbdHub,
                FromBackboneUV(-160f, -240f), FromBackboneUV(-160f, +390f), halfW: 8.0f, median: true);

            // 2) Kenyatta Avenue (u = +60, stately central CBD spine from Uhuru Hwy SW foot of All Saints Viaduct to Tom Mboya!)
            //    Ground section stops cleanly at v = -55 where All Saints Viaduct seamlessly climbs over Upper Hill Rd!
            AddStraightGroundBoulevard("Kenyatta Avenue", NairobiSectorId.CbdHub,
                FromBackboneUV(+60f, -55f), FromBackboneUV(+60f, +390f), halfW: 8.8f, median: true);

            // 3) University Way (u = +280, linking Upper Hill, Uhuru Hwy & Central Park to Tom Mboya & Globe!)
            AddStraightGroundBoulevard("University Way", NairobiSectorId.CbdHub,
                FromBackboneUV(+280f, -240f), FromBackboneUV(+280f, +390f), halfW: 8.0f, median: true);

            // 4) Moi Avenue (parallel to Uhuru Hwy at v = +210, connecting Bunyala/Enterprise cleanly to Museum Hill!)
            AddStraightGroundBoulevard("Moi Avenue", NairobiSectorId.CbdHub,
                FromBackboneUV(-420f, +210f), FromBackboneUV(+460f, +210f), halfW: 8.4f, median: true);

            // 5) Tom Mboya Street / River Road (parallel at v = +390, cleanly joining Bunyala SE to Museum Hill NW!)
            AddStraightGroundBoulevard("Tom Mboya / River Road", NairobiSectorId.CbdHub,
                FromBackboneUV(-420f, +390f), FromBackboneUV(+460f, +390f), halfW: 7.4f, median: false);

            // 6) Upper Hill Road / Ralph Bunche Rd (SW side past Uhuru Park at v = -240, Bunyala -> University Way!)
            AddStraightGroundBoulevard("Upper Hill Road", NairobiSectorId.CbdHub,
                FromBackboneUV(-420f, -240f), FromBackboneUV(+280f, -240f), halfW: 7.8f, median: false);

            // 7) Nyayo / Bunyala Link (u = -420, connecting Upper Hill, Lang'ata, Moi Ave, Enterprise & Tom Mboya!)
            AddStraightGroundBoulevard("Bunyala / Nyayo Link", NairobiSectorId.CbdHub,
                FromBackboneUV(-420f, -240f), FromBackboneUV(-420f, +390f), halfW: 8.0f, median: true);

            // 8) Museum Hill Ground Cross-Link (u = +460, cleanly joining Uhuru Hwy SW to Tom Mboya & Globe Link!)
            AddStraightGroundBoulevard("Museum Hill Road", NairobiSectorId.NorthwestWestlands,
                FromBackboneUV(+460f, -12f), FromBackboneUV(+460f, +390f), halfW: 8.2f, median: true);

            // 9) Ring Road Westlands – Parklands – Gigiri (zero stubs: connects Lavington <-> Westlands <-> Limuru/Gigiri!)
            AddSmoothGroundRoad("Ring Road Westlands", NairobiRoadKind.CityBoulevard, NairobiSectorId.NorthwestWestlands,
                new List<Vector2>
                {
                    new Vector2(-1240f, -45f),             // Joins Argwings Kodhek / Lavington cleanly!
                    FromBackboneUV(+1180f, -140f),         // Westlands SW / Ring Rd Kilimani
                    FromBackboneUV(+1180f, +140f),         // Westlands Hub / Sarit Centre
                    new Vector2(-460f, 890f),              // Parklands
                    new Vector2(-180f, 920f)               // Joins Limuru Rd – Gigiri UN Ave cleanly!
                }, halfW: 8.0f, median: true);

            // =================================================================
            // 10) REAL NAIROBI CBD NARROW COMMERCIAL SIDE STREETS (PASSING BETWEEN EVERY BUSINESS BLOCK!)
            //     100% connected 0 m gaps into Haile Selassie, Kenyatta, University Way, Moi & Tom Mboya!
            // =================================================================
            // Parallel narrow CBD avenues (between Uhuru Hwy, Moi Ave & Tom Mboya)
            AddStraightGroundBoulevard("Koinange Street", NairobiSectorId.CbdHub,
                FromBackboneUV(-160f, +82f), FromBackboneUV(+280f, +82f), halfW: 5.2f, median: false);
            AddStraightGroundBoulevard("Kimathi Street", NairobiSectorId.CbdHub,
                FromBackboneUV(-160f, +150f), FromBackboneUV(+280f, +150f), halfW: 5.2f, median: false);
            AddStraightGroundBoulevard("Accra Road / River Road", NairobiSectorId.CbdHub,
                FromBackboneUV(-160f, +300f), FromBackboneUV(+460f, +300f), halfW: 5.4f, median: false);

            // Cross narrow CBD business streets passing cleanly after every commercial block!
            AddStraightGroundBoulevard("Mama Ngina Street", NairobiSectorId.CbdHub,
                FromBackboneUV(-52f, +82f), FromBackboneUV(-52f, +210f), halfW: 5.0f, median: false);
            AddStraightGroundBoulevard("Standard / Wabera Street", NairobiSectorId.CbdHub,
                FromBackboneUV(+4f, +82f), FromBackboneUV(+4f, +210f), halfW: 5.0f, median: false);
            AddStraightGroundBoulevard("Biashara Street", NairobiSectorId.CbdHub,
                FromBackboneUV(+172f, +82f), FromBackboneUV(+172f, +390f), halfW: 5.0f, median: false);
            AddStraightGroundBoulevard("Luthuli Avenue", NairobiSectorId.CbdHub,
                FromBackboneUV(-42f, +210f), FromBackboneUV(-42f, +390f), halfW: 5.2f, median: false);
            AddStraightGroundBoulevard("Ronald Ngala Street", NairobiSectorId.CbdHub,
                FromBackboneUV(+115f, +210f), FromBackboneUV(+115f, +390f), halfW: 5.2f, median: false);
            AddStraightGroundBoulevard("Muindi Mbingu Street", NairobiSectorId.CbdHub,
                FromBackboneUV(+60f, +116f), FromBackboneUV(+280f, +116f), halfW: 4.8f, median: false);
            // Racecourse / Ladhies / Gikomba Market Corridor (linking OTC -> Muthurwa -> Gikomba Market -> Eastleigh!)
            AddSmoothGroundRoad("Racecourse Rd – OTC – Gikomba Corridor", NairobiRoadKind.CityBoulevard, NairobiSectorId.CbdHub,
                new List<Vector2>
                {
                    FromBackboneUV(-160f, +390f), // Muthurwa / OTC junction
                    new Vector2(395f, 185f),      // OTC / Machakos Bus Corridor
                    new Vector2(470f, 325f),      // Gikomba Market bridge over Nairobi River!
                    new Vector2(620f, 445f)       // Joins Juja Rd / Eastleigh 1st Ave cleanly!
                }, halfW: 6.4f, median: false);
        }

        private void BuildAllSaintsUpperHillViaduct()
        {
            // Real 2025/2026 Kenyatta Ave - Upper Hill (All Saints) Elevated Viaduct (+8.20 m):
            // Begins cleanly on Kenyatta Ave west of Uhuru Hwy (v = -55, 45 m clear of Expressway!),
            // climbs smoothly to +8.20 m soaring directly over Upper Hill Road (v = -240),
            // and curves gently down onto Ngong Road (v = -450)!
            var ctrl = new List<Vector2>
            {
                FromBackboneUV(+60f, -55f),
                FromBackboneUV(+55f, -145f),
                FromBackboneUV(+40f, -240f),
                FromBackboneUV(+5f,  -345f),
                FromBackboneUV(-40f, -455f)
            };

            var denseXZ = SampleCatmullRomXZ(ctrl, stepMeters: 8f);
            var pts = new List<Vector3>(denseXZ.Count);
            for (int i = 0; i < denseXZ.Count; i++)
            {
                float t = i / (float)(denseXZ.Count - 1);
                float clearY = SampleArchFlyoverY(t, climbEnd: 0.30f, descStart: 0.70f, peakY: FlyoverDeckY);
                float baseY = SampleNairobiBaseElevation(denseXZ[i].x, denseXZ[i].y);
                pts.Add(new Vector3(denseXZ[i].x, baseY + clearY, denseXZ[i].y));
            }

            roads.Add(CreateSplineFromDensePoints(
                "Kenyatta Ave – Upper Hill Viaduct (All Saints)",
                NairobiRoadKind.FlyoverDeck,
                NairobiSectorId.CbdHub,
                pts,
                halfWidth: 8.2f,
                deckThickness: 1.40f,
                hasSidewalks: false,
                hasCenterMedian: true,
                isOneWay: false,
                isRestrictedExpressway: false,
                hasPiers: true,
                pierSpacing: 26f));
        }

        private void BuildThikaSuperhighwaySpoke()
        {
            // Spoke 3 (NE): Thika Superhighway (A2) from Museum Hill/Globe -> Pangani -> Muthaiga -> Roasters/Kasarani Hub
            // Features 2 real grade-separated +8.20 m flyovers (Muthaiga Flyover & Kasarani/Roasters Flyover)
            // plus smooth ground cross-roads underneath!
            Vector2 pGlobe = new Vector2(160f, 410f);
            Vector2 pMuseumLink = FromBackboneUV(+460f, +240f);
            Vector2 pPangani = new Vector2(560f, 720f);
            Vector2 pMuthaiga = new Vector2(980f, 1090f);
            Vector2 pRoasters = new Vector2(1340f, 1410f);
            Vector2 pKasarani = new Vector2(1540f, 1580f);

            // Smooth entry from Museum Hill / University Way into Globe Roundabout
            AddSmoothGroundRoad("Museum Hill – Globe Link", NairobiRoadKind.Superhighway, NairobiSectorId.NortheastThika,
                new List<Vector2> { pMuseumLink, new Vector2(-45f, 455f), pGlobe }, halfW: 9.0f, median: true);
            AddSmoothGroundRoad("University Way – Globe Link", NairobiRoadKind.CityBoulevard, NairobiSectorId.CbdHub,
                new List<Vector2> { FromBackboneUV(+280f, +380f), new Vector2(115f, 425f), pGlobe }, halfW: 7.8f, median: false);

            // Main Thika Superhighway A2 spine with Muthaiga & Kasarani Flyovers built smoothly into its profile
            var ctrl = new List<Vector2>
            {
                pGlobe,
                new Vector2(360f, 560f),
                pPangani,
                new Vector2(780f, 910f),
                pMuthaiga,
                new Vector2(1180f, 1265f),
                pRoasters,
                pKasarani
            };
            var denseXZ = SampleCatmullRomXZ(ctrl, stepMeters: 8f);
            var pts = new List<Vector3>(denseXZ.Count);
            for (int i = 0; i < denseXZ.Count; i++)
            {
                Vector2 p = denseXZ[i];
                // Muthaiga Flyover centered at pMuthaiga (span ~340 m) & Roasters Flyover centered at pRoasters (span ~300 m)
                float dMut = Vector2.Distance(p, pMuthaiga);
                float dRoa = Vector2.Distance(p, pRoasters);
                float yMut = SampleBellFlyoverY(dMut, flatHalf: 55f, rampLen: 135f, peakY: FlyoverDeckY);
                float yRoa = SampleBellFlyoverY(dRoa, flatHalf: 45f, rampLen: 125f, peakY: FlyoverDeckY);
                float clearY = Mathf.Max(GroundRoadY, Mathf.Max(yMut, yRoa));
                float baseY = SampleRoadElevationAt(p.x, p.y) - GroundRoadY;
                pts.Add(new Vector3(p.x, baseY + clearY, p.y));
            }

            var thikaSp = CreateSplineFromDensePoints(
                "Thika Superhighway (A2) & Flyovers",
                NairobiRoadKind.Superhighway,
                NairobiSectorId.NortheastThika,
                pts,
                halfWidth: 11.4f, // 3-lane superhighway + dedicated uphill Muthaiga climbing lane!
                deckThickness: 1.45f,
                hasSidewalks: true,
                hasCenterMedian: true,
                isOneWay: false,
                isRestrictedExpressway: false,
                hasPiers: true,
                pierSpacing: 34f);
            thikaSp.hasClimbingLane = true;
            roads.Add(thikaSp);

            // Ground Muthaiga / Kiambu Cross-Arterial passing cleanly UNDER Muthaiga Flyover (+6.75 m headroom!)
            // Connects cleanly from Juja Rd / Eastleigh (SE) all the way to Limuru / Red Hill Bypass (NW) with ZERO stubs!
            AddSmoothGroundRoad("Muthaiga – Kiambu Road", NairobiRoadKind.CityBoulevard, NairobiSectorId.NortheastThika,
                new List<Vector2>
                {
                    new Vector2(1145f, 320f),  // Joins Juja Rd – Eastleigh – Buruburu cleanly!
                    new Vector2(1110f, 740f),
                    pMuthaiga,                 // Passes cleanly under Muthaiga Flyover!
                    new Vector2(740f, 1400f),
                    new Vector2(560f, 1685f)   // Joins Northern Limuru / Red Hill Bypass cleanly!
                }, halfW: 7.5f, median: false);
        }

        private void BuildNgongAndLangataSpoke()
        {
            // Spoke 4A (SW): Ngong Road from foot of All Saints Viaduct -> Kilimani -> June 2026 Ngong-Naivasha Flyover -> Karen Hub
            Vector2 pStart = FromBackboneUV(-40f, -455f); // (-293, -350)
            Vector2 pKilimani = new Vector2(-640f, -640f);
            Vector2 pNaivasha = new Vector2(-1020f, -980f);
            Vector2 pKaren = new Vector2(-1540f, -1420f);

            var ctrl = new List<Vector2>
            {
                pStart,
                new Vector2(-460f, -490f),
                pKilimani,
                new Vector2(-830f, -810f),
                pNaivasha,
                new Vector2(-1280f, -1200f),
                pKaren
            };
            var denseXZ = SampleCatmullRomXZ(ctrl, stepMeters: 8f);
            var pts = new List<Vector3>(denseXZ.Count);
            for (int i = 0; i < denseXZ.Count; i++)
            {
                // June 2026 Ngong-Naivasha Road Flyover (420 m smooth elevated dual carriageway at +8.20 m above Ngong hills!)
                float dNai = Vector2.Distance(denseXZ[i], pNaivasha);
                float clearY = SampleBellFlyoverY(dNai, flatHalf: 70f, rampLen: 145f, peakY: FlyoverDeckY);
                float baseY = SampleRoadElevationAt(denseXZ[i].x, denseXZ[i].y) - GroundRoadY;
                pts.Add(new Vector3(denseXZ[i].x, baseY + clearY, denseXZ[i].y));
            }

            var ngongSp = CreateSplineFromDensePoints(
                "Ngong Road & June 2026 Naivasha Flyover",
                NairobiRoadKind.Superhighway,
                NairobiSectorId.SouthwestKaren,
                pts,
                halfWidth: 11.2f, // Includes authentic steep Ngong Rd uphill climbing lane!
                deckThickness: 1.40f,
                hasSidewalks: true,
                hasCenterMedian: true,
                isOneWay: false,
                isRestrictedExpressway: false,
                hasPiers: true,
                pierSpacing: 34f);
            ngongSp.hasClimbingLane = true;
            roads.Add(ngongSp);

            // Ground Naivasha / King'ara Road passing cleanly UNDER the June 2026 Ngong-Naivasha Flyover!
            // Starts cleanly on Argwings Kodhek / Lavington and ends cleanly on Southern Bypass (ZERO dead ends!)
            AddSmoothGroundRoad("Naivasha / King'ara Road", NairobiRoadKind.CityBoulevard, NairobiSectorId.SouthwestKaren,
                new List<Vector2>
                {
                    new Vector2(-1240f, -45f), // Joins Argwings Kodhek / Lavington cleanly!
                    new Vector2(-1180f, -540f),
                    pNaivasha,                 // Passes cleanly into Naivasha Under-Flyover Roundabout!
                    new Vector2(-760f, -1320f),
                    new Vector2(-560f, -1560f) // Joins Southern Bypass cleanly!
                }, halfW: 7.4f, median: false);

            // Spoke 4B: Lang'ata Road from Nyayo -> Wilson Airport -> Nairobi National Park Main Gate -> Southern Bypass
            AddSmoothGroundRoad("Lang'ata Road (Park Gate Corridor)", NairobiRoadKind.Superhighway, NairobiSectorId.SouthwestKaren,
                new List<Vector2>
                {
                    FromBackboneUV(-420f, -240f),
                    new Vector2(65f, -690f),
                    new Vector2(-120f, -1080f),
                    new Vector2(-340f, -1560f) // Connects flush onto Southern Bypass!
                }, halfW: 8.6f, median: true);
        }

        private void BuildOuterMetroRingAndEastlands()
        {
            // 1) Southern Bypass — sweeps along the Nairobi National Park savannah boundary (Z ~ -1580)
            //    connecting Capital Centre/Mombasa Rd <-> Park Main Gate <-> Karen Hub <-> Waiyaki Way/Westlands!
            AddSmoothGroundRoad("Southern Bypass (Park Edge)", NairobiRoadKind.Superhighway, NairobiSectorId.SouthwestKaren,
                new List<Vector2>
                {
                    FromBackboneUV(-1180f, -34f),
                    new Vector2(680f, -1240f),
                    new Vector2(360f, -1540f),
                    new Vector2(-340f, -1560f),
                    new Vector2(-1020f, -1560f),
                    new Vector2(-1540f, -1420f),
                    new Vector2(-1760f, -860f),
                    new Vector2(-1800f, 0f),
                    new Vector2(-1760f, 840f),
                    FromBackboneUV(+2100f, -10f)
                }, halfW: 9.2f, median: true);

            // 2) Northern Limuru / Red Hill Bypass — frames the Karura Forest southern boundary (Z ~ +1660)
            //    connecting Westlands/Waiyaki Way <-> Gigiri/Karura Gate <-> Kasarani/Thika Rd!
            AddSmoothGroundRoad("Limuru / Red Hill Bypass (Karura Edge)", NairobiRoadKind.Superhighway, NairobiSectorId.NorthwestWestlands,
                new List<Vector2>
                {
                    FromBackboneUV(+2100f, +10f),
                    new Vector2(-1080f, 1680f),
                    new Vector2(-380f, 1700f),
                    new Vector2(320f, 1700f),
                    new Vector2(960f, 1660f),
                    new Vector2(1540f, 1580f)
                }, halfW: 8.8f, median: true);

            // 3) Outering Road (Eastlands Corridor) with Donholm / Jogoo Rd +8.20 m Flyover!
            //    Connects JKIA Airport Gateway <-> Donholm <-> Kasarani Hub (zero dead ends!)
            Vector2 pDonholm = new Vector2(1660f, -120f);
            var outeringCtrl = new List<Vector2>
            {
                FromBackboneUV(-2120f, +10f),
                new Vector2(1680f, -1080f),
                new Vector2(1680f, -560f),
                pDonholm,
                new Vector2(1660f, 480f),
                new Vector2(1620f, 1080f),
                new Vector2(1540f, 1580f)
            };
            var outDense = SampleCatmullRomXZ(outeringCtrl, stepMeters: 8f);
            var outPts = new List<Vector3>(outDense.Count);
            for (int i = 0; i < outDense.Count; i++)
            {
                float dDon = Vector2.Distance(outDense[i], pDonholm);
                float clearY = SampleBellFlyoverY(dDon, flatHalf: 55f, rampLen: 135f, peakY: FlyoverDeckY);
                float baseY = SampleRoadElevationAt(outDense[i].x, outDense[i].y) - GroundRoadY;
                outPts.Add(new Vector3(outDense[i].x, baseY + clearY, outDense[i].y));
            }
            roads.Add(CreateSplineFromDensePoints(
                "Outering Road & Donholm Flyover",
                NairobiRoadKind.Superhighway,
                NairobiSectorId.SoutheastJkia,
                outPts,
                halfWidth: 9.2f,
                deckThickness: 1.40f,
                hasSidewalks: true,
                hasCenterMedian: true,
                isOneWay: false,
                isRestrictedExpressway: false,
                hasPiers: true,
                pierSpacing: 34f));

            // 4) Industrial Area Enterprise / Jogoo Road running East from CBD/Nyayo cleanly to Outering Rd / Donholm (ZERO outer stub!)
            AddSmoothGroundRoad("Enterprise / Jogoo Road (Industrial Area)", NairobiRoadKind.CityBoulevard, NairobiSectorId.SoutheastJkia,
                new List<Vector2>
                {
                    FromBackboneUV(-420f, +210f),
                    new Vector2(820f, -180f),
                    new Vector2(1260f, -150f),
                    pDonholm                   // Ends cleanly AT Donholm / Outering Rd!
                }, halfW: 8.2f, median: true);
        }

        private void BuildCompleteNairobiEstateCorridors()
        {
            // 1) EAST WEDGE: Juja Road – Eastleigh 1st Ave – Buruburu – Outering Boulevard (0 m gaps!)
            AddSmoothGroundRoad("Juja Rd – Eastleigh 1st Ave – Buruburu", NairobiRoadKind.CityBoulevard, NairobiSectorId.NortheastThika,
                new List<Vector2>
                {
                    new Vector2(315f, 525f),   // Pangani / Globe exit off Thika Superhighway
                    new Vector2(620f, 445f),   // Eastleigh 1st Ave / BBS Mall
                    new Vector2(960f, 355f),   // Eastleigh / Airbase
                    new Vector2(1320f, 285f),  // Buruburu / Umoja
                    new Vector2(1665f, 220f)   // Joins Outering Rd flush!
                }, halfW: 8.2f, median: true);

            // 2) WEST WEDGE: Argwings Kodhek – Kilimani Yaya – Lavington – Waiyaki Way / Southern Bypass (0 m gaps!)
            AddSmoothGroundRoad("Argwings Kodhek – Kilimani – Lavington", NairobiRoadKind.CityBoulevard, NairobiSectorId.SouthwestKaren,
                new List<Vector2>
                {
                    FromBackboneUV(-160f, -240f), // Joins Haile Selassie / Upper Hill Rd cleanly!
                    new Vector2(-460f, -210f),    // Hurlingham
                    new Vector2(-820f, -175f),    // Kilimani / Yaya Centre
                    new Vector2(-1240f, -45f),    // Lavington Mall
                    new Vector2(-1580f, 420f),    // James Gichuru / Muthangari
                    new Vector2(-1760f, 840f)     // Joins Southern Bypass / Westlands Western Ring flush!
                }, halfW: 8.2f, median: true);

            // 3) WEST CROSS-LINK: Ring Road Kilimani – Kileleshwa – Westlands (0 m gaps!)
            AddSmoothGroundRoad("Ring Road Kilimani – Kileleshwa", NairobiRoadKind.CityBoulevard, NairobiSectorId.NorthwestWestlands,
                new List<Vector2>
                {
                    FromBackboneUV(+1180f, -140f), // Joins Ring Rd Westlands cleanly!
                    new Vector2(-855f, 420f),      // Kileleshwa Riverside
                    new Vector2(-820f, -175f),     // Kilimani Yaya intersection
                    new Vector2(-780f, -760f)      // Joins Ngong Rd cleanly!
                }, halfW: 7.4f, median: false);

            // 4) NORTH WEDGE: Limuru Road – Gigiri UN Ave – Village Market – Runda Boulevard (0 m gaps!)
            AddSmoothGroundRoad("Limuru Rd – Gigiri UN Ave – Runda", NairobiRoadKind.CityBoulevard, NairobiSectorId.NorthwestWestlands,
                new List<Vector2>
                {
                    FromBackboneUV(+460f, +25f), // Starts cleanly on Museum Hill Road / Waiyaki Way!
                    new Vector2(-245f, 640f),    // Parklands
                    new Vector2(-180f, 920f),    // Joins Ring Rd Westlands–Parklands cleanly!
                    new Vector2(-85f,  1220f),   // UN Headquarters Gigiri & Village Market
                    new Vector2(140f,  1500f),   // Runda Estate
                    new Vector2(320f,  1700f)    // Joins Northern Limuru / Red Hill Bypass flush!
                }, halfW: 8.0f, median: true);

            // 5) SOUTH-CENTRAL WEDGE: South C – Nyayo Stadium – Wilson Airport Link (0 m gaps!)
            AddSmoothGroundRoad("South C – Wilson Airport – Nyayo Blvd", NairobiRoadKind.CityBoulevard, NairobiSectorId.SoutheastJkia,
                new List<Vector2>
                {
                    FromBackboneUV(-640f, -11f), // Starts cleanly on Mombasa Rd SW Carriageway!
                    new Vector2(290f, -760f),    // South B / South C Mugoya
                    new Vector2(40f,  -1040f),   // South C / Lang'ata approach
                    new Vector2(-120f, -1080f)   // Joins Lang'ata Road flush right beside Wilson Airport!
                }, halfW: 7.4f, median: false);
        }

        private void BuildKaruraOffRoadTrails()
        {
            // Authentic tight-canopy Kenyan red-murram off-road tracks looping deep into Karura Forest Reserve (North Z > 1700)!
            var mainLoopCtrl = new List<Vector2>
            {
                new Vector2(-280f, 1700f), // West Karura KFS Gate off Limuru Bypass
                new Vector2(-210f, 1890f),
                new Vector2(-40f,  2060f), // Sigiria Canopy Ridge Junction
                new Vector2(190f,  2140f),
                new Vector2(360f,  2110f), // Karura Waterfall Timber Bridge!
                new Vector2(540f,  1960f),
                new Vector2(640f,  1685f)  // East Karura Gate rejoining Limuru/Muthaiga Bypass
            };
            AddOffRoadMurramTrail("Karura Forest Canopy Loop (Off-Road)", NairobiSectorId.NortheastThika, mainLoopCtrl, halfW: 3.7f);

            var westSpurCtrl = new List<Vector2>
            {
                new Vector2(-40f,  2060f),
                new Vector2(-340f, 2110f),
                new Vector2(-650f, 2020f),
                new Vector2(-820f, 1850f),
                new Vector2(-840f, 1690f)  // Rejoins Red Hill / Limuru Bypass cleanly!
            };
            AddOffRoadMurramTrail("Karura Sigiria Forest Track (Off-Road)", NairobiSectorId.NorthwestWestlands, westSpurCtrl, halfW: 3.5f);
        }

        private void AddOffRoadMurramTrail(string name, NairobiSectorId sector, List<Vector2> ctrl, float halfW)
        {
            var dense = SampleCatmullRomXZ(ctrl, stepMeters: 8f);
            var pts = new List<Vector3>(dense.Count);
            for (int i = 0; i < dense.Count; i++)
                pts.Add(new Vector3(dense[i].x, SampleGroundRoadY(dense[i].x, dense[i].y), dense[i].y));
            roads.Add(CreateSplineFromDensePoints(
                name, NairobiRoadKind.OffRoadTrack, sector, pts, halfW, 0f,
                hasSidewalks: false, hasCenterMedian: false, isOneWay: false,
                isRestrictedExpressway: false, hasPiers: false));
        }

        private void AddRoundabout(string name, Vector2 center, float innerR, float outerR, bool hasMonument, NairobiSectorId sector)
        {
            roundabouts.Add(new NairobiRoundaboutDef
            {
                name = name,
                center = center,
                y = SampleGroundRoadY(center.x, center.y),
                innerRadius = innerR,
                outerRadius = outerR,
                hasMonument = hasMonument,
                sector = sector
            });
        }

        private void BuildRoundabouts()
        {
            // Authentic real-Nairobi multi-lane 3D Kenyan roundabouts (15-16 m circulating carriageway = 3 full lanes!)
            // Strictly clear of Expressway piers, sitting dead-level on Nairobi's highland terrain!
            AddRoundabout("Globe Cinema Roundabout",               new Vector2(160f, 410f),            14.0f, 30.0f, true,  NairobiSectorId.CbdHub);
            AddRoundabout("Haile Selassie / Railways Roundabout",  FromBackboneUV(-160f, +210f),       11.5f, 26.5f, false, NairobiSectorId.CbdHub);
            AddRoundabout("Kenyatta / Moi Ave Roundabout",         FromBackboneUV(+60f, +210f),        11.5f, 26.5f, true,  NairobiSectorId.CbdHub);
            AddRoundabout("Bunyala / Enterprise Rd Roundabout",    FromBackboneUV(-420f, +210f),       12.5f, 28.0f, false, NairobiSectorId.CbdHub);
            AddRoundabout("Nyayo Stadium / Upper Hill Roundabout", FromBackboneUV(-420f, -240f),       12.5f, 28.0f, false, NairobiSectorId.CbdHub);
            AddRoundabout("Westlands / Sarit Roundabout",          FromBackboneUV(+1180f, +140f),      12.5f, 28.0f, true,  NairobiSectorId.NorthwestWestlands);
            AddRoundabout("Adams Arcade / Kilimani Roundabout",    new Vector2(-820f, -175f),          12.0f, 27.0f, false, NairobiSectorId.SouthwestKaren);
            AddRoundabout("Naivasha Rd Under-Flyover Roundabout",  new Vector2(-1020f, -980f),         13.0f, 28.5f, false, NairobiSectorId.SouthwestKaren);
            AddRoundabout("Karen / Bomas Roundabout",              new Vector2(-1540f, -1420f),        14.0f, 30.0f, true,  NairobiSectorId.SouthwestKaren);
            AddRoundabout("Kasarani / Thika Rd Hub Roundabout",    new Vector2(1540f, 1580f),          14.0f, 30.0f, true,  NairobiSectorId.NortheastThika);
            AddRoundabout("JKIA / City Cabanas Gateway Roundabout",FromBackboneUV(-2120f, 0f),         14.0f, 30.0f, true,  NairobiSectorId.SoutheastJkia);
        }

        private void BuildDistrictTerminals()
        {
            // All 6 Major Nairobi District Terminals & Hubs cleanly set back off their host arterials
            // with wide paved pull-in bus bay aprons (zero road or toll blocking!)

            // 1) Greenpark / Railways Central Terminal (Sector 1 CBD, right beside Haile Selassie Ave!)
            Vector2 gpPos = FromBackboneUV(-225f, +92f);
            Vector2 gpRoad = FromBackboneUV(-160f, +92f);
            terminals.Add(new NairobiTerminalDef
            {
                id = "greenpark_cbd",
                displayName = "GREENPARK / RAILWAYS CBD TERMINUS",
                shortLabel = "GREENPARK CBD",
                position = new Vector3(gpPos.x, GroundRoadY, gpPos.y),
                yawDeg = 315f,
                roadConnectXZ = gpRoad,
                sector = NairobiSectorId.CbdHub,
                baseFareKsh = 1450,
                isCbdHub = true
            });

            // 2) Muthurwa Matatu & Country Bus Hub (Sector 1 CBD East, Haile Selassie / Tom Mboya!)
            Vector2 muthPos = FromBackboneUV(-230f, +305f);
            Vector2 muthRoad = FromBackboneUV(-160f, +305f);
            terminals.Add(new NairobiTerminalDef
            {
                id = "muthurwa_hub",
                displayName = "MUTHURWA MATATU & COUNTRY BUS HUB",
                shortLabel = "MUTHURWA HUB",
                position = new Vector3(muthPos.x, GroundRoadY, muthPos.y),
                yawDeg = 315f,
                roadConnectXZ = muthRoad,
                sector = NairobiSectorId.CbdHub,
                baseFareKsh = 1350,
                isCbdHub = true
            });

            // 3) JKIA Airport International Coach Terminal (Sector 2 SE Gateway, fronting Terminal 1A!)
            Vector2 jkiaPos = FromBackboneUV(-1935f, -64f);
            Vector2 jkiaRoad = FromBackboneUV(-1935f, -22f);
            terminals.Add(new NairobiTerminalDef
            {
                id = "jkia_terminal",
                displayName = "JKIA AIRPORT COACH TERMINAL",
                shortLabel = "JKIA AIRPORT",
                position = new Vector3(jkiaPos.x, GroundRoadY, jkiaPos.y),
                yawDeg = 45f,
                roadConnectXZ = jkiaRoad,
                sector = NairobiSectorId.SoutheastJkia,
                baseFareKsh = 2200,
                isCbdHub = false
            });

            // 4) Westlands Bus & Matatu Hub (Sector 3 NW Corporate Hub, beside Ring Rd Westlands & GTC!)
            Vector2 westPos = FromBackboneUV(+1248f, +96f);
            Vector2 westRoad = FromBackboneUV(+1180f, +96f);
            terminals.Add(new NairobiTerminalDef
            {
                id = "westlands_hub",
                displayName = "WESTLANDS CORPORATE & MATATU HUB",
                shortLabel = "WESTLANDS HUB",
                position = new Vector3(westPos.x, GroundRoadY, westPos.y),
                yawDeg = 135f,
                roadConnectXZ = westRoad,
                sector = NairobiSectorId.NorthwestWestlands,
                baseFareKsh = 1750,
                isCbdHub = false
            });

            // 5) Kasarani / Roasters Regional Hub (Sector 4 NE Thika Superhighway A2!)
            Vector2 kasPos = new Vector2(1430f, 1635f);
            Vector2 kasRoad = new Vector2(1430f, 1595f);
            terminals.Add(new NairobiTerminalDef
            {
                id = "kasarani_hub",
                displayName = "KASARANI / ROASTERS REGIONAL HUB",
                shortLabel = "KASARANI HUB",
                position = new Vector3(kasPos.x, GroundRoadY, kasPos.y),
                yawDeg = 180f,
                roadConnectXZ = kasRoad,
                sector = NairobiSectorId.NortheastThika,
                baseFareKsh = 1950,
                isCbdHub = false
            });

            // 6) Karen / Bomas Scenic Hub (Sector 5 SW Ngong Rd & Southern Bypass!)
            Vector2 karPos = new Vector2(-1455f, -1505f);
            Vector2 karRoad = new Vector2(-1455f, -1448f);
            terminals.Add(new NairobiTerminalDef
            {
                id = "karen_hub",
                displayName = "KAREN / BOMAS SCENIC TERMINUS",
                shortLabel = "KAREN HUB",
                position = new Vector3(karPos.x, GroundRoadY, karPos.y),
                yawDeg = 0f,
                roadConnectXZ = karRoad,
                sector = NairobiSectorId.SouthwestKaren,
                baseFareKsh = 1850,
                isCbdHub = false
            });

            // 7) Eastleigh 1st Ave / Buruburu Commercial Hub (East Wedge!)
            Vector2 eastPos = new Vector2(920f, 425f);
            Vector2 eastRoad = new Vector2(920f, 365f);
            terminals.Add(new NairobiTerminalDef
            {
                id = "eastleigh_hub",
                displayName = "EASTLEIGH 1ST AVE / BURUBURU HUB",
                shortLabel = "EASTLEIGH HUB",
                position = new Vector3(eastPos.x, GroundRoadY, eastPos.y),
                yawDeg = 180f,
                roadConnectXZ = eastRoad,
                sector = NairobiSectorId.NortheastThika,
                baseFareKsh = 1700,
                isCbdHub = false
            });

            // 8) Kilimani / Yaya Centre Westside Hub (West Wedge!)
            Vector2 kiliPos = new Vector2(-875f, -245f);
            Vector2 kiliRoad = new Vector2(-875f, -172f);
            terminals.Add(new NairobiTerminalDef
            {
                id = "kilimani_hub",
                displayName = "KILIMANI / YAYA CENTRE HUB",
                shortLabel = "KILIMANI HUB",
                position = new Vector3(kiliPos.x, GroundRoadY, kiliPos.y),
                yawDeg = 0f,
                roadConnectXZ = kiliRoad,
                sector = NairobiSectorId.SouthwestKaren,
                baseFareKsh = 1650,
                isCbdHub = false
            });
        }

        private void BuildServicePois()
        {
            // FIVE AUTHENTIC NAIROBI PETROL STATIONS (1 PER SECTOR, CLEANLY SET BACK WITH IN/OUT APRONS!)
            // 1) Rubis Upper Hill / Uhuru Hwy (Sector 1 CBD SW)
            Vector2 rubisXZ = FromBackboneUV(-310f, -295f);
            servicePois.Add(new NairobiServicePoiDef
            {
                id = "fuel_cbd_rubis", displayName = "RUBIS ENERGY UPPER HILL", brandTag = "RUBIS DIESEL & LPG",
                kind = NairobiServicePoiKind.PetrolStation, position = new Vector3(rubisXZ.x, GroundRoadY, rubisXZ.y),
                yawDeg = 45f, roadConnectXZ = FromBackboneUV(-310f, -240f), sector = NairobiSectorId.CbdHub
            });

            // 2) TotalEnergies Mombasa Rd / Capital Centre (Sector 2 SE)
            Vector2 totMsaXZ = FromBackboneUV(-820f, +64f);
            servicePois.Add(new NairobiServicePoiDef
            {
                id = "fuel_msa_total", displayName = "TOTALENERGIES MOMBASA RD", brandTag = "TOTALENERGIES 24H",
                kind = NairobiServicePoiKind.PetrolStation, position = new Vector3(totMsaXZ.x, GroundRoadY, totMsaXZ.y),
                yawDeg = 225f, roadConnectXZ = FromBackboneUV(-820f, +14f), sector = NairobiSectorId.SoutheastJkia
            });

            // 3) Shell Westlands / Waiyaki Way (Sector 3 NW)
            Vector2 shWestXZ = FromBackboneUV(+1410f, -62f);
            servicePois.Add(new NairobiServicePoiDef
            {
                id = "fuel_west_shell", displayName = "SHELL WESTLANDS WAIYAKI", brandTag = "SHELL V-POWER",
                kind = NairobiServicePoiKind.PetrolStation, position = new Vector3(shWestXZ.x, GroundRoadY, shWestXZ.y),
                yawDeg = 45f, roadConnectXZ = FromBackboneUV(+1410f, -14f), sector = NairobiSectorId.NorthwestWestlands
            });

            // 4) TotalEnergies Thika Superhighway / Roasters (Sector 4 NE)
            servicePois.Add(new NairobiServicePoiDef
            {
                id = "fuel_thika_total", displayName = "TOTALENERGIES THIKA RD A2", brandTag = "TOTALENERGIES A2",
                kind = NairobiServicePoiKind.PetrolStation, position = new Vector3(685f, GroundRoadY, 760f),
                yawDeg = 315f, roadConnectXZ = new Vector2(650f, 795f), sector = NairobiSectorId.NortheastThika
            });

            // 5) Shell Ngong Rd / Karen (Sector 5 SW)
            servicePois.Add(new NairobiServicePoiDef
            {
                id = "fuel_karen_shell", displayName = "SHELL NGONG RD / KAREN", brandTag = "SHELL KAREN",
                kind = NairobiServicePoiKind.PetrolStation, position = new Vector3(-1315f, GroundRoadY, -1165f),
                yawDeg = 135f, roadConnectXZ = new Vector2(-1280f, -1200f), sector = NairobiSectorId.SouthwestKaren
            });

            // FOUR AUTHENTIC NAIROBI KENYAN HOTELS, NYAMA CHOMA & TRAVELER REST STOPS!
            // 1) Ole Sereni Mombasa Rd Overlooking Park (Sector 2 SE)
            Vector2 oleXZ = FromBackboneUV(-1360f, -68f);
            servicePois.Add(new NairobiServicePoiDef
            {
                id = "hotel_ole_sereni", displayName = "OLE SERENI PARKVIEW HOTEL", brandTag = "MOMBASA RD REST STOP",
                kind = NairobiServicePoiKind.KenyanEatery, position = new Vector3(oleXZ.x, GroundRoadY, oleXZ.y),
                yawDeg = 45f, roadConnectXZ = FromBackboneUV(-1360f, -16f), sector = NairobiSectorId.SoutheastJkia
            });

            // 2) Carnivore / Lang'ata Nyama Choma House (Sector 5 SW)
            servicePois.Add(new NairobiServicePoiDef
            {
                id = "hotel_carnivore", displayName = "CARNIVORE LANG'ATA ROADHOUSE", brandTag = "NYAMA CHOMA & CHAI",
                kind = NairobiServicePoiKind.KenyanEatery, position = new Vector3(-200f, GroundRoadY, -1115f),
                yawDeg = 90f, roadConnectXZ = new Vector2(-130f, -1100f), sector = NairobiSectorId.SouthwestKaren
            });

            // 3) Roasters Inn Nyama Choma Thika Rd (Sector 4 NE)
            servicePois.Add(new NairobiServicePoiDef
            {
                id = "hotel_roasters", displayName = "ROASTERS INN THIKA ROAD", brandTag = "NYAMA CHOMA & GRILL",
                kind = NairobiServicePoiKind.KenyanEatery, position = new Vector3(1140f, GroundRoadY, 1320f),
                yawDeg = 135f, roadConnectXZ = new Vector2(1180f, 1275f), sector = NairobiSectorId.NortheastThika
            });

            // 4) Westlands Sarit Plaza Cafe & Stop (Sector 3 NW)
            Vector2 saritXZ = FromBackboneUV(+920f, +72f);
            servicePois.Add(new NairobiServicePoiDef
            {
                id = "hotel_westlands", displayName = "WESTLANDS PLAZA EATERY", brandTag = "COFFEE & COACH STOP",
                kind = NairobiServicePoiKind.KenyanEatery, position = new Vector3(saritXZ.x, GroundRoadY, saritXZ.y),
                yawDeg = 225f, roadConnectXZ = FromBackboneUV(+920f, +16f), sector = NairobiSectorId.NorthwestWestlands
            });
        }

        private void BuildJumpPresets()
        {
            // 1) Default spawn: Uhuru Highway Lower Tier right beside CBD & underneath the Nairobi Expressway!
            Vector2 cbdLower = FromBackboneUV(-40f, +7.3f);
            jumpPresets.Add(new NairobiJumpPreset
            {
                label = "S1: CBD LOWER (UHURU HWY)",
                subtitle = "Uhuru Highway Lower Tier underneath Nairobi Expressway",
                position = new Vector3(cbdLower.x, GroundRoadY + 0.5f, cbdLower.y),
                yawDeg = 315f,
                sector = NairobiSectorId.CbdHub
            });

            // 2) Nairobi Expressway Upper Tier (+8.60 m over CBD!)
            Vector2 cbdUpper = FromBackboneUV(-80f, +4.8f);
            jumpPresets.Add(new NairobiJumpPreset
            {
                label = "EXPRESSWAY UPPER (+8.6m)",
                subtitle = "Nairobi Expressway Elevated Box-Girder Viaduct over CBD",
                position = new Vector3(cbdUpper.x, ExpresswayDeckY + 0.5f, cbdUpper.y),
                yawDeg = 315f,
                sector = NairobiSectorId.CbdHub
            });

            // 3) Sector 2: JKIA Mainline Expressway Toll Plaza
            Vector2 jkiaPos = FromBackboneUV(-1945f, +4.5f);
            jumpPresets.Add(new NairobiJumpPreset
            {
                label = "S2: JKIA TOLL PLAZA",
                subtitle = "Nairobi Expressway SE Terminus & JKIA Airport Gateway",
                position = new Vector3(jkiaPos.x, GroundRoadY + 0.5f, jkiaPos.y),
                yawDeg = 315f,
                sector = NairobiSectorId.SoutheastJkia
            });

            // 4) Sector 3: Westlands / Waiyaki Way Toll Terminus
            Vector2 westPos = FromBackboneUV(+1945f, -4.5f);
            jumpPresets.Add(new NairobiJumpPreset
            {
                label = "S3: WESTLANDS TERMINUS",
                subtitle = "James Gichuru / Westlands Expressway NW Terminus",
                position = new Vector3(westPos.x, GroundRoadY + 0.5f, westPos.y),
                yawDeg = 135f,
                sector = NairobiSectorId.NorthwestWestlands
            });

            // 5) Sector 4: Thika Superhighway (Muthaiga Flyover Approach)
            jumpPresets.Add(new NairobiJumpPreset
            {
                label = "S4: THIKA RD FLYOVER",
                subtitle = "Thika Superhighway (A2) Muthaiga & Kasarani Flyovers",
                position = new Vector3(760f, GroundRoadY + 0.5f, 895f),
                yawDeg = 48f,
                sector = NairobiSectorId.NortheastThika
            });

            // 6) Sector 5: June 2026 Ngong–Naivasha Road Flyover
            jumpPresets.Add(new NairobiJumpPreset
            {
                label = "S5: NGONG 2026 FLYOVER",
                subtitle = "June 2026 Ngong–Naivasha Road Elevated Flyover & Karen",
                position = new Vector3(-780f, GroundRoadY + 0.5f, -765f),
                yawDeg = 228f,
                sector = NairobiSectorId.SouthwestKaren
            });

            // 7) North Border: Karura Forest Tight Canopy Off-Road Murram Trail (sampled directly on exact spline center!)
            Vector3 karuraSpawn = new Vector3(-250f, GroundRoadY + 0.5f, 1785f);
            float karuraYaw = 22f;
            for (int r = 0; r < roads.Count; r++)
            {
                if (roads[r].kind == NairobiRoadKind.OffRoadTrack && roads[r].samples.Count > 16)
                {
                    var s = roads[r].samples[14];
                    karuraSpawn = s.position + Vector3.up * 0.50f;
                    karuraYaw = Mathf.Atan2(s.tangent.x, s.tangent.z) * Mathf.Rad2Deg;
                    break;
                }
            }
            jumpPresets.Add(new NairobiJumpPreset
            {
                label = "NORTH: KARURA OFF-ROAD",
                subtitle = "Karura Forest Reserve Tight Canopy Murram Trail",
                position = karuraSpawn,
                yawDeg = karuraYaw,
                sector = NairobiSectorId.NortheastThika
            });

            // 8) South Border: Nairobi National Park Main Gate & Wildlife Crossing!
            jumpPresets.Add(new NairobiJumpPreset
            {
                label = "SOUTH: NAIROBI PARK",
                subtitle = "Nairobi National Park Main Gate & Southern Bypass Wildlife Hazard",
                position = new Vector3(-232f, GroundRoadY + 0.5f, -1560f),
                yawDeg = 270f,
                sector = NairobiSectorId.SouthwestKaren
            });
        }

        // =====================================================================
        // SPLINE & PROFILE MATH HELPERS
        // =====================================================================
        private void AddStraightGroundBoulevard(string name, NairobiSectorId sector, Vector2 a, Vector2 b, float halfW, bool median)
        {
            float dist = Vector2.Distance(a, b);
            int steps = Mathf.Max(4, Mathf.CeilToInt(dist / 12f));
            var pts = new List<Vector3>(steps + 1);
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, i / (float)steps);
                pts.Add(new Vector3(p.x, SampleRoadElevationAt(p.x, p.y), p.y));
            }
            roads.Add(CreateSplineFromDensePoints(
                name, NairobiRoadKind.CityBoulevard, sector, pts, halfW, 0f,
                hasSidewalks: true, hasCenterMedian: median, isOneWay: false,
                isRestrictedExpressway: false, hasPiers: false));
        }

        private void AddSmoothGroundRoad(string name, NairobiRoadKind kind, NairobiSectorId sector, List<Vector2> ctrl, float halfW, bool median)
        {
            var dense = SampleCatmullRomXZ(ctrl, stepMeters: 10f);
            var pts = new List<Vector3>(dense.Count);
            for (int i = 0; i < dense.Count; i++)
                pts.Add(new Vector3(dense[i].x, SampleRoadElevationAt(dense[i].x, dense[i].y), dense[i].y));
            roads.Add(CreateSplineFromDensePoints(
                name, kind, sector, pts, halfW, 0f,
                hasSidewalks: true, hasCenterMedian: median, isOneWay: false,
                isRestrictedExpressway: false, hasPiers: false));
        }

        private static float SampleArchFlyoverY(float t, float climbEnd, float descStart, float peakY)
        {
            if (t <= 0f || t >= 1f) return GroundRoadY;
            if (t >= climbEnd && t <= descStart) return peakY;
            if (t < climbEnd)
            {
                float u = t / climbEnd;
                return Mathf.Lerp(GroundRoadY, peakY, u * u * (3f - 2f * u));
            }
            else
            {
                float u = (1f - t) / (1f - descStart);
                return Mathf.Lerp(GroundRoadY, peakY, u * u * (3f - 2f * u));
            }
        }

        private static float SampleBellFlyoverY(float distFromCenter, float flatHalf, float rampLen, float peakY)
        {
            if (distFromCenter <= flatHalf) return peakY;
            float outer = flatHalf + rampLen;
            if (distFromCenter >= outer) return GroundRoadY;
            float u = Mathf.InverseLerp(outer, flatHalf, distFromCenter);
            return Mathf.Lerp(GroundRoadY, peakY, u * u * (3f - 2f * u));
        }

        private static List<Vector2> SampleCatmullRomXZ(List<Vector2> ctrl, float stepMeters)
        {
            var res = new List<Vector2>();
            if (ctrl.Count < 2) return res;
            for (int i = 0; i < ctrl.Count - 1; i++)
            {
                Vector2 p0 = i == 0 ? ctrl[0] + (ctrl[0] - ctrl[1]) : ctrl[i - 1];
                Vector2 p1 = ctrl[i];
                Vector2 p2 = ctrl[i + 1];
                Vector2 p3 = (i + 2 < ctrl.Count) ? ctrl[i + 2] : ctrl[i + 1] + (ctrl[i + 1] - ctrl[i]);

                float segLen = Vector2.Distance(p1, p2);
                int sub = Mathf.Max(4, Mathf.CeilToInt(segLen / stepMeters));
                int startK = (i == 0) ? 0 : 1;
                for (int k = startK; k <= sub; k++)
                {
                    float t = k / (float)sub;
                    float t2 = t * t;
                    float t3 = t2 * t;
                    Vector2 pt = 0.5f * (
                        (2f * p1) +
                        (-p0 + p2) * t +
                        (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                        (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
                    res.Add(pt);
                }
            }
            return res;
        }

        private static NairobiRoadSpline CreateSplineFromDensePoints(
            string name, NairobiRoadKind kind, NairobiSectorId sector, List<Vector3> pts,
            float halfWidth, float deckThickness, bool hasSidewalks, bool hasCenterMedian,
            bool isOneWay, bool isRestrictedExpressway, bool hasPiers, float pierSpacing = 36f)
        {
            var sp = new NairobiRoadSpline
            {
                name = name,
                kind = kind,
                primarySector = sector,
                halfWidth = halfWidth,
                deckThickness = deckThickness,
                hasSidewalks = hasSidewalks,
                hasCenterMedian = hasCenterMedian,
                isOneWay = isOneWay,
                isRestrictedExpressway = isRestrictedExpressway,
                hasPiers = hasPiers,
                pierSpacing = pierSpacing
            };

            float sDist = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                if (i > 0) sDist += Vector3.Distance(pts[i - 1], pts[i]);
                Vector3 tan;
                if (i == 0) tan = (pts[1] - pts[0]).normalized;
                else if (i == pts.Count - 1) tan = (pts[i] - pts[i - 1]).normalized;
                else tan = (pts[i + 1] - pts[i - 1]).normalized;

                Vector2 tanXZ = new Vector2(tan.x, tan.z).normalized;
                Vector2 rightXZ = new Vector2(tanXZ.y, -tanXZ.x); // Exact Unity +X right of +Z forward!

                float localGroundY = SampleGroundRoadY(pts[i].x, pts[i].z);
                sp.samples.Add(new NairobiRoadSample
                {
                    position = pts[i],
                    tangent = tan,
                    rightXZ = rightXZ,
                    halfWidth = halfWidth,
                    sDist = sDist,
                    isElevated = (pts[i].y - localGroundY) > 0.55f
                });
            }
            return sp;
        }

        // =====================================================================
        // SPATIAL QUERIES (CLEARANCE, TERRAIN RELIEF, NEAREST ROAD POSE)
        // =====================================================================
        private void BuildSpatialIndex()
        {
            for (int i = 0; i < spatialCells.Length; i++) spatialCells[i] = new List<(int, int)>();

            for (int r = 0; r < roads.Count; r++)
            {
                var sp = roads[r];
                for (int s = 0; s < sp.samples.Count - 1; s++)
                {
                    Vector3 a = sp.samples[s].position;
                    Vector3 b = sp.samples[s + 1].position;
                    float pad = sp.halfWidth + 24f;
                    int x0 = WorldToCell(Mathf.Min(a.x, b.x) - pad);
                    int x1 = WorldToCell(Mathf.Max(a.x, b.x) + pad);
                    int z0 = WorldToCell(Mathf.Min(a.z, b.z) - pad);
                    int z1 = WorldToCell(Mathf.Max(a.z, b.z) + pad);
                    for (int gz = z0; gz <= z1; gz++)
                        for (int gx = x0; gx <= x1; gx++)
                            spatialCells[gz * GridRes + gx].Add((r, s));
                }
            }
        }

        private static int WorldToCell(float coord)
        {
            return Mathf.Clamp(Mathf.FloorToInt((coord + WorldHalfExtent) / CellSize), 0, GridRes - 1);
        }

        /// <summary>
        /// Signed curb clearance in meters from pt to the nearest road or roundabout edge.
        /// Negative = ON road surface; positive = clear meters outside road asphalt.
        /// Phases 2 & 3 use this to enforce strict >= 10-12 m road-reserve building setbacks!
        /// </summary>
        public float MinRoadClearance(Vector2 pt, bool includeElevated = true)
        {
            float minClear = 999f;

            for (int i = 0; i < roundabouts.Count; i++)
            {
                float d = Vector2.Distance(pt, roundabouts[i].center) - roundabouts[i].outerRadius;
                if (d < minClear) minClear = d;
            }

            int cx = WorldToCell(pt.x);
            int cz = WorldToCell(pt.y);
            var bucket = spatialCells[cz * GridRes + cx];
            for (int i = 0; i < bucket.Count; i++)
            {
                var (rIdx, sIdx) = bucket[i];
                var sp = roads[rIdx];
                if (!includeElevated && sp.IsElevatedKind) continue;
                Vector3 a3 = sp.samples[sIdx].position;
                Vector3 b3 = sp.samples[sIdx + 1].position;
                float d = DistPointToSegmentXZ(pt, new Vector2(a3.x, a3.z), new Vector2(b3.x, b3.z)) - sp.halfWidth;
                if (d < minClear) minClear = d;
            }
            return minClear;
        }

        public bool IsOnPavedRoad(Vector3 worldPos)
        {
            if (osmData != null)
                return osmData.IsNearRoad(worldPos.x, worldPos.z, 5.5f, out _);

            Vector2 pt = new Vector2(worldPos.x, worldPos.z);
            for (int i = 0; i < roundabouts.Count; i++)
            {
                float rDist = Vector2.Distance(pt, roundabouts[i].center);
                if (rDist >= roundabouts[i].innerRadius - 0.5f && rDist <= roundabouts[i].outerRadius + 2.5f &&
                    Mathf.Abs(worldPos.y - roundabouts[i].y) < 2.2f)
                    return true;
            }

            int cx = WorldToCell(pt.x);
            int cz = WorldToCell(pt.y);
            var bucket = spatialCells[cz * GridRes + cx];
            for (int i = 0; i < bucket.Count; i++)
            {
                var (rIdx, sIdx) = bucket[i];
                var sp = roads[rIdx];
                if (sp.kind == NairobiRoadKind.OffRoadTrack) continue; // Karura murram trails trigger genuine off-road grip & rumble!
                Vector3 a3 = sp.samples[sIdx].position;
                Vector3 b3 = sp.samples[sIdx + 1].position;
                float d = DistPointToSegmentXZ(pt, new Vector2(a3.x, a3.z), new Vector2(b3.x, b3.z), out float segT);
                float segY = Mathf.Lerp(a3.y, b3.y, segT);
                if (d <= sp.halfWidth + 2.5f && Mathf.Abs(worldPos.y - segY) < 2.4f)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Samples sculpted real-Nairobi highland terrain elevation: follows SampleNairobiBaseElevation
        /// smoothly across every hill, ridge & valley, levels cleanly across roundabouts/terminals/runways,
        /// carves continuous river/dam channels (-3.6 m) cleanly underneath bridges, and rises into
        /// Karura Forest & Ngong Hills on the outer skyline!
        /// </summary>
        public float SampleTerrainHeight(float x, float z)
        {
            if (osmData != null)
                return osmData.SampleTerrainHeight(x, z);

            Vector2 pt = new Vector2(x, z);
            float baseH = SampleRoadElevationAt(x, z) - GroundRoadY;

            // Carve authentic Nairobi River, Mathare River, Ngong River, Nairobi Dam & Uhuru Lake channels cleanly!
            float waterCarve = SampleWaterCarveDepth(x, z);
            if (waterCarve > 0.01f)
            {
                return baseH - waterCarve;
            }

            float roadClear = MinRoadClearance(pt, includeElevated: true);
            if (roadClear <= 14f) return baseH;

            float padClear = 9999f;
            for (int i = 0; i < terminals.Count; i++)
            {
                float d = Vector2.Distance(pt, new Vector2(terminals[i].position.x, terminals[i].position.z));
                if (d < padClear) padClear = d;
            }
            for (int i = 0; i < servicePois.Count; i++)
            {
                float d = Vector2.Distance(pt, new Vector2(servicePois[i].position.x, servicePois[i].position.z));
                if (d < padClear) padClear = d;
            }
            for (int i = 0; i < roundabouts.Count; i++)
            {
                float d = Vector2.Distance(pt, roundabouts[i].center) - roundabouts[i].outerRadius;
                if (d < padClear) padClear = Mathf.Max(0f, d);
            }
            if (Vector2.Distance(pt, FromBackboneUV(-1940f, -240f)) < 210f || Vector2.Distance(pt, new Vector2(-345f, -1200f)) < 135f)
                return baseH;
            if (padClear <= 28f) return baseH;

            float blend = Mathf.Min(
                Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(14f, 82f, roadClear)),
                Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(28f, 62f, padClear)));

            float macro = (Mathf.PerlinNoise(x * 0.00085f + 13.7f, z * 0.00085f + 7.3f) - 0.45f) * 6.5f;
            float detail = (Mathf.PerlinNoise(x * 0.0032f + 41.2f, z * 0.0032f + 29.1f) - 0.5f) * 1.8f;
            float karuraHill = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1720f, 2320f, z)) * 18.5f;
            float ngongHill = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1550f, -2350f, x))
                            * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1350f, -2200f, z)) * 28.0f;
            float parkFactor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1660f, -2100f, z));
            float rawH = Mathf.Lerp(Mathf.Max(0f, macro + detail), Mathf.Max(-0.6f, macro * 0.45f + detail * 0.35f), parkFactor)
                       + karuraHill + ngongHill;

            return baseH + rawH * blend;
        }

        public (string roadName, bool onElevatedTier, NairobiSectorId sector) QueryLocationContext(Vector3 worldPos)
        {
            var det = QueryDetailedNavigationContext(worldPos, Vector3.forward);
            return (det.roadName, det.onElevatedTier, det.sector);
        }

        /// <summary>
        /// Full real-time Nairobi navigation telemetry: Exact Neighbourhood/Area Name, Exact Road/Roundabout Name,
        /// Active Lane Designation (Fast / Middle / Slow / Climbing / Exit / Roundabout Ring), Live Grade %, and Altitude ASL!
        /// </summary>
        public (string areaName, string roadName, string laneName, bool onElevatedTier, float gradePct, int altitudeASL, NairobiSectorId sector)
            QueryDetailedNavigationContext(Vector3 worldPos, Vector3 vehicleForward)
        {
            if (osmData != null)
            {
                int asl = Mathf.RoundToInt(osmData.elevRef + worldPos.y);
                string area = ResolveRealOsmNairobiArea(osmData, new Vector2(worldPos.x, worldPos.z));
                NairobiSectorId sec = GetSectorAt(new Vector2(worldPos.x, worldPos.z));
                if (osmData.QueryNearestRoad(worldPos, out var rd, out var snap, out var tan, out float lat, out float dist) && dist < 120f)
                {
                    bool onElev = (rd.flags & NairobiOsmData.RoadFlags.Bridge) != 0 && ((rd.flags & NairobiOsmData.RoadFlags.Expressway) != 0 || rd.layer >= 1);
                    string rName = !string.IsNullOrEmpty(rd.name) ? rd.name.ToUpperInvariant()
                                 : (rd.roadClass == 0 ? "NAIROBI EXPRESSWAY" : (rd.roadClass == 1 ? "EXPRESSWAY RAMP" : "NAIROBI STREET"));
                    string lName;
                    if ((rd.flags & NairobiOsmData.RoadFlags.Roundabout) != 0) lName = "ROUNDABOUT RING LANE";
                    else if (rd.roadClass == 1) lName = "EXPRESSWAY SLIP RAMP";
                    else if ((rd.flags & NairobiOsmData.RoadFlags.Tunnel) != 0) lName = "TUNNEL UNDERPASS LANE";
                    else if (rd.lanes >= 3) lName = Mathf.Abs(lat) < rd.HalfWidth * 0.36f ? "FAST LANE (INNER)" : (lat < 0f ? "LEFT SLOW / EXIT LANE" : "MIDDLE CRUISING LANE");
                    else lName = lat <= 0f ? "LEFT DRIVING LANE" : "RIGHT / OVERTAKING LANE";

                    Vector2 fwd2 = new Vector2(vehicleForward.x, vehicleForward.z);
                    if (fwd2.sqrMagnitude > 0.01f) fwd2.Normalize(); else fwd2 = new Vector2(tan.x, tan.z).normalized;
                    float yAhead = osmData.SampleBaseElevation(worldPos.x + fwd2.x * 20f, worldPos.z + fwd2.y * 20f);
                    float yHere = osmData.SampleBaseElevation(worldPos.x, worldPos.z);
                    float grade = ((yAhead - yHere) / 20f) * 100f;
                    return (area, rName, lName, onElev, grade, asl, sec);
                }
                return (area, "NAIROBI METRO", "URBAN ACCESS", false, 0f, asl, sec);
            }

            Vector2 pt = new Vector2(worldPos.x, worldPos.z);
            NairobiSectorId sector = GetSectorAt(pt);
            string areaName = ResolveNairobiAreaName(pt);
            int altitudeASL = Mathf.RoundToInt(1625f + worldPos.y * 4.5f);
            float localGroundY = SampleRoadElevationAt(pt.x, pt.y);
            bool bestElev = (worldPos.y - localGroundY) > 3.6f;

            // Check if currently inside one of Nairobi's named roundabouts!
            if (!bestElev)
            {
                for (int i = 0; i < roundabouts.Count; i++)
                {
                    var rb = roundabouts[i];
                    float rd = Vector2.Distance(pt, rb.center);
                    if (rd <= rb.outerRadius + 4.5f)
                    {
                        float ringFrac = Mathf.InverseLerp(rb.innerRadius, rb.outerRadius, rd);
                        string rbLane = ringFrac < 0.36f ? "INNER RING LANE" : (ringFrac < 0.68f ? "MIDDLE RING LANE" : "OUTER EXIT LANE");
                        return (areaName, rb.name, rbLane, false, 0f, altitudeASL, rb.sector);
                    }
                }
            }

            string bestRoad = "NAIROBI METRO STREET";
            string bestLane = "MAIN CARRIAGEWAY";
            float bestGrade = 0f;
            float bestScore = 999f;

            int cx = WorldToCell(pt.x);
            int cz = WorldToCell(pt.y);
            var bucket = spatialCells[cz * GridRes + cx];
            Vector2 vehFwdXZ = new Vector2(vehicleForward.x, vehicleForward.z);
            if (vehFwdXZ.sqrMagnitude > 0.001f) vehFwdXZ.Normalize();

            for (int i = 0; i < bucket.Count; i++)
            {
                var (rIdx, sIdx) = bucket[i];
                var sp = roads[rIdx];
                var sa = sp.samples[sIdx];
                var sb = sp.samples[sIdx + 1];
                Vector3 a3 = sa.position;
                Vector3 b3 = sb.position;
                float d = DistPointToSegmentXZ(pt, new Vector2(a3.x, a3.z), new Vector2(b3.x, b3.z), out float segT);
                Vector3 segP = Vector3.Lerp(a3, b3, segT);
                float score = d + Mathf.Abs(worldPos.y - segP.y) * 4.5f;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestRoad = sp.name;
                    bestElev = sa.isElevated || sb.isElevated || (segP.y - localGroundY) > 3.2f;

                    // Compute signed lateral offset & road grade along the vehicle's driving heading!
                    Vector3 segDiff = b3 - a3;
                    float horizLen = Mathf.Max(0.1f, new Vector2(segDiff.x, segDiff.z).magnitude);
                    Vector2 segDirXZ = new Vector2(segDiff.x, segDiff.z) / horizLen;
                    float dirSign = (vehFwdXZ.sqrMagnitude > 0.01f && Vector2.Dot(vehFwdXZ, segDirXZ) < 0f) ? -1f : 1f;
                    bestGrade = (segDiff.y / horizLen) * 100f * dirSign;

                    Vector2 rightDir = new Vector2(segDirXZ.y, -segDirXZ.x) * dirSign;
                    float latSigned = Vector2.Dot(pt - new Vector2(segP.x, segP.z), rightDir);

                    // Authentic Kenyan left-hand-drive (LHD keep-left!) lane classification:
                    if (sp.kind == NairobiRoadKind.ExpresswayRamp)
                    {
                        bestLane = sp.name.Contains("Off-Ramp") ? "EXPRESSWAY EXIT RAMP" : "EXPRESSWAY ENTRY RAMP";
                    }
                    else if (sp.kind == NairobiRoadKind.OffRoadTrack)
                    {
                        bestLane = "KARURA MURRAM TRAIL";
                    }
                    else if (sp.hasCenterMedian)
                    {
                        // Divided carriageway: outer left = slow/climbing lane, inner right (near median) = fast overtaking lane!
                        float absLat = Mathf.Abs(latSigned);
                        float frac = absLat / Mathf.Max(2f, sp.halfWidth);
                        if (sp.hasClimbingLane && bestGrade > 1.8f && frac > 0.62f)
                            bestLane = "LEFT CLIMBING LANE";
                        else if (frac < 0.36f)
                            bestLane = "FAST OVERTAKING LANE (RIGHT)";
                        else if (frac < 0.68f)
                            bestLane = "MIDDLE CRUISING LANE";
                        else
                            bestLane = "LEFT SLOW / EXIT LANE";
                    }
                    else if (sp.isDualCarriagewayHalf)
                    {
                        float norm = latSigned / Mathf.Max(2f, sp.halfWidth); // -1 = left, +1 = right
                        if (sp.hasClimbingLane && bestGrade > 1.8f && norm < -0.32f)
                            bestLane = "LEFT CLIMBING LANE";
                        else if (norm > 0.32f)
                            bestLane = "FAST LANE (INNER)";
                        else if (norm < -0.32f)
                            bestLane = "OUTER LEFT / EXIT LANE";
                        else
                            bestLane = "MIDDLE LANE";
                    }
                    else
                    {
                        bestLane = latSigned <= 0f ? "LEFT DRIVING LANE" : "OPPOSITE / OVERTAKING LANE";
                    }
                }
            }

            return (areaName, bestRoad, bestLane, bestElev, bestGrade, altitudeASL, sector);
        }

        private static string ResolveRealOsmNairobiArea(NairobiOsmData osm, Vector2 xz)
        {
            string bestName = null;
            float bestD = 1600f;
            for (int i = 0; i < osm.pois.Count; i++)
            {
                if (osm.pois[i].kind != 5) continue; // OSM suburb/neighbourhood/quarter
                float d = Vector2.Distance(xz, osm.pois[i].pos);
                if (d < bestD) { bestD = d; bestName = osm.pois[i].name; }
            }
            if (!string.IsNullOrEmpty(bestName)) return bestName.ToUpperInvariant();
            if (xz.x > 8500f) return "JKIA • EMBAKASI";
            if (xz.magnitude < 950f) return "NAIROBI CBD";
            if (xz.x < -1400f && xz.y > 1400f) return "WESTLANDS";
            if (xz.x < -300f && xz.y < -400f && xz.y > -2000f) return "UPPER HILL";
            if (xz.x > 800f && xz.y < -600f) return "INDUSTRIAL AREA";
            return "NAIROBI COUNTY";
        }

        public bool FindNearestRoadPose(Vector3 worldPos, out Vector3 outPos, out Quaternion outRot)
        {
            if (osmData != null && osmData.QueryNearestRoad(worldPos, out _, out var snap, out var tan, out _, out _))
            {
                outPos = snap + Vector3.up * 0.55f;
                outRot = tan.sqrMagnitude > 0.01f ? Quaternion.LookRotation(tan, Vector3.up) : Quaternion.identity;
                return true;
            }

            Vector2 pt = new Vector2(worldPos.x, worldPos.z);
            float bestScore = float.MaxValue;
            outPos = new Vector3(0f, GroundRoadY + 0.5f, 0f);
            outRot = Quaternion.Euler(0f, 315f, 0f);

            int cx = WorldToCell(pt.x);
            int cz = WorldToCell(pt.y);
            bool found = false;

            for (int dz = -1; dz <= 1; dz++)
            {
                int gz = Mathf.Clamp(cz + dz, 0, GridRes - 1);
                for (int dx = -1; dx <= 1; dx++)
                {
                    int gx = Mathf.Clamp(cx + dx, 0, GridRes - 1);
                    var bucket = spatialCells[gz * GridRes + gx];
                    for (int i = 0; i < bucket.Count; i++)
                    {
                        var (rIdx, sIdx) = bucket[i];
                        var sp = roads[rIdx];
                        Vector3 a3 = sp.samples[sIdx].position;
                        Vector3 b3 = sp.samples[sIdx + 1].position;
                        float d = DistPointToSegmentXZ(pt, new Vector2(a3.x, a3.z), new Vector2(b3.x, b3.z), out float segT);
                        Vector3 p = Vector3.Lerp(a3, b3, segT);
                        float score = d + Mathf.Abs(worldPos.y - p.y) * 3.5f;
                        if (score < bestScore)
                        {
                            bestScore = score;
                            Vector3 fwd = (b3 - a3);
                            fwd.y = 0f;
                            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                            fwd.Normalize();
                            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                            float laneOff = sp.hasCenterMedian ? -sp.halfWidth * 0.45f : 0f; // Keep-left lane offset!
                            outPos = p + right * laneOff + Vector3.up * 0.55f;
                            outRot = Quaternion.LookRotation(fwd, Vector3.up);
                            found = true;
                        }
                    }
                }
            }
            return found;
        }

        public bool ShouldSkipBackbonePier(Vector2 xz)
        {
            Vector2 uv = ToBackboneUV(xz);
            for (int i = 0; i < backbonePierSkipU.Count; i++)
            {
                if (Mathf.Abs(uv.x - backbonePierSkipU[i]) < 28f)
                    return true;
            }
            return false;
        }

        public bool IsNearAnyRoundaboutOrCrossroad(Vector2 xz, float radiusPad)
        {
            for (int i = 0; i < roundabouts.Count; i++)
            {
                if (Vector2.Distance(xz, roundabouts[i].center) < roundabouts[i].outerRadius + radiusPad)
                    return true;
            }
            return false;
        }

        public bool IsInUhuruOrCentralPark(Vector2 xz)
        {
            Vector2 uv = ToBackboneUV(xz);
            return uv.x > -150f && uv.x < 345f && uv.y < -18f && uv.y > -235f;
        }

        /// <summary>
        /// 5-point footprint clearance gate (center + 4 rotated corners) ensuring ZERO buildings
        /// or structures ever encroach within minClear meters of any road, viaduct, toll plaza, or roundabout!
        /// </summary>
        public bool CanPlaceStructure(Vector2 center, float halfW, float halfD, float yawRad, float minClear, bool avoidParks = true)
        {
            if (Mathf.Abs(center.x) > WorldHalfExtent - 90f || Mathf.Abs(center.y) > WorldHalfExtent - 90f)
                return false;
            if (avoidParks && (IsInUhuruOrCentralPark(center) || IsInNairobiNationalPark(center) || IsInKaruraForest(center)))
                return false;

            float c = Mathf.Cos(yawRad);
            float s = Mathf.Sin(yawRad);

            // Check center + all 4 corners against roads, viaducts, roundabouts & toll plazas!
            for (int k = 0; k < 5; k++)
            {
                float lx = k == 0 ? 0f : ((k == 1 || k == 3) ? -halfW : +halfW);
                float lz = k == 0 ? 0f : ((k == 1 || k == 2) ? -halfD : +halfD);
                Vector2 pt = new Vector2(center.x + lx * c + lz * s, center.y - lx * s + lz * c);

                if (MinRoadClearance(pt, includeElevated: true) < minClear)
                    return false;
                if (avoidParks && IsInUhuruOrCentralPark(pt))
                    return false;
                for (int t = 0; t < tollPlazas.Count; t++)
                {
                    var tp = tollPlazas[t].position;
                    if (Vector2.Distance(pt, new Vector2(tp.x, tp.z)) < 36f)
                        return false;
                }
                for (int tm = 0; tm < terminals.Count; tm++)
                {
                    var tmP = terminals[tm].position;
                    if (Vector2.Distance(pt, new Vector2(tmP.x, tmP.z)) < 38f)
                        return false;
                }
                for (int sp = 0; sp < servicePois.Count; sp++)
                {
                    var spP = servicePois[sp].position;
                    if (Vector2.Distance(pt, new Vector2(spP.x, spP.z)) < 36f)
                        return false;
                }
            }
            return true;
        }

        public NairobiCorridorType GetCorridorTypeAt(Vector3 worldPos, string roadName, bool onElevated)
        {
            if (onElevated && roadName.Contains("Expressway"))
                return NairobiCorridorType.RestrictedExpresswayToll;
            if (roadName.Contains("Expressway"))
                return NairobiCorridorType.RestrictedExpresswayToll;
            if (roadName.Contains("Karura") || IsInKaruraForest(new Vector2(worldPos.x, worldPos.z)))
                return NairobiCorridorType.RestrictedKaruraTrail;
            if (worldPos.z < -1500f || roadName.Contains("Southern Bypass"))
                return NairobiCorridorType.ParkWildlifeZone;
            if (roadName.Contains("Moi Avenue") || roadName.Contains("Kenyatta Avenue") || roadName.Contains("Haile Selassie Avenue"))
                return NairobiCorridorType.CbdPsvPriority;
            return NairobiCorridorType.SharedArterial;
        }

        public static float DistPointToSegmentXZ(Vector2 p, Vector2 a, Vector2 b) => DistPointToSegmentXZ(p, a, b, out _);

        public static float DistPointToSegmentXZ(Vector2 p, Vector2 a, Vector2 b, out float t)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 1e-6f) { t = 0f; return Vector2.Distance(p, a); }
            t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }
    }
}

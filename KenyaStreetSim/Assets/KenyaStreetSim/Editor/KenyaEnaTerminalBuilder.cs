using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

#pragma warning disable IDE0130
namespace KenyaStreetSim.Editor
#pragma warning restore IDE0130
{
    /// <summary>
    /// Builds authentic, presentable, 100% OFF-ROAD ENA Coach Booking Offices, Parcel Depots &amp;
    /// ETS2-style Flagship Mega-Terminals across all 47 Kenyan towns (zero cramped kiosks, zero road overlap!).
    /// - 6 Flagship ETS2 Mega-Terminals (Nairobi Wakulima HQ, Mombasa Mwembe Tayari, Kisii Paramount,
    ///   Migori Main Stage, Kisumu Melona House, Busia Border Stage): spacious gated 40x84m concrete/cabro compound,
    ///   2-story terminal building with dedicated Ticketing Hall, Parcels &amp; Courier Office, covered Passenger Waiting Lounge
    ///   with real benches &amp; seated Kenyan passengers, 7 coach bays, 4 parked + 2 live animated departing/arriving sister
    ///   ENA Coach buses (= 6 sister ENA coaches!), and glowing NEON-GREEN player Bay 1.
    /// - All other 41 towns: clean 24x48m off-road ENA Coach Booking &amp; Parcel Office compound with real booking hall,
    ///   parcel room, covered waiting seating, parked sister bus (on regional hubs), and neon-green player Bay 1.
    /// </summary>
    public static class KenyaEnaTerminalBuilder
    {
        private const string EnaSisterCoachPath = "Assets/KenyaStreetSim/ImportedModels/OwnedFleet/ENA_Coach_Custom_001.glb";
        private const string FallbackCoachPath = "Assets/KenyaStreetSim/ImportedModels/OwnedFleet/Savanna_Express_Coach_2026.glb";

        public readonly struct OfficeInfo
        {
            public readonly string title;
            public readonly string address;
            public readonly bool isFlagship;
            public OfficeInfo(string title, string address, bool isFlagship = false)
            {
                this.title = title;
                this.address = address;
                this.isFlagship = isFlagship;
            }
        }

        // Verified real-world ENA Coach Kenya booking office locations
        private static readonly Dictionary<int, OfficeInfo> Offices = new()
        {
            [0]  = new("ENA COACH HQ — WAKULIMA HOUSE",    "KPCU BLDG • HAILE SELASSIE AVE, NAIROBI", true),
            [38] = new("ENA COACH — MWEMBE TAYARI",        "MAJENGO (OPP. KCB BANK), MOMBASA",        true),
            [9]  = new("ENA COACH — KISII TERMINAL",       "PARAMOUNT BLDG • TOWN CENTRE, KISII",     true),
            [13] = new("ENA COACH — MIGORI TERMINAL",      "MIGORI MAIN STAGE • A1 HIGHWAY",          true),
            [23] = new("ENA COACH — KISUMU TERMINAL",      "MELONA HOUSE • OGINGA ODINGA ST, KISUMU", true),
            [46] = new("ENA COACH — BUSIA TERMINAL",       "BUSIA MAIN STAGE • BUSIA–KISUMU RD",      true),

            [1]  = new("ENA COACH — THIKA OFFICE",         "THIKA MAIN STAGE • A2 SUPERHIGHWAY"),
            [2]  = new("ENA COACH — MAI MAHIU OFFICE",     "MAI MAHIU JUNCTION • B3/C88"),
            [3]  = new("ENA COACH — NAROK OFFICE",         "MARA POINT • B3 HIGHWAY, NAROK"),
            [4]  = new("ENA COACH — BOMET OFFICE",         "BOMET MAIN STAGE • B3"),
            [6]  = new("ENA COACH — SOTIK OFFICE",         "SOTIK STAGE • B3 HIGHLANDS"),
            [8]  = new("ENA COACH — KEROKA OFFICE",        "KEROKA MARKET STAGE • B3"),
            [11] = new("ENA COACH — RONGO OFFICE",         "RONGO MAIN STAGE • A1"),
            [12] = new("ENA COACH — AWENDO OFFICE",        "AWENDO STAGE • A1 HIGHWAY"),
            [17] = new("ENA COACH — HOMA BAY OFFICE",      "OPP. EASY COACH • HOMA BAY TOWN"),
            [20] = new("ENA COACH — SONDU OFFICE",         "SONDU MARKET STAGE • A1"),
            [22] = new("ENA COACH — AHERO OFFICE",         "AHERO JUNCTION • A1/B1"),
            [25] = new("ENA COACH — KAKAMEGA OFFICE",      "KOTECHA HOSTELS (OPP. NALA HOSP.)"),
            [26] = new("ENA COACH — WEBUYE OFFICE",        "WEBUYE STAGE • A1/A104"),
            [28] = new("ENA COACH — KITALE OFFICE",        "KITALE MAIN STAGE • A1"),
            [29] = new("ENA COACH — BUNGOMA OFFICE",       "ANTONIOS HOTEL BLDG • BUNGOMA"),
            [30] = new("ENA COACH — MALABA OFFICE",        "MALABA BORDER STAGE • A104"),
            [31] = new("ENA COACH — NAIVASHA OFFICE",      "NAIVASHA MAIN STAGE • A104"),
            [32] = new("ENA COACH — NAKURU OFFICE",        "KFA BUILDING (NEAR RUBIS) • NAKURU"),
            [34] = new("ENA COACH — KERICHO OFFICE",       "MWANANCHI BUILDING • KERICHO"),
            [35] = new("ENA COACH — ELDORET OFFICE",       "ELDORET MAIN TERMINAL • A104"),
            [36] = new("ENA COACH — MTITO ANDEI OFFICE",   "MTITO ANDEI STAGE • A109"),
            [37] = new("ENA COACH — VOI OFFICE",           "VOI TOWN STAGE • A109"),
            [40] = new("ENA COACH — MALINDI OFFICE",       "MALINDI MAIN STAGE • B8"),
        };

        public static bool IsFlagshipHub(int hubIndex) => Offices.TryGetValue(hubIndex, out var info) && info.isFlagship;

        public static OfficeInfo GetOfficeInfo(int hubIndex, string hubName)
        {
            if (Offices.TryGetValue(hubIndex, out var info)) return info;
            return new OfficeInfo($"ENA COACH — {hubName.ToUpperInvariant()}", $"{hubName.ToUpperInvariant()} BOOKING & PARCEL OFFICE");
        }

        private static GameObject cachedCoachPrefab;
        private static GameObject[] cachedSeatedPax;
        private static bool assetsLoaded;

        private static void EnsureAssets()
        {
            if (assetsLoaded) return;
            assetsLoaded = true;
            cachedCoachPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnaSisterCoachPath)
                             ?? AssetDatabase.LoadAssetAtPath<GameObject>(FallbackCoachPath);
            cachedSeatedPax = new GameObject[8];
            for (int i = 0; i < 8; i++)
                cachedSeatedPax[i] = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/KenyaStreetSim/Resources/RealHumans/Kenya_Pax_Seated_{i}.glb");
        }

        public static void ResetCache()
        {
            assetsLoaded = false;
            cachedCoachPrefab = null;
            cachedSeatedPax = null;
        }

        public static void BuildTerminalIntoStage(
            GameObject stageGo, BusStageZone zone, Transform depAnchor,
            KenyaNetworkData.TownHub hub, int hubIdx,
            Material matTarmac, Material matConcrete, Material matCabro, Material matPlaster,
            Material matGlass, Material matWhite, Material matSteel,
            System.Func<Transform, string, Vector3, float, int, KenyaPedestrianAI> spawnPedestrian,
            System.Action<Transform> tintLoaderVest)
        {
            EnsureAssets();
            var info = GetOfficeInfo(hubIdx, hub.name);
            bool flagship = info.isFlagship;
            zone.stageName = $"{info.title} ({hub.name})";

            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            var matEnaOrange = MakeMat("ENA_Term_Orange", urpLit, new Color(0.92f, 0.36f, 0.04f, 1f), 0.42f, 0.06f);
            var matEnaNavy   = MakeMat("ENA_Term_Navy",   urpLit, new Color(0.08f, 0.14f, 0.28f, 1f), 0.34f, 0.10f);
            var matWallCream = MakeMat("ENA_Term_Cream",  urpLit, new Color(0.93f, 0.91f, 0.87f, 1f), 0.18f, 0.00f);
            var matBenchWood = MakeMat("ENA_Term_Wood",   urpLit, new Color(0.42f, 0.26f, 0.14f, 1f), 0.26f, 0.02f);
            var matParcel    = MakeMat("ENA_Term_Parcel", urpLit, new Color(0.72f, 0.52f, 0.30f, 1f), 0.14f, 0.00f);
            var matDarkTrim  = MakeMat("ENA_Term_Dark",   urpLit, new Color(0.11f, 0.12f, 0.14f, 1f), 0.28f, 0.12f);
            var matNeonGreen = MakeMat("ENA_Term_NeonGreen", urpLit, new Color(0.08f, 1.00f, 0.38f, 1f), 0.65f, 0.05f, new Color(0.08f, 1.00f, 0.38f) * 2.4f);
            var matBayPad    = MakeMat("ENA_Term_BayPad", urpLit, new Color(0.18f, 0.22f, 0.20f, 1f), 0.24f, 0.02f);
            var matFenceWall = MakeMat("ENA_Term_Fence",  urpLit, new Color(0.76f, 0.74f, 0.70f, 1f), 0.18f, 0.02f);

            var root = stageGo.transform;

            if (flagship)
            {
                BuildFlagshipMegaTerminal(root, zone, depAnchor, hub, hubIdx, info,
                    matTarmac, matConcrete, matCabro, matPlaster, matGlass, matWhite, matSteel,
                    matEnaOrange, matEnaNavy, matWallCream, matBenchWood, matParcel, matDarkTrim, matNeonGreen, matBayPad, matFenceWall,
                    spawnPedestrian, tintLoaderVest);
            }
            else
            {
                BuildStandardBookingOffice(root, zone, depAnchor, hub, hubIdx, info,
                    matTarmac, matConcrete, matCabro, matPlaster, matGlass, matWhite, matSteel,
                    matEnaOrange, matEnaNavy, matWallCream, matBenchWood, matParcel, matDarkTrim, matNeonGreen, matBayPad, matFenceWall,
                    spawnPedestrian, tintLoaderVest);
            }
        }

        // =========================================================================
        // 1. FLAGSHIP ETS2-STYLE MEGA-TERMINAL (Nairobi, Mombasa, Kisii, Migori, Kisumu, Busia!)
        //    40m deep x 84m long gated yard (+X faces highway!), 2-story terminal building,
        //    6 sister ENA coaches (4 parked + 2 live departing/arriving shuttles!), neon-green Bay 1!
        // =========================================================================
        private static void BuildFlagshipMegaTerminal(
            Transform root, BusStageZone zone, Transform depAnchor,
            KenyaNetworkData.TownHub hub, int hubIdx, OfficeInfo info,
            Material matTarmac, Material matConcrete, Material matCabro, Material matPlaster,
            Material matGlass, Material matWhite, Material matSteel,
            Material matOrange, Material matNavy, Material matCream, Material matWood, Material matParcel,
            Material matDark, Material matNeonGreen, Material matBayPad, Material matFence,
            System.Func<Transform, string, Vector3, float, int, KenyaPedestrianAI> spawnPedestrian,
            System.Action<Transform> tintLoaderVest)
        {
            // Deep concrete foundation plinth anchoring the 40x84m compound into sloped Kenyan hills (zero floating!)
            Box("FoundationPlinth", root, new Vector3(-0.5f, -2.55f, 0f), new Vector3(41f, 5.1f, 86f), matFence, collider: false);
            // Solid drivable concrete/tarmac yard surface (top at localY = +0.10f)
            Box("YardDriveFloor", root, new Vector3(-0.5f, -0.08f, 0f), new Vector3(39f, 0.36f, 84f), matConcrete, collider: true);
            Box("DriveLaneAsphalt", root, new Vector3(11.0f, 0.11f, 0f), new Vector3(13.5f, 0.02f, 82f), matTarmac, collider: false);

            // Raised cabro boarding concourse platform along the terminal building
            Box("BoardingPlatform", root, new Vector3(-5.0f, 0.28f, 0f), new Vector3(6.2f, 0.38f, 68f), matCabro, collider: false);
            Box("PlatformYellowEdge", root, new Vector3(-1.95f, 0.48f, 0f), new Vector3(0.28f, 0.02f, 68f), matOrange, collider: false);

            // Presentable 2-Story ENA Coach Terminal Building (rear X = -13.5, L = 68m, H = 8.4m)
            Box("TerminalBody", root, new Vector3(-13.8f, 4.3f, 0f), new Vector3(11.4f, 8.4f, 68f), matPlaster ?? matCream, collider: true);
            Box("TerminalGlassGround", root, new Vector3(-8.02f, 2.2f, 0f), new Vector3(0.18f, 3.2f, 62f), matGlass, collider: false);
            Box("TerminalGlassUpper", root, new Vector3(-8.02f, 6.2f, 0f), new Vector3(0.18f, 2.6f, 62f), matGlass, collider: false);
            Box("TerminalBalconySlab", root, new Vector3(-7.6f, 4.25f, 0f), new Vector3(1.2f, 0.28f, 68.8f), matConcrete, collider: false);
            Box("TerminalFasciaOrange", root, new Vector3(-7.8f, 8.2f, 0f), new Vector3(12.2f, 1.45f, 69.2f), matOrange, collider: false);
            Box("TerminalFasciaNavy", root, new Vector3(-7.8f, 9.05f, 0f), new Vector3(12.4f, 0.45f, 69.4f), matNavy, collider: false);

            // Wide cantilevered passenger lounge canopy covering the boarding platform & waiting seats
            Box("CanopyRoof", root, new Vector3(-2.6f, 5.25f, 0f), new Vector3(11.5f, 0.34f, 70f), matCream, collider: false);
            Box("CanopyTrimOrange", root, new Vector3(3.15f, 5.25f, 0f), new Vector3(0.28f, 0.56f, 70.2f), matOrange, collider: false);
            for (int p = -3; p <= 3; p++)
                Cyl($"CanopyCol_{p}", root, new Vector3(2.4f, 2.65f, p * 10.6f), new Vector3(0.32f, 2.60f, 0.32f), matSteel);

            // Rooftop black Kentank water tanks
            for (int t = 0; t < 3; t++)
                Cyl($"Kentank_{t}", root, new Vector3(-15.5f, 9.65f, -18f + t * 2.4f), new Vector3(1.8f, 1.15f, 1.8f), matDark);

            // Hero signage: Real researched ENA Coach street address + 3 distinct dedicated wings!
            Sign("HeroSign", root, $"{info.title}\n<size=60%>{info.address}</size>", new Vector3(-1.6f, 8.2f, 0f), new Vector2(56f, 1.35f), 5.2f, Color.white, Quaternion.Euler(0f, -90f, 0f));
            Sign("CanopySign", root, $"{info.title}  •  BOOKING  •  PARCELS  •  VIP LOUNGE", new Vector3(3.38f, 5.25f, 0f), new Vector2(54f, 0.50f), 2.8f, Color.white, Quaternion.Euler(0f, -90f, 0f));
            // Wing 1: Ticketing & Booking Hall (z = +18)
            Box("TicketBoard", root, new Vector3(-7.88f, 4.0f, 18f), new Vector3(0.18f, 0.95f, 16f), matNavy, collider: false);
            Sign("TicketTxt", root, "TICKETING & BOOKING HALL\n<size=68%>M-PESA • SEAT RESERVATIONS</size>", new Vector3(-7.74f, 4.0f, 18f), new Vector2(15.5f, 0.88f), 2.3f, Color.white, Quaternion.Euler(0f, -90f, 0f));
            // Wing 2: Passenger Waiting Lounge (z = 0)
            Box("LoungeBoard", root, new Vector3(-7.88f, 4.0f, 0f), new Vector3(0.18f, 0.95f, 16f), matOrange, collider: false);
            Sign("LoungeTxt", root, "PASSENGER WAITING LOUNGE\n<size=68%>SEATING • DEPARTURES BOARD</size>", new Vector3(-7.74f, 4.0f, 0f), new Vector2(15.5f, 0.88f), 2.3f, Color.white, Quaternion.Euler(0f, -90f, 0f));
            // Wing 3: Parcels & Courier Office (z = -20)
            Box("ParcelBoard", root, new Vector3(-7.88f, 4.0f, -20f), new Vector3(0.18f, 0.95f, 16f), matNavy, collider: false);
            Sign("ParcelTxt", root, "PARCELS & COURIER OFFICE\n<size=68%>SEND & COLLECT • LOADING BAY</size>", new Vector3(-7.74f, 4.0f, -20f), new Vector2(15.5f, 0.88f), 2.3f, new Color(1f, 0.88f, 0.28f), Quaternion.Euler(0f, -90f, 0f));
            // Parcel loading dock stacked brown courier cartons
            for (int px = 0; px < 4; px++)
            {
                for (int py = 0; py < 2; py++)
                {
                    Box($"CourierBox_{px}_{py}", root, new Vector3(-6.4f + (px % 2) * 0.72f, 0.72f + py * 0.48f, -17.5f - (px / 2) * 0.85f),
                        new Vector3(0.62f, 0.44f, 0.56f), matParcel, collider: false);
                }
            }

            // Rows of real passenger waiting benches + seated Kenyan passengers under the covered lounge!
            for (int b = 0; b < 8; b++)
            {
                float bz = -10.5f + b * 3.8f;
                Box($"BenchSeat_{b}", root, new Vector3(-5.8f, 0.90f, bz), new Vector3(0.62f, 0.12f, 2.75f), matWood, collider: false);
                Box($"BenchBack_{b}", root, new Vector3(-6.1f, 1.24f, bz), new Vector3(0.10f, 0.58f, 2.75f), matWood, collider: false);
                Box($"BenchLegL_{b}", root, new Vector3(-5.8f, 0.68f, bz - 1.05f), new Vector3(0.55f, 0.42f, 0.10f), matDark, collider: false);
                Box($"BenchLegR_{b}", root, new Vector3(-5.8f, 0.68f, bz + 1.05f), new Vector3(0.55f, 0.42f, 0.10f), matDark, collider: false);
                if (b < 7)
                    SpawnSeatedPassenger(root, new Vector3(-5.65f, 0.96f, bz + ((b % 2 == 0) ? -0.55f : 0.55f)), 90f, hubIdx * 17 + b);
                if (b % 2 == 0)
                    SpawnSeatedPassenger(root, new Vector3(-5.65f, 0.96f, bz + 0.65f), 86f, hubIdx * 31 + b + 5);
            }

            // Perimeter gated security wall (rear, north, south, and front with wide 13m IN @ z=-30 & OUT @ z=+30 gates!)
            Box("WallNorth", root, new Vector3(-0.5f, 1.25f,  42.0f), new Vector3(40f, 2.3f, 0.55f), matFence, collider: true);
            Box("WallSouth", root, new Vector3(-0.5f, 1.25f, -42.0f), new Vector3(40f, 2.3f, 0.55f), matFence, collider: true);
            Box("WallFrontMid", root, new Vector3(18.6f, 1.25f, 0f), new Vector3(0.55f, 2.3f, 44f), matFence, collider: true);
            Box("WallFrontN", root, new Vector3(18.6f, 1.25f, 39.2f), new Vector3(0.55f, 2.3f, 5.6f), matFence, collider: true);
            Box("WallFrontS", root, new Vector3(18.6f, 1.25f, -39.2f), new Vector3(0.55f, 2.3f, 5.6f), matFence, collider: true);
            // Branded ENA Coach Gate Arches over IN (z=-30) and OUT (z=+30) entrances (6.6m high -> plenty of headroom!)
            BuildGateArch(root, "GateIN",  18.6f, -30f, "IN > ENA TERMINAL", matOrange, matSteel);
            BuildGateArch(root, "GateOUT", 18.6f,  30f, "OUT > EXIT",        matNavy,   matSteel);

            // Painted bay dividers for 4 parallel bays along the departure aisle (Bay 1 = player, Bays 2-4 = parked sister buses)
            // plus 1 extra parked sister bus in Bay 5, plus 2 live animated EnaTerminalBusShuttle buses (Bays 6-7) = 6 sister ENA coaches!
            float[] bayZs = { 21f, 3f, -14f, -30f };
            for (int b = 0; b < bayZs.Length; b++)
            {
                Box($"BayLine_{b}", root, new Vector3(2.2f, 0.12f, bayZs[b] - 8.2f), new Vector3(5.4f, 0.018f, 0.18f), matWhite, collider: false);
                Sign($"BayLbl_{b}", root, b == 0 ? "BAY 1\nYOUR SLOT" : $"BAY {b + 1}\nENA COACH",
                    new Vector3(-1.4f, 0.50f, bayZs[b]), new Vector2(3.6f, 1.2f), 2.1f, b == 0 ? new Color(0.10f, 1f, 0.42f) : Color.white, Quaternion.Euler(90f, -90f, 0f));
            }

            // PLAYER'S DEDICATED ETS2 GLOWING NEON-GREEN BAY 1 (x = 4.6, z = 19.0 — aligned straight toward the OUT gate @ z=+30!)
            Vector3 bay1 = new(5.4f, 0.12f, 19.0f);
            BuildNeonGreenPlayerBay(root, zone, depAnchor, bay1, halfW: 2.35f, halfL: 7.6f, matBayPad, matNeonGreen);

            // 4 Stationary Parked Sister ENA Coach Buses (Bays 2, 3, 4 & outer holding Bay 5)
            SpawnSisterEnaCoach(root, "SisterENA_Bay2", new Vector3(4.6f, 0.10f,   2.0f), 0f, addCollider: true);
            SpawnSisterEnaCoach(root, "SisterENA_Bay3", new Vector3(4.6f, 0.10f, -15.0f), 0f, addCollider: true);
            SpawnSisterEnaCoach(root, "SisterENA_Bay4", new Vector3(4.6f, 0.10f, -31.5f), 0f, addCollider: true);
            SpawnSisterEnaCoach(root, "SisterENA_Bay5", new Vector3(13.8f, 0.10f, -18.0f), 180f, addCollider: true);

            // 2 Live Animated Departing / Arriving Sister ENA Coach Buses in separated outer yard lanes (5.8m apart — zero mirror rubbing!)
            var shuttleA = SpawnSisterEnaCoach(root, "SisterENA_LiveShuttle_A", new Vector3(15.0f, 0.10f, -2.0f), 0f, addCollider: false);
            if (shuttleA != null)
            {
                var sh = shuttleA.AddComponent<EnaTerminalBusShuttle>();
                sh.localWaypoints = new[]
                {
                    new Vector3(15.0f, 0.10f, -2.0f),
                    new Vector3(15.0f, 0.10f, 22.0f),
                    new Vector3(15.6f, 0.10f, 28.0f),
                    new Vector3(15.0f, 0.10f,  4.0f),
                };
                sh.cruiseSpeedMs = 3.6f;
                sh.bayPauseSeconds = 11.0f;
                sh.phaseOffsetSeconds = 1.5f;
            }
            var shuttleB = SpawnSisterEnaCoach(root, "SisterENA_LiveShuttle_B", new Vector3(9.2f, 0.10f, -31.0f), 0f, addCollider: false);
            if (shuttleB != null)
            {
                var sh = shuttleB.AddComponent<EnaTerminalBusShuttle>();
                sh.localWaypoints = new[]
                {
                    new Vector3(9.2f, 0.10f, -30.5f),
                    new Vector3(9.2f, 0.10f, -10.0f),
                    new Vector3(9.2f, 0.10f,   8.0f),
                    new Vector3(9.2f, 0.10f, -18.0f),
                };
                sh.cruiseSpeedMs = 3.5f;
                sh.bayPauseSeconds = 12.0f;
                sh.phaseOffsetSeconds = 6.0f;
            }

            // Standing waiting commuters + hi-vis luggage/parcel loader beside Bay 1!
            WireCommutersAndLoader(root, zone, hubIdx, platformX: -3.2f, bayZ: 19.0f, count: 6, matParcel, spawnPedestrian, tintLoaderVest);

            // Wide flush 4-corner elevation-conforming IN & OUT slip-lanes connecting gates (x = 18.2, z = ±30) to the highway!
            BuildCustomTerminalSlipLane(root, "SlipLane_IN",  18.2f, 48.0f, -35.5f, -24.5f, matTarmac);
            BuildCustomTerminalSlipLane(root, "SlipLane_OUT", 18.2f, 48.0f,  24.5f,  35.5f, matTarmac);
        }

        // =========================================================================
        // 2. STANDARD OFF-ROAD ENA COACH BOOKING & PARCEL OFFICE (ALL OTHER 41 TOWNS!)
        //    24m deep x 48m long paved compound — real office, parcel room & waiting seats (NO tiny kiosks!)
        // =========================================================================
        private static void BuildStandardBookingOffice(
            Transform root, BusStageZone zone, Transform depAnchor,
            KenyaNetworkData.TownHub hub, int hubIdx, OfficeInfo info,
            Material matTarmac, Material matConcrete, Material matCabro, Material matPlaster,
            Material matGlass, Material matWhite, Material matSteel,
            Material matOrange, Material matNavy, Material matCream, Material matWood, Material matParcel,
            Material matDark, Material matNeonGreen, Material matBayPad, Material matFence,
            System.Func<Transform, string, Vector3, float, int, KenyaPedestrianAI> spawnPedestrian,
            System.Action<Transform> tintLoaderVest)
        {
            Box("FoundationPlinth", root, new Vector3(0f, -2.45f, 0f), new Vector3(25f, 4.9f, 50f), matFence, collider: false);
            Box("YardDriveFloor", root, new Vector3(0f, -0.08f, 0f), new Vector3(23.5f, 0.36f, 48f), matConcrete, collider: true);
            Box("BoardingPlatform", root, new Vector3(-3.0f, 0.28f, 0f), new Vector3(4.2f, 0.36f, 36f), matCabro, collider: false);
            Box("PlatformEdge", root, new Vector3(-0.95f, 0.47f, 0f), new Vector3(0.24f, 0.02f, 36f), matOrange, collider: false);

            // Real presentable Booking & Parcel Office Building (X = -8.4, W = 6.6m, L = 36m, H = 5.4m)
            Box("OfficeBody", root, new Vector3(-8.4f, 2.8f, 0f), new Vector3(6.6f, 5.4f, 36f), matPlaster ?? matCream, collider: true);
            Box("OfficeGlass", root, new Vector3(-5.02f, 2.0f, 0f), new Vector3(0.16f, 2.6f, 31f), matGlass, collider: false);
            Box("OfficeFasciaOrange", root, new Vector3(-8.2f, 5.35f, 0f), new Vector3(7.2f, 1.15f, 36.8f), matOrange, collider: false);
            Box("OfficeFasciaNavy", root, new Vector3(-8.2f, 6.02f, 0f), new Vector3(7.4f, 0.34f, 37.0f), matNavy, collider: false);
            Box("CanopyRoof", root, new Vector3(-1.4f, 4.15f, 0f), new Vector3(7.6f, 0.28f, 37f), matCream, collider: false);
            Box("CanopyTrim", root, new Vector3(2.38f, 4.15f, 0f), new Vector3(0.22f, 0.44f, 37.2f), matOrange, collider: false);
            for (int p = -2; p <= 2; p++)
                Cyl($"CanopyCol_{p}", root, new Vector3(1.85f, 2.10f, p * 8.2f), new Vector3(0.26f, 2.05f, 0.26f), matSteel);
            Cyl("Kentank_0", root, new Vector3(-9.4f, 6.6f, -10f), new Vector3(1.5f, 1.0f, 1.5f), matDark);

            // Real street/stage signage + Booking & Parcel sections
            Sign("OfficeSign", root, $"{info.title}\n<size=60%>{info.address}</size>", new Vector3(-4.5f, 5.35f, 0f), new Vector2(33f, 1.05f), 3.6f, Color.white, Quaternion.Euler(0f, -90f, 0f));
            Sign("BookTxt", root, "TICKETS & BOOKING  •  WAITING LOUNGE", new Vector3(-4.88f, 3.65f, 7.5f), new Vector2(14f, 0.65f), 1.9f, Color.white, Quaternion.Euler(0f, -90f, 0f));
            Sign("ParcelTxt", root, "PARCELS & COURIER OFFICE", new Vector3(-4.88f, 3.65f, -10.5f), new Vector2(12f, 0.65f), 1.9f, new Color(1f, 0.88f, 0.28f), Quaternion.Euler(0f, -90f, 0f));
            for (int px = 0; px < 3; px++)
                Box($"ParcelBox_{px}", root, new Vector3(-4.1f + (px % 2) * 0.6f, 0.70f + (px == 2 ? 0.45f : 0f), -10.5f), new Vector3(0.56f, 0.42f, 0.52f), matParcel, collider: false);

            // Real waiting benches & seated passengers
            for (int b = 0; b < 4; b++)
            {
                float bz = -4.0f + b * 4.2f;
                Box($"BenchSeat_{b}", root, new Vector3(-3.6f, 0.88f, bz), new Vector3(0.58f, 0.11f, 2.5f), matWood, collider: false);
                Box($"BenchBack_{b}", root, new Vector3(-3.88f, 1.20f, bz), new Vector3(0.10f, 0.52f, 2.5f), matWood, collider: false);
                if (b < 3)
                    SpawnSeatedPassenger(root, new Vector3(-3.45f, 0.94f, bz + ((b % 2 == 0) ? -0.45f : 0.45f)), 90f, hubIdx * 23 + b);
            }

            // Low perimeter curb walls + wide open IN/OUT yard gates
            Box("WallNorth", root, new Vector3(0f, 0.95f,  24.0f), new Vector3(24f, 1.7f, 0.45f), matFence, collider: true);
            Box("WallSouth", root, new Vector3(0f, 0.95f, -24.0f), new Vector3(24f, 1.7f, 0.45f), matFence, collider: true);
            Box("WallFrontMid", root, new Vector3(11.4f, 0.95f, 0f), new Vector3(0.45f, 1.7f, 20f), matFence, collider: true);

            // Player's glowing neon-green BAY 1 + parked sister ENA bus in BAY 2 on Regional Hubs / Major Cities
            Vector3 bay1 = new(5.4f, 0.12f, 8.5f);
            BuildNeonGreenPlayerBay(root, zone, depAnchor, bay1, halfW: 2.25f, halfL: 7.4f, matBayPad, matNeonGreen);
            if (hub.tier == KenyaNetworkData.TownTier.RegionalHub || hub.tier == KenyaNetworkData.TownTier.MajorCity)
            {
                SpawnSisterEnaCoach(root, "SisterENA_Bay2", new Vector3(4.8f, 0.10f, -11.0f), 0f, addCollider: true);
            }

            WireCommutersAndLoader(root, zone, hubIdx, platformX: -1.8f, bayZ: 8.5f, count: 4, matParcel, spawnPedestrian, tintLoaderVest);

            BuildCustomTerminalSlipLane(root, "SlipLane_IN",  11.2f, 38.0f, -22.0f, -11.5f, matTarmac);
            BuildCustomTerminalSlipLane(root, "SlipLane_OUT", 11.2f, 38.0f,  11.5f,  22.0f, matTarmac);
        }

        private static void BuildNeonGreenPlayerBay(
            Transform root, BusStageZone zone, Transform depAnchor, Vector3 center, float halfW, float halfL,
            Material matPad, Material matNeon)
        {
            var pad = Box("StageFloorPad", root, center, new Vector3(halfW * 2f + 0.5f, 0.025f, halfL * 2f + 0.8f), matPad, collider: false);
            zone.floorPadRenderer = pad.GetComponent<Renderer>();
            zone.assignedBayLocalCenter = new Vector3(center.x, 0f, center.z);

            var guides = new List<Renderer>(12);
            void AddGuide(string nm, Vector3 lp, Vector3 sc)
            {
                var g = Box(nm, root, lp, sc, matNeon, collider: false);
                guides.Add(g.GetComponent<Renderer>());
            }

            float yLine = center.y + 0.03f;
            // Full glowing neon-green perimeter lines (ETS2 style!)
            AddGuide("BayLineL", new(center.x - halfW, yLine, center.z), new(0.24f, 0.03f, halfL * 2f));
            AddGuide("BayLineR", new(center.x + halfW, yLine, center.z), new(0.24f, 0.03f, halfL * 2f));
            AddGuide("BayLineF", new(center.x, yLine, center.z + halfL), new(halfW * 2f + 0.24f, 0.03f, 0.24f));
            AddGuide("BayLineB", new(center.x, yLine, center.z - halfL), new(halfW * 2f + 0.24f, 0.03f, 0.24f));
            // 4 tall glowing neon-green corner marker bollards (zero colliders!)
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    AddGuide($"BayPost_{sx}_{sz}", new(center.x + sx * (halfW + 0.12f), center.y + 0.85f, center.z + sz * (halfL + 0.12f)), new(0.18f, 1.70f, 0.18f));
            zone.bayGuideRenderers = guides.ToArray();

            // Floating rotating ETS2 neon-green chevron diamond (shown strictly when this hub is the active route stop!)
            var beacon = Box("StageBeaconDiamond", root, new(center.x, center.y + 5.8f, center.z), new(1.15f, 1.15f, 1.15f), matNeon, collider: false);
            beacon.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
            zone.beaconVisual = beacon.transform;

            Sign("BayParkTxt", root, "BAY 1\nPARK HERE", new(center.x, yLine + 0.02f, center.z), new(halfW * 1.8f, 4.0f), 4.2f, new Color(0.14f, 1f, 0.46f), Quaternion.Euler(90f, 0f, 0f));

            depAnchor.localPosition = new Vector3(center.x, 0.30f, center.z);
            depAnchor.localRotation = Quaternion.identity;
        }

        private static GameObject SpawnSisterEnaCoach(Transform root, string name, Vector3 localPos, float localYaw, bool addCollider)
        {
            if (cachedCoachPrefab == null) return null;
            var holder = new GameObject(name);
            holder.transform.SetParent(root, false);
            holder.transform.localPosition = localPos;
            holder.transform.localRotation = Quaternion.Euler(0f, localYaw, 0f);

            // Instantiate unparented at world origin first so bounds are measured axis-aligned (immune to terminal yaw/slope!)
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(cachedCoachPrefab);
            inst.name = "CoachVisual";
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            inst.transform.localScale = Vector3.one;
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;

            // Normalize length to ~12.4m & seat wheels flush on yard surface (y = 0)
            var rends = inst.GetComponentsInChildren<Renderer>(true);
            Vector3 localOffset = Vector3.zero;
            Quaternion localRot = Quaternion.identity;
            Vector3 localScale = Vector3.one;
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                float maxHoriz = Mathf.Max(b.size.x, b.size.z);
                if (maxHoriz > 1.0f)
                {
                    localScale = Vector3.one * (12.4f / maxHoriz);
                    inst.transform.localScale = localScale;
                    if (b.size.x > b.size.z)
                    {
                        localRot = Quaternion.Euler(0f, 90f, 0f);
                        inst.transform.rotation = localRot;
                    }
                }
                b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                localOffset = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            }
            inst.transform.SetParent(holder.transform, false);
            inst.transform.localPosition = localOffset;
            inst.transform.localRotation = localRot;
            inst.transform.localScale = localScale;

            if (addCollider)
            {
                var bc = holder.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 1.85f, 0f);
                bc.size = new Vector3(2.55f, 3.6f, 12.2f);
            }
            return holder;
        }

        private static void SpawnSeatedPassenger(Transform root, Vector3 localPos, float localYaw, int seed)
        {
            if (cachedSeatedPax == null) return;
            var prefab = cachedSeatedPax[Mathf.Abs(seed) % cachedSeatedPax.Length];
            if (prefab == null) return;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = $"WaitingSeatedPax_{seed}";
            inst.transform.SetParent(root, false);
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = Quaternion.Euler(0f, localYaw, 0f);
            inst.transform.localScale = Vector3.one * 0.90f;
            inst.isStatic = true;
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        private static void WireCommutersAndLoader(
            Transform root, BusStageZone zone, int hubIdx, float platformX, float bayZ, int count,
            Material matParcel,
            System.Func<Transform, string, Vector3, float, int, KenyaPedestrianAI> spawnPedestrian,
            System.Action<Transform> tintLoaderVest)
        {
            if (spawnPedestrian == null) return;
            var list = new KenyaPedestrianAI[count];
            for (int c = 0; c < count; c++)
            {
                float zOff = Mathf.Lerp(-6.0f, 6.0f, count > 1 ? c / (float)(count - 1) : 0.5f);
                var ped = spawnPedestrian(root, $"StationPax_{hubIdx}_{c}", new Vector3(platformX, 0.47f, bayZ + zOff), 90f, hubIdx * 13 + c);
                ped.mode = KenyaPedestrianAI.BehaviorMode.BusStageWaiter;
                ped.stageIndex = hubIdx;
                list[c] = ped;
            }
            zone.waitingCommuters = list;

            var loader = spawnPedestrian(root, $"StationLoader_{hubIdx}", new Vector3(platformX + 0.55f, 0.47f, bayZ + 4.8f), 90f, hubIdx * 19 + 3);
            loader.mode = KenyaPedestrianAI.BehaviorMode.BusStageWaiter;
            zone.luggageHelper = loader.transform;
            tintLoaderVest?.Invoke(loader.transform);

            var pBox = Box($"BayParcel_{hubIdx}", root, new Vector3(platformX + 0.1f, 0.69f, bayZ + 3.9f), new Vector3(0.56f, 0.42f, 0.48f), matParcel, collider: false);
            zone.parcelProp = pBox.transform;
        }

        private static void BuildGateArch(Transform root, string name, float x, float z, string label, Material matBeam, Material matSteel)
        {
            var g = new GameObject(name).transform;
            g.SetParent(root, false);
            g.localPosition = new Vector3(x, 0f, z);
            Box("PostL", g, new(0f, 3.3f, -6.2f), new(0.55f, 6.6f, 0.55f), matSteel, collider: false);
            Box("PostR", g, new(0f, 3.3f,  6.2f), new(0.55f, 6.6f, 0.55f), matSteel, collider: false);
            Box("Beam",  g, new(0f, 6.2f,  0f),   new(0.65f, 1.1f, 13.0f), matBeam,  collider: false);
            Sign("TxtOut", g, label, new(0.38f, 6.2f, 0f), new(12f, 0.95f), 3.2f, Color.white, Quaternion.Euler(0f, -90f, 0f));
            Sign("TxtIn",  g, label, new(-0.38f, 6.2f, 0f), new(12f, 0.95f), 3.2f, Color.white, Quaternion.Euler(0f, 90f, 0f));
        }

        /// <summary>
        /// Builds an ETS2-style working ENA Coach Service &amp; Repair Garage compound (24x34m, +X faces highway):
        /// concrete bay pad, deep foundation plinth, industrial blue/orange workshop with twin roller shutters,
        /// glowing neon-cyan drive-in service pad, mechanic, flush slip-lanes, and <see cref="KenyaServiceGarageZone"/>.
        /// </summary>
        public static GameObject BuildServiceGarage(
            Transform parent, Vector3 pos, Quaternion rot, string townName,
            Material matTarmac, Material matConcrete, Material matWhite, Material matSteel)
        {
            var go = new GameObject($"EnaServiceGarage_{townName}");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            var root = go.transform;

            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            var matBlue    = MakeMat("ENA_Gar_Blue",    urpLit, new Color(0.08f, 0.28f, 0.56f, 1f), 0.36f, 0.14f);
            var matOrange  = MakeMat("ENA_Term_Orange", urpLit, new Color(0.92f, 0.36f, 0.04f, 1f), 0.42f, 0.06f);
            var matDark    = MakeMat("ENA_Term_Dark",   urpLit, new Color(0.14f, 0.16f, 0.19f, 1f), 0.30f, 0.20f);
            var matShutter = MakeMat("ENA_Gar_Shutter", urpLit, new Color(0.56f, 0.60f, 0.66f, 1f), 0.35f, 0.58f);
            var matCyan    = MakeMat("ENA_Gar_Cyan",    urpLit, new Color(0.12f, 0.72f, 1.00f, 1f), 0.65f, 0.05f, new Color(0.12f, 0.72f, 1.00f) * 2.2f);
            var matFence   = MakeMat("ENA_Term_Fence",  urpLit, new Color(0.76f, 0.74f, 0.70f, 1f), 0.18f, 0.02f);

            Box("FoundationPlinth", root, new(0f, -2.45f, 0f), new(25f, 4.9f, 36f), matFence, collider: false);
            Box("YardDriveFloor",   root, new(0f, -0.08f, 0f), new(24f, 0.36f, 34f), matConcrete, collider: true);
            Box("WorkshopBody",     root, new(-7.2f, 3.2f, 0f), new(9.2f, 6.2f, 26f), matWhite ?? matFence, collider: true);
            Box("WorkshopRoof",     root, new(-7.0f, 6.55f, 0f), new(10.0f, 0.55f, 27f), matBlue, collider: false);
            Box("WorkshopStripe",   root, new(-2.48f, 5.65f, 0f), new(0.28f, 0.95f, 26.4f), matOrange, collider: false);
            Box("WorkshopBayCanopy",root, new(0.4f, 5.10f, 0f), new(5.8f, 0.30f, 24f), matBlue, collider: false);
            // Twin coach-height roller garage shutters (4.6m tall)
            Box("ShutterBay1", root, new(-2.52f, 2.4f, -6.2f), new(0.18f, 4.6f, 5.2f), matShutter, collider: false);
            Box("ShutterBay2", root, new(-2.52f, 2.4f,  6.2f), new(0.18f, 4.6f, 5.2f), matShutter, collider: false);
            Box("ToolBench",   root, new(-1.8f, 0.60f,  0.0f), new(1.1f, 1.0f, 3.6f), matDark, collider: false);

            Sign("GarageSign", root, $"ENA SERVICE & REPAIR GARAGE\n<size=62%>{townName.ToUpperInvariant()}  •  24H MECHANIC  •  TIRES  •  DIAGNOSTICS</size>",
                new(-2.22f, 5.65f, 0f), new(25f, 0.92f), 3.1f, Color.white, Quaternion.Euler(0f, -90f, 0f));

            // Glowing ETS2 neon-cyan drive-in service bay box (x = 4.6, z = 0)
            var guides = new List<Renderer>(8);
            void G(string nm, Vector3 lp, Vector3 sc) { guides.Add(Box(nm, root, lp, sc, matCyan, collider: false).GetComponent<Renderer>()); }
            const float bx = 4.6f, hw = 2.35f, hl = 7.4f;
            G("SvcLineL", new(bx - hw, 0.14f, 0f), new(0.24f, 0.03f, hl * 2f));
            G("SvcLineR", new(bx + hw, 0.14f, 0f), new(0.24f, 0.03f, hl * 2f));
            G("SvcLineF", new(bx, 0.14f,  hl), new(hw * 2f + 0.24f, 0.03f, 0.24f));
            G("SvcLineB", new(bx, 0.14f, -hl), new(hw * 2f + 0.24f, 0.03f, 0.24f));
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    G($"SvcPost_{sx}_{sz}", new(bx + sx * (hw + 0.12f), 0.78f, sz * (hl + 0.12f)), new(0.18f, 1.45f, 0.18f));
            Sign("SvcPadTxt", root, "SERVICE BAY\nSTOP & [ENTER]", new(bx, 0.16f, 0f), new(4.4f, 4.0f), 3.6f, new Color(0.22f, 0.86f, 1f), Quaternion.Euler(90f, 0f, 0f));

            // Real standing mechanic beside the tool bench
            var mechPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/KenyaStreetSim/Resources/RealHumans/Kenya_Conductor_Makanga.glb");
            if (mechPrefab != null)
            {
                var m = (GameObject)PrefabUtility.InstantiatePrefab(mechPrefab);
                m.name = "GarageMechanic";
                m.transform.SetParent(root, false);
                m.transform.localPosition = new(-0.5f, 0.10f, 0.0f);
                m.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                m.transform.localScale = Vector3.one * 0.96f;
                foreach (var c in m.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (var r in m.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            }

            // Perimeter end walls + wide flush IN/OUT slip-lanes
            Box("WallN", root, new(0f, 0.9f,  17f), new(24f, 1.6f, 0.45f), matFence, collider: true);
            Box("WallS", root, new(0f, 0.9f, -17f), new(24f, 1.6f, 0.45f), matFence, collider: true);
            BuildCustomTerminalSlipLane(root, "SlipLane_IN",  11.4f, 38.0f, -16.0f, -5.5f, matTarmac);
            BuildCustomTerminalSlipLane(root, "SlipLane_OUT", 11.4f, 38.0f,   5.5f, 16.0f, matTarmac);

            var zone = go.AddComponent<KenyaServiceGarageZone>();
            zone.garageName = $"ENA GARAGE — {townName.ToUpperInvariant()}";
            zone.townName = townName.ToUpperInvariant();
            zone.bayLocalCenter = new Vector3(bx, 0f, 0f);
            zone.padRenderers = guides.ToArray();
            return go;
        }

        private static void BuildCustomTerminalSlipLane(Transform root, string name, float xIn, float xOut, float z0, float z1, Material matTarmac)
        {
            Vector3 inAW = root.TransformPoint(new Vector3(xIn, 0.09f, z0));
            Vector3 inBW = root.TransformPoint(new Vector3(xIn, 0.09f, z1));
            Vector3 outAW = root.TransformPoint(new Vector3(xOut, 0.02f, z0));
            Vector3 outBW = root.TransformPoint(new Vector3(xOut, 0.02f, z1));

            static Vector3 ClampOutside(Vector3 a, Vector3 b, float minE)
            {
                Vector2 a2 = new(a.x, a.z), b2 = new(b.x, b.z);
                if (KenyaNetworkData.DistanceToAnyTarmacEdge(a2) <= minE) return a;
                float totalD = Vector2.Distance(a2, b2);
                int coarse = Mathf.Clamp(Mathf.CeilToInt(totalD / 2.0f), 4, 32);
                float lo = 0f, hi = 1f;
                bool hitEdge = false;
                for (int s = 1; s <= coarse; s++)
                {
                    float t = s / (float)coarse;
                    if (KenyaNetworkData.DistanceToAnyTarmacEdge(Vector2.Lerp(a2, b2, t)) < minE)
                    {
                        lo = (s - 1) / (float)coarse;
                        hi = t;
                        hitEdge = true;
                        break;
                    }
                }
                if (!hitEdge) return b;
                for (int it = 0; it < 12; it++)
                {
                    float m = (lo + hi) * 0.5f;
                    if (KenyaNetworkData.DistanceToAnyTarmacEdge(Vector2.Lerp(a2, b2, m)) >= minE) lo = m; else hi = m;
                }
                return Vector3.Lerp(a, b, lo);
            }
            outAW = ClampOutside(inAW, outAW, 0.15f);
            outBW = ClampOutside(inBW, outBW, 0.15f);
            if (Vector2.Distance(new(inAW.x, inAW.z), new(outAW.x, outAW.z)) < 1.0f) return;
            outAW.y = KenyaNetworkData.GetElevationAt(outAW.x, outAW.z) + 0.02f;
            outBW.y = KenyaNetworkData.GetElevationAt(outBW.x, outBW.z) + 0.02f;

            Vector3 v0 = root.InverseTransformPoint(inAW);
            Vector3 v1 = root.InverseTransformPoint(inBW);
            Vector3 v2 = root.InverseTransformPoint(outBW);
            Vector3 v3 = root.InverseTransformPoint(outAW);
            var mesh = new Mesh { name = $"{root.name}_{name}_Mesh" };
            mesh.vertices = new[] { v0, v1, v2, v3 };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 2), new Vector2(2, 2), new Vector2(2, 0) };
            Vector3 c = Vector3.Cross(v1 - v0, v2 - v0);
            mesh.triangles = c.y >= 0f ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = matTarmac;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static GameObject Box(string name, Transform parent, Vector3 lp, Vector3 sc, Material mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localScale = sc;
            go.isStatic = true;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static void Cyl(string name, Transform parent, Vector3 lp, Vector3 sc, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localScale = sc;
            go.isStatic = true;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void Sign(string name, Transform parent, string txt, Vector3 lp, Vector2 sz, float fs, Color col, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = rot;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = txt;
            tmp.fontSize = fs;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = col;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = sz;
        }

        private static Material MakeMat(string name, Shader sh, Color col, float smooth, float metal, Color? emission = null)
        {
            string path = $"Assets/KenyaStreetSim/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emission.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value); }
            else { m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

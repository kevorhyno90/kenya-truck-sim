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
    /// Builds authentic real-Kenya unmistakable roadside geography, rivers, bridges, town identities
    /// (Kisii Town + Daraja Mbili + Gusii Stadium, Mombasa Elephant Tusks, Kericho Tea Factory,
    /// Narok Maasai Mara Arch, Mai Mahiu Travelers Chapel & Rift Viewpoint, Naivasha Flower Farms,
    /// SGR Madaraka Express Viaduct, Eldoret Home of Champions, Border Posts),
    /// 3 Seamless Nairobi Metropolitan City Gateways, and ETS2/BUSSID KeNHA highway signage
    /// (green distance gantries, 46 town welcome boards, automatic sharp-curve chevrons & steep climb warnings).
    /// </summary>
    public static class KenyaRealLandmarksAndSignageBuilder
    {
        public static void BuildAllRealKenyanLandmarksRiversAndSignage(Transform worldParent)
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            var root = new GameObject("Kenya_Real_Rivers_Landmarks_And_Signage").transform;
            root.SetParent(worldParent, false);

            Material matConcrete   = MakeMat("KRL_Concrete",    urpLit, new Color(0.76f, 0.75f, 0.72f), 0.24f, 0.05f);
            Material matSteel      = MakeMat("KRL_Steel",       urpLit, new Color(0.62f, 0.65f, 0.68f), 0.68f, 0.78f);
            Material matKenhaGreen = MakeMat("KRL_KeNHAGreen",  urpLit, new Color(0.05f, 0.36f, 0.16f), 0.36f, 0.08f);
            Material matKenhaBlue  = MakeMat("KRL_KeNHABlue",   urpLit, new Color(0.06f, 0.26f, 0.58f), 0.40f, 0.10f);
            Material matWarnYellow = MakeMat("KRL_WarnYellow",  urpLit, new Color(0.96f, 0.76f, 0.06f), 0.42f, 0.08f);
            Material matChevBlack  = MakeMat("KRL_ChevBlack",   urpLit, new Color(0.10f, 0.10f, 0.12f), 0.30f, 0.10f);
            Material matGold       = MakeMat("KRL_Gold",        urpLit, new Color(0.92f, 0.72f, 0.14f), 0.68f, 0.55f);
            Material matWhite      = MakeMat("KRL_IvoryWhite",  urpLit, new Color(0.95f, 0.94f, 0.90f), 0.44f, 0.05f);
            Material matRed        = MakeMat("KRL_KenyaRed",    urpLit, new Color(0.76f, 0.12f, 0.12f), 0.42f, 0.08f);
            Material matBrick      = MakeMat("KRL_ClockBrick",  urpLit, new Color(0.62f, 0.26f, 0.18f), 0.20f, 0.02f);
            Material matPitchGreen = MakeMat("KRL_PitchGreen",  urpLit, new Color(0.14f, 0.50f, 0.18f), 0.12f, 0.00f);
            Material matGlass      = MakeMat("KRL_Glass",       urpLit, new Color(0.18f, 0.38f, 0.54f), 0.92f, 0.35f);
            Material matPortalGlow = MakeMat("KRL_PortalGlow",  urpLit, new Color(0.05f, 0.75f, 1.00f), 0.85f, 0.10f, new Color(0.05f, 0.85f, 1.00f) * 2.2f);
            Material matFloodGlow  = MakeMat("KRL_FloodGlow",   urpLit, Color.white, 0.9f, 0f, new Color(1.0f, 0.96f, 0.86f) * 2.6f);

            BuildAll12KenyanRiverBridges(root, urpLit, matConcrete, matSteel, matKenhaBlue, matWarnYellow, matChevBlack);
            BuildSignatureRealKenyanTowns(root, matConcrete, matSteel, matKenhaGreen, matKenhaBlue, matGold, matWhite, matRed, matBrick, matPitchGreen, matGlass, matWarnYellow, matFloodGlow);
            BuildThreeNairobiCityGateways(root, matSteel, matKenhaBlue, matGold, matPortalGlow);
            BuildAll46TownWelcomeSigns(root, matKenhaGreen, matSteel);
            BuildRoundaboutDirectionalGantries(root, matKenhaGreen, matSteel);
            BuildAutomaticCurveChevronsAndClimbWarnings(root, matWarnYellow, matChevBlack, matSteel, matKenhaBlue);
        }

        // =========================================================================
        // 1. TWELVE ICONIC REAL KENYAN RIVERS & CONCRETE KeNHA BRIDGES!
        // =========================================================================
        private static void BuildAll12KenyanRiverBridges(
            Transform parent, Shader urpLit,
            Material matConcrete, Material matSteel, Material matBlue, Material matYellow, Material matBlack)
        {
            var rRoot = new GameObject("Kenya_12_Real_River_Bridges").transform;
            rRoot.SetParent(parent, false);

            for (int i = 0; i < KenyaNetworkData.RiverCrossings.Length; i++)
            {
                var rc = KenyaNetworkData.RiverCrossings[i];
                if (!KenyaNetworkData.GetRiverCrossingPose(i, out Vector3 c, out Vector3 fwd, out Vector3 rDir, out float hw))
                    continue;

                var brGo = new GameObject($"Bridge_{rc.id}").transform;
                brGo.SetParent(rRoot, false);
                brGo.SetPositionAndRotation(c, Quaternion.LookRotation(fwd, Vector3.up));

                float spanLen = rc.bridgeHalfLength * 2f;
                float edgeX = hw + 0.65f;

                // 1) Shimmering flowing river water ribbon tucked cleanly inside the carved -4.8m river gorge!
                var matWater = MakeMat($"KRL_Water_{rc.id}", urpLit, rc.waterColor, 0.94f, 0.14f);
                var water = Box("RiverWater", brGo, new Vector3(0f, -3.85f, 0f), new Vector3(140f, 0.18f, rc.riverHalfWidth * 2.15f), matWater);
                water.isStatic = true;

                // 2) Concrete bridge deck underside & cantilevered kerbs + reflective steel railings + solid colliders
                Box("BridgeUnderslab", brGo, new Vector3(0f, -0.42f, 0f), new Vector3((hw + 1.35f) * 2f, 0.72f, spanLen), matConcrete);

                for (int side = -1; side <= 1; side += 2)
                {
                    float sx = side * edgeX;
                    Box($"BridgeKerb_{side}", brGo, new Vector3(sx, 0.28f, 0f), new Vector3(0.75f, 0.56f, spanLen), matConcrete);
                    Box($"BridgeRailTop_{side}", brGo, new Vector3(sx, 1.08f, 0f), new Vector3(0.22f, 0.16f, spanLen), matSteel);
                    Box($"BridgeRailMid_{side}", brGo, new Vector3(sx, 0.76f, 0f), new Vector3(0.16f, 0.12f, spanLen), matSteel);

                    for (float z = -rc.bridgeHalfLength + 2f; z <= rc.bridgeHalfLength - 1.5f; z += 4.5f)
                        Box($"Post_{side}_{z:0}", brGo, new Vector3(sx, 0.68f, z), new Vector3(0.18f, 0.92f, 0.18f), matSteel);

                    // Solid bridge parapet safety collider so coach NEVER drives off into the river!
                    var pCol = new GameObject($"ParapetCol_{side}");
                    pCol.transform.SetParent(brGo, false);
                    pCol.transform.localPosition = new Vector3(sx, 0.85f, 0f);
                    var bc = pCol.AddComponent<BoxCollider>();
                    bc.size = new Vector3(0.75f, 1.70f, spanLen);

                    // Yellow & Black bridge-end hazard marker posts at both bridge entries
                    for (int end = -1; end <= 1; end += 2)
                    {
                        float ez = end * (rc.bridgeHalfLength + 0.4f);
                        Box($"EndHazY_{side}_{end}", brGo, new Vector3(sx, 0.82f, ez), new Vector3(0.32f, 1.25f, 0.12f), matYellow);
                        Box($"EndHazB_{side}_{end}", brGo, new Vector3(sx, 1.02f, ez + end * 0.04f), new Vector3(0.34f, 0.24f, 0.08f), matBlack);
                        Box($"EndHazB2_{side}_{end}", brGo, new Vector3(sx, 0.62f, ez + end * 0.04f), new Vector3(0.34f, 0.24f, 0.08f), matBlack);
                    }
                }

                // 3) Massive concrete bridge piers standing right inside the river water + end abutments!
                float[] pierZs = { -rc.bridgeHalfLength * 0.48f, rc.bridgeHalfLength * 0.48f };
                foreach (float pz in pierZs)
                {
                    for (float px = -hw * 0.72f; px <= hw * 0.75f; px += hw * 0.72f)
                        Cyl($"RiverPier_{pz:0}_{px:0}", brGo, new Vector3(px, -2.95f, pz), new Vector3(1.15f, 2.65f, 1.15f), matConcrete, Quaternion.identity);
                    Box($"PierCap_{pz:0}", brGo, new Vector3(0f, -0.92f, pz), new Vector3((hw + 1.0f) * 2f, 0.65f, 1.55f), matConcrete);
                }
                for (int end = -1; end <= 1; end += 2)
                    Box($"Abutment_{end}", brGo, new Vector3(0f, -2.4f, end * rc.bridgeHalfLength), new Vector3((hw + 2.2f) * 2f, 4.4f, 2.4f), matConcrete);

                // 4) Iconic Blue KeNHA River Name Signboards on BOTH approaches (readable 120m away!)
                for (int end = -1; end <= 1; end += 2)
                {
                    float signZ = end * (rc.bridgeHalfLength + 8.5f);
                    float signX = -end * (hw + 2.2f); // Left-hand traffic roadside facing oncoming driver!
                    Quaternion sRot = end < 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
                    var sGo = new GameObject($"RiverSign_{end}").transform;
                    sGo.SetParent(brGo, false);
                    sGo.localPosition = new Vector3(signX, 0f, signZ);
                    sGo.localRotation = sRot;

                    Cyl("PostL", sGo, new Vector3(-1.35f, 1.75f, 0f), new Vector3(0.12f, 1.75f, 0.12f), matSteel, Quaternion.identity);
                    Cyl("PostR", sGo, new Vector3( 1.35f, 1.75f, 0f), new Vector3(0.12f, 1.75f, 0.12f), matSteel, Quaternion.identity);
                    Box("Board", sGo, new Vector3(0f, 3.05f, 0f), new Vector3(4.2f, 1.25f, 0.12f), matBlue);
                    WorldSign("Label", sGo, $"{rc.riverName}\n{rc.highwayCode} BRIDGE", new Vector3(0f, 3.05f, -0.09f), new Vector2(4.0f, 1.15f), 2.5f, Color.white, Quaternion.identity);
                }
            }
        }

        // =========================================================================
        // 2. SIGNATURE REAL-LIFE KENYAN TOWNS (UNMISTAKABLE KISII, MOMBASA, KERICHO, NAROK, ETC.)
        // =========================================================================
        private static void BuildSignatureRealKenyanTowns(
            Transform parent,
            Material matConcrete, Material matSteel, Material matGreen, Material matBlue,
            Material matGold, Material matWhite, Material matRed, Material matBrick,
            Material matPitch, Material matGlass, Material matYellow, Material matFlood)
        {
            var tRoot = new GameObject("Kenya_Signature_Town_Landmarks").transform;
            tRoot.SetParent(parent, false);

            // A) KISII TOWN (Hub 9) — REAL GUSII CAPITAL IDENTITY!
            BuildAuthenticKisiiTownIdentity(tRoot, matConcrete, matSteel, matGreen, matBlue, matGold, matWhite, matRed, matBrick, matPitch, matGlass, matFlood);

            // B) MOMBASA CITY (Hub 38) — ICONIC MOI AVENUE CROSSING ELEPHANT TUSKS + PORT CRANES!
            BuildMombasaElephantTusksAndPort(tRoot, matWhite, matRed, matSteel, matGold);

            // C) ELDORET CITY (Hub 35) — "HOME OF CHAMPIONS" MONUMENTAL ARCH + KIPCHOGE STADIUM!
            BuildTownHeroArch(tRoot, 35, -72f, "ELDORET CITY", "HOME OF CHAMPIONS • ELEV 2,100m", matGold, matGreen, matSteel);
            BuildTownHeroArch(tRoot, 35,  72f, "ELDORET CITY", "HOME OF CHAMPIONS • A104", matGold, matGreen, matSteel);

            // D) KERICHO TOWN (Hub 34) — TEA CAPITAL ARCH + KETEPA/FINLAYS TEA FACTORY!
            BuildTownHeroArch(tRoot, 34, -58f, "KERICHO TOWN", "EMERALD TEA CAPITAL OF KENYA", matGreen, matGold, matSteel);
            BuildKerichoTeaFactory(tRoot, matWhite, matGreen, matSteel, matConcrete);

            // E) NAROK TOWN (Hub 3) — GATEWAY TO MAASAI MARA ARCH!
            BuildTownHeroArch(tRoot, 3, -64f, "NAROK TOWN", "GATEWAY TO MAASAI MARA", matRed, matGold, matSteel);
            BuildTownHeroArch(tRoot, 3,  64f, "NAROK TOWN", "MAASAI MARA CORRIDOR • B3", matRed, matGold, matSteel);

            // F) KISUMU CITY (Hub 23) — LAKESIDE ARCH & JUBILEE CLOCKTOWER!
            BuildTownHeroArch(tRoot, 23, -78f, "KISUMU CITY", "LAKE VICTORIA CAPITAL • KARIBU", matBlue, matGold, matSteel);
            BuildRoundaboutClocktower(tRoot, 6, "KISUMU CLOCKTOWER", matBrick, matWhite, matGold); // Kisumu_Lakeside_Rbt

            // G) NAKURU CITY (Hub 32) — GREAT RIFT CAPITAL ARCH!
            BuildTownHeroArch(tRoot, 32, -74f, "NAKURU CITY", "GREAT RIFT CAPITAL • LAKE NAKURU", matGreen, matYellow, matSteel);

            // H) MAI MAHIU (Hub 2) — ICONIC ITALIAN CATHOLIC CHURCH (TRAVELERS CHAPEL) & RIFT VIEWPOINT!
            BuildMaiMahiuTravelersChapelAndViewpoint(tRoot, matWhite, matRed, matConcrete, matSteel, matBlue);

            // I) NAIVASHA (Hub 31) — ICONIC WHITE FLOWER FARM GREENHOUSES!
            BuildNaivashaFlowerFarms(tRoot, matWhite, matSteel);

            // J) MTITO ANDEI / TSAVO (Hub 36/37) — PARALLEL SGR MADARAKA EXPRESS ELEVATED VIADUCT!
            BuildSgrMadarakaViaductSection(tRoot, matConcrete, matBlue, matSteel);

            // K) INTERNATIONAL ONE-STOP BORDER POSTS: MIGORI/SIRARE (TZ) & MALABA (UG)!
            BuildBorderPostArch(tRoot, 13, 38f, "KENYA - TANZANIA BORDER", "ISEBANIA / SIRARE ONE-STOP POST • A1", matGreen, matRed, matSteel);
            BuildBorderPostArch(tRoot, 30, 38f, "KENYA - UGANDA BORDER",   "MALABA ONE-STOP BORDER POST • A104",  matGreen, matRed, matSteel);
        }

        private static void BuildAuthenticKisiiTownIdentity(
            Transform parent,
            Material matConcrete, Material matSteel, Material matGreen, Material matBlue,
            Material matGold, Material matWhite, Material matRed, Material matBrick,
            Material matPitch, Material matGlass, Material matFlood)
        {
            var kRoot = new GameObject("Kisii_Authentic_Town_Identity").transform;
            kRoot.SetParent(parent, false);

            var kisii = KenyaNetworkData.Hubs[9];

            // 1) Monumental Kisii Town Welcome Arches on East (B3 Keroka/Daraja Mbili) & North/South (A1) approaches!
            BuildTownHeroArch(kRoot, 9, -68f, "KARIBU KISII TOWN", "GUSII HIGHLANDS • DARAJA MBILI • 1,700m", matGreen, matGold, matSteel);
            BuildTownHeroArch(kRoot, 9,  76f, "KISII TOWN • CBD",  "GUSII CAPITAL • A1 / B3 JUNCTION", matGreen, matGold, matSteel);

            // 2) Iconic Kisii Capital Roundabout Clocktower right inside Kisii_Junction_Rbt (index 3)!
            BuildRoundaboutClocktower(kRoot, 3, "CAPITAL RBT • KISII", matBrick, matWhite, matGold);

            // 3) GUSII STADIUM (green soccer pitch, concrete grandstands, 4 tall floodlight towers, scoreboard!)
            Vector2 stadBase = FindClearLandmarkPos(kisii.xz + new Vector2(-115f, -72f), 34f, 44f, 15f);
            float sy = KenyaNetworkData.GetElevationAt(stadBase);
            var stGo = new GameObject("Kisii_Gusii_Stadium").transform;
            stGo.SetParent(kRoot, false);
            stGo.SetPositionAndRotation(new Vector3(stadBase.x, sy, stadBase.y), Quaternion.Euler(0f, 18f, 0f));

            Box("Pitch", stGo, new Vector3(0f, 0.20f, 0f), new Vector3(44f, 0.4f, 64f), matPitch);
            Box("PitchLineMid", stGo, new Vector3(0f, 0.42f, 0f), new Vector3(43f, 0.04f, 0.4f), matWhite);
            Box("StandMain", stGo, new Vector3(-26f, 4.2f, 0f), new Vector3(9f, 8.4f, 58f), matConcrete);
            Box("StandRoof", stGo, new Vector3(-24.5f, 9.2f, 0f), new Vector3(13f, 0.6f, 60f), matGreen);
            Box("StandOpp",  stGo, new Vector3( 26f, 3.0f, 0f), new Vector3(7f, 6.0f, 54f), matConcrete);
            Box("WallNorth", stGo, new Vector3(0f, 2.2f,  34f), new Vector3(54f, 4.4f, 1.2f), matConcrete);
            Box("WallSouth", stGo, new Vector3(0f, 2.2f, -34f), new Vector3(54f, 4.4f, 1.2f), matConcrete);
            Box("Scoreboard", stGo, new Vector3(0f, 6.4f, 34f), new Vector3(18f, 3.2f, 0.6f), matBlue);
            WorldSign("StadSign", stGo, "GUSII STADIUM • KISII", new Vector3(0f, 6.4f, 33.6f), new Vector2(17f, 2.6f), 6.2f, Color.white, Quaternion.identity);
            WorldSign("StadSignBack", stGo, "GUSII STADIUM • KISII", new Vector3(0f, 6.4f, 34.4f), new Vector2(17f, 2.6f), 6.2f, Color.white, Quaternion.Euler(0f, 180f, 0f));
            for (int fx = -1; fx <= 1; fx += 2)
                for (int fz = -1; fz <= 1; fz += 2)
                {
                    Cyl($"FloodPole_{fx}_{fz}", stGo, new Vector3(fx * 28f, 10.5f, fz * 34f), new Vector3(0.45f, 10.5f, 0.45f), matSteel, Quaternion.identity);
                    Box($"FloodHead_{fx}_{fz}", stGo, new Vector3(fx * 27.4f, 21.0f, fz * 33.4f), new Vector3(2.8f, 1.4f, 0.5f), matFlood);
                }

            // 4) KISII COMMERCIAL LANDMARKS (Ouru Superstores, Naivas Kisii, KCB Kisii, Kisii University Gate!)
            (string title, Vector2 offset, Color bannerCol, float h)[] kisiiPlazas =
            {
                ("OURU SUPERSTORES • KISII", new Vector2( 58f,  46f), new Color(0.86f, 0.42f, 0.08f), 13.5f),
                ("KISII MAIN BUS PARK • ENA", new Vector2( 48f, -52f), new Color(0.08f, 0.34f, 0.68f),  7.5f),
                ("KISII UNIVERSITY • CAMPUS", new Vector2(-62f,  92f), new Color(0.08f, 0.42f, 0.22f), 11.5f),
                ("NAIVAS & KCB • KISII CBD",  new Vector2(-58f, -44f), new Color(0.10f, 0.50f, 0.22f), 15.0f),
            };
            for (int i = 0; i < kisiiPlazas.Length; i++)
            {
                var kp = kisiiPlazas[i];
                Vector2 p2 = FindClearLandmarkPos(kisii.xz + kp.offset, 14f, 14f, 0f);
                float py = KenyaNetworkData.GetElevationAt(p2);
                var bGo = new GameObject($"KisiiLandmark_{i}").transform;
                bGo.SetParent(kRoot, false);
                bGo.SetPositionAndRotation(new Vector3(p2.x, py, p2.y), Quaternion.Euler(0f, i * 28f, 0f));

                Box("Tower", bGo, new Vector3(0f, kp.h * 0.5f, 0f), new Vector3(18f, kp.h, 14f), matWhite);
                Box("GlassBand", bGo, new Vector3(0f, kp.h * 0.55f, 0f), new Vector3(18.3f, kp.h * 0.42f, 14.3f), matGlass);
                Box("Crown", bGo, new Vector3(0f, kp.h + 0.7f, 0f), new Vector3(18.6f, 1.4f, 14.6f), i % 2 == 0 ? matGreen : matBlue);
                WorldSign("SignF", bGo, kp.title, new Vector3(0f, kp.h + 0.7f, -7.45f), new Vector2(17.5f, 1.2f), 3.6f, Color.white, Quaternion.identity);
                WorldSign("SignB", bGo, kp.title, new Vector3(0f, kp.h + 0.7f,  7.45f), new Vector2(17.5f, 1.2f), 3.6f, Color.white, Quaternion.Euler(0f, 180f, 0f));
            }
        }

        private static void BuildMombasaElephantTusksAndPort(Transform parent, Material matWhite, Material matRed, Material matSteel, Material matGold)
        {
            var mba = KenyaNetworkData.Hubs[38];
            if (!KenyaNetworkData.SampleRoadAlongTown(mba.xz, mba.roadYawDeg, -45f, out Vector3 pt, out Vector3 fwd)) return;
            if (!KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(pt.x, pt.z), 30f)) return;

            var tuskGo = new GameObject("Mombasa_MoiAvenue_ElephantTusks").transform;
            tuskGo.SetParent(parent, false);
            tuskGo.SetPositionAndRotation(pt, Quaternion.LookRotation(fwd, Vector3.up));

            float hw = 11.4f;
            // Twin iconic crossing pairs of giant curved white aluminum Elephant Tusks arching 13.5m high over Mombasa Blvd!
            for (int pair = -1; pair <= 1; pair += 2)
            {
                float zOff = pair * 3.8f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float baseX = side * (hw + 1.4f);
                    Box($"Pedestal_{pair}_{side}", tuskGo, new Vector3(baseX, 0.9f, zOff), new Vector3(2.2f, 1.8f, 2.2f), matRed);
                    // 5 sculpted curved tusk segments rising from roadside pedestal and crossing cleanly at 12.2m center!
                    Vector3 prev = new Vector3(baseX, 1.6f, zOff);
                    for (int seg = 1; seg <= 6; seg++)
                    {
                        float t = seg / 6f;
                        float x = Mathf.Lerp(baseX, -side * 1.4f, Mathf.Pow(t, 0.92f));
                        float y = 1.6f + Mathf.Sin(t * Mathf.PI * 0.62f) * 11.6f;
                        Vector3 next = new Vector3(x, y, zOff);
                        Vector3 mid = (prev + next) * 0.5f;
                        Vector3 dir = next - prev;
                        float len = dir.magnitude;
                        float rad = Mathf.Lerp(0.85f, 0.24f, t);
                        var segObj = Box($"Tusk_{pair}_{side}_{seg}", tuskGo, mid, new Vector3(rad, rad * 1.15f, len + 0.22f), matWhite);
                        segObj.transform.localRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                        prev = next;
                    }
                }
            }
            Box("MbaBanner", tuskGo, new Vector3(0f, 8.6f, 0f), new Vector3(13.5f, 1.45f, 0.35f), matRed);
            WorldSign("MbaTxtF", tuskGo, "MOMBASA • MOI AVENUE TUSKS", new Vector3(0f, 8.6f, -0.22f), new Vector2(13f, 1.3f), 4.2f, Color.white, Quaternion.identity);
            WorldSign("MbaTxtB", tuskGo, "KARIBU PWANI • MOMBASA CITY", new Vector3(0f, 8.6f,  0.22f), new Vector2(13f, 1.3f), 4.2f, Color.white, Quaternion.Euler(0f, 180f, 0f));

            // Kilindini Port Red Container Gantry Cranes visible beside Mombasa coast!
            Vector2 cranePos = FindClearLandmarkPos(mba.xz + new Vector2(75f, -95f), 20f, 20f, 20f);
            float cy = KenyaNetworkData.GetElevationAt(cranePos);
            var portGo = new GameObject("Mombasa_Kilindini_PortCranes").transform;
            portGo.SetParent(parent, false);
            portGo.SetPositionAndRotation(new Vector3(cranePos.x, cy, cranePos.y), Quaternion.Euler(0f, 35f, 0f));
            for (int c = 0; c < 3; c++)
            {
                float cz = (c - 1) * 24f;
                Box($"CraneLegL_{c}", portGo, new Vector3(-4.5f, 12f, cz), new Vector3(1.2f, 24f, 1.2f), matRed);
                Box($"CraneLegR_{c}", portGo, new Vector3( 4.5f, 12f, cz), new Vector3(1.2f, 24f, 1.2f), matRed);
                Box($"CraneBoom_{c}", portGo, new Vector3( 5.0f, 22f, cz), new Vector3(28f, 1.8f, 2.2f), matRed);
                Box($"CraneCab_{c}",  portGo, new Vector3( 0f, 18f, cz), new Vector3(10f, 2.6f, 3.2f), matWhite);
            }
        }

        private static void BuildKerichoTeaFactory(Transform parent, Material matWhite, Material matGreen, Material matSteel, Material matConcrete)
        {
            var ker = KenyaNetworkData.Hubs[34];
            Vector2 p2 = FindClearLandmarkPos(ker.xz + new Vector2(72f, 54f), 22f, 16f, 0f);
            float y = KenyaNetworkData.GetElevationAt(p2);
            var go = new GameObject("Kericho_Tea_Factory").transform;
            go.SetParent(parent, false);
            go.SetPositionAndRotation(new Vector3(p2.x, y, p2.y), Quaternion.Euler(0f, -20f, 0f));

            Box("FactoryHall", go, new Vector3(0f, 4.5f, 0f), new Vector3(32f, 9f, 18f), matWhite);
            Box("FactoryRoof", go, new Vector3(0f, 9.4f, 0f), new Vector3(33.5f, 1.2f, 19.5f), matGreen);
            Cyl("BoilerStack", go, new Vector3(12f, 13f, -5f), new Vector3(1.6f, 13f, 1.6f), matSteel, Quaternion.identity);
            Box("SignBoard", go, new Vector3(0f, 7.2f, -9.2f), new Vector3(24f, 2.2f, 0.3f), matGreen);
            WorldSign("FacTxt", go, "KERICHO TEA FACTORY • KETEPA", new Vector3(0f, 7.2f, -9.45f), new Vector2(23f, 1.9f), 5.0f, Color.white, Quaternion.identity);
        }

        private static void BuildMaiMahiuTravelersChapelAndViewpoint(Transform parent, Material matWhite, Material matRed, Material matConcrete, Material matSteel, Material matBlue)
        {
            // Halfway down Mai Mahiu Escarpment on B3 (Highway 7, prog ~0.105): Rift Valley Viewpoint & Italian Travelers Chapel!
            var pts = KenyaNetworkData.SampleHighway(KenyaNetworkData.Highways[7], 10f);
            if (pts == null || pts.Count < 10) return;

            int vpIdx = Mathf.Clamp(Mathf.RoundToInt(pts.Count * 0.085f), 3, pts.Count - 4);
            Vector3 vpPt = pts[vpIdx];
            Vector3 vpFwd = (pts[vpIdx + 1] - pts[vpIdx - 1]); vpFwd.y = 0f; vpFwd.Normalize();
            Vector3 vpRight = Vector3.Cross(Vector3.up, vpFwd).normalized;
            Vector3 vpPos = vpPt + vpRight * 14.5f;
            if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(vpPos.x, vpPos.z)) > 2.2f)
            {
                vpPos.y = KenyaNetworkData.GetElevationAt(vpPos.x, vpPos.z);
                var vp = new GameObject("RiftValley_Viewpoint_MaiMahiu").transform;
                vp.SetParent(parent, false);
                vp.SetPositionAndRotation(vpPos, Quaternion.LookRotation(vpFwd, Vector3.up));
                Box("LookoutPad", vp, new Vector3(0f, 0.12f, 0f), new Vector3(6.5f, 0.25f, 22f), matConcrete);
                Box("LookoutWall", vp, new Vector3(3.1f, 0.65f, 0f), new Vector3(0.45f, 1.1f, 22f), matConcrete);
                Box("VpBoard", vp, new Vector3(2.8f, 2.4f, 0f), new Vector3(0.2f, 1.4f, 6.2f), matBlue);
                WorldSign("VpText", vp, "GREAT RIFT VALLEY VIEWPOINT\nMT. LONGONOT • ELEV 2,150m", new Vector3(2.62f, 2.4f, 0f), new Vector2(6.0f, 1.3f), 2.5f, Color.white, Quaternion.Euler(0f, 90f, 0f));
            }

            int chIdx = Mathf.Clamp(Mathf.RoundToInt(pts.Count * 0.135f), 3, pts.Count - 4);
            Vector3 chPt = pts[chIdx];
            Vector3 chFwd = (pts[chIdx + 1] - pts[chIdx - 1]); chFwd.y = 0f; chFwd.Normalize();
            Vector3 chRight = Vector3.Cross(Vector3.up, chFwd).normalized;
            Vector3 chPos = chPt - chRight * 16.5f;
            if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(chPos.x, chPos.z)) > 3.0f)
            {
                chPos.y = KenyaNetworkData.GetElevationAt(chPos.x, chPos.z);
                var ch = new GameObject("MaiMahiu_Italian_Travelers_Chapel").transform;
                ch.SetParent(parent, false);
                ch.SetPositionAndRotation(chPos, Quaternion.LookRotation(chFwd, Vector3.up));
                Box("ChapelBody", ch, new Vector3(0f, 2.1f, 0f), new Vector3(5.2f, 4.2f, 7.6f), matWhite);
                Box("ChapelRoofL", ch, new Vector3(-1.45f, 4.7f, 0f), new Vector3(3.4f, 0.25f, 8.2f), matRed, Quaternion.Euler(0f, 0f, 26f));
                Box("ChapelRoofR", ch, new Vector3( 1.45f, 4.7f, 0f), new Vector3(3.4f, 0.25f, 8.2f), matRed, Quaternion.Euler(0f, 0f, -26f));
                Box("CrossV", ch, new Vector3(0f, 6.1f, 3.6f), new Vector3(0.18f, 1.4f, 0.18f), matWhite);
                Box("CrossH", ch, new Vector3(0f, 6.35f, 3.6f), new Vector3(0.85f, 0.18f, 0.18f), matWhite);
                WorldSign("ChapelSign", ch, "ITALIAN CATHOLIC CHURCH\nMAI MAHIU (1942)", new Vector3(2.72f, 2.8f, 0f), new Vector2(5.2f, 1.2f), 2.1f, Color.white, Quaternion.Euler(0f, -90f, 0f));
            }
        }

        private static void BuildNaivashaFlowerFarms(Transform parent, Material matWhite, Material matSteel)
        {
            var naiv = KenyaNetworkData.Hubs[31];
            var fRoot = new GameObject("Naivasha_FlowerFarm_Greenhouses").transform;
            fRoot.SetParent(parent, false);

            Vector2 cluster = FindClearLandmarkPos(naiv.xz + new Vector2(-95f, -55f), 32f, 32f, 0f);
            float fy = KenyaNetworkData.GetElevationAt(cluster);
            fRoot.SetPositionAndRotation(new Vector3(cluster.x, fy, cluster.y), Quaternion.Euler(0f, -15f, 0f));
            for (int r = 0; r < 4; r++)
            {
                float x = (r - 1.5f) * 11.5f;
                Box($"Greenhouse_{r}", fRoot, new Vector3(x, 1.8f, 0f), new Vector3(9.0f, 3.6f, 46f), matWhite);
                Cyl($"GreenhouseRoof_{r}", fRoot, new Vector3(x, 3.6f, 0f), new Vector3(9.0f, 23f, 2.6f), matWhite, Quaternion.Euler(90f, 0f, 0f));
            }
        }

        private static void BuildSgrMadarakaViaductSection(Transform parent, Material matConcrete, Material matBlue, Material matSteel)
        {
            // Parallel SGR Madaraka Express elevated railway viaduct running alongside A109 near Mtito Andei / Voi!
            var pts = KenyaNetworkData.SampleHighway(KenyaNetworkData.Highways[14], 24f);
            if (pts == null || pts.Count < 25) return;
            var sgrRoot = new GameObject("SGR_Madaraka_Express_Viaduct").transform;
            sgrRoot.SetParent(parent, false);

            int i0 = Mathf.Clamp(Mathf.RoundToInt(pts.Count * 0.30f), 4, pts.Count - 16);
            int i1 = Mathf.Min(pts.Count - 4, i0 + 18);
            for (int i = i0; i < i1; i++)
            {
                Vector3 pA = pts[i];
                Vector3 pB = pts[i + 1];
                Vector3 seg = pB - pA;
                Vector3 flat = new Vector3(seg.x, 0f, seg.z);
                if (flat.sqrMagnitude < 1f) continue;
                Vector3 right = Vector3.Cross(Vector3.up, flat.normalized).normalized;
                Vector3 mid = (pA + pB) * 0.5f - right * 46f;
                if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(mid.x, mid.z)) < 22f) continue;
                mid.y = KenyaNetworkData.GetElevationAt(mid.x, mid.z);

                var span = new GameObject($"SGR_Span_{i}").transform;
                span.SetParent(sgrRoot, false);
                span.SetPositionAndRotation(mid, Quaternion.LookRotation(flat.normalized, Vector3.up));
                float len = flat.magnitude + 0.6f;
                Box("Deck", span, new Vector3(0f, 7.6f, 0f), new Vector3(6.2f, 1.35f, len), matConcrete);
                Box("Pier", span, new Vector3(0f, 3.6f, 0f), new Vector3(2.4f, 7.4f, 2.2f), matConcrete);
                if (i == i0 + 6)
                {
                    Box("SgrSign", span, new Vector3(3.2f, 8.8f, 0f), new Vector3(0.25f, 1.6f, 14f), matBlue);
                    WorldSign("SgrTxt", span, "SGR MADARAKA EXPRESS • KENYA", new Vector3(3.4f, 8.8f, 0f), new Vector2(13.5f, 1.4f), 4.0f, Color.white, Quaternion.Euler(0f, -90f, 0f));
                }
            }
        }

        private static void BuildRoundaboutClocktower(Transform parent, int rbtIndex, string label, Material matBrick, Material matWhite, Material matGold)
        {
            if (rbtIndex < 0 || rbtIndex >= KenyaNetworkData.Roundabouts.Length) return;
            var rb = KenyaNetworkData.Roundabouts[rbtIndex];
            float y = KenyaNetworkData.GetElevationAt(rb.center);
            var ct = new GameObject($"Clocktower_{rb.name}").transform;
            ct.SetParent(parent, false);
            ct.position = new Vector3(rb.center.x, y + 0.35f, rb.center.y);

            Box("Base", ct, new Vector3(0f, 1.1f, 0f), new Vector3(4.6f, 2.2f, 4.6f), matWhite);
            Box("Shaft", ct, new Vector3(0f, 6.2f, 0f), new Vector3(3.0f, 8.2f, 3.0f), matBrick);
            Box("ClockBox", ct, new Vector3(0f, 11.4f, 0f), new Vector3(3.4f, 2.6f, 3.4f), matWhite);
            Box("Spire", ct, new Vector3(0f, 14.2f, 0f), new Vector3(1.2f, 3.2f, 1.2f), matGold);
            for (int f = 0; f < 4; f++)
            {
                Quaternion rot = Quaternion.Euler(0f, f * 90f, 0f);
                Vector3 dir = rot * Vector3.back;
                WorldSign($"Face_{f}", ct, label, dir * 1.76f + new Vector3(0f, 11.4f, 0f), new Vector2(3.1f, 1.2f), 2.2f, Color.black, rot);
            }
        }

        private static void BuildTownHeroArch(Transform parent, int hubIndex, float arcOffset, string title, string subtitle, Material matPrimary, Material matAccent, Material matSteel)
        {
            if (hubIndex < 0 || hubIndex >= KenyaNetworkData.Hubs.Length) return;
            var hub = KenyaNetworkData.Hubs[hubIndex];
            if (!KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, arcOffset, out Vector3 pt, out Vector3 fwd)) return;
            if (!KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(pt.x, pt.z), 28f)) return;

            float hw = KenyaNetworkData.IsInsideMajorCityCorridor(new Vector2(pt.x, pt.z)) ? 11.4f : 9.8f;
            var arch = new GameObject($"TownArch_{hub.name}_{arcOffset:0}").transform;
            arch.SetParent(parent, false);
            arch.SetPositionAndRotation(pt, Quaternion.LookRotation(fwd, Vector3.up));

            float colX = hw + 2.1f;
            float deckY = 7.4f; // > 3.2m spare headroom over a 4.1m coach!
            Box("ColL", arch, new Vector3(-colX, deckY * 0.5f, 0f), new Vector3(0.95f, deckY, 0.95f), matSteel);
            Box("ColR", arch, new Vector3( colX, deckY * 0.5f, 0f), new Vector3(0.95f, deckY, 0.95f), matSteel);
            Box("Beam", arch, new Vector3(0f, deckY + 0.85f, 0f), new Vector3(colX * 2f + 1.2f, 2.2f, 0.55f), matPrimary);
            Box("Trim", arch, new Vector3(0f, deckY + 2.08f, 0f), new Vector3(colX * 2f + 1.4f, 0.34f, 0.65f), matAccent);
            WorldSign("TxtF", arch, $"{title}\n<size=68%>{subtitle}</size>", new Vector3(0f, deckY + 0.85f, -0.32f), new Vector2(colX * 1.85f, 2.0f), 5.6f, Color.white, Quaternion.identity);
            WorldSign("TxtB", arch, $"{title}\n<size=68%>{subtitle}</size>", new Vector3(0f, deckY + 0.85f,  0.32f), new Vector2(colX * 1.85f, 2.0f), 5.6f, Color.white, Quaternion.Euler(0f, 180f, 0f));
        }

        private static void BuildBorderPostArch(Transform parent, int hubIndex, float arcOffset, string title, string sub, Material matGreen, Material matRed, Material matSteel)
        {
            BuildTownHeroArch(parent, hubIndex, arcOffset, title, sub, matRed, matGreen, matSteel);
        }

        // =========================================================================
        // 3. THREE SEAMLESS NAIROBI METROPOLITAN CITY GATEWAYS (KENYA -> 1:1 OSM NAIROBI!)
        // =========================================================================
        private static void BuildThreeNairobiCityGateways(Transform parent, Material matSteel, Material matBlue, Material matGold, Material matGlow)
        {
            var gwRoot = new GameObject("Kenya_Nairobi_FullMap_Gateways").transform;
            gwRoot.SetParent(parent, false);

            for (int i = 0; i < KenyaNetworkData.NairobiGateways.Length; i++)
            {
                var gw = KenyaNetworkData.NairobiGateways[i];
                if (!KenyaNetworkData.GetNairobiGatewayPose(i, out Vector3 pt, out Vector3 fwd, out float hw)) continue;

                var arch = new GameObject($"GatewayArch_{gw.id}").transform;
                arch.SetParent(gwRoot, false);
                arch.SetPositionAndRotation(pt, Quaternion.LookRotation(fwd, Vector3.up));

                float colX = hw + 2.4f;
                float deckY = 7.6f;
                Box("ColL", arch, new Vector3(-colX, deckY * 0.5f, 0f), new Vector3(1.1f, deckY, 1.1f), matSteel);
                Box("ColR", arch, new Vector3( colX, deckY * 0.5f, 0f), new Vector3(1.1f, deckY, 1.1f), matSteel);
                Box("Header", arch, new Vector3(0f, deckY + 1.0f, 0f), new Vector3(colX * 2f + 1.6f, 2.5f, 0.7f), matBlue);
                Box("GlowStrip", arch, new Vector3(0f, deckY - 0.30f, 0f), new Vector3(colX * 2f + 1.4f, 0.24f, 0.76f), matGlow);
                Box("GoldCap", arch, new Vector3(0f, deckY + 2.38f, 0f), new Vector3(colX * 2f + 1.8f, 0.32f, 0.78f), matGold);
                string txt = $"{gw.title}\n<size=66%>PRESS [ENTER] TO ENTER FULL 1:1 REAL NAIROBI CITY MAP</size>";
                WorldSign("GwTxtF", arch, txt, new Vector3(0f, deckY + 1.0f, -0.40f), new Vector2(colX * 1.9f, 2.2f), 5.0f, Color.white, Quaternion.identity);
                WorldSign("GwTxtB", arch, txt, new Vector3(0f, deckY + 1.0f,  0.40f), new Vector2(colX * 1.9f, 2.2f), 5.0f, Color.white, Quaternion.Euler(0f, 180f, 0f));
            }
        }

        // =========================================================================
        // 4. ALL 46 KENYAN TOWN WELCOME SIGNBOARDS (BUSSID / ETS2 ROADSIDE LABELING!)
        // =========================================================================
        private static void BuildAll46TownWelcomeSigns(Transform parent, Material matGreen, Material matSteel)
        {
            var sRoot = new GameObject("Kenya_46_Town_Welcome_Signs").transform;
            sRoot.SetParent(parent, false);

            for (int h = 0; h < KenyaNetworkData.Hubs.Length; h++)
            {
                var hub = KenyaNetworkData.Hubs[h];
                int altM = KenyaNetworkData.GetRealWorldAltitudeMeters(hub.xz);
                float[] offsets = { -84f, 84f };
                foreach (float off in offsets)
                {
                    if (!KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, off, out Vector3 pt, out Vector3 fwd)) continue;
                    if (!KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(pt.x, pt.z), 26f)) continue;

                    Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                    float hw = KenyaNetworkData.IsInsideMajorCityCorridor(new Vector2(pt.x, pt.z)) ? 11.0f : 8.5f;
                    float side = off < 0f ? -1f : 1f; // Left roadside facing entering traffic!
                    Vector3 sp = pt + right * (side * (hw + 2.6f));
                    if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(sp.x, sp.z)) < 1.3f) continue;
                    sp.y = KenyaNetworkData.GetElevationAt(sp.x, sp.z);

                    var sign = new GameObject($"Welcome_{hub.name}_{off:0}").transform;
                    sign.SetParent(sRoot, false);
                    Quaternion rot = Quaternion.LookRotation(off < 0f ? fwd : -fwd, Vector3.up);
                    sign.SetPositionAndRotation(sp, rot);

                    Cyl("PostL", sign, new Vector3(-1.4f, 1.75f, 0f), new Vector3(0.11f, 1.75f, 0.11f), matSteel, Quaternion.identity);
                    Cyl("PostR", sign, new Vector3( 1.4f, 1.75f, 0f), new Vector3(0.11f, 1.75f, 0.11f), matSteel, Quaternion.identity);
                    Box("Plate", sign, new Vector3(0f, 3.15f, 0f), new Vector3(4.5f, 1.45f, 0.12f), matGreen);
                    WorldSign("Txt", sign, $"KARIBU {hub.name.ToUpperInvariant()}\n<size=68%>ELEV {altM}m • DRIVE SAFELY</size>",
                        new Vector3(0f, 3.15f, -0.09f), new Vector2(4.3f, 1.3f), 2.55f, Color.white, Quaternion.identity);
                }
            }
        }

        // =========================================================================
        // 5. GREEN KeNHA OVERHEAD DIRECTIONAL GANTRIES BEFORE MAJOR ROUNDABOUTS!
        // =========================================================================
        private static void BuildRoundaboutDirectionalGantries(Transform parent, Material matGreen, Material matSteel)
        {
            var gRoot = new GameObject("Kenya_KeNHA_Directional_Gantries").transform;
            gRoot.SetParent(parent, false);

            (int hIdx, float prog, string line1, string line2)[] gantries =
            {
                ( 7, 0.045f, "B3  MAI MAHIU 42 KM  |  NAROK 142 KM",          "KISII 305 KM  |  STEEP ESCARPMENT AHEAD"),
                ( 7, 0.895f, "B3  KISII TOWN 6 KM  |  DARAJA MBILI",          "A1  MIGORI 65 KM  |  KISUMU 112 KM"),
                ( 4, 0.120f, "A1  OYUGIS 22 KM  |  SONDU 48 KM",              "KISUMU CITY 108 KM  |  ESCARPMENT AHEAD"),
                (12, 0.100f, "A104  NAIVASHA 88 KM  |  NAKURU 156 KM",        "ELDORET 310 KM  |  MALABA 435 KM"),
                (12, 0.620f, "A104  SALGAA CLIMBING LANE  |  TOTAL 24 KM",    "B1 KERICHO 65 KM  |  A104 ELDORET 145 KM"),
                (10, 0.420f, "B1  KERICHO TEA CAPITAL  |  TOTAL 42 KM",       "AHERO / KISUMU 84 KM  |  KAPLONG 38 KM"),
                (14, 0.100f, "A109  MTITO ANDEI 232 KM  |  VOI 328 KM",       "MOMBASA CITY 482 KM  |  TSAVO PARK"),
                (14, 0.680f, "A109  MOMBASA CITY 22 KM  |  MOI AVE TUSKS",    "B8  NYALI  |  KILIFI  |  MALINDI 118 KM"),
                ( 0, 0.340f, "A2  THIKA SUPERHIGHWAY  |  THIKA 42 KM",        "NAIROBI CBD  |  EXPRESSWAY ACCESS"),
                ( 1, 0.140f, "A1  SUNEKA  |  RONGO 28 KM  |  MIGORI 64 KM",   "C19 HOMA BAY 58 KM  |  SIRARE BORDER"),
            };

            for (int i = 0; i < gantries.Length; i++)
            {
                var g = gantries[i];
                var pts = KenyaNetworkData.SampleHighway(KenyaNetworkData.Highways[g.hIdx], 10f);
                if (pts == null || pts.Count < 8) continue;
                int idx = Mathf.Clamp(Mathf.RoundToInt(g.prog * (pts.Count - 1)), 2, pts.Count - 3);
                Vector3 pt = pts[idx];
                if (!KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(pt.x, pt.z), 36f)) continue;
                Vector3 fwd = pts[idx + 1] - pts[idx - 1]; fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) continue;
                fwd.Normalize();
                float hw = KenyaNetworkData.GetRoadHalfWidthAt(KenyaNetworkData.Highways[g.hIdx], new Vector2(pt.x, pt.z));

                var go = new GameObject($"KeNHA_Gantry_{i}").transform;
                go.SetParent(gRoot, false);
                go.SetPositionAndRotation(pt, Quaternion.LookRotation(fwd, Vector3.up));

                float colX = hw + 2.2f;
                float deckY = 7.3f;
                Box("LegL", go, new Vector3(-colX, deckY * 0.5f, 0f), new Vector3(0.55f, deckY, 0.55f), matSteel);
                Box("LegR", go, new Vector3( colX, deckY * 0.5f, 0f), new Vector3(0.55f, deckY, 0.55f), matSteel);
                Box("Truss", go, new Vector3(0f, deckY + 0.1f, 0f), new Vector3(colX * 2f + 0.6f, 0.38f, 0.38f), matSteel);
                Box("SignBoard", go, new Vector3(0f, deckY + 1.05f, 0f), new Vector3(colX * 1.72f, 2.05f, 0.24f), matGreen);
                WorldSign("GTxtF", go, $"{g.line1}\n<size=72%>{g.line2}</size>", new Vector3(0f, deckY + 1.05f, -0.15f), new Vector2(colX * 1.65f, 1.9f), 4.2f, Color.white, Quaternion.identity);
                WorldSign("GTxtB", go, $"{g.line1}\n<size=72%>{g.line2}</size>", new Vector3(0f, deckY + 1.05f,  0.15f), new Vector2(colX * 1.65f, 1.9f), 4.2f, Color.white, Quaternion.Euler(0f, 180f, 0f));
            }
        }

        // =========================================================================
        // 6. AUTOMATIC SHARP-CORNER REFLECTIVE CHEVRONS (>>> / <<<) & STEEP CLIMB SIGNS!
        // =========================================================================
        private static void BuildAutomaticCurveChevronsAndClimbWarnings(
            Transform parent, Material matYellow, Material matBlack, Material matSteel, Material matBlue)
        {
            var cRoot = new GameObject("Kenya_CurveChevrons_And_GradeWarnings").transform;
            cRoot.SetParent(parent, false);

            for (int h = 0; h < KenyaNetworkData.Highways.Length; h++)
            {
                var def = KenyaNetworkData.Highways[h];
                var pts = KenyaNetworkData.SampleHighway(def, 18f);
                if (pts == null || pts.Count < 6) continue;

                float lastClimbSignDist = -999f;
                float cumDist = 0f;
                for (int i = 2; i < pts.Count - 2; i++)
                {
                    cumDist += Vector3.Distance(pts[i - 1], pts[i]);
                    Vector3 p = pts[i];
                    Vector2 pXZ = new Vector2(p.x, p.z);
                    if (!KenyaNetworkData.IsClearOfAllRoundabouts(pXZ, 40f)) continue;
                    if (KenyaNetworkData.IsPointOnRiverBridge(h, pXZ)) continue;

                    Vector3 d1 = pts[i] - pts[i - 2]; d1.y = 0f;
                    Vector3 d2 = pts[i + 2] - pts[i]; d2.y = 0f;
                    if (d1.sqrMagnitude < 1f || d2.sqrMagnitude < 1f) continue;
                    d1.Normalize(); d2.Normalize();

                    float turnDeg = Vector3.SignedAngle(d1, d2, Vector3.up);
                    float hw = KenyaNetworkData.GetRoadHalfWidthAt(def, pXZ);
                    Vector3 right = Vector3.Cross(Vector3.up, d1).normalized;

                    // Sharp real Kenyan bend (> 7.5 deg over 36m): place iconic Yellow/Black KeNHA Chevron on OUTER side of curve!
                    if (Mathf.Abs(turnDeg) > 7.5f && i % 2 == 0)
                    {
                        float outerSide = turnDeg > 0f ? -1f : 1f; // Turning right -> outer edge is LEFT (-1)
                        Vector3 cp = p + right * (outerSide * (hw + 1.95f));
                        if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(cp.x, cp.z)) >= 1.1f)
                        {
                            cp.y = KenyaNetworkData.GetElevationAt(cp.x, cp.z);
                            var chev = new GameObject($"Chevron_{h}_{i}").transform;
                            chev.SetParent(cRoot, false);
                            chev.SetPositionAndRotation(cp, Quaternion.LookRotation(d1, Vector3.up));
                            Cyl("Post", chev, new Vector3(0f, 0.85f, 0f), new Vector3(0.09f, 0.85f, 0.09f), matSteel, Quaternion.identity);
                            Box("Board", chev, new Vector3(0f, 1.55f, 0f), new Vector3(1.15f, 0.72f, 0.09f), matYellow);
                            string arr = turnDeg > 0f ? ">>>" : "<<<";
                            WorldSign("ArrF", chev, arr, new Vector3(0f, 1.55f, -0.06f), new Vector2(1.05f, 0.65f), 4.0f, Color.black, Quaternion.identity);
                            WorldSign("ArrB", chev, turnDeg > 0f ? "<<<" : ">>>", new Vector3(0f, 1.55f, 0.06f), new Vector2(1.05f, 0.65f), 4.0f, Color.black, Quaternion.Euler(0f, 180f, 0f));
                        }
                    }

                    // Steep real Kenyan grade (> 3.4% slope): place warning sign every ~260m!
                    float dy = pts[i + 1].y - pts[i - 1].y;
                    float dxz = Vector2.Distance(new Vector2(pts[i + 1].x, pts[i + 1].z), new Vector2(pts[i - 1].x, pts[i - 1].z));
                    float gradePct = dxz > 1f ? Mathf.Abs(dy / dxz) * 100f : 0f;
                    if (gradePct >= 3.4f && (cumDist - lastClimbSignDist) > 260f)
                    {
                        lastClimbSignDist = cumDist;
                        Vector3 gp = p - right * (hw + 2.4f);
                        if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(gp.x, gp.z)) >= 1.2f)
                        {
                            gp.y = KenyaNetworkData.GetElevationAt(gp.x, gp.z);
                            var gr = new GameObject($"GradeWarn_{h}_{i}").transform;
                            gr.SetParent(cRoot, false);
                            gr.SetPositionAndRotation(gp, Quaternion.LookRotation(d1, Vector3.up));
                            Cyl("Post", gr, new Vector3(0f, 1.6f, 0f), new Vector3(0.11f, 1.6f, 0.11f), matSteel, Quaternion.identity);
                            Box("Board", gr, new Vector3(0f, 2.85f, 0f), new Vector3(3.1f, 1.35f, 0.10f), matYellow);
                            string dirLbl = dy > 0f ? "STEEP CLIMB" : "STEEP DESCENT";
                            WorldSign("GWF", gr, $"{dirLbl} {Mathf.RoundToInt(gradePct)}%\n<size=72%>USE LOW GEAR / RETARDER [J]</size>",
                                new Vector3(0f, 2.85f, -0.08f), new Vector2(2.9f, 1.2f), 2.1f, Color.black, Quaternion.identity);
                            WorldSign("GWB", gr, $"{(dy > 0f ? "STEEP DESCENT" : "STEEP CLIMB")} {Mathf.RoundToInt(gradePct)}%\n<size=72%>USE LOW GEAR / RETARDER [J]</size>",
                                new Vector3(0f, 2.85f, 0.08f), new Vector2(2.9f, 1.2f), 2.1f, Color.black, Quaternion.Euler(0f, 180f, 0f));
                        }
                    }
                }
            }
        }

        private static Vector2 FindClearLandmarkPos(Vector2 preferred, float halfW, float halfD, float yawDeg)
        {
            if (KenyaNetworkData.IsClearOfAllRoundabouts(preferred, 34f) &&
                KenyaNetworkData.IsFootprintClearOfAllRoads(new Vector3(preferred.x, 0f, preferred.y), halfW, halfD, yawDeg, 5.0f))
                return preferred;

            for (float rad = 22f; rad <= 130f; rad += 22f)
            {
                for (int a = 0; a < 8; a++)
                {
                    float ang = a * 45f * Mathf.Deg2Rad;
                    Vector2 cand = preferred + new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad);
                    if (KenyaNetworkData.IsClearOfAllRoundabouts(cand, 34f) &&
                        KenyaNetworkData.IsFootprintClearOfAllRoads(new Vector3(cand.x, 0f, cand.y), halfW, halfD, yawDeg, 5.0f))
                        return cand;
                }
            }
            return preferred;
        }

        private static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, Quaternion? localRot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.isStatic = true;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static GameObject Cyl(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, Quaternion localRot)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            go.isStatic = true;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static void WorldSign(string name, Transform parent, string text, Vector3 localPos, Vector2 size, float fontSize, Color col, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = col;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = size;
        }

        private static Material MakeMat(string matName, Shader shader, Color baseCol, float smooth, float metal, Color? emission = null)
        {
            string path = $"Assets/KenyaStreetSim/Materials/{matName}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetColor("_BaseColor", baseCol);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emission.HasValue && emission.Value.maxColorComponent > 0.01f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

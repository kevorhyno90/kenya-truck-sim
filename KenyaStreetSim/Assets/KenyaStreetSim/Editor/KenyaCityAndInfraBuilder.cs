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
    /// Builds True Modern Kenyan Multi-Block Cities, Elevated Superhighway Flyovers, Galvanized Metallic
    /// Pedestrian Footbridges (with overhead walking people), Highway Traveler Hotels & Eateries (Narok,
    /// Mtito Andei, Kikopey with waving roadside greeters), Kenyan Schools with Crossing Guards + Kids,
    /// Branded Kenyan Banks & Malls along NFS-barricaded continuing side avenues, and Petrol Station IN/OUT Ramps!
    /// </summary>
    public static class KenyaCityAndInfraBuilder
    {
        private const string MegaPackFolder = "Assets/KenyaStreetSim/ImportedModels/KenyaMegaPack";
        private const string WorldKitFolder = "Assets/KenyaStreetSim/ImportedModels/KenyaWorldKit";
        private const string RealTreesFolder = "Assets/KenyaStreetSim/ImportedModels/KenyaRealTrees";

        public static void BuildAllCitiesFlyoversHotelsAndSchools(
            Transform worldParent,
            Material matTarmac,
            Material matWhiteLine,
            Material matYellowLine,
            Material matCurb,
            Material matGlassTower,
            Material matSteel,
            List<GameObject> peoplePrefabs,
            List<GameObject> trafficCarPrefabs,
            List<Light> streetPointLights)
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            var root = new GameObject("Kenya_Modern_Cities_Flyovers_Hotels_Schools").transform;
            root.SetParent(worldParent, false);

            var texOfficeAlb = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/Ultra4K/KenyaOfficeFacade_4K_Albedo.png");
            var texOfficeNrm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/Ultra4K/KenyaOfficeFacade_4K_Normal.png");
            var texConcAlb = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/Ultra4K/StationConcrete_4K_Albedo.png");
            var texConcNrm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/Ultra4K/StationConcrete_4K_Normal.png");

            Material matConcrete = MakePbrMat("Infra_Concrete", urpLit, new Color(0.84f, 0.83f, 0.80f), 0.24f, 0.05f, texConcAlb, texConcNrm, new Vector2(6f, 2f), 1.25f);
            Material matKcbGreen = MakeMat("Bank_KCB_Green", urpLit, new Color(0.10f, 0.54f, 0.22f), 0.45f, 0.12f);
            Material matEqMaroon = MakeMat("Bank_Equity_Maroon", urpLit, new Color(0.56f, 0.14f, 0.10f), 0.45f, 0.12f);
            Material matCoopGreen = MakeMat("Bank_Coop_DeepGrn", urpLit, new Color(0.06f, 0.36f, 0.20f), 0.45f, 0.12f);
            Material matNcbaBlue = MakeMat("Bank_NCBA_Blue", urpLit, new Color(0.10f, 0.26f, 0.56f), 0.45f, 0.15f);
            Material matStoneWall = MakePbrMat("City_OfficeCream", urpLit, Color.white, 0.30f, 0.06f, texOfficeAlb, texOfficeNrm, new Vector2(2.5f, 2.5f), 1.30f);
            Material matSignDark = MakeMat("Infra_SignDark", urpLit, new Color(0.10f, 0.14f, 0.20f), 0.38f, 0.20f);
            Material matWarnYellow = MakeMat("Infra_SchoolYel", urpLit, new Color(0.98f, 0.78f, 0.06f), 0.42f, 0.08f);
            Material matRedStop = MakeMat("Infra_StopRed", urpLit, new Color(0.86f, 0.12f, 0.10f), 0.42f, 0.08f);
            Material matHoloPlace = MakeMat("Infra_HoloStub", urpLit, new Color(1.00f, 0.38f, 0.08f), 0.50f, 0.0f);
            Material matInGreen = MakeMat("Infra_InGreen", urpLit, new Color(0.10f, 0.58f, 0.28f), 0.42f, 0.10f);

            var footbridgePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{MegaPackFolder}/Kenya_Pedestrian_Footbridge.glb");
            var hotelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{MegaPackFolder}/Kenya_Highway_Hotel_Eatery.glb");
            var schoolPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{MegaPackFolder}/Kenya_School_Compound.glb");
            var policeOfficer = Resources.Load<GameObject>("RealHumans/Kenya_Police_Officer_Rigged");

            // =========================================================================
            // 1. TRUE MULTI-BLOCK MODERN KENYAN CITIES + SUPERHIGHWAY FLYOVERS + FOOTBRIDGES!
            //    Nairobi (0), Kisumu (23), Nakuru (32), Eldoret (35), Mombasa (38)
            // =========================================================================
            (int hubIdx, string flyoverTitle, bool hasFlyover)[] majorCities =
            {
                ( 0, "NAIROBI EXPRESSWAY SUPERHIGHWAY",     true),
                (23, "KISUMU KONDELE SUPERHIGHWAY FLYOVER", true),
                (32, "NAKURU SOILO INTERCHANGE FLYOVER",    true),
                (35, "ELDORET EXPRESS BYPASS OVERPASS",     true),
                (38, "MOMBASA CHANGAMWE PORT FLYOVER",      true),
            };

            Material[] bankMats = { matKcbGreen, matEqMaroon, matCoopGreen, matNcbaBlue };
            string[] bankNames = KenyaCommercialManagerWindow.UseCommercialSafeBrands
                ? new[] { "K-BANK KENYA • ATM", "HERITAGE BANK • HQ", "UNITY BANK • BRANCH", "SAVANNA BANK • PLAZA" }
                : new[] { "KCB BANK KENYA • ATM", "EQUITY BANK • BRANCH", "CO-OP BANK • KENYA", "NCBA BANK • TOWER" };
            string[] mallNames = { "MEGA CITY MALL", "KENYA CENTRAL PLAZA", "UHURU BUSINESS TOWER", "HIGHLAND GALLERIA" };

            for (int c = 0; c < majorCities.Length; c++)
            {
                int hIdx = majorCities[c].hubIdx;
                var hub = KenyaNetworkData.Hubs[hIdx];
                var cityRoot = new GameObject($"ModernCityDistrict_{hub.name}").transform;
                cityRoot.SetParent(root, false);

                // A) Elevated Modern Concrete Superhighway Flyover soaring 7.4m over city avenue (with live overhead traffic!)
                float flyArc = (hIdx == 0) ? 145f : 118f;
                if (KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, flyArc, out Vector3 flyPt, out Vector3 flyFwd) &&
                    KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(flyPt.x, flyPt.z), 28f))
                {
                    BuildSuperhighwayFlyover(
                        cityRoot, flyPt, flyFwd, majorCities[c].flyoverTitle,
                        matConcrete, matTarmac, matWhiteLine, matYellowLine, matSteel, matSignDark,
                        trafficCarPrefabs);
                }

                // B) Galvanized Metallic Truss Pedestrian Footbridge across 6-lane boulevard (with animated people walking overhead!)
                float fbArc = (hIdx == 0) ? 42f : -88f;
                if (footbridgePrefab != null &&
                    KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, fbArc, out Vector3 fbPt, out Vector3 fbFwd) &&
                    KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(fbPt.x, fbPt.z), 26f))
                {
                    BuildMetallicPedestrianFootbridge(cityRoot, fbPt, fbFwd, hub.name, footbridgePrefab, peoplePrefabs);
                }

                // C) Multi-Block Urban Side-Avenues (continuing deeper into city behind NFS ROAD CLOSED barriers!)
                //    Lined with Branded Kenyan Banks, Glass Skyscrapers, Shopping Malls & Modern Urban Blocks!
                float[] crossArcs = (hIdx == 0) ? new[] { -75f, 88f, 225f } : new[] { -48f, 64f };
                for (int ca = 0; ca < crossArcs.Length; ca++)
                {
                    if (!KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, crossArcs[ca], out Vector3 rPt, out Vector3 rFwd)) continue;
                    if (!KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(rPt.x, rPt.z), 36f)) continue;
                    Vector3 rRight = Vector3.Cross(Vector3.up, rFwd).normalized;

                    for (int side = -1; side <= 1; side += 2)
                    {
                        // Keep Nairobi Wakulima HQ mega-terminal (-X around Z=120) & Nairobi Petrol Station (+X around Z=92) completely clear!
                        if (hIdx == 0 && side == -1 && Mathf.Abs(rPt.z - 120f) < 72f) continue;
                        if (hIdx == 0 && side == 1 && Mathf.Abs(rPt.z - 92f) < 36f) continue;

                        // Side avenue branches perpendicular off main city boulevard, visually continuing 110m into urban blocks!
                        Vector3 sideDir = rRight * side;
                        Vector3 stubStart = rPt + sideDir * 12.2f;
                        Vector3 stubCenter = rPt + sideDir * 68f;
                        float sideYaw = Mathf.Atan2(sideDir.x, sideDir.z) * Mathf.Rad2Deg;

                        // Check side street doesn't cross another main highway or cut through any ENA Coach terminal!
                        if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(stubCenter.x, stubCenter.z)) < 14f) continue;
                        Vector3 stubMid = rPt + sideDir * 38f;
                        if (KenyaEnaTerminalBuilder.IsPointInsideAnyTerminal(new Vector2(stubStart.x, stubStart.z), 14f, 18f) ||
                            KenyaEnaTerminalBuilder.IsPointInsideAnyTerminal(new Vector2(stubMid.x, stubMid.z), 20f, 20f) ||
                            KenyaEnaTerminalBuilder.IsPointInsideAnyTerminal(new Vector2(stubCenter.x, stubCenter.z), 20f, 20f)) continue;

                        BuildContinuingCitySideAvenue(
                            cityRoot, $"{hub.name}_Ave_{ca}_{(side < 0 ? "L" : "R")}",
                            stubStart, sideYaw,
                            matTarmac, matYellowLine, matCurb, matGlassTower, matStoneWall, matSignDark, matRedStop, matHoloPlace,
                            bankMats[(c + ca + (side > 0 ? 1 : 0)) % bankMats.Length],
                            bankNames[(c + ca + (side > 0 ? 1 : 0)) % bankNames.Length],
                            mallNames[(c + ca) % mallNames.Length]);
                    }
                }
            }

            // =========================================================================
            // 2. KENYAN HIGHWAY TRAVELER HOTELS & EATERIES (Narok, Mtito Andei, Kikopey/Nakuru!)
            //    Off-road coach parking + animated roadside greeters pointing toward the eatery!
            // =========================================================================
            (int hubIdx, string hotelTitle, float arcTry, float prefSide)[] hotels =
            {
                ( 3, "NAROK SAVANNA HIGHWAY HOTEL & EATERY",  -165f,  1f), // Narok iconic passenger meal stop!
                (36, "MTITO ANDEI HIGHWAY HOTEL & NYAMA CHOMA", 155f, -1f), // Mombasa Rd halfway night meal stop!
                (32, "KIKOPEY NYAMA CHOMA TRAVELER HOTEL",   -175f,  1f), // Great Rift Nakuru roast meat stop!
                ( 9, "KISII HIGHLAND COACH HOTEL & EATERY",    175f,  1f), // Gusii long-distance eatery stop!
            };

            if (hotelPrefab != null)
            {
                for (int hi = 0; hi < hotels.Length; hi++)
                {
                    var (hubIdx, hotelTitle, arcTry, prefSide) = hotels[hi];
                    var hub = KenyaNetworkData.Hubs[hubIdx];
                    BuildHighwayHotelStop(
                        root, hub, hotelTitle, arcTry, prefSide,
                        hotelPrefab, matTarmac, matWhiteLine, matInGreen, matSignDark,
                        peoplePrefabs, streetPointLights, hi);
                }
            }

            // =========================================================================
            // 3. KENYAN SCHOOLS + HI-VIS CROSSING GUARD HELPING UNIFORMED KIDS CROSS!
            // =========================================================================
            (int hubIdx, string schoolTitle, float arcOffset)[] schools =
            {
                ( 0, "NAIROBI HIGHLAND PRIMARY SCHOOL",  295f),
                ( 3, "NAROK MARA PRIMARY SCHOOL",        110f),
                ( 9, "KISII GUSII PRIMARY SCHOOL",      -105f),
                (32, "NAKURU RIFT VALLEY ACADEMY",       145f),
                (34, "KERICHO TEA HIGHLANDS SCHOOL",      95f),
                (35, "ELDORET CHEPKOILEL PRIMARY",      -115f),
                (23, "KISUMU LAKESIDE PRIMARY SCHOOL",   135f),
                (37, "VOI TSAVO PRIMARY SCHOOL",          98f),
            };

            if (schoolPrefab != null)
            {
                for (int si = 0; si < schools.Length; si++)
                {
                    var (hubIdx, schoolTitle, arcOffset) = schools[si];
                    var hub = KenyaNetworkData.Hubs[hubIdx];
                    BuildKenyanSchoolZone(
                        root, hub, schoolTitle, arcOffset,
                        schoolPrefab, policeOfficer, peoplePrefabs,
                        matWarnYellow, matRedStop, matSteel, si);
                }
            }

            // =========================================================================
            // 4. AUTHENTIC OFF-ROAD KENYAN NTSA TRAFFIC POLICE SPEED CHECKPOINTS (MAX 80 KM/H!)
            //    Strictly off the tarmac shoulder (ZERO roadblocking!) with flashing Police cruiser + radar!
            // =========================================================================
            BuildAllKenyanNtsaSpeedCheckpoints(root, policeOfficer, matSignDark, matSteel, matWarnYellow, matRedStop);
        }

        /// <summary>
        /// Builds paved angled IN and OUT slip-lanes with directional arrows & reflective signs
        /// connecting any Kenyan Petrol Station cleanly to the adjacent highway!
        /// </summary>
        public static void BuildPetrolStationSlipLanes(
            Transform stationRoot, Material matTarmac, Material matWhiteLine, Material matSignGreen, Material matSteel,
            float highwaySideSign = -1f, string inLabel = "IN >\nFUEL")
        {
            // Flush 4-corner elevation-conforming ENTRY & EXIT slip-lane ramps connecting the station forecourt
            // smoothly down to the exact adjacent highway shoulder elevation (outer edge sits 0.03m BELOW tarmac ->
            // mathematically impossible to protrude above sloped highways or catch a coach bumper!).
            var slips = new GameObject("Petrol_IN_OUT_SlipLanes").transform;
            slips.SetParent(stationRoot, false);

            float sx = highwaySideSign;
            float signYaw = sx < 0f ? 90f : -90f;

            void BuildConformingRamp(string rampName, float zSign)
            {
                // Inner edge meets the station forecourt apron; outer edge fans toward the highway and clamps at tarmac edge
                Vector3 inAL = new(sx * 7.8f, 0.08f, zSign * 10.2f);
                Vector3 inBL = new(sx * 7.8f, 0.08f, zSign * 18.0f);
                Vector3 outAL = new(sx * 16.5f, 0.02f, zSign * 12.6f);
                Vector3 outBL = new(sx * 16.5f, 0.02f, zSign * 21.8f);

                Vector3 inAW = stationRoot.TransformPoint(inAL);
                Vector3 inBW = stationRoot.TransformPoint(inBL);
                Vector3 outAW = stationRoot.TransformPoint(outAL);
                Vector3 outBW = stationRoot.TransformPoint(outBL);

                // Pull outer corners cleanly back along inner->outer if they cross into the highway tarmac!
                static Vector3 ClampOutsideTarmac(Vector3 innerW, Vector3 outerW, float minEdge)
                {
                    Vector2 iXZ = new(innerW.x, innerW.z);
                    Vector2 oXZ = new(outerW.x, outerW.z);
                    if (KenyaNetworkData.DistanceToAnyTarmacEdge(iXZ) <= minEdge)
                        return innerW;
                    if (KenyaNetworkData.DistanceToAnyTarmacEdge(oXZ) >= minEdge)
                        return outerW;
                    float lo = 0f, hi = 1f;
                    for (int it = 0; it < 10; it++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        Vector2 mXZ = Vector2.Lerp(iXZ, oXZ, mid);
                        if (KenyaNetworkData.DistanceToAnyTarmacEdge(mXZ) >= minEdge) lo = mid;
                        else hi = mid;
                    }
                    return Vector3.Lerp(innerW, outerW, lo);
                }

                outAW = ClampOutsideTarmac(inAW, outAW, 0.15f);
                outBW = ClampOutsideTarmac(inBW, outBW, 0.15f);

                // Skip degenerate ramp if station edge is already flush with tarmac
                if (Vector2.Distance(new Vector2(inAW.x, inAW.z), new Vector2(outAW.x, outAW.z)) < 1.2f ||
                    Vector2.Distance(new Vector2(inBW.x, inBW.z), new Vector2(outBW.x, outBW.z)) < 1.2f)
                    return;

                // Outer edge conforms flush to road elevation + 0.02m (strictly below +0.05m tarmac!)
                outAW.y = KenyaNetworkData.GetElevationAt(outAW.x, outAW.z) + 0.02f;
                outBW.y = KenyaNetworkData.GetElevationAt(outBW.x, outBW.z) + 0.02f;

                // Convert back to stationRoot local space and build a watertight smooth 4-corner quad mesh (zero vertical step lip!)
                Vector3 v0 = stationRoot.InverseTransformPoint(inAW);
                Vector3 v1 = stationRoot.InverseTransformPoint(inBW);
                Vector3 v2 = stationRoot.InverseTransformPoint(outBW);
                Vector3 v3 = stationRoot.InverseTransformPoint(outAW);

                var mesh = new Mesh { name = $"{stationRoot.name}_{rampName}_Mesh" };
                mesh.vertices = new[] { v0, v1, v2, v3 };
                mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1.8f), new Vector2(1.4f, 1.8f), new Vector2(1.4f, 0f) };
                // Ensure upward normal regardless of side/zSign
                Vector3 cross = Vector3.Cross(v1 - v0, v2 - v0);
                mesh.triangles = cross.y >= 0f
                    ? new[] { 0, 1, 2, 0, 2, 3 }
                    : new[] { 0, 2, 1, 0, 3, 2 };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();

                var go = new GameObject(rampName);
                go.transform.SetParent(slips, false);
                go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = matTarmac;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;

                // Thin flush guide stripe floating +0.025m on top of the conforming ramp (no collider!)
                Vector3 cMid = (v0 + v1 + v2 + v3) * 0.25f + Vector3.up * 0.025f;
                Vector3 dir = ((v2 + v3) * 0.5f - (v0 + v1) * 0.5f);
                if (dir.sqrMagnitude > 0.2f)
                {
                    var stripe = CreatePrimitiveBox(zSign < 0f ? "Arrow_IN" : "Arrow_OUT", slips, cMid, new Vector3(0.36f, 0.015f, dir.magnitude * 0.65f), matWhiteLine, false);
                    stripe.transform.localRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }
            }

            BuildConformingRamp("SlipLane_IN", -1f);
            BuildConformingRamp("SlipLane_OUT", 1f);

            // Grounded reflective roadside "IN >" and "OUT >" signage posts — only placed when strictly clear of tarmac!
            void TryPlaceGroundedSign(string sName, float zSign, string txt)
            {
                Vector3 wPos = stationRoot.TransformPoint(new Vector3(sx * 10.5f, 0f, zSign * 20.5f));
                if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(wPos.x, wPos.z)) < 2.2f) return;
                wPos.y = KenyaNetworkData.GetElevationAt(wPos.x, wPos.z);
                Vector3 lPos = stationRoot.InverseTransformPoint(wPos);
                BuildSmallDirectionalPost(slips, sName, lPos, signYaw, txt, matSignGreen, matSteel);
            }
            TryPlaceGroundedSign("Sign_IN", -1f, inLabel);
            TryPlaceGroundedSign("Sign_OUT", 1f, "OUT >\nEXIT");
        }

        private static void BuildSmallDirectionalPost(Transform parent, string name, Vector3 localPos, float yaw, string txt, Material matBoard, Material matSteel)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            g.localPosition = localPos;
            g.localRotation = Quaternion.Euler(0f, yaw, 0f);
            CreatePrimitiveCyl("Post", g, new Vector3(0f, 1.35f, 0f), new Vector3(0.11f, 1.35f, 0.11f), matSteel);
            CreatePrimitiveBox("Board", g, new Vector3(0f, 2.55f, 0f), new Vector3(1.65f, 0.95f, 0.10f), matBoard, false);
            CreateSignTMP("TxtF", g, txt, new Vector3(0f, 2.55f, -0.07f), new Vector2(1.55f, 0.85f), 2.4f, Color.white, Quaternion.identity);
            CreateSignTMP("TxtB", g, txt, new Vector3(0f, 2.55f, 0.07f), new Vector2(1.55f, 0.85f), 2.4f, Color.white, Quaternion.Euler(0f, 180f, 0f));
        }

        private static void BuildSuperhighwayFlyover(
            Transform parent, Vector3 roadPt, Vector3 roadFwd, string title,
            Material matConcrete, Material matTarmac, Material matWhite, Material matYellow, Material matSteel, Material matSign,
            List<GameObject> trafficCarPrefabs)
        {
            float baseY = KenyaNetworkData.GetElevationAt(roadPt.x, roadPt.z);
            float yaw = Mathf.Atan2(roadFwd.x, roadFwd.z) * Mathf.Rad2Deg;

            var fly = new GameObject($"SuperhighwayFlyover_{title.Replace(" ", "_")}").transform;
            fly.SetParent(parent, false);
            fly.position = new Vector3(roadPt.x, baseY, roadPt.z);
            fly.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Soaring 220m-wide modern elevated concrete dual-carriageway viaduct crossing perpendicularly OVER the avenue at Y = 7.6m!
            const float deckLen = 220f;
            const float deckW = 14.4f;
            const float deckY = 7.65f;

            CreatePrimitiveBox("ViaductDeckSlab", fly, new Vector3(0f, deckY, 0f), new Vector3(deckLen, 1.05f, deckW), matConcrete, true);
            CreatePrimitiveBox("ViaductTarmac", fly, new Vector3(0f, deckY + 0.56f, 0f), new Vector3(deckLen, 0.10f, deckW - 1.2f), matTarmac, false);
            CreatePrimitiveBox("ViaductMedian", fly, new Vector3(0f, deckY + 0.88f, 0f), new Vector3(deckLen, 0.58f, 0.45f), matConcrete, true);
            CreatePrimitiveBox("ViaductCenterYel", fly, new Vector3(0f, deckY + 0.62f, 0f), new Vector3(deckLen, 0.02f, 0.72f), matYellow, false);
            for (int s = -1; s <= 1; s += 2)
            {
                CreatePrimitiveBox($"JerseyRail_{s}", fly, new Vector3(0f, deckY + 1.02f, s * (deckW * 0.5f - 0.32f)), new Vector3(deckLen, 0.96f, 0.44f), matConcrete, true);
                CreatePrimitiveBox($"LaneDash_{s}", fly, new Vector3(0f, deckY + 0.62f, s * 3.45f), new Vector3(deckLen, 0.02f, 0.16f), matWhite, false);
            }

            // Massive SOLID concrete twin piers planted strictly OUTSIDE the 6-lane boulevard below (±17.5m, ±44m, ±74m, ±102m)!
            // Each pier checks its own ground elevation and embeds 5.5m below terrain so zero columns ever float on slopes!
            float[] pierXs = { -102f, -74f, -44f, -17.5f, 17.5f, 44f, 74f, 102f };
            float capBottomY = deckY - 1.25f;
            for (int i = 0; i < pierXs.Length; i++)
            {
                float px = pierXs[i];
                Vector3 wA = fly.TransformPoint(new Vector3(px, 0f, -4.2f));
                Vector3 wB = fly.TransformPoint(new Vector3(px, 0f, 4.2f));
                if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(wA.x, wA.z)) < 1.8f ||
                    KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(wB.x, wB.z)) < 1.8f)
                {
                    continue;
                }
                CreatePrimitiveBox($"PierCap_{i}", fly, new Vector3(px, deckY - 0.88f, 0f), new Vector3(2.2f, 0.82f, deckW - 1.4f), matConcrete, true);

                float botLocA = KenyaNetworkData.GetElevationAt(wA.x, wA.z) - 5.5f - baseY;
                float hA = Mathf.Max(2.0f, capBottomY - botLocA);
                var pA = CreatePrimitiveCyl($"PierColA_{i}", fly, new Vector3(px, botLocA + hA * 0.5f, -4.2f), new Vector3(1.25f, hA * 0.5f, 1.25f), matConcrete);
                pA.AddComponent<CapsuleCollider>();

                float botLocB = KenyaNetworkData.GetElevationAt(wB.x, wB.z) - 5.5f - baseY;
                float hB = Mathf.Max(2.0f, capBottomY - botLocB);
                var pB = CreatePrimitiveCyl($"PierColB_{i}", fly, new Vector3(px, botLocB + hB * 0.5f, 4.2f), new Vector3(1.25f, hB * 0.5f, 1.25f), matConcrete);
                pB.AddComponent<CapsuleCollider>();

                // Overhead highway streetlamp mast along flyover median
                if (i % 2 == 0)
                {
                    CreatePrimitiveCyl($"FlyLamp_{i}", fly, new Vector3(px, deckY + 4.4f, 0f), new Vector3(0.16f, 3.4f, 0.16f), matSteel);
                    CreatePrimitiveBox($"FlyArm_{i}", fly, new Vector3(px, deckY + 7.7f, 0f), new Vector3(0.16f, 0.16f, 3.6f), matSteel, false);
                }
            }

            // Double-sided Modern KeNHA Green/Dark Sign Board mounted on the viaduct parapet!
            bool isNairobi = title.IndexOf("NAIROBI", System.StringComparison.OrdinalIgnoreCase) >= 0;
            Shader litSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            Material boardMat = isNairobi ? MakeMat("KeNhaFlyoverGreen", litSh, Palette.Hex("#0B5A30"), 0.28f, 0.08f) : matSign;
            string signLabel = isNairobi
                ? "<< B3 KISII / A104 NAKURU  |  NAIROBI EXPRESSWAY  •  6.2M  |  A109 MOMBASA >>"
                : $"{title}  •  CLEARANCE 6.2M";
            float boardW = isNairobi ? 22.0f : 16.5f;
            float fontSz = isNairobi ? 2.65f : 3.1f;
            CreatePrimitiveBox("FlySignF", fly, new Vector3(0f, deckY + 0.05f, -(deckW * 0.5f + 0.14f)), new Vector3(boardW, 1.65f, 0.14f), boardMat, false);
            CreateSignTMP("FlyTxtF", fly, signLabel, new Vector3(0f, deckY + 0.05f, -(deckW * 0.5f + 0.24f)), new Vector2(boardW - 0.8f, 1.45f), fontSz, Color.white, Quaternion.identity);
            CreatePrimitiveBox("FlySignB", fly, new Vector3(0f, deckY + 0.05f, (deckW * 0.5f + 0.14f)), new Vector3(boardW, 1.65f, 0.14f), boardMat, false);
            CreateSignTMP("FlyTxtB", fly, signLabel, new Vector3(0f, deckY + 0.05f, (deckW * 0.5f + 0.24f)), new Vector2(boardW - 0.8f, 1.45f), fontSz, Color.white, Quaternion.Euler(0f, 180f, 0f));

            // Live animated cruising traffic vehicles driving ACROSS the elevated flyover deck overhead!
            // Wrap each prefab inside a clean parent GameObject so glTFast's internal prefab root rotation is preserved (ZERO backwards cars!).
            if (trafficCarPrefabs != null && trafficCarPrefabs.Count > 0)
            {
                for (int vi = 0; vi < 4; vi++)
                {
                    var prefab = trafficCarPrefabs[vi % trafficCarPrefabs.Count];
                    if (prefab == null) continue;
                    var holder = new GameObject($"FlyoverCar_{vi}");
                    holder.transform.SetParent(fly, false);
                    bool rightBound = (vi % 2 == 0);
                    holder.transform.localPosition = new Vector3(0f, deckY + 0.62f, rightBound ? -3.4f : 3.4f);

                    var car = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    car.transform.SetParent(holder.transform, false);
                    car.transform.localPosition = Vector3.zero;
                    // Remove colliders so overhead cars are ultra-lightweight visuals
                    foreach (var col in car.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);

                    var mover = holder.AddComponent<KenyaFlyoverTraffic>();
                    mover.halfSpan = deckLen * 0.46f;
                    mover.laneZOffset = rightBound ? -3.4f : 3.4f;
                    mover.speedMs = rightBound ? (16f + vi * 2.2f) : -(17f + vi * 1.8f);
                    mover.phaseOffset = vi * 0.26f;
                }
            }
        }

        private static void BuildMetallicPedestrianFootbridge(
            Transform parent, Vector3 roadPt, Vector3 roadFwd, string cityName,
            GameObject footbridgePrefab, List<GameObject> peoplePrefabs)
        {
            if (cityName == "Nairobi CBD" && Mathf.Abs(roadPt.z - 120f) < 68f)
                roadPt.z = 190f; // Keep Nairobi Wakulima HQ OUT slip-lane mouth wide open!
            float baseY = KenyaNetworkData.GetElevationAt(roadPt.x, roadPt.z);
            float yaw = Mathf.Atan2(roadFwd.x, roadFwd.z) * Mathf.Rad2Deg;

            var holder = new GameObject($"MetallicFootbridge_{cityName}").transform;
            holder.SetParent(parent, false);
            holder.position = new Vector3(roadPt.x, baseY, roadPt.z);
            holder.rotation = Quaternion.Euler(0f, yaw, 0f);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(footbridgePrefab);
            inst.name = "BlenderMetallicFootbridge";
            inst.transform.SetParent(holder, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            // Slight widening on 6-lane corridors so stair towers sit cleanly 2.3m+ outside tarmac edge on curves
            float fbHw = KenyaNetworkData.IsInsideMajorCityCorridor(new Vector2(roadPt.x, roadPt.z)) ? 10.8f : 8.5f;
            float pierX = fbHw >= 10f ? 14.6f : 13.4f;
            if (fbHw >= 10f) inst.transform.localScale = new Vector3(1.09f, 1f, 1f);

            // Add solid physical colliders to BOTH footbridge side stair towers & overhead span so vehicles NEVER pass through them!
            for (int s = -1; s <= 1; s += 2)
            {
                var pierCol = new GameObject($"FootbridgePierCol_{s}");
                pierCol.transform.SetParent(holder, false);
                pierCol.transform.localPosition = new Vector3(s * pierX, 3.2f, 0f);
                pierCol.isStatic = true;
                var bcP = pierCol.AddComponent<BoxCollider>();
                bcP.size = new Vector3(2.8f, 6.4f, 7.6f);
            }
            var spanCol = new GameObject("FootbridgeSpanCol");
            spanCol.transform.SetParent(holder, false);
            spanCol.transform.localPosition = new Vector3(0f, 6.6f, 0f);
            spanCol.isStatic = true;
            var bcS = spanCol.AddComponent<BoxCollider>();
            bcS.size = new Vector3(24.5f, 1.4f, 2.8f);

            // Spawn 5 real 3D animated Kenyan pedestrians walking safely ACROSS the elevated metallic footbridge deck (Y = +6.24m)!
            if (peoplePrefabs != null && peoplePrefabs.Count > 0)
            {
                for (int p = 0; p < 5; p++)
                {
                    float startX = -10.4f + p * 5.2f;
                    float zOff = (p % 2 == 0) ? -0.52f : 0.52f;
                    Vector3 worldA = holder.TransformPoint(new Vector3(-11.2f, 6.26f, zOff));
                    Vector3 worldB = holder.TransformPoint(new Vector3(11.2f, 6.26f, zOff));
                    Vector3 startW = holder.TransformPoint(new Vector3(startX, 6.26f, zOff));

                    var pedGo = new GameObject($"FootbridgeWalker_{cityName}_{p}");
                    pedGo.transform.SetParent(holder, false);
                    pedGo.transform.position = startW;
                    var ai = pedGo.AddComponent<KenyaPedestrianAI>();
                    ai.mode = KenyaPedestrianAI.BehaviorMode.SidewalkPatrol;
                    ai.pointA = worldA;
                    ai.pointB = worldB;
                    ai.walkSpeed = 1.30f + p * 0.16f;

                    var pPrefab = peoplePrefabs[(Mathf.Abs(cityName.GetHashCode()) + p * 3) % peoplePrefabs.Count];
                    var pInst = (GameObject)PrefabUtility.InstantiatePrefab(pPrefab);
                    pInst.transform.SetParent(pedGo.transform, false);
                    pInst.transform.localPosition = Vector3.zero;
                    pInst.transform.localRotation = Quaternion.identity;
                    StripIcosphereAndWireRig(pInst, ai);
                }
            }
        }

        private static void BuildContinuingCitySideAvenue(
            Transform parent, string aveName, Vector3 startPt, float sideYaw,
            Material matTarmac, Material matYellow, Material matCurb,
            Material matGlassTower, Material matStoneWall, Material matSignDark, Material matRedStop, Material matHoloStub,
            Material matBankBrand, string bankLabel, string mallLabel)
        {
            float baseY = KenyaNetworkData.GetElevationAt(startPt.x, startPt.z);
            var ave = new GameObject($"CitySideAvenue_{aveName}").transform;
            ave.SetParent(parent, false);
            ave.position = new Vector3(startPt.x, baseY, startPt.z);
            ave.rotation = Quaternion.Euler(0f, sideYaw, 0f);

            // 115m-long continuing urban avenue (+Z local extends deeper into the city!) with deep 7m grounded foundation plinth!
            float minAveGround = baseY;
            for (float sz = 0f; sz <= 112f; sz += 16f)
            {
                Vector3 wp = ave.TransformPoint(new Vector3(0f, 0f, sz));
                minAveGround = Mathf.Min(minAveGround, KenyaNetworkData.GetElevationAt(wp.x, wp.z));
            }
            float avePlinthH = Mathf.Max(7.0f, (baseY - minAveGround) + 5.5f);
            CreatePrimitiveBox("SideAveFoundationPlinth", ave, new Vector3(0f, -avePlinthH * 0.5f + 0.02f, 56f), new Vector3(16.8f, avePlinthH, 112.5f), matSignDark, false);
            CreatePrimitiveBox("SideAveTarmac", ave, new Vector3(0f, 0.03f, 56f), new Vector3(13.6f, 0.14f, 112f), matTarmac, true);
            CreatePrimitiveBox("SideAveCenter", ave, new Vector3(0f, 0.11f, 56f), new Vector3(0.24f, 0.02f, 108f), matYellow, false);
            CreatePrimitiveBox("SideAveCurbL", ave, new Vector3(-7.4f, 0.12f, 56f), new Vector3(1.6f, 0.24f, 112f), matCurb, true);
            CreatePrimitiveBox("SideAveCurbR", ave, new Vector3(7.4f, 0.12f, 56f), new Vector3(1.6f, 0.24f, 112f), matCurb, true);

            // Clean realistic KeNHA red-and-white reflective bollards + painted pedestrian zebra crossing (no garish neon wall!)
            var barrierCol = new GameObject("CitySideRoadClosedBarrier");
            barrierCol.transform.SetParent(ave, false);
            barrierCol.transform.localPosition = new Vector3(0f, 0f, 11.5f);
            var bc = barrierCol.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 1.8f, 0f);
            bc.size = new Vector3(14.2f, 3.6f, 0.8f);

            Shader litB = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            var matBollardWhite = MakeMat("KeNhaBollardWhite", litB, new Color(0.94f, 0.95f, 0.96f), 0.35f, 0.05f);
            for (float bx = -5.6f; bx <= 5.65f; bx += 1.4f)
            {
                CreatePrimitiveBox($"SideZebra_{bx:0.0}", ave, new Vector3(bx, 0.115f, 7.2f), new Vector3(0.58f, 0.014f, 3.2f), matBollardWhite, false);
                CreatePrimitiveCyl($"Bollard_{bx:0.0}", barrierCol.transform, new Vector3(bx, 0.52f, 0f), new Vector3(0.14f, 0.52f, 0.14f), matBollardWhite);
                CreatePrimitiveCyl($"BollardBandT_{bx:0.0}", barrierCol.transform, new Vector3(bx, 0.82f, 0f), new Vector3(0.155f, 0.11f, 0.155f), matRedStop);
                CreatePrimitiveCyl($"BollardBandB_{bx:0.0}", barrierCol.transform, new Vector3(bx, 0.42f, 0f), new Vector3(0.155f, 0.09f, 0.155f), matRedStop);
            }

            void AddGroundedPlinth(Transform holder, string nm, Vector3 locPos, float sx, float sz)
            {
                Vector3 wp = holder.TransformPoint(locPos);
                float gy = KenyaNetworkData.GetElevationAt(wp.x, wp.z);
                float h = Mathf.Max(7.5f, (wp.y - gy) + 5.8f);
                CreatePrimitiveBox(nm, holder, new Vector3(locPos.x, locPos.y - h * 0.5f + 0.25f, locPos.z), new Vector3(sx + 0.5f, h, sz + 0.5f), matSignDark, false);
            }

            // Modern Kenyan Bank Building on Left Side (Z = 28m) with 4K Precast Window Facade + Roof Parapet + Kentank + deep plinth!
            var bank = new GameObject($"Bank_{bankLabel}").transform;
            bank.SetParent(ave, false);
            bank.localPosition = new Vector3(-16.5f, 0f, 28f);
            bank.localRotation = Quaternion.Euler(0f, 90f, 0f);
            AddGroundedPlinth(bank, "BankFoundationPlinth", Vector3.zero, 18f, 13f);
            CreatePrimitiveBox("BankTowerCore", bank, new Vector3(0f, 7.5f, 0f), new Vector3(18f, 15f, 13f), matStoneWall, true);
            CreatePrimitiveBox("BankRoofParapet", bank, new Vector3(0f, 15.25f, 0f), new Vector3(18.5f, 0.65f, 13.5f), matSignDark, false);
            CreatePrimitiveCyl("BankKentankRoof", bank, new Vector3(-5.2f, 16.4f, -3.5f), new Vector3(2.4f, 1.3f, 2.4f), matSignDark);
            CreatePrimitiveBox("BankGlassFront", bank, new Vector3(0f, 7.2f, 6.56f), new Vector3(15.6f, 11.5f, 0.14f), matGlassTower, false);
            CreatePrimitiveBox("BankBrandFascia", bank, new Vector3(0f, 14.2f, 6.62f), new Vector3(18.2f, 1.8f, 0.24f), matBankBrand, false);
            CreatePrimitiveBox("BankAtmCanopy", bank, new Vector3(0f, 3.6f, 7.6f), new Vector3(14.0f, 0.38f, 2.4f), matBankBrand, false);
            CreateSignTMP("BankSignTxt", bank, bankLabel, new Vector3(0f, 14.2f, 6.80f), new Vector2(17.2f, 1.5f), 4.6f, Color.white, Quaternion.Euler(0f, 180f, 0f));

            // Modern Shopping Mall & High-Rise Glass Office Tower on Right Side (Z = 34m & Z = 72m)!
            var mall = new GameObject($"Mall_{mallLabel}").transform;
            mall.SetParent(ave, false);
            mall.localPosition = new Vector3(17.5f, 0f, 34f);
            mall.localRotation = Quaternion.Euler(0f, -90f, 0f);
            AddGroundedPlinth(mall, "MallFoundationPlinth", Vector3.zero, 22f, 15f);
            CreatePrimitiveBox("MallPodium", mall, new Vector3(0f, 6.5f, 0f), new Vector3(22f, 13f, 15f), matStoneWall, true);
            CreatePrimitiveBox("MallRoofParapet", mall, new Vector3(0f, 13.3f, 0f), new Vector3(22.5f, 0.65f, 15.5f), matSignDark, false);
            CreatePrimitiveBox("MallGlassCurtain", mall, new Vector3(0f, 6.5f, 7.56f), new Vector3(19.5f, 10.5f, 0.14f), matGlassTower, false);
            CreatePrimitiveBox("MallSignBand", mall, new Vector3(0f, 12.6f, 7.62f), new Vector3(22.2f, 1.5f, 0.24f), matSignDark, false);
            CreateSignTMP("MallSignTxt", mall, mallLabel, new Vector3(0f, 12.6f, 7.80f), new Vector2(21f, 1.3f), 4.6f, Palette.UiAccentAmber, Quaternion.Euler(0f, 180f, 0f));

            // Deep skyline office towers continuing along the side avenue (Z = 68m & Z = 96m) — each anchored with a deep plinth!
            AddGroundedPlinth(ave, "CityTowerL1Plinth", new Vector3(-18f, 0f, 68f), 15f, 15f);
            CreatePrimitiveBox("CityTowerL1", ave, new Vector3(-18f, 17f, 68f), new Vector3(15f, 34f, 15f), matGlassTower, false);
            CreatePrimitiveBox("CityTowerL1Cap", ave, new Vector3(-18f, 34.4f, 68f), new Vector3(15.6f, 1.0f, 15.6f), matSignDark, false);
            AddGroundedPlinth(ave, "CityTowerR1Plinth", new Vector3(19f, 0f, 74f), 16f, 15f);
            CreatePrimitiveBox("CityTowerR1", ave, new Vector3(19f, 22f, 74f), new Vector3(16f, 44f, 15f), matGlassTower, false);
            CreatePrimitiveBox("CityTowerR1Cap", ave, new Vector3(19f, 44.5f, 74f), new Vector3(16.6f, 1.2f, 15.6f), matSignDark, false);
            AddGroundedPlinth(ave, "CityTowerL2Plinth", new Vector3(-17f, 0f, 98f), 16f, 14f);
            CreatePrimitiveBox("CityTowerL2", ave, new Vector3(-17f, 12f, 98f), new Vector3(16f, 24f, 14f), matStoneWall, false);
            CreatePrimitiveBox("CityTowerL2Cap", ave, new Vector3(-17f, 24.4f, 98f), new Vector3(16.6f, 0.8f, 14.6f), matSignDark, false);
            AddGroundedPlinth(ave, "CityTowerR2Plinth", new Vector3(18f, 0f, 102f), 14f, 14f);
            CreatePrimitiveBox("CityTowerR2", ave, new Vector3(18f, 15f, 102f), new Vector3(14f, 30f, 14f), matGlassTower, false);
        }

        private static void BuildHighwayHotelStop(
            Transform parent, KenyaNetworkData.TownHub hub, string hotelTitle, float arcTry, float prefSide,
            GameObject hotelPrefab, Material matTarmac, Material matWhite, Material matInGreen, Material matSignDark,
            List<GameObject> peoplePrefabs, List<Light> streetPointLights, int seed)
        {
            float[] tries = { arcTry, -arcTry, arcTry + 45f, -arcTry - 45f, 140f, -140f };
            for (int t = 0; t < tries.Length; t++)
            {
                if (!KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, tries[t], out Vector3 rPt, out Vector3 rFwd)) continue;
                if (!KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(rPt.x, rPt.z), 36f)) continue;
                Vector3 rRight = Vector3.Cross(Vector3.up, rFwd).normalized;
                float rHw = KenyaNetworkData.IsInsideMajorCityCorridor(new Vector2(rPt.x, rPt.z)) ? 10.8f : 8.5f;
                float side = (t % 2 == 0) ? prefSide : -prefSide;
                float yaw = Mathf.Atan2(rFwd.x, rFwd.z) * Mathf.Rad2Deg + (side < 0f ? 180f : 0f);
                Vector3 cand = rPt + rRight * (side * (rHw + 18.5f));
                if (!KenyaNetworkData.IsFootprintClearOfAllRoads(cand, 12.5f, 18.5f, yaw, 4.2f)) continue;
                if (KenyaNetworkData.GetRiverChannelCarveDepth(new Vector2(cand.x, cand.z)) > 0.2f) continue;

                // Never overlap any ENA Coach Terminal or Petrol Station!
                bool hitsSite = false;
                Vector2 candXZ = new(cand.x, cand.z);
                foreach (var bz in Object.FindObjectsByType<BusStageZone>(FindObjectsInactive.Include))
                    if (Vector2.Distance(candXZ, new Vector2(bz.transform.position.x, bz.transform.position.z)) < 68f) { hitsSite = true; break; }
                foreach (var fz in Object.FindObjectsByType<KenyaFuelStationZone>(FindObjectsInactive.Include))
                    if (!hitsSite && Vector2.Distance(candXZ, new Vector2(fz.transform.position.x, fz.transform.position.z)) < 48f) { hitsSite = true; break; }
                foreach (var gz in Object.FindObjectsByType<KenyaServiceGarageZone>(FindObjectsInactive.Include))
                    if (!hitsSite && Vector2.Distance(candXZ, new Vector2(gz.transform.position.x, gz.transform.position.z)) < 48f) { hitsSite = true; break; }
                if (hitsSite) continue;

                cand.y = rPt.y + 0.04f;
                Vector3 slopeFwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                float dy = KenyaNetworkData.GetElevationAt(cand.x + slopeFwd.x * 12f, cand.z + slopeFwd.z * 12f)
                         - KenyaNetworkData.GetElevationAt(cand.x - slopeFwd.x * 12f, cand.z - slopeFwd.z * 12f);
                float pitch = Mathf.Clamp(-Mathf.Atan2(dy, 24f) * Mathf.Rad2Deg, -4.5f, 4.5f);
                var hGo = new GameObject($"HighwayHotel_{hub.name}");
                hGo.transform.SetParent(parent, false);
                hGo.transform.SetPositionAndRotation(cand, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch, 0f, 0f));
                // Solid foundation plinth anchoring hotel cleanly into sloped Kenyan hills (zero floating corners!)
                CreatePrimitiveBox("HotelFoundationPlinth", hGo.transform, new Vector3(1.5f, -2.2f, 0f), new Vector3(24f, 4.4f, 38f), matSignDark, false);

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(hotelPrefab);
                inst.name = "BlenderHighwayHotel";
                inst.transform.SetParent(hGo.transform, false);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                // Ensure restaurant building (+X) sits away from road and wide concrete coach bay (-X) + veranda arches face highway!
                var hall = inst.transform.Find("MainLodgeHall") ?? inst.transform.Find("HotelMainHall");
                if (hall != null && hall.localPosition.x < 0f) inst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                // Solid collider around the main hotel lodge building so neither driver nor bus can pass through walls!
                var lodgeCol = new GameObject("HotelLodgeSolidCol");
                lodgeCol.transform.SetParent(hGo.transform, false);
                lodgeCol.transform.localPosition = new Vector3(8.2f, 2.6f, 0f);
                lodgeCol.isStatic = true;
                lodgeCol.AddComponent<BoxCollider>().size = new Vector3(6.8f, 5.2f, 19.5f);

                // UPGRADED REALISTIC KENYAN HIGHWAY TRAVELER EATERY COURTYARD:
                // Outdoor tiled dining verandah, 5 wooden tables & benches, shade umbrellas, brick Nyama Choma BBQ grill,
                // painted white Coach Parking Bay markings, potted coastal palms & warm hanging eatery lanterns!
                Shader urpLitH = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
                Material matPatio = MakeMat("Hotel_PatioTile", urpLitH, new Color(0.62f, 0.56f, 0.48f), 0.28f, 0.04f);
                Material matTimber = MakeMat("Hotel_TimberTable", urpLitH, new Color(0.42f, 0.26f, 0.14f), 0.34f, 0.04f);
                Material matBrick = MakeMat("Hotel_GrillBrick", urpLitH, new Color(0.56f, 0.25f, 0.18f), 0.18f, 0.02f);
                Material matEmber = MakeMat("Hotel_GrillEmber", urpLitH, new Color(0.95f, 0.32f, 0.06f), 0.40f, 0.00f);
                matEmber.EnableKeyword("_EMISSION");
                matEmber.SetColor("_EmissionColor", new Color(1.0f, 0.34f, 0.05f) * 3.0f);
                Material matUmbGreen = MakeMat("Hotel_UmbrellaGreen", urpLitH, new Color(0.14f, 0.44f, 0.24f), 0.20f, 0.02f);
                Material matUmbOchre = MakeMat("Hotel_UmbrellaOchre", urpLitH, new Color(0.76f, 0.52f, 0.16f), 0.20f, 0.02f);
                Material matUmbTerra = MakeMat("Hotel_UmbrellaTerra", urpLitH, new Color(0.66f, 0.24f, 0.16f), 0.20f, 0.02f);
                Material matPlateW = MakeMat("Hotel_DiningPlate", urpLitH, new Color(0.92f, 0.91f, 0.88f), 0.65f, 0.05f);
                Material matLantern = MakeMat("Hotel_LanternGlow", urpLitH, new Color(1.00f, 0.88f, 0.60f), 0.70f, 0.00f);
                matLantern.EnableKeyword("_EMISSION");
                matLantern.SetColor("_EmissionColor", new Color(1.0f, 0.82f, 0.45f) * 2.2f);
                Material[] umbMats = { matUmbGreen, matUmbOchre, matUmbTerra };

                var courtyard = new GameObject("KenyaTravelerDiningCourtyard").transform;
                courtyard.SetParent(hGo.transform, false);
                // Tiled outdoor dining terrace along +X (x = 1.6 .. 5.8, z = -10 .. +10)
                CreatePrimitiveBox("DiningPatioFloor", courtyard, new Vector3(3.6f, 0.16f, 0f), new Vector3(4.6f, 0.28f, 20.4f), matPatio, true);

                // Painted white coach parking bay stripes on the forecourt apron (-X)
                CreatePrimitiveBox("CoachBayLineFront", courtyard, new Vector3(-3.6f, 0.06f, 8.2f), new Vector3(4.6f, 0.02f, 0.18f), matWhite, false);
                CreatePrimitiveBox("CoachBayLineRear", courtyard, new Vector3(-3.6f, 0.06f, -8.2f), new Vector3(4.6f, 0.02f, 0.18f), matWhite, false);
                CreatePrimitiveBox("CoachBayLineInner", courtyard, new Vector3(-1.3f, 0.06f, 0.0f), new Vector3(0.18f, 0.02f, 16.4f), matWhite, false);

                // 5 Outdoor Wooden Dining Tables + Benches + Shade Umbrellas + Plates & Tea Mugs!
                for (int ti = 0; ti < 5; ti++)
                {
                    float tz = Mathf.Lerp(-7.8f, 7.8f, ti / 4f);
                    float tx = (ti % 2 == 0) ? 3.2f : 4.1f;
                    var tbl = new GameObject($"DiningTableSet_{ti}").transform;
                    tbl.SetParent(courtyard, false);
                    tbl.localPosition = new Vector3(tx, 0.30f, tz);

                    CreatePrimitiveBox("TableTop", tbl, new Vector3(0f, 0.78f, 0f), new Vector3(1.15f, 0.07f, 1.55f), matTimber, true);
                    CreatePrimitiveBox("TableLegL", tbl, new Vector3(0f, 0.39f, -0.55f), new Vector3(0.82f, 0.76f, 0.09f), matTimber, false);
                    CreatePrimitiveBox("TableLegR", tbl, new Vector3(0f, 0.39f, 0.55f), new Vector3(0.82f, 0.76f, 0.09f), matTimber, false);
                    CreatePrimitiveBox("BenchL", tbl, new Vector3(-0.84f, 0.44f, 0f), new Vector3(0.34f, 0.07f, 1.48f), matTimber, false);
                    CreatePrimitiveBox("BenchR", tbl, new Vector3(0.84f, 0.44f, 0f), new Vector3(0.34f, 0.07f, 1.48f), matTimber, false);
                    // Dining plates + Kenyan chai cups on table
                    CreatePrimitiveCyl("PlateA", tbl, new Vector3(-0.22f, 0.83f, -0.32f), new Vector3(0.24f, 0.015f, 0.24f), matPlateW);
                    CreatePrimitiveCyl("PlateB", tbl, new Vector3(0.22f, 0.83f, 0.30f), new Vector3(0.24f, 0.015f, 0.24f), matPlateW);
                    // Center shade umbrella pole + pitched shade canopy
                    CreatePrimitiveCyl("UmbPole", tbl, new Vector3(0f, 1.38f, 0f), new Vector3(0.06f, 1.32f, 0.06f), matSignDark);
                    CreatePrimitiveCyl("UmbCanopy", tbl, new Vector3(0f, 2.52f, 0f), new Vector3(2.25f, 0.14f, 2.25f), umbMats[(seed + ti) % umbMats.Length]);
                    // Warm hanging eatery lantern under canopy
                    CreatePrimitiveBox("LanternBulb", tbl, new Vector3(0f, 2.34f, 0f), new Vector3(0.14f, 0.16f, 0.14f), matLantern, false);
                }

                // Authentic Brick Nyama Choma BBQ Grill Hearth + Chimney + Glowing Charcoal Bed on South Patio Corner!
                var grill = new GameObject("NyamaChomaGrillHearth").transform;
                grill.SetParent(courtyard, false);
                grill.localPosition = new Vector3(3.8f, 0.30f, -9.6f);
                CreatePrimitiveBox("GrillBrickBase", grill, new Vector3(0f, 0.52f, 0f), new Vector3(1.65f, 1.04f, 2.25f), matBrick, true);
                CreatePrimitiveBox("GrillCharcoal", grill, new Vector3(0f, 1.06f, 0f), new Vector3(1.30f, 0.08f, 1.85f), matEmber, false);
                CreatePrimitiveBox("GrillHoodRoof", grill, new Vector3(0f, 2.35f, 0f), new Vector3(1.85f, 0.18f, 2.45f), matSignDark, false);
                CreatePrimitiveCyl("GrillChimney", grill, new Vector3(0.45f, 3.35f, 0f), new Vector3(0.32f, 1.15f, 0.32f), matBrick);
                CreateSignTMP("GrillBanner", grill, "NYAMA CHOMA • PILAU • CHAI", new Vector3(-0.96f, 2.35f, 0f), new Vector2(2.3f, 0.42f), 1.45f, Palette.UiAccentAmber, Quaternion.Euler(0f, 90f, 0f));

                // Paved IN & OUT Coach Parking Slip-Lanes into Hotel Forecourt!
                BuildPetrolStationSlipLanes(hGo.transform, matTarmac, matWhite, matInGreen, matSignDark, highwaySideSign: -1f, inLabel: "IN >\nHOTEL");

                // Bright Highway Hotel Signage & Warm Night Lighting facing straight out toward the passing highway (-X)!
                CreateSignTMP("HotelMainSign", hGo.transform, $"{hotelTitle}\nNYAMA CHOMA • PILAU • CHAI • RESTROOMS • 20s STOP", new Vector3(3.52f, 4.18f, -2.0f), new Vector2(17.8f, 0.78f), 2.75f, Color.white, Quaternion.Euler(0f, 90f, 0f));
                CreateSignTMP("HotelTotemTxt", hGo.transform, $"TRAVELERS HOTEL\nEAT & REST\nOPEN 24 HRS", new Vector3(-8.52f, 4.8f, 14.8f), new Vector2(2.3f, 3.4f), 2.2f, Color.white, Quaternion.Euler(0f, 90f, 0f));

                var plGo = new GameObject("HotelWarmLight");
                plGo.transform.SetParent(hGo.transform, false);
                plGo.transform.localPosition = new Vector3(1.2f, 4.6f, 0f);
                var pl = plGo.AddComponent<Light>();
                pl.type = LightType.Point;
                pl.color = Palette.HeadlightWarm;
                pl.range = 28f;
                pl.intensity = 0f;
                pl.enabled = false;
                streetPointLights.Add(pl);

                // Interactive 20-Second Meal & Rest Stop Zone + 2 Animated Roadside Kenyan Hotel Greeters Pointing Toward the Eatery!
                var mealZone = hGo.AddComponent<KenyaMealStopZone>();
                mealZone.hotelName = hotelTitle;
                mealZone.parkRadius = 15.5f;
                mealZone.mealDurationSeconds = 20.0f;

                if (peoplePrefabs != null && peoplePrefabs.Count > 0)
                {
                    var arms = new List<Transform>();
                    var roots = new List<Transform>();
                    float[] gz = { -9.5f, 8.5f };
                    for (int gi = 0; gi < gz.Length; gi++)
                    {
                        var gGo = new GameObject($"HotelGreeter_{gi}");
                        gGo.transform.SetParent(hGo.transform, false);
                        gGo.transform.localPosition = new Vector3(-9.2f, 0.14f, gz[gi]);
                        gGo.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);

                        var pInst = (GameObject)PrefabUtility.InstantiatePrefab(peoplePrefabs[(seed * 3 + gi) % peoplePrefabs.Count]);
                        pInst.transform.SetParent(gGo.transform, false);
                        pInst.transform.localPosition = Vector3.zero;
                        pInst.transform.localRotation = Quaternion.identity;
                        Transform rightArm = StripIcosphereAndFindRightArm(pInst);
                        arms.Add(rightArm);
                        roots.Add(gGo.transform);
                    }
                    mealZone.greeterRightArms = arms.ToArray();
                    mealZone.greeterRoots = roots.ToArray();
                }
                return;
            }
        }

        private static void BuildKenyanSchoolZone(
            Transform parent, KenyaNetworkData.TownHub hub, string schoolTitle, float arcOffset,
            GameObject schoolPrefab, GameObject policeOfficerPrefab, List<GameObject> peoplePrefabs,
            Material matWarnYellow, Material matRedStop, Material matSteel, int seed)
        {
            float[] arcTries = { arcOffset, -arcOffset, arcOffset + 90f, -arcOffset - 90f, arcOffset + 170f, -arcOffset - 170f };
            Vector3 rPt = Vector3.zero;
            float roadYaw = 0f, roadHW = 7.4f;
            bool foundSite = false;

            for (int at = 0; at < arcTries.Length && !foundSite; at++)
            {
                if (!KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, arcTries[at], out Vector3 candPt, out Vector3 candFwd)) continue;
                if (!KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(candPt.x, candPt.z), 30f)) continue;
                Vector3 candRight = Vector3.Cross(Vector3.up, candFwd).normalized;
                float candYaw = Mathf.Atan2(candFwd.x, candFwd.z) * Mathf.Rad2Deg;
                Vector2 candXZ = new(candPt.x, candPt.z);
                float candHW = ComputeExactRoadHalfWidth(candXZ);
                Vector3 schoolCenter = candPt + candRight * (candHW + 15.5f);
                Vector2 scXZ = new(schoolCenter.x, schoolCenter.z);
                bool siteBusy = KenyaNetworkData.GetRiverChannelCarveDepth(scXZ) > 0.2f || KenyaNetworkData.GetRiverChannelCarveDepth(new Vector2(candPt.x, candPt.z)) > 0.2f;
                if (!siteBusy)
                {
                    foreach (var bs in Object.FindObjectsByType<BusStageZone>(FindObjectsInactive.Include))
                        if (Vector2.Distance(scXZ, new(bs.transform.position.x, bs.transform.position.z)) < 58f) { siteBusy = true; break; }
                }
                if (!siteBusy)
                {
                    foreach (var fs in Object.FindObjectsByType<KenyaFuelStationZone>(FindObjectsInactive.Include))
                        if (Vector2.Distance(scXZ, new(fs.transform.position.x, fs.transform.position.z)) < 42f) { siteBusy = true; break; }
                }
                if (!siteBusy && KenyaNetworkData.IsFootprintClearOfAllRoads(schoolCenter, 9.5f, 14.5f, candYaw, 2.0f))
                {
                    rPt = candPt; roadYaw = candYaw; roadHW = candHW;
                    foundSite = true;
                }
            }
            if (!foundSite) return;

            float baseY = KenyaNetworkData.GetElevationAt(rPt.x, rPt.z);
            var zoneGo = new GameObject($"SchoolZone_{hub.name}");
            zoneGo.transform.SetParent(parent, false);
            zoneGo.transform.SetPositionAndRotation(new Vector3(rPt.x, baseY, rPt.z), Quaternion.Euler(0f, roadYaw, 0f));

            // School Compound positioned neatly beside the highway (+X local!)
            var schInst = (GameObject)PrefabUtility.InstantiatePrefab(schoolPrefab);
            schInst.name = "BlenderKenyaSchool";
            schInst.transform.SetParent(zoneGo.transform, false);
            schInst.transform.localPosition = new Vector3(roadHW + 15.5f, 0.04f, 0f);
            schInst.transform.localRotation = Quaternion.identity;
            var gateBeam = schInst.transform.Find("SchoolGateArchBeam");
            if (gateBeam != null && gateBeam.localPosition.x > 0f) schInst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            CreateSignTMP("SchoolGateTxt", zoneGo.transform, schoolTitle, new Vector3(roadHW + 7.45f, 4.22f, 0f), new Vector2(9.2f, 0.78f), 2.5f, Color.white, Quaternion.Euler(0f, 90f, 0f));

            // Bright elevation-conforming School Zebra Crossing Bars right ON TOP of the tarmac (+0.078m > +0.05m tarmac!)
            Vector3 fwdW = zoneGo.transform.forward;
            float yBack = KenyaNetworkData.GetElevationAt(rPt.x - fwdW.x * 1.6f, rPt.z - fwdW.z * 1.6f);
            float yFwd  = KenyaNetworkData.GetElevationAt(rPt.x + fwdW.x * 1.6f, rPt.z + fwdW.z * 1.6f);
            float zebraPitch = -Mathf.Atan2(yFwd - yBack, 3.2f) * Mathf.Rad2Deg;
            for (float x = -(roadHW - 0.75f); x <= (roadHW - 0.75f); x += 1.25f)
            {
                Vector3 barW = zoneGo.transform.TransformPoint(new Vector3(x, 0f, 0f));
                float barY = KenyaNetworkData.GetElevationAt(barW.x, barW.z) + 0.078f - baseY;
                var bar = CreatePrimitiveBox($"SchoolZebra_{x:0.0}", zoneGo.transform, new Vector3(x, barY, 0f), new Vector3(0.60f, 0.014f, 3.4f), matWarnYellow, false);
                bar.transform.localRotation = Quaternion.Euler(zebraPitch, 0f, 0f);
                bar.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // Advance "SCHOOL ZONE • 30 KM/H" Warning Signs on BOTH approaches (nudged strictly off curved tarmac & grounded!)
            for (int dir = -1; dir <= 1; dir += 2)
            {
                float sx = dir * (roadHW + 2.5f);
                float sz = -dir * 26f;
                for (int nudge = 0; nudge < 8; nudge++)
                {
                    Vector3 testW = zoneGo.transform.TransformPoint(new Vector3(sx, 0f, sz));
                    if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(testW.x, testW.z)) >= 1.8f) break;
                    sx += dir * 0.85f;
                }
                var sp = new GameObject($"SchoolWarnSign_{dir}").transform;
                sp.SetParent(zoneGo.transform, false);
                sp.localPosition = new Vector3(sx, 0f, sz);
                Vector3 spW = sp.position;
                sp.position = new Vector3(spW.x, KenyaNetworkData.GetElevationAt(spW.x, spW.z) - 0.15f, spW.z);
                sp.localRotation = Quaternion.Euler(0f, dir > 0 ? 0f : 180f, 0f);
                CreatePrimitiveCyl("Post", sp, new Vector3(0f, 1.55f, 0f), new Vector3(0.11f, 1.55f, 0.11f), matSteel);
                CreatePrimitiveBox("Sign", sp, new Vector3(0f, 2.95f, 0f), new Vector3(2.2f, 1.15f, 0.10f), matWarnYellow, false);
                CreateSignTMP("Txt", sp, "SCHOOL ZONE\nCHILDREN CROSSING\n30 KM/H", new Vector3(0f, 2.95f, -0.07f), new Vector2(2.05f, 1.05f), 2.1f, Palette.EnaStripeBlack, Quaternion.identity);
            }

            // Interactive Crossing Guard (hi-vis vest + red "STOP • KIDS" lollipop sign!) + 3 Uniformed Schoolchildren!
            var szComp = zoneGo.AddComponent<KenyaSchoolCrossingZone>();
            szComp.schoolName = schoolTitle;
            szComp.roadHalfWidth = roadHW;

            // Crossing Guard starts cleanly outside -X curb edge (grounded locally, ready to step onto zebra!)
            var guardGo = new GameObject("SchoolCrossingGuard");
            guardGo.transform.SetParent(zoneGo.transform, false);
            float guardX = -(roadHW + 1.65f);
            for (int nudge = 0; nudge < 6; nudge++)
            {
                Vector3 gw = zoneGo.transform.TransformPoint(new Vector3(guardX, 0f, -1.6f));
                if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(gw.x, gw.z)) >= 1.2f) break;
                guardX -= 0.65f;
            }
            guardGo.transform.localPosition = new Vector3(guardX, 0f, -1.6f);
            Vector3 guardW = guardGo.transform.position;
            guardGo.transform.position = new Vector3(guardW.x, KenyaNetworkData.GetElevationAt(guardW.x, guardW.z) + 0.05f, guardW.z);
            guardGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            szComp.crossingGuard = guardGo.transform;

            var realPolice = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/KenyaStreetSim/Resources/RealHumans/Kenya_Police_Officer_Rigged.glb");
            var realMakanga = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/KenyaStreetSim/Resources/RealHumans/Kenya_Conductor_Makanga.glb");
            GameObject guardModelPrefab = realPolice ?? realMakanga ?? policeOfficerPrefab ?? (peoplePrefabs != null && peoplePrefabs.Count > 0 ? peoplePrefabs[0] : null);
            if (guardModelPrefab != null)
            {
                var gInst = (GameObject)PrefabUtility.InstantiatePrefab(guardModelPrefab);
                gInst.transform.SetParent(guardGo.transform, false);
                gInst.transform.localPosition = Vector3.zero;
                gInst.transform.localRotation = Quaternion.identity;
                foreach (var c in gInst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (var r in gInst.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
                Transform rArm = StripIcosphereAndFindRightArm(gInst);
                szComp.guardRightArm = rArm;

                // Attach iconic Red "STOP • KIDS" Crossing Lollipop Paddle upright in the Guard's right hand!
                var lollipop = new GameObject("StopLollipopSign").transform;
                lollipop.SetParent(guardGo.transform, false);
                lollipop.localPosition = new Vector3(0.32f, 1.05f, 0.28f);
                CreatePrimitiveCyl("Stick", lollipop, new Vector3(0f, 0.45f, 0f), new Vector3(0.03f, 0.72f, 0.03f), matSteel);
                var disc = CreatePrimitiveCyl("StopDisc", lollipop, new Vector3(0f, 1.25f, 0f), new Vector3(0.50f, 0.04f, 0.50f), matRedStop);
                disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                CreateSignTMP("StopTxtF", lollipop, "STOP\nKIDS", new Vector3(0f, 1.25f, -0.05f), new Vector2(0.46f, 0.42f), 1.45f, Color.white, Quaternion.identity);
                CreateSignTMP("StopTxtB", lollipop, "STOP\nKIDS", new Vector3(0f, 1.25f, 0.05f), new Vector2(0.46f, 0.42f), 1.45f, Color.white, Quaternion.Euler(0f, 180f, 0f));
            }

            // 3 REAL 3D RIGGED KENYAN SCHOOLCHILDREN (Resources/RealHumans/Kenya_Pax_Walking_*, scaled to child height 0.70..0.76,
            // dressed in authentic matte Kenyan school uniforms: crisp white shirt + navy/green shorts/skirt — zero blocky cubes!)
            var realKidPrefabs = new List<GameObject>(8);
            for (int i = 0; i < 8; i++)
            {
                var rp = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/KenyaStreetSim/Resources/RealHumans/Kenya_Pax_Walking_{i}.glb");
                if (rp != null) realKidPrefabs.Add(rp);
            }
            var kidPool = realKidPrefabs.Count > 0 ? realKidPrefabs : peoplePrefabs;
            if (kidPool != null && kidPool.Count > 0)
            {
                Shader litSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
                var matUniformShirt = MakeMat("SchoolUniformWhite", litSh, new Color(0.92f, 0.93f, 0.95f), 0.12f, 0.0f);
                var matUniformNavy  = MakeMat("SchoolUniformNavy",  litSh, new Color(0.11f, 0.18f, 0.34f), 0.14f, 0.0f);
                var matKidSkin      = MakeMat("SchoolKidSkin",      litSh, new Color(0.27f, 0.16f, 0.10f), 0.16f, 0.0f);
                var matKidHair      = MakeMat("SchoolKidHair",      litSh, new Color(0.08f, 0.07f, 0.06f), 0.14f, 0.0f);

                var kids = new Transform[3];
                for (int k = 0; k < 3; k++)
                {
                    var kGo = new GameObject($"SchoolKid_{k}");
                    kGo.transform.SetParent(zoneGo.transform, false);
                    // Wait strictly outside the painted zebra crossing curb edge (Z within [-1.2, +1.2], grounded locally!)
                    float kidX = -(roadHW + 1.55f + k * 0.72f);
                    float kidZ = -0.55f + k * 0.55f;
                    kGo.transform.localPosition = new Vector3(kidX, 0f, kidZ);
                    Vector3 kw = kGo.transform.position;
                    kGo.transform.position = new Vector3(kw.x, KenyaNetworkData.GetElevationAt(kw.x, kw.z) + 0.05f, kw.z);
                    kGo.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    kGo.transform.localScale = Vector3.one * (0.70f + k * 0.03f);

                    var kInst = (GameObject)PrefabUtility.InstantiatePrefab(kidPool[(seed + k * 2) % kidPool.Count]);
                    kInst.transform.SetParent(kGo.transform, false);
                    kInst.transform.localPosition = Vector3.zero;
                    kInst.transform.localRotation = Quaternion.identity;
                    StripIcosphereAndFindRightArm(kInst);
                    foreach (var c in kInst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    foreach (var r in kInst.GetComponentsInChildren<Renderer>(true))
                    {
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        r.receiveShadows = false;
                        if (r is SkinnedMeshRenderer smr) { smr.quality = SkinQuality.Bone2; smr.updateWhenOffscreen = false; }
                        var mats = r.sharedMaterials;
                        bool ch = false;
                        bool isLeg = r.name.IndexOf("leg", System.StringComparison.OrdinalIgnoreCase) >= 0 || r.name.IndexOf("pant", System.StringComparison.OrdinalIgnoreCase) >= 0 || r.name.IndexOf("skirt", System.StringComparison.OrdinalIgnoreCase) >= 0;
                        for (int mi = 0; mi < mats.Length; mi++)
                        {
                            if (mats[mi] == null) continue;
                            string mn = mats[mi].name.ToLowerInvariant();
                            if (mn.Contains("skin")) { mats[mi] = matKidSkin; ch = true; }
                            else if (mn.Contains("hair") || mn.Contains("eyebrow")) { mats[mi] = matKidHair; ch = true; }
                            else if (mn.Contains("shoe") || mn.Contains("boot")) continue;
                            else { mats[mi] = (isLeg || mn.Contains("pant") || mn.Contains("trouser") || mn.Contains("short")) ? matUniformNavy : matUniformShirt; ch = true; }
                        }
                        if (ch) r.sharedMaterials = mats;
                    }
                    kids[k] = kGo.transform;
                }
                szComp.schoolKids = kids;
            }
        }

        private static float ComputeExactRoadHalfWidth(Vector2 xz)
        {
            float bestD2 = float.MaxValue;
            float bestHW = KenyaNetworkData.IsInsideMajorCityCorridor(xz) ? 10.8f : 7.0f;
            for (int h = 0; h < KenyaNetworkData.Highways.Length; h++)
            {
                var def = KenyaNetworkData.Highways[h];
                var pts = KenyaNetworkData.SampleHighway(def, 18f);
                for (int i = 0; i < pts.Count; i++)
                {
                    float dx = pts[i].x - xz.x;
                    float dz = pts[i].z - xz.y;
                    float d2 = dx * dx + dz * dz;
                    if (d2 < bestD2)
                    {
                        bestD2 = d2;
                        bestHW = KenyaNetworkData.GetRoadHalfWidthAt(def, xz);
                    }
                }
            }
            return bestHW;
        }

        private static void StripIcosphereAndWireRig(GameObject inst, KenyaPedestrianAI ai)
        {
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.IndexOf("Icosphere", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    t.gameObject.SetActive(false);
                    continue;
                }
                switch (t.name)
                {
                    case "Torso": ai.torsoBone = t; break;
                    case "Head": ai.headBone = t; break;
                    case "UpperArm.L": ai.leftArm = t; break;
                    case "LowerArm.L": ai.leftForeArm = t; break;
                    case "UpperArm.R": ai.rightArm = t; break;
                    case "LowerArm.R": ai.rightForeArm = t; break;
                    case "UpperLeg.L": ai.leftLeg = t; break;
                    case "LowerLeg.L": ai.leftLowerLeg = t; break;
                    case "UpperLeg.R": ai.rightLeg = t; break;
                    case "LowerLeg.R": ai.rightLowerLeg = t; break;
                }
            }
            ai.useSkeletalRig = true;
            ai.bodyPivot = inst.transform;
        }

        private static Transform StripIcosphereAndFindRightArm(GameObject inst)
        {
            Transform lArm = null, rArm = null, lFore = null, rFore = null;
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.IndexOf("Icosphere", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    t.gameObject.SetActive(false);
                }
                else if (t.name == "UpperArm.L") lArm = t;
                else if (t.name == "UpperArm.R") rArm = t;
                else if (t.name == "LowerArm.L") lFore = t;
                else if (t.name == "LowerArm.R") rFore = t;
            }
            // Drop T-pose arms cleanly down along sides into a natural relaxed standing posture!
            RelaxBoneWorldDelta(inst.transform, lArm, 75f, 4f, 0f);
            RelaxBoneWorldDelta(inst.transform, rArm, -75f, 4f, 0f);
            RelaxBoneWorldDelta(inst.transform, lFore, 0f, -14f, 0f);
            RelaxBoneWorldDelta(inst.transform, rFore, 0f, -14f, 0f);
            return rArm;
        }

        private static void RelaxBoneWorldDelta(Transform root, Transform bone, float forwardRollDeg, float rightPitchDeg, float upYawDeg)
        {
            if (root == null || bone == null || bone.parent == null) return;
            Quaternion restWorld = bone.parent.rotation * bone.localRotation;
            Quaternion deltaWorld = Quaternion.AngleAxis(upYawDeg, root.up)
                                  * Quaternion.AngleAxis(rightPitchDeg, root.right)
                                  * Quaternion.AngleAxis(forwardRollDeg, root.forward);
            bone.localRotation = Quaternion.Inverse(bone.parent.rotation) * (deltaWorld * restWorld);
        }

        private static GameObject CreatePrimitiveBox(string name, Transform parent, Vector3 lp, Vector3 scale, Material mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localScale = scale;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreatePrimitiveCyl(string name, Transform parent, Vector3 lp, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localScale = scale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void CreateSignTMP(string name, Transform parent, string txt, Vector3 lp, Vector2 size, float fontSize, Color col, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = rot;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = txt;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = col;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = size;
        }

        private static void BuildAllKenyanNtsaSpeedCheckpoints(
            Transform parent, GameObject policeOfficer,
            Material matSignDark, Material matSteel, Material matWarnYellow, Material matRedStop)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            Material matWhiteBody = MakeMat("NtsaPoliceWhite", urpLit, new Color(0.93f, 0.94f, 0.95f), 0.72f, 0.14f);
            Material matNavyTrim = MakeMat("NtsaPoliceNavy", urpLit, new Color(0.08f, 0.18f, 0.42f), 0.55f, 0.25f);
            Material matConeOrg = MakeMat("NtsaConeOrange", urpLit, new Color(0.98f, 0.42f, 0.04f), 0.35f, 0.02f);
            Material matBeacRed = MakeMat("NtsaBeaconRed", urpLit, new Color(1.0f, 0.12f, 0.08f), 0.80f, 0.0f);
            matBeacRed.EnableKeyword("_EMISSION");
            matBeacRed.SetColor("_EmissionColor", new Color(1.0f, 0.12f, 0.08f) * 3.8f);
            Material matBeacBlue = MakeMat("NtsaBeaconBlue", urpLit, new Color(0.10f, 0.42f, 1.0f), 0.80f, 0.0f);
            matBeacBlue.EnableKeyword("_EMISSION");
            matBeacBlue.SetColor("_EmissionColor", new Color(0.10f, 0.42f, 1.0f) * 3.8f);

            var ntsaRoot = new GameObject("Kenya_NTSA_Highway_Speed_Checkpoints").transform;
            ntsaRoot.SetParent(parent, false);

            // 5 Iconic Off-Road Kenyan Highway NTSA Speed Radar Checkpoints (100% off the tarmac shoulder!)
            (int hubIdx, float arcOff, string label, float limitKmh)[] sites =
            {
                (36, -240f, "SALAMA / MTITO NTSA CHECK", 80f),
                (32, -230f, "GILGIL / NAKURU NTSA CHECK", 80f),
                ( 3, -240f, "MAI MAHIU / NAROK NTSA CHECK", 80f),
                (23, -220f, "AHERO / KISUMU NTSA CHECK", 80f),
                (35, -220f, "TIMBOROA / ELDORET NTSA CHECK", 80f),
            };

            for (int i = 0; i < sites.Length; i++)
            {
                var (hubIdx, arcOff, label, limitKmh) = sites[i];
                if (hubIdx < 0 || hubIdx >= KenyaNetworkData.Hubs.Length) continue;
                var hub = KenyaNetworkData.Hubs[hubIdx];
                if (!KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, arcOff, out Vector3 rPt, out Vector3 rFwd)) continue;
                if (!KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(rPt.x, rPt.z), 48f)) continue;

                Vector3 rRight = Vector3.Cross(Vector3.up, rFwd).normalized;
                float yaw = Mathf.Atan2(rFwd.x, rFwd.z) * Mathf.Rad2Deg;
                // Place strictly OFF-ROAD on the highway shoulder (clear of tarmac edge — NEVER blocking any lane!)
                Vector3 pos = Vector3.zero;
                bool foundSpot = false;
                float[] shoulderTries = { 12.8f, -12.8f, 15.2f, -15.2f, 17.8f, -17.8f };
                for (int st = 0; st < shoulderTries.Length; st++)
                {
                    Vector3 cand = rPt + rRight * shoulderTries[st];
                    if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(cand.x, cand.z)) >= 2.0f)
                    {
                        pos = cand;
                        foundSpot = true;
                        break;
                    }
                }
                if (!foundSpot) continue;
                pos.y = KenyaNetworkData.GetElevationAt(pos.x, pos.z);

                var cpGo = new GameObject($"NTSA_Checkpoint_{i + 1}_{hub.name}");
                cpGo.transform.SetParent(ntsaRoot, false);
                cpGo.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

                var cp = cpGo.AddComponent<KenyaNtsaCheckpoint>();
                cp.checkpointName = label;
                cp.speedLimitKmh = limitKmh;

                // Parked Kenyan Police 4x4 Patrol Cruiser (compact solid silhouette + flashing red/blue lightbar!)
                var cruiser = new GameObject("KenyaPoliceNtsaCruiser").transform;
                cruiser.SetParent(cpGo.transform, false);
                cruiser.localPosition = new Vector3(0.5f, 0f, 0f);
                cruiser.localRotation = Quaternion.Euler(0f, -14f, 0f);
                CreatePrimitiveBox("BodyLo", cruiser, new Vector3(0f, 0.85f, 0f), new Vector3(2.0f, 0.82f, 4.6f), matWhiteBody, true);
                CreatePrimitiveBox("Stripe", cruiser, new Vector3(0f, 0.90f, 0f), new Vector3(2.04f, 0.22f, 4.64f), matNavyTrim, false);
                CreatePrimitiveBox("Cabin", cruiser, new Vector3(0f, 1.56f, -0.35f), new Vector3(1.82f, 0.72f, 2.55f), matWhiteBody, false);
                CreatePrimitiveBox("Glass", cruiser, new Vector3(0f, 1.58f, -0.35f), new Vector3(1.86f, 0.50f, 2.38f), matSignDark, false);
                var bRed = CreatePrimitiveBox("LightbarRed", cruiser, new Vector3(-0.34f, 2.02f, -0.20f), new Vector3(0.58f, 0.16f, 0.24f), matBeacRed, false);
                var bBlue = CreatePrimitiveBox("LightbarBlue", cruiser, new Vector3(0.34f, 2.02f, -0.20f), new Vector3(0.58f, 0.16f, 0.24f), matBeacBlue, false);
                cp.beaconRed = bRed.GetComponent<Renderer>();
                cp.beaconBlue = bBlue.GetComponent<Renderer>();

                // Shoulder reflective cones & speed radar tripod (off tarmac!)
                for (int k = 0; k < 3; k++)
                {
                    CreatePrimitiveCyl($"NtsaCone_{k}", cpGo.transform, new Vector3(-1.35f, 0.34f, -3.5f + k * 3.5f), new Vector3(0.32f, 0.34f, 0.32f), matConeOrg);
                }

                // Kenyan Traffic Police Officer beside radar tripod
                if (policeOfficer != null)
                {
                    var off = (GameObject)PrefabUtility.InstantiatePrefab(policeOfficer);
                    off.name = "NtsaTrafficOfficer";
                    off.transform.SetParent(cpGo.transform, false);
                    off.transform.localPosition = new Vector3(-0.95f, 0.02f, 2.6f);
                    off.transform.localRotation = Quaternion.Euler(0f, -80f, 0f);
                    StripIcosphereAndFindRightArm(off);
                }

                // High-Visibility Reflective Roadside Sign: "NTSA SPEED CHECK • MAX 80 KM/H"
                var signPost = new GameObject("NtsaSpeedSign").transform;
                signPost.SetParent(cpGo.transform, false);
                signPost.localPosition = new Vector3(0.2f, 0f, -14f);
                CreatePrimitiveCyl("PostL", signPost, new Vector3(-0.9f, 1.55f, 0f), new Vector3(0.10f, 1.55f, 0.10f), matSteel);
                CreatePrimitiveCyl("PostR", signPost, new Vector3(0.9f, 1.55f, 0f), new Vector3(0.10f, 1.55f, 0.10f), matSteel);
                CreatePrimitiveBox("Board", signPost, new Vector3(0f, 2.65f, 0f), new Vector3(2.4f, 1.35f, 0.10f), matWarnYellow, false);
                CreatePrimitiveBox("LimitBadge", signPost, new Vector3(0f, 2.38f, -0.07f), new Vector3(0.92f, 0.56f, 0.04f), matRedStop, false);
                CreateSignTMP("SignTxtF", signPost, $"NTSA SPEED CHECK\nMAX {limitKmh:0} KM/H", new Vector3(0f, 2.68f, -0.10f), new Vector2(2.25f, 1.25f), 2.2f, Color.black, Quaternion.identity);
                CreateSignTMP("SignTxtB", signPost, $"NTSA SPEED CHECK\nMAX {limitKmh:0} KM/H", new Vector3(0f, 2.68f, 0.10f), new Vector2(2.25f, 1.25f), 2.2f, Color.black, Quaternion.Euler(0f, 180f, 0f));
            }
        }

        private static Material MakeMat(string name, Shader sh, Color col, float smooth, float metal)
        {
            string path = $"Assets/KenyaStreetSim/Materials/M_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material MakePbrMat(string name, Shader sh, Color col, float smooth, float metal, Texture2D alb, Texture2D nrm, Vector2 tiling, float bumpScale = 1.0f)
        {
            var m = MakeMat(name, sh, col, smooth, metal);
            if (alb != null)
            {
                m.SetTexture("_BaseMap", alb);
                m.SetTextureScale("_BaseMap", tiling);
            }
            if (nrm != null)
            {
                m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_BumpMap", nrm);
                m.SetTextureScale("_BumpMap", tiling);
                m.SetFloat("_BumpScale", bumpScale);
            }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

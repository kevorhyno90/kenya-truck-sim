using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KenyaStreetSim.Editor
{
    /// <summary>
    /// Full Connected ETS2-Style Kenya ENA Coach Highway & 10-Town Map Builder:
    /// Builds all 6 connected Catmull-Rom PBR highways + 2 multi-exit roundabouts (ZERO speed bumps!),
    /// 2600m x 1500m multi-biome Kenyan terrain (Rift Valley, Tea Highlands, Tsavo, Lake Victoria, Indian Ocean),
    /// 10 living Kenyan ENA Coach hubs (Nairobi CBD + KICC, Narok, Bomet, Kisii, Migori/Sirare Border,
    /// Nakuru, Kericho, Kisumu Lakeside, Voi, Mombasa + Moi Ave Tusks Arch), 3 Rubis Petrol Stations,
    /// KeNHA directional overhead gantries, KPLC power lines, branching Acacia & Coastal Palm trees,
    /// 42 spline-following LHT passing vehicles, 50+ articulated pedestrians, Day/Sunset/Night cycle,
    /// live GPS minimap + interactive [M] Full Kenya Route Map, and switchable ENA Coach KDK 057M & EPH Isuzu FRR 90.
    /// </summary>
    public static class KenyaStreetTownBuilder
    {
        private const string ScenePath = "Assets/KenyaStreetSim/Scenes/KenyaTownStreets.unity";
        private const string MatFolder = "Assets/KenyaStreetSim/Materials";
        private const string SettingsFolder = "Assets/KenyaStreetSim/Settings";
        private const string VolumeProfilePath = "Assets/KenyaStreetSim/Settings/KenyaStreetVolumeProfile.asset";
        private const string SkyMatPath = "Assets/KenyaStreetSim/Materials/KenyaSky.mat";
        private const string OwnedCoachAssetPath = "Assets/KenyaStreetSim/ImportedModels/OwnedFleet/Savanna_Express_Coach_2026.glb";
        private const string CustomEnaCoachAssetPath = "Assets/KenyaStreetSim/ImportedModels/OwnedFleet/ENA_Coach_Custom_001.glb";
        private const string OwnedMarcopoloG8AssetPath = "Assets/KenyaStreetSim/ImportedModels/OwnedFleet/Marcopolo_Real_1800_DD.glb";
        private const string OwnedLorryAssetPath = "Assets/KenyaStreetSim/ImportedModels/OwnedFleet/Savanna_Parcel_Lorry_FRR.glb";
        private const string OwnedSemiTrailerAssetPath = "Assets/KenyaStreetSim/ImportedModels/OwnedFleet/Kenya_SemiTrailer_Transit.glb";
        private const string OwnedMatatuAssetPath = "Assets/KenyaStreetSim/ImportedModels/RealTraffic/Kenya_Matatu_14Seater_PSV.glb";
        private const string WorldKitFolder = "Assets/KenyaStreetSim/ImportedModels/KenyaWorldKit";
        private const string MegaPackFolder = "Assets/KenyaStreetSim/ImportedModels/KenyaMegaPack";
        private const string ManCoachAssetPath = "Assets/KenyaStreetSim/ImportedModels/KenyaMegaPack/MAN_Lions_Coach_KE.glb";
        private const string RealTreesFolder = "Assets/KenyaStreetSim/ImportedModels/KenyaRealTrees";
        private const string FloraTexFolder = "Assets/KenyaStreetSim/Textures/Flora";
        private const string ScaniaBusAssetPath = "Assets/KenyaStreetSim/ImportedModels/ScaniaTouring2026/Scania_Touring_2026.glb";
        private const string IsuzuFrrAssetPath = "Assets/KenyaStreetSim/ImportedModels/Fleet/Isuzu_FRR_Kenyan.glb";
        private const string IsuzuTxAssetPath = "Assets/KenyaStreetSim/ImportedModels/Fleet/Isuzu_TX_Lorry.glb";
        private const string MarcopoloG7AssetPath = "Assets/KenyaStreetSim/ImportedModels/Fleet/Marcopolo_G7_Volvo.glb";
        private const string MarcopoloExpressAssetPath = "Assets/KenyaStreetSim/ImportedModels/Fleet/Marcopolo_G7_1200_Express.glb";
        private const string YutongEts2AssetPath = "Assets/KenyaStreetSim/ImportedModels/Fleet/Yutong_ZK6888H_ETS2.glb";
        private const string RangeRoverAssetPath = "Assets/KenyaStreetSim/ImportedModels/Fleet/RangeRover_Sport_2018.fbx";
        private const string RealCoachHornAssetPath = "Assets/KenyaStreetSim/Audio/Horn_CoachBus_Real.ogg";
        private const string FallbackCoachHornAssetPath = "Assets/KenyaStreetSim/Audio/CoachAirHorn_Real.ogg";
        private const string RealCarHornAssetPath = "Assets/KenyaStreetSim/Audio/Horn_Car_Real.ogg";
        private const string RealCoachEngineAssetPath = "Assets/KenyaStreetSim/Audio/Engine_CoachBus_Real.ogg";
        private const string RealTruckEngineAssetPath = "Assets/KenyaStreetSim/Audio/Engine_IsuzuTruck_Real.ogg";
        private const string RealV8EngineAssetPath = "Assets/KenyaStreetSim/Audio/Engine_V8Diesel_Real.ogg";
        private const string RealRainWindowAssetPath = "Assets/KenyaStreetSim/Audio/Rain_RealWindow_PD.ogg";
        private const string RealPoliceSirenAssetPath = "Assets/KenyaStreetSim/Audio/PoliceSiren_Real.ogg";
        private const string RealBusDoorAssetPath = "Assets/KenyaStreetSim/Audio/BusDoor_Pneumatic_Real.ogg";
        private const string ImportedVehiclesFolder = "Assets/KenyaStreetSim/ImportedModels/Vehicles";
        private const string RealTrafficDropFolder = "Assets/KenyaStreetSim/ImportedModels/RealTraffic";
        private const string ImportedPeopleFolder = "Assets/KenyaStreetSim/ImportedModels/People";

        private static readonly string[] ShopNamesPrototype =
        {
            "SAFARICOM SHOP", "M-PESA AGENT", "JAVA HOUSE", "NAIVAS SUPERMARKET",
            "KCB BANK", "EQUITY BANK", "ARTCAFFE", "QUICKMART",
            "KENYA PHARMACY", "SIMBA ELECTRONICS", "ELDORET SPARES", "CARREFOUR EXPRESS",
            "UHURU BAKERY", "CO-OP BANK", "RIFT VALLEY OPTICS", "SAVANNAH GRILL"
        };

        private static readonly string[] ShopNamesCommercialSafe =
        {
            "SAFARITEL SHOP", "M-PAY AGENT", "HIGHLAND COFFEE", "NAVA MART",
            "K-BANK KENYA", "HERITAGE BANK", "SAVANNA CAFE", "SPEEDY MART",
            "KENYA PHARMACY", "SIMBA ELECTRONICS", "ELDORET SPARES", "METRO EXPRESS",
            "UHURU BAKERY", "UNITY BANK", "RIFT VALLEY OPTICS", "SAVANNAH GRILL"
        };

        private static string[] ShopNames =>
            KenyaCommercialManagerWindow.UseCommercialSafeBrands ? ShopNamesCommercialSafe : ShopNamesPrototype;

        private static Dictionary<string, Material> matCache;
        private static Shader urpLitShader;
        private static Shader urpParticleShader;
        private static List<GameObject> importedVehiclePrefabs;
        private static List<GameObject> realTrafficDropPrefabs;
        private static List<GameObject> importedPeoplePrefabs;

        private static Texture2D texTarmacAlb, texTarmacNrm;
        private static Texture2D texMurramAlb, texMurramNrm;
        private static Texture2D texSavannaAlb, texSavannaNrm;
        private static Texture2D texCabroAlb, texCabroNrm;
        private static Texture2D texPlasterAlb, texPlasterNrm;
        private static Texture2D texMabatiAlb, texMabatiNrm;
        private static Texture2D texBarkAlb, texBarkNrm;
        private static Texture2D texLeafCluster;
        private static Texture2D texTireAlb, texTireNrm;
        private static Texture2D texGlassAlb, texGlassNrm;
        private static Texture2D texOfficeFacadeAlb, texOfficeFacadeNrm;
        private static Texture2D texStationConcAlb, texStationConcNrm;
        private static Texture2D texBusContactShadow;
        private static Texture2D texKenyaBiomeMap, texTerrainMicroAlb, texTerrainMicroNrm;
        private static Texture2D texSkyDay, texSkySunset, texSkyNight;
        private static readonly List<Vector2> placedStationCenters = new();

        [MenuItem("Kenya Street Sim/Build Full Kenya ENA Coach Map")]
        public static string BuildKenyaTownScene()
        {
            placedStationCenters.Clear();
            EnsureFolders();
            KenyaPbrTextureGenerator.GenerateAllTextures();
            KenyaSculptedMeshFactory.BuildAllMeshes();
            KenyaOwnedTrafficMeshFactory.BuildAllMeshes();
            KenyaVegetationBuilder.ConfigureFloraTextures();
            LoadGeneratedTextures();
            DiscoverImportedModels();

            matCache = new Dictionary<string, Material>();
            urpLitShader = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLitShader == null)
            {
                throw new System.Exception("Universal Render Pipeline/Lit shader not found!");
            }
            urpParticleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? urpLitShader;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "KenyaTownStreets";

            var sunLight = ConfigureLightingAndPostProcessing(out var skyMat, out var skyProbe);
            var camObj = CreateMainCamera();

            var worldRoot = new GameObject("FullKenyaMapWorld");
            var streetLights = new List<Light>();
            var lampRenderers = new List<Renderer>();

            // 1. Full Multi-Biome 3D Terrain + Lake Victoria + Lake Naivasha + Indian Ocean + All 15 Highways + 10 Roundabouts
            var terrainCollider = BuildKenyaTerrainWaterAndHighways(worldRoot.transform);

            // 2. Nairobi CBD Traffic Light Intersection + KICC Skyline + Sidewalks + KPLC Power Lines + 20 Refuellable Petrol Stations
            var nairobiLight = BuildNairobiCbdCore(worldRoot.transform, streetLights, lampRenderers);

            // 3. Build All 41 Living Kenyan Towns (Curve-Aligned & Roundabout-Clear!) + 41 Verified Bus Stage Terminals
            var stages = BuildAllSixteenKenyaTownsAndStages(worldRoot.transform, streetLights, lampRenderers);

            // 4. KeNHA Directional Highway Gantries, 10 Roundabout Monuments, Sirare & Malaba Border Arches & Mombasa Crossed Tusks!
            BuildKenyaNationalLandmarksAndGantries(worldRoot.transform);

            // 5a. True Multi-Block Modern Cities (Nairobi, Kisumu, Nakuru, Eldoret, Mombasa), Elevated Superhighway Flyovers,
            //     Metallic Pedestrian Footbridges w/ Overhead Walkers, Banks/Malls on NFS-Closed Side Avenues,
            //     Highway Traveler Hotels (Narok, Mtito Andei, Kikopey, Kisii) & Schools with Crossing Guards + Kids!
            var matSharedTarmac = GetMat("KenyaHighwayTarmac", Palette.Hex("#969BA3"), 0.16f, 0f, null, texTarmacAlb, texTarmacNrm, new Vector2(1.4f, 1.4f), 1.55f);
            var matSharedWhite = GetMat("RoadLineWhite", Palette.RoadLineWhite, 0.15f);
            var matSharedYellow = GetMat("RoadLineYellow", Palette.RoadLineYellow, 0.18f);
            var matSharedCurb = GetMat("CurbStone", Palette.CurbStone, 0.22f, 0f, null, texPlasterAlb, texPlasterNrm, new Vector2(2f, 2f), 0.9f);
            var matSharedSteel = GetMat("GantrySteel", Palette.LampPostMetal, 0.55f, 0.78f);
            var matSharedSkyGl = GetMat("NairobiSkyscraperGlass", Color.white, 0.92f, 0.35f, null, texGlassAlb, texGlassNrm, new Vector2(5f, 14f), 1.0f);

            KenyaCityAndInfraBuilder.BuildAllCitiesFlyoversHotelsAndSchools(
                worldRoot.transform, matSharedTarmac, matSharedWhite, matSharedYellow, matSharedCurb, matSharedSkyGl, matSharedSteel,
                importedPeoplePrefabs, realTrafficDropPrefabs, streetLights);

            // 5b. Authentic Batched National Kenyan Forests & Vegetation (automatically clears ALL Hotels, Bus Stations, Petrol Stations & Schools!)
            Physics.SyncTransforms();
            int floraCount = KenyaVegetationBuilder.BuildAllKenyanVegetationAndForests(worldRoot.transform, terrainCollider);

            // 5c. 4 International Airports + Overhead Passing Jets, 10 Roadside Markets, Kericho/Chebilat Tea Plantations,
            //     Narok & Tsavo Animated Wildlife Crossings, and Climbing-Lane Escarpment Signage!
            KenyaWorldFeaturesBuilder.BuildAllKenyaWorldFeatures(worldRoot.transform, matSharedTarmac, matSharedWhite, matSharedSteel);

            // 5d. 12 Real Carved Flowing Kenyan River Bridges, Authentic Town Identities (Kisii/Daraja Mbili/Gusii Stadium,
            //     Mombasa Tusks, Kericho Tea Factory, Narok Mara Arch, Mai Mahiu Chapel & Viewpoint, SGR Viaduct),
            //     3 Seamless Nairobi Full-Map Gateways, 47 Town Welcome Signs & Automatic Curve Chevrons!
            KenyaRealLandmarksAndSignageBuilder.BuildAllRealKenyanLandmarksRiversAndSignage(worldRoot.transform);

            // 5e. Expand ALL 47 Kenyan towns with sprawling Rows 2-4 multi-story urban blocks (single batched mesh/town,
            //     strictly avoiding all roads, roundabouts, rivers, ENA terminals, petrol stations, garages, hotels & schools!)
            KenyaUrbanTownExpansionBuilder.BuildAllExpandedKenyanUrbanTowns(worldRoot.transform);

            // 6. Regional Living Kenyan AI Traffic (Moving City Jams, Boda-Bodas, Kisumu/Mombasa Tuk-Tuks, Highland Milk Tankers,
            //    Coaches, Lorries, Matatus & Non-Drivable AI Kenya Police Patrol Cruisers!)
            int trafficCount = BuildFullKenyaSplineTraffic(worldRoot.transform);

            // Static Police Roadblocks REMOVED per user preference — Kenya Police now perform live highway patrols in AI cruisers!
            int roadblockCount = 0;

            // 7. Real 3D Sidewalk-Only Nairobi Pedestrians + Living Crowds across 16 Major Kenyan Towns & Markets!
            BuildNairobiPedestrians(worldRoot.transform, nairobiLight);
            BuildLivingKenyanTownCrowds(worldRoot.transform);

            // 8. PLAYABLE LONG-DISTANCE FLAGSHIP COACHES ONLY: Scania MF 1200 & MAN Lion's Coach!
            //    Start parked cleanly INSIDE Nairobi Main Off-Road Bus Station Departure Bay (NOT on the road!)
            var fleetRoot = new GameObject("PlayerFleet");
            Vector3 startPos = (stages != null && stages.Length > 0 && stages[0] != null && stages[0].departureSpawnAnchor != null)
                ? stages[0].departureSpawnAnchor.position
                : new Vector3(-25f, KenyaNetworkData.GetElevationAt(-25f, 120f) + 0.35f, 120f);
            startPos.y = Mathf.Max(startPos.y, KenyaNetworkData.GetElevationAt(startPos.x, startPos.z) + 0.35f);
            var matSharedTire = GetMat("TireRubberPBR", Color.white, 0.22f, 0f, null, texTireAlb, texTireNrm, new Vector2(1f, 3f), 1.3f);
            var matSharedRim = GetMat("WheelRimAlcoa", Palette.WheelRimAlloy, 0.92f, 0.92f);
            var matSharedHead = GetMat("HeadlightWarm", Palette.HeadlightWarm, 0.85f, 0f, Palette.HeadlightWarm * 1.6f);
            var matSharedTail = GetMat("TaillightRed", Palette.TaillightRed, 0.7f, 0f, Palette.TaillightRed * 1.2f);
            var matSharedInd = GetMat("IndicatorAmber", Palette.UiAccentAmber, 0.7f, 0f, Color.black);
            var matSharedPlate = GetMat("PlateYellow", Palette.PlateYellow, 0.45f);
            var matSharedInt = GetMat("CabInterior", Palette.CabInterior, 0.28f);
            var matSharedBlk = GetMat("EnaStripeBlackGloss", Palette.EnaStripeBlack, 0.75f, 0.12f);
            var matSharedChr = GetMat("EnaChrome", Palette.EnaChrome, 0.96f, 0.94f);

            var fleetList = new List<KenyaStreetVehicle>();

            // Coach #1: SCANIA MF 1200 (Flagship Long-Distance Kenyan Coach!)
            var scaniaMf1200 = BuildEnaCoach(fleetRoot.transform, startPos);
            if (scaniaMf1200 != null)
            {
                scaniaMf1200.name = "Scania_MF1200_KDK057M";
                scaniaMf1200.displayName = "Scania MF 1200 (KDK 057M)";
                scaniaMf1200.jobRole = KenyaStreetVehicle.VehicleJobRole.BusPassenger;
                fleetList.Add(scaniaMf1200);
            }

            // Coach #2: MAN LION'S COACH (Flagship Long-Distance Kenyan MAN Bus!)
            var manCoach = BuildImportedModVehicle(
                fleetRoot.transform, startPos, ManCoachAssetPath,
                "MAN_Lions_Coach_KDM700N", "MAN Lion's Coach (KDM 700N)", "KDM 700N",
                isCoach: true, targetLength: 13.8f, massKg: 11600f, motorTorque: 4500f, maxSpeedKmh: 114f,
                extraYawDeg: 0f, matSharedTire, matSharedRim, matSharedHead, matSharedTail, matSharedInd, matSharedPlate, matSharedInt, matSharedBlk, matSharedChr);
            if (manCoach != null)
            {
                manCoach.jobRole = KenyaStreetVehicle.VehicleJobRole.BusPassenger;
                // Bind real Blender MAN steering wheel directly so the Captain sits 100% IN HIS SEAT gripping the wheel!
                foreach (var t in manCoach.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "SteeringWheel_MAN")
                    {
                        manCoach.steeringWheelVisual = t;
                        manCoach.steeringWheelSpinAxis = Vector3.forward;
                        if (manCoach.cockpitCameraAnchor != null)
                        {
                            Vector3 swLocal = manCoach.transform.InverseTransformPoint(t.position);
                            manCoach.cockpitCameraAnchor.localPosition = new Vector3(swLocal.x, swLocal.y + 0.34f, swLocal.z - 0.36f);
                        }
                        break;
                    }
                }
                fleetList.Add(manCoach);
            }

            // Coach #3: REAL MARCOPOLO PARADISO 1800 DD (8x2 Double-Decker Coach!)
            var marcopoloG8 = BuildImportedModVehicle(
                fleetRoot.transform, startPos, OwnedMarcopoloG8AssetPath,
                "Marcopolo_G8_1800DD_KDN800M", "Marcopolo Paradiso 1800 DD (KDN 800M)", "KDN 800M",
                isCoach: true, targetLength: 14.45f, massKg: 14500f, motorTorque: 5600f, maxSpeedKmh: 120f,
                extraYawDeg: 0f, matSharedTire, matSharedRim, matSharedHead, matSharedTail, matSharedInd, matSharedPlate, matSharedInt, matSharedBlk, matSharedChr);
            if (marcopoloG8 != null)
            {
                marcopoloG8.jobRole = KenyaStreetVehicle.VehicleJobRole.BusPassenger;
                marcopoloG8.antiRollStiffness = 26000f;
                fleetList.Add(marcopoloG8);
            }

            // Attach Real ETS2 3D Sculpted Backlit Dashboard + Opening Luggage Bays + Modern Painted Accents + Real Cabin to BOTH Playable Coaches!
            var ets2DashPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{MegaPackFolder}/Kenya_ETS2_Bus_Dashboard.glb");
            var matModNavy = GetMat("CoachModNavy", Palette.Hex("#0E2858"), 0.80f, 0.38f);
            var matModCrimson = GetMat("CoachModCrimson", Palette.Hex("#B81422"), 0.82f, 0.32f);
            var matModGold = GetMat("CoachModGold", Palette.Hex("#F2BA22"), 0.85f, 0.65f);
            var matLugDark = GetMat("CoachLugDark", Palette.Hex("#181A1F"), 0.25f, 0.10f);

            for (int fi = 0; fi < fleetList.Count; fi++)
            {
                var veh = fleetList[fi];
                if (veh == null) continue;

                // 1. Attach the COMPLETE Verified Panoramic ETS2 3D Coach Cockpit (live Speedo/RPM needles, 6 illuminated
                //    labeled rocker switches, 7 glowing telltales, Trip Computer LCD, Nav Controls Monitor, animated stalks,
                //    red AIR BRAKE lever, gear shifter, sculpted brand steering wheel, flat-parked dual wipers, BOTH live
                //    symmetrical side mirrors & high panoramic sightline OVER the dash!) to ALL 3 playable coaches!
                if (ets2DashPrefab != null)
                {
                    string brandBadge = fi == 0 ? "SCANIA" : (fi == 1 ? "MAN" : "MARCOPOLO");
                    string shortTitle = fi == 0 ? "SCANIA MF 1200" : (fi == 1 ? "MAN LION'S COACH" : "MARCOPOLO 1800 DD");
                    AttachUnifiedPanoramicEts2Cockpit(veh, ets2DashPrefab, brandBadge, shortTitle, matSharedBlk, matSharedChr);
                }

                // 2. Keep ALL 3 playable coaches clean & 100% stock-fitted (ZERO protruding colored planks, fake red spoilers, or sticking-out luggage boxes!):
                //    - Bus 0 (Scania): flush factory RAL-9016 white under-floor bay flaps seated cleanly inside body plane (-1.248f)
                //    - Bus 1 (MAN): ALREADY has its own built-in stock Blender LuggageHinge_L1/L2 & LuggageBayFloor/Ceiling/BackWall!
                //    - Bus 2 (Marcopolo): flush charcoal recessed bay flaps seated cleanly at real wall plane (-1.268f)
                var matBayScaniaWhite = GetMat("CoachBayScaniaWhite", new Color(0.92f, 0.93f, 0.94f), 0.72f, 0.12f);
                var matBayCharcoal = GetMat("CoachBayCharcoal", new Color(0.18f, 0.21f, 0.26f), 0.76f, 0.28f);
                var matBaySealRubber = GetMat("CoachBayRubberSeal", new Color(0.06f, 0.065f, 0.075f), 0.18f, 0.04f);

                if (fi == 0)
                {
                    var lugBayRoot = new GameObject("Scania_FlushUnderfloorLuggageBays").transform;
                    lugBayRoot.SetParent(veh.transform, false);

                    // Flush factory-white under-floor luggage bay hinges fitted seamlessly to Scania's real body line (X = -1.252f, ZERO external planks or fake spoiler!)
                    var bayLightGo = new GameObject("LuggageBayInteriorLight");
                    bayLightGo.transform.SetParent(lugBayRoot, false);
                    bayLightGo.transform.localPosition = new Vector3(-0.98f, 1.24f, 0.30f);
                    var bayLight = bayLightGo.AddComponent<Light>();
                    bayLight.type = LightType.Point; bayLight.color = new Color(1f, 0.92f, 0.78f); bayLight.range = 4.0f; bayLight.intensity = 0f; bayLight.shadows = LightShadows.None; bayLight.enabled = false;
                    var dw0 = veh.GetComponent<KenyaVehicleDoorAndWipers>();
                    if (dw0 != null) dw0.luggageBayInteriorLight = bayLight;

                    float[] lugZs = { 1.30f, -0.70f };
                    for (int l = 0; l < lugZs.Length; l++)
                    {
                        var hinge = new GameObject($"LuggageHinge_L{l + 1}").transform;
                        hinge.SetParent(lugBayRoot, false);
                        hinge.localPosition = new Vector3(-1.255f, 1.38f, lugZs[l]);
                        CreateBox($"LugDoorPanel_{l}", hinge, new Vector3(0.008f, -0.39f, 0f), new Vector3(0.014f, 0.76f, 1.94f), matBayScaniaWhite, false);
                        CreateBox($"LugDoorSeam_{l}", hinge, new Vector3(0.001f, -0.39f, 0.975f), new Vector3(0.010f, 0.76f, 0.014f), matBaySealRubber, false);
                        CreateBox($"LugDoorHandle_{l}", hinge, new Vector3(-0.004f, -0.66f, 0f), new Vector3(0.008f, 0.036f, 0.14f), matSharedChr, false);
                    }
                }
                else
                {
                    bool hasLugHinge = false;
                    foreach (var ct in veh.GetComponentsInChildren<Transform>(true))
                    {
                        if (ct.name.StartsWith("LuggageHinge_L")) { hasLugHinge = true; break; }
                    }
                    if (!hasLugHinge)
                    {
                        bool isMarcopolo = veh.name.IndexOf("Marcopolo", System.StringComparison.OrdinalIgnoreCase) >= 0;
                        float sideX = isMarcopolo ? -1.268f : -1.255f;
                        Material panelMat = isMarcopolo ? matBayCharcoal : matBayScaniaWhite;
                        float bayTopY = isMarcopolo ? 1.18f : 1.34f;
                        float bayH = isMarcopolo ? 0.64f : 0.72f;

                        var lugRoot = new GameObject("Coach_Underfloor_LuggageBays").transform;
                        lugRoot.SetParent(veh.transform, false);

                        var bayLightGo = new GameObject("LuggageBayInteriorLight");
                        bayLightGo.transform.SetParent(lugRoot, false);
                        bayLightGo.transform.localPosition = new Vector3(sideX + 0.28f, bayTopY - 0.12f, 0.25f);
                        var bayLight = bayLightGo.AddComponent<Light>();
                        bayLight.type = LightType.Point; bayLight.color = new Color(1f, 0.92f, 0.78f); bayLight.range = 4.0f; bayLight.intensity = 0f; bayLight.shadows = LightShadows.None; bayLight.enabled = false;
                        var dwC = veh.GetComponent<KenyaVehicleDoorAndWipers>();
                        if (dwC != null) dwC.luggageBayInteriorLight = bayLight;

                        float[] lugZs = { 1.20f, -0.70f };
                        for (int l = 0; l < lugZs.Length; l++)
                        {
                            var hinge = new GameObject($"LuggageHinge_L{l + 1}").transform;
                            hinge.SetParent(lugRoot, false);
                            hinge.localPosition = new Vector3(sideX, bayTopY, lugZs[l]);
                            CreateBox($"LugDoorPanel_{l}", hinge, new Vector3(0.008f, -bayH * 0.5f, 0f), new Vector3(0.014f, bayH - 0.02f, 1.86f), panelMat, false);
                            CreateBox($"LugDoorSeam_{l}", hinge, new Vector3(0.001f, -bayH * 0.5f, 0.935f), new Vector3(0.010f, bayH - 0.02f, 0.014f), matBaySealRubber, false);
                            CreateBox($"LugDoorHandle_{l}", hinge, new Vector3(-0.004f, -bayH + 0.12f, 0f), new Vector3(0.008f, 0.036f, 0.14f), matSharedChr, false);
                        }
                    }
                }

                if (veh.GetComponent<KenyaBusPassengerCabin>() == null)
                    veh.gameObject.AddComponent<KenyaBusPassengerCabin>();
                if (veh.GetComponent<KenyaBussidBusCustomizer>() == null)
                    veh.gameObject.AddComponent<KenyaBussidBusCustomizer>();
            }

            for (int fi = 1; fi < fleetList.Count; fi++)
            {
                fleetList[fi].gameObject.SetActive(false);
            }

            // 9. Runtime Systems: Real Field-Recorded Audio, Photorealistic Rain/Clouds, 3D GPS Guide, Time of Day, HUD, Map, Game Loop
            var sysRoot = new GameObject("KenyaStreetSystems");
            var audioSys = sysRoot.AddComponent<KenyaStreetAudio>();
            audioSys.realCoachEngineClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RealCoachEngineAssetPath);
            audioSys.realTruckEngineClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RealTruckEngineAssetPath);
            audioSys.realLandCruiserEngineClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RealV8EngineAssetPath);
            audioSys.realRainWindowClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RealRainWindowAssetPath);
            audioSys.realPoliceSirenClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RealPoliceSirenAssetPath);
            audioSys.realBusDoorClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RealBusDoorAssetPath);
            audioSys.realCoachHornClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RealCoachHornAssetPath)
                                      ?? AssetDatabase.LoadAssetAtPath<AudioClip>(FallbackCoachHornAssetPath);
            audioSys.realCarHornClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RealCarHornAssetPath);

            var weatherSys = sysRoot.AddComponent<KenyaWeatherSystem>();
            if (matCache.TryGetValue("KenyaHighwayTarmac", out var tarmacMat))
            {
                weatherSys.highwayTarmacMaterial = tarmacMat;
            }
            weatherSys.sunLight = sunLight;

            sysRoot.AddComponent<KenyaGpsRouteGuide>();

            var tod = sysRoot.AddComponent<KenyaTimeOfDay>();
            tod.sunLight = sunLight;
            tod.skyboxMaterial = skyMat;
            tod.daySkyPanoramic = texSkyDay;
            tod.sunsetSkyPanoramic = texSkySunset;
            tod.nightSkyPanoramic = texSkyNight;
            tod.streetPointLights = streetLights.ToArray();
            tod.lampGlowRenderers = lampRenderers.ToArray();

            var hud = sysRoot.AddComponent<KenyaStreetHUD>();
            var routeMap = sysRoot.AddComponent<KenyaRouteMapUI>();
            sysRoot.AddComponent<KenyaBusCareerManager>();
            sysRoot.AddComponent<KenyaEts2RouteAdvisor>();
            sysRoot.AddComponent<KenyaWorldPerformanceManager>();
            sysRoot.AddComponent<KenyaDriverWalkAround>();
            sysRoot.AddComponent<KenyaBussidGarageUI>();
            sysRoot.AddComponent<KenyaRouteRoadClosures>();
            sysRoot.AddComponent<KenyaBusMusicPlayer>();
            sysRoot.AddComponent<KenyaDynamicAccidentManager>();
            var ultraGfx = sysRoot.AddComponent<KenyaUltraGraphicsController>();
            ultraGfx.skyReflectionProbe = skyProbe;
            ultraGfx.contactShadowTexture = texBusContactShadow;
            var loop = sysRoot.AddComponent<StreetGameLoop>();
            loop.fleet = fleetList.ToArray();
            loop.stages = stages;
            loop.streetCamera = camObj.GetComponent<KenyaStreetCamera>();
            loop.hud = hud;
            loop.routeMap = routeMap;
            loop.startPosition = startPos;

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            SetBuildSettingsScene(ScenePath);
            KenyaHdGameViewConfigurator.ApplyFullHdCrispGameView(maximizeOnPlay: true, silent: true);

            int meshCount = Object.FindObjectsByType<MeshRenderer>().Length + Object.FindObjectsByType<SkinnedMeshRenderer>().Length;
            int defaultMatCount = CountDefaultMaterials();
            int housesOnRoad = AuditHousesOnRoad(worldRoot.transform);
            int stationsOnRoundabout = AuditStationsOnRoundabout(worldRoot.transform);
            int roadblocksNearRoundabout = AuditRoadblocksNearRoundabout(worldRoot.transform);
            int signsOnRoad = AuditSignsOnRoad(worldRoot.transform);
            int pedCount = Object.FindObjectsByType<KenyaPedestrianAI>().Length;
            string summary = $"Built 41-Town National Kenya Highway Map ({ScenePath}) | Towns={KenyaNetworkData.Hubs.Length} | Highways={KenyaNetworkData.Highways.Length} | Roundabouts={KenyaNetworkData.Roundabouts.Length} | Roadblocks={roadblockCount} (NearRbt={roadblocksNearRoundabout}) | SignsOnRoad={signsOnRoad} | Flora={floraCount} | Vehicles={trafficCount} (3D={importedVehiclePrefabs.Count}) | People={pedCount} (3D={importedPeoplePrefabs.Count}) | Renderers={meshCount} | HousesOnRoad={housesOnRoad} | StationsOnRoundabout={stationsOnRoundabout} | DefaultMaterials={defaultMatCount} | SpeedBumps=0";
            Debug.Log(summary);
            return summary;
        }

        private static void DiscoverImportedModels()
        {
            importedVehiclePrefabs = LoadModelsInFolder(ImportedVehiclesFolder);
            realTrafficDropPrefabs = LoadModelsInFolder(RealTrafficDropFolder);

            // Prefer realistic rigged Kenyan walking GLBs inside Resources/RealHumans before falling back to ImportedModels/People
            importedPeoplePrefabs = new List<GameObject>(8);
            for (int i = 0; i < 8; i++)
            {
                var realHuman = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/KenyaStreetSim/Resources/RealHumans/Kenya_Pax_Walking_{i}.glb");
                if (realHuman != null) importedPeoplePrefabs.Add(realHuman);
            }
            if (importedPeoplePrefabs.Count == 0)
            {
                importedPeoplePrefabs = LoadModelsInFolder(ImportedPeopleFolder);
            }
        }

        private static List<GameObject> LoadModelsInFolder(string folder)
        {
            var list = new List<GameObject>();
            if (!Directory.Exists(folder)) return list;
            string[] files = Directory.GetFiles(folder);
            System.Array.Sort(files);
            foreach (var f in files)
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext != ".glb" && ext != ".gltf" && ext != ".fbx" && ext != ".prefab" && ext != ".obj") continue;
                string assetPath = f.Replace("\\", "/");
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (go != null) list.Add(go);
            }
            return list;
        }

        private static int AuditHousesOnRoad(Transform worldRoot)
        {
            Physics.SyncTransforms();
            int violations = 0;
            foreach (var t in worldRoot.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Shop_") && !t.name.StartsWith("RubisStation_") && !t.name.StartsWith("PetrolStation_")) continue;
                var mainBlock = t.Find("MainBlock") ?? t.Find("ShopBuilding") ?? t.Find("BlenderKenyaDuka") ?? t.Find("BlenderKenyaPlaza") ?? t.Find("MartCollider");
                if (mainBlock == null) continue;
                var bc = mainBlock.GetComponent<BoxCollider>();
                float hx = bc != null ? bc.size.x * mainBlock.lossyScale.x * 0.5f : mainBlock.lossyScale.x * 0.5f;
                float hz = bc != null ? bc.size.z * mainBlock.lossyScale.z * 0.5f : mainBlock.lossyScale.z * 0.5f;
                if (!KenyaNetworkData.IsFootprintClearOfAllRoads(mainBlock.position, hx, hz, mainBlock.eulerAngles.y, 0.5f))
                {
                    violations++;
                }
            }
            return violations;
        }

        private static int AuditStationsOnRoundabout(Transform worldRoot)
        {
            int violations = 0;
            foreach (var stage in worldRoot.GetComponentsInChildren<BusStageZone>(true))
            {
                Vector2 p = new Vector2(stage.transform.position.x, stage.transform.position.z);
                if (!KenyaNetworkData.IsClearOfAllRoundabouts(p, 16f)) violations++;
            }
            foreach (var fuel in worldRoot.GetComponentsInChildren<KenyaFuelStationZone>(true))
            {
                Vector2 p = new Vector2(fuel.transform.position.x, fuel.transform.position.z);
                if (!KenyaNetworkData.IsClearOfAllRoundabouts(p, 18f)) violations++;
            }
            return violations;
        }

        private static int AuditRoadblocksNearRoundabout(Transform worldRoot)
        {
            int violations = 0;
            foreach (var rb in worldRoot.GetComponentsInChildren<KenyaPoliceRoadblock>(true))
            {
                Vector2 p = new Vector2(rb.transform.position.x, rb.transform.position.z);
                if (!KenyaNetworkData.IsClearOfAllRoundabouts(p, 75f)) violations++;
            }
            return violations;
        }

        private static int AuditSignsOnRoad(Transform worldRoot)
        {
            Physics.SyncTransforms();
            int violations = 0;
            foreach (var t in worldRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("ClimbingSign_") || t.name.StartsWith("WildSign_") ||
                    t.name.StartsWith("EcoSign_") || t.name == "KenyaBillboard" || t.name == "SignPost")
                {
                    Vector2 p = new Vector2(t.position.x, t.position.z);
                    if (KenyaNetworkData.DistanceToAnyTarmacEdge(p) < 0.8f) violations++;
                }
                else if (t.name.StartsWith("KenhaGantry_"))
                {
                    var legL = t.Find("LegL");
                    var legR = t.Find("LegR");
                    if (legL != null && KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(legL.position.x, legL.position.z)) < 0.5f) violations++;
                    if (legR != null && KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(legR.position.x, legR.position.z)) < 0.5f) violations++;
                }
            }
            return violations;
        }

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                "Assets/KenyaStreetSim",
                "Assets/KenyaStreetSim/Scenes",
                MatFolder,
                SettingsFolder,
                KenyaPbrTextureGenerator.TexFolder,
                KenyaSculptedMeshFactory.MeshFolder,
                "Assets/KenyaStreetSim/Meshes/Roads"
            };
            foreach (var d in dirs)
            {
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            }
            AssetDatabase.Refresh();
        }

        private static void LoadGeneratedTextures()
        {
            string tf = KenyaPbrTextureGenerator.TexFolder;
            string cc0 = $"{tf}/CC0_PBR";
            string u4k = $"{tf}/Ultra4K";

            // Prefer high-res 2K/4K CC0 PBR & Ultra4K architectural maps for razor-sharp Kenyan daylight clarity!
            texTarmacAlb = LoadFirstTex($"{cc0}/ETS2_KenyaTarmac_Albedo.jpg", $"{cc0}/CC0_Asphalt_Albedo.jpg", $"{cc0}/ACG_KenyaHighwayTarmac_Albedo.jpg", $"{tf}/Tarmac_Albedo.png");
            texTarmacNrm = LoadFirstTex($"{cc0}/CC0_Asphalt_Normal.jpg", $"{cc0}/ACG_KenyaHighwayTarmac_Normal.jpg", $"{tf}/Tarmac_Normal.png");
            texMurramAlb = LoadFirstTex($"{cc0}/CC0_KenyaRedMurram_Albedo.jpg", $"{tf}/Murram_Albedo.png");
            texMurramNrm = LoadFirstTex($"{cc0}/CC0_KenyaRedMurram_Normal.jpg", $"{tf}/Murram_Normal.png");
            texSavannaAlb = LoadFirstTex($"{cc0}/CC0_SavannaTerrain_Albedo.jpg", $"{cc0}/ACG_KenyaHighlandGrass_Albedo.jpg", $"{tf}/Murram_Albedo.png");
            texSavannaNrm = LoadFirstTex($"{cc0}/CC0_SavannaTerrain_Normal.jpg", $"{cc0}/ACG_KenyaHighlandGrass_Normal.jpg", $"{tf}/Murram_Normal.png");
            texCabroAlb = LoadFirstTex($"{cc0}/CC0_Cabro_Albedo.jpg", $"{tf}/Cabro_Albedo.png");
            texCabroNrm = LoadFirstTex($"{cc0}/CC0_Cabro_Normal.jpg", $"{tf}/Cabro_Normal.png");
            texPlasterAlb = LoadFirstTex($"{cc0}/CC0_Plaster_Albedo.jpg", $"{tf}/Plaster_Albedo.png");
            texPlasterNrm = LoadFirstTex($"{cc0}/CC0_Plaster_Normal.jpg", $"{tf}/Plaster_Normal.png");
            texMabatiAlb = LoadFirstTex($"{cc0}/ACG_KenyaMabatiRoof_Albedo.jpg", $"{cc0}/CC0_Mabati_Albedo.jpg", $"{tf}/Mabati_Albedo.png");
            texMabatiNrm = LoadFirstTex($"{cc0}/ACG_KenyaMabatiRoof_Normal.jpg", $"{cc0}/CC0_Mabati_Normal.jpg", $"{tf}/Mabati_Normal.png");
            texBarkAlb = LoadFirstTex($"{cc0}/CC0_Bark_Albedo.jpg", $"{tf}/Bark_Albedo.png");
            texBarkNrm = LoadFirstTex($"{cc0}/CC0_Bark_Normal.jpg", $"{tf}/Bark_Normal.png");
            texLeafCluster = AssetDatabase.LoadAssetAtPath<Texture2D>($"{tf}/LeafCluster_Albedo.png");
            texTireAlb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{tf}/TireTread_Albedo.png");
            texTireNrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{tf}/TireTread_Normal.png");
            texGlassAlb = LoadFirstTex($"{u4k}/WindowFacade_4K_Albedo.png", $"{tf}/WindowFacade_Albedo.png");
            texGlassNrm = LoadFirstTex($"{u4k}/WindowFacade_4K_Normal.png", $"{tf}/WindowFacade_Normal.png");
            texOfficeFacadeAlb = LoadFirstTex($"{u4k}/KenyaOfficeFacade_4K_Albedo.png", $"{cc0}/CC0_Plaster_Albedo.jpg");
            texOfficeFacadeNrm = LoadFirstTex($"{u4k}/KenyaOfficeFacade_4K_Normal.png", $"{cc0}/CC0_Plaster_Normal.jpg");
            texStationConcAlb = LoadFirstTex($"{u4k}/StationConcrete_4K_Albedo.png", $"{cc0}/CC0_Cabro_Albedo.jpg");
            texStationConcNrm = LoadFirstTex($"{u4k}/StationConcrete_4K_Normal.png", $"{cc0}/CC0_Cabro_Normal.jpg");
            texBusContactShadow = AssetDatabase.LoadAssetAtPath<Texture2D>($"{u4k}/BusContactShadow.png");
            texKenyaBiomeMap = AssetDatabase.LoadAssetAtPath<Texture2D>($"{tf}/KenyaBiomeMap.png");
            // Use neutral-centered TerrainMicroDetail_Albedo so _DETAIL_MULX2 adds crisp tactile grain without darkening green Kenyan highlands!
            texTerrainMicroAlb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{tf}/TerrainMicroDetail_Albedo.png");
            texTerrainMicroNrm = LoadFirstTex($"{cc0}/CC0_SavannaTerrain_Normal.jpg", $"{tf}/TerrainMicroDetail_Normal.png");

            texSkyDay = AssetDatabase.LoadAssetAtPath<Texture2D>($"{cc0}/Sky_KenyaDay_2k.hdr");
            texSkySunset = AssetDatabase.LoadAssetAtPath<Texture2D>($"{cc0}/Sky_KenyaSunset_2k.hdr");
            texSkyNight = AssetDatabase.LoadAssetAtPath<Texture2D>($"{cc0}/Sky_KenyaNight_2k.hdr");
        }

        private static Texture2D LoadFirstTex(params string[] paths)
        {
            for (int i = 0; i < paths.Length; i++)
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(paths[i]);
                if (t != null) return t;
            }
            return null;
        }

        private static Material GetMat(
            string key, Color color, float smoothness = 0.35f, float metallic = 0f,
            Color? emission = null, Texture2D albedoTex = null, Texture2D normalTex = null,
            Vector2? tiling = null, float bumpScale = 1f, bool alphaClipDoubleSided = false)
        {
            if (matCache.TryGetValue(key, out var cached) && cached != null) return cached;

            string path = $"{MatFolder}/M_{key}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urpLitShader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != urpLitShader)
            {
                mat.shader = urpLitShader;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);

            if (albedoTex != null)
            {
                mat.SetTexture("_BaseMap", albedoTex);
                mat.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
            }
            else mat.SetTexture("_BaseMap", null);

            if (normalTex != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normalTex);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.SetTextureScale("_BumpMap", tiling ?? Vector2.one);
            }
            else
            {
                mat.DisableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", null);
            }

            if (alphaClipDoubleSided)
            {
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.42f);
                mat.SetFloat("_Cull", 0f);
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.SetFloat("_AlphaClip", 0f);
                mat.SetFloat("_Cull", 2f);
                mat.renderQueue = -1;
            }

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);
            matCache[key] = mat;
            return mat;
        }

        private static Material GetTransparentGlassMat(string key, Color color)
        {
            string path = $"{MatFolder}/M_{key}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urpLitShader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.96f);
            mat.SetFloat("_Metallic", 0.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetParticleMat(string key, Color color)
        {
            string path = $"{MatFolder}/M_{key}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urpParticleShader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Light ConfigureLightingAndPostProcessing(out Material skyMat, out ReflectionProbe skyProbe)
        {
            var sunGo = new GameObject("Directional Light");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Palette.SunKey;
            sun.intensity = 1.88f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.86f;
            sun.shadowBias = 0.032f;
            sun.shadowNormalBias = 0.28f;
            sunGo.transform.rotation = Quaternion.Euler(46f, -38f, 0f);

            skyMat = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
            var panoShader = Shader.Find("Skybox/Panoramic");
            var procShader = Shader.Find("Skybox/Procedural");
            if (skyMat == null)
            {
                skyMat = new Material(texSkyDay != null && panoShader != null ? panoShader : procShader);
                AssetDatabase.CreateAsset(skyMat, SkyMatPath);
            }
            if (texSkyDay != null && panoShader != null)
            {
                skyMat.shader = panoShader;
                skyMat.SetTexture("_MainTex", texSkyDay);
                skyMat.SetColor("_Tint", Color.white);
                skyMat.SetFloat("_Exposure", 0.94f);
                skyMat.SetFloat("_Rotation", 28f);
                skyMat.SetFloat("_Mapping", 1f);   // Latitude Longitude Layout
                skyMat.SetFloat("_ImageType", 0f); // 360 Degrees
            }
            else
            {
                skyMat.shader = procShader;
                skyMat.SetColor("_SkyTint", Palette.SkyTint);
                skyMat.SetColor("_GroundColor", Palette.SkyGround);
                skyMat.SetFloat("_AtmosphereThickness", 0.72f);
                skyMat.SetFloat("_SunSize", 0.028f);
                skyMat.SetFloat("_Exposure", 1.28f);
            }
            EditorUtility.SetDirty(skyMat);

            RenderSettings.skybox = skyMat;
            RenderSettings.sun = sun;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.82f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.AmbientSky;
            RenderSettings.ambientEquatorColor = Palette.AmbientEquator;
            RenderSettings.ambientGroundColor = Palette.AmbientGround;
            // Ultra-clear equatorial Kenyan air with gentle atmospheric blue-haze depth over distant Rift hills!
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.75f, 0.85f, 0.96f, 1f);
            RenderSettings.fogDensity = 0.00018f;
            DynamicGI.UpdateEnvironment();

            // Use Unity's calibrated HDR Skybox reflection pipeline directly (avoids unbaked realtime probe cyan blowouts on glTFast meshes!)
            skyProbe = null;

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }
            // Strip any null/orphaned entries and persist every VolumeComponent as an attached sub-asset!
            profile.components.RemoveAll(c => c == null);
            T EnsureOverride<T>() where T : VolumeComponent
            {
                if (!profile.TryGet<T>(out var comp) || comp == null)
                {
                    comp = profile.Add<T>(true);
                    comp.hideFlags = HideFlags.HideInHierarchy;
                    AssetDatabase.AddObjectToAsset(comp, profile);
                }
                comp.active = true;
                return comp;
            }

            var tm = EnsureOverride<Tonemapping>();
            tm.mode.overrideState = true;
            tm.mode.value = TonemappingMode.ACES;

            var bl = EnsureOverride<Bloom>();
            bl.threshold.overrideState = true;
            bl.threshold.value = 1.12f;
            bl.intensity.overrideState = true;
            bl.intensity.value = 0.24f;
            bl.scatter.overrideState = true;
            bl.scatter.value = 0.56f;

            var vig = EnsureOverride<Vignette>();
            vig.intensity.overrideState = true;
            vig.intensity.value = 0.13f;
            vig.smoothness.overrideState = true;
            vig.smoothness.value = 0.38f;

            var ca = EnsureOverride<ColorAdjustments>();
            ca.saturation.overrideState = true;
            ca.saturation.value = 6f;
            ca.contrast.overrideState = true;
            ca.contrast.value = 13f;
            ca.postExposure.overrideState = true;
            ca.postExposure.value = 0.12f;

            var wb = EnsureOverride<WhiteBalance>();
            wb.temperature.overrideState = true;
            wb.temperature.value = 5f;
            wb.tint.overrideState = true;
            wb.tint.value = 0f;

            var st = EnsureOverride<SplitToning>();
            st.shadows.overrideState = true;
            st.shadows.value = new Color(0.76f, 0.84f, 0.96f, 1f);
            st.highlights.overrideState = true;
            st.highlights.value = new Color(1.00f, 0.96f, 0.88f, 1f);
            st.balance.overrideState = true;
            st.balance.value = 8f;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;
            return sun;
        }

        private static GameObject CreateMainCamera()
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            float nbiY = KenyaNetworkData.GetElevationAt(4.5f, 84f);
            camGo.transform.position = new Vector3(4.5f, nbiY + 5.8f, 84f);
            camGo.transform.LookAt(new Vector3(-9f, nbiY + 3.2f, 142f));

            var cam = camGo.AddComponent<Camera>();
            cam.allowHDR = true;
            cam.allowMSAA = true;
            cam.fieldOfView = 54f;
            cam.nearClipPlane = 0.12f;
            cam.farClipPlane = 1600f;

            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            // Crisp SMAA High instead of blurry FXAA so roads, text, vehicles & mirrors stay razor-sharp!
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;

            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<KenyaStreetCamera>();
            return camGo;
        }

        private static Collider BuildKenyaTerrainWaterAndHighways(Transform parent)
        {
            // National Republic of Kenya Ecological Biome Terrain:
            // UV0 samples KenyaBiomeMap.png (1:1 exact Kenyan forests, Kericho/Chebilat tea green, Rift savanna, Tsavo red earth, coastal sand)
            // + URP Lit _DETAIL_MULX2 adds crisp per-meter grass/soil micro-grain & normal relief across every square meter!
            var matTerrain = GetMat("RiftMurramTerrain", Color.white, 0.08f, 0f, null, texKenyaBiomeMap ?? texSavannaAlb, null, Vector2.one, 1.0f);
            if (texTerrainMicroAlb != null || texTerrainMicroNrm != null)
            {
                matTerrain.EnableKeyword("_DETAIL_MULX2");
                // Crisp neutral-albedo micro-grain + 2K savanna normal relief -> lush bright green highlands & tactile Rift hills!
                Vector2 detailTile = new Vector2(520f, 360f);
                if (texTerrainMicroAlb != null)
                {
                    matTerrain.SetTexture("_DetailAlbedoMap", texTerrainMicroAlb);
                    matTerrain.SetTextureScale("_DetailAlbedoMap", detailTile);
                    matTerrain.SetFloat("_DetailAlbedoMapScale", 0.85f);
                }
                if (texTerrainMicroNrm != null)
                {
                    matTerrain.SetTexture("_DetailNormalMap", texTerrainMicroNrm);
                    matTerrain.SetTextureScale("_DetailNormalMap", detailTile);
                    matTerrain.SetFloat("_DetailNormalMapScale", 1.70f);
                }
                EditorUtility.SetDirty(matTerrain);
            }
            var matTarmac = GetMat("KenyaHighwayTarmac", Palette.Hex("#969BA3"), 0.16f, 0f, null, texTarmacAlb, texTarmacNrm, new Vector2(1.4f, 1.4f), 1.55f);
            var matMurramShoulder = GetMat("KenyaMurramShoulder", Color.white, 0.10f, 0f, null, texMurramAlb, texMurramNrm, Vector2.one, 1.3f);
            var matWhiteLine = GetMat("RoadLineWhite", Palette.RoadLineWhite, 0.15f);
            var matYellowLine = GetMat("RoadLineYellow", Palette.RoadLineYellow, 0.18f);
            var matCurb = GetMat("CurbStone", Palette.CurbStone, 0.22f, 0f, null, texPlasterAlb, texPlasterNrm, new Vector2(2f, 2f), 0.9f);
            var matGrass = GetMat("RoundaboutLawn", Palette.GrassVerge, 0.12f);
            var matLakeWater = GetMat("LakeVictoriaWater", Palette.Hex("#1E6EA1"), 0.92f, 0.12f);
            var matOceanWater = GetMat("IndianOceanWater", Palette.Hex("#1289A7"), 0.94f, 0.15f);

            // 1. Full 3840m x 2460m 3D-Elevation Multi-Biome National Kenya Terrain (Sori/Migori/Kisumu/Malaba/Kitale -> Nairobi -> Mombasa/Malindi)
            var terrainGo = CreateCustomMesh("FullKenyaTerrainHills", parent, Vector3.zero, Quaternion.identity, Vector3.one, KenyaSculptedMeshFactory.RiftValleyTerrainMesh, matTerrain, withMeshCollider: true);
            terrainGo.isStatic = true;

            // Deep invisible safety physics floor well below carved coastal creek & river beds (never pokes through water!)
            float ms = KenyaNetworkData.MapScale;
            var subfloor = CreateBox("KenyaPhysicsSubfloor", parent, new Vector3(-360f * ms, -18.0f, 570f * ms), new Vector3(4400f * ms, 0.5f, 2900f * ms), matTerrain, withCollider: true);
            var sfMr = subfloor.GetComponent<MeshRenderer>();
            if (sfMr != null) Object.DestroyImmediate(sfMr);

            // Shimmering Lake Victoria, Lake Naivasha, Lake Nakuru & Indian Ocean scaled 1:1 with KenyaNetworkData.MapScale!
            // Each lake's elevation is clamped below every nearby road edge so water NEVER floods A104/C88 or any highway!
            float SafeLakeWaterY(Vector2 center, float sizeX, float sizeZ, float defaultY, float roadMargin, float scanEdgeDist)
            {
                float safeY = defaultY;
                const int steps = 28;
                float hx = sizeX * 0.5f, hz = sizeZ * 0.5f;
                for (int iz = 0; iz <= steps; iz++)
                {
                    float z = Mathf.Lerp(center.y - hz, center.y + hz, iz / (float)steps);
                    for (int ix = 0; ix <= steps; ix++)
                    {
                        float x = Mathf.Lerp(center.x - hx, center.x + hx, ix / (float)steps);
                        Vector2 pt = new(x, z);
                        if (KenyaNetworkData.DistanceToAnyTarmacEdge(pt) < scanEdgeDist)
                        {
                            float maxAllowed = KenyaNetworkData.GetElevationAt(pt) - roadMargin;
                            if (maxAllowed < safeY) safeY = maxAllowed;
                        }
                    }
                }
                return safeY;
            }

            Vector2 vicXZ = new(-2120f * ms, 340f * ms);
            float vicY = SafeLakeWaterY(vicXZ, 540f * ms, 1360f * ms, 0.35f, 0.50f, 18f);
            CreateBox("LakeVictoriaWaterPlane", parent, new Vector3(vicXZ.x, vicY, vicXZ.y), new Vector3(540f * ms, 0.2f, 1360f * ms), matLakeWater, false);

            Vector2 winXZ = new(-1690f * ms, 660f * ms);
            float winY = SafeLakeWaterY(winXZ, 260f * ms, 230f * ms, 0.32f, 0.50f, 18f);
            CreateBox("WinamGulfWaterPlane", parent, new Vector3(winXZ.x, winY, winXZ.y), new Vector3(260f * ms, 0.2f, 230f * ms), matLakeWater, false);

            // Real geography: Lake Naivasha sits cleanly WEST of C88/A104 in the Rift floor; Lake Nakuru sits SOUTH-WEST of A104!
            Vector2 naivXZ = KenyaNetworkData.ScaleXZ(-355f, 415f);
            float naivY = SafeLakeWaterY(naivXZ, 92f * ms, 72f * ms, KenyaNetworkData.GetElevationAt(naivXZ) - 0.28f, 2.6f, 48f);
            CreateBox("LakeNaivashaWaterPlane", parent, new Vector3(naivXZ.x, naivY, naivXZ.y), new Vector3(92f * ms, 0.2f, 72f * ms), matLakeWater, false);

            Vector2 nakuXZ = KenyaNetworkData.ScaleXZ(-445f, 535f);
            float nakuY = SafeLakeWaterY(nakuXZ, 95f * ms, 70f * ms, KenyaNetworkData.GetElevationAt(nakuXZ) - 0.28f, 2.6f, 48f);
            CreateBox("LakeNakuruWaterPlane", parent, new Vector3(nakuXZ.x, nakuY, nakuXZ.y), new Vector3(95f * ms, 0.2f, 70f * ms), matLakeWater, false);

            Vector2 msaXZ = new(1265f * ms, -385f * ms);
            float msaY = SafeLakeWaterY(msaXZ, 540f * ms, 480f * ms, 0.28f, 0.50f, 18f);
            CreateBox("IndianOceanMombasaPlane", parent, new Vector3(msaXZ.x, msaY, msaXZ.y), new Vector3(540f * ms, 0.2f, 480f * ms), matOceanWater, false);

            Vector2 mldXZ = new(1435f * ms, 35f * ms);
            float mldY = SafeLakeWaterY(mldXZ, 360f * ms, 700f * ms, 0.28f, 0.50f, 18f);
            CreateBox("IndianOceanMalindiPlane", parent, new Vector3(mldXZ.x, mldY, mldXZ.y), new Vector3(360f * ms, 0.2f, 700f * ms), matOceanWater, false);

            // 2. Smooth 3D Catmull-Rom Extruded Variable-Width PBR Highways (2-Lane, 3-Lane Climbing & 6-Lane City!) + 10 Roundabouts!
            KenyaRoadSplineBuilder.BuildAllHighwayAndRoundaboutGeometry(
                parent, matTarmac, matMurramShoulder, matWhiteLine, matYellowLine, matCurb, matGrass);
            return terrainGo.GetComponent<Collider>();
        }

        private static void SampleA2AtZ(List<Vector3> a2Pts, KenyaNetworkData.HighwayDef a2Def, float z, out Vector3 pt, out Vector3 fwd, out Vector3 right, out float hw)
        {
            if (a2Pts == null || a2Pts.Count < 2)
            {
                pt = new Vector3(0f, KenyaNetworkData.GetElevationAt(0f, z), z);
                fwd = Vector3.forward;
                right = Vector3.right;
                hw = 10.8f;
                return;
            }
            int bestI = 0;
            float bestDz = float.MaxValue;
            for (int i = 0; i < a2Pts.Count - 1; i++)
            {
                float za = a2Pts[i].z, zb = a2Pts[i + 1].z;
                if ((z >= za && z <= zb) || (z >= zb && z <= za))
                {
                    float t = Mathf.Abs(zb - za) > 0.001f ? Mathf.Clamp01((z - za) / (zb - za)) : 0f;
                    pt = Vector3.Lerp(a2Pts[i], a2Pts[i + 1], t);
                    Vector3 d = a2Pts[i + 1] - a2Pts[i];
                    d.y = 0f;
                    fwd = d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
                    right = Vector3.Cross(Vector3.up, fwd).normalized;
                    pt.y = KenyaNetworkData.GetElevationAt(pt.x, pt.z);
                    hw = KenyaNetworkData.GetRoadHalfWidthAt(a2Def, new Vector2(pt.x, pt.z));
                    return;
                }
                float dz = Mathf.Abs(za - z);
                if (dz < bestDz) { bestDz = dz; bestI = i; }
            }
            int i0 = Mathf.Clamp(bestI, 0, a2Pts.Count - 2);
            pt = a2Pts[bestI];
            pt.z = z;
            pt.y = KenyaNetworkData.GetElevationAt(pt.x, pt.z);
            Vector3 fd = a2Pts[i0 + 1] - a2Pts[i0];
            fd.y = 0f;
            fwd = fd.sqrMagnitude > 0.0001f ? fd.normalized : Vector3.forward;
            right = Vector3.Cross(Vector3.up, fwd).normalized;
            hw = KenyaNetworkData.GetRoadHalfWidthAt(a2Def, new Vector2(pt.x, pt.z));
        }

        private static StreetTrafficLight BuildNairobiCbdCore(Transform parent, List<Light> pointLights, List<Renderer> glowRenderers)
        {
            var cbd = new GameObject("Nairobi_CBD_Core").transform;
            cbd.SetParent(parent, false);

            var matCabro = GetMat("CabroSidewalk", Color.white, 0.22f, 0f, null, texCabroAlb, texCabroNrm, new Vector2(2f, 24f), 1.2f);
            var matCurb = GetMat("CurbStone", Palette.CurbStone, 0.22f, 0f, null, texPlasterAlb, texPlasterNrm, new Vector2(1f, 20f), 0.9f);
            var matWhite = GetMat("RoadLineWhite", Palette.RoadLineWhite, 0.15f);
            var matPole = GetMat("LampPostMetal", Palette.LampPostMetal, 0.55f, 0.75f);
            var matLampGlow = GetMat("LampGlow", Palette.LampGlow, 0.6f, 0f, Palette.LampGlow * 0.5f);
            var matHousing = GetMat("SignalHousing", Palette.SignalHousing, 0.35f, 0.3f);
            var matLens = GetMat("SignalLensBase", Palette.SignalOff, 0.7f, 0.1f, Color.black);
            var matBark = GetMat("AcaciaBarkPBR", new Color(0.76f, 0.70f, 0.62f), 0.08f, 0f, null, texBarkAlb, texBarkNrm, new Vector2(1f, 3f), 1.35f);
            var texAcaciaReal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FloraTexFolder}/Foliage_Acacia_Canopy.png") ?? texLeafCluster;
            var texJacarandaReal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FloraTexFolder}/Foliage_Jacaranda_Blossom.png") ?? texLeafCluster;
            var matLeaf = GetMat("NairobiAcaciaRealLeaf", new Color(0.95f, 0.98f, 0.90f), 0.14f, 0f, null, texAcaciaReal, null, Vector2.one, 1f, alphaClipDoubleSided: true);
            var matJacarandaLeaf = GetMat("NairobiJacarandaRealLeaf", Color.white, 0.16f, 0f, null, texJacarandaReal, null, Vector2.one, 1f, alphaClipDoubleSided: true);
            var realAcaciaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{RealTreesFolder}/Kenya_Tree_Acacia_Real.glb");
            var realJacarandaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{RealTreesFolder}/Kenya_Tree_Jacaranda_Real.glb");

            var a2Def = KenyaNetworkData.Highways[0];
            var a2Pts = KenyaNetworkData.SampleHighway(a2Def, 2.0f);
            var matApron = GetMat("NairobiUrbanPlazaApron", new Color(0.56f, 0.57f, 0.56f), 0.16f, 0f, null, texStationConcAlb ?? texCabroAlb, texStationConcNrm ?? texCabroNrm, new Vector2(4f, 4f), 0.9f);
            var matKenhaGreen = GetMat("KeNhaGantryGreen", Palette.Hex("#0B5A30"), 0.28f, 0.08f);
            var matMedianWhite = GetMat("KeNhaMedianWhite", new Color(0.92f, 0.93f, 0.94f), 0.20f);

            // True spline-following interlocking Cabro sidewalks, curbs, urban plaza aprons & KeNHA central median
            // along Nairobi's grand 6-Lane Uhuru / Haile Selassie Boulevard (Z = -120 .. +468 right up to Nairobi Interchange Rbt!)
            bool IsSideAvenueMouth(float z) => Mathf.Abs(z - 45f) < 17f || Mathf.Abs(z - 208f) < 17f || Mathf.Abs(z - 345f) < 17f;
            bool IsNairobiDriveway(float z, int side) =>
                (side == -1 && Mathf.Abs(z - 120f) < 68f) || // Wakulima HQ Mega-Terminal wide flared mouth
                (side == 1 && Mathf.Abs(z - 92f) < 32f) ||   // Nairobi Petrol Station mouth
                IsSideAvenueMouth(z);

            const float segStep = 16f;
            int segCount = Mathf.RoundToInt((468f - (-120f)) / segStep);
            for (int seg = 0; seg < segCount; seg++)
            {
                float z0 = -120f + seg * segStep;
                float z1 = z0 + segStep;
                float zMid = (z0 + z1) * 0.5f;
                SampleA2AtZ(a2Pts, a2Def, z0, out Vector3 p0, out _, out Vector3 r0, out float hw0);
                SampleA2AtZ(a2Pts, a2Def, z1, out Vector3 p1, out _, out Vector3 r1, out float hw1);
                SampleA2AtZ(a2Pts, a2Def, zMid, out Vector3 pM, out _, out _, out _);
                if (!KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(pM.x, pM.z), 6f)) continue;

                // Sleek KeNHA central concrete median strip (alternating white & green curb blocks; opens cleanly at junctions!)
                // Note: rendered without blocking collider on Z so AI spline vehicles and emergency merges remain smooth
                bool openMedian = zMid > 432f || Mathf.Abs(zMid - 120f) < 62f || Mathf.Abs(zMid - 210f) < 22f || IsSideAvenueMouth(zMid);
                if (!openMedian)
                {
                    Vector3 mDir = p1 - p0;
                    float mLen = mDir.magnitude + 0.12f;
                    Quaternion mRot = Quaternion.LookRotation(mDir.normalized, Vector3.up);
                    var medMat = (seg % 2 == 0) ? matKenhaGreen : matMedianWhite;
                    var med = CreateBox($"NairobiMedian_{seg}", cbd, (p0 + p1) * 0.5f + Vector3.up * 0.12f, new Vector3(0.72f, 0.18f, mLen), medMat, false);
                    med.transform.rotation = mRot;
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    if (IsNairobiDriveway(zMid, side)) continue;
                    Vector3 c0 = p0 + r0 * (side * (hw0 + 0.42f));
                    Vector3 c1 = p1 + r1 * (side * (hw1 + 0.42f));
                    Vector3 cMid = (c0 + c1) * 0.5f;
                    if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(cMid.x, cMid.z)) < 0.15f) continue;

                    Vector3 cDir = c1 - c0;
                    float cLen = cDir.magnitude + 0.16f;
                    Quaternion cRot = Quaternion.LookRotation(cDir.normalized, Vector3.up);
                    var curb = CreateBox($"NairobiCurb_{seg}_{side}", cbd, cMid + Vector3.up * 0.08f, new Vector3(0.46f, 0.28f, cLen), matCurb, false);
                    curb.transform.rotation = cRot;

                    Vector3 w0 = p0 + r0 * (side * (hw0 + 3.45f));
                    Vector3 w1 = p1 + r1 * (side * (hw1 + 3.45f));
                    Vector3 wMid = (w0 + w1) * 0.5f;
                    float topY = cMid.y + 0.20f;
                    float wGy = Mathf.Min(cMid.y, KenyaNetworkData.GetElevationAt(wMid.x, wMid.z));
                    float wH = Mathf.Max(0.85f, (topY - wGy) + 0.85f);
                    var walk = CreateBox($"NairobiSidewalk_{seg}_{side}", cbd, new Vector3(wMid.x, topY - wH * 0.5f, wMid.z), new Vector3(5.6f, wH, cLen), matCabro, false);
                    walk.transform.rotation = cRot;

                    // Weathered urban concrete/cabro plaza apron replacing bare grass strips right behind CBD sidewalks!
                    bool skipApron = (side == -1 && Mathf.Abs(zMid - 120f) < 70f) ||
                                     (side == 1 && Mathf.Abs(zMid - 92f) < 36f) ||
                                     zMid > 410f || zMid < -96f ||
                                     Mathf.Abs(zMid - 162f) < 22f || Mathf.Abs(zMid - 188f) < 22f;
                    if (!skipApron)
                    {
                        Vector3 aMid = (p0 + p1) * 0.5f + ((r0 + r1).normalized) * (side * ((hw0 + hw1) * 0.5f + 14.5f));
                        if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(aMid.x, aMid.z)) >= 8.5f &&
                            KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(aMid.x, aMid.z), 28f))
                        {
                            float aTopY = cMid.y + 0.14f;
                            float aGy = KenyaNetworkData.GetElevationAt(aMid.x, aMid.z);
                            float aH = Mathf.Max(1.8f, (aTopY - aGy) + 2.4f);
                            var apron = CreateBox($"NairobiPlazaApron_{seg}_{side}", cbd, new Vector3(aMid.x, aTopY - aH * 0.5f, aMid.z), new Vector3(17.0f, aH, cLen + 0.4f), matApron, false);
                            apron.transform.rotation = Quaternion.LookRotation(new Vector3(cDir.x, 0f, cDir.z).normalized, Vector3.up);
                        }
                    }
                }
            }

            // Working 3-Color Traffic Light spanning the 6-Lane Nairobi CBD Plaza (Z = 210, grounded strictly on curved spline!)
            SampleA2AtZ(a2Pts, a2Def, 210f, out Vector3 tlPt, out Vector3 tlFwd, out _, out _);
            float tlYaw = Mathf.Atan2(tlFwd.x, tlFwd.z) * Mathf.Rad2Deg;
            var lightGo = new GameObject("NairobiTrafficLight");
            lightGo.transform.SetParent(cbd, false);
            lightGo.transform.position = tlPt;
            var ctrl = lightGo.AddComponent<StreetTrafficLight>();
            ctrl.intersectionZ = 210f;
            var mainRed = new List<Renderer>();
            var mainYel = new List<Renderer>();
            var mainGrn = new List<Renderer>();
            SampleA2AtZ(a2Pts, a2Def, 217f, out Vector3 tlN, out _, out Vector3 tlRN, out float tlHwN);
            SampleA2AtZ(a2Pts, a2Def, 203f, out Vector3 tlS, out _, out Vector3 tlRS, out float tlHwS);
            Vector3 gPosL = tlN - tlRN * (tlHwN + 1.55f); gPosL.y = KenyaNetworkData.GetElevationAt(gPosL.x, gPosL.z) - 0.15f;
            Vector3 gPosR = tlS + tlRS * (tlHwS + 1.55f); gPosR.y = KenyaNetworkData.GetElevationAt(gPosR.x, gPosR.z) - 0.15f;
            BuildTrafficGantry(lightGo.transform, gPosL, tlYaw + 180f, matPole, matHousing, matLens, mainRed, mainYel, mainGrn);
            BuildTrafficGantry(lightGo.transform, gPosR, tlYaw, matPole, matHousing, matLens, mainRed, mainYel, mainGrn);
            ctrl.mainRedLenses = mainRed.ToArray();
            ctrl.mainYellowLenses = mainYel.ToArray();
            ctrl.mainGreenLenses = mainGrn.ToArray();

            // Crisp white zebra crossing stripes & white stop bars flanking NairobiTrafficLight (Z = 200 & Z = 220)
            float[] zebraZs = { 200f, 220f };
            for (int zi = 0; zi < zebraZs.Length; zi++)
            {
                SampleA2AtZ(a2Pts, a2Def, zebraZs[zi], out Vector3 zPt, out Vector3 zFwd, out Vector3 zRight, out float zHw);
                Quaternion zRot = Quaternion.LookRotation(new Vector3(zFwd.x, 0f, zFwd.z).normalized, Vector3.up);
                for (float lx = -(zHw - 1.0f); lx <= (zHw - 1.0f); lx += 1.25f)
                {
                    Vector3 bp = zPt + zRight * lx;
                    bp.y = KenyaNetworkData.GetElevationAt(bp.x, bp.z) + 0.072f;
                    var st = CreateBox($"NairobiZebra_{zi}_{lx:0.0}", cbd, bp, new Vector3(0.58f, 0.014f, 3.4f), matWhite, false);
                    st.transform.rotation = zRot;
                }
                float stopOff = zi == 0 ? -3.0f : 3.0f;
                Vector3 sp = zPt + zFwd * stopOff + zRight * (zi == 0 ? -zHw * 0.45f : zHw * 0.45f);
                sp.y = KenyaNetworkData.GetElevationAt(sp.x, sp.z) + 0.072f;
                var sbar = CreateBox($"NairobiStopBar_{zi}", cbd, sp, new Vector3(zHw * 0.78f, 0.014f, 0.55f), matWhite, false);
                sbar.transform.rotation = zRot;
            }

            // Painted white lane direction arrows approaching Nairobi Interchange Roundabout (Z = 425) + KeNHA Overhead Gantry (Z = 408)
            SampleA2AtZ(a2Pts, a2Def, 425f, out Vector3 arPt, out Vector3 arFwd, out Vector3 arRight, out _);
            Quaternion arRot = Quaternion.LookRotation(new Vector3(arFwd.x, 0f, arFwd.z).normalized, Vector3.up);
            float[] arrowLanes = { -7.0f, -3.5f, 3.5f, 7.0f };
            for (int ai = 0; ai < arrowLanes.Length; ai++)
            {
                Vector3 ap = arPt + arRight * arrowLanes[ai];
                ap.y = KenyaNetworkData.GetElevationAt(ap.x, ap.z) + 0.072f;
                float dirSign = ai < 2 ? 1f : -1f;
                var shaft = CreateBox($"NrbLaneArrowShaft_{ai}", cbd, ap, new Vector3(0.32f, 0.014f, 3.8f), matWhite, false);
                shaft.transform.rotation = arRot;
                var headL = CreateBox($"NrbLaneArrowL_{ai}", cbd, ap + arFwd * (1.45f * dirSign) - arRight * 0.36f, new Vector3(0.30f, 0.014f, 1.35f), matWhite, false);
                headL.transform.rotation = arRot * Quaternion.Euler(0f, 34f * dirSign, 0f);
                var headR = CreateBox($"NrbLaneArrowR_{ai}", cbd, ap + arFwd * (1.45f * dirSign) + arRight * 0.36f, new Vector3(0.30f, 0.014f, 1.35f), matWhite, false);
                headR.transform.rotation = arRot * Quaternion.Euler(0f, -34f * dirSign, 0f);
            }
            SampleA2AtZ(a2Pts, a2Def, 408f, out Vector3 gnPt, out Vector3 gnFwd, out _, out float gnHw);
            var nrbGantry = new GameObject("Nairobi_KeNHA_InterchangeGantry").transform;
            nrbGantry.SetParent(cbd, false);
            nrbGantry.position = gnPt;
            nrbGantry.rotation = Quaternion.LookRotation(new Vector3(gnFwd.x, 0f, gnFwd.z).normalized, Vector3.up);
            float gnSpan = gnHw * 2f + 4.4f;
            CreateCylinder("LegL", nrbGantry, new Vector3(-gnSpan * 0.5f, 3.1f, 0f), new Vector3(0.28f, 4.6f, 0.28f), matPole);
            CreateCylinder("LegR", nrbGantry, new Vector3(gnSpan * 0.5f, 3.1f, 0f), new Vector3(0.28f, 4.6f, 0.28f), matPole);
            CreateBox("TrussBeam", nrbGantry, new Vector3(0f, 7.25f, 0f), new Vector3(gnSpan + 0.8f, 0.42f, 0.42f), matPole, false);
            CreateBox("SignBoard", nrbGantry, new Vector3(0f, 7.35f, 0f), new Vector3(21.5f, 2.05f, 0.16f), matKenhaGreen, false);
            const string nrbGantryTxt = "<< B3 MAI MAHIU • NAROK • KISII   |   A2 THIKA / A104 NAKURU   |   A109 MOMBASA >>";
            CreateWorldSignText("GantryTxtF", nrbGantry, nrbGantryTxt, new Vector3(0f, 7.35f, -0.11f), new Vector2(20.6f, 1.8f), 3.15f, Color.white, Quaternion.identity);
            CreateWorldSignText("GantryTxtB", nrbGantry, nrbGantryTxt, new Vector3(0f, 7.35f, 0.11f), new Vector2(20.6f, 1.8f), 3.15f, Color.white, Quaternion.Euler(0f, 180f, 0f));

            // Iconic KICC Tower (Cylindrical Kenyatta International Convention Centre + Helipad!) + Nairobi Glass Skyline
            BuildKiccAndNairobiSkyline(cbd);

            // Spline-following Nairobi Street Lamps & Blooming Jacarandas / Shade Acacias (strictly OFF tarmac & footbridge stairs!)
            for (float z = -104f; z <= 430f; z += 32f)
            {
                bool skipLampZ = Mathf.Abs(z - 162f) < 26f || Mathf.Abs(z - 188f) < 28f ||
                                 Mathf.Abs(z - 210f) < 20f || Mathf.Abs(z - 408f) < 12f || IsSideAvenueMouth(z);
                SampleA2AtZ(a2Pts, a2Def, z, out Vector3 lPt, out Vector3 lFwd, out Vector3 lRight, out float lHw);
                float lYaw = Mathf.Atan2(lFwd.x, lFwd.z) * Mathf.Rad2Deg;
                for (int side = -1; side <= 1; side += 2)
                {
                    bool skipLampSide = skipLampZ || (side == -1 && Mathf.Abs(z - 120f) < 68f) || (side == 1 && Mathf.Abs(z - 92f) < 32f);
                    Vector3 lampPos = lPt + lRight * (side * (lHw + 1.35f));
                    if (!skipLampSide &&
                        KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(lampPos.x, lampPos.z), 14f) &&
                        KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(lampPos.x, lampPos.z)) >= 1.05f)
                    {
                        float zy = KenyaNetworkData.GetElevationAt(lampPos.x, lampPos.z);
                        var lamp = new GameObject($"NairobiLamp_{z:0}_{side}").transform;
                        lamp.SetParent(cbd, false);
                        lamp.position = new Vector3(lampPos.x, zy - 0.15f, lampPos.z);
                        lamp.rotation = Quaternion.Euler(0f, lYaw + (side < 0 ? 0f : 180f), 0f);
                        CreateCylinder("PostBase", lamp, new Vector3(0f, 0.55f, 0f), new Vector3(0.24f, 0.85f, 0.24f), matPole);
                        CreateCylinder("Post", lamp, new Vector3(0f, 3.8f, 0f), new Vector3(0.15f, 3.8f, 0.15f), matPole);
                        var arm = CreateCylinder("GooseneckArm", lamp, new Vector3(1.05f, 7.62f, 0f), new Vector3(0.085f, 1.20f, 0.085f), matPole);
                        arm.transform.localRotation = Quaternion.Euler(0f, 0f, -76f);
                        CreateBox("CobraCap", lamp, new Vector3(2.22f, 7.90f, 0f), new Vector3(0.76f, 0.10f, 0.38f), matPole, false);
                        var head = CreateBox("Head", lamp, new Vector3(2.22f, 7.80f, 0f), new Vector3(0.64f, 0.08f, 0.32f), matLampGlow, false);
                        glowRenderers.Add(head.GetComponent<Renderer>());

                        if (side == -1 && Mathf.Abs(z) < 80f)
                        {
                            var plGo = new GameObject("LampLight");
                            plGo.transform.SetParent(lamp, false);
                            plGo.transform.localPosition = new Vector3(2.15f, 6.85f, 0f);
                            var pl = plGo.AddComponent<Light>();
                            pl.type = LightType.Point;
                            pl.color = Palette.LampGlow;
                            pl.range = 24f;
                            pl.intensity = 0f;
                            pl.enabled = false;
                            pointLights.Add(pl);
                        }
                    }

                    // Iconic Real Sculpted Nairobi Jacaranda & Shade Acacia in stone planters (strictly clear of footbridge stairs & roads!)
                    float tz = z + 15f;
                    bool clearOfNbiInfra = tz < 395f &&
                                           Mathf.Abs(tz - 162f) > 28f &&
                                           Mathf.Abs(tz - 188f) > 30f &&
                                           Mathf.Abs(tz - 210f) > 22f &&
                                           Mathf.Abs(tz - 45f) > 20f &&
                                           Mathf.Abs(tz - 345f) > 20f &&
                                           !(side == -1 && Mathf.Abs(tz - 120f) < 70f) &&
                                           !(side == 1 && Mathf.Abs(tz - 92f) < 34f);
                    if (clearOfNbiInfra)
                    {
                        SampleA2AtZ(a2Pts, a2Def, tz, out Vector3 tPt, out _, out Vector3 tRight, out float tHw);
                        Vector3 treePos = tPt + tRight * (side * (tHw + 4.45f));
                        if (!KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(treePos.x, treePos.z), 18f) ||
                            KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(treePos.x, treePos.z)) < 2.8f) continue;

                        float tzy = KenyaNetworkData.GetElevationAt(treePos.x, treePos.z);
                        bool useJacaranda = (Mathf.Abs(Mathf.RoundToInt(z)) / 26 + (side > 0 ? 1 : 0)) % 2 == 0;
                        var tree = new GameObject(useJacaranda ? $"NairobiJacaranda_{tz:0}_{side}" : $"NairobiAcacia_{tz:0}_{side}").transform;
                        tree.SetParent(cbd, false);
                        tree.position = new Vector3(treePos.x, tzy - 0.12f, treePos.z);
                        CreateBox("Planter", tree, new Vector3(0f, 0.24f, 0f), new Vector3(1.75f, 0.85f, 1.75f), matCurb, false);
                        var chosenPrefab = useJacaranda ? (realJacarandaPrefab ?? realAcaciaPrefab) : (realAcaciaPrefab ?? realJacarandaPrefab);
                        if (chosenPrefab != null)
                        {
                            var inst = (GameObject)PrefabUtility.InstantiatePrefab(chosenPrefab);
                            inst.name = useJacaranda ? "RealJacarandaTree" : "RealAcaciaTree";
                            inst.transform.SetParent(tree, false);
                            inst.transform.localPosition = new Vector3(0f, 0.36f, 0f);
                            inst.transform.localRotation = Quaternion.Euler(0f, tz * 17f + side * 45f, 0f);
                            float scl = useJacaranda ? 0.86f : 0.92f;
                            inst.transform.localScale = Vector3.one * scl;
                            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                            {
                                bool isCanopy = mr.gameObject.name.IndexOf("Canopy", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                mr.gameObject.name.IndexOf("Leaf", System.StringComparison.OrdinalIgnoreCase) >= 0;
                                mr.sharedMaterial = isCanopy ? (useJacaranda ? matJacarandaLeaf : matLeaf) : matBark;
                                mr.shadowCastingMode = ShadowCastingMode.On;
                            }
                        }
                        else
                        {
                            CreateCustomMesh("Trunk", tree, new Vector3(0f, 0.40f, 0f), Quaternion.Euler(0f, tz * 13f, 0f), Vector3.one, KenyaSculptedMeshFactory.TreeTrunkMesh, matBark, false);
                            CreateCustomMesh("Crown", tree, new Vector3(0f, 0.40f, 0f), Quaternion.Euler(0f, tz * 13f, 0f), Vector3.one, KenyaSculptedMeshFactory.TreeFoliageMesh, matLeaf, false);
                        }
                    }
                }
            }
            // Note: Nairobi CBD uses underground KPLC cabling (removed overhead pole stretch so zero wires clip CBD buildings!)

            // 20 MAJOR KENYAN TOWN REFUELLABLE PETROL STATIONS (TotalEnergies/TotalX, Shell/SavannaFuel, Rubis/Rubix!)
            // Strictly verified OFF all roads AND at least 32m clear of EVERY roundabout outer edge!
            int[] fuelHubIndices = { 0, 1, 2, 3, 4, 9, 13, 17, 23, 25, 28, 29, 31, 32, 34, 35, 36, 37, 38, 40 };
            for (int f = 0; f < fuelHubIndices.Length; f++)
            {
                int hIdx = fuelHubIndices[f];
                var hub = KenyaNetworkData.Hubs[hIdx];
                float[] arcTries = (hIdx == 0)
                    ? new[] { -28f }
                    : new[] { 62f, -62f, 84f, -84f, 108f, -108f, 132f, -132f };
                float prefSide = (hIdx == 0) ? 1f : ((f % 2 == 0) ? 1f : -1f);
                int brandKind = f % 3;

                bool placedFuel = false;
                for (int at = 0; at < arcTries.Length && !placedFuel; at++)
                {
                    if (!KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, arcTries[at], out Vector3 rPt, out Vector3 rFwd))
                        continue;
                    if (!KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(rPt.x, rPt.z), 30f))
                        continue;

                    Vector3 rRight = Vector3.Cross(Vector3.up, rFwd).normalized;
                    float rHw = KenyaNetworkData.IsInsideMajorCityCorridor(new Vector2(rPt.x, rPt.z)) ? 10.8f : 8.5f;
                    float latOff = Mathf.Max(28.5f, rHw + 18.0f);
                    float[] sides = { prefSide, -prefSide };
                    for (int s = 0; s < sides.Length && !placedFuel; s++)
                    {
                        float side = sides[s];
                        float yaw = Mathf.Atan2(rFwd.x, rFwd.z) * Mathf.Rad2Deg + (side < 0f ? 180f : 0f);
                        Vector3 candPos = rPt + rRight * (side * latOff);
                        placedFuel = TryPlacePetrolStation(parent, candPos, yaw, hub.name.ToUpperInvariant(), brandKind, pointLights, glowRenderers, rPt);
                    }
                }
            }

            // 8 ETS2-STYLE WORKING ENA COACH SERVICE & REPAIR GARAGES in Kenya's flagship & major hubs!
            BuildKenyaServiceGarages(parent);

            return ctrl;
        }

        private static bool IsNearPlacedStation(Vector2 xz, float minDist)
        {
            float rSq = minDist * minDist;
            for (int i = 0; i < placedStationCenters.Count; i++)
                if ((xz - placedStationCenters[i]).sqrMagnitude < rSq) return true;
            return false;
        }

        private static Quaternion ComputeRoadSlopeRot(Vector3 roadPt, float yawDeg, float halfSpan = 10f)
        {
            Vector3 fwd = Quaternion.Euler(0f, yawDeg, 0f) * Vector3.forward;
            float yBack = KenyaNetworkData.GetElevationAt(roadPt.x - fwd.x * halfSpan, roadPt.z - fwd.z * halfSpan);
            float yFwd  = KenyaNetworkData.GetElevationAt(roadPt.x + fwd.x * halfSpan, roadPt.z + fwd.z * halfSpan);
            float pitch = Mathf.Clamp(-Mathf.Atan2(yFwd - yBack, halfSpan * 2f) * Mathf.Rad2Deg, -4.5f, 4.5f);
            return Quaternion.Euler(0f, yawDeg, 0f) * Quaternion.Euler(pitch, 0f, 0f);
        }

        private static void BuildKenyaServiceGarages(Transform parent)
        {
            var gRoot = new GameObject("Kenya_ETS2_Service_Garages").transform;
            gRoot.SetParent(parent, false);
            var matTarmac = GetMat("KenyaHighwayTarmac", Palette.Hex("#969BA3"), 0.16f, 0f, null, texTarmacAlb, texTarmacNrm, new Vector2(1.4f, 1.4f), 1.55f);
            var matConc   = GetMat("StationConcreteSlab4K", Color.white, 0.22f, 0.04f, null, texStationConcAlb, texStationConcNrm, new Vector2(4f, 6f), 1.25f);
            var matWhite  = GetMat("RubisWhite", Palette.EnaBodyWhite, 0.45f);
            var matSteel  = GetMat("GantrySteel", Palette.LampPostMetal, 0.55f, 0.78f);

            int[] garageHubs = { 0, 38, 9, 13, 23, 32, 35, 46 };
            float[] arcTries = { 162f, -162f, 224f, -224f, 286f, -286f, 348f, -348f };
            for (int g = 0; g < garageHubs.Length; g++)
            {
                int hIdx = garageHubs[g];
                if (hIdx < 0 || hIdx >= KenyaNetworkData.Hubs.Length) continue;
                var hub = KenyaNetworkData.Hubs[hIdx];
                bool placed = false;
                for (int at = 0; at < arcTries.Length && !placed; at++)
                {
                    if (!KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, arcTries[at], out Vector3 rPt, out Vector3 rFwd)) continue;
                    Vector2 rXZ = new(rPt.x, rPt.z);
                    if (!KenyaNetworkData.IsClearOfAllRoundabouts(rXZ, 36f)) continue;
                    if (hIdx == 0 && (Mathf.Abs(rPt.z - 120f) < 92f || Mathf.Abs(rPt.z - 210f) < 42f || Mathf.Abs(rPt.z - 45f) < 36f || Mathf.Abs(rPt.z - 345f) < 36f)) continue;
                    float rHw = KenyaNetworkData.IsInsideMajorCityCorridor(rXZ) ? 10.8f : 8.5f;
                    Vector3 rRight = Vector3.Cross(Vector3.up, rFwd).normalized;
                    float rYaw = Mathf.Atan2(rFwd.x, rFwd.z) * Mathf.Rad2Deg;
                    float[] sides = { (g % 2 == 0) ? 1f : -1f, (g % 2 == 0) ? -1f : 1f };
                    for (int s = 0; s < sides.Length && !placed; s++)
                    {
                        float side = sides[s];
                        float yaw = rYaw + (side > 0f ? 180f : 0f); // +X of garage faces the highway!
                        for (float extra = 0f; extra <= 12f && !placed; extra += 6f)
                        {
                            Vector3 cand = rPt + rRight * (side * (rHw + 22.5f + extra));
                            Vector2 cXZ = new(cand.x, cand.z);
                            if (KenyaNetworkData.GetRiverChannelCarveDepth(cXZ) > 0.20f) continue;
                            if (IsNearPlacedStation(cXZ, 72f)) continue;
                            if (!KenyaNetworkData.IsClearOfAllRoundabouts(cXZ, 34f)) continue;
                            if (!KenyaNetworkData.IsFootprintClearOfAllRoads(cand, 12.5f, 18.0f, yaw, minBufferFromTarmacEdge: 3.0f)) continue;
                            cand.y = rPt.y + 0.04f;
                            Quaternion rot = ComputeRoadSlopeRot(rPt, yaw, 10f);
                            KenyaEnaTerminalBuilder.BuildServiceGarage(gRoot, cand, rot, hub.name, matTarmac, matConc, matWhite, matSteel);
                            placedStationCenters.Add(cXZ);
                            placed = true;
                        }
                    }
                }
            }
        }

        private static bool TryPlacePetrolStation(Transform parent, Vector3 pos, float yawDeg, string townLabel, int brandKind, List<Light> pointLights, List<Renderer> glowRenderers, Vector3 roadRefPt)
        {
            static bool CanPlace(Vector3 p, float yaw)
            {
                Vector2 p2 = new(p.x, p.z);
                return KenyaNetworkData.GetRiverChannelCarveDepth(p2) <= 0.25f &&
                       !IsNearPlacedStation(p2, 68f) &&
                       KenyaNetworkData.IsClearOfAllRoundabouts(p2, 32f) &&
                       KenyaNetworkData.IsFootprintClearOfAllRoads(p, 11.5f, 15.5f, yaw, minBufferFromTarmacEdge: 3.8f);
            }

            if (CanPlace(pos, yawDeg))
            {
                pos.y = roadRefPt.y + 0.04f;
                placedStationCenters.Add(new Vector2(pos.x, pos.z));
                BuildKenyaPetrolStation(parent, pos, yawDeg, townLabel, brandKind, pointLights, glowRenderers, roadRefPt);
                return true;
            }
            if (KenyaNetworkData.FindNearestRoadPoint(pos, out Vector3 roadPt, out _, out _))
            {
                Vector3 away = pos - roadPt;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = Vector3.right;
                away.Normalize();
                for (int step = 1; step <= 6; step++)
                {
                    Vector3 cand = pos + away * (step * 4.5f);
                    if (CanPlace(cand, yawDeg))
                    {
                        cand.y = roadPt.y + 0.04f;
                        placedStationCenters.Add(new Vector2(cand.x, cand.z));
                        BuildKenyaPetrolStation(parent, cand, yawDeg, townLabel, brandKind, pointLights, glowRenderers, roadPt);
                        return true;
                    }
                }
            }
            return false;
        }

        private static void BuildKiccAndNairobiSkyline(Transform parent)
        {
            var sky = new GameObject("NairobiSkyline_KICC").transform;
            sky.SetParent(parent, false);

            var matKiccStone = GetMat("KiccTerracotta", Palette.Hex("#BA855E"), 0.24f, 0.04f, null, texPlasterAlb, texPlasterNrm, new Vector2(4f, 8f), 1.35f);
            var matKiccRib = GetMat("KiccFlutedRib", Palette.Hex("#A8734E"), 0.22f, 0.05f, null, texPlasterAlb, texPlasterNrm, new Vector2(1f, 6f), 1.20f);
            var matKiccDark = GetMat("KiccRecessGlass", Palette.Hex("#1A2D3D"), 0.94f, 0.38f, null, texGlassAlb, texGlassNrm, new Vector2(6f, 10f), 1.0f);
            var matGlassTower = GetMat("NairobiSkyscraperGlass", Color.white, 0.94f, 0.36f, null, texGlassAlb, texGlassNrm, new Vector2(3f, 8f), 1.15f);
            var matGlassTeal = GetMat("NairobiSkyscraperTeal", new Color(0.78f, 0.92f, 1.0f), 0.95f, 0.42f, null, texGlassAlb, texGlassNrm, new Vector2(3f, 9f), 1.15f);
            var matOffice4K = GetMat("NairobiOfficeStone4K", Color.white, 0.28f, 0.05f, null, texOfficeFacadeAlb, texOfficeFacadeNrm, new Vector2(2f, 4f), 1.25f);
            var matSteel = GetMat("SkyscraperTrim", Palette.TrimDark, 0.62f, 0.72f);
            var matBeaconRed = GetMat("AviationBeaconRed", new Color(1.0f, 0.14f, 0.10f), 0.8f, 0.1f, new Color(1.0f, 0.14f, 0.10f) * 4.5f);
            var matKeBlack = GetMat("KenyaFlagBlk", new Color(0.06f, 0.06f, 0.07f), 0.2f);
            var matKeRed = GetMat("KenyaFlagRed", new Color(0.72f, 0.10f, 0.10f), 0.2f);
            var matKeGreen = GetMat("KenyaFlagGrn", new Color(0.08f, 0.48f, 0.20f), 0.2f);

            // ICONIC ARCHITECTURAL KICC TOWER NAIROBI (Fluted 20-Rib Terracotta Cylinder + Recessed 360° Window Bands +
            // Flared Revolving Restaurant Crown + Helipad + Aviation Beacons + Conical Plenary Hall Amphitheatre!)
            var kicc = new GameObject("KICC_Tower_Nairobi").transform;
            kicc.SetParent(sky, false);
            float kiccY = KenyaNetworkData.GetElevationAt(-96f, 178f);
            kicc.position = new Vector3(-96f, kiccY, 178f);

            // 1. Grand Travertine Podium with architectural colonnade
            CreateBox("KiccPodiumBase", kicc, new Vector3(0f, 4.2f, 0f), new Vector3(26f, 8.4f, 26f), matOffice4K, false);
            CreateBox("KiccPodiumCornice", kicc, new Vector3(0f, 8.6f, 0f), new Vector3(27.2f, 0.9f, 27.2f), matKiccStone, false);
            for (int px = -10; px <= 10; px += 5)
            {
                CreateBox($"KiccColF_{px}", kicc, new Vector3(px, 4.2f, -13.15f), new Vector3(0.9f, 8.4f, 0.9f), matKiccRib, false);
                CreateBox($"KiccColR_{px}", kicc, new Vector3(13.15f, 4.2f, px), new Vector3(0.9f, 8.4f, 0.9f), matKiccRib, false);
            }

            // 2. Cylindrical Recessed Glass Core + 20 Vertical Fluted Concrete Architectural Fins + Floor Ring Spandrels!
            CreateCylinder("KiccGlassCore", kicc, new Vector3(0f, 33f, 0f), new Vector3(13.4f, 25f, 13.4f), matKiccDark);
            const int ribCount = 20;
            for (int r = 0; r < ribCount; r++)
            {
                float ang = (r / (float)ribCount) * Mathf.PI * 2f;
                float rx = Mathf.Cos(ang) * 7.05f;
                float rz = Mathf.Sin(ang) * 7.05f;
                var rib = CreateBox($"KiccFlutedFin_{r}", kicc, new Vector3(rx, 33f, rz), new Vector3(0.72f, 49.5f, 1.35f), matKiccRib, false);
                rib.transform.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg + 90f, 0f);
            }
            for (int fl = 0; fl < 12; fl++)
            {
                float fy = 11.5f + fl * 3.85f;
                CreateCylinder($"KiccFloorRing_{fl}", kicc, new Vector3(0f, fy, 0f), new Vector3(14.5f, 0.36f, 14.5f), matKiccStone);
            }

            // 3. Flared Revolving Restaurant Glass Observatory + Cantilevered Helipad Crown + Perimeter Rail + Aviation Beacons!
            CreateCylinder("KiccCrownFlareLower", kicc, new Vector3(0f, 55.2f, 0f), new Vector3(16.6f, 1.1f, 16.6f), matKiccStone);
            CreateCylinder("KiccGlassObservatory", kicc, new Vector3(0f, 57.4f, 0f), new Vector3(16.2f, 1.6f, 16.2f), matGlassTeal);
            CreateCylinder("KiccHelipadCrown", kicc, new Vector3(0f, 59.8f, 0f), new Vector3(19.2f, 1.15f, 19.2f), matKiccStone);
            CreateCylinder("KiccHelipadDeck", kicc, new Vector3(0f, 61.1f, 0f), new Vector3(17.4f, 0.25f, 17.4f), matSteel);
            CreateCylinder("KiccSpireMast", kicc, new Vector3(0f, 65.5f, 0f), new Vector3(0.42f, 4.5f, 0.42f), matSteel);
            CreateBox("KiccAviationBeaconTop", kicc, new Vector3(0f, 70.2f, 0f), new Vector3(0.65f, 0.65f, 0.65f), matBeaconRed, false);
            CreateWorldSignText("KiccTitle", kicc, "KICC NAIROBI", new Vector3(9.8f, 59.8f, 0f), new Vector2(13f, 2.2f), 5.8f, Palette.UiAccentAmber, Quaternion.Euler(0f, -90f, 0f), noWrap: true);

            // 4. Iconic KICC Conical Plenary Hall Amphitheatre right beside the tower!
            var amph = new GameObject("KICC_PlenaryAmphitheatre").transform;
            amph.SetParent(kicc, false);
            amph.localPosition = new Vector3(18.5f, 0f, -8.5f);
            for (int tier = 0; tier < 6; tier++)
            {
                float d = Mathf.Lerp(17.5f, 9.2f, tier / 5f);
                CreateCylinder($"AmphTier_{tier}", amph, new Vector3(0f, 1.4f + tier * 2.15f, 0f), new Vector3(d, 1.15f, d), (tier % 2 == 0) ? matKiccStone : matKiccRib);
            }
            CreateCylinder("AmphRoofCap", amph, new Vector3(0f, 14.4f, 0f), new Vector3(8.5f, 0.55f, 8.5f), matSteel);

            // 5. Kenyan National Flagpole flying proudly outside KICC Plaza!
            var flag = new GameObject("KICC_KenyaFlagpole").transform;
            flag.SetParent(kicc, false);
            flag.localPosition = new Vector3(15.5f, 0f, 11.5f);
            CreateCylinder("FlagMast", flag, new Vector3(0f, 7.5f, 0f), new Vector3(0.18f, 7.5f, 0.18f), matSteel);
            CreateBox("FlagStripeBlk", flag, new Vector3(1.8f, 14.2f, 0f), new Vector3(3.4f, 0.62f, 0.08f), matKeBlack, false);
            CreateBox("FlagStripeRed", flag, new Vector3(1.8f, 13.5f, 0f), new Vector3(3.4f, 0.72f, 0.08f), matKeRed, false);
            CreateBox("FlagStripeGrn", flag, new Vector3(1.8f, 12.8f, 0f), new Vector3(3.4f, 0.62f, 0.08f), matKeGreen, false);

            // BRITAM TOWER (Sleek Stepped Twisted Blue-Glass Nairobi Landmark + Spire!)
            float bY = KenyaNetworkData.GetElevationAt(68f, 165f);
            var britam = new GameObject("Britam_Tower_Nairobi").transform;
            britam.SetParent(sky, false);
            britam.position = new Vector3(68f, bY, 165f);
            CreateBox("BritamPodium", britam, new Vector3(0f, 7f, 0f), new Vector3(20f, 14f, 20f), matOffice4K, false);
            CreateBox("BritamLower", britam, new Vector3(0f, 28f, 0f), new Vector3(16.5f, 30f, 16.5f), matGlassTeal, false);
            var bMid = CreateBox("BritamMidTwist", britam, new Vector3(0f, 52f, 0f), new Vector3(14.0f, 22f, 14.0f), matGlassTeal, false);
            bMid.transform.localRotation = Quaternion.Euler(0f, 14f, 0f);
            var bTop = CreateBox("BritamCrown", britam, new Vector3(0f, 69f, 0f), new Vector3(10.5f, 14f, 10.5f), matGlassTower, false);
            bTop.transform.localRotation = Quaternion.Euler(0f, 28f, 0f);
            CreateBox("BritamSpire", britam, new Vector3(0f, 83f, 0f), new Vector3(1.6f, 16f, 1.6f), matSteel, false);
            CreateBox("BritamBeacon", britam, new Vector3(0f, 91.5f, 0f), new Vector3(0.65f, 0.65f, 0.65f), matBeaconRed, false);

            // UAP OLD MUTUAL TOWER & I&M BANK TOWER (Multi-tier architectural 4K glass curtain wall + crown fins!)
            float uapY = KenyaNetworkData.GetElevationAt(-90f, 70f);
            var uap = new GameObject("UAP_Tower_Nairobi").transform;
            uap.SetParent(sky, false);
            uap.position = new Vector3(-90f, uapY, 70f);
            CreateBox("UapBase", uap, new Vector3(0f, 6f, 0f), new Vector3(20f, 12f, 17f), matOffice4K, false);
            CreateBox("UapShaft", uap, new Vector3(0f, 32f, 0f), new Vector3(16.5f, 44f, 14.5f), matGlassTower, false);
            CreateBox("UapCrown", uap, new Vector3(0f, 56f, 0f), new Vector3(17.2f, 3.5f, 15.2f), matSteel, false);
            CreateBox("UapBeacon", uap, new Vector3(0f, 59f, 0f), new Vector3(0.6f, 0.6f, 0.6f), matBeaconRed, false);

            float imY = KenyaNetworkData.GetElevationAt(68f, 12f);
            var im = new GameObject("IM_Tower_Nairobi").transform;
            im.SetParent(sky, false);
            im.position = new Vector3(68f, imY, 12f);
            CreateBox("ImBase", im, new Vector3(0f, 5f, 0f), new Vector3(18f, 10f, 18f), matOffice4K, false);
            CreateBox("ImShaft", im, new Vector3(0f, 27f, 0f), new Vector3(14.5f, 36f, 14.5f), matGlassTeal, false);
            CreateBox("ImCrown", im, new Vector3(0f, 46.5f, 0f), new Vector3(15.2f, 2.8f, 15.2f), matSteel, false);
        }

        private static BusStageZone[] BuildAllSixteenKenyaTownsAndStages(Transform parent, List<Light> pointLights, List<Renderer> glowRenderers)
        {
            var townsRoot = new GameObject("Kenya_41_Towns_And_Stages").transform;
            townsRoot.SetParent(parent, false);

            var matTrim = GetMat("TrimDark", Palette.TrimDark, 0.25f, 0.1f, null, texPlasterAlb, texPlasterNrm, new Vector2(2f, 1f), 0.7f);
            var matGlass = GetMat("GlassWindowPBR", Color.white, 0.90f, 0.30f, null, texGlassAlb, texGlassNrm, Vector2.one, 1.0f);
            var matShopGlass = GetMat("ShopGlassPBR", Color.white, 0.88f, 0.25f, null, texGlassAlb, texGlassNrm, new Vector2(4f, 1f), 1.0f);
            var matFrame = GetMat("WindowFrame", Palette.WindowFrame, 0.4f, 0.2f);
            var matRoofMabati = GetMat("RoofMabati", Palette.RoofIron, 0.38f, 0.45f, null, texMabatiAlb, texMabatiNrm, new Vector2(4f, 3f), 1.35f);
            var matSign = GetMat("ShopSignBoard", Palette.ShopSignBoard, 0.35f);
            var matTankBlk = GetMat("WaterTankBlack", Palette.WaterTankBlack, 0.35f);
            var matTankBlu = GetMat("WaterTankBlue", Palette.WaterTankBlue, 0.38f);
            var matRail = GetMat("BalconyRailMetal", Palette.LampPostMetal, 0.5f, 0.7f);
            var matParticle = GetParticleMat("StageConfetti", Palette.UiAccentAmber);
            var matCabro = GetMat("TownCabroWalk", Color.white, 0.22f, 0f, null, texCabroAlb, texCabroNrm, new Vector2(2f, 4f), 1.15f);
            var matStageTarmac = GetMat("KenyaHighwayTarmac", Palette.Hex("#969BA3"), 0.16f, 0f, null, texTarmacAlb, texTarmacNrm, new Vector2(1.4f, 1.4f), 1.55f);
            var matStageConcrete = GetMat("StationConcreteSlab4K", Color.white, 0.22f, 0.04f, null, texStationConcAlb, texStationConcNrm, new Vector2(5f, 9f), 1.30f);
            var matStagePlaster = GetMat("StationTicketPlaster4K", new Color(0.95f, 0.93f, 0.88f), 0.18f, 0.02f, null, texPlasterAlb, texPlasterNrm, new Vector2(4f, 2f), 1.10f);
            var matStageWhite = GetMat("RoadLineWhite", Palette.RoadLineWhite, 0.15f);
            var matStageSteel = GetMat("GantrySteel", Palette.LampPostMetal, 0.55f, 0.78f);
            var matLoaderVest = GetMat("StationLoaderVest", Palette.Hex("#FF7B14"), 0.35f);

            KenyaEnaTerminalBuilder.ResetCache();
            var rng = new System.Random(2542026);
            int shopCounter = 0;
            var stages = new BusStageZone[KenyaNetworkData.Hubs.Length];

            for (int h = 0; h < KenyaNetworkData.Hubs.Length; h++)
            {
                var hub = KenyaNetworkData.Hubs[h];
                var townGo = new GameObject($"Town_{h:00}_{hub.name}").transform;
                townGo.SetParent(townsRoot, false);

                // 1. FIRST locate & build this town's 100% OFF-ROAD ENA Coach Terminal / Booking Office BEFORE placing shops
                //    so NO shop ever overlaps a terminal, petrol station, service garage, roundabout, or river!
                float chosenStageArc = 0f;
                Vector3 stageRoadPt = Vector3.zero, stageRoadFwd = Vector3.forward;
                if (h == 0)
                {
                    stageRoadPt = new Vector3(0f, KenyaNetworkData.GetElevationAt(0f, 120f), 120f);
                    stageRoadFwd = Vector3.forward;
                }
                else
                {
                    KenyaNetworkData.FindRoundaboutClearStageSite(
                        hub.xz, hub.roadYawDeg, minRoundaboutBuffer: 32f,
                        out stageRoadPt, out stageRoadFwd, out chosenStageArc);
                }

                bool isFlagship = KenyaEnaTerminalBuilder.IsFlagshipHub(h);
                float halfDepth = isFlagship ? 22.0f : 15.0f;
                float halfLen = isFlagship ? 48.0f : 32.0f;
                float baseLatAdd = isFlagship ? 34.5f : 26.5f;
                float minSep = (h == 0) ? 65f : 76f;

                Vector3 bestRoadPt = stageRoadPt;
                Vector3 bestRoadFwd = stageRoadFwd;
                Vector3 stationCenter = stageRoadPt;
                float stationSide = -1f;
                bool placedTerm = false;

                if (h == 0)
                {
                    // Nairobi Wakulima HQ: directly beside A2/Haile Selassie (-X, z=120), flanked by KICC & UAP behind it!
                    bestRoadPt = stageRoadPt;
                    bestRoadFwd = Vector3.forward;
                    stationSide = -1f;
                    stationCenter = new Vector3(-42.5f, bestRoadPt.y + 0.04f, 120f);
                    placedTerm = true;
                }
                else
                {
                    float[] arcTries = { 0f, -84f, 84f, -138f, 138f, -196f, 196f, -255f, 255f, -320f, 320f };
                    float[] sideTries = { -1f, 1f };
                    for (int pass = 0; pass < 2 && !placedTerm; pass++)
                    {
                        float sepReq = pass == 0 ? minSep : 52f;
                        float rbtBuf = pass == 0 ? 34f : 24f;
                        float maxExtra = pass == 0 ? 15f : 28f;
                        for (int ai = 0; ai < arcTries.Length && !placedTerm; ai++)
                        {
                            float tryArc = chosenStageArc + arcTries[ai];
                            if (!KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, tryArc, out Vector3 rPt, out Vector3 rFwd))
                                continue;
                            Vector2 rXZ = new(rPt.x, rPt.z);
                            if (!KenyaNetworkData.IsClearOfAllRoundabouts(rXZ, rbtBuf)) continue;
                            float rHw = KenyaNetworkData.IsInsideMajorCityCorridor(rXZ) ? 10.8f : 8.5f;
                            Vector3 rRight = Vector3.Cross(Vector3.up, rFwd).normalized;
                            float rYaw = Mathf.Atan2(rFwd.x, rFwd.z) * Mathf.Rad2Deg;

                            for (int si = 0; si < sideTries.Length && !placedTerm; si++)
                            {
                                float s = sideTries[si];
                                float yawTest = rYaw + (s > 0f ? 180f : 0f);
                                for (float extra = 0f; extra <= maxExtra && !placedTerm; extra += 5f)
                                {
                                    Vector3 cand = rPt + rRight * (s * (rHw + baseLatAdd + extra));
                                    Vector2 cXZ = new(cand.x, cand.z);
                                    if (pass == 0 && KenyaNetworkData.GetRiverChannelCarveDepth(cXZ) > 0.20f) continue;
                                    if (IsNearPlacedStation(cXZ, sepReq)) continue;
                                    if (!KenyaNetworkData.IsClearOfAllRoundabouts(cXZ, rbtBuf)) continue;
                                    if (!KenyaNetworkData.IsFootprintClearOfAllRoads(cand, halfDepth, halfLen, yawTest, minBufferFromTarmacEdge: 2.8f)) continue;
                                    bestRoadPt = rPt;
                                    bestRoadFwd = rFwd;
                                    stationCenter = cand;
                                    stationSide = s;
                                    chosenStageArc = tryArc;
                                    placedTerm = true;
                                }
                            }
                        }
                    }
                    if (!placedTerm)
                    {
                        float rHw = KenyaNetworkData.IsInsideMajorCityCorridor(new Vector2(stageRoadPt.x, stageRoadPt.z)) ? 10.8f : 8.5f;
                        Vector3 rRight = Vector3.Cross(Vector3.up, stageRoadFwd).normalized;
                        stationSide = -1f;
                        stationCenter = stageRoadPt - rRight * (rHw + baseLatAdd + 10f);
                        bestRoadPt = stageRoadPt;
                        bestRoadFwd = stageRoadFwd;
                    }
                }

                float bestYaw = Mathf.Atan2(bestRoadFwd.x, bestRoadFwd.z) * Mathf.Rad2Deg;
                float depotRotY = bestYaw + (stationSide > 0f ? 180f : 0f);
                stationCenter.y = bestRoadPt.y + 0.04f;
                placedStationCenters.Add(new Vector2(stationCenter.x, stationCenter.z));

                var stageGo = new GameObject($"BusStage_{h + 1:00}_{hub.name}");
                stageGo.transform.SetParent(townGo, false);
                stageGo.transform.position = stationCenter;
                stageGo.transform.rotation = ComputeRoadSlopeRot(bestRoadPt, depotRotY, isFlagship ? 22f : 14f);
                var zone = stageGo.AddComponent<BusStageZone>();
                zone.stageIndex = h;
                zone.stageName = $"{hub.name} ENA Coach Terminal";
                zone.rewardKes = hub.fareKes;
                zone.passengerCount = hub.passengers;

                var depAnchor = new GameObject("DepartureBaySpawnAnchor").transform;
                depAnchor.SetParent(stageGo.transform, false);
                zone.departureSpawnAnchor = depAnchor;

                KenyaEnaTerminalBuilder.BuildTerminalIntoStage(
                    stageGo, zone, depAnchor, hub, h,
                    matStageTarmac, matStageConcrete, matCabro, matStagePlaster,
                    matShopGlass, matStageWhite, matStageSteel,
                    CreateArticulatedPedestrianLocal,
                    t => TintLoaderHighVisVest(t, matLoaderVest));

                Transform shelter = stageGo.transform;

                // Confetti celebration burst
                var psGo = new GameObject("ConfettiBurst");
                psGo.transform.SetParent(stageGo.transform, false);
                psGo.transform.localPosition = new Vector3(-1.2f, 3.2f, isFlagship ? 18.5f : 10.5f);
                var ps = psGo.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = false;
                main.duration = 0.6f;
                main.startLifetime = 1.1f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 8.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
                main.gravityModifier = 1.4f;
                main.startColor = new ParticleSystem.MinMaxGradient(Palette.UiAccentAmber, Palette.UiAccentGreen);
                var em = ps.emission;
                em.rateOverTime = 0f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0f, 36) });
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 32f;
                ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = matParticle;
                zone.confettiParticles = ps;

                // Night glow lamp above Major & Regional hubs (keeps URP real-time point-light budget crisp!)
                if (hub.tier != KenyaNetworkData.TownTier.TransitTown)
                {
                    var plGo = new GameObject($"TerminalNightLight_{h}");
                    plGo.transform.SetParent(shelter, false);
                    plGo.transform.localPosition = new Vector3(2.0f, 5.6f, isFlagship ? 16f : 6f);
                    var pl = plGo.AddComponent<Light>();
                    pl.type = LightType.Point;
                    pl.color = Palette.LampGlow;
                    pl.range = 28f;
                    pl.intensity = 0f;
                    pl.enabled = false;
                    pointLights.Add(pl);
                }

                stages[h] = zone;

                // 2. Dense Tiered Kenyan Town Front-Row Shops (pairsPerTown bumped for sprawling urban towns; Rows 2-4 added later!)
                int pairsPerTown = (h == 0) ? 8
                    : (hub.tier == KenyaNetworkData.TownTier.MajorCity) ? 6
                    : (hub.tier == KenyaNetworkData.TownTier.RegionalHub) ? 5
                    : 3;
                float spacing = (h == 0) ? 23f : 22f;
                float arcStart = (h == 0) ? -96f : (chosenStageArc - (pairsPerTown - 1) * spacing * 0.5f);

                for (int k = 0; k < pairsPerTown; k++)
                {
                    float arcOffset = arcStart + k * spacing;
                    Vector3 roadPt, roadFwd;
                    if (h == 0)
                    {
                        float ny = KenyaNetworkData.GetElevationAt(0f, hub.xz.y + arcOffset);
                        roadPt = new Vector3(0f, ny, hub.xz.y + arcOffset);
                        roadFwd = Vector3.forward;
                    }
                    else
                    {
                        KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, arcOffset, out roadPt, out roadFwd);
                    }
                    Vector3 roadRight = Vector3.Cross(Vector3.up, roadFwd).normalized;
                    float curveYaw = Mathf.Atan2(roadFwd.x, roadFwd.z) * Mathf.Rad2Deg;
                    float estHalfW = KenyaNetworkData.IsInsideMajorCityCorridor(new Vector2(roadPt.x, roadPt.z)) ? 10.8f : 8.5f;

                    for (int side = -1; side <= 1; side += 2)
                    {
                        if (h == 0 && side == 1 && Mathf.Abs(roadPt.z - 92f) < 36f) continue; // Clear Nairobi Petrol Station IN/OUT!
                        if (h == 0 && side == -1 && Mathf.Abs(roadPt.z - 120f) < 66f) continue; // Clear Nairobi Wakulima HQ Mega-Terminal!
                        if (h == 0 && (Mathf.Abs(roadPt.z - 45f) < 18f || Mathf.Abs(roadPt.z - 208f) < 20f || Mathf.Abs(roadPt.z - 345f) < 18f)) continue; // Clear urban cross-avenues & traffic light!
                        if (Mathf.Sign(side) == Mathf.Sign(stationSide) && Mathf.Abs(arcOffset - chosenStageArc) < (isFlagship ? 62f : 44f)) continue; // Clear off-road ENA Terminal!

                        float wFront = 13.5f + (float)rng.NextDouble() * 4.0f;
                        float depth = 10.8f;
                        int stories = (hub.tier == KenyaNetworkData.TownTier.MajorCity) ? rng.Next(3, 5)
                                    : (hub.tier == KenyaNetworkData.TownTier.RegionalHub) ? rng.Next(2, 4)
                                    : rng.Next(1, 3);

                        float shopYaw = curveYaw + (side < 0 ? 90f : -90f);
                        float lateralOffset = estHalfW + 5.8f + depth * 0.5f;
                        Vector3 lotPos = roadPt + roadRight * (side * lateralOffset);

                        // GUARANTEE ZERO HOUSES ON ROAD, ROUNDABOUT, RIVER, TERMINAL, PETROL STATION OR GARAGE!
                        bool clear = false;
                        for (int push = 0; push < 5; push++)
                        {
                            Vector3 cand = roadPt + roadRight * (side * (lateralOffset + push * 3.0f));
                            Vector2 cXZ = new(cand.x, cand.z);
                            if (KenyaNetworkData.GetRiverChannelCarveDepth(cXZ) <= 0.20f &&
                                !IsNearPlacedStation(cXZ, 54f) &&
                                KenyaNetworkData.IsClearOfAllRoundabouts(cXZ, 18f) &&
                                KenyaNetworkData.IsFootprintClearOfAllRoads(cand, wFront * 0.5f + 0.5f, depth * 0.5f + 0.5f, shopYaw, minBufferFromTarmacEdge: 3.6f))
                            {
                                lotPos = cand;
                                clear = true;
                                break;
                            }
                        }
                        if (!clear) continue;
                        lotPos.y = KenyaNetworkData.GetElevationAt(lotPos.x, lotPos.z) + 0.08f;

                        // Curve-aligned decorative cabro sidewalk apron right in front of this verified shop (collider-free -> never trips bus wheels!)
                        if (h > 0)
                        {
                            Vector3 apronPos = lotPos - roadRight * (side * (depth * 0.5f + 2.1f));
                            apronPos.y = KenyaNetworkData.GetElevationAt(apronPos.x, apronPos.z) + 0.02f;
                            if (KenyaNetworkData.IsFootprintClearOfAllRoads(apronPos, wFront * 0.48f, 1.8f, shopYaw, minBufferFromTarmacEdge: 1.4f))
                            {
                                var apron = CreateBox($"Apron_{h}_{k}_{side}", townGo, apronPos, new Vector3(wFront + 1.2f, 0.24f, 3.8f), matCabro, false);
                                apron.transform.rotation = ComputeRoadSlopeRot(apronPos, curveYaw, 5f) * Quaternion.Euler(0f, side < 0 ? 90f : -90f, 0f);

                                // Living Kenyan Major City sidewalk pedestrians patrolling safely along verified shopfronts!
                                if (hub.tier == KenyaNetworkData.TownTier.MajorCity && k < 2 && side == 1)
                                {
                                    Vector3 pWalkA = apronPos - roadFwd * (wFront * 0.36f) + Vector3.up * 0.14f;
                                    Vector3 pWalkB = apronPos + roadFwd * (wFront * 0.36f) + Vector3.up * 0.14f;
                                    var cityPed = CreateArticulatedPedestrianLocal(townGo, $"CityWalker_{h}_{k}", pWalkA, curveYaw, h * 11 + k * 3 + 7);
                                    cityPed.mode = KenyaPedestrianAI.BehaviorMode.SidewalkPatrol;
                                    cityPed.pointA = pWalkA;
                                    cityPed.pointB = pWalkB;
                                    cityPed.walkSpeed = 1.32f + (k % 2) * 0.22f;
                                }
                            }
                        }

                        Color rawFacadeCol = hub.biome == KenyaNetworkData.KenyaBiome.CoastalMombasa
                            ? (k % 2 == 0 ? Palette.FacadeCream : Palette.Hex("#E9E4D8"))
                            : Palette.BuildingFacades[rng.Next(Palette.BuildingFacades.Length)];
                        // Lift Kenyan plaster cleanly toward sunlit architectural stucco (zero dark grunge walls!)
                        Color facadeCol = Color.Lerp(rawFacadeCol, new Color(0.97f, 0.95f, 0.91f), 0.36f);
                        Color awningCol = Palette.ShopAwnings[rng.Next(Palette.ShopAwnings.Length)];
                        string shopTitle = (k == 0 && side == 1)
                            ? $"{hub.name.ToUpperInvariant()} PLAZA"
                            : ShopNames[shopCounter++ % ShopNames.Length];

                        var facadeMat = GetMat($"FacadePBR_{ColorUtility.ToHtmlStringRGB(facadeCol)}", facadeCol, 0.14f, 0f, null, texPlasterAlb, texPlasterNrm, new Vector2(0.85f, 0.85f), 0.45f);
                        var awningMat = GetMat($"AwningMabati_{ColorUtility.ToHtmlStringRGB(awningCol)}", awningCol, 0.35f, 0.25f, null, texMabatiAlb, texMabatiNrm, new Vector2(5f, 1f), 1.25f);

                        BuildKenyanShopBuilding(
                            townGo,
                            lotPos,
                            yawDeg: shopYaw,
                            widthFront: wFront,
                            depth: depth,
                            stories: stories,
                            facadeMat, awningMat, matTrim, matGlass, matShopGlass, matFrame, matRoofMabati, matSign,
                            rng.NextDouble() > 0.45 ? matTankBlk : matTankBlu, matRail,
                            shopTitle,
                            hasWaterTank: rng.NextDouble() > 0.40);
                    }
                }

            }

            return stages;
        }

        private static Renderer[] BuildBussidAssignedBayMarkings(Transform stageRoot, Vector3 centerLocal, float halfW, float halfL, string bayTitle)
        {
            var matBayGuide = GetMat("BussidBayGuideBase", new Color(1.00f, 0.76f, 0.14f), 0.55f, 0.10f, new Color(1.00f, 0.72f, 0.12f) * 1.4f);
            var matBayPaint = GetMat("RoadLineWhite", Palette.RoadLineWhite, 0.18f);
            var guides = new List<Renderer>(16);

            var bayRoot = new GameObject("BUSSID_AssignedBay1_Slot").transform;
            bayRoot.SetParent(stageRoot, false);
            bayRoot.localPosition = centerLocal;

            // Crisp side lines + front/rear stop bars
            guides.Add(CreateBox("BayLineL", bayRoot, new Vector3(-halfW, 0.01f, 0f), new Vector3(0.18f, 0.02f, halfL * 2f), matBayGuide, false).GetComponent<Renderer>());
            guides.Add(CreateBox("BayLineR", bayRoot, new Vector3(halfW, 0.01f, 0f), new Vector3(0.18f, 0.02f, halfL * 2f), matBayGuide, false).GetComponent<Renderer>());
            guides.Add(CreateBox("BayStopF", bayRoot, new Vector3(0f, 0.01f, halfL), new Vector3(halfW * 2f + 0.18f, 0.02f, 0.24f), matBayGuide, false).GetComponent<Renderer>());
            guides.Add(CreateBox("BayStopB", bayRoot, new Vector3(0f, 0.01f, -halfL), new Vector3(halfW * 2f + 0.18f, 0.02f, 0.24f), matBayGuide, false).GetComponent<Renderer>());

            // 4 sleek vertical BUSSID-style Corner Alignment Beacons (glow AMBER on approach -> EMERALD GREEN when aligned!)
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    var post = CreateBox($"BayCornerPost_{sx}_{sz}", bayRoot, new Vector3(sx * (halfW + 0.10f), 0.72f, sz * (halfL + 0.10f)), new Vector3(0.14f, 1.44f, 0.14f), matBayGuide, false);
                    guides.Add(post.GetComponent<Renderer>());
                    // Corner floor L-cap
                    CreateBox($"BayCornerCap_{sx}_{sz}", bayRoot, new Vector3(sx * (halfW - 0.55f), 0.012f, sz * (halfL - 0.10f)), new Vector3(1.1f, 0.02f, 0.22f), matBayPaint, false);
                }
            }

            // Crisp painted ground stencil inside Bay 1 ("BAY 1 • YOUR ASSIGNED SLOT")
            var stencil = CreateWorldSignText("Bay1GroundStencil", bayRoot, bayTitle, new Vector3(0f, 0.03f, halfL - 2.4f), new Vector2(3.8f, 1.4f), 2.5f, Palette.UiAccentAmber, Quaternion.Euler(90f, 0f, 0f), noWrap: false);
            stencil.fontStyle = FontStyles.Bold;

            return guides.ToArray();
        }

        /// <summary>
        /// Transforms Major Kenyan City & Regional Bus Stations (Nairobi OTC/Machakos, Mombasa Mwembe Tayari,
        /// Kisumu Main Bus Park, Nakuru, Eldoret, Kisii, Migori, Narok, Kericho, Kitale) into lively bustling
        /// multi-bus terminals with other parked coaches in Bays 2-4, Matatus, taxis, Boda-Bodas/Tuk-Tuks,
        /// Kenyan station businesses (M-Pesa kiosk, OTC Chai & Samosa cafe, Parcel Desk), and animated crowds —
        /// while keeping the player's Assigned Bay 1 & IN/OUT slip-lanes 100% open!
        /// </summary>
        private static void BuildMajorCityOtcBusStationActivity(
            Transform stageRoot, KenyaNetworkData.TownHub hub, int hubIdx,
            Material matTarmac, Material matWhite, Material matGreen, Material matSteel)
        {
            bool isMajorCity = hub.tier == KenyaNetworkData.TownTier.MajorCity || hubIdx == 9 || hubIdx == 13;
            var otcRoot = new GameObject($"OTC_StationComplex_{hub.name}").transform;
            otcRoot.SetParent(stageRoot, false);
            otcRoot.localPosition = Vector3.zero;
            otcRoot.localRotation = Quaternion.identity;

            var matConcrete = GetMat("OtcStationApronConcrete", new Color(0.46f, 0.48f, 0.50f), 0.20f, 0f, null, texCabroAlb, texCabroNrm, new Vector2(8f, 14f), 1.0f);
            var matSafeGrn = GetMat("OtcMpesaGreen", new Color(0.14f, 0.62f, 0.24f), 0.45f, 0.05f);
            var matWhiteW = GetMat("OtcKioskWhite", new Color(0.92f, 0.93f, 0.94f), 0.35f, 0f);
            var matCafeRed = GetMat("OtcCafeRed", new Color(0.76f, 0.18f, 0.14f), 0.42f, 0.06f);
            var matWood = GetMat("OtcKioskTimber", new Color(0.46f, 0.30f, 0.18f), 0.18f, 0f);
            var matBlue = GetMat("OtcParcelBlue", new Color(0.14f, 0.32f, 0.62f), 0.48f, 0.10f);
            var matUmbYel = GetMat("OtcUmbrellaYel", new Color(0.90f, 0.66f, 0.12f), 0.25f, 0f);
            var matBoxBrown = GetMat("KenyaParcelCardboard", Palette.Hex("#BA854B"), 0.16f);

            // 1. Extended solid concrete terminus apron strictly on the OFF-ROAD side (x < 0 and beyond IN/OUT ramps at |z| > 18)
            Vector3 yardWorld = stageRoot.TransformPoint(new Vector3(-12.5f, 0f, 0f));
            if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(yardWorld.x, yardWorld.z)) >= 4.0f)
            {
                float yardLen = isMajorCity ? 78f : 60f;
                CreateBox("OTC_ExtendedConcreteYard", otcRoot, new Vector3(-13.0f, -0.05f, 0f), new Vector3(26.0f, 0.40f, yardLen), matConcrete, withCollider: true);
            }

            // 2. MULTIPLE PARKED BUSES & VEHICLES IN OTHER BAYS (Bays 2, 3, 4 + Matatu/Taxi/Boda Feeder Stage — NEVER blocking Bay 1!)
            var manPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ManCoachAssetPath);
            var savPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(OwnedCoachAssetPath);
            var marcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(OwnedMarcopoloG8AssetPath);
            var matatuP = AssetDatabase.LoadAssetAtPath<GameObject>(OwnedMatatuAssetPath);
            var bodaP = AssetDatabase.LoadAssetAtPath<GameObject>($"{MegaPackFolder}/Kenya_BodaBoda_Motorbike.glb");
            var tukP = AssetDatabase.LoadAssetAtPath<GameObject>($"{MegaPackFolder}/Kenya_TukTuk_Rickshaw.glb");
            GameObject carP = (realTrafficDropPrefabs != null && realTrafficDropPrefabs.Count > 0) ? realTrafficDropPrefabs[hubIdx % realTrafficDropPrefabs.Count] : null;

            // Other Long-Distance Coaches parked cleanly in Bays 2, 3 & 4 (wide 4m+ clearance from station portal columns & kiosks!)
            (Vector3 lpos, float lyaw, GameObject pref, float len, string bayLbl)[] otherCoaches =
            {
                (new Vector3(-4.6f,  0.15f, -27.8f),  16f, manPrefab ?? savPrefab,  13.2f, "BAY 2 — EXPRESS"),
                (new Vector3(-11.4f, 0.15f, -27.8f),  16f, savPrefab ?? manPrefab,  13.0f, "BAY 3 — COAST"),
                (new Vector3(-4.6f,  0.15f,  27.8f), -16f, marcPrefab ?? manPrefab, 13.6f, "BAY 4 — WESTERN"),
            };

            int coachCap = isMajorCity ? 3 : 2;
            for (int c = 0; c < coachCap && c < otherCoaches.Length; c++)
            {
                var oc = otherCoaches[c];
                if (oc.pref == null) continue;
                Vector3 wp = stageRoot.TransformPoint(oc.lpos);
                if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(wp.x, wp.z)) < 5.5f) continue;

                PlaceStaticStationVehicle(otcRoot, $"OTC_ParkedCoach_Bay{c + 2}", oc.pref, oc.lpos, oc.lyaw, oc.len);
                // Painted bay divider stripes beside parked coach
                CreateBox($"BayMark_{c + 2}_L", otcRoot, oc.lpos + new Vector3(-2.1f, 0.01f, 0f), new Vector3(0.14f, 0.02f, 13.5f), matWhite, false);
                CreateWorldSignText($"BaySign_{c + 2}", otcRoot, oc.bayLbl, oc.lpos + new Vector3(0f, 4.35f, 0f), new Vector2(5.2f, 0.65f), 2.4f, Palette.UiAccentAmber, Quaternion.Euler(0f, -90f, 0f), noWrap: true);
            }

            // Feeder PSV Matatus, Town Taxis & Boda-Bodas / Tuk-Tuks parked cleanly along the outer feeder rank (3.5m clear aisle from kiosks!)
            (Vector3 lpos, float lyaw, GameObject pref, float len, string tag)[] feederVehs =
            {
                (new Vector3(-19.5f, 0.15f, -15.5f),  82f, matatuP, 5.1f, "OTC_Matatu_1"),
                (new Vector3(-19.5f, 0.15f,  -8.5f),  82f, matatuP, 5.1f, "OTC_Matatu_2"),
                (new Vector3(-19.5f, 0.15f,  15.5f),  96f, carP ?? matatuP, 4.5f, "OTC_TownTaxi_1"),
                (new Vector3(-19.5f, 0.15f,  22.0f),  96f, carP ?? matatuP, 4.5f, "OTC_TownTaxi_2"),
                (new Vector3(-12.2f, 0.15f,  23.5f),  45f, (hubIdx == 23 || hubIdx == 38 || hubIdx == 39 || hubIdx == 40) ? (tukP ?? bodaP) : bodaP, 2.3f, "OTC_FeederBike_1"),
                (new Vector3(-12.2f, 0.15f,  27.0f),  55f, bodaP, 2.1f, "OTC_FeederBike_2"),
            };
            int feederCap = isMajorCity ? feederVehs.Length : 3;
            for (int f = 0; f < feederCap; f++)
            {
                var fv = feederVehs[f];
                if (fv.pref == null) continue;
                Vector3 wp = stageRoot.TransformPoint(fv.lpos);
                if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(wp.x, wp.z)) < 3.6f) continue;
                PlaceStaticStationVehicle(otcRoot, fv.tag, fv.pref, fv.lpos, fv.lyaw, fv.len);
            }

            // 3. KENYAN STATION BUSINESSES & KIOSKS (M-Pesa Agent, OTC Chai/Samosa Cafe, Kenya Parcels & Courier!)
            BuildStationBusinessKiosk(otcRoot, stageRoot, "OTC_MpesaAgentKiosk", new Vector3(-12.4f, 0.16f, -14.8f), 90f,
                "M-PESA AGENT\nAIRTIME • TICKETS", matWhiteW, matSafeGrn, matWood, matUmbYel, addUmbrella: false, addParcels: false, matBoxBrown);

            BuildStationBusinessKiosk(otcRoot, stageRoot, "OTC_ChaiSamosaCafe", new Vector3(-12.4f, 0.16f, 14.8f), 90f,
                "OTC CAFE • CHAI\nSAMOSA • SODA • MANDAZI", matWhiteW, matCafeRed, matWood, matUmbYel, addUmbrella: true, addParcels: false, matBoxBrown);

            if (isMajorCity)
            {
                BuildStationBusinessKiosk(otcRoot, stageRoot, "OTC_ParcelCourierDesk", new Vector3(-15.2f, 0.16f, 3.5f), 90f,
                    "PARCELS & COURIER\nNBI • MSA • KSM • ELD", matWhiteW, matBlue, matWood, matUmbYel, addUmbrella: false, addParcels: true, matBoxBrown);
            }

            // 4. BUSTLING STATION CROWDS (Shoppers at Kiosks, Waiting Travelers by Coaches/Matatus & Animated Walking Commuters!)
            (Vector3 pos, float yaw, bool patrol, Vector3 patrolB)[] crowdSpots =
            {
                // Waiting shoppers & travelers outside M-Pesa & Chai Cafe
                (new Vector3(-9.4f,  0.18f, -14.8f), -90f, false, Vector3.zero),
                (new Vector3(-9.2f,  0.18f, -13.3f), -75f, false, Vector3.zero),
                (new Vector3(-9.4f,  0.18f,  14.2f), -90f, false, Vector3.zero),
                (new Vector3(-9.0f,  0.18f,  15.9f), -105f, false, Vector3.zero),
                // Travelers beside Bay 2/3/4 parked coaches & Matatu feeder stage
                (new Vector3(-6.2f,  0.18f, -19.5f), 170f, false, Vector3.zero),
                (new Vector3(-12.6f, 0.18f, -19.8f), 140f, false, Vector3.zero),
                (new Vector3(-6.4f,  0.18f,  19.5f),  15f, false, Vector3.zero),
                (new Vector3(-13.6f, 0.18f,  -7.5f), -90f, false, Vector3.zero),
                (new Vector3(-13.6f, 0.18f,  -9.8f), -80f, false, Vector3.zero),
                (new Vector3(-13.4f, 0.18f,  17.5f), -90f, false, Vector3.zero),
                // Animated patrolling commuters walking briskly through the busy OTC concourse!
                (new Vector3(-3.6f,  0.44f, -11.5f),   0f, true, new Vector3(-3.6f, 0.44f, 11.5f)),
                (new Vector3(-4.4f,  0.44f,  10.0f), 180f, true, new Vector3(-4.4f, 0.44f, -10.0f)),
                (new Vector3(-10.5f, 0.18f, -12.0f),   0f, true, new Vector3(-10.5f, 0.18f, 12.0f)),
                (new Vector3(-11.4f, 0.18f,  12.0f), 180f, true, new Vector3(-11.4f, 0.18f, -12.0f)),
            };

            int crowdCap = isMajorCity ? crowdSpots.Length : 8;
            for (int p = 0; p < crowdCap; p++)
            {
                var cs = crowdSpots[p];
                Vector3 wp = stageRoot.TransformPoint(cs.pos);
                if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(wp.x, wp.z)) < 2.2f) continue;

                var ped = CreateArticulatedPedestrianLocal(otcRoot, $"OTC_Crowd_{hubIdx}_{p}", cs.pos, cs.yaw, hubIdx * 29 + p * 7);
                if (cs.patrol)
                {
                    ped.mode = KenyaPedestrianAI.BehaviorMode.SidewalkPatrol;
                    ped.pointA = stageRoot.TransformPoint(cs.pos);
                    ped.pointB = stageRoot.TransformPoint(cs.patrolB);
                    ped.walkSpeed = 1.25f + (p % 3) * 0.18f;
                }
                else
                {
                    ped.mode = KenyaPedestrianAI.BehaviorMode.BusStageWaiter;
                    ped.stageIndex = -99; // Independent station crowd — stays lively around kiosks & other coaches!
                }
            }
        }

        private static void PlaceStaticStationVehicle(Transform parent, string name, GameObject prefab, Vector3 localPos, float localYaw, float targetLen)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPos;
            // Measure strictly in world-axis-aligned pose first so BoxCollider & grounding offsets are 100% exact regardless of station/bay yaw!
            holder.transform.rotation = Quaternion.identity;

            var align = new GameObject("AlignPivot").transform;
            align.SetParent(holder.transform, false);
            align.localPosition = Vector3.zero;
            align.localRotation = Quaternion.identity;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.SetParent(align, false);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                string rn = r.name.ToLowerInvariant();
                if (rn.Contains("shadow") || rn == "plane" || r.name == "Object_22" || r.name == "Object_83")
                    r.gameObject.SetActive(false);
            }
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            Bounds rawB = MeasureRenderers(align);
            if (rawB.size.x > rawB.size.z * 1.15f) align.localRotation = Quaternion.Euler(0f, 90f, 0f);
            Bounds rotB = MeasureRenderers(align);
            float scl = targetLen / Mathf.Max(0.5f, rotB.size.z);
            align.localScale = Vector3.one * scl;
            Bounds finB = MeasureRenderers(align);
            Vector3 relC = finB.center - holder.transform.position;
            float relMinY = finB.min.y - holder.transform.position.y;
            align.localPosition = new Vector3(-relC.x, -relMinY, -relC.z);

            // Solid BoxCollider sized in unrotated local axes so player bus & Walk-Around Driver cannot pass through parked station buses/Matatus!
            Bounds colB = MeasureRenderers(align);
            var bc = holder.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, Mathf.Clamp(colB.size.y * 0.5f, 0.7f, 2.0f), 0f);
            bc.size = new Vector3(Mathf.Clamp(colB.size.x, 1.2f, 2.75f), Mathf.Clamp(colB.size.y, 1.2f, 3.9f), Mathf.Clamp(colB.size.z, 1.9f, targetLen + 0.3f));

            // Now apply the bay's exact local orientation cleanly!
            holder.transform.localRotation = Quaternion.Euler(0f, localYaw, 0f);
        }

        private static void BuildStationBusinessKiosk(
            Transform parent, Transform stageRoot, string name, Vector3 localPos, float localYaw,
            string signText, Material matWall, Material matBrand, Material matWood, Material matUmbrella,
            bool addUmbrella, bool addParcels, Material matBoxBrown)
        {
            Vector3 wp = stageRoot.TransformPoint(localPos);
            if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(wp.x, wp.z)) < 4.0f) return;

            var k = new GameObject(name).transform;
            k.SetParent(parent, false);
            k.localPosition = localPos;
            k.localRotation = Quaternion.Euler(0f, localYaw, 0f);

            CreateBox("KioskBody", k, new Vector3(0f, 1.45f, 0f), new Vector3(4.6f, 2.9f, 3.0f), matWall, withCollider: true);
            CreateBox("KioskFascia", k, new Vector3(0f, 2.75f, 0f), new Vector3(4.85f, 0.65f, 3.25f), matBrand, false);
            CreateBox("KioskCounter", k, new Vector3(0f, 0.95f, 1.56f), new Vector3(3.8f, 0.14f, 0.52f), matWood, false);
            var awning = CreateBox("KioskAwning", k, new Vector3(0f, 2.38f, 1.85f), new Vector3(4.7f, 0.12f, 1.25f), matBrand, false);
            awning.transform.localRotation = Quaternion.Euler(16f, 0f, 0f);
            CreateWorldSignText("KioskSign", k, signText, new Vector3(0f, 2.76f, 1.66f), new Vector2(4.5f, 0.60f), 2.15f, Color.white, Quaternion.Euler(0f, 180f, 0f), noWrap: false);

            if (addUmbrella)
            {
                CreateCylinder("UmbPole", k, new Vector3(1.6f, 1.35f, 2.65f), new Vector3(0.08f, 1.35f, 0.08f), matWood);
                CreateCylinder("UmbCanopy", k, new Vector3(1.6f, 2.55f, 2.65f), new Vector3(2.3f, 0.12f, 2.3f), matUmbrella);
                CreateBox("CafeBench", k, new Vector3(1.6f, 0.42f, 2.65f), new Vector3(1.65f, 0.42f, 0.68f), matWood, true);
            }
            if (addParcels)
            {
                CreateBox("ParcelStack1", k, new Vector3(-1.35f, 0.25f, 1.95f), new Vector3(0.68f, 0.50f, 0.58f), matBoxBrown, false);
                CreateBox("ParcelStack2", k, new Vector3(-0.62f, 0.22f, 2.02f), new Vector3(0.56f, 0.44f, 0.52f), matBoxBrown, false);
                CreateBox("ParcelStack3", k, new Vector3(-1.10f, 0.72f, 1.98f), new Vector3(0.52f, 0.42f, 0.46f), matBoxBrown, false);
            }
        }

        private static void BuildKenyaNationalLandmarksAndGantries(Transform parent)
        {
            var root = new GameObject("Kenya_Landmarks_And_KeNHA_Gantries").transform;
            root.SetParent(parent, false);

            var matSteel = GetMat("GantrySteel", Palette.LampPostMetal, 0.55f, 0.78f);
            var matKenhaGreen = GetMat("KenhaGreen", Palette.Hex("#0E6B3A"), 0.42f);
            var matSafeGreen = GetMat("SafaricomGreen", Palette.Hex("#28A745"), 0.45f);
            var matEnaRed = GetMat("BillboardEnaRed", Palette.EnaSkirtRed, 0.45f);
            var matWhite = GetMat("SignBorderWhite", Palette.EnaBodyWhite, 0.35f);
            var matBlack = GetMat("KenyaFlagBlack", Palette.EnaStripeBlack, 0.35f);

            // 1. All 10 Multi-Exit Roundabout Sculpted Blender Monuments (Stone Planter, Kenyan Shield & Crossed Spears, Flagpoles!)
            var rbtMonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{WorldKitFolder}/Kenya_Roundabout_Monument.glb");
            foreach (var rb in KenyaNetworkData.Roundabouts)
            {
                var mon = new GameObject($"Monument_{rb.name}").transform;
                mon.SetParent(root, false);
                float rbY = KenyaNetworkData.GetElevationAt(rb.center);
                mon.position = new Vector3(rb.center.x, rbY + 0.30f, rb.center.y);
                if (rbtMonPrefab != null)
                {
                    var mInst = (GameObject)PrefabUtility.InstantiatePrefab(rbtMonPrefab);
                    mInst.name = "BlenderKenyaMonument";
                    mInst.transform.SetParent(mon, false);
                    mInst.transform.localPosition = Vector3.zero;
                    float mScale = Mathf.Clamp(rb.innerRadius / 10.5f, 0.92f, 1.25f);
                    mInst.transform.localScale = Vector3.one * mScale;
                    var bc = mInst.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, 2.2f, 0f);
                    bc.size = new Vector3(7.5f, 4.4f, 7.5f);
                }
                else
                {
                    CreateBox("Pedestal", mon, new Vector3(0f, 1.0f, 0f), new Vector3(3.8f, 2.0f, 3.8f), matBlack, true);
                    CreateBox("RedBand", mon, new Vector3(0f, 3.4f, 0f), new Vector3(2.1f, 2.8f, 2.1f), matEnaRed, false);
                    CreateBox("GreenBand", mon, new Vector3(0f, 6.2f, 0f), new Vector3(1.5f, 2.8f, 1.5f), matKenhaGreen, false);
                    CreateSphere("TopGlobe", mon, new Vector3(0f, 8.3f, 0f), Vector3.one * 1.9f, matWhite);
                }
            }

            // 2. KeNHA Green Overhead Directional Highway Gantries across ALL Major Kenyan Splits (Scaled to MapScale!)
            float ms = KenyaNetworkData.MapScale;
            BuildKenhaGantry(root, new Vector3(0f, 0f, 122f * ms), 0f,
                "NAIROBI INTERCHANGE  •  6-LANE EXPRESSWAY\n◄ MAI MAHIU / NAROK (B3)  |  ▲ THIKA (A2) / NAKURU (A104)  |  ► MOMBASA (A109)", matSteel, matKenhaGreen, matWhite, 12.2f);

            BuildKenhaGantry(root, new Vector3(-240f * ms, 0f, 170f * ms), -90f,
                "MAI MAHIU RIFT JUNCTION\n▲ NAIVASHA (C88)   |   ◄ NAROK / BOMET / KISII (B3)", matSteel, matKenhaGreen, matWhite, 10.2f);

            BuildKenhaGantry(root, new Vector3(-1045f * ms, 0f, 244f * ms), -82f,
                "KAPLONG TEA JUNCTION\n▲ KERICHO / TOTAL (B1)   |   ◄ SOTIK / CHEBILAT / KISII (B3)", matSteel, matKenhaGreen, matWhite, 10.2f);

            BuildKenhaGantry(root, new Vector3(-1335f * ms, 0f, 225f * ms), -98f,
                "CHEBILAT JUNCTION  •  TEA BELT\n▲ SONDU (C25)   |   ◄ KEROKA / KISII (B3)", matSteel, matKenhaGreen, matWhite, 10.2f);

            BuildKenhaGantry(root, new Vector3(-1545f * ms, 0f, 194f * ms), -98f,
                "KISII JUNCTION ROUNDABOUT\n▲ OYUGIS / SONDU / KISUMU (A1)   |   ◄ SUNEKA / RONGO / MIGORI (A1)", matSteel, matKenhaGreen, matWhite, 10.2f);

            BuildKenhaGantry(root, new Vector3(-1640f * ms, 0f, -20f * ms), -172f,
                "RONGO JUNCTION\n◄ AWENDO / MIGORI / SIRARE (A1)   |   ► RODI KOPANY / HOMA BAY / SORI (C20)", matSteel, matKenhaGreen, matWhite, 9.0f);

            BuildKenhaGantry(root, new Vector3(-1770f * ms, 0f, 40f * ms), -50f,
                "RODI KOPANY JUNCTION\n▲ HOMA BAY / KENDU BAY / KATITO (C19)   |   ◄ NDHIWA / SORI (C18)", matSteel, matKenhaGreen, matWhite, 9.0f);

            BuildKenhaGantry(root, new Vector3(-1670f * ms, 0f, -405f * ms), 180f,
                "KENYA — TANZANIA BORDER  (MIGORI / SIRARE)\nKARIBU TANZANIA   •   A1 INTERNATIONAL GATEWAY", matSteel, matEnaRed, matWhite, 9.0f);

            BuildKenhaGantry(root, new Vector3(-1380f * ms, 0f, 755f * ms), -45f,
                "KISUMU LAKESIDE CITY  •  2 HIGHWAYS NORTH\n▲ VIHIGA / KAKAMEGA / KITALE (A1)   |   ◄ BUNGOMA / MALABA UGANDA (C33)", matSteel, matKenhaGreen, matWhite, 12.2f);

            BuildKenhaGantry(root, new Vector3(-1795f * ms, 0f, 1390f * ms), -62f,
                "KENYA — UGANDA BORDER  (MALABA CUSTOMS)\nEAST AFRICA NORTHERN TRANSIT CORRIDOR (A104)", matSteel, matEnaRed, matWhite, 9.4f);

            BuildKenhaGantry(root, new Vector3(-745f * ms, 0f, 758f * ms), -76f,
                "TOTAL (MAU SUMMIT) CLIMBING SPLIT\n▲ TIMBOROA / ELDORET / MALABA (A104)   |   ◄ KERICHO / KISUMU (B1)", matSteel, matKenhaGreen, matWhite, 10.4f);

            BuildKenhaGantry(root, new Vector3(-400f * ms, 0f, 646f * ms), -42f,
                "NAKURU CITY  •  GREAT RIFT CAPITAL\nSALGAA CLIMBING LANE  •  TOTAL  •  ELDORET (A104)", matSteel, matKenhaGreen, matWhite, 12.2f);

            BuildKenhaGantry(root, new Vector3(-905f * ms, 0f, 1110f * ms), -22f,
                "ELDORET CITY  •  HOME OF CHAMPIONS\nWEBUYE  •  KITALE  •  BUNGOMA  •  UGANDA BORDER", matSteel, matKenhaGreen, matWhite, 12.2f);

            BuildKenhaGantry(root, new Vector3(355f * ms, 0f, -25f * ms), 124f,
                "A109 MOMBASA ROAD  •  TSAVO CORRIDOR\nMTITO ANDEI  •  VOI  •  MARIAKANI  •  MOMBASA", matSteel, matKenhaGreen, matWhite, 11.6f);

            BuildKenhaGantry(root, new Vector3(1145f * ms, 0f, -165f * ms), 32f,
                "B8 NORTH COAST HIGHWAY  •  INDIAN OCEAN\nKILIFI CREEK  •  MALINDI BEACH TERMINUS AHEAD", matSteel, matKenhaGreen, matWhite, 11.2f);

            // 3. Mombasa Moi Avenue Elephant Tusks Arch is built cleanly (road-tangent aligned, wide & unobstructed)
            //    by KenyaRealLandmarksAndSignageBuilder.BuildMombasaElephantTusksAndPort (no narrow colliding duplicate here!).
            Vector2 msaXZ = KenyaNetworkData.Hubs[38].xz;
            var tusks = new GameObject("Mombasa_MoiAve_PalmBoulevard").transform;
            tusks.SetParent(root, false);
            tusks.position = new Vector3(msaXZ.x, KenyaNetworkData.GetElevationAt(msaXZ), msaXZ.y);
            tusks.rotation = Quaternion.Euler(0f, KenyaNetworkData.Hubs[38].roadYawDeg, 0f);

            // Lush Real Sculpted Coastal Coconut Palm Boulevard flanking Mombasa Moi Avenue — strictly verified OFF all tarmac!
            var matPalmBark = GetMat("AcaciaBarkPBR", new Color(0.76f, 0.70f, 0.62f), 0.08f, 0f, null, texBarkAlb, texBarkNrm, new Vector2(1f, 3f), 1.35f);
            var texPalmFrond = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FloraTexFolder}/Foliage_Palm_Frond.png") ?? texLeafCluster;
            var matPalmLeaf = GetMat("MombasaPalmRealLeaf", new Color(0.96f, 1.00f, 0.92f), 0.22f, 0f, null, texPalmFrond, null, Vector2.one, 1f, alphaClipDoubleSided: true);
            var realPalmPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{RealTreesFolder}/Kenya_Tree_Palm_Real.glb");
            float[] palmZs = { -22f, -10f, 12f, 26f, 52f };
            for (int pz = 0; pz < palmZs.Length; pz++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 worldCand = Vector3.zero;
                    bool palmClear = false;
                    for (float lat = 15.0f; lat <= 27.0f; lat += 2.0f)
                    {
                        Vector3 wp = tusks.TransformPoint(new Vector3(side * lat, 0f, palmZs[pz]));
                        Vector2 wxz = new Vector2(wp.x, wp.z);
                        if (KenyaNetworkData.DistanceToAnyTarmacEdge(wxz) >= 4.6f &&
                            KenyaNetworkData.IsClearOfAllRoundabouts(wxz, 22f))
                        {
                            wp.y = KenyaNetworkData.GetElevationAt(wp.x, wp.z) - 0.05f;
                            worldCand = wp;
                            palmClear = true;
                            break;
                        }
                    }
                    if (!palmClear) continue;

                    var pTr = new GameObject($"MombasaAvePalm_{pz}_{side}").transform;
                    pTr.SetParent(tusks, true);
                    pTr.position = worldCand;
                    pTr.rotation = Quaternion.Euler(0f, (pz * 73 + side * 40) % 360, 0f);
                    var palmCap = pTr.gameObject.AddComponent<CapsuleCollider>();
                    palmCap.center = new Vector3(0f, 2.3f, 0f);
                    palmCap.radius = 0.42f;
                    palmCap.height = 4.6f;
                    float scl = 1.02f + (pz % 2) * 0.16f;
                    if (realPalmPrefab != null)
                    {
                        var inst = (GameObject)PrefabUtility.InstantiatePrefab(realPalmPrefab);
                        inst.name = "RealCoastalPalm";
                        inst.transform.SetParent(pTr, false);
                        inst.transform.localPosition = Vector3.zero;
                        inst.transform.localRotation = Quaternion.identity;
                        inst.transform.localScale = Vector3.one * scl;
                        foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            bool isCanopy = mr.gameObject.name.IndexOf("Canopy", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                            mr.gameObject.name.IndexOf("Leaf", System.StringComparison.OrdinalIgnoreCase) >= 0;
                            mr.sharedMaterial = isCanopy ? matPalmLeaf : matPalmBark;
                        }
                    }
                    else
                    {
                        CreateCustomMesh("Trunk", pTr, Vector3.zero, Quaternion.identity, Vector3.one * scl, KenyaSculptedMeshFactory.PalmTrunkMesh, matPalmBark, false);
                        CreateCustomMesh("Crown", pTr, Vector3.zero, Quaternion.identity, Vector3.one * scl, KenyaSculptedMeshFactory.PalmCrownMesh, matPalmLeaf, false);
                    }
                }
            }

            // 4. Kenyan Highway Billboards (Grounded to 3D elevation & clear of 6-lane tarmac!)
            string bbBrand = KenyaCommercialManagerWindow.UseCommercialSafeBrands
                ? "SAFARITEL 5G  •  M-PAY\nCONNECTING ALL 41 KENYAN TOWNS"
                : "SAFARICOM 5G  •  M-PESA\nTUWAWEZESHE KENYA";
            string bbCoach = KenyaCommercialManagerWindow.UseCommercialSafeBrands
                ? "SAVANNA EXPRESS COACH\nNAIROBI • KISII • KISUMU • MOMBASA"
                : "ENA COACH  EXPRESS\nNAIROBI • KISII • KISUMU • MOMBASA";
            float bbMs = KenyaNetworkData.MapScale;
            BuildBillboard(root, new Vector3(17.5f, KenyaNetworkData.GetElevationAt(17.5f, 146f) + 0.16f, 146f), -16f, bbBrand, matSafeGreen, matSteel, matWhite);
            BuildBillboard(root, new Vector3(-515f * bbMs, KenyaNetworkData.GetElevationAt(-515f * bbMs, 152f * bbMs) + 0.16f, 152f * bbMs), -90f, bbCoach, matEnaRed, matSteel, matWhite);
        }

        private static void BuildKenhaGantry(Transform parent, Vector3 pos, float yawDeg, string text, Material matSteel, Material matBoard, Material matWhite, float legHalfSpan = 9.2f)
        {
            // Snap gantry squarely to the actual highway centerline & tangent so BOTH steel legs plant strictly OFF tarmac!
            Quaternion approxRot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 approxFwd = approxRot * Vector3.forward;
            if (KenyaNetworkData.FindNearestRoadPoint(pos, out Vector3 roadPt, out Vector3 roadFwd, out float d) && d < 35f)
            {
                pos = roadPt;
                if (Vector3.Dot(roadFwd, approxFwd) < 0f) roadFwd = -roadFwd;
                yawDeg = Mathf.Atan2(roadFwd.x, roadFwd.z) * Mathf.Rad2Deg;
            }
            if (!KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(pos.x, pos.z), 12f))
            {
                Vector3 fwd = Quaternion.Euler(0f, yawDeg, 0f) * Vector3.forward;
                for (int step = 1; step <= 6; step++)
                {
                    Vector3 backCand = pos - fwd * (step * 10f);
                    if (KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(backCand.x, backCand.z), 14f) &&
                        KenyaNetworkData.FindNearestRoadPoint(backCand, out Vector3 snPt, out Vector3 snFwd, out float sd) && sd < 15f)
                    {
                        pos = snPt;
                        if (Vector3.Dot(snFwd, fwd) < 0f) snFwd = -snFwd;
                        yawDeg = Mathf.Atan2(snFwd.x, snFwd.z) * Mathf.Rad2Deg;
                        break;
                    }
                }
            }

            // Guarantee BOTH gantry support legs sit strictly outside ALL road tarmac edges (NEVER in the road!)
            Vector3 right = Quaternion.Euler(0f, yawDeg, 0f) * Vector3.right;
            float safeHalfSpan = legHalfSpan;
            bool legsClear = false;
            for (float hs = Mathf.Max(legHalfSpan, 9.2f); hs <= 17.5f; hs += 1.2f)
            {
                Vector3 pL = pos - right * hs;
                Vector3 pR = pos + right * hs;
                if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(pL.x, pL.z)) >= 1.4f &&
                    KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(pR.x, pR.z)) >= 1.4f)
                {
                    safeHalfSpan = hs;
                    legsClear = true;
                    break;
                }
            }
            if (!legsClear) return; // Never place a gantry if a junction prevents clear leg placement!

            pos.y = KenyaNetworkData.GetElevationAt(pos.x, pos.z);
            var tr = new GameObject($"KenhaGantry_{pos.x:0}_{pos.z:0}").transform;
            tr.SetParent(parent, false);
            tr.position = pos;
            tr.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            float span = safeHalfSpan * 2f + 0.8f;
            var legLGo = CreateCylinder("LegL", tr, new Vector3(-safeHalfSpan, 4.15f, 0f), new Vector3(0.38f, 4.15f, 0.38f), matSteel);
            legLGo.AddComponent<BoxCollider>();
            var legRGo = CreateCylinder("LegR", tr, new Vector3(safeHalfSpan, 4.15f, 0f), new Vector3(0.38f, 4.15f, 0.38f), matSteel);
            legRGo.AddComponent<BoxCollider>();
            CreateBox("CrossTrussTop", tr, new Vector3(0f, 8.10f, 0f), new Vector3(span, 0.36f, 0.42f), matSteel, false);
            CreateBox("CrossTrussBot", tr, new Vector3(0f, 7.10f, 0f), new Vector3(span, 0.28f, 0.42f), matSteel, false);

            CreateBox("SignFrame", tr, new Vector3(0f, 7.65f, -0.26f), new Vector3(14.8f, 2.45f, 0.14f), matWhite, false);
            CreateBox("SignBoard", tr, new Vector3(0f, 7.65f, -0.30f), new Vector3(14.5f, 2.18f, 0.14f), matBoard, false);
            CreateWorldSignText("SignText", tr, text, new Vector3(0f, 7.65f, -0.40f), new Vector2(14.0f, 2.02f), 3.4f, Palette.EnaBodyWhite, Quaternion.identity, noWrap: false);

            // Double-sided rear KeNHA green gantry board so drivers approaching from either direction never see a blank grey back!
            CreateBox("SignFrameBack", tr, new Vector3(0f, 7.65f, 0.26f), new Vector3(14.8f, 2.45f, 0.14f), matWhite, false);
            CreateBox("SignBoardBack", tr, new Vector3(0f, 7.65f, 0.30f), new Vector3(14.5f, 2.18f, 0.14f), matBoard, false);
            CreateWorldSignText("SignTextBack", tr, text, new Vector3(0f, 7.65f, 0.40f), new Vector2(14.0f, 2.02f), 3.4f, Palette.EnaBodyWhite, Quaternion.Euler(0f, 180f, 0f), noWrap: false);
        }

        private static void BuildHighwayBiomeFoliage(Transform parent)
        {
            var root = new GameObject("Kenya_Biome_Acacia_And_Palm_Trees").transform;
            root.SetParent(parent, false);

            var matBark = GetMat("AcaciaBarkPBR", new Color(0.76f, 0.70f, 0.62f), 0.08f, 0f, null, texBarkAlb, texBarkNrm, new Vector2(1f, 3f), 1.35f);
            var matLeaf = GetMat("AcaciaLeafAlpha", Color.white, 0.12f, 0f, null, texLeafCluster, null, Vector2.one, 1f, alphaClipDoubleSided: true);
            var rng = new System.Random(254777);

            // Populate branching Kenyan Acacia & Coastal/Lakeside Palm trees smoothly along all 15 highway corridors (grounded to 3D elevation!)
            for (int h = 0; h < KenyaNetworkData.Highways.Length; h++)
            {
                var pts = KenyaNetworkData.SampleHighway(KenyaNetworkData.Highways[h], 44f);
                for (int i = 1; i < pts.Count - 1; i++)
                {
                    Vector3 p = pts[i];
                    if (h == 0 && p.z < 165f) continue; // Nairobi CBD has its own formal boulevard planters!
                    if (IsNearAnyHubOrRoundabout(new Vector2(p.x, p.z), 48f)) continue;

                    Vector3 fwd = (pts[i + 1] - pts[i - 1]); fwd.y = 0f; fwd.Normalize();
                    Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                    bool isPalmRegion = (p.x > 800f && p.z < 200f) || (p.x < -1420f && p.z > -260f && p.z < 920f); // Coast (Mombasa-Malindi) or Lake Victoria (Sori-Homa Bay-Kisumu)!

                    for (int side = -1; side <= 1; side += 2)
                    {
                        if (rng.NextDouble() < 0.32) continue;
                        float offset = 16.5f + (float)rng.NextDouble() * 16f;
                        Vector3 treePos = p + right * (side * offset);
                        if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(treePos.x, treePos.z)) < 5.0f) continue;
                        treePos.y = KenyaNetworkData.GetElevationAt(treePos.x, treePos.z) - 0.08f;
                        float yaw = (float)(rng.NextDouble() * 360.0);
                        float scl = 0.95f + (float)rng.NextDouble() * 0.45f;

                        var tr = new GameObject(isPalmRegion ? $"KenyaPalm_{h}_{i}_{side}" : $"KenyaAcacia_{h}_{i}_{side}").transform;
                        tr.SetParent(root, false);
                        tr.position = treePos;

                        if (isPalmRegion)
                        {
                            CreateCustomMesh("PalmTrunk", tr, Vector3.zero, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scl, KenyaSculptedMeshFactory.PalmTrunkMesh, matBark, false);
                            CreateCustomMesh("PalmCrown", tr, Vector3.zero, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scl, KenyaSculptedMeshFactory.PalmCrownMesh, matLeaf, false);
                        }
                        else
                        {
                            CreateCustomMesh("AcaciaTrunk", tr, Vector3.zero, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scl, KenyaSculptedMeshFactory.TreeTrunkMesh, matBark, false);
                            CreateCustomMesh("AcaciaCrown", tr, Vector3.zero, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scl, KenyaSculptedMeshFactory.TreeFoliageMesh, matLeaf, false);
                        }
                        // Solid collidable trunk so hitting any roadside tree stops the bus instead of passing through!
                        var trunkCol = tr.gameObject.AddComponent<CapsuleCollider>();
                        trunkCol.center = new Vector3(0f, 2.3f, 0f);
                        trunkCol.radius = Mathf.Clamp(0.42f * scl, 0.34f, 0.65f);
                        trunkCol.height = 4.6f;
                    }
                }
            }
        }

        private static bool IsNearAnyHubOrRoundabout(Vector2 xz, float radius)
        {
            for (int i = 0; i < KenyaNetworkData.Hubs.Length; i++)
            {
                if (Vector2.Distance(xz, KenyaNetworkData.Hubs[i].xz) < radius) return true;
            }
            for (int r = 0; r < KenyaNetworkData.Roundabouts.Length; r++)
            {
                if (Vector2.Distance(xz, KenyaNetworkData.Roundabouts[r].center) < radius) return true;
            }
            return false;
        }

        private static int BuildFullKenyaSplineTraffic(Transform parent)
        {
            var root = new GameObject("Kenya_Highway_LHT_Traffic").transform;
            root.SetParent(parent, false);

            var matTire = GetMat("TireRubberPBR", Color.white, 0.22f, 0f, null, texTireAlb, texTireNrm, new Vector2(1f, 3f), 1.2f);
            var matRim = GetMat("WheelRimAlloy", Palette.WheelRimAlloy, 0.85f, 0.85f);
            var matGlass = GetMat("EnaGlassDark", Palette.EnaGlassDark, 0.94f, 0.30f);
            var matHeadlight = GetMat("HeadlightWarm", Palette.HeadlightWarm, 0.85f, 0f, Palette.HeadlightWarm * 2.6f);
            var matTail = GetMat("TaillightRed", Palette.TaillightRed, 0.65f, 0f, Palette.TaillightRed * 1.6f);

            // Load the user's 100%-OWNED BLENDER 5.3 HERO COACH, PARCEL LORRY & 16.5m SEMI-TRAILER TRANSIT TRUCK!
            var realTrafficCatalog = new List<(GameObject prefab, float targetLen, float extraYaw, bool remapFbxUrp)>();
            var ownedCoachPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(OwnedCoachAssetPath);
            var ownedLorryPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(OwnedLorryAssetPath);
            var ownedSemiTrailerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(OwnedSemiTrailerAssetPath);
            if (ownedCoachPrefab != null) realTrafficCatalog.Add((ownedCoachPrefab, 13.2f, 0f, false));
            if (ownedLorryPrefab != null) realTrafficCatalog.Add((ownedLorryPrefab, 8.35f, 0f, false));

            var rrPrefab = KenyaCommercialManagerWindow.UseCommercialSafeBrands ? null : AssetDatabase.LoadAssetAtPath<GameObject>(RangeRoverAssetPath);
            if (!KenyaCommercialManagerWindow.UseCommercialSafeBrands)
            {
                var frrPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(IsuzuFrrAssetPath);
                var txPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(IsuzuTxAssetPath);
                var g7Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MarcopoloG7AssetPath);
                var g7ExpPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MarcopoloExpressAssetPath);
                var yutongPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(YutongEts2AssetPath);

                if (rrPrefab != null) realTrafficCatalog.Add((rrPrefab, 4.88f, 90f, true));
                if (frrPrefab != null) realTrafficCatalog.Add((frrPrefab, 7.90f, 0f, false));
                if (yutongPrefab != null) realTrafficCatalog.Add((yutongPrefab, 9.85f, 0f, false));
                if (txPrefab != null) realTrafficCatalog.Add((txPrefab, 7.50f, 0f, false));
                if (g7ExpPrefab != null) realTrafficCatalog.Add((g7ExpPrefab, 13.4f, 180f, false));
                if (g7Prefab != null) realTrafficCatalog.Add((g7Prefab, 13.4f, 180f, false));
            }

            // A) INTER-TOWN HIGHWAY TRAFFIC ACROSS ALL 15 CORRIDORS + HEAVY 16.5m SEMI-TRAILERS ON TRANSIT CORRIDORS!
            // Heavy Semi-Trailers ride prominently in Kisumu (H4, H5, H6, H11), Nakuru-Salgaa-Total-Eldoret-Malaba (H12, H13), and Mombasa Rd (H14)!
            int seed = 0;
            int totalSpawned = 0;

            for (int h = 0; h < KenyaNetworkData.Highways.Length; h++)
            {
                var hDef = KenyaNetworkData.Highways[h];
                // Dense, lively Kenyan highway traffic scaled for our 3.0x National Map (paired with Dynamic Proximity Recycling!)
                int count = (h == 0 || h == 7 || h == 12 || h == 13 || h == 14) ? 5 : 3;
                for (int dir = 0; dir < 2; dir++)
                {
                    bool fwd = (dir == 0);
                    for (int k = 0; k < count; k++)
                    {
                        float progress = (k + 0.42f) / count;
                        if (h == 0 && fwd && progress < 0.48f) progress = 0.62f; // clear player start in Nairobi CBD

                        bool spawnHeavySemi = hDef.heavyTrailers && ownedSemiTrailerPrefab != null && (k == 0);
                        KenyaSplineTraffic ai;
                        if (spawnHeavySemi)
                        {
                            // Heavy 16.5m Kenyan Semi-Trailer Transit Truck ("TRANS-AFRICA LOGISTICS — KDX 882T")!
                            ai = CreateHighDetailKenyanTrafficVehicle(
                                root, $"KenyaSemiTrailer_H{h}_{(fwd ? "F" : "R")}_{k}",
                                ownedSemiTrailerPrefab, 16.5f, 0f, false, seed++, matTire, matRim, matGlass, matHeadlight, matTail);
                        }
                        else if (realTrafficDropPrefabs != null && realTrafficDropPrefabs.Count > 0 && (seed % 2 == 0))
                        {
                            var dropPrefab = realTrafficDropPrefabs[(seed++) % realTrafficDropPrefabs.Count];
                            float estLen = EstimateRealVehicleLength(dropPrefab.name);
                            ai = CreateHighDetailKenyanTrafficVehicle(
                                root, $"RuralBlender_H{h}_{(fwd ? "F" : "R")}_{k}_{dropPrefab.name}",
                                dropPrefab, estLen, 0f, false, seed, matTire, matRim, matGlass, matHeadlight, matTail);
                        }
                        else if (realTrafficCatalog.Count > 0)
                        {
                            var entry = realTrafficCatalog[seed % realTrafficCatalog.Count];
                            ai = CreateHighDetailKenyanTrafficVehicle(
                                root, $"RuralHighway_H{h}_{(fwd ? "F" : "R")}_{k}_{entry.prefab.name}",
                                entry.prefab, entry.targetLen, entry.extraYaw, entry.remapFbxUrp, seed, matTire, matRim, matGlass, matHeadlight, matTail);
                            seed++;
                        }
                        else
                        {
                            ai = CreateSplineTrafficVehicle(root, $"KenyaMatatuPSV_H{h}_{(fwd ? "F" : "R")}_{k}", 0, seed++, matTire, matRim, matGlass, matHeadlight, matTail);
                        }

                        ai.highwayIndex = h;
                        ai.forwardDirection = fwd;
                        ai.startNormalizedProgress = progress;
                        // Heavy Semi-Trailers use the outer climbing lane on 3-lane escarpments & slow outer lane on 6-lane expressways!
                        ai.laneOffsetMeters = hDef.roadClass == KenyaNetworkData.RoadClass.CityExpressway6Lane
                            ? (spawnHeavySemi ? 7.2f : 3.8f)
                            : (hDef.roadClass == KenyaNetworkData.RoadClass.Climbing3Lane
                                ? (spawnHeavySemi ? 6.2f : 2.5f)
                                : 3.45f);
                        ai.cruiseSpeed = spawnHeavySemi ? 11.4f : ((h == 0 ? 12.0f : 15.8f) + (seed % 4) * 1.4f);
                        totalSpawned++;
                    }
                }
            }

            // A2) 20 TWIN SISTER ENA COACH BUSES (exact same 8K Blender Marcopolo Paradiso G7 1200 as the player's bus,
            //     each carrying a DIFFERENT realistic Kenyan number plate — never KDL 166V — and honking when passing!)
            var twinG7Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnaCoachG7Builder.PrefabPath)
                            ?? AssetDatabase.LoadAssetAtPath<GameObject>(CustomEnaCoachAssetPath)
                            ?? ownedCoachPrefab;
            if (twinG7Prefab != null)
            {
                string[] sisterPlates = KenyaEnaTerminalBuilder.HighwaySisterPlates;
                (int hIdx, bool fwd, float startN, float lane, float spd)[] sisterRoutes =
                {
                    ( 0, false, 0.30f, 3.8f, 18.8f), // Oncoming twin ENA Coach on A2 right outside Nairobi HQ!
                    ( 0, true,  0.64f, 3.8f, 20.2f),
                    ( 0, false, 0.82f, 3.8f, 19.6f),
                    ( 1, false, 0.45f, 3.45f, 20.0f),
                    ( 4, false, 0.32f, 2.5f, 20.2f), // A1 Kisii -> Kisumu
                    ( 4, true,  0.68f, 2.5f, 21.0f),
                    ( 7, false, 0.14f, 2.5f, 19.6f), // B3 Nairobi -> Mai Mahiu -> Narok -> Kisii (4 sister coaches!)
                    ( 7, false, 0.38f, 2.5f, 20.2f),
                    ( 7, false, 0.66f, 2.5f, 20.5f),
                    ( 7, true,  0.52f, 2.5f, 20.8f),
                    (10, false, 0.46f, 2.5f, 20.0f), // B1 Kericho Tea Highlands
                    (11, true,  0.54f, 3.45f, 20.4f),
                    (12, false, 0.24f, 2.5f, 21.0f), // A104 Naivasha -> Nakuru -> Salgaa
                    (12, false, 0.56f, 2.5f, 21.2f),
                    (12, true,  0.74f, 2.5f, 21.0f),
                    (13, false, 0.42f, 2.5f, 20.6f), // A104 Eldoret -> Webuye
                    (14, false, 0.18f, 3.8f, 21.8f), // A109 Mombasa Rd (3 sister coaches!)
                    (14, false, 0.54f, 3.8f, 22.0f),
                    (14, true,  0.38f, 3.8f, 21.5f),
                    (15, false, 0.48f, 3.45f, 20.4f), // B1 Kisumu -> Busia
                };
                bool useTwinBuilder = twinG7Prefab.name.Contains("MarcopoloG7_Drivable");
                for (int si = 0; si < sisterRoutes.Length; si++)
                {
                    var sr = sisterRoutes[si];
                    if (sr.hIdx >= KenyaNetworkData.Highways.Length) continue;
                    string plate = sisterPlates[si % sisterPlates.Length];
                    KenyaSplineTraffic ai = useTwinBuilder
                        ? CreateTwinSisterEnaCoachTraffic(root, $"SisterENA_{plate.Replace(" ", "")}_H{sr.hIdx}", twinG7Prefab, plate)
                        : CreateHighDetailKenyanTrafficVehicle(root, $"SisterENA_H{sr.hIdx}_{(sr.fwd ? "F" : "R")}_{si}", twinG7Prefab, 13.4f, 0f, false, seed++, matTire, matRim, matGlass, matHeadlight, matTail);
                    ai.isEnaSisterCoach = true;
                    ai.sisterPlateNumber = plate;
                    ai.highwayIndex = sr.hIdx;
                    ai.forwardDirection = sr.fwd;
                    ai.startNormalizedProgress = sr.startN;
                    ai.laneOffsetMeters = sr.lane;
                    ai.cruiseSpeed = sr.spd;
                    totalSpawned++;
                }
            }

            // A2) EXTRA HEAVY 16.5m SEMI-TRAILER TRANSIT CONVOYS specifically in KISUMU & NAKURU–SALGAA–ELDORET!
            if (ownedSemiTrailerPrefab != null)
            {
                (string tag, int hIdx, bool fwd, float minN, float maxN, float startN, float lane)[] trailerConvoys =
                {
                    ("KisumuTrailer_A1",     4, true,  0.62f, 0.96f, 0.78f, 6.2f),
                    ("KisumuTrailer_B1",    11, false, 0.08f, 0.65f, 0.25f, 3.45f),
                    ("NakuruSalgaaTrailer", 12, true,  0.46f, 0.96f, 0.56f, 6.2f),
                    ("TotalEldoretTrailer", 13, true,  0.06f, 0.56f, 0.28f, 6.2f),
                    ("EldoretMalabaTrailer",13, false, 0.42f, 0.94f, 0.64f, 6.2f),
                    ("MombasaPortTrailer",  14, false, 0.12f, 0.68f, 0.35f, 7.2f),
                };
                for (int t = 0; t < trailerConvoys.Length; t++)
                {
                    var tc = trailerConvoys[t];
                    var ai = CreateHighDetailKenyanTrafficVehicle(
                        root, $"HeavyTransit_{tc.tag}",
                        ownedSemiTrailerPrefab, 16.5f, 0f, false, seed++, matTire, matRim, matGlass, matHeadlight, matTail);
                    ai.highwayIndex = tc.hIdx;
                    ai.forwardDirection = tc.fwd;
                    ai.limitToSubRange = true;
                    ai.rangeMinNorm = tc.minN;
                    ai.rangeMaxNorm = tc.maxN;
                    ai.startNormalizedProgress = tc.startN;
                    ai.laneOffsetMeters = tc.lane;
                    ai.cruiseSpeed = 10.6f + (t % 3) * 0.9f;
                    totalSpawned++;
                }
            }

            // B) LIVELY MAJOR-CITY TRAFFIC CLUSTERS (Nairobi 6-Lane, Kisumu, Nakuru, Eldoret, Mombasa & Kisii!)
            (string townTag, int highwayIdx, float minN, float maxN, int perDir, float lane)[] majorTownClusters =
            {
                ("NairobiCBD",  0, 0.08f, 0.92f, 3, 5.4f),
                ("KisumuCity",  4, 0.66f, 0.96f, 2, 5.0f),
                ("NakuruCity", 12, 0.46f, 0.78f, 2, 5.0f),
                ("EldoretCity",13, 0.24f, 0.58f, 2, 5.0f),
                ("MombasaCity",14, 0.52f, 0.78f, 3, 5.4f),
                ("KisiiTown",   7, 0.78f, 0.96f, 2, 4.4f)
            };

            for (int c = 0; c < majorTownClusters.Length; c++)
            {
                var cl = majorTownClusters[c];
                for (int dir = 0; dir < 2; dir++)
                {
                    bool fwd = (dir == 0);
                    for (int k = 0; k < cl.perDir; k++)
                    {
                        float localProg = (k + 0.30f) / cl.perDir;
                        if (cl.highwayIdx == 0 && fwd && localProg < 0.45f) localProg = 0.52f + k * 0.16f;

                        KenyaSplineTraffic ai;
                        if (realTrafficDropPrefabs != null && realTrafficDropPrefabs.Count > 0)
                        {
                            var dropPrefab = realTrafficDropPrefabs[(seed++) % realTrafficDropPrefabs.Count];
                            float estLen = EstimateRealVehicleLength(dropPrefab.name);
                            ai = CreateHighDetailKenyanTrafficVehicle(
                                root, $"DropTraffic_{cl.townTag}_{(fwd ? "F" : "R")}_{k}_{dropPrefab.name}",
                                dropPrefab, estLen, 0f, false, seed, matTire, matRim, matGlass, matHeadlight, matTail);
                        }
                        else if (rrPrefab != null && (seed % 5 == 4))
                        {
                            ai = CreateHighDetailKenyanTrafficVehicle(
                                root, $"TownSUV_{cl.townTag}_{(fwd ? "F" : "R")}_{k}_RangeRover",
                                rrPrefab, 4.88f, 90f, true, seed++, matTire, matRim, matGlass, matHeadlight, matTail);
                        }
                        else
                        {
                            int ownedKind = (seed++) % 4;
                            ai = CreateOwnedSculptedTrafficVehicle(
                                root, $"OwnedKenyaCar_{cl.townTag}_{(fwd ? "F" : "R")}_{k}",
                                ownedKind, seed, matTire, matRim, matGlass, matHeadlight, matTail);
                        }

                        ai.highwayIndex = cl.highwayIdx;
                        ai.forwardDirection = fwd;
                        ai.limitToSubRange = true;
                        ai.rangeMinNorm = fwd ? cl.minN : (1f - cl.maxN);
                        ai.rangeMaxNorm = fwd ? cl.maxN : (1f - cl.minN);
                        ai.startNormalizedProgress = Mathf.Repeat(localProg, 1f);
                        ai.laneOffsetMeters = (k % 2 == 0) ? cl.lane : (cl.lane - 2.4f);
                        ai.cruiseSpeed = 11.4f + (seed % 4) * 1.2f;
                        totalSpawned++;
                    }
                }
            }
            // C) REGIONAL AUTHENTIC KENYAN TRAFFIC:
            //    1. Boda-Boda Motorbikes in ALL Major Cities
            //    2. Tuk-Tuk Auto-Rickshaws specifically in KISUMU & MOMBASA / COAST!
            //    3. Stainless-Steel Dairy Milk Tankers in KENYA MILK ZONES (Eldoret, Nakuru, Naivasha, Kericho, Bomet!)
            //    4. Non-Drivable AI Kenya Police Land Cruiser 79 Highway Patrol Cruisers with flashing beacons!
            var bodaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{MegaPackFolder}/Kenya_BodaBoda_Motorbike.glb");
            var tukPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{MegaPackFolder}/Kenya_TukTuk_Rickshaw.glb");
            var milkPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{MegaPackFolder}/Kenya_Milk_Tanker_Truck.glb");

            if (bodaPrefab != null)
            {
                (string tag, int hIdx, float minN, float maxN, float lane)[] bodaZones =
                {
                    ("NairobiBoda1", 0, 0.08f, 0.85f, 8.6f), ("NairobiBoda2", 0, 0.15f, 0.90f, 8.6f),
                    ("KisumuBoda1",  4, 0.72f, 0.96f, 7.6f), ("NakuruBoda1", 12, 0.45f, 0.75f, 7.6f),
                    ("EldoretBoda1",13, 0.28f, 0.56f, 7.6f), ("MombasaBoda1",14, 0.56f, 0.76f, 8.2f),
                    ("KisiiBoda1",   7, 0.80f, 0.96f, 6.4f), ("NarokBoda1",   7, 0.30f, 0.48f, 5.4f),
                };
                for (int bi = 0; bi < bodaZones.Length; bi++)
                {
                    var bz = bodaZones[bi];
                    var ai = CreateHighDetailKenyanTrafficVehicle(root, $"BodaBoda_{bz.tag}", bodaPrefab, 2.05f, 0f, false, seed++, matTire, matRim, matGlass, matHeadlight, matTail);
                    ai.highwayIndex = bz.hIdx;
                    ai.forwardDirection = (bi % 2 == 0);
                    ai.limitToSubRange = true;
                    ai.rangeMinNorm = bz.minN; ai.rangeMaxNorm = bz.maxN;
                    ai.startNormalizedProgress = 0.25f + (bi % 3) * 0.25f;
                    ai.laneOffsetMeters = bz.lane;
                    ai.cruiseSpeed = 12.8f + (bi % 3) * 1.4f;
                    totalSpawned++;
                }
            }

            if (tukPrefab != null)
            {
                // Iconic Kisumu & Mombasa Tuk-Tuks!
                (string tag, int hIdx, bool fwd, float minN, float maxN, float lane)[] tukZones =
                {
                    ("KisumuTuk1",   4, true,  0.70f, 0.96f, 7.2f),
                    ("KisumuTuk2",   4, false, 0.04f, 0.30f, 7.2f),
                    ("KisumuTuk3",   5, true,  0.04f, 0.26f, 4.4f),
                    ("MombasaTuk1", 14, true,  0.54f, 0.78f, 7.8f),
                    ("MombasaTuk2", 14, false, 0.22f, 0.46f, 7.8f),
                    ("MombasaTuk3", 14, true,  0.60f, 0.86f, 7.6f),
                };
                for (int ti = 0; ti < tukZones.Length; ti++)
                {
                    var tz = tukZones[ti];
                    var ai = CreateHighDetailKenyanTrafficVehicle(root, $"TukTuk_{tz.tag}", tukPrefab, 2.80f, 0f, false, seed++, matTire, matRim, matGlass, matHeadlight, matTail);
                    ai.highwayIndex = tz.hIdx;
                    ai.forwardDirection = tz.fwd;
                    ai.limitToSubRange = true;
                    ai.rangeMinNorm = tz.minN; ai.rangeMaxNorm = tz.maxN;
                    ai.startNormalizedProgress = 0.20f + ti * 0.14f;
                    ai.laneOffsetMeters = tz.lane;
                    ai.cruiseSpeed = 10.6f + (ti % 2) * 1.1f;
                    totalSpawned++;
                }
            }

            if (milkPrefab != null)
            {
                // Kenyan Highland Milk Tanker Trucks in Dairy Milk Zones (Eldoret, Nakuru/Naivasha, Kericho, Bomet/Sotik)!
                (string tag, int hIdx, bool fwd, float startN, float lane)[] milkZones =
                {
                    ("EldoretMilk1",   13, true,  0.34f, 6.0f),
                    ("EldoretMilk2",   13, false, 0.62f, 6.0f),
                    ("NakuruMilk1",    12, true,  0.42f, 6.0f),
                    ("NaivashaMilk2",  12, false, 0.72f, 6.0f),
                    ("KerichoMilk1",   10, true,  0.48f, 5.8f),
                    ("BometSotikMilk",  7, true,  0.62f, 5.8f),
                };
                for (int mi = 0; mi < milkZones.Length; mi++)
                {
                    var mz = milkZones[mi];
                    var ai = CreateHighDetailKenyanTrafficVehicle(root, $"MilkTanker_{mz.tag}", milkPrefab, 8.6f, 0f, false, seed++, matTire, matRim, matGlass, matHeadlight, matTail);
                    ai.highwayIndex = mz.hIdx;
                    ai.forwardDirection = mz.fwd;
                    ai.startNormalizedProgress = mz.startN;
                    ai.laneOffsetMeters = mz.lane;
                    ai.cruiseSpeed = 12.2f + (mi % 2) * 0.8f;
                    totalSpawned++;
                }
            }

            // D) NON-DRIVABLE AI KENYA POLICE PATROL LAND CRUISERS (Flashing blue/red roof lights, real police highway duty!)
            var hiluxPolPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/KenyaStreetSim/ImportedModels/RealTraffic/Kenya_Hilux_DoubleCab_Pickup.glb");
            if (hiluxPolPrefab != null)
            {
                var matPolWhite = GetMat("KenyaPoliceTrafficWhite", new Color(0.95f, 0.96f, 0.98f), 0.72f, 0.14f);
                var matPolBlue = GetMat("KenyaPoliceBeaconBlue", new Color(0.10f, 0.45f, 1.00f), 0.85f, 0.10f, new Color(0.10f, 0.45f, 1.0f) * 3.5f);
                var matPolRed = GetMat("KenyaPoliceBeaconRed", new Color(0.98f, 0.12f, 0.10f), 0.85f, 0.10f, new Color(0.98f, 0.12f, 0.1f) * 3.5f);
                (string tag, int hIdx, bool fwd, float startN, float lane)[] patrolUnits =
                {
                    ("NairobiExpressPolice", 0,  true,  0.55f, 4.2f),
                    ("MombasaRdPolice",     14,  true,  0.32f, 4.2f),
                    ("RiftValleyPolice",    12,  false, 0.48f, 4.2f),
                    ("NarokB3Police",        7,  true,  0.38f, 4.0f),
                };
                for (int pi = 0; pi < patrolUnits.Length; pi++)
                {
                    var pu = patrolUnits[pi];
                    var ai = CreateHighDetailKenyanTrafficVehicle(root, $"AI_KenyaPolicePatrol_{pu.tag}", hiluxPolPrefab, 5.15f, 0f, false, seed++, matTire, matRim, matGlass, matHeadlight, matTail);
                    foreach (var r in ai.GetComponentsInChildren<Renderer>(true))
                    {
                        string rn = r.name.ToLowerInvariant();
                        if (rn.Contains("body") || rn.Contains("cab") || rn.Contains("bed") || rn.Contains("hood") || rn.Contains("door"))
                            r.sharedMaterial = matPolWhite;
                    }
                    var lbL = CreateBox("PoliceLightbarL", ai.transform, new Vector3(-0.32f, 1.98f, 0.15f), new Vector3(0.54f, 0.14f, 0.24f), matPolBlue, false);
                    var lbR = CreateBox("PoliceLightbarR", ai.transform, new Vector3(0.32f, 1.98f, 0.15f), new Vector3(0.54f, 0.14f, 0.24f), matPolRed, false);
                    ai.isPolicePatrolUnit = true;
                    ai.policeLightbarL = lbL.GetComponent<Renderer>();
                    ai.policeLightbarR = lbR.GetComponent<Renderer>();
                    ai.highwayIndex = pu.hIdx;
                    ai.forwardDirection = pu.fwd;
                    ai.startNormalizedProgress = pu.startN;
                    ai.laneOffsetMeters = pu.lane;
                    ai.cruiseSpeed = 17.5f;
                    totalSpawned++;
                }
            }

            // E) AI KENYAN INTERCITY BUSES & COACHES (All other Kenyan coaches run naturally as live highway traffic!)
            var aiCoachAssets = new List<(GameObject prefab, string tag, float len)>();
            var aiManP = AssetDatabase.LoadAssetAtPath<GameObject>(ManCoachAssetPath);
            var aiMarcP = AssetDatabase.LoadAssetAtPath<GameObject>(OwnedMarcopoloG8AssetPath);
            var aiSavP = AssetDatabase.LoadAssetAtPath<GameObject>(OwnedCoachAssetPath);
            if (aiManP != null) aiCoachAssets.Add((aiManP, "MAN_Express", 13.6f));
            if (aiMarcP != null) aiCoachAssets.Add((aiMarcP, "Marcopolo_DD", 14.2f));
            if (aiSavP != null) aiCoachAssets.Add((aiSavP, "Savanna_Intercity", 13.4f));

            if (aiCoachAssets.Count > 0)
            {
                (int hIdx, bool fwd, float startN, float lane)[] busRoutes =
                {
                    (14, true,  0.18f, 3.8f), // Mombasa Road outbound coach
                    (14, false, 0.56f, 3.8f), // Mombasa Road Nairobi-bound coach
                    (12, true,  0.26f, 3.6f), // Nairobi-Naivasha-Nakuru Rift Valley coach
                    (12, false, 0.68f, 3.6f), // Nakuru-Nairobi coach
                    ( 7, true,  0.22f, 3.4f), // Narok-Bomet-Kisii South Nyanza coach
                    ( 7, false, 0.72f, 3.4f), // Kisii-Narok-Nairobi coach
                    (13, true,  0.34f, 3.6f), // Eldoret-Malaba North Rift coach
                    ( 4, true,  0.52f, 3.6f), // Kisumu Lakeside highway coach
                };
                for (int bi = 0; bi < busRoutes.Length; bi++)
                {
                    var br = busRoutes[bi];
                    var cAsset = aiCoachAssets[bi % aiCoachAssets.Count];
                    var ai = CreateHighDetailKenyanTrafficVehicle(
                        root, $"AI_IntercityCoach_{cAsset.tag}_{bi}",
                        cAsset.prefab, cAsset.len, 0f, false, seed++, matTire, matRim, matGlass, matHeadlight, matTail);
                    ai.highwayIndex = br.hIdx;
                    ai.forwardDirection = br.fwd;
                    ai.startNormalizedProgress = br.startN;
                    ai.laneOffsetMeters = br.lane;
                    ai.cruiseSpeed = 16.2f + (bi % 3) * 1.1f;
                    totalSpawned++;
                }
            }

            return totalSpawned;
        }

        private static float EstimateRealVehicleLength(string modelName)
        {
            string l = modelName.ToLowerInvariant();
            if (l.Contains("bus") || l.Contains("coach") || l.Contains("scania") || l.Contains("yutong") || l.Contains("marcopolo")) return 11.8f;
            if (l.Contains("canter")) return 6.45f;
            if (l.Contains("truck") || l.Contains("lorry") || l.Contains("isuzu") || l.Contains("actros") || l.Contains("fh")) return 7.8f;
            if (l.Contains("matatu") || l.Contains("hiace") || l.Contains("van")) return 5.05f;
            if (l.Contains("hilux") || l.Contains("pickup")) return 5.06f;
            if (l.Contains("prado") || l.Contains("cruiser") || l.Contains("suv")) return 4.82f;
            if (l.Contains("probox") || l.Contains("wagon")) return 4.28f;
            return 4.48f;
        }

        /// <summary>
        /// Spawns a 100% user-owned, commercial-safe, smooth sculpted realistic Kenyan vehicle
        /// (0 = Saloon/Wagon, 1 = Highland 4x4 SUV, 2 = Double-Cab Pickup, 3 = 14-Seater Yellow-Stripe PSV Matatu)
        /// with metallic automotive PBR finish, chrome trim, Kenyan plates, glowing lights & smooth 24-seg lathed spinning wheels!
        /// </summary>
        private static KenyaSplineTraffic CreateOwnedSculptedTrafficVehicle(
            Transform parent, string name, int kind, int colorSeed,
            Material matTire, Material matRim, Material matGlass, Material matHeadlight, Material matTail)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ai = go.AddComponent<KenyaSplineTraffic>();
            var col = go.AddComponent<BoxCollider>();

            Color[] metallicPaints =
            {
                Palette.Hex("#ECEFF4"), // Pearl White
                Palette.Hex("#1A2D4E"), // Midnight Navy
                Palette.Hex("#AEB6C2"), // Champagne Silver
                Palette.Hex("#6B1822"), // Deep Wine Maroon
                Palette.Hex("#2F3640"), // Gunmetal Grey
                Palette.Hex("#1E4532"), // Highland Forest Green
                Palette.Hex("#5E432D"), // Metallic Bronze
                Palette.Hex("#1F5288"), // Rift Cobalt Blue
            };
            Color paint = (kind == 3) ? Palette.Hex("#F3F5F8") : metallicPaints[colorSeed % metallicPaints.Length];
            var matBody = GetMat($"OwnedCarMetal_{ColorUtility.ToHtmlStringRGB(paint)}", paint, 0.86f, 0.40f);
            var matChrome = GetMat("EnaChrome", Palette.EnaChrome, 0.96f, 0.94f);
            var matBlackTrim = GetMat("EnaStripeBlackGloss", Palette.EnaStripeBlack, 0.35f, 0.12f);
            var matPlate = GetMat("PlateYellow", Palette.PlateYellow, 0.45f);

            Transform[] wheels;
            if (kind == 0) // Kenyan Highway Saloon / Probox-style Wagon
            {
                CreateCustomMesh("SculptedSaloonShell", go.transform, Vector3.zero, Quaternion.identity, Vector3.one, KenyaOwnedTrafficMeshFactory.SaloonBodyMesh, matBody, false);
                CreateBox("CabinGlassSide", go.transform, new Vector3(0f, 1.22f, -0.58f), new Vector3(1.66f, 0.42f, 2.24f), matGlass, false);
                var ws = CreateBox("FrontWindshield", go.transform, new Vector3(0f, 1.20f, 0.78f), new Vector3(1.46f, 0.48f, 0.08f), matGlass, false);
                ws.transform.localRotation = Quaternion.Euler(-48f, 0f, 0f);
                CreateBox("FrontGrille", go.transform, new Vector3(0f, 0.62f, 2.21f), new Vector3(0.96f, 0.22f, 0.06f), matBlackTrim, false);
                CreateBox("ChromeBar", go.transform, new Vector3(0f, 0.66f, 2.24f), new Vector3(0.86f, 0.05f, 0.03f), matChrome, false);
                CreateBox("FrontBumper", go.transform, new Vector3(0f, 0.40f, 2.18f), new Vector3(1.64f, 0.20f, 0.18f), matBlackTrim, false);
                CreateBox("RearBumper", go.transform, new Vector3(0f, 0.42f, -2.18f), new Vector3(1.64f, 0.20f, 0.16f), matBlackTrim, false);
                CreateBox("HeadL", go.transform, new Vector3(-0.62f, 0.70f, 2.20f), new Vector3(0.32f, 0.15f, 0.07f), matHeadlight, false);
                CreateBox("HeadR", go.transform, new Vector3(0.62f, 0.70f, 2.20f), new Vector3(0.32f, 0.15f, 0.07f), matHeadlight, false);
                CreateBox("TailL", go.transform, new Vector3(-0.66f, 0.80f, -2.21f), new Vector3(0.28f, 0.20f, 0.06f), matTail, false);
                CreateBox("TailR", go.transform, new Vector3(0.66f, 0.80f, -2.21f), new Vector3(0.28f, 0.20f, 0.06f), matTail, false);
                CreateBox("PlateF", go.transform, new Vector3(0f, 0.44f, 2.27f), new Vector3(0.48f, 0.12f, 0.02f), matPlate, false);
                CreateBox("PlateR", go.transform, new Vector3(0f, 0.56f, -2.24f), new Vector3(0.48f, 0.12f, 0.02f), matPlate, false);

                wheels = CreateOwnedLathedWheelSet(go.transform, 0.86f, 1.38f, -1.36f, 0.35f, 1.0f, matTire, matRim);
                col.center = new Vector3(0f, 0.86f, 0f);
                col.size = new Vector3(1.82f, 1.48f, 4.48f);
                ai.vehicleHalfLength = 2.34f;
                ai.wheelRadius = 0.35f;
            }
            else if (kind == 1) // Sculpted Kenyan Highland 4x4 SUV (Prado-class)
            {
                CreateCustomMesh("SculptedSuvShell", go.transform, Vector3.zero, Quaternion.identity, Vector3.one, KenyaOwnedTrafficMeshFactory.SuvBodyMesh, matBody, false);
                CreateBox("SuvSideGlass", go.transform, new Vector3(0f, 1.48f, -0.78f), new Vector3(1.82f, 0.54f, 2.68f), matGlass, false);
                var ws = CreateBox("SuvWindshield", go.transform, new Vector3(0f, 1.50f, 0.82f), new Vector3(1.62f, 0.62f, 0.08f), matGlass, false);
                ws.transform.localRotation = Quaternion.Euler(-38f, 0f, 0f);
                CreateBox("RoofRailL", go.transform, new Vector3(-0.68f, 1.90f, -0.70f), new Vector3(0.06f, 0.07f, 2.35f), matBlackTrim, false);
                CreateBox("RoofRailR", go.transform, new Vector3(0.68f, 1.90f, -0.70f), new Vector3(0.06f, 0.07f, 2.35f), matBlackTrim, false);
                CreateCylinder("RearSpareCover", go.transform, new Vector3(0f, 1.02f, -2.44f), new Vector3(0.76f, 0.12f, 0.76f), matBlackTrim);
                go.transform.Find("RearSpareCover").localRotation = Quaternion.Euler(90f, 0f, 0f);
                CreateBox("SuvGrille", go.transform, new Vector3(0f, 0.88f, 2.36f), new Vector3(1.06f, 0.34f, 0.08f), matChrome, false);
                CreateBox("SuvBumper", go.transform, new Vector3(0f, 0.54f, 2.36f), new Vector3(1.82f, 0.24f, 0.20f), matBlackTrim, false);
                CreateBox("HeadL", go.transform, new Vector3(-0.68f, 0.94f, 2.35f), new Vector3(0.34f, 0.20f, 0.08f), matHeadlight, false);
                CreateBox("HeadR", go.transform, new Vector3(0.68f, 0.94f, 2.35f), new Vector3(0.34f, 0.20f, 0.08f), matHeadlight, false);
                CreateBox("TailL", go.transform, new Vector3(-0.74f, 1.04f, -2.38f), new Vector3(0.24f, 0.38f, 0.08f), matTail, false);
                CreateBox("TailR", go.transform, new Vector3(0.74f, 1.04f, -2.38f), new Vector3(0.24f, 0.38f, 0.08f), matTail, false);
                CreateBox("PlateF", go.transform, new Vector3(0f, 0.56f, 2.47f), new Vector3(0.50f, 0.13f, 0.02f), matPlate, false);

                wheels = CreateOwnedLathedWheelSet(go.transform, 0.94f, 1.48f, -1.46f, 0.42f, 1.18f, matTire, matRim);
                col.center = new Vector3(0f, 1.05f, 0f);
                col.size = new Vector3(1.94f, 1.88f, 4.82f);
                ai.vehicleHalfLength = 2.52f;
                ai.wheelRadius = 0.42f;
            }
            else if (kind == 2) // Sculpted Kenyan Double-Cab 4x4 Pickup
            {
                CreateCustomMesh("SculptedPickupShell", go.transform, Vector3.zero, Quaternion.identity, Vector3.one, KenyaOwnedTrafficMeshFactory.PickupCabMesh, matBody, false);
                CreateBox("CabSideGlass", go.transform, new Vector3(0f, 1.46f, -0.02f), new Vector3(1.78f, 0.48f, 1.38f), matGlass, false);
                var ws = CreateBox("PickupWindshield", go.transform, new Vector3(0f, 1.46f, 0.94f), new Vector3(1.58f, 0.56f, 0.08f), matGlass, false);
                ws.transform.localRotation = Quaternion.Euler(-40f, 0f, 0f);
                CreateBox("BedRollbarL", go.transform, new Vector3(-0.82f, 1.44f, -0.92f), new Vector3(0.08f, 0.52f, 0.08f), matBlackTrim, false);
                CreateBox("BedRollbarR", go.transform, new Vector3(0.82f, 1.44f, -0.92f), new Vector3(0.08f, 0.52f, 0.08f), matBlackTrim, false);
                CreateBox("BedRollbarTop", go.transform, new Vector3(0f, 1.68f, -0.92f), new Vector3(1.70f, 0.08f, 0.08f), matBlackTrim, false);
                CreateBox("BedLiner", go.transform, new Vector3(0f, 1.12f, -1.68f), new Vector3(1.62f, 0.14f, 1.66f), matBlackTrim, false);
                CreateBox("PickupGrille", go.transform, new Vector3(0f, 0.86f, 2.54f), new Vector3(1.04f, 0.30f, 0.08f), matChrome, false);
                CreateBox("HeadL", go.transform, new Vector3(-0.68f, 0.90f, 2.53f), new Vector3(0.32f, 0.18f, 0.08f), matHeadlight, false);
                CreateBox("HeadR", go.transform, new Vector3(0.68f, 0.90f, 2.53f), new Vector3(0.32f, 0.18f, 0.08f), matHeadlight, false);
                CreateBox("TailL", go.transform, new Vector3(-0.78f, 0.94f, -2.55f), new Vector3(0.18f, 0.36f, 0.08f), matTail, false);
                CreateBox("TailR", go.transform, new Vector3(0.78f, 0.94f, -2.55f), new Vector3(0.18f, 0.36f, 0.08f), matTail, false);
                CreateBox("PlateF", go.transform, new Vector3(0f, 0.56f, 2.60f), new Vector3(0.50f, 0.13f, 0.02f), matPlate, false);

                wheels = CreateOwnedLathedWheelSet(go.transform, 0.92f, 1.62f, -1.58f, 0.42f, 1.18f, matTire, matRim);
                col.center = new Vector3(0f, 1.02f, 0f);
                col.size = new Vector3(1.90f, 1.82f, 5.18f);
                ai.vehicleHalfLength = 2.68f;
                ai.wheelRadius = 0.42f;
            }
            else // Sculpted Kenyan 14-Seater PSV Matatu (Iconic Yellow Belt!)
            {
                var matYellowBelt = GetMat("MatatuStripeYellow", Palette.MatatuStripeYellow, 0.58f, 0.12f);
                var matTealLower = GetMat("MatatuAccentTeal", Palette.MatatuAccentTeal, 0.68f, 0.18f);
                CreateCustomMesh("SculptedMatatuShell", go.transform, Vector3.zero, Quaternion.identity, Vector3.one, KenyaOwnedTrafficMeshFactory.MatatuVanMesh, matBody, false);
                CreateBox("PsvYellowBelt", go.transform, new Vector3(0f, 1.08f, -0.08f), new Vector3(1.99f, 0.22f, 4.66f), matYellowBelt, false);
                CreateBox("MatatuLowerTrim", go.transform, new Vector3(0f, 0.66f, -0.08f), new Vector3(1.97f, 0.44f, 4.62f), matTealLower, false);
                CreateBox("MatatuSideGlass", go.transform, new Vector3(0f, 1.62f, -0.22f), new Vector3(1.94f, 0.58f, 4.02f), matGlass, false);
                var ws = CreateBox("MatatuWindshield", go.transform, new Vector3(0f, 1.66f, 2.22f), new Vector3(1.74f, 0.72f, 0.09f), matGlass, false);
                ws.transform.localRotation = Quaternion.Euler(-24f, 0f, 0f);
                CreateBox("MatatuBullbar", go.transform, new Vector3(0f, 0.62f, 2.55f), new Vector3(1.56f, 0.34f, 0.10f), matChrome, false);
                CreateBox("HeadL", go.transform, new Vector3(-0.68f, 0.86f, 2.50f), new Vector3(0.34f, 0.20f, 0.08f), matHeadlight, false);
                CreateBox("HeadR", go.transform, new Vector3(0.68f, 0.86f, 2.50f), new Vector3(0.34f, 0.20f, 0.08f), matHeadlight, false);
                CreateBox("TailL", go.transform, new Vector3(-0.74f, 0.96f, -2.55f), new Vector3(0.24f, 0.44f, 0.08f), matTail, false);
                CreateBox("TailR", go.transform, new Vector3(0.74f, 0.96f, -2.55f), new Vector3(0.24f, 0.44f, 0.08f), matTail, false);
                CreateBox("PlateF", go.transform, new Vector3(0f, 0.50f, 2.61f), new Vector3(0.52f, 0.14f, 0.02f), matPlate, false);

                wheels = CreateOwnedLathedWheelSet(go.transform, 0.94f, 1.54f, -1.52f, 0.38f, 1.06f, matTire, matRim);
                col.center = new Vector3(0f, 1.14f, 0f);
                col.size = new Vector3(1.98f, 2.18f, 5.14f);
                ai.vehicleHalfLength = 2.68f;
                ai.wheelRadius = 0.38f;
            }

            ai.wheelVisuals = wheels;
            return ai;
        }

        private static Transform[] CreateOwnedLathedWheelSet(
            Transform parent, float halfTrack, float frontZ, float rearZ, float radius, float meshScale, Material matTire, Material matRim)
        {
            var list = new Transform[4];
            float[] zs = { frontZ, rearZ };
            int idx = 0;
            for (int a = 0; a < 2; a++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var wPivot = new GameObject($"OwnedWheel_{a}_{(side < 0 ? "L" : "R")}").transform;
                    wPivot.SetParent(parent, false);
                    wPivot.localPosition = new Vector3(side * halfTrack, radius, zs[a]);
                    CreateCustomMesh("Tire", wPivot, Vector3.zero, Quaternion.identity, Vector3.one * meshScale, KenyaOwnedTrafficMeshFactory.CarTireMesh, matTire, false);
                    CreateCustomMesh("Rim", wPivot, Vector3.zero, Quaternion.identity, Vector3.one * meshScale, KenyaOwnedTrafficMeshFactory.CarRimMesh, matRim, false);
                    list[idx++] = wPivot;
                }
            }
            return list;
        }

        private static KenyaSplineTraffic CreateTwinSisterEnaCoachTraffic(Transform parent, string name, GameObject g7Prefab, string plateNumber)
        {
            var inst = KenyaEnaTerminalBuilder.BuildTwinEnaCoach(parent, name, g7Prefab, plateNumber, addCollider: true, out Transform[] wheelPivots);
            var ai = inst.AddComponent<KenyaSplineTraffic>();
            ai.vehicleHalfLength = 7.25f;
            ai.wheelRadius = 0.52f;
            ai.wheelVisuals = wheelPivots;
            ai.isEnaSisterCoach = true;
            ai.sisterPlateNumber = plateNumber;
            return ai;
        }

        private static KenyaSplineTraffic CreateHighDetailKenyanTrafficVehicle(
            Transform parent, string name, GameObject modelPrefab, float targetLen, float extraYaw, bool remapFbxUrp, int colorSeed,
            Material matTire, Material matRim, Material matGlass, Material matHeadlight, Material matTail)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ai = go.AddComponent<KenyaSplineTraffic>();

            // Wrap inside a clean alignment pivot so prefab root rotations (e.g. 270° X-up GLBs) are preserved intact!
            var modelPivot = new GameObject("ModelAlignPivot").transform;
            modelPivot.SetParent(go.transform, false);
            modelPivot.localPosition = Vector3.zero;
            modelPivot.localRotation = Quaternion.Euler(0f, extraYaw, 0f);
            modelPivot.localScale = Vector3.one;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab);
            inst.transform.SetParent(modelPivot, false);

            bool isMarcopoloG7 = modelPrefab.name.IndexOf("Marcopolo", System.StringComparison.OrdinalIgnoreCase) >= 0;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                string rn = r.name.ToLowerInvariant();
                if (rn.Contains("shadow") || rn == "plane" || (isMarcopoloG7 && (r.name == "Object_22" || r.name == "Object_83")))
                {
                    r.gameObject.SetActive(false);
                }
            }

            Bounds rawB = MeasureRenderers(modelPivot);
            float scale = targetLen / Mathf.Max(0.5f, rawB.size.z);
            modelPivot.localScale = Vector3.one * scale;
            Bounds scaledB = MeasureRenderers(modelPivot);
            Vector3 relCenter = scaledB.center - go.transform.position;
            float relMinY = scaledB.min.y - go.transform.position.y;

            // Detect converted ETS2 wheel locators (ETS2_LOC_wheel_*): ground bottom of tires at Y=0 and mount real spinning wheels!
            var ets2WheelLocs = new List<Transform>();
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("ETS2_LOC_wheel_")) ets2WheelLocs.Add(t);
            }
            float yShift = -relMinY;
            float ets2WheelRadius = 0.50f;
            if (ets2WheelLocs.Count >= 2)
            {
                float avgHubRelY = 0f;
                for (int w = 0; w < ets2WheelLocs.Count; w++) avgHubRelY += (ets2WheelLocs[w].position.y - go.transform.position.y);
                avgHubRelY /= ets2WheelLocs.Count;
                ets2WheelRadius = Mathf.Clamp(avgHubRelY, 0.38f, 0.56f);
                yShift = ets2WheelRadius - avgHubRelY;
            }
            modelPivot.localPosition = new Vector3(-relCenter.x, yShift, -relCenter.z);
            Bounds aligned = MeasureRenderers(modelPivot);

            Color[] suvPaints =
            {
                Palette.Hex("#ECEFF4"), // Pearl White
                Palette.Hex("#181C24"), // Obsidian Black
                Palette.Hex("#A8B2BE"), // Metallic Silver
                Palette.Hex("#1A3564"), // Highland Navy
                Palette.Hex("#6E161E"), // Wine Maroon
                Palette.Hex("#204A36"), // Rift Forest Green
                Palette.Hex("#4B3A2C"), // Metallic Bronze
            };
            Color chosenPaint = suvPaints[colorSeed % suvPaints.Length];
            var matPaint = GetMat($"RealSuvPaint_{ColorUtility.ToHtmlStringRGB(chosenPaint)}", chosenPaint, 0.88f, 0.42f);
            var matChrome = GetMat("EnaChrome", Palette.EnaChrome, 0.96f, 0.94f);
            var matBlackTrim = GetMat("EnaStripeBlackGloss", Palette.EnaStripeBlack, 0.42f, 0.15f);

            var wheelList = new List<Transform>();
            if (ets2WheelLocs.Count >= 2)
            {
                for (int w = 0; w < ets2WheelLocs.Count; w++)
                {
                    Vector3 locLocal = go.transform.InverseTransformPoint(ets2WheelLocs[w].position);
                    var pivot = new GameObject($"ETS2_TrafficWheel_{w}").transform;
                    pivot.SetParent(go.transform, false);
                    pivot.localPosition = new Vector3(locLocal.x, ets2WheelRadius, locLocal.z);
                    var tire = CreateCylinder("Tire", pivot, Vector3.zero, new Vector3(ets2WheelRadius * 2f, 0.18f, ets2WheelRadius * 2f), matTire);
                    tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    var rim = CreateCylinder("Rim", pivot, Vector3.zero, new Vector3(ets2WheelRadius * 1.18f, 0.195f, ets2WheelRadius * 1.18f), matRim);
                    rim.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    wheelList.Add(pivot);
                }
            }
            bool isBlenderOwnedDrop = modelPrefab.name.StartsWith("Kenya_", System.StringComparison.OrdinalIgnoreCase);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.gameObject.activeInHierarchy) continue;
                string rn = r.name.ToLowerInvariant();
                if ((rn.Contains("wheel") || rn.Contains("tyre") || rn.Contains("tire")) &&
                    Vector3.Distance(r.transform.position, r.bounds.center) < 0.14f)
                {
                    wheelList.Add(r.transform);
                }

                if (remapFbxUrp)
                {
                    var matAmber = GetMat("IndicatorAmber", Palette.UiAccentAmber, 0.7f, 0f, Palette.UiAccentAmber * 0.8f);
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i];
                        string mn = m != null ? m.name.ToLowerInvariant() : "";
                        if (mn.Contains("tyre") || mn.Contains("tire") || mn.Contains("rubber")) mats[i] = matTire;
                        else if (mn.Contains("yellow")) mats[i] = matAmber;
                        else if (mn.Contains("glass") || mn.Contains("window") || mn.Contains("wind") || mn.Contains("trasnsparent")) mats[i] = matGlass;
                        else if (mn.Contains("chrome") || mn.Contains("silver") || mn.Contains("rim") || mn.Contains("alloy") || mn.Contains("metalic") || mn.Contains("mirror")) mats[i] = matChrome;
                        else if (mn.Contains("tail") || mn.Contains("brake") || mn.Contains("red") || mn.Contains("reflector")) mats[i] = matTail;
                        else if (mn.Contains("head") || mn.Contains("light") || mn.Contains("lamp")) mats[i] = matHeadlight;
                        else if (mn.Contains("black") || mn.Contains("plastic") || mn.Contains("grille") || mn.Contains("interior") || mn.Contains("carbon")) mats[i] = matBlackTrim;
                        else mats[i] = matPaint;
                        changed = true;
                    }
                    if (changed) r.sharedMaterials = mats;
                }
                else if (isBlenderOwnedDrop && (colorSeed % 3 != 0))
                {
                    // Give cloned Blender sedans/wagons/SUVs/pickups authentic Kenyan fleet metallic paint diversity
                    // while preserving iconic Matatu PSV (PearlWhite/Yellow/Teal) and Canter (CanterBlue/CargoWhite) liveries!
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i];
                        if (m == null) continue;
                        string mn = m.name;
                        if (mn.StartsWith("Paint_Silver") || mn.StartsWith("Paint_MidnightNavy") ||
                            mn.StartsWith("Paint_WineMaroon") || mn.StartsWith("Paint_Gunmetal"))
                        {
                            mats[i] = matPaint;
                            changed = true;
                        }
                    }
                    if (changed) r.sharedMaterials = mats;
                }
            }

            var col = go.AddComponent<BoxCollider>();
            Vector3 sz = aligned.size;
            col.center = new Vector3(0f, sz.y * 0.5f, 0f);
            col.size = new Vector3(Mathf.Clamp(sz.x, 1.85f, 2.75f), Mathf.Clamp(sz.y, 1.5f, 4.1f), Mathf.Clamp(sz.z, 4.4f, 17.2f));

            ai.vehicleHalfLength = col.size.z * 0.52f;
            ai.wheelRadius = targetLen > 6.5f ? 0.48f : 0.42f;
            ai.wheelVisuals = wheelList.ToArray();
            return ai;
        }

        private static KenyaSplineTraffic CreateReal3DTrafficVehicle(Transform parent, string name, GameObject modelPrefab)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ai = go.AddComponent<KenyaSplineTraffic>();

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab);
            inst.transform.SetParent(go.transform, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;

            string lower = modelPrefab.name.ToLowerInvariant();
            bool isHeavy = lower.Contains("truck") || lower.Contains("delivery") || lower.Contains("ambulance") || lower.Contains("garbage");
            float scale = isHeavy ? 1.72f : 1.50f;
            inst.transform.localScale = Vector3.one * scale;

            // Bind Kenney 3D Car Kit colormap.png onto URP Lit so all 62 real 3D Kenyan vehicles display full colors, windows & black tires!
            var carAtlasTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ImportedVehiclesFolder}/Textures/colormap.png");
            Material matKenneyAtlas = carAtlasTex != null
                ? GetMat("KenneyReal3DCarAtlas", Color.white, 0.72f, 0.16f, null, carAtlasTex, null, Vector2.one, 1f)
                : null;

            // Measure actual scaled bounds to fit BoxCollider cleanly and align wheels to Y = 0
            Bounds b = new Bounds(Vector3.zero, new Vector3(2.0f, 1.6f, 4.2f));
            bool hasB = false;
            var wheelList = new List<Transform>();
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (matKenneyAtlas != null)
                {
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int mi = 0; mi < mats.Length; mi++)
                    {
                        if (mats[mi] != null && mats[mi].name.ToLowerInvariant().Contains("colormap"))
                        {
                            mats[mi] = matKenneyAtlas;
                            changed = true;
                        }
                    }
                    if (changed) r.sharedMaterials = mats;
                }
                if (!hasB) { b = r.bounds; hasB = true; }
                else b.Encapsulate(r.bounds);
            }
            if (hasB)
            {
                inst.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            }

            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.IndexOf("wheel", System.StringComparison.OrdinalIgnoreCase) >= 0 && t.GetComponent<Renderer>() != null)
                {
                    wheelList.Add(t);
                }
            }

            var col = go.AddComponent<BoxCollider>();
            Vector3 sz = hasB ? b.size : new Vector3(2.1f, 1.8f, 4.4f);
            col.center = new Vector3(0f, sz.y * 0.5f, 0f);
            col.size = new Vector3(Mathf.Clamp(sz.x, 1.7f, 2.55f), Mathf.Clamp(sz.y, 1.3f, 2.9f), Mathf.Clamp(sz.z, 3.6f, 6.4f));

            ai.vehicleHalfLength = col.size.z * 0.52f;
            ai.wheelRadius = isHeavy ? 0.48f : 0.42f;
            ai.wheelVisuals = wheelList.ToArray();
            return ai;
        }

        private static KenyaSplineTraffic CreateSplineTrafficVehicle(
            Transform parent, string name, int kind, int colorSeed,
            Material matTire, Material matRim, Material matGlass, Material matHeadlight, Material matTail)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ai = go.AddComponent<KenyaSplineTraffic>();
            var col = go.AddComponent<BoxCollider>();

            Transform[] wheels;
            if (kind == 0)
            {
                var matBody = GetMat("MatatuGlossWhite", Palette.MatatuWhite, 0.78f, 0.18f);
                var matStripe = GetMat("MatatuStripeYellow", Palette.MatatuStripeYellow, 0.55f, 0.1f);
                var matAccent = GetMat("MatatuAccentTeal", Palette.MatatuAccentTeal, 0.65f, 0.15f);

                CreateCustomMesh("SculptedMatatuShell", go.transform, Vector3.zero, Quaternion.identity, Vector3.one, KenyaSculptedMeshFactory.MatatuBodyMesh, matBody, false);
                CreateBox("PsvYellowStripe", go.transform, new Vector3(0f, 1.06f, -0.15f), new Vector3(1.99f, 0.22f, 4.45f), matStripe, false);
                CreateBox("LowerTrim", go.transform, new Vector3(0f, 0.68f, -0.15f), new Vector3(1.98f, 0.48f, 4.42f), matAccent, false);
                CreateBox("SideWindows", go.transform, new Vector3(0f, 1.66f, -0.22f), new Vector3(1.98f, 0.58f, 3.85f), matGlass, false);
                var ws = CreateBox("FrontWindshield", go.transform, new Vector3(0f, 1.64f, 2.25f), new Vector3(1.74f, 0.68f, 0.10f), matGlass, false);
                ws.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
                CreateBox("HeadL", go.transform, new Vector3(-0.66f, 0.80f, 2.52f), new Vector3(0.32f, 0.18f, 0.08f), matHeadlight, false);
                CreateBox("HeadR", go.transform, new Vector3(0.66f, 0.80f, 2.52f), new Vector3(0.32f, 0.18f, 0.08f), matHeadlight, false);
                CreateBox("TailL", go.transform, new Vector3(-0.72f, 0.90f, -2.54f), new Vector3(0.24f, 0.42f, 0.08f), matTail, false);
                CreateBox("TailR", go.transform, new Vector3(0.72f, 0.90f, -2.54f), new Vector3(0.24f, 0.42f, 0.08f), matTail, false);

                wheels = CreateTrafficWheelSet(go.transform, 0.96f, 1.52f, -1.48f, 0.36f, matTire, matRim);
                col.center = new Vector3(0f, 1.15f, 0f);
                col.size = new Vector3(1.98f, 2.0f, 5.1f);
                ai.vehicleHalfLength = 2.68f;
                ai.wheelRadius = 0.36f;
            }
            else if (kind == 1)
            {
                Color[] carColors = { Palette.CarSilver, Palette.CarMaroon, Palette.CarBlue, Palette.CarGreen };
                Color c = carColors[colorSeed % carColors.Length];
                var matCar = GetMat($"CarMetal_{ColorUtility.ToHtmlStringRGB(c)}", c, 0.82f, 0.38f);

                CreateCustomMesh("SculptedSedanShell", go.transform, Vector3.zero, Quaternion.identity, Vector3.one, KenyaSculptedMeshFactory.SedanBodyMesh, matCar, false);
                CreateBox("CabinGlass", go.transform, new Vector3(0f, 1.24f, -0.35f), new Vector3(1.76f, 0.44f, 1.95f), matGlass, false);
                CreateBox("HeadL", go.transform, new Vector3(-0.62f, 0.66f, 2.22f), new Vector3(0.32f, 0.16f, 0.08f), matHeadlight, false);
                CreateBox("HeadR", go.transform, new Vector3(0.62f, 0.66f, 2.22f), new Vector3(0.32f, 0.16f, 0.08f), matHeadlight, false);
                CreateBox("TailL", go.transform, new Vector3(-0.62f, 0.74f, -2.22f), new Vector3(0.30f, 0.18f, 0.08f), matTail, false);
                CreateBox("TailR", go.transform, new Vector3(0.62f, 0.74f, -2.22f), new Vector3(0.30f, 0.18f, 0.08f), matTail, false);

                wheels = CreateTrafficWheelSet(go.transform, 0.90f, 1.32f, -1.32f, 0.34f, matTire, matRim);
                col.center = new Vector3(0f, 0.88f, 0f);
                col.size = new Vector3(1.86f, 1.48f, 4.45f);
                ai.vehicleHalfLength = 2.32f;
                ai.wheelRadius = 0.34f;
            }
            else
            {
                var matCab = GetMat("TruckCabGloss", Palette.TruckCabWhite, 0.75f, 0.2f);
                var matBox = GetMat("TruckCargoMabati", Palette.TruckCargoBlue, 0.42f, 0.32f, null, texMabatiAlb, texMabatiNrm, new Vector2(4f, 2f), 1.15f);

                CreateBox("Cab", go.transform, new Vector3(0f, 1.45f, 2.15f), new Vector3(2.12f, 1.85f, 1.95f), matCab, false);
                CreateBox("CabGlass", go.transform, new Vector3(0f, 1.78f, 3.12f), new Vector3(1.92f, 0.78f, 0.10f), matGlass, false);
                CreateBox("CargoBox", go.transform, new Vector3(0f, 1.88f, -0.95f), new Vector3(2.24f, 2.35f, 4.15f), matBox, false);
                CreateBox("HeadL", go.transform, new Vector3(-0.78f, 0.85f, 3.14f), new Vector3(0.32f, 0.20f, 0.08f), matHeadlight, false);
                CreateBox("HeadR", go.transform, new Vector3(0.78f, 0.85f, 3.14f), new Vector3(0.32f, 0.20f, 0.08f), matHeadlight, false);
                CreateBox("TailL", go.transform, new Vector3(-0.85f, 0.95f, -3.04f), new Vector3(0.32f, 0.20f, 0.08f), matTail, false);
                CreateBox("TailR", go.transform, new Vector3(0.85f, 0.95f, -3.04f), new Vector3(0.32f, 0.20f, 0.08f), matTail, false);

                wheels = CreateTrafficWheelSet(go.transform, 1.05f, 2.15f, -1.55f, 0.44f, matTire, matRim);
                col.center = new Vector3(0f, 1.55f, 0.05f);
                col.size = new Vector3(2.26f, 2.85f, 6.25f);
                ai.vehicleHalfLength = 3.25f;
                ai.wheelRadius = 0.44f;
            }

            ai.wheelVisuals = wheels;
            return ai;
        }

        private static void BuildNairobiPedestrians(Transform parent, StreetTrafficLight nairobiLight)
        {
            var root = new GameObject("Nairobi_Walking_Pedestrians").transform;
            root.SetParent(parent, false);
            int seed = 300;
            var a2Def = KenyaNetworkData.Highways[0];
            var a2Pts = KenyaNetworkData.SampleHighway(a2Def, 2.0f);
            // Lively spline-following sidewalk-only Nairobi boulevard walkers (ZERO street-level jaywalkers!)
            float[] startZs = { -95f, -60f, -24f, 4f, 232f, 272f, 368f };
            for (int i = 0; i < startZs.Length; i++)
            {
                float zA = startZs[i];
                float zB = zA + 22f;
                SampleA2AtZ(a2Pts, a2Def, zA, out Vector3 pA, out Vector3 fA, out Vector3 rA, out float hwA);
                SampleA2AtZ(a2Pts, a2Def, zB, out Vector3 pB, out _, out Vector3 rB, out float hwB);
                for (int side = -1; side <= 1; side += 2)
                {
                    if (side == -1 && Mathf.Abs((zA + zB) * 0.5f - 120f) < 70f) continue;
                    if (side == 1 && Mathf.Abs((zA + zB) * 0.5f - 92f) < 36f) continue;
                    float lat = 3.2f + (i % 2) * 1.15f;
                    Vector3 wA = pA + rA * (side * (hwA + lat));
                    Vector3 wB = pB + rB * (side * (hwB + lat));
                    if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(wA.x, wA.z)) < 1.8f ||
                        KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(wB.x, wB.z)) < 1.8f) continue;
                    wA.y = KenyaNetworkData.GetElevationAt(wA.x, wA.z) + 0.18f;
                    wB.y = KenyaNetworkData.GetElevationAt(wB.x, wB.z) + 0.18f;
                    float yaw = Mathf.Atan2(fA.x, fA.z) * Mathf.Rad2Deg;
                    var ped = CreateArticulatedPedestrianLocal(root, $"NairobiWalker_{i}_{side}", wA, yaw, seed++);
                    ped.mode = KenyaPedestrianAI.BehaviorMode.SidewalkPatrol;
                    ped.pointA = wA;
                    ped.pointB = wB;
                    ped.walkSpeed = 1.30f + (seed % 4) * 0.16f;
                }
            }
        }

        private static void BuildLivingKenyanTownCrowds(Transform parent)
        {
            var root = new GameObject("Kenya_Living_Town_Crowds").transform;
            root.SetParent(parent, false);

            var makangaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/KenyaStreetSim/Resources/RealHumans/Kenya_Conductor_Makanga.glb");
            var matHair = GetMat("KenyaHumanHair", Palette.Hex("#181512"), 0.14f);

            // 16 major Kenyan towns & markets (Kisii/Daraja Mbili, Narok, Bomet, Kericho, Nakuru, Eldoret, Kisumu/Kibuye,
            // Ahero, Sondu, Keroka, Naivasha, Mai Mahiu, Mombasa, Voi, Mtito Andei, Migori)
            (int hubIdx, int walkers, int makangas)[] towns =
            {
                ( 9, 10, 2), // Kisii Town / Daraja Mbili
                ( 3,  8, 1), // Narok Town
                ( 4,  6, 1), // Bomet Town
                (34,  8, 1), // Kericho Town
                (32, 10, 2), // Nakuru City
                (35, 10, 2), // Eldoret City
                (23, 10, 2), // Kisumu City / Kibuye
                (22,  6, 1), // Ahero Junction
                (20,  6, 1), // Sondu Town
                ( 8,  6, 1), // Keroka Town
                (31,  8, 1), // Naivasha Town
                ( 2,  8, 1), // Mai Mahiu
                (38, 10, 2), // Mombasa City
                (37,  6, 1), // Voi / Tsavo
                (36,  6, 1), // Mtito Andei
                (13,  6, 1), // Migori / Sirare
                (46,  8, 2), // Busia Town (Border Flagship)
            };

            int seed = 1400;
            var riverZones = new List<(Vector2 xz, float rad)>(KenyaNetworkData.RiverCrossings.Length);
            for (int r = 0; r < KenyaNetworkData.RiverCrossings.Length; r++)
            {
                if (KenyaNetworkData.GetRiverCrossingPose(r, out Vector3 rcPos, out _, out _, out _))
                    riverZones.Add((new Vector2(rcPos.x, rcPos.z), KenyaNetworkData.RiverCrossings[r].bridgeHalfLength + 10f));
            }
            bool IsNearBridge(Vector2 xz)
            {
                for (int r = 0; r < riverZones.Count; r++)
                    if ((xz - riverZones[r].xz).sqrMagnitude < riverZones[r].rad * riverZones[r].rad) return true;
                return false;
            }

            for (int t = 0; t < towns.Length; t++)
            {
                int hIdx = towns[t].hubIdx;
                if (hIdx < 0 || hIdx >= KenyaNetworkData.Hubs.Length) continue;
                var hub = KenyaNetworkData.Hubs[hIdx];

                // Spawn sidewalk/market walking commuters strictly clear of tarmac & roundabouts
                int placed = 0;
                for (int attempt = 0; attempt < towns[t].walkers * 3 && placed < towns[t].walkers; attempt++)
                {
                    float side = (attempt % 2 == 0) ? -1f : 1f;
                    int slot = attempt / 2;
                    float arcOff = ((slot % 2 == 0) ? -1f : 1f) * (36f + (slot / 2) * 16f);
                    if (!KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, arcOff, out Vector3 ptA, out Vector3 fwdA)) continue;
                    Vector2 aRoadXZ = new(ptA.x, ptA.z);
                    if (!KenyaNetworkData.IsClearOfAllRoundabouts(aRoadXZ, 30f) || IsNearBridge(aRoadXZ)) continue;

                    float hw = KenyaNetworkData.IsInsideMajorCityCorridor(aRoadXZ) ? 11.4f : 8.8f;
                    Vector3 rightA = Vector3.Cross(Vector3.up, fwdA).normalized;
                    float lat = hw + 3.4f + (slot % 2) * 0.9f;
                    Vector3 pA = ptA + rightA * (side * lat);
                    Vector2 pAXZ = new(pA.x, pA.z);
                    if (KenyaNetworkData.DistanceToAnyTarmacEdge(pAXZ) < 2.2f || IsNearPlacedStation(pAXZ, 28f)) continue;

                    float patrolLen = 14f + (seed % 3) * 4f;
                    float dirSign = (attempt % 4 < 2) ? 1f : -1f;
                    if (!KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, arcOff + dirSign * patrolLen, out Vector3 ptB, out Vector3 fwdB)) continue;
                    Vector3 rightB = Vector3.Cross(Vector3.up, fwdB).normalized;
                    Vector3 pB = ptB + rightB * (side * lat);
                    Vector2 pBXZ = new(pB.x, pB.z);
                    Vector2 midXZ = (pAXZ + pBXZ) * 0.5f;
                    if (!KenyaNetworkData.IsClearOfAllRoundabouts(pBXZ, 30f) ||
                        IsNearBridge(pBXZ) || IsNearBridge(midXZ) ||
                        KenyaNetworkData.DistanceToAnyTarmacEdge(pBXZ) < 2.1f ||
                        KenyaNetworkData.DistanceToAnyTarmacEdge(midXZ) < 2.1f) continue;

                    pA.y = KenyaNetworkData.GetElevationAt(pA.x, pA.z) + 0.08f;
                    pB.y = KenyaNetworkData.GetElevationAt(pB.x, pB.z) + 0.08f;
                    float yaw = Mathf.Atan2(pB.x - pA.x, pB.z - pA.z) * Mathf.Rad2Deg;
                    var ped = CreateArticulatedPedestrianLocal(root, $"TownWalker_{hub.name}_{placed}", pA, yaw, seed++);
                    ped.mode = KenyaPedestrianAI.BehaviorMode.SidewalkPatrol;
                    ped.pointA = pA;
                    ped.pointB = pB;
                    ped.walkSpeed = 1.18f + (seed % 5) * 0.14f;
                    placed++;
                }

                // Spawn standing posed makangas / stage conductors facing the highway edge (keep conductor vest!)
                if (makangaPrefab != null)
                {
                    int mPlaced = 0;
                    for (int m = 0; m < towns[t].makangas * 3 && mPlaced < towns[t].makangas; m++)
                    {
                        float side = (m % 2 == 0) ? -1f : 1f;
                        float arcOff = ((mPlaced % 2 == 0) ? 1f : -1f) * (44f + m * 14f);
                        if (!KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, arcOff, out Vector3 pt, out Vector3 fwd)) continue;
                        Vector2 rXZ = new(pt.x, pt.z);
                        if (!KenyaNetworkData.IsClearOfAllRoundabouts(rXZ, 30f) || IsNearBridge(rXZ)) continue;
                        float hw = KenyaNetworkData.IsInsideMajorCityCorridor(rXZ) ? 11.4f : 8.8f;
                        Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                        Vector3 pos = pt + right * (side * (hw + 3.1f));
                        if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(pos.x, pos.z)) < 1.9f) continue;
                        pos.y = KenyaNetworkData.GetElevationAt(pos.x, pos.z) + 0.06f;

                        var inst = (GameObject)PrefabUtility.InstantiatePrefab(makangaPrefab);
                        inst.name = $"TownMakanga_{hub.name}_{mPlaced}";
                        inst.transform.SetParent(root, true);
                        Quaternion faceRoad = Quaternion.LookRotation(-right * side, Vector3.up) * Quaternion.Euler(0f, (mPlaced % 2 == 0 ? 12f : -12f), 0f);
                        inst.transform.SetPositionAndRotation(pos, faceRoad);
                        inst.transform.localScale = Vector3.one * 0.96f;
                        foreach (var col in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);

                        Color skin = Palette.SkinTones[Mathf.Abs(seed) % Palette.SkinTones.Length];
                        var matSkin = GetMat($"KenyaHumanSkin_{ColorUtility.ToHtmlStringRGB(skin)}", skin, 0.16f);
                        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                        {
                            r.shadowCastingMode = ShadowCastingMode.Off;
                            r.receiveShadows = false;
                            if (r is SkinnedMeshRenderer smr) { smr.quality = SkinQuality.Bone2; smr.updateWhenOffscreen = false; }
                            var mats = r.sharedMaterials;
                            bool changed = false;
                            for (int k = 0; k < mats.Length; k++)
                            {
                                if (mats[k] == null) continue;
                                string mn = mats[k].name.ToLowerInvariant();
                                if (mn.Contains("skin")) { mats[k] = matSkin; changed = true; }
                                else if (mn.Contains("hair") || mn.Contains("eyebrow")) { mats[k] = matHair; changed = true; }
                            }
                            if (changed) r.sharedMaterials = mats;
                        }
                        seed++;
                        mPlaced++;
                    }
                }
            }
        }

        private static void BuildKenyaPetrolStation(Transform parent, Vector3 pos, float yawDeg, string townLabel, int brandKind, List<Light> pointLights, List<Renderer> glowRenderers, Vector3? roadRef = null)
        {
            bool safe = KenyaCommercialManagerWindow.UseCommercialSafeBrands;
            string brandName;
            Color primaryCol, stripeCol;
            if (brandKind == 0)
            {
                brandName = safe ? "TOTALX ENERGY" : "TOTALENERGIES";
                primaryCol = Palette.Hex("#E3242B");
                stripeCol = Palette.Hex("#F59E0B");
            }
            else if (brandKind == 1)
            {
                brandName = safe ? "RUBIX ENERGY" : "RUBIS ENERGY";
                primaryCol = Palette.Hex("#0F8A4B");
                stripeCol = Palette.Hex("#D4262C");
            }
            else
            {
                brandName = safe ? "SAVANNA FUEL" : "SHELL KENYA";
                primaryCol = Palette.Hex("#F5B800");
                stripeCol = Palette.Hex("#DC2626");
            }

            string fullLabel = $"{brandName} {townLabel}";
            var rootGo = new GameObject($"PetrolStation_{townLabel}");
            var root = rootGo.transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = ComputeRoadSlopeRot(roadRef ?? pos, yawDeg, 10f);

            // Live Interactive Refuel Forecourt Zone!
            var fuelZone = rootGo.AddComponent<KenyaFuelStationZone>();
            fuelZone.stationName = fullLabel;
            fuelZone.refuelRadius = 13.5f;

            var matConcrete = GetMat("StationConcrete", Palette.Sidewalk, 0.25f, 0f, null, texCabroAlb, texCabroNrm, new Vector2(6f, 8f), 1.0f);
            var matPrimary = GetMat($"FuelBrandPri_{brandKind}", primaryCol, 0.55f, 0.15f);
            var matStripe = GetMat($"FuelBrandStr_{brandKind}", stripeCol, 0.55f, 0.15f);
            var matWhite = GetMat("RubisWhite", Palette.EnaBodyWhite, 0.55f);
            var matDark = GetMat("StationDark", Palette.SignalHousing, 0.4f, 0.4f);
            var matGlow = GetMat("CanopyLightGlow", Palette.LampGlow, 0.7f, 0f, Palette.LampGlow * 2.8f);
            var matGlass = GetMat("StationGlass", Color.white, 0.9f, 0.2f, null, texGlassAlb, texGlassNrm, new Vector2(4f, 1f), 0.9f);

            // One efficient warm night canopy point light per station
            var plGo = new GameObject("CanopyPointLight");
            plGo.transform.SetParent(root, false);
            plGo.transform.localPosition = new Vector3(-1.5f, 4.85f, 0f);
            var pl = plGo.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = Palette.HeadlightWarm;
            pl.range = 26f;
            pl.intensity = 0f;
            pl.enabled = false;
            pointLights.Add(pl);

            var petrolKitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{WorldKitFolder}/Kenya_PetrolStation_Modern.glb");
            if (petrolKitPrefab != null)
            {
                var psInst = (GameObject)PrefabUtility.InstantiatePrefab(petrolKitPrefab);
                psInst.name = "BlenderModernPetrolStation";
                psInst.transform.SetParent(root, false);
                psInst.transform.localPosition = Vector3.zero;
                psInst.transform.localRotation = Quaternion.identity;
                // Ensure rear Express Mart building always sits away from road (+X local) and Canopy faces road (-X)!
                var mart = psInst.transform.Find("MartBody");
                if (mart != null && mart.localPosition.x < 0f)
                {
                    psInst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                }
                // Tint canopy crown & totem accents cleanly to this brand's color (TotalEnergies Red / Rubis Green / Shell Gold)!
                foreach (var r in psInst.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.gameObject.name.Contains("CanopyFascia") || r.gameObject.name.Contains("MartCrown") || r.gameObject.name.Contains("TotemCrown") || r.gameObject.name.Contains("PumpHead"))
                        r.sharedMaterial = matPrimary;
                    else if (r.gameObject.name.Contains("CanopyAccent"))
                        r.sharedMaterial = matStripe;
                    else if (r.gameObject.name.Contains("SoffitLED"))
                        glowRenderers.Add(r);
                }
                // Solid colliders for rear shop & drivable concrete forecourt floor (drive-through stays 100% open & wheels NEVER sink!)
                var shopCol = new GameObject("MartCollider");
                shopCol.transform.SetParent(root, false);
                shopCol.transform.localPosition = new Vector3(7.0f, 2.2f, 0f);
                shopCol.AddComponent<BoxCollider>().size = new Vector3(6.4f, 4.4f, 18.8f);

                // Deep concrete foundation plinth anchoring the forecourt cleanly into sloped Kenyan hills (zero floating!)
                CreateBox("FoundationPlinth", root, new Vector3(0.5f, -2.35f, 0f), new Vector3(20.5f, 4.7f, 32f), matConcrete, false);

                var forecourtCol = new GameObject("PetrolForecourtDriveFloor");
                forecourtCol.transform.SetParent(root, false);
                forecourtCol.transform.localPosition = new Vector3(0f, -0.06f, 0f);
                forecourtCol.AddComponent<BoxCollider>().size = new Vector3(16.5f, 0.36f, 30.0f);

                CreateWorldSignText("CanopyBrandSign", root, $"{fullLabel}  •  24H DIESEL", new Vector3(-7.56f, 5.82f, 0f), new Vector2(18.0f, 0.85f), 4.0f, Palette.EnaBodyWhite, Quaternion.Euler(0f, 90f, 0f), noWrap: true);
                var totem = psInst.transform.Find("TotemBase");
                Vector3 totemPos = totem != null ? root.InverseTransformPoint(totem.position) : new Vector3(-9.3f, 3.85f, -12.2f);
                CreateWorldSignText("TotemPriceText", root, $"{brandName}\nSUPER 180.50\nDIESEL 168.20", new Vector3(totemPos.x, 5.1f, totemPos.z - 0.32f), new Vector2(1.65f, 3.6f), 2.0f, Palette.UiAccentAmber, Quaternion.identity, noWrap: false);

                // Real 3D Kenyan fuel pump attendant welcoming drivers under the forecourt canopy!
                var attendant = CreateArticulatedPedestrianLocal(root, $"FuelAttendant_{townLabel}", new Vector3(-2.55f, 0.14f, 1.85f), -90f, Mathf.Abs(townLabel.GetHashCode()) + brandKind);
                attendant.mode = KenyaPedestrianAI.BehaviorMode.BusStageWaiter;
                attendant.stageIndex = -99;

                // Proper Paved Petrol Station ENTRY (IN) & EXIT (OUT) Slip-Lanes connecting cleanly to the highway!
                var matSlipTarmac = GetMat("KenyaHighwayTarmac", Palette.Hex("#969BA3"), 0.16f, 0f, null, texTarmacAlb, texTarmacNrm, new Vector2(1.4f, 1.4f), 1.55f);
                var matSlipWhite = GetMat("RoadLineWhite", Palette.RoadLineWhite, 0.15f);
                var matSlipGreen = GetMat("KenhaGreen", Palette.Hex("#0E6B3A"), 0.42f);
                KenyaCityAndInfraBuilder.BuildPetrolStationSlipLanes(root, matSlipTarmac, matSlipWhite, matSlipGreen, matDark);
                return;
            }

            CreateBox("ForecourtPad", root, new Vector3(-2f, 0.02f, 0f), new Vector3(20f, 0.22f, 30f), matConcrete, true);
            CreateBox("CanopyTopWhite", root, new Vector3(-1.5f, 5.45f, 0f), new Vector3(11.5f, 0.45f, 19f), matWhite, false);
            CreateBox("CanopyFasciaMain", root, new Vector3(-1.5f, 5.80f, 0f), new Vector3(11.7f, 0.52f, 19.2f), matPrimary, false);
            CreateBox("CanopyStripeAccent", root, new Vector3(-1.5f, 5.38f, 0f), new Vector3(11.75f, 0.20f, 19.25f), matStripe, false);
            CreateWorldSignText("CanopyBrandSign", root, $"{fullLabel}  •  24H DIESEL", new Vector3(-7.42f, 5.82f, 0f), new Vector2(18.0f, 0.85f), 4.0f, Palette.EnaBodyWhite, Quaternion.Euler(0f, 90f, 0f), noWrap: true);

            float[] colZ = { -6.0f, 6.0f };
            float[] colX = { -4.5f, 1.5f };
            foreach (float cx in colX)
                foreach (float cz in colZ)
                    CreateBox($"Pillar_{cx}_{cz}", root, new Vector3(cx, 2.7f, cz), new Vector3(0.55f, 5.4f, 0.55f), matWhite, true);

            for (int i = -1; i <= 1; i += 2)
            {
                float iz = i * 4.2f;
                CreateBox($"PumpIsland_{i}", root, new Vector3(-1.5f, 0.18f, iz), new Vector3(1.6f, 0.24f, 4.0f), matDark, true);
                CreateBox($"PumpA_{i}", root, new Vector3(-1.5f, 1.15f, iz - 1.0f), new Vector3(0.85f, 1.75f, 0.65f), matPrimary, true);
                CreateBox($"PumpB_{i}", root, new Vector3(-1.5f, 1.15f, iz + 1.0f), new Vector3(0.85f, 1.75f, 0.65f), matStripe, true);

                var led = CreateBox($"CanopyLed_{i}", root, new Vector3(-1.5f, 5.20f, iz), new Vector3(2.2f, 0.08f, 1.4f), matGlow, false);
                glowRenderers.Add(led.GetComponent<Renderer>());
            }

            CreateBox("ShopBuilding", root, new Vector3(7.2f, 2.2f, 0f), new Vector3(6.5f, 4.4f, 19f), matWhite, true);
            CreateBox("ShopBandMain", root, new Vector3(7.2f, 4.15f, 0f), new Vector3(6.6f, 0.65f, 19.1f), matPrimary, false);
            CreateBox("ShopGlassFront", root, new Vector3(3.92f, 1.75f, 0f), new Vector3(0.14f, 2.7f, 14.5f), matGlass, false);
            CreateBox("PriceTotemPole", root, new Vector3(-9.5f, 3.8f, -12.5f), new Vector3(1.55f, 7.6f, 0.45f), matDark, true);
            CreateBox("PriceTotemTop", root, new Vector3(-9.5f, 6.85f, -12.5f), new Vector3(1.75f, 1.5f, 0.52f), matPrimary, false);
            CreateWorldSignText("TotemPriceText", root, $"{brandName}\nSUPER 180.50\nDIESEL 168.20", new Vector3(-9.5f, 5.1f, -12.78f), new Vector2(1.65f, 3.6f), 2.0f, Palette.UiAccentAmber, Quaternion.identity, noWrap: false);
        }

        private static void BuildKplcPowerStretch(Transform parent, Vector3 start, Vector3 end, int poleCount)
        {
            var matWoodPole = GetMat("KplcWoodPole", Palette.Hex("#5B4330"), 0.18f, 0f, null, texBarkAlb, texBarkNrm, new Vector2(1f, 4f), 1.1f);
            var matCrossarm = GetMat("KplcSteel", Palette.LampPostMetal, 0.5f, 0.65f);
            var matWire = GetMat("PowerCableBlack", Palette.SignalHousing, 0.2f);

            var positions = new Vector3[poleCount];
            for (int i = 0; i < poleCount; i++)
            {
                Vector3 p = Vector3.Lerp(start, end, (float)i / Mathf.Max(1, poleCount - 1));
                p.y = KenyaNetworkData.GetElevationAt(p.x, p.z) + 0.16f;
                positions[i] = p;
                var pole = new GameObject($"KPLC_Pole_{i}").transform;
                pole.SetParent(parent, false);
                pole.position = p;
                CreateCylinder("PoleShaft", pole, new Vector3(0f, 4.9f, 0f), new Vector3(0.24f, 4.9f, 0.24f), matWoodPole);
                CreateBox("CrossarmTop", pole, new Vector3(0f, 9.2f, 0f), new Vector3(2.2f, 0.14f, 0.14f), matCrossarm, false);
            }

            for (int i = 0; i < poleCount - 1; i++)
            {
                float[] oxs = { -0.85f, 0f, 0.85f };
                foreach (float ox in oxs)
                {
                    var go = new GameObject($"KPLC_Wire_{i}_{ox:0.0}");
                    go.transform.SetParent(parent, false);
                    var lr = go.AddComponent<LineRenderer>();
                    lr.sharedMaterial = matWire;
                    lr.startWidth = 0.045f;
                    lr.endWidth = 0.045f;
                    lr.useWorldSpace = true;
                    lr.shadowCastingMode = ShadowCastingMode.Off;
                    lr.receiveShadows = false;
                    const int pts = 9;
                    lr.positionCount = pts;
                    Vector3 a = positions[i] + new Vector3(ox, 9.2f, 0f);
                    Vector3 b = positions[i + 1] + new Vector3(ox, 9.2f, 0f);
                    for (int k = 0; k < pts; k++)
                    {
                        float t = (float)k / (pts - 1);
                        Vector3 wp = Vector3.Lerp(a, b, t);
                        wp.y -= Mathf.Sin(t * Mathf.PI) * 0.72f;
                        lr.SetPosition(k, wp);
                    }
                }
            }
        }

        private static void BuildBillboard(Transform parent, Vector3 pos, float yawDeg, string text, Material boardMat, Material poleMat, Material borderMat)
        {
            // Push billboard safely off tarmac if needed so ZERO signs ever touch any highway!
            if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(pos.x, pos.z)) < 4.0f &&
                KenyaNetworkData.FindNearestRoadPoint(pos, out Vector3 rPt, out _, out _))
            {
                Vector3 away = pos - rPt; away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = Vector3.right;
                away.Normalize();
                for (int s = 1; s <= 6; s++)
                {
                    Vector3 cand = pos + away * (s * 3.5f);
                    if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(cand.x, cand.z)) >= 4.0f)
                    {
                        pos = cand;
                        break;
                    }
                }
            }
            if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(pos.x, pos.z)) < 3.5f) return;
            pos.y = KenyaNetworkData.GetElevationAt(pos.x, pos.z) + 0.12f;

            var bb = new GameObject("KenyaBillboard").transform;
            bb.SetParent(parent, false);
            bb.position = pos;
            bb.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            CreateCylinder("Pole", bb, new Vector3(0f, 3.6f, 0f), new Vector3(0.42f, 3.6f, 0.42f), poleMat);
            CreateBox("Frame", bb, new Vector3(0f, 7.3f, 0f), new Vector3(7.6f, 3.1f, 0.28f), borderMat, false);
            CreateBox("Face", bb, new Vector3(0f, 7.3f, -0.10f), new Vector3(7.3f, 2.82f, 0.22f), boardMat, false);
            CreateWorldSignText("Text", bb, text, new Vector3(0f, 7.3f, -0.24f), new Vector2(7.0f, 2.5f), 3.6f, Palette.EnaBodyWhite, Quaternion.identity, noWrap: false);
        }

        private static void BuildTrafficGantry(
            Transform parent, Vector3 worldPos, float yawDeg,
            Material matPole, Material matHousing, Material matLens,
            List<Renderer> redList, List<Renderer> yelList, List<Renderer> grnList)
        {
            var g = new GameObject("TrafficGantry").transform;
            g.SetParent(parent, true);
            g.position = worldPos;
            g.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            CreateBox("Pole", g, new Vector3(0f, 3.1f, 0f), new Vector3(0.24f, 6.2f, 0.24f), matPole, true);
            CreateBox("Arm", g, new Vector3(-2.4f, 5.9f, 0f), new Vector3(5.0f, 0.20f, 0.20f), matPole, false);
            BuildSignalHead(g, new Vector3(-4.2f, 5.35f, -0.18f), matHousing, matLens, redList, yelList, grnList);
            BuildSignalHead(g, new Vector3(-0.3f, 3.4f, -0.18f), matHousing, matLens, redList, yelList, grnList);
        }

        private static void BuildSignalHead(
            Transform parent, Vector3 localPos, Material matHousing, Material matLens,
            List<Renderer> redList, List<Renderer> yelList, List<Renderer> grnList)
        {
            var head = new GameObject("SignalHead").transform;
            head.SetParent(parent, false);
            head.localPosition = localPos;
            CreateBox("Box", head, Vector3.zero, new Vector3(0.46f, 1.24f, 0.34f), matHousing, false);
            redList.Add(CreateSphere("LensRed", head, new Vector3(0f, 0.36f, -0.16f), Vector3.one * 0.28f, matLens));
            yelList.Add(CreateSphere("LensYel", head, new Vector3(0f, 0.0f, -0.16f), Vector3.one * 0.28f, matLens));
            grnList.Add(CreateSphere("LensGrn", head, new Vector3(0f, -0.36f, -0.16f), Vector3.one * 0.28f, matLens));
        }

        private static void BuildKenyanShopBuilding(
            Transform parent, Vector3 localPos, float yawDeg,
            float widthFront, float depth, int stories,
            Material facadeMat, Material awningMat,
            Material matTrim, Material matGlass, Material matShopGlass, Material matFrame,
            Material matRoofMabati, Material matSign, Material matTank, Material matRail,
            string shopName, bool hasWaterTank)
        {
            var b = new GameObject($"Shop_{shopName}").transform;
            b.SetParent(parent, false);
            b.localPosition = localPos;
            b.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Prefer real sculpted Blender 5.3 Kenyan Duka (1-2 story) & County Plaza (3+ story) architectures!
            string kitFile = (stories >= 3) ? "Kenya_Plaza_3Story.glb" : "Kenya_Shop_Duka_2Story.glb";
            var bldgPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{WorldKitFolder}/{kitFile}");
            if (bldgPrefab != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(bldgPrefab);
                inst.name = stories >= 3 ? "BlenderKenyaPlaza" : "BlenderKenyaDuka";
                inst.transform.SetParent(b, false);
                inst.transform.localPosition = Vector3.zero;
                float baseW = stories >= 3 ? 14.8f : 13.8f;
                float baseD = stories >= 3 ? 10.6f : 10.4f;
                inst.transform.localScale = new Vector3(widthFront / baseW, 1f, depth / baseD);
                // Auto-orient veranda/arcade to face +Z toward the passing Kenyan highway!
                var frontProbe = inst.transform.Find(stories >= 3 ? "ArcadeCol_0.0" : "VerandaCol_0.0");
                if (frontProbe != null && frontProbe.localPosition.z < 0f)
                {
                    inst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                }
                // Subtle facade color tint diversity across towns!
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.gameObject.name == "GroundCore" || r.gameObject.name == "UpperCore" || r.gameObject.name == "PlazaCore")
                    {
                        r.sharedMaterial = facadeMat;
                    }
                    else if (r.gameObject.name == "AwningSloped")
                    {
                        r.sharedMaterial = awningMat;
                    }
                }
                var bc = inst.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, stories >= 3 ? 5.2f : 4.0f, 0f);
                bc.size = new Vector3(baseW, stories >= 3 ? 10.4f : 8.0f, baseD);

                float signZ = (depth * 0.5f) + 0.65f;
                float signY = stories >= 3 ? 4.05f : 3.92f;
                CreateBox("ShopSignBoard", b, new Vector3(0f, signY, signZ - 0.12f), new Vector3(widthFront * 0.78f, 0.78f, 0.14f), matSign, false);
                CreateWorldSignText("ShopSignText", b, shopName, new Vector3(0f, signY, signZ), new Vector2(widthFront * 0.74f, 0.66f), 3.1f, Palette.UiAccentAmber);
                return;
            }

            float groundH = 3.9f;
            float floorH = 3.2f;
            float totalH = groundH + (stories - 1) * floorH;
            float frontZ = depth * 0.5f;

            CreateBox("MainBlock", b, new Vector3(0f, totalH * 0.5f, 0f), new Vector3(widthFront, totalH, depth), facadeMat, true);
            CreateBox("GroundPlinth", b, new Vector3(0f, 0.35f, frontZ + 0.04f), new Vector3(widthFront + 0.08f, 0.7f, 0.16f), matTrim, false);
            CreateBox("ShopGlass", b, new Vector3(0f, 1.80f, frontZ + 0.05f), new Vector3(widthFront * 0.84f, 2.25f, 0.12f), matShopGlass, false);
            CreateBox("ShopDoorFrame", b, new Vector3(0f, 1.38f, frontZ + 0.09f), new Vector3(1.85f, 2.55f, 0.12f), matFrame, false);

            var awning = CreateBox("ShopAwningMabati", b, new Vector3(0f, 3.08f, frontZ + 1.02f), new Vector3(widthFront * 0.94f, 0.16f, 2.08f), awningMat, false);
            awning.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);

            CreateBox("ShopSignBoard", b, new Vector3(0f, 3.74f, frontZ + 0.16f), new Vector3(widthFront * 0.88f, 0.80f, 0.18f), matSign, false);
            CreateWorldSignText("ShopSignText", b, shopName, new Vector3(0f, 3.74f, frontZ + 0.27f), new Vector2(widthFront * 0.84f, 0.68f), 3.2f, Palette.UiAccentAmber);

            for (int f = 1; f < stories; f++)
            {
                float fy = groundH + (f - 1) * floorH;
                CreateBox($"Cornice_{f}", b, new Vector3(0f, fy + 0.12f, frontZ + 0.28f), new Vector3(widthFront + 0.35f, 0.24f, 0.65f), matTrim, false);
                if (f == 1)
                {
                    CreateBox($"BalconyRail_{f}", b, new Vector3(0f, fy + 0.94f, frontZ + 0.56f), new Vector3(widthFront * 0.92f, 0.07f, 0.07f), matRail, false);
                    int postCnt = Mathf.Max(4, Mathf.FloorToInt(widthFront / 1.8f));
                    for (int bp = 0; bp <= postCnt; bp++)
                    {
                        float bx = Mathf.Lerp(-widthFront * 0.44f, widthFront * 0.44f, (float)bp / postCnt);
                        CreateBox($"BalconyPost_{f}_{bp}", b, new Vector3(bx, fy + 0.56f, frontZ + 0.56f), new Vector3(0.055f, 0.74f, 0.055f), matRail, false);
                    }
                }

                int winCount = Mathf.Max(2, Mathf.FloorToInt(widthFront / 3.4f));
                float step = (widthFront - 2.0f) / winCount;
                for (int w = 0; w < winCount; w++)
                {
                    float wx = -(widthFront - 2.0f) * 0.5f + step * (w + 0.5f);
                    CreateBox($"WinLintel_{f}_{w}", b, new Vector3(wx, fy + 2.48f, frontZ + 0.10f), new Vector3(1.88f, 0.14f, 0.22f), matTrim, false);
                    CreateBox($"WinSill_{f}_{w}", b, new Vector3(wx, fy + 0.84f, frontZ + 0.12f), new Vector3(1.84f, 0.12f, 0.24f), matTrim, false);
                    CreateBox($"WinFrame_{f}_{w}", b, new Vector3(wx, fy + 1.65f, frontZ + 0.05f), new Vector3(1.68f, 1.58f, 0.14f), matFrame, false);
                    CreateBox($"WinGlass_{f}_{w}", b, new Vector3(wx, fy + 1.65f, frontZ + 0.09f), new Vector3(1.42f, 1.32f, 0.10f), matGlass, false);
                }
            }

            CreateBox("RoofParapet", b, new Vector3(0f, totalH + 0.36f, 0f), new Vector3(widthFront + 0.26f, 0.72f, depth + 0.26f), matRoofMabati, false);
            if (hasWaterTank)
            {
                float tx = (widthFront * 0.22f) * (yawDeg > 0 ? 1f : -1f);
                CreateBox("TankStand", b, new Vector3(tx, totalH + 0.95f, -depth * 0.15f), new Vector3(1.8f, 0.7f, 1.8f), matTrim, false);
                CreateCylinder("WaterTank", b, new Vector3(tx, totalH + 2.25f, -depth * 0.15f), new Vector3(1.85f, 1.05f, 1.85f), matTank);
            }
        }

        private static Transform[] CreateTrafficWheelSet(Transform parent, float halfTrack, float frontZ, float rearZ, float radius, Material matTire, Material matRim)
        {
            Vector3[] offsets =
            {
                new Vector3(-halfTrack, radius, frontZ),
                new Vector3( halfTrack, radius, frontZ),
                new Vector3(-halfTrack, radius, rearZ),
                new Vector3( halfTrack, radius, rearZ)
            };
            var list = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var pivot = new GameObject($"Wheel_{i}").transform;
                pivot.SetParent(parent, false);
                pivot.localPosition = offsets[i];
                var tire = CreateCylinder("Tire", pivot, Vector3.zero, new Vector3(radius * 2f, 0.14f, radius * 2f), matTire);
                tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                var rim = CreateCylinder("Rim", pivot, Vector3.zero, new Vector3(radius * 1.15f, 0.155f, radius * 1.15f), matRim);
                rim.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                list[i] = pivot;
            }
            return list;
        }

        private static KenyaPedestrianAI CreateArticulatedPedestrianLocal(Transform parent, string name, Vector3 localPos, float localYawDeg, int seed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, localYawDeg, 0f);

            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.88f, 0f);
            col.radius = 0.30f;
            col.height = 1.76f;

            var ai = go.AddComponent<KenyaPedestrianAI>();

            // Use REAL 3D rigged human models (Quaternius Men & Women or user-dropped GLB/FBX!) when available
            if (importedPeoplePrefabs != null && importedPeoplePrefabs.Count > 0)
            {
                var prefab = importedPeoplePrefabs[Mathf.Abs(seed) % importedPeoplePrefabs.Count];
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                inst.transform.SetParent(go.transform, false);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one * (0.94f + (Mathf.Abs(seed) % 3) * 0.04f);

                // Hide any stray debug Icosphere inside Quaternius human GLB models so characters look 100% clean!
                foreach (var childTr in inst.GetComponentsInChildren<Transform>(true))
                {
                    if (childTr.name.IndexOf("Icosphere", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        childTr.gameObject.SetActive(false);
                    }
                }

                // Apply authentic matte Kenyan skin tones, dark hair & grounded everyday Kenyan fabrics (no glossy cartoon plastic!)
                Color skin = Palette.SkinTones[Mathf.Abs(seed) % Palette.SkinTones.Length];
                var matKenyaSkin = GetMat($"KenyaHumanSkin_{ColorUtility.ToHtmlStringRGB(skin)}", skin, 0.16f);
                var matKenyaHair = GetMat("KenyaHumanHair", Palette.Hex("#181512"), 0.14f);

                Color[] realTops =
                {
                    new(0.14f, 0.20f, 0.30f), // Deep navy
                    new(0.24f, 0.25f, 0.27f), // Charcoal
                    new(0.54f, 0.24f, 0.16f), // Terracotta / kitenge rust
                    new(0.22f, 0.34f, 0.22f), // Olive / highland green
                    new(0.46f, 0.14f, 0.18f), // Deep maroon
                    new(0.20f, 0.32f, 0.44f), // Faded denim blue
                    new(0.79f, 0.76f, 0.70f), // Off-white cotton
                    new(0.38f, 0.28f, 0.19f), // Warm khaki / brown
                    new(0.66f, 0.46f, 0.16f), // Ochre / mustard
                    new(0.18f, 0.18f, 0.20f), // Matte black
                };
                Color[] realBottoms =
                {
                    new(0.13f, 0.16f, 0.22f), // Dark navy trouser
                    new(0.19f, 0.20f, 0.22f), // Charcoal trouser
                    new(0.22f, 0.30f, 0.40f), // Classic denim jeans
                    new(0.28f, 0.24f, 0.19f), // Earthy brown / khaki trouser
                };
                Color topCol = realTops[Mathf.Abs(seed * 3 + 1) % realTops.Length];
                Color botCol = realBottoms[Mathf.Abs(seed * 5 + 2) % realBottoms.Length];
                var matTop = GetMat($"KenyaClothTop_{ColorUtility.ToHtmlStringRGB(topCol)}", topCol, 0.10f);
                var matBot = GetMat($"KenyaClothBot_{ColorUtility.ToHtmlStringRGB(botCol)}", botCol, 0.09f);

                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    if (r is SkinnedMeshRenderer smr)
                    {
                        smr.quality = SkinQuality.Bone2;
                        smr.updateWhenOffscreen = false;
                    }
                    string rn = r.name.ToLowerInvariant();
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] == null) continue;
                        string mn = mats[m].name.ToLowerInvariant();
                        if (mn.Contains("skin")) { mats[m] = matKenyaSkin; changed = true; }
                        else if (mn.Contains("hair") || mn.Contains("eyebrow")) { mats[m] = matKenyaHair; changed = true; }
                        else if (mn.Contains("eye") || mn.Contains("teeth") || mn.Contains("vest") || mn.Contains("gold")) continue;
                        else if (mn.Contains("purple") || mn.Contains("pink") || mn.Contains("lightblue") || mn.Contains("cyan") ||
                                 mn.Contains("magenta") || mn.Contains("orange") || mn.Contains("yellow") || mn.Contains("red") ||
                                 mn.Contains("blue") || mn.Contains("green") || mn.Contains("shirt") || mn.Contains("sweater") ||
                                 mn.Contains("jacket") || mn.Contains("pant") || mn.Contains("trouser") || mn.Contains("jeans") ||
                                 mn.Contains("short") || mn.Contains("skirt") || mn.Contains("dress") || mn.Contains("torso") ||
                                 mn.Contains("cloth") || mn.Contains("suit"))
                        {
                            bool isLeg = rn.Contains("leg") || rn.Contains("pant") || mn.Contains("pant") || mn.Contains("trouser") || mn.Contains("jeans") || mn.Contains("short") || mn.Contains("skirt");
                            mats[m] = isLeg ? matBot : matTop;
                            changed = true;
                        }
                    }
                    if (changed) r.sharedMaterials = mats;
                }

                // Wire skeletal rig bones into KenyaPedestrianAI so arms hang naturally & stride smoothly!
                ai.useSkeletalRig = true;
                ai.bodyPivot = inst.transform;
                foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                {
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
                return ai;
            }

            // Fallback articulated stylized human if ImportedModels/People is empty
            Color fbSkin = Palette.SkinTones[seed % Palette.SkinTones.Length];
            Color shirt = Palette.ShirtColors[(seed * 3) % Palette.ShirtColors.Length];
            Color trouser = Palette.TrouserColors[(seed * 5) % Palette.TrouserColors.Length];

            var matSkin = GetMat($"Skin_{ColorUtility.ToHtmlStringRGB(fbSkin)}", fbSkin, 0.25f);
            var matShirt = GetMat($"Shirt_{ColorUtility.ToHtmlStringRGB(shirt)}", shirt, 0.2f);
            var matTrouser = GetMat($"Trouser_{ColorUtility.ToHtmlStringRGB(trouser)}", trouser, 0.18f);
            var matHair = GetMat("PedHair", Palette.TireRubber, 0.15f);

            var bodyPivot = new GameObject("BodyPivot").transform;
            bodyPivot.SetParent(go.transform, false);
            bodyPivot.localPosition = new Vector3(0f, 0.92f, 0f);
            ai.bodyPivot = bodyPivot;

            CreateBox("Torso", bodyPivot, new Vector3(0f, 0.24f, 0f), new Vector3(0.42f, 0.56f, 0.24f), matShirt, false);
            CreateSphere("Head", bodyPivot, new Vector3(0f, 0.68f, 0f), new Vector3(0.26f, 0.28f, 0.26f), matSkin);
            CreateSphere("Hair", bodyPivot, new Vector3(0f, 0.74f, -0.02f), new Vector3(0.27f, 0.18f, 0.27f), matHair);

            ai.leftArm = CreateLimbPivot(bodyPivot, "LeftArm", new Vector3(-0.27f, 0.46f, 0f), new Vector3(0.13f, 0.52f, 0.13f), matShirt, matSkin);
            ai.rightArm = CreateLimbPivot(bodyPivot, "RightArm", new Vector3(0.27f, 0.46f, 0f), new Vector3(0.13f, 0.52f, 0.13f), matShirt, matSkin);
            ai.leftLeg = CreateLimbPivot(bodyPivot, "LeftLeg", new Vector3(-0.11f, -0.06f, 0f), new Vector3(0.15f, 0.80f, 0.16f), matTrouser, matHair);
            ai.rightLeg = CreateLimbPivot(bodyPivot, "RightLeg", new Vector3(0.11f, -0.06f, 0f), new Vector3(0.15f, 0.80f, 0.16f), matTrouser, matHair);
            return ai;
        }

        private static void TintLoaderHighVisVest(Transform loaderRoot, Material matHiVisOrange)
        {
            foreach (var r in loaderRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string rn = r.name.ToLowerInvariant();
                if (!rn.Contains("body")) continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == null) continue;
                    string mn = mats[m].name.ToLowerInvariant();
                    if (mn.Contains("skin") || mn.Contains("hair") || mn.Contains("eye")) continue;
                    mats[m] = matHiVisOrange;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static Transform CreateLimbPivot(Transform parent, string name, Vector3 pivotLocal, Vector3 size, Material upperMat, Material tipMat)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = pivotLocal;
            CreateBox("Segment", pivot, new Vector3(0f, -size.y * 0.46f, 0f), size, upperMat, false);
            CreateBox("Tip", pivot, new Vector3(0f, -size.y * 0.96f, 0.02f), new Vector3(size.x * 0.95f, 0.10f, size.z * 1.25f), tipMat, false);
            return pivot;
        }

        private static KenyaStreetVehicle BuildEnaCoach(Transform parent, Vector3 spawnPos)
        {
            var root = new GameObject("ENA_Coach_KDK057M");
            root.transform.SetParent(parent, false);
            root.transform.position = spawnPos;

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 11200f;
#if UNITY_6000_0_OR_NEWER
            rb.linearDamping = 0.03f;
            rb.angularDamping = 0.35f;
#else
            rb.drag = 0.03f;
            rb.angularDrag = 0.35f;
#endif

            var ctrl = root.AddComponent<KenyaStreetVehicle>();
            ctrl.displayName = "ENA Scania 2026 (KDK 057M)";
            ctrl.plateNumber = "KDK 057M";
            ctrl.isCoach = true;
            ctrl.motorTorque = 4200f;
            ctrl.brakeTorque = 34000f;
            ctrl.handbrakeTorque = 65000f;
            ctrl.maxSpeedKmh = 108f;
            ctrl.centerOfMassOffset = new Vector3(0f, -0.58f, 0.10f);

            var matBlack = GetMat("EnaStripeBlackGloss", Palette.EnaStripeBlack, 0.75f, 0.12f);
            var matChrome = GetMat("EnaChrome", Palette.EnaChrome, 0.96f, 0.94f);
            var matHead = GetMat("HeadlightWarm", Palette.HeadlightWarm, 0.85f, 0f, Palette.HeadlightWarm * 1.6f);
            var matTail = GetMat("TaillightRed", Palette.TaillightRed, 0.7f, 0f, Palette.TaillightRed * 1.2f);
            var matIndicator = GetMat("IndicatorAmber", Palette.UiAccentAmber, 0.7f, 0f, Color.black);
            var matPlate = GetMat("PlateYellow", Palette.PlateYellow, 0.45f);
            var matTire = GetMat("TireRubberPBR", Color.white, 0.22f, 0f, null, texTireAlb, texTireNrm, new Vector2(1f, 3f), 1.3f);
            var matRim = GetMat("WheelRimAlcoa", Palette.WheelRimAlloy, 0.92f, 0.92f);

            var body = new GameObject("VisualBodyRoot").transform;
            body.SetParent(root.transform, false);

            var scaniaAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ScaniaBusAssetPath);
            if (scaniaAsset != null)
            {
                // USE USER'S REAL 3D SCANIA TOURING 2026 LUXURY COACH MODEL!
                var chassisCol = root.AddComponent<BoxCollider>();
                chassisCol.center = new Vector3(0f, 2.05f, 0f);
                chassisCol.size = new Vector3(2.54f, 2.85f, 14.55f);

                var scaniaInst = (GameObject)PrefabUtility.InstantiatePrefab(scaniaAsset);
                scaniaInst.name = "Scania_Touring_2026_Model";
                scaniaInst.transform.SetParent(body, false);
                // Exact millimeter alignment verified from GLB bounds: centers X, grounds tires at Y=0, centers length at Z=0
                scaniaInst.transform.localPosition = new Vector3(0.14f, 0.81f, 4.58f);
                scaniaInst.transform.localRotation = Quaternion.identity;

                // Disable baked shadow planes & static combined wheel meshes (replaced by real spinning/steering WheelCollider wheels!)
                // AND make the Scania windshield & lowered sunshade crystal clear from inside the driver cockpit!
                var matClearScaniaGlass = GetTransparentGlassMat("ScaniaCrystalWindshield", new Color(0.86f, 0.94f, 1f, 0.08f));
                Transform realSteeringWheel = null;
                var brakeRenderers = new List<Renderer>();
                foreach (var t in scaniaInst.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "BusShadowPlane" || t.name == "Plane" ||
                        t.name.StartsWith("front_wheel") || t.name.StartsWith("back_wheel"))
                    {
                        t.gameObject.SetActive(false);
                        continue;
                    }
                    if (t.name == "SteeringWheel_lp.001")
                    {
                        realSteeringWheel = t;
                    }
                    var r = t.GetComponent<Renderer>();
                    if (r != null)
                    {
                        if (t.name.Contains("Brakelight")) brakeRenderers.Add(r);
                        var mats = r.sharedMaterials;
                        bool changed = false;
                        for (int mi = 0; mi < mats.Length; mi++)
                        {
                            if (mats[mi] == null) continue;
                            string mn = mats[mi].name.ToLowerInvariant();
                            if (mn.Contains("sun_net") || (t.name.Contains("Windshield") && mn.Contains("glass")))
                            {
                                mats[mi] = matClearScaniaGlass;
                                changed = true;
                            }
                        }
                        if (changed) r.sharedMaterials = mats;
                    }
                }

                // Wrap real 3D Scania steering wheel around its exact mesh center so A/D turns it smoothly!
                if (realSteeringWheel != null)
                {
                    if (PrefabUtility.IsPartOfPrefabInstance(scaniaInst))
                    {
                        PrefabUtility.UnpackPrefabInstance(scaniaInst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    }
                    var swRenderer = realSteeringWheel.GetComponent<Renderer>();
                    Vector3 worldCenter = swRenderer != null ? swRenderer.bounds.center : realSteeringWheel.position;
                    var pivotGo = new GameObject("ScaniaSteeringPivot");
                    pivotGo.transform.SetParent(realSteeringWheel.parent, false);
                    pivotGo.transform.position = worldCenter;
                    pivotGo.transform.rotation = root.transform.rotation * Quaternion.Euler(32f, 0f, 0f);
                    realSteeringWheel.SetParent(pivotGo.transform, true);
                    ctrl.steeringWheelVisual = pivotGo.transform;
                    ctrl.steeringWheelSpinAxis = Vector3.up;
                }

                // Kenyan Scania MF 1200 LED Destination Strip & Clean Single Yellow License Plates (KDK 057M)
                // Flush dark backing + fixed-size truncated LED text so it NEVER bleeds past the windshield or triggers TMP Ellipsis warnings!
                CreateBox("EnaLedBoardBacking", body, new Vector3(0f, 3.24f, 7.12f), new Vector3(2.12f, 0.28f, 0.08f), matBlack, false);
                var ledTmp = CreateWorldSignText("EnaLedRouteTxt", body, "ENA COACH • NAIROBI -> MOMBASA", new Vector3(0f, 3.24f, 7.18f), new Vector2(1.96f, 0.24f), 0.85f, Palette.UiAccentAmber, Quaternion.Euler(0f, 180f, 0f), noWrap: true);
                ledTmp.enableAutoSizing = false;
                ledTmp.overflowMode = TMPro.TextOverflowModes.Truncate;
                CreateBox("FrontPlate", body, new Vector3(0f, 0.56f, 7.45f), new Vector3(0.76f, 0.22f, 0.05f), matPlate, false);
                CreateWorldSignText("FrontPlateTxt", body, "KDK 057M", new Vector3(0f, 0.56f, 7.49f), new Vector2(0.72f, 0.20f), 1.3f, Palette.EnaStripeBlack, Quaternion.Euler(0f, 180f, 0f), noWrap: true);
                CreateBox("RearPlate", body, new Vector3(0f, 0.77f, -7.47f), new Vector3(0.84f, 0.25f, 0.06f), matPlate, false);
                CreateWorldSignText("RearPlateTxt", body, "KDK 057M", new Vector3(0f, 0.77f, -7.51f), new Vector2(0.78f, 0.22f), 1.35f, Palette.EnaStripeBlack, Quaternion.identity, noWrap: true);

                // 100% STOCK SCANIA LIGHTS & DOORS (ZERO glued-on fake light boxes, ZERO fake protruding doors!):
                // Wire directly to Scania's own sculpted factory Headlamps, Foglights, Rear Tail/Brake LEDs, Reverse Lights & Stock Indicators!
                var scaniaHeadList = new List<Renderer>();
                var scaniaRevList = new List<Renderer>();
                Transform scaniaStockFrontDoor = null;
                foreach (var t in scaniaInst.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null) continue;
                    if (t.name == "FrontDoor.001") scaniaStockFrontDoor = t;
                    var r = t.GetComponent<Renderer>();
                    if (r == null) continue;
                    if (t.name.Contains("Headlamp") || t.name.StartsWith("Foglights")) scaniaHeadList.Add(r);
                    else if (t.name.StartsWith("rearfogreverselight")) scaniaRevList.Add(r);
                }

                Light MakeLampPoint(string lName, Vector3 lp, Color col, float range)
                {
                    var go = new GameObject(lName);
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = lp;
                    var pt = go.AddComponent<Light>();
                    pt.type = LightType.Point; pt.color = col; pt.range = range; pt.intensity = 0f; pt.shadows = LightShadows.None; pt.enabled = false;
                    return pt;
                }

                var spotL = CreateHeadlightSpot(root.transform, "HeadlightBeamL", new Vector3(-1.02f, 1.12f, 7.36f));
                var spotR = CreateHeadlightSpot(root.transform, "HeadlightBeamR", new Vector3(1.02f, 1.12f, 7.36f));
                ctrl.headlightSpots = new[] { spotL, spotR };
                ctrl.headlightRenderers = scaniaHeadList.ToArray();
                ctrl.brakeLightRenderers = brakeRenderers.ToArray();
                ctrl.reverseLightRenderers = scaniaRevList.ToArray();
                // Invisible bright amber indicator & white reverse PointLights tucked flush inside Scania's stock lamp housings!
                ctrl.leftIndicatorLights = new[]
                {
                    MakeLampPoint("StockIndGlowFL", new Vector3(-1.26f, 1.12f,  7.22f), Palette.UiAccentAmber, 4.2f),
                    MakeLampPoint("StockIndGlowRL", new Vector3(-1.20f, 1.10f, -7.45f), Palette.UiAccentAmber, 4.2f),
                };
                ctrl.rightIndicatorLights = new[]
                {
                    MakeLampPoint("StockIndGlowFR", new Vector3( 1.26f, 1.12f,  7.22f), Palette.UiAccentAmber, 4.2f),
                    MakeLampPoint("StockIndGlowRR", new Vector3( 1.20f, 1.10f, -7.45f), Palette.UiAccentAmber, 4.2f),
                };
                ctrl.reverseLightPoint = MakeLampPoint("StockReverseGlow", new Vector3(0f, 0.68f, -7.48f), Color.white, 6.5f);

                // REAL SCANIA DRIVER SEAT COCKPIT CAMERA (Press C -> See Real 3D Scania Dashboard, Steering Wheel & BOTH Live Side Mirrors!)
                var cockpitCam = new GameObject("CockpitCameraAnchor").transform;
                cockpitCam.SetParent(root.transform, false);
                cockpitCam.localPosition = new Vector3(-0.62f, 2.18f, 5.74f);
                cockpitCam.localRotation = Quaternion.Euler(9.0f, 0f, 0f);
                ctrl.cockpitCameraAnchor = cockpitCam;

                // Sleek compact Live 3D Dashboard Telemetry Strip tucked cleanly on top-left windshield dash (ZERO overlap with Scania center screen!)
                var dashPod = new GameObject("ScaniaLiveDashTelemetry").transform;
                dashPod.SetParent(body, false);
                dashPod.localPosition = new Vector3(-0.94f, 1.88f, 6.72f);
                dashPod.localRotation = Quaternion.Euler(10f, 16f, 0f);
                CreateBox("DashPodBezel", dashPod, Vector3.zero, new Vector3(0.32f, 0.10f, 0.022f), matBlack, false);
                var dashSpeedTmp = CreateWorldSignText("DashSpeedTxt", dashPod, "00 km/h | G:N", new Vector3(0f, 0.022f, -0.016f), new Vector2(0.30f, 0.050f), 0.28f, Palette.UiAccentGreen, Quaternion.identity, noWrap: true);
                var dashStatusTmp = CreateWorldSignText("DashStatusTxt", dashPod, "ENA GPS OK\nNAIROBI CBD", new Vector3(0f, -0.022f, -0.016f), new Vector2(0.30f, 0.050f), 0.19f, Palette.UiAccentAmber, Quaternion.identity, noWrap: false);

                // Real 3D Analog Speedo/RPM Cluster + Dual Animated 3D Windshield Wipers + STOCK Scania FrontDoor.001!
                var matEnaDoorAccent = GetMat("EnaSkirtRedGloss", Palette.EnaSkirtRed, 0.72f, 0.10f);
                var matEnaClearGlass = GetTransparentGlassMat("ScaniaCrystalWindshield", new Color(0.86f, 0.94f, 1f, 0.14f));
                KenyaVehicleFeaturesBuilder.AttachRealDashWipersAndDoor(
                    root, body, body, new Vector3(-0.60f, 1.75f, 6.64f),
                    body, new Vector3(0f, 1.72f, 7.20f), 0.54f, 0.58f,
                    halfW: 1.28f, halfL: 7.28f, isCoach: true, isPoliceLC79: true,
                    matBlack, matChrome, matEnaDoorAccent, matEnaClearGlass);

                // Replace fake bolted-on side door/stair box with Scania's OWN REAL STOCK FrontDoor.001 & real sculpted Optimized-Staircase_Front!
                if (scaniaStockFrontDoor != null)
                {
                    var procDoorSys = body.Find("AnimatedPassengerDoorSystem");
                    if (procDoorSys != null)
                    {
                        foreach (string killName in new[] { "DoorEntryWellBack", "CoachEntryStairwell", "DoorGlowStep1", "DoorGlowStep2", "DoorHandrailL", "PassengerDoorLeafPivot" })
                        {
                            var ch = procDoorSys.Find(killName);
                            if (ch != null) Object.DestroyImmediate(ch.gameObject);
                        }
                    }
                    var scDoorComp = root.GetComponent<KenyaVehicleDoorAndWipers>();
                    if (scDoorComp != null)
                    {
                        var scDoorPivot = new GameObject("ScaniaStockFrontDoorPivot").transform;
                        scDoorPivot.SetParent(body, false);
                        scDoorPivot.position = scaniaStockFrontDoor.position;
                        scDoorPivot.rotation = body.rotation;
                        scaniaStockFrontDoor.SetParent(scDoorPivot, true);

                        scDoorComp.passengerDoorPivot = scDoorPivot;
                        scDoorComp.doorClosedLocalPos = scDoorPivot.localPosition;
                        scDoorComp.doorOpenLocalPos = scDoorPivot.localPosition + new Vector3(0.32f, 0f, 0.88f);
                        scDoorComp.doorClosedLocalEuler = Vector3.zero;
                        scDoorComp.doorOpenLocalEuler = new Vector3(0f, 8f, 0f);
                        scDoorComp.stairLightRenderers = null;
                        if (scDoorComp.doorStepLight != null)
                            scDoorComp.doorStepLight.transform.localPosition = new Vector3(0.92f, 1.45f, 6.42f);
                        if (scDoorComp.boardingDoorPoint != null)
                            scDoorComp.boardingDoorPoint.localPosition = new Vector3(-1.45f, 0.45f, 4.85f);
                    }
                }

                // BOTH WORKING LIVE REAR-VIEW SIDE MIRRORS (Exterior Mirrors + Scania 2026 Left & Right A-Pillar Digital Mirror Monitors!)
                var mirrorLGlass = BuildLiveSideMirrorHousing(body, "LiveMirrorLeft", new Vector3(-1.58f, 2.06f, 6.90f), new Vector3(-1.26f, 2.16f, 6.72f), new Vector3(0f, 24f, 0f), new Vector2(0.24f, 0.48f), matBlack, matChrome);
                var mirrorRGlass = BuildLiveSideMirrorHousing(body, "LiveMirrorRight", new Vector3(1.50f, 2.06f, 7.50f), new Vector3(1.24f, 2.16f, 7.05f), new Vector3(0f, -26f, 0f), new Vector2(0.26f, 0.50f), matBlack, matChrome);
                // Scania 2026 Interior A-Pillar Digital Mirror Monitors hugging Left & Right A-pillars cleanly inside driver's windshield FOV!
                var digiLGlass = BuildDigitalPillarMirror(body, "ScaniaDigitalMirrorLeft", new Vector3(-1.14f, 2.04f, 6.62f), new Vector3(0f, 26f, 0f), new Vector2(0.20f, 0.40f), matBlack, matChrome);
                var digiRGlass = BuildDigitalPillarMirror(body, "ScaniaDigitalMirrorRight", new Vector3(0.96f, 2.04f, 6.66f), new Vector3(0f, -34f, 0f), new Vector2(0.22f, 0.42f), matBlack, matChrome);

                var mirrorCamL = new GameObject("MirrorCamAnchorL").transform;
                mirrorCamL.SetParent(root.transform, false);
                mirrorCamL.localPosition = new Vector3(-1.54f, 2.08f, 6.70f);
                mirrorCamL.localRotation = Quaternion.Euler(4f, 173f, 0f);

                var mirrorCamR = new GameObject("MirrorCamAnchorR").transform;
                mirrorCamR.SetParent(root.transform, false);
                mirrorCamR.localPosition = new Vector3(1.50f, 2.08f, 7.12f);
                mirrorCamR.localRotation = Quaternion.Euler(4f, 187f, 0f);

                var mirrors = root.AddComponent<KenyaVehicleMirrors>();
                mirrors.leftMirrorSurfaces = new[] { mirrorLGlass, digiLGlass };
                mirrors.rightMirrorSurfaces = new[] { mirrorRGlass, digiRGlass };
                mirrors.leftMirrorCameraAnchor = mirrorCamL;
                mirrors.rightMirrorCameraAnchor = mirrorCamR;
                mirrors.dashSpeedText = dashSpeedTmp;
                mirrors.dashStatusText = dashStatusTmp;

                var dashCam = new GameObject("DashcamAnchor").transform;
                dashCam.SetParent(root.transform, false);
                dashCam.localPosition = new Vector3(0f, 2.05f, 7.52f);
                dashCam.localRotation = Quaternion.Euler(2f, 0f, 0f);
                ctrl.bumperCameraAnchor = dashCam;

                var axleCam = new GameObject("AxleCameraAnchor").transform;
                axleCam.SetParent(root.transform, false);
                axleCam.localPosition = new Vector3(-2.15f, 0.98f, 2.2f);
                axleCam.localRotation = Quaternion.Euler(4f, 14f, 0f);
                ctrl.axleCameraAnchor = axleCam;

                // Scania Touring 6x2 Tri-Axle WheelColliders matching exact GLB wheel arches!
                float[] axleZs = { 4.59f, -2.41f, -3.91f };
                bool[] steerFlags = { true, false, false };
                bool[] driveFlags = { false, true, true };
                ctrl.wheels = BuildWheelColliderSet(root.transform, axleZs, steerFlags, driveFlags, 1.06f, 0.52f, 0.24f, matTire, matRim);
                return ctrl;
            }

            // Fallback sculpted bus if Scania GLB is ever removed
            var fbChassis = root.AddComponent<BoxCollider>();
            fbChassis.center = new Vector3(0f, 1.98f, 0f);
            fbChassis.size = new Vector3(2.48f, 2.68f, 11.55f);
            var fbWhite = GetMat("EnaBodyPearlGloss", Palette.EnaBodyWhite, 0.72f, 0.08f);
            var fbRed = GetMat("EnaSkirtRedGloss", Palette.EnaSkirtRed, 0.72f, 0.10f);
            CreateCustomMesh("SculptedUpperBody", body, Vector3.zero, Quaternion.identity, Vector3.one, KenyaSculptedMeshFactory.EnaCoachUpperMesh, fbWhite, false);
            CreateCustomMesh("SculptedLowerSkirt", body, Vector3.zero, Quaternion.identity, Vector3.one, KenyaSculptedMeshFactory.EnaCoachSkirtMesh, fbRed, false);
            float[] fbAxles = { 4.25f, 2.75f, -2.55f, -4.05f };
            ctrl.wheels = BuildWheelColliderSet(root.transform, fbAxles, new[] { true, true, false, false }, new[] { false, false, true, true }, 1.18f, 0.50f, 0.24f, matTire, matRim);
            return ctrl;
        }

        private static Renderer BuildLiveSideMirrorHousing(Transform parent, string name, Vector3 headPos, Vector3 armRootPos, Vector3 headEuler, Vector2 glassSize, Material matHousing, Material matChrome)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = headPos;
            holder.localRotation = Quaternion.Euler(headEuler);

            // Sleek mounting arm linking BACK of mirror housing cleanly to coach/truck A-pillar (never crosses front glass!)
            Vector3 backOfHousing = headPos + Quaternion.Euler(headEuler) * new Vector3(0f, 0f, 0.08f);
            Vector3 toRoot = armRootPos - backOfHousing;
            var arm = CreateBox("MirrorArm", parent, (backOfHousing + armRootPos) * 0.5f, new Vector3(0.055f, 0.055f, toRoot.magnitude), matHousing, false);
            if (toRoot.sqrMagnitude > 0.001f) arm.transform.localRotation = Quaternion.LookRotation(toRoot.normalized, Vector3.up);

            // Outer mirror housing + bezel
            CreateBox("HousingShell", holder, new Vector3(0f, 0f, 0.045f), new Vector3(glassSize.x + 0.05f, glassSize.y + 0.06f, 0.07f), matHousing, false);
            // Front-facing (driver-facing -Z) Quad for crisp live RenderTexture reflection!
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "MirrorLiveGlass";
            quad.transform.SetParent(holder, false);
            quad.transform.localPosition = new Vector3(0f, 0f, 0.005f);
            quad.transform.localRotation = Quaternion.identity; // Quad front normal points along -Z (facing driver!)
            quad.transform.localScale = new Vector3(glassSize.x, glassSize.y, 1f);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            var r = quad.GetComponent<Renderer>();
            r.sharedMaterial = matChrome;
            return r;
        }

        private static Renderer BuildDigitalPillarMirror(Transform parent, string name, Vector3 pos, Vector3 euler, Vector2 screenSize, Material matBezel, Material matChrome)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = pos;
            holder.localRotation = Quaternion.Euler(euler);
            CreateBox("ScreenBezel", holder, new Vector3(0f, 0f, 0.025f), new Vector3(screenSize.x + 0.04f, screenSize.y + 0.05f, 0.035f), matBezel, false);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "DigitalMirrorGlass";
            quad.transform.SetParent(holder, false);
            quad.transform.localPosition = new Vector3(0f, 0f, 0.002f);
            quad.transform.localRotation = Quaternion.identity;
            quad.transform.localScale = new Vector3(screenSize.x, screenSize.y, 1f);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            var r = quad.GetComponent<Renderer>();
            r.sharedMaterial = matChrome;
            return r;
        }

        /// <summary>
        /// Universal auto-aligning wrapper for any imported 3D Kenyan bus/truck GLB/FBX mod
        /// (Isuzu FRR Kenyan, Isuzu TX Lorry, Marcopolo G7 Volvo, etc.).
        /// Automatically aligns longest axis along +Z, grounds bottom tires to Y=0, scales to exact
        /// real-world Kenyan length, attaches WheelColliders, Kenyan plates, working headlights/blinkers,
        /// AND a live [C] Cockpit Dashboard + BOTH working live Left & Right Side Mirrors!
        /// </summary>
        private static KenyaStreetVehicle BuildImportedModVehicle(
            Transform parent, Vector3 spawnPos, string assetPath,
            string goName, string displayName, string plateNum,
            bool isCoach, float targetLength, float massKg, float motorTorque, float maxSpeedKmh,
            float extraYawDeg,
            Material matTire, Material matRim, Material matHead, Material matTail, Material matInd,
            Material matPlate, Material matInterior, Material matBlack, Material matChrome)
        {
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (modelAsset == null) return null;

            var root = new GameObject(goName);
            root.transform.SetParent(parent, false);
            root.transform.position = spawnPos;

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = massKg;
#if UNITY_6000_0_OR_NEWER
            rb.linearDamping = 0.03f;
            rb.angularDamping = 0.35f;
#else
            rb.drag = 0.03f;
            rb.angularDrag = 0.35f;
#endif

            var ctrl = root.AddComponent<KenyaStreetVehicle>();
            ctrl.displayName = displayName;
            ctrl.plateNumber = plateNum;
            ctrl.isCoach = isCoach;
            ctrl.jobRole = isCoach ? KenyaStreetVehicle.VehicleJobRole.BusPassenger : KenyaStreetVehicle.VehicleJobRole.CargoParcel;
            ctrl.motorTorque = motorTorque;
            ctrl.brakeTorque = 34000f;
            ctrl.handbrakeTorque = 65000f;
            ctrl.maxSpeedKmh = maxSpeedKmh;
            ctrl.centerOfMassOffset = new Vector3(0f, -0.55f, 0.10f);

            var body = new GameObject("VisualBodyRoot").transform;
            body.SetParent(root.transform, false);

            // Wrap inside a clean alignment pivot so prefab root rotations (e.g. 270° X-up GLBs) are preserved intact!
            var modelPivot = new GameObject($"{goName}_AlignPivot").transform;
            modelPivot.SetParent(body, false);
            modelPivot.localPosition = Vector3.zero;
            modelPivot.localRotation = Quaternion.identity;
            modelPivot.localScale = Vector3.one;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            inst.name = $"{goName}_Model";
            inst.transform.SetParent(modelPivot, false);

            // Hide shadow planes & Marcopolo side plinth outliers + make front glass transparent BEFORE measuring bounds
            bool isMarcopoloG7 = assetPath.IndexOf("Marcopolo", System.StringComparison.OrdinalIgnoreCase) >= 0;
            var matClearGlass = GetTransparentGlassMat("ScaniaCrystalWindshield", new Color(0.86f, 0.94f, 1f, 0.08f));
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                string rn = r.name.ToLowerInvariant();
                if (rn.Contains("shadow") || rn == "plane" || (isMarcopoloG7 && (r.name == "Object_22" || r.name == "Object_83")))
                {
                    r.gameObject.SetActive(false);
                    continue;
                }
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int mi = 0; mi < mats.Length; mi++)
                {
                    if (mats[mi] == null) continue;
                    string mn = mats[mi].name.ToLowerInvariant();
                    if (mn.Contains("vidro") || mn.Contains("windshield") || mn.Contains("parabrisa"))
                    {
                        mats[mi] = matClearGlass;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }

            // Measure natural imported bounds, align forward axis along +Z, scale to exact Kenyan length, center X/Z and ground Y=0!
            Bounds rawB = MeasureRenderers(modelPivot);
            float autoYaw = (rawB.size.x > rawB.size.z * 1.15f) ? 90f : 0f;
            modelPivot.localRotation = Quaternion.Euler(0f, autoYaw + extraYawDeg, 0f);
            Bounds rotB = MeasureRenderers(modelPivot);
            float curLen = Mathf.Max(0.5f, rotB.size.z);
            float scale = targetLength / curLen;
            modelPivot.localScale = Vector3.one * scale;
            Bounds finalB = MeasureRenderers(modelPivot);
            // Convert world-space Bounds center/min into body-local space!
            // If converted from an ETS2 .scs mod (contains ETS2_LOC_wheel_* locators), ground tire bottoms at Y=0!
            Vector3 relCenter = finalB.center - body.position;
            float relMinY = finalB.min.y - body.position.y;
            var ets2WheelLocs = new List<Transform>();
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("ETS2_LOC_wheel_")) ets2WheelLocs.Add(t);
            }
            bool hasEts2WheelLocs = ets2WheelLocs.Count >= 2;
            float ets2WheelRadius = isCoach ? 0.50f : 0.46f;
            float yShift = -relMinY;
            if (hasEts2WheelLocs)
            {
                float avgHubRelY = 0f;
                for (int w = 0; w < ets2WheelLocs.Count; w++) avgHubRelY += (ets2WheelLocs[w].position.y - body.position.y);
                avgHubRelY /= ets2WheelLocs.Count;
                ets2WheelRadius = Mathf.Clamp(avgHubRelY, 0.38f, 0.56f);
                yShift = ets2WheelRadius - avgHubRelY;
            }
            modelPivot.localPosition = new Vector3(-relCenter.x, yShift, -relCenter.z);
            Bounds aligned = MeasureRenderers(modelPivot);

            float halfW = Mathf.Clamp(aligned.size.x * 0.5f, 1.0f, 1.38f);
            float fullH = Mathf.Clamp(aligned.size.y, 2.5f, 4.0f);
            float halfL = Mathf.Clamp(aligned.size.z * 0.5f, 3.4f, 7.2f);

            var chassisCol = root.AddComponent<BoxCollider>();
            chassisCol.center = new Vector3(0f, fullH * 0.52f, 0f);
            chassisCol.size = new Vector3(halfW * 1.92f, fullH * 0.78f, halfL * 1.94f);

            bool isOwnedBlenderHero = goName.StartsWith("Savanna_", System.StringComparison.OrdinalIgnoreCase)
                                   || goName.StartsWith("Marcopolo_G8_", System.StringComparison.OrdinalIgnoreCase)
                                   || goName.StartsWith("ENA_Coach_", System.StringComparison.OrdinalIgnoreCase);
            bool isMarcopoloDDHero = goName.StartsWith("Marcopolo_G8_", System.StringComparison.OrdinalIgnoreCase);
            bool isCustomEnaHero = goName.StartsWith("ENA_Coach_", System.StringComparison.OrdinalIgnoreCase);

            var matLampPodDark = GetMat("CoachLampHousingDark", new Color(0.08f, 0.09f, 0.11f), 0.85f, 0.65f);
            var matDrlBarMod = GetMat("CoachDrlCrystal", new Color(0.95f, 0.98f, 1.00f), 0.92f, 0.05f, new Color(0.95f, 0.98f, 1.00f) * 1.4f);
            var matRevLensMod = GetMat("ReverseLightWhite", new Color(0.86f, 0.90f, 0.96f), 0.88f, 0.10f, Color.black);

            // 100% STOCK FACTORY LIGHTS ON MAN LION'S COACH, MARCOPOLO 1800 DD & CUSTOM BLENDER ENA COACH!
            if (isOwnedBlenderHero)
            {
                var hList = new List<Renderer>();
                var bList = new List<Renderer>();
                var rList = new List<Renderer>();
                var lInd = new List<Renderer>();
                var rInd = new List<Renderer>();
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    string rn = r.name;
                    bool matched = false;
                    // Match Custom Blender ENA Coach lights (Lights_Headlights, Lights_Brake, Lights_Reverse) + Marcopolo + MAN!
                    if (rn.StartsWith("HeadL_") || rn.StartsWith("DRL_") || rn.StartsWith("FogF_") ||
                        rn.StartsWith("MAN_HeadLED") || rn.StartsWith("MAN_FogLamp") ||
                        rn.StartsWith("Lights_Headlights"))
                    {
                        hList.Add(r); matched = true;
                    }
                    else if (rn.StartsWith("Tail_") || rn.StartsWith("RearTopBrake") ||
                             rn.StartsWith("RearTailLED") || rn.StartsWith("RearBrakeLED") ||
                             rn.StartsWith("Lights_Brake"))
                    {
                        bList.Add(r); matched = true;
                    }
                    else if (rn.StartsWith("Lights_Reverse"))
                    {
                        rList.Add(r); matched = true;
                    }
                    else if (rn == "IndF_-1" || rn == "IndR_-1" || rn == "MAN_FrontInd_1" || rn == "RearIndLED_1")
                    {
                        lInd.Add(r); matched = true;
                    }
                    else if (rn == "IndF_1" || rn == "IndR_1" || rn == "MAN_FrontInd_-1" || rn == "RearIndLED_-1")
                    {
                        rInd.Add(r); matched = true;
                    }

                    // Make Curved_Windshield on Custom Blender ENA Coach crystal-clear so VIP interior & cockpit view shine!
                    if (isCustomEnaHero && rn.IndexOf("Curved_Windshield", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var wm = r.sharedMaterials;
                        for (int wi = 0; wi < wm.Length; wi++) wm[wi] = matClearGlass;
                        r.sharedMaterials = wm;
                    }

                    if (!matched && r.sharedMaterials != null)
                    {
                        foreach (var m in r.sharedMaterials)
                        {
                            if (m == null) continue;
                            if ((m.name.StartsWith("Headlight_Bulb") || m.name.StartsWith("MAN_LED_Headlight")) && !hList.Contains(r)) hList.Add(r);
                            else if ((m.name.StartsWith("Taillight_Bulb") || m.name.StartsWith("MAN_LED_Taillight")) && !bList.Contains(r)) bList.Add(r);
                            else if (m.name.StartsWith("Indicator_Left_Bulb") && !lInd.Contains(r)) lInd.Add(r);
                            else if (m.name.StartsWith("Indicator_Right_Bulb") && !rInd.Contains(r)) rInd.Add(r);
                        }
                    }
                }

                Light MakeStockLampGlow(string lName, Vector3 lp, Color col, float range)
                {
                    var go = new GameObject(lName);
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = lp;
                    var pt = go.AddComponent<Light>();
                    pt.type = LightType.Point; pt.color = col; pt.range = range; pt.intensity = 0f; pt.shadows = LightShadows.None; pt.enabled = false;
                    return pt;
                }

                ctrl.headlightRenderers = hList.ToArray();
                ctrl.brakeLightRenderers = bList.ToArray();
                if (rList.Count > 0) ctrl.reverseLightRenderers = rList.ToArray();
                ctrl.leftIndicatorRenderers = lInd.ToArray();
                ctrl.rightIndicatorRenderers = rInd.ToArray();
                // Invisible bright glow lights tucked flush on the stock lamp lenses for crisp outside visibility!
                ctrl.leftIndicatorLights = new[]
                {
                    MakeStockLampGlow("StockIndFL", new Vector3(-halfW * 0.94f, isMarcopoloDDHero ? 0.74f : 0.92f,  halfL * 0.96f), Palette.UiAccentAmber, 4.0f),
                    MakeStockLampGlow("StockIndRL", new Vector3(-halfW * 0.90f, isMarcopoloDDHero ? 0.62f : 0.88f, -halfL - 0.06f), Palette.UiAccentAmber, 4.0f),
                };
                ctrl.rightIndicatorLights = new[]
                {
                    MakeStockLampGlow("StockIndFR", new Vector3( halfW * 0.94f, isMarcopoloDDHero ? 0.74f : 0.92f,  halfL * 0.96f), Palette.UiAccentAmber, 4.0f),
                    MakeStockLampGlow("StockIndRR", new Vector3( halfW * 0.90f, isMarcopoloDDHero ? 0.62f : 0.88f, -halfL - 0.06f), Palette.UiAccentAmber, 4.0f),
                };
                ctrl.reverseLightPoint = MakeStockLampGlow("StockRevGlow", new Vector3(0f, 0.76f, -halfL - 0.10f), Color.white, 6.2f);
            }
            else
            {
                CreateBox("FrontPlate", body, new Vector3(0f, 0.65f, halfL + 0.03f), new Vector3(0.64f, 0.18f, 0.04f), matPlate, false);
                CreateWorldSignText("FrontPlateTxt", body, plateNum, new Vector3(0f, 0.65f, halfL + 0.06f), new Vector2(0.62f, 0.17f), 1.2f, Palette.EnaStripeBlack, Quaternion.Euler(0f, 180f, 0f), noWrap: true);
                CreateBox("RearPlate", body, new Vector3(0f, 0.76f, -halfL - 0.03f), new Vector3(0.68f, 0.19f, 0.04f), matPlate, false);
                CreateWorldSignText("RearPlateTxt", body, plateNum, new Vector3(0f, 0.76f, -halfL - 0.06f), new Vector2(0.66f, 0.18f), 1.2f, Palette.EnaStripeBlack, Quaternion.identity, noWrap: true);

                CreateBox("HeadPodL", body, new Vector3(-halfW * 0.74f, 0.98f, halfL - 0.01f), new Vector3(0.42f, 0.20f, 0.06f), matLampPodDark, false);
                CreateBox("HeadPodR", body, new Vector3(halfW * 0.74f, 0.98f, halfL - 0.01f), new Vector3(0.42f, 0.20f, 0.06f), matLampPodDark, false);
                var headL = CreateSphere("HeadL", body, new Vector3(-halfW * 0.74f, 0.99f, halfL + 0.02f), new Vector3(0.14f, 0.13f, 0.055f), matHead);
                var headR = CreateSphere("HeadR", body, new Vector3(halfW * 0.74f, 0.99f, halfL + 0.02f), new Vector3(0.14f, 0.13f, 0.055f), matHead);
                var drlL = CreateBox("HeadDrlL", body, new Vector3(-halfW * 0.74f, 0.90f, halfL + 0.025f), new Vector3(0.36f, 0.028f, 0.025f), matDrlBarMod, false);
                var drlR = CreateBox("HeadDrlR", body, new Vector3(halfW * 0.74f, 0.90f, halfL + 0.025f), new Vector3(0.36f, 0.028f, 0.025f), matDrlBarMod, false);
                var indFL = CreateBox("IndFL", body, new Vector3(-halfW * 0.93f, 0.98f, halfL - 0.04f), new Vector3(0.15f, 0.18f, 0.07f), matInd, false);
                var indFR = CreateBox("IndFR", body, new Vector3(halfW * 0.93f, 0.98f, halfL - 0.04f), new Vector3(0.15f, 0.18f, 0.07f), matInd, false);
                var indSL1 = CreateBox("IndSL1", body, new Vector3(-halfW - 0.01f, 1.12f, halfL * 0.48f), new Vector3(0.05f, 0.09f, 0.24f), matInd, false);
                var indSL2 = CreateBox("IndSL2", body, new Vector3(-halfW - 0.01f, 1.12f, -halfL * 0.44f), new Vector3(0.05f, 0.09f, 0.24f), matInd, false);
                var indSR1 = CreateBox("IndSR1", body, new Vector3(halfW + 0.01f, 1.12f, halfL * 0.48f), new Vector3(0.05f, 0.09f, 0.24f), matInd, false);
                var indSR2 = CreateBox("IndSR2", body, new Vector3(halfW + 0.01f, 1.12f, -halfL * 0.44f), new Vector3(0.05f, 0.09f, 0.24f), matInd, false);
                var tailL = CreateBox("TailL", body, new Vector3(-halfW * 0.80f, 1.05f, -halfL - 0.01f), new Vector3(0.28f, 0.28f, 0.05f), matTail, false);
                var tailR = CreateBox("TailR", body, new Vector3(halfW * 0.80f, 1.05f, -halfL - 0.01f), new Vector3(0.28f, 0.28f, 0.05f), matTail, false);
                var indRL = CreateBox("IndRL", body, new Vector3(-halfW * 0.80f, 0.80f, -halfL - 0.01f), new Vector3(0.24f, 0.14f, 0.05f), matInd, false);
                var indRR = CreateBox("IndRR", body, new Vector3(halfW * 0.80f, 0.80f, -halfL - 0.01f), new Vector3(0.24f, 0.14f, 0.05f), matInd, false);
                var revL = CreateBox("RevL", body, new Vector3(-halfW * 0.56f, 0.80f, -halfL - 0.01f), new Vector3(0.22f, 0.13f, 0.05f), matRevLensMod, false);
                var revR = CreateBox("RevR", body, new Vector3(halfW * 0.56f, 0.80f, -halfL - 0.01f), new Vector3(0.22f, 0.13f, 0.05f), matRevLensMod, false);

                ctrl.headlightRenderers = new[] { headL, headR, drlL.GetComponent<Renderer>(), drlR.GetComponent<Renderer>() };
                ctrl.brakeLightRenderers = new[] { tailL.GetComponent<Renderer>(), tailR.GetComponent<Renderer>() };
                ctrl.reverseLightRenderers = new[] { revL.GetComponent<Renderer>(), revR.GetComponent<Renderer>() };
                ctrl.leftIndicatorRenderers = new[] { indFL.GetComponent<Renderer>(), indSL1.GetComponent<Renderer>(), indSL2.GetComponent<Renderer>(), indRL.GetComponent<Renderer>() };
                ctrl.rightIndicatorRenderers = new[] { indFR.GetComponent<Renderer>(), indSR1.GetComponent<Renderer>(), indSR2.GetComponent<Renderer>(), indRR.GetComponent<Renderer>() };
            }

            var spotL = CreateHeadlightSpot(root.transform, "HeadlightBeamL", new Vector3(-halfW * 0.74f, 0.98f, halfL + 0.12f));
            var spotR = CreateHeadlightSpot(root.transform, "HeadlightBeamR", new Vector3(halfW * 0.74f, 0.98f, halfL + 0.12f));
            ctrl.headlightSpots = new[] { spotL, spotR };

            // Full ETS2-grade Realistic RHD Cab Cockpit Overlay Rig (ONLY visible in [C] Cockpit Mode!)
            // Framed squarely in front of the driver's eyes so 100% of the smooth sculpted leather Steering Wheel,
            // 512x512 textured Speedo/RPM gauges, Center GPS Touchscreen, AC vents, Gear Shifter, A-Pillars,
            // Dual Sweeping 3D Wipers & BOTH Working Live Side Mirrors look genuinely real on EVERY vehicle!
            float cabEyeY = isCoach ? 2.42f : 2.22f;
            float camZ = halfL + 0.18f;
            float cabFrontZ = camZ + 0.72f;
            var cockpitRig = new GameObject("ModCockpitDashboardRig").transform;
            cockpitRig.SetParent(body, false);
            cockpitRig.localPosition = new Vector3(0f, cabEyeY - 0.24f, cabFrontZ);

            string brandBadge = displayName.IndexOf("Savanna", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "SAVANNA"
                              : displayName.IndexOf("Isuzu", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "ISUZU"
                              : displayName.IndexOf("Yutong", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "YUTONG"
                              : displayName.IndexOf("Volvo", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "VOLVO"
                              : "KENYA";
            var matModAccent = isMarcopoloDDHero
                ? GetMat("CoachBayCharcoal", new Color(0.18f, 0.21f, 0.26f), 0.80f, 0.34f)
                : (isCoach
                    ? GetMat("CoachBayPearlWhite", new Color(0.90f, 0.91f, 0.93f), 0.78f, 0.16f)
                    : GetMat("IsuzuDoorBlue", Palette.Hex("#1A5296"), 0.65f, 0.15f));

            KenyaVehicleFeaturesBuilder.BuildFullRealisticCabCockpit(
                root, body, cockpitRig,
                driverX: 0.42f, halfW: halfW, halfL: halfL,
                isCoach: isCoach, isPoliceLC79: false,
                brandName: brandBadge, plateNum: plateNum,
                matInterior: matInterior, matBlack: matBlack, matChrome: matChrome,
                matBodyAccent: matModAccent, matClearGlass: matClearGlass,
                out Transform steerPivot, out TextMeshPro modSpeedTmp, out TextMeshPro modStatusTmp,
                buildOuterPillars: true);

            ctrl.steeringWheelVisual = steerPivot;
            ctrl.steeringWheelSpinAxis = Vector3.up;

            // BOTH Working Live Left & Right Side Mirrors positioned cleanly beside the cab A-pillars!
            var modMirL = BuildLiveSideMirrorHousing(cockpitRig, "ModMirrorL",
                new Vector3(-halfW * 0.62f, 0.26f, 0.34f),
                new Vector3(-halfW * 0.80f, 0.26f, 0.18f),
                new Vector3(0f, -32f, 0f), new Vector2(0.24f, 0.42f), matBlack, matChrome);
            var modMirR = BuildLiveSideMirrorHousing(cockpitRig, "ModMirrorR",
                new Vector3(halfW * 0.94f, 0.26f, 0.22f),
                new Vector3(halfW * 0.80f, 0.26f, 0.12f),
                new Vector3(0f, 26f, 0f), new Vector2(0.24f, 0.42f), matBlack, matChrome);

            var camL = new GameObject("ModMirrorCamL").transform;
            camL.SetParent(root.transform, false);
            camL.localPosition = new Vector3(-halfW - 0.26f, cabEyeY - 0.04f, halfL - 0.20f);
            camL.localRotation = Quaternion.Euler(4f, 173f, 0f);
            var camR = new GameObject("ModMirrorCamR").transform;
            camR.SetParent(root.transform, false);
            camR.localPosition = new Vector3(halfW + 0.26f, cabEyeY - 0.04f, halfL - 0.20f);
            camR.localRotation = Quaternion.Euler(4f, 187f, 0f);

            var mirrors = root.AddComponent<KenyaVehicleMirrors>();
            mirrors.leftMirrorSurfaces = new[] { modMirL };
            mirrors.rightMirrorSurfaces = new[] { modMirR };
            mirrors.leftMirrorCameraAnchor = camL;
            mirrors.rightMirrorCameraAnchor = camR;
            mirrors.dashSpeedText = modSpeedTmp;
            mirrors.dashStatusText = modStatusTmp;
            mirrors.cockpitOnlyRig = cockpitRig.gameObject;
            cockpitRig.gameObject.SetActive(false);

            var cockpitCam = new GameObject("CockpitCameraAnchor").transform;
            cockpitCam.SetParent(root.transform, false);
            cockpitCam.localPosition = new Vector3(0.42f, cabEyeY, camZ);
            cockpitCam.localRotation = Quaternion.Euler(8.5f, 0f, 0f);
            ctrl.cockpitCameraAnchor = cockpitCam;

            var dashCam = new GameObject("DashcamAnchor").transform;
            dashCam.SetParent(root.transform, false);
            dashCam.localPosition = new Vector3(0f, cabEyeY - 0.18f, halfL + 0.20f);
            ctrl.bumperCameraAnchor = dashCam;

            var axleCam = new GameObject("AxleCameraAnchor").transform;
            axleCam.SetParent(root.transform, false);
            axleCam.localPosition = new Vector3(-halfW - 0.85f, 0.95f, halfL * 0.25f);
            axleCam.localRotation = Quaternion.Euler(4f, 14f, 0f);
            ctrl.axleCameraAnchor = axleCam;

            // Bind real articulated Blender wheels (Wheel_FL/FR/ML/MR/RL/RR) directly to WheelColliders
            // AND bind Coach_PassengerDoor_Pivot directly to [O] door animation!
            var blenderWheels = new List<Transform>();
            Transform blenderCoachDoor = null;
            if (isOwnedBlenderHero)
            {
                if (PrefabUtility.IsPartOfPrefabInstance(inst))
                    PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

                foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.StartsWith("Wheel_") && !t.name.EndsWith("_Steer_Pivot") && !t.name.EndsWith("_Rim") && t.GetComponent<Renderer>() != null)
                        blenderWheels.Add(t);
                    else if (t.name.StartsWith("Coach_PassengerDoor_Pivot"))
                        blenderCoachDoor = t;
                    else if (isMarcopoloDDHero && t.name == "Object_85")
                        blenderCoachDoor = t;
                }

                // Bind BOTH MAN's stock Coach_PassengerDoor_Pivot AND Marcopolo's stock front curb door (Object_85),
                // AND strip the protruding procedural box door from the user's custom Blender ENA Coach so 100% stock bodywork stays clean & flush!
                bool isCustomEnaCoach = assetPath.Contains("ENA_Coach_");
                if (blenderCoachDoor != null || isCustomEnaCoach)
                {
                    var procDoorSys = body.Find("AnimatedPassengerDoorSystem");
                    if (procDoorSys != null)
                    {
                        foreach (string killName in new[] { "DoorEntryWellBack", "CoachEntryStairwell", "DoorGlowStep1", "DoorGlowStep2", "DoorHandrailL", "PassengerDoorLeafPivot" })
                        {
                            var ch = procDoorSys.Find(killName);
                            if (ch != null) Object.DestroyImmediate(ch.gameObject);
                        }
                    }

                    var doorComp = root.GetComponent<KenyaVehicleDoorAndWipers>();
                    if (doorComp != null && blenderCoachDoor != null)
                    {
                        var doorAnimRoot = new GameObject("BlenderCoachDoorAnimPivot").transform;
                        doorAnimRoot.SetParent(body, false);
                        doorAnimRoot.position = blenderCoachDoor.position;
                        doorAnimRoot.rotation = body.rotation;
                        blenderCoachDoor.SetParent(doorAnimRoot, true);

                        doorComp.passengerDoorPivot = doorAnimRoot;
                        doorComp.doorClosedLocalPos = doorAnimRoot.localPosition;
                        if (isMarcopoloDDHero)
                        {
                            // Marcopolo stock curb plug door (Object_85) slides cleanly outward & forward along the body!
                            doorComp.doorOpenLocalPos = doorAnimRoot.localPosition + new Vector3(-0.26f, 0f, 0.72f);
                            doorComp.doorClosedLocalEuler = Vector3.zero;
                            doorComp.doorOpenLocalEuler = new Vector3(0f, -8f, 0f);
                        }
                        else
                        {
                            doorComp.doorOpenLocalPos = doorAnimRoot.localPosition + new Vector3(-0.18f, 0f, 0.14f);
                            doorComp.doorClosedLocalEuler = Vector3.zero;
                            doorComp.doorOpenLocalEuler = new Vector3(0f, -72f, 0f);
                        }
                        doorComp.stairLightRenderers = null;
                        if (doorComp.boardingDoorPoint != null)
                            doorComp.boardingDoorPoint.localPosition = new Vector3(-1.42f, 0.45f, 5.25f);
                    }
                    else if (doorComp != null && isCustomEnaCoach)
                    {
                        doorComp.passengerDoorPivot = null;
                        doorComp.stairLightRenderers = null;
                        if (doorComp.boardingDoorPoint != null)
                            doorComp.boardingDoorPoint.localPosition = new Vector3(-1.42f, 0.45f, 4.95f);
                    }
                }
            }

            if (isOwnedBlenderHero && blenderWheels.Count >= 4)
            {
                var wcRoot = new GameObject("WheelColliders").transform;
                wcRoot.SetParent(root.transform, false);
                var wVisRoot = new GameObject("WheelVisuals").transform;
                wVisRoot.SetParent(root.transform, false);

                var wheelEntries = new List<KenyaStreetVehicle.WheelEntry>();
                foreach (var bw in blenderWheels)
                {
                    var r = bw.GetComponent<Renderer>();
                    Vector3 centerW = r != null ? r.bounds.center : bw.position;
                    float rad = r != null ? Mathf.Clamp(r.bounds.extents.y, 0.36f, 0.58f) : (isCoach ? 0.52f : 0.48f);
                    Vector3 localPos = root.transform.InverseTransformPoint(centerW);
                    bool isSteer = bw.name.Contains("_FL") || bw.name.Contains("_FR");
                    bool isDrive = !isSteer;

                    var wcGo = new GameObject($"WC_{bw.name}");
                    wcGo.transform.SetParent(wcRoot, false);
                    wcGo.transform.localPosition = new Vector3(localPos.x, rad + 0.12f, localPos.z);
                    var wc = wcGo.AddComponent<WheelCollider>();
                    wc.radius = rad;
                    wc.suspensionDistance = 0.24f;
                    wc.mass = 60f;
                    float perWheelSpring = isCoach
                        ? Mathf.Max(68000f, (massKg * 9.81f / Mathf.Max(4, blenderWheels.Count)) / 0.11f)
                        : 48000f;
                    var spr = wc.suspensionSpring;
                    spr.spring = perWheelSpring;
                    spr.damper = perWheelSpring * 0.115f;
                    spr.targetPosition = 0.50f;
                    wc.suspensionSpring = spr;
                    var fwdF = wc.forwardFriction; fwdF.stiffness = 1.65f; wc.forwardFriction = fwdF;
                    var sideF = wc.sidewaysFriction; sideF.stiffness = isCoach ? 1.65f : 1.85f; wc.sidewaysFriction = sideF;

                    // Wrap Blender wheel inside an axle-centered identity pivot so WheelCollider.GetWorldPose rolls & steers cleanly!
                    var pivot = new GameObject($"Visual_{bw.name}").transform;
                    pivot.SetParent(wVisRoot, false);
                    pivot.position = centerW;
                    pivot.rotation = root.transform.rotation;
                    bw.SetParent(pivot, true);

                    wheelEntries.Add(new KenyaStreetVehicle.WheelEntry
                    {
                        collider = wc,
                        visualMesh = pivot,
                        isSteer = isSteer,
                        isDrive = isDrive,
                        isLeft = bw.name.Contains("_FL") || bw.name.Contains("_RL") || bw.name.Contains("_ML")
                    });
                }
                ctrl.wheels = wheelEntries.ToArray();
                return ctrl;
            }

            // Tuned WheelColliders: for converted ETS2 .scs mods with ETS2_LOC_wheel_* locators, snap real spinning PBR
            // bus/truck wheels to the EXACT ETS2 axle coordinates & keep WheelVisuals visible!
            float[] axleZs;
            bool[] steerFlags;
            bool[] driveFlags;
            float wheelHalfTrack = halfW * 0.88f;
            float wheelRad = isCoach ? 0.50f : 0.46f;
            if (hasEts2WheelLocs)
            {
                var frontZs = new List<float>();
                var rearZs = new List<float>();
                float sumAbsX = 0f;
                for (int w = 0; w < ets2WheelLocs.Count; w++)
                {
                    Vector3 lp = root.transform.InverseTransformPoint(ets2WheelLocs[w].position);
                    sumAbsX += Mathf.Abs(lp.x);
                    if (ets2WheelLocs[w].name.Contains("wheel_f") || lp.z > 0f) frontZs.Add(lp.z);
                    else rearZs.Add(lp.z);
                }
                wheelHalfTrack = Mathf.Clamp(sumAbsX / ets2WheelLocs.Count, 0.78f, halfW * 0.96f);
                wheelRad = ets2WheelRadius;
                float fz = frontZs.Count > 0 ? AverageList(frontZs) : halfL * 0.55f;
                float rz = rearZs.Count > 0 ? AverageList(rearZs) : -halfL * 0.45f;
                axleZs = new[] { fz, rz };
                steerFlags = new[] { true, false };
                driveFlags = new[] { false, true };
            }
            else
            {
                axleZs = isCoach
                    ? new[] { halfL * 0.62f, -halfL * 0.36f, -halfL * 0.56f }
                    : new[] { halfL * 0.64f, -halfL * 0.42f, -halfL * 0.66f };
                steerFlags = new[] { true, false, false };
                driveFlags = new[] { false, true, true };
            }
            var entries = BuildWheelColliderSet(root.transform, axleZs, steerFlags, driveFlags, wheelHalfTrack, wheelRad, 0.22f, matTire, matRim);
            // Hide fallback cylinder wheels ONLY for Sketchfab GLBs that already bake static wheels into the mesh!
            if (!hasEts2WheelLocs)
            {
                var wVisRoot = root.transform.Find("WheelVisuals");
                if (wVisRoot != null) wVisRoot.gameObject.SetActive(false);
            }
            ctrl.wheels = entries;
            return ctrl;
        }

        private static float AverageList(List<float> vals)
        {
            if (vals == null || vals.Count == 0) return 0f;
            float s = 0f;
            for (int i = 0; i < vals.Count; i++) s += vals[i];
            return s / vals.Count;
        }

        private static Bounds MeasureRenderers(Transform root)
        {
            Bounds b = new Bounds(root.position, Vector3.one);
            bool has = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.gameObject.activeInHierarchy) continue;
                string rn = r.name.ToLowerInvariant();
                if (rn.Contains("shadow") || rn == "plane") continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        private static KenyaStreetVehicle BuildIsuzuFrr(Transform parent, Vector3 spawnPos)
        {
            var root = new GameObject("EPH_Isuzu_FRR90");
            root.transform.SetParent(parent, false);
            root.transform.position = spawnPos;

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 7600f;
#if UNITY_6000_0_OR_NEWER
            rb.linearDamping = 0.03f;
            rb.angularDamping = 0.35f;
#else
            rb.drag = 0.03f;
            rb.angularDrag = 0.35f;
#endif

            var ctrl = root.AddComponent<KenyaStreetVehicle>();
            ctrl.displayName = "EPH Isuzu FRR 90 (6W)";
            ctrl.plateNumber = "KDL 409G";
            ctrl.isCoach = false;
            ctrl.motorTorque = 3100f;
            ctrl.brakeTorque = 34000f;
            ctrl.handbrakeTorque = 65000f;
            ctrl.maxSpeedKmh = 96f;
            ctrl.centerOfMassOffset = new Vector3(0f, -0.55f, 0.1f);

            var chassisCol = root.AddComponent<BoxCollider>();
            chassisCol.center = new Vector3(0f, 1.85f, 0f);
            chassisCol.size = new Vector3(2.42f, 2.55f, 8.65f);

            var matNavy = GetMat("IsuzuCabNavyGloss", Palette.IsuzuCabNavy, 0.76f, 0.22f);
            var matCargo = GetMat("IsuzuCargoMabati", Palette.IsuzuCargoSilver, 0.48f, 0.38f, null, texMabatiAlb, texMabatiNrm, new Vector2(5f, 2f), 1.2f);
            var matGold = GetMat("IsuzuStripeGold", Palette.IsuzuStripeGold, 0.65f, 0.35f);
            var matBullbar = GetMat("BullbarSteel", Palette.BullbarSteel, 0.6f, 0.8f);
            var matWhite = GetMat("EnaBodyPearlGloss", Palette.EnaBodyWhite, 0.72f, 0.08f);
            var matChrome = GetMat("EnaChrome", Palette.EnaChrome, 0.96f, 0.94f);
            var matGlass = GetMat("EnaGlassDark", Palette.EnaGlassDark, 0.96f, 0.30f);
            var matHead = GetMat("HeadlightWarm", Palette.HeadlightWarm, 0.85f, 0f, Palette.HeadlightWarm * 1.4f);
            var matTail = GetMat("TaillightRed", Palette.TaillightRed, 0.7f, 0f, Palette.TaillightRed * 1.2f);
            var matIndicator = GetMat("IndicatorAmber", Palette.UiAccentAmber, 0.7f, 0f, Color.black);
            var matPlate = GetMat("PlateYellow", Palette.PlateYellow, 0.45f);
            var matInterior = GetMat("CabInterior", Palette.CabInterior, 0.28f);
            var matDashGlow = GetMat("DashGaugeGlow", Palette.UiAccentGreen, 0.5f, 0f, Palette.UiAccentGreen * 1.8f);
            var matTire = GetMat("TireRubberPBR", Color.white, 0.22f, 0f, null, texTireAlb, texTireNrm, new Vector2(1f, 3f), 1.3f);
            var matRim = GetMat("WheelRimAlcoa", Palette.WheelRimAlloy, 0.92f, 0.92f);

            var body = new GameObject("VisualBodyRoot").transform;
            body.SetParent(root.transform, false);

            CreateBox("ChassisFrame", body, new Vector3(0f, 0.82f, -0.2f), new Vector3(1.2f, 0.28f, 8.1f), matBullbar, false);
            CreateCustomMesh("SculptedForwardCab", body, Vector3.zero, Quaternion.identity, Vector3.one, KenyaSculptedMeshFactory.IsuzuCabMesh, matNavy, false);
            CreateBox("RoofFairing", body, new Vector3(0f, 3.06f, 2.75f), new Vector3(2.10f, 0.46f, 1.55f), matWhite, false);
            var matClearWindshield = GetTransparentGlassMat("EnaPanoramicWindshield", Palette.WithAlpha(Palette.EnaGlassDark, 0.22f));
            var ws = CreateBox("CabWindshield", body, new Vector3(0f, 2.22f, 4.10f), new Vector3(1.98f, 0.88f, 0.05f), matClearWindshield, false);
            ws.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            CreateBox("CabSideGlassL", body, new Vector3(-1.14f, 2.15f, 3.05f), new Vector3(0.04f, 0.80f, 1.38f), matClearWindshield, false);
            CreateBox("CabSideGlassR", body, new Vector3(1.14f, 2.15f, 3.05f), new Vector3(0.04f, 0.80f, 1.38f), matClearWindshield, false);
            CreateBox("CabGrille", body, new Vector3(0f, 1.42f, 4.24f), new Vector3(1.62f, 0.48f, 0.08f), matChrome, false);

            CreateBox("BullbarBase", body, new Vector3(0f, 0.92f, 4.44f), new Vector3(2.34f, 0.28f, 0.24f), matBullbar, false);
            CreateBox("BullbarTop", body, new Vector3(0f, 1.56f, 4.46f), new Vector3(2.12f, 0.10f, 0.10f), matBullbar, false);
            CreateBox("BullbarPostL", body, new Vector3(-0.72f, 1.24f, 4.46f), new Vector3(0.10f, 0.68f, 0.10f), matBullbar, false);
            CreateBox("BullbarPostR", body, new Vector3(0.72f, 1.24f, 4.46f), new Vector3(0.10f, 0.68f, 0.10f), matBullbar, false);
            CreateCylinder("AirSnorkel", body, new Vector3(-1.20f, 2.25f, 2.05f), new Vector3(0.16f, 1.15f, 0.16f), matBullbar);

            CreateBox("CargoBoxMain", body, new Vector3(0f, 2.18f, -1.25f), new Vector3(2.42f, 2.48f, 5.95f), matCargo, false);
            CreateBox("CargoGoldStripe", body, new Vector3(0f, 1.35f, -1.25f), new Vector3(2.46f, 0.28f, 5.98f), matGold, false);
            CreateWorldSignText("CargoSignL", body, "EPH LOGISTICS  •  ISUZU FRR 90", new Vector3(-1.24f, 2.28f, -1.25f), new Vector2(5.4f, 0.72f), 3.4f, Palette.IsuzuCabNavy, Quaternion.Euler(0f, 90f, 0f));
            CreateWorldSignText("CargoSignR", body, "EPH LOGISTICS  •  ISUZU FRR 90", new Vector3(1.24f, 2.28f, -1.25f), new Vector2(5.4f, 0.72f), 3.4f, Palette.IsuzuCabNavy, Quaternion.Euler(0f, -90f, 0f));

            CreateBox("FrontPlate", body, new Vector3(0f, 0.74f, 4.58f), new Vector3(0.66f, 0.18f, 0.05f), matPlate, false);
            var headL = CreateBox("HeadL", body, new Vector3(-0.88f, 1.06f, 4.26f), new Vector3(0.36f, 0.22f, 0.08f), matHead, false);
            var headR = CreateBox("HeadR", body, new Vector3(0.88f, 1.06f, 4.26f), new Vector3(0.36f, 0.22f, 0.08f), matHead, false);
            var indFL = CreateBox("IndFrontL", body, new Vector3(-1.08f, 1.06f, 4.22f), new Vector3(0.14f, 0.20f, 0.10f), matIndicator, false);
            var indFR = CreateBox("IndFrontR", body, new Vector3(1.08f, 1.06f, 4.22f), new Vector3(0.14f, 0.20f, 0.10f), matIndicator, false);

            var spotL = CreateHeadlightSpot(root.transform, "HeadlightBeamL", new Vector3(-0.88f, 1.06f, 4.50f));
            var spotR = CreateHeadlightSpot(root.transform, "HeadlightBeamR", new Vector3(0.88f, 1.06f, 4.50f));
            ctrl.headlightSpots = new[] { spotL, spotR };
            ctrl.headlightRenderers = new[] { headL.GetComponent<Renderer>(), headR.GetComponent<Renderer>() };

            var tailL = CreateBox("TailL", body, new Vector3(-0.96f, 0.96f, -4.25f), new Vector3(0.38f, 0.20f, 0.08f), matTail, false);
            var tailR = CreateBox("TailR", body, new Vector3(0.96f, 0.96f, -4.25f), new Vector3(0.38f, 0.20f, 0.08f), matTail, false);
            var indRL = CreateBox("IndRearL", body, new Vector3(-0.96f, 0.72f, -4.25f), new Vector3(0.28f, 0.14f, 0.08f), matIndicator, false);
            var indRR = CreateBox("IndRearR", body, new Vector3(0.96f, 0.72f, -4.25f), new Vector3(0.28f, 0.14f, 0.08f), matIndicator, false);
            ctrl.brakeLightRenderers = new[] { tailL.GetComponent<Renderer>(), tailR.GetComponent<Renderer>() };
            ctrl.leftIndicatorRenderers = new[] { indFL.GetComponent<Renderer>(), indRL.GetComponent<Renderer>() };
            ctrl.rightIndicatorRenderers = new[] { indFR.GetComponent<Renderer>(), indRR.GetComponent<Renderer>() };

            var matBlack = GetMat("EnaStripeBlackGloss", Palette.EnaStripeBlack, 0.75f, 0.12f);
            CreateBox("RhdDash", body, new Vector3(0f, 1.72f, 3.74f), new Vector3(2.06f, 0.42f, 0.62f), matInterior, false);
            CreateBox("DashHood", body, new Vector3(0.56f, 1.98f, 3.68f), new Vector3(0.62f, 0.22f, 0.34f), matBlack, false);
            CreateBox("DashCluster", body, new Vector3(0.56f, 1.96f, 3.50f), new Vector3(0.50f, 0.15f, 0.03f), matBlack, false);
            var isuzuSpeedTmp = CreateWorldSignText("IsuzuDashSpeed", body, "00 km/h | G:N", new Vector3(0.56f, 1.99f, 3.47f), new Vector2(0.46f, 0.08f), 0.42f, Palette.UiAccentGreen, Quaternion.identity, noWrap: true);
            var isuzuStatusTmp = CreateWorldSignText("IsuzuDashStatus", body, "EPH FRR 90\nKENYA GPS", new Vector3(0.56f, 1.92f, 3.47f), new Vector2(0.46f, 0.08f), 0.28f, Palette.UiAccentAmber, Quaternion.identity, noWrap: false);

            var steerPivot = new GameObject("SteeringWheelPivot").transform;
            steerPivot.SetParent(body, false);
            steerPivot.localPosition = new Vector3(0.56f, 1.82f, 3.32f);
            steerPivot.localRotation = Quaternion.Euler(64f, 0f, 0f);
            // Realistic hollow 3-spoke truck steering wheel visibly rotating with A/D
            for (int seg = 0; seg < 12; seg++)
            {
                float a = seg * 30f * Mathf.Deg2Rad;
                var rimSeg = CreateBox($"SteerRim_{seg}", steerPivot, new Vector3(Mathf.Cos(a) * 0.21f, 0f, Mathf.Sin(a) * 0.21f), new Vector3(0.036f, 0.036f, 0.12f), matBlack, false);
                rimSeg.transform.localRotation = Quaternion.Euler(0f, -seg * 30f, 0f);
            }
            CreateCylinder("SteerCenterHub", steerPivot, Vector3.zero, new Vector3(0.14f, 0.035f, 0.14f), matBlack);
            CreateBox("SteerSpokeH", steerPivot, Vector3.zero, new Vector3(0.40f, 0.028f, 0.04f), matChrome, false);
            CreateBox("SteerSpokeV", steerPivot, new Vector3(0f, 0f, -0.10f), new Vector3(0.04f, 0.028f, 0.20f), matChrome, false);
            ctrl.steeringWheelVisual = steerPivot;
            ctrl.steeringWheelSpinAxis = Vector3.up;

            // Working Live Left & Right Side Mirrors on Isuzu FRR 90 (clearly visible when pressing C!)
            var isuzuMirrorL = BuildLiveSideMirrorHousing(body, "IsuzuMirrorL", new Vector3(-1.34f, 2.18f, 4.42f), new Vector3(-1.14f, 2.26f, 4.10f), new Vector3(0f, 26f, 0f), new Vector2(0.24f, 0.46f), matBlack, matChrome);
            var isuzuMirrorR = BuildLiveSideMirrorHousing(body, "IsuzuMirrorR", new Vector3(1.36f, 2.18f, 4.18f), new Vector3(1.14f, 2.26f, 4.08f), new Vector3(0f, -24f, 0f), new Vector2(0.24f, 0.46f), matBlack, matChrome);
            var isuzuCamL = new GameObject("IsuzuMirrorCamL").transform;
            isuzuCamL.SetParent(root.transform, false);
            isuzuCamL.localPosition = new Vector3(-1.38f, 2.18f, 4.20f);
            isuzuCamL.localRotation = Quaternion.Euler(4f, 173f, 0f);
            var isuzuCamR = new GameObject("IsuzuMirrorCamR").transform;
            isuzuCamR.SetParent(root.transform, false);
            isuzuCamR.localPosition = new Vector3(1.38f, 2.18f, 4.00f);
            isuzuCamR.localRotation = Quaternion.Euler(4f, 187f, 0f);
            var isuzuMirrors = root.AddComponent<KenyaVehicleMirrors>();
            isuzuMirrors.leftMirrorSurfaces = new[] { isuzuMirrorL };
            isuzuMirrors.rightMirrorSurfaces = new[] { isuzuMirrorR };
            isuzuMirrors.leftMirrorCameraAnchor = isuzuCamL;
            isuzuMirrors.rightMirrorCameraAnchor = isuzuCamR;
            isuzuMirrors.dashSpeedText = isuzuSpeedTmp;
            isuzuMirrors.dashStatusText = isuzuStatusTmp;

            var cockpitCam = new GameObject("CockpitCameraAnchor").transform;
            cockpitCam.SetParent(root.transform, false);
            cockpitCam.localPosition = new Vector3(0.56f, 2.24f, 2.86f);
            cockpitCam.localRotation = Quaternion.Euler(9.5f, 0f, 0f);
            ctrl.cockpitCameraAnchor = cockpitCam;

            var dashCam = new GameObject("DashcamAnchor").transform;
            dashCam.SetParent(root.transform, false);
            dashCam.localPosition = new Vector3(0f, 1.92f, 4.48f);
            ctrl.bumperCameraAnchor = dashCam;

            var axleCam = new GameObject("AxleCameraAnchor").transform;
            axleCam.SetParent(root.transform, false);
            axleCam.localPosition = new Vector3(-2.0f, 0.95f, 1.2f);
            axleCam.localRotation = Quaternion.Euler(4f, 14f, 0f);
            ctrl.axleCameraAnchor = axleCam;

            float[] axleZs = { 2.85f, -1.85f, -2.95f };
            bool[] steerFlags = { true, false, false };
            bool[] driveFlags = { false, true, true };
            ctrl.wheels = BuildWheelColliderSet(root.transform, axleZs, steerFlags, driveFlags, 1.12f, 0.48f, 0.24f, matTire, matRim);
            return ctrl;
        }

        private static Light CreateHeadlightSpot(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(9f, 0f, 0f);
            var spot = go.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = Palette.HeadlightWarm;
            spot.range = 120f;
            spot.spotAngle = 72f;
            spot.innerSpotAngle = 36f;
            spot.intensity = 480f;
            spot.shadows = LightShadows.None;
            spot.enabled = false;
            return spot;
        }

        private static KenyaStreetVehicle.WheelEntry[] BuildWheelColliderSet(
            Transform vehicleRoot, float[] axleZs, bool[] steerFlags, bool[] driveFlags,
            float halfTrack, float radius, float suspension, Material matTire, Material matRim)
        {
            var colParent = new GameObject("WheelColliders").transform;
            colParent.SetParent(vehicleRoot, false);
            var visParent = new GameObject("WheelVisuals").transform;
            visParent.SetParent(vehicleRoot, false);

            var entries = new KenyaStreetVehicle.WheelEntry[axleZs.Length * 2];
            int idx = 0;

            for (int a = 0; a < axleZs.Length; a++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    bool isLeft = side < 0;
                    string tag = $"A{a}_{(isLeft ? "L" : "R")}";

                    var wcGo = new GameObject($"WC_{tag}");
                    wcGo.transform.SetParent(colParent, false);
                    // Exact equilibrium alignment: radius + 50% suspension sag = bottom of tire sits cleanly ON tarmac (zero sinking!)
                    wcGo.transform.localPosition = new Vector3(side * halfTrack, radius + suspension * 0.50f, axleZs[a]);

                    var wc = wcGo.AddComponent<WheelCollider>();
                    wc.radius = radius;
                    wc.suspensionDistance = suspension;
                    wc.mass = 65f;
                    wc.wheelDampingRate = 0.05f;

                    var spring = wc.suspensionSpring;
                    spring.spring = 68000f;
                    spring.damper = 7600f;
                    spring.targetPosition = 0.50f;
                    wc.suspensionSpring = spring;

                    var fwd = wc.forwardFriction;
                    fwd.stiffness = 1.65f;
                    wc.forwardFriction = fwd;

                    var sideFric = wc.sidewaysFriction;
                    sideFric.stiffness = 1.85f;
                    wc.sidewaysFriction = sideFric;

                    var vis = new GameObject($"WV_{tag}").transform;
                    vis.SetParent(visParent, false);
                    vis.localPosition = wcGo.transform.localPosition;

                    var tire = CreateCylinder("Tire", vis, Vector3.zero, new Vector3(radius * 2f, 0.19f, radius * 2f), matTire);
                    tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    var rim = CreateCylinder("Rim", vis, Vector3.zero, new Vector3(radius * 1.18f, 0.205f, radius * 1.18f), matRim);
                    rim.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    var hub = CreateCylinder("HubCap", vis, Vector3.zero, new Vector3(radius * 0.46f, 0.225f, radius * 0.46f), matTire);
                    hub.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

                    entries[idx++] = new KenyaStreetVehicle.WheelEntry
                    {
                        collider = wc,
                        visualMesh = vis,
                        isSteer = steerFlags[a],
                        isDrive = driveFlags[a],
                        isLeft = isLeft
                    };
                }
            }
            return entries;
        }

        private static GameObject CreateCustomMesh(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale, Mesh mesh, Material mat, bool withMeshCollider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (withMeshCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool withCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!withCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static Renderer CreateSphere(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return r;
        }

        private static GameObject CreateCylinder(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static TextMeshPro CreateWorldSignText(string name, Transform parent, string text, Vector3 localPos, Vector2 rectSize, float fontSize, Color color, Quaternion? localRot = null, bool noWrap = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.Euler(0f, 180f, 0f);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.textWrappingMode = noWrap ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
            tmp.rectTransform.sizeDelta = rectSize;
            return tmp;
        }

        /// <summary>
        /// Attaches the complete verified panoramic ETS2 3D coach cockpit (sculpted dashboard, slim glare hood,
        /// live sweeping Speedo/RPM needles, digital Trip Computer LCD, live Nav Controls screen, 7 glowing telltales,
        /// 6 illuminated labeled 3D rocker switches, animated turn/retarder stalks, red AIR BRAKE lever, gear shifter,
        /// sculpted brand steering wheel, flat-parked dual wipers, BOTH symmetrical live side mirrors & unobstructed
        /// panoramic front sightline looking OVER the dash) to any playable coach in KenyaTownStreets.unity!
        /// </summary>
        private static void AttachUnifiedPanoramicEts2Cockpit(
            KenyaStreetVehicle veh, GameObject ets2DashPrefab, string brandBadge, string shortTitle,
            Material matBlack, Material matChrome)
        {
            if (veh == null || ets2DashPrefab == null) return;

            Material matLeather = GetMat("Ets2Coach_Leather", new Color(0.10f, 0.11f, 0.13f), 0.32f, 0.08f);
            Material matSoftDash = GetMat("Ets2Coach_SoftDash", new Color(0.14f, 0.155f, 0.18f), 0.25f, 0.08f);
            Material matLedBase = GetMat("Ets2Coach_Telltale", new Color(0.15f, 0.18f, 0.20f), 0.55f, 0.0f, Color.white * 0.2f);
            Material matWiperRub = GetMat("Ets2Coach_WiperRub", new Color(0.06f, 0.065f, 0.075f), 0.18f, 0.05f);

            var mir = veh.GetComponent<KenyaVehicleMirrors>();
            if (mir == null) mir = veh.gameObject.AddComponent<KenyaVehicleMirrors>();

            // Replace any older overlapping procedural cockpit-only rig cleanly while keeping 100% of exterior bus intact!
            if (mir.cockpitOnlyRig != null)
            {
                Object.DestroyImmediate(mir.cockpitOnlyRig);
                mir.cockpitOnlyRig = null;
            }

            // Measure coach hull forward nose & half-width cleanly in vehicle-local space
            float halfW = 1.30f;
            float frontZ = 7.20f;
            var bc = veh.GetComponent<BoxCollider>();
            if (bc != null)
            {
                halfW = Mathf.Clamp(bc.size.x * 0.5f, 1.18f, 1.38f);
                frontZ = Mathf.Clamp(bc.center.z + bc.size.z * 0.5f, 6.60f, 7.60f);
            }

            float cabY = 2.22f;
            float cabZ = frontZ + 0.34f;
            float driverX = 0.26f;

            var cockpitRig = new GameObject("Ets2PanoramicCockpitRig").transform;
            cockpitRig.SetParent(veh.transform, false);
            cockpitRig.localPosition = new Vector3(0f, cabY, cabZ);

            var cCtrl = veh.GetComponent<KenyaEts2CockpitController>() ?? veh.gameObject.AddComponent<KenyaEts2CockpitController>();
            cCtrl.vehicle = veh;
            cCtrl.doorAndWipers = veh.GetComponent<KenyaVehicleDoorAndWipers>();
            cCtrl.passengerCabin = veh.GetComponent<KenyaBusPassengerCabin>();
            cCtrl.cockpitRigRoot = cockpitRig.gameObject;
            cCtrl.coachShortTitle = shortTitle;

            // 1. Sculpted ETS2 Bus Dashboard GLB positioned low enough for panoramic road view over the gauges!
            Vector3 dashOrigin = new Vector3(driverX, -0.25f, 0.42f);
            var dashInst = (GameObject)PrefabUtility.InstantiatePrefab(ets2DashPrefab);
            dashInst.name = "ETS2_Bus_Dashboard_Model";
            dashInst.transform.SetParent(cockpitRig, false);
            dashInst.transform.localPosition = dashOrigin;
            dashInst.transform.localRotation = Quaternion.identity;
            dashInst.transform.localScale = Vector3.one;
            if (PrefabUtility.IsPartOfPrefabInstance(dashInst))
                PrefabUtility.UnpackPrefabInstance(dashInst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var col in dashInst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);

            Transform dashClusterScreen = null;
            Transform dashNavScreen = null;
            Transform airBrakeKnob = null;
            var rockers = new Transform[6];
            var leds = new Renderer[6];

            foreach (var t in dashInst.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n == "SpeedNeedlePivot") cCtrl.speedNeedlePivot = t;
                else if (n == "RpmNeedlePivot") cCtrl.rpmNeedlePivot = t;
                else if (n == "DashClusterScreen") dashClusterScreen = t;
                else if (n == "DashNavScreen") dashNavScreen = t;
                else if (n == "CenterConsoleWing")
                {
                    t.localScale = new Vector3(1.0f, 0.65f, 0.80f);
                    t.localPosition += new Vector3(0f, -0.055f, 0.14f);
                }
                else if (n == "ClusterGlareHood")
                {
                    t.localScale = new Vector3(1.0f, 0.65f, 0.85f);
                    t.localPosition += new Vector3(0f, -0.025f, 0f);
                }
                else if (n == "StalkIndicatorL") cCtrl.indicatorStalkPivot = t;
                else if (n == "StalkRetarderR") cCtrl.retarderStalkPivot = t;
                else if (n == "AirBrakeLever") cCtrl.airBrakeLeverPivot = t;
                else if (n == "AirBrakeKnobRed") airBrakeKnob = t;
                else if (n.StartsWith("RockerSw_") && int.TryParse(n.Substring(9), out int si) && si >= 0 && si < 6)
                    rockers[si] = t;
                else if (n.StartsWith("RockerLED_") && int.TryParse(n.Substring(10), out int li) && li >= 0 && li < 6)
                    leds[li] = t.GetComponent<Renderer>();
            }
            if (cCtrl.airBrakeLeverPivot != null && airBrakeKnob != null)
                airBrakeKnob.SetParent(cCtrl.airBrakeLeverPivot, true);

            cCtrl.rockerSwitches = rockers;
            cCtrl.rockerLeds = leds;

            string[] swLabels = { "LIGHT\n[L]", "HAZ\n[Z]", "WIPER\n[K]", "CABIN\n[I]", "DOOR\n[O]", "RET\n[J]" };
            for (int i = 0; i < 6; i++)
            {
                if (rockers[i] == null) continue;
                Vector3 swPos = cockpitRig.InverseTransformPoint(rockers[i].position);
                CreateWorldSignText($"SwLabel_{i}", cockpitRig, swLabels[i],
                    new Vector3(swPos.x, swPos.y - 0.040f, swPos.z - 0.036f),
                    new Vector2(0.075f, 0.046f), 0.135f, new Color(1f, 0.98f, 0.90f), Quaternion.Euler(14f, 18f, 0f), noWrap: false);
            }
            if (cCtrl.airBrakeLeverPivot != null)
            {
                Vector3 abPos = cockpitRig.InverseTransformPoint(cCtrl.airBrakeLeverPivot.position);
                CreateWorldSignText("AirBrakeLabel", cockpitRig, "AIR BRAKE\n[P]",
                    new Vector3(abPos.x, abPos.y - 0.105f, abPos.z - 0.090f),
                    new Vector2(0.18f, 0.058f), 0.135f, new Color(1f, 0.40f, 0.35f), Quaternion.Euler(14f, -14f, 0f), noWrap: false);
            }

            // Full-width wrap-around cab deck placed cleanly BEHIND gauges & BELOW switches (zero clipping!)
            CreateBox("DashDeckWide", cockpitRig, new Vector3(0f, -0.34f, 0.96f), new Vector3(2.42f, 0.10f, 0.34f), matSoftDash, false);
            CreateBox("DashLowerWide", cockpitRig, new Vector3(0f, -0.62f, 0.66f), new Vector3(2.40f, 0.42f, 0.56f), matLeather, false);
            CreateBox("DashChromeAccent", cockpitRig, new Vector3(0f, -0.415f, 0.38f), new Vector3(2.26f, 0.014f, 0.022f), matChrome, false);

            // 2. Live Digital Trip Computer LCD mounted FLUSH on DashClusterScreen
            Transform clusterHost = dashClusterScreen != null ? dashClusterScreen : cockpitRig;
            Vector3 lcdLocalPos = dashClusterScreen != null
                ? new Vector3(0f, -0.052f, -0.012f)
                : new Vector3(driverX, -0.26f, 0.62f);
            cCtrl.tripComputerText = CreateWorldSignText("TripComputerLCD", clusterHost, "000 km/h  N\nAIR 8.4 BAR | FUEL 88%\nRET 0 | CC OFF",
                lcdLocalPos, new Vector2(0.165f, 0.088f), 0.105f, new Color(0.80f, 0.98f, 1f), Quaternion.identity, noWrap: false);

            // 3. Live Center Infotainment / All-Controls Monitor Text mounted FLUSH on DashNavScreen
            Transform navHost = dashNavScreen != null ? dashNavScreen : cockpitRig;
            Vector3 navLocalPos = dashNavScreen != null
                ? new Vector3(0f, 0.0f, -0.010f)
                : new Vector3(driverX - 0.49f, -0.20f, 0.49f);
            Quaternion navLocalRot = dashNavScreen != null ? Quaternion.identity : Quaternion.Euler(0f, 18f, 0f);
            cCtrl.navScreenText = CreateWorldSignText("NavControlsScreenText", navHost, $"{shortTitle}\nREADY",
                navLocalPos, new Vector2(0.28f, 0.21f), 0.145f, Color.white, navLocalRot, noWrap: false);

            // 4. Seven Glowing/Blinking ETS2 Instrument Cluster Telltales mounted FLUSH along top brow of DashClusterScreen
            float ttY = dashClusterScreen != null ? 0.094f : -0.14f;
            float ttZ = dashClusterScreen != null ? -0.012f : 0.62f;
            float ttX0 = dashClusterScreen != null ? 0f : driverX;
            cCtrl.telltaleLeft = MakeCockpitTelltale(clusterHost, "TT_Left", "<", new Vector3(ttX0 - 0.195f, ttY, ttZ), matLedBase);
            cCtrl.telltaleHeadlights = MakeCockpitTelltale(clusterHost, "TT_Light", "LGT", new Vector3(ttX0 - 0.130f, ttY, ttZ), matLedBase);
            cCtrl.telltaleBrake = MakeCockpitTelltale(clusterHost, "TT_Brake", "(P)", new Vector3(ttX0 - 0.065f, ttY, ttZ), matLedBase);
            cCtrl.telltaleHazard = MakeCockpitTelltale(clusterHost, "TT_Hazard", "HAZ", new Vector3(ttX0 + 0.000f, ttY, ttZ), matLedBase);
            cCtrl.telltaleWipers = MakeCockpitTelltale(clusterHost, "TT_Wiper", "WIP", new Vector3(ttX0 + 0.065f, ttY, ttZ), matLedBase);
            cCtrl.telltaleCruise = MakeCockpitTelltale(clusterHost, "TT_Cruise", "CC", new Vector3(ttX0 + 0.130f, ttY, ttZ), matLedBase);
            cCtrl.telltaleRight = MakeCockpitTelltale(clusterHost, "TT_Right", ">", new Vector3(ttX0 + 0.195f, ttY, ttZ), matLedBase);

            // 5. Real Sculpted 32x12 Smooth Leather Brand Steering Wheel framed cleanly above HUD!
            cCtrl.cockpitSteeringWheel = KenyaVehicleFeaturesBuilder.BuildSmoothSteeringWheel(
                cockpitRig,
                new Vector3(driverX, -0.315f, 0.34f),
                tiltPitchDeg: 64f,
                scaleFactor: 0.84f,
                brandLabel: brandBadge,
                matLeather: matLeather,
                matChrome: matChrome,
                matDarkHub: matBlack);
            var badge = cCtrl.cockpitSteeringWheel.Find("WheelBrandBadge");
            if (badge != null && badge.TryGetComponent<TextMeshPro>(out var badgeTmp))
            {
                badge.localPosition = new Vector3(0f, 0.048f, 0f);
                badgeTmp.textWrappingMode = TextWrappingModes.NoWrap;
                badgeTmp.fontSize = 0.082f;
                badgeTmp.color = Color.white;
                badgeTmp.rectTransform.sizeDelta = new Vector2(0.16f, 0.032f);
            }

            // 5b. Sleek 1st-Person Kenyan Captain Hands gripping the steering wheel at 9 & 3 o'clock!
            var handsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/KenyaStreetSim/Resources/RealHumans/Kenya_Cockpit_DriverHands.glb");
            if (handsPrefab != null && cCtrl.cockpitSteeringWheel != null)
            {
                var handsInst = (GameObject)PrefabUtility.InstantiatePrefab(handsPrefab);
                handsInst.name = "CaptainDriverHands";
                handsInst.transform.SetParent(cCtrl.cockpitSteeringWheel, false);
                handsInst.transform.localPosition = Vector3.zero;
                handsInst.transform.localRotation = Quaternion.identity;
                handsInst.transform.localScale = Vector3.one;
                foreach (var hc in handsInst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(hc);
                foreach (var hr in handsInst.GetComponentsInChildren<Renderer>(true)) hr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // 6. Animated Gear Selector Lever on driver's left lower console
            var shifter = new GameObject("GearShiftLever").transform;
            shifter.SetParent(cockpitRig, false);
            shifter.localPosition = new Vector3(driverX - 0.25f, -0.51f, 0.34f);
            shifter.localRotation = Quaternion.Euler(10f, 0f, -5f);
            CreateCylinder("ShiftBoot", shifter, new Vector3(0f, 0.03f, 0f), new Vector3(0.075f, 0.045f, 0.075f), matLeather);
            CreateCylinder("ShiftRod", shifter, new Vector3(0f, 0.11f, 0f), new Vector3(0.014f, 0.10f, 0.014f), matChrome);
            var knob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            knob.name = "ShiftKnob";
            knob.transform.SetParent(shifter, false);
            knob.transform.localPosition = new Vector3(0f, 0.20f, 0f);
            knob.transform.localScale = new Vector3(0.045f, 0.052f, 0.045f);
            Object.DestroyImmediate(knob.GetComponent<Collider>());
            knob.GetComponent<Renderer>().sharedMaterial = matLeather;
            cCtrl.gearShiftLeverPivot = shifter;

            // 7. Wide Panoramic Cab A-Pillars, Roof Header & Driver Sun Visor
            var pilL = CreateBox("CabAPillarL", cockpitRig, new Vector3(-1.26f, 0.36f, 0.72f), new Vector3(0.085f, 1.48f, 0.11f), matLeather, false);
            pilL.transform.localRotation = Quaternion.Euler(-14f, 0f, -3f);
            var pilR = CreateBox("CabAPillarR", cockpitRig, new Vector3(1.26f, 0.36f, 0.72f), new Vector3(0.085f, 1.48f, 0.11f), matLeather, false);
            pilR.transform.localRotation = Quaternion.Euler(-14f, 0f, 3f);
            CreateBox("CabRoofHeader", cockpitRig, new Vector3(0f, 1.04f, 0.42f), new Vector3(2.68f, 0.14f, 0.56f), matSoftDash, false);
            CreateBox("DriverSunVisor", cockpitRig, new Vector3(driverX, 0.94f, 0.26f), new Vector3(0.58f, 0.09f, 0.024f), matLeather, false);

            // 8. Dual Animated 3D Cockpit Wipers parked sleek & flat along lower cowl!
            var wiperRoot = new GameObject("CockpitWindshieldWipers").transform;
            wiperRoot.SetParent(cockpitRig, false);
            wiperRoot.localPosition = new Vector3(0.02f, -0.18f, 0.92f);
            wiperRoot.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            cCtrl.wiperPivotL = BuildCockpitWiperArm(wiperRoot, "CockpitWiperPivotL", new Vector3(-0.46f, 0f, 0f), 0.56f, matWiperRub, matBlack);
            cCtrl.wiperPivotR = BuildCockpitWiperArm(wiperRoot, "CockpitWiperPivotR", new Vector3(0.46f, 0f, 0f), 0.56f, matWiperRub, matBlack);

            // 9. BOTH WORKING LIVE ETS2 LEFT & RIGHT SIDE MIRRORS (sleek outboard ETS2 arms for unobstructed panoramic road view!)
            var mirL = BuildLiveSideMirrorHousing(cockpitRig, "Ets2MirrorL",
                new Vector3(driverX - 1.00f, 0.28f, 0.62f),
                new Vector3(-1.26f, 0.28f, 0.66f),
                new Vector3(0f, -22f, 0f), new Vector2(0.16f, 0.34f), matBlack, matChrome);
            var mirR = BuildLiveSideMirrorHousing(cockpitRig, "Ets2MirrorR",
                new Vector3(driverX + 0.96f, 0.28f, 0.58f),
                new Vector3(1.24f, 0.28f, 0.64f),
                new Vector3(0f, 24f, 0f), new Vector2(0.16f, 0.34f), matBlack, matChrome);

            var camL = new GameObject("Ets2MirrorCamAnchorL").transform;
            camL.SetParent(veh.transform, false);
            camL.localPosition = new Vector3(-(halfW + 0.28f), cabY + 0.22f, frontZ - 0.35f);
            camL.localRotation = Quaternion.Euler(4f, 169f, 0f);

            var camR = new GameObject("Ets2MirrorCamAnchorR").transform;
            camR.SetParent(veh.transform, false);
            camR.localPosition = new Vector3((halfW + 0.28f), cabY + 0.22f, frontZ - 0.35f);
            camR.localRotation = Quaternion.Euler(4f, 191f, 0f);

            // Wire cockpit mirrors cleanly to KenyaVehicleMirrors (only active inside Cockpit view!)
            mir.leftMirrorSurfaces = new[] { mirL };
            mir.rightMirrorSurfaces = new[] { mirR };
            mir.leftMirrorCameraAnchor = camL;
            mir.rightMirrorCameraAnchor = camR;
            mir.cockpitOnlyRig = cockpitRig.gameObject;
            cockpitRig.gameObject.SetActive(false);

            // 10. High-Visibility Panoramic Cockpit Camera Anchor looking cleanly OVER the dashboard!
            if (veh.cockpitCameraAnchor == null)
            {
                var anchor = new GameObject("CockpitCameraAnchor").transform;
                anchor.SetParent(veh.transform, false);
                veh.cockpitCameraAnchor = anchor;
            }
            veh.cockpitCameraAnchor.localPosition = new Vector3(driverX, cabY + 0.24f, cabZ - 0.34f);
            veh.cockpitCameraAnchor.localRotation = Quaternion.Euler(14.5f, 0f, 0f);
        }

        private static Renderer MakeCockpitTelltale(Transform parent, string name, string symbol, Vector3 localPos, Material baseMat)
        {
            var quad = CreateBox(name, parent, localPos, new Vector3(0.046f, 0.024f, 0.006f), baseMat, false);
            CreateWorldSignText(name + "_Txt", quad.transform, symbol,
                new Vector3(0f, 0f, -0.008f), new Vector2(0.048f, 0.026f), 0.115f, Color.white, Quaternion.identity, noWrap: true);
            return quad.GetComponent<Renderer>();
        }

        private static Transform BuildCockpitWiperArm(Transform parent, string name, Vector3 localPos, float bladeLen, Material matRub, Material matBlk)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = localPos;
            pivot.localRotation = Quaternion.Euler(0f, 0f, -82f);
            CreateBox("Arm", pivot, new Vector3(0f, bladeLen * 0.42f, 0f), new Vector3(0.014f, bladeLen * 0.84f, 0.012f), matBlk, false);
            CreateBox("Blade", pivot, new Vector3(0.01f, bladeLen * 0.68f, 0.008f), new Vector3(0.020f, bladeLen * 0.56f, 0.014f), matRub, false);
            return pivot;
        }

        private static void SetBuildSettingsScene(string path)
        {
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };
        }

        /// <summary>
        /// Shared helper used by KenyaRealWorldSceneBuilder to construct the exact same 3 flagship
        /// Kenyan long-distance coaches (Scania MF 1200, MAN Lion's Coach, Marcopolo Paradiso 1800 DD)
        /// with panoramic ETS2 3D cockpits, live side mirrors, doors, wipers & audio, plus lighting/camera!
        /// </summary>
        public static void BuildSharedRealWorldCore(
            Transform fleetParent,
            Vector3 startPos,
            out KenyaStreetVehicle[] builtFleet,
            out GameObject mainCamObj,
            out Light sunLight,
            out Material skyMat,
            out ReflectionProbe skyProbe)
        {
            EnsureFolders();
            LoadGeneratedTextures();
            matCache = new Dictionary<string, Material>();
            urpLitShader = Shader.Find("Universal Render Pipeline/Lit");
            urpParticleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? urpLitShader;

            sunLight = ConfigureLightingAndPostProcessing(out skyMat, out skyProbe);
            mainCamObj = CreateMainCamera();

            var matSharedTire = GetMat("TireRubberPBR", Color.white, 0.22f, 0f, null, texTireAlb, texTireNrm, new Vector2(1f, 3f), 1.3f);
            var matSharedRim = GetMat("WheelRimAlcoa", Palette.WheelRimAlloy, 0.92f, 0.92f);
            var matSharedHead = GetMat("HeadlightWarm", Palette.HeadlightWarm, 0.85f, 0f, Palette.HeadlightWarm * 1.6f);
            var matSharedTail = GetMat("TaillightRed", Palette.TaillightRed, 0.7f, 0f, Palette.TaillightRed * 1.2f);
            var matSharedInd = GetMat("IndicatorAmber", Palette.UiAccentAmber, 0.7f, 0f, Color.black);
            var matSharedPlate = GetMat("PlateYellow", Palette.PlateYellow, 0.45f);
            var matSharedInt = GetMat("CabInterior", Palette.CabInterior, 0.28f);
            var matSharedBlk = GetMat("EnaStripeBlackGloss", Palette.EnaStripeBlack, 0.75f, 0.12f);
            var matSharedChr = GetMat("EnaChrome", Palette.EnaChrome, 0.96f, 0.94f);

            var fleetList = new List<KenyaStreetVehicle>();

            // Coach #1: USER'S CUSTOM BLENDER ENA COACH (Tri-Axle 13.8m Kenyan VIP Coach — hand-modeled in Blender!)
            var customEnaCoach = BuildImportedModVehicle(
                fleetParent, startPos, CustomEnaCoachAssetPath,
                "ENA_Coach_Custom_001_KDP001E", "ENA Coach Custom 001 (KDP 001E)", "KDP 001E",
                isCoach: true, targetLength: 13.8f, massKg: 11800f, motorTorque: 4800f, maxSpeedKmh: 122f,
                extraYawDeg: 0f, matSharedTire, matSharedRim, matSharedHead, matSharedTail, matSharedInd, matSharedPlate, matSharedInt, matSharedBlk, matSharedChr);
            if (customEnaCoach != null)
            {
                customEnaCoach.jobRole = KenyaStreetVehicle.VehicleJobRole.BusPassenger;
                customEnaCoach.antiRollStiffness = 22000f;
                fleetList.Add(customEnaCoach);
            }

            var scaniaMf1200 = BuildEnaCoach(fleetParent, startPos);
            if (scaniaMf1200 != null)
            {
                scaniaMf1200.name = "Scania_MF1200_KDK057M";
                scaniaMf1200.displayName = "Scania MF 1200 (KDK 057M)";
                scaniaMf1200.jobRole = KenyaStreetVehicle.VehicleJobRole.BusPassenger;
                fleetList.Add(scaniaMf1200);
            }

            var manCoach = BuildImportedModVehicle(
                fleetParent, startPos, ManCoachAssetPath,
                "MAN_Lions_Coach_KDM700N", "MAN Lion's Coach (KDM 700N)", "KDM 700N",
                isCoach: true, targetLength: 13.8f, massKg: 11600f, motorTorque: 4500f, maxSpeedKmh: 114f,
                extraYawDeg: 0f, matSharedTire, matSharedRim, matSharedHead, matSharedTail, matSharedInd, matSharedPlate, matSharedInt, matSharedBlk, matSharedChr);
            if (manCoach != null)
            {
                manCoach.jobRole = KenyaStreetVehicle.VehicleJobRole.BusPassenger;
                fleetList.Add(manCoach);
            }

            var marcopoloG8 = BuildImportedModVehicle(
                fleetParent, startPos, OwnedMarcopoloG8AssetPath,
                "Marcopolo_G8_1800DD_KDN800M", "Marcopolo Paradiso 1800 DD (KDN 800M)", "KDN 800M",
                isCoach: true, targetLength: 14.45f, massKg: 14500f, motorTorque: 5600f, maxSpeedKmh: 120f,
                extraYawDeg: 0f, matSharedTire, matSharedRim, matSharedHead, matSharedTail, matSharedInd, matSharedPlate, matSharedInt, matSharedBlk, matSharedChr);
            if (marcopoloG8 != null)
            {
                marcopoloG8.jobRole = KenyaStreetVehicle.VehicleJobRole.BusPassenger;
                marcopoloG8.antiRollStiffness = 26000f;
                fleetList.Add(marcopoloG8);
            }

            var ets2DashPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{MegaPackFolder}/Kenya_ETS2_Bus_Dashboard.glb");
            for (int fi = 0; fi < fleetList.Count; fi++)
            {
                var veh = fleetList[fi];
                if (veh == null) continue;
                if (ets2DashPrefab != null)
                {
                    string vn = veh.name;
                    string brandBadge = vn.StartsWith("ENA_Coach_") ? "ENA COACH"
                                      : vn.StartsWith("Scania_") ? "SCANIA"
                                      : vn.StartsWith("MAN_") ? "MAN" : "MARCOPOLO";
                    string shortTitle = vn.StartsWith("ENA_Coach_") ? "ENA COACH VIP 001"
                                      : vn.StartsWith("Scania_") ? "SCANIA MF 1200"
                                      : vn.StartsWith("MAN_") ? "MAN LION'S COACH" : "MARCOPOLO 1800 DD";
                    AttachUnifiedPanoramicEts2Cockpit(veh, ets2DashPrefab, brandBadge, shortTitle, matSharedBlk, matSharedChr);
                }
                if (veh.GetComponent<KenyaBusPassengerCabin>() == null) veh.gameObject.AddComponent<KenyaBusPassengerCabin>();
                if (veh.GetComponent<KenyaBussidBusCustomizer>() == null) veh.gameObject.AddComponent<KenyaBussidBusCustomizer>();
            }
            for (int fi = 1; fi < fleetList.Count; fi++) fleetList[fi].gameObject.SetActive(false);

            builtFleet = fleetList.ToArray();
        }

        public static void AttachSharedRealWorldAudioAndWeather(GameObject sysRoot, Light sunLight, Material skyMat, ReflectionProbe skyProbe)
        {
            var audioSys = sysRoot.AddComponent<KenyaStreetAudio>();
            audioSys.realCoachEngineClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RealCoachEngineAssetPath);
            audioSys.realTruckEngineClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RealTruckEngineAssetPath);
            audioSys.realLandCruiserEngineClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RealV8EngineAssetPath);
            audioSys.realRainWindowClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RealRainWindowAssetPath);
            audioSys.realPoliceSirenClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RealPoliceSirenAssetPath);
            audioSys.realBusDoorClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RealBusDoorAssetPath);
            audioSys.realCoachHornClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RealCoachHornAssetPath)
                                      ?? AssetDatabase.LoadAssetAtPath<AudioClip>(FallbackCoachHornAssetPath);
            audioSys.realCarHornClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RealCarHornAssetPath);

            var weatherSys = sysRoot.AddComponent<KenyaWeatherSystem>();
            weatherSys.sunLight = sunLight;

            var tod = sysRoot.AddComponent<KenyaTimeOfDay>();
            tod.sunLight = sunLight;
            tod.skyboxMaterial = skyMat;
            tod.daySkyPanoramic = texSkyDay;
            tod.sunsetSkyPanoramic = texSkySunset;
            tod.nightSkyPanoramic = texSkyNight;
            tod.streetPointLights = new Light[0];
            tod.lampGlowRenderers = new Renderer[0];

            var ultraGfx = sysRoot.AddComponent<KenyaUltraGraphicsController>();
            ultraGfx.skyReflectionProbe = skyProbe;
            ultraGfx.contactShadowTexture = texBusContactShadow;
        }

        private static int CountDefaultMaterials()
        {
            int count = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) { count++; continue; }
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || m.name.Contains("Default-Material") || m.name.Contains("Lit (Instance)")) count++;
                }
            }
            return count;
        }
    }
}

using System.Collections.Generic;
using System.IO;
using KenyaStreetSim.RealWorld;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KenyaStreetSim.Editor
{
    /// <summary>
    /// Builds and opens the full playable ETS2-scale Real Republic of Kenya scene (KenyaRealWorld.unity):
    /// - 54 km x 61 km 1:20 OpenStreetMap Kenya world streamed dynamically in 512 m tiles with Floating Origin
    /// - All 23,650 real km of Kenyan highways, Nairobi & Mombasa street grids, 464 towns, 15 major bus terminals,
    ///   8 real highway hotels, 7 KeNHA weighbridges, 164 fuel stations, 38 city landmarks, parks & lakes
    /// - Flagship playable coach fleet (Scania MF 1200, MAN Lion's Coach, Marcopolo Paradiso 1800 DD) with
    ///   panoramic ETS2 3D cockpit, working side mirrors, real diesel/air-brake audio, weather & day/night cycle
    /// - Living Keep-Left Kenyan AI traffic on the real OSM road graph + ETS2 Corner GPS + Full [M] National Map!
    /// Legacy KenyaTownStreets.unity remains untouched.
    /// </summary>
    public static class KenyaRealWorldSceneBuilder
    {
        public const string ScenePath = "Assets/KenyaStreetSim/Scenes/KenyaRealWorld.unity";
        private const string RealMatFolder = "Assets/KenyaStreetSim/Materials/RealWorld";

        [MenuItem("Kenya Street Sim/Real World (ETS2)/Build & Open Drivable Real Kenya ETS2 Scene")]
        public static string BuildDrivableRealKenyaScene()
        {
            if (!Directory.Exists(RealMatFolder))
            {
                Directory.CreateDirectory(RealMatFolder);
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "KenyaRealWorld";

            // 1. Flagship Playable Coaches + Panoramic ETS2 Cockpits + HDR Sky Lighting + Main Camera
            var fleetRoot = new GameObject("PlayerFleet");
            KenyaStreetTownBuilder.BuildSharedRealWorldCore(
                fleetRoot.transform,
                Vector3.zero,
                out var fleet,
                out var mainCamObj,
                out var sunLight,
                out var skyMat,
                out var skyProbe);

            var streetCam = mainCamObj.GetComponent<KenyaStreetCamera>();
            if (streetCam != null && fleet.Length > 0)
            {
                streetCam.SetTarget(fleet[0]);
            }

            // 2. Real Kenya Systems Root: Asset Bank, Floating Origin, 512 m World Streamer, Traffic, Audio/Weather, [M] Map, Drive Controller
            var sysRoot = new GameObject("KenyaRealWorldSystems");
            var assetBank = sysRoot.AddComponent<KenyaRealWorldAssetBank>();
            PopulateAssetBank(assetBank);

            var floatingOrigin = sysRoot.AddComponent<KenyaFloatingOrigin>();
            var tileStreamer = sysRoot.AddComponent<KenyaRealWorldTileStreamer>();
            var trafficMgr = sysRoot.AddComponent<KenyaRealWorldTrafficManager>();
            var nationalMap = sysRoot.AddComponent<KenyaNationalMapUI>();
            nationalMap.StartClosedInDriveMode = true;

            var driveCtrl = sysRoot.AddComponent<KenyaRealWorldDriveController>();
            driveCtrl.fleet = fleet;
            driveCtrl.streetCamera = streetCam;
            driveCtrl.assetBank = assetBank;
            driveCtrl.floatingOrigin = floatingOrigin;
            driveCtrl.tileStreamer = tileStreamer;
            driveCtrl.trafficManager = trafficMgr;
            driveCtrl.nationalMap = nationalMap;

            KenyaStreetTownBuilder.AttachSharedRealWorldAudioAndWeather(sysRoot, sunLight, skyMat, skyProbe);
            sysRoot.AddComponent<KenyaBusMusicPlayer>();

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EnsureSceneInBuildSettings(ScenePath);
            KenyaHdGameViewConfigurator.ApplyFullHdCrispGameView(maximizeOnPlay: false, silent: true);

            string summary = $"[KenyaRealWorld] Built Full Drivable ETS2 Real-Kenya Scene ({ScenePath}) | Fleet={fleet.Length} coaches | Press PLAY to drive real Kenya & press [M] for the Full National Kenya Map!";
            Debug.Log(summary);
            return summary;
        }

        private static void PopulateAssetBank(KenyaRealWorldAssetBank bank)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            var texTarmacAlb   = EnsureCleanAsphaltTexture();
            var texGlassAlb    = EnsureArchitecturalGlassTexture();
            var texTurfAlb     = EnsureKenyanTurfTexture();
            var texPrecastAlb  = EnsurePrecastConcreteTexture();
            var texTarmacNrm = LoadTex("Assets/KenyaStreetSim/Textures/Tarmac_Normal.png");
            var texMurramAlb = LoadTex("Assets/KenyaStreetSim/Textures/Murram_Albedo.png");
            var texMurramNrm = LoadTex("Assets/KenyaStreetSim/Textures/Murram_Normal.png");
            var texCabroAlb  = LoadTex("Assets/KenyaStreetSim/Textures/Cabro_Albedo.png");
            var texCabroNrm  = LoadTex("Assets/KenyaStreetSim/Textures/Cabro_Normal.png");
            var texTerrainNrm = LoadTex("Assets/KenyaStreetSim/Textures/TerrainMicroDetail_Normal.png");
            var texOfficeAlb = LoadTex("Assets/KenyaStreetSim/Textures/Ultra4K/KenyaOfficeFacade_4K_Albedo.png") ?? LoadTex("Assets/KenyaStreetSim/Textures/WindowFacade_Albedo.png");
            var texOfficeNrm = LoadTex("Assets/KenyaStreetSim/Textures/Ultra4K/KenyaOfficeFacade_4K_Normal.png") ?? LoadTex("Assets/KenyaStreetSim/Textures/WindowFacade_Normal.png");
            var texWinAlb    = LoadTex("Assets/KenyaStreetSim/Textures/Ultra4K/WindowFacade_4K_Albedo.png") ?? LoadTex("Assets/KenyaStreetSim/Textures/WindowFacade_Albedo.png");
            var texWinNrm    = LoadTex("Assets/KenyaStreetSim/Textures/Ultra4K/WindowFacade_4K_Normal.png") ?? LoadTex("Assets/KenyaStreetSim/Textures/WindowFacade_Normal.png");
            var texConcAlb   = LoadTex("Assets/KenyaStreetSim/Textures/Ultra4K/StationConcrete_4K_Albedo.png") ?? LoadTex("Assets/KenyaStreetSim/Textures/Plaster_Albedo.png");
            var texConcNrm   = LoadTex("Assets/KenyaStreetSim/Textures/Ultra4K/StationConcrete_4K_Normal.png") ?? LoadTex("Assets/KenyaStreetSim/Textures/Plaster_Normal.png");
            var texPlasterAlb = LoadTex("Assets/KenyaStreetSim/Textures/Plaster_Albedo.png");
            var texPlasterNrm = LoadTex("Assets/KenyaStreetSim/Textures/Plaster_Normal.png");
            var texMabatiAlb  = LoadTex("Assets/KenyaStreetSim/Textures/Mabati_Albedo.png");
            var texMabatiNrm  = LoadTex("Assets/KenyaStreetSim/Textures/Mabati_Normal.png");

            bank.matTarmac          = SaveMat("RW_Tarmac", urpLit, new Color(0.84f, 0.86f, 0.88f), 0.22f, 0f, texTarmacAlb, null, new Vector2(1.0f, 1.0f));
            bank.matMurram          = SaveMat("RW_Murram", urpLit, new Color(0.68f, 0.43f, 0.29f), 0.10f, 0f, texMurramAlb, texMurramNrm, new Vector2(1.5f, 1.5f));
            bank.matCabroSidewalk   = SaveMat("RW_CabroSidewalk", urpLit, new Color(0.76f, 0.75f, 0.72f), 0.18f, 0f, texCabroAlb, texCabroNrm, new Vector2(2.6f, 2.6f));
            bank.matViaductConcrete = SaveMat("RW_ViaductConcrete", urpLit, new Color(0.86f, 0.85f, 0.82f), 0.20f, 0f, texPrecastAlb, texConcNrm, new Vector2(1.6f, 1.6f));
            bank.matWhiteLine       = SaveMat("RW_WhiteLine", urpLit, new Color(0.95f, 0.96f, 0.97f), 0.20f, 0f);
            bank.matYellowLine      = SaveMat("RW_YellowLine", urpLit, new Color(0.94f, 0.72f, 0.12f), 0.22f, 0f);
            bank.matCurb            = SaveMat("RW_Curb", urpLit, new Color(0.82f, 0.81f, 0.78f), 0.18f, 0f, texPrecastAlb, texConcNrm, new Vector2(2f, 2f));
            bank.matTerrain         = SaveMat("RW_Terrain", urpLit, Color.white, 0.06f, 0f, null, texTerrainNrm, new Vector2(24f, 24f));
            bank.matWater           = SaveMat("RW_Water", urpLit, new Color(0.06f, 0.32f, 0.50f), 0.88f, 0.12f);
            bank.matSgrRail         = SaveMat("RW_SgrRail", urpLit, new Color(0.42f, 0.44f, 0.48f), 0.55f, 0.65f);
            bank.matSignGreen       = SaveMat("RW_KeNhaGreen", urpLit, new Color(0.05f, 0.34f, 0.17f), 0.32f, 0.05f);
            bank.matStreetSignBlue  = SaveMat("RW_StreetSignBlue", urpLit, new Color(0.06f, 0.24f, 0.48f), 0.36f, 0.08f);
            bank.matExpresswayCanopy = SaveMat("RW_ExpresswayCanopy", urpLit, new Color(0.05f, 0.19f, 0.44f), 0.50f, 0.20f);
            bank.matSteel           = SaveMat("RW_Steel", urpLit, new Color(0.60f, 0.63f, 0.67f), 0.70f, 0.80f);

            // Photorealistic Nairobi & Kenyan Architectural Palette (Curtain-wall Glass, Sandstone Plaster, Precast Concrete!)
            bank.matSkyscraperGlass   = SaveMat("RW_SkyscraperGlass", urpLit, new Color(0.82f, 0.90f, 0.96f), 0.88f, 0.52f, texGlassAlb, null, new Vector2(1.0f, 1.0f));
            bank.matDarkGlassTower    = SaveMat("RW_DarkGlassTower", urpLit, new Color(0.42f, 0.48f, 0.54f), 0.90f, 0.58f, texGlassAlb, null, new Vector2(1.0f, 1.0f));
            bank.matOfficeFacade      = SaveMat("RW_OfficeFacade", urpLit, new Color(0.88f, 0.87f, 0.84f), 0.32f, 0.06f, texOfficeAlb, texOfficeNrm, new Vector2(1.5f, 3.5f));
            bank.matStationConcrete   = SaveMat("RW_StationConcrete", urpLit, new Color(0.80f, 0.78f, 0.74f), 0.20f, 0f, texPrecastAlb, texConcNrm, new Vector2(1.6f, 1.6f));
            bank.matPlasterWarm       = SaveMat("RW_PlasterWarm", urpLit, new Color(0.82f, 0.73f, 0.59f), 0.16f, 0f, texPlasterAlb, texPlasterNrm, new Vector2(2f, 2f));
            bank.matPlasterCream      = SaveMat("RW_PlasterCream", urpLit, new Color(0.89f, 0.86f, 0.80f), 0.18f, 0f, texPlasterAlb, texPlasterNrm, new Vector2(2f, 2f));
            bank.matPlasterTerracotta = SaveMat("RW_PlasterTerracotta", urpLit, new Color(0.72f, 0.44f, 0.31f), 0.16f, 0f, texPlasterAlb, texPlasterNrm, new Vector2(2f, 2f));
            bank.matMabatiRoof        = SaveMat("RW_Mabati", urpLit, new Color(0.52f, 0.22f, 0.18f), 0.38f, 0.32f, texMabatiAlb, texMabatiNrm, new Vector2(2f, 2f));
            bank.matMabatiBlueGreen   = SaveMat("RW_MabatiBlueGreen", urpLit, new Color(0.18f, 0.34f, 0.39f), 0.40f, 0.36f, texMabatiAlb, texMabatiNrm, new Vector2(2f, 2f));
            bank.matRoofTileRed       = SaveMat("RW_RoofTileRed", urpLit, new Color(0.62f, 0.24f, 0.15f), 0.26f, 0.04f, texMabatiAlb, texMabatiNrm, new Vector2(3f, 3f));
            bank.matDarkMetalTrim     = SaveMat("RW_DarkMetalTrim", urpLit, new Color(0.16f, 0.18f, 0.20f), 0.54f, 0.68f);
            bank.matGlassEmissive     = SaveEmissiveMat("RW_GlassEmissive", urpLit, new Color(0.95f, 0.86f, 0.64f), new Color(1.05f, 0.86f, 0.52f), 0.85f);
            bank.matCanopyAccent      = SaveMat("RW_CanopyAccent", urpLit, new Color(0.08f, 0.40f, 0.22f), 0.38f, 0.10f);
            bank.matCoralStone        = SaveMat("RW_CoralStone", urpLit, new Color(0.80f, 0.74f, 0.63f), 0.14f, 0f, texPlasterAlb, texPlasterNrm, new Vector2(3f, 3f));
            bank.matTusksWhite        = SaveMat("RW_TusksWhite", urpLit, new Color(0.94f, 0.93f, 0.90f), 0.52f, 0.06f);
            bank.matCraneRed          = SaveMat("RW_CraneRed", urpLit, new Color(0.76f, 0.16f, 0.13f), 0.44f, 0.25f);

            // Emissive Streetlights, Traffic Signals, Natural Kikuyu Turf & Ornamental Flowers
            bank.matLampGlowWarm     = SaveEmissiveMat("RW_LampGlowWarm", urpLit, new Color(1.0f, 0.95f, 0.80f), new Color(2.4f, 2.0f, 1.3f), 0.9f);
            bank.matSignalRed        = SaveEmissiveMat("RW_SignalRed", urpLit, new Color(0.95f, 0.14f, 0.10f), new Color(2.6f, 0.2f, 0.12f), 0.85f);
            bank.matSignalAmber      = SaveEmissiveMat("RW_SignalAmber", urpLit, new Color(0.98f, 0.72f, 0.08f), new Color(2.4f, 1.5f, 0.10f), 0.85f);
            bank.matSignalGreen      = SaveEmissiveMat("RW_SignalGreen", urpLit, new Color(0.10f, 0.92f, 0.34f), new Color(0.20f, 2.4f, 0.65f), 0.85f);
            bank.matRoundaboutGrass  = SaveMat("RW_RoundaboutGrass", urpLit, new Color(0.90f, 0.94f, 0.86f), 0.08f, 0f, texTurfAlb, null, new Vector2(2.4f, 2.4f));
            bank.matBlackKerb        = SaveMat("RW_BlackKerb", urpLit, new Color(0.14f, 0.15f, 0.17f), 0.18f, 0f);
            bank.matFlowerMagenta    = SaveMat("RW_FlowerMagenta", urpLit, new Color(0.78f, 0.15f, 0.44f), 0.14f, 0f);
            bank.matFlowerGold       = SaveMat("RW_FlowerGold", urpLit, new Color(0.90f, 0.66f, 0.12f), 0.14f, 0f);
            bank.matKenyanFlagBlack  = SaveMat("RW_FlagBlack", urpLit, new Color(0.08f, 0.08f, 0.09f), 0.22f, 0f);
            bank.matKenyanFlagRed    = SaveMat("RW_FlagRed", urpLit, new Color(0.76f, 0.10f, 0.12f), 0.22f, 0f);
            bank.matKenyanFlagGreen  = SaveMat("RW_FlagGreen", urpLit, new Color(0.06f, 0.44f, 0.18f), 0.22f, 0f);

            // Buildings & Infrastructure GLBs
            bank.prefabBusTerminal        = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaMegaPack/Kenya_BusStation_Depot.glb");
            bank.prefabBusStage           = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaWorldKit/Kenya_BusStage_Terminal.glb");
            bank.prefabHighwayHotel       = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaMegaPack/Kenya_Highway_Hotel_Eatery.glb");
            bank.prefabPetrolStation      = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaWorldKit/Kenya_PetrolStation_Modern.glb");
            bank.prefabPlaza3Story        = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaWorldKit/Kenya_Plaza_3Story.glb");
            bank.prefabShopDuka           = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaWorldKit/Kenya_Shop_Duka_2Story.glb");
            bank.prefabMarketCluster      = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaWorldKit/Kenya_Market_Cluster.glb");
            bank.prefabSchoolCompound     = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaMegaPack/Kenya_School_Compound.glb");
            bank.prefabFootbridge         = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaMegaPack/Kenya_Pedestrian_Footbridge.glb");
            bank.prefabGuardrail          = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaWorldKit/Kenya_Highway_Guardrail.glb");
            bank.prefabRoundaboutMonument = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaWorldKit/Kenya_Roundabout_Monument.glb");

            // Real Kenyan Trees & Natural Ground Props
            bank.treeAcacia      = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaRealTrees/Kenya_Tree_Acacia_Real.glb");
            bank.treeBaobab      = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaRealTrees/Kenya_Tree_Baobab_Real.glb");
            bank.treeJacaranda   = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaRealTrees/Kenya_Tree_Jacaranda_Real.glb");
            bank.treePalm        = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaRealTrees/Kenya_Tree_Palm_Real.glb");
            bank.treePine        = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaRealTrees/Kenya_Tree_Pine_Real.glb");
            bank.treeRainforest  = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaRealTrees/Kenya_Tree_Rainforest_Real.glb");
            bank.propGrassTuft   = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaRealismPack/Kenya_Grass_Tuft_Cluster.glb");
            bank.propRiftBoulder = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaRealismPack/Kenya_Rift_Boulder_Cliff.glb");

            // Wildlife
            bank.wildlifeElephant = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaRealismPack/Kenya_Elephant_Sculpted.glb");
            bank.wildlifeGiraffe  = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaRealismPack/Kenya_Giraffe_Sculpted.glb");
            bank.wildlifeZebra    = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaRealismPack/Kenya_Zebra_Sculpted.glb");

            // Living Kenyan AI Traffic
            var trafficPaths = new[]
            {
                "Assets/KenyaStreetSim/ImportedModels/RealTraffic/Kenya_Matatu_14Seater_PSV.glb",
                "Assets/KenyaStreetSim/ImportedModels/RealTraffic/Kenya_Canter_Commercial_Truck.glb",
                "Assets/KenyaStreetSim/ImportedModels/RealTraffic/Kenya_Probox_Wagon.glb",
                "Assets/KenyaStreetSim/ImportedModels/RealTraffic/Kenya_Hilux_DoubleCab_Pickup.glb",
                "Assets/KenyaStreetSim/ImportedModels/RealTraffic/Kenya_Prado_Highland_SUV.glb",
                "Assets/KenyaStreetSim/ImportedModels/RealTraffic/Kenya_Saloon_Taxi_Sedan.glb",
                "Assets/KenyaStreetSim/ImportedModels/KenyaMegaPack/Kenya_Milk_Tanker_Truck.glb",
                "Assets/KenyaStreetSim/ImportedModels/OwnedFleet/Kenya_SemiTrailer_Transit.glb",
                "Assets/KenyaStreetSim/ImportedModels/OwnedFleet/Savanna_Express_Coach_2026.glb",
            };
            var tList = new List<GameObject>();
            for (int i = 0; i < trafficPaths.Length; i++)
            {
                var g = LoadGo(trafficPaths[i]);
                if (g != null) tList.Add(g);
            }
            bank.highwayTrafficPrefabs = tList.ToArray();
            bank.prefabTukTuk   = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaMegaPack/Kenya_TukTuk_Rickshaw.glb");
            bank.prefabBodaBoda = LoadGo("Assets/KenyaStreetSim/ImportedModels/KenyaMegaPack/Kenya_BodaBoda_Motorbike.glb");

            // 3D Humans
            var peoplePaths = new[]
            {
                "Assets/KenyaStreetSim/ImportedModels/People/Man_Casual.glb",
                "Assets/KenyaStreetSim/ImportedModels/People/Man_Casual2.glb",
                "Assets/KenyaStreetSim/ImportedModels/People/Man_Suit.glb",
                "Assets/KenyaStreetSim/ImportedModels/People/Man_Worker.glb",
                "Assets/KenyaStreetSim/ImportedModels/People/Woman_Casual.glb",
                "Assets/KenyaStreetSim/ImportedModels/People/Woman_Formal.glb",
                "Assets/KenyaStreetSim/ImportedModels/People/Woman_Suit.glb",
                "Assets/KenyaStreetSim/ImportedModels/People/Woman_Worker.glb",
            };
            var pList = new List<GameObject>();
            for (int i = 0; i < peoplePaths.Length; i++)
            {
                var g = LoadGo(peoplePaths[i]);
                if (g != null) pList.Add(g);
            }
            bank.peoplePrefabs = pList.ToArray();
        }

        private static Texture2D LoadTex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        private static GameObject LoadGo(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

        private static Texture2D EnsureCleanAsphaltTexture()
        {
            string texPath = $"{RealMatFolder}/RW_Asphalt_Clean.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (existing != null) return existing;

            const int sz = 256;
            var tex = new Texture2D(sz, sz, TextureFormat.RGB24, true);
            var rng = new System.Random(25407);
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    // Clean ETS2 dark charcoal asphalt with crisp fine stone aggregate & subtle longitudinal tire polish
                    float u = (float)x / sz;
                    float tireTrack = Mathf.Exp(-Mathf.Pow((u - 0.28f) * 9f, 2f)) + Mathf.Exp(-Mathf.Pow((u - 0.72f) * 9f, 2f));
                    float fine = ((float)rng.NextDouble() - 0.5f) * 0.048f;
                    float micro = (Mathf.PerlinNoise(x * 0.09f, y * 0.09f) - 0.5f) * 0.025f;
                    float baseV = 0.215f - tireTrack * 0.018f + fine + micro;
                    tex.SetPixel(x, y, new Color(
                        Mathf.Clamp01(baseV * 0.98f),
                        Mathf.Clamp01(baseV * 1.00f),
                        Mathf.Clamp01(baseV * 1.04f),
                        1f));
                }
            }
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }

        private static Texture2D EnsureArchitecturalGlassTexture()
        {
            string texPath = $"{RealMatFolder}/RW_GlassCurtain_v2.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (existing != null) return existing;

            const int sz = 256;
            var tex = new Texture2D(sz, sz, TextureFormat.RGB24, true);
            for (int y = 0; y < sz; y++)
            {
                float v = (float)y / sz;
                // 1 UV tile = ~4 m (1 floor height): bottom concrete spandrel band + upper tinted curtain-wall window
                bool spandrel = v < 0.24f || v > 0.96f;
                bool hMullion = Mathf.Abs(v - 0.24f) < 0.025f || Mathf.Abs(v - 0.95f) < 0.022f || Mathf.Abs(v - 0.62f) < 0.015f;
                for (int x = 0; x < sz; x++)
                {
                    float u = (float)x / sz;
                    float paneU = (u * 3f) % 1f;
                    bool vMullion = paneU < 0.055f || paneU > 0.945f;
                    Color col;
                    if (hMullion || vMullion)
                    {
                        col = new Color(0.15f, 0.17f, 0.20f, 1f); // Dark anodized aluminum curtain-wall mullion frame
                    }
                    else if (spandrel)
                    {
                        float spShade = 0.19f + 0.03f * Mathf.PerlinNoise(x * 0.08f, y * 0.08f);
                        col = new Color(spShade * 0.92f, spShade * 0.98f, spShade * 1.08f, 1f);
                    }
                    else
                    {
                        // Realistic tinted Nairobi skyscraper glazing: sunlit sky gradient + subtle office interior variation
                        int paneId = Mathf.FloorToInt(u * 3f);
                        float skyGrad = Mathf.Clamp01((v - 0.24f) / 0.72f);
                        float interiorVar = ((paneId * 37 + 13) % 5) * 0.022f;
                        float diagRefl = Mathf.Clamp01(0.5f + 0.5f * Mathf.Sin((u * 4.5f + v * 2.2f) * Mathf.PI)) * 0.09f;
                        float r = 0.18f + skyGrad * 0.14f + diagRefl + interiorVar;
                        float g = 0.28f + skyGrad * 0.19f + diagRefl + interiorVar;
                        float b = 0.38f + skyGrad * 0.24f + diagRefl + interiorVar;
                        col = new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), 1f);
                    }
                    tex.SetPixel(x, y, col);
                }
            }
            return SaveAndImportProceduralTex(tex, texPath);
        }

        private static Texture2D EnsureKenyanTurfTexture()
        {
            string texPath = $"{RealMatFolder}/RW_Turf_v2.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (existing != null) return existing;

            const int sz = 256;
            var tex = new Texture2D(sz, sz, TextureFormat.RGB24, true);
            var rng = new System.Random(25411);
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float n1 = Mathf.PerlinNoise(x * 0.065f, y * 0.065f);
                    float n2 = Mathf.PerlinNoise(x * 0.22f + 17f, y * 0.22f + 9f);
                    float grain = ((float)rng.NextDouble() - 0.5f) * 0.055f;
                    // Authentic natural sun-warmed Nairobi Kikuyu grass (rich olive-emerald, never neon cartoon green!)
                    float r = 0.18f + n1 * 0.09f + n2 * 0.04f + grain;
                    float g = 0.30f + n1 * 0.12f + n2 * 0.05f + grain;
                    float b = 0.12f + n1 * 0.05f + grain * 0.6f;
                    tex.SetPixel(x, y, new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), 1f));
                }
            }
            return SaveAndImportProceduralTex(tex, texPath);
        }

        private static Texture2D EnsurePrecastConcreteTexture()
        {
            string texPath = $"{RealMatFolder}/RW_Concrete_Precast_v2.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (existing != null) return existing;

            const int sz = 256;
            var tex = new Texture2D(sz, sz, TextureFormat.RGB24, true);
            var rng = new System.Random(25419);
            for (int y = 0; y < sz; y++)
            {
                bool hSeam = (y % 128) <= 2;
                for (int x = 0; x < sz; x++)
                {
                    bool vSeam = (x % 128) <= 2;
                    float n = Mathf.PerlinNoise(x * 0.06f + 4f, y * 0.06f + 11f);
                    float grain = ((float)rng.NextDouble() - 0.5f) * 0.036f;
                    float v = 0.72f + (n - 0.5f) * 0.09f + grain;
                    if (hSeam || vSeam) v *= 0.80f;
                    tex.SetPixel(x, y, new Color(Mathf.Clamp01(v * 1.00f), Mathf.Clamp01(v * 0.99f), Mathf.Clamp01(v * 0.96f), 1f));
                }
            }
            return SaveAndImportProceduralTex(tex, texPath);
        }

        private static Texture2D SaveAndImportProceduralTex(Texture2D tex, string texPath)
        {
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }

        private static Material SaveEmissiveMat(string name, Shader shader, Color baseCol, Color emissionCol, float smoothness)
        {
            var mat = SaveMat(name, shader, baseCol, smoothness, 0.10f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionCol);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material SaveMat(
            string name, Shader shader, Color color, float smoothness, float metallic,
            Texture2D alb = null, Texture2D nrm = null, Vector2? tiling = null)
        {
            string path = $"{RealMatFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            mat.SetTexture("_BaseMap", alb);
            mat.SetTexture("_BumpMap", nrm);
            if (nrm != null) mat.EnableKeyword("_NORMALMAP");
            else mat.DisableKeyword("_NORMALMAP");
            mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
            mat.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureSceneInBuildSettings(string path)
        {
            var list = new List<EditorBuildSettingsScene>();
            list.Add(new EditorBuildSettingsScene(path, true)); // Always index 0 (level0) so StandaloneWindows64 launches straight into Real Kenya!
            var existing = EditorBuildSettings.scenes;
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i].path != path)
                    list.Add(existing[i]);
            }
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}

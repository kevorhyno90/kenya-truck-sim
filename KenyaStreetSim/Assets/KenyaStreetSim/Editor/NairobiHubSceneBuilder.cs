using System.Collections.Generic;
using System.IO;
using KenyaStreetSim.NairobiHub;
using KenyaStreetSim.RealWorld;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KenyaStreetSim.Editor
{
    /// <summary>
    /// Builds and opens the dedicated Compressed 5-Sector Hub-and-Spoke Nairobi Metro Scene
    /// (Assets/KenyaStreetSim/Scenes/NairobiHubWorld.unity), leaving KenyaRealWorld.unity intact!
    /// Persists all procedural road, viaduct, terrain, and structure meshes into a clean disk asset
    /// container so Edit Mode, Play Mode, and StandaloneWindows64 builds load cleanly with zero missing meshes.
    /// </summary>
    public static class NairobiHubSceneBuilder
    {
        public const string ScenePath = "Assets/KenyaStreetSim/Scenes/NairobiHubWorld.unity";
        private const string AssetFolder = "Assets/KenyaStreetSim/Materials/NairobiHub";
        private const string MeshContainerPath = "Assets/KenyaStreetSim/Materials/NairobiHub/NairobiHub_Phase1Meshes.asset";
        private const string Phase2AMeshContainerPath = "Assets/KenyaStreetSim/Materials/NairobiHub/NairobiHub_Phase2AMeshes.asset";
        private const string Phase2BMeshContainerPath = "Assets/KenyaStreetSim/Materials/NairobiHub/NairobiHub_Phase2BMeshes.asset";
        private const string Phase3MeshContainerPath = "Assets/KenyaStreetSim/Materials/NairobiHub/NairobiHub_Phase3Meshes.asset";
        private const string LivingMeshContainerPath = "Assets/KenyaStreetSim/Materials/NairobiHub/NairobiHub_LivingMeshes.asset";
        private const string AaaMeshContainerPath = "Assets/KenyaStreetSim/Materials/NairobiHub/NairobiHub_AaaMeshes.asset";
        private const string RealCityMeshContainerPath = "Assets/KenyaStreetSim/Materials/NairobiHub/NairobiHub_RealCityMeshes.asset";
        private const string AuthenticMeshContainerPath = "Assets/KenyaStreetSim/Materials/NairobiHub/NairobiHub_AuthenticMeshes.asset";

        [MenuItem("Kenya Street Sim/Nairobi Hub World/Build & Open Nairobi 5-Sector Hub Scene (Complete)")]
        public static string BuildNairobiHubScene()
        {
            if (!Directory.Exists(AssetFolder)) Directory.CreateDirectory(AssetFolder);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "NairobiHubWorld";

            // 1. Shared Flagship Playable Fleet (Scania MF 1200, MAN Lion's Coach, Marcopolo Paradiso DD),
            //    ETS2 3D Cockpits, Sun Light, HDR Sky & Main Camera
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

            // 2. Systems Root + Shared PBR Asset Bank + Audio/Weather/Music + NairobiHubController
            var sysRoot = new GameObject("NairobiHubSystems");
            var assetBank = sysRoot.AddComponent<KenyaRealWorldAssetBank>();
            KenyaRealWorldSceneBuilder.PopulateAssetBank(assetBank);

            var hubCtrl = sysRoot.AddComponent<NairobiHubController>();
            hubCtrl.fleet = fleet;
            hubCtrl.streetCamera = streetCam;
            hubCtrl.assetBank = assetBank;

            var wildlifeMgr = sysRoot.AddComponent<NairobiWildlifeHazardManager>();
            wildlifeMgr.assetBank = assetBank;

            var trafficMgr = sysRoot.AddComponent<NairobiHubTrafficManager>();
            trafficMgr.assetBank = assetBank;

            var livingPropsCtrl = sysRoot.AddComponent<NairobiLivingPropsController>();

            var aaaAtmo = sysRoot.AddComponent<NairobiAaaAtmosphereController>();
            aaaAtmo.assetBank = assetBank;

            var aaaGps = sysRoot.AddComponent<NairobiAaaGpsAndEventsManager>();
            aaaGps.assetBank = assetBank;

            sysRoot.AddComponent<NairobiAaaMirrorsHud>();
            sysRoot.AddComponent<NairobiSaccoCareerManager>();
            sysRoot.AddComponent<NairobiHubEconomyManager>();
            sysRoot.AddComponent<KenyaBussidGarageUI>();

            KenyaStreetTownBuilder.AttachSharedRealWorldAudioAndWeather(sysRoot, sunLight, skyMat, skyProbe);
            sysRoot.AddComponent<KenyaBusMusicPlayer>();

            // 3. Bake Crisp Nairobi Biome Terrain + Heavy-Gauge ClearVu 358 Security Mesh + Giant LED Screen Materials!
            Material biomeTerrainMat = EnsureNairobiBiomeTerrainMaterial();
            Material clearVuMeshMat = EnsureClearVu358MeshMaterial();
            Material ledScreenMat = EnsureGiantLedScreenMaterial();

            // 4. Build Phase 1 Compressed Hub-and-Spoke Road Network, Viaducts, Open Expressway Exits/Inlets, ClearVu Mesh Fence,
            //    Single Central Monopiers, Climbing Lanes, Road Arrows, Toll Plazas & Roundabouts!
            var layout = NairobiHubLayoutData.GetOrBuild(forceRebuild: true);
            var worldRoot = new GameObject("NairobiHubWorldRoot");
            var ownedMeshes = new List<Mesh>();
            NairobiHubMeshBuilder.BuildRoadNetworkWorld(worldRoot.transform, layout, assetBank, biomeTerrainMat, ownedMeshes, clearVuMeshMat);

            // 5. Build Phase 2: All 5 Connected Sectors Architecture, 7 Iconic Landmarks, Nairobi National Park & Karura Forest Canopy!
            var phase2Meshes = new List<Mesh>();
            string p2Summary = NairobiHubDistrictBuilder.BuildAllFiveSectorsAndBorders(worldRoot.transform, layout, assetBank, phase2Meshes);

            // 6. Build Phase 3: All 6 Major District Terminals & Hubs + Waiting Commuters + NTSA 2.65 m Restricted Height Portals!
            var phase3Meshes = new List<Mesh>();
            string p3Summary = NairobiTerminalBuilder.BuildTerminalsAndPortals(worldRoot.transform, layout, assetBank, phase3Meshes);

            // 7. Build Unified Kenyan Street Life ("Marination"): 5 Petrol Stations, 4 Kenyan Eateries, 5 Metallic Footbridges
            //    with Overhead Walkers, 3 Markets, 3 Schools, 8 Bank/Mall Signs, 6 CBD Traffic Signals & 34 Sidewalk Walkers!
            var livingMeshes = new List<Mesh>();
            string liveSummary = NairobiLivingStreetBuilder.BuildLivingNairobiStreetLife(worldRoot.transform, layout, assetBank, livingPropsCtrl, livingMeshes);

            // 7B. Build ETS2 x GTA VI AAA Urban Fabric: Paved Downtown Cabro/Parking Blocks, Estate Walls, Zebra Crossings,
            //     Matuta Speed Bumps, Glowing Highway/CBD Streetlights, Bus Stages, Boda Clusters & JKIA Aircraft!
            var aaaMeshes = new List<Mesh>();
            string aaaSummary = NairobiAaaUrbanDetailBuilder.BuildAaaUrbanFabric(worldRoot.transform, layout, assetBank, livingPropsCtrl, aaaAtmo, aaaMeshes);

            // 7C. Build Authentic Real-Nairobi Metropolis: 3 Road Tunnels (Pangani, Museum Hill, Westlands), 6 More Landmarks,
            //     2 Golf Clubs (Royal & Muthaiga), 3 Kids Playgrounds, JKIA & Wilson Runways, 7 Supermarkets (Naivas/Quickmart/Carrefour),
            //     Dense Street-Frontage Infill + Kentank Rooftops & Diverse Multi-Species Nairobi Trees!
            var realCityMeshes = new List<Mesh>();
            string realSummary = NairobiRealCityBuilder.BuildAuthenticNairobiCity(worldRoot.transform, layout, assetBank, livingPropsCtrl, aaaAtmo, realCityMeshes);

            // 7D. Build Ground-Truth Real Nairobi: Nairobi/Mathare/Ngong Rivers + Nairobi Dam, Paved CBD Small Business Streets,
            //     8 More Iconic Nairobi Buildings (Archives/Afya/Nation/Hilton/I&M/Teleposta/Prism/UAP), Real Bus Stations
            //     (Railways/OTC/ENA Coach/Kencom/Machakos), Real Markets (Gikomba/City/Wakulima/Toi), Giant LED TVs & Climb Signs!
            var authenticMeshes = new List<Mesh>();
            string authSummary = NairobiAuthenticCityBuilder.BuildGroundTruthNairobi(worldRoot.transform, layout, assetBank, livingPropsCtrl, ledScreenMat, authenticMeshes);

            // 8. Persist EVERY procedural mesh cleanly to disk (each container well under GitHub's 100 MB limit!)
            PersistMeshesAsset(ownedMeshes, MeshContainerPath);
            int p2Half = Mathf.Max(1, phase2Meshes.Count / 2);
            PersistMeshesAsset(phase2Meshes.GetRange(0, p2Half), Phase2AMeshContainerPath);
            PersistMeshesAsset(phase2Meshes.GetRange(p2Half, phase2Meshes.Count - p2Half), Phase2BMeshContainerPath);
            if (AssetDatabase.LoadAssetAtPath<Object>("Assets/KenyaStreetSim/Materials/NairobiHub/NairobiHub_Phase2Meshes.asset") != null)
                AssetDatabase.DeleteAsset("Assets/KenyaStreetSim/Materials/NairobiHub/NairobiHub_Phase2Meshes.asset");
            PersistMeshesAsset(phase3Meshes, Phase3MeshContainerPath);
            PersistMeshesAsset(livingMeshes, LivingMeshContainerPath);
            PersistMeshesAsset(aaaMeshes, AaaMeshContainerPath);
            PersistMeshesAsset(realCityMeshes, RealCityMeshContainerPath);
            PersistMeshesAsset(authenticMeshes, AuthenticMeshContainerPath);

            // 9. Save Scene & Configure ONE Unified Build Target (NairobiHubWorld.unity only — no two-games-in-one clutter!)
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EnsureSceneInBuildSettings(ScenePath);
            KenyaHdGameViewConfigurator.ApplyFullHdCrispGameView(maximizeOnPlay: false, silent: true);

            string summary = $"[NairobiHubWorld] Ground-Truth Real Nairobi Built ({ScenePath}) | Roads={layout.roads.Count} | {p2Summary} | {p3Summary} | {liveSummary} | {aaaSummary} | {realSummary} | {authSummary}";
            Debug.Log(summary);
            return summary;
        }

        private static void PersistMeshesAsset(List<Mesh> meshes, string assetPath)
        {
            if (meshes == null || meshes.Count == 0) return;

            if (AssetDatabase.LoadAssetAtPath<Object>(assetPath) != null)
            {
                AssetDatabase.DeleteAsset(assetPath);
            }

            AssetDatabase.CreateAsset(meshes[0], assetPath);
            for (int i = 1; i < meshes.Count; i++)
            {
                if (meshes[i] != null)
                {
                    AssetDatabase.AddObjectToAsset(meshes[i], assetPath);
                }
            }
            AssetDatabase.SaveAssets();
        }

        private static Material EnsureNairobiBiomeTerrainMaterial()
        {
            string texPath = $"{AssetFolder}/NairobiHub_TerrainAlbedo.png";
            string matPath = $"{AssetFolder}/NH_TerrainBiome.mat";

            const int sz = 512;
            float half = NairobiHubLayoutData.WorldHalfExtent;
            var tex = new Texture2D(sz, sz, TextureFormat.RGB24, true);

            for (int y = 0; y < sz; y++)
            {
                float wz = Mathf.Lerp(-half, half, y / (float)(sz - 1));
                for (int x = 0; x < sz; x++)
                {
                    float wx = Mathf.Lerp(-half, half, x / (float)(sz - 1));
                    Vector2 xz = new Vector2(wx, wz);
                    Vector2 uv = NairobiHubLayoutData.ToBackboneUV(xz);

                    float n1 = Mathf.PerlinNoise(wx * 0.0022f + 19.3f, wz * 0.0022f + 7.1f);
                    float n2 = Mathf.PerlinNoise(wx * 0.011f + 53.2f, wz * 0.011f + 31.7f);
                    float grain = (n2 - 0.5f) * 0.06f;

                    // Base Nairobi highland turf & red-earth blend
                    Color urbanTurf = new Color(0.24f + n1 * 0.08f, 0.34f + n1 * 0.09f, 0.16f + n1 * 0.04f);
                    Color industrialPlain = new Color(0.42f + n1 * 0.09f, 0.37f + n1 * 0.07f, 0.25f + n1 * 0.05f);
                    Color savannahPark = new Color(0.56f + n1 * 0.12f, 0.46f + n1 * 0.08f, 0.22f + n1 * 0.04f);
                    Color karuraForest = new Color(0.11f + n1 * 0.06f, 0.27f + n1 * 0.09f, 0.10f + n1 * 0.04f);
                    Color uhuruLawn = new Color(0.18f + n1 * 0.06f, 0.40f + n1 * 0.08f, 0.14f + n1 * 0.04f);
                    Color karenSuburb = new Color(0.20f + n1 * 0.07f, 0.35f + n1 * 0.08f, 0.14f + n1 * 0.04f);

                    Color col = urbanTurf;

                    // Industrial SE plains
                    float seW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(300f, 1200f, wx))
                              * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(100f, -800f, wz));
                    col = Color.Lerp(col, industrialPlain, seW * 0.72f);

                    // Karen / Ngong leafy highland SW
                    float swW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-300f, -1200f, wx))
                              * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-100f, -950f, wz));
                    col = Color.Lerp(col, karenSuburb, swW * 0.80f);

                    // Nairobi National Park Golden Savannah (South border Z < -1580)
                    float parkW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1540f, -1720f, wz));
                    col = Color.Lerp(col, savannahPark, parkW);

                    // Karura Forest Reserve Lush Highland Canopy Floor (North border Z > +1660)
                    float karuraW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1620f, 1780f, wz));
                    col = Color.Lerp(col, karuraForest, karuraW);

                    // Rich Urban Concrete / Cabro City Ground across CBD, Upper Hill, Westlands, Industrial & Commercial Corridors
                    // (Kills bare empty lawn between downtown skyscrapers while keeping Uhuru Park, Karen & Karura lush green!)
                    Color cbdConcrete = new Color(0.35f + n1 * 0.05f, 0.34f + n1 * 0.05f, 0.32f + n1 * 0.04f);
                    Color suburbPave  = new Color(0.38f + n1 * 0.06f, 0.35f + n1 * 0.05f, 0.29f + n1 * 0.04f);

                    // Dense Central CBD & Upper Hill Urban Core (excluding Uhuru Park)
                    float cbdUrbanW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(720f, 420f, xz.magnitude));
                    col = Color.Lerp(col, cbdConcrete, cbdUrbanW * 0.88f);

                    // Westlands Corporate Commercial District (NW along Waiyaki)
                    float westlandsDist = Vector2.Distance(xz, NairobiHubLayoutData.FromBackboneUV(+1160f, +20f));
                    float westlandsW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(480f, 240f, westlandsDist));
                    col = Color.Lerp(col, cbdConcrete, westlandsW * 0.84f);

                    // Industrial Area & Mombasa Rd Commercial Strip (SE)
                    float indDist = Vector2.Distance(xz, NairobiHubLayoutData.FromBackboneUV(-1050f, +80f));
                    float indW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(580f, 260f, indDist));
                    col = Color.Lerp(col, suburbPave, indW * 0.82f);

                    // Thika Rd / Pangani / Kasarani Commercial Strip (NE)
                    float thikaDist = Vector2.Distance(xz, new Vector2(1180f, 1240f));
                    float thikaW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(480f, 220f, thikaDist));
                    col = Color.Lerp(col, suburbPave, thikaW * 0.72f);

                    // Eastleigh / Buruburu / Pipeline Urban Eastlands (East Wedge)
                    float eastDist = Vector2.Distance(xz, new Vector2(960f, 320f));
                    float eastW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(620f, 260f, eastDist));
                    col = Color.Lerp(col, cbdConcrete, eastW * 0.78f);

                    // Kilimani / Kileleshwa Urban Residential Towers (West Wedge)
                    float kiliDist = Vector2.Distance(xz, new Vector2(-820f, -80f));
                    float kiliW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(520f, 220f, kiliDist));
                    col = Color.Lerp(col, suburbPave, kiliW * 0.72f);

                    // South B / South C / Nyayo / Wilson Urban Ground (South-Central Wedge)
                    float southDist = Vector2.Distance(xz, new Vector2(80f, -920f));
                    float southW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(480f, 210f, southDist));
                    col = Color.Lerp(col, suburbPave, southW * 0.70f);

                    // Uhuru Park & Central Park manicured lawns directly SW of Uhuru Highway (strictly preserved emerald green!)
                    if (uv.x > -140f && uv.x < 340f && uv.y < -22f && uv.y > -232f)
                    {
                        col = Color.Lerp(col, uhuruLawn, 0.94f);
                    }

                    // Natural riparian riverbank green along Nairobi River, Mathare River, Ngong River & Nairobi Dam!
                    float riverCarve = NairobiHubLayoutData.SampleWaterCarveDepth(wx, wz);
                    if (riverCarve > 0.08f)
                    {
                        Color bankCol = new Color(0.16f + n1 * 0.05f, 0.30f + n1 * 0.06f, 0.14f);
                        col = Color.Lerp(col, bankCol, Mathf.Clamp01(riverCarve * 0.6f));
                    }

                    col.r = Mathf.Clamp01(col.r + grain);
                    col.g = Mathf.Clamp01(col.g + grain);
                    col.b = Mathf.Clamp01(col.b + grain * 0.6f);
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.anisoLevel = 8;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }

            var savedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            var terrainNrm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/TerrainMicroDetail_Normal.png");
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit) { name = "NH_TerrainBiome" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.08f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetTexture("_BaseMap", savedTex);
            mat.SetTextureScale("_BaseMap", Vector2.one);
            mat.SetTexture("_BumpMap", terrainNrm);
            if (terrainNrm != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTextureScale("_BumpMap", new Vector2(360f, 360f));
                mat.SetFloat("_BumpScale", 0.14f);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureClearVu358MeshMaterial()
        {
            // Authentic Nairobi Expressway ClearVu / 358 Heavy-Gauge Powder-Coated Anti-Climb Metallic Security Weldmesh!
            string texPath = $"{AssetFolder}/Nairobi_ClearVu358Mesh.png";
            string matPath = $"{AssetFolder}/Nairobi_ClearVu358Mesh.mat";

            const int sz = 128;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true);
            Color wireCol = new Color(0.16f, 0.22f, 0.19f, 1f); // Powder-coated dark charcoal-green galvanized steel wire!
            Color clearCol = new Color(0.12f, 0.16f, 0.14f, 0f);
            for (int y = 0; y < sz; y++)
            {
                bool horizWire = (y % 8) < 2; // Tight anti-climb 358 horizontal heavy-gauge wire spacing!
                for (int x = 0; x < sz; x++)
                {
                    bool vertWire = (x % 24) < 3; // Vertical structural heavy-gauge welded mesh ribs!
                    tex.SetPixel(x, y, (horizWire || vertWire) ? wireCol : clearCol);
                }
            }
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer != null)
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }

            var savedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit) { name = "Nairobi_ClearVu358Mesh" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = urpLit;
            }
            mat.SetTexture("_BaseMap", savedTex);
            mat.SetColor("_BaseColor", new Color(0.24f, 0.30f, 0.27f, 1f));
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.35f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", 0f); // Double-sided metallic mesh visible cleanly from both carriageways!
            mat.SetFloat("_Metallic", 0.65f);
            mat.SetFloat("_Smoothness", 0.42f);
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureGiantLedScreenMaterial()
        {
            string matPath = $"{AssetFolder}/Nairobi_GiantLedScreen.mat";
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit) { name = "Nairobi_GiantLedScreen" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = urpLit;
            }
            mat.SetColor("_BaseColor", new Color(0.05f, 0.54f, 0.18f));
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.18f, 0.95f, 0.36f) * 1.45f);
            mat.SetFloat("_Smoothness", 0.72f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureSceneInBuildSettings(string path)
        {
            // ONE unified definitive Nairobi Metro Simulator build (keeps legacy scenes safely archived on disk without bundling two games!)
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

#pragma warning disable IDE0130
namespace KenyaStreetSim.Editor
#pragma warning restore IDE0130
{
    /// <summary>
    /// Upgrades <c>KenyaTownStreets.unity</c> to real photographed 2K/4K CC0 AmbientCG &amp; Ultra4K PBR materials
    /// without overwriting them with procedural NumPy noise:
    /// - Slope + biome <c>KenyaStreetSim/KenyaRealTerrain</c> shader reading <c>KenyaBiomeMap.png</c> + CC0 grass/savanna/murram/rock
    /// - Weathered CC0 highway asphalt + subtle tire-track gloss (<c>NFS_Asphalt_MetallicSmoothness</c>)
    /// - Authentic dusty Kenyan red murram shoulders (not neon orange)
    /// - CC0 cabro paving, 4K station concrete, 4K office/window facades, plaster, stone wall &amp; galvanized mabati roofs
    /// - Animated <c>KenyaStreetSim/NairobiWater</c> on all 12 rivers, lakes &amp; Indian Ocean
    /// - 2K HDR Kenyan skybox, sky reflection probe, under-coach contact shadow, batched highway cat's-eye studs &amp; high-FPS shadow culling.
    /// </summary>
    public static class KenyaRealismMaterialUpgrader
    {
        private const string Cc0Dir = "Assets/KenyaStreetSim/Textures/CC0_PBR";
        private const string Ultra4KDir = "Assets/KenyaStreetSim/Textures/Ultra4K";
        private const string NfsDir = "Assets/KenyaStreetSim/Textures/NfsPbr";
        private const string MatDir = "Assets/KenyaStreetSim/Materials";
        private const string PhotorealMatDir = "Assets/KenyaStreetSim/Materials/Photoreal";
        private const string SkyMatPath = "Assets/KenyaStreetSim/Materials/KenyaSky.mat";

        [MenuItem("Kenya Street Sim/Apply Photoreal CC0 Kenya Materials & Details")]
        public static void ApplyPhotorealMenu()
        {
            string report = ApplyFullPhotorealUpgrade(saveScene: true);
            Debug.Log($"[KenyaRealismMaterialUpgrader]\n{report}");
        }

        public static string ApplyFullPhotorealUpgrade(bool saveScene = true)
        {
            var sb = new StringBuilder();
            if (!Directory.Exists(PhotorealMatDir)) Directory.CreateDirectory(PhotorealMatDir);

            // 1. Ensure real 2K/4K CC0 & Ultra4K texture importers have crisp 16x anisotropy, correct normal/sRGB flags & mipmaps
            ConfigureTex($"{Cc0Dir}/CC0_Asphalt_Albedo.jpg", isNormal: false, isLinear: false, minMaxSize: 2048);
            ConfigureTex($"{Cc0Dir}/CC0_Asphalt_Normal.jpg", isNormal: true, isLinear: true, minMaxSize: 2048);
            ConfigureTex($"{NfsDir}/NFS_Asphalt_MetallicSmoothness.png", isNormal: false, isLinear: true, minMaxSize: 1024);
            ConfigureTex($"{Cc0Dir}/CC0_KenyaRedMurram_Albedo.jpg", isNormal: false, isLinear: false, minMaxSize: 2048);
            ConfigureTex($"{Cc0Dir}/CC0_KenyaRedMurram_Normal.jpg", isNormal: true, isLinear: true, minMaxSize: 2048);
            ConfigureTex($"{Cc0Dir}/ACG_KenyaHighlandGrass_Albedo.jpg", isNormal: false, isLinear: false, minMaxSize: 2048);
            ConfigureTex($"{Cc0Dir}/ACG_KenyaHighlandGrass_Normal.jpg", isNormal: true, isLinear: true, minMaxSize: 2048);
            ConfigureTex($"{Cc0Dir}/CC0_SavannaTerrain_Albedo.jpg", isNormal: false, isLinear: false, minMaxSize: 2048);
            ConfigureTex($"{Cc0Dir}/CC0_SavannaTerrain_Normal.jpg", isNormal: true, isLinear: true, minMaxSize: 2048);
            ConfigureTex($"{Cc0Dir}/CC0_KenyaStoneWall_Albedo.jpg", isNormal: false, isLinear: false, minMaxSize: 2048);
            ConfigureTex($"{Cc0Dir}/CC0_KenyaStoneWall_Normal.jpg", isNormal: true, isLinear: true, minMaxSize: 2048);
            ConfigureTex($"{Cc0Dir}/CC0_Cabro_Albedo.jpg", isNormal: false, isLinear: false, minMaxSize: 2048);
            ConfigureTex($"{Cc0Dir}/CC0_Cabro_Normal.jpg", isNormal: true, isLinear: true, minMaxSize: 2048);
            ConfigureTex($"{Cc0Dir}/CC0_Plaster_Albedo.jpg", isNormal: false, isLinear: false, minMaxSize: 2048);
            ConfigureTex($"{Cc0Dir}/CC0_Plaster_Normal.jpg", isNormal: true, isLinear: true, minMaxSize: 2048);
            ConfigureTex($"{Cc0Dir}/ACG_KenyaMabatiRoof_Albedo.jpg", isNormal: false, isLinear: false, minMaxSize: 2048);
            ConfigureTex($"{Cc0Dir}/ACG_KenyaMabatiRoof_Normal.jpg", isNormal: true, isLinear: true, minMaxSize: 2048);
            ConfigureTex($"{Ultra4KDir}/StationConcrete_4K_Albedo.png", isNormal: false, isLinear: false, minMaxSize: 2048);
            ConfigureTex($"{Ultra4KDir}/StationConcrete_4K_Normal.png", isNormal: true, isLinear: true, minMaxSize: 2048);
            ConfigureTex($"{Ultra4KDir}/KenyaOfficeFacade_4K_Albedo.png", isNormal: false, isLinear: false, minMaxSize: 2048);
            ConfigureTex($"{Ultra4KDir}/KenyaOfficeFacade_4K_Normal.png", isNormal: true, isLinear: true, minMaxSize: 2048);
            ConfigureTex($"{Ultra4KDir}/WindowFacade_4K_Albedo.png", isNormal: false, isLinear: false, minMaxSize: 2048);
            ConfigureTex($"{Ultra4KDir}/WindowFacade_4K_Normal.png", isNormal: true, isLinear: true, minMaxSize: 2048);

            var biomeImp = AssetImporter.GetAtPath("Assets/KenyaStreetSim/Textures/KenyaBiomeMap.png") as TextureImporter;
            if (biomeImp != null)
            {
                bool dirty = false;
                if (biomeImp.wrapMode != TextureWrapMode.Clamp) { biomeImp.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                if (!biomeImp.sRGBTexture) { biomeImp.sRGBTexture = true; dirty = true; }
                if (!biomeImp.mipmapEnabled) { biomeImp.mipmapEnabled = true; dirty = true; }
                if (dirty) biomeImp.SaveAndReimport();
            }

            string contactShadowPath = File.Exists($"{NfsDir}/NFS_ContactShadow.png")
                ? $"{NfsDir}/NFS_ContactShadow.png"
                : $"{Ultra4KDir}/BusContactShadow.png";
            var csImp = AssetImporter.GetAtPath(contactShadowPath) as TextureImporter;
            if (csImp != null)
            {
                bool dirty = false;
                if (csImp.wrapMode != TextureWrapMode.Clamp) { csImp.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                if (!csImp.alphaIsTransparency) { csImp.alphaIsTransparency = true; dirty = true; }
                if (dirty) csImp.SaveAndReimport();
            }

            // 2. Load real textures & shaders
            var tBiome = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/KenyaBiomeMap.png");
            var tAsphA = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0Dir}/CC0_Asphalt_Albedo.jpg");
            var tAsphN = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0Dir}/CC0_Asphalt_Normal.jpg");
            var tAsphM = AssetDatabase.LoadAssetAtPath<Texture2D>($"{NfsDir}/NFS_Asphalt_MetallicSmoothness.png");
            var tMurA  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0Dir}/CC0_KenyaRedMurram_Albedo.jpg");
            var tMurN  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0Dir}/CC0_KenyaRedMurram_Normal.jpg");
            var tGrsA  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0Dir}/ACG_KenyaHighlandGrass_Albedo.jpg");
            var tGrsN  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0Dir}/ACG_KenyaHighlandGrass_Normal.jpg");
            var tSavA  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0Dir}/CC0_SavannaTerrain_Albedo.jpg");
            var tRockA = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0Dir}/CC0_KenyaStoneWall_Albedo.jpg");
            var tRockN = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0Dir}/CC0_KenyaStoneWall_Normal.jpg");
            var tCabA  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0Dir}/CC0_Cabro_Albedo.jpg");
            var tCabN  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0Dir}/CC0_Cabro_Normal.jpg");
            var tPlsA  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0Dir}/CC0_Plaster_Albedo.jpg");
            var tPlsN  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0Dir}/CC0_Plaster_Normal.jpg");
            var tMabA  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0Dir}/ACG_KenyaMabatiRoof_Albedo.jpg");
            var tMabN  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0Dir}/ACG_KenyaMabatiRoof_Normal.jpg");
            var tConA  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Ultra4KDir}/StationConcrete_4K_Albedo.png");
            var tConN  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Ultra4KDir}/StationConcrete_4K_Normal.png");
            var tOffA  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Ultra4KDir}/KenyaOfficeFacade_4K_Albedo.png");
            var tOffN  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Ultra4KDir}/KenyaOfficeFacade_4K_Normal.png");
            var tWinA  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Ultra4KDir}/WindowFacade_4K_Albedo.png");
            var tWinN  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Ultra4KDir}/WindowFacade_4K_Normal.png");
            var tSky   = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0Dir}/Sky_KenyaDay_2k.hdr");
            var tShad  = AssetDatabase.LoadAssetAtPath<Texture2D>(contactShadowPath);

            var terrainShader = Shader.Find("KenyaStreetSim/KenyaRealTerrain");
            var waterShader   = Shader.Find("KenyaStreetSim/NairobiWater");
            var urpLit        = Shader.Find("Universal Render Pipeline/Lit");

            // Collect all scene materials (excluding hero ENA Coach so its 8K Blender materials stay untouched)
            var heroCoach = GameObject.Find("ENA_Coach_MarcopoloG7_Drivable");
            var allRenderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include);
            var matByName = new Dictionary<string, Material>();
            for (int i = 0; i < allRenderers.Length; i++)
            {
                var r = allRenderers[i];
                if (r == null) continue;
                if (heroCoach != null && r.transform.IsChildOf(heroCoach.transform)) continue;
                var shared = r.sharedMaterials;
                for (int j = 0; j < shared.Length; j++)
                {
                    var m = shared[j];
                    if (m != null && !matByName.ContainsKey(m.name)) matByName[m.name] = m;
                }
            }

            // Also grab core .mat assets directly in case they're referenced or inactive
            Material FindMat(string name)
            {
                if (matByName.TryGetValue(name, out var m) && m != null) return m;
                return AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat");
            }

            int coreCount = 0;

            // 3a. Terrain -> KenyaStreetSim/KenyaRealTerrain (slope rock + biome map + dual-scale CC0 photos)
            var mTerr = FindMat("M_RiftMurramTerrain");
            if (mTerr != null && terrainShader != null)
            {
                mTerr.shader = terrainShader;
                if (tBiome != null) mTerr.SetTexture("_BiomeMap", tBiome);
                if (tGrsA != null)  mTerr.SetTexture("_GrassTex", tGrsA);
                if (tSavA != null)  mTerr.SetTexture("_SavannaTex", tSavA);
                if (tMurA != null)  mTerr.SetTexture("_MurramTex", tMurA);
                if (tRockA != null) mTerr.SetTexture("_RockTex", tRockA);
                mTerr.SetFloat("_DetailScale", 13.0f);
                mTerr.SetFloat("_RockScale", 16.0f);
                mTerr.SetFloat("_BiomeTint", 0.72f);
                mTerr.SetColor("_GrassTint", new Color(0.64f, 0.76f, 0.50f, 1f));
                mTerr.SetColor("_SavannaTint", new Color(0.86f, 0.78f, 0.56f, 1f));
                mTerr.SetColor("_MurramTint", new Color(0.72f, 0.48f, 0.36f, 1f));
                mTerr.SetColor("_RockTint", new Color(0.48f, 0.44f, 0.40f, 1f));
                mTerr.SetFloat("_Smoothness", 0.09f);
                mTerr.renderQueue = -1;
                EditorUtility.SetDirty(mTerr);
                coreCount++;
                sb.AppendLine("Terrain -> KenyaStreetSim/KenyaRealTerrain (KenyaBiomeMap + dual-scale CC0 grass/savanna/murram/rock)");
            }

            // Sculpted high-res riverbank collar meshes match KenyaRealTerrain identically (zero color seam into surrounding grass/hills!)
            var mRiverBank = FindMat("KRL_RiverBank");
            if (mRiverBank != null && terrainShader != null)
            {
                if (mTerr != null) mRiverBank.CopyPropertiesFromMaterial(mTerr);
                mRiverBank.shader = terrainShader;
                mRiverBank.SetColor("_MurramTint", new Color(0.54f, 0.36f, 0.26f, 1f)); // Rich slightly damp riverbank soil
                mRiverBank.SetColor("_RockTint", new Color(0.38f, 0.35f, 0.32f, 1f));   // Wet volcanic riverbed & bank rock
                mRiverBank.SetFloat("_DetailScale", 9.0f);
                mRiverBank.SetFloat("_RockScale", 11.0f);
                mRiverBank.renderQueue = -1;
                EditorUtility.SetDirty(mRiverBank);
                coreCount++;
            }

            // 3b. Highway Tarmac -> Real CC0_Asphalt + subtle tire-track gloss map
            foreach (var tarmacName in new[] { "M_KenyaHighwayTarmac", "M_Tarmac", "M_TarmacMain", "M_TarmacCross" })
            {
                var mTarmac = FindMat(tarmacName);
                if (mTarmac == null) continue;
                if (urpLit != null) mTarmac.shader = urpLit;
                ApplyUrpMaps(mTarmac, tAsphA, tAsphN, new Color(0.78f, 0.80f, 0.84f, 1f), new Vector2(1.6f, 1.6f), 1.55f, 0.62f, 0.08f);
                if (tAsphM != null)
                {
                    mTarmac.SetTexture("_MetallicGlossMap", tAsphM);
                    mTarmac.SetTextureScale("_MetallicGlossMap", new Vector2(1.6f, 1.6f));
                    mTarmac.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                EditorUtility.SetDirty(mTarmac);
                coreCount++;
            }

            // 3c. Murram Shoulders -> Authentic dusty Kenyan terracotta-ochre (not neon orange!)
            foreach (var murName in new[] { "M_KenyaMurramShoulder", "M_MurramShoulder" })
            {
                var mMur = FindMat(murName);
                if (mMur == null) continue;
                if (urpLit != null) mMur.shader = urpLit;
                ApplyUrpMaps(mMur, tMurA, tMurN, new Color(0.74f, 0.56f, 0.44f, 1f), Vector2.one, 1.65f, 0.10f, 0.00f);
                mMur.DisableKeyword("_METALLICSPECGLOSSMAP");
                mMur.SetTexture("_MetallicGlossMap", null);
                EditorUtility.SetDirty(mMur);
                coreCount++;
            }

            // 3d. Roundabout lawns & grass verges -> real CC0 highland grass
            foreach (var grassName in new[] { "M_RoundaboutLawn", "M_GrassVerge" })
            {
                var mLawn = FindMat(grassName);
                if (mLawn == null) continue;
                if (urpLit != null) mLawn.shader = urpLit;
                ApplyUrpMaps(mLawn, tGrsA, tGrsN, new Color(0.74f, 0.82f, 0.64f, 1f), new Vector2(4f, 4f), 1.35f, 0.10f, 0.00f);
                EditorUtility.SetDirty(mLawn);
                coreCount++;
            }

            // 3e. Cabro sidewalks & 4K station concrete / curbs
            foreach (var cabName in new[] { "M_CabroSidewalk", "M_TownCabroWalk", "M_Sidewalk" })
            {
                var mCab = FindMat(cabName);
                if (mCab == null) continue;
                if (urpLit != null) mCab.shader = urpLit;
                ApplyUrpMaps(mCab, tCabA, tCabN, new Color(0.86f, 0.85f, 0.83f, 1f), new Vector2(2f, 2f), 1.30f, 0.24f, 0.02f);
                EditorUtility.SetDirty(mCab);
                coreCount++;
            }
            foreach (var concName in new[] { "M_CurbStone", "M_StationConcrete", "M_OtcStationApronConcrete", "M_Infra_Concrete" })
            {
                var mCon = FindMat(concName);
                if (mCon == null) continue;
                if (urpLit != null) mCon.shader = urpLit;
                Vector2 tile = concName == "M_CurbStone" ? new Vector2(2f, 1f) : new Vector2(4f, 4f);
                ApplyUrpMaps(mCon, tConA, tConN, new Color(0.84f, 0.83f, 0.80f, 1f), tile, 1.20f, 0.22f, 0.04f);
                EditorUtility.SetDirty(mCon);
                coreCount++;
            }

            // 3f. Realistic thermoplastic road markings (crisp without glowing plastic)
            var mLineW = FindMat("M_RoadLineWhite");
            if (mLineW != null)
            {
                mLineW.SetColor("_BaseColor", new Color(0.92f, 0.93f, 0.94f, 1f));
                mLineW.SetFloat("_Smoothness", 0.36f);
                EditorUtility.SetDirty(mLineW);
                coreCount++;
            }
            var mLineY = FindMat("M_RoadLineYellow");
            if (mLineY != null)
            {
                mLineY.SetColor("_BaseColor", new Color(0.94f, 0.74f, 0.14f, 1f));
                mLineY.SetFloat("_Smoothness", 0.38f);
                EditorUtility.SetDirty(mLineY);
                coreCount++;
            }

            // 3g. Water -> Animated KenyaStreetSim/NairobiWater across lakes, ocean & all 12 rivers
            int waterCount = 0;
            if (waterShader != null)
            {
                var mLake = FindMat("M_LakeVictoriaWater");
                if (mLake != null)
                {
                    ApplyWater(mLake, waterShader,
                        new Color(0.06f, 0.20f, 0.27f, 1f),
                        new Color(0.13f, 0.31f, 0.34f, 1f),
                        new Color(0.56f, 0.74f, 0.88f, 1f),
                        0.12f, 0.42f, 0.12f);
                    waterCount++;
                }
                var mOcean = FindMat("M_IndianOceanWater");
                if (mOcean != null)
                {
                    ApplyWater(mOcean, waterShader,
                        new Color(0.03f, 0.22f, 0.34f, 1f),
                        new Color(0.08f, 0.42f, 0.50f, 1f),
                        new Color(0.60f, 0.80f, 0.94f, 1f),
                        0.10f, 0.58f, 0.16f);
                    waterCount++;
                }
                foreach (var kv in matByName)
                {
                    if (!kv.Key.StartsWith("KRL_Water_")) continue;
                    var mw = kv.Value;
                    Color baseCol = mw.HasProperty("_DeepColor")
                        ? mw.GetColor("_DeepColor")
                        : (mw.HasProperty("_BaseColor") ? mw.GetColor("_BaseColor") * 0.58f : new Color(0.12f, 0.22f, 0.18f, 1f));
                    Color shallow = mw.HasProperty("_ShallowColor")
                        ? mw.GetColor("_ShallowColor")
                        : Color.Lerp(baseCol * 1.65f, new Color(0.28f, 0.36f, 0.30f, 1f), 0.35f);
                    baseCol.a = 1f;
                    shallow.a = 1f;
                    ApplyWater(mw, waterShader, baseCol, shallow, new Color(0.56f, 0.72f, 0.88f, 1f), 0.34f, 0.78f, 0.15f);
                    waterCount++;
                }
            }

            // 4. Upgrade untextured KW_* (glTFast) & M_* building materials using real CC0/4K textures
            //    Embedded sub-asset KW_* materials are cloned into Assets/KenyaStreetSim/Materials/Photoreal/ so edits survive GLB reimports!
            var remappedSubAssets = new Dictionary<Material, Material>();
            int kwCount = 0;
            int mBldgCount = 0;

            foreach (var kv in matByName)
            {
                var orig = kv.Value;
                string nm = kv.Key;
                if (orig == null) continue;

                if (nm.StartsWith("KW_"))
                {
                    string low = nm.ToLowerInvariant();
                    bool isOffice = low.Contains("office") || low.Contains("facade");
                    bool isStone  = low.Contains("stone") || low.Contains("brick");
                    bool isWall   = low.Contains("plaster") || low.Contains("concrete") || low.Contains("wall") || low.Contains("stucco");
                    bool isRoof   = low.Contains("mabati") || low.Contains("roof");
                    bool isGlass  = low.Contains("glass") || low.Contains("window");
                    if (!isOffice && !isStone && !isWall && !isRoof && !isGlass) continue;

                    Material target = GetOrCloneWritableMat(orig, nm, remappedSubAssets);
                    if (isOffice)
                    {
                        SetGltfOrUrpMaps(target, tOffA, tOffN, roughness: 0.72f, metallic: 0.08f, onlyIfUntextured: false);
                    }
                    else if (isStone)
                    {
                        SetGltfOrUrpMaps(target, tRockA, tRockN, roughness: 0.88f, metallic: 0.00f, onlyIfUntextured: false);
                    }
                    else if (isWall)
                    {
                        SetGltfOrUrpMaps(target, tPlsA, tPlsN, roughness: 0.84f, metallic: 0.00f, onlyIfUntextured: false);
                    }
                    else if (isRoof)
                    {
                        SetGltfOrUrpMaps(target, tMabA, tMabN, roughness: 0.48f, metallic: 0.46f, onlyIfUntextured: false);
                    }
                    else if (isGlass)
                    {
                        if (target.HasProperty("metallicFactor")) target.SetFloat("metallicFactor", 0.38f);
                        if (target.HasProperty("roughnessFactor")) target.SetFloat("roughnessFactor", 0.08f);
                        if (target.HasProperty("_Metallic")) target.SetFloat("_Metallic", 0.38f);
                        if (target.HasProperty("_Smoothness")) target.SetFloat("_Smoothness", 0.90f);
                    }
                    EditorUtility.SetDirty(target);
                    kwCount++;
                }
                else if (nm.StartsWith("M_Facade_") || nm == "M_RoofMabati" || nm == "M_RoofIron" || nm == "M_GlassWindow" || nm == "M_TownGround" || nm == "M_SkyscraperTrim")
                {
                    if (AssetDatabase.IsSubAsset(orig)) continue;
                    Color keepCol = orig.HasProperty("_BaseColor") ? orig.GetColor("_BaseColor") : Color.white;
                    bool hasBaseTex = orig.HasProperty("_BaseMap") && orig.GetTexture("_BaseMap") != null;
                    if (nm.StartsWith("M_Facade_"))
                    {
                        if (!hasBaseTex) ApplyUrpMaps(orig, tPlsA, tPlsN, keepCol, new Vector2(2f, 2f), 1.05f, 0.16f, 0.00f);
                    }
                    else if (nm == "M_RoofMabati" || nm == "M_RoofIron")
                    {
                        ApplyUrpMaps(orig, tMabA, tMabN, keepCol, new Vector2(2.5f, 2.5f), 1.25f, 0.42f, 0.46f);
                    }
                    else if (nm == "M_GlassWindow")
                    {
                        if (!hasBaseTex) ApplyUrpMaps(orig, tWinA, tWinN, new Color(0.76f, 0.86f, 0.94f, 1f), new Vector2(2f, 2f), 0.90f, 0.90f, 0.40f);
                    }
                    else if (nm == "M_TownGround")
                    {
                        ApplyUrpMaps(orig, tConA, tConN, new Color(0.78f, 0.76f, 0.72f, 1f), new Vector2(6f, 6f), 1.15f, 0.18f, 0.02f);
                    }
                    else if (nm == "M_SkyscraperTrim")
                    {
                        if (!hasBaseTex) ApplyUrpMaps(orig, tConA, tConN, keepCol, new Vector2(2f, 2f), 0.95f, 0.24f, 0.08f);
                    }
                    EditorUtility.SetDirty(orig);
                    mBldgCount++;
                }
            }

            // Reassign any cloned KW_* materials onto scene renderers
            int swappedSlots = 0;
            if (remappedSubAssets.Count > 0)
            {
                for (int i = 0; i < allRenderers.Length; i++)
                {
                    var r = allRenderers[i];
                    if (r == null) continue;
                    if (heroCoach != null && r.transform.IsChildOf(heroCoach.transform)) continue;
                    var shared = r.sharedMaterials;
                    bool dirty = false;
                    for (int j = 0; j < shared.Length; j++)
                    {
                        if (shared[j] != null && remappedSubAssets.TryGetValue(shared[j], out var rep))
                        {
                            shared[j] = rep;
                            dirty = true;
                            swappedSlots++;
                        }
                    }
                    if (dirty) r.sharedMaterials = shared;
                }
            }

            // 5. Ensure real 2K HDR Kenyan panoramic daylight skybox is bound
            var panoShader = Shader.Find("Skybox/Panoramic");
            if (tSky != null && panoShader != null)
            {
                var skyMat = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
                if (skyMat == null)
                {
                    skyMat = new Material(panoShader);
                    AssetDatabase.CreateAsset(skyMat, SkyMatPath);
                }
                skyMat.shader = panoShader;
                skyMat.SetTexture("_MainTex", tSky);
                skyMat.SetColor("_Tint", Color.white);
                skyMat.SetFloat("_Exposure", 0.96f);
                skyMat.SetFloat("_Mapping", 1f);
                skyMat.SetFloat("_ImageType", 0f);
                EditorUtility.SetDirty(skyMat);
                RenderSettings.skybox = skyMat;
                DynamicGI.UpdateEnvironment();
            }

            // 6. Sky Reflection Probe (skybox-only, ultra-fast on integrated GPU)
            var oldProbe = GameObject.Find("Kenya_NFS_SkyReflectionProbe");
            if (oldProbe != null) Object.DestroyImmediate(oldProbe);
            var probeGo = new GameObject("Kenya_NFS_SkyReflectionProbe");
            probeGo.transform.position = new Vector3(0f, 120f, 300f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = 128;
            probe.hdr = true;
            probe.size = new Vector3(24000f, 5000f, 24000f);
            probe.cullingMask = 0;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.intensity = 1.05f;
            probe.RenderProbe();

            // 7. Grounded under-bus contact shadow quad on ENA_Coach_MarcopoloG7_Drivable
            if (heroCoach != null && tShad != null)
            {
                var oldShad = heroCoach.transform.Find("ENA_Coach_ContactShadow");
                if (oldShad != null) Object.DestroyImmediate(oldShad.gameObject);

                var shadGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                shadGo.name = "ENA_Coach_ContactShadow";
                Object.DestroyImmediate(shadGo.GetComponent<Collider>());
                shadGo.transform.SetParent(heroCoach.transform, false);
                shadGo.transform.localPosition = new Vector3(0f, 0.065f, 0.15f);
                shadGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                shadGo.transform.localScale = new Vector3(3.15f, 14.4f, 1f);

                string shadMatPath = $"{PhotorealMatDir}/M_ENA_ContactShadow.mat";
                var shadMat = AssetDatabase.LoadAssetAtPath<Material>(shadMatPath);
                if (shadMat == null)
                {
                    shadMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                    AssetDatabase.CreateAsset(shadMat, shadMatPath);
                }
                shadMat.shader = Shader.Find("Universal Render Pipeline/Unlit");
                shadMat.SetTexture("_BaseMap", tShad);
                shadMat.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0.80f));
                shadMat.SetFloat("_Surface", 1f);
                shadMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                shadMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                shadMat.SetInt("_ZWrite", 0);
                shadMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                shadMat.SetOverrideTag("RenderType", "Transparent");
                shadMat.renderQueue = (int)RenderQueue.Transparent - 10;
                EditorUtility.SetDirty(shadMat);

                var smr = shadGo.GetComponent<MeshRenderer>();
                smr.sharedMaterial = shadMat;
                smr.shadowCastingMode = ShadowCastingMode.Off;
                smr.receiveShadows = false;
            }

            // 8. Preserve existing Kenya_NFS_Highway_CatEyes mesh (or bake 1-mesh cat's-eye studs if missing after full rebuild)
            int studCount = EnsureHighwayCatEyes();

            // 9. High-FPS optimization: disable non-hero MeshRenderer shadows & optimize all SkinnedMeshRenderers
            int shadowsOff = 0;
            int skinnedOpt = 0;
            for (int i = 0; i < allRenderers.Length; i++)
            {
                var r = allRenderers[i];
                if (r == null) continue;
                if (r is SkinnedMeshRenderer smr)
                {
                    if (smr.shadowCastingMode != ShadowCastingMode.Off) smr.shadowCastingMode = ShadowCastingMode.Off;
                    smr.receiveShadows = false;
                    smr.quality = SkinQuality.Bone2;
                    smr.updateWhenOffscreen = false;
                    skinnedOpt++;
                }
                else if (r is MeshRenderer mr)
                {
                    if (heroCoach != null && mr.transform.IsChildOf(heroCoach.transform)) continue;
                    if (mr.shadowCastingMode != ShadowCastingMode.Off)
                    {
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        shadowsOff++;
                    }
                }
            }

            AssetDatabase.SaveAssets();
            bool saved = false;
            if (saveScene)
            {
                var scene = EditorSceneManager.GetActiveScene();
                EditorSceneManager.MarkSceneDirty(scene);
                saved = EditorSceneManager.SaveScene(scene);
            }

            sb.AppendLine($"Core road/terrain/concrete mats: {coreCount}, Water mats: {waterCount}, KW_* mats: {kwCount} (swapped {swappedSlots} slots), M_* bldg mats: {mBldgCount}");
            sb.AppendLine($"Cat's-eye studs: {studCount}, Non-hero shadows off: {shadowsOff}, SkinnedMesh opt: {skinnedOpt}, Scene saved: {saved}");
            return sb.ToString();
        }

        private static void ConfigureTex(string assetPath, bool isNormal, bool isLinear, int minMaxSize)
        {
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp == null) return;
            bool dirty = false;
            var wantType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType != wantType) { imp.textureType = wantType; dirty = true; }
            if (!isNormal && imp.sRGBTexture != !isLinear) { imp.sRGBTexture = !isLinear; dirty = true; }
            if (imp.anisoLevel != 16) { imp.anisoLevel = 16; dirty = true; }
            if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (!imp.mipmapEnabled) { imp.mipmapEnabled = true; dirty = true; }
            if (imp.maxTextureSize < minMaxSize) { imp.maxTextureSize = minMaxSize; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }

        private static void ApplyUrpMaps(Material m, Texture2D alb, Texture2D nrm, Color col, Vector2 tiling, float bumpScale, float smooth, float metal)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (alb != null && m.HasProperty("_BaseMap"))
            {
                m.SetTexture("_BaseMap", alb);
                m.SetTextureScale("_BaseMap", tiling);
            }
            if (nrm != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", nrm);
                m.SetTextureScale("_BumpMap", tiling);
                m.SetFloat("_BumpScale", bumpScale);
                m.EnableKeyword("_NORMALMAP");
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        }

        private static void ApplyWater(Material m, Shader waterShader, Color deep, Color shallow, Color sky, float waveScale, float waveSpeed, float waveStrength)
        {
            m.shader = waterShader;
            m.SetColor("_DeepColor", deep);
            m.SetColor("_ShallowColor", shallow);
            m.SetColor("_SkyColor", sky);
            m.SetFloat("_WaveScale", waveScale);
            m.SetFloat("_WaveSpeed", waveSpeed);
            m.SetFloat("_WaveStrength", waveStrength);
            m.SetFloat("_Smoothness", 0.94f);
            m.renderQueue = -1;
            EditorUtility.SetDirty(m);
        }

        private static Material GetOrCloneWritableMat(Material orig, string matName, Dictionary<Material, Material> cache)
        {
            if (!AssetDatabase.IsSubAsset(orig)) return orig;
            if (cache.TryGetValue(orig, out var existing) && existing != null) return existing;

            string safe = matName.Replace("/", "_").Replace("\\", "_").Replace(" ", "_").Replace(":", "_");
            string path = $"{PhotorealMatDir}/{safe}.mat";
            var cloned = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (cloned == null)
            {
                cloned = new Material(orig) { name = safe };
                AssetDatabase.CreateAsset(cloned, path);
            }
            else
            {
                cloned.CopyPropertiesFromMaterial(orig);
            }
            cache[orig] = cloned;
            return cloned;
        }

        private static void SetGltfOrUrpMaps(Material m, Texture2D alb, Texture2D nrm, float roughness, float metallic, bool onlyIfUntextured)
        {
            if (alb != null)
            {
                if (m.HasProperty("baseColorTexture"))
                {
                    if (!onlyIfUntextured || m.GetTexture("baseColorTexture") == null)
                        m.SetTexture("baseColorTexture", alb);
                }
                else if (m.HasProperty("_BaseMap"))
                {
                    if (!onlyIfUntextured || m.GetTexture("_BaseMap") == null)
                        m.SetTexture("_BaseMap", alb);
                }
            }
            if (nrm != null)
            {
                if (m.HasProperty("normalTexture"))
                {
                    if (!onlyIfUntextured || m.GetTexture("normalTexture") == null)
                    {
                        m.SetTexture("normalTexture", nrm);
                        m.EnableKeyword("_NORMALMAP");
                    }
                }
                else if (m.HasProperty("_BumpMap"))
                {
                    if (!onlyIfUntextured || m.GetTexture("_BumpMap") == null)
                    {
                        m.SetTexture("_BumpMap", nrm);
                        m.EnableKeyword("_NORMALMAP");
                    }
                }
            }
            if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", roughness);
            if (m.HasProperty("metallicFactor")) m.SetFloat("metallicFactor", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 1f - roughness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        }

        private static int EnsureHighwayCatEyes()
        {
            var existing = GameObject.Find("Kenya_NFS_Highway_CatEyes");
            if (existing != null)
            {
                var mf = existing.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 0)
                    return mf.sharedMesh.vertexCount / 4;
                Object.DestroyImmediate(existing);
            }

            const string meshPath = "Assets/KenyaStreetSim/Textures/NfsPbr/Kenya_NFS_CatEyes_Mesh.asset";
            const string amberPath = "Assets/KenyaStreetSim/Textures/NfsPbr/M_NFS_CatEye_Amber.mat";
            const string whitePath = "Assets/KenyaStreetSim/Textures/NfsPbr/M_NFS_CatEye_White.mat";
            var worldRoot = GameObject.Find("FullKenyaMapWorld");

            var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            var matAmber = AssetDatabase.LoadAssetAtPath<Material>(amberPath);
            var matWhite = AssetDatabase.LoadAssetAtPath<Material>(whitePath);

            if (savedMesh == null || savedMesh.vertexCount == 0)
            {
                if (!Directory.Exists(NfsDir)) Directory.CreateDirectory(NfsDir);
                var vertsAmber = new List<Vector3>(16000);
                var trisAmber  = new List<int>(24000);
                var vertsWhite = new List<Vector3>(32000);
                var trisWhite  = new List<int>(48000);

                static void AddQuad(List<Vector3> vl, List<int> tl, Vector3 c, Vector3 fwd, Vector3 right, float w, float l)
                {
                    int b = vl.Count;
                    Vector3 hw = right * (w * 0.5f);
                    Vector3 hl = fwd * (l * 0.5f);
                    vl.Add(c - hw - hl);
                    vl.Add(c + hw - hl);
                    vl.Add(c + hw + hl);
                    vl.Add(c - hw + hl);
                    tl.Add(b); tl.Add(b + 2); tl.Add(b + 1);
                    tl.Add(b); tl.Add(b + 3); tl.Add(b + 2);
                }

                for (int h = 0; h < KenyaNetworkData.Highways.Length; h++)
                {
                    var def = KenyaNetworkData.Highways[h];
                    var pts = KenyaNetworkData.SampleHighway(def, 22f);
                    if (pts == null || pts.Count < 4) continue;
                    float edgeOff = def.roadClass == KenyaNetworkData.RoadClass.CityExpressway6Lane
                        ? 10.4f
                        : (def.roadClass == KenyaNetworkData.RoadClass.Climbing3Lane ? 8.6f : 6.4f);

                    for (int i = 1; i < pts.Count - 1; i++)
                    {
                        Vector3 p = pts[i];
                        Vector2 pXZ = new(p.x, p.z);
                        if (KenyaNetworkData.FindRoundaboutNear(pXZ, 36f) >= 0) continue;
                        Vector3 fwd = pts[i + 1] - pts[i - 1];
                        fwd.y = 0f;
                        if (fwd.sqrMagnitude < 0.01f) continue;
                        fwd.Normalize();
                        Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                        Vector3 baseP = new(p.x, p.y + 0.07f, p.z);
                        AddQuad(vertsAmber, trisAmber, baseP, fwd, right, 0.24f, 0.34f);

                        Vector3 pL = p - right * edgeOff;
                        Vector3 pR = p + right * edgeOff;
                        bool onBridge = KenyaNetworkData.IsPointOnRiverBridge(h, pXZ);
                        pL.y = (onBridge ? p.y : KenyaNetworkData.GetElevationAt(pL.x, pL.z)) + 0.07f;
                        pR.y = (onBridge ? p.y : KenyaNetworkData.GetElevationAt(pR.x, pR.z)) + 0.07f;
                        AddQuad(vertsWhite, trisWhite, pL, fwd, right, 0.20f, 0.30f);
                        AddQuad(vertsWhite, trisWhite, pR, fwd, right, 0.20f, 0.30f);
                    }
                }

                savedMesh = new Mesh { name = "Kenya_NFS_CatEyes_Mesh" };
                var allVerts = new List<Vector3>(vertsAmber.Count + vertsWhite.Count);
                allVerts.AddRange(vertsAmber);
                int offsetW = vertsAmber.Count;
                allVerts.AddRange(vertsWhite);
                var allTrisW = new int[trisWhite.Count];
                for (int i = 0; i < trisWhite.Count; i++) allTrisW[i] = trisWhite[i] + offsetW;

                if (allVerts.Count > 65000) savedMesh.indexFormat = IndexFormat.UInt32;
                savedMesh.SetVertices(allVerts);
                savedMesh.subMeshCount = 2;
                savedMesh.SetTriangles(trisAmber, 0);
                savedMesh.SetTriangles(allTrisW, 1);
                savedMesh.RecalculateNormals();
                savedMesh.RecalculateBounds();
                if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null) AssetDatabase.DeleteAsset(meshPath);
                AssetDatabase.CreateAsset(savedMesh, meshPath);
            }

            if (matAmber == null)
            {
                if (!Directory.Exists(NfsDir)) Directory.CreateDirectory(NfsDir);
                matAmber = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "M_NFS_CatEye_Amber" };
                matAmber.SetColor("_BaseColor", new Color(2.2f, 1.38f, 0.16f, 1f));
                AssetDatabase.CreateAsset(matAmber, amberPath);
            }
            if (matWhite == null)
            {
                if (!Directory.Exists(NfsDir)) Directory.CreateDirectory(NfsDir);
                matWhite = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "M_NFS_CatEye_White" };
                matWhite.SetColor("_BaseColor", new Color(1.55f, 1.82f, 2.15f, 1f));
                AssetDatabase.CreateAsset(matWhite, whitePath);
            }

            var studGo = new GameObject("Kenya_NFS_Highway_CatEyes");
            if (worldRoot != null) studGo.transform.SetParent(worldRoot.transform, false);
            studGo.AddComponent<MeshFilter>().sharedMesh = savedMesh;
            var studMr = studGo.AddComponent<MeshRenderer>();
            studMr.sharedMaterials = new[] { matAmber, matWhite };
            studMr.shadowCastingMode = ShadowCastingMode.Off;
            studMr.receiveShadows = false;
            return savedMesh.vertexCount / 4;
        }
    }
}

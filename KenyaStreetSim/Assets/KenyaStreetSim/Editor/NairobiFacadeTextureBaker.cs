using System.IO;
using UnityEditor;
using UnityEngine;

namespace KenyaStreetSim.Editor
{
    /// <summary>
    /// Bakes crisp 1024x1024 PBR architectural facade textures & materials styled after real Nairobi buildings:
    ///   1. Modern Curtain-Wall Glass Towers (Upper Hill, Westlands GTC, CBD corporate towers)
    ///   2. Classic Nairobi Precast Concrete & Smoked-Glass Strip Office Towers (Kenyatta Ave, Moi Ave, Harambee Ave)
    ///   3. Downtown CBD / River Rd / Luthuli Commercial Shopfront & Upper-Floor Arcade Blocks
    ///   4. Warm Ochre / Sandstone Nairobi Residential Apartments with Recessed Balconies (Kilimani, Parklands, South B/C)
    ///   5. Industrial Area / Gikomba Corrugated Steel & Stone Godowns
    ///   6. Ground-Floor Nairobi Shopfront Arcades (dark shop displays, tiled pilasters, Kenyan retail fascia & rain canopy)
    ///   7. Real CC0 Asphalt, CC0 Cabro Sidewalks, Weatherproofed Concrete Rooftops & Reflective Water Materials
    /// </summary>
    public static class NairobiFacadeTextureBaker
    {
        public const string MatDir = "Assets/KenyaStreetSim/Materials/NairobiOSM";

        public struct NairobiMaterialSet
        {
            public Material matGlassTower;
            public Material matCbdOffice;
            public Material matCommercialArcade;
            public Material matApartment;
            public Material matGodown;
            public Material matShopfrontGround;
            public Material matRoofConcrete;
            public Material matRoadAsphalt;
            public Material matExpresswayAsphalt;
            public Material matRoadMarkWhite;
            public Material matRoadMarkYellow;
            public Material matSidewalkCabro;
            public Material matConcreteViaduct;
            public Material matClearVuMesh;
            public Material matParkWater;
            public Material matRiverWater;
            public Material matKiccConcrete;
            public Material matBritamGlass;
            public Material matAfyaGreen;
            public Material matArchivesStone;
            public Material matRailBrick;
            public Material matRunwayAsphalt;
            public Material matKeNhaGantry;
        }

        public static NairobiMaterialSet EnsureAllMaterials()
        {
            if (!Directory.Exists(MatDir)) Directory.CreateDirectory(MatDir);

            var set = new NairobiMaterialSet
            {
                matGlassTower       = BakeGlassTowerMaterial(),
                matCbdOffice        = BakeCbdConcreteOfficeMaterial(),
                matCommercialArcade = BakeCommercialArcadeMaterial(),
                matApartment        = BakeApartmentMaterial(),
                matGodown           = BakeGodownMaterial(),
                matShopfrontGround  = BakeShopfrontGroundMaterial(),
                matRoofConcrete     = BakeRoofConcreteMaterial(),
                matRoadAsphalt      = BakeCc0Material("NairobiOSM_RoadAsphalt", "Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_Asphalt_Albedo.jpg", "Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_Asphalt_Normal.jpg", new Color(0.56f, 0.56f, 0.58f), 0.22f, 0.0f, 0.65f),
                matExpresswayAsphalt= BakeCc0Material("NairobiOSM_ExpresswayAsphalt", "Assets/KenyaStreetSim/Textures/CC0_PBR/ACG_KenyaHighwayTarmac_Albedo.jpg", "Assets/KenyaStreetSim/Textures/CC0_PBR/ACG_KenyaHighwayTarmac_Normal.jpg", new Color(0.50f, 0.52f, 0.55f), 0.26f, 0.0f, 0.60f),
                matRoadMarkWhite    = BakeSimpleLit("NairobiOSM_MarkWhite", new Color(0.92f, 0.92f, 0.90f), 0.18f, 0.0f),
                matRoadMarkYellow   = BakeSimpleLit("NairobiOSM_MarkYellow", new Color(0.96f, 0.74f, 0.14f), 0.18f, 0.0f),
                matSidewalkCabro    = BakeCc0Material("NairobiOSM_SidewalkCabro", "Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_Plaster_Albedo.jpg", "Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_Cabro_Normal.jpg", new Color(0.74f, 0.73f, 0.71f), 0.16f, 0.0f, 0.45f),
                matConcreteViaduct  = BakeCc0Material("NairobiOSM_ConcreteViaduct", "Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_Plaster_Albedo.jpg", "Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_Plaster_Normal.jpg", new Color(0.72f, 0.70f, 0.66f), 0.18f, 0.0f, 0.45f),
                matClearVuMesh      = AssetDatabase.LoadAssetAtPath<Material>("Assets/KenyaStreetSim/Materials/NairobiHub/Nairobi_ClearVu358Mesh.mat"),
                matParkWater        = BakeWaterMaterial("NairobiOSM_ParkWater", new Color(0.08f, 0.24f, 0.28f), new Color(0.15f, 0.34f, 0.32f), new Color(0.62f, 0.78f, 0.92f), 0.22f, 0.42f),
                matRiverWater       = BakeWaterMaterial("NairobiOSM_RiverWater", new Color(0.14f, 0.22f, 0.17f), new Color(0.22f, 0.28f, 0.20f), new Color(0.54f, 0.68f, 0.76f), 0.38f, 0.85f),
                matKiccConcrete     = BakeCc0Material("NairobiOSM_KiccConcrete", "Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_Plaster_Albedo.jpg", "Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_Plaster_Normal.jpg", new Color(0.84f, 0.75f, 0.63f), 0.22f, 0.0f, 0.50f),
                matBritamGlass      = BakeSimpleLit("NairobiOSM_BritamGlass", new Color(0.14f, 0.30f, 0.44f), 0.90f, 0.48f),
                matAfyaGreen        = BakeSimpleLit("NairobiOSM_AfyaGreen", new Color(0.08f, 0.44f, 0.26f), 0.42f, 0.10f),
                matArchivesStone    = BakeCc0Material("NairobiOSM_ArchivesStone", "Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_Plaster_Albedo.jpg", "Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_Plaster_Normal.jpg", new Color(0.88f, 0.84f, 0.74f), 0.18f, 0.0f, 0.40f),
                matRailBrick        = BakeCc0Material("NairobiOSM_RailBrick", "Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_KenyaStoneWall_Albedo.jpg", "Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_KenyaStoneWall_Normal.jpg", new Color(0.68f, 0.46f, 0.36f), 0.16f, 0.0f, 0.60f),
                matRunwayAsphalt    = BakeCc0Material("NairobiOSM_RunwayAsphalt", "Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_Asphalt_Albedo.jpg", "Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_Asphalt_Normal.jpg", new Color(0.42f, 0.43f, 0.45f), 0.24f, 0.0f, 0.55f),
                matKeNhaGantry      = BakeSimpleLit("NairobiOSM_KeNhaGantry", new Color(0.05f, 0.36f, 0.20f), 0.32f, 0.12f),
            };
            AssetDatabase.SaveAssets();
            return set;
        }

        private static float Hash(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFu) / 65535f;
        }

        private static Texture2D SavePngTexture(string fileName, Color32[] pixels, int sz, bool isNormal = false)
        {
            string path = $"{MatDir}/{fileName}";
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true, isNormal);
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.anisoLevel = 8;
                imp.maxTextureSize = sz;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D BuildNormalFromHeight(float[] h, int sz, float strength, string fileName)
        {
            var nrm = new Color32[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                int ym = (y - 1 + sz) % sz;
                int yp = (y + 1) % sz;
                for (int x = 0; x < sz; x++)
                {
                    int xm = (x - 1 + sz) % sz;
                    int xp = (x + 1) % sz;
                    float dx = (h[y * sz + xp] - h[y * sz + xm]) * strength;
                    float dy = (h[yp * sz + x] - h[ym * sz + x]) * strength;
                    var v = new Vector3(-dx, -dy, 1f).normalized;
                    nrm[y * sz + x] = new Color32(
                        (byte)Mathf.Clamp((v.x * 0.5f + 0.5f) * 255f, 0f, 255f),
                        (byte)Mathf.Clamp((v.y * 0.5f + 0.5f) * 255f, 0f, 255f),
                        (byte)Mathf.Clamp((v.z * 0.5f + 0.5f) * 255f, 0f, 255f),
                        255);
                }
            }
            return SavePngTexture(fileName, nrm, sz, isNormal: true);
        }

        private static Material CreateOrUpdateLitMat(string name, Texture2D albedo, Texture2D normal, Color tint, float smoothness, float metallic, float bumpScale = 0.6f)
        {
            string path = $"{MatDir}/{name}.mat";
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(lit) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = lit;

            mat.SetColor("_BaseColor", tint);
            mat.SetTexture("_BaseMap", albedo);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material BakeSimpleLit(string name, Color tint, float smoothness, float metallic)
        {
            return CreateOrUpdateLitMat(name, null, null, tint, smoothness, metallic);
        }

        private static Material BakeCc0Material(string name, string albedoPath, string normalPath, Color tint, float smoothness, float metallic, float bumpScale)
        {
            var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            return CreateOrUpdateLitMat(name, alb, nrm, tint, smoothness, metallic, bumpScale);
        }

        private static Material BakeWaterMaterial(string name, Color deep, Color shallow, Color sky, float scale, float speed)
        {
            string path = $"{MatDir}/{name}.mat";
            Shader sh = Shader.Find("KenyaStreetSim/NairobiWater") ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sh) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = sh;

            mat.SetColor("_DeepColor", deep);
            mat.SetColor("_ShallowColor", shallow);
            mat.SetColor("_SkyColor", sky);
            mat.SetFloat("_WaveScale", scale);
            mat.SetFloat("_WaveSpeed", speed);
            mat.SetFloat("_WaveStrength", 0.14f);
            mat.SetFloat("_Smoothness", 0.94f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // 1. Modern Nairobi Glass Curtain-Wall Tower (Upper Hill / Westlands GTC / Modern CBD)
        //    1 tile = 4 floors tall (14.0 m) x 6 bays wide (18.0 m)
        private static Material BakeGlassTowerMaterial()
        {
            const int sz = 512;
            var px = new Color32[sz * sz];
            var h = new float[sz * sz];
            int floors = 4, bays = 6;
            int fh = sz / floors, bw = sz / bays;

            for (int y = 0; y < sz; y++)
            {
                int fl = y / fh;
                int ly = y % fh;
                float vy = ly / (float)fh;
                for (int x = 0; x < sz; x++)
                {
                    int bay = x / bw;
                    int lx = x % bw;
                    float vx = lx / (float)bw;

                    bool spandrel = vy < 0.24f || vy > 0.95f;
                    bool mullionV = lx < 4 || lx >= bw - 3;
                    bool mullionSub = Mathf.Abs(lx - bw / 2) <= 1;
                    float rnd = Hash(bay, fl, 11);
                    float grain = (Hash(x, y, 17) - 0.5f) * 0.03f;

                    Color col;
                    float hv;
                    if (mullionV || (spandrel && (vy < 0.04f || vy > 0.22f)))
                    {
                        col = new Color(0.32f, 0.36f, 0.40f); // Brushed aluminum frame
                        hv = 0.85f;
                    }
                    else if (spandrel)
                    {
                        col = new Color(0.14f, 0.20f, 0.26f); // Opaque dark slate spandrel panel
                        hv = 0.65f;
                    }
                    else if (mullionSub)
                    {
                        col = new Color(0.24f, 0.28f, 0.33f);
                        hv = 0.72f;
                    }
                    else
                    {
                        // Reflective blue-slate office glass with subtle interior ceiling/blinds depth!
                        float skyGrad = Mathf.Lerp(0.12f, 0.34f, vy);
                        bool hasBlinds = rnd > 0.58f && vy > 0.55f;
                        bool litOffice = rnd < 0.22f && vy > 0.32f && vy < 0.78f;
                        col = new Color(
                            0.10f + skyGrad * 0.52f + (litOffice ? 0.14f : 0f) + (hasBlinds ? 0.11f : 0f),
                            0.18f + skyGrad * 0.68f + (litOffice ? 0.12f : 0f) + (hasBlinds ? 0.11f : 0f),
                            0.27f + skyGrad * 0.82f + (litOffice ? 0.05f : 0f) + (hasBlinds ? 0.10f : 0f));
                        hv = 0.20f;
                    }

                    col.r = Mathf.Clamp01(col.r + grain);
                    col.g = Mathf.Clamp01(col.g + grain);
                    col.b = Mathf.Clamp01(col.b + grain);
                    px[y * sz + x] = (Color32)col;
                    h[y * sz + x] = hv;
                }
            }
            var alb = SavePngTexture("NairobiOSM_GlassTower_Albedo.png", px, sz);
            var nrm = BuildNormalFromHeight(h, sz, 2.2f, "NairobiOSM_GlassTower_Normal.png");
            return CreateOrUpdateLitMat("NairobiOSM_GlassTower", alb, nrm, Color.white, 0.82f, 0.36f, 0.55f);
        }

        // 2. Classic Nairobi CBD Precast Stone/Concrete Office Tower (Kenyatta Ave / Moi Ave / Harambee Ave)
        private static Material BakeCbdConcreteOfficeMaterial()
        {
            const int sz = 512;
            var px = new Color32[sz * sz];
            var h = new float[sz * sz];
            int floors = 4, bays = 6;
            int fh = sz / floors, bw = sz / bays;

            for (int y = 0; y < sz; y++)
            {
                int fl = y / fh;
                int ly = y % fh;
                float vy = ly / (float)fh;
                for (int x = 0; x < sz; x++)
                {
                    int bay = x / bw;
                    int lx = x % bw;
                    float vx = lx / (float)bw;
                    float rnd = Hash(bay, fl, 29);
                    float stoneGrain = (Hash(x / 2, y / 2, 31) - 0.5f) * 0.05f;

                    bool floorSlab = vy < 0.30f || vy > 0.90f;
                    bool vertFin = vx < 0.13f || vx > 0.87f;
                    bool frame = !floorSlab && !vertFin && (vy < 0.34f || vy > 0.86f || vx < 0.17f || vx > 0.83f || Mathf.Abs(vx - 0.5f) < 0.025f);

                    Color col;
                    float hv;
                    if (vertFin)
                    {
                        col = new Color(0.75f, 0.70f, 0.62f); // Warm Nairobi precast concrete sun-breaker fin
                        hv = 0.95f;
                    }
                    else if (floorSlab)
                    {
                        // Subtle horizontal shadow overhang under upper slab
                        float shadow = vy > 0.86f ? 0.82f : (vy < 0.06f ? 0.88f : 1.0f);
                        col = new Color(0.72f * shadow, 0.67f * shadow, 0.59f * shadow);
                        hv = 0.78f;
                    }
                    else if (frame)
                    {
                        col = new Color(0.20f, 0.21f, 0.22f);
                        hv = 0.45f;
                    }
                    else
                    {
                        // Deep recessed smoked-bronze / charcoal Nairobi office glass
                        float tintVar = (rnd - 0.5f) * 0.08f;
                        bool curtain = rnd > 0.65f && vx > 0.52f;
                        col = new Color(
                            0.14f + tintVar + (curtain ? 0.16f : 0f),
                            0.17f + tintVar + (curtain ? 0.15f : 0f),
                            0.20f + tintVar + (curtain ? 0.12f : 0f));
                        hv = 0.12f;
                    }

                    col.r = Mathf.Clamp01(col.r + stoneGrain);
                    col.g = Mathf.Clamp01(col.g + stoneGrain);
                    col.b = Mathf.Clamp01(col.b + stoneGrain);
                    px[y * sz + x] = (Color32)col;
                    h[y * sz + x] = hv;
                }
            }
            var alb = SavePngTexture("NairobiOSM_CbdOffice_Albedo.png", px, sz);
            var nrm = BuildNormalFromHeight(h, sz, 2.6f, "NairobiOSM_CbdOffice_Normal.png");
            return CreateOrUpdateLitMat("NairobiOSM_CbdOffice", alb, nrm, Color.white, 0.34f, 0.08f, 0.70f);
        }

        // 3. Downtown CBD / River Rd / Luthuli / Tom Mboya Mixed Commercial Block
        private static Material BakeCommercialArcadeMaterial()
        {
            const int sz = 512;
            var px = new Color32[sz * sz];
            var h = new float[sz * sz];
            int floors = 4, bays = 5;
            int fh = sz / floors, bw = sz / bays;

            for (int y = 0; y < sz; y++)
            {
                int fl = y / fh;
                int ly = y % fh;
                float vy = ly / (float)fh;
                for (int x = 0; x < sz; x++)
                {
                    int bay = x / bw;
                    int lx = x % bw;
                    float vx = lx / (float)bw;
                    float rnd = Hash(bay, fl, 43);
                    float grain = (Hash(x / 2, y / 2, 47) - 0.5f) * 0.055f;

                    bool cornice = vy < 0.22f || vy > 0.92f;
                    bool pillar = vx < 0.14f || vx > 0.86f;
                    bool signBand = vy >= 0.06f && vy <= 0.18f && !pillar;

                    Color col;
                    float hv;
                    if (pillar)
                    {
                        col = new Color(0.66f, 0.60f, 0.53f);
                        hv = 0.85f;
                    }
                    else if (signBand && fl % 2 == 0)
                    {
                        // Subtle authentic Nairobi retail signage fascia colors (deep navy, emerald, maroon, ochre)
                        int ci = (bay + fl * 2) % 4;
                        col = ci == 0 ? new Color(0.12f, 0.34f, 0.22f)
                            : ci == 1 ? new Color(0.14f, 0.24f, 0.44f)
                            : ci == 2 ? new Color(0.56f, 0.18f, 0.16f)
                                      : new Color(0.68f, 0.48f, 0.14f);
                        hv = 0.88f;
                    }
                    else if (cornice)
                    {
                        col = new Color(0.63f, 0.58f, 0.51f);
                        hv = 0.72f;
                    }
                    else if (vy < 0.28f || vy > 0.86f || vx < 0.18f || vx > 0.82f)
                    {
                        col = new Color(0.24f, 0.25f, 0.26f);
                        hv = 0.45f;
                    }
                    else
                    {
                        col = new Color(0.13f + rnd * 0.09f, 0.16f + rnd * 0.09f, 0.19f + rnd * 0.09f);
                        hv = 0.15f;
                    }

                    col.r = Mathf.Clamp01(col.r + grain);
                    col.g = Mathf.Clamp01(col.g + grain);
                    col.b = Mathf.Clamp01(col.b + grain);
                    px[y * sz + x] = (Color32)col;
                    h[y * sz + x] = hv;
                }
            }
            var alb = SavePngTexture("NairobiOSM_CommercialArcade_Albedo.png", px, sz);
            var nrm = BuildNormalFromHeight(h, sz, 2.4f, "NairobiOSM_CommercialArcade_Normal.png");
            return CreateOrUpdateLitMat("NairobiOSM_CommercialArcade", alb, nrm, Color.white, 0.26f, 0.05f, 0.65f);
        }

        // 4. Kenyan Warm Sandstone / Terracotta Residential Apartments with Recessed Balconies
        private static Material BakeApartmentMaterial()
        {
            const int sz = 512;
            var px = new Color32[sz * sz];
            var h = new float[sz * sz];
            int floors = 4, bays = 4;
            int fh = sz / floors, bw = sz / bays;

            for (int y = 0; y < sz; y++)
            {
                int fl = y / fh;
                int ly = y % fh;
                float vy = ly / (float)fh;
                for (int x = 0; x < sz; x++)
                {
                    int bay = x / bw;
                    int lx = x % bw;
                    float vx = lx / (float)bw;
                    float rnd = Hash(bay, fl, 61);
                    float grain = (Hash(x / 2, y / 2, 67) - 0.5f) * 0.05f;

                    bool wall = vx < 0.18f || vx > 0.82f || vy < 0.26f || vy > 0.90f;
                    bool balconyRail = (bay % 2 == 0) && !wall && vy < 0.48f;

                    Color col;
                    float hv;
                    if (wall)
                    {
                        bool accentBand = vy < 0.10f;
                        col = accentBand ? new Color(0.68f, 0.45f, 0.34f) : new Color(0.80f, 0.72f, 0.60f);
                        hv = 0.85f;
                    }
                    else if (balconyRail)
                    {
                        // Recessed concrete parapet / steel grille railing
                        col = (lx % 6 < 2) ? new Color(0.22f, 0.22f, 0.24f) : new Color(0.64f, 0.56f, 0.46f);
                        hv = 0.70f;
                    }
                    else
                    {
                        // Shaded residential window + warm interior curtain tone
                        bool curtain = rnd > 0.5f;
                        col = curtain ? new Color(0.32f, 0.29f, 0.26f) : new Color(0.14f, 0.16f, 0.19f);
                        hv = 0.15f;
                    }

                    col.r = Mathf.Clamp01(col.r + grain);
                    col.g = Mathf.Clamp01(col.g + grain);
                    col.b = Mathf.Clamp01(col.b + grain);
                    px[y * sz + x] = (Color32)col;
                    h[y * sz + x] = hv;
                }
            }
            var alb = SavePngTexture("NairobiOSM_Apartment_Albedo.png", px, sz);
            var nrm = BuildNormalFromHeight(h, sz, 2.3f, "NairobiOSM_Apartment_Normal.png");
            return CreateOrUpdateLitMat("NairobiOSM_Apartment", alb, nrm, Color.white, 0.20f, 0.03f, 0.65f);
        }

        // 5. Industrial Area / Gikomba Stone & Corrugated Mabati Godowns
        private static Material BakeGodownMaterial()
        {
            const int sz = 512;
            var px = new Color32[sz * sz];
            var h = new float[sz * sz];

            for (int y = 0; y < sz; y++)
            {
                float vy = y / (float)sz;
                for (int x = 0; x < sz; x++)
                {
                    float vx = x / (float)sz;
                    float rib = Mathf.Sin(x * 0.65f) * 0.5f + 0.5f;
                    float grain = (Hash(x / 3, y / 3, 83) - 0.5f) * 0.06f;

                    Color col;
                    float hv;
                    if (vy < 0.42f)
                    {
                        // Nairobi dressed quarry stone lower wall + loading shutter bay
                        bool shutter = vx > 0.22f && vx < 0.78f && vy < 0.36f;
                        if (shutter)
                        {
                            float slat = Mathf.Sin(y * 1.1f) * 0.05f;
                            col = new Color(0.30f + slat, 0.34f + slat, 0.38f + slat);
                            hv = 0.40f;
                        }
                        else
                        {
                            col = new Color(0.56f, 0.53f, 0.48f);
                            hv = 0.75f;
                        }
                    }
                    else if (vy > 0.72f && vy < 0.86f && ((x / 32) % 2 == 0))
                    {
                        // Clerestory warehouse ventilation windows
                        col = new Color(0.16f, 0.20f, 0.24f);
                        hv = 0.20f;
                    }
                    else
                    {
                        // Corrugated industrial steel cladding
                        col = new Color(0.46f + rib * 0.10f, 0.49f + rib * 0.10f, 0.52f + rib * 0.10f);
                        hv = 0.55f + rib * 0.30f;
                    }

                    col.r = Mathf.Clamp01(col.r + grain);
                    col.g = Mathf.Clamp01(col.g + grain);
                    col.b = Mathf.Clamp01(col.b + grain);
                    px[y * sz + x] = (Color32)col;
                    h[y * sz + x] = hv;
                }
            }
            var alb = SavePngTexture("NairobiOSM_Godown_Albedo.png", px, sz);
            var nrm = BuildNormalFromHeight(h, sz, 2.5f, "NairobiOSM_Godown_Normal.png");
            return CreateOrUpdateLitMat("NairobiOSM_Godown", alb, nrm, Color.white, 0.30f, 0.22f, 0.70f);
        }

        // 6. Dedicated Ground-Floor Nairobi CBD Shopfront Arcade (4.5 m street level!)
        private static Material BakeShopfrontGroundMaterial()
        {
            const int sz = 512;
            var px = new Color32[sz * sz];
            var h = new float[sz * sz];
            int shops = 4;
            int sw = sz / shops;

            // Authentic muted real-world Nairobi CBD retail/bank arcade fascia tones (NO cartoon rainbow stripes!)
            Color[] fasciaPalette =
            {
                new Color(0.14f, 0.24f, 0.20f), // Deep charcoal-emerald bank/telecom fascia
                new Color(0.24f, 0.20f, 0.19f), // Dark bronze/sandstone shopfront trim
                new Color(0.15f, 0.20f, 0.28f), // Deep corporate slate-navy fascia
                new Color(0.32f, 0.27f, 0.21f), // Warm travertine limestone cornice
            };

            for (int y = 0; y < sz; y++)
            {
                float vy = y / (float)sz;
                for (int x = 0; x < sz; x++)
                {
                    int shop = x / sw;
                    int lx = x % sw;
                    float vx = lx / (float)sw;
                    float grain = (Hash(x / 2, y / 2, 97) - 0.5f) * 0.045f;

                    Color col;
                    float hv;
                    if (vx < 0.10f || vx > 0.90f)
                    {
                        // Textured Nairobi granite/precast arcade pilaster column
                        col = new Color(0.58f, 0.55f, 0.50f);
                        hv = 0.94f;
                    }
                    else if (vy > 0.85f)
                    {
                        // Cantilevered concrete rain canopy slab with deep shadow crease underneath
                        float shade = vy < 0.88f ? 0.62f : 1.0f;
                        col = new Color(0.54f * shade, 0.52f * shade, 0.49f * shade);
                        hv = 0.96f;
                    }
                    else if (vy > 0.70f)
                    {
                        // Subtle architectural signage fascia with thin metallic top/bottom trim
                        bool trim = vy < 0.72f || vy > 0.83f;
                        col = trim ? new Color(0.38f, 0.39f, 0.41f) : fasciaPalette[shop % fasciaPalette.Length];
                        hv = 0.82f;
                    }
                    else if (vy < 0.09f)
                    {
                        // Dark granite sidewalk kickplate plinth
                        col = new Color(0.22f, 0.22f, 0.23f);
                        hv = 0.75f;
                    }
                    else
                    {
                        // Realistic dark-tinted aluminum-framed CBD retail display glass & entrance doorway
                        bool mullion = Mathf.Abs(vx - 0.34f) < 0.02f || Mathf.Abs(vx - 0.66f) < 0.02f || Mathf.Abs(vy - 0.58f) < 0.015f;
                        if (mullion)
                        {
                            col = new Color(0.30f, 0.32f, 0.34f);
                            hv = 0.62f;
                        }
                        else
                        {
                            bool door = vx > 0.36f && vx < 0.64f && vy < 0.58f;
                            float refl = Mathf.Lerp(0.08f, 0.22f, vy);
                            col = door
                                ? new Color(0.08f, 0.10f, 0.12f)
                                : new Color(0.11f + refl * 0.7f, 0.15f + refl * 0.8f, 0.19f + refl * 0.9f);
                            hv = 0.15f;
                        }
                    }

                    col.r = Mathf.Clamp01(col.r + grain);
                    col.g = Mathf.Clamp01(col.g + grain);
                    col.b = Mathf.Clamp01(col.b + grain);
                    px[y * sz + x] = (Color32)col;
                    h[y * sz + x] = hv;
                }
            }
            var alb = SavePngTexture("NairobiOSM_Shopfront_Albedo.png", px, sz);
            var nrm = BuildNormalFromHeight(h, sz, 2.5f, "NairobiOSM_Shopfront_Normal.png");
            return CreateOrUpdateLitMat("NairobiOSM_ShopfrontGround", alb, nrm, Color.white, 0.45f, 0.08f, 0.65f);
        }

        private static Material BakeRoofConcreteMaterial()
        {
            const int sz = 256;
            var px = new Color32[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float g1 = Hash(x / 4, y / 4, 101) * 0.08f;
                    float g2 = Hash(x, y, 103) * 0.05f;
                    bool seam = (x % 64 == 0) || (y % 64 == 0);
                    float v = (seam ? 0.28f : 0.38f) + g1 + g2;
                    px[y * sz + x] = (Color32)new Color(v, v * 0.98f, v * 0.95f);
                }
            }
            var alb = SavePngTexture("NairobiOSM_RoofConcrete_Albedo.png", px, sz);
            return CreateOrUpdateLitMat("NairobiOSM_RoofConcrete", alb, null, Color.white, 0.12f, 0.0f);
        }
    }
}

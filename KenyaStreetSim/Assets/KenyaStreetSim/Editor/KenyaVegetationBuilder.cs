using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace KenyaStreetSim.Editor
{
    /// <summary>
    /// High-performance Batched National Republic of Kenya Photoreal Botanical Vegetation & Forest Builder!
    /// Uses genuine sculpted Blender 5.3 organic branching 3D trees & high-res alpha-cutout botanical foliage
    /// (Umbrella Acacia, Feathery Highland Pine/Cypress, Kakamega Tropical Rainforest Giant, Coastal Curved
    /// Coconut Palm w/ Coconuts, Tsavo Fluted Baobab, Nairobi Flowering Jacaranda, Lush Grass & Sugarcane),
    /// merged per material into crisp UInt32 static chunk meshes (60+ FPS across all 41 towns!).
    /// </summary>
    public static class KenyaVegetationBuilder
    {
        private const string VegMeshFolder = "Assets/KenyaStreetSim/Meshes/Vegetation";
        private const string RealTreesFolder = "Assets/KenyaStreetSim/ImportedModels/KenyaRealTrees";
        private const string FloraTexFolder = "Assets/KenyaStreetSim/Textures/Flora";

        public static int BuildAllKenyanVegetationAndForests(Transform worldParent, Collider terrainCollider)
        {
            if (!Directory.Exists(VegMeshFolder))
            {
                Directory.CreateDirectory(VegMeshFolder);
            }

            ConfigureFloraTextures();

            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            var root = new GameObject("Kenya_Authentic_Forests_And_Vegetation").transform;
            root.SetParent(worldParent, false);

            var texBark = AssetDatabase.LoadAssetAtPath<Texture2D>($"{KenyaPbrTextureGenerator.TexFolder}/CC0_PBR/CC0_Bark_Albedo.jpg")
                       ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{KenyaPbrTextureGenerator.TexFolder}/Bark_Albedo.png");
            var texBarkNrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{KenyaPbrTextureGenerator.TexFolder}/CC0_PBR/CC0_Bark_Normal.jpg")
                          ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{KenyaPbrTextureGenerator.TexFolder}/Bark_Normal.png");

            // High-res botanical alpha-cutout leaf sprites (fall back gracefully to LeafCluster if missing)
            var texFallbackLeaf = AssetDatabase.LoadAssetAtPath<Texture2D>($"{KenyaPbrTextureGenerator.TexFolder}/LeafCluster_Albedo.png");
            var texAcaciaLeaf   = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FloraTexFolder}/Foliage_Acacia_Canopy.png") ?? texFallbackLeaf;
            var texPineLeaf     = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FloraTexFolder}/Foliage_Pine_Bough.png") ?? texFallbackLeaf;
            var texBroadLeaf    = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FloraTexFolder}/Foliage_Broadleaf_Branch.png") ?? texFallbackLeaf;
            var texPalmLeaf     = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FloraTexFolder}/Foliage_Palm_Frond.png") ?? texFallbackLeaf;
            var texJacaranda    = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FloraTexFolder}/Foliage_Jacaranda_Blossom.png") ?? texFallbackLeaf;
            var texSugarcane    = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FloraTexFolder}/Foliage_Sugarcane_Stalk.png") ?? texFallbackLeaf;
            var texTeaNrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{KenyaPbrTextureGenerator.TexFolder}/CC0_PBR/ACG_KenyaHighlandGrass_Normal.jpg")
                         ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{KenyaPbrTextureGenerator.TexFolder}/TerrainMicroDetail_Normal.png")
                         ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{KenyaPbrTextureGenerator.TexFolder}/Murram_Normal.png");

            // Load ALL 6 Photoreal Sculpted Blender 5.3 Botanical 3D Trees!
            ExtractRealTreePair($"{RealTreesFolder}/Kenya_Tree_Acacia_Real.glb",     "RealAcacia",     out Mesh acaciaTrunk,     out Mesh acaciaCrown);
            ExtractRealTreePair($"{RealTreesFolder}/Kenya_Tree_Pine_Real.glb",       "RealPine",       out Mesh coniferTrunk,    out Mesh coniferCrown);
            ExtractRealTreePair($"{RealTreesFolder}/Kenya_Tree_Rainforest_Real.glb", "RealRainforest", out Mesh rainTrunk,       out Mesh rainCrown);
            ExtractRealTreePair($"{RealTreesFolder}/Kenya_Tree_Palm_Real.glb",       "RealPalm",       out Mesh palmTrunk,       out Mesh palmCrown);
            ExtractRealTreePair($"{RealTreesFolder}/Kenya_Tree_Baobab_Real.glb",     "RealBaobab",     out Mesh baobabTrunk,     out Mesh baobabCrown);
            ExtractRealTreePair($"{RealTreesFolder}/Kenya_Tree_Jacaranda_Real.glb",  "RealJacaranda",  out Mesh jacarandaTrunk,  out Mesh jacarandaCrown);

            if (acaciaTrunk == null) acaciaTrunk = KenyaSculptedMeshFactory.TreeTrunkMesh;
            if (acaciaCrown == null) acaciaCrown = KenyaSculptedMeshFactory.TreeFoliageMesh;
            if (coniferTrunk == null) coniferTrunk = KenyaSculptedMeshFactory.ConiferTrunkMesh;
            if (coniferCrown == null) coniferCrown = KenyaSculptedMeshFactory.ConiferCrownMesh;
            if (rainTrunk == null) rainTrunk = KenyaSculptedMeshFactory.RainforestTrunkMesh;
            if (rainCrown == null) rainCrown = KenyaSculptedMeshFactory.RainforestCrownMesh;
            if (palmTrunk == null) palmTrunk = KenyaSculptedMeshFactory.PalmTrunkMesh;
            if (palmCrown == null) palmCrown = KenyaSculptedMeshFactory.PalmCrownMesh;
            if (baobabTrunk == null) baobabTrunk = KenyaSculptedMeshFactory.BaobabTrunkMesh;
            if (baobabCrown == null) baobabCrown = KenyaSculptedMeshFactory.BaobabCrownMesh;
            if (jacarandaTrunk == null) jacarandaTrunk = acaciaTrunk;
            if (jacarandaCrown == null) jacarandaCrown = acaciaCrown;

            Mesh grassTuftMesh = ExtractSingleBlenderMesh("Assets/KenyaStreetSim/ImportedModels/KenyaRealismPack/Kenya_Grass_Tuft_Cluster.glb", "BlenderKenyaGrassTuft");
            Material matRoadGrass    = MakeMat("Veg_RoadsideGrass3D", urpLit, new Color(0.24f, 0.42f, 0.14f), 0.12f, 0f, null, texTeaNrm, new Vector2(2f, 2f), false);
            Material matSavannaGrass = MakeMat("Veg_SavannaGrass3D",  urpLit, new Color(0.46f, 0.42f, 0.19f), 0.10f, 0f, null, texTeaNrm, new Vector2(2f, 2f), false);

            // Photoreal Kenyan bark & botanical alpha-clipped double-sided leaf materials!
            Material matAcaciaBark  = MakeMat("Veg_AcaciaBark",     urpLit, new Color(0.76f, 0.70f, 0.62f), 0.08f, 0f, texBark, texBarkNrm, new Vector2(1f, 3f), false);
            Material matConiferBark = MakeMat("Veg_ConiferBark",    urpLit, new Color(0.56f, 0.42f, 0.32f), 0.08f, 0f, texBark, texBarkNrm, new Vector2(1f, 4f), false);
            Material matBaobabBark  = MakeMat("Veg_BaobabBark",     urpLit, new Color(0.72f, 0.66f, 0.60f), 0.12f, 0f, texBark, texBarkNrm, new Vector2(2f, 2f), false);
            Material matAcaciaLeaf  = MakeMat("Veg_AcaciaLeaf",     urpLit, new Color(0.95f, 0.98f, 0.90f), 0.14f, 0f, texAcaciaLeaf, null, Vector2.one, true, 0.34f);
            Material matConiferLeaf = MakeMat("Veg_ConiferNeedles", urpLit, new Color(0.92f, 0.98f, 0.92f), 0.14f, 0f, texPineLeaf,   null, Vector2.one, true, 0.32f);
            Material matRainLeaf    = MakeMat("Veg_RainforestLeaf", urpLit, new Color(0.92f, 0.98f, 0.92f), 0.18f, 0f, texBroadLeaf,  null, Vector2.one, true, 0.34f);
            Material matPalmLeaf    = MakeMat("Veg_CoastalPalmLeaf",urpLit, new Color(0.96f, 1.00f, 0.92f), 0.22f, 0f, texPalmLeaf,   null, Vector2.one, true, 0.34f);
            Material matJacarandaLf = MakeMat("Veg_JacarandaLeaf",  urpLit, Color.white,                    0.16f, 0f, texJacaranda,  null, Vector2.one, true, 0.32f);
            Material matSugarcane   = MakeMat("Veg_SugarcaneGreen", urpLit, new Color(0.92f, 1.00f, 0.86f), 0.18f, 0f, texSugarcane,  null, Vector2.one, true, 0.34f);
            Material matTeaDark     = MakeMat("Veg_TeaPluckedDark", urpLit, new Color(0.14f, 0.38f, 0.13f), 0.14f, 0f, null, texTeaNrm, new Vector2(5f, 2f), false);
            Material matTeaBright   = MakeMat("Veg_TeaPluckedBright",urpLit, new Color(0.21f, 0.48f, 0.17f), 0.16f, 0f, null, texTeaNrm, new Vector2(5f, 2f), false);
            Material matSignGreen   = MakeMat("Veg_ForestSign",     urpLit, new Color(0.08f, 0.36f, 0.18f), 0.38f, 0.08f, null, null, Vector2.one, false);
            Material matSignSteel   = MakeMat("Veg_SignPost",       urpLit, new Color(0.24f, 0.27f, 0.31f), 0.55f, 0.72f, null, null, Vector2.one, false);

            var buckets = new Dictionary<Material, List<CombineInstance>>();
            int totalInstances = 0;

            void AddInst(Mesh mesh, Material mat, Matrix4x4 mtx)
            {
                if (mesh == null || mat == null) return;
                if (!buckets.TryGetValue(mat, out var list))
                {
                    list = new List<CombineInstance>(512);
                    buckets[mat] = list;
                }
                list.Add(new CombineInstance { mesh = mesh, transform = mtx });
            }

            float SampleGroundY(float x, float z)
            {
                if (terrainCollider != null)
                {
                    var ray = new Ray(new Vector3(x, 220f, z), Vector3.down);
                    if (terrainCollider.Raycast(ray, out RaycastHit hit, 320f))
                    {
                        return hit.point.y;
                    }
                }
                return KenyaNetworkData.GetElevationAt(x, z);
            }

            // Collect ALL Bus Stations, Highway Hotels, Schools, Petrol Stations, City Side-Avenues & Flyovers
            // so ZERO trees/boulders ever grow on roads, Mombasa approaches, or concrete aprons!
            var infraClearZones = new List<(Vector2 xz, float r)>(192);
            foreach (var h in Object.FindObjectsByType<KenyaMealStopZone>(FindObjectsInactive.Include))
                infraClearZones.Add((new Vector2(h.transform.position.x, h.transform.position.z), 38f));
            foreach (var s in Object.FindObjectsByType<KenyaSchoolCrossingZone>(FindObjectsInactive.Include))
                infraClearZones.Add((new Vector2(s.transform.position.x, s.transform.position.z), 32f));
            foreach (var b in Object.FindObjectsByType<BusStageZone>(FindObjectsInactive.Include))
                infraClearZones.Add((new Vector2(b.transform.position.x, b.transform.position.z), KenyaEnaTerminalBuilder.IsFlagshipHub(b.stageIndex) ? 62f : 44f));
            foreach (var f in Object.FindObjectsByType<KenyaFuelStationZone>(FindObjectsInactive.Include))
                infraClearZones.Add((new Vector2(f.transform.position.x, f.transform.position.z), 30f));
            foreach (var g in Object.FindObjectsByType<KenyaServiceGarageZone>(FindObjectsInactive.Include))
                infraClearZones.Add((new Vector2(g.transform.position.x, g.transform.position.z), 34f));
            if (worldParent != null)
            {
                foreach (var tr in worldParent.GetComponentsInChildren<Transform>(true))
                {
                    if (tr == null) continue;
                    string n = tr.name;
                    if (n.StartsWith("CitySideAvenue_"))
                    {
                        // Protect the full 112m side-avenue length along its local +Z axis!
                        for (float d = 10f; d <= 105f; d += 24f)
                        {
                            Vector3 wp = tr.TransformPoint(new Vector3(0f, 0f, d));
                            infraClearZones.Add((new Vector2(wp.x, wp.z), 22f));
                        }
                    }
                    else if (n.StartsWith("SuperhighwayFlyover_") || n.StartsWith("MetallicFootbridge_") || n == "Mombasa_Iconic_Tusks_Arch")
                    {
                        infraClearZones.Add((new Vector2(tr.position.x, tr.position.z), 34f));
                    }
                }
            }

            bool CanPlaceFlora(Vector2 xz, float roadClearance, float hubClearance = 46f)
            {
                float safeRoad = Mathf.Max(roadClearance, 10.5f);
                if (KenyaNetworkData.DistanceToAnyTarmacEdge(xz) < safeRoad) return false;
                if (!KenyaNetworkData.IsClearOfAllRoundabouts(xz, 28f)) return false;
                for (int ic = 0; ic < infraClearZones.Count; ic++)
                    if (Vector2.Distance(xz, infraClearZones[ic].xz) < infraClearZones[ic].r) return false;
                for (int i = 0; i < KenyaNetworkData.Hubs.Length; i++)
                {
                    float r = KenyaNetworkData.Hubs[i].tier == KenyaNetworkData.TownTier.MajorCity ? hubClearance + 18f : hubClearance;
                    if (Vector2.Distance(xz, KenyaNetworkData.Hubs[i].xz) < r) return false;
                }
                Vector2[] airports =
                {
                    KenyaNetworkData.ScaleXZ(  135f,  -45f),
                    KenyaNetworkData.ScaleXZ(-1615f,  915f),
                    KenyaNetworkData.ScaleXZ(-1075f, 1085f),
                    KenyaNetworkData.ScaleXZ(  840f, -455f)
                };
                for (int a = 0; a < airports.Length; a++)
                    if (Vector2.Distance(xz, airports[a]) < 95f) return false;
                return true;
            }

            float ms = KenyaNetworkData.MapScale;
            var rng = new System.Random(2541963);

            // Solid static tree trunk colliders container so hitting any roadside/forest tree physically stops the bus!
            var trunkColliderRoot = new GameObject("SolidTreeTrunkColliders").transform;
            trunkColliderRoot.SetParent(root, false);
            trunkColliderRoot.gameObject.isStatic = true;
            int trunkColCount = 0;

            void AddSolidTreeTrunk(Vector2 xz, float groundY, float scale)
            {
                var colGo = new GameObject($"TreeTrunkCol_{trunkColCount++}");
                colGo.transform.SetParent(trunkColliderRoot, false);
                colGo.transform.position = new Vector3(xz.x, groundY, xz.y);
                colGo.isStatic = true;
                var cap = colGo.AddComponent<CapsuleCollider>();
                cap.center = new Vector3(0f, 2.3f, 0f);
                cap.radius = Mathf.Clamp(0.42f * scale, 0.32f, 0.72f);
                cap.height = 4.6f;
            }

            // =========================================================================
            // 1. CONTINUOUS SCULPTED 3D KERICHO / CHEBILAT / SOTIK / KAPLONG / BOMET / KISII TEA PLANTATIONS!
            // =========================================================================
            (string estateName, Vector2 center, float halfX, float halfZ, float yawDeg)[] teaEstates =
            {
                ("KERICHO HIGHLAND TEA ESTATES",     new Vector2(-1010f, 470f), 72f, 54f,  16f),
                ("KERICHO NORTH TEA ESTATES",        new Vector2( -940f, 600f), 68f, 52f, -24f),
                ("KERICHO WEST TEA HILLS",           new Vector2(-1155f, 525f), 66f, 48f,  30f),
                ("KAPLONG – BOMET TEA GARDENS",      new Vector2(-1015f, 295f), 70f, 48f, -10f),
                ("SOTIK HIGHLAND TEA BELT",          new Vector2(-1200f, 305f), 62f, 45f,   8f),
                ("CHEBILAT & NYAMIRA TEA ESTATES",   new Vector2(-1305f, 285f), 72f, 52f, -14f),
                ("CHEBILAT – SONDU TEA RIDGE",       new Vector2(-1355f, 365f), 58f, 44f,  24f),
                ("KEROKA – KISII HILLSIDE TEA",      new Vector2(-1480f, 265f), 56f, 42f, -18f),
            };

            for (int e = 0; e < teaEstates.Length; e++)
            {
                var es = teaEstates[e];
                Quaternion rot = Quaternion.Euler(0f, es.yawDeg, 0f);
                bool signPlaced = false;

                for (float lx = -es.halfX; lx <= es.halfX; lx += 4.6f)
                {
                    int rowIdx = Mathf.RoundToInt((lx + es.halfX) / 4.6f);
                    for (float lz = -es.halfZ; lz <= es.halfZ; lz += 9.6f)
                    {
                        Vector3 off = rot * new Vector3(lx, 0f, lz);
                        Vector2 wp = es.center * ms + new Vector2(off.x, off.z);
                        if (!CanPlaceFlora(wp, roadClearance: 13.5f, hubClearance: 36f)) continue;

                        float gy = SampleGroundY(wp.x, wp.y);
                        Vector3 fwdOff = rot * new Vector3(0f, 0f, 4.0f);
                        Vector3 rgtOff = rot * new Vector3(2.0f, 0f, 0f);
                        float gyFwd = SampleGroundY(wp.x + fwdOff.x, wp.y + fwdOff.z);
                        float gyRgt = SampleGroundY(wp.x + rgtOff.x, wp.y + rgtOff.z);
                        float pitch = -Mathf.Atan2(gyFwd - gy, 4.0f) * Mathf.Rad2Deg;
                        float roll  =  Mathf.Atan2(gyRgt - gy, 2.0f) * Mathf.Rad2Deg;

                        Quaternion hedgeRot = rot * Quaternion.Euler(pitch, 0f, roll);
                        Vector3 scl = new Vector3(1.04f, 0.92f + (float)rng.NextDouble() * 0.25f, 1.02f);
                        Material teaMat = ((rowIdx + e) % 2 == 0) ? matTeaDark : matTeaBright;
                        AddInst(KenyaSculptedMeshFactory.TeaHedgeSegmentMesh, teaMat, Matrix4x4.TRS(new Vector3(wp.x, gy - 0.10f, wp.y), hedgeRot, scl));
                        totalInstances++;

                        // Occasional towering Grevillea / Highland Shade Tree above the manicured tea rows
                        if (rng.NextDouble() < 0.042)
                        {
                            float ts = 0.95f + (float)rng.NextDouble() * 0.40f;
                            Quaternion trRot = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                            Matrix4x4 trM = Matrix4x4.TRS(new Vector3(wp.x, gy - 0.20f, wp.y), trRot, Vector3.one * ts);
                            AddInst(acaciaTrunk, matAcaciaBark, trM);
                            AddInst(acaciaCrown, matAcaciaLeaf, trM);
                            AddSolidTreeTrunk(wp, gy, ts);
                            totalInstances++;
                        }

                        if (!signPlaced && KenyaNetworkData.DistanceToAnyTarmacEdge(wp) < 34f)
                        {
                            signPlaced = true;
                            BuildReserveSign(root, new Vector3(wp.x, gy, wp.y), es.yawDeg, es.estateName, matSignGreen, matSignSteel);
                        }
                    }
                }
            }

            // =========================================================================
            // 2. MAJOR KENYAN MONTANE, RAINFOREST & COASTAL FOREST RESERVES
            // =========================================================================
            (string forestName, Vector2 center, float radiusX, float radiusZ, int treeCount, int kind)[] forestReserves =
            {
                ("KARURA FOREST RESERVE",           new Vector2(  -28f,  295f), 110f, 115f, 110, 0),
                ("NGONG & ESCARPMENT FOREST",       new Vector2( -135f,  235f), 115f, 105f, 100, 0),
                ("THIKA HIGHLAND WOODLANDS",        new Vector2(  185f,  355f), 105f, 110f,  80, 0),
                ("MAU FOREST COMPLEX — WATER TOWER",new Vector2( -755f,  660f), 165f, 145f, 160, 0),
                ("SOUTH-WEST MAU FOREST",           new Vector2( -845f,  435f), 155f, 140f, 145, 0),
                ("MAU SUMMIT / MOLO HIGHLANDS",     new Vector2( -670f,  810f), 140f, 115f, 115, 0),
                ("TIMBOROA FOREST RESERVE (2,700M)",new Vector2( -855f,  955f), 150f, 155f, 160, 0),
                ("TIMBOROA – ELDORET PINES",        new Vector2( -955f, 1065f), 130f, 115f, 100, 0),
                ("KAKAMEGA TROPICAL RAINFOREST",    new Vector2(-1325f, 1155f), 165f, 175f, 165, 1),
                ("VIHIGA – KAKAMEGA FOREST BELT",   new Vector2(-1430f, 1065f), 125f, 125f, 100, 1),
                ("WEBUYE – KITALE CHERANGANI HILLS",new Vector2(-1085f, 1415f), 155f, 135f, 105, 0),
                ("ARABUKO-SOKOKE COASTAL FOREST",   new Vector2( 1165f,  -55f), 135f, 145f, 135, 2),
            };

            for (int f = 0; f < forestReserves.Length; f++)
            {
                var fr = forestReserves[f];
                bool signPlaced = false;

                for (int t = 0; t < fr.treeCount; t++)
                {
                    float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                    float rad = Mathf.Sqrt((float)rng.NextDouble());
                    Vector2 wp = fr.center * ms + new Vector2(Mathf.Cos(ang) * fr.radiusX * 1.45f * rad, Mathf.Sin(ang) * fr.radiusZ * 1.45f * rad);
                    if (!CanPlaceFlora(wp, roadClearance: 9.5f, hubClearance: 42f)) continue;

                    float gy = SampleGroundY(wp.x, wp.y);
                    float yaw = (float)(rng.NextDouble() * 360.0);
                    float scl = 0.85f + (float)rng.NextDouble() * 0.48f;
                    Matrix4x4 m = Matrix4x4.TRS(new Vector3(wp.x, gy - 0.25f, wp.y), Quaternion.Euler(0f, yaw, 0f), Vector3.one * scl);

                    if (fr.kind == 0)
                    {
                        if (rng.NextDouble() < 0.78)
                        {
                            AddInst(coniferTrunk, matConiferBark, m);
                            AddInst(coniferCrown, matConiferLeaf, m);
                        }
                        else
                        {
                            AddInst(rainTrunk, matAcaciaBark, m);
                            AddInst(rainCrown, matRainLeaf, m);
                        }
                    }
                    else if (fr.kind == 1)
                    {
                        AddInst(rainTrunk, matAcaciaBark, m);
                        AddInst(rainCrown, matRainLeaf, m);
                    }
                    else
                    {
                        if (rng.NextDouble() < 0.58)
                        {
                            AddInst(rainTrunk, matAcaciaBark, m);
                            AddInst(rainCrown, matRainLeaf, m);
                        }
                        else
                        {
                            AddInst(palmTrunk, matAcaciaBark, m);
                            AddInst(palmCrown, matPalmLeaf, m);
                        }
                    }
                    AddSolidTreeTrunk(wp, gy, scl);
                    totalInstances++;

                    if (!signPlaced && KenyaNetworkData.DistanceToAnyTarmacEdge(wp) < 26f)
                    {
                        signPlaced = true;
                        BuildReserveSign(root, new Vector3(wp.x, gy, wp.y), yaw % 180f, fr.forestName, matSignGreen, matSignSteel);
                    }
                }
            }

            // =========================================================================
            // 3. DENSE LUSH KENYAN SUGARCANE PLANTATIONS (AWENDO, MUHORONI & MUMIAS!)
            // =========================================================================
            (string beltName, Vector2 center, float halfX, float halfZ, float yawDeg)[] caneBelts =
            {
                ("AWENDO SOUTH NYANZA SUGAR BELT", new Vector2(-1658f, -205f), 85f, 95f,  -5f),
                ("MUHORONI – NYANDO SUGAR PLAINS", new Vector2(-1205f,  630f), 78f, 68f, -34f),
                ("MUMIAS – BUNGOMA SUGAR BELT",    new Vector2(-1555f, 1125f), 82f, 88f, -14f),
            };
            for (int c = 0; c < caneBelts.Length; c++)
            {
                var cb = caneBelts[c];
                Quaternion rot = Quaternion.Euler(0f, cb.yawDeg, 0f);
                bool signPlaced = false;
                for (float lx = -cb.halfX; lx <= cb.halfX; lx += 8.2f)
                {
                    for (float lz = -cb.halfZ; lz <= cb.halfZ; lz += 8.2f)
                    {
                        if (rng.NextDouble() < 0.14) continue;
                        Vector3 off = rot * new Vector3(lx + (float)(rng.NextDouble() * 2.4 - 1.2), 0f, lz + (float)(rng.NextDouble() * 2.4 - 1.2));
                        Vector2 wp = cb.center * ms + new Vector2(off.x, off.z);
                        if (!CanPlaceFlora(wp, roadClearance: 9.5f, hubClearance: 36f)) continue;

                        float gy = SampleGroundY(wp.x, wp.y);
                        float scl = 1.05f + (float)rng.NextDouble() * 0.45f;
                        Matrix4x4 m = Matrix4x4.TRS(new Vector3(wp.x, gy - 0.12f, wp.y), Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f), new Vector3(scl * 1.15f, scl * 1.12f, scl * 1.15f));
                        AddInst(KenyaSculptedMeshFactory.SugarcaneClusterMesh, matSugarcane, m);
                        totalInstances++;

                        if (!signPlaced && KenyaNetworkData.DistanceToAnyTarmacEdge(wp) < 28f)
                        {
                            signPlaced = true;
                            BuildReserveSign(root, new Vector3(wp.x, gy, wp.y), cb.yawDeg, cb.beltName, matSignGreen, matSignSteel);
                        }
                    }
                }
            }

            // =========================================================================
            // 4. CORRIDOR-SIDE BOTANICAL 3D TREES ACROSS ALL 15 HIGHWAYS!
            // =========================================================================
            for (int h = 0; h < KenyaNetworkData.Highways.Length; h++)
            {
                var pts = KenyaNetworkData.SampleHighway(KenyaNetworkData.Highways[h], 44f);
                for (int i = 1; i < pts.Count - 1; i++)
                {
                    Vector3 p = pts[i];
                    if (h == 0 && p.z < 165f * ms) continue;

                    Vector3 fwd = pts[i + 1] - pts[i - 1]; fwd.y = 0f;
                    if (fwd.sqrMagnitude < 0.01f) continue;
                    fwd.Normalize();
                    Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                    float bx = p.x / ms;
                    float bz = p.z / ms;
                    bool isCoast = (bx > 820f && bz < 220f && p.y < 16f);
                    bool isTsavo = (bx > 210f && bx <= 840f && bz < 120f);
                    // Restrict Lake Victoria palms strictly to warm low lakefront plains (never in 1,700m cool Kisii hills!)
                    bool isLakeShore = (p.y < 14f && bx < -1420f && bz > -260f && bz < 920f);
                    bool isMontaneForest = (bx > -990f && bx < -640f && bz > 650f && bz < 1120f) || (bx > -170f && bx < 160f && bz > 195f && bz < 460f);
                    bool isKakamega = (bx < -1180f && bx > -1520f && bz > 940f && bz < 1420f);
                    bool isGusiiOrTeaHighland = !isLakeShore && ((bx > -1675f && bx < -920f && bz > 10f && bz < 620f) || p.y > 38f);

                    for (int side = -1; side <= 1; side += 2)
                    {
                        for (int layer = 0; layer < 2; layer++)
                        {
                            if (rng.NextDouble() < (layer == 0 ? 0.24 : 0.48)) continue;
                            float lat = (layer == 0 ? 15.5f : 38f) + (float)rng.NextDouble() * (layer == 0 ? 16f : 42f);
                            Vector3 tp = p + right * (side * lat);
                            Vector2 wp = new Vector2(tp.x, tp.z);
                            if (!CanPlaceFlora(wp, roadClearance: 7.5f, hubClearance: 42f)) continue;

                            float gy = SampleGroundY(wp.x, wp.y);
                            float yaw = (float)(rng.NextDouble() * 360.0);
                            float scl = 0.88f + (float)rng.NextDouble() * 0.46f;
                            Matrix4x4 m = Matrix4x4.TRS(new Vector3(wp.x, gy - 0.20f, wp.y), Quaternion.Euler(0f, yaw, 0f), Vector3.one * scl);

                            if (isCoast)
                            {
                                if (rng.NextDouble() < 0.74)
                                {
                                    AddInst(palmTrunk, matAcaciaBark, m);
                                    AddInst(palmCrown, matPalmLeaf, m);
                                }
                                else
                                {
                                    AddInst(baobabTrunk, matBaobabBark, m);
                                    AddInst(baobabCrown, matAcaciaLeaf, m);
                                }
                            }
                            else if (isTsavo)
                            {
                                if (rng.NextDouble() < 0.28)
                                {
                                    AddInst(baobabTrunk, matBaobabBark, m);
                                    AddInst(baobabCrown, matAcaciaLeaf, m);
                                }
                                else
                                {
                                    AddInst(acaciaTrunk, matAcaciaBark, m);
                                    AddInst(acaciaCrown, matAcaciaLeaf, m);
                                }
                            }
                            else if (isLakeShore)
                            {
                                if (rng.NextDouble() < 0.56)
                                {
                                    AddInst(palmTrunk, matAcaciaBark, m);
                                    AddInst(palmCrown, matPalmLeaf, m);
                                }
                                else
                                {
                                    AddInst(acaciaTrunk, matAcaciaBark, m);
                                    AddInst(acaciaCrown, matAcaciaLeaf, m);
                                }
                            }
                            else if (isMontaneForest)
                            {
                                if (rng.NextDouble() < 0.85)
                                {
                                    AddInst(coniferTrunk, matConiferBark, m);
                                    AddInst(coniferCrown, matConiferLeaf, m);
                                }
                                else
                                {
                                    AddInst(jacarandaTrunk, matAcaciaBark, m);
                                    AddInst(jacarandaCrown, matJacarandaLf, m);
                                }
                            }
                            else if (isKakamega)
                            {
                                AddInst(rainTrunk, matAcaciaBark, m);
                                AddInst(rainCrown, matRainLeaf, m);
                            }
                            else if (isGusiiOrTeaHighland)
                            {
                                // Kisii / Keroka / Kericho / Bomet / Limuru: lush highland eucalyptus/pine, rainforest & jacaranda!
                                double rollH = rng.NextDouble();
                                if (rollH < 0.42)
                                {
                                    AddInst(coniferTrunk, matConiferBark, m);
                                    AddInst(coniferCrown, matConiferLeaf, m);
                                }
                                else if (rollH < 0.86)
                                {
                                    AddInst(rainTrunk, matAcaciaBark, Matrix4x4.TRS(new Vector3(wp.x, gy - 0.20f, wp.y), Quaternion.Euler(0f, yaw, 0f), Vector3.one * (scl * 0.82f)));
                                    AddInst(rainCrown, matRainLeaf, Matrix4x4.TRS(new Vector3(wp.x, gy - 0.20f, wp.y), Quaternion.Euler(0f, yaw, 0f), Vector3.one * (scl * 0.82f)));
                                }
                                else
                                {
                                    AddInst(jacarandaTrunk, matAcaciaBark, m);
                                    AddInst(jacarandaCrown, matJacarandaLf, m);
                                }
                            }
                            else
                            {
                                // Mix East African Umbrella Acacias with occasional blooming purple Jacarandas & Broadleaf shade trees!
                                double rollTree = rng.NextDouble();
                                if (rollTree < 0.68)
                                {
                                    AddInst(acaciaTrunk, matAcaciaBark, m);
                                    AddInst(acaciaCrown, matAcaciaLeaf, m);
                                }
                                else if (rollTree < 0.84)
                                {
                                    AddInst(rainTrunk, matAcaciaBark, Matrix4x4.TRS(new Vector3(wp.x, gy - 0.20f, wp.y), Quaternion.Euler(0f, yaw, 0f), Vector3.one * (scl * 0.72f)));
                                    AddInst(rainCrown, matRainLeaf, Matrix4x4.TRS(new Vector3(wp.x, gy - 0.20f, wp.y), Quaternion.Euler(0f, yaw, 0f), Vector3.one * (scl * 0.72f)));
                                }
                                else
                                {
                                    AddInst(jacarandaTrunk, matAcaciaBark, m);
                                    AddInst(jacarandaCrown, matJacarandaLf, m);
                                }
                            }
                            AddSolidTreeTrunk(wp, gy, scl);
                            totalInstances++;
                        }
                    }

                    // Lush 3D Roadside Wild Grass Tufts along the red murram shoulder!
                    if (grassTuftMesh != null)
                    {
                        float localHw = KenyaNetworkData.GetRoadHalfWidthAt(KenyaNetworkData.Highways[h], new Vector2(p.x, p.z));
                        for (int side = -1; side <= 1; side += 2)
                        {
                            if (rng.NextDouble() < 0.35) continue;
                            float latG = localHw + 3.8f + (float)rng.NextDouble() * 8.5f;
                            Vector3 gp = p + right * (side * latG);
                            Vector2 gXZ = new Vector2(gp.x, gp.z);
                            if (KenyaNetworkData.DistanceToAnyTarmacEdge(gXZ) < 2.6f ||
                                !KenyaNetworkData.IsClearOfAllRoundabouts(gXZ, 26f)) continue;

                            float gyG = SampleGroundY(gXZ.x, gXZ.y);
                            float gScl = 0.85f + (float)rng.NextDouble() * 0.85f;
                            Matrix4x4 mg = Matrix4x4.TRS(new Vector3(gXZ.x, gyG - 0.05f, gXZ.y), Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f), Vector3.one * gScl);
                            AddInst(grassTuftMesh, (isTsavo || (bx > -720f && bx < -210f && bz < 520f)) ? matSavannaGrass : matRoadGrass, mg);
                            totalInstances++;
                        }
                    }
                }
            }

            // =========================================================================
            // 5. MERGE ALL BUCKETS INTO ULTRA-FAST STATIC UInt32 BATCHED MESH CHUNKS!
            // =========================================================================
            int chunkIdx = 0;
            foreach (var kv in buckets)
            {
                Material mat = kv.Key;
                var list = kv.Value;
                if (list.Count == 0) continue;

                var batch = new List<CombineInstance>();
                int vertAccum = 0;
                for (int i = 0; i < list.Count; i++)
                {
                    int vc = list[i].mesh.vertexCount;
                    if (batch.Count > 0 && vertAccum + vc > 180000)
                    {
                        EmitCombinedChunk(root, mat, batch, chunkIdx++);
                        batch.Clear();
                        vertAccum = 0;
                    }
                    batch.Add(list[i]);
                    vertAccum += vc;
                }
                if (batch.Count > 0)
                {
                    EmitCombinedChunk(root, mat, batch, chunkIdx++);
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[KenyaVegetationBuilder] Built {totalInstances} Photoreal 3D Botanical Kenyan Trees & Flora batched into {chunkIdx} ultra-fast static chunks!");
            return totalInstances;
        }

        public static void ConfigureFloraTextures()
        {
            if (!Directory.Exists(FloraTexFolder)) return;
            foreach (var f in Directory.GetFiles(FloraTexFolder, "*.png"))
            {
                string ap = f.Replace("\\", "/");
                var ti = AssetImporter.GetAtPath(ap) as TextureImporter;
                if (ti == null) continue;
                bool dirty = false;
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                if (ti.anisoLevel < 8) { ti.anisoLevel = 8; dirty = true; }
                if (ti.mipmapEnabled != true) { ti.mipmapEnabled = true; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
        }

        private static void EmitCombinedChunk(Transform parent, Material mat, List<CombineInstance> instances, int chunkIdx)
        {
            var combined = new Mesh { indexFormat = IndexFormat.UInt32 };
            combined.CombineMeshes(instances.ToArray(), mergeSubMeshes: true, useMatrices: true, hasLightmapData: false);
            combined.RecalculateBounds();

            string assetName = $"VegBatch_{chunkIdx:00}_{mat.name}";
            var saved = SaveVegMesh(assetName, combined);

            var go = new GameObject(assetName);
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = saved;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = mat.name.Contains("Tea") || mat.name.Contains("Grass") ? ShadowCastingMode.Off : ShadowCastingMode.On;
        }

        private static Mesh SaveVegMesh(string name, Mesh mesh)
        {
            mesh.name = name;
            string path = $"{VegMeshFolder}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                existing.Clear();
                existing.indexFormat = mesh.indexFormat;
                existing.vertices = mesh.vertices;
                existing.uv = mesh.uv;
                existing.triangles = mesh.triangles;
                existing.normals = mesh.normals;
                existing.tangents = mesh.tangents;
                existing.RecalculateBounds();
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static void ExtractRealTreePair(string assetPath, string prefix, out Mesh trunkCombined, out Mesh crownCombined)
        {
            trunkCombined = null;
            crownCombined = null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return;

            var inst = Object.Instantiate(prefab);
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            inst.transform.localScale = Vector3.one;

            var trunkList = new List<CombineInstance>();
            var crownList = new List<CombineInstance>();
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                var ci = new CombineInstance { mesh = mf.sharedMesh, transform = mf.transform.localToWorldMatrix };
                string nm = mf.gameObject.name;
                if (nm.IndexOf("Canopy", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    nm.IndexOf("Foliage", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    nm.IndexOf("Leaf", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    crownList.Add(ci);
                }
                else
                {
                    trunkList.Add(ci);
                }
            }
            Object.DestroyImmediate(inst);

            if (trunkList.Count > 0)
            {
                trunkCombined = new Mesh { name = $"{prefix}_Trunk", indexFormat = IndexFormat.UInt32 };
                trunkCombined.CombineMeshes(trunkList.ToArray(), true, true);
                trunkCombined.RecalculateBounds();
            }
            if (crownList.Count > 0)
            {
                crownCombined = new Mesh { name = $"{prefix}_Crown", indexFormat = IndexFormat.UInt32 };
                crownCombined.CombineMeshes(crownList.ToArray(), true, true);
                crownCombined.RecalculateBounds();
            }
        }

        private static Mesh ExtractSingleBlenderMesh(string assetPath, string meshName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return null;
            var inst = Object.Instantiate(prefab);
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var list = new List<CombineInstance>();
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                list.Add(new CombineInstance { mesh = mf.sharedMesh, transform = mf.transform.localToWorldMatrix });
            }
            Object.DestroyImmediate(inst);
            if (list.Count == 0) return null;
            var combined = new Mesh { name = meshName };
            combined.CombineMeshes(list.ToArray(), true, true);
            combined.RecalculateBounds();
            return combined;
        }

        private static void BuildReserveSign(Transform parent, Vector3 pos, float yawDeg, string text, Material matBoard, Material matSteel)
        {
            if (!KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(pos.x, pos.z), 36f) ||
                !KenyaNetworkData.IsFootprintClearOfAllRoads(pos, 5.2f, 1.2f, yawDeg, 3.8f))
            {
                return;
            }
            var g = new GameObject($"EcoSign_{text.Replace(" ", "_")}").transform;
            g.SetParent(parent, false);
            g.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawDeg, 0f));

            var postL = GameObject.CreatePrimitive(PrimitiveType.Cube);
            postL.transform.SetParent(g, false);
            postL.transform.localPosition = new Vector3(-4.2f, 1.85f, 0f);
            postL.transform.localScale = new Vector3(0.16f, 3.7f, 0.16f);
            Object.DestroyImmediate(postL.GetComponent<Collider>());
            postL.GetComponent<Renderer>().sharedMaterial = matSteel;

            var postR = GameObject.CreatePrimitive(PrimitiveType.Cube);
            postR.transform.SetParent(g, false);
            postR.transform.localPosition = new Vector3(4.2f, 1.85f, 0f);
            postR.transform.localScale = new Vector3(0.16f, 3.7f, 0.16f);
            Object.DestroyImmediate(postR.GetComponent<Collider>());
            postR.GetComponent<Renderer>().sharedMaterial = matSteel;

            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.transform.SetParent(g, false);
            board.transform.localPosition = new Vector3(0f, 3.15f, 0f);
            board.transform.localScale = new Vector3(9.6f, 1.45f, 0.16f);
            Object.DestroyImmediate(board.GetComponent<Collider>());
            board.GetComponent<Renderer>().sharedMaterial = matBoard;

            var tGo = new GameObject("TxtFront");
            tGo.transform.SetParent(g, false);
            tGo.transform.localPosition = new Vector3(0f, 3.15f, -0.11f);
            var tmp = tGo.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = 4.0f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new Vector2(9.2f, 1.3f);

            var tBack = new GameObject("TxtBack");
            tBack.transform.SetParent(g, false);
            tBack.transform.localPosition = new Vector3(0f, 3.15f, 0.11f);
            tBack.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var tmpB = tBack.AddComponent<TextMeshPro>();
            tmpB.text = text;
            tmpB.fontSize = 4.0f;
            tmpB.fontStyle = FontStyles.Bold;
            tmpB.color = Color.white;
            tmpB.alignment = TextAlignmentOptions.Center;
            tmpB.rectTransform.sizeDelta = new Vector2(9.2f, 1.3f);
        }

        private static Material MakeMat(string name, Shader shader, Color col, float smooth, float metal, Texture2D alb, Texture2D nrm, Vector2 tiling, bool alphaClip, float cutoff = 0.36f)
        {
            string path = $"Assets/KenyaStreetSim/Materials/M_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (alb != null)
            {
                m.SetTexture("_BaseMap", alb);
                m.SetTextureScale("_BaseMap", tiling);
            }
            else m.SetTexture("_BaseMap", null);

            if (nrm != null)
            {
                m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_BumpMap", nrm);
                m.SetFloat("_BumpScale", 1.25f);
                m.SetTextureScale("_BumpMap", tiling);
            }
            else
            {
                m.DisableKeyword("_NORMALMAP");
                m.SetTexture("_BumpMap", null);
            }

            if (alphaClip)
            {
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", cutoff);
                m.SetFloat("_Cull", 0f);
                m.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                m.DisableKeyword("_ALPHATEST_ON");
                m.SetFloat("_AlphaClip", 0f);
                m.SetFloat("_Cull", 2f);
                m.renderQueue = -1;
            }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

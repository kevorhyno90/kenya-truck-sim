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

            var texConcA   = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/Ultra4K/StationConcrete_4K_Albedo.png");
            var texConcN   = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/Ultra4K/StationConcrete_4K_Normal.png");
            var texOffA    = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/Ultra4K/KenyaOfficeFacade_4K_Albedo.png");
            var texOffN    = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/Ultra4K/KenyaOfficeFacade_4K_Normal.png");
            var texWinA    = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/Ultra4K/WindowFacade_4K_Albedo.png");
            var texWinN    = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/Ultra4K/WindowFacade_4K_Normal.png");
            var texPlastA  = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_Plaster_Albedo.jpg");
            var texPlastN  = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_Plaster_Normal.jpg");
            var texStoneA  = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_KenyaStoneWall_Albedo.jpg");
            var texStoneN  = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_KenyaStoneWall_Normal.jpg");
            var texBarkA   = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_Bark_Albedo.jpg");
            var texBarkN   = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_Bark_Normal.jpg");
            var texGrassA  = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/CC0_PBR/ACG_KenyaHighlandGrass_Albedo.jpg");

            Material matConcrete   = MakePbrMat("KRL_Concrete",    urpLit, new Color(0.84f, 0.83f, 0.80f), 0.22f, 0.04f, texConcA, texConcN, new Vector2(4f, 2f));
            Material matSteel      = MakeMat("KRL_Steel",          urpLit, new Color(0.58f, 0.61f, 0.64f), 0.64f, 0.78f);
            Material matKenhaGreen = MakeMat("KRL_KeNHAGreen",     urpLit, new Color(0.05f, 0.34f, 0.16f), 0.32f, 0.06f);
            Material matKenhaBlue  = MakeMat("KRL_KeNHABlue",      urpLit, new Color(0.06f, 0.24f, 0.54f), 0.36f, 0.08f);
            Material matWarnYellow = MakeMat("KRL_WarnYellow",     urpLit, new Color(0.92f, 0.72f, 0.08f), 0.34f, 0.04f);
            Material matChevBlack  = MakeMat("KRL_ChevBlack",      urpLit, new Color(0.11f, 0.11f, 0.13f), 0.26f, 0.08f);
            Material matGold       = MakeMat("KRL_Gold",           urpLit, new Color(0.88f, 0.68f, 0.16f), 0.62f, 0.52f);
            Material matWhite      = MakePbrMat("KRL_IvoryWhite",  urpLit, new Color(0.92f, 0.90f, 0.86f), 0.22f, 0.02f, texPlastA, texPlastN, new Vector2(3f, 3f));
            Material matOffice4K   = MakePbrMat("KRL_Office4K",    urpLit, Color.white, 0.30f, 0.08f, texOffA, texOffN, new Vector2(2f, 3f));
            Material matRed        = MakeMat("KRL_KenyaRed",       urpLit, new Color(0.70f, 0.12f, 0.12f), 0.36f, 0.06f);
            Material matBrick      = MakePbrMat("KRL_ClockBrick",  urpLit, new Color(0.76f, 0.42f, 0.30f), 0.18f, 0.02f, texStoneA, texStoneN, new Vector2(2f, 3f));
            Material matPitchGreen = MakePbrMat("KRL_PitchGreen",  urpLit, new Color(0.42f, 0.68f, 0.32f), 0.10f, 0.00f, texGrassA, null, new Vector2(6f, 8f));
            Material matGlass      = MakePbrMat("KRL_Glass",       urpLit, new Color(0.76f, 0.88f, 0.96f), 0.90f, 0.42f, texWinA, texWinN, new Vector2(2f, 3f));
            Material matWoodPole   = MakePbrMat("KRL_KplcPole",    urpLit, new Color(0.56f, 0.44f, 0.34f), 0.14f, 0.00f, texBarkA, texBarkN, new Vector2(1f, 5f));
            Material matPortalGlow = MakeMat("KRL_PortalGlow",     urpLit, new Color(0.05f, 0.75f, 1.00f), 0.85f, 0.10f, new Color(0.05f, 0.85f, 1.00f) * 2.2f);
            Material matFloodGlow  = MakeMat("KRL_FloodGlow",      urpLit, Color.white, 0.9f, 0f, new Color(1.0f, 0.96f, 0.86f) * 2.6f);

            BuildAll12KenyanRiverBridges(root, urpLit, matConcrete, matSteel, matKenhaBlue, matWarnYellow, matChevBlack);
            BuildSignatureRealKenyanTowns(root, matConcrete, matSteel, matKenhaGreen, matKenhaBlue, matGold, matWhite, matOffice4K, matRed, matBrick, matPitchGreen, matGlass, matWarnYellow, matChevBlack, matFloodGlow);
            BuildThreeNairobiCityGateways(root, matSteel, matKenhaBlue, matGold, matPortalGlow);
            BuildAll46TownWelcomeSigns(root, matKenhaGreen, matSteel);
            BuildRoundaboutDirectionalGantries(root, matKenhaGreen, matSteel);
            BuildAutomaticCurveChevronsAndClimbWarnings(root, matWarnYellow, matChevBlack, matSteel, matKenhaBlue);
            BuildKenyanRumbleStripsDelineatorsAndKplcPoles(root, matWarnYellow, matWhite, matRed, matWoodPole, matSteel);
        }

        // =========================================================================
        // 1. TWELVE ICONIC REAL KENYAN RIVERS & SPLINE-CONFORMING KeNHA BRIDGES!
        //    - Every bridge deck, kerb, steel rail, post & parapet collider follows the EXACT 3D highway spline
        //      (zero floating ends, zero diagonal parapet intrusion on curves/slopes like Daraja Mbili & Sondu Miriu!).
        //    - Every river has a custom high-resolution sculpted meandering valley collar (matching KenyaRealTerrain
        //      biome UVs -> seamless grass -> damp murram -> rocky bed transition) + animated NairobiWater ribbon
        //      flowing naturally with valley elevation + anchored abutments, 45-deg wing walls & shoreline boulders!
        // =========================================================================
        private sealed class BridgeMeshAcc
        {
            public readonly List<Vector3> verts = new();
            public readonly List<Vector3> normals = new();
            public readonly List<Vector2> uvs = new();
            public readonly List<int> tris = new();

            public void AddQuad(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, Vector3 n, Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
            {
                int b = verts.Count;
                verts.Add(v0); verts.Add(v1); verts.Add(v2); verts.Add(v3);
                normals.Add(n); normals.Add(n); normals.Add(n); normals.Add(n);
                uvs.Add(uv0); uvs.Add(uv1); uvs.Add(uv2); uvs.Add(uv3);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }

            // Extrudes a rectangular cross-section strip along (pA -> pB) in world space
            public void AddBeamSegment(
                Vector3 pA, Vector3 rightA, float latA, float yBotA, float yTopA, float halfWA,
                Vector3 pB, Vector3 rightB, float latB, float yBotB, float yTopB, float halfWB,
                float uDistA, float uDistB, float uvScale = 0.25f)
            {
                Vector3 aBL = pA + rightA * (latA - halfWA) + Vector3.up * yBotA;
                Vector3 aBR = pA + rightA * (latA + halfWA) + Vector3.up * yBotA;
                Vector3 aTL = pA + rightA * (latA - halfWA) + Vector3.up * yTopA;
                Vector3 aTR = pA + rightA * (latA + halfWA) + Vector3.up * yTopA;

                Vector3 bBL = pB + rightB * (latB - halfWB) + Vector3.up * yBotB;
                Vector3 bBR = pB + rightB * (latB + halfWB) + Vector3.up * yBotB;
                Vector3 bTL = pB + rightB * (latB - halfWB) + Vector3.up * yTopB;
                Vector3 bTR = pB + rightB * (latB + halfWB) + Vector3.up * yTopB;

                Vector3 rMid = (rightA + rightB).normalized;
                float vA = uDistA * uvScale;
                float vB = uDistB * uvScale;
                float uW = (halfWA + halfWB) * uvScale;
                float uH = Mathf.Abs(yTopA - yBotA) * uvScale;

                // Top (+Y), Bottom (-Y), Left (-right), Right (+right)
                AddQuad(aTL, bTL, bTR, aTR, Vector3.up,   new(0, vA), new(0, vB), new(uW, vB), new(uW, vA));
                AddQuad(bBL, aBL, aBR, bBR, Vector3.down, new(0, vB), new(0, vA), new(uW, vA), new(uW, vB));
                AddQuad(bBL, bTL, aTL, aBL, -rMid,        new(0, vB), new(uH, vB), new(uH, vA), new(0, vA));
                AddQuad(aBR, aTR, bTR, bBR,  rMid,        new(0, vA), new(uH, vA), new(uH, vB), new(0, vB));
            }

            public void AddCap(Vector3 p, Vector3 right, float lat, float yBot, float yTop, float halfW, Vector3 outwardNormal)
            {
                Vector3 bl = p + right * (lat - halfW) + Vector3.up * yBot;
                Vector3 br = p + right * (lat + halfW) + Vector3.up * yBot;
                Vector3 tl = p + right * (lat - halfW) + Vector3.up * yTop;
                Vector3 tr = p + right * (lat + halfW) + Vector3.up * yTop;
                Vector3 c = Vector3.Cross(br - bl, tr - bl);
                if (Vector3.Dot(c, outwardNormal) >= 0f)
                    AddQuad(bl, br, tr, tl, outwardNormal, new(0, 0), new(1, 0), new(1, 1), new(0, 1));
                else
                    AddQuad(br, bl, tl, tr, outwardNormal, new(0, 0), new(1, 0), new(1, 1), new(0, 1));
            }

            public Mesh ToMesh(string name, bool recalcNormals = false)
            {
                var m = new Mesh { name = name };
                if (verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(verts);
                m.SetNormals(normals);
                m.SetUVs(0, uvs);
                m.SetTriangles(tris, 0);
                if (recalcNormals) m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        private static void BuildAll12KenyanRiverBridges(
            Transform parent, Shader urpLit,
            Material matConcrete, Material matSteel, Material matBlue, Material matYellow, Material matBlack)
        {
            var rRoot = new GameObject("Kenya_12_Real_River_Bridges").transform;
            rRoot.SetParent(parent, false);

            var waterShader = Shader.Find("KenyaStreetSim/NairobiWater");
            var terrainShader = Shader.Find("KenyaStreetSim/KenyaRealTerrain");
            var boulderPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/KenyaStreetSim/ImportedModels/KenyaRealismPack/Kenya_Rift_Boulder_Cliff.glb");
            var terrMc = GameObject.Find("FullKenyaTerrainHills")?.GetComponent<MeshCollider>();

            // Riverbank collar material (matches M_RiftMurramTerrain biome UVs; KenyaRealismMaterialUpgrader polishes it further)
            var matRiverBank = MakeMat("KRL_RiverBank", terrainShader != null ? terrainShader : urpLit, new Color(0.46f, 0.34f, 0.24f, 1f), 0.12f, 0.00f);
            if (terrainShader != null)
            {
                var mTerr = AssetDatabase.LoadAssetAtPath<Material>("Assets/KenyaStreetSim/Materials/M_RiftMurramTerrain.mat");
                if (mTerr != null && mTerr.shader == terrainShader)
                {
                    matRiverBank.CopyPropertiesFromMaterial(mTerr);
                }
                else
                {
                    var tBiome = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/KenyaBiomeMap.png");
                    var tGrs = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/CC0_PBR/ACG_KenyaHighlandGrass_Albedo.jpg");
                    var tSav = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_SavannaTerrain_Albedo.jpg");
                    var tMur = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_KenyaRedMurram_Albedo.jpg");
                    var tRck = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KenyaStreetSim/Textures/CC0_PBR/CC0_KenyaStoneWall_Albedo.jpg");
                    if (tBiome != null) matRiverBank.SetTexture("_BiomeMap", tBiome);
                    if (tGrs != null) matRiverBank.SetTexture("_GrassTex", tGrs);
                    if (tSav != null) matRiverBank.SetTexture("_SavannaTex", tSav);
                    if (tMur != null) matRiverBank.SetTexture("_MurramTex", tMur);
                    if (tRck != null) matRiverBank.SetTexture("_RockTex", tRck);
                    matRiverBank.SetFloat("_BiomeTint", 0.72f);
                    matRiverBank.SetColor("_GrassTint", new Color(0.64f, 0.76f, 0.50f, 1f));
                    matRiverBank.SetColor("_SavannaTint", new Color(0.86f, 0.78f, 0.56f, 1f));
                }
                matRiverBank.SetColor("_MurramTint", new Color(0.54f, 0.36f, 0.26f, 1f));
                matRiverBank.SetColor("_RockTint", new Color(0.38f, 0.35f, 0.32f, 1f));
                matRiverBank.SetFloat("_DetailScale", 9.0f);
                matRiverBank.SetFloat("_RockScale", 11.0f);
                matRiverBank.renderQueue = -1;
                EditorUtility.SetDirty(matRiverBank);
            }

            // Single clean mesh asset pack storing all 12 spline-conforming bridges & sculpted river valleys
            const string meshDir = "Assets/KenyaStreetSim/Meshes/Roads";
            const string packPath = "Assets/KenyaStreetSim/Meshes/Roads/Kenya_12_River_Bridges.asset";
            if (!System.IO.Directory.Exists(meshDir)) System.IO.Directory.CreateDirectory(meshDir);
            if (AssetDatabase.LoadMainAssetAtPath(packPath) != null) AssetDatabase.DeleteAsset(packPath);
            bool createdPack = false;
            void SaveBridgeMesh(Mesh m)
            {
                if (!createdPack) { AssetDatabase.CreateAsset(m, packPath); createdPack = true; }
                else AssetDatabase.AddObjectToAsset(m, packPath);
            }

            // Matching FullKenyaTerrainHills world-to-biome UV bounds
            float ms = KenyaNetworkData.MapScale;
            float terrMinX = -2280f * ms, terrMaxX = 1560f * ms;
            float terrMinZ = -660f * ms, terrMaxZ = 1800f * ms;

            static float Smooth01(float a, float b, float x)
            {
                float t = Mathf.Clamp01((x - a) / Mathf.Max(0.0001f, b - a));
                return t * t * (3f - 2f * t);
            }

            for (int i = 0; i < KenyaNetworkData.RiverCrossings.Length; i++)
            {
                var rc = KenyaNetworkData.RiverCrossings[i];
                if (!KenyaNetworkData.GetRiverCrossingPose(i, out Vector3 c, out Vector3 fwd, out Vector3 rDir, out float hwCenter))
                    continue;

                var hDef = KenyaNetworkData.Highways[rc.highwayIndex];
                var hPts = KenyaNetworkData.SampleHighway(hDef, 3.0f);
                if (hPts == null || hPts.Count < 8) continue;

                // Locate exact spline index nearest river center & extract ordered 3D bridge polyline slice
                int cIdx = 0;
                float bestD2 = float.MaxValue;
                for (int k = 0; k < hPts.Count; k++)
                {
                    float dx = hPts[k].x - c.x;
                    float dz = hPts[k].z - c.z;
                    float d2 = dx * dx + dz * dz;
                    if (d2 < bestD2) { bestD2 = d2; cIdx = k; }
                }

                float halfSpan = rc.bridgeHalfLength;
                int s0 = cIdx, s1 = cIdx;
                float acc = 0f;
                while (s0 > 1 && acc < halfSpan) { acc += Vector2.Distance(new(hPts[s0].x, hPts[s0].z), new(hPts[s0 - 1].x, hPts[s0 - 1].z)); s0--; }
                acc = 0f;
                while (s1 < hPts.Count - 2 && acc < halfSpan) { acc += Vector2.Distance(new(hPts[s1].x, hPts[s1].z), new(hPts[s1 + 1].x, hPts[s1 + 1].z)); s1++; }
                if (s1 - s0 < 2) continue;

                var slice = new List<(Vector3 p, Vector3 f, Vector3 r, float hw, float dist)>(s1 - s0 + 1);
                float runDist = 0f;
                float lowDeckY = float.MaxValue;
                for (int k = s0; k <= s1; k++)
                {
                    Vector3 pk = hPts[k];
                    if (k > s0) runDist += Vector2.Distance(new(hPts[k].x, hPts[k].z), new(hPts[k - 1].x, hPts[k - 1].z));
                    Vector3 fk = hPts[Mathf.Min(hPts.Count - 1, k + 1)] - hPts[Mathf.Max(0, k - 1)];
                    Vector3 fkFlat = new(fk.x, 0f, fk.z);
                    if (fkFlat.sqrMagnitude < 0.0001f) fkFlat = fwd;
                    fkFlat.Normalize();
                    Vector3 rk = Vector3.Cross(Vector3.up, fkFlat).normalized;
                    float hwk = KenyaNetworkData.GetRoadHalfWidthAt(hDef, new Vector2(pk.x, pk.z));
                    if (pk.y < lowDeckY) lowDeckY = pk.y;
                    slice.Add((pk, fkFlat, rk, hwk, runDist));
                }

                // Bridge root sits at world origin so extruded spline & river vertices sit directly in exact world coordinates
                var brGo = new GameObject($"Bridge_{rc.id}").transform;
                brGo.SetParent(rRoot, false);

                bool isLowCoastalCreek = c.y < 3.2f;
                float girderDepth = isLowCoastalCreek ? 0.48f : 0.92f;

                // Smooth meandering centerline & valley-conforming flowing water elevation (NEVER pokes uphill or floats downhill!)
                float Meander(float u) => Mathf.Sin(u * 0.028f + i * 1.9f) * 4.8f * Smooth01(20f, 65f, Mathf.Abs(u));
                float WaterYAt(float u)
                {
                    if (rc.id == "NyaliCreek" || rc.id == "KilifiCreek")
                        return 0.31f; // Flush just above 0.28m Indian Ocean plane (zero z-fighting!)
                    Vector3 upos = c + rDir * u;
                    float rawBase = KenyaNetworkData.GetElevationAt(upos.x, upos.z);
                    float target = isLowCoastalCreek ? Mathf.Min(rawBase - 1.85f, lowDeckY - 1.45f) : (rawBase - 4.15f);
                    float bridgeCap = lowDeckY - (girderDepth + (isLowCoastalCreek ? 0.72f : 1.75f));
                    float nearBridge = 1f - Smooth01(hwCenter + 6f, hwCenter + 30f, Mathf.Abs(u));
                    target = Mathf.Lerp(target, Mathf.Min(target, bridgeCap), nearBridge);
                    return target;
                }
                float centerWaterY = WaterYAt(0f);

                // --- A) SPLINE-FOLLOWING BRIDGE DECK GIRDER, KERBS, STEEL RAILINGS & SOLID PARAPET COLLIDERS ---
                var concAcc = new BridgeMeshAcc();
                var steelAcc = new BridgeMeshAcc();
                var colAcc = new BridgeMeshAcc();

                for (int k = 0; k < slice.Count - 1; k++)
                {
                    var a = slice[k];
                    var b = slice[k + 1];

                    // Concrete box-girder underside (top flush at y - 0.02m, strictly beneath +0.05m tarmac!)
                    concAcc.AddBeamSegment(a.p, a.r, 0f, -girderDepth, -0.02f, a.hw + 1.65f,
                                           b.p, b.r, 0f, -girderDepth, -0.02f, b.hw + 1.65f, a.dist, b.dist, 0.16f);

                    for (int side = -1; side <= 1; side += 2)
                    {
                        float latA = side * (a.hw + 1.15f); // Inner edge = hw + 0.725m -> strictly clear of tarmac on EVERY curve!
                        float latB = side * (b.hw + 1.15f);
                        // Raised concrete jersey kerb sealed down into girder
                        concAcc.AddBeamSegment(a.p, a.r, latA, -girderDepth, 0.58f, 0.42f,
                                               b.p, b.r, latB, -girderDepth, 0.58f, 0.42f, a.dist, b.dist, 0.25f);
                        // Twin horizontal steel guardrails
                        steelAcc.AddBeamSegment(a.p, a.r, latA, 0.85f, 0.99f, 0.10f,
                                                b.p, b.r, latB, 0.85f, 0.99f, 0.10f, a.dist, b.dist, 0.4f);
                        steelAcc.AddBeamSegment(a.p, a.r, latA, 1.16f, 1.32f, 0.11f,
                                                b.p, b.r, latB, 1.16f, 1.32f, 0.11f, a.dist, b.dist, 0.4f);
                        // Smooth curved solid safety parapet collider (inner edge = hw + 0.795m!)
                        float cLatA = side * (a.hw + 1.22f);
                        float cLatB = side * (b.hw + 1.22f);
                        colAcc.AddBeamSegment(a.p, a.r, cLatA, 0.0f, 1.85f, 0.42f,
                                              b.p, b.r, cLatB, 0.0f, 1.85f, 0.42f, a.dist, b.dist, 0.2f);
                    }
                }
                // End caps on deck & kerbs
                var first = slice[0];
                var last = slice[slice.Count - 1];
                concAcc.AddCap(first.p, first.r, 0f, -girderDepth, -0.02f, first.hw + 1.65f, -first.f);
                concAcc.AddCap(last.p, last.r, 0f, -girderDepth, -0.02f, last.hw + 1.65f, last.f);
                for (int side = -1; side <= 1; side += 2)
                {
                    concAcc.AddCap(first.p, first.r, side * (first.hw + 1.15f), -girderDepth, 0.58f, 0.42f, -first.f);
                    concAcc.AddCap(last.p, last.r, side * (last.hw + 1.15f), -girderDepth, 0.58f, 0.42f, last.f);
                }

                // Vertical steel railing posts every ~4.0m along the exact spline
                float nextPost = 1.0f;
                for (int k = 0; k < slice.Count; k++)
                {
                    var s = slice[k];
                    if (s.dist >= nextPost || k == slice.Count - 1)
                    {
                        nextPost = s.dist + 4.0f;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Vector3 pBack = s.p - s.f * 0.09f;
                            Vector3 pFwd = s.p + s.f * 0.09f;
                            float lat = side * (s.hw + 1.15f);
                            steelAcc.AddBeamSegment(pBack, s.r, lat, 0.54f, 1.32f, 0.09f, pFwd, s.r, lat, 0.54f, 1.32f, 0.09f, 0f, 0.2f, 1f);
                        }
                    }
                }

                var concMesh = concAcc.ToMesh($"BridgeConc_{rc.id}");
                var steelMesh = steelAcc.ToMesh($"BridgeSteel_{rc.id}");
                var colMesh = colAcc.ToMesh($"BridgeParapetCol_{rc.id}");
                SaveBridgeMesh(concMesh); SaveBridgeMesh(steelMesh); SaveBridgeMesh(colMesh);

                GameObject MakeMeshChild(string mName, Mesh mesh, Material mat, bool isColOnly = false)
                {
                    var go = new GameObject(mName);
                    go.transform.SetParent(brGo, false);
                    go.isStatic = true;
                    if (!isColOnly)
                    {
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var mr = go.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = mat;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                    }
                    else
                    {
                        go.AddComponent<MeshCollider>().sharedMesh = mesh;
                    }
                    return go;
                }

                MakeMeshChild("BridgeDeckAndKerbs", concMesh, matConcrete);
                MakeMeshChild("BridgeSteelRailings", steelMesh, matSteel);
                MakeMeshChild("ParapetCol_Spline", colMesh, matConcrete, isColOnly: true);

                // --- B) CONCRETE END ABUTMENTS, 45-DEG FLARED WING WALLS & ANCHORED RIVER PIERS ---
                float pierFootY = centerWaterY - 3.8f;
                int[] pierIndices = { Mathf.Clamp(Mathf.RoundToInt(slice.Count * 0.30f), 1, slice.Count - 2),
                                      Mathf.Clamp(Mathf.RoundToInt(slice.Count * 0.70f), 1, slice.Count - 2) };
                foreach (int pi in pierIndices)
                {
                    var sp = slice[pi];
                    float capTop = sp.p.y - girderDepth + 0.08f;
                    float pierH = Mathf.Max(2.0f, capTop - pierFootY);
                    var pNode = new GameObject($"Pier_{pi}").transform;
                    pNode.SetParent(brGo, false);
                    pNode.SetPositionAndRotation(new Vector3(sp.p.x, capTop, sp.p.z), Quaternion.LookRotation(sp.f, Vector3.up));
                    Box("PierCap", pNode, new Vector3(0f, -0.35f, 0f), new Vector3((sp.hw + 1.15f) * 2f, 0.70f, 1.55f), matConcrete);
                    for (int pc = -1; pc <= 1; pc++)
                        Cyl($"Col_{pc}", pNode, new Vector3(pc * sp.hw * 0.65f, -pierH * 0.5f, 0f), new Vector3(1.18f, pierH * 0.5f, 1.18f), matConcrete, Quaternion.identity);
                }

                for (int endIdx = 0; endIdx < 2; endIdx++)
                {
                    var ep = endIdx == 0 ? first : last;
                    float outSign = endIdx == 0 ? -1f : 1f;
                    var aNode = new GameObject($"Abutment_{endIdx}").transform;
                    aNode.SetParent(brGo, false);
                    aNode.SetPositionAndRotation(ep.p, Quaternion.LookRotation(ep.f, Vector3.up));
                    float abutTop = -0.05f;
                    float abutH = Mathf.Max(4.0f, (ep.p.y + abutTop) - pierFootY);
                    Box("Wall", aNode, new Vector3(0f, abutTop - abutH * 0.5f, outSign * 1.1f), new Vector3((ep.hw + 2.6f) * 2f, abutH, 2.8f), matConcrete);

                    // Twin 45-degree flared concrete wing walls sealing seamlessly into the earthen riverbank!
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float wx = side * (ep.hw + 3.6f);
                        float wz = outSign * 3.8f;
                        float wyaw = side * outSign * 38f;
                        Box($"WingWall_{side}", aNode, new Vector3(wx, abutTop - abutH * 0.5f + 0.15f, wz), new Vector3(0.65f, abutH, 7.6f), matConcrete, Quaternion.Euler(0f, wyaw, 0f));

                        // Yellow & black bridge-end hazard marker posts outside kerb (strictly clear of tarmac!)
                        float hx = side * (ep.hw + 1.25f);
                        float hz = outSign * 0.45f;
                        Box($"EndHazY_{side}", aNode, new Vector3(hx, 0.85f, hz), new Vector3(0.32f, 1.25f, 0.12f), matYellow);
                        Box($"EndHazB1_{side}", aNode, new Vector3(hx, 1.05f, hz + outSign * 0.04f), new Vector3(0.34f, 0.24f, 0.08f), matBlack);
                        Box($"EndHazB2_{side}", aNode, new Vector3(hx, 0.65f, hz + outSign * 0.04f), new Vector3(0.34f, 0.24f, 0.08f), matBlack);
                    }

                    // Blue KeNHA River Name Signboard on oncoming left-hand approach (grounded to exact terrain!)
                    Vector3 signW = ep.p + ep.f * (outSign * 10.5f) - ep.r * (outSign * (ep.hw + 2.8f));
                    if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(signW.x, signW.z)) >= 1.3f)
                    {
                        signW.y = KenyaNetworkData.GetElevationAt(signW.x, signW.z);
                        Quaternion sRot = Quaternion.LookRotation(outSign < 0f ? ep.f : -ep.f, Vector3.up);
                        var sGo = new GameObject($"RiverSign_{endIdx}").transform;
                        sGo.SetParent(brGo, false);
                        sGo.SetPositionAndRotation(signW, sRot);
                        Cyl("PostL", sGo, new Vector3(-1.35f, 1.75f, 0f), new Vector3(0.12f, 1.75f, 0.12f), matSteel, Quaternion.identity);
                        Cyl("PostR", sGo, new Vector3( 1.35f, 1.75f, 0f), new Vector3(0.12f, 1.75f, 0.12f), matSteel, Quaternion.identity);
                        Box("Board", sGo, new Vector3(0f, 3.05f, 0f), new Vector3(4.2f, 1.25f, 0.12f), matBlue);
                        WorldSign("Label", sGo, $"{rc.riverName}\n{rc.highwayCode} BRIDGE", new Vector3(0f, 3.05f, -0.09f), new Vector2(4.0f, 1.15f), 2.5f, Color.white, Quaternion.identity);
                    }
                }

                // --- C) HIGH-RESOLUTION SCULPTED 3D RIVER VALLEY & BANKS (SEAMLESS BIOME UV STITCH!) ---
                const int segU = 56;
                const int segV = 30;
                const float maxU = 148f;
                const float maxV = 52f;
                var bankVerts = new Vector3[(segU + 1) * (segV + 1)];
                var bankUvs = new Vector2[bankVerts.Length];
                var bankTris = new int[segU * segV * 6];

                for (int iu = 0; iu <= segU; iu++)
                {
                    float tu = iu / (float)segU;
                    float u = Mathf.Lerp(-maxU, maxU, tu);
                    float mu = Meander(u);
                    float wy = WaterYAt(u);
                    // Taper river slightly & blend valley collar back down under terrain at far ±148m ends
                    float endBlend = Smooth01(108f, maxU, Mathf.Abs(u));
                    float rw = rc.riverHalfWidth * Mathf.Lerp(1.0f, 0.62f, endBlend);
                    float bedY = wy - 1.95f;

                    for (int iv = 0; iv <= segV; iv++)
                    {
                        float tv = iv / (float)segV;
                        float v = Mathf.Lerp(-maxV, maxV, tv);
                        Vector3 wp = c + rDir * u + fwd * v;
                        Vector2 wpXZ = new(wp.x, wp.z);

                        // Sample actual coarse terrain height (carved -8.4m underneath!) and recover uncarved bank-top surface
                        float terrY = KenyaNetworkData.GetElevationAt(wpXZ) - 0.35f;
                        if (terrMc != null && terrMc.Raycast(new Ray(new Vector3(wp.x, c.y + 120f, wp.z), Vector3.down), out RaycastHit th, 260f))
                            terrY = th.point.y;
                        float carve = KenyaNetworkData.GetRiverChannelCarveDepth(wpXZ);
                        float uncarvedY = terrY + carve;

                        float roadY = KenyaNetworkData.GetElevationAt(wpXZ);
                        // Near highway approaches (outside the bridge span), meet the road embankment flush
                        float nearRoad = 1f - Smooth01(hwCenter + 2f, hwCenter + 24f, Mathf.Abs(u));
                        float bankTopY = Mathf.Lerp(uncarvedY, roadY - 0.14f, nearRoad);
                        // Never let bank-top accidentally rise above the water edge by < 1.2m along the river sides
                        bankTopY = Mathf.Max(bankTopY, wy + (isLowCoastalCreek ? 0.95f : 1.45f) * (1f - endBlend));

                        float dv = Mathf.Abs(v - mu);
                        float channelT = Smooth01(rw * 0.60f, rw + 15.5f, dv);
                        // Keep the channel fully open directly under the bridge span so dirt NEVER pokes through the girder
                        float underBridgeMask = (1f - Smooth01(hwCenter + 1f, hwCenter + 14f, Mathf.Abs(u))) *
                                                (1f - Smooth01(halfSpan - 5.5f, halfSpan + 1.5f, Mathf.Abs(v)));
                        channelT = Mathf.Lerp(channelT, 0f, underBridgeMask);

                        float rough = (Mathf.PerlinNoise(wp.x * 0.08f + 3.1f, wp.z * 0.08f + 7.4f) - 0.5f) * 0.44f;
                        float edgeRim = Smooth01(maxV - 12f, maxV, Mathf.Abs(v));
                        float y = Mathf.Lerp(bedY, bankTopY, channelT) + rough * (1f - edgeRim) * (1f - endBlend) * (1f - nearRoad);

                        // Seamless tuck below outer coarse terrain at perimeter so there is zero visible skirt or gap
                        float perim = Mathf.Max(edgeRim, endBlend);
                        y = Mathf.Lerp(y, terrY - 0.18f, perim);

                        // Strictly depress riverbank collar beneath any curved highway tarmac edge (zero grass triangles poking onto bridge approaches!)
                        float tEdge = KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(wp.x, wp.z));
                        if (tEdge < 4.0f)
                        {
                            float sub = Mathf.Lerp(0.48f, 0.12f, Mathf.Clamp01((tEdge + 2.5f) / 6.5f));
                            y = Mathf.Min(y, KenyaNetworkData.GetElevationAt(wp.x, wp.z) - sub);
                        }

                        int vi = iu * (segV + 1) + iv;
                        bankVerts[vi] = new Vector3(wp.x, y, wp.z);
                        bankUvs[vi] = new Vector2((wp.x - terrMinX) / (terrMaxX - terrMinX), (wp.z - terrMinZ) / (terrMaxZ - terrMinZ));
                    }
                }
                int bt = 0;
                for (int iu = 0; iu < segU; iu++)
                {
                    for (int iv = 0; iv < segV; iv++)
                    {
                        int a = iu * (segV + 1) + iv;
                        int b = a + 1;
                        int d = (iu + 1) * (segV + 1) + iv;
                        int e = d + 1;
                        // rDir = Cross(up, fwd), so u=+right, v=+fwd -> Cross(v-a, u-a) = Cross(+Z, +X) = +Y (upward!)
                        bankTris[bt++] = a; bankTris[bt++] = b; bankTris[bt++] = e;
                        bankTris[bt++] = a; bankTris[bt++] = e; bankTris[bt++] = d;
                    }
                }
                var bankMesh = new Mesh { name = $"RiverBank_{rc.id}" };
                bankMesh.vertices = bankVerts;
                bankMesh.uv = bankUvs;
                bankMesh.triangles = bankTris;
                bankMesh.RecalculateNormals();
                bankMesh.RecalculateBounds();
                SaveBridgeMesh(bankMesh);
                MakeMeshChild("RiverValleyBanks", bankMesh, matRiverBank);

                // --- D) ANIMATED MEANDERING FLOWING WATER RIBBON (TUCKED CLEANLY INTO SCULPTED BANKS!) ---
                const int wSegV = 8;
                var wVerts = new Vector3[(segU + 1) * (wSegV + 1)];
                var wUvs = new Vector2[wVerts.Length];
                var wTris = new int[segU * wSegV * 6];
                for (int iu = 0; iu <= segU; iu++)
                {
                    float tu = iu / (float)segU;
                    float u = Mathf.Lerp(-maxU + 4f, maxU - 4f, tu);
                    float mu = Meander(u);
                    float endBlend = Smooth01(112f, maxU - 4f, Mathf.Abs(u));
                    float rw = rc.riverHalfWidth * Mathf.Lerp(1.18f, 0.55f, endBlend);
                    float wy = WaterYAt(u) - endBlend * 1.4f; // Tucks gently under riverbed at far ends (zero blunt box!)
                    for (int iv = 0; iv <= wSegV; iv++)
                    {
                        float tv = iv / (float)wSegV;
                        float v = mu + Mathf.Lerp(-rw, rw, tv);
                        Vector3 wp = c + rDir * u + fwd * v;
                        int vi = iu * (wSegV + 1) + iv;
                        wVerts[vi] = new Vector3(wp.x, wy, wp.z);
                        wUvs[vi] = new Vector2(tu * 8f, tv * 2f);
                    }
                }
                int wt = 0;
                for (int iu = 0; iu < segU; iu++)
                {
                    for (int iv = 0; iv < wSegV; iv++)
                    {
                        int a = iu * (wSegV + 1) + iv;
                        int b = a + 1;
                        int d = (iu + 1) * (wSegV + 1) + iv;
                        int e = d + 1;
                        wTris[wt++] = a; wTris[wt++] = b; wTris[wt++] = e;
                        wTris[wt++] = a; wTris[wt++] = e; wTris[wt++] = d;
                    }
                }
                var waterMesh = new Mesh { name = $"RiverWater_{rc.id}" };
                waterMesh.vertices = wVerts;
                waterMesh.uv = wUvs;
                waterMesh.triangles = wTris;
                waterMesh.RecalculateNormals();
                waterMesh.RecalculateBounds();
                SaveBridgeMesh(waterMesh);

                var matWater = MakeMat($"KRL_Water_{rc.id}", waterShader != null ? waterShader : urpLit, rc.waterColor, 0.94f, 0.14f);
                if (waterShader != null)
                {
                    Color deep = new Color(rc.waterColor.r * 0.56f, rc.waterColor.g * 0.58f, rc.waterColor.b * 0.62f, 1f);
                    Color shallow = Color.Lerp(rc.waterColor, new Color(0.28f, 0.36f, 0.30f, 1f), 0.38f);
                    shallow.a = 1f;
                    matWater.SetColor("_DeepColor", deep);
                    matWater.SetColor("_ShallowColor", shallow);
                    matWater.SetColor("_SkyColor", new Color(0.56f, 0.72f, 0.88f, 1f));
                    matWater.SetFloat("_WaveScale", 0.34f);
                    matWater.SetFloat("_WaveSpeed", 0.78f);
                    matWater.SetFloat("_WaveStrength", 0.15f);
                    matWater.SetFloat("_Smoothness", 0.94f);
                    matWater.renderQueue = -1;
                    EditorUtility.SetDirty(matWater);
                }
                MakeMeshChild("RiverWater", waterMesh, matWater);

                // --- E) VOLCANIC SHORELINE BOULDERS ALONG THE ACTUAL MEANDERING WATERLINE ---
                if (boulderPrefab != null)
                {
                    var matRiverRock = MakeMat("KRL_RiverBasaltRock", urpLit, new Color(0.28f, 0.27f, 0.25f, 1f), 0.36f, 0.04f);
                    var rng = new System.Random(9100 + i * 37);
                    float[] bankUs = { hwCenter + 7.5f, hwCenter + 17.0f, hwCenter + 29.0f, hwCenter + 44.0f, hwCenter + 64.0f };
                    for (int side = -1; side <= 1; side += 2)
                    {
                        for (int bank = -1; bank <= 1; bank += 2)
                        {
                            for (int b = 0; b < bankUs.Length; b++)
                            {
                                float u = side * (bankUs[b] + (float)(rng.NextDouble() - 0.5) * 4.5f);
                                float v = Meander(u) + bank * (rc.riverHalfWidth + 1.4f + (float)(rng.NextDouble() * 3.0f));
                                Vector3 worldB = c + rDir * u + fwd * v;
                                if (KenyaNetworkData.DistanceToAnyTarmacEdge(new Vector2(worldB.x, worldB.z)) < 3.4f) continue;
                                worldB.y = WaterYAt(u) - 0.20f;
                                var rock = (GameObject)PrefabUtility.InstantiatePrefab(boulderPrefab);
                                rock.name = $"BankBoulder_{side}_{bank}_{b}";
                                rock.transform.SetParent(brGo, true);
                                rock.transform.SetPositionAndRotation(worldB, Quaternion.Euler(
                                    (float)(rng.NextDouble() - 0.5) * 14f,
                                    (float)(rng.NextDouble() * 360.0),
                                    (float)(rng.NextDouble() - 0.5) * 14f));
                                float sx = 1.05f + (float)rng.NextDouble() * 1.35f;
                                float sy = 0.65f + (float)rng.NextDouble() * 0.85f;
                                float sz = 1.00f + (float)rng.NextDouble() * 1.30f;
                                rock.transform.localScale = new Vector3(sx, sy, sz);
                                rock.isStatic = true;
                                foreach (var col in rock.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
                                foreach (var mr in rock.GetComponentsInChildren<Renderer>(true))
                                {
                                    mr.sharedMaterial = matRiverRock;
                                    mr.shadowCastingMode = ShadowCastingMode.Off;
                                    mr.gameObject.isStatic = true;
                                }
                            }
                        }
                    }
                }
            }
        }

        // =========================================================================
        // 2. SIGNATURE REAL-LIFE KENYAN TOWNS (UNMISTAKABLE KISII, MOMBASA, KERICHO, NAROK, ETC.)
        // =========================================================================
        private static void BuildSignatureRealKenyanTowns(
            Transform parent,
            Material matConcrete, Material matSteel, Material matGreen, Material matBlue,
            Material matGold, Material matWhite, Material matOffice4K, Material matRed, Material matBrick,
            Material matPitch, Material matGlass, Material matYellow, Material matBlack, Material matFlood)
        {
            var tRoot = new GameObject("Kenya_Signature_Town_Landmarks").transform;
            tRoot.SetParent(parent, false);

            // A) KISII TOWN (Hub 9) — REAL GUSII CAPITAL IDENTITY!
            BuildAuthenticKisiiTownIdentity(tRoot, matConcrete, matSteel, matGreen, matBlue, matGold, matWhite, matOffice4K, matRed, matBrick, matPitch, matGlass, matBlack, matFlood);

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

            // K) INTERNATIONAL ONE-STOP BORDER POSTS: MIGORI/SIRARE (TZ), MALABA (UG) & BUSIA (UG)!
            BuildBorderPostArch(tRoot, 13, 38f, "KENYA - TANZANIA BORDER", "ISEBANIA / SIRARE ONE-STOP POST • A1", matGreen, matRed, matSteel);
            BuildBorderPostArch(tRoot, 30, 38f, "KENYA - UGANDA BORDER",   "MALABA ONE-STOP BORDER POST • A104",  matGreen, matRed, matSteel);
            if (KenyaNetworkData.Hubs.Length > 46)
                BuildBorderPostArch(tRoot, 46, 52f, "KENYA - UGANDA BORDER", "BUSIA ONE-STOP BORDER POST • B1", matGreen, matRed, matSteel);
        }

        private static void BuildAuthenticKisiiTownIdentity(
            Transform parent,
            Material matConcrete, Material matSteel, Material matGreen, Material matBlue,
            Material matGold, Material matWhite, Material matOffice4K, Material matRed, Material matBrick,
            Material matPitch, Material matGlass, Material matBlack, Material matFlood)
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

            // 4) KISII COMMERCIAL LANDMARKS (Ouru Superstores, Naivas & KCB, Kisii Main Bus Park, Kisii University!)
            //    Multi-part detailed Kenyan commercial plazas: foundation skirt, arcade overhang, shopfront glass,
            //    4K office facade, projecting balcony floor slabs, parapet walls & iconic black Kentank rooftop water tanks!
            (string title, Vector2 offset, Color bannerCol, float h, float w, float d)[] kisiiPlazas =
            {
                ("OURU SUPERSTORES • KISII",  new Vector2( 58f,  46f), new Color(0.84f, 0.38f, 0.08f), 14.0f, 19.0f, 14.5f),
                ("KISII MAIN BUS PARK • ENA", new Vector2( 48f, -52f), new Color(0.08f, 0.32f, 0.64f),  7.8f, 18.0f, 13.5f),
                ("KISII UNIVERSITY • CAMPUS", new Vector2(-62f,  92f), new Color(0.08f, 0.38f, 0.20f), 11.8f, 20.0f, 14.0f),
                ("NAIVAS & KCB • KISII CBD",  new Vector2(-58f, -44f), new Color(0.10f, 0.46f, 0.20f), 15.6f, 19.5f, 15.0f),
            };
            var litShader = matWhite.shader;
            for (int i = 0; i < kisiiPlazas.Length; i++)
            {
                var kp = kisiiPlazas[i];
                Vector2 p2 = FindClearLandmarkPos(kisii.xz + kp.offset, 14f, 14f, 0f);
                float py = KenyaNetworkData.GetElevationAt(p2);
                var bGo = new GameObject($"KisiiLandmark_{i}").transform;
                bGo.SetParent(kRoot, false);
                bGo.SetPositionAndRotation(new Vector3(p2.x, py, p2.y), Quaternion.Euler(0f, i * 28f, 0f));

                var matBanner = MakeMat($"KRL_KisiiBanner_{i}", litShader, kp.bannerCol, 0.34f, 0.06f);
                float groundH = 3.8f;
                float upperH = Mathf.Max(3.4f, kp.h - groundH);

                // Deep foundation skirt so sloped Gusii hillsides never expose a floating corner
                Box("Foundation", bGo, new Vector3(0f, -1.25f, 0f), new Vector3(kp.w + 0.6f, 2.6f, kp.d + 0.6f), matConcrete);

                // Ground-floor recessed commercial shopfront + dark glazing + perimeter arcade columns
                Box("GroundCore", bGo, new Vector3(0f, groundH * 0.5f, 0f), new Vector3(kp.w - 0.5f, groundH, kp.d - 0.5f), matConcrete);
                Box("ShopfrontGlass", bGo, new Vector3(0f, groundH * 0.46f, 0f), new Vector3(kp.w - 0.25f, groundH * 0.72f, kp.d - 0.25f), matGlass);
                Box("ShopfrontTrim", bGo, new Vector3(0f, groundH * 0.14f, 0f), new Vector3(kp.w - 0.15f, 0.55f, kp.d - 0.15f), matBlack);
                for (int cx = -2; cx <= 2; cx++)
                {
                    float px = cx * (kp.w * 0.23f);
                    Box($"ColF_{cx}", bGo, new Vector3(px, groundH * 0.5f, -(kp.d * 0.5f + 0.62f)), new Vector3(0.48f, groundH, 0.48f), matConcrete);
                    Box($"ColB_{cx}", bGo, new Vector3(px, groundH * 0.5f,  (kp.d * 0.5f + 0.62f)), new Vector3(0.48f, groundH, 0.48f), matConcrete);
                }

                // Projecting ground-floor arcade veranda overhang + brand accent fascia strip
                Box("ArcadeOverhang", bGo, new Vector3(0f, groundH + 0.18f, 0f), new Vector3(kp.w + 2.0f, 0.42f, kp.d + 2.0f), matConcrete);
                Box("ArcadeFascia", bGo, new Vector3(0f, groundH + 0.46f, 0f), new Vector3(kp.w + 2.08f, 0.28f, kp.d + 2.08f), matBanner);

                // Upper commercial tower with 4K photographed office facade, recessed curtain glass & corner pilasters
                Box("UpperTower", bGo, new Vector3(0f, groundH + upperH * 0.5f, 0f), new Vector3(kp.w, upperH, kp.d), matOffice4K);
                if (i % 2 == 1 || i == 3)
                {
                    Box("CenterGlassBay", bGo, new Vector3(0f, groundH + upperH * 0.52f, 0f), new Vector3(kp.w * 0.52f, upperH - 0.4f, kp.d + 0.26f), matGlass);
                }
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Box($"Pilaster_{sx}_{sz}", bGo, new Vector3(sx * (kp.w * 0.5f + 0.08f), groundH + upperH * 0.5f, sz * (kp.d * 0.5f + 0.08f)), new Vector3(0.75f, upperH + 0.4f, 0.75f), matWhite);
                    }
                }

                // Projecting concrete balcony / floor slabs every 3.2m story
                for (float fy = groundH + 3.2f; fy < kp.h - 0.6f; fy += 3.2f)
                {
                    Box($"FloorSlab_{fy:0.0}", bGo, new Vector3(0f, fy, 0f), new Vector3(kp.w + 0.75f, 0.26f, kp.d + 0.75f), matConcrete);
                }

                // Raised perimeter parapet wall + flat roof deck + brand crown signboard
                Box("RoofDeck", bGo, new Vector3(0f, kp.h, 0f), new Vector3(kp.w + 0.4f, 0.30f, kp.d + 0.4f), matConcrete);
                float paraY = kp.h + 0.60f;
                Box("ParapetF", bGo, new Vector3(0f, paraY, -kp.d * 0.5f), new Vector3(kp.w + 0.5f, 1.05f, 0.36f), matWhite);
                Box("ParapetB", bGo, new Vector3(0f, paraY,  kp.d * 0.5f), new Vector3(kp.w + 0.5f, 1.05f, 0.36f), matWhite);
                Box("ParapetL", bGo, new Vector3(-kp.w * 0.5f, paraY, 0f), new Vector3(0.36f, 1.05f, kp.d + 0.5f), matWhite);
                Box("ParapetR", bGo, new Vector3( kp.w * 0.5f, paraY, 0f), new Vector3(0.36f, 1.05f, kp.d + 0.5f), matWhite);

                Box("CrownF", bGo, new Vector3(0f, kp.h + 0.92f, -(kp.d * 0.5f + 0.28f)), new Vector3(kp.w + 0.6f, 1.48f, 0.26f), matBanner);
                Box("CrownB", bGo, new Vector3(0f, kp.h + 0.92f,  (kp.d * 0.5f + 0.28f)), new Vector3(kp.w + 0.6f, 1.48f, 0.26f), matBanner);
                WorldSign("SignF", bGo, kp.title, new Vector3(0f, kp.h + 0.92f, -(kp.d * 0.5f + 0.46f)), new Vector2(kp.w - 0.6f, 1.25f), 3.6f, Color.white, Quaternion.identity);
                WorldSign("SignB", bGo, kp.title, new Vector3(0f, kp.h + 0.92f,  (kp.d * 0.5f + 0.46f)), new Vector2(kp.w - 0.6f, 1.25f), 3.6f, Color.white, Quaternion.Euler(0f, 180f, 0f));

                // Rooftop stairwell bulkhead & iconic Kenyan black Kentank water tanks on concrete plinths!
                Box("StairBulkhead", bGo, new Vector3(-kp.w * 0.24f, kp.h + 1.25f, kp.d * 0.16f), new Vector3(3.6f, 2.3f, 3.2f), matConcrete);
                int tankCount = (i % 2 == 0) ? 3 : 2;
                for (int t = 0; t < tankCount; t++)
                {
                    float tx = kp.w * 0.14f + t * 2.15f;
                    float tz = -kp.d * 0.10f + (t % 2) * 1.45f;
                    Box($"TankPlinth_{t}", bGo, new Vector3(tx, kp.h + 0.35f, tz), new Vector3(1.85f, 0.50f, 1.85f), matConcrete);
                    Cyl($"Kentank_{t}", bGo, new Vector3(tx, kp.h + 1.55f, tz), new Vector3(1.65f, 1.05f, 1.65f), matBlack, Quaternion.identity);
                }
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

        // =========================================================================
        // 7. KeNHA YELLOW RUMBLE STRIPS, REFLECTIVE DELINEATOR POSTS & RURAL KPLC POLES (CHUNK-BATCHED!)
        // =========================================================================
        private sealed class RoadsideChunkBuilder
        {
            public readonly string name;
            public readonly List<Vector3> verts = new();
            public readonly List<Vector3> normals = new();
            public readonly List<Vector2> uvs = new();
            public readonly List<int>[] subTris = new List<int>[5]; // 0=Yellow, 1=White, 2=Red, 3=WoodPole, 4=Steel

            public RoadsideChunkBuilder(string name)
            {
                this.name = name;
                for (int i = 0; i < 5; i++) subTris[i] = new List<int>();
            }

            public bool HasGeometry => verts.Count > 0;

            public void AddBox(int matSlot, Vector3 center, Vector3 right, Vector3 up, Vector3 fwd, Vector3 size, Vector2 uvTile)
            {
                Vector3 hx = right * (size.x * 0.5f);
                Vector3 hy = up * (size.y * 0.5f);
                Vector3 hz = fwd * (size.z * 0.5f);
                var tl = subTris[matSlot];

                void Quad(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, Vector3 n, float uScale, float vScale)
                {
                    int b = verts.Count;
                    verts.Add(v0); verts.Add(v1); verts.Add(v2); verts.Add(v3);
                    normals.Add(n); normals.Add(n); normals.Add(n); normals.Add(n);
                    uvs.Add(new Vector2(0f, 0f));
                    uvs.Add(new Vector2(uScale, 0f));
                    uvs.Add(new Vector2(uScale, vScale));
                    uvs.Add(new Vector2(0f, vScale));
                    tl.Add(b); tl.Add(b + 1); tl.Add(b + 2);
                    tl.Add(b); tl.Add(b + 2); tl.Add(b + 3);
                }

                Quad(center - hx + hy - hz, center - hx + hy + hz, center + hx + hy + hz, center + hx + hy - hz,  up,    uvTile.x, uvTile.y);
                Quad(center - hx - hy + hz, center - hx - hy - hz, center + hx - hy - hz, center + hx - hy + hz, -up,    uvTile.x, uvTile.y);
                Quad(center - hx - hy + hz, center + hx - hy + hz, center + hx + hy + hz, center - hx + hy + hz,  fwd,   uvTile.x, uvTile.y);
                Quad(center + hx - hy - hz, center - hx - hy - hz, center - hx + hy - hz, center + hx + hy - hz, -fwd,   uvTile.x, uvTile.y);
                Quad(center + hx - hy + hz, center + hx - hy - hz, center + hx + hy - hz, center + hx + hy + hz,  right, uvTile.x, uvTile.y);
                Quad(center - hx - hy - hz, center - hx - hy + hz, center - hx + hy + hz, center - hx + hy - hz, -right, uvTile.x, uvTile.y);
            }
        }

        private static void BuildKenyanRumbleStripsDelineatorsAndKplcPoles(
            Transform parent, Material matYellow, Material matWhite, Material matRed, Material matWoodPole, Material matSteel)
        {
            var root = new GameObject("Kenya_Roadside_Rumble_Delineators_KPLC").transform;
            root.SetParent(parent, false);

            Material[] palette = { matYellow, matWhite, matRed, matWoodPole, matSteel };
            var chunks = new Dictionary<string, RoadsideChunkBuilder>();
            RoadsideChunkBuilder GetChunk(string key)
            {
                if (!chunks.TryGetValue(key, out var cb))
                {
                    cb = new RoadsideChunkBuilder(key);
                    chunks[key] = cb;
                }
                return cb;
            }

            // Cache river crossing world XZ centers + clearance radii so rumble strips/poles never overlap bridge spans
            var riverZones = new List<(Vector2 xz, float rad)>(KenyaNetworkData.RiverCrossings.Length);
            for (int r = 0; r < KenyaNetworkData.RiverCrossings.Length; r++)
            {
                if (KenyaNetworkData.GetRiverCrossingPose(r, out Vector3 rcPos, out _, out _, out _))
                    riverZones.Add((new Vector2(rcPos.x, rcPos.z), KenyaNetworkData.RiverCrossings[r].bridgeHalfLength + 8f));
            }
            bool IsNearAnyBridge(Vector2 xz)
            {
                for (int r = 0; r < riverZones.Count; r++)
                    if ((xz - riverZones[r].xz).sqrMagnitude < riverZones[r].rad * riverZones[r].rad) return true;
                return false;
            }
            static bool IsNearAnyHub(Vector2 xz, float radius)
            {
                float r2 = radius * radius;
                var hubs = KenyaNetworkData.Hubs;
                for (int h = 0; h < hubs.Length; h++)
                    if ((xz - hubs[h].xz).sqrMagnitude < r2) return true;
                return false;
            }

            // 1) KeNHA Yellow Speed Rumble Strips (4 crisp flat painted bars, zero colliders!) 72m entering all 46 towns
            for (int h = 0; h < KenyaNetworkData.Hubs.Length; h++)
            {
                var hub = KenyaNetworkData.Hubs[h];
                var chunk = GetChunk($"Rumble_{h:00}");
                float[] signs = { -1f, 1f };
                foreach (float sgn in signs)
                {
                    float baseArc = sgn * 72f;
                    if (!KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, baseArc, out Vector3 cPt, out _)) continue;
                    Vector2 cXZ = new(cPt.x, cPt.z);
                    if (!KenyaNetworkData.IsClearOfAllRoundabouts(cXZ, 28f) || IsNearAnyBridge(cXZ)) continue;

                    float hw = KenyaNetworkData.IsInsideMajorCityCorridor(cXZ) ? 10.6f : 7.8f;
                    for (int bar = 0; bar < 4; bar++)
                    {
                        float barArc = baseArc + sgn * (bar * 2.4f);
                        if (!KenyaNetworkData.SampleRoadAlongTown(hub.xz, hub.roadYawDeg, barArc, out Vector3 bp, out Vector3 bf)) continue;
                        Vector2 bXZ = new(bp.x, bp.z);
                        if (!KenyaNetworkData.IsClearOfAllRoundabouts(bXZ, 26f) || IsNearAnyBridge(bXZ)) continue;

                        Vector3 flatFwd = new(bf.x, 0f, bf.z);
                        if (flatFwd.sqrMagnitude < 0.001f) continue;
                        flatFwd.Normalize();
                        Vector3 right = Vector3.Cross(Vector3.up, flatFwd).normalized;
                        Vector3 slopeFwd = bf.sqrMagnitude > 0.001f ? bf.normalized : flatFwd;
                        Vector3 up = Vector3.Cross(slopeFwd, right).normalized;
                        Vector3 pos = new(bp.x, bp.y + 0.055f, bp.z);
                        chunk.AddBox(0, pos, right, up, slopeFwd, new Vector3(hw * 1.90f, 0.03f, 0.42f), Vector2.one);
                    }
                }
            }

            // 2) Reflective White/Red Highway Delineator Guideposts (every 38m, both sides) &
            // 3) KPLC Wooden Utility Poles w/ Steel Crossarms (every 56m, right verge) on rural highway stretches!
            for (int h = 0; h < KenyaNetworkData.Highways.Length; h++)
            {
                var def = KenyaNetworkData.Highways[h];
                var pts = KenyaNetworkData.SampleHighway(def, 10f);
                if (pts == null || pts.Count < 6) continue;

                float cumDist = 0f;
                float nextDelin = 18f;
                float nextPole = 28f;

                for (int i = 1; i < pts.Count - 1; i++)
                {
                    cumDist += Vector3.Distance(pts[i - 1], pts[i]);
                    bool wantDelin = cumDist >= nextDelin;
                    bool wantPole = cumDist >= nextPole;
                    if (!wantDelin && !wantPole) continue;

                    Vector3 p = pts[i];
                    Vector2 pXZ = new(p.x, p.z);
                    if (!KenyaNetworkData.IsClearOfAllRoundabouts(pXZ, 40f) ||
                        KenyaNetworkData.IsPointOnRiverBridge(h, pXZ) ||
                        KenyaNetworkData.IsInsideMajorCityCorridor(pXZ))
                    {
                        if (wantDelin) nextDelin = cumDist + 38f;
                        if (wantPole) nextPole = cumDist + 56f;
                        continue;
                    }

                    Vector3 fwd = pts[i + 1] - pts[i - 1];
                    fwd.y = 0f;
                    if (fwd.sqrMagnitude < 0.01f) continue;
                    fwd.Normalize();
                    Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                    float hw = KenyaNetworkData.GetRoadHalfWidthAt(def, pXZ);
                    int chunkIdx = (int)(cumDist / 340f);

                    if (wantDelin)
                    {
                        nextDelin = cumDist + 38f;
                        if (!IsNearAnyHub(pXZ, 110f))
                        {
                            var dChunk = GetChunk($"Delin_H{h:00}_C{chunkIdx:00}");
                            for (int side = -1; side <= 1; side += 2)
                            {
                                Vector3 dp = p + right * (side * (hw + 2.05f));
                                Vector2 dXZ = new(dp.x, dp.z);
                                if (KenyaNetworkData.DistanceToAnyTarmacEdge(dXZ) < 1.5f) continue;
                                float gy = KenyaNetworkData.GetElevationAt(dp.x, dp.z);
                                // White reflective guidepost + crisp red reflector cap near top
                                dChunk.AddBox(1, new Vector3(dp.x, gy + 0.42f, dp.z), right, Vector3.up, fwd, new Vector3(0.13f, 0.92f, 0.07f), Vector2.one);
                                dChunk.AddBox(2, new Vector3(dp.x, gy + 0.74f, dp.z), right, Vector3.up, fwd, new Vector3(0.145f, 0.17f, 0.085f), Vector2.one);
                            }
                        }
                    }

                    if (wantPole)
                    {
                        nextPole = cumDist + 56f;
                        if (!IsNearAnyHub(pXZ, 125f))
                        {
                            Vector3 kp = p + right * (hw + 6.4f);
                            Vector2 kXZ = new(kp.x, kp.z);
                            if (KenyaNetworkData.DistanceToAnyTarmacEdge(kXZ) >= 4.2f)
                            {
                                float gy = KenyaNetworkData.GetElevationAt(kp.x, kp.z);
                                var kChunk = GetChunk($"KPLC_H{h:00}_C{chunkIdx:00}");
                                // Treated timber KPLC pole embedded 0.8m into sloped hillsides + galvanized crossarm + 3 ceramic insulators
                                kChunk.AddBox(3, new Vector3(kp.x, gy + 4.0f, kp.z), right, Vector3.up, fwd, new Vector3(0.24f, 9.6f, 0.24f), new Vector2(1f, 3f));
                                kChunk.AddBox(4, new Vector3(kp.x, gy + 8.35f, kp.z), right, Vector3.up, fwd, new Vector3(2.10f, 0.14f, 0.14f), Vector2.one);
                                kChunk.AddBox(1, new Vector3(kp.x, gy + 8.50f, kp.z) - right * 0.85f, right, Vector3.up, fwd, new Vector3(0.12f, 0.16f, 0.12f), Vector2.one);
                                kChunk.AddBox(1, new Vector3(kp.x, gy + 8.50f, kp.z),                 right, Vector3.up, fwd, new Vector3(0.12f, 0.16f, 0.12f), Vector2.one);
                                kChunk.AddBox(1, new Vector3(kp.x, gy + 8.50f, kp.z) + right * 0.85f, right, Vector3.up, fwd, new Vector3(0.12f, 0.16f, 0.12f), Vector2.one);
                            }
                        }
                    }
                }
            }

            // Persist all chunk meshes inside one clean asset pack under Meshes/Roads/ so scene saves cleanly without spamming files
            const string meshDir = "Assets/KenyaStreetSim/Meshes/Roads";
            const string packPath = "Assets/KenyaStreetSim/Meshes/Roads/Kenya_Roadside_Props.asset";
            if (!System.IO.Directory.Exists(meshDir)) System.IO.Directory.CreateDirectory(meshDir);
            if (AssetDatabase.LoadMainAssetAtPath(packPath) != null) AssetDatabase.DeleteAsset(packPath);

            bool createdPack = false;
            foreach (var kv in chunks)
            {
                var cb = kv.Value;
                if (!cb.HasGeometry) continue;

                var activeMats = new List<Material>(5);
                var activeTris = new List<List<int>>(5);
                for (int s = 0; s < 5; s++)
                {
                    if (cb.subTris[s].Count > 0)
                    {
                        activeMats.Add(palette[s]);
                        activeTris.Add(cb.subTris[s]);
                    }
                }
                if (activeTris.Count == 0) continue;

                var mesh = new Mesh { name = cb.name };
                if (cb.verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(cb.verts);
                mesh.SetNormals(cb.normals);
                mesh.SetUVs(0, cb.uvs);
                mesh.subMeshCount = activeTris.Count;
                for (int s = 0; s < activeTris.Count; s++) mesh.SetTriangles(activeTris[s], s);
                mesh.RecalculateBounds();

                if (!createdPack)
                {
                    AssetDatabase.CreateAsset(mesh, packPath);
                    createdPack = true;
                }
                else
                {
                    AssetDatabase.AddObjectToAsset(mesh, packPath);
                }

                var go = new GameObject(cb.name);
                go.transform.SetParent(root, false);
                go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = activeMats.ToArray();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
        }

        private static Vector2 FindClearLandmarkPos(Vector2 preferred, float halfW, float halfD, float yawDeg)
        {
            float pad = Mathf.Max(halfW, halfD);
            var stages = Object.FindObjectsByType<BusStageZone>(FindObjectsInactive.Include);
            bool IsValid(Vector2 p) =>
                KenyaNetworkData.IsClearOfAllRoundabouts(p, 34f) &&
                KenyaNetworkData.IsFootprintClearOfAllRoads(new Vector3(p.x, 0f, p.y), halfW, halfD, yawDeg, 5.0f) &&
                !KenyaEnaTerminalBuilder.IsPointInsideAnyTerminal(p, margin: pad + 10f, frontExtra: pad + 16f, cachedStages: stages);

            if (IsValid(preferred)) return preferred;

            for (float rad = 22f; rad <= 240f; rad += 20f)
            {
                for (int a = 0; a < 12; a++)
                {
                    float ang = a * 30f * Mathf.Deg2Rad;
                    Vector2 cand = preferred + new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad);
                    if (IsValid(cand)) return cand;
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

        private static Material MakePbrMat(
            string matName, Shader shader, Color baseCol, float smooth, float metal,
            Texture2D albedo, Texture2D normal, Vector2 tiling, float bumpScale = 1.25f)
        {
            var m = MakeMat(matName, shader, baseCol, smooth, metal);
            if (albedo != null)
            {
                m.SetTexture("_BaseMap", albedo);
                m.SetTextureScale("_BaseMap", tiling);
            }
            else
            {
                m.SetTexture("_BaseMap", null);
            }

            if (normal != null)
            {
                m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_BumpMap", normal);
                m.SetTextureScale("_BumpMap", tiling);
                m.SetFloat("_BumpScale", bumpScale);
            }
            else
            {
                m.DisableKeyword("_NORMALMAP");
                m.SetTexture("_BumpMap", null);
            }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

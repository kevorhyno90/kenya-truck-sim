using System.Collections.Generic;
using KenyaStreetSim.RealWorld;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Procedural civil-engineering mesh builder for NairobiHubWorld.unity (Phase 1):
    /// - Sculpted 4.8 km x 4.8 km Nairobi terrain with crisp biome ground texture
    /// - Dark charcoal tarmac roads, cabro walkways, landscaped medians & lane stripes
    /// - True precast segmental trapezoidal box-girder viaducts (+8.60 m Expressway & +8.20 m flyovers)
    ///   with sloped Jersey parapet walls (with colliders), outer-parapet LED streetlights, and
    ///   central green vertical-garden hammerhead piers strictly inside medians (skipping all intersections!)
    /// - Verified +Y upward-normal 3D Kenyan roundabouts with black/white kerbs & floral domes
    /// - Interactive Blue-Canopy Nairobi Expressway MTC / M-Pesa Toll Plazas (animated barrier gates)
    /// - Authentic KeNHA overhead highway gantries (zero colliders on overhead beams!)
    /// </summary>
    public static class NairobiHubMeshBuilder
    {
        public static void BuildRoadNetworkWorld(
            Transform worldRoot,
            NairobiHubLayoutData layout,
            KenyaRealWorldAssetBank bank,
            Material terrainBiomeMat,
            List<Mesh> outOwnedMeshes = null,
            Material clearVuMeshMat = null)
        {
            var ownedMeshes = outOwnedMeshes ?? new List<Mesh>();
            var fallback = bank?.matStationConcrete ?? new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));

            // 1. Sculpted 4.8 km x 4.8 km Nairobi Highland Metro Terrain (real ridges, hills & carved river valleys!)
            BuildTerrainMesh(worldRoot, layout, terrainBiomeMat ?? bank?.matTerrain ?? fallback, ownedMeshes);

            // 2. Shared high-craft batched road & viaduct buckets
            var tarmacGround = new KenyaArchitectureMeshBuilder.Bucket();
            var tarmacElevated = new KenyaArchitectureMeshBuilder.Bucket();
            var murramOffRoad = new KenyaArchitectureMeshBuilder.Bucket();
            var cabroWalks = new KenyaArchitectureMeshBuilder.Bucket();
            var concreteCurbs = new KenyaArchitectureMeshBuilder.Bucket();
            var viaductBox = new KenyaArchitectureMeshBuilder.Bucket();
            var viaductWalls = new KenyaArchitectureMeshBuilder.Bucket(); // Collidable concrete Jersey barriers (OPEN at all ramp gores!)
            var whiteLines = new KenyaArchitectureMeshBuilder.Bucket();
            var yellowLines = new KenyaArchitectureMeshBuilder.Bucket();
            var blackKerbs = new KenyaArchitectureMeshBuilder.Bucket();
            var grassDomes = new KenyaArchitectureMeshBuilder.Bucket();
            var clearVuFencePanels = new KenyaArchitectureMeshBuilder.Bucket(); // Authentic Heavy-Gauge ClearVu 358 Security Mesh!
            var arch = new KenyaArchitectureMeshBuilder(); // Single central monopiers, streetlights, hedges, guardrails, steel rails

            // 3. Build every road spline (ground arterials, lower backbone, Expressway viaduct, open side-peel ramps, flyovers, climbing lanes, Karura trails)
            for (int r = 0; r < layout.roads.Count; r++)
            {
                BuildSplineGeometry(
                    layout, layout.roads[r], r,
                    tarmacGround, tarmacElevated, murramOffRoad, cabroWalks, concreteCurbs,
                    viaductBox, viaductWalls, whiteLines, yellowLines, arch);
            }

            // 4. Build Landscaped Central Median + Heavy-Gauge ClearVu 358 Metallic Security Mesh Fence along Mombasa/Uhuru/Waiyaki!
            BuildBackboneCentralMedian(layout, concreteCurbs, grassDomes, clearVuFencePanels, arch);

            // 4B. Paint crisp white thermoplastic directional road arrows (EXIT, STRAIGHT, LEFT, CLIMBING LANE!)
            BuildRoadDirectionalArrows(layout, whiteLines);

            // 5. Build Verified Right-Side-Up Multi-Lane 3D Kenyan Roundabouts (with open road mouths & outer perimeter curbs!)
            for (int i = 0; i < layout.roundabouts.Count; i++)
            {
                BuildRoundabout3D(
                    layout, layout.roundabouts[i],
                    tarmacGround, cabroWalks, concreteCurbs, blackKerbs, whiteLines, yellowLines, grassDomes, arch);
            }

            // 6. Emit batched meshes cleanly onto worldRoot
            var roadsRoot = new GameObject("NairobiRoadNetwork").transform;
            roadsRoot.SetParent(worldRoot, false);

            EmitMesh(roadsRoot, "Tarmac_GroundNetwork", tarmacGround, bank?.matTarmac ?? fallback, ownedMeshes, withCollider: true);
            EmitMesh(roadsRoot, "Tarmac_ElevatedViaducts", tarmacElevated, bank?.matTarmac ?? fallback, ownedMeshes, withCollider: true);
            EmitMesh(roadsRoot, "Murram_KaruraOffRoadTrails", murramOffRoad, bank?.matMurram ?? fallback, ownedMeshes, withCollider: true);
            EmitMesh(roadsRoot, "Sidewalks_Cabro", cabroWalks, bank?.matCabroSidewalk ?? fallback, ownedMeshes, withCollider: true);
            EmitMesh(roadsRoot, "Curbs_Precast", concreteCurbs, bank?.matCurb ?? fallback, ownedMeshes, withCollider: false);
            EmitMesh(roadsRoot, "Viaduct_PrecastBoxGirder", viaductBox, bank?.matViaductConcrete ?? fallback, ownedMeshes, withCollider: false);
            EmitMesh(roadsRoot, "Viaduct_JerseyParapetWalls", viaductWalls, bank?.matViaductConcrete ?? fallback, ownedMeshes, withCollider: true);
            EmitMesh(roadsRoot, "Markings_WhiteLines", whiteLines, bank?.matWhiteLine ?? fallback, ownedMeshes, withCollider: false);
            EmitMesh(roadsRoot, "Markings_YellowLines", yellowLines, bank?.matYellowLine ?? fallback, ownedMeshes, withCollider: false);
            EmitMesh(roadsRoot, "Roundabout_BlackKerbs", blackKerbs, bank?.matBlackKerb ?? fallback, ownedMeshes, withCollider: false);
            EmitMesh(roadsRoot, "Landscaping_TurfIslands", grassDomes, bank?.matRoundaboutGrass ?? fallback, ownedMeshes, withCollider: false);
            EmitMesh(roadsRoot, "Expressway_ClearVu358MeshFence", clearVuFencePanels, clearVuMeshMat ?? bank?.matDarkMetalTrim ?? fallback, ownedMeshes, withCollider: false);

            var structRoot = new GameObject("NairobiViaductStructures").transform;
            structRoot.SetParent(worldRoot, false);
            arch.EmitAllMeshes(structRoot, "NairobiHub", bank, ownedMeshes, fallback);

            // 7. Interactive Blue-Canopy Nairobi Expressway MTC / M-Pesa Toll Plazas
            var tollRoot = new GameObject("NairobiExpresswayTollPlazas").transform;
            tollRoot.SetParent(worldRoot, false);
            for (int i = 0; i < layout.tollPlazas.Count; i++)
            {
                BuildTollPlaza3D(tollRoot, layout.tollPlazas[i], bank, fallback);
            }

            // 8. Authentic KeNHA Green Overhead Highway Gantries (elevation-aware, ZERO colliders on overhead beams!)
            var gantryRoot = new GameObject("KeNhaOverheadGantries").transform;
            gantryRoot.SetParent(worldRoot, false);
            BuildKeyNairobiGantries(gantryRoot, layout, bank, fallback);

            // 9. Uhuru Park Boating Lake Water Plane (seated cleanly in its carved basin!)
            BuildUhuruParkLake(worldRoot, bank, fallback);
        }

        // =====================================================================
        // 1. SCULPTED 4.8 KM x 4.8 KM NAIROBI TERRAIN
        // =====================================================================
        private static void BuildTerrainMesh(Transform parent, NairobiHubLayoutData layout, Material mat, List<Mesh> owned)
        {
            const int res = 176;
            float half = NairobiHubLayoutData.WorldHalfExtent;
            float span = half * 2f;

            var verts = new Vector3[(res + 1) * (res + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[res * res * 6];

            int vi = 0;
            for (int iz = 0; iz <= res; iz++)
            {
                float vz = iz / (float)res;
                float z = -half + vz * span;
                for (int ix = 0; ix <= res; ix++)
                {
                    float vx = ix / (float)res;
                    float x = -half + vx * span;
                    float y = layout.SampleTerrainHeight(x, z);
                    verts[vi] = new Vector3(x, y, z);
                    uvs[vi] = new Vector2(vx, vz);
                    vi++;
                }
            }

            int ti = 0;
            int stride = res + 1;
            for (int iz = 0; iz < res; iz++)
            {
                for (int ix = 0; ix < res; ix++)
                {
                    int i00 = iz * stride + ix;
                    int i10 = i00 + 1;
                    int i01 = i00 + stride;
                    int i11 = i01 + 1;
                    // +Y upward winding in Unity left-handed coords: (i00, i01, i10) & (i10, i01, i11)
                    tris[ti++] = i00; tris[ti++] = i01; tris[ti++] = i10;
                    tris[ti++] = i10; tris[ti++] = i01; tris[ti++] = i11;
                }
            }

            var mesh = new Mesh { name = "NairobiHub_TerrainMesh", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            owned.Add(mesh);

            var go = new GameObject("NairobiHubTerrain");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        // =====================================================================
        // 2. ROAD SPLINE, BOX-GIRDER VIADUCT, PARAPETS, LAMPS & PIERS
        // =====================================================================
        private static void BuildSplineGeometry(
            NairobiHubLayoutData layout,
            NairobiRoadSpline sp,
            int roadIdx,
            KenyaArchitectureMeshBuilder.Bucket tarmacGround,
            KenyaArchitectureMeshBuilder.Bucket tarmacElevated,
            KenyaArchitectureMeshBuilder.Bucket murramOffRoad,
            KenyaArchitectureMeshBuilder.Bucket cabroWalks,
            KenyaArchitectureMeshBuilder.Bucket concreteCurbs,
            KenyaArchitectureMeshBuilder.Bucket viaductBox,
            KenyaArchitectureMeshBuilder.Bucket viaductWalls,
            KenyaArchitectureMeshBuilder.Bucket whiteLines,
            KenyaArchitectureMeshBuilder.Bucket yellowLines,
            KenyaArchitectureMeshBuilder arch)
        {
            if (sp.samples.Count < 2) return;

            bool isOffRoad = sp.kind == NairobiRoadKind.OffRoadTrack;
            float hw = sp.halfWidth;
            float deckDepth = Mathf.Max(1.1f, sp.deckThickness);
            float nextPierS = 24f;
            float nextLampS = 18f;

            for (int i = 0; i < sp.samples.Count - 1; i++)
            {
                var a = sp.samples[i];
                var b = sp.samples[i + 1];
                float segLen = Vector3.Distance(a.position, b.position);
                if (segLen < 0.05f) continue;

                float localGroundA = layout.SampleRoadElevationAt(a.position.x, a.position.z);
                float localGroundB = layout.SampleRoadElevationAt(b.position.x, b.position.z);
                float clearA = a.position.y - localGroundA;
                float clearB = b.position.y - localGroundB;
                bool elevSeg = a.isElevated || b.isElevated || Mathf.Max(clearA, clearB) > 0.42f;
                var tarmac = isOffRoad ? murramOffRoad : (elevSeg ? tarmacElevated : tarmacGround);

                Vector3 rA = new Vector3(a.rightXZ.x, 0f, a.rightXZ.y);
                Vector3 rB = new Vector3(b.rightXZ.x, 0f, b.rightXZ.y);
                Vector2 midXZ = new Vector2((a.position.x + b.position.x) * 0.5f, (a.position.z + b.position.z) * 0.5f);
                Vector2 midUV = NairobiHubLayoutData.ToBackboneUV(midXZ);
                Vector2 aXZ = new Vector2(a.position.x, a.position.z);
                Vector2 bXZ = new Vector2(b.position.x, b.position.z);
                Vector2 selfTan = new Vector2(b.position.x - a.position.x, b.position.z - a.position.z);
                if (selfTan.sqrMagnitude > 0.0001f) selfTan.Normalize();

                // Check open Expressway gore throats (so parapets, crash rails & yellow lines OPEN cleanly at every exit/inlet!)
                // Note: Expressway runs SE -> NW (DirNW), so +right = DirNE (+v, sideSign=+1) and -right = -DirNE (-v, sideSign=-1)!
                bool openLeftWall = false;
                bool openRightWall = false;
                if (sp.kind == NairobiRoadKind.ExpresswayViaduct)
                {
                    openLeftWall = layout.IsInExpresswayGore(midUV.x, -1);
                    openRightWall = layout.IsInExpresswayGore(midUV.x, +1);
                }
                else if (sp.kind == NairobiRoadKind.ExpresswayRamp && Mathf.Abs(midUV.y) < 17.8f)
                {
                    // Suppress the ramp's INNER parapet wall facing the Expressway along the entire flush merge/exit gore!
                    // Ramp tangent heading determines whether the Expressway (v=0) is on the ramp's left (-r) or right (+r)!
                    Vector3 toCenter = new Vector3(-midXZ.x, 0f, -midXZ.y);
                    // Project (-sideSign * DirNE) onto ramp right vector rA!
                    Vector2 inwardDir = -sp.carriagewaySide * NairobiHubLayoutData.DirNE;
                    float dotR = Vector2.Dot(inwardDir, a.rightXZ);
                    if (dotR < 0f) openLeftWall = true;
                    else openRightWall = true;
                }
                else if (sp.isDualCarriagewayHalf)
                {
                    // Open lower carriageway's OUTER sidewalk & guardrail where an Expressway ground collector merges in!
                    if (layout.IsInGroundCollectorMerge(midUV.x, sp.carriagewaySide))
                    {
                        if (sp.carriagewaySide < 0) openLeftWall = true;
                        else openRightWall = true;
                    }
                }

                // =============================================================
                // ROUNDABOUT CUTOUT & BELL-MOUTH FLARE (Ground roads only!)
                // Eliminates medians/sidewalks/stripes cutting through roundabouts
                // and smoothly flares approaching road widths right into the 3-lane ring!
                // =============================================================
                bool inRoundaboutFlare = false;
                float flareA = 0f, flareB = 0f;
                if (!elevSeg && !isOffRoad)
                {
                    bool skipInsideIsland = false;
                    for (int rbIdx = 0; rbIdx < layout.roundabouts.Count; rbIdx++)
                    {
                        var rb = layout.roundabouts[rbIdx];
                        float dMid = Vector2.Distance(midXZ, rb.center);
                        if (dMid < rb.innerRadius + 0.6f)
                        {
                            skipInsideIsland = true;
                            break;
                        }
                        if (dMid < rb.outerRadius + 11.0f)
                        {
                            inRoundaboutFlare = true;
                            float dA = Vector2.Distance(aXZ, rb.center);
                            float dB = Vector2.Distance(bXZ, rb.center);
                            float maxBell = Mathf.Clamp(rb.outerRadius * 0.16f, 2.8f, 4.4f);
                            flareA = Mathf.Max(flareA, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rb.outerRadius + 11f, rb.outerRadius - 1f, dA)) * maxBell);
                            flareB = Mathf.Max(flareB, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rb.outerRadius + 11f, rb.outerRadius - 1f, dB)) * maxBell);
                        }
                    }
                    if (skipInsideIsland) continue;
                }

                // =============================================================
                // GROUND CROSS-INTERSECTION CLEARANCE CHECK
                // Cleanly opens medians, sidewalks, curbs & lane stripes wherever
                // two ground roads cross — ZERO overlapping curbs or z-fighting!
                // =============================================================
                float distToCrossEdge = 999f;
                if (!elevSeg && !isOffRoad)
                {
                    distToCrossEdge = GetDistanceToCrossingGroundRoadEdge(layout, sp, midXZ, selfTan);
                }
                bool suppressStripes   = inRoundaboutFlare || distToCrossEdge < 2.0f;
                bool suppressSidewalks = inRoundaboutFlare || distToCrossEdge < 4.2f;
                bool suppressMedian    = inRoundaboutFlare || distToCrossEdge < 6.2f;

                // Deterministic micro-Y layering by road hierarchy (+ flush 0.00 m Expressway ramp gore, ZERO bumps!)
                float yBias = 0f;
                if (isOffRoad) yBias = -0.014f;
                else if (sp.kind == NairobiRoadKind.ExpresswayRamp) yBias = (Mathf.Abs(midUV.y) < 16.5f) ? -0.004f : +0.004f;
                else if (!elevSeg)
                {
                    float tier = sp.kind == NairobiRoadKind.ArterialCarriageway ? +0.009f
                               : (sp.kind == NairobiRoadKind.Superhighway ? +0.005f : 0.000f);
                    yBias = tier + (roadIdx % 5) * 0.0007f;
                }

                Vector3 pA = a.position + Vector3.up * yBias;
                Vector3 pB = b.position + Vector3.up * yBias;

                // Driving asphalt/murram deck (strict +Y upward winding: left0, right0, left1, right1!)
                float hwA = hw + flareA;
                float hwB = hw + flareB;
                Vector3 lA = pA - rA * hwA;
                Vector3 rrA = pA + rA * hwA;
                Vector3 lB = pB - rB * hwB;
                Vector3 rrB = pB + rB * hwB;
                float u0 = a.sDist * 0.08f;
                float u1 = b.sDist * 0.08f;
                tarmac.AddQuad(lA, rrA, lB, rrB, new Vector2(0f, u0), new Vector2(hwA * 0.25f, u0), new Vector2(0f, u1), new Vector2(hwB * 0.25f, u1));

                // Karura Forest Off-Road Track: rustic KFS trail posts every 28 m, NO painted urban tarmac markings!
                if (isOffRoad)
                {
                    if (b.sDist >= nextLampS)
                    {
                        nextLampS = b.sDist + 28f;
                        Vector3 mid = (pA + pB) * 0.5f;
                        Vector3 rMid = ((rA + rB) * 0.5f).normalized;
                        Vector3 fwd = (pB - pA);
                        float yawRad = Mathf.Atan2(fwd.x, fwd.z);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Vector3 postPos = mid + rMid * (side * (hw + 0.85f));
                            KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterTerra, postPos, yawRad, Vector3.zero, 0.11f, 1.05f, 6, true);
                            KenyaArchitectureMeshBuilder.AddBox(arch.accentYellow, postPos, yawRad, new Vector3(0f, 0.88f, 0f), new Vector3(0.24f, 0.16f, 0.24f));
                        }
                    }
                    continue;
                }

                // Yellow outer shoulder edge lines (+0.024 m above asphalt — cleanly opened at intersections, roundabouts & Expressway ramp gores!)
                float edgeIn = hw - 0.34f;
                if (!suppressStripes)
                {
                    if (!openLeftWall)
                        AddRoadRibbon(yellowLines, pA, pB, rA, rB, -edgeIn - 0.14f, -edgeIn + 0.14f, 0.024f, a.sDist, b.sDist);
                    else if (((int)(a.sDist / 4.5f) % 2) == 0)
                        AddRoadRibbon(whiteLines, pA, pB, rA, rB, -edgeIn - 0.12f, -edgeIn + 0.12f, 0.025f, a.sDist, b.sDist); // Crisp dashed exit/merge lane guide!

                    if (!openRightWall)
                        AddRoadRibbon(yellowLines, pA, pB, rA, rB, +edgeIn - 0.14f, +edgeIn + 0.14f, 0.024f, a.sDist, b.sDist);
                    else if (((int)(a.sDist / 4.5f) % 2) == 0)
                        AddRoadRibbon(whiteLines, pA, pB, rA, rB, +edgeIn - 0.12f, +edgeIn + 0.12f, 0.025f, a.sDist, b.sDist); // Crisp dashed exit/merge lane guide!

                    // Phase 3: Crisp Emerald-Green CBD PSV / Bus Priority Lane markings on Moi, Kenyatta & Haile Selassie Aves!
                    if (!elevSeg && sp.kind == NairobiRoadKind.CityBoulevard &&
                        (sp.name.Contains("Moi Avenue") || sp.name.Contains("Kenyatta Avenue") || sp.name.Contains("Haile Selassie Avenue")))
                    {
                        AddRoadRibbon(arch.canopyAccent, pA, pB, rA, rB, -edgeIn + 0.25f, -edgeIn + 0.65f, 0.026f, a.sDist, b.sDist);
                        AddRoadRibbon(arch.canopyAccent, pA, pB, rA, rB, +edgeIn - 0.65f, +edgeIn - 0.25f, 0.026f, a.sDist, b.sDist);
                    }
                }

                // Centerline / dashed lane dividers (cleanly suppressed inside intersections & roundabout flares!)
                bool dashOn = ((int)(a.sDist / 6.5f) % 2) == 0;
                if (sp.hasCenterMedian)
                {
                    if (!suppressMedian)
                    {
                        // Solid double-yellow median edge stripes flanking the central jersey/kerb divider
                        AddRoadRibbon(yellowLines, pA, pB, rA, rB, -0.58f, -0.40f, 0.026f, a.sDist, b.sDist);
                        AddRoadRibbon(yellowLines, pA, pB, rA, rB, +0.40f, +0.58f, 0.026f, a.sDist, b.sDist);
                        // Crisp central precast Jersey divider — smoothly tapers from ground median curb (0.20 m)
                        // up to full elevated Jersey barrier (0.72 m) with ZERO vertical notch/step on flyover ramps!
                        if (elevSeg || sp.kind == NairobiRoadKind.ExpresswayViaduct)
                        {
                            float medClear = Mathf.Max(clearA, clearB);
                            float medH = Mathf.Lerp(0.20f, 0.72f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 1.85f, medClear)));
                            AddExtrudedConcreteBarrier(viaductWalls, pA, pB, rA, rB, 0f, 0.36f, medH);
                        }
                        else
                        {
                            AddExtrudedCurb(concreteCurbs, pA, pB, rA, rB, -0.38f, +0.38f, 0.20f);
                        }
                    }
                    // Dashed lane dividers in each direction (3 full lanes per side on Climbing-Lane Superhighways, 2 per side elsewhere!)
                    if (dashOn && !suppressStripes)
                    {
                        if (sp.hasClimbingLane && hw >= 10.5f)
                        {
                            float l1 = hw * 0.34f;
                            float l2 = hw * 0.67f;
                            AddRoadRibbon(whiteLines, pA, pB, rA, rB, -l1 - 0.09f, -l1 + 0.09f, 0.025f, a.sDist, b.sDist);
                            AddRoadRibbon(whiteLines, pA, pB, rA, rB, -l2 - 0.09f, -l2 + 0.09f, 0.025f, a.sDist, b.sDist);
                            AddRoadRibbon(whiteLines, pA, pB, rA, rB, +l1 - 0.09f, +l1 + 0.09f, 0.025f, a.sDist, b.sDist);
                            AddRoadRibbon(whiteLines, pA, pB, rA, rB, +l2 - 0.09f, +l2 + 0.09f, 0.025f, a.sDist, b.sDist);
                        }
                        else
                        {
                            float midLane = hw * 0.50f;
                            AddRoadRibbon(whiteLines, pA, pB, rA, rB, -midLane - 0.09f, -midLane + 0.09f, 0.025f, a.sDist, b.sDist);
                            AddRoadRibbon(whiteLines, pA, pB, rA, rB, +midLane - 0.09f, +midLane + 0.09f, 0.025f, a.sDist, b.sDist);
                        }
                    }
                }
                else if (sp.isDualCarriagewayHalf)
                {
                    // 3-lane one-way carriageway (Mombasa Rd / Uhuru Hwy / Waiyaki Way): 2 dashed white lane lines!
                    if (dashOn && !suppressStripes)
                    {
                        float l1 = -hw * 0.33f;
                        float l2 = +hw * 0.33f;
                        AddRoadRibbon(whiteLines, pA, pB, rA, rB, l1 - 0.09f, l1 + 0.09f, 0.025f, a.sDist, b.sDist);
                        AddRoadRibbon(whiteLines, pA, pB, rA, rB, l2 - 0.09f, l2 + 0.09f, 0.025f, a.sDist, b.sDist);
                    }
                }
                else if (dashOn && !suppressStripes)
                {
                    // Two-lane street or ramp centerline
                    if (sp.isOneWay)
                        AddRoadRibbon(whiteLines, pA, pB, rA, rB, -0.09f, +0.09f, 0.025f, a.sDist, b.sDist);
                    else
                        AddRoadRibbon(yellowLines, pA, pB, rA, rB, -0.10f, +0.10f, 0.025f, a.sDist, b.sDist);
                }

                // GROUND ROAD: Cabro NMT pedestrian sidewalks + River Bridge parapets (open at intersections, roundabouts & collector merges!)
                bool overRiverBridge = !elevSeg && !isOffRoad && NairobiHubLayoutData.SampleWaterCarveDepth(midXZ.x, midXZ.y) > 0.35f;
                if (overRiverBridge)
                {
                    // Authentic concrete Nairobi River / Mathare River / Ngong River bridge deck side beams & steel bridge rails!
                    AddTrapezoidalBoxGirderSegment(viaductBox, pA, pB, rA, rB, hw + 0.45f, 0.85f);
                    AddExtrudedConcreteBarrier(viaductWalls, pA, pB, rA, rB, -(hw + 0.24f), 0.20f, 0.85f);
                    AddExtrudedConcreteBarrier(viaductWalls, pA, pB, rA, rB, +(hw + 0.24f), 0.20f, 0.85f);
                    AddRailBar(arch.steelPole, pA, pB, rA, rB, -(hw + 0.26f), 1.08f, 0.07f);
                    AddRailBar(arch.steelPole, pA, pB, rA, rB, +(hw + 0.26f), 1.08f, 0.07f);
                }
                else if (!elevSeg && sp.hasSidewalks && !suppressSidewalks)
                {
                    float walkW = (sp.kind == NairobiRoadKind.ArterialCarriageway || sp.kind == NairobiRoadKind.Superhighway) ? 3.5f : 2.4f;
                    bool buildLeftWalk = (!sp.isDualCarriagewayHalf || sp.carriagewaySide < 0) && !openLeftWall;
                    bool buildRightWalk = (!sp.isDualCarriagewayHalf || sp.carriagewaySide > 0) && !openRightWall;
                    if (buildLeftWalk)
                    {
                        AddExtrudedCurb(concreteCurbs, pA, pB, rA, rB, -hw - 0.30f, -hw, 0.14f);
                        AddRoadRibbon(cabroWalks, pA, pB, rA, rB, -hw - 0.30f - walkW, -hw - 0.30f, 0.14f, a.sDist, b.sDist);
                    }
                    if (buildRightWalk)
                    {
                        AddExtrudedCurb(concreteCurbs, pA, pB, rA, rB, +hw, +hw + 0.30f, 0.14f);
                        AddRoadRibbon(cabroWalks, pA, pB, rA, rB, +hw + 0.30f, +hw + 0.30f + walkW, 0.14f, a.sDist, b.sDist);
                    }
                }

                // GALVANIZED STEEL W-BEAM HIGHWAY GUARDRAILS ("Road Rails Where They Are" — open cleanly at collector merges!)
                if (!elevSeg && !overRiverBridge && !isOffRoad && !suppressSidewalks &&
                    (sp.kind == NairobiRoadKind.Superhighway || sp.kind == NairobiRoadKind.ArterialCarriageway))
                {
                    if (!IsNearAnyTollPlaza(layout, midXZ, 36f) && !IsNearAnyTerminalOrPoi(layout, midXZ, 38f))
                    {
                        bool railLeft = (!sp.isDualCarriagewayHalf || sp.carriagewaySide < 0) && !openLeftWall;
                        bool railRight = (!sp.isDualCarriagewayHalf || sp.carriagewaySide > 0) && !openRightWall;
                        float railOff = hw + 0.55f;
                        if (railLeft)
                            AddHighwayGuardrailSegment(arch, pA, pB, rA, rB, -railOff, (i % 2) == 0);
                        if (railRight)
                            AddHighwayGuardrailSegment(arch, pA, pB, rA, rB, +railOff, (i % 2) == 0);
                    }
                }

                // ELEVATED VIADUCT / FLYOVER / RAMP: Trapezoidal Box-Girder + OPEN GORE PARAPETS + Elevation-Aware Abutments!
                if (elevSeg)
                {
                    float clearH = Mathf.Min(clearA, clearB);
                    float maxClear = Mathf.Max(clearA, clearB);
                    float localDepth = Mathf.Min(deckDepth, Mathf.Max(0.42f, clearH + 0.14f));
                    AddTrapezoidalBoxGirderSegment(viaductBox, pA, pB, rA, rB, hw + 0.42f, localDepth);

                    // Smoothly tapered collidable concrete Jersey parapet — 100% OPEN across all 6 Expressway exit/entry gores!
                    float wallH = Mathf.Lerp(0.16f, 1.02f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 1.85f, maxClear)));
                    if (!openLeftWall)
                        AddExtrudedConcreteBarrier(viaductWalls, pA, pB, rA, rB, -(hw + 0.22f), 0.22f, wallH);
                    if (!openRightWall)
                        AddExtrudedConcreteBarrier(viaductWalls, pA, pB, rA, rB, +(hw + 0.22f), 0.22f, wallH);

                    if (maxClear >= 1.2f)
                    {
                        if (!openLeftWall)
                            AddRailBar(arch.steelPole, pA, pB, rA, rB, -(hw + 0.24f), wallH + 0.22f, 0.08f);
                        if (!openRightWall)
                            AddRailBar(arch.steelPole, pA, pB, rA, rB, +(hw + 0.24f), wallH + 0.22f, 0.08f);
                    }

                    // Solid MSE reinforced-concrete retaining embankment wall up to clearH = 5.0 m + closed concrete headwall!
                    float localGroundMid = (localGroundA + localGroundB) * 0.5f;
                    if (clearH < 5.0f)
                    {
                        AddAbutmentRetainingSkirt(viaductBox, pA, pB, rA, rB, hw + 0.30f, localGroundMid - 0.35f);
                        if ((clearA < 5.0f && clearB >= 5.0f) || (clearB < 5.0f && clearA >= 5.0f))
                        {
                            Vector3 endP = clearB >= 5.0f ? pB : pA;
                            Vector3 endR = clearB >= 5.0f ? rB : rA;
                            float endG = clearB >= 5.0f ? localGroundB : localGroundA;
                            AddAbutmentHeadwallCap(viaductBox, endP, endR, hw + 0.34f, endG - 0.35f);
                        }
                    }
                }

                // ELEVATED PIERS (Single Huge Central Monopiers strictly underneath box-girder, elevation-aware!)
                if (sp.hasPiers && elevSeg && b.sDist >= nextPierS)
                {
                    nextPierS = b.sDist + Mathf.Min(sp.pierSpacing, 28f);
                    Vector3 mid = (a.position + b.position) * 0.5f;
                    float localGroundMid = layout.SampleRoadElevationAt(mid.x, mid.z);
                    float clearH = mid.y - deckDepth - localGroundMid;
                    if (clearH >= 3.4f)
                    {
                        bool skip = false;
                        if (sp.kind == NairobiRoadKind.ExpresswayViaduct && layout.ShouldSkipBackbonePier(midXZ))
                            skip = true;
                        if (layout.IsNearAnyRoundaboutOrCrossroad(midXZ, radiusPad: 12f))
                            skip = true;
                        if (!skip && sp.kind != NairobiRoadKind.ExpresswayViaduct)
                        {
                            if (IsPointOnPerpendicularGroundRoad(layout, sp, midXZ))
                                skip = true;
                        }

                        if (!skip)
                        {
                            Vector3 fwd = (b.position - a.position);
                            float yawRad = Mathf.Atan2(fwd.x, fwd.z);
                            Vector3 pierOrigin = new Vector3(mid.x, localGroundMid - 0.14f, mid.z);
                            if (sp.kind == NairobiRoadKind.ExpresswayRamp)
                            {
                                Vector2 uv = NairobiHubLayoutData.ToBackboneUV(midXZ);
                                if (Mathf.Abs(uv.y) >= 22.5f)
                                {
                                    arch.AddExpresswaySingleRampColumn(pierOrigin, yawRad, clearH + 0.34f, hw);
                                }
                            }
                            else
                            {
                                arch.AddExpresswayHammerheadPier(pierOrigin, yawRad, clearH + 0.34f, hw);
                            }
                        }
                    }
                }

                // STREETLIGHTS (Mounted strictly OUTSIDE parapets on viaducts — skipping open ramp gores!)
                if (b.sDist >= nextLampS)
                {
                    float lampStep = elevSeg ? 38f : 42f;
                    nextLampS = b.sDist + lampStep;
                    Vector3 mid = (a.position + b.position) * 0.5f;
                    Vector3 fwd = (b.position - a.position);
                    float yawRad = Mathf.Atan2(fwd.x, fwd.z);
                    Vector3 rMid = ((rA + rB) * 0.5f).normalized;

                    if (elevSeg && sp.kind != NairobiRoadKind.ExpresswayRamp)
                    {
                        if (!openLeftWall)
                        {
                            Vector3 leftLampPos = mid - rMid * (hw + 0.52f) + Vector3.up * 0.95f;
                            AddElevatedParapetLamp(arch, leftLampPos, yawRad + Mathf.PI * 0.5f);
                        }
                        if (!openRightWall)
                        {
                            Vector3 rightLampPos = mid + rMid * (hw + 0.52f) + Vector3.up * 0.95f;
                            AddElevatedParapetLamp(arch, rightLampPos, yawRad - Mathf.PI * 0.5f);
                        }
                    }
                    else if (!elevSeg && !sp.isDualCarriagewayHalf && sp.kind != NairobiRoadKind.CityBoulevard)
                    {
                        // Outer sidewalk boulevard LED lamps (alternating left/right for crisp rhythm)
                        int side = (((int)(b.sDist / lampStep)) % 2 == 0) ? 1 : -1;
                        Vector3 lampPos = mid + rMid * (side * (hw + 2.4f));
                        Vector2 lampXZ = new Vector2(lampPos.x, lampPos.z);
                        if (!layout.IsNearAnyRoundaboutOrCrossroad(lampXZ, 6f) && !IsNearAnyTollPlaza(layout, lampXZ, 42f))
                        {
                            AddGroundBoulevardLamp(arch, lampPos, yawRad + (side > 0 ? -Mathf.PI * 0.5f : Mathf.PI * 0.5f));
                        }
                    }
                }
            }
        }

        private static bool IsNearAnyTollPlaza(NairobiHubLayoutData layout, Vector2 pt, float pad)
        {
            for (int i = 0; i < layout.tollPlazas.Count; i++)
            {
                var tp = layout.tollPlazas[i].position;
                if (Vector2.Distance(pt, new Vector2(tp.x, tp.z)) < pad) return true;
            }
            return false;
        }

        private static bool IsNearAnyTerminalOrPoi(NairobiHubLayoutData layout, Vector2 pt, float pad)
        {
            for (int i = 0; i < layout.terminals.Count; i++)
            {
                var tm = layout.terminals[i];
                if (Vector2.Distance(pt, tm.roadConnectXZ) < pad) return true;
            }
            for (int i = 0; i < layout.servicePois.Count; i++)
            {
                var sp = layout.servicePois[i];
                if (Vector2.Distance(pt, sp.roadConnectXZ) < pad) return true;
            }
            return false;
        }

        private static bool IsPointOnPerpendicularGroundRoad(NairobiHubLayoutData layout, NairobiRoadSpline self, Vector2 pt)
        {
            for (int r = 0; r < layout.roads.Count; r++)
            {
                var other = layout.roads[r];
                if (other == self || other.IsElevatedKind) continue;
                for (int s = 0; s < other.samples.Count - 1; s++)
                {
                    if (other.samples[s].isElevated) continue;
                    Vector3 a3 = other.samples[s].position;
                    Vector3 b3 = other.samples[s + 1].position;
                    float d = NairobiHubLayoutData.DistPointToSegmentXZ(pt, new Vector2(a3.x, a3.z), new Vector2(b3.x, b3.z));
                    if (d < other.halfWidth + 4.5f) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Computes clearance from a ground road segment to the carriageway edge of any crossing/non-parallel ground road.
        /// Used to cleanly open medians, sidewalks, curbs & lane stripes at every Nairobi intersection!
        /// </summary>
        private static float GetDistanceToCrossingGroundRoadEdge(
            NairobiHubLayoutData layout, NairobiRoadSpline self, Vector2 pt, Vector2 selfTan)
        {
            float minEdgeDist = 999f;
            for (int r = 0; r < layout.roads.Count; r++)
            {
                var other = layout.roads[r];
                if (other == self || other.kind == NairobiRoadKind.ExpresswayViaduct || other.kind == NairobiRoadKind.OffRoadTrack)
                    continue;
                // Two parallel halves of the same dual carriageway never cross each other
                if (self.isDualCarriagewayHalf && other.isDualCarriagewayHalf) continue;

                for (int s = 0; s < other.samples.Count - 1; s++)
                {
                    var sa = other.samples[s];
                    var sb = other.samples[s + 1];
                    if (sa.isElevated || sb.isElevated) continue;

                    Vector2 oa = new Vector2(sa.position.x, sa.position.z);
                    Vector2 ob = new Vector2(sb.position.x, sb.position.z);
                    float d = NairobiHubLayoutData.DistPointToSegmentXZ(pt, oa, ob);
                    float edgeD = d - other.halfWidth;
                    if (edgeD >= minEdgeDist || edgeD > 7.5f) continue;

                    // Ignore parallel adjacent collectors running side-by-side unless actually merging into the tarmac!
                    Vector2 oTan = ob - oa;
                    if (oTan.sqrMagnitude > 0.0001f) oTan.Normalize();
                    if (Mathf.Abs(Vector2.Dot(selfTan, oTan)) > 0.90f && edgeD > 0.4f) continue;

                    minEdgeDist = edgeD;
                }
            }
            return minEdgeDist;
        }

        /// <summary>
        /// Checks if a point on a roundabout's outer perimeter rim sits inside an entering/exiting road mouth
        /// so outer curbs & yellow shoulder rings cleanly OPEN at every approach lane!
        /// </summary>
        private static bool IsRoundaboutRimOpenForRoad(NairobiHubLayoutData layout, NairobiRoundaboutDef rb, Vector2 rimPt)
        {
            for (int r = 0; r < layout.roads.Count; r++)
            {
                var rd = layout.roads[r];
                if (rd.kind == NairobiRoadKind.ExpresswayViaduct || rd.kind == NairobiRoadKind.OffRoadTrack) continue;
                for (int s = 0; s < rd.samples.Count - 1; s++)
                {
                    var sa = rd.samples[s];
                    var sb = rd.samples[s + 1];
                    if (sa.isElevated || sb.isElevated) continue;
                    float d = NairobiHubLayoutData.DistPointToSegmentXZ(
                        rimPt, new Vector2(sa.position.x, sa.position.z), new Vector2(sb.position.x, sb.position.z));
                    if (d < rd.halfWidth + 3.8f) return true;
                }
            }
            return false;
        }

        // =====================================================================
        // 3. LOWER BACKBONE CENTRAL LANDSCAPED MEDIAN + AUTHENTIC HEAVY-GAUGE
        //    CLEARVU / 358 ANTI-CLIMB METALLIC SECURITY MESH FENCE (MOMBASA RD / UHURU HWY / WAIYAKI WAY!)
        // =====================================================================
        private static void BuildBackboneCentralMedian(
            NairobiHubLayoutData layout,
            KenyaArchitectureMeshBuilder.Bucket concreteCurbs,
            KenyaArchitectureMeshBuilder.Bucket grassDomes,
            KenyaArchitectureMeshBuilder.Bucket clearVuMesh,
            KenyaArchitectureMeshBuilder arch)
        {
            // Runs between the two lower carriageways along u in [-1560, +1560], skipping every cross-street!
            Vector3 rightNE = new Vector3(NairobiHubLayoutData.DirNE.x, 0f, NairobiHubLayoutData.DirNE.y);
            float yawNW = Mathf.Atan2(NairobiHubLayoutData.DirNW.x, NairobiHubLayoutData.DirNW.y);

            for (float u = -1540f; u < 1540f; u += 12f)
            {
                float uMid = u + 6f;
                Vector2 midXZ = NairobiHubLayoutData.FromBackboneUV(uMid, 0f);
                if (layout.ShouldSkipBackbonePier(midXZ)) continue;

                Vector2 aXZ = NairobiHubLayoutData.FromBackboneUV(u, 0f);
                Vector2 bXZ = NairobiHubLayoutData.FromBackboneUV(u + 12f, 0f);
                float yA = layout.SampleRoadElevationAt(aXZ.x, aXZ.y);
                float yB = layout.SampleRoadElevationAt(bXZ.x, bXZ.y);
                float yMid = (yA + yB) * 0.5f;
                Vector3 pA = new Vector3(aXZ.x, yA, aXZ.y);
                Vector3 pB = new Vector3(bXZ.x, yB, bXZ.y);

                // Raised curb walls + lush green Kikuyu grass island (width 4.0 m)
                AddExtrudedCurb(concreteCurbs, pA, pB, rightNE, rightNE, -2.05f, -1.75f, 0.22f);
                AddExtrudedCurb(concreteCurbs, pA, pB, rightNE, rightNE, +1.75f, +2.05f, 0.22f);
                AddRoadRibbon(grassDomes, pA, pB, rightNE, rightNE, -1.78f, +1.78f, 0.21f, u, u + 12f);

                // Authentic Nairobi creeping green hedge runner between single monopiers
                Vector3 center = new Vector3(midXZ.x, yMid + 0.20f, midXZ.y);
                arch.AddMedianFlowerBedAndHedge(center, yawNW, 9.6f, 1.50f, Mathf.Abs((int)uMid));

                // REAL NAIROBI EXPRESSWAY HEAVY-GAUGE CLEARVU / 358 METALLIC ANTI-CLIMB MESH FENCE!
                // Separates the Nairobi Expressway central pier reserve from both normal ground carriageways
                // (2.15 m tall powder-coated steel mesh panels + rigid posts every 4 m + top/bottom steel rails!)
                for (int side = -1; side <= 1; side += 2)
                {
                    float fOff = side * 1.88f;
                    Vector3 fA0 = pA + rightNE * fOff + Vector3.up * 0.22f;
                    Vector3 fB0 = pB + rightNE * fOff + Vector3.up * 0.22f;
                    Vector3 fA1 = fA0 + Vector3.up * 2.10f;
                    Vector3 fB1 = fB0 + Vector3.up * 2.10f;
                    // Double-sided see-through ClearVu 358 wire weldmesh sheet (tiled 12m x 2.1m crisp fine grid!)
                    clearVuMesh.AddQuad(fA1, fB1, fA0, fB0, new Vector2(0f, 3f), new Vector2(18f, 3f), new Vector2(0f, 0f), new Vector2(18f, 0f));
                    clearVuMesh.AddQuad(fB1, fA1, fB0, fA0, new Vector2(0f, 3f), new Vector2(18f, 3f), new Vector2(0f, 0f), new Vector2(18f, 0f));

                    // Heavy-gauge powder-coated steel top & mid frame rails + 3 rigid vertical steel fence posts per 12 m bay!
                    AddRailBar(arch.darkMetal, pA, pB, rightNE, rightNE, fOff, 2.32f, 0.045f);
                    AddRailBar(arch.darkMetal, pA, pB, rightNE, rightNE, fOff, 0.28f, 0.045f);
                    for (int k = 0; k < 3; k++)
                    {
                        float t = k / 3f;
                        Vector3 postP = Vector3.Lerp(pA, pB, t) + rightNE * fOff;
                        KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, postP, yawNW, new Vector3(0f, 1.26f, 0f), new Vector3(0.09f, 2.18f, 0.09f));
                    }
                }
            }
        }

        // =====================================================================
        // 3B. PAINTED WHITE THERMOPLASTIC ROAD DIRECTION ARROWS (EXITS, LANES & CLIMBING LANES!)
        // =====================================================================
        private static void BuildRoadDirectionalArrows(NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder.Bucket whiteLines)
        {
            for (int r = 0; r < layout.roads.Count; r++)
            {
                var sp = layout.roads[r];
                if (sp.kind == NairobiRoadKind.OffRoadTrack || sp.samples.Count < 8) continue;

                // Paint crisp thermoplastic lane arrows every ~115 m along arterials, Expressway, climbing lanes & before exits!
                float step = sp.kind == NairobiRoadKind.ExpresswayViaduct ? 95f
                           : (sp.hasClimbingLane ? 85f : 135f);
                float nextS = 42f;
                for (int s = 2; s < sp.samples.Count - 2; s++)
                {
                    var smp = sp.samples[s];
                    if (smp.sDist < nextS) continue;
                    nextS = smp.sDist + step;

                    Vector2 xz = new Vector2(smp.position.x, smp.position.z);
                    if (!smp.isElevated && layout.IsNearAnyRoundaboutOrCrossroad(xz, 18f)) continue;

                    Vector3 fwd = smp.tangent;
                    Vector3 right = new Vector3(smp.rightXZ.x, 0f, smp.rightXZ.y);
                    float yUp = 0.032f;

                    if (sp.kind == NairobiRoadKind.ExpresswayViaduct)
                    {
                        Vector2 uv = NairobiHubLayoutData.ToBackboneUV(xz);
                        // Paint exit branch arrows ahead of off-ramp gores, straight arrows on mainline lanes!
                        bool nearRightExit = layout.IsInExpresswayGore(uv.x + 45f, +1) || layout.IsInExpresswayGore(uv.x, +1);
                        bool nearLeftExit = layout.IsInExpresswayGore(uv.x - 45f, -1) || layout.IsInExpresswayGore(uv.x, -1);

                        // Forward (+NW) lanes on left half (-right in LHD!), Reverse (-SE) lanes on right half (+right!)
                        PaintTarmacArrow(whiteLines, smp.position + Vector3.up * yUp - right * (sp.halfWidth * 0.28f), fwd, right, turnDir: 0);
                        PaintTarmacArrow(whiteLines, smp.position + Vector3.up * yUp - right * (sp.halfWidth * 0.72f), fwd, right, turnDir: nearLeftExit ? -1 : 0);
                        PaintTarmacArrow(whiteLines, smp.position + Vector3.up * yUp + right * (sp.halfWidth * 0.28f), -fwd, -right, turnDir: 0);
                        PaintTarmacArrow(whiteLines, smp.position + Vector3.up * yUp + right * (sp.halfWidth * 0.72f), -fwd, -right, turnDir: nearRightExit ? -1 : 0);
                    }
                    else if (sp.hasCenterMedian)
                    {
                        // Dual carriageway: straight arrows on both halves + climbing/left-lane arrows!
                        PaintTarmacArrow(whiteLines, smp.position + Vector3.up * yUp - right * (sp.halfWidth * 0.50f), fwd, right, turnDir: 0);
                        PaintTarmacArrow(whiteLines, smp.position + Vector3.up * yUp + right * (sp.halfWidth * 0.50f), -fwd, -right, turnDir: 0);
                        if (sp.hasClimbingLane && sp.halfWidth >= 10.5f)
                        {
                            PaintTarmacArrow(whiteLines, smp.position + Vector3.up * yUp - right * (sp.halfWidth * 0.82f), fwd, right, turnDir: 0);
                            PaintTarmacArrow(whiteLines, smp.position + Vector3.up * yUp + right * (sp.halfWidth * 0.82f), -fwd, -right, turnDir: 0);
                        }
                    }
                    else if (sp.isDualCarriagewayHalf)
                    {
                        Vector3 laneDir = sp.carriagewaySide < 0 ? fwd : -fwd;
                        Vector3 laneRight = sp.carriagewaySide < 0 ? right : -right;
                        PaintTarmacArrow(whiteLines, smp.position + Vector3.up * yUp, laneDir, laneRight, turnDir: 0);
                        PaintTarmacArrow(whiteLines, smp.position + Vector3.up * yUp - laneRight * (sp.halfWidth * 0.56f), laneDir, laneRight, turnDir: 0);
                    }
                }
            }
        }

        /// <summary>Paints a crisp white 5.2 m Kenyan road thermoplastic arrow directly onto the tarmac (turnDir: -1=left/exit, 0=straight, +1=right).</summary>
        private static void PaintTarmacArrow(
            KenyaArchitectureMeshBuilder.Bucket bkt, Vector3 center, Vector3 fwd, Vector3 right, int turnDir)
        {
            Vector3 f = fwd.normalized;
            Vector3 r = right.normalized;
            // Shaft (0.36 m wide x 3.6 m long)
            Vector3 sBL = center - f * 2.2f - r * 0.18f;
            Vector3 sBR = center - f * 2.2f + r * 0.18f;
            Vector3 sTL = center + f * 1.3f - r * 0.18f;
            Vector3 sTR = center + f * 1.3f + r * 0.18f;
            bkt.AddQuad(sBL, sBR, sTL, sTR, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);

            // Crisp arrowhead triangle pointing along +f (+Y upward winding!)
            Vector3 tip = center + f * 3.0f;
            Vector3 hL = center + f * 1.15f - r * 0.78f;
            Vector3 hR = center + f * 1.15f + r * 0.78f;
            bkt.AddTri(hL, tip, hR, Vector2.zero, new Vector2(0.5f, 1f), Vector2.right);

            // Optional angled exit / turn branch bar!
            if (turnDir != 0)
            {
                Vector3 sideDir = (r * turnDir + f * 0.75f).normalized;
                Vector3 sidePerp = Vector3.Cross(Vector3.up, sideDir).normalized;
                Vector3 b0 = center - f * 0.4f;
                Vector3 b1 = b0 + sideDir * 2.0f;
                bkt.AddQuad(b0 - sidePerp * 0.16f, b0 + sidePerp * 0.16f, b1 - sidePerp * 0.16f, b1 + sidePerp * 0.16f,
                    Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
                Vector3 bTip = b1 + sideDir * 0.95f;
                bkt.AddTri(b1 - sidePerp * 0.58f, bTip, b1 + sidePerp * 0.58f, Vector2.zero, new Vector2(0.5f, 1f), Vector2.right);
            }
        }

        // =====================================================================
        // 4. VERIFIED +Y UPWARD MULTI-LANE 3D KENYAN ROUNDABOUTS
        //    (Wide 3-lane circulating tarmac + 2 dashed white circular lane rings +
        //     outer perimeter curbs/walkways cleanly OPEN at every entering road mouth!)
        // =====================================================================
        private static void BuildRoundabout3D(
            NairobiHubLayoutData layout,
            NairobiRoundaboutDef rb,
            KenyaArchitectureMeshBuilder.Bucket tarmac,
            KenyaArchitectureMeshBuilder.Bucket cabroWalks,
            KenyaArchitectureMeshBuilder.Bucket curbs,
            KenyaArchitectureMeshBuilder.Bucket blackKerbs,
            KenyaArchitectureMeshBuilder.Bucket whiteLines,
            KenyaArchitectureMeshBuilder.Bucket yellowLines,
            KenyaArchitectureMeshBuilder.Bucket grass,
            KenyaArchitectureMeshBuilder arch)
        {
            const int segs = 48;
            float baseY = rb.y > 0.01f ? rb.y : NairobiHubLayoutData.GroundRoadY;
            float y = baseY + 0.022f; // Proudly flush above all approaching road decks — ZERO buried tarmac or z-fighting!
            Vector3 c = new Vector3(rb.center.x, y, rb.center.y);
            float rIn = rb.innerRadius;
            float rOut = rb.outerRadius;
            float rLane1 = Mathf.Lerp(rIn, rOut, 0.34f);
            float rLane2 = Mathf.Lerp(rIn, rOut, 0.67f);

            Vector3 domeApex = c + Vector3.up * 1.18f;

            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                Vector3 d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));

                // Wide 3-lane circulating dark tarmac ring — VERIFIED +Y UPWARD WINDING: AddQuad(i0, o0, i1, o1)!
                tarmac.AddQuad(
                    c + d0 * rIn, c + d0 * (rOut + 0.6f),
                    c + d1 * rIn, c + d1 * (rOut + 0.6f),
                    new Vector2(0f, i), new Vector2(3f, i), new Vector2(0f, i + 1), new Vector2(3f, i + 1));

                // Inner yellow edge stripe around the central island
                yellowLines.AddQuad(
                    c + d0 * (rIn + 0.25f) + Vector3.up * 0.024f,
                    c + d0 * (rIn + 0.48f) + Vector3.up * 0.024f,
                    c + d1 * (rIn + 0.25f) + Vector3.up * 0.024f,
                    c + d1 * (rIn + 0.48f) + Vector3.up * 0.024f,
                    Vector2.zero, Vector2.right, Vector2.up, Vector2.one);

                // TWO concentric dashed white circulating lane dividers (clearly marking 3 full circular lanes!)
                if (i % 2 == 0)
                {
                    whiteLines.AddQuad(
                        c + d0 * (rLane1 - 0.11f) + Vector3.up * 0.025f,
                        c + d0 * (rLane1 + 0.11f) + Vector3.up * 0.025f,
                        c + d1 * (rLane1 - 0.11f) + Vector3.up * 0.025f,
                        c + d1 * (rLane1 + 0.11f) + Vector3.up * 0.025f,
                        Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
                    whiteLines.AddQuad(
                        c + d0 * (rLane2 - 0.11f) + Vector3.up * 0.025f,
                        c + d0 * (rLane2 + 0.11f) + Vector3.up * 0.025f,
                        c + d1 * (rLane2 - 0.11f) + Vector3.up * 0.025f,
                        c + d1 * (rLane2 + 0.11f) + Vector3.up * 0.025f,
                        Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
                }

                // Outer perimeter yellow shoulder stripe, raised concrete curb & cabro sidewalk —
                // automatically OPEN wherever an incoming/outgoing road connects to the roundabout!
                float aMid = (a0 + a1) * 0.5f;
                Vector2 rimMidXZ = rb.center + new Vector2(Mathf.Cos(aMid), Mathf.Sin(aMid)) * (rOut + 1.5f);
                bool roadMouthOpen = IsRoundaboutRimOpenForRoad(layout, rb, rimMidXZ);
                if (!roadMouthOpen)
                {
                    yellowLines.AddQuad(
                        c + d0 * (rOut - 0.48f) + Vector3.up * 0.024f,
                        c + d0 * (rOut - 0.24f) + Vector3.up * 0.024f,
                        c + d1 * (rOut - 0.48f) + Vector3.up * 0.024f,
                        c + d1 * (rOut - 0.24f) + Vector3.up * 0.024f,
                        Vector2.zero, Vector2.right, Vector2.up, Vector2.one);

                    // Raised outer concrete kerb + 2.8 m cabro sidewalk framing the roundabout corners!
                    Vector3 oc0 = c + d0 * rOut + Vector3.up * 0.14f;
                    Vector3 oc1 = c + d1 * rOut + Vector3.up * 0.14f;
                    Vector3 ow0 = c + d0 * (rOut + 0.35f) + Vector3.up * 0.14f;
                    Vector3 ow1 = c + d1 * (rOut + 0.35f) + Vector3.up * 0.14f;
                    Vector3 os0 = c + d0 * (rOut + 3.1f) + Vector3.up * 0.14f;
                    Vector3 os1 = c + d1 * (rOut + 3.1f) + Vector3.up * 0.14f;
                    curbs.AddQuad(oc0, ow0, oc1, ow1, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
                    curbs.AddQuad(c + d0 * rOut, c + d1 * rOut, oc0, oc1, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
                    cabroWalks.AddQuad(ow0, os0, ow1, os1, new Vector2(0f, i), new Vector2(1f, i), new Vector2(0f, i + 1), new Vector2(1f, i + 1));
                }
                else if (i % 2 == 0)
                {
                    // Subtle white give-way yield bar across road entrance mouth!
                    whiteLines.AddQuad(
                        c + d0 * (rOut - 0.35f) + Vector3.up * 0.025f,
                        c + d0 * (rOut + 0.05f) + Vector3.up * 0.025f,
                        c + d1 * (rOut - 0.35f) + Vector3.up * 0.025f,
                        c + d1 * (rOut + 0.05f) + Vector3.up * 0.025f,
                        Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
                }

                // Alternating Kenyan black & white painted raised inner island kerb
                var kerbBucket = (i % 2 == 0) ? whiteLines : blackKerbs;
                float rKerbIn = rIn - 0.55f;
                float kerbH = 0.26f;
                Vector3 ki0 = c + d0 * rKerbIn + Vector3.up * kerbH;
                Vector3 ko0 = c + d0 * rIn + Vector3.up * kerbH;
                Vector3 ki1 = c + d1 * rKerbIn + Vector3.up * kerbH;
                Vector3 ko1 = c + d1 * rIn + Vector3.up * kerbH;
                kerbBucket.AddQuad(ki0, ko0, ki1, ko1, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
                // Outer kerb vertical face (outward normal)
                kerbBucket.AddQuad(c + d0 * rIn, c + d1 * rIn, ko0, ko1, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);

                // Lush domed Kikuyu-turf central island (+Y upward normal!)
                float rDomeMid = rKerbIn * 0.55f;
                Vector3 gm0 = c + d0 * rDomeMid + Vector3.up * 0.78f;
                Vector3 gm1 = c + d1 * rDomeMid + Vector3.up * 0.78f;
                grass.AddQuad(gm0, ki0, gm1, ki1, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
                // Apex fan: AddTri(apex, gm1, gm0) -> Check Cross(gm1 - apex, gm0 - apex) => upward +Y!
                grass.AddTri(domeApex, gm1, gm0, new Vector2(0.5f, 0.5f), Vector2.right, Vector2.up);

                // Roundabout safety guardrail + chevron boards on the outer island rim
                if (i % 2 == 0)
                {
                    arch.AddRoundaboutGuardrailArc(
                        c + d0 * (rIn - 0.90f) + Vector3.up * 0.24f,
                        c + d1 * (rIn - 0.90f) + Vector3.up * 0.24f,
                        (i % 4) == 0);
                }
                if (i % 10 == 0)
                {
                    float midA = (a0 + a1) * 0.5f;
                    Vector3 chevPos = c + new Vector3(Mathf.Cos(midA), 0f, Mathf.Sin(midA)) * (rIn - 1.35f) + Vector3.up * 0.28f;
                    float chevYaw = Mathf.Atan2(Mathf.Cos(midA), Mathf.Sin(midA));
                    arch.AddRoundaboutChevronBoard(chevPos, chevYaw);
                }

                // Lush Nairobi creeping green ivy & manicured ficus foliage crown (NO bright cartoon flowers!)
                if (i % 2 == 0)
                {
                    Vector3 flPos = c + d0 * (rKerbIn * 0.68f) + Vector3.up * 0.62f;
                    var vineBkt = (i % 4 == 0) ? arch.canopyAccent : arch.hedgeGreen;
                    KenyaArchitectureMeshBuilder.AddOrganicBushDome(vineBkt, flPos, 0f, Vector3.zero, 0.72f, 0.38f);
                }
            }

            // Sculpted central Kenyan civic monument & mast on signature roundabouts
            if (rb.hasMonument)
            {
                Vector3 monBase = c + Vector3.up * 1.05f;
                KenyaArchitectureMeshBuilder.AddCylinder(arch.concrete, monBase, 0f, Vector3.zero, 2.4f, 0.75f, 12, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.concrete, monBase, 0f, new Vector3(0f, 0.75f, 0f), 1.55f, 0.65f, 12, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, monBase, 0f, new Vector3(0f, 1.40f, 0f), 0.16f, 9.5f, 8, true);
                // Kenyan national flag bands fluttering cleanly at the top
                KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, monBase, 0f, new Vector3(1.15f, 10.35f, 0f), new Vector3(2.2f, 0.42f, 0.06f));
                KenyaArchitectureMeshBuilder.AddBox(arch.sigRed, monBase, 0f, new Vector3(1.15f, 9.85f, 0f), new Vector3(2.2f, 0.46f, 0.06f));
                KenyaArchitectureMeshBuilder.AddBox(arch.sigGreen, monBase, 0f, new Vector3(1.15f, 9.35f, 0f), new Vector3(2.2f, 0.42f, 0.06f));
            }
        }

        // =====================================================================
        // 5. BLUE-CANOPY NAIROBI EXPRESSWAY MTC / M-PESA TOLL PLAZAS
        // =====================================================================
        private static void BuildTollPlaza3D(Transform parent, NairobiTollPlazaDef def, KenyaRealWorldAssetBank bank, Material fallback)
        {
            var root = new GameObject("TollPlaza_" + def.name.Replace(" ", "_"));
            root.transform.SetParent(parent, false);
            root.transform.position = def.position;
            root.transform.rotation = Quaternion.Euler(0f, def.yawDeg, 0f);

            Material matCanopy = bank?.matExpresswayCanopy ?? fallback;
            Material matSteel = bank?.matSteel ?? fallback;
            Material matConc = bank?.matViaductConcrete ?? fallback;
            Material matWhite = bank?.matWhiteLine ?? fallback;
            Material matRed = bank?.matSignalRed ?? bank?.matCraneRed ?? fallback;
            Material matYellow = bank?.matYellowLine ?? fallback;
            Material matGreen = bank?.matSignalGreen ?? bank?.matSignGreen ?? fallback;
            Material matGlass = bank?.matSkyscraperGlass ?? fallback;

            int lanes = Mathf.Clamp(def.laneCount, 2, 6);
            float laneClearW = 4.35f; // Generous 4.35 m lane width — 2.55 m Scania/Marcopolo coaches glide right through!
            float islandW = 1.35f;
            float pitch = laneClearW + islandW;
            float spanW = lanes * laneClearW + (lanes + 1) * islandW;
            float canopyH = 6.35f; // Massive 6.35 m clearance under canopy (double-decker friendly!)

            // Wide dark tarmac apron underneath toll lanes (with collider)
            var apron = GameObject.CreatePrimitive(PrimitiveType.Cube);
            apron.name = "TollApron";
            apron.transform.SetParent(root.transform, false);
            apron.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            apron.transform.localScale = new Vector3(spanW + 2.5f, 0.06f, 26f);
            apron.GetComponent<Renderer>().sharedMaterial = bank?.matTarmac ?? fallback;

            // Signature Sweeping Moja Expressway Royal Blue & White Roof Canopy (ZERO colliders overhead!)
            CreateBoxPart(root.transform, "BlueCanopyMain", new Vector3(0f, canopyH + 0.65f, 0f), new Vector3(spanW + 3.2f, 1.30f, 11.5f), matCanopy, withCollider: false);
            CreateBoxPart(root.transform, "CanopyWhiteFasciaF", new Vector3(0f, canopyH + 0.14f, -5.80f), new Vector3(spanW + 3.0f, 0.22f, 0.12f), matWhite, withCollider: false);
            CreateBoxPart(root.transform, "CanopyWhiteFasciaB", new Vector3(0f, canopyH + 0.14f, +5.80f), new Vector3(spanW + 3.0f, 0.22f, 0.12f), matWhite, withCollider: false);
            CreateBoxPart(root.transform, "CanopyGoldTrimF", new Vector3(0f, canopyH + 1.26f, -5.80f), new Vector3(spanW + 3.0f, 0.16f, 0.12f), matYellow, withCollider: false);
            CreateBoxPart(root.transform, "CanopyGoldTrimB", new Vector3(0f, canopyH + 1.26f, +5.80f), new Vector3(spanW + 3.0f, 0.16f, 0.12f), matYellow, withCollider: false);

            // Crisp 3D Expressway Fascia Signage (TMP faces -Z by default: -Z side = identity, +Z side = 180 deg!)
            CreateOverheadLabel(root.transform, "NAIROBI EXPRESSWAY • MTC / M-PESA", new Vector3(0f, canopyH + 0.86f, -5.92f), Quaternion.identity, 8.8f);
            CreateOverheadLabel(root.transform, "NAIROBI EXPRESSWAY • MTC / M-PESA", new Vector3(0f, canopyH + 0.86f, +5.92f), Quaternion.Euler(0f, 180f, 0f), 8.8f);
            CreateOverheadLabel(root.transform, def.name, new Vector3(0f, canopyH + 0.36f, -5.92f), Quaternion.identity, 5.2f);
            CreateOverheadLabel(root.transform, def.name, new Vector3(0f, canopyH + 0.36f, +5.92f), Quaternion.Euler(0f, 180f, 0f), 5.2f);

            // Concrete toll islands, glass booths, steel columns & automated barrier arms
            var pivots = new List<Transform>();
            var signals = new List<Renderer>();

            for (int i = 0; i <= lanes; i++)
            {
                float ix = -spanW * 0.5f + islandW * 0.5f + i * pitch;
                // Raised concrete crash island strictly BETWEEN driving lanes (low bevelled crash cushion)
                CreateBoxPart(root.transform, $"TollIsland_{i}", new Vector3(ix, 0.22f, 0f), new Vector3(islandW, 0.44f, 13.5f), matConc, withCollider: true);
                CreateBoxPart(root.transform, $"IslandBollardF_{i}", new Vector3(ix, 0.62f, -6.5f), new Vector3(0.42f, 0.80f, 0.42f), matYellow, withCollider: false);
                CreateBoxPart(root.transform, $"IslandBollardB_{i}", new Vector3(ix, 0.62f, +6.5f), new Vector3(0.42f, 0.80f, 0.42f), matYellow, withCollider: false);

                // Steel canopy support pillar on every island
                CreateBoxPart(root.transform, $"CanopyPillar_{i}", new Vector3(ix, canopyH * 0.5f + 0.20f, 0f), new Vector3(0.42f, canopyH, 0.56f), matSteel, withCollider: false);

                // Air-conditioned glass & white toll collector booth
                if (i > 0 && i < lanes)
                {
                    CreateBoxPart(root.transform, $"TollBoothBase_{i}", new Vector3(ix, 1.05f, 0f), new Vector3(1.12f, 1.35f, 3.10f), matWhite, withCollider: false);
                    CreateBoxPart(root.transform, $"TollBoothGlass_{i}", new Vector3(ix, 2.20f, 0f), new Vector3(1.06f, 1.05f, 2.90f), matGlass, withCollider: false);
                    CreateBoxPart(root.transform, $"TollBoothRoof_{i}", new Vector3(ix, 2.80f, 0f), new Vector3(1.22f, 0.18f, 3.25f), matCanopy, withCollider: false);
                }

                // Animated MTC Barrier Boom spanning lane i -> i+1 (ZERO colliders so coaches glide through cleanly!)
                if (i < lanes)
                {
                    float laneCenterX = ix + islandW * 0.5f + laneClearW * 0.5f;
                    var pivot = new GameObject($"BarrierPivot_{i}").transform;
                    pivot.SetParent(root.transform, false);
                    pivot.localPosition = new Vector3(ix + islandW * 0.45f, 1.05f, 2.6f);
                    // Boom arm extending across lane (+X direction)
                    CreateBoxPart(pivot, "BoomArmWhite", new Vector3(laneClearW * 0.46f, 0f, 0f), new Vector3(laneClearW * 0.88f, 0.10f, 0.08f), matWhite, withCollider: false);
                    CreateBoxPart(pivot, "BoomStripe1", new Vector3(laneClearW * 0.24f, 0f, 0f), new Vector3(0.65f, 0.11f, 0.09f), matRed, withCollider: false);
                    CreateBoxPart(pivot, "BoomStripe2", new Vector3(laneClearW * 0.62f, 0f, 0f), new Vector3(0.65f, 0.11f, 0.09f), matRed, withCollider: false);
                    pivots.Add(pivot);

                    // Overhead lane status lamp (amber -> bright green when coach approaches!)
                    var sigGo = CreateBoxPart(root.transform, $"LaneSignal_{i}", new Vector3(laneCenterX, canopyH - 0.18f, -5.65f), new Vector3(0.75f, 0.55f, 0.24f), matGreen, withCollider: false);
                    signals.Add(sigGo.GetComponent<Renderer>());
                }
            }

            var gate = root.AddComponent<NairobiTollGate>();
            gate.plazaName = def.name;
            gate.tollKsh = def.tollKsh;
            gate.barrierPivots = pivots.ToArray();
            gate.signalLightRenderers = signals.ToArray();
        }

        // =====================================================================
        // 6. AUTHENTIC KeNHA GREEN OVERHEAD HIGHWAY GANTRIES (ELEVATION-AWARE, ZERO COLLIDERS!)
        // =====================================================================
        private static void BuildKeyNairobiGantries(Transform parent, NairobiHubLayoutData layout, KenyaRealWorldAssetBank bank, Material fallback)
        {
            void AddExpGantry(float u, float yawDeg, string txt)
            {
                Vector2 xz = NairobiHubLayoutData.FromBackboneUV(u, 0f);
                float y = NairobiHubLayoutData.SampleNairobiBaseElevation(xz.x, xz.y) + NairobiHubLayoutData.ExpresswayDeckY;
                AddGantry(parent, xz, y, yawDeg, 22.8f, txt, bank, fallback);
            }
            void AddGndGantry(Vector2 xz, float yawDeg, float spanW, string txt)
            {
                float y = layout.SampleRoadElevationAt(xz.x, xz.y);
                AddGantry(parent, xz, y, yawDeg, spanW, txt, bank, fallback);
            }

            // Expressway Upper Tier Direction & Exit Gantries
            AddExpGantry(-1400f, 315f, "NAIROBI EXPRESSWAY  ▲  CBD • HAILE SELASSIE • WESTLANDS");
            AddExpGantry(-520f,  315f, "EXIT RIGHT >> HAILE SELASSIE CBD  |  STRAIGHT ^ MUSEUM HILL • WESTLANDS");
            AddExpGantry(+320f,  315f, "MUSEUM HILL • THIKA RD >>  |  STRAIGHT ^ WESTLANDS • JAMES GICHURU");
            AddExpGantry(+1320f, 135f, "NAIROBI EXPRESSWAY  ▲  CBD • NYAYO • JKIA AIRPORT");
            AddExpGantry(-820f,  135f, "EXIT LEFT << SOUTHERN BYPASS • CAPITAL CENTRE  |  STRAIGHT ^ JKIA");

            // Major Ground Arterial & Climbing Lane Overhead Direction Gantries
            AddGndGantry(new Vector2(560f, 720f),   48f,  26.5f, "THIKA SUPERHIGHWAY (A2)  ▲  CLIMBING LANE LEFT • MUTHAIGA • KASARANI");
            AddGndGantry(new Vector2(1180f, 1265f), 48f,  26.5f, "KASARANI • ROASTERS • THIKA ^  |  KIAMBU / RUNDA <<");
            AddGndGantry(new Vector2(-680f, -675f), 228f, 25.5f, "NGONG ROAD CLIMBING LANE  ▲  2026 NAIVASHA FLYOVER • KAREN • BOMAS");
            AddGndGantry(new Vector2(-340f, -1560f),270f, 22.5f, "SOUTHERN BYPASS  •  NAIROBI NATIONAL PARK  •  WILSON AIRPORT / KAREN");
            AddGndGantry(NairobiHubLayoutData.FromBackboneUV(+780f, +14f), 315f, 15.5f, "WAIYAKI WAY CLIMB  ▲  WESTLANDS • SARIT • GTC • KANGEMI");
            AddGndGantry(new Vector2(1660f, 480f),  0f,   22.5f, "OUTERING ROAD  ▲  DONHOLM • JOGOO RD • JKIA  |  EASTLEIGH <<");
        }

        private static void AddGantry(
            Transform parent, Vector2 xz, float deckY, float yawDeg, float spanW,
            string signText, KenyaRealWorldAssetBank bank, Material fallback)
        {
            var g = new GameObject("KeNhaGantry_" + Mathf.RoundToInt(xz.x));
            g.transform.SetParent(parent, false);
            g.transform.position = new Vector3(xz.x, deckY, xz.y);
            g.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            Material matSteel = bank?.matSteel ?? fallback;
            Material matGreen = bank?.matSignGreen ?? fallback;
            Material matWhite = bank?.matWhiteLine ?? fallback;

            float halfS = spanW * 0.5f;
            float beamY = 6.95f; // Generous 6.95 m clearance overhead — ZERO colliders on beam or board!

            CreateBoxPart(g.transform, "LegL", new Vector3(-halfS, beamY * 0.5f, 0f), new Vector3(0.45f, beamY + 0.5f, 0.45f), matSteel, withCollider: false);
            CreateBoxPart(g.transform, "LegR", new Vector3(+halfS, beamY * 0.5f, 0f), new Vector3(0.45f, beamY + 0.5f, 0.45f), matSteel, withCollider: false);
            CreateBoxPart(g.transform, "CrossBeam", new Vector3(0f, beamY, 0f), new Vector3(spanW + 0.6f, 0.48f, 0.42f), matSteel, withCollider: false);

            // Classic Kenyan KeNHA emerald green overhead sign board with crisp white border
            float boardW = Mathf.Min(spanW - 2.4f, 16.5f);
            CreateBoxPart(g.transform, "SignBorder", new Vector3(0f, beamY + 0.2f, 0f), new Vector3(boardW + 0.24f, 2.35f, 0.14f), matWhite, withCollider: false);
            CreateBoxPart(g.transform, "SignBoard", new Vector3(0f, beamY + 0.2f, 0f), new Vector3(boardW, 2.12f, 0.20f), matGreen, withCollider: false);

            CreateOverheadLabel(g.transform, signText, new Vector3(0f, beamY + 0.2f, -0.14f), Quaternion.identity, 5.2f);
            CreateOverheadLabel(g.transform, signText, new Vector3(0f, beamY + 0.2f, +0.14f), Quaternion.Euler(0f, 180f, 0f), 5.2f);
        }

        private static void BuildUhuruParkLake(Transform worldRoot, KenyaRealWorldAssetBank bank, Material fallback)
        {
            Vector2 lakeCenter = NairobiHubLayoutData.FromBackboneUV(+78f, -125f);
            float waterY = NairobiHubLayoutData.SampleNairobiBaseElevation(lakeCenter.x, lakeCenter.y) - 1.25f;
            var lake = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lake.name = "UhuruPark_BoatingLake";
            lake.transform.SetParent(worldRoot, false);
            lake.transform.position = new Vector3(lakeCenter.x, waterY, lakeCenter.y);
            lake.transform.rotation = Quaternion.Euler(0f, 315f, 0f);
            lake.transform.localScale = new Vector3(102f, 0.14f, 68f);
            Object.DestroyImmediate(lake.GetComponent<Collider>());
            lake.GetComponent<Renderer>().sharedMaterial = bank?.matWater ?? fallback;
        }

        // =====================================================================
        // PRIMITIVE RIBBON & EXTRUSION HELPERS (100% VERIFIED +Y WINDING!)
        // =====================================================================
        private static void AddRoadRibbon(
            KenyaArchitectureMeshBuilder.Bucket bkt,
            Vector3 pA, Vector3 pB, Vector3 rA, Vector3 rB,
            float leftOff, float rightOff, float yOff, float sA, float sB)
        {
            Vector3 aL = pA + rA * leftOff + Vector3.up * yOff;
            Vector3 aR = pA + rA * rightOff + Vector3.up * yOff;
            Vector3 bL = pB + rB * leftOff + Vector3.up * yOff;
            Vector3 bR = pB + rB * rightOff + Vector3.up * yOff;
            bkt.AddQuad(aL, aR, bL, bR, new Vector2(0f, sA * 0.1f), new Vector2(1f, sA * 0.1f), new Vector2(0f, sB * 0.1f), new Vector2(1f, sB * 0.1f));
        }

        private static void AddExtrudedCurb(
            KenyaArchitectureMeshBuilder.Bucket bkt,
            Vector3 pA, Vector3 pB, Vector3 rA, Vector3 rB,
            float leftOff, float rightOff, float h)
        {
            Vector3 aL0 = pA + rA * leftOff;
            Vector3 aR0 = pA + rA * rightOff;
            Vector3 bL0 = pB + rB * leftOff;
            Vector3 bR0 = pB + rB * rightOff;

            Vector3 aL1 = aL0 + Vector3.up * h;
            Vector3 aR1 = aR0 + Vector3.up * h;
            Vector3 bL1 = bL0 + Vector3.up * h;
            Vector3 bR1 = bR0 + Vector3.up * h;

            // Top (+Y)
            bkt.AddQuad(aL1, aR1, bL1, bR1, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
            // Left face (-right) & Right face (+right)
            bkt.AddQuad(aL1, bL1, aL0, bL0, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
            bkt.AddQuad(aR0, bR0, aR1, bR1, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
        }

        private static void AddExtrudedConcreteBarrier(
            KenyaArchitectureMeshBuilder.Bucket bkt,
            Vector3 pA, Vector3 pB, Vector3 rA, Vector3 rB,
            float centerOff, float halfW, float height)
        {
            float baseHW = halfW;
            float topHW = halfW * 0.56f;
            Vector3 aL0 = pA + rA * (centerOff - baseHW);
            Vector3 aR0 = pA + rA * (centerOff + baseHW);
            Vector3 bL0 = pB + rB * (centerOff - baseHW);
            Vector3 bR0 = pB + rB * (centerOff + baseHW);

            Vector3 aL1 = pA + rA * (centerOff - topHW) + Vector3.up * height;
            Vector3 aR1 = pA + rA * (centerOff + topHW) + Vector3.up * height;
            Vector3 bL1 = pB + rB * (centerOff - topHW) + Vector3.up * height;
            Vector3 bR1 = pB + rB * (centerOff + topHW) + Vector3.up * height;

            // Top cap (+Y), Left sloped face (-right), Right sloped face (+right)
            bkt.AddQuad(aL1, aR1, bL1, bR1, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
            bkt.AddQuad(aL1, bL1, aL0, bL0, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
            bkt.AddQuad(aR0, bR0, aR1, bR1, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
        }

        private static void AddTrapezoidalBoxGirderSegment(
            KenyaArchitectureMeshBuilder.Bucket bkt,
            Vector3 pA, Vector3 pB, Vector3 rA, Vector3 rB,
            float topHalfW, float depth)
        {
            // Authentic Nairobi Expressway precast segmental trapezoidal box-girder cross-section:
            // Top wing edge -> subtle overhang fascia -> sloped cantilever soffit -> deep spine web -> flat bottom soffit!
            float fasciaH = Mathf.Min(0.32f, depth * 0.25f);
            float webTopW = topHalfW * 0.62f;
            float webBotW = topHalfW * 0.44f;

            Vector3 aLT = pA - rA * topHalfW;
            Vector3 aRT = pA + rA * topHalfW;
            Vector3 bLT = pB - rB * topHalfW;
            Vector3 bRT = pB + rB * topHalfW;

            Vector3 aLF = aLT - Vector3.up * fasciaH;
            Vector3 aRF = aRT - Vector3.up * fasciaH;
            Vector3 bLF = bLT - Vector3.up * fasciaH;
            Vector3 bRF = bRT - Vector3.up * fasciaH;

            Vector3 aLW = pA - rA * webTopW - Vector3.up * (fasciaH + 0.16f);
            Vector3 aRW = pA + rA * webTopW - Vector3.up * (fasciaH + 0.16f);
            Vector3 bLW = pB - rB * webTopW - Vector3.up * (fasciaH + 0.16f);
            Vector3 bRW = pB + rB * webTopW - Vector3.up * (fasciaH + 0.16f);

            Vector3 aLB = pA - rA * webBotW - Vector3.up * depth;
            Vector3 aRB = pA + rA * webBotW - Vector3.up * depth;
            Vector3 bLB = pB - rB * webBotW - Vector3.up * depth;
            Vector3 bRB = pB + rB * webBotW - Vector3.up * depth;

            // Left outer fascia (-right), Right outer fascia (+right)
            bkt.AddQuad(aLT, bLT, aLF, bLF, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
            bkt.AddQuad(aRF, bRF, aRT, bRT, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);

            // Cantilevered undersides (facing downward -Y)
            bkt.AddQuad(aLF, bLF, aLW, bLW, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
            bkt.AddQuad(aRW, bRW, aRF, bRF, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);

            // Sloped structural spine webs
            bkt.AddQuad(aLW, bLW, aLB, bLB, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
            bkt.AddQuad(aRB, bRB, aRW, bRW, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);

            // Bottom soffit (facing downward -Y -> right0, left0, right1, left1)
            bkt.AddQuad(aRB, aLB, bRB, bLB, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
        }

        private static void AddAbutmentRetainingSkirt(
            KenyaArchitectureMeshBuilder.Bucket bkt,
            Vector3 pA, Vector3 pB, Vector3 rA, Vector3 rB,
            float halfW, float groundY)
        {
            Vector3 aLT = pA - rA * halfW;
            Vector3 aRT = pA + rA * halfW;
            Vector3 bLT = pB - rB * halfW;
            Vector3 bRT = pB + rB * halfW;

            Vector3 aLB = new Vector3(aLT.x, groundY, aLT.z);
            Vector3 aRB = new Vector3(aRT.x, groundY, aRT.z);
            Vector3 bLB = new Vector3(bLT.x, groundY, bLT.z);
            Vector3 bRB = new Vector3(bRT.x, groundY, bRT.z);

            bkt.AddQuad(aLT, bLT, aLB, bLB, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
            bkt.AddQuad(aRB, bRB, aRT, bRT, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
        }

        private static void AddAbutmentHeadwallCap(
            KenyaArchitectureMeshBuilder.Bucket bkt,
            Vector3 pEnd, Vector3 rEnd, float halfW, float groundY)
        {
            // Double-sided solid concrete bridge abutment end-wall so looking under any flyover NEVER shows a hollow shell!
            Vector3 lt = pEnd - rEnd * halfW;
            Vector3 rt = pEnd + rEnd * halfW;
            Vector3 lb = new Vector3(lt.x, groundY, lt.z);
            Vector3 rb = new Vector3(rt.x, groundY, rt.z);
            bkt.AddQuad(lt, rt, lb, rb, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
            bkt.AddQuad(rt, lt, rb, lb, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
        }

        private static void AddHighwayGuardrailSegment(
            KenyaArchitectureMeshBuilder arch,
            Vector3 pA, Vector3 pB, Vector3 rA, Vector3 rB,
            float sideOff, bool withPost)
        {
            // Authentic Kenyan galvanized W-beam highway crash rail (double-sided ribbon at +0.62 m + steel I-post!)
            AddRailBar(arch.steelPole, pA, pB, rA, rB, sideOff, 0.62f, 0.14f);
            if (withPost)
            {
                Vector3 postP = pA + rA * sideOff;
                Vector3 fwd = pB - pA;
                float yaw = Mathf.Atan2(fwd.x, fwd.z);
                KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, postP, yaw, new Vector3(0f, 0.42f, 0f), new Vector3(0.11f, 0.84f, 0.11f));
                KenyaArchitectureMeshBuilder.AddBox(arch.accentYellow, postP, yaw, new Vector3(0f, 0.72f, 0f), new Vector3(0.13f, 0.12f, 0.13f));
            }
        }

        private static void AddRailBar(
            KenyaArchitectureMeshBuilder.Bucket bkt,
            Vector3 pA, Vector3 pB, Vector3 rA, Vector3 rB,
            float sideOff, float yOff, float rad)
        {
            Vector3 a0 = pA + rA * sideOff + Vector3.up * (yOff - rad);
            Vector3 b0 = pB + rB * sideOff + Vector3.up * (yOff - rad);
            Vector3 a1 = a0 + Vector3.up * (rad * 2f);
            Vector3 b1 = b0 + Vector3.up * (rad * 2f);
            bkt.AddQuad(a1, b1, a0, b0, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
            bkt.AddQuad(a0, b0, a1, b1, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
        }

        private static void AddElevatedParapetLamp(KenyaArchitectureMeshBuilder arch, Vector3 pos, float yawRad)
        {
            // Sleek galvanized LED mast mounted strictly outside viaduct parapet; arm tilts inward only at +7.2 m height!
            KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, pos, yawRad, Vector3.zero, 0.085f, 7.2f, 6, true);
            KenyaArchitectureMeshBuilder.AddBox(arch.steelPole, pos, yawRad, new Vector3(0f, 7.12f, 0.85f), new Vector3(0.11f, 0.11f, 1.85f));
            KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, pos, yawRad, new Vector3(0f, 7.15f, 1.75f), new Vector3(0.32f, 0.14f, 0.68f));
            KenyaArchitectureMeshBuilder.AddBox(arch.lampGlow, pos, yawRad, new Vector3(0f, 7.06f, 1.75f), new Vector3(0.24f, 0.06f, 0.56f));
        }

        private static void AddGroundBoulevardLamp(KenyaArchitectureMeshBuilder arch, Vector3 pos, float yawRad)
        {
            KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, pos, yawRad, Vector3.zero, 0.10f, 8.4f, 6, true);
            KenyaArchitectureMeshBuilder.AddBox(arch.steelPole, pos, yawRad, new Vector3(0f, 8.32f, 1.05f), new Vector3(0.12f, 0.12f, 2.2f));
            KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, pos, yawRad, new Vector3(0f, 8.34f, 2.15f), new Vector3(0.36f, 0.15f, 0.72f));
            KenyaArchitectureMeshBuilder.AddBox(arch.lampGlow, pos, yawRad, new Vector3(0f, 8.24f, 2.15f), new Vector3(0.26f, 0.06f, 0.58f));
        }

        private static GameObject CreateBoxPart(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat, bool withCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (!withCollider)
            {
                var c = go.GetComponent<Collider>();
                if (c != null) Object.DestroyImmediate(c);
            }
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void CreateOverheadLabel(Transform parent, string text, Vector3 localPos, Quaternion localRot, float fontSize)
        {
            var go = new GameObject("SignText");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.rectTransform.sizeDelta = new Vector2(28f, 3.2f);
        }

        private static void EmitMesh(
            Transform parent, string name, KenyaArchitectureMeshBuilder.Bucket bucket,
            Material mat, List<Mesh> owned, bool withCollider)
        {
            Mesh mesh = bucket.ToMesh(name);
            if (mesh == null) return;
            owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (withCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }
}

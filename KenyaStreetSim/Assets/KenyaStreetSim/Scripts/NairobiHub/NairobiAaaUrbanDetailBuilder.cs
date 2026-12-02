using System.Collections.Generic;
using KenyaStreetSim.RealWorld;
using UnityEngine;

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Pillar 1 (ETS2 x GTA VI Nairobi AAA Urban Fabric & Street Detail Builder):
    /// Eliminates empty bare grass between urban city blocks and brings Nairobi to life with:
    /// - Batched urban cabro/concrete plaza blocks & parking lots across CBD, Westlands, Industrial Area & Pangani
    /// - Stone compound perimeter walls, Kenyan estate gates, parked vehicles & roadside dukas/bus stages
    /// - Painted white CBD zebra crossings & yellow/black Kenyan speed bumps (MATUTA)
    /// - ~220 batched warm-white Nairobi Expressway, CBD & Superhighway curved LED streetlights (glowing at night!)
    /// - Purple-blooming Jacaranda avenues along Kenyatta Ave, Haile Selassie, Upper Hill & Westlands
    /// - 4 authentic Boda-Boda / Matatu roadside stage clusters + 2 animated JKIA overhead commercial aircraft!
    /// All static geometry is batched cleanly into owned meshes so GPU draw calls stay lean.
    /// </summary>
    public static class NairobiAaaUrbanDetailBuilder
    {
        public static string BuildAaaUrbanFabric(
            Transform parent,
            NairobiHubLayoutData layout,
            KenyaRealWorldAssetBank bank,
            NairobiLivingPropsController liveCtrl,
            NairobiAaaAtmosphereController atmoCtrl,
            List<Mesh> outOwnedMeshes)
        {
            var fallback = bank?.matStationConcrete ?? new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            var root = new GameObject("NairobiAaaUrbanFabric").transform;
            root.SetParent(parent, false);

            var rng = new System.Random(25406);
            var arch = new KenyaArchitectureMeshBuilder();
            var whiteMark = new KenyaArchitectureMeshBuilder.Bucket();
            var yellowMark = new KenyaArchitectureMeshBuilder.Bucket();
            var darkKerb = new KenyaArchitectureMeshBuilder.Bucket();
            var cabroPad = new KenyaArchitectureMeshBuilder.Bucket();
            var tarmacLot = new KenyaArchitectureMeshBuilder.Bucket();
            var lampHead = new KenyaArchitectureMeshBuilder.Bucket();

            // 1. PAVED URBAN PLAZA BLOCKS, ESTATE PERIMETER WALLS & PARKING LOTS (Kills bare grass in downtown!)
            int urbanPads = BuildUrbanBlockPadsAndWalls(layout, cabroPad, tarmacLot, arch, bank, liveCtrl, root, rng);

            // 2. PAINTED CBD ZEBRA CROSSINGS & KENYAN SPEED BUMPS (MATUTA)
            int crossings = BuildZebraCrossingsAndSpeedBumps(layout, whiteMark, yellowMark, darkKerb);

            // 3. ~220 BATCHED NAIROBI EXPRESSWAY, CBD & ARTERIAL LED STREETLIGHTS (+ runtime light-pool anchor positions!)
            int lamps = BuildHighwayAndCbdStreetlights(layout, arch, lampHead, atmoCtrl);

            // 4. PURPLE JACARANDA BOULEVARD TREES & ROADSIDE BUS STAGES / DUKAS / BODA STAGES
            int streetProps = BuildJacarandasStagesAndDukas(root, layout, bank, liveCtrl, rng);

            // 5. TWO ANIMATED JKIA OVERHEAD COMMERCIAL JETLINERS (Climbing & Descending over Sector 2!)
            int planes = BuildJkiaOverheadAircraft(root, bank, liveCtrl, fallback);

            // Emit all batched static AAA meshes cleanly (persisted into NairobiHub_AaaMeshes.asset!)
            EmitMesh(root, "AAA_UrbanCabroPlazas",     cabroPad,   bank?.matCabroSidewalk ?? fallback, outOwnedMeshes, withCollider: false);
            EmitMesh(root, "AAA_UrbanParkingLots",     tarmacLot,  bank?.matTarmac ?? fallback,        outOwnedMeshes, withCollider: false);
            EmitMesh(root, "AAA_ZebraCrossingsWhite",  whiteMark,  bank?.matWhiteLine ?? fallback,     outOwnedMeshes, withCollider: false);
            EmitMesh(root, "AAA_MatutaYellowStripes",  yellowMark, bank?.matYellowLine ?? fallback,    outOwnedMeshes, withCollider: false);
            EmitMesh(root, "AAA_MatutaBlackStripes",   darkKerb,   bank?.matBlackKerb ?? fallback,     outOwnedMeshes, withCollider: false);
            var lampRenderer = EmitMesh(root, "AAA_StreetlightLampHeads", lampHead, bank?.matLampGlowWarm ?? fallback, outOwnedMeshes, withCollider: false);
            if (atmoCtrl != null && lampRenderer != null)
            {
                atmoCtrl.lampGlowRenderers.Add(lampRenderer);
            }

            arch.EmitAllMeshes(root, "AaaStreetFurniture", bank, outOwnedMeshes, fallback);

            return $"UrbanPads={urbanPads} | CrossingsBumps={crossings} | Streetlights={lamps} | StagesJacarandas={streetProps} | JkiaPlanes={planes}";
        }

        private static int BuildUrbanBlockPadsAndWalls(
            NairobiHubLayoutData layout,
            KenyaArchitectureMeshBuilder.Bucket cabroPad,
            KenyaArchitectureMeshBuilder.Bucket tarmacLot,
            KenyaArchitectureMeshBuilder arch,
            KenyaRealWorldAssetBank bank,
            NairobiLivingPropsController liveCtrl,
            Transform root,
            System.Random rng)
        {
            int count = 0;
            float cbdYaw = Mathf.Atan2(NairobiHubLayoutData.DirNW.x, NairobiHubLayoutData.DirNW.y);

            // 1A) Dense CBD & Upper Hill Paved Cabro City Block Courtyards (NE of Uhuru Hwy & Upper Hill!)
            //     Placed strictly between street avenues with CanPlaceStructure clearance >= 9.5 m so zero road overlap!
            for (float u = -340f; u <= 360f; u += 68f)
            {
                for (float v = 42f; v <= 390f; v += 68f)
                {
                    Vector2 c = NairobiHubLayoutData.FromBackboneUV(u, v);
                    if (!layout.CanPlaceStructure(c, 22f, 22f, cbdYaw, 8.5f, avoidParks: true)) continue;
                    float y = layout.SampleTerrainHeight(c.x, c.y);
                    if (y > 0.35f) continue;

                    bool isParking = ((Mathf.RoundToInt(u + v) & 1) == 0);
                    AddRotatedGroundQuad(isParking ? tarmacLot : cabroPad, c, y + 0.035f, 21f, 21f, cbdYaw, 4f);

                    // Low stone compound curb + estate entrance pillars around commercial blocks
                    Vector3 o = new Vector3(c.x, y, c.y);
                    KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, cbdYaw, new Vector3(0f, 0.55f, +20.6f), new Vector3(41f, 1.1f, 0.45f));
                    KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, cbdYaw, new Vector3(-20.6f, 0.55f, 0f), new Vector3(0.45f, 1.1f, 41f));
                    KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(-4.5f, 1.15f, -20.6f), new Vector3(0.95f, 2.3f, 0.95f));
                    KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(+4.5f, 1.15f, -20.6f), new Vector3(0.95f, 2.3f, 0.95f));

                    // Place 2 parked Kenyan saloon/SUV cars neatly inside paved downtown parking lots!
                    if (isParking && bank?.highwayTrafficPrefabs != null && bank.highwayTrafficPrefabs.Length > 0 && count < 44)
                    {
                        for (int p = 0; p < 2; p++)
                        {
                            var carPf = PickCompactCarPrefab(bank.highwayTrafficPrefabs, rng);
                            if (carPf == null) continue;
                            float lx = p == 0 ? -7.5f : +7.5f;
                            float lz = -6.5f;
                            float cos = Mathf.Cos(cbdYaw), sin = Mathf.Sin(cbdYaw);
                            Vector3 wp = new Vector3(c.x + lx * cos + lz * sin, y + 0.06f, c.y - lx * sin + lz * cos);
                            var car = Object.Instantiate(carPf, wp, Quaternion.Euler(0f, cbdYaw * Mathf.Rad2Deg, 0f), root);
                            car.name = $"CBD_ParkedCar_{count}_{p}";
                            StripAndShadowCull(car);
                            liveCtrl?.cullableProps.Add(car);
                        }
                    }
                    count++;
                }
            }

            // 1B) Westlands Corporate Hub (Sector 3) & Industrial Area (Sector 2) Paved Compound Yards!
            (Vector2 center, float halfW, float halfD, float yawDeg)[] hubs =
            {
                (NairobiHubLayoutData.FromBackboneUV(+1140f, +125f), 26f, 22f, 315f), // Westlands Sarit Plaza Courtyard
                (NairobiHubLayoutData.FromBackboneUV(+1230f, -115f), 26f, 22f, 315f), // Westlands GTC Paved Yard
                (NairobiHubLayoutData.FromBackboneUV(+1020f, +135f), 22f, 20f, 315f), // Westlands Commercial Park
                (NairobiHubLayoutData.FromBackboneUV(-980f,  +110f), 28f, 22f, 315f), // Industrial Area Go-Down Yard 1
                (NairobiHubLayoutData.FromBackboneUV(-1180f, +115f), 28f, 22f, 315f), // Industrial Area Go-Down Yard 2
                (new Vector2(560f, 760f),   24f, 20f, 45f),                           // Pangani / Muthaiga Plaza Pad
                (new Vector2(1290f, 1340f), 26f, 22f, 45f),                           // Garden City / Roysambu Mall Lot
                (new Vector2(-840f, -780f), 24f, 20f, 225f)                           // Kilimani / Junction Mall Lot
            };

            for (int i = 0; i < hubs.Length; i++)
            {
                var h = hubs[i];
                float rad = h.yawDeg * Mathf.Deg2Rad;
                if (!layout.CanPlaceStructure(h.center, h.halfW, h.halfD, rad, 8.0f, avoidParks: true)) continue;
                float y = layout.SampleTerrainHeight(h.center.x, h.center.y);
                if (y > 0.45f) continue;

                AddRotatedGroundQuad(i % 2 == 0 ? cabroPad : tarmacLot, h.center, y + 0.035f, h.halfW, h.halfD, rad, 5f);
                Vector3 o = new Vector3(h.center.x, y, h.center.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, o, rad, new Vector3(0f, 0.75f, +h.halfD - 0.3f), new Vector3(h.halfW * 2f, 1.5f, 0.45f));
                count++;
            }

            return count;
        }

        private static int BuildZebraCrossingsAndSpeedBumps(
            NairobiHubLayoutData layout,
            KenyaArchitectureMeshBuilder.Bucket whiteMark,
            KenyaArchitectureMeshBuilder.Bucket yellowMark,
            KenyaArchitectureMeshBuilder.Bucket darkKerb)
        {
            int count = 0;

            // 1) Crisp White Kenyan CBD & Sector Zebra Crossings snapped straight onto road centerlines!
            Vector2[] zebraSpots =
            {
                NairobiHubLayoutData.FromBackboneUV(+15f,  +210f), // Moi Ave approaching Kenyatta Roundabout
                NairobiHubLayoutData.FromBackboneUV(+105f, +210f), // Moi Ave North of Kenyatta
                NairobiHubLayoutData.FromBackboneUV(-115f, +210f), // Moi Ave near Haile Selassie
                NairobiHubLayoutData.FromBackboneUV(+60f,  +155f), // Kenyatta Ave near Kencom
                NairobiHubLayoutData.FromBackboneUV(+60f,  +265f), // Kenyatta Ave near Tom Mboya
                NairobiHubLayoutData.FromBackboneUV(-160f, +145f), // Haile Selassie near Greenpark/Railways
                NairobiHubLayoutData.FromBackboneUV(+280f, +145f), // University Way CBD
                NairobiHubLayoutData.FromBackboneUV(+1175f, +55f), // Westlands Ring Rd crossing
                new Vector2(-720f, -660f),                         // Ngong Rd Kilimani crossing
                new Vector2(1380f, 1420f)                          // Kasarani approach crossing
            };

            for (int i = 0; i < zebraSpots.Length; i++)
            {
                if (layout.IsNearAnyRoundaboutOrCrossroad(zebraSpots[i], 6.5f)) continue;
                if (!FindNearestGroundSample(layout, zebraSpots[i], out var smp, out var rd)) continue;
                float yaw = Mathf.Atan2(smp.tangent.x, smp.tangent.z);
                float usableHalfW = Mathf.Max(4.5f, rd.halfWidth - 1.2f);
                int stripes = Mathf.Clamp(Mathf.FloorToInt((usableHalfW * 2f) / 1.45f), 6, 14);
                for (int k = 0; k < stripes; k++)
                {
                    float lat = Mathf.Lerp(-usableHalfW + 0.7f, usableHalfW - 0.7f, k / (float)Mathf.Max(1, stripes - 1));
                    Vector3 right = new Vector3(smp.tangent.z, 0f, -smp.tangent.x).normalized;
                    Vector3 p = smp.position + right * lat;
                    AddRotatedGroundQuad(whiteMark, new Vector2(p.x, p.z), smp.position.y + 0.045f, 0.34f, 1.85f, yaw, 1f);
                }
                count++;
            }

            // 2) Authentic Kenyan Yellow-and-Black Painted Speed Bumps (MATUTA) near Schools & Markets!
            Vector2[] bumpSpots =
            {
                NairobiHubLayoutData.FromBackboneUV(-230f, +280f), // Muthurwa Market approach
                NairobiHubLayoutData.FromBackboneUV(+155f, -265f), // Upper Hill School Zone
                new Vector2(-810f, -720f),                         // Kilimani Academy Ngong Rd
                new Vector2(1420f, 1495f),                         // Githurai / Kasarani Market approach
                new Vector2(-1480f, -1370f)                        // Karen / Bomas approach
            };

            for (int i = 0; i < bumpSpots.Length; i++)
            {
                if (!FindNearestGroundSample(layout, bumpSpots[i], out var smp, out var rd)) continue;
                float yaw = Mathf.Atan2(smp.tangent.x, smp.tangent.z);
                float hw = Mathf.Max(4.0f, rd.halfWidth - 0.8f);
                int segs = Mathf.Clamp(Mathf.FloorToInt((hw * 2f) / 1.2f), 6, 14);
                Vector3 right = new Vector3(smp.tangent.z, 0f, -smp.tangent.x).normalized;
                for (int k = 0; k < segs; k++)
                {
                    float lat = Mathf.Lerp(-hw + 0.6f, hw - 0.6f, k / (float)Mathf.Max(1, segs - 1));
                    Vector3 p = smp.position + right * lat;
                    var bucket = (k % 2 == 0) ? yellowMark : darkKerb;
                    AddRotatedGroundQuad(bucket, new Vector2(p.x, p.z), smp.position.y + 0.05f, 0.56f, 0.62f, yaw, 1f);
                }
                count++;
            }

            return count;
        }

        private static int BuildHighwayAndCbdStreetlights(
            NairobiHubLayoutData layout,
            KenyaArchitectureMeshBuilder arch,
            KenyaArchitectureMeshBuilder.Bucket lampHead,
            NairobiAaaAtmosphereController atmoCtrl)
        {
            int count = 0;
            for (int r = 0; r < layout.roads.Count; r++)
            {
                var rd = layout.roads[r];
                if (rd.kind == NairobiRoadKind.OffRoadTrack || rd.kind == NairobiRoadKind.ExpresswayRamp || rd.samples.Count < 8)
                    continue;

                // Spacing: crisp rhythmic Nairobi highway & CBD lighting without excessive geometry!
                float stepDist = rd.kind == NairobiRoadKind.ExpresswayViaduct ? 75f
                               : (rd.primarySector == NairobiSectorId.CbdHub ? 62f : 105f);

                float accum = stepDist * 0.45f;
                for (int s = 1; s < rd.samples.Count - 1; s++)
                {
                    var prev = rd.samples[s - 1];
                    var cur = rd.samples[s];
                    accum += Vector3.Distance(prev.position, cur.position);
                    if (accum < stepDist) continue;
                    accum = 0f;

                    // Skip inside roundabouts & inside the 3 Nairobi highway tunnels so lamp masts never poke through roofs!
                    Vector2 curXZ = new Vector2(cur.position.x, cur.position.z);
                    if (cur.position.y < 1.5f)
                    {
                        if (layout.IsNearAnyRoundaboutOrCrossroad(curXZ, 4f)) continue;
                        if (Vector2.Distance(curXZ, new Vector2(650f, 805f)) < 64f ||
                            Vector2.Distance(curXZ, new Vector2(-120f, 445f)) < 54f ||
                            Vector2.Distance(curXZ, NairobiHubLayoutData.FromBackboneUV(+980f, +14f)) < 54f)
                            continue;
                    }

                    Vector3 fwd = cur.tangent;
                    fwd.y = 0f;
                    if (fwd.sqrMagnitude < 0.001f) continue;
                    fwd.Normalize();
                    Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                    float yaw = Mathf.Atan2(fwd.x, fwd.z);

                    bool isMedianTwin = rd.hasCenterMedian && (rd.kind == NairobiRoadKind.ExpresswayViaduct || rd.kind == NairobiRoadKind.Superhighway);
                    Vector3 poleBase;
                    float poleH = isMedianTwin ? 8.8f : 7.6f;

                    if (isMedianTwin)
                    {
                        poleBase = cur.position;
                        // Iconic Kenyan double-arm median highway lamp post!
                        KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, poleBase, yaw, new Vector3(0f, 0f, 0f), 0.14f, poleH, 6, false);
                        KenyaArchitectureMeshBuilder.AddBox(arch.steelPole, poleBase, yaw, new Vector3(0f, poleH - 0.1f, 0f), new Vector3(3.4f, 0.14f, 0.14f));
                        KenyaArchitectureMeshBuilder.AddBox(lampHead, poleBase, yaw, new Vector3(-1.55f, poleH - 0.24f, 0f), new Vector3(0.75f, 0.16f, 0.36f));
                        KenyaArchitectureMeshBuilder.AddBox(lampHead, poleBase, yaw, new Vector3(+1.55f, poleH - 0.24f, 0f), new Vector3(0.75f, 0.16f, 0.36f));
                    }
                    else
                    {
                        float side = ((count & 1) == 0) ? 1f : -1f;
                        poleBase = cur.position + right * (side * (rd.halfWidth + 1.35f));
                        // Single cantilevered urban streetlamp leaning inward over the curb!
                        KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, poleBase, yaw, Vector3.zero, 0.12f, poleH, 6, false);
                        KenyaArchitectureMeshBuilder.AddBox(arch.steelPole, poleBase, yaw, new Vector3(-side * 1.15f, poleH - 0.1f, 0f), new Vector3(2.4f, 0.13f, 0.13f));
                        KenyaArchitectureMeshBuilder.AddBox(lampHead, poleBase, yaw, new Vector3(-side * 2.1f, poleH - 0.24f, 0f), new Vector3(0.72f, 0.16f, 0.34f));
                    }

                    // Register world light-head coordinate for our 6-light dynamic night streetlight pool!
                    if (atmoCtrl != null)
                    {
                        atmoCtrl.lampLightAnchors.Add(poleBase + Vector3.up * (poleH - 0.6f));
                    }
                    count++;
                }
            }
            return count;
        }

        private static int BuildJacarandasStagesAndDukas(
            Transform parent, NairobiHubLayoutData layout, KenyaRealWorldAssetBank bank,
            NairobiLivingPropsController liveCtrl, System.Random rng)
        {
            int count = 0;

            // 1) Iconic Purple-Blooming Nairobi Jacaranda Boulevards along Kenyatta Ave, Haile Selassie, Upper Hill & Westlands!
            if (bank?.treeJacaranda != null)
            {
                var jacarandaSpots = new List<Vector2>
                {
                    NairobiHubLayoutData.FromBackboneUV(+25f,  +188f),
                    NairobiHubLayoutData.FromBackboneUV(+95f,  +188f),
                    NairobiHubLayoutData.FromBackboneUV(+165f, +188f),
                    NairobiHubLayoutData.FromBackboneUV(-45f,  +188f),
                    NairobiHubLayoutData.FromBackboneUV(-115f, +188f),
                    NairobiHubLayoutData.FromBackboneUV(+35f,  -48f),  // Uhuru Park edge
                    NairobiHubLayoutData.FromBackboneUV(+120f, -48f),
                    NairobiHubLayoutData.FromBackboneUV(+210f, -48f),
                    NairobiHubLayoutData.FromBackboneUV(-60f,  -48f),
                    NairobiHubLayoutData.FromBackboneUV(-130f, -265f), // Upper Hill Jacarandas
                    NairobiHubLayoutData.FromBackboneUV(-40f,  -265f),
                    NairobiHubLayoutData.FromBackboneUV(+60f,  -265f),
                    NairobiHubLayoutData.FromBackboneUV(+1115f, +48f), // Westlands Jacarandas
                    NairobiHubLayoutData.FromBackboneUV(+1205f, +48f),
                    NairobiHubLayoutData.FromBackboneUV(+1295f, +48f),
                    new Vector2(-460f, -440f),                         // Ngong Rd Jacarandas
                    new Vector2(-600f, -580f),
                    new Vector2(-760f, -720f)
                };

                for (int i = 0; i < jacarandaSpots.Count; i++)
                {
                    Vector2 p = jacarandaSpots[i];
                    if (layout.MinRoadClearance(p, true) < 10.5f) continue;
                    float y = layout.SampleTerrainHeight(p.x, p.y);
                    var tr = Object.Instantiate(bank.treeJacaranda, new Vector3(p.x, y, p.y), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), parent);
                    tr.name = $"Nairobi_Jacaranda_{i}";
                    float sc = 0.85f + (float)rng.NextDouble() * 0.35f;
                    tr.transform.localScale = Vector3.one * sc;
                    StripAndShadowCull(tr);
                    count++;
                }
            }

            // 2) Authentic Kenyan Roadside Matatu Bus Stages & Dukas + Boda-Boda Clusters!
            (Vector2 xz, float yaw, bool withBodaCluster)[] stageSpots =
            {
                (NairobiHubLayoutData.FromBackboneUV(+140f, +235f), 315f, true),  // Moi Ave Kencom / Odeon Stage
                (NairobiHubLayoutData.FromBackboneUV(-205f, +245f), 225f, true),  // Muthurwa / Wakulima Stage
                (NairobiHubLayoutData.FromBackboneUV(+1155f, +72f), 135f, true),  // Westlands Stage
                (new Vector2(535f, 710f),   45f, true),                           // Pangani / Muthaiga Stage
                (new Vector2(1245f, 1315f), 45f, false),                          // Garden City / Roysambu Stage
                (new Vector2(-690f, -665f), 225f, false),                         // Kilimani / Prestige Stage
                (new Vector2(1705f, -515f), 0f, false)                            // Pipeline / Outering Stage
            };

            for (int i = 0; i < stageSpots.Length; i++)
            {
                var st = stageSpots[i];
                if (layout.MinRoadClearance(st.xz, true) < 9.5f) continue;
                float y = layout.SampleTerrainHeight(st.xz.x, st.xz.y);
                Vector3 pos = new Vector3(st.xz.x, y, st.xz.y);

                if (bank?.prefabBusStage != null)
                {
                    var stage = Object.Instantiate(bank.prefabBusStage, pos, Quaternion.Euler(0f, st.yaw, 0f), parent);
                    stage.name = $"Kenya_BusStage_{i}";
                    StripAndShadowCull(stage);
                    liveCtrl?.cullableProps.Add(stage);
                    count++;
                }

                if (bank?.prefabShopDuka != null)
                {
                    Vector3 dukaOff = Quaternion.Euler(0f, st.yaw, 0f) * new Vector3(9.5f, 0f, 4.5f);
                    Vector2 dukaXZ = new Vector2(pos.x + dukaOff.x, pos.z + dukaOff.z);
                    if (layout.MinRoadClearance(dukaXZ, true) >= 11f)
                    {
                        var duka = Object.Instantiate(bank.prefabShopDuka, new Vector3(dukaXZ.x, layout.SampleTerrainHeight(dukaXZ.x, dukaXZ.y), dukaXZ.y),
                            Quaternion.Euler(0f, st.yaw, 0f), parent);
                        duka.name = $"Kenya_DukaKiosk_{i}";
                        StripAndShadowCull(duka);
                        liveCtrl?.cullableProps.Add(duka);
                        count++;
                    }
                }

                // Authentic Nairobi Boda-Boda waiting stage cluster (2 parked bikes cleanly off sidewalk!)
                if (st.withBodaCluster && bank?.prefabBodaBoda != null)
                {
                    for (int b = 0; b < 2; b++)
                    {
                        Vector3 bOff = Quaternion.Euler(0f, st.yaw, 0f) * new Vector3(-5.8f - b * 2.2f, 0.05f, 1.8f);
                        var bike = Object.Instantiate(bank.prefabBodaBoda, pos + bOff, Quaternion.Euler(0f, st.yaw + 15f + b * 18f, 0f), parent);
                        bike.name = $"Kenya_BodaStage_{i}_{b}";
                        StripAndShadowCull(bike);
                        liveCtrl?.cullableProps.Add(bike);
                    }
                }
            }

            return count;
        }

        private static int BuildJkiaOverheadAircraft(
            Transform parent, KenyaRealWorldAssetBank bank, NairobiLivingPropsController liveCtrl, Material fallback)
        {
            if (liveCtrl == null) return 0;

            Material matWhite = bank?.matWhiteLine ?? fallback;
            Material matRed = bank?.matKenyanFlagRed ?? fallback;
            Material matGreen = bank?.matKenyanFlagGreen ?? fallback;
            Material matDark = bank?.matDarkMetalTrim ?? fallback;

            // 2 Commercial Kenyan Jetliners (1 climbing out from JKIA towards CBD, 1 descending onto JKIA runway!)
            for (int p = 0; p < 2; p++)
            {
                var jet = new GameObject($"JKIA_KenyaJetliner_{p}");
                jet.transform.SetParent(parent, false);

                // Clean sleek jetliner silhouette (fuselage, swept wings, tailfin with red Kenyan stripe, twin engines!)
                MakeJetPart(jet.transform, PrimitiveType.Capsule, "Fuselage",   new Vector3(0f, 0f, 0f),     new Vector3(3.6f, 17.5f, 3.6f), Quaternion.Euler(90f, 0f, 0f), matWhite);
                MakeJetPart(jet.transform, PrimitiveType.Cube,    "Wings",      new Vector3(0f, -0.4f, 0.5f),new Vector3(34f, 0.55f, 4.8f),  Quaternion.identity, matWhite);
                MakeJetPart(jet.transform, PrimitiveType.Cube,    "TailWing",   new Vector3(0f, 0.8f, -14.5f),new Vector3(11.5f, 0.4f, 2.6f),Quaternion.identity, matWhite);
                MakeJetPart(jet.transform, PrimitiveType.Cube,    "TailFin",    new Vector3(0f, 4.2f, -14.5f),new Vector3(0.5f, 6.8f, 4.2f), Quaternion.identity, matRed);
                MakeJetPart(jet.transform, PrimitiveType.Cylinder,"EngineL",    new Vector3(-7.5f, -1.2f, 1.8f),new Vector3(1.5f, 2.4f, 1.5f),Quaternion.Euler(90f, 0f, 0f), matDark);
                MakeJetPart(jet.transform, PrimitiveType.Cylinder,"EngineR",    new Vector3(+7.5f, -1.2f, 1.8f),new Vector3(1.5f, 2.4f, 1.5f),Quaternion.Euler(90f, 0f, 0f), matDark);
                // Wingtip nav beacons (Red left, Green right, bright landing light nose!)
                MakeJetPart(jet.transform, PrimitiveType.Sphere,  "NavRed",     new Vector3(-17f, -0.3f, 0.5f),Vector3.one * 1.1f, Quaternion.identity, matRed);
                MakeJetPart(jet.transform, PrimitiveType.Sphere,  "NavGreen",   new Vector3(+17f, -0.3f, 0.5f),Vector3.one * 1.1f, Quaternion.identity, matGreen);

                liveCtrl.jkiaAircraft.Add(new NairobiLivingPropsController.AircraftEntry
                {
                    root = jet.transform,
                    startPos = p == 0 ? new Vector3(1950f, 85f, -1850f) : new Vector3(-850f, 265f, -200f),
                    endPos   = p == 0 ? new Vector3(-950f, 340f, 850f)  : new Vector3(1950f, 75f, -1780f),
                    speed = p == 0 ? 78f : 70f,
                    progress = p == 0 ? 0.15f : 0.62f
                });
            }
            return 2;
        }

        private static void MakeJetPart(Transform p, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static bool FindNearestGroundSample(NairobiHubLayoutData layout, Vector2 xz, out NairobiRoadSample bestSample, out NairobiRoadSpline bestRoad)
        {
            bestSample = default;
            bestRoad = null;
            float bestD = 90f;
            for (int r = 0; r < layout.roads.Count; r++)
            {
                var rd = layout.roads[r];
                if (rd.kind == NairobiRoadKind.ExpresswayViaduct || rd.kind == NairobiRoadKind.FlyoverDeck || rd.kind == NairobiRoadKind.ExpresswayRamp)
                    continue;
                for (int s = 0; s < rd.samples.Count; s++)
                {
                    var smp = rd.samples[s];
                    if (smp.position.y > 0.8f) continue;
                    float d = Vector2.Distance(xz, new Vector2(smp.position.x, smp.position.z));
                    if (d < bestD)
                    {
                        bestD = d;
                        bestSample = smp;
                        bestRoad = rd;
                    }
                }
            }
            return bestRoad != null;
        }

        private static void AddRotatedGroundQuad(KenyaArchitectureMeshBuilder.Bucket b, Vector2 center, float y, float halfW, float halfD, float yawRad, float uvTile)
        {
            float c = Mathf.Cos(yawRad), s = Mathf.Sin(yawRad);
            Vector3 P(float lx, float lz) => new Vector3(center.x + lx * c + lz * s, y, center.y - lx * s + lz * c);
            b.AddQuad(P(-halfW, -halfD), P(+halfW, -halfD), P(-halfW, +halfD), P(+halfW, +halfD),
                Vector2.zero, new Vector2(uvTile, 0f), new Vector2(0f, uvTile), new Vector2(uvTile, uvTile));
        }

        private static GameObject PickCompactCarPrefab(GameObject[] prefabs, System.Random rng)
        {
            for (int tries = 0; tries < 8; tries++)
            {
                var p = prefabs[rng.Next(prefabs.Length)];
                if (p == null) continue;
                string n = p.name.ToLowerInvariant();
                if (n.Contains("semi") || n.Contains("tanker") || n.Contains("coach") || n.Contains("canter")) continue;
                return p;
            }
            return prefabs[0];
        }

        private static void StripAndShadowCull(GameObject go)
        {
            foreach (var col in go.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(col);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r.bounds.size.magnitude < 3.5f)
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static MeshRenderer EmitMesh(
            Transform parent, string name, KenyaArchitectureMeshBuilder.Bucket bucket,
            Material mat, List<Mesh> owned, bool withCollider)
        {
            Mesh mesh = bucket.ToMesh(name);
            if (mesh == null) return null;
            owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (withCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return mr;
        }
    }
}

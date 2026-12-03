using System.Collections.Generic;
using KenyaStreetSim.RealWorld;
using TMPro;
using UnityEngine;

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Unified Nairobi Street-Life Builder ("Marination" Pass):
    /// Blends the richest authentic Kenyan street details from KenyaCityAndInfraBuilder & KenyaRealWorld
    /// cleanly into our single zero-overlap NairobiHubWorld.unity:
    /// - 5 Kenyan Petrol Stations (Rubis, TotalEnergies, Shell) with paved IN/OUT aprons & live [F] refuelling
    /// - 4 Kenyan Hotels & Nyama Choma Eateries (Ole Sereni, Carnivore, Roasters, Westlands Plaza)
    /// - 5 Galvanized Metallic Pedestrian Footbridges spanning major arterials (> 7.2 m clear headroom, zero colliders!)
    ///   with animated walking people overhead
    /// - 3 Open-Air Kenyan Markets (Muthurwa, Kasarani, Karen) & 3 Kenyan Schools with warning signs
    /// - 8 Branded Kenyan Bank & Mall Billboards (KCB, Equity, Co-op, NCBA, Sarit, Garden City, Junction, Capital Centre)
    /// - 6 Working 3-Aspect CBD Cantilever Traffic Signals & 32 Strolling Sidewalk Kenyan Pedestrians!
    /// </summary>
    public static class NairobiLivingStreetBuilder
    {
        public static string BuildLivingNairobiStreetLife(
            Transform parent,
            NairobiHubLayoutData layout,
            KenyaRealWorldAssetBank bank,
            NairobiLivingPropsController liveCtrl,
            List<Mesh> outOwnedMeshes)
        {
            var fallback = bank?.matStationConcrete ?? new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            var root = new GameObject("NairobiLivingKenyanStreetLife").transform;
            root.SetParent(parent, false);

            var tarmacBucket = new KenyaArchitectureMeshBuilder.Bucket();
            var arch = new KenyaArchitectureMeshBuilder();
            var rng = new System.Random(25405);

            // 1. FIVE KENYAN PETROL STATIONS & FOUR KENYAN HOTELS / EATERIES
            int poiBuilt = BuildPetrolStationsAndHotels(root, layout, bank, liveCtrl, tarmacBucket, fallback);

            // 2. FIVE GALVANIZED METALLIC PEDESTRIAN FOOTBRIDGES WITH OVERHEAD WALKING PEOPLE!
            int bridgesBuilt = BuildMetallicFootbridges(root, layout, bank, liveCtrl, rng);

            // 3. THREE OPEN-AIR KENYAN MARKETS & THREE KENYAN SCHOOLS!
            int marketsAndSchools = BuildMarketsAndSchools(root, layout, bank, liveCtrl, fallback);

            // 4. EIGHT BRANDED KENYAN BANK & MALL SIGNBOARDS IN CBD & SECTORS!
            int brandSigns = BuildKenyanBankAndMallSigns(root, liveCtrl, bank, fallback);

            // 5. SIX WORKING 3-ASPECT CBD TRAFFIC SIGNALS!
            int signalsBuilt = BuildCbdTrafficSignals(root, liveCtrl, bank, fallback);

            // 6. 32 STROLLING KENYAN SIDEWALK PEDESTRIANS ON CBD & WESTLANDS CABRO WALKWAYS!
            int walkersBuilt = BuildSidewalkPedestrians(root, bank, liveCtrl, rng);

            // Emit batched pull-in tarmac aprons & minor architecture cleanly (persisted to disk!)
            EmitMesh(root, "ServicePOIs_TarmacAprons", tarmacBucket, bank?.matTarmac ?? fallback, outOwnedMeshes, withCollider: true);
            arch.EmitAllMeshes(root, "LivingStreetP4", bank, outOwnedMeshes, fallback);

            return $"ServicePOIs={poiBuilt} | Footbridges={bridgesBuilt} | MarketsSchools={marketsAndSchools} | BrandSigns={brandSigns} | TrafficSignals={signalsBuilt} | Walkers={walkersBuilt}";
        }

        private static int BuildPetrolStationsAndHotels(
            Transform parent, NairobiHubLayoutData layout, KenyaRealWorldAssetBank bank,
            NairobiLivingPropsController liveCtrl, KenyaArchitectureMeshBuilder.Bucket tarmac, Material fallback)
        {
            int count = 0;
            for (int i = 0; i < layout.servicePois.Count; i++)
            {
                var def = layout.servicePois[i];
                GameObject prefab = def.kind == NairobiServicePoiKind.PetrolStation
                    ? bank?.prefabPetrolStation
                    : bank?.prefabHighwayHotel;
                if (prefab == null) continue;

                float yawRad = def.yawDeg * Mathf.Deg2Rad;
                Vector3 o = new Vector3(def.position.x, NairobiHubLayoutData.GroundRoadY, def.position.z);
                float c = Mathf.Cos(yawRad);
                float s = Mathf.Sin(yawRad);
                Vector3 ToW(float lx, float ly, float lz) => new Vector3(o.x + lx * c + lz * s, o.y + ly, o.z - lx * s + lz * c);

                // Wide 42 m x 36 m paved tarmac forecourt apron (with collider!) + 14 m driveway to road!
                tarmac.AddQuad(ToW(-21f, 0.04f, -18f), ToW(+21f, 0.04f, -18f), ToW(-21f, 0.04f, +18f), ToW(+21f, 0.04f, +18f),
                    Vector2.zero, new Vector2(6f, 0f), new Vector2(0f, 5f), new Vector2(6f, 5f));

                Vector2 toRoad = def.roadConnectXZ - new Vector2(o.x, o.z);
                float dLen = toRoad.magnitude;
                if (dLen > 4f)
                {
                    Vector2 f2 = toRoad / dLen;
                    Vector2 r2 = new Vector2(f2.y, -f2.x);
                    Vector3 a0 = new Vector3(o.x, o.y + 0.03f, o.z);
                    Vector3 b0 = new Vector3(def.roadConnectXZ.x, o.y + 0.03f, def.roadConnectXZ.y);
                    Vector3 r3 = new Vector3(r2.x, 0f, r2.y) * 7.2f;
                    tarmac.AddQuad(a0 - r3, a0 + r3, b0 - r3, b0 + r3,
                        Vector2.zero, new Vector2(2f, 0f), new Vector2(0f, dLen * 0.1f), new Vector2(2f, dLen * 0.1f));
                }

                // Place sculpted Kenyan Petrol Station or Highway Hotel GLB cleanly shifted back so drive lane stays wide open!
                var inst = Object.Instantiate(prefab, ToW(0f, 0.05f, +8.5f), Quaternion.Euler(0f, def.yawDeg, 0f), parent);
                inst.name = $"KenyaPOI_{def.id}";
                OptimizeGlbInstance(inst, removeColliders: true);
                liveCtrl?.cullableProps.Add(inst);

                // Crisp Roadside Totem Signboard!
                Color badgeCol = def.kind == NairobiServicePoiKind.PetrolStation
                    ? new Color(0.84f, 0.14f, 0.12f)
                    : new Color(0.08f, 0.46f, 0.24f);
                CreatePylonSign(parent, liveCtrl, ToW(-15.5f, 0.04f, -13.0f), def.yawDeg, def.brandTag,
                    def.kind == NairobiServicePoiKind.PetrolStation ? "STOP & PRESS [F] TO REFUEL" : "OPEN DOOR [O] FOR MEAL STOP",
                    badgeCol, bank, fallback);
                count++;
            }
            return count;
        }

        private static int BuildMetallicFootbridges(
            Transform parent, NairobiHubLayoutData layout, KenyaRealWorldAssetBank bank,
            NairobiLivingPropsController liveCtrl, System.Random rng)
        {
            if (bank?.prefabFootbridge == null) return 0;

            // Place 5 Galvanized Metallic Pedestrian Footbridges strictly centered on GROUND arterial splines,
            // auto-scaled wider than host carriageway so BOTH piers stand 100% OUTSIDE yellow shoulders!
            (string label, Vector2 approxXZ)[] sites =
            {
                ("ThikaRd_Pangani_Footbridge",    new Vector2(465f, 645f)),
                ("ThikaRd_Roysambu_Footbridge",   new Vector2(1175f, 1265f)),
                ("NgongRd_Kilimani_Footbridge",   new Vector2(-640f, -640f)),
                ("Langata_Wilson_Footbridge",     new Vector2(-120f, -1080f)),
                ("Outering_Pipeline_Footbridge",  new Vector2(1680f, -620f))
            };

            int built = 0;
            for (int i = 0; i < sites.Length; i++)
            {
                var st = sites[i];
                // Snap cleanly onto exact nearest ground road spline centerline, exact tangent yaw, and exact halfWidth!
                Vector2 centerXZ = st.approxXZ;
                float roadYawDeg = 0f;
                float roadHalfW = 9.0f;
                float bestDist = float.MaxValue;
                for (int r = 0; r < layout.roads.Count; r++)
                {
                    var rd = layout.roads[r];
                    if (rd.kind == NairobiRoadKind.ExpresswayViaduct || rd.kind == NairobiRoadKind.FlyoverDeck || rd.kind == NairobiRoadKind.ExpresswayRamp)
                        continue;
                    for (int s = 0; s < rd.samples.Count; s++)
                    {
                        var smp = rd.samples[s];
                        if (smp.isElevated) continue;
                        float d = Vector2.Distance(st.approxXZ, new Vector2(smp.position.x, smp.position.z));
                        if (d < bestDist)
                        {
                            bestDist = d;
                            centerXZ = new Vector2(smp.position.x, smp.position.z);
                            roadYawDeg = Mathf.Atan2(smp.tangent.x, smp.tangent.z) * Mathf.Rad2Deg;
                            roadHalfW = rd.halfWidth;
                        }
                    }
                }

                // Scale X dynamically so inner clear pier span (~20.2 m at X=1.0) clears roadHalfW*2 + 5.5 m shoulders!
                float scaleX = Mathf.Clamp((roadHalfW * 2f + 5.5f) / 20.2f, 1.08f, 1.46f);
                float roadY = layout.SampleRoadElevationAt(centerXZ.x, centerXZ.y);

                // Footbridge model is 30 m wide along X -> align local Z with road direction so X spans ACROSS road!
                var fb = Object.Instantiate(bank.prefabFootbridge,
                    new Vector3(centerXZ.x, roadY, centerXZ.y),
                    Quaternion.Euler(0f, roadYawDeg, 0f), parent);
                fb.name = st.label;
                fb.transform.localScale = new Vector3(scaleX, 1.16f, 1.0f); // Zero piers in lanes, ~7.4 m headroom!
                OptimizeGlbInstance(fb, removeColliders: true); // Zero overhead colliders!
                liveCtrl?.cullableProps.Add(fb);

                // Spawn 2 live Kenyan pedestrians walking back-and-forth overhead across the footbridge deck!
                if (bank.peoplePrefabs != null && bank.peoplePrefabs.Length > 0 && liveCtrl != null)
                {
                    float rad = roadYawDeg * Mathf.Deg2Rad;
                    Vector3 across = new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad));
                    Vector3 deckC = new Vector3(centerXZ.x, roadY + 6.95f, centerXZ.y);
                    float walkHalf = 10.5f * scaleX;
                    for (int p = 0; p < 2; p++)
                    {
                        var pf = bank.peoplePrefabs[rng.Next(bank.peoplePrefabs.Length)];
                        if (pf == null) continue;
                        var person = Object.Instantiate(pf, deckC, Quaternion.identity, parent);
                        person.name = $"FootbridgeWalker_{i}_{p}";
                        OptimizeGlbInstance(person, removeColliders: true);
                        liveCtrl.walkers.Add(new NairobiLivingPropsController.WalkerEntry
                        {
                            root = person.transform,
                            pointA = deckC - across * walkHalf,
                            pointB = deckC + across * walkHalf,
                            speed = 1.25f + (float)rng.NextDouble() * 0.45f,
                            progress = p == 0 ? 0.25f : 0.78f,
                            dir = p == 0 ? 1f : -1f,
                            phase = i * 2.1f + p * 3.14f
                        });
                    }
                }
                built++;
            }
            return built;
        }

        private static int BuildMarketsAndSchools(
            Transform parent, NairobiHubLayoutData layout, KenyaRealWorldAssetBank bank,
            NairobiLivingPropsController liveCtrl, Material fallback)
        {
            int count = 0;
            // 3 Open-Air Kenyan Markets cleanly set back >= 15 m from roads!
            if (bank?.prefabMarketCluster != null)
            {
                (string name, Vector2 xz, float yaw)[] markets =
                {
                    ("Wakulima_Muthurwa_Market", NairobiHubLayoutData.FromBackboneUV(-285f, +320f), 315f),
                    ("Githurai_Kasarani_Market", new Vector2(1470f, 1465f), 45f),
                    ("Karen_Bomas_CraftMarket",  new Vector2(-1475f, -1310f), 225f)
                };
                for (int i = 0; i < markets.Length; i++)
                {
                    var m = markets[i];
                    if (layout.MinRoadClearance(m.xz, true) < 12f) continue;
                    var go = Object.Instantiate(bank.prefabMarketCluster,
                        new Vector3(m.xz.x, layout.SampleTerrainHeight(m.xz.x, m.xz.y), m.xz.y),
                        Quaternion.Euler(0f, m.yaw, 0f), parent);
                    go.name = m.name;
                    OptimizeGlbInstance(go, removeColliders: true);
                    liveCtrl?.cullableProps.Add(go);
                    count++;
                }
            }

            // 3 Authentic Kenyan Schools with yellow SCHOOL ZONE signs cleanly outside road reserves!
            if (bank?.prefabSchoolCompound != null)
            {
                (string name, Vector2 xz, float yaw)[] schools =
                {
                    ("Nairobi_Primary_UpperHill", NairobiHubLayoutData.FromBackboneUV(+155f, -330f), 315f),
                    ("Kilimani_Academy_NgongRd",  new Vector2(-780f, -540f), 225f),
                    ("Kasarani_High_ThikaRd",     new Vector2(960f, 1340f), 45f)
                };
                for (int i = 0; i < schools.Length; i++)
                {
                    var sc = schools[i];
                    if (layout.MinRoadClearance(sc.xz, true) < 15f) continue;
                    var go = Object.Instantiate(bank.prefabSchoolCompound,
                        new Vector3(sc.xz.x, layout.SampleTerrainHeight(sc.xz.x, sc.xz.y), sc.xz.y),
                        Quaternion.Euler(0f, sc.yaw, 0f), parent);
                    go.name = sc.name;
                    OptimizeGlbInstance(go, removeColliders: true);
                    liveCtrl?.cullableProps.Add(go);
                    CreatePylonSign(parent, liveCtrl, new Vector3(sc.xz.x, layout.SampleTerrainHeight(sc.xz.x, sc.xz.y), sc.xz.y) + Quaternion.Euler(0f, sc.yaw, 0f) * new Vector3(-13f, 0f, -14f),
                        sc.yaw, "KENYA SCHOOL ZONE", "SLOW DOWN • 40 KM/H", new Color(0.86f, 0.62f, 0.04f), bank, fallback);
                    count++;
                }
            }
            return count;
        }

        private static int BuildKenyanBankAndMallSigns(Transform parent, NairobiLivingPropsController liveCtrl, KenyaRealWorldAssetBank bank, Material fallback)
        {
            (string title, string sub, Vector2 xz, float yaw, Color col)[] brands =
            {
                ("KCB BANK KENYA",      "KENCOM HOUSE • CBD",    NairobiHubLayoutData.FromBackboneUV(+22f, +168f),  315f, new Color(0.06f, 0.50f, 0.20f)),
                ("EQUITY BANK HQ",      "UPPER HILL CENTRE",     NairobiHubLayoutData.FromBackboneUV(-95f, -278f),  315f, new Color(0.58f, 0.10f, 0.08f)),
                ("CO-OP BANK HOUSE",    "HAILE SELASSIE AVE",    NairobiHubLayoutData.FromBackboneUV(-125f, +175f), 225f, new Color(0.04f, 0.36f, 0.16f)),
                ("NCBA CENTRE",         "UPPER HILL • MARA RD",  NairobiHubLayoutData.FromBackboneUV(-235f, -275f), 315f, new Color(0.07f, 0.24f, 0.56f)),
                ("SARIT CENTRE MALL",   "WESTLANDS SHOPPING",    NairobiHubLayoutData.FromBackboneUV(+1145f, +160f),135f, new Color(0.12f, 0.36f, 0.62f)),
                ("CAPITAL CENTRE",      "MOMBASA RD PLAZA",      NairobiHubLayoutData.FromBackboneUV(-1120f, +62f), 225f, new Color(0.68f, 0.16f, 0.12f)),
                ("GARDEN CITY MALL",    "THIKA SUPERHIGHWAY A2", new Vector2(1245f, 1275f),                         135f, new Color(0.06f, 0.46f, 0.24f)),
                ("THE JUNCTION MALL",   "NGONG ROAD • KAREN",    new Vector2(-935f, -895f),                         315f, new Color(0.62f, 0.34f, 0.06f)),
                ("BBS MALL EASTLEIGH",  "1ST AVENUE • JUJA RD",  new Vector2(655f, 480f),                           180f, new Color(0.08f, 0.44f, 0.58f)),
                ("YAYA CENTRE MALL",    "KILIMANI • ARGWINGS",   new Vector2(-770f, -135f),                         180f, new Color(0.64f, 0.20f, 0.14f)),
                ("LAVINGTON MALL",      "JAMES GICHURU RD",      new Vector2(-1285f, -10f),                         180f, new Color(0.14f, 0.46f, 0.28f)),
                ("VILLAGE MARKET",      "GIGIRI • LIMURU RD",    new Vector2(-35f, 1275f),                          270f, new Color(0.58f, 0.34f, 0.10f)),
                ("TWO RIVERS MALL",     "RUAKA • NORTHERN RING", new Vector2(-420f, 1625f),                         180f, new Color(0.12f, 0.28f, 0.58f)),
                ("BOMAS OF KENYA",      "LANG'ATA • KAREN",      new Vector2(-1345f, -1485f),                       0f,   new Color(0.52f, 0.24f, 0.08f))
            };

            for (int i = 0; i < brands.Length; i++)
            {
                var b = brands[i];
                CreatePylonSign(parent, liveCtrl, new Vector3(b.xz.x, NairobiHubLayoutData.SampleGroundRoadY(b.xz.x, b.xz.y), b.xz.y),
                    b.yaw, b.title, b.sub, b.col, bank, fallback, tallBillboard: true);
            }
            return brands.Length;
        }

        private static int BuildCbdTrafficSignals(
            Transform parent, NairobiLivingPropsController liveCtrl, KenyaRealWorldAssetBank bank, Material fallback)
        {
            // 6 Working 3-Aspect Kenyan CBD Traffic Signals placed cleanly on sidewalk curbs OUTSIDE roundabout rims!
            (Vector2 xz, float yaw)[] spots =
            {
                (NairobiHubLayoutData.FromBackboneUV(+26f,  +196f), 315f), // Approaching Kenyatta / Moi Roundabout
                (NairobiHubLayoutData.FromBackboneUV(-126f, +196f), 315f), // Approaching Haile Selassie / Moi Roundabout
                (NairobiHubLayoutData.FromBackboneUV(+266f, +196f), 315f), // University Way / Moi Ave
                (NairobiHubLayoutData.FromBackboneUV(+46f,  +376f), 315f), // Kenyatta / Tom Mboya
                (NairobiHubLayoutData.FromBackboneUV(-146f, +376f), 315f), // Haile Selassie / River Rd
                (NairobiHubLayoutData.FromBackboneUV(+1165f, +42f), 135f)  // Westlands Ring Rd
            };

            Material matSteel = bank?.matSteel ?? fallback;
            Material matDark = bank?.matDarkMetalTrim ?? fallback;
            Material matLens = bank?.matWhiteLine ?? fallback;

            for (int i = 0; i < spots.Length; i++)
            {
                var sp = spots[i];
                var go = new GameObject($"CBD_TrafficSignal_{i}");
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(sp.xz.x, NairobiHubLayoutData.SampleGroundRoadY(sp.xz.x, sp.xz.y), sp.xz.y);
                go.transform.rotation = Quaternion.Euler(0f, sp.yaw, 0f);

                MakePrim(go.transform, PrimitiveType.Cylinder, "Pole", new Vector3(0f, 3.2f, 0f), new Vector3(0.18f, 3.2f, 0.18f), matSteel);
                MakePrim(go.transform, PrimitiveType.Cube, "Arm", new Vector3(2.2f, 6.2f, 0f), new Vector3(4.6f, 0.18f, 0.18f), matSteel);
                MakePrim(go.transform, PrimitiveType.Cube, "Housing", new Vector3(3.6f, 5.55f, 0f), new Vector3(0.55f, 1.45f, 0.42f), matDark);

                var rR = MakePrim(go.transform, PrimitiveType.Sphere, "LensRed",   new Vector3(3.6f, 5.95f, -0.20f), new Vector3(0.32f, 0.32f, 0.14f), matLens).GetComponent<Renderer>();
                var rA = MakePrim(go.transform, PrimitiveType.Sphere, "LensAmber", new Vector3(3.6f, 5.55f, -0.20f), new Vector3(0.32f, 0.32f, 0.14f), matLens).GetComponent<Renderer>();
                var rG = MakePrim(go.transform, PrimitiveType.Sphere, "LensGreen", new Vector3(3.6f, 5.15f, -0.20f), new Vector3(0.32f, 0.32f, 0.14f), matLens).GetComponent<Renderer>();

                liveCtrl?.trafficSignals.Add(new NairobiLivingPropsController.SignalEntry
                {
                    redLens = rR, amberLens = rA, greenLens = rG, phaseOffset = i * 4.5f
                });
            }
            return spots.Length;
        }

        private static int BuildSidewalkPedestrians(
            Transform parent, KenyaRealWorldAssetBank bank, NairobiLivingPropsController liveCtrl, System.Random rng)
        {
            if (bank?.peoplePrefabs == null || bank.peoplePrefabs.Length == 0 || liveCtrl == null) return 0;

            var walkRoot = new GameObject("NairobiSidewalkPedestrians").transform;
            walkRoot.SetParent(parent, false);

            // Walk strictly on straight raised 3.5 m cabro sidewalks cleanly OUTSIDE all widened 26.5 m roundabout rims!
            (Vector2 a, Vector2 b, int count)[] strips =
            {
                (NairobiHubLayoutData.FromBackboneUV(-122f, +221f), NairobiHubLayoutData.FromBackboneUV(+22f,  +221f), 8), // Moi Ave NE (between roundabouts)
                (NairobiHubLayoutData.FromBackboneUV(-122f, +199f), NairobiHubLayoutData.FromBackboneUV(+22f,  +199f), 8), // Moi Ave SW (between roundabouts)
                (NairobiHubLayoutData.FromBackboneUV(+98f,  +221f), NairobiHubLayoutData.FromBackboneUV(+245f, +221f), 6), // Moi Ave NE (North of Kenyatta)
                (NairobiHubLayoutData.FromBackboneUV(+71f,  +55f),  NairobiHubLayoutData.FromBackboneUV(+71f,  +172f), 4), // Kenyatta Ave walk (South of RB)
                (NairobiHubLayoutData.FromBackboneUV(-149f, +55f),  NairobiHubLayoutData.FromBackboneUV(-149f, +172f), 4), // Haile Selassie walk (South of RB)
                (NairobiHubLayoutData.FromBackboneUV(+1190f, +35f), NairobiHubLayoutData.FromBackboneUV(+1190f, +165f), 4) // Westlands walk
            };

            int total = 0;
            for (int s = 0; s < strips.Length; s++)
            {
                var st = strips[s];
                for (int k = 0; k < st.count; k++)
                {
                    var pf = bank.peoplePrefabs[rng.Next(bank.peoplePrefabs.Length)];
                    if (pf == null) continue;
                    float t0 = (k + 0.2f) / st.count;
                    Vector2 p = Vector2.Lerp(st.a, st.b, t0);
                    float py = NairobiHubLayoutData.SampleGroundRoadY(p.x, p.y) + 0.14f;
                    var go = Object.Instantiate(pf, new Vector3(p.x, py, p.y), Quaternion.identity, walkRoot);
                    go.name = $"NairobiPedestrian_{total}";
                    OptimizeGlbInstance(go, removeColliders: true);

                    liveCtrl.walkers.Add(new NairobiLivingPropsController.WalkerEntry
                    {
                        root = go.transform,
                        pointA = new Vector3(st.a.x, NairobiHubLayoutData.SampleGroundRoadY(st.a.x, st.a.y) + 0.14f, st.a.y),
                        pointB = new Vector3(st.b.x, NairobiHubLayoutData.SampleGroundRoadY(st.b.x, st.b.y) + 0.14f, st.b.y),
                        speed = 1.15f + (float)rng.NextDouble() * 0.55f,
                        progress = t0,
                        dir = (k % 2 == 0) ? 1f : -1f,
                        phase = total * 1.17f
                    });
                    total++;
                }
            }
            return total;
        }

        private static void CreatePylonSign(
            Transform parent, NairobiLivingPropsController liveCtrl, Vector3 pos, float yawDeg, string headline, string subtitle,
            Color brandCol, KenyaRealWorldAssetBank bank, Material fallback, bool tallBillboard = false)
        {
            var go = new GameObject("KenyaSign_" + headline.Replace(" ", "_"));
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            float h = tallBillboard ? 9.5f : 6.2f;
            float boardW = tallBillboard ? 10.5f : 5.6f;
            float boardH = tallBillboard ? 3.2f : 2.2f;

            MakePrim(go.transform, PrimitiveType.Cylinder, "PylonPole", new Vector3(0f, h * 0.5f, 0f), new Vector3(0.32f, h * 0.5f, 0.32f), bank?.matSteel ?? fallback);
            // Use clean white base material + register into liveCtrl.brandBoards so crisp brand colors persist in Play Mode & builds!
            var board = MakePrim(go.transform, PrimitiveType.Cube, "Board", new Vector3(0f, h, 0f), new Vector3(boardW, boardH, 0.24f), bank?.matWhiteLine ?? fallback);
            liveCtrl?.brandBoards.Add(new NairobiLivingPropsController.BrandBoardEntry
            {
                board = board.GetComponent<Renderer>(),
                color = brandCol
            });

            for (int side = -1; side <= 1; side += 2)
            {
                var txtGo = new GameObject(side < 0 ? "TxtF" : "TxtB");
                txtGo.transform.SetParent(go.transform, false);
                txtGo.transform.localPosition = new Vector3(0f, h, side * 0.16f);
                txtGo.transform.localRotation = side < 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
                var tmp = txtGo.AddComponent<TextMeshPro>();
                tmp.text = $"{headline}\n<size=56%>{subtitle}</size>";
                tmp.fontSize = tallBillboard ? 5.6f : 3.6f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = Color.white;
                tmp.rectTransform.sizeDelta = new Vector2(boardW - 0.6f, boardH - 0.3f);
            }
        }

        private static GameObject MakePrim(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static void OptimizeGlbInstance(GameObject go, bool removeColliders)
        {
            if (removeColliders)
            {
                foreach (var c in go.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(c);
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r.bounds.size.magnitude < 3.0f)
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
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

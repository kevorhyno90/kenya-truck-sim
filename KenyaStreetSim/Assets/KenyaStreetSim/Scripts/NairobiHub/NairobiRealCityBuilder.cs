using System.Collections.Generic;
using KenyaStreetSim.RealWorld;
using TMPro;
using UnityEngine;

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Authentic Real-Nairobi Metropolis Builder ("Make Someone Who Knows Nairobi Agree It's Nairobi!"):
    /// - 3 Illuminated Real Nairobi Highway Tunnels / Underpasses (Pangani A2, Museum Hill, Westlands — zero overhead colliders, > 6.2 m headroom!)
    /// - 6 More Unmistakable Nairobi Landmarks (Nairobi Railway Station, All Saints Cathedral, University of Nairobi Towers,
    ///   Jamia Mosque, Holy Family Basilica & Nairobi National Museum)
    /// - 2 Iconic Nairobi Golf Clubs (Royal Nairobi Golf Club & Muthaiga Golf Club — fairways, bunkers, flags & clubhouses!)
    /// - 3 Children's Playgrounds (Uhuru Park Kids Playground, Central Park Playground, Kilimani Kids Park!)
    /// - Upgraded JKIA International Runway 06/24 + 3 Jetliners & Wilson Airport Runway 07/25 + Hangars + Safari Planes
    /// - 7 Branded Kenyan Supermarkets (Naivas Orange, Quickmart Red, Carrefour Blue) with paved parking lots
    /// - Dense Real-City Street-Frontage Infill with Kenyan Rooftop Water Tanks (Kentank) & Shop Verandas
    /// - Diverse Multi-Species Nairobi Urban Trees (Palms, Yellow-Fever Acacias, Rainforest/Crotons, Pines/Cypress + accent Jacarandas!)
    /// </summary>
    public static class NairobiRealCityBuilder
    {
        public static string BuildAuthenticNairobiCity(
            Transform parent,
            NairobiHubLayoutData layout,
            KenyaRealWorldAssetBank bank,
            NairobiLivingPropsController liveCtrl,
            NairobiAaaAtmosphereController atmoCtrl,
            List<Mesh> outOwnedMeshes)
        {
            var fallback = bank?.matStationConcrete ?? new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            var root = new GameObject("NairobiAuthenticRealCity").transform;
            root.SetParent(parent, false);

            var rng = new System.Random(25407);
            var arch = new KenyaArchitectureMeshBuilder();
            var tarmac = new KenyaArchitectureMeshBuilder.Bucket();
            var whitePaint = new KenyaArchitectureMeshBuilder.Bucket();
            var golfTurf = new KenyaArchitectureMeshBuilder.Bucket();
            var sandBunker = new KenyaArchitectureMeshBuilder.Bucket();
            var tunnelGlow = new KenyaArchitectureMeshBuilder.Bucket();

            // 1. THREE REAL NAIROBI HIGHWAY UNDERPASS TUNNELS (Pangani A2, Museum Hill, Westlands!)
            int tunnels = BuildNairobiRoadTunnels(root, layout, arch, tunnelGlow, bank, fallback);

            // 2. SIX MORE UNMISTAKABLE REAL NAIROBI LANDMARKS (Railway Station, All Saints, UoN, Jamia Mosque, Holy Family, National Museum!)
            int landmarks = BuildRealNairobiCivicLandmarks(root, layout, arch, bank, fallback);

            // 3. TWO ICONIC NAIROBI GOLF CLUBS (Royal Nairobi Golf Club & Muthaiga Golf Club!)
            int golfClubs = BuildNairobiGolfClubs(root, layout, arch, golfTurf, sandBunker, bank, liveCtrl, fallback);

            // 4. THREE CHILDREN'S PLAYGROUNDS (Uhuru Park, Central Park, Kilimani!)
            int playgrounds = BuildNairobiChildrensPlaygrounds(root, layout, arch, golfTurf, bank, liveCtrl, fallback);

            // 5. BOTH NAIROBI AIRPORTS UPGRADED (JKIA Runway 06/24 + 3 Jetliners & Wilson Airport Runway + Hangars + Safari Planes!)
            int airportDetail = BuildNairobiAirportsDetail(layout, arch, tarmac, whitePaint);

            // 6. SEVEN BRANDED KENYAN SUPERMARKETS (Naivas, Quickmart, Carrefour!)
            int supermarkets = BuildKenyanSupermarkets(root, layout, arch, tarmac, bank, liveCtrl, fallback);

            // 7. DENSE REAL-CITY STREET-FRONTAGE INFILL + ICONIC KENYAN ROOFTOP WATER TANKS!
            int denseInfill = BuildDenseRealCityInfill(layout, arch, rng);

            // 8. DIVERSE REAL NAIROBI MULTI-SPECIES TREES (Palms, Acacias, Croton/Rainforest, Pines/Cypress + accent Jacarandas!)
            int mixedTrees = BuildDiverseNairobiUrbanForest(root, layout, bank, rng);

            // Emit all batched static meshes cleanly into NairobiHub_RealCityMeshes.asset!
            EmitMesh(root, "RealCity_AirportAndMarketTarmac", tarmac, bank?.matTarmac ?? fallback, outOwnedMeshes, withCollider: false);
            EmitMesh(root, "RealCity_RunwayMarkingsWhite", whitePaint, bank?.matWhiteLine ?? fallback, outOwnedMeshes, withCollider: false);
            EmitMesh(root, "RealCity_GolfAndParkGreens", golfTurf, bank?.matRoundaboutGrass ?? fallback, outOwnedMeshes, withCollider: false);
            EmitMesh(root, "RealCity_GolfSandBunkers", sandBunker, bank?.matPlasterCream ?? fallback, outOwnedMeshes, withCollider: false);
            var tunGlowMr = EmitMesh(root, "RealCity_TunnelCeilingLEDs", tunnelGlow, bank?.matLampGlowWarm ?? fallback, outOwnedMeshes, withCollider: false);
            if (atmoCtrl != null && tunGlowMr != null) atmoCtrl.lampGlowRenderers.Add(tunGlowMr);

            arch.EmitAllMeshes(root, "RealCityNairobi", bank, outOwnedMeshes, fallback);

            return $"Tunnels={tunnels} | CivicLandmarks={landmarks} | GolfClubs={golfClubs} | Playgrounds={playgrounds} | Airports={airportDetail} | Supermarkets={supermarkets} | DenseBuildings={denseInfill} | DiverseTrees={mixedTrees}";
        }

        // =====================================================================
        // 1. REAL NAIROBI ROAD TUNNELS / UNDERPASSES (ZERO OVERHEAD COLLIDERS!)
        // =====================================================================
        private static int BuildNairobiRoadTunnels(
            Transform parent, NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch,
            KenyaArchitectureMeshBuilder.Bucket tunnelGlow, KenyaRealWorldAssetBank bank, Material fallback)
        {
            (string title, string sub, Vector2 approxXZ, float lengthM)[] tunnels =
            {
                ("PANGANI UNDERPASS TUNNEL",     "THIKA SUPERHIGHWAY A2 • MAX 5.2M",  new Vector2(650f, 805f), 96f),
                ("MUSEUM HILL UNDERPASS TUNNEL", "UHURU HWY / GLOBE LINK • MAX 5.2M", new Vector2(-120f, 445f), 68f),
                ("WESTLANDS UNDERPASS TUNNEL",   "WAIYAKI WAY • MAX 5.2M",            NairobiHubLayoutData.FromBackboneUV(+980f, +14f), 68f)
            };

            int built = 0;
            for (int i = 0; i < tunnels.Length; i++)
            {
                var t = tunnels[i];
                if (!FindNearestGroundStraightSample(layout, t.approxXZ, out var smp, out var rd)) continue;

                Vector3 o = new Vector3(smp.position.x, smp.position.y, smp.position.z);
                float yaw = Mathf.Atan2(smp.tangent.x, smp.tangent.z);
                float clearHalfW = rd.halfWidth + 1.45f; // Clears full carriageway + shoulders comfortably!
                float clearH = 6.35f;                    // Double-decker safe (> 6.3 m clear headroom!)
                float wallT = 1.45f;
                float roofT = 1.65f;
                float len = t.lengthM;

                // Massive concrete structural side retaining walls strictly OUTSIDE the road lanes
                KenyaArchitectureMeshBuilder.AddBox(arch.viaductConc, o, yaw, new Vector3(-(clearHalfW + wallT * 0.5f), clearH * 0.5f, 0f), new Vector3(wallT, clearH, len));
                KenyaArchitectureMeshBuilder.AddBox(arch.viaductConc, o, yaw, new Vector3(+(clearHalfW + wallT * 0.5f), clearH * 0.5f, 0f), new Vector3(wallT, clearH, len));

                // Bright white reflective ceramic inner tunnel wall tiles (authentic Pangani Underpass interior!)
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, yaw, new Vector3(-(clearHalfW + 0.08f), clearH * 0.48f, 0f), new Vector3(0.14f, clearH * 0.78f, len - 2f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, yaw, new Vector3(+(clearHalfW + 0.08f), clearH * 0.48f, 0f), new Vector3(0.14f, clearH * 0.78f, len - 2f));

                // Heavy precast tunnel roof slab + explicit DOWNWARD-FACING (-Y) concrete ceiling underside (so drivers never see sky!)
                float totalW = (clearHalfW + wallT) * 2f;
                KenyaArchitectureMeshBuilder.AddBox(arch.viaductConc, o, yaw, new Vector3(0f, clearH + roofT * 0.5f, 0f), new Vector3(totalW, roofT, len));
                AddDownwardRotatedQuad(arch.viaductConc, new Vector2(o.x, o.z), o.y + clearH, clearHalfW + 0.35f, len * 0.5f, yaw, 8f);
                // Concrete acoustic ceiling soffit beams every 12 m for realistic Nairobi underpass depth!
                int beamCount = Mathf.Max(4, Mathf.RoundToInt(len / 12f));
                for (int bm = 0; bm < beamCount; bm++)
                {
                    float bz = Mathf.Lerp(-len * 0.46f, +len * 0.46f, bm / (float)(beamCount - 1));
                    KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, yaw, new Vector3(0f, clearH - 0.14f, bz), new Vector3(clearHalfW * 2f, 0.28f, 0.55f));
                }
                KenyaArchitectureMeshBuilder.AddBox(arch.hedgeGreen,  o, yaw, new Vector3(0f, clearH + roofT + 0.14f, 0f), new Vector3(totalW - 1.2f, 0.28f, len - 3f));

                // Overhead parapet guardrails + high-contrast KeNHA dark-slate portal signboards along both tunnel ends!
                for (int end = -1; end <= 1; end += 2)
                {
                    float zEnd = end * (len * 0.5f - 0.35f);
                    KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, yaw, new Vector3(0f, clearH + roofT + 0.55f, zEnd), new Vector3(totalW, 1.05f, 0.55f));
                    // Yellow & black Kenyan tunnel portal clearance warning band!
                    KenyaArchitectureMeshBuilder.AddBox(arch.accentYellow, o, yaw, new Vector3(0f, clearH + 0.25f, end * (len * 0.5f + 0.06f)), new Vector3(clearHalfW * 2f, 0.42f, 0.16f));
                    // Crisp dark KeNHA gantry backing board behind the white overhead portal text so lettering pops!
                    KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, o, yaw, new Vector3(0f, clearH + 1.48f, end * (len * 0.5f + 0.14f)), new Vector3(17.5f, 2.2f, 0.22f));
                    Vector3 portalSignPos = o + Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f) * new Vector3(0f, clearH + 1.48f, end * (len * 0.5f + 0.34f));
                    float signYaw = yaw * Mathf.Rad2Deg + (end > 0 ? 180f : 0f);
                    CreateWorldSign(parent, t.title + "\n<size=58%>" + t.sub + "</size>", portalSignPos, Quaternion.Euler(0f, signYaw, 0f), 4.6f);
                }

                // Glowing twin interior LED ceiling light strips (BOTH box sides + downward -Y glowing lens face!)
                int lampCount = Mathf.Max(5, Mathf.RoundToInt(len / 9f));
                float cosY = Mathf.Cos(yaw), sinY = Mathf.Sin(yaw);
                for (int l = 0; l < lampCount; l++)
                {
                    float lz = Mathf.Lerp(-len * 0.44f, +len * 0.44f, l / (float)(lampCount - 1));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float lx = side * clearHalfW * 0.45f;
                        KenyaArchitectureMeshBuilder.AddBox(tunnelGlow, o, yaw, new Vector3(lx, clearH - 0.10f, lz), new Vector3(0.55f, 0.14f, 4.0f));
                        Vector2 ledWorldXZ = new Vector2(o.x + lx * cosY + lz * sinY, o.z - lx * sinY + lz * cosY);
                        AddDownwardRotatedQuad(tunnelGlow, ledWorldXZ, o.y + clearH - 0.18f, 0.28f, 2.0f, yaw, 1f);
                    }
                }

                built++;
            }
            return built;
        }

        // =====================================================================
        // 2. SIX MORE UNMISTAKABLE REAL NAIROBI CIVIC & CULTURAL LANDMARKS
        // =====================================================================
        private static int BuildRealNairobiCivicLandmarks(
            Transform parent, NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch,
            KenyaRealWorldAssetBank bank, Material fallback)
        {
            int count = 0;
            float cbdYaw = Mathf.Atan2(NairobiHubLayoutData.DirNW.x, NairobiHubLayoutData.DirNW.y);

            // 1) NAIROBI RAILWAY STATION (Historic Colonial Red-Roof Terminus beside Haile Selassie / Greenpark!)
            Vector2 railXZ = NairobiHubLayoutData.FromBackboneUV(-265f, +145f);
            if (layout.MinRoadClearance(railXZ, true) >= 14f)
            {
                Vector3 o = new Vector3(railXZ.x, layout.SampleTerrainHeight(railXZ.x, railXZ.y), railXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, cbdYaw, new Vector3(0f, 0.25f, 0f), new Vector3(54f, 0.5f, 30f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(0f, 5.2f, 0f), new Vector3(46f, 10f, 16f));
                KenyaArchitectureMeshBuilder.AddPitchedRoof(arch.roofTileRed, o, cbdYaw, new Vector3(0f, 10.2f, 0f), 48f, 18f, 4.5f, hipped: true);
                // Iconic central colonial gable porch & railway clock pediment
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, o, cbdYaw, new Vector3(0f, 7.5f, -9f), new Vector3(14f, 14.5f, 4f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassGlow,   o, cbdYaw, new Vector3(0f, 12.2f, -11.2f), new Vector3(2.8f, 2.8f, 0.2f));
                // Covered train platform canopy behind station
                KenyaArchitectureMeshBuilder.AddBox(arch.roofMabati, o, cbdYaw, new Vector3(0f, 5.8f, +11f), new Vector3(44f, 0.45f, 8f));
                CreateWorldSign(parent, "NAIROBI RAILWAY STATION\n<size=60%>KENYA RAILWAYS • EST. 1899</size>", o + Vector3.up * 16.5f, Quaternion.Euler(0f, cbdYaw * Mathf.Rad2Deg, 0f), 5.2f);
                count++;
            }

            // 2) ALL SAINTS CATHEDRAL (Iconic Gothic Sandstone Cathedral overlooking Uhuru Park & Kenyatta Ave!)
            Vector2 ascXZ = NairobiHubLayoutData.FromBackboneUV(+135f, -95f);
            if (layout.MinRoadClearance(ascXZ, true) >= 12f)
            {
                Vector3 o = new Vector3(ascXZ.x, layout.SampleTerrainHeight(ascXZ.x, ascXZ.y), ascXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, o, cbdYaw, new Vector3(0f, 7.5f, 0f), new Vector3(18f, 15f, 38f));
                KenyaArchitectureMeshBuilder.AddPitchedRoof(arch.roofTileRed, o, cbdYaw, new Vector3(0f, 15f, 0f), 20f, 40f, 6.2f, hipped: false);
                // Gothic transept wings & towering sandstone cathedral bell tower!
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, o, cbdYaw, new Vector3(0f, 6.5f, 0f), new Vector3(32f, 13f, 12f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, o, cbdYaw, new Vector3(0f, 18f, -16f), new Vector3(8.5f, 36f, 8.5f));
                KenyaArchitectureMeshBuilder.AddCylinder(arch.darkMetal, o, cbdYaw, new Vector3(0f, 36f, -16f), 2.8f, 10f, 8, true);
                CreateWorldSign(parent, "ALL SAINTS CATHEDRAL", o + Vector3.up * 23f, Quaternion.Euler(0f, cbdYaw * Mathf.Rad2Deg, 0f), 5.0f);
                count++;
            }

            // 3) UNIVERSITY OF NAIROBI TOWERS (Iconic Sculptural White Tower on University Way!)
            Vector2 uonXZ = NairobiHubLayoutData.FromBackboneUV(+335f, +120f);
            if (layout.MinRoadClearance(uonXZ, true) >= 12f)
            {
                Vector3 o = new Vector3(uonXZ.x, layout.SampleTerrainHeight(uonXZ.x, uonXZ.y), uonXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, cbdYaw, new Vector3(0f, 4f, 0f), new Vector3(38f, 8f, 26f));
                // Iconic tapered white-and-blue glass University of Nairobi Tower (22 floors!)
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(0f, 42f, 0f), new Vector3(22f, 74f, 16f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassBlue,    o, cbdYaw, new Vector3(0f, 42f, 0f), new Vector3(16f, 70f, 17.2f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassGlow,    o, cbdYaw, new Vector3(0f, 80.5f, 0f), new Vector3(18f, 3.2f, 14f));
                CreateWorldSign(parent, "UNIVERSITY OF NAIROBI TOWERS", o + Vector3.up * 84f, Quaternion.Euler(0f, cbdYaw * Mathf.Rad2Deg, 0f), 5.8f);
                count++;
            }

            // 4) JAMIA MOSQUE (Iconic White Domes & Twin Minarets in Central CBD!)
            Vector2 jamXZ = NairobiHubLayoutData.FromBackboneUV(+135f, +180f);
            if (layout.MinRoadClearance(jamXZ, true) >= 9f)
            {
                Vector3 o = new Vector3(jamXZ.x, layout.SampleTerrainHeight(jamXZ.x, jamXZ.y), jamXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(0f, 7.5f, 0f), new Vector3(28f, 15f, 24f));
                // Iconic triple white domes + twin minarets
                KenyaArchitectureMeshBuilder.AddOrganicBushDome(arch.plasterCream, o, cbdYaw, new Vector3(0f, 15f, 0f), 6.2f, 5.6f);
                KenyaArchitectureMeshBuilder.AddOrganicBushDome(arch.plasterCream, o, cbdYaw, new Vector3(-8.5f, 15f, 0f), 3.6f, 3.4f);
                KenyaArchitectureMeshBuilder.AddOrganicBushDome(arch.plasterCream, o, cbdYaw, new Vector3(+8.5f, 15f, 0f), 3.6f, 3.4f);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterCream, o, cbdYaw, new Vector3(-12.5f, 15f, -10f), 1.4f, 18f, 10, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterCream, o, cbdYaw, new Vector3(+12.5f, 15f, -10f), 1.4f, 18f, 10, true);
                CreateWorldSign(parent, "JAMIA MOSQUE • NAIROBI CBD", o + Vector3.up * 24f, Quaternion.Euler(0f, cbdYaw * Mathf.Rad2Deg, 0f), 4.6f);
                count++;
            }

            // 5) HOLY FAMILY BASILICA (Iconic Modernist Cross-Crowned CBD Cathedral!)
            Vector2 hfbXZ = NairobiHubLayoutData.FromBackboneUV(-22f, +180f);
            if (layout.MinRoadClearance(hfbXZ, true) >= 9f)
            {
                Vector3 o = new Vector3(hfbXZ.x, layout.SampleTerrainHeight(hfbXZ.x, hfbXZ.y), hfbXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, cbdYaw, new Vector3(0f, 10f, 0f), new Vector3(22f, 20f, 26f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassBlue, o, cbdYaw, new Vector3(0f, 11f, -13.2f), new Vector3(14f, 16f, 0.4f));
                // Iconic soaring white cross monument atop the Basilica roof!
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(0f, 27f, -10f), new Vector3(1.2f, 14f, 1.2f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(0f, 29.5f, -10f), new Vector3(7.5f, 1.2f, 1.2f));
                CreateWorldSign(parent, "HOLY FAMILY BASILICA", o + Vector3.up * 22.5f, Quaternion.Euler(0f, cbdYaw * Mathf.Rad2Deg, 0f), 4.4f);
                count++;
            }

            // 6) NAIROBI NATIONAL MUSEUM (Museum Hill Cultural Hub overlooking Waiyaki Way!)
            Vector2 musXZ = NairobiHubLayoutData.FromBackboneUV(+585f, +195f);
            if (layout.MinRoadClearance(musXZ, true) < 12f)
                musXZ = NairobiHubLayoutData.FromBackboneUV(+640f, +230f);
            if (layout.MinRoadClearance(musXZ, true) >= 12f)
            {
                Vector3 o = new Vector3(musXZ.x, layout.SampleTerrainHeight(musXZ.x, musXZ.y), musXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm,  o, cbdYaw, new Vector3(0f, 5.5f, 0f), new Vector3(44f, 11f, 24f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterTerra, o, cbdYaw, new Vector3(0f, 11.4f, 0f), new Vector3(46f, 1.2f, 26f));
                KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterCream, o, cbdYaw, new Vector3(0f, 0.5f, -14f), 9.5f, 12.5f, 14, true);
                CreateWorldSign(parent, "NAIROBI NATIONAL MUSEUM\n<size=60%>MUSEUM HILL HERITAGE</size>", o + Vector3.up * 15.5f, Quaternion.Euler(0f, cbdYaw * Mathf.Rad2Deg, 0f), 5.2f);
                count++;
            }

            return count;
        }

        // =====================================================================
        // 3. TWO ICONIC REAL NAIROBI GOLF CLUBS (Royal Nairobi & Muthaiga!)
        // =====================================================================
        private static int BuildNairobiGolfClubs(
            Transform parent, NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch,
            KenyaArchitectureMeshBuilder.Bucket golfTurf, KenyaArchitectureMeshBuilder.Bucket sandBunker,
            KenyaRealWorldAssetBank bank, NairobiLivingPropsController liveCtrl, Material fallback)
        {
            (string name, Vector2 center, float yawDeg)[] clubs =
            {
                ("ROYAL NAIROBI GOLF CLUB", new Vector2(-505f, -355f), 25f), // Right between Upper Hill, Ngong Rd & Kilimani!
                ("MUTHAIGA GOLF CLUB",      new Vector2(465f, 1340f),  15f)  // Right beside Muthaiga & Karura Forest!
            };

            int built = 0;
            for (int i = 0; i < clubs.Length; i++)
            {
                var cl = clubs[i];
                float yaw = cl.yawDeg * Mathf.Deg2Rad;
                float y = layout.SampleTerrainHeight(cl.center.x, cl.center.y);
                Vector3 o = new Vector3(cl.center.x, y, cl.center.y);

                // Lush wide manicured emerald golf fairway & putting greens (+0.08 m flush!)
                AddRotatedQuad(golfTurf, cl.center, y + 0.08f, 88f, 62f, yaw, 4f);

                // 3 Crisp white-sand golf bunkers + red hole flagsticks on greens!
                Vector2[] bunkers = { new Vector2(-36f, -18f), new Vector2(+24f, +14f), new Vector2(+42f, -22f) };
                for (int b = 0; b < bunkers.Length; b++)
                {
                    float c = Mathf.Cos(yaw), s = Mathf.Sin(yaw);
                    Vector2 bp = new Vector2(cl.center.x + bunkers[b].x * c + bunkers[b].y * s, cl.center.y - bunkers[b].x * s + bunkers[b].y * c);
                    AddRotatedQuad(sandBunker, bp, y + 0.12f, 8.5f, 5.5f, yaw + b * 0.5f, 1f);
                    // Putting green flag pole + crimson golf flag
                    Vector3 fp = new Vector3(bp.x + 10f, y + 0.10f, bp.y + 6f);
                    KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, fp, 0f, Vector3.zero, 0.06f, 2.8f, 5, true);
                    KenyaArchitectureMeshBuilder.AddBox(arch.sigRed, fp, 0f, new Vector3(0.45f, 2.55f, 0f), new Vector3(0.85f, 0.45f, 0.05f));
                }

                // Classic White Colonial Nairobi Golf Clubhouse with terracotta tiled roof & shaded verandah!
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, yaw, new Vector3(-52f, 3.2f, +36f), new Vector3(32f, 6.4f, 16f));
                KenyaArchitectureMeshBuilder.AddPitchedRoof(arch.roofTileRed, o, yaw, new Vector3(-52f, 6.4f, +36f), 34f, 18f, 3.8f, hipped: true);
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, o, yaw, new Vector3(-52f, 0.3f, +26f), new Vector3(32f, 0.6f, 6f));

                CreateWorldSign(parent, cl.name + "\n<size=58%>18-HOLE CHAMPIONSHIP COURSE</size>", o + new Vector3(0f, 8.5f, 0f), Quaternion.Euler(0f, cl.yawDeg, 0f), 6.2f);
                built++;
            }
            return built;
        }

        // =====================================================================
        // 4. THREE AUTHENTIC CHILDREN'S PLAYGROUNDS (Uhuru Park, Central Park, Kilimani!)
        // =====================================================================
        private static int BuildNairobiChildrensPlaygrounds(
            Transform parent, NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch,
            KenyaArchitectureMeshBuilder.Bucket turf, KenyaRealWorldAssetBank bank,
            NairobiLivingPropsController liveCtrl, Material fallback)
        {
            (string title, Vector2 xz, float yawDeg)[] parks =
            {
                ("UHURU PARK KIDS PLAYGROUND",  NairobiHubLayoutData.FromBackboneUV(-45f,  -135f), 315f), // Authentic Uhuru Park lawn south of Kenyatta Ave!
                ("CENTRAL PARK KIDS PLAYGROUND",NairobiHubLayoutData.FromBackboneUV(+215f, -125f), 315f), // Authentic Central Park lawn north of Kenyatta Ave!
                ("KILIMANI COMMUNITY KIDS PARK",new Vector2(-695f, -265f), 0f)                            // Kilimani residential family park!
            };

            int built = 0;
            for (int i = 0; i < parks.Length; i++)
            {
                var pk = parks[i];
                if (layout.MinRoadClearance(pk.xz, true) < 12f) continue;
                float y = layout.SampleTerrainHeight(pk.xz.x, pk.xz.y);
                float yaw = pk.yawDeg * Mathf.Deg2Rad;
                Vector3 o = new Vector3(pk.xz.x, y, pk.xz.y);

                // Safe fenced playground turf pad (32 m x 24 m)
                AddRotatedQuad(turf, pk.xz, y + 0.08f, 16f, 12f, yaw, 2f);
                // Timber perimeter fence posts
                for (float fx = -15f; fx <= 15f; fx += 5f)
                {
                    KenyaArchitectureMeshBuilder.AddBox(arch.plasterTerra, o, yaw, new Vector3(fx, 0.65f, -11.5f), new Vector3(0.2f, 1.3f, 0.2f));
                    KenyaArchitectureMeshBuilder.AddBox(arch.plasterTerra, o, yaw, new Vector3(fx, 0.65f, +11.5f), new Vector3(0.2f, 1.3f, 0.2f));
                }

                // 1) Twin Swing Set Frame (A-frame steel + hanging swing seats!)
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, o, yaw, new Vector3(-8f, 0f, -3f), 0.10f, 3.6f, 6, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, o, yaw, new Vector3(-2f, 0f, -3f), 0.10f, 3.6f, 6, true);
                KenyaArchitectureMeshBuilder.AddBox(arch.sigRed,         o, yaw, new Vector3(-5f, 3.55f, -3f), new Vector3(6.4f, 0.18f, 0.18f));
                KenyaArchitectureMeshBuilder.AddBox(arch.accentYellow,   o, yaw, new Vector3(-6.4f, 1.0f, -3f), new Vector3(0.75f, 0.10f, 0.42f));
                KenyaArchitectureMeshBuilder.AddBox(arch.accentYellow,   o, yaw, new Vector3(-3.6f, 1.0f, -3f), new Vector3(0.75f, 0.10f, 0.42f));

                // 2) Colorful Kids Climbing Fort & Slide Tower!
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterTerra, o, yaw, new Vector3(+6f, 1.6f, +2f), new Vector3(3.8f, 3.2f, 3.8f));
                KenyaArchitectureMeshBuilder.AddPitchedRoof(arch.sigRed, o, yaw, new Vector3(+6f, 3.2f, +2f), 4.4f, 4.4f, 1.6f, hipped: true);
                // Sloped bright yellow children's slide chute!
                KenyaArchitectureMeshBuilder.AddBox(arch.accentYellow, o, yaw, new Vector3(+6f, 1.3f, -2.5f), new Vector3(1.2f, 0.18f, 5.2f));

                // 3) Seesaws & Merry-Go-Round Carousel!
                KenyaArchitectureMeshBuilder.AddCylinder(arch.sigGreen, o, yaw, new Vector3(-5f, 0.1f, +5.5f), 2.2f, 0.35f, 12, true);
                KenyaArchitectureMeshBuilder.AddBox(arch.accentYellow,  o, yaw, new Vector3(+2f, 0.72f, -6.5f), new Vector3(4.5f, 0.14f, 0.42f));
                KenyaArchitectureMeshBuilder.AddBox(arch.steelPole,     o, yaw, new Vector3(+2f, 0.36f, -6.5f), new Vector3(0.32f, 0.72f, 0.32f));

                // Shaded parent timber benches around the playground edge!
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterTerra, o, yaw, new Vector3(-12f, 0.55f, 0f), new Vector3(0.7f, 0.12f, 3.2f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterTerra, o, yaw, new Vector3(+12f, 0.55f, 0f), new Vector3(0.7f, 0.12f, 3.2f));

                CreateWorldSign(parent, pk.title, o + Vector3.up * 5.6f, Quaternion.Euler(0f, pk.yawDeg, 0f), 3.8f);
                built++;
            }
            return built;
        }

        // =====================================================================
        // 5. BOTH NAIROBI AIRPORTS UPGRADED (JKIA RUNWAY 06/24 + WILSON AIRPORT!)
        // =====================================================================
        private static int BuildNairobiAirportsDetail(
            NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch,
            KenyaArchitectureMeshBuilder.Bucket tarmac, KenyaArchitectureMeshBuilder.Bucket whitePaint)
        {
            // A) JOMO KENYATTA INTERNATIONAL AIRPORT (JKIA — Sector 2 SE behind Terminal 1A!)
            Vector2 jkiaRunwayCenter = NairobiHubLayoutData.FromBackboneUV(-1940f, -265f);
            float jkiaYaw = Mathf.Atan2(NairobiHubLayoutData.DirNW.x, NairobiHubLayoutData.DirNW.y);
            float yJ = layout.SampleRoadElevationAt(jkiaRunwayCenter.x, jkiaRunwayCenter.y);

            // 360 m x 36 m international dark-asphalt runway + parallel taxiway apron!
            AddRotatedQuad(tarmac, jkiaRunwayCenter, yJ, 18f, 180f, jkiaYaw, 8f);
            Vector2 jkiaApron = NairobiHubLayoutData.FromBackboneUV(-1940f, -185f);
            AddRotatedQuad(tarmac, jkiaApron, yJ, 42f, 110f, jkiaYaw, 6f);

            // Crisp white runway centerline dashes & threshold piano keys (06 / 24)!
            for (float d = -155f; d <= 155f; d += 22f)
            {
                Vector2 pt = NairobiHubLayoutData.FromBackboneUV(-1940f + d, -265f);
                AddRotatedQuad(whitePaint, pt, yJ + 0.03f, 0.55f, 6.5f, jkiaYaw, 1f);
            }
            for (int end = -1; end <= 1; end += 2)
            {
                for (float k = -13f; k <= 13f; k += 4.2f)
                {
                    Vector2 kp = NairobiHubLayoutData.FromBackboneUV(-1940f + end * 166f, -265f + k);
                    AddRotatedQuad(whitePaint, kp, yJ + 0.03f, 1.1f, 9.5f, jkiaYaw, 1f);
                }
            }

            // 3 Large Parked Kenyan Commercial Jetliners (Horizontal Boeing 787 / KQ Livery!) at JKIA Terminal 1A Gates!
            for (int p = 0; p < 3; p++)
            {
                Vector2 planeXZ = NairobiHubLayoutData.FromBackboneUV(-1875f - p * 62f, -172f);
                Vector3 po = new Vector3(planeXZ.x, yJ, planeXZ.y);
                float pYaw = jkiaYaw + Mathf.PI * 0.5f;
                // Sleek horizontal fuselage + tapered nose cone + dark cockpit windshield + KQ crimson livery cheatline!
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, po, pYaw, new Vector3(0f, 4.3f, 0f), new Vector3(4.6f, 4.5f, 34f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, po, pYaw, new Vector3(0f, 3.8f, +19.2f), new Vector3(3.2f, 3.1f, 5.2f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassDark,    po, pYaw, new Vector3(0f, 4.9f, +18.0f), new Vector3(3.4f, 0.95f, 2.2f));
                KenyaArchitectureMeshBuilder.AddBox(arch.roofTileRed,  po, pYaw, new Vector3(0f, 4.35f, -2f), new Vector3(4.8f, 0.72f, 29f));
                // Wide swept-look main wings + tailplane + iconic tall crimson Kenya Airways vertical tailfin!
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, po, pYaw, new Vector3(0f, 3.6f, +1.5f), new Vector3(38f, 0.65f, 5.6f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, po, pYaw, new Vector3(0f, 4.5f, -14.8f), new Vector3(13.5f, 0.45f, 3.0f));
                KenyaArchitectureMeshBuilder.AddBox(arch.roofTileRed,  po, pYaw, new Vector3(0f, 8.8f, -14.6f), new Vector3(0.60f, 7.6f, 5.0f));
                // Horizontal twin underwing turbofan jet engine nacelles + vertical nose & main landing gear struts!
                KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal,    po, pYaw, new Vector3(-8.2f, 2.35f, +2.6f), new Vector3(2.2f, 2.2f, 4.8f));
                KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal,    po, pYaw, new Vector3(+8.2f, 2.35f, +2.6f), new Vector3(2.2f, 2.2f, 4.8f));
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, po, pYaw, new Vector3(0f, 0f, +14f), 0.25f, 2.4f, 6, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, po, pYaw, new Vector3(-3.8f, 0f, -1f), 0.28f, 2.4f, 6, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, po, pYaw, new Vector3(+3.8f, 0f, -1f), 0.28f, 2.4f, 6, true);
            }

            // B) WILSON AIRPORT SAFARI HUB (Expanded Runway 07/25 Markings + Twin Aviation Hangars + 2 Safari Planes!)
            Vector2 wilRunway = new Vector2(-345f, -1215f);
            float wilYaw = 0.20f;
            float yW = layout.SampleRoadElevationAt(wilRunway.x, wilRunway.y);
            AddRotatedQuad(tarmac, wilRunway, yW, 110f, 12f, wilYaw, 6f);
            for (float rx = -92f; rx <= 92f; rx += 18f)
            {
                float c = Mathf.Cos(wilYaw), s = Mathf.Sin(wilYaw);
                AddRotatedQuad(whitePaint, new Vector2(wilRunway.x + rx * c, wilRunway.y - rx * s), yW + 0.03f, 5.5f, 0.42f, wilYaw, 1f);
            }
            // Twin curved steel Safari Aviation Hangars + 2 Parked Cessna Safari Turboprops beside Wilson Terminal!
            Vector3 wilO = new Vector3(-395f, yW, -1170f);
            for (int h = 0; h < 2; h++)
            {
                KenyaArchitectureMeshBuilder.AddBox(arch.roofMabati, wilO, wilYaw, new Vector3(h * 26f, 4.2f, 0f), new Vector3(20f, 8.4f, 18f));
                KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal,  wilO, wilYaw, new Vector3(h * 26f, 3.6f, -9.1f), new Vector3(16f, 7.0f, 0.3f));
                // Parked safari Cessna Caravan aircraft on tarmac apron in front of each hangar!
                float px = h * 26f;
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, wilO, wilYaw, new Vector3(px, 2.1f, -18f), new Vector3(1.8f, 1.8f, 11.5f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, wilO, wilYaw, new Vector3(px, 2.95f, -17.5f), new Vector3(14.5f, 0.30f, 2.0f));
                KenyaArchitectureMeshBuilder.AddBox(arch.accentYellow, wilO, wilYaw, new Vector3(px, 3.6f, -23.0f), new Vector3(0.28f, 2.4f, 1.8f));
            }

            return 2;
        }

        // =====================================================================
        // 6. SEVEN BRANDED KENYAN SUPERMARKETS (NAIVAS, QUICKMART, CARREFOUR!)
        // =====================================================================
        private static int BuildKenyanSupermarkets(
            Transform parent, NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch,
            KenyaArchitectureMeshBuilder.Bucket tarmac, KenyaRealWorldAssetBank bank,
            NairobiLivingPropsController liveCtrl, Material fallback)
        {
            (string brand, string loc, Vector2 xz, float yawDeg, Color col)[] markets =
            {
                ("NAIVAS SUPERMARKET",   "CBD • MOI AVENUE",      NairobiHubLayoutData.FromBackboneUV(+155f, +265f), 315f, new Color(0.92f, 0.40f, 0.04f)),
                ("NAIVAS SUPERMARKET",   "WESTLANDS SQUARE",      NairobiHubLayoutData.FromBackboneUV(+1105f, +145f),135f, new Color(0.92f, 0.40f, 0.04f)),
                ("NAIVAS SUPERMARKET",   "KILIMANI • PRESTIGE",   new Vector2(-720f, -125f),                         180f, new Color(0.92f, 0.40f, 0.04f)),
                ("QUICKMART FRESH",      "THIKA RD • ROYSAMBU",   new Vector2(1195f, 1345f),                         45f,  new Color(0.84f, 0.10f, 0.10f)),
                ("QUICKMART FRESH",      "BURUBURU • EASTLEIGH",  new Vector2(1185f, 365f),                          180f, new Color(0.84f, 0.10f, 0.10f)),
                ("CARREFOUR HYPERMARKET","GIGIRI • VILLAGE MKT",  new Vector2(-145f, 1300f),                         90f,  new Color(0.08f, 0.30f, 0.76f)),
                ("CARREFOUR HYPERMARKET","NGONG RD • JUNCTION",   new Vector2(-955f, -850f),                         315f, new Color(0.08f, 0.30f, 0.76f))
            };

            int built = 0;
            for (int i = 0; i < markets.Length; i++)
            {
                var mk = markets[i];
                if (layout.MinRoadClearance(mk.xz, true) < 13f) continue;
                float y = layout.SampleTerrainHeight(mk.xz.x, mk.xz.y);
                float yaw = mk.yawDeg * Mathf.Deg2Rad;
                Vector3 o = new Vector3(mk.xz.x, y, mk.xz.y);

                // Wide customer tarmac parking apron + modern Kenyan supermarket box with glass entrance!
                AddRotatedQuad(tarmac, mk.xz, y + 0.06f, 20f, 18f, yaw, 4f);
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, yaw, new Vector3(0f, 4.2f, +6f), new Vector3(32f, 8.4f, 16f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassBlue,    o, yaw, new Vector3(0f, 2.8f, -2.1f), new Vector3(18f, 5.2f, 0.4f));
                KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal,    o, yaw, new Vector3(0f, 6.2f, -2.4f), new Vector3(32.8f, 1.8f, 0.5f));

                // Vivid branded Kenyan Supermarket Fascia Panel (persisted via liveCtrl.brandBoards!)
                var fascia = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fascia.name = $"Supermarket_{mk.brand.Replace(" ", "_")}_{i}";
                fascia.transform.SetParent(parent, false);
                fascia.transform.position = o + Quaternion.Euler(0f, mk.yawDeg, 0f) * new Vector3(0f, 7.3f, -2.5f);
                fascia.transform.rotation = Quaternion.Euler(0f, mk.yawDeg, 0f);
                fascia.transform.localScale = new Vector3(24f, 2.2f, 0.25f);
                Object.DestroyImmediate(fascia.GetComponent<Collider>());
                var mr = fascia.GetComponent<Renderer>();
                mr.sharedMaterial = bank?.matWhiteLine ?? fallback;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                liveCtrl?.brandBoards.Add(new NairobiLivingPropsController.BrandBoardEntry { board = mr, color = mk.col });

                CreateWorldSign(parent, $"{mk.brand}\n<size=56%>{mk.loc}</size>",
                    o + Quaternion.Euler(0f, mk.yawDeg, 0f) * new Vector3(0f, 7.3f, -2.72f),
                    Quaternion.Euler(0f, mk.yawDeg, 0f), 4.2f);
                built++;
            }
            return built;
        }

        // =====================================================================
        // 7. DENSE REAL-CITY STREET-FRONTAGE INFILL + KENYAN ROOFTOP WATER TANKS!
        // =====================================================================
        private static int BuildDenseRealCityInfill(
            NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch, System.Random rng)
        {
            int count = 0;
            // Walk along ALL urban CityBoulevard & Superhighway splines (excluding park/forest/elevated!)
            // and pack crisp real-Nairobi street-frontage buildings + compound walls + rooftop Kentank water tanks
            // along both sides at 24..34 m setback so every avenue feels like a REAL packed African city!
            for (int r = 0; r < layout.roads.Count; r++)
            {
                var rd = layout.roads[r];
                if (rd.kind == NairobiRoadKind.ExpresswayViaduct || rd.kind == NairobiRoadKind.ExpresswayRamp ||
                    rd.kind == NairobiRoadKind.OffRoadTrack || rd.kind == NairobiRoadKind.FlyoverDeck)
                    continue;
                if (rd.name.Contains("Southern Bypass") || rd.name.Contains("Limuru / Red Hill"))
                    continue; // Keep Nairobi Park & Karura Forest natural edges scenic!

                float step = rd.primarySector == NairobiSectorId.CbdHub ? 28f : 44f;
                float accum = step * 0.5f;

                for (int s = 2; s < rd.samples.Count - 2; s++)
                {
                    var prev = rd.samples[s - 1];
                    var cur = rd.samples[s];
                    if (cur.isElevated) continue;
                    accum += Vector3.Distance(prev.position, cur.position);
                    if (accum < step) continue;
                    accum = 0f;

                    Vector3 fwd = new Vector3(cur.tangent.x, 0f, cur.tangent.z);
                    if (fwd.sqrMagnitude < 0.001f) continue;
                    fwd.Normalize();
                    Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                    float yaw = Mathf.Atan2(fwd.x, fwd.z);

                    for (int side = -1; side <= 1; side += 2)
                    {
                        float w = 13f + (float)rng.NextDouble() * 8f;
                        float d = 12f + (float)rng.NextDouble() * 7f;
                        float setback = rd.halfWidth + d * 0.5f + 10.5f;
                        Vector2 cand = new Vector2(cur.position.x + right.x * side * setback, cur.position.z + right.z * side * setback);

                        // Never encroach into roads, roundabouts, toll plazas, terminals, parks, golf clubs, rivers, dam or Gikomba Market!
                        if (!layout.CanPlaceStructure(cand, w * 0.52f, d * 0.52f, yaw, 9.2f, avoidParks: true)) continue;
                        if (NairobiHubLayoutData.SampleWaterCarveDepth(cand.x, cand.y) > 0.20f) continue;
                        if (NairobiHubLayoutData.IsInsideRealBusStationYard(cand)) continue;
                        if (Vector2.Distance(cand, new Vector2(-595f, -1245f)) < 145f) continue; // Keep Nairobi Dam open!
                        if (Vector2.Distance(cand, new Vector2(465f, 275f)) < 88f) continue;     // Keep Gikomba Market open!
                        if (Vector2.Distance(cand, new Vector2(-505f, -355f)) < 105f) continue;  // Keep Royal Golf Club open!
                        if (Vector2.Distance(cand, new Vector2(465f, 1340f)) < 105f) continue;   // Keep Muthaiga Golf Club open!
                        if (Vector2.Distance(cand, new Vector2(-345f, -1200f)) < 130f) continue; // Keep Wilson Runway open!
                        if (Vector2.Distance(cand, NairobiHubLayoutData.FromBackboneUV(-1940f, -240f)) < 185f) continue; // Keep JKIA Runway open!

                        float y = layout.SampleTerrainHeight(cand.x, cand.y);
                        Vector3 o = new Vector3(cand.x, y, cand.y);
                        float bYaw = yaw + (side > 0 ? Mathf.PI * 0.5f : -Mathf.PI * 0.5f);

                        int floors;
                        bool isApartmentRoof = false;
                        if (rd.primarySector == NairobiSectorId.CbdHub || rd.name.Contains("Westlands"))
                        {
                            floors = 6 + rng.Next(10);
                            if (rng.Next(2) == 0) arch.AddNairobiCbdTower(o, bYaw, w, d, floors, rng.Next(5), rng);
                            else arch.AddKenyanCommercialMixedUse(o, bYaw, w, d, Mathf.Min(floors, 8), rng);
                        }
                        else if (rd.name.Contains("Eastleigh") || rd.name.Contains("Kilimani") || rd.name.Contains("Thika"))
                        {
                            floors = 5 + rng.Next(6);
                            arch.AddNairobiApartmentBlock(o, bYaw, w, d, floors, rng);
                            isApartmentRoof = true;
                        }
                        else
                        {
                            floors = 3 + rng.Next(4);
                            if (rng.Next(3) == 0) arch.AddKenyanRoadsideDukaRow(o, bYaw, w, d * 0.72f, rng);
                            else
                            {
                                arch.AddNairobiApartmentBlock(o, bYaw, w, d, floors, rng);
                                isApartmentRoof = true;
                            }
                        }

                        // Authentic Nairobi rooftop black Kentank tank ONLY on matched flat apartment roofs (ZERO floating tanks!)
                        if (isApartmentRoof)
                        {
                            float roofY = floors * 3.10f + 0.25f;
                            KenyaArchitectureMeshBuilder.AddCylinder(arch.darkMetal, o, bYaw, new Vector3(w * 0.22f, roofY, d * 0.18f), 1.15f, 2.2f, 8, true);
                        }
                        KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, o, bYaw, new Vector3(0f, 0.9f, -d * 0.5f - 1.4f), new Vector3(w + 2.4f, 1.8f, 0.32f));

                        count++;
                        if (count >= 420) return count;
                    }
                }
            }
            return count;
        }

        // =====================================================================
        // 8. DIVERSE MULTI-SPECIES NAIROBI TREES (NOT JACARANDA ONLY!)
        //    Palms, Yellow-Fever Acacias, Croton/Rainforest Canopy, Pines/Cypress + accent Jacarandas!
        // =====================================================================
        private static int BuildDiverseNairobiUrbanForest(
            Transform parent, NairobiHubLayoutData layout, KenyaRealWorldAssetBank bank, System.Random rng)
        {
            if (bank == null) return 0;
            var treeRoot = new GameObject("NairobiDiverseUrbanTrees").transform;
            treeRoot.SetParent(parent, false);

            GameObject[] pool = { bank.treePalm, bank.treeAcacia, bank.treeRainforest, bank.treePine, bank.treeJacaranda };
            int placed = 0;

            // A) Iconic Nairobi Palm & Fever-Acacia Avenues inside Uhuru Park, Royal Golf Club & Muthaiga Golf Club!
            Vector2[] parkHubs =
            {
                NairobiHubLayoutData.FromBackboneUV(+95f, -125f), // Uhuru Park
                new Vector2(-505f, -355f),                         // Royal Nairobi Golf Club
                new Vector2(465f, 1340f),                          // Muthaiga Golf Club
                new Vector2(-1150f, -120f),                        // Leafy Lavington
                new Vector2(-1150f, -1180f),                       // Leafy Karen
                new Vector2(-120f, 1220f),                         // Leafy Gigiri / Runda
                new Vector2(1050f, 340f),                          // Buruburu / Eastlands shade trees
                new Vector2(160f, -920f)                           // South C / Lang'ata acacias
            };

            for (int h = 0; h < parkHubs.Length; h++)
            {
                for (int k = 0; k < 22; k++)
                {
                    float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                    float rad = 28f + (float)rng.NextDouble() * 145f;
                    Vector2 p = parkHubs[h] + new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad);
                    if (layout.MinRoadClearance(p, true) < 12.5f) continue;

                    // Pick district-authentic Kenyan tree species (NOT Jacaranda only!):
                    // Palms & Acacias in Uhuru Park / South C; Pines/Rainforest in Karen/Lavington/Muthaiga/Gigiri!
                    int pickIdx;
                    if (h == 0) pickIdx = rng.Next(3) == 0 ? 0 : (rng.Next(2) == 0 ? 1 : 2);       // Palms, Acacias, Crotons
                    else if (h == 1 || h == 2) pickIdx = rng.Next(3) == 0 ? 3 : (rng.Next(2) == 0 ? 1 : 2); // Pines, Acacias, Crotons
                    else if (h == 3 || h == 4 || h == 5) pickIdx = rng.Next(4) == 0 ? 4 : (rng.Next(2) == 0 ? 2 : 3); // Rainforest, Pines + occasional Jacaranda
                    else pickIdx = rng.Next(3) == 0 ? 0 : 1;                                       // Palms & Acacias

                    var pf = pool[pickIdx] ?? bank.treeAcacia ?? bank.treeRainforest;
                    if (pf == null) continue;

                    float y = layout.SampleTerrainHeight(p.x, p.y);
                    var go = Object.Instantiate(pf, new Vector3(p.x, y, p.y), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), treeRoot);
                    go.name = $"NairobiTree_{h}_{k}";
                    go.transform.localScale = Vector3.one * (0.78f + (float)rng.NextDouble() * 0.48f);
                    foreach (var col in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    placed++;
                }
            }
            return placed;
        }

        private static bool FindNearestGroundStraightSample(NairobiHubLayoutData layout, Vector2 xz, out NairobiRoadSample bestSample, out NairobiRoadSpline bestRoad)
        {
            bestSample = default;
            bestRoad = null;
            float bestD = 120f;
            for (int r = 0; r < layout.roads.Count; r++)
            {
                var rd = layout.roads[r];
                if (rd.kind == NairobiRoadKind.ExpresswayViaduct || rd.kind == NairobiRoadKind.FlyoverDeck || rd.kind == NairobiRoadKind.ExpresswayRamp)
                    continue;
                for (int s = 5; s < rd.samples.Count - 5; s++)
                {
                    var smp = rd.samples[s];
                    if (smp.isElevated) continue;
                    float d = Vector2.Distance(xz, new Vector2(smp.position.x, smp.position.z));
                    if (d < bestD) { bestD = d; bestSample = smp; bestRoad = rd; }
                }
            }
            return bestRoad != null;
        }

        private static void AddRotatedQuad(KenyaArchitectureMeshBuilder.Bucket b, Vector2 center, float y, float halfW, float halfD, float yawRad, float uvTile)
        {
            float c = Mathf.Cos(yawRad), s = Mathf.Sin(yawRad);
            Vector3 P(float lx, float lz) => new Vector3(center.x + lx * c + lz * s, y, center.y - lx * s + lz * c);
            b.AddQuad(P(-halfW, -halfD), P(+halfW, -halfD), P(-halfW, +halfD), P(+halfW, +halfD),
                Vector2.zero, new Vector2(uvTile, 0f), new Vector2(0f, uvTile), new Vector2(uvTile, uvTile));
        }

        private static void AddDownwardRotatedQuad(KenyaArchitectureMeshBuilder.Bucket b, Vector2 center, float y, float halfW, float halfD, float yawRad, float uvTile)
        {
            float c = Mathf.Cos(yawRad), s = Mathf.Sin(yawRad);
            Vector3 P(float lx, float lz) => new Vector3(center.x + lx * c + lz * s, y, center.y - lx * s + lz * c);
            // Reverse horizontal winding so normal points strictly -Y (downward toward oncoming road traffic!)
            b.AddQuad(P(+halfW, -halfD), P(-halfW, -halfD), P(+halfW, +halfD), P(-halfW, +halfD),
                Vector2.zero, new Vector2(uvTile, 0f), new Vector2(0f, uvTile), new Vector2(uvTile, uvTile));
        }

        private static void CreateWorldSign(Transform parent, string text, Vector3 pos, Quaternion rot, float fontSize)
        {
            var go = new GameObject("RealCitySign");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.rectTransform.sizeDelta = new Vector2(26f, 4.5f);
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

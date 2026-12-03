using System.Collections.Generic;
using KenyaStreetSim.RealWorld;
using TMPro;
using UnityEngine;

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Ground-Truth Real Nairobi City Builder:
    /// Makes Nairobi genuinely recognizable on the ground to anyone who drives Nairobi every day:
    /// 1. 100% Paved Concrete/Cabro CBD Urban Floor + Tightly Packed Commercial Shopfront Blocks along
    ///    every narrow CBD business street (Kimathi, Koinange, Mama Ngina, Standard, Biashara, Muindi Mbingu, Luthuli, Ronald Ngala, Accra/River Rd)
    /// 2. 8 More Real Iconic Nairobi Skyscrapers & Civic Buildings (Kenya National Archives, Afya Centre,
    ///    Nation Centre, Kencom House & Hilton Tower, I&M Bank Tower, Teleposta Towers, Prism Tower, UAP Old Mutual)
    /// 3. Authentic Real Nairobi Bus Stations & Matatu Termini (Railways Bus Stop, OTC Bus Station,
    ///    ENA Coach Terminal, Kencom Bus Stage, Machakos Country Bus Station)
    /// 4. Authentic Real Nairobi Markets (Gikomba Market along Nairobi River, City Market, Wakulima/Marikiti, Toi Market)
    /// 5. Real Nairobi Rivers & Dams (Nairobi River, Mathare River, Ngong River, Nairobi Dam & Karura Lily Lake)
    /// 6. 8 Giant Animated Digital LED Screen TVs ("Big Screen TVs") + 14 Highway Advertisement Banners
    /// 7. 20 Authentic Kenyan Yellow Diamond Steep-Climb, Climbing-Lane, Corner & Roundabout Warning Signs!
    /// </summary>
    public static class NairobiAuthenticCityBuilder
    {
        public static string BuildGroundTruthNairobi(
            Transform worldRoot,
            NairobiHubLayoutData layout,
            KenyaRealWorldAssetBank bank,
            NairobiLivingPropsController liveCtrl,
            Material ledScreenMat,
            List<Mesh> outOwnedMeshes)
        {
            var fallback = bank?.matStationConcrete ?? new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            var rng = new System.Random(25407);
            var root = new GameObject("NairobiAuthenticGroundTruth").transform;
            root.SetParent(worldRoot, false);

            var arch = new KenyaArchitectureMeshBuilder();
            var waterRibbon = new KenyaArchitectureMeshBuilder.Bucket();
            var cbdGroundSlab = new KenyaArchitectureMeshBuilder.Bucket();
            var tarmacPads = new KenyaArchitectureMeshBuilder.Bucket();
            var whitePaint = new KenyaArchitectureMeshBuilder.Bucket();

            // 1) REAL NAIROBI RIVERS & DAMS (Nairobi River, Mathare River, Ngong River, Nairobi Dam & Karura Dam!)
            int riversDams = BuildNairobiRiversAndDams(root, layout, arch, waterRibbon);

            // 2) PAVED URBAN CBD GROUND SLAB + TIGHTLY PACKED REAL NAIROBI BUSINESS BLOCKS ALONG SMALL STREETS!
            int cbdShopBlocks = BuildPavedCbdAndSmallStreetBuildings(layout, arch, cbdGroundSlab, rng);

            // 3) EIGHT MORE UNMISTAKABLE REAL NAIROBI ICONIC BUILDINGS (Archives, Afya, Nation, Hilton, I&M, Teleposta, Prism, UAP!)
            int iconicBldgs = BuildIconicNairobiRealBuildings(root, layout, arch);

            // 4) AUTHENTIC REAL NAIROBI BUS STATIONS (Railways Bus Stop, OTC, ENA Coach, Kencom Stage, Machakos Country Bus!)
            int busStations = BuildRealNairobiBusStations(root, layout, arch, tarmacPads, whitePaint, bank, liveCtrl, fallback, rng);

            // 5) AUTHENTIC REAL NAIROBI MARKETS (Gikomba Market, City Market, Wakulima/Marikiti, Toi Market!)
            int markets = BuildRealNairobiMarkets(root, layout, arch, tarmacPads, bank, liveCtrl, fallback, rng);

            // 6) GIANT ANIMATED DIGITAL LED SCREEN TVs + HIGHWAY ADVERTISEMENT BANNERS!
            var ledCtrl = root.gameObject.AddComponent<NairobiLedBillboardController>();
            int ledScreens = BuildGiantLedScreensAndAdBanners(root, layout, arch, ledCtrl, liveCtrl, bank, ledScreenMat ?? fallback, fallback);

            // 7) KENYAN YELLOW DIAMOND STEEP-CLIMB, CLIMBING-LANE & CORNER WARNING SIGNS!
            int roadSigns = BuildKenyanClimbAndCornerSigns(root, layout, bank, fallback);

            // Emit all batched meshes into NairobiHub_AuthenticMeshes.asset cleanly!
            var meshRoot = new GameObject("AuthenticNairobiBatchedMeshes").transform;
            meshRoot.SetParent(root, false);
            arch.EmitAllMeshes(meshRoot, "AuthNbi", bank, outOwnedMeshes, fallback);
            EmitMesh(meshRoot, "AuthNbi_RiversAndDamsWater", waterRibbon, bank?.matWater ?? fallback, outOwnedMeshes, false);
            EmitMesh(meshRoot, "AuthNbi_CbdUrbanConcreteFloor", cbdGroundSlab, bank?.matCabroSidewalk ?? bank?.matStationConcrete ?? fallback, outOwnedMeshes, false);
            EmitMesh(meshRoot, "AuthNbi_BusStationTarmacPads", tarmacPads, bank?.matTarmac ?? fallback, outOwnedMeshes, true);
            EmitMesh(meshRoot, "AuthNbi_BusBayMarkings", whitePaint, bank?.matWhiteLine ?? fallback, outOwnedMeshes, false);

            return $"RiversDams={riversDams} | CbdShopBlocks={cbdShopBlocks} | IconicNbiBldgs={iconicBldgs} | RealBusStations={busStations} | RealMarkets={markets} | LedScreenTVs={ledScreens} | ClimbSigns={roadSigns}";
        }

        // =====================================================================
        // 1. REAL NAIROBI RIVERS & DAMS (Nairobi, Mathare, Ngong Rivers + Nairobi Dam + Karura Lake!)
        // =====================================================================
        private static int BuildNairobiRiversAndDams(
            Transform parent, NairobiHubLayoutData layout,
            KenyaArchitectureMeshBuilder arch, KenyaArchitectureMeshBuilder.Bucket water)
        {
            // A) Nairobi River: Chiromo/Westlands -> Museum Hill -> Globe -> Kirinyaga -> Gikomba -> Eastleigh -> Outering!
            EmitRiverRibbon(water, -1320f, +1940f, 22f, 21.0f, NairobiHubLayoutData.SampleNairobiRiverZ, waterDepthBelowBase: 0.95f);
            CreateWorldSign(parent, "NAIROBI RIVER", new Vector3(435f, NairobiHubLayoutData.SampleNairobiBaseElevation(435f, NairobiHubLayoutData.SampleNairobiRiverZ(435f)) + 3.8f, NairobiHubLayoutData.SampleNairobiRiverZ(435f)), Quaternion.Euler(0f, 180f, 0f), 4.6f);

            // B) Mathare River: Parklands -> Pangani North -> Muthaiga Valley -> Mathare -> Outering!
            EmitRiverRibbon(water, -200f, +1940f, 24f, 17.5f, NairobiHubLayoutData.SampleMathareRiverZ, waterDepthBelowBase: 0.95f);

            // C) Ngong River: Nairobi Dam -> South C -> Industrial Area -> Outering!
            EmitRiverRibbon(water, -880f, +1940f, 24f, 18.0f, NairobiHubLayoutData.SampleNgongRiverZ, waterDepthBelowBase: 0.95f);

            // D) NAIROBI DAM (Iconic wide reservoir beside Lang'ata Rd / Wilson Airport / Kibera!)
            Vector2 damC = new Vector2(-595f, -1245f);
            float damBaseY = NairobiHubLayoutData.SampleNairobiBaseElevation(damC.x, damC.y);
            float damWaterY = damBaseY - 0.95f;
            const int damSegs = 28;
            Vector3 dc = new Vector3(damC.x, damWaterY, damC.y);
            for (int i = 0; i < damSegs; i++)
            {
                float a0 = (i / (float)damSegs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)damSegs) * Mathf.PI * 2f;
                Vector3 p0 = dc + new Vector3(Mathf.Cos(a0) * 145f, 0f, Mathf.Sin(a0) * 92f);
                Vector3 p1 = dc + new Vector3(Mathf.Cos(a1) * 145f, 0f, Mathf.Sin(a1) * 92f);
                // Verified +Y upward winding
                water.AddTri(dc, p1, p0, new Vector2(0.5f, 0.5f), new Vector2(1f, 0f), Vector2.zero);
            }
            // Concrete Dam Retaining Embankment Wall & Spillway Gate on East outflow into Ngong River!
            Vector3 wallO = new Vector3(damC.x + 124f, damBaseY - 2.6f, damC.y);
            KenyaArchitectureMeshBuilder.AddBox(arch.viaductConc, wallO, 0.12f, new Vector3(0f, 1.9f, 0f), new Vector3(7.5f, 3.8f, 94f));
            KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal,   wallO, 0.12f, new Vector3(+3.9f, 1.2f, 0f), new Vector3(0.4f, 2.4f, 18f));
            KenyaArchitectureMeshBuilder.AddBox(arch.steelPole,   wallO, 0.12f, new Vector3(0f, 4.1f, 0f), new Vector3(0.18f, 0.9f, 92f));
            CreateWorldSign(parent, "NAIROBI DAM RESERVOIR\n<size=60%>LANG'ATA • NGONG RIVER BASIN</size>",
                new Vector3(damC.x, damBaseY + 7.5f, damC.y), Quaternion.Euler(0f, 180f, 0f), 6.2f);

            // E) KARURA FOREST LILY LAKE / DAM (Scenic Forest Pond at (-120, 1980)!)
            Vector2 karDam = new Vector2(-120f, 1980f);
            float karY = layout.SampleTerrainHeight(karDam.x, karDam.y) + 0.08f;
            AddRotatedQuad(water, karDam, karY, 46f, 28f, 0.25f, 3f);

            return 5;
        }

        private static void EmitRiverRibbon(
            KenyaArchitectureMeshBuilder.Bucket water, float xStart, float xEnd, float step,
            float halfW, System.Func<float, float> zFunc, float waterDepthBelowBase)
        {
            for (float x = xStart; x < xEnd; x += step)
            {
                float x0 = x;
                float x1 = Mathf.Min(xEnd, x + step);
                float z0 = zFunc(x0);
                float z1 = zFunc(x1);
                Vector2 dir = new Vector2(x1 - x0, z1 - z0).normalized;
                Vector2 right = new Vector2(dir.y, -dir.x);

                float y0 = NairobiHubLayoutData.SampleNairobiBaseElevation(x0, z0) - waterDepthBelowBase;
                float y1 = NairobiHubLayoutData.SampleNairobiBaseElevation(x1, z1) - waterDepthBelowBase;

                Vector3 aL = new Vector3(x0 - right.x * halfW, y0, z0 - right.y * halfW);
                Vector3 aR = new Vector3(x0 + right.x * halfW, y0, z0 + right.y * halfW);
                Vector3 bL = new Vector3(x1 - right.x * halfW, y1, z1 - right.y * halfW);
                Vector3 bR = new Vector3(x1 + right.x * halfW, y1, z1 + right.y * halfW);

                water.AddQuad(aL, aR, bL, bR, new Vector2(0f, x0 * 0.05f), new Vector2(2f, x0 * 0.05f), new Vector2(0f, x1 * 0.05f), new Vector2(2f, x1 * 0.05f));
            }
        }

        // =====================================================================
        // 2. PAVED CBD URBAN CONCRETE FLOOR + REAL NAIROBI COMMERCIAL ARCADES ON SMALL STREETS!
        // =====================================================================
        private static int BuildPavedCbdAndSmallStreetBuildings(
            NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch,
            KenyaArchitectureMeshBuilder.Bucket cbdSlab, System.Random rng)
        {
            // Cover the central CBD commercial grid (NE of Uhuru Hwy, u in [-390..+420], v in [+28..+410])
            // with authentic paved concrete/cabro city ground tiles so ZERO empty village grass appears between CBD blocks!
            float cbdYaw = Mathf.Atan2(NairobiHubLayoutData.DirNW.x, NairobiHubLayoutData.DirNW.y);
            for (float u = -380f; u <= 400f; u += 40f)
            {
                for (float v = 42f; v <= 395f; v += 40f)
                {
                    Vector2 c = NairobiHubLayoutData.FromBackboneUV(u, v);
                    if (NairobiHubLayoutData.SampleWaterCarveDepth(c.x, c.y) > 0.25f) continue;
                    // Sit strictly 2 cm below road asphalt so roads stay crisp and proud above block cabro!
                    float y = layout.SampleRoadElevationAt(c.x, c.y) - 0.045f;
                    AddRotatedQuad(cbdSlab, c, y, 20.5f, 20.5f, cbdYaw, 4f);
                }
            }

            // Tightly pack authentic real-Nairobi CBD commercial business buildings (4-11 stories with
            // recessed ground-floor Kenyan shopfront arcades, colorful shop fascias, recessed balconies & rooftop Kentanks)
            // directly lining Kimathi St, Koinange St, Mama Ngina, Standard, Biashara, Muindi Mbingu, Luthuli, Ronald Ngala & Accra/River Rd!
            int placed = 0;
            for (int r = 0; r < layout.roads.Count; r++)
            {
                var rd = layout.roads[r];
                if (rd.primarySector != NairobiSectorId.CbdHub || rd.IsElevatedKind || rd.isDualCarriagewayHalf) continue;
                bool isSmallCbdStreet = rd.halfWidth <= 6.2f;
                if (!isSmallCbdStreet) continue;

                float accum = 12f;
                for (int s = 1; s < rd.samples.Count - 1; s++)
                {
                    var prev = rd.samples[s - 1];
                    var cur = rd.samples[s];
                    if (cur.isElevated) continue;
                    accum += Vector3.Distance(prev.position, cur.position);
                    if (accum < 21f) continue;
                    accum = 0f;

                    Vector3 fwd = new Vector3(cur.tangent.x, 0f, cur.tangent.z);
                    if (fwd.sqrMagnitude < 0.001f) continue;
                    fwd.Normalize();
                    Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                    float yaw = Mathf.Atan2(fwd.x, fwd.z);

                    for (int side = -1; side <= 1; side += 2)
                    {
                        float w = 13.5f + (float)rng.NextDouble() * 5.0f;
                        float d = 11.5f + (float)rng.NextDouble() * 4.5f;
                        float setback = rd.halfWidth + d * 0.5f + 5.8f;
                        Vector2 cand = new Vector2(cur.position.x + right.x * side * setback, cur.position.z + right.z * side * setback);

                        if (!layout.CanPlaceStructure(cand, w * 0.48f, d * 0.48f, yaw, 4.8f, avoidParks: true)) continue;
                        if (NairobiHubLayoutData.SampleWaterCarveDepth(cand.x, cand.y) > 0.20f) continue;
                        if (NairobiHubLayoutData.IsInsideRealBusStationYard(cand)) continue;
                        if (Vector2.Distance(cand, new Vector2(465f, 275f)) < 85f) continue; // Keep Gikomba open!

                        float y = layout.SampleRoadElevationAt(cand.x, cand.y) - 0.04f;
                        Vector3 o = new Vector3(cand.x, y, cand.y);
                        float faceYaw = yaw + (side > 0 ? -Mathf.PI * 0.5f : Mathf.PI * 0.5f);
                        BuildNairobiCommercialArcadeBlock(arch, o, faceYaw, w, d, 4 + rng.Next(7), rng);
                        placed++;
                    }
                }
            }
            return placed;
        }

        /// <summary>
        /// Authentic Real Nairobi CBD Commercial Building:
        /// Ground-floor recessed covered arcade colonnade + colorful Kenyan shop fascias (M-Pesa, electronics,
        /// pharmacies, hotels) + upper concrete/plaster office floors with recessed glass bands + rooftop Kentank!
        /// </summary>
        private static void BuildNairobiCommercialArcadeBlock(
            KenyaArchitectureMeshBuilder arch, Vector3 o, float yaw, float w, float d, int floors, System.Random rng)
        {
            float totalH = floors * 3.5f;
            int pal = rng.Next(4);
            var facade = pal == 0 ? arch.plasterCream : (pal == 1 ? arch.plasterWarm : (pal == 2 ? arch.concrete : arch.plasterTerra));

            // 1) Ground-floor covered pedestrian arcade columns + recessed glass shopfronts + colorful Kenyan shop signs!
            KenyaArchitectureMeshBuilder.AddBox(arch.glassDark, o, yaw, new Vector3(0f, 2.0f, +0.9f), new Vector3(w - 1.2f, 3.8f, d - 1.8f));
            int cols = Mathf.Clamp(Mathf.RoundToInt(w / 3.6f), 3, 5);
            for (int c = 0; c < cols; c++)
            {
                float cx = Mathf.Lerp(-w * 0.46f, +w * 0.46f, c / (float)(cols - 1));
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, yaw, new Vector3(cx, 2.0f, -d * 0.47f), new Vector3(0.55f, 4.0f, 0.55f));
            }
            // Vivid Kenyan ground-floor commercial fascia strips (Safaricom green, Equity red, Naivas gold, Blue bank!)
            int shops = Mathf.Max(2, cols - 1);
            float sw = (w - 0.8f) / shops;
            for (int s = 0; s < shops; s++)
            {
                float sx = -w * 0.5f + 0.4f + (s + 0.5f) * sw;
                int b = (s + rng.Next(4)) % 4;
                var signBkt = b == 0 ? arch.canopyAccent : (b == 1 ? arch.sigRed : (b == 2 ? arch.accentYellow : arch.glassBlue));
                KenyaArchitectureMeshBuilder.AddBox(signBkt, o, yaw, new Vector3(sx, 3.75f, -d * 0.49f), new Vector3(sw - 0.3f, 0.78f, 0.22f));
            }

            // 2) Upper multi-story commercial office/apartment shaft with crisp concrete floor spandrel bands & tinted windows
            float upperH = totalH - 4.0f;
            KenyaArchitectureMeshBuilder.AddBox(facade, o, yaw, new Vector3(0f, 4.0f + upperH * 0.5f, 0f), new Vector3(w, upperH, d));
            for (int f = 1; f < floors; f++)
            {
                float fy = 4.0f + (f - 0.5f) * 3.5f;
                KenyaArchitectureMeshBuilder.AddBox(f % 3 == 0 ? arch.glassBlue : arch.glassDark, o, yaw, new Vector3(0f, fy, -d * 0.505f), new Vector3(w * 0.86f, 1.65f, 0.16f));
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, yaw, new Vector3(0f, fy - 1.15f, -d * 0.52f), new Vector3(w + 0.3f, 0.34f, 0.35f));
            }

            // 3) Rooftop concrete parapet + iconic black rooftop Kentank water tank & rooftop telecom mast!
            KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, yaw, new Vector3(0f, totalH + 0.55f, 0f), new Vector3(w + 0.2f, 1.1f, d + 0.2f));
            KenyaArchitectureMeshBuilder.AddCylinder(arch.darkMetal, o, yaw, new Vector3(w * 0.24f, totalH + 0.4f, d * 0.18f), 1.05f, 2.2f, 8, true);
            if (rng.Next(3) == 0)
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, o, yaw, new Vector3(-w * 0.28f, totalH + 0.4f, -d * 0.20f), 0.12f, 5.5f, 5, true);
        }

        // =====================================================================
        // 3. EIGHT MORE UNMISTAKABLE REAL NAIROBI SKYSCRAPERS & LANDMARKS!
        // =====================================================================
        private static int BuildIconicNairobiRealBuildings(Transform parent, NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch)
        {
            int count = 0;
            float cbdYaw = Mathf.Atan2(NairobiHubLayoutData.DirNW.x, NairobiHubLayoutData.DirNW.y);

            // 1) KENYA NATIONAL ARCHIVES (Iconic Red-Sandstone Corner Colonial Landmark on Moi Ave / Tom Mboya!)
            Vector2 archXZ = NairobiHubLayoutData.FromBackboneUV(+22f, +252f);
            if (layout.MinRoadClearance(archXZ, true) >= 6f)
            {
                Vector3 o = new Vector3(archXZ.x, layout.SampleRoadElevationAt(archXZ.x, archXZ.y), archXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterTerra, o, cbdYaw, new Vector3(0f, 6.2f, 0f), new Vector3(26f, 12.4f, 22f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm,  o, cbdYaw, new Vector3(0f, 12.8f, 0f), new Vector3(27.2f, 1.4f, 23.2f));
                // Iconic rounded entrance pediment & colonial columns fronting Moi Ave!
                KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterCream, o, cbdYaw, new Vector3(-11f, 0f, -10f), 0.7f, 11.5f, 8, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterCream, o, cbdYaw, new Vector3(0f,   0f, -11.4f), 0.7f, 11.5f, 8, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterCream, o, cbdYaw, new Vector3(+11f, 0f, -10f), 0.7f, 11.5f, 8, true);
                CreateWorldSign(parent, "KENYA NATIONAL ARCHIVES\n<size=58%>MOI AVENUE • HERITAGE CENTRE</size>", o + Vector3.up * 15.8f, Quaternion.Euler(0f, cbdYaw * Mathf.Rad2Deg, 0f), 4.6f);
                count++;
            }

            // 2) AFYA CENTRE (Unmistakable Bright Emerald-Green Skyscraper on Tom Mboya St!)
            Vector2 afyaXZ = NairobiHubLayoutData.FromBackboneUV(-95f, +345f);
            if (layout.MinRoadClearance(afyaXZ, true) >= 6f)
            {
                Vector3 o = new Vector3(afyaXZ.x, layout.SampleRoadElevationAt(afyaXZ.x, afyaXZ.y), afyaXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.canopyAccent, o, cbdYaw, new Vector3(0f, 34f, 0f), new Vector3(22f, 68f, 20f));
                for (int fl = 1; fl <= 12; fl++)
                    KenyaArchitectureMeshBuilder.AddBox(arch.glassDark, o, cbdYaw, new Vector3(0f, 5f + fl * 5.0f, 0f), new Vector3(22.6f, 1.8f, 20.6f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(0f, 69f, 0f), new Vector3(16f, 3.2f, 14f));
                CreateWorldSign(parent, "AFYA CENTRE\n<size=58%>TOM MBOYA STREET</size>", o + Vector3.up * 73.5f, Quaternion.Euler(0f, cbdYaw * Mathf.Rad2Deg, 0f), 5.2f);
                count++;
            }

            // 3) NATION CENTRE (Iconic Twin Stepped Silver-and-Blue Towers on Kimathi Street!)
            Vector2 natXZ = NairobiHubLayoutData.FromBackboneUV(+102f, +182f);
            if (layout.MinRoadClearance(natXZ, true) >= 6f)
            {
                Vector3 o = new Vector3(natXZ.x, layout.SampleRoadElevationAt(natXZ.x, natXZ.y), natXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(0f, 6f, 0f), new Vector3(28f, 12f, 20f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassBlue,    o, cbdYaw, new Vector3(-7f, 44f, 0f), new Vector3(11.5f, 64f, 14f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassBlue,    o, cbdYaw, new Vector3(+7f, 44f, 0f), new Vector3(11.5f, 64f, 14f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(0f, 77f, 0f), new Vector3(24f, 2.2f, 15f));
                CreateWorldSign(parent, "NATION CENTRE\n<size=58%>KIMATHI STREET</size>", o + Vector3.up * 81f, Quaternion.Euler(0f, cbdYaw * Mathf.Rad2Deg, 0f), 5.2f);
                count++;
            }

            // 4) HILTON / KENCOM CYLINDRICAL LANDMARK TOWER (Moi Ave / City Hall Way!)
            Vector2 hilXZ = NairobiHubLayoutData.FromBackboneUV(-88f, +180f);
            if (layout.MinRoadClearance(hilXZ, true) >= 6f)
            {
                Vector3 o = new Vector3(hilXZ.x, layout.SampleRoadElevationAt(hilXZ.x, hilXZ.y), hilXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, cbdYaw, new Vector3(0f, 4.5f, 0f), new Vector3(26f, 9f, 22f));
                KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterCream, o, cbdYaw, new Vector3(0f, 9f, 0f), 10.5f, 54f, 16, true);
                for (int fl = 1; fl <= 10; fl++)
                    KenyaArchitectureMeshBuilder.AddCylinder(arch.glassDark, o, cbdYaw, new Vector3(0f, 10f + fl * 4.8f, 0f), 10.8f, 1.8f, 16, false);
                CreateWorldSign(parent, "HILTON / KENCOM PLAZA", o + Vector3.up * 66f, Quaternion.Euler(0f, cbdYaw * Mathf.Rad2Deg, 0f), 4.8f);
                count++;
            }

            // 5) I&M BANK TOWER (Sleek Blue-Silver Curved Corporate Tower on Kenyatta Ave!)
            Vector2 imXZ = NairobiHubLayoutData.FromBackboneUV(+32f, +116f);
            if (layout.MinRoadClearance(imXZ, true) >= 5.5f)
            {
                Vector3 o = new Vector3(imXZ.x, layout.SampleRoadElevationAt(imXZ.x, imXZ.y), imXZ.y);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.glassBlue, o, cbdYaw, new Vector3(0f, 0f, 0f), 10.2f, 82f, 14, true);
                for (int fl = 1; fl <= 13; fl++)
                    KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, o, cbdYaw, new Vector3(0f, fl * 6.0f, 0f), 10.5f, 0.55f, 14, false);
                CreateWorldSign(parent, "I&M BANK TOWER", o + Vector3.up * 85f, Quaternion.Euler(0f, cbdYaw * Mathf.Rad2Deg, 0f), 5.0f);
                count++;
            }

            // 6) TELEPOSTA TOWERS (Tall Iconic Terracotta-and-Glass Tower on Kenyatta Ave!)
            Vector2 telXZ = NairobiHubLayoutData.FromBackboneUV(+88f, +52f);
            if (layout.MinRoadClearance(telXZ, true) >= 6f)
            {
                Vector3 o = new Vector3(telXZ.x, layout.SampleRoadElevationAt(telXZ.x, telXZ.y), telXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, o, cbdYaw, new Vector3(0f, 48f, 0f), new Vector3(22f, 96f, 20f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassDark,   o, cbdYaw, new Vector3(0f, 48f, 0f), new Vector3(16f, 90f, 21f));
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, o, cbdYaw, new Vector3(0f, 96f, 0f), 0.35f, 20f, 6, true);
                CreateWorldSign(parent, "TELEPOSTA TOWERS", o + Vector3.up * 100f, Quaternion.Euler(0f, cbdYaw * Mathf.Rad2Deg, 0f), 5.2f);
                count++;
            }

            // 7) PRISM TOWER (Iconic Stacked Rotated Glass Cubes in Upper Hill!)
            Vector2 priXZ = NairobiHubLayoutData.FromBackboneUV(-80f, -315f);
            if (layout.MinRoadClearance(priXZ, true) >= 10f)
            {
                Vector3 o = new Vector3(priXZ.x, layout.SampleTerrainHeight(priXZ.x, priXZ.y), priXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, cbdYaw, new Vector3(0f, 6f, 0f), new Vector3(28f, 12f, 28f));
                for (int cube = 0; cube < 7; cube++)
                {
                    float cy = 12f + cube * 14f + 7f;
                    float rot = cbdYaw + (cube % 2 == 0 ? 0f : 0.42f);
                    KenyaArchitectureMeshBuilder.AddBox(cube % 2 == 0 ? arch.glassBlue : arch.glassDark, o, rot, new Vector3(0f, cy, 0f), new Vector3(18.5f, 13.4f, 18.5f));
                    KenyaArchitectureMeshBuilder.AddBox(arch.steelPole, o, rot, new Vector3(0f, cy + 6.7f, 0f), new Vector3(19.0f, 0.55f, 19.0f));
                }
                CreateWorldSign(parent, "PRISM TOWER • UPPER HILL", o + Vector3.up * 115f, Quaternion.Euler(0f, cbdYaw * Mathf.Rad2Deg, 0f), 5.8f);
                count++;
            }

            // 8) UAP OLD MUTUAL TOWER (33-Story Faceted Skyscraper in Upper Hill!)
            Vector2 uapXZ = NairobiHubLayoutData.FromBackboneUV(-255f, -340f);
            if (layout.MinRoadClearance(uapXZ, true) >= 10f)
            {
                Vector3 o = new Vector3(uapXZ.x, layout.SampleTerrainHeight(uapXZ.x, uapXZ.y), uapXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete,  o, cbdYaw, new Vector3(0f, 7f, 0f), new Vector3(34f, 14f, 26f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassBlue, o, cbdYaw, new Vector3(0f, 76f, 0f), new Vector3(26f, 124f, 20f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(-13.4f, 76f, 0f), new Vector3(2.2f, 126f, 21f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(+13.4f, 76f, 0f), new Vector3(2.2f, 126f, 21f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassGlow, o, cbdYaw, new Vector3(0f, 139f, 0f), new Vector3(24f, 2.8f, 18f));
                CreateWorldSign(parent, "UAP OLD MUTUAL TOWER", o + Vector3.up * 144f, Quaternion.Euler(0f, cbdYaw * Mathf.Rad2Deg, 0f), 6.0f);
                count++;
            }

            return count;
        }

        // =====================================================================
        // 4. REAL NAIROBI BUS STATIONS & TERMINI (Railways Bus Stop, OTC, ENA Coach, Kencom, Machakos!)
        // =====================================================================
        private static int BuildRealNairobiBusStations(
            Transform parent, NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch,
            KenyaArchitectureMeshBuilder.Bucket tarmac, KenyaArchitectureMeshBuilder.Bucket whitePaint,
            KenyaRealWorldAssetBank bank, NairobiLivingPropsController liveCtrl, Material fallback, System.Random rng)
        {
            (string title, string sub, Vector2 xz, float yawDeg, Color brandCol, int bays)[] stations =
            {
                ("RAILWAYS BUS STOP",            "ROUTES 111 NGONG • 125 RONGAI • 33 EMBAKASI • 46", NairobiHubLayoutData.FromBackboneUV(-225f, +145f), 315f, new Color(0.06f, 0.36f, 0.22f), 5),
                ("OTC BUS STATION",              "RACECOURSE RD • EASTLANDS & UPCOUNTRY MATATUS",     new Vector2(382f, 202f),                            45f,  new Color(0.14f, 0.28f, 0.54f), 4),
                ("ENA COACH TERMINAL",           "BOOKING OFFICE • PARCELS • NAIROBI - KISUMU - MSA", NairobiHubLayoutData.FromBackboneUV(-112f, +265f),  315f, new Color(0.92f, 0.38f, 0.04f), 4),
                ("KENCOM BUS STAGE",             "MOI AVENUE • CBD COMMUTER HUB",                     NairobiHubLayoutData.FromBackboneUV(-12f,  +180f),  315f, new Color(0.08f, 0.48f, 0.24f), 3),
                ("MACHAKOS COUNTRY BUS STATION", "UPCOUNTRY COACHES • MOMBASA • NAKURU • ELDORET",    new Vector2(390f, 245f),                            20f,  new Color(0.58f, 0.16f, 0.10f), 5)
            };

            int built = 0;
            for (int i = 0; i < stations.Length; i++)
            {
                var st = stations[i];
                float y = layout.SampleRoadElevationAt(st.xz.x, st.xz.y);
                float yaw = st.yawDeg * Mathf.Deg2Rad;
                Vector3 o = new Vector3(st.xz.x, y, st.xz.y);

                float padW = st.bays * 7.8f + 10f;
                float padD = 22f;
                AddRotatedQuad(tarmac, st.xz, y + 0.02f, padW * 0.5f, padD * 0.5f, yaw, 4f);

                // Booking office & passenger dispatch building along rear edge
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, yaw, new Vector3(0f, 2.4f, +padD * 0.35f), new Vector3(padW - 4f, 4.8f, 5.6f));
                KenyaArchitectureMeshBuilder.AddBox(arch.roofMabati,   o, yaw, new Vector3(0f, 5.1f, +padD * 0.32f), new Vector3(padW - 2f, 0.5f, 7.2f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassBlue,    o, yaw, new Vector3(0f, 2.0f, +padD * 0.35f - 2.9f), new Vector3(padW * 0.6f, 2.2f, 0.2f));

                // Long authentic Kenyan metallic passenger boarding sheds & concrete lane island dividers!
                for (int b = 0; b < st.bays; b++)
                {
                    float bx = Mathf.Lerp(-padW * 0.38f, +padW * 0.38f, st.bays == 1 ? 0.5f : b / (float)(st.bays - 1));
                    // Raised concrete bay lane divider island + galvanized steel shed canopy!
                    KenyaArchitectureMeshBuilder.AddBox(arch.concrete,   o, yaw, new Vector3(bx, 0.18f, -1.5f), new Vector3(1.1f, 0.36f, 11.5f));
                    KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, o, yaw, new Vector3(bx, 0.35f, -5.5f), 0.12f, 3.8f, 6, true);
                    KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, o, yaw, new Vector3(bx, 0.35f, +2.5f), 0.12f, 3.8f, 6, true);
                    KenyaArchitectureMeshBuilder.AddBox(arch.roofMabati, o, yaw, new Vector3(bx, 4.25f, -1.5f), new Vector3(2.8f, 0.22f, 11.2f));

                    // Crisp white painted parking bay guide line beside each island
                    float c = Mathf.Cos(yaw), s = Mathf.Sin(yaw);
                    Vector2 lineXZ = new Vector2(o.x + (bx + 2.6f) * c - 1.5f * s, o.z - (bx + 2.6f) * s - 1.5f * c);
                    AddRotatedQuad(whitePaint, lineXZ, y + 0.045f, 0.14f, 5.2f, yaw, 1f);
                }

                // Vivid branded terminal fascia signboard (e.g., Bright Orange ENA COACH / Railways / OTC!)
                var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
                board.name = $"BusStationSign_{i}";
                board.transform.SetParent(parent, false);
                board.transform.position = o + Quaternion.Euler(0f, st.yawDeg, 0f) * new Vector3(0f, 6.2f, +padD * 0.35f - 3.2f);
                board.transform.rotation = Quaternion.Euler(0f, st.yawDeg, 0f);
                board.transform.localScale = new Vector3(Mathf.Min(26f, padW - 3f), 2.5f, 0.28f);
                Object.DestroyImmediate(board.GetComponent<Collider>());
                var mr = board.GetComponent<Renderer>();
                mr.sharedMaterial = bank?.matWhiteLine ?? fallback;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                liveCtrl?.brandBoards.Add(new NairobiLivingPropsController.BrandBoardEntry { board = mr, color = st.brandCol });

                CreateWorldSign(parent, $"{st.title}\n<size=52%>{st.sub}</size>",
                    o + Quaternion.Euler(0f, st.yawDeg, 0f) * new Vector3(0f, 6.2f, +padD * 0.35f - 3.42f),
                    Quaternion.Euler(0f, st.yawDeg, 0f), 4.6f);

                // Spawn waiting passengers cleanly under the metallic bus stop canopies!
                if (bank?.peoplePrefabs != null && bank.peoplePrefabs.Length > 0)
                {
                    for (int p = 0; p < 5; p++)
                    {
                        var pf = bank.peoplePrefabs[rng.Next(bank.peoplePrefabs.Length)];
                        if (pf == null) continue;
                        float px = Mathf.Lerp(-padW * 0.32f, +padW * 0.32f, p / 4f);
                        Vector3 wp = o + Quaternion.Euler(0f, st.yawDeg, 0f) * new Vector3(px, 0.38f, -1.5f + (p % 2 == 0 ? -1.8f : +1.2f));
                        var go = Object.Instantiate(pf, wp, Quaternion.Euler(0f, st.yawDeg + 180f, 0f), parent);
                        foreach (var col in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
                        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
                built++;
            }
            return built;
        }

        // =====================================================================
        // 5. REAL NAIROBI MARKETS (Gikomba Market, City Market, Wakulima/Marikiti, Toi Market!)
        // =====================================================================
        private static int BuildRealNairobiMarkets(
            Transform parent, NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch,
            KenyaArchitectureMeshBuilder.Bucket tarmac, KenyaRealWorldAssetBank bank,
            NairobiLivingPropsController liveCtrl, Material fallback, System.Random rng)
        {
            // A) GIKOMBA MARKET (Kamukunji — iconic sprawling open-air & mabati market along Nairobi River!)
            Vector2 gikXZ = new Vector2(465f, 265f);
            float gikY = layout.SampleRoadElevationAt(gikXZ.x, gikXZ.y);
            Vector3 gikO = new Vector3(gikXZ.x, gikY, gikXZ.y);
            AddRotatedQuad(tarmac, gikXZ, gikY + 0.02f, 52f, 38f, 0.15f, 6f);
            // 4 dense rows of authentic Gikomba corrugated mabati & colorful tarp mitumba/produce stalls!
            for (int row = -2; row <= 2; row++)
            {
                for (int col = -3; col <= 3; col++)
                {
                    float lx = col * 13.5f;
                    float lz = row * 12.0f;
                    int cPick = (Mathf.Abs(row * 5 + col * 3)) % 4;
                    var roofBkt = cPick == 0 ? arch.roofMabati : (cPick == 1 ? arch.roofTileRed : (cPick == 2 ? arch.canopyAccent : arch.accentYellow));
                    KenyaArchitectureMeshBuilder.AddBox(roofBkt, gikO, 0.15f, new Vector3(lx, 3.1f, lz), new Vector3(11.4f, 0.24f, 7.6f));
                    // Timber stall posts & market display counters
                    KenyaArchitectureMeshBuilder.AddBox(arch.plasterTerra, gikO, 0.15f, new Vector3(lx - 4.8f, 1.5f, lz - 3.0f), new Vector3(0.22f, 3.0f, 0.22f));
                    KenyaArchitectureMeshBuilder.AddBox(arch.plasterTerra, gikO, 0.15f, new Vector3(lx + 4.8f, 1.5f, lz - 3.0f), new Vector3(0.22f, 3.0f, 0.22f));
                    KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm,  gikO, 0.15f, new Vector3(lx, 0.95f, lz), new Vector3(9.2f, 1.1f, 3.8f));
                }
            }
            CreateWorldSign(parent, "GIKOMBA MARKET • KAMUKUNJI\n<size=56%>NAIROBI RIVER • MITUMBA & WHOLESALE STALLS</size>",
                gikO + Vector3.up * 8.2f, Quaternion.Euler(0f, 195f, 0f), 6.2f);

            // B) CITY MARKET (Iconic Historic Arched Stone Market Hall on Muindi Mbingu St!)
            Vector2 cityMktXZ = NairobiHubLayoutData.FromBackboneUV(+220f, +115f);
            float cmY = layout.SampleRoadElevationAt(cityMktXZ.x, cityMktXZ.y);
            Vector3 cmO = new Vector3(cityMktXZ.x, cmY, cityMktXZ.y);
            float cbdYaw = Mathf.Atan2(NairobiHubLayoutData.DirNW.x, NairobiHubLayoutData.DirNW.y);
            KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, cmO, cbdYaw, new Vector3(0f, 4.5f, 0f), new Vector3(34f, 9f, 22f));
            KenyaArchitectureMeshBuilder.AddPitchedRoof(arch.roofTileRed, cmO, cbdYaw, new Vector3(0f, 9f, 0f), 36f, 24f, 4.2f, hipped: true);
            KenyaArchitectureMeshBuilder.AddBox(arch.canopyAccent, cmO, cbdYaw, new Vector3(0f, 3.4f, -11.3f), new Vector3(24f, 0.7f, 2.2f));
            CreateWorldSign(parent, "NAIROBI CITY MARKET\n<size=58%>MUINDI MBINGU ST • FLOWERS & CURIOS</size>",
                cmO + Vector3.up * 13.8f, Quaternion.Euler(0f, cbdYaw * Mathf.Rad2Deg, 0f), 4.8f);

            // C) WAKULIMA / MARIKITI FRESH PRODUCE MARKET (Haile Selassie / Muthurwa!)
            Vector2 wakXZ = NairobiHubLayoutData.FromBackboneUV(-275f, +255f);
            float wY = layout.SampleRoadElevationAt(wakXZ.x, wakXZ.y);
            Vector3 wO = new Vector3(wakXZ.x, wY, wakXZ.y);
            KenyaArchitectureMeshBuilder.AddBox(arch.roofMabati,   wO, cbdYaw, new Vector3(0f, 4.4f, 0f), new Vector3(38f, 0.45f, 26f));
            KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm,  wO, cbdYaw, new Vector3(0f, 1.4f, 0f), new Vector3(34f, 2.8f, 20f));
            CreateWorldSign(parent, "WAKULIMA (MARIKITI) MARKET\n<size=58%>FRESH PRODUCE WHOLESALE</size>",
                wO + Vector3.up * 7.8f, Quaternion.Euler(0f, cbdYaw * Mathf.Rad2Deg, 0f), 5.2f);

            // D) TOI MARKET (Iconic Ngong Rd / Kibera Open-Air Market!)
            Vector2 toiXZ = new Vector2(-735f, -895f);
            float tY = layout.SampleTerrainHeight(toiXZ.x, toiXZ.y);
            Vector3 tO = new Vector3(toiXZ.x, tY, toiXZ.y);
            for (int r = -1; r <= 1; r++)
            {
                for (int c = -2; c <= 2; c++)
                {
                    var rb = ((r + c) % 2 == 0) ? arch.roofMabati : arch.canopyAccent;
                    KenyaArchitectureMeshBuilder.AddBox(rb, tO, 0.4f, new Vector3(c * 11f, 3.0f, r * 10f), new Vector3(9.5f, 0.22f, 6.8f));
                    KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, tO, 0.4f, new Vector3(c * 11f, 0.9f, r * 10f), new Vector3(7.6f, 1.0f, 3.2f));
                }
            }
            CreateWorldSign(parent, "TOI MARKET • NGONG RD", tO + Vector3.up * 7.2f, Quaternion.Euler(0f, 45f, 0f), 5.2f);

            return 4;
        }

        // =====================================================================
        // 6. EIGHT GIANT DIGITAL LED SCREEN TVs + 14 HIGHWAY ADVERTISEMENT BANNERS!
        // =====================================================================
        private static int BuildGiantLedScreensAndAdBanners(
            Transform parent, NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch,
            NairobiLedBillboardController ledCtrl, NairobiLivingPropsController liveCtrl,
            KenyaRealWorldAssetBank bank, Material ledMat, Material fallback)
        {
            // 8 MASSIVE NAIROBI DIGITAL LED SCREEN TVs at iconic high-visibility junctions!
            (Vector2 xz, float yawDeg, int slideOffset)[] screens =
            {
                (new Vector2(126f, 382f),                         225f, 0), // Globe Cinema Roundabout Giant LED Screen!
                (NairobiHubLayoutData.FromBackboneUV(+42f, +192f),315f, 1), // Kenyatta Ave / Moi Ave LED Screen!
                (NairobiHubLayoutData.FromBackboneUV(+18f, +232f),135f, 2), // Moi Ave / National Archives Giant TV!
                (NairobiHubLayoutData.FromBackboneUV(+1148f,+112f),135f,3), // Westlands Roundabout / GTC Mega LED!
                (NairobiHubLayoutData.FromBackboneUV(-455f,-195f),315f, 4), // Nyayo Stadium / Mombasa Rd Giant LED!
                (NairobiHubLayoutData.FromBackboneUV(+490f, +72f),135f, 5), // Museum Hill Interchange Giant LED!
                (new Vector2(1225f, 1320f),                       225f, 6), // Thika Rd Garden City / Roasters Giant LED!
                (new Vector2(-785f, -725f),                        45f, 7)  // Ngong Rd Prestige / Adams Giant LED!
            };

            for (int i = 0; i < screens.Length; i++)
            {
                var sc = screens[i];
                float y = layout.SampleRoadElevationAt(sc.xz.x, sc.xz.y);
                Vector3 o = new Vector3(sc.xz.x, y, sc.xz.y);
                float yawRad = sc.yawDeg * Mathf.Deg2Rad;

                // Towering steel truss monopole & sleek black LED TV cabinet bezel (14.5 m x 7.2 m screen!)
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, o, yawRad, Vector3.zero, 0.58f, 11.5f, 8, true);
                KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, o, yawRad, new Vector3(0f, 14.5f, 0f), new Vector3(15.2f, 7.8f, 1.05f));

                var screenGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                screenGo.name = $"NairobiGiantLedTV_{i}";
                screenGo.transform.SetParent(parent, false);
                screenGo.transform.position = o + Quaternion.Euler(0f, sc.yawDeg, 0f) * new Vector3(0f, 14.5f, -0.58f);
                screenGo.transform.rotation = Quaternion.Euler(0f, sc.yawDeg, 0f);
                screenGo.transform.localScale = new Vector3(14.2f, 6.8f, 0.14f);
                Object.DestroyImmediate(screenGo.GetComponent<Collider>());
                var mr = screenGo.GetComponent<Renderer>();
                mr.sharedMaterial = ledMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var headTmp = CreateWorldSign(parent, "SAFARICOM 5G",
                    o + Quaternion.Euler(0f, sc.yawDeg, 0f) * new Vector3(0f, 15.6f, -0.72f),
                    Quaternion.Euler(0f, sc.yawDeg, 0f), 11.5f);
                var subTmp = CreateWorldSign(parent, "TUKO MBELE PAMOJA  •  NAIROBI",
                    o + Quaternion.Euler(0f, sc.yawDeg, 0f) * new Vector3(0f, 13.0f, -0.72f),
                    Quaternion.Euler(0f, sc.yawDeg, 0f), 4.6f);

                ledCtrl.screens.Add(new NairobiLedBillboardController.LedScreenEntry
                {
                    screenRenderer = mr,
                    headlineTmp = headTmp,
                    subTmp = subTmp,
                    slideOffset = sc.slideOffset
                });
            }

            // 14 Highway & Expressway Corridor Advertisement Banners (Mombasa Rd, Waiyaki Way, Thika Rd, Ngong Rd!)
            (string txt, Vector2 xz, float yaw, Color col)[] banners =
            {
                ("M-PESA • LIPA NA M-PESA",   NairobiHubLayoutData.FromBackboneUV(-1320f, +36f), 225f, new Color(0.05f, 0.54f, 0.16f)),
                ("KENYA AIRWAYS • JKIA",      NairobiHubLayoutData.FromBackboneUV(-1620f, -36f), 45f,  new Color(0.72f, 0.08f, 0.10f)),
                ("CO-OP BANK • WE ARE YOU",   NairobiHubLayoutData.FromBackboneUV(-720f,  +36f), 225f, new Color(0.04f, 0.40f, 0.18f)),
                ("NAIVAS • SAVES YOU MONEY",  NairobiHubLayoutData.FromBackboneUV(+780f,  -36f), 45f,  new Color(0.90f, 0.36f, 0.04f)),
                ("EQUITY • BANK ON US",       NairobiHubLayoutData.FromBackboneUV(+1420f, +36f), 225f, new Color(0.58f, 0.10f, 0.08f)),
                ("TOTALENERGIES EXCELLIUM",   new Vector2(440f, 650f),                           135f, new Color(0.78f, 0.12f, 0.12f)),
                ("SAFARICOM HOME FIBRE",      new Vector2(880f, 955f),                           315f, new Color(0.06f, 0.58f, 0.20f)),
                ("JUMIA KENYA • ORDER NOW",   new Vector2(1380f, 1370f),                         135f, new Color(0.92f, 0.48f, 0.04f)),
                ("TOYOTA KENYA • HILUX",      new Vector2(-560f, -525f),                         315f, new Color(0.68f, 0.10f, 0.10f)),
                ("DIAMOND TRUST BANK",        new Vector2(-1185f, -1140f),                       135f, new Color(0.62f, 0.08f, 0.26f)),
                ("ISUZU EAST AFRICA",         new Vector2(1615f, -420f),                         270f, new Color(0.74f, 0.12f, 0.12f)),
                ("RUBIS CARD • FUEL SMART",   new Vector2(1615f, +780f),                         270f, new Color(0.06f, 0.48f, 0.26f)),
                ("CARREFOUR • VILLAGE MKT",   new Vector2(-135f, 1080f),                         90f,  new Color(0.08f, 0.30f, 0.76f)),
                ("SCANIA EAST AFRICA",        NairobiHubLayoutData.FromBackboneUV(-980f, -36f),  45f,  new Color(0.08f, 0.20f, 0.46f))
            };

            for (int i = 0; i < banners.Length; i++)
            {
                var bn = banners[i];
                float y = layout.SampleRoadElevationAt(bn.xz.x, bn.xz.y);
                Vector3 o = new Vector3(bn.xz.x, y, bn.xz.y);
                float yawRad = bn.yaw * Mathf.Deg2Rad;
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, o, yawRad, Vector3.zero, 0.36f, 8.5f, 6, true);
                var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                panel.name = $"AdBanner_{i}";
                panel.transform.SetParent(parent, false);
                panel.transform.position = o + Vector3.up * 9.8f;
                panel.transform.rotation = Quaternion.Euler(0f, bn.yaw, 0f);
                panel.transform.localScale = new Vector3(11.5f, 3.8f, 0.28f);
                Object.DestroyImmediate(panel.GetComponent<Collider>());
                var mr = panel.GetComponent<Renderer>();
                mr.sharedMaterial = bank?.matWhiteLine ?? fallback;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                liveCtrl?.brandBoards.Add(new NairobiLivingPropsController.BrandBoardEntry { board = mr, color = bn.col });

                CreateWorldSign(parent, bn.txt, o + Quaternion.Euler(0f, bn.yaw, 0f) * new Vector3(0f, 9.8f, -0.22f), Quaternion.Euler(0f, bn.yaw, 0f), 4.4f);
            }

            return screens.Length;
        }

        // =====================================================================
        // 7. KENYAN YELLOW DIAMOND STEEP CLIMB, CLIMBING LANE & CORNER SIGNS!
        // =====================================================================
        private static int BuildKenyanClimbAndCornerSigns(
            Transform parent, NairobiHubLayoutData layout, KenyaRealWorldAssetBank bank, Material fallback)
        {
            (string text, Vector2 xz, float yaw)[] signs =
            {
                ("STEEP CLIMB\n6% • KEEP LEFT",     new Vector2(-470f, -470f),                         225f), // Ngong Rd Upper Hill climb
                ("CLIMBING LANE\nHEAVY VEHICLES",    new Vector2(-780f, -745f),                         225f), // Ngong Rd Karen climb
                ("STEEP CLIMB\nMUTHAIGA RIDGE",      new Vector2(690f,  815f),                          45f),  // Thika Rd Muthaiga climb
                ("CLIMBING LANE\nKEEP LEFT",         new Vector2(820f,  930f),                          45f),  // Thika Rd Muthaiga climbing lane
                ("STEEP CLIMB\nWAIYAKI WAY",         NairobiHubLayoutData.FromBackboneUV(+640f, +22f),  315f), // Museum Hill -> Westlands climb
                ("CLIMBING LANE\nWESTLANDS",         NairobiHubLayoutData.FromBackboneUV(+920f, +22f),  315f), // Westlands -> Kangemi climb
                ("SHARP CORNER\nSLOW 50 KM/H",       new Vector2(-1560f, 400f),                         330f), // James Gichuru corner
                ("SHARP CORNER\nLIMURU HILLS",       new Vector2(-1060f, 1650f),                        80f),  // Northern Ring curve
                ("ROUNDABOUT\nAHEAD • YIELD",        new Vector2(105f,  360f),                          45f),  // Globe Cinema approach
                ("ROUNDABOUT\nAHEAD • YIELD",        NairobiHubLayoutData.FromBackboneUV(-370f, +196f), 135f), // Bunyala Roundabout approach
                ("ROUNDABOUT\nWESTLANDS",            NairobiHubLayoutData.FromBackboneUV(+1120f,+125f), 315f), // Westlands Roundabout
                ("GIKOMBA MARKET\nSLOW • PEOPLE",    new Vector2(420f,  235f),                          45f),  // Gikomba Market warning
                ("RAILWAYS STAGE\nBUSES TURNING",    NairobiHubLayoutData.FromBackboneUV(-185f, +145f), 135f), // Railways Bus Stop warning
                ("RIVER BRIDGE\nNAIROBI RIVER",      new Vector2(215f,  450f),                          45f),  // Nairobi River Bridge warning
                ("STEEP DESCENT\nUSE LOW GEAR",      new Vector2(-1320f,-1210f),                        45f),  // Karen downhill into Ngong Rd
                ("STEEP DESCENT\nUSE LOW GEAR",      NairobiHubLayoutData.FromBackboneUV(+1320f, -22f), 135f)  // Westlands downhill toward CBD
            };

            Material matYellow = bank?.matYellowLine ?? fallback;
            Material matSteel = bank?.matSteel ?? fallback;
            Material matDark = bank?.matDarkMetalTrim ?? fallback;

            for (int i = 0; i < signs.Length; i++)
            {
                var sg = signs[i];
                float y = layout.SampleRoadElevationAt(sg.xz.x, sg.xz.y);
                var post = new GameObject($"KenyaWarningSign_{i}");
                post.transform.SetParent(parent, false);
                post.transform.position = new Vector3(sg.xz.x, y, sg.xz.y);
                post.transform.rotation = Quaternion.Euler(0f, sg.yaw, 0f);

                MakePrim(post.transform, PrimitiveType.Cylinder, "Pole",   new Vector3(0f, 1.85f, 0f), new Vector3(0.11f, 1.85f, 0.11f), matSteel);
                var plate = MakePrim(post.transform, PrimitiveType.Cube, "Diamond", new Vector3(0f, 3.35f, 0f), new Vector3(1.55f, 1.55f, 0.08f), matYellow);
                plate.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var border = MakePrim(post.transform, PrimitiveType.Cube, "Border", new Vector3(0f, 3.35f, 0.02f), new Vector3(1.66f, 1.66f, 0.05f), matDark);
                border.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

                var txtGo = new GameObject("WarnTxt");
                txtGo.transform.SetParent(post.transform, false);
                txtGo.transform.localPosition = new Vector3(0f, 3.35f, -0.07f);
                var tmp = txtGo.AddComponent<TextMeshPro>();
                tmp.text = sg.text;
                tmp.fontSize = 1.85f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = Color.black;
                tmp.rectTransform.sizeDelta = new Vector2(1.9f, 1.4f);
            }
            return signs.Length;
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

        private static void AddRotatedQuad(KenyaArchitectureMeshBuilder.Bucket b, Vector2 center, float y, float halfW, float halfD, float yawRad, float uvTile)
        {
            float c = Mathf.Cos(yawRad), s = Mathf.Sin(yawRad);
            Vector3 P(float lx, float lz) => new Vector3(center.x + lx * c + lz * s, y, center.y - lx * s + lz * c);
            b.AddQuad(P(-halfW, -halfD), P(+halfW, -halfD), P(-halfW, +halfD), P(+halfW, +halfD),
                Vector2.zero, new Vector2(uvTile, 0f), new Vector2(0f, uvTile), new Vector2(uvTile, uvTile));
        }

        private static TextMeshPro CreateWorldSign(Transform parent, string text, Vector3 pos, Quaternion rot, float fontSize)
        {
            var go = new GameObject("AuthCitySign");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.rectTransform.sizeDelta = new Vector2(28f, 4.8f);
            return tmp;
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
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (withCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }
}

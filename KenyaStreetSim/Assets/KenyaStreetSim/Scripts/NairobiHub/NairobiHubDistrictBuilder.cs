using System.Collections.Generic;
using KenyaStreetSim.RealWorld;
using TMPro;
using UnityEngine;

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Phase 2 Procedural Architecture, Iconic Nairobi Landmarks & Natural Borders Builder:
    /// - 7 Handcrafted Iconic Nairobi Hero Landmarks (KICC, Times Tower, Parliament + Clock Tower,
    ///   Britam Tower Upper Hill, Westlands GTC Twin Towers, JKIA ATC Tower & Terminal,
    ///   Nairobi National Park KWS Main Gate & SGR Savannah Viaduct)
    /// - 200+ district-authentic Kenyan buildings across all 5 Sectors strictly respecting
    ///   >= 12 m arterial / >= 10 m local road reserves (5-point footprint + overlap rejection!)
    /// - Southern Border: Nairobi National Park golden acacia savannah, baobabs, KWS wildlife signs & SGR viaduct
    /// - Northern Border: Karura Forest Reserve dense overarching rainforest/pine canopy, KFS arch & timber bridge
    /// </summary>
    public static class NairobiHubDistrictBuilder
    {
        private struct PlacedLot
        {
            public Vector2 center;
            public float radius;
        }

        public static string BuildAllFiveSectorsAndBorders(
            Transform parent,
            NairobiHubLayoutData layout,
            KenyaRealWorldAssetBank bank,
            List<Mesh> outOwnedMeshes)
        {
            var fallback = bank?.matStationConcrete ?? new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            var rng = new System.Random(25402);
            var placedLots = new List<PlacedLot>(360);

            var districtsRoot = new GameObject("NairobiFiveSectorsAndBorders").transform;
            districtsRoot.SetParent(parent, false);

            var arch = new KenyaArchitectureMeshBuilder();
            int buildingCount = 0;

            // =================================================================
            // 1. SEVEN ICONIC NAIROBI HERO LANDMARKS (ZERO ROAD INTRUSION!)
            // =================================================================
            buildingCount += BuildHeroLandmarks(districtsRoot, layout, arch, bank, fallback, placedLots);

            // =================================================================
            // 2. POPULATE ALL 5 CONNECTED SECTORS WITH DISTRICT-AUTHENTIC BUILDINGS
            // =================================================================
            // Sector 1A: Central CBD Skyline (NE of Uhuru Hwy: Kenyatta, Moi, Haile Selassie, Tom Mboya/River Rd)
            buildingCount += PopulateSector1CbdAndUpperHill(layout, arch, placedLots, rng);

            // Sector 2: Southeast Gateway (JKIA, Mombasa Rd & Industrial Area Go-Downs)
            buildingCount += PopulateSector2JkiaAndIndustrial(layout, arch, placedLots, rng);

            // Sector 3: Northwest Corporate Hub (Westlands, GTC, Museum Hill, Parklands/Kilimani Apartments)
            buildingCount += PopulateSector3Westlands(layout, arch, placedLots, rng);

            // Sector 4: Northeast Express Corridor (Thika Superhighway A2, Muthaiga & Kasarani)
            buildingCount += PopulateSector4ThikaAndKasarani(layout, arch, placedLots, rng);

            // Sector 5: Southwest Scenic Corridor (Ngong Rd 2026 Flyover, Lang'ata & Karen Maisonettes)
            buildingCount += PopulateSector5NgongAndKaren(layout, arch, placedLots, rng);

            // Emit ALL 5-sector buildings & landmarks cleanly as batched meshes (persistable into Phase2Meshes.asset!)
            var buildingsRoot = new GameObject("NairobiDistrictArchitecture").transform;
            buildingsRoot.SetParent(districtsRoot, false);
            arch.EmitAllMeshes(buildingsRoot, "DistrictsP2", bank, outOwnedMeshes, fallback);

            // =================================================================
            // 3. NATURAL BORDERS: NAIROBI NATIONAL PARK (SOUTH) & KARURA FOREST (NORTH)
            //    + SIGNATURE JACARANDA & PALM BOULEVARDS
            // =================================================================
            int treeCount = PopulateNaturalBordersAndTrees(districtsRoot, layout, bank, fallback, placedLots, rng);

            // =================================================================
            // 4. KWS WILDLIFE CROSSING WARNING SIGNS ALONG SOUTHERN BYPASS
            // =================================================================
            BuildSouthernBypassWildlifeSigns(districtsRoot, bank, fallback);

            return $"BuildingsAndLandmarks={buildingCount} | TreesAndNaturalProps={treeCount} | BatchedMeshes={outOwnedMeshes.Count}";
        }

        // =====================================================================
        // HERO ICONIC NAIROBI LANDMARKS
        // =====================================================================
        private static int BuildHeroLandmarks(
            Transform parent, NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch,
            KenyaRealWorldAssetBank bank, Material fallback, List<PlacedLot> placedLots)
        {
            int count = 0;
            float cbdYaw = Mathf.Atan2(NairobiHubLayoutData.DirNW.x, NairobiHubLayoutData.DirNW.y);

            // 1) KICC — Kenyatta International Convention Centre (Sector 1 CBD between Haile Selassie & Kenyatta Ave)
            Vector2 kiccXZ = NairobiHubLayoutData.FromBackboneUV(-42f, +112f);
            if (ReserveLot(layout, placedLots, kiccXZ, 32f, 32f, cbdYaw, 10f))
            {
                Vector3 o = new Vector3(kiccXZ.x, 0f, kiccXZ.y);
                // Harambee Plaza concrete courtyard + stepped podium
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, cbdYaw, new Vector3(0f, 0.25f, 0f), new Vector3(54f, 0.50f, 54f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, o, cbdYaw, new Vector3(0f, 4.5f, 0f), new Vector3(44f, 8.5f, 34f));
                // Iconic 28-story cylindrical terracotta-and-sandstone fluted KICC tower (96 m tall!)
                KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterTerra, o, cbdYaw, new Vector3(0f, 8.5f, 0f), 11.8f, 82f, 16, true);
                for (int fl = 0; fl < 14; fl++)
                {
                    float fy = 12f + fl * 5.6f;
                    KenyaArchitectureMeshBuilder.AddCylinder(arch.glassDark, o, cbdYaw, new Vector3(0f, fy, 0f), 12.1f, 2.2f, 16, false);
                    KenyaArchitectureMeshBuilder.AddCylinder(arch.concrete, o, cbdYaw, new Vector3(0f, fy - 0.5f, 0f), 12.4f, 0.65f, 16, false);
                }
                // Iconic circular cantilevered rooftop viewing deck & helipad crown!
                KenyaArchitectureMeshBuilder.AddCylinder(arch.concrete, o, cbdYaw, new Vector3(0f, 90.5f, 0f), 15.2f, 2.4f, 18, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterCream, o, cbdYaw, new Vector3(0f, 92.9f, 0f), 10.2f, 5.2f, 16, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, o, cbdYaw, new Vector3(0f, 98.1f, 0f), 0.35f, 18f, 8, true);
                // Iconic conical Kenyan traditional amphitheatre pavilion next to tower!
                KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterWarm, o, cbdYaw, new Vector3(18f, 0.5f, -13f), 11.5f, 5.8f, 14, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.roofTileRed, o, cbdYaw, new Vector3(18f, 6.3f, -13f), 12.6f, 2.5f, 14, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.roofTileRed, o, cbdYaw, new Vector3(18f, 8.8f, -13f), 8.2f, 3.2f, 14, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.roofTileRed, o, cbdYaw, new Vector3(18f, 12.0f, -13f), 3.6f, 3.5f, 14, true);
                count++;
            }

            // 2) TIMES TOWER (Central Bank / KRA) — Iconic 124 m stepped concrete & blue glass Nairobi skyscraper!
            Vector2 timesXZ = NairobiHubLayoutData.FromBackboneUV(-112f, +125f);
            if (ReserveLot(layout, placedLots, timesXZ, 24f, 22f, cbdYaw, 10f))
            {
                Vector3 o = new Vector3(timesXZ.x, 0f, timesXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, cbdYaw, new Vector3(0f, 0.22f, 0f), new Vector3(40f, 0.44f, 36f));
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, cbdYaw, new Vector3(0f, 6.5f, 0f), new Vector3(34f, 13f, 28f));
                // Main stepped concrete-framed glass skyscraper shaft
                KenyaArchitectureMeshBuilder.AddBox(arch.glassBlue, o, cbdYaw, new Vector3(0f, 58f, 0f), new Vector3(26f, 92f, 19f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(-13.2f, 58f, 0f), new Vector3(2.8f, 94f, 20.5f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(+13.2f, 58f, 0f), new Vector3(2.8f, 94f, 20.5f));
                for (int fl = 1; fl <= 15; fl++)
                {
                    KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, cbdYaw, new Vector3(0f, 13f + fl * 6.0f, 0f), new Vector3(27.2f, 0.85f, 20.2f));
                }
                // Stepped upper crown + iconic twin rooftop masts
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(0f, 111f, 0f), new Vector3(20f, 14f, 15f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassBlue, o, cbdYaw, new Vector3(0f, 121f, 0f), new Vector3(13f, 8f, 10f));
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, o, cbdYaw, new Vector3(-4.5f, 125f, 0f), 0.30f, 22f, 6, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, o, cbdYaw, new Vector3(+4.5f, 125f, 0f), 0.30f, 18f, 6, true);
                count++;
            }

            // 3) PARLIAMENT BUILDINGS & KENYAN CLOCK TOWER (Sector 1 CBD overlooking Uhuru Hwy & KICC!)
            Vector2 parlXZ = NairobiHubLayoutData.FromBackboneUV(-42f, +58f);
            if (ReserveLot(layout, placedLots, parlXZ, 24f, 16f, cbdYaw, 9f))
            {
                Vector3 o = new Vector3(parlXZ.x, 0f, parlXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, cbdYaw, new Vector3(0f, 0.22f, 0f), new Vector3(44f, 0.44f, 26f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, o, cbdYaw, new Vector3(0f, 6.5f, 0f), new Vector3(38f, 12.5f, 18f));
                KenyaArchitectureMeshBuilder.AddBox(arch.roofTileRed, o, cbdYaw, new Vector3(0f, 13.4f, 0f), new Vector3(39.2f, 1.2f, 19.2f));
                // Iconic Nairobi Parliament Clock Tower (44 m sandstone tower + golden clock faces + Kenyan flag!)
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, o, cbdYaw, new Vector3(-11f, 22f, -4f), new Vector3(6.8f, 44f, 6.8f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(-11f, 38f, -4f), new Vector3(7.4f, 6.8f, 7.4f));
                // Glowing golden clock faces on all 4 sides
                KenyaArchitectureMeshBuilder.AddBox(arch.glassGlow, o, cbdYaw, new Vector3(-11f, 38f, -7.85f), new Vector3(4.2f, 4.2f, 0.22f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassGlow, o, cbdYaw, new Vector3(-11f, 38f, -0.15f), new Vector3(4.2f, 4.2f, 0.22f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassGlow, o, cbdYaw, new Vector3(-14.85f, 38f, -4f), new Vector3(0.22f, 4.2f, 4.2f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassGlow, o, cbdYaw, new Vector3(-7.15f, 38f, -4f), new Vector3(0.22f, 4.2f, 4.2f));
                KenyaArchitectureMeshBuilder.AddPitchedRoof(arch.roofTileRed, o, cbdYaw, new Vector3(-11f, 44f, -4f), 7.6f, 7.6f, 5.2f, hipped: true);
                // Kenyan Flag mast on Parliament Lawn
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, o, cbdYaw, new Vector3(11f, 0.4f, -10f), 0.14f, 14f, 6, true);
                KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, o, cbdYaw, new Vector3(12.6f, 13.7f, -10f), new Vector3(3.0f, 0.55f, 0.08f));
                KenyaArchitectureMeshBuilder.AddBox(arch.sigRed, o, cbdYaw, new Vector3(12.6f, 13.0f, -10f), new Vector3(3.0f, 0.62f, 0.08f));
                KenyaArchitectureMeshBuilder.AddBox(arch.sigGreen, o, cbdYaw, new Vector3(12.6f, 12.3f, -10f), new Vector3(3.0f, 0.55f, 0.08f));
                count++;
            }

            // 4) BRITAM TOWER — Iconic 148 m Tapering Glass Prism Skyscraper in Upper Hill!
            Vector2 britamXZ = NairobiHubLayoutData.FromBackboneUV(-160f, -325f);
            if (ReserveLot(layout, placedLots, britamXZ, 26f, 26f, cbdYaw, 12f))
            {
                Vector3 o = new Vector3(britamXZ.x, 0f, britamXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, cbdYaw, new Vector3(0f, 0.25f, 0f), new Vector3(44f, 0.50f, 44f));
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, cbdYaw, new Vector3(0f, 7.5f, 0f), new Vector3(36f, 14.5f, 36f));
                // Stepped tapering glass obelisk tiers (true Britam Tower silhouette!)
                float[] tierW = { 28f, 25f, 22f, 18.5f, 14.5f, 10.5f, 6.5f };
                float[] tierH = { 24f, 24f, 24f, 22f, 18f, 14f, 10f };
                float curY = 14.5f;
                for (int t = 0; t < tierW.Length; t++)
                {
                    float w = tierW[t];
                    float h = tierH[t];
                    float rot = cbdYaw + t * 0.045f; // Subtle Britam prism twist!
                    KenyaArchitectureMeshBuilder.AddBox(t % 2 == 0 ? arch.glassDark : arch.glassBlue, o, rot, new Vector3(0f, curY + h * 0.5f, 0f), new Vector3(w, h, w));
                    KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, o, rot, new Vector3(0f, curY + h, 0f), new Vector3(w + 0.6f, 0.75f, w + 0.6f));
                    curY += h;
                }
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, o, cbdYaw, new Vector3(0f, curY, 0f), 0.42f, 24f, 8, true);
                count++;
            }

            // 5) WESTLANDS GTC TWIN TOWERS (Global Trade Centre — 136 m & 112 m Glass Icons beside NW Expressway!)
            Vector2 gtcXZ = NairobiHubLayoutData.FromBackboneUV(+1095f, +108f);
            if (ReserveLot(layout, placedLots, gtcXZ, 38f, 26f, cbdYaw, 12f))
            {
                Vector3 o = new Vector3(gtcXZ.x, 0f, gtcXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, cbdYaw, new Vector3(0f, 0.25f, 0f), new Vector3(72f, 0.50f, 46f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(0f, 7.5f, 0f), new Vector3(64f, 14.5f, 38f));
                // GTC Office Tower (136 m gleaming blue curtain-wall glass!)
                KenyaArchitectureMeshBuilder.AddBox(arch.glassBlue, o, cbdYaw, new Vector3(-16f, 74f, 0f), new Vector3(24f, 122f, 24f));
                for (int fl = 1; fl <= 18; fl++)
                    KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, o, cbdYaw, new Vector3(-16f, 14.5f + fl * 6.5f, 0f), new Vector3(24.8f, 0.65f, 24.8f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassGlow, o, cbdYaw, new Vector3(-16f, 136.5f, 0f), new Vector3(23f, 2.2f, 23f));
                // JW Marriott / Executive Hotel Twin Tower (112 m!)
                KenyaArchitectureMeshBuilder.AddBox(arch.glassDark, o, cbdYaw, new Vector3(+17f, 62f, 0f), new Vector3(22f, 98f, 22f));
                for (int fl = 1; fl <= 14; fl++)
                    KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(+17f, 14.5f + fl * 6.6f, 0f), new Vector3(22.8f, 0.65f, 22.8f));
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, o, cbdYaw, new Vector3(-16f, 137.5f, 0f), 0.35f, 16f, 6, true);
                count++;
            }

            // 6) JKIA INTERNATIONAL AIRPORT TERMINAL & AIR TRAFFIC CONTROL TOWER (Sector 2 SE Gateway!)
            Vector2 jkiaTermXZ = NairobiHubLayoutData.FromBackboneUV(-2045f, -115f);
            if (ReserveLot(layout, placedLots, jkiaTermXZ, 55f, 32f, cbdYaw, 12f))
            {
                Vector3 o = new Vector3(jkiaTermXZ.x, 0f, jkiaTermXZ.y);
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, cbdYaw, new Vector3(0f, 0.25f, 0f), new Vector3(106f, 0.50f, 58f));
                // Sweeping Terminal 1A Glass & Concrete Concave Hall
                KenyaArchitectureMeshBuilder.AddBox(arch.glassBlue, o, cbdYaw, new Vector3(0f, 7.5f, 0f), new Vector3(92f, 14.5f, 34f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, cbdYaw, new Vector3(0f, 15.6f, -3f), new Vector3(98f, 2.2f, 44f));
                KenyaArchitectureMeshBuilder.AddBox(arch.canopyAccent, o, cbdYaw, new Vector3(0f, 16.9f, -3f), new Vector3(94f, 0.65f, 42f));
                // Iconic Flared JKIA Air Traffic Control Tower (52 m tall!)
                KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterCream, o, cbdYaw, new Vector3(44f, 0.5f, 16f), 4.8f, 42f, 12, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.glassDark, o, cbdYaw, new Vector3(44f, 42.5f, 16f), 7.8f, 5.8f, 12, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.concrete, o, cbdYaw, new Vector3(44f, 48.3f, 16f), 8.6f, 1.8f, 12, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, o, cbdYaw, new Vector3(44f, 50.1f, 16f), 0.28f, 10f, 6, true);
                CreateLandmarkSign(parent, "JOMO KENYATTA INTERNATIONAL AIRPORT (JKIA)", new Vector3(jkiaTermXZ.x, 19.5f, jkiaTermXZ.y), Quaternion.Euler(0f, 315f, 0f), 14f);
                count++;
            }

            // 7) NAIROBI NATIONAL PARK ICONIC KWS MAIN GATE & SGR SAVANNAH VIADUCT (South Natural Border!)
            BuildNairobiParkGateAndSgrViaduct(parent, arch, bank, fallback);
            count += 2;

            // 8) KARURA FOREST RESERVE KFS TIMBER GATE ARCH & WATERFALL TIMBER BRIDGE (North Natural Border!)
            BuildKaruraGateAndTimberBridge(parent, arch, bank, fallback);
            count += 2;

            return count;
        }

        private static void BuildNairobiParkGateAndSgrViaduct(
            Transform parent, KenyaArchitectureMeshBuilder arch, KenyaRealWorldAssetBank bank, Material fallback)
        {
            // A) Iconic Timber-and-Stone KWS Main Gate Portal cleanly on the South edge of Southern Bypass (Z = -1596)!
            Vector3 gateOrigin = new Vector3(-340f, 0f, -1596f);
            float yaw = 0f;
            // Stone gatehouses flanking entrance
            KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, gateOrigin, yaw, new Vector3(-13f, 2.8f, 0f), new Vector3(7.5f, 5.6f, 6.2f));
            KenyaArchitectureMeshBuilder.AddPitchedRoof(arch.roofTileRed, gateOrigin, yaw, new Vector3(-13f, 5.6f, 0f), 8.6f, 7.2f, 2.6f, hipped: true);
            KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, gateOrigin, yaw, new Vector3(+13f, 2.8f, 0f), new Vector3(7.5f, 5.6f, 6.2f));
            KenyaArchitectureMeshBuilder.AddPitchedRoof(arch.roofTileRed, gateOrigin, yaw, new Vector3(+13f, 5.6f, 0f), 8.6f, 7.2f, 2.6f, hipped: true);
            // Sweeping Kenyan safari timber & emerald gate archway
            KenyaArchitectureMeshBuilder.AddBox(arch.plasterTerra, gateOrigin, yaw, new Vector3(0f, 7.6f, 0f), new Vector3(24f, 1.8f, 1.6f));
            KenyaArchitectureMeshBuilder.AddBox(arch.canopyAccent, gateOrigin, yaw, new Vector3(0f, 8.8f, 0f), new Vector3(25.5f, 0.7f, 2.2f));
            CreateLandmarkSign(parent, "NAIROBI NATIONAL PARK • KWS MAIN GATE", gateOrigin + new Vector3(0f, 7.75f, +0.95f), Quaternion.Euler(0f, 180f, 0f), 7.2f);
            CreateLandmarkSign(parent, "THE WORLD'S ONLY WILDLIFE CAPITAL", gateOrigin + new Vector3(0f, 7.05f, +0.95f), Quaternion.Euler(0f, 180f, 0f), 4.2f);

            // Rustic park perimeter timber fence posts strictly along Z = -1586 (16 m clear of Southern Bypass tarmac!)
            for (float x = -1320f; x <= 680f; x += 18f)
            {
                if (Mathf.Abs(x - (-340f)) < 26f) continue; // Keep Main Gate opening wide
                // Leave natural wildlife crossing gaps at x = -800, -140, +180
                if (Mathf.Abs(x - (-800f)) < 38f || Mathf.Abs(x - (-140f)) < 38f || Mathf.Abs(x - 180f) < 38f) continue;
                Vector3 p = new Vector3(x, 0f, -1588f);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterTerra, p, 0f, Vector3.zero, 0.14f, 1.85f, 5, true);
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterTerra, p, 0f, new Vector3(9f, 1.45f, 0f), new Vector3(18f, 0.12f, 0.10f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterTerra, p, 0f, new Vector3(9f, 0.85f, 0f), new Vector3(18f, 0.12f, 0.10f));
            }

            // B) Iconic Elevated Standard Gauge Railway (SGR) Concrete Viaduct spanning across Nairobi National Park (Z = -1960)!
            float sgrY = 12.5f;
            float sgrZ = -1960f;
            for (float x = -1480f; x < 1480f; x += 48f)
            {
                Vector3 segMid = new Vector3(x + 24f, 0f, sgrZ);
                // SGR Precast Box Deck + Sound-Barrier Parapets + Twin Steel Rails!
                KenyaArchitectureMeshBuilder.AddBox(arch.viaductConc, segMid, 0f, new Vector3(0f, sgrY, 0f), new Vector3(48.2f, 2.2f, 9.6f));
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, segMid, 0f, new Vector3(0f, sgrY + 1.65f, -4.5f), new Vector3(48.2f, 1.2f, 0.45f));
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, segMid, 0f, new Vector3(0f, sgrY + 1.65f, +4.5f), new Vector3(48.2f, 1.2f, 0.45f));
                KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, segMid, 0f, new Vector3(0f, sgrY + 1.22f, -1.6f), new Vector3(48.2f, 0.26f, 0.35f));
                KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, segMid, 0f, new Vector3(0f, sgrY + 1.22f, +1.6f), new Vector3(48.2f, 0.26f, 0.35f));
                // Flared SGR Concrete Pier standing solidly in the golden savannah!
                Vector3 pierPos = new Vector3(x, -1.5f, sgrZ);
                KenyaArchitectureMeshBuilder.AddBox(arch.viaductConc, pierPos, 0f, new Vector3(0f, (sgrY + 1.5f) * 0.5f, 0f), new Vector3(3.2f, sgrY + 1.5f, 5.4f));
                KenyaArchitectureMeshBuilder.AddBox(arch.viaductConc, pierPos, 0f, new Vector3(0f, sgrY - 0.6f, 0f), new Vector3(5.6f, 1.4f, 7.6f));
            }
        }

        private static void BuildKaruraGateAndTimberBridge(
            Transform parent, KenyaArchitectureMeshBuilder arch, KenyaRealWorldAssetBank bank, Material fallback)
        {
            // A) Authentic KFS Karura Forest Entry Timber Arch spanning West Gate (-260, 1732) with generous 5.8 m clearance!
            Vector3 kfsOrigin = new Vector3(-262f, 0f, 1735f);
            float yaw = 0.34f;
            KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterTerra, kfsOrigin, yaw, new Vector3(-5.2f, 0f, 0f), 0.38f, 6.4f, 8, true);
            KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterTerra, kfsOrigin, yaw, new Vector3(+5.2f, 0f, 0f), 0.38f, 6.4f, 8, true);
            KenyaArchitectureMeshBuilder.AddBox(arch.canopyAccent, kfsOrigin, yaw, new Vector3(0f, 6.55f, 0f), new Vector3(12.2f, 1.35f, 0.75f));
            CreateLandmarkSign(parent, "KARURA FOREST RESERVE • KFS CANOPY TRAIL", kfsOrigin + new Vector3(0f, 6.55f, -0.52f), Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f), 4.6f);

            // B) Scenic Karura Forest Timber Bridge Side Rails & Forest Stream Pool at (360, 2110)
            Vector3 brOrigin = new Vector3(360f, 0.08f, 2110f);
            float brYaw = 2.0f;
            for (int side = -1; side <= 1; side += 2)
            {
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterTerra, brOrigin, brYaw, new Vector3(side * 4.3f, 0.65f, 0f), new Vector3(0.32f, 1.15f, 24f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, brOrigin, brYaw, new Vector3(side * 4.3f, 1.25f, 0f), new Vector3(0.42f, 0.18f, 24.5f));
            }
            var stream = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stream.name = "KaruraForest_Stream";
            stream.transform.SetParent(parent, false);
            stream.transform.position = new Vector3(360f, 0.02f, 2110f);
            stream.transform.rotation = Quaternion.Euler(0f, 25f, 0f);
            stream.transform.localScale = new Vector3(85f, 0.04f, 14f);
            Object.DestroyImmediate(stream.GetComponent<Collider>());
            stream.GetComponent<Renderer>().sharedMaterial = bank?.matWater ?? fallback;
        }

        // =====================================================================
        // 5 CONNECTED SECTORS DISTRICT ARCHITECTURE GENERATORS
        // =====================================================================
        private static int PopulateSector1CbdAndUpperHill(
            NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch, List<PlacedLot> placed, System.Random rng)
        {
            int count = 0;
            float yaw = Mathf.Atan2(NairobiHubLayoutData.DirNW.x, NairobiHubLayoutData.DirNW.y);

            // A) Dense CBD High-Rise Corporate & Commercial Grid (NE of Uhuru Hwy: u in [-340..+360], v in [+48..+445])
            for (float u = -330f; u <= 350f; u += 46f)
            {
                for (float v = 54f; v <= 445f; v += 44f)
                {
                    Vector2 xz = NairobiHubLayoutData.FromBackboneUV(u + (float)(rng.NextDouble() - 0.5) * 8f, v + (float)(rng.NextDouble() - 0.5) * 6f);
                    float w = 18f + (float)rng.NextDouble() * 11f;
                    float d = 16f + (float)rng.NextDouble() * 9f;
                    if (!ReserveLot(layout, placed, xz, w * 0.58f, d * 0.58f, yaw, 10.5f)) continue;

                    Vector3 origin = new Vector3(xz.x, layout.SampleTerrainHeight(xz.x, xz.y), xz.y);
                    if (v < 290f)
                    {
                        // CBD Core Skyline (Moi Ave / Kenyatta Ave / Haile Selassie): 9–22 story corporate towers!
                        int floors = 9 + rng.Next(14);
                        arch.AddNairobiCbdTower(origin, yaw, w, d, floors, rng.Next(5), rng);
                    }
                    else
                    {
                        // River Road / Tom Mboya vibrant mixed-use 4–7 story Kenyan shopfront arcades!
                        int floors = 4 + rng.Next(4);
                        arch.AddKenyanCommercialMixedUse(origin, yaw, w, d, floors, rng);
                    }
                    count++;
                }
            }

            // B) Upper Hill Financial Plateau (SW of Uhuru Park: u in [-340..+240], v in [-440..-275])
            for (float u = -330f; u <= 230f; u += 58f)
            {
                for (float v = -435f; v <= -275f; v += 56f)
                {
                    Vector2 xz = NairobiHubLayoutData.FromBackboneUV(u, v);
                    float w = 20f + (float)rng.NextDouble() * 10f;
                    float d = 18f + (float)rng.NextDouble() * 8f;
                    if (!ReserveLot(layout, placed, xz, w * 0.60f, d * 0.60f, yaw, 12.0f)) continue;

                    Vector3 origin = new Vector3(xz.x, layout.SampleTerrainHeight(xz.x, xz.y), xz.y);
                    int floors = 10 + rng.Next(12);
                    arch.AddNairobiCbdTower(origin, yaw, w, d, floors, (rng.Next(2) == 0) ? 2 : 4, rng);
                    count++;
                }
            }
            return count;
        }

        private static int PopulateSector2JkiaAndIndustrial(
            NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch, List<PlacedLot> placed, System.Random rng)
        {
            int count = 0;
            float expYaw = Mathf.Atan2(NairobiHubLayoutData.DirNW.x, NairobiHubLayoutData.DirNW.y);

            // A) Industrial Area Go-Downs & Logistics Warehouses flanking Enterprise / Jogoo Rd & Mombasa Rd East!
            for (float x = 520f; x <= 1560f; x += 92f)
            {
                for (float z = -980f; z <= -40f; z += 92f)
                {
                    Vector2 xz = new Vector2(x + (float)(rng.NextDouble() - 0.5) * 18f, z + (float)(rng.NextDouble() - 0.5) * 18f);
                    if (NairobiHubLayoutData.GetSectorAt(xz) != NairobiSectorId.SoutheastJkia) continue;
                    float w = 24f + (float)rng.NextDouble() * 12f;
                    float d = 18f + (float)rng.NextDouble() * 10f;
                    float yaw = (z > -320f) ? 0f : expYaw;
                    if (!ReserveLot(layout, placed, xz, w * 0.62f, d * 0.62f, yaw, 13.0f)) continue;

                    Vector3 origin = new Vector3(xz.x, layout.SampleTerrainHeight(xz.x, xz.y), xz.y);
                    if (rng.Next(4) == 0)
                        arch.AddNairobiCbdTower(origin, yaw, 18f, 16f, 5 + rng.Next(5), 0, rng); // Mombasa Rd Corporate Logistics Plaza
                    else
                        arch.AddKenyanIndustrialWarehouse(origin, yaw, w, d, rng);
                    count++;
                }
            }

            // B) Mombasa Rd Corridor Plazas & South B/C Apartments along Expressway SE flanks
            for (float u = -1700f; u <= -520f; u += 115f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 xz = NairobiHubLayoutData.FromBackboneUV(u, side * 66f);
                    if (!ReserveLot(layout, placed, xz, 18f, 16f, expYaw, 13.5f)) continue;
                    Vector3 origin = new Vector3(xz.x, layout.SampleTerrainHeight(xz.x, xz.y), xz.y);
                    if (side > 0) arch.AddKenyanIndustrialWarehouse(origin, expYaw, 26f, 18f, rng);
                    else arch.AddNairobiApartmentBlock(origin, expYaw, 20f, 16f, 5 + rng.Next(4), rng);
                    count++;
                }
            }
            return count;
        }

        private static int PopulateSector3Westlands(
            NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch, List<PlacedLot> placed, System.Random rng)
        {
            int count = 0;
            float expYaw = Mathf.Atan2(NairobiHubLayoutData.DirNW.x, NairobiHubLayoutData.DirNW.y);

            // A) Westlands & Museum Hill Modern Glass Corporate Corridor flanking NW Expressway!
            for (float u = 540f; u <= 1620f; u += 78f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 xz = NairobiHubLayoutData.FromBackboneUV(u, side * 62f);
                    float w = 20f + (float)rng.NextDouble() * 10f;
                    float d = 17f + (float)rng.NextDouble() * 8f;
                    if (!ReserveLot(layout, placed, xz, w * 0.62f, d * 0.62f, expYaw, 13.0f)) continue;
                    Vector3 origin = new Vector3(xz.x, layout.SampleTerrainHeight(xz.x, xz.y), xz.y);
                    int floors = (u > 850f && u < 1420f) ? (10 + rng.Next(10)) : (6 + rng.Next(6));
                    arch.AddNairobiCbdTower(origin, expYaw, w, d, floors, (rng.Next(2) == 0) ? 0 : 2, rng);
                    count++;
                }
            }

            // B) Parklands / Lavington / Kileleshwa Upscale Balcony Apartments & Villas
            for (float x = -1520f; x <= -360f; x += 125f)
            {
                for (float z = 360f; z <= 1480f; z += 125f)
                {
                    Vector2 xz = new Vector2(x + (float)(rng.NextDouble() - 0.5) * 22f, z + (float)(rng.NextDouble() - 0.5) * 22f);
                    if (NairobiHubLayoutData.GetSectorAt(xz) != NairobiSectorId.NorthwestWestlands) continue;
                    float yaw = (float)(rng.NextDouble() * Mathf.PI);
                    if (!ReserveLot(layout, placed, xz, 16f, 15f, yaw, 13.0f)) continue;
                    Vector3 origin = new Vector3(xz.x, layout.SampleTerrainHeight(xz.x, xz.y), xz.y);
                    if (z > 1180f)
                        arch.AddNairobiSuburbanMaisonette(origin, yaw, 15f, 12f, rng); // Runda / Gigiri villas near Karura!
                    else
                        arch.AddNairobiApartmentBlock(origin, yaw, 19f, 15f, 5 + rng.Next(4), rng);
                    count++;
                }
            }
            return count;
        }

        private static int PopulateSector4ThikaAndKasarani(
            NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch, List<PlacedLot> placed, System.Random rng)
        {
            int count = 0;
            float a2Yaw = 45f * Mathf.Deg2Rad;

            // A) Thika Superhighway (A2) Pangani / Roysambu / Kasarani Malls, Apartments & Dukas
            for (float x = 340f; x <= 1480f; x += 110f)
            {
                for (float z = 380f; z <= 1480f; z += 110f)
                {
                    Vector2 xz = new Vector2(x + (float)(rng.NextDouble() - 0.5) * 22f, z + (float)(rng.NextDouble() - 0.5) * 22f);
                    if (NairobiHubLayoutData.GetSectorAt(xz) != NairobiSectorId.NortheastThika) continue;
                    if (!ReserveLot(layout, placed, xz, 16f, 15f, a2Yaw, 13.0f)) continue;
                    Vector3 origin = new Vector3(xz.x, layout.SampleTerrainHeight(xz.x, xz.y), xz.y);

                    if (z > x + 280f)
                    {
                        // Leafy Muthaiga gated villas bordering Karura Forest!
                        arch.AddNairobiSuburbanMaisonette(origin, a2Yaw, 15f, 13f, rng);
                    }
                    else
                    {
                        int pick = rng.Next(5);
                        if (pick == 0) arch.AddNairobiCbdTower(origin, a2Yaw, 22f, 18f, 6 + rng.Next(4), 1, rng); // Thika Rd Mall / Garden City Plaza
                        else if (pick <= 3) arch.AddNairobiApartmentBlock(origin, a2Yaw, 18f, 15f, 5 + rng.Next(4), rng);
                        else arch.AddKenyanRoadsideDukaRow(origin, a2Yaw, 16f, 9f, rng);
                    }
                    count++;
                }
            }
            return count;
        }

        private static int PopulateSector5NgongAndKaren(
            NairobiHubLayoutData layout, KenyaArchitectureMeshBuilder arch, List<PlacedLot> placed, System.Random rng)
        {
            int count = 0;
            float swYaw = 225f * Mathf.Deg2Rad;

            // A) Leafy Karen & Lang'ata Clay-Tile Maisonettes + Kilimani/Junction Commercial Plazas along Ngong Rd!
            for (float x = -1560f; x <= -280f; x += 115f)
            {
                for (float z = -1440f; z <= -360f; z += 115f)
                {
                    Vector2 xz = new Vector2(x + (float)(rng.NextDouble() - 0.5) * 24f, z + (float)(rng.NextDouble() - 0.5) * 24f);
                    if (NairobiHubLayoutData.GetSectorAt(xz) != NairobiSectorId.SouthwestKaren) continue;
                    if (!ReserveLot(layout, placed, xz, 16f, 15f, swYaw, 12.5f)) continue;
                    Vector3 origin = new Vector3(xz.x, layout.SampleTerrainHeight(xz.x, xz.y), xz.y);

                    bool isKaren = x < -950f && z < -850f;
                    bool isKilimani = xz.magnitude < 960f;
                    if (isKaren)
                    {
                        arch.AddNairobiSuburbanMaisonette(origin, swYaw, 15f, 13f, rng);
                    }
                    else if (isKilimani)
                    {
                        if (rng.Next(3) == 0) arch.AddNairobiCbdTower(origin, swYaw, 20f, 16f, 7 + rng.Next(5), 3, rng);
                        else arch.AddNairobiApartmentBlock(origin, swYaw, 18f, 14f, 5 + rng.Next(4), rng);
                    }
                    else
                    {
                        if (rng.Next(2) == 0) arch.AddNairobiSuburbanMaisonette(origin, swYaw, 14.5f, 12f, rng);
                        else arch.AddKenyanCommercialMixedUse(origin, swYaw, 16f, 13f, 3 + rng.Next(3), rng);
                    }
                    count++;
                }
            }
            return count;
        }

        // =====================================================================
        // NATURAL BORDERS: KARURA FOREST CANOPY (NORTH), NAIROBI NATIONAL PARK
        // SAVANNAH (SOUTH) & SIGNATURE JACARANDA / PALM URBAN AVENUES
        // =====================================================================
        private static int PopulateNaturalBordersAndTrees(
            Transform parent, NairobiHubLayoutData layout, KenyaRealWorldAssetBank bank,
            Material fallback, List<PlacedLot> placedLots, System.Random rng)
        {
            if (bank == null) return 0;
            int count = 0;

            // Enable GPU Instancing on all tree materials so 360+ rich sculpted trees draw in a handful of batches!
            EnableInstancingOnPrefab(bank.treeAcacia);
            EnableInstancingOnPrefab(bank.treeBaobab);
            EnableInstancingOnPrefab(bank.treeJacaranda);
            EnableInstancingOnPrefab(bank.treePalm);
            EnableInstancingOnPrefab(bank.treePine);
            EnableInstancingOnPrefab(bank.treeRainforest);
            EnableInstancingOnPrefab(bank.propGrassTuft);
            EnableInstancingOnPrefab(bank.propRiftBoulder);

            // 1) NORTHERN NATURAL BORDER — KARURA FOREST RESERVE (TIGHT OVERARCHING CANOPY!)
            var karuraRoot = new GameObject("KaruraForestReserve_Canopy").transform;
            karuraRoot.SetParent(parent, false);

            // 1A) Tight overarching canopy framing BOTH sides of the Karura Forest Off-Road Murram Trails!
            for (int r = 0; r < layout.roads.Count; r++)
            {
                var sp = layout.roads[r];
                if (sp.kind != NairobiRoadKind.OffRoadTrack) continue;
                for (int s = 2; s < sp.samples.Count - 2; s += 2)
                {
                    var sample = sp.samples[s];
                    Vector3 right = new Vector3(sample.rightXZ.x, 0f, sample.rightXZ.y);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        // Inner canopy tunnel row: high-trunk Rainforest trees ONLY at 9.2–12.0 m off trail center
                        // so 0..7 m driver & chase-cam sightlines stay crystal-clear while 17 m canopies arch overhead!
                        float off = side * (9.2f + (float)rng.NextDouble() * 2.8f);
                        Vector2 pXZ = new Vector2(sample.position.x + right.x * off, sample.position.z + right.z * off);
                        if (layout.MinRoadClearance(pXZ, includeElevated: true) >= 5.0f)
                        {
                            if (SpawnTree(karuraRoot, bank.treeRainforest, pXZ, layout.SampleTerrainHeight(pXZ.x, pXZ.y), 1.05f + (float)rng.NextDouble() * 0.35f, rng))
                                count++;
                        }
                        // Outer depth layer 16.5–24.5 m off trail: mix of Highland Pines & Rainforests for lush forest wall!
                        float off2 = side * (16.5f + (float)rng.NextDouble() * 8.0f);
                        Vector2 pXZ2 = new Vector2(sample.position.x + right.x * off2, sample.position.z + right.z * off2);
                        if (layout.MinRoadClearance(pXZ2, includeElevated: true) >= 11.5f)
                        {
                            GameObject prefab2 = (rng.Next(2) == 0 && bank.treePine != null) ? bank.treePine : bank.treeRainforest;
                            if (SpawnTree(karuraRoot, prefab2, pXZ2, layout.SampleTerrainHeight(pXZ2.x, pXZ2.y), 1.0f + (float)rng.NextDouble() * 0.50f, rng))
                                count++;
                        }
                    }
                }
            }

            // 1B) Deep Karura Forest Woodland Backdrop across the entire Northern Border (Z in [+1735, +2340])!
            for (int i = 0; i < 120; i++)
            {
                float x = Mathf.Lerp(-1520f, 1560f, (float)rng.NextDouble());
                float z = Mathf.Lerp(1735f, 2320f, (float)rng.NextDouble());
                Vector2 pXZ = new Vector2(x, z);
                if (layout.MinRoadClearance(pXZ, includeElevated: true) < 11.5f) continue;

                GameObject prefab = (rng.Next(3) == 0 && bank.treePine != null) ? bank.treePine : bank.treeRainforest;
                if (SpawnTree(karuraRoot, prefab, pXZ, layout.SampleTerrainHeight(x, z), 0.95f + (float)rng.NextDouble() * 0.55f, rng))
                    count++;
            }

            // 2) SOUTHERN NATURAL BORDER — NAIROBI NATIONAL PARK OPEN GOLDEN ACACIA SAVANNAH!
            var parkRoot = new GameObject("NairobiNationalPark_Savannah").transform;
            parkRoot.SetParent(parent, false);

            // Foreground prime savannah strip right between Southern Bypass (-1588) & SGR Viaduct (-1960)!
            for (int i = 0; i < 65; i++)
            {
                float x = Mathf.Lerp(-1250f, 820f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-1915f, -1618f, (float)rng.NextDouble());
                Vector2 pXZ = new Vector2(x, z);
                if (layout.MinRoadClearance(pXZ, includeElevated: true) < 15f) continue;
                if (Vector2.Distance(pXZ, new Vector2(-340f, -1596f)) < 38f) continue;
                GameObject prefab = (rng.Next(10) == 0 && bank.treeBaobab != null) ? bank.treeBaobab : bank.treeAcacia;
                float scale = (prefab == bank.treeBaobab) ? (0.90f + (float)rng.NextDouble() * 0.35f) : (0.92f + (float)rng.NextDouble() * 0.55f);
                if (SpawnTree(parkRoot, prefab, pXZ, layout.SampleTerrainHeight(x, z), scale, rng))
                    count++;
            }

            for (int i = 0; i < 115; i++)
            {
                float x = Mathf.Lerp(-1580f, 1620f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-2320f, -1615f, (float)rng.NextDouble());
                Vector2 pXZ = new Vector2(x, z);
                if (layout.MinRoadClearance(pXZ, includeElevated: true) < 14f) continue;
                // Keep SGR viaduct corridor (-1960 +- 18 m) & Main Gate vista clear!
                if (Mathf.Abs(z - (-1960f)) < 22f) continue;
                if (Vector2.Distance(pXZ, new Vector2(-340f, -1596f)) < 36f) continue;

                GameObject prefab = (rng.Next(12) == 0 && bank.treeBaobab != null) ? bank.treeBaobab : bank.treeAcacia;
                float scale = (prefab == bank.treeBaobab) ? (0.85f + (float)rng.NextDouble() * 0.35f) : (0.82f + (float)rng.NextDouble() * 0.52f);
                if (SpawnTree(parkRoot, prefab, pXZ, layout.SampleTerrainHeight(x, z), scale, rng))
                    count++;
            }
            // Savannah grass clusters & Rift boulders dotting the golden park plain
            for (int i = 0; i < 65; i++)
            {
                float x = Mathf.Lerp(-1400f, 1300f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-2180f, -1605f, (float)rng.NextDouble());
                Vector2 pXZ = new Vector2(x, z);
                if (layout.MinRoadClearance(pXZ, includeElevated: true) < 12f) continue;
                GameObject prop = (rng.Next(5) == 0 && bank.propRiftBoulder != null) ? bank.propRiftBoulder : bank.propGrassTuft;
                if (SpawnTree(parkRoot, prop, pXZ, layout.SampleTerrainHeight(x, z), 0.9f + (float)rng.NextDouble() * 0.7f, rng))
                    count++;
            }

            // 3) UHURU PARK, CENTRAL PARK & SIGNATURE NAIROBI JACARANDA / PALM BOULEVARDS!
            var urbanTreesRoot = new GameObject("NairobiJacarandaAndParkTrees").transform;
            urbanTreesRoot.SetParent(parent, false);

            // Uhuru Park & Central Park lush Jacarandas & Palms around the boating lake!
            Vector2 lakeCenter = NairobiHubLayoutData.FromBackboneUV(+75f, -128f);
            for (int i = 0; i < 42; i++)
            {
                float u = Mathf.Lerp(-125f, 325f, (float)rng.NextDouble());
                float v = Mathf.Lerp(-222f, -34f, (float)rng.NextDouble());
                Vector2 pXZ = NairobiHubLayoutData.FromBackboneUV(u, v);
                if (Vector2.Distance(pXZ, lakeCenter) < 62f) continue; // Stay clear of boating lake water!
                if (layout.MinRoadClearance(pXZ, includeElevated: true) < 10f) continue;
                GameObject prefab = (rng.Next(3) == 0) ? bank.treePalm : bank.treeJacaranda;
                if (SpawnTree(urbanTreesRoot, prefab, pXZ, layout.SampleTerrainHeight(pXZ.x, pXZ.y), 0.85f + (float)rng.NextDouble() * 0.35f, rng))
                    count++;
            }

            // Leafy Jacaranda & Acacia accents across Karen, Westlands, Muthaiga & JKIA Palm Boulevard
            for (int i = 0; i < 85; i++)
            {
                float x = Mathf.Lerp(-1650f, 1600f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-1460f, 1580f, (float)rng.NextDouble());
                Vector2 pXZ = new Vector2(x, z);
                if (layout.MinRoadClearance(pXZ, includeElevated: true) < 13f) continue;
                if (OverlapsPlacedLot(placedLots, pXZ, 9f)) continue;

                var sec = NairobiHubLayoutData.GetSectorAt(pXZ);
                GameObject prefab = sec switch
                {
                    NairobiSectorId.SoutheastJkia => (rng.Next(2) == 0 ? bank.treePalm : bank.treeAcacia),
                    NairobiSectorId.SouthwestKaren => (rng.Next(2) == 0 ? bank.treeJacaranda : bank.treeAcacia),
                    NairobiSectorId.NortheastThika => (rng.Next(2) == 0 ? bank.treeJacaranda : bank.treePine),
                    _ => bank.treeJacaranda
                };
                if (SpawnTree(urbanTreesRoot, prefab, pXZ, layout.SampleTerrainHeight(x, z), 0.85f + (float)rng.NextDouble() * 0.40f, rng))
                    count++;
            }

            return count;
        }

        private static void BuildSouthernBypassWildlifeSigns(Transform parent, KenyaRealWorldAssetBank bank, Material fallback)
        {
            var root = new GameObject("KWS_WildlifeWarningSigns").transform;
            root.SetParent(parent, false);
            Material matYellow = bank?.matYellowLine ?? fallback;
            Material matSteel = bank?.matSteel ?? fallback;
            Material matDark = bank?.matDarkMetalTrim ?? fallback;

            // Place crisp yellow diamond KWS "WILDLIFE CROSSING" roadside signs cleanly outside Southern Bypass shoulders!
            float[] signX = { -940f, -660f, -450f, -210f, 35f, 320f };
            for (int i = 0; i < signX.Length; i++)
            {
                float sideZ = (i % 2 == 0) ? -1546.5f : -1573.5f;
                var post = new GameObject($"KWS_WildlifeSign_{i}");
                post.transform.SetParent(root, false);
                post.transform.position = new Vector3(signX[i], 0.08f, sideZ);
                post.transform.rotation = Quaternion.Euler(0f, i % 2 == 0 ? 90f : 270f, 0f);

                var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.transform.SetParent(post.transform, false);
                pole.transform.localPosition = new Vector3(0f, 1.55f, 0f);
                pole.transform.localScale = new Vector3(0.12f, 1.55f, 0.12f);
                Object.DestroyImmediate(pole.GetComponent<Collider>());
                pole.GetComponent<Renderer>().sharedMaterial = matSteel;

                // Iconic diamond yellow warning plate
                var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plate.transform.SetParent(post.transform, false);
                plate.transform.localPosition = new Vector3(0f, 2.85f, 0f);
                plate.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                plate.transform.localScale = new Vector3(1.15f, 1.15f, 0.08f);
                Object.DestroyImmediate(plate.GetComponent<Collider>());
                plate.GetComponent<Renderer>().sharedMaterial = matYellow;

                var border = GameObject.CreatePrimitive(PrimitiveType.Cube);
                border.transform.SetParent(post.transform, false);
                border.transform.localPosition = new Vector3(0f, 2.85f, 0f);
                border.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                border.transform.localScale = new Vector3(1.24f, 1.24f, 0.05f);
                Object.DestroyImmediate(border.GetComponent<Collider>());
                border.GetComponent<Renderer>().sharedMaterial = matDark;

                var txtGo = new GameObject("SignTxt");
                txtGo.transform.SetParent(post.transform, false);
                txtGo.transform.localPosition = new Vector3(0f, 2.85f, -0.06f);
                var tmp = txtGo.AddComponent<TextMeshPro>();
                tmp.text = "WILDLIFE\nCROSSING";
                tmp.fontSize = 2.1f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = Color.black;
                tmp.rectTransform.sizeDelta = new Vector2(1.4f, 1.0f);
            }
        }

        // =====================================================================
        // PLACEMENT & INSTANCING HELPERS
        // =====================================================================
        private static bool ReserveLot(
            NairobiHubLayoutData layout, List<PlacedLot> placed,
            Vector2 center, float halfW, float halfD, float yawRad, float minClear)
        {
            if (!layout.CanPlaceStructure(center, halfW, halfD, yawRad, minClear, avoidParks: true))
                return false;
            float rad = Mathf.Sqrt(halfW * halfW + halfD * halfD) + 3.5f;
            if (OverlapsPlacedLot(placed, center, rad))
                return false;
            placed.Add(new PlacedLot { center = center, radius = rad });
            return true;
        }

        private static bool OverlapsPlacedLot(List<PlacedLot> placed, Vector2 pt, float radius)
        {
            for (int i = 0; i < placed.Count; i++)
            {
                float minD = placed[i].radius + radius;
                if ((placed[i].center - pt).sqrMagnitude < minD * minD)
                    return true;
            }
            return false;
        }

        private static bool SpawnTree(Transform parent, GameObject prefab, Vector2 xz, float y, float scale, System.Random rng)
        {
            if (prefab == null) return false;
            var go = Object.Instantiate(prefab, new Vector3(xz.x, y - 0.12f, xz.y), Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f), parent);
            go.transform.localScale = Vector3.one * scale;
            // Ensure zero unexpected colliders on tree foliage!
            foreach (var col in go.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(col);
            return true;
        }

        private static void EnableInstancingOnPrefab(GameObject prefab)
        {
            if (prefab == null) return;
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null) mats[i].enableInstancing = true;
                }
            }
        }

        private static void CreateLandmarkSign(Transform parent, string text, Vector3 pos, Quaternion rot, float fontSize)
        {
            var go = new GameObject("LandmarkSign_" + text.Substring(0, Mathf.Min(12, text.Length)));
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.rectTransform.sizeDelta = new Vector2(40f, 5f);
        }
    }
}

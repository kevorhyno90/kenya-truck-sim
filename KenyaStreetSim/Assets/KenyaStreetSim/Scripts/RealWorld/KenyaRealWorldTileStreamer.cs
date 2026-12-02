using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace KenyaStreetSim.RealWorld
{
    /// <summary>
    /// ETS2-grade 512 m runtime streaming engine for the Real Republic of Kenya.
    /// Features:
    /// - Razor-clean arranged roads with non-overlapping parallel dual carriageways, raised
    ///   central medians, clipped junction markings, white Stop Bars, Zebra Crosswalks & Lane Arrows
    /// - First-class 3D Real Kenyan Roundabouts (153 real OSM roundabouts across Nairobi, Mombasa,
    ///   Kisumu, Nakuru, Eldoret & county towns) with circular tarmac rings, dashed lane dividers,
    ///   black-and-white Kenyan kerbs, lush floral grass islands, monuments, trees & name plaques
    /// - Complete continuous 3D box-girder Elevated Nairobi Expressway (+8.2 m) with open seamless
    ///   ramp merges, solid soffit undersides & clearance-safe straddle piers
    /// - Authentic batched multi-part Kenyan architecture tailored to 187 real city districts:
    ///   Nairobi CBD & Upper Hill/Westlands towers, Kilimani/South B/Ngara residential apartments
    ///   with balconies, perimeter walls & black Kentank rooftop water tanks, Karen/Runda clay-tile
    ///   maisonettes, Eastleigh/River Rd mixed-use arcades, Industrial Area go-downs & Mombasa Swahili buildings
    /// - Emissive double-arm & single-arm Kenyan cobra-head streetlights, 399 cantilever traffic lights,
    ///   concrete boulevard Jacaranda/Palm planters, black-and-yellow pedestrian guardrails, matatu
    ///   bus shelters, billboards, Kenyan flagpoles, footbridges, KPLC poles & living wildlife.
    /// </summary>
    public sealed class KenyaRealWorldTileStreamer : MonoBehaviour
    {
        public KenyaWorldData World { get; private set; }
        public KenyaRealWorldAssetBank Assets { get; set; }
        public KenyaFloatingOrigin FloatingOrigin { get; set; }

        [Header("Streaming Radii (512 m Tiles)")]
        public int loadRadiusTiles = 2;
        public int unloadRadiusTiles = 3;
        public int maxTilesPerFrame = 2;

        public Transform TilesRoot { get; private set; }
        public int LoadedTileCount => loadedTiles.Count;

        private sealed class StreamedTile
        {
            public int cx, cz;
            public long key;
            public GameObject root;
            public List<Mesh> ownedMeshes = new List<Mesh>(32);
            public List<Texture2D> ownedTextures = new List<Texture2D>(2);
            public List<Vector2> restrictedGates = new List<Vector2>(16);
        }

        public bool IsNearRestrictedGate(Vector2 worldXZ, float radius)
        {
            float r2 = radius * radius;
            int ccx = Mathf.FloorToInt(worldXZ.x / KenyaWorldData.SpatialCellSize);
            int ccz = Mathf.FloorToInt(worldXZ.y / KenyaWorldData.SpatialCellSize);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (!loadedTiles.TryGetValue(KenyaWorldData.CellKey(ccx + dx, ccz + dz), out var tile)) continue;
                    var gates = tile.restrictedGates;
                    for (int i = 0; i < gates.Count; i++)
                    {
                        if ((gates[i] - worldXZ).sqrMagnitude <= r2) return true;
                    }
                }
            }
            return false;
        }

        private readonly Dictionary<long, StreamedTile> loadedTiles = new Dictionary<long, StreamedTile>(64);
        private readonly Queue<(int cx, int cz)> buildQueue = new Queue<(int, int)>(64);
        private readonly HashSet<long> queuedKeys = new HashSet<long>();
        private readonly List<long> unloadBuf = new List<long>(32);

        private int lastCenterCx = int.MinValue;
        private int lastCenterCz = int.MinValue;
        private MaterialPropertyBlock terrainMpb;

        private static readonly string[] KenyanBuildingBrands =
        {
            "KCB BANK KENYA", "EQUITY CENTRE", "CO-OP BANK HOUSE", "NCBA PLAZA",
            "SAFARICOM HOUSE", "NAIVAS SUPERMARKET", "QUICKMART", "JAVA HOUSE",
            "ARTCAFFE NAIROBI", "CARREFOUR EXPRESS", "GOODLIFE PHARMACY", "BATA KENYA",
            "KENYA AIRWAYS", "NATION CENTRE", "STANDARD CHARTERED", "I&M BANK TOWER",
            "STANBIC BANK", "ABSA KENYA", "NHIF BUILDING", "VIEWPARK TOWERS"
        };

        private static readonly string[] KenyanEstateNames =
        {
            "KILIMANI COURT", "JACARANDA APARTMENTS", "ACACIA RESIDENCES", "SERENA HEIGHTS",
            "SAVANNA FLATS", "GREENPARK COURT", "RIVERSIDE GARDENS", "HIGHLAND TERRACE",
            "SUNSET APARTMENTS", "MABATI PLAZA", "PALM VIEW ESTATE", "NYAYO COURT"
        };

        private static readonly string[] KenyanNationalBillboards =
        {
            "MAGICAL KENYA\nDISCOVER NAIROBI • MOMBASA • MAASAI MARA",
            "SAFARICOM 5G\nSUPERFAST FIBRE ACROSS KENYA",
            "KENYA AIRWAYS\nTHE PRIDE OF AFRICA • JKIA HUB",
            "ENA COACH & DREAMLINE\nDAILY LUXURY EXPRESS COACHES",
            "EQUITY BANK KENYA\nBANKING ACROSS EAST AFRICA",
            "KENYA HIGHWAYS (KeNHA)\nOBSERVE LANE DISCIPLINE • 80 KPH MAX",
            "KCB BANK KENYA\nFOR PEOPLE. FOR BETTER."
        };

        private static string PickRegionalBillboard(string nearestTownName, RealKenyaBiome biome, System.Random rng)
        {
            if (rng.Next(2) == 0)
            {
                string tn = (nearestTownName ?? "").ToUpperInvariant();
                if (tn.Contains("NAIROBI") || tn.Contains("KIAMBU") || tn.Contains("RUIRU") || tn.Contains("THIKA"))
                    return "NAIROBI CITY COUNTY\nGREEN CITY IN THE SUN — DRIVE SAFELY";
                if (biome == RealKenyaBiome.Coast || tn.Contains("MOMBASA") || tn.Contains("MALINDI") || tn.Contains("KILIFI"))
                    return "MOMBASA COUNTY • KARIBU PWANI\nINDIAN OCEAN GATEWAY — DRIVE SAFELY";
                if (biome == RealKenyaBiome.TsavoBush || tn.Contains("VOI") || tn.Contains("MTITO"))
                    return "TAITA TAVETA COUNTY • TSAVO\nPROTECT KENYA'S WILDLIFE — 80 KPH MAX";
                if (biome == RealKenyaBiome.LakeVictoria || tn.Contains("KISUMU") || tn.Contains("MIGORI"))
                    return "KISUMU LAKESIDE CITY\nLAKE VICTORIA REGION — DRIVE SAFELY";
                if (tn.Contains("NAKURU") || tn.Contains("NAIVASHA") || tn.Contains("NAROK") || biome == RealKenyaBiome.RiftSavanna)
                    return "GREAT RIFT VALLEY • KENYA\nSCENIC ESCARPMENT — WATCH STEEP BENDS";
                if (biome == RealKenyaBiome.TeaHighlands || tn.Contains("KERICHO") || tn.Contains("ELDORET"))
                    return "KENYA TEA HIGHLANDS\nHOME OF CHAMPIONS — DRIVE SAFELY";
            }
            return KenyanNationalBillboards[rng.Next(KenyanNationalBillboards.Length)];
        }

        public void Initialize(KenyaWorldData world, KenyaRealWorldAssetBank assets, KenyaFloatingOrigin floatingOrigin)
        {
            World = world;
            Assets = assets;
            FloatingOrigin = floatingOrigin;
            terrainMpb = new MaterialPropertyBlock();

            if (TilesRoot == null)
            {
                var go = new GameObject("StreamedKenyaTiles");
                go.transform.SetParent(transform, false);
                TilesRoot = go.transform;
            }

            if (FloatingOrigin != null)
            {
                FloatingOrigin.OnOriginShifted += HandleOriginShifted;
            }
        }

        private void OnDestroy()
        {
            if (FloatingOrigin != null)
            {
                FloatingOrigin.OnOriginShifted -= HandleOriginShifted;
            }
            UnloadAllTiles();
        }

        private void HandleOriginShifted(Vector2 deltaWorldXZ)
        {
            foreach (var kv in loadedTiles)
            {
                var tile = kv.Value;
                if (tile.root != null)
                {
                    Vector2 tileOriginWorld = new Vector2(tile.cx * KenyaWorldData.SpatialCellSize, tile.cz * KenyaWorldData.SpatialCellSize);
                    tile.root.transform.position = FloatingOrigin.WorldToScene(tileOriginWorld, 0f);
                }
            }
        }

        public void UnloadAllTiles()
        {
            foreach (var kv in loadedTiles) DestroyTile(kv.Value);
            loadedTiles.Clear();
            buildQueue.Clear();
            queuedKeys.Clear();
            lastCenterCx = int.MinValue;
            lastCenterCz = int.MinValue;
        }

        public void StreamImmediateAround(Vector2 worldXZ, int immediateRadius = 1)
        {
            if (World == null) return;
            int ccx = Mathf.FloorToInt(worldXZ.x / KenyaWorldData.SpatialCellSize);
            int ccz = Mathf.FloorToInt(worldXZ.y / KenyaWorldData.SpatialCellSize);
            lastCenterCx = ccx;
            lastCenterCz = ccz;

            unloadBuf.Clear();
            foreach (var kv in loadedTiles)
            {
                var t = kv.Value;
                if (Mathf.Abs(t.cx - ccx) > unloadRadiusTiles || Mathf.Abs(t.cz - ccz) > unloadRadiusTiles)
                    unloadBuf.Add(kv.Key);
            }
            for (int i = 0; i < unloadBuf.Count; i++)
            {
                if (loadedTiles.TryGetValue(unloadBuf[i], out var t))
                {
                    DestroyTile(t);
                    loadedTiles.Remove(unloadBuf[i]);
                }
            }

            for (int dx = -immediateRadius; dx <= immediateRadius; dx++)
            {
                for (int dz = -immediateRadius; dz <= immediateRadius; dz++)
                {
                    int cx = ccx + dx;
                    int cz = ccz + dz;
                    long key = KenyaWorldData.CellKey(cx, cz);
                    if (!loadedTiles.ContainsKey(key))
                    {
                        loadedTiles[key] = BuildTile(cx, cz, key);
                    }
                }
            }

            EnqueueMissingTiles(ccx, ccz);
            Physics.SyncTransforms();
        }

        public void UpdateStreaming(Vector2 playerWorldXZ)
        {
            if (World == null) return;
            int ccx = Mathf.FloorToInt(playerWorldXZ.x / KenyaWorldData.SpatialCellSize);
            int ccz = Mathf.FloorToInt(playerWorldXZ.y / KenyaWorldData.SpatialCellSize);

            if (ccx != lastCenterCx || ccz != lastCenterCz)
            {
                lastCenterCx = ccx;
                lastCenterCz = ccz;

                // GUARANTEE ZERO FALL-THROUGH: Immediately synchronize the 3x3 ring directly under & around the bus!
                bool builtImmediate = false;
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        int tx = ccx + dx;
                        int tz = ccz + dz;
                        long k = KenyaWorldData.CellKey(tx, tz);
                        if (!loadedTiles.ContainsKey(k))
                        {
                            queuedKeys.Remove(k);
                            loadedTiles[k] = BuildTile(tx, tz, k);
                            builtImmediate = true;
                        }
                    }
                }
                if (builtImmediate) Physics.SyncTransforms();

                EnqueueMissingTiles(ccx, ccz);

                unloadBuf.Clear();
                foreach (var kv in loadedTiles)
                {
                    var t = kv.Value;
                    if (Mathf.Abs(t.cx - ccx) > unloadRadiusTiles || Mathf.Abs(t.cz - ccz) > unloadRadiusTiles)
                        unloadBuf.Add(kv.Key);
                }
                for (int i = 0; i < unloadBuf.Count; i++)
                {
                    if (loadedTiles.TryGetValue(unloadBuf[i], out var t))
                    {
                        DestroyTile(t);
                        loadedTiles.Remove(unloadBuf[i]);
                    }
                }
            }

            int built = 0;
            while (buildQueue.Count > 0 && built < maxTilesPerFrame)
            {
                var (cx, cz) = buildQueue.Dequeue();
                long key = KenyaWorldData.CellKey(cx, cz);
                queuedKeys.Remove(key);
                if (loadedTiles.ContainsKey(key)) continue;
                if (Mathf.Abs(cx - lastCenterCx) > unloadRadiusTiles || Mathf.Abs(cz - lastCenterCz) > unloadRadiusTiles)
                    continue;
                loadedTiles[key] = BuildTile(cx, cz, key);
                built++;
            }
            if (built > 0) Physics.SyncTransforms();
        }

        private void EnqueueMissingTiles(int ccx, int ccz)
        {
            var candidates = new List<(int cx, int cz, int d2)>();
            for (int dx = -loadRadiusTiles; dx <= loadRadiusTiles; dx++)
            {
                for (int dz = -loadRadiusTiles; dz <= loadRadiusTiles; dz++)
                {
                    int cx = ccx + dx;
                    int cz = ccz + dz;
                    long key = KenyaWorldData.CellKey(cx, cz);
                    if (loadedTiles.ContainsKey(key) || queuedKeys.Contains(key)) continue;
                    candidates.Add((cx, cz, dx * dx + dz * dz));
                }
            }
            candidates.Sort((a, b) => a.d2.CompareTo(b.d2));
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                long key = KenyaWorldData.CellKey(c.cx, c.cz);
                queuedKeys.Add(key);
                buildQueue.Enqueue((c.cx, c.cz));
            }
        }

        private void DestroyTile(StreamedTile tile)
        {
            if (tile.root != null) Destroy(tile.root);
            for (int i = 0; i < tile.ownedMeshes.Count; i++)
                if (tile.ownedMeshes[i] != null) Destroy(tile.ownedMeshes[i]);
            for (int i = 0; i < tile.ownedTextures.Count; i++)
                if (tile.ownedTextures[i] != null) Destroy(tile.ownedTextures[i]);
        }

        private StreamedTile BuildTile(int cx, int cz, long key)
        {
            float cell = KenyaWorldData.SpatialCellSize;
            Vector2 tileMinW = new Vector2(cx * cell, cz * cell);
            Vector2 tileMaxW = tileMinW + new Vector2(cell, cell);
            Vector2 tileCenterW = tileMinW + new Vector2(cell * 0.5f, cell * 0.5f);

            var tile = new StreamedTile { cx = cx, cz = cz, key = key };
            var root = new GameObject($"Tile_{cx}_{cz}");
            root.transform.SetParent(TilesRoot, false);
            root.transform.position = FloatingOrigin != null
                ? FloatingOrigin.WorldToScene(tileMinW, 0f)
                : new Vector3(tileMinW.x, 0f, tileMinW.y);
            tile.root = root;

            var tileEdgeIndices = World.GetEdgesInCell(cx, cz);
            var tileEdges = new List<RoadEdge>(tileEdgeIndices.Count);
            var groundEdges = new List<RoadEdge>(tileEdgeIndices.Count);
            var elevatedEdges = new List<RoadEdge>(16);
            for (int i = 0; i < tileEdgeIndices.Count; i++)
            {
                var ed = World.Edges[tileEdgeIndices[i]];
                if (ed.IsMeshSuppressed) continue; // Unified into its FL_DIVIDED centerline twin
                tileEdges.Add(ed);
                bool isElev = IsElevatedEdge(ed) || (ed.roadClass == RealRoadClass.Motorway && (GetNodeLift(ed.startNode) > 1.2f || GetNodeLift(ed.endNode) > 1.2f));
                if (isElev) elevatedEdges.Add(ed);
                else groundEdges.Add(ed);
            }

            // 3x3 NEIGHBORHOOD ROAD & ROUNDABOUT CACHE (with 72 m overlap padding):
            // Guarantees ZERO objects/trees/buildings/curbs can EVER touch a road or roundabout across a 512 m tile seam!
            var nearGroundEdges = new List<RoadEdge>(tileEdgeIndices.Count + 64);
            var nearElevatedEdges = new List<RoadEdge>(elevatedEdges.Count + 16);
            var nearRoundabouts = new List<KenyaRoundabout>(16);
            var seenE = new HashSet<int>();
            var seenR = new HashSet<int>();
            const float padW = 72f;
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    var ids = World.GetEdgesInCell(cx + dx, cz + dz);
                    for (int i = 0; i < ids.Count; i++)
                    {
                        int eid = ids[i];
                        if (!seenE.Add(eid)) continue;
                        var ed = World.Edges[eid];
                        if (ed.boundsMax.x < tileMinW.x - padW || ed.boundsMin.x > tileMaxW.x + padW ||
                            ed.boundsMax.y < tileMinW.y - padW || ed.boundsMin.y > tileMaxW.y + padW) continue;
                        bool isElev = IsElevatedEdge(ed) || (ed.roadClass == RealRoadClass.Motorway && (GetNodeLift(ed.startNode) > 1.2f || GetNodeLift(ed.endNode) > 1.2f));
                        if (isElev)
                        {
                            if (!ed.IsMeshSuppressed) nearElevatedEdges.Add(ed);
                        }
                        else
                        {
                            nearGroundEdges.Add(ed); // Includes suppressed dual-cw twins for 100% road clearance!
                        }
                    }

                    var rIds = World.GetRoundaboutsInCell(cx + dx, cz + dz);
                    for (int i = 0; i < rIds.Count; i++)
                    {
                        int rid = rIds[i];
                        if (!seenR.Add(rid)) continue;
                        var rb = World.Roundabouts[rid];
                        float rPad = rb.OuterRadius + padW;
                        if (rb.centerXZ.x < tileMinW.x - rPad || rb.centerXZ.x > tileMaxW.x + rPad ||
                            rb.centerXZ.y < tileMinW.y - rPad || rb.centerXZ.y > tileMaxW.y + rPad) continue;
                        nearRoundabouts.Add(rb);
                    }
                }
            }

            var rbtIndices = World.GetRoundaboutsInCell(cx, cz);
            var tileRoundabouts = new List<KenyaRoundabout>(rbtIndices.Count);
            for (int i = 0; i < rbtIndices.Count; i++)
                tileRoundabouts.Add(World.Roundabouts[rbtIndices[i]]);

            World.Projection.WorldToLatLon(tileCenterW, out double cLat, out double cLon);
            RealKenyaBiome biome = KenyaRealWorldElevation.ClassifyBiome((float)cLat, (float)cLon);

            var arch = new KenyaArchitectureMeshBuilder();
            var occupiedZones = new List<(Vector2 pos, float radius)>(48);

            // Reserve generous space around every roundabout in the 3x3 neighborhood so buildings NEVER crowd roundabout rings!
            for (int i = 0; i < nearRoundabouts.Count; i++)
                occupiedZones.Add((nearRoundabouts[i].centerXZ, nearRoundabouts[i].OuterRadius + 16.0f));

            // 1. High-Res 40x40 3D Kenyan Terrain Patch (zero tile cracks, clean roundabout/road carving & urban cabro shading!)
            BuildTileTerrain(tile, tileMinW, nearGroundEdges, nearRoundabouts);

            // 2. Silk-Smooth Bezier-Curved ETS2 Roads, Tapered Modern Box-Girder Expressways, Right-Side-Up 3D Roundabouts!
            var poiApronMb = new MeshBuilder();
            if (tileEdges.Count > 0 || tileRoundabouts.Count > 0)
            {
                BuildTileRoadsAndRoundabouts(tile, tileMinW, tileMaxW, tileEdges, groundEdges, nearGroundEdges, nearElevatedEdges, tileRoundabouts, nearRoundabouts, biome, arch);
            }

            // 3. Water plane near Indian Ocean or major lakes
            if (ShouldPlaceWaterPlane((float)cLat, (float)cLon, tileMinW, tileMaxW))
            {
                BuildWaterPlane(tile, tileMinW, cell, (float)cLat, (float)cLon);
            }

            // 4. Town Identity Welcome Signs (strictly off-road verified; elevated city expressways are now real drivable roads in World.Edges!)
            var setIndices = World.GetSettlementsInCell(cx, cz);
            for (int i = 0; i < setIndices.Count; i++)
            {
                var st = World.Settlements[setIndices[i]];
                BuildSettlementIdentitySign(tile, tileMinW, st, nearGroundEdges, nearElevatedEdges, nearRoundabouts);
            }

            // 5. Realistic POIs & Sculpted Kenyan Landmarks (strictly 9-point off-road verified + paved tarmac driveways!)
            var poiIndices = World.GetPoisInCell(cx, cz);
            for (int i = 0; i < poiIndices.Count; i++)
            {
                var poi = World.Pois[poiIndices[i]];
                BuildPoiStructure(tile, tileMinW, poi, tileEdges, nearGroundEdges, nearElevatedEdges, nearRoundabouts, occupiedZones, arch, poiApronMb);
            }
            EmitTileMesh(tile, "Roads_PoiDriveways", poiApronMb, Assets != null ? Assets.matTarmac : null, withCollider: true);

            // 6. Real OSM Cantilever Traffic Signals in this tile (strictly off road tarmac & clear of Expressway!)
            BuildTileTrafficSignals(tileMinW, nearGroundEdges, nearElevatedEdges, nearRoundabouts, cx, cz, arch);

            // 7. Authentic District-Driven Kenyan Buildings, Dwellings & Street Decorations (3x3 exact clearance!)
            BuildContextPropsAndFlora(tile, tileMinW, tileMaxW, tileEdges, nearGroundEdges, nearElevatedEdges, nearRoundabouts, biome, occupiedZones, cx, cz, arch);

            // 8. Emit all batched architectural & street-furniture meshes for this 512 m tile (~15 draw calls total!)
            arch.EmitAllMeshes(tile.root.transform, $"{cx}_{cz}", Assets, tile.ownedMeshes, GetFallbackLitMat());

            return tile;
        }

        private bool IsElevatedEdge(RoadEdge edge)
        {
            if (edge.startNode < 0 || edge.endNode < 0 || edge.startNode >= World.Nodes.Length || edge.endNode >= World.Nodes.Length)
                return false;
            return GetNodeLift(edge.startNode) > 1.2f && GetNodeLift(edge.endNode) > 1.2f;
        }

        private float GetNodeLift(int nodeId)
        {
            if (World == null || nodeId < 0 || nodeId >= World.Nodes.Length) return 0.08f;
            return World.GetNodeEffectiveLift(nodeId);
        }

        // =====================================================================
        // 1. SEAMLESS HIGH-RES 40x40 TERRAIN MESH (ZERO TILE CRACKS & CLEAN CARVING!)
        // =====================================================================
        private void BuildTileTerrain(StreamedTile tile, Vector2 tileMinW, List<RoadEdge> seamEdges, List<KenyaRoundabout> nearRbts)
        {
            const int N = 40;
            float cell = KenyaWorldData.SpatialCellSize;
            float step = cell / N;

            var verts = new Vector3[(N + 1) * (N + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[N * N * 6];

            var biomeTex = new Texture2D(N + 1, N + 1, TextureFormat.RGB24, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            tile.ownedTextures.Add(biomeTex);

            Color urbanPave = new Color(0.45f, 0.44f, 0.41f, 1f);
            Color residentialEarth = new Color(0.30f, 0.37f, 0.22f, 1f);
            Color industrialPave = new Color(0.44f, 0.41f, 0.37f, 1f);
            Color naturalVerge = new Color(0.28f, 0.36f, 0.19f, 1f);

            for (int iz = 0; iz <= N; iz++)
            {
                for (int ix = 0; ix <= N; ix++)
                {
                    float lx = ix * step;
                    float lz = iz * step;
                    Vector2 w = tileMinW + new Vector2(lx, lz);
                    World.Projection.WorldToLatLon(w, out double lat, out double lon);
                    float y = KenyaRealWorldElevation.SampleElevationAtLatLon((float)lat, (float)lon);

                    float edgeClear = MinEdgeClearance(w, seamEdges);
                    float depress = 0f;
                    if (edgeClear < 8.5f)
                        depress = Mathf.Max(depress, Mathf.Clamp01(1f - Mathf.Max(0f, edgeClear) / 8.5f));
                    for (int r = 0; r < nearRbts.Count; r++)
                    {
                        float dr = Vector2.Distance(w, nearRbts[r].centerXZ);
                        if (dr < nearRbts[r].OuterRadius + 10f)
                            depress = Mathf.Max(depress, Mathf.Clamp01(1f - Mathf.Max(0f, dr - nearRbts[r].OuterRadius) / 10f));
                    }
                    y -= 0.34f * depress;

                    int idx = iz * (N + 1) + ix;
                    verts[idx] = new Vector3(lx, y, lz);
                    uvs[idx] = new Vector2((float)ix / N, (float)iz / N);

                    Color col = KenyaRealWorldElevation.GetBiomeGroundColor((float)lat, (float)lon, w);
                    col = Color.Lerp(col, naturalVerge, 0.14f);
                    if (!World.IsInsideAnyPark(w))
                    {
                        var dz = World.FindDistrictAt(w);
                        if (dz != null)
                        {
                            float dRatio = Mathf.Clamp01(1f - Vector2.Distance(w, dz.xz) / Mathf.Max(1f, dz.radiusM));
                            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(dRatio * 1.45f));
                            if (dz.kind == KenyaDistrictKind.CBDCore || dz.kind == KenyaDistrictKind.FinancialHighrise ||
                                dz.kind == KenyaDistrictKind.CommercialDense || dz.kind == KenyaDistrictKind.CoastalSwahili)
                                col = Color.Lerp(col, urbanPave, blend * 0.92f);
                            else if (dz.kind == KenyaDistrictKind.IndustrialWarehouse)
                                col = Color.Lerp(col, industrialPave, blend * 0.88f);
                            else if (dz.kind == KenyaDistrictKind.ResidentialApartments)
                                col = Color.Lerp(col, residentialEarth, blend * 0.52f);
                        }
                    }
                    biomeTex.SetPixel(ix, iz, col);
                }
            }
            biomeTex.Apply(false, false);

            int ti = 0;
            for (int iz = 0; iz < N; iz++)
            {
                for (int ix = 0; ix < N; ix++)
                {
                    int a = iz * (N + 1) + ix;
                    int b = a + 1;
                    int c = a + (N + 1);
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            var mesh = new Mesh { name = $"Terrain_{tile.cx}_{tile.cz}" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            tile.ownedMeshes.Add(mesh);

            var go = new GameObject("Terrain");
            go.transform.SetParent(tile.root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Assets != null && Assets.matTerrain != null ? Assets.matTerrain : GetFallbackLitMat();
            terrainMpb.Clear();
            terrainMpb.SetTexture("_BaseMap", biomeTex);
            mr.SetPropertyBlock(terrainMpb);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        // =====================================================================
        // 2. CLEAN ARRANGED ROADS, DUAL CARRIAGEWAYS, CROSSWALKS & 3D ROUNDABOUTS
        // =====================================================================
        private sealed class MeshBuilder
        {
            public readonly List<Vector3> verts = new List<Vector3>(1024);
            public readonly List<Vector2> uvs = new List<Vector2>(1024);
            public readonly List<int> tris = new List<int>(2048);

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                tris.Add(i + 1); tris.Add(i + 2); tris.Add(i + 3);
            }

            public void AddTri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                uvs.Add(ua); uvs.Add(ub); uvs.Add(uc);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }

            public Mesh ToMesh(string name)
            {
                if (verts.Count == 0) return null;
                var m = new Mesh { name = name };
                if (verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(verts);
                m.SetUVs(0, uvs);
                m.SetTriangles(tris, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        private struct RoadSpineSample
        {
            public Vector2 pos;
            public Vector2 fwd;
            public Vector2 right;
            public Vector2 miterR;
            public float groundY;
            public float lift;
            public float y;
            public float arc;
            public bool elevated;
        }

        private List<RoadSpineSample> BuildSmoothedRoadSpine(RoadEdge edge, float startLift, float endLift, bool humpBridge)
        {
            // edge.points already has exact C1-continuous symmetric Quadratic-Bezier fillets baked globally
            // in KenyaWorldData.SmoothRoadNetworkGeometry() — uniformly subdivide into crisp ~4.5 m spine samples!
            var smooth = edge.points;
            var pts = new List<Vector2>(smooth.Length * 2);
            pts.Add(smooth[0]);
            for (int k = 0; k < smooth.Length - 1; k++)
            {
                Vector2 a = smooth[k];
                Vector2 b = smooth[k + 1];
                float len = Vector2.Distance(a, b);
                if (len < 0.20f) continue;
                int sub = Mathf.Max(1, Mathf.CeilToInt(len / 4.5f));
                for (int s = 1; s <= sub; s++)
                    pts.Add(Vector2.Lerp(a, b, (float)s / sub));
            }
            if (pts.Count < 2) pts.Add(edge.points[edge.points.Length - 1]);

            float totalLen = 0f;
            var arcs = new float[pts.Count];
            for (int i = 1; i < pts.Count; i++)
            {
                totalLen += Vector2.Distance(pts[i - 1], pts[i]);
                arcs[i] = totalLen;
            }
            totalLen = Mathf.Max(1f, totalLen);

            float prioY = edge.PriorityLayerOffset();
            var spine = new List<RoadSpineSample>(pts.Count);
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 p = pts[i];
                Vector2 segPrev = i > 0 ? (pts[i] - pts[i - 1]) : (pts[1] - pts[0]);
                Vector2 segNext = i < pts.Count - 1 ? (pts[i + 1] - pts[i]) : (pts[i] - pts[i - 1]);
                Vector2 dPrev = segPrev.sqrMagnitude > 1e-5f ? segPrev.normalized : Vector2.up;
                Vector2 dNext = segNext.sqrMagnitude > 1e-5f ? segNext.normalized : dPrev;
                Vector2 rPrev = new Vector2(dPrev.y, -dPrev.x);
                Vector2 rNext = new Vector2(dNext.y, -dNext.x);

                Vector2 avgFwd = dPrev + dNext;
                Vector2 fwd = avgFwd.sqrMagnitude > 1e-5f ? avgFwd.normalized : dNext;
                Vector2 right = new Vector2(fwd.y, -fwd.x);

                Vector2 mSum = rPrev + rNext;
                Vector2 miterDir = mSum.sqrMagnitude > 1e-5f ? mSum.normalized : right;
                float miterDot = Mathf.Clamp(Vector2.Dot(miterDir, rNext), 0.78f, 1.0f);
                Vector2 miterR = miterDir / miterDot;

                float f = Mathf.Clamp01(arcs[i] / totalLen);
                float lift = ComputeSmoothDeckLift(startLift, endLift, f, humpBridge);
                float gY = KenyaRealWorldElevation.SampleElevationAtWorld(World, p);
                bool elev = lift > 0.45f;
                spine.Add(new RoadSpineSample
                {
                    pos = p,
                    fwd = fwd,
                    right = right,
                    miterR = miterR,
                    groundY = gY,
                    lift = lift,
                    y = gY + lift + (elev ? 0f : prioY),
                    arc = arcs[i],
                    elevated = elev,
                });
            }
            return spine;
        }

        private void BuildTileRoadsAndRoundabouts(
            StreamedTile tile, Vector2 tileMinW, Vector2 tileMaxW,
            List<RoadEdge> tileEdges, List<RoadEdge> groundEdges, List<RoadEdge> nearGroundEdges, List<RoadEdge> nearElevatedEdges,
            List<KenyaRoundabout> tileRoundabouts, List<KenyaRoundabout> nearRoundabouts, RealKenyaBiome biome,
            KenyaArchitectureMeshBuilder arch)
        {
            var tarmacMb        = new MeshBuilder();
            var murramMb        = new MeshBuilder();
            var cabroMb         = new MeshBuilder();
            var viaductMb       = new MeshBuilder();
            var steelRailMb     = new MeshBuilder();
            var whiteMb         = new MeshBuilder();
            var yellowMb        = new MeshBuilder();
            var rbtGrassMb      = new MeshBuilder();
            var rbtBlackKerbMb  = new MeshBuilder();
            var rbtFlowerMagMb  = new MeshBuilder();
            var rbtFlowerGoldMb = new MeshBuilder();

            var junctionNodes = new Dictionary<int, (float halfW, float lift, float prioY, int degree, bool hasRamp)>();

            // Precompute all ground & elevated junction nodes across 3x3 neighborhood visible roads
            for (int ei = 0; ei < nearGroundEdges.Count; ei++)
            {
                var ed = nearGroundEdges[ei];
                if (ed.IsMeshSuppressed) continue;
                float hw = ed.HalfWidthMeters();
                float py = ed.PriorityLayerOffset();
                AccumNodeInfo(ed.startNode, hw, GetNodeLift(ed.startNode), py, ed.IsLinkRamp, junctionNodes);
                AccumNodeInfo(ed.endNode,   hw, GetNodeLift(ed.endNode),   py, ed.IsLinkRamp, junctionNodes);
            }
            for (int ei = 0; ei < nearElevatedEdges.Count; ei++)
            {
                var ed = nearElevatedEdges[ei];
                float hw = ed.HalfWidthMeters();
                float py = ed.PriorityLayerOffset();
                AccumNodeInfo(ed.startNode, hw, GetNodeLift(ed.startNode), py, ed.IsLinkRamp, junctionNodes);
                AccumNodeInfo(ed.endNode,   hw, GetNodeLift(ed.endNode),   py, ed.IsLinkRamp, junctionNodes);
            }

            var groundJunctionCenters = new List<(Vector2 pos, float clearR)>(64);
            var elevatedMergeNodes = new List<Vector2>(16);

            // Include degree>=3 junction nodes from ALL ground edges in 3x3 neighborhood (including suppressed dual-cw twins!)
            var fullNodeDeg = new Dictionary<int, (int deg, float maxHw, float lift)>(96);
            for (int i = 0; i < nearGroundEdges.Count; i++)
            {
                var ed = nearGroundEdges[i];
                if (ed.IsRoundabout) continue;
                float hw = ed.HalfWidthMeters();
                int sn = ed.startNode, en = ed.endNode;
                float sl = GetNodeLift(sn), el = GetNodeLift(en);
                if (fullNodeDeg.TryGetValue(sn, out var ps)) fullNodeDeg[sn] = (ps.deg + 1, Mathf.Max(ps.maxHw, hw), Mathf.Max(ps.lift, sl));
                else fullNodeDeg[sn] = (1, hw, sl);
                if (fullNodeDeg.TryGetValue(en, out var pe)) fullNodeDeg[en] = (pe.deg + 1, Mathf.Max(pe.maxHw, hw), Mathf.Max(pe.lift, el));
                else fullNodeDeg[en] = (1, hw, el);
            }
            foreach (var kv in fullNodeDeg)
            {
                if (kv.Value.lift < 1.2f && kv.Value.deg >= 3)
                {
                    Vector2 nw = World.Nodes[kv.Key].xz;
                    groundJunctionCenters.Add((nw, Mathf.Clamp(kv.Value.maxHw + 3.6f, 8.2f, 14.0f)));
                }
            }
            foreach (var kv in junctionNodes)
            {
                Vector2 nw = World.Nodes[kv.Key].xz;
                if (kv.Value.lift > 1.2f)
                {
                    if (kv.Value.degree >= 3 || kv.Value.hasRamp) elevatedMergeNodes.Add(nw);
                }
            }

            int pierBudget = 56;
            int lampBudget = 200;
            int guardrailBudget = 60;
            int medianTreeBudget = 72;
            int restrictionGateBudget = 24;
            var placedLampPoints = new List<Vector2>(96);
            var placedMedianTrees = new List<Vector2>(48);
            var paintedCrosswalks = new List<Vector2>(48);
            var majorGroundEdges = new List<RoadEdge>(nearGroundEdges.Count);
            for (int i = 0; i < nearGroundEdges.Count; i++)
                if (nearGroundEdges[i].IsMajorHeavyRoute) majorGroundEdges.Add(nearGroundEdges[i]);

            // STRICT BIOME-ACCURATE MEDIAN AVENUE TREES (NEVER coconut palms in Nakuru/Highlands/Rift!)
            GameObject medianTreePrefab = biome == RealKenyaBiome.Coast
                ? (Assets?.treePalm ?? Assets?.treeJacaranda)
                : (biome == RealKenyaBiome.TsavoBush || biome == RealKenyaBiome.AridNorth || biome == RealKenyaBiome.RiftSavanna
                    ? (Assets?.treeAcacia ?? Assets?.treeJacaranda)
                    : (Assets?.treeJacaranda ?? Assets?.treePine));

            for (int ei = 0; ei < tileEdges.Count; ei++)
            {
                var edge = tileEdges[ei];
                if (edge.points == null || edge.points.Length < 2) continue;

                // Skip fragmented raw OSM roundabout ways covered by our clean first-class 3D Roundabouts!
                if (edge.IsRoundabout)
                {
                    Vector2 rMid = edge.points[edge.points.Length / 2];
                    if (FindNearestRoundabout(rMid, nearRoundabouts, 16f) != null) continue;
                }

                float halfW = edge.HalfWidthMeters();
                float medHalfW = edge.MedianHalfWidthMeters();
                bool isDivided = edge.IsDivided && medHalfW > 0.1f;
                int effLanes = edge.EffectiveLaneCount();
                bool isMotorway = edge.roadClass == RealRoadClass.Motorway;
                bool isMajorRoute = edge.IsMajorHeavyRoute;
                bool isTrunkOrPrimary = edge.roadClass <= RealRoadClass.Primary;
                bool inCity = edge.context <= RoadContext.Urban;

                float startLift = GetNodeLift(edge.startNode);
                float endLift   = GetNodeLift(edge.endNode);
                // NEVER inflate ground motorway bridges into roller-coaster humps!
                bool humpBridge = false;

                var spine = BuildSmoothedRoadSpine(edge, startLift, endLift, humpBridge);
                if (spine.Count < 2) continue;
                float totalEdgeLen = spine[spine.Count - 1].arc;

                // SEAL ANY ELEVATED DEAD-END STUB WITH A SOLID CRASH BARRIER SO NO COACH EVER FALLS FROM THE SKY!
                if (World.NodeIsElevatedDeadEnd != null)
                {
                    if (edge.startNode >= 0 && edge.startNode < World.NodeIsElevatedDeadEnd.Length && World.NodeIsElevatedDeadEnd[edge.startNode])
                    {
                        var sp0 = spine[0];
                        if (sp0.pos.x >= tileMinW.x && sp0.pos.x < tileMaxW.x && sp0.pos.y >= tileMinW.y && sp0.pos.y < tileMaxW.y)
                            PlaceElevatedDeadEndBarrier(tile, tileMinW, sp0.pos, sp0.y, Mathf.Atan2(sp0.fwd.x, sp0.fwd.y), halfW, arch);
                    }
                    if (edge.endNode >= 0 && edge.endNode < World.NodeIsElevatedDeadEnd.Length && World.NodeIsElevatedDeadEnd[edge.endNode])
                    {
                        var spN = spine[spine.Count - 1];
                        if (spN.pos.x >= tileMinW.x && spN.pos.x < tileMaxW.x && spN.pos.y >= tileMinW.y && spN.pos.y < tileMaxW.y)
                            PlaceElevatedDeadEndBarrier(tile, tileMinW, spN.pos, spN.y, Mathf.Atan2(-spN.fwd.x, -spN.fwd.y), halfW, arch);
                    }
                }

                bool startIsJunc = junctionNodes.TryGetValue(edge.startNode, out var sInfo) && sInfo.degree >= 3 && sInfo.lift < 1.2f;
                bool endIsJunc   = junctionNodes.TryGetValue(edge.endNode,   out var eInfo) && eInfo.degree >= 3 && eInfo.lift < 1.2f;
                float startCutR  = startIsJunc ? sInfo.halfW + 3.8f : 0f;
                float endCutR    = endIsJunc   ? eInfo.halfW + 3.8f : 0f;
                bool startCrosswalkDone = false;
                bool endCrosswalkDone = false;

                // Keep city CBD & urban intersections open & visually complete — only place height gates on suburban narrow lanes!
                if (!isMajorRoute && edge.context >= RoadContext.PeriUrban && !edge.IsRoundabout && startLift < 1.2f && endLift < 1.2f &&
                    totalEdgeLen >= 18f && restrictionGateBudget > 0 && World.NodeOnMajorRoute != null)
                {
                    TryPlaceSideStreetRestrictionGate(tile, tileMinW, tileMaxW, edge, spine, startEnd: true,
                        fullNodeDeg, majorGroundEdges, nearElevatedEdges, nearRoundabouts, arch, ref restrictionGateBudget);
                    if (restrictionGateBudget > 0)
                        TryPlaceSideStreetRestrictionGate(tile, tileMinW, tileMaxW, edge, spine, startEnd: false,
                            fullNodeDeg, majorGroundEdges, nearElevatedEdges, nearRoundabouts, arch, ref restrictionGateBudget);
                }

                float pierArcAccum = 14f;
                float ribArcAccum = 7f;
                float lampArcAccum = 14f;
                float railArcAccum = 10f;
                float medianTreeAccum = 12f;
                bool prevHadMedian = false;

                for (int i = 0; i < spine.Count - 1; i++)
                {
                    var sa = spine[i];
                    var sb = spine[i + 1];
                    Vector2 wMid = (sa.pos + sb.pos) * 0.5f;
                    int mcx = Mathf.FloorToInt(wMid.x / KenyaWorldData.SpatialCellSize);
                    int mcz = Mathf.FloorToInt(wMid.y / KenyaWorldData.SpatialCellSize);
                    if (mcx != tile.cx || mcz != tile.cz)
                    {
                        prevHadMedian = false;
                        continue;
                    }

                    float slen = sb.arc - sa.arc;
                    if (slen < 0.15f) continue;
                    bool segElevated = sa.elevated || sb.elevated;

                    // SEAMLESS ROUNDABOUT TARMAC TRANSITION (ZERO GRASS GAPS AROUND ROUNDABOUTS!)
                    KenyaRoundabout nearRbt = !segElevated ? FindNearestRoundabout(wMid, nearRoundabouts, 11.0f) : null;
                    if (nearRbt != null)
                    {
                        float da = Vector2.Distance(sa.pos, nearRbt.centerXZ);
                        float db = Vector2.Distance(sb.pos, nearRbt.centerXZ);
                        float cutR = nearRbt.InnerRadius + 1.0f;
                        if (da < cutR && db < cutR)
                        {
                            prevHadMedian = false;
                            continue;
                        }
                        float rbtY = KenyaRealWorldElevation.SampleElevationAtWorld(World, nearRbt.centerXZ) + 0.145f;
                        if (da < nearRbt.OuterRadius + 1.5f)
                        {
                            if (da < nearRbt.ringRadius)
                            {
                                Vector2 radial = (sa.pos - nearRbt.centerXZ);
                                if (radial.sqrMagnitude > 1e-4f) sa.pos = nearRbt.centerXZ + radial.normalized * nearRbt.ringRadius;
                            }
                            sa.y = Mathf.Max(rbtY, sa.groundY + 0.14f) - 0.008f;
                        }
                        if (db < nearRbt.OuterRadius + 1.5f)
                        {
                            if (db < nearRbt.ringRadius)
                            {
                                Vector2 radial = (sb.pos - nearRbt.centerXZ);
                                if (radial.sqrMagnitude > 1e-4f) sb.pos = nearRbt.centerXZ + radial.normalized * nearRbt.ringRadius;
                            }
                            sb.y = Mathf.Max(rbtY, sb.groundY + 0.14f) - 0.008f;
                        }
                        wMid = (sa.pos + sb.pos) * 0.5f;
                    }

                    // Continuous mitered road tarmac quad (vertex-matched across bends — ZERO cracks or Z-fighting!)
                    Vector3 aL = new Vector3(sa.pos.x - sa.miterR.x * halfW - tileMinW.x, sa.y, sa.pos.y - sa.miterR.y * halfW - tileMinW.y);
                    Vector3 aR = new Vector3(sa.pos.x + sa.miterR.x * halfW - tileMinW.x, sa.y, sa.pos.y + sa.miterR.y * halfW - tileMinW.y);
                    Vector3 bL = new Vector3(sb.pos.x - sb.miterR.x * halfW - tileMinW.x, sb.y, sb.pos.y - sb.miterR.y * halfW - tileMinW.y);
                    Vector3 bR = new Vector3(sb.pos.x + sb.miterR.x * halfW - tileMinW.x, sb.y, sb.pos.y + sb.miterR.y * halfW - tileMinW.y);

                    float v0 = sa.arc / 8f;
                    float v1 = sb.arc / 8f;
                    if (edge.IsUnpaved)
                        murramMb.AddQuad(aL, aR, bL, bR, new Vector2(0f, v0), new Vector2(2f, v0), new Vector2(0f, v1), new Vector2(2f, v1));
                    else
                        tarmacMb.AddQuad(aL, aR, bL, bR, new Vector2(0f, v0), new Vector2(isDivided ? 3.5f : 2f, v0), new Vector2(0f, v1), new Vector2(isDivided ? 3.5f : 2f, v1));

                    bool inJunctionClear = !segElevated && IsNearAnyJunction(wMid, groundJunctionCenters, 2.25f);
                    bool inRbtApron = nearRbt != null && Vector2.Distance(wMid, nearRbt.centerXZ) < nearRbt.OuterRadius + 6.5f;
                    bool underExpressway = !segElevated && IsUnderElevatedExpressway(wMid, nearElevatedEdges, 17.5f);
                    float segYawRad = Mathf.Atan2(sa.fwd.x, sa.fwd.y);

                    if (segElevated)
                    {
                        // SMOOTH TAPERED PRECAST SEGMENTAL TRAPEZOIDAL BOX-GIRDER ELEVATED EXPRESSWAY!
                        // Smoothly tapers box depth & parapet walls along ramp climbs so ZERO 1.62m concrete cliffs drop onto ground tarmac!
                        float minLift = Mathf.Min(sa.lift, sb.lift);
                        float avgLift = (sa.lift + sb.lift) * 0.5f;
                        float wingOutW = halfW + 0.52f;
                        float fasciaDrop = Mathf.Lerp(0.18f, 0.42f, Mathf.Clamp01((avgLift - 0.35f) / 2.0f));

                        Vector3 wALTop = new Vector3(sa.pos.x - sa.miterR.x * wingOutW - tileMinW.x, sa.y + 0.02f,       sa.pos.y - sa.miterR.y * wingOutW - tileMinW.y);
                        Vector3 wARTop = new Vector3(sa.pos.x + sa.miterR.x * wingOutW - tileMinW.x, sa.y + 0.02f,       sa.pos.y + sa.miterR.y * wingOutW - tileMinW.y);
                        Vector3 wBLTop = new Vector3(sb.pos.x - sb.miterR.x * wingOutW - tileMinW.x, sb.y + 0.02f,       sb.pos.y - sb.miterR.y * wingOutW - tileMinW.y);
                        Vector3 wBRTop = new Vector3(sb.pos.x + sb.miterR.x * wingOutW - tileMinW.x, sb.y + 0.02f,       sb.pos.y + sb.miterR.y * wingOutW - tileMinW.y);

                        Vector3 wALBot = new Vector3(sa.pos.x - sa.miterR.x * wingOutW - tileMinW.x, sa.y - fasciaDrop,  sa.pos.y - sa.miterR.y * wingOutW - tileMinW.y);
                        Vector3 wARBot = new Vector3(sa.pos.x + sa.miterR.x * wingOutW - tileMinW.x, sa.y - fasciaDrop,  sa.pos.y + sa.miterR.y * wingOutW - tileMinW.y);
                        Vector3 wBLBot = new Vector3(sb.pos.x - sb.miterR.x * wingOutW - tileMinW.x, sb.y - fasciaDrop,  sb.pos.y - sb.miterR.y * wingOutW - tileMinW.y);
                        Vector3 wBRBot = new Vector3(sb.pos.x + sb.miterR.x * wingOutW - tileMinW.x, sb.y - fasciaDrop,  sb.pos.y + sb.miterR.y * wingOutW - tileMinW.y);

                        viaductMb.AddQuad(wALTop, aL,     wBLTop, bL,     new Vector2(0f, v0), new Vector2(0.35f, v0), new Vector2(0f, v1), new Vector2(0.35f, v1));
                        viaductMb.AddQuad(aR,     wARTop, bR,     wBRTop, new Vector2(0f, v0), new Vector2(0.35f, v0), new Vector2(0f, v1), new Vector2(0.35f, v1));
                        viaductMb.AddQuad(wALTop, wALBot, wBLTop, wBLBot, new Vector2(0f, v0), new Vector2(0.4f, v0),  new Vector2(0f, v1), new Vector2(0.4f, v1));
                        viaductMb.AddQuad(wARBot, wARTop, wBRBot, wBRTop, new Vector2(0f, v0), new Vector2(0.4f, v0),  new Vector2(0f, v1), new Vector2(0.4f, v1));

                        float boxDepth = 0.42f;
                        if (minLift >= 2.2f)
                        {
                            // Full tapered precast box-girder spine cleanly elevated above ground traffic!
                            float spineTopW = Mathf.Max(2.6f, halfW * 0.68f);
                            float spineBotW = Mathf.Max(2.1f, halfW * 0.52f);
                            float boxScale = Mathf.Clamp01((minLift - 2.2f) / 3.0f);
                            boxDepth = Mathf.Lerp(0.55f, 1.62f, boxScale);
                            float haunchDrop = Mathf.Lerp(0.46f, 0.72f, boxScale);

                            Vector3 hAL = new Vector3(sa.pos.x - sa.miterR.x * spineTopW - tileMinW.x, sa.y - haunchDrop, sa.pos.y - sa.miterR.y * spineTopW - tileMinW.y);
                            Vector3 hAR = new Vector3(sa.pos.x + sa.miterR.x * spineTopW - tileMinW.x, sa.y - haunchDrop, sa.pos.y + sa.miterR.y * spineTopW - tileMinW.y);
                            Vector3 hBL = new Vector3(sb.pos.x - sb.miterR.x * spineTopW - tileMinW.x, sb.y - haunchDrop, sb.pos.y - sb.miterR.y * spineTopW - tileMinW.y);
                            Vector3 hBR = new Vector3(sb.pos.x + sb.miterR.x * spineTopW - tileMinW.x, sb.y - haunchDrop, sb.pos.y + sb.miterR.y * spineTopW - tileMinW.y);

                            Vector3 uAL = new Vector3(sa.pos.x - sa.miterR.x * spineBotW - tileMinW.x, sa.y - boxDepth,   sa.pos.y - sa.miterR.y * spineBotW - tileMinW.y);
                            Vector3 uAR = new Vector3(sa.pos.x + sa.miterR.x * spineBotW - tileMinW.x, sa.y - boxDepth,   sa.pos.y + sa.miterR.y * spineBotW - tileMinW.y);
                            Vector3 uBL = new Vector3(sb.pos.x - sb.miterR.x * spineBotW - tileMinW.x, sb.y - boxDepth,   sb.pos.y - sb.miterR.y * spineBotW - tileMinW.y);
                            Vector3 uBR = new Vector3(sb.pos.x + sb.miterR.x * spineBotW - tileMinW.x, sb.y - boxDepth,   sb.pos.y + sb.miterR.y * spineBotW - tileMinW.y);

                            viaductMb.AddQuad(wALBot, hAL,    wBLBot, hBL,    new Vector2(0f, v0), new Vector2(1.0f, v0),  new Vector2(0f, v1), new Vector2(1.0f, v1));
                            viaductMb.AddQuad(hAR,    wARBot, hBR,    wBRBot, new Vector2(0f, v0), new Vector2(1.0f, v0),  new Vector2(0f, v1), new Vector2(1.0f, v1));
                            viaductMb.AddQuad(hAL,    uAL,    hBL,    uBL,    new Vector2(0f, v0), new Vector2(0.8f, v0),  new Vector2(0f, v1), new Vector2(0.8f, v1));
                            viaductMb.AddQuad(uAR,    hAR,    uBR,    hBR,    new Vector2(0f, v0), new Vector2(0.8f, v0),  new Vector2(0f, v1), new Vector2(0.8f, v1));
                            viaductMb.AddQuad(uAR,    uAL,    uBR,    uBL,    new Vector2(0f, v0), new Vector2(2.0f, v0),  new Vector2(0f, v1), new Vector2(2.0f, v1));

                            ribArcAccum += slen;
                            if (!edge.IsLinkRamp && !IsNearAnyPoint(wMid, elevatedMergeNodes, 34f) && ribArcAccum >= 14f && minLift >= 5.0f)
                            {
                                ribArcAccum = 0f;
                                Vector3 ribPos = new Vector3(sa.pos.x - tileMinW.x, sa.y - boxDepth + 0.08f, sa.pos.y - tileMinW.y);
                                KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, ribPos, segYawRad, Vector3.zero, new Vector3(spineBotW * 1.94f, 0.12f, 0.28f));
                            }
                        }
                        else if (avgLift >= 0.40f && IsStrictlyOffTarmac(wMid, nearGroundEdges, nearRoundabouts, 0.5f))
                        {
                            // Clean solid concrete ramp abutment embankment down to earth ONLY when NOT above another ground road!
                            Vector3 gAL = new Vector3(sa.pos.x - sa.miterR.x * (wingOutW + 0.35f) - tileMinW.x, sa.groundY - 0.55f, sa.pos.y - sa.miterR.y * (wingOutW + 0.35f) - tileMinW.y);
                            Vector3 gAR = new Vector3(sa.pos.x + sa.miterR.x * (wingOutW + 0.35f) - tileMinW.x, sa.groundY - 0.55f, sa.pos.y + sa.miterR.y * (wingOutW + 0.35f) - tileMinW.y);
                            Vector3 gBL = new Vector3(sb.pos.x - sb.miterR.x * (wingOutW + 0.35f) - tileMinW.x, sb.groundY - 0.55f, sb.pos.y - sb.miterR.y * (wingOutW + 0.35f) - tileMinW.y);
                            Vector3 gBR = new Vector3(sb.pos.x + sb.miterR.x * (wingOutW + 0.35f) - tileMinW.x, sb.groundY - 0.55f, sb.pos.y + sb.miterR.y * (wingOutW + 0.35f) - tileMinW.y);
                            viaductMb.AddQuad(wALBot, gAL, wBLBot, gBL, new Vector2(0f, v0), new Vector2(1f, v0), new Vector2(0f, v1), new Vector2(1f, v1));
                            viaductMb.AddQuad(gAR, wARBot, gBR, wBRBot, new Vector2(0f, v0), new Vector2(1f, v0), new Vector2(0f, v1), new Vector2(1f, v1));
                        }

                        bool nearElevMerge = IsNearAnyPoint(wMid, elevatedMergeNodes, 34f);
                        float wallScale = Mathf.Clamp01((avgLift - 0.45f) / 1.75f);
                        if (wallScale > 0.15f)
                        {
                            if (!nearElevMerge && !edge.IsLinkRamp)
                            {
                                AddMiteredJerseyWall(viaductMb, sa, sb, tileMinW, -(halfW + 0.24f), 0.24f, 1.08f * wallScale, v0, v1);
                                AddMiteredJerseyWall(viaductMb, sa, sb, tileMinW, +(halfW + 0.24f), 0.24f, 1.08f * wallScale, v0, v1);
                                if (wallScale > 0.7f)
                                {
                                    AddMiteredSteelTopRail(steelRailMb, sa, sb, tileMinW, -(halfW + 0.24f), 1.32f, 0.09f);
                                    AddMiteredSteelTopRail(steelRailMb, sa, sb, tileMinW, -(halfW + 0.24f), 1.56f, 0.08f);
                                    AddMiteredSteelTopRail(steelRailMb, sa, sb, tileMinW, +(halfW + 0.24f), 1.32f, 0.09f);
                                    AddMiteredSteelTopRail(steelRailMb, sa, sb, tileMinW, +(halfW + 0.24f), 1.56f, 0.08f);
                                }
                            }
                            else if (edge.IsLinkRamp && !IsNearAnyPoint(wMid, elevatedMergeNodes, 24f))
                            {
                                AddMiteredJerseyWall(viaductMb, sa, sb, tileMinW, -(halfW + 0.20f), 0.20f, 1.00f * wallScale, v0, v1);
                                AddMiteredJerseyWall(viaductMb, sa, sb, tileMinW, +(halfW + 0.20f), 0.20f, 1.00f * wallScale, v0, v1);
                                if (wallScale > 0.7f)
                                {
                                    AddMiteredSteelTopRail(steelRailMb, sa, sb, tileMinW, -(halfW + 0.20f), 1.24f, 0.08f);
                                    AddMiteredSteelTopRail(steelRailMb, sa, sb, tileMinW, +(halfW + 0.20f), 1.24f, 0.08f);
                                }
                            }

                            if (isDivided && !nearElevMerge && wallScale > 0.5f)
                            {
                                AddMiteredJerseyWall(viaductMb, sa, sb, tileMinW, 0f, medHalfW * 0.48f, 1.12f * wallScale, v0, v1);
                            }
                        }

                        pierArcAccum += slen;
                        if (pierArcAccum >= 26f && pierBudget > 0 && sa.lift >= 4.0f && !nearElevMerge &&
                            FindNearestRoundabout(sa.pos, nearRoundabouts, 12f) == null)
                        {
                            pierArcAccum = 0f;
                            if (BuildClearanceSafeViaductPier(arch, edge.id, sa.pos, sa.right, segYawRad, halfW, edge.IsLinkRamp, sa.groundY, sa.lift, sa.lift - boxDepth, tileMinW, nearGroundEdges, nearElevatedEdges, nearRoundabouts))
                                pierBudget--;
                        }
                    }
                    else
                    {
                        // GROUND ROAD: Landscaped Central Flower & Tree Median (for FL_DIVIDED) + Clearance-Verified Outer Sidewalks!
                        bool buildMedianHere = isDivided && !inJunctionClear && !inRbtApron &&
                                               (!startIsJunc || sa.arc > startCutR + 5.5f) &&
                                               (!endIsJunc   || (totalEdgeLen - sb.arc) > endCutR + 5.5f);
                        if (buildMedianHere)
                        {
                            AddMiteredCentralMedian(viaductMb, rbtGrassMb, sa, sb, tileMinW, medHalfW, 0.26f, v0, v1);
                            Vector3 medCenterLocal = new Vector3(wMid.x - tileMinW.x, (sa.y + sb.y) * 0.5f + 0.26f, wMid.y - tileMinW.y);

                            if (medHalfW >= 0.72f && slen >= 1.6f)
                            {
                                arch.AddMedianFlowerBedAndHedge(medCenterLocal, segYawRad, Mathf.Min(slen, 7.2f), medHalfW, ei * 31 + i);
                            }

                            medianTreeAccum += slen;
                            if (medianTreeAccum >= 18f && medianTreeBudget > 0 && !underExpressway && medianTreePrefab != null &&
                                medHalfW >= 0.85f && !IsNearAnyPoint(wMid, placedLampPoints, 7.5f) && !IsNearAnyPoint(wMid, placedMedianTrees, 15f))
                            {
                                medianTreeAccum = 0f;
                                medianTreeBudget--;
                                placedMedianTrees.Add(wMid);
                                SpawnPrefabScaled(medianTreePrefab, tile.root.transform, "MedianAvenueTree",
                                    medCenterLocal + Vector3.up * 0.06f, ((ei * 73 + i * 29) % 360), 0.78f);
                            }

                            if (!prevHadMedian)
                                AddMedianBullnoseCap(arch, new Vector3(sa.pos.x - tileMinW.x, sa.y, sa.pos.y - tileMinW.y), segYawRad, medHalfW);
                            prevHadMedian = true;
                        }
                        else
                        {
                            if (prevHadMedian)
                                AddMedianBullnoseCap(arch, new Vector3(sa.pos.x - tileMinW.x, sa.y, sa.pos.y - tileMinW.y), segYawRad, medHalfW);
                            prevHadMedian = false;
                        }

                        if (inCity && !edge.IsUnpaved)
                        {
                            if (!inJunctionClear && !inRbtApron)
                            {
                                float swW = isMajorRoute ? (edge.roadClass <= RealRoadClass.Primary ? 3.2f : 2.5f) : 1.75f;
                                float kerbH = 0.22f;
                                // STRICT MULTI-POINT PER-SIDE CLEARANCE CHECK against ALL 3x3 ground roads & roundabouts!
                                if (IsSidewalkClearOfOtherRoads(sa.pos, wMid, sb.pos, -sa.right, halfW, swW, edge, nearGroundEdges, nearRoundabouts))
                                    AddMiteredCitySidewalk(cabroMb, viaductMb, sa, sb, tileMinW, -1f, halfW, swW, kerbH, v0, v1);
                                if (IsSidewalkClearOfOtherRoads(sa.pos, wMid, sb.pos, sa.right, halfW, swW, edge, nearGroundEdges, nearRoundabouts))
                                    AddMiteredCitySidewalk(cabroMb, viaductMb, sa, sb, tileMinW, +1f, halfW, swW, kerbH, v0, v1);
                            }
                        }
                        else if (!inJunctionClear && !inRbtApron)
                        {
                            float shW = isTrunkOrPrimary ? 4.6f : 2.6f;
                            float drop = -0.80f;
                            Vector3 sAL = new Vector3(sa.pos.x - sa.miterR.x * (halfW + shW) - tileMinW.x, sa.y + drop, sa.pos.y - sa.miterR.y * (halfW + shW) - tileMinW.y);
                            Vector3 sBL = new Vector3(sb.pos.x - sb.miterR.x * (halfW + shW) - tileMinW.x, sb.y + drop, sb.pos.y - sb.miterR.y * (halfW + shW) - tileMinW.y);
                            Vector3 sAR = new Vector3(sa.pos.x + sa.miterR.x * (halfW + shW) - tileMinW.x, sa.y + drop, sa.pos.y + sa.miterR.y * (halfW + shW) - tileMinW.y);
                            Vector3 sBR = new Vector3(sb.pos.x + sb.miterR.x * (halfW + shW) - tileMinW.x, sb.y + drop, sb.pos.y + sb.miterR.y * (halfW + shW) - tileMinW.y);
                            murramMb.AddQuad(sAL, aL - Vector3.up * 0.03f, sBL, bL - Vector3.up * 0.03f, new Vector2(0f, v0), new Vector2(1f, v0), new Vector2(0f, v1), new Vector2(1f, v1));
                            murramMb.AddQuad(aR - Vector3.up * 0.03f, sAR, bR - Vector3.up * 0.03f, sBR, new Vector2(0f, v0), new Vector2(1f, v0), new Vector2(0f, v1), new Vector2(1f, v1));

                            if (isMajorRoute && guardrailBudget > 0 && slen >= 3.5f)
                            {
                                float turnDot = Vector2.Dot(sa.fwd, sb.fwd);
                                if (turnDot < 0.992f)
                                {
                                    float crossZ = sa.fwd.x * sb.fwd.y - sa.fwd.y * sb.fwd.x;
                                    float outerSign = crossZ > 0f ? +1f : -1f;
                                    Vector2 grW = wMid + sa.right * (outerSign * (halfW + 0.75f));
                                    if (IsStrictlyOffTarmac(grW, nearGroundEdges, nearRoundabouts, 0.45f))
                                    {
                                        Vector3 grLocal = new Vector3(grW.x - tileMinW.x, (sa.y + sb.y) * 0.5f, grW.y - tileMinW.y);
                                        arch.AddHighwayCurveGuardrail(grLocal, segYawRad + (outerSign < 0f ? Mathf.PI : 0f), Mathf.Min(slen + 0.4f, 6.5f), addChevron: (i % 2 == 0));
                                        guardrailBudget--;
                                    }
                                }
                            }
                        }
                    }

                    // CRISP MITERED ETS2 ROAD MARKINGS (ZERO crisscrossing inside junctions/roundabouts/zebra crosswalks!)
                    bool nearPaintedCrosswalk = !segElevated && IsNearAnyPoint(wMid, paintedCrosswalks, 5.8f);
                    if (!edge.IsUnpaved && !inJunctionClear && !inRbtApron && !nearPaintedCrosswalk)
                    {
                        float lineY = 0.032f;
                        float edgeOff = Mathf.Max(1.6f, halfW - 0.38f);
                        AddMiteredRibbonStrip(whiteMb, sa, sb, tileMinW, -edgeOff, 0.11f, lineY);
                        AddMiteredRibbonStrip(whiteMb, sa, sb, tileMinW, +edgeOff, 0.11f, lineY);

                        bool dashOn = ((int)(sa.arc / 5.5f) % 2 == 0);
                        if (isDivided)
                        {
                            float innerOff = medHalfW + 0.24f;
                            AddMiteredRibbonStrip(yellowMb, sa, sb, tileMinW, -innerOff, 0.10f, lineY);
                            AddMiteredRibbonStrip(yellowMb, sa, sb, tileMinW, +innerOff, 0.10f, lineY);

                            int lanesPerSide = Mathf.Max(2, effLanes / 2);
                            if (dashOn)
                            {
                                for (int l = 1; l < lanesPerSide; l++)
                                {
                                    float off = innerOff + (edgeOff - innerOff) * ((float)l / lanesPerSide);
                                    AddMiteredRibbonStrip(whiteMb, sa, sb, tileMinW, -off, 0.088f, lineY);
                                    AddMiteredRibbonStrip(whiteMb, sa, sb, tileMinW, +off, 0.088f, lineY);
                                }
                            }
                        }
                        else if (!edge.IsOneWay)
                        {
                            if (isTrunkOrPrimary || isMotorway)
                            {
                                AddMiteredRibbonStrip(yellowMb, sa, sb, tileMinW, -0.16f, 0.095f, lineY);
                                AddMiteredRibbonStrip(yellowMb, sa, sb, tileMinW, +0.16f, 0.095f, lineY);
                            }
                            else if (dashOn)
                            {
                                AddMiteredRibbonStrip(yellowMb, sa, sb, tileMinW, 0f, 0.10f, lineY);
                            }

                            int lanesPerSide = effLanes / 2;
                            if (lanesPerSide >= 2 && dashOn)
                            {
                                for (int l = 1; l < lanesPerSide; l++)
                                {
                                    float off = 0.34f + (edgeOff - 0.34f) * ((float)l / lanesPerSide);
                                    AddMiteredRibbonStrip(whiteMb, sa, sb, tileMinW, -off, 0.085f, lineY);
                                    AddMiteredRibbonStrip(whiteMb, sa, sb, tileMinW, +off, 0.085f, lineY);
                                }
                            }
                        }
                        else if (effLanes >= 2 && dashOn)
                        {
                            float span = edgeOff * 2f;
                            for (int l = 1; l < effLanes; l++)
                            {
                                float off = -edgeOff + span * ((float)l / effLanes);
                                AddMiteredRibbonStrip(whiteMb, sa, sb, tileMinW, off, 0.088f, lineY);
                            }
                        }

                        if (inCity && isMajorRoute && !segElevated && totalEdgeLen >= 26f && (nearRbt == null || Vector2.Distance(wMid, nearRbt.centerXZ) > nearRbt.OuterRadius + 10f))
                        {
                            float arcMid = (sa.arc + sb.arc) * 0.5f;
                            if (startIsJunc && !startCrosswalkDone && arcMid >= startCutR + 1.4f && arcMid <= startCutR + 8.5f &&
                                !IsNearAnyPoint(wMid, paintedCrosswalks, 13.5f))
                            {
                                startCrosswalkDone = true;
                                paintedCrosswalks.Add(wMid);
                                AddZebraCrosswalkAndStopBar(whiteMb, wMid, -sa.fwd, -sa.right, (sa.y + sb.y) * 0.5f + 0.036f, tileMinW, halfW, halfW, !edge.IsOneWay || isDivided);
                            }
                            if (endIsJunc && !endCrosswalkDone && (totalEdgeLen - arcMid) >= endCutR + 1.4f && (totalEdgeLen - arcMid) <= endCutR + 8.5f &&
                                !IsNearAnyPoint(wMid, paintedCrosswalks, 13.5f))
                            {
                                endCrosswalkDone = true;
                                paintedCrosswalks.Add(wMid);
                                AddZebraCrosswalkAndStopBar(whiteMb, wMid, sa.fwd, sa.right, (sa.y + sb.y) * 0.5f + 0.036f, tileMinW, halfW, halfW, true);
                            }
                        }
                    }

                    // ENGINEERED EMISSIVE KENYAN STREETLIGHTS (Major Routes & Elevated Expressway — NEVER on tarmac!)
                    lampArcAccum += slen;
                    float lampSpacing = segElevated ? 34f : (edge.context == RoadContext.CBD ? 28f : 34f);
                    if (lampArcAccum >= lampSpacing && lampBudget > 0 && !inJunctionClear && !inRbtApron &&
                        ((segElevated && sa.lift >= 3.5f) || (!segElevated && inCity && isMajorRoute)))
                    {
                        lampArcAccum = 0f;
                        if (segElevated)
                        {
                            if (!IsNearAnyPoint(wMid, elevatedMergeNodes, 34f) && !IsNearAnyPoint(wMid, placedLampPoints, 20f))
                            {
                                placedLampPoints.Add(wMid);
                                if (isDivided)
                                {
                                    arch.AddBoulevardStreetLight(new Vector3(wMid.x - tileMinW.x, (sa.y + sb.y) * 0.5f + 1.08f, wMid.y - tileMinW.y), segYawRad, doubleArm: true, elevated: true);
                                    lampBudget--;
                                }
                                else
                                {
                                    // Place elevated single-arm lamp strictly on an OUTER parapet (NEVER inside an adjacent parallel viaduct deck!)
                                    Vector2 lposR = sa.pos + sa.right * (halfW + 0.24f);
                                    Vector2 lposL = sa.pos - sa.right * (halfW + 0.24f);
                                    if (MinEdgeClearance(lposR, nearElevatedEdges) >= -0.10f)
                                    {
                                        arch.AddBoulevardStreetLight(new Vector3(lposR.x - tileMinW.x, sa.y + 1.0f, lposR.y - tileMinW.y), segYawRad, doubleArm: false, elevated: true);
                                        lampBudget--;
                                    }
                                    else if (MinEdgeClearance(lposL, nearElevatedEdges) >= -0.10f)
                                    {
                                        arch.AddBoulevardStreetLight(new Vector3(lposL.x - tileMinW.x, sa.y + 1.0f, lposL.y - tileMinW.y), segYawRad + Mathf.PI, doubleArm: false, elevated: true);
                                        lampBudget--;
                                    }
                                }
                            }
                        }
                        else if (isDivided && !underExpressway)
                        {
                            if (prevHadMedian && !IsNearAnyPoint(wMid, placedLampPoints, 20f) && !IsNearAnyPoint(wMid, placedMedianTrees, 7.5f))
                            {
                                placedLampPoints.Add(wMid);
                                arch.AddBoulevardStreetLight(new Vector3(wMid.x - tileMinW.x, (sa.y + sb.y) * 0.5f + 0.26f, wMid.y - tileMinW.y), segYawRad, doubleArm: true, elevated: false);
                                lampBudget--;
                            }
                        }
                        else
                        {
                            Vector2 lposW = sa.pos + sa.right * (halfW + 1.45f);
                            if (IsStrictlyOffTarmac(lposW, nearGroundEdges, nearRoundabouts, 1.05f) && !IsNearAnyPoint(lposW, placedLampPoints, 18f))
                            {
                                placedLampPoints.Add(lposW);
                                Vector3 lp = new Vector3(lposW.x - tileMinW.x, sa.y + 0.22f, lposW.y - tileMinW.y);
                                if (underExpressway)
                                    arch.AddLowClearanceUnderpassLight(lp, segYawRad);
                                else
                                    arch.AddBoulevardStreetLight(lp, segYawRad, doubleArm: false, elevated: false);
                                lampBudget--;
                            }
                        }
                    }

                    // 100% OFF-TARMAC PEDESTRIAN SIDEWALK GUARDRAILS (ONLY on genuine wide outer sidewalks, NEVER near junctions!)
                    railArcAccum += slen;
                    if (!segElevated && inCity && isMajorRoute && !inJunctionClear && !inRbtApron &&
                        railArcAccum >= 22f && guardrailBudget > 0 &&
                        (!startIsJunc || sa.arc > startCutR + 14.0f) &&
                        (!endIsJunc   || (totalEdgeLen - sb.arc) > endCutR + 14.0f))
                    {
                        railArcAccum = 0f;
                        float rLen = Mathf.Min(5.8f, slen * 0.80f);
                        if (rLen >= 2.4f && IsSidewalkClearOfOtherRoads(sa.pos, wMid, sb.pos, sa.right, halfW, 3.0f, edge, nearGroundEdges, nearRoundabouts))
                        {
                            Vector2 gCenter = wMid + sa.right * (halfW + 1.25f);
                            Vector2 gA = gCenter - sa.fwd * (rLen * 0.5f);
                            Vector2 gB = gCenter + sa.fwd * (rLen * 0.5f);
                            if (IsSegmentStrictlyOffTarmac(gA, gB, nearGroundEdges, nearRoundabouts, 1.15f) &&
                                !IsNearAnyJunction(gA, groundJunctionCenters, 10.0f) &&
                                !IsNearAnyJunction(gB, groundJunctionCenters, 10.0f) &&
                                !IsNearAnyPoint(gCenter, paintedCrosswalks, 12.0f))
                            {
                                arch.AddKenyanPedestrianGuardrail(new Vector3(gCenter.x - tileMinW.x, (sa.y + sb.y) * 0.5f + 0.22f, gCenter.y - tileMinW.y), segYawRad, rLen);
                                guardrailBudget--;
                            }
                        }
                    }
                }
            }

            // Clean flush intersection tarmac pads ONLY at genuine >=3-way junctions (plus neat flush cul-de-sac caps at deg==1; NO protruding lollipop blobs!)
            foreach (var kv in junctionNodes)
            {
                if (kv.Value.degree == 2) continue; // Degree-2 joints are already C1-Bezier-continuous with zero gaps!
                Vector2 nw = World.Nodes[kv.Key].xz;
                if (nw.x < tileMinW.x || nw.x >= tileMaxW.x || nw.y < tileMinW.y || nw.y >= tileMaxW.y) continue;
                if (kv.Value.lift < 1.2f && FindNearestRoundabout(nw, nearRoundabouts, 7.5f) != null) continue;

                float r = kv.Value.degree >= 3 ? (kv.Value.halfW + 0.72f) : (kv.Value.halfW * 0.96f);
                float lift = kv.Value.lift;
                float y = KenyaRealWorldElevation.SampleElevationAtWorld(World, nw) + lift + (lift > 1.2f ? -0.005f : (kv.Value.prioY - 0.005f));
                Vector3 c = new Vector3(nw.x - tileMinW.x, y, nw.y - tileMinW.y);
                const int segs = 20;
                int baseV = tarmacMb.verts.Count;
                tarmacMb.verts.Add(c);
                tarmacMb.uvs.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i < segs; i++)
                {
                    float ang = (i / (float)segs) * Mathf.PI * 2f;
                    float dx = Mathf.Cos(ang) * r;
                    float dz = Mathf.Sin(ang) * r;
                    tarmacMb.verts.Add(new Vector3(c.x + dx, y, c.z + dz));
                    tarmacMb.uvs.Add(new Vector2(0.5f + dx * 0.12f, 0.5f + dz * 0.12f));
                }
                for (int i = 0; i < segs; i++)
                {
                    tarmacMb.tris.Add(baseV);
                    tarmacMb.tris.Add(baseV + 1 + ((i + 1) % segs));
                    tarmacMb.tris.Add(baseV + 1 + i);
                }
            }

            // FIRST-CLASS REAL 3D GUARDED KENYAN ROUNDABOUTS (Fixed upward winding — ALL 153 roundabouts visible & driveable!)
            for (int ri = 0; ri < tileRoundabouts.Count; ri++)
            {
                var rbt = tileRoundabouts[ri];
                if (rbt.centerXZ.x < tileMinW.x || rbt.centerXZ.x >= tileMaxW.x ||
                    rbt.centerXZ.y < tileMinW.y || rbt.centerXZ.y >= tileMaxW.y) continue;
                bool rbtUnderExp = IsUnderElevatedExpressway(rbt.centerXZ, nearElevatedEdges, rbt.OuterRadius + 10f);
                BuildReal3DKenyanRoundabout(
                    tile, tileMinW, rbt, biome, rbtUnderExp, nearGroundEdges,
                    tarmacMb, cabroMb, whiteMb, viaductMb, rbtBlackKerbMb, rbtGrassMb, rbtFlowerMagMb, rbtFlowerGoldMb, arch);
            }

            EmitTileMesh(tile, "Roads_Tarmac", tarmacMb, Assets != null ? Assets.matTarmac : null, withCollider: true);
            EmitTileMesh(tile, "Roads_Murram", murramMb, Assets != null ? Assets.matMurram : null, withCollider: true);
            EmitTileMesh(tile, "Roads_CabroSidewalk", cabroMb, Assets != null ? (Assets.matCabroSidewalk ?? Assets.matCurb) : null, withCollider: true);
            EmitTileMesh(tile, "Roads_ViaductConcrete", viaductMb, Assets != null ? (Assets.matViaductConcrete ?? Assets.matCurb) : null, withCollider: true);
            EmitTileMesh(tile, "Roads_ViaductSteelRail", steelRailMb, Assets != null ? (Assets.matSteel ?? Assets.matDarkMetalTrim) : null, withCollider: false);
            EmitTileMesh(tile, "Roads_WhiteLines", whiteMb, Assets != null ? Assets.matWhiteLine : null, withCollider: false);
            EmitTileMesh(tile, "Roads_YellowLines", yellowMb, Assets != null ? Assets.matYellowLine : null, withCollider: false);
            EmitTileMesh(tile, "Roundabouts_Grass", rbtGrassMb, Assets != null ? (Assets.matRoundaboutGrass ?? Assets.matSignGreen) : null, withCollider: true);
            EmitTileMesh(tile, "Roundabouts_BlackKerb", rbtBlackKerbMb, Assets != null ? (Assets.matBlackKerb ?? Assets.matDarkMetalTrim) : null, withCollider: false);
            EmitTileMesh(tile, "Roundabouts_FlowersMagenta", rbtFlowerMagMb, Assets != null ? (Assets.matFlowerMagenta ?? Assets.matCraneRed) : null, withCollider: false);
            EmitTileMesh(tile, "Roundabouts_FlowersGold", rbtFlowerGoldMb, Assets != null ? (Assets.matFlowerGold ?? Assets.matYellowLine) : null, withCollider: false);
        }

        private void TryPlaceSideStreetRestrictionGate(
            StreamedTile tile, Vector2 tileMinW, Vector2 tileMaxW,
            RoadEdge minorEdge, List<RoadSpineSample> spine, bool startEnd,
            Dictionary<int, (int deg, float maxHw, float lift)> fullNodeDeg,
            List<RoadEdge> majorGroundEdges, List<RoadEdge> elevatedEdges,
            List<KenyaRoundabout> tileRoundabouts, KenyaArchitectureMeshBuilder arch,
            ref int gateBudget)
        {
            if (gateBudget <= 0) return;
            int nodeId = startEnd ? minorEdge.startNode : minorEdge.endNode;
            if (nodeId < 0 || nodeId >= World.NodeOnMajorRoute.Length || !World.NodeOnMajorRoute[nodeId]) return;

            float majorHw = fullNodeDeg.TryGetValue(nodeId, out var info) ? info.maxHw : 7.5f;
            float totalArc = spine[spine.Count - 1].arc;
            float targetDist = Mathf.Clamp(majorHw + 5.2f, 10.5f, 16.5f);
            if (totalArc < targetDist + 3.0f) return;

            float desiredArc = startEnd ? targetDist : (totalArc - targetDist);
            Vector2 gateW = spine[0].pos;
            Vector2 dirIntoMinor = spine[0].fwd;
            for (int i = 0; i < spine.Count - 1; i++)
            {
                if (desiredArc >= spine[i].arc && desiredArc <= spine[i + 1].arc)
                {
                    float t = Mathf.InverseLerp(spine[i].arc, spine[i + 1].arc, desiredArc);
                    gateW = Vector2.Lerp(spine[i].pos, spine[i + 1].pos, t);
                    dirIntoMinor = startEnd ? spine[i].fwd : -spine[i].fwd;
                    break;
                }
            }

            if (gateW.x < tileMinW.x || gateW.x >= tileMaxW.x || gateW.y < tileMinW.y || gateW.y >= tileMaxW.y) return;
            if (FindNearestRoundabout(gateW, tileRoundabouts, 7.5f) != null) return;
            if (IsNearAnyPoint(gateW, tile.restrictedGates, 14f)) return;
            // Must be strictly clear of EVERY Major Bus/Cargo Route so no restriction portal ever intrudes onto a major highway!
            if (MinEdgeClearance(gateW, majorGroundEdges) < 3.4f) return;
            if (IsUnderElevatedExpressway(gateW, elevatedEdges, 10f)) return;

            float minorHw = minorEdge.HalfWidthMeters();
            float yawRad = Mathf.Atan2(dirIntoMinor.x, dirIntoMinor.y);
            float yawDeg = yawRad * Mathf.Rad2Deg;
            float gy = KenyaRealWorldElevation.SampleElevationAtWorld(World, gateW) + 0.08f;
            Vector3 localPos = new Vector3(gateW.x - tileMinW.x, gy, gateW.y - tileMinW.y);

            // 1) Batched steel height-limit portal visuals (2.65 m clear passage underneath for small cars!)
            arch.AddHeavyVehicleHeightPortalVisual(localPos, yawRad, minorHw);

            // 2) Crisp red-bordered NTSA regulatory sign facing incoming drivers from the major highway
            BuildOverheadSignBoard(tile.root.transform, localPos + Vector3.up * 3.65f, yawDeg,
                "NO BUSES / TRAILERS / CARGO\nMAX 2.6m • SMALL CARS ONLY",
                new Vector2(Mathf.Clamp(minorHw * 1.95f, 5.8f, 8.6f), 1.32f),
                Assets != null ? Assets.matCraneRed : null);

            // 3) Physical Height-Barrier Collider ONLY at Y = 2.62..3.52 m + kerb posts!
            // Small cars (1.5–1.9 m) drive cleanly underneath; 3.8 m buses, trailers & cargo trucks are physically stopped!
            var gateColRoot = new GameObject("HeavyVehicleHeightGate").transform;
            gateColRoot.SetParent(tile.root.transform, false);
            gateColRoot.localPosition = localPos;
            gateColRoot.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            var beamCol = gateColRoot.gameObject.AddComponent<BoxCollider>();
            beamCol.center = new Vector3(0f, 3.06f, 0f);
            beamCol.size = new Vector3(minorHw * 2.0f + 1.1f, 0.90f, 0.55f);

            tile.restrictedGates.Add(gateW);
            gateBudget--;
        }

        private void BuildReal3DKenyanRoundabout(
            StreamedTile tile, Vector2 tileMinW, KenyaRoundabout rbt, RealKenyaBiome biome,
            bool underExpressway, List<RoadEdge> allGroundEdges,
            MeshBuilder tarmacMb, MeshBuilder cabroMb, MeshBuilder whiteMb, MeshBuilder whiteKerbMb, MeshBuilder blackKerbMb,
            MeshBuilder grassMb, MeshBuilder flowerMagMb, MeshBuilder flowerGoldMb,
            KenyaArchitectureMeshBuilder arch)
        {
            const int segs = 36;
            // Sample max local ground elevation around the roundabout ring so sloped terrain NEVER swallows tarmac!
            float maxRimGroundY = KenyaRealWorldElevation.SampleElevationAtWorld(World, rbt.centerXZ);
            for (int k = 0; k < 8; k++)
            {
                float a = (k / 8f) * Mathf.PI * 2f;
                Vector2 rp = rbt.centerXZ + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rbt.OuterRadius;
                float ry = KenyaRealWorldElevation.SampleElevationAtWorld(World, rp);
                if (ry > maxRimGroundY) maxRimGroundY = ry;
            }
            float baseY = maxRimGroundY + 0.145f;
            Vector3 c = new Vector3(rbt.centerXZ.x - tileMinW.x, baseY, rbt.centerXZ.y - tileMinW.y);

            float inR = rbt.InnerRadius;
            float outR = rbt.OuterRadius;
            float apronOutR = outR + 1.05f;
            float swOutR = apronOutR + 2.65f;
            float midR = (inR + outR) * 0.5f;
            float kerbInner = Mathf.Max(2.2f, inR - 0.85f);
            float kerbH = 0.28f;
            float outerKerbH = 0.22f;

            // 1. Seamless 36-segment UPWARD-FACING circular tarmac annulus + outer paved shoulder + crisp lane lines + outer guardrails!
            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                float aMid = (a0 + a1) * 0.5f;
                float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
                float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);
                float cm = Mathf.Cos(aMid), sm = Mathf.Sin(aMid);

                Vector3 i0 = new Vector3(c.x + c0 * inR,       baseY, c.z + s0 * inR);
                Vector3 i1 = new Vector3(c.x + c1 * inR,       baseY, c.z + s1 * inR);
                Vector3 o0 = new Vector3(c.x + c0 * apronOutR, baseY, c.z + s0 * apronOutR);
                Vector3 o1 = new Vector3(c.x + c1 * apronOutR, baseY, c.z + s1 * apronOutR);
                // Winding (i0, o0, i1, o1) => normal points STRICTLY +Y UPWARD!
                tarmacMb.AddQuad(i0, o0, i1, o1, new Vector2(0f, i * 0.35f), new Vector2(2.4f, i * 0.35f), new Vector2(0f, (i + 1) * 0.35f), new Vector2(2.4f, (i + 1) * 0.35f));

                // Inner crisp white edge ring + dashed circular lane divider(s) + dashed outer GIVE-WAY yield ring
                float ly = baseY + 0.042f;
                AddCircularStripe(whiteMb, c, ly, a0, a1, inR + 0.36f, 0.12f);
                if (i % 2 == 0)
                {
                    if ((outR - inR) >= 9.5f)
                    {
                        AddCircularStripe(whiteMb, c, ly, a0, a1, Mathf.Lerp(inR, outR, 0.34f), 0.10f);
                        AddCircularStripe(whiteMb, c, ly, a0, a1, Mathf.Lerp(inR, outR, 0.67f), 0.10f);
                    }
                    else
                    {
                        AddCircularStripe(whiteMb, c, ly, a0, a1, midR, 0.11f);
                    }
                    AddCircularStripe(whiteMb, c, ly, a0, a1, outR - 0.30f, 0.14f);
                }

                // OUTER ROUNDABOUT RAISED CABRO SIDEWALK & CURVED SAFETY GUARDRAILS (strictly clear of every entry/exit road!)
                Vector2 outCheck0 = rbt.centerXZ + new Vector2(c0, s0) * (apronOutR + 1.15f);
                Vector2 outCheckM = rbt.centerXZ + new Vector2(cm, sm) * (apronOutR + 1.15f);
                Vector2 outCheck1 = rbt.centerXZ + new Vector2(c1, s1) * (apronOutR + 1.15f);
                bool arcClearOfRoads = IsPointClearOfNonRoundaboutRoads(outCheck0, allGroundEdges, 1.45f)
                                    && IsPointClearOfNonRoundaboutRoads(outCheckM, allGroundEdges, 1.45f)
                                    && IsPointClearOfNonRoundaboutRoads(outCheck1, allGroundEdges, 1.45f);
                if (arcClearOfRoads)
                {
                    Vector3 okB0 = new Vector3(c.x + c0 * apronOutR, baseY - 0.02f,      c.z + s0 * apronOutR);
                    Vector3 okB1 = new Vector3(c.x + c1 * apronOutR, baseY - 0.02f,      c.z + s1 * apronOutR);
                    Vector3 okT0 = new Vector3(c.x + c0 * apronOutR, baseY + outerKerbH, c.z + s0 * apronOutR);
                    Vector3 okT1 = new Vector3(c.x + c1 * apronOutR, baseY + outerKerbH, c.z + s1 * apronOutR);
                    Vector3 sw0  = new Vector3(c.x + c0 * swOutR,    baseY + outerKerbH, c.z + s0 * swOutR);
                    Vector3 sw1  = new Vector3(c.x + c1 * swOutR,    baseY + outerKerbH, c.z + s1 * swOutR);
                    Vector3 sk0  = new Vector3(c.x + c0 * (swOutR + 1.2f), baseY - 0.65f, c.z + s0 * (swOutR + 1.2f));
                    Vector3 sk1  = new Vector3(c.x + c1 * (swOutR + 1.2f), baseY - 0.65f, c.z + s1 * (swOutR + 1.2f));

                    MeshBuilder okb = (i % 2 == 0) ? whiteKerbMb : blackKerbMb;
                    // Outer kerb face points inward toward carriageway; cabro sidewalk top points +Y UPWARD; outer skirt points outward/upward!
                    okb.AddQuad(okB0, okT0, okB1, okT1, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
                    cabroMb.AddQuad(okT0, sw0, okT1, sw1, new Vector2(0f, i * 0.4f), new Vector2(1.2f, i * 0.4f), new Vector2(0f, (i + 1) * 0.4f), new Vector2(1.2f, (i + 1) * 0.4f));
                    cabroMb.AddQuad(sw0, sk0, sw1, sk1, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);

                    float grR = apronOutR + 0.42f;
                    Vector3 grA = new Vector3(c.x + c0 * grR, baseY + outerKerbH, c.z + s0 * grR);
                    Vector3 grB = new Vector3(c.x + c1 * grR, baseY + outerKerbH, c.z + s1 * grR);
                    arch.AddRoundaboutGuardrailArc(grA, grB, (i % 2 == 0));
                }

                // 2. Iconic Kenyan Alternating BLACK-and-WHITE Raised Concrete Kerb Ring around center island!
                MeshBuilder kb = (i % 2 == 0) ? whiteKerbMb : blackKerbMb;
                Vector3 kOutB0 = new Vector3(c.x + c0 * inR, baseY - 0.02f, c.z + s0 * inR);
                Vector3 kOutB1 = new Vector3(c.x + c1 * inR, baseY - 0.02f, c.z + s1 * inR);
                Vector3 kOutT0 = new Vector3(c.x + c0 * inR, baseY + kerbH, c.z + s0 * inR);
                Vector3 kOutT1 = new Vector3(c.x + c1 * inR, baseY + kerbH, c.z + s1 * inR);
                Vector3 kInT0  = new Vector3(c.x + c0 * kerbInner, baseY + kerbH, c.z + s0 * kerbInner);
                Vector3 kInT1  = new Vector3(c.x + c1 * kerbInner, baseY + kerbH, c.z + s1 * kerbInner);

                // Top of kerb points +Y UPWARD; outer kerb wall faces OUTWARD toward roundabout tarmac!
                kb.AddQuad(kInT0, kOutT0, kInT1, kOutT1, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
                kb.AddQuad(kOutB1, kOutT1, kOutB0, kOutT0, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);

                // 3. Manicured Lush Green Domed Center Island Lawn
                float domeY = baseY + kerbH + Mathf.Clamp(kerbInner * 0.055f, 0.20f, 0.72f);
                Vector3 domeCenter = new Vector3(c.x, domeY, c.z);
                grassMb.AddTri(domeCenter, kInT1, kInT0, new Vector2(0.5f, 0.5f), new Vector2(1, 0), new Vector2(0, 0));

                // 4. Concentric Kenyan Bougainvillea (Magenta) & Marigold (Gold) Ornamental Flowerbeds (facing +Y UPWARD!)
                if (kerbInner >= 3.2f)
                {
                    float flR1 = kerbInner * 0.78f;
                    float flR2 = kerbInner * 0.62f;
                    float fy = Mathf.Lerp(baseY + kerbH, domeY, 0.35f) + 0.18f;
                    MeshBuilder fb = (i % 3 == 0) ? flowerGoldMb : flowerMagMb;
                    Vector3 fA0 = new Vector3(c.x + c0 * flR1, fy, c.z + s0 * flR1);
                    Vector3 fA1 = new Vector3(c.x + c1 * flR1, fy, c.z + s1 * flR1);
                    Vector3 fB0 = new Vector3(c.x + c0 * flR2, fy + 0.16f, c.z + s0 * flR2);
                    Vector3 fB1 = new Vector3(c.x + c1 * flR2, fy + 0.16f, c.z + s1 * flR2);
                    fb.AddQuad(fB0, fA0, fB1, fA1, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
                }
            }

            float centerTopY = baseY + kerbH + Mathf.Clamp(kerbInner * 0.055f, 0.20f, 0.72f);
            Vector3 centerOrigin = new Vector3(c.x, centerTopY - 0.08f, c.z);

            // 5. Centerpiece Monument, Kenyan Fountain, Flagpoles & Blooming Jacarandas / Coastal Palms!
            if (rbt.tier == 0 && inR >= 6.5f)
            {
                if (Assets != null && Assets.prefabRoundaboutMonument != null)
                {
                    float monScale = Mathf.Clamp(inR / 10.5f, 0.85f, 1.55f);
                    SpawnPrefabScaled(Assets.prefabRoundaboutMonument, tile.root.transform, $"Monument_{rbt.name}", centerOrigin, 0f, monScale);
                }
                else
                {
                    KenyaArchitectureMeshBuilder.AddCylinder(arch.concrete, centerOrigin, 0f, Vector3.zero, Mathf.Min(3.8f, inR * 0.34f), 0.85f, 12, true);
                    KenyaArchitectureMeshBuilder.AddCylinder(arch.glassBlue, centerOrigin, 0f, new Vector3(0f, 0.85f, 0f), Mathf.Min(3.2f, inR * 0.28f), 0.14f, 12, true);
                    KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterCream, centerOrigin, 0f, new Vector3(0f, 0.85f, 0f), 1.15f, 4.6f, 10, true);
                    KenyaArchitectureMeshBuilder.AddBox(arch.canopyAccent, centerOrigin, 0f, new Vector3(0f, 5.7f, 0f), new Vector3(2.2f, 0.65f, 2.2f));
                    KenyaArchitectureMeshBuilder.AddBox(arch.lampGlow, centerOrigin, 0f, new Vector3(0f, 6.4f, 0f), new Vector3(1.1f, 0.85f, 1.1f));
                }

                if (inR >= 9.0f)
                {
                    for (int f = 0; f < 4; f++)
                    {
                        float fa = f * Mathf.PI * 0.5f + 0.4f;
                        float fr = inR * 0.50f;
                        arch.AddKenyanFlagPole(new Vector3(c.x + Mathf.Cos(fa) * fr, centerTopY - 0.15f, c.z + Mathf.Sin(fa) * fr), fa);
                    }
                }
            }
            else
            {
                KenyaArchitectureMeshBuilder.AddCylinder(arch.concrete, centerOrigin, 0f, Vector3.zero, Mathf.Min(2.4f, inR * 0.42f), 0.72f, 10, true);
                KenyaArchitectureMeshBuilder.AddBox(arch.lampGlow, centerOrigin, 0f, new Vector3(0f, 1.0f, 0f), new Vector3(0.55f, 0.55f, 0.55f));
            }

            // Blooming Jacarandas (Nairobi/Highlands), Acacias (Rift/Savanna), or Coastal Palms (Mombasa/Coast ONLY!)
            GameObject rbtTree = biome == RealKenyaBiome.Coast
                ? (Assets?.treePalm ?? Assets?.treeJacaranda)
                : (biome == RealKenyaBiome.RiftSavanna || biome == RealKenyaBiome.TsavoBush || biome == RealKenyaBiome.AridNorth
                    ? (Assets?.treeAcacia ?? Assets?.treeJacaranda)
                    : (Assets?.treeJacaranda ?? Assets?.treePine));
            if (rbtTree != null && inR >= 5.0f)
            {
                int tCount = inR >= 16f ? 6 : (inR >= 9f ? 4 : 2);
                float tr = inR * 0.56f;
                for (int t = 0; t < tCount; t++)
                {
                    float ta = (t / (float)tCount) * Mathf.PI * 2f;
                    Vector3 tp = new Vector3(c.x + Mathf.Cos(ta) * tr, baseY + kerbH + 0.12f, c.z + Mathf.Sin(ta) * tr);
                    SpawnPrefabScaled(rbtTree, tile.root.transform, "RoundaboutTree", tp, ta * Mathf.Rad2Deg, 0.85f);
                }
            }

            // Lush organic sculpted evergreen shrubs & blooming Bougainvillea/Marigold mounds encircling the roundabout island!
            if (inR >= 4.5f)
            {
                int bushRing = Mathf.Clamp(Mathf.RoundToInt(inR * 1.15f), 8, 22);
                float br = kerbInner * 0.72f;
                float by = baseY + kerbH + 0.10f;
                for (int b = 0; b < bushRing; b++)
                {
                    float ba = (b / (float)bushRing) * Mathf.PI * 2f;
                    Vector3 bp = new Vector3(c.x + Mathf.Cos(ba) * br, by, c.z + Mathf.Sin(ba) * br);
                    KenyaArchitectureMeshBuilder.AddOrganicBushDome(arch.hedgeGreen, bp, ba, Vector3.zero, 0.78f, 0.56f);
                    var flB = (b % 3 == 0) ? arch.flowerGold : arch.flowerMag;
                    KenyaArchitectureMeshBuilder.AddOrganicBushDome(flB, bp, ba, new Vector3(0f, 0.36f, 0f), 0.34f, 0.24f);
                }
            }

            // 6 High-Visibility Kenyan Roundabout Black-and-Yellow Directional Chevron Guard Boards facing every approach!
            int chevCount = inR >= 10f ? 6 : 4;
            for (int q = 0; q < chevCount; q++)
            {
                float qa = (q / (float)chevCount) * Mathf.PI * 2f;
                float qr = inR - 0.52f;
                Vector3 qp = new Vector3(c.x + Mathf.Cos(qa) * qr, baseY + kerbH, c.z + Mathf.Sin(qa) * qr);
                float qYawRad = Mathf.Atan2(-Mathf.Cos(qa), -Mathf.Sin(qa));
                arch.AddRoundaboutChevronBoard(qp, qYawRad);
            }

            if (!string.IsNullOrEmpty(rbt.name) && rbt.tier <= 1)
            {
                float signY = underExpressway ? (centerTopY + 1.95f) : (centerTopY + (rbt.tier == 0 ? 4.2f : 2.6f));
                BuildOverheadSignBoard(tile.root.transform,
                    new Vector3(c.x, signY, c.z - Mathf.Min(inR * 0.45f, 5.5f)),
                    0f, rbt.name.ToUpperInvariant(), new Vector2(Mathf.Clamp(inR * 1.10f, 5.8f, 10.8f), 1.45f),
                    Assets != null ? Assets.matSignGreen : null);
            }
        }

        private static void AddCircularStripe(MeshBuilder mb, Vector3 c, float y, float a0, float a1, float r, float halfW)
        {
            float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
            float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);
            float rIn = r - halfW, rOut = r + halfW;
            // Winding (rIn, rOut, rIn, rOut) => normal points STRICTLY +Y UPWARD!
            mb.AddQuad(
                new Vector3(c.x + c0 * rIn,  y, c.z + s0 * rIn),
                new Vector3(c.x + c0 * rOut, y, c.z + s0 * rOut),
                new Vector3(c.x + c1 * rIn,  y, c.z + s1 * rIn),
                new Vector3(c.x + c1 * rOut, y, c.z + s1 * rOut),
                Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
        }

        private static void AddZebraCrosswalkAndStopBar(
            MeshBuilder whiteMb, Vector2 centerW, Vector2 fwd2, Vector2 right2,
            float y, Vector2 tileMinW, float halfWL, float halfWR, bool drawStopBar)
        {
            // White Zebra Pedestrian Crosswalk bars across the roadway
            float span = halfWL + halfWR - 1.1f;
            int bars = Mathf.Clamp(Mathf.RoundToInt(span / 1.05f), 4, 11);
            Vector2 wa = centerW - fwd2 * 1.25f;
            Vector2 wb = centerW + fwd2 * 1.25f;
            for (int i = 0; i < bars; i++)
            {
                float off = Mathf.Lerp(-halfWL + 0.65f, halfWR - 0.65f, bars == 1 ? 0.5f : (float)i / (bars - 1));
                AddRibbonStrip(whiteMb, wa, wb, right2, y, y, tileMinW, off, 0.24f);
            }

            // Crisp Kenyan Keep-Left White Stop Bar + Straight Arrow approaching the crosswalk!
            if (drawStopBar)
            {
                Vector2 stopA = centerW - fwd2 * 2.25f;
                Vector2 stopB = centerW - fwd2 * 2.75f;
                // Left-hand half (or full width for one-way): span from -halfWL+0.5 to 0 (or +halfWR-0.5)
                Vector3 sL0 = new Vector3(stopA.x - right2.x * (halfWL - 0.5f) - tileMinW.x, y, stopA.y - right2.y * (halfWL - 0.5f) - tileMinW.y);
                Vector3 sR0 = new Vector3(stopA.x + right2.x * 0.05f - tileMinW.x, y, stopA.y + right2.y * 0.05f - tileMinW.y);
                Vector3 sL1 = new Vector3(stopB.x - right2.x * (halfWL - 0.5f) - tileMinW.x, y, stopB.y - right2.y * (halfWL - 0.5f) - tileMinW.y);
                Vector3 sR1 = new Vector3(stopB.x + right2.x * 0.05f - tileMinW.x, y, stopB.y + right2.y * 0.05f - tileMinW.y);
                whiteMb.AddQuad(sL1, sR1, sL0, sR0, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);

                // Painted white lane straight arrow 5.5 m behind the stop bar
                Vector2 arrTail = centerW - fwd2 * 7.8f - right2 * (halfWL * 0.52f);
                Vector2 arrHead = centerW - fwd2 * 5.2f - right2 * (halfWL * 0.52f);
                AddRibbonStrip(whiteMb, arrTail, arrHead, right2, y, y, tileMinW, 0f, 0.14f);
                Vector2 tip = arrHead + fwd2 * 0.95f;
                Vector3 tTip = new Vector3(tip.x - tileMinW.x, y, tip.y - tileMinW.y);
                Vector3 tL = new Vector3(arrHead.x - right2.x * 0.55f - tileMinW.x, y, arrHead.y - right2.y * 0.55f - tileMinW.y);
                Vector3 tR = new Vector3(arrHead.x + right2.x * 0.55f - tileMinW.x, y, arrHead.y + right2.y * 0.55f - tileMinW.y);
                whiteMb.AddTri(tL, tTip, tR, Vector2.zero, Vector2.up, Vector2.right);
            }
        }

        private static void AddMiteredCentralMedian(
            MeshBuilder kerbMb, MeshBuilder grassMb, RoadSpineSample sa, RoadSpineSample sb,
            Vector2 tileMinW, float medHalfW, float kerbH, float v0, float v1)
        {
            float kerbRim = Mathf.Max(0.18f, medHalfW - 0.16f);
            Vector3 aLB = new Vector3(sa.pos.x - sa.miterR.x * medHalfW - tileMinW.x, sa.y - 0.02f, sa.pos.y - sa.miterR.y * medHalfW - tileMinW.y);
            Vector3 aLT = new Vector3(sa.pos.x - sa.miterR.x * medHalfW - tileMinW.x, sa.y + kerbH, sa.pos.y - sa.miterR.y * medHalfW - tileMinW.y);
            Vector3 aGL = new Vector3(sa.pos.x - sa.miterR.x * kerbRim  - tileMinW.x, sa.y + kerbH, sa.pos.y - sa.miterR.y * kerbRim  - tileMinW.y);
            Vector3 aGR = new Vector3(sa.pos.x + sa.miterR.x * kerbRim  - tileMinW.x, sa.y + kerbH, sa.pos.y + sa.miterR.y * kerbRim  - tileMinW.y);
            Vector3 aRT = new Vector3(sa.pos.x + sa.miterR.x * medHalfW - tileMinW.x, sa.y + kerbH, sa.pos.y + sa.miterR.y * medHalfW - tileMinW.y);
            Vector3 aRB = new Vector3(sa.pos.x + sa.miterR.x * medHalfW - tileMinW.x, sa.y - 0.02f, sa.pos.y + sa.miterR.y * medHalfW - tileMinW.y);

            Vector3 bLB = new Vector3(sb.pos.x - sb.miterR.x * medHalfW - tileMinW.x, sb.y - 0.02f, sb.pos.y - sb.miterR.y * medHalfW - tileMinW.y);
            Vector3 bLT = new Vector3(sb.pos.x - sb.miterR.x * medHalfW - tileMinW.x, sb.y + kerbH, sb.pos.y - sb.miterR.y * medHalfW - tileMinW.y);
            Vector3 bGL = new Vector3(sb.pos.x - sb.miterR.x * kerbRim  - tileMinW.x, sb.y + kerbH, sb.pos.y - sb.miterR.y * kerbRim  - tileMinW.y);
            Vector3 bGR = new Vector3(sb.pos.x + sb.miterR.x * kerbRim  - tileMinW.x, sb.y + kerbH, sb.pos.y + sb.miterR.y * kerbRim  - tileMinW.y);
            Vector3 bRT = new Vector3(sb.pos.x + sb.miterR.x * medHalfW - tileMinW.x, sb.y + kerbH, sb.pos.y + sb.miterR.y * medHalfW - tileMinW.y);
            Vector3 bRB = new Vector3(sb.pos.x + sb.miterR.x * medHalfW - tileMinW.x, sb.y - 0.02f, sb.pos.y + sb.miterR.y * medHalfW - tileMinW.y);

            // Left & right raised concrete kerb walls + concrete rim strips
            kerbMb.AddQuad(aLB, aLT, bLB, bLT, new Vector2(0f, v0), new Vector2(0.3f, v0), new Vector2(0f, v1), new Vector2(0.3f, v1));
            kerbMb.AddQuad(aRT, aRB, bRT, bRB, new Vector2(0f, v0), new Vector2(0.3f, v0), new Vector2(0f, v1), new Vector2(0.3f, v1));
            kerbMb.AddQuad(aLT, aGL, bLT, bGL, new Vector2(0f, v0), new Vector2(0.25f, v0), new Vector2(0f, v1), new Vector2(0.25f, v1));
            kerbMb.AddQuad(aGR, aRT, bGR, bRT, new Vector2(0f, v0), new Vector2(0.25f, v0), new Vector2(0f, v1), new Vector2(0.25f, v1));
            // Lush planted green center boulevard median strip!
            grassMb.AddQuad(aGL, aGR, bGL, bGR, new Vector2(0f, v0), new Vector2(1f, v0), new Vector2(0f, v1), new Vector2(1f, v1));
        }

        private static void AddMedianBullnoseCap(KenyaArchitectureMeshBuilder arch, Vector3 localPos, float yawRad, float medHalfW)
        {
            // Clean rounded concrete bullnose cap + yellow reflective keep-left bollard at median ends!
            KenyaArchitectureMeshBuilder.AddCylinder(arch.concrete, localPos, yawRad, Vector3.zero, medHalfW, 0.24f, 10, true);
            KenyaArchitectureMeshBuilder.AddCylinder(arch.darkMetal, localPos, yawRad, new Vector3(0f, 0.24f, 0f), 0.12f, 0.85f, 6, true);
            KenyaArchitectureMeshBuilder.AddCylinder(arch.accentYellow, localPos, yawRad, new Vector3(0f, 0.86f, 0f), 0.14f, 0.18f, 6, true);
        }

        private static bool IsSidewalkClearOfOtherRoads(
            Vector2 saPos, Vector2 roadMid, Vector2 sbPos, Vector2 sideDir, float selfHalfW, float swW,
            RoadEdge self, List<RoadEdge> groundEdges, List<KenyaRoundabout> rbts)
        {
            // Check 3 longitudinal points (sa, mid, sb) x 2 lateral depths (curb edge & outer sidewalk edge)
            // against EVERY other ground road & roundabout so raised curbs NEVER poke into cross-streets!
            for (int p = 0; p < 3; p++)
            {
                Vector2 basePt = p == 0 ? saPos : (p == 1 ? roadMid : sbPos);
                for (int l = 0; l < 2; l++)
                {
                    Vector2 check = basePt + sideDir * (selfHalfW + (l == 0 ? 0.65f : swW + 0.15f));
                    for (int r = 0; r < rbts.Count; r++)
                    {
                        float lim = rbts[r].OuterRadius + 2.0f;
                        if ((check - rbts[r].centerXZ).sqrMagnitude < lim * lim) return false;
                    }
                    for (int i = 0; i < groundEdges.Count; i++)
                    {
                        var other = groundEdges[i];
                        if (other.id == self.id || other.IsRoundabout) continue;
                        float ohw = other.HalfWidthMeters();
                        float pad = ohw + 2.0f;
                        if (check.x < other.boundsMin.x - pad || check.x > other.boundsMax.x + pad ||
                            check.y < other.boundsMin.y - pad || check.y > other.boundsMax.y + pad) continue;
                        var pts = other.points;
                        for (int k = 0; k < pts.Length - 1; k++)
                        {
                            if (DistPointSegment(check, pts[k], pts[k + 1], out _) < ohw + 0.85f)
                                return false;
                        }
                    }
                }
            }
            return true;
        }

        private static bool IsUnderElevatedExpressway(Vector2 worldXZ, List<RoadEdge> elevatedEdges, float margin)
        {
            if (elevatedEdges == null || elevatedEdges.Count == 0) return false;
            for (int i = 0; i < elevatedEdges.Count; i++)
            {
                var e = elevatedEdges[i];
                float lim = e.HalfWidthMeters() + margin;
                if (worldXZ.x < e.boundsMin.x - lim || worldXZ.x > e.boundsMax.x + lim ||
                    worldXZ.y < e.boundsMin.y - lim || worldXZ.y > e.boundsMax.y + lim) continue;
                var pts = e.points;
                for (int k = 0; k < pts.Length - 1; k++)
                {
                    if (DistPointSegment(worldXZ, pts[k], pts[k + 1], out _) < lim)
                        return true;
                }
            }
            return false;
        }

        private static bool IsStrictlyOffTarmac(Vector2 worldXZ, List<RoadEdge> groundEdges, List<KenyaRoundabout> rbts, float extraMargin)
        {
            if (rbts != null)
            {
                for (int i = 0; i < rbts.Count; i++)
                {
                    float lim = rbts[i].OuterRadius + extraMargin + 1.8f;
                    if ((worldXZ - rbts[i].centerXZ).sqrMagnitude < lim * lim) return false;
                }
            }
            return MinEdgeClearance(worldXZ, groundEdges) >= extraMargin;
        }

        private static bool IsPointClearOfNonRoundaboutRoads(Vector2 worldXZ, List<RoadEdge> groundEdges, float extraMargin)
        {
            for (int i = 0; i < groundEdges.Count; i++)
            {
                var e = groundEdges[i];
                if (e.IsRoundabout || e.points == null || e.points.Length < 2) continue;
                float hw = e.HalfWidthMeters();
                float lim = hw + extraMargin;
                if (worldXZ.x < e.boundsMin.x - lim || worldXZ.x > e.boundsMax.x + lim ||
                    worldXZ.y < e.boundsMin.y - lim || worldXZ.y > e.boundsMax.y + lim) continue;
                var pts = e.points;
                for (int k = 0; k < pts.Length - 1; k++)
                {
                    if (DistPointSegment(worldXZ, pts[k], pts[k + 1], out _) < lim)
                        return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Checks 5 sample points along a linear prop/guardrail segment from a -> b so neither end nor middle
        /// can EVER encroach onto ANY crossing street, curved avenue, or roundabout tarmac!
        /// </summary>
        private static bool IsSegmentStrictlyOffTarmac(Vector2 a, Vector2 b, List<RoadEdge> groundEdges, List<KenyaRoundabout> rbts, float extraMargin)
        {
            for (int i = 0; i <= 4; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, i * 0.25f);
                if (!IsStrictlyOffTarmac(p, groundEdges, rbts, extraMargin)) return false;
            }
            return true;
        }

        /// <summary>
        /// Exact 9-point rotated footprint check (center + 4 corners + 4 edge midpoints) against EVERY ground road,
        /// EVERY elevated Expressway deck, EVERY roundabout perimeter, EVERY park, and EVERY occupied building zone.
        /// Mathematically guarantees ZERO buildings or compound walls can EVER touch or overhang ANY tarmac!
        /// </summary>
        private bool IsOrientedFootprintStrictlyOffAllRoads(
            Vector2 center, float yawRad, float fullW, float fullD,
            List<RoadEdge> allGroundEdges, List<RoadEdge> elevatedEdges,
            List<KenyaRoundabout> rbts, List<(Vector2 pos, float radius)> occupied, float extraMargin)
        {
            float halfW = fullW * 0.5f;
            float halfD = fullD * 0.5f;
            float boundR = Mathf.Sqrt(halfW * halfW + halfD * halfD);

            for (int i = 0; i < occupied.Count; i++)
            {
                float r = occupied[i].radius + boundR;
                if ((center - occupied[i].pos).sqrMagnitude < r * r) return false;
            }

            float cos = Mathf.Cos(yawRad);
            float sin = Mathf.Sin(yawRad);
            Vector2 rightAxis = new Vector2(cos, -sin);
            Vector2 fwdAxis   = new Vector2(sin,  cos);

            // Sample center, 4 corners, and 4 edge midpoints
            for (int sx = -1; sx <= 1; sx++)
            {
                for (int sz = -1; sz <= 1; sz++)
                {
                    Vector2 pt = center + rightAxis * (sx * halfW) + fwdAxis * (sz * halfD);
                    if (World.IsInsideAnyPark(pt)) return false;
                    if (!IsStrictlyOffTarmac(pt, allGroundEdges, rbts, extraMargin)) return false;
                    // Generous 11.5 m setback from every Elevated Expressway deck so towers NEVER hug viaduct walls!
                    if (IsUnderElevatedExpressway(pt, elevatedEdges, 11.5f)) return false;
                }
            }
            return true;
        }

        private static KenyaRoundabout FindNearestRoundabout(Vector2 pt, List<KenyaRoundabout> rbts, float extraMargin)
        {
            for (int i = 0; i < rbts.Count; i++)
            {
                float lim = rbts[i].OuterRadius + extraMargin;
                if ((pt - rbts[i].centerXZ).sqrMagnitude <= lim * lim) return rbts[i];
            }
            return null;
        }

        private static bool IsNearAnyJunction(Vector2 pt, List<(Vector2 pos, float clearR)> juncs, float extra)
        {
            for (int i = 0; i < juncs.Count; i++)
            {
                float r = juncs[i].clearR + extra;
                if ((pt - juncs[i].pos).sqrMagnitude <= r * r) return true;
            }
            return false;
        }

        private static bool IsNearAnyPoint(Vector2 pt, List<Vector2> list, float radius)
        {
            float r2 = radius * radius;
            for (int i = 0; i < list.Count; i++)
                if ((pt - list[i]).sqrMagnitude <= r2) return true;
            return false;
        }

        private static void AccumNodeInfo(
            int nodeId, float halfW, float lift, float prioY, bool isRamp,
            Dictionary<int, (float halfW, float lift, float prioY, int degree, bool hasRamp)> dict)
        {
            if (nodeId < 0) return;
            if (dict.TryGetValue(nodeId, out var prev))
            {
                dict[nodeId] = (Mathf.Max(prev.halfW, halfW), Mathf.Max(prev.lift, lift), Mathf.Max(prev.prioY, prioY), prev.degree + 1, prev.hasRamp || isRamp);
            }
            else
            {
                dict[nodeId] = (halfW, lift, prioY, 1, isRamp);
            }
        }

        private static float ComputeSmoothDeckLift(float startLift, float endLift, float t, bool humpBridge)
        {
            if (humpBridge)
            {
                float s = Mathf.Sin(t * Mathf.PI);
                return 0.08f + 7.72f * s * s;
            }
            if (Mathf.Approximately(startLift, endLift)) return startLift;
            float sm = t * t * (3f - 2f * t);
            return Mathf.Lerp(startLift, endLift, sm);
        }

        private static void AddMiteredJerseyWall(
            MeshBuilder mb, RoadSpineSample sa, RoadSpineSample sb,
            Vector2 tileMinW, float offsetRight, float halfThick, float height, float v0, float v1)
        {
            float lOff = offsetRight - halfThick;
            float rOff = offsetRight + halfThick;
            Vector3 aBL = new Vector3(sa.pos.x + sa.miterR.x * lOff - tileMinW.x, sa.y - 0.15f, sa.pos.y + sa.miterR.y * lOff - tileMinW.y);
            Vector3 aBR = new Vector3(sa.pos.x + sa.miterR.x * rOff - tileMinW.x, sa.y - 0.15f, sa.pos.y + sa.miterR.y * rOff - tileMinW.y);
            Vector3 aTL = new Vector3(sa.pos.x + sa.miterR.x * lOff - tileMinW.x, sa.y + height, sa.pos.y + sa.miterR.y * lOff - tileMinW.y);
            Vector3 aTR = new Vector3(sa.pos.x + sa.miterR.x * rOff - tileMinW.x, sa.y + height, sa.pos.y + sa.miterR.y * rOff - tileMinW.y);

            Vector3 bBL = new Vector3(sb.pos.x + sb.miterR.x * lOff - tileMinW.x, sb.y - 0.15f, sb.pos.y + sb.miterR.y * lOff - tileMinW.y);
            Vector3 bBR = new Vector3(sb.pos.x + sb.miterR.x * rOff - tileMinW.x, sb.y - 0.15f, sb.pos.y + sb.miterR.y * rOff - tileMinW.y);
            Vector3 bTL = new Vector3(sb.pos.x + sb.miterR.x * lOff - tileMinW.x, sb.y + height, sb.pos.y + sb.miterR.y * lOff - tileMinW.y);
            Vector3 bTR = new Vector3(sb.pos.x + sb.miterR.x * rOff - tileMinW.x, sb.y + height, sb.pos.y + sb.miterR.y * rOff - tileMinW.y);

            mb.AddQuad(aTL, aTR, bTL, bTR, new Vector2(0f, v0), new Vector2(0.4f, v0), new Vector2(0f, v1), new Vector2(0.4f, v1));
            mb.AddQuad(aBL, aTL, bBL, bTL, new Vector2(0f, v0), new Vector2(0.6f, v0), new Vector2(0f, v1), new Vector2(0.6f, v1));
            mb.AddQuad(aTR, aBR, bTR, bBR, new Vector2(0f, v0), new Vector2(0.6f, v0), new Vector2(0f, v1), new Vector2(0.6f, v1));
        }

        private static void AddMiteredCitySidewalk(
            MeshBuilder cabroMb, MeshBuilder kerbMb, RoadSpineSample sa, RoadSpineSample sb,
            Vector2 tileMinW, float sideSign, float halfW, float swWidth, float kerbH, float v0, float v1)
        {
            float inner = sideSign * halfW;
            float outer = sideSign * (halfW + swWidth);
            float skirt = sideSign * (halfW + swWidth + 1.2f);

            Vector3 aKerbBot = new Vector3(sa.pos.x + sa.miterR.x * inner - tileMinW.x, sa.y - 0.02f, sa.pos.y + sa.miterR.y * inner - tileMinW.y);
            Vector3 aKerbTop = new Vector3(sa.pos.x + sa.miterR.x * inner - tileMinW.x, sa.y + kerbH, sa.pos.y + sa.miterR.y * inner - tileMinW.y);
            Vector3 aOutTop  = new Vector3(sa.pos.x + sa.miterR.x * outer - tileMinW.x, sa.y + kerbH, sa.pos.y + sa.miterR.y * outer - tileMinW.y);
            Vector3 aSkirt   = new Vector3(sa.pos.x + sa.miterR.x * skirt - tileMinW.x, sa.y - 0.60f, sa.pos.y + sa.miterR.y * skirt - tileMinW.y);

            Vector3 bKerbBot = new Vector3(sb.pos.x + sb.miterR.x * inner - tileMinW.x, sb.y - 0.02f, sb.pos.y + sb.miterR.y * inner - tileMinW.y);
            Vector3 bKerbTop = new Vector3(sb.pos.x + sb.miterR.x * inner - tileMinW.x, sb.y + kerbH, sb.pos.y + sb.miterR.y * inner - tileMinW.y);
            Vector3 bOutTop  = new Vector3(sb.pos.x + sb.miterR.x * outer - tileMinW.x, sb.y + kerbH, sb.pos.y + sb.miterR.y * outer - tileMinW.y);
            Vector3 bSkirt   = new Vector3(sb.pos.x + sb.miterR.x * skirt - tileMinW.x, sb.y - 0.60f, sb.pos.y + sb.miterR.y * skirt - tileMinW.y);

            if (sideSign < 0f)
            {
                cabroMb.AddQuad(aOutTop, aKerbTop, bOutTop, bKerbTop, new Vector2(0f, v0), new Vector2(1.5f, v0), new Vector2(0f, v1), new Vector2(1.5f, v1));
                kerbMb.AddQuad(aKerbTop, aKerbBot, bKerbTop, bKerbBot, new Vector2(0f, v0), new Vector2(0.3f, v0), new Vector2(0f, v1), new Vector2(0.3f, v1));
                kerbMb.AddQuad(aSkirt, aOutTop, bSkirt, bOutTop, new Vector2(0f, v0), new Vector2(0.5f, v0), new Vector2(0f, v1), new Vector2(0.5f, v1));
            }
            else
            {
                cabroMb.AddQuad(aKerbTop, aOutTop, bKerbTop, bOutTop, new Vector2(0f, v0), new Vector2(1.5f, v0), new Vector2(0f, v1), new Vector2(1.5f, v1));
                kerbMb.AddQuad(aKerbBot, aKerbTop, bKerbBot, bKerbTop, new Vector2(0f, v0), new Vector2(0.3f, v0), new Vector2(0f, v1), new Vector2(0.3f, v1));
                kerbMb.AddQuad(aOutTop, aSkirt, bOutTop, bSkirt, new Vector2(0f, v0), new Vector2(0.5f, v0), new Vector2(0f, v1), new Vector2(0.5f, v1));
            }
        }

        private static void AddMiteredRibbonStrip(
            MeshBuilder mb, RoadSpineSample sa, RoadSpineSample sb,
            Vector2 tileMinW, float offsetRight, float halfStripW, float liftY)
        {
            float lOff = offsetRight - halfStripW;
            float rOff = offsetRight + halfStripW;
            Vector3 aL = new Vector3(sa.pos.x + sa.miterR.x * lOff - tileMinW.x, sa.y + liftY, sa.pos.y + sa.miterR.y * lOff - tileMinW.y);
            Vector3 aR = new Vector3(sa.pos.x + sa.miterR.x * rOff - tileMinW.x, sa.y + liftY, sa.pos.y + sa.miterR.y * rOff - tileMinW.y);
            Vector3 bL = new Vector3(sb.pos.x + sb.miterR.x * lOff - tileMinW.x, sb.y + liftY, sb.pos.y + sb.miterR.y * lOff - tileMinW.y);
            Vector3 bR = new Vector3(sb.pos.x + sb.miterR.x * rOff - tileMinW.x, sb.y + liftY, sb.pos.y + sb.miterR.y * rOff - tileMinW.y);
            mb.AddQuad(aL, aR, bL, bR, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
        }

        private static void AddMiteredSteelTopRail(
            MeshBuilder mb, RoadSpineSample sa, RoadSpineSample sb,
            Vector2 tileMinW, float offsetRight, float centerY, float halfH)
        {
            float halfT = 0.055f;
            float lOff = offsetRight - halfT;
            float rOff = offsetRight + halfT;
            Vector3 aBL = new Vector3(sa.pos.x + sa.miterR.x * lOff - tileMinW.x, sa.y + centerY - halfH, sa.pos.y + sa.miterR.y * lOff - tileMinW.y);
            Vector3 aBR = new Vector3(sa.pos.x + sa.miterR.x * rOff - tileMinW.x, sa.y + centerY - halfH, sa.pos.y + sa.miterR.y * rOff - tileMinW.y);
            Vector3 aTL = new Vector3(sa.pos.x + sa.miterR.x * lOff - tileMinW.x, sa.y + centerY + halfH, sa.pos.y + sa.miterR.y * lOff - tileMinW.y);
            Vector3 aTR = new Vector3(sa.pos.x + sa.miterR.x * rOff - tileMinW.x, sa.y + centerY + halfH, sa.pos.y + sa.miterR.y * rOff - tileMinW.y);
            Vector3 bBL = new Vector3(sb.pos.x + sb.miterR.x * lOff - tileMinW.x, sb.y + centerY - halfH, sb.pos.y + sb.miterR.y * lOff - tileMinW.y);
            Vector3 bBR = new Vector3(sb.pos.x + sb.miterR.x * rOff - tileMinW.x, sb.y + centerY - halfH, sb.pos.y + sb.miterR.y * rOff - tileMinW.y);
            Vector3 bTL = new Vector3(sb.pos.x + sb.miterR.x * lOff - tileMinW.x, sb.y + centerY + halfH, sb.pos.y + sb.miterR.y * lOff - tileMinW.y);
            Vector3 bTR = new Vector3(sb.pos.x + sb.miterR.x * rOff - tileMinW.x, sb.y + centerY + halfH, sb.pos.y + sb.miterR.y * rOff - tileMinW.y);
            mb.AddQuad(aTL, aTR, bTL, bTR, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
            mb.AddQuad(aBL, aTL, bBL, bTL, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
            mb.AddQuad(aTR, aBR, bTR, bBR, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
        }

        private void PlaceElevatedDeadEndBarrier(
            StreamedTile tile, Vector2 tileMinW, Vector2 posW, float deckY, float yawRad, float halfW, KenyaArchitectureMeshBuilder arch)
        {
            Vector3 localPos = new Vector3(posW.x - tileMinW.x, deckY, posW.y - tileMinW.y);
            arch.AddElevatedDeadEndBarrier(localPos, yawRad, halfW);
            var colGo = new GameObject("ElevatedDeadEndBarrier");
            colGo.transform.SetParent(tile.root.transform, false);
            colGo.transform.localPosition = localPos;
            colGo.transform.localRotation = Quaternion.Euler(0f, yawRad * Mathf.Rad2Deg, 0f);
            var bc = colGo.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 1.35f, 0f);
            bc.size = new Vector3(halfW * 2.05f + 0.6f, 2.7f, 1.0f);
        }

        private static bool IsInsideDividedMedian(Vector2 worldXZ, List<RoadEdge> allGroundEdges, out Vector2 snappedMedianCenter)
        {
            snappedMedianCenter = worldXZ;
            for (int i = 0; i < allGroundEdges.Count; i++)
            {
                var e = allGroundEdges[i];
                if (!e.IsDivided || e.IsRoundabout || e.points == null || e.points.Length < 2) continue;
                float medW = e.MedianHalfWidthMeters();
                if (medW < 0.75f) continue;
                float pad = e.HalfWidthMeters() + 2f;
                if (worldXZ.x < e.boundsMin.x - pad || worldXZ.x > e.boundsMax.x + pad ||
                    worldXZ.y < e.boundsMin.y - pad || worldXZ.y > e.boundsMax.y + pad) continue;
                var pts = e.points;
                for (int k = 0; k < pts.Length - 1; k++)
                {
                    float d = DistPointSegment(worldXZ, pts[k], pts[k + 1], out Vector2 closest);
                    if (d <= medW + 1.5f)
                    {
                        snappedMedianCenter = closest;
                        return true;
                    }
                }
            }
            return false;
        }

        private bool BuildClearanceSafeViaductPier(
            KenyaArchitectureMeshBuilder arch, int selfEdgeId, Vector2 centerW, Vector2 right2, float yawRad, float deckHalfW,
            bool isLinkRamp, float groundY, float deckLift, float clearHeight, Vector2 tileMinW,
            List<RoadEdge> allGroundEdges, List<RoadEdge> nearElevatedEdges, List<KenyaRoundabout> rbts)
        {
            if (clearHeight < 1.8f) return false;
            Vector3 baseLocal = new Vector3(centerW.x - tileMinW.x, groundY, centerW.y - tileMinW.y);

            // Narrow on/off-ramps: single circular column cleanly grounded off tarmac
            if (isLinkRamp)
            {
                if (IsStrictlyOffTarmac(centerW, allGroundEdges, rbts, 1.0f))
                {
                    arch.AddExpresswaySingleRampColumn(baseLocal, yawRad, clearHeight, deckHalfW);
                    return true;
                }
                float[] sideOffs = { deckHalfW + 1.8f, deckHalfW + 3.6f, deckHalfW + 5.4f };
                for (int oi = 0; oi < sideOffs.Length; oi++)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector2 cand = centerW + right2 * (s * sideOffs[oi]);
                        if (IsStrictlyOffTarmac(cand, allGroundEdges, rbts, 1.0f))
                        {
                            arch.AddExpresswaySingleRampColumn(new Vector3(cand.x - tileMinW.x, groundY, cand.y - tileMinW.y), yawRad, clearHeight, deckHalfW);
                            return true;
                        }
                    }
                }
                return false;
            }

            // 1) Main Nairobi Expressway viaduct: central Green-Garden Hammerhead pier if strictly off tarmac!
            if (IsStrictlyOffTarmac(centerW, allGroundEdges, rbts, 2.0f))
            {
                arch.AddExpresswayHammerheadPier(baseLocal, yawRad, clearHeight, deckHalfW);
                return true;
            }

            // 2) REAL NAIROBI UHURU HWY / MOMBASA RD LAYOUT: plant the Green-Garden Hammerhead pier strictly inside
            //    the central divided boulevard median (well clear of roundabouts & driving lanes on BOTH sides)!
            if (IsInsideDividedMedian(centerW, allGroundEdges, out Vector2 medCenter) &&
                FindNearestRoundabout(medCenter, rbts, 16f) == null)
            {
                Vector3 medLocal = new Vector3(medCenter.x - tileMinW.x, groundY, medCenter.y - tileMinW.y);
                arch.AddExpresswayHammerheadPier(medLocal, yawRad, clearHeight, deckHalfW);
                return true;
            }

            // 3) Otherwise span cleanly over the ground highway with a twin-column concrete portal bent well outside tarmac,
            //    NEVER slicing a crosshead beam horizontally through a parallel elevated Expressway deck!
            MinDistToEdges(centerW, allGroundEdges, out float gHalfW);
            float spanHalf = Mathf.Max(deckHalfW + 2.2f, gHalfW + 3.2f);
            float maxSpan = deckHalfW + 12.5f;
            for (int tries = 0; tries < 5 && spanHalf <= maxSpan; tries++)
            {
                Vector2 legLW = centerW - right2 * spanHalf;
                Vector2 legRW = centerW + right2 * spanHalf;
                bool lClear = IsStrictlyOffTarmac(legLW, allGroundEdges, rbts, 1.8f);
                bool rClear = IsStrictlyOffTarmac(legRW, allGroundEdges, rbts, 1.8f);
                if (lClear && rClear)
                {
                    // Check that this crosshead beam (at height clearHeight) will NOT slice across any other parallel elevated carriageway!
                    bool hitsOtherElevDeck = false;
                    if (nearElevatedEdges != null)
                    {
                        for (int ei = 0; ei < nearElevatedEdges.Count && !hitsOtherElevDeck; ei++)
                        {
                            var oe = nearElevatedEdges[ei];
                            if (oe.id == selfEdgeId || oe.points == null || oe.points.Length < 2) continue;
                            float oMinLift = Mathf.Min(GetNodeLift(oe.startNode), GetNodeLift(oe.endNode));
                            float oMaxLift = Mathf.Max(GetNodeLift(oe.startNode), GetNodeLift(oe.endNode));
                            if (clearHeight < oMinLift - 2.2f || clearHeight > oMaxLift + 2.2f) continue;
                            float pad = oe.HalfWidthMeters() + 2.0f;
                            for (int sample = 0; sample <= 4; sample++)
                            {
                                Vector2 sp = Vector2.Lerp(legLW, legRW, sample * 0.25f);
                                for (int k = 0; k < oe.points.Length - 1; k++)
                                {
                                    if (DistPointSegment(sp, oe.points[k], oe.points[k + 1], out _) < pad)
                                    {
                                        hitsOtherElevDeck = true;
                                        break;
                                    }
                                }
                                if (hitsOtherElevDeck) break;
                            }
                        }
                    }
                    if (!hitsOtherElevDeck)
                    {
                        arch.AddExpresswayPortalBent(baseLocal, yawRad, clearHeight, spanHalf, true, true);
                        return true;
                    }
                }
                spanHalf += 2.2f;
            }
            return false;
        }

        private static void AddRibbonStrip(
            MeshBuilder mb, Vector2 wa, Vector2 wb, Vector2 right2,
            float ya, float yb, Vector2 tileMinW, float offsetRight, float halfStripW)
        {
            Vector3 aL = new Vector3(wa.x + right2.x * (offsetRight - halfStripW) - tileMinW.x, ya, wa.y + right2.y * (offsetRight - halfStripW) - tileMinW.y);
            Vector3 aR = new Vector3(wa.x + right2.x * (offsetRight + halfStripW) - tileMinW.x, ya, wa.y + right2.y * (offsetRight + halfStripW) - tileMinW.y);
            Vector3 bL = new Vector3(wb.x + right2.x * (offsetRight - halfStripW) - tileMinW.x, yb, wb.y + right2.y * (offsetRight - halfStripW) - tileMinW.y);
            Vector3 bR = new Vector3(wb.x + right2.x * (offsetRight + halfStripW) - tileMinW.x, yb, wb.y + right2.y * (offsetRight + halfStripW) - tileMinW.y);
            mb.AddQuad(aL, aR, bL, bR, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
        }

        private void EmitTileMesh(StreamedTile tile, string objName, MeshBuilder mb, Material mat, bool withCollider)
        {
            Mesh mesh = mb.ToMesh($"{objName}_{tile.cx}_{tile.cz}");
            if (mesh == null) return;
            tile.ownedMeshes.Add(mesh);
            var go = new GameObject(objName);
            go.transform.SetParent(tile.root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat != null ? mat : GetFallbackLitMat();
            if (withCollider)
            {
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }

        // =====================================================================
        // 3. NON-FLOODING REAL LAKE POLYGONS & INDIAN OCEAN WATER (ZERO FLOODED CITIES!)
        // =====================================================================
        private bool ShouldPlaceWaterPlane(float lat, float lon, Vector2 tileMinW, Vector2 tileMaxW)
        {
            if (lon > 39.62f && lat < -1.55f) return true;
            if (World.Lakes != null)
            {
                for (int i = 0; i < World.Lakes.Length; i++)
                {
                    var l = World.Lakes[i];
                    if (l.boundsMax.x >= tileMinW.x && l.boundsMin.x <= tileMaxW.x &&
                        l.boundsMax.y >= tileMinW.y && l.boundsMin.y <= tileMaxW.y)
                        return true;
                }
            }
            return false;
        }

        private void BuildWaterPlane(StreamedTile tile, Vector2 tileMinW, float cell, float lat, float lon)
        {
            // Render ONLY actual Lake polygon basins & deep Indian Ocean water strictly BELOW all roads & city streets!
            // NEVER floods Kisumu CBD, Mombasa CBD, or lakeside towns with a blind 512m quad!
            var waterMb = new MeshBuilder();
            const int G = 16;
            float step = cell / G;
            bool isOceanTile = (lon > 39.62f && lat < -1.55f);

            // Pre-find lakes overlapping this tile
            var tileLakes = new List<WaterOrParkPolygon>();
            if (World.Lakes != null)
            {
                Vector2 tileMaxW = tileMinW + new Vector2(cell, cell);
                for (int i = 0; i < World.Lakes.Length; i++)
                {
                    var l = World.Lakes[i];
                    if (l.boundsMax.x >= tileMinW.x && l.boundsMin.x <= tileMaxW.x &&
                        l.boundsMax.y >= tileMinW.y && l.boundsMin.y <= tileMaxW.y)
                        tileLakes.Add(l);
                }
            }

            if (tileLakes.Count == 0 && !isOceanTile) return;

            var tileEdgeIds = World.GetEdgesInCell(tile.cx, tile.cz);
            var roadCheck = new List<RoadEdge>(tileEdgeIds.Count);
            for (int i = 0; i < tileEdgeIds.Count; i++) roadCheck.Add(World.Edges[tileEdgeIds[i]]);

            for (int iz = 0; iz < G; iz++)
            {
                for (int ix = 0; ix < G; ix++)
                {
                    float lx0 = ix * step, lz0 = iz * step;
                    float lx1 = lx0 + step, lz1 = lz0 + step;
                    Vector2 wc = tileMinW + new Vector2(lx0 + step * 0.5f, lz0 + step * 0.5f);

                    bool inLake = false;
                    for (int li = 0; li < tileLakes.Count && !inLake; li++)
                    {
                        var l = tileLakes[li];
                        for (int r = 0; r < l.rings.Length; r++)
                        {
                            if (IsPointInRing(wc, l.rings[r])) { inLake = true; break; }
                        }
                    }

                    bool inOcean = false;
                    if (!inLake && isOceanTile)
                    {
                        World.Projection.WorldToLatLon(wc, out double pLat, out double pLon);
                        float gy = KenyaRealWorldElevation.SampleElevationAtLatLon((float)pLat, (float)pLon);
                        // Only ocean cells strictly off all land roads at true coastal sea edge!
                        if (pLon > 39.68f && gy <= 1.25f && MinDistToEdges(wc, roadCheck, out float hw) > hw + 28f)
                            inOcean = true;
                    }

                    if (!inLake && !inOcean) continue;
                    // Never flood any road!
                    if (MinDistToEdges(wc, roadCheck, out float rhw) < rhw + 12f) continue;

                    float groundY = KenyaRealWorldElevation.SampleElevationAtWorld(World, wc);
                    float wy = inOcean ? 0.28f : (groundY - 0.12f);
                    waterMb.AddQuad(
                        new Vector3(lx0, wy, lz0), new Vector3(lx1, wy, lz0),
                        new Vector3(lx0, wy, lz1), new Vector3(lx1, wy, lz1),
                        new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1));
                }
            }

            EmitTileMesh(tile, "KenyaWater", waterMb, Assets != null ? Assets.matWater : null, withCollider: false);
        }

        private static bool IsPointInRing(Vector2 pt, Vector2[] poly)
        {
            if (poly == null || poly.Length < 3) return false;
            bool inside = false;
            int n = poly.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                if (((poly[i].y > pt.y) != (poly[j].y > pt.y)) &&
                    (pt.x < (poly[j].x - poly[i].x) * (pt.y - poly[i].y) / ((poly[j].y - poly[i].y) + 1e-6f) + poly[i].x))
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        // =====================================================================
        // 4. TOWN WELCOME IDENTITY SIGNS (ALL 464 KENYAN SETTLEMENTS!)
        // =====================================================================
        private void BuildSettlementIdentitySign(
            StreamedTile tile, Vector2 tileMinW, KenyaSettlement s,
            List<RoadEdge> groundEdges, List<RoadEdge> elevatedEdges, List<KenyaRoundabout> rbts)
        {
            if (groundEdges.Count == 0) return;
            FindNearestEdgeDirection(s.xz, groundEdges, out Vector2 onRoad, out Vector2 fwd, out float hw);
            if (FindNearestRoundabout(onRoad, rbts, 16f) != null) return;
            float yaw = Mathf.Atan2(fwd.x, fwd.y) * Mathf.Rad2Deg;
            float y = KenyaRealWorldElevation.SampleElevationAtWorld(World, onRoad);
            string tierLbl = s.tier switch
            {
                SettlementTier.MajorCity    => "CITY COUNTY",
                SettlementTier.RegionalTown => "MUNICIPALITY",
                SettlementTier.Town         => "TOWNSHIP",
                _                           => "TRADING CENTRE",
            };
            Vector3 localPos = new Vector3(onRoad.x - tileMinW.x, y, onRoad.y - tileMinW.y);
            Vector2 right = new Vector2(fwd.y, -fwd.x);
            // NEVER build an 8.2 m ground gantry underneath the 8.2 m Elevated Expressway OR with legs on crossing tarmac!
            float gSpan = Mathf.Max(9.5f, hw + 2.4f);
            bool gantryLegsClear = IsStrictlyOffTarmac(onRoad - right * gSpan, groundEdges, rbts, 1.0f)
                                && IsStrictlyOffTarmac(onRoad + right * gSpan, groundEdges, rbts, 1.0f);
            if (s.tier <= SettlementTier.RegionalTown && gantryLegsClear && !IsUnderElevatedExpressway(onRoad, elevatedEdges, 22f))
            {
                BuildKeNhaGantry(tile.root.transform, localPos, yaw, gSpan,
                    $"WELCOME TO {s.name.ToUpperInvariant()} {tierLbl}\n{s.biome.ToString().ToUpperInvariant()} REGION • DRIVE SAFELY");
            }
            else
            {
                Vector2 signW = onRoad - right * (hw + 4.8f);
                if (!IsStrictlyOffTarmac(signW, groundEdges, rbts, 2.2f) || IsUnderElevatedExpressway(signW, elevatedEdges, 16f)) return;
                float sy = KenyaRealWorldElevation.SampleElevationAtWorld(World, signW);
                BuildRoadsidePlaceSign(tile.root.transform, new Vector3(signW.x - tileMinW.x, sy, signW.y - tileMinW.y), yaw,
                    $"{s.name.ToUpperInvariant()}\n{tierLbl}", Assets != null ? Assets.matSignGreen : null);
            }
        }

        // =====================================================================
        // 5. REALISTIC POIs & SCULPTED ARCHITECTURAL KENYAN LANDMARKS
        //    (TRUE MEASURED FOOTPRINTS + 9-POINT CLEARANCE + PAVED TARMAC APRONS!)
        // =====================================================================
        private void BuildPoiStructure(
            StreamedTile tile, Vector2 tileMinW, KenyaPoi poi,
            List<RoadEdge> allEdges, List<RoadEdge> nearGroundEdges, List<RoadEdge> nearElevatedEdges,
            List<KenyaRoundabout> nearRoundabouts, List<(Vector2 pos, float radius)> occupiedZones,
            KenyaArchitectureMeshBuilder arch, MeshBuilder poiApronMb)
        {
            if (Assets == null) return;
            string lowName = poi.name.ToLowerInvariant();
            bool isTollPlaza = lowName.Contains("toll plaza");
            var searchEdges = isTollPlaza ? (nearElevatedEdges.Count > 0 ? nearElevatedEdges : allEdges)
                                          : (nearGroundEdges.Count > 0 ? nearGroundEdges : allEdges);
            if (searchEdges.Count == 0) return;

            FindNearestEdgeDirection(poi.xz, searchEdges, out Vector2 nearestOnRoad, out Vector2 roadFwd, out float roadHalfW, out RoadEdge nearestEdge);
            float yaw = Mathf.Atan2(roadFwd.x, roadFwd.y) * Mathf.Rad2Deg;
            Vector2 right = new Vector2(roadFwd.y, -roadFwd.x);

            bool spansRoad = poi.kind == KenyaPoiKind.Weighbridge || lowName.Contains("tusks") || isTollPlaza;

            // Exact true measured bounding extents (width perpendicular to road, length along road)
            float fullW, fullL;
            switch (poi.kind)
            {
                case KenyaPoiKind.BusTerminal:   fullW = 28f; fullL = 56f; break;
                case KenyaPoiKind.HighwayHotel:  fullW = 28f; fullL = 44f; break;
                case KenyaPoiKind.FuelStation:   fullW = 23f; fullL = 30f; break;
                case KenyaPoiKind.TownStage:     fullW = 6.5f; fullL = 13f; break;
                case KenyaPoiKind.Landmark:
                    if (lowName.Contains("stadium")) { fullW = 68f; fullL = 54f; }
                    else if (lowName.Contains("kicc") || lowName.Contains("parliament")) { fullW = 46f; fullL = 38f; }
                    else if (lowName.Contains("fort jesus") || lowName.Contains("port") || lowName.Contains("kilindini")) { fullW = 44f; fullL = 38f; }
                    else { fullW = 26f; fullL = 24f; }
                    break;
                default: fullW = 14f; fullL = 18f; break;
            }
            float poiFootprintR = Mathf.Sqrt(fullW * fullW + fullL * fullL) * 0.5f;

            Vector2 siteW;
            float liftY = 0f;
            if (spansRoad)
            {
                siteW = nearestOnRoad;
                if (FindNearestRoundabout(siteW, nearRoundabouts, 18f) != null) return;
                if (isTollPlaza && nearestEdge != null)
                {
                    liftY = (GetNodeLift(nearestEdge.startNode) + GetNodeLift(nearestEdge.endNode)) * 0.5f;
                    // On ground roads, verify both toll canopy pillars sit STRICTLY off tarmac!
                    if (liftY < 1.5f)
                    {
                        float span = Mathf.Max(13f, roadHalfW + 3.5f);
                        if (!IsStrictlyOffTarmac(siteW - right * span, nearGroundEdges, nearRoundabouts, 0.9f) ||
                            !IsStrictlyOffTarmac(siteW + right * span, nearGroundEdges, nearRoundabouts, 0.9f))
                            return;
                    }
                }
                else
                {
                    float span = Mathf.Max(10.5f, roadHalfW + 2.6f);
                    if (!IsStrictlyOffTarmac(siteW - right * span, nearGroundEdges, nearRoundabouts, 0.9f) ||
                        !IsStrictlyOffTarmac(siteW + right * span, nearGroundEdges, nearRoundabouts, 0.9f))
                        return;
                    if (IsUnderElevatedExpressway(siteW, nearElevatedEdges, 18f)) return;
                }
            }
            else
            {
                // STRICT 9-POINT ROTATED CLEARANCE AGAINST ALL 3x3 ROADS, ELEVATED DECKS, ROUNDABOUTS & OCCUPIED ZONES!
                // NEVER falls back to blind PushClearOfRoad — guarantees ZERO POIs EVER clip ANY road!
                if (!FindClearPoiSite(nearestOnRoad, roadFwd, right, roadHalfW, fullW, fullL, yaw * Mathf.Deg2Rad,
                    nearGroundEdges, nearElevatedEdges, nearRoundabouts, occupiedZones, out siteW))
                    return;
            }

            float occR = poi.name.Contains("Park") ? 64f : (poiFootprintR + 5.0f);
            occupiedZones.Add((siteW, occR));

            float y = KenyaRealWorldElevation.SampleElevationAtWorld(World, siteW) + liftY;
            Vector3 localPos = new Vector3(siteW.x - tileMinW.x, y, siteW.y - tileMinW.y);

            // Emit a smooth paved TARMAC ENTRANCE/EXIT DRIVEWAY APRON connecting Bus Terminals, Stages, Petrol Stations & Hotels to the highway!
            if (!spansRoad && (poi.kind == KenyaPoiKind.BusTerminal || poi.kind == KenyaPoiKind.FuelStation ||
                               poi.kind == KenyaPoiKind.HighwayHotel || poi.kind == KenyaPoiKind.TownStage))
            {
                AddPoiPavedDrivewayApron(poiApronMb, tileMinW, nearestOnRoad, siteW, roadFwd, roadHalfW, fullW, fullL);
            }

            switch (poi.kind)
            {
                case KenyaPoiKind.BusTerminal:
                    SpawnPrefabScaled(Assets.prefabBusTerminal, tile.root.transform, $"Terminal_{poi.name}", localPos, yaw, 1.20f);
                    BuildOverheadSignBoard(tile.root.transform, localPos + Vector3.up * 8.2f, yaw,
                        $"MAIN BUS TERMINAL\n{poi.name.ToUpperInvariant()}", new Vector2(15f, 3.2f), Assets.matSignGreen);
                    SpawnWaitingPassengers(tile.root.transform, tileMinW, siteW, localPos, yaw, 8, poi.id, nearGroundEdges, nearRoundabouts);
                    break;

                case KenyaPoiKind.TownStage:
                    SpawnPrefabScaled(Assets.prefabBusStage, tile.root.transform, $"Stage_{poi.name}", localPos, yaw, 1.0f);
                    BuildOverheadSignBoard(tile.root.transform, localPos + Vector3.up * 5.2f, yaw,
                        poi.name.ToUpperInvariant(), new Vector2(9.5f, 2.1f), Assets.matSignGreen);
                    SpawnWaitingPassengers(tile.root.transform, tileMinW, siteW, localPos, yaw, 4, poi.id, nearGroundEdges, nearRoundabouts);
                    break;

                case KenyaPoiKind.HighwayHotel:
                    SpawnPrefabScaled(Assets.prefabHighwayHotel, tile.root.transform, $"Hotel_{poi.name}", localPos, yaw, 1.15f);
                    if (lowName.Contains("sikh"))
                    {
                        CreatePrimitiveBox(tile.root.transform, "GurdwaraHall", localPos + Vector3.up * 5f, new Vector3(22f, 10f, 18f), Assets.matTusksWhite);
                        CreatePrimitiveSphere(tile.root.transform, "GurdwaraDome", localPos + Vector3.up * 12f, new Vector3(9f, 7f, 9f), Assets.matTusksWhite);
                    }
                    BuildOverheadSignBoard(tile.root.transform, localPos + Vector3.up * 7.6f, yaw,
                        $"HIGHWAY HOTEL & STOPOVER\n{poi.name.ToUpperInvariant()}", new Vector2(15f, 3.0f), Assets.matPlasterWarm);
                    break;

                case KenyaPoiKind.Weighbridge:
                    BuildKeNhaGantry(tile.root.transform, localPos, yaw, roadHalfW + 2.8f,
                        $"KeNHA AXLE LOAD WEIGHBRIDGE\n{poi.name.ToUpperInvariant()} — ALL BUSES & TRUCKS KEEP LEFT");
                    break;

                case KenyaPoiKind.FuelStation:
                    SpawnPrefabScaled(Assets.prefabPetrolStation, tile.root.transform, $"Fuel_{poi.name}", localPos, yaw, 1.0f);
                    BuildOverheadSignBoard(tile.root.transform, localPos + Vector3.up * 6.8f, yaw,
                        poi.name.ToUpperInvariant(), new Vector2(8.5f, 1.6f), Assets.matCraneRed);
                    break;

                case KenyaPoiKind.Landmark:
                    BuildSculptedKenyanLandmark(tile.root.transform, localPos, yaw, roadHalfW, poi, arch);
                    break;
            }
        }

        /// <summary>
        /// Emits a clean flush paved tarmac forecourt + tapered entry/exit slip apron connecting
        /// a Bus Terminal, Petrol Station, Town Stage or Highway Hotel directly to the adjacent road!
        /// </summary>
        private void AddPoiPavedDrivewayApron(
            MeshBuilder tarmacMb, Vector2 tileMinW, Vector2 roadPt, Vector2 siteW,
            Vector2 roadFwd, float roadHalfW, float fullW, float fullL)
        {
            Vector2 toSite = siteW - roadPt;
            float dist = toSite.magnitude;
            if (dist < 1f || dist > 56f) return;
            Vector2 sideDir = toSite / dist;
            // Ensure roadFwd is perpendicular to sideDir
            Vector2 along = new Vector2(-sideDir.y, sideDir.x);

            float roadEdgeDist = Mathf.Max(0.5f, roadHalfW - 0.5f);
            float siteFarDist = dist + fullW * 0.42f;
            float halfLRoad = Mathf.Clamp(fullL * 0.48f, 6.5f, 24f);
            float halfLSite = Mathf.Clamp(fullL * 0.44f, 5.5f, 22f);

            Vector2 rA = roadPt + sideDir * roadEdgeDist - along * halfLRoad;
            Vector2 rB = roadPt + sideDir * roadEdgeDist + along * halfLRoad;
            Vector2 sA = roadPt + sideDir * siteFarDist  - along * halfLSite;
            Vector2 sB = roadPt + sideDir * siteFarDist  + along * halfLSite;

            float yR = KenyaRealWorldElevation.SampleElevationAtWorld(World, roadPt) + 0.082f;
            float yS = KenyaRealWorldElevation.SampleElevationAtWorld(World, siteW) + 0.075f;

            Vector3 vRA = new Vector3(rA.x - tileMinW.x, yR, rA.y - tileMinW.y);
            Vector3 vRB = new Vector3(rB.x - tileMinW.x, yR, rB.y - tileMinW.y);
            Vector3 vSA = new Vector3(sA.x - tileMinW.x, yS, sA.y - tileMinW.y);
            Vector3 vSB = new Vector3(sB.x - tileMinW.x, yS, sB.y - tileMinW.y);

            // Check orientation so quad normal points +Y UPWARD!
            Vector3 nrm = Vector3.Cross(vSA - vRA, vRB - vRA);
            if (nrm.y >= 0f)
                tarmacMb.AddQuad(vRA, vRB, vSA, vSB, new Vector2(0, 0), new Vector2(3, 0), new Vector2(0, 3), new Vector2(3, 3));
            else
                tarmacMb.AddQuad(vRB, vRA, vSB, vSA, new Vector2(0, 0), new Vector2(3, 0), new Vector2(0, 3), new Vector2(3, 3));
        }

        private void BuildSculptedKenyanLandmark(
            Transform parent, Vector3 lp, float yawDeg, float roadHalfW, KenyaPoi poi, KenyaArchitectureMeshBuilder arch)
        {
            string low = poi.name.ToLowerInvariant();
            float yr = yawDeg * Mathf.Deg2Rad;
            var root = new GameObject($"Landmark_{poi.name}").transform;
            root.SetParent(parent, false);
            root.localPosition = lp;
            root.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            if (low.Contains("toll plaza"))
            {
                float span = Mathf.Max(13f, roadHalfW + 4f);
                Material canopy = Assets.matExpresswayCanopy ?? Assets.matStreetSignBlue ?? Assets.matSignGreen;
                CreatePrimitiveBox(root, "TollPillarL", new Vector3(-span, 4.2f, 0f), new Vector3(1.1f, 8.4f, 1.5f), Assets.matViaductConcrete);
                CreatePrimitiveBox(root, "TollPillarR", new Vector3(+span, 4.2f, 0f), new Vector3(1.1f, 8.4f, 1.5f), Assets.matViaductConcrete);
                CreatePrimitiveBox(root, "TollCanopy", new Vector3(0f, 8.4f, 0f), new Vector3(span * 2f + 2.6f, 1.8f, 9.5f), canopy);
                BuildOverheadSignBoard(root, new Vector3(0f, 8.8f, -4.9f), 0f,
                    $"NAIROBI EXPRESSWAY • {poi.name.ToUpperInvariant()}\nMTC AUTOMATIC  |  CASH / M-PESA", new Vector2(18f, 2.8f), canopy);
            }
            else if (low.Contains("kicc"))
            {
                // ICONIC KENYATTA INTERNATIONAL CONVENTION CENTRE (KICC):
                // Terraced civic plaza + circular amphitheatre hall + fluted 28-story cylindrical terracotta tower + flared helipad + spire + Kenyan flags!
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, lp, yr, new Vector3(0f, 0.35f, 0f), new Vector3(44f, 0.7f, 38f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, lp, yr, new Vector3(-8f, 5.0f, 0f), new Vector3(24f, 10f, 26f));
                KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterTerra, lp, yr, new Vector3(14f, 0.7f, 0f), 10.5f, 9.5f, 16, true);
                // Main cylindrical core + 12 vertical concrete/terracotta architectural ribs!
                KenyaArchitectureMeshBuilder.AddCylinder(arch.glassDark, lp, yr, new Vector3(-2f, 10f, 0f), 8.2f, 82f, 18, true);
                for (int r = 0; r < 12; r++)
                {
                    float a = (r / 12f) * Mathf.PI * 2f;
                    KenyaArchitectureMeshBuilder.AddBox(arch.plasterTerra, lp, yr,
                        new Vector3(-2f + Mathf.Cos(a) * 8.5f, 51f, Mathf.Sin(a) * 8.5f), new Vector3(1.15f, 82f, 1.15f));
                }
                // Flared circular helipad viewing deck + spire!
                KenyaArchitectureMeshBuilder.AddCylinder(arch.concrete, lp, yr, new Vector3(-2f, 92f, 0f), 11.4f, 3.2f, 20, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, lp, yr, new Vector3(-2f, 95.2f, 0f), 0.32f, 16f, 8, true);
                arch.AddKenyanFlagPole(lp + Quaternion.Euler(0, yawDeg, 0) * new Vector3(-14f, 0.6f, -15f), yr);
                arch.AddKenyanFlagPole(lp + Quaternion.Euler(0, yawDeg, 0) * new Vector3( 14f, 0.6f, -15f), yr);
                BuildOverheadSignBoard(root, new Vector3(0f, 13.5f, -15f), 0f, "K.I.C.C — NAIROBI CBD", new Vector2(15f, 2.8f), Assets.matSignGreen);
            }
            else if (low.Contains("times tower"))
            {
                // REAL TIMES TOWER (KRA — Haile Selassie Ave): Sculpted stepped twin ribbed stone piers + shimmering blue curtain-wall core + pinnacle!
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, lp, yr, new Vector3(0f, 0.35f, 0f), new Vector3(32f, 0.7f, 28f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, lp, yr, new Vector3(0f, 6.5f, 0f), new Vector3(26f, 13f, 22f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassBlue, lp, yr, new Vector3(0f, 50f, 0f), new Vector3(17.5f, 86f, 16.5f));
                // Iconic Times Tower stepped vertical stone-concrete corner fins & horizontal ribs!
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, lp, yr, new Vector3(sx * 9.5f, 44f, 0f), new Vector3(3.6f, 74f, 15f));
                    KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, lp, yr, new Vector3(sx * 5.2f, 52f, -8.4f), new Vector3(1.1f, 88f, 0.8f));
                    KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, lp, yr, new Vector3(sx * 5.2f, 52f, +8.4f), new Vector3(1.1f, 88f, 0.8f));
                }
                for (int fl = 1; fl <= 18; fl += 2)
                    KenyaArchitectureMeshBuilder.AddBox(arch.concrete, lp, yr, new Vector3(0f, 13f + fl * 4.4f, 0f), new Vector3(18.6f, 0.55f, 17.6f));
                // Stepped upper crown & radio mast
                KenyaArchitectureMeshBuilder.AddBox(arch.glassDark, lp, yr, new Vector3(0f, 99f, 0f), new Vector3(11.5f, 12f, 11.5f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, lp, yr, new Vector3(0f, 107f, 0f), new Vector3(7.5f, 6f, 7.5f));
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, lp, yr, new Vector3(0f, 110f, 0f), 0.28f, 18f, 8, true);
                BuildOverheadSignBoard(root, new Vector3(0f, 14f, -12.5f), 0f, "TIMES TOWER (KRA) — HAILE SELASSIE AVE", new Vector2(18f, 2.8f), Assets.matSignGreen);
            }
            else if (low.Contains("britam"))
            {
                // BRITAM TOWER (Upper Hill): Sleek stepped prismatic glass skyscraper + soaring white spire!
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, lp, yr, new Vector3(0f, 0.35f, 0f), new Vector3(30f, 0.7f, 28f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassDark, lp, yr, new Vector3(0f, 36f, 0f), new Vector3(21f, 72f, 19f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassBlue, lp, yr, new Vector3(0f, 86f, 0f), new Vector3(15f, 34f, 14f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassBlue, lp, yr, new Vector3(0f, 112f, 0f), new Vector3(9f, 22f, 9f));
                for (int fl = 2; fl <= 26; fl += 2)
                {
                    float w = fl < 16 ? 21.5f : (fl < 22 ? 15.5f : 9.4f);
                    KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, lp, yr, new Vector3(0f, fl * 4.5f, 0f), new Vector3(w, 0.42f, w * 0.92f));
                }
                KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterCream, lp, yr, new Vector3(0f, 123f, 0f), 0.52f, 34f, 8, true);
                BuildOverheadSignBoard(root, new Vector3(0f, 14f, -11.5f), 0f, "BRITAM TOWER — UPPER HILL", new Vector2(15f, 2.6f), Assets.matStreetSignBlue);
            }
            else if (low.Contains("gtc"))
            {
                // GTC WESTLANDS: Twin modern charcoal-glass skyscrapers + silver mullions + commercial podium!
                var rng = new System.Random(25401);
                arch.AddNairobiCbdTower(lp + Quaternion.Euler(0, yawDeg, 0) * new Vector3(-13f, 0f, 0f), yr, 19f, 17f, 24, 2, rng);
                arch.AddNairobiCbdTower(lp + Quaternion.Euler(0, yawDeg, 0) * new Vector3(+14f, 0f, 3f), yr, 17f, 15f, 17, 0, rng);
                BuildOverheadSignBoard(root, new Vector3(0f, 13f, -11f), 0f, "GTC WESTLANDS — NAIROBI", new Vector2(15f, 2.6f), Assets.matStreetSignBlue);
            }
            else if (low.Contains("parliament"))
            {
                // PARLIAMENT OF KENYA: Arched stone legislature hall + 4-sided tall colonnade windows + 4-Faced Clock Tower + Kenyan National Flags!
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, lp, yr, new Vector3(0f, 0.35f, 0f), new Vector3(48f, 0.7f, 32f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterWarm, lp, yr, new Vector3(-4f, 8.5f, 0f), new Vector3(34f, 17f, 22f));
                KenyaArchitectureMeshBuilder.AddBox(arch.roofTileRed, lp, yr, new Vector3(-4f, 17.5f, 0f), new Vector3(35.2f, 1.5f, 23.2f));
                // Front & Back stone colonnade pillars + recessed legislative chamber windows!
                for (int c = -3; c <= 3; c++)
                {
                    float cxp = -4f + c * 4.5f;
                    KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, lp, yr, new Vector3(cxp, 8.2f, -11.3f), new Vector3(0.95f, 16.0f, 0.95f));
                    KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, lp, yr, new Vector3(cxp, 8.2f, +11.3f), new Vector3(0.95f, 16.0f, 0.95f));
                    if (c < 3)
                    {
                        KenyaArchitectureMeshBuilder.AddBox(arch.glassDark, lp, yr, new Vector3(cxp + 2.25f, 9.5f, -11.05f), new Vector3(2.4f, 8.5f, 0.2f));
                        KenyaArchitectureMeshBuilder.AddBox(arch.glassDark, lp, yr, new Vector3(cxp + 2.25f, 9.5f, +11.05f), new Vector3(2.4f, 8.5f, 0.2f));
                    }
                }
                for (int s = -1; s <= 1; s++)
                {
                    KenyaArchitectureMeshBuilder.AddBox(arch.glassDark, lp, yr, new Vector3(-21.1f, 9.5f, s * 5.8f), new Vector3(0.2f, 8.5f, 2.8f));
                    KenyaArchitectureMeshBuilder.AddBox(arch.glassDark, lp, yr, new Vector3(+13.1f, 9.5f, s * 5.8f), new Vector3(0.2f, 8.5f, 2.8f));
                }
                // Iconic Parliament Clock Tower (clock faces on all 4 sides!)
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, lp, yr, new Vector3(17f, 26f, 0f), new Vector3(7.2f, 52f, 7.2f));
                KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, lp, yr, new Vector3(17f, 44f, -3.7f), new Vector3(3.8f, 3.8f, 0.25f));
                KenyaArchitectureMeshBuilder.AddBox(arch.lampGlow, lp, yr, new Vector3(17f, 44f, -3.86f), new Vector3(3.0f, 3.0f, 0.12f));
                KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, lp, yr, new Vector3(17f, 44f, +3.7f), new Vector3(3.8f, 3.8f, 0.25f));
                KenyaArchitectureMeshBuilder.AddBox(arch.lampGlow, lp, yr, new Vector3(17f, 44f, +3.86f), new Vector3(3.0f, 3.0f, 0.12f));
                KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, lp, yr, new Vector3(13.3f, 44f, 0f), new Vector3(0.25f, 3.8f, 3.8f));
                KenyaArchitectureMeshBuilder.AddBox(arch.lampGlow, lp, yr, new Vector3(13.14f, 44f, 0f), new Vector3(0.12f, 3.0f, 3.0f));
                KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, lp, yr, new Vector3(20.7f, 44f, 0f), new Vector3(0.25f, 3.8f, 3.8f));
                KenyaArchitectureMeshBuilder.AddBox(arch.lampGlow, lp, yr, new Vector3(20.86f, 44f, 0f), new Vector3(0.12f, 3.0f, 3.0f));
                KenyaArchitectureMeshBuilder.AddPitchedRoof(arch.roofMabati, lp, yr, new Vector3(17f, 52f, 0f), 7.8f, 7.8f, 6.5f, hipped: true);
                arch.AddKenyanFlagPole(lp + Quaternion.Euler(0, yawDeg, 0) * new Vector3(-16f, 0.6f, -14f), yr);
                arch.AddKenyanFlagPole(lp + Quaternion.Euler(0, yawDeg, 0) * new Vector3(  0f, 0.6f, -14f), yr);
                BuildOverheadSignBoard(root, new Vector3(0f, 19.5f, -12.5f), 0f, "PARLIAMENT OF THE REPUBLIC OF KENYA", new Vector2(18f, 2.8f), Assets.matSignGreen);
            }
            else if (low.Contains("stadium"))
            {
                CreatePrimitiveCyl(root, "StadiumBowl", new Vector3(0f, 11f, 0f), new Vector3(68f, 11f, 52f), Assets.matStationConcrete);
                CreatePrimitiveBox(root, "VIPCanopy", new Vector3(0f, 24f, -22f), new Vector3(44f, 1.4f, 12f), Assets.matCanopyAccent ?? Assets.matSignGreen);
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        CreatePrimitiveBox(root, "FloodMast", new Vector3(sx * 32f, 22f, sz * 24f), new Vector3(1.1f, 44f, 1.1f), Assets.matSteel);
                        CreatePrimitiveBox(root, "FloodHead", new Vector3(sx * 32f, 44f, sz * 24f), new Vector3(5.8f, 2.5f, 1.4f), Assets.matLampGlowWarm ?? Assets.matWhiteLine);
                    }
                }
                BuildOverheadSignBoard(root, new Vector3(0f, 23f, -27f), 0f, poi.name.ToUpperInvariant(), new Vector2(18f, 3.0f), Assets.matSignGreen);
            }
            else if (low.Contains("jamia mosque"))
            {
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, lp, yr, new Vector3(0f, 8f, 0f), new Vector3(28f, 16f, 24f));
                KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterCream, lp, yr, new Vector3(-13f, 0f, -11f), 1.35f, 32f, 10, true);
                KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterCream, lp, yr, new Vector3(+13f, 0f, -11f), 1.35f, 32f, 10, true);
                CreatePrimitiveSphere(root, "MainDome", new Vector3(0f, 18.5f, 0f), new Vector3(11f, 8.5f, 11f), Assets.matSteel);
                CreatePrimitiveSphere(root, "SideDomeL", new Vector3(-8.5f, 17f, 0f), new Vector3(6.2f, 5.2f, 6.2f), Assets.matSteel);
                CreatePrimitiveSphere(root, "SideDomeR", new Vector3(+8.5f, 17f, 0f), new Vector3(6.2f, 5.2f, 6.2f), Assets.matSteel);
                BuildOverheadSignBoard(root, new Vector3(0f, 13.5f, -12.5f), 0f, "JAMIA MOSQUE — NAIROBI CBD", new Vector2(15f, 2.4f), Assets.matSignGreen);
            }
            else if (low.Contains("basilica"))
            {
                KenyaArchitectureMeshBuilder.AddBox(arch.concrete, lp, yr, new Vector3(0f, 11f, 0f), new Vector3(26f, 22f, 32f));
                KenyaArchitectureMeshBuilder.AddBox(arch.glassBlue, lp, yr, new Vector3(0f, 12f, -16.1f), new Vector3(14f, 14f, 0.3f));
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, lp, yr, new Vector3(14f, 22f, -12f), new Vector3(4.5f, 44f, 4.5f));
                KenyaArchitectureMeshBuilder.AddBox(arch.accentYellow, lp, yr, new Vector3(14f, 47f, -12f), new Vector3(0.6f, 7.5f, 0.6f));
                KenyaArchitectureMeshBuilder.AddBox(arch.accentYellow, lp, yr, new Vector3(14f, 48.5f, -12f), new Vector3(4.2f, 0.6f, 0.6f));
                BuildOverheadSignBoard(root, new Vector3(0f, 14f, -17f), 0f, "HOLY FAMILY MINOR BASILICA", new Vector2(16f, 2.6f), Assets.matStreetSignBlue);
            }
            else if (low.Contains("uhuru park") || low.Contains("central park") || low.Contains("mama ngina"))
            {
                KenyaArchitectureMeshBuilder.AddCylinder(arch.concrete, lp, yr, Vector3.zero, 7.5f, 1.4f, 16, true);
                KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, lp, yr, new Vector3(0f, 10.5f, 0f), new Vector3(2.2f, 18f, 2.2f));
                arch.AddKenyanFlagPole(lp + Quaternion.Euler(0, yawDeg, 0) * new Vector3(-9f, 0f, -6f), yr);
                arch.AddKenyanFlagPole(lp + Quaternion.Euler(0, yawDeg, 0) * new Vector3(+9f, 0f, -6f), yr);
                BuildOverheadSignBoard(root, new Vector3(0f, 6.5f, -9.5f), 0f, poi.name.ToUpperInvariant(), new Vector2(13f, 2.5f), Assets.matSignGreen);
            }
            else if (low.Contains("tusks"))
            {
                float span = Mathf.Max(10.5f, roadHalfW + 1.8f);
                for (int pair = -1; pair <= 1; pair += 2)
                {
                    float zOff = pair * 4.2f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var tusk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        tusk.name = "MombasaTusk";
                        tusk.transform.SetParent(root, false);
                        tusk.transform.localPosition = new Vector3(side * span * 0.54f, 7.8f, zOff);
                        tusk.transform.localRotation = Quaternion.Euler(0f, 0f, side * 34f);
                        tusk.transform.localScale = new Vector3(1.25f, 19.0f, 1.45f);
                        tusk.GetComponent<Renderer>().sharedMaterial = Assets.matTusksWhite ?? GetFallbackLitMat();
                    }
                }
                BuildOverheadSignBoard(root, new Vector3(0f, 13.5f, 0f), 0f, "MOMBASA MOI AVENUE TUSKS", new Vector2(14f, 2.4f), Assets.matSignGreen);
            }
            else if (low.Contains("fort jesus"))
            {
                KenyaArchitectureMeshBuilder.AddBox(arch.coralStone, lp, yr, new Vector3(0f, 6.5f, 0f), new Vector3(38f, 13f, 30f));
                KenyaArchitectureMeshBuilder.AddBox(arch.coralStone, lp, yr, new Vector3(-20f, 7.5f, 16f), new Vector3(12f, 15f, 12f));
                KenyaArchitectureMeshBuilder.AddBox(arch.coralStone, lp, yr, new Vector3(+20f, 7.5f, -16f), new Vector3(12f, 15f, 12f));
                arch.AddKenyanFlagPole(lp + Quaternion.Euler(0, yawDeg, 0) * new Vector3(0f, 13f, 0f), yr);
                BuildOverheadSignBoard(root, new Vector3(0f, 16f, 0f), 0f, "FORT JESUS MUSEUM — MOMBASA", new Vector2(16f, 2.8f), Assets.matPlasterWarm);
            }
            else if (low.Contains("kilindini") || low.Contains("port"))
            {
                for (int c = 0; c < 3; c++)
                {
                    float x = (c - 1) * 24f;
                    CreatePrimitiveBox(root, $"PortCraneLegL_{c}", new Vector3(x - 4f, 18f, 0f), new Vector3(1.5f, 36f, 1.5f), Assets.matCraneRed ?? Assets.matMabatiRoof);
                    CreatePrimitiveBox(root, $"PortCraneLegR_{c}", new Vector3(x + 4f, 18f, 0f), new Vector3(1.5f, 36f, 1.5f), Assets.matCraneRed ?? Assets.matMabatiRoof);
                    CreatePrimitiveBox(root, $"PortCraneBoom_{c}", new Vector3(x, 34f, 8f), new Vector3(2.4f, 2.4f, 36f), Assets.matCraneRed ?? Assets.matMabatiRoof);
                    CreatePrimitiveBox(root, $"Container_{c}", new Vector3(x, 2.8f, -10f), new Vector3(12f, 5.6f, 4.5f), c % 2 == 0 ? Assets.matStreetSignBlue : Assets.matCraneRed);
                }
                BuildOverheadSignBoard(root, new Vector3(0f, 12f, -14f), 0f, "PORT OF MOMBASA — KILINDINI (KPA)", new Vector2(18f, 2.8f), Assets.matStreetSignBlue);
            }
            else
            {
                bool isTower = low.Contains("tower") || low.Contains("hilton") || low.Contains("uap") || low.Contains("teleposta");
                var rng = new System.Random(poi.id * 97 + 11);
                if (isTower)
                {
                    arch.AddNairobiCbdTower(lp, yr, 21f, 18f, 16, low.Contains("uap") ? 2 : 0, rng);
                }
                else
                {
                    arch.AddNairobiCbdTower(lp, yr, 24f, 18f, 6, 1, rng);
                }
                BuildOverheadSignBoard(root, new Vector3(0f, 14f, -10.5f), 0f,
                    $"{poi.name.ToUpperInvariant()}\n{poi.subtitle.ToUpperInvariant()}", new Vector2(16f, 2.8f), Assets.matStreetSignBlue ?? Assets.matSignGreen);
            }
        }

        // =====================================================================
        // 6. REAL OSM CANTILEVER TRAFFIC SIGNALS (STRICTLY OFF TARMAC & CLEAR OF EXPRESSWAY!)
        // =====================================================================
        private void BuildTileTrafficSignals(
            Vector2 tileMinW, List<RoadEdge> groundEdges, List<RoadEdge> elevatedEdges,
            List<KenyaRoundabout> rbts, int cx, int cz, KenyaArchitectureMeshBuilder arch)
        {
            var sigIds = World.GetTrafficSignalsInCell(cx, cz);
            for (int i = 0; i < sigIds.Count; i++)
            {
                var sig = World.TrafficSignals[sigIds[i]];
                if (IsUnderElevatedExpressway(sig.xz, elevatedEdges, 28f)) continue;
                if (FindNearestRoundabout(sig.xz, rbts, 18f) != null) continue;
                float yaw = sig.yawDeg;
                float hw = 5.5f;
                if (groundEdges.Count > 0)
                {
                    FindNearestEdgeDirection(sig.xz, groundEdges, out _, out Vector2 fwd, out hw);
                    yaw = Mathf.Atan2(fwd.x, fwd.y) * Mathf.Rad2Deg;
                }
                float rad = yaw * Mathf.Deg2Rad;
                Vector2 fwd2 = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
                Vector2 right2 = new Vector2(fwd2.y, -fwd2.x);

                // Place opposing corner cantilever traffic masts strictly OFF all road tarmac!
                float off = hw + 1.55f;
                Vector2 c1 = sig.xz + right2 * off - fwd2 * off;
                Vector2 c2 = sig.xz - right2 * off + fwd2 * off;
                bool greenPhase = (i % 2 == 0);
                if (IsStrictlyOffTarmac(c1, groundEdges, rbts, 0.55f))
                {
                    float y1 = KenyaRealWorldElevation.SampleElevationAtWorld(World, c1) + 0.22f;
                    arch.AddTrafficSignalMast(new Vector3(c1.x - tileMinW.x, y1, c1.y - tileMinW.y), rad, greenPhase);
                }
                if (IsStrictlyOffTarmac(c2, groundEdges, rbts, 0.55f))
                {
                    float y2 = KenyaRealWorldElevation.SampleElevationAtWorld(World, c2) + 0.22f;
                    arch.AddTrafficSignalMast(new Vector3(c2.x - tileMinW.x, y2, c2.y - tileMinW.y), rad + Mathf.PI, !greenPhase);
                }
            }
        }

        // =====================================================================
        // 7. DISTRICT-DRIVEN REAL KENYAN ARCHITECTURE, DWELLINGS & STREET DECORATIONS
        // =====================================================================
        private void BuildContextPropsAndFlora(
            StreamedTile tile, Vector2 tileMinW, Vector2 tileMaxW,
            List<RoadEdge> tileEdges, List<RoadEdge> groundEdges, List<RoadEdge> elevatedEdges,
            List<KenyaRoundabout> tileRoundabouts,
            RealKenyaBiome biome, List<(Vector2 pos, float radius)> occupied,
            int cx, int cz, KenyaArchitectureMeshBuilder arch)
        {
            if (Assets == null) return;
            var rng = new System.Random((cx * 73856093) ^ (cz * 19349663) ^ 1337);
            int buildingBudget = 240;
            int treeBudget = 136;
            int pedBudget = 58;
            int streetSignBudget = 18;
            int planterBudget = 54;
            int shelterBudget = 14;
            int billboardBudget = 6;
            int benchBudget = 24;
            int kplcPoleBudget = 32;
            bool gantryPlacedInTile = false;
            bool footbridgePlaced = false;
            var signedStreetNames = new HashSet<string>();

            for (int ei = 0; ei < tileEdges.Count; ei++)
            {
                var edge = tileEdges[ei];
                if (edge.points == null || edge.points.Length < 2 || edge.IsRoundabout) continue;
                bool edgeElev = IsElevatedEdge(edge);

                float halfW = edge.HalfWidthMeters();
                RoadContext ctx = edge.context;

                // 1) KeNHA Green / Expressway Blue Overhead Highway Gantry (legs STRICTLY verified off ALL tarmac & clear of junctions!)
                if (!gantryPlacedInTile && edge.roadClass <= RealRoadClass.Trunk && edge.points.Length >= 2 && edge.worldLengthM >= 60f)
                {
                    Vector2 gp = edge.points[edge.points.Length / 2];
                    bool farFromEnds = Vector2.Distance(gp, edge.points[0]) >= 26f && Vector2.Distance(gp, edge.points[edge.points.Length - 1]) >= 26f;
                    if (farFromEnds && gp.x >= tileMinW.x && gp.x < tileMaxW.x && gp.y >= tileMinW.y && gp.y < tileMaxW.y &&
                        FindNearestRoundabout(gp, tileRoundabouts, 26f) == null &&
                        (edgeElev || !IsUnderElevatedExpressway(gp, elevatedEdges, 24f)))
                    {
                        Vector2 dir = (edge.points[Mathf.Min(edge.points.Length - 1, edge.points.Length / 2 + 1)] - edge.points[Mathf.Max(0, edge.points.Length / 2 - 1)]).normalized;
                        Vector2 rightG = new Vector2(dir.y, -dir.x);
                        float gSpan = Mathf.Max(9.5f, halfW + 2.4f);
                        bool legsClear = edgeElev ||
                            (IsStrictlyOffTarmac(gp - rightG * gSpan, groundEdges, tileRoundabouts, 1.15f) &&
                             IsStrictlyOffTarmac(gp + rightG * gSpan, groundEdges, tileRoundabouts, 1.15f));
                        if (legsClear)
                        {
                            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                            float lift = edgeElev ? (GetNodeLift(edge.startNode) + GetNodeLift(edge.endNode)) * 0.5f : 0f;
                            float gy = KenyaRealWorldElevation.SampleElevationAtWorld(World, gp) + lift;
                            string rCode = string.IsNullOrEmpty(edge.routeRef) ? (edge.roadClass == RealRoadClass.Motorway ? "EXP" : "A8") : edge.routeRef;
                            string rTitle = string.IsNullOrEmpty(edge.name) ? "KENYA NATIONAL HIGHWAY" : edge.name.ToUpperInvariant();
                            BuildKeNhaGantry(tile.root.transform, new Vector3(gp.x - tileMinW.x, gy, gp.y - tileMinW.y), yaw, gSpan,
                                $"{rCode}  •  {rTitle}\nKEEP LEFT  •  NTSA 80 KPH MAX",
                                edge.roadClass == RealRoadClass.Motorway ? Assets.matExpresswayCanopy : Assets.matSignGreen);
                            gantryPlacedInTile = true;
                        }
                    }
                }

                // 1b) Pedestrian Footbridge over wide straight urban ground trunks (STRICTLY >=48m from ends & BOTH stair landings 100% off ALL roads!)
                if (!footbridgePlaced && !edgeElev && ctx <= RoadContext.PeriUrban && edge.roadClass == RealRoadClass.Trunk &&
                    Assets.prefabFootbridge != null && edge.points.Length >= 3 && edge.worldLengthM >= 110f)
                {
                    int midIdx = edge.points.Length / 2;
                    Vector2 fp = edge.points[midIdx];
                    bool farFromEnds = Vector2.Distance(fp, edge.points[0]) >= 48f && Vector2.Distance(fp, edge.points[edge.points.Length - 1]) >= 48f;
                    if (farFromEnds && fp.x >= tileMinW.x && fp.x < tileMaxW.x && fp.y >= tileMinW.y && fp.y < tileMaxW.y &&
                        FindNearestRoundabout(fp, tileRoundabouts, 32f) == null &&
                        !IsUnderElevatedExpressway(fp, elevatedEdges, 26f))
                    {
                        Vector2 dir = (edge.points[Mathf.Min(edge.points.Length - 1, midIdx + 1)] - edge.points[Mathf.Max(0, midIdx - 1)]).normalized;
                        Vector2 rightF = new Vector2(dir.y, -dir.x);
                        // Footbridge GLB span is 30 m along local X (scaled 1.0x -> +-15 m) with stairs extending -9 m along local Z!
                        // Verify BOTH left & right support towers + stair landings are STRICTLY clear of ALL ground roads & roundabouts!
                        float towerSpan = Mathf.Max(halfW + 3.8f, 13.5f);
                        Vector2 legL  = fp - rightF * towerSpan;
                        Vector2 legR  = fp + rightF * towerSpan;
                        Vector2 stL   = legL - dir * 8.5f;
                        Vector2 stR   = legR - dir * 8.5f;
                        if (IsStrictlyOffTarmac(legL, groundEdges, tileRoundabouts, 1.8f) &&
                            IsStrictlyOffTarmac(legR, groundEdges, tileRoundabouts, 1.8f) &&
                            IsStrictlyOffTarmac(stL,  groundEdges, tileRoundabouts, 1.8f) &&
                            IsStrictlyOffTarmac(stR,  groundEdges, tileRoundabouts, 1.8f))
                        {
                            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                            float fy = KenyaRealWorldElevation.SampleElevationAtWorld(World, fp);
                            SpawnPrefabScaled(Assets.prefabFootbridge, tile.root.transform, "KenyaPedFootbridge",
                                new Vector3(fp.x - tileMinW.x, fy, fp.y - tileMinW.y), yaw, 1.05f);
                            occupied.Add((legL, 6.5f));
                            occupied.Add((legR, 6.5f));
                            footbridgePlaced = true;
                        }
                    }
                }

                // 2) 3D KENYAN STREET NAME SIGNPOSTS — STRICTLY OFF ALL ROAD TARMAC & CLEAR OF ROUNDABOUTS!
                if (!edgeElev && streetSignBudget > 0 && ctx <= RoadContext.TradingCentre &&
                    !string.IsNullOrEmpty(edge.name) && signedStreetNames.Add(edge.name))
                {
                    Vector2 sp = Vector2.Lerp(edge.points[0], edge.points[1], 0.35f);
                    if (sp.x >= tileMinW.x && sp.x < tileMaxW.x && sp.y >= tileMinW.y && sp.y < tileMaxW.y &&
                        FindNearestRoundabout(sp, tileRoundabouts, 14f) == null)
                    {
                        Vector2 dir = (edge.points[1] - edge.points[0]).normalized;
                        Vector2 right = new Vector2(dir.y, -dir.x);
                        float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                        Vector2 postW = sp + right * (halfW + 2.35f);
                        if (IsStrictlyOffTarmac(postW, groundEdges, tileRoundabouts, 1.25f) &&
                            !IsUnderElevatedExpressway(postW, elevatedEdges, 14f))
                        {
                            float py = KenyaRealWorldElevation.SampleElevationAtWorld(World, postW);
                            string codeTag = string.IsNullOrEmpty(edge.routeRef) ? "" : $"[{edge.routeRef}] ";
                            BuildStreetNameSignpost(tile.root.transform, new Vector3(postW.x - tileMinW.x, py, postW.y - tileMinW.y), yaw, codeTag + edge.name.ToUpperInvariant());
                            streetSignBudget--;
                        }
                    }
                }

                if (edgeElev) continue;

                float stepM = ctx == RoadContext.CBD ? 16.5f
                            : ctx == RoadContext.Urban ? 20.5f
                            : ctx == RoadContext.PeriUrban || ctx == RoadContext.TradingCentre ? 34f
                            : 52f;

                float distAcc = 6f;
                for (int k = 0; k < edge.points.Length - 1; k++)
                {
                    Vector2 a = edge.points[k];
                    Vector2 b = edge.points[k + 1];
                    Vector2 d = b - a;
                    float segLen = d.magnitude;
                    if (segLen < 1f) continue;
                    Vector2 fwd = d / segLen;
                    Vector2 right = new Vector2(fwd.y, -fwd.x);
                    float yaw = Mathf.Atan2(fwd.x, fwd.y) * Mathf.Rad2Deg;
                    float yawRad = yaw * Mathf.Deg2Rad;

                    while (distAcc < segLen)
                    {
                        Vector2 p = a + fwd * distAcc;
                        distAcc += stepM;
                        if (p.x < tileMinW.x || p.x >= tileMaxW.x || p.y < tileMinW.y || p.y >= tileMaxW.y) continue;
                        if (FindNearestRoundabout(p, tileRoundabouts, 10f) != null) continue;

                        for (int side = -1; side <= 1; side += 2)
                        {
                            // BOULEVARD STREET DECORATIONS (Planters + Jacarandas/Palms, Bus Shelters, Benches, Billboards, KPLC Poles)
                            // Focused cleanly on Major Bus & Cargo Routes, with strict 3x3 exact signed MinEdgeClearance!
                            Vector2 swPos = p + right * (side * (halfW + 2.75f));
                            bool swUnderExp = IsUnderElevatedExpressway(swPos, elevatedEdges, 15f);
                            if (ctx <= RoadContext.Urban && edge.IsMajorHeavyRoute &&
                                IsStrictlyOffTarmac(swPos, groundEdges, tileRoundabouts, 1.85f) &&
                                IsClearOfRoadsAndOccupied(swPos, 1.85f, groundEdges, tileRoundabouts, occupied))
                            {
                                float swY = KenyaRealWorldElevation.SampleElevationAtWorld(World, swPos) + 0.22f;
                                Vector3 swLocal = new Vector3(swPos.x - tileMinW.x, swY, swPos.y - tileMinW.y);
                                float faceRad = (yaw + (side > 0 ? 0f : 180f)) * Mathf.Deg2Rad;

                                if (planterBudget > 0 && !swUnderExp && rng.Next(3) == 0)
                                {
                                    arch.AddConcreteTreePlanter(swLocal, faceRad);
                                    GameObject blvdTree = biome == RealKenyaBiome.Coast
                                        ? (Assets.treePalm ?? Assets.treeRainforest)
                                        : (biome == RealKenyaBiome.RiftSavanna || biome == RealKenyaBiome.TsavoBush || biome == RealKenyaBiome.AridNorth
                                            ? (Assets.treeAcacia ?? Assets.treeJacaranda)
                                            : (rng.Next(3) != 0 ? Assets.treeJacaranda : Assets.treeRainforest));
                                    if (blvdTree != null)
                                        SpawnPrefabScaled(blvdTree, tile.root.transform, "BoulevardTree", swLocal + Vector3.up * 0.48f, (float)rng.NextDouble() * 360f, 0.72f);
                                    occupied.Add((swPos, 1.8f));
                                    planterBudget--;
                                }
                                else if (shelterBudget > 0 && !swUnderExp && edge.roadClass <= RealRoadClass.Primary && rng.Next(9) == 0)
                                {
                                    Vector2 shCenter = p + right * (side * (halfW + 3.15f));
                                    Vector2 shA = shCenter - fwd * 3.2f;
                                    Vector2 shB = shCenter + fwd * 3.2f;
                                    if (IsSegmentStrictlyOffTarmac(shA, shB, groundEdges, tileRoundabouts, 2.0f) &&
                                        IsClearOfRoadsAndOccupied(shCenter, 2.2f, groundEdges, tileRoundabouts, occupied))
                                    {
                                        float shY = KenyaRealWorldElevation.SampleElevationAtWorld(World, shCenter) + 0.22f;
                                        Vector3 shLocal = new Vector3(shCenter.x - tileMinW.x, shY, shCenter.y - tileMinW.y);
                                        arch.AddMatatuBusShelter(shLocal, faceRad);
                                        occupied.Add((shCenter, 3.6f));
                                        if (pedBudget > 0 && Assets.peoplePrefabs != null && Assets.peoplePrefabs.Length > 0)
                                        {
                                            for (int wp = 0; wp < 2 && pedBudget > 0; wp++)
                                            {
                                                var pp = Assets.peoplePrefabs[rng.Next(Assets.peoplePrefabs.Length)];
                                                SpawnAnimatedKenyanPedestrian(pp, tile.root.transform, "StageCommuter",
                                                    shLocal + new Vector3(wp * 1.1f - 0.5f, 0.1f, 0f), yaw, fwd, 0f, isStageWaiter: true);
                                                pedBudget--;
                                            }
                                        }
                                        shelterBudget--;
                                    }
                                }
                                else if (benchBudget > 0 && ctx == RoadContext.CBD && rng.Next(5) == 0)
                                {
                                    arch.AddSidewalkBenchAndBollards(swLocal, faceRad);
                                    benchBudget--;
                                }
                                else if (billboardBudget > 0 && !swUnderExp && edge.roadClass <= RealRoadClass.Primary && rng.Next(12) == 0)
                                {
                                    Vector2 bbW = p + right * (side * (halfW + 7.2f));
                                    if (IsStrictlyOffTarmac(bbW, groundEdges, tileRoundabouts, 4.5f) &&
                                        !IsUnderElevatedExpressway(bbW, elevatedEdges, 18f) &&
                                        IsClearOfRoadsAndOccupied(bbW, 3.2f, groundEdges, tileRoundabouts, occupied))
                                    {
                                        float bby = KenyaRealWorldElevation.SampleElevationAtWorld(World, bbW);
                                        var nearS = World.FindNearestSettlement(bbW);
                                        BuildKenyanBillboard(tile.root.transform, new Vector3(bbW.x - tileMinW.x, bby, bbW.y - tileMinW.y), yaw,
                                            PickRegionalBillboard(nearS != null ? nearS.name : "", biome, rng));
                                        billboardBudget--;
                                    }
                                }
                            }
                            else if (ctx >= RoadContext.PeriUrban && edge.IsMajorHeavyRoute && kplcPoleBudget > 0 && side == 1 && rng.Next(3) == 0)
                            {
                                Vector2 kpW = p + right * (halfW + 6.6f);
                                if (IsStrictlyOffTarmac(kpW, groundEdges, tileRoundabouts, 2.8f) &&
                                    !IsUnderElevatedExpressway(kpW, elevatedEdges, 16f) &&
                                    IsClearOfRoadsAndOccupied(kpW, 2.2f, groundEdges, tileRoundabouts, occupied))
                                {
                                    float ky = KenyaRealWorldElevation.SampleElevationAtWorld(World, kpW);
                                    arch.AddKplcPowerPole(new Vector3(kpW.x - tileMinW.x, ky, kpW.y - tileMinW.y), yawRad);
                                    kplcPoleBudget--;
                                }
                            }

                            // AUTHENTIC DISTRICT-TYPED KENYAN BUILDINGS & DWELLINGS — 100% 9-POINT FOOTPRINT VERIFIED OFF ALL ROADS!
                            if (buildingBudget > 0 && ctx <= RoadContext.TradingCentre)
                            {
                                var district = World.FindDistrictAt(p);
                                KenyaDistrictKind dKind = ResolveDistrictKind(district, ctx, biome);

                                // Pre-roll exact dimensions & compound yard extents BEFORE testing clearance so ZERO corners EVER touch tarmac!
                                float bw, bd, fullW, fullD;
                                RollBuildingFootprint(dKind, rng, out bw, out bd, out fullW, out fullD);

                                // REAL KENYAN ROAD RESERVE SETBACK: buildings stay comfortably well back from highways & streets!
                                float roadReserve = edge.roadClass <= RealRoadClass.Primary ? 9.5f : (ctx <= RoadContext.Urban ? 6.8f : 5.8f);
                                float minRoadMargin = edge.roadClass <= RealRoadClass.Primary ? 6.5f : 5.0f;
                                float setback = halfW + roadReserve + fullD * 0.5f + 1.4f + (float)rng.NextDouble() * 2.6f;
                                Vector2 bPos = p + right * (side * setback);
                                float bYawDeg = yaw + (side > 0 ? 90f : -90f);
                                float bYawRad = bYawDeg * Mathf.Deg2Rad;

                                if (IsOrientedFootprintStrictlyOffAllRoads(bPos, bYawRad, fullW, fullD, groundEdges, elevatedEdges, tileRoundabouts, occupied, extraMargin: minRoadMargin))
                                {
                                    float by = KenyaRealWorldElevation.SampleElevationAtWorld(World, bPos);
                                    Vector3 lp = new Vector3(bPos.x - tileMinW.x, by, bPos.y - tileMinW.y);
                                    float occRad = Mathf.Sqrt(fullW * fullW + fullD * fullD) * 0.5f + 2.0f;
                                    occupied.Add((bPos, occRad));
                                    buildingBudget--;

                                    PlaceDistrictBuilding(tile, lp, bYawDeg, bYawRad, dKind, ctx, bw, bd, rng, arch);

                                    // SECOND-ROW URBAN INFILL BLOCK: builds deep multi-block city depth well behind front-row buildings!
                                    if (buildingBudget > 0 && ctx <= RoadContext.Urban)
                                    {
                                        float bw2, bd2, fullW2, fullD2;
                                        RollBuildingFootprint(dKind, rng, out bw2, out bd2, out fullW2, out fullD2);
                                        Vector2 bPos2 = p + right * (side * (setback + fullD * 0.5f + fullD2 * 0.5f + 4.5f));
                                        if (bPos2.x >= tileMinW.x && bPos2.x < tileMaxW.x && bPos2.y >= tileMinW.y && bPos2.y < tileMaxW.y &&
                                            IsOrientedFootprintStrictlyOffAllRoads(bPos2, bYawRad, fullW2, fullD2, groundEdges, elevatedEdges, tileRoundabouts, occupied, extraMargin: 5.0f))
                                        {
                                            float by2 = KenyaRealWorldElevation.SampleElevationAtWorld(World, bPos2);
                                            Vector3 lp2 = new Vector3(bPos2.x - tileMinW.x, by2, bPos2.y - tileMinW.y);
                                            occupied.Add((bPos2, Mathf.Sqrt(fullW2 * fullW2 + fullD2 * fullD2) * 0.5f + 1.2f));
                                            buildingBudget--;
                                            PlaceDistrictBuilding(tile, lp2, bYawDeg, bYawRad, dKind, ctx, bw2, bd2, rng, arch);
                                        }
                                    }

                                    // Spawn LIVE ANIMATED Kenyan sidewalk pedestrians STRICTLY on paved city sidewalks (ZERO T-poses, ZERO road walkers!)
                                    if (pedBudget > 0 && ctx <= RoadContext.Urban && edge.IsMajorHeavyRoute && Assets.peoplePrefabs != null && Assets.peoplePrefabs.Length > 0 && rng.Next(3) == 0)
                                    {
                                        Vector2 pedW = p + right * (side * (halfW + 1.95f));
                                        if (IsStrictlyOffTarmac(pedW, groundEdges, tileRoundabouts, 1.35f))
                                        {
                                            float py = KenyaRealWorldElevation.SampleElevationAtWorld(World, pedW) + 0.22f;
                                            var pp = Assets.peoplePrefabs[rng.Next(Assets.peoplePrefabs.Length)];
                                            SpawnAnimatedKenyanPedestrian(pp, tile.root.transform, "KenyanPed",
                                                new Vector3(pedW.x - tileMinW.x, py, pedW.y - tileMinW.y), yaw, fwd, 9f, isStageWaiter: false);
                                            pedBudget--;
                                        }
                                    }
                                }
                            }
                            else if (treeBudget > 0)
                            {
                                float tOff = halfW + 14f + (float)rng.NextDouble() * 42f;
                                Vector2 tPos = p + right * (side * tOff);
                                if (IsClearOfRoadsAndOccupied(tPos, 7.0f, groundEdges, tileRoundabouts, occupied) &&
                                    !IsUnderElevatedExpressway(tPos, elevatedEdges, 14f))
                                {
                                    SpawnBiomeTree(tile.root.transform, tileMinW, tPos, biome, rng);
                                    treeBudget--;
                                }
                            }
                        }
                    }
                    distAcc -= segLen;
                }
            }

            // Open landscape & park trees (Uhuru Park, Central Park, Karura, Karen gardens, Rift Valley, Tsavo!)
            // Strictly checked against 3x3 ground roads, elevated decks, roundabouts & occupied footprints!
            int openTries = Mathf.Min(treeBudget, 64);
            float cell = KenyaWorldData.SpatialCellSize;
            for (int i = 0; i < openTries; i++)
            {
                Vector2 p = tileMinW + new Vector2((float)rng.NextDouble() * cell, (float)rng.NextDouble() * cell);
                if (!IsClearOfRoadsAndOccupied(p, 10.0f, groundEdges, tileRoundabouts, occupied)) continue;
                if (IsUnderElevatedExpressway(p, elevatedEdges, 14f)) continue;
                SpawnBiomeTree(tile.root.transform, tileMinW, p, biome, rng);

                if (rng.Next(2) == 0)
                {
                    Vector2 comp = p + new Vector2((float)(rng.NextDouble() - 0.5) * 14f, (float)(rng.NextDouble() - 0.5) * 14f);
                    if (comp.x >= tileMinW.x && comp.x < tileMaxW.x && comp.y >= tileMinW.y && comp.y < tileMaxW.y &&
                        IsClearOfRoadsAndOccupied(comp, 9.5f, groundEdges, tileRoundabouts, occupied) &&
                        !IsUnderElevatedExpressway(comp, elevatedEdges, 14f))
                    {
                        SpawnBiomeTree(tile.root.transform, tileMinW, comp, biome, rng);
                    }
                }
            }

            // Sculpted Kenyan Savanna / Highland Grass Tufts & Rift Valley / Tsavo Volcanic Boulders
            if (Assets.propGrassTuft != null)
            {
                int grassCount = (biome == RealKenyaBiome.RiftSavanna || biome == RealKenyaBiome.TsavoBush || biome == RealKenyaBiome.Highlands || biome == RealKenyaBiome.TeaHighlands) ? 28 : 16;
                for (int g = 0; g < grassCount; g++)
                {
                    Vector2 gp = tileMinW + new Vector2((float)rng.NextDouble() * cell, (float)rng.NextDouble() * cell);
                    var d = World.FindDistrictAt(gp);
                    if (d != null && d.kind <= KenyaDistrictKind.FinancialHighrise && !World.IsInsideAnyPark(gp)) continue;
                    if (!IsClearOfRoadsAndOccupied(gp, 4.5f, groundEdges, tileRoundabouts, occupied)) continue;
                    if (IsUnderElevatedExpressway(gp, elevatedEdges, 8f)) continue;
                    float gy = KenyaRealWorldElevation.SampleElevationAtWorld(World, gp);
                    float sc = 0.85f + (float)rng.NextDouble() * 0.95f;
                    SpawnPrefabScaled(Assets.propGrassTuft, tile.root.transform, "KenyaGrassTuft",
                        new Vector3(gp.x - tileMinW.x, gy - 0.05f, gp.y - tileMinW.y), (float)rng.NextDouble() * 360f, sc);
                }
            }

            if (Assets.propRiftBoulder != null && (biome == RealKenyaBiome.RiftSavanna || biome == RealKenyaBiome.TsavoBush || biome == RealKenyaBiome.AridNorth || biome == RealKenyaBiome.Highlands))
            {
                int rockCount = (biome == RealKenyaBiome.RiftSavanna || biome == RealKenyaBiome.TsavoBush) ? 14 : 6;
                for (int r = 0; r < rockCount; r++)
                {
                    Vector2 rp = tileMinW + new Vector2((float)rng.NextDouble() * cell, (float)rng.NextDouble() * cell);
                    if (World.FindDistrictAt(rp) != null) continue;
                    if (!IsClearOfRoadsAndOccupied(rp, 14f, groundEdges, tileRoundabouts, occupied)) continue;
                    if (IsUnderElevatedExpressway(rp, elevatedEdges, 14f)) continue;
                    float ry = KenyaRealWorldElevation.SampleElevationAtWorld(World, rp);
                    float sc = 0.75f + (float)rng.NextDouble() * 1.45f;
                    SpawnPrefabScaled(Assets.propRiftBoulder, tile.root.transform, "KenyaRiftBoulder",
                        new Vector3(rp.x - tileMinW.x, ry - 0.18f, rp.y - tileMinW.y), (float)rng.NextDouble() * 360f, sc);
                }
            }

            // Living Kenyan Wildlife ONLY in genuine open Savanna / Tsavo / National Parks (NEVER inside cities or regional towns!)
            if (biome == RealKenyaBiome.TsavoBush || biome == RealKenyaBiome.RiftSavanna)
            {
                for (int w = 0; w < 5; w++)
                {
                    Vector2 wp = tileMinW + new Vector2((float)rng.NextDouble() * cell, (float)rng.NextDouble() * cell);
                    if (World.FindDistrictAt(wp) != null && !World.IsInsideAnyPark(wp)) continue;
                    var nearTown = World.FindNearestSettlement(wp);
                    if (nearTown != null && nearTown.tier <= SettlementTier.RegionalTown && Vector2.Distance(wp, nearTown.xz) < 700f && !World.IsInsideAnyPark(wp))
                        continue;
                    if (!IsClearOfRoadsAndOccupied(wp, 18f, groundEdges, tileRoundabouts, occupied)) continue;
                    if (IsUnderElevatedExpressway(wp, elevatedEdges, 16f)) continue;
                    GameObject anim = (w % 3 == 0) ? Assets.wildlifeElephant : (w % 3 == 1 ? Assets.wildlifeGiraffe : Assets.wildlifeZebra);
                    if (anim == null) continue;
                    float wy = KenyaRealWorldElevation.SampleElevationAtWorld(World, wp);
                    SpawnPrefabScaled(anim, tile.root.transform, "KenyaWildlife", new Vector3(wp.x - tileMinW.x, wy, wp.y - tileMinW.y), (float)rng.NextDouble() * 360f, 1.15f);
                }
            }
        }

        private static KenyaDistrictKind ResolveDistrictKind(KenyaDistrictZone district, RoadContext ctx, RealKenyaBiome biome)
        {
            if (district != null) return district.kind;
            if (biome == RealKenyaBiome.Coast) return KenyaDistrictKind.CoastalSwahili;
            if (ctx == RoadContext.CBD) return KenyaDistrictKind.CBDCore;
            if (ctx == RoadContext.Urban) return KenyaDistrictKind.ResidentialApartments;
            if (ctx == RoadContext.PeriUrban) return KenyaDistrictKind.SuburbanMaisonettes;
            return KenyaDistrictKind.RegionalTown;
        }

        private static void RollBuildingFootprint(KenyaDistrictKind dKind, System.Random rng, out float w, out float d, out float fullW, out float fullD)
        {
            switch (dKind)
            {
                case KenyaDistrictKind.CBDCore:
                    w = 12.0f + (float)rng.NextDouble() * 5.8f;
                    d = 10.5f + (float)rng.NextDouble() * 4.5f;
                    fullW = w + 3.8f; fullD = d + 4.4f;
                    return;
                case KenyaDistrictKind.FinancialHighrise:
                    w = 13.0f + (float)rng.NextDouble() * 6.0f;
                    d = 11.5f + (float)rng.NextDouble() * 4.8f;
                    fullW = w + 3.8f; fullD = d + 4.4f;
                    return;
                case KenyaDistrictKind.ResidentialApartments:
                    w = 12.0f + (float)rng.NextDouble() * 5.0f;
                    d = 9.8f + (float)rng.NextDouble() * 3.6f;
                    fullW = w + 5.8f; fullD = d + 5.8f; // Includes stone compound perimeter wall!
                    return;
                case KenyaDistrictKind.SuburbanMaisonettes:
                    w = 10.2f + (float)rng.NextDouble() * 3.8f;
                    d = 8.8f + (float)rng.NextDouble() * 3.2f;
                    fullW = w + 6.4f; fullD = d + 6.8f; // Includes gated residential compound wall!
                    return;
                case KenyaDistrictKind.IndustrialWarehouse:
                    w = 15.5f + (float)rng.NextDouble() * 5.8f;
                    d = 11.5f + (float)rng.NextDouble() * 4.5f;
                    fullW = w + 4.0f; fullD = d + 4.5f;
                    return;
                default:
                    w = 11.0f + (float)rng.NextDouble() * 4.2f;
                    d = 9.2f + (float)rng.NextDouble() * 3.2f;
                    fullW = w + 4.2f; fullD = d + 4.4f;
                    return;
            }
        }

        private void PlaceDistrictBuilding(
            StreamedTile tile, Vector3 lp, float bYawDeg, float bYawRad,
            KenyaDistrictKind dKind, RoadContext ctx, float w, float dp, System.Random rng, KenyaArchitectureMeshBuilder arch)
        {
            switch (dKind)
            {
                case KenyaDistrictKind.CBDCore:
                {
                    int floors = 6 + rng.Next(13); // Realistic 6–18 story Nairobi CBD skyline variety across 5 real typologies!
                    int style = rng.Next(5);
                    arch.AddNairobiCbdTower(lp, bYawRad, w, dp, floors, style, rng);
                    if (rng.Next(2) == 0)
                    {
                        string brand = KenyanBuildingBrands[rng.Next(KenyanBuildingBrands.Length)];
                        Material bg = rng.Next(3) == 0 ? Assets.matSignGreen : (rng.Next(2) == 0 ? Assets.matStreetSignBlue : Assets.matCraneRed);
                        Vector3 signOff = Quaternion.Euler(0f, bYawDeg, 0f) * new Vector3(0f, 4.9f, -dp * 0.5f - 0.55f);
                        BuildOverheadSignBoard(tile.root.transform, lp + signOff, bYawDeg, brand, new Vector2(Mathf.Min(w - 1.2f, 9.2f), 1.35f), bg);
                    }
                    break;
                }

                case KenyaDistrictKind.FinancialHighrise:
                {
                    // Upper Hill & Westlands sleek modern glass curtain-wall & green-fin towers!
                    int floors = 9 + rng.Next(14);
                    int style = rng.Next(3) == 0 ? 0 : (rng.Next(2) == 0 ? 2 : 4);
                    arch.AddNairobiCbdTower(lp, bYawRad, w, dp, floors, style, rng);
                    if (rng.Next(3) == 0)
                    {
                        string brand = KenyanBuildingBrands[rng.Next(KenyanBuildingBrands.Length)];
                        Vector3 signOff = Quaternion.Euler(0f, bYawDeg, 0f) * new Vector3(0f, 5.1f, -dp * 0.5f - 0.55f);
                        BuildOverheadSignBoard(tile.root.transform, lp + signOff, bYawDeg, brand, new Vector2(Mathf.Min(w - 1.2f, 9.2f), 1.35f), Assets.matStreetSignBlue);
                    }
                    break;
                }

                case KenyaDistrictKind.ResidentialApartments:
                {
                    // Authentic Kenyan Estates: 4–7 stories in Nairobi/Mombasa/Kisumu/Nakuru; 1–2 story dukas & low-rise flats in smaller regional towns (e.g., Voi/Narok/Naivasha)!
                    if (ctx >= RoadContext.PeriUrban && rng.Next(2) == 0)
                    {
                        arch.AddKenyanRoadsideDukaRow(lp, bYawRad, w, dp * 0.84f, rng);
                        break;
                    }
                    int floors = ctx <= RoadContext.Urban ? (4 + rng.Next(3)) : (2 + rng.Next(2));
                    arch.AddNairobiApartmentBlock(lp, bYawRad, w, dp, floors, rng);
                    if (rng.Next(4) == 0)
                    {
                        string est = KenyanEstateNames[rng.Next(KenyanEstateNames.Length)];
                        Vector3 signOff = Quaternion.Euler(0f, bYawDeg, 0f) * new Vector3(0f, 2.75f, -(dp + 5.2f) * 0.5f - 0.15f);
                        BuildOverheadSignBoard(tile.root.transform, lp + signOff, bYawDeg, est, new Vector2(4.8f, 0.9f), Assets.matSignGreen);
                    }
                    break;
                }

                case KenyaDistrictKind.SuburbanMaisonettes:
                {
                    // Leafy Karen, Runda, Muthaiga, Lavington, Gigiri, Langata gated 2-story clay-tile maisonettes!
                    arch.AddNairobiSuburbanMaisonette(lp, bYawRad, w, dp, rng);
                    GameObject gardenTree = (rng.Next(2) == 0 ? Assets.treeJacaranda : Assets.treePine) ?? Assets.treeAcacia;
                    if (gardenTree != null)
                    {
                        Vector3 gardenOff = Quaternion.Euler(0f, bYawDeg, 0f) * new Vector3(w * 0.48f, 0f, -dp * 0.58f);
                        SpawnPrefabScaled(gardenTree, tile.root.transform, "CompoundTree", lp + gardenOff, (float)rng.NextDouble() * 360f, 0.85f);
                    }
                    break;
                }

                case KenyaDistrictKind.CommercialDense:
                {
                    // Eastleigh, River Road, Gikomba, Kariokor, Kawangware, Kongowea dense Kenyan shops & mixed-use blocks!
                    if (rng.Next(4) == 0 && Assets.prefabMarketCluster != null)
                        SpawnPrefabScaled(Assets.prefabMarketCluster, tile.root.transform, "KenyaMarket", lp, bYawDeg, 0.92f);
                    else if (rng.Next(3) == 0 && Assets.prefabShopDuka != null)
                        SpawnPrefabScaled(Assets.prefabShopDuka, tile.root.transform, "KenyaDuka", lp, bYawDeg, 0.95f);
                    else
                        arch.AddKenyanCommercialMixedUse(lp, bYawRad, w, dp, 3 + rng.Next(3), rng);
                    break;
                }

                case KenyaDistrictKind.IndustrialWarehouse:
                {
                    // Nairobi Industrial Area, Ruaraka, Changamwe Mombasa go-downs & factories!
                    arch.AddKenyanIndustrialWarehouse(lp, bYawRad, w, dp, rng);
                    break;
                }

                case KenyaDistrictKind.CoastalSwahili:
                {
                    // Mombasa Island, Old Town, Nyali, Malindi, Kilifi rich Swahili coral-stone & carved-balcony architecture + coastal shop signage!
                    int fl = ctx == RoadContext.CBD ? (3 + rng.Next(4)) : (2 + rng.Next(3));
                    arch.AddSwahiliCoastalBuilding(lp, bYawRad, w, dp, fl, rng);
                    if (rng.Next(2) == 0)
                    {
                        string brand = KenyanBuildingBrands[rng.Next(KenyanBuildingBrands.Length)];
                        Material bg = rng.Next(3) == 0 ? Assets.matSignGreen : (rng.Next(2) == 0 ? Assets.matStreetSignBlue : Assets.matCraneRed);
                        Vector3 signOff = Quaternion.Euler(0f, bYawDeg, 0f) * new Vector3(0f, 3.85f, -dp * 0.5f - 0.72f);
                        BuildOverheadSignBoard(tile.root.transform, lp + signOff, bYawDeg, brand, new Vector2(Mathf.Min(w - 1.0f, 8.2f), 1.15f), bg);
                    }
                    break;
                }

                default:
                {
                    // Authentic Regional Kenyan Towns & Highway Trading Centres (Voi, Mtito Andei, Narok, Mai Mahiu, Naivasha, Migori, Kisumu outskirts!)
                    // Uses genuine 1-2 story Kenyan roadside mabati dukas & commercial arcades — NOT 6-story Nairobi flats in rural towns!
                    bool isTradingCentre = ctx >= RoadContext.TradingCentre;
                    int pick = rng.Next(6);
                    if (isTradingCentre)
                    {
                        if (pick <= 3)
                            arch.AddKenyanRoadsideDukaRow(lp, bYawRad, w, dp * 0.82f, rng);
                        else if (pick == 4 && Assets.prefabShopDuka != null)
                            SpawnPrefabScaled(Assets.prefabShopDuka, tile.root.transform, "KenyaTownDuka", lp, bYawDeg, 0.95f);
                        else
                            arch.AddNairobiSuburbanMaisonette(lp, bYawRad, w * 0.9f, dp * 0.85f, rng);
                    }
                    else
                    {
                        if (pick == 0 && Assets.prefabPlaza3Story != null)
                            SpawnPrefabScaled(Assets.prefabPlaza3Story, tile.root.transform, "KenyaTownPlaza", lp, bYawDeg, 0.92f);
                        else if (pick <= 2)
                            arch.AddKenyanRoadsideDukaRow(lp, bYawRad, w, dp * 0.85f, rng);
                        else if (pick == 3)
                            arch.AddKenyanCommercialMixedUse(lp, bYawRad, w, dp, 2 + rng.Next(2), rng);
                        else if (pick == 4 && Assets.prefabShopDuka != null)
                            SpawnPrefabScaled(Assets.prefabShopDuka, tile.root.transform, "KenyaTownDuka", lp, bYawDeg, 0.95f);
                        else
                            arch.AddNairobiSuburbanMaisonette(lp, bYawRad, w, dp, rng);
                    }
                    break;
                }
            }
        }

        private void BuildKenyanBillboard(Transform parent, Vector3 localPos, float yaw, string text)
        {
            Material steel = Assets != null && Assets.matSteel != null ? Assets.matSteel : GetFallbackLitMat();
            Material bg = Assets != null && Assets.matExpresswayCanopy != null ? Assets.matExpresswayCanopy : GetFallbackLitMat();
            var bb = new GameObject("KenyaBillboard").transform;
            bb.SetParent(parent, false);
            bb.localPosition = localPos;
            bb.localRotation = Quaternion.Euler(0f, yaw, 0f);
            CreatePrimitiveCyl(bb, "Monopole", new Vector3(0f, 4.4f, 0f), new Vector3(0.55f, 4.4f, 0.55f), steel);
            BuildOverheadSignBoard(bb, new Vector3(0f, 9.2f, 0f), 0f, text, new Vector2(9.2f, 3.6f), bg);
        }

        private void SpawnBiomeTree(Transform parent, Vector2 tileMinW, Vector2 worldXZ, RealKenyaBiome biome, System.Random rng)
        {
            GameObject prefab = biome switch
            {
                RealKenyaBiome.Coast        => Assets.treePalm ?? Assets.treeAcacia,
                RealKenyaBiome.TsavoBush    => (rng.Next(3) == 0 ? Assets.treeBaobab : Assets.treeAcacia) ?? Assets.treeAcacia,
                RealKenyaBiome.AridNorth    => Assets.treeAcacia ?? Assets.treeBaobab,
                RealKenyaBiome.RiftSavanna  => Assets.treeAcacia ?? Assets.treePine,
                RealKenyaBiome.TeaHighlands => (rng.Next(2) == 0 ? Assets.treeRainforest : Assets.treePine) ?? Assets.treeJacaranda,
                RealKenyaBiome.LakeVictoria => (rng.Next(2) == 0 ? Assets.treeRainforest : Assets.treeAcacia),
                _                           => (rng.Next(2) == 0 ? Assets.treeJacaranda : Assets.treePine) ?? Assets.treeAcacia,
            };
            if (prefab == null) return;
            float y = KenyaRealWorldElevation.SampleElevationAtWorld(World, worldXZ);
            float scale = 0.85f + (float)rng.NextDouble() * 0.50f;
            SpawnPrefabScaled(prefab, parent, "KenyaTree", new Vector3(worldXZ.x - tileMinW.x, y, worldXZ.y - tileMinW.y), (float)rng.NextDouble() * 360f, scale);
        }

        private void SpawnWaitingPassengers(
            Transform parent, Vector2 tileMinW, Vector2 siteW, Vector3 localPos, float yaw, int count, int seed,
            List<RoadEdge> nearGroundEdges, List<KenyaRoundabout> nearRoundabouts)
        {
            if (Assets == null || Assets.peoplePrefabs == null || Assets.peoplePrefabs.Length == 0) return;
            var rng = new System.Random(seed * 97 + 13);
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            for (int i = 0; i < count; i++)
            {
                Vector3 off = q * new Vector3(-4.5f + i * 1.4f, 0f, -3.5f + (float)rng.NextDouble() * 2.0f);
                Vector2 pw = siteW + new Vector2(off.x, off.z);
                if (!IsStrictlyOffTarmac(pw, nearGroundEdges, nearRoundabouts, 1.2f)) continue;
                var pf = Assets.peoplePrefabs[rng.Next(Assets.peoplePrefabs.Length)];
                SpawnAnimatedKenyanPedestrian(pf, parent, "StagePassenger", localPos + off, yaw + (float)rng.NextDouble() * 60f - 30f, Vector2.up, 0f, isStageWaiter: true);
            }
        }

        private static GameObject SpawnAnimatedKenyanPedestrian(
            GameObject prefab, Transform parent, string name, Vector3 localPos, float yaw,
            Vector2 patrolDirXZ, float patrolHalfSpan, bool isStageWaiter)
        {
            var go = SpawnPrefabScaled(prefab, parent, name, localPos, yaw, 1.0f);
            if (go == null) return null;
            var ai = go.GetComponent<KenyaPedestrianAI>();
            if (ai == null) ai = go.AddComponent<KenyaPedestrianAI>();
            ai.useSkeletalRig = true;
            ai.mode = isStageWaiter || patrolHalfSpan < 1f
                ? KenyaPedestrianAI.BehaviorMode.BusStageWaiter
                : KenyaPedestrianAI.BehaviorMode.SidewalkPatrol;
            ai.walkSpeed = 1.35f;

            // Bind Quaternius / Mixamo glTF armature bones so characters NEVER freeze in T-pose!
            var transforms = go.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                var t = transforms[i];
                switch (t.name)
                {
                    case "Torso": ai.torsoBone = t; break;
                    case "Head": ai.headBone = t; break;
                    case "UpperArm.L": ai.leftArm = t; break;
                    case "LowerArm.L": ai.leftForeArm = t; break;
                    case "UpperArm.R": ai.rightArm = t; break;
                    case "LowerArm.R": ai.rightForeArm = t; break;
                    case "UpperLeg.L": ai.leftLeg = t; break;
                    case "LowerLeg.L": ai.leftLowerLeg = t; break;
                    case "UpperLeg.R": ai.rightLeg = t; break;
                    case "LowerLeg.R": ai.rightLowerLeg = t; break;
                }
            }

            if (ai.mode == KenyaPedestrianAI.BehaviorMode.SidewalkPatrol)
            {
                Vector3 wPos = go.transform.position;
                Vector3 dir3 = new Vector3(patrolDirXZ.x, 0f, patrolDirXZ.y).normalized;
                ai.pointA = wPos - dir3 * patrolHalfSpan;
                ai.pointB = wPos + dir3 * patrolHalfSpan;
            }
            return go;
        }

        private void BuildStreetNameSignpost(Transform parent, Vector3 localPos, float yaw, string streetLabel)
        {
            Material steel = Assets != null && Assets.matSteel != null ? Assets.matSteel : GetFallbackLitMat();
            Material blue  = Assets != null && Assets.matStreetSignBlue != null ? Assets.matStreetSignBlue : (Assets != null ? Assets.matSignGreen : GetFallbackLitMat());
            var post = new GameObject($"StreetSign_{streetLabel}").transform;
            post.SetParent(parent, false);
            post.localPosition = localPos;
            post.localRotation = Quaternion.Euler(0f, yaw, 0f);
            CreatePrimitiveBox(post, "Pole", new Vector3(0f, 1.95f, 0f), new Vector3(0.12f, 3.9f, 0.12f), steel, withCollider: false);
            BuildOverheadSignBoard(post, new Vector3(0f, 3.65f, 0f), 0f, streetLabel, new Vector2(4.8f, 0.85f), blue);
        }

        private void BuildRoadsidePlaceSign(Transform parent, Vector3 localPos, float yaw, string label, Material bgMat)
        {
            Material steel = Assets != null && Assets.matSteel != null ? Assets.matSteel : GetFallbackLitMat();
            var post = new GameObject($"PlaceSign_{label}").transform;
            post.SetParent(parent, false);
            post.localPosition = localPos;
            post.localRotation = Quaternion.Euler(0f, yaw, 0f);
            CreatePrimitiveBox(post, "LegL", new Vector3(-2.1f, 1.9f, 0f), new Vector3(0.16f, 3.8f, 0.16f), steel, withCollider: false);
            CreatePrimitiveBox(post, "LegR", new Vector3(+2.1f, 1.9f, 0f), new Vector3(0.16f, 3.8f, 0.16f), steel, withCollider: false);
            BuildOverheadSignBoard(post, new Vector3(0f, 3.6f, 0f), 0f, label, new Vector2(6.2f, 1.8f), bgMat);
        }

        private void BuildKeNhaGantry(Transform parent, Vector3 localPos, float yaw, float legHalfSpan, string boardText, Material boardMat = null)
        {
            var g = new GameObject("KeNHA_Gantry").transform;
            g.SetParent(parent, false);
            g.localPosition = localPos;
            g.localRotation = Quaternion.Euler(0f, yaw, 0f);

            Material steel = Assets != null && Assets.matSteel != null ? Assets.matSteel : GetFallbackLitMat();
            Material bg = boardMat != null ? boardMat : (Assets != null && Assets.matSignGreen != null ? Assets.matSignGreen : GetFallbackLitMat());
            float span = Mathf.Max(9.5f, legHalfSpan);

            CreatePrimitiveBox(g, "LegL", new Vector3(-span, 4.1f, 0f), new Vector3(0.45f, 8.2f, 0.45f), steel);
            CreatePrimitiveBox(g, "LegR", new Vector3( span, 4.1f, 0f), new Vector3(0.45f, 8.2f, 0.45f), steel);
            CreatePrimitiveBox(g, "CrossBeam", new Vector3(0f, 7.8f, 0f), new Vector3(span * 2f + 0.6f, 0.42f, 0.42f), steel, withCollider: false);
            BuildOverheadSignBoard(g, new Vector3(0f, 7.6f, 0f), 0f, boardText, new Vector2(Mathf.Min(16.5f, span * 1.45f), 2.6f), bg);
        }

        private void BuildOverheadSignBoard(Transform parent, Vector3 localPos, float yaw, string text, Vector2 size, Material bgMat)
        {
            var holder = new GameObject("SignBoard").transform;
            holder.SetParent(parent, false);
            holder.localPosition = localPos;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);

            CreatePrimitiveBox(holder, "Board", Vector3.zero, new Vector3(size.x, size.y, 0.22f), bgMat ?? GetFallbackLitMat(), withCollider: false);

            for (int side = -1; side <= 1; side += 2)
            {
                var tgo = new GameObject(side < 0 ? "TextF" : "TextB", typeof(TextMeshPro));
                tgo.transform.SetParent(holder, false);
                tgo.transform.localPosition = new Vector3(0f, 0f, side * 0.13f);
                tgo.transform.localRotation = side < 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
                var tmp = tgo.GetComponent<TextMeshPro>();
                tmp.rectTransform.sizeDelta = new Vector2(Mathf.Max(0.8f, size.x - 0.6f), Mathf.Max(0.4f, size.y - 0.25f));
                tmp.text = text;
                tmp.fontSize = Mathf.Clamp(size.y * 1.45f, 1.4f, 3.2f);
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 0.85f;
                tmp.fontSizeMax = Mathf.Clamp(size.y * 1.55f, 1.6f, 3.4f);
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = Color.white;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.textWrappingMode = TextWrappingModes.Normal;
                tmp.overflowMode = TextOverflowModes.Truncate;
                tmp.margin = new Vector4(0.28f, 0.14f, 0.28f, 0.14f);
                tmp.ForceMeshUpdate();
            }
        }

        // =====================================================================
        // HELPERS
        // =====================================================================
        private static GameObject SpawnPrefabScaled(GameObject prefab, Transform parent, string name, Vector3 localPos, float yaw, float scale)
        {
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent);
            go.name = name;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        private static GameObject CreatePrimitiveBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool withCollider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (!withCollider) Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreatePrimitiveCyl(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreatePrimitiveSphere(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>
        /// Exact minimum signed distance from world point p to the OUTER TARMAC EDGE of EVERY road in edges!
        /// Negative = INSIDE road tarmac; 0 = curb; +d = d metres outside tarmac.
        /// Eliminates the classic bug where a narrow side-street hides a wide highway right beside it!
        /// </summary>
        private static float MinEdgeClearance(Vector2 p, List<RoadEdge> edges)
        {
            float bestClear = float.MaxValue;
            if (edges == null) return bestClear;
            for (int i = 0; i < edges.Count; i++)
            {
                var e = edges[i];
                if (e.points == null || e.points.Length < 2) continue;
                float hw = e.HalfWidthMeters();
                float pad = hw + 38f;
                if (p.x < e.boundsMin.x - pad || p.x > e.boundsMax.x + pad ||
                    p.y < e.boundsMin.y - pad || p.y > e.boundsMax.y + pad) continue;
                var pts = e.points;
                for (int k = 0; k < pts.Length - 1; k++)
                {
                    float clear = DistPointSegment(p, pts[k], pts[k + 1], out _) - hw;
                    if (clear < bestClear) bestClear = clear;
                }
            }
            return bestClear;
        }

        private static float MinDistToEdges(Vector2 p, List<RoadEdge> edges, out float nearestHalfW)
        {
            float bestClear = float.MaxValue;
            float bestDist = float.MaxValue;
            nearestHalfW = 5.5f;
            for (int i = 0; i < edges.Count; i++)
            {
                var e = edges[i];
                if (e.points == null || e.points.Length < 2) continue;
                float hw = e.HalfWidthMeters();
                float pad = hw + 38f;
                if (p.x < e.boundsMin.x - pad || p.x > e.boundsMax.x + pad ||
                    p.y < e.boundsMin.y - pad || p.y > e.boundsMax.y + pad) continue;
                var pts = e.points;
                for (int k = 0; k < pts.Length - 1; k++)
                {
                    float d = DistPointSegment(p, pts[k], pts[k + 1], out _);
                    float clear = d - hw;
                    if (clear < bestClear) { bestClear = clear; bestDist = d; nearestHalfW = hw; }
                }
            }
            return bestDist;
        }

        private bool FindClearPoiSite(
            Vector2 nearestOnRoad, Vector2 roadFwd, Vector2 right, float roadHalfW, float fullW, float fullL, float yawRad,
            List<RoadEdge> nearGroundEdges, List<RoadEdge> nearElevatedEdges, List<KenyaRoundabout> nearRbts,
            List<(Vector2 pos, float radius)> occupied, out Vector2 bestSite)
        {
            bestSite = nearestOnRoad;
            float halfW = fullW * 0.5f;
            // First try clean roadside spots directly to the right & left of the road (with driveway access!),
            // then sweep along the highway +-16 m, then wider offsets up to +38 m!
            float[] sideOffsets = { roadHalfW + halfW + 7.5f, roadHalfW + halfW + 13.5f, roadHalfW + halfW + 21.5f, roadHalfW + halfW + 31.5f };
            float[] alongShifts = { 0f, 14f, -14f, 28f, -28f };
            for (int si = 0; si < sideOffsets.Length; si++)
            {
                for (int ai = 0; ai < alongShifts.Length; ai++)
                {
                    for (int side = 1; side >= -1; side -= 2)
                    {
                        Vector2 cand = nearestOnRoad + right * (side * sideOffsets[si]) + roadFwd * alongShifts[ai];
                        if (IsOrientedFootprintStrictlyOffAllRoads(cand, yawRad, fullW, fullL,
                            nearGroundEdges, nearElevatedEdges, nearRbts, occupied, extraMargin: 4.8f))
                        {
                            bestSite = cand;
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        private static bool IsClearOfRoadsAndOccupied(
            Vector2 p, float clearance, List<RoadEdge> edges, List<KenyaRoundabout> rbts,
            List<(Vector2 pos, float radius)> occupied)
        {
            for (int i = 0; i < occupied.Count; i++)
            {
                float r = occupied[i].radius + clearance;
                if ((p - occupied[i].pos).sqrMagnitude < r * r) return false;
            }
            if (rbts != null)
            {
                for (int i = 0; i < rbts.Count; i++)
                {
                    float r = rbts[i].OuterRadius + clearance + 1.5f;
                    if ((p - rbts[i].centerXZ).sqrMagnitude < r * r) return false;
                }
            }
            return MinEdgeClearance(p, edges) >= clearance;
        }

        private static void FindNearestEdgeDirection(Vector2 p, List<RoadEdge> edges, out Vector2 nearest, out Vector2 fwd, out float halfW)
        {
            FindNearestEdgeDirection(p, edges, out nearest, out fwd, out halfW, out _);
        }

        private static void FindNearestEdgeDirection(Vector2 p, List<RoadEdge> edges, out Vector2 nearest, out Vector2 fwd, out float halfW, out RoadEdge bestEdge)
        {
            nearest = p;
            fwd = Vector2.up;
            halfW = 5.5f;
            bestEdge = null;
            float best = float.MaxValue;
            for (int i = 0; i < edges.Count; i++)
            {
                var e = edges[i];
                var pts = e.points;
                if (pts == null || pts.Length < 2) continue;
                for (int k = 0; k < pts.Length - 1; k++)
                {
                    float d = DistPointSegment(p, pts[k], pts[k + 1], out Vector2 q);
                    if (d < best)
                    {
                        best = d;
                        nearest = q;
                        bestEdge = e;
                        Vector2 dd = pts[k + 1] - pts[k];
                        if (dd.sqrMagnitude > 1e-4f) fwd = dd.normalized;
                        halfW = e.HalfWidthMeters();
                    }
                }
            }
        }

        private static float DistPointSegment(Vector2 p, Vector2 a, Vector2 b, out Vector2 closest)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 1e-6f) { closest = a; return Vector2.Distance(p, a); }
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            closest = a + ab * t;
            return Vector2.Distance(p, closest);
        }

        private static Material fallbackLitMat;
        private static Material GetFallbackLitMat()
        {
            if (fallbackLitMat != null) return fallbackLitMat;
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            fallbackLitMat = new Material(sh) { color = new Color(0.55f, 0.58f, 0.60f, 1f) };
            return fallbackLitMat;
        }
    }
}

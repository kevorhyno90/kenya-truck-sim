using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace KenyaStreetSim.RealWorld
{
    /// <summary>
    /// ETS2-scale 512 m runtime streaming engine for the Real Republic of Kenya.
    /// Streams vertex-height terrain (with biome-painted PBR texture + URP shadows),
    /// multi-lane batched OSM road meshes (Motorway/Trunk/Primary/Secondary/Urban/CBD streets),
    /// SGR railways, Indian Ocean / Lake Victoria water, context-driven Kenyan urbanization
    /// (Nairobi/Mombasa skylines, ribbon dukas, markets, footbridges, KeNHA gantries),
    /// realistic spaced POIs (15 major terminals, 8 highway hotels, 7 weighbridges, 164 petrol
    /// stations, 38 city landmarks), biome-accurate real 3D trees, and park wildlife.
    /// </summary>
    public sealed class KenyaRealWorldTileStreamer : MonoBehaviour
    {
        public KenyaWorldData World { get; private set; }
        public KenyaRealWorldAssetBank Assets { get; set; }
        public KenyaFloatingOrigin FloatingOrigin { get; set; }

        [Header("Streaming Radii (512 m Tiles)")]
        public int loadRadiusTiles = 2;       // 5x5 = 25 tiles (~2.56 km x 2.56 km live world)
        public int unloadRadiusTiles = 3;
        public int maxTilesPerFrame = 2;

        public Transform TilesRoot { get; private set; }
        public int LoadedTileCount => loadedTiles.Count;

        private sealed class StreamedTile
        {
            public int cx, cz;
            public long key;
            public GameObject root;
            public List<Mesh> ownedMeshes = new List<Mesh>(8);
            public List<Texture2D> ownedTextures = new List<Texture2D>(2);
        }

        private readonly Dictionary<long, StreamedTile> loadedTiles = new Dictionary<long, StreamedTile>(64);
        private readonly Queue<(int cx, int cz)> buildQueue = new Queue<(int, int)>(64);
        private readonly HashSet<long> queuedKeys = new HashSet<long>();
        private readonly List<long> unloadBuf = new List<long>(32);

        private int lastCenterCx = int.MinValue;
        private int lastCenterCz = int.MinValue;
        private Vector2 lastTrackedWorldXZ;
        private MaterialPropertyBlock terrainMpb;

        private static readonly string[] KenyanShopSigns =
        {
            "SAFARICOM • M-PESA", "NAIVAS EXPRESS", "QUICKMART", "KCB AGENT",
            "EQUITY BANK", "CO-OP KWA JIRANI", "JAVA HOUSE", "KENYA HARDWARE",
            "HIGHLAND PHARMACY", "SIMBA SPARES", "NYAMA CHOMA GRILL", "HOTEL & LODGING"
        };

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

        /// <summary>
        /// Immediately builds the 3x3 inner tiles around worldXZ so spawn/teleport drops onto solid tarmac with zero pop!
        /// </summary>
        public void StreamImmediateAround(Vector2 worldXZ, int immediateRadius = 1)
        {
            if (World == null) return;
            lastTrackedWorldXZ = worldXZ;
            int ccx = Mathf.FloorToInt(worldXZ.x / KenyaWorldData.SpatialCellSize);
            int ccz = Mathf.FloorToInt(worldXZ.y / KenyaWorldData.SpatialCellSize);
            lastCenterCx = ccx;
            lastCenterCz = ccz;

            // Unload far tiles first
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

            // Build inner core immediately so vehicle never falls through terrain/road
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

            // Queue outer ring tiles for amortized streaming over the next frames
            EnqueueMissingTiles(ccx, ccz);
            Physics.SyncTransforms();
        }

        public void UpdateStreaming(Vector2 playerWorldXZ)
        {
            if (World == null) return;
            lastTrackedWorldXZ = playerWorldXZ;
            int ccx = Mathf.FloorToInt(playerWorldXZ.x / KenyaWorldData.SpatialCellSize);
            int ccz = Mathf.FloorToInt(playerWorldXZ.y / KenyaWorldData.SpatialCellSize);

            if (ccx != lastCenterCx || ccz != lastCenterCz)
            {
                lastCenterCx = ccx;
                lastCenterCz = ccz;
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
        }

        private void EnqueueMissingTiles(int ccx, int ccz)
        {
            // Order closest tiles first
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
            for (int i = 0; i < tileEdgeIndices.Count; i++)
            {
                tileEdges.Add(World.Edges[tileEdgeIndices[i]]);
            }

            // 1. 3D Kenyan Terrain Patch (16x16 grid with smooth biome albedo texture & road subgrade dip)
            BuildTileTerrain(tile, tileMinW, tileEdges);

            // 2. Batched Multi-Lane PBR OSM Road Network (4 combined meshes: Tarmac, Murram, White, Yellow/Median)
            if (tileEdges.Count > 0)
            {
                BuildTileRoads(tile, tileMinW, tileMaxW, tileEdges);
            }

            // 3. Water plane if near Indian Ocean coast or major lake
            World.Projection.WorldToLatLon(tileCenterW, out double cLat, out double cLon);
            RealKenyaBiome biome = KenyaRealWorldElevation.ClassifyBiome((float)cLat, (float)cLon);
            if (ShouldPlaceWaterPlane((float)cLat, (float)cLon, tileMinW, tileMaxW))
            {
                BuildWaterPlane(tile, tileMinW, cell, (float)cLat, (float)cLon);
            }

            // 4. Realistic POIs in this tile (ONLY real terminals, stages, hotels, weighbridges, petrol stations, landmarks!)
            var poiIndices = World.GetPoisInCell(cx, cz);
            var occupiedZones = new List<(Vector2 pos, float radius)>(poiIndices.Count + 4);
            for (int i = 0; i < poiIndices.Count; i++)
            {
                var poi = World.Pois[poiIndices[i]];
                occupiedZones.Add((poi.xz, poi.kind == KenyaPoiKind.BusTerminal ? 48f : 32f));
                BuildPoiStructure(tile, tileMinW, poi, tileEdges);
            }

            // 5. Context-Driven Urbanization, Ribbon Development, KeNHA Gantries, Real Kenyan Trees & Wildlife
            BuildContextPropsAndFlora(tile, tileMinW, tileMaxW, tileEdges, biome, occupiedZones, cx, cz);

            return tile;
        }

        // =====================================================================
        // 1. TERRAIN MESH (with biome-painted PBR texture & road subgrade dip)
        // =====================================================================
        private void BuildTileTerrain(StreamedTile tile, Vector2 tileMinW, List<RoadEdge> tileEdges)
        {
            const int N = 16;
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

            for (int iz = 0; iz <= N; iz++)
            {
                for (int ix = 0; ix <= N; ix++)
                {
                    float lx = ix * step;
                    float lz = iz * step;
                    Vector2 w = tileMinW + new Vector2(lx, lz);
                    World.Projection.WorldToLatLon(w, out double lat, out double lon);
                    float y = KenyaRealWorldElevation.SampleElevationAtLatLon((float)lat, (float)lon);

                    // Gently depress terrain -0.24 m directly under road corridors so tarmac never Z-fights
                    float roadDist = MinDistToEdges(w, tileEdges, out float nearHalfW);
                    if (roadDist < nearHalfW + 6f)
                    {
                        float t = Mathf.Clamp01(1f - Mathf.Max(0f, roadDist - nearHalfW) / 6f);
                        y -= 0.24f * t;
                    }

                    int idx = iz * (N + 1) + ix;
                    verts[idx] = new Vector3(lx, y, lz);
                    uvs[idx] = new Vector2((float)ix / N, (float)iz / N);
                    biomeTex.SetPixel(ix, iz, KenyaRealWorldElevation.GetBiomeGroundColor((float)lat, (float)lon, w));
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
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Assets != null && Assets.matTerrain != null ? Assets.matTerrain : GetFallbackLitMat();
            terrainMpb.Clear();
            terrainMpb.SetTexture("_BaseMap", biomeTex);
            mr.SetPropertyBlock(terrainMpb);
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
        }

        // =====================================================================
        // 2. BATCHED MULTI-LANE OSM ROAD RIBBONS & JUNCTION APRONS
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

        private void BuildTileRoads(StreamedTile tile, Vector2 tileMinW, Vector2 tileMaxW, List<RoadEdge> tileEdges)
        {
            var tarmacMb = new MeshBuilder();
            var murramMb = new MeshBuilder();
            var whiteMb = new MeshBuilder();
            var yellowMb = new MeshBuilder();
            var junctionNodes = new Dictionary<int, float>();

            // Build each edge that belongs primarily to this tile (or crosses it — deduplicated by tile clip)
            for (int ei = 0; ei < tileEdges.Count; ei++)
            {
                var edge = tileEdges[ei];
                if (edge.points == null || edge.points.Length < 2) continue;

                // Assign ownership of each segment (p[k] -> p[k+1]) by its midpoint cell so ZERO double-draw across tile seams!
                float halfW = edge.HalfWidthMeters();
                bool isMotorway = edge.roadClass == RealRoadClass.Motorway;
                bool isTrunkOrPrimary = edge.roadClass <= RealRoadClass.Primary;
                bool isElevatedBridge = edge.IsBridge && isMotorway;
                float deckLift = isElevatedBridge ? 5.6f : 0.08f;

                float accumV = 0f;
                for (int k = 0; k < edge.points.Length - 1; k++)
                {
                    Vector2 p0 = edge.points[k];
                    Vector2 p1 = edge.points[k + 1];
                    Vector2 mid = (p0 + p1) * 0.5f;
                    int mcx = Mathf.FloorToInt(mid.x / KenyaWorldData.SpatialCellSize);
                    int mcz = Mathf.FloorToInt(mid.y / KenyaWorldData.SpatialCellSize);
                    if (mcx != tile.cx || mcz != tile.cz) continue;

                    Vector2 d2 = p1 - p0;
                    float segLen = d2.magnitude;
                    if (segLen < 0.25f) continue;

                    // Subdivide long rural segments every 18 m so tarmac hugs rolling Kenyan hills smoothly!
                    int sub = Mathf.Max(1, Mathf.CeilToInt(segLen / 18f));
                    Vector2 right2 = new Vector2(d2.y, -d2.x) / segLen;

                    for (int s = 0; s < sub; s++)
                    {
                        float t0 = (float)s / sub;
                        float t1 = (float)(s + 1) / sub;
                        Vector2 wa = Vector2.Lerp(p0, p1, t0);
                        Vector2 wb = Vector2.Lerp(p0, p1, t1);
                        float slen = segLen / sub;

                        float ya = KenyaRealWorldElevation.SampleElevationAtWorld(World, wa) + deckLift;
                        float yb = KenyaRealWorldElevation.SampleElevationAtWorld(World, wb) + deckLift;

                        Vector3 aL = new Vector3(wa.x - right2.x * halfW - tileMinW.x, ya, wa.y - right2.y * halfW - tileMinW.y);
                        Vector3 aR = new Vector3(wa.x + right2.x * halfW - tileMinW.x, ya, wa.y + right2.y * halfW - tileMinW.y);
                        Vector3 bL = new Vector3(wb.x - right2.x * halfW - tileMinW.x, yb, wb.y - right2.y * halfW - tileMinW.y);
                        Vector3 bR = new Vector3(wb.x + right2.x * halfW - tileMinW.x, yb, wb.y + right2.y * halfW - tileMinW.y);

                        float v0 = accumV / 8f;
                        float v1 = (accumV + slen) / 8f;
                        if (edge.IsUnpaved)
                            murramMb.AddQuad(aL, aR, bL, bR, new Vector2(0f, v0), new Vector2(2f, v0), new Vector2(0f, v1), new Vector2(2f, v1));
                        else
                            tarmacMb.AddQuad(aL, aR, bL, bR, new Vector2(0f, v0), new Vector2(2f, v0), new Vector2(0f, v1), new Vector2(2f, v1));

                        // Wide red Kenyan murram shoulders sloping smoothly down into terrain (skip on elevated motorway viaducts!)
                        if (!isElevatedBridge)
                        {
                            float shW = isTrunkOrPrimary ? 4.8f : 2.6f;
                            float drop = -0.80f;
                            Vector3 sAL = new Vector3(wa.x - right2.x * (halfW + shW) - tileMinW.x, ya + drop, wa.y - right2.y * (halfW + shW) - tileMinW.y);
                            Vector3 sBL = new Vector3(wb.x - right2.x * (halfW + shW) - tileMinW.x, yb + drop, wb.y - right2.y * (halfW + shW) - tileMinW.y);
                            Vector3 sAR = new Vector3(wa.x + right2.x * (halfW + shW) - tileMinW.x, ya + drop, wa.y + right2.y * (halfW + shW) - tileMinW.y);
                            Vector3 sBR = new Vector3(wb.x + right2.x * (halfW + shW) - tileMinW.x, yb + drop, wb.y + right2.y * (halfW + shW) - tileMinW.y);
                            murramMb.AddQuad(sAL, aL - Vector3.up * 0.03f, sBL, bL - Vector3.up * 0.03f, new Vector2(0f, v0), new Vector2(1f, v0), new Vector2(0f, v1), new Vector2(1f, v1));
                            murramMb.AddQuad(aR - Vector3.up * 0.03f, sAR, bR - Vector3.up * 0.03f, sBR, new Vector2(0f, v0), new Vector2(1f, v0), new Vector2(0f, v1), new Vector2(1f, v1));
                        }

                        // Lane markings on paved roads
                        if (!edge.IsUnpaved)
                        {
                            float lineY = 0.035f;
                            // Outer crisp white edge lines
                            float edgeOff = Mathf.Max(1.6f, halfW - 0.55f);
                            AddRibbonStrip(whiteMb, wa, wb, right2, ya + lineY, yb + lineY, tileMinW, -edgeOff, 0.12f);
                            AddRibbonStrip(whiteMb, wa, wb, right2, ya + lineY, yb + lineY, tileMinW, edgeOff, 0.12f);

                            if (!edge.IsOneWay)
                            {
                                // Double yellow center divider on Trunks/Motorways, single yellow on Primary/Secondary
                                if (isTrunkOrPrimary)
                                {
                                    AddRibbonStrip(yellowMb, wa, wb, right2, ya + lineY, yb + lineY, tileMinW, -0.17f, 0.10f);
                                    AddRibbonStrip(yellowMb, wa, wb, right2, ya + lineY, yb + lineY, tileMinW,  0.17f, 0.10f);
                                }
                                else
                                {
                                    AddRibbonStrip(yellowMb, wa, wb, right2, ya + lineY, yb + lineY, tileMinW, 0f, 0.10f);
                                }
                            }
                            else if (edge.lanes >= 2 && ((int)(accumV / 6f) % 2 == 0))
                            {
                                // Dashed white lane divider on one-way carriageways (e.g. Mombasa Rd / Nairobi Expressway)
                                AddRibbonStrip(whiteMb, wa, wb, right2, ya + lineY, yb + lineY, tileMinW, 0f, 0.10f);
                            }
                        }

                        accumV += slen;
                    }

                    // Elevated Nairobi Expressway concrete piers
                    if (isElevatedBridge && k % 2 == 0)
                    {
                        float groundY = KenyaRealWorldElevation.SampleElevationAtWorld(World, p0);
                        var pier = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        pier.name = "ExpresswayPier";
                        pier.transform.SetParent(tile.root.transform, false);
                        pier.transform.localPosition = new Vector3(p0.x - tileMinW.x, groundY + deckLift * 0.5f - 0.3f, p0.y - tileMinW.y);
                        pier.transform.localScale = new Vector3(1.8f, deckLift + 0.6f, 1.8f);
                        pier.GetComponent<Renderer>().sharedMaterial = Assets != null && Assets.matCurb != null ? Assets.matCurb : GetFallbackLitMat();
                    }
                }

                // Register junction apron nodes that fall inside this tile
                RegisterJunctionNode(edge.startNode, halfW, tileMinW, tileMaxW, junctionNodes);
                RegisterJunctionNode(edge.endNode, halfW, tileMinW, tileMaxW, junctionNodes);
            }

            // Seal intersections with smooth circular tarmac pads so multi-way Kenyan junctions have ZERO gaps
            foreach (var kv in junctionNodes)
            {
                Vector2 nw = World.Nodes[kv.Key].xz;
                float r = kv.Value + 0.6f;
                float y = KenyaRealWorldElevation.SampleElevationAtWorld(World, nw) + 0.07f;
                Vector3 c = new Vector3(nw.x - tileMinW.x, y, nw.y - tileMinW.y);
                const int segs = 12;
                int baseV = tarmacMb.verts.Count;
                tarmacMb.verts.Add(c);
                tarmacMb.uvs.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i < segs; i++)
                {
                    float ang = (i / (float)segs) * Mathf.PI * 2f;
                    float dx = Mathf.Cos(ang) * r;
                    float dz = Mathf.Sin(ang) * r;
                    tarmacMb.verts.Add(new Vector3(c.x + dx, y, c.z + dz));
                    tarmacMb.uvs.Add(new Vector2(0.5f + dx * 0.1f, 0.5f + dz * 0.1f));
                }
                for (int i = 0; i < segs; i++)
                {
                    tarmacMb.tris.Add(baseV);
                    tarmacMb.tris.Add(baseV + 1 + ((i + 1) % segs));
                    tarmacMb.tris.Add(baseV + 1 + i);
                }
            }

            EmitTileMesh(tile, "Roads_Tarmac", tarmacMb, Assets != null ? Assets.matTarmac : null, withCollider: true);
            EmitTileMesh(tile, "Roads_Murram", murramMb, Assets != null ? Assets.matMurram : null, withCollider: true);
            EmitTileMesh(tile, "Roads_WhiteLines", whiteMb, Assets != null ? Assets.matWhiteLine : null, withCollider: false);
            EmitTileMesh(tile, "Roads_YellowLines", yellowMb, Assets != null ? Assets.matYellowLine : null, withCollider: false);
        }

        private void RegisterJunctionNode(int nodeId, float halfW, Vector2 tileMinW, Vector2 tileMaxW, Dictionary<int, float> dict)
        {
            if (nodeId < 0 || nodeId >= World.Nodes.Length) return;
            Vector2 p = World.Nodes[nodeId].xz;
            if (p.x < tileMinW.x || p.x >= tileMaxW.x || p.y < tileMinW.y || p.y >= tileMaxW.y) return;
            if (!dict.TryGetValue(nodeId, out float prev) || halfW > prev) dict[nodeId] = halfW;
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
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
            }
        }

        // =====================================================================
        // 3. INDIAN OCEAN & LAKE VICTORIA / NAIVASHA / NAKURU WATER PLANES
        // =====================================================================
        private bool ShouldPlaceWaterPlane(float lat, float lon, Vector2 tileMinW, Vector2 tileMaxW)
        {
            if (lon > 39.55f && lat < -1.55f) return true; // Indian Ocean (Mombasa, Nyali, Kilifi, Malindi, Lamu)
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
            float waterY = (lon > 39.55f && lat < -1.55f)
                ? 0.65f
                : KenyaRealWorldElevation.SampleElevationAtLatLon(lat, lon) - 0.85f;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.name = "KenyaWater";
            go.transform.SetParent(tile.root.transform, false);
            go.transform.localPosition = new Vector3(cell * 0.5f, waterY, cell * 0.5f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(cell, cell, 1f);
            var mr = go.GetComponent<Renderer>();
            mr.sharedMaterial = Assets != null && Assets.matWater != null ? Assets.matWater : GetFallbackLitMat();
        }

        // =====================================================================
        // 4. REALISTIC POIs: 15 TERMINALS, 8 HOTELS, 7 WEIGHBRIDGES, 38 LANDMARKS
        // =====================================================================
        private void BuildPoiStructure(StreamedTile tile, Vector2 tileMinW, KenyaPoi poi, List<RoadEdge> tileEdges)
        {
            if (Assets == null) return;
            FindNearestEdgeDirection(poi.xz, tileEdges, out Vector2 nearestOnRoad, out Vector2 roadFwd, out float roadHalfW);
            float yaw = Mathf.Atan2(roadFwd.x, roadFwd.y) * Mathf.Rad2Deg;
            Vector2 right = new Vector2(roadFwd.y, -roadFwd.x);

            // Offset roadside structures cleanly OFF the tarmac (except overhead arches like Mombasa Tusks & Weighbridge gantry)
            bool spansRoad = poi.kind == KenyaPoiKind.Weighbridge || poi.name.Contains("Tusks");
            Vector2 siteW = spansRoad ? nearestOnRoad : PushClearOfRoad(poi.xz, nearestOnRoad, right, roadHalfW + 18f);
            float y = KenyaRealWorldElevation.SampleElevationAtWorld(World, siteW);
            Vector3 localPos = new Vector3(siteW.x - tileMinW.x, y, siteW.y - tileMinW.y);

            switch (poi.kind)
            {
                case KenyaPoiKind.BusTerminal:
                    SpawnPrefabScaled(Assets.prefabBusTerminal, tile.root.transform, $"Terminal_{poi.name}", localPos, yaw, 1.35f);
                    BuildOverheadSignBoard(tile.root.transform, localPos + Vector3.up * 7.8f, yaw,
                        $"MAIN BUS TERMINAL\n{poi.name.ToUpperInvariant()}", new Vector2(14f, 3.2f), Assets.matSignGreen);
                    SpawnWaitingPassengers(tile.root.transform, localPos, yaw, 7, poi.id);
                    break;

                case KenyaPoiKind.TownStage:
                    SpawnPrefabScaled(Assets.prefabBusStage, tile.root.transform, $"Stage_{poi.name}", localPos, yaw, 1.0f);
                    BuildOverheadSignBoard(tile.root.transform, localPos + Vector3.up * 5.2f, yaw,
                        poi.name.ToUpperInvariant(), new Vector2(9f, 2.0f), Assets.matSignGreen);
                    SpawnWaitingPassengers(tile.root.transform, localPos, yaw, 4, poi.id);
                    break;

                case KenyaPoiKind.HighwayHotel:
                    SpawnPrefabScaled(Assets.prefabHighwayHotel, tile.root.transform, $"Hotel_{poi.name}", localPos, yaw, 1.25f);
                    BuildOverheadSignBoard(tile.root.transform, localPos + Vector3.up * 7.2f, yaw,
                        $"HIGHWAY HOTEL & STOPOVER\n{poi.name.ToUpperInvariant()}", new Vector2(14f, 3.0f), Assets.matPlasterWarm);
                    break;

                case KenyaPoiKind.Weighbridge:
                    BuildKeNhaGantry(tile.root.transform, localPos, yaw, roadHalfW + 2.5f,
                        $"KeNHA AXLE LOAD WEIGHBRIDGE\n{poi.name.ToUpperInvariant()} — ALL BUSES & TRUCKS KEEP LEFT");
                    break;

                case KenyaPoiKind.FuelStation:
                    SpawnPrefabScaled(Assets.prefabPetrolStation, tile.root.transform, $"Fuel_{poi.name}", localPos, yaw, 1.05f);
                    break;

                case KenyaPoiKind.Landmark:
                    BuildKenyanLandmark(tile.root.transform, localPos, yaw, roadHalfW, poi);
                    break;
            }
        }

        private void BuildKenyanLandmark(Transform parent, Vector3 localPos, float yaw, float roadHalfW, KenyaPoi poi)
        {
            string low = poi.name.ToLowerInvariant();
            var root = new GameObject($"Landmark_{poi.name}").transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);

            if (low.Contains("kicc"))
            {
                // Iconic fluted KICC cylindrical concrete tower + cantilevered plenary hall + rooftop helipad!
                CreatePrimitiveBox(root, "KICC_PlenaryBase", new Vector3(0f, 5f, 0f), new Vector3(32f, 10f, 26f), Assets.matStationConcrete);
                CreatePrimitiveCyl(root, "KICC_MainTower", new Vector3(0f, 52f, 0f), new Vector3(17f, 48f, 17f), Assets.matPlasterWarm);
                CreatePrimitiveCyl(root, "KICC_HelipadCrown", new Vector3(0f, 101f, 0f), new Vector3(21f, 2.2f, 21f), Assets.matStationConcrete);
                CreatePrimitiveCyl(root, "KICC_Spire", new Vector3(0f, 109f, 0f), new Vector3(0.6f, 8f, 0.6f), Assets.matSteel);
                BuildOverheadSignBoard(root, new Vector3(0f, 14f, -14f), 0f, "K.I.C.C — NAIROBI", new Vector2(14f, 2.8f), Assets.matSignGreen);
            }
            else if (low.Contains("tusks"))
            {
                // Iconic Mombasa Moi Avenue Crossed White Ivory Tusks Arch spanning the boulevard!
                float span = Mathf.Max(9.5f, roadHalfW + 1.5f);
                for (int pair = -1; pair <= 1; pair += 2)
                {
                    float zOff = pair * 3.8f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var tusk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        tusk.name = "MombasaTusk";
                        tusk.transform.SetParent(root, false);
                        tusk.transform.localPosition = new Vector3(side * span * 0.55f, 7.2f, zOff);
                        tusk.transform.localRotation = Quaternion.Euler(0f, 0f, side * 34f);
                        tusk.transform.localScale = new Vector3(1.1f, 17.5f, 1.3f);
                        tusk.GetComponent<Renderer>().sharedMaterial = Assets.matTusksWhite ?? GetFallbackLitMat();
                    }
                }
            }
            else if (low.Contains("fort jesus"))
            {
                // Coral-stone 16th-century Mombasa Fort Jesus ramparts & bastions
                CreatePrimitiveBox(root, "FortJesus_Keep", new Vector3(0f, 6.5f, 0f), new Vector3(36f, 13f, 28f), Assets.matCoralStone ?? Assets.matPlasterWarm);
                CreatePrimitiveBox(root, "FortJesus_BastionNW", new Vector3(-19f, 7.5f, 15f), new Vector3(11f, 15f, 11f), Assets.matCoralStone ?? Assets.matPlasterWarm);
                CreatePrimitiveBox(root, "FortJesus_BastionSE", new Vector3(19f, 7.5f, -15f), new Vector3(11f, 15f, 11f), Assets.matCoralStone ?? Assets.matPlasterWarm);
                BuildOverheadSignBoard(root, new Vector3(0f, 15f, 0f), 0f, "FORT JESUS — MOMBASA", new Vector2(15f, 2.8f), Assets.matPlasterWarm);
            }
            else if (low.Contains("kilindini") || low.Contains("port"))
            {
                // Kilindini Port Mombasa red & white Ship-to-Shore gantry cranes + shipping containers!
                for (int c = 0; c < 3; c++)
                {
                    float x = (c - 1) * 24f;
                    CreatePrimitiveBox(root, $"PortCraneLegL_{c}", new Vector3(x - 4f, 18f, 0f), new Vector3(1.5f, 36f, 1.5f), Assets.matCraneRed ?? Assets.matMabatiRoof);
                    CreatePrimitiveBox(root, $"PortCraneLegR_{c}", new Vector3(x + 4f, 18f, 0f), new Vector3(1.5f, 36f, 1.5f), Assets.matCraneRed ?? Assets.matMabatiRoof);
                    CreatePrimitiveBox(root, $"PortCraneBoom_{c}", new Vector3(x, 34f, 8f), new Vector3(2.4f, 2.4f, 36f), Assets.matCraneRed ?? Assets.matMabatiRoof);
                }
            }
            else if (low.Contains("times tower") || low.Contains("upper hill") || low.Contains("teleposta") || low.Contains("hilton"))
            {
                float h = low.Contains("times") ? 92f : (low.Contains("upper hill") ? 84f : 64f);
                CreatePrimitiveBox(root, "TowerBody", new Vector3(0f, h * 0.5f, 0f), new Vector3(22f, h, 20f), Assets.matSkyscraperGlass ?? Assets.matOfficeFacade);
                CreatePrimitiveBox(root, "TowerCrown", new Vector3(0f, h + 2.5f, 0f), new Vector3(18f, 5f, 16f), Assets.matStationConcrete);
                BuildOverheadSignBoard(root, new Vector3(0f, 12f, -11f), 0f, poi.name.ToUpperInvariant(), new Vector2(14f, 2.6f), Assets.matSignGreen);
            }
            else
            {
                // Recognizable civic landmark block (Parliament, City Hall, Archives, Stadium, SGR Terminus, Airports)
                CreatePrimitiveBox(root, "LandmarkHall", new Vector3(0f, 11f, 0f), new Vector3(28f, 22f, 22f), Assets.matOfficeFacade ?? Assets.matPlasterCream);
                BuildOverheadSignBoard(root, new Vector3(0f, 24f, 0f), 0f, poi.name.ToUpperInvariant(), new Vector2(16f, 2.8f), Assets.matSignGreen);
            }
        }

        // =====================================================================
        // 5. CONTEXT-DRIVEN URBANIZATION, RIBBON DEVELOPMENT, TREES & WILDLIFE
        // =====================================================================
        private void BuildContextPropsAndFlora(
            StreamedTile tile, Vector2 tileMinW, Vector2 tileMaxW,
            List<RoadEdge> tileEdges, RealKenyaBiome biome,
            List<(Vector2 pos, float radius)> occupied, int cx, int cz)
        {
            if (Assets == null) return;
            var rng = new System.Random((cx * 73856093) ^ (cz * 19349663) ^ 1337);
            int buildingBudget = 115;
            int treeBudget = 52;
            int pedBudget = 20;
            bool gantryPlacedInTile = false;

            for (int ei = 0; ei < tileEdges.Count; ei++)
            {
                var edge = tileEdges[ei];
                if (edge.points == null || edge.points.Length < 2) continue;

                float halfW = edge.HalfWidthMeters();
                RoadContext ctx = edge.context;

                // Place one crisp KeNHA green overhead direction gantry per tile on Motorway/Trunk corridors!
                if (!gantryPlacedInTile && edge.roadClass <= RealRoadClass.Trunk && !string.IsNullOrEmpty(edge.routeRef) && edge.points.Length >= 2)
                {
                    Vector2 gp = edge.points[edge.points.Length / 2];
                    if (gp.x >= tileMinW.x && gp.x < tileMaxW.x && gp.y >= tileMinW.y && gp.y < tileMaxW.y)
                    {
                        Vector2 dir = (edge.points[Mathf.Min(edge.points.Length - 1, edge.points.Length / 2 + 1)] - edge.points[Mathf.Max(0, edge.points.Length / 2 - 1)]).normalized;
                        float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                        float gy = KenyaRealWorldElevation.SampleElevationAtWorld(World, gp);
                        string roadTitle = string.IsNullOrEmpty(edge.name) ? "NATIONAL TRUNK HIGHWAY" : edge.name.ToUpperInvariant();
                        BuildKeNhaGantry(tile.root.transform, new Vector3(gp.x - tileMinW.x, gy, gp.y - tileMinW.y), yaw, halfW + 1.8f,
                            $"{edge.routeRef}  •  {roadTitle}\nKEEP LEFT  •  NTSA 80 KPH MAX");
                        gantryPlacedInTile = true;
                    }
                }

                // Walk along edge segments inside this tile and populate buildings/shops/trees by real context!
                float stepM = ctx == RoadContext.CBD ? 26f
                            : ctx == RoadContext.Urban ? 34f
                            : ctx == RoadContext.PeriUrban || ctx == RoadContext.TradingCentre ? 46f
                            : 58f;

                float distAcc = 0f;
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

                    while (distAcc < segLen)
                    {
                        Vector2 p = a + fwd * distAcc;
                        distAcc += stepM;
                        if (p.x < tileMinW.x || p.x >= tileMaxW.x || p.y < tileMinW.y || p.y >= tileMaxW.y) continue;

                        for (int side = -1; side <= 1; side += 2)
                        {
                            // CBD / Urban / PeriUrban / TradingCentre -> Real Kenyan buildings & shops!
                            if (buildingBudget > 0 && ctx <= RoadContext.TradingCentre)
                            {
                                float setback = halfW + (ctx == RoadContext.CBD ? 12.2f : 13.5f) + (float)rng.NextDouble() * 3.5f;
                                Vector2 bPos = p + right * (side * setback);
                                if (IsClearOfRoadsAndOccupied(bPos, 6.2f, tileEdges, occupied))
                                {
                                    float by = KenyaRealWorldElevation.SampleElevationAtWorld(World, bPos);
                                    Vector3 lp = new Vector3(bPos.x - tileMinW.x, by, bPos.y - tileMinW.y);
                                    float bYaw = yaw + (side > 0 ? -90f : 90f);
                                    occupied.Add((bPos, 9.5f));
                                    buildingBudget--;

                                    if (ctx == RoadContext.CBD)
                                    {
                                        // Multi-story Nairobi/Mombasa/Kisumu glass office & windowed coastal commercial blocks!
                                        float w = 11f + (float)rng.NextDouble() * 7f;
                                        float h = (biome == RealKenyaBiome.Coast ? 16f : 22f) + (float)rng.NextDouble() * (biome == RealKenyaBiome.Coast ? 24f : 46f);
                                        float dp = 10f + (float)rng.NextDouble() * 5f;
                                        Material mat = (rng.Next(3) == 0) ? Assets.matSkyscraperGlass : Assets.matOfficeFacade;
                                        var bGo = CreatePrimitiveBox(tile.root.transform, "CityTower", lp + Vector3.up * (h * 0.5f), new Vector3(w, h, dp), mat ?? GetFallbackLitMat());
                                        bGo.transform.localRotation = Quaternion.Euler(0f, bYaw, 0f);
                                    }
                                    else if (ctx == RoadContext.Urban && rng.Next(2) == 0 && Assets.prefabPlaza3Story != null)
                                    {
                                        SpawnPrefabScaled(Assets.prefabPlaza3Story, tile.root.transform, "KenyaPlaza", lp, bYaw, 1.0f);
                                    }
                                    else if (Assets.prefabShopDuka != null)
                                    {
                                        GameObject prefab = (ctx == RoadContext.TradingCentre && rng.Next(6) == 0 && Assets.prefabMarketCluster != null)
                                            ? Assets.prefabMarketCluster
                                            : Assets.prefabShopDuka;
                                        SpawnPrefabScaled(prefab, tile.root.transform, "KenyaDuka", lp, bYaw, 1.0f);
                                    }

                                    // Sidewalk pedestrians in cities & trading centres
                                    if (pedBudget > 0 && Assets.peoplePrefabs != null && Assets.peoplePrefabs.Length > 0 && rng.Next(3) == 0)
                                    {
                                        Vector2 pedW = p + right * (side * (halfW + 3.0f));
                                        float py = KenyaRealWorldElevation.SampleElevationAtWorld(World, pedW);
                                        var pp = Assets.peoplePrefabs[rng.Next(Assets.peoplePrefabs.Length)];
                                        SpawnPrefabScaled(pp, tile.root.transform, "KenyanPed", new Vector3(pedW.x - tileMinW.x, py, pedW.y - tileMinW.y), yaw, 1.0f);
                                        pedBudget--;
                                    }
                                }
                            }
                            else if (treeBudget > 0)
                            {
                                // Roadside Kenyan biome trees (Baobabs in Tsavo, Palms on Coast, Jacaranda in Highlands, Acacia in Rift!)
                                float tOff = halfW + 14f + (float)rng.NextDouble() * 42f;
                                Vector2 tPos = p + right * (side * tOff);
                                if (IsClearOfRoadsAndOccupied(tPos, 6f, tileEdges, occupied))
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

            // Scatter natural Kenyan landscape trees + Tsavo/Rift wildlife across open countryside of the tile
            int openTries = Mathf.Min(treeBudget, 24);
            float cell = KenyaWorldData.SpatialCellSize;
            for (int i = 0; i < openTries; i++)
            {
                Vector2 p = tileMinW + new Vector2((float)rng.NextDouble() * cell, (float)rng.NextDouble() * cell);
                if (!IsClearOfRoadsAndOccupied(p, 11f, tileEdges, occupied)) continue;
                SpawnBiomeTree(tile.root.transform, tileMinW, p, biome, rng);
            }

            // Iconic Kenyan wildlife in Tsavo Bush & Rift Savanna corridors (Elephants, Giraffes, Zebras — safely off tarmac!)
            if (biome == RealKenyaBiome.TsavoBush || biome == RealKenyaBiome.RiftSavanna)
            {
                for (int w = 0; w < 3; w++)
                {
                    Vector2 wp = tileMinW + new Vector2((float)rng.NextDouble() * cell, (float)rng.NextDouble() * cell);
                    if (!IsClearOfRoadsAndOccupied(wp, 18f, tileEdges, occupied)) continue;
                    GameObject anim = (w == 0) ? Assets.wildlifeElephant : (w == 1 ? Assets.wildlifeGiraffe : Assets.wildlifeZebra);
                    if (anim == null) continue;
                    float wy = KenyaRealWorldElevation.SampleElevationAtWorld(World, wp);
                    SpawnPrefabScaled(anim, tile.root.transform, "KenyaWildlife", new Vector3(wp.x - tileMinW.x, wy, wp.y - tileMinW.y), (float)rng.NextDouble() * 360f, 1.1f);
                }
            }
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
                _                           => (rng.Next(3) == 0 ? Assets.treeJacaranda : Assets.treePine) ?? Assets.treeAcacia,
            };
            if (prefab == null) return;
            float y = KenyaRealWorldElevation.SampleElevationAtWorld(World, worldXZ);
            float scale = 0.85f + (float)rng.NextDouble() * 0.50f;
            SpawnPrefabScaled(prefab, parent, "KenyaTree", new Vector3(worldXZ.x - tileMinW.x, y, worldXZ.y - tileMinW.y), (float)rng.NextDouble() * 360f, scale);
        }

        private void SpawnWaitingPassengers(Transform parent, Vector3 localPos, float yaw, int count, int seed)
        {
            if (Assets == null || Assets.peoplePrefabs == null || Assets.peoplePrefabs.Length == 0) return;
            var rng = new System.Random(seed * 97 + 13);
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            for (int i = 0; i < count; i++)
            {
                Vector3 off = q * new Vector3(-6f + i * 2.1f, 0f, -5.5f + (float)rng.NextDouble() * 2.0f);
                var pf = Assets.peoplePrefabs[rng.Next(Assets.peoplePrefabs.Length)];
                SpawnPrefabScaled(pf, parent, "StagePassenger", localPos + off, yaw + (float)rng.NextDouble() * 60f - 30f, 1.0f);
            }
        }

        private void BuildKeNhaGantry(Transform parent, Vector3 localPos, float yaw, float legHalfSpan, string boardText)
        {
            var g = new GameObject("KeNHA_Gantry").transform;
            g.SetParent(parent, false);
            g.localPosition = localPos;
            g.localRotation = Quaternion.Euler(0f, yaw, 0f);

            Material steel = Assets != null && Assets.matSteel != null ? Assets.matSteel : GetFallbackLitMat();
            Material green = Assets != null && Assets.matSignGreen != null ? Assets.matSignGreen : GetFallbackLitMat();
            float span = Mathf.Max(8.5f, legHalfSpan);

            CreatePrimitiveBox(g, "LegL", new Vector3(-span, 3.8f, 0f), new Vector3(0.45f, 7.6f, 0.45f), steel);
            CreatePrimitiveBox(g, "LegR", new Vector3( span, 3.8f, 0f), new Vector3(0.45f, 7.6f, 0.45f), steel);
            CreatePrimitiveBox(g, "CrossBeam", new Vector3(0f, 7.3f, 0f), new Vector3(span * 2f + 0.6f, 0.42f, 0.42f), steel);
            BuildOverheadSignBoard(g, new Vector3(0f, 7.1f, 0f), 0f, boardText, new Vector2(Mathf.Min(15f, span * 1.45f), 2.5f), green);
        }

        private void BuildOverheadSignBoard(Transform parent, Vector3 localPos, float yaw, string text, Vector2 size, Material bgMat)
        {
            var holder = new GameObject("SignBoard").transform;
            holder.SetParent(parent, false);
            holder.localPosition = localPos;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);

            CreatePrimitiveBox(holder, "Board", Vector3.zero, new Vector3(size.x, size.y, 0.24f), bgMat ?? GetFallbackLitMat());

            for (int side = -1; side <= 1; side += 2)
            {
                var tgo = new GameObject(side < 0 ? "TextF" : "TextB", typeof(TextMeshPro));
                tgo.transform.SetParent(holder, false);
                tgo.transform.localPosition = new Vector3(0f, 0f, side * 0.14f);
                tgo.transform.localRotation = side < 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
                var tmp = tgo.GetComponent<TextMeshPro>();
                tmp.text = text;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 1.8f;
                tmp.fontSizeMax = 4.2f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = Color.white;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.rectTransform.sizeDelta = new Vector2(size.x - 1.0f, size.y - 0.35f);
            }
        }

        // =====================================================================
        // GEOMETRY & CLEARANCE HELPERS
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

        private static GameObject CreatePrimitiveBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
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

        private static float MinDistToEdges(Vector2 p, List<RoadEdge> edges, out float nearestHalfW)
        {
            float best = float.MaxValue;
            nearestHalfW = 7f;
            for (int i = 0; i < edges.Count; i++)
            {
                var e = edges[i];
                if (p.x < e.boundsMin.x - 24f || p.x > e.boundsMax.x + 24f ||
                    p.y < e.boundsMin.y - 24f || p.y > e.boundsMax.y + 24f) continue;
                var pts = e.points;
                for (int k = 0; k < pts.Length - 1; k++)
                {
                    float d = DistPointSegment(p, pts[k], pts[k + 1], out _);
                    if (d < best) { best = d; nearestHalfW = e.HalfWidthMeters(); }
                }
            }
            return best;
        }

        private static void FindNearestEdgeDirection(Vector2 p, List<RoadEdge> edges, out Vector2 nearestPt, out Vector2 fwd, out float halfW)
        {
            nearestPt = p;
            fwd = Vector2.up;
            halfW = 8f;
            float best = float.MaxValue;
            for (int i = 0; i < edges.Count; i++)
            {
                var pts = edges[i].points;
                for (int k = 0; k < pts.Length - 1; k++)
                {
                    float d = DistPointSegment(p, pts[k], pts[k + 1], out Vector2 proj);
                    if (d < best)
                    {
                        best = d;
                        nearestPt = proj;
                        Vector2 seg = pts[k + 1] - pts[k];
                        if (seg.sqrMagnitude > 0.01f) fwd = seg.normalized;
                        halfW = edges[i].HalfWidthMeters();
                    }
                }
            }
        }

        private static Vector2 PushClearOfRoad(Vector2 desired, Vector2 nearestOnRoad, Vector2 roadRight, float minOffset)
        {
            Vector2 delta = desired - nearestOnRoad;
            if (delta.magnitude >= minOffset) return desired;
            float side = Vector2.Dot(delta, roadRight) >= 0f ? 1f : -1f;
            return nearestOnRoad + roadRight * (side * minOffset);
        }

        private static bool IsClearOfRoadsAndOccupied(Vector2 p, float extraRadius, List<RoadEdge> edges, List<(Vector2 pos, float radius)> occupied)
        {
            for (int i = 0; i < occupied.Count; i++)
            {
                float minD = occupied[i].radius + extraRadius;
                if ((p - occupied[i].pos).sqrMagnitude < minD * minD) return false;
            }
            float roadD = MinDistToEdges(p, edges, out float hw);
            return roadD >= hw + extraRadius;
        }

        private static float DistPointSegment(Vector2 p, Vector2 a, Vector2 b, out Vector2 proj)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 1e-4f) { proj = a; return Vector2.Distance(p, a); }
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            proj = a + ab * t;
            return Vector2.Distance(p, proj);
        }

        private static Material fallbackMat;
        private static Material GetFallbackLitMat()
        {
            if (fallbackMat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                fallbackMat = new Material(sh) { color = new Color(0.55f, 0.55f, 0.55f, 1f) };
            }
            return fallbackMat;
        }
    }
}

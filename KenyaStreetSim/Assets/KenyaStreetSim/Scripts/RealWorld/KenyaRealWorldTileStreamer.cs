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
            public List<Mesh> ownedMeshes = new List<Mesh>(28);
            public List<Texture2D> ownedTextures = new List<Texture2D>(2);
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

        private static readonly string[] KenyanBillboards =
        {
            "MAGICAL KENYA\nDISCOVER NAIROBI • MOMBASA • MAASAI MARA",
            "SAFARICOM 5G\nSUPERFAST FIBRE ACROSS KENYA",
            "KENYA AIRWAYS\nTHE PRIDE OF AFRICA • JKIA HUB",
            "ENA COACH & DREAMLINE\nDAILY LUXURY EXPRESS COACHES",
            "NAIROBI CITY COUNTY\nGREEN CITY IN THE SUN — DRIVE SAFELY",
            "EQUITY BANK KENYA\nBANKING ACROSS EAST AFRICA",
            "KENYA HIGHWAYS (KeNHA)\nOBSERVE LANE DISCIPLINE • 80 KPH MAX"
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
                if (ed.IsMeshSuppressed) continue; // Unified into its FL_DIVIDED centerline twin (kept in World.Edges for A* & traffic!)
                tileEdges.Add(ed);
                if (IsElevatedEdge(ed) || (ed.roadClass == RealRoadClass.Motorway && (GetNodeLift(ed.startNode) > 1.2f || GetNodeLift(ed.endNode) > 1.2f)))
                    elevatedEdges.Add(ed);
                else
                    groundEdges.Add(ed);
            }

            var rbtIndices = World.GetRoundaboutsInCell(cx, cz);
            var tileRoundabouts = new List<KenyaRoundabout>(rbtIndices.Count);
            for (int i = 0; i < rbtIndices.Count; i++)
                tileRoundabouts.Add(World.Roundabouts[rbtIndices[i]]);

            World.Projection.WorldToLatLon(tileCenterW, out double cLat, out double cLon);
            RealKenyaBiome biome = KenyaRealWorldElevation.ClassifyBiome((float)cLat, (float)cLon);

            var arch = new KenyaArchitectureMeshBuilder();
            var occupiedZones = new List<(Vector2 pos, float radius)>(32);

            // Reserve space around every roundabout so buildings NEVER encroach on roundabout rings!
            for (int i = 0; i < tileRoundabouts.Count; i++)
                occupiedZones.Add((tileRoundabouts[i].centerXZ, tileRoundabouts[i].OuterRadius + 6.0f));

            // 1. 3D Kenyan Terrain Patch (urban concrete-earth shading in dense city blocks, lush green in parks!)
            BuildTileTerrain(tile, tileMinW, groundEdges, tileRoundabouts);

            // 2. Clean Continuous Mitered ETS2 Roads, Unified Divided Boulevards, Crosswalks, Expressway + Real 3D Roundabouts!
            if (tileEdges.Count > 0 || tileRoundabouts.Count > 0)
            {
                BuildTileRoadsAndRoundabouts(tile, tileMinW, tileMaxW, tileEdges, groundEdges, elevatedEdges, tileRoundabouts, biome, arch);
            }

            // 3. Water plane near Indian Ocean or major lakes
            if (ShouldPlaceWaterPlane((float)cLat, (float)cLon, tileMinW, tileMaxW))
            {
                BuildWaterPlane(tile, tileMinW, cell, (float)cLat, (float)cLon);
            }

            // 4. Town Identity Welcome Signs for every Kenyan settlement in this tile (never piercing elevated Expressway!)
            var setIndices = World.GetSettlementsInCell(cx, cz);
            for (int i = 0; i < setIndices.Count; i++)
            {
                BuildSettlementIdentitySign(tile, tileMinW, World.Settlements[setIndices[i]], groundEdges, elevatedEdges, tileRoundabouts);
            }

            // 5. Realistic POIs & Sculpted Kenyan Landmarks (KICC, Times Tower, Britam, GTC, Parliament, Jamia, Nyayo, Tusks, Fort Jesus...)
            var poiIndices = World.GetPoisInCell(cx, cz);
            for (int i = 0; i < poiIndices.Count; i++)
            {
                var poi = World.Pois[poiIndices[i]];
                float occR = poi.kind == KenyaPoiKind.BusTerminal ? 48f
                           : (poi.name.Contains("Park") ? 85f : 34f);
                occupiedZones.Add((poi.xz, occR));
                BuildPoiStructure(tile, tileMinW, poi, tileEdges, groundEdges, arch);
            }

            // 6. Real OSM Cantilever Traffic Signals in this tile (strictly off road tarmac & clear of Expressway!)
            BuildTileTrafficSignals(tileMinW, groundEdges, elevatedEdges, tileRoundabouts, cx, cz, arch);

            // 7. Authentic District-Driven Kenyan Buildings, Dwellings, Street Decorations, Planters, Guardrails, Shelters & Wildlife
            BuildContextPropsAndFlora(tile, tileMinW, tileMaxW, tileEdges, groundEdges, elevatedEdges, tileRoundabouts, biome, occupiedZones, cx, cz, arch);

            // 8. Emit all batched architectural & street-furniture meshes for this 512 m tile (~15 draw calls total!)
            arch.EmitAllMeshes(tile.root.transform, $"{cx}_{cz}", Assets, tile.ownedMeshes, GetFallbackLitMat());

            return tile;
        }

        private bool IsElevatedEdge(RoadEdge edge)
        {
            if (edge.startNode < 0 || edge.endNode < 0 || edge.startNode >= World.Nodes.Length || edge.endNode >= World.Nodes.Length)
                return false;
            return World.Nodes[edge.startNode].Layer > 0 && World.Nodes[edge.endNode].Layer > 0;
        }

        private float GetNodeLift(int nodeId)
        {
            if (nodeId < 0 || nodeId >= World.Nodes.Length) return 0.08f;
            return World.Nodes[nodeId].DeckLiftMeters();
        }

        // =====================================================================
        // 1. TERRAIN MESH (WITH URBAN PAVING SHADING & PARK PROTECTION!)
        // =====================================================================
        private void BuildTileTerrain(StreamedTile tile, Vector2 tileMinW, List<RoadEdge> groundEdges, List<KenyaRoundabout> rbts)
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

            Color urbanPave = new Color(0.36f, 0.36f, 0.35f, 1f);
            Color residentialEarth = new Color(0.32f, 0.39f, 0.25f, 1f);
            Color industrialPave = new Color(0.42f, 0.40f, 0.37f, 1f);

            for (int iz = 0; iz <= N; iz++)
            {
                for (int ix = 0; ix <= N; ix++)
                {
                    float lx = ix * step;
                    float lz = iz * step;
                    Vector2 w = tileMinW + new Vector2(lx, lz);
                    World.Projection.WorldToLatLon(w, out double lat, out double lon);
                    float y = KenyaRealWorldElevation.SampleElevationAtLatLon((float)lat, (float)lon);

                    float roadDist = MinDistToEdges(w, groundEdges, out float nearHalfW);
                    float depress = 0f;
                    if (roadDist < nearHalfW + 7f)
                        depress = Mathf.Max(depress, Mathf.Clamp01(1f - Mathf.Max(0f, roadDist - nearHalfW) / 7f));
                    for (int r = 0; r < rbts.Count; r++)
                    {
                        float dr = Vector2.Distance(w, rbts[r].centerXZ);
                        if (dr < rbts[r].OuterRadius + 6f)
                            depress = Mathf.Max(depress, Mathf.Clamp01(1f - Mathf.Max(0f, dr - rbts[r].OuterRadius) / 6f));
                    }
                    y -= 0.25f * depress;

                    int idx = iz * (N + 1) + ix;
                    verts[idx] = new Vector3(lx, y, lz);
                    uvs[idx] = new Vector2((float)ix / N, (float)iz / N);

                    Color col = KenyaRealWorldElevation.GetBiomeGroundColor((float)lat, (float)lon, w);
                    if (!World.IsInsideAnyPark(w))
                    {
                        var dz = World.FindDistrictAt(w);
                        if (dz != null)
                        {
                            float dRatio = Mathf.Clamp01(1f - Vector2.Distance(w, dz.xz) / Mathf.Max(1f, dz.radiusM));
                            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(dRatio * 1.45f));
                            if (dz.kind == KenyaDistrictKind.CBDCore || dz.kind == KenyaDistrictKind.FinancialHighrise || dz.kind == KenyaDistrictKind.CommercialDense)
                                col = Color.Lerp(col, urbanPave, blend * 0.85f);
                            else if (dz.kind == KenyaDistrictKind.IndustrialWarehouse)
                                col = Color.Lerp(col, industrialPave, blend * 0.82f);
                            else if (dz.kind == KenyaDistrictKind.ResidentialApartments)
                                col = Color.Lerp(col, residentialEarth, blend * 0.55f);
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
            // 1) Gentle Chaikin corner smoothing on interior vertices (locks exact start & end junction nodes!)
            var raw = edge.points;
            var smooth = new List<Vector2>(raw.Length * 2);
            smooth.Add(raw[0]);
            if (raw.Length >= 3)
            {
                for (int k = 0; k < raw.Length - 1; k++)
                {
                    Vector2 p0 = raw[k];
                    Vector2 p1 = raw[k + 1];
                    float d = Vector2.Distance(p0, p1);
                    if (k > 0 && d > 3.0f) smooth.Add(Vector2.Lerp(p0, p1, 0.22f));
                    if (k < raw.Length - 2 && d > 3.0f) smooth.Add(Vector2.Lerp(p0, p1, 0.78f));
                }
            }
            smooth.Add(raw[raw.Length - 1]);

            // 2) Uniformly subdivide into crisp ~6.5 m continuous spine samples
            var pts = new List<Vector2>(smooth.Count * 2);
            pts.Add(smooth[0]);
            for (int k = 0; k < smooth.Count - 1; k++)
            {
                Vector2 a = smooth[k];
                Vector2 b = smooth[k + 1];
                float len = Vector2.Distance(a, b);
                if (len < 0.25f) continue;
                int sub = Mathf.Max(1, Mathf.CeilToInt(len / 6.5f));
                for (int s = 1; s <= sub; s++)
                    pts.Add(Vector2.Lerp(a, b, (float)s / sub));
            }
            if (pts.Count < 2) pts.Add(raw[raw.Length - 1]);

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

                // Exact clamped miter vector so continuous road quads meet with ZERO V-gaps and ZERO inner-corner spikes!
                Vector2 mSum = rPrev + rNext;
                Vector2 miterDir = mSum.sqrMagnitude > 1e-5f ? mSum.normalized : right;
                float miterDot = Mathf.Clamp(Vector2.Dot(miterDir, rNext), 0.72f, 1.0f);
                Vector2 miterR = miterDir / miterDot;

                float f = Mathf.Clamp01(arcs[i] / totalLen);
                float lift = ComputeSmoothDeckLift(startLift, endLift, f, humpBridge);
                float gY = KenyaRealWorldElevation.SampleElevationAtWorld(World, p);
                bool elev = lift > 1.2f;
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
            List<RoadEdge> tileEdges, List<RoadEdge> groundEdges, List<RoadEdge> elevatedEdges,
            List<KenyaRoundabout> tileRoundabouts, RealKenyaBiome biome,
            KenyaArchitectureMeshBuilder arch)
        {
            var tarmacMb        = new MeshBuilder();
            var murramMb        = new MeshBuilder();
            var cabroMb         = new MeshBuilder();
            var viaductMb       = new MeshBuilder();
            var whiteMb         = new MeshBuilder();
            var yellowMb        = new MeshBuilder();
            var rbtGrassMb      = new MeshBuilder();
            var rbtBlackKerbMb  = new MeshBuilder();
            var rbtFlowerMagMb  = new MeshBuilder();
            var rbtFlowerGoldMb = new MeshBuilder();

            var junctionNodes = new Dictionary<int, (float halfW, float lift, float prioY, int degree, bool hasRamp)>();

            // Precompute all ground & elevated junction nodes across visible roads in this tile
            for (int ei = 0; ei < tileEdges.Count; ei++)
            {
                var ed = tileEdges[ei];
                float hw = ed.HalfWidthMeters();
                float py = ed.PriorityLayerOffset();
                AccumNodeInfo(ed.startNode, hw, GetNodeLift(ed.startNode), py, ed.IsLinkRamp, junctionNodes);
                AccumNodeInfo(ed.endNode,   hw, GetNodeLift(ed.endNode),   py, ed.IsLinkRamp, junctionNodes);
            }

            var groundJunctionCenters = new List<(Vector2 pos, float clearR)>(48);
            var elevatedMergeNodes = new List<Vector2>(16);

            // Include degree>=3 junction nodes from ALL edges in this cell (including suppressed dual-cw twins!)
            // so cross-streets entering the far side of a unified FL_DIVIDED boulevard ALWAYS cleanly open the
            // green central median & lane lines across the entire intersection box!
            var allCellEdgeIds = World.GetEdgesInCell(tile.cx, tile.cz);
            var fullNodeDeg = new Dictionary<int, (int deg, float maxHw, float lift)>(64);
            for (int i = 0; i < allCellEdgeIds.Count; i++)
            {
                var ed = World.Edges[allCellEdgeIds[i]];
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
                    groundJunctionCenters.Add((nw, Mathf.Clamp(kv.Value.maxHw + 3.0f, 7.5f, 12.5f)));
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

            int pierBudget = 36;
            int lampBudget = 200;
            int guardrailBudget = 80;
            var placedLampPoints = new List<Vector2>(96);
            var paintedCrosswalks = new List<Vector2>(48);

            for (int ei = 0; ei < tileEdges.Count; ei++)
            {
                var edge = tileEdges[ei];
                if (edge.points == null || edge.points.Length < 2) continue;

                // Skip fragmented raw OSM roundabout ways covered by our clean first-class 3D Roundabouts!
                if (edge.IsRoundabout)
                {
                    Vector2 rMid = edge.points[edge.points.Length / 2];
                    if (FindNearestRoundabout(rMid, tileRoundabouts, 16f) != null) continue;
                }

                float halfW = edge.HalfWidthMeters();
                float medHalfW = edge.MedianHalfWidthMeters();
                bool isDivided = edge.IsDivided && medHalfW > 0.1f;
                int effLanes = edge.EffectiveLaneCount();
                bool isMotorway = edge.roadClass == RealRoadClass.Motorway;
                bool isTrunkOrPrimary = edge.roadClass <= RealRoadClass.Primary;
                bool inCity = edge.context <= RoadContext.Urban;

                float startLift = GetNodeLift(edge.startNode);
                float endLift   = GetNodeLift(edge.endNode);
                bool humpBridge = isMotorway && edge.IsBridge && startLift < 1f && endLift < 1f;

                var spine = BuildSmoothedRoadSpine(edge, startLift, endLift, humpBridge);
                if (spine.Count < 2) continue;
                float totalEdgeLen = spine[spine.Count - 1].arc;

                bool startIsJunc = junctionNodes.TryGetValue(edge.startNode, out var sInfo) && sInfo.degree >= 3 && sInfo.lift < 1.2f;
                bool endIsJunc   = junctionNodes.TryGetValue(edge.endNode,   out var eInfo) && eInfo.degree >= 3 && eInfo.lift < 1.2f;
                float startCutR  = startIsJunc ? sInfo.halfW + 3.4f : 0f;
                float endCutR    = endIsJunc   ? eInfo.halfW + 3.4f : 0f;
                bool startCrosswalkDone = false;
                bool endCrosswalkDone = false;

                float pierArcAccum = 14f;
                float lampArcAccum = 14f;
                float railArcAccum = 10f;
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

                    // Skip ground segments inside a baked roundabout's interior so approaches merge seamlessly at its rim!
                    KenyaRoundabout nearRbt = !segElevated ? FindNearestRoundabout(wMid, tileRoundabouts, 7.0f) : null;
                    if (nearRbt != null && Vector2.Distance(wMid, nearRbt.centerXZ) < nearRbt.OuterRadius - 1.4f)
                    {
                        prevHadMedian = false;
                        continue;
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

                    bool inJunctionClear = !segElevated && IsNearAnyJunction(wMid, groundJunctionCenters, 0.25f);
                    bool inRbtApron = nearRbt != null && Vector2.Distance(wMid, nearRbt.centerXZ) < nearRbt.OuterRadius + 5.2f;
                    bool underExpressway = !segElevated && IsUnderElevatedExpressway(wMid, elevatedEdges, 17.5f);
                    float segYawRad = Mathf.Atan2(sa.fwd.x, sa.fwd.y);
                    float segYawDeg = segYawRad * Mathf.Rad2Deg;

                    if (segElevated)
                    {
                        // UNIFIED CONTINUOUS MITERED ELEVATED NAIROBI EXPRESSWAY BOX-GIRDER DECK!
                        float soffitDepth = 1.05f;
                        float soffitHalfW = Mathf.Max(2.6f, halfW - 0.70f);
                        Vector3 uAL = new Vector3(sa.pos.x - sa.miterR.x * soffitHalfW - tileMinW.x, sa.y - soffitDepth, sa.pos.y - sa.miterR.y * soffitHalfW - tileMinW.y);
                        Vector3 uAR = new Vector3(sa.pos.x + sa.miterR.x * soffitHalfW - tileMinW.x, sa.y - soffitDepth, sa.pos.y + sa.miterR.y * soffitHalfW - tileMinW.y);
                        Vector3 uBL = new Vector3(sb.pos.x - sb.miterR.x * soffitHalfW - tileMinW.x, sb.y - soffitDepth, sb.pos.y - sb.miterR.y * soffitHalfW - tileMinW.y);
                        Vector3 uBR = new Vector3(sb.pos.x + sb.miterR.x * soffitHalfW - tileMinW.x, sb.y - soffitDepth, sb.pos.y + sb.miterR.y * soffitHalfW - tileMinW.y);

                        viaductMb.AddQuad(uAR, uAL, uBR, uBL, new Vector2(0f, v0), new Vector2(2f, v0), new Vector2(0f, v1), new Vector2(2f, v1));
                        viaductMb.AddQuad(aL, uAL, bL, uBL, new Vector2(0f, v0), new Vector2(1f, v0), new Vector2(0f, v1), new Vector2(1f, v1));
                        viaductMb.AddQuad(uAR, aR, uBR, bR, new Vector2(0f, v0), new Vector2(1f, v0), new Vector2(0f, v1), new Vector2(1f, v1));

                        bool nearElevMerge = IsNearAnyPoint(wMid, elevatedMergeNodes, 34f);
                        if (!nearElevMerge && !edge.IsLinkRamp)
                        {
                            AddMiteredJerseyWall(viaductMb, sa, sb, tileMinW, -(halfW + 0.22f), 0.24f, 1.12f, v0, v1);
                            AddMiteredJerseyWall(viaductMb, sa, sb, tileMinW, +(halfW + 0.22f), 0.24f, 1.12f, v0, v1);
                        }
                        else if (edge.IsLinkRamp && !IsNearAnyPoint(wMid, elevatedMergeNodes, 24f))
                        {
                            AddMiteredJerseyWall(viaductMb, sa, sb, tileMinW, -(halfW + 0.20f), 0.20f, 1.00f, v0, v1);
                            AddMiteredJerseyWall(viaductMb, sa, sb, tileMinW, +(halfW + 0.20f), 0.20f, 1.00f, v0, v1);
                        }

                        // Central concrete Jersey median separating opposing 3-lane Expressway decks!
                        if (isDivided && !nearElevMerge)
                        {
                            AddMiteredJerseyWall(viaductMb, sa, sb, tileMinW, 0f, medHalfW * 0.48f, 1.10f, v0, v1);
                        }

                        pierArcAccum += slen;
                        if (pierArcAccum >= 30f && pierBudget > 0 && sa.lift >= 4.2f)
                        {
                            pierArcAccum = 0f;
                            pierBudget--;
                            BuildClearanceSafeViaductPier(tile.root.transform, sa.pos, sa.right, segYawDeg, halfW, sa.groundY, sa.lift - soffitDepth, tileMinW, groundEdges);
                        }
                    }
                    else
                    {
                        // GROUND ROAD: Built-In Unified Central Median (for FL_DIVIDED) + Clearance-Verified Outer Sidewalks / Murram!
                        bool buildMedianHere = isDivided && !inJunctionClear && !inRbtApron &&
                                               (!startIsJunc || sa.arc > startCutR + 5.0f) &&
                                               (!endIsJunc   || (totalEdgeLen - sb.arc) > endCutR + 5.0f);
                        if (buildMedianHere)
                        {
                            AddMiteredCentralMedian(viaductMb, rbtGrassMb, sa, sb, tileMinW, medHalfW, 0.24f, v0, v1);
                            // Clean rounded concrete bullnose start cap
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
                                float swW = edge.roadClass <= RealRoadClass.Primary ? 3.2f : 2.4f;
                                float kerbH = 0.22f;
                                // STRICT PER-SIDE CLEARANCE CHECK: NEVER emit a sidewalk slab that overlaps another road's tarmac!
                                if (IsSidewalkClearOfOtherRoads(wMid, -sa.right, halfW, swW, edge, groundEdges, tileRoundabouts))
                                    AddMiteredCitySidewalk(cabroMb, viaductMb, sa, sb, tileMinW, -1f, halfW, swW, kerbH, v0, v1);
                                if (IsSidewalkClearOfOtherRoads(wMid, sa.right, halfW, swW, edge, groundEdges, tileRoundabouts))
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
                        }
                    }

                    // CRISP MITERED ETS2 ROAD MARKINGS (ZERO crisscrossing inside junctions/roundabouts, ZERO double white edges!)
                    if (!edge.IsUnpaved && !inJunctionClear && !inRbtApron)
                    {
                        float lineY = 0.032f;
                        float edgeOff = Mathf.Max(1.6f, halfW - 0.38f);
                        AddMiteredRibbonStrip(whiteMb, sa, sb, tileMinW, -edgeOff, 0.11f, lineY);
                        AddMiteredRibbonStrip(whiteMb, sa, sb, tileMinW, +edgeOff, 0.11f, lineY);

                        bool dashOn = ((int)(sa.arc / 5.5f) % 2 == 0);
                        if (isDivided)
                        {
                            // Yellow inner edge stripes hugging BOTH sides of the central median + crisp dashed white lane lines!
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
                                // Crisp dashed yellow center line on secondary & residential Kenyan streets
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

                        // SINGLE DEDUPLICATED ZEBRA CROSSWALK, KEEP-LEFT STOP BAR & LANE ARROW!
                        if (inCity && !segElevated && totalEdgeLen >= 26f && (nearRbt == null || Vector2.Distance(wMid, nearRbt.centerXZ) > nearRbt.OuterRadius + 9f))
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

                    // ENGINEERED EMISSIVE KENYAN STREETLIGHTS (NEVER piercing the Elevated Nairobi Expressway & NEVER inside tarmac!)
                    lampArcAccum += slen;
                    float lampSpacing = segElevated ? 36f : (edge.context == RoadContext.CBD ? 28f : 34f);
                    if (lampArcAccum >= lampSpacing && lampBudget > 0 && !inJunctionClear && !inRbtApron &&
                        (segElevated || (inCity && edge.roadClass <= RealRoadClass.UrbanArterial)))
                    {
                        lampArcAccum = 0f;
                        if (segElevated)
                        {
                            if (!IsNearAnyPoint(wMid, elevatedMergeNodes, 34f) && !IsNearAnyPoint(wMid, placedLampPoints, 20f))
                            {
                                placedLampPoints.Add(wMid);
                                if (isDivided)
                                {
                                    // Sleek double-arm LED streetlight mounted squarely on the Nairobi Expressway central Jersey barrier!
                                    arch.AddBoulevardStreetLight(new Vector3(wMid.x - tileMinW.x, (sa.y + sb.y) * 0.5f + 1.05f, wMid.y - tileMinW.y), segYawRad, doubleArm: true, elevated: true);
                                }
                                else
                                {
                                    Vector2 lposW = sa.pos + sa.right * (halfW + 0.24f);
                                    arch.AddBoulevardStreetLight(new Vector3(lposW.x - tileMinW.x, sa.y + 1.0f, lposW.y - tileMinW.y), segYawRad, doubleArm: false, elevated: true);
                                }
                                lampBudget--;
                            }
                        }
                        else if (isDivided && !underExpressway)
                        {
                            // Iconic Nairobi double-arm cobra-head LED streetlight standing squarely in the center green median!
                            if (prevHadMedian && !IsNearAnyPoint(wMid, placedLampPoints, 20f))
                            {
                                placedLampPoints.Add(wMid);
                                arch.AddBoulevardStreetLight(new Vector3(wMid.x - tileMinW.x, (sa.y + sb.y) * 0.5f + 0.24f, wMid.y - tileMinW.y), segYawRad, doubleArm: true, elevated: false);
                                lampBudget--;
                            }
                        }
                        else
                        {
                            // Outer sidewalk lamp: low-clearance 4.5 m lamp when under Expressway, full 9.4 m cobra-head lamp elsewhere!
                            Vector2 lposW = sa.pos + sa.right * (halfW + 1.15f);
                            if (IsStrictlyOffTarmac(lposW, groundEdges, tileRoundabouts, 0.55f) && !IsNearAnyPoint(lposW, placedLampPoints, 18f))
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

                    // ICONIC NAIROBI BLACK-AND-YELLOW PEDESTRIAN GUARDRAILS along divided central medians & CBD sidewalks!
                    railArcAccum += slen;
                    if (!segElevated && inCity && !inJunctionClear && !inRbtApron &&
                        railArcAccum >= 14f && guardrailBudget > 0 &&
                        (isDivided || edge.context == RoadContext.CBD))
                    {
                        railArcAccum = 0f;
                        if (isDivided && prevHadMedian)
                        {
                            arch.AddKenyanPedestrianGuardrail(new Vector3(wMid.x - tileMinW.x, (sa.y + sb.y) * 0.5f + 0.24f, wMid.y - tileMinW.y), segYawRad, Mathf.Min(7.5f, slen));
                            guardrailBudget--;
                        }
                        else if (!isDivided && edge.context == RoadContext.CBD)
                        {
                            Vector2 gW = wMid + sa.right * (halfW + 0.35f);
                            if (IsStrictlyOffTarmac(gW, groundEdges, tileRoundabouts, 0.20f))
                            {
                                arch.AddKenyanPedestrianGuardrail(new Vector3(gW.x - tileMinW.x, (sa.y + sb.y) * 0.5f + 0.22f, gW.y - tileMinW.y), segYawRad, Mathf.Min(7.0f, slen));
                                guardrailBudget--;
                            }
                        }
                    }
                }
            }

            // Seal non-roundabout intersections cleanly at the exact highest-priority meeting road Y (ZERO Z-fighting!)
            foreach (var kv in junctionNodes)
            {
                Vector2 nw = World.Nodes[kv.Key].xz;
                if (nw.x < tileMinW.x || nw.x >= tileMaxW.x || nw.y < tileMinW.y || nw.y >= tileMaxW.y) continue;
                if (kv.Value.lift < 1.2f && FindNearestRoundabout(nw, tileRoundabouts, 4.5f) != null) continue;

                float r = kv.Value.halfW + 0.65f;
                float lift = kv.Value.lift;
                float y = KenyaRealWorldElevation.SampleElevationAtWorld(World, nw) + lift + (lift > 1.2f ? -0.005f : (kv.Value.prioY - 0.004f));
                Vector3 c = new Vector3(nw.x - tileMinW.x, y, nw.y - tileMinW.y);
                const int segs = 18;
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

            // FIRST-CLASS REAL 3D KENYAN ROUNDABOUTS (Circular Tarmac Ring, Dashed Lane Lines,
            // Alternating Black/White Kerb, Domed Lush Green Island, Bougainvillea/Marigold Flowers, Monument & Trees!)
            for (int ri = 0; ri < tileRoundabouts.Count; ri++)
            {
                var rbt = tileRoundabouts[ri];
                if (rbt.centerXZ.x < tileMinW.x || rbt.centerXZ.x >= tileMaxW.x ||
                    rbt.centerXZ.y < tileMinW.y || rbt.centerXZ.y >= tileMaxW.y) continue;
                BuildReal3DKenyanRoundabout(
                    tile, tileMinW, rbt, biome,
                    tarmacMb, whiteMb, viaductMb, rbtBlackKerbMb, rbtGrassMb, rbtFlowerMagMb, rbtFlowerGoldMb, arch);
            }

            EmitTileMesh(tile, "Roads_Tarmac", tarmacMb, Assets != null ? Assets.matTarmac : null, withCollider: true);
            EmitTileMesh(tile, "Roads_Murram", murramMb, Assets != null ? Assets.matMurram : null, withCollider: true);
            EmitTileMesh(tile, "Roads_CabroSidewalk", cabroMb, Assets != null ? (Assets.matCabroSidewalk ?? Assets.matCurb) : null, withCollider: true);
            EmitTileMesh(tile, "Roads_ViaductConcrete", viaductMb, Assets != null ? (Assets.matViaductConcrete ?? Assets.matCurb) : null, withCollider: true);
            EmitTileMesh(tile, "Roads_WhiteLines", whiteMb, Assets != null ? Assets.matWhiteLine : null, withCollider: false);
            EmitTileMesh(tile, "Roads_YellowLines", yellowMb, Assets != null ? Assets.matYellowLine : null, withCollider: false);
            EmitTileMesh(tile, "Roundabouts_Grass", rbtGrassMb, Assets != null ? (Assets.matRoundaboutGrass ?? Assets.matSignGreen) : null, withCollider: true);
            EmitTileMesh(tile, "Roundabouts_BlackKerb", rbtBlackKerbMb, Assets != null ? (Assets.matBlackKerb ?? Assets.matDarkMetalTrim) : null, withCollider: false);
            EmitTileMesh(tile, "Roundabouts_FlowersMagenta", rbtFlowerMagMb, Assets != null ? (Assets.matFlowerMagenta ?? Assets.matCraneRed) : null, withCollider: false);
            EmitTileMesh(tile, "Roundabouts_FlowersGold", rbtFlowerGoldMb, Assets != null ? (Assets.matFlowerGold ?? Assets.matYellowLine) : null, withCollider: false);
        }

        private void BuildReal3DKenyanRoundabout(
            StreamedTile tile, Vector2 tileMinW, KenyaRoundabout rbt, RealKenyaBiome biome,
            MeshBuilder tarmacMb, MeshBuilder whiteMb, MeshBuilder whiteKerbMb, MeshBuilder blackKerbMb,
            MeshBuilder grassMb, MeshBuilder flowerMagMb, MeshBuilder flowerGoldMb,
            KenyaArchitectureMeshBuilder arch)
        {
            const int segs = 36;
            float baseY = KenyaRealWorldElevation.SampleElevationAtWorld(World, rbt.centerXZ) + 0.112f;
            Vector3 c = new Vector3(rbt.centerXZ.x - tileMinW.x, baseY, rbt.centerXZ.y - tileMinW.y);

            float inR = rbt.InnerRadius;
            float outR = rbt.OuterRadius;
            float midR = (inR + outR) * 0.5f;
            float kerbInner = Mathf.Max(2.2f, inR - 0.85f);
            float kerbH = 0.28f;

            // 1. Seamless 36-segment circular tarmac annulus + dashed circular lane lines + outer give-way ring
            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
                float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

                Vector3 i0 = new Vector3(c.x + c0 * inR, baseY, c.z + s0 * inR);
                Vector3 i1 = new Vector3(c.x + c1 * inR, baseY, c.z + s1 * inR);
                Vector3 o0 = new Vector3(c.x + c0 * outR, baseY, c.z + s0 * outR);
                Vector3 o1 = new Vector3(c.x + c1 * outR, baseY, c.z + s1 * outR);
                tarmacMb.AddQuad(o0, i0, o1, i1, new Vector2(0f, i * 0.35f), new Vector2(2f, i * 0.35f), new Vector2(0f, (i + 1) * 0.35f), new Vector2(2f, (i + 1) * 0.35f));

                // Inner crisp white edge ring + dashed circular lane divider + dashed outer yield ring
                float ly = baseY + 0.042f;
                AddCircularStripe(whiteMb, c, ly, a0, a1, inR + 0.36f, 0.12f);
                if (i % 2 == 0)
                {
                    AddCircularStripe(whiteMb, c, ly, a0, a1, midR, 0.11f);
                    AddCircularStripe(whiteMb, c, ly, a0, a1, outR - 0.38f, 0.14f);
                }

                // 2. Iconic Kenyan Alternating BLACK-and-WHITE Raised Concrete Kerb Ring around center island!
                MeshBuilder kb = (i % 2 == 0) ? whiteKerbMb : blackKerbMb;
                Vector3 kOutB0 = new Vector3(c.x + c0 * inR, baseY - 0.02f, c.z + s0 * inR);
                Vector3 kOutB1 = new Vector3(c.x + c1 * inR, baseY - 0.02f, c.z + s1 * inR);
                Vector3 kOutT0 = new Vector3(c.x + c0 * inR, baseY + kerbH, c.z + s0 * inR);
                Vector3 kOutT1 = new Vector3(c.x + c1 * inR, baseY + kerbH, c.z + s1 * inR);
                Vector3 kInT0  = new Vector3(c.x + c0 * kerbInner, baseY + kerbH, c.z + s0 * kerbInner);
                Vector3 kInT1  = new Vector3(c.x + c1 * kerbInner, baseY + kerbH, c.z + s1 * kerbInner);

                kb.AddQuad(kOutT0, kInT0, kOutT1, kInT1, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
                kb.AddQuad(kOutB0, kOutT0, kOutB1, kOutT1, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);

                // 3. Manicured Lush Green Domed Center Island Lawn
                float domeY = baseY + kerbH + Mathf.Clamp(kerbInner * 0.055f, 0.20f, 0.72f);
                Vector3 domeCenter = new Vector3(c.x, domeY, c.z);
                grassMb.AddTri(domeCenter, kInT1, kInT0, new Vector2(0.5f, 0.5f), new Vector2(1, 0), new Vector2(0, 0));

                // 4. Concentric Kenyan Bougainvillea (Magenta) & Marigold (Gold) Ornamental Flowerbeds!
                if (kerbInner >= 3.2f)
                {
                    float flR1 = kerbInner * 0.76f;
                    float flR2 = kerbInner * 0.62f;
                    float fy = Mathf.Lerp(baseY + kerbH, domeY, 0.35f) + 0.16f;
                    MeshBuilder fb = (i % 3 == 0) ? flowerGoldMb : flowerMagMb;
                    Vector3 fA0 = new Vector3(c.x + c0 * flR1, fy, c.z + s0 * flR1);
                    Vector3 fA1 = new Vector3(c.x + c1 * flR1, fy, c.z + s1 * flR1);
                    Vector3 fB0 = new Vector3(c.x + c0 * flR2, fy + 0.14f, c.z + s0 * flR2);
                    Vector3 fB1 = new Vector3(c.x + c1 * flR2, fy + 0.14f, c.z + s1 * flR2);
                    fb.AddQuad(fA0, fB0, fA1, fB1, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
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
                    // Sculpted multi-tier Nairobi Civic Stone Fountain & Clock Obelisk!
                    KenyaArchitectureMeshBuilder.AddCylinder(arch.concrete, centerOrigin, 0f, Vector3.zero, Mathf.Min(3.8f, inR * 0.34f), 0.85f, 12, true);
                    KenyaArchitectureMeshBuilder.AddCylinder(arch.glassBlue, centerOrigin, 0f, new Vector3(0f, 0.85f, 0f), Mathf.Min(3.2f, inR * 0.28f), 0.14f, 12, true);
                    KenyaArchitectureMeshBuilder.AddCylinder(arch.plasterCream, centerOrigin, 0f, new Vector3(0f, 0.85f, 0f), 1.15f, 4.6f, 10, true);
                    KenyaArchitectureMeshBuilder.AddBox(arch.canopyAccent, centerOrigin, 0f, new Vector3(0f, 5.7f, 0f), new Vector3(2.2f, 0.65f, 2.2f));
                    KenyaArchitectureMeshBuilder.AddBox(arch.lampGlow, centerOrigin, 0f, new Vector3(0f, 6.4f, 0f), new Vector3(1.1f, 0.85f, 1.1f));
                }

                // Kenyan National Flagpoles on major Nairobi/Mombasa landmark roundabouts!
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
                // Clean circular landscaped stone centerpiece planter
                KenyaArchitectureMeshBuilder.AddCylinder(arch.concrete, centerOrigin, 0f, Vector3.zero, Mathf.Min(2.4f, inR * 0.42f), 0.72f, 10, true);
                KenyaArchitectureMeshBuilder.AddBox(arch.lampGlow, centerOrigin, 0f, new Vector3(0f, 1.0f, 0f), new Vector3(0.55f, 0.55f, 0.55f));
            }

            // Blooming Jacarandas (Nairobi/Highlands) or Royal Palms (Mombasa/Coast) around the landscaped island!
            GameObject rbtTree = biome == RealKenyaBiome.Coast
                ? (Assets?.treePalm ?? Assets?.treeJacaranda)
                : (Assets?.treeJacaranda ?? Assets?.treePalm);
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

            // 4 Keep-Left Directional Chevron Posts + Iconic Roundabout Name Sign!
            for (int q = 0; q < 4; q++)
            {
                float qa = q * Mathf.PI * 0.5f;
                float qr = inR - 0.45f;
                Vector3 qp = new Vector3(c.x + Mathf.Cos(qa) * qr, baseY + kerbH, c.z + Mathf.Sin(qa) * qr);
                float qYaw = -qa * Mathf.Rad2Deg + 90f;
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, qp, qYaw * Mathf.Deg2Rad, Vector3.zero, 0.06f, 1.45f, 5, true);
                KenyaArchitectureMeshBuilder.AddBox(arch.accentYellow, qp, qYaw * Mathf.Deg2Rad, new Vector3(0f, 1.35f, 0f), new Vector3(1.15f, 0.42f, 0.10f));
            }

            if (!string.IsNullOrEmpty(rbt.name) && rbt.tier <= 1)
            {
                BuildOverheadSignBoard(tile.root.transform,
                    new Vector3(c.x, centerTopY + (rbt.tier == 0 ? 4.4f : 2.6f), c.z - Mathf.Min(inR * 0.45f, 5.5f)),
                    0f, rbt.name.ToUpperInvariant(), new Vector2(Mathf.Clamp(inR * 1.15f, 6.2f, 12.5f), 1.65f),
                    Assets != null ? Assets.matSignGreen : null);
            }
        }

        private static void AddCircularStripe(MeshBuilder mb, Vector3 c, float y, float a0, float a1, float r, float halfW)
        {
            float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
            float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);
            float rIn = r - halfW, rOut = r + halfW;
            mb.AddQuad(
                new Vector3(c.x + c0 * rOut, y, c.z + s0 * rOut),
                new Vector3(c.x + c0 * rIn,  y, c.z + s0 * rIn),
                new Vector3(c.x + c1 * rOut, y, c.z + s1 * rOut),
                new Vector3(c.x + c1 * rIn,  y, c.z + s1 * rIn),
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
            Vector2 roadMid, Vector2 sideDir, float selfHalfW, float swW,
            RoadEdge self, List<RoadEdge> groundEdges, List<KenyaRoundabout> rbts)
        {
            Vector2 swOuter = roadMid + sideDir * (selfHalfW + swW * 0.65f);
            for (int r = 0; r < rbts.Count; r++)
            {
                float lim = rbts[r].OuterRadius + 1.8f;
                if ((swOuter - rbts[r].centerXZ).sqrMagnitude < lim * lim) return false;
            }
            for (int i = 0; i < groundEdges.Count; i++)
            {
                var other = groundEdges[i];
                if (other.id == self.id || other.IsRoundabout) continue;
                float ohw = other.HalfWidthMeters();
                float pad = ohw + 1.8f;
                if (swOuter.x < other.boundsMin.x - pad || swOuter.x > other.boundsMax.x + pad ||
                    swOuter.y < other.boundsMin.y - pad || swOuter.y > other.boundsMax.y + pad) continue;
                var pts = other.points;
                for (int k = 0; k < pts.Length - 1; k++)
                {
                    if (DistPointSegment(swOuter, pts[k], pts[k + 1], out _) < ohw + 0.65f)
                        return false;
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
                    float lim = rbts[i].OuterRadius + extraMargin + 1.5f;
                    if ((worldXZ - rbts[i].centerXZ).sqrMagnitude < lim * lim) return false;
                }
            }
            float d = MinDistToEdges(worldXZ, groundEdges, out float hw);
            return d >= hw + extraMargin;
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

        private void BuildClearanceSafeViaductPier(
            Transform parent, Vector2 centerW, Vector2 right2, float yawDeg, float deckHalfW,
            float groundY, float clearHeight, Vector2 tileMinW, List<RoadEdge> groundEdges)
        {
            Material conc = Assets != null && Assets.matViaductConcrete != null ? Assets.matViaductConcrete : GetFallbackLitMat();
            float groundRoadDist = MinDistToEdges(centerW, groundEdges, out float gHalfW);
            bool centerBlocksRoad = groundRoadDist < gHalfW + 1.4f;

            var pierRoot = new GameObject("ExpresswayViaductPier").transform;
            pierRoot.SetParent(parent, false);
            pierRoot.localPosition = new Vector3(centerW.x - tileMinW.x, groundY, centerW.y - tileMinW.y);
            pierRoot.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            if (!centerBlocksRoad)
            {
                CreatePrimitiveBox(pierRoot, "Column", new Vector3(0f, clearHeight * 0.5f - 0.3f, 0f), new Vector3(1.65f, clearHeight + 0.6f, 2.2f), conc);
                CreatePrimitiveBox(pierRoot, "HammerheadCap", new Vector3(0f, clearHeight - 0.45f, 0f), new Vector3(deckHalfW * 1.85f, 1.05f, 2.3f), conc);
                CreatePrimitiveBox(pierRoot, "Plinth", new Vector3(0f, 0.35f, 0f), new Vector3(2.4f, 0.8f, 2.8f), conc);
            }
            else
            {
                float spanHalf = Mathf.Max(deckHalfW + 2.2f, gHalfW + 3.2f);
                Vector2 legLW = centerW - right2 * spanHalf;
                Vector2 legRW = centerW + right2 * spanHalf;
                bool lClear = MinDistToEdges(legLW, groundEdges, out float lw) >= lw + 0.6f;
                bool rClear = MinDistToEdges(legRW, groundEdges, out float rw) >= rw + 0.6f;
                if (lClear) CreatePrimitiveBox(pierRoot, "PortalLegL", new Vector3(-spanHalf, clearHeight * 0.5f - 0.3f, 0f), new Vector3(1.6f, clearHeight + 0.6f, 2.0f), conc);
                if (rClear) CreatePrimitiveBox(pierRoot, "PortalLegR", new Vector3(+spanHalf, clearHeight * 0.5f - 0.3f, 0f), new Vector3(1.6f, clearHeight + 0.6f, 2.0f), conc);
                if (lClear || rClear)
                {
                    CreatePrimitiveBox(pierRoot, "PortalCrosshead", new Vector3(0f, clearHeight - 0.48f, 0f), new Vector3(spanHalf * 2f + 1.8f, 1.15f, 2.2f), conc);
                }
            }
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
        // 3. WATER PLANES
        // =====================================================================
        private bool ShouldPlaceWaterPlane(float lat, float lon, Vector2 tileMinW, Vector2 tileMaxW)
        {
            if (lon > 39.55f && lat < -1.55f) return true;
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
            go.GetComponent<Renderer>().sharedMaterial = Assets != null && Assets.matWater != null ? Assets.matWater : GetFallbackLitMat();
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
            // NEVER build an 8.2 m ground gantry underneath the 8.2 m Elevated Nairobi Expressway!
            if (s.tier <= SettlementTier.RegionalTown && !IsUnderElevatedExpressway(onRoad, elevatedEdges, 22f))
            {
                BuildKeNhaGantry(tile.root.transform, localPos, yaw, hw + 2.4f,
                    $"WELCOME TO {s.name.ToUpperInvariant()} {tierLbl}\n{s.biome.ToString().ToUpperInvariant()} REGION • DRIVE SAFELY");
            }
            else
            {
                Vector2 right = new Vector2(fwd.y, -fwd.x);
                Vector2 signW = onRoad - right * (hw + 4.5f);
                if (!IsStrictlyOffTarmac(signW, groundEdges, rbts, 1.5f) || IsUnderElevatedExpressway(signW, elevatedEdges, 16f)) return;
                float sy = KenyaRealWorldElevation.SampleElevationAtWorld(World, signW);
                BuildRoadsidePlaceSign(tile.root.transform, new Vector3(signW.x - tileMinW.x, sy, signW.y - tileMinW.y), yaw,
                    $"{s.name.ToUpperInvariant()}\n{tierLbl}", Assets != null ? Assets.matSignGreen : null);
            }
        }

        // =====================================================================
        // 5. REALISTIC POIs & SCULPTED ARCHITECTURAL KENYAN LANDMARKS
        // =====================================================================
        private void BuildPoiStructure(
            StreamedTile tile, Vector2 tileMinW, KenyaPoi poi,
            List<RoadEdge> allEdges, List<RoadEdge> groundEdges, KenyaArchitectureMeshBuilder arch)
        {
            if (Assets == null) return;
            bool isTollPlaza = poi.name.ToLowerInvariant().Contains("toll plaza");
            var searchEdges = isTollPlaza ? allEdges : (groundEdges.Count > 0 ? groundEdges : allEdges);
            FindNearestEdgeDirection(poi.xz, searchEdges, out Vector2 nearestOnRoad, out Vector2 roadFwd, out float roadHalfW);
            float yaw = Mathf.Atan2(roadFwd.x, roadFwd.y) * Mathf.Rad2Deg;
            Vector2 right = new Vector2(roadFwd.y, -roadFwd.x);

            bool spansRoad = poi.kind == KenyaPoiKind.Weighbridge || poi.name.Contains("Tusks") || isTollPlaza;
            Vector2 siteW = spansRoad ? nearestOnRoad : PushClearOfRoad(poi.xz, nearestOnRoad, right, roadHalfW + 19f);
            float y = KenyaRealWorldElevation.SampleElevationAtWorld(World, siteW);
            Vector3 localPos = new Vector3(siteW.x - tileMinW.x, y, siteW.y - tileMinW.y);

            switch (poi.kind)
            {
                case KenyaPoiKind.BusTerminal:
                    SpawnPrefabScaled(Assets.prefabBusTerminal, tile.root.transform, $"Terminal_{poi.name}", localPos, yaw, 1.35f);
                    BuildOverheadSignBoard(tile.root.transform, localPos + Vector3.up * 8.2f, yaw,
                        $"MAIN BUS TERMINAL\n{poi.name.ToUpperInvariant()}", new Vector2(15f, 3.2f), Assets.matSignGreen);
                    SpawnWaitingPassengers(tile.root.transform, localPos, yaw, 8, poi.id);
                    break;

                case KenyaPoiKind.TownStage:
                    SpawnPrefabScaled(Assets.prefabBusStage, tile.root.transform, $"Stage_{poi.name}", localPos, yaw, 1.0f);
                    BuildOverheadSignBoard(tile.root.transform, localPos + Vector3.up * 5.2f, yaw,
                        poi.name.ToUpperInvariant(), new Vector2(9.5f, 2.1f), Assets.matSignGreen);
                    SpawnWaitingPassengers(tile.root.transform, localPos, yaw, 4, poi.id);
                    break;

                case KenyaPoiKind.HighwayHotel:
                    SpawnPrefabScaled(Assets.prefabHighwayHotel, tile.root.transform, $"Hotel_{poi.name}", localPos, yaw, 1.25f);
                    if (poi.name.ToLowerInvariant().Contains("sikh"))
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
                    SpawnPrefabScaled(Assets.prefabPetrolStation, tile.root.transform, $"Fuel_{poi.name}", localPos, yaw, 1.05f);
                    BuildOverheadSignBoard(tile.root.transform, localPos + Vector3.up * 6.8f, yaw,
                        poi.name.ToUpperInvariant(), new Vector2(8.5f, 1.6f), Assets.matCraneRed);
                    break;

                case KenyaPoiKind.Landmark:
                    BuildSculptedKenyanLandmark(tile.root.transform, localPos, yaw, roadHalfW, poi, arch);
                    break;
            }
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
                if (IsUnderElevatedExpressway(sig.xz, elevatedEdges, 17f)) continue;
                if (FindNearestRoundabout(sig.xz, rbts, 14f) != null) continue;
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
            int buildingBudget = 135;
            int treeBudget = 75;
            int pedBudget = 28;
            int streetSignBudget = 16;
            int planterBudget = 44;
            int shelterBudget = 8;
            int billboardBudget = 6;
            int benchBudget = 18;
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

                // 1) KeNHA Green / Expressway Blue Overhead Highway Gantry (ONLY on clear mid-block stretches, NEVER over intersections or below Expressway!)
                if (!gantryPlacedInTile && edge.roadClass <= RealRoadClass.Trunk && edge.points.Length >= 2 && edge.worldLengthM >= 45f)
                {
                    Vector2 gp = edge.points[edge.points.Length / 2];
                    bool farFromEnds = Vector2.Distance(gp, edge.points[0]) >= 18f && Vector2.Distance(gp, edge.points[edge.points.Length - 1]) >= 18f;
                    if (farFromEnds && gp.x >= tileMinW.x && gp.x < tileMaxW.x && gp.y >= tileMinW.y && gp.y < tileMaxW.y &&
                        FindNearestRoundabout(gp, tileRoundabouts, 22f) == null &&
                        (edgeElev || !IsUnderElevatedExpressway(gp, elevatedEdges, 22f)))
                    {
                        Vector2 dir = (edge.points[Mathf.Min(edge.points.Length - 1, edge.points.Length / 2 + 1)] - edge.points[Mathf.Max(0, edge.points.Length / 2 - 1)]).normalized;
                        float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                        float lift = edgeElev ? GetNodeLift(edge.startNode) : 0f;
                        float gy = KenyaRealWorldElevation.SampleElevationAtWorld(World, gp) + lift;
                        string rCode = string.IsNullOrEmpty(edge.routeRef) ? (edge.roadClass == RealRoadClass.Motorway ? "EXP" : "A8") : edge.routeRef;
                        string rTitle = string.IsNullOrEmpty(edge.name) ? "KENYA NATIONAL HIGHWAY" : edge.name.ToUpperInvariant();
                        BuildKeNhaGantry(tile.root.transform, new Vector3(gp.x - tileMinW.x, gy, gp.y - tileMinW.y), yaw, halfW + 2.2f,
                            $"{rCode}  •  {rTitle}\nKEEP LEFT  •  NTSA 80 KPH MAX",
                            edge.roadClass == RealRoadClass.Motorway ? Assets.matExpresswayCanopy : Assets.matSignGreen);
                        gantryPlacedInTile = true;
                    }
                }

                // 1b) Pedestrian Footbridge over wide urban ground trunks (NEVER underneath Elevated Expressway!)
                if (!footbridgePlaced && !edgeElev && ctx <= RoadContext.PeriUrban && edge.roadClass == RealRoadClass.Trunk &&
                    Assets.prefabFootbridge != null && edge.points.Length >= 3)
                {
                    Vector2 fp = edge.points[edge.points.Length / 3];
                    if (fp.x >= tileMinW.x && fp.x < tileMaxW.x && fp.y >= tileMinW.y && fp.y < tileMaxW.y &&
                        FindNearestRoundabout(fp, tileRoundabouts, 24f) == null &&
                        !IsUnderElevatedExpressway(fp, elevatedEdges, 22f))
                    {
                        Vector2 dir = (edge.points[Mathf.Min(edge.points.Length - 1, edge.points.Length / 3 + 1)] - fp).normalized;
                        float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                        float fy = KenyaRealWorldElevation.SampleElevationAtWorld(World, fp);
                        SpawnPrefabScaled(Assets.prefabFootbridge, tile.root.transform, "KenyaPedFootbridge",
                            new Vector3(fp.x - tileMinW.x, fy, fp.y - tileMinW.y), yaw, 1.15f);
                        footbridgePlaced = true;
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

                float stepM = ctx == RoadContext.CBD ? 23f
                            : ctx == RoadContext.Urban ? 28f
                            : ctx == RoadContext.PeriUrban || ctx == RoadContext.TradingCentre ? 42f
                            : 56f;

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
                            Vector2 swPos = p + right * (side * (halfW + 2.35f));
                            bool swUnderExp = IsUnderElevatedExpressway(swPos, elevatedEdges, 15f);
                            if (ctx <= RoadContext.Urban &&
                                IsStrictlyOffTarmac(swPos, groundEdges, tileRoundabouts, 1.0f) &&
                                IsClearOfRoadsAndOccupied(swPos, 1.2f, groundEdges, occupied))
                            {
                                float swY = KenyaRealWorldElevation.SampleElevationAtWorld(World, swPos) + 0.22f;
                                Vector3 swLocal = new Vector3(swPos.x - tileMinW.x, swY, swPos.y - tileMinW.y);
                                float faceRad = (yaw + (side > 0 ? 0f : 180f)) * Mathf.Deg2Rad;

                                if (planterBudget > 0 && !swUnderExp && rng.Next(3) == 0)
                                {
                                    arch.AddConcreteTreePlanter(swLocal, faceRad);
                                    GameObject blvdTree = biome == RealKenyaBiome.Coast
                                        ? (Assets.treePalm ?? Assets.treeJacaranda)
                                        : (rng.Next(3) != 0 ? Assets.treeJacaranda : Assets.treePalm);
                                    if (blvdTree != null)
                                        SpawnPrefabScaled(blvdTree, tile.root.transform, "BoulevardTree", swLocal + Vector3.up * 0.48f, (float)rng.NextDouble() * 360f, 0.72f);
                                    planterBudget--;
                                }
                                else if (shelterBudget > 0 && !swUnderExp && edge.roadClass <= RealRoadClass.Primary && rng.Next(9) == 0)
                                {
                                    arch.AddMatatuBusShelter(swLocal, faceRad);
                                    if (pedBudget > 0 && Assets.peoplePrefabs != null && Assets.peoplePrefabs.Length > 0)
                                    {
                                        for (int wp = 0; wp < 2 && pedBudget > 0; wp++)
                                        {
                                            var pp = Assets.peoplePrefabs[rng.Next(Assets.peoplePrefabs.Length)];
                                            SpawnAnimatedKenyanPedestrian(pp, tile.root.transform, "StageCommuter",
                                                swLocal + new Vector3(wp * 1.1f - 0.5f, 0.1f, 0f), yaw, fwd, 0f, isStageWaiter: true);
                                            pedBudget--;
                                        }
                                    }
                                    shelterBudget--;
                                }
                                else if (benchBudget > 0 && ctx == RoadContext.CBD && rng.Next(5) == 0)
                                {
                                    arch.AddSidewalkBenchAndBollards(swLocal, faceRad);
                                    benchBudget--;
                                }
                                else if (billboardBudget > 0 && !swUnderExp && edge.roadClass <= RealRoadClass.Primary && rng.Next(12) == 0)
                                {
                                    Vector2 bbW = p + right * (side * (halfW + 4.8f));
                                    if (IsStrictlyOffTarmac(bbW, groundEdges, tileRoundabouts, 2.5f) &&
                                        !IsUnderElevatedExpressway(bbW, elevatedEdges, 17f) &&
                                        IsClearOfRoadsAndOccupied(bbW, 2.2f, groundEdges, occupied))
                                    {
                                        float bby = KenyaRealWorldElevation.SampleElevationAtWorld(World, bbW);
                                        BuildKenyanBillboard(tile.root.transform, new Vector3(bbW.x - tileMinW.x, bby, bbW.y - tileMinW.y), yaw,
                                            KenyanBillboards[rng.Next(KenyanBillboards.Length)]);
                                        billboardBudget--;
                                    }
                                }
                            }
                            else if (ctx >= RoadContext.PeriUrban && kplcPoleBudget > 0 && side == 1 && rng.Next(3) == 0)
                            {
                                Vector2 kpW = p + right * (halfW + 6.0f);
                                if (IsStrictlyOffTarmac(kpW, groundEdges, tileRoundabouts, 2.0f) &&
                                    !IsUnderElevatedExpressway(kpW, elevatedEdges, 16f) &&
                                    IsClearOfRoadsAndOccupied(kpW, 1.5f, groundEdges, occupied))
                                {
                                    float ky = KenyaRealWorldElevation.SampleElevationAtWorld(World, kpW);
                                    arch.AddKplcPowerPole(new Vector3(kpW.x - tileMinW.x, ky, kpW.y - tileMinW.y), yawRad);
                                    kplcPoleBudget--;
                                }
                            }

                            // AUTHENTIC DISTRICT-TYPED KENYAN BUILDINGS & DWELLINGS!
                            if (buildingBudget > 0 && ctx <= RoadContext.TradingCentre)
                            {
                                var district = World.FindDistrictAt(p);
                                KenyaDistrictKind dKind = ResolveDistrictKind(district, ctx, biome);

                                float setback = halfW + (dKind == KenyaDistrictKind.SuburbanMaisonettes ? 16.5f
                                              : dKind == KenyaDistrictKind.IndustrialWarehouse ? 17.5f
                                              : dKind == KenyaDistrictKind.ResidentialApartments ? 15.2f
                                              : 13.4f) + (float)rng.NextDouble() * 2.5f;

                                Vector2 bPos = p + right * (side * setback);
                                float clearance = dKind == KenyaDistrictKind.IndustrialWarehouse ? 9.5f : 7.2f;

                                if (!World.IsInsideAnyPark(bPos) && IsClearOfRoadsAndOccupied(bPos, clearance, tileEdges, occupied))
                                {
                                    float by = KenyaRealWorldElevation.SampleElevationAtWorld(World, bPos);
                                    Vector3 lp = new Vector3(bPos.x - tileMinW.x, by, bPos.y - tileMinW.y);
                                    float bYawDeg = yaw + (side > 0 ? 90f : -90f);
                                    float bYawRad = bYawDeg * Mathf.Deg2Rad;
                                    occupied.Add((bPos, clearance + 3.2f));
                                    buildingBudget--;

                                    PlaceDistrictBuilding(tile, lp, bYawDeg, bYawRad, dKind, ctx, rng, arch);

                                    // Spawn LIVE ANIMATED Kenyan sidewalk pedestrians STRICTLY on paved city sidewalks (ZERO T-poses, ZERO road walkers!)
                                    if (pedBudget > 0 && ctx <= RoadContext.Urban && Assets.peoplePrefabs != null && Assets.peoplePrefabs.Length > 0 && rng.Next(3) == 0)
                                    {
                                        Vector2 pedW = p + right * (side * (halfW + 1.85f));
                                        if (IsStrictlyOffTarmac(pedW, groundEdges, tileRoundabouts, 1.15f))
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
                                float tOff = halfW + 13f + (float)rng.NextDouble() * 42f;
                                Vector2 tPos = p + right * (side * tOff);
                                if (IsClearOfRoadsAndOccupied(tPos, 6f, groundEdges, occupied) &&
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

            // Open landscape & park trees (Uhuru Park, Central Park, Karura, Karen gardens, Highlands, Tsavo!)
            int openTries = Mathf.Min(treeBudget, 32);
            float cell = KenyaWorldData.SpatialCellSize;
            for (int i = 0; i < openTries; i++)
            {
                Vector2 p = tileMinW + new Vector2((float)rng.NextDouble() * cell, (float)rng.NextDouble() * cell);
                if (!IsClearOfRoadsAndOccupied(p, 11f, groundEdges, occupied)) continue;
                SpawnBiomeTree(tile.root.transform, tileMinW, p, biome, rng);
            }

            if (biome == RealKenyaBiome.TsavoBush || biome == RealKenyaBiome.RiftSavanna)
            {
                for (int w = 0; w < 3; w++)
                {
                    Vector2 wp = tileMinW + new Vector2((float)rng.NextDouble() * cell, (float)rng.NextDouble() * cell);
                    if (!IsClearOfRoadsAndOccupied(wp, 18f, groundEdges, occupied)) continue;
                    GameObject anim = (w == 0) ? Assets.wildlifeElephant : (w == 1 ? Assets.wildlifeGiraffe : Assets.wildlifeZebra);
                    if (anim == null) continue;
                    float wy = KenyaRealWorldElevation.SampleElevationAtWorld(World, wp);
                    SpawnPrefabScaled(anim, tile.root.transform, "KenyaWildlife", new Vector3(wp.x - tileMinW.x, wy, wp.y - tileMinW.y), (float)rng.NextDouble() * 360f, 1.1f);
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

        private void PlaceDistrictBuilding(
            StreamedTile tile, Vector3 lp, float bYawDeg, float bYawRad,
            KenyaDistrictKind dKind, RoadContext ctx, System.Random rng, KenyaArchitectureMeshBuilder arch)
        {
            switch (dKind)
            {
                case KenyaDistrictKind.CBDCore:
                {
                    float w = 12.5f + (float)rng.NextDouble() * 6.5f;
                    float dp = 11.0f + (float)rng.NextDouble() * 5.0f;
                    int floors = 6 + rng.Next(12); // Realistic 6–17 story Nairobi CBD skyline variety!
                    int style = rng.Next(4);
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
                    // Upper Hill & Westlands sleek modern glass curtain-wall towers!
                    float w = 13.5f + (float)rng.NextDouble() * 7.0f;
                    float dp = 12.0f + (float)rng.NextDouble() * 5.5f;
                    int floors = 9 + rng.Next(13);
                    int style = rng.Next(3) == 0 ? 0 : 2;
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
                    // Authentic Nairobi Estates: Kilimani, Kileleshwa, South B/C, Ngara, Parklands, Buruburu, Kasarani!
                    float w = 12.5f + (float)rng.NextDouble() * 5.5f;
                    float dp = 10.0f + (float)rng.NextDouble() * 4.0f;
                    int floors = 4 + rng.Next(4); // 4–7 stories w/ balconies, stone compound walls & rooftop Kentank water tanks!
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
                    float w = 10.5f + (float)rng.NextDouble() * 4.0f;
                    float dp = 9.0f + (float)rng.NextDouble() * 3.5f;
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
                        SpawnPrefabScaled(Assets.prefabMarketCluster, tile.root.transform, "KenyaMarket", lp, bYawDeg, 1.0f);
                    else if (rng.Next(3) == 0 && Assets.prefabShopDuka != null)
                        SpawnPrefabScaled(Assets.prefabShopDuka, tile.root.transform, "KenyaDuka", lp, bYawDeg, 1.05f);
                    else
                        arch.AddKenyanCommercialMixedUse(lp, bYawRad, 11.5f + (float)rng.NextDouble() * 4.5f, 9.5f + (float)rng.NextDouble() * 3.5f, 3 + rng.Next(3), rng);
                    break;
                }

                case KenyaDistrictKind.IndustrialWarehouse:
                {
                    // Nairobi Industrial Area, Ruaraka, Changamwe Mombasa go-downs & factories!
                    arch.AddKenyanIndustrialWarehouse(lp, bYawRad, 16.0f + (float)rng.NextDouble() * 6.5f, 12.0f + (float)rng.NextDouble() * 5.0f, rng);
                    break;
                }

                case KenyaDistrictKind.CoastalSwahili:
                {
                    // Mombasa Island, Old Town, Nyali, Malindi, Kilifi Swahili coral-stone & carved-balcony architecture!
                    int fl = ctx == RoadContext.CBD ? (3 + rng.Next(4)) : (2 + rng.Next(3));
                    arch.AddSwahiliCoastalBuilding(lp, bYawRad, 11.0f + (float)rng.NextDouble() * 5.0f, 9.5f + (float)rng.NextDouble() * 3.5f, fl, rng);
                    break;
                }

                default:
                {
                    // Regional Kenyan Towns & Trading Centres (Kisumu, Nakuru, Eldoret, Thika, Nyeri, Voi, Kericho, etc.)
                    int pick = rng.Next(5);
                    if (pick == 0 && Assets.prefabPlaza3Story != null)
                        SpawnPrefabScaled(Assets.prefabPlaza3Story, tile.root.transform, "KenyaTownPlaza", lp, bYawDeg, 1.0f);
                    else if (pick == 1)
                        arch.AddKenyanCommercialMixedUse(lp, bYawRad, 11.5f, 9.5f, 3 + rng.Next(2), rng);
                    else if (pick == 2)
                        arch.AddNairobiApartmentBlock(lp, bYawRad, 12.0f, 9.5f, 3 + rng.Next(2), rng);
                    else if (pick == 3 && Assets.prefabShopDuka != null)
                        SpawnPrefabScaled(Assets.prefabShopDuka, tile.root.transform, "KenyaTownDuka", lp, bYawDeg, 1.0f);
                    else
                        arch.AddNairobiSuburbanMaisonette(lp, bYawRad, 10.5f, 8.8f, rng);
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

        private void SpawnWaitingPassengers(Transform parent, Vector3 localPos, float yaw, int count, int seed)
        {
            if (Assets == null || Assets.peoplePrefabs == null || Assets.peoplePrefabs.Length == 0) return;
            var rng = new System.Random(seed * 97 + 13);
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            for (int i = 0; i < count; i++)
            {
                Vector3 off = q * new Vector3(-6f + i * 2.1f, 0f, -5.5f + (float)rng.NextDouble() * 2.0f);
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
            CreatePrimitiveBox(g, "CrossBeam", new Vector3(0f, 7.8f, 0f), new Vector3(span * 2f + 0.6f, 0.42f, 0.42f), steel);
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
                tmp.text = text;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 1.6f;
                tmp.fontSizeMax = 4.2f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = Color.white;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.rectTransform.sizeDelta = new Vector2(size.x - 0.7f, size.y - 0.25f);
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

        private static float MinDistToEdges(Vector2 p, List<RoadEdge> edges, out float nearestHalfW)
        {
            float best = float.MaxValue;
            nearestHalfW = 5.5f;
            for (int i = 0; i < edges.Count; i++)
            {
                var e = edges[i];
                if (p.x < e.boundsMin.x - 20f || p.x > e.boundsMax.x + 20f ||
                    p.y < e.boundsMin.y - 20f || p.y > e.boundsMax.y + 20f) continue;
                var pts = e.points;
                for (int k = 0; k < pts.Length - 1; k++)
                {
                    float d = DistPointSegment(p, pts[k], pts[k + 1], out _);
                    if (d < best) { best = d; nearestHalfW = e.HalfWidthMeters(); }
                }
            }
            return best;
        }

        private static bool IsClearOfRoadsAndOccupied(Vector2 p, float clearance, List<RoadEdge> edges, List<(Vector2 pos, float radius)> occupied)
        {
            for (int i = 0; i < occupied.Count; i++)
            {
                float r = occupied[i].radius + clearance;
                if ((p - occupied[i].pos).sqrMagnitude < r * r) return false;
            }
            float rd = MinDistToEdges(p, edges, out float hw);
            return rd >= hw + clearance;
        }

        private static void FindNearestEdgeDirection(Vector2 p, List<RoadEdge> edges, out Vector2 nearest, out Vector2 fwd, out float halfW)
        {
            nearest = p;
            fwd = Vector2.up;
            halfW = 5.5f;
            float best = float.MaxValue;
            for (int i = 0; i < edges.Count; i++)
            {
                var e = edges[i];
                var pts = e.points;
                for (int k = 0; k < pts.Length - 1; k++)
                {
                    float d = DistPointSegment(p, pts[k], pts[k + 1], out Vector2 q);
                    if (d < best)
                    {
                        best = d;
                        nearest = q;
                        Vector2 dd = pts[k + 1] - pts[k];
                        if (dd.sqrMagnitude > 1e-4f) fwd = dd.normalized;
                        halfW = e.HalfWidthMeters();
                    }
                }
            }
        }

        private static Vector2 PushClearOfRoad(Vector2 poiXZ, Vector2 onRoad, Vector2 right, float minDist)
        {
            Vector2 delta = poiXZ - onRoad;
            float d = delta.magnitude;
            if (d >= minDist) return poiXZ;
            Vector2 dir = d > 0.5f ? (delta / d) : right;
            return onRoad + dir * minDist;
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

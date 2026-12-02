using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace KenyaStreetSim.RealWorld
{
    public enum RealRoadClass : byte
    {
        Motorway = 0,
        Trunk = 1,
        Primary = 2,
        Secondary = 3,
        UrbanArterial = 4,
        CityStreet = 5,
    }

    [Flags]
    public enum RealRoadFlags : byte
    {
        None = 0,
        OneWay = 1 << 0,
        Bridge = 1 << 1,
        Tunnel = 1 << 2,
        Unpaved = 1 << 3,
        LinkRamp = 1 << 4,
        Roundabout = 1 << 5,
        Divided = 1 << 6,
        SuppressMesh = 1 << 7,
    }

    public enum RoadContext : byte
    {
        CBD = 0,
        Urban = 1,
        PeriUrban = 2,
        TradingCentre = 3,
        Farmland = 4,
        Park = 5,
        Arid = 6,
        Coast = 7,
    }

    public enum RealKenyaBiome : byte
    {
        Highlands = 0,
        RiftSavanna = 1,
        TeaHighlands = 2,
        LakeVictoria = 3,
        TsavoBush = 4,
        Coast = 5,
        AridNorth = 6,
    }

    public enum SettlementTier : byte
    {
        MajorCity = 0,
        RegionalTown = 1,
        Town = 2,
        TradingCentre = 3,
    }

    public enum KenyaPoiKind : byte
    {
        BusTerminal = 0,
        TownStage = 1,
        RoadsidePickup = 2,
        HighwayHotel = 3,
        Weighbridge = 4,
        TruckStop = 5,
        FuelStation = 6,
        Airport = 7,
        Landmark = 8,
        Viewpoint = 9,
    }

    public enum KenyaDistrictKind : byte
    {
        CBDCore = 0,
        FinancialHighrise = 1,
        ResidentialApartments = 2,
        SuburbanMaisonettes = 3,
        CommercialDense = 4,
        IndustrialWarehouse = 5,
        CoastalSwahili = 6,
        RegionalTown = 7,
    }

    public sealed class KenyaRoundabout
    {
        public int id;
        public Vector2 centerXZ;
        public float ringRadius;
        public float roadWidth;
        public float islandRadius;
        public byte tier; // 0 = Iconic Monument, 1 = City Landscaped, 2 = Compact Planter
        public string name;

        public float OuterRadius => ringRadius + roadWidth * 0.5f;
        public float InnerRadius => Mathf.Max(3.2f, islandRadius);
    }

    public struct KenyaTrafficSignal
    {
        public Vector2 xz;
        public float yawDeg;
    }

    public sealed class KenyaDistrictZone
    {
        public string name;
        public string city;
        public KenyaDistrictKind kind;
        public Vector2 xz;
        public float radiusM;
    }

    public struct RoadNode
    {
        public Vector2 xz;
        public float elevationM;
        public byte flags;

        public bool IsJunction => (flags & 1) != 0;
        public bool IsRoundabout => (flags & 2) != 0;
        /// <summary>Vertical road layer: 0 = ground (+0.08 m), 1 = elevated Nairobi Expressway viaduct (+8.2 m), 2 = upper flyover (+13.5 m).</summary>
        public int Layer => (flags >> 2) & 0x3;

        public float DeckLiftMeters()
        {
            return Layer switch
            {
                1 => 8.2f,
                2 => 13.5f,
                _ => 0.08f,
            };
        }
    }

    public sealed class RoadEdge
    {
        public int id;
        public int startNode;
        public int endNode;
        public RealRoadClass roadClass;
        public byte lanes;
        public RealRoadFlags flags;
        public RoadContext context;
        public RealKenyaBiome biome;
        public float realLengthKm;
        public float worldLengthM;
        public string routeRef;
        public string name;
        public Vector2[] points;
        public Vector2 boundsMin;
        public Vector2 boundsMax;

        public bool IsOneWay => (flags & RealRoadFlags.OneWay) != 0;
        public bool IsUnpaved => (flags & RealRoadFlags.Unpaved) != 0;
        public bool IsBridge => (flags & RealRoadFlags.Bridge) != 0;
        public bool IsLinkRamp => (flags & RealRoadFlags.LinkRamp) != 0;
        public bool IsRoundabout => (flags & RealRoadFlags.Roundabout) != 0;
        public bool IsDivided => (flags & RealRoadFlags.Divided) != 0;
        public bool IsMeshSuppressed => (flags & RealRoadFlags.SuppressMesh) != 0;

        /// <summary>
        /// True for official KeNHA / County Major Bus, Coach, Semi-Trailer & Cargo corridors
        /// (Motorway, Trunk, Primary, Secondary). Narrow UrbanArterial & CityStreet lanes are
        /// restricted to small cars only (protected by 2.65 m steel height-limit portals).
        /// </summary>
        public bool IsMajorHeavyRoute => roadClass <= RealRoadClass.Secondary;

        /// <summary>
        /// Half-width of the raised central boulevard / highway median for unified FL_DIVIDED roads.
        /// 0 for normal undivided streets & single-carriageway highways.
        /// </summary>
        public float MedianHalfWidthMeters()
        {
            if (!IsDivided || IsUnpaved || IsRoundabout) return 0f;
            if (roadClass == RealRoadClass.Motorway) return 0.78f; // Concrete center Jersey barrier on Nairobi Expressway
            return roadClass <= RealRoadClass.Primary ? 1.22f : 0.92f; // Grand 2.44 m landscaped Kenyan flower & tree boulevard divider!
        }

        /// <summary>
        /// Clean micro-layer vertical priority offset (in metres) so higher-priority highways & roundabouts
        /// never Z-fight with cross-streets at intersections while staying invisible to vehicle suspension.
        /// </summary>
        public float PriorityLayerOffset()
        {
            if (IsRoundabout) return 0.026f;
            if (IsDivided) return 0.018f;
            return roadClass switch
            {
                RealRoadClass.Motorway => 0.022f,
                RealRoadClass.Trunk => 0.015f,
                RealRoadClass.Primary => 0.011f,
                RealRoadClass.Secondary => 0.007f,
                RealRoadClass.UrbanArterial => 0.003f,
                _ => 0.000f,
            };
        }

        /// <summary>
        /// Effective number of driving lanes (generously ETS2-wide in cities & unified FL_DIVIDED corridors).
        /// </summary>
        public int EffectiveLaneCount()
        {
            bool inCity = context <= RoadContext.Urban;
            int n = Math.Max(2, (int)lanes);
            if (IsDivided)
            {
                if (roadClass == RealRoadClass.Motorway) return 6; // 3 lanes each direction on Nairobi Expressway!
                return roadClass <= RealRoadClass.Primary ? (inCity ? 4 : 4) : 4; // 2 crisp wide lanes per side!
            }
            if (roadClass == RealRoadClass.Motorway)
                return IsLinkRamp ? 2 : 3;
            if (inCity)
            {
                if (roadClass == RealRoadClass.Trunk) return IsOneWay ? Math.Clamp(n, 2, 3) : 4;
                if (roadClass == RealRoadClass.Primary) return IsOneWay ? Math.Clamp(n, 2, 3) : 4;
                if (roadClass == RealRoadClass.Secondary || roadClass == RealRoadClass.UrbanArterial) return Math.Clamp(n, 2, 2);
            }
            return Math.Clamp(n, 2, 4);
        }

        public float HalfWidthMeters()
        {
            bool inCity = context <= RoadContext.Urban;
            int n = EffectiveLaneCount();
            if (IsDivided)
            {
                float med = MedianHalfWidthMeters();
                if (roadClass == RealRoadClass.Motorway)
                    return med + 3 * 3.35f + 0.95f; // ~11.72 m half-width = majestic 23.4 m 6-lane divided Expressway!
                int perSide = Math.Max(2, n / 2);
                float lw = roadClass <= RealRoadClass.Primary ? 3.35f : 3.15f;
                return med + perSide * lw + (inCity ? 0.55f : 1.05f); // ~8.2 m half-width = majestic 16.4 m divided boulevard!
            }
            if (roadClass == RealRoadClass.Motorway)
                return IsLinkRamp ? 4.45f : 5.85f;
            if (IsOneWay && inCity)
            {
                return n >= 3 ? 5.25f : 4.15f;
            }
            float laneW = roadClass switch
            {
                RealRoadClass.Trunk => inCity ? 3.35f : 3.60f,
                RealRoadClass.Primary => inCity ? 3.25f : 3.45f,
                RealRoadClass.Secondary => inCity ? 3.15f : 3.30f,
                RealRoadClass.UrbanArterial => 3.10f,
                _ => 2.95f,
            };
            float shoulder = roadClass <= RealRoadClass.Primary ? (inCity ? 0.55f : 1.30f) : (inCity ? 0.45f : 0.75f);
            return Mathf.Clamp(n * laneW * 0.5f + shoulder, 3.65f, 7.25f);
        }
    }

    public sealed class WaterOrParkPolygon
    {
        public string name;
        public Vector2[][] rings;
        public Vector2 boundsMin;
        public Vector2 boundsMax;
    }

    public sealed class RailwayLine
    {
        public byte kind; // 0 = legacy metre gauge, 1 = SGR
        public string name;
        public Vector2[] points;
    }

    public sealed class KenyaSettlement
    {
        public int id;
        public string name;
        public SettlementTier tier;
        public RealKenyaBiome biome;
        public int population;
        public Vector2 xz;
        public float lat;
        public float lon;
        public int nearestNodeId;
    }

    public sealed class KenyaPoi
    {
        public int id;
        public KenyaPoiKind kind;
        public string name;
        public string subtitle;
        public Vector2 xz;
        public float lat;
        public float lon;
        public int nearestNodeId;
    }

    /// <summary>
    /// Authoritative real-Kenya world database loaded from StreamingAssets/KenyaRealWorld/kenya_world.bin.
    /// Provides fast spatial queries for both the interactive ETS2-style map and the 512m world streamer.
    /// </summary>
    public sealed class KenyaWorldData
    {
        public const string RelativeBinaryPath = "KenyaRealWorld/kenya_world.bin";
        private static KenyaWorldData cached;

        public KenyaProjection Projection { get; private set; }
        public Vector2 WorldMinXZ { get; private set; }
        public Vector2 WorldMaxXZ { get; private set; }

        public Vector2[][] BorderPolylines { get; private set; }
        public Vector2[][] CoastPolylines { get; private set; }
        public WaterOrParkPolygon[] Lakes { get; private set; }
        public WaterOrParkPolygon[] Parks { get; private set; }
        public RailwayLine[] Railways { get; private set; }

        public RoadNode[] Nodes { get; private set; }
        public RoadEdge[] Edges { get; private set; }
        public KenyaSettlement[] Settlements { get; private set; }
        public KenyaPoi[] Pois { get; private set; }
        public KenyaRoundabout[] Roundabouts { get; private set; }
        public KenyaTrafficSignal[] TrafficSignals { get; private set; }
        public KenyaDistrictZone[] Districts { get; private set; }

        // Graph adjacency: node -> list of (edgeIndex, neighborNode, forward)
        public struct AdjEntry
        {
            public int edgeIndex;
            public int toNode;
            public bool forward;
        }
        public List<AdjEntry>[] Adjacency { get; private set; }
        public bool[] NodeOnMajorRoute { get; private set; }
        public bool[] NodeInMainMajorNetwork { get; private set; }

        // 512m spatial grid over road edges, POIs, settlements, roundabouts, and traffic signals
        public const float SpatialCellSize = 512f;
        private readonly Dictionary<long, List<int>> edgeGrid = new Dictionary<long, List<int>>();
        private readonly Dictionary<long, List<int>> poiGrid = new Dictionary<long, List<int>>();
        private readonly Dictionary<long, List<int>> settlementGrid = new Dictionary<long, List<int>>();
        private readonly Dictionary<long, List<int>> roundaboutGrid = new Dictionary<long, List<int>>();
        private readonly Dictionary<long, List<int>> signalGrid = new Dictionary<long, List<int>>();

        public static KenyaWorldData LoadDefault(bool forceReload = false)
        {
            if (cached != null && !forceReload) return cached;
            string fullPath = Path.Combine(Application.streamingAssetsPath, RelativeBinaryPath);
            if (!File.Exists(fullPath))
            {
                Debug.LogError($"[KenyaWorldData] Missing real Kenya database at {fullPath}. Run tools/kenya_osm/bake.py.");
                return null;
            }
            cached = LoadFromFile(fullPath);
            return cached;
        }

        public static KenyaWorldData LoadFromFile(string path)
        {
            var data = new KenyaWorldData();
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var br = new BinaryReader(fs, Encoding.UTF8))
            {
                byte[] magic = br.ReadBytes(4);
                if (magic.Length != 4 || magic[0] != 'K' || magic[1] != 'E' || magic[2] != 'N' || magic[3] != 'W')
                    throw new InvalidDataException("Invalid kenya_world.bin header magic.");

                uint version = br.ReadUInt32();
                if (version != 1 && version != 2)
                    throw new InvalidDataException($"Unsupported kenya_world.bin version {version}.");

                double lat0 = br.ReadDouble();
                double lon0 = br.ReadDouble();
                float countryScale = br.ReadSingle();
                data.WorldMinXZ = new Vector2(br.ReadSingle(), br.ReadSingle());
                data.WorldMaxXZ = new Vector2(br.ReadSingle(), br.ReadSingle());

                int lensCount = br.ReadInt32();
                var lenses = new KenyaProjection.Lens[lensCount];
                for (int i = 0; i < lensCount; i++)
                {
                    lenses[i] = new KenyaProjection.Lens
                    {
                        cxM = br.ReadSingle(),
                        czM = br.ReadSingle(),
                        k = br.ReadSingle(),
                        r0M = br.ReadSingle(),
                    };
                }
                data.Projection = new KenyaProjection(lat0, lon0, countryScale, lenses);

                data.BorderPolylines = ReadPolylines(br);
                data.CoastPolylines = ReadPolylines(br);
                data.Lakes = ReadPolygons(br);
                data.Parks = ReadPolygons(br);

                int railCount = br.ReadInt32();
                data.Railways = new RailwayLine[railCount];
                for (int i = 0; i < railCount; i++)
                {
                    data.Railways[i] = new RailwayLine
                    {
                        kind = br.ReadByte(),
                        name = ReadStr(br),
                        points = ReadPoints(br),
                    };
                }

                int nodeCount = br.ReadInt32();
                data.Nodes = new RoadNode[nodeCount];
                for (int i = 0; i < nodeCount; i++)
                {
                    data.Nodes[i] = new RoadNode
                    {
                        xz = new Vector2(br.ReadSingle(), br.ReadSingle()),
                        elevationM = br.ReadSingle(),
                        flags = br.ReadByte(),
                    };
                }

                int edgeCount = br.ReadInt32();
                data.Edges = new RoadEdge[edgeCount];
                for (int i = 0; i < edgeCount; i++)
                {
                    var e = new RoadEdge
                    {
                        id = i,
                        startNode = br.ReadInt32(),
                        endNode = br.ReadInt32(),
                        roadClass = (RealRoadClass)br.ReadByte(),
                        lanes = br.ReadByte(),
                        flags = (RealRoadFlags)br.ReadByte(),
                        context = (RoadContext)br.ReadByte(),
                        biome = (RealKenyaBiome)br.ReadByte(),
                        realLengthKm = br.ReadSingle(),
                        worldLengthM = br.ReadSingle(),
                        routeRef = ReadStr(br),
                        name = ReadStr(br),
                        points = ReadPoints(br),
                    };
                    ComputeBounds(e.points, out e.boundsMin, out e.boundsMax);
                    data.Edges[i] = e;
                }

                int setCount = br.ReadInt32();
                data.Settlements = new KenyaSettlement[setCount];
                for (int i = 0; i < setCount; i++)
                {
                    data.Settlements[i] = new KenyaSettlement
                    {
                        id = i,
                        name = ReadStr(br),
                        tier = (SettlementTier)br.ReadByte(),
                        biome = (RealKenyaBiome)br.ReadByte(),
                        population = br.ReadInt32(),
                        xz = new Vector2(br.ReadSingle(), br.ReadSingle()),
                        lat = br.ReadSingle(),
                        lon = br.ReadSingle(),
                        nearestNodeId = br.ReadInt32(),
                    };
                }

                int poiCount = br.ReadInt32();
                data.Pois = new KenyaPoi[poiCount];
                for (int i = 0; i < poiCount; i++)
                {
                    data.Pois[i] = new KenyaPoi
                    {
                        id = i,
                        kind = (KenyaPoiKind)br.ReadByte(),
                        name = ReadStr(br),
                        subtitle = ReadStr(br),
                        xz = new Vector2(br.ReadSingle(), br.ReadSingle()),
                        lat = br.ReadSingle(),
                        lon = br.ReadSingle(),
                        nearestNodeId = br.ReadInt32(),
                    };
                }

                if (version >= 2)
                {
                    int rbtCount = br.ReadInt32();
                    data.Roundabouts = new KenyaRoundabout[rbtCount];
                    for (int i = 0; i < rbtCount; i++)
                    {
                        data.Roundabouts[i] = new KenyaRoundabout
                        {
                            id = i,
                            centerXZ = new Vector2(br.ReadSingle(), br.ReadSingle()),
                            ringRadius = br.ReadSingle(),
                            roadWidth = br.ReadSingle(),
                            islandRadius = br.ReadSingle(),
                            tier = br.ReadByte(),
                            name = ReadStr(br),
                        };
                    }

                    int sigCount = br.ReadInt32();
                    data.TrafficSignals = new KenyaTrafficSignal[sigCount];
                    for (int i = 0; i < sigCount; i++)
                    {
                        data.TrafficSignals[i] = new KenyaTrafficSignal
                        {
                            xz = new Vector2(br.ReadSingle(), br.ReadSingle()),
                            yawDeg = br.ReadSingle(),
                        };
                    }

                    int distCount = br.ReadInt32();
                    data.Districts = new KenyaDistrictZone[distCount];
                    for (int i = 0; i < distCount; i++)
                    {
                        data.Districts[i] = new KenyaDistrictZone
                        {
                            name = ReadStr(br),
                            city = ReadStr(br),
                            kind = (KenyaDistrictKind)br.ReadByte(),
                            xz = new Vector2(br.ReadSingle(), br.ReadSingle()),
                            radiusM = br.ReadSingle(),
                        };
                    }
                }
                else
                {
                    data.Roundabouts = Array.Empty<KenyaRoundabout>();
                    data.TrafficSignals = Array.Empty<KenyaTrafficSignal>();
                    data.Districts = Array.Empty<KenyaDistrictZone>();
                }
            }

            data.BuildIndices();
            return data;
        }

        private void BuildIndices()
        {
            Adjacency = new List<AdjEntry>[Nodes.Length];
            for (int i = 0; i < Nodes.Length; i++) Adjacency[i] = new List<AdjEntry>(4);

            for (int i = 0; i < Edges.Length; i++)
            {
                var e = Edges[i];
                if (e.startNode >= 0 && e.startNode < Nodes.Length && e.endNode >= 0 && e.endNode < Nodes.Length)
                {
                    Adjacency[e.startNode].Add(new AdjEntry { edgeIndex = i, toNode = e.endNode, forward = true });
                    if (!e.IsOneWay)
                    {
                        Adjacency[e.endNode].Add(new AdjEntry { edgeIndex = i, toNode = e.startNode, forward = false });
                    }
                }

                int cx0 = Mathf.FloorToInt(e.boundsMin.x / SpatialCellSize);
                int cx1 = Mathf.FloorToInt(e.boundsMax.x / SpatialCellSize);
                int cz0 = Mathf.FloorToInt(e.boundsMin.y / SpatialCellSize);
                int cz1 = Mathf.FloorToInt(e.boundsMax.y / SpatialCellSize);
                for (int cx = cx0; cx <= cx1; cx++)
                {
                    for (int cz = cz0; cz <= cz1; cz++)
                    {
                        long key = CellKey(cx, cz);
                        if (!edgeGrid.TryGetValue(key, out var list))
                        {
                            list = new List<int>(8);
                            edgeGrid[key] = list;
                        }
                        list.Add(i);
                    }
                }
            }

            for (int i = 0; i < Pois.Length; i++)
            {
                int cx = Mathf.FloorToInt(Pois[i].xz.x / SpatialCellSize);
                int cz = Mathf.FloorToInt(Pois[i].xz.y / SpatialCellSize);
                long key = CellKey(cx, cz);
                if (!poiGrid.TryGetValue(key, out var list))
                {
                    list = new List<int>(4);
                    poiGrid[key] = list;
                }
                list.Add(i);
            }

            for (int i = 0; i < Settlements.Length; i++)
            {
                int cx = Mathf.FloorToInt(Settlements[i].xz.x / SpatialCellSize);
                int cz = Mathf.FloorToInt(Settlements[i].xz.y / SpatialCellSize);
                long key = CellKey(cx, cz);
                if (!settlementGrid.TryGetValue(key, out var list))
                {
                    list = new List<int>(2);
                    settlementGrid[key] = list;
                }
                list.Add(i);
            }

            if (Roundabouts != null)
            {
                for (int i = 0; i < Roundabouts.Length; i++)
                {
                    var r = Roundabouts[i];
                    float pad = r.OuterRadius + 16f;
                    int cx0 = Mathf.FloorToInt((r.centerXZ.x - pad) / SpatialCellSize);
                    int cx1 = Mathf.FloorToInt((r.centerXZ.x + pad) / SpatialCellSize);
                    int cz0 = Mathf.FloorToInt((r.centerXZ.y - pad) / SpatialCellSize);
                    int cz1 = Mathf.FloorToInt((r.centerXZ.y + pad) / SpatialCellSize);
                    for (int cx = cx0; cx <= cx1; cx++)
                    {
                        for (int cz = cz0; cz <= cz1; cz++)
                        {
                            long key = CellKey(cx, cz);
                            if (!roundaboutGrid.TryGetValue(key, out var list))
                            {
                                list = new List<int>(4);
                                roundaboutGrid[key] = list;
                            }
                            list.Add(i);
                        }
                    }
                }
            }

            if (TrafficSignals != null)
            {
                for (int i = 0; i < TrafficSignals.Length; i++)
                {
                    int cx = Mathf.FloorToInt(TrafficSignals[i].xz.x / SpatialCellSize);
                    int cz = Mathf.FloorToInt(TrafficSignals[i].xz.y / SpatialCellSize);
                    long key = CellKey(cx, cz);
                    if (!signalGrid.TryGetValue(key, out var list))
                    {
                        list = new List<int>(4);
                        signalGrid[key] = list;
                    }
                    list.Add(i);
                }
            }

            // Precompute Major Bus/Trailer/Cargo Network nodes & connected national highway backbone (BFS from Nairobi)
            NodeOnMajorRoute = new bool[Nodes.Length];
            NodeInMainMajorNetwork = new bool[Nodes.Length];
            for (int i = 0; i < Edges.Length; i++)
            {
                var e = Edges[i];
                if (!e.IsMajorHeavyRoute) continue;
                if (e.startNode >= 0 && e.startNode < Nodes.Length) NodeOnMajorRoute[e.startNode] = true;
                if (e.endNode >= 0 && e.endNode < Nodes.Length) NodeOnMajorRoute[e.endNode] = true;
            }

            int seedNode = -1;
            float bestSeedSq = float.MaxValue;
            Vector2 nboCenter = Projection != null ? Projection.LatLonToWorld(-1.2896, 36.8180) : Vector2.zero;
            for (int i = 0; i < Nodes.Length; i++)
            {
                if (!NodeOnMajorRoute[i] || Adjacency[i].Count == 0) continue;
                float sq = (Nodes[i].xz - nboCenter).sqrMagnitude;
                if (sq < bestSeedSq) { bestSeedSq = sq; seedNode = i; }
            }
            if (seedNode >= 0)
            {
                var q = new Queue<int>(4096);
                NodeInMainMajorNetwork[seedNode] = true;
                q.Enqueue(seedNode);
                while (q.Count > 0)
                {
                    int u = q.Dequeue();
                    var adj = Adjacency[u];
                    for (int i = 0; i < adj.Count; i++)
                    {
                        var a = adj[i];
                        if (!Edges[a.edgeIndex].IsMajorHeavyRoute) continue;
                        if (!NodeInMainMajorNetwork[a.toNode])
                        {
                            NodeInMainMajorNetwork[a.toNode] = true;
                            q.Enqueue(a.toNode);
                        }
                    }
                }
            }
        }

        public static long CellKey(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

        public IReadOnlyList<int> GetEdgesInCell(int cx, int cz)
        {
            return edgeGrid.TryGetValue(CellKey(cx, cz), out var list) ? list : Array.Empty<int>();
        }

        public IReadOnlyList<int> GetPoisInCell(int cx, int cz)
        {
            return poiGrid.TryGetValue(CellKey(cx, cz), out var list) ? list : Array.Empty<int>();
        }

        public IReadOnlyList<int> GetSettlementsInCell(int cx, int cz)
        {
            return settlementGrid.TryGetValue(CellKey(cx, cz), out var list) ? list : Array.Empty<int>();
        }

        public IReadOnlyList<int> GetRoundaboutsInCell(int cx, int cz)
        {
            return roundaboutGrid.TryGetValue(CellKey(cx, cz), out var list) ? list : Array.Empty<int>();
        }

        public IReadOnlyList<int> GetTrafficSignalsInCell(int cx, int cz)
        {
            return signalGrid.TryGetValue(CellKey(cx, cz), out var list) ? list : Array.Empty<int>();
        }

        public KenyaRoundabout FindContainingRoundabout(Vector2 worldXZ, float extraMarginM = 0f)
        {
            int cx = Mathf.FloorToInt(worldXZ.x / SpatialCellSize);
            int cz = Mathf.FloorToInt(worldXZ.y / SpatialCellSize);
            var ids = GetRoundaboutsInCell(cx, cz);
            for (int i = 0; i < ids.Count; i++)
            {
                var r = Roundabouts[ids[i]];
                float lim = r.OuterRadius + extraMarginM;
                if ((worldXZ - r.centerXZ).sqrMagnitude <= lim * lim)
                    return r;
            }
            return null;
        }

        public KenyaDistrictZone FindDistrictAt(Vector2 worldXZ)
        {
            if (Districts == null || Districts.Length == 0) return null;
            KenyaDistrictZone best = null;
            float bestRatio = 1.0f;
            for (int i = 0; i < Districts.Length; i++)
            {
                var d = Districts[i];
                float dx = worldXZ.x - d.xz.x;
                float dz = worldXZ.y - d.xz.y;
                float r2 = d.radiusM * d.radiusM;
                float sq = dx * dx + dz * dz;
                if (sq <= r2)
                {
                    float ratio = Mathf.Sqrt(sq) / Mathf.Max(1f, d.radiusM);
                    // Prefer smaller, more specific districts (e.g., River Road or Upper Hill over broad Nairobi)
                    float score = ratio * 0.7f + (d.radiusM / 3000f) * 0.3f;
                    if (best == null || score < bestRatio)
                    {
                        bestRatio = score;
                        best = d;
                    }
                }
            }
            return best;
        }

        public bool IsInsideAnyPark(Vector2 worldXZ)
        {
            if (Parks == null) return false;
            for (int i = 0; i < Parks.Length; i++)
            {
                var p = Parks[i];
                if (worldXZ.x < p.boundsMin.x || worldXZ.x > p.boundsMax.x ||
                    worldXZ.y < p.boundsMin.y || worldXZ.y > p.boundsMax.y) continue;
                for (int r = 0; r < p.rings.Length; r++)
                {
                    if (PointInPolygon(worldXZ, p.rings[r])) return true;
                }
            }
            return false;
        }

        private static bool PointInPolygon(Vector2 pt, Vector2[] poly)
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

        public int FindNearestNode(Vector2 worldXZ, float maxRadiusM = 5000f)
        {
            int best = -1;
            float bestSq = maxRadiusM * maxRadiusM;
            int radiusCells = Mathf.Max(1, Mathf.CeilToInt(Mathf.Min(maxRadiusM, 2048f) / SpatialCellSize));
            int cx0 = Mathf.FloorToInt(worldXZ.x / SpatialCellSize);
            int cz0 = Mathf.FloorToInt(worldXZ.y / SpatialCellSize);

            for (int dx = -radiusCells; dx <= radiusCells; dx++)
            {
                for (int dz = -radiusCells; dz <= radiusCells; dz++)
                {
                    var edges = GetEdgesInCell(cx0 + dx, cz0 + dz);
                    for (int i = 0; i < edges.Count; i++)
                    {
                        var e = Edges[edges[i]];
                        CheckNode(e.startNode, worldXZ, ref best, ref bestSq);
                        CheckNode(e.endNode, worldXZ, ref best, ref bestSq);
                    }
                }
            }
            if (best >= 0) return best;

            // Fallback full scan
            bestSq = maxRadiusM * maxRadiusM;
            for (int i = 0; i < Nodes.Length; i++)
            {
                if (Adjacency[i].Count == 0) continue;
                float sq = (Nodes[i].xz - worldXZ).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = i; }
            }
            return best;
        }

        private void CheckNode(int nodeId, Vector2 target, ref int best, ref float bestSq)
        {
            if (nodeId < 0 || nodeId >= Nodes.Length || Adjacency[nodeId].Count == 0) return;
            float sq = (Nodes[nodeId].xz - target).sqrMagnitude;
            if (sq < bestSq) { bestSq = sq; best = nodeId; }
        }

        /// <summary>
        /// Snaps strictly to the nearest node on the connected National Major Bus/Trailer/Cargo Network
        /// (Motorway, Trunk, Primary, Secondary) so GPS routes & fast-travel never enter small-car-only side streets.
        /// </summary>
        public int FindNearestMajorNode(Vector2 worldXZ, float maxRadiusM = 6000f)
        {
            int best = -1;
            float bestSq = maxRadiusM * maxRadiusM;
            int radiusCells = Mathf.Max(1, Mathf.CeilToInt(Mathf.Min(maxRadiusM, 2048f) / SpatialCellSize));
            int cx0 = Mathf.FloorToInt(worldXZ.x / SpatialCellSize);
            int cz0 = Mathf.FloorToInt(worldXZ.y / SpatialCellSize);

            for (int dx = -radiusCells; dx <= radiusCells; dx++)
            {
                for (int dz = -radiusCells; dz <= radiusCells; dz++)
                {
                    var edges = GetEdgesInCell(cx0 + dx, cz0 + dz);
                    for (int i = 0; i < edges.Count; i++)
                    {
                        var e = Edges[edges[i]];
                        if (!e.IsMajorHeavyRoute) continue;
                        CheckMajorNode(e.startNode, worldXZ, ref best, ref bestSq);
                        CheckMajorNode(e.endNode, worldXZ, ref best, ref bestSq);
                    }
                }
            }
            if (best >= 0) return best;

            bestSq = maxRadiusM * maxRadiusM;
            for (int i = 0; i < Nodes.Length; i++)
            {
                if (NodeInMainMajorNetwork != null && !NodeInMainMajorNetwork[i]) continue;
                float sq = (Nodes[i].xz - worldXZ).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = i; }
            }
            return best >= 0 ? best : FindNearestNode(worldXZ, maxRadiusM);
        }

        private void CheckMajorNode(int nodeId, Vector2 target, ref int best, ref float bestSq)
        {
            if (nodeId < 0 || nodeId >= Nodes.Length || Adjacency[nodeId].Count == 0) return;
            if (NodeInMainMajorNetwork != null && !NodeInMainMajorNetwork[nodeId]) return;
            float sq = (Nodes[nodeId].xz - target).sqrMagnitude;
            if (sq < bestSq) { bestSq = sq; best = nodeId; }
        }

        public KenyaSettlement FindSettlementByName(string name)
        {
            for (int i = 0; i < Settlements.Length; i++)
            {
                if (string.Equals(Settlements[i].name, name, StringComparison.OrdinalIgnoreCase))
                    return Settlements[i];
            }
            return null;
        }

        private static string ReadStr(BinaryReader br)
        {
            ushort len = br.ReadUInt16();
            if (len == 0) return string.Empty;
            return Encoding.UTF8.GetString(br.ReadBytes(len));
        }

        private static Vector2[] ReadPoints(BinaryReader br)
        {
            int n = br.ReadInt32();
            var pts = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                pts[i] = new Vector2(br.ReadSingle(), br.ReadSingle());
            }
            return pts;
        }

        private static Vector2[][] ReadPolylines(BinaryReader br)
        {
            int count = br.ReadInt32();
            var arr = new Vector2[count][];
            for (int i = 0; i < count; i++) arr[i] = ReadPoints(br);
            return arr;
        }

        private static WaterOrParkPolygon[] ReadPolygons(BinaryReader br)
        {
            int count = br.ReadInt32();
            var arr = new WaterOrParkPolygon[count];
            for (int i = 0; i < count; i++)
            {
                var p = new WaterOrParkPolygon
                {
                    name = ReadStr(br),
                    rings = ReadPolylines(br),
                };
                Vector2 bmin = new Vector2(float.MaxValue, float.MaxValue);
                Vector2 bmax = new Vector2(float.MinValue, float.MinValue);
                for (int r = 0; r < p.rings.Length; r++)
                {
                    ComputeBounds(p.rings[r], out var rmin, out var rmax);
                    bmin = Vector2.Min(bmin, rmin);
                    bmax = Vector2.Max(bmax, rmax);
                }
                p.boundsMin = bmin;
                p.boundsMax = bmax;
                arr[i] = p;
            }
            return arr;
        }

        private static void ComputeBounds(Vector2[] pts, out Vector2 min, out Vector2 max)
        {
            if (pts == null || pts.Length == 0) { min = Vector2.zero; max = Vector2.zero; return; }
            min = pts[0];
            max = pts[0];
            for (int i = 1; i < pts.Length; i++)
            {
                if (pts[i].x < min.x) min.x = pts[i].x;
                if (pts[i].y < min.y) min.y = pts[i].y;
                if (pts[i].x > max.x) max.x = pts[i].x;
                if (pts[i].y > max.y) max.y = pts[i].y;
            }
        }
    }
}

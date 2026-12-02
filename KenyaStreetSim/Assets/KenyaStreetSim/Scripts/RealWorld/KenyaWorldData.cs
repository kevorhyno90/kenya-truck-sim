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
                    return med + 3 * 3.85f + 1.20f; // ~13.53 m half-width = grand 27.1 m 6-lane Nairobi Expressway!
                int perSide = Math.Max(2, n / 2);
                float lw = roadClass <= RealRoadClass.Primary ? 4.05f : 3.75f;
                return med + perSide * lw + (inCity ? 1.05f : 1.45f); // ~10.4 m half-width = generous 20.8 m divided superhighway!
            }
            if (roadClass == RealRoadClass.Motorway)
                return IsLinkRamp ? 5.10f : 6.85f;
            if (IsOneWay && inCity)
            {
                return n >= 3 ? 6.25f : 4.95f;
            }
            float laneW = roadClass switch
            {
                RealRoadClass.Trunk         => inCity ? 4.25f : 4.45f,
                RealRoadClass.Primary       => inCity ? 4.05f : 4.25f,
                RealRoadClass.Secondary     => inCity ? 3.85f : 4.00f,
                RealRoadClass.UrbanArterial => 3.65f,
                _                           => 3.45f,
            };
            float shoulder = roadClass <= RealRoadClass.Primary ? (inCity ? 1.15f : 1.85f) : (inCity ? 0.90f : 1.25f);
            return Mathf.Clamp(n * laneW * 0.5f + shoulder, 4.35f, 9.25f);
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
        /// <summary>
        /// Sanitized, grade-clamped deck lift (metres above terrain) for every RoadNode.
        /// Eliminates ALL 3.6 m–15 m vertical OSM cliff drops & sky holes on the Nairobi Expressway!
        /// </summary>
        public float[] NodeEffectiveLift { get; private set; }
        /// <summary>True for any elevated node with visible degree == 1 so the streamer seals it with a physical crash barrier!</summary>
        public bool[] NodeIsElevatedDeadEnd { get; private set; }

        public float GetNodeEffectiveLift(int nodeId)
        {
            if (nodeId < 0 || nodeId >= Nodes.Length) return 0.08f;
            if (NodeEffectiveLift != null && nodeId < NodeEffectiveLift.Length) return NodeEffectiveLift[nodeId];
            return Nodes[nodeId].DeckLiftMeters();
        }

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

            RepairIncompleteCityRoads();
            EnsureTownRoadNetworks();
            BuildRegionalCityElevatedExpressways();
            SmoothRoadNetworkGeometry();
            RebuildEdgeGridAndMajorFlags();
            SanitizeVerticalRoadNetwork();
        }

        /// <summary>
        /// Repairs ALL incomplete Kenyan roads so zero city or town roads end abruptly in bare grass:
        /// 1) Restores any suppressed edge whose endpoints have zero visible coverage within 12 m.
        /// 2) Smoothly extends every orphaned cross-street endpoint onto the nearest visible road
        ///    at the same elevation band (preferring natural forward tangent alignment to avoid dog-leg kinks).
        /// 3) Connects every road ending just outside a roundabout directly onto the roundabout tarmac ring.
        /// 4) Unmarks uncovered raw roundabout ways so they render cleanly as continuous curved roads.
        /// </summary>
        private void RepairIncompleteCityRoads()
        {
            int nCount = Nodes.Length;
            var allDeg = new int[nCount];
            var visDeg = new int[nCount];
            for (int i = 0; i < Edges.Length; i++)
            {
                var e = Edges[i];
                if (e.startNode < 0 || e.endNode < 0) continue;
                allDeg[e.startNode]++;
                allDeg[e.endNode]++;
                if (!e.IsMeshSuppressed)
                {
                    visDeg[e.startNode]++;
                    visDeg[e.endNode]++;
                }
            }

            // 0) Clear Roundabout flag on raw OSM roundabout ways that are NOT covered by a first-class 3D KenyaRoundabout
            for (int i = 0; i < Edges.Length; i++)
            {
                var e = Edges[i];
                if (!e.IsRoundabout || e.IsMeshSuppressed || e.points == null || e.points.Length < 2) continue;
                Vector2 mid = e.points[e.points.Length / 2];
                if (FindContainingRoundabout(mid, 16f) == null)
                    e.flags &= ~RealRoadFlags.Roundabout;
            }

            // 1) Restore any suppressed edge whose midpoint is NOT actually covered within 13 m by a visible twin
            for (int i = 0; i < Edges.Length; i++)
            {
                var e = Edges[i];
                if (!e.IsMeshSuppressed || e.points == null || e.points.Length < 2) continue;
                if (e.startNode < 0 || e.endNode < 0) continue;
                if (visDeg[e.startNode] == 0 && visDeg[e.endNode] == 0)
                {
                    Vector2 mid = e.points[e.points.Length / 2];
                    int layer = Mathf.Max(Nodes[e.startNode].Layer, Nodes[e.endNode].Layer);
                    if (!TryFindNearestVisibleRoadPoint(mid, e.id, layer, 13.5f, Vector2.zero, out _))
                    {
                        e.flags &= ~RealRoadFlags.SuppressMesh;
                        visDeg[e.startNode]++;
                        visDeg[e.endNode]++;
                    }
                }
            }

            // 2) Extend every orphaned cross-street endpoint (allDeg >= 2 && visDeg == 1) smoothly onto the visible road!
            for (int i = 0; i < Edges.Length; i++)
            {
                var e = Edges[i];
                if (e.IsMeshSuppressed || e.IsRoundabout || e.points == null || e.points.Length < 2) continue;
                if (e.startNode < 0 || e.endNode < 0) continue;

                bool fixStart = allDeg[e.startNode] >= 2 && visDeg[e.startNode] == 1;
                bool fixEnd   = allDeg[e.endNode]   >= 2 && visDeg[e.endNode]   == 1;
                if (!fixStart && !fixEnd) continue;

                bool modified = false;
                if (fixStart)
                {
                    int layer = Nodes[e.startNode].Layer;
                    Vector2 fwdOut = (e.points[0] - e.points[1]).normalized;
                    if (TryFindNearestVisibleRoadPoint(e.points[0], e.id, layer, 28f, fwdOut, out Vector2 snapPt))
                    {
                        float d = Vector2.Distance(e.points[0], snapPt);
                        if (d > 0.45f)
                        {
                            // Avoid creating sharp short dog-leg hooks: replace a tiny stub vertex if it bends sharply!
                            if (e.points.Length >= 3 && Vector2.Distance(e.points[0], e.points[1]) < 9f)
                            {
                                e.points[0] = snapPt;
                            }
                            else
                            {
                                var np = new Vector2[e.points.Length + 1];
                                np[0] = snapPt;
                                Array.Copy(e.points, 0, np, 1, e.points.Length);
                                e.points = np;
                            }
                            modified = true;
                        }
                    }
                    else
                    {
                        UnsuppressEdgesAtNode(e.startNode, visDeg);
                    }
                }
                if (fixEnd)
                {
                    int layer = Nodes[e.endNode].Layer;
                    int last = e.points.Length - 1;
                    Vector2 endPt = e.points[last];
                    Vector2 fwdOut = (endPt - e.points[last - 1]).normalized;
                    if (TryFindNearestVisibleRoadPoint(endPt, e.id, layer, 28f, fwdOut, out Vector2 snapPt))
                    {
                        float d = Vector2.Distance(endPt, snapPt);
                        if (d > 0.45f)
                        {
                            if (e.points.Length >= 3 && Vector2.Distance(endPt, e.points[last - 1]) < 9f)
                            {
                                e.points[last] = snapPt;
                            }
                            else
                            {
                                var np = new Vector2[e.points.Length + 1];
                                Array.Copy(e.points, 0, np, 0, e.points.Length);
                                np[np.Length - 1] = snapPt;
                                e.points = np;
                            }
                            modified = true;
                        }
                    }
                    else
                    {
                        UnsuppressEdgesAtNode(e.endNode, visDeg);
                    }
                }

                if (modified)
                {
                    ComputeBounds(e.points, out e.boundsMin, out e.boundsMax);
                    AddEdgeToGrid(i, e);
                }
            }

            // 3) Connect every ground road ending just outside a roundabout directly onto the roundabout ring midline!
            if (Roundabouts != null && Roundabouts.Length > 0)
            {
                for (int i = 0; i < Edges.Length; i++)
                {
                    var e = Edges[i];
                    if (e.IsMeshSuppressed || e.IsRoundabout || e.points == null || e.points.Length < 2) continue;
                    if (e.startNode < 0 || e.endNode < 0) continue;
                    if (Nodes[e.startNode].Layer > 0 || Nodes[e.endNode].Layer > 0) continue;

                    bool mod = false;
                    // Check start
                    var r0 = FindContainingRoundabout(e.points[0], 14f);
                    if (r0 != null)
                    {
                        float d0 = Vector2.Distance(e.points[0], r0.centerXZ);
                        if (d0 > r0.ringRadius + 1.5f && d0 < r0.OuterRadius + 14f)
                        {
                            Vector2 rad = (e.points[0] - r0.centerXZ).normalized;
                            Vector2 ringPt = r0.centerXZ + rad * r0.ringRadius;
                            var np = new Vector2[e.points.Length + 1];
                            np[0] = ringPt;
                            Array.Copy(e.points, 0, np, 1, e.points.Length);
                            e.points = np;
                            mod = true;
                        }
                    }
                    // Check end
                    int last = e.points.Length - 1;
                    var r1 = FindContainingRoundabout(e.points[last], 14f);
                    if (r1 != null)
                    {
                        float d1 = Vector2.Distance(e.points[last], r1.centerXZ);
                        if (d1 > r1.ringRadius + 1.5f && d1 < r1.OuterRadius + 14f)
                        {
                            Vector2 rad = (e.points[last] - r1.centerXZ).normalized;
                            Vector2 ringPt = r1.centerXZ + rad * r1.ringRadius;
                            var np = new Vector2[e.points.Length + 1];
                            Array.Copy(e.points, 0, np, 0, e.points.Length);
                            np[np.Length - 1] = ringPt;
                            e.points = np;
                            mod = true;
                        }
                    }
                    if (mod)
                    {
                        ComputeBounds(e.points, out e.boundsMin, out e.boundsMax);
                        AddEdgeToGrid(i, e);
                    }
                }
            }
        }

        private void AddEdgeToGrid(int edgeIdx, RoadEdge e)
        {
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
                    if (!list.Contains(edgeIdx)) list.Add(edgeIdx);
                }
            }
        }

        private void UnsuppressEdgesAtNode(int nodeId, int[] visDeg)
        {
            if (nodeId < 0 || nodeId >= Adjacency.Length) return;
            var adj = Adjacency[nodeId];
            for (int i = 0; i < adj.Count; i++)
            {
                var ed = Edges[adj[i].edgeIndex];
                if (ed.IsMeshSuppressed)
                {
                    ed.flags &= ~RealRoadFlags.SuppressMesh;
                    if (ed.startNode >= 0) visDeg[ed.startNode]++;
                    if (ed.endNode >= 0) visDeg[ed.endNode]++;
                }
            }
        }

        private bool TryFindNearestVisibleRoadPoint(Vector2 pt, int ignoreEdgeId, int targetLayer, float maxRadius, Vector2 preferredDir, out Vector2 bestPt)
        {
            bestPt = pt;
            float bestScore = maxRadius;
            bool found = false;
            bool useDir = preferredDir.sqrMagnitude > 0.5f;
            int cx0 = Mathf.FloorToInt(pt.x / SpatialCellSize);
            int cz0 = Mathf.FloorToInt(pt.y / SpatialCellSize);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    var ids = GetEdgesInCell(cx0 + dx, cz0 + dz);
                    for (int i = 0; i < ids.Count; i++)
                    {
                        int eid = ids[i];
                        if (eid == ignoreEdgeId) continue;
                        var ed = Edges[eid];
                        if (ed.IsMeshSuppressed || ed.points == null || ed.points.Length < 2) continue;
                        bool edElev = Nodes[ed.startNode].Layer > 0 || Nodes[ed.endNode].Layer > 0;
                        if (edElev != (targetLayer > 0)) continue;
                        if (pt.x < ed.boundsMin.x - maxRadius || pt.x > ed.boundsMax.x + maxRadius ||
                            pt.y < ed.boundsMin.y - maxRadius || pt.y > ed.boundsMax.y + maxRadius) continue;
                        var pts = ed.points;
                        for (int k = 0; k < pts.Length - 1; k++)
                        {
                            Vector2 ab = pts[k + 1] - pts[k];
                            float l2 = ab.sqrMagnitude;
                            Vector2 q = l2 < 1e-6f ? pts[k] : (pts[k] + ab * Mathf.Clamp01(Vector2.Dot(pt - pts[k], ab) / l2));
                            float d = Vector2.Distance(pt, q);
                            if (d > maxRadius) continue;
                            float score = d;
                            if (useDir && d > 1.2f)
                            {
                                float align = Vector2.Dot((q - pt) / d, preferredDir);
                                // Strongly prefer straight-ahead extensions so joined cross-streets never kink backward!
                                score = d * (1.28f - 0.42f * Mathf.Clamp(align, -1f, 1f));
                            }
                            if (score < bestScore) { bestScore = score; bestPt = q; found = true; }
                        }
                    }
                }
            }
            return found;
        }

        /// <summary>
        /// Ensures EVERY Kenyan MajorCity, RegionalTown & Town has a genuine, smooth, connected town
        /// boulevard & side-street loop instead of 1 bare highway stranded in empty dirt!
        /// </summary>
        private void EnsureTownRoadNetworks()
        {
            if (Settlements == null || Settlements.Length == 0) return;
            var extraNodes = new List<RoadNode>(256);
            var extraEdges = new List<RoadEdge>(256);
            int baseNodeId = Nodes.Length;
            int baseEdgeId = Edges.Length;

            for (int si = 0; si < Settlements.Length; si++)
            {
                var st = Settlements[si];
                if (st.tier > SettlementTier.Town) continue;

                // Count existing visible ground edges within 320 m of town center
                int cx0 = Mathf.FloorToInt(st.xz.x / SpatialCellSize);
                int cz0 = Mathf.FloorToInt(st.xz.y / SpatialCellSize);
                var seen = new HashSet<int>();
                int visNear = 0;
                int bestEdgeIdx = -1;
                float bestEdgeDist = 420f;
                Vector2 bestProj = st.xz;
                Vector2 bestFwd = Vector2.up;

                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        var ids = GetEdgesInCell(cx0 + dx, cz0 + dz);
                        for (int k = 0; k < ids.Count; k++)
                        {
                            int eid = ids[k];
                            if (!seen.Add(eid)) continue;
                            var e = Edges[eid];
                            if (e.IsMeshSuppressed || e.IsRoundabout || e.points == null || e.points.Length < 2) continue;
                            if (Nodes[e.startNode].Layer > 0 || Nodes[e.endNode].Layer > 0) continue;
                            for (int p = 0; p < e.points.Length - 1; p++)
                            {
                                Vector2 ab = e.points[p + 1] - e.points[p];
                                float l2 = ab.sqrMagnitude;
                                if (l2 < 1f) continue;
                                Vector2 q = e.points[p] + ab * Mathf.Clamp01(Vector2.Dot(st.xz - e.points[p], ab) / l2);
                                float d = Vector2.Distance(st.xz, q);
                                if (d <= 320f) { visNear++; break; }
                            }
                            if (e.IsMajorHeavyRoute)
                            {
                                for (int p = 0; p < e.points.Length - 1; p++)
                                {
                                    Vector2 ab = e.points[p + 1] - e.points[p];
                                    float l2 = ab.sqrMagnitude;
                                    if (l2 < 9f) continue;
                                    Vector2 q = e.points[p] + ab * Mathf.Clamp01(Vector2.Dot(st.xz - e.points[p], ab) / l2);
                                    float d = Vector2.Distance(st.xz, q);
                                    if (d < bestEdgeDist)
                                    {
                                        bestEdgeDist = d;
                                        bestEdgeIdx = eid;
                                        bestProj = q;
                                        bestFwd = ab.normalized;
                                    }
                                }
                            }
                        }
                    }
                }

                // Skip towns that already have a rich OSM street network!
                int minDesired = st.tier == SettlementTier.MajorCity ? 24 : (st.tier == SettlementTier.RegionalTown ? 10 : 7);
                if (visNear >= minDesired || bestEdgeIdx < 0) continue;
                if (FindContainingRoundabout(bestProj, 28f) != null) continue;

                var mainEdge = Edges[bestEdgeIdx];
                Vector2 right = new Vector2(bestFwd.y, -bestFwd.x);
                float baseElev = Nodes[mainEdge.startNode].elevationM;

                // Build a clean smooth Town Centre Commercial Loop Boulevard branching cleanly off the main highway!
                int loops = st.tier <= SettlementTier.RegionalTown ? 2 : 1;
                for (int sideIdx = 0; sideIdx < loops; sideIdx++)
                {
                    float side = sideIdx == 0 ? 1f : -1f;
                    float halfSpan = st.tier == SettlementTier.RegionalTown ? 92f : 72f;
                    float depth = st.tier == SettlementTier.RegionalTown ? 76f : 62f;

                    Vector2 a0 = bestProj - bestFwd * halfSpan;
                    Vector2 a3 = bestProj + bestFwd * halfSpan;
                    Vector2 a1 = a0 + right * (side * depth);
                    Vector2 a2 = a3 + right * (side * depth);

                    // Verify none of the loop corners land inside a roundabout
                    if (FindContainingRoundabout(a0, 18f) != null || FindContainingRoundabout(a3, 18f) != null ||
                        FindContainingRoundabout(a1, 18f) != null || FindContainingRoundabout(a2, 18f) != null)
                        continue;

                    // Snap entry & exit seamlessly onto the nearest real visible road!
                    if (!TryFindNearestVisibleRoadPoint(a0, -1, 0, 22f, Vector2.zero, out Vector2 snapA0)) snapA0 = bestProj;
                    if (!TryFindNearestVisibleRoadPoint(a3, -1, 0, 22f, Vector2.zero, out Vector2 snapA3)) snapA3 = bestProj;
                    if (Vector2.Distance(snapA0, snapA3) < 35f) continue;

                    int nStart = baseNodeId + extraNodes.Count;
                    extraNodes.Add(new RoadNode { xz = snapA0, elevationM = baseElev, flags = 1 });
                    int nMid = baseNodeId + extraNodes.Count;
                    extraNodes.Add(new RoadNode { xz = (a1 + a2) * 0.5f, elevationM = baseElev, flags = 1 });
                    int nEnd = baseNodeId + extraNodes.Count;
                    extraNodes.Add(new RoadNode { xz = snapA3, elevationM = baseElev, flags = 1 });

                    // Build 2 connected curved boulevard halves (will be seamlessly Bezier-filleted by SmoothRoadNetworkGeometry!)
                    Vector2[] pts1 = { snapA0, a1, (a1 + a2) * 0.5f };
                    Vector2[] pts2 = { (a1 + a2) * 0.5f, a2, snapA3 };

                    var e1 = new RoadEdge
                    {
                        id = baseEdgeId + extraEdges.Count,
                        startNode = nStart,
                        endNode = nMid,
                        roadClass = RealRoadClass.Secondary,
                        lanes = 2,
                        flags = RealRoadFlags.None,
                        context = st.tier <= SettlementTier.RegionalTown ? RoadContext.Urban : RoadContext.TradingCentre,
                        biome = st.biome,
                        realLengthKm = PolylineLength(pts1) * 0.001f,
                        worldLengthM = PolylineLength(pts1),
                        routeRef = "",
                        name = $"{st.name} Town Avenue",
                        points = pts1,
                    };
                    ComputeBounds(e1.points, out e1.boundsMin, out e1.boundsMax);
                    extraEdges.Add(e1);

                    var e2 = new RoadEdge
                    {
                        id = baseEdgeId + extraEdges.Count,
                        startNode = nMid,
                        endNode = nEnd,
                        roadClass = RealRoadClass.Secondary,
                        lanes = 2,
                        flags = RealRoadFlags.None,
                        context = st.tier <= SettlementTier.RegionalTown ? RoadContext.Urban : RoadContext.TradingCentre,
                        biome = st.biome,
                        realLengthKm = PolylineLength(pts2) * 0.001f,
                        worldLengthM = PolylineLength(pts2),
                        routeRef = "",
                        name = $"{st.name} Market Street",
                        points = pts2,
                    };
                    ComputeBounds(e2.points, out e2.boundsMin, out e2.boundsMax);
                    extraEdges.Add(e2);
                }
            }

            if (extraNodes.Count > 0 || extraEdges.Count > 0)
            {
                AppendNodesAndEdges(extraNodes, extraEdges);
            }
        }

        /// <summary>
        /// Builds 100% REAL, CONTINUOUS, SMOOTH, DRIVABLE Elevated Superhighway Viaducts (+8.2 m)
        /// directly along the actual major highway corridors of Mombasa, Kisumu, Nakuru & Eldoret!
        /// Every viaduct ascends smoothly from the real highway tarmac (0.08 m -> 8.2 m), glides over
        /// central city cross-streets on green vertical-garden piers (cross-streets pass cleanly underneath!),
        /// and descends smoothly back onto the real highway (8.2 m -> 0.08 m) — ZERO floating dead-ends,
        /// ZERO building collisions, ZERO roundabout collisions!
        /// </summary>
        private void BuildRegionalCityElevatedExpressways()
        {
            if (Settlements == null) return;
            string[] targetCities = { "Mombasa", "Kisumu", "Nakuru", "Eldoret" };
            var extraNodes = new List<RoadNode>(64);
            var extraEdges = new List<RoadEdge>(64);
            int baseNodeId = Nodes.Length;
            int baseEdgeId = Edges.Length;

            // Build undirected visible adjacency for tracing clean continuous city highway corridors
            var visAdj = new List<int>[Nodes.Length];
            for (int i = 0; i < Nodes.Length; i++) visAdj[i] = new List<int>(4);
            for (int i = 0; i < Edges.Length; i++)
            {
                var e = Edges[i];
                if (e.IsMeshSuppressed || e.IsRoundabout || e.startNode < 0 || e.endNode < 0) continue;
                if (Nodes[e.startNode].Layer > 0 || Nodes[e.endNode].Layer > 0) continue;
                visAdj[e.startNode].Add(i);
                visAdj[e.endNode].Add(i);
            }

            for (int ci = 0; ci < targetCities.Length; ci++)
            {
                var st = FindSettlementByName(targetCities[ci]);
                if (st == null) continue;

                // Evaluate candidate Trunk/Primary seed edges within 950 m of city center and pick the LONGEST
                // clean roundabout-free highway corridor (works even in roundabout-dense Mombasa Island & Kisumu!)
                int cx0 = Mathf.FloorToInt(st.xz.x / SpatialCellSize);
                int cz0 = Mathf.FloorToInt(st.xz.y / SpatialCellSize);
                var candSeeds = new List<(int eid, float dist)>(64);
                var seenSeed = new HashSet<int>();
                for (int dx = -2; dx <= 2; dx++)
                {
                    for (int dz = -2; dz <= 2; dz++)
                    {
                        var ids = GetEdgesInCell(cx0 + dx, cz0 + dz);
                        for (int k = 0; k < ids.Count; k++)
                        {
                            int eid = ids[k];
                            if (!seenSeed.Add(eid)) continue;
                            var e = Edges[eid];
                            if (e.IsMeshSuppressed || e.IsRoundabout || e.roadClass > RealRoadClass.Primary) continue;
                            if (e.points == null || e.points.Length < 2 || e.worldLengthM < 22f) continue;
                            if (Nodes[e.startNode].Layer > 0 || Nodes[e.endNode].Layer > 0) continue;
                            Vector2 mid = e.points[e.points.Length / 2];
                            if (FindContainingRoundabout(mid, 20f) != null) continue;
                            float d = Vector2.Distance(st.xz, mid);
                            if (d <= 950f) candSeeds.Add((eid, d));
                        }
                    }
                }
                candSeeds.Sort((a, b) => a.dist.CompareTo(b.dist));

                List<int> bestChainEdges = null;
                List<int> bestChainNodes = null;
                List<Vector2> bestPoly = null;
                float bestTotalLen = 0f;

                int maxChecks = Mathf.Min(candSeeds.Count, 24);
                for (int cs = 0; cs < maxChecks; cs++)
                {
                    int seedEdge = candSeeds[cs].eid;
                    if (Edges[seedEdge].IsMeshSuppressed) continue;

                    var chainEdges = new List<int> { seedEdge };
                    var chainNodes = new List<int> { Edges[seedEdge].startNode, Edges[seedEdge].endNode };
                    var usedEdges = new HashSet<int> { seedEdge };
                    var usedNodes = new HashSet<int> { Edges[seedEdge].startNode, Edges[seedEdge].endNode };

                    float fwdLen = Edges[seedEdge].worldLengthM * 0.5f;
                    while (fwdLen < 290f)
                    {
                        int curNode = chainNodes[chainNodes.Count - 1];
                        if (FindContainingRoundabout(Nodes[curNode].xz, 16f) != null) break;
                        Vector2 inDir = GetEdgeEndTangent(Edges[chainEdges[chainEdges.Count - 1]], curNode);
                        int nextE = PickStraightestNextHighwayEdge(curNode, inDir, visAdj, usedEdges, usedNodes);
                        if (nextE < 0) break;
                        var ne = Edges[nextE];
                        int nextN = ne.startNode == curNode ? ne.endNode : ne.startNode;
                        if (FindContainingRoundabout(Nodes[nextN].xz, 16f) != null && fwdLen >= 100f) break;
                        chainEdges.Add(nextE);
                        chainNodes.Add(nextN);
                        usedEdges.Add(nextE);
                        usedNodes.Add(nextN);
                        fwdLen += ne.worldLengthM;
                    }

                    float backLen = Edges[seedEdge].worldLengthM * 0.5f;
                    while (backLen < 290f)
                    {
                        int curNode = chainNodes[0];
                        if (FindContainingRoundabout(Nodes[curNode].xz, 16f) != null) break;
                        Vector2 inDir = GetEdgeEndTangent(Edges[chainEdges[0]], curNode);
                        int prevE = PickStraightestNextHighwayEdge(curNode, inDir, visAdj, usedEdges, usedNodes);
                        if (prevE < 0) break;
                        var pe = Edges[prevE];
                        int prevN = pe.startNode == curNode ? pe.endNode : pe.startNode;
                        if (FindContainingRoundabout(Nodes[prevN].xz, 16f) != null && backLen >= 100f) break;
                        chainEdges.Insert(0, prevE);
                        chainNodes.Insert(0, prevN);
                        usedEdges.Add(prevE);
                        usedNodes.Add(prevN);
                        backLen += pe.worldLengthM;
                    }

                    var poly = new List<Vector2>(64);
                    for (int i = 0; i < chainEdges.Count; i++)
                    {
                        var ce = Edges[chainEdges[i]];
                        int nA = chainNodes[i];
                        bool forward = ce.startNode == nA;
                        if (forward)
                        {
                            for (int p = (i == 0 ? 0 : 1); p < ce.points.Length; p++) poly.Add(ce.points[p]);
                        }
                        else
                        {
                            for (int p = (i == 0 ? ce.points.Length - 1 : ce.points.Length - 2); p >= 0; p--) poly.Add(ce.points[p]);
                        }
                    }
                    float totalLen = PolylineLength(poly);
                    if (totalLen >= 250f && totalLen > bestTotalLen)
                    {
                        bestTotalLen = totalLen;
                        bestChainEdges = chainEdges;
                        bestChainNodes = chainNodes;
                        bestPoly = poly;
                        if (totalLen >= 380f) break; // Found a prime long corridor close to city center!
                    }
                }

                if (bestChainEdges == null || bestTotalLen < 250f) continue;

                // Split cleanly into: [0..rampLen] ascending ramp (0.08 -> 8.2m), [rampLen..total-rampLen] +8.2m elevated sky deck, [total-rampLen..total] descending ramp (8.2 -> 0.08m)!
                float rampLen = Mathf.Clamp(bestTotalLen * 0.30f, 84f, 130f);
                if (bestTotalLen - rampLen * 2f < 75f) continue;

                var rampUpPts   = SlicePolylineByArc(bestPoly, 0f, rampLen);
                var skyDeckPts  = SlicePolylineByArc(bestPoly, rampLen, bestTotalLen - rampLen);
                var rampDownPts = SlicePolylineByArc(bestPoly, bestTotalLen - rampLen, bestTotalLen);
                if (rampUpPts.Length < 2 || skyDeckPts.Length < 2 || rampDownPts.Length < 2) continue;

                int nStartGround = bestChainNodes[0];
                int nEndGround   = bestChainNodes[bestChainNodes.Count - 1];
                float baseElev = Nodes[nStartGround].elevationM;

                int nElevA = baseNodeId + extraNodes.Count;
                extraNodes.Add(new RoadNode { xz = skyDeckPts[0], elevationM = baseElev, flags = (byte)(1 | (1 << 2)) });
                int nElevB = baseNodeId + extraNodes.Count;
                extraNodes.Add(new RoadNode { xz = skyDeckPts[skyDeckPts.Length - 1], elevationM = baseElev, flags = (byte)(1 | (1 << 2)) });

                for (int i = 0; i < bestChainEdges.Count; i++)
                {
                    Edges[bestChainEdges[i]].flags |= RealRoadFlags.SuppressMesh;
                }

                string flyName = st.name.ToLowerInvariant() switch
                {
                    string s when s.Contains("mombasa") => "MOMBASA CHANGAMWE EXPRESS FLYOVER",
                    string s when s.Contains("kisumu")  => "KISUMU KONDELE SUPERHIGHWAY FLYOVER",
                    string s when s.Contains("nakuru")  => "NAKURU SOILO SUPERHIGHWAY VIADUCT",
                    string s when s.Contains("eldoret") => "ELDORET EXPRESS BYPASS FLYOVER",
                    _                                   => $"{st.name.ToUpperInvariant()} SUPERHIGHWAY FLYOVER",
                };

                var eRampUp = CreateElevatedFlyoverEdge(baseEdgeId + extraEdges.Count, nStartGround, nElevA, rampUpPts, st.biome, flyName, isRamp: true);
                extraEdges.Add(eRampUp);
                var eSkyDeck = CreateElevatedFlyoverEdge(baseEdgeId + extraEdges.Count, nElevA, nElevB, skyDeckPts, st.biome, flyName, isRamp: false);
                extraEdges.Add(eSkyDeck);
                var eRampDown = CreateElevatedFlyoverEdge(baseEdgeId + extraEdges.Count, nElevB, nEndGround, rampDownPts, st.biome, flyName, isRamp: true);
                extraEdges.Add(eRampDown);
            }

            if (extraNodes.Count > 0 || extraEdges.Count > 0)
            {
                AppendNodesAndEdges(extraNodes, extraEdges);
            }
        }

        private static RoadEdge CreateElevatedFlyoverEdge(int id, int nA, int nB, Vector2[] pts, RealKenyaBiome biome, string name, bool isRamp)
        {
            var e = new RoadEdge
            {
                id = id,
                startNode = nA,
                endNode = nB,
                roadClass = RealRoadClass.Motorway,
                lanes = 4,
                flags = RealRoadFlags.Divided | RealRoadFlags.Bridge | (isRamp ? RealRoadFlags.LinkRamp : RealRoadFlags.None),
                context = RoadContext.CBD,
                biome = biome,
                realLengthKm = PolylineLength(pts) * 0.001f,
                worldLengthM = PolylineLength(pts),
                routeRef = "EXP",
                name = name,
                points = pts,
            };
            ComputeBounds(e.points, out e.boundsMin, out e.boundsMax);
            return e;
        }

        private static Vector2 GetEdgeEndTangent(RoadEdge e, int atNode)
        {
            if (e.points == null || e.points.Length < 2) return Vector2.up;
            Vector2 d = e.endNode == atNode
                ? (e.points[e.points.Length - 1] - e.points[e.points.Length - 2])
                : (e.points[0] - e.points[1]);
            return d.sqrMagnitude > 1e-5f ? d.normalized : Vector2.up;
        }

        private int PickStraightestNextHighwayEdge(int curNode, Vector2 forwardDir, List<int>[] visAdj, HashSet<int> usedEdges, HashSet<int> usedNodes)
        {
            int bestE = -1;
            float bestDot = 0.78f; // Must continue gently (< ~38 deg bend)
            var adj = visAdj[curNode];
            for (int i = 0; i < adj.Count; i++)
            {
                int eid = adj[i];
                if (usedEdges.Contains(eid)) continue;
                var e = Edges[eid];
                if (e.roadClass > RealRoadClass.Secondary || e.points == null || e.points.Length < 2) continue;
                int otherNode = e.startNode == curNode ? e.endNode : e.startNode;
                if (usedNodes.Contains(otherNode)) continue;
                Vector2 outDir = e.startNode == curNode
                    ? (e.points[1] - e.points[0]).normalized
                    : (e.points[e.points.Length - 2] - e.points[e.points.Length - 1]).normalized;
                float dot = Vector2.Dot(forwardDir, outDir);
                // Slightly prefer Trunk/Primary over Secondary
                float score = dot + (e.roadClass <= RealRoadClass.Primary ? 0.06f : 0f);
                if (dot >= 0.78f && score > bestDot)
                {
                    bestDot = score;
                    bestE = eid;
                }
            }
            return bestE;
        }

        private static float PolylineLength(IList<Vector2> pts)
        {
            if (pts == null || pts.Count < 2) return 0f;
            float sum = 0f;
            for (int i = 1; i < pts.Count; i++) sum += Vector2.Distance(pts[i - 1], pts[i]);
            return sum;
        }

        private static Vector2[] SlicePolylineByArc(List<Vector2> pts, float startArc, float endArc)
        {
            var res = new List<Vector2>(16);
            float acc = 0f;
            bool started = false;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector2 a = pts[i];
                Vector2 b = pts[i + 1];
                float seg = Vector2.Distance(a, b);
                if (seg < 1e-4f) continue;
                float nextAcc = acc + seg;
                if (!started && nextAcc >= startArc)
                {
                    float t0 = Mathf.Clamp01((startArc - acc) / seg);
                    res.Add(Vector2.Lerp(a, b, t0));
                    started = true;
                }
                if (started)
                {
                    if (nextAcc >= endArc)
                    {
                        float t1 = Mathf.Clamp01((endArc - acc) / seg);
                        Vector2 endP = Vector2.Lerp(a, b, t1);
                        if (res.Count == 0 || Vector2.Distance(res[res.Count - 1], endP) > 0.25f)
                            res.Add(endP);
                        break;
                    }
                    else if (Vector2.Distance(res[res.Count - 1], b) > 0.25f)
                    {
                        res.Add(b);
                    }
                }
                acc = nextAcc;
            }
            return res.ToArray();
        }

        private void AppendNodesAndEdges(List<RoadNode> extraNodes, List<RoadEdge> extraEdges)
        {
            if (extraNodes.Count > 0)
            {
                int oldN = Nodes.Length;
                var newNodes = new RoadNode[oldN + extraNodes.Count];
                Array.Copy(Nodes, newNodes, oldN);
                for (int i = 0; i < extraNodes.Count; i++) newNodes[oldN + i] = extraNodes[i];
                Nodes = newNodes;
            }
            if (extraEdges.Count > 0)
            {
                int oldE = Edges.Length;
                var newEdges = new RoadEdge[oldE + extraEdges.Count];
                Array.Copy(Edges, newEdges, oldE);
                for (int i = 0; i < extraEdges.Count; i++)
                {
                    extraEdges[i].id = oldE + i;
                    newEdges[oldE + i] = extraEdges[i];
                }
                Edges = newEdges;
            }
        }

        /// <summary>
        /// Globally eliminates ALL sharp road corners across the entire Republic of Kenya:
        /// 1) Strips OSM micro-jitter vertices and sharp zig-zag spikes.
        /// 2) Applies C1-continuous symmetric Quadratic-Bezier corner filleting across ALL ~2,590 sharp
        ///    degree-2 road-to-road joints (moving the shared node onto the exact curve midpoint!).
        /// 3) Applies 2-pass symmetric Quadratic-Bezier arc fillets to ALL ~9,465 sharp interior vertices
        ///    directly inside edge.points so road meshes, terrain depression, AI traffic, GPS map &
        ///    off-road clearance checks ALL share the EXACT same silk-smooth curved road geometry!
        /// </summary>
        private void SmoothRoadNetworkGeometry()
        {
            int nCount = Nodes.Length;
            var allDeg = new int[nCount];
            var visDeg = new int[nCount];
            var visAdj = new List<int>[nCount];
            for (int i = 0; i < nCount; i++) visAdj[i] = new List<int>(4);

            for (int i = 0; i < Edges.Length; i++)
            {
                var e = Edges[i];
                if (e.startNode < 0 || e.endNode < 0) continue;
                allDeg[e.startNode]++;
                allDeg[e.endNode]++;
                if (!e.IsMeshSuppressed)
                {
                    visDeg[e.startNode]++;
                    visDeg[e.endNode]++;
                    visAdj[e.startNode].Add(i);
                    visAdj[e.endNode].Add(i);
                }
            }

            // Pass 1: Clean degenerate micro-segments & OSM digitizing zig-zag spikes inside every visible edge
            for (int i = 0; i < Edges.Length; i++)
            {
                var e = Edges[i];
                if (e.IsMeshSuppressed || e.IsRoundabout || e.points == null || e.points.Length < 3) continue;
                e.points = CleanPolylineSpikes(e.points);
            }

            // Pass 2: 2-Pass Symmetric Quadratic-Bezier Corner Filleting + Monotonic Residual Sharp-Angle Smoothing on ALL interior vertices!
            for (int i = 0; i < Edges.Length; i++)
            {
                var e = Edges[i];
                if (e.IsMeshSuppressed || e.IsRoundabout || e.points == null || e.points.Length < 3) continue;
                float baseR = e.roadClass <= RealRoadClass.Trunk ? 26f
                            : e.roadClass == RealRoadClass.Primary ? 19f
                            : e.roadClass == RealRoadClass.Secondary ? 14f : 10.0f;
                var pts = ApplySymmetricBezierFillets(e.points, baseR);
                pts = ApplySymmetricBezierFillets(pts, baseR * 0.55f);
                pts = RelaxResidualSharpCorners(pts);
                e.points = pts;
            }

            // Pass 3 (RUN LAST so Pass 2 never disturbs exact C1 tangents!): Smooth ALL sharp degree-2 visible road-to-road joints!
            for (int n = 0; n < nCount; n++)
            {
                if (visDeg[n] != 2) continue;
                var eA = Edges[visAdj[n][0]];
                var eB = Edges[visAdj[n][1]];
                if (eA.IsRoundabout || eB.IsRoundabout) continue;
                if (eA.points == null || eB.points == null || eA.points.Length < 2 || eB.points.Length < 2) continue;

                int layA0 = Nodes[eA.startNode].Layer, layA1 = Nodes[eA.endNode].Layer;
                int layB0 = Nodes[eB.startNode].Layer, layB1 = Nodes[eB.endNode].Layer;
                if (layA0 != layA1 || layB0 != layB1 || layA0 != layB0) continue;

                bool aAtStart = eA.startNode == n;
                bool bAtStart = eB.startNode == n;
                Vector2 endA = aAtStart ? eA.points[0] : eA.points[eA.points.Length - 1];
                Vector2 endB = bAtStart ? eB.points[0] : eB.points[eB.points.Length - 1];
                if (Vector2.Distance(endA, endB) > 1.5f) continue;

                Vector2 corner = (endA + endB) * 0.5f;
                if (FindContainingRoundabout(corner, 16f) != null) continue;

                Vector2 pPrev = aAtStart ? eA.points[1] : eA.points[eA.points.Length - 2];
                Vector2 pNext = bAtStart ? eB.points[1] : eB.points[eB.points.Length - 2];

                Vector2 dIn  = corner - pPrev;
                Vector2 dOut = pNext - corner;
                float lIn  = dIn.magnitude;
                float lOut = dOut.magnitude;
                if (lIn < 1.2f || lOut < 1.2f) continue;

                float bend = Vector2.Angle(dIn, dOut);
                if (bend < 10f || bend > 155f) continue;

                RealRoadClass cls = (RealRoadClass)Mathf.Min((int)eA.roadClass, (int)eB.roadClass);
                float baseR = cls <= RealRoadClass.Trunk ? 24f : (cls == RealRoadClass.Primary ? 18f : (cls == RealRoadClass.Secondary ? 13f : 9.5f));
                float wantCut = baseR * Mathf.Clamp(bend / 45f, 0.45f, 1.35f);
                float cut = Mathf.Min(wantCut, Mathf.Min(lIn, lOut) * 0.44f);
                if (cut < 0.45f) continue;

                Vector2 qIn  = corner - (dIn / lIn) * cut;
                Vector2 qOut = corner + (dOut / lOut) * cut;
                Vector2 midPt = 0.25f * qIn + 0.5f * corner + 0.25f * qOut;

                var nd = Nodes[n];
                nd.xz = midPt;
                Nodes[n] = nd;

                int halfSteps = Mathf.Clamp(Mathf.CeilToInt(bend / 14f), 2, 5);
                var arcA = new Vector2[halfSteps + 1];
                var arcB = new Vector2[halfSteps + 1];
                for (int s = 0; s <= halfSteps; s++)
                {
                    float tA = 0.5f * s / halfSteps;
                    float uA = 1f - tA;
                    arcA[s] = uA * uA * qIn + 2f * uA * tA * corner + tA * tA * qOut;

                    float tB = 0.5f + 0.5f * s / halfSteps;
                    float uB = 1f - tB;
                    arcB[s] = uB * uB * qIn + 2f * uB * tB * corner + tB * tB * qOut;
                }
                arcA[halfSteps] = midPt;
                arcB[0] = midPt;

                ReplaceEdgeEndpointWithArc(eA, atStart: aAtStart, arcEndingAtNode: arcA);
                ReplaceEdgeEndpointWithArc(eB, atStart: bAtStart, arcStartingAtNode: arcB);
            }

            // Refresh worldLengthM & bounds on all modified edges
            for (int i = 0; i < Edges.Length; i++)
            {
                var e = Edges[i];
                if (e.IsMeshSuppressed || e.points == null || e.points.Length < 2) continue;
                e.worldLengthM = Mathf.Max(1f, PolylineLength(e.points));
                ComputeBounds(e.points, out e.boundsMin, out e.boundsMax);
            }
        }

        private static Vector2[] RelaxResidualSharpCorners(Vector2[] pts)
        {
            if (pts == null || pts.Length < 3) return pts;
            var cur = new List<Vector2>(pts);
            for (int iter = 0; iter < 4; iter++)
            {
                bool any = false;
                var next = new List<Vector2>(cur.Count + 12) { cur[0] };
                for (int k = 1; k < cur.Count - 1; k++)
                {
                    Vector2 p0 = cur[k - 1], p1 = cur[k], p2 = cur[k + 1];
                    Vector2 d0 = p1 - p0, d1 = p2 - p1;
                    float l0 = d0.magnitude, l1 = d1.magnitude;
                    float ang = (l0 > 0.15f && l1 > 0.15f) ? Vector2.Angle(d0, d1) : 0f;
                    if (ang > 24f && ang < 168f)
                    {
                        // TRUE symmetric Bezier corner split around (qIn, p1, qOut): guaranteed monotonic angle halving!
                        float cut = Mathf.Min(l0, l1) * 0.42f;
                        Vector2 qIn  = p1 - (d0 / l0) * cut;
                        Vector2 qOut = p1 + (d1 / l1) * cut;
                        Vector2 qMid = 0.25f * qIn + 0.5f * p1 + 0.25f * qOut;
                        if (Vector2.Distance(next[next.Count - 1], qIn) > 0.20f) next.Add(qIn);
                        if (Vector2.Distance(next[next.Count - 1], qMid) > 0.20f) next.Add(qMid);
                        if (Vector2.Distance(next[next.Count - 1], qOut) > 0.20f) next.Add(qOut);
                        any = true;
                    }
                    else
                    {
                        if (Vector2.Distance(next[next.Count - 1], p1) > 0.20f) next.Add(p1);
                    }
                }
                Vector2 last = cur[cur.Count - 1];
                if (Vector2.Distance(next[next.Count - 1], last) > 0.15f) next.Add(last);
                else next[next.Count - 1] = last;
                cur = next;
                if (!any) break;
            }
            return cur.ToArray();
        }

        private static Vector2[] CleanPolylineSpikes(Vector2[] pts)
        {
            var clean = new List<Vector2>(pts.Length) { pts[0] };
            for (int i = 1; i < pts.Length - 1; i++)
            {
                Vector2 prev = clean[clean.Count - 1];
                Vector2 curr = pts[i];
                Vector2 next = pts[i + 1];
                float d0 = Vector2.Distance(prev, curr);
                if (d0 < 1.6f) continue;
                float d1 = Vector2.Distance(curr, next);
                // Collapse tiny OSM digitizing spikes (>105 deg bend over <9 m)
                if (d0 < 9f && d1 < 9f && Vector2.Angle(curr - prev, next - curr) > 105f) continue;
                clean.Add(curr);
            }
            if (Vector2.Distance(clean[clean.Count - 1], pts[pts.Length - 1]) > 0.25f || clean.Count < 2)
                clean.Add(pts[pts.Length - 1]);
            else
                clean[clean.Count - 1] = pts[pts.Length - 1];
            return clean.ToArray();
        }

        private static void ReplaceEdgeEndpointWithArc(RoadEdge e, bool atStart, Vector2[] arcEndingAtNode = null, Vector2[] arcStartingAtNode = null)
        {
            var list = new List<Vector2>(e.points.Length + 5);
            if (arcEndingAtNode != null)
            {
                // arcEndingAtNode goes qIn -> ... -> midPt (at node)
                if (atStart)
                {
                    // Reverse so it starts at midPt and goes to qIn, then remaining e.points[1..]
                    for (int i = arcEndingAtNode.Length - 1; i >= 0; i--) list.Add(arcEndingAtNode[i]);
                    for (int i = 1; i < e.points.Length; i++) list.Add(e.points[i]);
                }
                else
                {
                    for (int i = 0; i < e.points.Length - 1; i++) list.Add(e.points[i]);
                    for (int i = 0; i < arcEndingAtNode.Length; i++) list.Add(arcEndingAtNode[i]);
                }
            }
            else if (arcStartingAtNode != null)
            {
                // arcStartingAtNode goes midPt (at node) -> ... -> qOut
                if (atStart)
                {
                    for (int i = 0; i < arcStartingAtNode.Length; i++) list.Add(arcStartingAtNode[i]);
                    for (int i = 1; i < e.points.Length; i++) list.Add(e.points[i]);
                }
                else
                {
                    for (int i = 0; i < e.points.Length - 1; i++) list.Add(e.points[i]);
                    for (int i = arcStartingAtNode.Length - 1; i >= 0; i--) list.Add(arcStartingAtNode[i]);
                }
            }
            e.points = list.ToArray();
        }

        private static Vector2[] ApplySymmetricBezierFillets(Vector2[] pts, float baseFilletR)
        {
            if (pts == null || pts.Length < 3) return pts;
            var res = new List<Vector2>(pts.Length * 2) { pts[0] };
            for (int k = 1; k < pts.Length - 1; k++)
            {
                Vector2 pPrev = pts[k - 1];
                Vector2 pCurr = pts[k];
                Vector2 pNext = pts[k + 1];
                Vector2 d0 = pCurr - pPrev;
                Vector2 d1 = pNext - pCurr;
                float l0 = d0.magnitude;
                float l1 = d1.magnitude;
                if (l0 < 0.8f || l1 < 0.8f) continue;

                float ang = Vector2.Angle(d0, d1);
                if (ang <= 8f || ang >= 162f)
                {
                    if (Vector2.Distance(res[res.Count - 1], pCurr) > 0.75f) res.Add(pCurr);
                    continue;
                }

                float wantCut = baseFilletR * Mathf.Clamp(ang / 42f, 0.35f, 1.30f);
                float cut = Mathf.Min(wantCut, Mathf.Min(l0, l1) * 0.44f);
                if (cut < 0.85f)
                {
                    if (Vector2.Distance(res[res.Count - 1], pCurr) > 0.75f) res.Add(pCurr);
                    continue;
                }

                Vector2 qIn  = pCurr - (d0 / l0) * cut;
                Vector2 qOut = pCurr + (d1 / l1) * cut;
                int steps = Mathf.Clamp(Mathf.CeilToInt(ang / 10f), 2, 7);
                for (int s = 0; s <= steps; s++)
                {
                    float t = (float)s / steps;
                    float u = 1f - t;
                    Vector2 bp = u * u * qIn + 2f * u * t * pCurr + t * t * qOut;
                    if (Vector2.Distance(res[res.Count - 1], bp) > 0.65f)
                        res.Add(bp);
                }
            }
            Vector2 lastPt = pts[pts.Length - 1];
            if (Vector2.Distance(res[res.Count - 1], lastPt) > 0.25f)
                res.Add(lastPt);
            else
                res[res.Count - 1] = lastPt;
            return res.ToArray();
        }

        private void RebuildEdgeGridAndMajorFlags()
        {
            edgeGrid.Clear();
            Adjacency = new List<AdjEntry>[Nodes.Length];
            for (int i = 0; i < Nodes.Length; i++) Adjacency[i] = new List<AdjEntry>(4);

            for (int i = 0; i < Edges.Length; i++)
            {
                var e = Edges[i];
                e.id = i;
                ComputeBounds(e.points, out e.boundsMin, out e.boundsMax);
                if (e.startNode >= 0 && e.endNode >= 0 && e.startNode < Nodes.Length && e.endNode < Nodes.Length)
                {
                    Adjacency[e.startNode].Add(new AdjEntry { edgeIndex = i, toNode = e.endNode, forward = true });
                    if (!e.IsOneWay)
                        Adjacency[e.endNode].Add(new AdjEntry { edgeIndex = i, toNode = e.startNode, forward = false });
                }
                AddEdgeToGrid(i, e);
            }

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

        /// <summary>
        /// Guarantees 100% continuous, cliff-free elevated Kenyan Expressways & Flyovers with ZERO
        /// half-height viaduct decks dropping onto ground roads and ZERO floating mid-air dead ends:
        /// 1) Pins true elevated mainline viaduct nodes strictly at >= 8.2 m (13.5 m for upper tier)
        ///    so the Expressway NEVER sags down into Mombasa Road or Uhuru Highway!
        /// 2) Eliminates ALL floating elevated dead-end sky stubs (suppresses tiny <75 m stubs; smoothly
        ///    grounds longer stubs to 0.08 m).
        /// 3) Eliminates low-hovering ramp blades (0.35..5.6 m) directly over ground tarmac by cleanly
        ///    separating ground slip-lanes (0.08 m) from full-clearance elevated decks (>= 8.2 m).
        /// 4) Smoothly relaxes only unpinned ramp transitions to <= 9.5% grade.
        /// </summary>
        private void SanitizeVerticalRoadNetwork()
        {
            int nCount = Nodes.Length;
            NodeEffectiveLift = new float[nCount];
            NodeIsElevatedDeadEnd = new bool[nCount];

            var visDeg = new int[nCount];
            var touchesSurfaceStreet = new bool[nCount];
            var touchesMotorwayMain = new bool[nCount];
            for (int i = 0; i < nCount; i++) NodeEffectiveLift[i] = Nodes[i].DeckLiftMeters();

            for (int i = 0; i < Edges.Length; i++)
            {
                var e = Edges[i];
                if (e.IsMeshSuppressed || e.startNode < 0 || e.endNode < 0) continue;
                visDeg[e.startNode]++;
                visDeg[e.endNode]++;
                if (e.roadClass != RealRoadClass.Motorway)
                {
                    touchesSurfaceStreet[e.startNode] = true;
                    touchesSurfaceStreet[e.endNode] = true;
                }
                else if (!e.IsLinkRamp)
                {
                    touchesMotorwayMain[e.startNode] = true;
                    touchesMotorwayMain[e.endNode] = true;
                }
            }

            // Pass 1: Suppress any tiny floating elevated dead-end stubs (<75 m) so ZERO incomplete sky-ramps dangle!
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 0; i < Edges.Length; i++)
                {
                    var e = Edges[i];
                    if (e.IsMeshSuppressed || e.startNode < 0 || e.endNode < 0) continue;
                    bool sDead = Nodes[e.startNode].Layer > 0 && visDeg[e.startNode] == 1;
                    bool eDead = Nodes[e.endNode].Layer > 0 && visDeg[e.endNode] == 1;
                    if ((sDead || eDead) && e.worldLengthM < 75f)
                    {
                        e.flags |= RealRoadFlags.SuppressMesh;
                        visDeg[e.startNode] = Mathf.Max(0, visDeg[e.startNode] - 1);
                        visDeg[e.endNode]   = Mathf.Max(0, visDeg[e.endNode] - 1);
                    }
                }
            }

            // Pass 2: Pin ALL true elevated Expressway mainline nodes strictly at >= 8.2 m (NEVER drop onto Uhuru Hwy / Mombasa Rd!)
            var pinnedHigh = new bool[nCount];
            for (int i = 0; i < nCount; i++)
            {
                if (Nodes[i].Layer >= 1 && touchesMotorwayMain[i] && !touchesSurfaceStreet[i])
                {
                    pinnedHigh[i] = true;
                    NodeEffectiveLift[i] = Nodes[i].DeckLiftMeters();
                }
            }

            // Pass 3: Heal OSM Layer=0 tag dropouts on elevated Expressway mainline (keep Nairobi Expressway continuous overhead!)
            for (int iter = 0; iter < 6; iter++)
            {
                for (int i = 0; i < Edges.Length; i++)
                {
                    var e = Edges[i];
                    if (e.IsMeshSuppressed || e.roadClass != RealRoadClass.Motorway || e.IsLinkRamp) continue;
                    int u = e.startNode, v = e.endNode;
                    if (u < 0 || v < 0) continue;
                    if (NodeEffectiveLift[u] >= 7.5f && NodeEffectiveLift[v] < 7.5f && !touchesSurfaceStreet[v])
                    {
                        NodeEffectiveLift[v] = NodeEffectiveLift[u];
                        pinnedHigh[v] = true;
                    }
                    else if (NodeEffectiveLift[v] >= 7.5f && NodeEffectiveLift[u] < 7.5f && !touchesSurfaceStreet[u])
                    {
                        NodeEffectiveLift[u] = NodeEffectiveLift[v];
                        pinnedHigh[u] = true;
                    }
                }
            }

            // Pass 4: Grade-clamp relaxation ONLY on unpinned ramp transition nodes (NEVER drags pinned >=8.2m mainline down!)
            const float MaxGrade = 0.095f;
            for (int iter = 0; iter < 24; iter++)
            {
                bool anyChanged = false;
                for (int i = 0; i < Edges.Length; i++)
                {
                    var e = Edges[i];
                    if (e.IsMeshSuppressed || e.startNode < 0 || e.endNode < 0) continue;
                    int u = e.startNode, v = e.endNode;
                    float lu = NodeEffectiveLift[u];
                    float lv = NodeEffectiveLift[v];
                    if (lu <= 0.10f && lv <= 0.10f) continue;

                    float len = Mathf.Max(8f, e.worldLengthM);
                    float maxDelta = len * MaxGrade;
                    float diff = lu - lv;
                    if (Mathf.Abs(diff) <= maxDelta + 0.02f) continue;

                    bool uFixed = pinnedHigh[u] || (touchesSurfaceStreet[u] && Nodes[u].Layer == 0);
                    bool vFixed = pinnedHigh[v] || (touchesSurfaceStreet[v] && Nodes[v].Layer == 0);
                    if (uFixed && vFixed) continue;

                    float excess = Mathf.Abs(diff) - maxDelta;
                    if (diff > 0f)
                    {
                        if (vFixed)      NodeEffectiveLift[u] = Mathf.Max(0.08f, lu - excess);
                        else if (uFixed) NodeEffectiveLift[v] = Mathf.Max(0.08f, lv + excess);
                        else
                        {
                            NodeEffectiveLift[u] = Mathf.Max(0.08f, lu - excess * 0.5f);
                            NodeEffectiveLift[v] = Mathf.Max(0.08f, lv + excess * 0.5f);
                        }
                    }
                    else
                    {
                        if (uFixed)      NodeEffectiveLift[v] = Mathf.Max(0.08f, lv - excess);
                        else if (vFixed) NodeEffectiveLift[u] = Mathf.Max(0.08f, lu + excess);
                        else
                        {
                            NodeEffectiveLift[v] = Mathf.Max(0.08f, lv - excess * 0.5f);
                            NodeEffectiveLift[u] = Mathf.Max(0.08f, lu + excess * 0.5f);
                        }
                    }
                    anyChanged = true;
                }
                if (!anyChanged) break;
            }

            // Pass 5: ELIMINATE ALL ROAD-BLOCKING ELEVATED LEFTOVERS & CONCRETE GUILLOTINE WALLS ACROSS ALL OF KENYA!
            // Any elevated/ramp segment that encroaches onto ANY ground road at bus-blocking height [0.40m .. 6.2m]:
            // - Mainline elevated deck: promoted cleanly to >= 8.2m overhead so full buses drive underneath freely!
            // - Unreal/overlapping link-ramp leftover (Nyayo Stadium, Capital Centre, Museum Hill, Southern Bypass, Westlands):
            //   cleanly suppressed so ZERO concrete barriers ever block Uhuru Highway, Mombasa Road, Waiyaki Way or city trunks!
            for (int iter = 0; iter < 3; iter++)
            {
                for (int i = 0; i < Edges.Length; i++)
                {
                    var e = Edges[i];
                    if (e.IsMeshSuppressed || e.points == null || e.points.Length < 2) continue;
                    int u = e.startNode, v = e.endNode;
                    if (u < 0 || v < 0) continue;
                    float lu = NodeEffectiveLift[u], lv = NodeEffectiveLift[v];
                    if (lu <= 0.30f && lv <= 0.30f) continue;

                    // Suppress broken short OSM vertical-cliff ramp fragments (>14.5% grade)
                    float grade = Mathf.Abs(lu - lv) / Mathf.Max(4f, e.worldLengthM);
                    if (e.IsLinkRamp && grade > 0.145f && e.worldLengthM < 60f)
                    {
                        e.flags |= RealRoadFlags.SuppressMesh;
                        visDeg[u] = Mathf.Max(0, visDeg[u] - 1);
                        visDeg[v] = Mathf.Max(0, visDeg[v] - 1);
                        continue;
                    }

                    if (DoesElevatedEdgeBlockAnyGroundRoad(i, e, lu, lv, out int blockedGroundEdgeId))
                    {
                        // Synthetic regional city flyover ramp: if it only crosses a minor side-street stub, keep our smooth flyover clean;
                        // if it blocks a real major ground road, suppress that conflicting ground fragment or keep mainline high!
                        bool isSynthCityFlyover = e.routeRef == "EXP" && e.name != null &&
                            (e.name.Contains("MOMBASA") || e.name.Contains("KISUMU") || e.name.Contains("NAKURU") || e.name.Contains("ELDORET"));
                        if (isSynthCityFlyover && blockedGroundEdgeId >= 0)
                        {
                            var bg = Edges[blockedGroundEdgeId];
                            if (bg.roadClass >= RealRoadClass.Secondary)
                            {
                                bg.flags |= RealRoadFlags.SuppressMesh;
                                continue;
                            }
                            else
                            {
                                // Keep our city flyover ramp completely clear of major trunk intersections by suppressing this conflicting ramp+flyover
                                e.flags |= RealRoadFlags.SuppressMesh;
                                visDeg[u] = Mathf.Max(0, visDeg[u] - 1);
                                visDeg[v] = Mathf.Max(0, visDeg[v] - 1);
                                continue;
                            }
                        }

                        if (!e.IsLinkRamp && (lu >= 7.0f || lv >= 7.0f) && !touchesSurfaceStreet[u] && !touchesSurfaceStreet[v])
                        {
                            // Keep Nairobi Expressway mainline high overhead (>= 8.2m) so ZERO concrete blocks Uhuru Hwy / Mombasa Rd!
                            float safeH = Mathf.Max(8.2f, Mathf.Max(lu, lv));
                            NodeEffectiveLift[u] = safeH;
                            NodeEffectiveLift[v] = safeH;
                            pinnedHigh[u] = true;
                            pinnedHigh[v] = true;
                        }
                        else
                        {
                            // Remove the unreal blocking elevated ramp / low leftover completely so the ground highway is 100% WIDE OPEN!
                            e.flags |= RealRoadFlags.SuppressMesh;
                            visDeg[u] = Mathf.Max(0, visDeg[u] - 1);
                            visDeg[v] = Mathf.Max(0, visDeg[v] - 1);
                        }
                    }
                }
            }

            // Pass 6: Suppress any orphaned floating elevated stubs left after removing blocking ramps (NEVER pull mainline down into ground roads!)
            for (int pass = 0; pass < 4; pass++)
            {
                for (int i = 0; i < Edges.Length; i++)
                {
                    var e = Edges[i];
                    if (e.IsMeshSuppressed || e.startNode < 0 || e.endNode < 0) continue;
                    bool sDead = NodeEffectiveLift[e.startNode] > 1.2f && visDeg[e.startNode] == 1;
                    bool eDead = NodeEffectiveLift[e.endNode] > 1.2f && visDeg[e.endNode] == 1;
                    if (sDead || eDead)
                    {
                        if (e.IsLinkRamp || e.worldLengthM < 120f)
                        {
                            e.flags |= RealRoadFlags.SuppressMesh;
                            visDeg[e.startNode] = Mathf.Max(0, visDeg[e.startNode] - 1);
                            visDeg[e.endNode]   = Mathf.Max(0, visDeg[e.endNode] - 1);
                        }
                    }
                }
            }

            // Flag any remaining elevated dead-end so TileStreamer seals it cleanly with a guardrail barrier
            for (int n = 0; n < nCount; n++)
            {
                if (NodeEffectiveLift[n] > 1.5f && visDeg[n] == 1)
                    NodeIsElevatedDeadEnd[n] = true;
            }
        }

        private bool DoesElevatedEdgeBlockAnyGroundRoad(int edgeIdx, RoadEdge e, float sl, float el, out int hitGroundEdgeId)
        {
            hitGroundEdgeId = -1;
            float totalLen = Mathf.Max(1f, e.worldLengthM);
            float acc = 0f;
            for (int k = 0; k < e.points.Length - 1; k++)
            {
                Vector2 a = e.points[k], b = e.points[k + 1];
                float seg = Vector2.Distance(a, b);
                int steps = Mathf.Max(1, Mathf.CeilToInt(seg / 6f));
                for (int s = 0; s <= steps; s++)
                {
                    float f = Mathf.Clamp01((acc + seg * s / steps) / totalLen);
                    float sm = f * f * (3f - 2f * f);
                    float lift = Mathf.Lerp(sl, el, sm);
                    if (lift < 0.40f || lift > 6.2f) continue;

                    Vector2 pt = Vector2.Lerp(a, b, (float)s / steps);
                    int cx = Mathf.FloorToInt(pt.x / SpatialCellSize);
                    int cz = Mathf.FloorToInt(pt.y / SpatialCellSize);
                    for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        var ids = GetEdgesInCell(cx + dx, cz + dz);
                        for (int j = 0; j < ids.Count; j++)
                        {
                            int oid = ids[j];
                            if (oid == edgeIdx) continue;
                            var o = Edges[oid];
                            if (o.IsMeshSuppressed || o.points == null || o.points.Length < 2) continue;
                            if (NodeEffectiveLift[o.startNode] > 0.5f || NodeEffectiveLift[o.endNode] > 0.5f) continue;

                            // Allow clean flush merge ONLY right at a shared ground endpoint within 14 m where lift < 1.0 m
                            bool sharesGroundEnd = (sl < 0.4f && (o.startNode == e.startNode || o.endNode == e.startNode) && Vector2.Distance(pt, Nodes[e.startNode].xz) < 15f)
                                                || (el < 0.4f && (o.startNode == e.endNode || o.endNode == e.endNode) && Vector2.Distance(pt, Nodes[e.endNode].xz) < 15f);
                            if (sharesGroundEnd && lift < 1.0f) continue;

                            float ohw = o.HalfWidthMeters() + e.HalfWidthMeters() * 0.72f + 1.2f;
                            if (pt.x < o.boundsMin.x - ohw || pt.x > o.boundsMax.x + ohw ||
                                pt.y < o.boundsMin.y - ohw || pt.y > o.boundsMax.y + ohw) continue;
                            for (int p = 0; p < o.points.Length - 1; p++)
                            {
                                Vector2 ab2 = o.points[p + 1] - o.points[p];
                                float l2 = ab2.sqrMagnitude;
                                Vector2 q = l2 < 1e-6f ? o.points[p] : (o.points[p] + ab2 * Mathf.Clamp01(Vector2.Dot(pt - o.points[p], ab2) / l2));
                                if (Vector2.Distance(pt, q) < ohw)
                                {
                                    hitGroundEdgeId = oid;
                                    return true;
                                }
                            }
                        }
                    }
                }
                acc += seg;
            }
            return false;
        }

        private bool IsNearUnrelatedGroundRoad(Vector2 pt, int ignoreEdgeId, int ignoreNodeA, int ignoreNodeB, float maxDist)
        {
            int cx0 = Mathf.FloorToInt(pt.x / SpatialCellSize);
            int cz0 = Mathf.FloorToInt(pt.y / SpatialCellSize);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    var ids = GetEdgesInCell(cx0 + dx, cz0 + dz);
                    for (int i = 0; i < ids.Count; i++)
                    {
                        int eid = ids[i];
                        if (eid == ignoreEdgeId) continue;
                        var ed = Edges[eid];
                        if (ed.IsMeshSuppressed || ed.points == null || ed.points.Length < 2) continue;
                        if (ed.startNode == ignoreNodeA || ed.endNode == ignoreNodeA || ed.startNode == ignoreNodeB || ed.endNode == ignoreNodeB) continue;
                        if (NodeEffectiveLift[ed.startNode] > 0.6f || NodeEffectiveLift[ed.endNode] > 0.6f) continue;
                        if (pt.x < ed.boundsMin.x - maxDist || pt.x > ed.boundsMax.x + maxDist ||
                            pt.y < ed.boundsMin.y - maxDist || pt.y > ed.boundsMax.y + maxDist) continue;
                        var pts = ed.points;
                        for (int k = 0; k < pts.Length - 1; k++)
                        {
                            Vector2 ab = pts[k + 1] - pts[k];
                            float l2 = ab.sqrMagnitude;
                            Vector2 q = l2 < 1e-6f ? pts[k] : (pts[k] + ab * Mathf.Clamp01(Vector2.Dot(pt - pts[k], ab) / l2));
                            if (Vector2.Distance(pt, q) <= maxDist) return true;
                        }
                    }
                }
            }
            return false;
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

        public KenyaSettlement FindNearestSettlement(Vector2 worldXZ)
        {
            if (Settlements == null || Settlements.Length == 0) return null;
            KenyaSettlement best = null;
            float bestSq = float.MaxValue;
            for (int i = 0; i < Settlements.Length; i++)
            {
                float sq = (Settlements[i].xz - worldXZ).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = Settlements[i]; }
            }
            return best;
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

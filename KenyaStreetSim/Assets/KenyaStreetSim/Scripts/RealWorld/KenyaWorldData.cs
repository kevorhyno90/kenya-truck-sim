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

    public struct RoadNode
    {
        public Vector2 xz;
        public float elevationM;
        public byte flags;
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
        public bool IsRoundabout => (flags & RealRoadFlags.Roundabout) != 0;

        public float HalfWidthMeters()
        {
            float laneW = roadClass switch
            {
                RealRoadClass.Motorway => 3.75f,
                RealRoadClass.Trunk => 3.65f,
                RealRoadClass.Primary => 3.5f,
                RealRoadClass.Secondary => 3.3f,
                RealRoadClass.UrbanArterial => 3.4f,
                _ => 3.0f,
            };
            int n = Math.Max(2, (int)lanes);
            float shoulder = roadClass <= RealRoadClass.Primary ? 1.5f : 0.7f;
            return n * laneW * 0.5f + shoulder;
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

        // Graph adjacency: node -> list of (edgeIndex, neighborNode, forward)
        public struct AdjEntry
        {
            public int edgeIndex;
            public int toNode;
            public bool forward;
        }
        public List<AdjEntry>[] Adjacency { get; private set; }

        // 512m spatial grid over road edges for fast tile streaming & map culling
        public const float SpatialCellSize = 512f;
        private readonly Dictionary<long, List<int>> edgeGrid = new Dictionary<long, List<int>>();
        private readonly Dictionary<long, List<int>> poiGrid = new Dictionary<long, List<int>>();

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
                if (version != 1)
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

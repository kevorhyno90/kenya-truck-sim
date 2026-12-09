using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Authoritative ground-truth OpenStreetMap + 30m AWS Terrarium SRTM elevation dataset
    /// for Real Nairobi (1:1 true meters centered on KICC -1.28840, 36.82320).
    /// Reads KenyaStreetSim/Assets/StreamingAssets/NairobiOSM/nairobi_osm_real.bin in &lt; 0.1s.
    /// </summary>
    public sealed class NairobiOsmData
    {
        [Flags]
        public enum RoadFlags : byte
        {
            None       = 0,
            Oneway     = 1 << 0,
            Bridge     = 1 << 1,
            Tunnel     = 1 << 2,
            Roundabout = 1 << 3,
            Expressway = 1 << 4,
        }

        public struct OsmRoad
        {
            public string name;
            public byte roadClass; // 0=motorway,1=mw_link,2=trunk,3=trunk_link,4=primary,5=pri_link,6=secondary,7=tertiary,8=residential,9=service
            public RoadFlags flags;
            public byte lanes;
            public sbyte layer;
            public Vector2[] pts;
            public Bounds bounds;

            public float HalfWidth
            {
                get
                {
                    bool oneway = (flags & RoadFlags.Oneway) != 0;
                    float laneW = roadClass <= 3 ? 3.55f : (roadClass <= 6 ? 3.30f : 3.05f);
                    int l = Mathf.Max(1, (int)lanes);
                    float w = l * laneW;
                    if (!oneway && l < 2) w = 2f * laneW;
                    if (roadClass == 0) w = Mathf.Max(w, 8.8f);      // Expressway carriageway
                    else if (roadClass == 1) w = Mathf.Max(w, 6.2f); // Expressway ramp
                    else if (roadClass == 2) w = Mathf.Max(w, 7.6f); // Dual carriageway trunk
                    else if (roadClass <= 5) w = Mathf.Max(w, 6.8f); // Primary CBD avenues
                    else if (roadClass == 6) w = Mathf.Max(w, 6.2f); // Secondary
                    else if (roadClass == 7) w = Mathf.Max(w, 5.4f); // Tertiary
                    else w = Mathf.Max(w, 4.6f);                     // Side streets
                    return Mathf.Clamp(w * 0.5f, 2.3f, 8.2f);
                }
            }
        }

        public struct OsmBuilding
        {
            public float height;
            public byte style;     // 0=GlassTower,1=CbdOffice,2=CommercialArcade,3=Apartment,4=Godown
            public bool hasShopfront;
            public Vector2[] pts;
            public Vector2 center;
        }

        public struct OsmWaterway
        {
            public string name;
            public float width;
            public Vector2[] pts;
        }

        public struct OsmPark
        {
            public string name;
            public byte kind; // 0=park/lawn, 1=forest/wood, 2=golf
            public Vector2[] pts;
            public Vector2 minXZ, maxXZ;
        }

        public struct OsmRunway
        {
            public string name;
            public float width;
            public Vector2[] pts;
        }

        public struct OsmPoi
        {
            public string name;
            public byte kind; // 1=bus,2=market,3=supermarket/mall,4=fuel,5=suburb,6=landmark
            public Vector2 pos;
        }

        public static NairobiOsmData Cached { get; private set; }

        public float originLat, originLon;
        public float xMin, xMax, zMin, zMax;
        public float elevRef;

        public int elevNx, elevNz;
        public float elevX0, elevX1, elevZ0, elevZ1;
        public float[] elevGrid;

        public readonly List<OsmRoad> roads = new List<OsmRoad>(6000);
        public readonly List<OsmBuilding> buildings = new List<OsmBuilding>(20000);
        public readonly List<Vector2[]> waterPolys = new List<Vector2[]>(64);
        public readonly List<OsmWaterway> waterways = new List<OsmWaterway>(128);
        public readonly List<OsmPark> parks = new List<OsmPark>(256);
        public readonly List<OsmRunway> runways = new List<OsmRunway>(32);
        public readonly List<Vector2[]> railways = new List<Vector2[]>(64);
        public readonly List<OsmPoi> pois = new List<OsmPoi>(1024);

        // Fast spatial grid for instant road queries & river carving (cell = 200 m)
        private const float CellSize = 200f;
        private int gridCols, gridRows;
        private List<int>[] roadCells;
        private List<int>[] waterCells;

        public static string BinPath => Path.Combine(Application.streamingAssetsPath, "NairobiOSM", "nairobi_osm_real.bin");

        public static bool ExistsOnDisk => File.Exists(BinPath);

        public static NairobiOsmData LoadOrGet(bool forceReload = false)
        {
            if (Cached != null && !forceReload) return Cached;
            if (!File.Exists(BinPath)) return null;
            var d = new NairobiOsmData();
            d.LoadFromFile(BinPath);
            Cached = d;
            return d;
        }

        private void LoadFromFile(string path)
        {
            using (var fs = File.OpenRead(path))
            using (var br = new BinaryReader(fs, Encoding.UTF8))
            {
                string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
                if (magic != "NBI1") throw new InvalidDataException($"Invalid Nairobi OSM binary magic: {magic}");
                uint ver = br.ReadUInt32();
                if (ver != 1) throw new InvalidDataException($"Unsupported Nairobi OSM version: {ver}");

                originLat = br.ReadSingle();
                originLon = br.ReadSingle();
                xMin = br.ReadSingle();
                xMax = br.ReadSingle();
                zMin = br.ReadSingle();
                zMax = br.ReadSingle();
                elevRef = br.ReadSingle();

                // 1. SRTM Elevation Grid
                elevNx = (int)br.ReadUInt32();
                elevNz = (int)br.ReadUInt32();
                elevX0 = br.ReadSingle();
                elevX1 = br.ReadSingle();
                elevZ0 = br.ReadSingle();
                elevZ1 = br.ReadSingle();
                elevGrid = new float[elevNx * elevNz];
                for (int i = 0; i < elevGrid.Length; i++) elevGrid[i] = br.ReadSingle();

                // 2. Roads
                uint rCount = br.ReadUInt32();
                roads.Capacity = (int)rCount;
                for (uint i = 0; i < rCount; i++)
                {
                    string name = ReadStr(br);
                    byte cls = br.ReadByte();
                    var flags = (RoadFlags)br.ReadByte();
                    byte lanes = br.ReadByte();
                    sbyte layer = br.ReadSByte();
                    ushort nPts = br.ReadUInt16();
                    var pts = new Vector2[nPts];
                    Vector2 mn = new Vector2(float.MaxValue, float.MaxValue);
                    Vector2 mx = new Vector2(float.MinValue, float.MinValue);
                    for (int k = 0; k < nPts; k++)
                    {
                        float x = br.ReadSingle();
                        float z = br.ReadSingle();
                        pts[k] = new Vector2(x, z);
                        if (x < mn.x) mn.x = x; if (x > mx.x) mx.x = x;
                        if (z < mn.y) mn.y = z; if (z > mx.y) mx.y = z;
                    }
                    var b = new Bounds(new Vector3((mn.x + mx.x) * 0.5f, 0f, (mn.y + mx.y) * 0.5f),
                                       new Vector3(mx.x - mn.x + 24f, 40f, mx.y - mn.y + 24f));
                    roads.Add(new OsmRoad { name = name, roadClass = cls, flags = flags, lanes = lanes, layer = layer, pts = pts, bounds = b });
                }

                // 3. Buildings
                uint bCount = br.ReadUInt32();
                buildings.Capacity = (int)bCount;
                for (uint i = 0; i < bCount; i++)
                {
                    float h = br.ReadSingle();
                    byte style = br.ReadByte();
                    bool shop = br.ReadByte() != 0;
                    ushort nPts = br.ReadUInt16();
                    var pts = new Vector2[nPts];
                    Vector2 sum = Vector2.zero;
                    for (int k = 0; k < nPts; k++)
                    {
                        float x = br.ReadSingle();
                        float z = br.ReadSingle();
                        pts[k] = new Vector2(x, z);
                        sum += pts[k];
                    }
                    buildings.Add(new OsmBuilding { height = h, style = style, hasShopfront = shop, pts = pts, center = nPts > 0 ? sum / nPts : Vector2.zero });
                }

                // 4. Water Polygons
                uint wpCount = br.ReadUInt32();
                for (uint i = 0; i < wpCount; i++)
                {
                    ushort nPts = br.ReadUInt16();
                    var pts = new Vector2[nPts];
                    for (int k = 0; k < nPts; k++) pts[k] = new Vector2(br.ReadSingle(), br.ReadSingle());
                    waterPolys.Add(pts);
                }

                // 5. Waterways
                uint wwCount = br.ReadUInt32();
                for (uint i = 0; i < wwCount; i++)
                {
                    string name = ReadStr(br);
                    float w = br.ReadSingle();
                    ushort nPts = br.ReadUInt16();
                    var pts = new Vector2[nPts];
                    for (int k = 0; k < nPts; k++) pts[k] = new Vector2(br.ReadSingle(), br.ReadSingle());
                    waterways.Add(new OsmWaterway { name = name, width = w, pts = pts });
                }

                // 6. Parks
                uint pkCount = br.ReadUInt32();
                for (uint i = 0; i < pkCount; i++)
                {
                    string name = ReadStr(br);
                    byte kind = br.ReadByte();
                    ushort nPts = br.ReadUInt16();
                    var pts = new Vector2[nPts];
                    Vector2 mn = new Vector2(float.MaxValue, float.MaxValue);
                    Vector2 mx = new Vector2(float.MinValue, float.MinValue);
                    for (int k = 0; k < nPts; k++)
                    {
                        float x = br.ReadSingle();
                        float z = br.ReadSingle();
                        pts[k] = new Vector2(x, z);
                        if (x < mn.x) mn.x = x; if (x > mx.x) mx.x = x;
                        if (z < mn.y) mn.y = z; if (z > mx.y) mx.y = z;
                    }
                    parks.Add(new OsmPark { name = name, kind = kind, pts = pts, minXZ = mn, maxXZ = mx });
                }

                // 7. Runways
                uint rwCount = br.ReadUInt32();
                for (uint i = 0; i < rwCount; i++)
                {
                    string name = ReadStr(br);
                    float w = br.ReadSingle();
                    ushort nPts = br.ReadUInt16();
                    var pts = new Vector2[nPts];
                    for (int k = 0; k < nPts; k++) pts[k] = new Vector2(br.ReadSingle(), br.ReadSingle());
                    runways.Add(new OsmRunway { name = name, width = w, pts = pts });
                }

                // 8. Railways
                uint rlCount = br.ReadUInt32();
                for (uint i = 0; i < rlCount; i++)
                {
                    ushort nPts = br.ReadUInt16();
                    var pts = new Vector2[nPts];
                    for (int k = 0; k < nPts; k++) pts[k] = new Vector2(br.ReadSingle(), br.ReadSingle());
                    railways.Add(pts);
                }

                // 9. POIs
                uint poiCount = br.ReadUInt32();
                for (uint i = 0; i < poiCount; i++)
                {
                    string name = ReadStr(br);
                    byte kind = br.ReadByte();
                    float x = br.ReadSingle();
                    float z = br.ReadSingle();
                    pois.Add(new OsmPoi { name = name, kind = kind, pos = new Vector2(x, z) });
                }
            }

            BuildSpatialIndex();
        }

        private static string ReadStr(BinaryReader br)
        {
            ushort len = br.ReadUInt16();
            if (len == 0) return string.Empty;
            return Encoding.UTF8.GetString(br.ReadBytes(len));
        }

        private void BuildSpatialIndex()
        {
            gridCols = Mathf.Max(1, Mathf.CeilToInt((xMax - xMin) / CellSize));
            gridRows = Mathf.Max(1, Mathf.CeilToInt((zMax - zMin) / CellSize));
            roadCells = new List<int>[gridCols * gridRows];
            waterCells = new List<int>[gridCols * gridRows];

            for (int i = 0; i < roads.Count; i++)
            {
                var b = roads[i].bounds;
                int c0 = Mathf.Clamp(Mathf.FloorToInt((b.min.x - xMin) / CellSize), 0, gridCols - 1);
                int c1 = Mathf.Clamp(Mathf.FloorToInt((b.max.x - xMin) / CellSize), 0, gridCols - 1);
                int r0 = Mathf.Clamp(Mathf.FloorToInt((b.min.z - zMin) / CellSize), 0, gridRows - 1);
                int r1 = Mathf.Clamp(Mathf.FloorToInt((b.max.z - zMin) / CellSize), 0, gridRows - 1);
                for (int r = r0; r <= r1; r++)
                {
                    for (int c = c0; c <= c1; c++)
                    {
                        int idx = r * gridCols + c;
                        if (roadCells[idx] == null) roadCells[idx] = new List<int>(8);
                        roadCells[idx].Add(i);
                    }
                }
            }

            for (int i = 0; i < waterways.Count; i++)
            {
                var pts = waterways[i].pts;
                Vector2 mn = new Vector2(float.MaxValue, float.MaxValue);
                Vector2 mx = new Vector2(float.MinValue, float.MinValue);
                for (int k = 0; k < pts.Length; k++)
                {
                    if (pts[k].x < mn.x) mn.x = pts[k].x; if (pts[k].x > mx.x) mx.x = pts[k].x;
                    if (pts[k].y < mn.y) mn.y = pts[k].y; if (pts[k].y > mx.y) mx.y = pts[k].y;
                }
                int c0 = Mathf.Clamp(Mathf.FloorToInt((mn.x - 30f - xMin) / CellSize), 0, gridCols - 1);
                int c1 = Mathf.Clamp(Mathf.FloorToInt((mx.x + 30f - xMin) / CellSize), 0, gridCols - 1);
                int r0 = Mathf.Clamp(Mathf.FloorToInt((mn.y - 30f - zMin) / CellSize), 0, gridRows - 1);
                int r1 = Mathf.Clamp(Mathf.FloorToInt((mx.y + 30f - zMin) / CellSize), 0, gridRows - 1);
                for (int r = r0; r <= r1; r++)
                {
                    for (int c = c0; c <= c1; c++)
                    {
                        int idx = r * gridCols + c;
                        if (waterCells[idx] == null) waterCells[idx] = new List<int>(4);
                        waterCells[idx].Add(i);
                    }
                }
            }
        }

        /// <summary>Bilinearly samples real smoothed Nairobi SRTM terrain elevation in Unity meters (relative to 1640m ASL).</summary>
        public float SampleBaseElevation(float x, float z)
        {
            if (elevGrid == null || elevGrid.Length == 0) return 20f;
            float u = Mathf.Clamp01((x - elevX0) / Mathf.Max(1f, elevX1 - elevX0)) * (elevNx - 1);
            float v = Mathf.Clamp01((z - elevZ0) / Mathf.Max(1f, elevZ1 - elevZ0)) * (elevNz - 1);
            int ix0 = Mathf.Clamp(Mathf.FloorToInt(u), 0, elevNx - 2);
            int iz0 = Mathf.Clamp(Mathf.FloorToInt(v), 0, elevNz - 2);
            float fx = u - ix0;
            float fz = v - iz0;
            float e00 = elevGrid[iz0 * elevNx + ix0];
            float e10 = elevGrid[iz0 * elevNx + ix0 + 1];
            float e01 = elevGrid[(iz0 + 1) * elevNx + ix0];
            float e11 = elevGrid[(iz0 + 1) * elevNx + ix0 + 1];
            return Mathf.Lerp(Mathf.Lerp(e00, e10, fx), Mathf.Lerp(e01, e11, fx), fz);
        }

        /// <summary>Returns natural recessed riverbank depth (0..3.4 m) for real Nairobi/Mathare/Ngong rivers.</summary>
        public float SampleRiverCarveDepth(float x, float z)
        {
            if (waterCells == null) return 0f;
            int c = Mathf.Clamp(Mathf.FloorToInt((x - xMin) / CellSize), 0, gridCols - 1);
            int r = Mathf.Clamp(Mathf.FloorToInt((z - zMin) / CellSize), 0, gridRows - 1);
            var list = waterCells[r * gridCols + c];
            if (list == null) return 0f;

            Vector2 p = new Vector2(x, z);
            float maxCarve = 0f;
            for (int i = 0; i < list.Count; i++)
            {
                var ww = waterways[list[i]];
                float halfW = ww.width * 0.5f;
                float bankOuter = halfW + 14f;
                float bestD2 = bankOuter * bankOuter;
                for (int k = 0; k < ww.pts.Length - 1; k++)
                {
                    float d2 = DistSqToSeg(p, ww.pts[k], ww.pts[k + 1]);
                    if (d2 < bestD2) bestD2 = d2;
                }
                if (bestD2 < bankOuter * bankOuter)
                {
                    float d = Mathf.Sqrt(bestD2);
                    float t = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(halfW * 0.7f, bankOuter, d));
                    float carve = t * 3.1f;
                    if (carve > maxCarve) maxCarve = carve;
                }
            }
            return maxCarve;
        }

        /// <summary>Terrain height including carved natural river channels.</summary>
        public float SampleTerrainHeight(float x, float z)
        {
            return SampleBaseElevation(x, z) - SampleRiverCarveDepth(x, z);
        }

        /// <summary>True if (x, z) lies inside or within pad meters of any real road carriageway.</summary>
        public bool IsNearRoad(float x, float z, float padMeters, out float minDist)
        {
            minDist = 9999f;
            if (roadCells == null) return false;
            int c = Mathf.Clamp(Mathf.FloorToInt((x - xMin) / CellSize), 0, gridCols - 1);
            int r = Mathf.Clamp(Mathf.FloorToInt((z - zMin) / CellSize), 0, gridRows - 1);
            var list = roadCells[r * gridCols + c];
            if (list == null) return false;

            Vector2 p = new Vector2(x, z);
            for (int i = 0; i < list.Count; i++)
            {
                var rd = roads[list[i]];
                float thresh = rd.HalfWidth + padMeters;
                float t2 = thresh * thresh;
                for (int k = 0; k < rd.pts.Length - 1; k++)
                {
                    float d2 = DistSqToSeg(p, rd.pts[k], rd.pts[k + 1]);
                    if (d2 < minDist * minDist) minDist = Mathf.Sqrt(d2);
                    if (d2 <= t2) return true;
                }
            }
            return false;
        }

        /// <summary>Finds nearest real OSM road for live HUD Street Name, Lane Name, Reset Pose & GPS.</summary>
        public bool QueryNearestRoad(Vector3 worldPos, out OsmRoad bestRoad, out Vector3 snappedPos, out Vector3 tangent, out float lateralOffset, out float distMeters)
        {
            return QueryNearestRoadFiltered(worldPos, 9, false, null, out bestRoad, out snappedPos, out tangent, out lateralOffset, out distMeters, excludeElevated: false);
        }

        /// <summary>Filtered real OSM road query (e.g., wide arterials only, elevated Expressway only, ground-only, or matching street name).</summary>
        public bool QueryNearestRoadFiltered(
            Vector3 worldPos,
            int maxRoadClass,
            bool requireElevated,
            string preferNameContains,
            out OsmRoad bestRoad,
            out Vector3 snappedPos,
            out Vector3 tangent,
            out float lateralOffset,
            out float distMeters,
            bool excludeElevated = false)
        {
            bestRoad = default;
            snappedPos = worldPos;
            tangent = Vector3.forward;
            lateralOffset = 0f;
            distMeters = 9999f;
            if (roadCells == null) return false;

            int c0 = Mathf.Clamp(Mathf.FloorToInt((worldPos.x - xMin) / CellSize), 0, gridCols - 1);
            int r0 = Mathf.Clamp(Mathf.FloorToInt((worldPos.z - zMin) / CellSize), 0, gridRows - 1);
            Vector2 p = new(worldPos.x, worldPos.z);
            float bestScore = float.MaxValue;
            bool found = false;
            int searchRad = requireElevated || !string.IsNullOrEmpty(preferNameContains) ? 2 : 1;

            for (int dr = -searchRad; dr <= searchRad; dr++)
            {
                int rr = r0 + dr;
                if (rr < 0 || rr >= gridRows) continue;
                for (int dc = -searchRad; dc <= searchRad; dc++)
                {
                    int cc = c0 + dc;
                    if (cc < 0 || cc >= gridCols) continue;
                    var list = roadCells[rr * gridCols + cc];
                    if (list == null) continue;
                    for (int i = 0; i < list.Count; i++)
                    {
                        var rd = roads[list[i]];
                        if (rd.roadClass > maxRoadClass) continue;
                        bool isExp = (rd.flags & RoadFlags.Expressway) != 0;
                        bool isBr = (rd.flags & RoadFlags.Bridge) != 0;
                        bool isExpMain = isExp && rd.roadClass == 0 && (isBr || rd.layer >= 1);
                        bool isElev = isExpMain || ((rd.roadClass == 2 || rd.roadClass == 4) && (rd.layer >= 1 || isBr)) || rd.layer >= 1;
                        if (requireElevated && !isExpMain) continue;
                        if (excludeElevated && (isElev || isExp || rd.roadClass == 1 || (rd.roadClass == 3 && isBr))) continue;

                        bool nameMatch = !string.IsNullOrEmpty(preferNameContains)
                                      && !string.IsNullOrEmpty(rd.name)
                                      && rd.name.IndexOf(preferNameContains, System.StringComparison.OrdinalIgnoreCase) >= 0;

                        for (int k = 0; k < rd.pts.Length - 1; k++)
                        {
                            Vector2 a = rd.pts[k], b = rd.pts[k + 1];
                            Vector2 ab = b - a;
                            float l2 = ab.sqrMagnitude;
                            if (l2 < 0.01f) continue;
                            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
                            Vector2 q = a + ab * t;
                            float d = Vector2.Distance(p, q);
                            float lift = isExpMain ? (rd.layer >= 2 ? 11.2f : 7.2f) : (isElev ? 5.6f : 0f);
                            float roadY = SampleBaseElevation(q.x, q.y) + lift + 0.34f;
                            float dy = Mathf.Abs(worldPos.y - roadY);
                            float score = d + dy * 1.4f - (nameMatch ? 45f : 0f);
                            if (score < bestScore)
                            {
                                bestScore = score;
                                found = true;
                                bestRoad = rd;
                                distMeters = d;
                                snappedPos = new Vector3(q.x, roadY, q.y);
                                Vector2 dir = ab.normalized;
                                tangent = new Vector3(dir.x, 0f, dir.y);
                                Vector2 right = new Vector2(dir.y, -dir.x);
                                lateralOffset = Vector2.Dot(p - q, right);
                            }
                        }
                    }
                }
            }
            return found;
        }

        public static float DistSqToSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float l2 = ab.sqrMagnitude;
            if (l2 < 1e-6f) return (p - a).sqrMagnitude;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
            Vector2 q = a + ab * t;
            return (p - q).sqrMagnitude;
        }

        public static bool PointInPolygon(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            int n = poly.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                if (((poly[i].y > p.y) != (poly[j].y > p.y)) &&
                    (p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y + 1e-6f) + poly[i].x))
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        public Vector2 LatLonToXZ(float lat, float lon)
        {
            float mLon = 111320f * Mathf.Cos(originLat * Mathf.Deg2Rad);
            return new Vector2((lon - originLon) * mLon, (lat - originLat) * 110574f);
        }
    }
}

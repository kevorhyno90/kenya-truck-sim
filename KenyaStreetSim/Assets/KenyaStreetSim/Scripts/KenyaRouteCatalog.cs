using System.Collections.Generic;
using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Authentic Long-Distance Kenyan Coach Routes Catalog across all 46 Kenyan Towns & 15 Highways.
    /// Supports realistic Kenyan departure schedules (e.g., Mombasa-bound buses depart at 16:30 / 4:30 PM
    /// so night falls along the highway and dawn breaks approaching Mombasa in the morning!).
    /// </summary>
    public static class KenyaRouteCatalog
    {
        public enum RouteKind
        {
            BusPassenger,
            FrrParcelCargo,
            GrandKenyaTour
        }

        public struct RouteDef
        {
            public int id;
            public string shortName;
            public string fullTitle;
            public string highwaySummary;
            public RouteKind kind;
            public int[] stopHubIndices;
            public int[] highwayIndices;
            public int bonusKes;
            public float departureHour24; // Real Kenyan coach departure clock (e.g. 16.5f = 4:30 PM for Mombasa runs!)
            public bool isMombasaBound;
        }

        public static readonly RouteDef[] Routes =
        {
            new RouteDef
            {
                id = 0,
                shortName = "NAIROBI – MOMBASA (10:30 AM DAY EXPRESS)",
                fullTitle = "A109 Nairobi Expressway → Tsavo → Mombasa Coast",
                highwaySummary = "Nairobi Bus Station → Mlolongo → Emali → Makindu → Mtito Andei [Hotel] → Voi → Mariakani → Mombasa",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 0, 41, 42, 43, 36, 44, 37, 45, 38 },
                highwayIndices = new[] { 0, 14 },
                bonusKes = 9500,
                departureHour24 = 10.5f, // 10:30 AM crisp bright sunny Kenyan daylight departure!
                isMombasaBound = true
            },
            new RouteDef
            {
                id = 1,
                shortName = "MIGORI – NAROK – NAIROBI – MOMBASA (4:30 PM)",
                fullTitle = "Epic Cross-Kenya Coach Expedition (Evening → Morning)",
                highwaySummary = "Migori → Kisii → Keroka → Kaplong → Bomet → Narok [Hotel] → Nairobi → Emali → Mtito Andei → Voi → Mariakani → Mombasa",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 13, 9, 8, 5, 4, 3, 0, 42, 36, 37, 45, 38 },
                highwayIndices = new[] { 1, 7, 0, 14 },
                bonusKes = 16500,
                departureHour24 = 16.5f, // Classic Kenyan Migori-Mombasa 4:30 PM departure!
                isMombasaBound = true
            },
            new RouteDef
            {
                id = 2,
                shortName = "NAIROBI – NAROK – KISII – MIGORI",
                fullTitle = "B3/A1 South Rift & Gusii Express (Narok Hotel Stop)",
                highwaySummary = "Nairobi Bus Station → Mai Mahiu → Narok [Hotel Meal Stop] → Bomet → Sotik → Kisii → Rongo → Migori",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 0, 2, 3, 4, 6, 9, 11, 13 },
                highwayIndices = new[] { 0, 7, 1 },
                bonusKes = 8200,
                departureHour24 = 8.0f, // 8:00 AM crisp Kenyan morning run
                isMombasaBound = false
            },
            new RouteDef
            {
                id = 3,
                shortName = "NAIROBI – NAKURU – ELDORET – MALABA",
                fullTitle = "A104 Great Rift Superhighway & Uganda Border",
                highwaySummary = "Nairobi → Naivasha → Nakuru [Hotel] → Salgaa → Eldoret → Webuye → Bungoma → Malaba",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 0, 31, 32, 33, 35, 26, 29, 30 },
                highwayIndices = new[] { 0, 12, 13, 6 },
                bonusKes = 9200,
                departureHour24 = 7.5f,
                isMombasaBound = false
            },
            new RouteDef
            {
                id = 4,
                shortName = "NAIROBI – NAKURU – KERICHO – KISUMU",
                fullTitle = "A104/B1 Tea Highlands & Lakeside City Express",
                highwaySummary = "Nairobi → Naivasha → Nakuru → Total → Kericho → Ahero → Kisumu City Bus Park",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 0, 31, 32, 33, 34, 22, 23 },
                highwayIndices = new[] { 0, 12, 10, 11, 4 },
                bonusKes = 8600,
                departureHour24 = 8.5f,
                isMombasaBound = false
            },
            new RouteDef
            {
                id = 5,
                shortName = "KISUMU – KAKAMEGA – WEBUYE – KITALE",
                fullTitle = "A1 Lake Victoria to Western Rainforest & North-West",
                highwaySummary = "Kisumu Bus Park → Vihiga → Kakamega → Webuye → Kiminini → Kitale Bus Station",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 23, 24, 25, 26, 27, 28 },
                highwayIndices = new[] { 5 },
                bonusKes = 7400,
                departureHour24 = 9.0f,
                isMombasaBound = false
            },
            new RouteDef
            {
                id = 6,
                shortName = "KISUMU – NAIROBI – MOMBASA (4:30 PM NIGHT)",
                fullTitle = "Lake to Indian Ocean Overnight Executive Coach",
                highwaySummary = "Kisumu → Kericho → Nakuru → Nairobi → Emali → Mtito Andei [Hotel] → Voi → Mombasa",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 23, 34, 32, 0, 42, 36, 37, 38 },
                highwayIndices = new[] { 4, 11, 10, 12, 0, 14 },
                bonusKes = 15800,
                departureHour24 = 16.5f, // 4:30 PM departure to Mombasa!
                isMombasaBound = true
            },
            new RouteDef
            {
                id = 7,
                shortName = "MOMBASA – KILIFI – MALINDI (COASTAL EXPRESS)",
                fullTitle = "B8 Indian Ocean Palm Boulevard",
                highwaySummary = "Mombasa Mwembe Tayari → Kilifi Creek → Malindi Beach Bus Station",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 38, 39, 40 },
                highwayIndices = new[] { 14 },
                bonusKes = 5800,
                departureHour24 = 9.5f,
                isMombasaBound = false
            },
            new RouteDef
            {
                id = 8,
                shortName = "NAIROBI – NAKURU – KISUMU – BUSIA (BORDER)",
                fullTitle = "A104/B1 ENA Coach Flagship Express to Busia Border",
                highwaySummary = "Nairobi Wakulima HQ → Naivasha → Nakuru → Kericho → Ahero → Kisumu Melona → Busia Main Stage",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 0, 31, 32, 34, 22, 23, 46 },
                highwayIndices = new[] { 0, 12, 10, 11, 4, 15 },
                bonusKes = 9800,
                departureHour24 = 8.0f,
                isMombasaBound = false
            },
            new RouteDef
            {
                id = 9,
                shortName = "NAIROBI – MAI MAHIU – NAROK – KISII (DIRECT)",
                fullTitle = "A2/B3 Direct Nairobi Wakulima HQ to Kisii Paramount",
                highwaySummary = "Nairobi Wakulima HQ → Mai Mahiu → Narok → Bomet → Sotik → Kisii Paramount",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 0, 2, 3, 4, 6, 9 },
                highwayIndices = new[] { 0, 7 },
                bonusKes = 8800,
                departureHour24 = 8.0f,
                isMombasaBound = false
            }
        };

        public const int CustomRouteId = -1;
        public static bool HasCustomRoute { get; private set; }
        public static int CustomRouteRevision { get; private set; }
        public static RouteDef CustomActiveRoute { get; private set; }

        private struct HubEdge
        {
            public int toHub;
            public float dist;
            public int highwayIdx;
        }
        private static List<HubEdge>[] hubGraph;

        private static void EnsureHubGraph()
        {
            int nHubs = KenyaNetworkData.Hubs.Length;
            if (hubGraph != null && hubGraph.Length == nHubs) return;

            hubGraph = new List<HubEdge>[nHubs];
            for (int i = 0; i < nHubs; i++) hubGraph[i] = new List<HubEdge>();

            // 1. Connect consecutive Kenyan towns along every single highway spline
            for (int h = 0; h < KenyaNetworkData.Highways.Length; h++)
            {
                var pts = KenyaNetworkData.SampleHighway(KenyaNetworkData.Highways[h], 18f);
                if (pts.Count < 2) continue;

                var arc = new float[pts.Count];
                for (int i = 1; i < pts.Count; i++)
                    arc[i] = arc[i - 1] + Vector3.Distance(pts[i - 1], pts[i]);

                var onThisHwy = new List<(int hubIdx, float arcPos)>();
                for (int u = 0; u < nHubs; u++)
                {
                    Vector2 hxz = KenyaNetworkData.Hubs[u].xz;
                    float bestD = float.MaxValue;
                    float bestArc = 0f;
                    for (int i = 0; i < pts.Count; i++)
                    {
                        float d = Vector2.Distance(hxz, new Vector2(pts[i].x, pts[i].z));
                        if (d < bestD) { bestD = d; bestArc = arc[i]; }
                    }
                    if (bestD < 260f)
                        onThisHwy.Add((u, bestArc));
                }

                onThisHwy.Sort((a, b) => a.arcPos.CompareTo(b.arcPos));
                for (int k = 0; k + 1 < onThisHwy.Count; k++)
                {
                    int a = onThisHwy[k].hubIdx;
                    int b = onThisHwy[k + 1].hubIdx;
                    if (a == b) continue;
                    float w = Mathf.Max(20f, Mathf.Abs(onThisHwy[k + 1].arcPos - onThisHwy[k].arcPos));
                    hubGraph[a].Add(new HubEdge { toHub = b, dist = w, highwayIdx = h });
                    hubGraph[b].Add(new HubEdge { toHub = a, dist = w, highwayIdx = h });
                }
            }

            // 2. Also link every consecutive pair of hubs from our verified National Preset Routes so EVERY corridor & junction is 100% connected!
            for (int r = 0; r < Routes.Length; r++)
            {
                var st = Routes[r].stopHubIndices;
                int defaultHwy = (Routes[r].highwayIndices != null && Routes[r].highwayIndices.Length > 0) ? Routes[r].highwayIndices[0] : 0;
                if (st == null || st.Length < 2) continue;
                for (int k = 0; k + 1 < st.Length; k++)
                {
                    int a = st[k];
                    int b = st[k + 1];
                    if (a < 0 || a >= nHubs || b < 0 || b >= nHubs || a == b) continue;
                    float w = Mathf.Max(40f, Vector2.Distance(KenyaNetworkData.Hubs[a].xz, KenyaNetworkData.Hubs[b].xz));
                    // Pick the highway whose polyline passes closest to the midpoint between hub a and hub b
                    Vector2 mid = (KenyaNetworkData.Hubs[a].xz + KenyaNetworkData.Hubs[b].xz) * 0.5f;
                    int bestH = defaultHwy;
                    float bestMidD = float.MaxValue;
                    for (int h = 0; h < KenyaNetworkData.Highways.Length; h++)
                    {
                        var pts = KenyaNetworkData.SampleHighway(KenyaNetworkData.Highways[h], 32f);
                        for (int p = 0; p < pts.Count; p++)
                        {
                            float d = Vector2.Distance(mid, new Vector2(pts[p].x, pts[p].z));
                            if (d < bestMidD) { bestMidD = d; bestH = h; }
                        }
                    }
                    hubGraph[a].Add(new HubEdge { toHub = b, dist = w, highwayIdx = bestH });
                    hubGraph[b].Add(new HubEdge { toHub = a, dist = w, highwayIdx = bestH });
                }
            }

            // 3. Bridge nearby junction hubs (roundabout splits) smoothly across corridors
            for (int a = 0; a < nHubs; a++)
            {
                for (int b = a + 1; b < nHubs; b++)
                {
                    float d = Vector2.Distance(KenyaNetworkData.Hubs[a].xz, KenyaNetworkData.Hubs[b].xz);
                    if (d < 420f)
                    {
                        hubGraph[a].Add(new HubEdge { toHub = b, dist = d * 1.15f, highwayIdx = -1 });
                        hubGraph[b].Add(new HubEdge { toHub = a, dist = d * 1.15f, highwayIdx = -1 });
                    }
                }
            }
        }

        /// <summary>
        /// Builds a real Kenyan bus route from ANY chosen starting town to ANY destination town across all 46 towns!
        /// Uses Dijkstra shortest path over the real 15-highway network so every town along the journey becomes an authentic stop.
        /// </summary>
        public static RouteDef BuildCustomRoute(int startHubIdx, int endHubIdx)
        {
            EnsureHubGraph();
            int n = KenyaNetworkData.Hubs.Length;
            startHubIdx = Mathf.Clamp(startHubIdx, 0, n - 1);
            endHubIdx = Mathf.Clamp(endHubIdx, 0, n - 1);
            if (startHubIdx == endHubIdx)
                endHubIdx = (startHubIdx + 1) % n;

            // If start & end match a curated flagship route (e.g. Migori -> Mombasa), preserve its exact authentic stop list!
            for (int r = 0; r < Routes.Length; r++)
            {
                var st = Routes[r].stopHubIndices;
                if (Routes[r].kind == RouteKind.BusPassenger && st != null && st.Length >= 2 &&
                    st[0] == startHubIdx && st[st.Length - 1] == endHubIdx)
                {
                    var matched = Routes[r];
                    matched.id = CustomRouteId;
                    CustomActiveRoute = matched;
                    HasCustomRoute = true;
                    CustomRouteRevision++;
                    return CustomActiveRoute;
                }
            }

            float[] dist = new float[n];
            int[] prev = new int[n];
            int[] prevHwy = new int[n];
            bool[] visited = new bool[n];
            for (int i = 0; i < n; i++) { dist[i] = float.MaxValue; prev[i] = -1; prevHwy[i] = -1; }
            dist[startHubIdx] = 0f;

            for (int iter = 0; iter < n; iter++)
            {
                int u = -1;
                float best = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    if (!visited[i] && dist[i] < best) { best = dist[i]; u = i; }
                }
                if (u < 0 || u == endHubIdx) break;
                visited[u] = true;

                var edges = hubGraph[u];
                for (int e = 0; e < edges.Count; e++)
                {
                    int v = edges[e].toHub;
                    float nd = dist[u] + edges[e].dist;
                    if (nd < dist[v])
                    {
                        dist[v] = nd;
                        prev[v] = u;
                        prevHwy[v] = edges[e].highwayIdx;
                    }
                }
            }

            var stops = new List<int>();
            var hwys = new List<int>();
            if (prev[endHubIdx] >= 0)
            {
                int cur = endHubIdx;
                while (cur >= 0)
                {
                    stops.Add(cur);
                    int h = prevHwy[cur];
                    if (h >= 0 && !hwys.Contains(h)) hwys.Add(h);
                    cur = prev[cur];
                }
                stops.Reverse();
                hwys.Reverse();
            }
            else
            {
                stops.Add(startHubIdx);
                stops.Add(endHubIdx);
                hwys.Add(0);
            }

            // Keep stop list authentic and enjoyable (max 12 stops including exact Start & exact End town!)
            if (stops.Count > 12)
            {
                var trimmed = new List<int>(12) { stops[0] };
                int inner = 10;
                for (int k = 1; k <= inner; k++)
                {
                    int idx = Mathf.RoundToInt((float)k / (inner + 1) * (stops.Count - 1));
                    if (!trimmed.Contains(stops[idx])) trimmed.Add(stops[idx]);
                }
                if (!trimmed.Contains(stops[stops.Count - 1])) trimmed.Add(stops[stops.Count - 1]);
                stops = trimmed;
            }
            if (hwys.Count == 0) hwys.Add(0);

            string startName = KenyaNetworkData.Hubs[startHubIdx].name.ToUpperInvariant();
            string endName = KenyaNetworkData.Hubs[endHubIdx].name.ToUpperInvariant();
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < stops.Count; i++)
            {
                if (i > 0) sb.Append(" → ");
                sb.Append(KenyaNetworkData.Hubs[stops[i]].name);
            }

            float kmEst = Mathf.Clamp((dist[endHubIdx] < float.MaxValue * 0.5f ? dist[endHubIdx] : 1800f) / 1000f, 0.5f, 15f);
            int bonus = Mathf.Clamp(Mathf.RoundToInt(4200 + kmEst * 1400f), 4800, 18500);
            bool toCoast = endHubIdx >= 37 && endHubIdx <= 40 && startHubIdx < 36;

            CustomActiveRoute = new RouteDef
            {
                id = CustomRouteId,
                shortName = $"{startName} – {endName} (CUSTOM)",
                fullTitle = $"Custom Kenyan Bus Journey: {startName} to {endName}",
                highwaySummary = sb.ToString(),
                kind = RouteKind.BusPassenger,
                stopHubIndices = stops.ToArray(),
                highwayIndices = hwys.ToArray(),
                bonusKes = bonus,
                departureHour24 = toCoast ? 16.5f : 9.0f,
                isMombasaBound = toCoast
            };
            HasCustomRoute = true;
            CustomRouteRevision++;
            return CustomActiveRoute;
        }

        public static RouteDef GetRoute(int index)
        {
            if (index == CustomRouteId && HasCustomRoute) return CustomActiveRoute;
            int idx = Mathf.Clamp(index, 0, Routes.Length - 1);
            return Routes[idx];
        }

        public static bool IsHighwayOnRoute(int routeIndex, int highwayIndex)
        {
            var r = GetRoute(routeIndex);
            for (int i = 0; i < r.highwayIndices.Length; i++)
            {
                if (r.highwayIndices[i] == highwayIndex) return true;
            }
            return false;
        }

        public static bool IsHubOnRoute(int routeIndex, int hubIndex)
        {
            var r = GetRoute(routeIndex);
            for (int i = 0; i < r.stopHubIndices.Length; i++)
            {
                if (r.stopHubIndices[i] == hubIndex) return true;
            }
            return false;
        }

        public static List<Vector3> BuildOrderedRoutePoints(int routeIndex, float stepMeters = 14f)
        {
            var r = GetRoute(routeIndex);
            var pts = new List<Vector3>(1024);
            for (int i = 0; i < r.highwayIndices.Length; i++)
            {
                int h = r.highwayIndices[i];
                if (h < 0 || h >= KenyaNetworkData.Highways.Length) continue;
                var seg = KenyaNetworkData.SampleHighway(KenyaNetworkData.Highways[h], stepMeters);
                for (int k = 0; k < seg.Count; k++)
                {
                    pts.Add(seg[k]);
                }
            }
            return pts;
        }
    }
}

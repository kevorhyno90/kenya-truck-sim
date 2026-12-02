using System;
using System.Collections.Generic;
using UnityEngine;

namespace KenyaStreetSim.RealWorld
{
    public sealed class KenyaPlannedRoute
    {
        public int startNode;
        public int goalNode;
        public string originLabel;
        public string destinationLabel;
        public List<int> edgeIndices = new List<int>();
        public List<Vector2> worldPolyline = new List<Vector2>();
        public List<string> mainCorridors = new List<string>();
        public float realDistanceKm;
        public float worldDistanceM;
        public float estimatedMinutes;
        public bool IsValid => edgeIndices.Count > 0 && worldPolyline.Count >= 2;
    }

    /// <summary>
    /// Fast A* router over the real OpenStreetMap Kenya road graph (KenyaWorldData).
    /// Prefers motorways and national trunk corridors (A109, A104, A2, A1, B3, B8) over
    /// side streets, respects one-way streets, and returns exact real-world & 1:20 world distances.
    /// </summary>
    public static class KenyaRoadRouter
    {
        private static readonly float[] SpeedKmhByClass =
        {
            95f, // Motorway
            80f, // Trunk
            68f, // Primary
            56f, // Secondary
            42f, // UrbanArterial
            28f, // CityStreet
        };

        public static KenyaPlannedRoute PlanRoute(
            KenyaWorldData world,
            int startNode,
            int goalNode,
            string originLabel = "",
            string destinationLabel = "")
        {
            if (world == null || startNode < 0 || goalNode < 0 ||
                startNode >= world.Nodes.Length || goalNode >= world.Nodes.Length)
            {
                return null;
            }
            // Snap off-network nodes onto the nearest connected Major Bus/Trailer/Cargo Route node!
            if (world.NodeInMainMajorNetwork != null)
            {
                if (!world.NodeInMainMajorNetwork[startNode])
                    startNode = world.FindNearestMajorNode(world.Nodes[startNode].xz, 6000f);
                if (!world.NodeInMainMajorNetwork[goalNode])
                    goalNode = world.FindNearestMajorNode(world.Nodes[goalNode].xz, 6000f);
            }
            if (startNode < 0 || goalNode < 0 || startNode == goalNode) return null;

            // Pass 1: Strict Major Bus, Trailer & Cargo Routes ONLY (Motorway/Trunk/Primary/Secondary)
            var majorRoute = PlanRouteInternal(world, startNode, goalNode, originLabel, destinationLabel, majorRoutesOnly: true);
            if (majorRoute != null) return majorRoute;

            // Fallback ONLY if a remote town endpoint genuinely requires a short connector segment
            return PlanRouteInternal(world, startNode, goalNode, originLabel, destinationLabel, majorRoutesOnly: false);
        }

        private static KenyaPlannedRoute PlanRouteInternal(
            KenyaWorldData world,
            int startNode,
            int goalNode,
            string originLabel,
            string destinationLabel,
            bool majorRoutesOnly)
        {
            int n = world.Nodes.Length;
            float[] gScore = new float[n];
            int[] prevNode = new int[n];
            int[] prevEdge = new int[n];
            bool[] prevFwd = new bool[n];
            bool[] closed = new bool[n];

            for (int i = 0; i < n; i++)
            {
                gScore[i] = float.PositiveInfinity;
                prevNode[i] = -1;
                prevEdge[i] = -1;
            }

            Vector2 goalXZ = world.Nodes[goalNode].xz;
            // Admissible heuristic: world distance / (max possible world metres per hour).
            // At 1:20 countryside scale, 100 km/h real = 5,000 world m/h; inside city lenses scale is up to ~0.75,
            // so dividing by 80,000 world m/h keeps the heuristic strictly admissible everywhere while still guiding A*.
            const float invMaxWorldSpeedMph = 1f / 75000f;

            var open = new MinHeap(512);
            gScore[startNode] = 0f;
            open.Push(startNode, Vector2.Distance(world.Nodes[startNode].xz, goalXZ) * invMaxWorldSpeedMph);

            bool found = false;
            while (open.Count > 0)
            {
                int u = open.Pop();
                if (closed[u]) continue;
                if (u == goalNode) { found = true; break; }
                closed[u] = true;

                float gu = gScore[u];
                var adj = world.Adjacency[u];
                for (int i = 0; i < adj.Count; i++)
                {
                    var a = adj[i];
                    int v = a.toNode;
                    if (closed[v]) continue;

                    RoadEdge edge = world.Edges[a.edgeIndex];
                    if (majorRoutesOnly && !edge.IsMajorHeavyRoute) continue;
                    float spd = SpeedKmhByClass[(int)edge.roadClass];
                    if (edge.IsUnpaved) spd *= 0.55f;
                    if (!edge.IsMajorHeavyRoute) spd *= 0.25f; // Strongly avoid minor streets even in fallback!
                    float edgeHours = edge.realLengthKm / Mathf.Max(5f, spd);
                    float ng = gu + edgeHours;
                    if (ng < gScore[v])
                    {
                        gScore[v] = ng;
                        prevNode[v] = u;
                        prevEdge[v] = a.edgeIndex;
                        prevFwd[v] = a.forward;
                        float h = Vector2.Distance(world.Nodes[v].xz, goalXZ) * invMaxWorldSpeedMph;
                        open.Push(v, ng + h);
                    }
                }
            }

            if (!found) return null;

            var revEdges = new List<int>(256);
            var revFwd = new List<bool>(256);
            int cur = goalNode;
            while (cur != startNode && cur >= 0)
            {
                int pe = prevEdge[cur];
                if (pe < 0) return null;
                revEdges.Add(pe);
                revFwd.Add(prevFwd[cur]);
                cur = prevNode[cur];
            }
            revEdges.Reverse();
            revFwd.Reverse();

            var route = new KenyaPlannedRoute
            {
                startNode = startNode,
                goalNode = goalNode,
                originLabel = originLabel,
                destinationLabel = destinationLabel,
                estimatedMinutes = gScore[goalNode] * 60f,
            };

            var refKm = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < revEdges.Count; i++)
            {
                int eIdx = revEdges[i];
                bool fwd = revFwd[i];
                RoadEdge edge = world.Edges[eIdx];
                route.edgeIndices.Add(eIdx);
                route.realDistanceKm += edge.realLengthKm;
                route.worldDistanceM += edge.worldLengthM;

                if (!string.IsNullOrEmpty(edge.routeRef))
                {
                    refKm.TryGetValue(edge.routeRef, out float acc);
                    refKm[edge.routeRef] = acc + edge.realLengthKm;
                }

                var pts = edge.points;
                if (pts == null || pts.Length == 0) continue;
                if (fwd)
                {
                    int startP = route.worldPolyline.Count == 0 ? 0 : 1;
                    for (int p = startP; p < pts.Length; p++) route.worldPolyline.Add(pts[p]);
                }
                else
                {
                    int startP = route.worldPolyline.Count == 0 ? pts.Length - 1 : pts.Length - 2;
                    for (int p = startP; p >= 0; p--) route.worldPolyline.Add(pts[p]);
                }
            }

            // Sort top route corridor refs by km travelled
            var sortedRefs = new List<KeyValuePair<string, float>>(refKm);
            sortedRefs.Sort((a, b) => b.Value.CompareTo(a.Value));
            for (int i = 0; i < Math.Min(5, sortedRefs.Count); i++)
            {
                if (sortedRefs[i].Value >= 2f || route.mainCorridors.Count == 0)
                    route.mainCorridors.Add(sortedRefs[i].Key);
            }

            return route;
        }

        private sealed class MinHeap
        {
            private int[] nodes;
            private float[] priorities;
            public int Count { get; private set; }

            public MinHeap(int capacity)
            {
                nodes = new int[capacity];
                priorities = new float[capacity];
            }

            public void Push(int node, float prio)
            {
                if (Count == nodes.Length)
                {
                    Array.Resize(ref nodes, nodes.Length * 2);
                    Array.Resize(ref priorities, priorities.Length * 2);
                }
                int i = Count++;
                nodes[i] = node;
                priorities[i] = prio;
                while (i > 0)
                {
                    int p = (i - 1) >> 1;
                    if (priorities[p] <= priorities[i]) break;
                    Swap(i, p);
                    i = p;
                }
            }

            public int Pop()
            {
                int top = nodes[0];
                int last = --Count;
                nodes[0] = nodes[last];
                priorities[0] = priorities[last];
                int i = 0;
                while (true)
                {
                    int l = (i << 1) + 1;
                    int r = l + 1;
                    int s = i;
                    if (l < Count && priorities[l] < priorities[s]) s = l;
                    if (r < Count && priorities[r] < priorities[s]) s = r;
                    if (s == i) break;
                    Swap(i, s);
                    i = s;
                }
                return top;
            }

            private void Swap(int a, int b)
            {
                (nodes[a], nodes[b]) = (nodes[b], nodes[a]);
                (priorities[a], priorities[b]) = (priorities[b], priorities[a]);
            }
        }
    }
}

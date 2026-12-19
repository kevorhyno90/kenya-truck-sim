using System.Collections.Generic;
using UnityEngine;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// ETS2-grade Road-Graph Dijkstra Router &amp; Live Turn-by-Turn GPS Navigator supporting BOTH:
    ///   1) KenyaTownStreets (47 towns, 16 highways, 10 roundabouts) — traces an EXACT clipped road-following
    ///      blue polyline from inside the player's terminal BAY 1 -> out GateOUT -> A2 -> around roundabouts
    ///      (e.g. Nairobi_Interchange_Rbt -> B3 West -> Mai Mahiu -> Narok -> Bomet -> Sotik -> Kisii) -> GateIN!
    ///   2) NairobiHubWorld (Full 1:1 OSM Real Nairobi) — traces real OSM arterial/trunk/primary/secondary streets
    ///      from the bus's current position directly to the matching outer Nairobi exit gateway (e.g. Waiyaki Way
    ///      Westlands exit -> B3 Kisii / A104 Nakuru, JKIA Mombasa Rd -> A109 Mombasa, Thika Rd -> A2 Thika).
    /// Also detects upcoming turns, roundabouts, highway switches, terminal exits, arrivals, and auto-reroutes
    /// if the player drives off-route!
    /// </summary>
    public sealed class KenyaTurnByTurnNavigator
    {
        public enum ManeuverKind
        {
            None = 0,
            Straight,
            SlightLeft,
            TurnLeft,
            SharpLeft,
            SlightRight,
            TurnRight,
            SharpRight,
            RoundaboutLeft,
            RoundaboutStraight,
            RoundaboutRight,
            ExitGate,
            Arrive
        }

        public struct NavState
        {
            public bool hasRoute;
            public bool isNairobiOsmMode;
            public bool offRoute;
            public ManeuverKind maneuver;
            public float maneuverDistMeters;
            public float remainingMeters;
            public float etaSeconds;
            public string primaryInstruction;
            public string secondaryInstruction;
            public string roadCode;
            public string destinationName;
            public string originName;
            public Vector2 nextTurnXZ;
            public bool hasNextTurn;
            public int closestIndex;
        }

        private struct GraphEdge { public int to; public float cost; public int hwyIdx; public bool isRbt; }
        private struct PolyMeta { public int hwyIdx; public bool isRbt; public int rbtIdx; public string label; }

        // National Kenya dense road graph (~1,800 nodes across 16 highways + 10 roundabouts, built once!)
        private static bool kenyaGraphBuilt;
        private static readonly List<Vector2> kNodes = new(2200);
        private static readonly List<int> kNodeHwy = new(2200);
        private static readonly List<int> kNodeRbt = new(2200);
        private static readonly List<List<GraphEdge>> kAdj = new(2200);

        // Nairobi 1:1 OSM road graph (roadClass <= 6, built lazily only when inside NairobiHubWorld!)
        private static bool nrbGraphBuilt;
        private static readonly List<Vector2> nNodes = new(8000);
        private static readonly List<string> nNodeRoadName = new(8000);
        private static readonly List<List<GraphEdge>> nAdj = new(8000);

        // Active instance state
        public readonly List<Vector2> ActivePolylineXZ = new(512);
        /// <summary>Increments every time ActivePolylineXZ is rebuilt (route, stop, detour, or reroute) so road closures stay 100% synced.</summary>
        public int PolylineRevision { get; private set; }
        private readonly List<PolyMeta> polyMeta = new(512);
        private readonly List<float> polyCumDist = new(512);
        public NavState Current { get; private set; }

        private int cachedRouteIdx = int.MinValue;
        private int cachedCustomRev = -1;
        private int cachedDestHub = -1;
        private bool cachedWasNairobi;
        private bool cachedStartedInTerminal;
        private float nextRerouteAllowedTime;
        private float smoothedSpeedMs = 15.5f;
        private Vector2 lastCheckedPlayerXZ;
        private bool hasLastCheckedPlayerXZ;

        public bool HasTemporaryGpsTarget { get; private set; }
        public string TemporaryTargetLabel { get; private set; } = "";
        private Vector2 tempTargetXZ;

        public void SetTemporaryGpsTarget(Vector3 worldPos, string label)
        {
            HasTemporaryGpsTarget = true;
            tempTargetXZ = new Vector2(worldPos.x, worldPos.z);
            TemporaryTargetLabel = string.IsNullOrEmpty(label) ? "SERVICE DETOUR" : label;
            nextRerouteAllowedTime = 0f;
            ForceRebuild();
        }

        public void ClearTemporaryGpsTarget()
        {
            if (!HasTemporaryGpsTarget) return;
            HasTemporaryGpsTarget = false;
            TemporaryTargetLabel = "";
            nextRerouteAllowedTime = 0f;
            ForceRebuild();
        }

        public void ForceRebuild()
        {
            cachedRouteIdx = int.MinValue;
            cachedDestHub = -1;
        }

        // =========================================================================
        // 1. NATIONAL KENYA ROAD GRAPH (16 HIGHWAYS + 10 ROUNDABOUTS + T-JUNCTIONS)
        // =========================================================================
        private static void EnsureKenyaGraph()
        {
            if (kenyaGraphBuilt && kNodes.Count > 0) return;
            kenyaGraphBuilt = true;
            kNodes.Clear(); kNodeHwy.Clear(); kNodeRbt.Clear(); kAdj.Clear();

            int AddNode(Vector2 p, int hwy, int rbt)
            {
                int id = kNodes.Count;
                kNodes.Add(p);
                kNodeHwy.Add(hwy);
                kNodeRbt.Add(rbt);
                kAdj.Add(new List<GraphEdge>(4));
                return id;
            }
            void AddEdge(int a, int b, float cost, int hwy, bool isRbt)
            {
                if (a == b) return;
                kAdj[a].Add(new GraphEdge { to = b, cost = cost, hwyIdx = hwy, isRbt = isRbt });
                kAdj[b].Add(new GraphEdge { to = a, cost = cost, hwyIdx = hwy, isRbt = isRbt });
            }

            // A) Sample all 16 highways at ~22m intervals (dense enough for crisp curves & turns, instant Dijkstra!)
            var hwyStartNode = new int[KenyaNetworkData.Highways.Length];
            var hwyEndNode = new int[KenyaNetworkData.Highways.Length];
            var hwyNodeCounts = new int[KenyaNetworkData.Highways.Length];
            for (int h = 0; h < KenyaNetworkData.Highways.Length; h++)
            {
                var pts = KenyaNetworkData.SampleHighway(KenyaNetworkData.Highways[h], 22f);
                hwyStartNode[h] = kNodes.Count;
                int prev = -1;
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector2 p = new(pts[i].x, pts[i].z);
                    int nid = AddNode(p, h, -1);
                    if (prev >= 0) AddEdge(prev, nid, Vector2.Distance(kNodes[prev], p), h, false);
                    prev = nid;
                }
                hwyEndNode[h] = prev;
                hwyNodeCounts[h] = pts.Count;
            }

            // B) Add 10 roundabout rings (12 nodes each around mid-radius so routes visibly trace clockwise around roundabouts!)
            //    and stitch any highway node within outerRadius + 14m to its nearest ring node!
            for (int r = 0; r < KenyaNetworkData.Roundabouts.Length; r++)
            {
                var rb = KenyaNetworkData.Roundabouts[r];
                float midR = (rb.innerRadius + rb.outerRadius) * 0.5f;
                const int ringN = 12;
                int first = kNodes.Count;
                for (int k = 0; k < ringN; k++)
                {
                    float ang = (k / (float)ringN) * Mathf.PI * 2f;
                    // Clockwise (LHT Kenya) angle direction: decreasing ang in standard (cos, sin) XZ
                    Vector2 p = rb.center + new Vector2(Mathf.Cos(ang), -Mathf.Sin(ang)) * midR;
                    AddNode(p, -1, r);
                }
                for (int k = 0; k < ringN; k++)
                {
                    int a = first + k;
                    int b = first + ((k + 1) % ringN);
                    float d = Vector2.Distance(kNodes[a], kNodes[b]);
                    // Prefer clockwise LHT flow slightly while still allowing either direction if needed
                    kAdj[a].Add(new GraphEdge { to = b, cost = d * 1.0f, hwyIdx = -1, isRbt = true });
                    kAdj[b].Add(new GraphEdge { to = a, cost = d * 1.65f, hwyIdx = -1, isRbt = true });
                }

                // Stitch every highway node entering/touching this roundabout
                float catchR = rb.outerRadius + 18f;
                for (int h = 0; h < KenyaNetworkData.Highways.Length; h++)
                {
                    int s = hwyStartNode[h], cnt = hwyNodeCounts[h];
                    int bestHNode = -1; float bestD = catchR;
                    // Check start, end, AND midpoints (H0 A2 runs straight through Nairobi_Interchange_Rbt!)
                    for (int i = 0; i < cnt; i++)
                    {
                        int nid = s + i;
                        float d = Vector2.Distance(kNodes[nid], rb.center);
                        if (d < catchR)
                        {
                            // Connect this highway node to nearest ring node
                            int bestRk = first; float bestRd = float.MaxValue;
                            for (int k = 0; k < ringN; k++)
                            {
                                float rd = Vector2.Distance(kNodes[nid], kNodes[first + k]);
                                if (rd < bestRd) { bestRd = rd; bestRk = first + k; }
                            }
                            AddEdge(nid, bestRk, Mathf.Max(2f, bestRd) + 6f, h, true);
                        }
                        if (d < bestD) { bestD = d; bestHNode = nid; }
                    }
                    _ = bestHNode;
                }
            }

            // C) Stitch highway endpoints (T-junctions like H3, H8, H9, H11, H13) to nearest node on any other highway!
            int totalHwyNodes = hwyStartNode.Length > 0 ? hwyEndNode[hwyEndNode.Length - 1] + 1 : 0;
            for (int h = 0; h < KenyaNetworkData.Highways.Length; h++)
            {
                if (hwyNodeCounts[h] == 0) continue;
                int[] ends = { hwyStartNode[h], hwyEndNode[h] };
                foreach (int ep in ends)
                {
                    Vector2 p = kNodes[ep];
                    int bestOther = -1; float bestD = 36f;
                    for (int o = 0; o < totalHwyNodes; o++)
                    {
                        if (kNodeHwy[o] == h) continue;
                        float d = Vector2.Distance(p, kNodes[o]);
                        if (d < bestD) { bestD = d; bestOther = o; }
                    }
                    if (bestOther >= 0) AddEdge(ep, bestOther, Mathf.Max(2f, bestD) + 8f, kNodeHwy[bestOther], false);
                }
            }
        }

        private static int FindNearestNode(List<Vector2> nodes, Vector2 p, float maxDist = float.MaxValue)
        {
            int best = -1;
            float bestD2 = maxDist < 1e9f ? maxDist * maxDist : float.MaxValue;
            for (int i = 0; i < nodes.Count; i++)
            {
                float dx = nodes[i].x - p.x;
                float dz = nodes[i].y - p.y;
                float d2 = dx * dx + dz * dz;
                if (d2 < bestD2) { bestD2 = d2; best = i; }
            }
            return best;
        }

        private static List<int> RunDijkstra(List<Vector2> nodes, List<List<GraphEdge>> adj, int start, int goal)
        {
            int n = nodes.Count;
            if (start < 0 || goal < 0 || start >= n || goal >= n) return null;
            if (start == goal) return new List<int> { start };

            var gScore = new float[n];
            var prev = new int[n];
            var closed = new bool[n];
            for (int i = 0; i < n; i++) { gScore[i] = float.MaxValue; prev[i] = -1; }
            gScore[start] = 0f;

            Vector2 goalP = nodes[goal];
            // Min-heap A* (super fast: < 0.8 ms on 2,200 nodes!)
            var heapNode = new List<int>(256);
            var heapF = new List<float>(256);
            void Push(int u, float f)
            {
                int i = heapNode.Count;
                heapNode.Add(u); heapF.Add(f);
                while (i > 0)
                {
                    int p = (i - 1) >> 1;
                    if (heapF[p] <= heapF[i]) break;
                    (heapNode[p], heapNode[i]) = (heapNode[i], heapNode[p]);
                    (heapF[p], heapF[i]) = (heapF[i], heapF[p]);
                    i = p;
                }
            }
            int Pop()
            {
                int top = heapNode[0];
                int last = heapNode.Count - 1;
                heapNode[0] = heapNode[last]; heapF[0] = heapF[last];
                heapNode.RemoveAt(last); heapF.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = (i << 1) + 1, r = l + 1, s = i;
                    if (l < heapNode.Count && heapF[l] < heapF[s]) s = l;
                    if (r < heapNode.Count && heapF[r] < heapF[s]) s = r;
                    if (s == i) break;
                    (heapNode[i], heapNode[s]) = (heapNode[s], heapNode[i]);
                    (heapF[i], heapF[s]) = (heapF[s], heapF[i]);
                    i = s;
                }
                return top;
            }

            Push(start, Vector2.Distance(nodes[start], goalP));
            while (heapNode.Count > 0)
            {
                int u = Pop();
                if (closed[u]) continue;
                closed[u] = true;
                if (u == goal) break;

                var edges = adj[u];
                float gu = gScore[u];
                for (int e = 0; e < edges.Count; e++)
                {
                    int v = edges[e].to;
                    if (closed[v]) continue;
                    float ng = gu + edges[e].cost;
                    if (ng < gScore[v])
                    {
                        gScore[v] = ng;
                        prev[v] = u;
                        Push(v, ng + Vector2.Distance(nodes[v], goalP) * 0.92f);
                    }
                }
            }

            if (prev[goal] < 0) return null;
            var path = new List<int>(256);
            int cur = goal;
            while (cur >= 0) { path.Add(cur); cur = prev[cur]; }
            path.Reverse();
            return path;
        }

        // =========================================================================
        // 2. NAIROBI 1:1 OSM ROAD GRAPH (roadClass <= 6)
        // =========================================================================
        private static void EnsureNairobiOsmGraph()
        {
            if (nrbGraphBuilt && nNodes.Count > 0) return;
            nrbGraphBuilt = true;
            nNodes.Clear(); nNodeRoadName.Clear(); nAdj.Clear();

            var osm = NairobiHub.NairobiOsmData.LoadOrGet();
            if (osm == null || osm.roads.Count == 0) return;

            // Spatial merge snapped at 10m so intersecting OSM ways connect cleanly!
            const float snap = 10f;
            var cellToNode = new Dictionary<long, int>(8192);
            int GetOrAdd(Vector2 p, string rName)
            {
                int ix = Mathf.RoundToInt(p.x / snap);
                int iz = Mathf.RoundToInt(p.y / snap);
                long key = ((long)ix << 32) ^ (uint)iz;
                if (cellToNode.TryGetValue(key, out int existing))
                {
                    if (string.IsNullOrEmpty(nNodeRoadName[existing]) && !string.IsNullOrEmpty(rName))
                        nNodeRoadName[existing] = rName;
                    return existing;
                }
                int id = nNodes.Count;
                nNodes.Add(p);
                nNodeRoadName.Add(rName ?? "");
                nAdj.Add(new List<GraphEdge>(4));
                cellToNode[key] = id;
                return id;
            }

            for (int r = 0; r < osm.roads.Count; r++)
            {
                var rd = osm.roads[r];
                if (rd.roadClass > 6 || rd.pts == null || rd.pts.Length < 2) continue;
                // Prefer major arterial/trunk/primary roads (lower cost multiplier)
                float wMult = rd.roadClass <= 1 ? 0.85f : (rd.roadClass <= 3 ? 0.90f : (rd.roadClass <= 5 ? 1.0f : 1.35f));
                int prev = -1;
                for (int i = 0; i < rd.pts.Length; i++)
                {
                    Vector2 p = rd.pts[i];
                    // Downsample very close vertices to keep graph fast (~30m spacing)
                    if (prev >= 0 && i < rd.pts.Length - 1 && Vector2.Distance(nNodes[prev], p) < 28f) continue;
                    int nid = GetOrAdd(p, rd.name);
                    if (prev >= 0 && prev != nid)
                    {
                        float d = Vector2.Distance(nNodes[prev], nNodes[nid]) * wMult;
                        nAdj[prev].Add(new GraphEdge { to = nid, cost = d, hwyIdx = rd.roadClass });
                        nAdj[nid].Add(new GraphEdge { to = prev, cost = d, hwyIdx = rd.roadClass });
                    }
                    prev = nid;
                }
            }
        }

        // =========================================================================
        // 3. LIVE UPDATE & ROUTE BUILDING
        // =========================================================================
        public void UpdateNavigation(Vector3 busPos, Vector3 busFwd, float speedKmh)
        {
            float spdMs = Mathf.Max(0f, speedKmh / 3.6f);
            smoothedSpeedMs = Mathf.Lerp(smoothedSpeedMs, spdMs > 5.0f ? spdMs : 16.5f, 0.15f);

            bool inNairobiOsm = NairobiHub.EnaCoachNairobiHubBridge.Instance != null;
            if (inNairobiOsm)
                UpdateNairobiOsmNavigation(busPos, busFwd);
            else
                UpdateNationalKenyaNavigation(busPos, busFwd);
        }

        private void UpdateNationalKenyaNavigation(Vector3 busPos, Vector3 busFwd)
        {
            var loop = StreetGameLoop.Instance;
            int routeIdx = loop != null ? loop.ActiveRouteIndex : 0;
            int customRev = KenyaRouteCatalog.CustomRouteRevision;
            var route = KenyaRouteCatalog.GetRoute(routeIdx);
            int[] stops = route.stopHubIndices;
            if (stops == null || stops.Length < 1)
            {
                Current = new NavState { hasRoute = false, primaryInstruction = "SELECT A ROUTE OR JOB [M]", roadCode = "GPS" };
                return;
            }

            int origHub = stops[0];
            int destHub = stops[stops.Length - 1];
            // If currently on a pickup stop and still inside/before it, guide to final destination right after departure!
            // Better: when inside pickup stage waiting to depart, guide straight out of BAY 1 -> final destination!
            if (loop != null && loop.ActiveStage != null)
            {
                int actHub = loop.ActiveStage.stageIndex;
                if (actHub != origHub) destHub = actHub;
            }

            Vector2 pXZ = new(busPos.x, busPos.z);
            if (HasTemporaryGpsTarget && Vector2.Distance(pXZ, tempTargetXZ) <= 24f)
                ClearTemporaryGpsTarget();

            bool teleported = hasLastCheckedPlayerXZ && Vector2.Distance(pXZ, lastCheckedPlayerXZ) > 150f;
            lastCheckedPlayerXZ = pXZ;
            hasLastCheckedPlayerXZ = true;

            bool inTerm = BusStageZone.AnyPlayerInsideStage;
            bool needBuild = teleported || cachedWasNairobi || cachedRouteIdx != routeIdx || cachedCustomRev != customRev
                          || cachedDestHub != destHub || (inTerm && !cachedStartedInTerminal && ActivePolylineXZ.Count == 0);
            if (teleported) nextRerouteAllowedTime = 0f;

            // Guard against any stale off-road straight-line jump segment (e.g. stale terminal reference after teleport!)
            if (!needBuild && ActivePolylineXZ.Count >= 2 && Vector2.Distance(ActivePolylineXZ[0], ActivePolylineXZ[1]) > 140f)
                needBuild = true;

            if (!needBuild && ActivePolylineXZ.Count > 1 && Time.unscaledTime >= nextRerouteAllowedTime)
            {
                // Auto-reroute if player strays > 110m from active polyline!
                int ci = FindClosestPolyIndex(pXZ, out float dSq);
                if (dSq > 110f * 110f)
                {
                    needBuild = true;
                    nextRerouteAllowedTime = Time.unscaledTime + 2.5f;
                }
                _ = ci;
            }

            if (needBuild)
            {
                BuildKenyaPolyline(pXZ, stops, destHub, inTerm);
                cachedWasNairobi = false;
                cachedRouteIdx = routeIdx;
                cachedCustomRev = customRev;
                cachedDestHub = destHub;
                cachedStartedInTerminal = inTerm;
                PolylineRevision++;
            }

            string origName = KenyaNetworkData.Hubs[Mathf.Clamp(origHub, 0, KenyaNetworkData.Hubs.Length - 1)].name.ToUpperInvariant();
            string destName = HasTemporaryGpsTarget
                ? TemporaryTargetLabel
                : KenyaNetworkData.Hubs[Mathf.Clamp(destHub, 0, KenyaNetworkData.Hubs.Length - 1)].name.ToUpperInvariant();
            EvaluateManeuver(pXZ, busFwd, origName, destName, isNairobiOsm: false);
        }

        private void BuildKenyaPolyline(Vector2 playerXZ, int[] routeStops, int destHub, bool inTerminal)
        {
            EnsureKenyaGraph();
            ActivePolylineXZ.Clear();
            polyMeta.Clear();
            polyCumDist.Clear();

            void AppendPt(Vector2 p, int hwy, bool isRbt, int rbtIdx, string lbl)
            {
                if (ActivePolylineXZ.Count > 0 && (ActivePolylineXZ[ActivePolylineXZ.Count - 1] - p).sqrMagnitude < 16f) return;
                float cum = polyCumDist.Count > 0 ? polyCumDist[polyCumDist.Count - 1] + Vector2.Distance(ActivePolylineXZ[ActivePolylineXZ.Count - 1], p) : 0f;
                ActivePolylineXZ.Add(p);
                polyMeta.Add(new PolyMeta { hwyIdx = hwy, isRbt = isRbt, rbtIdx = rbtIdx, label = lbl });
                polyCumDist.Add(cum);
            }

            // 1) If starting inside an ENA Coach terminal yard, trace smoothly from player BAY 1 -> GateOUT -> onto highway!
            //    Always verify the terminal is genuinely within 75 m of the player (prevents stale ActiveInsideStage jump lines!).
            Vector2 roadStartXZ = playerXZ;
            var activeStage = BusStageZone.ActiveInsideStage;
            if (activeStage != null)
            {
                Vector2 stXZ = new(activeStage.transform.position.x, activeStage.transform.position.z);
                if (Vector2.Distance(playerXZ, stXZ) >= 75f || !activeStage.IsWorldPointInsideApron(playerXZ))
                    activeStage = null;
            }
            if (activeStage == null)
                activeStage = BusStageZone.FindNearestStage(playerXZ, 75f, requireInsideApron: true);

            if (activeStage != null)
            {
                Transform gateOut = activeStage.transform.Find("GateOUT");
                AppendPt(playerXZ, -1, false, -1, "EXIT BAY 1");
                if (gateOut != null)
                {
                    Vector2 gXZ = new(gateOut.position.x, gateOut.position.z);
                    if (Vector2.Distance(playerXZ, gXZ) < 90f)
                    {
                        Vector3 midOut = activeStage.transform.TransformPoint(new Vector3(6.8f, 0f, Mathf.Max(activeStage.assignedBayLocalCenter.z + 9f, gateOut.localPosition.z - 5f)));
                        AppendPt(new Vector2(midOut.x, midOut.z), -1, false, -1, "DRIVE OUT");
                        AppendPt(gXZ, -1, false, -1, "EXIT GATE");
                        roadStartXZ = gXZ + new Vector2(activeStage.transform.right.x, activeStage.transform.right.z).normalized * 20f;
                        AppendPt(roadStartXZ, -1, false, -1, "MERGE");
                    }
                }
            }

            // 2) Route along the real Kenyan road graph to either the temporary Garage/Fuel detour or the active destination hub
            Vector2 destXZ = HasTemporaryGpsTarget
                ? tempTargetXZ
                : KenyaNetworkData.Hubs[Mathf.Clamp(destHub, 0, KenyaNetworkData.Hubs.Length - 1)].xz;
            int startNode = FindNearestNode(kNodes, roadStartXZ);
            int goalNode = FindNearestNode(kNodes, destXZ);

            var nodePath = RunDijkstra(kNodes, kAdj, startNode, goalNode);
            if (nodePath != null && nodePath.Count > 0)
            {
                for (int i = 0; i < nodePath.Count; i++)
                {
                    int nid = nodePath[i];
                    int hi = kNodeHwy[nid];
                    int ri = kNodeRbt[nid];
                    string lbl = ri >= 0 ? "RBT" : (hi >= 0 ? KenyaNetworkData.Highways[hi].routeCode : "");
                    AppendPt(kNodes[nid], hi, ri >= 0, ri, lbl);
                }
            }
            else
            {
                AppendPt(roadStartXZ, -1, false, -1, "GPS");
                AppendPt(destXZ, -1, false, -1, "DEST");
            }

            // 3) Finish cleanly into either the temporary Garage/Fuel detour OR the destination terminal's GateIN / Bay 1!
            if (HasTemporaryGpsTarget)
            {
                AppendPt(tempTargetXZ, -1, false, -1, TemporaryTargetLabel);
                return;
            }
            var loop = StreetGameLoop.Instance;
            if (loop != null && loop.stages != null && destHub >= 0 && destHub < loop.stages.Length && loop.stages[destHub] != null)
            {
                var dstStage = loop.stages[destHub];
                void AppendGuarded(Vector2 pt, string lbl)
                {
                    if (ActivePolylineXZ.Count == 0 || Vector2.Distance(ActivePolylineXZ[ActivePolylineXZ.Count - 1], pt) < 130f)
                        AppendPt(pt, -1, false, -1, lbl);
                }
                Transform gateIn = dstStage.transform.Find("GateIN");
                if (gateIn != null)
                {
                    Vector2 gInXZ = new(gateIn.position.x, gateIn.position.z);
                    Vector2 preIn = gInXZ + new Vector2(dstStage.transform.right.x, dstStage.transform.right.z).normalized * 16f;
                    AppendGuarded(preIn, "TERMINAL ENTRY");
                    AppendGuarded(gInXZ, "ENTER TERMINAL");
                    Vector3 midIn = dstStage.transform.TransformPoint(new Vector3(6.8f, 0f, dstStage.assignedBayLocalCenter.z - 10f));
                    AppendGuarded(new Vector2(midIn.x, midIn.z), "DRIVE LANE");
                }
                Vector3 bayPos = dstStage.departureSpawnAnchor != null ? dstStage.departureSpawnAnchor.position : dstStage.transform.position;
                AppendGuarded(new Vector2(bayPos.x, bayPos.z), "BAY 1");
            }
        }

        private void UpdateNairobiOsmNavigation(Vector3 busPos, Vector3 busFwd)
        {
            var bridge = NairobiHub.EnaCoachNairobiHubBridge.Instance;
            int destHub = bridge != null ? bridge.TargetKenyaDestinationHub : 9; // Default: Kisii!
            int gwIdx = KenyaWorldPortalManager.GetExitGatewayForDestinationHub(destHub);
            Vector2 exitXZ = gwIdx switch
            {
                3 => new Vector2(-2224f, 2456f),  // Waiyaki Way / Westlands -> B3 Mai Mahiu / Narok / Kisii
                0 => new Vector2(-2224f, 2456f),  // Waiyaki Way / Westlands -> A104 Nakuru / Eldoret / Kisumu
                1 => new Vector2(8047f, -4203f),  // Mombasa Rd / JKIA -> A109 Mombasa
                _ => new Vector2(1250f, 2650f),   // Thika Superhighway -> A2 Thika
            };

            Vector2 pXZ = new(busPos.x, busPos.z);
            bool needBuild = !cachedWasNairobi || cachedDestHub != destHub || ActivePolylineXZ.Count < 2;
            if (!needBuild && Time.unscaledTime >= nextRerouteAllowedTime)
            {
                FindClosestPolyIndex(pXZ, out float dSq);
                if (dSq > 140f * 140f)
                {
                    needBuild = true;
                    nextRerouteAllowedTime = Time.unscaledTime + 3.0f;
                }
            }

            if (needBuild)
            {
                EnsureNairobiOsmGraph();
                ActivePolylineXZ.Clear(); polyMeta.Clear(); polyCumDist.Clear();
                int s = FindNearestNode(nNodes, pXZ);
                int g = FindNearestNode(nNodes, exitXZ);
                var path = RunDijkstra(nNodes, nAdj, s, g);
                void AddP(Vector2 p, string lbl)
                {
                    if (ActivePolylineXZ.Count > 0 && (ActivePolylineXZ[ActivePolylineXZ.Count - 1] - p).sqrMagnitude < 16f) return;
                    float cum = polyCumDist.Count > 0 ? polyCumDist[polyCumDist.Count - 1] + Vector2.Distance(ActivePolylineXZ[ActivePolylineXZ.Count - 1], p) : 0f;
                    ActivePolylineXZ.Add(p);
                    polyMeta.Add(new PolyMeta { hwyIdx = -1, isRbt = false, rbtIdx = -1, label = lbl });
                    polyCumDist.Add(cum);
                }
                AddP(pXZ, "NAIROBI");
                if (path != null)
                {
                    for (int i = 0; i < path.Count; i++)
                    {
                        string nm = nNodeRoadName[path[i]];
                        AddP(nNodes[path[i]], string.IsNullOrEmpty(nm) ? "NAIROBI RD" : nm.ToUpperInvariant());
                    }
                }
                AddP(exitXZ, "HIGHWAY EXIT");
                cachedWasNairobi = true;
                cachedDestHub = destHub;
            }

            string gwName = gwIdx switch
            {
                3 => "EXIT -> B3 KISII",
                0 => "EXIT -> A104 NAKURU",
                1 => "EXIT -> A109 MOMBASA",
                _ => "EXIT -> A2 THIKA",
            };
            string finalHubName = (destHub >= 0 && destHub < KenyaNetworkData.Hubs.Length)
                ? KenyaNetworkData.Hubs[destHub].name.ToUpperInvariant()
                : "KISII";
            EvaluateManeuver(pXZ, busFwd, "NAIROBI 1:1", $"{finalHubName} ({gwName})", isNairobiOsm: true);
        }

        private int FindClosestPolyIndex(Vector2 pXZ, out float bestDistSq)
        {
            int best = 0;
            bestDistSq = float.MaxValue;
            for (int i = 0; i < ActivePolylineXZ.Count; i++)
            {
                float dx = ActivePolylineXZ[i].x - pXZ.x;
                float dz = ActivePolylineXZ[i].y - pXZ.y;
                float d2 = dx * dx + dz * dz;
                if (d2 < bestDistSq) { bestDistSq = d2; best = i; }
            }
            return best;
        }

        private void EvaluateManeuver(Vector2 pXZ, Vector3 busFwd, string origName, string destName, bool isNairobiOsm)
        {
            int n = ActivePolylineXZ.Count;
            if (n < 2)
            {
                Current = new NavState { hasRoute = false, isNairobiOsmMode = isNairobiOsm, destinationName = destName, primaryInstruction = $"HEAD TO {destName}" };
                return;
            }

            int ci = FindClosestPolyIndex(pXZ, out float dSq);
            float distOff = Mathf.Sqrt(dSq);
            float curCum = polyCumDist[ci];
            float totalCum = polyCumDist[n - 1];
            float rem = Mathf.Max(0f, totalCum - curCum) + distOff;
            string curRoad = string.IsNullOrEmpty(polyMeta[ci].label) ? (isNairobiOsm ? "NBI" : "HWY") : polyMeta[ci].label;

            ManeuverKind kind = ManeuverKind.Straight;
            float manDist = rem;
            Vector2 turnXZ = ActivePolylineXZ[n - 1];
            bool hasTurn = false;
            string primary = $"CONTINUE ON {curRoad}";
            string secondary = $"TO {destName}";

            // Special: inside terminal exiting GateOUT
            if (!isNairobiOsm && BusStageZone.AnyPlayerInsideStage && ci <= 1 && n > 3)
            {
                kind = ManeuverKind.ExitGate;
                manDist = Vector2.Distance(pXZ, ActivePolylineXZ[1]);
                turnXZ = ActivePolylineXZ[1];
                hasTurn = true;
                // Check which direction the highway continues after merging
                Vector2 gateDir = (ActivePolylineXZ[2] - ActivePolylineXZ[1]).normalized;
                Vector2 hwyDir = (ActivePolylineXZ[Mathf.Min(n - 1, 5)] - ActivePolylineXZ[2]).normalized;
                float cross = gateDir.x * hwyDir.y - gateDir.y * hwyDir.x; // >0 = left, <0 = right in XZ
                string turnWord = cross > 0.25f ? "TURN LEFT" : (cross < -0.25f ? "TURN RIGHT" : "MERGE");
                string nextHwy = polyMeta[Mathf.Min(n - 1, 4)].label;
                primary = $"EXIT GATE, THEN {turnWord} ONTO {nextHwy}";
                secondary = $"FOLLOW BLUE LINE OUT TO {destName}";
            }
            else if (rem < 95f)
            {
                kind = ManeuverKind.Arrive;
                manDist = rem;
                turnXZ = ActivePolylineXZ[n - 1];
                hasTurn = true;
                primary = $"ENTER {destName}";
                secondary = isNairobiOsm ? "PRESS [ENTER] AT GATEWAY TO CONTINUE" : "PARK IN GREEN BAY 1";
            }
            else
            {
                // Scan forward up to 900m for the next roundabout, highway switch, or sharp bend!
                int curHwy = polyMeta[ci].hwyIdx;
                bool curInRbt = polyMeta[ci].isRbt;
                for (int i = ci + 1; i < n - 1; i++)
                {
                    float ahead = polyCumDist[i] - curCum;
                    if (ahead > 950f) break;
                    var pm = polyMeta[i];

                    // 1. Entering a roundabout!
                    if (!curInRbt && pm.isRbt && pm.rbtIdx >= 0)
                    {
                        // Look forward past the roundabout to see which highway we exit onto & net turn angle!
                        int exitI = i;
                        while (exitI < n - 1 && polyMeta[exitI].isRbt) exitI++;
                        string exitCode = polyMeta[Mathf.Min(n - 1, exitI + 1)].label;
                        Vector2 inDir = (ActivePolylineXZ[i] - ActivePolylineXZ[Mathf.Max(0, i - 2)]).normalized;
                        Vector2 outDir = (ActivePolylineXZ[Mathf.Min(n - 1, exitI + 3)] - ActivePolylineXZ[exitI]).normalized;
                        float ang = SignedTurnDegXZ(inDir, outDir); // + = right, - = left
                        kind = ang < -32f ? ManeuverKind.RoundaboutLeft : (ang > 32f ? ManeuverKind.RoundaboutRight : ManeuverKind.RoundaboutStraight);
                        string dirWord = ang < -32f ? "LEFT" : (ang > 32f ? "RIGHT" : "STRAIGHT");
                        string rbtName = KenyaNetworkData.Roundabouts[pm.rbtIdx].name.Replace("_Rbt", "").Replace("_", " ").ToUpperInvariant();
                        manDist = ahead;
                        turnXZ = ActivePolylineXZ[i];
                        hasTurn = true;
                        primary = $"AT RBT, EXIT {dirWord} -> {exitCode}";
                        secondary = $"{rbtName} • TOWARD {destName}";
                        break;
                    }

                    // 2. Switching highway / major T-junction!
                    if (!isNairobiOsm && curHwy >= 0 && pm.hwyIdx >= 0 && pm.hwyIdx != curHwy && ahead > 18f)
                    {
                        Vector2 inDir = (ActivePolylineXZ[i] - ActivePolylineXZ[Mathf.Max(0, i - 2)]).normalized;
                        Vector2 outDir = (ActivePolylineXZ[Mathf.Min(n - 1, i + 2)] - ActivePolylineXZ[i]).normalized;
                        float ang = SignedTurnDegXZ(inDir, outDir);
                        kind = ClassifyTurn(ang);
                        string verb = TurnVerb(kind);
                        manDist = ahead;
                        turnXZ = ActivePolylineXZ[i];
                        hasTurn = true;
                        primary = $"{verb} ONTO {pm.label}";
                        secondary = $"TOWARD {destName}";
                        break;
                    }

                    // 3. Sharp road turn (especially inside Nairobi 1:1 OSM streets!)
                    if (ahead > 28f && i >= 2 && i + 2 < n)
                    {
                        Vector2 inDir = (ActivePolylineXZ[i] - ActivePolylineXZ[i - 2]).normalized;
                        Vector2 outDir = (ActivePolylineXZ[i + 2] - ActivePolylineXZ[i]).normalized;
                        float ang = SignedTurnDegXZ(inDir, outDir);
                        float thresh = isNairobiOsm ? 44f : 56f;
                        if (Mathf.Abs(ang) >= thresh)
                        {
                            kind = ClassifyTurn(ang);
                            manDist = ahead;
                            turnXZ = ActivePolylineXZ[i];
                            hasTurn = true;
                            string nextLbl = string.IsNullOrEmpty(polyMeta[i + 1].label) ? curRoad : polyMeta[i + 1].label;
                            primary = $"{TurnVerb(kind)} ONTO {nextLbl}";
                            secondary = $"TOWARD {destName}";
                            break;
                        }
                    }
                }
            }

            // Pick a look-ahead point if no close turn yet
            if (!hasTurn)
            {
                int la = Mathf.Min(n - 1, ci + 6);
                turnXZ = ActivePolylineXZ[la];
                // Show next major town along road if National Kenya
                primary = $"STAY ON {curRoad}";
                secondary = $"TO {destName}";
            }

            Current = new NavState
            {
                hasRoute = true,
                isNairobiOsmMode = isNairobiOsm,
                offRoute = distOff > 45f,
                maneuver = kind,
                maneuverDistMeters = manDist,
                remainingMeters = rem,
                etaSeconds = rem / Mathf.Max(5f, smoothedSpeedMs),
                primaryInstruction = primary,
                secondaryInstruction = secondary,
                roadCode = curRoad,
                destinationName = destName,
                originName = origName,
                nextTurnXZ = turnXZ,
                hasNextTurn = hasTurn,
                closestIndex = ci
            };
        }

        /// <summary>Positive = turn RIGHT, Negative = turn LEFT in Unity XZ plane (X=East, Y=North/+Z).</summary>
        private static float SignedTurnDegXZ(Vector2 a, Vector2 b)
        {
            if (a.sqrMagnitude < 1e-5f || b.sqrMagnitude < 1e-5f) return 0f;
            float dot = Mathf.Clamp(Vector2.Dot(a, b), -1f, 1f);
            float cross = a.x * b.y - a.y * b.x; // >0 = CCW = LEFT in XZ!
            return -Mathf.Atan2(cross, dot) * Mathf.Rad2Deg;
        }

        private static ManeuverKind ClassifyTurn(float rightDeg)
        {
            if (rightDeg <= -110f) return ManeuverKind.SharpLeft;
            if (rightDeg <= -40f)  return ManeuverKind.TurnLeft;
            if (rightDeg <= -18f)  return ManeuverKind.SlightLeft;
            if (rightDeg >= 110f)  return ManeuverKind.SharpRight;
            if (rightDeg >= 40f)   return ManeuverKind.TurnRight;
            if (rightDeg >= 18f)   return ManeuverKind.SlightRight;
            return ManeuverKind.Straight;
        }

        private static string TurnVerb(ManeuverKind k) => k switch
        {
            ManeuverKind.SharpLeft => "SHARP LEFT",
            ManeuverKind.TurnLeft => "TURN LEFT",
            ManeuverKind.SlightLeft => "KEEP LEFT",
            ManeuverKind.SharpRight => "SHARP RIGHT",
            ManeuverKind.TurnRight => "TURN RIGHT",
            ManeuverKind.SlightRight => "KEEP RIGHT",
            _ => "CONTINUE"
        };

        public static string FormatDist(float meters)
        {
            if (meters < 1000f) return $"{Mathf.Max(10, Mathf.RoundToInt(meters / 10f) * 10)} m";
            return $"{meters / 1000f:0.0} km";
        }

        public static string FormatEta(float seconds)
        {
            int mins = Mathf.Max(1, Mathf.RoundToInt(seconds / 60f));
            if (mins < 60) return $"{mins}m";
            return $"{mins / 60}h {mins % 60:00}m";
        }
    }
}

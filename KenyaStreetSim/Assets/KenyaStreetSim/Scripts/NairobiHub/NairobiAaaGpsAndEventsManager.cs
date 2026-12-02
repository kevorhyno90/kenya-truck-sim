using System.Collections.Generic;
using KenyaStreetSim.RealWorld;
using UnityEngine;

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Pillar 3 (ETS2-Style True Spline-Following Turn-by-Turn GPS + Dynamic Nairobi Road Events):
    /// 1) Builds a lightweight navigable road graph across all 38 Nairobi road splines and runs Dijkstra
    ///    to compute the true road-following route polyline from the player coach to TargetTerminal,
    ///    producing live ETS2 turn-by-turn callouts ("IN 240 M >> TURN RIGHT ONTO THIKA RD") and feeding
    ///    the live glowing GPS ribbon on both Mini-Radar and Full [M] Metro Map!
    /// 2) Spawns 4 authentic ETS2-style Kenyan Dynamic Road Events safely on road shoulders (never blocking lanes!):
    ///    - KeNHA Roadworks Zone (Mombasa Rd) with flashing amber beacons & cones
    ///    - NTSA Police Speed Checkpoint (Thika Superhighway) with alternating red/blue strobes & live speed check
    ///    - Stalled Kenyan Lorry Breakdown (Ngong Rd) with pulsing hazards & warning triangles
    ///    - Rush-Hour Matatu Stage Surge (Moi Ave / Muthurwa) with pulsing beacons
    /// </summary>
    public sealed class NairobiAaaGpsAndEventsManager : MonoBehaviour
    {
        public static NairobiAaaGpsAndEventsManager Instance { get; private set; }

        public KenyaRealWorldAssetBank assetBank;

        public readonly List<Vector3> CurrentRoutePoints = new List<Vector3>(128);
        public string LiveNavInstruction { get; private set; } = "GPS READY • FOLLOW GREEN ROUTE TO TARGET HUB";
        public float LiveRouteDistanceMeters { get; private set; }
        public int RouteVersion { get; private set; }

        private struct GraphNode
        {
            public Vector3 pos;
            public int roadIdx;
            public string roadName;
            public List<(int to, float cost)> edges;
        }

        private sealed class RoadEventEntry
        {
            public string title;
            public string advisory;
            public Vector3 worldPos;
            public bool isNtsaSpeedCheck;
            public float speedLimitKmh;
            public Renderer strobeA;
            public Renderer strobeB;
            public Color colA;
            public Color colB;
            public float cooldown;
        }

        private readonly List<GraphNode> nodes = new List<GraphNode>(420);
        private readonly List<RoadEventEntry> roadEvents = new List<RoadEventEntry>(4);
        private NairobiHubLayoutData layout;
        private MaterialPropertyBlock mpb;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private float nextRouteUpdateTime;
        private int lastTargetTermIdx = -1;

        private void Awake()
        {
            Instance = this;
            mpb = new MaterialPropertyBlock();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            layout = NairobiHubLayoutData.GetOrBuild();
            if (assetBank == null) assetBank = FindAnyObjectByType<KenyaRealWorldAssetBank>();

            BuildRoadNavigationGraph();
            SpawnDynamicNairobiRoadEvents();
        }

        private void BuildRoadNavigationGraph()
        {
            nodes.Clear();
            if (layout == null) return;

            // Sample every road spline every ~70 m into a clean navigable graph
            for (int r = 0; r < layout.roads.Count; r++)
            {
                var rd = layout.roads[r];
                if (rd.samples.Count < 2) continue;

                int prevNode = -1;
                float accum = 999f;
                for (int s = 0; s < rd.samples.Count; s++)
                {
                    Vector3 p = rd.samples[s].position;
                    bool isEnd = (s == 0 || s == rd.samples.Count - 1);
                    if (s > 0) accum += Vector3.Distance(rd.samples[s - 1].position, p);
                    if (!isEnd && accum < 72f) continue;
                    accum = 0f;

                    int curIdx = nodes.Count;
                    nodes.Add(new GraphNode
                    {
                        pos = p,
                        roadIdx = r,
                        roadName = rd.name,
                        edges = new List<(int, float)>(6)
                    });

                    if (prevNode >= 0)
                    {
                        float d = Vector3.Distance(nodes[prevNode].pos, p);
                        // Slight preference for smooth Expressways & Superhighways (ETS2 realistic routing!)
                        float w = rd.kind == NairobiRoadKind.ExpresswayViaduct ? d * 0.78f
                                : (rd.kind == NairobiRoadKind.Superhighway ? d * 0.88f : d);
                        nodes[prevNode].edges.Add((curIdx, w));
                        nodes[curIdx].edges.Add((prevNode, w));
                    }
                    prevNode = curIdx;
                }
            }

            // Connect nearby nodes across different roads at intersections & ramps (< 46 m horizontally, < 4.5 m vertically!)
            for (int i = 0; i < nodes.Count; i++)
            {
                for (int j = i + 1; j < nodes.Count; j++)
                {
                    if (nodes[i].roadIdx == nodes[j].roadIdx) continue;
                    Vector3 a = nodes[i].pos;
                    Vector3 b = nodes[j].pos;
                    if (Mathf.Abs(a.y - b.y) > 4.5f) continue;
                    float dx = a.x - b.x;
                    float dz = a.z - b.z;
                    float d2 = dx * dx + dz * dz;
                    if (d2 < 46f * 46f)
                    {
                        float d = Mathf.Sqrt(d2) + 8f; // Small junction turn cost
                        nodes[i].edges.Add((j, d));
                        nodes[j].edges.Add((i, d));
                    }
                }
            }
        }

        private void SpawnDynamicNairobiRoadEvents()
        {
            if (layout == null) return;
            var eventsRoot = new GameObject("NairobiDynamicRoadEvents").transform;
            eventsRoot.SetParent(transform, false);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material matOrange = new Material(lit) { color = new Color(0.96f, 0.42f, 0.04f) };
            Material matWhite = assetBank?.matWhiteLine ?? new Material(lit) { color = Color.white };
            Material matDark = assetBank?.matDarkMetalTrim ?? new Material(lit) { color = new Color(0.14f, 0.16f, 0.20f) };
            Material matLens = new Material(lit) { color = Color.white };
            matLens.EnableKeyword("_EMISSION");

            (string title, string adv, Vector2 approxXZ, bool ntsa, float limit, Color cA, Color cB)[] defs =
            {
                ("KeNHA ROADWORKS (MOMBASA RD)",
                 "ETS2 EVENT: KeNHA ROADWORKS ON SHOULDER — KEEP RIGHT & PASS SAFELY!",
                 NairobiHubLayoutData.FromBackboneUV(-860f, +26f), false, 60f,
                 new Color(1.0f, 0.62f, 0.04f), new Color(1.0f, 0.36f, 0.02f)),

                ("NTSA HIGHWAY SPEED CHECK (THIKA RD)",
                 "ETS2 EVENT: NTSA POLICE SPEED CHECK AHEAD — OBEY 80 KM/H FOR CLEAN BONUS!",
                 new Vector2(820f, 940f), true, 82f,
                 new Color(0.10f, 0.36f, 1.0f), new Color(1.0f, 0.10f, 0.10f)),

                ("STALLED LORRY BREAKDOWN (NGONG RD)",
                 "ETS2 EVENT: STALLED KENYAN LORRY ON SHOULDER — WATCH WARNING TRIANGLES!",
                 new Vector2(-740f, -720f), false, 65f,
                 new Color(1.0f, 0.58f, 0.04f), new Color(1.0f, 0.12f, 0.08f)),

                ("RUSH-HOUR MATATU PICKUP (CBD EDGE)",
                 "ETS2 EVENT: BUSY KENYAN MATATU STAGE AHEAD — EXPECT SLOWING TRAFFIC!",
                 NairobiHubLayoutData.FromBackboneUV(-90f, +210f), false, 50f,
                 new Color(1.0f, 0.72f, 0.06f), new Color(1.0f, 0.48f, 0.02f))
            };

            for (int i = 0; i < defs.Length; i++)
            {
                var d = defs[i];
                if (!FindShoulderSpot(d.approxXZ, out Vector3 spot, out Vector3 fwd)) continue;

                var evGo = new GameObject($"RoadEvent_{i}_{d.title}");
                evGo.transform.SetParent(eventsRoot, false);
                evGo.transform.position = spot;
                evGo.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);

                // Place 4 crisp orange/white warning cones cleanly along shoulder edge (zero colliders, never traps bus!)
                for (int c = 0; c < 4; c++)
                {
                    float zOff = -10f + c * 6.5f;
                    MakeEventPrim(evGo.transform, PrimitiveType.Cylinder, $"Cone_{c}", new Vector3(0.4f, 0.42f, zOff), new Vector3(0.42f, 0.42f, 0.42f), matOrange);
                    MakeEventPrim(evGo.transform, PrimitiveType.Cylinder, $"ConeBand_{c}", new Vector3(0.4f, 0.50f, zOff), new Vector3(0.32f, 0.12f, 0.32f), matWhite);
                }

                // Flashing roadside warning sign / patrol bar post
                MakeEventPrim(evGo.transform, PrimitiveType.Cube, "BarBase", new Vector3(-0.6f, 0.85f, 0f), new Vector3(1.5f, 1.7f, 0.25f), matDark);
                var rA = MakeEventPrim(evGo.transform, PrimitiveType.Sphere, "StrobeA", new Vector3(-1.05f, 1.85f, 0f), Vector3.one * 0.46f, new Material(matLens)).GetComponent<Renderer>();
                var rB = MakeEventPrim(evGo.transform, PrimitiveType.Sphere, "StrobeB", new Vector3(-0.15f, 1.85f, 0f), Vector3.one * 0.46f, new Material(matLens)).GetComponent<Renderer>();

                // Place authentic parked Kenyan vehicle on shoulder (Lorry for breakdown, SUV/Probox for NTSA patrol, Matatu for rush!)
                if (assetBank?.highwayTrafficPrefabs != null && assetBank.highwayTrafficPrefabs.Length > 0)
                {
                    var vehPf = PickEventVehiclePrefab(i);
                    if (vehPf != null)
                    {
                        var parked = Instantiate(vehPf, evGo.transform);
                        parked.transform.localPosition = new Vector3(-1.8f, 0.05f, +3.5f);
                        parked.transform.localRotation = Quaternion.identity;
                        foreach (var col in parked.GetComponentsInChildren<Collider>(true)) col.enabled = false;
                        foreach (var r in parked.GetComponentsInChildren<Renderer>(true))
                            if (r.bounds.size.magnitude < 2.4f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }

                roadEvents.Add(new RoadEventEntry
                {
                    title = d.title,
                    advisory = d.adv,
                    worldPos = spot,
                    isNtsaSpeedCheck = d.ntsa,
                    speedLimitKmh = d.limit,
                    strobeA = rA,
                    strobeB = rB,
                    colA = d.cA,
                    colB = d.cB
                });
            }
        }

        private GameObject PickEventVehiclePrefab(int eventIdx)
        {
            string want = eventIdx == 1 ? "prado" : (eventIdx == 2 ? "canter" : (eventIdx == 3 ? "matatu" : "hilux"));
            foreach (var p in assetBank.highwayTrafficPrefabs)
            {
                if (p != null && p.name.ToLowerInvariant().Contains(want)) return p;
            }
            return assetBank.highwayTrafficPrefabs[0];
        }

        private bool FindShoulderSpot(Vector2 approxXZ, out Vector3 shoulderPos, out Vector3 roadFwd)
        {
            shoulderPos = Vector3.zero;
            roadFwd = Vector3.forward;
            float bestD = 120f;
            for (int r = 0; r < layout.roads.Count; r++)
            {
                var rd = layout.roads[r];
                if (rd.kind == NairobiRoadKind.ExpresswayViaduct || rd.kind == NairobiRoadKind.FlyoverDeck || rd.kind == NairobiRoadKind.ExpresswayRamp)
                    continue;
                for (int s = 4; s < rd.samples.Count - 4; s++)
                {
                    var smp = rd.samples[s];
                    if (smp.position.y > 0.8f) continue;
                    float d = Vector2.Distance(approxXZ, new Vector2(smp.position.x, smp.position.z));
                    if (d < bestD)
                    {
                        bestD = d;
                        Vector3 fwd = new Vector3(smp.tangent.x, 0f, smp.tangent.z).normalized;
                        Vector3 left = new Vector3(-fwd.z, 0f, fwd.x);
                        // Place cleanly on outer left shoulder (outside active driving lanes!)
                        shoulderPos = smp.position + left * (rd.halfWidth + 1.4f);
                        roadFwd = fwd;
                    }
                }
            }
            return bestD < 120f;
        }

        private void Update()
        {
            var veh = KenyaRealWorldDriveController.ActiveVehicleStatic;
            var econ = NairobiHubEconomyManager.Instance;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            // 1) Animate flashing road-event beacons & check player proximity!
            bool blinkPhase = Mathf.Repeat(Time.time * 4.2f, 1f) < 0.5f;
            for (int i = 0; i < roadEvents.Count; i++)
            {
                var ev = roadEvents[i];
                if (ev.cooldown > 0f) ev.cooldown -= dt;

                SetStrobe(ev.strobeA, blinkPhase, ev.colA);
                SetStrobe(ev.strobeB, !blinkPhase, ev.colB);

                if (veh != null && ev.cooldown <= 0f)
                {
                    float dist = Vector3.Distance(veh.transform.position, ev.worldPos);
                    if (dist < 62f && Mathf.Abs(veh.transform.position.y - ev.worldPos.y) < 3.5f)
                    {
                        ev.cooldown = 32f;
                        if (ev.isNtsaSpeedCheck)
                        {
                            if (veh.SpeedKmh > 95f)
                            {
                                econ?.ApplyFine(750, $"NTSA SPEED CHECK: {veh.SpeedKmh:0} KM/H IN 80 ZONE (-KSh 750)!");
                            }
                            else
                            {
                                if (econ != null) econ.AwardBonus(150, $"NTSA SPEED CHECK PASSED CLEANLY ({veh.SpeedKmh:0} KM/H) • +KSh 150 SAFE DRIVER BONUS!");
                            }
                        }
                        else
                        {
                            KenyaRealWorldDriveController.ShowGlobalToast(ev.advisory);
                        }
                    }
                }
            }

            // 2) Recompute True Spline-Following Turn-by-Turn GPS Route every 1.4 s or immediately on Target Hub change!
            if (veh != null && econ?.TargetTerminal != null && nodes.Count > 4)
            {
                bool targetChanged = econ.TargetTerminalIndex != lastTargetTermIdx;
                if (targetChanged || Time.time >= nextRouteUpdateTime)
                {
                    lastTargetTermIdx = econ.TargetTerminalIndex;
                    nextRouteUpdateTime = Time.time + 1.4f;
                    RecomputeGpsRoute(veh.transform.position, veh.transform.forward, econ.TargetTerminal.position, econ.TargetTerminal.shortLabel);
                }
            }
        }

        private void RecomputeGpsRoute(Vector3 startPos, Vector3 startFwd, Vector3 destPos, string destLabel)
        {
            int startIdx = FindNearestNode(startPos);
            int goalIdx = FindNearestNode(destPos);
            if (startIdx < 0 || goalIdx < 0) return;

            int n = nodes.Count;
            float[] dist = new float[n];
            int[] prev = new int[n];
            bool[] vis = new bool[n];
            for (int i = 0; i < n; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
            dist[startIdx] = 0f;

            // Fast O(N^2) Dijkstra over ~300 nodes (< 0.15 ms!)
            for (int iter = 0; iter < n; iter++)
            {
                int u = -1;
                float best = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    if (!vis[i] && dist[i] < best) { best = dist[i]; u = i; }
                }
                if (u < 0 || u == goalIdx) break;
                vis[u] = true;

                var edges = nodes[u].edges;
                for (int e = 0; e < edges.Count; e++)
                {
                    int v = edges[e].to;
                    if (vis[v]) continue;
                    float nd = best + edges[e].cost;
                    if (nd < dist[v])
                    {
                        dist[v] = nd;
                        prev[v] = u;
                    }
                }
            }

            CurrentRoutePoints.Clear();
            if (prev[goalIdx] < 0 && goalIdx != startIdx)
            {
                // Fallback direct segment if disconnected
                CurrentRoutePoints.Add(startPos);
                CurrentRoutePoints.Add(destPos);
                LiveRouteDistanceMeters = Vector3.Distance(startPos, destPos);
                LiveNavInstruction = $"PROCEED TOWARD {destLabel} ({LiveRouteDistanceMeters / 1000f:0.0} KM)";
                RouteVersion++;
                return;
            }

            var pathIndices = new List<int>(64);
            for (int cur = goalIdx; cur >= 0; cur = prev[cur])
                pathIndices.Add(cur);
            pathIndices.Reverse();

            CurrentRoutePoints.Add(startPos);
            float totalMeters = 0f;
            Vector3 lastP = startPos;
            for (int i = 0; i < pathIndices.Count; i++)
            {
                Vector3 wp = nodes[pathIndices[i]].pos;
                totalMeters += Vector3.Distance(lastP, wp);
                CurrentRoutePoints.Add(wp);
                lastP = wp;
            }
            totalMeters += Vector3.Distance(lastP, destPos);
            CurrentRoutePoints.Add(destPos);
            LiveRouteDistanceMeters = totalMeters;

            // Generate crisp ETS2 Turn-by-Turn Navigation Instruction for the NEXT road transition!
            BuildTurnByTurnInstruction(pathIndices, startPos, startFwd, destLabel, totalMeters);
            RouteVersion++;
        }

        private void BuildTurnByTurnInstruction(List<int> path, Vector3 startPos, Vector3 startFwd, string destLabel, float totalMeters)
        {
            if (totalMeters < 110f)
            {
                LiveNavInstruction = $"ARRIVING AT {destLabel} — PULL INTO BUS BAY 1!";
                return;
            }

            int startRoad = path.Count > 0 ? nodes[path[0]].roadIdx : -1;
            float distToTurn = 0f;
            Vector3 prevP = startPos;
            for (int i = 0; i < path.Count; i++)
            {
                var nd = nodes[path[i]];
                distToTurn += Vector3.Distance(prevP, nd.pos);
                prevP = nd.pos;

                if (nd.roadIdx != startRoad && i > 0)
                {
                    Vector3 inDir = (nd.pos - nodes[path[Mathf.Max(0, i - 1)]].pos);
                    Vector3 outDir = (i + 1 < path.Count) ? (nodes[path[i + 1]].pos - nd.pos) : inDir;
                    inDir.y = 0f; outDir.y = 0f;
                    float signedAngle = (inDir.sqrMagnitude > 1f && outDir.sqrMagnitude > 1f)
                        ? Vector3.SignedAngle(inDir.normalized, outDir.normalized, Vector3.up) : 0f;
                    string turnVerb = signedAngle > 28f ? "TURN RIGHT ONTO"
                                    : (signedAngle < -28f ? "TURN LEFT ONTO" : "CONTINUE ONTO");
                    string shortRoad = nd.roadName.Length > 28 ? nd.roadName.Substring(0, 28) : nd.roadName;
                    int roundedM = Mathf.Max(50, Mathf.RoundToInt(distToTurn / 10f) * 10);
                    LiveNavInstruction = $"IN {roundedM} M >> {turnVerb} {shortRoad.ToUpperInvariant()}  •  {totalMeters / 1000f:F1} KM";
                    return;
                }
            }

            string curRoad = path.Count > 0 ? nodes[path[0]].roadName.ToUpperInvariant() : "CORRIDOR";
            if (curRoad.Length > 28) curRoad = curRoad.Substring(0, 28);
            LiveNavInstruction = $"FOLLOW {curRoad} STRAIGHT TO {destLabel}  •  {totalMeters / 1000f:F1} KM";
        }

        private int FindNearestNode(Vector3 worldPos)
        {
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < nodes.Count; i++)
            {
                Vector3 p = nodes[i].pos;
                float dx = p.x - worldPos.x;
                float dz = p.z - worldPos.z;
                float score = Mathf.Sqrt(dx * dx + dz * dz) + Mathf.Abs(p.y - worldPos.y) * 5.0f;
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        private void SetStrobe(Renderer r, bool on, Color c)
        {
            if (r == null) return;
            r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, on ? c : new Color(0.12f, 0.12f, 0.14f));
            mpb.SetColor(EmissionColorId, on ? c * 4.5f : Color.black);
            r.SetPropertyBlock(mpb);
        }

        private static GameObject MakeEventPrim(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}

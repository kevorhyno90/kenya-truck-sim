using System.Collections.Generic;
using UnityEngine;

namespace KenyaStreetSim.RealWorld
{
    /// <summary>
    /// Living ETS2-style Kenyan AI Traffic manager streaming directly onto the real OSM road graph.
    /// Drives Keep-Left (LHT) along loaded real Kenyan roads around the player coach, transitions
    /// seamlessly across topological intersections, yields ahead of the player, and shifts cleanly
    /// with KenyaFloatingOrigin.
    /// </summary>
    public sealed class KenyaRealWorldTrafficManager : MonoBehaviour
    {
        public int maxActiveVehicles = 56;
        public float spawnMinDistM = 42f;
        public float spawnMaxDistM = 420f;
        public float despawnDistM = 580f;

        private KenyaWorldData world;
        private KenyaRealWorldAssetBank assets;
        private KenyaFloatingOrigin floatingOrigin;
        private Transform playerTransform;
        private Transform trafficRoot;

        private sealed class AiVehicle
        {
            public GameObject go;
            public int edgeIndex;
            public bool forward;
            public bool isHeavyCommercial;
            public int segIndex;
            public float segT;
            public float speedMs;
            public float cruiseSpeedMs;
            public float laneOffsetM;
            public Vector2 worldXZ;
            public Vector2 heading2;
        }

        private static bool IsHeavyCommercialPrefab(GameObject prefab)
        {
            if (prefab == null) return false;
            string n = prefab.name.ToLowerInvariant();
            return n.Contains("coach") || n.Contains("bus") || n.Contains("trailer")
                || n.Contains("truck") || n.Contains("tanker") || n.Contains("canter");
        }

        private static float ComputeLaneOffset(RoadEdge e)
        {
            float hw = e.HalfWidthMeters();
            float medW = e.MedianHalfWidthMeters();
            float maxSafe = Mathf.Max(0.45f, hw - 1.55f);
            if (e.IsDivided && medW > 0.1f)
            {
                // Keep-Left strictly on our carriageway outside the central flower/tree median!
                float laneChoice = Random.value > 0.5f ? 0.36f : 0.70f;
                return Mathf.Min(maxSafe, medW + (hw - medW) * laneChoice);
            }
            if (e.IsOneWay)
                return Mathf.Clamp(Random.Range(-hw * 0.42f, hw * 0.42f), -maxSafe, maxSafe);
            return Mathf.Min(maxSafe, Mathf.Clamp(hw * 0.48f, 1.45f, 3.20f));
        }

        private readonly List<AiVehicle> vehicles = new List<AiVehicle>(48);
        private float nextSpawnCheck;

        public int ActiveVehicleCount => vehicles.Count;

        public void Initialize(
            KenyaWorldData worldData,
            KenyaRealWorldAssetBank assetBank,
            KenyaFloatingOrigin origin,
            Transform player)
        {
            world = worldData;
            assets = assetBank;
            floatingOrigin = origin;
            playerTransform = player;

            if (trafficRoot == null)
            {
                var r = new GameObject("RealKenyaAiTraffic");
                r.transform.SetParent(transform, false);
                trafficRoot = r.transform;
            }
        }

        public void SetPlayerTransform(Transform player)
        {
            playerTransform = player;
        }

        public void ClearAll()
        {
            for (int i = 0; i < vehicles.Count; i++)
            {
                if (vehicles[i].go != null) Destroy(vehicles[i].go);
            }
            vehicles.Clear();
        }

        /// <summary>
        /// Immediately populates living Kenyan traffic (matatus, boda-bodas, tuk-tuks, cars, trucks & Expressway coaches)
        /// right around the player on Start & FastTravel so Kenyan cities NEVER look like ghost towns!
        /// </summary>
        public void PopulateImmediateAround(Vector2 playerW, int targetCount = 26)
        {
            if (world == null || assets == null || floatingOrigin == null) return;
            float savedMin = spawnMinDistM;
            float savedMax = spawnMaxDistM;
            spawnMinDistM = 28f;
            spawnMaxDistM = 260f;
            int attempts = targetCount * 6;
            for (int a = 0; a < attempts && vehicles.Count < targetCount; a++)
            {
                TrySpawnNear(playerW);
            }
            spawnMinDistM = savedMin;
            spawnMaxDistM = savedMax;
        }

        private void Update()
        {
            if (world == null || assets == null || floatingOrigin == null || playerTransform == null) return;
            if (Time.timeScale <= 0.001f) return;

            Vector2 playerW = floatingOrigin.SceneToWorldXZ(playerTransform.position);
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            // 1. Advance active vehicles & despawn far ones
            for (int i = vehicles.Count - 1; i >= 0; i--)
            {
                var v = vehicles[i];
                if (v.go == null) { vehicles.RemoveAt(i); continue; }

                float distToPlayer = Vector2.Distance(v.worldXZ, playerW);
                if (distToPlayer > despawnDistM)
                {
                    Destroy(v.go);
                    vehicles.RemoveAt(i);
                    continue;
                }

                // Safe realistic lane-aware forward yield ahead of player's 14.5m coach (ZERO rear-end clipping!)
                float targetSpeed = v.cruiseSpeedMs;
                if (distToPlayer < 42f)
                {
                    Vector2 deltaP = playerW - v.worldXZ;
                    float aheadDist = Vector2.Dot(v.heading2, deltaP);
                    Vector2 right2 = new Vector2(v.heading2.y, -v.heading2.x);
                    float latDist = Mathf.Abs(Vector2.Dot(right2, deltaP));
                    if (aheadDist > 0f && latDist < 3.4f)
                    {
                        if (aheadDist < 22f)
                            targetSpeed = 0f;
                        else
                            targetSpeed = v.cruiseSpeedMs * Mathf.InverseLerp(22f, 42f, aheadDist);
                    }
                }
                v.speedMs = Mathf.MoveTowards(v.speedMs, targetSpeed, dt * 16f);
                AdvanceAlongGraph(v, v.speedMs * dt);

                var ed = world.Edges[v.edgeIndex];
                float edgeProgress = v.forward
                    ? ((v.segIndex + v.segT) / Mathf.Max(1, ed.points.Length - 1))
                    : (1f - (v.segIndex + v.segT) / Mathf.Max(1, ed.points.Length - 1));
                float deckLift = (ed.startNode >= 0 && ed.endNode >= 0)
                    ? Mathf.Lerp(world.GetNodeEffectiveLift(ed.startNode), world.GetNodeEffectiveLift(ed.endNode), edgeProgress)
                    : 0.08f;
                float y = KenyaRealWorldElevation.SampleElevationAtWorld(world, v.worldXZ) + deckLift + 0.04f;
                v.go.transform.position = floatingOrigin.WorldToScene(v.worldXZ, y);
                if (v.heading2.sqrMagnitude > 0.001f)
                {
                    float yaw = Mathf.Atan2(v.heading2.x, v.heading2.y) * Mathf.Rad2Deg;
                    v.go.transform.rotation = Quaternion.Slerp(v.go.transform.rotation, Quaternion.Euler(0f, yaw, 0f), dt * 8f);
                }
            }

            // 2. Spawn replacement Kenyan traffic on nearby loaded OSM edges
            if (Time.time >= nextSpawnCheck && vehicles.Count < maxActiveVehicles)
            {
                nextSpawnCheck = Time.time + 0.10f;
                TrySpawnNear(playerW);
            }
        }

        private void AdvanceAlongGraph(AiVehicle v, float moveDist)
        {
            if (moveDist <= 0.0001f) return;
            RoadEdge edge = world.Edges[v.edgeIndex];
            var pts = edge.points;
            if (pts == null || pts.Length < 2) return;

            int guard = 8;
            while (moveDist > 0.001f && guard-- > 0)
            {
                Vector2 a = v.forward ? pts[v.segIndex] : pts[v.segIndex + 1];
                Vector2 b = v.forward ? pts[v.segIndex + 1] : pts[v.segIndex];
                Vector2 d = b - a;
                float segLen = Mathf.Max(0.05f, d.magnitude);
                float remain = (1f - v.segT) * segLen;

                if (moveDist < remain)
                {
                    v.segT += moveDist / segLen;
                    Vector2 fwd = d / segLen;
                    Vector2 left = new Vector2(-fwd.y, fwd.x); // Kenya Keep-Left (LHT)!
                    v.worldXZ = Vector2.Lerp(a, b, v.segT) + left * v.laneOffsetM;
                    v.heading2 = fwd;
                    return;
                }

                moveDist -= remain;
                v.segT = 0f;
                if (v.forward)
                {
                    v.segIndex++;
                    if (v.segIndex >= pts.Length - 1)
                    {
                        if (!TransitionAtNode(v, edge.endNode, v.edgeIndex))
                        {
                            // Turn around cleanly on dead-end
                            v.forward = false;
                            v.segIndex = pts.Length - 2;
                        }
                        edge = world.Edges[v.edgeIndex];
                        pts = edge.points;
                    }
                }
                else
                {
                    v.segIndex--;
                    if (v.segIndex < 0)
                    {
                        if (!TransitionAtNode(v, edge.startNode, v.edgeIndex))
                        {
                            v.forward = true;
                            v.segIndex = 0;
                        }
                        edge = world.Edges[v.edgeIndex];
                        pts = edge.points;
                    }
                }
            }
        }

        private bool TransitionAtNode(AiVehicle v, int nodeId, int prevEdgeIdx)
        {
            if (nodeId < 0 || nodeId >= world.Adjacency.Length) return false;
            var adj = world.Adjacency[nodeId];
            if (adj.Count == 0) return false;

            int bestIdx = -1;
            float bestDot = -2f;
            for (int i = 0; i < adj.Count; i++)
            {
                var a = adj[i];
                if (a.edgeIndex == prevEdgeIdx && adj.Count > 1) continue;
                var nextE = world.Edges[a.edgeIndex];
                if (nextE.points == null || nextE.points.Length < 2 || nextE.IsMeshSuppressed) continue;
                // Heavy buses, trailers & cargo trucks MUST stay on Major Routes; small vehicles can pass everywhere!
                if (v.isHeavyCommercial && !nextE.IsMajorHeavyRoute) continue;
                Vector2 dir = a.forward
                    ? (nextE.points[1] - nextE.points[0]).normalized
                    : (nextE.points[nextE.points.Length - 2] - nextE.points[nextE.points.Length - 1]).normalized;
                float score = Vector2.Dot(v.heading2, dir) + Random.Range(-0.25f, 0.25f);
                if (nextE.IsMajorHeavyRoute) score += 0.15f;
                if (score > bestDot) { bestDot = score; bestIdx = i; }
            }
            if (bestIdx < 0) return false;

            var chosen = adj[bestIdx];
            v.edgeIndex = chosen.edgeIndex;
            v.forward = chosen.forward;
            var e = world.Edges[v.edgeIndex];
            v.segIndex = v.forward ? 0 : Mathf.Max(0, e.points.Length - 2);
            v.segT = 0f;
            v.laneOffsetM = ComputeLaneOffset(e);
            return true;
        }

        private void TrySpawnNear(Vector2 playerW)
        {
            if (assets.highwayTrafficPrefabs == null || assets.highwayTrafficPrefabs.Length == 0) return;
            int ccx = Mathf.FloorToInt(playerW.x / KenyaWorldData.SpatialCellSize);
            int ccz = Mathf.FloorToInt(playerW.y / KenyaWorldData.SpatialCellSize);

            int cx = ccx + Random.Range(-1, 2);
            int cz = ccz + Random.Range(-1, 2);
            var cellEdges = world.GetEdgesInCell(cx, cz);
            if (cellEdges.Count == 0) return;

            int eIdx = cellEdges[Random.Range(0, cellEdges.Count)];
            RoadEdge edge = world.Edges[eIdx];
            if (edge.points == null || edge.points.Length < 2 || edge.IsMeshSuppressed) return;

            int seg = Random.Range(0, edge.points.Length - 1);
            bool fwd = edge.IsOneWay || Random.value > 0.5f;
            Vector2 a = fwd ? edge.points[seg] : edge.points[seg + 1];
            Vector2 b = fwd ? edge.points[seg + 1] : edge.points[seg];
            Vector2 dir = (b - a).normalized;
            Vector2 left = new Vector2(-dir.y, dir.x);
            float laneOff = ComputeLaneOffset(edge);
            Vector2 pos = Vector2.Lerp(a, b, 0.5f) + left * laneOff;

            float dPlayer = Vector2.Distance(pos, playerW);
            if (dPlayer < spawnMinDistM || dPlayer > spawnMaxDistM) return;
            for (int i = 0; i < vehicles.Count; i++)
            {
                if (Vector2.Distance(vehicles[i].worldXZ, pos) < 24f) return;
            }

            // Enforce Kenyan NTSA route segregation: Heavy Coaches/Trailers/Cargo ONLY on Major Routes;
            // Small Cars/SUVs/Taxis/Tuk-Tuks/Boda-Bodas pass freely on both Major Routes & Side Streets!
            GameObject prefab = null;
            if (!edge.IsMajorHeavyRoute)
            {
                for (int tries = 0; tries < 8; tries++)
                {
                    var cand = assets.highwayTrafficPrefabs[Random.Range(0, assets.highwayTrafficPrefabs.Length)];
                    if (cand != null && !IsHeavyCommercialPrefab(cand)) { prefab = cand; break; }
                }
            }
            else
            {
                prefab = assets.highwayTrafficPrefabs[Random.Range(0, assets.highwayTrafficPrefabs.Length)];
            }
            if ((edge.biome == RealKenyaBiome.Coast || edge.biome == RealKenyaBiome.LakeVictoria) &&
                edge.context <= RoadContext.TradingCentre && assets.prefabTukTuk != null && Random.value < 0.25f)
            {
                prefab = assets.prefabTukTuk;
            }
            else if (edge.context <= RoadContext.TradingCentre && assets.prefabBodaBoda != null && Random.value < 0.16f)
            {
                prefab = assets.prefabBodaBoda;
            }
            if (prefab == null) return;

            bool isHeavy = IsHeavyCommercialPrefab(prefab);
            if (isHeavy && !edge.IsMajorHeavyRoute) return;

            float edgeProgress = fwd ? ((seg + 0.5f) / Mathf.Max(1, edge.points.Length - 1)) : (1f - (seg + 0.5f) / Mathf.Max(1, edge.points.Length - 1));
            float spawnLift = (edge.startNode >= 0 && edge.endNode >= 0)
                ? Mathf.Lerp(world.GetNodeEffectiveLift(edge.startNode), world.GetNodeEffectiveLift(edge.endNode), edgeProgress)
                : 0.08f;
            float y = KenyaRealWorldElevation.SampleElevationAtWorld(world, pos) + spawnLift + 0.04f;
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            var go = Instantiate(prefab, floatingOrigin.WorldToScene(pos, y), Quaternion.Euler(0f, yaw, 0f), trafficRoot);
            go.name = $"KenyaAI_{prefab.name}";
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) col.enabled = false;

            float cruiseKmh = edge.roadClass <= RealRoadClass.Trunk ? Random.Range(56f, 82f)
                            : edge.roadClass <= RealRoadClass.Secondary ? Random.Range(42f, 64f)
                            : Random.Range(24f, 40f);

            vehicles.Add(new AiVehicle
            {
                go = go,
                edgeIndex = eIdx,
                forward = fwd,
                isHeavyCommercial = isHeavy,
                segIndex = seg,
                segT = 0.5f,
                speedMs = cruiseKmh / 3.6f,
                cruiseSpeedMs = cruiseKmh / 3.6f,
                laneOffsetM = laneOff,
                worldXZ = pos,
                heading2 = dir,
            });
        }
    }
}

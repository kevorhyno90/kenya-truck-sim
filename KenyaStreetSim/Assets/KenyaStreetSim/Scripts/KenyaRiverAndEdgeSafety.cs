#pragma warning disable IDE0130, IDE0090, IDE0017, IDE0031, IDE0029
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KenyaStreetSim
{
    /// <summary>
    /// Lightweight Runtime Kenya Highway Safety, Guardrail, Road-Sign, Service-Lane &amp; Zero-Underworld Rescue System:
    ///   1) Prevents the player's coach from EVER plunging into the underworld beneath a river, bridge, or steep embankment:
    ///      arrests downward drop, displays splash/recovery toast, and lifts cleanly onto the nearest highway lane!
    ///   2) Streams a small pooled ring of physical steel W-beam guardrails + reflective chevrons along sharp bends
    ///      (Narok, Mai Mahiu, Sondu switchbacks), steep escarpment drop-offs, and all 12 river bridge approaches!
    ///   3) Places authentic KeNHA speed-limit signs (50 town, 80 PSV highway, 30 hazard), END-OF-SPEED-LIMIT signs,
    ///      and concrete Jersey median dividers near major divided cities (Nairobi, Nakuru, Kisumu, Eldoret, Mombasa).
    ///   4) Runs a one-time Road-Clearance Sweeper moving any StreetTrafficLight / roadside pole sitting inside drivable
    ///      tarmac half-width cleanly outward onto the road verge so signs &amp; lights NEVER sit in the middle of lanes!
    ///   5) Adds widened paved pull-in service-lane aprons beside nearby active stations, fuel stops &amp; highway hotels.
    /// Minimal draw calls (tiny pool within 220m), ShadowCastingMode.Off on all visuals.
    /// </summary>
    public sealed class KenyaRiverAndEdgeSafety : MonoBehaviour
    {
        public static KenyaRiverAndEdgeSafety Instance { get; private set; }

        private MarcopoloBusController bus;
        private Transform poolRoot;
        private float nextFurnitureUpdate;
        private float lastRescueTime = -10f;
        private bool roadSweepDone;

        // Shared materials & textures
        private Material matSteel;
        private Material matPost;
        private Material matConcrete;
        private Material matTarmacApron;
        private Material matDrainDark;
        private Material matSignPole;
        private Material matSign80, matSign50, matSignEnd, matSignCurve, matSign30;

        // Pooled furniture slots
        private readonly List<GameObject> railPool = new(64);
        private readonly List<GameObject> signPool = new(24);
        private readonly List<GameObject> medianPool = new(28);
        private readonly List<GameObject> drainPool = new(32);
        private readonly List<GameObject> serviceApronPool = new(12);

        private int railUsed, signUsed, medianUsed, drainUsed, apronUsed;
        private Vector3 lastBuildPos = new(99999f, 0f, 99999f);

        private static readonly HashSet<int> MajorCityHubs = new() { 0, 23, 32, 35, 38 };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake()
        {
            Instance = this;
            bus = GetComponent<MarcopoloBusController>();
        }

        private void Start()
        {
            if (!EnaCoachKenyaMapBridge.IsActiveMapBridge) { enabled = false; return; }
            BuildSharedAssets();
            poolRoot = new GameObject("Kenya_Runtime_RoadSafetyAndSigns").transform;
            SweepObstructionsOffTarmacOnce();
            RebuildNearPlayer(force: true);
        }

        private void OnDestroy()
        {
            if (poolRoot != null) Destroy(poolRoot.gameObject);
            if (Instance == this) Instance = null;
        }

        private void FixedUpdate()
        {
            if (bus == null || bus.busRigidbody == null) return;
            CheckZeroUnderworldRescue();
        }

        private void Update()
        {
            if (bus == null) return;
            if (!roadSweepDone && Time.frameCount > 30) SweepObstructionsOffTarmacOnce();
            if (Time.unscaledTime < nextFurnitureUpdate) return;
            nextFurnitureUpdate = Time.unscaledTime + 0.65f;

            Vector3 p = bus.transform.position;
            if ((p - lastBuildPos).sqrMagnitude > 38f * 38f)
            {
                RebuildNearPlayer(force: false);
            }
        }

        /// <summary>
        /// Guarantees the coach NEVER falls into the underworld beneath rivers, bridges, or steep valley terrain!
        /// </summary>
        private void CheckZeroUnderworldRescue()
        {
            if (Time.time - lastRescueTime < 1.2f) return;
            Vector3 p = bus.transform.position;
            Vector2 pXZ = new(p.x, p.z);
            float groundY = KenyaNetworkData.GetElevationAt(pXZ);

            bool plungedUnderTerrain = p.y < groundY - 1.15f;
            bool fellIntoRiverBelowBridge = false;
            if (!plungedUnderTerrain)
            {
                for (int r = 0; r < KenyaNetworkData.RiverCrossings.Length; r++)
                {
                    if (!KenyaNetworkData.GetRiverCrossingPose(r, out Vector3 rc, out _, out _, out float hw)) continue;
                    float dx = p.x - rc.x, dz = p.z - rc.z;
                    float maxR = KenyaNetworkData.RiverCrossings[r].bridgeHalfLength + 24f;
                    if (dx * dx + dz * dz < maxR * maxR && p.y < rc.y - 1.55f)
                    {
                        fellIntoRiverBelowBridge = true;
                        break;
                    }
                }
            }

            // Hard safety clamp even in extreme drop below -6m
            bool abyssDrop = p.y < -10.5f;
            if (!plungedUnderTerrain && !fellIntoRiverBelowBridge && !abyssDrop) return;

            lastRescueTime = Time.time;
            Vector3 safePos = new(p.x, groundY + 0.35f, p.z);
            Quaternion safeRot = Quaternion.Euler(0f, bus.transform.eulerAngles.y, 0f);

            if (KenyaNetworkData.FindNearestRoadPoint(p, out Vector3 roadPt, out Vector3 roadFwd, out _))
            {
                Vector3 fwd = roadFwd; fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.01f)
                {
                    fwd.Normalize();
                    if (Vector3.Dot(fwd, bus.transform.forward) < 0f) fwd = -fwd;
                    Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                    safePos = roadPt - right * 3.4f;
                    safePos.y = Mathf.Max(roadPt.y, KenyaNetworkData.GetElevationAt(safePos.x, safePos.z)) + 0.32f;
                    safeRot = Quaternion.LookRotation(fwd, Vector3.up);
                }
            }

            var rb = bus.busRigidbody;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = safePos;
            rb.rotation = safeRot;
            bus.transform.SetPositionAndRotation(safePos, safeRot);
            Physics.SyncTransforms();

            string msg = fellIntoRiverBelowBridge
                ? "RIVER GUARDRAIL RESCUE — RETURNED TO BRIDGE LANE!"
                : "EMBANKMENT SAFETY RESCUE — RETURNED TO HIGHWAY LANE!";
            EnaCoachKenyaMapBridge.Instance?.rig?.ShowHudToast(msg, 3.2f);
        }

        /// <summary>
        /// Moves any stray StreetTrafficLight or roadside sign/lamp standing inside drivable highway tarmac cleanly onto the outer verge!
        /// </summary>
        private void SweepObstructionsOffTarmacOnce()
        {
            roadSweepDone = true;
            var lights = FindObjectsByType<StreetTrafficLight>();
            for (int i = 0; i < lights.Length; i++)
            {
                var tl = lights[i];
                if (tl == null) continue;
                NudgeOffRoadIfBlocking(tl.transform, clearanceFromEdge: 1.85f);
            }

            foreach (var groupName in new[] { "Kenya_Climbing_Lane_Signs", "Kenya_CurveChevrons_And_GradeWarnings", "Kenya_Roadside_Rumble_Delineators_KPLC" })
            {
                var grp = GameObject.Find(groupName);
                if (grp == null) continue;
                // Only nudge individual standalone pole objects (never batched giant world meshes!)
                for (int c = 0; c < grp.transform.childCount; c++)
                {
                    var ch = grp.transform.GetChild(c);
                    var mr = ch.GetComponent<MeshRenderer>();
                    if (mr != null && mr.bounds.size.magnitude > 16f) continue;
                    NudgeOffRoadIfBlocking(ch, clearanceFromEdge: 1.5f);
                }
            }
        }

        private static void NudgeOffRoadIfBlocking(Transform tr, float clearanceFromEdge)
        {
            Vector3 p = tr.position;
            if (!KenyaNetworkData.FindNearestRoadPoint(p, out Vector3 rp, out Vector3 rf, out float dist)) return;
            float hw = 7.4f;
            Vector2 pXZ = new(p.x, p.z);
            for (int hi = 0; hi < KenyaNetworkData.Highways.Length; hi++)
            {
                float chw = KenyaNetworkData.GetRoadHalfWidthAt(KenyaNetworkData.Highways[hi], pXZ);
                if (chw > hw) hw = chw;
            }
            if (dist >= hw + 0.65f) return;

            Vector3 rDir = Vector3.Cross(Vector3.up, new Vector3(rf.x, 0f, rf.z).normalized).normalized;
            float side = Vector3.Dot(p - rp, rDir) >= 0f ? 1f : -1f;
            Vector3 safeXZ = rp + rDir * (side * (hw + clearanceFromEdge));
            safeXZ.y = p.y;
            tr.position = safeXZ;
        }

        private void RebuildNearPlayer(bool force)
        {
            if (poolRoot == null || bus == null) return;
            Vector3 p = bus.transform.position;
            lastBuildPos = p;
            Vector2 pXZ = new(p.x, p.z);

            railUsed = 0; signUsed = 0; medianUsed = 0; drainUsed = 0; apronUsed = 0;

            bool nearMajorCity = false;
            int nearHubIdx = -1;
            float bestHubD = float.MaxValue;
            for (int h = 0; h < KenyaNetworkData.Hubs.Length; h++)
            {
                float d = Vector2.Distance(pXZ, KenyaNetworkData.Hubs[h].xz);
                if (d < bestHubD) { bestHubD = d; nearHubIdx = h; }
                if (MajorCityHubs.Contains(h) && d < 280f) nearMajorCity = true;
            }

            // Sample closest highway corridor around player (140m behind .. 240m ahead)
            int bestHi = -1;
            int bestSeg = -1;
            float bestD2 = float.MaxValue;
            IReadOnlyList<Vector3> bestPts = null;
            for (int hi = 0; hi < KenyaNetworkData.Highways.Length; hi++)
            {
                var pts = KenyaNetworkData.GetSampledHighwayReadOnly(KenyaNetworkData.Highways[hi], 14f);
                if (pts == null || pts.Count < 4) continue;
                for (int i = 0; i < pts.Count; i++)
                {
                    float dx = pts[i].x - p.x, dz = pts[i].z - p.z;
                    float d2 = dx * dx + dz * dz;
                    if (d2 < bestD2) { bestD2 = d2; bestHi = hi; bestSeg = i; bestPts = pts; }
                }
            }

            if (bestHi >= 0 && bestPts != null && bestD2 < 95f * 95f)
            {
                var hDef = KenyaNetworkData.Highways[bestHi];
                int startI = Mathf.Max(1, bestSeg - 10);
                int endI = Mathf.Min(bestPts.Count - 2, bestSeg + 18);

                for (int i = startI; i <= endI; i++)
                {
                    Vector3 a = bestPts[i], b = bestPts[i + 1];
                    Vector3 seg = b - a;
                    Vector3 flatF = new(seg.x, 0f, seg.z);
                    float segLen = flatF.magnitude;
                    if (segLen < 1.5f) continue;
                    flatF /= segLen;
                    Vector3 right = Vector3.Cross(Vector3.up, flatF).normalized;
                    Vector3 mid = (a + b) * 0.5f;
                    Vector2 midXZ = new(mid.x, mid.z);

                    // Skip placement right across active roundabout aprons or inside station gates
                    if (!KenyaNetworkData.IsClearOfAllRoundabouts(midXZ, 10f)) continue;
                    if (BusStageZone.IsNearAnyStation(mid, 38f)) continue;

                    float hw = KenyaNetworkData.GetRoadHalfWidthAt(hDef, midXZ);
                    float roadY = KenyaNetworkData.GetElevationAt(midXZ);
                    Quaternion rot = Quaternion.LookRotation(flatF, Vector3.up);

                    // Measure corner curvature & embankment steepness
                    Vector3 prevF = (bestPts[i] - bestPts[i - 1]); prevF.y = 0f;
                    float turnDeg = prevF.sqrMagnitude > 0.1f ? Vector3.Angle(prevF.normalized, flatF) : 0f;
                    float leftGroundY = KenyaNetworkData.GetElevationAt(midXZ - new Vector2(right.x, right.z) * (hw + 7f));
                    float rightGroundY = KenyaNetworkData.GetElevationAt(midXZ + new Vector2(right.x, right.z) * (hw + 7f));
                    bool steepL = (roadY - leftGroundY) > 1.15f;
                    bool steepR = (roadY - rightGroundY) > 1.15f;
                    bool nearRiver = IsNearAnyRiver(midXZ, 46f);
                    bool sharpCurve = turnDeg > 5.5f;

                    // 1. Physical W-beam guardrails on steep drops, sharp bends (Narok/Mai Mahiu!), and river approaches!
                    if (nearRiver || sharpCurve || steepL)
                        PlaceRail(mid - right * (hw + 1.05f), rot, segLen + 0.6f, roadY);
                    if (nearRiver || sharpCurve || steepR)
                        PlaceRail(mid + right * (hw + 1.05f), rot, segLen + 0.6f, roadY);

                    // 2. Concrete Jersey median blocks dividing major 4-lane/6-lane cities (Nairobi, Nakuru, Kisumu, Eldoret, Mombasa)!
                    if (nearMajorCity && hw >= 8.5f && i % 2 == 0)
                        PlaceMedian(mid, rot, segLen * 1.15f, roadY);

                    // 3. Roadside drainage trench strips right outside shoulder on rural/highland corridors!
                    if (!nearMajorCity && i % 2 == 0)
                    {
                        PlaceDrain(mid - right * (hw + 2.4f), rot, segLen + 0.4f, leftGroundY);
                        PlaceDrain(mid + right * (hw + 2.4f), rot, segLen + 0.4f, rightGroundY);
                    }

                    // 4. Authentic KeNHA Speed Limit, End-of-Limit & Sharp-Bend signage spaced cleanly on left shoulder!
                    if (i % 5 == 0)
                    {
                        Material signMat = null;
                        if (sharpCurve) signMat = matSignCurve;
                        else if (nearHubIdx >= 0 && bestHubD < 170f) signMat = matSign50;
                        else if (nearHubIdx >= 0 && bestHubD >= 170f && bestHubD < 245f) signMat = matSignEnd;
                        else if (i % 10 == 0) signMat = matSign80;
                        if (signMat != null)
                        {
                            float sY = KenyaNetworkData.GetElevationAt(midXZ - new Vector2(right.x, right.z) * (hw + 2.35f));
                            PlaceSign(mid - right * (hw + 2.35f), rot, sY, signMat);
                        }
                    }
                }
            }

            // 5. Widened paved pull-in / merge service-lane aprons beside nearby petrol stations & hotels (#7)
            for (int f = 0; f < KenyaFuelStationZone.All.Count; f++)
            {
                var fs = KenyaFuelStationZone.All[f];
                if (fs == null) continue;
                if ((fs.transform.position - p).sqrMagnitude < 230f * 230f)
                    PlaceServiceApron(fs.transform.position, fs.transform.rotation, width: 10.5f, length: 42f);
            }
            for (int m = 0; m < KenyaMealStopZone.All.Count; m++)
            {
                var ms = KenyaMealStopZone.All[m];
                if (ms == null) continue;
                if ((ms.transform.position - p).sqrMagnitude < 230f * 230f)
                    PlaceServiceApron(ms.transform.position, ms.transform.rotation, width: 12.0f, length: 48f);
            }

            HideUnused(railPool, railUsed);
            HideUnused(signPool, signUsed);
            HideUnused(medianPool, medianUsed);
            HideUnused(drainPool, drainUsed);
            HideUnused(serviceApronPool, apronUsed);
        }

        private static bool IsNearAnyRiver(Vector2 xz, float pad)
        {
            for (int r = 0; r < KenyaNetworkData.RiverCrossings.Length; r++)
            {
                if (!KenyaNetworkData.GetRiverCrossingPose(r, out Vector3 rc, out _, out _, out _)) continue;
                float rad = KenyaNetworkData.RiverCrossings[r].bridgeHalfLength + pad;
                float dx = xz.x - rc.x, dz = xz.y - rc.z;
                if (dx * dx + dz * dz < rad * rad) return true;
            }
            return false;
        }

        private void PlaceRail(Vector3 pos, Quaternion rot, float len, float groundY)
        {
            if (railUsed >= 64) return;
            var go = GetOrCreate(railPool, railUsed++, "GuardRail_Pool", () =>
            {
                var r = new GameObject("GuardRail");
                r.transform.SetParent(poolRoot, false);
                var beam = MakeVisualBox("Beam", r.transform, new(0f, 0.72f, 0f), new(0.14f, 0.28f, 1.0f), matSteel);
                var col = r.AddComponent<BoxCollider>();
                col.center = new(0f, 0.78f, 0f);
                col.size = new(0.28f, 1.35f, 1.0f);
                MakeVisualBox("PostF", r.transform, new(0f, 0.42f, -0.35f), new(0.08f, 0.84f, 0.08f), matPost);
                MakeVisualBox("PostB", r.transform, new(0f, 0.42f,  0.35f), new(0.08f, 0.84f, 0.08f), matPost);
                return r;
            });
            go.SetActive(true);
            go.transform.SetPositionAndRotation(new Vector3(pos.x, groundY, pos.z), rot);
            go.transform.localScale = new Vector3(1f, 1f, Mathf.Max(2f, len));
        }

        private void PlaceMedian(Vector3 pos, Quaternion rot, float len, float groundY)
        {
            if (medianUsed >= 28) return;
            var go = GetOrCreate(medianPool, medianUsed++, "Median_Pool", () =>
            {
                var r = new GameObject("JerseyMedian");
                r.transform.SetParent(poolRoot, false);
                MakeVisualBox("Block", r.transform, new(0f, 0.42f, 0f), new(0.58f, 0.84f, 1.0f), matConcrete);
                return r;
            });
            go.SetActive(true);
            go.transform.SetPositionAndRotation(new Vector3(pos.x, groundY, pos.z), rot);
            go.transform.localScale = new Vector3(1f, 1f, Mathf.Max(3f, len));
        }

        private void PlaceDrain(Vector3 pos, Quaternion rot, float len, float groundY)
        {
            if (drainUsed >= 32) return;
            var go = GetOrCreate(drainPool, drainUsed++, "Drain_Pool", () =>
            {
                var r = new GameObject("DrainTrench");
                r.transform.SetParent(poolRoot, false);
                MakeVisualBox("Channel", r.transform, new(0f, 0.01f, 0f), new(0.95f, 0.05f, 1.0f), matDrainDark);
                return r;
            });
            go.SetActive(true);
            go.transform.SetPositionAndRotation(new Vector3(pos.x, groundY - 0.02f, pos.z), rot);
            go.transform.localScale = new Vector3(1f, 1f, Mathf.Max(4f, len));
        }

        private void PlaceSign(Vector3 pos, Quaternion rot, float groundY, Material faceMat)
        {
            if (signUsed >= 24) return;
            var go = GetOrCreate(signPool, signUsed++, "Sign_Pool", () =>
            {
                var r = new GameObject("KeNHASign");
                r.transform.SetParent(poolRoot, false);
                MakeVisualBox("Pole", r.transform, new(0f, 1.45f, 0f), new(0.08f, 2.90f, 0.08f), matSignPole);
                var disc = GameObject.CreatePrimitive(PrimitiveType.Quad);
                disc.name = "Face";
                Destroy(disc.GetComponent<Collider>());
                disc.transform.SetParent(r.transform, false);
                disc.transform.localPosition = new(0f, 2.75f, -0.05f);
                disc.transform.localScale = new(0.92f, 0.92f, 1f);
                var mr = disc.GetComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                return r;
            });
            go.SetActive(true);
            go.transform.SetPositionAndRotation(new Vector3(pos.x, groundY, pos.z), rot);
            var face = go.transform.Find("Face")?.GetComponent<MeshRenderer>();
            if (face != null) face.sharedMaterial = faceMat;
        }

        private void PlaceServiceApron(Vector3 pos, Quaternion rot, float width, float length)
        {
            if (apronUsed >= 12) return;
            var go = GetOrCreate(serviceApronPool, apronUsed++, "Apron_Pool", () =>
            {
                var r = new GameObject("ServiceMergeLane");
                r.transform.SetParent(poolRoot, false);
                MakeVisualBox("Slab", r.transform, new(0f, 0.02f, 0f), new(1f, 0.08f, 1f), matTarmacApron);
                return r;
            });
            go.SetActive(true);
            float gy = KenyaNetworkData.GetElevationAt(pos.x, pos.z);
            go.transform.SetPositionAndRotation(new Vector3(pos.x, gy - 0.03f, pos.z), rot);
            go.transform.localScale = new Vector3(width, 1f, length);
        }

        private static GameObject GetOrCreate(List<GameObject> pool, int idx, string prefix, System.Func<GameObject> create)
        {
            while (pool.Count <= idx) pool.Add(create());
            return pool[idx];
        }

        private static void HideUnused(List<GameObject> pool, int used)
        {
            for (int i = used; i < pool.Count; i++)
                if (pool[i] != null && pool[i].activeSelf) pool[i].SetActive(false);
        }

        private static GameObject MakeVisualBox(string nm, Transform parent, Vector3 lp, Vector3 sc, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = nm;
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = lp;
            g.transform.localScale = sc;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return g;
        }

        private void BuildSharedAssets()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            matSteel = MakeMat(lit, new(0.68f, 0.72f, 0.76f), 0.55f, 0.75f);
            matPost = MakeMat(lit, new(0.24f, 0.25f, 0.28f), 0.30f, 0.45f);
            matConcrete = MakeMat(lit, new(0.64f, 0.65f, 0.63f), 0.14f, 0.0f);
            matTarmacApron = MakeMat(lit, new(0.20f, 0.21f, 0.23f), 0.18f, 0.0f);
            matDrainDark = MakeMat(lit, new(0.14f, 0.15f, 0.16f), 0.12f, 0.0f);
            matSignPole = MakeMat(lit, new(0.55f, 0.58f, 0.62f), 0.45f, 0.60f);

            matSign80 = MakeSignMat(unlit, "80", new(0.86f, 0.10f, 0.10f), Color.white, isEnd: false, isCurve: false);
            matSign50 = MakeSignMat(unlit, "50", new(0.86f, 0.10f, 0.10f), Color.white, isEnd: false, isCurve: false);
            matSign30 = MakeSignMat(unlit, "30", new(0.86f, 0.10f, 0.10f), Color.white, isEnd: false, isCurve: false);
            matSignEnd = MakeSignMat(unlit, "", new(0.12f, 0.14f, 0.18f), Color.white, isEnd: true, isCurve: false);
            matSignCurve = MakeSignMat(unlit, "!", new(0.86f, 0.10f, 0.10f), new(1.0f, 0.86f, 0.12f), isEnd: false, isCurve: true);
        }

        private static Material MakeMat(Shader sh, Color c, float sm, float mt)
        {
            var m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", sm);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", mt);
            return m;
        }

        private static Material MakeSignMat(Shader unlit, string label, Color border, Color fill, bool isEnd, bool isCurve)
        {
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float c = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - c) / c, dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color px;
                    if (isCurve)
                    {
                        bool tri = dy > -0.82f && Mathf.Abs(dx) < (0.85f - dy) * 0.52f;
                        bool inner = dy > -0.66f && Mathf.Abs(dx) < (0.72f - dy) * 0.44f;
                        px = !tri ? new Color(0, 0, 0, 0) : (inner ? fill : border);
                    }
                    else
                    {
                        if (r > 0.96f) px = new Color(0, 0, 0, 0);
                        else if (r > 0.78f && !isEnd) px = border;
                        else px = fill;
                        if (isEnd && r <= 0.92f && Mathf.Abs(dx + dy) < 0.22f) px = border;
                    }
                    tex.SetPixel(x, y, px);
                }
            }
            if (!string.IsNullOrEmpty(label))
            {
                int sx = label.Length == 1 ? 26 : 16;
                for (int i = 0; i < label.Length; i++)
                    StampMiniDigit(tex, label[i], sx + i * 16, 20, new(0.06f, 0.08f, 0.12f, 1f));
            }
            tex.Apply();
            var m = new Material(unlit);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", 1f);
            if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0.35f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_ALPHATEST_ON");
            return m;
        }

        private static void StampMiniDigit(Texture2D t, char ch, int px, int py, Color col)
        {
            string[] g = ch switch
            {
                '8' => new[] { "0110", "1001", "1001", "0110", "1001", "1001", "0110" },
                '5' => new[] { "1111", "1000", "1110", "0001", "0001", "1001", "0110" },
                '3' => new[] { "1110", "0001", "0001", "0110", "0001", "0001", "1110" },
                '0' => new[] { "0110", "1001", "1001", "1001", "1001", "1001", "0110" },
                '!' => new[] { "010",  "010",  "010",  "010",  "000",  "010",  "000"  },
                _   => new[] { "0000" }
            };
            for (int r = 0; r < g.Length; r++)
                for (int c = 0; c < g[r].Length; c++)
                    if (g[r][c] == '1')
                        for (int dy = 0; dy < 3; dy++)
                            for (int dx = 0; dx < 3; dx++)
                                t.SetPixel(px + c * 3 + dx, py + (6 - r) * 3 + dy, col);
        }
    }
}

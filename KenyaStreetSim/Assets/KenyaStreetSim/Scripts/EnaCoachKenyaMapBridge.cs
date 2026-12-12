using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Seamless bridge allowing the 8K Blender ENA Coach Marcopolo G7 (KDL 166V) to drive natively
    /// inside the first 41-Town National Kenya Highway Map (KenyaTownStreets.unity) with live AI traffic,
    /// high-FPS spatial culling of 11,500+ distant guardrails/forests/traffic, dynamic Kenyan weather & Day/Sunset/Night,
    /// 3D GPS arrows, and full [M] Kenya Map fast-travel.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class EnaCoachKenyaMapBridge : MonoBehaviour
    {
        public static EnaCoachKenyaMapBridge Instance { get; private set; }
        public static bool IsActiveMapBridge => Instance != null && Instance.isActiveAndEnabled;
        public static bool IsFullMapOpenStatic => Instance != null && Instance.routeMap != null && Instance.routeMap.IsFullMapOpen;

        public MarcopoloBusController bus;
        public EnaCoachG7RigController rig;
        public StreetGameLoop gameLoop;
        public KenyaStreetVehicle proxyVehicle;
        public KenyaRouteMapUI routeMap;

        public string CurrentTownLabel { get; private set; } = "NAIROBI CBD";

        private Rigidbody proxyRb;
        private bool miniMapLifted;
        private bool legacyCanvasesHidden;
        private float nextTownCheckTime;
        private float nextCullTime;
        private Collider[] busOwnColliders;

        // Lightweight spatial culling caches (eliminates 11,500+ un-culled guardrail/traffic/forest renderers for smooth driving!)
        private struct CullableMr
        {
            public MeshRenderer mr;
            public Vector2 posXZ;
            public float onSqr;
            public float offSqr;
            public bool lastOn;
        }
        private struct CullableForest
        {
            public MeshRenderer mr;
            public Bounds bounds;
            public bool lastOn;
        }
        private struct TrafficRenderEntry
        {
            public Transform root;
            public MeshRenderer[] renderers;
            public bool isUltraHeavy;
            public bool lastOn;
        }
        private struct CullableSkinned
        {
            public SkinnedMeshRenderer smr;
            public Transform root;
            public bool lastOn;
        }

        private readonly List<CullableMr> worldPropMrs = new(12000);
        private readonly List<CullableForest> forestMrs = new(128);
        private readonly List<TrafficRenderEntry> trafficEntries = new(200);
        private readonly List<(int idx, float d2)> trafficSortBuf = new(200);
        private readonly List<CullableSkinned> skinnedEntries = new(320);
        private bool[] trafficKeepFlags = new bool[256];
        private int propCullCursor;
        private bool trafficPostStartReindexed;

        private void Awake()
        {
            Instance = this;
            if (bus == null) bus = GetComponent<MarcopoloBusController>();
            if (rig == null) rig = GetComponent<EnaCoachG7RigController>();
            if (gameLoop == null) gameLoop = FindAnyObjectByType<StreetGameLoop>();
            if (routeMap == null) routeMap = FindAnyObjectByType<KenyaRouteMapUI>();

            busOwnColliders = GetComponentsInChildren<Collider>(true);
            if (proxyVehicle != null) proxyRb = proxyVehicle.GetComponent<Rigidbody>();

            if (gameLoop != null)
            {
                gameLoop.externalPlayerCoachMode = true;
                if (proxyVehicle != null)
                {
                    gameLoop.fleet = new[] { proxyVehicle };
                }
                gameLoop.OnExternalTeleportRequested += HandleExternalTeleportRequested;
            }

            DisableConflictingLegacySystems();
        }

        private void OnDestroy()
        {
            if (gameLoop != null)
            {
                gameLoop.OnExternalTeleportRequested -= HandleExternalTeleportRequested;
            }
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            DisableConflictingLegacySystems();

            if (bus != null && proxyVehicle != null)
            {
                SyncProxyToBus();
            }

            // Ensure StreetGameLoop is immediately Running in open-highway Free Roam mode so all 41 towns,
            // AI vehicles, streaming & [M] map are 100% open and active on Frame 1!
            if (gameLoop != null)
            {
                gameLoop.SelectGameMode(StreetGameLoop.GameMode.FreeRoamKenya, autoSelectRecommendedVehicle: false);
                if (gameLoop.State != StreetGameLoop.RunState.Running)
                {
                    gameLoop.StartRun();
                }
                KenyaRouteRoadClosures.Instance?.ApplyForCurrentRoute(force: true);
                if (bus != null && proxyVehicle != null)
                {
                    SyncProxyToBus();
                }
            }

            // Start in bright crisp Kenyan daylight matching the coach's clear daylight look!
            if (KenyaTimeOfDay.Instance != null)
            {
                KenyaTimeOfDay.Instance.ApplyPreset(KenyaTimeOfDay.TimePreset.Day);
            }

            // Tune 41-town streaming & URP graphics for silky-smooth, zero-hang driving on integrated GPUs!
            var perf = KenyaWorldPerformanceManager.Instance ?? FindAnyObjectByType<KenyaWorldPerformanceManager>();
            if (perf != null)
            {
                perf.townEnableDist = 310f;
                perf.townDisableDist = 390f;
                perf.propEnableDist = 195f;
                perf.propDisableDist = 250f;
                perf.cameraFarClip = 520f;
            }
            if (Camera.main != null)
            {
                Camera.main.farClipPlane = 520f;
                Camera.main.allowMSAA = false;
                var mainUac = Camera.main.GetUniversalAdditionalCameraData();
                if (mainUac != null) mainUac.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 310f;
            RenderSettings.fogEndDistance = 520f;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = 0.78f;
                urp.msaaSampleCount = 1;
                urp.shadowDistance = 55f;
                urp.shadowCascadeCount = 1;
            }
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Time.maximumDeltaTime = 0.08f;

            SliceWorldSpanningForestBatches();
            BuildHighFpsSpatialIndex();
            UpdateHighFpsCulling(forceAll: true);
            UpdateNearestTown();
        }

        private void Update()
        {
            if (bus == null) return;

            if (!legacyCanvasesHidden)
            {
                HideLegacyHudCanvases();
                legacyCanvasesHidden = true;
            }

            // Re-capture dynamic AiHeadL/R/BrakeL/R lights attached by KenyaSplineTraffic.Start() on frame 2!
            if (!trafficPostStartReindexed && Time.frameCount > 3)
            {
                trafficPostStartReindexed = true;
                ReindexTrafficRenderers();
                UpdateTrafficAndSkinnedCulling(forceAll: true);
            }

            if (Time.timeScale < 0.5f && (routeMap == null || !routeMap.IsFullMapOpen))
            {
                Time.timeScale = 1f;
            }

            if (!miniMapLifted && routeMap != null)
            {
                var mm = GameObject.Find("KenyaMiniMap");
                if (mm != null)
                {
                    var rt = mm.GetComponent<RectTransform>();
                    if (rt != null)
                    {
                        rt.anchoredPosition = new Vector2(12f, 42f);
                        miniMapLifted = true;
                    }
                }
            }

            // Time-slice prop distance checks (~700 props/frame = <0.12 ms, ZERO periodic burst hitches!)
            UpdateWorldPropsTimeSliced(700);

            if (Time.unscaledTime >= nextCullTime)
            {
                nextCullTime = Time.unscaledTime + 0.35f;
                UpdateTrafficAndSkinnedCulling(forceAll: false);
            }

            if (Time.unscaledTime >= nextTownCheckTime)
            {
                nextTownCheckTime = Time.unscaledTime + 0.75f;
                UpdateNearestTown();
            }
        }

        private void LateUpdate()
        {
            if (bus == null || proxyVehicle == null) return;
            SyncProxyToBus();
        }

        private void SyncProxyToBus()
        {
            if (bus == null || proxyVehicle == null) return;
            Vector3 pos = bus.transform.position;
            Quaternion rot = bus.transform.rotation;
            if (proxyRb != null)
            {
                proxyRb.position = pos;
                proxyRb.rotation = rot;
            }
            proxyVehicle.transform.SetPositionAndRotation(pos, rot);
        }

        private void HandleExternalTeleportRequested(Vector3 targetPos, Quaternion targetRot, int hubIndex)
        {
            if (bus == null) return;
            TeleportCoachToPose(targetPos, targetRot);
            SyncProxyToBus();
            UpdateHighFpsCulling(forceAll: true);
            if (KenyaNetworkData.Hubs != null && hubIndex >= 0 && hubIndex < KenyaNetworkData.Hubs.Length)
                CurrentTownLabel = KenyaNetworkData.Hubs[hubIndex].name.ToUpperInvariant();
            else
                UpdateNearestTown();
            if (rig != null)
            {
                rig.ShowHudToast($"ARRIVED AT {CurrentTownLabel} • PRESS [M] FOR 41-TOWN KENYA MAP");
            }
        }

        public void ToggleKenyaRouteMap()
        {
            if (routeMap != null) routeMap.ToggleFullMap();
        }

        /// <summary>
        /// Splits giant 8-9 km world-spanning VegBatch_* forest meshes (~5.5M tris total!) into 450m x 450m
        /// spatial tiles once at Start() so ONLY trees within ~340m of the bus ever hit the GPU vertex shader!
        /// </summary>
        private static void SliceWorldSpanningForestBatches()
        {
            var forestRoot = GameObject.Find("Kenya_Authentic_Forests_And_Vegetation");
            if (forestRoot == null) return;

            const float tileSize = 450f;
            var toSlice = new List<Transform>();
            for (int i = 0; i < forestRoot.transform.childCount; i++)
            {
                var ch = forestRoot.transform.GetChild(i);
                var mr = ch.GetComponent<MeshRenderer>();
                var mf = ch.GetComponent<MeshFilter>();
                if (mr == null || mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                Vector3 sz = mr.bounds.size;
                if (sz.x > 900f || sz.z > 900f) toSlice.Add(ch);
            }

            foreach (var ch in toSlice)
            {
                var mr = ch.GetComponent<MeshRenderer>();
                var mf = ch.GetComponent<MeshFilter>();
                var mesh = mf.sharedMesh;
                var mat = mr.sharedMaterial;
                if (mesh == null || mat == null) continue;

                var verts = mesh.vertices;
                var norms = mesh.normals;
                var uvs = mesh.uv;
                var colors = mesh.colors32;
                var tris = mesh.triangles;
                bool hasNorm = norms != null && norms.Length == verts.Length;
                bool hasUv = uvs != null && uvs.Length == verts.Length;
                bool hasCol = colors != null && colors.Length == verts.Length;
                Matrix4x4 l2w = ch.localToWorldMatrix;

                var buckets = new Dictionary<long, List<int>>();
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    Vector3 wp = l2w.MultiplyPoint3x4((verts[i0] + verts[i1] + verts[i2]) * (1f / 3f));
                    int gx = Mathf.FloorToInt(wp.x / tileSize);
                    int gz = Mathf.FloorToInt(wp.z / tileSize);
                    long key = ((long)gx << 32) ^ (uint)gz;
                    if (!buckets.TryGetValue(key, out var list))
                    {
                        list = new List<int>(1024);
                        buckets[key] = list;
                    }
                    list.Add(i0); list.Add(i1); list.Add(i2);
                }

                if (buckets.Count <= 1) continue;

                foreach (var kv in buckets)
                {
                    var bTris = kv.Value;
                    var vMap = new Dictionary<int, int>(bTris.Count / 2);
                    var nVerts = new List<Vector3>(bTris.Count / 2);
                    var nNorms = hasNorm ? new List<Vector3>(bTris.Count / 2) : null;
                    var nUvs = hasUv ? new List<Vector2>(bTris.Count / 2) : null;
                    var nCols = hasCol ? new List<Color32>(bTris.Count / 2) : null;
                    var nTris = new int[bTris.Count];

                    for (int k = 0; k < bTris.Count; k++)
                    {
                        int oldIdx = bTris[k];
                        if (!vMap.TryGetValue(oldIdx, out int newIdx))
                        {
                            newIdx = nVerts.Count;
                            vMap[oldIdx] = newIdx;
                            nVerts.Add(verts[oldIdx]);
                            if (hasNorm) nNorms.Add(norms[oldIdx]);
                            if (hasUv) nUvs.Add(uvs[oldIdx]);
                            if (hasCol) nCols.Add(colors[oldIdx]);
                        }
                        nTris[k] = newIdx;
                    }

                    var tileMesh = new Mesh { name = ch.name + "_Tile" };
                    if (nVerts.Count > 65000) tileMesh.indexFormat = IndexFormat.UInt32;
                    tileMesh.SetVertices(nVerts);
                    if (hasNorm) tileMesh.SetNormals(nNorms);
                    if (hasUv) tileMesh.SetUVs(0, nUvs);
                    if (hasCol) tileMesh.SetColors(nCols);
                    tileMesh.SetTriangles(nTris, 0);
                    tileMesh.RecalculateBounds();

                    var tileGo = new GameObject(ch.name + "_Tile");
                    tileGo.transform.SetParent(forestRoot.transform, false);
                    tileGo.transform.SetPositionAndRotation(ch.position, ch.rotation);
                    tileGo.transform.localScale = ch.localScale;
                    tileGo.AddComponent<MeshFilter>().sharedMesh = tileMesh;
                    var tmr = tileGo.AddComponent<MeshRenderer>();
                    tmr.sharedMaterial = mat;
                    tmr.shadowCastingMode = ShadowCastingMode.Off;
                    tmr.receiveShadows = false;
                }

                // Disable the giant world-spanning parent batch cleanly (replaced by spatial tiles!)
                mr.enabled = false;
            }
        }

        private void BuildHighFpsSpatialIndex()
        {
            worldPropMrs.Clear();
            forestMrs.Clear();
            trafficEntries.Clear();

            // 1. Index 11,500+ individual guardrails, markets, boda stages, wildlife & cliffs for tight 260m distance culling
            foreach (var rootName in new[]
            {
                "Kenya_Escarpment_WBeam_Guardrails",
                "Kenya_BodaBoda_Stages",
                "Kenya_10_Roadside_Markets",
                "Kenya_Narok_Tsavo_Wildlife_Crossings",
                "Kenya_Rift_Volcanic_Cliffs",
                "Kenya_Climbing_Lane_Signs"
            })
            {
                var g = GameObject.Find(rootName);
                if (g == null) continue;
                var mrs = g.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < mrs.Length; i++)
                {
                    var mr = mrs[i];
                    if (mr == null) continue;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    Vector3 c = mr.bounds.center;
                    worldPropMrs.Add(new CullableMr { mr = mr, posXZ = new Vector2(c.x, c.z), onSqr = 230f * 230f, offSqr = 270f * 270f, lastOn = mr.enabled });
                }
            }

            // Also disable costly shadows on town meshes & add ultra-heavy decorative station buses (>5k tris/part) to tight 110m culling!
            foreach (var townGroup in new[] { "Kenya_41_Towns_And_Stages", "Kenya_Modern_Cities_Flyovers_Hotels_Schools", "Nairobi_CBD_Core" })
            {
                var tg = GameObject.Find(townGroup);
                if (tg == null) continue;
                var mrs = tg.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < mrs.Length; i++)
                {
                    var mr = mrs[i];
                    if (mr == null) continue;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    if (mr.transform.parent != null && mr.transform.parent.name.IndexOf("Marcopolo_Real_1800_DD", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        // Ultra-heavy decorative station coaches (16.5k tris per part!) only render within ~90 m
                        Vector3 c = mr.bounds.center;
                        worldPropMrs.Add(new CullableMr { mr = mr, posXZ = new Vector2(c.x, c.z), onSqr = 90f * 90f, offSqr = 110f * 110f, lastOn = mr.enabled });
                    }
                }
            }

            // 2. Index sliced forest tiles for tight bounds-distance culling & zero tree shadow cost
            var forestRoot = GameObject.Find("Kenya_Authentic_Forests_And_Vegetation");
            if (forestRoot != null)
            {
                var mrs = forestRoot.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < mrs.Length; i++)
                {
                    var mr = mrs[i];
                    if (mr == null || !mr.enabled) continue; // Skip already-disabled unsliced world batches!
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    forestMrs.Add(new CullableForest { mr = mr, bounds = mr.bounds, lastOn = mr.enabled });
                }
            }

            // 3. Index all 176 AI traffic vehicles (11.7M tris total!) so only the nearest few render their meshes
            ReindexTrafficRenderers();

            // 4. Index pedestrians / crossing guards / officers (233 SkinnedMeshRenderers, ~350k tris skinned on CPU!)
            skinnedEntries.Clear();
            var smrs = FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include);
            for (int i = 0; i < smrs.Length; i++)
            {
                var s = smrs[i];
                if (s == null || s.transform.IsChildOf(transform)) continue;
                s.shadowCastingMode = ShadowCastingMode.Off;
                s.updateWhenOffscreen = false;
                skinnedEntries.Add(new CullableSkinned { smr = s, root = s.rootBone != null ? s.rootBone : s.transform, lastOn = s.enabled });
            }
        }

        private void ReindexTrafficRenderers()
        {
            trafficEntries.Clear();
            var trafficRoot = GameObject.Find("Kenya_Highway_LHT_Traffic");
            if (trafficRoot == null) return;
            for (int i = 0; i < trafficRoot.transform.childCount; i++)
            {
                Transform ch = trafficRoot.transform.GetChild(i);
                var mrs = ch.GetComponentsInChildren<MeshRenderer>(true);
                long tris = 0;
                for (int k = 0; k < mrs.Length; k++)
                {
                    if (mrs[k] == null) continue;
                    mrs[k].shadowCastingMode = ShadowCastingMode.Off;
                    var mf = mrs[k].GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) tris += mf.sharedMesh.GetIndexCount(0) / 3;
                }
                trafficEntries.Add(new TrafficRenderEntry { root = ch, renderers = mrs, isUltraHeavy = tris > 60000, lastOn = true });
            }
            if (trafficKeepFlags.Length < trafficEntries.Count) trafficKeepFlags = new bool[trafficEntries.Count + 32];
        }

        private void UpdateHighFpsCulling(bool forceAll)
        {
            if (bus == null) return;
            UpdateWorldPropsTimeSliced(worldPropMrs.Count, forceAll);
            UpdateTrafficAndSkinnedCulling(forceAll);
        }

        /// <summary>Checks a rolling slice of world props per frame so culling never causes periodic burst hitches.</summary>
        private void UpdateWorldPropsTimeSliced(int budget, bool forceAll = false)
        {
            int n = worldPropMrs.Count;
            if (n == 0 || bus == null) return;
            Vector3 p = bus.transform.position;
            int count = Mathf.Min(budget, n);
            for (int k = 0; k < count; k++)
            {
                if (propCullCursor >= n) propCullCursor = 0;
                int i = propCullCursor++;
                var e = worldPropMrs[i];
                if (e.mr == null) continue;
                float dx = e.posXZ.x - p.x;
                float dz = e.posXZ.y - p.z;
                float d2 = dx * dx + dz * dz;
                bool want = d2 <= (e.lastOn ? e.offSqr : e.onSqr);
                if (forceAll || want != e.lastOn)
                {
                    e.mr.enabled = want;
                    e.lastOn = want;
                    worldPropMrs[i] = e;
                }
            }
        }

        private void UpdateTrafficAndSkinnedCulling(bool forceAll)
        {
            if (bus == null) return;
            Vector3 p = bus.transform.position;

            // 1. Forest tiles (bounds distance <= 300m)
            const float forestDistSqr = 300f * 300f;
            for (int i = 0; i < forestMrs.Count; i++)
            {
                var f = forestMrs[i];
                if (f.mr == null) continue;
                bool want = f.bounds.SqrDistance(p) <= forestDistSqr;
                if (forceAll || want != f.lastOn)
                {
                    f.mr.enabled = want;
                    f.lastOn = want;
                    forestMrs[i] = f;
                }
            }

            // 2. AI Traffic visual pool: nearest 8 within 180m; ultra-heavy (>60k tri) models only within 85m!
            const float trafficDistSqr = 180f * 180f;
            const float heavyDistSqr = 85f * 85f;
            const int maxVisibleTraffic = 8;
            trafficSortBuf.Clear();
            for (int i = 0; i < trafficEntries.Count; i++)
            {
                var te = trafficEntries[i];
                trafficKeepFlags[i] = false;
                if (te.root == null || !te.root.gameObject.activeInHierarchy) continue;
                Vector3 tp = te.root.position;
                float dx = tp.x - p.x;
                float dz = tp.z - p.z;
                float d2 = dx * dx + dz * dz;
                if (d2 <= (te.isUltraHeavy ? heavyDistSqr : trafficDistSqr))
                    trafficSortBuf.Add((i, d2));
            }
            trafficSortBuf.Sort((a, b) => a.d2.CompareTo(b.d2));
            int keepCount = Mathf.Min(maxVisibleTraffic, trafficSortBuf.Count);
            for (int k = 0; k < keepCount; k++) trafficKeepFlags[trafficSortBuf[k].idx] = true;

            for (int i = 0; i < trafficEntries.Count; i++)
            {
                var te = trafficEntries[i];
                bool want = trafficKeepFlags[i];
                if (forceAll || want != te.lastOn)
                {
                    for (int m = 0; m < te.renderers.Length; m++)
                        if (te.renderers[m] != null) te.renderers[m].enabled = want;
                    te.lastOn = want;
                    trafficEntries[i] = te;
                }
            }

            // 3. Skinned pedestrians/officers: only skin & draw within 75 m (huge CPU skinning saving!)
            const float skinOnSqr = 75f * 75f;
            const float skinOffSqr = 90f * 90f;
            for (int i = 0; i < skinnedEntries.Count; i++)
            {
                var s = skinnedEntries[i];
                if (s.smr == null || s.root == null) continue;
                Vector3 sp = s.root.position;
                float dx = sp.x - p.x;
                float dz = sp.z - p.z;
                float d2 = dx * dx + dz * dz;
                bool want = d2 <= (s.lastOn ? skinOffSqr : skinOnSqr);
                if (forceAll || want != s.lastOn)
                {
                    s.smr.enabled = want;
                    s.lastOn = want;
                    skinnedEntries[i] = s;
                }
            }
        }

        private void TeleportCoachToPose(Vector3 targetPos, Quaternion targetRot)
        {
            float groundY = KenyaNetworkData.GetElevationAt(targetPos.x, targetPos.z);
            Vector3 probe = new(targetPos.x, Mathf.Max(targetPos.y, groundY) + 18f, targetPos.z);
            var hits = Physics.RaycastAll(probe, Vector3.down, 45f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = float.NegativeInfinity;
            for (int i = 0; i < hits.Length; i++)
            {
                if (IsOwnCollider(hits[i].collider)) continue;
                if (hits[i].point.y > bestY) bestY = hits[i].point.y;
            }
            if (bestY > -500f) groundY = bestY;

            Vector3 finalPos = new(targetPos.x, groundY + 0.14f, targetPos.z);
            Vector3 flatFwd = targetRot * Vector3.forward;
            flatFwd.y = 0f;
            Quaternion finalRot = flatFwd.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flatFwd.normalized, Vector3.up) : Quaternion.identity;

            var rb = bus.busRigidbody != null ? bus.busRigidbody : bus.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = finalPos;
                rb.rotation = finalRot;
            }
            bus.transform.SetPositionAndRotation(finalPos, finalRot);
            Physics.SyncTransforms();
        }

        private bool IsOwnCollider(Collider c)
        {
            if (c == null || busOwnColliders == null) return false;
            for (int i = 0; i < busOwnColliders.Length; i++)
                if (busOwnColliders[i] == c) return true;
            return false;
        }

        private void UpdateNearestTown()
        {
            if (bus == null || KenyaNetworkData.Hubs == null || KenyaNetworkData.Hubs.Length == 0) return;
            Vector2 pXZ = new(bus.transform.position.x, bus.transform.position.z);
            int bestIdx = 0;
            float bestD2 = float.MaxValue;
            for (int i = 0; i < KenyaNetworkData.Hubs.Length; i++)
            {
                float d2 = (KenyaNetworkData.Hubs[i].xz - pXZ).sqrMagnitude;
                if (d2 < bestD2) { bestD2 = d2; bestIdx = i; }
            }
            CurrentTownLabel = KenyaNetworkData.Hubs[bestIdx].name.ToUpperInvariant();
        }

        private void DisableConflictingLegacySystems()
        {
            var oldCam = Camera.main != null ? Camera.main.GetComponent<KenyaStreetCamera>() : FindAnyObjectByType<KenyaStreetCamera>();
            if (oldCam != null) oldCam.enabled = false;

            DisableBehaviour<KenyaStreetAudio>();
            DisableBehaviour<KenyaStreetHUD>();
            DisableBehaviour<KenyaEts2RouteAdvisor>();
            DisableBehaviour<KenyaDriverWalkAround>();
            DisableBehaviour<KenyaBussidGarageUI>();
            DisableBehaviour<KenyaBusCareerManager>();
            DisableBehaviour<KenyaDynamicAccidentManager>();
            DisableBehaviour<KenyaUltraGraphicsController>();

            var oldFleet = GameObject.Find("PlayerFleet");
            if (oldFleet != null) oldFleet.SetActive(false);

            HideLegacyHudCanvases();
        }

        private static void HideLegacyHudCanvases()
        {
            foreach (var nm in new[] { "KenyaStreetCanvas", "KenyaEts2RouteAdvisorCanvas", "KenyaBussidGarageCanvas" })
            {
                var go = GameObject.Find(nm);
                if (go != null && go.activeSelf) go.SetActive(false);
            }
        }

        private static void DisableBehaviour<T>() where T : MonoBehaviour
        {
            var inst = FindAnyObjectByType<T>();
            if (inst != null) inst.enabled = false;
        }
    }
}

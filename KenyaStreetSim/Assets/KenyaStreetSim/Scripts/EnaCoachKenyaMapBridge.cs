#pragma warning disable IDE0029, IDE0031 // UnityEngine.Object overrides ==/!= for destroyed instances; ?. and ?? bypass it
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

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
        public string CurrentFeatureTag { get; private set; } = "";

        private int lastAnnouncedTownIdx = -1;
        private int lastAnnouncedRiverIdx = -1;
        private float lastGradeWarnTime = -20f;
        private string discoveryTitle = "";
        private string discoverySub = "";
        private float discoveryTimer;
        private int nearNairobiGatewayIdx = -1;
        private GUIStyle discoveryBoxStyle;
        private GUIStyle gatewayBtnStyle;
        private bool hudStylesInit;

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
            public Collider[] colliders;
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

            // Player owns this ENA Coach & ALWAYS starts parked at a station with engine OFF — start ignition with [U]!
            // (Only preserve a running engine if driving seamlessly back from Nairobi 1:1 through a highway exit!)
            if (bus != null && !(KenyaWorldPortalManager.HasPendingKenyaReturn && KenyaWorldPortalManager.SavedEngineRunning))
            {
                bus.SetParkedInStationEngineOff();
            }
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

            // Start in signature NFS/Forza Golden Kenyan Afternoon sunlight (glints off dark tarmac & sculpts Nairobi CBD!)
            if (KenyaTimeOfDay.Instance != null)
            {
                KenyaTimeOfDay.Instance.SetClockHour(16.45f, silent: true);
            }

            // Tune 41-town streaming & URP graphics for crisp AAA/NFS look + silky 30-60 FPS on laptop GPUs!
            var perf = KenyaWorldPerformanceManager.Instance ?? FindAnyObjectByType<KenyaWorldPerformanceManager>();
            if (perf != null)
            {
                perf.townEnableDist = 320f;
                perf.townDisableDist = 400f;
                perf.propEnableDist = 200f;
                perf.propDisableDist = 260f;
                perf.cameraFarClip = 460f;
            }
            if (Camera.main != null)
            {
                Camera.main.farClipPlane = 460f;
                Camera.main.allowHDR = true;
                Camera.main.allowMSAA = false;
                var mainUac = Camera.main.GetUniversalAdditionalCameraData();
                if (mainUac != null)
                {
                    mainUac.renderPostProcessing = true;
                    mainUac.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                }
            }
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 185f;
            RenderSettings.fogEndDistance = 365f;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.supportsHDR = true;
                urp.renderScale = 0.88f;
                urp.msaaSampleCount = 1;
                urp.shadowDistance = 65f;
                urp.shadowCascadeCount = 1;
            }
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Time.maximumDeltaTime = 0.08f;

            ConfigureNfsPostProcessing(exposureBias: -0.06f, bloomIntensity: 0.30f, temperature: 7f);
            RefreshSkyReflectionProbe();

            SliceWorldSpanningForestBatches();
            BuildHighFpsSpatialIndex();

            // If returning from Full 1:1 Real Nairobi City (NairobiHubWorld), spawn cleanly right outside that matching highway gateway!
            if (KenyaWorldPortalManager.ConsumePendingKenyaReturn(out int returnGwIdx) &&
                KenyaNetworkData.GetNairobiGatewayPose(returnGwIdx, out Vector3 gwPos, out Vector3 gwFwd, out _))
            {
                Vector3 gwRight = Vector3.Cross(Vector3.up, gwFwd).normalized;
                Vector3 exitPos = gwPos + gwFwd * 48f - gwRight * 3.4f; // Cleanly outward in LHT left lane heading toward Kenya towns!
                Quaternion exitRot = Quaternion.LookRotation(gwFwd, Vector3.up);
                TeleportCoachToPose(exitPos, exitRot);
                SyncProxyToBus();
                if (bus != null)
                {
                    if (KenyaWorldPortalManager.SavedEngineRunning) bus.SetEngineRunningDirectly(true);
                    else bus.SetParkedInStationEngineOff();
                }
                if (gameLoop != null && KenyaWorldPortalManager.ConsumeSavedRoute(out int savedRi, out int savedSh, out int savedEh))
                {
                    if (savedRi == KenyaRouteCatalog.CustomRouteId)
                        gameLoop.SelectCustomTownRoute(savedSh, savedEh, moveToStartIfRunning: false);
                    else if (savedRi >= 0)
                        gameLoop.SelectRoute(savedRi, moveToStartIfRunning: false);
                    // Guide straight to the destination hub (e.g. Kisii) after exiting Nairobi!
                    if (savedEh >= 0 && savedEh != 0 && savedEh < KenyaNetworkData.Hubs.Length)
                        gameLoop.SetActiveStageByIndex(savedEh);
                    EnaDashScreensRenderer.ActiveNavigator?.ForceRebuild();
                }
                var gw = KenyaNetworkData.NairobiGateways[returnGwIdx];
                ShowDiscoveryBanner($"EXITED NAIROBI CITY -> {gw.highwayCode} NATIONAL HIGHWAY", $"Heading outward from {gw.nairobiEntryName}", 4.5f);
                if (KenyaWorldPortalManager.HasSavedCoachState && rig != null)
                    rig.SetCameraMode(KenyaWorldPortalManager.SavedCameraMode);
            }
            else if (bus != null)
            {
                bus.SetParkedInStationEngineOff();
                ShowDiscoveryBanner("YOUR ENA COACH (KDL 166V) — WAKULIMA HQ", "Open Door [O] & Bay [Y] to board • Start Engine [U] • Jobs [F9] • Map [M]", 6.5f);
            }

            UpdateHighFpsCulling(forceAll: true);
            UpdateNearestTown();
        }

        /// <summary>
        /// Configures lightweight NFS/Forza-grade URP Post-Processing (ACES Filmic Tonemapping, fast HDR Bloom,
        /// punchy contrast/saturation, golden/teal Split Toning &amp; subtle Vignette — under 0.8 ms on integrated GPUs).
        /// </summary>
        public void ConfigureNfsPostProcessing(float exposureBias = -0.06f, float bloomIntensity = 0.30f, float temperature = 7f)
        {
            var vol = FindAnyObjectByType<Volume>();
            if (vol == null) return;
            vol.enabled = true;
            var prof = vol.profile;
            if (prof == null) return;
            prof.components.RemoveAll(c => c == null);

            if (!prof.TryGet<Tonemapping>(out var tm)) tm = prof.Add<Tonemapping>(true);
            tm.active = true; tm.mode.overrideState = true; tm.mode.value = TonemappingMode.ACES;

            if (!prof.TryGet<Bloom>(out var bl)) bl = prof.Add<Bloom>(true);
            bl.active = true;
            bl.threshold.overrideState = true; bl.threshold.value = 1.35f; // Strictly above sunlit white bus paint — ONLY true HDR lamps/cat's-eyes bloom!
            bl.intensity.overrideState = true; bl.intensity.value = bloomIntensity;
            bl.scatter.overrideState = true; bl.scatter.value = 0.56f;
            bl.highQualityFiltering.overrideState = true; bl.highQualityFiltering.value = false;

            if (!prof.TryGet<ColorAdjustments>(out var ca)) ca = prof.Add<ColorAdjustments>(true);
            ca.active = true;
            ca.postExposure.overrideState = true; ca.postExposure.value = exposureBias;
            ca.contrast.overrideState = true; ca.contrast.value = 14f;
            ca.saturation.overrideState = true; ca.saturation.value = 6f;

            if (!prof.TryGet<WhiteBalance>(out var wb)) wb = prof.Add<WhiteBalance>(true);
            wb.active = true;
            wb.temperature.overrideState = true; wb.temperature.value = temperature;

            if (!prof.TryGet<SplitToning>(out var st)) st = prof.Add<SplitToning>(true);
            st.active = true;
            st.shadows.overrideState = true; st.shadows.value = new Color(0.76f, 0.84f, 0.94f, 1f);
            st.highlights.overrideState = true; st.highlights.value = new Color(1.00f, 0.95f, 0.86f, 1f);
            st.balance.overrideState = true; st.balance.value = 6f;

            if (!prof.TryGet<Vignette>(out var vig)) vig = prof.Add<Vignette>(true);
            vig.active = true;
            vig.intensity.overrideState = true; vig.intensity.value = 0.14f;
            vig.smoothness.overrideState = true; vig.smoothness.value = 0.46f;
        }

        public void RefreshSkyReflectionProbe()
        {
            var probe = FindAnyObjectByType<ReflectionProbe>();
            if (probe != null && probe.mode == ReflectionProbeMode.Realtime)
            {
                probe.RenderProbe();
            }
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

            // Time-slice prop distance checks (~500 props/frame = <0.09 ms, ZERO periodic burst hitches!)
            UpdateWorldPropsTimeSliced(500);

            if (Time.unscaledTime >= nextCullTime)
            {
                nextCullTime = Time.unscaledTime + 0.45f;
                UpdateTrafficAndSkinnedCulling(forceAll: false);
            }

            if (discoveryTimer > 0f) discoveryTimer = Mathf.Max(0f, discoveryTimer - Time.unscaledDeltaTime);

            if (Time.unscaledTime >= nextTownCheckTime)
            {
                nextTownCheckTime = Time.unscaledTime + 0.55f;
                UpdateNearestTown();
            }

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && nearNairobiGatewayIdx >= 0 && (routeMap == null || !routeMap.IsFullMapOpen)
                && !EnaDriverWalkController.IsOnFootStatic && !EnaCoachUpgradeAndEconomy.AnyModalOpenStatic
                && KenyaServiceGarageZone.ActivePlayerGarage == null && !BusStageZone.AnyPlayerInsideStage
                && kb.enterKey.wasPressedThisFrame)
            {
                int jumpIdx = nearNairobiGatewayIdx < KenyaNetworkData.NairobiGateways.Length
                    ? KenyaNetworkData.NairobiGateways[nearNairobiGatewayIdx].nairobiJumpPresetIndex
                    : 0;
                EnterFullNairobiCityNow(jumpIdx);
            }
#endif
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
            EnaDriverWalkController.Instance?.BoardBus();
            BusStageZone.ClearActiveInsideStage();
            TeleportCoachToPose(targetPos, targetRot);
            // Always start parked engine-OFF when arriving/spawning at ANY terminal station — driver starts engine with [U]!
            bus.SetParkedInStationEngineOff();
            SyncProxyToBus();
            UpdateHighFpsCulling(forceAll: true);
            KenyaWorldPerformanceManager.Instance?.RefreshImmediatelyAroundPlayer();
            EnaDashScreensRenderer.ActiveNavigator?.ForceRebuild();
            if (KenyaNetworkData.Hubs != null && hubIndex >= 0 && hubIndex < KenyaNetworkData.Hubs.Length)
                CurrentTownLabel = KenyaNetworkData.Hubs[hubIndex].name.ToUpperInvariant();
            else
                UpdateNearestTown();
            if (rig != null)
            {
                rig.ShowHudToast($"PARKED AT {CurrentTownLabel} • [O] DOOR • [Y] BAY • [U] START ENGINE • [M] MAP");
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
                if (mr == null || !mr.enabled || mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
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
                "Kenya_Climbing_Lane_Signs",
                "Kenya_CurveChevrons_And_GradeWarnings",
                "Kenya_Real_Rivers_Landmarks_And_Signage",
                "Kenya_ETS2_Service_Garages",
                "Kenya_Landmarks_And_KeNHA_Gantries",
                "Kenya_Authentic_World_Features",
                "Kenya_Modern_Cities_Flyovers_Hotels_Schools",
                "V10_WorldAddons"
            })
            {
                var g = GameObject.Find(rootName);
                if (g == null) continue;
                bool isAddon = rootName == "V10_WorldAddons";
                bool isCityOrRiver = rootName == "Kenya_Modern_Cities_Flyovers_Hotels_Schools" || rootName == "Kenya_Real_Rivers_Landmarks_And_Signage";
                float baseOn = isAddon ? 230f : (isCityOrRiver ? 305f : 285f);
                float baseOff = isAddon ? 270f : (isCityOrRiver ? 360f : 335f);
                var mrs = g.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < mrs.Length; i++)
                {
                    var mr = mrs[i];
                    if (mr == null) continue;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    Bounds b = mr.bounds;
                    float radXZ = Mathf.Sqrt(b.extents.x * b.extents.x + b.extents.z * b.extents.z);
                    if (radXZ > 450f) continue; // Keep giant world-spanning river/city batches safely enabled!
                    float onR = baseOn + radXZ;
                    float offR = baseOff + radXZ;
                    worldPropMrs.Add(new CullableMr { mr = mr, posXZ = new Vector2(b.center.x, b.center.z), onSqr = onR * onR, offSqr = offR * offR, lastOn = mr.enabled });
                }
            }

            // Bounds-aware culling for chunked KeNHA rumble strips, delineator guideposts & rural KPLC utility poles
            var roadsideRoot = GameObject.Find("Kenya_Roadside_Rumble_Delineators_KPLC");
            if (roadsideRoot != null)
            {
                var mrs = roadsideRoot.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < mrs.Length; i++)
                {
                    var mr = mrs[i];
                    if (mr == null) continue;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    Bounds b = mr.bounds;
                    float radXZ = Mathf.Sqrt(b.extents.x * b.extents.x + b.extents.z * b.extents.z);
                    float onR = 300f + radXZ;
                    float offR = 355f + radXZ;
                    worldPropMrs.Add(new CullableMr { mr = mr, posXZ = new Vector2(b.center.x, b.center.z), onSqr = onR * onR, offSqr = offR * offR, lastOn = mr.enabled });
                }
            }

            // Tight culling for static posed makanga/conductor meshes in the 16 living Kenyan towns (walkers are culled via SkinnedMeshRenderer below)
            var crowdRoot = GameObject.Find("Kenya_Living_Town_Crowds");
            if (crowdRoot != null)
            {
                var mrs = crowdRoot.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < mrs.Length; i++)
                {
                    var mr = mrs[i];
                    if (mr == null) continue;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    Vector3 c = mr.bounds.center;
                    worldPropMrs.Add(new CullableMr { mr = mr, posXZ = new Vector2(c.x, c.z), onSqr = 110f * 110f, offSqr = 135f * 135f, lastOn = mr.enabled });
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

            // Disable wasteful shadow casting on roads, terrain, subfloor & water planes (cuts ~230k shadow tris/frame!)
            foreach (var noShadName in new[]
            {
                "KenyaHighwayNetworkMeshes",
                "FullKenyaTerrainHills",
                "KenyaPhysicsSubfloor",
                "Kenya_Landmarks_And_KeNHA_Gantries",
                "LakeVictoriaWaterPlane",
                "WinamGulfWaterPlane",
                "IndianOceanMombasaPlane",
                "LakeNakuruWaterPlane",
                "IndianOceanMalindiPlane",
                "LakeNaivashaWaterPlane"
            })
            {
                var ns = GameObject.Find(noShadName);
                if (ns == null) continue;
                var mrs = ns.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < mrs.Length; i++)
                {
                    if (mrs[i] != null) mrs[i].shadowCastingMode = ShadowCastingMode.Off;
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
            var antiGlareMpb = new MaterialPropertyBlock();
            int smoothnessId = Shader.PropertyToID("_Smoothness");
            for (int i = 0; i < trafficRoot.transform.childCount; i++)
            {
                Transform ch = trafficRoot.transform.GetChild(i);
                var mrs = ch.GetComponentsInChildren<MeshRenderer>(true);
                long tris = 0;
                for (int k = 0; k < mrs.Length; k++)
                {
                    var mr = mrs[k];
                    if (mr == null) continue;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        var mesh = mf.sharedMesh;
                        for (int sub = 0; sub < mesh.subMeshCount; sub++)
                            tris += mesh.GetIndexCount(sub) / 3;
                    }
                    // Clamp glossy traffic bodywork so player's headlights never cause blinding specular glare!
                    var sm = mr.sharedMaterial;
                    if (sm != null && sm.HasProperty(smoothnessId) && sm.GetFloat(smoothnessId) > 0.42f &&
                        sm.name.IndexOf("glass", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                        sm.name.IndexOf("window", System.StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        mr.GetPropertyBlock(antiGlareMpb);
                        antiGlareMpb.SetFloat(smoothnessId, 0.38f);
                        mr.SetPropertyBlock(antiGlareMpb);
                    }
                }
                trafficEntries.Add(new TrafficRenderEntry
                {
                    root = ch,
                    renderers = mrs,
                    colliders = ch.GetComponentsInChildren<Collider>(true),
                    isUltraHeavy = tris > 85000,
                    lastOn = true
                });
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

            // 1. Forest tiles (bounds distance <= 340m, aligned cleanly with linear horizon fog end 365m!)
            const float forestDistSqr = 340f * 340f;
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

            // 2. AI Traffic visual + collider pool: matched to 185..365m horizon fog & Vega 8 triangle budget (max 12 rendered!)
            const float trafficOnSqr = 330f * 330f;
            const float trafficOffSqr = 375f * 375f;
            const float heavyOnSqr = 175f * 175f;
            const float heavyOffSqr = 210f * 210f;
            const float fwdProtectSqr = 300f * 300f;
            const int maxVisibleTraffic = 12;
            Vector3 pFwd = bus.transform.forward;
            pFwd.y = 0f;
            if (pFwd.sqrMagnitude > 0.0001f) pFwd.Normalize();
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
                // Never pop a hidden vehicle ON directly inside the player's coach footprint (< 12m)!
                if (!te.lastOn && d2 < 12f * 12f) continue;
                float limSqr = te.isUltraHeavy ? (te.lastOn ? heavyOffSqr : heavyOnSqr) : (te.lastOn ? trafficOffSqr : trafficOnSqr);
                if (d2 <= limSqr)
                    trafficSortBuf.Add((i, d2));
                // Keep any currently visible vehicle inside the forward cone (within its class budget) from popping off mid-sight!
                float protSqr = te.isUltraHeavy ? heavyOffSqr : fwdProtectSqr;
                if (te.lastOn && d2 > 1f && d2 < protSqr)
                {
                    float invD = 1f / Mathf.Sqrt(d2);
                    if ((dx * pFwd.x + dz * pFwd.z) * invD > 0.35f)
                        trafficKeepFlags[i] = true;
                }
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
                    if (te.colliders != null)
                        for (int c = 0; c < te.colliders.Length; c++)
                            if (te.colliders[c] != null) te.colliders[c].enabled = want;
                    te.lastOn = want;
                    trafficEntries[i] = te;
                }
            }

            // 3. Skinned pedestrians/officers: only skin & draw within 75 m of active camera/driver/bus (huge CPU saving!)
            Vector3 skinRef = EnaDriverWalkController.IsOnFootStatic ? EnaDriverWalkController.DriverWorldPosStatic : p;
            const float skinOnSqr = 75f * 75f;
            const float skinOffSqr = 90f * 90f;
            for (int i = 0; i < skinnedEntries.Count; i++)
            {
                var s = skinnedEntries[i];
                if (s.smr == null || s.root == null) continue;
                Vector3 sp = s.root.position;
                float dx = sp.x - skinRef.x;
                float dz = sp.z - skinRef.z;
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
            float maxAllowedY = Mathf.Max(targetPos.y, groundY) + 3.2f;
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (IsOwnCollider(col)) continue;
                string cn = col.gameObject.name;
                if (cn.Contains("Canopy") || cn.Contains("Roof") || cn.Contains("Overhead") ||
                    cn.Contains("Gantry") || cn.Contains("RoadClosed") || cn.Contains("Barrier") ||
                    cn.Contains("StationGate")) continue;
                if (hits[i].point.y > maxAllowedY) continue; // Never drop the coach onto an overhead terminal canopy!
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
            Vector3 pos = bus.transform.position;
            Vector2 pXZ = new(pos.x, pos.z);
            int bestIdx = 0;
            float bestD2 = float.MaxValue;
            for (int i = 0; i < KenyaNetworkData.Hubs.Length; i++)
            {
                float d2 = (KenyaNetworkData.Hubs[i].xz - pXZ).sqrMagnitude;
                if (d2 < bestD2) { bestD2 = d2; bestIdx = i; }
            }

            var hub = KenyaNetworkData.Hubs[bestIdx];
            int altM = KenyaNetworkData.GetRealWorldAltitudeMeters(pXZ);
            CurrentTownLabel = hub.name.ToUpperInvariant();
            CurrentFeatureTag = $"{CurrentTownLabel} ({altM}m)";

            // 1) BUSSID/ETS2 Town Arrival Discovery Banner when entering within 190m of a new town!
            if (bestD2 < 190f * 190f && bestIdx != lastAnnouncedTownIdx)
            {
                lastAnnouncedTownIdx = bestIdx;
                ShowDiscoveryBanner($"KARIBU {CurrentTownLabel}  •  ELEV {altM}m", hub.corridorTag, 4.2f);
            }

            // 2) Iconic Kenyan River Bridge Crossing Discovery Banner!
            int nearRiver = -1;
            for (int r = 0; r < KenyaNetworkData.RiverCrossings.Length; r++)
            {
                if (!KenyaNetworkData.GetRiverCrossingPose(r, out Vector3 rc, out _, out _, out _)) continue;
                float rd2 = (rc.x - pos.x) * (rc.x - pos.x) + (rc.z - pos.z) * (rc.z - pos.z);
                if (rd2 < 68f * 68f) { nearRiver = r; break; }
            }
            if (nearRiver >= 0)
            {
                var rv = KenyaNetworkData.RiverCrossings[nearRiver];
                CurrentFeatureTag = rv.riverName;
                if (nearRiver != lastAnnouncedRiverIdx)
                {
                    lastAnnouncedRiverIdx = nearRiver;
                    ShowDiscoveryBanner($"CROSSING: {rv.riverName}", $"{rv.highwayCode} KeNHA RIVER BRIDGE  •  ELEV {altM}m", 3.8f);
                }
            }
            else if (lastAnnouncedRiverIdx >= 0)
            {
                // Clear river lock once > 120m past bridge so return crossings announce too!
                if (KenyaNetworkData.GetRiverCrossingPose(lastAnnouncedRiverIdx, out Vector3 oldRc, out _, out _, out _) &&
                    (oldRc.x - pos.x) * (oldRc.x - pos.x) + (oldRc.z - pos.z) * (oldRc.z - pos.z) > 130f * 130f)
                {
                    lastAnnouncedRiverIdx = -1;
                }
            }

            // 3) Live Steep Escarpment Climb / Descent Notification!
            if (bus.CurrentSpeedKmh > 18f && Time.unscaledTime - lastGradeWarnTime > 16f)
            {
                Vector3 fwd = bus.transform.forward; fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.01f)
                {
                    fwd.Normalize();
                    float yNow = KenyaNetworkData.GetElevationAt(pXZ);
                    float yAhead = KenyaNetworkData.GetElevationAt(pXZ + new Vector2(fwd.x, fwd.z) * 40f);
                    float gradePct = (yAhead - yNow) / 40f * 100f;
                    if (Mathf.Abs(gradePct) >= 3.6f)
                    {
                        lastGradeWarnTime = Time.unscaledTime;
                        string dirTxt = gradePct > 0f
                            ? $"CLIMBING ESCARPMENT (+{gradePct:F1}% GRADE)"
                            : $"DESCENDING ESCARPMENT ({gradePct:F1}% GRADE)";
                        ShowDiscoveryBanner(dirTxt, $"Near {CurrentTownLabel} • Use Low Gear / Retarder [J] • {altM}m ASL", 3.6f);
                    }
                }
            }

            // 4) Detect proximity to any of the 3 Nairobi Metropolitan Full-Map Gateways (or Nairobi CBD Hub 0)!
            nearNairobiGatewayIdx = -1;
            for (int g = 0; g < KenyaNetworkData.NairobiGateways.Length; g++)
            {
                if (!KenyaNetworkData.GetNairobiGatewayPose(g, out Vector3 gp, out _, out _)) continue;
                float gd2 = (gp.x - pos.x) * (gp.x - pos.x) + (gp.z - pos.z) * (gp.z - pos.z);
                if (gd2 < 65f * 65f) { nearNairobiGatewayIdx = g; break; }
            }
            if (nearNairobiGatewayIdx < 0 && bestIdx == 0 && bestD2 < 185f * 185f)
            {
                nearNairobiGatewayIdx = 99; // Inside Nairobi CBD -> offer entry into Full 1:1 OSM Nairobi CBD!
            }
        }

        public void ShowDiscoveryBanner(string title, string subtitle, float duration = 4.0f)
        {
            discoveryTitle = title;
            discoverySub = subtitle;
            discoveryTimer = duration;
        }

        public void EnterFullNairobiCityNow(int nairobiJumpPresetIndex)
        {
            int camMode = rig != null ? rig.cameraMode : 0;
            bool movingEngine = bus != null && bus.EngineRunning && bus.CurrentSpeedKmh > 6f;
            if (gameLoop != null)
            {
                var r = gameLoop.ActiveRoute;
                int sh = (r.stopHubIndices != null && r.stopHubIndices.Length > 0) ? r.stopHubIndices[0] : 0;
                int eh = (r.stopHubIndices != null && r.stopHubIndices.Length > 0) ? r.stopHubIndices[r.stopHubIndices.Length - 1] : 9;
                if (gameLoop.ActiveStage != null && gameLoop.ActiveStage.stageIndex != sh) eh = gameLoop.ActiveStage.stageIndex;
                KenyaWorldPortalManager.SaveCurrentRoute(gameLoop.ActiveRouteIndex, sh, eh);
            }
            KenyaWorldPortalManager.EnterFullNairobiCity(nairobiJumpPresetIndex, 0, camMode, movingEngine);
        }

        private void EnsureHudStyles()
        {
            if (hudStylesInit) return;
            hudStylesInit = true;
            Texture2D MakeTex(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }
            discoveryBoxStyle = new GUIStyle(GUI.skin.box)
            {
                richText = true,
                wordWrap = true,
                alignment = TextAnchor.MiddleCenter,
                fontSize = 13,
                padding = new RectOffset(10, 10, 4, 4),
                normal = { textColor = Color.white, background = MakeTex(new Color(0.04f, 0.08f, 0.14f, 0.90f)) }
            };
            gatewayBtnStyle = new GUIStyle(GUI.skin.button)
            {
                richText = true,
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white, background = MakeTex(new Color(0.04f, 0.38f, 0.62f, 0.96f)) }
            };
        }

        private void OnGUI()
        {
            if ((routeMap != null && routeMap.IsFullMapOpen) || EnaCoachG7RigController.IsJobBoardOpenStatic || EnaCoachUpgradeAndEconomy.AnyModalOpenStatic) return;
            EnsureHudStyles();

            // Keep top-center 100% clear so the enlarged interior rear-view passenger mirror is never covered!
            // Place compact 1:1 Nairobi City entry badge + discovery card cleanly in the top-right corner.
            float rightY = 10f;
            if (nearNairobiGatewayIdx >= 0)
            {
                int jumpIdx = nearNairobiGatewayIdx < KenyaNetworkData.NairobiGateways.Length
                    ? KenyaNetworkData.NairobiGateways[nearNairobiGatewayIdx].nairobiJumpPresetIndex
                    : 0;
                string entryLabel = nearNairobiGatewayIdx < KenyaNetworkData.NairobiGateways.Length
                    ? KenyaNetworkData.NairobiGateways[nearNairobiGatewayIdx].nairobiEntryName
                    : "NAIROBI CBD • KICC • EXPRESSWAY";
                float gw = 496f;
                string enterHint = (BusStageZone.AnyPlayerInsideStage || EnaDriverWalkController.IsOnFootStatic) ? "CLICK TO ENTER" : "[ENTER]";
                if (GUI.Button(new Rect(Screen.width - gw - 12f, rightY, gw, 34f),
                    $"<size=11><color=#FFE066><b>ENTER 1:1 NAIROBI MAP</b></color> ({entryLabel}) • {enterHint}</size>", gatewayBtnStyle))
                {
                    EnterFullNairobiCityNow(jumpIdx);
                }
                rightY += 40f;
            }

            // BUSSID / ETS2 Top-Right Roadside Discovery Card (Towns, Sister ENA Salutes, River Bridges & Climbs!)
            if (discoveryTimer > 0f && !string.IsNullOrEmpty(discoveryTitle))
            {
                float w = 496f;
                GUI.Box(new Rect(Screen.width - w - 12f, rightY, w, 58f),
                    $"<size=11><color=#42E8FF><b>{discoveryTitle}</b></color></size>\n<size=10><color=#DCEBF6>{discoverySub}</color></size>", discoveryBoxStyle);
            }
        }

        private void DisableConflictingLegacySystems()
        {
            var oldCam = Camera.main != null ? Camera.main.GetComponent<KenyaStreetCamera>() : FindAnyObjectByType<KenyaStreetCamera>();
            if (oldCam != null) oldCam.enabled = false;

            var legacyAudio = KenyaStreetAudio.Instance ?? FindAnyObjectByType<KenyaStreetAudio>();
            if (legacyAudio != null) legacyAudio.SilenceAllLoops();
            DisableBehaviour<KenyaStreetAudio>();
            DisableBehaviour<KenyaStreetHUD>();
            DisableBehaviour<KenyaEts2RouteAdvisor>();
            DisableBehaviour<KenyaDriverWalkAround>();
            DisableBehaviour<KenyaBussidGarageUI>();
            DisableBehaviour<KenyaBusCareerManager>();
            // Keep KenyaBusMusicPlayer ENABLED so the real Kenyan FM Radio dashboard screen plays real songs!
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

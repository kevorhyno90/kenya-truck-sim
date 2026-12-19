using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

#pragma warning disable IDE0130
namespace KenyaStreetSim.NairobiHub
#pragma warning restore IDE0130
{
    /// <summary>
    /// Seamless ENA Coach Marcopolo G7 (KDL 166V) bridge inside the Full 1:1 OpenStreetMap
    /// Real Nairobi City scene (NairobiHubWorld.unity):
    /// - Spawns your ENA Coach cleanly at the exact matching Nairobi Highway Entry (Waiyaki Way, Mombasa Rd, Thika Rd, or CBD)
    /// - Slices building/detail culling smoothly for 30-45+ FPS on integrated GPUs
    /// - Provides BUSSID/ETS2 Nairobi sector discovery banners, [M] Nairobi Landmark Jump Menu &amp;
    ///   seamless highway exits back out to the 47-Town National Kenya Highway Map!
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class EnaCoachNairobiHubBridge : MonoBehaviour
    {
        public static EnaCoachNairobiHubBridge Instance { get; private set; }

        public MarcopoloBusController bus;
        public EnaCoachG7RigController rig;

        private NairobiHubLayoutData layout;
        private Collider[] busOwnColliders;

        private struct CullEntry { public MeshRenderer mr; public Bounds bounds; public float distSqr; public bool lastOn; }
        private readonly List<CullEntry> cullList = new();
        private int cullCursor;

        private bool mapMenuOpen;
        public bool IsMapMenuOpen => mapMenuOpen;
        public int TargetKenyaDestinationHub { get; set; } = 9; // Default: Kisii Town (B3)
        private Texture2D nrbMapTex;
        private bool nrbMapDirty = true;
        private float nextNrbMapRefresh;
        private static readonly Vector2 NrbMapMinXZ = new(-3400f, -4800f);
        private static readonly Vector2 NrbMapMaxXZ = new(8600f, 3400f);
        private const int NrbMapW = 720, NrbMapH = 560;

        private string currentSectorName = "NAIROBI CBD • 1:1 REAL OSM";
        public string CurrentSectorName => currentSectorName;
        private string bannerTitle = "";
        private string bannerSub = "";
        private float bannerTimer;
        private int nearExitGateway = -1;
        private float nextPollTime;

        private GUIStyle bannerStyle, modalStyle, btnStyle, btnGreenStyle, btnCyanStyle, btnAmberStyle, titleStyle, subLabelStyle, pinLabelStyle;
        private bool stylesReady;

        public void ToggleMapMenu()
        {
            mapMenuOpen = !mapMenuOpen;
            if (mapMenuOpen) nrbMapDirty = true;
        }

        private void Awake()
        {
            Instance = this;
            if (bus == null) bus = GetComponent<MarcopoloBusController>();
            if (rig == null) rig = GetComponent<EnaCoachG7RigController>();
            busOwnColliders = GetComponentsInChildren<Collider>(true);
            layout = NairobiHubLayoutData.GetOrBuild();

            if (KenyaWorldPortalManager.HasSavedRoute || KenyaWorldPortalManager.SavedCustomEndHub > 0)
                TargetKenyaDestinationHub = KenyaWorldPortalManager.SavedCustomEndHub;

            if (bus != null && !(KenyaWorldPortalManager.HasPendingNairobiEntry && KenyaWorldPortalManager.SavedEngineRunning))
                bus.SetParkedInStationEngineOff();

            // Ensure Capital FM 98.4 / Kenyan FM Radio audio player exists in 1:1 Nairobi scene too!
            if (FindAnyObjectByType<KenyaBusMusicPlayer>(FindObjectsInactive.Include) == null)
                gameObject.AddComponent<KenyaBusMusicPlayer>();

            DisableConflictingLegacyNairobiSystems();
        }

        private void OnDestroy()
        {
            if (nrbMapTex != null) Destroy(nrbMapTex);
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            DisableConflictingLegacyNairobiSystems();

            int targetJump = 0; // Default: CBD Kenyatta Ave / KICC
            bool hadPending = KenyaWorldPortalManager.ConsumePendingNairobiEntry(out int pendingJump);
            if (hadPending) targetJump = pendingJump;
            bool enterMoving = hadPending && KenyaWorldPortalManager.HasSavedCoachState && KenyaWorldPortalManager.SavedEngineRunning;

            if (layout != null && layout.jumpPresets.Count > 0)
            {
                int idx = Mathf.Clamp(targetJump, 0, layout.jumpPresets.Count - 1);
                var jp = layout.jumpPresets[idx];
                TeleportToNairobiPose(jp.position, jp.yawDeg, jp.isElevated);
                string destNm = GetDestShortName(TargetKenyaDestinationHub);
                ShowBanner("WELCOME TO FULL 1:1 REAL NAIROBI CITY",
                    enterMoving ? $"{jp.label}  •  GPS guiding out toward {destNm}" : $"{jp.label}  •  Press [U] to Start Engine  •  GPS -> {destNm}", 5.5f);
                currentSectorName = jp.label;
            }

            if (bus != null)
            {
                if (enterMoving) bus.SetEngineRunningDirectly(true);
                else bus.SetParkedInStationEngineOff();
            }

            if (KenyaWorldPortalManager.HasSavedCoachState && rig != null)
            {
                rig.SetCameraMode(KenyaWorldPortalManager.SavedCameraMode);
            }

            EnaDashScreensRenderer.ActiveNavigator?.ForceRebuild();
            ConfigureFastCrispNairobiRendering();
            BuildNairobiSpatialCullList();
            RunCullSlice(cullList.Count);
        }

        private void Update()
        {
            if (bannerTimer > 0f) bannerTimer = Mathf.Max(0f, bannerTimer - Time.unscaledDeltaTime);

            // Time-sliced high-FPS building culling (550/frame -> zero stutters!)
            if (cullList.Count > 0) RunCullSlice(550);

            if (Time.unscaledTime >= nextPollTime)
            {
                nextPollTime = Time.unscaledTime + 0.55f;
                UpdateSectorAndExitGateways();
            }

            // Safety recovery guard (#12): prevent falling beneath 1:1 OSM Nairobi roads or terrain!
            if (bus != null && bus.transform.position.y < -4.5f && layout != null && layout.jumpPresets.Count > 0)
            {
                Vector3 p = bus.transform.position;
                int best = 0; float bd2 = float.MaxValue;
                for (int i = 0; i < layout.jumpPresets.Count; i++)
                {
                    float d2 = (p.x - layout.jumpPresets[i].position.x) * (p.x - layout.jumpPresets[i].position.x)
                             + (p.z - layout.jumpPresets[i].position.z) * (p.z - layout.jumpPresets[i].position.z);
                    if (d2 < bd2) { bd2 = d2; best = i; }
                }
                var jp = layout.jumpPresets[best];
                TeleportToNairobiPose(jp.position, jp.yawDeg, jp.isElevated);
                ShowBanner("NAIROBI ROAD SAFETY RESCUE", $"Returned cleanly onto {jp.label}", 3.2f);
            }

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.mKey.wasPressedThisFrame) ToggleMapMenu();
                if (mapMenuOpen && kb.escapeKey.wasPressedThisFrame) mapMenuOpen = false;
                if (!mapMenuOpen && nearExitGateway >= 0 && kb.enterKey.wasPressedThisFrame)
                {
                    ExitBackToNationalKenya(nearExitGateway);
                }
            }
#endif
        }

        private void UpdateSectorAndExitGateways()
        {
            if (bus == null || layout == null || layout.jumpPresets.Count == 0) return;
            Vector3 p = bus.transform.position;

            // Find nearest Nairobi landmark sector
            int bestIdx = 0;
            float bestD2 = float.MaxValue;
            for (int i = 0; i < layout.jumpPresets.Count; i++)
            {
                Vector3 jp = layout.jumpPresets[i].position;
                float d2 = (p.x - jp.x) * (p.x - jp.x) + (p.z - jp.z) * (p.z - jp.z);
                if (d2 < bestD2) { bestD2 = d2; bestIdx = i; }
            }
            string sec = layout.jumpPresets[bestIdx].label;
            if (sec != currentSectorName)
            {
                currentSectorName = sec;
                ShowBanner($"NAIROBI CITY • {sec}", layout.jumpPresets[bestIdx].subtitle, 3.8f);
            }

            // Detect outer highway exits (Westlands/Waiyaki Way NW, JKIA/Mombasa Rd SE, Thika Rd NE)
            nearExitGateway = -1;
            if (p.x < -1950f && p.z > 1400f)
                nearExitGateway = KenyaWorldPortalManager.GetExitGatewayForDestinationHub(TargetKenyaDestinationHub) == 3 ? 3 : 0;
            else if (p.x > 6500f && p.z < -3000f) nearExitGateway = 1;  // Mombasa Rd / JKIA -> A109 Mombasa
            else if (p.z > 2400f && p.x > 400f) nearExitGateway = 2;    // Thika Superhighway -> A2 Thika
        }

        public void ExitBackToNationalKenya(int kenyaGatewayIdx)
        {
            int camMode = rig != null ? rig.cameraMode : 0;
            bool movingEngine = bus != null && bus.EngineRunning && bus.CurrentSpeedKmh > 6f;
            KenyaWorldPortalManager.ReturnToNationalKenyaMap(
                kenyaGatewayIdx, 0, camMode,
                engineRunning: movingEngine,
                destinationHubOverride: TargetKenyaDestinationHub);
        }

        public void TeleportToPreset(int presetIdx)
        {
            if (layout == null || presetIdx < 0 || presetIdx >= layout.jumpPresets.Count) return;
            var jp = layout.jumpPresets[presetIdx];
            TeleportToNairobiPose(jp.position, jp.yawDeg, jp.isElevated);
            bus?.SetParkedInStationEngineOff();
            currentSectorName = jp.label;
            ShowBanner($"NAIROBI CITY • {jp.label}", $"{jp.subtitle}  •  Press [U] to Start Engine", 4.2f);
            mapMenuOpen = false;
            nrbMapDirty = true;
            EnaDashScreensRenderer.ActiveNavigator?.ForceRebuild();
            RunCullSlice(cullList.Count);
        }

        private void TeleportToNairobiPose(Vector3 targetPos, float yawDeg, bool isElevated)
        {
            if (bus == null) return;
            float groundY = targetPos.y;
            float rayTop = isElevated ? targetPos.y + 6.0f : targetPos.y + 30.0f;
            var hits = Physics.RaycastAll(new Vector3(targetPos.x, rayTop, targetPos.z), Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = float.NegativeInfinity;
            for (int i = 0; i < hits.Length; i++)
            {
                if (IsOwnCollider(hits[i].collider)) continue;
                if (isElevated && hits[i].point.y < targetPos.y - 4.0f) continue;
                if (hits[i].point.y > bestY) bestY = hits[i].point.y;
            }
            if (bestY > -500f) groundY = bestY;

            Vector3 finalPos = new(targetPos.x, groundY + 0.16f, targetPos.z);
            Quaternion finalRot = Quaternion.Euler(0f, yawDeg, 0f);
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

        private void ConfigureFastCrispNairobiRendering()
        {
            var mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.farClipPlane = 540f;
                mainCam.allowHDR = true;
                var uac = mainCam.GetUniversalAdditionalCameraData();
                if (uac != null)
                {
                    uac.renderPostProcessing = true;
                    uac.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                }
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 280f;
            RenderSettings.fogEndDistance = 520f;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.supportsHDR = true;
                urp.renderScale = 0.88f;
                urp.msaaSampleCount = 1;
                urp.shadowDistance = 75f;
                urp.shadowCascadeCount = 1;
            }
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;

            var vol = FindAnyObjectByType<Volume>();
            if (vol != null && vol.profile != null)
            {
                if (vol.profile.TryGet<Bloom>(out var bl))
                {
                    bl.threshold.overrideState = true;
                    bl.threshold.value = 1.32f; // Prevent sunlit white ENA Coach paint from glowing!
                }
            }
        }

        private void BuildNairobiSpatialCullList()
        {
            cullList.Clear();
            var root = GameObject.Find("NairobiRealOSM_WorldRoot");
            if (root == null) return;
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null) continue;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                // Keep terrain, all real OSM roads/expressway/flyovers & water bodies ALWAYS visible!
                Transform t = mr.transform;
                bool keepAlways = false;
                while (t != null && t != root.transform)
                {
                    string tn = t.name;
                    if (tn.Contains("Terrain") || tn.Contains("RoadNetwork") || tn.Contains("Water") || tn.Contains("Runway") || tn.Contains("Expressway") || tn.Contains("Viaduct"))
                    {
                        keepAlways = true;
                        break;
                    }
                    t = t.parent;
                }
                if (keepAlways) continue;

                string n = mr.gameObject.name;
                float range = n.Contains("Landmark") || n.Contains("KICC") || n.Contains("Tower") ? 520f : 320f;
                cullList.Add(new CullEntry { mr = mr, bounds = mr.bounds, distSqr = range * range, lastOn = mr.enabled });
            }
        }

        private void RunCullSlice(int count)
        {
            if (bus == null || cullList.Count == 0) return;
            Vector3 p = bus.transform.position;
            int n = cullList.Count;
            int steps = Mathf.Min(count, n);
            for (int k = 0; k < steps; k++)
            {
                if (cullCursor >= n) cullCursor = 0;
                var e = cullList[cullCursor];
                if (e.mr != null)
                {
                    bool want = e.bounds.SqrDistance(p) <= e.distSqr;
                    if (want != e.lastOn)
                    {
                        e.mr.enabled = want;
                        e.lastOn = want;
                        cullList[cullCursor] = e;
                    }
                }
                cullCursor++;
            }
        }

        private void ShowBanner(string title, string sub, float dur)
        {
            bannerTitle = title;
            bannerSub = sub;
            bannerTimer = dur;
        }

        private void DisableConflictingLegacyNairobiSystems()
        {
            var oldFleet = GameObject.Find("PlayerFleet");
            if (oldFleet != null) oldFleet.SetActive(false);

            var oldCam = Camera.main != null ? Camera.main.GetComponent<KenyaStreetCamera>() : FindAnyObjectByType<KenyaStreetCamera>();
            if (oldCam != null) oldCam.enabled = false;

            DisableComp<NairobiHubController>();
            DisableComp<NairobiAaaMirrorsHud>();
            DisableComp<KenyaStreetAudio>();
            // Keep KenyaBusMusicPlayer ENABLED so Capital FM 98.4 plays smoothly inside 1:1 Nairobi too!
            DisableComp<KenyaBussidGarageUI>();

            // Hide legacy NairobiHubController canvas if already built
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Include))
            {
                if (c != null && (c.name.Contains("NairobiHub") || c.name.Contains("Mirror") || c.name.Contains("Bussid")))
                    c.gameObject.SetActive(false);
            }
        }

        private static void DisableComp<T>() where T : MonoBehaviour
        {
            var c = FindAnyObjectByType<T>();
            if (c != null) c.enabled = false;
        }

        private void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;

            Texture2D MakeTex(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }
            bannerStyle = new GUIStyle(GUI.skin.box)
            {
                richText = true,
                alignment = TextAnchor.MiddleCenter,
                fontSize = 14,
                normal = { textColor = Color.white, background = MakeTex(new Color(0.04f, 0.08f, 0.14f, 0.88f)) }
            };
            modalStyle = new GUIStyle(GUI.skin.box)
            {
                richText = true,
                normal = { textColor = Color.white, background = MakeTex(new Color(0.05f, 0.08f, 0.14f, 0.95f)) }
            };
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                richText = true,
                alignment = TextAnchor.MiddleCenter,
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.98f, 0.80f, 0.20f) }
            };
            btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white, background = MakeTex(new Color(0.14f, 0.20f, 0.30f, 0.95f)) }
            };
            btnGreenStyle = new GUIStyle(btnStyle)
            {
                normal = { textColor = Color.white, background = MakeTex(new Color(0.07f, 0.44f, 0.22f, 0.96f)) }
            };
            btnCyanStyle = new GUIStyle(btnStyle)
            {
                normal = { textColor = Color.white, background = MakeTex(new Color(0.05f, 0.36f, 0.56f, 0.96f)) }
            };
            btnAmberStyle = new GUIStyle(btnStyle)
            {
                normal = { textColor = new Color(0.06f, 0.08f, 0.10f), background = MakeTex(new Color(0.96f, 0.72f, 0.14f, 0.98f)) }
            };
            subLabelStyle = new GUIStyle(GUI.skin.label)
            {
                richText = true,
                alignment = TextAnchor.MiddleLeft,
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.62f, 0.84f, 0.98f) }
            };
            pinLabelStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(4, 4, 1, 1),
                normal = { textColor = new Color(0.98f, 0.94f, 0.78f), background = MakeTex(new Color(0.05f, 0.10f, 0.16f, 0.86f)) }
            };
        }

        private static string GetDestShortName(int hubIdx)
        {
            if (KenyaNetworkData.Hubs != null && hubIdx >= 0 && hubIdx < KenyaNetworkData.Hubs.Length)
                return KenyaNetworkData.Hubs[hubIdx].name.Replace(" Town", "").Replace(" City", "").ToUpperInvariant();
            return "KISII";
        }

        private void EnsureNairobiMapTexture()
        {
            if (nrbMapTex == null)
            {
                nrbMapTex = new Texture2D(NrbMapW, NrbMapH, TextureFormat.RGBA32, false)
                {
                    name = "TEX_NairobiOsmFullMap",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                nrbMapDirty = true;
            }
            if (nrbMapDirty || Time.unscaledTime >= nextNrbMapRefresh)
            {
                nrbMapDirty = false;
                nextNrbMapRefresh = Time.unscaledTime + 0.65f;
                Vector3 p = bus != null ? bus.transform.position : Vector3.zero;
                Vector3 f = bus != null ? bus.transform.forward : Vector3.forward;
                var nav = EnaDashScreensRenderer.ActiveNavigator;
                nav?.UpdateNavigation(p, f, bus != null ? bus.CurrentSpeedKmh : 0f);
                EnaDashScreensRenderer.RenderNairobiFullMapTexture(
                    nrbMapTex, NrbMapW, NrbMapH, NrbMapMinXZ, NrbMapMaxXZ,
                    nav?.ActivePolylineXZ, new Vector2(p.x, p.z));
            }
        }

        private void OnGUI()
        {
            EnsureStyles();

            // Compact top-right Nairobi Full Map Badge + [M] Exit to Kenya Highways button!
            float bw = 390f;
            if (GUI.Button(new Rect(Screen.width - bw - 12f, 10f, bw, 34f), $"1:1 NAIROBI ({currentSectorName})  •  [M] MAP / EXIT", btnCyanStyle))
                ToggleMapMenu();

            // Live BUSSID/ETS2 Sector Discovery Banner
            if (bannerTimer > 0f && !mapMenuOpen)
            {
                float w = 580f;
                GUI.Box(new Rect((Screen.width - w) * 0.5f, 62f, w, 52f),
                    $"<color=#42E8FF><b>{bannerTitle}</b></color>\n<size=11><color=#D8E8F4>{bannerSub}</color></size>", bannerStyle);
            }

            // Automatic Outer Highway Exit Prompt back to 47-Town National Kenya Highways!
            if (nearExitGateway >= 0 && !mapMenuOpen)
            {
                string gwLabel = nearExitGateway == 3 ? "B3 MAI MAHIU - NAROK - KISII"
                               : nearExitGateway == 0 ? "A104 NAKURU - ELDORET - KISUMU"
                               : nearExitGateway == 1 ? "A109 MOMBASA ROAD - TSAVO - MOMBASA"
                               : "A2 THIKA SUPERHIGHWAY";
                float w = 600f;
                if (GUI.Button(new Rect((Screen.width - w) * 0.5f, 122f, w, 40f),
                    $"HIGHWAY EXIT TO NATIONAL KENYA ({gwLabel})  •  CLICK OR PRESS [ENTER]", btnGreenStyle))
                {
                    ExitBackToNationalKenya(nearExitGateway);
                }
            }

            // [M] Huge Interactive 1:1 OSM Nairobi City Map, GPS Exit Picker & National Kenya Highway Exits!
            if (mapMenuOpen)
            {
                EnsureNairobiMapTexture();

                float mw = Mathf.Min(Screen.width - 36f, Mathf.Max(920f, Screen.width * 0.92f));
                float mh = Mathf.Min(Screen.height - 44f, Mathf.Max(540f, Screen.height * 0.88f));
                if (mw > Screen.width - 24f) mw = Screen.width - 24f;
                if (mh > Screen.height - 24f) mh = Screen.height - 24f;
                Rect r = new((Screen.width - mw) * 0.5f, (Screen.height - mh) * 0.5f, mw, mh);
                GUI.Box(r, "", modalStyle);

                GUI.Label(new Rect(r.x + 14f, r.y + 8f, mw - 160f, 28f),
                    $"FULL 1:1 REAL NAIROBI CITY (12,063 OSM ROADS)  •  GUIDING OUT -> {GetDestShortName(TargetKenyaDestinationHub)}", titleStyle);
                if (GUI.Button(new Rect(r.x + mw - 134f, r.y + 8f, 120f, 28f), "CLOSE  [M]", btnCyanStyle))
                    mapMenuOpen = false;

                float pad = 14f;
                float topY = r.y + 42f;
                float bodyH = mh - 54f;
                float rightW = Mathf.Clamp(mw * 0.36f, 320f, 430f);
                float mapW = mw - rightW - pad * 3f;
                Rect mapRect = new(r.x + pad, topY, mapW, bodyH);

                GUI.Box(new Rect(mapRect.x - 2f, mapRect.y - 2f, mapRect.width + 4f, mapRect.height + 4f), "", modalStyle);
                if (nrbMapTex != null)
                    GUI.DrawTexture(mapRect, nrbMapTex, ScaleMode.StretchToFill, false);

                // Clickable landmark pins projected directly onto the real OSM Nairobi map
                if (layout != null && layout.jumpPresets != null)
                {
                    for (int i = 0; i < layout.jumpPresets.Count; i++)
                    {
                        var jp = layout.jumpPresets[i];
                        float nx = Mathf.InverseLerp(NrbMapMinXZ.x, NrbMapMaxXZ.x, jp.position.x);
                        float nz = Mathf.InverseLerp(NrbMapMinXZ.y, NrbMapMaxXZ.y, jp.position.z);
                        if (nx < 0.02f || nx > 0.98f || nz < 0.02f || nz > 0.98f) continue;
                        float px = mapRect.x + nx * mapRect.width;
                        float py = mapRect.y + (1f - nz) * mapRect.height;
                        string shortLbl = jp.label.Length > 18 ? jp.label.Substring(0, 18) : jp.label;
                        float lw = Mathf.Clamp(shortLbl.Length * 6.4f + 12f, 64f, 136f);
                        if (GUI.Button(new Rect(px - lw * 0.5f, py - 10f, lw, 19f), shortLbl, pinLabelStyle))
                            TeleportToPreset(i);
                    }
                }

                // Highway exit badges on outer edge of map
                GUI.Label(new Rect(mapRect.x + 8f, mapRect.y + 8f, 250f, 20f), "NW: WAIYAKI WAY -> B3 KISII / A104", pinLabelStyle);
                GUI.Label(new Rect(mapRect.x + mapRect.width - 210f, mapRect.y + mapRect.height - 28f, 202f, 20f), "SE: JKIA / A109 MOMBASA", pinLabelStyle);
                GUI.Label(new Rect(mapRect.x + mapRect.width * 0.42f, mapRect.y + 8f, 185f, 20f), "NE: A2 THIKA SUPERHWY", pinLabelStyle);

                // Right Panel: Destination Quick-Picker + Landmarks + 4 Distinct Highway Exits
                float rx = mapRect.xMax + pad;
                float cy = topY;

                GUI.Label(new Rect(rx, cy, rightW, 20f), "1. GUIDE ME OUT OF NAIROBI TOWARD:", subLabelStyle);
                cy += 22f;
                (string name, int hubIdx)[] quickDests =
                {
                    ("KISII (B3)", 9), ("MOMBASA (A109)", 38), ("NAKURU (A104)", 32),
                    ("KISUMU (A104)", 23), ("ELDORET (A104)", 35), ("THIKA (A2)", 1),
                };
                float dw = (rightW - 12f) / 3f;
                for (int d = 0; d < quickDests.Length; d++)
                {
                    float dx = rx + (d % 3) * (dw + 6f);
                    float dy = cy + (d / 3) * 30f;
                    bool sel = TargetKenyaDestinationHub == quickDests[d].hubIdx;
                    if (GUI.Button(new Rect(dx, dy, dw, 26f), quickDests[d].name, sel ? btnAmberStyle : btnStyle))
                    {
                        TargetKenyaDestinationHub = quickDests[d].hubIdx;
                        KenyaWorldPortalManager.SaveCurrentRoute(KenyaWorldPortalManager.SavedRouteIndex, 0, TargetKenyaDestinationHub);
                        EnaDashScreensRenderer.ActiveNavigator?.ForceRebuild();
                        nrbMapDirty = true;
                        ShowBanner($"GPS EXIT ROUTE -> {quickDests[d].name}", "Follow the glowing BLUE line out of Nairobi!", 3.2f);
                    }
                }
                cy += 68f;

                GUI.Label(new Rect(rx, cy, rightW, 20f), "2. NAIROBI LANDMARK FAST JUMP (ENGINE OFF):", subLabelStyle);
                cy += 22f;
                if (layout != null && layout.jumpPresets != null)
                {
                    float jw = (rightW - 6f) * 0.5f;
                    int rows = Mathf.CeilToInt(layout.jumpPresets.Count / 2f);
                    float rowH = Mathf.Clamp((bodyH - 280f) / Mathf.Max(1, rows), 26f, 36f);
                    for (int i = 0; i < layout.jumpPresets.Count; i++)
                    {
                        var jp = layout.jumpPresets[i];
                        float colX = rx + (i % 2) * (jw + 6f);
                        float rowY = cy + (i / 2) * rowH;
                        if (GUI.Button(new Rect(colX, rowY, jw, rowH - 4f), jp.label, btnStyle))
                            TeleportToPreset(i);
                    }
                    cy += rows * rowH + 8f;
                }

                GUI.Label(new Rect(rx, cy, rightW, 20f), "3. EXIT TO 47-TOWN NATIONAL KENYA MAP:", subLabelStyle);
                cy += 22f;
                int recGw = KenyaWorldPortalManager.GetExitGatewayForDestinationHub(TargetKenyaDestinationHub);
                if (GUI.Button(new Rect(rx, cy, rightW, 30f), "EXIT WEST -> B3 KISII / NAROK / MAI MAHIU", recGw == 3 ? btnAmberStyle : btnGreenStyle))
                    ExitBackToNationalKenya(3);
                if (GUI.Button(new Rect(rx, cy + 34f, rightW, 30f), "EXIT WEST -> A104 NAKURU / ELDORET / KISUMU", recGw == 0 ? btnAmberStyle : btnGreenStyle))
                    ExitBackToNationalKenya(0);
                if (GUI.Button(new Rect(rx, cy + 68f, rightW, 30f), "EXIT EAST -> A109 MOMBASA / TSAVO / VOI", recGw == 1 ? btnAmberStyle : btnGreenStyle))
                    ExitBackToNationalKenya(1);
                if (GUI.Button(new Rect(rx, cy + 102f, rightW, 30f), "EXIT NORTH -> A2 THIKA SUPERHIGHWAY", recGw == 2 ? btnAmberStyle : btnGreenStyle))
                    ExitBackToNationalKenya(2);
            }
        }
    }
}

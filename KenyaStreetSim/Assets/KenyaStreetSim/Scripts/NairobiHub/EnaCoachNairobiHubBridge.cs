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
    ///   seamless highway exits back out to the 46-Town National Kenya Highway Map!
    /// </summary>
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
        private string currentSectorName = "NAIROBI CBD • 1:1 REAL OSM";
        public string CurrentSectorName => currentSectorName;
        private string bannerTitle = "";
        private string bannerSub = "";
        private float bannerTimer;
        private int nearExitGateway = -1;
        private float nextPollTime;

        private GUIStyle bannerStyle, modalStyle, btnStyle, btnGreenStyle, btnCyanStyle, titleStyle;
        private bool stylesReady;

        private void Awake()
        {
            Instance = this;
            if (bus == null) bus = GetComponent<MarcopoloBusController>();
            if (rig == null) rig = GetComponent<EnaCoachG7RigController>();
            busOwnColliders = GetComponentsInChildren<Collider>(true);
            layout = NairobiHubLayoutData.GetOrBuild();
            DisableConflictingLegacyNairobiSystems();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            DisableConflictingLegacyNairobiSystems();

            int targetJump = 0; // Default: CBD Kenyatta Ave / KICC
            if (KenyaWorldPortalManager.ConsumePendingNairobiEntry(out int pendingJump))
                targetJump = pendingJump;

            if (layout != null && layout.jumpPresets.Count > 0)
            {
                int idx = Mathf.Clamp(targetJump, 0, layout.jumpPresets.Count - 1);
                var jp = layout.jumpPresets[idx];
                TeleportToNairobiPose(jp.position, jp.yawDeg, jp.isElevated);
                ShowBanner($"WELCOME TO FULL 1:1 REAL NAIROBI CITY", $"{jp.label}  •  {jp.subtitle}", 5.0f);
                currentSectorName = jp.label;
            }

            if (KenyaWorldPortalManager.HasSavedCoachState && rig != null)
            {
                rig.SetCameraMode(KenyaWorldPortalManager.SavedCameraMode);
            }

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

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.mKey.wasPressedThisFrame) mapMenuOpen = !mapMenuOpen;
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
            if (p.x < -1950f && p.z > 1400f) nearExitGateway = 0;       // Waiyaki Way -> A104/B3 Mai Mahiu/Kisii/Nakuru
            else if (p.x > 6500f && p.z < -3000f) nearExitGateway = 1;  // Mombasa Rd / JKIA -> A109 Mombasa
            else if (p.z > 2400f && p.x > 400f) nearExitGateway = 2;    // Thika Superhighway -> A2 Thika
        }

        public void ExitBackToNationalKenya(int kenyaGatewayIdx)
        {
            int camMode = rig != null ? rig.cameraMode : 0;
            KenyaWorldPortalManager.ReturnToNationalKenyaMap(kenyaGatewayIdx, 0, camMode);
        }

        public void TeleportToPreset(int presetIdx)
        {
            if (layout == null || presetIdx < 0 || presetIdx >= layout.jumpPresets.Count) return;
            var jp = layout.jumpPresets[presetIdx];
            TeleportToNairobiPose(jp.position, jp.yawDeg, jp.isElevated);
            currentSectorName = jp.label;
            ShowBanner($"NAIROBI CITY • {jp.label}", jp.subtitle, 4.0f);
            mapMenuOpen = false;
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
            DisableComp<KenyaBusMusicPlayer>();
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
        }

        private void OnGUI()
        {
            EnsureStyles();

            // Compact top-right Nairobi Full Map Badge + [M] Exit to Kenya Highways button!
            float bw = 376f;
            if (GUI.Button(new Rect(Screen.width - bw - 12f, 10f, bw, 34f), $"1:1 NAIROBI ({currentSectorName})  •  [M] MAP / EXIT", btnCyanStyle))
                mapMenuOpen = !mapMenuOpen;

            // Live BUSSID/ETS2 Sector Discovery Banner
            if (bannerTimer > 0f && !mapMenuOpen)
            {
                float w = 580f;
                GUI.Box(new Rect((Screen.width - w) * 0.5f, 62f, w, 52f),
                    $"<color=#42E8FF><b>{bannerTitle}</b></color>\n<size=11><color=#D8E8F4>{bannerSub}</color></size>", bannerStyle);
            }

            // Automatic Outer Highway Exit Prompt back to 46-Town National Kenya Highways!
            if (nearExitGateway >= 0 && !mapMenuOpen)
            {
                string gwLabel = nearExitGateway == 0 ? "A104 / B3 MAI MAHIU - NAKURU - KISII"
                               : nearExitGateway == 1 ? "A109 MOMBASA ROAD - TSAVO - MOMBASA"
                               : "A2 THIKA SUPERHIGHWAY";
                float w = 560f;
                if (GUI.Button(new Rect((Screen.width - w) * 0.5f, 122f, w, 40f),
                    $"HIGHWAY EXIT TO NATIONAL KENYA ({gwLabel})  •  CLICK OR PRESS [ENTER]", btnGreenStyle))
                {
                    ExitBackToNationalKenya(nearExitGateway);
                }
            }

            // [M] Interactive Nairobi 1:1 Landmarks & National Kenya Highway Exit Menu!
            if (mapMenuOpen)
            {
                float mw = 640f, mh = 430f;
                Rect r = new((Screen.width - mw) * 0.5f, (Screen.height - mh) * 0.5f, mw, mh);
                GUI.Box(r, "", modalStyle);
                GUI.Label(new Rect(r.x + 14f, r.y + 12f, mw - 28f, 30f), "FULL 1:1 REAL NAIROBI CITY (12,063 OSM ROADS)  •  FAST JUMP & KENYA EXITS", titleStyle);

                float y = r.y + 52f;
                if (layout != null)
                {
                    for (int i = 0; i < layout.jumpPresets.Count; i++)
                    {
                        var jp = layout.jumpPresets[i];
                        float colX = (i % 2 == 0) ? r.x + 18f : r.x + mw * 0.5f + 6f;
                        float rowY = y + (i / 2) * 42f;
                        if (GUI.Button(new Rect(colX, rowY, mw * 0.5f - 24f, 34f), jp.label, btnStyle))
                            TeleportToPreset(i);
                    }
                }

                float exitY = r.y + 236f;
                GUI.Label(new Rect(r.x + 18f, exitY, mw - 36f, 24f), "DRIVE BACK OUT TO 46-TOWN NATIONAL KENYA HIGHWAY MAP:", titleStyle);
                if (GUI.Button(new Rect(r.x + 18f, exitY + 32f, mw - 36f, 34f), "EXIT WEST -> A104 / B3 MAI MAHIU ESCARPMENT, NAROK, KISII, NAKURU & KISUMU", btnGreenStyle))
                    ExitBackToNationalKenya(0);
                if (GUI.Button(new Rect(r.x + 18f, exitY + 72f, mw - 36f, 34f), "EXIT EAST -> A109 MOMBASA RD, MTITO ANDEI, TSAVO & MOMBASA COAST", btnGreenStyle))
                    ExitBackToNationalKenya(1);
                if (GUI.Button(new Rect(r.x + 18f, exitY + 112f, mw - 36f, 34f), "EXIT NORTH -> A2 THIKA SUPERHIGHWAY", btnGreenStyle))
                    ExitBackToNationalKenya(2);

                if (GUI.Button(new Rect(r.x + mw - 140f, r.y + mh - 42f, 122f, 30f), "CLOSE [M]", btnCyanStyle))
                    mapMenuOpen = false;
            }
        }
    }
}

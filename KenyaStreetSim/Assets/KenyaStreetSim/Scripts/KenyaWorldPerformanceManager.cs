using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

#pragma warning disable IDE0130 // Unity projects omit the leading Assets/Scripts folder prefix from namespaces
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Stutter-free runtime renderer streaming manager for the National Kenya Highway Map.
    /// Instead of calling <c>GameObject.SetActive(true)</c> on giant static town hierarchies mid-drive
    /// (which forces PhysX to re-insert hundreds of static colliders &amp; triggers multi-hundred-ms hitches!),
    /// keeps static colliders live and spreads <c>Renderer.enabled</c> toggles evenly across frames
    /// (max 44 renderers per tick) for silky-smooth, zero-hang 35-50 FPS driving.
    /// </summary>
    public class KenyaWorldPerformanceManager : MonoBehaviour
    {
        public static KenyaWorldPerformanceManager Instance { get; private set; }

        [Header("Streaming Distances (Meters)")]
        public float townEnableDist = 540f;
        public float townDisableDist = 640f;
        public float propEnableDist = 420f;
        public float propDisableDist = 500f;
        public float lightEnableDist = 175f;
        public float cameraFarClip = 1180f;

        private sealed class SpatialChunk
        {
            public string name;
            public Vector2 centerXZ;
            public int hubIndex;
            public float enableDistSqr;
            public float disableDistSqr;
            public bool desiredVisible;
            public bool currentVisible;
            public int applyCursor;
            public Renderer[] renderers;
        }

        private struct ManagedLight
        {
            public Light light;
            public Vector2 posXZ;
        }

        private readonly List<SpatialChunk> chunks = new(256);
        private readonly List<ManagedLight> pointLights = new(64);
        private float nextEvalTime;
        private int evalCursor;
        private bool initialized;

        public int ActiveChunkCount { get; private set; }
        public int TotalChunkCount => chunks.Count;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Time.maximumDeltaTime = 0.05f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            ConfigureCameraAndFog();
            BuildSpatialIndex();
            initialized = true;
            EvaluateAllChunks(forceImmediate: true);
        }

        private void Update()
        {
            if (!initialized) return;

            // Evaluate chunk visibility lazily (12 chunks every 0.08s -> <0.02 ms/frame!)
            if (Time.unscaledTime >= nextEvalTime)
            {
                nextEvalTime = Time.unscaledTime + 0.08f;
                EvaluateChunkSlice(14);
            }

            // Apply pending renderer toggles with a strict tiny per-frame budget so driving NEVER hangs!
            ApplyPendingRendererBudget(maxPerFrame: 44);
        }

        private void ConfigureCameraAndFog()
        {
            var cam = Camera.main;
            if (cam != null) cam.farClipPlane = Mathf.Min(cam.farClipPlane, cameraFarClip);
            float fogEnd = Mathf.Max(200f, cameraFarClip * 0.98f);
            float fogStart = Mathf.Min(fogEnd * 0.65f, Mathf.Max(260f, cameraFarClip * 0.55f));
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
        }

        private void BuildSpatialIndex()
        {
            chunks.Clear();
            pointLights.Clear();

            var worldRoot = GameObject.Find("FullKenyaMapWorld");
            if (worldRoot == null) return;

            // 1. All Town groups (front street + ENA Coach terminal + commuters)
            var townsParent = worldRoot.transform.Find("Kenya_41_Towns_And_Stages");
            if (townsParent != null)
            {
                for (int i = 0; i < townsParent.childCount; i++)
                {
                    var ch = townsParent.GetChild(i);
                    int hubIdx = ParseTownHubIndex(ch.name, i);
                    Vector2 center = (hubIdx >= 0 && hubIdx < KenyaNetworkData.Hubs.Length)
                        ? KenyaNetworkData.Hubs[hubIdx].xz
                        : EstimateGroupCenterXZ(ch);
                    AddChunk(ch, center, hubIdx, townEnableDist, townDisableDist);
                }
            }

            // 2. Expanded batched multi-block urban districts (Rows 2 & 3 skyline — 1 draw-call mesh per town!)
            var urbanParent = worldRoot.transform.Find("Kenya_Urban_Town_Blocks");
            if (urbanParent != null)
            {
                for (int i = 0; i < urbanParent.childCount; i++)
                {
                    var ch = urbanParent.GetChild(i);
                    int hubIdx = ParseTownHubIndex(ch.name, i);
                    Vector2 center = (hubIdx >= 0 && hubIdx < KenyaNetworkData.Hubs.Length)
                        ? KenyaNetworkData.Hubs[hubIdx].xz
                        : EstimateGroupCenterXZ(ch);
                    AddChunk(ch, center, hubIdx, townEnableDist + 140f, townDisableDist + 180f);
                }
            }

            // 3. Petrol Stations, Landmarks, Modern City Districts, Hotels, Schools & Signature Landmarks
            //    (Skip groups already owned by EnaCoachKenyaMapBridge: Guardrails, BodaBoda, Markets, Wildlife, Cliffs, SkinnedMeshes!)
            for (int i = 0; i < worldRoot.transform.childCount; i++)
            {
                var rootChild = worldRoot.transform.GetChild(i);
                string nm = rootChild.name;
                if (nm.StartsWith("PetrolStation_"))
                {
                    AddChunk(rootChild, EstimateGroupCenterXZ(rootChild), -1, propEnableDist, propDisableDist);
                }
                else if (nm == "Kenya_Landmarks_And_KeNHA_Gantries" || nm == "Kenya_Modern_Cities_Flyovers_Hotels_Schools")
                {
                    for (int k = 0; k < rootChild.childCount; k++)
                    {
                        var sub = rootChild.GetChild(k);
                        AddChunk(sub, EstimateGroupCenterXZ(sub), -1, townEnableDist + 60f, townDisableDist + 100f);
                    }
                }
                else if (nm == "Kenya_Authentic_World_Features")
                {
                    for (int k = 0; k < rootChild.childCount; k++)
                    {
                        var fg = rootChild.GetChild(k);
                        string fgName = fg.name;
                        if (fgName.Contains("Airport"))
                        {
                            for (int c = 0; c < fg.childCount; c++)
                                AddChunk(fg.GetChild(c), EstimateGroupCenterXZ(fg.GetChild(c)), -1, 760f, 860f);
                        }
                    }
                }
                else if (nm == "Kenya_Real_Rivers_Landmarks_And_Signage")
                {
                    var sig = rootChild.Find("Kenya_Signature_Town_Landmarks");
                    if (sig != null)
                    {
                        for (int k = 0; k < sig.childCount; k++)
                        {
                            var sub = sig.GetChild(k);
                            AddChunk(sub, EstimateGroupCenterXZ(sub), -1, townEnableDist + 120f, townDisableDist + 160f);
                        }
                    }
                }
            }

            // 4. Collect point lights so distant towns don't waste URP light slots
            var allLights = worldRoot.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < allLights.Length; i++)
            {
                var l = allLights[i];
                if (l == null || l.type != LightType.Point) continue;
                l.shadows = LightShadows.None;
                pointLights.Add(new ManagedLight { light = l, posXZ = new Vector2(l.transform.position.x, l.transform.position.z) });
            }
        }

        private void AddChunk(Transform t, Vector2 center, int hubIdx, float enDist, float disDist)
        {
            if (t == null) return;
            var allR = t.GetComponentsInChildren<Renderer>(true);
            var list = new List<Renderer>(allR.Length);
            for (int i = 0; i < allR.Length; i++)
            {
                var r = allR[i];
                if (r == null) continue;
                // SkinnedMeshRenderers (pedestrians) are already tightly culled by EnaCoachKenyaMapBridge at 75/90m!
                if (r is SkinnedMeshRenderer) continue;
                // Ultra-heavy decorative double-deckers are also tightly culled by EnaCoachKenyaMapBridge at 90/110m!
                if (r.transform.parent != null && r.transform.parent.name.IndexOf("Marcopolo_Real_1800_DD", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (r is MeshRenderer mr) mr.shadowCastingMode = ShadowCastingMode.Off;
                list.Add(r);
            }
            if (list.Count == 0) return;
            chunks.Add(new SpatialChunk
            {
                name = t.name,
                centerXZ = center,
                hubIndex = hubIdx,
                enableDistSqr = enDist * enDist,
                disableDistSqr = disDist * disDist,
                desiredVisible = true,
                currentVisible = true,
                applyCursor = list.Count,
                renderers = list.ToArray()
            });
        }

        private Vector2 GetRefXZ(out int activeStageHub)
        {
            activeStageHub = -1;
            var bridge = EnaCoachKenyaMapBridge.Instance;
            if (bridge != null && bridge.bus != null)
            {
                var loopB = StreetGameLoop.Instance;
                if (loopB != null) activeStageHub = loopB.CurrentStageIndex;
                Vector3 p = bridge.bus.transform.position;
                return new Vector2(p.x, p.z);
            }
            var loop = StreetGameLoop.Instance;
            if (loop != null && loop.ActiveVehicle != null)
            {
                activeStageHub = loop.CurrentStageIndex;
                Vector3 p = loop.ActiveVehicle.transform.position;
                return new Vector2(p.x, p.z);
            }
            if (Camera.main != null)
            {
                Vector3 p = Camera.main.transform.position;
                return new Vector2(p.x, p.z);
            }
            return Vector2.zero;
        }

        public void RefreshImmediatelyAroundPlayer()
        {
            if (initialized) EvaluateAllChunks(forceImmediate: true);
        }

        private void EvaluateAllChunks(bool forceImmediate)
        {
            Vector2 refXZ = GetRefXZ(out int activeStageHub);
            int activeCount = 0;
            for (int i = 0; i < chunks.Count; i++)
            {
                EvaluateOne(chunks[i], refXZ, activeStageHub, forceImmediate);
                if (chunks[i].desiredVisible) activeCount++;
            }
            ActiveChunkCount = activeCount;
            UpdatePointLights(refXZ);
        }

        private void EvaluateChunkSlice(int count)
        {
            if (chunks.Count == 0) return;
            Vector2 refXZ = GetRefXZ(out int activeStageHub);
            int n = Mathf.Min(count, chunks.Count);
            for (int i = 0; i < n; i++)
            {
                if (evalCursor >= chunks.Count) evalCursor = 0;
                EvaluateOne(chunks[evalCursor++], refXZ, activeStageHub, forceImmediate: false);
            }
            if (evalCursor >= chunks.Count)
            {
                evalCursor = 0;
                UpdatePointLights(refXZ);
            }
        }

        private static void EvaluateOne(SpatialChunk c, Vector2 refXZ, int activeStageHub, bool forceImmediate)
        {
            float dx = c.centerXZ.x - refXZ.x;
            float dz = c.centerXZ.y - refXZ.y;
            float d2 = dx * dx + dz * dz;
            // Even the active destination town only needs to render within extended distance (+280m); its BusStageZone logic stays active!
            float extra = (c.hubIndex >= 0 && c.hubIndex == activeStageHub) ? 260f : 0f;
            float en = c.enableDistSqr + extra * extra;
            float dis = c.disableDistSqr + extra * extra;
            bool want = d2 <= ((forceImmediate || !c.desiredVisible) ? en : dis);

            if (forceImmediate)
            {
                c.desiredVisible = want;
                c.currentVisible = want;
                c.applyCursor = c.renderers.Length;
                for (int r = 0; r < c.renderers.Length; r++)
                {
                    if (c.renderers[r] != null && c.renderers[r].enabled != want)
                        c.renderers[r].enabled = want;
                }
            }
            else if (want != c.desiredVisible)
            {
                c.desiredVisible = want;
                c.applyCursor = 0;
            }
        }

        private void ApplyPendingRendererBudget(int maxPerFrame)
        {
            int done = 0;
            int activeCount = 0;
            for (int i = 0; i < chunks.Count; i++)
            {
                var c = chunks[i];
                if (c.desiredVisible) activeCount++;
                if (c.applyCursor >= c.renderers.Length) continue;
                bool want = c.desiredVisible;
                while (c.applyCursor < c.renderers.Length && done < maxPerFrame)
                {
                    var r = c.renderers[c.applyCursor++];
                    if (r != null && r.enabled != want)
                    {
                        r.enabled = want;
                        done++;
                    }
                }
                if (c.applyCursor >= c.renderers.Length) c.currentVisible = want;
                if (done >= maxPerFrame) break;
            }
            ActiveChunkCount = activeCount;
        }

        private void UpdatePointLights(Vector2 refXZ)
        {
            bool isNightOrDusk = KenyaTimeOfDay.Instance == null || KenyaTimeOfDay.Instance.CurrentPreset != KenyaTimeOfDay.TimePreset.Day;
            float lightDistSqr = lightEnableDist * lightEnableDist;
            for (int i = 0; i < pointLights.Count; i++)
            {
                var ml = pointLights[i];
                if (ml.light == null) continue;
                float dx = ml.posXZ.x - refXZ.x;
                float dz = ml.posXZ.y - refXZ.y;
                bool want = isNightOrDusk && (dx * dx + dz * dz <= lightDistSqr);
                if (ml.light.enabled != want) ml.light.enabled = want;
            }
        }

        private static int ParseTownHubIndex(string objName, int fallbackIdx)
        {
            if (string.IsNullOrEmpty(objName)) return fallbackIdx;
            int us = objName.IndexOf('_');
            if (us >= 0 && objName.Length >= us + 3)
            {
                string numStr = objName.Substring(us + 1, 2);
                if (int.TryParse(numStr, out int parsed)) return parsed;
            }
            return fallbackIdx;
        }

        private static Vector2 EstimateGroupCenterXZ(Transform t)
        {
            if (t.position.sqrMagnitude > 1f) return new Vector2(t.position.x, t.position.z);
            var renderers = t.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Vector2(t.position.x, t.position.z);
            Vector3 sum = Vector3.zero;
            int step = Mathf.Max(1, renderers.Length / 12);
            int count = 0;
            for (int i = 0; i < renderers.Length; i += step)
            {
                if (renderers[i] != null)
                {
                    sum += renderers[i].transform.position;
                    count++;
                }
            }
            if (count == 0) return Vector2.zero;
            Vector3 avg = sum / count;
            return new Vector2(avg.x, avg.z);
        }
    }
}

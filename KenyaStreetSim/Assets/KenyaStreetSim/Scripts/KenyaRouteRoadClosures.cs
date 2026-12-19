using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace KenyaStreetSim
{
    /// <summary>
    /// Need-For-Speed / ETS2-Style Dynamic Route Closure Barricade Manager:
    /// - Keeps ONLY the highways on your currently chosen Bus Route 100% open!
    /// - Automatically blocks EVERY off-route roundabout exit and unbuilt city side-road continuation
    ///   with glowing animated amber/red ">>> ROAD CLOSED >>>" NFS chevron holographic walls + physical barriers,
    ///   while allowing the unchosen town/highway to visually continue naturally behind the barrier!
    /// </summary>
    public class KenyaRouteRoadClosures : MonoBehaviour
    {
        public static KenyaRouteRoadClosures Instance { get; private set; }

        private struct BranchBarrier
        {
            public int highwayIndex;
            public Vector2 xz;
            public float halfW;
            public GameObject root;
            public Renderer holoRenderer;
        }

        private readonly List<BranchBarrier> branchBarriers = new List<BranchBarrier>(48);
        private readonly List<Renderer> staticRoadClosedRenderers = new List<Renderer>(64);
        private Material holoBarrierMat;
        private Texture2D chevronTex;
        private int lastAppliedRoute = int.MinValue;
        private int lastCustomRev = -1;
        private int lastPolyRev = -1;
        private int lastStopStep = -1;
        private bool lastFreeRoam = false;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            CreateBarrierMaterials();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (holoBarrierMat != null) Destroy(holoBarrierMat);
            if (chevronTex != null) Destroy(chevronTex);
        }

        private void Start()
        {
            BuildDynamicRoundaboutRouteBarriers();
            CollectStaticCityClosureBarriers();
            ApplyForCurrentRoute(force: true);
        }

        private void Update()
        {
            // Smooth NFS scrolling chevron shimmer on all active ROAD CLOSED walls!
            if (holoBarrierMat != null)
            {
                float offX = Mathf.Repeat(Time.time * 0.65f, 1f);
                holoBarrierMat.SetTextureOffset("_BaseMap", new Vector2(offX, 0f));
                float pulse = 0.72f + 0.24f * Mathf.Sin(Time.time * 3.8f);
                holoBarrierMat.SetColor("_BaseColor", new Color(1.0f, 0.32f, 0.06f, 0.78f * pulse));
            }

            var loop = StreetGameLoop.Instance;
            bool roamNow = EnaCoachKenyaMapBridge.IsActiveMapBridge
                ? EnaCoachJourneyDirector.IsFreeRoamMode
                : (loop != null && loop.ActiveMode == StreetGameLoop.GameMode.FreeRoamKenya);
            var nav = EnaDashScreensRenderer.ActiveNavigator;
            int polyRevNow = nav != null ? nav.PolylineRevision : -1;
            int stopStepNow = loop != null ? loop.CurrentRouteStopStep : -1;
            if (roamNow != lastFreeRoam
                || polyRevNow != lastPolyRev
                || stopStepNow != lastStopStep
                || (loop != null && (loop.ActiveRouteIndex != lastAppliedRoute || KenyaRouteCatalog.CustomRouteRevision != lastCustomRev)))
            {
                ApplyForCurrentRoute(force: false);
            }
        }

        public void ApplyForCurrentRoute(bool force = false)
        {
            var loop = StreetGameLoop.Instance;
            int routeIdx = loop != null ? loop.ActiveRouteIndex : 0;
            // In Job mode, close off-route highway branches with glowing NFS barriers; in Free Roam mode, open ALL Kenya roads!
            bool freeRoam = EnaCoachKenyaMapBridge.IsActiveMapBridge
                ? EnaCoachJourneyDirector.IsFreeRoamMode
                : (loop != null && loop.ActiveMode == StreetGameLoop.GameMode.FreeRoamKenya);
            var nav = EnaDashScreensRenderer.ActiveNavigator;
            int polyRevNow = nav != null ? nav.PolylineRevision : -1;
            int stopStepNow = loop != null ? loop.CurrentRouteStopStep : -1;
            if (!force && freeRoam == lastFreeRoam && routeIdx == lastAppliedRoute
                && KenyaRouteCatalog.CustomRouteRevision == lastCustomRev
                && polyRevNow == lastPolyRev && stopStepNow == lastStopStep) return;
            lastAppliedRoute = routeIdx;
            lastCustomRev = KenyaRouteCatalog.CustomRouteRevision;
            lastPolyRev = polyRevNow;
            lastStopStep = stopStepNow;
            lastFreeRoam = freeRoam;

            var poly = nav != null ? nav.ActivePolylineXZ : null;
            bool hasPoly = poly != null && poly.Count >= 2;
            var rDef = KenyaRouteCatalog.GetRoute(routeIdx);
            int[] stops = rDef.stopHubIndices;

            for (int i = 0; i < branchBarriers.Count; i++)
            {
                var bb = branchBarriers[i];
                if (bb.root == null) continue;
                float clearRadius = bb.halfW + 18.0f;
                // Keep a barrier open whenever it lies on the route's highways, intersects the live GPS road polyline
                // (including custom/job terminal stubs like Nairobi A2, roundabout connectors & Fuel/Garage detours!),
                // or sits immediately beside one of the route's scheduled town stops!
                bool open = freeRoam
                    || KenyaRouteCatalog.IsHighwayOnRoute(routeIdx, bb.highwayIndex)
                    || (hasPoly && IsPointNearPolylineXZ(bb.xz, poly, clearRadius))
                    || IsPointNearAnyStopHub(bb.xz, stops, 65.0f);
                if (bb.root.activeSelf == open) bb.root.SetActive(!open);
            }
        }

        private static bool IsPointNearPolylineXZ(Vector2 pt, List<Vector2> poly, float radius)
        {
            float rSq = radius * radius;
            for (int i = 0; i < poly.Count - 1; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[i + 1];
                Vector2 ab = b - a;
                float lenSq = ab.x * ab.x + ab.y * ab.y;
                float t = lenSq > 0.0001f ? Mathf.Clamp01(((pt.x - a.x) * ab.x + (pt.y - a.y) * ab.y) / lenSq) : 0f;
                float dx = pt.x - (a.x + ab.x * t);
                float dy = pt.y - (a.y + ab.y * t);
                if (dx * dx + dy * dy <= rSq) return true;
            }
            return false;
        }

        private static bool IsPointNearAnyStopHub(Vector2 pt, int[] stops, float radius)
        {
            if (stops == null || KenyaNetworkData.Hubs == null) return false;
            float rSq = radius * radius;
            int n = KenyaNetworkData.Hubs.Length;
            for (int i = 0; i < stops.Length; i++)
            {
                int h = stops[i];
                if (h < 0 || h >= n) continue;
                Vector2 hx = KenyaNetworkData.Hubs[h].xz;
                float dx = pt.x - hx.x;
                float dy = pt.y - hx.y;
                if (dx * dx + dy * dy <= rSq) return true;
            }
            return false;
        }

        private void CreateBarrierMaterials()
        {
            // Generate crisp high-contrast NFS ">>> ROAD CLOSED >>>" yellow/orange/red glowing chevron stripe texture!
            const int w = 256;
            const int h = 128;
            chevronTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            chevronTex.wrapMode = TextureWrapMode.Repeat;
            chevronTex.filterMode = FilterMode.Bilinear;

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                float edgeGlow = (v < 0.14f || v > 0.86f) ? 1f : 0f;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    // Bold diagonal NFS chevron arrow pattern!
                    float dv = Mathf.Abs(v - 0.5f) * 2f;
                    float pattern = Mathf.Repeat(u * 4f - dv * 0.9f, 1f);
                    bool inArrow = pattern < 0.44f && v > 0.16f && v < 0.84f;

                    Color col;
                    if (edgeGlow > 0.5f)
                        col = new Color(1.0f, 0.72f, 0.08f, 0.96f);
                    else if (inArrow)
                        col = new Color(1.0f, 0.84f, 0.14f, 0.95f);
                    else
                        col = new Color(0.75f, 0.10f, 0.06f, 0.36f);
                    chevronTex.SetPixel(x, y, col);
                }
            }
            chevronTex.Apply();

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            holoBarrierMat = new Material(unlit) { name = "NFS_RoadClosed_HoloMat" };
            holoBarrierMat.SetTexture("_BaseMap", chevronTex);
            holoBarrierMat.SetTextureScale("_BaseMap", new Vector2(3.5f, 1f));
            holoBarrierMat.SetColor("_BaseColor", new Color(1.0f, 0.40f, 0.08f, 0.80f));
            holoBarrierMat.SetFloat("_Surface", 1f);
            holoBarrierMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            holoBarrierMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            holoBarrierMat.SetInt("_ZWrite", 0);
            holoBarrierMat.SetFloat("_Cull", 0f);
            holoBarrierMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            holoBarrierMat.SetOverrideTag("RenderType", "Transparent");
            holoBarrierMat.renderQueue = (int)RenderQueue.Transparent;
        }

        private void BuildDynamicRoundaboutRouteBarriers()
        {
            var container = new GameObject("NFS_DynamicRouteClosures").transform;
            container.SetParent(transform, false);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            Material matPost = new Material(lit);
            matPost.SetColor("_BaseColor", new Color(0.16f, 0.18f, 0.21f));
            matPost.SetFloat("_Metallic", 0.75f);
            matPost.SetFloat("_Smoothness", 0.55f);

            Material matBoard = new Material(lit);
            matBoard.SetColor("_BaseColor", new Color(0.84f, 0.14f, 0.10f));
            matBoard.SetFloat("_Smoothness", 0.40f);

            // Inspect EVERY highway endpoint AND mid-highway roundabout crossing -> strictly block ALL unchosen exits!
            for (int h = 0; h < KenyaNetworkData.Highways.Length; h++)
            {
                var def = KenyaNetworkData.Highways[h];
                var pts = KenyaNetworkData.SampleHighway(def, 8f);
                if (pts == null || pts.Count < 6) continue;

                TryPlaceBranchBarrier(container, h, def, pts, atStart: true, matPost, matBoard);
                TryPlaceBranchBarrier(container, h, def, pts, atStart: false, matPost, matBoard);

                // Also catch EVERY mid-highway roundabout exit (e.g. Nakuru, Narok, Kericho, Kisii, Kisumu, Eldoret!)
                for (int r = 0; r < KenyaNetworkData.Roundabouts.Length; r++)
                {
                    var rb = KenyaNetworkData.Roundabouts[r];
                    int hitIdx = -1;
                    float bestD = rb.outerRadius + 8f;
                    for (int i = 4; i < pts.Count - 4; i++)
                    {
                        float d = Vector2.Distance(new Vector2(pts[i].x, pts[i].z), rb.center);
                        if (d < bestD) { bestD = d; hitIdx = i; }
                    }
                    if (hitIdx > 0)
                    {
                        TryPlaceMidRoundaboutBranch(container, h, def, pts, hitIdx, +1, rb, matPost, matBoard);
                        TryPlaceMidRoundaboutBranch(container, h, def, pts, hitIdx, -1, rb, matPost, matBoard);
                    }
                }
            }
        }

        private void TryPlaceMidRoundaboutBranch(
            Transform parent, int highwayIndex, KenyaNetworkData.HighwayDef def, List<Vector3> pts,
            int hitIdx, int dirStep, KenyaNetworkData.RoundaboutDef rb, Material matPost, Material matBoard)
        {
            int idx = hitIdx;
            while (idx > 1 && idx < pts.Count - 2 &&
                   Vector2.Distance(new Vector2(pts[idx].x, pts[idx].z), rb.center) < rb.outerRadius + 22f)
            {
                idx += dirStep;
            }
            if (idx <= 1 || idx >= pts.Count - 2) return;
            Vector3 p = pts[idx];
            if (!KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(p.x, p.z), 12f)) return;
            Vector3 fwd = (pts[Mathf.Clamp(idx + dirStep, 0, pts.Count - 1)] - pts[Mathf.Clamp(idx - dirStep, 0, pts.Count - 1)]);
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) return;
            fwd.Normalize();
            SpawnSingleBarrier(parent, highwayIndex, def, p, fwd, $"RoadClosed_H{highwayIndex}_Mid_{idx}", matPost, matBoard);
        }

        private void TryPlaceBranchBarrier(
            Transform parent, int highwayIndex, KenyaNetworkData.HighwayDef def, List<Vector3> pts,
            bool atStart, Material matPost, Material matBoard)
        {
            Vector3 endPt = atStart ? pts[0] : pts[pts.Count - 1];
            int rbtIdx = KenyaNetworkData.FindRoundaboutNear(new Vector2(endPt.x, endPt.z), 36f);
            if (rbtIdx < 0) return;

            // Walk ~34m down this highway branch away from the roundabout so the barrier NEVER intrudes onto the roundabout ring!
            int sampleIdx = atStart ? Mathf.Min(pts.Count - 2, 5) : Mathf.Max(1, pts.Count - 6);
            Vector3 p = pts[sampleIdx];
            if (!KenyaNetworkData.IsClearOfAllRoundabouts(new Vector2(p.x, p.z), 14f)) return;

            Vector3 fwd = atStart
                ? (pts[Mathf.Min(pts.Count - 1, sampleIdx + 1)] - pts[Mathf.Max(0, sampleIdx - 1)])
                : (pts[Mathf.Max(0, sampleIdx - 1)] - pts[Mathf.Min(pts.Count - 1, sampleIdx + 1)]);
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) return;
            fwd.Normalize();
            SpawnSingleBarrier(parent, highwayIndex, def, p, fwd, $"RoadClosed_H{highwayIndex}_{(atStart ? "Start" : "End")}", matPost, matBoard);
        }

        private void SpawnSingleBarrier(
            Transform parent, int highwayIndex, KenyaNetworkData.HighwayDef def, Vector3 p, Vector3 fwd,
            string barrierName, Material matPost, Material matBoard)
        {
            float halfW = KenyaNetworkData.GetRoadHalfWidthAt(def, new Vector2(p.x, p.z));
            float fullW = halfW * 2.0f + 1.2f;

            var bGo = new GameObject(barrierName);
            bGo.transform.SetParent(parent, false);
            bGo.transform.position = new Vector3(p.x, KenyaNetworkData.GetElevationAt(p.x, p.z), p.z);
            bGo.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);

            // Wide solid collider spanning FULL tarmac + both verges (strict route enforcement — zero off-road bypass!)
            var col = bGo.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 2.0f, 0f);
            col.size = new Vector3(fullW + 14.0f, 4.0f, 1.4f);

            // Iconic Need-For-Speed Glowing Animated Chevron Holo-Barrier spanning across the road!
            var wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
            wall.name = "NFS_HoloChevronWall";
            Destroy(wall.GetComponent<Collider>());
            wall.transform.SetParent(bGo.transform, false);
            wall.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            wall.transform.localScale = new Vector3(fullW, 2.35f, 1f);
            var wr = wall.GetComponent<Renderer>();
            wr.sharedMaterial = holoBarrierMat;
            wr.shadowCastingMode = ShadowCastingMode.Off;

            // Physical roadside barrier stanchions + bold red/white "ROAD CLOSED" sign board!
            for (int side = -1; side <= 1; side += 2)
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(post.GetComponent<Collider>());
                post.transform.SetParent(bGo.transform, false);
                post.transform.localPosition = new Vector3(side * (halfW + 0.25f), 1.45f, 0f);
                post.transform.localScale = new Vector3(0.24f, 1.45f, 0.24f);
                post.GetComponent<Renderer>().sharedMaterial = matPost;
            }

            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(board.GetComponent<Collider>());
            board.transform.SetParent(bGo.transform, false);
            board.transform.localPosition = new Vector3(0f, 2.95f, 0f);
            board.transform.localScale = new Vector3(6.8f, 0.85f, 0.16f);
            board.GetComponent<Renderer>().sharedMaterial = matBoard;

            AddSignLabel(bGo.transform, "ROAD CLOSED  •  FOLLOW ROUTE", new Vector3(0f, 2.95f, -0.10f), Quaternion.identity);
            AddSignLabel(bGo.transform, "ROAD CLOSED  •  FOLLOW ROUTE", new Vector3(0f, 2.95f,  0.10f), Quaternion.Euler(0f, 180f, 0f));

            branchBarriers.Add(new BranchBarrier { highwayIndex = highwayIndex, xz = new Vector2(p.x, p.z), halfW = halfW, root = bGo, holoRenderer = wr });
        }

        private void CollectStaticCityClosureBarriers()
        {
            // Bind our animated NFS chevron shader onto any static side-street ROAD CLOSED holo quads placed in major cities!
            foreach (var r in FindObjectsByType<MeshRenderer>())
            {
                if (r != null && r.gameObject.name.Contains("CityRoadClosedHolo"))
                {
                    r.sharedMaterial = holoBarrierMat;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    staticRoadClosedRenderers.Add(r);
                }
            }
        }

        private static void AddSignLabel(Transform parent, string txt, Vector3 localPos, Quaternion rot)
        {
            var go = new GameObject("RoadClosedTxt");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = txt;
            tmp.fontSize = 3.2f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new Vector2(6.6f, 0.78f);
        }
    }
}

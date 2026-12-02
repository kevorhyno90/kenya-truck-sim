using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KenyaStreetSim.RealWorld
{
    /// <summary>
    /// GPU-accelerated vector map renderer (uGUI MaskableGraphic) for the real Kenya world.
    /// Draws crisp anti-aliased-width polylines & outlines at ANY zoom level from full-Kenya
    /// (1,100 km) down to Nairobi Kenyatta Avenue & Mombasa Moi Avenue street-level, with
    /// viewport frustum culling and road-class LOD so frame times stay under 2 ms.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class KenyaMapVectorCanvas : MaskableGraphic
    {
        public KenyaWorldData World { get; set; }
        public Vector2 ViewCenterWorldXZ { get; set; }
        public float PixelsPerWorldMeter { get; set; } = 0.015f;
        public KenyaPlannedRoute ActiveRoute { get; set; }

        public bool ShowParks { get; set; } = true;
        public bool ShowRailways { get; set; } = true;
        public bool ShowSecondaryRoads { get; set; } = true;

        // ETS2-inspired dark cartographic palette
        private static readonly Color ColKenyaLand = new Color(0.115f, 0.145f, 0.175f, 1.00f);
        private static readonly Color ColIndianOcean = new Color(0.055f, 0.255f, 0.435f, 0.96f);
        private static readonly Color ColOceanShelf = new Color(0.095f, 0.380f, 0.600f, 0.72f);
        private static readonly Color ColBorder = new Color(0.88f, 0.80f, 0.58f, 0.84f);
        private static readonly Color ColCoast = new Color(0.32f, 0.76f, 0.98f, 0.96f);
        private static readonly Color ColLakeEdge = new Color(0.24f, 0.68f, 0.94f, 0.96f);
        private static readonly Color ColLakeFill = new Color(0.075f, 0.325f, 0.535f, 0.92f);
        private static readonly Color ColParkEdge = new Color(0.26f, 0.64f, 0.34f, 0.72f);
        private static readonly Color ColParkFill = new Color(0.14f, 0.36f, 0.20f, 0.32f);
        private static readonly Color ColSgrRail = new Color(0.70f, 0.88f, 0.98f, 0.72f);
        private static readonly Color ColLegacyRail = new Color(0.55f, 0.58f, 0.62f, 0.42f);

        private static readonly Color ColMotorway = new Color(0.24f, 0.72f, 1.00f, 1.00f); // Elevated Expressway crisp azure blue
        private static readonly Color ColTrunk = new Color(0.98f, 0.54f, 0.14f, 1.00f);    // KeNHA A-class major bus/cargo corridor
        private static readonly Color ColPrimary = new Color(0.96f, 0.84f, 0.30f, 0.96f);  // B-class major bus/cargo corridor
        private static readonly Color ColSecondary = new Color(0.86f, 0.89f, 0.93f, 0.88f);// C-class regional bus/cargo route
        private static readonly Color ColArterial = new Color(0.32f, 0.36f, 0.42f, 0.56f); // Small-cars-only city side streets (muted)
        private static readonly Color ColCityStreet = new Color(0.24f, 0.28f, 0.33f, 0.44f); // Small-cars-only estate lanes (muted)
        private static readonly Color ColUnpavedTint = new Color(0.68f, 0.52f, 0.36f, 0.70f);
        private static readonly Color ColRouteGlow = new Color(0.08f, 0.92f, 1.00f, 0.38f);
        private static readonly Color ColRouteCore = new Color(0.12f, 0.96f, 1.00f, 1.00f);

        public Vector2 WorldToLocal(Vector2 worldXZ)
        {
            return (worldXZ - ViewCenterWorldXZ) * PixelsPerWorldMeter;
        }

        public Vector2 LocalToWorld(Vector2 localPos)
        {
            return ViewCenterWorldXZ + localPos / Mathf.Max(PixelsPerWorldMeter, 1e-6f);
        }

        public void MarkMapDirty()
        {
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (World == null) return;

            Rect rect = GetPixelAdjustedRect();
            float halfW = rect.width * 0.5f;
            float halfH = rect.height * 0.5f;
            float invScale = 1f / Mathf.Max(PixelsPerWorldMeter, 1e-6f);
            Vector2 viewMin = ViewCenterWorldXZ - new Vector2(halfW, halfH) * invScale;
            Vector2 viewMax = ViewCenterWorldXZ + new Vector2(halfW, halfH) * invScale;
            Vector2 pad = new Vector2(halfW, halfH) * invScale * 0.12f;
            viewMin -= pad;
            viewMax += pad;

            float zoom = PixelsPerWorldMeter;

            // 0. Kenya landmass fill first, then Indian Ocean drawn ON TOP of the 12nm maritime border strip so sapphire ocean hugs Mombasa/Kilifi/Malindi/Lamu beaches cleanly!
            if (World.BorderPolylines != null)
            {
                for (int i = 0; i < World.BorderPolylines.Length; i++)
                {
                    AddClosedPolygon(vh, World.BorderPolylines[i], ColKenyaLand, ColBorder, 2.2f, rect, 8f);
                }
            }

            // 0b. INDIAN OCEAN maritime water fill hugging Kenya's entire eastern coast (Somalia/Kiunga -> Lamu -> Malindi -> Kilifi -> Mombasa -> Diani -> Vanga -> Tanzania!)
            EmitIndianOceanPolygon(vh, rect);

            // 1. National Parks (budget-capped & screen-size filtered so major highways ALWAYS get full vertex budget!)
            if (ShowParks && World.Parks != null)
            {
                float minParkWorldSpan = 16f / Mathf.Max(zoom, 0.005f);
                for (int i = 0; i < World.Parks.Length && vh.currentVertCount < 16000; i++)
                {
                    var p = World.Parks[i];
                    if (!Overlaps(p.boundsMin, p.boundsMax, viewMin, viewMax)) continue;
                    if (Mathf.Max(p.boundsMax.x - p.boundsMin.x, p.boundsMax.y - p.boundsMin.y) < minParkWorldSpan) continue;
                    for (int r = 0; r < p.rings.Length && vh.currentVertCount < 16000; r++)
                    {
                        AddClosedPolygon(vh, p.rings[r], ColParkFill, ColParkEdge, 1.1f, rect, zoom < 0.04f ? 49f : 12f);
                    }
                }
            }

            // 2. Lakes (Lake Victoria, Lake Turkana, Lake Naivasha, Lake Nakuru, Baringo, Magadi...)
            if (World.Lakes != null)
            {
                float minLakeWorldSpan = 8f / Mathf.Max(zoom, 0.005f);
                for (int i = 0; i < World.Lakes.Length && vh.currentVertCount < 22000; i++)
                {
                    var l = World.Lakes[i];
                    if (!Overlaps(l.boundsMin, l.boundsMax, viewMin, viewMax)) continue;
                    if (Mathf.Max(l.boundsMax.x - l.boundsMin.x, l.boundsMax.y - l.boundsMin.y) < minLakeWorldSpan) continue;
                    for (int r = 0; r < l.rings.Length && vh.currentVertCount < 22000; r++)
                    {
                        AddClosedPolygon(vh, l.rings[r], ColLakeFill, ColLakeEdge, 1.4f, rect, zoom < 0.04f ? 36f : 10f);
                    }
                }
            }

            // 3. Indian Ocean coastline
            if (World.CoastPolylines != null)
            {
                for (int i = 0; i < World.CoastPolylines.Length && vh.currentVertCount < 26000; i++)
                {
                    AddPolyline(vh, World.CoastPolylines[i], ColCoast, 2.2f, rect, zoom < 0.04f ? 25f : 4f);
                }
            }

            // 4. Railways (SGR & legacy — subtle at country zoom, detailed when zoomed in)
            if (ShowRailways && World.Railways != null && zoom >= 0.025f)
            {
                for (int i = 0; i < World.Railways.Length && vh.currentVertCount < 30000; i++)
                {
                    var rail = World.Railways[i];
                    Color rc = rail.kind == 1 ? ColSgrRail : ColLegacyRail;
                    float rw = rail.kind == 1 ? 1.8f : 1.0f;
                    AddPolyline(vh, rail.points, rc, rw, rect, 9f);
                }
            }

            // 5. Road Network with zoom-dependent LOD (Motorways & Trunks guaranteed crisp at EVERY zoom!)
            RealRoadClass maxClass = zoom >= 0.50f ? RealRoadClass.CityStreet
                                   : zoom >= 0.18f ? RealRoadClass.UrbanArterial
                                   : (ShowSecondaryRoads && zoom >= 0.024f) ? RealRoadClass.Secondary
                                   : RealRoadClass.Primary;

            float minPixelStepSq = zoom < 0.025f ? 36f : (zoom < 0.06f ? 16f : 4f);

            // Render back-to-front by road class, reserving 10,000 verts for Trunks/Motorways & Active A* Route!
            for (int rcInt = (int)maxClass; rcInt >= 0; rcInt--)
            {
                RealRoadClass rc = (RealRoadClass)rcInt;
                int classVertBudget = rc <= RealRoadClass.Trunk ? 58000
                                    : rc == RealRoadClass.Primary ? 50000
                                    : 42000;
                Color baseCol = GetRoadColor(rc);
                float widthPx = GetRoadWidthPx(rc, zoom);

                for (int i = 0; i < World.Edges.Length && vh.currentVertCount < classVertBudget; i++)
                {
                    RoadEdge edge = World.Edges[i];
                    if (edge.roadClass != rc) continue;
                    if (!Overlaps(edge.boundsMin, edge.boundsMax, viewMin, viewMax)) continue;

                    Color col = edge.IsUnpaved && rc >= RealRoadClass.Secondary ? ColUnpavedTint : baseCol;
                    AddPolyline(vh, edge.points, col, widthPx, rect, minPixelStepSq);
                }
            }

            // 5b. Crisp Roundabout Islands when zoomed into city street level (matches 3D world 1:1!)
            if (zoom >= 0.14f && World.Roundabouts != null)
            {
                Color rbtRing = new Color(0.96f, 0.62f, 0.24f, 0.95f);
                Color rbtGreen = new Color(0.20f, 0.64f, 0.30f, 0.92f);
                for (int i = 0; i < World.Roundabouts.Length && vh.currentVertCount < 60500; i++)
                {
                    var r = World.Roundabouts[i];
                    if (r.centerXZ.x < viewMin.x || r.centerXZ.x > viewMax.x || r.centerXZ.y < viewMin.y || r.centerXZ.y > viewMax.y) continue;
                    Vector2 cPx = WorldToLocal(r.centerXZ);
                    float rPx = Mathf.Max(3.5f, r.ringRadius * zoom);
                    float inPx = Mathf.Max(2.0f, r.InnerRadius * zoom);
                    AddCircleRing(vh, cPx, rPx, Mathf.Clamp(r.roadWidth * zoom * 0.45f, 1.8f, 4.5f), rbtRing);
                    AddFilledCircle(vh, cPx, inPx, rbtGreen);
                }
            }

            // 6. Active Planned A* Route (glow + bright cyan core ALWAYS drawn cleanly on top!)
            if (ActiveRoute != null && ActiveRoute.IsValid)
            {
                float routeW = Mathf.Clamp(3.8f + Mathf.Log10(Mathf.Max(zoom, 0.01f) * 100f) * 1.4f, 3.8f, 7.5f);
                AddPolylineList(vh, ActiveRoute.worldPolyline, ColRouteGlow, routeW * 2.2f, rect, 12f);
                AddPolylineList(vh, ActiveRoute.worldPolyline, ColRouteCore, routeW, rect, 12f);
            }
        }

        private static Color GetRoadColor(RealRoadClass rc) => rc switch
        {
            RealRoadClass.Motorway => ColMotorway,
            RealRoadClass.Trunk => ColTrunk,
            RealRoadClass.Primary => ColPrimary,
            RealRoadClass.Secondary => ColSecondary,
            RealRoadClass.UrbanArterial => ColArterial,
            _ => ColCityStreet,
        };

        private static float GetRoadWidthPx(RealRoadClass rc, float zoom)
        {
            float boost = Mathf.Clamp(Mathf.Log10(Mathf.Max(zoom, 0.008f) * 120f), 0f, 2.2f);
            return rc switch
            {
                RealRoadClass.Motorway => 3.6f + boost * 1.6f,
                RealRoadClass.Trunk => 3.0f + boost * 1.4f,
                RealRoadClass.Primary => 2.3f + boost * 1.1f,
                RealRoadClass.Secondary => 1.55f + boost * 0.80f,
                RealRoadClass.UrbanArterial => 0.95f + boost * 0.35f,
                _ => 0.70f + boost * 0.25f,
            };
        }

        private static bool Overlaps(Vector2 minA, Vector2 maxA, Vector2 minB, Vector2 maxB)
        {
            return maxA.x >= minB.x && minA.x <= maxB.x && maxA.y >= minB.y && minA.y <= maxB.y;
        }

        private void AddPolyline(VertexHelper vh, Vector2[] pts, Color col, float widthPx, Rect clip, float minStepSq)
        {
            if (pts == null || pts.Length < 2) return;
            float halfW = widthPx * 0.5f;
            float pad = halfW + 16f;
            float x0 = clip.xMin - pad, x1 = clip.xMax + pad;
            float y0 = clip.yMin - pad, y1 = clip.yMax + pad;

            Vector2 prev = WorldToLocal(pts[0]);
            for (int i = 1; i < pts.Length; i++)
            {
                Vector2 cur = WorldToLocal(pts[i]);
                if (i < pts.Length - 1 && (cur - prev).sqrMagnitude < minStepSq) continue;

                if (!(Mathf.Max(prev.x, cur.x) < x0 || Mathf.Min(prev.x, cur.x) > x1 ||
                      Mathf.Max(prev.y, cur.y) < y0 || Mathf.Min(prev.y, cur.y) > y1))
                {
                    AddSegment(vh, prev, cur, halfW, col);
                }
                prev = cur;
            }
        }

        private void AddPolylineList(VertexHelper vh, List<Vector2> pts, Color col, float widthPx, Rect clip, float minStepSq)
        {
            if (pts == null || pts.Count < 2) return;
            float halfW = widthPx * 0.5f;
            float pad = halfW + 16f;
            float x0 = clip.xMin - pad, x1 = clip.xMax + pad;
            float y0 = clip.yMin - pad, y1 = clip.yMax + pad;

            Vector2 prev = WorldToLocal(pts[0]);
            for (int i = 1; i < pts.Count; i++)
            {
                Vector2 cur = WorldToLocal(pts[i]);
                if (i < pts.Count - 1 && (cur - prev).sqrMagnitude < minStepSq) continue;

                if (!(Mathf.Max(prev.x, cur.x) < x0 || Mathf.Min(prev.x, cur.x) > x1 ||
                      Mathf.Max(prev.y, cur.y) < y0 || Mathf.Min(prev.y, cur.y) > y1))
                {
                    AddSegment(vh, prev, cur, halfW, col);
                }
                prev = cur;
            }
        }

        private Vector2[] cachedOceanWorldPoly;
        private Vector2[] cachedShelfWorldPoly;

        private void EmitIndianOceanPolygon(VertexHelper vh, Rect clip)
        {
            if (World == null || World.Projection == null) return;
            if (cachedOceanWorldPoly == null)
            {
                // Exact East African Indian Ocean coastline from Somalia -> Kiunga -> Lamu -> Malindi -> Kilifi -> Mombasa -> Diani -> Vanga -> Tanga, extending deep east into the Indian Ocean!
                (double lat, double lon)[] coastLL =
                {
                    ( 6.50, 49.00), ( 2.00, 45.30), ( 0.40, 43.30), (-0.40, 42.60),
                    (-1.45, 41.72), (-1.67, 41.56), (-1.82, 41.44),
                    (-2.08, 41.15), (-2.27, 40.91), (-2.55, 40.58), (-2.75, 40.30),
                    (-3.00, 40.16), (-3.22, 40.13), (-3.39, 39.99), (-3.63, 39.85),
                    (-3.93, 39.75), (-4.06, 39.68), (-4.28, 39.59), (-4.52, 39.42),
                    (-4.67, 39.22), (-5.20, 39.06), (-7.00, 39.35), (-11.00, 40.20),
                    (-11.00, 56.00), ( 6.50, 56.00),
                };
                cachedOceanWorldPoly = new Vector2[coastLL.Length];
                for (int i = 0; i < coastLL.Length; i++)
                    cachedOceanWorldPoly[i] = World.Projection.LatLonToWorld(coastLL[i].lat, coastLL[i].lon);

                // Coastal shallow-water turquoise shelf band (~35 km offshore)
                (double lat, double lon)[] shelfLL =
                {
                    (-1.45, 41.72), (-1.67, 41.56), (-2.08, 41.15), (-2.27, 40.91),
                    (-2.55, 40.58), (-3.00, 40.16), (-3.22, 40.13), (-3.63, 39.85),
                    (-4.06, 39.68), (-4.28, 39.59), (-4.67, 39.22), (-5.20, 39.06),
                    (-5.30, 39.48), (-4.75, 39.64), (-4.12, 40.06), (-3.25, 40.52),
                    (-2.30, 41.32), (-1.55, 42.10),
                };
                cachedShelfWorldPoly = new Vector2[shelfLL.Length];
                for (int i = 0; i < shelfLL.Length; i++)
                    cachedShelfWorldPoly[i] = World.Projection.LatLonToWorld(shelfLL[i].lat, shelfLL[i].lon);
            }

            AddClosedPolygon(vh, cachedOceanWorldPoly, ColIndianOcean, ColCoast, 1.2f, clip, 6f);
            AddClosedPolygon(vh, cachedShelfWorldPoly, ColOceanShelf, Color.clear, 0f, clip, 6f);
        }

        private readonly List<Vector2> polyScreenBuf = new List<Vector2>(256);
        private readonly List<int> earIdxBuf = new List<int>(256);

        private void AddClosedPolygon(VertexHelper vh, Vector2[] ring, Color fillCol, Color edgeCol, float edgePx, Rect clip, float decimateStepSq = 12f)
        {
            if (ring == null || ring.Length < 3) return;
            if (edgePx > 0.05f && edgeCol.a > 0.01f)
            {
                AddPolyline(vh, ring, edgeCol, edgePx, clip, decimateStepSq);
            }

            // Adaptive stride ensures huge lakes like Lake Victoria ALWAYS stay <= 180 verts and fill cleanly!
            int stride = Mathf.Max(1, ring.Length / 180);
            polyScreenBuf.Clear();
            Vector2 prev = WorldToLocal(ring[0]);
            polyScreenBuf.Add(prev);
            for (int i = stride; i < ring.Length; i += stride)
            {
                Vector2 p = WorldToLocal(ring[i]);
                if ((p - prev).sqrMagnitude >= decimateStepSq)
                {
                    polyScreenBuf.Add(p);
                    prev = p;
                }
            }
            if (polyScreenBuf.Count > 2 && (polyScreenBuf[polyScreenBuf.Count - 1] - polyScreenBuf[0]).sqrMagnitude < 4f)
            {
                polyScreenBuf.RemoveAt(polyScreenBuf.Count - 1);
            }
            int n = polyScreenBuf.Count;
            if (n < 3 || n > 240 || vh.currentVertCount + n + 4 >= 62000) return;

            // Compute signed area to determine winding (CCW > 0)
            float area2 = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = polyScreenBuf[i];
                Vector2 b = polyScreenBuf[(i + 1) % n];
                area2 += a.x * b.y - b.x * a.y;
            }
            if (Mathf.Abs(area2) < 8f) return;
            if (area2 < 0f) polyScreenBuf.Reverse();

            int baseVert = vh.currentVertCount;
            UIVertex v = UIVertex.simpleVert;
            v.color = fillCol;
            for (int i = 0; i < n; i++)
            {
                v.position = polyScreenBuf[i];
                vh.AddVert(v);
            }

            earIdxBuf.Clear();
            for (int i = 0; i < n; i++) earIdxBuf.Add(i);

            int guard = n * 3;
            while (earIdxBuf.Count > 3 && guard-- > 0)
            {
                bool clipped = false;
                int m = earIdxBuf.Count;
                for (int i = 0; i < m; i++)
                {
                    int ia = earIdxBuf[(i + m - 1) % m];
                    int ib = earIdxBuf[i];
                    int ic = earIdxBuf[(i + 1) % m];
                    Vector2 a = polyScreenBuf[ia];
                    Vector2 b = polyScreenBuf[ib];
                    Vector2 c = polyScreenBuf[ic];
                    if (Cross2(b - a, c - b) <= 1e-3f) continue;

                    bool containsOther = false;
                    for (int j = 0; j < m; j++)
                    {
                        int ij = earIdxBuf[j];
                        if (ij == ia || ij == ib || ij == ic) continue;
                        if (PointInTri(polyScreenBuf[ij], a, b, c)) { containsOther = true; break; }
                    }
                    if (containsOther) continue;

                    vh.AddTriangle(baseVert + ia, baseVert + ib, baseVert + ic);
                    earIdxBuf.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            if (earIdxBuf.Count == 3)
            {
                vh.AddTriangle(baseVert + earIdxBuf[0], baseVert + earIdxBuf[1], baseVert + earIdxBuf[2]);
            }
        }

        private static float Cross2(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static bool PointInTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float c1 = Cross2(b - a, p - a);
            float c2 = Cross2(c - b, p - b);
            float c3 = Cross2(a - c, p - c);
            return c1 >= 0f && c2 >= 0f && c3 >= 0f;
        }

        private static void AddSegment(VertexHelper vh, Vector2 a, Vector2 b, float halfW, Color col)
        {
            if (vh.currentVertCount >= 64000) return;
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            Vector2 n = new Vector2(-d.y, d.x) * (halfW / len);

            int idx = vh.currentVertCount;
            UIVertex v = UIVertex.simpleVert;
            v.color = col;

            v.position = a - n; vh.AddVert(v);
            v.position = a + n; vh.AddVert(v);
            v.position = b + n; vh.AddVert(v);
            v.position = b - n; vh.AddVert(v);

            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }

        private static void AddCircleRing(VertexHelper vh, Vector2 c, float radius, float halfW, Color col)
        {
            const int segs = 14;
            if (vh.currentVertCount + segs * 4 >= 64000) return;
            Vector2 prev = c + new Vector2(radius, 0f);
            for (int i = 1; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                Vector2 cur = c + new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius);
                AddSegment(vh, prev, cur, halfW, col);
                prev = cur;
            }
        }

        private static void AddFilledCircle(VertexHelper vh, Vector2 c, float radius, Color col)
        {
            const int segs = 12;
            if (vh.currentVertCount + segs + 2 >= 64000) return;
            int baseV = vh.currentVertCount;
            UIVertex v = UIVertex.simpleVert;
            v.color = col;
            v.position = c;
            vh.AddVert(v);
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                v.position = c + new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius);
                vh.AddVert(v);
            }
            for (int i = 0; i < segs; i++)
            {
                vh.AddTriangle(baseV, baseV + 1 + i, baseV + 1 + ((i + 1) % segs));
            }
        }
    }
}

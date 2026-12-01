using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KenyaStreetSim.RealWorld
{
    /// <summary>
    /// High-performance batched 3D architectural & street-furniture mesh generator for
    /// Real Nairobi and all Kenyan cities/towns.
    /// Generates genuinely multi-part, dimensional Kenyan architecture (CBD corporate towers
    /// with colonnade podiums & curtain-wall mullions, Nairobi residential apartment blocks with
    /// protruding balconies, perimeter walls & black Kentank rooftop water tanks, Karen/Runda
    /// clay-tile maisonettes, Eastleigh/River Rd mixed-use commercial arcades, Industrial Area
    /// go-downs, Mombasa Swahili coral-stone buildings, emissive Kenyan cobra-head streetlights,
    /// cantilever traffic signals, black-and-yellow pedestrian guardrails, bus stage shelters,
    /// planters & Kenyan flags) into ~14 batched per-tile meshes (~14 draw calls total per 512 m tile!).
    /// </summary>
    public sealed class KenyaArchitectureMeshBuilder
    {
        public sealed class Bucket
        {
            public readonly List<Vector3> verts = new List<Vector3>(512);
            public readonly List<Vector2> uvs = new List<Vector2>(512);
            public readonly List<int> tris = new List<int>(768);

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                tris.Add(i + 1); tris.Add(i + 2); tris.Add(i + 3);
            }

            public void AddTri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                uvs.Add(ua); uvs.Add(ub); uvs.Add(uc);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }

            public Mesh ToMesh(string name)
            {
                if (verts.Count == 0) return null;
                var m = new Mesh { name = name };
                if (verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(verts);
                m.SetUVs(0, uvs);
                m.SetTriangles(tris, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        // Batched architecture & street-furniture material buckets
        public readonly Bucket concrete = new Bucket();       // Podiums, slabs, mullions, perimeter walls, balconies, curbs
        public readonly Bucket glassBlue = new Bucket();      // Reflective Nairobi blue curtain-wall glass
        public readonly Bucket glassDark = new Bucket();      // Tinted charcoal glass, recessed apartment windows
        public readonly Bucket glassGlow = new Bucket();      // Warm lit evening/office interior window accents
        public readonly Bucket plasterCream = new Bucket();   // Warm Nairobi cream apartments & heritage facades
        public readonly Bucket plasterWarm = new Bucket();    // Warm Kenyan sandstone / ochre facades
        public readonly Bucket plasterTerra = new Bucket();   // Terracotta residential flats & accent walls
        public readonly Bucket coralStone = new Bucket();     // Mombasa Swahili coral-stone & coastal facades
        public readonly Bucket roofTileRed = new Bucket();    // Clay-tile red hipped roofs (maisonettes/apartments)
        public readonly Bucket roofMabati = new Bucket();     // Corrugated steel blue-green roofs & go-downs
        public readonly Bucket darkMetal = new Bucket();      // Railings, gates, mullions, Kentank water tanks, traffic housings
        public readonly Bucket steelPole = new Bucket();      // Galvanized streetlights, traffic masts, flagpoles, shelters
        public readonly Bucket canopyAccent = new Bucket();   // Kenyan green/brand awnings, bus shelter canopies
        public readonly Bucket accentYellow = new Bucket();   // Black-and-yellow guardrail stripes, road bollards
        public readonly Bucket lampGlow = new Bucket();       // Emissive warm-white LED streetlight lenses
        public readonly Bucket sigRed = new Bucket();         // Traffic light red lenses & Kenyan flag red
        public readonly Bucket sigAmber = new Bucket();       // Traffic light amber lenses
        public readonly Bucket sigGreen = new Bucket();       // Traffic light green lenses & Kenyan flag green

        // =====================================================================
        // PRIMITIVE GEOMETRY BUILDERS (LOCAL TO ORIGIN + YAW)
        // =====================================================================
        private static Vector3 Xform(Vector3 origin, float cosY, float sinY, float lx, float ly, float lz)
        {
            return new Vector3(
                origin.x + lx * cosY + lz * sinY,
                origin.y + ly,
                origin.z - lx * sinY + lz * cosY);
        }

        public static void AddBox(Bucket b, Vector3 origin, float yawRad, Vector3 localCenter, Vector3 size)
        {
            float c = Mathf.Cos(yawRad);
            float s = Mathf.Sin(yawRad);
            float hx = size.x * 0.5f;
            float hy = size.y * 0.5f;
            float hz = size.z * 0.5f;
            float x0 = localCenter.x - hx, x1 = localCenter.x + hx;
            float y0 = localCenter.y - hy, y1 = localCenter.y + hy;
            float z0 = localCenter.z - hz, z1 = localCenter.z + hz;

            Vector3 p000 = Xform(origin, c, s, x0, y0, z0);
            Vector3 p100 = Xform(origin, c, s, x1, y0, z0);
            Vector3 p010 = Xform(origin, c, s, x0, y1, z0);
            Vector3 p110 = Xform(origin, c, s, x1, y1, z0);
            Vector3 p001 = Xform(origin, c, s, x0, y0, z1);
            Vector3 p101 = Xform(origin, c, s, x1, y0, z1);
            Vector3 p011 = Xform(origin, c, s, x0, y1, z1);
            Vector3 p111 = Xform(origin, c, s, x1, y1, z1);

            float ux = Mathf.Max(0.25f, size.x * 0.25f);
            float uy = Mathf.Max(0.25f, size.y * 0.25f);
            float uz = Mathf.Max(0.25f, size.z * 0.25f);

            // Front (-Z) & Back (+Z)
            b.AddQuad(p000, p100, p010, p110, Vector2.zero, new Vector2(ux, 0), new Vector2(0, uy), new Vector2(ux, uy));
            b.AddQuad(p101, p001, p111, p011, Vector2.zero, new Vector2(ux, 0), new Vector2(0, uy), new Vector2(ux, uy));
            // Left (-X) & Right (+X)
            b.AddQuad(p001, p000, p011, p010, Vector2.zero, new Vector2(uz, 0), new Vector2(0, uy), new Vector2(uz, uy));
            b.AddQuad(p100, p101, p110, p111, Vector2.zero, new Vector2(uz, 0), new Vector2(0, uy), new Vector2(uz, uy));
            // Top (+Y)
            b.AddQuad(p010, p110, p011, p111, Vector2.zero, new Vector2(ux, 0), new Vector2(0, uz), new Vector2(ux, uz));
        }

        public static void AddCylinder(Bucket b, Vector3 origin, float yawRad, Vector3 localBottom, float radius, float height, int segs = 10, bool capTop = true)
        {
            float c = Mathf.Cos(yawRad);
            float s = Mathf.Sin(yawRad);
            float y0 = localBottom.y;
            float y1 = localBottom.y + height;

            Vector3 topC = Xform(origin, c, s, localBottom.x, y1, localBottom.z);
            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                float x0 = localBottom.x + Mathf.Cos(a0) * radius;
                float z0 = localBottom.z + Mathf.Sin(a0) * radius;
                float x1 = localBottom.x + Mathf.Cos(a1) * radius;
                float z1 = localBottom.z + Mathf.Sin(a1) * radius;

                Vector3 b0 = Xform(origin, c, s, x0, y0, z0);
                Vector3 b1 = Xform(origin, c, s, x1, y0, z1);
                Vector3 t0 = Xform(origin, c, s, x0, y1, z0);
                Vector3 t1 = Xform(origin, c, s, x1, y1, z1);

                float u0 = i / (float)segs;
                float u1 = (i + 1) / (float)segs;
                b.AddQuad(b1, b0, t1, t0, new Vector2(u0, 0), new Vector2(u1, 0), new Vector2(u0, 1), new Vector2(u1, 1));
                if (capTop)
                {
                    b.AddTri(topC, t1, t0, new Vector2(0.5f, 0.5f), new Vector2(u1, 1), new Vector2(u0, 1));
                }
            }
        }

        public static void AddPitchedRoof(Bucket b, Vector3 origin, float yawRad, Vector3 baseCenter, float width, float depth, float ridgeH, bool hipped = true)
        {
            float c = Mathf.Cos(yawRad);
            float s = Mathf.Sin(yawRad);
            float hx = width * 0.5f;
            float hz = depth * 0.5f;
            float y0 = baseCenter.y;
            float y1 = baseCenter.y + ridgeH;

            // Solid eaves soffit rim so roofs never look hollow from below or any angle
            AddBox(b, origin, yawRad, new Vector3(baseCenter.x, y0 + 0.14f, baseCenter.z), new Vector3(width, 0.28f, depth));

            Vector3 fl = Xform(origin, c, s, baseCenter.x - hx, y0 + 0.26f, baseCenter.z - hz);
            Vector3 fr = Xform(origin, c, s, baseCenter.x + hx, y0 + 0.26f, baseCenter.z - hz);
            Vector3 bl = Xform(origin, c, s, baseCenter.x - hx, y0 + 0.26f, baseCenter.z + hz);
            Vector3 br = Xform(origin, c, s, baseCenter.x + hx, y0 + 0.26f, baseCenter.z + hz);

            float ridgeHalfX = hipped ? Mathf.Max(0.45f, hx - hz * 0.62f) : hx;
            Vector3 rl = Xform(origin, c, s, baseCenter.x - ridgeHalfX, y1, baseCenter.z);
            Vector3 rr = Xform(origin, c, s, baseCenter.x + ridgeHalfX, y1, baseCenter.z);

            // Front slope (-Z, outward/upward normal) & Back slope (+Z, outward/upward normal)
            b.AddQuad(fl, fr, rl, rr, Vector2.zero, new Vector2(2, 0), new Vector2(0, 1), new Vector2(2, 1));
            b.AddQuad(br, bl, rr, rl, Vector2.zero, new Vector2(2, 0), new Vector2(0, 1), new Vector2(2, 1));
            // Left (-X) & Right (+X) hip/gable ends (outward/upward winding!)
            b.AddTri(bl, rl, fl, Vector2.zero, new Vector2(0.5f, 1), new Vector2(1, 0));
            b.AddTri(fr, rr, br, Vector2.zero, new Vector2(0.5f, 1), new Vector2(1, 0));
        }

        // =====================================================================
        // 1. REAL NAIROBI CBD / UPPER HILL / WESTLANDS ARCHITECTURAL TOWERS
        // =====================================================================
        public void AddNairobiCbdTower(Vector3 origin, float yawRad, float w, float d, int floors, int style, System.Random rng)
        {
            float floorH = 3.55f;
            float podiumH = 6.2f;
            float shaftFloors = Mathf.Max(3, floors - 2);
            float shaftH = shaftFloors * floorH;
            float totalH = podiumH + shaftH;

            // Concrete / Cabro ground plaza apron so NO building ever floats on bare grass!
            AddBox(concrete, origin, yawRad, new Vector3(0f, 0.14f, 0f), new Vector3(w + 3.4f, 0.28f, d + 3.4f));

            // 1) Double-height ground-floor recessed glass lobby + colonnade concrete pillars + shopfront awning
            AddBox(glassDark, origin, yawRad, new Vector3(0f, podiumH * 0.5f, 0f), new Vector3(w - 1.2f, podiumH - 0.4f, d - 1.2f));
            AddBox(concrete, origin, yawRad, new Vector3(0f, podiumH - 0.35f, 0f), new Vector3(w + 0.55f, 0.72f, d + 0.55f));
            // Colonnade perimeter pillars
            int colsX = Mathf.Max(3, Mathf.RoundToInt(w / 4.2f));
            for (int ix = 0; ix < colsX; ix++)
            {
                float px = Mathf.Lerp(-w * 0.5f + 0.45f, w * 0.5f - 0.45f, (float)ix / (colsX - 1));
                AddBox(concrete, origin, yawRad, new Vector3(px, podiumH * 0.5f, -d * 0.5f + 0.35f), new Vector3(0.70f, podiumH, 0.70f));
                AddBox(concrete, origin, yawRad, new Vector3(px, podiumH * 0.5f, +d * 0.5f - 0.35f), new Vector3(0.70f, podiumH, 0.70f));
            }
            // Entrance glass canopy / branded fascia overhang on road-facing (-Z) side
            Bucket awningBucket = (style == 1) ? plasterTerra : canopyAccent;
            AddBox(awningBucket, origin, yawRad, new Vector3(0f, 3.85f, -d * 0.5f - 0.55f), new Vector3(w * 0.78f, 0.45f, 1.35f));

            // 2) Main Architectural Tower Shaft (4 distinct real Nairobi architectural typologies!)
            float sw = w * 0.94f;
            float sd = d * 0.94f;
            Bucket frameBucket = style == 0 ? concrete : (style == 1 ? plasterCream : (style == 2 ? darkMetal : plasterWarm));
            Bucket glassBucket = style == 0 ? glassBlue : (style == 1 ? glassDark : (style == 2 ? glassDark : glassBlue));

            // Recessed reflective glass curtain-wall core
            AddBox(glassBucket, origin, yawRad, new Vector3(0f, podiumH + shaftH * 0.5f, 0f), new Vector3(sw - 0.45f, shaftH, sd - 0.45f));

            // Structural corner piers (gives real shadow relief!)
            float cornerW = style == 1 ? 1.45f : 1.05f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    AddBox(frameBucket, origin, yawRad,
                        new Vector3(sx * (sw * 0.5f - cornerW * 0.35f), podiumH + shaftH * 0.5f, sz * (sd * 0.5f - cornerW * 0.35f)),
                        new Vector3(cornerW, shaftH, cornerW));
                }
            }

            // Vertical architectural fins / concrete pilasters on front, back, left & right faces
            int finsX = Mathf.Max(2, Mathf.RoundToInt(sw / 3.8f));
            for (int i = 1; i < finsX; i++)
            {
                float fx = Mathf.Lerp(-sw * 0.5f, sw * 0.5f, (float)i / finsX);
                float finW = style == 1 ? 0.58f : 0.32f;
                float finD = style == 1 ? 0.65f : 0.42f;
                AddBox(frameBucket, origin, yawRad, new Vector3(fx, podiumH + shaftH * 0.5f, -sd * 0.5f), new Vector3(finW, shaftH, finD));
                AddBox(frameBucket, origin, yawRad, new Vector3(fx, podiumH + shaftH * 0.5f, +sd * 0.5f), new Vector3(finW, shaftH, finD));
            }
            int finsZ = Mathf.Max(2, Mathf.RoundToInt(sd / 4.2f));
            for (int i = 1; i < finsZ; i++)
            {
                float fz = Mathf.Lerp(-sd * 0.5f, sd * 0.5f, (float)i / finsZ);
                float finW = style == 1 ? 0.58f : 0.32f;
                AddBox(frameBucket, origin, yawRad, new Vector3(-sw * 0.5f, podiumH + shaftH * 0.5f, fz), new Vector3(0.48f, shaftH, finW));
                AddBox(frameBucket, origin, yawRad, new Vector3(+sw * 0.5f, podiumH + shaftH * 0.5f, fz), new Vector3(0.48f, shaftH, finW));
            }

            // Crisp horizontal floor slab spandrel ledges on every floor (or every 2nd floor on very tall towers for sleek rhythm)
            int bandStep = shaftFloors > 12 ? 2 : 1;
            for (int fl = 1; fl <= shaftFloors; fl += bandStep)
            {
                float fy = podiumH + fl * floorH;
                AddBox(frameBucket, origin, yawRad, new Vector3(0f, fy, 0f), new Vector3(sw + 0.32f, style == 1 ? 0.62f : 0.42f, sd + 0.32f));
                // Subtle warm illuminated office bays on select floors (adds genuine living depth!)
                if (rng.Next(3) == 0 && fl < shaftFloors)
                {
                    float bayX = (rng.Next(3) - 1) * sw * 0.25f;
                    AddBox(glassGlow, origin, yawRad, new Vector3(bayX, fy - floorH * 0.5f, -sd * 0.5f + 0.08f), new Vector3(sw * 0.24f, floorH * 0.52f, 0.22f));
                }
            }

            // 3) Stepped Upper Crown, Parapet, Mechanical Penthouse & Telecom Mast (real Nairobi skyline silhouettes!)
            AddBox(concrete, origin, yawRad, new Vector3(0f, totalH + 0.65f, 0f), new Vector3(sw + 0.55f, 1.3f, sd + 0.55f));
            if (style == 2 && shaftFloors >= 7)
            {
                // Sleek terraced upper crown (Upper Hill / Westlands GTC vibe!)
                float crownH = floorH * 2.5f;
                AddBox(glassBlue, origin, yawRad, new Vector3(0f, totalH + 1.3f + crownH * 0.5f, 0f), new Vector3(sw * 0.68f, crownH, sd * 0.68f));
                AddBox(darkMetal, origin, yawRad, new Vector3(0f, totalH + 1.3f + crownH + 0.35f, 0f), new Vector3(sw * 0.72f, 0.7f, sd * 0.72f));
                AddCylinder(steelPole, origin, yawRad, new Vector3(0f, totalH + 2.0f + crownH, 0f), 0.16f, 8.5f, 6, false);
            }
            else
            {
                // Concrete lift-motor penthouse + HVAC chillers
                AddBox(concrete, origin, yawRad, new Vector3(-sw * 0.15f, totalH + 2.4f, sd * 0.10f), new Vector3(sw * 0.42f, 3.2f, sd * 0.38f));
                AddBox(darkMetal, origin, yawRad, new Vector3(sw * 0.22f, totalH + 1.9f, -sd * 0.15f), new Vector3(2.2f, 1.5f, 1.8f));
                if (rng.Next(2) == 0)
                    AddCylinder(steelPole, origin, yawRad, new Vector3(sw * 0.28f, totalH + 1.3f, sd * 0.25f), 0.11f, 6.5f, 6, false);
            }
        }

        // =====================================================================
        // 2. REAL NAIROBI RESIDENTIAL APARTMENTS & FLATS
        //    (Kilimani, Kileleshwa, South B/C, Ngara, Pangani, Parklands, Buruburu, Kasarani!)
        // =====================================================================
        public void AddNairobiApartmentBlock(Vector3 origin, float yawRad, float w, float d, int floors, System.Random rng)
        {
            float floorH = 3.05f;
            float bodyH = floors * floorH;
            float yardW = w + 5.2f;
            float yardD = d + 5.2f;

            // Paved Cabro estate parking courtyard
            AddBox(concrete, origin, yawRad, new Vector3(0f, 0.10f, 0f), new Vector3(yardW, 0.20f, yardD));

            // Iconic Kenyan Masonry Compound Perimeter Wall + Gate Pillars + Black Steel Gate!
            float wallH = 2.15f;
            float hw = yardW * 0.5f;
            float hd = yardD * 0.5f;
            // Left, Right & Back perimeter walls
            AddBox(concrete, origin, yawRad, new Vector3(-hw, wallH * 0.5f, 0f), new Vector3(0.32f, wallH, yardD));
            AddBox(concrete, origin, yawRad, new Vector3(+hw, wallH * 0.5f, 0f), new Vector3(0.32f, wallH, yardD));
            AddBox(concrete, origin, yawRad, new Vector3(0f, wallH * 0.5f, +hd), new Vector3(yardW, wallH, 0.32f));
            // Front wall split around a 4.4 m black steel sliding estate gate!
            float gateHalf = 2.2f;
            float segW = Mathf.Max(1.0f, hw - gateHalf);
            AddBox(concrete, origin, yawRad, new Vector3(-gateHalf - segW * 0.5f, wallH * 0.5f, -hd), new Vector3(segW, wallH, 0.32f));
            AddBox(concrete, origin, yawRad, new Vector3(+gateHalf + segW * 0.5f, wallH * 0.5f, -hd), new Vector3(segW, wallH, 0.32f));
            // Gate pillars + steel gate
            AddBox(plasterWarm, origin, yawRad, new Vector3(-gateHalf, 1.35f, -hd), new Vector3(0.58f, 2.7f, 0.58f));
            AddBox(plasterWarm, origin, yawRad, new Vector3(+gateHalf, 1.35f, -hd), new Vector3(0.58f, 2.7f, 0.58f));
            AddBox(darkMetal, origin, yawRad, new Vector3(0f, 1.05f, -hd), new Vector3(gateHalf * 2f - 0.3f, 2.0f, 0.12f));

            // Main apartment masonry body (warm cream, ochre, or terracotta Kenyan estate colors!)
            int pal = rng.Next(3);
            Bucket wallBucket = pal == 0 ? plasterCream : (pal == 1 ? plasterWarm : plasterTerra);
            Bucket trimBucket = pal == 2 ? plasterCream : plasterTerra;

            AddBox(wallBucket, origin, yawRad, new Vector3(0f, bodyH * 0.5f, 0f), new Vector3(w, bodyH, d));
            // Contrasting ground-floor stone plinth & corner accent bands
            AddBox(trimBucket, origin, yawRad, new Vector3(0f, floorH * 0.45f, 0f), new Vector3(w + 0.18f, floorH * 0.9f, d + 0.18f));

            // Recessed dark windows + PROTRUDING CONCRETE BALCONIES with dark iron railings on every upper floor!
            int baysX = Mathf.Max(2, Mathf.RoundToInt(w / 4.2f));
            for (int fl = 0; fl < floors; fl++)
            {
                float fy = fl * floorH;
                for (int b = 0; b < baysX; b++)
                {
                    float bx = Mathf.Lerp(-w * 0.38f, w * 0.38f, baysX == 1 ? 0.5f : (float)b / (baysX - 1));
                    float winW = Mathf.Min(2.1f, (w / baysX) * 0.56f);
                    bool lit = (fl > 0 && rng.Next(5) == 0);
                    Bucket wBkt = lit ? glassGlow : glassDark;

                    // Front (-Z) and Back (+Z) recessed windows + sills
                    AddBox(wBkt, origin, yawRad, new Vector3(bx, fy + floorH * 0.55f, -d * 0.5f - 0.04f), new Vector3(winW, 1.45f, 0.14f));
                    AddBox(wBkt, origin, yawRad, new Vector3(bx, fy + floorH * 0.55f, +d * 0.5f + 0.04f), new Vector3(winW, 1.45f, 0.14f));
                    AddBox(concrete, origin, yawRad, new Vector3(bx, fy + floorH * 0.30f, -d * 0.5f - 0.10f), new Vector3(winW + 0.24f, 0.16f, 0.24f));

                    // Protruding residential balconies on alternating bays (floors >= 1)
                    if (fl >= 1 && (b % 2 == 0 || baysX <= 2))
                    {
                        float balW = winW + 0.75f;
                        // Concrete balcony slab
                        AddBox(concrete, origin, yawRad, new Vector3(bx, fy + 0.12f, -d * 0.5f - 0.65f), new Vector3(balW, 0.24f, 1.30f));
                        // Half-wall / iron railing balustrade
                        AddBox(trimBucket, origin, yawRad, new Vector3(bx, fy + 0.58f, -d * 0.5f - 1.22f), new Vector3(balW, 0.72f, 0.16f));
                        AddBox(darkMetal, origin, yawRad, new Vector3(bx, fy + 1.05f, -d * 0.5f - 1.22f), new Vector3(balW, 0.08f, 0.08f));
                        AddBox(concrete, origin, yawRad, new Vector3(bx - balW * 0.5f + 0.08f, fy + 0.58f, -d * 0.5f - 0.65f), new Vector3(0.16f, 0.75f, 1.22f));
                        AddBox(concrete, origin, yawRad, new Vector3(bx + balW * 0.5f - 0.08f, fy + 0.58f, -d * 0.5f - 0.65f), new Vector3(0.16f, 0.75f, 1.22f));
                    }
                }
                // Side windows (-X / +X)
                AddBox(glassDark, origin, yawRad, new Vector3(-w * 0.5f - 0.04f, fy + floorH * 0.55f, 0f), new Vector3(0.14f, 1.35f, d * 0.42f));
                AddBox(glassDark, origin, yawRad, new Vector3(+w * 0.5f + 0.04f, fy + floorH * 0.55f, 0f), new Vector3(0.14f, 1.35f, d * 0.42f));
            }

            // Roof: Either hipped red clay-tile / mabati roof OR Kenyan flat roof parapet + stairwell + BLACK KENTANK WATER TANKS!
            bool pitchedRoof = rng.Next(2) == 0;
            if (pitchedRoof)
            {
                Bucket rBkt = rng.Next(3) == 0 ? roofMabati : roofTileRed;
                AddBox(concrete, origin, yawRad, new Vector3(0f, bodyH + 0.18f, 0f), new Vector3(w + 0.7f, 0.36f, d + 0.7f));
                AddPitchedRoof(rBkt, origin, yawRad, new Vector3(0f, bodyH + 0.36f, 0f), w + 1.1f, d + 1.1f, 2.75f, hipped: true);
            }
            else
            {
                // Parapet rim + concrete stairwell penthouse
                AddBox(concrete, origin, yawRad, new Vector3(0f, bodyH + 0.55f, 0f), new Vector3(w + 0.35f, 1.1f, d + 0.35f));
                AddBox(wallBucket, origin, yawRad, new Vector3(-w * 0.25f, bodyH + 2.1f, d * 0.18f), new Vector3(3.4f, 2.6f, 3.2f));
                // ICONIC KENYAN BLACK CYLINDRICAL ROOFTOP WATER TANKS (Kentank / Roto)!
                int tankCount = 2 + rng.Next(3);
                for (int t = 0; t < tankCount; t++)
                {
                    float tx = -w * 0.22f + t * 1.95f;
                    float tz = -d * 0.15f;
                    AddBox(concrete, origin, yawRad, new Vector3(tx, bodyH + 1.25f, tz), new Vector3(1.5f, 0.4f, 1.5f));
                    AddCylinder(darkMetal, origin, yawRad, new Vector3(tx, bodyH + 1.45f, tz), 0.72f, 1.75f, 8, true);
                }
            }
        }

        // =====================================================================
        // 3. REAL NAIROBI SUBURBAN MAISONETTES & GATED VILLAS
        //    (Karen, Runda, Muthaiga, Lavington, Gigiri, Langata, Milimani, Elgon View!)
        // =====================================================================
        public void AddNairobiSuburbanMaisonette(Vector3 origin, float yawRad, float w, float d, System.Random rng)
        {
            float yardW = w + 7.5f;
            float yardD = d + 7.5f;
            float h1 = 3.1f;
            float h2 = 2.9f;
            float totalH = h1 + h2;

            // Stone compound wall + driveway gate
            float hw = yardW * 0.5f, hd = yardD * 0.5f;
            AddBox(concrete, origin, yawRad, new Vector3(-hw, 1.0f, 0f), new Vector3(0.32f, 2.0f, yardD));
            AddBox(concrete, origin, yawRad, new Vector3(+hw, 1.0f, 0f), new Vector3(0.32f, 2.0f, yardD));
            AddBox(concrete, origin, yawRad, new Vector3(0f, 1.0f, +hd), new Vector3(yardW, 2.0f, 0.32f));
            float segW = Mathf.Max(1.0f, hw - 2.0f);
            AddBox(concrete, origin, yawRad, new Vector3(-2.0f - segW * 0.5f, 1.0f, -hd), new Vector3(segW, 2.0f, 0.32f));
            AddBox(concrete, origin, yawRad, new Vector3(+2.0f + segW * 0.5f, 1.0f, -hd), new Vector3(segW, 2.0f, 0.32f));
            AddBox(darkMetal, origin, yawRad, new Vector3(0f, 0.95f, -hd), new Vector3(3.8f, 1.9f, 0.10f));
            // Cabro driveway apron
            AddBox(concrete, origin, yawRad, new Vector3(0f, 0.08f, -hd * 0.45f), new Vector3(4.2f, 0.16f, hd * 1.1f));

            // Two-story maisonette body
            Bucket wall = rng.Next(2) == 0 ? plasterCream : plasterWarm;
            AddBox(wall, origin, yawRad, new Vector3(0f, totalH * 0.5f, 0.5f), new Vector3(w, totalH, d));
            // Natural stone lower plinth
            AddBox(concrete, origin, yawRad, new Vector3(0f, 0.55f, 0.5f), new Vector3(w + 0.22f, 1.1f, d + 0.22f));

            // Pillared front entrance veranda / porch + upper master balcony
            AddBox(concrete, origin, yawRad, new Vector3(0f, 0.22f, -d * 0.5f - 0.65f), new Vector3(w * 0.56f, 0.44f, 2.2f));
            AddBox(concrete, origin, yawRad, new Vector3(0f, h1, -d * 0.5f - 0.65f), new Vector3(w * 0.58f, 0.28f, 2.2f));
            AddBox(plasterCream, origin, yawRad, new Vector3(-w * 0.25f, h1 * 0.5f, -d * 0.5f - 1.55f), new Vector3(0.36f, h1, 0.36f));
            AddBox(plasterCream, origin, yawRad, new Vector3(+w * 0.25f, h1 * 0.5f, -d * 0.5f - 1.55f), new Vector3(0.36f, h1, 0.36f));
            AddBox(darkMetal, origin, yawRad, new Vector3(0f, h1 + 0.55f, -d * 0.5f - 1.65f), new Vector3(w * 0.56f, 0.85f, 0.10f));

            // Recessed dark windows + warm glowing downstairs window on ALL 4 SIDES!
            for (int sx = -1; sx <= 1; sx += 2)
            {
                AddBox(glassDark, origin, yawRad, new Vector3(sx * w * 0.32f, 1.85f, -d * 0.5f + 0.45f), new Vector3(1.8f, 1.4f, 0.16f));
                AddBox(glassDark, origin, yawRad, new Vector3(sx * w * 0.30f, h1 + 1.65f, -d * 0.5f + 0.45f), new Vector3(1.7f, 1.3f, 0.16f));
                AddBox(glassDark, origin, yawRad, new Vector3(sx * w * 0.28f, 1.85f, +d * 0.5f + 0.54f), new Vector3(1.7f, 1.35f, 0.16f));
                AddBox(glassDark, origin, yawRad, new Vector3(sx * w * 0.28f, h1 + 1.65f, +d * 0.5f + 0.54f), new Vector3(1.7f, 1.30f, 0.16f));
            }
            for (int sz = -1; sz <= 1; sz += 2)
            {
                AddBox(glassDark, origin, yawRad, new Vector3(-w * 0.5f - 0.04f, 1.85f, 0.5f + sz * d * 0.24f), new Vector3(0.16f, 1.35f, 1.7f));
                AddBox(glassDark, origin, yawRad, new Vector3(-w * 0.5f - 0.04f, h1 + 1.65f, 0.5f + sz * d * 0.24f), new Vector3(0.16f, 1.30f, 1.7f));
                AddBox(glassDark, origin, yawRad, new Vector3(+w * 0.5f + 0.04f, 1.85f, 0.5f + sz * d * 0.24f), new Vector3(0.16f, 1.35f, 1.7f));
                AddBox(glassDark, origin, yawRad, new Vector3(+w * 0.5f + 0.04f, h1 + 1.65f, 0.5f + sz * d * 0.24f), new Vector3(0.16f, 1.30f, 1.7f));
            }
            AddBox(glassGlow, origin, yawRad, new Vector3(0f, 1.75f, -d * 0.5f + 0.45f), new Vector3(1.4f, 2.1f, 0.16f));
            // Horizontal mid-floor concrete belt band wrapping all 4 walls
            AddBox(concrete, origin, yawRad, new Vector3(0f, h1, 0.5f), new Vector3(w + 0.26f, 0.28f, d + 0.26f));

            // Steep Hipped Kenyan Clay-Tile (or green mabati) Roof + Chimney (grounded cleanly into roof!)
            Bucket roof = rng.Next(4) == 0 ? roofMabati : roofTileRed;
            AddPitchedRoof(roof, origin, yawRad, new Vector3(0f, totalH, 0.5f), w + 1.4f, d + 1.4f, 3.0f, hipped: true);
            AddBox(plasterTerra, origin, yawRad, new Vector3(w * 0.22f, totalH + 2.0f, 0.5f), new Vector3(0.82f, 2.8f, 0.82f));
            // Elevated rear Kentank water tank on steel tower stand!
            AddBox(steelPole, origin, yawRad, new Vector3(w * 0.45f, 1.8f, d * 0.5f + 1.4f), new Vector3(1.2f, 3.6f, 1.2f));
            AddCylinder(darkMetal, origin, yawRad, new Vector3(w * 0.45f, 3.6f, d * 0.5f + 1.4f), 0.70f, 1.65f, 8, true);
        }

        // =====================================================================
        // 4. DENSE KENYAN COMMERCIAL-RESIDENTIAL MIXED-USE BLOCKS
        //    (Eastleigh, River Rd, Gikomba, Kariokor, Kawangware, County Town Centers)
        // =====================================================================
        public void AddKenyanCommercialMixedUse(Vector3 origin, float yawRad, float w, float d, int floors, System.Random rng)
        {
            float floorH = 3.15f;
            float totalH = floors * floorH;
            AddBox(concrete, origin, yawRad, new Vector3(0f, 0.12f, 0f), new Vector3(w + 2.2f, 0.24f, d + 2.2f));

            int pal = rng.Next(3);
            Bucket wall = pal == 0 ? plasterWarm : (pal == 1 ? plasterCream : plasterTerra);
            AddBox(wall, origin, yawRad, new Vector3(0f, totalH * 0.5f, 0f), new Vector3(w, totalH, d));

            // Ground-floor recessed Kenyan shopfront arcade + vibrant colorful shop awnings!
            AddBox(glassDark, origin, yawRad, new Vector3(0f, 1.65f, -d * 0.5f + 0.15f), new Vector3(w - 1.1f, 2.8f, 0.4f));
            Bucket awn = rng.Next(3) == 0 ? sigRed : (rng.Next(2) == 0 ? canopyAccent : accentYellow);
            AddBox(awn, origin, yawRad, new Vector3(0f, 3.25f, -d * 0.5f - 0.72f), new Vector3(w + 0.3f, 0.48f, 1.55f));

            // Upper continuous veranda balcony slabs + dark window bays on front & sides!
            int bays = Mathf.Max(2, Mathf.RoundToInt(w / 3.4f));
            for (int fl = 1; fl < floors; fl++)
            {
                float fy = fl * floorH;
                AddBox(concrete, origin, yawRad, new Vector3(0f, fy + 0.12f, -d * 0.5f - 0.48f), new Vector3(w + 0.2f, 0.22f, 1.05f));
                AddBox(darkMetal, origin, yawRad, new Vector3(0f, fy + 0.65f, -d * 0.5f - 0.94f), new Vector3(w, 0.80f, 0.08f));
                for (int b = 0; b < bays; b++)
                {
                    float bx = Mathf.Lerp(-w * 0.36f, w * 0.36f, bays == 1 ? 0.5f : (float)b / (bays - 1));
                    AddBox(rng.Next(5) == 0 ? glassGlow : glassDark, origin, yawRad,
                        new Vector3(bx, fy + floorH * 0.55f, -d * 0.5f - 0.02f), new Vector3(1.45f, 1.45f, 0.14f));
                    AddBox(glassDark, origin, yawRad,
                        new Vector3(bx, fy + floorH * 0.55f, +d * 0.5f + 0.04f), new Vector3(1.45f, 1.45f, 0.14f));
                }
                AddBox(glassDark, origin, yawRad, new Vector3(-w * 0.5f - 0.04f, fy + floorH * 0.55f, 0f), new Vector3(0.14f, 1.4f, d * 0.42f));
                AddBox(glassDark, origin, yawRad, new Vector3(+w * 0.5f + 0.04f, fy + floorH * 0.55f, 0f), new Vector3(0.14f, 1.4f, d * 0.42f));
            }
            // Roof parapet + rooftop Kentank water tanks
            AddBox(concrete, origin, yawRad, new Vector3(0f, totalH + 0.45f, 0f), new Vector3(w + 0.3f, 0.9f, d + 0.3f));
            AddCylinder(darkMetal, origin, yawRad, new Vector3(-w * 0.2f, totalH + 0.9f, 0f), 0.70f, 1.6f, 8, true);
            AddCylinder(darkMetal, origin, yawRad, new Vector3(+w * 0.2f, totalH + 0.9f, 0f), 0.70f, 1.6f, 8, true);
        }

        // =====================================================================
        // 5. KENYAN INDUSTRIAL AREA & CHANGAMWE WAREHOUSES / GO-DOWNS
        // =====================================================================
        public void AddKenyanIndustrialWarehouse(Vector3 origin, float yawRad, float w, float d, System.Random rng)
        {
            float wallH = 6.8f;
            AddBox(concrete, origin, yawRad, new Vector3(0f, 0.12f, 0f), new Vector3(w + 5.0f, 0.24f, d + 5.0f));
            // Lower concrete masonry dado + upper corrugated steel cladding
            AddBox(concrete, origin, yawRad, new Vector3(0f, 1.8f, 0f), new Vector3(w, 3.6f, d));
            Bucket clad = rng.Next(2) == 0 ? roofMabati : plasterCream;
            AddBox(clad, origin, yawRad, new Vector3(0f, 5.2f, 0f), new Vector3(w - 0.1f, 3.2f, d - 0.1f));
            // Gabled industrial roof
            AddPitchedRoof(roofMabati, origin, yawRad, new Vector3(0f, wallH, 0f), w + 0.8f, d + 0.8f, 3.2f, hipped: false);
            // 2 tall dark steel roller shutter loading bay doors
            AddBox(darkMetal, origin, yawRad, new Vector3(-w * 0.24f, 2.2f, -d * 0.5f - 0.08f), new Vector3(4.2f, 4.4f, 0.18f));
            AddBox(darkMetal, origin, yawRad, new Vector3(+w * 0.24f, 2.2f, -d * 0.5f - 0.08f), new Vector3(4.2f, 4.4f, 0.18f));
            // Side administrative office wing
            AddBox(plasterWarm, origin, yawRad, new Vector3(w * 0.5f + 2.4f, 2.4f, -d * 0.25f), new Vector3(4.8f, 4.8f, 6.2f));
            AddBox(glassBlue, origin, yawRad, new Vector3(w * 0.5f + 2.4f, 2.8f, -d * 0.25f - 3.12f), new Vector3(3.4f, 1.6f, 0.12f));
        }

        // =====================================================================
        // 6. COASTAL MOMBASA / MALINDI / LAMU SWAHILI ARCHITECTURE
        // =====================================================================
        public void AddSwahiliCoastalBuilding(Vector3 origin, float yawRad, float w, float d, int floors, System.Random rng)
        {
            float floorH = 3.35f;
            float totalH = floors * floorH;
            AddBox(concrete, origin, yawRad, new Vector3(0f, 0.12f, 0f), new Vector3(w + 2.4f, 0.24f, d + 2.4f));
            Bucket body = rng.Next(2) == 0 ? coralStone : plasterCream;
            AddBox(body, origin, yawRad, new Vector3(0f, totalH * 0.5f, 0f), new Vector3(w, totalH, d));

            // Ground-floor shaded Swahili colonnade
            AddBox(glassDark, origin, yawRad, new Vector3(0f, 1.7f, -d * 0.5f + 0.22f), new Vector3(w - 1.4f, 2.9f, 0.45f));
            int cols = Mathf.Max(3, Mathf.RoundToInt(w / 3.2f));
            for (int i = 0; i < cols; i++)
            {
                float px = Mathf.Lerp(-w * 0.45f, w * 0.45f, (float)i / (cols - 1));
                AddBox(coralStone, origin, yawRad, new Vector3(px, 1.75f, -d * 0.5f - 0.35f), new Vector3(0.55f, 3.5f, 0.55f));
            }
            // Iconic Mombasa dark carved-timber cantilevered upper balconies & shuttered windows on ALL 4 SIDES!
            int baysX = Mathf.Max(2, Mathf.RoundToInt(w / 3.4f));
            for (int fl = 1; fl < floors; fl++)
            {
                float fy = fl * floorH;
                AddBox(plasterTerra, origin, yawRad, new Vector3(0f, fy + 0.52f, -d * 0.5f - 0.68f), new Vector3(w * 0.90f, 1.05f, 1.30f));
                AddBox(darkMetal, origin, yawRad, new Vector3(0f, fy + 1.15f, -d * 0.5f - 1.28f), new Vector3(w * 0.90f, 0.14f, 0.14f));
                AddBox(concrete, origin, yawRad, new Vector3(0f, fy, 0f), new Vector3(w + 0.25f, 0.24f, d + 0.25f));
                for (int b = 0; b < baysX; b++)
                {
                    float bx = Mathf.Lerp(-w * 0.34f, w * 0.34f, baysX == 1 ? 0.5f : (float)b / (baysX - 1));
                    AddBox(darkMetal, origin, yawRad, new Vector3(bx, fy + 1.85f, -d * 0.5f - 0.06f), new Vector3(1.45f, 1.65f, 0.14f));
                    AddBox(darkMetal, origin, yawRad, new Vector3(bx, fy + 1.85f, +d * 0.5f + 0.06f), new Vector3(1.45f, 1.65f, 0.14f));
                }
                AddBox(darkMetal, origin, yawRad, new Vector3(-w * 0.5f - 0.06f, fy + 1.85f, -d * 0.22f), new Vector3(0.14f, 1.6f, 1.5f));
                AddBox(darkMetal, origin, yawRad, new Vector3(-w * 0.5f - 0.06f, fy + 1.85f, +d * 0.22f), new Vector3(0.14f, 1.6f, 1.5f));
                AddBox(darkMetal, origin, yawRad, new Vector3(+w * 0.5f + 0.06f, fy + 1.85f, -d * 0.22f), new Vector3(0.14f, 1.6f, 1.5f));
                AddBox(darkMetal, origin, yawRad, new Vector3(+w * 0.5f + 0.06f, fy + 1.85f, +d * 0.22f), new Vector3(0.14f, 1.6f, 1.5f));
            }
            // Side ground-floor shuttered windows
            AddBox(darkMetal, origin, yawRad, new Vector3(-w * 0.5f - 0.06f, 1.8f, 0f), new Vector3(0.14f, 1.8f, d * 0.45f));
            AddBox(darkMetal, origin, yawRad, new Vector3(+w * 0.5f + 0.06f, 1.8f, 0f), new Vector3(0.14f, 1.8f, d * 0.45f));
            // Stepped whitewashed Swahili rooftop parapet (or clay tile roof on coastal villas)
            if (floors <= 2 && rng.Next(2) == 0)
                AddPitchedRoof(roofTileRed, origin, yawRad, new Vector3(0f, totalH, 0f), w + 1.0f, d + 1.0f, 2.4f, hipped: true);
            else
                AddBox(plasterCream, origin, yawRad, new Vector3(0f, totalH + 0.65f, 0f), new Vector3(w + 0.4f, 1.3f, d + 0.4f));
        }

        // =====================================================================
        // 7. BATCHED KENYAN STREETLIGHTS, TRAFFIC SIGNALS & CITY DECORATIONS
        // =====================================================================
        public void AddBoulevardStreetLight(Vector3 origin, float yawRad, bool doubleArm, bool elevated)
        {
            float poleH = elevated ? 8.8f : 9.4f;
            // Concrete plinth base (ground only)
            if (!elevated)
                AddBox(concrete, origin, yawRad, new Vector3(0f, 0.32f, 0f), new Vector3(0.52f, 0.64f, 0.52f));
            // Galvanized tapered steel mast
            AddCylinder(steelPole, origin, yawRad, new Vector3(0f, 0f, 0f), 0.13f, poleH, 6, false);

            if (doubleArm)
            {
                // Iconic Nairobi Uhuru Hwy / Mombasa Rd / Kenyatta Ave Double-Arm Median Cobra-Head LED Streetlight!
                AddBox(steelPole, origin, yawRad, new Vector3(-1.35f, poleH - 0.15f, 0f), new Vector3(2.7f, 0.14f, 0.14f));
                AddBox(steelPole, origin, yawRad, new Vector3(+1.35f, poleH - 0.15f, 0f), new Vector3(2.7f, 0.14f, 0.14f));
                AddBox(darkMetal, origin, yawRad, new Vector3(-2.55f, poleH - 0.10f, 0f), new Vector3(0.95f, 0.18f, 0.38f));
                AddBox(darkMetal, origin, yawRad, new Vector3(+2.55f, poleH - 0.10f, 0f), new Vector3(0.95f, 0.18f, 0.38f));
                AddBox(lampGlow, origin, yawRad, new Vector3(-2.55f, poleH - 0.24f, 0f), new Vector3(0.82f, 0.10f, 0.30f));
                AddBox(lampGlow, origin, yawRad, new Vector3(+2.55f, poleH - 0.24f, 0f), new Vector3(0.82f, 0.10f, 0.30f));
                // Decorative Kenyan green-and-gold city streetlamp banner!
                AddBox(canopyAccent, origin, yawRad, new Vector3(0f, 5.2f, 0.45f), new Vector3(0.10f, 1.55f, 0.72f));
            }
            else
            {
                // Single curved outreach arm reaching out over the left lane (-X in local coords)
                AddBox(steelPole, origin, yawRad, new Vector3(-1.30f, poleH - 0.12f, 0f), new Vector3(2.65f, 0.14f, 0.14f));
                AddBox(darkMetal, origin, yawRad, new Vector3(-2.45f, poleH - 0.08f, 0f), new Vector3(0.92f, 0.18f, 0.36f));
                AddBox(lampGlow, origin, yawRad, new Vector3(-2.45f, poleH - 0.22f, 0f), new Vector3(0.78f, 0.10f, 0.28f));
            }
        }

        public void AddLowClearanceUnderpassLight(Vector3 origin, float yawRad)
        {
            // Compact 4.5 m urban underpass lamp (stays cleanly 2.7 m below the 8.2 m Nairobi Expressway soffit!)
            AddBox(concrete, origin, yawRad, new Vector3(0f, 0.24f, 0f), new Vector3(0.42f, 0.48f, 0.42f));
            AddCylinder(steelPole, origin, yawRad, Vector3.zero, 0.10f, 4.5f, 6, false);
            AddBox(steelPole, origin, yawRad, new Vector3(-0.75f, 4.42f, 0f), new Vector3(1.55f, 0.11f, 0.11f));
            AddBox(darkMetal, origin, yawRad, new Vector3(-1.42f, 4.44f, 0f), new Vector3(0.68f, 0.14f, 0.28f));
            AddBox(lampGlow, origin, yawRad, new Vector3(-1.42f, 4.33f, 0f), new Vector3(0.56f, 0.08f, 0.22f));
        }

        public void AddTrafficSignalMast(Vector3 origin, float yawRad, bool greenActive)
        {
            // Galvanized steel cantilever mast on intersection corner
            AddBox(concrete, origin, yawRad, new Vector3(0f, 0.25f, 0f), new Vector3(0.60f, 0.50f, 0.60f));
            AddCylinder(steelPole, origin, yawRad, new Vector3(0f, 0f, 0f), 0.15f, 6.6f, 6, false);
            AddBox(steelPole, origin, yawRad, new Vector3(-2.75f, 6.25f, 0f), new Vector3(5.6f, 0.18f, 0.18f));

            // 2 Overhead 3-Lens Traffic Signal Heads + 1 Post-Mounted Side Signal Head
            float[] xPos = { -2.2f, -4.6f };
            for (int i = 0; i < xPos.Length; i++)
            {
                float sx = xPos[i];
                AddBox(darkMetal, origin, yawRad, new Vector3(sx, 5.55f, 0f), new Vector3(0.46f, 1.32f, 0.38f));
                AddBox(greenActive ? darkMetal : sigRed, origin, yawRad, new Vector3(sx, 5.95f, -0.21f), new Vector3(0.28f, 0.28f, 0.08f));
                AddBox(sigAmber, origin, yawRad, new Vector3(sx, 5.55f, -0.21f), new Vector3(0.24f, 0.24f, 0.06f));
                AddBox(greenActive ? sigGreen : darkMetal, origin, yawRad, new Vector3(sx, 5.15f, -0.21f), new Vector3(0.28f, 0.28f, 0.08f));
            }
            // Side post signal head for drivers stopped right at the stop bar
            AddBox(darkMetal, origin, yawRad, new Vector3(0f, 3.25f, -0.22f), new Vector3(0.42f, 1.15f, 0.34f));
            AddBox(greenActive ? darkMetal : sigRed, origin, yawRad, new Vector3(0f, 3.58f, -0.41f), new Vector3(0.25f, 0.25f, 0.06f));
            AddBox(greenActive ? sigGreen : darkMetal, origin, yawRad, new Vector3(0f, 2.92f, -0.41f), new Vector3(0.25f, 0.25f, 0.06f));
        }

        public void AddKenyanPedestrianGuardrail(Vector3 origin, float yawRad, float length)
        {
            // Iconic Nairobi CBD black-and-yellow striped tubular pedestrian guardrail!
            int segs = Mathf.Max(2, Mathf.RoundToInt(length / 2.2f));
            float step = length / segs;
            for (int i = 0; i <= segs; i++)
            {
                float lz = -length * 0.5f + i * step;
                AddBox(darkMetal, origin, yawRad, new Vector3(0f, 0.52f, lz), new Vector3(0.09f, 1.04f, 0.09f));
                if (i < segs)
                {
                    Bucket railCol = (i % 2 == 0) ? accentYellow : darkMetal;
                    AddBox(railCol, origin, yawRad, new Vector3(0f, 0.96f, lz + step * 0.5f), new Vector3(0.09f, 0.11f, step));
                    AddBox(darkMetal, origin, yawRad, new Vector3(0f, 0.52f, lz + step * 0.5f), new Vector3(0.07f, 0.08f, step));
                }
            }
        }

        public void AddConcreteTreePlanter(Vector3 origin, float yawRad)
        {
            AddBox(concrete, origin, yawRad, new Vector3(0f, 0.26f, 0f), new Vector3(2.2f, 0.52f, 2.2f));
            AddBox(plasterTerra, origin, yawRad, new Vector3(0f, 0.54f, 0f), new Vector3(1.8f, 0.08f, 1.8f));
        }

        public void AddMatatuBusShelter(Vector3 origin, float yawRad)
        {
            // Nairobi County blue/green arched matatu & city bus stop shelter + bench!
            AddBox(concrete, origin, yawRad, new Vector3(0f, 0.10f, 0f), new Vector3(2.8f, 0.20f, 6.4f));
            AddBox(steelPole, origin, yawRad, new Vector3(1.0f, 1.45f, -2.7f), new Vector3(0.14f, 2.7f, 0.14f));
            AddBox(steelPole, origin, yawRad, new Vector3(1.0f, 1.45f, +2.7f), new Vector3(0.14f, 2.7f, 0.14f));
            AddBox(steelPole, origin, yawRad, new Vector3(1.0f, 1.45f,  0.0f), new Vector3(0.14f, 2.7f, 0.14f));
            // Glass wind-screen back panel + bench
            AddBox(glassBlue, origin, yawRad, new Vector3(1.05f, 1.35f, 0f), new Vector3(0.08f, 2.1f, 5.2f));
            AddBox(canopyAccent, origin, yawRad, new Vector3(0.05f, 2.85f, 0f), new Vector3(2.45f, 0.22f, 6.2f));
            AddBox(darkMetal, origin, yawRad, new Vector3(0.55f, 0.58f, 0f), new Vector3(0.55f, 0.10f, 4.4f));
        }

        public void AddKenyanFlagPole(Vector3 origin, float yawRad)
        {
            AddBox(concrete, origin, yawRad, new Vector3(0f, 0.30f, 0f), new Vector3(0.95f, 0.60f, 0.95f));
            AddCylinder(steelPole, origin, yawRad, new Vector3(0f, 0.6f, 0f), 0.08f, 9.8f, 6, true);
            // Kenyan National Flag (Black / Red / Green horizontal bands!)
            AddBox(darkMetal, origin, yawRad, new Vector3(1.25f, 9.85f, 0f), new Vector3(2.35f, 0.45f, 0.06f));
            AddBox(sigRed, origin, yawRad, new Vector3(1.25f, 9.35f, 0f), new Vector3(2.35f, 0.48f, 0.06f));
            AddBox(sigGreen, origin, yawRad, new Vector3(1.25f, 8.85f, 0f), new Vector3(2.35f, 0.45f, 0.06f));
        }

        public void AddSidewalkBenchAndBollards(Vector3 origin, float yawRad)
        {
            AddBox(concrete, origin, yawRad, new Vector3(0f, 0.28f, -0.75f), new Vector3(0.45f, 0.45f, 0.14f));
            AddBox(concrete, origin, yawRad, new Vector3(0f, 0.28f, +0.75f), new Vector3(0.45f, 0.45f, 0.14f));
            AddBox(plasterTerra, origin, yawRad, new Vector3(0f, 0.52f, 0f), new Vector3(0.52f, 0.09f, 1.9f));
            AddBox(plasterTerra, origin, yawRad, new Vector3(0.22f, 0.85f, 0f), new Vector3(0.08f, 0.42f, 1.9f));
            // Sidewalk bollards with yellow reflective ring
            for (int b = -1; b <= 1; b += 2)
            {
                AddCylinder(darkMetal, origin, yawRad, new Vector3(-0.75f, 0f, b * 2.2f), 0.11f, 0.88f, 6, true);
                AddCylinder(accentYellow, origin, yawRad, new Vector3(-0.75f, 0.64f, b * 2.2f), 0.12f, 0.14f, 6, false);
            }
        }

        public void AddKplcPowerPole(Vector3 origin, float yawRad)
        {
            // Classic Kenyan creosote-brown wooden KPLC utility pole + steel crossarm!
            AddCylinder(plasterTerra, origin, yawRad, new Vector3(0f, 0f, 0f), 0.16f, 9.5f, 6, true);
            AddBox(steelPole, origin, yawRad, new Vector3(0f, 8.9f, 0f), new Vector3(2.3f, 0.14f, 0.14f));
            AddBox(plasterCream, origin, yawRad, new Vector3(-0.95f, 9.10f, 0f), new Vector3(0.14f, 0.28f, 0.14f));
            AddBox(plasterCream, origin, yawRad, new Vector3( 0.00f, 9.10f, 0f), new Vector3(0.14f, 0.28f, 0.14f));
            AddBox(plasterCream, origin, yawRad, new Vector3(+0.95f, 9.10f, 0f), new Vector3(0.14f, 0.28f, 0.14f));
        }

        public void EmitAllMeshes(Transform tileRoot, string tileSuffix, KenyaRealWorldAssetBank assets, List<Mesh> ownedMeshes, Material fallback)
        {
            EmitOne(tileRoot, "Arch_Concrete_" + tileSuffix, concrete, assets?.matStationConcrete ?? fallback, ownedMeshes, withCollider: true);
            EmitOne(tileRoot, "Arch_GlassBlue_" + tileSuffix, glassBlue, assets?.matSkyscraperGlass ?? fallback, ownedMeshes, withCollider: false);
            EmitOne(tileRoot, "Arch_GlassDark_" + tileSuffix, glassDark, assets?.matDarkGlassTower ?? fallback, ownedMeshes, withCollider: false);
            EmitOne(tileRoot, "Arch_GlassGlow_" + tileSuffix, glassGlow, assets?.matGlassEmissive ?? fallback, ownedMeshes, withCollider: false);
            EmitOne(tileRoot, "Arch_PlasterCream_" + tileSuffix, plasterCream, assets?.matPlasterCream ?? fallback, ownedMeshes, withCollider: true);
            EmitOne(tileRoot, "Arch_PlasterWarm_" + tileSuffix, plasterWarm, assets?.matPlasterWarm ?? fallback, ownedMeshes, withCollider: true);
            EmitOne(tileRoot, "Arch_PlasterTerra_" + tileSuffix, plasterTerra, assets?.matPlasterTerracotta ?? assets?.matPlasterWarm ?? fallback, ownedMeshes, withCollider: true);
            EmitOne(tileRoot, "Arch_CoralStone_" + tileSuffix, coralStone, assets?.matCoralStone ?? fallback, ownedMeshes, withCollider: true);
            EmitOne(tileRoot, "Arch_RoofTileRed_" + tileSuffix, roofTileRed, assets?.matRoofTileRed ?? assets?.matMabatiRoof ?? fallback, ownedMeshes, withCollider: false);
            EmitOne(tileRoot, "Arch_RoofMabati_" + tileSuffix, roofMabati, assets?.matMabatiBlueGreen ?? assets?.matMabatiRoof ?? fallback, ownedMeshes, withCollider: false);
            EmitOne(tileRoot, "Arch_DarkMetal_" + tileSuffix, darkMetal, assets?.matDarkMetalTrim ?? assets?.matSteel ?? fallback, ownedMeshes, withCollider: false);
            EmitOne(tileRoot, "Decor_SteelPoles_" + tileSuffix, steelPole, assets?.matSteel ?? fallback, ownedMeshes, withCollider: false);
            EmitOne(tileRoot, "Decor_CanopyAccent_" + tileSuffix, canopyAccent, assets?.matCanopyAccent ?? assets?.matSignGreen ?? fallback, ownedMeshes, withCollider: false);
            EmitOne(tileRoot, "Decor_YellowTrim_" + tileSuffix, accentYellow, assets?.matYellowLine ?? fallback, ownedMeshes, withCollider: false);
            EmitOne(tileRoot, "Decor_LampGlow_" + tileSuffix, lampGlow, assets?.matLampGlowWarm ?? assets?.matWhiteLine ?? fallback, ownedMeshes, withCollider: false);
            EmitOne(tileRoot, "Decor_SignalRed_" + tileSuffix, sigRed, assets?.matSignalRed ?? assets?.matCraneRed ?? fallback, ownedMeshes, withCollider: false);
            EmitOne(tileRoot, "Decor_SignalAmber_" + tileSuffix, sigAmber, assets?.matSignalAmber ?? assets?.matYellowLine ?? fallback, ownedMeshes, withCollider: false);
            EmitOne(tileRoot, "Decor_SignalGreen_" + tileSuffix, sigGreen, assets?.matSignalGreen ?? assets?.matSignGreen ?? fallback, ownedMeshes, withCollider: false);
        }

        private static void EmitOne(Transform parent, string name, Bucket bucket, Material mat, List<Mesh> ownedMeshes, bool withCollider)
        {
            Mesh mesh = bucket.ToMesh(name);
            if (mesh == null) return;
            ownedMeshes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (withCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }
}

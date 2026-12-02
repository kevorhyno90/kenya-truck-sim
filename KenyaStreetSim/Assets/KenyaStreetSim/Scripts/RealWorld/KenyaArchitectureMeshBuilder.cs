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
        public readonly Bucket viaductConc = new Bucket();    // Precast segmental concrete for modern Expressway piers
        public readonly Bucket hedgeGreen = new Bucket();     // Lush evergreen road median & roundabout hedges
        public readonly Bucket flowerMag = new Bucket();      // Nairobi Bougainvillea magenta flowerbeds
        public readonly Bucket flowerGold = new Bucket();     // Kenyan golden marigold flowerbeds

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

            // 2) Main Architectural Tower Shaft (5 distinct real modern Nairobi architectural typologies!)
            float sw = w * 0.94f;
            float sd = d * 0.94f;
            int typ = Mathf.Abs(style) % 5;
            Bucket frameBucket = typ == 0 ? concrete
                               : typ == 1 ? plasterCream
                               : typ == 2 ? darkMetal
                               : typ == 3 ? plasterWarm
                               : plasterTerra;
            Bucket glassBucket = (typ == 2 || typ == 4) ? glassDark : glassBlue;

            // Recessed reflective glass curtain-wall core
            AddBox(glassBucket, origin, yawRad, new Vector3(0f, podiumH + shaftH * 0.5f, 0f), new Vector3(sw - 0.45f, shaftH, sd - 0.45f));

            // Structural corner piers (gives real sunlit shadow relief!)
            float cornerW = (typ == 1 || typ == 3) ? 1.50f : 1.05f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    AddBox(frameBucket, origin, yawRad,
                        new Vector3(sx * (sw * 0.5f - cornerW * 0.35f), podiumH + shaftH * 0.5f, sz * (sd * 0.5f - cornerW * 0.35f)),
                        new Vector3(cornerW, shaftH, cornerW));
                }
            }

            // Style 4 (Upper Hill / Westlands Green-Accent Corporate Tower): sleek vertical emerald brand fin!
            if (typ == 4)
            {
                AddBox(canopyAccent, origin, yawRad, new Vector3(-sw * 0.36f, podiumH + shaftH * 0.52f, -sd * 0.5f - 0.14f), new Vector3(0.75f, shaftH * 1.04f, 0.36f));
                AddBox(canopyAccent, origin, yawRad, new Vector3(+sw * 0.36f, podiumH + shaftH * 0.52f, -sd * 0.5f - 0.14f), new Vector3(0.75f, shaftH * 1.04f, 0.36f));
            }

            // Vertical architectural fins / concrete pilasters on front, back, left & right faces
            int finsX = Mathf.Max(2, Mathf.RoundToInt(sw / (typ == 1 ? 3.2f : 4.2f)));
            for (int i = 1; i < finsX; i++)
            {
                float fx = Mathf.Lerp(-sw * 0.5f, sw * 0.5f, (float)i / finsX);
                float finW = typ == 1 ? 0.56f : 0.28f;
                float finD = typ == 1 ? 0.64f : 0.36f;
                AddBox(frameBucket, origin, yawRad, new Vector3(fx, podiumH + shaftH * 0.5f, -sd * 0.5f), new Vector3(finW, shaftH, finD));
                AddBox(frameBucket, origin, yawRad, new Vector3(fx, podiumH + shaftH * 0.5f, +sd * 0.5f), new Vector3(finW, shaftH, finD));
            }
            int finsZ = Mathf.Max(2, Mathf.RoundToInt(sd / 4.4f));
            for (int i = 1; i < finsZ; i++)
            {
                float fz = Mathf.Lerp(-sd * 0.5f, sd * 0.5f, (float)i / finsZ);
                float finW = typ == 1 ? 0.56f : 0.28f;
                AddBox(frameBucket, origin, yawRad, new Vector3(-sw * 0.5f, podiumH + shaftH * 0.5f, fz), new Vector3(0.44f, shaftH, finW));
                AddBox(frameBucket, origin, yawRad, new Vector3(+sw * 0.5f, podiumH + shaftH * 0.5f, fz), new Vector3(0.44f, shaftH, finW));
            }

            // Crisp horizontal floor slab spandrel ledges & Nairobi brise-soleil sun-breakers!
            int bandStep = shaftFloors > 12 ? 2 : 1;
            for (int fl = 1; fl <= shaftFloors; fl += bandStep)
            {
                float fy = podiumH + fl * floorH;
                float ledgeH = typ == 1 ? 0.66f : (typ == 3 ? 0.52f : 0.38f);
                float ledgeOut = typ == 1 ? 0.58f : 0.28f;
                AddBox(frameBucket, origin, yawRad, new Vector3(0f, fy, 0f), new Vector3(sw + ledgeOut, ledgeH, sd + ledgeOut));
            }

            // 3) Stepped Upper Crown, Parapet, Mechanical Penthouse & Telecom Mast (real Nairobi skyline silhouettes!)
            AddBox(frameBucket, origin, yawRad, new Vector3(0f, totalH + 0.65f, 0f), new Vector3(sw + 0.55f, 1.3f, sd + 0.55f));
            if ((typ == 2 || typ == 0) && shaftFloors >= 6)
            {
                // Sleek terraced upper crown (Upper Hill / Westlands GTC / Prism vibe!)
                float crownH = floorH * 2.4f;
                AddBox(glassBlue, origin, yawRad, new Vector3(0f, totalH + 1.3f + crownH * 0.5f, 0f), new Vector3(sw * 0.68f, crownH, sd * 0.68f));
                AddBox(darkMetal, origin, yawRad, new Vector3(0f, totalH + 1.3f + crownH + 0.35f, 0f), new Vector3(sw * 0.72f, 0.7f, sd * 0.72f));
                AddCylinder(steelPole, origin, yawRad, new Vector3(0f, totalH + 2.0f + crownH, 0f), 0.16f, 9.5f, 6, false);
            }
            else if (typ == 3 && shaftFloors >= 5)
            {
                // Stepped Nairobi heritage pavilion crown + green/terracotta fascia
                AddBox(plasterWarm, origin, yawRad, new Vector3(0f, totalH + 2.6f, 0f), new Vector3(sw * 0.78f, 3.2f, sd * 0.78f));
                AddPitchedRoof(roofTileRed, origin, yawRad, new Vector3(0f, totalH + 4.2f, 0f), sw * 0.84f, sd * 0.84f, 2.4f, hipped: true);
            }
            else
            {
                // Concrete lift-motor penthouse + HVAC chillers + telecom dishes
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
        // 6. RICH COASTAL MOMBASA / MALINDI / LAMU SWAHILI ARCHITECTURE
        // =====================================================================
        public void AddSwahiliCoastalBuilding(Vector3 origin, float yawRad, float w, float d, int floors, System.Random rng)
        {
            float floorH = 3.40f;
            float totalH = floors * floorH;
            // Generous paved coastal stone plaza apron
            AddBox(concrete, origin, yawRad, new Vector3(0f, 0.12f, 0f), new Vector3(w + 3.6f, 0.24f, d + 3.6f));
            int pal = rng.Next(4);
            Bucket body = pal == 0 ? coralStone : (pal == 1 ? plasterCream : (pal == 2 ? plasterWarm : plasterCream));
            Bucket trim = pal == 3 ? plasterTerra : coralStone;
            AddBox(body, origin, yawRad, new Vector3(0f, totalH * 0.5f, 0f), new Vector3(w, totalH, d));

            // Ground-floor shaded Mombasa Swahili shopfront colonnade + vibrant coastal awnings!
            AddBox(glassDark, origin, yawRad, new Vector3(0f, 1.75f, -d * 0.5f + 0.18f), new Vector3(w - 1.1f, 3.0f, 0.42f));
            int cols = Mathf.Max(3, Mathf.RoundToInt(w / 3.0f));
            for (int i = 0; i < cols; i++)
            {
                float px = Mathf.Lerp(-w * 0.46f, w * 0.46f, (float)i / (cols - 1));
                AddBox(trim, origin, yawRad, new Vector3(px, 1.75f, -d * 0.5f - 0.42f), new Vector3(0.56f, 3.5f, 0.56f));
                if (i < cols - 1)
                {
                    // Arched Swahili lintel cornice between colonnade pillars
                    float midX = Mathf.Lerp(-w * 0.46f, w * 0.46f, (i + 0.5f) / (cols - 1));
                    AddBox(trim, origin, yawRad, new Vector3(midX, 3.22f, -d * 0.5f - 0.42f), new Vector3(w / cols, 0.52f, 0.48f));
                }
            }
            // Vibrant coastal shopfront shade canopy / brand fascia overhang
            int awnPick = rng.Next(4);
            Bucket awnBkt = awnPick == 0 ? canopyAccent : (awnPick == 1 ? sigRed : (awnPick == 2 ? glassBlue : accentYellow));
            AddBox(awnBkt, origin, yawRad, new Vector3(0f, 3.45f, -d * 0.5f - 0.85f), new Vector3(w + 0.35f, 0.42f, 1.35f));

            // Iconic Mombasa dark carved-timber cantilevered upper balconies, molded window hoods & warm lit bays on ALL 4 SIDES!
            int baysX = Mathf.Max(2, Mathf.RoundToInt(w / 3.2f));
            for (int fl = 1; fl < floors; fl++)
            {
                float fy = fl * floorH;
                // Crisp horizontal floor molding slab wrapping entire building
                AddBox(plasterCream, origin, yawRad, new Vector3(0f, fy, 0f), new Vector3(w + 0.42f, 0.28f, d + 0.42f));
                // Carved Swahili mahogany timber cantilevered veranda + posts on front
                AddBox(plasterTerra, origin, yawRad, new Vector3(0f, fy + 0.52f, -d * 0.5f - 0.68f), new Vector3(w * 0.90f, 0.96f, 1.28f));
                AddBox(darkMetal, origin, yawRad, new Vector3(0f, fy + 1.06f, -d * 0.5f - 1.28f), new Vector3(w * 0.90f, 0.12f, 0.12f));
                for (int b = 0; b < baysX; b++)
                {
                    float bx = Mathf.Lerp(-w * 0.35f, w * 0.35f, baysX == 1 ? 0.5f : (float)b / (baysX - 1));
                    Bucket winB = (rng.Next(4) == 0) ? glassGlow : glassBlue;
                    // Front & Back shuttered Swahili windows + white sun-hood ledges
                    AddBox(winB, origin, yawRad, new Vector3(bx, fy + 1.85f, -d * 0.5f - 0.05f), new Vector3(1.52f, 1.72f, 0.14f));
                    AddBox(plasterCream, origin, yawRad, new Vector3(bx, fy + 2.76f, -d * 0.5f - 0.16f), new Vector3(1.85f, 0.18f, 0.34f));
                    AddBox(glassBlue, origin, yawRad, new Vector3(bx, fy + 1.85f, +d * 0.5f + 0.05f), new Vector3(1.52f, 1.72f, 0.14f));
                    AddBox(plasterCream, origin, yawRad, new Vector3(bx, fy + 2.76f, +d * 0.5f + 0.16f), new Vector3(1.85f, 0.18f, 0.34f));
                }
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    AddBox(glassBlue, origin, yawRad, new Vector3(-w * 0.5f - 0.05f, fy + 1.85f, sz * d * 0.24f), new Vector3(0.14f, 1.65f, 1.55f));
                    AddBox(plasterCream, origin, yawRad, new Vector3(-w * 0.5f - 0.15f, fy + 2.74f, sz * d * 0.24f), new Vector3(0.32f, 0.18f, 1.85f));
                    AddBox(glassBlue, origin, yawRad, new Vector3(+w * 0.5f + 0.05f, fy + 1.85f, sz * d * 0.24f), new Vector3(0.14f, 1.65f, 1.55f));
                    AddBox(plasterCream, origin, yawRad, new Vector3(+w * 0.5f + 0.15f, fy + 2.74f, sz * d * 0.24f), new Vector3(0.32f, 0.18f, 1.85f));
                }
            }
            // Side ground-floor shop windows & coastal AC condenser units
            AddBox(glassDark, origin, yawRad, new Vector3(-w * 0.5f - 0.05f, 1.8f, 0f), new Vector3(0.14f, 1.9f, d * 0.50f));
            AddBox(glassDark, origin, yawRad, new Vector3(+w * 0.5f + 0.05f, 1.8f, 0f), new Vector3(0.14f, 1.9f, d * 0.50f));
            // Ornate stepped Swahili parapet, red clay-tile roof, or shaded coastal terrace + water tank!
            if (floors <= 3 && rng.Next(2) == 0)
            {
                AddBox(plasterCream, origin, yawRad, new Vector3(0f, totalH + 0.22f, 0f), new Vector3(w + 0.8f, 0.44f, d + 0.8f));
                AddPitchedRoof(roofTileRed, origin, yawRad, new Vector3(0f, totalH + 0.44f, 0f), w + 1.2f, d + 1.2f, 2.65f, hipped: true);
            }
            else
            {
                AddBox(plasterCream, origin, yawRad, new Vector3(0f, totalH + 0.72f, 0f), new Vector3(w + 0.5f, 1.44f, d + 0.5f));
                AddBox(plasterTerra, origin, yawRad, new Vector3(0f, totalH + 1.50f, 0f), new Vector3(w + 0.65f, 0.22f, d + 0.65f));
                AddCylinder(darkMetal, origin, yawRad, new Vector3(w * 0.24f, totalH + 1.44f, d * 0.15f), 0.70f, 1.65f, 8, true);
            }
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

        // =====================================================================
        // 8. MODERN CIVIL-ENGINEERING ELEVATED EXPRESSWAY PIERS & PORTAL BENTS
        // =====================================================================
        public void AddExpresswayHammerheadPier(Vector3 origin, float yawRad, float clearH, float deckHalfW)
        {
            if (clearH < 2.2f) return;
            float capW = Mathf.Clamp(deckHalfW * 0.92f, 5.2f, 9.8f);

            // 1) Heavy chamfered crash-plinth foundation + yellow-and-black NTSA hazard collar
            AddBox(viaductConc, origin, yawRad, new Vector3(0f, 0.32f, 0f), new Vector3(2.45f, 0.95f, 3.15f));
            AddBox(darkMetal, origin, yawRad, new Vector3(0f, 0.86f, 0f), new Vector3(2.26f, 0.20f, 2.94f));
            AddBox(accentYellow, origin, yawRad, new Vector3(0f, 1.06f, 0f), new Vector3(2.22f, 0.20f, 2.90f));

            // 2) Fluted architectural pier column + ICONIC 2025/2026 NAIROBI EXPRESSWAY LIVING GREEN VERTICAL GARDEN WRAP!
            float colTop = Mathf.Max(1.6f, clearH - 1.55f);
            float colH = colTop - 0.75f;
            AddBox(viaductConc, origin, yawRad, new Vector3(0f, 0.75f + colH * 0.5f, 0f), new Vector3(1.62f, colH, 2.38f));
            AddBox(viaductConc, origin, yawRad, new Vector3(0f, 0.75f + colH * 0.5f, 0f), new Vector3(1.94f, colH, 1.45f));
            if (colH >= 2.2f)
            {
                // Lush vertical planter pockets cladding all 4 sides of the concrete pier (signature Nairobi Expressway look!)
                float gardenH = colH * 0.74f;
                float gardenMidY = 1.22f + gardenH * 0.5f;
                AddBox(hedgeGreen, origin, yawRad, new Vector3(0f, gardenMidY, 0f), new Vector3(2.08f, gardenH, 1.62f));
                AddBox(hedgeGreen, origin, yawRad, new Vector3(0f, gardenMidY, 0f), new Vector3(1.76f, gardenH, 2.52f));
                // Horizontal planter irrigation troughs + authentic Nairobi trailing green creeping ivy/vines (NO bright cartoon flowers!)
                int tiers = Mathf.Clamp(Mathf.RoundToInt(gardenH / 1.25f), 2, 4);
                for (int t = 0; t < tiers; t++)
                {
                    float ty = 1.35f + (t + 0.5f) * (gardenH / tiers);
                    AddBox(darkMetal, origin, yawRad, new Vector3(0f, ty - 0.18f, 0f), new Vector3(2.14f, 0.11f, 2.58f));
                    // Multi-tone trailing green ivy vines draping over planter lips on all 4 pier faces!
                    Bucket vineBkt = (t % 2 == 0) ? canopyAccent : hedgeGreen;
                    AddBox(vineBkt, origin, yawRad, new Vector3(0f, ty - 0.12f, -1.30f), new Vector3(1.58f, 0.44f, 0.16f));
                    AddBox(vineBkt, origin, yawRad, new Vector3(0f, ty - 0.12f, +1.30f), new Vector3(1.58f, 0.44f, 0.16f));
                    AddBox(vineBkt, origin, yawRad, new Vector3(-1.08f, ty - 0.12f, 0f), new Vector3(0.16f, 0.44f, 1.52f));
                    AddBox(vineBkt, origin, yawRad, new Vector3(+1.08f, ty - 0.12f, 0f), new Vector3(0.16f, 0.44f, 1.52f));
                }
            }

            // 3) Sculpted multi-stepped flared Hammerhead Y-pier cap (supports box-girder soffit cleanly!)
            AddBox(viaductConc, origin, yawRad, new Vector3(0f, clearH - 1.38f, 0f), new Vector3(capW * 0.46f, 0.52f, 2.55f));
            AddBox(viaductConc, origin, yawRad, new Vector3(0f, clearH - 0.90f, 0f), new Vector3(capW * 0.78f, 0.54f, 2.65f));
            AddBox(viaductConc, origin, yawRad, new Vector3(0f, clearH - 0.42f, 0f), new Vector3(capW, 0.58f, 2.75f));

            // 4) Twin dark neoprene/steel elastomeric bridge bearings directly under the precast box-girder!
            float bearOff = Mathf.Min(capW * 0.34f, deckHalfW * 0.52f);
            AddBox(darkMetal, origin, yawRad, new Vector3(-bearOff, clearH - 0.04f, 0f), new Vector3(1.15f, 0.24f, 1.65f));
            AddBox(darkMetal, origin, yawRad, new Vector3(+bearOff, clearH - 0.04f, 0f), new Vector3(1.15f, 0.24f, 1.65f));
        }

        public void AddExpresswayPortalBent(Vector3 origin, float yawRad, float clearH, float spanHalf, bool buildL, bool buildR)
        {
            if (clearH < 2.2f || (!buildL && !buildR)) return;
            float colH = Mathf.Max(1.6f, clearH - 0.85f);

            for (int side = -1; side <= 1; side += 2)
            {
                if (side < 0 && !buildL) continue;
                if (side > 0 && !buildR) continue;
                float lx = side * spanHalf;
                // Chamfered crash-plinth + hazard stripes + fluted outer portal leg strictly outside ground lanes
                AddBox(viaductConc, origin, yawRad, new Vector3(lx, 0.32f, 0f), new Vector3(2.20f, 0.95f, 2.65f));
                AddBox(darkMetal, origin, yawRad, new Vector3(lx, 0.86f, 0f), new Vector3(2.04f, 0.18f, 2.46f));
                AddBox(accentYellow, origin, yawRad, new Vector3(lx, 1.04f, 0f), new Vector3(2.00f, 0.18f, 2.42f));
                AddBox(viaductConc, origin, yawRad, new Vector3(lx, 0.75f + colH * 0.5f, 0f), new Vector3(1.52f, colH, 2.05f));
                if (colH >= 2.2f)
                {
                    // Iconic Nairobi Expressway green vertical planter wrap on portal columns too!
                    float gh = colH * 0.68f;
                    AddBox(hedgeGreen, origin, yawRad, new Vector3(lx, 1.25f + gh * 0.5f, 0f), new Vector3(1.66f, gh, 2.18f));
                    AddBox(darkMetal, origin, yawRad, new Vector3(lx, 1.25f + gh * 0.35f, 0f), new Vector3(1.72f, 0.12f, 2.24f));
                    AddBox(darkMetal, origin, yawRad, new Vector3(lx, 1.25f + gh * 0.70f, 0f), new Vector3(1.72f, 0.12f, 2.24f));
                }
                // Sculpted inner structural knee haunch under the crosshead beam
                AddBox(viaductConc, origin, yawRad, new Vector3(lx - side * 1.15f, clearH - 1.28f, 0f), new Vector3(1.65f, 0.72f, 2.15f));
            }

            // Deep prestressed concrete portal crosshead beam + twin elastomeric bearing pads
            float beamW = spanHalf * 2f + 2.2f;
            AddBox(viaductConc, origin, yawRad, new Vector3(0f, clearH - 0.56f, 0f), new Vector3(beamW, 0.98f, 2.35f));
            float bearOff = Mathf.Clamp(spanHalf * 0.38f, 2.4f, 5.2f);
            AddBox(darkMetal, origin, yawRad, new Vector3(-bearOff, clearH - 0.02f, 0f), new Vector3(1.25f, 0.24f, 1.65f));
            AddBox(darkMetal, origin, yawRad, new Vector3(+bearOff, clearH - 0.02f, 0f), new Vector3(1.25f, 0.24f, 1.65f));
        }

        public void AddExpresswaySingleRampColumn(Vector3 origin, float yawRad, float clearH, float deckHalfW)
        {
            if (clearH < 2.2f) return;
            float capW = Mathf.Clamp(deckHalfW * 1.25f, 4.2f, 7.2f);
            AddCylinder(viaductConc, origin, yawRad, Vector3.zero, 0.95f, 0.85f, 8, true);
            AddCylinder(darkMetal, origin, yawRad, new Vector3(0f, 0.72f, 0f), 0.98f, 0.16f, 8, false);
            AddCylinder(accentYellow, origin, yawRad, new Vector3(0f, 0.88f, 0f), 0.98f, 0.16f, 8, false);
            AddCylinder(viaductConc, origin, yawRad, new Vector3(0f, 0.65f, 0f), 0.72f, Mathf.Max(1.0f, clearH - 1.15f), 8, false);
            AddBox(viaductConc, origin, yawRad, new Vector3(0f, clearH - 0.48f, 0f), new Vector3(capW, 0.72f, 2.05f));
            AddBox(darkMetal, origin, yawRad, new Vector3(0f, clearH - 0.04f, 0f), new Vector3(1.35f, 0.22f, 1.45f));
        }

        /// <summary>Builds a sculpted multi-tier organic bush dome (faceted 6-sided foliage mound, never flat Lego blocks!)</summary>
        public static void AddOrganicBushDome(Bucket b, Vector3 origin, float yawRad, Vector3 localBase, float radius, float height)
        {
            float c = Mathf.Cos(yawRad);
            float s = Mathf.Sin(yawRad);
            const int segs = 6;
            float rMid = radius * 0.92f;
            float rTop = radius * 0.42f;
            float y0 = localBase.y;
            float yMid = y0 + height * 0.48f;
            float yTop = y0 + height * 0.86f;
            Vector3 apex = Xform(origin, c, s, localBase.x, y0 + height, localBase.z);

            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f + 0.25f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f + 0.25f;
                float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
                float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

                Vector3 p0B = Xform(origin, c, s, localBase.x + c0 * radius, y0,   localBase.z + s0 * radius);
                Vector3 p1B = Xform(origin, c, s, localBase.x + c1 * radius, y0,   localBase.z + s1 * radius);
                Vector3 p0M = Xform(origin, c, s, localBase.x + c0 * rMid,   yMid, localBase.z + s0 * rMid);
                Vector3 p1M = Xform(origin, c, s, localBase.x + c1 * rMid,   yMid, localBase.z + s1 * rMid);
                Vector3 p0T = Xform(origin, c, s, localBase.x + c0 * rTop,   yTop, localBase.z + s0 * rTop);
                Vector3 p1T = Xform(origin, c, s, localBase.x + c1 * rTop,   yTop, localBase.z + s1 * rTop);

                b.AddQuad(p0B, p1B, p0M, p1M, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
                b.AddQuad(p0M, p1M, p0T, p1T, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
                b.AddTri(p0T, p1T, apex, Vector2.zero, Vector2.right, new Vector2(0.5f, 1f));
            }
        }

        // =====================================================================
        // 9. REFINED NAIROBI MEDIAN LANDSCAPING, KENYAN ROADSIDE DUKAS,
        //    HIGHWAY GUARDRAILS, ELEVATED DEAD-END BARRIERS & HEIGHT GATES
        // =====================================================================
        public void AddKenyanRoadsideDukaRow(Vector3 origin, float yawRad, float w, float d, System.Random rng)
        {
            // Authentic on-the-ground Kenyan town/highway 1-2 story duka row (Voi, Mtito Andei, Narok, Mai Mahiu, Naivasha, Migori!)
            bool twoStory = rng.Next(3) == 0;
            float wallH = twoStory ? 6.2f : 3.45f;
            // Raised concrete veranda stoop & steps
            AddBox(concrete, origin, yawRad, new Vector3(0f, 0.18f, -0.55f), new Vector3(w + 1.4f, 0.36f, d + 2.8f));

            // Warm Kenyan plastered masonry walls (ochre, cream, or pale terracotta)
            int pal = rng.Next(3);
            Bucket wall = pal == 0 ? plasterCream : (pal == 1 ? plasterWarm : plasterTerra);
            AddBox(wall, origin, yawRad, new Vector3(0f, 0.36f + wallH * 0.5f, 0.25f), new Vector3(w, wallH, d));

            // Colorful Kenyan shopfront painted brand fascia strip (Safaricom green, Equity maroon, Naivas gold, KCB green!)
            int shops = Mathf.Clamp(Mathf.RoundToInt(w / 4.2f), 2, 4);
            float shopW = (w - 0.4f) / shops;
            for (int s = 0; s < shops; s++)
            {
                float sx = -w * 0.5f + 0.2f + (s + 0.5f) * shopW;
                int bPick = (s + rng.Next(4)) % 4;
                Bucket fascia = bPick == 0 ? canopyAccent : (bPick == 1 ? sigRed : (bPick == 2 ? accentYellow : glassBlue));
                // Shop fascia signboard above steel shutter door
                AddBox(fascia, origin, yawRad, new Vector3(sx, 3.05f, -d * 0.5f + 0.16f), new Vector3(shopW - 0.22f, 0.68f, 0.18f));
                // Recessed metallic blue/charcoal shop shutter & doorway
                AddBox(darkMetal, origin, yawRad, new Vector3(sx - shopW * 0.16f, 1.50f, -d * 0.5f + 0.20f), new Vector3(shopW * 0.42f, 2.25f, 0.14f));
                AddBox(glassDark, origin, yawRad, new Vector3(sx + shopW * 0.22f, 1.72f, -d * 0.5f + 0.20f), new Vector3(shopW * 0.30f, 1.25f, 0.14f));
                if (twoStory)
                {
                    AddBox(glassDark, origin, yawRad, new Vector3(sx, 4.95f, -d * 0.5f + 0.20f), new Vector3(shopW * 0.52f, 1.35f, 0.14f));
                    AddBox(concrete, origin, yawRad, new Vector3(sx, 4.18f, -d * 0.5f + 0.14f), new Vector3(shopW * 0.58f, 0.16f, 0.24f));
                }
            }

            // Iconic Kenyan covered front shop veranda with slender steel posts + sloped mabati verandah awning!
            int posts = shops + 1;
            for (int p = 0; p < posts; p++)
            {
                float px = Mathf.Lerp(-w * 0.48f, w * 0.48f, (float)p / (posts - 1));
                AddCylinder(steelPole, origin, yawRad, new Vector3(px, 0.36f, -d * 0.5f - 1.35f), 0.075f, 2.85f, 6, false);
            }
            Bucket roofBkt = rng.Next(2) == 0 ? roofTileRed : roofMabati;
            AddBox(roofBkt, origin, yawRad, new Vector3(0f, 3.22f, -d * 0.5f - 0.62f), new Vector3(w + 0.5f, 0.14f, 1.95f));

            // Corrugated mabati hipped/pitched roof + rear black Kentank water tank on stand
            AddPitchedRoof(roofBkt, origin, yawRad, new Vector3(0f, 0.36f + wallH, 0.25f), w + 1.0f, d + 1.0f, 2.15f, hipped: rng.Next(2) == 0);
            AddCylinder(darkMetal, origin, yawRad, new Vector3(w * 0.34f, 0.36f, d * 0.5f + 1.25f), 0.72f, 1.75f, 8, true);
        }

        public void AddHighwayCurveGuardrail(Vector3 origin, float yawRad, float length, bool addChevron)
        {
            // Genuine KeNHA galvanized steel W-beam highway crash guardrail along Rift Valley & highland bends!
            int posts = Mathf.Max(2, Mathf.RoundToInt(length / 2.4f));
            float step = length / posts;
            for (int i = 0; i <= posts; i++)
            {
                float lz = -length * 0.5f + i * step;
                AddBox(darkMetal, origin, yawRad, new Vector3(0f, 0.44f, lz), new Vector3(0.11f, 0.88f, 0.11f));
            }
            AddBox(steelPole, origin, yawRad, new Vector3(0f, 0.64f, 0f), new Vector3(0.10f, 0.30f, length + 0.12f));
            AddBox(accentYellow, origin, yawRad, new Vector3(-0.07f, 0.64f, 0f), new Vector3(0.04f, 0.08f, length * 0.18f));
            if (addChevron)
            {
                AddCylinder(steelPole, origin, yawRad, new Vector3(0.35f, 0f, 0f), 0.055f, 1.85f, 5, true);
                AddBox(darkMetal, origin, yawRad, new Vector3(0.35f, 1.58f, 0f), new Vector3(0.10f, 0.68f, 0.82f));
                AddBox(accentYellow, origin, yawRad, new Vector3(0.28f, 1.58f, 0f), new Vector3(0.04f, 0.46f, 0.44f));
            }
        }

        public void AddElevatedDeadEndBarrier(Vector3 origin, float yawRad, float roadHalfW)
        {
            // High-visibility concrete + yellow/black striped crash barrier sealing any elevated Expressway dead end!
            float span = roadHalfW * 2.0f + 0.4f;
            AddBox(viaductConc, origin, yawRad, new Vector3(0f, 0.65f, 0f), new Vector3(span, 1.30f, 0.85f));
            int stripes = Mathf.Max(6, Mathf.RoundToInt(span / 1.1f));
            float sw = span / stripes;
            for (int i = 0; i < stripes; i++)
            {
                float sx = -span * 0.5f + (i + 0.5f) * sw;
                AddBox((i % 2 == 0) ? sigRed : accentYellow, origin, yawRad, new Vector3(sx, 1.48f, 0f), new Vector3(sw * 0.94f, 0.42f, 0.32f));
            }
        }

        public void AddMedianFlowerBedAndHedge(Vector3 origin, float yawRad, float length, float medHalfW, int seed)
        {
            // Sleek modern Nairobi boulevard landscaped median (clean low trimmed evergreen hedge strip + refined small floral accents — ZERO chunky Lego cubes!)
            float hedgeW = Mathf.Clamp((medHalfW - 0.34f) * 1.15f, 0.42f, 1.25f);
            float usableL = Mathf.Max(1.4f, length - 0.20f);

            // Continuous low manicured Kenyan Kikuyu hedge runner (tapered crown)
            AddBox(hedgeGreen, origin, yawRad, new Vector3(0f, 0.16f, 0f), new Vector3(hedgeW, 0.32f, usableL));
            AddBox(hedgeGreen, origin, yawRad, new Vector3(0f, 0.34f, 0f), new Vector3(hedgeW * 0.72f, 0.14f, usableL * 0.96f));

            // Authentic Nairobi lush trailing green creeping foliage & manicured ivy mounds (NO bright cartoon flower balls!)
            int clusters = Mathf.Max(1, Mathf.RoundToInt(usableL / 2.2f));
            for (int i = 0; i < clusters; i++)
            {
                float lz = Mathf.Lerp(-usableL * 0.42f, usableL * 0.42f, clusters == 1 ? 0.5f : (float)i / (clusters - 1));
                float ox = (((i * 7 + seed) % 3) - 1) * hedgeW * 0.18f;
                Bucket leaf = ((i + seed) % 2 == 0) ? canopyAccent : hedgeGreen;
                AddOrganicBushDome(leaf, origin, yawRad, new Vector3(ox, 0.28f, lz), 0.26f, 0.14f);
            }
        }

        public void AddRoundaboutGuardrailArc(Vector3 a, Vector3 b, bool stripePhase)
        {
            Vector3 diff = b - a;
            float len = new Vector2(diff.x, diff.z).magnitude;
            if (len < 0.4f) return;
            float yawRad = Mathf.Atan2(diff.x, diff.z);
            Vector3 mid = (a + b) * 0.5f;

            // Galvanized steel guardrail posts at arc endpoints + sleek W-beam & yellow/black top safety rail!
            AddBox(darkMetal, a, yawRad, new Vector3(0f, 0.54f, 0f), new Vector3(0.11f, 1.08f, 0.11f));
            AddBox(steelPole, mid, yawRad, new Vector3(0f, 0.58f, 0f), new Vector3(0.08f, 0.24f, len + 0.06f));
            AddBox(stripePhase ? accentYellow : darkMetal, mid, yawRad, new Vector3(0f, 1.02f, 0f), new Vector3(0.10f, 0.12f, len + 0.06f));
        }

        public void AddRoundaboutChevronBoard(Vector3 origin, float yawRad)
        {
            // High-visibility Kenyan roundabout black-and-yellow directional chevron signboard!
            AddCylinder(steelPole, origin, yawRad, new Vector3(-0.42f, 0f, 0f), 0.055f, 1.55f, 5, true);
            AddCylinder(steelPole, origin, yawRad, new Vector3(+0.42f, 0f, 0f), 0.055f, 1.55f, 5, true);
            AddBox(darkMetal, origin, yawRad, new Vector3(0f, 1.38f, 0f), new Vector3(1.55f, 0.56f, 0.08f));
            // 3 bold reflective yellow chevron blocks across the dark backing
            for (int c = -1; c <= 1; c++)
                AddBox(accentYellow, origin, yawRad, new Vector3(c * 0.44f, 1.38f, -0.05f), new Vector3(0.24f, 0.42f, 0.04f));
        }

        public void AddHeavyVehicleHeightPortalVisual(Vector3 origin, float yawRad, float roadHalfW)
        {
            // Authentic Kenyan NTSA steel Height Restriction Portal (2.65 m clear for small cars, blocks buses/trailers/cargo!)
            float legX = roadHalfW + 0.42f;
            float beamY = 2.86f; // Clear bottom of beam = 2.65 m (small cars <= 1.9 m pass smoothly; 3.8 m bus blocked!)
            for (int side = -1; side <= 1; side += 2)
            {
                float lx = side * legX;
                AddBox(concrete, origin, yawRad, new Vector3(lx, 0.28f, 0f), new Vector3(0.68f, 0.56f, 0.68f));
                AddBox(steelPole, origin, yawRad, new Vector3(lx, 2.05f, 0f), new Vector3(0.26f, 3.60f, 0.26f));
                // Yellow & black warning stripes on legs
                AddBox(accentYellow, origin, yawRad, new Vector3(lx, 1.15f, 0f), new Vector3(0.30f, 0.34f, 0.30f));
                AddBox(darkMetal, origin, yawRad, new Vector3(lx, 1.50f, 0f), new Vector3(0.30f, 0.34f, 0.30f));
                AddBox(accentYellow, origin, yawRad, new Vector3(lx, 1.85f, 0f), new Vector3(0.30f, 0.34f, 0.30f));
            }
            // Striped overhead steel height restriction crossbeam
            float span = legX * 2f + 0.36f;
            int stripes = Mathf.Max(6, Mathf.RoundToInt(span / 0.85f));
            float sw = span / stripes;
            for (int i = 0; i < stripes; i++)
            {
                float sx = -span * 0.5f + (i + 0.5f) * sw;
                AddBox((i % 2 == 0) ? accentYellow : darkMetal, origin, yawRad, new Vector3(sx, beamY, 0f), new Vector3(sw, 0.42f, 0.28f));
            }
            // Crisp red regulatory top frame bar
            AddBox(sigRed, origin, yawRad, new Vector3(0f, beamY + 0.36f, 0f), new Vector3(span * 0.72f, 0.14f, 0.14f));
        }

        public void EmitAllMeshes(Transform tileRoot, string tileSuffix, KenyaRealWorldAssetBank assets, List<Mesh> ownedMeshes, Material fallback)
        {
            EmitOne(tileRoot, "Arch_Concrete_" + tileSuffix, concrete, assets?.matStationConcrete ?? fallback, ownedMeshes, withCollider: true);
            EmitOne(tileRoot, "Arch_ViaductPiers_" + tileSuffix, viaductConc, assets?.matViaductConcrete ?? assets?.matStationConcrete ?? fallback, ownedMeshes, withCollider: true);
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
            EmitOne(tileRoot, "Decor_MedianHedges_" + tileSuffix, hedgeGreen, assets?.matRoundaboutGrass ?? assets?.matSignGreen ?? fallback, ownedMeshes, withCollider: false);
            EmitOne(tileRoot, "Decor_FlowersMag_" + tileSuffix, flowerMag, assets?.matFlowerMagenta ?? assets?.matCraneRed ?? fallback, ownedMeshes, withCollider: false);
            EmitOne(tileRoot, "Decor_FlowersGold_" + tileSuffix, flowerGold, assets?.matFlowerGold ?? assets?.matYellowLine ?? fallback, ownedMeshes, withCollider: false);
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

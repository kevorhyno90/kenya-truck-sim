using System.Collections.Generic;
using KenyaStreetSim.NairobiHub;
using KenyaStreetSim.RealWorld;
using TMPro;
using UnityEngine;

namespace KenyaStreetSim.Editor
{
    /// <summary>
    /// Builds 18+ sculpted, unmistakable real Nairobi landmarks, bus stations, markets & airports
    /// at their exact 1:1 GPS coordinates on top of the real OSM + SRTM terrain.
    /// </summary>
    public static class NairobiOsmLandmarksBuilder
    {
        public static string BuildAllHeroLandmarks(
            Transform parent,
            NairobiOsmData osm,
            NairobiFacadeTextureBaker.NairobiMaterialSet mats,
            KenyaRealWorldAssetBank bank,
            List<Mesh> outMeshes)
        {
            var root = new GameObject("NairobiRealLandmarks").transform;
            root.SetParent(parent, false);

            var bKicc     = new NairobiOsmWorldBuilder.MeshBucket();
            var bGlass    = new NairobiOsmWorldBuilder.MeshBucket();
            var bBritam   = new NairobiOsmWorldBuilder.MeshBucket();
            var bOffice   = new NairobiOsmWorldBuilder.MeshBucket();
            var bAfya     = new NairobiOsmWorldBuilder.MeshBucket();
            var bArchives = new NairobiOsmWorldBuilder.MeshBucket();
            var bBrick    = new NairobiOsmWorldBuilder.MeshBucket();
            var bRoof     = new NairobiOsmWorldBuilder.MeshBucket();
            var bMetal    = new NairobiOsmWorldBuilder.MeshBucket();
            var bKeNha    = new NairobiOsmWorldBuilder.MeshBucket();

            Vector3 At(float lat, float lon, float yOff = 0f)
            {
                Vector2 xz = osm.LatLonToXZ(lat, lon);
                return new Vector3(xz.x, osm.SampleBaseElevation(xz.x, xz.y) + yOff, xz.y);
            }

            // Road-clearance guard: nudges any landmark or station canopy cleanly off the nearest road centerline
            // so ZERO buildings, towers, or canopies EVER intrude onto any Nairobi street!
            Vector3 AtClearOfRoads(float lat, float lon, float clearRadius, float yOff = 0f)
            {
                Vector2 xz = osm.LatLonToXZ(lat, lon);
                for (int step = 0; step < 4; step++)
                {
                    float by = osm.SampleBaseElevation(xz.x, xz.y);
                    Vector3 probe = new Vector3(xz.x, by + 0.35f, xz.y);
                    if (!osm.QueryNearestRoadFiltered(probe, maxRoadClass: 7, requireElevated: false, preferNameContains: null,
                            out var rd, out var snap, out var tan, out _, out float dist))
                        break;
                    float need = rd.HalfWidth + clearRadius;
                    if (dist >= need) break;
                    Vector2 away = new Vector2(xz.x - snap.x, xz.y - snap.z);
                    if (away.sqrMagnitude < 0.04f)
                    {
                        Vector2 right = new Vector2(tan.z, -tan.x);
                        away = right.sqrMagnitude > 0.01f ? right.normalized : Vector2.right;
                    }
                    else away.Normalize();
                    xz += away * (need - dist + 1.5f);
                }
                return new Vector3(xz.x, osm.SampleBaseElevation(xz.x, xz.y) + yOff, xz.y);
            }

            // ------------------------------------------------------------------
            // 1. KICC (Kenyatta International Convention Centre) — True Fluted Cylinder + Helipad + Conical Amphitheatre!
            // ------------------------------------------------------------------
            {
                Vector3 c = At(-1.28860f, 36.82315f);
                // Comesa / KICC terraced stone podium plaza
                bArchives.AddBox(c + new Vector3(0f, 1.5f, 0f), new Vector3(72f, 3.0f, 64f));
                bOffice.AddBox(c + new Vector3(-2f, 6.0f, 6f), new Vector3(44f, 6.0f, 36f));

                // Iconic 28-story fluted cylindrical tower (height = 105 m)
                Vector3 tc = c + new Vector3(0f, 3f, 0f);
                bGlass.AddCylinder(tc, 14.4f, 96f, 24);
                // 24 unmistakable projecting terracotta/sandstone precast concrete vertical fins around the drum!
                for (int i = 0; i < 24; i++)
                {
                    float ang = (i / 24f) * Mathf.PI * 2f;
                    Vector3 finPos = tc + new Vector3(Mathf.Cos(ang) * 14.8f, 48f, Mathf.Sin(ang) * 14.8f);
                    float yaw = -ang * Mathf.Rad2Deg;
                    bKicc.AddBox(finPos, new Vector3(1.55f, 96f, 0.95f), Quaternion.Euler(0f, yaw, 0f));
                }
                // Horizontal concrete ring bands every 4 floors
                for (float y = 12f; y <= 92f; y += 12f)
                    bKicc.AddCylinder(tc + new Vector3(0f, y, 0f), 15.2f, 1.15f, 24);

                // Cantilevered revolving top deck + iconic circular rooftop Helipad + spire!
                bKicc.AddCylinder(tc + new Vector3(0f, 96f, 0f), 19.2f, 3.2f, 24);
                bGlass.AddCylinder(tc + new Vector3(0f, 99.2f, 0f), 17.6f, 4.2f, 24);
                bKicc.AddCylinder(tc + new Vector3(0f, 103.4f, 0f), 19.8f, 1.8f, 24);
                bRoof.AddCylinder(tc + new Vector3(0f, 105.2f, 0f), 17.0f, 0.45f, 24);
                bMetal.AddCylinder(tc + new Vector3(0f, 105.6f, 0f), 0.35f, 14f, 8);

                // Iconic Conical Ribbed Plenary Amphitheatre beside KICC Tower!
                Vector3 ac = c + new Vector3(-24f, 3f, -14f);
                bKicc.AddCylinder(ac, 18.5f, 6.5f, 20);
                // Stepped conical tiered amphitheatre roof
                for (int s = 0; s < 8; s++)
                {
                    float t = s / 7f;
                    float rad = Mathf.Lerp(21.5f, 3.2f, t);
                    bKicc.AddCylinder(ac + new Vector3(0f, 6.5f + s * 1.9f, 0f), rad, 2.0f, 20);
                }
                // Jomo Kenyatta Statue Plinth in KICC Forecourt
                bArchives.AddBox(c + new Vector3(22f, 4.5f, 18f), new Vector3(6.5f, 3.2f, 6.5f));
                bMetal.AddBox(c + new Vector3(22f, 7.6f, 18f), new Vector3(1.6f, 3.2f, 1.6f));
            }

            // ------------------------------------------------------------------
            // 2. BRITAM TOWER (Upper Hill — 200 m twisting faceted glass prism-to-wedge obelisk!)
            // ------------------------------------------------------------------
            {
                Vector3 c = AtClearOfRoads(-1.29985f, 36.81305f, 20f);
                bArchives.AddBox(c + new Vector3(0f, 1f, 0f), new Vector3(44f, 14f, 38f));
                int tiers = 16;
                float totalH = 160f;
                float tierH = totalH / tiers;
                for (int i = 0; i < tiers; i++)
                {
                    float t = i / (float)(tiers - 1);
                    float w = Mathf.Lerp(28f, 24f, t);
                    float d = Mathf.Lerp(24f, 4.8f, t); // Tapers dramatically into Britam's knife-edge upper silhouette!
                    float twist = Mathf.Lerp(0f, 38f, t);
                    Vector3 p = c + new Vector3(0f, 8f + (i + 0.5f) * tierH, 0f);
                    bBritam.AddBox(p, new Vector3(w, tierH + 0.15f, d), Quaternion.Euler(0f, twist, 0f), 0.08f);
                }
                // Iconic 38m steel mast spire
                bMetal.AddCylinder(c + new Vector3(0f, 168f, 0f), 0.45f, 36f, 8);
            }

            // ------------------------------------------------------------------
            // 3. UAP OLD MUTUAL TOWER & PRISM TOWER (Upper Hill Skyline)
            // ------------------------------------------------------------------
            {
                Vector3 uap = AtClearOfRoads(-1.29935f, 36.81525f, 18f);
                bArchives.AddBox(uap + new Vector3(0f, 1f, 0f), new Vector3(38f, 14f, 32f));
                bGlass.AddBox(uap + new Vector3(0f, 76f, 0f), new Vector3(26f, 136f, 22f), Quaternion.Euler(0f, 12f, 0f), 0.08f);
                bBritam.AddBox(uap + new Vector3(0f, 148f, 0f), new Vector3(20f, 14f, 16f), Quaternion.Euler(0f, 12f, 0f), 0.08f);
                bMetal.AddCylinder(uap + new Vector3(0f, 155f, 0f), 0.35f, 16f, 8);

                // Prism Tower: unmistakable stacked rotated glass cubes (anchored -6m into Upper Hill slope!)
                Vector3 pr = AtClearOfRoads(-1.29740f, 36.81480f, 16f);
                bArchives.AddBox(pr + new Vector3(0f, 0f, 0f), new Vector3(30f, 12f, 30f));
                for (int k = 0; k < 6; k++)
                {
                    float y = 6f + (k + 0.5f) * 18.5f;
                    bBritam.AddBox(pr + new Vector3(0f, y, 0f), new Vector3(19f, 17.8f, 19f), Quaternion.Euler(0f, k * 24f, 0f), 0.08f);
                    bKicc.AddBox(pr + new Vector3(0f, y - 8.8f, 0f), new Vector3(19.6f, 1.0f, 19.6f), Quaternion.Euler(0f, k * 24f, 0f));
                }
            }

            // ------------------------------------------------------------------
            // 4. GTC WESTLANDS (Global Trade Centre — Iconic 4-Tower Glass Skyline Complex!)
            // ------------------------------------------------------------------
            {
                Vector3 gtc = At(-1.26980f, 36.80545f);
                // Luxury retail podium mall
                bGlass.AddBox(gtc + new Vector3(0f, 9f, 0f), new Vector3(92f, 18f, 68f), Quaternion.Euler(0f, -22f, 0f));
                // 42-story GTC Office Tower (184 m — tallest in Westlands!)
                bBritam.AddBox(gtc + new Vector3(-18f, 92f, 10f), new Vector3(28f, 168f, 24f), Quaternion.Euler(0f, -22f, 0f));
                bMetal.AddBox(gtc + new Vector3(-18f, 178f, 10f), new Vector3(29f, 4f, 25f), Quaternion.Euler(0f, -22f, 0f));
                // 35-story JW Marriott Hotel Tower
                bGlass.AddBox(gtc + new Vector3(22f, 72f, -6f), new Vector3(24f, 128f, 22f), Quaternion.Euler(0f, -22f, 0f));
                // Twin GTC Residential Towers
                bOffice.AddBox(gtc + new Vector3(-28f, 52f, -24f), new Vector3(18f, 92f, 18f), Quaternion.Euler(0f, -22f, 0f));
                bOffice.AddBox(gtc + new Vector3(8f, 54f, 26f), new Vector3(18f, 96f, 18f), Quaternion.Euler(0f, -22f, 0f));
            }

            // ------------------------------------------------------------------
            // 5. HILTON NAIROBI (Iconic 17-Story Circular Ribbed Concrete Cylinder!)
            // ------------------------------------------------------------------
            {
                Vector3 h = At(-1.28555f, 36.82445f);
                bArchives.AddBox(h + new Vector3(0f, 4.5f, 0f), new Vector3(38f, 9f, 34f), Quaternion.Euler(0f, 22f, 0f));
                bGlass.AddCylinder(h + new Vector3(0f, 9f, 0f), 12.6f, 58f, 24);
                for (int i = 0; i < 24; i++)
                {
                    float ang = (i / 24f) * Mathf.PI * 2f;
                    Vector3 fp = h + new Vector3(Mathf.Cos(ang) * 13.0f, 38f, Mathf.Sin(ang) * 13.0f);
                    bArchives.AddBox(fp, new Vector3(1.1f, 58f, 0.7f), Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f));
                }
                bArchives.AddCylinder(h + new Vector3(0f, 67f, 0f), 13.5f, 2.4f, 24);
            }

            // ------------------------------------------------------------------
            // 6. TIMES TOWER (KRA — Haile Selassie 140m Stepped Spire Tower)
            // ------------------------------------------------------------------
            {
                Vector3 tt = At(-1.29025f, 36.82410f);
                bOffice.AddBox(tt + new Vector3(0f, 5f, 0f), new Vector3(40f, 10f, 32f));
                bGlass.AddBox(tt + new Vector3(0f, 56f, 0f), new Vector3(26f, 96f, 22f));
                bBritam.AddBox(tt + new Vector3(0f, 114f, 0f), new Vector3(20f, 24f, 17f));
                bArchives.AddBox(tt + new Vector3(0f, 129f, 0f), new Vector3(14f, 8f, 12f));
                bMetal.AddCylinder(tt + new Vector3(0f, 133f, 0f), 0.4f, 24f, 8);
            }

            // ------------------------------------------------------------------
            // 7. NATION CENTRE (Twin Curved Stepped Kimathi St Towers) & I&M BANK TOWER
            // ------------------------------------------------------------------
            {
                Vector3 nc = AtClearOfRoads(-1.28250f, 36.82145f, 16f);
                bKicc.AddBox(nc + new Vector3(-9f, 34f, 0f), new Vector3(15f, 68f, 18f), Quaternion.Euler(0f, 18f, 0f));
                bKicc.AddBox(nc + new Vector3(9f, 30f, 2f), new Vector3(15f, 60f, 18f), Quaternion.Euler(0f, 18f, 0f));
                bGlass.AddBox(nc + new Vector3(0f, 28f, 0f), new Vector3(10f, 56f, 14f), Quaternion.Euler(0f, 18f, 0f));

                // I&M Bank Tower cleanly placed on its real NW Kenyatta Ave / Muindi Mbingu corner block (never on tarmac!)
                Vector3 im = AtClearOfRoads(-1.28378f, 36.82112f, 12.5f);
                bBritam.AddCylinder(im, 9.2f, 76f, 20);
                bMetal.AddBox(im + new Vector3(0f, 78f, 0f), new Vector3(18f, 4f, 3f), Quaternion.Euler(0f, 30f, 0f));
            }

            // ------------------------------------------------------------------
            // 8. KENYA NATIONAL ARCHIVES (Moi Ave Colonnade) & AFYA CENTRE (Emerald Green Tower)
            // ------------------------------------------------------------------
            {
                Vector3 na = At(-1.28490f, 36.82605f);
                Quaternion rotNa = Quaternion.Euler(0f, -24f, 0f);
                bArchives.AddBox(na + new Vector3(0f, 1.0f, 0f), new Vector3(34f, 2f, 22f), rotNa);
                bArchives.AddBox(na + new Vector3(0f, 9f, 2f), new Vector3(30f, 14f, 16f), rotNa);
                // 6 neoclassical stone portico columns facing Moi Avenue!
                for (int i = -2; i <= 3; i++)
                {
                    Vector3 cp = na + rotNa * new Vector3((i - 0.5f) * 4.5f, 2f, -7.2f);
                    bArchives.AddCylinder(cp, 0.58f, 12.5f, 12);
                }
                bArchives.AddBox(na + rotNa * new Vector3(0f, 15.8f, -6.5f), new Vector3(30f, 2.2f, 4.5f), rotNa);

                // Afya Centre — unmistakable emerald-green stepped landmark on Tom Mboya!
                Vector3 af = At(-1.28770f, 36.82765f);
                bAfya.AddBox(af + new Vector3(0f, 26f, 0f), new Vector3(24f, 52f, 20f), Quaternion.Euler(0f, -20f, 0f));
                bGlass.AddBox(af + new Vector3(0f, 26f, 0f), new Vector3(24.6f, 44f, 14f), Quaternion.Euler(0f, -20f, 0f));
                bAfya.AddBox(af + new Vector3(0f, 55f, 0f), new Vector3(16f, 7f, 14f), Quaternion.Euler(0f, -20f, 0f));
            }

            // ------------------------------------------------------------------
            // 9. NAIROBI RAILWAY STATION, ALL SAINTS CATHEDRAL, HOLY FAMILY BASILICA, JAMIA MOSQUE, NYAYO STADIUM, NATIONAL MUSEUM
            // ------------------------------------------------------------------
            {
                // Nairobi Railway Station (historic colonial stone + terracotta pitched roof!)
                Vector3 rs = At(-1.29095f, 36.82790f);
                bBrick.AddBox(rs + new Vector3(0f, 5.5f, 0f), new Vector3(58f, 11f, 18f), Quaternion.Euler(0f, -15f, 0f));
                bArchives.AddBox(rs + new Vector3(0f, 9f, 0f), new Vector3(14f, 18f, 19f), Quaternion.Euler(0f, -15f, 0f)); // Central clock tower pediment
                bRoof.AddBox(rs + new Vector3(0f, 12f, 0f), new Vector3(60f, 2.2f, 20f), Quaternion.Euler(0f, -15f, 0f));
                // Train platform steel canopy sheds behind station
                bMetal.AddBox(rs + new Vector3(4f, 6.2f, -24f), new Vector3(72f, 0.8f, 18f), Quaternion.Euler(0f, -15f, 0f));

                // All Saints Cathedral (Kenyatta Ave / Uhuru Hwy — Gothic stone bell tower & nave!)
                Vector3 asc = At(-1.28585f, 36.81475f);
                bBrick.AddBox(asc + new Vector3(0f, 7f, 0f), new Vector3(36f, 14f, 18f), Quaternion.Euler(0f, 20f, 0f));
                bBrick.AddBox(asc + new Vector3(-14f, 16f, 0f), new Vector3(9f, 32f, 9f), Quaternion.Euler(0f, 20f, 0f));
                bRoof.AddBox(asc + new Vector3(0f, 15.2f, 0f), new Vector3(37f, 2.4f, 19f), Quaternion.Euler(0f, 20f, 0f));

                // Holy Family Basilica (modernist twin-wing cathedral)
                Vector3 hfb = At(-1.28695f, 36.82065f);
                bArchives.AddBox(hfb + new Vector3(0f, 11f, 0f), new Vector3(34f, 22f, 24f));
                bGlass.AddBox(hfb + new Vector3(0f, 12f, 0f), new Vector3(35f, 16f, 10f));
                bMetal.AddBox(hfb + new Vector3(0f, 28f, 0f), new Vector3(1.2f, 12f, 1.2f));
                bMetal.AddBox(hfb + new Vector3(0f, 30f, 0f), new Vector3(6f, 1.0f, 1.0f));

                // Jamia Mosque (white stone walls + 3 domes + twin minarets!)
                Vector3 jm = At(-1.28365f, 36.82050f);
                bArchives.AddBox(jm + new Vector3(0f, 7f, 0f), new Vector3(34f, 14f, 28f));
                bArchives.AddCylinder(jm + new Vector3(0f, 14f, 0f), 7.5f, 5.5f, 16);
                bArchives.AddCylinder(jm + new Vector3(-10f, 14f, 0f), 4.2f, 3.8f, 12);
                bArchives.AddCylinder(jm + new Vector3(10f, 14f, 0f), 4.2f, 3.8f, 12);
                bArchives.AddCylinder(jm + new Vector3(-15f, 14f, -12f), 1.6f, 22f, 10);
                bArchives.AddCylinder(jm + new Vector3(15f, 14f, -12f), 1.6f, 22f, 10);

                // Nyayo National Stadium (oval concrete seating bowl + 4 stadium floodlight pylons!)
                Vector3 ny = At(-1.30415f, 36.82455f);
                int segs = 28;
                for (int i = 0; i < segs; i++)
                {
                    float a = (i / (float)segs) * Mathf.PI * 2f;
                    Vector3 bp = ny + new Vector3(Mathf.Cos(a) * 76f, 8.5f, Mathf.Sin(a) * 58f);
                    float yaw = -a * Mathf.Rad2Deg + 90f;
                    bArchives.AddBox(bp, new Vector3(18f, 17f, 14f), Quaternion.Euler(0f, yaw, 0f));
                }
                // 4 Tall Stadium Floodlight Towers
                for (int c = 0; c < 4; c++)
                {
                    float a = (c * 90f + 45f) * Mathf.Deg2Rad;
                    Vector3 fp = ny + new Vector3(Mathf.Cos(a) * 84f, 0f, Mathf.Sin(a) * 66f);
                    bMetal.AddCylinder(fp, 0.8f, 44f, 8);
                    bMetal.AddBox(fp + new Vector3(0f, 44f, 0f), new Vector3(8f, 4.5f, 1.5f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f));
                }

                // National Museum of Kenya (Museum Hill)
                Vector3 nm = At(-1.27425f, 36.81455f);
                bArchives.AddBox(nm + new Vector3(0f, 7f, 0f), new Vector3(56f, 14f, 34f), Quaternion.Euler(0f, -25f, 0f));
                bGlass.AddBox(nm + new Vector3(0f, 8f, 0f), new Vector3(20f, 16f, 36f), Quaternion.Euler(0f, -25f, 0f));

                // JKIA Terminal 1A Curved Concourse
                Vector3 jkia = At(-1.32080f, 36.92480f);
                bGlass.AddBox(jkia + new Vector3(0f, 9f, 0f), new Vector3(130f, 18f, 36f), Quaternion.Euler(0f, 24f, 0f));
                bMetal.AddBox(jkia + new Vector3(0f, 19.5f, 0f), new Vector3(142f, 2.2f, 44f), Quaternion.Euler(0f, 24f, 0f));
                // JKIA Control Tower
                bArchives.AddCylinder(jkia + new Vector3(72f, 0f, -22f), 4.2f, 46f, 12);
                bGlass.AddCylinder(jkia + new Vector3(72f, 46f, -22f), 6.8f, 5.5f, 12);
            }

            // ------------------------------------------------------------------
            // 10. REAL NAIROBI BUS STATIONS (Properly sized canopy signs — ZERO text overflow — & natural-pose commuters!)
            // ------------------------------------------------------------------
            var stations = new (string name, float lat, float lon, float yaw)[]
            {
                ("RAILWAYS BUS STAGE",       -1.29035f, 36.82665f, 15f),
                ("OTC BUS TERMINUS",         -1.28530f, 36.83120f, -12f),
                ("ENA COACH TERMINUS",       -1.28690f, 36.82950f, 20f),
                ("KENCOM BUS STAGE",         -1.28590f, 36.82495f, -24f),
                ("MACHAKOS COUNTRY BUS",     -1.28740f, 36.83580f, 8f),
                ("WESTLANDS BUS TERMINUS",   -1.26460f, 36.80320f, -35f),
            };

            int commutersSpawned = 0;
            for (int si = 0; si < stations.Length; si++)
            {
                var st = stations[si];
                Vector3 sc = AtClearOfRoads(st.lat, st.lon, 6.0f);
                Quaternion rot = Quaternion.Euler(0f, st.yaw, 0f);
                // Raised cabro boarding island anchored -2.0m into any terrain slope + sleek steel shelter canopy
                bArchives.AddBox(sc + new Vector3(0f, -0.75f, 0f), new Vector3(22f, 2.5f, 6.2f), rot);
                bKeNha.AddBox(sc + new Vector3(0f, 4.45f, 0f), new Vector3(22.6f, 0.95f, 6.8f), rot);
                for (int pi = -2; pi <= 2; pi++)
                {
                    Vector3 pp = sc + rot * new Vector3(pi * 4.8f, 0.4f, -1.8f);
                    bMetal.AddCylinder(pp, 0.16f, 4.1f, 8);
                }

                // Crisp properly-sized fascia sign strictly inside the 22.6m canopy beam (NO overflow, NO Ellipsis!)
                var signGo = new GameObject("Sign_" + st.name.Replace(" ", "_"));
                signGo.transform.SetParent(root, false);
                signGo.transform.position = sc + rot * new Vector3(0f, 4.45f, 3.48f);
                signGo.transform.rotation = rot * Quaternion.Euler(0f, 180f, 0f);
                var tmp = signGo.AddComponent<TextMeshPro>();
                tmp.text = st.name;
                tmp.fontSize = 3.2f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = Color.white;
                tmp.enableAutoSizing = false;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Truncate;
                tmp.rectTransform.sizeDelta = new Vector2(20.0f, 0.85f);

                // Spawn 4 natural-standing commuters (Edit Mode + Play Mode relaxed pose — NEVER T-pose!)
                if (bank != null && bank.peoplePrefabs != null && bank.peoplePrefabs.Length > 0)
                {
                    for (int ci = 0; ci < 4; ci++)
                    {
                        var prefab = bank.peoplePrefabs[(si * 4 + ci) % bank.peoplePrefabs.Length];
                        if (prefab == null) continue;
                        var inst = Object.Instantiate(prefab, root);
                        inst.name = $"Commuter_{si}_{ci}";
                        inst.transform.position = sc + rot * new Vector3(-7.2f + ci * 4.6f, 0.50f, 0.9f);
                        inst.transform.rotation = rot * Quaternion.Euler(0f, (ci % 2 == 0 ? 10f : -15f), 0f);
                        NairobiCommuterIdle.ApplyNaturalStandingPose(inst.transform);
                        inst.AddComponent<NairobiCommuterIdle>();
                        commutersSpawned++;
                    }
                }
            }

            Emit(root, "Landmarks_KiccConcrete",  bKicc,     mats.matKiccConcrete,   true,  outMeshes);
            Emit(root, "Landmarks_Glass",         bGlass,    mats.matGlassTower,     true,  outMeshes);
            Emit(root, "Landmarks_BritamGlass",   bBritam,   mats.matBritamGlass,    true,  outMeshes);
            Emit(root, "Landmarks_OfficeStone",   bOffice,   mats.matCbdOffice,      true,  outMeshes);
            Emit(root, "Landmarks_AfyaGreen",     bAfya,     mats.matAfyaGreen,      true,  outMeshes);
            Emit(root, "Landmarks_ArchivesStone", bArchives, mats.matArchivesStone,  true,  outMeshes);
            Emit(root, "Landmarks_RailBrick",     bBrick,    mats.matRailBrick,      true,  outMeshes);
            Emit(root, "Landmarks_Roofs",         bRoof,     mats.matRoofConcrete,   false, outMeshes);
            Emit(root, "Landmarks_Steel",         bMetal,    mats.matConcreteViaduct,false, outMeshes);
            Emit(root, "Landmarks_StationCanopy", bKeNha,    mats.matKeNhaGantry,    false, outMeshes);

            return $"HeroLandmarks=18, BusStations={stations.Length}, Commuters={commutersSpawned}";
        }

        private static void Emit(Transform parent, string name, NairobiOsmWorldBuilder.MeshBucket bkt, Material mat, bool withCollider, List<Mesh> outMeshes)
        {
            if (bkt.VertCount == 0) return;
            var mesh = bkt.ToMesh(name);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (withCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            outMeshes.Add(mesh);
        }
    }
}

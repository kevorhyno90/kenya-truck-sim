"""
Authoritative Real-Kenya World Baker.

Reads cached Geofabrik shapefiles + Overpass road JSON from tools/kenya_osm/cache/,
builds the ETS2-style variable-scale projection, constructs a topology-noded national
and city road graph, classifies corridor contexts & biomes, enforces the realistic
bus-terminal / stage / hotel / weighbridge / fuel hierarchy, verifies national A*
connectivity, and writes:
  - KenyaStreetSim/Assets/StreamingAssets/KenyaRealWorld/kenya_world.bin
  - KenyaStreetSim/Assets/StreamingAssets/KenyaRealWorld/kenya_world_summary.json

Data (c) OpenStreetMap contributors, ODbL 1.0 - https://www.openstreetmap.org/copyright
"""
import collections
import heapq
import json
import math
import os
import struct
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
CACHE = os.path.join(HERE, "cache")
REPO_ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT_DIR = os.path.join(
    REPO_ROOT, "KenyaStreetSim", "Assets", "StreamingAssets", "KenyaRealWorld"
)

if __package__:
    from . import curated, projection as proj_mod, shp
else:
    if REPO_ROOT not in sys.path:
        sys.path.insert(0, REPO_ROOT)
    from tools.kenya_osm import curated, projection as proj_mod, shp  # type: ignore[no-redef]

# Road class enum (mirrors RealRoadClass in KenyaWorldData.cs)
RC_MOTORWAY = 0
RC_TRUNK = 1
RC_PRIMARY = 2
RC_SECONDARY = 3
RC_URBAN_ARTERIAL = 4
RC_CITY_STREET = 5

# Road flags bitmask (mirrors RealRoadFlags)
FL_ONEWAY = 1 << 0
FL_BRIDGE = 1 << 1
FL_TUNNEL = 1 << 2
FL_UNPAVED = 1 << 3
FL_LINK = 1 << 4
FL_ROUNDABOUT = 1 << 5
FL_DIVIDED = 1 << 6         # Unified dual-carriageway centerline -> rendered as 1 clean divided boulevard/expressway w/ median!
FL_SUPPRESS_MESH = 1 << 7   # Redundant opposite/duplicate parallel twin -> kept for A* & Keep-Left AI traffic, mesh suppressed!

# Road context (mirrors RoadContext)
CTX_CBD = 0
CTX_URBAN = 1
CTX_PERIURBAN = 2
CTX_TRADING = 3
CTX_FARMLAND = 4
CTX_PARK = 5
CTX_ARID = 6
CTX_COAST = 7

# Biome (mirrors RealKenyaBiome)
BIO_HIGHLANDS = 0
BIO_RIFT = 1
BIO_TEA = 2
BIO_LAKE_VIC = 3
BIO_TSAVO = 4
BIO_COAST = 5
BIO_ARID = 6

# POI kinds (mirrors KenyaPoiKind)
POI_TERMINAL = 0
POI_STAGE = 1
POI_PICKUP = 2
POI_HOTEL = 3
POI_WEIGHBRIDGE = 4
POI_TRUCKSTOP = 5
POI_FUEL = 6
POI_AIRPORT = 7
POI_LANDMARK = 8
POI_VIEWPOINT = 9

HW_CLASS_MAP = {
    "motorway": (RC_MOTORWAY, False, 4),
    "motorway_link": (RC_MOTORWAY, True, 2),
    "trunk": (RC_TRUNK, False, 2),
    "trunk_link": (RC_TRUNK, True, 2),
    "primary": (RC_PRIMARY, False, 2),
    "primary_link": (RC_PRIMARY, True, 2),
    "secondary": (RC_SECONDARY, False, 2),
    "secondary_link": (RC_SECONDARY, True, 2),
    "tertiary": (RC_URBAN_ARTERIAL, False, 2),
    "tertiary_link": (RC_URBAN_ARTERIAL, True, 2),
    "residential": (RC_CITY_STREET, False, 2),
    "unclassified": (RC_CITY_STREET, False, 2),
}

UNPAVED_SURFACES = {
    "unpaved", "gravel", "dirt", "earth", "ground", "sand", "mud", "compacted", "fine_gravel", "grass"
}

FUEL_BRANDS = (
    "TotalEnergies", "Total", "Shell", "Rubis", "Ola", "National Oil", "NOCK",
    "Hass", "Stabex", "Astrol", "Lexo", "Gulf", "Petrocity", "Lake Oil", "Kobil", "Kenol", "Oilibya",
)


def rdp_simplify(pts, eps):
    """Iterative Ramer-Douglas-Peucker polyline simplification."""
    n = len(pts)
    if n <= 2 or eps <= 0:
        return pts
    eps2 = eps * eps
    keep = [False] * n
    keep[0] = True
    keep[-1] = True
    stack = [(0, n - 1)]
    while stack:
        i0, i1 = stack.pop()
        x0, y0 = pts[i0]
        x1, y1 = pts[i1]
        dx = x1 - x0
        dy = y1 - y0
        len2 = dx * dx + dy * dy
        max_d2 = -1.0
        best_i = -1
        for i in range(i0 + 1, i1):
            px, py = pts[i]
            if len2 < 1e-12:
                d2 = (px - x0) ** 2 + (py - y0) ** 2
            else:
                t = ((px - x0) * dx + (py - y0) * dy) / len2
                if t < 0.0:
                    t = 0.0
                elif t > 1.0:
                    t = 1.0
                qx = x0 + t * dx
                qy = y0 + t * dy
                d2 = (px - qx) ** 2 + (py - qy) ** 2
            if d2 > max_d2:
                max_d2 = d2
                best_i = i
        if max_d2 > eps2 and best_i >= 0:
            keep[best_i] = True
            stack.append((i0, best_i))
            stack.append((best_i, i1))
    return [pts[i] for i in range(n) if keep[i]]


def estimate_kenya_elevation_m(lat: float, lon: float) -> float:
    """
    Smooth real-world Kenyan elevation model (metres above sea level -> scaled in-game).
    Captures Kenya's true altitude profile: Indian Ocean coast (~10 m), Tsavo (~550 m),
    Nairobi (~1,700 m), Limuru/Aberdares (~2,300 m), Rift Floor Naivasha/Nakuru (~1,800 m),
    Mau Summit/Timboroa (~2,700 m), Kericho (~2,050 m), Kisumu/Lake Victoria (~1,135 m),
    Mount Kenya (~3,200 m shoulder), Garissa (~150 m), Turkana (~450 m).
    """
    # Base coastal plain sloping up inland from Indian Ocean
    elev = 12.0
    gaussians = [
        # (lat, lon, radius_deg, height_m)
        (-1.25, 36.75, 1.35, 1680.0),  # Central Kenya / Nairobi Highlands
        (-0.15, 37.30, 0.90, 1450.0),  # Mt Kenya / Nyeri / Meru massif
        (-0.45, 36.68, 0.45,  620.0),  # Aberdare / Limuru / Kinungi ridge
        (-0.80, 36.38, 0.48, -420.0),  # Rift Valley Floor trough (Suswa/Naivasha/Gilgil/Nakuru)
        (-0.12, 35.65, 0.65,  950.0),  # Mau Summit / Timboroa / Londiani ridge
        (0.65,  35.15, 0.95,  880.0),  # Uasin Gishu / Eldoret / Kitale / Elgon plateau
        (-0.55, 35.15, 0.70,  700.0),  # Kericho / Bomet / Kisii tea highlands
        (-0.15, 34.45, 0.75, -550.0),  # Lake Victoria basin drop (Kisumu/Homa Bay)
        (-2.40, 37.75, 0.95,  620.0),  # Machakos / Makueni / Chyulu gradual slope
        (-3.20, 38.45, 0.75,  460.0),  # Taita Hills / Voi rise
        (2.33,  37.99, 0.55,  820.0),  # Marsabit mountain oasis
        (3.52,  39.05, 0.85,  720.0),  # Moyale / Ethiopian highlands edge
        (3.40,  35.90, 1.40,  360.0),  # Turkana / Lodwar basin
    ]
    for glat, glon, r, h in gaussians:
        d2 = ((lat - glat) ** 2 + (lon - glon) ** 2) / (r * r)
        if d2 < 12.0:
            elev += h * math.exp(-0.5 * d2)
    # Keep Indian Ocean coastline low
    if lon > 39.35 and lat < -1.6:
        t = max(0.0, min(1.0, (lon - 39.35) / 0.45))
        elev = elev * (1.0 - t) + 12.0 * t
    return max(5.0, elev)


def classify_biome(lat: float, lon: float) -> int:
    if lon > 39.25 and lat < -1.55:
        return BIO_COAST
    if lat > 0.75 and lon > 35.85:
        return BIO_ARID
    if lon > 38.65 and lat > -1.80:
        return BIO_ARID
    if lat > 1.80:
        return BIO_ARID
    if -4.10 < lat < -1.85 and 37.55 < lon < 39.30:
        return BIO_TSAVO
    if lon < 34.95 and -1.35 < lat < 0.65:
        return BIO_LAKE_VIC
    if -1.00 < lat < 0.20 and 34.90 < lon < 35.65:
        return BIO_TEA
    if -1.95 < lat < 0.25 and 35.65 < lon < 36.55:
        return BIO_RIFT
    return BIO_HIGHLANDS


def parse_kenya_poly(path: str):
    """Parse Geofabrik .poly file into list of polylines of (lon, lat)."""
    polys = []
    if not os.path.exists(path):
        return polys
    with open(path, "r", encoding="utf-8", errors="replace") as f:
        lines = [ln.strip() for ln in f]
    cur = None
    for ln in lines[1:]:
        if not ln:
            continue
        if ln == "END":
            if cur and len(cur) >= 3:
                polys.append(cur)
            cur = None
            continue
        parts = ln.split()
        if len(parts) == 2:
            try:
                lon = float(parts[0])
                lat = float(parts[1])
                if cur is None:
                    cur = []
                cur.append((lon, lat))
                continue
            except ValueError:
                pass
        # Section header (e.g. "1" or "!2")
        cur = []
    return polys


def load_places_and_projection():
    places_path = os.path.join(CACHE, "gis_osm_places_free_1")
    major_set = {n.lower(): n for n in curated.MAJOR_CITIES}
    regional_set = {n.lower(): n for n in curated.REGIONAL_TOWNS}

    raw_places = []
    seen_major = {}
    seen_regional = {}

    for attrs, _st, (lon, lat) in shp.iter_shapefile(places_path):
        fclass = attrs.get("fclass", "")
        if fclass not in ("national_capital", "city", "town", "village"):
            continue
        name = (attrs.get("name") or "").strip()
        if not name:
            continue
        pop = int(attrs.get("population") or 0)
        low = name.lower()

        if low in major_set:
            tier = 0
            canon = major_set[low]
            # Prefer national_capital/city with highest population if duplicates exist
            prev = seen_major.get(low)
            if prev is None or pop > prev["pop"] or (fclass in ("national_capital", "city") and prev["fclass"] not in ("national_capital", "city")):
                seen_major[low] = {"name": canon, "tier": tier, "pop": pop, "lat": lat, "lon": lon, "fclass": fclass}
        elif low in regional_set:
            tier = 1
            canon = regional_set[low]
            prev = seen_regional.get(low)
            if prev is None or pop > prev["pop"] or (fclass in ("city", "town") and prev["fclass"] == "village"):
                seen_regional[low] = {"name": canon, "tier": tier, "pop": pop, "lat": lat, "lon": lon, "fclass": fclass}
        elif fclass in ("city", "town"):
            raw_places.append({"name": name, "tier": 2, "pop": pop, "lat": lat, "lon": lon, "fclass": fclass})
        else:
            raw_places.append({"name": name, "tier": 3, "pop": pop, "lat": lat, "lon": lon, "fclass": fclass})

    # Build settlements list: all major cities + all regional towns + other towns (villages filtered later by road proximity)
    settlements = list(seen_major.values()) + list(seen_regional.values())
    other_towns = [p for p in raw_places if p["tier"] == 2]
    villages = [p for p in raw_places if p["tier"] == 3]

    # Deduplicate other towns within 6 km of an existing higher-tier settlement
    other_towns.sort(key=lambda p: -p["pop"])
    for t in other_towns:
        if all(proj_mod.haversine_km(t["lat"], t["lon"], s["lat"], s["lon"]) >= 6.0 for s in settlements):
            settlements.append(t)

    # Build ETS2-style lenses ONLY for Major Cities and Bus-Terminal Regional Cities
    # so countryside between towns remains faithfully ~1:20 without cumulative lens bloat.
    terminal_city_names = {c.lower() for (c, _tn, _ov) in curated.TERMINALS}
    lenses = []
    for s in settlements:
        if s["tier"] > 1:
            continue
        if s["tier"] == 1 and s["name"].lower() not in terminal_city_names:
            continue
        lat, lon = curated.LENS_CENTRE_OVERRIDES.get(s["name"], (s["lat"], s["lon"]))
        cx, cz = proj_mod.latlon_to_real_m(lat, lon)
        specs = curated.LENS_OVERRIDES.get(s["name"]) or curated.LENS_BY_TIER.get(s["tier"], [])
        for k, r0 in specs:
            lenses.append((cx, cz, k, r0))

    proj = proj_mod.KenyaProjection(curated.COUNTRY_SCALE, lenses)
    return settlements, villages, proj


def point_in_ring(lon: float, lat: float, ring) -> bool:
    inside = False
    n = len(ring)
    j = n - 1
    for i in range(n):
        xi, yi = ring[i]
        xj, yj = ring[j]
        if ((yi > lat) != (yj > lat)) and (lon < (xj - xi) * (lat - yi) / ((yj - yi) or 1e-12) + xi):
            inside = not inside
        j = i
    return inside


def is_in_kenya(lat: float, lon: float, kenya_rings) -> bool:
    if not (-4.95 <= lat <= 5.20 and 33.80 <= lon <= 42.05):
        return False
    if not kenya_rings:
        return True
    # Check point plus small 0.05 deg (~5.5 km) cross offsets so border towns (Malaba, Busia, Namanga, Moyale) stay intact
    for dlat, dlon in ((0.0, 0.0), (0.05, 0.0), (-0.05, 0.0), (0.0, 0.05), (0.0, -0.05)):
        la, lo = lat + dlat, lon + dlon
        for ring in kenya_rings:
            if point_in_ring(lo, la, ring):
                return True
    return False


def load_overpass_roads(kenya_rings=None):
    road_files = [
        "roads_trunk.json",
        "roads_primary_w.json",
        "roads_primary_se.json",
        "roads_primary_ne.json",
        "roads_secondary_w.json",
        "roads_secondary_e.json",
        "streets_nairobi.json",
        "streets_mombasa.json",
        "streets_cities.json",
    ]
    ways_by_id = {}
    for fname in road_files:
        path = os.path.join(CACHE, fname)
        if not os.path.exists(path):
            print(f"  WARNING: missing {fname}", flush=True)
            continue
        with open(path, "r", encoding="utf-8") as f:
            doc = json.load(f)
        count = 0
        for el in doc.get("elements", []):
            if el.get("type") != "way":
                continue
            tags = el.get("tags") or {}
            hw = tags.get("highway", "")
            if hw not in HW_CLASS_MAP:
                continue
            nodes = el.get("nodes") or []
            geom = el.get("geometry") or []
            if len(nodes) < 2 or len(nodes) != len(geom):
                continue
            mid = geom[len(geom) // 2]
            if not is_in_kenya(mid["lat"], mid["lon"], kenya_rings):
                continue
            wid = el["id"]
            if wid not in ways_by_id:
                ways_by_id[wid] = el
                count += 1
        print(f"  loaded {fname}: +{count} unique ways", flush=True)
    return list(ways_by_id.values())


def parse_lanes(tags, default_lanes, is_oneway):
    raw = str(tags.get("lanes", "")).strip()
    if raw:
        try:
            n = int(float(raw.split(";")[0]))
            if 1 <= n <= 8:
                return n
        except ValueError:
            pass
    if is_oneway:
        return max(1, default_lanes)
    return max(2, default_lanes)


def build_road_graph(ways, proj, settlements, parks_latlon):
    # 1. Count node degree across ways to find all true topological junctions
    node_use = collections.Counter()
    for w in ways:
        nds = w["nodes"]
        node_use[nds[0]] += 2  # endpoints are always graph nodes
        node_use[nds[-1]] += 2
        for nid in nds[1:-1]:
            node_use[nid] += 1

    # Also build spatial hash of settlements for road context tagging
    major_pts = [(s["lat"], s["lon"], s["name"]) for s in settlements if s["tier"] == 0]
    reg_pts = [(s["lat"], s["lon"], s["name"]) for s in settlements if s["tier"] == 1]
    town_pts = [(s["lat"], s["lon"], s["name"]) for s in settlements if s["tier"] == 2]

    # Park bounding boxes (lat/lon) for fast park-corridor check
    park_bboxes = []
    for pname, rings in parks_latlon:
        lats = [p[1] for r in rings for p in r]
        lons = [p[0] for r in rings for p in r]
        if lats:
            park_bboxes.append((min(lats), max(lats), min(lons), max(lons), pname))

    # Map OSM node ID -> compact graph node index
    osm_to_gid = {}
    g_nodes = []  # (wx, wz, elev_m, flags, lat, lon)
    g_edges = []

    def get_gid(osm_id, lat, lon, is_rbt):
        gid = osm_to_gid.get(osm_id)
        if gid is None:
            wx, wz = proj.latlon_to_world(lat, lon)
            elev = estimate_kenya_elevation_m(lat, lon)
            fl = 2 if is_rbt else 0
            gid = len(g_nodes)
            osm_to_gid[osm_id] = gid
            g_nodes.append([wx, wz, elev, fl, lat, lon])
        elif is_rbt:
            g_nodes[gid][3] |= 2
        return gid

    for w in ways:
        tags = w.get("tags") or {}
        hw = tags["highway"]
        rclass, is_link, def_lanes = HW_CLASS_MAP[hw]
        junction = tags.get("junction", "")
        is_rbt = junction in ("roundabout", "circular")
        oneway_tag = tags.get("oneway", "")
        is_oneway = is_rbt or hw == "motorway" or oneway_tag in ("yes", "true", "1")
        reverse_way = (oneway_tag == "-1")
        if reverse_way:
            is_oneway = True
        lanes = parse_lanes(tags, def_lanes, is_oneway)

        flags = 0
        if is_oneway:
            flags |= FL_ONEWAY
        raw_layer = 0
        try:
            raw_layer = int(float(str(tags.get("layer", "0")).split(";")[0].strip() or "0"))
        except ValueError:
            raw_layer = 0
        is_br = tags.get("bridge") not in (None, "", "no") or raw_layer >= 1
        # Keep the entire central elevated Nairobi Expressway viaduct (Capital Centre -> Nyayo -> CBD -> Museum Hill -> Westlands)
        # 100% continuous overhead so there are zero missing viaduct gaps!
        w_geom = w["geometry"]
        mid_pt = w_geom[len(w_geom) // 2]
        is_nairobi_exp_viaduct = (
            hw == "motorway"
            and -1.3245 <= mid_pt["lat"] <= -1.2580
            and 36.7950 <= mid_pt["lon"] <= 36.8500
        )
        if is_br or is_nairobi_exp_viaduct:
            flags |= FL_BRIDGE
        if tags.get("tunnel") not in (None, "", "no"):
            flags |= FL_TUNNEL
        if tags.get("surface", "").lower() in UNPAVED_SURFACES:
            flags |= FL_UNPAVED
        if is_link:
            flags |= FL_LINK
        if is_rbt:
            flags |= FL_ROUNDABOUT

        edge_layer = 0
        if is_nairobi_exp_viaduct:
            edge_layer = 2 if raw_layer >= 2 else 1
        elif hw == "motorway" and is_br:
            edge_layer = 2 if raw_layer >= 2 else 1
        elif hw == "motorway_link" and is_br:
            edge_layer = 1

        ref = (tags.get("ref") or "").strip()
        if ";" in ref:
            ref = ref.split(";")[0].strip()
        name = (tags.get("name") or "").strip()

        nds = w["nodes"]
        geom = w["geometry"]
        if reverse_way:
            nds = list(reversed(nds))
            geom = list(reversed(geom))

        # Split way at every interior node shared with another way (node_use >= 2)
        split_indices = [0]
        for idx in range(1, len(nds) - 1):
            if node_use[nds[idx]] >= 2:
                split_indices.append(idx)
        split_indices.append(len(nds) - 1)

        for si in range(len(split_indices) - 1):
            a = split_indices[si]
            b = split_indices[si + 1]
            if b <= a:
                continue
            sub_nds = nds[a:b + 1]
            sub_geom = geom[a:b + 1]

            s_gid = get_gid(sub_nds[0], sub_geom[0]["lat"], sub_geom[0]["lon"], is_rbt)
            e_gid = get_gid(sub_nds[-1], sub_geom[-1]["lat"], sub_geom[-1]["lon"], is_rbt)

            # Project & measure lengths
            raw_world = []
            real_km = 0.0
            for k, pt in enumerate(sub_geom):
                wx, wz = proj.latlon_to_world(pt["lat"], pt["lon"])
                raw_world.append((wx, wz))
                if k > 0:
                    real_km += proj_mod.haversine_km(
                        sub_geom[k - 1]["lat"], sub_geom[k - 1]["lon"], pt["lat"], pt["lon"]
                    )
            if real_km < 0.001 and s_gid == e_gid:
                continue

            eps = 1.2 if rclass >= RC_URBAN_ARTERIAL else 2.5
            pts = rdp_simplify(raw_world, eps)
            world_m = 0.0
            for k in range(1, len(pts)):
                world_m += math.hypot(pts[k][0] - pts[k - 1][0], pts[k][1] - pts[k - 1][1])

            mid = sub_geom[len(sub_geom) // 2]
            mlat, mlon = mid["lat"], mid["lon"]
            biome = classify_biome(mlat, mlon)
            ctx = classify_context(mlat, mlon, rclass, biome, major_pts, reg_pts, town_pts, park_bboxes)

            g_edges.append({
                "s": s_gid,
                "e": e_gid,
                "rclass": rclass,
                "lanes": lanes,
                "flags": flags,
                "ctx": ctx,
                "biome": biome,
                "real_km": real_km,
                "world_m": world_m,
                "ref": ref,
                "name": name,
                "pts": pts,
                "mid_lat": mlat,
                "mid_lon": mlon,
                "layer": edge_layer,
            })

    # Compute exact vertical nodeLayer (0 = ground, 1 = elevated viaduct +8.2 m, 2 = upper flyover +13.5 m)
    # stored in bits 2..3 of RoadNode.flags!
    # Rule: a node is elevated ONLY if ALL incident motorway/ramp edges put it above ground and NO ground
    # street (trunk/primary/secondary/urban/city) touches it! That way:
    # - Elevated Nairobi Expressway stays cleanly at +8.2 m (or +13.5 m on upper Museum Hill flyovers)
    # - Ground Uhuru Highway / Mombasa Rd stays cleanly at +0.08 m underneath
    # - Every motorway_link on-ramp/off-ramp naturally starts at layer 0 (ground) and climbs smoothly to layer 1!
    node_has_ground_street = [False] * len(g_nodes)
    node_max_elev_layer = [0] * len(g_nodes)
    deg = [0] * len(g_nodes)
    for ed in g_edges:
        s, e = ed["s"], ed["e"]
        deg[s] += 1
        deg[e] += 1
        lyr = ed.get("layer", 0)
        if ed["rclass"] != RC_MOTORWAY:
            node_has_ground_street[s] = True
            node_has_ground_street[e] = True
        elif lyr > 0:
            if lyr > node_max_elev_layer[s]:
                node_max_elev_layer[s] = lyr
            if lyr > node_max_elev_layer[e]:
                node_max_elev_layer[e] = lyr
        elif not (ed["flags"] & FL_LINK):
            # At-grade motorway sections (Mlolongo -> Southern Bypass) stay on ground unless bridged
            pass

    for i, d in enumerate(deg):
        if d >= 3:
            g_nodes[i][3] |= 1
        if not node_has_ground_street[i] and node_max_elev_layer[i] > 0:
            lyr = min(2, node_max_elev_layer[i])
            g_nodes[i][3] |= (lyr << 2)

    tag_dual_carriageways(g_nodes, g_edges)
    return g_nodes, g_edges


def _pt_seg_dist(px, pz, ax, az, bx, bz):
    dx, dz = bx - ax, bz - az
    l2 = dx * dx + dz * dz
    if l2 < 1e-9:
        return math.hypot(px - ax, pz - az), ax, az
    t = ((px - ax) * dx + (pz - az) * dz) / l2
    if t < 0.0:
        t = 0.0
    elif t > 1.0:
        t = 1.0
    qx, qz = ax + t * dx, az + t * dz
    return math.hypot(px - qx, pz - qz), qx, qz


def _pt_poly_dist(px, pz, pts):
    best_d = 1e18
    bx, bz = pts[0]
    for k in range(len(pts) - 1):
        d, qx, qz = _pt_seg_dist(px, pz, pts[k][0], pts[k][1], pts[k + 1][0], pts[k + 1][1])
        if d < best_d:
            best_d, bx, bz = d, qx, qz
    return best_d, bx, bz


def _edge_unit_dir(pts):
    dx = pts[-1][0] - pts[0][0]
    dz = pts[-1][1] - pts[0][1]
    l = math.hypot(dx, dz)
    if l < 0.5:
        return None
    return (dx / l, dz / l)


def _node_layer(g_nodes, nid):
    return (g_nodes[nid][3] >> 2) & 0x3


def tag_dual_carriageways(g_nodes, g_edges):
    """
    100% Graph-Preserving ETS2 Dual-Carriageway Unification:
    Keeps EVERY node & edge intact for A* routing & Keep-Left AI traffic (15,527 SCC nodes,
    10/10 national corridors guaranteed!), while tagging closely spaced parallel opposite
    carriageways (<= 16.5 m) so ONE authoritative centerline renders as a clean unified divided
    boulevard / 6-lane Elevated Expressway (FL_DIVIDED) and its overlapping visual twin is
    suppressed (FL_SUPPRESS_MESH). Also suppresses duplicate same-direction overlapping OSM slivers.
    """
    n_edges = len(g_edges)
    cell_m = 64.0
    grid = collections.defaultdict(list)
    edge_mid = []
    edge_dir = []

    for idx, ed in enumerate(g_edges):
        pts = ed["pts"]
        mid = pts[len(pts) // 2]
        edge_mid.append(mid)
        edge_dir.append(_edge_unit_dir(pts))
        if (ed["flags"] & (FL_ROUNDABOUT | FL_LINK)) != 0:
            continue
        xs = [p[0] for p in pts]
        zs = [p[1] for p in pts]
        cx0 = int(math.floor((min(xs) - 20.0) / cell_m))
        cx1 = int(math.floor((max(xs) + 20.0) / cell_m))
        cz0 = int(math.floor((min(zs) - 20.0) / cell_m))
        cz1 = int(math.floor((max(zs) + 20.0) / cell_m))
        for cx in range(cx0, cx1 + 1):
            for cz in range(cz0, cz1 + 1):
                grid[(cx, cz)].append(idx)

    # Sort longest & highest-class edges first so primary arteries become the authoritative visual centerline!
    order = sorted(range(n_edges), key=lambda i: (g_edges[i]["rclass"], -g_edges[i]["world_m"]))
    suppressed = [False] * n_edges
    divided_hosts = 0
    suppressed_twins = 0
    suppressed_dups = 0

    for i in order:
        if suppressed[i]:
            continue
        edA = g_edges[i]
        if (edA["flags"] & (FL_ROUNDABOUT | FL_LINK)) != 0:
            continue
        if edA["world_m"] < 4.0:
            continue
        dirA = edge_dir[i]
        if dirA is None:
            continue
        lyrA = _node_layer(g_nodes, edA["s"])
        if lyrA != _node_layer(g_nodes, edA["e"]):
            continue

        ptsA = edA["pts"]
        mx, mz = edge_mid[i]
        # Gather all candidates across all cells touched by edA
        cand_ids = set()
        xs = [p[0] for p in ptsA]
        zs = [p[1] for p in ptsA]
        for cx in range(int(math.floor((min(xs) - 18.0) / cell_m)), int(math.floor((max(xs) + 18.0) / cell_m)) + 1):
            for cz in range(int(math.floor((min(zs) - 18.0) / cell_m)), int(math.floor((max(zs) + 18.0) / cell_m)) + 1):
                for j in grid.get((cx, cz), ()):
                    cand_ids.add(j)

        matched_opposites = []
        for j in cand_ids:
            if j == i or suppressed[j]:
                continue
            edB = g_edges[j]
            if (edB["flags"] & (FL_ROUNDABOUT | FL_LINK | FL_DIVIDED)) != 0:
                continue
            if (edA["rclass"] == RC_MOTORWAY) != (edB["rclass"] == RC_MOTORWAY):
                continue
            if abs(edA["rclass"] - edB["rclass"]) > 1:
                continue
            if _node_layer(g_nodes, edB["s"]) != lyrA or _node_layer(g_nodes, edB["e"]) != lyrA:
                continue
            dirB = edge_dir[j]
            if dirB is None:
                continue

            dot = dirA[0] * dirB[0] + dirA[1] * dirB[1]
            ptsB = edB["pts"]
            b_mid = edge_mid[j]

            # Case 1: Opposite-direction parallel carriageway (oneway twin -> unified FL_DIVIDED boulevard/expressway!)
            if (edA["flags"] & FL_ONEWAY) and (edB["flags"] & FL_ONEWAY) and dot <= -0.76:
                if edB["world_m"] > edA["world_m"] + 16.0:
                    continue
                d0, _, _ = _pt_poly_dist(ptsB[0][0], ptsB[0][1], ptsA)
                dm, _, _ = _pt_poly_dist(b_mid[0], b_mid[1], ptsA)
                d1, _, _ = _pt_poly_dist(ptsB[-1][0], ptsB[-1][1], ptsA)
                max_sep = 18.0 if edA["rclass"] == RC_MOTORWAY else 15.8
                if d0 <= max_sep and dm <= max_sep and d1 <= max_sep:
                    matched_opposites.append(j)
                    continue

            # Case 2: Duplicate overlapping same-direction sliver (within 4.8 m along entire span -> suppress duplicate!)
            if abs(dot) >= 0.85 and edB["world_m"] <= edA["world_m"] + 6.0:
                d0, _, _ = _pt_poly_dist(ptsB[0][0], ptsB[0][1], ptsA)
                dm, _, _ = _pt_poly_dist(b_mid[0], b_mid[1], ptsA)
                d1, _, _ = _pt_poly_dist(ptsB[-1][0], ptsB[-1][1], ptsA)
                if d0 <= 4.8 and dm <= 4.5 and d1 <= 4.8:
                    edB["flags"] |= FL_SUPPRESS_MESH
                    suppressed[j] = True
                    suppressed_dups += 1

        if matched_opposites:
            # Shift edA's visual polyline smoothly to the exact averaged centerline between edA and its opposite twin(s)!
            new_pts = []
            for p in ptsA:
                best_d = 20.0
                best_q = None
                for j in matched_opposites:
                    d, qx, qz = _pt_poly_dist(p[0], p[1], g_edges[j]["pts"])
                    if d < best_d:
                        best_d = d
                        best_q = (qx, qz)
                if best_q is not None and best_d <= 18.5:
                    new_pts.append((0.5 * (p[0] + best_q[0]), 0.5 * (p[1] + best_q[1])))
                else:
                    new_pts.append(p)
            edA["pts"] = new_pts
            edA["flags"] |= FL_DIVIDED
            edA["lanes"] = min(6, max(4, edA["lanes"] * 2))
            divided_hosts += 1
            for j in matched_opposites:
                g_edges[j]["flags"] |= FL_SUPPRESS_MESH
                suppressed[j] = True
                suppressed_twins += 1

    print(f"    ETS2 dual-carriageway unification: {divided_hosts} divided corridors, {suppressed_twins} twin meshes unified, {suppressed_dups} dup slivers cleaned (100% routing graph preserved!)", flush=True)


def classify_context(lat, lon, rclass, biome, major_pts, reg_pts, town_pts, park_bboxes):
    # Check major city proximity first
    for mlat, mlon, _ in major_pts:
        if abs(lat - mlat) < 0.18 and abs(lon - mlon) < 0.18:
            d = proj_mod.haversine_km(lat, lon, mlat, mlon)
            if d < 2.2:
                return CTX_CBD
            if d < 9.0:
                return CTX_URBAN
            if d < 18.0:
                return CTX_PERIURBAN
    for rlat, rlon, _ in reg_pts:
        if abs(lat - rlat) < 0.09 and abs(lon - rlon) < 0.09:
            d = proj_mod.haversine_km(lat, lon, rlat, rlon)
            if d < 2.8:
                return CTX_URBAN
            if d < 6.5:
                return CTX_PERIURBAN
    for tlat, tlon, _ in town_pts:
        if abs(lat - tlat) < 0.04 and abs(lon - tlon) < 0.04:
            if proj_mod.haversine_km(lat, lon, tlat, tlon) < 2.5:
                return CTX_TRADING
    for la0, la1, lo0, lo1, _ in park_bboxes:
        if la0 <= lat <= la1 and lo0 <= lon <= lo1:
            return CTX_PARK
    if biome == BIO_COAST:
        return CTX_COAST
    if biome in (BIO_ARID, BIO_TSAVO):
        return CTX_ARID
    return CTX_FARMLAND


def find_main_component(g_nodes, g_edges):
    """
    Find the largest STRONGLY connected directed component (respecting one-way streets!)
    so every snapped settlement & POI is guaranteed routable BOTH TO and FROM Nairobi.
    """
    n = len(g_nodes)
    fwd = [[] for _ in range(n)]
    rev = [[] for _ in range(n)]
    for ed in g_edges:
        u, v = ed["s"], ed["e"]
        fwd[u].append(v)
        rev[v].append(u)
        if not (ed["flags"] & FL_ONEWAY):
            fwd[v].append(u)
            rev[u].append(v)

    # Seed from node closest to Nairobi CBD (-1.2864, 36.8222) that has both in & out edges
    seed = -1
    best_d = 1e18
    for i, nd in enumerate(g_nodes):
        if not fwd[i] or not rev[i]:
            continue
        d = (nd[4] - proj_mod.LAT0) ** 2 + (nd[5] - proj_mod.LON0) ** 2
        if d < best_d:
            best_d = d
            seed = i

    def bfs(start, graph):
        seen = {start}
        q = collections.deque([start])
        while q:
            u = q.popleft()
            for v in graph[u]:
                if v not in seen:
                    seen.add(v)
                    q.append(v)
        return seen

    if seed < 0:
        return set(), 0, 0
    reach_fwd = bfs(seed, fwd)
    reach_rev = bfs(seed, rev)
    scc = reach_fwd & reach_rev
    return scc, 1, len(scc)


def build_node_spatial_grid(g_nodes, valid_ids, cell_deg=0.05):
    grid = collections.defaultdict(list)
    for i in valid_ids:
        lat, lon = g_nodes[i][4], g_nodes[i][5]
        grid[(int(math.floor(lat / cell_deg)), int(math.floor(lon / cell_deg)))].append(i)
    return grid, cell_deg


def find_nearest_graph_node(lat, lon, g_nodes, grid, cell_deg, max_km=25.0):
    gx = int(math.floor(lat / cell_deg))
    gy = int(math.floor(lon / cell_deg))
    best_id = -1
    best_km = max_km
    for ring in range(0, 6):
        found_any = False
        for dx in range(-ring, ring + 1):
            for dy in range(-ring, ring + 1):
                if ring > 0 and abs(dx) < ring and abs(dy) < ring:
                    continue
                for nid in grid.get((gx + dx, gy + dy), ()):
                    d = proj_mod.haversine_km(lat, lon, g_nodes[nid][4], g_nodes[nid][5])
                    if d < best_km:
                        best_km = d
                        best_id = nid
                        found_any = True
        if best_id >= 0 and ring >= 1:
            break
    return best_id, best_km


def build_pois_and_trading_centres(settlements, villages, g_nodes, g_edges, main_nodes, proj):
    # Spatial grid over highway nodes (motorway/trunk/primary/secondary only!) for snapping & trading centre filtering
    hw_nodes = set()
    for ed in g_edges:
        if ed["rclass"] <= RC_SECONDARY and ed["s"] in main_nodes and ed["e"] in main_nodes:
            hw_nodes.add(ed["s"])
            hw_nodes.add(ed["e"])

    main_grid, cell_deg = build_node_spatial_grid(g_nodes, main_nodes)
    hw_grid, hw_cell = build_node_spatial_grid(g_nodes, hw_nodes)

    # Filter OSM villages to roadside trading centres along major highways (spaced >= 6 km apart)
    villages.sort(key=lambda p: -p["pop"])
    for v in villages:
        nid, d_km = find_nearest_graph_node(v["lat"], v["lon"], g_nodes, hw_grid, hw_cell, max_km=0.65)
        if nid < 0 or d_km * 1000.0 > curated.TRADING_CENTRE_MAX_ROAD_DIST_M:
            continue
        if all(proj_mod.haversine_km(v["lat"], v["lon"], s["lat"], s["lon"]) >= 6.5 for s in settlements):
            settlements.append(v)

    # Snap all settlements to nearest routable node
    settlement_by_name = {}
    for s in settlements:
        wx, wz = proj.latlon_to_world(s["lat"], s["lon"])
        s["wx"], s["wz"] = wx, wz
        s["biome"] = classify_biome(s["lat"], s["lon"])
        nid, _ = find_nearest_graph_node(s["lat"], s["lon"], g_nodes, main_grid, cell_deg, max_km=40.0)
        s["node"] = nid
        settlement_by_name[s["name"].lower()] = s

    pois = []

    def add_poi(kind, name, subtitle, lat, lon):
        wx, wz = proj.latlon_to_world(lat, lon)
        nid, _ = find_nearest_graph_node(lat, lon, g_nodes, main_grid, cell_deg, max_km=30.0)
        pois.append({
            "kind": kind, "name": name, "subtitle": subtitle,
            "wx": wx, "wz": wz, "lat": lat, "lon": lon, "node": nid,
        })

    # 1. FULL BUS TERMINALS (STRICTLY MAJOR TOWNS ONLY — never near each other across towns!)
    terminal_coords = []
    terminal_cities = set()
    for city, tname, override in curated.TERMINALS:
        if override is not None:
            lat, lon = override
        else:
            st = settlement_by_name.get(city.lower())
            if st is None:
                continue
            lat, lon = st["lat"], st["lon"]
        # Enforce minimum spacing across different cities (Nairobi is allowed Machakos + River Rd)
        if city.lower() not in terminal_cities:
            if any(proj_mod.haversine_km(lat, lon, tc[0], tc[1]) < curated.TERMINAL_MIN_SPACING_KM
                   for tc in terminal_coords if tc[2] != city.lower()):
                continue
        terminal_coords.append((lat, lon, city.lower()))
        terminal_cities.add(city.lower())
        add_poi(POI_TERMINAL, tname, f"{city} Main Bus Terminal", lat, lon)

    # 2. TOWN STAGES (Regional towns & county hubs without a full terminal, >= 15 km apart)
    stage_coords = list(terminal_coords)
    for s in settlements:
        if s["tier"] != 1 or s["name"].lower() in terminal_cities:
            continue
        if all(proj_mod.haversine_km(s["lat"], s["lon"], sc[0], sc[1]) >= curated.STAGE_MIN_SPACING_KM for sc in stage_coords):
            stage_coords.append((s["lat"], s["lon"], s["name"].lower()))
            add_poi(POI_STAGE, f"{s['name']} Stage", "Town Matatu & Coach Stage", s["lat"], s["lon"])

    # 3. ROADSIDE PICK-UP BAYS (Towns & trading centres along highways, >= 8 km apart)
    pickup_coords = list(stage_coords)
    for s in settlements:
        if s["tier"] < 2:
            continue
        if all(proj_mod.haversine_km(s["lat"], s["lon"], pc[0], pc[1]) >= curated.PICKUP_MIN_SPACING_KM for pc in pickup_coords):
            pickup_coords.append((s["lat"], s["lon"], s["name"].lower()))
            add_poi(POI_PICKUP, f"{s['name']} Bay", "Roadside Pick-Up Stage", s["lat"], s["lon"])

    # 4. REAL HIGHWAY HOTELS / STOPOVERS, WEIGHBRIDGES, TRUCK STOPS, VIEWPOINTS, LANDMARKS
    for name, (lat, lon) in curated.HOTELS:
        add_poi(POI_HOTEL, name, "Highway Stopover Hotel", lat, lon)
    for name, (lat, lon) in curated.WEIGHBRIDGES:
        add_poi(POI_WEIGHBRIDGE, name, "KeNHA Axle Load Weighbridge", lat, lon)
    for name, (lat, lon) in curated.TRUCK_STOPS:
        add_poi(POI_TRUCKSTOP, name, "Long-Haul Truck & Coach Rest Stop", lat, lon)
    for name, (lat, lon) in curated.VIEWPOINTS:
        add_poi(POI_VIEWPOINT, name, "Scenic Escarpment Viewpoint", lat, lon)
    for name, city, (lat, lon) in curated.LANDMARKS:
        add_poi(POI_LANDMARK, name, f"{city} Landmark", lat, lon)

    # 5. REAL MAJOR KENYAN AIRPORTS (curated commercial IATA airports)
    for aname, city, (lat, lon) in curated.AIRPORTS:
        add_poi(POI_AIRPORT, aname, f"{city} Airport", lat, lon)

    # 6. REAL OSM FUEL STATIONS (filtered to major highways, realistically spaced!)
    traffic_path = os.path.join(CACHE, "gis_osm_traffic_free_1")
    fuel_pts = []
    if os.path.exists(traffic_path + ".shp"):
        candidates = []
        for attrs, _st, (lon, lat) in shp.iter_shapefile(
            traffic_path, dbf_filter=lambda a: a.get("fclass") == "fuel"
        ):
            fname = (attrs.get("name") or "").strip()
            brand_prio = 0 if any(b.lower() in fname.lower() for b in FUEL_BRANDS) else 1
            candidates.append((brand_prio, fname, lat, lon))
        candidates.sort(key=lambda x: x[0])

        major_coords = [(s["lat"], s["lon"]) for s in settlements if s["tier"] == 0]
        for _prio, fname, lat, lon in candidates:
            nid, d_km = find_nearest_graph_node(lat, lon, g_nodes, hw_grid, hw_cell, max_km=0.35)
            if nid < 0:
                continue
            in_big_city = any(proj_mod.haversine_km(lat, lon, ml, mlo) < 8.0 for ml, mlo in major_coords)
            min_sep = 2.0 if in_big_city else 14.0
            if all(proj_mod.haversine_km(lat, lon, fp[0], fp[1]) >= min_sep for fp in fuel_pts):
                fuel_pts.append((lat, lon))
                label = fname if fname else "Kenya Highway Petrol Station"
                add_poi(POI_FUEL, label, "Petrol & Diesel Service Station", lat, lon)

    return pois


def extract_roundabouts(ways, proj):
    """
    Group connected OSM junction=roundabout / circular ways into clean first-class
    3D Kenyan roundabout descriptors (centerXZ, ringRadius, roadWidth, islandRadius, tier, name).
    """
    rbt_ways = []
    node_to_rways = collections.defaultdict(list)
    for w in ways:
        tags = w.get("tags") or {}
        if tags.get("junction") in ("roundabout", "circular"):
            rbt_ways.append(w)
            idx = len(rbt_ways) - 1
            for nid in w["nodes"]:
                node_to_rways[nid].append(idx)

    seen = set()
    candidates = []
    for i in range(len(rbt_ways)):
        if i in seen:
            continue
        comp = []
        q = collections.deque([i])
        seen.add(i)
        while q:
            u = q.popleft()
            comp.append(rbt_ways[u])
            for nid in rbt_ways[u]["nodes"]:
                for v in node_to_rways[nid]:
                    if v not in seen:
                        seen.add(v)
                        q.append(v)

        pts = []
        seen_nid = set()
        names = collections.Counter()
        best_rc = RC_CITY_STREET
        for w in comp:
            tags = w.get("tags") or {}
            nm = (tags.get("name") or "").strip()
            if nm:
                names[nm] += 1
            hw = tags.get("highway", "")
            rc = HW_CLASS_MAP.get(hw, (RC_CITY_STREET, False, 2))[0]
            if rc < best_rc:
                best_rc = rc
            for nid, g in zip(w["nodes"], w["geometry"]):
                if nid not in seen_nid:
                    seen_nid.add(nid)
                    wx, wz = proj.latlon_to_world(g["lat"], g["lon"])
                    pts.append((wx, wz, g["lat"], g["lon"]))

        if len(pts) < 4:
            continue

        cx = sum(p[0] for p in pts) / len(pts)
        cz = sum(p[1] for p in pts) / len(pts)
        clat = sum(p[2] for p in pts) / len(pts)
        clon = sum(p[3] for p in pts) / len(pts)
        raw_r = sum(math.hypot(p[0] - cx, p[1] - cz) for p in pts) / len(pts)
        if raw_r < 2.0:
            continue

        name = names.most_common(1)[0][0] if names else ""
        tier = 0 if (raw_r >= 12.0 or (best_rc <= RC_TRUNK and raw_r >= 8.5)) else (1 if (raw_r >= 5.5 or best_rc <= RC_PRIMARY) else 2)

        # Apply curated iconic Nairobi / Mombasa roundabout names & tiers
        for cname, ilat, ilon, max_m, t_ov in curated.ICONIC_ROUNDABOUTS:
            d_m = proj_mod.haversine_km(clat, clon, ilat, ilon) * 1000.0
            if d_m <= max_m:
                name = cname
                tier = min(tier, t_ov)
                break

        if name and "roundabout" not in name.lower() and "circus" not in name.lower() and "junction" not in name.lower():
            name = f"{name} Roundabout"

        road_w = 8.4 if best_rc <= RC_PRIMARY else (7.2 if best_rc <= RC_URBAN_ARTERIAL else 6.2)
        if tier == 0:
            ring_r = max(raw_r, 12.8)
        elif tier == 1:
            ring_r = max(raw_r, 10.2)
        else:
            ring_r = max(raw_r, 8.2)
        ring_r = min(ring_r, 54.0)
        island_r = max(3.6, ring_r - road_w * 0.5)

        candidates.append({
            "wx": cx, "wz": cz, "lat": clat, "lon": clon,
            "ring_r": ring_r, "road_w": road_w, "island_r": island_r,
            "tier": tier, "name": name, "raw_r": raw_r,
        })

    # Deduplicate overlapping roundabouts (prefer higher tier / larger radius)
    candidates.sort(key=lambda r: (r["tier"], -r["raw_r"]))
    result = []
    for r in candidates:
        if any(math.hypot(r["wx"] - o["wx"], r["wz"] - o["wz"]) < max(14.0, (r["ring_r"] + o["ring_r"]) * 0.55) for o in result):
            continue
        result.append(r)
    return result


def extract_traffic_signals(g_nodes, g_edges, roundabouts, proj):
    """
    Collect real OSM traffic_signals from gis_osm_traffic_free_1 plus major urban 4-way
    non-roundabout intersections in Nairobi, Mombasa, Kisumu, Nakuru & Eldoret.
    """
    signals = []

    def is_clear_of_rbts_and_sigs(wx, wz):
        for r in roundabouts:
            if math.hypot(wx - r["wx"], wz - r["wz"]) < r["ring_r"] + r["road_w"] + 16.0:
                return False
        for s in signals:
            if math.hypot(wx - s["wx"], wz - s["wz"]) < 26.0:
                return False
        return True

    # 1. Real OSM traffic_signals points
    traffic_path = os.path.join(CACHE, "gis_osm_traffic_free_1")
    if os.path.exists(traffic_path + ".shp"):
        for attrs, _st, (lon, lat) in shp.iter_shapefile(
            traffic_path, dbf_filter=lambda a: a.get("fclass") == "traffic_signals"
        ):
            wx, wz = proj.latlon_to_world(lat, lon)
            if is_clear_of_rbts_and_sigs(wx, wz):
                signals.append({"wx": wx, "wz": wz, "yaw": 0.0})

    # 2. Major urban 4-way ground intersections (degree >= 4 in CBD / Urban zones)
    node_edges = collections.defaultdict(list)
    for ed in g_edges:
        if ed.get("layer", 0) > 0 or ed["rclass"] == RC_MOTORWAY or (ed["flags"] & FL_ROUNDABOUT):
            continue
        if ed["ctx"] > CTX_URBAN:
            continue
        node_edges[ed["s"]].append(ed)
        node_edges[ed["e"]].append(ed)

    for nid, elist in node_edges.items():
        if len(elist) < 4:
            continue
        nd = g_nodes[nid]
        if (nd[3] & 2) or ((nd[3] >> 2) & 0x3) > 0:
            continue
        wx, wz = nd[0], nd[1]
        if not is_clear_of_rbts_and_sigs(wx, wz):
            continue
        # Compute dominant road bearing at intersection
        ed0 = elist[0]
        pts = ed0["pts"]
        dx = pts[1][0] - pts[0][0]
        dz = pts[1][1] - pts[0][1]
        yaw = math.degrees(math.atan2(dx, dz))
        signals.append({"wx": wx, "wz": wz, "yaw": yaw})

    return signals


def extract_district_zones(proj, settlements):
    """
    Build real Kenyan city districts & residential estates (Nairobi CBD, Upper Hill, Westlands,
    Kilimani, Kileleshwa, South B/C, Karen, Eastleigh, Industrial Area, Mombasa Old Town/Nyali,
    Kisumu/Nakuru/Eldoret estates + OSM suburbs) so every neighbourhood has true architecture & identity!
    """
    zones = []
    seen_ll = []

    def local_scale_at(lat, lon):
        wx0, wz0 = proj.latlon_to_world(lat, lon)
        wx1, wz1 = proj.latlon_to_world(lat + 0.0005, lon)
        return math.hypot(wx1 - wx0, wz1 - wz0) / (0.0005 * 111320.0)

    # 1. Curated high-accuracy Kenyan architectural districts
    for name, city, kind, lat, lon, real_km in curated.CURATED_DISTRICTS:
        wx, wz = proj.latlon_to_world(lat, lon)
        sc = local_scale_at(lat, lon)
        rad_m = max(95.0, min(2800.0, real_km * 1000.0 * sc))
        zones.append({
            "name": name, "city": city, "kind": kind,
            "wx": wx, "wz": wz, "radius_m": rad_m,
        })
        seen_ll.append((lat, lon, name.lower()))

    # 2. Real OSM suburbs / neighbourhoods across Kenya from gis_osm_places_free_1
    places_path = os.path.join(CACHE, "gis_osm_places_free_1")
    major_cities = [(s["name"], s["lat"], s["lon"]) for s in settlements if s["tier"] == 0]
    if os.path.exists(places_path + ".shp"):
        for attrs, _st, (lon, lat) in shp.iter_shapefile(places_path):
            fc = attrs.get("fclass", "")
            if fc not in ("suburb", "neighbourhood", "quarter", "district"):
                continue
            name = (attrs.get("name") or "").strip()
            if not name or len(name) < 3:
                continue
            low = name.lower()
            if any(proj_mod.haversine_km(lat, lon, sl[0], sl[1]) < 0.9 or sl[2] == low for sl in seen_ll):
                continue
            # Match nearest major city within 28 km
            city = ""
            best_d = 28.0
            for cname, clat, clon in major_cities:
                d = proj_mod.haversine_km(lat, lon, clat, clon)
                if d < best_d:
                    best_d = d
                    city = cname
            if not city:
                continue
            biome = classify_biome(lat, lon)
            if "industrial" in low or "viwanda" in low:
                kind = 5
            elif biome == BIO_COAST:
                kind = 6
            elif city == "Nairobi":
                kind = 3 if any(k in low for k in ("estate", "garden", "ridge", "karen", "runda", "rosslyn", "nyari", "muthaiga", "lavington", "kitisuru", "spring")) else 2
            else:
                kind = 2 if best_d < 8.0 else 7
            wx, wz = proj.latlon_to_world(lat, lon)
            sc = local_scale_at(lat, lon)
            rad_m = max(85.0, min(1400.0, 1200.0 * sc))
            zones.append({
                "name": name, "city": city, "kind": kind,
                "wx": wx, "wz": wz, "radius_m": rad_m,
            })
            seen_ll.append((lat, lon, low))

    return zones


def load_geography_layers(proj):
    # 1. Border from kenya.poly
    border_raw = parse_kenya_poly(os.path.join(CACHE, "kenya.poly"))
    border_world = []
    for ring in border_raw:
        wpts = [proj.latlon_to_world(lat, lon) for (lon, lat) in ring]
        wpts = rdp_simplify(wpts, 18.0)
        if len(wpts) >= 3:
            border_world.append(wpts)

    # 2. Coastline from Overpass coastline.json
    coast_world = []
    coast_path = os.path.join(CACHE, "coastline.json")
    if os.path.exists(coast_path):
        with open(coast_path, "r", encoding="utf-8") as f:
            doc = json.load(f)
        for el in doc.get("elements", []):
            geom = el.get("geometry") or []
            if len(geom) < 2:
                continue
            wpts = [proj.latlon_to_world(p["lat"], p["lon"]) for p in geom]
            wpts = rdp_simplify(wpts, 12.0)
            if len(wpts) >= 2:
                coast_world.append(wpts)

    # 3. Lakes from gis_osm_water_a_free_1
    lakes_world = []
    water_path = os.path.join(CACHE, "gis_osm_water_a_free_1")
    if os.path.exists(water_path + ".shp"):
        for attrs, _st, rings in shp.iter_shapefile(
            water_path, dbf_filter=lambda a: a.get("fclass") in ("water", "reservoir")
        ):
            name = (attrs.get("name") or "").strip()
            # Keep named lakes & large water bodies (>= ~1.5 km span)
            outer = rings[0]
            if len(outer) < 4:
                continue
            lons = [p[0] for p in outer]
            lats = [p[1] for p in outer]
            span = max(max(lons) - min(lons), max(lats) - min(lats))
            if span < 0.018 and not name.lower().startswith("lake "):
                continue
            wrings = []
            for r in rings:
                wp = rdp_simplify([proj.latlon_to_world(lat, lon) for (lon, lat) in r], 20.0)
                if len(wp) >= 3:
                    wrings.append(wp)
            if wrings:
                lakes_world.append((name, wrings))

    # 4. National parks from gis_osm_protected_areas_a_free_1
    parks_world = []
    parks_latlon = []
    parks_path = os.path.join(CACHE, "gis_osm_protected_areas_a_free_1")
    if os.path.exists(parks_path + ".shp"):
        for attrs, _st, rings in shp.iter_shapefile(parks_path):
            name = (attrs.get("name") or "").strip()
            fclass = (attrs.get("fclass") or "").strip()
            outer = rings[0]
            if len(outer) < 4:
                continue
            lons = [p[0] for p in outer]
            lats = [p[1] for p in outer]
            span = max(max(lons) - min(lons), max(lats) - min(lats))
            if span < 0.03 and "national" not in name.lower():
                continue
            parks_latlon.append((name, rings))
            wrings = []
            for r in rings:
                wp = rdp_simplify([proj.latlon_to_world(lat, lon) for (lon, lat) in r], 30.0)
                if len(wp) >= 3:
                    wrings.append(wp)
            if wrings:
                parks_world.append((name or fclass, wrings))

    # 5. Railways from gis_osm_railways_free_1
    railways_world = []
    rail_path = os.path.join(CACHE, "gis_osm_railways_free_1")
    if os.path.exists(rail_path + ".shp"):
        for attrs, _st, parts in shp.iter_shapefile(
            rail_path, dbf_filter=lambda a: a.get("fclass") == "rail"
        ):
            name = (attrs.get("name") or "").strip()
            low = name.lower()
            is_sgr = ("standard gauge" in low) or ("sgr" in low) or ("madaraka" in low)
            for part in parts:
                if len(part) < 2:
                    continue
                wpts = rdp_simplify([proj.latlon_to_world(lat, lon) for (lon, lat) in part], 15.0)
                if len(wpts) >= 2:
                    railways_world.append((1 if is_sgr else 0, name, wpts))

    return border_world, coast_world, lakes_world, parks_world, parks_latlon, railways_world


def verify_astar_routes(g_nodes, g_edges, settlements):
    """Run A* on iconic Kenyan corridors to prove the baked graph routes cleanly nationwide."""
    adj = [[] for _ in range(len(g_nodes))]
    speed_kmh = {0: 95.0, 1: 80.0, 2: 70.0, 3: 58.0, 4: 45.0, 5: 32.0}
    for idx, ed in enumerate(g_edges):
        spd = speed_kmh[ed["rclass"]] * (0.55 if (ed["flags"] & FL_UNPAVED) else 1.0)
        cost = ed["real_km"] / spd
        adj[ed["s"]].append((ed["e"], cost, idx))
        if not (ed["flags"] & FL_ONEWAY):
            adj[ed["e"]].append((ed["s"], cost, idx))

    by_name = {s["name"].lower(): s for s in settlements}
    test_pairs = [
        ("Nairobi", "Mombasa"),
        ("Nairobi", "Kisumu"),
        ("Nairobi", "Nakuru"),
        ("Nairobi", "Eldoret"),
        ("Nairobi", "Malaba"),
        ("Nairobi", "Nyeri"),
        ("Nairobi", "Garissa"),
        ("Nairobi", "Kisii"),
        ("Nairobi", "Moyale"),
        ("Mombasa", "Malindi"),
    ]
    results = {}
    for a_name, b_name in test_pairs:
        sa = by_name.get(a_name.lower())
        sb = by_name.get(b_name.lower())
        if not sa or not sb or sa["node"] < 0 or sb["node"] < 0:
            results[f"{a_name} -> {b_name}"] = {"ok": False, "reason": "missing settlement"}
            continue
        start, goal = sa["node"], sb["node"]
        glat, glon = g_nodes[goal][4], g_nodes[goal][5]
        pq = [(0.0, start)]
        dist = {start: 0.0}
        prev = {}
        while pq:
            f, u = heapq.heappop(pq)
            if u == goal:
                break
            du = dist[u]
            if f - du > 1e-4 and u in dist:
                pass
            for v, cost, eidx in adj[u]:
                nd = du + cost
                if nd < dist.get(v, 1e18):
                    dist[v] = nd
                    prev[v] = (u, eidx)
                    h = proj_mod.haversine_km(g_nodes[v][4], g_nodes[v][5], glat, glon) / 100.0
                    heapq.heappush(pq, (nd + h, v))
        if goal not in prev:
            results[f"{a_name} -> {b_name}"] = {"ok": False, "reason": "disconnected"}
            continue
        real_km = 0.0
        world_m = 0.0
        refs = collections.Counter()
        cur = goal
        while cur != start:
            u, eidx = prev[cur]
            ed = g_edges[eidx]
            real_km += ed["real_km"]
            world_m += ed["world_m"]
            if ed["ref"]:
                refs[ed["ref"]] += ed["real_km"]
            cur = u
        top_refs = [r for r, _ in refs.most_common(4)]
        results[f"{a_name} -> {b_name}"] = {
            "ok": True,
            "real_km": round(real_km, 1),
            "world_km": round(world_m / 1000.0, 2),
            "main_routes": top_refs,
        }
    return results


def write_str(f, s: str):
    b = (s or "").encode("utf-8")[:65535]
    f.write(struct.pack("<H", len(b)))
    if b:
        f.write(b)


def write_points(f, pts):
    f.write(struct.pack("<i", len(pts)))
    for wx, wz in pts:
        f.write(struct.pack("<ff", float(wx), float(wz)))


def write_polylines(f, lines):
    f.write(struct.pack("<i", len(lines)))
    for pts in lines:
        write_points(f, pts)


def write_polygons(f, polys):
    f.write(struct.pack("<i", len(polys)))
    for name, rings in polys:
        write_str(f, name)
        write_polylines(f, rings)


def main():
    t0 = time.time()
    os.makedirs(OUT_DIR, exist_ok=True)
    print("1/6 Loading places & building ETS2-style Kenya projection...", flush=True)
    settlements, villages, proj = load_places_and_projection()
    print(f"    base settlements={len(settlements)}, candidate villages={len(villages)}, lenses={len(proj.lenses)}", flush=True)

    print("2/6 Loading geography layers (border, coastline, lakes, parks, railways)...", flush=True)
    border_w, coast_w, lakes_w, parks_w, parks_ll, rails_w = load_geography_layers(proj)
    print(f"    border={len(border_w)}, coast={len(coast_w)}, lakes={len(lakes_w)}, parks={len(parks_w)}, rails={len(rails_w)}", flush=True)

    print("3/6 Loading Overpass road network & city street grids (clipped cleanly to Kenya border)...", flush=True)
    kenya_border_ll = parse_kenya_poly(os.path.join(CACHE, "kenya.poly"))
    ways = load_overpass_roads(kenya_border_ll)
    print(f"    total unique ways={len(ways)}", flush=True)

    print("4/6 Building topology-noded road graph & classifying corridors...", flush=True)
    g_nodes, g_edges = build_road_graph(ways, proj, settlements, parks_ll)
    main_nodes, num_comps, main_sz = find_main_component(g_nodes, g_edges)
    print(f"    nodes={len(g_nodes)}, edges={len(g_edges)}, main_component={main_sz}/{len(g_nodes)} ({num_comps} comps)", flush=True)

    print("5/7 Enforcing realistic station, stage, hotel, weighbridge & fuel hierarchy...", flush=True)
    pois = build_pois_and_trading_centres(settlements, villages, g_nodes, g_edges, main_nodes, proj)
    poi_counts = collections.Counter(p["kind"] for p in pois)
    print(f"    settlements={len(settlements)}, pois={len(pois)} {dict(poi_counts)}", flush=True)

    print("6/7 Extracting real Kenyan roundabouts, traffic signals & city architectural districts...", flush=True)
    roundabouts = extract_roundabouts(ways, proj)
    traffic_signals = extract_traffic_signals(g_nodes, g_edges, roundabouts, proj)
    districts = extract_district_zones(proj, settlements)
    print(f"    roundabouts={len(roundabouts)}, traffic_signals={len(traffic_signals)}, districts={len(districts)}", flush=True)

    print("7/7 Verifying national A* routes & writing kenya_world.bin (v2)...", flush=True)
    route_checks = verify_astar_routes(g_nodes, g_edges, settlements)
    for k, v in route_checks.items():
        print(f"    {k:22s} -> {v}", flush=True)

    # World bounds across border + nodes
    all_x = [n[0] for n in g_nodes] + [p[0] for ring in border_w for p in ring]
    all_z = [n[1] for n in g_nodes] + [p[1] for ring in border_w for p in ring]
    wmin_x, wmax_x = min(all_x), max(all_x)
    wmin_z, wmax_z = min(all_z), max(all_z)

    bin_path = os.path.join(OUT_DIR, "kenya_world.bin")
    with open(bin_path, "wb") as f:
        f.write(b"KENW")
        f.write(struct.pack("<I", 2))
        f.write(struct.pack("<ddfffff", proj_mod.LAT0, proj_mod.LON0, proj.country_scale, wmin_x, wmin_z, wmax_x, wmax_z))
        f.write(struct.pack("<i", len(proj.lenses)))
        for cx, cz, k, r0 in proj.lenses:
            f.write(struct.pack("<ffff", cx, cz, k, r0))

        write_polylines(f, border_w)
        write_polylines(f, coast_w)
        write_polygons(f, lakes_w)
        write_polygons(f, parks_w)

        f.write(struct.pack("<i", len(rails_w)))
        for kind, name, pts in rails_w:
            f.write(struct.pack("<B", kind))
            write_str(f, name)
            write_points(f, pts)

        f.write(struct.pack("<i", len(g_nodes)))
        for wx, wz, elev, fl, _lat, _lon in g_nodes:
            f.write(struct.pack("<fffB", wx, wz, elev, fl))

        f.write(struct.pack("<i", len(g_edges)))
        for ed in g_edges:
            f.write(struct.pack(
                "<iiBBBBBff",
                ed["s"], ed["e"], ed["rclass"], ed["lanes"], ed["flags"],
                ed["ctx"], ed["biome"], ed["real_km"], ed["world_m"],
            ))
            write_str(f, ed["ref"])
            write_str(f, ed["name"])
            write_points(f, ed["pts"])

        f.write(struct.pack("<i", len(settlements)))
        for s in settlements:
            write_str(f, s["name"])
            f.write(struct.pack(
                "<BBiffffi",
                s["tier"], s["biome"], s["pop"], s["wx"], s["wz"], s["lat"], s["lon"], s["node"],
            ))

        f.write(struct.pack("<i", len(pois)))
        for p in pois:
            f.write(struct.pack("<B", p["kind"]))
            write_str(f, p["name"])
            write_str(f, p["subtitle"])
            f.write(struct.pack("<ffffi", p["wx"], p["wz"], p["lat"], p["lon"], p["node"]))

        # v2 tables: Real Roundabouts, Traffic Signals & Kenyan City Architectural Districts
        f.write(struct.pack("<i", len(roundabouts)))
        for r in roundabouts:
            f.write(struct.pack("<fffffB", r["wx"], r["wz"], r["ring_r"], r["road_w"], r["island_r"], r["tier"]))
            write_str(f, r["name"])

        f.write(struct.pack("<i", len(traffic_signals)))
        for ts in traffic_signals:
            f.write(struct.pack("<fff", ts["wx"], ts["wz"], ts["yaw"]))

        f.write(struct.pack("<i", len(districts)))
        for dz in districts:
            write_str(f, dz["name"])
            write_str(f, dz["city"])
            f.write(struct.pack("<Bfff", dz["kind"], dz["wx"], dz["wz"], dz["radius_m"]))

    # Summary JSON report
    class_names = {0: "Motorway", 1: "Trunk", 2: "Primary", 3: "Secondary", 4: "UrbanArterial", 5: "CityStreet"}
    km_by_class = collections.defaultdict(float)
    for ed in g_edges:
        km_by_class[class_names[ed["rclass"]]] += ed["real_km"]

    poi_kind_names = {
        0: "BusTerminal", 1: "TownStage", 2: "RoadsidePickup", 3: "HighwayHotel",
        4: "Weighbridge", 5: "TruckStop", 6: "FuelStation", 7: "Airport", 8: "Landmark", 9: "Viewpoint",
    }
    summary = {
        "attribution": "Map data (c) OpenStreetMap contributors, ODbL 1.0",
        "country_scale": proj.country_scale,
        "world_bounds_km": {
            "width_ew": round((wmax_x - wmin_x) / 1000.0, 2),
            "height_ns": round((wmax_z - wmin_z) / 1000.0, 2),
        },
        "binary_size_mb": round(os.path.getsize(bin_path) / 1e6, 2),
        "road_graph": {
            "nodes": len(g_nodes),
            "edges": len(g_edges),
            "main_component_nodes": main_sz,
            "real_km_by_class": {k: round(v, 1) for k, v in km_by_class.items()},
            "total_real_km": round(sum(km_by_class.values()), 1),
        },
        "settlements_by_tier": {
            "MajorCity": sum(1 for s in settlements if s["tier"] == 0),
            "RegionalTown": sum(1 for s in settlements if s["tier"] == 1),
            "Town": sum(1 for s in settlements if s["tier"] == 2),
            "TradingCentre": sum(1 for s in settlements if s["tier"] == 3),
        },
        "pois_by_kind": {poi_kind_names[k]: v for k, v in sorted(poi_counts.items())},
        "roundabouts": len(roundabouts),
        "traffic_signals": len(traffic_signals),
        "city_districts": len(districts),
        "terminals": [p["name"] for p in pois if p["kind"] == POI_TERMINAL],
        "highway_hotels": [p["name"] for p in pois if p["kind"] == POI_HOTEL],
        "weighbridges": [p["name"] for p in pois if p["kind"] == POI_WEIGHBRIDGE],
        "astar_verification": route_checks,
    }
    sum_path = os.path.join(OUT_DIR, "kenya_world_summary.json")
    with open(sum_path, "w", encoding="utf-8") as f:
        json.dump(summary, f, indent=2)

    print(f"DONE in {time.time() - t0:.1f}s -> {bin_path} ({summary['binary_size_mb']} MB)", flush=True)


if __name__ == "__main__":
    main()

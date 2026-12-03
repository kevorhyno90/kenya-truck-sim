"""
Bakes all cached real OpenStreetMap Nairobi tiles + outer Nairobi highways +
30m AWS Terrarium SRTM DEM into:
  1. KenyaStreetSim/Assets/StreamingAssets/NairobiOSM/nairobi_osm_real.bin
  2. KenyaStreetSim/Assets/StreamingAssets/NairobiOSM/nairobi_osm_summary.json
  3. KenyaStreetSim/Assets/KenyaStreetSim/Materials/NairobiOSM/NairobiOSM_LanduseSplat.png (1024x1024 RGBA)

Projection: True 1:1 local metric tangent plane centered on KICC (-1.28840, 36.82320)
  1 Unity unit = 1 real Nairobi meter!
  Y = SRTM_meters_ASL - 1640.0  (CBD ~ +23m, Upper Hill ~ +58m, Westlands ~ +68m, JKIA ~ -32m)
"""
import glob
import json
import math
import os
import struct
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
TILE_DIR = os.path.join(HERE, "cache", "tiles")
ELEV_PATH = os.path.join(HERE, "cache", "elevation_grid.json")
OLD_CACHE = os.path.join(REPO, "tools", "kenya_osm", "cache")

OUT_DIR = os.path.join(REPO, "KenyaStreetSim", "Assets", "StreamingAssets", "NairobiOSM")
SPLAT_DIR = os.path.join(REPO, "KenyaStreetSim", "Assets", "KenyaStreetSim", "Materials", "NairobiOSM")
os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(SPLAT_DIR, exist_ok=True)

# Origin = KICC, Nairobi CBD
ORIGIN_LAT = -1.28840
ORIGIN_LON = 36.82320
METERS_PER_LAT = 110574.0
METERS_PER_LON = 111320.0 * math.cos(math.radians(ORIGIN_LAT))
ELEV_REF = 1640.0

# World bounding box in Unity meters (covers Kilimani/Westlands to JKIA, Wilson/Nairobi Dam to Muthaiga/Karura)
X_MIN, X_MAX = -4800.0, 13800.0
Z_MIN, Z_MAX = -6200.0, 4600.0


def latlon_to_xz(lat: float, lon: float):
    return (lon - ORIGIN_LON) * METERS_PER_LON, (lat - ORIGIN_LAT) * METERS_PER_LAT


def in_bounds(x: float, z: float, margin: float = 150.0) -> bool:
    return (X_MIN - margin) <= x <= (X_MAX + margin) and (Z_MIN - margin) <= z <= (Z_MAX + margin)


def simplify_dp(pts, eps: float):
    if len(pts) <= 2:
        return pts
    # Iterative Douglas-Peucker to avoid recursion depth issues
    keep = [False] * len(pts)
    keep[0] = keep[-1] = True
    stack = [(0, len(pts) - 1)]
    eps2 = eps * eps
    while stack:
        a, b = stack.pop()
        if b <= a + 1:
            continue
        ax, az = pts[a]
        bx, bz = pts[b]
        dx, dz = bx - ax, bz - az
        l2 = dx * dx + dz * dz
        max_d2 = -1.0
        idx = -1
        for i in range(a + 1, b):
            px, pz = pts[i]
            if l2 < 1e-6:
                d2 = (px - ax) ** 2 + (pz - az) ** 2
            else:
                t = max(0.0, min(1.0, ((px - ax) * dx + (pz - az) * dz) / l2))
                qx, qz = ax + t * dx, az + t * dz
                d2 = (px - qx) ** 2 + (pz - qz) ** 2
            if d2 > max_d2:
                max_d2 = d2
                idx = i
        if max_d2 > eps2 and idx != -1:
            keep[idx] = True
            stack.append((a, idx))
            stack.append((idx, b))
    return [pts[i] for i in range(len(pts)) if keep[i]]


def poly_signed_area(pts):
    a = 0.0
    n = len(pts)
    for i in range(n):
        x0, z0 = pts[i]
        x1, z1 = pts[(i + 1) % n]
        a += x0 * z1 - x1 * z0
    return 0.5 * a


def parse_float(val):
    if not val:
        return None
    s = str(val).strip().lower().replace("m", "").replace("meters", "").strip()
    try:
        return float(s.split()[0].replace(",", "."))
    except Exception:
        return None


def write_png_rgba(path: str, w: int, h: int, rgba_bytes: bytearray):
    def chunk(ctype, data):
        c = ctype + data
        return struct.pack(">I", len(data)) + c + struct.pack(">I", zlib.crc32(c) & 0xFFFFFFFF)

    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    raw = bytearray()
    stride = w * 4
    # Unity Texture2D LoadImage reads PNG top-to-bottom where row 0 is top (V=1 -> z=Z_MAX)
    for y in range(h - 1, -1, -1):
        raw.append(0)
        raw.extend(rgba_bytes[y * stride : (y + 1) * stride])
    idat = zlib.compress(bytes(raw), level=6)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(chunk(b"IHDR", ihdr))
        f.write(chunk(b"IDAT", idat))
        f.write(chunk(b"IEND", b""))


# Hero sculpted landmarks: suppress raw OSM polygon inside these tight radii so our detailed sculpted landmarks shine!
HERO_SUPPRESS = [
    ("KICC",               latlon_to_xz(-1.28860, 36.82315), 52.0),
    ("Britam Tower",       latlon_to_xz(-1.29985, 36.81305), 38.0),
    ("UAP Old Mutual",     latlon_to_xz(-1.29935, 36.81525), 34.0),
    ("Prism Tower",        latlon_to_xz(-1.29740, 36.81480), 28.0),
    ("GTC Westlands",      latlon_to_xz(-1.26980, 36.80545), 72.0),
    ("Hilton Nairobi",     latlon_to_xz(-1.28555, 36.82445), 32.0),
    ("Times Tower",        latlon_to_xz(-1.29025, 36.82410), 34.0),
    ("Nation Centre",      latlon_to_xz(-1.28250, 36.82145), 30.0),
    ("I&M Bank Tower",     latlon_to_xz(-1.28450, 36.82135), 26.0),
    ("National Archives",  latlon_to_xz(-1.28490, 36.82605), 28.0),
    ("Afya Centre",        latlon_to_xz(-1.28770, 36.82765), 26.0),
    ("Railway Station",    latlon_to_xz(-1.29095, 36.82790), 46.0),
    ("All Saints Cath",    latlon_to_xz(-1.28585, 36.81475), 34.0),
    ("Holy Family Bas",    latlon_to_xz(-1.28695, 36.82065), 34.0),
    ("Jamia Mosque",       latlon_to_xz(-1.28365, 36.82050), 32.0),
    ("Nyayo Stadium",      latlon_to_xz(-1.30415, 36.82455), 95.0),
    ("National Museum",    latlon_to_xz(-1.27425, 36.81455), 48.0),
]

ROAD_CLASS_MAP = {
    "motorway": 0,
    "motorway_link": 1,
    "trunk": 2,
    "trunk_link": 3,
    "primary": 4,
    "primary_link": 5,
    "secondary": 6,
    "secondary_link": 6,
    "tertiary": 7,
    "tertiary_link": 7,
    "residential": 8,
    "unclassified": 8,
    "living_street": 8,
    "service": 9,
}


def classify_building(cx: float, cz: float, area: float, tags: dict, way_id: int):
    """Returns (height_m, style_id, has_shopfront) calibrated to real Nairobi neighborhoods."""
    btype = tags.get("building", "yes").lower()
    name = (tags.get("name") or "").lower()
    h = parse_float(tags.get("height"))
    levels = parse_float(tags.get("building:levels"))
    if h is None and levels is not None:
        h = max(3.5, levels * 3.55)

    # Deterministic pseudo-random 0..1 per building ID
    r0 = ((way_id * 2654435761) & 0xFFFF) / 65535.0
    r1 = (((way_id >> 4) * 2246822519) & 0xFFFF) / 65535.0

    # Distance to real Nairobi district centers (in meters from KICC)
    d_cbd      = math.hypot(cx - 120.0,   cz - 240.0)
    d_downtown = math.hypot(cx - 560.0,   cz - 340.0)   # River Rd / Luthuli / OTC / Tom Mboya
    d_upper    = math.hypot(cx + 1000.0,  cz + 1150.0)  # Upper Hill
    d_west     = math.hypot(cx + 2100.0,  cz - 2450.0)  # Westlands
    d_ind      = math.hypot(cx - 1800.0,  cz + 1850.0)  # Industrial Area
    d_gikomba  = math.hypot(cx - 1220.0,  cz - 210.0)   # Gikomba Market
    d_jkia     = math.hypot(cx - 11500.0, cz + 3500.0)  # JKIA

    # Default style & height by real district + OSM tags
    if btype in ("industrial", "warehouse", "manufacture") or d_ind < 1400.0 or (d_gikomba < 340.0 and area < 500.0):
        style = 4  # Godown
        shop = False
        if h is None:
            h = 5.5 + r0 * 5.0 if d_gikomba > 340.0 else 4.2 + r0 * 3.2
    elif d_cbd < 760.0:
        # True dense Nairobi CBD!
        shop = True
        if btype in ("office", "commercial", "hotel", "bank") or area > 420.0:
            style = 0 if (r1 > 0.62 or "tower" in name or "plaza" in name or "bank" in name) else 1
            if h is None:
                h = 20.0 + r0 * 34.0 if area > 350.0 else 14.0 + r0 * 18.0
        else:
            style = 2 if r1 < 0.65 else 1
            if h is None:
                h = 12.0 + r0 * 16.0
    elif d_downtown < 680.0:
        # River Rd / Luthuli / Accra / Ronald Ngala / OTC / Tom Mboya — dense 4-7 story Kenyan arcades!
        style = 2
        shop = True
        if h is None:
            h = 13.0 + r0 * 14.0
    elif d_upper < 850.0:
        # Upper Hill corporate skyscraper ridge!
        style = 0 if r1 > 0.35 else 1
        shop = area > 400.0
        if h is None:
            h = 22.0 + r0 * 44.0 if area > 320.0 else 12.0 + r0 * 20.0
    elif d_west < 1050.0:
        # Westlands corporate/mall/hotel hub!
        style = 0 if (r1 > 0.45 or area > 450.0) else (2 if r1 > 0.2 else 3)
        shop = d_west < 650.0
        if h is None:
            h = 18.0 + r0 * 36.0 if area > 340.0 else 10.0 + r0 * 18.0
    elif d_jkia < 2200.0:
        style = 0 if area > 1200.0 else 4
        shop = False
        if h is None:
            h = 11.0 + r0 * 8.0
    else:
        # Kilimani, Parklands, Ngara, South B/C, Eastleigh, Nairobi West
        if btype in ("commercial", "retail", "supermarket", "mall", "office"):
            style = 2
            shop = True
            if h is None:
                h = 10.0 + r0 * 14.0
        elif btype in ("house", "detached", "bungalow", "residential") and area < 190.0:
            style = 3
            shop = False
            if h is None:
                h = 4.2 + r0 * 4.5
        else:
            style = 3 if r1 < 0.72 else 2
            shop = (style == 2)
            if h is None:
                h = 9.0 + r0 * 15.0 if area > 220.0 else 6.0 + r0 * 8.0

    # Clamp realistic bounds
    h = max(3.6, min(145.0, h))
    return h, style, shop


def rasterize_polygon_set(buf: bytearray, sz: int, pts_xz, r_v: int, g_v: int, b_v: int, a_v: int, expand_px: int = 0):
    if len(pts_xz) < 3:
        return
    ppts = []
    min_y, max_y = sz, -1
    for x, z in pts_xz:
        px = (x - X_MIN) / (X_MAX - X_MIN) * (sz - 1)
        py = (z - Z_MIN) / (Z_MAX - Z_MIN) * (sz - 1)
        ppts.append((px, py))
        iy = int(math.floor(py))
        if iy < min_y: min_y = iy
        if iy > max_y: max_y = iy
    min_y = max(0, min_y - expand_px)
    max_y = min(sz - 1, max_y + expand_px)
    n = len(ppts)
    for y in range(min_y, max_y + 1):
        fy = y + 0.5
        xs = []
        for i in range(n):
            x0, y0 = ppts[i]
            x1, y1 = ppts[(i + 1) % n]
            if (y0 <= fy < y1) or (y1 <= fy < y0):
                t = (fy - y0) / (y1 - y0)
                xs.append(x0 + t * (x1 - x0))
        if len(xs) < 2:
            continue
        xs.sort()
        row_off = y * sz * 4
        for k in range(0, len(xs) - 1, 2):
            ix0 = max(0, int(math.floor(xs[k])) - expand_px)
            ix1 = min(sz - 1, int(math.ceil(xs[k + 1])) + expand_px)
            for x in range(ix0, ix1 + 1):
                o = row_off + x * 4
                buf[o + 0] = r_v
                buf[o + 1] = g_v
                buf[o + 2] = b_v
                buf[o + 3] = a_v


def rasterize_polyline_set(buf: bytearray, sz: int, pts_xz, r_v: int, g_v: int, b_v: int, a_v: int, radius_m: float):
    rx = max(1, int(math.ceil(radius_m / (X_MAX - X_MIN) * sz)))
    rz = max(1, int(math.ceil(radius_m / (Z_MAX - Z_MIN) * sz)))
    r = max(rx, rz)
    r2 = r * r
    for i in range(len(pts_xz) - 1):
        x0, z0 = pts_xz[i]
        x1, z1 = pts_xz[i + 1]
        px0 = (x0 - X_MIN) / (X_MAX - X_MIN) * (sz - 1)
        py0 = (z0 - Z_MIN) / (Z_MAX - Z_MIN) * (sz - 1)
        px1 = (x1 - X_MIN) / (X_MAX - X_MIN) * (sz - 1)
        py1 = (z1 - Z_MIN) / (Z_MAX - Z_MIN) * (sz - 1)
        steps = max(1, int(math.ceil(math.hypot(px1 - px0, py1 - py0))))
        for s in range(steps + 1):
            t = s / steps
            cx = int(round(px0 + (px1 - px0) * t))
            cy = int(round(py0 + (py1 - py0) * t))
            y_lo = max(0, cy - r)
            y_hi = min(sz - 1, cy + r)
            x_lo = max(0, cx - r)
            x_hi = min(sz - 1, cx + r)
            for y in range(y_lo, y_hi + 1):
                dy = y - cy
                ro = y * sz * 4
                for x in range(x_lo, x_hi + 1):
                    dx = x - cx
                    if dx * dx + dy * dy <= r2:
                        o = ro + x * 4
                        buf[o + 0] = r_v
                        buf[o + 1] = g_v
                        buf[o + 2] = b_v
                        buf[o + 3] = a_v


def main():
    elev = json.load(open(ELEV_PATH, encoding="utf-8"))
    print(f"[BAKE] Loaded SRTM grid {elev['nx']}x{elev['nz']} ({elev['min_elev']}..{elev['max_elev']}m)")

    roads = {}       # way_id -> dict
    buildings = {}   # way_id -> dict
    water_polys = {} # way_id -> list[(x,z)]
    waterways = {}   # way_id -> (name, width, pts)
    parks = {}       # way_id -> (kind, name, pts)  kind: 0=park/lawn, 1=forest/wood, 2=golf
    urban_zones = [] # list[pts] for splat map
    runways = {}     # way_id -> (width, name, pts)
    railways = {}    # way_id -> pts
    pois = {}        # node_id -> (kind, name, x, z)

    # 1. Read all downloaded OSM API 0.6 tiles (nodes + ways!)
    tile_files = sorted(glob.glob(os.path.join(TILE_DIR, "*.json")))
    print(f"[BAKE] Parsing {len(tile_files)} real Nairobi OSM tiles...", flush=True)
    for tf in tile_files:
        d = json.load(open(tf, encoding="utf-8"))
        nodes = {}
        for el in d.get("elements", []):
            if el.get("type") == "node":
                nodes[el["id"]] = (el["lat"], el["lon"])
                tags = el.get("tags")
                if tags:
                    name = tags.get("name", "").strip()
                    if not name:
                        continue
                    x, z = latlon_to_xz(el["lat"], el["lon"])
                    if not in_bounds(x, z, 0.0):
                        continue
                    kind = None
                    if tags.get("amenity") == "bus_station" or tags.get("highway") == "bus_stop":
                        kind = 1  # Bus stop/station
                    elif tags.get("amenity") == "marketplace":
                        kind = 2  # Market
                    elif tags.get("shop") in ("supermarket", "mall"):
                        kind = 3  # Supermarket/Mall
                    elif tags.get("amenity") == "fuel":
                        kind = 4  # Fuel station
                    elif tags.get("place") in ("suburb", "neighbourhood", "quarter"):
                        kind = 5  # Suburb/Area name
                    elif tags.get("tourism") in ("attraction", "museum", "hotel") or tags.get("amenity") in ("hospital", "university", "place_of_worship"):
                        kind = 6  # Landmark/Civic
                    if kind is not None:
                        pois[el["id"]] = (kind, name, x, z)

        for el in d.get("elements", []):
            if el.get("type") != "way":
                continue
            tags = el.get("tags")
            if not tags:
                continue
            wid = el["id"]
            nids = el.get("nodes", [])
            pts = []
            for nid in nids:
                ll = nodes.get(nid)
                if ll is not None:
                    pts.append(latlon_to_xz(ll[0], ll[1]))
            if len(pts) < 2:
                continue
            if not any(in_bounds(p[0], p[1], 120.0) for p in pts):
                continue

            # Roads
            hw = tags.get("highway")
            if hw in ROAD_CLASS_MAP and wid not in roads:
                rcls = ROAD_CLASS_MAP[hw]
                # Keep service roads ONLY inside dense CBD/Westlands/Upper Hill/JKIA if short connectors; skip tiny parking stubs
                if rcls == 9:
                    if tags.get("service") in ("parking_aisle", "driveway", "alley"):
                        continue
                spts = simplify_dp(pts, 0.8 if rcls <= 5 else 1.2)
                if len(spts) >= 2:
                    name = tags.get("name") or tags.get("ref") or ""
                    oneway = tags.get("oneway") in ("yes", "1", "true") or rcls in (0, 1) or tags.get("junction") == "roundabout"
                    layer = 0
                    try:
                        layer = int(tags.get("layer", "0"))
                    except Exception:
                        layer = 0
                    is_bridge = tags.get("bridge") in ("yes", "viaduct", "elevated") or layer >= 1
                    is_tunnel = tags.get("tunnel") in ("yes", "building_passage") or layer <= -1
                    is_rbt = tags.get("junction") == "roundabout"
                    is_exp = ("expressway" in name.lower()) or rcls in (0, 1)
                    lanes = 0
                    try:
                        lanes = int(str(tags.get("lanes", "0")).split(";")[0])
                    except Exception:
                        lanes = 0
                    if lanes <= 0:
                        lanes = 2 if oneway else (4 if rcls <= 4 else 2)
                    flags = (1 if oneway else 0) | (2 if is_bridge else 0) | (4 if is_tunnel else 0) | (8 if is_rbt else 0) | (16 if is_exp else 0)
                    roads[wid] = {
                        "id": wid, "name": name, "cls": rcls, "flags": flags,
                        "lanes": max(1, min(6, lanes)), "layer": max(-2, min(3, layer)), "pts": spts,
                    }

            # Buildings (closed polygons)
            if "building" in tags and wid not in buildings and len(pts) >= 4:
                poly = pts[:-1] if (math.hypot(pts[0][0] - pts[-1][0], pts[0][1] - pts[-1][1]) < 0.5) else pts
                if len(poly) >= 3:
                    area = poly_signed_area(poly)
                    if area < 0:
                        poly = list(reversed(poly))
                        area = -area
                    if area >= 28.0:  # Smart urban density LOD: full wall-to-wall CBD/Westlands/Upper Hill, crisp corridor buildings farther out!
                        cx = sum(p[0] for p in poly) / len(poly)
                        cz = sum(p[1] for p in poly) / len(poly)
                        dist_core = math.hypot(cx, cz)
                        dist_west = math.hypot(cx + 2100.0, cz - 2450.0)
                        dist_jkia = math.hypot(cx - 11500.0, cz + 3500.0)
                        min_area = 28.0 if (dist_core < 2400.0 or dist_west < 1100.0) else (85.0 if dist_core < 4800.0 else (140.0 if dist_jkia < 2200.0 else 180.0))
                        if area < min_area:
                            continue
                        # Check hero landmark suppression
                        suppressed = False
                        for _, (hx, hz), hr in HERO_SUPPRESS:
                            if math.hypot(cx - hx, cz - hz) < hr:
                                suppressed = True
                                break
                        if not suppressed:
                            spoly = simplify_dp(poly + [poly[0]], 0.70)[:-1]
                            if len(spoly) >= 3 and len(spoly) <= 20:
                                h, style, shop = classify_building(cx, cz, area, tags, wid)
                                buildings[wid] = {
                                    "id": wid, "h": round(h, 2), "style": style,
                                    "shop": 1 if shop else 0, "cx": cx, "cz": cz, "pts": spoly,
                                }

            # Water polygons (Uhuru Park Lake, Nairobi Dam, ponds)
            if (tags.get("natural") == "water" or tags.get("water") in ("lake", "pond", "reservoir")) and wid not in water_polys and len(pts) >= 4:
                poly = pts[:-1] if math.hypot(pts[0][0] - pts[-1][0], pts[0][1] - pts[-1][1]) < 1.0 else pts
                area = abs(poly_signed_area(poly))
                if area >= 120.0:
                    if poly_signed_area(poly) < 0:
                        poly = list(reversed(poly))
                    water_polys[wid] = simplify_dp(poly + [poly[0]], 1.5)[:-1]

            # Waterways (Nairobi River, Mathare River, Ngong River, Kirichwa)
            ww = tags.get("waterway")
            if ww in ("river", "stream", "canal") and wid not in waterways:
                spts = simplify_dp(pts, 2.5)
                if len(spts) >= 2:
                    w_m = 11.0 if ww == "river" else 6.0
                    waterways[wid] = (tags.get("name", ""), w_m, spts)

            # Parks, forests, golf courses, urban landuse
            leis = tags.get("leisure")
            lu = tags.get("landuse")
            nat = tags.get("natural")
            if len(pts) >= 4 and (leis in ("park", "golf_course", "garden", "nature_reserve", "recreation_ground", "pitch") or lu in ("forest", "grass", "meadow", "recreation_ground", "cemetery") or nat in ("wood", "scrub")):
                if wid not in parks:
                    poly = pts[:-1] if math.hypot(pts[0][0] - pts[-1][0], pts[0][1] - pts[-1][1]) < 1.5 else pts
                    if abs(poly_signed_area(poly)) >= 250.0:
                        kind = 2 if leis == "golf_course" else (1 if (lu == "forest" or nat == "wood" or leis == "nature_reserve") else 0)
                        parks[wid] = (kind, tags.get("name", ""), simplify_dp(poly + [poly[0]], 2.0)[:-1])
            elif len(pts) >= 4 and lu in ("commercial", "retail", "industrial", "residential"):
                poly = pts[:-1] if math.hypot(pts[0][0] - pts[-1][0], pts[0][1] - pts[-1][1]) < 1.5 else pts
                if abs(poly_signed_area(poly)) >= 400.0:
                    urban_zones.append(simplify_dp(poly + [poly[0]], 4.0)[:-1])

            # Aeroways (JKIA & Wilson Runways/Taxiways)
            aero = tags.get("aeroway")
            if aero in ("runway", "taxiway") and wid not in runways:
                spts = simplify_dp(pts, 2.0)
                if len(spts) >= 2:
                    rw_w = 45.0 if aero == "runway" else 18.0
                    runways[wid] = (rw_w, tags.get("ref") or tags.get("name") or aero, spts)

            # Railways
            if tags.get("railway") == "rail" and wid not in railways:
                spts = simplify_dp(pts, 2.5)
                if len(spts) >= 2:
                    railways[wid] = spts

    # 2. Supplement outer corridor highways (Mombasa Rd to JKIA, Thika Rd, Langata Rd, Ngong Rd, Southern Bypass)
    #    from our already-cached Overpass files in tools/kenya_osm/cache/!
    outer_files = [
        os.path.join(OLD_CACHE, "roads_trunk.json"),
        os.path.join(OLD_CACHE, "roads_primary_w.json"),
        os.path.join(OLD_CACHE, "roads_secondary_w.json"),
        os.path.join(OLD_CACHE, "streets_nairobi.json"),
    ]
    added_outer = 0
    for of in outer_files:
        if not os.path.exists(of):
            continue
        d = json.load(open(of, encoding="utf-8"))
        for el in d.get("elements", []):
            wid = el.get("id")
            if wid in roads or el.get("type") != "way":
                continue
            tags = el.get("tags", {})
            hw = tags.get("highway")
            if hw not in ROAD_CLASS_MAP:
                continue
            geom = el.get("geometry")
            if not geom or len(geom) < 2:
                continue
            pts = [latlon_to_xz(g["lat"], g["lon"]) for g in geom]
            # Clip segments inside world bounds
            pts_in = [p for p in pts if in_bounds(p[0], p[1], 120.0)]
            if len(pts_in) < 2:
                continue
            rcls = ROAD_CLASS_MAP[hw]
            if rcls >= 8 and not (-2800 <= pts_in[0][0] <= 3800 and -3200 <= pts_in[0][1] <= 3400):
                continue  # Keep outer map focused on main arteries outside core!
            spts = simplify_dp(pts_in, 1.4)
            if len(spts) < 2:
                continue
            name = tags.get("name") or tags.get("ref") or ""
            oneway = tags.get("oneway") in ("yes", "1", "true") or rcls in (0, 1) or tags.get("junction") == "roundabout"
            layer = 0
            try:
                layer = int(tags.get("layer", "0"))
            except Exception:
                layer = 0
            is_bridge = tags.get("bridge") in ("yes", "viaduct", "elevated") or layer >= 1
            is_tunnel = tags.get("tunnel") in ("yes", "building_passage") or layer <= -1
            is_rbt = tags.get("junction") == "roundabout"
            is_exp = ("expressway" in name.lower()) or rcls in (0, 1)
            lanes = 0
            try:
                lanes = int(str(tags.get("lanes", "0")).split(";")[0])
            except Exception:
                lanes = 0
            if lanes <= 0:
                lanes = 2 if oneway else (4 if rcls <= 4 else 2)
            flags = (1 if oneway else 0) | (2 if is_bridge else 0) | (4 if is_tunnel else 0) | (8 if is_rbt else 0) | (16 if is_exp else 0)
            roads[wid] = {
                "id": wid, "name": name, "cls": rcls, "flags": flags,
                "lanes": max(1, min(6, lanes)), "layer": max(-2, min(3, layer)), "pts": spts,
            }
            added_outer += 1

    print(f"[BAKE] Totals: roads={len(roads)} (+{added_outer} outer), buildings={len(buildings)}, "
          f"waterPolys={len(water_polys)}, waterways={len(waterways)}, parks={len(parks)}, "
          f"runways={len(runways)}, rails={len(railways)}, pois={len(pois)}", flush=True)

    # 3. Rasterize 1024x1024 RGBA OSM Landuse Splat Control Texture (MUTUALLY EXCLUSIVE CLEAN CHANNELS!)
    #    R = Urban Cabro / Paved City Ground, G = Highland Park Grass, B = Red Nairobi Earth, A = Forest/Riparian
    splat_sz = 1024
    splat = bytearray(splat_sz * splat_sz * 4)
    # Default base: natural highland green turf + Nairobi soil
    for i in range(splat_sz * splat_sz):
        splat[i * 4 + 0] = 0
        splat[i * 4 + 1] = 205
        splat[i * 4 + 2] = 50
        splat[i * 4 + 3] = 0

    # 1) Paint urban landuse polygons -> pure crisp Urban Cabro/Concrete ground (ZERO green mud bleed!)
    for poly in urban_zones:
        rasterize_polygon_set(splat, splat_sz, poly, 240, 0, 15, 0, expand_px=1)
    # 2) Paint EVERY real building footprint + apron -> pure Urban Cabro pavement!
    for b in buildings.values():
        rasterize_polygon_set(splat, splat_sz, b["pts"], 255, 0, 0, 0, expand_px=2)
    # 3) Paint paved road corridors -> pure Urban Cabro pavement apron!
    for r in roads.values():
        if r["cls"] <= 8:
            rad = 26.0 if r["cls"] <= 5 else 16.0
            rasterize_polyline_set(splat, splat_sz, r["pts"], 255, 0, 0, 0, rad)
    # 4) Paint real OSM Parks / Golf / Forests cleanly back to rich emerald Park Grass or Forest Floor!
    for kind, pname, poly in parks.values():
        if kind == 1:  # Forest / Arboretum / Karura
            rasterize_polygon_set(splat, splat_sz, poly, 0, 90, 0, 220, expand_px=0)
        else:          # Uhuru Park, Central Park, Golf Clubs, Gardens
            rasterize_polygon_set(splat, splat_sz, poly, 0, 255, 10, 0, expand_px=0)
    # 5) Paint lush riparian banks along all real rivers!
    for _, w_m, pts in waterways.values():
        rasterize_polyline_set(splat, splat_sz, pts, 0, 110, 35, 180, w_m + 12.0)

    splat_path = os.path.join(SPLAT_DIR, "NairobiOSM_LanduseSplat.png")
    write_png_rgba(splat_path, splat_sz, splat_sz, splat)
    print(f"[BAKE] Wrote {splat_path} ({os.path.getsize(splat_path)/1024:.0f} KB)", flush=True)

    # 4. Write compact binary file: nairobi_osm_real.bin
    bin_path = os.path.join(OUT_DIR, "nairobi_osm_real.bin")
    with open(bin_path, "wb") as f:
        def write_str(s: str):
            b = s.encode("utf-8")[:255]
            f.write(struct.pack("<H", len(b)))
            f.write(b)

        # Header
        f.write(b"NBI1")
        f.write(struct.pack("<I", 1))
        f.write(struct.pack("<ffffff", ORIGIN_LAT, ORIGIN_LON, X_MIN, X_MAX, Z_MIN, Z_MAX))
        f.write(struct.pack("<f", ELEV_REF))

        # Section 1: SRTM Elevation Grid
        ex0, ez0 = latlon_to_xz(elev["lat_min"], elev["lon_min"])
        ex1, ez1 = latlon_to_xz(elev["lat_max"], elev["lon_max"])
        f.write(struct.pack("<IIffff", elev["nx"], elev["nz"], ex0, ex1, ez0, ez1))
        f.write(struct.pack(f"<{len(elev['elevations'])}f", *[v - ELEV_REF for v in elev["elevations"]]))

        # Section 2: Roads
        road_list = list(roads.values())
        f.write(struct.pack("<I", len(road_list)))
        for r in road_list:
            write_str(r["name"])
            f.write(struct.pack("<BBBbH", r["cls"], r["flags"], r["lanes"], r["layer"], len(r["pts"])))
            for x, z in r["pts"]:
                f.write(struct.pack("<ff", x, z))

        # Section 3: Buildings
        bldg_list = list(buildings.values())
        f.write(struct.pack("<I", len(bldg_list)))
        for b in bldg_list:
            f.write(struct.pack("<fBBH", b["h"], b["style"], b["shop"], len(b["pts"])))
            for x, z in b["pts"]:
                f.write(struct.pack("<ff", x, z))

        # Section 4: Water Polygons
        wpoly_list = list(water_polys.values())
        f.write(struct.pack("<I", len(wpoly_list)))
        for poly in wpoly_list:
            f.write(struct.pack("<H", len(poly)))
            for x, z in poly:
                f.write(struct.pack("<ff", x, z))

        # Section 5: Waterways (Rivers)
        ww_list = list(waterways.values())
        f.write(struct.pack("<I", len(ww_list)))
        for name, w_m, pts in ww_list:
            write_str(name)
            f.write(struct.pack("<fH", w_m, len(pts)))
            for x, z in pts:
                f.write(struct.pack("<ff", x, z))

        # Section 6: Parks / Forests / Golf
        park_list = list(parks.values())
        f.write(struct.pack("<I", len(park_list)))
        for kind, name, poly in park_list:
            write_str(name)
            f.write(struct.pack("<BH", kind, len(poly)))
            for x, z in poly:
                f.write(struct.pack("<ff", x, z))

        # Section 7: Runways
        rw_list = list(runways.values())
        f.write(struct.pack("<I", len(rw_list)))
        for rw_w, name, pts in rw_list:
            write_str(name)
            f.write(struct.pack("<fH", rw_w, len(pts)))
            for x, z in pts:
                f.write(struct.pack("<ff", x, z))

        # Section 8: Railways
        rail_list = list(railways.values())
        f.write(struct.pack("<I", len(rail_list)))
        for pts in rail_list:
            f.write(struct.pack("<H", len(pts)))
            for x, z in pts:
                f.write(struct.pack("<ff", x, z))

        # Section 9: POIs
        poi_list = list(pois.values())
        f.write(struct.pack("<I", len(poi_list)))
        for kind, name, x, z in poi_list:
            write_str(name)
            f.write(struct.pack("<Bff", kind, x, z))

    summary = {
        "origin_lat": ORIGIN_LAT, "origin_lon": ORIGIN_LON,
        "bounds_m": {"x_min": X_MIN, "x_max": X_MAX, "z_min": Z_MIN, "z_max": Z_MAX},
        "srtm_grid": f"{elev['nx']}x{elev['nz']}",
        "roads": len(road_list),
        "buildings": len(bldg_list),
        "water_polys": len(wpoly_list),
        "waterways": len(ww_list),
        "parks": len(park_list),
        "runways": len(rw_list),
        "railways": len(rail_list),
        "pois": len(poi_list),
        "bin_size_kb": round(os.path.getsize(bin_path) / 1024.0, 1),
    }
    sum_path = os.path.join(OUT_DIR, "nairobi_osm_summary.json")
    with open(sum_path, "w", encoding="utf-8") as f:
        json.dump(summary, f, indent=2)
    print(f"[BAKE] SUCCESS -> {bin_path} ({summary['bin_size_kb']} KB)", flush=True)
    print(json.dumps(summary, indent=2), flush=True)


if __name__ == "__main__":
    main()

"""
Kenya OSM hybrid fetcher (stdlib + curl -4 --compressed).

1. Pulls compact pre-processed Kenya shapefiles directly from Geofabrik via
   HTTP Range requests: places, transport, traffic, railways, POIs, national
   parks, water/lakes, plus kenya.poly (country border).
2. Pulls ONLY the drivable road network (all Kenyan motorway/trunk/primary/
   secondary highways + full Nairobi/Mombasa street grids + major city arterial
   streets + Indian Ocean coastline) via split gzip-compressed Overpass queries
   so we don't have to download 200 MB of rural dirt footpaths.

Data (c) OpenStreetMap contributors, ODbL 1.0 - https://www.openstreetmap.org/copyright

Usage:
    python tools/kenya_osm/fetch.py              # fetch missing layers
    python tools/kenya_osm/fetch.py --force      # refetch all
    python tools/kenya_osm/fetch.py roads_trunk  # refetch named layer(s)
"""
import json
import os
import struct
import subprocess
import sys
import tempfile
import time
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
CACHE = os.path.join(HERE, "cache")
SHP_ZIP_URL = "https://download.geofabrik.de/africa/kenya-latest-free.shp.zip"
POLY_URL = "https://download.geofabrik.de/africa/kenya/kenya.poly"
OVERPASS_ENDPOINTS = [
    "https://overpass-api.de/api/interpreter",
    "https://lz4.overpass-api.de/api/interpreter",
    "https://overpass.kumi.systems/api/interpreter",
]
USER_AGENT = "KenyaStreetSim-worldbuilder/1.0 (offline game data bake)"

KE_AREA = 'area["ISO3166-1"="KE"]["admin_level"="2"]->.ke;'

# Compact Geofabrik shapefile layers (~20 MB compressed total)
GEOFABRIK_LAYERS = {
    "places":    "gis_osm_places_free_1",
    "places_a":  "gis_osm_places_a_free_1",
    "transport": "gis_osm_transport_free_1",
    "traffic":   "gis_osm_traffic_free_1",
    "rail":      "gis_osm_railways_free_1",
    "pois":      "gis_osm_pois_free_1",
    "parks":     "gis_osm_protected_areas_a_free_1",
    "water":     "gis_osm_water_a_free_1",
}

# Split gzipped Overpass queries (fast, small, never time out)
OVERPASS_LAYERS = {
    "roads_trunk": (
        KE_AREA
        + 'way["highway"~"^(motorway|trunk)(_link)?$"](area.ke);out body geom;'
    ),
    "roads_primary_w": (
        'way["highway"~"^primary(_link)?$"](-4.90,33.85,5.10,37.00);out body geom;'
    ),
    "roads_primary_se": (
        '(way["highway"="primary"](-4.90,37.00,-1.00,42.00);'
        'way["highway"="primary_link"](-4.90,37.00,-1.00,42.00););out body geom;'
    ),
    "roads_primary_ne": (
        '(way["highway"="primary"](-1.00,37.00,5.10,42.00);'
        'way["highway"="primary_link"](-1.00,37.00,5.10,42.00););out body geom;'
    ),
    "roads_secondary_w": (
        'way["highway"~"^secondary(_link)?$"](-4.90,33.85,5.10,37.00);out body geom;'
    ),
    "roads_secondary_e": (
        'way["highway"~"^secondary(_link)?$"](-4.90,37.00,5.10,42.00);out body geom;'
    ),
    # Full Nairobi CBD + Inner Metro street network (Uhuru Hwy, Mombasa Rd, Waiyaki Way, Thika Rd, Ngong Rd, Jogoo Rd, Langata Rd, CBD grid)
    "streets_nairobi": (
        '(way["highway"~"^(tertiary|tertiary_link)$"](-1.39,36.69,-1.19,36.96);'
        'way["highway"~"^(residential|unclassified)$"](-1.312,36.798,-1.262,36.848););out body geom;'
    ),
    # Full Mombasa Island + Nyali + Changamwe + Likoni + Miritini street network
    "streets_mombasa": (
        '(way["highway"~"^(tertiary|tertiary_link)$"](-4.12,39.55,-3.96,39.75);'
        'way["highway"~"^(residential|unclassified)$"](-4.082,39.635,-4.032,39.690););out body geom;'
    ),
    # Major regional cities arterial street grids (Kisumu, Nakuru, Eldoret, Thika, Nyeri, Meru, Kisii, Kakamega, Kitale, Malindi, Garissa, Busia)
    "streets_cities": (
        '('
        'way["highway"~"^(tertiary|tertiary_link)$"](-0.14,34.71,-0.04,34.81);'   # Kisumu
        'way["highway"~"^(tertiary|tertiary_link)$"](-0.34,36.02,-0.24,36.12);'   # Nakuru
        'way["highway"~"^(tertiary|tertiary_link)$"](0.47,35.22,0.56,35.33);'    # Eldoret
        'way["highway"~"^(tertiary|tertiary_link)$"](-1.08,37.03,-1.00,37.13);'   # Thika
        'way["highway"~"^(tertiary|tertiary_link)$"](-0.46,36.91,-0.39,36.99);'   # Nyeri
        'way["highway"~"^(tertiary|tertiary_link)$"](0.01,37.61,0.08,37.69);'    # Meru
        'way["highway"~"^(tertiary|tertiary_link)$"](-0.71,34.74,-0.64,34.80);'   # Kisii
        'way["highway"~"^(tertiary|tertiary_link)$"](0.25,34.72,0.32,34.79);'    # Kakamega
        'way["highway"~"^(tertiary|tertiary_link)$"](0.98,34.97,1.05,35.04);'    # Kitale
        'way["highway"~"^(tertiary|tertiary_link)$"](-3.26,40.08,-3.18,40.15);'   # Malindi
        'way["highway"~"^(tertiary|tertiary_link)$"](-0.49,39.61,-0.42,39.68);'   # Garissa
        'way["highway"~"^(tertiary|tertiary_link)$"](0.43,34.08,0.49,34.15);'    # Busia
        ');out body geom;'
    ),
    "coastline": (
        'way["natural"="coastline"](-4.80,38.90,-1.55,41.75);out geom;'
    ),
}


def curl_bytes(url: str, byte_range: str = None) -> bytes:
    cmd = ["curl.exe", "-4", "-fsSL", "--retry", "3", "--retry-delay", "3"]
    if byte_range:
        cmd += ["-r", byte_range]
    cmd.append(url)
    return subprocess.check_output(cmd)


def resolve_zip_index():
    headers = subprocess.check_output(["curl.exe", "-4", "-sIL", SHP_ZIP_URL]).decode("utf-8", "replace")
    final_url = SHP_ZIP_URL
    size = 0
    for line in headers.splitlines():
        low = line.lower()
        if low.startswith("location:"):
            final_url = line.split(":", 1)[1].strip()
        elif low.startswith("content-length:"):
            size = int(line.split(":", 1)[1].strip())
    if size <= 0:
        raise RuntimeError(f"Could not determine Content-Length for {SHP_ZIP_URL}")

    tail = curl_bytes(final_url, f"{max(0, size - 65536)}-{size - 1}")
    eocd = tail.rfind(b"PK\x05\x06")
    cd_size, cd_off = struct.unpack_from("<II", tail, eocd + 12)
    cd = curl_bytes(final_url, f"{cd_off}-{cd_off + cd_size - 1}")

    entries = {}
    p = 0
    while p < len(cd):
        if cd[p:p + 4] != b"PK\x01\x02":
            break
        method = struct.unpack_from("<H", cd, p + 10)[0]
        comp, uncomp, nlen, elen, clen = struct.unpack_from("<IIHHH", cd, p + 20)
        lh_off = struct.unpack_from("<I", cd, p + 42)[0]
        name = cd[p + 46:p + 46 + nlen].decode("utf-8")
        entries[name] = (lh_off, comp, uncomp, method)
        p += 46 + nlen + elen + clen
    return final_url, entries


def extract_zip_member(final_url: str, entry, out_path: str):
    lh_off, comp, uncomp, method = entry
    lh = curl_bytes(final_url, f"{lh_off}-{lh_off + 29}")
    nlen, elen = struct.unpack_from("<HH", lh, 26)
    data_start = lh_off + 30 + nlen + elen
    data_end = data_start + comp - 1

    tmp_comp = out_path + ".part"
    subprocess.check_call([
        "curl.exe", "-4", "-fsSL", "--retry", "4", "--retry-delay", "3",
        "-r", f"{data_start}-{data_end}", "-o", tmp_comp, final_url,
    ])
    if method == 0:
        os.replace(tmp_comp, out_path)
    elif method == 8:
        decomp = zlib.decompressobj(-zlib.MAX_WBITS)
        with open(tmp_comp, "rb") as src, open(out_path, "wb") as dst:
            while True:
                chunk = src.read(1 << 20)
                if not chunk:
                    break
                dst.write(decomp.decompress(chunk))
            dst.write(decomp.flush())
        os.remove(tmp_comp)
    else:
        os.remove(tmp_comp)
        raise RuntimeError(f"Unsupported ZIP compression method {method}")


def fetch_overpass(name: str, query: str, out_path: str):
    full_q = f"[out:json][timeout:120];{query}"
    with tempfile.NamedTemporaryFile("w", encoding="utf-8", suffix=".ql", delete=False) as tf:
        tf.write(full_q)
        qfile = tf.name
    tmp_out = out_path + ".part"
    last_err = None
    try:
        for attempt in range(4):
            for ep in OVERPASS_ENDPOINTS:
                try:
                    t0 = time.time()
                    subprocess.check_call([
                        "curl.exe", "-4", "--compressed", "-fsSL", "--max-time", "210",
                        "-A", USER_AGENT,
                        "--data-urlencode", f"data@{qfile}",
                        "-o", tmp_out,
                        ep,
                    ])
                    with open(tmp_out, "rb") as f:
                        doc = json.load(f)
                    n = len(doc.get("elements", []))
                    os.replace(tmp_out, out_path)
                    mb = os.path.getsize(out_path) / 1e6
                    print(f"  {name}: {n} elements, {mb:.2f} MB in {time.time() - t0:.1f}s", flush=True)
                    return
                except Exception as e:  # noqa: BLE001
                    last_err = e
                    print(f"  ! {name} on {ep} failed ({e}); retrying...", flush=True)
                    time.sleep(5 * (attempt + 1))
        raise RuntimeError(f"Overpass failed for {name}: {last_err}")
    finally:
        if os.path.exists(qfile):
            os.remove(qfile)
        if os.path.exists(tmp_out):
            os.remove(tmp_out)


def main(argv):
    os.makedirs(CACHE, exist_ok=True)
    force = "--force" in argv
    names = [a for a in argv if not a.startswith("--")]

    poly_path = os.path.join(CACHE, "kenya.poly")
    if not os.path.exists(poly_path) or force:
        print("> kenya.poly: fetching...", flush=True)
        with open(poly_path, "wb") as f:
            f.write(curl_bytes(POLY_URL))

    # 1. Geofabrik compact shapefiles
    geo_todo = [k for k in (names or list(GEOFABRIK_LAYERS)) if k in GEOFABRIK_LAYERS]
    geo_missing = []
    for key in geo_todo:
        base = GEOFABRIK_LAYERS[key]
        shp = os.path.join(CACHE, base + ".shp")
        dbf = os.path.join(CACHE, base + ".dbf")
        if os.path.exists(shp) and os.path.exists(dbf) and not force and not names:
            print(f"= {key}: cached ({(os.path.getsize(shp) + os.path.getsize(dbf)) / 1e6:.1f} MB)")
        else:
            geo_missing.append((key, base))

    if geo_missing:
        print("Reading Geofabrik Kenya ZIP index...", flush=True)
        final_url, entries = resolve_zip_index()
        for key, base in geo_missing:
            t0 = time.time()
            for ext in (".dbf", ".shp"):
                out_path = os.path.join(CACHE, base + ext)
                if os.path.exists(out_path) and not force and not names:
                    continue
                member = base + ext
                print(f"> {key}{ext}: downloading {entries[member][1] / 1e6:.2f} MB...", flush=True)
                extract_zip_member(final_url, entries[member], out_path)
            total = (os.path.getsize(os.path.join(CACHE, base + ".shp"))
                     + os.path.getsize(os.path.join(CACHE, base + ".dbf"))) / 1e6
            print(f"  {key}: ready ({total:.1f} MB) in {time.time() - t0:.1f}s", flush=True)

    # 2. Split Overpass road + coastline layers
    ov_todo = [k for k in (names or list(OVERPASS_LAYERS)) if k in OVERPASS_LAYERS]
    for key in ov_todo:
        out_path = os.path.join(CACHE, key + ".json")
        if os.path.exists(out_path) and not force and not names:
            print(f"= {key}: cached ({os.path.getsize(out_path) / 1e6:.2f} MB)")
            continue
        print(f"> {key}: fetching via Overpass...", flush=True)
        fetch_overpass(key, OVERPASS_LAYERS[key], out_path)
        time.sleep(2)


if __name__ == "__main__":
    main(sys.argv[1:])

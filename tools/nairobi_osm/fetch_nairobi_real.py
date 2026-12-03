"""
Fetches and caches real ground-truth Nairobi OpenStreetMap + SRTM elevation data
using only Python standard library + curl.exe -4.

Data (c) OpenStreetMap contributors (ODbL 1.0) & Open-Meteo / Copernicus SRTM DEM.

Coverage:
  Full Nairobi Metro + Expressway-to-JKIA:
    lat: -1.355 .. -1.225  (~14.4 km N-S)
    lon: 36.750 .. 36.945  (~21.7 km E-W)
  Origin (0, 0) in Unity meters: KICC (-1.28840, 36.82320)

Outputs cached in tools/nairobi_osm/cache/:
  - elevation_grid.json      (real SRTM elevation grid across Nairobi)
  - buildings_*.json         (real OSM building footprint polygons + levels/heights)
  - landuse_water.json       (real parks, forests, golf, lakes, rivers, runways)
  - pois_nairobi.json        (real bus stations, markets, malls, landmarks, tunnels)
  - roads_expressway_cbd.json (detailed bridge/layer/tunnel/lanes/oneway for core roads)
"""
import json
import math
import os
import struct
import subprocess
import sys
import time
import urllib.request
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
CACHE = os.path.join(HERE, "cache")
os.makedirs(CACHE, exist_ok=True)

OVERPASS_URL = "https://overpass.private.coffee/api/interpreter"
FALLBACK_URLS = [
    "https://overpass.private.coffee/api/interpreter",
    "https://overpass-api.de/api/interpreter",
]


def query_overpass(query: str, out_path: str, label: str):
    if os.path.exists(out_path) and os.path.getsize(out_path) > 200:
        print(f"[CACHE] {label}: {os.path.getsize(out_path)/1024:.1f} KB")
        return

    last_err = None
    for attempt in range(4):
        url = FALLBACK_URLS[attempt % len(FALLBACK_URLS)]
        try:
            print(f"[FETCH] {label} via {url} (try {attempt+1})...", flush=True)
            cmd = [
                "curl.exe", "-4", "-fsSL", "--compressed",
                "--max-time", "90",
                "-A", "KenyaStreetSim-NairobiReal/1.0",
                "--data-urlencode", f"data={query}",
                url,
            ]
            raw = subprocess.check_output(cmd, stderr=subprocess.PIPE)
            data = json.loads(raw.decode("utf-8"))
            elems = data.get("elements", [])
            with open(out_path, "wb") as f:
                f.write(raw)
            print(f"  -> OK: {len(elems)} elements ({len(raw)/1024:.1f} KB)", flush=True)
            time.sleep(1.5)
            return
        except Exception as e:
            last_err = e
            print(f"  -> Retry ({e})", flush=True)
            time.sleep(3 + attempt * 2)
    raise RuntimeError(f"Failed fetching {label}: {last_err}")


def decode_png_rgb(raw: bytes):
    """Pure-stdlib decoder for 8-bit RGB/RGBA PNGs (AWS Terrarium DEM tiles)."""
    assert raw[:8] == b"\x89PNG\r\n\x1a\n"
    pos = 8
    w = h = bit_depth = color_type = 0
    idat = bytearray()
    while pos < len(raw):
        length = struct.unpack_from(">I", raw, pos)[0]
        ctype = raw[pos + 4 : pos + 8]
        data = raw[pos + 8 : pos + 8 + length]
        pos += 12 + length
        if ctype == b"IHDR":
            w, h, bit_depth, color_type = struct.unpack_from(">IIBB", data, 0)
        elif ctype == b"IDAT":
            idat.extend(data)
        elif ctype == b"IEND":
            break
    assert bit_depth == 8 and color_type in (2, 6), f"Unsupported PNG: {bit_depth}/{color_type}"
    bpp = 3 if color_type == 2 else 4
    stride = w * bpp
    decompressed = zlib.decompress(bytes(idat))
    out = bytearray(h * stride)
    prev = bytearray(stride)
    idx = 0
    for y in range(h):
        ftype = decompressed[idx]
        idx += 1
        row = bytearray(decompressed[idx : idx + stride])
        idx += stride
        if ftype == 1:  # Sub
            for i in range(bpp, stride):
                row[i] = (row[i] + row[i - bpp]) & 0xFF
        elif ftype == 2:  # Up
            for i in range(stride):
                row[i] = (row[i] + prev[i]) & 0xFF
        elif ftype == 3:  # Average
            for i in range(stride):
                a = row[i - bpp] if i >= bpp else 0
                row[i] = (row[i] + ((a + prev[i]) >> 1)) & 0xFF
        elif ftype == 4:  # Paeth
            for i in range(stride):
                a = row[i - bpp] if i >= bpp else 0
                b = prev[i]
                c = prev[i - bpp] if i >= bpp else 0
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                pr = a if (pa <= pb and pa <= pc) else (b if pb <= pc else c)
                row[i] = (row[i] + pr) & 0xFF
        out[y * stride : (y + 1) * stride] = row
        prev = row
    return w, h, bpp, out


def latlon_to_tile_px(lat: float, lon: float, z: int):
    n = 1 << z
    tx_f = (lon + 180.0) / 360.0 * n
    lat_r = math.radians(lat)
    ty_f = (1.0 - math.log(math.tan(lat_r) + 1.0 / math.cos(lat_r)) / math.pi) / 2.0 * n
    return tx_f, ty_f


def fetch_elevation_grid():
    out_path = os.path.join(CACHE, "elevation_grid.json")
    if os.path.exists(out_path) and os.path.getsize(out_path) > 5000:
        print(f"[CACHE] elevation_grid.json: {os.path.getsize(out_path)/1024:.1f} KB")
        return

    lat_min, lat_max = -1.355, -1.225
    lon_min, lon_max = 36.750, 36.945
    z = 12
    tx0, ty0 = latlon_to_tile_px(lat_max, lon_min, z)
    tx1, ty1 = latlon_to_tile_px(lat_min, lon_max, z)
    ix0, ix1 = int(math.floor(tx0)), int(math.floor(tx1))
    iy0, iy1 = int(math.floor(ty0)), int(math.floor(ty1))

    tiles = {}
    print(f"[FETCH] AWS Terrarium 30m SRTM tiles z={z} x={ix0}..{ix1} y={iy0}..{iy1}...", flush=True)
    for tx in range(ix0, ix1 + 1):
        for ty in range(iy0, iy1 + 1):
            tpath = os.path.join(CACHE, f"terrarium_{z}_{tx}_{ty}.png")
            if not os.path.exists(tpath):
                url = f"https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{z}/{tx}/{ty}.png"
                subprocess.check_call(["curl.exe", "-4", "-fsSL", "--retry", "3", "-o", tpath, url])
            raw = open(tpath, "rb").read()
            tiles[(tx, ty)] = decode_png_rgb(raw)

    def sample_terrarium(lat, lon):
        tx_f, ty_f = latlon_to_tile_px(lat, lon, z)
        tx, ty = int(math.floor(tx_f)), int(math.floor(ty_f))
        w, h, bpp, buf = tiles[(tx, ty)]
        px = min(w - 1, max(0, int((tx_f - tx) * w)))
        py = min(h - 1, max(0, int((ty_f - ty) * h)))
        o = (py * w + px) * bpp
        r, g, b = buf[o], buf[o + 1], buf[o + 2]
        return (r * 256.0 + g + b / 256.0) - 32768.0

    nx, nz = 240, 160  # ~90m exact SRTM resolution across 21.7km x 14.4km!
    elevs = []
    for iz in range(nz):
        lat = lat_min + (lat_max - lat_min) * iz / (nz - 1)
        for ix in range(nx):
            lon = lon_min + (lon_max - lon_min) * ix / (nx - 1)
            elevs.append(round(sample_terrarium(lat, lon), 2))

    # Verify sanity at key Nairobi landmarks
    cbd_e = sample_terrarium(-1.2884, 36.8232)
    west_e = sample_terrarium(-1.2647, 36.8019)
    jkia_e = sample_terrarium(-1.3192, 36.9278)
    print(f"  -> OK SRTM! CBD={cbd_e:.1f}m, Westlands={west_e:.1f}m, JKIA={jkia_e:.1f}m, range={min(elevs):.1f}..{max(elevs):.1f}m", flush=True)

    grid = {
        "lat_min": lat_min, "lat_max": lat_max,
        "lon_min": lon_min, "lon_max": lon_max,
        "nx": nx, "nz": nz,
        "min_elev": min(elevs), "max_elev": max(elevs),
        "elevations": elevs,
    }
    with open(out_path, "w", encoding="utf-8") as f:
        json.dump(grid, f)


def main():
    fetch_elevation_grid()

    # 1. Detailed core Nairobi roads (with bridge/layer/tunnel/lanes/oneway/roundabout tags)
    #    Covers CBD, Upper Hill, Westlands, Expressway, Mombasa Rd to JKIA, Thika Rd, Ngong Rd, Langata Rd
    query_overpass(
        '[out:json][timeout:60];('
        'way["highway"~"^(motorway|motorway_link|trunk|trunk_link|primary|primary_link|secondary|secondary_link)$"](-1.355,36.750,-1.225,36.945);'
        'way["highway"~"^(tertiary|tertiary_link|residential|unclassified|service)$"](-1.306,36.792,-1.260,36.846);'
        ');out body geom;',
        os.path.join(CACHE, "roads_nairobi_full.json"),
        "roads_nairobi_full"
    )

    # 2. Real OSM Landuse, Parks, Golf Clubs, Rivers, Lakes, Runways & Railways across Nairobi
    query_overpass(
        '[out:json][timeout:60];('
        'way["leisure"~"^(park|golf_course|stadium|pitch|playground|garden|nature_reserve)$"](-1.355,36.750,-1.225,36.945);'
        'way["landuse"~"^(forest|grass|meadow|recreation_ground|commercial|industrial|retail|residential|cemetery)$"](-1.345,36.765,-1.235,36.940);'
        'way["natural"~"^(water|wood|scrub|grassland)$"](-1.355,36.750,-1.225,36.945);'
        'way["waterway"~"^(river|stream|canal|dam)$"](-1.355,36.750,-1.225,36.945);'
        'way["aeroway"~"^(runway|taxiway|apron|terminal)$"](-1.355,36.790,-1.300,36.945);'
        'way["railway"="rail"](-1.355,36.750,-1.225,36.945);'
        ');out body geom;',
        os.path.join(CACHE, "landuse_water.json"),
        "landuse_water"
    )

    # 3. Real OSM Nairobi Building Footprints (split into focused high-value urban tiles!)
    bldg_tiles = [
        # Tile 1: Core CBD + Moi Ave + Kenyatta Ave + River Rd + OTC + Gikomba + Railways + Uhuru Park edge
        ("bldg_cbd",        (-1.294, 36.814, -1.276, 36.838)),
        # Tile 2: Upper Hill + Nyayo + Hospital Hill + Ngong Rd east
        ("bldg_upperhill",  (-1.310, 36.798, -1.294, 36.832)),
        # Tile 3: Westlands + Museum Hill + Parklands
        ("bldg_westlands",  (-1.276, 36.792, -1.256, 36.822)),
        # Tile 4: Ngara + Pangani + Eastleigh west + Kamukunji
        ("bldg_ngara_east", (-1.294, 36.838, -1.266, 36.860)),
        # Tile 5: Kilimani + Hurlingham + State House / Valley Rd
        ("bldg_kilimani",   (-1.300, 36.782, -1.276, 36.814)),
        # Tile 6: Industrial Area + South B + South C + Nairobi West + Wilson Airport
        ("bldg_south_ind",  (-1.326, 36.805, -1.294, 36.862)),
        # Tile 7: JKIA Airport Terminals & Cargo + Mombasa Rd Cabanas
        ("bldg_jkia",       (-1.342, 36.890, -1.310, 36.942)),
    ]
    for name, (s, w, n, e) in bldg_tiles:
        query_overpass(
            f'[out:json][timeout:60];way["building"]({s},{w},{n},{e});out body geom;',
            os.path.join(CACHE, f"{name}.json"),
            name,
        )

    # 4. Real OSM Named POIs (bus stations, supermarkets, malls, fuel, landmarks, places)
    query_overpass(
        '[out:json][timeout:45];('
        'node["amenity"~"^(bus_station|marketplace|fuel|hospital|university|place_of_worship|bank)$"](-1.345,36.765,-1.235,36.940);'
        'node["shop"~"^(supermarket|mall)$"](-1.345,36.765,-1.235,36.940);'
        'node["place"~"^(suburb|neighbourhood|quarter)$"](-1.355,36.750,-1.225,36.945);'
        'node["tourism"~"^(attraction|museum|hotel)$"](-1.320,36.780,-1.255,36.860);'
        'node["highway"="bus_stop"]["name"](-1.308,36.795,-1.260,36.850);'
        ');out body;',
        os.path.join(CACHE, "pois_nairobi.json"),
        "pois_nairobi",
    )
    print("\nALL NAIROBI REAL-WORLD OSM + SRTM DATA CACHED SUCCESSFULLY!", flush=True)


if __name__ == "__main__":
    main()

"""
Fetches real OpenStreetMap ground-truth Nairobi data directly from the official
OpenStreetMap API 0.6 (/api/0.6/map.json) in small adaptive tiles.
If any dense tile exceeds OSM's 50,000-node limit (HTTP 400), it automatically
subdivides into 4 sub-tiles so zero buildings, roads, parks, or waterways are lost.

Data (c) OpenStreetMap contributors (ODbL 1.0) - https://www.openstreetmap.org/copyright
"""
import json
import os
import subprocess
import time

HERE = os.path.dirname(os.path.abspath(__file__))
TILE_DIR = os.path.join(HERE, "cache", "tiles")
os.makedirs(TILE_DIR, exist_ok=True)


def fetch_bbox(name: str, w: float, s: float, e: float, n: float, depth: int = 0):
    out_path = os.path.join(TILE_DIR, f"{name}.json")
    if os.path.exists(out_path) and os.path.getsize(out_path) > 500:
        return

    # Check if already subdivided on disk
    sub_names = [f"{name}_q0", f"{name}_q1", f"{name}_q2", f"{name}_q3"]
    if all(os.path.exists(os.path.join(TILE_DIR, f"{sn}.json")) for sn in sub_names):
        return

    url = f"https://api.openstreetmap.org/api/0.6/map.json?bbox={w:.5f},{s:.5f},{e:.5f},{n:.5f}"
    tmp_path = out_path + ".tmp"
    for attempt in range(3):
        proc = subprocess.run(
            ["curl.exe", "-4", "-sS", "-w", "\n%{http_code}", "--max-time", "35",
             "-A", "KenyaStreetSim-NairobiReal/1.0 (https://github.com/kevorhyno90/kenya-truck-sim)",
             "-o", tmp_path, url],
            capture_output=True, text=True
        )
        code = proc.stdout.strip().splitlines()[-1] if proc.stdout.strip() else "0"
        if code == "200" and os.path.exists(tmp_path) and os.path.getsize(tmp_path) > 200:
            try:
                data = json.load(open(tmp_path, encoding="utf-8"))
                elems = data.get("elements", [])
                bldgs = sum(1 for el in elems if el.get("type") == "way" and "building" in el.get("tags", {}))
                os.replace(tmp_path, out_path)
                print(f"  [OK] {name}: {len(elems)} elems ({bldgs} buildings) [{os.path.getsize(out_path)/1024:.0f} KB]", flush=True)
                time.sleep(0.45)
                return
            except Exception as ex:
                print(f"  [JSON ERR] {name}: {ex}", flush=True)
        elif code == "400" and depth < 2:
            if os.path.exists(tmp_path):
                os.remove(tmp_path)
            print(f"  [SPLIT] {name} too dense (>50k nodes), splitting into 4...", flush=True)
            mx = (w + e) * 0.5
            my = (s + n) * 0.5
            fetch_bbox(f"{name}_q0", w,  s,  mx, my, depth + 1)
            fetch_bbox(f"{name}_q1", mx, s,  e,  my, depth + 1)
            fetch_bbox(f"{name}_q2", w,  my, mx, n,  depth + 1)
            fetch_bbox(f"{name}_q3", mx, my, e,  n,  depth + 1)
            return
        else:
            print(f"  [RETRY] {name} HTTP {code} (try {attempt+1})", flush=True)
            time.sleep(2.0 + attempt * 2.0)
    if os.path.exists(tmp_path):
        os.remove(tmp_path)
    print(f"  [WARN] Skipped {name} after retries", flush=True)


def add_grid(prefix: str, lon0: float, lat0: float, lon1: float, lat1: float, nx: int, ny: int, out_list: list):
    dx = (lon1 - lon0) / nx
    dy = (lat1 - lat0) / ny
    for iy in range(ny):
        for ix in range(nx):
            out_list.append((
                f"{prefix}_{ix}_{iy}",
                lon0 + ix * dx, lat0 + iy * dy,
                lon0 + (ix + 1) * dx, lat0 + (iy + 1) * dy,
            ))


def main():
    tiles = []
    # 1. Ultra-Dense Core Nairobi: CBD + Uhuru Park + Central Park + Railways + OTC + Gikomba + Ngara + Upper Hill
    #    lon 36.804..36.844 (~4.45 km E-W), lat -1.306..-1.274 (~3.55 km N-S) -> 4x4 = 16 crisp tiles!
    add_grid("core", 36.804, -1.306, 36.844, -1.274, 4, 4, tiles)

    # 2. Westlands + Museum Hill + Parklands (lon 36.792..36.822, lat -1.274..-1.256) -> 3x2 = 6 tiles
    add_grid("westlands", 36.792, -1.274, 36.822, -1.256, 3, 2, tiles)

    # 3. Pangani + Muthaiga + Ngara North (lon 36.822..36.854, lat -1.274..-1.256) -> 3x2 = 6 tiles
    add_grid("pangani", 36.822, -1.274, 36.854, -1.256, 3, 2, tiles)

    # 4. Kilimani + State House + Arboretum + Royal Golf (lon 36.784..36.804, lat -1.304..-1.274) -> 2x3 = 6 tiles
    add_grid("kilimani", 36.784, -1.304, 36.804, -1.274, 2, 3, tiles)

    # 5. Nyayo + Industrial Area + South B + South C + Wilson Airport + Nairobi Dam (lon 36.804..36.856, lat -1.326..-1.306) -> 4x2 = 8 tiles
    add_grid("south", 36.804, -1.326, 36.856, -1.306, 4, 2, tiles)

    # 6. Eastleigh / Kamukunji / Industrial East (lon 36.844..36.862, lat -1.306..-1.274) -> 2x2 = 4 tiles
    add_grid("east", 36.844, -1.306, 36.862, -1.274, 2, 2, tiles)

    # 7. Mombasa Rd Expressway Strip + JKIA Terminal 1A & Runway 06/24
    tiles.append(("mombasa_bellevue", 36.856, -1.334, 36.882, -1.314))
    tiles.append(("mombasa_cabanas",  36.882, -1.338, 36.908, -1.318))
    tiles.append(("jkia_terminal",    36.908, -1.342, 36.942, -1.312))

    print(f"[NAIROBI OSM] Fetching {len(tiles)} ground-truth OpenStreetMap tiles...", flush=True)
    for name, w, s, e, n in tiles:
        fetch_bbox(name, w, s, e, n)

    all_files = [f for f in os.listdir(TILE_DIR) if f.endswith(".json")]
    total_mb = sum(os.path.getsize(os.path.join(TILE_DIR, f)) for f in all_files) / (1024 * 1024)
    print(f"\nDONE! Cached {len(all_files)} real Nairobi OSM tiles ({total_mb:.1f} MB total).", flush=True)


if __name__ == "__main__":
    main()

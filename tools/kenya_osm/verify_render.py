"""
Reads the baked binary KenyaStreetSim/Assets/StreamingAssets/KenyaRealWorld/kenya_world.bin
(verifying the exact binary layout C# reads!) and renders 3 crisp SVG verification views:
  1. kenya_full.svg     (Whole Republic of Kenya + major routes + terminals + parks + lakes)
  2. nairobi_cbd.svg    (Zoomed Nairobi CBD street grid + landmarks + terminals)
  3. mombasa_island.svg (Zoomed Mombasa Island + Nyali + Makupa + Kilindini + landmarks)
"""
import html
import math
import os
import struct

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
BIN_PATH = os.path.join(REPO, "KenyaStreetSim", "Assets", "StreamingAssets", "KenyaRealWorld", "kenya_world.bin")


def read_str(f):
    (n,) = struct.unpack("<H", f.read(2))
    return f.read(n).decode("utf-8") if n else ""


def read_pts(f):
    (n,) = struct.unpack("<i", f.read(4))
    raw = struct.unpack(f"<{n * 2}f", f.read(n * 8))
    return [(raw[2 * i], raw[2 * i + 1]) for i in range(n)]


def read_polylines(f):
    (c,) = struct.unpack("<i", f.read(4))
    return [read_pts(f) for _ in range(c)]


def read_polygons(f):
    (c,) = struct.unpack("<i", f.read(4))
    return [(read_str(f), read_polylines(f)) for _ in range(c)]


def load_bin(path):
    with open(path, "rb") as f:
        assert f.read(4) == b"KENW"
        (ver,) = struct.unpack("<I", f.read(4))
        assert ver == 1
        lat0, lon0, scale, minx, minz, maxx, maxz = struct.unpack("<ddfffff", f.read(36))
        (lcount,) = struct.unpack("<i", f.read(4))
        lenses = [struct.unpack("<ffff", f.read(16)) for _ in range(lcount)]
        border = read_polylines(f)
        coast = read_polylines(f)
        lakes = read_polygons(f)
        parks = read_polygons(f)
        (rcount,) = struct.unpack("<i", f.read(4))
        rails = [(struct.unpack("<B", f.read(1))[0], read_str(f), read_pts(f)) for _ in range(rcount)]
        (ncount,) = struct.unpack("<i", f.read(4))
        nodes = [struct.unpack("<fffB", f.read(13)) for _ in range(ncount)]
        (ecount,) = struct.unpack("<i", f.read(4))
        edges = []
        for _ in range(ecount):
            s, e, rc, lanes, fl, ctx, bio, rkm, wm = struct.unpack("<iiBBBBBff", f.read(21))
            ref = read_str(f)
            name = read_str(f)
            pts = read_pts(f)
            edges.append((s, e, rc, lanes, fl, ctx, bio, rkm, wm, ref, name, pts))
        (scount,) = struct.unpack("<i", f.read(4))
        settlements = []
        for _ in range(scount):
            name = read_str(f)
            tier, bio, pop, wx, wz, lat, lon, nid = struct.unpack("<BBiffffi", f.read(26))
            settlements.append((name, tier, bio, pop, wx, wz, lat, lon, nid))
        (pcount,) = struct.unpack("<i", f.read(4))
        pois = []
        for _ in range(pcount):
            (kind,) = struct.unpack("<B", f.read(1))
            name = read_str(f)
            sub = read_str(f)
            wx, wz, lat, lon, nid = struct.unpack("<ffffi", f.read(20))
            pois.append((kind, name, sub, wx, wz, lat, lon, nid))
    return {
        "bounds": (minx, minz, maxx, maxz),
        "border": border, "coast": coast, "lakes": lakes, "parks": parks,
        "rails": rails, "nodes": nodes, "edges": edges,
        "settlements": settlements, "pois": pois,
    }


def render_svg(data, out_path, cx, cz, half_w_m, half_h_m, max_rc=3, show_landmarks=False, title=""):
    W, H = 1400, 1000
    sx = W / (2.0 * half_w_m)
    sy = H / (2.0 * half_h_m)
    scale = min(sx, sy)

    def to_xy(wx, wz):
        return W * 0.5 + (wx - cx) * scale, H * 0.5 - (wz - cz) * scale

    x0, x1 = cx - W * 0.5 / scale, cx + W * 0.5 / scale
    z0, z1 = cz - H * 0.5 / scale, cz + H * 0.5 / scale

    def in_box(pts):
        xs = [p[0] for p in pts]
        zs = [p[1] for p in pts]
        return max(xs) >= x0 and min(xs) <= x1 and max(zs) >= z0 and min(zs) <= z1

    def path_d(pts):
        return " ".join(f"{to_xy(p[0], p[1])[0]:.1f},{to_xy(p[0], p[1])[1]:.1f}" for p in pts)

    out = [
        f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">',
        f'<rect width="{W}" height="{H}" fill="#0a1826"/>',
    ]
    # Kenya landmass fill
    for pts in data["border"]:
        if len(pts) >= 3 and in_box(pts):
            out.append(f'<polygon points="{path_d(pts)}" fill="#19212a" stroke="#dcc68c" stroke-width="2" stroke-opacity="0.85"/>')
    # Parks
    for name, rings in data["parks"]:
        for r in rings:
            if len(r) >= 3 and in_box(r):
                out.append(f'<polygon points="{path_d(r)}" fill="#1f4d2d" fill-opacity="0.38" stroke="#3c9150" stroke-width="1"/>')
    # Lakes
    for name, rings in data["lakes"]:
        for r in rings:
            if len(r) >= 3 and in_box(r):
                out.append(f'<polygon points="{path_d(r)}" fill="#15476e" fill-opacity="0.78" stroke="#3aa0df" stroke-width="1.2"/>')
    # Border & Coast
    for pts in data["border"]:
        if in_box(pts):
            out.append(f'<polyline points="{path_d(pts)}" fill="none" stroke="#dcc68c" stroke-width="2" stroke-opacity="0.8"/>')
    for pts in data["coast"]:
        if in_box(pts):
            out.append(f'<polyline points="{path_d(pts)}" fill="none" stroke="#45b3e8" stroke-width="2.2"/>')
    # Railways
    for kind, _nm, pts in data["rails"]:
        if in_box(pts):
            col = "#9ad8f5" if kind == 1 else "#6c7682"
            out.append(f'<polyline points="{path_d(pts)}" fill="none" stroke="{col}" stroke-width="{1.6 if kind == 1 else 0.8}" stroke-dasharray="5,3"/>')

    # Roads back-to-front
    rc_style = {
        5: ("#647488", 1.1),
        4: ("#8b9bb0", 1.7),
        3: ("#aeb9c7", 1.2 if max_rc <= 3 else 2.2),
        2: ("#f0d056", 1.8 if max_rc <= 3 else 2.8),
        1: ("#f2742c", 2.4 if max_rc <= 3 else 3.6),
        0: ("#fcc024", 3.0 if max_rc <= 3 else 4.2),
    }
    for rc in range(max_rc, -1, -1):
        col, sw = rc_style[rc]
        for ed in data["edges"]:
            if ed[2] != rc:
                continue
            pts = ed[11]
            if len(pts) >= 2 and in_box(pts):
                out.append(f'<polyline points="{path_d(pts)}" fill="none" stroke="{col}" stroke-width="{sw}" stroke-linecap="round"/>')

    # Settlements
    for name, tier, _bio, _pop, wx, wz, _la, _lo, _nid in data["settlements"]:
        if not (x0 <= wx <= x1 and z0 <= wz <= z1):
            continue
        if max_rc <= 3 and tier > 1:
            continue
        px, py = to_xy(wx, wz)
        r = 5.5 if tier == 0 else (3.5 if tier == 1 else 2.5)
        col = "#ffe659" if tier == 0 else "#ffffff"
        out.append(f'<circle cx="{px:.1f}" cy="{py:.1f}" r="{r}" fill="{col}" stroke="#081018" stroke-width="1"/>')
        fs = 14 if tier == 0 else 10
        lbl = name.upper() if tier == 0 else name
        out.append(f'<text x="{px:.1f}" y="{py - r - 3:.1f}" text-anchor="middle" font-family="Segoe UI,sans-serif" font-size="{fs}" font-weight="bold" fill="{col}" stroke="#081018" stroke-width="3" paint-order="stroke">{html.escape(lbl)}</text>')

    # POIs (Bus Terminals green, Hotels orange, Weighbridges red, Landmarks violet)
    poi_col = {0: "#24eb8f", 3: "#ff9e2e", 4: "#f54747", 7: "#70c4ff", 8: "#df8fff"}
    for kind, name, _sub, wx, wz, _la, _lo, _nid in data["pois"]:
        if kind not in poi_col:
            continue
        if kind == 8 and not show_landmarks:
            continue
        if not (x0 <= wx <= x1 and z0 <= wz <= z1):
            continue
        px, py = to_xy(wx, wz)
        col = poi_col[kind]
        out.append(f'<circle cx="{px:.1f}" cy="{py:.1f}" r="4.5" fill="{col}" stroke="#081018" stroke-width="1"/>')
        if show_landmarks or kind in (0, 3):
            out.append(f'<text x="{px + 6:.1f}" y="{py + 3:.1f}" font-family="Segoe UI,sans-serif" font-size="9.5" fill="{col}" stroke="#081018" stroke-width="2.5" paint-order="stroke">{html.escape(name)}</text>')

    out.append(f'<rect x="12" y="12" width="560" height="32" rx="4" fill="#081018" fill-opacity="0.82"/>')
    out.append(f'<text x="24" y="33" font-family="Segoe UI,sans-serif" font-size="16" font-weight="bold" fill="#ffd24d">{html.escape(title)}</text>')
    out.append('<text x="14" y="988" font-family="Segoe UI,sans-serif" font-size="11" fill="#a8bed4">Map data (c) OpenStreetMap contributors (ODbL)</text>')
    out.append("</svg>")
    with open(out_path, "w", encoding="utf-8") as f:
        f.write("\n".join(out))
    print(f"Rendered {out_path}", flush=True)


def main():
    data = load_bin(BIN_PATH)
    out_dir = os.path.join(HERE, "preview")
    os.makedirs(out_dir, exist_ok=True)
    minx, minz, maxx, maxz = data["bounds"]
    render_svg(
        data, os.path.join(out_dir, "kenya_full.svg"),
        (minx + maxx) * 0.5, (minz + maxz) * 0.5,
        (maxx - minx) * 0.52, (maxz - minz) * 0.52,
        max_rc=3, show_landmarks=False,
        title="REPUBLIC OF KENYA — FULL BAKED ROAD NETWORK (1:20 ETS2)",
    )
    by_name = {s[0].lower(): s for s in data["settlements"]}
    if "nairobi" in by_name:
        s = by_name["nairobi"]
        render_svg(
            data, os.path.join(out_dir, "nairobi_cbd.svg"),
            s[4], s[5], 2600.0, 1900.0,
            max_rc=5, show_landmarks=True,
            title="NAIROBI CBD & INNER METRO — REAL OSM STREET GRID",
        )
    if "mombasa" in by_name:
        s = by_name["mombasa"]
        render_svg(
            data, os.path.join(out_dir, "mombasa_island.svg"),
            s[4], s[5], 3600.0, 2600.0,
            max_rc=5, show_landmarks=True,
            title="MOMBASA ISLAND, NYALI & PORT — REAL OSM STREET GRID",
        )


if __name__ == "__main__":
    main()

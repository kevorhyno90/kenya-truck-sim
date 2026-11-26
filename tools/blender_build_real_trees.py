"""
Kenya Street Sim — Blender 5.3 Photoreal Botanical 3D Trees & Flora Studio
Generates high-resolution 1024x1024 alpha-cutout botanical foliage textures (NumPy)
and sculpts 6 authentic, organic, multi-level branching 3D Kenyan trees + upgraded
natural volcanic rock outcrops & lush 3D grass clumps for Unity 6 URP!

Outputs:
  Textures -> KenyaStreetSim/Assets/KenyaStreetSim/Textures/Flora/
    - Foliage_Acacia_Canopy.png
    - Foliage_Broadleaf_Branch.png
    - Foliage_Pine_Bough.png
    - Foliage_Palm_Frond.png
    - Foliage_Jacaranda_Blossom.png
    - Foliage_Sugarcane_Stalk.png
  Models -> KenyaStreetSim/Assets/KenyaStreetSim/ImportedModels/KenyaRealTrees/
    - Kenya_Tree_Acacia_Real.glb
    - Kenya_Tree_Pine_Real.glb
    - Kenya_Tree_Rainforest_Real.glb
    - Kenya_Tree_Palm_Real.glb
    - Kenya_Tree_Baobab_Real.glb
    - Kenya_Tree_Jacaranda_Real.glb
  Upgrades -> KenyaStreetSim/Assets/KenyaStreetSim/ImportedModels/KenyaRealismPack/
    - Kenya_Rift_Boulder_Cliff.glb (smooth stratified Rift Valley basalt — zero spiky balls!)
    - Kenya_Grass_Tuft_Cluster.glb (lush curved multi-blade wild grass cluster!)
"""

import math
import os
import random
import bpy
import bmesh
import numpy as np
from mathutils import Vector, Euler, Matrix

_script_dir = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else ""
_candidate_root = os.path.abspath(os.path.join(_script_dir, "..")) if _script_dir else ""
REPO_ROOT = _candidate_root if os.path.isdir(os.path.join(_candidate_root, "KenyaStreetSim")) else r"C:\Users\USER\.gemini\antigravity\scratch\kenya-truck-sim"

FLORA_TEX_DIR = os.path.join(REPO_ROOT, "KenyaStreetSim", "Assets", "KenyaStreetSim", "Textures", "Flora")
CC0_DIR       = os.path.join(REPO_ROOT, "KenyaStreetSim", "Assets", "KenyaStreetSim", "Textures", "CC0_PBR")
TREES_OUT_DIR = os.path.join(REPO_ROOT, "KenyaStreetSim", "Assets", "KenyaStreetSim", "ImportedModels", "KenyaRealTrees")
REALISM_DIR   = os.path.join(REPO_ROOT, "KenyaStreetSim", "Assets", "KenyaStreetSim", "ImportedModels", "KenyaRealismPack")
STUDIO_DIR    = os.path.join(REPO_ROOT, "KenyaStreetSim", "BlenderStudio")

os.makedirs(FLORA_TEX_DIR, exist_ok=True)
os.makedirs(TREES_OUT_DIR, exist_ok=True)
os.makedirs(REALISM_DIR, exist_ok=True)
os.makedirs(STUDIO_DIR, exist_ok=True)


# ==============================================================================
# 1. HIGH-RES BOTANICAL ALPHA FOLIAGE TEXTURE GENERATOR (NumPy -> Blender PNG)
# ==============================================================================
def save_rgba_png(arr_rgba: np.ndarray, filepath: str):
    """Saves an (H, W, 4) float32 [0..1] array as a crisp RGBA PNG via Blender."""
    h, w, _ = arr_rgba.shape
    # Bleed RGB colors into transparent pixels to prevent black/dark alpha mipmap fringes in Unity!
    rgb = arr_rgba[:, :, :3].copy()
    alpha = arr_rgba[:, :, 3]
    solid = alpha > 0.12
    if np.any(solid):
        mean_col = rgb[solid].mean(axis=0)
        # Multi-pass neighbor dilation for clean mipmap edge colors
        filled_rgb = rgb.copy()
        filled_mask = solid.copy()
        for _ in range(10):
            if np.all(filled_mask):
                break
            acc = np.zeros_like(filled_rgb)
            cnt = np.zeros((h, w), dtype=np.float32)
            for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                shifted_m = np.roll(np.roll(filled_mask, dy, axis=0), dx, axis=1)
                shifted_c = np.roll(np.roll(filled_rgb, dy, axis=0), dx, axis=1)
                acc += shifted_c * shifted_m[:, :, None]
                cnt += shifted_m.astype(np.float32)
            upd = (~filled_mask) & (cnt > 0)
            if not np.any(upd):
                break
            filled_rgb[upd] = acc[upd] / cnt[upd, None]
            filled_mask[upd] = True
        filled_rgb[~filled_mask] = mean_col
        arr_out = np.concatenate([filled_rgb, alpha[:, :, None]], axis=2)
    else:
        arr_out = arr_rgba

    img = bpy.data.images.new(os.path.basename(filepath), width=w, height=h, alpha=True)
    img.colorspace_settings.name = 'sRGB'
    # Blender image pixels are bottom-to-top flat RGBA float list
    flat = np.clip(arr_out[::-1, :, :].reshape(-1), 0.0, 1.0)
    img.pixels.foreach_set(flat)
    img.filepath_raw = filepath
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)
    print(f"[TEX] Saved botanical texture {os.path.basename(filepath)} ({w}x{h})")


def draw_segment(buf, x0, y0, x1, y1, r0, r1, col):
    h, w, _ = buf.shape
    min_x = max(0, int(min(x0, x1) - max(r0, r1) - 2))
    max_x = min(w - 1, int(max(x0, x1) + max(r0, r1) + 2))
    min_y = max(0, int(min(y0, y1) - max(r0, r1) - 2))
    max_y = min(h - 1, int(max(y0, y1) + max(r0, r1) + 2))
    if min_x > max_x or min_y > max_y:
        return
    yy, xx = np.mgrid[min_y:max_y + 1, min_x:max_x + 1]
    vx, vy = x1 - x0, y1 - y0
    l2 = vx * vx + vy * vy + 1e-6
    t = np.clip(((xx - x0) * vx + (yy - y0) * vy) / l2, 0.0, 1.0)
    px = x0 + t * vx
    py = y0 + t * vy
    dist = np.hypot(xx - px, yy - py)
    rad = r0 + (r1 - r0) * t
    a = np.clip((rad - dist) / 1.5 + 0.5, 0.0, 1.0)
    mask = a > 0.001
    if not np.any(mask):
        return
    sub = buf[min_y:max_y + 1, min_x:max_x + 1]
    old_a = sub[:, :, 3]
    out_a = a + old_a * (1.0 - a)
    safe_a = np.maximum(out_a, 1e-6)
    for c in range(3):
        sub[:, :, c] = (col[c] * a + sub[:, :, c] * old_a * (1.0 - a)) / safe_a
    sub[:, :, 3] = out_a


def draw_leaf(buf, cx, cy, length, width, angle, col_base, col_tip, vein_col=None):
    h, w, _ = buf.shape
    rad = max(length, width) + 3
    min_x = max(0, int(cx - rad))
    max_x = min(w - 1, int(cx + rad))
    min_y = max(0, int(cy - rad))
    max_y = min(h - 1, int(cy + rad))
    if min_x > max_x or min_y > max_y:
        return
    yy, xx = np.mgrid[min_y:max_y + 1, min_x:max_x + 1]
    dx = xx - cx
    dy = yy - cy
    ca, sa = math.cos(angle), math.sin(angle)
    lx = dx * ca + dy * sa       # along leaf axis [-len..+len]
    ly = -dx * sa + dy * ca      # across leaf width
    u = lx / max(length, 1.0)    # -1..1
    # Natural pointed botanical leaf profile (widest at u=-0.15, tapered sharply at both ends)
    profile = np.clip(1.0 - u * u, 0.0, 1.0)
    profile = np.power(profile, 0.68) * (1.0 - 0.22 * np.clip(u, 0.0, 1.0))
    half_w = width * profile
    inside = (np.abs(u) <= 1.0) & (np.abs(ly) <= half_w + 1.2)
    if not np.any(inside):
        return
    dist_edge = half_w - np.abs(ly)
    a = np.where(np.abs(u) <= 1.0, np.clip(dist_edge / 1.4 + 0.5, 0.0, 1.0), 0.0)
    a *= np.clip((1.0 - np.abs(u)) * 6.0, 0.0, 1.0)

    t_tip = np.clip((u + 1.0) * 0.5, 0.0, 1.0)
    # Subtle fold shading left vs right half of leaf blade!
    side_shade = np.where(ly >= 0.0, 1.06, 0.91)
    midrib = np.exp(-np.square(ly / max(width * 0.10, 0.9))) * 0.25

    sub = buf[min_y:max_y + 1, min_x:max_x + 1]
    old_a = sub[:, :, 3]
    out_a = a + old_a * (1.0 - a)
    safe_a = np.maximum(out_a, 1e-6)
    for c in range(3):
        lc = (col_base[c] * (1.0 - t_tip) + col_tip[c] * t_tip) * side_shade
        if vein_col is not None:
            lc = lc * (1.0 - midrib) + vein_col[c] * midrib
        sub[:, :, c] = (lc * a + sub[:, :, c] * old_a * (1.0 - a)) / safe_a
    sub[:, :, 3] = out_a


def generate_acacia_texture(filepath, size=512):
    """Delicate East African Acacia tortilis compound feathery bipinnate leaf bough."""
    buf = np.zeros((size, size, 4), dtype=np.float32)
    rng = random.Random(25401)
    twig_col = (0.28, 0.22, 0.15)
    # Central branching twig fan radiating from bottom center
    main_branches = [
        ((0.50, 0.95), (0.50, 0.14), 5.5, 1.6),
        ((0.50, 0.78), (0.20, 0.44), 4.0, 1.3),
        ((0.50, 0.75), (0.82, 0.42), 4.0, 1.3),
        ((0.50, 0.54), (0.24, 0.22), 3.4, 1.1),
        ((0.50, 0.52), (0.76, 0.20), 3.4, 1.1),
        ((0.35, 0.62), (0.14, 0.58), 2.5, 1.0),
        ((0.66, 0.59), (0.88, 0.55), 2.5, 1.0),
    ]
    for (x0, y0), (x1, y1), r0, r1 in main_branches:
        draw_segment(buf, x0 * size, y0 * size, x1 * size, y1 * size, r0, r1, twig_col)

    # Dense lacy pinnate leaflets along every branch & sub-pinnae (authentic African savanna olive-sage green!)
    pal = [
        ((0.18, 0.30, 0.12), (0.30, 0.44, 0.17)),
        ((0.23, 0.36, 0.14), (0.38, 0.52, 0.20)),
        ((0.27, 0.39, 0.15), (0.44, 0.56, 0.22)),
        ((0.14, 0.24, 0.09), (0.24, 0.36, 0.13)),
    ]
    for (x0, y0), (x1, y1), _, _ in main_branches:
        dx, dy = (x1 - x0) * size, (y1 - y0) * size
        base_ang = math.atan2(dy, dx)
        # Sub-twigs (pinnae)
        for s in range(12):
            t = 0.14 + 0.84 * (s / 11.0)
            px = x0 * size + dx * t
            py = y0 * size + dy * t
            for side in (-1, 1):
                pin_ang = base_ang + side * rng.uniform(0.75, 1.25)
                pin_len = rng.uniform(36, 78) * (1.0 - 0.35 * t)
                ex = px + math.cos(pin_ang) * pin_len
                ey = py + math.sin(pin_ang) * pin_len
                draw_segment(buf, px, py, ex, ey, 1.5, 0.7, twig_col)
                # Tiny paired acacia leaflets along each pinna!
                n_leaf = rng.randint(6, 10)
                for li in range(n_leaf):
                    lt = 0.15 + 0.85 * (li / max(1, n_leaf - 1))
                    lx = px + (ex - px) * lt
                    ly = py + (ey - py) * lt
                    cb, ct = rng.choice(pal)
                    for ls in (-1, 1):
                        la = pin_ang + ls * rng.uniform(0.9, 1.35)
                        draw_leaf(buf, lx + math.cos(la) * 8, ly + math.sin(la) * 8,
                                  rng.uniform(11, 18), rng.uniform(4.2, 6.8), la, cb, ct)
    save_rgba_png(buf, filepath)


def generate_broadleaf_texture(filepath, size=512, blossom_tint=None):
    """Lush overlapping Kenyan rainforest / shade / Jacaranda broadleaf branch cluster."""
    buf = np.zeros((size, size, 4), dtype=np.float32)
    rng = random.Random(25402 if blossom_tint is None else 25409)
    twig_col = (0.26, 0.19, 0.12)
    branches = [
        ((0.50, 0.96), (0.50, 0.16), 6.0, 2.0),
        ((0.50, 0.78), (0.18, 0.45), 4.2, 1.4),
        ((0.50, 0.74), (0.82, 0.44), 4.2, 1.4),
        ((0.50, 0.50), (0.24, 0.20), 3.4, 1.2),
        ((0.50, 0.48), (0.76, 0.20), 3.4, 1.2),
    ]
    for (x0, y0), (x1, y1), r0, r1 in branches:
        draw_segment(buf, x0 * size, y0 * size, x1 * size, y1 * size, r0, r1, twig_col)

    if blossom_tint is None:
        pal = [
            ((0.10, 0.24, 0.08), (0.19, 0.39, 0.13)),
            ((0.14, 0.30, 0.10), (0.26, 0.47, 0.16)),
            ((0.18, 0.35, 0.12), (0.33, 0.54, 0.19)),
            ((0.08, 0.20, 0.07), (0.16, 0.32, 0.11)),
        ]
        vein = (0.34, 0.50, 0.20)
    else:
        # Nairobi Jacaranda violet-purple blossom + fresh green ferny foliage!
        pal = [
            ((0.36, 0.22, 0.64), (0.58, 0.42, 0.88)),
            ((0.44, 0.26, 0.74), (0.68, 0.52, 0.94)),
            ((0.30, 0.18, 0.56), (0.50, 0.34, 0.80)),
            ((0.16, 0.34, 0.14), (0.28, 0.48, 0.20)),
        ]
        vein = (0.70, 0.58, 0.96)

    # Layer dark interior leaves first, then brighter sunlit outer leaves
    for layer in range(2):
        bright = 0.82 if layer == 0 else 1.08
        for (x0, y0), (x1, y1), _, _ in branches:
            dx, dy = (x1 - x0) * size, (y1 - y0) * size
            base_ang = math.atan2(dy, dx)
            for k in range(16):
                t = rng.uniform(0.10, 1.02)
                side = -1 if (k % 2 == 0) else 1
                px = x0 * size + dx * t + rng.uniform(-22, 22)
                py = y0 * size + dy * t + rng.uniform(-22, 22)
                la = base_ang + side * rng.uniform(0.35, 1.35)
                cb, ct = rng.choice(pal)
                cb = tuple(min(1.0, c * bright) for c in cb)
                ct = tuple(min(1.0, c * bright) for c in ct)
                l_len = rng.uniform(28, 52) if blossom_tint is None else rng.uniform(20, 36)
                l_wid = l_len * rng.uniform(0.38, 0.54)
                draw_leaf(buf, px + math.cos(la) * l_len * 0.45, py + math.sin(la) * l_len * 0.45,
                          l_len, l_wid, la, cb, ct, vein)
    save_rgba_png(buf, filepath)


def generate_pine_bough_texture(filepath, size=512):
    """Feathery Mau/Timboroa Highland Pine & Cypress evergreen needle bough."""
    buf = np.zeros((size, size, 4), dtype=np.float32)
    rng = random.Random(25403)
    wood_col = (0.32, 0.21, 0.13)
    # Main woody shoot from bottom-center upward + side branchlets
    shoots = [
        ((0.50, 0.97), (0.50, 0.10), 6.5, 1.8),
        ((0.50, 0.80), (0.16, 0.48), 4.5, 1.4),
        ((0.50, 0.78), (0.84, 0.46), 4.5, 1.4),
        ((0.50, 0.58), (0.18, 0.28), 3.8, 1.2),
        ((0.50, 0.56), (0.82, 0.26), 3.8, 1.2),
        ((0.50, 0.36), (0.28, 0.14), 3.0, 1.0),
        ((0.50, 0.34), (0.72, 0.14), 3.0, 1.0),
    ]
    for (x0, y0), (x1, y1), r0, r1 in shoots:
        draw_segment(buf, x0 * size, y0 * size, x1 * size, y1 * size, r0, r1, wood_col)

    needle_pal = [
        (0.07, 0.19, 0.08),
        (0.10, 0.25, 0.10),
        (0.14, 0.31, 0.12),
        (0.19, 0.37, 0.15),
    ]
    for (x0, y0), (x1, y1), _, _ in shoots:
        dx, dy = (x1 - x0) * size, (y1 - y0) * size
        base_ang = math.atan2(dy, dx)
        steps = 46
        for i in range(steps):
            t = 0.08 + 0.92 * (i / max(1, steps - 1))
            px = x0 * size + dx * t
            py = y0 * size + dy * t
            for side in (-1, 1):
                for _ in range(2):
                    na = base_ang + side * rng.uniform(0.35, 1.15)
                    nlen = rng.uniform(22, 46) * (1.0 - 0.25 * t)
                    nx = px + math.cos(na) * nlen
                    ny = py + math.sin(na) * nlen
                    col = rng.choice(needle_pal)
                    draw_segment(buf, px, py, nx, ny, 2.2, 0.8, col)
    save_rgba_png(buf, filepath)


def generate_palm_frond_texture(filepath, size=512):
    """Authentic Coastal Kenyan Coconut Palm pinnate frond with individual serrated leaflets."""
    buf = np.zeros((size, size, 4), dtype=np.float32)
    rng = random.Random(25404)
    # Central woody rachis spine running bottom (y=0.98) to tip (y=0.03)
    draw_segment(buf, size * 0.50, size * 0.98, size * 0.50, size * 0.04, 8.0, 1.6, (0.38, 0.46, 0.18))

    pal = [
        ((0.14, 0.34, 0.09), (0.28, 0.52, 0.14)),
        ((0.18, 0.40, 0.11), (0.34, 0.58, 0.17)),
        ((0.22, 0.44, 0.12), (0.40, 0.62, 0.18)),
    ]
    n_pairs = 34
    for i in range(n_pairs):
        t = i / float(n_pairs - 1)  # 0 at base, 1 at tip
        y = size * (0.94 - t * 0.88)
        # Envelope widest at middle of palm frond, tapering cleanly to stem & tip
        env = math.sin(math.pow(t, 0.78) * math.pi)
        leaflet_len = max(18.0, size * 0.44 * env * rng.uniform(0.90, 1.06))
        for side in (-1, 1):
            # Sweep slightly forward toward tip (-Y in image space)
            ang = (-math.pi * 0.5) + side * (1.08 - 0.42 * t + rng.uniform(-0.07, 0.07))
            cb, ct = rng.choice(pal)
            cx = size * 0.50 + math.cos(ang) * leaflet_len * 0.52
            cy = y + math.sin(ang) * leaflet_len * 0.52
            draw_leaf(buf, cx, cy, leaflet_len * 0.56, rng.uniform(5.2, 8.2), ang, cb, ct, (0.36, 0.56, 0.20))
    save_rgba_png(buf, filepath)


def generate_sugarcane_texture(filepath, size=512):
    """Tall dense Kenyan Awendo/Mumias segmented sugarcane stalks & arching ribbon leaves."""
    buf = np.zeros((size, size, 4), dtype=np.float32)
    rng = random.Random(25405)
    # 5 segmented yellow-green cane stalks
    stalk_xs = [0.24, 0.37, 0.50, 0.63, 0.76]
    for sx in stalk_xs:
        x_bot = sx * size + rng.uniform(-10, 10)
        x_top = sx * size + rng.uniform(-22, 22)
        draw_segment(buf, x_bot, size * 0.98, x_top, size * 0.26, 7.5, 4.5, (0.46, 0.58, 0.20))
        # Dark joint nodes every ~12% height
        for ni in range(6):
            nt = 0.15 + ni * 0.12
            nx = x_bot + (x_top - x_bot) * nt
            ny = size * (0.98 - nt * 0.72)
            draw_segment(buf, nx - 7, ny, nx + 7, ny, 2.0, 2.0, (0.28, 0.38, 0.14))
        # Graceful arching long cane ribbon leaves fanning off the upper stalk!
        for li in range(9):
            lt = 0.35 + 0.65 * (li / 8.0)
            lx = x_bot + (x_top - x_bot) * lt
            ly = size * (0.98 - lt * 0.72)
            side = -1 if (li % 2 == 0) else 1
            ang = -math.pi * 0.5 + side * rng.uniform(0.35, 1.15)
            llen = rng.uniform(85, 145)
            draw_leaf(buf, lx + math.cos(ang) * llen * 0.45, ly + math.sin(ang) * llen * 0.45,
                      llen * 0.54, rng.uniform(7.0, 11.5), ang, (0.20, 0.44, 0.12), (0.40, 0.66, 0.20))
    save_rgba_png(buf, filepath)


# ==============================================================================
# 2. BLENDER 5.3 ORGANIC BRANCHING 3D TREE BUILDERS
# ==============================================================================
def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_bark_mat(name, tint=(0.62, 0.52, 0.44), roughness=0.90):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = 0.0
    bark_path = os.path.join(CC0_DIR, "CC0_Bark_Albedo.jpg")
    if os.path.isfile(bark_path):
        img = bpy.data.images.load(bark_path, check_existing=True)
        if img.size[0] > 512:
            img.scale(512, 512)
        try:
            img.pack()
        except Exception:
            pass
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = 'RGBA'
        mix.blend_type = 'MULTIPLY'
        mix.inputs["Factor"].default_value = 1.0
        mix.inputs[7].default_value = (*tint, 1.0)
        nt.links.new(tex.outputs["Color"], mix.inputs[6])
        nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = (*tint, 1.0)
    return mat


def make_foliage_mat(name, png_path, roughness=0.72):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = 0.0
    if os.path.isfile(png_path):
        img = bpy.data.images.load(png_path, check_existing=True)
        try:
            img.pack()
        except Exception:
            pass
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        nt.links.new(tex.outputs["Alpha"], bsdf.inputs["Alpha"])
    if hasattr(mat, "blend_method"):
        mat.blend_method = 'CLIP'
        mat.alpha_threshold = 0.36
    mat.use_backface_culling = False
    return mat


def add_spline_tube(bm, points, radii, segs=8, uv_v_scale=0.55, noise_amp=0.0, rng=None, ring_ribs=0.0):
    """Builds a smooth organic curved bark tube along a 3D spine with optional fluted ribs/bark bump."""
    uv_layer = bm.loops.layers.uv.verify()
    rings = []
    v_acc = 0.0
    prev_up = Vector((1.0, 0.0, 0.0))

    for i, pt in enumerate(points):
        p = Vector(pt)
        if i == 0:
            tang = (Vector(points[1]) - p).normalized()
        elif i == len(points) - 1:
            tang = (p - Vector(points[i - 1])).normalized()
        else:
            tang = (Vector(points[i + 1]) - Vector(points[i - 1])).normalized()
        if i > 0:
            v_acc += (p - Vector(points[i - 1])).length * uv_v_scale

        # Parallel-transport frame to prevent twisting
        side = tang.cross(prev_up)
        if side.length < 1e-4:
            alt = Vector((0.0, 1.0, 0.0)) if abs(tang.x) > 0.8 else Vector((1.0, 0.0, 0.0))
            side = tang.cross(alt)
        side.normalize()
        up = side.cross(tang).normalized()
        prev_up = up

        r = radii[i]
        ring = []
        for s in range(segs):
            ang = (s / float(segs)) * math.pi * 2.0
            rib = 1.0 + ring_ribs * math.sin(ang * 5.0 + i * 0.4) if ring_ribs > 0.0 else 1.0
            n_jit = 1.0 + (rng.uniform(-noise_amp, noise_amp) if (rng and noise_amp > 0.0) else 0.0)
            rr = r * rib * n_jit
            radial = side * math.cos(ang) + up * math.sin(ang)
            ring.append(bm.verts.new(p + radial * rr))
        rings.append((ring, v_acc))

    for i in range(len(rings) - 1):
        r0, v0 = rings[i]
        r1, v1 = rings[i + 1]
        for s in range(segs):
            sn = (s + 1) % segs
            try:
                f = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
                u0, u1 = s / float(segs), (s + 1) / float(segs)
                f.loops[0][uv_layer].uv = (u0, v0)
                f.loops[1][uv_layer].uv = (u1, v0)
                f.loops[2][uv_layer].uv = (u1, v1)
                f.loops[3][uv_layer].uv = (u0, v1)
                f.smooth = True
            except ValueError:
                pass


def add_curved_leaf_card(bm, origin, rot_euler, width, length, arch_drop=0.22, v_fold=0.14, segs_l=3):
    """Creates a realistic arched & gently V-folded 3D botanical branch/frond card (NEVER a flat billboard!)."""
    uv_layer = bm.loops.layers.uv.verify()
    mat = Matrix.Translation(Vector(origin)) @ Euler(rot_euler, 'XYZ').to_matrix().to_4x4()

    rows = []
    for i in range(segs_l + 1):
        t = i / float(segs_l)  # 0 at stem, 1 at outer tip
        y = t * length
        z_arch = math.sin(t * math.pi * 0.72) * (arch_drop * 0.55) - (t * t) * arch_drop
        # Width gently bows across the branch
        hw = width * 0.5
        vL = bm.verts.new(mat @ Vector((-hw, y, z_arch - v_fold)))
        vM = bm.verts.new(mat @ Vector((0.0, y, z_arch + v_fold * 0.45)))
        vR = bm.verts.new(mat @ Vector(( hw, y, z_arch - v_fold)))
        rows.append((vL, vM, vR, t))

    for i in range(segs_l):
        l0, m0, r0, t0 = rows[i]
        l1, m1, r1, t1 = rows[i + 1]
        # Left half strip
        f1 = bm.faces.new((l0, m0, m1, l1))
        f1.loops[0][uv_layer].uv = (0.0, 1.0 - t0)
        f1.loops[1][uv_layer].uv = (0.5, 1.0 - t0)
        f1.loops[2][uv_layer].uv = (0.5, 1.0 - t1)
        f1.loops[3][uv_layer].uv = (0.0, 1.0 - t1)
        f1.smooth = True
        # Right half strip
        f2 = bm.faces.new((m0, r0, r1, m1))
        f2.loops[0][uv_layer].uv = (0.5, 1.0 - t0)
        f2.loops[1][uv_layer].uv = (1.0, 1.0 - t0)
        f2.loops[2][uv_layer].uv = (1.0, 1.0 - t1)
        f2.loops[3][uv_layer].uv = (0.5, 1.0 - t1)
        f2.smooth = True


def finalize_mesh_obj(name, bm, mat, parent, col):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.data.materials.append(mat)
    col.objects.link(obj)
    if parent:
        obj.parent = parent
    return obj


def build_acacia_tree(col, mat_bark, mat_leaf):
    """Iconic East African Flat-Topped Umbrella Acacia (Narok, Rift Valley, Tsavo, Nyanza)."""
    rng = random.Random(101)
    root = bpy.data.objects.new("Kenya_Tree_Acacia_Real", None)
    col.objects.link(root)

    bm_wood = bmesh.new()
    # Curved organic furrowed trunk + 4 root flares
    trunk_pts = [(0.0, 0.0, -0.15), (0.04, 0.02, 0.7), (0.14, -0.06, 1.8), (0.08, 0.04, 3.0), (0.02, 0.05, 3.8)]
    trunk_rad = [0.34, 0.25, 0.21, 0.17, 0.14]
    add_spline_tube(bm_wood, trunk_pts, trunk_rad, segs=9, noise_amp=0.06, rng=rng)

    for r in range(4):
        ang = r * math.pi * 0.5 + 0.35
        rpts = [(math.cos(ang) * 0.08, math.sin(ang) * 0.08, 0.45),
                (math.cos(ang) * 0.34, math.sin(ang) * 0.34, 0.05),
                (math.cos(ang) * 0.62, math.sin(ang) * 0.62, -0.35)]
        add_spline_tube(bm_wood, rpts, [0.16, 0.11, 0.06], segs=6)

    # 6 wide-spreading primary umbrella limbs + 12 secondary fork branches!
    fork = Vector((0.04, 0.04, 3.35))
    crown_anchors = []
    for b in range(6):
        ang = (b / 6.0) * math.pi * 2.0 + rng.uniform(-0.22, 0.22)
        reach = rng.uniform(2.8, 3.9)
        top_z = rng.uniform(5.2, 5.95)
        mid = fork + Vector((math.cos(ang) * reach * 0.52, math.sin(ang) * reach * 0.52, (top_z - fork.z) * 0.65))
        tip = fork + Vector((math.cos(ang) * reach, math.sin(ang) * reach, top_z - fork.z))
        add_spline_tube(bm_wood, [fork, mid, tip], [0.13, 0.085, 0.035], segs=7)
        crown_anchors.append((tip, ang))
        # Two forked sub-branches fanning out horizontally into the flat umbrella layer
        for sub_s in (-1, 1):
            sa = ang + sub_s * rng.uniform(0.45, 0.80)
            sub_tip = mid + Vector((math.cos(sa) * 1.95, math.sin(sa) * 1.95, rng.uniform(1.0, 1.55)))
            add_spline_tube(bm_wood, [mid, (mid + sub_tip) * 0.5 + Vector((0, 0, 0.18)), sub_tip], [0.075, 0.045, 0.02], segs=5)
            crown_anchors.append((sub_tip, sa))

    # Central upper crown stem
    top_center = fork + Vector((0.0, 0.0, 2.65))
    add_spline_tube(bm_wood, [fork, fork + Vector((0.12, -0.08, 1.4)), top_center], [0.11, 0.07, 0.03], segs=6)
    crown_anchors.append((top_center, 0.0))

    finalize_mesh_obj("Acacia_Trunk", bm_wood, mat_bark, root, col)

    # Layered sculpted flat-topped horizontal umbrella canopy boughs (volumetric from ground & air!)
    bm_leaf = bmesh.new()
    for pos, ang in crown_anchors:
        for k in range(5):
            yaw = ang + (k - 2) * 0.78 + rng.uniform(-0.30, 0.30)
            pitch = rng.uniform(-0.34, 0.38) if k >= 3 else rng.uniform(-0.16, 0.22)
            roll = rng.uniform(-0.32, 0.32)
            orig = pos + Vector((rng.uniform(-0.65, 0.65), rng.uniform(-0.65, 0.65), rng.uniform(-0.32, 0.38)))
            add_curved_leaf_card(bm_leaf, orig - Vector((math.sin(yaw) * -0.5, math.cos(yaw) * 0.5, 0)),
                                 (pitch, roll, yaw), width=rng.uniform(2.3, 3.1), length=rng.uniform(2.3, 3.1),
                                 arch_drop=0.44, v_fold=0.18, segs_l=3)
    # Upper sunlit umbrella crown cap
    for k in range(12):
        yaw = (k / 12.0) * math.pi * 2.0 + rng.uniform(-0.2, 0.2)
        rad_k = 0.5 + (k % 3) * 0.75
        orig = Vector((math.cos(yaw) * rad_k, math.sin(yaw) * rad_k, 5.95 + rng.uniform(-0.22, 0.30)))
        add_curved_leaf_card(bm_leaf, orig, (rng.uniform(-0.24, 0.24), rng.uniform(-0.22, 0.22), yaw - math.pi * 0.5),
                             width=2.8, length=3.1, arch_drop=0.45, v_fold=0.16, segs_l=3)

    finalize_mesh_obj("Acacia_Canopy", bm_leaf, mat_leaf, root, col)
    return root


def build_pine_tree(col, mat_bark, mat_leaf):
    """Towering Mau / Timboroa / Karura Montane Pine & Cypress (lush full volumetric drooping needle boughs!)."""
    rng = random.Random(202)
    root = bpy.data.objects.new("Kenya_Tree_Pine_Real", None)
    col.objects.link(root)

    bm_wood = bmesh.new()
    trunk_pts = [(0.0, 0.0, -0.35), (0.04, 0.02, 2.8), (-0.05, 0.06, 6.2), (0.06, -0.04, 9.8), (0.02, 0.0, 13.4)]
    trunk_rad = [0.42, 0.30, 0.21, 0.12, 0.03]
    add_spline_tube(bm_wood, trunk_pts, trunk_rad, segs=8, noise_amp=0.05, rng=rng)
    for r in range(4):
        ang = r * math.pi * 0.5 + 0.25
        add_spline_tube(bm_wood, [(0, 0, 0.45), (math.cos(ang) * 0.45, math.sin(ang) * 0.45, 0.02),
                                  (math.cos(ang) * 0.72, math.sin(ang) * 0.72, -0.38)], [0.16, 0.11, 0.05], segs=5)

    bm_leaf = bmesh.new()
    # 12 dense staggered evergreen branch whorls from z=2.6m up to 13.5m!
    tiers = [
        (2.8,  3.35, 9, 2.75, 3.35),
        (3.8,  3.15, 9, 2.60, 3.15),
        (4.8,  2.95, 8, 2.45, 2.95),
        (5.8,  2.70, 8, 2.30, 2.75),
        (6.8,  2.42, 7, 2.15, 2.50),
        (7.8,  2.12, 7, 1.95, 2.25),
        (8.8,  1.82, 6, 1.75, 2.00),
        (9.7,  1.52, 6, 1.55, 1.75),
        (10.6, 1.24, 5, 1.35, 1.50),
        (11.4, 0.96, 5, 1.15, 1.28),
        (12.2, 0.68, 4, 0.92, 1.05),
        (12.9, 0.42, 4, 0.72, 0.85),
    ]
    for t_idx, (tz, reach, count, w_bough, l_bough) in enumerate(tiers):
        for bi in range(count):
            ang = (bi / float(count)) * math.pi * 2.0 + t_idx * 0.73 + rng.uniform(-0.22, 0.22)
            base_pt = Vector((math.cos(ang) * 0.10, math.sin(ang) * 0.10, tz + rng.uniform(-0.24, 0.24)))
            yaw = ang - math.pi * 0.5
            droop_pitch = rng.uniform(-0.42, -0.16)  # Rich drooping conifer sweep!
            # Primary sweeping needle bough
            add_curved_leaf_card(bm_leaf, base_pt, (droop_pitch, rng.uniform(-0.22, 0.22), yaw),
                                 width=w_bough * rng.uniform(0.92, 1.16), length=l_bough * rng.uniform(0.92, 1.12),
                                 arch_drop=0.62, v_fold=0.28, segs_l=3)
            # Cross-tilted volumetric bough so tree looks lush & full from eye-level (no bare pole gap!)
            add_curved_leaf_card(bm_leaf, base_pt + Vector((0, 0, 0.30)),
                                 (droop_pitch + 0.15, 0.58 * (1 if bi % 2 == 0 else -1), yaw + rng.uniform(-0.18, 0.18)),
                                 width=w_bough * 0.86, length=l_bough * 0.90, arch_drop=0.48, v_fold=0.22, segs_l=2)

    # Lush spire crown top
    for k in range(5):
        yaw = k * (math.pi * 2.0 / 5.0)
        add_curved_leaf_card(bm_leaf, Vector((0, 0, 12.9)), (0.65, 0.32, yaw), width=1.15, length=1.65, arch_drop=0.20, v_fold=0.14, segs_l=2)

    finalize_mesh_obj("Pine_Trunk", bm_wood, mat_bark, root, col)
    finalize_mesh_obj("Pine_Canopy", bm_leaf, mat_leaf, root, col)
    return root


def build_rainforest_tree(col, mat_bark, mat_leaf, obj_name="Kenya_Tree_Rainforest_Real", scale_h=1.0):
    """Lush Kakamega Tropical Rainforest Broadleaf Giant OR Nairobi Jacaranda Shade Tree."""
    rng = random.Random(303 if scale_h >= 0.9 else 404)
    root = bpy.data.objects.new(obj_name, None)
    col.objects.link(root)

    bm_wood = bmesh.new()
    h = 7.5 * scale_h
    trunk_pts = [(0.0, 0.0, -0.2), (0.06, -0.04, h * 0.25), (-0.08, 0.06, h * 0.58), (0.05, 0.04, h * 0.88), (0.0, 0.0, h)]
    trunk_rad = [0.54 * scale_h, 0.38 * scale_h, 0.30 * scale_h, 0.23 * scale_h, 0.18 * scale_h]
    add_spline_tube(bm_wood, trunk_pts, trunk_rad, segs=9, noise_amp=0.06, rng=rng, ring_ribs=0.10)

    # Buttress roots (anchored cleanly underground!)
    for r in range(5):
        ang = r * (math.pi * 2.0 / 5.0) + rng.uniform(-0.2, 0.2)
        add_spline_tube(bm_wood, [(0, 0, h * 0.14), (math.cos(ang) * 0.52 * scale_h, math.sin(ang) * 0.52 * scale_h, 0.04),
                                  (math.cos(ang) * 0.88 * scale_h, math.sin(ang) * 0.88 * scale_h, -0.45)],
                        [0.24 * scale_h, 0.15 * scale_h, 0.07 * scale_h], segs=6)

    fork = Vector((0.0, 0.0, h * 0.82))
    bm_leaf = bmesh.new()
    # 7 spreading structural limbs + domed overlapping broadleaf clusters
    limb_tips = []
    for i in range(7):
        ang = (i / 7.0) * math.pi * 2.0 + rng.uniform(-0.2, 0.2)
        reach = rng.uniform(3.2, 4.4) * scale_h
        rise = rng.uniform(2.6, 4.2) * scale_h
        mid = fork + Vector((math.cos(ang) * reach * 0.55, math.sin(ang) * reach * 0.55, rise * 0.62))
        tip = fork + Vector((math.cos(ang) * reach, math.sin(ang) * reach, rise))
        add_spline_tube(bm_wood, [fork, mid, tip], [0.18 * scale_h, 0.11 * scale_h, 0.04 * scale_h], segs=6)
        limb_tips.append((mid, ang))
        limb_tips.append((tip, ang))
        # Forked secondary limb
        sa = ang + rng.choice((-1, 1)) * 0.65
        stip = mid + Vector((math.cos(sa) * reach * 0.55, math.sin(sa) * reach * 0.55, rise * 0.50))
        add_spline_tube(bm_wood, [mid, stip], [0.10 * scale_h, 0.035 * scale_h], segs=5)
        limb_tips.append((stip, sa))

    crown_top = fork + Vector((0.0, 0.0, 4.8 * scale_h))
    add_spline_tube(bm_wood, [fork, crown_top], [0.16 * scale_h, 0.04 * scale_h], segs=6)
    limb_tips.append((crown_top, 0.0))

    # Rich multi-angle arched leaf boughs forming a full, lush organic dome!
    for pt, ang in limb_tips:
        for k in range(5):
            yaw = ang + k * 1.26 + rng.uniform(-0.35, 0.35)
            pitch = rng.uniform(-0.48, 0.55)
            roll = rng.uniform(-0.55, 0.55)
            add_curved_leaf_card(bm_leaf, pt + Vector((rng.uniform(-0.5, 0.5), rng.uniform(-0.5, 0.5), rng.uniform(-0.4, 0.4))) * scale_h,
                                 (pitch, roll, yaw), width=rng.uniform(2.8, 3.8) * scale_h, length=rng.uniform(2.9, 3.9) * scale_h,
                                 arch_drop=0.55 * scale_h, v_fold=0.22 * scale_h, segs_l=3)

    finalize_mesh_obj(obj_name + "_Trunk", bm_wood, mat_bark, root, col)
    finalize_mesh_obj(obj_name + "_Canopy", bm_leaf, mat_leaf, root, col)
    return root


def build_palm_tree(col, mat_bark, mat_leaf):
    """Authentic Mombasa / Kilifi / Malindi & Lake Victoria Curved Coconut Palm with 16 Arched 3D Fronds & Coconuts!"""
    rng = random.Random(505)
    root = bpy.data.objects.new("Kenya_Tree_Palm_Real", None)
    col.objects.link(root)

    bm_wood = bmesh.new()
    # Graceful coastal breeze curve with 18 ringed leaf-scar segments!
    n_segs = 18
    pts = []
    rads = []
    for i in range(n_segs + 1):
        t = i / float(n_segs)
        x = math.sin(t * math.pi * 0.78) * 1.15 + t * 0.35
        y = math.sin(t * math.pi * 0.55) * 0.25
        z = -0.20 + t * 9.2
        # Subtle coconut palm trunk ring ridges!
        base_r = 0.36 * (1.0 - t) ** 1.3 + 0.13
        if i == 0:
            base_r *= 1.32
        elif i % 2 == 1:
            base_r *= 1.07
        pts.append((x, y, z))
        rads.append(base_r)
    add_spline_tube(bm_wood, pts, rads, segs=9)

    # Cluster of 7 coconuts tucked cleanly under the crownshaft!
    crown = Vector(pts[-1])
    for ci in range(7):
        ca = (ci / 7.0) * math.pi * 2.0
        cpos = crown + Vector((math.cos(ca) * 0.24, math.sin(ca) * 0.24, -0.28 - (ci % 2) * 0.12))
        bmesh.ops.create_icosphere(bm_wood, subdivisions=1, radius=0.14,
                                   matrix=Matrix.Translation(cpos) @ Matrix.Diagonal((0.92, 0.92, 1.18, 1.0)))

    finalize_mesh_obj("Palm_Trunk", bm_wood, mat_bark, root, col)

    # 16 gracefully arching V-folded 3D pinnate palm fronds (3 tiers: lower drooping, mid spreading, upper rising!)
    bm_leaf = bmesh.new()
    frond_tiers = [
        (6, 0.08, 0.20, 3.65, 1.55, 1.55),   # Lower mature drooping fronds
        (6, 0.32, 0.52, 3.45, 1.45, 1.20),   # Mid sweeping fronds
        (4, 0.72, 0.96, 2.55, 1.20, 0.65),   # Upper young rising fronds
    ]
    for tier_i, (cnt, p_min, p_max, f_len, f_wid, f_drop) in enumerate(frond_tiers):
        for fi in range(cnt):
            yaw = (fi / float(cnt)) * math.pi * 2.0 + tier_i * 0.52 + rng.uniform(-0.18, 0.18)
            pitch = rng.uniform(p_min, p_max)
            roll = rng.uniform(-0.14, 0.14)
            add_curved_leaf_card(bm_leaf, crown + Vector((0, 0, -0.05 + tier_i * 0.09)),
                                 (pitch, roll, yaw), width=f_wid, length=f_len * rng.uniform(0.92, 1.08),
                                 arch_drop=f_drop, v_fold=0.22, segs_l=5)

    finalize_mesh_obj("Palm_Canopy", bm_leaf, mat_leaf, root, col)
    return root


def build_baobab_tree(col, mat_bark, mat_leaf):
    """Iconic Tsavo / Voi / Mombasa Coast Sculpted Fluted Bottle-Trunk Baobab Tree!"""
    rng = random.Random(606)
    root = bpy.data.objects.new("Kenya_Tree_Baobab_Real", None)
    col.objects.link(root)

    bm_wood = bmesh.new()
    # Massive fluted bottle trunk
    pts = [(0.0, 0.0, -0.35), (0.04, 0.02, 1.2), (0.10, -0.04, 3.0), (0.06, 0.04, 5.0), (0.0, 0.0, 6.6)]
    rads = [1.75, 1.48, 1.32, 1.08, 0.78]
    add_spline_tube(bm_wood, pts, rads, segs=12, noise_amp=0.06, rng=rng, ring_ribs=0.14)

    # Massive root buttresses anchoring into red Tsavo earth
    for r in range(6):
        ang = r * (math.pi * 2.0 / 6.0) + rng.uniform(-0.18, 0.18)
        add_spline_tube(bm_wood, [(math.cos(ang) * 0.7, math.sin(ang) * 0.7, 1.8),
                                  (math.cos(ang) * 1.65, math.sin(ang) * 1.65, 0.45),
                                  (math.cos(ang) * 2.35, math.sin(ang) * 2.35, -0.35)],
                        [0.52, 0.34, 0.14], segs=6)

    # Twisted root-like Baobab crown limbs + gnarled twigs!
    crown = Vector((0.0, 0.0, 6.2))
    bm_leaf = bmesh.new()
    for i in range(7):
        ang = (i / 7.0) * math.pi * 2.0 + rng.uniform(-0.22, 0.22)
        reach = rng.uniform(3.4, 4.6)
        rise = rng.uniform(2.6, 3.8)
        p1 = crown + Vector((math.cos(ang) * reach * 0.48, math.sin(ang) * reach * 0.48, rise * 0.55))
        p2 = crown + Vector((math.cos(ang) * reach, math.sin(ang) * reach, rise))
        add_spline_tube(bm_wood, [crown, p1, p2], [0.44, 0.24, 0.08], segs=7)
        for s in (-1, 1):
            sa = ang + s * rng.uniform(0.45, 0.85)
            twig = p1 + Vector((math.cos(sa) * 2.1, math.sin(sa) * 2.1, rng.uniform(1.3, 2.2)))
            add_spline_tube(bm_wood, [p1, twig], [0.19, 0.05], segs=5)
            # Sparse Baobab leaf tuft at twig ends
            for k in range(2):
                add_curved_leaf_card(bm_leaf, twig, (rng.uniform(-0.2, 0.35), rng.uniform(-0.3, 0.3), sa + k * 2.6),
                                     width=2.1, length=2.2, arch_drop=0.30, v_fold=0.14, segs_l=2)
        add_curved_leaf_card(bm_leaf, p2, (rng.uniform(-0.2, 0.3), rng.uniform(-0.25, 0.25), ang - math.pi * 0.5),
                             width=2.3, length=2.4, arch_drop=0.35, v_fold=0.14, segs_l=2)

    finalize_mesh_obj("Baobab_Trunk", bm_wood, mat_bark, root, col)
    finalize_mesh_obj("Baobab_Canopy", bm_leaf, mat_leaf, root, col)
    return root


def build_natural_rift_boulder(col):
    """Stratified natural Rift Valley volcanic basalt rock outcrop (replaces spiky brown lumps!)."""
    rng = random.Random(707)
    root = bpy.data.objects.new("Kenya_Rift_Boulder_Cliff", None)
    col.objects.link(root)

    mat_rock = bpy.data.materials.new("KR_RiftBasaltStratified")
    mat_rock.use_nodes = True
    nt = mat_rock.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = 0.92
    stone_path = os.path.join(CC0_DIR, "CC0_KenyaStoneWall_Albedo.jpg")
    if os.path.isfile(stone_path):
        img = bpy.data.images.load(stone_path, check_existing=True)
        if img.size[0] > 512:
            img.scale(512, 512)
        try:
            img.pack()
        except Exception:
            pass
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = 'RGBA'
        mix.blend_type = 'MULTIPLY'
        mix.inputs["Factor"].default_value = 1.0
        mix.inputs[7].default_value = (0.58, 0.54, 0.49, 1.0)
        nt.links.new(tex.outputs["Color"], mix.inputs[6])
        nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = (0.44, 0.41, 0.37, 1.0)

    bm = bmesh.new()
    # 3 nested weathered flat-topped basalt boulders forming a realistic escarpment rock cluster!
    rocks = [
        ((0.0, 0.0, 0.85),  (3.2, 2.3, 1.35), 0.15),
        ((-2.1, 0.9, 0.55), (1.8, 1.5, 0.95), -0.4),
        ((2.0, -0.7, 0.48), (1.6, 1.3, 0.82), 0.75),
    ]
    for loc, scl, yaw in rocks:
        ret = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0,
                                         matrix=Matrix.Translation(Vector(loc)) @ Euler((0, 0, yaw), 'XYZ').to_matrix().to_4x4() @ Matrix.Diagonal((*scl, 1.0)))
        for v in ret["verts"]:
            # Smooth low-frequency geological strata (NO spiky random jitter!)
            co = v.co
            strata = 0.10 * math.sin(co.z * 3.8 + co.x * 0.4) + 0.08 * math.cos(co.x * 1.1 + co.y * 0.9)
            co.x *= (1.0 + strata)
            co.y *= (1.0 - strata * 0.7)
            if co.z > 0.4:
                co.z = min(co.z, loc[2] + scl[2] * 0.78)  # Natural weathered table top
            if co.z < -0.25:
                co.z = -0.25

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        f.smooth = False  # Crisp faceted rock planes!
        n = f.normal
        for loop in f.loops:
            c = loop.vert.co
            loop[uv_layer].uv = ((c.x + c.y) * 0.35, c.z * 0.35) if abs(n.z) < 0.7 else (c.x * 0.35, c.y * 0.35)

    finalize_mesh_obj("RiftBasaltCluster", bm, mat_rock, root, col)
    return root


def build_lush_grass_tuft(col):
    """Curved multi-blade wild Kenyan savanna & roadside grass clump."""
    rng = random.Random(808)
    root = bpy.data.objects.new("Kenya_Grass_Tuft_Cluster", None)
    col.objects.link(root)

    mat_grass = bpy.data.materials.new("KR_LushGrassBlade")
    mat_grass.use_nodes = True
    bsdf = mat_grass.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (0.28, 0.44, 0.16, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.78

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.verify()
    for i in range(18):
        ang = (i / 18.0) * math.pi * 2.0 + rng.uniform(-0.2, 0.2)
        dist = rng.uniform(0.02, 0.55)
        bx, by = math.cos(ang) * dist, math.sin(ang) * dist
        h = rng.uniform(0.32, 0.72)
        lean = rng.uniform(0.18, 0.44)
        bw = rng.uniform(0.035, 0.062)
        dx, dy = math.cos(ang), math.sin(ang)
        sx, sy = -dy, dx

        v0 = bm.verts.new((bx - sx * bw, by - sy * bw, -0.02))
        v1 = bm.verts.new((bx + sx * bw, by + sy * bw, -0.02))
        v2 = bm.verts.new((bx + dx * lean * 0.45 + sx * bw * 0.65, by + dy * lean * 0.45 + sy * bw * 0.65, h * 0.55))
        v3 = bm.verts.new((bx + dx * lean * 0.45 - sx * bw * 0.65, by + dy * lean * 0.45 - sy * bw * 0.65, h * 0.55))
        vt = bm.verts.new((bx + dx * lean, by + dy * lean, h))

        f1 = bm.faces.new((v0, v1, v2, v3))
        f2 = bm.faces.new((v3, v2, vt))
        for f in (f1, f2):
            f.smooth = True
            for loop in f.loops:
                loop[uv_layer].uv = (0.5, min(1.0, max(0.0, loop.vert.co.z / h)))

    finalize_mesh_obj("WildGrassBlades", bm, mat_grass, root, col)
    return root


def export_glb(root_obj, out_path):
    bpy.ops.object.select_all(action='DESELECT')
    stack = [root_obj]
    while stack:
        o = stack.pop()
        o.select_set(True)
        for ch in o.children:
            stack.append(ch)
    bpy.context.view_layer.objects.active = root_obj
    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format='GLB',
        use_selection=True,
        export_yup=True,
        export_apply=True,
        export_texcoords=True,
        export_normals=True,
        export_materials='EXPORT',
        export_image_format='AUTO',
    )
    kb = os.path.getsize(out_path) / 1024.0
    print(f"[EXPORTED] {os.path.basename(out_path)} ({kb:.1f} KB)")


def main():
    clear_scene()
    # 1. Generate all crisp high-res botanical alpha foliage textures!
    tex_acacia    = os.path.join(FLORA_TEX_DIR, "Foliage_Acacia_Canopy.png")
    tex_broadleaf = os.path.join(FLORA_TEX_DIR, "Foliage_Broadleaf_Branch.png")
    tex_pine      = os.path.join(FLORA_TEX_DIR, "Foliage_Pine_Bough.png")
    tex_palm      = os.path.join(FLORA_TEX_DIR, "Foliage_Palm_Frond.png")
    tex_jacaranda = os.path.join(FLORA_TEX_DIR, "Foliage_Jacaranda_Blossom.png")
    tex_sugarcane = os.path.join(FLORA_TEX_DIR, "Foliage_Sugarcane_Stalk.png")

    generate_acacia_texture(tex_acacia, 512)
    generate_broadleaf_texture(tex_broadleaf, 512, blossom_tint=None)
    generate_pine_bough_texture(tex_pine, 512)
    generate_palm_frond_texture(tex_palm, 512)
    generate_broadleaf_texture(tex_jacaranda, 512, blossom_tint="jacaranda")
    generate_sugarcane_texture(tex_sugarcane, 512)

    # 2. Build & export each photoreal 3D botanical tree cleanly!
    col = bpy.context.scene.collection
    mat_bark_acacia = make_bark_mat("Mat_Bark_Acacia", (0.64, 0.56, 0.48))
    mat_bark_pine   = make_bark_mat("Mat_Bark_Pine",   (0.46, 0.34, 0.24))
    mat_bark_palm   = make_bark_mat("Mat_Bark_Palm",   (0.68, 0.60, 0.50))
    mat_bark_baobab = make_bark_mat("Mat_Bark_Baobab", (0.66, 0.60, 0.56))

    mat_leaf_acacia    = make_foliage_mat("Mat_Leaf_Acacia",    tex_acacia)
    mat_leaf_broadleaf = make_foliage_mat("Mat_Leaf_Broadleaf", tex_broadleaf)
    mat_leaf_pine      = make_foliage_mat("Mat_Leaf_Pine",      tex_pine)
    mat_leaf_palm      = make_foliage_mat("Mat_Leaf_Palm",      tex_palm)
    mat_leaf_jacaranda = make_foliage_mat("Mat_Leaf_Jacaranda", tex_jacaranda)

    assets = [
        (build_acacia_tree(col, mat_bark_acacia, mat_leaf_acacia),
         os.path.join(TREES_OUT_DIR, "Kenya_Tree_Acacia_Real.glb")),
        (build_pine_tree(col, mat_bark_pine, mat_leaf_pine),
         os.path.join(TREES_OUT_DIR, "Kenya_Tree_Pine_Real.glb")),
        (build_rainforest_tree(col, mat_bark_acacia, mat_leaf_broadleaf, "Kenya_Tree_Rainforest_Real", scale_h=1.18),
         os.path.join(TREES_OUT_DIR, "Kenya_Tree_Rainforest_Real.glb")),
        (build_palm_tree(col, mat_bark_palm, mat_leaf_palm),
         os.path.join(TREES_OUT_DIR, "Kenya_Tree_Palm_Real.glb")),
        (build_baobab_tree(col, mat_bark_baobab, mat_leaf_acacia),
         os.path.join(TREES_OUT_DIR, "Kenya_Tree_Baobab_Real.glb")),
        (build_rainforest_tree(col, mat_bark_acacia, mat_leaf_jacaranda, "Kenya_Tree_Jacaranda_Real", scale_h=0.68),
         os.path.join(TREES_OUT_DIR, "Kenya_Tree_Jacaranda_Real.glb")),
        (build_natural_rift_boulder(col),
         os.path.join(REALISM_DIR, "Kenya_Rift_Boulder_Cliff.glb")),
        (build_lush_grass_tuft(col),
         os.path.join(REALISM_DIR, "Kenya_Grass_Tuft_Cluster.glb")),
    ]

    for obj, path in assets:
        export_glb(obj, path)

    print("[DONE] All 6 Photoreal Botanical 3D Trees + Stratified Rift Boulders + Lush Grass exported!")


if __name__ == "__main__":
    main()

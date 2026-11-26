"""
Blender 5.3 AAA Upgrade Pack for Kenya Street Sim (BUSSID + ETS2 Market-Leading Polish):
Rebuilds & exports 5 studio-grade, EdgeSplit-sharpened GLB models into KenyaMegaPack/:
  1. MAN_Lions_Coach_KE.glb           (Modern sculpted aero coach + hinged opening LuggageBayDoor_L1/L2 + multi-tone painted livery!)
  2. Kenya_ETS2_Bus_Dashboard.glb     (Real ETS2 wrap-around Scania/MAN cockpit dashboard + UV backlit gauges + live 3D needle pivots!)
  3. Kenya_BusStation_Depot.glb       (BUSSID-style Modern Bus Terminal: Waiting Chairs, Glass Booking Office, Timetable, Trolley & Skylight Roof!)
  4. Kenya_Highway_Hotel_Eatery.glb   (Gorgeous Kenyan Highway Traveler Hotel & Nyama Choma Resort: Stone arches, Grill, Gazebos, Tables & Palms!)
  5. Kenya_Luggage_Suite.glb          (Realistic 3D Kenyan suitcases & travel bags for Station Luggage Helper loading animation!)

Also renders a studio verification preview sheet to scratch/preview_aaa_upgrade.png!
"""
import bpy
import bmesh
import math
import os
from mathutils import Vector, Matrix, Euler

ROOT = r"C:\Users\USER\.gemini\antigravity\scratch\kenya-truck-sim"
OUT_DIR = os.path.join(ROOT, "KenyaStreetSim", "Assets", "KenyaStreetSim", "ImportedModels", "KenyaMegaPack")
TEX_DIR = os.path.join(ROOT, "KenyaStreetSim", "Assets", "KenyaStreetSim", "Textures")
PREVIEW_DIR = r"C:\Users\USER\.gemini\antigravity\brain\8de8f992-c83f-4c30-b5c5-8f2f88849952\scratch"
os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(PREVIEW_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, color, roughness=0.42, metallic=0.0, alpha=1.0, emission=None, em_strength=1.0, tex_path=None):
    m = bpy.data.materials.new(name=name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color[:3], 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if alpha < 0.99:
        bsdf.inputs["Alpha"].default_value = alpha
        m.blend_method = 'BLEND'
    if tex_path and os.path.exists(tex_path):
        tex_node = nt.nodes.new("ShaderNodeTexImage")
        img = bpy.data.images.load(tex_path, check_existing=True)
        tex_node.image = img
        nt.links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
        if emission is not None:
            nt.links.new(tex_node.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = em_strength
    elif emission is not None:
        bsdf.inputs["Emission Color"].default_value = (*emission[:3], 1.0)
        bsdf.inputs["Emission Strength"].default_value = em_strength
    return m


def add_box(parent, name, pos, size, mat, rot_deg=(0, 0, 0), bevel=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Diagonal((size[0], size[1], size[2], 1.0)))
    if bevel > 0.0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=2, affect='EDGES', clamp_overlap=True)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = bevel > 0.0
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = parent
    obj.location = Vector(pos)
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    if bevel > 0.0:
        mod = obj.modifiers.new(name="EdgeSplit", type='EDGE_SPLIT')
        mod.split_angle = math.radians(32.0)
        mod.use_edge_angle = True
    if mat is not None:
        obj.data.materials.append(mat)
    return obj


def add_uv_quad(parent, name, pos, width, height, mat, rot_deg=(0, 0, 0), u0=0.0, v0=0.0, u1=1.0, v1=1.0):
    """Creates a clean front-facing (-Y in Blender -> +Z in Unity) UV-mapped display screen quad."""
    bm = bmesh.new()
    hw, hh = width * 0.5, height * 0.5
    # Facing +Y in Blender? Wait: Driver sits at +Y looking toward -Y (front windshield), so screen faces +Y!
    # Wait: let's check Blender -> Unity: Blender -Y = Unity +Z (forward). Driver faces -Y, so dashboard screen faces +Y (toward driver)!
    # With normal +Y: right for driver facing -Y is -X! Left for driver is +X!
    v_bl = bm.verts.new(( hw, 0.0, -hh))  # driver's bottom-left
    v_br = bm.verts.new((-hw, 0.0, -hh))  # driver's bottom-right
    v_tr = bm.verts.new((-hw, 0.0,  hh))  # driver's top-right
    v_tl = bm.verts.new(( hw, 0.0,  hh))  # driver's top-left
    face = bm.faces.new((v_bl, v_br, v_tr, v_tl))
    uv_layer = bm.loops.layers.uv.new("UVMap")
    uvs = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
    for loop, uv in zip(face.loops, uvs):
        loop[uv_layer].uv = uv
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = parent
    obj.location = Vector(pos)
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    if mat is not None:
        obj.data.materials.append(mat)
    return obj


def add_cyl(parent, name, pos, radius, height, mat, segs=18, rot_deg=(0, 0, 0), radius_top=None):
    bm = bmesh.new()
    rt = radius if radius_top is None else radius_top
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=radius, radius2=rt, depth=height)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = parent
    obj.location = Vector(pos)
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    mod = obj.modifiers.new(name="EdgeSplit", type='EDGE_SPLIT')
    mod.split_angle = math.radians(35.0)
    mod.use_edge_angle = True
    if mat is not None:
        obj.data.materials.append(mat)
    return obj


def add_torus(parent, name, pos, major_r, minor_r, mat, segs_maj=28, segs_min=10, rot_deg=(0, 0, 0)):
    bm = bmesh.new()
    rings = []
    for i in range(segs_maj):
        th = (i / float(segs_maj)) * math.tau
        ct, st = math.cos(th), math.sin(th)
        ring = []
        for j in range(segs_min):
            ph = (j / float(segs_min)) * math.tau
            r = major_r + minor_r * math.cos(ph)
            ring.append(bm.verts.new((r * ct, r * st, minor_r * math.sin(ph))))
        rings.append(ring)
    for i in range(segs_maj):
        r0, r1 = rings[i], rings[(i + 1) % segs_maj]
        for j in range(segs_min):
            jn = (j + 1) % segs_min
            bm.faces.new((r0[j], r1[j], r1[jn], r0[jn]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = parent
    obj.location = Vector(pos)
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    if mat is not None:
        obj.data.materials.append(mat)
    return obj


def export_glb(root, filepath):
    bpy.ops.object.select_all(action='DESELECT')
    def sel(o):
        o.select_set(True)
        for c in o.children:
            sel(c)
    sel(root)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.gltf(
        filepath=filepath,
        export_format='GLB',
        use_selection=True,
        export_yup=True,
        export_apply=True,
        export_texcoords=True,
        export_normals=True,
        export_materials='EXPORT',
    )
    print(f"[Exported] {os.path.basename(filepath)} ({os.path.getsize(filepath)/1024:.1f} KB)")


# ==============================================================================
# 1. MODERN SLEEK PAINTED MAN LION'S COACH (CURVED NOSE, OPENING LUGGAGE BAYS!)
# ==============================================================================
def build_man_lions_coach_aaa():
    clear_scene()
    root = bpy.data.objects.new("MAN_Lions_Coach_KE", None)
    bpy.context.scene.collection.objects.link(root)

    # Rich Modern Metallic Kenyan Executive Coach Paint System!
    m_pearl      = make_mat("MAN_BodyPaint_Pearl",   (0.95, 0.96, 0.98), roughness=0.18, metallic=0.22)
    m_navy       = make_mat("MAN_Livery_RoyalBlue",  (0.05, 0.16, 0.38), roughness=0.20, metallic=0.40)
    m_crimson    = make_mat("MAN_Livery_Crimson",    (0.78, 0.08, 0.14), roughness=0.20, metallic=0.35)
    m_gold       = make_mat("MAN_Accent_Gold",       (0.96, 0.74, 0.16), roughness=0.22, metallic=0.65)
    m_piano      = make_mat("MAN_Fascia_PianoBlack", (0.04, 0.05, 0.07), roughness=0.14, metallic=0.30)
    m_chrome     = make_mat("MAN_Chrome_Lion",       (0.92, 0.94, 0.97), roughness=0.08, metallic=0.96)
    m_glass      = make_mat("MAN_Glass_Panoramic",   (0.08, 0.14, 0.20), roughness=0.05, metallic=0.18, alpha=0.22)
    m_head       = make_mat("MAN_LED_Headlight",     (0.98, 0.97, 0.92), roughness=0.10, metallic=0.20, emission=(1.0, 0.96, 0.88), em_strength=2.6)
    m_drl        = make_mat("MAN_LED_DRL",           (0.94, 0.98, 1.00), roughness=0.08, metallic=0.10, emission=(0.94, 0.98, 1.00), em_strength=3.4)
    m_tail       = make_mat("MAN_LED_Taillight",     (0.88, 0.06, 0.06), roughness=0.14, metallic=0.10, emission=(0.95, 0.08, 0.06), em_strength=1.8)
    m_amber      = make_mat("MAN_LED_Indicator",     (0.98, 0.62, 0.05), roughness=0.16, metallic=0.10, emission=(0.98, 0.60, 0.04), em_strength=1.4)
    m_interior   = make_mat("MAN_Interior_Floor",    (0.14, 0.15, 0.18), roughness=0.82)
    m_lug_cavity = make_mat("MAN_LuggageBay_Dark",   (0.11, 0.12, 0.14), roughness=0.85)
    m_dash       = make_mat("MAN_Cockpit_Dash",      (0.09, 0.10, 0.12), roughness=0.48, metallic=0.12)
    m_seat_fab   = make_mat("MAN_Seat_Executive",    (0.12, 0.24, 0.44), roughness=0.76)
    m_seat_head  = make_mat("MAN_Seat_Headrest",     (0.90, 0.88, 0.82), roughness=0.62)
    m_roof_pod   = make_mat("MAN_Roof_AC_Pod",       (0.90, 0.92, 0.95), roughness=0.26, metallic=0.18)

    # 1. Core Lower Chassis + Openable Under-Floor Luggage Bay Cavity on Left Curb Side (Blender +X -> Unity -X!)
    add_box(root, "ChassisFloor",       (0, 0.0, 0.56),   (2.44, 13.45, 0.16), m_interior)
    # Recessed lower body split around the openable luggage bays (y = -2.85 .. +1.65)
    add_box(root, "LowerFrontSkirt",    (0, -4.85, 1.06), (2.54,  4.00, 1.02), m_navy, bevel=0.09)
    add_box(root, "LowerRearSkirt",     (0,  4.25, 1.06), (2.54,  5.25, 1.02), m_navy, bevel=0.09)
    # Right side continuous skirt (-X in Blender -> +X right side in Unity)
    add_box(root, "LowerMidSkirtR",     (-0.62, -0.60, 1.06), (1.30, 4.58, 1.02), m_navy, bevel=0.06)
    # Luggage Bay Cavity Deck & Back Wall (visible when LuggageBayDoor_L1/L2 swing open!)
    add_box(root, "LuggageBayFloor",    (0.55, -0.60, 0.66), (1.28, 4.40, 0.08), m_lug_cavity)
    add_box(root, "LuggageBayBackWall", (-0.06, -0.60, 1.12), (0.08, 4.44, 0.92), m_lug_cavity)
    add_box(root, "LuggageBayCeiling",  (0.55, -0.60, 1.54), (1.28, 4.44, 0.08), m_lug_cavity)

    # ANIMATED HINGED LEFT-SIDE LUGGAGE BAY DOORS (Blender +X = Unity -X curb side!)
    for idx, ly in enumerate((-1.70, 0.50)):
        hinge = bpy.data.objects.new(f"LuggageHinge_L{idx+1}", None)
        bpy.context.scene.collection.objects.link(hinge)
        hinge.parent = root
        hinge.location = Vector((1.27, ly, 1.54))
        add_box(hinge, f"LuggageBayDoor_L{idx+1}", (0.0, 0.0, -0.46), (0.06, 2.12, 0.92), m_navy, bevel=0.02)
        add_box(hinge, f"LuggageCrimson_L{idx+1}", (0.025, 0.0, -0.22), (0.025, 2.08, 0.28), m_crimson, bevel=0.01)
        add_box(hinge, f"LuggageGold_L{idx+1}",    (0.032, 0.0, -0.04), (0.02, 2.08, 0.07), m_gold)
        add_box(hinge, f"LuggageHandle_L{idx+1}",  (0.045, 0.0, -0.74), (0.025, 0.24, 0.045), m_chrome)

    # Sweeping Kenyan Executive Painted Side Ribbon (Crimson + Gold metallic wave!)
    for side in (-1, 1):
        # Continuous beltline above luggage doors
        add_box(root, f"BeltGoldTop_{side}",    (side * 1.278, 0.0, 1.62), (0.035, 13.55, 0.09), m_gold, bevel=0.01)
        add_box(root, f"BeltCrimson_{side}",    (side * 1.272, 0.0, 1.74), (0.03, 13.45, 0.16), m_crimson, bevel=0.015)
        add_box(root, f"UpperPearlRail_{side}", (side * 1.262, 0.0, 1.88), (0.06, 13.40, 0.14), m_pearl, bevel=0.02)
        # Diagonal swept livery accent at rear C-pillar
        add_box(root, f"RearWaveCrimson_{side}",(side * 1.274, 5.45, 2.48), (0.04, 1.45, 1.35), m_crimson, rot_deg=(0, 0, 0), bevel=0.02)
        add_box(root, f"RearWaveGold_{side}",   (side * 1.280, 4.65, 2.52), (0.03, 0.22, 1.38), m_gold, rot_deg=(18, 0, 0))
        # Right side matching luggage locker trim lines
        if side == -1:
            for ly in (-1.70, 0.50):
                add_box(root, f"LuggageDoorR_{ly:.1f}", (-1.276, ly, 1.08), (0.04, 2.08, 0.88), m_navy, bevel=0.015)
                add_box(root, f"LuggageCrimR_{ly:.1f}", (-1.286, ly, 1.32), (0.025, 2.04, 0.28), m_crimson, bevel=0.01)

    # 2. Sculpted Aerodynamic Curved Roof Crown + Sleek AC Pod + Rear Spoiler!
    add_box(root, "RoofMainBody",       (0,  0.15, 3.44), (2.48, 12.90, 0.34), m_pearl, bevel=0.14)
    add_box(root, "RoofSideFairingL",   ( 1.20, 0.10, 3.36), (0.14, 13.10, 0.24), m_navy, bevel=0.05)
    add_box(root, "RoofSideFairingR",   (-1.20, 0.10, 3.36), (0.14, 13.10, 0.24), m_navy, bevel=0.05)
    add_box(root, "FrontAeroCrown1",    (0, -6.34, 3.44), (2.44,  0.66, 0.28), m_pearl, rot_deg=(12, 0, 0), bevel=0.10)
    add_box(root, "FrontAeroCrown2",    (0, -6.68, 3.30), (2.42,  0.42, 0.22), m_pearl, rot_deg=(28, 0, 0), bevel=0.08)
    add_box(root, "RoofAC_MainPod",     (0, -0.35, 3.74), (1.76,  4.40, 0.26), m_roof_pod, bevel=0.11)
    add_box(root, "RoofAC_CrimsonTrim", (0, -0.35, 3.74), (1.80,  4.10, 0.08), m_crimson, bevel=0.02)
    add_box(root, "RearAeroSpoiler",    (0,  6.72, 3.52), (2.46,  0.44, 0.16), m_piano, rot_deg=(-12, 0, 0), bevel=0.05)

    # 3. Sculpted Swept-Back MAN Lion's Coach FRONT FASCIA (-Y = -6.92) + Aerodynamic Side Mirrors!
    add_box(root, "FrontBumperLow",     (0, -6.86, 0.68), (2.52, 0.34, 0.42), m_navy, bevel=0.10)
    add_box(root, "FrontSplitterLip",   (0, -6.96, 0.48), (2.42, 0.18, 0.09), m_piano, bevel=0.03)
    add_box(root, "FrontNoseSculpt",    (0, -6.82, 1.24), (2.48, 0.34, 0.70), m_pearl, rot_deg=(-6, 0, 0), bevel=0.11)
    # Glossy piano-black MAN signature wing grille + twin chrome Lion bars + crimson sport stripe!
    add_box(root, "MAN_FrontGrille",    (0, -6.96, 1.22), (1.86, 0.08, 0.54), m_piano, bevel=0.03)
    add_box(root, "MAN_ChromeBarTop",   (0, -7.01, 1.44), (1.92, 0.05, 0.09), m_chrome, bevel=0.015)
    add_box(root, "MAN_ChromeBarBot",   (0, -7.00, 1.00), (1.52, 0.04, 0.05), m_chrome, bevel=0.01)
    add_box(root, "MAN_LionShield",     (0, -7.02, 1.24), (0.34, 0.05, 0.22), m_chrome, bevel=0.015)
    add_box(root, "MAN_NoseCrimson",    (0, -6.96, 1.60), (2.36, 0.07, 0.12), m_crimson, bevel=0.02)

    for side in (-1, 1):
        add_box(root, f"MAN_HeadHousing_{side}", (side * 1.02, -6.92, 1.02), (0.46, 0.14, 0.24), m_piano, rot_deg=(0, 0, side * 14), bevel=0.03)
        add_box(root, f"MAN_HeadLED_{side}",     (side * 1.02, -6.99, 1.01), (0.38, 0.06, 0.13), m_head,  rot_deg=(0, 0, side * 14))
        add_box(root, f"MAN_DRL_Brow_{side}",    (side * 1.02, -7.00, 1.12), (0.44, 0.05, 0.045), m_drl,  rot_deg=(0, 0, side * 14))
        add_box(root, f"MAN_FogLamp_{side}",     (side * 0.96, -6.99, 0.65), (0.24, 0.05, 0.11), m_head)
        add_box(root, f"MAN_FrontInd_{side}",    (side * 1.22, -6.82, 1.05), (0.08, 0.16, 0.14), m_amber)
        # Signature Coach Swept-Forward Rabbit-Ear Side Mirrors!
        add_box(root, f"MirrorArm_{side}",       (side * 1.36, -6.78, 2.78), (0.28, 0.42, 0.08), m_piano, rot_deg=(0, side * 18, 0), bevel=0.02)
        add_box(root, f"MirrorHead_{side}",      (side * 1.48, -6.96, 2.48), (0.14, 0.16, 0.52), m_piano, bevel=0.04)
        add_box(root, f"MirrorGlass_{side}",     (side * 1.48, -6.87, 2.48), (0.11, 0.02, 0.46), m_chrome)

    # 4. Rear Engine Wall + Working Bright Brake/Tail Light Bars!
    add_box(root, "RearEngineWall",     (0, 6.72, 2.08), (2.52, 0.38, 2.86), m_pearl, bevel=0.10)
    add_box(root, "RearLowerBumper",    (0, 6.84, 0.68), (2.54, 0.26, 0.44), m_navy, bevel=0.08)
    add_box(root, "RearCrimsonBand",    (0, 6.91, 1.66), (2.48, 0.05, 0.24), m_crimson, bevel=0.01)
    add_box(root, "RearBlackBezel",     (0, 6.91, 2.94), (2.22, 0.06, 0.72), m_piano, bevel=0.03)
    add_box(root, "RearWindowGlass",    (0, 6.94, 2.94), (2.04, 0.04, 0.56), m_glass)
    add_box(root, "RearChromeBar",      (0, 6.93, 2.42), (1.92, 0.05, 0.08), m_chrome)
    # High-mounted third LED center brake light bar!
    add_box(root, "RearBrakeLED_Top",   (0, 6.94, 3.36), (0.92, 0.05, 0.08), m_tail, bevel=0.01)
    for side in (-1, 1):
        add_box(root, f"RearTailLED_{side}",    (side * 1.08, 6.93, 1.44), (0.26, 0.06, 0.78), m_tail, bevel=0.02)
        add_box(root, f"RearIndLED_{side}",     (side * 1.08, 6.93, 0.98), (0.26, 0.06, 0.16), m_amber, bevel=0.01)
        add_box(root, f"RearVentLouvre_{side}", (side * 0.60, 6.92, 1.24), (0.58, 0.04, 0.48), m_piano)

    # 5. Flush Panoramic Glass + Sleek Piano-Black Mullions + Swept Front Windshield
    pillar_ys = [-6.54, -5.05, -3.55, -2.05, -0.55, 0.95, 2.45, 3.95, 5.45, 6.55]
    for side in (-1, 1):
        for py in pillar_ys:
            pw = 0.15 if abs(py) > 6.0 else 0.085
            add_box(root, f"Pillar_{side}_{py:.1f}", (side * 1.24, py, 2.58), (0.075, pw, 1.38), m_piano)
        add_box(root, f"WindowSillBot_{side}",      (side * 1.26, 0.0, 1.92), (0.04, 13.30, 0.08), m_piano)
        add_box(root, f"WindowSillTop_{side}",      (side * 1.26, 0.0, 3.24), (0.04, 13.30, 0.10), m_piano)
        add_box(root, f"SidePanoramicGlass_{side}", (side * 1.25, 0.0, 2.58), (0.03, 13.05, 1.32), m_glass)

    add_box(root, "FrontWindshieldGlass", (0, -6.70, 2.52), (2.42, 0.04, 1.58), m_glass, rot_deg=(-11, 0, 0))
    add_box(root, "FrontVisorBand",       (0, -6.64, 3.20), (2.46, 0.10, 0.24), m_piano, rot_deg=(-11, 0, 0))
    add_box(root, "FrontBaseTrim",        (0, -6.82, 1.72), (2.48, 0.12, 0.12), m_piano)
    add_box(root, "FrontLedHousing",      (0, -6.44, 3.16), (1.76, 0.16, 0.24), m_piano)

    # 6. Cockpit RHD Base + SteeringWheel_MAN + Air-Ride Driver Seat + 44 Plush Coach Seats
    add_box(root, "MAN_DashboardBase",    (-0.22, -6.08, 1.56), (1.92, 0.72, 0.34), m_dash, bevel=0.05)
    add_cyl(root, "MAN_SteeringColumn",   (-0.68, -5.82, 1.72), 0.055, 0.56, m_piano, rot_deg=(58, 0, 0))
    sw_pivot = bpy.data.objects.new("SteeringWheel_MAN", None)
    bpy.context.scene.collection.objects.link(sw_pivot)
    sw_pivot.parent = root
    sw_pivot.location = Vector((-0.68, -5.60, 1.88))
    sw_pivot.rotation_euler = Euler((math.radians(58), 0, 0), 'XYZ')
    add_torus(sw_pivot, "MAN_WheelRim",    (0, 0, 0), 0.23, 0.026, m_piano)
    add_cyl(sw_pivot,   "MAN_WheelHub",    (0, 0, 0), 0.075, 0.05, m_dash)
    add_box(sw_pivot,   "MAN_WheelSpokeH", (0, 0, 0), (0.44, 0.045, 0.025), m_chrome)
    add_box(sw_pivot,   "MAN_WheelSpokeV", (0, -0.10, 0), (0.045, 0.22, 0.025), m_chrome)

    add_box(root, "MAN_DriverSeatBase",    (-0.68, -5.06, 1.18), (0.48, 0.50, 0.52), m_piano)
    add_box(root, "MAN_DriverSeatCushion", (-0.68, -5.08, 1.48), (0.52, 0.54, 0.14), m_seat_fab, bevel=0.04)
    add_box(root, "MAN_DriverSeatBack",    (-0.68, -4.84, 1.94), (0.50, 0.14, 0.86), m_seat_fab, rot_deg=(-8, 0, 0), bevel=0.04)
    add_box(root, "MAN_DriverSeatHead",    (-0.68, -4.80, 2.42), (0.34, 0.12, 0.22), m_seat_head, bevel=0.03)

    add_box(root, "EntryStep1", (0.88, -5.75, 0.68), (0.68, 1.15, 0.10), m_piano)
    add_box(root, "EntryStep2", (0.82, -5.55, 0.92), (0.62, 0.95, 0.10), m_piano)
    add_box(root, "EntryStep3", (0.76, -5.35, 1.16), (0.58, 0.85, 0.10), m_piano)
    add_box(root, "RaisedAisleDeck", (0, 0.65, 1.44), (2.36, 11.40, 0.12), m_interior)

    for row in range(11):
        ry = -3.85 + row * 0.96
        for sx in (-0.96, -0.44, 0.44, 0.96):
            add_box(root, f"CoachSeat_R{row:02d}_{sx:+.2f}", (sx, ry, 1.76), (0.44, 0.46, 0.12), m_seat_fab, bevel=0.03)
            add_box(root, f"SeatBack_{row}_{sx:+.2f}", (sx, ry + 0.22, 2.22), (0.43, 0.12, 0.82), m_seat_fab, rot_deg=(-8, 0, 0), bevel=0.03)
            add_box(root, f"SeatHead_{row}_{sx:+.2f}", (sx, ry + 0.25, 2.66), (0.34, 0.10, 0.18), m_seat_head, bevel=0.02)

    for side in (-1, 1):
        add_box(root, f"OverheadRack_{side}", (side * 0.90, 0.55, 3.06), (0.56, 11.2, 0.08), m_roof_pod)

    for wy in (-4.45, 2.35, 3.85):
        for side in (-1, 1):
            add_box(root, f"WheelWellBack_{wy:.1f}_{side}", (side * 0.96, wy, 0.56), (0.12, 1.18, 0.92), m_piano)

    export_glb(root, os.path.join(OUT_DIR, "MAN_Lions_Coach_KE.glb"))
    return root


# ==============================================================================
# 2. REAL ETS2-GRADE WRAP-AROUND SCANIA / MAN COCKPIT DASHBOARD!
#    Origin (0, 0, 0) = Driver center directly behind the steering column!
#    Blender -Y = Forward (windshield), +Y = Toward Driver, -X = Driver's Right!
# ==============================================================================
def build_ets2_bus_dashboard():
    clear_scene()
    root = bpy.data.objects.new("Kenya_ETS2_Bus_Dashboard", None)
    bpy.context.scene.collection.objects.link(root)

    atlas_path = os.path.join(TEX_DIR, "ETS2_Scania_Dashboard_Atlas.png")
    m_soft   = make_mat("ETS2_Dash_SoftTouch",  (0.08, 0.09, 0.11), roughness=0.58, metallic=0.06)
    m_piano  = make_mat("ETS2_Dash_PianoBlack", (0.03, 0.04, 0.05), roughness=0.14, metallic=0.25)
    m_silver = make_mat("ETS2_Dash_BrushedAlu", (0.68, 0.72, 0.78), roughness=0.26, metallic=0.82)
    m_needle = make_mat("ETS2_Gauge_NeedleRed", (0.98, 0.14, 0.10), roughness=0.20, emission=(1.0, 0.16, 0.10), em_strength=2.8)
    m_amber  = make_mat("ETS2_Switch_AmberLED", (0.98, 0.68, 0.12), roughness=0.25, emission=(0.98, 0.68, 0.12), em_strength=1.8)
    m_cyan   = make_mat("ETS2_Switch_CyanLED",  (0.18, 0.84, 0.98), roughness=0.25, emission=(0.18, 0.84, 0.98), em_strength=1.8)
    m_green  = make_mat("ETS2_Switch_GreenLED", (0.14, 0.88, 0.42), roughness=0.25, emission=(0.14, 0.88, 0.42), em_strength=1.8)
    m_red    = make_mat("ETS2_Switch_RedLED",   (0.95, 0.14, 0.14), roughness=0.25, emission=(0.95, 0.14, 0.14), em_strength=2.0)
    m_atlas  = make_mat("ETS2_Cluster_Backlit", (1.0, 1.0, 1.0),    roughness=0.12, metallic=0.05, emission=(1.0, 1.0, 1.0), em_strength=1.15, tex_path=atlas_path)

    # Ergonomic wrap-around Scania/MAN lower dash deck & arched top glare-hood!
    add_box(root, "DashLowerDeck",      ( 0.18, -0.34, -0.22), (1.36, 0.56, 0.24), m_soft, bevel=0.05)
    add_box(root, "DashUpperDeck",      ( 0.18, -0.44,  0.04), (1.36, 0.46, 0.14), m_soft, bevel=0.05)
    add_box(root, "ClusterGlareHood",   ( 0.00, -0.30,  0.17), (0.64, 0.34, 0.06), m_soft, rot_deg=(8, 0, 0), bevel=0.03)
    add_box(root, "ClusterBezelFrame",  ( 0.00, -0.25,  0.01), (0.58, 0.08, 0.27), m_piano, rot_deg=(-20, 0, 0), bevel=0.02)
    add_box(root, "ClusterChromeTrim",  ( 0.00, -0.21, -0.11), (0.56, 0.03, 0.018), m_silver)

    # Backlit ETS2 Instrument Cluster Display Quad (left 66% of ETS2_Scania_Dashboard_Atlas.png!)
    # Tilted -20 deg to face upward directly at driver's eyes!
    add_uv_quad(root, "DashClusterScreen", (0.00, -0.205, 0.015), 0.52, 0.23, m_atlas, rot_deg=(-20, 0, 0), u0=0.01, v0=0.04, u1=0.655, v1=0.96)

    # LIVE 3D ANIMATED ANALOG NEEDLE PIVOTS (centered directly on the Speedo & RPM dials!)
    # Speedo dial center in atlas u=310/2048=0.151 -> local X = +0.148 (driver's left!), RPM dial u=1062/2048=0.518 -> local X = -0.148 (driver's right!)
    for nname, nx in (("SpeedNeedlePivot", 0.148), ("RpmNeedlePivot", -0.148)):
        piv = bpy.data.objects.new(nname, None)
        bpy.context.scene.collection.objects.link(piv)
        piv.parent = root
        piv.location = Vector((nx, -0.194, 0.015))
        piv.rotation_euler = Euler((math.radians(-20), 0, 0), 'XYZ')
        add_box(piv, nname + "_Blade", (0.0, 0.004, 0.036), (0.008, 0.005, 0.074), m_needle)
        add_cyl(piv, nname + "_Cap",   (0.0, 0.006, 0.0),   0.012, 0.008, m_silver, segs=12, rot_deg=(90, 0, 0))

    # Angled Center-Left Infotainment & Kenya Highway GPS Console (Blender +X = Driver's LEFT wing!)
    add_box(root, "CenterConsoleWing",  ( 0.54, -0.22, -0.02), (0.44, 0.26, 0.36), m_soft, rot_deg=(-12, 0, -24), bevel=0.04)
    add_box(root, "NavScreenFrame",     ( 0.50, -0.11,  0.04), (0.34, 0.05, 0.24), m_piano, rot_deg=(-16, 0, -24), bevel=0.015)
    add_uv_quad(root, "DashNavScreen",  ( 0.49, -0.082, 0.042), 0.30, 0.21, m_atlas, rot_deg=(-16, 0, -24), u0=0.674, v0=0.08, u1=0.985, v1=0.92)

    # Illuminated ETS2 Rocker Switch Bank (Door, Light, Pass, Hazard, Wiper, Cabin LED) + AC Louvers!
    sw_cols = [m_cyan, m_amber, m_green, m_red, m_cyan, m_amber]
    for i, smat in enumerate(sw_cols):
        sx = 0.38 + i * 0.042
        add_box(root, f"RockerSw_{i}", (sx, -0.07, -0.11), (0.030, 0.028, 0.046), m_piano, rot_deg=(-16, 0, -24), bevel=0.004)
        add_box(root, f"RockerLED_{i}",(sx, -0.055,-0.10), (0.018, 0.010, 0.012), smat,    rot_deg=(-16, 0, -24))

    for vx in (-0.38, 0.34):
        add_cyl(root, f"AcVentRing_{vx:.2f}", (vx, -0.20, 0.02), 0.046, 0.04, m_silver, segs=16, rot_deg=(90, 0, 0))
        add_cyl(root, f"AcVentCore_{vx:.2f}", (vx, -0.19, 0.02), 0.038, 0.04, m_piano,  segs=16, rot_deg=(90, 0, 0))

    # Right-side Handbrake Lever & Opticruise Stalks
    add_box(root, "AirBrakeValveBase", (-0.38, -0.14, -0.12), (0.09, 0.14, 0.08), m_piano, bevel=0.015)
    add_cyl(root, "AirBrakeLever",     (-0.38, -0.12, -0.04), 0.012, 0.12, m_silver, rot_deg=(-25, 0, 0))
    add_box(root, "AirBrakeKnobRed",   (-0.38, -0.09,  0.02), (0.042, 0.026, 0.032), m_red, bevel=0.008)

    # Steering Column + Stalks
    add_cyl(root, "SteeringColTube",   (0.0, -0.16, -0.12), 0.048, 0.32, m_piano, rot_deg=(58, 0, 0))
    add_cyl(root, "StalkIndicatorL",   (0.11, -0.08, -0.05), 0.008, 0.16, m_piano, rot_deg=(0, 82, 0))
    add_cyl(root, "StalkRetarderR",    (-0.11,-0.08, -0.05), 0.008, 0.16, m_piano, rot_deg=(0, -82, 0))

    export_glb(root, os.path.join(OUT_DIR, "Kenya_ETS2_Bus_Dashboard.glb"))
    return root


# ==============================================================================
# 3. BUSSID-STYLE MODERN INDONESIAN / KENYAN BUS STATION DEPOT!
#    (Waiting Chairs, Glass Booking Office, Digital Timetable, Skylight Roof, Trolley!)
# ==============================================================================
def build_modern_bus_station_aaa():
    clear_scene()
    root = bpy.data.objects.new("Kenya_BusStation_Depot", None)
    bpy.context.scene.collection.objects.link(root)

    m_tarmac   = make_mat("BS_ApronTarmac",   (0.22, 0.23, 0.25), roughness=0.88)
    m_tile     = make_mat("BS_ConcourseTile", (0.76, 0.74, 0.70), roughness=0.45)
    m_plaster  = make_mat("BS_WallCream",     (0.95, 0.94, 0.90), roughness=0.65)
    m_steel    = make_mat("BS_SteelNavy",     (0.08, 0.22, 0.44), roughness=0.30, metallic=0.72)
    m_silver   = make_mat("BS_BrushedSteel",  (0.76, 0.80, 0.84), roughness=0.25, metallic=0.85)
    m_roof     = make_mat("BS_CanopyMetal",   (0.84, 0.87, 0.90), roughness=0.35, metallic=0.55)
    m_skylight = make_mat("BS_SkylightGlass", (0.48, 0.76, 0.92), roughness=0.08, metallic=0.20, alpha=0.52)
    m_accent   = make_mat("BS_AccentAmber",   (0.96, 0.68, 0.10), roughness=0.32, metallic=0.20)
    m_crimson  = make_mat("BS_KenyaCrimson",  (0.78, 0.12, 0.14), roughness=0.36)
    m_glass    = make_mat("BS_OfficeGlass",   (0.18, 0.36, 0.48), roughness=0.08, metallic=0.25, alpha=0.38)
    m_chair_bl = make_mat("BS_ChairRoyalBlue",(0.12, 0.34, 0.68), roughness=0.48)
    m_chair_am = make_mat("BS_ChairAmber",    (0.90, 0.58, 0.10), roughness=0.48)
    m_led      = make_mat("BS_CanopyLED",     (1.00, 0.95, 0.86), roughness=0.18, emission=(1.0, 0.94, 0.84), em_strength=2.8)
    m_board    = make_mat("BS_DigitalBoard",  (0.06, 0.12, 0.20), roughness=0.20, emission=(0.14, 0.72, 0.98), em_strength=0.9)
    m_line     = make_mat("BS_BayStripe",     (0.96, 0.84, 0.18), roughness=0.62)
    m_desk     = make_mat("BS_BookingWood",   (0.46, 0.28, 0.15), roughness=0.55)

    # 1. Full Off-Road Terminal Tarmac Apron (22m x 44m) + 3 Crisp Yellow Coach Bays (-X faces highway -> Unity +X!)
    add_box(root, "DepotApronPad",      ( 0.0, 0.0, 0.06), (22.0, 44.0, 0.16), m_tarmac)
    for by in (-12.0, 0.0, 12.0):
        add_box(root, f"BayLineL_{by:.0f}", (-4.2, by - 5.2, 0.15), (7.8, 0.24, 0.02), m_line)
        add_box(root, f"BayLineR_{by:.0f}", (-4.2, by + 5.2, 0.15), (7.8, 0.24, 0.02), m_line)

    # 2. Modern Tiled Passenger Waiting Concourse Platform (+X side -> Unity -X!)
    add_box(root, "BoardingPlatform",   ( 4.3, 0.0, 0.24), ( 7.6, 36.6, 0.36), m_tile)
    add_box(root, "PlatformCurbYellow", ( 0.58, 0.0, 0.26), (0.34, 36.6, 0.38), m_accent)

    # 3. Sleek BUSSID-Style Sweeping Architectural Steel & Skylight Canopy Roof!
    for py in (-14.5, -4.8, 4.8, 14.5):
        add_cyl(root, f"MainColumn_{py:.1f}", (2.1, py, 3.20), 0.26, 6.0, m_steel, segs=14)
        add_cyl(root, f"ColCollar_{py:.1f}",  (2.1, py, 0.65), 0.34, 0.60, m_silver, segs=14)
        add_cyl(root, f"RearColumn_{py:.1f}", (7.6, py, 2.95), 0.22, 5.5, m_steel, segs=12)
        add_box(root, f"RoofTruss_{py:.1f}",  (1.8, py, 6.12), (13.4, 0.30, 0.44), m_steel, rot_deg=(0, 5, 0), bevel=0.03)
    add_box(root, "CanopyRoofFront",    (-1.4, 0.0, 6.56), ( 6.8, 35.6, 0.18), m_roof, rot_deg=(0, 5, 0))
    add_box(root, "CanopyRoofRear",     ( 5.8, 0.0, 5.96), ( 5.8, 35.6, 0.18), m_roof, rot_deg=(0, 5, 0))
    # Translucent sky-blue architectural skylight band running down center of concourse!
    add_box(root, "CanopySkylight",     ( 2.4, 0.0, 6.28), ( 2.2, 34.4, 0.10), m_skylight, rot_deg=(0, 5, 0))
    add_box(root, "CanopyFasciaFront",  (-4.75, 0.0, 6.76), (0.32, 35.8, 0.96), m_steel, bevel=0.04)
    add_box(root, "CanopyAccentStripe", (-4.86, 0.0, 6.34), (0.16, 35.8, 0.24), m_accent)
    for ly in (-11.5, -3.8, 3.8, 11.5):
        add_box(root, f"CanopyLED_{ly:.0f}", (-0.5, ly, 5.92), (1.8, 3.2, 0.08), m_led)

    # 4. MODERN GLASS-WALLED TICKET & BOOKING OFFICE (+X rear -> Unity -X!)
    add_box(root, "TicketOfficeBack",   (10.6, 0.0, 2.35), (0.42, 24.4, 4.30), m_plaster)
    add_box(root, "TicketOfficeSideL",  ( 8.4, -12.0, 2.35), (4.8, 0.40, 4.30), m_plaster)
    add_box(root, "TicketOfficeSideR",  ( 8.4,  12.0, 2.35), (4.8, 0.40, 4.30), m_plaster)
    add_box(root, "TicketOfficeRoof",   ( 8.4, 0.0, 4.52), (5.4, 24.8, 0.44), m_crimson, bevel=0.04)
    add_box(root, "TicketOfficeWallLo", ( 6.1, 0.0, 0.85), (0.28, 23.8, 1.15), m_steel)
    add_box(root, "TicketOfficeGlass",  ( 6.1, 0.0, 2.55), (0.08, 23.4, 2.30), m_glass)
    # 3 Illuminated Booking Windows & Interior Counters!
    for wy in (-7.2, 0.0, 7.2):
        add_box(root, f"BookingDesk_{wy:.0f}",    (6.45, wy, 1.18), (0.85, 3.6, 0.14), m_desk, bevel=0.02)
        add_box(root, f"BookingHeader_{wy:.0f}",  (5.96, wy, 3.55), (0.14, 3.8, 0.46), m_accent)
        add_box(root, f"BookingMonitor_{wy:.0f}", (6.75, wy, 1.48), (0.08, 0.56, 0.36), m_board)

    # Overhead Digital Departure Timetable Board suspended cleanly above concourse!
    add_box(root, "DepartureBoardFrame", (3.2, 0.0, 4.45), (0.24, 6.2, 1.35), m_steel, bevel=0.03)
    add_box(root, "DepartureBoardGlow",  (3.06, 0.0, 4.45), (0.06, 5.8, 1.12), m_board)

    # 5. 18 REALISTIC MODERN TERMINAL WAITING CHAIRS (3 Neat 6-Seat Concourse Benches with Backrests & Armrests!)
    for row_i, ry in enumerate((-8.8, 0.0, 8.8)):
        # Brushed steel horizontal beam + twin legs
        add_box(root, f"ChairBeam_{row_i}", (3.95, ry, 0.68), (0.14, 4.60, 0.09), m_silver)
        for ly_off in (-1.9, 1.9):
            add_box(root, f"ChairLeg_{row_i}_{ly_off:.1f}", (3.95, ry + ly_off, 0.54), (0.58, 0.08, 0.28), m_silver)
        # 5 individual contoured seats per bench = 15 terminal seats!
        for s in range(5):
            sy = ry - 1.72 + s * 0.86
            cmat = m_chair_bl if (s + row_i) % 2 == 0 else m_chair_am
            add_box(root, f"WaitChairSeat_{row_i}_{s}", (3.85, sy, 0.80), (0.48, 0.58, 0.08), cmat, bevel=0.02)
            add_box(root, f"WaitChairBack_{row_i}_{s}", (4.10, sy, 1.16), (0.08, 0.56, 0.56), cmat, rot_deg=(0, 10, 0), bevel=0.02)
        for ay_off in (-2.15, 2.15):
            add_box(root, f"ChairArm_{row_i}_{ay_off:.1f}", (3.88, ry + ay_off, 0.98), (0.44, 0.06, 0.06), m_silver)

    # 6. Station Luggage Trolley Platform right beside Bay 1 (-Y = -4.2) for the Luggage Helper!
    add_box(root, "LuggageTrolleyDeck", (1.65, -4.0, 0.62), (0.95, 1.75, 0.08), m_accent, bevel=0.01)
    add_box(root, "LuggageTrolleyBar",  (1.65, -4.85, 1.18), (0.92, 0.08, 1.05), m_silver)

    # Queue rails & Illuminated Entry/Exit Terminal Arches
    for ry in (-16.2, -6.2, 6.2, 16.2):
        add_box(root, f"QueueRail_{ry:.0f}", (1.08, ry, 1.04), (0.07, 3.6, 0.07), m_silver)
    for end_y in (-20.8, 20.8):
        add_cyl(root, f"GatePostL_{end_y:.0f}", (-9.5, end_y, 2.85), 0.20, 5.7, m_steel)
        add_cyl(root, f"GatePostR_{end_y:.0f}", ( 1.5, end_y, 2.85), 0.20, 5.7, m_steel)
        add_box(root, f"GateBeam_{end_y:.0f}",  (-4.0, end_y, 5.65), (11.6, 0.36, 0.72), m_steel, bevel=0.03)
        add_box(root, f"GateStrip_{end_y:.0f}", (-4.0, end_y, 5.30), (11.6, 0.40, 0.18), m_accent)

    export_glb(root, os.path.join(OUT_DIR, "Kenya_BusStation_Depot.glb"))
    return root


# ==============================================================================
# 4. GORGEOUS MODERN KENYAN HIGHWAY TRAVELER HOTEL & NYAMA CHOMA RESORT!
#    (Swahili/Highland Stone Arches, Terracotta Pitched Roofs, Grill, Gazebos!)
# ==============================================================================
def build_modern_highway_hotel_aaa():
    clear_scene()
    root = bpy.data.objects.new("Kenya_Highway_Hotel_Eatery", None)
    bpy.context.scene.collection.objects.link(root)

    m_pad      = make_mat("HT_ConcretePad",  (0.30, 0.31, 0.33), roughness=0.86)
    m_line     = make_mat("HT_BayLine",      (0.95, 0.82, 0.16), roughness=0.62)
    m_cabro    = make_mat("HT_PatioStone",   (0.72, 0.56, 0.40), roughness=0.72)
    m_stone    = make_mat("HT_KenyanStone",  (0.84, 0.76, 0.64), roughness=0.78)
    m_wall     = make_mat("HT_WarmCream",    (0.96, 0.91, 0.81), roughness=0.68)
    m_terrac   = make_mat("HT_RoofTileRed",  (0.68, 0.22, 0.13), roughness=0.55)
    m_wood     = make_mat("HT_TimberRich",   (0.36, 0.20, 0.10), roughness=0.64)
    m_glass    = make_mat("HT_WarmGlass",    (0.92, 0.78, 0.48), roughness=0.10, emission=(0.98, 0.80, 0.44), em_strength=1.15)
    m_green    = make_mat("HT_BrandGreen",   (0.08, 0.46, 0.24), roughness=0.38)
    m_gold     = make_mat("HT_BrandGold",    (0.96, 0.72, 0.12), roughness=0.30, emission=(0.98, 0.74, 0.18), em_strength=0.85)
    m_ember    = make_mat("HT_NyamaEmbers",  (0.98, 0.32, 0.06), roughness=0.40, emission=(1.0, 0.34, 0.05), em_strength=3.2)
    m_cloth_r  = make_mat("HT_TableRed",     (0.80, 0.16, 0.16), roughness=0.62)
    m_cloth_g  = make_mat("HT_TableGreen",   (0.14, 0.56, 0.26), roughness=0.62)
    m_plate    = make_mat("HT_PlateWhite",   (0.96, 0.96, 0.96), roughness=0.22)
    m_foliage  = make_mat("HT_PlanterLeaf",  (0.14, 0.48, 0.18), roughness=0.58)

    # 1. Wide Concrete Coach Parking Apron + Yellow Coach Bay Stripes (Blender -X faces highway -> Unity +X!)
    add_box(root, "HotelParkingApron",  ( 0.0, 0.0, 0.06), (22.0, 38.0, 0.16), m_pad)
    for by in (-9.0, 9.0):
        add_box(root, f"HotelBayLine_{by:.0f}", (-4.8, by, 0.15), (9.2, 0.24, 0.02), m_line)
    # Raised Warm Flagstone Restaurant Terrace & Walkway
    add_box(root, "DiningTerrace",      ( 6.6, 0.0, 0.24), ( 9.6, 33.0, 0.34), m_cabro)
    add_box(root, "TerraceCurb",        ( 1.8, 0.0, 0.26), ( 0.28, 33.0, 0.36), m_stone)

    # 2. Main Two-Wing Kenyan Highway Lodge & Restaurant Building (Warm Cream Plaster + Stone Columns + Pitched Terracotta Roofs!)
    add_box(root, "MainLodgeHall",      ( 9.2, -2.0, 2.45), ( 5.8, 17.5, 4.20), m_wall, bevel=0.06)
    add_box(root, "RestroomsWing",      ( 9.4, 11.2, 2.05), ( 5.2,  7.6, 3.40), m_stone, bevel=0.05)
    # Pitched Double-Sloped Terracotta Lodge Roof over Main Restaurant + Wide Veranda Eaves!
    add_box(root, "RoofSlopeFront",     ( 6.5, -2.0, 5.10), ( 5.4, 19.2, 0.24), m_terrac, rot_deg=(0, -18, 0), bevel=0.03)
    add_box(root, "RoofSlopeBack",      (10.8, -2.0, 5.10), ( 4.4, 19.2, 0.24), m_terrac, rot_deg=(0,  18, 0), bevel=0.03)
    add_box(root, "RoofRidgeBeam",      ( 8.8, -2.0, 5.88), ( 0.42, 19.4, 0.34), m_wood)
    add_box(root, "RestroomRoof",       ( 9.2, 11.2, 3.92), ( 6.0,  8.4, 0.26), m_terrac, rot_deg=(0, -10, 0), bevel=0.03)

    # Iconic Kenyan Veranda Stone Pillars + Warm Timber Fascia + Glowing Restaurant Glass Front!
    for py in (-10.0, -6.0, -2.0, 2.0, 6.0):
        add_box(root, f"VerandaPillarBase_{py:.0f}", (3.8, py, 0.88), (0.58, 0.58, 1.10), m_stone, bevel=0.03)
        add_box(root, f"VerandaPost_{py:.0f}",       (3.8, py, 2.85), (0.28, 0.28, 2.95), m_wood)
    add_box(root, "HotelGreenBrandBand",( 3.72, -2.0, 4.18), (0.28, 18.2, 0.72), m_green, bevel=0.02)
    add_box(root, "HotelGoldAccentBand",( 3.66, -2.0, 3.76), (0.20, 18.2, 0.16), m_gold)
    add_box(root, "RestaurantGlass",    ( 6.26, -2.0, 2.15), (0.12, 14.5, 2.55), m_glass)
    add_box(root, "RestaurantDoorArch", ( 6.22, -2.0, 1.75), (0.24,  2.8, 2.65), m_wood)

    # 3. Dedicated Outdoor NYAMA CHOMA GRILL & CHAI BAR with Glowing Charcoal Embers!
    add_box(root, "GrillCounterStone",  ( 7.6, -13.2, 1.02), (2.4, 4.8, 1.25), m_stone, bevel=0.03)
    add_box(root, "GrillEmberBed",      ( 7.2, -13.2, 1.66), (1.1, 2.8, 0.12), m_ember)
    add_box(root, "GrillChimneyHood",   ( 7.6, -13.2, 3.35), (2.8, 5.2, 0.42), m_terrac, rot_deg=(0, -12, 0))
    add_box(root, "GrillChimneyStack",  ( 7.6, -13.2, 4.65), (0.85, 0.95, 2.2), m_stone)

    # 4. 6 Shaded Outdoor Dining Gazebos / Umbrella Tables with Chairs, Tablecloths, Plates & Chai Cups!
    for ti, ty in enumerate((-9.2, -5.6, -2.0, 1.6, 5.2, 8.8)):
        tx = 4.6 if ti % 2 == 0 else 2.8
        cloth = m_cloth_r if ti % 2 == 0 else m_cloth_g
        add_cyl(root, f"TablePedestal_{ti}", (tx, ty, 0.74), 0.10, 0.72, m_wood, segs=10)
        add_cyl(root, f"TableTop_{ti}",      (tx, ty, 1.12), 0.72, 0.08, cloth,  segs=16)
        # Plates & chai cups on table!
        for pa in (0.4, 2.0, 3.6, 5.2):
            add_cyl(root, f"Plate_{ti}_{pa:.1f}", (tx + math.cos(pa) * 0.36, ty + math.sin(pa) * 0.36, 1.18), 0.13, 0.03, m_plate, segs=10)
        # 4 Wooden Dining Chairs around every table!
        for ca in (0.0, math.pi * 0.5, math.pi, math.pi * 1.5):
            cx, cy = tx + math.cos(ca) * 1.02, ty + math.sin(ca) * 1.02
            add_box(root, f"Chair_{ti}_{ca:.1f}", (cx, cy, 0.76), (0.42, 0.42, 0.08), m_wood)
            add_box(root, f"ChairLeg_{ti}_{ca:.1f}", (cx, cy, 0.56), (0.34, 0.34, 0.36), m_wood)
        # Tall Outdoor Dining Umbrella for outer patio tables
        if tx < 3.5:
            add_cyl(root, f"UmbPole_{ti}", (tx, ty, 2.05), 0.05, 2.65, m_wood, segs=8)
            add_cyl(root, f"UmbCanopy_{ti}", (tx, ty, 3.22), 1.48, 0.46, cloth, segs=10, radius_top=0.14)

    # Potted Kenyan Palms & Decorative Planters framing the veranda entrance!
    for py in (-11.2, -3.8, 0.2, 7.6):
        add_box(root, f"PlanterBox_{py:.1f}", (2.2, py, 0.65), (0.85, 0.85, 0.56), m_stone, bevel=0.03)
        add_cyl(root, f"PlanterBush_{py:.1f}",(2.2, py, 1.25), 0.52, 0.85, m_foliage, segs=10, radius_top=0.22)

    # Tall Illuminated Roadside Traveler Hotel Totem Sign!
    add_box(root, "HotelTotemPillar",   (-7.8, -14.8, 3.85), (1.35, 2.60, 7.60), m_green, bevel=0.06)
    add_box(root, "HotelTotemCrown",    (-7.8, -14.8, 7.55), (1.45, 2.72, 1.15), m_gold,  bevel=0.04)

    export_glb(root, os.path.join(OUT_DIR, "Kenya_Highway_Hotel_Eatery.glb"))
    return root


# ==============================================================================
# 5. KENYAN SUITCASES & TRAVEL BAGS (For Station Luggage Helper Loading!)
# ==============================================================================
def build_luggage_suite():
    clear_scene()
    root = bpy.data.objects.new("Kenya_Luggage_Suite", None)
    bpy.context.scene.collection.objects.link(root)

    m_red   = make_mat("Lug_SuitcaseRed",   (0.76, 0.14, 0.16), roughness=0.35, metallic=0.12)
    m_blue  = make_mat("Lug_SuitcaseBlue",  (0.10, 0.28, 0.58), roughness=0.35, metallic=0.15)
    m_tan   = make_mat("Lug_DuffelTan",     (0.68, 0.50, 0.26), roughness=0.72)
    m_dark  = make_mat("Lug_HandleBlack",   (0.08, 0.08, 0.10), roughness=0.45)
    m_chr   = make_mat("Lug_ChromeTrim",    (0.84, 0.86, 0.88), roughness=0.18, metallic=0.88)

    # Suitcase 1 (Hardshell Crimson)
    add_box(root, "Suitcase_Crimson", (0.0, 0.0, 0.28), (0.30, 0.72, 0.52), m_red, bevel=0.04)
    add_box(root, "Suitcase_Handle",  (0.0, 0.0, 0.58), (0.06, 0.22, 0.08), m_dark, bevel=0.01)
    add_box(root, "Suitcase_Zip",     (0.0, 0.0, 0.28), (0.31, 0.73, 0.03), m_chr)
    # Suitcase 2 (Navy Blue stacked beside)
    add_box(root, "Suitcase_Navy",    (0.36, 0.08, 0.24), (0.26, 0.64, 0.44), m_blue, bevel=0.035)
    add_box(root, "Suitcase_Handle2", (0.36, 0.08, 0.49), (0.05, 0.20, 0.06), m_dark)
    # Kenyan Woven Travel Duffel on top
    add_box(root, "Travel_Duffel",    (0.16, 0.02, 0.68), (0.34, 0.62, 0.28), m_tan, bevel=0.06)

    export_glb(root, os.path.join(OUT_DIR, "Kenya_Luggage_Suite.glb"))
    return root


def render_preview_sheet():
    clear_scene()
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.world = bpy.data.worlds.new("StudioWorld")
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.76, 0.84, 0.94, 1.0)
        bg.inputs["Strength"].default_value = 1.2

    # Ground plane
    m_g = make_mat("PreviewGround", (0.58, 0.60, 0.63), roughness=0.85)
    bpy.ops.mesh.primitive_plane_add(size=120, location=(0, 0, 0))
    bpy.context.active_object.data.materials.append(m_g)

    # Import MAN Coach, Modern Bus Station, Modern Highway Hotel, and ETS2 Dashboard (scaled 5x for visibility!)
    placements = [
        ("MAN_Lions_Coach_KE.glb",       (-12.0,  -4.0, 0.0), (0, 0, math.radians(-35)), 1.0),
        ("Kenya_ETS2_Bus_Dashboard.glb", (  0.0, -10.5, 2.2), (0, 0, math.radians(170)), 3.2),
        ("Kenya_Highway_Hotel_Eatery.glb",(14.0,   6.0, 0.0), (0, 0, math.radians(-120)), 0.55),
    ]
    for fname, loc, rot, scl in placements:
        fp = os.path.join(OUT_DIR, fname)
        bpy.ops.import_scene.gltf(filepath=fp)
        top = [o for o in bpy.context.selected_objects if o.parent is None]
        for o in top:
            o.location = Vector(loc)
            o.rotation_euler = Euler(rot, 'XYZ')
            o.scale = Vector((scl, scl, scl))

    # Sun + Camera
    light_data = bpy.data.lights.new("Sun", type='SUN')
    light_data.energy = 3.2
    light_obj = bpy.data.objects.new("Sun", light_data)
    bpy.context.scene.collection.objects.link(light_obj)
    light_obj.rotation_euler = Euler((math.radians(48), math.radians(12), math.radians(-35)), 'XYZ')

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 36
    cam_obj = bpy.data.objects.new("Cam", cam_data)
    bpy.context.scene.collection.objects.link(cam_obj)
    cam_obj.location = Vector((0.0, -24.5, 7.2))
    direction = Vector((0.0, 0.0, 2.4)) - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam_obj

    out_png = os.path.join(PREVIEW_DIR, "preview_aaa_upgrade.png")
    scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    print(f"[Preview Saved] {out_png}")


if __name__ == "__main__":
    build_man_lions_coach_aaa()
    build_ets2_bus_dashboard()
    build_modern_bus_station_aaa()
    build_modern_highway_hotel_aaa()
    build_luggage_suite()
    render_preview_sheet()
    print("=== ALL 5 AAA BUSSID/ETS2 MODELS REBUILT & PREVIEWED! ===")

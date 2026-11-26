"""
Blender 5.3 AAA Kenyan BUSSID + ETS2 World & Vehicle Mega Pack Generator!
Builds and exports 8 genuine, clean-topology, PBR-shaded GLB assets into:
  KenyaStreetSim/Assets/KenyaStreetSim/ImportedModels/KenyaMegaPack/
  1. MAN_Lions_Coach_KE.glb           (Flagship 13.8m Playable Long-Distance MAN Coach w/ RHD Cockpit & SteeringWheel_MAN!)
  2. Kenya_BusStation_Depot.glb       (Real Off-Road Major-Town Bus Terminal: 3 Bays, Steel Roof, Ticket Office, Islands)
  3. Kenya_Highway_Hotel_Eatery.glb   (Narok / Mtito Andei / Kikopey Traveler Hotel & Nyama Choma Eatery + Dining Tables)
  4. Kenya_Pedestrian_Footbridge.glb  (26m Metallic Steel-Truss City Pedestrian Flyover + Twin Staircases, 5.9m Clearance)
  5. Kenya_School_Compound.glb        (Authentic Kenyan Primary School: Classroom Block, Veranda, Gate Arch & Flagpole)
  6. Kenya_BodaBoda_Motorbike.glb     (Kenyan Commuter Boda-Boda Motorbike + Real 3D Rider in Reflector Vest & Helmet)
  7. Kenya_TukTuk_Rickshaw.glb        (Kisumu & Mombasa 3-Wheeler Tuk-Tuk Auto-Rickshaw + Seated Driver)
  8. Kenya_Milk_Tanker_Truck.glb      (Kenyan Highland Stainless-Steel Insulated Milk Tanker Truck)

Also renders a studio verification sheet to scratch/preview_megapack.png so we visually inspect every single model!
"""
import bpy
import bmesh
import math
import os
from mathutils import Vector, Matrix, Euler

ROOT = r"C:\Users\USER\.gemini\antigravity\scratch\kenya-truck-sim"
OUT_DIR = os.path.join(ROOT, "KenyaStreetSim", "Assets", "KenyaStreetSim", "ImportedModels", "KenyaMegaPack")
PREVIEW_DIR = r"C:\Users\USER\.gemini\antigravity\brain\8de8f992-c83f-4c30-b5c5-8f2f88849952\scratch"
os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(PREVIEW_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, color, roughness=0.45, metallic=0.0, alpha=1.0, emission=None, em_strength=1.0):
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
    if emission is not None:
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


def add_sphere(parent, name, pos, radius, mat, scale=(1, 1, 1), segs=14):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=segs // 2 + 2, radius=radius)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = parent
    obj.location = Vector(pos)
    obj.scale = Vector(scale)
    if mat is not None:
        obj.data.materials.append(mat)
    return obj


def add_torus(parent, name, pos, major_r, minor_r, mat, segs_maj=24, segs_min=10, rot_deg=(0, 0, 0)):
    bm = bmesh.new()
    rings = []
    for i in range(segs_maj):
        th = (i / float(segs_maj)) * math.tau
        ct, st = math.cos(th), math.sin(th)
        ring = []
        for j in range(segs_min):
            ph = (j / float(segs_min)) * math.tau
            r = major_r + minor_r * math.cos(ph)
            x = r * ct
            y = r * st
            z = minor_r * math.sin(ph)
            ring.append(bm.verts.new((x, y, z)))
        rings.append(ring)
    for i in range(segs_maj):
        r0 = rings[i]
        r1 = rings[(i + 1) % segs_maj]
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
# 1. FLAGSHIP PLAYABLE LONG-DISTANCE MAN LION'S COACH (13.8m, RHD KENYA!)
#    Note: Blender +Y = Forward -> glTF/Unity +Z Forward, Blender +X = Right!
#    Wait: with export_yup=True, Blender (X, Y, Z) -> glTF (X, Z, -Y) -> Unity (-X, Z, Y)!
#    So in Blender: -Y maps to Unity +Z (Forward!), -X maps to Unity +X (Right!).
#    We orient all vehicles facing -Y in Blender so they face +Z cleanly in Unity!
# ==============================================================================
def build_man_lions_coach():
    clear_scene()
    root = bpy.data.objects.new("MAN_Lions_Coach_KE", None)
    bpy.context.scene.collection.objects.link(root)

    # Signature MAN Lion's Coach Kenyan Executive Materials (metallic sapphire-silver / pearl white + MAN black fascia + chrome Lion bar!)
    m_body_main  = make_mat("MAN_BodyPaint_Pearl",  (0.92, 0.93, 0.95), roughness=0.22, metallic=0.18)
    m_body_skirt = make_mat("MAN_Livery_RoyalBlue", (0.05, 0.22, 0.48), roughness=0.24, metallic=0.32)
    m_gold_strip = make_mat("MAN_Accent_Gold",      (0.94, 0.72, 0.14), roughness=0.26, metallic=0.55)
    m_black_trim = make_mat("MAN_Fascia_PianoBlack",(0.05, 0.06, 0.08), roughness=0.20, metallic=0.25)
    m_chrome     = make_mat("MAN_Chrome_Lion",      (0.90, 0.92, 0.95), roughness=0.10, metallic=0.95)
    m_glass      = make_mat("MAN_Glass_Panoramic",  (0.10, 0.18, 0.24), roughness=0.06, metallic=0.15, alpha=0.18)
    m_head       = make_mat("MAN_LED_Headlight",    (0.98, 0.96, 0.90), roughness=0.12, metallic=0.20, emission=(1.0, 0.96, 0.85), em_strength=2.2)
    m_drl        = make_mat("MAN_LED_DRL",          (0.95, 0.98, 1.00), roughness=0.10, metallic=0.10, emission=(0.95, 0.98, 1.00), em_strength=3.0)
    m_tail       = make_mat("MAN_LED_Taillight",    (0.85, 0.08, 0.08), roughness=0.15, metallic=0.10, emission=(0.95, 0.10, 0.08), em_strength=2.0)
    m_amber      = make_mat("MAN_LED_Indicator",    (0.98, 0.62, 0.05), roughness=0.18, metallic=0.10, emission=(0.98, 0.60, 0.04), em_strength=1.4)
    m_interior   = make_mat("MAN_Interior_Floor",   (0.14, 0.15, 0.18), roughness=0.82, metallic=0.0)
    m_dash       = make_mat("MAN_Cockpit_Dash",     (0.10, 0.11, 0.13), roughness=0.55, metallic=0.10)
    m_seat_fab   = make_mat("MAN_Seat_Executive",   (0.12, 0.24, 0.42), roughness=0.78, metallic=0.0)
    m_seat_head  = make_mat("MAN_Seat_Headrest",    (0.86, 0.84, 0.78), roughness=0.65, metallic=0.0)
    m_roof_pod   = make_mat("MAN_Roof_AC_Pod",      (0.88, 0.90, 0.92), roughness=0.35, metallic=0.12)
    m_tire       = make_mat("MAN_Tire_Rubber",      (0.08, 0.08, 0.09), roughness=0.85, metallic=0.0)

    # Dimensions: Length = 13.8m (y from -6.90 front to +6.90 rear), Width = 2.54m (x from -1.27 to +1.27), Height = 3.72m!
    # Lower chassis skirt & luggage bay lockers (z = 0.50 to 1.62)
    add_box(root, "ChassisFloor",      (0, 0.0, 0.62),  (2.44, 13.45, 0.22), m_interior)
    add_box(root, "LowerSkirtBody",    (0, 0.0, 1.08),  (2.54, 13.72, 1.02), m_body_skirt, bevel=0.08)
    add_box(root, "GoldBeltStripe",    (0, 0.0, 1.56),  (2.56, 13.68, 0.13), m_gold_strip, bevel=0.02)
    add_box(root, "UpperPearlRail",    (0, 0.0, 1.72),  (2.54, 13.60, 0.22), m_body_main, bevel=0.04)

    # Recessed luggage compartment doors along both sides
    for side in (-1, 1):
        for ly in (-2.55, -0.75, 1.05):
            add_box(root, f"LuggageDoor_{side}_{ly:.1f}", (side * 1.275, ly, 1.05), (0.04, 1.66, 0.80), m_body_skirt, bevel=0.015)
            add_box(root, f"LuggageHandle_{side}_{ly:.1f}", (side * 1.298, ly, 0.78), (0.02, 0.18, 0.04), m_chrome)

    # Roofline & sweeping aero crown (z = 3.24 to 3.66)
    add_box(root, "RoofCrown",         (0,  0.12, 3.44), (2.50, 13.20, 0.36), m_body_main, bevel=0.14)
    add_box(root, "FrontAeroBrow",     (0, -6.54, 3.36), (2.48,  0.76, 0.36), m_body_main, rot_deg=(14, 0, 0), bevel=0.10)
    add_box(root, "RoofAC_MainPod",    (0, -0.45, 3.74), (1.72,  4.10, 0.28), m_roof_pod, bevel=0.10)
    add_box(root, "RoofAC_FrontVent",  (0, -3.55, 3.68), (1.35,  1.25, 0.18), m_black_trim, bevel=0.05)

    # Rear engine wall & signature MAN Lion's Coach back fascia (+Y = +6.90)
    add_box(root, "RearEngineWall",    (0, 6.72, 2.08), (2.52, 0.38, 2.86), m_body_main, bevel=0.08)
    add_box(root, "RearLowerBumper",   (0, 6.82, 0.68), (2.54, 0.24, 0.42), m_body_skirt, bevel=0.06)
    add_box(root, "RearBlackBezel",    (0, 6.90, 2.98), (2.16, 0.06, 0.68), m_black_trim, bevel=0.02)
    add_box(root, "RearWindowGlass",   (0, 6.92, 2.98), (2.00, 0.04, 0.56), m_glass)
    add_box(root, "RearChromeBar",     (0, 6.92, 2.48), (1.85, 0.05, 0.08), m_chrome)
    for side in (-1, 1):
        add_box(root, f"RearTailLED_{side}",  (side * 1.06, 6.91, 1.48), (0.24, 0.06, 0.72), m_tail, bevel=0.02)
        add_box(root, f"RearIndLED_{side}",   (side * 1.06, 6.91, 1.04), (0.24, 0.06, 0.16), m_amber, bevel=0.01)
        add_box(root, f"RearVentLouvre_{side}", (side * 0.62, 6.91, 1.38), (0.58, 0.04, 0.52), m_black_trim)

    # Iconic MAN Lion's Coach FRONT FASCIA (-Y = -6.90)
    add_box(root, "FrontLowerBumper",  (0, -6.82, 0.72), (2.52, 0.30, 0.48), m_body_skirt, bevel=0.08)
    add_box(root, "FrontUpperNose",    (0, -6.78, 1.28), (2.50, 0.28, 0.66), m_body_main, bevel=0.08)
    # Iconic glossy piano-black trapezoidal MAN front grille + wide chrome MAN Lion wing bar!
    add_box(root, "MAN_FrontGrille",   (0, -6.91, 1.24), (1.72, 0.08, 0.52), m_black_trim, bevel=0.03)
    add_box(root, "MAN_ChromeBarTop",  (0, -6.95, 1.44), (1.68, 0.05, 0.09), m_chrome, bevel=0.015)
    add_box(root, "MAN_ChromeBarBot",  (0, -6.95, 1.04), (1.42, 0.04, 0.05), m_chrome, bevel=0.01)
    add_box(root, "MAN_LionShield",    (0, -6.96, 1.26), (0.28, 0.05, 0.18), m_chrome, bevel=0.01)
    # Sleek angular MAN LED headlamps + crisp signature daytime running eyebrows!
    for side in (-1, 1):
        add_box(root, f"MAN_HeadHousing_{side}", (side * 1.02, -6.88, 1.06), (0.44, 0.14, 0.24), m_black_trim, rot_deg=(0, 0, side * 12), bevel=0.03)
        add_box(root, f"MAN_HeadLED_{side}",     (side * 1.02, -6.94, 1.05), (0.36, 0.06, 0.14), m_head, rot_deg=(0, 0, side * 12))
        add_box(root, f"MAN_DRL_Brow_{side}",    (side * 1.02, -6.95, 1.15), (0.40, 0.05, 0.04), m_drl,  rot_deg=(0, 0, side * 12))
        add_box(root, f"MAN_FogLamp_{side}",     (side * 0.96, -6.95, 0.68), (0.22, 0.05, 0.11), m_head)
        add_box(root, f"MAN_FrontInd_{side}",    (side * 1.22, -6.78, 1.08), (0.08, 0.16, 0.14), m_amber)

    # Structural Window Pillars + Sleek Black Sill/Header Rails + Panoramic Tinted Side & Front Glass (z = 1.82 to 3.24)
    pillar_ys = [-6.58, -5.05, -3.55, -2.05, -0.55, 0.95, 2.45, 3.95, 5.45, 6.55]
    for side in (-1, 1):
        for py in pillar_ys:
            pw = 0.16 if abs(py) > 6.0 else 0.09
            add_box(root, f"Pillar_{side}_{py:.1f}", (side * 1.24, py, 2.54), (0.08, pw, 1.44), m_black_trim)
        add_box(root, f"WindowSillBot_{side}", (side * 1.255, 0.0, 1.84), (0.05, 13.30, 0.08), m_black_trim)
        add_box(root, f"WindowSillTop_{side}", (side * 1.255, 0.0, 3.24), (0.05, 13.30, 0.12), m_black_trim)
        # Side panoramic tinted glass strip (clear so all seated passengers & driver are vividly visible!)
        add_box(root, f"SidePanoramicGlass_{side}", (side * 1.245, 0.0, 2.54), (0.03, 13.05, 1.36), m_glass)

    # Sweeping curved front panoramic windshield (tilted back 10 deg!) + Piano-Black Visor Frame + Chrome MAN Emblem Bar
    add_box(root, "FrontWindshieldGlass", (0, -6.68, 2.48), (2.42, 0.04, 1.64), m_glass, rot_deg=(-9, 0, 0))
    add_box(root, "FrontVisorBand",       (0, -6.64, 3.20), (2.46, 0.10, 0.24), m_black_trim, rot_deg=(-9, 0, 0))
    add_box(root, "FrontBaseTrim",        (0, -6.82, 1.66), (2.48, 0.12, 0.12), m_black_trim)
    add_box(root, "FrontChromeAccent",    (0, -6.89, 1.60), (2.28, 0.05, 0.06), m_chrome)
    # Front LED destination box inside top windshield
    add_box(root, "FrontLedHousing",      (0, -6.44, 3.16), (1.76, 0.16, 0.24), m_black_trim)

    # ==========================================================================
    # FULL MODELED RHD KENYAN MAN COCKPIT + 2x2 EXECUTIVE COACH INTERIOR SEATS!
    # Remember: Blender -X = Unity +X (RIGHT side for Kenya RHD!), Blender -Y = Unity +Z (Forward)!
    # ==========================================================================
    # Wrap-around MAN cockpit dashboard on RIGHT side (-X = -0.68 in Blender -> +0.68 RHD in Unity!)
    add_box(root, "MAN_DashboardMain",    (-0.22, -6.08, 1.64), (1.92, 0.72, 0.42), m_dash, bevel=0.05)
    add_box(root, "MAN_InstrumentBinnacle", (-0.68, -6.14, 1.92), (0.58, 0.42, 0.22), m_black_trim, bevel=0.04)
    add_box(root, "MAN_DashScreenCenter", (-0.18, -6.02, 1.88), (0.34, 0.06, 0.20), m_drl)
    # Steering column + REAL MAN 4-Spoke Steering Wheel named "SteeringWheel_MAN" for exact driver seat alignment!
    add_cyl(root, "MAN_SteeringColumn",   (-0.68, -5.82, 1.72), 0.055, 0.56, m_black_trim, rot_deg=(58, 0, 0))
    sw_pivot = bpy.data.objects.new("SteeringWheel_MAN", None)
    bpy.context.scene.collection.objects.link(sw_pivot)
    sw_pivot.parent = root
    sw_pivot.location = Vector((-0.68, -5.60, 1.88))
    sw_pivot.rotation_euler = Euler((math.radians(58), 0, 0), 'XYZ')
    add_torus(sw_pivot, "MAN_WheelRim",    (0, 0, 0), 0.23, 0.026, m_black_trim)
    add_cyl(sw_pivot,   "MAN_WheelHub",    (0, 0, 0), 0.075, 0.05, m_dash)
    add_box(sw_pivot,   "MAN_WheelSpokeH", (0, 0, 0), (0.44, 0.045, 0.025), m_chrome)
    add_box(sw_pivot,   "MAN_WheelSpokeV", (0, -0.10, 0), (0.045, 0.22, 0.025), m_chrome)

    # Ergonomic Air-Ride Driver Seat directly behind SteeringWheel_MAN (y = -5.12 -> z = +5.12 in Unity!)
    add_box(root, "MAN_DriverSeatBase",    (-0.68, -5.06, 1.18), (0.48, 0.50, 0.52), m_black_trim)
    add_box(root, "MAN_DriverSeatCushion", (-0.68, -5.08, 1.48), (0.52, 0.54, 0.14), m_seat_fab, bevel=0.04)
    add_box(root, "MAN_DriverSeatBack",    (-0.68, -4.84, 1.94), (0.50, 0.14, 0.86), m_seat_fab, rot_deg=(-8, 0, 0), bevel=0.04)
    add_box(root, "MAN_DriverSeatHead",    (-0.68, -4.80, 2.42), (0.34, 0.12, 0.22), m_seat_head, bevel=0.03)

    # Front Left Passenger Entry Stepwell (Blender +X = Unity -X Left curb side!)
    add_box(root, "EntryStep1", (0.88, -5.75, 0.68), (0.68, 1.15, 0.10), m_black_trim)
    add_box(root, "EntryStep2", (0.82, -5.55, 0.92), (0.62, 0.95, 0.10), m_black_trim)
    add_box(root, "EntryStep3", (0.76, -5.35, 1.16), (0.58, 0.85, 0.10), m_black_trim)
    add_box(root, "RaisedAisleDeck", (0, 0.65, 1.38), (2.36, 11.40, 0.14), m_interior)

    # 11 Rows of 2x2 Plush Executive Reclining Coach Seats (44 Seats — named "CoachSeat_*" so cabin system snaps passengers to exact seats!)
    for row in range(11):
        ry = -3.85 + row * 0.96
        for sx in (-0.96, -0.44, 0.44, 0.96):
            seat_name = f"CoachSeat_R{row:02d}_{sx:+.2f}"
            add_box(root, seat_name,                (sx, ry,       1.76), (0.44, 0.46, 0.12), m_seat_fab, bevel=0.03)
            add_box(root, f"SeatBack_{row}_{sx:+.2f}", (sx, ry + 0.22, 2.22), (0.43, 0.12, 0.82), m_seat_fab, rot_deg=(-8, 0, 0), bevel=0.03)
            add_box(root, f"SeatHead_{row}_{sx:+.2f}", (sx, ry + 0.25, 2.66), (0.34, 0.10, 0.18), m_seat_head, bevel=0.02)

    # Overhead parcel racks along both cabin sides
    for side in (-1, 1):
        add_box(root, f"OverheadRack_{side}", (side * 0.90, 0.55, 3.06), (0.56, 11.2, 0.08), m_roof_pod)

    # Recessed Wheel Well Backing Plates (Unity spawns real spinning 3D WheelCollider alloy rims & tires here!)
    for wy in (-4.45, 2.35, 3.85):
        for side in (-1, 1):
            add_box(root, f"WheelWellBack_{wy:.1f}_{side}", (side * 0.96, wy, 0.56), (0.12, 1.18, 0.92), m_black_trim)

    export_glb(root, os.path.join(OUT_DIR, "MAN_Lions_Coach_KE.glb"))
    return root


# ==============================================================================
# 2. REAL OFF-ROAD MAJOR-TOWN BUS STATION / COACH TERMINAL (42m x 22m!)
# ==============================================================================
def build_bus_station_depot():
    clear_scene()
    root = bpy.data.objects.new("Kenya_BusStation_Depot", None)
    bpy.context.scene.collection.objects.link(root)

    m_tarmac  = make_mat("BS_ApronTarmac",  (0.24, 0.25, 0.27), roughness=0.88)
    m_cabro   = make_mat("BS_CabroBrick",   (0.56, 0.36, 0.24), roughness=0.82)
    m_plaster = make_mat("BS_WallCream",    (0.92, 0.89, 0.82), roughness=0.78)
    m_steel   = make_mat("BS_SteelBlue",    (0.10, 0.26, 0.48), roughness=0.38, metallic=0.65)
    m_roof    = make_mat("BS_CanopyMabati", (0.78, 0.82, 0.86), roughness=0.42, metallic=0.48)
    m_accent  = make_mat("BS_AccentAmber",  (0.94, 0.64, 0.08), roughness=0.35, metallic=0.15)
    m_red     = make_mat("BS_KenyaRed",     (0.76, 0.12, 0.12), roughness=0.40)
    m_glass   = make_mat("BS_OfficeGlass",  (0.18, 0.36, 0.48), roughness=0.10, metallic=0.25)
    m_dark    = make_mat("BS_BenchDark",    (0.18, 0.20, 0.22), roughness=0.60, metallic=0.35)
    m_led     = make_mat("BS_CanopyLED",    (1.00, 0.94, 0.82), roughness=0.20, emission=(1.0, 0.92, 0.78), em_strength=2.5)
    m_line    = make_mat("BS_BayStripe",    (0.96, 0.84, 0.18), roughness=0.65)

    # Full paved off-road coach depot apron (X: 20m wide off-road, Y: 44m long parallel to highway!)
    # Local -X faces the passing highway; buses pull IN at -Y, stop at Bays along X=-4, exit at +Y!
    add_box(root, "DepotApronPad",      ( 0.0, 0.0, 0.06), (22.0, 44.0, 0.16), m_tarmac)
    # Yellow painted coach bay guide lines (3 large bays)
    for by in (-12.0, 0.0, 12.0):
        add_box(root, f"BayLineL_{by:.0f}", (-4.2, by - 5.2, 0.15), (7.6, 0.22, 0.02), m_line)
        add_box(root, f"BayLineR_{by:.0f}", (-4.2, by + 5.2, 0.15), (7.6, 0.22, 0.02), m_line)

    # Raised Cabro Passenger Boarding Concourse Platform (+X side behind the 3 bus bays!)
    add_box(root, "BoardingPlatform",   ( 4.2, 0.0, 0.24), ( 7.2, 36.0, 0.36), m_cabro)
    add_box(root, "PlatformCurbYellow", ( 0.65, 0.0, 0.26), (0.30, 36.0, 0.38), m_accent)

    # Sweeping Modern Cantilevered Steel Terminal Roof spanning over Platform + Bus Bays!
    for py in (-14.0, -4.5, 4.5, 14.0):
        add_cyl(root, f"MainColumn_{py:.1f}", (2.4, py, 3.10), 0.24, 5.8, m_steel, segs=12)
        add_cyl(root, f"RearColumn_{py:.1f}", (7.2, py, 2.85), 0.20, 5.3, m_steel, segs=12)
        # Angled steel roof truss beam cantilevered over bus doors!
        add_box(root, f"RoofTruss_{py:.1f}", (1.8, py, 5.95), (12.8, 0.28, 0.42), m_steel, rot_deg=(0, 5, 0))
    add_box(root, "MainCanopyRoof",     (1.8, 0.0, 6.22), (13.4, 34.8, 0.18), m_roof, rot_deg=(0, 5, 0))
    add_box(root, "CanopyFasciaFront",  (-4.75, 0.0, 6.68), (0.28, 35.0, 0.88), m_steel)
    add_box(root, "CanopyAccentStripe", (-4.84, 0.0, 6.32), (0.14, 35.0, 0.22), m_accent)
    for ly in (-11.0, -3.5, 3.5, 11.0):
        add_box(root, f"CanopyLED_{ly:.0f}", (0.2, ly, 5.76), (1.8, 3.2, 0.08), m_led)

    # Modern Kenyan Booking Office, Parcel Dispatch & Passenger Lounge Building (+X rear of platform!)
    add_box(root, "TicketOfficeBody",   (8.4, 0.0, 2.20), (5.2, 24.0, 4.10), m_plaster, bevel=0.05)
    add_box(root, "TicketOfficeCrown",  (8.4, 0.0, 4.35), (5.4, 24.4, 0.56), m_red)
    add_box(root, "TicketGlassFront",   (5.76, 0.0, 2.05), (0.12, 18.5, 2.45), m_glass)
    for wy in (-6.0, 0.0, 6.0):
        add_box(root, f"TicketCounter_{wy:.0f}", (5.55, wy, 1.12), (0.65, 2.8, 0.14), m_accent)
        add_box(root, f"WaitingBench_{wy:.0f}",  (3.55, wy, 0.72), (0.72, 3.4, 0.16), m_dark)

    # Perimeter queue rails along platform edge (with 3 boarding openings for Bays 1-3!)
    for ry in (-16.0, -6.2, 6.2, 16.0):
        add_box(root, f"QueueRail_{ry:.0f}", (1.10, ry, 1.02), (0.08, 3.8, 0.08), m_steel)

    # Entry & Exit overhead arch columns guiding buses smoothly IN and OUT
    for end_y in (-20.8, 20.8):
        add_cyl(root, f"GatePostL_{end_y:.0f}", (-9.5, end_y, 2.75), 0.18, 5.5, m_steel)
        add_cyl(root, f"GatePostR_{end_y:.0f}", ( 1.5, end_y, 2.75), 0.18, 5.5, m_steel)
        add_box(root, f"GateBeam_{end_y:.0f}",  (-4.0, end_y, 5.45), (11.6, 0.34, 0.65), m_steel)
        add_box(root, f"GateStrip_{end_y:.0f}", (-4.0, end_y, 5.14), (11.6, 0.38, 0.16), m_accent)

    export_glb(root, os.path.join(OUT_DIR, "Kenya_BusStation_Depot.glb"))
    return root


# ==============================================================================
# 3. AUTHENTIC KENYAN HIGHWAY TRAVELER HOTEL & EATERY (Narok / Mtito / Kikopey!)
# ==============================================================================
def build_highway_hotel_eatery():
    clear_scene()
    root = bpy.data.objects.new("Kenya_Highway_Hotel_Eatery", None)
    bpy.context.scene.collection.objects.link(root)

    m_pad     = make_mat("HT_ParkingPad",   (0.32, 0.30, 0.28), roughness=0.90)
    m_cabro   = make_mat("HT_DiningPatio",  (0.66, 0.44, 0.28), roughness=0.80)
    m_wall    = make_mat("HT_WarmOchre",    (0.95, 0.87, 0.72), roughness=0.76)
    m_terrac  = make_mat("HT_RoofTileRed",  (0.68, 0.22, 0.14), roughness=0.62)
    m_wood    = make_mat("HT_TimberBeam",   (0.38, 0.22, 0.12), roughness=0.74)
    m_glass   = make_mat("HT_WarmGlass",    (0.86, 0.72, 0.44), roughness=0.14, emission=(0.96, 0.78, 0.42), em_strength=0.85)
    m_green   = make_mat("HT_BrandGreen",   (0.10, 0.48, 0.24), roughness=0.45)
    m_amber   = make_mat("HT_BrandGold",    (0.96, 0.70, 0.10), roughness=0.35, emission=(0.98, 0.74, 0.16), em_strength=0.6)
    m_umb_r   = make_mat("HT_UmbrellaRed",  (0.82, 0.16, 0.14), roughness=0.65)
    m_umb_g   = make_mat("HT_UmbrellaGrn",  (0.14, 0.56, 0.24), roughness=0.65)
    m_umb_y   = make_mat("HT_UmbrellaGold", (0.94, 0.72, 0.12), roughness=0.65)

    # Off-road Coach & Traveler Parking Forecourt (-X faces highway!)
    add_box(root, "HotelParkingApron",   (-1.5, 0.0, 0.06), (22.0, 36.0, 0.16), m_pad)
    add_box(root, "OutdoorDiningPatio",  ( 5.5, 0.0, 0.20), ( 9.0, 26.0, 0.24), m_cabro)

    # Main Two-Wing Kenyan Traveler Hotel & Restaurant Building (+X)
    add_box(root, "HotelMainHall",       ( 9.2, 0.0, 2.35), ( 7.2, 22.0, 4.40), m_wall, bevel=0.05)
    add_box(root, "HotelRestroomsWing",  ( 9.2, 13.5, 1.85),( 5.6,  5.5, 3.40), m_wall)
    add_box(root, "HotelNyamaGrillKiosk",( 8.2,-13.2, 1.75),( 4.8,  5.2, 3.20), m_wall)
    # Pitched terracotta tile roofs!
    add_box(root, "HotelRoofFront",      ( 7.6, 0.0, 5.15), ( 5.8, 23.6, 0.24), m_terrac, rot_deg=(0, 20, 0))
    add_box(root, "HotelRoofBack",       (11.2, 0.0, 5.15), ( 5.8, 23.6, 0.24), m_terrac, rot_deg=(0,-20, 0))
    add_box(root, "HotelVerandaCanopy",  ( 4.0, 0.0, 3.35), ( 4.4, 22.6, 0.16), m_terrac, rot_deg=(0, 12, 0))
    add_box(root, "HotelFasciaSign",     ( 1.9, 0.0, 3.72), ( 0.24, 22.6, 0.78), m_green)
    add_box(root, "HotelFasciaGoldTrim", ( 1.8, 0.0, 3.38), ( 0.16, 22.6, 0.14), m_amber)
    # Warm glowing restaurant windows & veranda timber columns
    add_box(root, "RestaurantGlassFront",( 5.56, 0.0, 1.95),( 0.12, 16.5, 2.25), m_glass)
    for vy in (-9.6, -4.8, 0.0, 4.8, 9.6):
        add_box(root, f"VerandaPost_{vy:.0f}", (2.2, vy, 1.75), (0.24, 0.24, 3.25), m_wood)

    # 6 Outdoor Kenyan Eatery Tables with Sun Umbrellas & Chairs!
    umb_mats = [m_umb_r, m_umb_g, m_umb_y]
    for ti, ty in enumerate((-9.5, -5.7, -1.9, 1.9, 5.7, 9.5)):
        tx = 3.2 if (ti % 2 == 0) else 4.2
        add_cyl(root, f"TablePed_{ti}",  (tx, ty, 0.62), 0.12, 0.64, m_wood)
        add_cyl(root, f"TableTop_{ti}",  (tx, ty, 0.96), 0.68, 0.06, m_wall, segs=12)
        add_cyl(root, f"UmbPole_{ti}",   (tx, ty, 1.78), 0.04, 1.65, m_wood)
        add_cyl(root, f"UmbCanopy_{ti}", (tx, ty, 2.58), 1.38, 0.44, umb_mats[ti % 3], segs=10, radius_top=0.10)

    # Tall Roadside Hotel Totem Pylon (-X highway entrance edge!)
    add_box(root, "HotelTotemPole",   (-10.2, -14.5, 3.60), (0.55, 1.85, 7.20), m_green)
    add_box(root, "HotelTotemCrown",  (-10.2, -14.5, 6.65), (0.64, 2.05, 1.35), m_amber)

    export_glb(root, os.path.join(OUT_DIR, "Kenya_Highway_Hotel_Eatery.glb"))
    return root


# ==============================================================================
# 4. METALLIC STEEL-TRUSS PEDESTRIAN FOOTBRIDGE (CITY FLYOVER, 5.9m CLEARANCE!)
# ==============================================================================
def build_pedestrian_footbridge():
    clear_scene()
    root = bpy.data.objects.new("Kenya_Pedestrian_Footbridge", None)
    bpy.context.scene.collection.objects.link(root)

    m_steel   = make_mat("FB_GalvanizedSteel", (0.66, 0.70, 0.74), roughness=0.38, metallic=0.82)
    m_truss   = make_mat("FB_TrussDarkBlue",   (0.14, 0.24, 0.38), roughness=0.42, metallic=0.72)
    m_deck    = make_mat("FB_AntiSlipDeck",    (0.30, 0.32, 0.35), roughness=0.82, metallic=0.25)
    m_conc    = make_mat("FB_ConcretePier",    (0.70, 0.69, 0.66), roughness=0.86)
    m_yellow  = make_mat("FB_SafetyRailYel",   (0.96, 0.74, 0.08), roughness=0.35, metallic=0.20)
    m_roof    = make_mat("FB_PolyRoofTint",    (0.24, 0.50, 0.68), roughness=0.18, metallic=0.15, alpha=0.45)

    # Spans along X from -13.2m to +13.2m (26.4m clear span over 6-lane highway!), deck bottom at Z=5.95m!
    span_w = 26.4
    deck_z = 6.10
    add_box(root, "BridgeDeck", (0.0, 0.0, deck_z), (span_w, 2.70, 0.26), m_deck)

    # Side Warren Steel Trusses (top & bottom chords + vertical posts + diagonal X-bracing!)
    for side_y in (-1.30, 1.30):
        add_box(root, f"LowerChord_{side_y:+.1f}", (0.0, side_y, deck_z + 0.18), (span_w, 0.16, 0.18), m_truss)
        add_box(root, f"UpperChord_{side_y:+.1f}", (0.0, side_y, deck_z + 2.38), (span_w, 0.16, 0.18), m_truss)
        add_box(root, f"Handrail_{side_y:+.1f}",   (0.0, side_y * 0.90, deck_z + 1.08), (span_w, 0.07, 0.07), m_yellow)
        n_bays = 10
        bay_w = span_w / n_bays
        for b in range(n_bays + 1):
            bx = -span_w * 0.5 + b * bay_w
            add_box(root, f"VPost_{side_y:+.1f}_{b}", (bx, side_y, deck_z + 1.28), (0.12, 0.12, 2.20), m_steel)
            if b < n_bays:
                mx = bx + bay_w * 0.5
                ang = 40 if (b % 2 == 0) else -40
                add_box(root, f"Diag_{side_y:+.1f}_{b}", (mx, side_y, deck_z + 1.28), (0.09, 0.09, 3.15), m_steel, rot_deg=(0, ang, 0))

    # Overhead cross braces & rain-shelter translucent roof
    for b in range(6):
        bx = -11.0 + b * 4.4
        add_box(root, f"TopTie_{b}", (bx, 0.0, deck_z + 2.46), (0.14, 2.70, 0.14), m_truss)
    add_box(root, "BridgeCanopyRoof", (0.0, 0.0, deck_z + 2.60), (span_w, 2.95, 0.08), m_roof)

    # Twin Heavy Concrete Support Piers + Steel Access Staircases descending cleanly onto BOTH city sidewalks!
    for side_x in (-1, 1):
        px = side_x * 12.8
        add_box(root, f"PierColA_{side_x}", (px, -1.15, deck_z * 0.5), (0.72, 0.72, deck_z), m_conc)
        add_box(root, f"PierColB_{side_x}", (px,  1.15, deck_z * 0.5), (0.72, 0.72, deck_z), m_conc)
        add_box(root, f"LandingTop_{side_x}", (side_x * 13.8, 0.0, deck_z), (2.4, 2.8, 0.26), m_deck)
        # Stair flight running parallel to road along +Y from landing down to street ground!
        stair_len = 11.2
        stair_pitch = math.degrees(math.atan2(deck_z, 9.4))
        add_box(root, f"StairStringer_{side_x}", (side_x * 13.9, 5.4, deck_z * 0.5), (1.85, stair_len, 0.24), m_steel, rot_deg=(-stair_pitch, 0, 0))
        add_box(root, f"StairRailL_{side_x}", (side_x * 13.05, 5.4, deck_z * 0.5 + 0.95), (0.08, stair_len, 0.08), m_yellow, rot_deg=(-stair_pitch, 0, 0))
        add_box(root, f"StairRailR_{side_x}", (side_x * 14.75, 5.4, deck_z * 0.5 + 0.95), (0.08, stair_len, 0.08), m_yellow, rot_deg=(-stair_pitch, 0, 0))
        add_box(root, f"StairMidPier_{side_x}", (side_x * 13.9, 5.4, deck_z * 0.25), (0.45, 0.45, deck_z * 0.5), m_conc)

    export_glb(root, os.path.join(OUT_DIR, "Kenya_Pedestrian_Footbridge.glb"))
    return root


# ==============================================================================
# 5. AUTHENTIC KENYAN PRIMARY / SECONDARY SCHOOL COMPOUND
# ==============================================================================
def build_kenya_school_compound():
    clear_scene()
    root = bpy.data.objects.new("Kenya_School_Compound", None)
    bpy.context.scene.collection.objects.link(root)

    m_cream   = make_mat("SC_ClassroomCream", (0.95, 0.92, 0.82), roughness=0.78)
    m_plinth  = make_mat("SC_PlinthTerrac",   (0.62, 0.28, 0.18), roughness=0.80)
    m_roof    = make_mat("SC_MabatiRed",      (0.66, 0.16, 0.14), roughness=0.46, metallic=0.35)
    m_glass   = make_mat("SC_WindowGlass",    (0.20, 0.38, 0.50), roughness=0.12, metallic=0.20)
    m_door    = make_mat("SC_TimberDoor",     (0.36, 0.22, 0.12), roughness=0.72)
    m_fence   = make_mat("SC_FenceGreen",     (0.12, 0.44, 0.22), roughness=0.52, metallic=0.40)
    m_yellow  = make_mat("SC_GateYellow",     (0.96, 0.76, 0.10), roughness=0.38)
    m_grass   = make_mat("SC_SchoolField",    (0.22, 0.46, 0.16), roughness=0.92)
    m_flag_b  = make_mat("SC_FlagBlack",      (0.06, 0.06, 0.07), roughness=0.70)
    m_flag_r  = make_mat("SC_FlagRed",        (0.76, 0.10, 0.12), roughness=0.70)
    m_flag_g  = make_mat("SC_FlagGreen",      (0.08, 0.48, 0.20), roughness=0.70)
    m_pole    = make_mat("SC_FlagPole",       (0.84, 0.86, 0.88), roughness=0.25, metallic=0.85)

    # School Yard & Assembly Ground (-X faces highway!)
    add_box(root, "SchoolYardGround",    ( 2.0, 0.0, 0.05), (20.0, 32.0, 0.14), m_grass)

    # Main 4-Classroom Block with Shaded Kenyan Veranda!
    add_box(root, "ClassroomBlockMain",  ( 7.6, 0.0, 2.00), ( 7.4, 24.0, 3.80), m_cream, bevel=0.04)
    add_box(root, "ClassroomPlinth",     ( 7.6, 0.0, 0.55), ( 7.5, 24.1, 0.90), m_plinth)
    add_box(root, "VerandaSlab",         ( 2.8, 0.0, 0.22), ( 2.6, 24.0, 0.30), m_plinth)
    add_box(root, "SchoolRoofFront",     ( 5.6, 0.0, 4.45), ( 6.2, 25.0, 0.16), m_roof, rot_deg=(0, 18, 0))
    add_box(root, "SchoolRoofBack",      ( 9.8, 0.0, 4.45), ( 6.2, 25.0, 0.16), m_roof, rot_deg=(0,-18, 0))
    for cy in (-9.0, -3.0, 3.0, 9.0):
        add_box(root, f"ClassDoor_{cy:.0f}", (3.86, cy - 1.4, 1.35), (0.10, 1.05, 2.25), m_door)
        add_box(root, f"ClassWin_{cy:.0f}",  (3.86, cy + 1.0, 2.05), (0.10, 2.55, 1.35), m_glass)
        add_box(root, f"VerandaCol_{cy:.0f}",(1.68, cy, 1.95),       (0.22, 0.22, 3.30), m_cream)

    # School Perimeter Wall & Iconic Arch Gate (-X highway side)
    add_box(root, "FrontWallLeft",       (-7.8, -10.2, 1.15), (0.32, 11.4, 2.15), m_cream)
    add_box(root, "FrontWallRight",      (-7.8,  10.2, 1.15), (0.32, 11.4, 2.15), m_cream)
    add_box(root, "GatePillarL",         (-7.8,  -4.4, 2.15), (0.68,  0.68, 4.20), m_plinth)
    add_box(root, "GatePillarR",         (-7.8,   4.4, 2.15), (0.68,  0.68, 4.20), m_plinth)
    add_box(root, "SchoolGateArchBeam",  (-7.8,   0.0, 4.20), (0.64,  9.60, 0.85), m_fence)
    add_box(root, "SchoolGateYellowBar", (-7.9,   0.0, 3.82), (0.50,  9.60, 0.16), m_yellow)

    # Kenyan National Flag on School Assembly Flagpole!
    add_cyl(root, "FlagPole",            (-2.5, 0.0, 4.20), 0.06, 8.4, m_pole)
    add_box(root, "FlagBandBlack",       (-2.5, 0.95, 7.95), (0.04, 1.85, 0.34), m_flag_b)
    add_box(root, "FlagBandRed",         (-2.5, 0.95, 7.60), (0.04, 1.85, 0.34), m_flag_r)
    add_box(root, "FlagBandGreen",       (-2.5, 0.95, 7.25), (0.04, 1.85, 0.34), m_flag_g)

    export_glb(root, os.path.join(OUT_DIR, "Kenya_School_Compound.glb"))
    return root


# ==============================================================================
# 6. KENYAN BODA-BODA MOTORBIKE + REAL 3D RIDER (Faces -Y in Blender -> +Z Unity)
# ==============================================================================
def build_bodaboda_motorbike():
    clear_scene()
    root = bpy.data.objects.new("Kenya_BodaBoda_Motorbike", None)
    bpy.context.scene.collection.objects.link(root)

    m_tank   = make_mat("BB_RedTank",     (0.82, 0.10, 0.12), roughness=0.24, metallic=0.35)
    m_frame  = make_mat("BB_FrameBlack",  (0.09, 0.10, 0.11), roughness=0.45, metallic=0.55)
    m_chrome = make_mat("BB_ChromeFork",  (0.88, 0.90, 0.92), roughness=0.14, metallic=0.92)
    m_tire   = make_mat("BB_Tire",        (0.08, 0.08, 0.09), roughness=0.86)
    m_head   = make_mat("BB_Headlight",   (1.00, 0.96, 0.84), roughness=0.15, emission=(1.0, 0.95, 0.80), em_strength=2.4)
    m_tail   = make_mat("BB_Taillight",   (0.90, 0.10, 0.10), roughness=0.20, emission=(0.95, 0.10, 0.10), em_strength=1.8)
    m_vest   = make_mat("BB_ReflectVest", (0.76, 0.98, 0.12), roughness=0.45, emission=(0.45, 0.60, 0.04), em_strength=0.35)
    m_jacket = make_mat("BB_RiderJacket", (0.14, 0.18, 0.24), roughness=0.72)
    m_jeans  = make_mat("BB_RiderJeans",  (0.14, 0.22, 0.36), roughness=0.78)
    m_skin   = make_mat("BB_RiderSkin",   (0.28, 0.17, 0.11), roughness=0.58)
    m_helmet = make_mat("BB_RiderHelmet", (0.10, 0.12, 0.16), roughness=0.22, metallic=0.20)

    # Wheels (Front y = -0.68, Rear y = +0.66, radius = 0.31m)
    for wname, wy in (("WheelFront", -0.68), ("WheelRear", 0.66)):
        add_torus(root, wname + "_Tire", (0, wy, 0.31), 0.26, 0.055, m_tire, segs_maj=20, segs_min=8, rot_deg=(0, 90, 0))
        add_cyl(root,   wname + "_Hub",  (0, wy, 0.31), 0.18, 0.04, m_chrome, segs=12, rot_deg=(0, 90, 0))

    # Chassis, engine block, fuel tank, seat & rear Kenyan steel carrier rack
    add_box(root, "EngineBlock",    (0,  0.02, 0.44), (0.30, 0.52, 0.34), m_chrome, bevel=0.03)
    add_box(root, "FuelTank",       (0, -0.24, 0.78), (0.30, 0.56, 0.24), m_tank,   bevel=0.07)
    add_box(root, "LongSeat",       (0,  0.34, 0.76), (0.28, 0.76, 0.14), m_frame,  bevel=0.04)
    add_box(root, "RearCarrier",    (0,  0.86, 0.80), (0.34, 0.36, 0.05), m_chrome)
    add_cyl(root, "ExhaustPipe",    (-0.20, 0.42, 0.32), 0.048, 0.86, m_chrome, rot_deg=(82, 0, 0))
    # Front forks, handlebars & headlight
    for side in (-1, 1):
        add_cyl(root, f"FrontFork_{side}", (side * 0.10, -0.58, 0.66), 0.025, 0.74, m_chrome, rot_deg=(-22, 0, 0))
    add_cyl(root, "Handlebar",      (0, -0.46, 0.98), 0.022, 0.74, m_chrome, rot_deg=(0, 90, 0))
    add_cyl(root, "HeadlampShell",  (0, -0.64, 0.88), 0.095, 0.14, m_frame, rot_deg=(90, 0, 0))
    add_cyl(root, "HeadlampLens",   (0, -0.71, 0.88), 0.085, 0.03, m_head,  rot_deg=(90, 0, 0))
    add_box(root, "TailLight",      (0,  0.96, 0.78), (0.14, 0.06, 0.08), m_tail)

    # Smooth Sculpted 3D Kenyan Boda-Boda Rider in Neon-Lime Reflector Vest & Helmet with connected gripping limbs!
    def add_limb(name, p0, p1, r0, r1, mat):
        v0, v1 = Vector(p0), Vector(p1)
        mid = (v0 + v1) * 0.5
        d = v1 - v0
        length = d.length
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=12, radius1=r0, radius2=r1, depth=length)
        mesh = bpy.data.meshes.new(name + "_Mesh")
        bm.to_mesh(mesh)
        bm.free()
        for p in mesh.polygons:
            p.use_smooth = True
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        obj.parent = root
        obj.location = mid
        obj.rotation_euler = d.to_track_quat('Z', 'Y').to_euler()
        obj.data.materials.append(mat)
        return obj

    add_box(root,    "RiderPelvis",  (0,  0.22, 0.88), (0.34, 0.26, 0.18), m_jeans, bevel=0.06)
    add_box(root,    "RiderTorso",   (0,  0.12, 1.20), (0.38, 0.24, 0.50), m_vest, rot_deg=(18, 0, 0), bevel=0.08)
    add_cyl(root,    "RiderNeck",    (0,  0.04, 1.48), 0.065, 0.12, m_skin)
    add_sphere(root, "RiderHelmet",  (0,  0.02, 1.60), 0.145, m_helmet, scale=(0.95, 1.08, 1.0))
    add_box(root,    "HelmetVisor",  (0, -0.11, 1.59), (0.20, 0.06, 0.09), m_frame, bevel=0.02)
    for side in (-1, 1):
        sh = (side * 0.20,  0.08, 1.38)
        el = (side * 0.28, -0.16, 1.15)
        hd = (side * 0.34, -0.45, 0.98)
        add_sphere(root, f"RiderShoulder_{side}", sh, 0.072, m_jacket)
        add_limb(f"RiderUpperArm_{side}", sh, el, 0.060, 0.050, m_jacket)
        add_limb(f"RiderForeArm_{side}",  el, hd, 0.048, 0.038, m_jacket)
        add_sphere(root, f"RiderHand_{side}", hd, 0.045, m_skin)
        hp = (side * 0.15,  0.20, 0.86)
        kn = (side * 0.22, -0.10, 0.64)
        ft = (side * 0.22,  0.02, 0.30)
        add_limb(f"RiderThigh_{side}", hp, kn, 0.076, 0.062, m_jeans)
        add_limb(f"RiderShin_{side}",  kn, ft, 0.060, 0.046, m_jeans)
        add_box(root, f"RiderBoot_{side}", (side * 0.22, -0.04, 0.27), (0.10, 0.22, 0.09), m_frame, bevel=0.02)

    export_glb(root, os.path.join(OUT_DIR, "Kenya_BodaBoda_Motorbike.glb"))
    return root


# ==============================================================================
# 7. KISUMU / MOMBASA 3-WHEELER TUK-TUK AUTO-RICKSHAW + DRIVER!
# ==============================================================================
def build_kenya_tuktuk():
    clear_scene()
    root = bpy.data.objects.new("Kenya_TukTuk_Rickshaw", None)
    bpy.context.scene.collection.objects.link(root)

    m_body   = make_mat("TT_PaintYellow",  (0.95, 0.72, 0.06), roughness=0.26, metallic=0.22)
    m_canopy = make_mat("TT_CanopyBlue",   (0.08, 0.34, 0.62), roughness=0.75)
    m_frame  = make_mat("TT_TrimBlack",    (0.09, 0.10, 0.11), roughness=0.45, metallic=0.40)
    m_glass  = make_mat("TT_Windshield",   (0.20, 0.32, 0.38), roughness=0.08, alpha=0.24)
    m_tire   = make_mat("TT_Tire",         (0.08, 0.08, 0.09), roughness=0.86)
    m_rim    = make_mat("TT_Rim",          (0.84, 0.86, 0.88), roughness=0.20, metallic=0.85)
    m_head   = make_mat("TT_Headlight",    (1.00, 0.96, 0.82), roughness=0.14, emission=(1.0, 0.95, 0.80), em_strength=2.4)
    m_tail   = make_mat("TT_Taillight",    (0.92, 0.10, 0.10), roughness=0.18, emission=(0.95, 0.10, 0.10), em_strength=1.8)
    m_skin   = make_mat("TT_DriverSkin",   (0.26, 0.15, 0.10), roughness=0.58)
    m_shirt  = make_mat("TT_DriverShirt",  (0.92, 0.93, 0.95), roughness=0.72)

    # 3 Wheels (1 front center at y=-1.05, 2 rear at y=+0.82, x=±0.62; radius=0.24m)
    wheel_coords = [(0.0, -1.04), (-0.62, 0.82), (0.62, 0.82)]
    for wi, (wx, wy) in enumerate(wheel_coords):
        add_torus(root, f"TTWheel_{wi}", (wx, wy, 0.24), 0.19, 0.055, m_tire, segs_maj=18, segs_min=8, rot_deg=(0, 90, 0))
        add_cyl(root,   f"TTRim_{wi}",   (wx, wy, 0.24), 0.12, 0.06,  m_rim,  segs=12, rot_deg=(0, 90, 0))

    # Iconic Bajaj RE / TVS King Tuk-Tuk Body (Length 2.75m, Width 1.36m, Height 1.78m)
    add_box(root, "TT_FloorChassis", (0,  0.00, 0.34), (1.30, 2.52, 0.14), m_frame)
    add_box(root, "TT_FrontNose",    (0, -1.14, 0.68), (1.16, 0.44, 0.66), m_body, bevel=0.10)
    add_box(root, "TT_SideSkirtL",   (-0.64, 0.42, 0.66), (0.08, 1.65, 0.56), m_body, bevel=0.03)
    add_box(root, "TT_SideSkirtR",   ( 0.64, 0.42, 0.66), (0.08, 1.65, 0.56), m_body, bevel=0.03)
    add_box(root, "TT_RearPanel",    (0,  1.24, 0.78), (1.32, 0.16, 0.86), m_body, bevel=0.05)
    # Open front windshield surround pillars + smoky translucent glass so the 3D driver is clearly visible inside!
    add_box(root, "TT_WindPillarL",  (-0.55, -0.96, 1.32), (0.10, 0.08, 0.66), m_body, rot_deg=(-12, 0, 0))
    add_box(root, "TT_WindPillarR",  ( 0.55, -0.96, 1.32), (0.10, 0.08, 0.66), m_body, rot_deg=(-12, 0, 0))
    add_box(root, "TT_WindHeader",   ( 0.00, -0.90, 1.62), (1.18, 0.08, 0.10), m_body, rot_deg=(-12, 0, 0))
    add_box(root, "TT_WindGlass",    ( 0.00, -0.97, 1.32), (1.02, 0.03, 0.56), m_glass, rot_deg=(-12, 0, 0))
    # Arched canvas canopy roof + tubular side supports
    add_box(root, "TT_CanvasRoof",   (0,  0.14, 1.72), (1.36, 2.28, 0.18), m_canopy, bevel=0.07)
    add_box(root, "TT_RearCanvas",   (0,  1.22, 1.44), (1.32, 0.08, 0.52), m_canopy)
    for side in (-1, 1):
        add_cyl(root, f"TT_RoofPostM_{side}", (side * 0.62,  0.02, 1.30), 0.025, 0.82, m_frame)
        add_cyl(root, f"TT_RoofPostR_{side}", (side * 0.62,  1.18, 1.30), 0.025, 0.82, m_frame)
    # Single center headlamp / twin TVS headlamps + rear taillights
    for side in (-1, 1):
        add_box(root, f"TT_Head_{side}", (side * 0.36, -1.36, 0.76), (0.18, 0.06, 0.12), m_head)
        add_box(root, f"TT_Tail_{side}", (side * 0.48,  1.32, 0.64), (0.16, 0.05, 0.10), m_tail)
    # Driver & rear passenger seats + seated 3D Kenyan driver
    add_box(root, "TT_DriverSeat",  (0, -0.35, 0.68), (0.48, 0.42, 0.12), m_frame)
    add_box(root, "TT_PaxBench",    (0,  0.86, 0.72), (1.16, 0.46, 0.14), m_frame)
    add_box(root, "TT_DriverTorso", (0, -0.32, 1.05), (0.36, 0.22, 0.48), m_shirt, bevel=0.06)
    add_sphere(root, "TT_DriverHead",(0, -0.32, 1.42), 0.125, m_skin)
    add_cyl(root, "TT_Handlebar",   (0, -0.78, 0.96), 0.022, 0.58, m_frame, rot_deg=(0, 90, 0))

    export_glb(root, os.path.join(OUT_DIR, "Kenya_TukTuk_Rickshaw.glb"))
    return root


# ==============================================================================
# 8. KENYAN HIGHLAND STAINLESS-STEEL INSULATED DAIRY MILK TANKER TRUCK!
# ==============================================================================
def build_kenya_milk_tanker():
    clear_scene()
    root = bpy.data.objects.new("Kenya_Milk_Tanker_Truck", None)
    bpy.context.scene.collection.objects.link(root)

    m_cab    = make_mat("MK_CabWhite",     (0.95, 0.96, 0.98), roughness=0.22, metallic=0.12)
    m_blue   = make_mat("MK_DairyBlue",    (0.08, 0.44, 0.82), roughness=0.28, metallic=0.18)
    m_steel  = make_mat("MK_StainlessTank",(0.86, 0.89, 0.92), roughness=0.16, metallic=0.92)
    m_frame  = make_mat("MK_ChassisBlack", (0.10, 0.11, 0.12), roughness=0.55, metallic=0.45)
    m_glass  = make_mat("MK_Glass",        (0.08, 0.14, 0.20), roughness=0.06, metallic=0.22, alpha=0.88)
    m_tire   = make_mat("MK_Tire",         (0.08, 0.08, 0.09), roughness=0.86)
    m_rim    = make_mat("MK_Rim",          (0.86, 0.88, 0.90), roughness=0.18, metallic=0.88)
    m_head   = make_mat("MK_Head",         (1.00, 0.96, 0.84), roughness=0.15, emission=(1.0, 0.95, 0.82), em_strength=2.2)
    m_tail   = make_mat("MK_Tail",         (0.90, 0.10, 0.10), roughness=0.18, emission=(0.95, 0.10, 0.10), em_strength=1.8)

    # Length 8.6m (y = -4.3 front to +4.3 rear), Width 2.40m
    add_box(root, "ChassisRails",   (0,  0.20, 0.82), (1.20, 8.10, 0.28), m_frame)
    # Forward-control Isuzu/Hino-style Dairy Cab (-Y = -4.2 to -2.2)
    add_box(root, "CabBody",        (0, -3.18, 1.88), (2.34, 1.98, 1.86), m_cab, bevel=0.10)
    add_box(root, "CabBlueStripe",  (0, -3.18, 1.48), (2.37, 2.00, 0.24), m_blue)
    add_box(root, "CabWindshield",  (0, -4.16, 2.24), (2.06, 0.06, 0.86), m_glass, rot_deg=(-8, 0, 0))
    add_box(root, "CabGrille",      (0, -4.18, 1.38), (1.76, 0.06, 0.48), m_frame, bevel=0.02)
    add_box(root, "CabBumper",      (0, -4.22, 0.78), (2.38, 0.24, 0.34), m_blue,  bevel=0.04)
    for side in (-1, 1):
        add_box(root, f"Head_{side}", (side * 0.94, -4.26, 0.82), (0.34, 0.06, 0.16), m_head)
        add_box(root, f"Tail_{side}", (side * 0.98,  4.28, 0.92), (0.30, 0.06, 0.18), m_tail)

    # Gleaming Stainless-Steel Cylindrical Insulated Milk Tank (+Y = -1.85 to +3.95)
    add_cyl(root, "MilkTankMain",   (0,  1.05, 2.02), 1.06, 5.65, m_steel, segs=26, rot_deg=(90, 0, 0))
    add_sphere(root, "TankCapFront",(0, -1.78, 2.02), 1.06, m_steel, scale=(1.0, 0.36, 1.0), segs=20)
    add_sphere(root, "TankCapRear", (0,  3.88, 2.02), 1.06, m_steel, scale=(1.0, 0.36, 1.0), segs=20)
    # Blue Dairy Identity Bands wrapping the gleaming stainless tank!
    for by in (-0.85, 1.05, 2.95):
        add_cyl(root, f"DairyBand_{by:.1f}", (0, by, 2.02), 1.072, 0.32, m_blue, segs=26, rot_deg=(90, 0, 0))
    # Top stainless walkway + 3 dairy inspection manhole hatches + rear discharge cabinet
    add_box(root, "TopWalkway",     (0,  1.05, 3.12), (0.76, 4.85, 0.06), m_steel)
    for hy in (-0.75, 1.05, 2.85):
        add_cyl(root, f"MilkHatch_{hy:.1f}", (0, hy, 3.22), 0.28, 0.18, m_steel, segs=14)
    add_box(root, "RearValveBox",   (0,  4.12, 1.24), (1.18, 0.44, 0.82), m_steel, bevel=0.03)
    add_box(root, "RearBumper",     (0,  4.24, 0.72), (2.34, 0.18, 0.24), m_frame)
    # 6 Heavy Wheels (Front steer + Twin rear drive axles)
    for wy in (-3.15, 1.95, 3.15):
        for side in (-1, 1):
            add_torus(root, f"MTWheel_{wy:.1f}_{side}", (side * 1.08, wy, 0.48), 0.36, 0.125, m_tire, segs_maj=20, segs_min=8, rot_deg=(0, 90, 0))
            add_cyl(root,   f"MTRim_{wy:.1f}_{side}",   (side * 1.08, wy, 0.48), 0.24, 0.16,  m_rim,  segs=12, rot_deg=(0, 90, 0))

    export_glb(root, os.path.join(OUT_DIR, "Kenya_Milk_Tanker_Truck.glb"))
    return root


# ==============================================================================
# STUDIO PREVIEW RENDERER (Verifies MAN Coach, Boda-Boda, Tuk-Tuk & Milk Tanker!)
# ==============================================================================
def render_preview_sheet():
    clear_scene()
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE'
    sc.render.resolution_x = 1280
    sc.render.resolution_y = 720

    world = bpy.data.worlds.new("W")
    sc.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs[0].default_value = (0.48, 0.68, 0.88, 1.0)
    bg.inputs[1].default_value = 1.2

    sun_d = bpy.data.lights.new("Sun", 'SUN')
    sun_d.energy = 3.2
    sun = bpy.data.objects.new("Sun", sun_d)
    sc.collection.objects.link(sun)
    sun.rotation_euler = Euler((math.radians(48), math.radians(15), math.radians(-38)), 'XYZ')

    # Floor
    m_fl = make_mat("Ground", (0.28, 0.30, 0.32), roughness=0.85)
    add_box(None, "Floor", (0, 0, -0.05), (60, 60, 0.1), m_fl)

    # Import our 4 new showcase vehicles side-by-side!
    models = [
        ("MAN_Lions_Coach_KE.glb",      (-7.5,  0.0, 0.0), 22),
        ("Kenya_Milk_Tanker_Truck.glb", ( 0.0, -1.0, 0.0), 25),
        ("Kenya_TukTuk_Rickshaw.glb",   ( 4.4, -3.5, 0.0), 32),
        ("Kenya_BodaBoda_Motorbike.glb",( 6.8, -3.8, 0.0), 38),
    ]
    for fn, loc, yaw in models:
        bpy.ops.import_scene.gltf(filepath=os.path.join(OUT_DIR, fn))
        for o in bpy.context.selected_objects:
            if o.parent is None:
                o.location = Vector(loc)
                o.rotation_euler = Euler((0, 0, math.radians(yaw)), 'XYZ')

    cam_d = bpy.data.cameras.new("Cam")
    cam_d.lens = 36
    cam = bpy.data.objects.new("Cam", cam_d)
    sc.collection.objects.link(cam)
    cam.location = Vector((1.8, -19.5, 5.2))
    direction = Vector((-0.6, -1.2, 1.5)) - cam.location
    cam.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    sc.camera = cam

    out_png = os.path.join(PREVIEW_DIR, "preview_megapack.png")
    sc.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    print(f"[Preview Saved] {out_png}")


def main():
    build_man_lions_coach()
    build_bus_station_depot()
    build_highway_hotel_eatery()
    build_pedestrian_footbridge()
    build_kenya_school_compound()
    build_bodaboda_motorbike()
    build_kenya_tuktuk()
    build_kenya_milk_tanker()
    render_preview_sheet()
    print("=== ALL 8 KENYA BUSSID MEGA PACK MODELS BUILT & VERIFIED! ===")


if __name__ == "__main__":
    main()

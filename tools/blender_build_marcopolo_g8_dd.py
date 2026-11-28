"""
Complete Blender 5.x Procedural Generator & Exporter for Marcopolo Paradiso G8 1800 DD (8x2 Coach)
Merged & completed from the user's two Marcopolo G8 scripts for Kenya Street Sim (Unity 6 URP).

Outputs:
  1. KenyaStreetSim/Assets/KenyaStreetSim/ImportedModels/OwnedFleet/Marcopolo_G8_1800_DD.glb
  2. KenyaStreetSim/Assets/KenyaStreetSim/ImportedModels/OwnedFleet/Marcopolo_G8_1800_DD.fbx
  3. KenyaStreetSim/BlenderStudio/Marcopolo_G8_1800_DD.blend
  4. Optional preview PNG when passed as the last CLI argument.
"""
import os
import sys
import math
from math import radians
import bpy
import bmesh
from mathutils import Vector, Euler

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.dirname(SCRIPT_DIR)
UNITY_PROJ = os.path.join(REPO_ROOT, "KenyaStreetSim")
OWNED_FLEET_DIR = os.path.join(
    UNITY_PROJ, "Assets", "KenyaStreetSim", "ImportedModels", "OwnedFleet"
)
STUDIO_DIR = os.path.join(UNITY_PROJ, "BlenderStudio")
os.makedirs(OWNED_FLEET_DIR, exist_ok=True)
os.makedirs(STUDIO_DIR, exist_ok=True)


def set_smooth_shading(obj):
    if obj.type != 'MESH' or not obj.data:
        return
    for poly in obj.data.polygons:
        poly.use_smooth = True


def create_mat(name, color, metallic=0.0, roughness=0.4, alpha=1.0, emit_color=None, emit_strength=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf is not None:
        bsdf.inputs["Base Color"].default_value = color
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if alpha < 1.0 and "Alpha" in bsdf.inputs:
            bsdf.inputs["Alpha"].default_value = alpha
        if emit_color is not None and "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = emit_color
            bsdf.inputs["Emission Strength"].default_value = emit_strength
    return mat


def build_marcopolo_g8_dd():
    # ==========================================================================
    # 1. CLEAN SCENE & SETUP COLLECTION
    # ==========================================================================
    if bpy.app.background:
        bpy.ops.wm.read_factory_settings(use_empty=False)

    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    for m in list(bpy.data.meshes):
        if m.users == 0:
            bpy.data.meshes.remove(m)
    for mat in list(bpy.data.materials):
        if mat.users == 0:
            bpy.data.materials.remove(mat)

    col = bpy.data.collections.new("Marcopolo_G8_1800_DD_Complete")
    bpy.context.scene.collection.children.link(col)

    def link_obj(obj):
        for c in list(obj.users_collection):
            c.objects.unlink(obj)
        col.objects.link(obj)

    # ==========================================================================
    # 2. MATERIALS (INCLUDING DYNAMIC EMISSIVE LIGHTS)
    # ==========================================================================
    mat_body      = create_mat("Marcopolo_Blue",      (0.03, 0.16, 0.44, 1.0), metallic=0.55, roughness=0.22)
    mat_lower_sk  = create_mat("Marcopolo_DeepBlue",  (0.02, 0.09, 0.24, 1.0), metallic=0.45, roughness=0.28)
    mat_accent    = create_mat("Marcopolo_Silver",    (0.76, 0.80, 0.86, 1.0), metallic=0.80, roughness=0.20)
    mat_trim      = create_mat("Chrome_Trim",         (0.88, 0.90, 0.94, 1.0), metallic=0.96, roughness=0.12)
    mat_black     = create_mat("Window_Frame_Black",  (0.02, 0.02, 0.03, 1.0), metallic=0.15, roughness=0.25)
    mat_glass     = create_mat("Tinted_Glass",        (0.02, 0.04, 0.07, 1.0), metallic=0.15, roughness=0.04, alpha=0.42)
    mat_interior  = create_mat("Cabin_Floor_Wall",    (0.14, 0.15, 0.18, 1.0), metallic=0.00, roughness=0.80)
    mat_bay_in    = create_mat("Luggage_Bay_Lining",  (0.07, 0.07, 0.09, 1.0), metallic=0.10, roughness=0.75)
    mat_seat      = create_mat("Passenger_Seat",      (0.10, 0.24, 0.48, 1.0), metallic=0.00, roughness=0.65)
    mat_dash      = create_mat("Cockpit_Dash",        (0.04, 0.04, 0.05, 1.0), metallic=0.10, roughness=0.50)
    mat_plastic   = create_mat("Dash_Matte_Trim",     (0.06, 0.07, 0.08, 1.0), metallic=0.05, roughness=0.60)
    mat_plate     = create_mat("Kenya_Plate_Yellow",  (0.95, 0.76, 0.06, 1.0), metallic=0.15, roughness=0.35)
    mat_screen    = create_mat("Digital_Display",     (0.05, 0.35, 0.65, 1.0), metallic=0.10, roughness=0.10,
                               emit_color=(0.10, 0.55, 0.95, 1.0), emit_strength=2.2)
    mat_tire      = create_mat("Tire_Rubber",         (0.02, 0.02, 0.02, 1.0), metallic=0.00, roughness=0.88)
    mat_rim       = create_mat("Alloy_Rim",           (0.80, 0.82, 0.86, 1.0), metallic=0.92, roughness=0.18)

    # Functional Light Materials (matched by MarcopoloBusController.cs)
    mat_headlight = create_mat("Headlight_Bulb",      (1.00, 0.98, 0.92, 1.0), roughness=0.10,
                               emit_color=(1.00, 0.98, 0.92, 1.0), emit_strength=6.0)
    mat_taillight = create_mat("Taillight_Bulb",      (0.80, 0.02, 0.02, 1.0), roughness=0.10,
                               emit_color=(1.00, 0.03, 0.03, 1.0), emit_strength=2.0)
    mat_ind_L     = create_mat("Indicator_Left_Bulb", (0.90, 0.45, 0.00, 1.0), roughness=0.10,
                               emit_color=(1.00, 0.50, 0.00, 1.0), emit_strength=0.0)
    mat_ind_R     = create_mat("Indicator_Right_Bulb",(0.90, 0.45, 0.00, 1.0), roughness=0.10,
                               emit_color=(1.00, 0.50, 0.00, 1.0), emit_strength=0.0)
    mat_cabin_lt  = create_mat("Cabin_LED_Strip",     (1.00, 0.96, 0.88, 1.0), roughness=0.20,
                               emit_color=(1.00, 0.96, 0.88, 1.0), emit_strength=3.5)

    # ==========================================================================
    # 3. MASTER CONTROL PANEL & RIG HIERARCHY
    # ==========================================================================
    bpy.ops.object.empty_add(type='PLAIN_AXES', location=(0, 0, 0))
    drive_ctrl = bpy.context.active_object
    drive_ctrl.name = "Drive_Controller"
    drive_ctrl.empty_display_size = 2.2
    link_obj(drive_ctrl)

    bpy.ops.object.empty_add(type='CUBE', location=(0, 0, 4.8))
    ctrl = bpy.context.active_object
    ctrl.name = "Bus_Control_Panel"
    ctrl.empty_display_size = 0.6
    link_obj(ctrl)
    ctrl.parent = drive_ctrl

    props = {
        "Door_Open":        (0.0, 0.0, 1.0, "Open/Close Front Passenger Door (0 to 1)"),
        "Luggage_Bays":     (0.0, 0.0, 1.0, "Open/Close All Underfloor Luggage Hatches (0 to 1)"),
        "Wipers_Speed":     (0.0, 0.0, 3.0, "Windshield Wiper Speed (0 = Off, 1-3 = Speed)"),
        "Headlights":       (1.0, 0.0, 1.0, "Headlights & Taillights (0 = Off, 1 = On)"),
        "Brake_Lights":     (0.0, 0.0, 1.0, "Brake Lights (0 = Off, 1 = On)"),
        "Cabin_Lights":     (1.0, 0.0, 1.0, "Interior Deck LED Lighting (0 = Off, 1 = On)"),
        "Indicator_Left":   (0.0, 0.0, 1.0, "Left Turn Signal Blinker (0 = Off, 1 = Blinking)"),
        "Indicator_Right":  (0.0, 0.0, 1.0, "Right Turn Signal Blinker (0 = Off, 1 = Blinking)"),
        "Hazard_Lights":    (0.0, 0.0, 1.0, "4-Way Hazard Flashers (0 = Off, 1 = Blinking)"),
    }

    for p_name, (default_val, p_min, p_max, desc) in props.items():
        ctrl[p_name] = default_val
        ui = ctrl.id_properties_ui(p_name)
        ui.update(min=p_min, max=p_max, soft_min=p_min, soft_max=p_max, description=desc)

    bpy.ops.object.empty_add(type='ARROWS', location=(0, 0, 0.52))
    root_chassis = bpy.context.active_object
    root_chassis.name = "Root_Chassis"
    root_chassis.parent = drive_ctrl
    link_obj(root_chassis)
    bpy.context.view_layer.update()

    def attach_to_chassis(obj):
        link_obj(obj)
        obj.parent = root_chassis
        obj.matrix_parent_inverse = root_chassis.matrix_world.inverted()

    def add_mat_driver(mat, expression):
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        if bsdf is None or "Emission Strength" not in bsdf.inputs:
            return
        fcurve = bsdf.inputs["Emission Strength"].driver_add("default_value")
        drv = fcurve.driver
        drv.type = 'SCRIPTED'
        for var_name in ["Headlights", "Brake_Lights", "Cabin_Lights", "Indicator_Left", "Indicator_Right", "Hazard_Lights"]:
            v = drv.variables.new()
            v.name = var_name
            v.targets[0].id = ctrl
            v.targets[0].data_path = f'["{var_name}"]'
        drv.expression = expression

    add_mat_driver(mat_headlight, "Headlights * 8.0")
    add_mat_driver(mat_taillight, "(Headlights * 2.0) + (Brake_Lights * 8.0)")
    add_mat_driver(mat_cabin_lt,  "Cabin_Lights * 4.5")
    add_mat_driver(mat_ind_L,     "(1.0 if (Indicator_Left > 0.5 or Hazard_Lights > 0.5) and (frame % 24 < 12) else 0.0) * 7.0")
    add_mat_driver(mat_ind_R,     "(1.0 if (Indicator_Right > 0.5 or Hazard_Lights > 0.5) and (frame % 24 < 12) else 0.0) * 7.0")

    # 8x2 Wheel Specs (Facing -Y forward in Blender -> +Z forward in Unity glTFast!)
    # Looking toward -Y: +X is Left (Kenya curb side), -X is Right (Kenya driver side!)
    WHEEL_RADIUS = 0.52
    wheel_specs = [
        ("Wheel_FL1",  1.16, -4.8, True),
        ("Wheel_FR1", -1.16, -4.8, True),
        ("Wheel_FL2",  1.16, -3.4, True),
        ("Wheel_FR2", -1.16, -3.4, True),
        ("Wheel_RL1",  1.16,  3.5, False),
        ("Wheel_RR1", -1.16,  3.5, False),
        ("Wheel_RL2",  1.16,  4.9, False),
        ("Wheel_RR2", -1.16,  4.9, False),
    ]

    # ==========================================================================
    # 4. DOUBLE-DECKER BODY SHELL WITH BOOLEAN CUTOUTS (APPLY SOLIDIFY FIRST!)
    # ==========================================================================
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, 2.35))
    body = bpy.context.active_object
    body.name = "DD_Bus_Body"
    body.scale = (2.60, 14.0, 3.65)
    bpy.ops.object.transform_apply(scale=True)

    bm = bmesh.new()
    bm.from_mesh(body.data)
    for v in bm.verts:
        if v.co.y < -6.0 and v.co.z > 2.3:
            v.co.y += 0.50
        if v.co.z > 4.0 and abs(v.co.x) > 1.1:
            v.co.z -= 0.14
    bm.to_mesh(body.data)
    bm.free()

    # Bevel outer hull cleanly BEFORE solidify & booleans so edges are sleek & normals stay outward!
    bevel = body.modifiers.new(name="Body_Bevel", type='BEVEL')
    bevel.width = 0.14
    bevel.segments = 4
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.modifier_apply(modifier=bevel.name)

    solidify = body.modifiers.new(name="Shell_Thickness", type='SOLIDIFY')
    solidify.thickness = 0.08
    solidify.offset = -1.0
    bpy.ops.object.modifier_apply(modifier=solidify.name)

    def cut_body_opening(name, loc, scale, is_cylinder=False, rot=(0, 0, 0)):
        if is_cylinder:
            bpy.ops.mesh.primitive_cylinder_add(
                vertices=32, radius=scale[0], depth=scale[1],
                location=loc, rotation=(0, radians(90), 0)
            )
        else:
            bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
            bpy.context.active_object.scale = scale
            bpy.ops.object.transform_apply(scale=True, rotation=True)
        cutter = bpy.context.active_object
        cutter.name = name
        bool_mod = body.modifiers.new(name=f"Bool_{name}", type='BOOLEAN')
        bool_mod.operation = 'DIFFERENCE'
        bool_mod.solver = 'EXACT'
        bool_mod.object = cutter
        bpy.context.view_layer.objects.active = body
        bpy.ops.object.modifier_apply(modifier=bool_mod.name)
        bpy.data.objects.remove(cutter, do_unlink=True)

    # Wheel arch cutouts
    for name, wx, wy, _ in wheel_specs:
        cut_body_opening(f"Arch_{name}", (wx * 1.05, wy, 0.54), (0.62, 0.75), is_cylinder=True)

    # Left-side curb passenger doorway (Kenya LHT: +X in Blender -> -X left curb in Unity)
    cut_body_opening("Doorway_Opening", (1.25, -5.85, 1.45), (0.40, 0.96, 1.86))

    # 8 Underfloor luggage bay cutouts
    bay_y_positions = [-2.1, -0.7, 0.7, 2.1]
    for side, x_dir in [("Left", 1), ("Right", -1)]:
        for idx, by in enumerate(bay_y_positions):
            cut_body_opening(f"Bay_Cut_{side}_{idx+1}", (x_dir * 1.25, by, 0.88), (0.40, 1.26, 0.56))

    # Panoramic window & windshield cutouts so you see seats & glowing cockpit inside!
    cut_body_opening("Cut_WS_Lower", (0, -6.96, 1.56), (2.34, 0.55, 1.02))
    cut_body_opening("Cut_WS_Upper", (0, -6.72, 3.22), (2.30, 0.70, 1.28))
    for side, x_dir in [("Left", 1), ("Right", -1)]:
        cut_body_opening(f"Cut_WinUp_{side}", (x_dir * 1.26, 0.20, 3.24), (0.40, 12.2, 1.08))
        cut_body_opening(f"Cut_WinLow_{side}", (x_dir * 1.26, 0.05, 1.68), (0.40, 4.70, 0.68))

    # Recalculate outward normals cleanly after Booleans
    bm = bmesh.new()
    bm.from_mesh(body.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(body.data)
    bm.free()

    body.data.materials.clear()
    body.data.materials.append(mat_body)
    attach_to_chassis(body)

    # Roof HVAC / Air Conditioning Aero Pod + Rear Aerodynamic Roof Spoiler
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 1.6, 4.24))
    ac_pod = bpy.context.active_object
    ac_pod.name = "Roof_AC_Unit"
    ac_pod.scale = (1.72, 3.60, 0.24)
    bpy.ops.object.transform_apply(scale=True)
    ac_bev = ac_pod.modifiers.new(name="AC_Bevel", type='BEVEL')
    ac_bev.width = 0.07
    ac_bev.segments = 3
    bpy.context.view_layer.objects.active = ac_pod
    bpy.ops.object.modifier_apply(modifier=ac_bev.name)
    ac_pod.data.materials.append(mat_accent)
    attach_to_chassis(ac_pod)

    # Decorative G8 side livery silver & deep-blue bands + window pillar frames
    for side, x_dir in [("Left", 1), ("Right", -1)]:
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x_dir * 1.312, 0.4, 2.38))
        stripe = bpy.context.active_object
        stripe.name = f"G8_Side_Silver_Trim_{side}"
        stripe.scale = (0.025, 12.6, 0.12)
        bpy.ops.object.transform_apply(scale=True)
        stripe.data.materials.append(mat_accent)
        attach_to_chassis(stripe)

        bpy.ops.mesh.primitive_cube_add(size=1, location=(x_dir * 1.310, 0.4, 2.18))
        stripe2 = bpy.context.active_object
        stripe2.name = f"G8_Side_Dark_Belt_{side}"
        stripe2.scale = (0.02, 12.4, 0.16)
        bpy.ops.object.transform_apply(scale=True)
        stripe2.data.materials.append(mat_lower_sk)
        attach_to_chassis(stripe2)

        # Black vertical window mullions on upper deck for authentic Marcopolo G8 look
        for m_idx, my in enumerate([-4.6, -2.7, -0.8, 1.1, 3.0, 4.9]):
            bpy.ops.mesh.primitive_cube_add(size=1, location=(x_dir * 1.305, my, 3.24))
            mullion = bpy.context.active_object
            mullion.name = f"Window_Pillar_{side}_{m_idx+1}"
            mullion.scale = (0.035, 0.09, 1.12)
            bpy.ops.object.transform_apply(scale=True)
            mullion.data.materials.append(mat_black)
            attach_to_chassis(mullion)

    # Glossy black G8 front facial surround around windshields
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, -6.99, 2.32))
    front_band = bpy.context.active_object
    front_band.name = "G8_Front_Black_Mask"
    front_band.scale = (2.42, 0.06, 0.42)
    bpy.ops.object.transform_apply(scale=True)
    front_band.data.materials.append(mat_black)
    attach_to_chassis(front_band)

    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 6.82, 4.22))
    spoiler = bpy.context.active_object
    spoiler.name = "G8_Rear_Aero_Spoiler"
    spoiler.scale = (2.42, 0.42, 0.14)
    bpy.ops.object.transform_apply(scale=True)
    spoiler.data.materials.append(mat_lower_sk)
    attach_to_chassis(spoiler)

    # Front chrome G8 V-grille trim bar + Kenyan yellow front/rear number plates
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, -7.01, 0.94))
    grille = bpy.context.active_object
    grille.name = "G8_Front_Chrome_Grille"
    grille.scale = (2.15, 0.06, 0.13)
    bpy.ops.object.transform_apply(scale=True)
    grille.data.materials.append(mat_trim)
    attach_to_chassis(grille)

    for pname, py in [("Kenya_Plate_Front", -7.02), ("Kenya_Plate_Rear", 7.02)]:
        bpy.ops.mesh.primitive_cube_add(size=1, location=(0, py, 0.68))
        plate = bpy.context.active_object
        plate.name = pname
        plate.scale = (0.58, 0.03, 0.16)
        bpy.ops.object.transform_apply(scale=True)
        plate.data.materials.append(mat_plate)
        attach_to_chassis(plate)

    # ==========================================================================
    # 5. FLOORS, LUGGAGE COMPARTMENTS, GLASS & RIGGED DOORS/HATCHES
    # ==========================================================================
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0.0, 0.88))
    luggage_hold = bpy.context.active_object
    luggage_hold.name = "Underfloor_Luggage_Compartment"
    luggage_hold.scale = (2.36, 5.4, 0.52)
    bpy.ops.object.transform_apply(scale=True)
    sol_hold = luggage_hold.modifiers.new(name="Hold_Shell", type='SOLIDIFY')
    sol_hold.thickness = 0.04
    sol_hold.offset = -1.0
    luggage_hold.data.materials.append(mat_bay_in)
    attach_to_chassis(luggage_hold)

    for fname, fz, flen in [("Floor_Lower_Deck", 1.16, 13.4), ("Floor_Upper_Deck", 2.42, 13.0)]:
        bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0.08, fz))
        fl = bpy.context.active_object
        fl.name = fname
        fl.scale = (2.40, flen, 0.08)
        bpy.ops.object.transform_apply(scale=True)
        fl.data.materials.append(mat_interior)
        attach_to_chassis(fl)

    # Tucked cleanly INSIDE lower & upper deck ceilings (no roof clipping!)
    for strip_name, sz, slen in [("Lower_Deck_LED_Strip", 2.32, 8.0), ("Upper_Deck_LED_Strip", 3.92, 11.8)]:
        bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0.2, sz))
        strip = bpy.context.active_object
        strip.name = strip_name
        strip.scale = (0.28, slen, 0.03)
        bpy.ops.object.transform_apply(scale=True)
        strip.data.materials.append(mat_cabin_lt)
        attach_to_chassis(strip)

    # Front Passenger Entry Door (named Coach_PassengerDoor_Pivot for auto-binding in KenyaStreetSim too!)
    bpy.ops.object.empty_add(type='SINGLE_ARROW', location=(1.31, -6.32, 1.45))
    door_hinge = bpy.context.active_object
    door_hinge.name = "Coach_PassengerDoor_Pivot"
    attach_to_chassis(door_hinge)
    bpy.context.view_layer.update()

    bpy.ops.mesh.primitive_cube_add(size=1, location=(1.30, -5.85, 1.45))
    door = bpy.context.active_object
    door.name = "Passenger_Entry_Door"
    door.scale = (0.05, 0.94, 1.84)
    bpy.ops.object.transform_apply(scale=True)
    door.data.materials.append(mat_glass)
    link_obj(door)
    door.parent = door_hinge
    door.matrix_parent_inverse = door_hinge.matrix_world.inverted()

    fcurve_door = door_hinge.driver_add("rotation_euler", 2)
    drv_door = fcurve_door.driver
    drv_door.type = 'SCRIPTED'
    v_door = drv_door.variables.new()
    v_door.name = "open_amt"
    v_door.targets[0].id = ctrl
    v_door.targets[0].data_path = '["Door_Open"]'
    drv_door.expression = "-open_amt * 1.48"

    # Underfloor Luggage Bay Hatches (8 hinged hatches)
    for side, x_dir in [("Left", 1), ("Right", -1)]:
        for idx, by in enumerate(bay_y_positions):
            hinge_x = x_dir * 1.31
            hinge_z = 1.15
            bpy.ops.object.empty_add(type='SINGLE_ARROW', location=(hinge_x, by, hinge_z))
            bay_hinge = bpy.context.active_object
            bay_hinge.name = f"Luggage_Hinge_{side}_{idx+1}"
            attach_to_chassis(bay_hinge)
            bpy.context.view_layer.update()

            bpy.ops.mesh.primitive_cube_add(size=1, location=(hinge_x, by, 0.88))
            hatch = bpy.context.active_object
            hatch.name = f"Luggage_Hatch_{side}_{idx+1}"
            hatch.scale = (0.04, 1.24, 0.54)
            bpy.ops.object.transform_apply(scale=True)
            hatch.data.materials.append(mat_lower_sk)
            link_obj(hatch)
            hatch.parent = bay_hinge
            hatch.matrix_parent_inverse = bay_hinge.matrix_world.inverted()

            fcurve_bay = bay_hinge.driver_add("rotation_euler", 1)
            drv_bay = fcurve_bay.driver
            drv_bay.type = 'SCRIPTED'
            v_bay = drv_bay.variables.new()
            v_bay.name = "bay_amt"
            v_bay.targets[0].id = ctrl
            v_bay.targets[0].data_path = '["Luggage_Bays"]'
            drv_bay.expression = f"{-x_dir} * bay_amt * 1.65"

    # Windshields & Panoramic Side Windows
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, -6.94, 1.56))
    ws_low = bpy.context.active_object
    ws_low.name = "Windshield_Lower"
    ws_low.scale = (2.36, 0.04, 1.04)
    ws_low.rotation_euler = (radians(-6), 0, 0)
    bpy.ops.object.transform_apply(scale=True, rotation=True)
    ws_low.data.materials.append(mat_glass)
    attach_to_chassis(ws_low)

    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, -6.68, 3.22))
    ws_up = bpy.context.active_object
    ws_up.name = "Windshield_Upper"
    ws_up.scale = (2.32, 0.04, 1.32)
    ws_up.rotation_euler = (radians(-15), 0, 0)
    bpy.ops.object.transform_apply(scale=True, rotation=True)
    ws_up.data.materials.append(mat_glass)
    attach_to_chassis(ws_up)

    for side, x_pos in [("Left", 1.27), ("Right", -1.27)]:
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x_pos, 0.20, 3.24))
        win_up = bpy.context.active_object
        win_up.name = f"Windows_Upper_{side}"
        win_up.scale = (0.04, 12.25, 1.10)
        bpy.ops.object.transform_apply(scale=True)
        win_up.data.materials.append(mat_glass)
        attach_to_chassis(win_up)

        bpy.ops.mesh.primitive_cube_add(size=1, location=(x_pos, 0.05, 1.68))
        win_low = bpy.context.active_object
        win_low.name = f"Windows_Lower_{side}"
        win_low.scale = (0.04, 4.74, 0.70)
        bpy.ops.object.transform_apply(scale=True)
        win_low.data.materials.append(mat_glass)
        attach_to_chassis(win_low)

    # ==========================================================================
    # 6. ANIMATED WINDSHIELD WIPERS (4 PIVOTED BLADES)
    # ==========================================================================
    wiper_specs = [
        ("Wiper_Lower_Left",   0.55, -6.99, 1.06, 0.88, radians(-6)),
        ("Wiper_Lower_Right", -0.55, -6.99, 1.06, 0.88, radians(-6)),
        ("Wiper_Upper_Left",   0.55, -6.86, 2.58, 1.00, radians(-15)),
        ("Wiper_Upper_Right", -0.55, -6.86, 2.58, 1.00, radians(-15)),
    ]

    for w_name, wx, wy, wz, w_len, tilt_x in wiper_specs:
        bpy.ops.object.empty_add(type='SINGLE_ARROW', location=(wx, wy, wz), rotation=(tilt_x, 0, 0))
        w_pivot = bpy.context.active_object
        w_pivot.name = f"{w_name}_Pivot"
        attach_to_chassis(w_pivot)
        bpy.context.view_layer.update()

        bpy.ops.mesh.primitive_cube_add(size=1, location=(wx, wy, wz + (w_len * 0.5)), rotation=(tilt_x, 0, 0))
        blade = bpy.context.active_object
        blade.name = w_name
        blade.scale = (0.03, 0.03, w_len)
        bpy.ops.object.transform_apply(scale=True)
        blade.data.materials.append(mat_black)
        link_obj(blade)
        blade.parent = w_pivot
        blade.matrix_parent_inverse = w_pivot.matrix_world.inverted()

        fcurve_w = w_pivot.driver_add("rotation_euler", 1)
        drv_w = fcurve_w.driver
        drv_w.type = 'SCRIPTED'
        v_spd = drv_w.variables.new()
        v_spd.name = "spd"
        v_spd.targets[0].id = ctrl
        v_spd.targets[0].data_path = '["Wipers_Speed"]'
        drv_w.expression = "sin(frame * 0.14 * spd) * 0.65 if spd > 0.05 else 0.0"

    # ==========================================================================
    # 7. DETAILED MARCOPOLO G8 WRAP-AROUND RHD COCKPIT & DASHBOARD
    # ==========================================================================
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, -6.54, 1.38))
    dash_main = bpy.context.active_object
    dash_main.name = "Cockpit_Dashboard_Base"
    dash_main.scale = (2.26, 0.44, 0.38)
    bpy.ops.object.transform_apply(scale=True)
    dash_main.modifiers.new(name="Dash_Bevel", type='BEVEL').width = 0.04
    set_smooth_shading(dash_main)
    dash_main.data.materials.append(mat_dash)
    attach_to_chassis(dash_main)

    # Driver side is -X in Blender (Right-Hand Drive in Unity +Z forward!)
    bpy.ops.mesh.primitive_cube_add(size=1, location=(-0.65, -6.42, 1.64))
    hood = bpy.context.active_object
    hood.name = "Dash_Instrument_Hood"
    hood.scale = (0.62, 0.36, 0.22)
    bpy.ops.object.transform_apply(scale=True)
    hood.modifiers.new(name="Hood_Bevel", type='BEVEL').width = 0.04
    set_smooth_shading(hood)
    hood.data.materials.append(mat_plastic)
    attach_to_chassis(hood)

    bpy.ops.mesh.primitive_cube_add(size=1, location=(-0.65, -6.26, 1.62))
    cluster = bpy.context.active_object
    cluster.name = "Dash_Gauge_Cluster"
    cluster.scale = (0.48, 0.02, 0.16)
    cluster.rotation_euler = (radians(-22), 0, 0)
    bpy.ops.object.transform_apply(scale=True, rotation=True)
    cluster.data.materials.append(mat_screen)
    attach_to_chassis(cluster)

    bpy.ops.mesh.primitive_cube_add(size=1, location=(-0.18, -6.28, 1.44))
    wing = bpy.context.active_object
    wing.name = "Dash_Center_Wing"
    wing.scale = (0.38, 0.52, 0.44)
    wing.rotation_euler = (0, 0, radians(-28))
    bpy.ops.object.transform_apply(scale=True, rotation=True)
    wing.modifiers.new(name="Wing_Bevel", type='BEVEL').width = 0.04
    set_smooth_shading(wing)
    wing.data.materials.append(mat_dash)
    attach_to_chassis(wing)

    bpy.ops.mesh.primitive_cube_add(size=1, location=(-0.21, -6.12, 1.56))
    touchscreen = bpy.context.active_object
    touchscreen.name = "Dash_Infotainment_Screen"
    touchscreen.scale = (0.26, 0.02, 0.18)
    touchscreen.rotation_euler = (radians(-25), 0, radians(-28))
    bpy.ops.object.transform_apply(scale=True, rotation=True)
    touchscreen.data.materials.append(mat_screen)
    attach_to_chassis(touchscreen)

    # Steering Column & Animated Steering Wheel
    bpy.ops.mesh.primitive_cylinder_add(
        vertices=20, radius=0.045, depth=0.38,
        location=(-0.65, -6.24, 1.54), rotation=(radians(55), 0, 0)
    )
    col_shaft = bpy.context.active_object
    col_shaft.name = "Steering_Column"
    col_shaft.data.materials.append(mat_plastic)
    attach_to_chassis(col_shaft)

    bpy.ops.mesh.primitive_torus_add(
        major_radius=0.23, minor_radius=0.024,
        location=(-0.65, -6.08, 1.65), rotation=(radians(35), 0, 0)
    )
    steer = bpy.context.active_object
    steer.name = "Steering_Wheel"
    set_smooth_shading(steer)
    steer.data.materials.append(mat_dash)
    attach_to_chassis(steer)

    # Pedals
    for p_name, px, pw in [("Brake_Pedal", -0.72, 0.10), ("Accelerator_Pedal", -0.56, 0.07)]:
        bpy.ops.mesh.primitive_cube_add(size=1, location=(px, -6.42, 1.24))
        pedal = bpy.context.active_object
        pedal.name = p_name
        pedal.scale = (pw, 0.02, 0.16)
        pedal.rotation_euler = (radians(-35), 0, 0)
        bpy.ops.object.transform_apply(scale=True, rotation=True)
        pedal.data.materials.append(mat_trim)
        attach_to_chassis(pedal)

    # ==========================================================================
    # 8. PASSENGER SEATS (64 SEATS + DRIVER SEAT)
    # ==========================================================================
    def build_seat(name, x, y, z):
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, z + 0.22))
        base = bpy.context.active_object
        base.name = name
        base.scale = (0.46, 0.46, 0.12)
        bpy.ops.object.transform_apply(scale=True)
        base.data.materials.append(mat_seat)

        bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y + 0.20, z + 0.62))
        back = bpy.context.active_object
        back.scale = (0.46, 0.12, 0.72)
        back.rotation_euler = (radians(12), 0, 0)
        bpy.ops.object.transform_apply(scale=True, rotation=True)
        back.data.materials.append(mat_seat)

        bpy.ops.object.select_all(action='DESELECT')
        base.select_set(True)
        back.select_set(True)
        bpy.context.view_layer.objects.active = base
        bpy.ops.object.join()
        attach_to_chassis(base)

    build_seat("Driver_Seat", -0.65, -5.85, 1.20)

    for row in range(13):
        y_pos = -5.6 + (row * 0.92)
        for col_idx, sx in enumerate([-0.88, -0.36, 0.36, 0.88]):
            build_seat(f"Upper_Seat_R{row+1}_S{col_idx+1}", sx, y_pos, 2.47)

    for row in range(4):
        y_pos = -1.8 + (row * 1.05)
        for col_idx, sx in enumerate([-0.85, 0.38, 0.88]):
            build_seat(f"Lower_Seat_R{row+1}_S{col_idx+1}", sx, y_pos, 1.20)

    # ==========================================================================
    # 9. EXTERIOR G8 MIRRORS & ALL FUNCTIONAL LIGHTS (HEAD/TAIL/BLINKERS)
    # ==========================================================================
    for side, x_dir in [("Left", 1), ("Right", -1)]:
        # Signature G8 swooping upper mirror arm + mirror housing
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x_dir * 1.38, -6.92, 2.56))
        arm = bpy.context.active_object
        arm.name = f"G8_Mirror_Arm_{side}"
        arm.scale = (0.38, 0.12, 0.10)
        bpy.ops.object.transform_apply(scale=True)
        arm.data.materials.append(mat_body)
        attach_to_chassis(arm)

        bpy.ops.mesh.primitive_cube_add(size=1, location=(x_dir * 1.54, -6.96, 2.26))
        mirror = bpy.context.active_object
        mirror.name = f"G8_Mirror_{side}"
        mirror.scale = (0.16, 0.20, 0.52)
        bpy.ops.object.transform_apply(scale=True)
        mirror.data.materials.append(mat_body)
        attach_to_chassis(mirror)

        # Front LED Headlights (named HeadL_* for KenyaStreetSim auto-binding too!)
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x_dir * 0.90, -7.01, 0.88))
        hl = bpy.context.active_object
        hl.name = f"HeadL_{side}"
        hl.scale = (0.52, 0.08, 0.18)
        bpy.ops.object.transform_apply(scale=True)
        hl.data.materials.append(mat_headlight)
        attach_to_chassis(hl)

        # Front Turn Signal Indicators (IndF_-1 = Left in Unity, IndF_1 = Right in Unity)
        unity_side = -1 if side == "Left" else 1
        ind_mat = mat_ind_L if side == "Left" else mat_ind_R
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x_dir * 1.22, -6.98, 0.92))
        ind_f = bpy.context.active_object
        ind_f.name = f"IndF_{unity_side}"
        ind_f.scale = (0.16, 0.10, 0.12)
        bpy.ops.object.transform_apply(scale=True)
        ind_f.data.materials.append(ind_mat)
        attach_to_chassis(ind_f)

        # Rear Taillights & Brake Lights
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x_dir * 1.02, 7.01, 1.12))
        tl = bpy.context.active_object
        tl.name = f"Tail_{side}"
        tl.scale = (0.34, 0.08, 0.36)
        bpy.ops.object.transform_apply(scale=True)
        tl.data.materials.append(mat_taillight)
        attach_to_chassis(tl)

        # Rear Turn Signal Indicators
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x_dir * 1.02, 7.01, 0.82))
        ind_r = bpy.context.active_object
        ind_r.name = f"IndR_{unity_side}"
        ind_r.scale = (0.30, 0.08, 0.14)
        bpy.ops.object.transform_apply(scale=True)
        ind_r.data.materials.append(ind_mat)
        attach_to_chassis(ind_r)

    # Rear Upper Center Brake Light Bar
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0.0, 7.01, 4.02))
    top_brake = bpy.context.active_object
    top_brake.name = "RearTopBrake"
    top_brake.scale = (0.95, 0.06, 0.08)
    bpy.ops.object.transform_apply(scale=True)
    top_brake.data.materials.append(mat_taillight)
    attach_to_chassis(top_brake)

    # ==========================================================================
    # 10. RIGGED 8x2 WHEELS WITH AUTOMATED ROLLING & TWIN-AXLE STEERING DRIVERS
    # ==========================================================================
    for name, wx, wy, is_steerable in wheel_specs:
        bpy.ops.object.empty_add(type='SINGLE_ARROW', location=(wx, wy, WHEEL_RADIUS))
        steer_pivot = bpy.context.active_object
        steer_pivot.name = f"{name}_Steer_Pivot"
        attach_to_chassis(steer_pivot)
        bpy.context.view_layer.update()

        bpy.ops.mesh.primitive_cylinder_add(
            vertices=32, radius=WHEEL_RADIUS, depth=0.32,
            location=(wx, wy, WHEEL_RADIUS), rotation=(0, radians(90), 0)
        )
        tire = bpy.context.active_object
        tire.name = name
        set_smooth_shading(tire)
        tire.data.materials.append(mat_tire)

        bpy.ops.mesh.primitive_cylinder_add(
            vertices=24, radius=0.30, depth=0.34,
            location=(wx, wy, WHEEL_RADIUS), rotation=(0, radians(90), 0)
        )
        rim = bpy.context.active_object
        rim.name = f"{name}_Rim"
        set_smooth_shading(rim)
        rim.data.materials.append(mat_rim)

        bpy.ops.object.select_all(action='DESELECT')
        tire.select_set(True)
        rim.select_set(True)
        bpy.context.view_layer.objects.active = tire
        bpy.ops.object.join()

        link_obj(tire)
        tire.parent = steer_pivot
        tire.matrix_parent_inverse = steer_pivot.matrix_world.inverted()

        # Driver 1: Automatic Wheel Spin based on Drive_Controller Y movement
        fcurve_spin = tire.driver_add("rotation_euler", 0)
        drv_spin = fcurve_spin.driver
        drv_spin.type = 'SCRIPTED'
        var_y = drv_spin.variables.new()
        var_y.name = "dist_y"
        var_y.targets[0].id = drive_ctrl
        var_y.targets[0].data_path = "location.y"
        drv_spin.expression = f"dist_y / {WHEEL_RADIUS}"

        # Driver 2: Twin Front Axle Steering linked to Drive_Controller Z rotation
        if is_steerable:
            steer_ratio = 0.65 if wy < -4.0 else 0.35
            fcurve_steer = steer_pivot.driver_add("rotation_euler", 2)
            drv_steer = fcurve_steer.driver
            drv_steer.type = 'SCRIPTED'
            var_z = drv_steer.variables.new()
            var_z.name = "steer_z"
            var_z.targets[0].id = drive_ctrl
            var_z.targets[0].data_path = "rotation_euler.z"
            drv_steer.expression = f"max(-0.55, min(0.55, steer_z * {steer_ratio}))"

    # ==========================================================================
    # 11. EXPORT CLEAN UNITY-READY GLB + FBX (BEFORE ADDING SHOWROOM FLOOR/LIGHTS)
    # ==========================================================================
    def select_hierarchy(root_obj):
        bpy.ops.object.select_all(action='DESELECT')
        def walk(o):
            o.select_set(True)
            for ch in o.children:
                walk(ch)
        walk(root_obj)
        bpy.context.view_layer.objects.active = root_obj

    bpy.context.view_layer.update()
    select_hierarchy(drive_ctrl)

    glb_path = os.path.join(OWNED_FLEET_DIR, "Marcopolo_G8_1800_DD.glb")
    bpy.ops.export_scene.gltf(
        filepath=glb_path,
        export_format='GLB',
        use_selection=True,
        export_yup=True,
        export_apply=True,
        export_materials='EXPORT',
    )
    print(f"EXPORTED GLB: {glb_path} ({os.path.getsize(glb_path) // 1024} KB)")

    fbx_path = os.path.join(OWNED_FLEET_DIR, "Marcopolo_G8_1800_DD.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='Y',
        axis_up='Z',
        use_mesh_modifiers=True,
        path_mode='COPY',
        embed_textures=True,
    )
    print(f"EXPORTED FBX: {fbx_path} ({os.path.getsize(fbx_path) // 1024} KB)")

    # ==========================================================================
    # 12. SHOWROOM FLOOR, STUDIO LIGHTING, CAMERA & SAVE .BLEND
    # ==========================================================================
    bpy.ops.mesh.primitive_plane_add(size=48.0, location=(0, 0, 0))
    floor = bpy.context.active_object
    floor.name = "Showroom_Tarmac"
    floor.data.materials.append(create_mat("Showroom_Floor", (0.14, 0.15, 0.18, 1.0), metallic=0.05, roughness=0.38))

    world = bpy.data.worlds.get("World") or bpy.data.worlds.new("World")
    bpy.context.scene.world = world
    if world.use_nodes:
        bg = world.node_tree.nodes.get("Background")
        if bg:
            bg.inputs[0].default_value = (0.62, 0.76, 0.94, 1.0)
            bg.inputs[1].default_value = 0.90

    sun_data = bpy.data.lights.new("Studio_Sun", type='SUN')
    sun_data.energy = 3.5
    sun_obj = bpy.data.objects.new("Studio_Sun", sun_data)
    sun_obj.rotation_euler = Euler((radians(48), radians(15), radians(-35)), 'XYZ')
    bpy.context.scene.collection.objects.link(sun_obj)

    cam_data = bpy.data.cameras.new("Bus_Showroom_Cam")
    cam_data.lens = 42.0
    cam_obj = bpy.data.objects.new("Bus_Showroom_Cam", cam_data)
    cam_obj.location = Vector((11.5, -13.5, 4.4))
    direction = Vector((0.0, -0.5, 1.9)) - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.collection.objects.link(cam_obj)
    bpy.context.scene.camera = cam_obj

    # Pre-load this script in Blender's Text Editor and set Material Preview
    script_disk = os.path.abspath(__file__)
    loaded_txt = bpy.data.texts.get(os.path.basename(script_disk)) or bpy.data.texts.load(script_disk)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == 'VIEW_3D':
                for space in area.spaces:
                    if space.type == 'VIEW_3D':
                        space.shading.type = 'MATERIAL'
                        space.region_3d.view_perspective = 'CAMERA'
            elif area.type == 'TEXT_EDITOR' and loaded_txt is not None:
                for space in area.spaces:
                    if space.type == 'TEXT_EDITOR':
                        space.text = loaded_txt
                        space.show_line_numbers = True
                        space.show_syntax_highlight = True

    blend_path = os.path.join(STUDIO_DIR, "Marcopolo_G8_1800_DD.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f"SAVED BLEND: {blend_path}")

    # Optional preview render if a .png path was passed as last CLI arg
    if bpy.app.background and len(sys.argv) > 1 and sys.argv[-1].lower().endswith(".png"):
        scene = bpy.context.scene
        scene.render.engine = 'BLENDER_EEVEE'
        scene.render.resolution_x = 1280
        scene.render.resolution_y = 720
        scene.render.filepath = sys.argv[-1]
        scene.render.image_settings.file_format = 'PNG'
        bpy.ops.render.render(write_still=True)
        print(f"RENDERED PREVIEW: {sys.argv[-1]}")

    print("Complete Marcopolo Paradiso G8 1800 DD generated, rigged, exported (.glb + .fbx + .blend)!")


if __name__ == "__main__":
    build_marcopolo_g8_dd()

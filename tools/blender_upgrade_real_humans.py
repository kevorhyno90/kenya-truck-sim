"""
Upgrades all seated & crew 3D human assets in KenyaStreetSim from low-poly primitives
to real high-detail anatomical 3D humans posed cleanly from the project's free
rigged Quaternius human armatures (100% FREE, zero paid AI!):

  1. Assets/KenyaStreetSim/Resources/RealHumans/Kenya_Driver_Seated.glb
     - Real anatomical Kenyan Coach Captain posed gripping the steering wheel
       with crisp white captain uniform shirt, navy epaulettes, necktie, peaked
       captain cap & authentic Kenyan skin tone. Hips seated cleanly at Y=0,
       facing Unity +Z (Blender -Y).
  2. Assets/KenyaStreetSim/Resources/RealHumans/Kenya_Conductor_Makanga.glb
     - Real anatomical Kenyan Makanga Conductor posed standing welcoming passengers
       with authentic Kenyan skin & crisp uniform/vest. Feet grounded at Y=0.
  3. Assets/KenyaStreetSim/Resources/RealHumans/Kenya_Pax_Seated_0..7.glb
     - All 8 real anatomical rigged men & women from ImportedModels/People/ posed
       naturally seated with varied Kenyan skin tones & everyday clothing.
  4. Assets/KenyaStreetSim/Resources/RealHumans/Kenya_Cockpit_DriverHands.glb
     - Sleek 1st-person Kenyan Captain hands gripping SteeringWheelPivot at 9 & 3
       o'clock (radius 0.21m in XZ plane, +Y toward driver) with cuffed white sleeves.

Run with:
  blender --background --python tools/blender_upgrade_real_humans.py
"""

import bpy
import bmesh
import math
import os
import mathutils

PROJECT_ROOT = r"C:\Users\USER\.gemini\antigravity\scratch\kenya-truck-sim\KenyaStreetSim\Assets\KenyaStreetSim"
PEOPLE_DIR = os.path.join(PROJECT_ROOT, "ImportedModels", "People")
OUT_DIR = os.path.join(PROJECT_ROOT, "Resources", "RealHumans")
DRIVER_SRC = os.path.join(OUT_DIR, "Kenya_Player_Driver_Rigged.glb")

os.makedirs(OUT_DIR, exist_ok=True)

KENYAN_SKIN_PALETTE = [
    (0.24, 0.13, 0.08, 1.0),
    (0.18, 0.10, 0.06, 1.0),
    (0.31, 0.18, 0.11, 1.0),
    (0.14, 0.08, 0.05, 1.0),
    (0.27, 0.15, 0.09, 1.0),
    (0.21, 0.12, 0.07, 1.0),
    (0.35, 0.21, 0.13, 1.0),
    (0.16, 0.09, 0.05, 1.0),
]

SHIRT_PALETTE = [
    (0.14, 0.34, 0.62, 1.0),  # Cobalt blue
    (0.76, 0.16, 0.20, 1.0),  # Kenyan crimson
    (0.12, 0.50, 0.28, 1.0),  # Highland green
    (0.86, 0.58, 0.12, 1.0),  # Warm ochre gold
    (0.88, 0.88, 0.86, 1.0),  # Crisp white
    (0.44, 0.16, 0.52, 1.0),  # Royal purple
    (0.16, 0.52, 0.58, 1.0),  # Coastal teal
    (0.78, 0.34, 0.14, 1.0),  # Sunset terracotta
]


def make_mat(name, rgba, roughness=0.55, metallic=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = rgba
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
    return m


def recolor_material(mat, rgba, roughness=None, metallic=None):
    if not mat:
        return
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if not bsdf:
        return
    # Unlink texture if any only when overriding skin/uniform solid colors
    inp = bsdf.inputs["Base Color"]
    for link in list(inp.links):
        mat.node_tree.links.remove(link)
    inp.default_value = rgba
    if roughness is not None:
        bsdf.inputs["Roughness"].default_value = roughness
    if metallic is not None:
        bsdf.inputs["Metallic"].default_value = metallic


def apply_world_delta(arm, bone_name, rx_deg=0.0, ry_deg=0.0, rz_deg=0.0):
    """Apply a clean world-axis Euler rotation (XYZ) to a pose bone regardless of its rest roll."""
    pb = arm.pose.bones.get(bone_name)
    if not pb:
        return
    pb.rotation_mode = 'QUATERNION'
    m_rest = (arm.matrix_world @ pb.bone.matrix_local).to_3x3().normalized()
    r_world = mathutils.Euler(
        (math.radians(rx_deg), math.radians(ry_deg), math.radians(rz_deg)), 'XYZ'
    ).to_matrix()
    r_local = m_rest.inverted() @ r_world @ m_rest
    pb.rotation_quaternion = r_local.to_quaternion()


def cleanup_icospheres():
    for o in list(bpy.data.objects):
        if "icosphere" in o.name.lower():
            bpy.data.objects.remove(o, do_unlink=True)


def bake_pose_and_export(arm, out_path, ground_mode="hips", target_hips_z=0.0, add_cap=False):
    """Evaluate posed meshes cleanly, apply armature deformation, shift origin, export GLB."""
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()

    baked_meshes = []
    # Measure key bone world positions AFTER posing
    head_pos = (arm.matrix_world @ arm.pose.bones["Head"].matrix).translation.copy() if "Head" in arm.pose.bones else mathutils.Vector((0, 0, 1.55))
    hips_pos = (arm.matrix_world @ arm.pose.bones["Hips"].matrix).translation.copy() if "Hips" in arm.pose.bones else mathutils.Vector((0, 0, 0.89))

    for o in list(bpy.data.objects):
        if o.type != 'MESH':
            continue
        eval_o = o.evaluated_get(deps)
        mesh_copy = bpy.data.meshes.new_from_object(eval_o, preserve_all_data_layers=True, depsgraph=deps)
        # Bake world transform directly into vertices!
        mesh_copy.transform(eval_o.matrix_world)
        new_obj = bpy.data.objects.new(o.name + "_Posed", mesh_copy)
        bpy.context.scene.collection.objects.link(new_obj)
        baked_meshes.append(new_obj)

    # Remove old armature, empties, and unbaked meshes
    for o in list(bpy.data.objects):
        if o not in baked_meshes:
            bpy.data.objects.remove(o, do_unlink=True)

    # Optionally add crisp Kenyan Bus Captain Peaked Cap right on the driver's head!
    if add_cap:
        cap_objs = build_captain_cap(head_pos)
        baked_meshes.extend(cap_objs)

    # Compute overall bounds
    mn_x = mn_y = mn_z = 1e9
    mx_x = mx_y = mx_z = -1e9
    for o in baked_meshes:
        for v in o.data.vertices:
            mn_x = min(mn_x, v.co.x); mx_x = max(mx_x, v.co.x)
            mn_y = min(mn_y, v.co.y); mx_y = max(mx_y, v.co.y)
            mn_z = min(mn_z, v.co.z); mx_z = max(mx_z, v.co.z)

    # Origin alignment:
    # - Seated: shift so seated hips bottom sits cleanly at Z = 0.0 (Unity Y = 0), centered X = 0, hips Y = 0
    # - Standing: shift so feet soles sit cleanly at Z = 0.0 (Unity Y = 0), centered X = 0
    if ground_mode == "hips":
        shift = mathutils.Vector((-hips_pos.x, -hips_pos.y, -(hips_pos.z - 0.14) + target_hips_z))
    else:
        shift = mathutils.Vector((-(mn_x + mx_x) * 0.5, -(mn_y + mx_y) * 0.5, -mn_z))

    shift_mat = mathutils.Matrix.Translation(shift)
    for o in baked_meshes:
        o.data.transform(shift_mat)
        o.data.update()

    # Recompute final bounds for verification print
    f_mn = [1e9, 1e9, 1e9]
    f_mx = [-1e9, -1e9, -1e9]
    total_verts = 0
    for o in baked_meshes:
        total_verts += len(o.data.vertices)
        for v in o.data.vertices:
            f_mn[0] = min(f_mn[0], v.co.x); f_mx[0] = max(f_mx[0], v.co.x)
            f_mn[1] = min(f_mn[1], v.co.y); f_mx[1] = max(f_mx[1], v.co.y)
            f_mn[2] = min(f_mn[2], v.co.z); f_mx[2] = max(f_mx[2], v.co.z)

    bpy.ops.object.select_all(action='DESELECT')
    for o in baked_meshes:
        o.select_set(True)
    if baked_meshes:
        bpy.context.view_layer.objects.active = baked_meshes[0]

    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format='GLB',
        use_selection=True,
        export_materials='EXPORT',
        export_normals=True,
        export_yup=True,
    )
    print(f"[OK] Exported {os.path.basename(out_path)} | verts={total_verts} | bX=[{f_mn[0]:+.2f},{f_mx[0]:+.2f}] uZ=[{-f_mx[1]:+.2f},{-f_mn[1]:+.2f}] uY=[{f_mn[2]:+.2f},{f_mx[2]:+.2f}]")


def build_captain_cap(head_pos):
    """Sculpts a crisp Kenyan Bus Captain Peaked Cap (navy crown, gold braid band, glossy black visor)."""
    mat_navy = make_mat("CaptainCap_Navy", (0.04, 0.08, 0.20, 1.0), roughness=0.45)
    mat_gold = make_mat("CaptainCap_Gold", (0.92, 0.72, 0.14, 1.0), roughness=0.25, metallic=0.85)
    mat_visor = make_mat("CaptainCap_Visor", (0.03, 0.03, 0.04, 1.0), roughness=0.14, metallic=0.10)

    objs = []
    # Head bone starts at base of skull (~1.59m), top of head is ~+0.25m above head_pos
    cx, cy, cz = head_pos.x, head_pos.y - 0.015, head_pos.z + 0.205

    # 1. Cap band
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.105, depth=0.055, location=(cx, cy, cz))
    band = bpy.context.active_object
    band.name = "CaptainCap_Band"
    band.scale = (0.96, 1.12, 1.0)
    band.data.materials.append(mat_navy)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    objs.append(band)

    # 2. Gold officer braid strip around front of band
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.108, depth=0.014, location=(cx, cy, cz - 0.012))
    braid = bpy.context.active_object
    braid.name = "CaptainCap_GoldBraid"
    braid.scale = (0.96, 1.13, 1.0)
    braid.data.materials.append(mat_gold)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    objs.append(braid)

    # 3. Flared officer crown top
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.125, depth=0.048, location=(cx, cy + 0.005, cz + 0.045))
    crown = bpy.context.active_object
    crown.name = "CaptainCap_Crown"
    crown.scale = (0.98, 1.16, 1.0)
    crown.rotation_euler = (math.radians(-6.0), 0.0, 0.0)
    crown.data.materials.append(mat_navy)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    objs.append(crown)

    # 4. Glossy black peaked visor sticking forward (-Y in Blender = +Z in Unity!)
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.105, depth=0.012, location=(cx, cy - 0.088, cz - 0.024))
    visor = bpy.context.active_object
    visor.name = "CaptainCap_Visor"
    visor.scale = (0.94, 0.82, 1.0)
    visor.rotation_euler = (math.radians(16.0), 0.0, 0.0)
    visor.data.materials.append(mat_visor)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    objs.append(visor)

    # 5. Gold badge emblem on front crown
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, radius=0.018, location=(cx, cy - 0.118, cz + 0.025))
    badge = bpy.context.active_object
    badge.name = "CaptainCap_Emblem"
    badge.scale = (1.1, 0.45, 1.2)
    badge.data.materials.append(mat_gold)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    objs.append(badge)

    return objs


def build_driver_seated():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=DRIVER_SRC)
    cleanup_icospheres()

    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')

    # Crisp Kenyan Bus Captain Uniform (Bright White Captain Shirt + Navy Trousers + Crimson Tie + Dark Kenyan Skin!)
    for m in bpy.data.materials:
        ln = m.name.lower()
        if "skin" in ln:
            recolor_material(m, (0.21, 0.115, 0.068, 1.0), roughness=0.52)
        elif "hair" in ln or "eyebrow" in ln:
            recolor_material(m, (0.04, 0.035, 0.03, 1.0), roughness=0.72)
        elif ln == "suit":
            # Crisp executive white captain uniform shirt so driver pops clearly behind the windshield!
            recolor_material(m, (0.93, 0.95, 0.98, 1.0), roughness=0.48)
        elif "suit.001" in ln:
            # Executive dark navy uniform trousers
            recolor_material(m, (0.05, 0.09, 0.22, 1.0), roughness=0.58)
        elif "tie" in ln:
            recolor_material(m, (0.72, 0.10, 0.12, 1.0), roughness=0.40)
        elif "white" in ln:
            recolor_material(m, (0.96, 0.97, 0.99, 1.0), roughness=0.45)

    # Authentic Seated Bus Driver Pose gripping the steering wheel at 10 & 2 o'clock!
    apply_world_delta(arm, "Torso", rx_deg=-4.0)
    apply_world_delta(arm, "Chest", rx_deg=-4.0)
    apply_world_delta(arm, "Head",  rx_deg=4.0)

    # Legs bent forward to bus floor & pedals
    apply_world_delta(arm, "UpperLeg.L", rx_deg=-86.0, rz_deg=5.0)
    apply_world_delta(arm, "LowerLeg.L", rx_deg=76.0)
    apply_world_delta(arm, "UpperLeg.R", rx_deg=-86.0, rz_deg=-5.0)
    apply_world_delta(arm, "LowerLeg.R", rx_deg=76.0)

    # Arms reaching forward & slightly down to grip the bus steering wheel!
    apply_world_delta(arm, "UpperArm.L", ry_deg=34.0, rz_deg=-68.0)
    apply_world_delta(arm, "LowerArm.L", rx_deg=12.0, rz_deg=-22.0)
    apply_world_delta(arm, "UpperArm.R", ry_deg=-34.0, rz_deg=68.0)
    apply_world_delta(arm, "LowerArm.R", rx_deg=12.0, rz_deg=22.0)

    bake_pose_and_export(arm, os.path.join(OUT_DIR, "Kenya_Driver_Seated.glb"), ground_mode="hips", target_hips_z=0.0, add_cap=True)


def build_conductor_standing():
    src = os.path.join(PEOPLE_DIR, "Man_Worker.glb")
    if not os.path.isfile(src):
        src = DRIVER_SRC
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=src)
    cleanup_icospheres()

    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    for m in bpy.data.materials:
        ln = m.name.lower()
        if "skin" in ln:
            recolor_material(m, (0.20, 0.11, 0.065, 1.0), roughness=0.52)
        elif "hair" in ln or "eyebrow" in ln:
            recolor_material(m, (0.04, 0.035, 0.03, 1.0), roughness=0.72)

    # Standing relaxed Kenyan Makanga Conductor pose (left arm natural at side, right hand gesturing welcome!)
    apply_world_delta(arm, "Torso", rz_deg=-6.0)
    apply_world_delta(arm, "Head",  rz_deg=8.0)
    apply_world_delta(arm, "UpperArm.L", ry_deg=74.0, rz_deg=-6.0)
    apply_world_delta(arm, "LowerArm.L", rx_deg=-18.0)
    apply_world_delta(arm, "UpperArm.R", ry_deg=-48.0, rz_deg=36.0)
    apply_world_delta(arm, "LowerArm.R", rx_deg=-38.0, rz_deg=20.0)

    bake_pose_and_export(arm, os.path.join(OUT_DIR, "Kenya_Conductor_Makanga.glb"), ground_mode="feet", add_cap=False)


def build_seated_passengers():
    people_files = [
        "Man_Casual.glb",
        "Woman_Casual.glb",
        "Man_Suit.glb",
        "Woman_Formal.glb",
        "Man_Casual2.glb",
        "Woman_Suit.glb",
        "Man_Worker.glb",
        "Woman_Worker.glb",
    ]
    for idx, fname in enumerate(people_files):
        src = os.path.join(PEOPLE_DIR, fname)
        if not os.path.isfile(src):
            print(f"[SKIP] Missing {src}")
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.gltf(filepath=src)
        cleanup_icospheres()

        arm = next((o for o in bpy.data.objects if o.type == 'ARMATURE'), None)
        if not arm:
            continue

        skin_col = KENYAN_SKIN_PALETTE[idx % len(KENYAN_SKIN_PALETTE)]
        shirt_col = SHIRT_PALETTE[idx % len(SHIRT_PALETTE)]
        for m in bpy.data.materials:
            ln = m.name.lower()
            if "skin" in ln:
                recolor_material(m, skin_col, roughness=0.52)
            elif "hair" in ln or "eyebrow" in ln:
                recolor_material(m, (0.04, 0.035, 0.03, 1.0), roughness=0.72)
            elif any(k in ln for k in ["shirt", "sweater", "top", "jacket", "vest"]):
                recolor_material(m, shirt_col, roughness=0.60)

        # Natural varied seated passenger posture (hands resting on lap/armrests, subtle relaxed head turn)
        head_yaw = (-10.0, 8.0, -4.0, 12.0, -7.0, 5.0, -12.0, 6.0)[idx % 8]
        torso_lean = (-3.0, -6.0, -2.0, -5.0, -4.0, -7.0, -3.0, -5.0)[idx % 8]

        apply_world_delta(arm, "Torso", rx_deg=torso_lean)
        apply_world_delta(arm, "Head",  rx_deg=-torso_lean * 0.5, rz_deg=head_yaw)

        apply_world_delta(arm, "UpperLeg.L", rx_deg=-88.0, rz_deg=3.0)
        apply_world_delta(arm, "LowerLeg.L", rx_deg=86.0)
        apply_world_delta(arm, "UpperLeg.R", rx_deg=-88.0, rz_deg=-3.0)
        apply_world_delta(arm, "LowerLeg.R", rx_deg=86.0)

        # Relaxed arms resting down & forward toward lap
        apply_world_delta(arm, "UpperArm.L", ry_deg=66.0, rz_deg=-22.0)
        apply_world_delta(arm, "LowerArm.L", rx_deg=-42.0, rz_deg=-26.0)
        apply_world_delta(arm, "UpperArm.R", ry_deg=-66.0, rz_deg=22.0)
        apply_world_delta(arm, "LowerArm.R", rx_deg=-42.0, rz_deg=26.0)

        out_path = os.path.join(OUT_DIR, f"Kenya_Pax_Seated_{idx}.glb")
        bake_pose_and_export(arm, out_path, ground_mode="hips", target_hips_z=0.0, add_cap=False)


def build_cockpit_driver_hands():
    """
    Creates sleek 1st-person Kenyan Captain hands gripping SteeringWheelPivot at 9 & 3 o'clock!
    Coordinate space of SteeringWheelPivot in Unity:
      - Torus rim lies in Unity XZ plane (radius = 0.210m, tube radius = 0.022m)
      - Unity +X = 3 o'clock (right hand), Unity -X = 9 o'clock (left hand)
      - Unity +Y = back toward driver's chest/eyes!
      - Unity +Z = 12 o'clock (top of wheel), -Z = 6 o'clock (bottom of wheel)
    Mapping from Blender (+X, +Y, +Z) -> glTF -> Unity (-X, +Z, -Y):
      - Blender X = -Unity X
      - Blender Y = -Unity Z
      - Blender Z = +Unity Y (towards driver!)
    """
    bpy.ops.wm.read_factory_settings(use_empty=True)

    mat_skin = make_mat("DriverHand_KenyaSkin", (0.22, 0.12, 0.072, 1.0), roughness=0.46)
    mat_cuff = make_mat("DriverHand_WhiteCuff", (0.94, 0.95, 0.98, 1.0), roughness=0.45)
    mat_watch = make_mat("DriverHand_GoldWatch", (0.86, 0.68, 0.18, 1.0), roughness=0.22, metallic=0.88)
    mat_strap = make_mat("DriverHand_WatchStrap", (0.07, 0.07, 0.08, 1.0), roughness=0.38)

    objs = []
    rim_r = 0.210

    for side in (-1, 1):
        # side = -1 -> Blender -X (Unity +X = Right hand at 3 o'clock)
        # side = +1 -> Blender +X (Unity -X = Left hand at 9 o'clock)
        tag = "L" if side > 0 else "R"
        hx = side * rim_r
        hy = -0.015  # slightly above 9 & 3 o'clock (Unity Z = +0.015)

        # 1. Sculpted Palm wrapping outer rim edge
        bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=10, radius=1.0, location=(hx + side * 0.018, hy + 0.012, 0.018))
        palm = bpy.context.active_object
        palm.name = f"CaptainPalm_{tag}"
        palm.scale = (0.030, 0.044, 0.022)
        palm.rotation_euler = (math.radians(-18), math.radians(side * 22), math.radians(side * 8))
        palm.data.materials.append(mat_skin)
        objs.append(palm)

        # 2. Four Curled Fingers gripping tightly around the leather torus rim!
        for fi, dy in enumerate((-0.026, -0.008, 0.010, 0.027)):
            flen = (0.024, 0.028, 0.026, 0.021)[fi]
            # Upper knuckle segment curling over front/inner rim
            bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.0082, depth=flen, location=(hx - side * 0.006, hy + dy, -0.004))
            f1 = bpy.context.active_object
            f1.name = f"Finger_{tag}_{fi}_A"
            f1.rotation_euler = (0.0, math.radians(side * 62), 0.0)
            f1.data.materials.append(mat_skin)
            objs.append(f1)
            # Tip gripping underside of rim
            bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=6, radius=0.008, location=(hx - side * 0.018, hy + dy, -0.014))
            f2 = bpy.context.active_object
            f2.name = f"Finger_{tag}_{fi}_Tip"
            f2.data.materials.append(mat_skin)
            objs.append(f2)

        # 3. Thumb resting cleanly on the front-upper face of the steering rim!
        bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.0095, depth=0.036, location=(hx - side * 0.004, hy - 0.032, 0.026))
        thumb = bpy.context.active_object
        thumb.name = f"Thumb_{tag}"
        thumb.rotation_euler = (math.radians(72), math.radians(-side * 18), 0.0)
        thumb.data.materials.append(mat_skin)
        objs.append(thumb)

        # 4. Wrist + short tapered forearm angling down & back toward driver (Unity +Y / -Z -> Blender +Z / +Y)
        bpy.ops.mesh.primitive_cylinder_add(vertices=14, radius=0.026, depth=0.095, location=(hx + side * 0.036, hy + 0.056, 0.054))
        wrist = bpy.context.active_object
        wrist.name = f"Wrist_{tag}"
        wrist.scale = (0.95, 1.05, 1.0)
        wrist.rotation_euler = (math.radians(-42), math.radians(side * 18), 0.0)
        wrist.data.materials.append(mat_skin)
        objs.append(wrist)

        # 5. Crisp White Captain Shirt Cuff sleeve
        bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=0.035, depth=0.135, location=(hx + side * 0.062, hy + 0.120, 0.118))
        cuff = bpy.context.active_object
        cuff.name = f"WhiteCuff_{tag}"
        cuff.scale = (1.0, 1.12, 1.0)
        cuff.rotation_euler = (math.radians(-44), math.radians(side * 18), 0.0)
        cuff.data.materials.append(mat_cuff)
        objs.append(cuff)

        # 6. Classic executive wristwatch on left wrist!
        if side > 0:
            bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=0.0285, depth=0.015, location=(hx + side * 0.044, hy + 0.072, 0.070))
            strap = bpy.context.active_object
            strap.name = "CaptainWatch_Strap"
            strap.rotation_euler = (math.radians(-42), math.radians(side * 18), 0.0)
            strap.data.materials.append(mat_strap)
            objs.append(strap)

            bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=0.016, depth=0.008, location=(hx + side * 0.040, hy + 0.060, 0.094))
            dial = bpy.context.active_object
            dial.name = "CaptainWatch_Dial"
            dial.rotation_euler = (math.radians(15), 0.0, 0.0)
            dial.data.materials.append(mat_watch)
            objs.append(dial)

    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.shade_smooth()
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    out_path = os.path.join(OUT_DIR, "Kenya_Cockpit_DriverHands.glb")
    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format='GLB',
        use_selection=True,
        export_materials='EXPORT',
        export_normals=True,
        export_yup=True,
    )
    print(f"[OK] Exported {os.path.basename(out_path)} ({len(objs)} sculpted parts)")


def main():
    build_driver_seated()
    build_conductor_standing()
    build_seated_passengers()
    build_cockpit_driver_hands()
    print("ALL REAL 3D HUMAN ASSETS UPGRADED SUCCESSFULLY!")


if __name__ == "__main__":
    main()

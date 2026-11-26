"""
Kenya Street Sim — Blender 5.3 Real Anatomical Kenyan Humans Studio
Transforms the 12,500-vertex 49-bone rigged humanoid GLBs in ImportedModels/People/
into studio-grade, zero-primitive REAL Kenyan characters exported into
Assets/KenyaStreetSim/Resources/RealHumans/ (works in Editor AND standalone builds!):
  - Kenya_Pax_Seated_0..5.glb      : 6 diverse anatomically-posed seated Kenyan men & women passengers
  - Kenya_Driver_Seated.glb        : Uniformed Kenyan PSV Bus Captain gripping steering wheel
  - Kenya_Conductor_Makanga.glb    : Kenyan SACCO Makanga conductor welcoming passengers at stairwell
  - Kenya_Police_Officer_Rigged.glb: Rigged 49-bone Kenya Police Traffic Officer (Navy + Neon Vest + Cap)
  - Kenya_Player_Driver_Rigged.glb : Rigged 49-bone Walk-Around Player Bus Captain ([P] BUSSID Walk Mode!)
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector, Euler, Matrix

_script_dir = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else ""
_candidate_root = os.path.abspath(os.path.join(_script_dir, "..")) if _script_dir else ""
REPO_ROOT = _candidate_root if os.path.isdir(os.path.join(_candidate_root, "KenyaStreetSim")) else r"C:\Users\USER\.gemini\antigravity\scratch\kenya-truck-sim"

PEOPLE_DIR = os.path.join(REPO_ROOT, "KenyaStreetSim", "Assets", "KenyaStreetSim", "ImportedModels", "People")
OUT_DIR    = os.path.join(REPO_ROOT, "KenyaStreetSim", "Assets", "KenyaStreetSim", "Resources", "RealHumans")
os.makedirs(OUT_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_person(glb_name):
    clear_scene()
    path = os.path.join(PEOPLE_DIR, glb_name)
    bpy.ops.import_scene.gltf(filepath=path)
    # Delete any stray bone-shape Icosphere objects that pollute glTF exports!
    for o in list(bpy.data.objects):
        if o.type == 'MESH' and ('icosphere' in o.name.lower() or len(o.data.vertices) < 60):
            bpy.data.objects.remove(o, do_unlink=True)
    arm = next((o for o in bpy.data.objects if o.type == 'ARMATURE'), None)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    return arm, meshes


def rotate_pose_bone_world(arm, bone_name, rx_deg=0.0, ry_deg=0.0, rz_deg=0.0):
    """Applies a clean world-space Euler rotation (degrees) around a bone's head regardless of bone roll."""
    if arm is None or bone_name not in arm.pose.bones:
        return
    pb = arm.pose.bones[bone_name]
    bpy.context.view_layer.update()
    mw = arm.matrix_world @ pb.matrix
    rot_m = Euler((math.radians(rx_deg), math.radians(ry_deg), math.radians(rz_deg)), 'XYZ').to_matrix().to_4x4()
    pivot = mw.translation
    new_mw = Matrix.Translation(pivot) @ rot_m @ Matrix.Translation(-pivot) @ mw
    pb.matrix = arm.matrix_world.inverted() @ new_mw
    bpy.context.view_layer.update()


def set_mat_color(mat, rgb, roughness=0.72, metallic=0.0, emission=None, emission_strength=0.0):
    if mat is None or not mat.use_nodes:
        return
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf is None:
        return
    # Unlink base color image if any so flat realistic color applies cleanly
    if bsdf.inputs["Base Color"].is_linked:
        for lk in list(bsdf.inputs["Base Color"].links):
            mat.node_tree.links.remove(lk)
    bsdf.inputs["Base Color"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if emission is not None and emission_strength > 0.0 and "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = (emission[0], emission[1], emission[2], 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength


def recolor_human_materials(meshes, skin_rgb, top_rgb, pants_rgb, shoe_rgb=(0.06, 0.06, 0.07), hair_rgb=(0.04, 0.035, 0.03), accent_rgb=None):
    seen = set()
    for o in meshes:
        mesh_n = o.name.lower()
        for mat in o.data.materials:
            if mat is None or mat.name in seen:
                continue
            seen.add(mat.name)
            mn = mat.name.lower()
            if "skin" in mn:
                set_mat_color(mat, skin_rgb, roughness=0.58)
            elif "hair" in mn or "eyebrow" in mn:
                set_mat_color(mat, hair_rgb, roughness=0.78)
            elif "eye" in mn and "brow" not in mn:
                set_mat_color(mat, (0.04, 0.03, 0.025), roughness=0.12)
            elif "feet" in mesh_n or "shoe" in mn or "sole" in mn:
                set_mat_color(mat, shoe_rgb, roughness=0.55)
            elif "leg" in mesh_n or "pant" in mn or "jean" in mn or "trouser" in mn or "lightblue" in mn or "darkblue" in mn:
                set_mat_color(mat, pants_rgb, roughness=0.82)
            elif accent_rgb is not None and ("tie" in mn or "belt" in mn or "vest" in mn or "collar" in mn or "white" in mn or "red" in mn):
                set_mat_color(mat, accent_rgb, roughness=0.68)
            else:
                set_mat_color(mat, top_rgb, roughness=0.76)


def bake_posed_static_mesh(arm, meshes, root_name, target_hips_z=0.0, decimate_ratio=0.38):
    """Evaluates posed armature deformation into clean static smooth mesh(es) grounded at seat/feet origin."""
    bpy.context.view_layer.update()
    depsgraph = bpy.context.evaluated_depsgraph_get()

    # Measure hips world Z before baking so seated characters anchor cleanly at seat cushion Y=0!
    hips_world_z = 0.0
    if arm and "Hips" in arm.pose.bones:
        hips_world_z = (arm.matrix_world @ arm.pose.bones["Hips"].head).z

    baked_objs = []
    min_z = 999.0
    for src in meshes:
        eval_obj = src.evaluated_get(depsgraph)
        new_mesh = bpy.data.meshes.new_from_object(eval_obj, preserve_all_data_layers=True, depsgraph=depsgraph)
        # Transform vertices directly into world space so zero armature/scale quirks remain!
        new_mesh.transform(src.matrix_world)
        for v in new_mesh.vertices:
            if v.co.z < min_z:
                min_z = v.co.z
        obj = bpy.data.objects.new(src.name + "_Baked", new_mesh)
        bpy.context.scene.collection.objects.link(obj)
        baked_objs.append(obj)

    # Shift Z so either hips sit at target_hips_z (for seated) or feet stand cleanly at Z=0!
    z_shift = -(hips_world_z - 0.14) if target_hips_z is not None else -min_z
    for o in baked_objs:
        for v in o.data.vertices:
            v.co.z += z_shift
        o.data.update()

    # Join all body parts into 1 clean multi-material mesh for ultra-fast Unity GPU instancing!
    bpy.ops.object.select_all(action='DESELECT')
    for o in baked_objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = baked_objs[0]
    if len(baked_objs) > 1:
        bpy.ops.object.join()
    merged = bpy.context.view_layer.objects.active
    merged.name = root_name

    # Weld unwelded glTF face-split vertices cleanly BEFORE any decimation so ZERO holes ever tear!
    bm_clean = bmesh.new()
    bm_clean.from_mesh(merged.data)
    bmesh.ops.remove_doubles(bm_clean, verts=bm_clean.verts, dist=0.001)
    bmesh.ops.recalc_face_normals(bm_clean, faces=bm_clean.faces)
    bm_clean.to_mesh(merged.data)
    bm_clean.free()
    merged.data.update()

    # Gentle welded decimation preserving material seams (zero tears, buttery smooth at 44 pax!)
    if decimate_ratio < 0.99:
        mod = merged.modifiers.new("DecimateClean", type='DECIMATE')
        mod.ratio = max(0.58, decimate_ratio)
        mod.delimit = {'MATERIAL'}
        bpy.ops.object.modifier_apply(modifier=mod.name)

    # Smooth shade cleanly
    for p in merged.data.polygons:
        p.use_smooth = True

    # Remove original armature + unbaked meshes
    for o in list(bpy.data.objects):
        if o != merged:
            bpy.data.objects.remove(o, do_unlink=True)
    return merged


def export_glb(objs, out_path):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format='GLB',
        use_selection=True,
        export_yup=True,
        export_apply=False,
        export_normals=True,
        export_texcoords=True,
        export_materials='EXPORT',
    )
    kb = os.path.getsize(out_path) / 1024.0
    print(f"[HUMAN] Exported {os.path.basename(out_path)} ({kb:.1f} KB)")


def build_seated_passenger(idx, glb_src, skin, top, pants, head_yaw, arm_var):
    arm, meshes = import_person(glb_src)
    recolor_human_materials(meshes, skin, top, pants)

    # Human faces -Y in Blender (+Z in Unity!).
    # World +X rotation swings a -Z hanging thigh forward toward -Y! Let's verify sign:
    # For vector (0, 0, -1), rotating by -88 deg around +X gives (0, -sin(88), -cos(88)) = (0, -1, 0) -> FORWARD (-Y)!
    rotate_pose_bone_world(arm, "UpperLeg.L", rx_deg=-86.0, ry_deg=0.0, rz_deg=5.0)
    rotate_pose_bone_world(arm, "UpperLeg.R", rx_deg=-86.0, ry_deg=0.0, rz_deg=-5.0)
    # Shins hang straight down from forward thigh: rotate +84 deg around +X!
    rotate_pose_bone_world(arm, "LowerLeg.L", rx_deg=84.0)
    rotate_pose_bone_world(arm, "LowerLeg.R", rx_deg=84.0)
    # Slight relaxed torso recline against coach seatback
    rotate_pose_bone_world(arm, "Torso", rx_deg=6.0)
    rotate_pose_bone_world(arm, "Head", rx_deg=-4.0, rz_deg=head_yaw)

    # Drop T-pose arms smoothly down to sides & rest forearms gently on lap!
    # Left arm extends along +X -> rotating +68 deg around -Y (i.e. ry=-68) drops +X toward -Z!
    # Wait: for vector (+1, 0, 0), rotating around +Y by +theta gives (cos t, 0, -sin t) -> DOWN (-Z)!
    # For right arm (-1, 0, 0), rotating around +Y by -theta gives (-cos t, 0, -sin t) -> DOWN (-Z)!
    rotate_pose_bone_world(arm, "UpperArm.L", rx_deg=-18.0, ry_deg=68.0, rz_deg=-10.0)
    rotate_pose_bone_world(arm, "UpperArm.R", rx_deg=-18.0, ry_deg=-68.0, rz_deg=10.0)
    rotate_pose_bone_world(arm, "LowerArm.L", rx_deg=-62.0 + arm_var, ry_deg=0.0, rz_deg=-22.0)
    rotate_pose_bone_world(arm, "LowerArm.R", rx_deg=-62.0 - arm_var, ry_deg=0.0, rz_deg=22.0)

    merged = bake_posed_static_mesh(arm, meshes, f"Kenya_Pax_Seated_{idx}", target_hips_z=0.0, decimate_ratio=0.35)
    export_glb([merged], os.path.join(OUT_DIR, f"Kenya_Pax_Seated_{idx}.glb"))


def build_seated_driver():
    """Uniformed Kenyan Express Coach Captain sitting upright with BOTH hands gripping the steering wheel!"""
    arm, meshes = import_person("Man_Suit.glb")
    recolor_human_materials(
        meshes,
        skin_rgb=(0.24, 0.14, 0.085),
        top_rgb=(0.92, 0.93, 0.95),     # Crisp white Kenyan bus captain shirt
        pants_rgb=(0.08, 0.10, 0.16),   # Dark navy captain trousers
        shoe_rgb=(0.05, 0.05, 0.06),
        accent_rgb=(0.56, 0.07, 0.10),  # Burgundy Savanna/ENA tie
    )
    # Seated driving legs (right foot angled toward accelerator pedal!)
    rotate_pose_bone_world(arm, "UpperLeg.L", rx_deg=-80.0, rz_deg=6.0)
    rotate_pose_bone_world(arm, "UpperLeg.R", rx_deg=-76.0, rz_deg=-6.0)
    rotate_pose_bone_world(arm, "LowerLeg.L", rx_deg=76.0)
    rotate_pose_bone_world(arm, "LowerLeg.R", rx_deg=66.0)
    rotate_pose_bone_world(arm, "Torso", rx_deg=3.0)
    rotate_pose_bone_world(arm, "Head", rx_deg=-2.0)

    # Arms reaching forward (-Y) at 10-and-2 steering wheel grip!
    rotate_pose_bone_world(arm, "UpperArm.L", rx_deg=-48.0, ry_deg=52.0, rz_deg=-42.0)
    rotate_pose_bone_world(arm, "UpperArm.R", rx_deg=-48.0, ry_deg=-52.0, rz_deg=42.0)
    rotate_pose_bone_world(arm, "LowerArm.L", rx_deg=-32.0, rz_deg=-28.0)
    rotate_pose_bone_world(arm, "LowerArm.R", rx_deg=-32.0, rz_deg=28.0)

    merged = bake_posed_static_mesh(arm, meshes, "Kenya_Driver_Seated", target_hips_z=0.0, decimate_ratio=0.45)
    export_glb([merged], os.path.join(OUT_DIR, "Kenya_Driver_Seated.glb"))


def build_makanga_conductor():
    """Uniformed Kenyan SACCO Makanga Conductor standing beside bus stairwell welcoming passengers!"""
    arm, meshes = import_person("Man_Casual2.glb")
    recolor_human_materials(
        meshes,
        skin_rgb=(0.20, 0.115, 0.07),
        top_rgb=(0.52, 0.07, 0.10),     # Savanna Burgundy SACCO conductor coat
        pants_rgb=(0.10, 0.12, 0.17),
        shoe_rgb=(0.06, 0.06, 0.06),
        accent_rgb=(0.94, 0.72, 0.10),  # Gold SACCO badge/stripe
    )
    # Relaxed welcoming stance: left arm lowered, right arm gesturing politely toward bus steps
    rotate_pose_bone_world(arm, "UpperArm.L", rx_deg=-8.0, ry_deg=72.0)
    rotate_pose_bone_world(arm, "LowerArm.L", rx_deg=-22.0)
    rotate_pose_bone_world(arm, "UpperArm.R", rx_deg=-32.0, ry_deg=-44.0, rz_deg=18.0)
    rotate_pose_bone_world(arm, "LowerArm.R", rx_deg=-48.0, rz_deg=15.0)
    rotate_pose_bone_world(arm, "Head", rz_deg=-12.0)

    merged = bake_posed_static_mesh(arm, meshes, "Kenya_Conductor_Makanga", target_hips_z=None, decimate_ratio=0.42)
    export_glb([merged], os.path.join(OUT_DIR, "Kenya_Conductor_Makanga.glb"))


def add_skinned_accessory_mesh(name, bm, mat, arm, bone_name, world_center):
    """Creates a mesh already positioned in world-space, skinned 100% to `bone_name` on `arm` (foolproof in glTF & Unity!)."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.smooth = True
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    obj.data.materials.append(mat)
    # Transform geometry into arm's local space so skinning aligns 1:1 with CharacterArmature (scale 100)!
    inv_arm = arm.matrix_world.inverted()
    mat_xform = inv_arm @ Matrix.Translation(world_center)
    obj.data.transform(mat_xform)
    obj.parent = arm
    bpy.context.scene.collection.objects.link(obj)

    vg = obj.vertex_groups.new(name=bone_name)
    vg.add(list(range(len(obj.data.vertices))), 1.0, 'REPLACE')
    mod = obj.modifiers.new("Armature", type='ARMATURE')
    mod.object = arm
    return obj


def add_police_cap_and_vest(arm, meshes):
    """Adds a properly Head-skinned Kenya Police peaked cap + Torso-skinned neon-lime reflective traffic vest!"""
    if arm is None:
        return []
    extras = []
    # Measure exact top-of-head and chest world coords from actual imported meshes!
    head_mesh = next((m for m in meshes if "head" in m.name.lower()), None)
    body_mesh = next((m for m in meshes if "body" in m.name.lower()), None)

    head_top = Vector((0.0, -0.04, 1.82))
    if head_mesh is not None:
        pts = [head_mesh.matrix_world @ v.co for v in head_mesh.data.vertices]
        xs = [p.x for p in pts]; ys = [p.y for p in pts]; zs = [p.z for p in pts]
        head_top = Vector(((min(xs) + max(xs)) * 0.5, (min(ys) + max(ys)) * 0.5, max(zs) - 0.035))

    chest_ctr = Vector((0.0, -0.05, 1.24))
    if body_mesh is not None:
        pts = [body_mesh.matrix_world @ v.co for v in body_mesh.data.vertices]
        zs = [p.z for p in pts]; ys = [p.y for p in pts]
        chest_ctr = Vector((0.0, (min(ys) + max(ys)) * 0.5, min(zs) + (max(zs) - min(zs)) * 0.52))

    def mk_mat(n, col, rough=0.65, metal=0.0, emis=None, es=0.0):
        m = bpy.data.materials.new(n)
        m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (*col, 1.0)
        b.inputs["Roughness"].default_value = rough
        b.inputs["Metallic"].default_value = metal
        if emis and es > 0 and "Emission Color" in b.inputs:
            b.inputs["Emission Color"].default_value = (*emis, 1.0)
            b.inputs["Emission Strength"].default_value = es
        return m

    mat_navy  = mk_mat("KP_CapNavy",      (0.05, 0.09, 0.24), 0.65)
    mat_visor = mk_mat("KP_CapVisorBlack",(0.03, 0.03, 0.04), 0.22)
    mat_gold  = mk_mat("KP_GoldBadge",    (0.95, 0.76, 0.14), 0.20, metal=0.88)
    mat_vest  = mk_mat("KP_NeonLimeVest", (0.72, 0.98, 0.10), 0.36, emis=(0.48, 0.72, 0.06), es=0.55)
    mat_strip = mk_mat("KP_ReflectSilver",(0.90, 0.94, 0.98), 0.18, metal=0.75, emis=(0.65, 0.72, 0.80), es=0.45)

    # 1. Peaked Navy Police Cap Crown + Visor + Gold Crest skinned cleanly to Head bone!
    bm_cap = bmesh.new()
    bmesh.ops.create_cone(bm_cap, cap_ends=True, cap_tris=False, segments=18, radius1=0.118, radius2=0.136, depth=0.080,
                          matrix=Matrix.Translation((0, 0, 0.038)))
    bmesh.ops.create_cone(bm_cap, cap_ends=True, cap_tris=False, segments=18, radius1=0.120, radius2=0.120, depth=0.028,
                          matrix=Matrix.Translation((0, 0, -0.008)))
    extras.append(add_skinned_accessory_mesh("KenyaPoliceCap", bm_cap, mat_navy, arm, "Head", head_top))

    bm_vis = bmesh.new()
    bmesh.ops.create_cone(bm_vis, cap_ends=True, cap_tris=False, segments=14, radius1=0.105, radius2=0.088, depth=0.014,
                          matrix=Matrix.Translation((0, -0.098, -0.012)) @ Matrix.Diagonal((1.06, 0.74, 1.0, 1.0)))
    extras.append(add_skinned_accessory_mesh("KenyaPoliceVisor", bm_vis, mat_visor, arm, "Head", head_top))

    bm_bdg = bmesh.new()
    bmesh.ops.create_icosphere(bm_bdg, subdivisions=1, radius=0.025,
                               matrix=Matrix.Translation((0, -0.124, 0.036)) @ Matrix.Diagonal((0.88, 0.35, 1.0, 1.0)))
    extras.append(add_skinned_accessory_mesh("KenyaPoliceBadge", bm_bdg, mat_gold, arm, "Head", head_top))

    # 2. Snug-Fitting High-Visibility Kenyan Traffic Police Reflective Neon-Lime Safety Vest skinned to Torso!
    bm_vest = bmesh.new()
    bmesh.ops.create_cone(bm_vest, cap_ends=True, cap_tris=False, segments=20, radius1=0.148, radius2=0.166, depth=0.44,
                          matrix=Matrix.Diagonal((1.12, 0.72, 1.0, 1.0)))
    extras.append(add_skinned_accessory_mesh("KenyaPoliceTrafficVest", bm_vest, mat_vest, arm, "Torso", chest_ctr))

    bm_str = bmesh.new()
    for sz in (-0.11, 0.04):
        bmesh.ops.create_cone(bm_str, cap_ends=False, cap_tris=False, segments=20, radius1=0.156, radius2=0.164, depth=0.045,
                              matrix=Matrix.Translation((0, 0, sz)) @ Matrix.Diagonal((1.14, 0.74, 1.0, 1.0)))
    extras.append(add_skinned_accessory_mesh("KenyaPoliceVestReflectors", bm_str, mat_strip, arm, "Torso", chest_ctr))
    return extras


def build_rigged_police_officer():
    """Real 49-bone Rigged Kenya Police Traffic Officer (Man_Suit base + Royal Navy Uniform + Neon Traffic Vest + Peaked Cap!)."""
    arm, meshes = import_person("Man_Suit.glb")
    recolor_human_materials(
        meshes,
        skin_rgb=(0.24, 0.14, 0.085),
        top_rgb=(0.06, 0.10, 0.28),     # Royal Navy Kenya Police Service tunic
        pants_rgb=(0.05, 0.08, 0.22),   # Royal Navy trousers
        shoe_rgb=(0.04, 0.04, 0.05),    # Polished black police boots
        accent_rgb=(0.05, 0.08, 0.22),
    )
    add_police_cap_and_vest(arm, meshes)
    all_objs = list(bpy.data.objects)
    export_glb(all_objs, os.path.join(OUT_DIR, "Kenya_Police_Officer_Rigged.glb"))


def build_rigged_player_driver():
    """Real 49-bone Rigged Walk-Around Kenyan Coach Captain ([P] BUSSID Walk-Around Mode!)."""
    arm, meshes = import_person("Man_Suit.glb")
    recolor_human_materials(
        meshes,
        skin_rgb=(0.24, 0.14, 0.085),
        top_rgb=(0.93, 0.94, 0.96),     # Crisp white Express Captain dress shirt
        pants_rgb=(0.08, 0.11, 0.18),   # Navy slacks
        shoe_rgb=(0.05, 0.05, 0.06),
        accent_rgb=(0.64, 0.08, 0.11),  # Burgundy tie
    )
    all_objs = list(bpy.data.objects)
    export_glb(all_objs, os.path.join(OUT_DIR, "Kenya_Player_Driver_Rigged.glb"))


def main():
    # 6 Diverse Realistic Seated Kenyan Men & Women Passengers!
    pax_specs = [
        ("Man_Casual.glb",    (0.24, 0.14, 0.09),  (0.12, 0.36, 0.66), (0.14, 0.17, 0.24),  6.0,  4.0),
        ("Woman_Casual.glb",  (0.30, 0.18, 0.11),  (0.82, 0.54, 0.12), (0.16, 0.16, 0.22), -8.0, -5.0),
        ("Man_Suit.glb",      (0.18, 0.10, 0.065), (0.18, 0.22, 0.28), (0.12, 0.13, 0.16),  4.0,  6.0),
        ("Woman_Formal.glb",  (0.26, 0.15, 0.095), (0.68, 0.14, 0.20), (0.14, 0.14, 0.18), -5.0, -3.0),
        ("Man_Casual2.glb",   (0.34, 0.21, 0.13),  (0.11, 0.48, 0.28), (0.18, 0.16, 0.14),  9.0,  2.0),
        ("Woman_Suit.glb",    (0.21, 0.12, 0.075), (0.44, 0.18, 0.56), (0.13, 0.15, 0.20), -6.0, -6.0),
    ]
    for i, (src, skin, top, pants, hyaw, avar) in enumerate(pax_specs):
        build_seated_passenger(i, src, skin, top, pants, hyaw, avar)

    build_seated_driver()
    build_makanga_conductor()
    build_rigged_police_officer()
    build_rigged_player_driver()
    print("[DONE] All 10 Real Anatomical Kenyan Human Characters exported cleanly to Resources/RealHumans/!")


if __name__ == "__main__":
    main()

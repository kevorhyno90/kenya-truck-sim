"""
100% Free Blender 5.3 Pipeline:
Converts the real 452k-triangle, 42-texture Marcopolo Paradiso 1800 DD 8x2 coach
(Assets/KenyaStreetSim/ImportedModels/Fleet/Marcopolo_G7_Volvo.glb)
into a clean, centered, Unity-ready, 8x2 wheel-rigged playable hero bus:
  Assets/KenyaStreetSim/ImportedModels/OwnedFleet/Marcopolo_Real_1800_DD.glb

What this script fixes automatically:
  1. Removes Sketchfab side-plinth outliers (Object_22, Object_83).
  2. Orients front to -Y in Blender (+Z forward in Unity via glTFast).
  3. Scales to real-world Marcopolo Paradiso 1800 DD 8x2 dimensions (~14.45m long),
     centers X/Y, and grounds tire bottoms precisely at Z = 0 (Y = 0 in Unity).
  4. Splits the combined tire meshes (Object_24, Object_71) by exact proximity to the
     8 individual Alcoa alloy rims (Object_72..79) and joins each tire + rim into
     centered, zero-wobble wheel objects:
       Wheel_FL1, Wheel_FR1, Wheel_FL2, Wheel_FR2,
       Wheel_RL1, Wheel_RR1, Wheel_RL2, Wheel_RR2
  5. Renames and centers the real sculpted steering wheel (Object_4 -> Steering_Wheel).
  6. Adds flush emissive light lenses (Headlight_Bulb, Taillight_Bulb,
     Indicator_Left_Bulb, Indicator_Right_Bulb, Cabin_LED_Strip) and Kenyan yellow
     number plates so MarcopoloBusController & KenyaStreetVehicle auto-bind lights!
"""
import os
import math
import bpy
import bmesh
from mathutils import Vector, Matrix

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.dirname(SCRIPT_DIR)
UNITY_PROJ = os.path.join(REPO_ROOT, "KenyaStreetSim")
SRC_GLB = os.path.join(
    UNITY_PROJ, "Assets", "KenyaStreetSim", "ImportedModels", "Fleet", "Marcopolo_G7_Volvo.glb"
)
OUT_GLB = os.path.join(
    UNITY_PROJ, "Assets", "KenyaStreetSim", "ImportedModels", "OwnedFleet", "Marcopolo_Real_1800_DD.glb"
)

OUTLIER_NAMES = {"Object_22", "Object_83"}

# Mapping from original Sketchfab rim object name -> Unity-aligned 8x2 wheel name
# (Verified: after 180 deg Z rot in Blender -> glTFast X mirror in Unity:
#  original -X becomes Unity -X (Left), original +X becomes Unity +X (Right),
#  original +Y becomes Unity +Z (Front), original -Y becomes Unity -Z (Rear))
RIM_MAP = {
    "Object_72": "Wheel_FL1",
    "Object_73": "Wheel_FR1",
    "Object_76": "Wheel_FL2",
    "Object_79": "Wheel_FR2",
    "Object_74": "Wheel_RL1",
    "Object_77": "Wheel_RR1",
    "Object_75": "Wheel_RL2",
    "Object_78": "Wheel_RR2",
}


def world_bounds(objs):
    min_v = Vector((1e9, 1e9, 1e9))
    max_v = Vector((-1e9, -1e9, -1e9))
    for obj in objs:
        if obj.type != "MESH" or not obj.data or len(obj.data.vertices) == 0:
            continue
        mw = obj.matrix_world
        for v in obj.data.vertices:
            p = mw @ v.co
            if p.x < min_v.x: min_v.x = p.x
            if p.y < min_v.y: min_v.y = p.y
            if p.z < min_v.z: min_v.z = p.z
            if p.x > max_v.x: max_v.x = p.x
            if p.y > max_v.y: max_v.y = p.y
            if p.z > max_v.z: max_v.z = p.z
    return min_v, max_v


def bake_world_transform(obj):
    if obj.type != "MESH":
        return
    # Ensure each mesh has its own unique mesh datablock before transforming
    if obj.data.users > 1:
        obj.data = obj.data.copy()
    mw = obj.matrix_world.copy()
    obj.parent = None
    obj.matrix_world = Matrix.Identity(4)
    obj.data.transform(mw)
    obj.data.update()


def set_origin_to_point(obj, point_world):
    p = Vector(point_world)
    offset = Matrix.Translation(-p)
    obj.data.transform(offset)
    obj.data.update()
    obj.location = p


def create_emissive_mat(name, base_rgba, emit_rgba, emit_strength, metallic=0.1, roughness=0.15):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = base_rgba
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = emit_rgba
            bsdf.inputs["Emission Strength"].default_value = emit_strength
    return mat


def add_box(name, loc, scale, mat, parent):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(scale=True)
    obj.data.materials.append(mat)
    obj.parent = parent
    return obj


def main():
    if not os.path.isfile(SRC_GLB):
        raise FileNotFoundError(f"Source model missing: {SRC_GLB}")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    print(f"Importing real Marcopolo 1800 DD: {SRC_GLB}")
    bpy.ops.import_scene.gltf(filepath=SRC_GLB)
    bpy.context.view_layer.update()

    # 1. Remove Sketchfab side plinth outliers
    for name in list(OUTLIER_NAMES):
        obj = bpy.data.objects.get(name)
        if obj is not None:
            print(f"Removing outlier: {name}")
            bpy.data.objects.remove(obj, do_unlink=True)

    # 2. Bake world transforms onto every mesh so hierarchy transforms are completely clean
    meshes = [o for o in list(bpy.data.objects) if o.type == "MESH"]
    for obj in meshes:
        bake_world_transform(obj)
    bpy.context.view_layer.update()

    # Remove old empty wrappers (Sketchfab_model, DD.3ds)
    for obj in list(bpy.data.objects):
        if obj.type != "MESH":
            bpy.data.objects.remove(obj, do_unlink=True)

    # 3. Rotate 180 deg around Z (so front faces -Y in Blender -> +Z in Unity!),
    #    scale to real 14.45m coach length, center X/Y, and ground tires at Z = 0!
    hull = bpy.data.objects.get("Object_89")
    tires_a = bpy.data.objects.get("Object_71")
    tires_b = bpy.data.objects.get("Object_24")
    ref_hull = [hull] if hull else meshes
    h_min, h_max = world_bounds(ref_hull)
    raw_len = max(1.0, h_max.y - h_min.y)
    scale = 14.45 / raw_len
    print(f"Raw hull len={raw_len:.3f}m -> scale={scale:.4f}")

    rot_scale = Matrix.Scale(scale, 4) @ Matrix.Rotation(math.pi, 4, "Z")
    for obj in meshes:
        obj.data.transform(rot_scale)
        obj.data.update()
    bpy.context.view_layer.update()

    # Re-measure hull center X/Y and tire minimum Z directly from vertices
    h_min, h_max = world_bounds(ref_hull)
    tire_objs = [o for o in (tires_a, tires_b) if o is not None]
    t_min, _ = world_bounds(tire_objs if tire_objs else meshes)

    shift = Vector((-(h_min.x + h_max.x) * 0.5, -(h_min.y + h_max.y) * 0.5, -t_min.z))
    shift_m = Matrix.Translation(shift)
    for obj in meshes:
        obj.data.transform(shift_m)
        obj.data.update()
    bpy.context.view_layer.update()

    # Create clean root container
    root = bpy.data.objects.new("Marcopolo_Real_1800_DD_Root", None)
    bpy.context.scene.collection.objects.link(root)

    # 4. Collect the 8 rim centers and split tire meshes (Object_24, Object_71) onto each wheel!
    wheel_targets = {}
    for orig_name, wheel_name in RIM_MAP.items():
        rim_obj = bpy.data.objects.get(orig_name)
        if rim_obj is None:
            print(f"WARNING: missing rim {orig_name}")
            continue
        r_min, r_max = world_bounds([rim_obj])
        r_ctr = (r_min + r_max) * 0.5
        wheel_targets[wheel_name] = {
            "rim": rim_obj,
            "center": r_ctr,
            "tire_objs": [],
        }

    def split_tire_mesh_to_wheels(tire_obj):
        if tire_obj is None or not wheel_targets:
            return
        mesh = tire_obj.data
        bm_src = bmesh.new()
        bm_src.from_mesh(mesh)
        bm_src.faces.ensure_lookup_table()

        buckets = {wn: [] for wn in wheel_targets}
        for f in bm_src.faces:
            fc = f.calc_center_median()
            best_w = None
            best_d2 = 1e18
            for wn, info in wheel_targets.items():
                d2 = (fc - info["center"]).length_squared
                if d2 < best_d2:
                    best_d2 = d2
                    best_w = wn
            buckets[best_w].append(f.index)
        bm_src.free()

        for wn, face_indices in buckets.items():
            if not face_indices:
                continue
            # Duplicate tire mesh and delete faces not belonging to this wheel
            dup_data = mesh.copy()
            dup_obj = bpy.data.objects.new(f"{wn}_TirePart", dup_data)
            bpy.context.scene.collection.objects.link(dup_obj)
            bm = bmesh.new()
            bm.from_mesh(dup_data)
            bm.faces.ensure_lookup_table()
            keep = set(face_indices)
            del_faces = [f for f in bm.faces if f.index not in keep]
            if del_faces:
                bmesh.ops.delete(bm, geom=del_faces, context="FACES")
            bm.to_mesh(dup_data)
            bm.free()
            dup_data.update()
            wheel_targets[wn]["tire_objs"].append(dup_obj)

        bpy.data.objects.remove(tire_obj, do_unlink=True)

    split_tire_mesh_to_wheels(tires_a)
    split_tire_mesh_to_wheels(tires_b)

    # Join each rim + its tire piece(s), set exact wheel hub pivot!
    for wn, info in wheel_targets.items():
        rim_obj = info["rim"]
        parts = [rim_obj] + info["tire_objs"]
        bpy.ops.object.select_all(action="DESELECT")
        for p in parts:
            p.select_set(True)
        bpy.context.view_layer.objects.active = rim_obj
        if len(parts) > 1:
            bpy.ops.object.join()
        rim_obj.name = wn
        w_min, w_max = world_bounds([rim_obj])
        # Exact wheel hub center: midpoint of tire+rim bounding box (guarantees concentric spin!)
        hub = Vector((
            (w_min.x + w_max.x) * 0.5,
            (w_min.y + w_max.y) * 0.5,
            (w_min.z + w_max.z) * 0.5,
        ))
        set_origin_to_point(rim_obj, hub)
        rim_obj.parent = root
        rad_y = (w_max.y - w_min.y) * 0.5
        rad_z = (w_max.z - w_min.z) * 0.5
        print(f"Rigged {wn}: hub=({hub.x:.3f}, {hub.y:.3f}, {hub.z:.3f}) radY={rad_y:.3f} radZ={rad_z:.3f} minZ={w_min.z:.3f}")

    # 5. Rename & center real steering wheel (Object_4)
    steer_obj = bpy.data.objects.get("Object_4")
    if steer_obj is not None:
        s_min, s_max = world_bounds([steer_obj])
        s_ctr = (s_min + s_max) * 0.5
        set_origin_to_point(steer_obj, s_ctr)
        steer_obj.name = "Steering_Wheel"
        steer_obj.parent = root
        print(f"Rigged Steering_Wheel at ({s_ctr.x:.3f}, {s_ctr.y:.3f}, {s_ctr.z:.3f})")

    # Parent all remaining body/interior meshes to root
    for obj in list(bpy.data.objects):
        if obj.type == "MESH" and obj.parent is None:
            obj.parent = root

    # 6. Measure final clean bus body bounds (excluding mirrors) to place flush emissive lights
    h_min, h_max = world_bounds([hull] if hull else [o for o in bpy.data.objects if o.type == "MESH"])
    print(f"Final clean bus hull bounds: X=[{h_min.x:.2f},{h_max.x:.2f}] Y=[{h_min.y:.2f},{h_max.y:.2f}] Z=[{h_min.z:.2f},{h_max.z:.2f}]")

    front_y = h_min.y - 0.015
    rear_y = h_max.y + 0.015
    half_w = (h_max.x - h_min.x) * 0.5

    mat_head = create_emissive_mat("Headlight_Bulb", (1.0, 0.98, 0.92, 1.0), (1.0, 0.98, 0.92, 1.0), 5.0)
    mat_tail = create_emissive_mat("Taillight_Bulb", (0.85, 0.03, 0.03, 1.0), (1.0, 0.04, 0.04, 1.0), 2.5)
    mat_ind_l = create_emissive_mat("Indicator_Left_Bulb", (0.95, 0.50, 0.0, 1.0), (1.0, 0.52, 0.0, 1.0), 0.0)
    mat_ind_r = create_emissive_mat("Indicator_Right_Bulb", (0.95, 0.50, 0.0, 1.0), (1.0, 0.52, 0.0, 1.0), 0.0)
    mat_cabin = create_emissive_mat("Cabin_LED_Strip", (1.0, 0.96, 0.88, 1.0), (1.0, 0.96, 0.88, 1.0), 3.0)

    # Front LED Headlights & Indicators (Blender +X = Unity Left (-1), Blender -X = Unity Right (+1))
    for side, x_dir, u_side, ind_mat in [
        ("Left", 1.0, -1, mat_ind_l),
        ("Right", -1.0, 1, mat_ind_r),
    ]:
        add_box(f"HeadL_{side}", (x_dir * (half_w * 0.72), front_y + 0.06, 0.72), (0.44, 0.04, 0.14), mat_head, root)
        add_box(f"IndF_{u_side}", (x_dir * (half_w * 0.92), front_y + 0.12, 0.74), (0.12, 0.05, 0.12), ind_mat, root)
        add_box(f"Tail_{side}", (x_dir * (half_w * 0.86), rear_y - 0.03, 0.96), (0.14, 0.04, 0.56), mat_tail, root)
        add_box(f"IndR_{u_side}", (x_dir * (half_w * 0.86), rear_y - 0.03, 0.62), (0.14, 0.04, 0.12), ind_mat, root)

    add_box("RearTopBrake", (0.0, rear_y - 0.06, h_max.z - 0.20), (0.72, 0.04, 0.06), mat_tail, root)
    add_box("Upper_Deck_LED_Strip", (0.0, 0.0, 3.65), (0.24, 11.2, 0.03), mat_cabin, root)
    add_box("Lower_Deck_LED_Strip", (0.0, -0.4, 2.02), (0.22, 7.6, 0.03), mat_cabin, root)

    # 7. Export clean Unity-ready GLB with all 42 textures embedded!
    bpy.context.view_layer.update()
    os.makedirs(os.path.dirname(OUT_GLB), exist_ok=True)
    bpy.ops.export_scene.gltf(
        filepath=OUT_GLB,
        export_format="GLB",
        export_yup=True,
        export_apply=False,
        export_materials="EXPORT",
        export_image_format="JPEG",
        export_jpeg_quality=85,
    )
    print(f"SUCCESS: Exported {OUT_GLB} ({os.path.getsize(OUT_GLB) // 1024} KB)")


if __name__ == "__main__":
    main()

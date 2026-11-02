"""
Модуль круглого тоннеля из metro_tube.glb для TunnelStreamer: масштаб под сегмент 6 м, ось вдоль пути, верх рельса на -0.92.
Рядом с FBX кладёт текстуры (маска URP: R металл, G затенение, A гладкость) и tube.json с материалами.
Дальние версии LOD1/LOD2 — упрощённые копии: на линии одновременно около 47 сегментов.

Запуск: blender -b --python metro_tube.py -- <metro_tube.glb> <Assets/_Project/Art/MetroTube> <превью.png>
"""

import json
import math
import os
import struct
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

SEGMENT = 6.0
RAIL_TOP = -0.92
LODS = (("LOD1", 0.25), ("LOD2", 0.06))


def read_glb(path):
    with open(path, "rb") as f:
        data = f.read()
    length = struct.unpack_from("<I", data, 12)[0]
    gltf = json.loads(data[20:20 + length].decode("utf-8"))
    binary = data[20 + length + 8:]
    return gltf, binary


def write_image(gltf, binary, texture, folder, name):
    image = gltf["images"][gltf["textures"][texture]["source"]]
    view = gltf["bufferViews"][image["bufferView"]]
    ext = ".png" if image["mimeType"] == "image/png" else ".jpg"
    file = name + ext
    start = view.get("byteOffset", 0)
    with open(os.path.join(folder, file), "wb") as f:
        f.write(binary[start:start + view["byteLength"]])
    return file


def write_mask(folder, source, file):
    """glTF: R затенение, G шероховатость, B металл → URP: R металл, G затенение, A гладкость."""
    image = bpy.data.images.load(os.path.join(folder, source))
    image.colorspace_settings.name = "Non-Color"
    w, h = image.size
    p = np.array(image.pixels[:], dtype=np.float32).reshape(h, w, 4)
    out = np.zeros_like(p)
    out[..., 0] = p[..., 2]
    out[..., 1] = p[..., 0]
    out[..., 3] = 1.0 - p[..., 1]
    mask = bpy.data.images.new(file, w, h, alpha=True, float_buffer=False)
    mask.colorspace_settings.name = "Non-Color"
    mask.pixels = out.ravel().tolist()
    mask.filepath_raw = os.path.join(folder, file)
    mask.file_format = "PNG"
    mask.save()
    bpy.data.images.remove(image)
    bpy.data.images.remove(mask)
    os.remove(os.path.join(folder, source))


def export_textures(gltf, binary, folder):
    specs = []
    for m in gltf["materials"]:
        name = m["name"]
        pbr = m["pbrMetallicRoughness"]
        spec = {
            "name": name,
            "baseMap": write_image(gltf, binary, pbr["baseColorTexture"]["index"], folder, name + "_base"),
            "normalMap": write_image(gltf, binary, m["normalTexture"]["index"], folder, name + "_normal"),
            "emissionMap": "",
        }
        raw = write_image(gltf, binary, pbr["metallicRoughnessTexture"]["index"], folder, name + "_orm")
        spec["maskMap"] = name + "_mask.png"
        write_mask(folder, raw, spec["maskMap"])
        if "emissiveTexture" in m:
            spec["emissionMap"] = write_image(gltf, binary, m["emissiveTexture"]["index"], folder, name + "_emission")
        specs.append(spec)
    return specs


def bake_meshes():
    """Все трансформации импорта в вершины; родители убираются, остаются четыре меша по материалам."""
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    for o in meshes:
        world = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = Matrix.Identity(4)
        o.data.transform(world)
        o.data.update()
    for o in list(bpy.context.scene.objects):
        if o.type != "MESH":
            bpy.data.objects.remove(o)
    return meshes


def fit(meshes):
    walls = next(o for o in meshes if o.name.startswith("walls"))
    ground = next(o for o in meshes if o.name.startswith("ground"))
    xs = [v.co.x for v in walls.data.vertices]
    period = max(xs) - min(xs)
    center_x = (max(xs) + min(xs)) * 0.5
    # Верх рельса: самая высокая точка полосы рельсов между боковыми дорожками.
    rail_z = max(v.co.z for v in ground.data.vertices if 827.0 <= abs(v.co.y) <= 2300.0)
    scale = SEGMENT / period
    print(f"[Tube] период {period:.0f}, масштаб {scale:.6f}, верх рельса {rail_z:.0f}")
    # Ось тоннеля X становится Y (вперёд по пути), поперёк X; поворот сохраняет лево и право.
    m = Matrix.Translation((0, 0, RAIL_TOP)) @ Matrix.Rotation(math.radians(90), 4, "Z") @ Matrix.Scale(scale, 4) @ Matrix.Translation((-center_x, 0, -rail_z))
    for o in meshes:
        o.data.transform(m)
        o.data.update()
        o.name = "LOD0_" + o.name.split("_low")[0]
    return scale


def add_lods(meshes):
    result = list(meshes)
    for label, ratio in LODS:
        for source in meshes:
            copy = source.copy()
            copy.data = source.data.copy()
            copy.name = source.name.replace("LOD0", label)
            bpy.context.scene.collection.objects.link(copy)
            mod = copy.modifiers.new("Decimate", "DECIMATE")
            mod.ratio = ratio
            bpy.context.view_layer.objects.active = copy
            bpy.ops.object.modifier_apply(modifier=mod.name)
            result.append(copy)
    return result


def export_fbx(objects, path):
    # Как в metro_kit.export_station: поворот на 180° компенсирует зеркало импорта Unity.
    bpy.ops.object.select_all(action="DESELECT")
    flip = Matrix.Rotation(math.pi, 4, "Z")
    for o in objects:
        o.select_set(True)
        o.data.transform(flip)
        o.data.update()
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="Y", axis_up="Z", bake_space_transform=True, mesh_smooth_type="FACE")
    for o in objects:
        o.data.transform(flip)
        o.data.update()


def preview(objects, path):
    scene = bpy.context.scene
    for o in objects:
        o.hide_render = not o.name.startswith("LOD0")
    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.6
    scene.world = world
    engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    scene.render.resolution_x, scene.render.resolution_y = 1000, 700
    data = bpy.data.cameras.new("Cam")
    data.lens = 16
    cam = bpy.data.objects.new("Cam", data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.location = (0, -2.9, 1.2)
    cam.rotation_euler = (Vector((0, 3, 1.0)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    source, folder, preview_path = argv
    os.makedirs(folder, exist_ok=True)
    gltf, binary = read_glb(source)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    materials = export_textures(gltf, binary, folder)
    bpy.ops.import_scene.gltf(filepath=source)
    meshes = bake_meshes()
    fit(meshes)
    objects = add_lods(meshes)
    for o in objects:
        tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
        c = [o.matrix_world @ Vector(b) for b in o.bound_box]
        print(f"[Tube] {o.name}: {tris} треугольников, x {min(v.x for v in c):.2f}..{max(v.x for v in c):.2f}, y {min(v.y for v in c):.2f}..{max(v.y for v in c):.2f}, z {min(v.z for v in c):.2f}..{max(v.z for v in c):.2f}")
    export_fbx(objects, os.path.join(folder, "MetroTube.fbx"))
    with open(os.path.join(folder, "tube.json"), "w", encoding="utf-8") as f:
        json.dump({"fbx": "MetroTube.fbx", "materials": materials}, f, ensure_ascii=False, indent=2)
    preview(objects, preview_path)


main()

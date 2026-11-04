"""
Руки машиниста в рабочих перчатках и манжетах голубой рубашки: на каждую руку две позы.
Point — указательный палец вытянут для кнопок пульта, Fist — кулак на рукоятке контроллера.

Оси как у остальных моделей: x вправо, y вперёд (в Unity +Z), z вверх (в Unity +Y); начало — точка контроллера.
Кончик вытянутого указательного пальца левой руки — около (0.024, 0.10, -0.004), там же точка нажатия Poke Tip.

Запуск: blender -b --python driver_hands.py -- <Assets/_Project/Art/Hands> <превью.png>
"""

import math
import os
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import metro_kit as kit  # noqa: E402
from metro_kit import Materials  # noqa: E402

PALM_Z = 0.008
KNUCKLE_Y = 0.02
WRIST_Y = -0.075

# Пальцы левой руки (большой палец справа, +x): основание по x, длины фаланг, радиус.
FINGERS = {
    "index": (0.025, (0.034, 0.023, 0.02), 0.0104),
    "middle": (0.004, (0.038, 0.025, 0.021), 0.0106),
    "ring": (-0.016, (0.035, 0.023, 0.02), 0.0101),
    "pinky": (-0.034, (0.028, 0.019, 0.017), 0.0092),
}
CURL = (50.0, 85.0, 70.0)


def capsule(points, radius, name):
    """Цепочка фаланг из цилиндров и сфер: после ремеша сольётся в гладкий палец перчатки."""
    parts = []
    for i, p in enumerate(points):
        bpy.ops.mesh.primitive_uv_sphere_add(radius=radius * (1.0 if i < len(points) - 1 else 0.92), location=p, segments=12, ring_count=8)
        parts.append(bpy.context.object)
        if i == 0:
            continue
        a, b = Vector(points[i - 1]), Vector(p)
        d = b - a
        bpy.ops.mesh.primitive_cylinder_add(radius=radius, depth=d.length, location=(a + b) / 2, vertices=12)
        cyl = bpy.context.object
        cyl.rotation_mode = "QUATERNION"
        cyl.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
        parts.append(cyl)
    for p in parts:
        p.name = name
    return parts


def chain(base, lengths, angles, spread=0.0):
    """Сустав за суставом: каждая фаланга поворачивается вниз (к ладони) на свой угол."""
    points = [Vector(base)]
    total = 0.0
    for length, angle in zip(lengths, angles):
        total += math.radians(angle)
        direction = Vector((math.sin(spread) * math.cos(total), math.cos(spread) * math.cos(total), -math.sin(total)))
        points.append(points[-1] + direction * length)
    return [tuple(p) for p in points]


def glove(pose, m, mat_glove):
    parts = []
    # Ладонь: скруглённый брусок от запястья до костяшек.
    bpy.ops.mesh.primitive_cube_add(location=(-0.004, (WRIST_Y + KNUCKLE_Y) / 2, PALM_Z))
    palm = bpy.context.object
    palm.scale = (0.044, (KNUCKLE_Y - WRIST_Y) / 2, 0.0125)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    # Ладонь сужается к запястью и чуть выгнута: тыльная сторона выше у костяшек.
    for v in palm.data.vertices:
        k = (v.co.y + (KNUCKLE_Y - WRIST_Y) / 2) / (KNUCKLE_Y - WRIST_Y)
        v.co.x *= 0.78 + 0.22 * k
        if v.co.z > 0:
            v.co.z += 0.003 * k
    bevel = palm.modifiers.new("Bevel", "BEVEL")
    bevel.width = 0.009
    bevel.segments = 4
    parts.append(palm)
    # Раструб перчатки у запястья.
    bpy.ops.mesh.primitive_cylinder_add(radius=0.04, depth=0.04, location=(0, WRIST_Y - 0.012, PALM_Z), vertices=20)
    cuff = bpy.context.object
    cuff.rotation_euler = (math.radians(90), 0, 0)
    cuff.scale = (1.08, 0.78, 1)
    parts.append(cuff)

    for name, (x, lengths, radius) in FINGERS.items():
        straight = pose == "point" and name == "index"
        angles = (4.0, 3.0, 2.0) if straight else CURL
        base = (x, KNUCKLE_Y - 0.006, PALM_Z + 0.003)
        parts += capsule(chain(base, lengths, angles, spread=math.radians(-2 if straight else 0)), radius, name)

    # Большой палец: из основания ладони вперёд и внутрь; в кулаке ложится поверх пальцев.
    thumb_base = (0.037, WRIST_Y + 0.03, PALM_Z - 0.003)
    if pose == "point":
        thumb = chain(thumb_base, (0.032, 0.026, 0.022), (8.0, 12.0, 15.0), spread=math.radians(-18))
    else:
        thumb = chain(thumb_base, (0.032, 0.026, 0.022), (20.0, 35.0, 30.0), spread=math.radians(-48))
    parts += capsule(thumb, 0.0118, "thumb")

    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    for p in parts:
        bpy.context.view_layer.objects.active = p
        for mod in list(p.modifiers):
            bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    hand = bpy.context.object
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    remesh = hand.modifiers.new("Remesh", "REMESH")
    remesh.mode = "VOXEL"
    remesh.voxel_size = 0.0018
    bpy.ops.object.modifier_apply(modifier=remesh.name)
    smooth = hand.modifiers.new("Smooth", "SMOOTH")
    smooth.iterations = 6
    smooth.factor = 0.6
    bpy.ops.object.modifier_apply(modifier=smooth.name)
    decimate = hand.modifiers.new("Decimate", "DECIMATE")
    decimate.ratio = 0.12
    bpy.ops.object.modifier_apply(modifier=decimate.name)
    bpy.ops.object.shade_smooth()
    hand.data.materials.clear()
    hand.data.materials.append(mat_glove)
    return hand


def sleeve(mat_shirt, mat_button):
    bpy.ops.mesh.primitive_cylinder_add(radius=0.041, depth=0.07, location=(0, WRIST_Y - 0.075, PALM_Z), vertices=24)
    shirt = bpy.context.object
    shirt.rotation_euler = (math.radians(90), 0, 0)
    shirt.scale = (1.1, 0.85, 1)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    shirt.data.materials.append(mat_shirt)
    bpy.ops.object.shade_smooth()
    # Манжета с пуговицей сбоку.
    bpy.ops.mesh.primitive_cylinder_add(radius=0.0435, depth=0.026, location=(0, WRIST_Y - 0.035, PALM_Z), vertices=24)
    cuff = bpy.context.object
    cuff.rotation_euler = (math.radians(90), 0, 0)
    cuff.scale = (1.1, 0.85, 1)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    cuff.data.materials.append(mat_shirt)
    bpy.ops.mesh.primitive_cylinder_add(radius=0.006, depth=0.004, location=(0.048, WRIST_Y - 0.035, PALM_Z), vertices=10)
    button = bpy.context.object
    button.rotation_euler = (0, math.radians(90), 0)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    button.data.materials.append(mat_button)
    bpy.ops.object.select_all(action="DESELECT")
    for o in (shirt, cuff, button):
        o.select_set(True)
    bpy.context.view_layer.objects.active = shirt
    bpy.ops.object.join()
    return bpy.context.object


def mirrored(obj, name):
    copy = obj.copy()
    copy.data = obj.data.copy()
    bpy.context.scene.collection.objects.link(copy)
    copy.scale.x = -1
    bpy.ops.object.select_all(action="DESELECT")
    copy.select_set(True)
    bpy.context.view_layer.objects.active = copy
    # Blender сам разворачивает нормали при применении отрицательного масштаба.
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    copy.name = name
    return copy


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    folder, preview = argv[0], argv[1]
    os.makedirs(folder, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    m = Materials("Hands", folder)
    mat_glove = bpy.data.materials[m.add("Glove", (0.055, 0.055, 0.06), 0.0, 0.62)]
    mat_shirt = bpy.data.materials[m.add("Shirt", (0.55, 0.68, 0.84), 0.0, 0.8)]
    mat_button = bpy.data.materials[m.add("Button", (0.9, 0.9, 0.88), 0.0, 0.4)]

    objects = []
    point = glove("point", m, mat_glove)
    point.name = "HandLeft_Point"
    fist = glove("fist", m, mat_glove)
    fist.name = "HandLeft_Fist"
    shirt = sleeve(mat_shirt, mat_button)
    shirt.name = "HandLeft_Sleeve"
    objects += [point, fist, shirt]
    objects += [mirrored(point, "HandRight_Point"), mirrored(fist, "HandRight_Fist"), mirrored(shirt, "HandRight_Sleeve")]
    for o in objects:
        tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
        print(f"[Hands] {o.name}: {tris} треугольников")
    kit.export_station("DriverHands", objects, folder, {"key": "DriverHands"}, m)
    os.replace(os.path.join(folder, "station.json"), os.path.join(folder, "hands.json"))

    for o in objects:
        o.hide_render = o.name.startswith("HandRight") or o.name.endswith("Fist")
    scene = bpy.context.scene
    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 50
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = (0.25, -0.2, 0.22)
    cam.rotation_euler = (Vector((0, 0, 0)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    light = bpy.data.objects.new("L", bpy.data.lights.new("L", "SUN"))
    light.data.energy = 3
    light.rotation_euler = (math.radians(40), 0, math.radians(30))
    scene.collection.objects.link(light)
    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.4, 0.42, 0.45, 1)
    scene.world = world
    engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    scene.render.resolution_x, scene.render.resolution_y = 900, 600
    scene.render.filepath = preview
    bpy.ops.render.render(write_still=True)


main()

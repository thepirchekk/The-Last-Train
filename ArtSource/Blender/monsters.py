"""
Монстры по GDD: Ползун (тощий, на четвереньках, длинные суставчатые конечности, вытянутый череп)
и Громила (огромный сутулый, руки до земли, костяные наросты). Только внешний вид: анимацию даёт код игры,
поэтому модель — один объект, вперёд +Y (в Unity +Z), ноги на нуле.

Запуск: blender -b --python monsters.py -- <Assets/_Project/Art/Monsters> <папка_превью>
"""

import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import metro_kit as kit  # noqa: E402
from metro_kit import Mesh, Materials  # noqa: E402


def crawler(m, col):
    skin = m.add("CrawlerSkin", (0.55, 0.56, 0.5), 0.0, 0.55, texture={"kind": "marble", "color": [0.58, 0.58, 0.52], "vein": [0.32, 0.22, 0.24], "freq": 3, "turb": 4, "thin": 6}, tile=0.6)
    dark = m.add("CrawlerDark", (0.18, 0.15, 0.15), 0.0, 0.5)
    bone = m.add("CrawlerBone", (0.85, 0.82, 0.7), 0.0, 0.5)
    eye = m.add("CrawlerEye", (1.0, 0.85, 0.3), 0.0, 0.3, emission=(1.0, 0.75, 0.2, 8.0))
    s = Mesh("Crawler", m)
    # Туловище вытянутое и низкое, рёбра и позвонки проступают.
    kit.ellipsoid(s, skin, (0, 0.0, 0.42), (0.2, 0.45, 0.16))
    kit.ellipsoid(s, skin, (0, -0.42, 0.38), (0.17, 0.22, 0.14))
    for k in range(5):
        y = 0.25 - k * 0.11
        kit.segment(s, bone, (-0.19, y, 0.38), (0.19, y, 0.38), 0.018, sides=5)
    for k in range(7):
        y = 0.35 - k * 0.12
        kit.segment(s, bone, (0, y, 0.55), (0, y - 0.03, 0.66 - k * 0.005), 0.03, 0.005, sides=4)
    # Шея и вытянутый череп с пастью и зубами.
    kit.segment(s, skin, (0, 0.38, 0.45), (0, 0.6, 0.48), 0.07, 0.06)
    kit.ellipsoid(s, skin, (0, 0.74, 0.48), (0.12, 0.2, 0.1))
    kit.ellipsoid(s, dark, (0, 0.8, 0.39), (0.09, 0.15, 0.04))
    for side in (-1, 1):
        for k in range(4):
            y = 0.72 + k * 0.045
            kit.segment(s, bone, (side * 0.06, y, 0.42), (side * 0.055, y + 0.01, 0.36), 0.008, 0.002, sides=4)
        kit.ellipsoid(s, eye, (side * 0.06, 0.86, 0.52), (0.022, 0.03, 0.018), segments=6, rings=4)
    # Четыре суставчатые конечности: бедро вверх-наружу, голень вниз к полу, когти.
    for side in (-1, 1):
        for y0, forward in ((0.28, 1), (-0.45, -1)):
            hip = (side * 0.16, y0, 0.42)
            knee = (side * 0.48, y0 + forward * 0.2, 0.7)
            foot = (side * 0.62, y0 + forward * 0.38, 0.02)
            kit.segment(s, skin, hip, knee, 0.05, 0.035)
            kit.segment(s, skin, knee, foot, 0.035, 0.02)
            for k in (-1, 0, 1):
                tip = (foot[0] + side * 0.06, foot[1] + forward * 0.1 + k * 0.05, 0.0)
                kit.segment(s, dark, foot, tip, 0.015, 0.003, sides=4)
    return s.build(col)


def brute(m, col):
    skin = m.add("BruteSkin", (0.4, 0.38, 0.36), 0.0, 0.6, texture={"kind": "marble", "color": [0.42, 0.39, 0.37], "vein": [0.25, 0.15, 0.15], "freq": 2, "turb": 5, "thin": 5}, tile=1.2)
    plate = m.add("BrutePlate", (0.25, 0.23, 0.2), 0.1, 0.4, texture={"kind": "granite", "color": [0.27, 0.25, 0.22], "speck": [0.4, 0.38, 0.33], "density": 0.12}, tile=0.8)
    bone = m.add("BruteBone", (0.82, 0.78, 0.66), 0.0, 0.5)
    eye = m.add("BruteEye", (1.0, 0.2, 0.1), 0.0, 0.3, emission=(1.0, 0.15, 0.05, 10.0))
    s = Mesh("Brute", m)
    # Бочкообразное туловище, горб и маленькая голова, утопленная между плечами.
    kit.ellipsoid(s, skin, (0, 0.05, 1.45), (0.65, 0.5, 0.6), segments=12, rings=8)
    kit.ellipsoid(s, skin, (0, -0.05, 2.05), (0.85, 0.5, 0.38), segments=12, rings=8)
    kit.ellipsoid(s, plate, (0, -0.25, 2.2), (0.6, 0.4, 0.3))
    kit.ellipsoid(s, skin, (0, 0.38, 2.25), (0.22, 0.24, 0.22))
    kit.ellipsoid(s, plate, (0, 0.5, 2.3), (0.2, 0.12, 0.08))
    for side in (-1, 1):
        kit.ellipsoid(s, eye, (side * 0.09, 0.6, 2.28), (0.035, 0.03, 0.03), segments=6, rings=4)
        kit.segment(s, bone, (side * 0.12, 0.55, 2.1), (side * 0.2, 0.72, 2.32), 0.04, 0.01)
    # Костяные шипы по хребту.
    for k in range(6):
        y = 0.1 - k * 0.12
        z = 2.35 - k * 0.12
        kit.segment(s, bone, (0, y - 0.25, z), (0, y - 0.35, z + 0.28), 0.07, 0.01, sides=5)
    for side in (-1, 1):
        # Руки до земли: плечо, предплечье, огромный кулак с когтями.
        shoulder = (side * 0.85, 0.05, 2.05)
        elbow = (side * 1.05, 0.25, 1.2)
        wrist = (side * 1.0, 0.45, 0.45)
        kit.ellipsoid(s, skin, shoulder, (0.32, 0.32, 0.3))
        kit.segment(s, skin, shoulder, elbow, 0.26, 0.2, sides=8)
        kit.segment(s, skin, elbow, wrist, 0.22, 0.17, sides=8)
        kit.ellipsoid(s, plate, (side * 1.0, 0.5, 0.3), (0.25, 0.28, 0.22))
        for k in (-1, 0, 1):
            kit.segment(s, bone, (side * 1.0 + k * 0.1, 0.65, 0.25), (side * 1.0 + k * 0.12, 0.85, 0.08), 0.04, 0.008, sides=4)
        # Короткие толстые ноги.
        hip = (side * 0.35, -0.05, 1.0)
        knee = (side * 0.45, 0.2, 0.55)
        foot = (side * 0.4, 0.05, 0.08)
        kit.segment(s, skin, hip, knee, 0.25, 0.2, sides=8)
        kit.segment(s, skin, knee, foot, 0.2, 0.17, sides=8)
        kit.ellipsoid(s, plate, (foot[0], foot[1] + 0.12, 0.08), (0.2, 0.3, 0.1))
    return s.build(col)


def preview(path, distance, height):
    scene = bpy.context.scene
    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 35
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = (distance * 0.6, distance * 0.8, height)
    target_dir = (-cam.location.x, -cam.location.y, height * 0.5 - height)
    yaw = math.atan2(target_dir[1], target_dir[0]) - math.pi / 2
    cam.rotation_euler = (math.radians(82), 0, yaw)
    scene.camera = cam
    for loc, energy in (((distance, distance, height * 2.5), 900), ((-distance, -distance * 0.5, height), 300)):
        data = bpy.data.lights.new("L", "POINT")
        data.energy = energy * distance
        light = bpy.data.objects.new("L", data)
        light.location = loc
        scene.collection.objects.link(light)
    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.03, 0.03, 0.035, 1)
    scene.world = world
    engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    scene.render.resolution_x = 480
    scene.render.resolution_y = 480
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    root, preview_dir = argv[0], argv[1]
    os.makedirs(preview_dir, exist_ok=True)
    paths = []
    for key, builder, dist, h in (("Crawler", crawler, 2.2, 0.8), ("Brute", brute, 5.5, 1.6)):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        folder = os.path.join(root, key)
        os.makedirs(folder, exist_ok=True)
        col = bpy.data.collections.new(key)
        bpy.context.scene.collection.children.link(col)
        m = Materials(key, folder)
        obj = builder(m, col)
        tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
        kit.export_station(key, [obj], folder, {"key": key}, m)
        os.replace(os.path.join(folder, "station.json"), os.path.join(folder, "monster.json"))
        path = os.path.join(preview_dir, key + ".png")
        preview(path, dist, h)
        paths.append(path)
        print(f"[Monster] {key}: ~{tris} треугольников")
    kit.contact_sheet(paths, os.path.join(preview_dir, "monsters.png"), columns=2)


main()

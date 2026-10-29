"""
Модуль тоннеля мелкого заложения (Сокольническая линия): прямоугольный бетонный тоннель длиной 6.08 м,
центр сегмента в нуле (TunnelStreamer ставит сегмент по середине). Габариты как у черновика: стены ±2.4, свод 3.9,
поэтому монстры и детали Фазы 15 (сбойки, вентшахты, лаборатория) остаются на своих местах.

Запуск: blender -b --python tunnel_segment.py -- <Assets/_Project/Art/Tunnel> <превью.png>
"""

import json
import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import metro_kit as kit  # noqa: E402
from metro_kit import Mesh, Materials  # noqa: E402

LENGTH = 6.08
HALF = LENGTH / 2
WALL = 2.4
CEIL = 3.9
FLOOR = -1.1
RIB_STEP = LENGTH / 4


def build(m, col):
    concrete = m.add("Concrete", (0.42, 0.41, 0.39), 0.0, 0.9, texture={"kind": "granite", "color": [0.44, 0.43, 0.41], "speck": [0.3, 0.3, 0.29], "density": 0.05, "tiles": 1}, tile=3.04)
    rib = m.add("RibConcrete", (0.36, 0.35, 0.33), 0.0, 0.9, texture={"kind": "granite", "color": [0.37, 0.36, 0.34], "speck": [0.25, 0.25, 0.24], "density": 0.06}, tile=1.5)
    floor = m.add("Floor", (0.22, 0.21, 0.2), 0.0, 0.95, texture={"kind": "granite", "color": [0.24, 0.23, 0.22], "speck": [0.12, 0.12, 0.11], "density": 0.15}, tile=1.5)
    sleeper = m.add("Sleeper", (0.48, 0.46, 0.43), 0.0, 0.9)
    rail = m.add("Rail", (0.45, 0.45, 0.47), 0.9, 0.45)
    rust = m.add("RailWeb", (0.3, 0.2, 0.15), 0.3, 0.8)
    cover = m.add("ContactCover", (0.55, 0.45, 0.22), 0.0, 0.7)
    cable = m.add("Cable", (0.05, 0.05, 0.05), 0.0, 0.6)
    steel = m.add("Bracket", (0.4, 0.41, 0.42), 0.8, 0.5)
    drain = m.add("Drain", (0.08, 0.08, 0.08), 0.0, 0.3)

    shell = Mesh("TunnelShell", m)
    # Пол (лоток), стены и свод.
    shell.box(floor, -WALL, WALL, -HALF, HALF, FLOOR - 0.2, FLOOR)
    for x, facing in ((WALL, -1), (-WALL, 1)):
        shell.box(concrete, x, x - facing * 0.3, -HALF, HALF, FLOOR, CEIL)
    shell.box(concrete, -WALL - 0.3, WALL + 0.3, -HALF, HALF, CEIL, CEIL + 0.3)
    # Поперечные рамы: пилястры на стенах и балка под сводом.
    for i in range(4):
        y = -HALF + RIB_STEP * (i + 0.5)
        for x, facing in ((WALL, -1), (-WALL, 1)):
            shell.box(rib, x, x + facing * 0.14, y - 0.18, y + 0.18, FLOOR, CEIL)
        shell.box(rib, -WALL, WALL, y - 0.18, y + 0.18, CEIL - 0.22, CEIL)
    # Лоток водоотвода между рельсами и боковые бетонные бортики.
    shell.box(drain, -0.18, 0.18, -HALF, HALF, FLOOR - 0.06, FLOOR + 0.001)
    for x in (-2.1, 2.1):
        shell.box(rib, x - 0.3, x + 0.3, -HALF, HALF, FLOOR, FLOOR + 0.25)
    # Кабели на левой стене: кронштейны на каждой раме и пучок кабелей.
    for i in range(4):
        y = -HALF + RIB_STEP * (i + 0.5)
        for k in range(3):
            z = 1.3 + k * 0.32
            shell.box(steel, -WALL + 0.14, -WALL + 0.42, y - 0.03, y + 0.03, z - 0.02, z + 0.02)
    for k in range(3):
        for j in range(2):
            z = 1.33 + k * 0.32
            x = -WALL + 0.22 + j * 0.1
            shell.box(cable, x - 0.03, x + 0.03, -HALF, HALF, z, z + 0.06)
    # Трубы под сводом справа.
    for z, r in ((3.45, 0.09), (3.25, 0.06)):
        shell.box(steel, WALL - 0.45 - r, WALL - 0.45 + r, -HALF, HALF, z - r, z + r)
    shell_obj = shell.build(col)

    track = Mesh("TunnelRails", m)
    # Шпалы через 0.76 м, рельсы, контактный рельс с коробом справа.
    for i in range(8):
        y = -HALF + 0.38 + i * 0.76
        track.box(sleeper, -1.25, 1.25, y - 0.13, y + 0.13, FLOOR, FLOOR + 0.16)
    for x in (-0.76, 0.76):
        track.box(rust, x - 0.03, x + 0.03, -HALF, HALF, FLOOR + 0.16, kit.RAIL_TOP - 0.03)
        track.box(rail, x - 0.04, x + 0.04, -HALF, HALF, kit.RAIL_TOP - 0.04, kit.RAIL_TOP)
        track.box(rail, x - 0.07, x + 0.07, -HALF, HALF, FLOOR + 0.16, FLOOR + 0.2)
    track.box(rail, 1.5, 1.6, -HALF, HALF, -0.95, -0.85)
    track.box(cover, 1.45, 1.68, -HALF, HALF, -0.8, -0.76)
    for i in range(4):
        y = -HALF + RIB_STEP * (i + 0.5)
        track.box(steel, 1.5, 1.6, y - 0.05, y + 0.05, FLOOR + 0.16, -0.95)
    track_obj = track.build(col)
    return shell_obj, track_obj


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    folder, preview = argv[0], argv[1]
    os.makedirs(folder, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("Tunnel")
    bpy.context.scene.collection.children.link(col)
    m = Materials("Tunnel", folder)
    shell, track = build(m, col)
    kit.export_station("Tunnel", [shell, track], folder, {"key": "Tunnel"}, m)
    os.replace(os.path.join(folder, "station.json"), os.path.join(folder, "tunnel.json"))

    # Превью: несколько сегментов подряд и тусклые лампы, как в игре.
    scene = bpy.context.scene
    for i in range(1, 12):
        for obj in (shell, track):
            copy = obj.copy()
            copy.location.y = i * LENGTH
            scene.collection.objects.link(copy)
    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 18
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = (0.3, -2.0, 1.3)
    cam.rotation_euler = (math.radians(90), 0, 0)
    scene.camera = cam
    for i in range(0, 12, 2):
        data = bpy.data.lights.new(f"L{i}", "POINT")
        data.energy = 120
        data.color = (1.0, 0.6, 0.3)
        light = bpy.data.objects.new(data.name, data)
        light.location = (2.1 if i % 4 else -2.1, i * LENGTH, 2.2)
        scene.collection.objects.link(light)
    world = bpy.data.worlds.new("Dark")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.005, 0.005, 0.006, 1)
    scene.world = world
    engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    scene.render.resolution_x = 640
    scene.render.resolution_y = 480
    scene.render.filepath = preview
    bpy.ops.render.render(write_still=True)
    tris = sum(len(p.vertices) - 2 for o in (shell, track) for p in o.data.polygons)
    print(f"[Tunnel] сегмент {LENGTH} м, ~{tris} треугольников")


main()

"""
Пасхалки: стилизованные низкополигональные фигурки друзей автора, узнаваемые по причёске и одежде.
Ноги на нуле, лицом вперёд +Y (в Unity +Z), высота в метрах.

Запуск: blender -b --python guests.py -- <Assets/_Project/Art/Guests> <папка_превью>
"""

import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import metro_kit as kit  # noqa: E402
from metro_kit import Mesh, Materials  # noqa: E402

SKIN = (0.86, 0.68, 0.56)

GUESTS = [
    {"key": "Elya", "name": "Эля", "station": 6, "height": 1.62, "hair": (0.1, 0.07, 0.05), "hair_style": "wavy",
     "top": (0.74, 0.8, 0.9), "sleeves": "short", "outer": (0.3, 0.32, 0.42), "outer_kind": "vest",
     "bottom": (0.3, 0.32, 0.42), "bottom_kind": "trousers", "glasses": True, "bracelet": True},
    {"key": "Rail", "name": "Раиль", "station": 3, "height": 1.78, "hair": (0.38, 0.28, 0.2), "hair_style": "short",
     "top": (0.72, 0.73, 0.74), "sleeves": "long", "outer": None, "bottom": (0.25, 0.27, 0.32), "bottom_kind": "trousers", "watch": True},
    {"key": "Marina", "name": "Марина", "station": 8, "height": 1.66, "hair": (0.14, 0.09, 0.06), "hair_style": "long",
     "top": (0.95, 0.95, 0.93), "sleeves": "long", "outer": (0.55, 0.5, 0.36), "outer_kind": "cardigan",
     "bottom": (0.78, 0.68, 0.52), "bottom_kind": "skirt"},
    {"key": "Nikita", "name": "Никита", "station": 2, "height": 1.8, "hair": (0.12, 0.08, 0.05), "hair_style": "short",
     "top": (0.42, 0.24, 0.14), "sleeves": "long", "outer": None, "bottom": (0.7, 0.66, 0.58), "bottom_kind": "trousers", "zip": True},
    {"key": "Sasha", "name": "Саша", "station": 11, "height": 1.75, "hair": (0.25, 0.18, 0.12), "hair_style": "short",
     "top": (0.2, 0.25, 0.35), "sleeves": "long", "outer": None, "bottom": (0.15, 0.15, 0.17), "bottom_kind": "trousers"},
]


def person(m, col, g):
    H = g["height"] / 1.75
    # Слабое свечение кожи: свет на станциях сверху, без него нижняя половина лица уходит в тень.
    skin = m.add("Skin", SKIN, 0.0, 0.6, emission=(*SKIN, 0.35))
    hair = m.add("Hair", g["hair"], 0.0, 0.5)
    top = m.add("Top", g["top"], 0.0, 0.8)
    bottom = m.add("Bottom", g["bottom"], 0.0, 0.8)
    shoe = m.add("Shoes", (0.08, 0.08, 0.09), 0.0, 0.4)
    eye = m.add("Eyes", (0.12, 0.08, 0.06), 0.0, 0.3)
    outer = m.add("Outer", g["outer"], 0.0, 0.85) if g.get("outer") else None
    metal = m.add("Metal", (0.78, 0.78, 0.8), 0.9, 0.3)
    s = Mesh(g["key"], m)

    hip, knee, ankle = 0.95 * H, 0.5 * H, 0.08 * H
    shoulder_z, chest_z = 1.42 * H, 1.25 * H
    # Ноги и обувь.
    for side in (-1, 1):
        x = side * 0.1 * H
        if g["bottom_kind"] == "skirt":
            kit.segment(s, skin, (x, 0, knee), (x, 0, ankle), 0.05 * H, 0.04 * H)
        else:
            kit.segment(s, bottom, (x, 0, hip), (x, 0, knee), 0.08 * H, 0.065 * H, sides=8)
            kit.segment(s, bottom, (x, 0, knee), (x, 0, ankle), 0.065 * H, 0.055 * H, sides=8)
        kit.ellipsoid(s, shoe, (x, 0.05 * H, 0.04 * H), (0.055 * H, 0.12 * H, 0.045 * H), segments=8, rings=5)
    if g["bottom_kind"] == "skirt":
        kit.flared(s, bottom, 0, 0, 0.22 * H, 0.17 * H, 0.45 * H, 1.0 * H, segments=12)
    kit.ellipsoid(s, bottom, (0, 0, hip + 0.02), (0.17 * H, 0.12 * H, 0.1 * H), segments=10, rings=6)
    # Туловище: футболка/свитер, поверх жилет или кардиган.
    kit.ellipsoid(s, top, (0, 0, chest_z - 0.05 * H), (0.19 * H, 0.12 * H, 0.3 * H), segments=12, rings=8)
    if outer and g.get("outer_kind") == "vest":
        kit.ellipsoid(s, outer, (0, 0.01, chest_z - 0.1 * H), (0.2 * H, 0.13 * H, 0.26 * H), segments=12, rings=8)
        kit.segment(s, top, (0, 0.13 * H, chest_z + 0.12 * H), (0, 0.135 * H, chest_z - 0.02 * H), 0.035 * H, 0.01, sides=4)
    if outer and g.get("outer_kind") == "cardigan":
        kit.ellipsoid(s, outer, (0, -0.01, chest_z - 0.12 * H), (0.215 * H, 0.135 * H, 0.36 * H), segments=12, rings=8)
        s.box(top, -0.06 * H, 0.06 * H, 0.12 * H, 0.14 * H, chest_z - 0.3 * H, chest_z + 0.15 * H)
    if g.get("zip"):
        s.box(metal, -0.006, 0.006, 0.12 * H, 0.125 * H, chest_z - 0.1 * H, chest_z + 0.17 * H)
    # Руки: плечо, локоть, кисть; рукава по типу верха.
    sleeve_mat = outer if outer and g.get("outer_kind") == "cardigan" else top
    for side in (-1, 1):
        sh = (side * 0.2 * H, 0, shoulder_z)
        el = (side * 0.25 * H, 0.03 * H, shoulder_z - 0.3 * H)
        wr = (side * 0.26 * H, 0.08 * H, shoulder_z - 0.56 * H)
        kit.ellipsoid(s, sleeve_mat, sh, (0.07 * H, 0.07 * H, 0.06 * H), segments=8, rings=5)
        if g["sleeves"] == "short" and not (outer and g.get("outer_kind") == "cardigan"):
            mid = ((sh[0] + el[0]) / 2, (sh[1] + el[1]) / 2, (sh[2] + el[2]) / 2)
            kit.segment(s, top, sh, mid, 0.055 * H, 0.05 * H)
            kit.segment(s, skin, mid, el, 0.04 * H, 0.037 * H)
            kit.segment(s, skin, el, wr, 0.035 * H, 0.03 * H)
        else:
            kit.segment(s, sleeve_mat, sh, el, 0.05 * H, 0.045 * H)
            kit.segment(s, sleeve_mat, el, wr, 0.045 * H, 0.04 * H)
        kit.ellipsoid(s, skin, (wr[0], wr[1] + 0.01, wr[2] - 0.05 * H), (0.03 * H, 0.04 * H, 0.06 * H), segments=6, rings=4)
        if (g.get("watch") and side == -1) or (g.get("bracelet") and side == 1):
            kit.segment(s, metal, (wr[0], wr[1], wr[2] + 0.015), (wr[0], wr[1], wr[2] - 0.015), 0.042 * H, sides=8)
    # Шея и голова.
    head_z = 1.62 * H
    kit.segment(s, skin, (0, 0, shoulder_z - 0.02), (0, 0.01, head_z - 0.09 * H), 0.045 * H)
    kit.ellipsoid(s, skin, (0, 0.01, head_z), (0.085 * H, 0.1 * H, 0.115 * H), segments=12, rings=8)
    for side in (-1, 1):
        kit.ellipsoid(s, eye, (side * 0.033 * H, 0.098 * H, head_z + 0.01 * H), (0.012 * H, 0.006 * H, 0.009 * H), segments=6, rings=4)
    # Волосы.
    style = g["hair_style"]
    # Шапка волос сдвинута назад и вверх, чтобы не закрывать лицо.
    kit.ellipsoid(s, hair, (0, -0.035 * H, head_z + 0.045 * H), (0.092 * H, 0.092 * H, 0.095 * H), segments=12, rings=8)
    if style == "wavy":
        for side in (-1, 1):
            kit.ellipsoid(s, hair, (side * 0.088 * H, -0.035 * H, head_z - 0.06 * H), (0.042 * H, 0.06 * H, 0.1 * H), segments=8, rings=6)
        kit.ellipsoid(s, hair, (0, -0.085 * H, head_z - 0.06 * H), (0.085 * H, 0.05 * H, 0.11 * H), segments=10, rings=6)
    elif style == "long":
        kit.ellipsoid(s, hair, (0, -0.095 * H, head_z - 0.16 * H), (0.09 * H, 0.04 * H, 0.22 * H), segments=10, rings=6)
        for side in (-1, 1):
            kit.ellipsoid(s, hair, (side * 0.09 * H, -0.04 * H, head_z - 0.1 * H), (0.033 * H, 0.05 * H, 0.16 * H), segments=8, rings=6)
    else:
        kit.ellipsoid(s, hair, (0, 0.03 * H, head_z + 0.09 * H), (0.08 * H, 0.06 * H, 0.035 * H), segments=8, rings=5)
    if g.get("glasses"):
        frame = m.add("Glasses", (0.75, 0.72, 0.6), 0.8, 0.3)
        for side in (-1, 1):
            cx, cz = side * 0.035 * H, head_z + 0.01 * H
            pts = [(cx + 0.026 * H * math.cos(2 * math.pi * k / 8), 0.105 * H, cz + 0.022 * H * math.sin(2 * math.pi * k / 8)) for k in range(8)]
            for k in range(8):
                kit.segment(s, frame, pts[k], pts[(k + 1) % 8], 0.003, sides=4)
        kit.segment(s, frame, (-0.01 * H, 0.106 * H, head_z + 0.012 * H), (0.01 * H, 0.106 * H, head_z + 0.012 * H), 0.003, sides=4)
    return s.build(col)


def crowd(count=12, seed=2026):
    """Обычные пассажиры: случайные, но воспроизводимые сочетания роста, причёски и одежды (тёмная городская гамма)."""
    import random
    rng = random.Random(seed)
    hair = [(0.08, 0.06, 0.05), (0.2, 0.14, 0.09), (0.35, 0.25, 0.15), (0.55, 0.45, 0.3), (0.4, 0.4, 0.4), (0.6, 0.3, 0.15)]
    tops = [(0.2, 0.22, 0.28), (0.5, 0.15, 0.15), (0.15, 0.3, 0.2), (0.6, 0.6, 0.62), (0.85, 0.85, 0.82), (0.3, 0.2, 0.15), (0.12, 0.12, 0.13)]
    coats = [(0.1, 0.1, 0.12), (0.25, 0.22, 0.2), (0.35, 0.3, 0.22), (0.18, 0.22, 0.3), (0.4, 0.12, 0.12), None, None]
    bottoms = [(0.12, 0.13, 0.18), (0.1, 0.1, 0.1), (0.35, 0.32, 0.28), (0.25, 0.27, 0.32), (0.45, 0.4, 0.33)]
    people = []
    for i in range(count):
        feminine = i % 2 == 0
        coat = rng.choice(coats)
        people.append({
            "key": f"Crowd{i + 1:02d}", "name": f"Пассажир {i + 1}", "station": 0,
            "height": round(rng.uniform(1.58, 1.7) if feminine else rng.uniform(1.7, 1.88), 2),
            "hair": rng.choice(hair), "hair_style": rng.choice(["long", "wavy", "short"]) if feminine else "short",
            "top": rng.choice(tops), "sleeves": "long", "outer": coat, "outer_kind": "cardigan" if coat else None,
            "bottom": rng.choice(bottoms), "bottom_kind": "skirt" if feminine and rng.random() < 0.4 else "trousers",
            "glasses": rng.random() < 0.25, "watch": rng.random() < 0.3,
        })
    return people


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    root, preview_dir = argv[0], argv[1]
    os.makedirs(preview_dir, exist_ok=True)
    paths = []
    specs = crowd() if len(argv) > 2 and argv[2] == "crowd" else GUESTS
    for g in specs:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        folder = os.path.join(root, g["key"])
        os.makedirs(folder, exist_ok=True)
        col = bpy.data.collections.new(g["key"])
        bpy.context.scene.collection.children.link(col)
        m = Materials(g["key"], folder)
        obj = person(m, col, g)
        kit.export_station(g["key"], [obj], folder, {"key": g["key"], "name": g["name"], "order": g["station"], "height": g["height"]}, m)
        os.replace(os.path.join(folder, "station.json"), os.path.join(folder, "guest.json"))
        scene = bpy.context.scene
        cam_data = bpy.data.cameras.new("Cam")
        cam_data.lens = 50
        cam = bpy.data.objects.new("Cam", cam_data)
        scene.collection.objects.link(cam)
        cam.location = (0.9, 3.2, 1.2)
        cam.rotation_euler = (math.radians(86), 0, math.radians(164))
        scene.camera = cam
        for loc, e in (((2, 3, 3), 900), ((-2, 1, 1.5), 300)):
            d = bpy.data.lights.new("L", "POINT")
            d.energy = e
            light = bpy.data.objects.new("L", d)
            light.location = loc
            scene.collection.objects.link(light)
        world = bpy.data.worlds.new("W")
        world.use_nodes = True
        world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.2, 0.2, 0.22, 1)
        scene.world = world
        engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
        scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
        scene.render.resolution_x = 300
        scene.render.resolution_y = 480
        path = os.path.join(preview_dir, g["key"] + ".png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        paths.append(path)
        print(f"[Guest] {g['key']}: ~{sum(len(p.vertices) - 2 for p in obj.data.polygons)} треугольников")
    kit.contact_sheet(paths, os.path.join(preview_dir, "guests.png"), columns=6 if len(paths) > 6 else 5)


main()

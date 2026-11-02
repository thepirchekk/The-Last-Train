"""
Пульт машиниста в стиле нового поезда «Москва» (по фото): подковообразный стол с серым верхом и тёмной кромкой,
шкафы снизу, наклонная панель с тремя экранами и двумя манометрами, кресло с синей обивкой.

Координаты кабины: x вправо, y вперёд (в Unity z), z вверх (в Unity y); глаза машиниста в (0, 0, 1.2).
Экраны лежат на наклонной панели, их положение повторяет Editor/StationArtLibrary.ApplyCab.

Запуск: blender -b --python cab_console.py -- <Assets/_Project/Art/Cab> <превью.png>
"""

import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import metro_kit as kit  # noqa: E402
from metro_kit import Mesh, Materials  # noqa: E402

HALF_W = 0.76
DESK_Z = 0.735
DESK_FAR = 0.72

# Наклонная панель: от низа (y 0.72, z 0.82) к верху (y 0.93, z 1.07).
PANEL_UP = (0.0, 0.643, 0.766)
PANEL_N = (0.0, -0.766, 0.643)
PANEL_C = (0.825, 0.945)   # y, z центра экранов
SCREENS_X = (-0.33, 0.02, 0.37)
SCREEN_W, SCREEN_H = 0.30, 0.17


def near_edge(x):
    """Ближний край стола: у коленей отступает вперёд, по бокам подходит к машинисту."""
    return 0.14 + 0.2 * math.cos(math.pi * x / (2 * HALF_W)) ** 2


def panel_point(x, along, out=0.0):
    return (x, PANEL_C[0] + PANEL_UP[1] * along + PANEL_N[1] * out, PANEL_C[1] + PANEL_UP[2] * along + PANEL_N[2] * out)


def panel_rect(s, mat, x, along, w, h, out):
    pts = [panel_point(x - w / 2, along - h / 2, out), panel_point(x + w / 2, along - h / 2, out),
           panel_point(x + w / 2, along + h / 2, out), panel_point(x - w / 2, along + h / 2, out)]
    s.face(mat, pts, kit._v(PANEL_N))


def panel_disc(s, mat, x, along, r, out, sides=16):
    pts = [panel_point(x + r * math.cos(2 * math.pi * i / sides), along + r * math.sin(2 * math.pi * i / sides), out) for i in range(sides)]
    s.face(mat, pts, kit._v(PANEL_N))


def desk_disc(s, mat, x, y, r, z=DESK_Z + 0.002, sides=12):
    pts = [(x + r * math.cos(2 * math.pi * i / sides), y + r * math.sin(2 * math.pi * i / sides), z) for i in range(sides)]
    s.face(mat, pts, kit._v((0, 0, 1)))


def build(m, col):
    top = m.add("DeskTop", (0.27, 0.29, 0.32), 0.2, 0.6)
    edge = m.add("DeskEdge", (0.16, 0.2, 0.26), 0.3, 0.4)
    body = m.add("Cabinet", (0.58, 0.58, 0.56), 0.1, 0.6)
    plate = m.add("Plate", (0.24, 0.25, 0.27), 0.3, 0.5)
    bezel = m.add("Bezel", (0.05, 0.05, 0.06), 0.2, 0.4)
    screen = m.add("Screen", (0.005, 0.007, 0.007), 0.0, 0.75, emission=(0.01, 0.03, 0.025, 0.5))
    gauge = m.add("GaugeFace", (0.9, 0.9, 0.88), 0.0, 0.4)
    needle = m.add("GaugeNeedle", (0.7, 0.1, 0.08), 0.0, 0.4)
    black = m.add("Black", (0.03, 0.03, 0.03), 0.1, 0.4)
    seat = m.add("SeatBlue", (0.08, 0.42, 0.58), 0.0, 0.85)
    seat_grey = m.add("SeatGrey", (0.22, 0.23, 0.25), 0.0, 0.9)
    warn = m.add("Warning", (0.95, 0.75, 0.1), 0.0, 0.5)
    deco = {name: m.add("Btn" + name, color, 0.0, 0.35, emission=(*color, 0.5))
            for name, color in (("Green", (0.1, 0.65, 0.35)), ("Red", (0.7, 0.08, 0.1)), ("Blue", (0.1, 0.25, 0.7)), ("Yellow", (0.8, 0.65, 0.1)))}

    s = Mesh("CabConsole", m)
    # Верх стола: полосы от ближнего края к дальнему, кромка вдоль ближнего края.
    steps = 24
    for i in range(steps):
        xa = -HALF_W + 2 * HALF_W * i / steps
        xb = -HALF_W + 2 * HALF_W * (i + 1) / steps
        ya, yb = near_edge(xa), near_edge(xb)
        s.face(top, [(xa, ya, DESK_Z), (xb, yb, DESK_Z), (xb, DESK_FAR, DESK_Z), (xa, DESK_FAR, DESK_Z)], kit._v((0, 0, 1)))
        s.face(edge, [(xa, ya, DESK_Z), (xb, yb, DESK_Z), (xb, yb, DESK_Z - 0.09), (xa, ya, DESK_Z - 0.09)], kit._v((0, -1, 0)))
        s.face(edge, [(xa, ya, DESK_Z - 0.09), (xb, yb, DESK_Z - 0.09), (xb, DESK_FAR, DESK_Z - 0.09), (xa, DESK_FAR, DESK_Z - 0.09)], kit._v((0, 0, -1)))
    # Шкафы по бокам и задняя стенка ниши для ног.
    for x0, x1 in ((-HALF_W, -0.3), (0.3, HALF_W)):
        s.box(body, x0, x1, 0.3, 0.72, 0.0, DESK_Z - 0.09)
    s.box(body, -0.3, 0.3, 0.68, 0.74, 0.0, DESK_Z - 0.09)
    for x in (-0.55, 0.55):
        s.face(warn, [(x - 0.05, 0.297, 0.22), (x + 0.05, 0.297, 0.22), (x, 0.297, 0.31)], kit._v((0, -1, 0)))
    # Наклонная панель и подъём от стола к ней.
    s.box(top, -HALF_W, HALF_W, DESK_FAR, DESK_FAR + 0.02, DESK_Z, 0.82)
    panel_rect(s, top, 0.0, 0.0, HALF_W * 2, 0.326, 0.0)
    s.box(edge, -HALF_W, HALF_W, 0.91, 0.96, 1.06, 1.09)
    s.box(body, -HALF_W, HALF_W, 0.72, 0.93, 0.0, 0.8)
    # Экраны в рамках.
    for x in SCREENS_X:
        panel_rect(s, bezel, x, 0.0, SCREEN_W + 0.03, SCREEN_H + 0.03, 0.003)
        panel_rect(s, screen, x, 0.0, SCREEN_W, SCREEN_H, 0.006)
    # Манометры справа, переключатели слева: как на фото, для вида.
    for along in (0.05, -0.05):
        panel_disc(s, black, 0.62, along, 0.042, 0.004)
        panel_disc(s, gauge, 0.62, along, 0.036, 0.006)
        a, b = panel_point(0.62, along, 0.008), panel_point(0.62 + 0.024, along + 0.016, 0.008)
        kit.segment(s, needle, a, b, 0.002, sides=4)
    for along, name in ((0.06, "Green"), (0.0, "Yellow"), (-0.06, "Red")):
        panel_disc(s, deco[name], -0.61, along, 0.016, 0.005, sides=10)
    # Плита под рукояткой и декоративные кнопки на столе.
    s.box(plate, -0.34, -0.18, 0.34, 0.58, DESK_Z, DESK_Z + 0.002)
    for x, y, name in ((-0.62, 0.4, "Green"), (-0.56, 0.5, "Blue"), (-0.66, 0.54, "Yellow"), (-0.48, 0.38, "Red")):
        desk_disc(s, black, x, y, 0.022)
        desk_disc(s, deco[name], x, y, 0.016, DESK_Z + 0.004)
    # Кресло: сиденье и спинка за машинистом.
    s.box(seat, -0.25, 0.25, -0.22, 0.2, 0.46, 0.56)
    s.box(seat_grey, -0.26, 0.26, -0.24, 0.22, 0.4, 0.46)
    s.box(seat, -0.24, 0.24, -0.36, -0.26, 0.56, 1.08)
    s.box(seat_grey, -0.05, 0.05, -0.1, 0.05, 0.0, 0.4)
    return s.build(col)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    folder, preview = argv[0], argv[1]
    os.makedirs(folder, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("Cab")
    bpy.context.scene.collection.children.link(col)
    m = Materials("Cab", folder)
    obj = build(m, col)
    tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    kit.export_station("CabConsole", [obj], folder, {"key": "CabConsole"}, m)
    os.replace(os.path.join(folder, "station.json"), os.path.join(folder, "console.json"))
    scene = bpy.context.scene
    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 18
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = (0, -0.1, 1.25)
    cam.rotation_euler = (math.radians(68), 0, 0)
    scene.camera = cam
    for loc, e in (((0, 0.4, 1.9), 60), ((-0.5, 0.2, 1.5), 15), ((0.5, 0.2, 1.5), 15)):
        d = bpy.data.lights.new("L", "POINT")
        d.energy = e
        light = bpy.data.objects.new("L", d)
        light.location = loc
        scene.collection.objects.link(light)
    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.15, 0.15, 0.16, 1)
    scene.world = world
    engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    scene.render.resolution_x = 960
    scene.render.resolution_y = 600
    scene.render.filepath = preview
    bpy.ops.render.render(write_still=True)
    print(f"[Cab] пульт: ~{tris} треугольников")


main()

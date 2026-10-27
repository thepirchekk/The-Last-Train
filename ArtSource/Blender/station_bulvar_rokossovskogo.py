"""
Станция «Бульвар Рокоссовского» (Сокольническая линия, 1990): колонная мелкого заложения, островная платформа.
Строит модульную секцию 6 м (одна пара колонн) и торец зала, рендерит превью и экспортирует FBX в Unity.

Запуск:  blender -b --python station_bulvar_rokossovskogo.py -- <папка_fbx> <папка_превью>

Система координат Blender: X вправо, Y вперёд по ходу поезда, Z вверх. При экспорте FBX ось Y становится Unity Z.
Ноль — центр «нашего» пути (по нему идёт поезд игрока) на уровне пола вагона = верх платформы.
Платформа слева от поезда (на красной ветке все платформы слева), второй путь — за платформой.
"""

import math
import os
import sys

import bpy
import bmesh

# ---------- Размеры (м) ----------
SECTION = 6.0            # шаг колонн вдоль платформы
PLATFORM_EDGE = 1.45     # от оси пути до края платформы (как в Phase5RouteBuilder)
PLATFORM_W = 10.0        # ширина островной платформы
COLUMN = 0.9             # сечение колонны
COLUMN_INSET = 2.3       # от края платформы до оси колонны
CEIL_NAVE = 4.3          # потолок центрального нефа
CEIL_SIDE = 4.0          # ребристый потолок над краем платформы и путями
TRACK_WALL = 2.4         # от оси пути до путевой стены
RAIL_TOP = -0.92         # верх рельса ниже пола вагона
TRACK_BED = -1.1

LEFT_EDGE = -PLATFORM_EDGE
RIGHT_EDGE = -(PLATFORM_EDGE + PLATFORM_W)
FAR_TRACK = RIGHT_EDGE - PLATFORM_EDGE          # ось второго пути
COL_A = LEFT_EDGE - COLUMN_INSET                # ряд колонн у нашего пути
COL_B = RIGHT_EDGE + COLUMN_INSET               # ряд у второго пути
WALL_NEAR = TRACK_WALL                          # наша путевая стена (справа от поезда)
WALL_FAR = FAR_TRACK - TRACK_WALL


def args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    here = os.path.dirname(os.path.abspath(__file__))
    fbx_dir = argv[0] if len(argv) > 0 else os.path.join(here, "out")
    preview_dir = argv[1] if len(argv) > 1 else os.path.join(here, "out")
    os.makedirs(fbx_dir, exist_ok=True)
    os.makedirs(preview_dir, exist_ok=True)
    return fbx_dir, preview_dir


# ---------- Материалы ----------
# Имена совпадают с тем, что будет в Unity: их легко переназначить на URP-материалы проекта.
MATERIALS = {
    "M_BR_Marble": ((0.86, 0.85, 0.80), 0.0, 0.35, None),
    "M_BR_FloorGranite": ((0.55, 0.50, 0.42), 0.0, 0.35, None),
    "M_BR_DarkGranite": ((0.22, 0.22, 0.23), 0.0, 0.5, None),
    "M_BR_EdgeLine": ((0.9, 0.88, 0.82), 0.0, 0.4, None),
    "M_BR_CorrugatedGold": ((0.62, 0.55, 0.24), 0.85, 0.45, None),
    # Свод нефа на фото светлый и будто светится: отражённый свет ламп, задаём слабой эмиссией.
    "M_BR_CeilingPanel": ((0.88, 0.86, 0.80), 0.3, 0.6, (0.95, 0.92, 0.85, 0.6)),
    "M_BR_CeilingRibbed": ((0.36, 0.36, 0.37), 0.6, 0.4, None),
    "M_BR_Beam": ((0.10, 0.10, 0.11), 0.2, 0.3, None),
    "M_BR_Lamp": ((1.0, 1.0, 0.97), 0.0, 0.5, (1.0, 0.98, 0.93, 6.0)),
    "M_BR_SignBrown": ((0.20, 0.13, 0.09), 0.0, 0.4, None),
    "M_BR_TrackBed": ((0.12, 0.11, 0.10), 0.0, 0.1, None),
    "M_BR_Rail": ((0.45, 0.45, 0.47), 0.9, 0.5, None),
}


def make_materials():
    result = {}
    for name, (color, metallic, roughness, emission) in MATERIALS.items():
        mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if emission:
            bsdf.inputs["Emission Color"].default_value = (*emission[:3], 1.0)
            bsdf.inputs["Emission Strength"].default_value = emission[3]
        result[name] = mat
    return result


# ---------- Геометрия ----------

def new_object(name, mesh, collection):
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    return obj


def box(bm, mat_index, x0, x1, y0, y1, z0, z1):
    """Параллелепипед по границам; грани получают индекс материала."""
    verts = [bm.verts.new(v) for v in (
        (x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
        (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1))]
    faces = ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7))
    for f in faces:
        face = bm.faces.new([verts[i] for i in f])
        face.material_index = mat_index


def corrugated_wall(bm, mat_index, x, y0, y1, z0, z1, facing, period=0.18, depth=0.035):
    """Гофрированный лист: вертикальные волны вдоль Y. facing = +1 — лицо к +X."""
    steps = max(2, int(round((y1 - y0) / (period / 4))))
    bottom, top = [], []
    for i in range(steps + 1):
        y = y0 + (y1 - y0) * i / steps
        dx = depth * math.sin(2 * math.pi * (y - y0) / period)
        bottom.append(bm.verts.new((x + dx, y, z0)))
        top.append(bm.verts.new((x + dx, y, z1)))
    for i in range(steps):
        quad = [bottom[i], bottom[i + 1], top[i + 1], top[i]] if facing > 0 else [bottom[i + 1], bottom[i], top[i], top[i + 1]]
        bm.faces.new(quad).material_index = mat_index


def build_section(mats, collection):
    names = list(mats.keys())
    idx = {n: i for i, n in enumerate(names)}
    mesh = bpy.data.meshes.new("BR_Section_6m")
    bm = bmesh.new()
    y0, y1 = 0.0, SECTION

    # Платформа: светлый гранит, тёмные продольные полосы, светлая линия у края, торец платформы над путями.
    box(bm, idx["M_BR_FloorGranite"], RIGHT_EDGE, LEFT_EDGE, y0, y1, -1.1, 0.0)
    for edge, inward in ((LEFT_EDGE, -1), (RIGHT_EDGE, 1)):
        box(bm, idx["M_BR_EdgeLine"], min(edge, edge + inward * 0.25), max(edge, edge + inward * 0.25), y0, y1, 0.0, 0.004)
        stripe = edge + inward * 1.4
        box(bm, idx["M_BR_DarkGranite"], min(stripe, stripe + inward * 0.35), max(stripe, stripe + inward * 0.35), y0, y1, 0.0, 0.004)
    for col_x in (COL_A, COL_B):
        box(bm, idx["M_BR_DarkGranite"], col_x - 0.75, col_x + 0.75, y0, y1, 0.0, 0.003)

    # Колонны посередине секции.
    yc = SECTION * 0.5
    for col_x in (COL_A, COL_B):
        box(bm, idx["M_BR_Marble"], col_x - COLUMN / 2, col_x + COLUMN / 2, yc - COLUMN / 2, yc + COLUMN / 2, 0.0, CEIL_SIDE)

    # Потолок нефа (светлый) и тёмные балки над рядами колонн.
    box(bm, idx["M_BR_CeilingPanel"], COL_B + 0.45, COL_A - 0.45, y0, y1, CEIL_NAVE, CEIL_NAVE + 0.1)
    for col_x in (COL_A, COL_B):
        box(bm, idx["M_BR_Beam"], col_x - 0.6, col_x + 0.6, y0, y1, CEIL_SIDE - 0.05, CEIL_NAVE + 0.1)

    # Ребристый потолок над краями платформы и путями, светильники вдоль путей.
    for x_from, x_to in ((COL_A + 0.6, WALL_NEAR), (WALL_FAR, COL_B - 0.6)):
        box(bm, idx["M_BR_CeilingRibbed"], x_from, x_to, y0, y1, CEIL_SIDE + 0.25, CEIL_SIDE + 0.3)
        x = x_from
        while x < x_to - 0.1:
            box(bm, idx["M_BR_CeilingRibbed"], x, x + 0.04, y0, y1, CEIL_SIDE + 0.08, CEIL_SIDE + 0.25)
            x += 0.2
    for lamp_x in (COL_A + 1.6, 0.9, FAR_TRACK - 0.9, COL_B - 1.6):
        box(bm, idx["M_BR_Lamp"], lamp_x - 0.08, lamp_x + 0.08, y0 + 0.4, y1 - 0.4, CEIL_SIDE + 0.03, CEIL_SIDE + 0.08)

    # Путевые стены: гранитный цоколь и золотистый гофр.
    for wall_x, facing in ((WALL_NEAR, -1), (WALL_FAR, 1)):
        box(bm, idx["M_BR_DarkGranite"], min(wall_x, wall_x + facing * -0.3), max(wall_x, wall_x + facing * -0.3), y0, y1, TRACK_BED, 0.6)
        corrugated_wall(bm, idx["M_BR_CorrugatedGold"], wall_x + facing * 0.02, y0, y1, 0.6, CEIL_SIDE + 0.3, facing)

    # Путевое полотно и рельсы обоих путей.
    for track_x in (0.0, FAR_TRACK):
        box(bm, idx["M_BR_TrackBed"], track_x - PLATFORM_EDGE, track_x + PLATFORM_EDGE, y0, y1, TRACK_BED - 0.2, TRACK_BED)
        for rail in (-0.76, 0.76):
            box(bm, idx["M_BR_Rail"], track_x + rail - 0.035, track_x + rail + 0.035, y0, y1, RAIL_TOP - 0.15, RAIL_TOP)

    bm.to_mesh(mesh)
    bm.free()
    for mat in mats.values():
        mesh.materials.append(mat)
    obj = new_object("BR_Section_6m", mesh, collection)
    return obj


def build_sign(mats, collection):
    """Брус для названия станции; сам текст ставит Unity из конфига станции."""
    mesh = bpy.data.meshes.new("BR_NameBar")
    bm = bmesh.new()
    box(bm, 0, -0.03, 0.0, -3.0, 3.0, -0.14, 0.14)
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(mats["M_BR_SignBrown"])
    obj = new_object("BR_NameBar", mesh, collection)
    obj.location = (WALL_NEAR - 0.06, SECTION * 0.5, 2.6)
    return obj


# ---------- Превью ----------

def preview(section, sign, preview_dir):
    scene = bpy.context.scene
    # Длинный зал для кадра «как на фото»: копии секции вдоль Y.
    for i in range(1, 16):
        copy = section.copy()
        copy.location.y = i * SECTION
        scene.collection.objects.link(copy)
    sign_copy = sign.copy()
    sign_copy.location.y = 2 * SECTION + SECTION * 0.5
    scene.collection.objects.link(sign_copy)

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.lens = 22
    cam = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = ((LEFT_EDGE + RIGHT_EDGE) * 0.5, -2.0, 1.65)
    cam.rotation_euler = (math.radians(90), 0, 0)
    scene.camera = cam

    world = bpy.data.worlds.new("Dark")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.01, 0.01, 0.012, 1)
    scene.world = world
    for i in range(0, 16, 2):
        light_data = bpy.data.lights.new(f"Fill{i}", "AREA")
        light_data.energy = 900
        light_data.size = 6
        light = bpy.data.objects.new(f"Fill{i}", light_data)
        light.location = ((LEFT_EDGE + RIGHT_EDGE) * 0.5, i * SECTION + 3, CEIL_NAVE - 0.2)
        scene.collection.objects.link(light)

    scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items} else "BLENDER_EEVEE"
    scene.render.resolution_x = 960
    scene.render.resolution_y = 720
    scene.render.filepath = os.path.join(preview_dir, "bulvar_rokossovskogo_preview.png")
    bpy.ops.render.render(write_still=True)

    # Второй кадр: путевая стена с брусом названия.
    cam.location = (WALL_NEAR - 4.0, 2 * SECTION + SECTION * 0.5, 1.8)
    cam.rotation_euler = (math.radians(90), 0, math.radians(-90))
    scene.render.filepath = os.path.join(preview_dir, "bulvar_rokossovskogo_wall.png")
    bpy.ops.render.render(write_still=True)


def export(objects, fbx_dir):
    # Импорт FBX в Unity зеркалит X и переворачивает Y в −Z. Поворот на 180° вокруг Z до экспорта это компенсирует:
    # в Unity платформа остаётся слева от пути (−X), секция идёт вперёд по +Z.
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    for obj in objects:
        obj.rotation_euler.z += math.pi
        obj.location.x, obj.location.y = -obj.location.x, -obj.location.y
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=False)
    path = os.path.join(fbx_dir, "BulvarRokossovskogo.fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="Y", axis_up="Z", bake_space_transform=True, mesh_smooth_type="FACE", use_mesh_modifiers=True)
    print("[Station] FBX:", path)
    for obj in objects:
        obj.rotation_euler.z += math.pi
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=False)


def main():
    fbx_dir, preview_dir = args()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    collection = bpy.data.collections.new("BulvarRokossovskogo")
    bpy.context.scene.collection.children.link(collection)
    mats = make_materials()
    section = build_section(mats, collection)
    sign = build_sign(mats, collection)
    export([section, sign], fbx_dir)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(os.path.dirname(os.path.abspath(__file__)), "bulvar_rokossovskogo.blend"))
    preview(section, sign, preview_dir)
    tris = sum(len(p.vertices) - 2 for p in section.data.polygons)
    print(f"[Station] секция: {len(section.data.polygons)} граней, ~{tris} треугольников")


main()

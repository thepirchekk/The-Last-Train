"""
Станции Сокольнической линии по фотографиям. Каждая функция строит секцию зала (повторяется вдоль пути)
и брус/плиту для названия; общая логика — в metro_kit.py.

Запуск всех станций:   blender -b --python metro_stations.py -- <Assets/_Project/Art/Stations> <папка_превью> [ключи...]
"""

import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import metro_kit as kit  # noqa: E402
from metro_kit import Mesh, Materials, PLATFORM_EDGE, NEAR_WALL, TRACK_BED  # noqa: E402


def common(m):
    return {
        "bed": m.add("TrackBed", (0.11, 0.10, 0.09), 0.0, 0.95),
        "rail": m.add("Rail", (0.45, 0.45, 0.47), 0.9, 0.5),
    }


def sign_bar(m, collection, name_mat, x_face, y_mid, z, height, length, thickness=0.05):
    bar = Mesh("NameBar", m)
    bar.box(name_mat, x_face - thickness, x_face, y_mid - length / 2, y_mid + length / 2, z - height / 2, z + height / 2)
    return bar.build(collection)


# ---------- Черкизовская: однопролётный свод, бронзовые ламели с арочными рёбрами ----------

def cherkizovskaya(m, col):
    L = 6.0
    mats = common(m)
    slats = m.add("Slats", (0.55, 0.45, 0.32), 0.7, 0.45, texture={"kind": "stripes", "color": [0.58, 0.48, 0.34], "n": 24, "horizontal": True}, tile=1.0)
    rib = m.add("Rib", (0.5, 0.38, 0.22), 0.85, 0.35)
    plaster = m.add("Vault", (0.86, 0.85, 0.82), 0.0, 0.7, emission=(0.9, 0.88, 0.84, 0.15))
    floor = m.add("Floor", (0.6, 0.57, 0.52), 0.0, 0.45, texture={"kind": "granite", "color": [0.62, 0.59, 0.54], "speck": [0.35, 0.33, 0.3], "tiles": 2}, tile=1.6)
    dark = m.add("DarkGranite", (0.25, 0.25, 0.26), 0.0, 0.4, texture={"kind": "granite", "color": [0.3, 0.3, 0.31], "speck": [0.15, 0.15, 0.15], "tiles": 2}, tile=1.2)
    edge = m.add("Edge", (0.75, 0.73, 0.68), 0.0, 0.5)
    sign = m.add("SignBrown", (0.25, 0.18, 0.12), 0.3, 0.5)

    W = 10.0
    x_near, x_far = -PLATFORM_EDGE, -(PLATFORM_EDGE + W)
    xc = (x_near + x_far) / 2
    hw = NEAR_WALL - xc
    far_track = x_far - PLATFORM_EDGE
    s = Mesh("Section", m)
    kit.platform(s, L, x_near, x_far, floor, edge, stripes=[(0.8, 0.25, dark)])
    s.box(dark, xc - 1.6, xc + 1.6, 1.0, 1.25, 0.0, 0.003)
    kit.tracks(s, mats, L, [0.0, far_track])
    z_spring, rise = 0.5, 5.0
    # Гранитный цоколь под сводом с обеих сторон.
    for x_face, facing in ((NEAR_WALL, -1), (xc - hw, 1)):
        kit.flat_wall(s, x_face, facing, L, TRACK_BED, z_spring, dark)
    s.vault(0, L, xc, hw, z_spring, rise, segments=24,
            material_of=lambda t: slats if t < math.radians(52) or t > math.radians(128) else plaster)
    for t0, t1 in ((0.0, math.radians(52)), (math.radians(128), math.pi)):
        s.arch_rib(rib, 0.15, xc, hw, z_spring, rise, t0, t1, depth=0.1, width=0.18)
    sec = s.build(col)
    sign_z = 2.2
    t = math.asin((sign_z - z_spring) / rise)
    wall_x = xc + hw * math.cos(t)
    bar = sign_bar(m, col, sign, wall_x - 0.08, L / 2, sign_z, 0.32, 4.6)
    meta = {"sectionLength": L, "farWall": round(xc - hw, 2), "hallTop": z_spring + rise + 0.2,
            "sign": {"textX": round(wall_x - 0.16, 2), "y": sign_z, "characterSize": 0.05, "color": [0.95, 0.78, 0.3], "upper": True, "lineBreak": False}}
    meta["endMaterial"] = plaster
    meta["mosaic"] = True
    return sec, bar, meta, {"camera_x": xc, "lights_x": [xc, xc - 3, xc + 3], "light_z": 4.5}


# ---------- Преображенская площадь: колонны из зелёного мрамора, балочный потолок, белые ребристые стены ----------

def preobrazhenskaya(m, col):
    L = 4.0
    mats = common(m)
    green = m.add("GreenMarble", (0.2, 0.28, 0.24), 0.0, 0.25, texture={"kind": "marble", "color": [0.2, 0.3, 0.25], "vein": [0.08, 0.12, 0.1], "freq": 3, "blocks": 2}, tile=1.2)
    white = m.add("WhitePanels", (0.88, 0.88, 0.86), 0.0, 0.6, texture={"kind": "stripes", "color": [0.9, 0.9, 0.88], "n": 10, "horizontal": False}, tile=1.5)
    ceiling = m.add("Ceiling", (0.85, 0.85, 0.83), 0.0, 0.7, emission=(0.9, 0.9, 0.88, 0.12))
    floor = m.add("Floor", (0.45, 0.45, 0.45), 0.0, 0.4, texture={"kind": "granite", "color": [0.46, 0.46, 0.47], "speck": [0.3, 0.3, 0.3], "tiles": 2}, tile=1.5)
    red = m.add("RedGranite", (0.5, 0.2, 0.15), 0.0, 0.4, texture={"kind": "granite", "color": [0.55, 0.22, 0.16], "speck": [0.3, 0.1, 0.08]}, tile=1.0)
    black = m.add("BlackBand", (0.05, 0.05, 0.05), 0.0, 0.3)
    base = m.add("ColumnBase", (0.85, 0.82, 0.75), 0.0, 0.5)
    edge = m.add("Edge", (0.8, 0.72, 0.45), 0.0, 0.5)
    lamp = m.add("Lamp", (1, 1, 1), 0.0, 0.5, emission=(1.0, 0.98, 0.94, 5.0))
    plaque = m.add("SignGreen", (0.1, 0.17, 0.14), 0.2, 0.5)

    W = 10.0
    x_near, x_far = -PLATFORM_EDGE, -(PLATFORM_EDGE + W)
    far_track = x_far - PLATFORM_EDGE
    far_wall = far_track - NEAR_WALL
    col_a, col_b = x_near - 2.3, x_far + 2.3
    s = Mesh("Section", m)
    kit.platform(s, L, x_near, x_far, floor, edge, stripes=[(1.3, 0.35, red)])
    for cx in (col_a, col_b):
        s.box(red, cx - 0.8, cx + 0.8, 0, L, 0.0, 0.003)
        s.box(base, cx - 0.55, cx + 0.55, L / 2 - 0.55, L / 2 + 0.55, 0.0, 0.12)
        s.box(green, cx - 0.4, cx + 0.4, L / 2 - 0.4, L / 2 + 0.4, 0.12, 4.0)
        s.box(ceiling, cx - 0.5, cx + 0.5, 0, L, 3.85, 4.4)
    kit.tracks(s, mats, L, [0.0, far_track])
    # Потолок с поперечными балками (кессоны) по всей ширине зала.
    s.box(ceiling, far_wall, NEAR_WALL, 0, L, 4.4, 4.5)
    for y in (0.0, L / 2):
        s.box(ceiling, far_wall, NEAR_WALL, y, y + 0.35, 4.05, 4.4)
    for x in (col_a - 2.6, col_b + 2.6):
        s.box(lamp, x - 0.12, x + 0.12, 0.6, L - 0.6, 4.3, 4.38)
    for x_face, facing in ((NEAR_WALL, -1), (far_wall, 1)):
        kit.flat_wall(s, x_face, facing, L, TRACK_BED, -0.2, black)
        kit.flat_wall(s, x_face, facing, L, -0.2, 0.2, black)
        kit.flat_wall(s, x_face, facing, L, 0.2, 4.5, white)
    sec = s.build(col)
    bar = sign_bar(m, col, plaque, NEAR_WALL - 0.02, L / 2, 2.35, 0.75, 3.8)
    meta = {"sectionLength": L, "farWall": far_wall, "hallTop": 4.6,
            "sign": {"textX": NEAR_WALL - 0.1, "y": 2.35, "characterSize": 0.04, "color": [0.82, 0.82, 0.78], "upper": True, "lineBreak": True}}
    meta["endMaterial"] = white
    return sec, bar, meta, {"camera_x": (col_a + col_b) / 2, "lights_x": [col_a - 2.5, (col_a + col_b) / 2, col_b + 2.5], "light_z": 3.9}


# ---------- Сокольники: серо-голубые колонны, кессонный потолок, кремовая плитка, шахматный пол ----------

def sokolniki(m, col):
    L = 4.0
    mats = common(m)
    marble = m.add("BlueMarble", (0.5, 0.52, 0.56), 0.0, 0.25, texture={"kind": "marble", "color": [0.62, 0.64, 0.68], "vein": [0.25, 0.27, 0.32], "freq": 2, "turb": 3.5, "blocks": 2}, tile=1.1)
    tiles = m.add("CreamTiles", (0.9, 0.87, 0.72), 0.0, 0.15, texture={"kind": "tiles", "color": [0.9, 0.87, 0.72], "grout": [0.6, 0.58, 0.5], "n": 6, "jitter": 0.04, "accents": [[0.015, [0.3, 0.55, 0.62]]], "gloss_noise": True}, tile=0.9)
    dado = m.add("BlueTiles", (0.1, 0.12, 0.2), 0.0, 0.2, texture={"kind": "tiles", "color": [0.1, 0.12, 0.22], "grout": [0.05, 0.05, 0.08], "n": 6, "jitter": 0.08}, tile=0.9)
    ceiling = m.add("Ceiling", (0.88, 0.88, 0.86), 0.0, 0.7, emission=(0.9, 0.9, 0.88, 0.1))
    floor = m.add("Checker", (0.35, 0.35, 0.36), 0.0, 0.35, texture={"kind": "checker", "c1": [0.12, 0.12, 0.13], "c2": [0.5, 0.5, 0.52], "n": 2}, tile=1.6)
    edge = m.add("Edge", (0.85, 0.83, 0.75), 0.0, 0.5)
    base = m.add("ColumnBase", (0.88, 0.86, 0.8), 0.0, 0.5)
    lamp = m.add("Lamp", (1, 1, 1), 0.0, 0.5, emission=(1.0, 0.98, 0.94, 5.0))
    plate = m.add("SignBlack", (0.03, 0.03, 0.03), 0.2, 0.4)

    W = 10.0
    x_near, x_far = -PLATFORM_EDGE, -(PLATFORM_EDGE + W)
    far_track = x_far - PLATFORM_EDGE
    far_wall = far_track - NEAR_WALL
    col_a, col_b = x_near - 2.4, x_far + 2.4
    s = Mesh("Section", m)
    kit.platform(s, L, x_near, x_far, floor, edge, stripes=[(0.5, 0.4, floor)])
    for cx in (col_a, col_b):
        s.box(base, cx - 0.62, cx + 0.62, L / 2 - 0.62, L / 2 + 0.62, 0.0, 0.02)
        s.box(marble, cx - 0.45, cx + 0.45, L / 2 - 0.45, L / 2 + 0.45, 0.0, 3.6)
        s.box(base, cx - 0.55, cx + 0.55, L / 2 - 0.55, L / 2 + 0.55, 3.6, 3.85)
    kit.tracks(s, mats, L, [0.0, far_track])
    # Кессоны: сетка балок под плоским потолком.
    s.box(ceiling, far_wall, NEAR_WALL, 0, L, 4.4, 4.5)
    for y in (0.0, L / 2):
        s.box(ceiling, far_wall, NEAR_WALL, y - 0.12, y + 0.12, 3.85, 4.4)
    x = far_wall
    while x < NEAR_WALL:
        s.box(ceiling, x - 0.12, x + 0.12, 0, L, 3.85, 4.4)
        x += 2.0
    for xl in (col_a - 2.3, col_b + 2.3):
        s.box(lamp, xl - 0.1, xl + 0.1, 0.5, L - 0.5, 3.7, 3.8)
    for x_face, facing in ((NEAR_WALL, -1), (far_wall, 1)):
        kit.flat_wall(s, x_face, facing, L, TRACK_BED, 1.0, dado)
        kit.flat_wall(s, x_face, facing, L, 1.0, 4.5, tiles)
    sec = s.build(col)
    bar = sign_bar(m, col, plate, NEAR_WALL - 0.02, L / 2, 2.0, 0.32, 3.3)
    meta = {"sectionLength": L, "farWall": far_wall, "hallTop": 4.6,
            "sign": {"textX": NEAR_WALL - 0.1, "y": 2.0, "characterSize": 0.045, "color": [0.95, 0.95, 0.92], "upper": True, "lineBreak": False}}
    meta["endMaterial"] = tiles
    return sec, bar, meta, {"camera_x": (col_a + col_b) / 2, "lights_x": [col_a - 2.3, (col_a + col_b) / 2, col_b + 2.3], "light_z": 3.5}


# ---------- Красносельская: один ряд колонн, круглые кессоны, охристая плитка между пилястрами ----------

def krasnoselskaya(m, col):
    L = 6.0
    mats = common(m)
    pink = m.add("PinkMarble", (0.65, 0.5, 0.38), 0.0, 0.3, texture={"kind": "marble", "color": [0.72, 0.58, 0.44], "vein": [0.5, 0.3, 0.22], "freq": 2, "blocks": 2}, tile=1.0)
    ochre = m.add("OchreTiles", (0.78, 0.6, 0.25), 0.0, 0.15, texture={"kind": "tiles", "color": [0.8, 0.62, 0.27], "grout": [0.55, 0.42, 0.2], "n": 8, "jitter": 0.07, "gloss_noise": True}, tile=1.2)
    brown = m.add("BrownTiles", (0.3, 0.18, 0.1), 0.0, 0.2, texture={"kind": "tiles", "color": [0.32, 0.2, 0.11], "grout": [0.15, 0.1, 0.06], "n": 8, "jitter": 0.12}, tile=1.2)
    grey = m.add("GreyMarble", (0.45, 0.45, 0.45), 0.0, 0.4, texture={"kind": "granite", "color": [0.47, 0.47, 0.47], "speck": [0.3, 0.3, 0.3]}, tile=1.0)
    ceiling = m.add("Ceiling", (0.88, 0.87, 0.84), 0.0, 0.75, emission=(0.9, 0.88, 0.85, 0.1))
    floor = m.add("Floor", (0.75, 0.72, 0.66), 0.0, 0.4, texture={"kind": "granite", "color": [0.78, 0.75, 0.68], "speck": [0.6, 0.55, 0.5], "tiles": 2}, tile=1.6)
    red = m.add("RedGranite", (0.55, 0.3, 0.25), 0.0, 0.4, texture={"kind": "granite", "color": [0.58, 0.32, 0.26], "speck": [0.35, 0.15, 0.12]}, tile=1.0)
    edge = m.add("Edge", (0.85, 0.83, 0.78), 0.0, 0.5)
    lamp = m.add("Lamp", (1, 1, 1), 0.0, 0.5, emission=(1.0, 0.98, 0.94, 4.0))
    plate = m.add("SignBlack", (0.03, 0.03, 0.03), 0.2, 0.4)

    W = 9.0
    x_near, x_far = -PLATFORM_EDGE, -(PLATFORM_EDGE + W)
    far_track = x_far - PLATFORM_EDGE
    far_wall = far_track - NEAR_WALL
    xc = (x_near + x_far) / 2
    s = Mesh("Section", m)
    kit.platform(s, L, x_near, x_far, floor, edge, stripes=[(1.0, 0.35, red)])
    s.box(red, xc - 0.9, xc + 0.9, L / 2 - 0.9, L / 2 + 0.9, 0.0, 0.003)
    s.prism(pink, xc, L / 2, 0.42, 0.0, 3.9, segments=8)
    s.prism(grey, xc, L / 2, 0.5, 0.0, 0.15, segments=8)
    s.prism(grey, xc, L / 2, 0.55, 3.9, 4.1, segments=12)
    kit.tracks(s, mats, L, [0.0, far_track])
    s.box(ceiling, far_wall, NEAR_WALL, 0, L, 4.1, 4.2)
    s.box(ceiling, xc - 0.5, xc + 0.5, 0, L, 3.95, 4.1)
    for x in ((xc + NEAR_WALL) / 2, (xc + far_wall) / 2):
        s.prism(ceiling, x, L / 2, 2.2, 4.04, 4.1, segments=24, cap=True)
        s.box(lamp, x - 0.05, x + 0.05, 0.3, 1.5, 4.0, 4.06)
    for x_face, facing in ((NEAR_WALL, -1), (far_wall, 1)):
        kit.flat_wall(s, x_face, facing, L, TRACK_BED, 0.8, brown)
        kit.flat_wall(s, x_face, facing, L, 0.8, 1.05, grey)
        kit.flat_wall(s, x_face, facing, L, 1.05, 3.75, ochre)
        kit.flat_wall(s, x_face, facing, L, 3.75, 4.2, ceiling)
        s.box(grey, x_face, x_face + facing * 0.12, 0, 0.6, 0.8, 3.75)
    sec = s.build(col)
    bar = sign_bar(m, col, plate, NEAR_WALL - 0.02, L / 2, 2.1, 0.3, 3.4)
    meta = {"sectionLength": L, "farWall": far_wall, "hallTop": 4.3,
            "sign": {"textX": NEAR_WALL - 0.1, "y": 2.1, "characterSize": 0.042, "color": [0.95, 0.95, 0.92], "upper": True, "lineBreak": False}}
    meta["endMaterial"] = ochre
    return sec, bar, meta, {"camera_x": xc - 2.2, "lights_x": [xc - 2.5, xc + 2.5], "light_z": 3.6}


# ---------- Пилонная станция глубокого заложения (общая для Красных ворот, Чистых прудов, Комсомольской) ----------

def pylon_station(m, col, L, platform_w, pylon_len, pylon_th, hall_w, mats_cfg, arcade=False):
    mats = common(m)
    x_near = -PLATFORM_EDGE
    pyl_near = x_near - platform_w               # лицо пилонов со стороны платформы
    pyl_far = pyl_near - pylon_th                # лицо пилонов со стороны центрального зала
    hall_c = pyl_far - hall_w / 2
    pyl2_near = pyl_far - hall_w
    pyl2_far = pyl2_near - pylon_th
    x_far = pyl2_far - platform_w
    far_track = x_far - PLATFORM_EDGE
    far_wall = far_track - NEAR_WALL
    s = Mesh("Section", m)
    # Пол: платформы и центральный зал одним полом.
    kit.platform(s, L, x_near, x_far, mats_cfg["floor"], mats_cfg["edge"], stripes=mats_cfg.get("stripes", []))
    kit.tracks(s, mats, L, [0.0, far_track])
    opening_top = mats_cfg.get("opening_top", 3.0)
    spring = opening_top - (L - pylon_len) / 2
    for a, b in ((pyl_near, pyl_far), (pyl2_far, pyl2_near)):
        if arcade:
            cx = (a + b) / 2
            s.prism(mats_cfg["pylon"], cx, 0.0, pylon_th / 2, 0.0, spring, segments=8)
            s.prism(mats_cfg["pylon"], cx, L, pylon_th / 2, 0.0, spring, segments=8)
            s.box(mats_cfg["trim"], cx - pylon_th * 0.65, cx + pylon_th * 0.65, -0.45, 0.45, spring - 0.3, spring)
            s.box(mats_cfg["trim"], cx - pylon_th * 0.65, cx + pylon_th * 0.65, L - 0.45, L + 0.45, spring - 0.3, spring)
            s.arch_wall(mats_cfg["wall_top"], max(a, b), min(a, b), 0.0, L, spring, mats_cfg["wall_top_z"])
        else:
            # Пилон по центру секции, проём с аркой — на стыке секций.
            y0, y1 = (L - pylon_len) / 2, (L + pylon_len) / 2
            s.box(mats_cfg["pylon"], a, b, y0, y1, 0.0, opening_top)
            s.box(mats_cfg["trim"], a + (0.05 if a > b else -0.05), b - (0.05 if a > b else -0.05), y0 - 0.05, y1 + 0.05, 0.0, 0.18)
            niche = mats_cfg.get("niche")
            if niche:
                for face in (a, b):
                    out = 1 if face == max(a, b) else -1
                    s.box(niche, face + out * 0.01, face - out * 0.12, (y0 + y1) / 2 - 0.55, (y0 + y1) / 2 + 0.55, 0.3, 2.3)
            s.arch_wall(mats_cfg["wall_top"], max(a, b), min(a, b), -(L - pylon_len) / 2 + 0.0, (L - pylon_len) / 2, spring, mats_cfg["wall_top_z"])
            s.box(mats_cfg["wall_top"], a, b, y0, y1, opening_top, mats_cfg["wall_top_z"])
    # Своды: боковые над путём и платформой, центральный над залом.
    side_hw = (NEAR_WALL - pyl_near) / 2
    side_c = NEAR_WALL - side_hw
    z_side = mats_cfg["side_spring"]
    vault_mat = mats_cfg["vault"]
    side_mat = mats_cfg.get("side_vault", vault_mat)
    s.vault(0, L, side_c, side_hw, z_side, mats_cfg["side_rise"], segments=12, material_of=lambda t: side_mat)
    s.vault(0, L, far_wall + side_hw, side_hw, z_side, mats_cfg["side_rise"], segments=12, material_of=lambda t: side_mat)
    z_hall = mats_cfg["wall_top_z"]
    s.vault(0, L, hall_c, hall_w / 2 + pylon_th * 0.2, z_hall, mats_cfg["hall_rise"], segments=18, material_of=lambda t: vault_mat)
    # Путевые стены.
    for x_face, facing in ((NEAR_WALL, -1), (far_wall, 1)):
        kit.flat_wall(s, x_face, facing, L, TRACK_BED, mats_cfg["dado_top"], mats_cfg["dado"])
        kit.flat_wall(s, x_face, facing, L, mats_cfg["dado_top"], z_side, mats_cfg["track_wall"])
        band = mats_cfg.get("band")
        if band:
            s.box(band, x_face + facing * 0.01, x_face + facing * 0.03, 0, L, 2.2, 2.75)
    for extra in mats_cfg.get("extras", []):
        extra(s, L, hall_c, z_hall + mats_cfg["hall_rise"])
    sec = s.build(col)
    return sec, far_wall, hall_c, z_hall + mats_cfg["hall_rise"]


def krasnye_vorota(m, col):
    L = 6.5
    lamp = m.add("Lamp", (1, 1, 1), 0.0, 0.4, emission=(1.0, 0.97, 0.9, 6.0))
    cfg = {
        "floor": m.add("Checker", (0.6, 0.45, 0.4), 0.0, 0.35, texture={"kind": "checker", "c1": [0.55, 0.3, 0.25], "c2": [0.82, 0.76, 0.62], "n": 4}, tile=2.4),
        "edge": m.add("Edge", (0.85, 0.8, 0.7), 0.0, 0.5),
        "pylon": m.add("RedMarble", (0.45, 0.17, 0.12), 0.0, 0.2, texture={"kind": "marble", "color": [0.5, 0.2, 0.14], "vein": [0.25, 0.08, 0.06], "freq": 2, "turb": 3}, tile=1.5),
        "trim": m.add("BlackMarble", (0.05, 0.05, 0.05), 0.0, 0.25),
        "niche": m.add("NicheGranite", (0.25, 0.27, 0.22), 0.0, 0.5, texture={"kind": "granite", "color": [0.27, 0.29, 0.24], "speck": [0.15, 0.15, 0.12]}, tile=1.0),
        "wall_top": m.add("Plaster", (0.86, 0.85, 0.8), 0.0, 0.75),
        "vault": m.add("Coffers", (0.86, 0.85, 0.8), 0.0, 0.75, texture={"kind": "hex", "color": [0.88, 0.87, 0.82], "line": [0.6, 0.58, 0.54]}, tile=2.0),
        "side_vault": m.add("SideVault", (0.85, 0.84, 0.8), 0.0, 0.75),
        "track_wall": m.add("WhiteTiles", (0.85, 0.86, 0.82), 0.0, 0.2, texture={"kind": "tiles", "color": [0.86, 0.87, 0.83], "grout": [0.7, 0.7, 0.68], "n": 8, "jitter": 0.02}, tile=1.2),
        "dado": m.add("BlackTiles", (0.06, 0.06, 0.07), 0.0, 0.25),
        "dado_top": 0.3, "side_spring": 3.0, "side_rise": 1.4, "wall_top_z": 3.6, "hall_rise": 2.8, "opening_top": 3.0,
        "extras": [lambda s, L, hc, top: [s.sphere(lamp, (hc + dx, L / 2, top - 1.6), 0.28) for dx in (-1.6, 1.6)]
                   + [s.box(lamp, hc + dx - 0.01, hc + dx + 0.01, L / 2 - 0.01, L / 2 + 0.01, top - 1.35, top) for dx in (-1.6, 1.6)]],
    }
    sec, far_wall, hall_c, top = pylon_station(m, col, L, 4.0, 3.6, 2.0, 8.0, cfg)
    bar = sign_bar(m, col, cfg["track_wall"], NEAR_WALL - 0.01, L / 2, 2.2, 0.01, 0.01, thickness=0.01)
    meta = {"sectionLength": L, "farWall": far_wall, "hallTop": top + 0.3,
            "sign": {"textX": NEAR_WALL - 0.04, "y": 2.2, "characterSize": 0.045, "color": [0.15, 0.15, 0.15], "upper": True, "lineBreak": False, "noBar": True}}
    meta["endMaterial"] = cfg["track_wall"]
    return sec, bar, meta, {"camera_x": hall_c, "lights_x": [hall_c - 1.6, hall_c + 1.6, -3.5], "light_z": top - 1.8}


def chistye_prudy(m, col):
    L = 6.5
    cfg = {
        "floor": m.add("Floor", (0.4, 0.3, 0.25), 0.0, 0.35, texture={"kind": "granite", "color": [0.45, 0.34, 0.28], "speck": [0.25, 0.18, 0.15], "tiles": 2}, tile=1.6),
        "edge": m.add("Edge", (0.85, 0.75, 0.45), 0.0, 0.5),
        "stripes": [],
        "pylon": m.add("GreyMarble", (0.55, 0.56, 0.57), 0.0, 0.2, texture={"kind": "marble", "color": [0.66, 0.67, 0.68], "vein": [0.3, 0.31, 0.33], "freq": 1.5, "turb": 3.5, "blocks": 2}, tile=1.4),
        "trim": m.add("BlackGranite", (0.05, 0.05, 0.05), 0.0, 0.3),
        "wall_top": m.add("Plaster", (0.9, 0.9, 0.88), 0.0, 0.75),
        "vault": m.add("Vault", (0.9, 0.9, 0.88), 0.0, 0.7, emission=(0.85, 0.88, 0.92, 0.12)),
        "track_wall": m.add("LightMarble", (0.82, 0.8, 0.74), 0.0, 0.3, texture={"kind": "marble", "color": [0.85, 0.83, 0.77], "vein": [0.6, 0.55, 0.45], "freq": 1, "blocks": 3}, tile=1.6),
        "band": m.add("Meander", (0.55, 0.6, 0.68), 0.0, 0.3, texture={"kind": "meander", "color": [0.82, 0.8, 0.74], "band": [0.45, 0.5, 0.6]}, tile=0.55),
        "dado": m.add("DarkGranite", (0.12, 0.12, 0.13), 0.0, 0.4),
        "dado_top": 0.4, "side_spring": 3.2, "side_rise": 1.5, "wall_top_z": 3.7, "hall_rise": 2.6, "opening_top": 3.0,
    }
    sec, far_wall, hall_c, top = pylon_station(m, col, L, 4.0, 3.8, 1.8, 8.0, cfg)
    bar = sign_bar(m, col, cfg["track_wall"], NEAR_WALL - 0.01, L / 2, 2.45, 0.01, 0.01, thickness=0.01)
    meta = {"sectionLength": L, "farWall": far_wall, "hallTop": top + 0.3,
            "sign": {"textX": NEAR_WALL - 0.05, "y": 2.98, "characterSize": 0.05, "color": [0.16, 0.18, 0.22], "upper": True, "lineBreak": False, "noBar": True}}
    meta["endMaterial"] = cfg["track_wall"]
    return sec, bar, meta, {"camera_x": hall_c, "lights_x": [hall_c, -3.5], "light_z": top - 1.0}


def komsomolskaya(m, col):
    L = 6.0
    lamp = m.add("Chandelier", (1, 0.95, 0.8), 0.6, 0.3, emission=(1.0, 0.92, 0.75, 5.0))
    gold = m.add("Gold", (0.75, 0.6, 0.25), 1.0, 0.3)
    stucco = m.add("Stucco", (0.95, 0.94, 0.9), 0.0, 0.6)
    yellow = m.add("YellowVault", (0.95, 0.8, 0.25), 0.0, 0.6, emission=(1.0, 0.85, 0.3, 0.08))

    def chandelier(s, L, hc, top):
        y = L / 2
        s.box(gold, hc - 0.02, hc + 0.02, y - 0.02, y + 0.02, top - 1.6, top)
        s.prism(gold, hc, y, 0.75, top - 2.2, top - 2.1, segments=12)
        for k in range(8):
            a = 2 * math.pi * k / 8
            s.sphere(lamp, (hc + 0.75 * math.cos(a), y + 0.75 * math.sin(a), top - 2.0), 0.09, segments=6, rings=4)
        s.sphere(lamp, (hc, y, top - 2.3), 0.22)

    def ribs(s, L, hc, top):
        s.arch_rib(stucco, 0.0, hc, 5.6, top - 4.2, 4.2, 0.0, math.pi, depth=0.12, width=0.35, segments=16)

    cfg = {
        "floor": m.add("Floor", (0.6, 0.55, 0.5), 0.0, 0.25, texture={"kind": "granite", "color": [0.62, 0.57, 0.52], "speck": [0.45, 0.4, 0.38], "tiles": 2}, tile=1.6),
        "edge": m.add("Edge", (0.85, 0.82, 0.75), 0.0, 0.5),
        "pylon": m.add("Marble", (0.85, 0.75, 0.6), 0.0, 0.2, texture={"kind": "marble", "color": [0.88, 0.8, 0.66], "vein": [0.7, 0.55, 0.4], "freq": 1.5, "blocks": 3}, tile=1.2),
        "trim": stucco,
        "wall_top": m.add("ArchWall", (0.9, 0.88, 0.82), 0.0, 0.5),
        "vault": yellow,
        "side_vault": m.add("SideVault", (0.92, 0.9, 0.85), 0.0, 0.6),
        "track_wall": m.add("WallMarble", (0.82, 0.78, 0.7), 0.0, 0.25, texture={"kind": "marble", "color": [0.85, 0.82, 0.74], "vein": [0.62, 0.58, 0.5], "freq": 1, "blocks": 3}, tile=1.8),
        "dado": m.add("DarkMarble", (0.2, 0.16, 0.13), 0.0, 0.25),
        "dado_top": 0.5, "side_spring": 3.6, "side_rise": 1.6, "wall_top_z": 5.0, "hall_rise": 4.2, "opening_top": 4.6,
        "extras": [chandelier, ribs],
    }
    sec, far_wall, hall_c, top = pylon_station(m, col, L, 4.0, 0.0, 0.9, 11.2, cfg, arcade=True)
    bar = sign_bar(m, col, cfg["track_wall"], NEAR_WALL - 0.01, L / 2, 2.6, 0.01, 0.01, thickness=0.01)
    meta = {"sectionLength": L, "farWall": far_wall, "hallTop": top + 0.3,
            "sign": {"textX": NEAR_WALL - 0.05, "y": 2.6, "characterSize": 0.05, "color": [0.42, 0.3, 0.1], "upper": True, "lineBreak": False, "noBar": True}}
    meta["endMaterial"] = cfg["track_wall"]
    return sec, bar, meta, {"camera_x": hall_c, "lights_x": [hall_c, -3.0], "light_z": top - 2.5}


# ---------- Лубянка: серо-голубые пилоны с арками, кремовая плитка с жёлтыми вставками ----------

def lubyanka(m, col):
    L = 6.5
    cfg = {
        "floor": m.add("Floor", (0.5, 0.48, 0.46), 0.0, 0.35, texture={"kind": "granite", "color": [0.52, 0.5, 0.48], "speck": [0.35, 0.33, 0.32], "tiles": 2}, tile=1.6),
        "edge": m.add("Edge", (0.85, 0.82, 0.7), 0.0, 0.5),
        "stripes": [(2.6, 0.3, m.add("RedStripe", (0.55, 0.3, 0.25), 0.0, 0.4, texture={"kind": "granite", "color": [0.55, 0.32, 0.26], "speck": [0.35, 0.18, 0.15]}, tile=1.0))],
        "pylon": m.add("GreyMarble", (0.55, 0.57, 0.6), 0.0, 0.25, texture={"kind": "marble", "color": [0.62, 0.64, 0.68], "vein": [0.3, 0.32, 0.36], "freq": 2, "turb": 3.5, "blocks": 3}, tile=1.5),
        "trim": m.add("LightMarble", (0.85, 0.83, 0.78), 0.0, 0.4),
        "wall_top": m.add("Plaster", (0.9, 0.9, 0.88), 0.0, 0.75),
        "vault": m.add("Vault", (0.92, 0.92, 0.9), 0.0, 0.7, emission=(0.9, 0.9, 0.88, 0.12)),
        "track_wall": m.add("CreamTiles", (0.9, 0.88, 0.75), 0.0, 0.15, texture={"kind": "tiles", "color": [0.9, 0.88, 0.76], "grout": [0.62, 0.6, 0.52], "n": 8, "jitter": 0.03, "accents": [[0.02, [0.85, 0.7, 0.25]]], "gloss_noise": True}, tile=1.2),
        "dado": m.add("DarkTiles", (0.12, 0.12, 0.14), 0.0, 0.2, texture={"kind": "tiles", "color": [0.13, 0.13, 0.15], "grout": [0.06, 0.06, 0.07], "n": 8, "jitter": 0.08}, tile=1.2),
        "dado_top": 0.6, "side_spring": 3.0, "side_rise": 1.6, "wall_top_z": 3.6, "hall_rise": 2.6, "opening_top": 3.0,
    }
    sec, far_wall, hall_c, top = pylon_station(m, col, L, 4.0, 3.4, 1.8, 7.0, cfg)
    bar = sign_bar(m, col, cfg["track_wall"], NEAR_WALL - 0.01, L / 2, 2.4, 0.01, 0.01, thickness=0.01)
    meta = {"sectionLength": L, "farWall": far_wall, "hallTop": top + 0.3,
            "sign": {"textX": NEAR_WALL - 0.05, "y": 2.4, "characterSize": 0.05, "color": [0.2, 0.2, 0.22], "upper": True, "lineBreak": False, "noBar": True}}
    meta["endMaterial"] = cfg["track_wall"]
    return sec, bar, meta, {"camera_x": -3.5, "lights_x": [hall_c, -3.5], "light_z": 3.4}


# ---------- Охотный ряд: светлые пилоны, кессонный свод с шарами, жёлтая плитка с узором ----------

def okhotny_ryad(m, col):
    L = 6.5
    lamp = m.add("Lamp", (1, 1, 1), 0.0, 0.4, emission=(1.0, 0.97, 0.9, 6.0))
    cfg = {
        "floor": m.add("Checker", (0.35, 0.35, 0.35), 0.0, 0.35, texture={"kind": "checker", "c1": [0.18, 0.18, 0.19], "c2": [0.55, 0.54, 0.52], "n": 4}, tile=2.4),
        "edge": m.add("Edge", (0.85, 0.82, 0.72), 0.0, 0.5),
        "pylon": m.add("WhiteMarble", (0.78, 0.76, 0.72), 0.0, 0.25, texture={"kind": "marble", "color": [0.82, 0.8, 0.76], "vein": [0.55, 0.53, 0.5], "freq": 1.5, "blocks": 3}, tile=1.4),
        "trim": m.add("DarkMarble", (0.15, 0.15, 0.16), 0.0, 0.3),
        "niche": m.add("NicheMarble", (0.3, 0.32, 0.33), 0.0, 0.4, texture={"kind": "marble", "color": [0.35, 0.37, 0.38], "vein": [0.2, 0.2, 0.22], "blocks": 2}, tile=1.0),
        "wall_top": m.add("Plaster", (0.9, 0.88, 0.82), 0.0, 0.75),
        "vault": m.add("Coffers", (0.88, 0.85, 0.78), 0.0, 0.75, texture={"kind": "tiles", "color": [0.9, 0.87, 0.8], "grout": [0.62, 0.58, 0.5], "n": 3, "grout_w": 0.12, "jitter": 0.0}, tile=2.4),
        "side_vault": m.add("SideVault", (0.9, 0.87, 0.8), 0.0, 0.7, texture={"kind": "tiles", "color": [0.9, 0.87, 0.8], "grout": [0.6, 0.55, 0.45], "n": 2, "grout_w": 0.04, "jitter": 0.0}, tile=1.6),
        "track_wall": m.add("YellowTiles", (0.9, 0.78, 0.5), 0.0, 0.15, texture={"kind": "tiles", "color": [0.92, 0.8, 0.52], "grout": [0.65, 0.55, 0.38], "n": 8, "jitter": 0.04, "accents": [[0.12, [0.9, 0.6, 0.45]]], "gloss_noise": True}, tile=1.2),
        "dado": m.add("DarkGranite", (0.15, 0.16, 0.17), 0.0, 0.4, texture={"kind": "granite", "color": [0.17, 0.18, 0.19], "speck": [0.3, 0.3, 0.3]}, tile=1.0),
        "dado_top": 0.5, "side_spring": 3.0, "side_rise": 1.7, "wall_top_z": 3.6, "hall_rise": 2.8, "opening_top": 3.0,
        "extras": [lambda s, L, hc, top: [s.sphere(lamp, (hc, L / 2, top - 1.5), 0.3), s.box(lamp, hc - 0.01, hc + 0.01, L / 2 - 0.01, L / 2 + 0.01, top - 1.2, top)]],
    }
    sec, far_wall, hall_c, top = pylon_station(m, col, L, 4.0, 3.6, 1.8, 8.0, cfg)
    plate = m.add("SignBlack", (0.04, 0.05, 0.06), 0.2, 0.4)
    bar = sign_bar(m, col, plate, NEAR_WALL - 0.02, L / 2, 2.1, 0.3, 3.6)
    meta = {"sectionLength": L, "farWall": far_wall, "hallTop": top + 0.3,
            "sign": {"textX": NEAR_WALL - 0.1, "y": 2.1, "characterSize": 0.045, "color": [0.95, 0.95, 0.92], "upper": True, "lineBreak": False}}
    meta["endMaterial"] = cfg["track_wall"]
    return sec, bar, meta, {"camera_x": hall_c, "lights_x": [hall_c, -3.5], "light_z": top - 1.8}


# ---------- Библиотека имени Ленина: однопролётный кессонный свод, жёлтая плитка, пилястры ----------

def biblioteka(m, col):
    L = 6.0
    mats = common(m)
    yellow = m.add("YellowTiles", (0.85, 0.72, 0.35), 0.0, 0.15, texture={"kind": "tiles", "color": [0.86, 0.73, 0.36], "grout": [0.6, 0.5, 0.25], "n": 8, "jitter": 0.06, "gloss_noise": True}, tile=1.2)
    dado = m.add("GreenTiles", (0.06, 0.09, 0.07), 0.0, 0.15, texture={"kind": "tiles", "color": [0.07, 0.1, 0.08], "grout": [0.03, 0.04, 0.03], "n": 8, "jitter": 0.1}, tile=1.2)
    pilaster = m.add("BrownMarble", (0.55, 0.4, 0.3), 0.0, 0.3, texture={"kind": "marble", "color": [0.6, 0.45, 0.34], "vein": [0.4, 0.28, 0.2], "blocks": 2}, tile=1.0)
    coffers = m.add("Coffers", (0.86, 0.85, 0.8), 0.0, 0.7, texture={"kind": "tiles", "color": [0.88, 0.87, 0.82], "grout": [0.6, 0.6, 0.56], "n": 2, "grout_w": 0.1, "jitter": 0.0}, tile=1.5)
    cornice = m.add("Cornice", (0.92, 0.92, 0.9), 0.0, 0.6, emission=(0.95, 0.95, 0.9, 0.4))
    floor = m.add("Floor", (0.7, 0.68, 0.64), 0.0, 0.35, texture={"kind": "granite", "color": [0.72, 0.7, 0.66], "speck": [0.55, 0.53, 0.5], "tiles": 2}, tile=1.6)
    edge = m.add("Edge", (0.45, 0.45, 0.47), 0.0, 0.5)
    lamp = m.add("Lamp", (1, 1, 1), 0.0, 0.4, emission=(1.0, 0.97, 0.9, 6.0))
    plate = m.add("SignBronze", (0.32, 0.3, 0.28), 0.6, 0.45)

    W = 9.0
    x_near, x_far = -PLATFORM_EDGE, -(PLATFORM_EDGE + W)
    xc = (x_near + x_far) / 2
    far_track = x_far - PLATFORM_EDGE
    far_wall = far_track - NEAR_WALL
    hw = NEAR_WALL - xc
    z_spring, rise = 2.9, 2.6
    s = Mesh("Section", m)
    kit.platform(s, L, x_near, x_far, floor, edge, stripes=[(0.3, 0.3, edge)])
    kit.tracks(s, mats, L, [0.0, far_track])
    for x_face, facing in ((NEAR_WALL, -1), (far_wall, 1)):
        kit.flat_wall(s, x_face, facing, L, TRACK_BED, 0.7, dado)
        kit.flat_wall(s, x_face, facing, L, 0.7, z_spring, yellow)
        s.box(pilaster, x_face, x_face + facing * 0.1, 0, 0.7, 0.0, z_spring)
        s.box(cornice, x_face, x_face + facing * 0.35, 0, L, z_spring - 0.1, z_spring + 0.1)
    s.vault(0, L, xc, hw, z_spring, rise, segments=20, material_of=lambda t: coffers)
    s.arch_rib(cornice, 0.0, xc, hw, z_spring, rise, 0.0, math.pi, depth=0.08, width=0.3, segments=20)
    for dx in (-2.5, 2.5):
        s.sphere(lamp, (xc + dx, L / 2, z_spring + rise - 1.4), 0.25)
        s.box(lamp, xc + dx - 0.01, xc + dx + 0.01, L / 2 - 0.01, L / 2 + 0.01, z_spring + rise - 1.2, z_spring + rise - 0.3)
    sec = s.build(col)
    bar = sign_bar(m, col, plate, NEAR_WALL - 0.02, L / 2, 2.35, 0.36, 4.6)
    meta = {"sectionLength": L, "farWall": far_wall, "hallTop": z_spring + rise + 0.3,
            "sign": {"textX": NEAR_WALL - 0.1, "y": 2.35, "characterSize": 0.036, "color": [0.85, 0.82, 0.72], "upper": True, "lineBreak": False}}
    meta["endMaterial"] = yellow
    return sec, bar, meta, {"camera_x": xc, "lights_x": [xc - 2.5, xc + 2.5], "light_z": 4.0}


# ---------- Кропоткинская: колонны с расширяющимися светящимися капителями, бежевый мрамор ----------

def kropotkinskaya(m, col):
    L = 6.0
    mats = common(m)
    column = m.add("ColumnMarble", (0.82, 0.76, 0.66), 0.0, 0.3, texture={"kind": "marble", "color": [0.84, 0.78, 0.68], "vein": [0.62, 0.55, 0.45], "freq": 1.5, "blocks": 3}, tile=1.2)
    capital = m.add("Capital", (0.95, 0.94, 0.9), 0.0, 0.6, emission=(1.0, 0.98, 0.92, 1.2))
    ceiling = m.add("Ceiling", (0.9, 0.9, 0.88), 0.0, 0.7, emission=(0.95, 0.95, 0.92, 0.25))
    wall = m.add("WallMarble", (0.75, 0.68, 0.58), 0.0, 0.3, texture={"kind": "marble", "color": [0.78, 0.71, 0.6], "vein": [0.58, 0.5, 0.4], "freq": 1, "blocks": 3}, tile=1.8)
    plaster = m.add("Plaster", (0.9, 0.9, 0.88), 0.0, 0.7)
    black = m.add("BlackGranite", (0.05, 0.05, 0.05), 0.0, 0.35)
    floor = m.add("Checker", (0.45, 0.38, 0.36), 0.0, 0.3, texture={"kind": "checker", "c1": [0.48, 0.3, 0.28], "c2": [0.52, 0.5, 0.48], "n": 4}, tile=2.0)
    edge = m.add("Edge", (0.7, 0.68, 0.62), 0.0, 0.5)

    W = 10.0
    x_near, x_far = -PLATFORM_EDGE, -(PLATFORM_EDGE + W)
    far_track = x_far - PLATFORM_EDGE
    far_wall = far_track - NEAR_WALL
    col_a, col_b = x_near - 2.4, x_far + 2.4
    s = Mesh("Section", m)
    kit.platform(s, L, x_near, x_far, floor, edge)
    kit.tracks(s, mats, L, [0.0, far_track])
    for cx in (col_a, col_b):
        s.prism(column, cx, L / 2, 0.5, 0.0, 3.3, segments=8)
        s.prism(black, cx, L / 2, 0.55, 0.0, 0.1, segments=8)
        kit.flared(s, capital, cx, L / 2, 0.5, 1.6, 3.3, 4.8, segments=8)
    s.box(ceiling, far_wall, NEAR_WALL, 0, L, 4.8, 4.9)
    for x_face, facing in ((NEAR_WALL, -1), (far_wall, 1)):
        kit.flat_wall(s, x_face, facing, L, TRACK_BED, 0.5, black)
        kit.flat_wall(s, x_face, facing, L, 0.5, 2.9, wall)
        kit.flat_wall(s, x_face, facing, L, 2.9, 4.9, plaster)
        s.box(wall, x_face, x_face + facing * 0.12, 0, L, 2.85, 2.95)
    sec = s.build(col)
    bar = sign_bar(m, col, wall, NEAR_WALL - 0.01, L / 2, 2.2, 0.01, 0.01, thickness=0.01)
    meta = {"sectionLength": L, "farWall": far_wall, "hallTop": 5.0,
            "sign": {"textX": NEAR_WALL - 0.1, "y": 2.2, "characterSize": 0.045, "color": [0.1, 0.09, 0.08], "upper": True, "lineBreak": False, "noBar": True}}
    meta["endMaterial"] = wall
    return sec, bar, meta, {"camera_x": (col_a + col_b) / 2, "lights_x": [col_a, (col_a + col_b) / 2, col_b], "light_z": 4.2}


# ---------- Парк культуры: серые пилоны с белыми арками и медальонами, тёмный мрамор путевой стены ----------

def park_kultury(m, col):
    L = 6.5
    gold = m.add("Gold", (0.8, 0.62, 0.25), 1.0, 0.3)
    lantern = m.add("Lantern", (1, 0.97, 0.88), 0.0, 0.4, emission=(1.0, 0.95, 0.85, 5.0))

    def medallions(s, L, hc, top):
        for x in (-5.45 - 0.02, -5.45 - 1.8 + 0.02):
            s.box(gold, x - 0.03, x + 0.03, L / 2 - 0.55, L / 2 + 0.55, 1.9, 3.0)
        s.box(lantern, hc - 0.2, hc + 0.2, L / 2 - 0.2, L / 2 + 0.2, top - 2.0, top - 1.4)
        s.box(gold, hc - 0.01, hc + 0.01, L / 2 - 0.01, L / 2 + 0.01, top - 1.4, top)

    cfg = {
        "floor": m.add("Floor", (0.25, 0.25, 0.27), 0.0, 0.3, texture={"kind": "checker", "c1": [0.16, 0.16, 0.18], "c2": [0.5, 0.48, 0.45], "n": 2}, tile=3.0),
        "edge": m.add("Edge", (0.75, 0.72, 0.65), 0.0, 0.5),
        "pylon": m.add("GreyMarble", (0.6, 0.62, 0.65), 0.0, 0.2, texture={"kind": "marble", "color": [0.68, 0.7, 0.72], "vein": [0.28, 0.3, 0.33], "freq": 3, "turb": 4, "thin": 4, "blocks": 2}, tile=1.6),
        "trim": m.add("WhiteStone", (0.9, 0.88, 0.84), 0.0, 0.5),
        "wall_top": m.add("ArchWhite", (0.93, 0.92, 0.9), 0.0, 0.6),
        "vault": m.add("Vault", (0.93, 0.93, 0.92), 0.0, 0.7, emission=(0.9, 0.9, 0.9, 0.1)),
        "track_wall": m.add("DarkMarble", (0.2, 0.2, 0.22), 0.0, 0.2, texture={"kind": "marble", "color": [0.22, 0.22, 0.24], "vein": [0.6, 0.55, 0.42], "freq": 1, "thin": 14, "blocks": 3}, tile=1.6),
        "dado": m.add("BlackGranite", (0.06, 0.06, 0.07), 0.0, 0.3),
        "band": m.add("WhiteBand", (0.85, 0.84, 0.8), 0.0, 0.5),
        "dado_top": 0.6, "side_spring": 3.2, "side_rise": 1.6, "wall_top_z": 3.8, "hall_rise": 2.8, "opening_top": 3.2,
        "extras": [medallions],
    }
    sec, far_wall, hall_c, top = pylon_station(m, col, L, 4.0, 3.6, 1.8, 8.0, cfg)
    plate = m.add("SignPlate", (0.1, 0.11, 0.13), 0.2, 0.4)
    bar = sign_bar(m, col, plate, NEAR_WALL - 0.02, L / 2, 2.0, 0.36, 3.8)
    meta = {"sectionLength": L, "farWall": far_wall, "hallTop": top + 0.3,
            "sign": {"textX": NEAR_WALL - 0.1, "y": 2.0, "characterSize": 0.05, "color": [0.82, 0.66, 0.3], "upper": True, "lineBreak": False}}
    meta["endMaterial"] = cfg["track_wall"]
    return sec, bar, meta, {"camera_x": -3.5, "lights_x": [hall_c, -3.5], "light_z": 3.4}


STATIONS = {
    "Lubyanka": (9, lubyanka),
    "OkhotnyRyad": (10, okhotny_ryad),
    "Biblioteka": (11, biblioteka),
    "Kropotkinskaya": (12, kropotkinskaya),
    "ParkKultury": (13, park_kultury),
    "Cherkizovskaya": (2, cherkizovskaya),
    "Preobrazhenskaya": (3, preobrazhenskaya),
    "Sokolniki": (4, sokolniki),
    "Krasnoselskaya": (5, krasnoselskaya),
    "Komsomolskaya": (6, komsomolskaya),
    "KrasnyeVorota": (7, krasnye_vorota),
    "ChistyePrudy": (8, chistye_prudy),
}


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    art_root = argv[0]
    preview_dir = argv[1]
    keys = argv[2:] or list(STATIONS)
    os.makedirs(preview_dir, exist_ok=True)
    previews = []
    for key in keys:
        order, builder = STATIONS[key]
        bpy.ops.wm.read_factory_settings(use_empty=True)
        folder = os.path.join(art_root, key)
        os.makedirs(folder, exist_ok=True)
        col = bpy.data.collections.new(key)
        bpy.context.scene.collection.children.link(col)
        m = Materials(key, folder)
        section, bar, meta, view = builder(m, col)
        meta.update({"key": key, "order": order, "tunnelHeight": 3.9})
        tris = sum(len(p.vertices) - 2 for p in section.data.polygons)
        end = Mesh("EndWall", m)
        portal = m.add("Portal", (0.04, 0.04, 0.045), 0.2, 0.6)
        mosaic = m.add("Mosaic", (0.6, 0.5, 0.4), 0.0, 0.4, texture={"kind": "mosaic", "palette": [[0.85, 0.65, 0.2], [0.2, 0.45, 0.7], [0.75, 0.25, 0.2], [0.25, 0.55, 0.35], [0.9, 0.85, 0.7], [0.15, 0.2, 0.4]]}, tile=3.0) if meta.get("mosaic") else None
        kit.end_wall(end, meta["farWall"], meta["hallTop"], meta["endMaterial"], portal, mosaic)
        end_wall = end.build(col)
        kit.export_station(key, [section, bar, end_wall], folder, meta, m)
        end_wall.hide_render = True  # торец стоит у начала секции и закрыл бы камеру превью
        path = os.path.join(preview_dir, f"{key}.png")
        kit.render_preview(section, meta["sectionLength"], view["camera_x"], path, lights_x=view["lights_x"], light_z=view["light_z"])
        previews.append(path)
        print(f"[Station] {key}: секция {meta['sectionLength']} м, ~{tris} треугольников")
    if len(previews) > 1:
        kit.contact_sheet(previews, os.path.join(preview_dir, "sheet.png"))


main()

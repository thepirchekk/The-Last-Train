"""
Набор деталей для станций метро в Blender: геометрия (коробки, своды, колонны, арки), UV в метрах,
процедурные текстуры (numpy → PNG) и экспорт FBX + station.json для Unity.

Система координат станции (как в игре): X — поперёк (ось нашего пути x = 0, платформа слева, x < 0),
Y — вдоль хода поезда, Z — вверх, z = 0 — верх платформы = пол вагона.
При экспорте модель поворачивается на 180° вокруг Z: импорт FBX в Unity зеркалит X и переворачивает Y.
"""

import json
import math
import os

import bmesh
import bpy
import numpy as np

PLATFORM_EDGE = 1.45
RAIL_TOP = -0.92
TRACK_BED = -1.1
NEAR_WALL = 2.4          # путевая стена у нашего пути
TEX_SIZE = 256


# ---------- Текстуры ----------

def _smooth_noise(rng, size, octaves=4):
    """Сумма случайных синусоид — гладкий шум без внешних библиотек, бесшовный по периоду текстуры."""
    y, x = np.mgrid[0:size, 0:size] / size
    result = np.zeros((size, size))
    for octave in range(octaves):
        freq = 2 ** octave
        for _ in range(3):
            # Без волн строго по осям: они давали вертикальные полосы на мраморе и плитке.
            fx, fy = 0, 0
            while fx == 0 or fy == 0:
                fx, fy = rng.integers(-freq - 1, freq + 2, 2)
            phase = rng.random() * 2 * np.pi
            result += np.sin(2 * np.pi * (fx * x + fy * y) + phase) / (octave + 1)
    result -= result.min()
    return result / max(result.max(), 1e-6)


def _tiles(spec, rng):
    s = TEX_SIZE
    n = spec.get("n", 4)
    base = np.array(spec["color"])
    img = np.zeros((s, s, 3))
    cell = s // n
    for i in range(n):
        for j in range(n):
            tint = base * (1 + rng.normal(0, spec.get("jitter", 0.05)))
            for prob, accent in spec.get("accents", []):
                if rng.random() < prob:
                    tint = np.array(accent)
            img[i * cell:(i + 1) * cell, j * cell:(j + 1) * cell] = tint
    grout = max(1, int(cell * spec.get("grout_w", 0.06)))
    for k in range(n + 1):
        img[max(0, k * cell - grout // 2):k * cell + grout // 2 + 1, :] = spec["grout"]
        img[:, max(0, k * cell - grout // 2):k * cell + grout // 2 + 1] = spec["grout"]
    if spec.get("gloss_noise"):
        img *= (0.93 + 0.07 * _smooth_noise(rng, s))[..., None]
    return img


def _checker(spec, rng):
    s = TEX_SIZE
    n = spec.get("n", 2)
    y, x = np.mgrid[0:s, 0:s] * n // s
    mask = ((x + y) % 2)[..., None]
    a, b = np.array(spec["c1"]), np.array(spec["c2"])
    img = a * (1 - mask) + b * mask
    img *= (0.92 + 0.08 * _smooth_noise(rng, s))[..., None]
    line = spec.get("line")
    if line:
        cell = s // n
        for k in range(n + 1):
            img[max(0, k * cell - 1):k * cell + 1, :] = line
            img[:, max(0, k * cell - 1):k * cell + 1] = line
    return img


def _marble(spec, rng):
    """Тонкие извилистые прожилки на почти однородном фоне: шум искажает координаты, прожилка — узкий пик синуса."""
    s = TEX_SIZE
    y, x = np.mgrid[0:s, 0:s] / s
    warp_x = _smooth_noise(rng, s, 5)
    warp_y = _smooth_noise(rng, s, 5)
    field = (x + 0.6 * y) * spec.get("freq", 2) + (warp_x - 0.5) * spec.get("turb", 2.5) + (warp_y - 0.5) * 1.5
    veins = (1 - np.abs(np.sin(np.pi * field))) ** spec.get("thin", 10)
    cloud = 0.92 + 0.08 * _smooth_noise(rng, s, 3)
    base, vein = np.array(spec["color"]), np.array(spec["vein"])
    img = base * cloud[..., None] * (1 - veins[..., None]) + vein * veins[..., None]
    blocks = spec.get("blocks")
    if blocks:
        cell = s // blocks
        for k in range(blocks + 1):
            img[max(0, k * cell - 1):k * cell + 1, :] *= 0.8
            img[:, max(0, k * cell - 1):k * cell + 1] *= 0.8
    return img


def _granite(spec, rng):
    s = TEX_SIZE
    base = np.array(spec["color"])
    img = np.tile(base, (s, s, 1)) * (0.9 + 0.1 * _smooth_noise(rng, s))[..., None]
    specks = rng.random((s, s)) < spec.get("density", 0.08)
    img[specks] = np.array(spec["speck"]) * (0.8 + 0.4 * rng.random((specks.sum(), 1)))
    tiles = spec.get("tiles")
    if tiles:
        cell = s // tiles
        for k in range(tiles + 1):
            img[max(0, k * cell - 1):k * cell + 1, :] *= 0.7
            img[:, max(0, k * cell - 1):k * cell + 1] *= 0.7
    return img


def _stripes(spec, rng):
    s = TEX_SIZE
    n = spec.get("n", 16)
    coord = np.mgrid[0:s, 0:s][0 if spec.get("horizontal", True) else 1]
    phase = (coord * n / s) % 1.0
    shade = 0.75 + 0.25 * np.cos(2 * np.pi * phase)
    img = np.array(spec["color"]) * shade[..., None]
    return img


def _hex_coffers(spec, rng):
    """Шестигранные кессоны: расстояние до центра ближайшей ячейки шестиугольной сетки (кубические координаты)."""
    s = TEX_SIZE
    size = s / 4.0
    y, x = np.mgrid[0:s, 0:s].astype(float)
    q = (np.sqrt(3) / 3 * x - y / 3) / size
    r = (2 / 3 * y) / size
    cx, cz = q, r
    cy = -cx - cz
    rx, ry, rz = np.round(cx), np.round(cy), np.round(cz)
    dx, dy, dz = np.abs(rx - cx), np.abs(ry - cy), np.abs(rz - cz)
    fix_x = (dx > dy) & (dx > dz)
    fix_y = ~fix_x & (dy > dz)
    rx = np.where(fix_x, -ry - rz, rx)
    ry = np.where(fix_y, -rx - rz, ry)
    rz = -rx - ry
    dist = np.maximum(np.maximum(np.abs(rx - cx), np.abs(ry - cy)), np.abs(rz - cz)) * 2
    base, line = np.array(spec["color"]), np.array(spec["line"])
    shade = np.clip((dist - 0.55) / 0.35, 0, 1)
    img = base * (1 - 0.35 * shade[..., None])
    img[dist > 0.9] = line
    return img


def _meander(spec, rng):
    s = TEX_SIZE
    img = np.tile(np.array(spec["color"]), (s, s, 1)).astype(float)
    band = np.array(spec["band"])
    u = s // 8
    # Упрощённый греческий ключ: ступенчатая лента по высоте полосы.
    for k in range(0, s, 2 * u):
        img[u:2 * u, k:k + 2 * u] = band
        img[2 * u:6 * u, k + u:k + 2 * u] = band
        img[5 * u:6 * u, k + u:k + 3 * u] = band
        img[3 * u:6 * u, (k + 2 * u) % s:(k + 2 * u) % s + u] = band
    return img


def _mosaic(spec, rng):
    s = TEX_SIZE
    n = 32
    colors = np.array(spec["palette"])
    grid = colors[rng.integers(0, len(colors), (n, n))]
    return np.kron(grid, np.ones((s // n, s // n, 1)))


TEXTURE_KINDS = {
    "tiles": _tiles, "checker": _checker, "marble": _marble, "granite": _granite,
    "stripes": _stripes, "hex": _hex_coffers, "meander": _meander, "mosaic": _mosaic,
}


def save_texture(name, spec, folder, seed):
    rng = np.random.default_rng(seed)
    rgb = np.clip(TEXTURE_KINDS[spec["kind"]](spec, rng), 0, 1)
    rgba = np.concatenate([rgb, np.ones((TEX_SIZE, TEX_SIZE, 1))], axis=2)
    image = bpy.data.images.new(name, TEX_SIZE, TEX_SIZE)
    image.pixels = rgba.astype(np.float32).ravel()
    path = os.path.join(folder, name + ".png")
    image.filepath_raw = path
    image.file_format = "PNG"
    image.save()
    return image, path


# ---------- Материалы ----------

class Materials:
    """Материалы станции: Principled BSDF (+ текстура) для превью и описание для Unity в station.json."""

    def __init__(self, prefix, folder):
        self.prefix = prefix
        self.folder = folder
        self.specs = {}
        self.tile = {}

    def add(self, key, color, metallic=0.0, roughness=0.5, emission=None, texture=None, tile=1.0):
        name = f"M_{self.prefix}_{key}"
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        nodes = mat.node_tree.nodes
        bsdf = nodes.get("Principled BSDF")
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        texture_file = None
        if texture:
            image, path = save_texture(f"T_{self.prefix}_{key}", texture, self.folder, abs(hash(name)) % 10000)
            node = nodes.new("ShaderNodeTexImage")
            node.image = image
            mat.node_tree.links.new(node.outputs["Color"], bsdf.inputs["Base Color"])
            texture_file = os.path.basename(path)
        if emission:
            bsdf.inputs["Emission Color"].default_value = (*emission[:3], 1.0)
            bsdf.inputs["Emission Strength"].default_value = emission[3]
        self.specs[name] = {
            "name": name, "color": list(color) if not texture else [1, 1, 1], "metallic": metallic,
            "smoothness": round(1 - roughness, 3), "texture": texture_file,
            "emission": [emission[0] * emission[3], emission[1] * emission[3], emission[2] * emission[3]] if emission else None,
        }
        self.tile[name] = tile
        return name


# ---------- Геометрия ----------

class Mesh:
    """Накопитель геометрии одного объекта. Грани ориентируются по заданной нормали, UV — планарно, в метрах."""

    def __init__(self, name, materials):
        self.name = name
        self.materials = materials
        self.bm = bmesh.new()
        self.slots = []

    def slot(self, mat_name):
        if mat_name not in self.slots:
            self.slots.append(mat_name)
        return self.slots.index(mat_name)

    def face(self, mat, points, normal):
        verts = [self.bm.verts.new(p) for p in points]
        a = verts[1].co - verts[0].co
        b = verts[-1].co - verts[0].co
        if a.cross(b).dot(normal) < 0:
            verts.reverse()
        self.bm.faces.new(verts).material_index = self.slot(mat)

    def box(self, mat, x0, x1, y0, y1, z0, z1, skip=()):
        x0, x1 = min(x0, x1), max(x0, x1)
        y0, y1 = min(y0, y1), max(y0, y1)
        z0, z1 = min(z0, z1), max(z0, z1)
        faces = {
            "-z": ([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], (0, 0, -1)),
            "+z": ([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], (0, 0, 1)),
            "-y": ([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], (0, -1, 0)),
            "+y": ([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], (0, 1, 0)),
            "-x": ([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], (-1, 0, 0)),
            "+x": ([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], (1, 0, 0)),
        }
        for key, (pts, n) in faces.items():
            if key not in skip:
                self.face(mat, pts, _v(n))

    def prism(self, mat, cx, cy, radius, z0, z1, segments=8, cap=True):
        """Вертикальная призма (колонна): 8 граней — восьмигранник, 16+ — круглая."""
        ring = [(cx + radius * math.cos(2 * math.pi * i / segments + math.pi / segments),
                 cy + radius * math.sin(2 * math.pi * i / segments + math.pi / segments)) for i in range(segments)]
        for i in range(segments):
            (xa, ya), (xb, yb) = ring[i], ring[(i + 1) % segments]
            mid = ((xa + xb) / 2 - cx, (ya + yb) / 2 - cy, 0)
            self.face(mat, [(xa, ya, z0), (xb, yb, z0), (xb, yb, z1), (xa, ya, z1)], _v(mid))
        if cap:
            self.face(mat, [(x, y, z1) for x, y in ring], _v((0, 0, 1)))
            self.face(mat, [(x, y, z0) for x, y in ring], _v((0, 0, -1)))

    def vault(self, y0, y1, xc, half_width, z_spring, rise, t0=0.0, t1=math.pi, segments=16, material_of=None, inward=True):
        """Цилиндрический (эллиптический) свод вдоль Y. material_of(t) выбирает материал по углу (0 — справа, π — слева)."""
        pts = [t0 + (t1 - t0) * i / segments for i in range(segments + 1)]
        for i in range(segments):
            ta, tb = pts[i], pts[i + 1]
            pa = (xc + half_width * math.cos(ta), z_spring + rise * math.sin(ta))
            pb = (xc + half_width * math.cos(tb), z_spring + rise * math.sin(tb))
            tm = (ta + tb) / 2
            out = (math.cos(tm) / max(half_width, 1e-3), 0, math.sin(tm) / max(rise, 1e-3))
            normal = _v((-out[0], 0, -out[2])) if inward else _v(out)
            self.face(material_of(tm), [(pa[0], y0, pa[1]), (pb[0], y0, pb[1]), (pb[0], y1, pb[1]), (pa[0], y1, pa[1])], normal)

    def arch_rib(self, mat, y, xc, half_width, z_spring, rise, t0, t1, depth=0.12, width=0.25, segments=12):
        """Поперечное ребро свода: полоса чуть ниже поверхности свода."""
        for i in range(segments):
            ta = t0 + (t1 - t0) * i / segments
            tb = t0 + (t1 - t0) * (i + 1) / segments
            ha, ra = half_width - depth, rise - depth
            pa = (xc + ha * math.cos(ta), z_spring + ra * math.sin(ta))
            pb = (xc + ha * math.cos(tb), z_spring + ra * math.sin(tb))
            tm = (ta + tb) / 2
            normal = _v((-math.cos(tm), 0, -math.sin(tm)))
            self.face(mat, [(pa[0], y - width / 2, pa[1]), (pb[0], y - width / 2, pb[1]), (pb[0], y + width / 2, pb[1]), (pa[0], y + width / 2, pa[1])], normal)

    def arch_wall(self, mat, x_front, x_back, y0, y1, z_spring, z_top, segments=10):
        """Стенка над арочным проёмом между y0 и y1 (полукруг), толщиной от x_front до x_back."""
        yc, r = (y0 + y1) / 2, (y1 - y0) / 2
        arc = [(yc + r * math.cos(math.pi * i / segments), z_spring + r * math.sin(math.pi * i / segments)) for i in range(segments + 1)]
        for x, n in ((x_front, (1 if x_front > x_back else -1)), (x_back, (-1 if x_front > x_back else 1))):
            for i in range(segments):
                (ya, za), (yb, zb) = arc[i], arc[i + 1]
                self.face(mat, [(x, ya, za), (x, yb, zb), (x, yb, z_top), (x, ya, z_top)], _v((n, 0, 0)))
        for i in range(segments):
            (ya, za), (yb, zb) = arc[i], arc[i + 1]
            ym, zm = (ya + yb) / 2, (za + zb) / 2
            self.face(mat, [(x_front, ya, za), (x_front, yb, zb), (x_back, yb, zb), (x_back, ya, za)], _v((0, yc - ym, z_spring - zm)))

    def sphere(self, mat, center, radius, segments=8, rings=5):
        before = set(self.bm.faces)
        bmesh.ops.create_uvsphere(self.bm, u_segments=segments, v_segments=rings, radius=radius,
                                  matrix=__import__("mathutils").Matrix.Translation(center))
        for f in set(self.bm.faces) - before:
            f.material_index = self.slot(mat)

    def corrugated(self, mat, x, y0, y1, z0, z1, facing, period=0.18, depth=0.035):
        steps = max(2, int(round((y1 - y0) / (period / 4))))
        for i in range(steps):
            ya = y0 + (y1 - y0) * i / steps
            yb = y0 + (y1 - y0) * (i + 1) / steps
            xa = x + depth * math.sin(2 * math.pi * (ya - y0) / period)
            xb = x + depth * math.sin(2 * math.pi * (yb - y0) / period)
            self.face(mat, [(xa, ya, z0), (xb, yb, z0), (xb, yb, z1), (xa, ya, z1)], _v((facing, 0, 0)))

    def build(self, collection):
        uv = self.bm.loops.layers.uv.new("UVMap")
        # Нормали новых граней bmesh не считает сам: без этого все грани проецировались сверху и вертикальные стены шли полосами.
        self.bm.normal_update()
        for f in self.bm.faces:
            tile = self.materials.tile.get(self.slots[f.material_index], 1.0)
            n = f.normal
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            for loop in f.loops:
                c = loop.vert.co
                if az >= ax and az >= ay:
                    u, v = c.x, c.y
                elif ax >= ay:
                    u, v = c.y, c.z
                else:
                    u, v = c.x, c.z
                loop[uv].uv = (u / tile, v / tile)
        mesh = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        for name in self.slots:
            mesh.materials.append(bpy.data.materials[name])
        obj = bpy.data.objects.new(self.name, mesh)
        collection.objects.link(obj)
        return obj


def _v(t):
    from mathutils import Vector
    return Vector(t)


# ---------- Общие узлы станции ----------

def tracks(mesh, mats, length, xs):
    for x in xs:
        mesh.box(mats["bed"], x - PLATFORM_EDGE, x + PLATFORM_EDGE, 0, length, TRACK_BED - 0.2, TRACK_BED)
        for rail in (-0.76, 0.76):
            mesh.box(mats["rail"], x + rail - 0.035, x + rail + 0.035, 0, length, RAIL_TOP - 0.15, RAIL_TOP)


def platform(mesh, length, x_near, x_far, floor_mat, edge_mat, stripes=()):
    """Платформа от x_near (край у нашего пути) до x_far; stripes — (отступ от края, ширина, материал) с обеих сторон."""
    mesh.box(floor_mat, x_far, x_near, 0, length, -1.1, 0.0)
    for edge, inward in ((x_near, -1), (x_far, 1)):
        mesh.box(edge_mat, edge, edge + inward * 0.25, 0, length, 0.0, 0.004)
        for offset, width, mat in stripes:
            start = edge + inward * offset
            mesh.box(mat, start, start + inward * width, 0, length, 0.0, 0.003)


def flat_wall(mesh, x_face, facing, length, z0, z1, mat):
    """Плоская стена толщиной 0.3 с лицом в x_face, обращённым в сторону facing."""
    mesh.box(mat, x_face, x_face - facing * 0.3, 0, length, z0, z1)


def export_station(key, objects, folder, meta, materials):
    """FBX (с поворотом на 180° под импорт Unity) и station.json с материалами и параметрами вывески."""
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
        obj.rotation_euler.z += math.pi
        obj.location.x, obj.location.y = -obj.location.x, -obj.location.y
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=False)
    path = os.path.join(folder, key + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="Y", axis_up="Z", bake_space_transform=True, mesh_smooth_type="FACE")
    for obj in objects:
        obj.rotation_euler.z += math.pi
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=False)
    meta = dict(meta)
    meta["fbx"] = key + ".fbx"
    meta["materials"] = list(materials.specs.values())
    with open(os.path.join(folder, "station.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=2)
    return path


def render_preview(section, length, camera_x, path, eye=1.65, lights_x=(), light_z=4.0, light_energy=700):
    scene = bpy.context.scene
    for i in range(1, 14):
        copy = section.copy()
        copy.location.y = i * length
        scene.collection.objects.link(copy)
    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.lens = 20
    cam = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = (camera_x, -1.0, eye)
    cam.rotation_euler = (math.radians(90), 0, 0)
    scene.camera = cam
    world = bpy.data.worlds.new("Dark")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.02, 0.02, 0.025, 1)
    scene.world = world
    for k, y in enumerate(range(0, int(14 * length), 6)):
        for x in lights_x:
            data = bpy.data.lights.new(f"L{k}_{x}", "POINT")
            data.energy = light_energy
            data.shadow_soft_size = 1.0
            light = bpy.data.objects.new(data.name, data)
            light.location = (x, y + 2, light_z)
            scene.collection.objects.link(light)
    engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    scene.render.resolution_x = 480
    scene.render.resolution_y = 360
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def contact_sheet(paths, out_path, columns=3):
    images = [bpy.data.images.load(p) for p in paths]
    w, h = images[0].size
    rows = (len(images) + columns - 1) // columns
    sheet = np.zeros((rows * h, columns * w, 4), dtype=np.float32)
    for i, img in enumerate(images):
        px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
        r = rows - 1 - i // columns
        c = i % columns
        sheet[r * h:(r + 1) * h, c * w:(c + 1) * w] = px
    out = bpy.data.images.new("Sheet", columns * w, rows * h)
    out.pixels = sheet.ravel()
    out.filepath_raw = out_path
    out.file_format = "PNG"
    out.save()


def end_wall(mesh, far_wall, top, wall_mat, portal_mat, mosaic_mat=None, tunnel_half=2.4, tunnel_top=3.9, bottom=-1.3):
    """
    Торец зала толщиной 0.4 м (ставится в Unity на оба конца): проём нашего тоннеля, глухой портал второго пути
    и, если задано, мозаичное панно над серединой платформы. Обе стороны одинаковые.
    """
    t = 0.2
    mesh.box(wall_mat, far_wall - 0.3, -tunnel_half - 0.2, -t, t, bottom, top)
    mesh.box(wall_mat, -tunnel_half - 0.2, NEAR_WALL + 0.3, -t, t, tunnel_top + 0.2, top)
    mesh.box(wall_mat, tunnel_half + 0.2, NEAR_WALL + 0.3, -t, t, bottom, tunnel_top + 0.2)
    # Обрамление проёма нашего пути.
    for x in (-tunnel_half - 0.2, tunnel_half):
        mesh.box(portal_mat, x, x + 0.2, -t - 0.08, t + 0.08, TRACK_BED, tunnel_top + 0.2)
    mesh.box(portal_mat, -tunnel_half - 0.2, tunnel_half + 0.2, -t - 0.08, t + 0.08, tunnel_top, tunnel_top + 0.2)
    # Портал второго пути: тёмная ниша на обеих сторонах стены.
    far_track = far_wall + NEAR_WALL
    for face in (-t - 0.01, t + 0.01):
        mesh.box(portal_mat, far_track - 2.2, far_track + 2.2, face - 0.005, face + 0.005, TRACK_BED, tunnel_top - 0.3)
    if mosaic_mat:
        xc = (-PLATFORM_EDGE + far_track + PLATFORM_EDGE) / 2
        for face in (-t - 0.02, t + 0.02):
            mesh.box(mosaic_mat, xc - 3.2, xc + 3.2, face - 0.01, face + 0.01, 3.0, min(top - 0.6, 4.8))


def flared(mesh, mat, cx, cy, r0, r1, z0, z1, segments=8):
    """Расширяющаяся капитель (усечённая пирамида): кольцо r0 на z0 переходит в r1 на z1."""
    def ring(r, z):
        return [(cx + r * math.cos(2 * math.pi * i / segments + math.pi / segments),
                 cy + r * math.sin(2 * math.pi * i / segments + math.pi / segments), z) for i in range(segments)]
    low, high = ring(r0, z0), ring(r1, z1)
    for i in range(segments):
        j = (i + 1) % segments
        mid = ((low[i][0] + low[j][0]) / 2 - cx, (low[i][1] + low[j][1]) / 2 - cy, -(r1 - r0) / max(z1 - z0, 1e-3))
        mesh.face(mat, [low[i], low[j], high[j], high[i]], _v(mid))


def segment(mesh, mat, a, b, radius_a, radius_b=None, sides=6):
    """Конечность/кость: призма от точки a до точки b, радиус может сужаться к концу."""
    from mathutils import Vector
    radius_b = radius_a if radius_b is None else radius_b
    a, b = Vector(a), Vector(b)
    axis = (b - a).normalized()
    helper = Vector((0, 0, 1)) if abs(axis.z) < 0.9 else Vector((1, 0, 0))
    u = axis.cross(helper).normalized()
    v = axis.cross(u).normalized()
    ring_a = [a + (u * math.cos(2 * math.pi * i / sides) + v * math.sin(2 * math.pi * i / sides)) * radius_a for i in range(sides)]
    ring_b = [b + (u * math.cos(2 * math.pi * i / sides) + v * math.sin(2 * math.pi * i / sides)) * radius_b for i in range(sides)]
    for i in range(sides):
        j = (i + 1) % sides
        out = (ring_a[i] + ring_a[j]) / 2 - a
        mesh.face(mat, [tuple(ring_a[i]), tuple(ring_a[j]), tuple(ring_b[j]), tuple(ring_b[i])], out)
    mesh.face(mat, [tuple(p) for p in ring_a], -axis)
    mesh.face(mat, [tuple(p) for p in ring_b], axis)


def ellipsoid(mesh, mat, center, radii, segments=10, rings=7):
    """Эллипсоид (туловище, голова, мышцы)."""
    from mathutils import Matrix
    before = set(mesh.bm.faces)
    matrix = Matrix.Translation(center) @ Matrix.Diagonal((*radii, 1.0))
    bmesh.ops.create_uvsphere(mesh.bm, u_segments=segments, v_segments=rings, radius=1.0, matrix=matrix)
    for f in set(mesh.bm.faces) - before:
        f.material_index = mesh.slot(mat)

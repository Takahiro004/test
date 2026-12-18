# 献立の料理(カレー以外の4品)の3Dモデルを作る Blender 用スクリプト(詰め放題バトル。献立がそろったときの演出に使う)
#   ベーコンエッグ → Dish_BaconEgg / 海鮮丼 → Dish_Kaisendon / 肉じゃが → Dish_Nikujaga / えびサラダ → Dish_EbiSalad
#   (カレーは make_curry.py)
#
# 使い方(Blender 2.9 以降。make_curry.py と同じ):
#   1. Blender を開く → 上のタブの「Scripting」
#   2. 真ん中のテキストの所の「開く」(Open)で、このファイル(Tools/blender/make_dishes.py)を選ぶ
#   3. ▶(Run Script)を押す → 4品が横に並んでできる(前に作ったものは作り直す)。1品だけ作るときは下の DISHES を書きかえる
#   4. 色を見るときは、3Dビューの上の丸いボタンの「マテリアルプレビュー」にする
#   5. Unity に入れるときは、下の EXPORT_DIR に書き出し先のフォルダ(例: r"C:\Users\...\test\Assets\Resources\Dishes")を書いて、もう一度 ▶
#      (空のままなら書き出さない。Blender の元ファイル .blend はリポジトリに入れない)
#
# 形はすべてこのスクリプトで作る(オリジナル)。大きさ: お皿・どんぶりの直径が約 2.1(演出側で大きさを合わせる)

import math
import os
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

# ---------------- 調整する所 ----------------
EXPORT_DIR = ""       # 書き出し先のフォルダ。空なら書き出さない
DISHES = ["BaconEgg", "Kaisendon", "Nikujaga", "EbiSalad"]   # 作る料理
SEED = 11             # 具の並び方(数字を変えると並びが変わる)
GAP = 2.6             # Blender の中で横に並べる間かく(書き出しには関係ない)
# --------------------------------------------

rnd = random.Random(SEED)


# ================= 共通の道具 =================
def ensure_object_mode():
    ob = bpy.context.view_layer.objects.active
    if ob is not None and ob.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')


def remove_old(prefix, name):
    # 前に作ったもの(name と prefix で始まる部品)だけを消す。ほかの物はさわらない
    for ob in list(bpy.data.objects):
        if ob.name == name or ob.name.startswith(prefix):
            bpy.data.objects.remove(ob, do_unlink=True)
    for me in list(bpy.data.meshes):
        if me.users == 0 and (me.name == name or me.name.startswith(prefix)):
            bpy.data.meshes.remove(me)


def lin(c):
    # 見たままの色(0〜255) → Blender の中の色(リニア)
    def f(v):
        v /= 255.0
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    return (f(c[0]), f(c[1]), f(c[2]))


def make_mat(name, color, rough, metal=0.0):
    color = lin(color)
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.diffuse_color = (color[0], color[1], color[2], 1.0)
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf is not None:
        bsdf.inputs["Base Color"].default_value = (color[0], color[1], color[2], 1.0)
        bsdf.inputs["Roughness"].default_value = rough
        bsdf.inputs["Metallic"].default_value = metal
    return mat


def to_object(name, bm, mats, smooth=True):
    # mats は1つか、リスト(面の material_index の順)
    if not isinstance(mats, (list, tuple)):
        mats = [mats]
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = smooth
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    for m in mats:
        me.materials.append(m)
    return ob


def uvsphere(bm, u, v, matrix):
    try:
        return bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=1.0, matrix=matrix)
    except TypeError:
        return bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, diameter=1.0, matrix=matrix)


def sphere_verts(bm, u, v):
    # 半径1の球を作って、その頂点を返す(あとで形を変える)
    res = uvsphere(bm, u, v, Matrix.Identity(4))
    return res["verts"]


def apply_mod(ob, mod):
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier=mod.name)


def bevel(ob, width, segments):
    mod = ob.modifiers.new("Bevel", 'BEVEL')
    mod.width = width
    mod.segments = segments
    apply_mod(ob, mod)


def solidify(ob, thickness):
    mod = ob.modifiers.new("Solidify", 'SOLIDIFY')
    mod.thickness = thickness
    mod.offset = 0.0
    apply_mod(ob, mod)


def spin_profile(name, prof, mat, steps=96):
    # 断面 (半径, 高さ) を縦の軸で1周まわす
    bm = bmesh.new()
    verts = [bm.verts.new((r, 0.0, z)) for r, z in prof]
    edges = [bm.edges.new((verts[i], verts[i + 1])) for i in range(len(verts) - 1)]
    bmesh.ops.spin(bm, geom=verts + edges, cent=(0, 0, 0), axis=(0, 0, 1), angle=math.tau, steps=steps)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0012)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return to_object(name, bm, mat, True)


def rounded_box(bm, size, matrix, power=0.35, bend=0.0, u=20, v=10):
    # 角の丸い箱(球の頂点を箱の形に寄せる)。bend は長い方向(x)にそらす量(真ん中が上がる)
    vs = sphere_verts(bm, u, v)
    for vt in vs:
        x, y, z = vt.co
        x = math.copysign(abs(x) ** power, x) * size[0] / 2
        y = math.copysign(abs(y) ** power, y) * size[1] / 2
        z = math.copysign(abs(z) ** power, z) * size[2] / 2
        z -= bend * (2 * x / size[0]) ** 2
        vt.co = matrix @ Vector((x, y, z))
    return vs


def rot_rand(tilt=0.4):
    return (Matrix.Rotation(rnd.uniform(0, math.tau), 4, 'Z') @ Matrix.Rotation(rnd.uniform(-tilt, tilt), 4, 'X')
            @ Matrix.Rotation(rnd.uniform(-tilt, tilt), 4, 'Y'))


PLATE_FLOOR = 0.065


def make_plate(prefix, col, line_col):
    # make_curry.py と同じ形のお皿(ふちに線)
    prof = [(0.0005, 0.022), (0.5, 0.022), (0.53, 0.0), (0.6, 0.0), (0.63, 0.03),
            (1.0, 0.135), (1.045, 0.152), (1.05, 0.165), (1.03, 0.175), (0.99, 0.168),
            (0.7, 0.075), (0.62, PLATE_FLOOR), (0.0005, PLATE_FLOOR)]
    spin_profile(prefix + "Plate", prof, make_mat(prefix + "Plate", col, 0.2))
    if line_col is not None:
        line = [(0.985, 0.1725), (1.0, 0.176), (1.015, 0.177), (1.03, 0.1795)]
        spin_profile(prefix + "PlateLine", line, make_mat(prefix + "PlateLine", line_col, 0.25))


def join_all(prefix, name):
    parts = [ob for ob in bpy.data.objects if ob.name.startswith(prefix)]
    bpy.ops.object.select_all(action='DESELECT')
    for ob in parts:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name
    ob.data.name = name
    return ob


def export(ob):
    if not EXPORT_DIR:
        return
    path = os.path.join(EXPORT_DIR, ob.name + ".fbx")
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options='FBX_SCALE_UNITS',
                             axis_forward='-Z', axis_up='Y', use_mesh_modifiers=True, mesh_smooth_type='FACE')
    print("[make_dishes] 書き出した:", path)


# ================= ベーコンエッグ =================
def bacon_strip(bm, length, width, center, angle, phase):
    # 波打つうすい帯(あとで厚みを付ける)。脂身(白っぽい)と赤身が、長い方向にしま模様
    nx, ny = 48, 8
    rows = []
    m = Matrix.Translation(center) @ Matrix.Rotation(angle, 4, 'Z')
    for i in range(nx + 1):
        x = (i / nx - 0.5) * length
        row = []
        for j in range(ny + 1):
            y = (j / ny - 0.5) * width
            # 長い方向に大きく波打ち、ふちはちぢれる
            z = 0.035 * math.sin(x * 9.0 + phase) + 0.012 * math.sin(x * 23.0 + y * 9.0)
            yy = y + 0.012 * math.sin(x * 17.0 + phase)
            row.append(bm.verts.new(m @ Vector((x, yy, z))))
        rows.append(row)
    for i in range(nx):
        for j in range(ny):
            f = bm.faces.new((rows[i][j], rows[i + 1][j], rows[i + 1][j + 1], rows[i][j + 1]))
            band = j / ny
            f.material_index = 1 if (0.22 < band < 0.36 or 0.68 < band < 0.8) else 0   # 脂身のすじ


def make_bacon_egg():
    P = "BE_"
    make_plate(P, (196, 218, 236), (48, 92, 160))   # 白身が見えるように、うすい水色のお皿
    # ベーコン2枚
    bm = bmesh.new()
    bacon_strip(bm, 1.25, 0.3, Vector((-0.05, 0.42, PLATE_FLOOR + 0.06)), math.radians(-8), 0.0)
    bacon_strip(bm, 1.2, 0.28, Vector((0.08, 0.1, PLATE_FLOOR + 0.07)), math.radians(4), 1.7)
    ob = to_object(P + "Bacon", bm, [make_mat(P + "BaconLean", (176, 62, 52), 0.45),
                                     make_mat(P + "BaconFat", (240, 214, 190), 0.4)])
    solidify(ob, 0.028)

    # 目玉焼き(白身はふちが波打つ平たい形、黄身はつやのある半球)
    bm = bmesh.new()
    egg_c = Vector((-0.18, -0.38, PLATE_FLOOR))
    for v in sphere_verts(bm, 64, 16):
        x, y, z = v.co
        ang = math.atan2(y, x)
        r = 0.5 * (1.0 + 0.1 * math.sin(ang * 3.0 + 0.4) + 0.06 * math.sin(ang * 5.0 + 1.1) + 0.04 * math.sin(ang * 9.0))
        zz = (0.045 if z > 0 else 0.004) * z
        zz += 0.02 * max(0.0, 1.0 - (x * x + y * y) * 2.5) * (1 if z > 0 else 0)   # 真ん中が少しふくらむ
        v.co = egg_c + Vector((x * r * 1.15, y * r, zz + 0.01))
    to_object(P + "EggWhite", bm, make_mat(P + "EggWhite", (250, 249, 244), 0.3))
    bm = bmesh.new()
    for v in sphere_verts(bm, 32, 16):
        x, y, z = v.co
        v.co = egg_c + Vector((0.08 + x * 0.17, 0.02 + y * 0.17, 0.05 + (z * 0.11 if z > 0 else z * 0.01)))
    to_object(P + "Yolk", bm, make_mat(P + "Yolk", (255, 168, 18), 0.12))

    # ミニトマト2つ(へたつき)と、レタス1枚
    bm = bmesh.new()
    cal = bmesh.new()
    for c in [Vector((0.58, -0.32, PLATE_FLOOR + 0.12)), Vector((0.7, -0.05, PLATE_FLOOR + 0.12))]:
        uvsphere(bm, 24, 14, Matrix.Translation(c) @ Matrix.Diagonal((0.13, 0.13, 0.12, 1.0)))
        for k in range(5):
            a = k * math.tau / 5
            m = (Matrix.Translation(c + Vector((math.cos(a) * 0.04, math.sin(a) * 0.04, 0.115))) @ Matrix.Rotation(a, 4, 'Z'))
            rounded_box(cal, (0.08, 0.025, 0.012), m, power=0.5, u=10, v=6)
        uvsphere(cal, 8, 6, Matrix.Translation(c + Vector((0, 0, 0.13))) @ Matrix.Diagonal((0.012, 0.012, 0.03, 1.0)))
    to_object(P + "Tomato", bm, make_mat(P + "Tomato", (220, 30, 28), 0.15))
    to_object(P + "TomatoCalyx", cal, make_mat(P + "TomatoCalyx", (60, 130, 40), 0.5))
    bm = bmesh.new()
    lettuce_leaf(bm, Vector((0.62, -0.2, PLATE_FLOOR + 0.03)), (0.4, 0.3), math.radians(70), 0.0)
    to_object(P + "Lettuce", bm, make_mat(P + "Lettuce", (128, 196, 70), 0.5))


# ================= 海鮮丼 =================
def make_kaisendon():
    P = "KD_"
    # どんぶり(外は黒っぽい漆、内は朱色)
    outer = [(0.0005, 0.06), (0.42, 0.06), (0.45, 0.0), (0.55, 0.0), (0.58, 0.07),
             (0.8, 0.3), (0.98, 0.62), (1.05, 0.82), (1.06, 0.86)]
    inner = [(1.06, 0.86), (1.03, 0.875), (1.0, 0.85), (0.92, 0.62), (0.7, 0.32), (0.4, 0.17), (0.0005, 0.15)]
    spin_profile(P + "BowlOut", outer, make_mat(P + "BowlOut", (40, 22, 20), 0.25))
    spin_profile(P + "BowlIn", inner, make_mat(P + "BowlIn", (178, 34, 30), 0.25))
    # ご飯(どんぶりのふち近くまで、少し山にする)
    rice_mat = make_mat(P + "Rice", (236, 232, 220), 0.55)
    top = 0.66
    bm = bmesh.new()
    for v in sphere_verts(bm, 48, 16):
        x, y, z = v.co
        r = 0.9
        zz = top + (0.07 * z if z > 0 else -0.25 * abs(z))
        v.co = Vector((x * r, y * r, zz))
    to_object(P + "Rice", bm, rice_mat)
    bm = bmesh.new()
    for i in range(240):
        a = rnd.uniform(0, math.tau)
        r = math.sqrt(rnd.uniform(0, 1)) * 0.86
        x, y = math.cos(a) * r, math.sin(a) * r
        z = top + 0.07 * math.sqrt(max(0.0, 1 - (r / 0.9) ** 2))
        m = Matrix.Translation((x, y, z + 0.008)) @ Matrix.Rotation(rnd.uniform(0, math.pi), 4, 'Z') @ Matrix.Rotation(rnd.uniform(-0.4, 0.4), 4, 'X')
        uvsphere(bm, 8, 5, m @ Matrix.Diagonal((0.034, 0.016, 0.014, 1.0)))
    to_object(P + "RiceGrains", bm, rice_mat)

    # 刺身: まぐろ・もどりがつお・いわし を、真ん中から外へ向けて扇のように並べる(少しそらせる)
    # (2026-12-18: 献立の食材を たい・ひらめ から もどりがつお・いわし に変えた)
    kinds = [("Maguro", (176, 22, 40), 0.25, 0.0, None),
             ("Katsuo", (128, 30, 36), 0.25, 1.0, (92, 104, 124)),    # 赤黒い身に、銀色っぽい皮目
             ("Iwashi", (222, 170, 156), 0.25, 2.0, (150, 172, 196))]  # うすいピンクの身に、青い銀色の皮目
    for name, col, rough, k, skin in kinds:
        edge_bm = bmesh.new()   # 皮目のふち
        bm = bmesh.new()
        base = math.radians(90 + k * 120)
        for i in range(3):
            a = base + math.radians((i - 1) * 32)
            dist = 0.42
            c = Vector((math.cos(a) * dist, math.sin(a) * dist, top + 0.1 + i * 0.012))
            m = Matrix.Translation(c) @ Matrix.Rotation(a, 4, 'Z') @ Matrix.Rotation(math.radians(-10), 4, 'Y')
            rounded_box(bm, (0.5, 0.22, 0.06), m, power=0.3, bend=0.03)
            if skin is not None:
                m2 = m @ Matrix.Translation((0, 0.1, 0.012))
                rounded_box(edge_bm, (0.5, 0.035, 0.05), m2, power=0.3, bend=0.03, u=16, v=6)
        to_object(P + name, bm, make_mat(P + name, col, rough))
        if skin is not None:
            to_object(P + name + "Skin", edge_bm, make_mat(P + name + "Skin", skin, 0.15, 0.3))
        else:
            edge_bm.free()

    # いくら(真ん中に、つやつやの小さなつぶ)・大葉・わさび
    bm = bmesh.new()
    for i in range(26):
        a = rnd.uniform(0, math.tau)
        r = math.sqrt(rnd.uniform(0, 1)) * 0.17
        uvsphere(bm, 10, 7, Matrix.Translation((math.cos(a) * r, math.sin(a) * r, top + 0.15 + rnd.uniform(0, 0.04)))
                 @ Matrix.Diagonal((0.04, 0.04, 0.04, 1.0)))
    to_object(P + "Ikura", bm, make_mat(P + "Ikura", (255, 96, 10), 0.05))
    bm = bmesh.new()
    leaf_c = Vector((-0.55, -0.42, top + 0.09))
    for v in sphere_verts(bm, 40, 10):
        x, y, z = v.co
        ang = math.atan2(y, x)
        saw = 1.0 + 0.05 * abs(math.sin(ang * 14.0))   # ふちのぎざぎざ
        vv = Vector((x * 0.24 * saw * (1.0 - 0.35 * abs(y)), y * 0.15 * saw, z * 0.008 + 0.03 * (x * x)))
        v.co = leaf_c + Matrix.Rotation(math.radians(40), 3, 'Z') @ vv
    to_object(P + "Shiso", bm, make_mat(P + "Shiso", (52, 140, 46), 0.45))
    bm = bmesh.new()
    for v in sphere_verts(bm, 20, 12):
        x, y, z = v.co
        bump = 1.0 + 0.12 * math.sin(x * 9 + z * 7) * math.sin(y * 8)
        v.co = leaf_c + Vector((0.05, 0.03, 0.06)) + Vector((x * 0.09, y * 0.08, abs(z) * 0.07 if z > 0 else z * 0.01)) * bump
    to_object(P + "Wasabi", bm, make_mat(P + "Wasabi", (150, 196, 70), 0.6))


# ================= 肉じゃが =================
def make_nikujaga():
    P = "NJ_"
    # 深めのお皿(外はこげ茶、内はクリーム色の釉薬)
    outer = [(0.0005, 0.04), (0.4, 0.04), (0.43, 0.0), (0.52, 0.0), (0.56, 0.05),
             (0.85, 0.22), (1.02, 0.4), (1.06, 0.44)]
    inner = [(1.06, 0.44), (1.03, 0.455), (0.98, 0.42), (0.8, 0.24), (0.5, 0.13), (0.0005, 0.11)]
    spin_profile(P + "BowlOut", outer, make_mat(P + "BowlOut", (96, 60, 40), 0.35))
    spin_profile(P + "BowlIn", inner, make_mat(P + "BowlIn", (226, 214, 188), 0.25))
    # 煮汁
    soup = 0.2
    bm = bmesh.new()
    for v in sphere_verts(bm, 48, 12):
        x, y, z = v.co
        v.co = Vector((x * 0.78, y * 0.78, soup + (0.005 * z if z > 0 else 0.08 * z)))
    to_object(P + "Soup", bm, make_mat(P + "Soup", (150, 90, 36), 0.1))

    spots = []

    def spot(rmax, minDist):
        for _ in range(300):
            a = rnd.uniform(0, math.tau)
            r = math.sqrt(rnd.uniform(0, 1)) * rmax
            p = Vector((math.cos(a) * r, math.sin(a) * r))
            if all((p - s).length >= minDist for s in spots):
                spots.append(p)
                return p
        return Vector((rnd.uniform(-rmax, rmax), rnd.uniform(-rmax, rmax)))

    # じゃがいも(大きめで角の丸いかたまり。ふちが少し煮くずれて色が濃い)
    bm = bmesh.new()
    for i in range(6):
        p = spot(0.55, 0.3)
        s = rnd.uniform(0.9, 1.15)
        rounded_box(bm, (0.3 * s, 0.26 * s, 0.22 * s), Matrix.Translation((p.x, p.y, soup + 0.07)) @ rot_rand(0.5), power=0.6)
    to_object(P + "Potato", bm, make_mat(P + "Potato", (232, 176, 84), 0.5))
    # にんじん(乱切り: とがった形)
    bm = bmesh.new()
    for i in range(5):
        p = spot(0.6, 0.22)
        vs = rounded_box(bm, (0.2, 0.12, 0.1), Matrix.Identity(4), power=0.5)
        m = Matrix.Translation((p.x, p.y, soup + 0.08)) @ rot_rand(0.6)
        for v in vs:
            x, y, z = v.co
            k = 0.35 + 0.65 * (x / 0.1 + 1) / 2   # 片方を細くして、くさびの形に
            v.co = m @ Vector((x, y * k, z * k))
    to_object(P + "Carrot", bm, make_mat(P + "Carrot", (232, 104, 30), 0.4))
    # 牛肉(うすくて、くしゃっと波打つ)
    bm = bmesh.new()
    for i in range(5):
        p = spot(0.6, 0.18)
        m = Matrix.Translation((p.x, p.y, soup + 0.1)) @ rot_rand(0.4)
        nx, ny = 12, 8
        rows = []
        ph = rnd.uniform(0, math.tau)
        for a in range(nx + 1):
            row = []
            for b in range(ny + 1):
                x = (a / nx - 0.5) * 0.36
                y = (b / ny - 0.5) * 0.2
                z = 0.04 * math.sin(x * 18 + ph) + 0.025 * math.sin(y * 25 + ph * 2)
                row.append(bm.verts.new(m @ Vector((x, y, z))))
            rows.append(row)
        for a in range(nx):
            for b in range(ny):
                bm.faces.new((rows[a][b], rows[a + 1][b], rows[a + 1][b + 1], rows[a][b + 1]))
    ob = to_object(P + "Beef", bm, make_mat(P + "Beef", (146, 90, 60), 0.45))
    solidify(ob, 0.02)
    # 玉ねぎ(うすい弓の形。少しすき通った色)
    bm = bmesh.new()
    for i in range(6):
        p = spot(0.65, 0.12)
        m = Matrix.Translation((p.x, p.y, soup + 0.05)) @ rot_rand(0.7)
        n = 10
        ring = []
        for k in range(n + 1):
            a = math.radians(-60 + 120 * k / n)
            for h in (-0.03, 0.03):
                ring.append(bm.verts.new(m @ Vector((math.cos(a) * 0.12, math.sin(a) * 0.12, h))))
        for k in range(n):
            bm.faces.new((ring[2 * k], ring[2 * k + 2], ring[2 * k + 3], ring[2 * k + 1]))
    ob = to_object(P + "Onion", bm, make_mat(P + "Onion", (236, 216, 160), 0.3))
    solidify(ob, 0.015)
    # きぬさや(緑のうすいさや)を上にかざる
    bm = bmesh.new()
    for i in range(3):
        a = math.radians(30 + i * 25)
        c = Vector((math.cos(a) * 0.12, math.sin(a) * 0.12, soup + 0.25))
        m = Matrix.Translation(c) @ Matrix.Rotation(a + 1.2, 4, 'Z') @ Matrix.Rotation(math.radians(15), 4, 'X')
        vs = rounded_box(bm, (0.26, 0.08, 0.025), Matrix.Identity(4), power=0.7, u=16, v=8)
        for v in vs:
            x, y, z = v.co
            v.co = m @ Vector((x, y * (1 - (2 * x / 0.26) ** 2) ** 0.5 if abs(2 * x / 0.26) < 1 else 0.0, z))
    to_object(P + "Snowpea", bm, make_mat(P + "Snowpea", (70, 160, 50), 0.4))


# ================= えびサラダ =================
def lettuce_leaf(bm, center, size, angle, tilt):
    # ふちがひらひら波打つ葉っぱ
    m = Matrix.Translation(center) @ Matrix.Rotation(angle, 4, 'Z') @ Matrix.Rotation(tilt, 4, 'X')
    for v in sphere_verts(bm, 48, 12):
        x, y, z = v.co
        r2 = x * x + y * y
        ang = math.atan2(y, x)
        ruffle = 0.035 * r2 * math.sin(ang * 7.0) + 0.03 * r2 * math.sin(ang * 3.0 + 1.0)
        v.co = m @ Vector((x * size[0], y * size[1], z * 0.012 + ruffle + 0.06 * r2))


def shrimp(bm, center, angle, scale):
    # ゆでえび: C の字に曲がった、だんだん細くなる筒(赤いしまと白いしま)と、しっぽ
    m = Matrix.Translation(center) @ Matrix.Rotation(angle, 4, 'Z') @ Matrix.Diagonal((scale, scale, scale, 1.0))
    rings = 28
    seg = 12
    Rc = 0.13
    prev = None
    first = None
    end_c = None
    for i in range(rings + 1):
        t = i / rings
        phi = math.radians(-20 + 230 * t)
        pc = Vector((math.cos(phi) * Rc, math.sin(phi) * Rc, 0.0))
        tangent = Vector((-math.sin(phi), math.cos(phi), 0.0))
        outward = Vector((math.cos(phi), math.sin(phi), 0.0))
        up = Vector((0, 0, 1))
        rt = 0.075 * (1.0 - 0.62 * t)
        ring = []
        for j in range(seg):
            a = j * math.tau / seg
            off = outward * math.cos(a) * rt + up * math.sin(a) * rt * 0.85
            ring.append(bm.verts.new(m @ (pc + off + up * rt * 0.85)))
        if prev is not None:
            band = (i // 3) % 2
            for j in range(seg):
                f = bm.faces.new((prev[j], prev[(j + 1) % seg], ring[(j + 1) % seg], ring[j]))
                a = (j + 0.5) * math.tau / seg
                # 背中(外側と上)が赤く、おなか(内側)は白
                f.material_index = 0 if (math.cos(a) > -0.3 or math.sin(a) > 0.6) and band == 0 else (2 if math.cos(a) > -0.3 else 1)
        else:
            first = ring
        prev = ring
        end_c, end_t, end_rt = pc, tangent, rt
    bm.faces.new(list(reversed(first))).material_index = 1
    bm.faces.new(prev).material_index = 0
    # しっぽ(2枚の平たい羽)
    for side in (-1, 1):
        mm = (m @ Matrix.Translation(end_c + end_t * 0.05 + Vector((0, 0, end_rt * 0.85)))
              @ Matrix.Rotation(math.atan2(end_t.y, end_t.x) + side * 0.45, 4, 'Z'))
        rounded_box(bm, (0.1, 0.06, 0.012), mm, power=0.6, u=12, v=6)   # 色は赤(material_index 0)


def make_ebi_salad():
    P = "ES_"
    make_plate(P, (250, 250, 248), (90, 150, 120))
    # レタス(数枚を重ねる)
    bm = bmesh.new()
    for i in range(6):
        a = i * math.tau / 6 + rnd.uniform(-0.2, 0.2)
        c = Vector((math.cos(a) * 0.35, math.sin(a) * 0.35, PLATE_FLOOR + 0.04 + i * 0.008))
        lettuce_leaf(bm, c, (0.42, 0.3), a, math.radians(12))
    to_object(P + "Lettuce", bm, make_mat(P + "Lettuce", (122, 192, 66), 0.5))
    # ブロッコリー(茎 + つぶつぶの頭)
    stem = bmesh.new()
    head = bmesh.new()
    for i in range(4):
        a = math.radians(30 + i * 90) + rnd.uniform(-0.2, 0.2)
        c = Vector((math.cos(a) * 0.48, math.sin(a) * 0.48, PLATE_FLOOR + 0.12))
        tilt = Matrix.Rotation(rnd.uniform(-0.4, 0.4), 4, 'X') @ Matrix.Rotation(rnd.uniform(-0.4, 0.4), 4, 'Y')
        m = Matrix.Translation(c) @ tilt
        bmesh.ops.create_cone(stem, cap_ends=True, segments=12, radius1=0.06, radius2=0.045, depth=0.18, matrix=m)
        for k in range(9):
            b = rnd.uniform(0, math.tau)
            r = rnd.uniform(0.0, 0.09)
            p = Vector((math.cos(b) * r, math.sin(b) * r, 0.13 + 0.04 * (1 - r / 0.09)))
            s = rnd.uniform(0.06, 0.08)
            uvsphere(head, 12, 8, m @ Matrix.Translation(p) @ Matrix.Diagonal((s, s, s * 0.85, 1.0)))
    to_object(P + "BroccoliStem", stem, make_mat(P + "BroccoliStem", (150, 196, 92), 0.5))
    to_object(P + "Broccoli", head, make_mat(P + "Broccoli", (46, 120, 40), 0.65))
    # ゆでえび(真ん中に並べる)
    bm = bmesh.new()
    for i in range(5):
        a = i * math.tau / 5 + 0.3
        c = Vector((math.cos(a) * 0.26, math.sin(a) * 0.26, PLATE_FLOOR + 0.14 + (i % 2) * 0.03))
        shrimp(bm, c, a + math.radians(100), 1.5)
    to_object(P + "Shrimp", bm, [make_mat(P + "ShrimpRed", (236, 82, 46), 0.3),
                                 make_mat(P + "ShrimpWhite", (250, 232, 222), 0.3),
                                 make_mat(P + "ShrimpOrange", (250, 156, 110), 0.3)])
    # オリーブオイル(つやのある黄色いしずく)
    bm = bmesh.new()
    for i in range(16):
        a = rnd.uniform(0, math.tau)
        r = rnd.uniform(0.1, 0.6)
        uvsphere(bm, 10, 6, Matrix.Translation((math.cos(a) * r, math.sin(a) * r, PLATE_FLOOR + 0.16 + rnd.uniform(0, 0.04)))
                 @ Matrix.Diagonal((0.035, 0.03, 0.008, 1.0)))
    to_object(P + "Oil", bm, make_mat(P + "Oil", (226, 196, 60), 0.03))


DISH_BUILDERS = {
    "BaconEgg": ("BE_", "Dish_BaconEgg", make_bacon_egg),
    "Kaisendon": ("KD_", "Dish_Kaisendon", make_kaisendon),
    "Nikujaga": ("NJ_", "Dish_Nikujaga", make_nikujaga),
    "EbiSalad": ("ES_", "Dish_EbiSalad", make_ebi_salad),
}


def main():
    ensure_object_mode()
    for i, key in enumerate(DISHES):
        prefix, name, build = DISH_BUILDERS[key]
        remove_old(prefix, name)
        build()
        ob = join_all(prefix, name)
        export(ob)                       # 書き出しは真ん中に置いたまま
        ob.location.x = i * GAP          # Blender の中では横に並べて見やすくする
        print("[make_dishes] できた:", name, len(ob.data.vertices), "頂点")


main()

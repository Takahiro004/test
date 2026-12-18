# カレーライスの3Dモデルを作る Blender 用スクリプト(詰め放題バトル。献立がそろったときの演出に使う)
#
# 使い方(Blender 2.9 以降):
#   1. Blender を開く → 上のタブの「Scripting」
#   2. 真ん中のテキストの所の「開く」(Open)で、このファイル(Tools/blender/make_curry.py)を選ぶ
#   3. ▶(Run Script)を押す → 「Dish_Curry」というカレーができる(前に作ったものは作り直す)
#   4. 色を見るときは、3Dビューの上の丸いボタンの「マテリアルプレビュー」にする
#   5. Unity に入れるときは、下の EXPORT_PATH に書き出し先(例: r"C:\Users\...\test\Assets\Models\Dish_Curry.fbx")を書いて、もう一度 ▶
#      (空のままなら書き出さない。Blender の元ファイル .blend はリポジトリに入れない)
#
# 形はすべてこのスクリプトで作る(オリジナル)。大きさ: お皿の直径が約 2.1(Unity では 2.1 m。演出側で大きさを合わせる)
# 形を変えたいときは、下の「調整する所」の数字を変えて ▶ を押し直す

import math
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

# ---------------- 調整する所 ----------------
EXPORT_PATH = ""      # 書き出し先(.fbx)。空なら書き出さない
SEED = 7              # 具やご飯つぶの並び方(数字を変えると並びが変わる)
RICE_GRAINS = 260     # ご飯つぶの数
POTATO = 5            # じゃがいもの数
CARROT = 5            # にんじんの数
BEEF = 4              # 牛肉の数
PICKLES = 10          # 福神漬けの数

# 色は 0〜255(画像ソフトと同じ数字。見たままの色)
COL_PLATE = (242, 241, 236)
COL_PLATE_LINE = (52, 96, 170)
COL_RICE = (236, 232, 220)
COL_ROUX = (150, 78, 20)
COL_POTATO = (240, 196, 96)
COL_CARROT = (238, 110, 24)
COL_BEEF = (98, 52, 30)
COL_PICKLE = (210, 36, 48)
# --------------------------------------------

NAME = "Dish_Curry"
rnd = random.Random(SEED)

PLATE_FLOOR = 0.065   # お皿の内側の底の高さ
RICE_C = Vector((-0.3, 0.06, PLATE_FLOOR))
RICE_R = Vector((0.5, 0.56, 0.27))
ROUX_C = Vector((0.24, -0.03, PLATE_FLOOR))
ROUX_R = Vector((0.52, 0.62, 0.11))


def ensure_object_mode():
    ob = bpy.context.view_layer.objects.active
    if ob is not None and ob.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')


def remove_old():
    # 前に作ったカレー(Dish_Curry と Curry_ の部品)だけを消す。ほかの物はさわらない
    for ob in list(bpy.data.objects):
        if ob.name == NAME or ob.name.startswith("Curry_"):
            bpy.data.objects.remove(ob, do_unlink=True)
    for me in list(bpy.data.meshes):
        if me.users == 0 and (me.name == NAME or me.name.startswith("Curry_")):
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
    mat.diffuse_color = (color[0], color[1], color[2], 1.0)   # 3Dビューの「ソリッド」でも色が見えるように
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf is not None:
        bsdf.inputs["Base Color"].default_value = (color[0], color[1], color[2], 1.0)
        bsdf.inputs["Roughness"].default_value = rough
        bsdf.inputs["Metallic"].default_value = metal
    return mat


def to_object(name, bm, mat, smooth):
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = smooth
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    me.materials.append(mat)
    return ob


def uvsphere(bm, u, v, matrix):
    # Blender 3.0 から radius、それより前は diameter(中身は半径)
    try:
        return bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=1.0, matrix=matrix)
    except TypeError:
        return bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, diameter=1.0, matrix=matrix)


def bevel(ob, width, segments):
    # 角を丸める(モディファイアを付けて、すぐ確定する)
    mod = ob.modifiers.new("Bevel", 'BEVEL')
    mod.width = width
    mod.segments = segments
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier=mod.name)


# ---------- お皿(断面を1周まわして作る。ふちに青い線) ----------
def make_plate():
    prof = [  # (半径, 高さ) 裏の真ん中 → 高台 → 外側 → ふち → 内側 → 表の真ん中
        (0.0005, 0.022), (0.5, 0.022), (0.53, 0.0), (0.6, 0.0), (0.63, 0.03),
        (1.0, 0.135), (1.045, 0.152), (1.05, 0.165), (1.03, 0.175), (0.99, 0.168),
        (0.7, 0.075), (0.62, PLATE_FLOOR), (0.0005, PLATE_FLOOR),
    ]
    bm = bmesh.new()
    verts = [bm.verts.new((r, 0.0, z)) for r, z in prof]
    edges = [bm.edges.new((verts[i], verts[i + 1])) for i in range(len(verts) - 1)]
    bmesh.ops.spin(bm, geom=verts + edges, cent=(0, 0, 0), axis=(0, 0, 1), angle=math.tau, steps=96)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0015)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    plate = to_object("Curry_Plate", bm, make_mat("Curry_Plate", COL_PLATE, 0.2), True)

    # ふちの青い線(ふちの上にうすく乗せる)
    bm = bmesh.new()
    line = [(0.985, 0.171), (1.0, 0.1745), (1.015, 0.1755), (1.03, 0.178)]
    verts = [bm.verts.new((r, 0.0, z + 0.0015)) for r, z in line]
    edges = [bm.edges.new((verts[i], verts[i + 1])) for i in range(len(verts) - 1)]
    bmesh.ops.spin(bm, geom=verts + edges, cent=(0, 0, 0), axis=(0, 0, 1), angle=math.tau, steps=96)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    to_object("Curry_PlateLine", bm, make_mat("Curry_PlateLine", COL_PLATE_LINE, 0.25), True)
    return plate


# ---------- ご飯(こんもりした山 + ご飯つぶ) ----------
def rice_surface(dx, dy):
    # 山の表面の点と、外向きの向き。dx, dy は -1〜1 の範囲(上から見た位置)
    dz = math.sqrt(max(0.0, 1.0 - dx * dx - dy * dy))
    p = Vector((RICE_C.x + RICE_R.x * dx, RICE_C.y + RICE_R.y * dy, RICE_C.z + RICE_R.z * dz))
    n = Vector((dx / RICE_R.x, dy / RICE_R.y, dz / RICE_R.z)).normalized()
    return p, n


def make_rice():
    bm = bmesh.new()
    uvsphere(bm, 48, 24, Matrix.Identity(4))
    for v in bm.verts:
        x, y, z = v.co
        if z < 0:
            z *= 0.02                                   # 下半分はつぶして、お皿の上に乗せる
        bump = 1.0 + 0.04 * math.sin(x * 9.0 + y * 4.0) * math.cos(y * 8.0)   # 少しでこぼこ
        v.co = Vector((RICE_C.x + RICE_R.x * x * bump, RICE_C.y + RICE_R.y * y * bump, RICE_C.z + RICE_R.z * z * bump))
    mat = make_mat("Curry_Rice", COL_RICE, 0.55)
    to_object("Curry_Rice", bm, mat, True)

    # ご飯つぶ: 山の表面に、細長いつぶを向きばらばらに並べる(カレーより上に出ている所だけ)
    bm = bmesh.new()
    placed = 0
    tries = 0
    while placed < RICE_GRAINS and tries < RICE_GRAINS * 20:
        tries += 1
        a = rnd.uniform(0, math.tau)
        r = math.sqrt(rnd.uniform(0, 0.97))
        dx, dy = r * math.cos(a), r * math.sin(a)
        p, n = rice_surface(dx, dy)
        if p.z < PLATE_FLOOR + 0.06 and p.x > RICE_C.x + 0.1:
            continue                                    # カレーに沈む所には置かない
        rot = n.to_track_quat('Z', 'Y').to_matrix().to_4x4() @ Matrix.Rotation(rnd.uniform(0, math.pi), 4, 'Z')
        s = rnd.uniform(0.85, 1.15)
        m = Matrix.Translation(p + n * 0.006) @ rot @ Matrix.Diagonal((0.034 * s, 0.016 * s, 0.014 * s, 1.0))
        uvsphere(bm, 8, 5, m)
        placed += 1
    to_object("Curry_RiceGrains", bm, mat, True)


# ---------- カレーのルー(つやのある、うすい広がり。ふちは少し波打つ) ----------
def roux_height(x, y):
    # その位置のルーの表面の高さ(ルーの外なら None)
    ex = (x - ROUX_C.x) / ROUX_R.x
    ey = (y - ROUX_C.y) / ROUX_R.y
    e = ex * ex + ey * ey
    if e >= 1.0:
        return None
    return ROUX_C.z + ROUX_R.z * math.sqrt(1.0 - e)


def make_roux():
    bm = bmesh.new()
    uvsphere(bm, 64, 24, Matrix.Identity(4))
    for v in bm.verts:
        x, y, z = v.co
        ang = math.atan2(y, x)
        edge = 1.0 + 0.05 * math.sin(ang * 7.0) + 0.03 * math.sin(ang * 13.0 + 1.3)   # ふちの波
        if z < 0:
            z *= 0.02
        ripple = 1.0 + 0.12 * math.sin(x * 11.0) * math.sin(y * 9.0)                     # 表面のゆるい波
        v.co = Vector((ROUX_C.x + ROUX_R.x * x * edge, ROUX_C.y + ROUX_R.y * y * edge, ROUX_C.z + ROUX_R.z * z * ripple))
    to_object("Curry_Roux", bm, make_mat("Curry_Roux", COL_ROUX, 0.18), True)


# ---------- 具(じゃがいも・にんじん・牛肉。ルーに半分しずめる) ----------
def scatter_chunks():
    spots = []
    kinds = [("Curry_Potato", COL_POTATO, POTATO, (0.13, 0.12, 0.1), 0.45),
             ("Curry_Carrot", COL_CARROT, CARROT, (0.11, 0.09, 0.08), 0.35),
             ("Curry_Beef", COL_BEEF, BEEF, (0.14, 0.11, 0.06), 0.5)]
    for name, col, count, size, rough in kinds:
        bm = bmesh.new()
        n = 0
        tries = 0
        while n < count and tries < 400:
            tries += 1
            x = rnd.uniform(ROUX_C.x - ROUX_R.x * 0.8, ROUX_C.x + ROUX_R.x * 0.8)
            y = rnd.uniform(ROUX_C.y - ROUX_R.y * 0.8, ROUX_C.y + ROUX_R.y * 0.8)
            h = roux_height(x, y)
            if h is None or roux_height(x * 1.15 - ROUX_C.x * 0.15, y * 1.15 - ROUX_C.y * 0.15) is None:
                continue
            if any((Vector((x, y)) - s).length < 0.16 for s in spots):
                continue
            spots.append(Vector((x, y)))
            k = rnd.uniform(0.85, 1.15)
            rot = (Matrix.Rotation(rnd.uniform(0, math.tau), 4, 'Z') @ Matrix.Rotation(rnd.uniform(-0.5, 0.5), 4, 'X')
                   @ Matrix.Rotation(rnd.uniform(-0.5, 0.5), 4, 'Y'))
            m = Matrix.Translation((x, y, h - size[2] * 0.15)) @ rot @ Matrix.Diagonal((size[0] * k, size[1] * k, size[2] * k, 1.0))
            bmesh.ops.create_cube(bm, size=1.0, matrix=m)
            n += 1
        ob = to_object(name, bm, make_mat(name, col, rough), True)
        bevel(ob, 0.022, 3)


# ---------- 福神漬け(ご飯のわきに小さく) ----------
def make_pickles():
    bm = bmesh.new()
    base = Vector((RICE_C.x + 0.05, RICE_C.y - 0.6, PLATE_FLOOR))   # ご飯の手前のわき
    for i in range(PICKLES):
        a = rnd.uniform(0, math.tau)
        r = rnd.uniform(0, 0.11)
        p = base + Vector((math.cos(a) * r * 1.4, math.sin(a) * r * 0.7, 0.02 + rnd.uniform(0, 0.03)))
        rot = Matrix.Rotation(rnd.uniform(0, math.tau), 4, 'Z') @ Matrix.Rotation(rnd.uniform(-0.6, 0.6), 4, 'X')
        m = Matrix.Translation(p) @ rot @ Matrix.Diagonal((0.08, 0.045, 0.022, 1.0))
        bmesh.ops.create_cube(bm, size=1.0, matrix=m)
    ob = to_object("Curry_Pickles", bm, make_mat("Curry_Pickles", COL_PICKLE, 0.3), True)
    bevel(ob, 0.008, 2)


def join_all():
    parts = [ob for ob in bpy.data.objects if ob.name.startswith("Curry_")]
    bpy.ops.object.select_all(action='DESELECT')
    for ob in parts:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = NAME
    ob.data.name = NAME
    return ob


def export(ob):
    if not EXPORT_PATH:
        print("[make_curry] EXPORT_PATH が空なので書き出さない")
        return
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=EXPORT_PATH, use_selection=True, apply_scale_options='FBX_SCALE_UNITS',
                             axis_forward='-Z', axis_up='Y', use_mesh_modifiers=True, mesh_smooth_type='FACE')
    print("[make_curry] 書き出した:", EXPORT_PATH)


def main():
    ensure_object_mode()
    remove_old()
    make_plate()
    make_rice()
    make_roux()
    scatter_chunks()
    make_pickles()
    ob = join_all()
    export(ob)
    print("[make_curry] できた:", ob.name, len(ob.data.vertices), "頂点")


main()

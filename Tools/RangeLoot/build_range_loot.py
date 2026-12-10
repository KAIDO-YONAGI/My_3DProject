"""在 Blender 中制作攻击范围掉落物和脚底示踪箭头。"""
import bpy
import json
import math
from pathlib import Path
from mathutils import Vector

ROOT = Path(r'D:/Unity/Projects/My_3DProject')
OUT = ROOT / 'Assets/Core/Models/RangeLoot'
SOURCE = ROOT / 'Tools/RangeLoot'
OUT.mkdir(parents=True, exist_ok=True)
SOURCE.mkdir(parents=True, exist_ok=True)
COLLECTION = 'RangeLootModels'
collection = bpy.data.collections.get(COLLECTION)
if collection is None:
    collection = bpy.data.collections.new(COLLECTION)
    bpy.context.scene.collection.children.link(collection)
for obj in list(collection.objects):
    bpy.data.objects.remove(obj, do_unlink=True)

def material(name, color):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1)
    mat.use_nodes = True
    shader = mat.node_tree.nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value = (*color, 1)
    shader.inputs['Metallic'].default_value = 0.22
    shader.inputs['Roughness'].default_value = 0.28
    return mat

gold = material('RangeMultiplyGold', (1.0, 0.48, 0.045))
cyan = material('RangeAddCyan', (0.035, 0.85, 0.72))
red = material('EnemyArrowRed', (1.0, 0.018, 0.035))
font_path = Path('C:/Windows/Fonts/arialbd.ttf')
font = bpy.data.fonts.load(str(font_path)) if font_path.exists() else bpy.data.fonts.get('Bfont')
manifest = []

def link(obj):
    for owner in list(obj.users_collection):
        owner.objects.unlink(obj)
    collection.objects.link(obj)

def export(obj, filename):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=str(OUT / filename), use_selection=True,
        object_types={'MESH'}, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z', axis_up='Y', bake_anim=False, add_leaf_bones=False,
        use_mesh_modifiers=True, mesh_smooth_type='FACE', path_mode='AUTO')

for mode in ('Multiply', 'Add'):
    for step in range(1, 11):
        value = 1.0 + step / 10 if mode == 'Multiply' else step / 10
        label = f'x{value:.1f}' if mode == 'Multiply' else ('+1' if step == 10 else f'+{value:.1f}')
        name = f'Range{mode}_{step:02d}'
        curve = bpy.data.curves.new(name, 'FONT')
        curve.body = label
        curve.font = font
        curve.align_x = 'CENTER'
        curve.align_y = 'CENTER'
        curve.resolution_u = 8
        curve.extrude = 0.055
        curve.bevel_depth = 0.012
        curve.bevel_resolution = 2
        obj = bpy.data.objects.new(name, curve)
        collection.objects.link(obj)
        obj.rotation_euler.x = math.pi / 2
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        bpy.context.view_layer.update()
        bpy.ops.object.convert(target='MESH')
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        # 模型以可见网格中心为原点，旋转与浮动围绕字面中心。
        center = sum((Vector(corner) for corner in obj.bound_box), Vector()) / 8
        height = max(vertex.co.z for vertex in obj.data.vertices) - min(vertex.co.z for vertex in obj.data.vertices)
        factor = 0.65 / height
        for vertex in obj.data.vertices:
            vertex.co = (vertex.co - center) * factor
        bpy.context.view_layer.update()
        obj.data.materials.clear()
        obj.data.materials.append(gold if mode == 'Multiply' else cyan)
        export(obj, name + '.fbx')
        manifest.append({'name': name, 'label': label, 'operation': mode, 'value': round(value, 1),
                         'dimensions_blender': list(obj.dimensions), 'vertices': len(obj.data.vertices)})
        obj.location = ((step - 5.5) * 2.2, 0 if mode == 'Multiply' else 2.4, 1)
        obj.select_set(False)

# 箭头尖端是原点，主体位于尖端下方；FBX 导入后正 Y 指向脚底。
vertices = [(-0.46, -0.07, -1), (0.46, -0.07, -1), (0, -0.07, 0),
            (-0.46, 0.07, -1), (0.46, 0.07, -1), (0, 0.07, 0)]
faces = [(0, 2, 1), (3, 4, 5), (0, 1, 4, 3), (1, 2, 5, 4), (2, 0, 3, 5)]
mesh = bpy.data.meshes.new('EnemyFootArrow')
mesh.from_pydata(vertices, [], faces)
mesh.update()
arrow = bpy.data.objects.new('EnemyFootArrow', mesh)
collection.objects.link(arrow)
arrow.data.materials.append(red)
bevel = arrow.modifiers.new('EdgeBevel', 'BEVEL')
bevel.width = 0.012
bevel.segments = 2
export(arrow, 'EnemyFootArrow.fbx')
arrow.location = (0, -2.4, 1.5)
manifest.append({'name': 'EnemyFootArrow', 'dimensions_blender': list(arrow.dimensions)})
(SOURCE / 'models.json').write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding='utf-8')
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE / 'RangeLoot.blend'), copy=True)
print(json.dumps({'models': len(manifest), 'output': str(OUT), 'source': str(SOURCE / 'RangeLoot.blend')}))

"""Export a registered v46 Blender visual module, without writing the source .blend."""
import argparse
import hashlib
import json
import re
import sys
from pathlib import Path

import bpy
from mathutils import Vector


MODULES = {
    'factory.v46.return01.opaque-cover': {
        'source': '01 Opaque cover behind powered roller pickup',
        'node': 'Return01_Fixed_001_01_Opaque_cover_behind_powered_roller_pick',
        'group': 'Return01_Fixed',
        'groupOrigin': (.4, -13.5, .41),
        'frame': 1,
    },
}


def signature(mesh):
    def row(values):
        return [round(float(value), 7) for value in values]

    mesh.calc_loop_triangles()
    uv = mesh.uv_layers.active_render if hasattr(mesh.uv_layers, 'active_render') else mesh.uv_layers.active
    data = {
        'positions': [row(v.co) for v in mesh.vertices],
        'corners': [(list(t.vertices), t.material_index) for t in mesh.loop_triangles],
        'normals': [row(n.vector) for n in mesh.corner_normals],
        'uv': [row(l.uv) for l in uv.data] if uv else [],
        'materials': [mat.name for mat in mesh.materials],
    }
    return hashlib.sha256(json.dumps(data, sort_keys=True, separators=(',', ':')).encode()).hexdigest()


def bounds(obj, world=True):
    points = [obj.matrix_world @ v.co if world else v.co for v in obj.data.vertices]
    return [[round(function(p[i] for p in points), 7) for i in range(3)] for function in (min, max)]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--module', choices=MODULES, required=True)
    parser.add_argument('--revision', required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--verification-probe', action='store_true', help=argparse.SUPPRESS)
    args = parser.parse_args(sys.argv[sys.argv.index('--') + 1:])
    if not re.fullmatch(r'[a-zA-Z0-9][a-zA-Z0-9._-]{0,51}', args.revision):
        parser.error('Revision must be a short filename-safe identifier.')
    if args.verification_probe and not args.revision.startswith('probe-'):
        parser.error('The temporary verification revision must begin with probe-.')

    definition = MODULES[args.module]
    scene = bpy.context.scene
    if scene.name != 'Factory Warehouse v29' or not bpy.data.filepath:
        parser.error('Open the authorized v46 main scene in its .blend before export.')
    obj = scene.objects.get(definition['source'])
    if obj is None or obj.type != 'MESH' or obj.hide_render or not obj.visible_get():
        parser.error('The registered source must be present and visible in the active v46 main scene.')
    scene.frame_set(definition['frame'])
    bpy.context.view_layer.update()
    graph = bpy.context.evaluated_depsgraph_get()
    source = obj.evaluated_get(graph)
    mesh = bpy.data.meshes.new_from_object(source, preserve_all_data_layers=True, depsgraph=graph)
    if not mesh.polygons or not all(mesh.materials) or not len(mesh.uv_layers):
        parser.error('Evaluated geometry, UVs and material slots are required.')
    source_matrix = [round(float(source.matrix_world[r][c]), 7) for r in range(4) for c in range(4)]
    if args.verification_probe:
        mesh.vertices[0].co.x += .004
        mesh.update()

    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    stem = f'Return01_OpaqueCover_{args.revision}'
    fbx = output / (stem + '.fbx')
    manifest = output / (stem + '.json')
    if fbx.exists() or manifest.exists():
        parser.error('Export revisions are immutable. Choose a new revision or empty destination.')
    collection = bpy.data.collections.new('Temporary export | Return01 opaque cover')
    scene.collection.children.link(collection)
    root = bpy.data.objects.new('Factory_V46_LiftsAndDolly', None)
    collection.objects.link(root)
    mount = bpy.data.objects.new(definition['group'], None)
    collection.objects.link(mount)
    mount.parent = root
    mount.location = Vector(definition['groupOrigin'])
    export_node = bpy.data.objects.new(definition['node'], mesh)
    # Blender object names are globally unique. The canonical source uses a different human name.
    assert export_node.name == definition['node'], export_node.name
    collection.objects.link(export_node)
    export_node.parent = mount
    bpy.context.view_layer.update()
    export_node.matrix_world = source.matrix_world.copy()
    if layer := mesh.uv_layers.get('Equipment finish UV'):
        mesh.uv_layers.active = layer
        layer.active_render = True
    bpy.context.view_layer.update()
    assert (export_node.matrix_world.translation - source.matrix_world.translation).length < .00001
    bpy.ops.object.select_all(action='DESELECT')
    for entry in (root, mount, export_node):
        entry.select_set(True)
    bpy.context.view_layer.objects.active = root
    assert bpy.ops.export_scene.fbx(filepath=str(fbx), use_selection=True, object_types={'EMPTY', 'MESH'},
        axis_forward='-Z', axis_up='Y', global_scale=1, apply_unit_scale=True, bake_anim=False,
        add_leaf_bones=False, use_custom_props=False, path_mode='STRIP') == {'FINISHED'}
    header = {
        'schema': 1,
        'moduleId': args.module,
        'revision': args.revision,
        'sourceBlend': str(Path(bpy.data.filepath).resolve()),
        'sourceScene': scene.name,
        'sourceObject': definition['source'],
        'frame': definition['frame'],
        'node': definition['node'],
        'fbxFile': fbx.name,
        'fbxSha256': hashlib.sha256(fbx.read_bytes()).hexdigest(),
        'fingerprint': signature(mesh),
        'verificationProbe': args.verification_probe,
        'sourceMatrix': source_matrix,
        'triangles': len(mesh.loop_triangles),
        'materialSlots': [material.name for material in mesh.materials],
        'blenderBounds': bounds(export_node),
    }
    manifest.write_text(json.dumps(header, indent=2, ensure_ascii=False), encoding='utf-8')
    print(f'V46_MODULE_EXPORT {manifest} {header["fingerprint"]}', flush=True)


if __name__ == '__main__':
    main()

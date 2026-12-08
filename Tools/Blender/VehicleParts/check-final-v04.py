import bpy,json
from pathlib import Path
s=bpy.data.scenes['Vehicle_Parts_Workshop'];s.frame_set(1);bpy.context.view_layer.update();out=Path(bpy.data.filepath).parent
vehicle=bpy.data.objects['Part_Dashboard'].parent
exterior=list(bpy.data.collections['01_Exterior_Assembly'].objects)+list(bpy.data.collections['02_Transparent_Glass'].objects)
errors={o.name:max(abs(o.matrix_world[r][c]-vehicle.matrix_world[r][c]) for r in range(4) for c in range(4)) for o in exterior if o.type=='MESH'}
assert max(errors.values())<2e-6,errors
parts={o.name:[c.name for c in o.children] for o in s.objects if o.name.startswith('Part_')}
for name,children in parts.items():bpy.data.objects[name]['component_count']=len(children)
(out/'vehicle-v04-assemblies.json').write_text(json.dumps(parts,ensure_ascii=False,indent=2),encoding='utf-8')
bpy.context.window.scene=bpy.data.scenes['Review_Interior'];bpy.context.scene.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Car_Original_Parts_v04.blend'))
report={'assembled_source_meshes':len(errors),'max_transform_error':max(errors.values()),'part_roots':len(parts),'review_scenes':[n for n in ['Review_Interior','Review_Dashboard','Review_Engine'] if n in bpy.data.scenes],'active_scene':bpy.context.scene.name,'save_path':bpy.data.filepath}
(out/'vehicle-v04-layout-check.json').write_text(json.dumps(report,indent=2),encoding='utf-8');print(json.dumps(report))

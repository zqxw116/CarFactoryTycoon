import bpy,json
from pathlib import Path
from mathutils import Vector
s=bpy.context.scene;root=Path(bpy.data.filepath).parent
for name in ['Headlight_L','Headlight_R']:
 o=bpy.data.objects[name];print(name,[[round(min(v.co[k] for v in o.data.vertices),6),round(max(v.co[k] for v in o.data.vertices),6)] for k in range(3)])
m=bpy.data.objects['Body_Remainder'].data
out={'vertices':[list(v.co) for v in m.vertices],'faces':[{'i':p.index,'verts':list(p.vertices),'center':list(p.center),'normal':list(p.normal)} for p in m.polygons]}
(root/'body-geometry-inspection.json').write_text(json.dumps(out),encoding='utf-8')
for name,pos,target,scale in [('side-left',(-1.1,0,.35),(.8,0,.30),1.14),('top',(.8,0,2),(.8,0,0),1.12),('front-empty',(.8,-1.6,.28),(.8,-.4,.25),.69)]:
 if name=='front-empty':
  for n in ['Headlight_L','Headlight_R','Grille_Front']:bpy.data.objects[n].hide_render=True
 c=s.camera;c.location=pos;c.rotation_euler=(Vector(target)-c.location).to_track_quat('-Z','Y').to_euler();c.data.ortho_scale=scale
 s.render.resolution_x=1000;s.render.resolution_y=700;s.render.filepath=str(root/(name+'-inspect.png'));bpy.ops.render.render(write_still=True)
for n in ['Headlight_L','Headlight_R','Grille_Front']:bpy.data.objects[n].hide_render=False

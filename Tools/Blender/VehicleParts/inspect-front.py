import bpy,json
from pathlib import Path
from mathutils import Vector
s=bpy.context.scene;s.frame_set(1)
root=Path(bpy.data.filepath).parent
bpy.ops.wm.save_as_mainfile(filepath=str(root/"Car_Original_Parts_v02.blend"))
body=bpy.data.objects["Body_Remainder"]
print("BODY",list(body.location),"HEADLIGHT",list(bpy.data.objects["Headlight_L"].location))
m=body.data;adj=[[] for v in m.vertices]
for e in m.edges:
 a,b=e.vertices;adj[a].append(b);adj[b].append(a)
seen=set();groups=[]
for v in m.vertices:
 if v.index in seen:continue
 stack=[v.index];seen.add(v.index);ids=[]
 while stack:
  i=stack.pop();ids.append(i)
  for j in adj[i]:
   if j not in seen:seen.add(j);stack.append(j)
 ps=[m.vertices[i].co for i in ids]
 groups.append({"verts":len(ids),"lo":[round(min(v[k] for v in ps),5) for k in range(3)],"hi":[round(max(v[k] for v in ps),5) for k in range(3)],"seed":ids[0]})
print(json.dumps(groups))
c=s.camera;c.location=(.80,-1.55,.35);c.rotation_euler=(Vector((.8,-.40,.29))-c.location).to_track_quat('-Z','Y').to_euler();c.data.type='ORTHO';c.data.ortho_scale=.72
s.render.engine='BLENDER_WORKBENCH';s.display.shading.color_type='TEXTURE';s.display.shading.light='STUDIO';s.display.shading.show_shadows=True;s.display.shading.show_cavity=True
s.render.resolution_x=1000;s.render.resolution_y=720;s.render.resolution_percentage=100;s.render.image_settings.file_format='PNG';s.render.filepath=str(root/'front-before-v02.png');bpy.ops.render.render(write_still=True)

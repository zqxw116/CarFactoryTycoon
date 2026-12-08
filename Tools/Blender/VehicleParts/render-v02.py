import bpy,json
from pathlib import Path
from mathutils import Vector
s=bpy.context.scene;root=Path(bpy.data.filepath).parent;s.frame_set(1)
s.render.engine='CYCLES';s.cycles.samples=24;s.cycles.use_denoising=True
s.world.color=(.2,.2,.2)
s.render.resolution_x=1000;s.render.resolution_y=740;s.render.resolution_percentage=100
c=s.camera;c.data.type='ORTHO'
for name,pos,target,scale in [('v02-glass-exterior',(-.37,-1.2,.85),(.8,0,.26),1.25),('v02-cabin-front',(.8,-1.2,.56),(.8,-.02,.33),.64),('v02-lamps-open',(.8,-1.5,.26),(.8,-.4,.24),.68)]:
 if name=='v02-lamps-open':
  for n in ['Headlight_L','Headlight_R','Headlight_Rim_L','Headlight_Rim_R']:bpy.data.objects[n].hide_render=True
 c.location=pos;c.rotation_euler=(Vector(target)-c.location).to_track_quat('-Z','Y').to_euler();c.data.ortho_scale=scale;s.render.filepath=str(root/(name+'.png'));bpy.ops.render.render(write_still=True)
for n in ['Headlight_L','Headlight_R','Headlight_Rim_L','Headlight_Rim_R']:bpy.data.objects[n].hide_render=False
print('Rendered 3 inspection views')

import bpy,json
from pathlib import Path
from mathutils import Vector
s=bpy.context.scene;out=Path(bpy.data.filepath).parent;s.render.engine='CYCLES';s.cycles.samples=40;s.cycles.use_denoising=True;s.render.resolution_x=1440;s.render.resolution_y=1080;s.render.resolution_percentage=100
c=s.camera;c.data.type='ORTHO';allobjects=[o for o in s.objects if o.type in {'MESH','CURVE','FONT'}];hidden={o.name:o.hide_render for o in allobjects}
for name,pos,target,scale,mode in [('v04-interior-detail',(.14,-.52,.73),(.8,.04,.29),.71,'interior'),('v04-dashboard-detail',(.89,.14,.43),(.8,-.139,.322),.49,'dashboard'),('v04-engine-detail',(.47,-.75,.63),(.8,-.33,.23),.35,'engine'),('v04-exterior-glass',(-.25,-1.1,.80),(.8,0,.28),1.24,'assembled')]:
 for o in allobjects:
  keep=True
  if mode in ['interior','dashboard']:keep=bool(o.get('vehicle_v03_interior'))
  if mode=='dashboard' and o.name.startswith(('Seat_','SunVisor','Pillar_Belt','RearViewMirror')):keep=False
  if mode=='engine':keep=bool(o.get('vehicle_v03_powertrain'))
  o.hide_render=hidden[o.name] or not keep
 c.location=pos;c.rotation_euler=(Vector(target)-c.location).to_track_quat('-Z','Y').to_euler();c.data.ortho_scale=scale;s.render.filepath=str(out/(name+'.png'));bpy.ops.render.render(write_still=True)
for o in allobjects:o.hide_render=hidden[o.name]
print('Rendered four v04 inspection images')

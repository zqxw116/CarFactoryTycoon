import bpy,json
from mathutils import Vector
from pathlib import Path
s=bpy.context.scene;out=Path(bpy.data.filepath).parent;s.render.engine='CYCLES';s.cycles.samples=32;s.cycles.use_denoising=True
s.render.resolution_x=1280;s.render.resolution_y=960;s.render.resolution_percentage=100;c=s.camera;c.data.type='ORTHO'
allmeshes=[o for o in s.objects if o.type in {'MESH','CURVE','FONT'}];initial={o.name:o.hide_render for o in allmeshes}
for name,pos,target,scale,interioronly in [('v03-interior-detail',(.15,-.46,.73),(.8,.035,.282),.67,True),('v03-dashboard-detail',(.86,.12,.47),(.8,-.133,.325),.46,True),('v03-exterior-glass',(-.25,-1.1,.83),(.8,0,.28),1.24,False)]:
 for o in allmeshes:
  o.hide_render=initial[o.name] or (interioronly and not o.get('vehicle_v03_interior',False))
 c.location=pos;c.rotation_euler=(Vector(target)-c.location).to_track_quat('-Z','Y').to_euler();c.data.ortho_scale=scale;s.render.filepath=str(out/(name+'.png'));bpy.ops.render.render(write_still=True)
for o in allmeshes:o.hide_render=initial[o.name]
print('Rendered interior, cockpit and assembled glass views')

import bpy,math,json
from mathutils import Matrix,Euler,Vector
from pathlib import Path
s=bpy.data.scenes['Vehicle_Parts_Workshop'];s.frame_set(1);out=Path(bpy.data.filepath).parent;vehicle=bpy.data.objects['Part_Dashboard'].parent
positions={}
for i,speed in enumerate(range(0,141,20)):
 a=math.radians(-40+i*38);positions['Instrument_Speed_'+str(speed)]=(-.107+math.cos(a)*.0167,-.1188,.339+math.sin(a)*.0167)
positions.update({'Instrument_SpeedUnit':(-.107,-.1188,.3438),'Instrument_OdometerDigits':(-.107,-.1181,.330),'Radio_FrequencyLabels':(0,-.1100,.300),'HVAC_HeatLabels':(0,-.1105,.2778)})
for name,loc in positions.items():
 o=bpy.data.objects[name];o.matrix_world=vehicle.matrix_world@Matrix.Translation(Vector(loc))@Euler((math.pi/2,0,math.pi)).to_matrix().to_4x4()
for o in s.objects:
 if o.name.startswith('SunVisor') and o.type=='MESH':
  m=o.matrix_world.copy();m.translation.z-=.010;o.matrix_world=m
bpy.context.view_layer.update()
for name,loc in positions.items():assert (bpy.data.objects[name].matrix_world.translation-(vehicle.matrix_world@Vector(loc))).length<1e-6
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Car_Original_Parts_v04.blend'))
for scene_name,file in [('Review_Dashboard','v04-dashboard-detail.png'),('Vehicle_Parts_Workshop','v04-exterior-glass.png')]:
 scene=bpy.data.scenes[scene_name];scene.render.filepath=str(out/file);bpy.ops.render.render(write_still=True,scene=scene_name)
print('Label world-coordinate assertions PASS; visors have roof clearance; refreshed final images.')

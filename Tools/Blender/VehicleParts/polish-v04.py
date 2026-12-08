import bpy,math,json
from mathutils import Vector
from pathlib import Path
s=bpy.data.scenes['Vehicle_Parts_Workshop'];s.frame_set(1);out=Path(bpy.data.filepath).parent;parent=bpy.data.objects['Part_Dashboard'];vehicle=bpy.data.objects['Body_Remainder'].parent.parent
# Labels are editable font geometry, rather than baked texturing or brand logos.
labels=[]
def label(name,text,loc,size,material):
 data=bpy.data.curves.new(name,'FONT');data.body=text;data.size=size;data.align_x='CENTER';data.align_y='CENTER';data.extrude=0;data.resolution_u=6
 o=bpy.data.objects.new(name,data);s.collection.objects.link(o);data.materials.append(material);o.parent=vehicle;o.location=loc;o.rotation_euler=(math.pi/2,0,math.pi);o['vehicle_v03_interior']=True
 bpy.context.view_layer.update();world=o.matrix_world.copy();o.parent=parent;o.matrix_world=world
 for scene_name in ['Review_Interior','Review_Dashboard']:
  scene=bpy.data.scenes[scene_name]
  if o.name not in scene.objects:scene.collection.objects.link(o)
 labels.append(o)
ink=bpy.data.materials['Cabin04_DialInk'];ivory=bpy.data.materials['Cabin04_IvoryControls']
for i,speed in enumerate(range(0,141,20)):
 a=math.radians(-40+i*38);label('Instrument_Speed_'+str(speed),str(speed),(-.107+math.cos(a)*.0167,-.1188,.339+math.sin(a)*.0167),.0031,ink)
label('Instrument_SpeedUnit','km/h',(-.107,-.1188,.3438),.0022,ink)
label('Instrument_OdometerDigits','025 840',(-.107,-.1181,.330),.0020,ivory)
label('Radio_FrequencyLabels','FM  88  94  100  108',(0,-.1100,.300),.0018,ivory)
label('HVAC_HeatLabels','COOL    WARM',(0,-.1105,.2778),.00165,ivory)
# Folded visors sit beneath the roof rather than occupying the main windscreen sightline.
for o in s.objects:
 if o.name.startswith('SunVisor') and o.type=='MESH':
  world=o.matrix_world.copy();world.translation.z+=.016;world.translation.y+=.018
  o.matrix_world=world
  o.rotation_euler.x+=1.12
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Car_Original_Parts_v04.blend'))
for scene_name,name in [('Review_Dashboard','v04-dashboard-detail'),('Vehicle_Parts_Workshop','v04-exterior-glass')]:
 scene=bpy.data.scenes[scene_name]
 if scene_name=='Vehicle_Parts_Workshop':
  c=scene.camera;c.location=(-.25,-1.1,.80);c.rotation_euler=(Vector((.8,0,.28))-c.location).to_track_quat('-Z','Y').to_euler();c.data.ortho_scale=1.24
 scene.render.image_settings.file_format='PNG';scene.render.filepath=str(out/(name+'.png'));bpy.ops.render.render(write_still=True,scene=scene_name)
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Car_Original_Parts_v04.blend'))
print('Instrument labels and folded sunvisors saved; final cockpit/exterior images refreshed.')

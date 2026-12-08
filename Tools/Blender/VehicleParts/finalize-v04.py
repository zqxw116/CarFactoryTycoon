import bpy,json,math
from pathlib import Path
from mathutils import Vector
s=bpy.context.scene;s.frame_set(1);s.name='Vehicle_Parts_Workshop';parent=bpy.data.objects['Body_Remainder'].parent;out=Path(bpy.data.filepath).parent
objects=[o for o in s.objects if o.type in {'MESH','CURVE'} and o.name!='Reference_Complete']
bpy.context.view_layer.update();worlds={o.name:o.matrix_world.copy() for o in objects}
for o in objects:o.animation_data_clear()
def group(o):
 n=o.name
 for side in ['L','R']:
  if n in ['Headlight_'+side,'Headlight_Rim_'+side]:return 'Headlight_'+side
  for which in ['Front','Rear']:
   prefix='Door_'+which+'_'+side
   if n==prefix or n.startswith(prefix+'_'):return prefix
 for prefix in ['Seat_Driver','Seat_Passenger','Seat_Rear']:
  if n.startswith(prefix):return prefix
 if n.startswith('Glass_'):return n
 if n.startswith(('Dashboard_','Instrument_','Vent_','Radio_','HVAC_')):return 'Dashboard'
 if n.startswith('Steering_'):return 'Steering'
 if n.startswith(('Gear_','Handbrake_')):return 'Gear_Controls'
 if n.startswith(('Floor_','Footwell_')):return 'Cabin_Floor'
 if n.startswith('Pedal_'):return 'Pedals'
 if n.startswith('SunVisor'):return 'Sun_Visors'
 if n.startswith('RearViewMirror'):return 'Cabin_Mirror'
 if n.startswith('Pillar_Belt'):return 'Seat_Belts'
 if o.get('vehicle_v03_powertrain'):
  if n.startswith('Battery_'):return 'Battery'
  if n.startswith('Radiator_'):return 'Radiator'
  if n.startswith(('Engine_ValveCover','ValveCover_','Oil_FillerCap')):return 'Engine_Cover'
  return 'Engine'
 return n
parts={}
for o in objects:parts.setdefault(group(o),[]).append(o)
# Store each assembly under one edit/grip pivot, retaining exact assembled transforms.
for name,children in parts.items():
 rootname='Part_'+name;root=bpy.data.objects.get(rootname)
 if not root:root=bpy.data.objects.new(rootname,None);s.collection.objects.link(root)
 root.parent=parent;points=[worlds[o.name]@Vector(c) for o in children for c in o.bound_box]
 low=Vector([min(p[k] for p in points) for k in range(3)]);high=Vector([max(p[k] for p in points) for k in range(3)]);center=(low+high)*.5
 root.location=parent.matrix_world.inverted()@center;root.empty_display_type='PLAIN_AXES';root.empty_display_size=.025;root['assembly_role']=name;root['component_count']=len(children)
 bpy.context.view_layer.update()
 for o in children:o.parent=root;o.matrix_world=worlds[o.name]
 # Frame 1 is authoritative assembled. Optional exploded review stays in this new file only.
 delta=Vector((0,0,0))
 if name.startswith('Door_'):delta.x=-.32 if name.endswith('_L') else .32
 elif name.startswith('Glass_Door_'):delta=Vector((-.48 if name.endswith('_L') else .48,0,.12))
 elif name=='Glass_Windshield':delta=Vector((0,-.25,.30))
 elif name=='Glass_Rear':delta=Vector((0,.25,.30))
 elif name=='Hood':delta=Vector((0,-.08,.58))
 elif name=='Trunk':delta=Vector((0,.32,.15))
 elif name.startswith('Seat_') and name!='Seat_Belts':delta=Vector((-.14 if 'Driver' in name else .14 if 'Passenger' in name else 0,.03,.46))
 elif name=='Dashboard':delta=Vector((0,-.36,.24))
 elif name=='Steering':delta=Vector((-.08,-.26,.34))
 elif name.startswith('Wheel_'):delta.x=-.29 if name.endswith(('FL','RL')) else .29
 elif name.startswith(('Headlight_','Grille_','Plate_Front')):delta.y=-.30
 elif name.startswith('Bumper_'):delta.y=-.31 if name.endswith('Front') else .31
 elif name.startswith('Taillight_'):delta.y=.25
 elif name.startswith('Mirror_'):delta.x=-.25 if name.endswith('_L') else .25
 elif name in ['Engine','Engine_Cover','Radiator','Battery']:delta=Vector((.04,-.02,.26 if name!='Engine_Cover' else .43))
 elif name in ['Sun_Visors','Cabin_Mirror','Seat_Belts']:delta.z=.38
 base=root.location.copy()
 for frame,factor in [(1,0),(40,1),(80,0)]:root.location=base+delta*factor;root.keyframe_insert(data_path='location',frame=frame)
for marker in list(s.timeline_markers):s.timeline_markers.remove(marker)
for name,frame in [('ASSEMBLED',1),('EXPLODED_REVIEW',40),('ASSEMBLED',80)]:s.timeline_markers.new(name,frame=frame)
s.frame_set(1);s.frame_end=80
# Preserve the old comparison in its collection but hide it in the working viewport.
ref=bpy.data.collections.get('00_Reference')
if ref:ref.hide_viewport=True;ref.hide_render=True
# Clean, independent review scenes use the same geometry (edits stay in sync).
def review(name,selected,pos,target,scale,hide_seats=False):
 scene=bpy.data.scenes.get(name) or bpy.data.scenes.new(name)
 scene.world=s.world;scene.render.engine='CYCLES';scene.cycles.samples=40;scene.cycles.use_denoising=True;scene.render.resolution_x=1440;scene.render.resolution_y=1080;scene.render.resolution_percentage=100
 wanted=set(selected)
 for o in list(wanted):
  p=o.parent
  while p:wanted.add(p);p=p.parent
 for o in s.objects:
  if o.type=='LIGHT':wanted.add(o)
 for o in wanted:
  if o.name not in scene.objects:scene.collection.objects.link(o)
 data=bpy.data.cameras.new(name+'_Camera');camera=bpy.data.objects.new(name+'_Camera',data);scene.collection.objects.link(camera);camera.location=pos;camera.rotation_euler=(Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler();data.type='ORTHO';data.ortho_scale=scale;scene.camera=camera;scene.frame_set(1)
 return scene
interior=[o for o in objects if o.get('vehicle_v03_interior')]
reviewscene=review('Review_Interior',interior,(.14,-.52,.73),(.8,.04,.29),.71)
dash=[o for o in interior if not o.name.startswith(('Seat_','SunVisor','Pillar_Belt','RearViewMirror','Door_'))]
dashscene=review('Review_Dashboard',dash,(.89,.14,.43),(.8,-.139,.322),.49)
review('Review_Engine',[o for o in objects if o.get('vehicle_v03_powertrain')],(.47,-.75,.63),(.8,-.33,.23),.35)
# The vehicle window opens to the new interior; factory window is a different process/port.
bpy.context.window.scene=reviewscene
for screen in bpy.data.screens:
 for area in screen.areas:
  if area.type=='VIEW_3D':
   area.spaces.active.region_3d.view_perspective='CAMERA';area.spaces.active.shading.type='MATERIAL';area.spaces.active.overlay.show_overlays=False
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Car_Original_Parts_v04.blend'))
# One clean dashboard image omits front seats/doors rather than clipping the lens through them.
dashscene.render.image_settings.file_format='PNG';dashscene.render.filepath=str(out/'v04-dashboard-detail.png');bpy.ops.render.render(write_still=True,scene=dashscene.name)
(out/'vehicle-v04-assemblies.json').write_text(json.dumps({k:[o.name for o in v] for k,v in parts.items()},ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'assemblies':len(parts),'active_scene':reviewscene.name,'workshop':s.name,'review_scenes':['Review_Interior','Review_Dashboard','Review_Engine']}))

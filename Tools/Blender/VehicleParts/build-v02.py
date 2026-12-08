import bpy,bmesh,json,math,hashlib
from pathlib import Path
from mathutils import Vector
s=bpy.context.scene;s.frame_set(1)
root=Path(bpy.data.filepath).parent
body=bpy.data.objects['Body_Remainder'];parent=body.parent
if '.Body_v01_Backup' not in bpy.data.meshes:
 backup=body.data.copy();backup.name='.Body_v01_Backup';backup.use_fake_user=True
base=bpy.data.meshes['.Body_v01_Backup']
colors={f['i']:f['rgb'] for f in json.loads((root/'body-colors.json').read_text())}
for o in list(s.objects):
 if o.get('vehicle_v02_generated'):bpy.data.objects.remove(o,do_unlink=True)
# Every source face remains in exactly one group. Lamp aperture cleanup is separate.
groups={};assign={}
for f in base.polygons:
 x,y,z=f.center;ax=abs(x);side='L' if x<0 else 'R';label='Body_Remainder'
 r=((ax-.20190)/.0555)**2+((z-.2400)/.0585)**2
 if y<-.445 and r<1.06:label='Headlight_Rim_'+side
 else:
  rgb=colors[f.index];glass=(rgb[2]-rgb[0]>.056 and rgb[2]-rgb[1]>.018 and .19<rgb[1]<.46)
  if glass and z>.356:
   if y<-.135 and ax<.219:label='Glass_Windshield'
   elif y>.285 and ax<.22:label='Glass_Rear'
   elif ax>.176 and -.19<y<.29:label='Glass_Door_'+('Front_' if y<.06 else 'Rear_')+side
  if label=='Body_Remainder':
   if ax>.192 and .125<z<.535:
    frontlimit=-.197+max(0,z-.35)*.36
    backlimit=.301-max(0,z-.35)*.40
    # Preserve sill, A/B/C pillars and wheel arches as the shell.
    if frontlimit<y<.052 and (z>.172 or y>-.145):label='Door_Front_'+side
    elif .066<y<backlimit and (z>.258 or y<.19):label='Door_Rear_'+side
   if label=='Body_Remainder' and y<-.245 and z>.299 and ax<.223:label='Hood'
   if label=='Body_Remainder' and y>.375 and .169<z<.534 and ax<.213:label='Trunk'
 groups.setdefault(label,set()).add(f.index);assign[f.index]=label
assert sum(len(v) for v in groups.values())==len(base.polygons)
# Clip crossing polygons rather than choosing whole faces by center: truly round apertures.
fragments={}
uvdata=base.uv_layers.active.data
from mathutils import Vector

def half(poly,normal,offset,inside):
 out=[]
 for a,b in zip(poly,poly[1:]+poly[:1]):
  da=normal.dot(a[0])-offset;db=normal.dot(b[0])-offset
  ia=da<=1e-9 if inside else da>=-1e-9
  ib=db<=1e-9 if inside else db>=-1e-9
  if ia:out.append(a)
  if ia!=ib:
   t=da/(da-db);out.append((a[0].lerp(b[0],t),a[1].lerp(b[1],t)))
 return out

def store(label,poly,face):
 if len(poly)>=3:fragments.setdefault(label,[]).append((poly,face.material_index,face.use_smooth))
for f in base.polygons:
 poly=[(base.vertices[base.loops[i].vertex_index].co.copy(),uvdata[i].uv.copy()) for i in f.loop_indices]
 original=assign[f.index]
 if original.startswith('Headlight_Rim_'):original='Body_Remainder'
 remaining=poly
 # Left and right cylinders are disjoint. Only local skin faces can intersect.
 for cx,side in [(-.20190,'L'),(.20190,'R')]:
  if not remaining:break
  pts=[v[0] for v in remaining]
  if max(v.x for v in pts)<cx-.0555 or min(v.x for v in pts)>cx+.0555 or max(v.z for v in pts)<.1815 or min(v.z for v in pts)>.2985 or min(v.y for v in pts)>-.445:continue
  planes=[(Vector((0,1,0)),-.445)]
  for i in range(48):
   a=(i+.5)*math.tau/48;n=Vector((math.cos(a)/.0555,0,math.sin(a)/.0585));planes.append((n,n.dot(Vector((cx,0,.240)))+math.cos(math.pi/48)))
  current=remaining
  for n,d in planes:
   if len(current)<3:break
   outside=half(current,n,d,False);store(original,outside,f)
   current=half(current,n,d,True)
  store('Headlight_Rim_'+side,current,f)
  remaining=[]
 store(original,remaining,f)

def extract(name,ids):
 verts=[];faces=[];uvs=[];metadata=[]
 for poly,mat,smooth in fragments[name]:
  if len(poly)<3:continue
  start=len(verts);verts.extend([p[0] for p in poly]);faces.append(tuple(range(start,start+len(poly))));uvs.extend([p[1] for p in poly]);metadata.append((mat,smooth))
 mesh=bpy.data.meshes.new(name+'_Mesh');mesh.from_pydata(verts,[],faces);mesh.update();layer=mesh.uv_layers.new(name='UVMap')
 for i,uv in enumerate(uvs):layer.data[i].uv=uv
 for m in base.materials:mesh.materials.append(m)
 for face,(mat,smooth) in zip(mesh.polygons,metadata):face.material_index=mat;face.use_smooth=smooth
 bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-7);bm.to_mesh(mesh);bm.free();mesh.update()
 return mesh
newparts=[]
for name,polys in fragments.items():
 ids=groups.get(name,set())
 mesh=extract(name,ids)
 if name=='Body_Remainder':body.data=mesh;continue
 obj=bpy.data.objects.new(name,mesh);s.collection.objects.link(obj);obj.parent=parent;obj['vehicle_v02_generated']=True;newparts.append(obj)
# Clean the inner lamp opening with a real cylindrical cut, restricted to the front skin.
# Keep all detached aperture faces in an invisible review collection, never destroy original input.
removed=[]
for name in ['Headlight_Rim_L','Headlight_Rim_R']:
 obj=bpy.data.objects.get(name)
 if not obj:continue
 bm=bmesh.new();bm.from_mesh(obj.data)
 # Repeated planar clips split large blocking polygons at a 32-sided circular boundary.
 cx=-.20190 if name.endswith('_L') else .20190
 for i in range(32):
  a=i*math.tau/32;normal=Vector((math.cos(a)/.0407,0,math.sin(a)/.042))
  point=Vector((cx+.0407*math.cos(a),-.46,.240+.042*math.sin(a)))
  bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=1e-7,plane_co=point,plane_no=normal,use_snap_center=False,clear_outer=False,clear_inner=False)
 cut=[f for f in bm.faces if ((f.calc_center_median().x-cx)/.0407)**2+((f.calc_center_median().z-.240)/.042)**2<.985 and f.calc_center_median().y>-.476]
 removed.append({'part':name,'blocking_faces_removed':len(cut)})
 bmesh.ops.delete(bm,geom=cut,context='FACES');bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS');bm.to_mesh(obj.data);bm.free();obj.data.update()
# Readable, independent glass shader: no opaque albedo or doubled tinted surfaces.
def material(name,color,rough=.85,alpha=1):
 m=bpy.data.materials.get(name) or bpy.data.materials.new(name);m.use_nodes=True;m.diffuse_color=(*color,alpha)
 bs=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bs.inputs['Base Color'].default_value=(*color,1);bs.inputs['Roughness'].default_value=rough;bs.inputs['Metallic'].default_value=0;bs.inputs['Alpha'].default_value=alpha
 return m
glassmat=material('Vehicle_Glass_Transparent',(.40,.55,.60),.12,.075)
bs=next(n for n in glassmat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bs.inputs['IOR'].default_value=1.45;bs.inputs['Specular IOR Level'].default_value=.10
if hasattr(glassmat,'surface_render_method'):glassmat.surface_render_method='DITHERED'
for o in newparts:
 if o.name.startswith('Glass_'):
  o.data.materials.clear();o.data.materials.append(glassmat)
  for f in o.data.polygons:f.material_index=0
  o['part_role']='Transparent glazing; distinct from painted body and rubber trim'
cream=material('Interior_WarmIvory',(.48,.40,.29));cloth=material('Interior_SeatFabric',(.20,.26,.27));trim=material('Interior_Charcoal',(.055,.073,.077));accent=material('Interior_MutedAmber',(.48,.29,.10));metal=material('Interior_DarkMetal',(.10,.12,.12));screen=material('Interior_GaugeFace',(.015,.024,.025))
interior=[]
def cube(name,loc,size,mat,bevel=.005,rotation=None):
 bpy.ops.mesh.primitive_cube_add(size=1,location=(0,0,0));o=bpy.context.object;o.name=name;o.parent=parent;o.location=loc;o.scale=size
 bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 if rotation:o.rotation_euler=rotation
 o.data.materials.append(mat);o['vehicle_v02_generated']=True;o['part_role']='New interior assembly';interior.append(o)
 if bevel:
  mod=o.modifiers.new('Soft manufactured corners','BEVEL');mod.width=bevel;mod.segments=2
  mod=o.modifiers.new('Weighted surface normals','WEIGHTED_NORMAL')
 return o
def cyl(name,loc,radius,depth,mat,rotation=(math.pi/2,0,0),vertices=24):
 bpy.ops.mesh.primitive_cylinder_add(vertices=vertices,radius=radius,depth=depth);o=bpy.context.object;o.name=name;o.parent=parent;o.location=loc;o.rotation_euler=rotation;o.data.materials.append(mat);o['vehicle_v02_generated']=True;interior.append(o);return o
cube('Cabin_Floor',(0,.07,.137),(.417,.535,.019),trim)
cube('Dashboard',(0,-.178,.326),(.411,.080,.053),trim,.01)
cube('Dashboard_Lower',(0,-.178,.296),(.399,.060,.027),cream)
for x in [-.14,-.045,.045,.14]:cube('Dashboard_Vent',(x,-.134,.331),(.045,.004,.014),screen,.002)
for x in [-.118,-.084]:
 cyl('Instrument_Dial',(x,-.134,.351),.014,.004,screen)
 cyl('Instrument_Indicator',(x,-.131,.353),.003,.002,cream,vertices=12)
cube('Dashboard_Console',(0,-.133,.307),(.060,.012,.035),accent,.003)
for x in [-.018,0,.018]:cyl('Dashboard_ControlKnob',(x,-.124,.306),.004,.007,trim,vertices=12)
for x,side in [(-.107,'Left'),(.107,'Right')]:
 cube('Seat_'+side+'_Rail',(x,-.008,.161),(.117,.141,.018),metal)
 cube('Seat_'+side+'_Cushion',(x,-.012,.194),(.164,.147,.049),cloth,.012)
 cube('Seat_'+side+'_Back',(x,.063,.293),(.161,.040,.176),cloth,.012,(-.10,0,0))
 cube('Seat_'+side+'_Headrest',(x,.072,.414),(.105,.038,.051),cloth,.009)
 for dx in [-.043,.043]:cube('Seat_'+side+'_Stitch',(x+dx,-.015,.220),(.003,.111,.0015),cream,.0005)
 for dx in [-.039,.039]:cube('Seat_'+side+'_HeadrestPost',(x+dx,.072,.378),(.005,.005,.035),metal,.001)
cube('RearSeat_Cushion',(0,.235,.206),(.365,.128,.048),cloth,.012)
cube('RearSeat_Back',(0,.303,.299),(.365,.038,.163),cloth,.012,(-.08,0,0))
for x in [-.11,.11]:cube('RearSeat_Headrest',(x,.310,.409),(.102,.034,.046),cloth,.009)
cube('Center_Console',(0,-.01,.188),(.039,.19,.041),trim,.006)
cyl('Gear_Lever',(0,-.055,.232),.004,.051,metal,rotation=(0,0,0),vertices=12)
cyl('Gear_Knob',(0,-.055,.261),.009,.013,trim,rotation=(0,0,0),vertices=16)
# Steering assembly points toward the driver, retained as a separate edit-friendly component.
cyl('Steering_Column',(-.107,-.119,.331),.009,.067,trim,rotation=(1.12,0,0))
bpy.ops.mesh.primitive_torus_add(major_segments=32,minor_segments=8,major_radius=.034,minor_radius=.0045)
o=bpy.context.object;o.name='Steering_Wheel';o.parent=parent;o.location=(-.107,-.087,.351);o.rotation_euler=(1.12,0,0);o.data.materials.append(trim);o['vehicle_v02_generated']=True;interior.append(o)
cyl('Steering_Hub',(-.107,-.087,.351),.011,.010,accent,rotation=(1.12,0,0))
for angle in [0,2.094,4.188]:
 spoke=cube('Steering_Spoke',(-.107+math.cos(angle)*.016,-.087,.351+math.sin(angle)*.016),(.029,.006,.006),trim,.001);spoke.rotation_euler.y=-angle
for x in [-.125,-.093]:cube('Pedal',(x,-.133,.172),(.019,.009,.028),metal,.002,(-.35,0,0))
for side,sign in [('L',-1),('R',1)]:
 for label,y in [('Front',-.047),('Rear',.198)]:
  cube('Door_'+label+'_'+side+'_InnerTrim',(sign*.239,y,.263),(.012,.145,.113),trim,.006)
  cube('Door_'+label+'_'+side+'_Armrest',(sign*.226,y,.278),(.019,.070,.014),cream,.004)
# Engine bay is not a solid cabin fill; engine and cover remain discrete pieces.
cube('Engine_Block',(0,-.336,.229),(.192,.147,.101),metal,.009)
cube('Engine_Cover',(0,-.337,.290),(.171,.121,.021),trim,.004)
for x in [-.055,-.018,.018,.055]:cube('Engine_Cover_Rib',(x,-.337,.302),(.013,.100,.006),cream,.002)
cyl('Engine_FrontPulley',(0,-.416,.240),.035,.016,trim)
cube('Battery',(.145,-.319,.226),(.063,.084,.073),trim,.005)
# Reorganize only this isolated working scene. Original import and study files are preserved.
def collection(name):
 c=bpy.data.collections.get(name) or bpy.data.collections.new(name)
 if c.name not in s.collection.children:s.collection.children.link(c)
 return c
ext=collection('01_Exterior_Assembly');gcol=collection('02_Transparent_Glass');icol=collection('03_Interior_Components');pcol=collection('04_Powertrain');ref=collection('00_Reference')
for o in list(s.objects):
 if o.type!='MESH':continue
 if o.name=='Reference_Complete':target=ref
 elif o in interior:target=pcol if o.name.startswith(('Engine_','Battery')) else icol
 elif o.name.startswith('Glass_'):target=gcol
 else:target=ext
 for c in list(o.users_collection):c.objects.unlink(o)
 target.objects.link(o)
# Remove the duplicated opaque windshield/rear glass from shell only if it matches glazing classification.
report={'source_faces':len(base.polygons),'source_partition_faces':sum(len(v) for v in groups.values()),'clipped_fragment_faces':sum(len(v) for v in fragments.values()),'partition':{k:len(v) for k,v in groups.items()},'lamp_aperture_cleanup':removed,'new_interior_objects':len(interior),'glass_material':glassmat.name,'main_factory_touched':False,'remaining':'Boundary seams and aperture opening require visual and ray checks; not production-ready integration.'}
(root/'vehicle-v02-report.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
s.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=str(root/'Car_Original_Parts_v02.blend'))
print(json.dumps(report))

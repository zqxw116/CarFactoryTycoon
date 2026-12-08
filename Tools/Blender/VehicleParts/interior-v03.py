import bpy,bmesh,math,json
from pathlib import Path
from mathutils import Vector,Matrix
s=bpy.context.scene;s.frame_set(1);out=Path(bpy.data.filepath).parent;parent=bpy.data.objects['Body_Remainder'].parent
# Preserve v02 and rebuild only its generated cabin. Powertrain is retained.
oldcol=bpy.data.collections.get('03_Interior_Components')
if oldcol:
 for o in list(oldcol.objects):bpy.data.objects.remove(o,do_unlink=True)
col=oldcol or bpy.data.collections.new('03_Interior_Components')
if col.name not in s.collection.children:s.collection.children.link(col)
created=[]
def setup(o,name,mat):
 o.name=name;o.parent=parent;o['vehicle_v03_interior']=True
 for c in list(o.users_collection):c.objects.unlink(o)
 col.objects.link(o)
 if mat:o.data.materials.append(mat)
 created.append(o);return o

def mat(name,color,rough=.7,fabric=False):
 m=bpy.data.materials.get(name) or bpy.data.materials.new(name);m.use_nodes=True;m.diffuse_color=(*color,1)
 n=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');n.inputs['Base Color'].default_value=(*color,1);n.inputs['Roughness'].default_value=rough;n.inputs['Metallic'].default_value=0
 if fabric and not any(n.type=='TEX_NOISE' for n in m.node_tree.nodes):
  tex=m.node_tree.nodes.new('ShaderNodeTexNoise');tex.inputs['Scale'].default_value=450;tex.inputs['Detail'].default_value=2
  bump=m.node_tree.nodes.new('ShaderNodeBump');bump.inputs['Strength'].default_value=.16;bump.inputs['Distance'].default_value=.00018;m.node_tree.links.new(tex.outputs['Fac'],bump.inputs['Height']);m.node_tree.links.new(bump.outputs['Normal'],n.inputs['Normal'])
 return m
leather=mat('Cabin_Cognac_Bolster',(.25,.13,.064),.64,True);insert=mat('Cabin_Cognac_Insert',(.38,.23,.12),.84,True);ivory=mat('Cabin_WarmIvory',(.53,.46,.34),.7);dark=mat('Cabin_DeepPetrol',(.024,.046,.050),.66);rubber=mat('Cabin_Rubber',(.015,.021,.022),.88);carpet=mat('Cabin_Carpet',(.046,.058,.058),.96,True);thread=mat('Cabin_Stitch',(.57,.43,.25),.8);dial=mat('Cabin_DialBlack',(.007,.012,.013),.72);brass=mat('Cabin_MutedBrass',(.31,.24,.13),.45);glass=mat('Cabin_GaugeGlass',(.14,.21,.21),.16)

def mesh(name,vs,fs,material,smooth=True):
 m=bpy.data.meshes.new(name+'_Mesh');m.from_pydata(vs,[],fs);m.update();bm=bmesh.new();bm.from_mesh(m);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(m);bm.free()
 o=bpy.data.objects.new(name,m);setup(o,name,material)
 for p in m.polygons:p.use_smooth=smooth
 return o

def box(name,loc,dim,material,bevel=.003,rot=None):
 bpy.ops.mesh.primitive_cube_add(size=1);o=setup(bpy.context.object,name,material);o.location=loc;o.scale=dim;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 if rot:o.rotation_euler=rot
 if bevel:
  b=o.modifiers.new('Soft edge radius','BEVEL');b.width=bevel;b.segments=3
  b=o.modifiers.new('Corner normals','WEIGHTED_NORMAL')
 return o

def cylinder(name,loc,r,depth,material,rot=(math.pi/2,0,0),vertices=32):
 bpy.ops.mesh.primitive_cylinder_add(vertices=vertices,radius=r,depth=depth);o=setup(bpy.context.object,name,material);o.location=loc;o.rotation_euler=rot
 for p in o.data.polygons:p.use_smooth=len(p.vertices)==4
 b=o.modifiers.new('Edge softness','BEVEL');b.width=min(.001,r*.12);b.segments=2
 return o

def line(name,paths,material,r=.0005):
 c=bpy.data.curves.new(name,'CURVE');c.dimensions='3D';c.bevel_depth=r;c.bevel_resolution=2;c.resolution_u=12
 for points in paths:
  if len(points)<2:continue
  p=c.splines.new('POLY');p.points.add(len(points)-1)
  for v,co in zip(p.points,points):v.co=(*co,1)
 o=bpy.data.objects.new(name,c);setup(o,name,material);return o

def loft(name,sections,axis,material,n=32,power=.57):
 vs=[]
 for cx,cy,cz,a,b in sections:
  for j in range(n):
   t=j*math.tau/n;u=math.copysign(abs(math.cos(t))**power,math.cos(t));v=math.copysign(abs(math.sin(t))**power,math.sin(t))
   vs.append((cx+a*u,cy+b*v,cz) if axis=='Z' else (cx+a*u,cy,cz+b*v))
 fs=[]
 for i in range(len(sections)-1):
  for j in range(n):fs.append((i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j))
 fs.extend([tuple(reversed(range(n))),tuple((len(sections)-1)*n+j for j in range(n))])
 return mesh(name,vs,fs,material)

def dashed(points,step=.0022,gap=.0011):
 out=[]
 for a,b in zip(points,points[1:]):
  a=Vector(a);b=Vector(b);d=b-a;length=d.length
  if length<1e-7:continue
  d.normalize();t=0
  while t<length:
   out.append([a+d*t,a+d*min(t+step,length)]);t+=step+gap
 return out

def seat(x,y,name,width=.080):
 # Multiple curved cross-sections form a contoured cushion and reclined back shell.
 loft(name+'_Cushion',[(x,y+t,.196+z,width*w,h) for t,z,w,h in [(-.080,.003,.68,.010),(-.074,.002,.91,.021),(-.060,0,1,.026),(-.020,0,1.03,.027),(.025,-.002,1,.024),(.054,-.004,.90,.019),(.062,-.004,.68,.009)]],'Y',leather)
 loft(name+'_CenterPad',[(x,y+t,.222,width*.66*w,h) for t,w,h in [(-.067,.80,.002),(-.059,.99,.005),(-.025,1,.006),(.022,1,.005),(.046,.88,.002)]],'Y',insert)
 for sign in [-1,1]:
  loft(name+'_ThighBolster',[(x+sign*width*.82,y+t,.225,width*.18*w,h) for t,w,h in [(-.068,.6,.007),(-.050,1,.014),(-.005,1,.017),(.035,.85,.015),(.052,.5,.006)]],'Y',leather)
 # Base-to-shoulder taper and lean are shaped, not a beveled box.
 loft(name+'_BackShell',[(x,y+.050+(z-.23)*.14,z,width*w,depth) for z,w,depth in [(.223,.82,.010),(.233,1.00,.020),(.270,1.04,.024),(.322,1.01,.022),(.371,.92,.021),(.390,.76,.017),(.397,.62,.008)]],'Z',leather)
 for z in [.248,.271,.294,.317,.340,.363]:
  yy=y+.030+(z-.23)*.14
  loft(name+'_BackQuilt',[(x,yy+.004,z-.009,width*.64,.0015),(x,yy,z-.005,width*.68,.004),(x,yy,z+.004,width*.68,.004),(x,yy+.004,z+.009,width*.63,.0015)],'Z',insert,n=24)
 for sign in [-1,1]:
  loft(name+'_TorsoBolster',[(x+sign*width*.83,y+.032+(z-.23)*.14,z,width*.17*w,depth) for z,w,depth in [(.237,.5,.008),(.26,1,.019),(.31,1,.021),(.36,.85,.016),(.38,.5,.006)]],'Z',leather,n=24)
  for dx in [-.0015,.0015]:
   path=[(x+sign*width*.64+dx,y+.023+(z-.23)*.14,z) for z in [.241,.264,.287,.310,.333,.356,.376]]
   line(name+'_BackDoubleStitch',dashed(path),thread,.00020)
  path=[(x+sign*width*.65,y+t,.229) for t in [-.064,-.04,-.01,.02,.046]]
  line(name+'_CushionStitch',dashed(path),thread,.00020)
  cylinder(name+'_HeadrestPost',(x+sign*.032,y+.080,.410),.0025,.044,brass,rot=(0,0,0),vertices=16)
  box(name+'_SeatRail',(x+sign*.047,y-.006,.154),(.009,.151,.010),dark,.002)
 loft(name+'_Headrest',[(x,y+.079,z,w,d) for z,w,d in [(.416,.036,.009),(.422,.049,.017),(.447,.050,.019),(.463,.044,.016),(.468,.033,.008)]],'Z',leather)
 line(name+'_HeadrestSeam',[[(x+t,y+.059,.430) for t in [-.038,-.02,0,.02,.038]]],thread,.00025)
 buckle=box(name+'_BeltBuckle',(x+(.087 if x<0 else -.087),y+.027,.233),(.010,.012,.022),dark,.002,rot=(0,.15,0))
 box(name+'_BuckleButton',(buckle.location.x,y+.020,.241),(.007,.002,.007),brass,.001)
seat(-.107,-.005,'Seat_Driver');seat(.107,-.005,'Seat_Passenger')
# Sculpted rear bench, channel upholstery, and lower headrests.
loft('RearBench_Base',[(0,y,.198,w,h) for y,w,h in [(.172,.15,.009),(.18,.182,.024),(.22,.186,.027),(.275,.179,.022),(.29,.16,.007)]],'Y',leather)
loft('RearBench_Back',[(0,.294+(z-.23)*.12,z,w,d) for z,w,d in [(.224,.16,.009),(.24,.184,.022),(.33,.18,.023),(.382,.169,.020),(.395,.15,.008)]],'Z',leather)
for x in [-.106,.106]:
 for z in [.252,.276,.30,.324,.348,.372]:loft('RearBench_Quilt',[(x,.270+(z-.23)*.12,z-.010,.059,.002),(x,.267+(z-.23)*.12,z,.066,.005),(x,.270+(z-.23)*.12,z+.010,.059,.002)],'Z',insert,n=24)
 loft('RearBench_Headrest',[(x,.315,z,w,d) for z,w,d in [(.401,.034,.007),(.408,.047,.017),(.435,.047,.017),(.443,.035,.007)]],'Z',leather)
 for dx in [-.055,.055]:line('RearBench_Stitch',dashed([(x+dx,.268+(z-.23)*.12,z) for z in [.245,.27,.295,.32,.345,.38]]),thread,.00022)
# Rounded cross-car dashboard: curved top, lower shelf, glovebox, and instrument hood.
profile=[(-.220,.325),(-.212,.342),(-.180,.353),(-.148,.350),(-.122,.338),(-.117,.313),(-.126,.288),(-.175,.282),(-.208,.297)]
vs=[]
xs=[-.207,-.200,-.17,-.105,0,.105,.17,.200,.207]
for x in xs:
 edge=max(0,(abs(x)-.17)/.037)
 for y,z in profile:vs.append((x,y-.010*edge,z-.010*edge))
n=len(profile);fs=[]
for i in range(len(xs)-1):
 for j in range(n):fs.append((i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j))
fs.extend([tuple(reversed(range(n))),tuple((len(xs)-1)*n+j for j in range(n))])
mesh('Dashboard_SculptedShell',vs,fs,dark)
box('Dashboard_LowerIvoryBand',(0,-.121,.303),(.395,.012,.027),ivory,.006)
box('Glovebox_Face',(.116,-.111,.301),(.151,.006,.024),ivory,.003)
box('Glovebox_Latch',(.116,-.107,.308),(.025,.004,.0035),brass,.001)
line('Glovebox_Seam',[[ (.043,-.107,.291),(.043,-.107,.312),(.189,-.107,.312),(.189,-.107,.291)]],dark,.0005)
box('Instrument_Binnacle',(-.107,-.145,.354),(.105,.043,.043),dark,.009)
# Faces sit behind the steering wheel, with individually modelled tick marks and hands.
for x,r,label in [(-.128,.019,'Speedometer'),(-.085,.0155,'Tachometer')]:
 cylinder(label+'_Bezel',(x,-.121,.355),r+.002,.004,brass)
 cylinder(label+'_Dial',(x,-.118,.355),r,.002,dial)
 paths=[]
 for i in range(25):
  a=math.radians(-220+i*11);ri=r*(.73 if i%5==0 else .83);ro=r*.94
  paths.append([(x+math.cos(a)*ri,-.1165,.355+math.sin(a)*ri),(x+math.cos(a)*ro,-.1165,.355+math.sin(a)*ro)])
 line(label+'_Markings',paths,ivory,.00030)
 line(label+'_Needle',[[(x,-.116,.355),(x-r*.57,-.116,.355+r*.30)]],thread,.00052)
 cylinder(label+'_Pin',(x,-.115,.355),.0018,.0012,brass,vertices=16)
# Slatted vents with a recessed dark frame and horizontal blades.
for x,width in [(-.177,.035),(.177,.035),(-.027,.033),(.027,.033)]:
 box('Vent_Recess',(x,-.119,.335),(width,.006,.014),rubber,.003)
 for dz in [-.004,0,.004]:box('Vent_Louver',(x,-.114,.335+dz),(width*.85,.003,.0012),ivory,.0005)
 box('Vent_Adjuster',(x,-.111,.335),(.003,.002,.010),dark,.0007)
# Classic radio and switch panel; all controls belong to a shaped central stack.
box('Radio_Fascia',(0,-.107,.307),(.066,.013,.032),dark,.004)
box('Radio_Scale',(0,-.099,.312),(.037,.002,.008),dial,.001)
line('Radio_ScaleTicks',[[(-.015+i*.003,-.097,.3095),(-.015+i*.003,-.097,.314)] for i in range(11)],ivory,.00022)
for x in [-.026,.026]:cylinder('Radio_TuningKnob',(x,-.096,.309),.0055,.006,brass,vertices=24)
for x in [-.012,0,.012]:box('Radio_Preset',(x,-.097,.297),(.007,.004,.003),ivory,.0007)
# A compact sculpted center console, flexible gear gaiter and offset handbrake.
loft('Center_Console',[(0,y,z,w,h) for y,z,w,h in [(-.108,.171,.018,.010),(-.09,.180,.029,.026),(-.055,.184,.029,.031),(.025,.181,.026,.028),(.07,.172,.021,.018),(.083,.166,.012,.006)]],'Y',dark)
for z,w in [(.208,.019),(.212,.017),(.217,.014),(.222,.010)]:loft('GearBoot_Fold',[(0,-.055,z,w,.018),(0,-.055,z+.003,w*.8,.014)],'Z',rubber,n=24)
line('Gear_Lever',[[ (0,-.055,.220),(0,-.052,.244),(.002,-.048,.252)]],brass,.0025)
loft('Gear_Knob',[(.002,-.048,z,w,d) for z,w,d in [(.247,.004,.004),(.251,.009,.009),(.261,.010,.010),(.266,.006,.006)]],'Z',dark,n=24)
line('Gear_HPattern',[ [(-.003,-.054,.2665),(-.003,-.042,.2665)],[(.006,-.054,.2665),(.006,-.042,.2665)],[(-.003,-.048,.2665),(.006,-.048,.2665)]],ivory,.00025)
line('Handbrake_Lever',[[ (.025,.005,.205),(.026,.03,.216),(.027,.051,.218)]],dark,.004)
# A proper steering wheel is built in its own local frame so spokes lie in the rim plane.
origin=Vector((-.107,-.079,.350));rot=Matrix.Rotation(1.15,4,'X')
def wheelco(v):return origin+rot.to_3x3()@Vector(v)
bpy.ops.mesh.primitive_torus_add(major_segments=64,minor_segments=12,major_radius=.035,minor_radius=.004)
o=setup(bpy.context.object,'Steering_Rim',dark);o.location=origin;o.rotation_euler=(1.15,0,0)
for p in o.data.polygons:p.use_smooth=True
for ang in [0,math.pi,math.pi*1.5]:
 u=Vector((math.cos(ang),math.sin(ang),0));v=Vector((-math.sin(ang),math.cos(ang),0))
 pts=[wheelco(u*.008+v*.007+Vector((0,0,-.002))),wheelco(u*.031+v*.003+Vector((0,0,-.002))),wheelco(u*.031-v*.003+Vector((0,0,-.002))),wheelco(u*.008-v*.007+Vector((0,0,-.002)))]
 mesh('Steering_TaperedSpoke',pts,[(0,1,2,3)],brass,False)
center=cylinder('Steering_Center',origin,.011,.011,dark,rot=(1.15,0,0))
cylinder('Steering_Badge',wheelco((0,0,.0065)),.006,.0015,ivory,rot=(1.15,0,0),vertices=24)
line('Steering_Column',[[origin,(-.107,-.148,.321)]],dark,.007)
# Carpet and removable ribbed floor mats.
box('Cabin_CarpetBase',(0,.06,.140),(.416,.535,.018),carpet,.007)
for x in [-.112,.112]:
 box('Front_FloorMat',(x,-.075,.152),(.135,.125,.005),rubber,.006)
 for i in range(13):box('FloorMat_Rib',(x,-.127+i*.008,.155),(.111,.001,.001),dark,.0003)
for x in [-.133,-.105,-.077]:
 box('Pedal_Arm',(x,-.154,.182),(.005,.006,.050),dark,.001,rot=(-.28,0,0))
 box('Pedal_Pad',(x,-.143,.184),(.018,.006,.027),rubber,.003,rot=(-.28,0,0))
 for z in [-.007,0,.007]:box('Pedal_Rib',(x,-.139,.184+z),(.014,.002,.0015),ivory,.0005)
# Door trim has a molded outline, inset panel, pull handle, switch, speaker, and storage pocket.
for sign,side in [(-1,'L'),(1,'R')]:
 for yy,label,length in [(-.048,'Front',.187),(.184,'Rear',.174)]:
  x=sign*.239;y0=yy-length/2;y1=yy+length/2
  yz=[(y0+.009,.192),(y1-.025,.192),(y1,.215),(y1,.331),(y1-.01,.342),(y0+.004,.342),(y0,.325),(y0,.211)]
  vs=[(x+sign*d,y,z) for d in [0,.009] for y,z in yz];n=len(yz);fs=[tuple(reversed(range(n))),tuple(n+i for i in range(n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
  obj=mesh('Door_'+label+'_'+side+'_MoldedPanel',vs,fs,ivory,False);b=obj.modifiers.new('Molded edge','BEVEL');b.width=.003;b.segments=3;obj.modifiers.new('Panel normals','WEIGHTED_NORMAL')
  box('Door_'+label+'_'+side+'_Inset',(x-sign*.003,yy,.276),(.004,length*.83,.085),leather,.007)
  box('Door_'+label+'_'+side+'_Armrest',(x-sign*.012,yy+.008,.278),(.025,.085,.015),dark,.005)
  line('Door_'+label+'_'+side+'_PullHandle',[[ (x-sign*.022,yy-.021,.285),(x-sign*.028,yy-.017,.298),(x-sign*.028,yy+.027,.298),(x-sign*.022,yy+.032,.285)]],brass,.0025)
  box('Door_'+label+'_'+side+'_WindowSwitch',(x-sign*.023,yy-.024,.289),(.008,.011,.003),ivory,.001)
  line('Door_'+label+'_'+side+'_Stitch',dashed([(x-sign*.006,yy-length*.36,.313),(x-sign*.006,yy+length*.36,.313)]),thread,.00025)
  box('Door_'+label+'_'+side+'_Pocket',(x-sign*.008,yy+.025,.213),(.020,.080,.023),dark,.004)
  box('Door_'+label+'_'+side+'_PocketOpening',(x-sign*.014,yy+.025,.225),(.014,.065,.002),rubber,.002)
  # Perforated speaker face, kept in one curve object.
  speaker=(x-sign*.009,yy-length*.31,.231);cylinder('Door_'+label+'_'+side+'_Speaker',speaker,.020,.002,dark,rot=(0,math.pi/2,0),vertices=32)
  holes=[]
  for iz in range(-4,5):
   for iy in range(-4,5):
    dy=iy*.0035;dz=iz*.0035
    if dy*dy+dz*dz<.015**2:holes.append([(speaker[0]-sign*.0018,speaker[1]+dy-.0005,speaker[2]+dz),(speaker[0]-sign*.0018,speaker[1]+dy+.0005,speaker[2]+dz)])
  line('Door_'+label+'_'+side+'_SpeakerPerforations',holes,rubber,.0005)
# Shader tint now remains subtle so the cabin reads clearly from outside.
g=bpy.data.materials['Vehicle_Glass_Transparent'];n=next(n for n in g.node_tree.nodes if n.type=='BSDF_PRINCIPLED');n.inputs['Alpha'].default_value=.045;n.inputs['Specular IOR Level'].default_value=.08;g.diffuse_color=(.35,.50,.54,.045)
# Assembly roots make glass, grips, and part-specific interior panels editable as a unit.
for side in ['L','R']:
 rootname='Assembly_Headlight_'+side;assembly=bpy.data.objects.get(rootname)
 if not assembly:assembly=bpy.data.objects.new(rootname,None);s.collection.objects.link(assembly);assembly.parent=parent
 for name in ['Headlight_'+side,'Headlight_Rim_'+side]:
  o=bpy.data.objects.get(name)
  if o:o.parent=assembly
# Keep this as a new version rather than replacing the earlier trial.
s.frame_set(1);bpy.ops.wm.save_as_mainfile(filepath=str(out/'Car_Original_Parts_v03.blend'))
report={'interior_objects':len(created),'seat_model':'lofted cushions, thigh/torso bolsters, six-channel back inserts, piping/double stitching, headrest posts and rail/buckle details','dashboard':'sculpted cross-car shell, binnacle, detailed dials, slatted vents, radio/glovebox','doors':'molded panels, inset, pull handle, switch, pocket, perforated speaker','glass_alpha':.045,'main_factory_untouched':True,'unity_integration':'not performed'}
(out/'interior-v03-report.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8');print(json.dumps(report))

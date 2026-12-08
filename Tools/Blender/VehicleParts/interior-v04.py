import bpy,bmesh,ast,math,json
from mathutils import Vector,Matrix
from pathlib import Path
s=bpy.context.scene;s.frame_set(1);out=Path(bpy.data.filepath).parent;parent=bpy.data.objects['Body_Remainder'].parent;col=bpy.data.collections['03_Interior_Components']
for o in list(col.objects):bpy.data.objects.remove(o,do_unlink=True)
created=[]
for node in ast.parse(Path(__file__).with_name('interior-v03.py').read_text(encoding='utf-8')).body:
 if isinstance(node,ast.FunctionDef):exec(compile(ast.Module(body=[node],type_ignores=[]),'cabin_helpers','exec'),globals())
cloth=mat('Cabin04_WarmWovenCloth',(.43,.395,.31),.94,True);blue=mat('Cabin04_BlueVinyl',(.055,.105,.13),.73);paint=mat('Cabin04_PaintedBlue',(.14,.22,.26),.72);ivory=mat('Cabin04_IvoryControls',(.58,.52,.40),.67);dark=mat('Cabin04_Crashpad',(.028,.042,.046),.83);rubber=mat('Cabin04_Rubber',(.011,.018,.02),.94);thread=mat('Cabin04_Stitch',(.48,.43,.33),.88);metal=mat('Cabin04_SatinMetal',(.29,.31,.29),.48);dial=mat('Cabin04_DialIvory',(.64,.61,.49),.78);ink=mat('Cabin04_DialInk',(.015,.024,.025),.9);carpet=mat('Cabin04_Carpet',(.032,.044,.049),.98,True)
# A continuous front/back surface gives padding curvature without separate stacked cushions.
def upholstery(name,x,y,z0,z1,width,kind='back',rear=False):
 nu=25;nt=25;vs=[]
 def point(u,t,back=False):
  if kind=='back':
   w=width*(1.01+.035*math.sin(math.pi*t)-.11*t)
   z=z0+(z1-z0)*t + .009*(1-u*u)*(t**10)
   base=y+.023*t
   pad=.011*(1-u*u)+.012*math.exp(-((abs(u)-.86)/.17)**2)*max(0,math.sin(math.pi*t))**.5
   yy=base+(.024 if back else -pad)
   # Rounded perimeter rolls continuously into the rear shell.
   if not back:yy+=.006*(abs(u)**10+abs(2*t-1)**14)
   return (x+w*u,yy,z)
  yy=y-.076+.139*t;w=width*(1-.13*abs(2*t-1)**8)
  zz=z0+.006*math.sin(math.pi*t)-.003*(1-u*u)*math.sin(math.pi*t)+.008*math.exp(-((abs(u)-.85)/.16)**2)
  if back:zz=z0-.035+.005*abs(u)
  return (x+w*u,yy,zz)
 for back in [False,True]:
  for j in range(nt):
   for i in range(nu):vs.append(point(-1+2*i/(nu-1),j/(nt-1),back))
 fs=[];mats=[];N=nu*nt
 for b in range(2):
  for j in range(nt-1):
   for i in range(nu-1):
    a=b*N+j*nu+i;face=(a,a+1,a+nu+1,a+nu);fs.append(face if b==0 else tuple(reversed(face)))
    u=-1+2*(i+.5)/(nu-1);t=(j+.5)/(nt-1)
    mats.append(1 if b==0 and abs(u)<(.91 if rear else .68) and .045<t<.96 else 0)
 boundary=list(range(nu))+[j*nu+nu-1 for j in range(1,nt)]+list(reversed([(nt-1)*nu+i for i in range(nu-1)]))+[j*nu for j in reversed(range(1,nt-1))]
 for a,b in zip(boundary,boundary[1:]+boundary[:1]):fs.append((a,b,b+N,a+N));mats.append(0)
 o=mesh(name,vs,fs,blue);o.data.materials.append(cloth)
 for f,mi in zip(o.data.polygons,mats):f.material_index=mi
 for u in ([-.667,.667] if not rear else [-.35,.35]):
  pts=[Vector(point(u,.065+i*.88/32))+Vector((0,-.0006,0) if kind=='back' else (0,0,.0006)) for i in range(33)]
  line(name+'_FrenchSeam',dashed(pts,step=.0016,gap=.0010),thread,.00018)
 # Rolled perimeter piping is small and follows the actual upholstery surface.
 path=[point(-1,t) for t in [i/40 for i in range(41)]]+[point(u,1) for u in [-1+i*.05 for i in range(41)]]+[point(1,t) for t in [1-i/40 for i in range(41)]]+[point(u,0) for u in [1-i*.05 for i in range(41)]]
 line(name+'_EdgeWelt',[path],blue,.00065)
 return o

def frontseat(x,name):
 upholstery(name+'_Cushion',x,-.004,.211,.211,.080,kind='cushion')
 upholstery(name+'_Back',x,.052,.229,.404,.076)
 # Curved padded headrest: narrower than the seat, two exposed support rods.
 for dx in [-.029,.029]:
  cylinder(name+'_HeadrestRod',(x+dx,.076,.413),.0022,.039,metal,rot=(0,0,0),vertices=16)
 loft(name+'_Headrest',[(x,.082,z,w,d) for z,w,d in [(.418,.033,.006),(.422,.046,.013),(.443,.048,.016),(.457,.042,.013),(.461,.032,.006)]],'Z',cloth)
 for dx in [-.046,.046]:box(name+'_Rail',(x+dx,-.009,.161),(.009,.145,.009),dark,.002)
 box(name+'_BasePlinth',(x,.005,.177),(.123,.115,.018),blue,.007)
 buckleX=x+(.086 if x<0 else -.086)
 box(name+'_BeltBuckle',(buckleX,.021,.222),(.009,.013,.020),rubber,.002,rot=(0,.18,0));box(name+'_BuckleRelease',(buckleX,.013,.230),(.006,.003,.006),ivory,.001)
 # Upholstered back pocket and a thin stitched top, curved to follow the shell.
 points=[(x+u*.057,.086,.270+.004*(1-u*u)) for u in [-1,-.75,-.5,-.25,0,.25,.5,.75,1]]
 line(name+'_RearPocketTop',[points],blue,.0013)
frontseat(-.107,'Seat_Driver');frontseat(.107,'Seat_Passenger')
upholstery('Seat_Rear_Cushion',0,.247,.211,.211,.184,kind='cushion',rear=True)
upholstery('Seat_Rear_Back',0,.300,.231,.399,.180,rear=True)
for x in [-.105,.105]:loft('Seat_Rear_Headrest',[(x,.327,z,w,d) for z,w,d in [(.402,.031,.005),(.408,.045,.013),(.433,.045,.014),(.440,.033,.006)]],'Z',cloth)
# Thin painted fascia, separate soft upper crashpad and open knee space.
box('Dashboard_PaintedFascia',(0,-.142,.328),(.410,.022,.068),paint,.004)
box('Dashboard_UpperCrashpad',(0,-.177,.365),(.416,.079,.013),dark,.005)
box('Dashboard_LowerRail',(0,-.141,.291),(.402,.018,.008),dark,.003)
# One large integrated round instrument: its recessed socket is cut into the fascia.
fascia=bpy.data.objects['Dashboard_PaintedFascia']
bpy.ops.mesh.primitive_cylinder_add(vertices=64,radius=.0278,depth=.07,location=(0,0,0));cutter=bpy.context.object;cutter.parent=parent;cutter.location=(-.107,-.142,.339);cutter.rotation_euler=(math.pi/2,0,0)
mod=fascia.modifiers.new('Recessed instrument aperture','BOOLEAN');mod.operation='DIFFERENCE';mod.solver='EXACT';mod.object=cutter
bpy.context.view_layer.objects.active=fascia;fascia.select_set(True);bpy.ops.object.modifier_apply(modifier=mod.name);bpy.data.objects.remove(cutter,do_unlink=True)
cylinder('Instrument_Recess',(-.107,-.130,.339),.0284,.009,dark,vertices=64)
cylinder('Instrument_BevelRing',(-.107,-.124,.339),.0266,.005,ivory,vertices=64)
cylinder('Instrument_DialFace',(-.107,-.1208,.339),.0248,.0015,dial,vertices=64)
paths=[]
for i in range(49):
 a=math.radians(220-i*5.8);ri=.019 if i%4==0 else .0212;ro=.0233
 paths.append([(-.107+math.cos(a)*ri,-.1196,.339+math.sin(a)*ri),(-.107+math.cos(a)*ro,-.1196,.339+math.sin(a)*ro)])
line('Instrument_Scale',paths,ink,.00024)
line('Instrument_Needle',[[(-.105,-.1188,.337),(-.121,-.1188,.349)]],ink,.00055)
cylinder('Instrument_NeedlePin',(-.107,-.118,.339),.0017,.001,metal,vertices=16)
box('Instrument_Odometer',(-.107,-.119,.330),(.011,.001,.0038),ink,.0007)
for x in [-.115,-.107,-.099]:cylinder('Instrument_IndicatorLamp',(x,-.119,.324),.0012,.001,blue,vertices=12)
# Glovebox occupies the broad passenger face; thin seams replace stuck-on plates.
box('Dashboard_Glovebox',(.106,-.129,.333),(.159,.005,.044),paint,.003)
line('Dashboard_GloveboxSeam',[[ (.028,-.1255,.313),(.028,-.1255,.354),(.184,-.1255,.354),(.184,-.1255,.313),(.028,-.1255,.313)]],dark,.00055)
box('Dashboard_GloveboxLatch',(.106,-.124,.326),(.020,.003,.004),ivory,.001)
# Vents are recessed painted frames, with dark slots and finer integral blades.
for x,z,w in [(-.182,.322,.029),(.183,.304,.029),(-.024,.342,.027),(.012,.342,.027)]:
 box('Vent_PaintedFrame',(x,-.128,z),(w+.006,.005,.018),paint,.002)
 box('Vent_DarkRecess',(x,-.1248,z),(w,.001,.013),rubber,.0018)
 for dz in [-.0042,0,.0042]:box('Vent_IntegralBlade',(x,-.123,z+dz),(w*.89,.002,.0011),paint,.0004)
 box('Vent_Slider',(x,-.121,z),(.002,.002,.008),ivory,.0005)
# A slim hanging center control stack leaves visible footwell space.
box('Dashboard_CenterStack',(0,-.135,.283),(.077,.032,.067),dark,.004)
box('Radio_IvoryFace',(0,-.116,.297),(.067,.006,.025),ivory,.003)
box('Radio_FrequencyWindow',(0,-.1115,.300),(.040,.0015,.006),ink,.0008)
line('Radio_FrequencyTicks',[[(-.017+i*.0034,-.1105,.298),(-.017+i*.0034,-.1105,.302)] for i in range(11)],ivory,.00020)
for x in [-.026,.026]:cylinder('Radio_TuningKnob',(x,-.109,.298),.0048,.005,ivory,vertices=24)
for x in [-.013,0,.013]:box('Radio_Preset',(x,-.110,.290),(.008,.003,.0023),paint,.0006)
box('HVAC_SliderPanel',(0,-.115,.270),(.060,.004,.018),paint,.0015)
for z in [.266,.273]:
 line('HVAC_TravelSlot',[[(-.023,-.112,z),(.023,-.112,z)]],rubber,.00065)
 box('HVAC_Slider',(-.009 if z<.27 else .011,-.110,z),(.006,.003,.004),ivory,.0007)
for x in [-.045,.038,.058]:cylinder('Dashboard_PullSwitch',(x,-.125,.316),.0033,.010,ivory,vertices=16)
# Classic ivory steering wheel; clean spoke geometry and real control stalks.
origin=Vector((-.107,-.075,.340));rot=Matrix.Rotation(1.18,4,'X')
def wc(v):return origin+rot.to_3x3()@Vector(v)
bpy.ops.mesh.primitive_torus_add(major_segments=80,minor_segments=12,major_radius=.039,minor_radius=.0033)
o=setup(bpy.context.object,'Steering_IvoryRim',ivory);o.location=origin;o.rotation_euler=(1.18,0,0)
for f in o.data.polygons:f.use_smooth=True
for sign in [-1,1]:
 line('Steering_DoubleSpoke',[[wc((sign*.010,-.002,-.001)),wc((sign*.024,-.005,-.001)),wc((sign*.036,-.003,-.001))],[wc((sign*.010,-.007,-.001)),wc((sign*.025,-.009,-.001)),wc((sign*.036,-.008,-.001))]],ivory,.0022)
cylinder('Steering_HornHub',origin,.012,.011,ivory,rot=(1.18,0,0),vertices=48)
cylinder('Steering_HornInset',wc((0,0,.006)),.009,.0015,ivory,rot=(1.18,0,0),vertices=48)
line('Steering_Column',[[origin,(-.107,-.152,.316)]],dark,.006)
for sign in [-1,1]:
 line('Steering_Stalk',[[(-.107+sign*.009,-.109,.323),(-.107+sign*.036,-.104,.321)]],dark,.0015)
 box('Steering_StalkTip',(-.107+sign*.037,-.104,.321),(.009,.005,.004),dark,.001)
# Thin painted transmission tunnel with a pleated gaiter, lever, and handbrake.
loft('Floor_TransmissionTunnel',[(0,y,.158,w,h) for y,w,h in [(-.16,.023,.012),(-.12,.027,.023),(.02,.026,.027),(.12,.020,.016),(.15,.012,.006)]],'Y',blue)
box('Gear_Surround',(0,-.045,.188),(.042,.057,.006),dark,.005)
for i in range(4):
 z=.192+i*.004;w=.017-i*.003
 loft('Gear_GaiterPleat',[(0,-.045,z,w,.022-i*.003),(0,-.045,z+.003,w*.83,.018-i*.002)],'Z',rubber,n=24)
line('Gear_Lever',[[ (0,-.045,.206),(0,-.036,.237),(.002,-.030,.251)]],dark,.0025)
loft('Gear_RoundedKnob',[(.002,-.030,z,w,d) for z,w,d in [(.246,.004,.004),(.252,.009,.008),(.262,.010,.009),(.268,.006,.005)]],'Z',dark,n=24)
line('Gear_HPattern',[[(-.002,-.035,.267),(-.002,-.025,.267)],[(.006,-.035,.267),(.006,-.025,.267)],[(-.002,-.030,.267),(.006,-.030,.267)]],ivory,.00025)
line('Handbrake_Handle',[[ (.027,.003,.175),(.029,.028,.198),(.029,.055,.199)]],dark,.0035)
box('Floor_Carpet',(0,.063,.141),(.414,.533,.014),carpet,.005)
for x in [-.11,.11]:
 box('Footwell_RubberMat',(x,-.078,.151),(.135,.119,.004),rubber,.005)
 for i in range(12):box('Footwell_MatRib',(x,-.124+i*.008,.154),(.113,.0012,.0008),dark,.0003)
for x in [-.130,-.103,-.076]:
 box('Pedal_Stem',(x,-.155,.176),(.004,.005,.044),metal,.001,rot=(-.28,0,0));box('Pedal_RubberPad',(x,-.144,.181),(.017,.006,.025),rubber,.002,rot=(-.28,0,0))
 for dz in [-.006,0,.006]:box('Pedal_GripRib',(x,-.140,.181+dz),(.013,.0015,.001),dark,.0003)
# Doors: painted window rail, broad stamped vinyl insert, manual crank, and separate pull handle.
for sign,side in [(-1,'L'),(1,'R')]:
 for yy,label,length in [(-.047,'Front',.192),(.184,'Rear',.171)]:
  x=sign*.239;z0=.184;y0=yy-length*.5;y1=yy+length*.5
  yz=[(y0+.005,z0),(y1-.035,z0),(y1-.007,.208),(y1,.255),(y1,.342),(y0+.004,.342),(y0,.322),(y0,.205)]
  vs=[(x+sign*d,y,z) for d in [0,.006] for y,z in yz];n=len(yz);fs=[tuple(reversed(range(n))),tuple(n+i for i in range(n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
  o=mesh('Door_'+label+'_'+side+'_PaintedShell',vs,fs,paint,False);b=o.modifiers.new('Panel edge radius','BEVEL');b.width=.002;b.segments=3;o.modifiers.new('Panel normals','WEIGHTED_NORMAL')
  box('Door_'+label+'_'+side+'_VinylInsert',(x-sign*.004,yy,.262),(.004,length*.89,.123),blue,.005)
  box('Door_'+label+'_'+side+'_UpperRail',(x-sign*.004,yy,.343),(.013,length,.012),paint,.004)
  # Subtle stamped lines, not floating large cushions.
  line('Door_'+label+'_'+side+'_StampedSeam',[[ (x-sign*.007,yy-length*.40,.229),(x-sign*.007,yy+length*.32,.229),(x-sign*.007,yy+length*.39,.241)]],dark,.0006)
  line('Door_'+label+'_'+side+'_ArmrestPull',[[ (x-sign*.012,yy-.032,.287),(x-sign*.025,yy-.025,.293),(x-sign*.025,yy+.036,.293),(x-sign*.012,yy+.042,.287)]],ivory,.0021)
  for dy in [-.031,.041]:cylinder('Door_'+label+'_'+side+'_HandleScrew',(x-sign*.010,yy+dy,.288),.0016,.002,metal,rot=(0,math.pi/2,0),vertices=12)
  crankY=yy-.047
  cylinder('Door_'+label+'_'+side+'_CrankHub',(x-sign*.011,crankY,.308),.006,.009,ivory,rot=(0,math.pi/2,0),vertices=24)
  line('Door_'+label+'_'+side+'_WindowCrank',[[ (x-sign*.016,crankY,.308),(x-sign*.018,crankY+.015,.294)]],metal,.0020)
  cylinder('Door_'+label+'_'+side+'_CrankKnob',(x-sign*.023,crankY+.015,.294),.004,.012,ivory,rot=(0,math.pi/2,0),vertices=24)
  line('Door_'+label+'_'+side+'_ReleaseHandle',[[ (x-sign*.011,yy+.044,.315),(x-sign*.019,yy+.028,.315)]],ivory,.0022)
  # Slim storage lip fits the stamped lower panel.
  line('Door_'+label+'_'+side+'_PocketLip',[[ (x-sign*.009,yy-.012,.212),(x-sign*.018,yy-.008,.218),(x-sign*.018,yy+.044,.218),(x-sign*.009,yy+.051,.212)]],blue,.002)
# Roof trim, sun visors, and rear-view mirror complete the sightline through glass.
for x in [-.105,.105]:
 box('SunVisor',(x,-.139,.513),(.153,.013,.039),cloth,.005,rot=(.08,0,0))
 line('SunVisor_Hinge',[[ (x-.05,-.140,.534),(x+.05,-.140,.534)]],metal,.0015)
line('RearViewMirror_Stem',[[ (0,-.145,.529),(0,-.129,.493)]],dark,.002)
box('RearViewMirror_Housing',(0,-.127,.486),(.080,.013,.027),dark,.004)
mirror=mat('Cabin04_Mirror',(.20,.28,.29),.15);box('RearViewMirror_Glass',(0,-.1185,.486),(.071,.0015,.019),mirror,.002)
# Belt webbing lies retracted at the pillars; no occupied-seat pose is implied.
for sign in [-1,1]:line('Pillar_BeltWebbing',[[ (sign*.224,.075,.462),(sign*.226,.084,.37),(sign*.226,.093,.26),(sign*.218,.10,.188)]],dark,.002)
# Keep all source car files and earlier experiments intact.
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Car_Original_Parts_v04.blend'))
report={'stage':'reference-based form rebuild','reference':'Nissan Pao owner/dealer interior photos; Renault Classic and Volkswagen official reference notes','continuous_upholstery':True,'interior_objects':len(created),'dashboard':'thin painted vertical fascia + separate narrow crashpad + recessed single gauge + open footwells','seat':'broad woven cloth panels, restrained side curvature, continuous upholstery surface, edge welts and stitching','door':'painted rails, broad stamped vinyl insert, manual window crank, pull/release hardware','production_approved':False}
(out/'interior-v04-report.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8');print(json.dumps(report))

import bpy,bmesh,ast,math,json
from pathlib import Path
from mathutils import Vector,Matrix
s=bpy.context.scene;out=Path(bpy.data.filepath).parent;parent=bpy.data.objects['Body_Remainder'].parent
col=bpy.data.collections['04_Powertrain']
for o in list(col.objects):bpy.data.objects.remove(o,do_unlink=True)
created=[]
source=Path(__file__).with_name('interior-v03.py').read_text(encoding='utf-8')
for node in ast.parse(source).body:
 if isinstance(node,ast.FunctionDef):exec(compile(ast.Module(body=[node],type_ignores=[]),'helpers','exec'),globals())
dark=bpy.data.materials['Cabin_DeepPetrol'];rubber=bpy.data.materials['Cabin_Rubber'];brass=bpy.data.materials['Cabin_MutedBrass'];ivory=bpy.data.materials['Cabin_WarmIvory']
cast=mat('Engine_CastAlloy',(.19,.22,.21),.72);cover=mat('Engine_PaintedCover',(.15,.22,.22),.64)
loft('Engine_Crankcase',[(0,y,.208,w,h) for y,w,h in [(-.402,.044,.018),(-.39,.070,.041),(-.32,.072,.043),(-.271,.063,.038),(-.26,.043,.021)]],'Y',cast)
box('Engine_Sump',(0,-.333,.169),(.113,.120,.020),dark,.007)
loft('Engine_CylinderHead',[(0,y,.255,w,h) for y,w,h in [(-.392,.040,.008),(-.385,.053,.021),(-.28,.053,.021),(-.271,.040,.008)]],'Y',cast)
loft('Engine_ValveCover',[(0,y,.276,w,h) for y,w,h in [(-.389,.031,.003),(-.38,.042,.012),(-.29,.042,.012),(-.277,.030,.004)]],'Y',cover)
for x in [-.022,0,.022]:box('ValveCover_EmbossedRib',(x,-.334,.288),(.004,.075,.002),ivory,.0008)
for x in [-.050,.050]:
 for y in [-.376,-.291]:cylinder('CylinderHead_Bolt',(x,y,.270),.003,.004,brass,rot=(0,0,0),vertices=6)
cylinder('Oil_FillerCap',(.018,-.286,.289),.009,.006,rubber,rot=(0,0,0),vertices=24)
for y in [-.378,-.35,-.322,-.294]:
 cylinder('SparkPlug',(-.041,y,.275),.003,.012,ivory,rot=(0,0,0),vertices=12)
 line('Ignition_Cable',[[(-.041,y,.281),(-.052,y,.294),(-.067,-.303,.283),(-.067,-.290,.259)]],rubber,.0016)
 line('Exhaust_ManifoldRunner',[[(.052,y,.247),(.074,y,.241),(.083,y,.219),(.083,-.332,.203)]],cast,.007)
for x in [-.053,0,.053]:
 cylinder('Front_Pulley',(x,-.408,.220),.023 if x==0 else .016,.009,dark)
 cylinder('Pulley_CenterBolt',(x,-.414,.220),.004,.003,brass,vertices=6)
line('Accessory_Belt',[[(-.068,-.412,.221),(-.060,-.412,.236),(0,-.412,.245),(.061,-.412,.237),(.069,-.412,.221),(.061,-.412,.203),(0,-.412,.196),(-.061,-.412,.204),(-.068,-.412,.221)]],rubber,.002)
cylinder('Alternator',(-.086,-.373,.229),.018,.044,cast,rot=(math.pi/2,0,0),vertices=24)
for z in [.22,.229,.238]:line('Alternator_CoolingFin',[[(-.104,-.397,z),(-.106,-.35,z)]],dark,.0014)
box('Radiator_Core',(0,-.427,.225),(.239,.012,.110),dark,.004)
for x in [-.111+i*.010 for i in range(23)]:box('Radiator_CoolingFin',(x,-.435,.225),(.0013,.002,.098),cast,.0004)
for z in [.174,.276]:box('Radiator_Tank',(0,-.425,z),(.239,.020,.012),cast,.003)
cylinder('Radiator_Cap',(.060,-.425,.285),.008,.006,brass,rot=(0,0,0),vertices=16)
line('Radiator_UpperHose',[[(-.07,-.422,.270),(-.073,-.403,.283),(-.063,-.380,.285),(-.041,-.365,.270)]],rubber,.006)
# Battery includes a separate lid, six cell caps, terminals, and hold-down.
box('Battery_Case',(.143,-.320,.220),(.061,.083,.063),rubber,.004)
box('Battery_Lid',(.143,-.320,.255),(.064,.086,.009),dark,.003)
for y in [-.345,-.320,-.295]:
 for x in [.132,.154]:cylinder('Battery_CellCap',(x,y,.262),.004,.003,ivory,rot=(0,0,0),vertices=12)
for y in [-.350,-.289]:
 cylinder('Battery_Terminal',(.143,y,.265),.004,.009,brass,rot=(0,0,0),vertices=12)
line('Battery_Lead',[[ (.143,-.350,.270),(.114,-.367,.276),(.100,-.380,.256)]],rubber,.003)
line('Battery_HoldDown',[[ (.111,-.320,.196),(.111,-.320,.263),(.175,-.320,.263),(.175,-.320,.196)]],brass,.0015)
for o in created:o['vehicle_v03_interior']=False;o['vehicle_v03_powertrain']=True
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Car_Original_Parts_v03.blend'))
print('Powertrain refined:',len(created),'objects')

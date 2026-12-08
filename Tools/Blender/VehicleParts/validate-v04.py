import bpy,math,json,os
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
s=bpy.data.scenes.get("Vehicle_Parts_Workshop") or bpy.context.scene;s.frame_set(1);out=Path(bpy.data.filepath).parent
meshes=[o for o in s.objects if o.type=='MESH' and o.name!='Reference_Complete']
empty=[o.name for o in meshes if not o.data.polygons]
nonfinite=[o.name for o in meshes if any(not math.isfinite(c) for v in o.data.vertices for c in v.co)]
body=bpy.data.objects['Body_Remainder'];m=body.data;bvh=BVHTree.FromPolygons([v.co for v in m.vertices],[list(p.vertices) for p in m.polygons],all_triangles=False)
checks=[]
for cx,side in [(-.20190,'L'),(.20190,'R')]:
 blocked=[];count=0
 for ix in range(-5,6):
  for iz in range(-5,6):
   dx=ix*.008;dz=iz*.008
   if (dx/.046)**2+(dz/.049)**2>.95:continue
   count+=1;point,normal,index,distance=bvh.ray_cast(Vector((cx+dx,-.60,.240+dz)),Vector((0,1,0)),.1549)
   if point is not None:blocked.append([dx,dz,list(point)])
 checks.append({'side':side,'rays':count,'blocked':len(blocked),'samples':blocked[:5]})
glass=[o for o in meshes if o.name.startswith('Glass_')]
assert len(glass)==6,len(glass)
assert all(o.data.materials and o.data.materials[0].name=='Vehicle_Glass_Transparent' for o in glass)
assert not empty and not nonfinite,(empty,nonfinite)
assert all(c['blocked']==0 for c in checks),checks
report={'pid':os.getpid(),'file':bpy.data.filepath,'mesh_objects':len(meshes),'base_triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in meshes),'empty_meshes':empty,'nonfinite_meshes':nonfinite,'lamp_opening_ray_checks':checks,'glass_panels':len(glass),'source_input_faces':len(bpy.data.objects['차량원본'].data.polygons),'validation':'PASS','limits':'Exterior panel edge finish, final UV bake/game materials/colliders/scale and Unity integration remain separate.'}
(out/'vehicle-v04-validation.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8');print(json.dumps(report))

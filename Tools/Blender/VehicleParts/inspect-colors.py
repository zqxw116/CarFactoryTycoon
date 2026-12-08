import bpy,json
from pathlib import Path
from mathutils import Vector
s=bpy.context.scene;m=bpy.data.objects['Body_Remainder'].data
mat=m.materials[0];image=next(n.image for n in mat.node_tree.nodes if n.type=='TEX_IMAGE' and n.image)
pixels=list(image.pixels);w,h=image.size
rows=[]
for face in m.polygons:
 uv=sum((m.uv_layers.active.data[i].uv for i in face.loop_indices),Vector((0,0)))/len(face.loop_indices)
 x=min(w-1,max(0,int(uv.x*w)));y=min(h-1,max(0,int(uv.y*h)));idx=(y*w+x)*4
 rows.append({'i':face.index,'c':list(face.center),'rgb':[round(t,4) for t in pixels[idx:idx+3]],'n':list(face.normal)})
(Path(bpy.data.filepath).parent/'body-colors.json').write_text(json.dumps(rows),encoding='utf-8')
print('sampled',len(rows),'faces from',image.name)

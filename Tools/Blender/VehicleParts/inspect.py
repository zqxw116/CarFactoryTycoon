import bpy,json,os
print(json.dumps({"pid":os.getpid(),"file":bpy.data.filepath,"scene":bpy.context.scene.name,"objects":[o.name for o in bpy.context.scene.objects if o.type=="MESH"]},ensure_ascii=True))

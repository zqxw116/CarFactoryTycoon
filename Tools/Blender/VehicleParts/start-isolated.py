import bpy,sys,json,os
from pathlib import Path
sys.path.insert(0,str(Path.home()/"AppData/Roaming/Blender Foundation/Blender/5.2/scripts/addons"))
import blender_mcp
blender_mcp.register()
for scene in bpy.data.scenes:
    scene.blendermcp_port=9877
    scene.blendermcp_auto_start_server=False
server=blender_mcp.BlenderMCPServer(host="127.0.0.1",port=9877)
bpy.types.blendermcp_server=server
server.start()
Path(__file__).with_name("isolated-session.json").write_text(json.dumps({"pid":os.getpid(),"port":9877,"file":bpy.data.filepath}),encoding="utf-8")

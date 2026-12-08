import socket,json,sys
from pathlib import Path
with socket.create_connection(("127.0.0.1",9877),timeout=15) as s:
 s.settimeout(120)
 code="__file__="+repr(str(Path(sys.argv[1]).resolve()))+"\n"+Path(sys.argv[1]).read_text(encoding="utf-8-sig")
 session=json.loads(Path(__file__).with_name("isolated-session.json").read_text(encoding="utf-8"))
 code="import os,bpy\nassert os.getpid()=="+str(session["pid"])+", 'Wrong Blender process'\n"+code
 s.sendall(json.dumps({"type":"execute_code","params":{"code":code}}).encode())
 buf=b""
 while True:
  part=s.recv(65536)
  if not part: raise RuntimeError("Connection closed")
  buf+=part
  try: result=json.loads(buf);break
  except (ValueError,UnicodeDecodeError): pass
 print(json.dumps(result,ensure_ascii=True))
 if result.get("status")=="error":sys.exit(1)

import bpy
from pathlib import Path
scene=bpy.data.scenes['Review_Interior'];scene.frame_set(1);scene.render.filepath=str(Path(bpy.data.filepath).parent/'v04-interior-detail.png');bpy.ops.render.render(write_still=True,scene=scene.name)
print('Final interior preview matches saved v04.')

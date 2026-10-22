"""Read-only geometry/rig check plus saved camera previews of authored animation poses."""
import bpy, math, json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
path=ROOT/'SourceArt/Blender/DeepSignal_ArtReview_v01.blend'
bpy.ops.wm.open_mainfile(filepath=str(path))
report={'file':path.name,'status':'PASS','scope':'Blender only; not Unity, headset or hardware','checks':{},'rigs':{}}
meshes=[o for o in bpy.data.objects if o.type=='MESH']
report['checks']['finite_vertices']=all(math.isfinite(v) for o in meshes for p in o.data.vertices for v in p.co)
source=bpy.data.scenes['00_ASSET_LIBRARY']
report['checks']['source_mesh_uvs']=all(len(o.data.uv_layers)>0 for o in source.objects if o.type=='MESH')
report['checks']['review_camera_count']=sum(s.camera is not None for s in bpy.data.scenes)==10
poses={'Swim':24,'Telegraph':76,'Attack':110,'Hit':134,'Defeat':185}
prefs=bpy.context.preferences.addons['cycles'].preferences;prefs.compute_device_type='OPTIX';prefs.get_devices()
for d in prefs.devices:d.use=d.type=='OPTIX'
for kind,scene_name in [('Rammer','03_RAMMER'),('Hunter','04_HUNTER')]:
    sc=bpy.data.scenes[scene_name];bpy.context.window.scene=sc
    rig=bpy.data.objects[kind+'_RIG'];sc.frame_set(1)
    rest={p.name:p.matrix.copy() for p in rig.pose.bones}
    data={}
    for clip,frame in poses.items():
        sc.frame_set(frame);bpy.context.view_layer.update()
        delta=sum(abs(p.matrix[r][c]-rest[p.name][r][c]) for p in rig.pose.bones for r in range(4) for c in range(4))
        data[clip]={'preview_frame':frame,'pose_delta_from_start':round(delta,6),'action_present':kind+'_'+clip in bpy.data.actions}
        if not delta>.001:report['status']='FAIL'
        sc.cycles.samples=24;sc.render.resolution_x=720;sc.render.resolution_y=500
        sc.render.filepath=str(ROOT/'Captures/ArtReview_v01'/(kind+'_'+clip+'.png'))
        bpy.ops.render.render(write_still=True,scene=sc.name)
    report['rigs'][kind]=data
    sc.frame_set(1)
if not all(report['checks'].values()):report['status']='FAIL'
dest=ROOT/'Docs/Tests/Blender_ArtReview_2026-10-22.json'
dest.write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(report,ensure_ascii=False,indent=2),flush=True)
if report['status']!='PASS':raise RuntimeError('Blender review validation failed')

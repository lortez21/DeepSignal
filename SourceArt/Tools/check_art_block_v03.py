"""Read the saved v03 file, check real deformations and render review animations."""
import bpy,math,json,sys
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2]
CAP=ROOT/'Captures/ArtReview_v03';FRAMES=CAP/'AnimationFrames'
bpy.ops.wm.open_mainfile(filepath=str(ROOT/'SourceArt/Blender/DeepSignal_ArtReview_v03.blend'))
report={'status':'PASS','scope':'Saved Blender source and authored motion only; not Unity, headset, or platform','checks':{},'creatures':{}}
report['checks']['finite_source_vertices']=all(math.isfinite(x) for o in bpy.data.objects if o.type=='MESH' for v in o.data.vertices for x in v.co)
report['checks']['review_cameras_present']=all(bpy.data.scenes[n].camera for n in ['01_SUBMERSIBLE','02_COCKPIT','03_RAMMER','04_HUNTER','07_OCEAN_MENU_LOOK','15_WEAPON_MOTION'])
prefs=bpy.context.preferences.addons['cycles'].preferences;prefs.compute_device_type='OPTIX';prefs.get_devices()
for d in prefs.devices:d.use=d.type=='OPTIX'

def vertices(obj):
    ev=obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
    return [v.co.copy() for v in ev.data.vertices]

clips={'Swim':24,'Telegraph':76,'Attack':110,'Hit':134,'Defeat':185}
for kind,sn in [('Rammer','03_RAMMER'),('Hunter','04_HUNTER')]:
    sc=bpy.data.scenes[sn];bpy.context.window.scene=sc;sc.frame_set(1)
    rig=bpy.data.objects[kind+'_RIG'];body=bpy.data.objects[kind+' continuous organic body']
    rest=vertices(body);results={}
    for clip,frame in clips.items():
        sc.frame_set(frame);now=vertices(body)
        mx=max((a-b).length for a,b in zip(now,rest))
        finite=all(math.isfinite(x) for v in now for x in v)
        bounds=max(max(v[i] for v in now)-min(v[i] for v in now) for i in range(3))
        results[clip]={'action_present':kind+'_'+clip in bpy.data.actions,'max_body_displacement_m':round(mx,5),
          'finite':finite,'largest_body_extent_m':round(bounds,4),'preview_frame':frame}
        if not (finite and mx>.001 and bounds<12):report['status']='FAIL'
        sc.cycles.samples=16;sc.render.resolution_x=840;sc.render.resolution_y=525
        sc.render.filepath=str(CAP/(kind+'_'+clip+'.png'))
        bpy.ops.render.render(write_still=True,scene=sn)
    report['creatures'][kind]={'bone_count':len(rig.data.bones),'states':results}
    sc.frame_set(1)

sc=bpy.data.scenes['15_WEAPON_MOTION'];bpy.context.window.scene=sc
sc.frame_set(18);a=bpy.data.objects['Yaw_PIVOT'].rotation_euler.z
sc.frame_set(38);b=bpy.data.objects['Yaw_PIVOT'].rotation_euler.z
report['checks']['weapon_aim_changes']=abs(a-b)>.3
sc.frame_set(70);a=bpy.data.objects['Recoil_SLIDER'].location.copy()
sc.frame_set(72);b=bpy.data.objects['Recoil_SLIDER'].location.copy()
report['checks']['weapon_recoil_returns']=.12<(a-b).length<.14
sc.frame_set(105);c=bpy.data.objects['Recoil_SLIDER'].location.copy()
report['checks']['weapon_recoil_returns'] &= (a-c).length<.0001
sc.frame_set(1);a=bpy.data.objects['PREVIEW_ONLY muzzle discharge'].scale.x
sc.frame_set(72);b=bpy.data.objects['PREVIEW_ONLY muzzle discharge'].scale.x
report['checks']['muzzle_effect_triggers']=a<.001 and b>.9

sc=bpy.data.scenes['07_OCEAN_MENU_LOOK'];bpy.context.window.scene=sc
water=bpy.data.objects['V03 animated ocean surface'];sc.frame_set(1)
a=vertices(water)[::500];sc.frame_set(100);b=vertices(water)[::500]
delta=max((x-y).length for x,y in zip(a,b))
report['checks']['ocean_geometry_animates']=delta>.01
report['ocean_sample_max_delta_m']=round(delta,5)
sc.frame_set(1)

sc=bpy.data.scenes['02_COCKPIT'];bpy.context.window.scene=sc;sc.frame_set(1)
deg=bpy.context.evaluated_depsgraph_get();camera=sc.camera;blocked=[]
for angle in [-10,0,10]:
    origin=camera.location.copy();direction=Vector((math.sin(math.radians(angle)),math.cos(math.radians(angle)),0))
    remaining=6.0
    for i in range(12):
        hit,loc,norm,face,obj,mat=sc.ray_cast(deg,origin,direction,distance=remaining)
        if not hit:break
        dist=(loc-origin).length;remaining-=dist+.003
        transparent_review_volume=any(m and m.use_nodes and any(n.type=='PRINCIPLED_VOLUME' for n in m.node_tree.nodes) for m in obj.data.materials)
        if not transparent_review_volume and 'glass' not in obj.name.lower() and 'windscreen' not in obj.name.lower() and 'silt' not in obj.name.lower():
            blocked.append({'angle':angle,'object':obj.name,'distance':round(6-remaining,3)});break
        origin=loc+direction*.003
        if remaining<=0:break
report['checks']['central_cockpit_rays_clear']=not blocked
report['cockpit_ray_obstructions']=blocked
if not all(report['checks'].values()):report['status']='FAIL'
(ROOT/'Docs/Tests/Art_Block_v03.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print('ART CHECK '+json.dumps(report,ensure_ascii=False),flush=True)
if report['status']!='PASS':raise RuntimeError('Art source/motion validation failed')

if '--no-animation-renders' not in sys.argv:
    sequences=[('Rammer','03_RAMMER',list(range(1,201,4))),('Hunter','04_HUNTER',list(range(1,201,4))),
               ('Weapon','15_WEAPON_MOTION',[1]+list(range(2,121,2))),('Ocean','07_OCEAN_MENU_LOOK',list(range(1,145,4)))]
    for label,name,frames in sequences:
        if '--refresh-defeat' in sys.argv and label not in ['Rammer','Hunter']:continue
        folder=FRAMES/label;folder.mkdir(parents=True,exist_ok=True)
        sc=bpy.data.scenes[name];bpy.context.window.scene=sc
        sc.cycles.samples=12;sc.render.resolution_x=640;sc.render.resolution_y=400
        if label=='Ocean':sc.cycles.samples=16
        for i,frame in enumerate(frames):
            if '--refresh-defeat' in sys.argv and frame<153:continue
            sc.frame_set(frame);sc.render.filepath=str(folder/('%03d_%03d.png'%(i,frame)))
            bpy.ops.render.render(write_still=True,scene=name)
        print('ANIMATION READY '+label,flush=True)
        sc.frame_set(1)
print('ART BLOCK CHECK COMPLETE',flush=True)

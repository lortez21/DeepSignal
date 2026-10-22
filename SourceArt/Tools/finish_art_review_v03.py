"""Assemble the V03 Blender review: animated water, weapons, rotor motion.
Rebuild order: revise_combat_vessel.py; refine_organic_art.py; this script.
Optional --input path loads an inspected organic checkpoint.
"""
import bpy, ast, math, random, json, sys
from pathlib import Path
from mathutils import Vector
from math import sin,cos,pi
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'SourceArt/Blender'
RENDERS=ROOT/'Captures/ArtReview_v03';RENDERS.mkdir(parents=True,exist_ok=True)
input_path=Path(sys.argv[sys.argv.index('--input')+1]) if '--input' in sys.argv else OUT/'DeepSignal_OrganicBase_v03.blend'
bpy.ops.wm.open_mainfile(filepath=str(input_path))
library=bpy.data.scenes['00_ASSET_LIBRARY'];bpy.context.window.scene=library
COL=None;ASSETS={};MATS={}
source=ast.parse((ROOT/'SourceArt/Tools/build_art_review.py').read_text(encoding='utf-8'))
names={'put','material','smooth','bevel','box','ellipsoid','rod','tube','mesh','ring','text',
       'parent_keep','empty','instance','setup_scene','camera','light','studio'}
exec(compile(ast.Module(body=[n for n in source.body if isinstance(n,ast.FunctionDef) and n.name in names],type_ignores=[]),'art_helpers','exec'))
ship=bpy.data.collections['01_SUBMERSIBLE_DS07'];gun=bpy.data.collections['02_TURRET_SINGLE']
COL=ship
deckmat=bpy.data.materials['V02 | armor plates']
mesh('V03 forward sill infill',[(-1.40,1.05,.76),(1.40,1.05,.76),(1.16,2.21,.76),(-1.16,2.21,.76),
     (-1.40,1.05,.87),(1.40,1.05,.87),(1.16,2.21,.87),(-1.16,2.21,.87)],
     [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],deckmat)

def curves(action):
    for layer in action.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                for fc in bag.fcurves:yield fc

def named_action(obj,name):
    if obj.animation_data and obj.animation_data.action:
        a=obj.animation_data.action;a.name=name;a.use_fake_user=True;return a

# Separate demonstration animations, replaceable by controller poses in Unity.
yaw=bpy.data.objects['Yaw_PIVOT'];pitch=bpy.data.objects['Pitch_PIVOT'];recoil=bpy.data.objects['Recoil_SLIDER']
for o in [yaw,pitch,recoil]:o.rotation_mode='XYZ'
for frame,a,b in [(1,0,0),(18,-16,-6),(38,17,8),(56,0,0),(120,0,0)]:
    yaw.rotation_euler.z=math.radians(a);pitch.rotation_euler.x=math.radians(b)
    yaw.keyframe_insert('rotation_euler',frame=frame);pitch.keyframe_insert('rotation_euler',frame=frame)
named_action(yaw,'Turret_Aim_YawPreview');named_action(pitch,'Turret_Aim_PitchPreview')
rest=recoil.location.copy()
for frame,offset in [(1,0),(70,0),(72,-.13),(77,0),(84,0),(86,-.13),(91,0),(98,0),(100,-.13),(105,0),(120,0)]:
    recoil.location=rest+Vector((0,offset,0));recoil.keyframe_insert('location',frame=frame)
named_action(recoil,'Turret_Recoil_FirePreview')
COL=gun
flashMat=material('V03 | underwater discharge preview',(.12,.65,.9),0,.3,10)
flash=ellipsoid('PREVIEW_ONLY muzzle discharge',(0,2.24,.52),(.085,.18,.085),flashMat,20,12)
parent_keep(flash,recoil)
for frame,size in [(1,.0001),(70,.0001),(72,1),(74,.0001),(84,.0001),(86,1),(88,.0001),(98,.0001),(100,1),(102,.0001),(120,.0001)]:
    flash.scale=(size,)*3;flash.keyframe_insert('scale',frame=frame)
a=named_action(flash,'FX_Muzzle_Preview')
for fc in curves(a):
    for k in fc.keyframe_points:k.interpolation='LINEAR'
flash['export_note']='Temporary Blender visual reference. Rebuild as pooled Unity VFX, not a gameplay projectile.'

# Two pump-jet rotors spin inside their fixed protective ducts.
COL=ship
for side in [-1,1]:
    rotor=empty('V03 pumpjet rotating impeller '+str(side),(side*1.96,-5.66,.37))
    blades=[o for o in ship.objects if o.name.startswith('V02 curved pumpjet impeller') and sum(v.co.x for v in o.data.vertices)*side>0]
    for o in blades:parent_keep(o,rotor)
    for frame,angle in [(1,0),(49,2*pi)]:
        rotor.rotation_euler.y=angle;rotor.keyframe_insert('rotation_euler',frame=frame)
    a=named_action(rotor,'PumpJet_Rotation_'+str(side))
    for fc in curves(a):
        for k in fc.keyframe_points:k.interpolation='LINEAR'
        fc.modifiers.new('CYCLES')

sc=setup_scene('15_WEAPON_MOTION');sc.frame_end=120
instance(gun,'Pressure cannon motion demonstration');studio(sc,22)
camera(sc,(4.8,6.0,3.0),(0,1.3,.55),48)
sc.render.resolution_x=1440;sc.render.resolution_y=900
for name,frame in [('AIM',1),('FIRE / RECOIL',70),('RESET',108)]:sc.timeline_markers.new(name,frame=frame)
shotMat=material('V03 | bolt core preview',(.07,.5,.75),0,.25,6)
bubbleMat=material('V03 | bubble reference',(.2,.35,.38),0,.09)
bs=bubbleMat.node_tree.nodes['Principled BSDF'];bs.inputs['Transmission Weight'].default_value=.85;bs.inputs['IOR'].default_value=1.06
for i,start in enumerate([72,86,100]):
    bolt=ellipsoid('PREVIEW_ONLY pulse '+str(i),(0,2.25,.52),(.035,.28,.035),shotMat,16,8)
    for frame,y,size in [(1,2.25,.0001),(start-1,2.25,.0001),(start,2.25,1),(start+6,6.7,1),(start+7,7,.0001),(120,7,.0001)]:
        bolt.location.y=y;bolt.scale=(size,)*3;bolt.keyframe_insert('location',frame=frame);bolt.keyframe_insert('scale',frame=frame)
    a=named_action(bolt,'FX_PulsePreview_'+str(i))
    for fc in curves(a):
        for k in fc.keyframe_points:k.interpolation='LINEAR'
    for j in range(8):
        a=j*2*pi/8;bub=ellipsoid('PREVIEW_ONLY discharge microbubble',(0,2.32,.52),(.018,.018,.018),bubbleMat,12,8)
        for frame,r,y,size in [(1,0,2.32,.0001),(start-1,0,2.32,.0001),(start,.08,2.32,1),(start+8,.18,2.7,.7),(start+12,.24,2.9,.0001),(120,.24,2.9,.0001)]:
            bub.location=(r*cos(a),y,.52+r*sin(a));bub.scale=(size,)*3
            bub.keyframe_insert('location',frame=frame);bub.keyframe_insert('scale',frame=frame)

# Surface ocean: real animated Blender Ocean modifier, multi-scale ripples,
# crest foam and a floating-vessel presentation. This is not the VR water shader.
sc=bpy.data.scenes['07_OCEAN_MENU_LOOK'];bpy.context.window.scene=sc;sc.frame_end=144
COL=next(c for c in sc.collection.children if 'STAGING' in c.name)
for o in list(sc.objects):
    if o.name=='Ocean look development mesh':bpy.data.objects.remove(o,do_unlink=True)
water=material('V03 | ocean water and foam',(.015,.047,.055),.02,.13)
ns=water.node_tree.nodes;ls=water.node_tree.links;bs=ns['Principled BSDF']
bs.inputs['Transmission Weight'].default_value=.72;bs.inputs['IOR'].default_value=1.333
bs.inputs['Coat Weight'].default_value=.12
coord=ns.new('ShaderNodeTexCoord');no=ns.new('ShaderNodeTexNoise');no.inputs['Scale'].default_value=7.5;no.inputs['Detail'].default_value=5;no.inputs['Roughness'].default_value=.68
ls.new(coord.outputs['Object'],no.inputs['Vector'])
bump=ns.new('ShaderNodeBump');bump.inputs['Strength'].default_value=.21;bump.inputs['Distance'].default_value=.025
ls.new(no.outputs['Fac'],bump.inputs['Height']);ls.new(bump.outputs['Normal'],bs.inputs['Normal'])
foam=ns.new('ShaderNodeAttribute');foam.attribute_name='wave_foam'
ramp=ns.new('ShaderNodeValToRGB');ramp.color_ramp.elements[0].position=.28;ramp.color_ramp.elements[1].position=.72
ls.new(foam.outputs['Fac'],ramp.inputs[0])
mix=ns.new('ShaderNodeMixRGB');mix.inputs[1].default_value=(.012,.034,.04,1);mix.inputs[2].default_value=(.48,.56,.54,1)
ls.new(ramp.outputs[0],mix.inputs[0]);ls.new(mix.outputs[0],bs.inputs['Base Color'])
foamrough=ns.new('ShaderNodeMapRange');foamrough.inputs['To Min'].default_value=.10;foamrough.inputs['To Max'].default_value=.55
ls.new(ramp.outputs[0],foamrough.inputs['Value']);ls.new(foamrough.outputs['Result'],bs.inputs['Roughness'])
o=mesh('V03 animated ocean surface',[(-1,-1,0),(1,-1,0),(1,1,0),(-1,1,0)],[(0,1,2,3)],water)
o.location.z=.30
oc=o.modifiers.new('Animated spectral ocean | review only','OCEAN')
oc.geometry_mode='GENERATE';oc.resolution=8;oc.viewport_resolution=6
oc.spatial_size=65;oc.repeat_x=3;oc.repeat_y=3;oc.wave_scale=1.35
oc.wind_velocity=24;oc.choppiness=1.15;oc.wave_scale_min=.015;oc.wave_alignment=.15
oc.wave_direction=.55;oc.damping=.50;oc.use_foam=True;oc.foam_layer_name='wave_foam';oc.foam_coverage=.10
for frame,value in [(1,1),(144,7)]:oc.time=value;oc.keyframe_insert('time',frame=frame)
for fc in curves(o.animation_data.action):
    for k in fc.keyframe_points:k.interpolation='LINEAR'
o['usage']='Blender-only animated ocean look development. Unity needs dedicated real-time shader and performance validation.'
far=mesh('V03 distant ocean to horizon',[(-2500,-2500,-.28),(2500,-2500,-.28),(2500,2500,-.28),(-2500,2500,-.28)],[(0,1,2,3)],water)
sc.camera.data.clip_end=10000
# Soft atmospheric extinction hides the boundary of the detailed wave patch.
mist=bpy.data.materials.new('V03 | sea horizon mist');mist.use_nodes=True
mn=mist.node_tree.nodes;mn.clear();out=mn.new('ShaderNodeOutputMaterial');vol=mn.new('ShaderNodeVolumePrincipled')
vol.inputs['Density'].default_value=.0014;vol.inputs['Color'].default_value=(.43,.51,.55,1)
mist.node_tree.links.new(vol.outputs['Volume'],out.inputs['Volume'])
box('V03 marine atmosphere',(0,0,45),(3000,3000,90),mist,0)
# Floating animation belongs only to the menu presentation collection.
floatRoot=empty('V03 menu vessel float rig',(0,0,0))
for obj in list(sc.objects):
    if obj.type=='EMPTY' and obj.instance_collection in [ship,gun]:parent_keep(obj,floatRoot)
sc.frame_set(1);ev=o.evaluated_get(bpy.context.evaluated_depsgraph_get())
candidates=[v.index for v in ev.data.vertices if abs(v.co.x)<3.5 and -5.5<v.co.y<3.5]
sample_indices=[]
for x,y in [(0,-4),(0,2),(-2,-1),(2,-1)]:
    sample_indices.append(sorted(candidates,key=lambda i:(ev.data.vertices[i].co.x-x)**2+(ev.data.vertices[i].co.y-y)**2)[:9])
for frame in list(range(1,145,6))+[144]:
    sc.frame_set(frame);ev=o.evaluated_get(bpy.context.evaluated_depsgraph_get())
    zz=[sum(ev.data.vertices[i].co.z for i in indices)/len(indices) for indices in sample_indices]
    floatRoot.location.z=sum(zz)/4
    floatRoot.rotation_euler=(max(-.065,min(.065,math.atan((zz[1]-zz[0])/6))),max(-.065,min(.065,-math.atan((zz[3]-zz[2])/4))),0)
    floatRoot.keyframe_insert('location',frame=frame);floatRoot.keyframe_insert('rotation_euler',frame=frame)
named_action(floatRoot,'Menu_Vessel_Gentle_Float')
sc.camera.location=(13,13,5.2);sc.camera.rotation_euler=(Vector((0,-1.5,.7))-sc.camera.location).to_track_quat('-Z','Y').to_euler();sc.camera.data.lens=48
wn=sc.world.node_tree.nodes;wl=sc.world.node_tree.links;bg=wn['Background']
bg.inputs['Strength'].default_value=.30
sky=wn.new('ShaderNodeTexSky');sky.sky_type='MULTIPLE_SCATTERING';sky.sun_elevation=.16;sky.sun_rotation=2.2
sky.air_density=2;sky.ozone_density=1;sky.sun_size=.04;sky.sun_intensity=.6
tc=wn.new('ShaderNodeTexCoord');noise=wn.new('ShaderNodeTexNoise');noise.inputs['Scale'].default_value=6.5
noise.inputs['Detail'].default_value=5;noise.inputs['Roughness'].default_value=.72
wl.new(tc.outputs['Normal'],noise.inputs['Vector'])
cr=wn.new('ShaderNodeValToRGB');cr.color_ramp.elements[0].position=.32;cr.color_ramp.elements[0].color=(.11,.15,.19,1)
cr.color_ramp.elements[1].position=.68;cr.color_ramp.elements[1].color=(.42,.49,.53,1)
wl.new(noise.outputs['Fac'],cr.inputs[0]);cm=wn.new('ShaderNodeMixRGB');cm.blend_type='MULTIPLY';cm.inputs[0].default_value=.85
wl.new(sky.outputs[0],cm.inputs[1]);wl.new(cr.outputs[0],cm.inputs[2]);wl.new(cm.outputs[0],bg.inputs[0])
for obj in sc.objects:
    if obj.type=='LIGHT' and 'Evening reflection' in obj.name:obj.data.color=(.57,.67,.70);obj.data.energy=4500

# Tiny drifting suspended matter gives the underwater view depth without
# obscuring the combat field. An authored Blender reference, not game particles.
random.seed(122)
particlemat=material('V03 | suspended silt',(.13,.23,.23),0,.73)
for name,count in [('02_COCKPIT',120),('06_THE_DEPTHS',240)]:
    sc=bpy.data.scenes[name];COL=next(c for c in sc.collection.children if 'STAGING' in c.name)
    vs=[];fs=[]
    for i in range(count):
        x=random.uniform(-11,11);y=random.uniform(4,32);z=random.uniform(-1,10);r=random.uniform(.006,.022);q=len(vs)
        vs += [(x-r,y,z),(x+r,y,z),(x,y-r,z+r),(x,y+r,z-r)]
        fs += [(q,q+1,q+2),(q,q+3,q+1),(q,q+2,q+3),(q+1,q+3,q+2)]
    particles=mesh('V03 drifting underwater silt '+name,vs,fs,particlemat)
    for frame,pos in [(1,(0,0,0)),(144,(.28,-.65,.20))]:particles.location=pos;particles.keyframe_insert('location',frame=frame)
    sc.frame_end=144

# Keep the environment frame readable; the former camera was behind a piling.
sc=bpy.data.scenes['06_THE_DEPTHS']
for o in sc.objects:
    if o.name.startswith('Ruined station piling'):o.location.x=12 if o.location.x>0 else -12;o.location.y=16
    if o.name.startswith('Fallen truss'):o.location=(-10,14,2.8)
sc.camera.location=(11,10,6);sc.camera.rotation_euler=(Vector((0,5,1.6))-sc.camera.location).to_track_quat('-Z','Y').to_euler()

for sc in bpy.data.scenes:
    sc.frame_set(1);sc.unit_settings.system='METRIC'
    if sc.camera:sc.render.filepath=str(RENDERS/(sc.name+'.png'))
library.frame_set(1)
bpy.context.window.scene=library
for obj in list(library.objects):
    if obj.type!='MESH' or len(obj.data.uv_layers) or obj.name.startswith('PREVIEW_ONLY'):continue
    bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(island_margin=.025)
    bpy.ops.object.mode_set(mode='OBJECT');obj.select_set(False)
prefs=bpy.context.preferences.addons['cycles'].preferences;prefs.compute_device_type='OPTIX';prefs.get_devices()
for d in prefs.devices:d.use=d.type=='OPTIX'
bpy.context.window.scene=bpy.data.scenes['01_SUBMERSIBLE']
guide=ROOT/'Docs/Art_Block_v03.md'
if guide.exists():bpy.data.texts.new('V03 - Art block review guide').write(guide.read_text(encoding='utf-8'))
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_perspective='CAMERA';area.spaces.active.shading.type='MATERIAL'
            area.spaces.active.overlay.show_overlays=False;area.spaces.active.region_3d.view_camera_zoom=-5
library['README']='V03 art-block review. Combat vessel, biological fish, animated ocean and gun motion. Awaiting user approval. No Unity art integration, headset or platform tests. Surface water and weapon VFX are Blender previews.'
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'DeepSignal_ArtReview_v03.blend'),compress=True)
print('V03 SAVED',flush=True)
if '--no-render' not in sys.argv:
    for name in ['01_SUBMERSIBLE','02_COCKPIT','03_RAMMER','04_HUNTER','06_THE_DEPTHS','07_OCEAN_MENU_LOOK',
                 '09_TURRET_DETAIL','10_HULL_REAR','11_COMBAT_PROFILE','12_COMBAT_TOP','13_RAMMER_CLOSEUP','14_HUNTER_CLOSEUP','15_WEAPON_MOTION']:
        print('V03 RENDER '+name,flush=True)
        if name=='07_OCEAN_MENU_LOOK':bpy.data.scenes[name].frame_set(49)
        bpy.ops.render.render(write_still=True,scene=name)

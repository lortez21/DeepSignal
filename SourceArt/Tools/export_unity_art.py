"""Stage 3: reproducible Unity FBX / baked texture exports from approved v03.
Does not save over the authored .blend. Run in background Blender.
"""
import bpy, math, json, sys, re
from pathlib import Path
from mathutils import Matrix, Vector

ROOT=Path(__file__).resolve().parents[2]
SOURCE=ROOT/'SourceArt/Blender/DeepSignal_ArtReview_v03.blend'
DEST=ROOT/'Unity/DeepSignal/Assets/DeepSignal/Art'
for f in ['Models','Textures','Data']: (DEST/f).mkdir(parents=True,exist_ok=True)
SETS=[('Vessel','01_SUBMERSIBLE_DS07',2048),('Turret','02_TURRET_SINGLE',1024),
      ('Rammer','03_RAMMER',2048),('Hunter','04_HUNTER',2048)]
SETS += [('Rock%02d'%i,'05_ROCK_%02d'%i,512) for i in range(1,7)]
SETS += [('StationSupport','06_STATION_SUPPORT',1024),('StationTruss','07_STATION_TRUSS',512),
         ('StationPipe','08_STATION_PIPE',512),('StationBulkhead','09_STATION_BULKHEAD',1024),
         ('StationArch','10_STATION_ARCH',1024),('StationWreck','11_STATION_WRECK',512),
         ('SafeDock','12_SAFE_DOCK',1024),('TrainingTarget','13_TRAINING_TARGET',512),
         ('SeabedDecor','14_SEABED_DECOR',512)]
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
if args: SETS=[s for s in SETS if s[0] in args]

def select(obs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs: o.hide_set(False);o.select_set(True)
    bpy.context.view_layer.objects.active=obs[0]

def material_info(m):
    p=next((n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None)
    if not p:return None
    return {'name':m.name,'color':list(p.inputs['Base Color'].default_value),
      'metallic':p.inputs['Metallic'].default_value,'smoothness':1-p.inputs['Roughness'].default_value,
      'emission':list(p.inputs['Emission Color'].default_value),
      'emissionStrength':p.inputs['Emission Strength'].default_value,
      'glass':p.inputs['Transmission Weight'].default_value>.5 or any(n.type=='BSDF_TRANSPARENT' for n in m.node_tree.nodes)}

def export_asset(name,collection,res):
    print('BEGIN',name,flush=True)
    bpy.ops.wm.open_mainfile(filepath=str(SOURCE))
    sourcecol=bpy.data.collections[collection]
    scene=bpy.data.scenes.new('GAME_EXPORT')
    scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
    scene.render.fps=24
    bpy.context.window.scene=scene
    for o in list(sourcecol.objects):
        if o.name.startswith('PREVIEW_ONLY'):continue
        scene.collection.objects.link(o)
    scene.frame_set(1)
    # Collection instances (the dock's reused arches) need their own baked UVs too.
    # Realize them before joining/baking; otherwise FBX silently exports unprocessed duplicates.
    for depth in range(8):
        instances=[o for o in scene.objects if o.instance_type=='COLLECTION' and o.instance_collection]
        if not instances:break
        select(instances)
        bpy.ops.object.duplicates_make_real(use_base_parent=True,use_hierarchy=True)
        for o in instances:
            o.instance_type='NONE';o.instance_collection=None
    else:raise RuntimeError('Nested collection instances exceed export limit')
    objects=list(scene.objects)
    rig=next((o for o in objects if o.type=='ARMATURE'),None)
    if rig:rig.data.pose_position='REST'
    # Revert demonstration poses; retain hierarchy for independent game aiming.
    if name=='Turret':
        for o in objects:
            if o.type=='EMPTY':
                o.animation_data_clear()
                if o.name in ('Yaw_PIVOT','Pitch_PIVOT'):o.rotation_euler=(0,0,0)
                if o.name=='Recoil_SLIDER':o.location=(0,.5,.01)
    for o in list(objects):
        if o.type in ('FONT','CURVE'):
            select([o]);bpy.ops.object.convert(target='MESH')
        if o.type!='MESH':continue
        o.data=o.data.copy()
        select([o])
        for mod in list(o.modifiers):
            if mod.type!='ARMATURE':
                try:bpy.ops.object.modifier_apply(modifier=mod.name)
                except RuntimeError as e: print('MODIFIER',o.name,mod.name,str(e),flush=True)
        # Keep fine features and teeth; reduce the dense subdivided body only.
        if 'continuous organic body' in o.name:
            mod=o.modifiers.new('Game body reduction','DECIMATE');mod.ratio=.36
            bpy.ops.object.modifier_apply(modifier=mod.name)
        if name=='SeabedDecor' and len(o.data.vertices)>100:
            mod=o.modifiers.new('Distant foliage reduction','DECIMATE');mod.ratio=.3
            bpy.ops.object.modifier_apply(modifier=mod.name)
    # Merge static parts sharing a moving parent. Transparent glass stays separate.
    groups={}
    for o in list(scene.objects):
        if o.type!='MESH':continue
        glass=any(m and 'optical glass' in m.name for m in o.data.materials)
        key=(o.parent.name if o.parent else 'STATIC',glass)
        groups.setdefault(key,[]).append(o)
    meshes=[]
    for (parent,isglass),parts in groups.items():
        select(parts)
        bpy.ops.object.join();o=bpy.context.object
        o.name=name+'_'+('Glass' if isglass else re.sub('[^a-zA-Z0-9_]','_',parent))
        # Use an identity object transform for stable object-space source textures.
        # This is safe for the merged skinned meshes (bone groups remain intact).
        if rig:
            mw=o.matrix_world.copy();o.data.transform(mw);o.matrix_world=Matrix.Identity(4)
        # Fix the triangulation in Blender so Unity does not discard complex n-gon faces.
        triangulate=o.modifiers.new('Game triangles','TRIANGULATE')
        bpy.ops.object.modifier_apply(modifier=triangulate.name)
        meshes.append(o)
    opaque=[o for o in meshes if not o.name.endswith('_Glass')]
    for o in meshes:
        if not o.data.uv_layers:o.data.uv_layers.new(name='GameUV')
    select(opaque)
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(68),island_margin=.008,area_weight=.2)
    bpy.ops.object.mode_set(mode='OBJECT')
    mats=list({m.name:m for o in meshes for m in o.data.materials if m}.values())
    metadata=[material_info(m) for m in mats];metadata=[m for m in metadata if m]
    scene.render.engine='CYCLES';scene.cycles.samples=8
    prefs=bpy.context.preferences.addons['cycles'].preferences
    prefs.compute_device_type='OPTIX';prefs.get_devices()
    for d in prefs.devices:d.use=d.type=='OPTIX'
    scene.cycles.device='GPU'
    scene.render.bake.margin=8;scene.render.bake.use_clear=False
    scene.render.bake.use_selected_to_active=False
    bake_mats=list({m.name:m for o in opaque for m in o.data.materials if m}.values())
    nodes=[]
    for m in bake_mats:
        n=m.node_tree.nodes.new('ShaderNodeTexImage');n.name='GAME_BAKE_TARGET'
        m.node_tree.nodes.active=n;nodes.append(n)
    # Bake the actual procedural Base Color as emission, without lighting baked in.
    base=bpy.data.images.new(name+'_BaseColor',width=res,height=res,alpha=False)
    base.generated_color=(.035,.045,.05,1);base.colorspace_settings.name='sRGB'
    base.filepath_raw=str(DEST/'Textures'/(name+'_BaseColor.png'));base.file_format='PNG'
    links_to_restore=[];emissions=[]
    for m,n in zip(bake_mats,nodes):
        n.image=base
        nt=m.node_tree;p=next(x for x in nt.nodes if x.type=='BSDF_PRINCIPLED')
        out=next(x for x in nt.nodes if x.type=='OUTPUT_MATERIAL' and x.is_active_output)
        src=out.inputs['Surface'].links[0].from_socket if out.inputs['Surface'].is_linked else None
        em=nt.nodes.new('ShaderNodeEmission');em.inputs['Strength'].default_value=1
        if p.inputs['Base Color'].is_linked:nt.links.new(p.inputs['Base Color'].links[0].from_socket,em.inputs['Color'])
        else:em.inputs['Color'].default_value=p.inputs['Base Color'].default_value
        nt.links.new(em.outputs[0],out.inputs['Surface'])
        links_to_restore.append((nt,src,out));emissions.append((nt,em))
    select(opaque);bpy.ops.object.bake(type='EMIT');base.save()
    for nt,src,out in links_to_restore:
        if src:nt.links.new(src,out.inputs['Surface'])
    for nt,em in emissions:nt.nodes.remove(em)
    normal=bpy.data.images.new(name+'_Normal',width=res,height=res,alpha=False)
    normal.generated_color=(.5,.5,1,1);normal.colorspace_settings.name='Non-Color'
    normal.filepath_raw=str(DEST/'Textures'/(name+'_Normal.png'));normal.file_format='PNG'
    for n in nodes:n.image=normal
    select(opaque);bpy.ops.object.bake(type='NORMAL');normal.save()
    for m,n in zip(bake_mats,nodes):m.node_tree.nodes.remove(n)
    scene.frame_start=1;scene.frame_end=200
    if rig:
        rig.data.pose_position='POSE'
        # Export one take per existing NLA strip, not every action in the file.
        rig.animation_data.action=None
    elif name=='Turret':
        scene.frame_end=120
        for obj,act in [('Yaw_PIVOT','Turret_Aim_YawPreview'),('Pitch_PIVOT','Turret_Aim_PitchPreview'),('Recoil_SLIDER','Turret_Recoil_FirePreview')]:
            o=bpy.data.objects[obj];o.animation_data_create();o.animation_data.action=bpy.data.actions[act]
    else:scene.frame_end=49
    scene.frame_set(1)
    allobs=[o for o in scene.objects if o.type in ('MESH','EMPTY','ARMATURE')]
    select(allobs)
    bpy.ops.export_scene.fbx(filepath=str(DEST/'Models'/(name+'.fbx')),
      use_selection=True,object_types={'MESH','EMPTY','ARMATURE'},
      axis_forward='-Z',axis_up='Y',global_scale=1,apply_unit_scale=True,
      apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=False,
      mesh_smooth_type='OFF',use_tspace=True,add_leaf_bones=False,
      armature_nodetype='NULL',use_armature_deform_only=True,
      bake_anim=bool(rig or name in ('Turret','Vessel')),
      bake_anim_use_nla_strips=bool(rig),bake_anim_use_all_actions=False,
      bake_anim_simplify_factor=0,bake_anim_step=1,
      path_mode='STRIP',embed_textures=False)
    # Rest-pose export statistics do not depend on an attack preview frame.
    if rig:rig.data.pose_position='REST'
    scene.frame_set(1)
    corners=[o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box]
    bounds=[[min(v[i] for v in corners) for i in range(3)],[max(v[i] for v in corners) for i in range(3)]]
    triangles=0
    for o in meshes:o.data.calc_loop_triangles();triangles+=len(o.data.loop_triangles)
    data={'name':name,'collection':collection,'source':'DeepSignal_ArtReview_v03.blend',
      'resolution':res,'materials':metadata,'meshes':len(meshes),'triangles':triangles,
      'sourceBounds':bounds,'bones':len(rig.data.bones) if rig else 0,
      'clips':['Swim','Telegraph','Attack','Hit','Defeat'] if rig else [],
      'note':'Baked Base Color + tangent normal. No offline water, review lighting or game logic exported.'}
    (DEST/'Data'/(name+'.json')).write_text(json.dumps(data,indent=2),encoding='utf-8')
    print('DONE',name,'triangles',triangles,'meshes',len(meshes),flush=True)

for entry in SETS:export_asset(*entry)
print('EXPORT COMPLETE',flush=True)

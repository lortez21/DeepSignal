"""V03 biological creature redesign, animated ocean and weapon preview.
Authored Blender geometry; preserves both earlier .blend review checkpoints.
Not an imported game asset or a Unity/VR validation.
"""
import bpy, bmesh, ast, math, json, random, sys
from pathlib import Path
from mathutils import Vector
from math import sin,cos,pi
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'SourceArt/Blender';RENDERS=ROOT/'Captures/ArtReview_v03'
RENDERS.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(OUT/'DeepSignal_ArtReview_v02.blend'))
library=bpy.data.scenes['00_ASSET_LIBRARY'];bpy.context.window.scene=library
COL=None;ASSETS={};MATS={}
source=ast.parse((ROOT/'SourceArt/Tools/build_art_review.py').read_text(encoding='utf-8'))
names={'put','material','smooth','bevel','box','ellipsoid','rod','tube','mesh','ring','text',
       'parent_keep','empty','instance','setup_scene','camera','light','studio'}
exec(compile(ast.Module(body=[n for n in source.body if isinstance(n,ast.FunctionDef) and n.name in names],type_ignores=[]),'art_helpers','exec'))
random.seed(314)

# Remove the top of the lower hull only inside the cockpit: the former deck
# crossed the instrument panel. The outer keel and side chines remain intact.
o=bpy.data.objects['V02 continuous armored lower hull']
bm=bmesh.new();bm.from_mesh(o.data)
remove=[f for f in bm.faces if all(v.co.z>.6 for v in f.verts) and -.1 < f.normal.z and -4<f.calc_center_median().y<2.3]
bmesh.ops.delete(bm,geom=remove,context='FACES');bm.to_mesh(o.data);bm.free()

def organic_material(name,colors,scale=5,wet=.37,skin=True):
    m=material(name,colors[1],0,wet)
    ns=m.node_tree.nodes;ls=m.node_tree.links;bs=ns.get('Principled BSDF')
    bs.inputs['Subsurface Weight'].default_value=.075 if skin else .13
    bs.inputs['Subsurface Radius'].default_value=(.6,.25,.12)
    bs.inputs['Coat Weight'].default_value=.09 if skin else .06
    bs.inputs['Coat Roughness'].default_value=.30
    tex=ns.new('ShaderNodeTexCoord');noise=ns.new('ShaderNodeTexNoise')
    noise.inputs['Scale'].default_value=scale;noise.inputs['Detail'].default_value=4
    noise.inputs['Roughness'].default_value=.72;ls.new(tex.outputs['Object'],noise.inputs['Vector'])
    ramp=ns.new('ShaderNodeValToRGB')
    ramp.color_ramp.elements[0].position=.22;ramp.color_ramp.elements[0].color=(*colors[0],1)
    ramp.color_ramp.elements[1].position=.78;ramp.color_ramp.elements[1].color=(*colors[2],1)
    el=ramp.color_ramp.elements.new(.49);el.color=(*colors[1],1)
    ls.new(noise.outputs['Fac'],ramp.inputs[0])
    # Countershading varies with the original body coordinates, not the camera.
    sep=ns.new('ShaderNodeSeparateXYZ');ls.new(tex.outputs['Object'],sep.inputs[0])
    belly=ns.new('ShaderNodeMapRange');belly.inputs['From Min'].default_value=-.45
    belly.inputs['From Max'].default_value=.30;belly.inputs['To Min'].default_value=.48
    belly.inputs['To Max'].default_value=0;ls.new(sep.outputs['Z'],belly.inputs['Value'])
    mix=ns.new('ShaderNodeMixRGB');mix.blend_type='MIX';mix.inputs[2].default_value=(.20,.17,.105,1)
    ls.new(belly.outputs['Result'],mix.inputs[0]);ls.new(ramp.outputs['Color'],mix.inputs[1]);ls.new(mix.outputs[0],bs.inputs['Base Color'])
    coarse=ns.new('ShaderNodeTexNoise');coarse.inputs['Scale'].default_value=22
    coarse.inputs['Detail'].default_value=5;ls.new(tex.outputs['Object'],coarse.inputs['Vector'])
    pores=ns.new('ShaderNodeTexVoronoi');pores.inputs['Scale'].default_value=115
    pores.feature='DISTANCE_TO_EDGE';ls.new(tex.outputs['Object'],pores.inputs['Vector'])
    b1=ns.new('ShaderNodeBump');b1.inputs['Strength'].default_value=.19;b1.inputs['Distance'].default_value=.004
    ls.new(coarse.outputs['Fac'],b1.inputs['Height'])
    b2=ns.new('ShaderNodeBump');b2.inputs['Strength'].default_value=.24;b2.inputs['Distance'].default_value=.0025
    ls.new(pores.outputs['Distance'],b2.inputs['Height']);ls.new(b1.outputs['Normal'],b2.inputs['Normal']);ls.new(b2.outputs[0],bs.inputs['Normal'])
    return m

skinR=organic_material('V03 | grouper mottled living skin',[(.025,.030,.018),(.095,.105,.059),(.24,.20,.105)],5.7)
skinH=organic_material('V03 | moray dappled living skin',[(.018,.027,.030),(.06,.085,.075),(.18,.20,.13)],7.8)
finR=organic_material('V03 | rammer fin tissue',[(.045,.039,.022),(.15,.135,.075),(.26,.23,.13)],9,.36,False)
finH=organic_material('V03 | hunter fin tissue',[(.018,.036,.033),(.075,.10,.065),(.15,.19,.11)],11,.32,False)
mouthmat=organic_material('V03 | vascular oral tissue',[(.026,.008,.007),(.12,.035,.023),(.25,.08,.051)],13,.30,False)
# Mouth should not inherit the general skin's light belly tint.
for n in mouthmat.node_tree.nodes:
    if n.type=='MIX_RGB':n.inputs[2].default_value=(.10,.025,.018,1)
crease=material('V03 | gill recess',(.018,.020,.011),0,.42)
toothmat=organic_material('V03 | translucent irregular dentin',[(.24,.19,.10),(.46,.40,.25),(.69,.62,.42)],8,.25,False)
eyeBase=material('V03 | wet dark eye',(.006,.010,.008),0,.21)
iris=material('V03 | amber iris',(.30,.20,.055),.05,.18,texture=True)
pupil=material('V03 | black pupil',(.0015,.002,.0015),0,.08)
all_new=[]

def interp(profiles,y):
    y=max(profiles[0][0],min(profiles[-1][0],y))
    i=next((i for i in range(len(profiles)-1) if profiles[i+1][0]>=y),len(profiles)-2)
    t=(y-profiles[i][0])/(profiles[i+1][0]-profiles[i][0]);a=profiles[max(i-1,0)];b=profiles[i];c=profiles[i+1];d=profiles[min(i+2,len(profiles)-1)]
    vals=[]
    for j in range(1,4):
        q=.5*(2*b[j]+(-a[j]+c[j])*t+(2*a[j]-5*b[j]+4*c[j]-d[j])*t*t+(-a[j]+3*b[j]-3*c[j]+d[j])*t*t*t)
        vals.append(max(.006,q) if j<3 else q)
    return vals

def skin_point(profiles,y,t,side=1):
    w,h,z=interp(profiles,y)
    return Vector((side*w*cos(t),shape_y(profiles,y,t),z+h*sin(t)))

def shape_y(profiles,y,t):
    end=profiles[-1][0];wgt=max(0,min(1,(y-(end-2.1))/2.1));wgt=wgt*wgt*(3-2*wgt)
    cut=.80 if end<1.65 else 1.02
    return y+wgt*(-cut*abs(cos(t))**1.65+.09*sin(t))

def body_mesh(kind,profiles,mat):
    vs=[];fs=[];rings=108;segments=80
    for i in range(rings):
        y=profiles[0][0]+(profiles[-1][0]-profiles[0][0])*i/(rings-1)
        w,h,zc=interp(profiles,y)
        for j in range(segments):
            t=j*2*pi/segments
            rough=.006*sin(y*18+t*9)*sin(y*7-t*15)+.004*cos(y*23+t*21)
            fac=1+rough
            # Neck folds and a slight uneven forehead make the skin continuous.
            fold=.004*sin((y-.05)*40)*math.exp(-((y-.12)/.24)**2)*abs(cos(t))**6
            x=(w+fold)*cos(t)*fac;z=zc+h*sin(t)*fac
            yy=shape_y(profiles,y,t)
            vs.append((x,yy,z))
    for i in range(rings-1):
        for j in range(segments):fs.append((i*segments+j,i*segments+(j+1)%segments,(i+1)*segments+(j+1)%segments,(i+1)*segments+j))
    fs.append(tuple(reversed(range(segments))))
    o=mesh(kind+' continuous organic body',vs,[tuple(reversed(f)) for f in fs],mat,1)
    return o

def fin_fan(name,root,edgepoints,mat,bone=None):
    ps=[Vector(p) for p in edgepoints];root=Vector(root);border=[]
    for i in range(len(ps)-1):
        a=ps[max(0,i-1)];b=ps[i];c=ps[i+1];d=ps[min(len(ps)-1,i+2)]
        for k in range(7):
            t=k/7;border.append(.5*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t))
    border.append(ps[-1]);vs=[];fs=[];N=len(border);K=10
    for k in range(K):
        r=.025+.975*k/(K-1)
        for j,p in enumerate(border):
            q=root.lerp(p,r);q.x+=.009*sin(j*2.5)*sin(pi*r)
            vs.append(q)
    for k in range(K-1):
        for j in range(N-1):a=k*N+j;fs.append((a,a+1,a+N+1,a+N))
    o=mesh(name,vs,fs,mat)
    sol=o.modifiers.new('Living membrane thickness','SOLIDIFY');sol.thickness=.009
    if bone:o['rig_bone']=bone;o['fin_root']=tuple(root)
    for j in range(1,N-1,3):
        end=border[j]
        ray=tube(name+' organic fin ray',[root,root.lerp(end,.4),root.lerp(end,.75),end],.006,mat,6,radii=[.009,.006,.003,.0008])
        if bone:ray['rig_bone']=bone;ray['fin_root']=tuple(root)
    return o

def organic_creature(kind):
    global COL
    ram=kind=='Rammer';COL=bpy.data.collections['03_RAMMER' if ram else '04_HUNTER']
    rig=bpy.data.objects[kind+'_RIG']
    # Keep the rig/actions as a starting point, replace every old visible part.
    for o in list(COL.objects):
        if o!=rig:bpy.data.objects.remove(o,do_unlink=True)
    rig.animation_data.action=None
    for t in rig.animation_data.nla_tracks:t.mute=True
    for p in rig.pose.bones:p.rotation_euler=(0,0,0);p.location=(0,0,0)
    if not ram:
        bpy.context.view_layer.objects.active=rig;rig.select_set(True);bpy.ops.object.mode_set(mode='EDIT')
        for name,head,tail,parent in [('tail.03',(0,-3.2,0),(0,-3.8,0),'tail.02'),('tail.04',(0,-3.8,0),(0,-4.35,0),'tail.03')]:
            b=rig.data.edit_bones.new(name);b.head=head;b.tail=tail;b.parent=rig.data.edit_bones[parent]
        bpy.ops.object.mode_set(mode='OBJECT');rig.select_set(False)
    bpy.context.view_layer.update()
    if ram:
        profiles=[(-2.80,.025,.065,.02),(-2.40,.10,.16,.01),(-1.9,.23,.32,0),
          (-1.2,.46,.49,.04),(-.4,.66,.63,.065),(.22,.75,.66,.075),
          (.72,.70,.59,.09),(1.15,.60,.47,.075),(1.58,.49,.30,-.075)]
    else:
        profiles=[(-4.30,.009,.05,.01),(-3.8,.055,.13,.01),(-3.05,.11,.21,.02),
          (-2.1,.19,.29,.03),(-1.1,.29,.33,.025),(-.15,.39,.38,.025),
          (.60,.40,.38,.03),(1.10,.34,.31,.0),(1.72,.29,.235,-.065)]
    skin=skinR if ram else skinH;fm=finR if ram else finH
    body=body_mesh(kind,profiles,skin)
    end,w,h,zc=profiles[-1]
    # Mouth wall is connected visually to the opening, folds back into the throat.
    vs=[];fs=[];N=80
    for k,(offset,scale) in enumerate([(0,1),(.018,.975),(-.07,.90),(-.24,.72),(-.45,.42),(-.65,.08)]):
        for j in range(N):
            a=j*2*pi/N
            rib=1+.018*sin(a*14+k*.4)
            yy=(end-.78)+(shape_y(profiles,end,a)-(end-.78))*scale
            vs.append((w*scale*cos(a)*rib,yy-.015*k,zc+h*scale*sin(a)*rib))
    for k in range(5):
        for j in range(N):q=k*N+j;fs.append((q,k*N+(j+1)%N,(k+1)*N+(j+1)%N,q+N))
    fs.append(tuple(5*N+j for j in range(N)))
    throat=mesh(kind+' deeply recessed mouth lining',vs,fs,mouthmat,1)
    # A thin organic lip follows the actual opening rather than a circular tube.
    for upper in [True,False]:
        pts=[]
        for j in range(33):
            a=(.02 if upper else pi+.02)+(pi-.04)*j/32
            pts.append((w*1.006*cos(a),shape_y(profiles,end,a)+.006,zc+h*1.005*sin(a)))
        lip=tube(kind+' upper lip' if upper else kind+' lower lip',pts,.007 if ram else .005,skin,8)
        lip['mouth_skin']=True
    # Unequal curved teeth, with roots in gum tissue and tips pointing inward.
    for upper,count in [(True,11 if ram else 14),(False,10 if ram else 13)]:
        for j in range(count):
            a=.12+(pi-.24)*(j+.30*random.random())/(count-1)
            if not upper:a+=pi
            x=w*.91*cos(a);z=zc+h*.86*sin(a);y=shape_y(profiles,end,a)-.015
            sign=-1 if upper else 1
            length=(.12 if ram else .17)*(1+random.uniform(-.43,.45))
            if j%5==2:length*=1.35
            fang=tube(kind+' irregular curved tooth',[(x,y,z),(x*.97,y+.018,z+sign*length*.37),
                (x*.90,y-.015,z+sign*length*.76),(x*.82,y-.072,z+sign*length)],.014 if ram else .010,
                toothmat,8,radii=[.022 if ram else .013,.014 if ram else .009,.007,.0007])
            fang['jaw_blend']=0.0 if upper else max(0,min(1,(y-.60)/.75))*max(0,min(1,(-z+.03)/.22))
            gum=ellipsoid(kind+' fleshy tooth root',(x,y-.008,z),(.027 if ram else .019,.032,.021),mouthmat,16,8)
            gum['jaw_blend']=fang['jaw_blend']
    # Buried eyes with small wet irises; no stalks, glowing bolts or metal brows.
    ey=1.03 if ram else 1.08;ea=.56 if ram else .44
    for side in [-1,1]:
        p=skin_point(profiles,ey,ea,side);normal=Vector((side*.78,.60,.16)).normalized()
        radius=.092 if ram else .064
        ball=ellipsoid(kind+' embedded eyeball',p-normal*(radius*.68),(radius,radius,radius*.91),eyeBase,32,20);ball['rig_bone']='head'
        center=p+normal*(radius*.14)
        e=ellipsoid(kind+' natural iris',center,(radius*.65,radius*.15,radius*.65),iris,32,16)
        e.rotation_euler.z=-side*.91;e['rig_bone']='head'
        e=ellipsoid(kind+' dark round pupil',center+normal*.012,(radius*.29,radius*.10,radius*.36),pupil,24,12)
        e.rotation_euler.z=-side*.91;e['rig_bone']='head'
        # Upper eyelid emerges from the skin along the orbit and stays thin.
        tangent=Vector((normal.y,-normal.x,0));up=Vector((0,0,1));pts=[]
        for j in range(19):
            a=.1+(pi-.2)*j/18;pts.append(p-normal*.015+radius*.79*(cos(a)*tangent+sin(a)*up))
        tube(kind+' fleshy eyelid',pts,.008 if ram else .006,skin,8)['rig_bone']='head'
        pN=skin_point(profiles,1.30,.90,side)
        nostril=ellipsoid(kind+' olfactory pore',pN,(.025,.045,.012),crease,16,10)
        nostril.rotation_euler.y=side*.5;nostril['rig_bone']='head'
        # A single crescent opercular fold, flush with the body surface.
        pts=[]
        for j in range(23):
            a=-.78+1.85*j/22;y=.18+.16*cos(a*1.4)
            p=skin_point(profiles,y,a,side);p.x+=side*.005;pts.append(p)
        vv=[];ff=[]
        for p in pts:vv += [p+Vector((side*.001,-.006,0)),p+Vector((side*.001,.006,0))]
        for j in range(len(pts)-1):q=j*2;ff.append((q,q+1,q+3,q+2))
        fold=mesh(kind+' recessed gill slit',vv,ff,crease)
        # Pectoral fins attach below the gill cover and fan backward.
        if ram:
            fin_fan(kind+' pectoral fin',(side*.66,.12,-.17),[
              (side*.82,-.08,-.24),(side*1.30,-.53,-.39),(side*1.20,-1.02,-.43),
              (side*.88,-1.22,-.33),(side*.67,-.73,-.20)],fm,'fin.L' if side<0 else 'fin.R')
        else:
            fin_fan(kind+' small pectoral fin',(side*.35,.21,-.11),[
              (side*.46,.02,-.14),(side*.71,-.32,-.29),(side*.59,-.62,-.26),
              (side*.36,-.54,-.15)],fm,'fin.L' if side<0 else 'fin.R')
    # Dorsal and anal folds use ray-supported tissue instead of separate plates.
    ystart=.40 if ram else .62;yend=-2.48 if ram else -4.12
    count=54;vs=[];fs=[]
    for i in range(count):
        t=i/(count-1);y=ystart+(yend-ystart)*t;w0,h0,z0=interp(profiles,y)
        height=(.40 if ram else .23)*(sin(pi*t)**.65)*(1+.08*sin(t*36))
        for k in range(5):
            r=k/4;vs.append((.008*sin(t*23)*r,y-.08*r,z0+h0-.015+height*r))
    for i in range(count-1):
        for k in range(4):q=i*5+k;fs.append((q,q+1,q+6,q+5))
    d=mesh(kind+' continuous dorsal membrane',vs,fs,fm)
    so=d.modifiers.new('Thin dorsal tissue','SOLIDIFY');so.thickness=.009
    for i in range(2,count-2,3):
        points=[Vector(vs[i*5+k]) for k in range(5)]
        tube(kind+' dorsal fin ray',points,.006,skin,6,radii=[.009,.008,.005,.003,.0006])
    if ram:
        fin_fan(kind+' vertical forked caudal fin',(0,-2.47,.02),[
            (0,-2.64,.20),(0,-3.16,.64),(0,-3.43,.67),(0,-3.30,.19),
            (0,-3.12,.00),(0,-3.30,-.19),(0,-3.43,-.64),(0,-3.13,-.62),
            (0,-2.65,-.17)],fm,'tail.02')
        fin_fan(kind+' anal fin',(0,-1.45,-.39),[(0,-1.65,-.47),(0,-2.05,-.72),
            (0,-2.37,-.46),(0,-2.18,-.23)],fm,'tail.01')
    else:
        # Moray-like continuous lower ribbon, with a narrow tail, never wing-like.
        vs=[];fs=[]
        for i in range(52):
            t=i/51;y=-.55-3.63*t;w0,h0,z0=interp(profiles,y)
            hh=.20*sin(pi*t)**.7
            for k in range(5):r=k/4;vs.append((.007*sin(t*20)*r,y-.05*r,z0-h0+.01-hh*r))
        for i in range(51):
            for k in range(4):q=i*5+k;fs.append((q,q+5,q+6,q+1))
        a=mesh(kind+' long anal fin',vs,fs,fm);so=a.modifiers.new('Thin anal tissue','SOLIDIFY');so.thickness=.007
        for i in range(2,50,4):tube(kind+' anal fin ray',[vs[i*5+k] for k in range(5)],.004,skin,6,radii=[.006,.005,.003,.002,.0005])
    # Apply only geometry modifiers before smooth rig binding.
    objects=[o for o in COL.objects if o.type=='MESH']
    centers={'head':.95,'spine':-.30,'tail.01':-1.50,'tail.02':-2.8}
    if not ram:centers.update({'tail.03':-3.55,'tail.04':-4.18})
    for o in objects:
        bpy.context.view_layer.objects.active=o;o.select_set(True)
        for mod in list(o.modifiers):
            if mod.type in {'SUBSURF','SOLIDIFY','BEVEL'}:bpy.ops.object.modifier_apply(modifier=mod.name)
        for bone in rig.data.bones:o.vertex_groups.new(name=bone.name)
        fixed=o.get('rig_bone')
        for v in o.data.vertices:
            p=o.matrix_world@v.co
            if 'jaw_blend' in o:
                jaw=o['jaw_blend'];ws={'head':1-jaw,'jaw':jaw}
            elif fixed and fixed.startswith('fin.'):
                blend=max(0,min(1,(p-Vector(o['fin_root'])).length/.40))
                ws={n:math.exp(-((p.y-c)/.62)**2) for n,c in centers.items()};total=sum(ws.values())
                ws={n:w/max(total,1e-12)*(1-blend) for n,w in ws.items()};ws[fixed]=blend
            elif fixed:ws={fixed:1}
            else:
                ws={n:math.exp(-((p.y-c)/.62)**2) for n,c in centers.items()}
                total=sum(ws.values());ws={n:w/max(total,1e-12) for n,w in ws.items()}
                if p.y>.45:ws={'head':1}
                if o in [body,throat] or o.get('mouth_skin'):
                    jaw=max(0,min(1,(p.y-.60)/.75))*max(0,min(1,(-p.z+.03)/.22))
                    ws={n:w*(1-jaw) for n,w in ws.items()};ws['jaw']=jaw
            for n,w in ws.items():
                if w>.00001:o.vertex_groups[n].add([v.index],w,'REPLACE')
        mod=o.modifiers.new('Organic swimming deformation','ARMATURE');mod.object=rig;parent_keep(o,rig)
        bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
        bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=math.radians(65),island_margin=.02)
        bpy.ops.object.mode_set(mode='OBJECT');o.select_set(False)
        all_new.append(o)
    # Extra eel tail joints and subtle breathing use the same five semantic clips.
    for clip,length in [('Swim',48),('Telegraph',30),('Attack',18),('Hit',14),('Defeat',48)]:
        rig.animation_data.action=bpy.data.actions[kind+'_'+clip]
        for frame in list(range(1,length+1,3))+[length]:
            t=(frame-1)/(length-1);phase=t*2*pi
            if clip=='Swim':
                p=rig.pose.bones['jaw'];p.rotation_euler.x=.018*sin(phase);p.keyframe_insert('rotation_euler',index=0,frame=frame)
            if clip=='Defeat':
                p=rig.pose.bones['root'];p.rotation_euler=(0,0,1.25*t)
                p.keyframe_insert('rotation_euler',frame=frame)
            if not ram:
                for n,amp,delay in [('tail.03',.33,1.8),('tail.04',.39,2.4)]:
                    p=rig.pose.bones[n];p.rotation_mode='XYZ'
                    value=amp*sin(phase-delay)
                    if clip=='Hit' or clip=='Defeat':value*=1-t
                    p.rotation_euler=(0,0,value);p.keyframe_insert('rotation_euler',frame=frame)
    rig.animation_data.action=None
    for t in rig.animation_data.nla_tracks:t.mute=False
    COL['appearance']='V03 biological fish anatomy: continuous skin, recessed mouth, irregular curved dentition, soft gill cover and ray-supported fins. No armor plates or luminous stripes.'
    COL['animation_clips']='Swim / Telegraph / Attack / Hit / Defeat, inherited clips rebound to new geometry, final deformation still visually reviewed.'
    return COL

rammer=organic_creature('Rammer');hunter=organic_creature('Hunter')

def position_camera(name,loc,target,lens):
    sc=bpy.data.scenes[name];o=sc.camera;o.location=loc
    o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();o.data.lens=lens
    sc.render.resolution_x=1680;sc.render.resolution_y=1050
    return sc
position_camera('03_RAMMER',(4.8,6.9,2.15),(0,-.55,0),52)
position_camera('04_HUNTER',(5.0,7.1,2.30),(0,-1.1,0),52)
for name in ['03_RAMMER','04_HUNTER']:
    sc=bpy.data.scenes[name]
    for o in sc.objects:
        if o.type=='LIGHT':
            if 'Warm fill' in o.name:o.data.color=(.69,.79,.78);o.data.energy=700
            if 'Cool rim' in o.name:o.data.color=(.32,.52,.58);o.data.energy=950
    sc.frame_set(1)
for name,col in [('13_RAMMER_CLOSEUP',rammer),('14_HUNTER_CLOSEUP',hunter)]:
    sc=setup_scene(name);instance(col,'Organic face specimen');studio(sc,18)
    camera(sc,(2.5,4.8,1.3),(0,.8,.05),70)
    sc.render.resolution_x=1440;sc.render.resolution_y=1000
prefs=bpy.context.preferences.addons['cycles'].preferences;prefs.compute_device_type='OPTIX';prefs.get_devices()
for d in prefs.devices:d.use=d.type=='OPTIX'
for sc in bpy.data.scenes:
    sc.frame_set(1)
    if sc.camera:sc.render.filepath=str(RENDERS/(sc.name+'.png'))
bpy.context.window.scene=bpy.data.scenes['03_RAMMER']
if '--creature-preview' in sys.argv:
    bpy.ops.wm.save_as_mainfile(filepath=str(Path('C:/Users/lugov/Documents/Codex/2026-10-22/new-chat/work/creatures-preview.blend')),compress=True)
    for name in ['03_RAMMER','04_HUNTER','13_RAMMER_CLOSEUP','14_HUNTER_CLOSEUP','02_COCKPIT']:
        print('ORGANIC PREVIEW '+name,flush=True);bpy.ops.render.render(write_still=True,scene=name)
    sys.exit(0)
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'DeepSignal_OrganicBase_v03.blend'),compress=True)

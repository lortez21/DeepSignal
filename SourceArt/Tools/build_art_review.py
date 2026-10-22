"""Deep Signal original art review, authored with Blender 5.2 bpy.
Creates a new file in background mode; never edits an open user document.
Units: metres. Forward +Y, up +Z. Review lighting is not Unity lighting.
"""
import bpy, math, random, json, sys
from pathlib import Path
from mathutils import Vector
from math import sin, cos, pi

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / 'SourceArt'
OUT = ART / 'Blender'
RENDERS = ROOT / 'Captures' / 'ArtReview_v01'
for p in (OUT, RENDERS, ART/'Exports', ART/'Textures'):
    p.mkdir(parents=True, exist_ok=True)
random.seed(21)
bpy.ops.wm.read_factory_settings(use_empty=True)
library = bpy.context.scene
library.name = '00_ASSET_LIBRARY'
COL = None
ASSETS = {}
MATS = {}

def collection(name):
    global COL
    COL = bpy.data.collections.new(name)
    library.collection.children.link(COL)
    ASSETS[name] = COL
    return COL

def put(obj, name, mat=None):
    obj.name = name
    for c in list(obj.users_collection): c.objects.unlink(obj)
    COL.objects.link(obj)
    if mat and hasattr(obj.data, 'materials'): obj.data.materials.append(mat)
    return obj

def material(name, color, metal=0, rough=.45, emission=0, texture=False):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*color, 1)
    m.use_nodes = True
    n=m.node_tree.nodes; l=m.node_tree.links; bs=n.get('Principled BSDF')
    bs.inputs['Base Color'].default_value=(*color,1)
    bs.inputs['Metallic'].default_value=metal
    bs.inputs['Roughness'].default_value=rough
    if emission:
        bs.inputs['Emission Color'].default_value=(*color,1)
        bs.inputs['Emission Strength'].default_value=emission
    if texture:
        noise=n.new('ShaderNodeTexNoise'); noise.inputs['Scale'].default_value=18
        noise.inputs['Detail'].default_value=3; noise.inputs['Roughness'].default_value=.7
        ramp=n.new('ShaderNodeValToRGB')
        ramp.color_ramp.elements[0].position=.16
        ramp.color_ramp.elements[0].color=tuple(v*.79 for v in color)+(1,)
        ramp.color_ramp.elements[1].position=.82
        ramp.color_ramp.elements[1].color=tuple(min(1,v*1.09) for v in color)+(1,)
        l.new(noise.outputs['Fac'],ramp.inputs[0]); l.new(ramp.outputs['Color'],bs.inputs['Base Color'])
        fine=n.new('ShaderNodeTexNoise'); fine.inputs['Scale'].default_value=150
        bump=n.new('ShaderNodeBump'); bump.inputs['Strength'].default_value=.12
        bump.inputs['Distance'].default_value=.017 if metal<.2 else .003
        l.new(fine.outputs['Fac'],bump.inputs['Height']); l.new(bump.outputs['Normal'],bs.inputs['Normal'])
    MATS[name]=m
    return m

steel=material('Hull | midnight petrol',(.042,.11,.135),.7,.32,texture=True)
ivory=material('Armor | ceramic grey',(.42,.48,.46),.5,.38,texture=True)
edge=material('Machined titanium',(.19,.24,.26),.85,.26)
black=material('Recess | carbon',(.009,.016,.02),.15,.49)
rubber=material('Seat | neoprene',(.018,.027,.031),.05,.64,texture=True)
orange=material('Safety | ochre',(.73,.22,.035),.5,.4,texture=True)
cyan=material('Light | ice',(.055,.7,.9),.15,.24,4)
amber=material('Light | warning',(.9,.19,.025),.1,.3,3)
white=material('Light | warm white',(.72,.85,.81),0,.22,5)
ink=material('Lettering',(.57,.69,.65),.2,.5)
glass=material('Canopy | optical glass',(.16,.33,.36),0,.07)
glassbs=glass.node_tree.nodes['Principled BSDF']
glassbs.inputs['Transmission Weight'].default_value=0
glassbs.inputs['IOR'].default_value=1.45
transparent=glass.node_tree.nodes.new('ShaderNodeBsdfTransparent')
transparent.inputs[0].default_value=(.98,.995,1,1)
glassmix=glass.node_tree.nodes.new('ShaderNodeMixShader');glassmix.inputs[0].default_value=.055
glass.node_tree.links.new(transparent.outputs[0],glassmix.inputs[1])
glass.node_tree.links.new(glassbs.outputs[0],glassmix.inputs[2])
glass.node_tree.links.new(glassmix.outputs[0],glass.node_tree.nodes['Material Output'].inputs['Surface'])
rockmat=material('Basalt | seabed',(.075,.105,.12),.05,.89,texture=True)
rust=material('Station | corroded iron',(.20,.105,.055),.65,.68,texture=True)
skin=material('Rammer | abyssal skin',(.042,.07,.078),.05,.36,texture=True)
shell=material('Rammer | chitin armor',(.082,.095,.072),.12,.43,texture=True)
flesh=material('Mouth | deep tissue',(.10,.018,.032),0,.36,texture=True)
teeth=material('Ivory | teeth',(.48,.40,.27),.1,.3)
hskin=material('Hunter | blue black skin',(.025,.072,.095),.1,.29,texture=True)
membrane=material('Hunter | fin membrane',(.045,.18,.22),.1,.4,texture=True)
bio=material('Hunter | bioluminescence',(.015,.48,.56),0,.28,2.5)
bioamber=material('Rammer | bioluminescence',(.7,.17,.032),0,.32,2)

def smooth(obj):
    if obj.type=='MESH':
        for p in obj.data.polygons: p.use_smooth=True
    return obj

def bevel(obj, width=.03, segments=3):
    b=obj.modifiers.new('Manufactured edge radius','BEVEL'); b.width=width; b.segments=segments
    b.limit_method='ANGLE'
    n=obj.modifiers.new('Weighted corner normals','WEIGHTED_NORMAL'); n.keep_sharp=True
    return obj

def box(name, loc, size, mat, radius=.025, rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o=put(bpy.context.object,name,mat); o.dimensions=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if rot: o.rotation_euler=rot
    if radius:
        bevel(o,min(radius,min(size)*.4));smooth(o)
    return o

def ellipsoid(name,loc,size,mat,segments=32,rings=16):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments,ring_count=rings,location=loc)
    o=put(bpy.context.object,name,mat); o.scale=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    return smooth(o)

def rod(name,a,b,r,mat,r2=None,vertices=16):
    d=Vector(b)-Vector(a)
    bpy.ops.mesh.primitive_cone_add(vertices=vertices,radius1=r,radius2=r if r2 is None else r2,depth=d.length,location=(Vector(a)+Vector(b))/2)
    o=put(bpy.context.object,name,mat); o.rotation_euler=d.to_track_quat('Z','Y').to_euler()
    return smooth(o)

def tube(name, pts, radius, mat, sides=10, closed=False, radii=None):
    pts=[Vector(p) for p in pts]
    if 2<len(pts)<12 and not closed:
        original=pts; pts=[]; rr=[]
        for i in range(len(original)-1):
            p0=original[max(0,i-1)];p1=original[i];p2=original[i+1];p3=original[min(len(original)-1,i+2)]
            for k in range(6):
                t=k/6
                pts.append(.5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t*t*t))
                if radii:rr.append(radii[i]*(1-t)+radii[i+1]*t)
        pts.append(original[-1])
        if radii:rr.append(radii[-1]);radii=rr
    vs=[]; fs=[]; N=len(pts); previous_v=None
    for i,p in enumerate(pts):
        t=(pts[(i+1)%N]-pts[(i-1)%N]) if closed else pts[min(N-1,i+1)]-pts[max(0,i-1)]
        t.normalize()
        ref=previous_v if previous_v is not None else Vector((0,1,0) if abs(t.y)<.85 else (0,0,1))
        v=ref-t*ref.dot(t)
        if v.length<.001:
            ref=Vector((1,0,0) if abs(t.x)<.85 else (0,1,0));v=ref-t*ref.dot(t)
        v.normalize(); w=t.cross(v).normalized();previous_v=v.copy()
        r=radius if radii is None else radii[i]
        for j in range(sides): vs.append(p+r*(cos(j*2*pi/sides)*v+sin(j*2*pi/sides)*w))
    for i in range(N if closed else N-1):
        for j in range(sides): fs.append((i*sides+j,i*sides+(j+1)%sides,((i+1)%N)*sides+(j+1)%sides,((i+1)%N)*sides+j))
    if not closed:
        fs += [tuple(reversed(range(sides))),tuple((N-1)*sides+j for j in range(sides))]
    return mesh(name,vs,fs,mat)

def mesh(name,vs,fs,mat,subdiv=0):
    me=bpy.data.meshes.new(name); me.from_pydata(vs,[],fs); me.update()
    o=bpy.data.objects.new(name,me); COL.objects.link(o); me.materials.append(mat); smooth(o)
    if subdiv:
        s=o.modifiers.new('Silhouette smoothing','SUBSURF'); s.levels=subdiv; s.render_levels=subdiv
    return o

def ring(name,center,rx,rz,mat,r=.035,n=64):
    x,y,z=center
    return tube(name,[(x+rx*cos(t*2*pi/n),y,z+rz*sin(t*2*pi/n)) for t in range(n)],r,mat,12,True)

def loft(name,profiles,mat,n=40,subdiv=1,cap_end=True):
    vs=[]; fs=[]
    for y,rx,rz,zc in profiles:
        for j in range(n):
            t=2*pi*j/n; vs.append((rx*cos(t),y,zc+rz*sin(t)))
    for i in range(len(profiles)-1):
        for j in range(n): fs.append((i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j))
    fs+=[tuple(reversed(range(n)))]
    if cap_end:fs+=[tuple((len(profiles)-1)*n+j for j in range(n))]
    return mesh(name,vs,[tuple(reversed(f)) for f in fs],mat,subdiv)

def text(name,body,loc,size,mat,rot=(pi/2,0,0),align='CENTER'):
    cu=bpy.data.curves.new(name,'FONT'); cu.body=body; cu.align_x=align; cu.size=size; cu.extrude=.0007
    o=bpy.data.objects.new(name,cu); COL.objects.link(o); cu.materials.append(mat); o.location=loc; o.rotation_euler=rot
    return o

def parent_keep(o,parent):
    bpy.context.view_layer.update()
    m=o.matrix_world.copy(); o.parent=parent; o.matrix_world=m

def empty(name,loc):
    o=bpy.data.objects.new(name,None); COL.objects.link(o); o.location=loc; return o

def bolts_y(x,y,z,rx,rz,n=8):
    for i in range(n):
        a=i*2*pi/n
        rod('Socket bolt',(x+rx*cos(a),y,z+rz*sin(a)),(x+rx*cos(a),y+.025,z+rz*sin(a)),.022,edge,vertices=6)

def panel_label(body,loc,size=.08,mat=ink):
    return text('Stencil '+body,body,loc,size,mat,(-pi/2,pi,0))

ship=collection('01_SUBMERSIBLE_DS07')
loft('Pressure hull', [(-3.35,.06,.08,1.04),(-3.1,.68,.67,1.04),(-2.65,1.22,1.03,1.09),(-1.6,1.42,1.2,1.1),(-.4,1.44,1.23,1.1),(.15,1.41,1.2,1.1),(.3,1.39,1.17,1.1)],steel,48,cap_end=False)
# Panoramic canopy, no structural pillar through the forward combat sector.
for j in range(1):
    start=-pi*.05; end=pi*1.05
    vs=[]; fs=[]
    for i in range(13):
        a=i/12*pi/2
        for k in range(49):
            t=start+(end-start)*k/48
            vs.append((1.43*cos(a)*cos(t),.3+2.12*sin(a),1.1+1.16*cos(a)*sin(t)))
    for i in range(12):
        for k in range(48):
            q=i*49+k; fs.append((q,q+1,q+50,q+49))
    o=mesh('Forward canopy sector %d'%j,vs,[tuple(reversed(f)) for f in fs],glass)
    s=o.modifiers.new('Laminated glass thickness','SOLIDIFY'); s.thickness=.014
ring('Canopy seal',(0,.28,1.1),1.46,1.20,black,.075)
ring('Canopy titanium rim',(0,.32,1.1),1.47,1.22,edge,.042)
for t in [-pi*.05,pi*1.05]:
    pts=[(1.46*cos(a)*cos(t),.3+2.14*sin(a),1.1+1.19*cos(a)*sin(t)) for a in [i*pi/2/24 for i in range(25)]]
    tube('Canopy structural spar',pts,.048,steel,12)
    tube('Seal gasket',[(x*1.014,y,z+.016) for x,y,z in pts],.013,black,8)
loft('Lower bow armor',[(.25,1.4,.24,.1),(1,1.29,.27,.12),(1.8,.88,.2,.18),(2.4,.08,.06,.25)],ivory,40)
for side in [-1,1]:
    x=side*1.48
    ellipsoid('Ballast nacelle',(x,-1.1,.08),(.40,2.1,.39),ivory)
    for yy in [-2.35,-.9,.3]:
        rr=.4*math.sqrt(1-((yy+1.1)/2.1)**2)+.013
        ring('Ballast reinforcement',(x,yy,.08),rr,rr,edge,.025,40)
    box('Hull lower skid',(side*1.12,-.35,-.48),(.15,4.7,.14),edge,.05)
    for yy in [-2,-.2,1.5]: rod('Skid mount',(side*1.12,yy,-.41),(side*1.22,yy,.05),.055,steel)
    # Large side intake and ribs.
    box('Cooling grille backing',(side*1.43,-1.8,1.1),(.1,1.25,.65),black)
    for i in range(9): box('Cooling fin',(side*1.49,-2.34+i*.135,1.1),(.055,.04,.57),edge,.012)
    for yy in [-2.5,-.55]:
        rx,rz=(1.26,1.08) if yy==-2.5 else (1.44,1.2)
        pts=[(side*rx*cos(a),yy,1.1+rz*sin(a)) for a in [i*pi/2/20 for i in range(21)]]
        tube('Hull armor seam',pts,.025,edge)
    rod('Thruster casing',(side*.8,-3.28,.6),(side*.8,-2.63,.6),.43,edge,vertices=48)
    rod('Thruster dark cavity',(side*.8,-3.31,.6),(side*.8,-3.35,.6),.34,black,vertices=48)
    ring('Thruster nozzle lip',(side*.8,-3.35,.6),.37,.37,steel,.035)
    ring('Thruster status ring',(side*.8,-3.37,.6),.29,.29,cyan,.012)
    for t in range(5):
        a=t*2*pi/5
        rod('Propeller blade',(side*.8,-3.38,.6),(side*.8+.27*cos(a),-3.40,.6+.27*sin(a)),.038,edge,r2=.07)
    rod('Spotlight housing',(side*1.2,1.3,.47),(side*1.2,1.62,.47),.16,steel,vertices=32)
    rod('Spotlight lens',(side*1.2,1.63,.47),(side*1.2,1.65,.47),.126,white,vertices=32)
    ring('Lens protective ring',(side*1.2,1.665,.47),.145,.145,edge,.014)
    tube('External hydraulic cable',[(side*1.5,-1,.5),(side*1.7,-.4,.5),(side*1.7,.4,.7),(side*1.8,.85,.7)],.025,black)
    box('High visibility side panel',(side*1.58,-.35,.24),(.06,.85,.22),orange)
box('Dorsal service panel',(0,-1.9,2.25),(.95,1.25,.12),ivory,.08)
for yy in [-2.35,-1.5]:
    for xx in [-.38,.38]: rod('Hatch screw',(xx,yy,2.3),(xx,yy,2.34),.025,edge,vertices=6)
rod('Sensor mast',(0,-2.15,2.3),(0,-2.15,2.83),.06,edge)
ellipsoid('Sonar receiver',(0,-2.15,2.84),(.23,.36,.13),steel)
box('Antenna status light',(0,-1.94,2.85),(.12,.05,.045),cyan)
text('External hull designation','DS—07',(1.45,-1.05,1.53),.16,ink,(pi/2,0,pi/2))

# Interior: fixed-size cockpit, seat and stepped dashboard beneath view.
box('Cabin floor',(0,-.25,.05),(2.62,3.4,.13),black,.06)
for x in [-.9,-.45,0,.45,.9]: box('Floor grip strip',(x,-.5,.13),(.025,2.3,.013),edge,.004)
for side in [-1,1]:
    box('Side console',(side*1.0,.1,.58),(.48,1.25,.72),steel,.10)
    box('Console inset',(side*1.0,.0,.96),(.40,1.05,.055),black,.025)
    for yy in [-.35,-.12,.11,.34]:
        box('Status bar',(side*.99,yy,.994),(.23,.035,.01),cyan if yy<.1 else amber,.005)
    rod('Grab rail',(side*.8,-.8,.9),(side*.8,.45,.9),.025,edge)
    for yy in [-.75,.4]: rod('Grab rail support',(side*.8,yy,.9),(side*.94,yy,.73),.025,edge)
    tube('Internal power conduit',[(side*1.17,-1.7,.42),(side*1.18,-1,.46),(side*1.18,-.5,.65)],.022,orange)
    box('Interior striplight',(side*1.15,-.2,1.55),(.025,.60,.035),cyan,.006)
box('Pilot seat base',(0,-1.0,.49),(.69,.75,.27),edge,.07)
box('Pilot seat cushion',(0,-.95,.67),(.73,.72,.16),rubber,.07)
box('Pilot seat back',(0,-1.3,1.13),(.74,.19,.90),rubber,.08,rot=(-.12,0,0))
box('Pilot headrest',(0,-1.35,1.72),(.43,.18,.29),rubber,.07)
for x in [-.29,.29]: box('Seat side bolster',(x,-1.24,1.15),(.13,.27,.87),black,.05)
for x in [-.16,.16]: box('Harness webbing',(x,-1.185,1.12),(.065,.025,.64),orange,.008,rot=(-.12,0,0))
box('Harness buckle',(0,-.96,.79),(.17,.09,.11),edge,.02)
box('Dashboard',(0,.93,.65),(1.67,.56,.22),steel,.08,rot=(.18,0,0))
for x in [-.53,0,.53]:
    box('Instrument bezel',(x,.78,.79),(.43,.035,.21),edge,.025,rot=(.35,0,0))
    box('Instrument dark glass',(x,.754,.792),(.37,.012,.15),black,.012,rot=(.35,0,0))
    for z in range(3): box('Instrument signal',(x,.742,.752+z*.034),(.23-.045*z,.01,.008),cyan,.002)
text('Cockpit identity','D E E P   S I G N A L',(0,.64,.91),.071,ink,(pi/2,0,0))
for x in [-.73,.73]:
    for z in [.65,.74]: rod('Dashboard switch',(x,.62,z),(x,.58,z),.019,orange,vertices=12)
for yy in [-2.4,-1.8]: box('Interior overhead',(0,yy,2.12),(.7,.12,.035),white,.01)
ship['asset_notes']='Exterior and seated interior. Forward +Y, metres. Guns are separate collections. Preview glass and procedural shading need URP recreation.'

def make_gun():
    collection('02_TURRET_SINGLE')
    base=empty('Turret_ROOT',(0,0,0))
    rod('Fixed mounting stem',(0,0,-.3),(0,0,.0),.12,edge,vertices=32)
    rod('Azimuth ring',(0,0,-.04),(0,0,.10),.30,steel,vertices=48)
    yaw=empty('Yaw_PIVOT',(0,0,.07)); parent_keep(yaw,base)
    before=set(COL.objects)
    box('Azimuth housing',(0,0,.22),(.60,.58,.31),ivory,.08)
    for s in [-1,1]:
        rod('Elevation trunnion',(s*.29,0,.38),(s*.39,0,.38),.145,edge,vertices=32)
        rod('Axis cap',(s*.40,0,.38),(s*.42,0,.38),.09,orange,vertices=24)
    for o in set(COL.objects)-before: parent_keep(o,yaw)
    pitch=empty('Pitch_PIVOT',(0,0,.38)); parent_keep(pitch,yaw)
    before=set(COL.objects)
    box('Receiver',(0,.10,.39),(.42,.90,.36),steel,.065)
    box('Upper armor',(0,.1,.59),(.44,.66,.08),ivory,.025)
    for s in [-1,1]: box('Receiver accent',(s*.22,.1,.43),(.03,.38,.055),orange,.008)
    recoil=empty('Recoil_SLIDER',(0,.35,.40)); parent_keep(recoil,pitch)
    for o in set(COL.objects)-before:
        if o!=recoil: parent_keep(o,pitch)
    before=set(COL.objects)
    rod('Pressure barrel',(0,.40,.40),(0,1.43,.40),.105,edge,vertices=32)
    for yy in [.52,.67,.82,.97,1.12]:
        ring('Barrel cooling ring',(0,yy,.4),.14,.14,steel,.035,32)
    rod('Muzzle shroud',(0,1.29,.4),(0,1.55,.4),.18,ivory,vertices=40)
    rod('Muzzle black aperture',(0,1.553,.4),(0,1.56,.4),.125,black,vertices=40)
    ring('Muzzle emitter',(0,1.57,.4),.075,.075,cyan,.016,32)
    ring('Muzzle metal rim',(0,1.565,.4),.152,.152,edge,.015,32)
    for o in set(COL.objects)-before: parent_keep(o,recoil)
    for o in COL.objects:
        if o!=base and o.parent is None: parent_keep(o,base)
    COL['pivot_notes']='Yaw_PIVOT rotates Z; Pitch_PIVOT rotates X; Recoil_SLIDER moves local Y. Unity conversion applies on FBX export.'
    return COL
gun=make_gun()

def instance(col,name,loc=(0,0,0),rot=None,scale=1):
    o=bpy.data.objects.new(name,None); o.instance_type='COLLECTION'; o.instance_collection=col
    COL.objects.link(o); o.location=loc; o.scale=(scale,)*3
    if rot:o.rotation_euler=rot
    return o

def fin(name,outline,mat,thickness=.018):
    # Curved membrane, smoothly sampled perimeter and gently bowed inner rings.
    ps=[Vector(p) for p in outline];n=len(ps);border=[]
    for i in range(n):
        p0,p1,p2,p3=ps[(i-1)%n],ps[i],ps[(i+1)%n],ps[(i+2)%n]
        for k in range(5):
            t=k/5;border.append(.5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t*t*t))
    center=sum(ps,Vector())/n;vs=[center];fs=[];N=len(border)
    for r in [.32,.65,1.0]:
        for p in border:
            v=center.lerp(p,r);v.z+=.075*sin(pi*r);vs.append(v)
    for j in range(N):fs.append((0,1+j,1+(j+1)%N))
    for k in range(2):
        a=1+k*N;b=a+N
        for j in range(N):fs.append((a+j,b+j,b+(j+1)%N,a+(j+1)%N))
    o=mesh(name,vs,fs,mat,1)
    s=o.modifiers.new('Membrane thickness','SOLIDIFY'); s.thickness=thickness
    b=o.modifiers.new('Soft fin edge','BEVEL'); b.width=.012; b.segments=2
    return o

def create_creature(kind):
    ram=kind=='Rammer'; collection('03_RAMMER' if ram else '04_HUNTER')
    bodymat=skin if ram else hskin; glow=bioamber if ram else bio
    if ram:
        profiles=[(-2.6,.035,.06,.05),(-2.15,.12,.14,.02),(-1.65,.25,.29,0),(-1.1,.56,.50,.02),(-.4,.81,.65,.06),(.35,.88,.69,.07),(.95,.73,.56,.02),(1.35,.53,.41,-.02),(1.49,.4,.33,-.03)]
    else:
        profiles=[(-3.4,.015,.025,.05),(-2.8,.065,.07,.03),(-2.2,.13,.13,.02),(-1.5,.24,.24,0),(-.8,.46,.36,.04),(0,.54,.40,.02),(.65,.43,.32,-.02),(1.25,.30,.21,-.06),(1.55,.06,.09,-.08)]
    body=loft(kind+' body',profiles,bodymat,48,2)
    # Open mouth is a dark cup surrounded by a sculpted lip; jaw is independently rigged.
    my=1.49 if ram else 1.35; mw=.41 if ram else .23; mh=.30 if ram else .16
    mouth=ellipsoid('Mouth cavity',(0,my,-.09),(mw,.10,mh),flesh)
    ring('Upper lip',(0,my+.06,-.09),mw,mh,bodymat,.055 if ram else .03)
    jaw=ellipsoid('Lower jaw',(0,my-.15,-mh-.06),(mw*.99,.38 if ram else .24,.12),bodymat)
    jaw['rig_bone']='jaw'
    for i in range(9 if ram else 7):
        a=.18+(pi-.36)*i/(8 if ram else 6)
        x=mw*.87*cos(a); z=-.09+mh*.83*sin(a)
        o=rod('Upper fang',(x,my+.14,z),(x*.91,my+.20,z-(.15 if ram else .10)),.031 if ram else .018,teeth,r2=.001)
        o['rig_bone']='head'
    for i in range(8 if ram else 6):
        a=pi+.22+(pi-.44)*i/(7 if ram else 5)
        x=mw*.85*cos(a); z=-.09+mh*.85*sin(a)
        o=rod('Lower fang',(x,my+.13,z),(x*.92,my+.18,z+.10),.024 if ram else .015,teeth,r2=.001)
        o['rig_bone']='jaw'
    for side in [-1,1]:
        ex=side*(.59 if ram else .25); ey=1.14 if ram else 1.03; ez=.28 if ram else .13
        ellipsoid('Eye socket',(ex,ey,ez),(.11,.15,.078) if ram else (.085,.12,.055),black)['rig_bone']='head'
        ellipsoid('Luminous eye',(ex*1.05,ey+.10,ez+.035),(.038,.055,.028) if ram else (.027,.040,.021),glow)['rig_bone']='head'
        for i in range(4):
            yy=.45-i*.23; xx=side*((.80 if ram else .48)-i*.018)
            pts=[(xx,yy,.25),(xx*1.025,yy-.03,.04),(xx*.91,yy-.05,-.20)]
            tube('Gill slit',pts,.025 if ram else .016,black)
            tube('Gill luminous rim',[(x*1.014,y+.025,z) for x,y,z in pts],.011,glow)
        if ram:
            # Strong pectoral paddles with ridged, curled outer edge.
            outline=[(side*.62,-.1,.0),(side*1.12,-.30,-.08),(side*1.55,-.95,-.20),(side*1.35,-1.42,-.24),(side*.77,-.92,-.10)]
            fin('Pectoral paddle',outline,shell,.055)['rig_bone']='fin.L' if side<0 else 'fin.R'
            tube('Paddle leading edge',outline[:3],.07,shell,radii=[.10,.07,.015])['rig_bone']='fin.L' if side<0 else 'fin.R'
            # Curved armored brow and forward tusk.
            tube('Brow ridge',[(side*.48,1.27,.40),(side*.69,.99,.52),(side*.81,.52,.50)],.060,shell)['rig_bone']='head'
            tube('Curved ram tusk',[(side*.63,.8,.30),(side*.76,1.17,.30),(side*.72,1.65,.21),(side*.52,1.93,.05)],.1,teeth,radii=[.12,.11,.055,.002])['rig_bone']='head'
            for i in range(4):
                yy=.15-i*.39
                ellipsoid('Flank armor scute',(side*.57,yy,.38),(.28,.32,.15),shell,24,12)
        else:
            outline=[(side*.34,.45,.04),(side*.95,.10,.03),(side*1.85,-.94,-.12),(side*1.31,-1.36,-.13),(side*.54,-1.05,-.06),(side*.30,-.5,0)]
            f=fin('Swept hunting fin',outline,membrane,.025); f['rig_bone']='fin.L' if side<0 else 'fin.R'
            for i in range(5):
                t=i/4; end=(side*(.90+.9*t),-.30-.64*t,-.10)
                tube('Fin ray',[(side*.37,.12-i*.13,.05),end],.012,bio if i==4 else hskin)['rig_bone']=f['rig_bone']
            tube('Luminous flank',[(side*.43,.5,.20),(side*.50,0,.22),(side*.42,-.7,.19),(side*.20,-1.5,.13),(side*.07,-2.6,.06)],.014,glow)
            tube('Sensory whisker',[(side*.22,1.25,-.16),(side*.38,1.6,-.23),(side*.55,1.78,-.27)],.018,hskin,radii=[.022,.012,.002])['rig_bone']='head'
    if ram:
        for i in range(6):
            yy=.75-i*.43; z=.63-.055*max(0,i-1)
            sc=ellipsoid('Dorsal armored plate',(0,yy,z),(.47-.045*i,.40,.08),shell,24,12)
            tube('Dorsal spine',[(0,yy,z),(0,yy-.12,z+.28),(0,yy-.33,z+.32)],.06,teeth,radii=[.09,.055,.001])
        fin('Tail caudal fin',[(0,-2.0,.12),(0,-2.60,.73),(0,-2.49,.08),(0,-2.76,-.65),(0,-2.06,-.12)],shell,.05)['rig_bone']='tail.02'
    else:
        fin('Dorsal sail',[(0,.15,.36),(0,-.6,.93),(0,-1.50,.41),(0,-2.03,.15)],membrane,.02)
        tube('Dorsal luminous edge',[(0,.15,.37),(0,-.6,.94),(0,-1.50,.42),(0,-2.03,.16)],.013,glow)
        fin('Tail ribbon',[(0,-2.45,.05),(.40,-3.12,.03),(0,-3.62,.02),(-.4,-3.12,.03)],membrane,.02)['rig_bone']='tail.02'
    # Deformation rig, including distinct fin/jaw controls and five reusable clips.
    objects=list(COL.objects)
    arm=bpy.data.armatures.new(kind+'_Skeleton'); rig=bpy.data.objects.new(kind+'_RIG',arm); COL.objects.link(rig)
    bpy.context.view_layer.objects.active=rig; rig.select_set(True); bpy.ops.object.mode_set(mode='EDIT')
    bone_specs=[('root',(0,0,-.6),(0,0,-.2),None),('spine',(0,.45,0),(0,-1.0,0),'root'),('head',(0,.45,0),(0,1.4,0),'spine'),('tail.01',(0,-1,0),(0,-2,0),'spine'),('tail.02',(0,-2,0),(0,-3.2,0),'tail.01'),('jaw',(0,.85,-.25),(0,1.5,-.25),'head'),('fin.L',(-.36,-.1,0),(-1.5,-.9,0),'spine'),('fin.R',(.36,-.1,0),(1.5,-.9,0),'spine')]
    for name,head,tail,parent in bone_specs:
        b=arm.edit_bones.new(name); b.head=head; b.tail=tail
        if parent:b.parent=arm.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT'); rig.select_set(False)
    centers={'head':.9,'spine':-.35,'tail.01':-1.5,'tail.02':-2.7}
    for o in objects:
        if o.type!='MESH':continue
        # Apply silhouette subdivision so FBX and the review use the same surface.
        bpy.context.view_layer.objects.active=o
        for mod in list(o.modifiers):
            if mod.type in {'SUBSURF','SOLIDIFY','BEVEL'}: bpy.ops.object.modifier_apply(modifier=mod.name)
        for name,*_ in bone_specs:o.vertex_groups.new(name=name)
        fixed=o.get('rig_bone')
        for v in o.data.vertices:
            pos=o.matrix_world@v.co
            if fixed: o.vertex_groups[fixed].add([v.index],1,'REPLACE')
            elif pos.y>.5 and o!=body:o.vertex_groups['head'].add([v.index],1,'REPLACE')
            else:
                ws={n:math.exp(-((pos.y-c)/.65)**2) for n,c in centers.items()}; total=sum(ws.values())
                for n,w in ws.items():
                    if w/total>.001:o.vertex_groups[n].add([v.index],w/total,'REPLACE')
        mod=o.modifiers.new('Swim deformation','ARMATURE');mod.object=rig
        parent_keep(o,rig)
    rig.animation_data_create()
    for clip,length in [('Swim',48),('Telegraph',30),('Attack',18),('Hit',14),('Defeat',48)]:
        action=bpy.data.actions.new(kind+'_'+clip); action.use_fake_user=True; rig.animation_data.action=action
        for frame in range(1,length+1,3):
            t=(frame-1)/(length-1); phase=t*2*pi
            for pb in rig.pose.bones:pb.rotation_mode='XYZ';pb.rotation_euler=(0,0,0);pb.location=(0,0,0)
            if clip=='Swim':
                for name,amp,delay in [('spine',.045,0),('tail.01',.18,.6),('tail.02',.31,1.2)]:rig.pose.bones[name].rotation_euler.z=amp*sin(phase-delay)
                for name,sgn in [('fin.L',1),('fin.R',-1)]:rig.pose.bones[name].rotation_euler.y=sgn*.13*sin(phase)
            elif clip=='Telegraph':
                rig.pose.bones['head'].rotation_euler.x=-.12*sin(pi*t);rig.pose.bones['jaw'].rotation_euler.x=-.12*sin(pi*t)
                rig.pose.bones['tail.02'].rotation_euler.z=.4*sin(phase)
            elif clip=='Attack':
                rig.pose.bones['jaw'].rotation_euler.x=-.14*sin(pi*t)
                rig.pose.bones['spine'].rotation_euler.x=.16*sin(phase)
                for name,sgn in [('fin.L',1),('fin.R',-1)]:rig.pose.bones[name].rotation_euler.y=sgn*.55*sin(pi*t)
            elif clip=='Hit':
                rig.pose.bones['head'].rotation_euler.z=.25*sin(phase)*(1-t)
                rig.pose.bones['spine'].rotation_euler.x=.18*sin(pi*t)
            else:
                rig.pose.bones['root'].rotation_euler.y=.9*t
                rig.pose.bones['jaw'].rotation_euler.x=-.08*t
                rig.pose.bones['tail.02'].rotation_euler.z=.4*sin(phase)*(1-t)
            for pb in rig.pose.bones:
                pb.keyframe_insert('rotation_euler',frame=frame,group=pb.name)
        # Explicit last frame, and cyclic end matching for the swim clip.
        for pb in rig.pose.bones:
            if clip=='Swim':
                # Evaluate the first frame and copy its pose below.
                pass
            pb.keyframe_insert('rotation_euler',frame=length,group=pb.name)
        if clip=='Swim':
            library.frame_set(1)
            for pb in rig.pose.bones:pb.keyframe_insert('rotation_euler',frame=length,group=pb.name)
    rig.animation_data.action=bpy.data.actions[kind+'_Swim']; library.frame_set(1)
    COL['animation_clips']='Swim / Telegraph / Attack / Hit / Defeat (in-place; movement belongs to gameplay)'
    return COL

rammer=create_creature('Rammer')
hunter=create_creature('Hunter')

def rock(name,seed,scale):
    rng=random.Random(seed)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3,radius=1)
    o=put(bpy.context.object,name,rockmat)
    for v in o.data.vertices:
        p=v.co; n=(sin(p.x*5+seed)*sin(p.y*4+.7)+cos(p.z*8+seed))*.06
        p*=1+n+rng.uniform(-.055,.055)
        p.x*=scale[0];p.y*=scale[1];p.z*=scale[2]
        if p.z<-.5*scale[2]:p.z=-.5*scale[2]+(p.z+.5*scale[2])*.2
    b=o.modifiers.new('Eroded edges','BEVEL');b.width=.08;b.segments=2
    smooth(o);return o

rocks=[]
for i,sc in enumerate([(1.7,1.3,.8),(1.1,1.3,2.1),(2.5,.8,1.1),(.8,.75,.6),(1.4,1.1,1.45),(2.2,1.9,.40)]):
    c=collection('05_ROCK_%02d'%(i+1));rock('Basalt formation %02d'%(i+1),30+i,sc);rocks.append(c)

modules=[]
collection('06_STATION_SUPPORT')
box('Concrete footing',(0,0,.22),(1.55,1.55,.44),rockmat,.07)
for x in [-.48,.48]:
    for y in [-.48,.48]:
        box('Column flange',(x,y,2.2),(.15,.15,4),rust,.018)
        rod('Foundation bolt',(x,y,.4),(x,y,.55),.065,edge,vertices=6)
for z in [.65,1.8,3,4.1]:
    for y in [-.48,.48]:rod('Lattice crossbar',(-.48,y,z),(.48,y,z),.045,edge)
for z in [.65,1.8,3]:
    for y in [-.48,.48]:rod('Lattice diagonal',(-.48,y,z),(.48,y,z+1.1),.045,rust)
box('Support light',(0,-.55,3.6),(.28,.12,.07),cyan,.015)
modules.append(COL)

collection('07_STATION_TRUSS')
for x in [-.4,.4]:
    for z in [-.35,.35]:box('Truss main rail',(x,0,z),(.12,4,.12),rust,.018)
for y in [-1.9,-.95,0,.95,1.9]:
    for z in [-.35,.35]:rod('Truss rung',(-.4,y,z),(.4,y,z),.045,edge)
for y in [-1.9,-.95,0,.95]:
    for x in [-.4,.4]:rod('Truss diagonal',(x,y,-.35),(x,y+.95,.35),.055,rust)
modules.append(COL)

collection('08_STATION_PIPE')
rod('Main pipeline',(0,-2,0),(0,2,0),.24,steel,vertices=32)
for y in [-1.85,1.85]:
    ring('Bolted pipeline flange',(0,y,0),.32,.32,rust,.075,40);bolts_y(0,y-.08,0,.31,.31)
for y in [-.8,.8]:ring('Pipeline strap',(0,y,0),.26,.26,edge,.025,40)
box('Pipe marking',(0,-.1,.245),(.18,.75,.025),orange,.01)
modules.append(COL)

collection('09_STATION_BULKHEAD')
box('Bulkhead panel',(0,0,1.4),(2.7,.19,2.8),steel,.05)
for x in [-1.23,1.23]:box('Panel edge',(x,-.14,1.4),(.13,.16,2.75),edge)
for z in [.18,2.62]:box('Panel edge',(0,-.14,z),(2.55,.16,.13),edge)
box('Service access',(0,-.16,1.35),(1.65,.12,1.45),ivory,.07)
for x in [-.7,.7]:
    for z in [.75,1.95]:rod('Captive panel screw',(x,-.23,z),(x,-.26,z),.035,edge,vertices=6)
text('Station number','SECTOR 04',(0,-.24,2.25),.18,ink)
for i in range(5):box('Cooling vent',(0,-.235,1.1+i*.10),(1.1,.025,.035),black,.006)
modules.append(COL)

collection('10_STATION_ARCH')
for side in [-1,1]:
    box('Arch leg',(side*2.7,0,2.1),(.5,.7,4.2),steel,.07)
    box('Arch footing',(side*2.7,0,.15),(.95,1.2,.30),rust,.05)
    box('Entry guide light',(side*2.43,-.37,2.3),(.045,.04,2.3),cyan,.01)
    rod('Arch angled shoulder',(side*2.7,0,4.1),(side*1.6,0,5.2),.29,steel,vertices=8)
box('Arch overhead',(0,0,5.2),(3.25,.7,.48),steel,.08)
text('Arch code','RESEARCH / 04',(0,-.365,5.12),.24,ink)
for x in [-1.1,1.1]:box('Arch amber beacon',(x,-.40,5.5),(.32,.14,.10),amber,.02)
modules.append(COL)

collection('11_STATION_WRECK')
box('Broken deck',(0,0,.12),(3.2,2,.18),rust,.03,rot=(.1,.16,.12))
for x in [-1.1,1.1]:
    box('Ruptured girder',(x,0,.38),(.15,2.6,.18),edge,.02,rot=(.15,.1,side*.1))
tube('Torn cable',[(-1.2,0,.5),(-.5,.1,.7),(.1,.3,.35),(.7,.5,.27),(1.2,1.2,.4)],.04,black)
for i in range(4):box('Debris plate',(i*.6-.9,-.3+i*.2,.35),(.48,.75,.07),steel,.02,rot=(.2*i,.1,.15*i))
modules.append(COL)

dock=collection('12_SAFE_DOCK')
for yy in [0,2.6,5.2]: instance(modules[4],'Dock arch',loc=(0,yy,0))
box('Dock platform',(0,2.7,-.1),(6.4,6.6,.25),steel,.07)
for x in [-1.7,1.7]:
    box('Landing rail',(x,2.5,.17),(.23,6.2,.25),edge,.05)
    for yy in [-.4,.6,1.6,2.6,3.6,4.6,5.6]:box('Dock approach strip',(x,yy,.31),(.11,.35,.016),cyan,.008)
box('Dock rear pressure door',(0,5.5,2.4),(5.0,.25,4.7),ivory,.15)
for x in [-1.2,1.2]:box('Door leaf',(x,5.33,2.3),(2.3,.10,4.1),steel,.09)
box('Door center seal',(0,5.22,2.3),(.08,.09,4.15),black)
text('Dock identifier','HAVEN / 07',(0,-.40,4.67),.32,cyan)
text('Dock subtitle','PRESSURIZED REFUGE',(0,-.40,4.34),.12,ink)
for s in [-1,1]:
    box('Dock side equipment',(s*2.8,2.5,.9),(.50,2.1,1.65),steel,.10)
    for yy in [1.8,2.2,2.6,3.0]:box('Dock side vents',(s*2.51,yy,.9),(.025,.08,.95),black,.01)

beacon=collection('13_TRAINING_TARGET')
rod('Buoy base',(0,0,-.7),(0,0,.4),.22,steel,vertices=32)
ellipsoid('Buoy float',(0,0,-.52),(.40,.28,.21),orange)
ring('Target outer hoop',(0,0,.65),.63,.63,edge,.05)
ring('Target luminous circle',(0,-.03,.65),.51,.51,cyan,.018)
rod('Target face',(0,-.01,.65),(0,.06,.65),.31,orange,vertices=48)
ring('Target inner ring',(0,-.02,.65),.22,.22,black,.018)
for a in range(4):
    t=2*pi*a/4;rod('Target spoke',(.32*cos(t),0,.65+.32*sin(t)),(.62*cos(t),0,.65+.62*sin(t)),.025,edge)
text('Buoy ID','T-01',(0,-.235,-.08),.1,ink)

decor=collection('14_SEABED_DECOR')
algae=material('Deep kelp',(.025,.12,.10),0,.68,texture=True)
for i in range(6):
    t=i*2*pi/6; x=.3*cos(t);y=.3*sin(t);h=.6+.14*i
    tube('Bent kelp stem',[(x,y,0),(x+.1,y+.1,h*.4),(x+.18,y,h*.8),(x+.12,y-.1,h)],.018,algae)
    for j in range(3):
        z=.2+j*.2; s=(-1)**j
        fin('Kelp blade',[(x+.07,y,z),(x+s*.28,y+.05,z+.15),(x+s*.42,y+.03,z+.08),(x+.1,y,z-.02)],algae,.008)
for i in range(7):
    x=random.uniform(-.7,.7);y=random.uniform(-.5,.5)
    rod('Tubeworm stalk',(x,y,0),(x,y,.14+.03*i),.018,algae)
    ellipsoid('Luminous tubeworm',(x,y,.16+.03*i),(.04,.04,.025),bio,16,8)

# All mesh sources have UVs; shaders use authored procedural detail for this approval pass.
print('ART: geometry complete',flush=True)
bpy.ops.object.select_all(action='DESELECT')
for c in ASSETS.values():
    for o in c.objects:
        if o.type=='MESH':o.select_set(True)
if bpy.context.selected_objects:
    bpy.context.view_layer.objects.active=bpy.context.selected_objects[0]
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=1.15192,island_margin=.015)
    bpy.ops.object.mode_set(mode='OBJECT');bpy.ops.object.select_all(action='DESELECT')

def setup_scene(name,world=(.012,.022,.031),strength=.3):
    global COL
    sc=bpy.data.scenes.new(name);sc.render.engine='CYCLES';sc.cycles.samples=48
    sc.cycles.use_denoising=True;sc.cycles.device='GPU'
    sc.render.resolution_x=1440;sc.render.resolution_y=1000;sc.render.resolution_percentage=100
    sc.render.image_settings.file_format='PNG';sc.render.film_transparent=False
    sc.render.fps=24;sc.frame_end=48
    sc.view_settings.view_transform='AgX'
    w=bpy.data.worlds.new(name+' World');w.use_nodes=True
    w.node_tree.nodes['Background'].inputs[0].default_value=(*world,1)
    w.node_tree.nodes['Background'].inputs[1].default_value=strength;sc.world=w
    COL=bpy.data.collections.new(name+' STAGING');sc.collection.children.link(COL)
    return sc

def camera(sc,loc,target,lens=50,ortho=None):
    d=bpy.data.cameras.new(sc.name+' Camera');o=bpy.data.objects.new(d.name,d);COL.objects.link(o)
    o.location=loc;o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();d.lens=lens
    if ortho:d.type='ORTHO';d.ortho_scale=ortho
    d.clip_end=300;sc.camera=o;return o

def light(name,loc,target,power,color,size=5,kind='AREA'):
    d=bpy.data.lights.new(name,kind);d.energy=power;d.color=color
    if kind=='AREA':d.shape='DISK';d.size=size
    elif kind=='SPOT':d.spot_size=.85;d.spot_blend=.65;d.shadow_soft_size=.08
    o=bpy.data.objects.new(name,d);COL.objects.link(o);o.location=loc
    o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();return o

def studio(sc,span=20):
    floor=material(sc.name+' floor',(.013,.022,.03),.15,.48)
    box('Review ground',(0,0,-.9),(span,span,.12),floor,.01)
    light('Softbox key',(2,4,8),(0,0,0),1300,(.68,.83,1),7)
    light('Cool rim',(-4,-4,5),(0,0,1),1600,(.15,.64,1),5)
    light('Warm fill',(6,-1,3),(0,0,1),850,(1,.53,.25),5)

def water_haze(size,center,density=.018):
    m=bpy.data.materials.new('Review only | suspended water volume');m.use_nodes=True
    n=m.node_tree.nodes;n.clear();out=n.new('ShaderNodeOutputMaterial');v=n.new('ShaderNodeVolumePrincipled')
    v.inputs['Density'].default_value=density;v.inputs['Color'].default_value=(.075,.24,.29,1)
    v.inputs['Anisotropy'].default_value=.15;m.node_tree.links.new(v.outputs['Volume'],out.inputs['Volume'])
    box('Water volume | preview only',center,size,m,0)

sc=setup_scene('01_SUBMERSIBLE');instance(ship,'DS07 complete')
for s in [-1,1]:instance(gun,'Port gun' if s<0 else 'Starboard gun',(s*1.70,.70,.56))
studio(sc);camera(sc,(8.1,10.6,6.4),(0,-.15,.90),50)

sc=setup_scene('02_COCKPIT',(.004,.018,.024),.55)
instance(ship,'DS07 seated view')
for s in [-1,1]:instance(gun,'External turret',(s*1.7,.7,.56))
instance(dock,'Distant destination',(0,28,-1))
for i in range(16):
    x=(-1 if i%2 else 1)*(3.8+random.random()*5);y=5+i*1.8
    instance(rocks[i%6],'Seabed', (x,y,-1.8),scale=.7+random.random()*1.4)
light('Cockpit fill',(0,-.7,2.0),(0,1,.7),40,(.30,.72,1),1.8)
light('Outside water',(0,9,8),(0,7,0),2200,(.16,.65,.8),12)
light('Destination',(0,25,6),(0,25,0),1400,(.22,.6,.75),7)
water_haze((48,48,24),(0,26,1),.025)
for s in [-1,1]:light('DS07 searchlight',(s*1.2,1.7,.47),(s*1.2,18,.1),800,(.7,.90,1),kind='SPOT')
camera(sc,(0,-.65,1.53),(0,12,1.35),19)
sc.render.resolution_x=1680;sc.render.resolution_y=1000

for label,col,loc in [('03_RAMMER',rammer,(5.4,7,3.2)),('04_HUNTER',hunter,(6.2,7,3.5))]:
    sc=setup_scene(label);instance(col,'Specimen')
    studio(sc,15);camera(sc,loc,(0,-.5,.05),55)

sc=setup_scene('05_ENVIRONMENT_KIT');studio(sc,60)
for i,c in enumerate(rocks):instance(c,'Basalt module',(i*3.5-8.75,-7,0),scale=.65)
for i,c in enumerate(modules):instance(c,'Station module',(i*3.5-8.75,-1,0),scale=.7)
instance(dock,'Safe dock assembly',(3,7,0),scale=.9)
instance(beacon,'Tutorial buoy',(-6,7,.7),scale=1.3)
instance(decor,'Seabed growth',(-2,7,0),scale=1.5)
camera(sc,(22,-31,30),(0,2,.6),48)

sc=setup_scene('06_THE_DEPTHS',(.003,.012,.02),.5)
instance(ship,'DS07 in scene',(0,-1,1.4))
for s in [-1,1]:instance(gun,'Turret in scene',(s*1.7,-.3,1.96))
instance(dock,'HAVEN shelter',(3,19,0))
instance(rammer,'Rammer approaching',(-5,5,2),rot=(0,0,-.3),scale=1.1)
instance(hunter,'Hunter passing',(5,-1,3.2),rot=(.08,0,-.8))
for i in range(25):
    x=(-1 if i%2 else 1)*(4+random.random()*9);y=-8+random.random()*36
    instance(rocks[i%6],'Canyon basalt',(x,y,-.25),scale=.7+random.random()*1.6)
for i in range(8):instance(decor,'Deep growth',(-6+i*1.8,4+random.uniform(-3,3),-.3),scale=.9)
for x in [-8,9]:
    instance(modules[0],'Ruined station piling',(x,9,0),scale=1.5)
instance(modules[1],'Fallen truss',(-7,7,2.8),rot=(.1,.4,.8),scale=1.3)
instance(modules[5],'Wreckage',(5,7,0))
box('Abyss floor',(0,12,-.9),(55,75,.2),rockmat,.01)
light('Blue water shaft',(-3,3,14),(0,3,0),3400,(.18,.55,.72),10)
light('Vehicle edge',(-5,-3,5),(0,0,2),1700,(.23,.74,1),5)
light('Vehicle readability',(6,6,5),(0,0,2),1400,(.45,.7,.8),6)
light('Dock illumination',(3,17,8),(3,23,1),2600,(.20,.7,.8),7)
for s in [-1,1]:light('Vehicle searchlight',(s*1.2,.7,1.87),(s*2,13,.5),1100,(.65,.9,1),kind='SPOT')
camera(sc,(12,15,8.6),(0,4,2),40)
sc.render.resolution_x=1680;sc.render.resolution_y=1000
water_haze((60,90,40),(0,12,5),.023)

sc=setup_scene('07_OCEAN_MENU_LOOK',(.025,.044,.064),.55)
instance(ship,'Surface vessel',(0,0,-.02),rot=(.025,.03,0))
for s in [-1,1]:instance(gun,'Surface turret',(s*1.7,.7,.54))
water=material('Preview ocean | Blender only',(.016,.07,.09),.2,.18)
water.node_tree.nodes['Principled BSDF'].inputs['Transmission Weight'].default_value=.25
water.node_tree.nodes['Principled BSDF'].inputs['IOR'].default_value=1.333
vs=[];fs=[];N=150
for i in range(N):
    for j in range(N):
        x=(i/(N-1)-.5)*140;y=(j/(N-1)-.5)*140
        z=.32+.12*sin(x*.7+y*.42)+.06*sin(x*1.9-y*1.6)+.025*sin(x*4.8+y*2.3)
        vs.append((x,y,z))
for i in range(N-1):
    for j in range(N-1):
        q=i*N+j;fs.append((q,q+N,q+N+1,q+1))
mesh('Ocean look development mesh',vs,fs,water)
light('Cloud light',(-8,3,15),(0,0,0),4500,(.38,.58,.78),16)
light('Evening reflection',(12,-6,9),(0,0,0),3000,(.85,.54,.3),10)
camera(sc,(10,12,5.4),(-1,0,.6),48)
sc.render.resolution_x=1680;sc.render.resolution_y=1000

# Additional close views make every part of the source inspectable.
sc=setup_scene('08_CABIN_CUTAWAY');studio(sc)
cut=bpy.data.collections.new('Cabin components | linked cutaway');sc.collection.children.link(cut)
include=('Cabin','Floor','Side console','Console','Status bar','Grab rail','Internal','Interior','Pilot','Seat','Harness','Dashboard','Instrument','Cockpit')
for o in ship.objects:
    if o.name.startswith(include):cut.objects.link(o)
camera(sc,(4.2,5.3,3.4),(0,-.3,.8),52)
sc=setup_scene('09_TURRET_DETAIL');instance(gun,'Turret assembly',loc=(0,0,.2));studio(sc,10)
camera(sc,(2.6,3.9,2.1),(0,.55,.55),60)
sc=setup_scene('10_HULL_REAR');instance(ship,'Aft view')
for s in [-1,1]:instance(gun,'Turret',(s*1.7,.7,.56))
studio(sc);camera(sc,(-7,-9,4.5),(0,-.7,.9),48)

# Non-destructive NLA preview: all five authored actions on one 200-frame timeline.
clip_starts={'Swim':1,'Telegraph':61,'Attack':101,'Hit':129,'Defeat':153}
for kind in ['Rammer','Hunter']:
    rig=bpy.data.objects[kind+'_RIG'];rig.animation_data.action=None
    track=rig.animation_data.nla_tracks.new();track.name='Review all clips | 1 to 200'
    for clip,start in clip_starts.items():
        action=bpy.data.actions[kind+'_'+clip]
        strip=track.strips.new(clip,start,action);strip.extrapolation='NOTHING';strip.blend_type='REPLACE'
    sc=bpy.data.scenes['03_RAMMER' if kind=='Rammer' else '04_HUNTER'];sc.frame_end=200
    for clip,start in clip_starts.items():sc.timeline_markers.new(clip,frame=start)
    sc.frame_set(1)

# Library is for editing isolated assets. All renders are real Blender scenes.
library['README']='Choose review scenes 01–07 in the top scene selector. Assets are original, metres, +Y forward. Review materials are not validated in Unity. Creature actions: Swim, Telegraph, Attack, Hit, Defeat. No physical platform commands exist in this file.'
library.unit_settings.system='METRIC';library.render.fps=24;library.frame_end=48
for sc in bpy.data.scenes:
    sc.unit_settings.system='METRIC'
    for a in bpy.context.screen.areas if bpy.context.screen else []:
        if a.type=='VIEW_3D':a.spaces.active.clip_end=500

prefs=bpy.context.preferences.addons['cycles'].preferences
prefs.compute_device_type='OPTIX';prefs.get_devices()
for d in prefs.devices:d.use=d.type=='OPTIX'
bpy.context.window.scene=bpy.data.scenes['01_SUBMERSIBLE']
bpy.context.scene.camera.data.lens=50
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_perspective='CAMERA'
            area.spaces.active.shading.type='MATERIAL'
            area.spaces.active.overlay.show_overlays=False
            area.spaces.active.region_3d.view_camera_zoom=-5

guide=ROOT/'Docs/Blender_Art_Review.md'
if guide.exists():bpy.data.texts.new('START_HERE - Russian review guide').write(guide.read_text(encoding='utf-8'))
for sc in bpy.data.scenes:
    if sc.camera:sc.render.filepath=str(RENDERS/(sc.name+'.png'))

manifest={}
for name,c in ASSETS.items():
    manifest[name]={'objects':len(c.objects),'mesh_triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in c.objects if o.type=='MESH'),'notes':dict(c.items())}
(OUT/'ArtReview_Manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'DeepSignal_ArtReview_v01.blend'),compress=True)
print('ART: saved review blend',flush=True)
if '--no-render' not in sys.argv:
    for name in ['01_SUBMERSIBLE','02_COCKPIT','03_RAMMER','04_HUNTER','05_ENVIRONMENT_KIT','06_THE_DEPTHS','07_OCEAN_MENU_LOOK','08_CABIN_CUTAWAY','09_TURRET_DETAIL','10_HULL_REAR']:
        sc=bpy.data.scenes[name];sc.render.filepath=str(RENDERS/(name+'.png'))
        print('ART: rendering '+name,flush=True)
        bpy.ops.render.render(write_still=True,scene=name)
print('ART: complete',flush=True)

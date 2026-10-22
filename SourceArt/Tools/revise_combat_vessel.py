"""Create a separate v02 art file: armored combat submersible, preserving v01.

Loads authored v01 geometry, retains cabin, enemies, animation and environment.
Only the vessel exterior and turret model are replaced. +Y forward; metres.
Run with Blender --background --python this_file; add -- --no-render to save only.
"""
import bpy, bmesh, math, random, json, sys, ast
from pathlib import Path
from mathutils import Vector
from math import sin, cos, pi

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'SourceArt/Blender'
RENDERS=ROOT/'Captures/ArtReview_v02'
RENDERS.mkdir(parents=True,exist_ok=True)
INPUT=OUT/'DeepSignal_ArtReview_v01.blend'
OUTPUT=OUT/'DeepSignal_ArtReview_v02.blend'
bpy.ops.wm.open_mainfile(filepath=str(INPUT))
library=bpy.data.scenes['00_ASSET_LIBRARY']
bpy.context.window.scene=library
COL=None;MATS={};ASSETS={}
# Reuse geometric authoring helpers, without running the v01 scene generator.
source=ast.parse((ROOT/'SourceArt/Tools/build_art_review.py').read_text(encoding='utf-8'))
names={'put','material','smooth','bevel','box','ellipsoid','rod','tube','mesh','ring',
       'text','parent_keep','empty','instance','setup_scene','camera','light','studio'}
functions=ast.Module(body=[n for n in source.body if isinstance(n,ast.FunctionDef) and n.name in names],type_ignores=[])
exec(compile(functions,'art_geometry_helpers','exec'))

ship=bpy.data.collections['01_SUBMERSIBLE_DS07']
gun=bpy.data.collections['02_TURRET_SINGLE']
# Keep the fixed pilot position and cockpit equipment from the first art pass.
interior=('Cabin','Floor','Side console','Console','Status bar','Grab rail','Internal',
          'Interior','Pilot','Seat','Harness','Dashboard','Instrument','Cockpit')
for o in list(ship.objects):
    if not o.name.startswith(interior):bpy.data.objects.remove(o,do_unlink=True)
for o in list(gun.objects):bpy.data.objects.remove(o,do_unlink=True)
before=set(bpy.data.objects)

steel=material('V02 | naval graphite',(.040,.063,.073),.65,.40,texture=True)
armor=material('V02 | armor plates',(.14,.19,.20),.68,.39,texture=True)
edge=material('V02 | exposed titanium',(.27,.32,.32),.82,.31)
black=material('V02 | recess',(.008,.013,.016),.18,.56)
orange=material('V02 | ochre identification',(.58,.22,.044),.45,.44,texture=True)
ink=material('V02 | stencil',(.62,.69,.67),.28,.48)
cyan=material('V02 | instrument cyan',(.045,.46,.55),.1,.3,2.0)
white=material('V02 | searchlights',(.65,.84,.85),.1,.22,4)
red=material('V02 | port navigation',(.58,.025,.012),.1,.3,2)
green=material('V02 | starboard navigation',(.02,.38,.11),.1,.3,2)
glass=bpy.data.materials['Canopy | optical glass']

def faceted(name,vs,fs,mat,bevel_width=.025):
    o=mesh(name,vs,fs,mat)
    bm=bmesh.new();bm.from_mesh(o.data)
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
    bm.to_mesh(o.data);bm.free()
    for p in o.data.polygons:p.use_smooth=False
    if bevel_width:bevel(o,bevel_width,3)
    return o

def hull(name,stations,mat,cap_front=True,rounding=.035):
    # Station: y, half-width, keel, shoulder, roof. Distinct chamfered chines.
    vs=[];fs=[]
    for y,w,low,shoulder,top in stations:
        vs += [(-.69*w,y,low),(.69*w,y,low),(w,y,low+.18),
               (w,y,shoulder),(.71*w,y,top),(-.71*w,y,top),
               (-w,y,shoulder),(-w,y,low+.18)]
    for i in range(len(stations)-1):
        for j in range(8):fs.append((i*8+j,i*8+(j+1)%8,(i+1)*8+(j+1)%8,(i+1)*8+j))
    fs.append(tuple(reversed(range(8))))
    if cap_front:fs.append(tuple((len(stations)-1)*8+j for j in range(8)))
    return faceted(name,vs,fs,mat,rounding)

def plate(name,xy,z,thick,mat):
    n=len(xy);vs=[(x,y,z) for x,y in xy]+[(x,y,z+thick) for x,y in xy]
    fs=[tuple(reversed(range(n))),tuple(n+i for i in range(n))]
    fs += [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    return faceted(name,vs,fs,mat,.02)

def blade(name,outline,thickness,mat):
    # Extruded in X for vertical fins, with a chamfered edge.
    vs=[(x-thickness/2,y,z) for x,y,z in outline]+[(x+thickness/2,y,z) for x,y,z in outline]
    n=len(outline);fs=[tuple(reversed(range(n))),tuple(n+i for i in range(n))]
    fs += [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    return faceted(name,vs,fs,mat,.02)

def bolt(x,y,z):
    return rod('V02 recessed fastener',(x,y,z),(x,y,z+.025),.027,edge,vertices=6)

def side_text(body,side,loc,size):
    return text('V02 stencil '+body,body,loc,size,ink,(pi/2,0,side*pi/2))

COL=ship
# Narrow bow, continuous keel, long armored stern: a vessel, not a spherical pod.
hull('V02 continuous armored lower hull',[
    (-6.65,.58,-.25,.18,.47),(-5.55,1.12,-.54,.47,.87),
    (-3.7,1.55,-.61,.55,.94),(-1.3,1.68,-.61,.52,.92),
    (.65,1.62,-.48,.53,.88),(2.2,1.18,-.20,.49,.77),
    (3.75,.19,.04,.30,.49)],steel)
# The aft pressure shell ends open behind the forward glazing. Interior is retained.
hull('V02 armored pressure shell',[
    (-6.3,.64,.12,.64,.94),(-5.3,1.08,.05,1.13,1.55),
    (-3.8,1.39,.03,1.65,1.98),(-2.0,1.52,.02,1.87,2.22),
    (-.42,1.48,.02,1.86,2.20)],steel,cap_front=False)

# Panoramic recessed glass: one clear forward pane; pillars at the perimeter.
A=(-1.36,-.42,2.15);B=(1.36,-.42,2.15)
C=(-1.16,1.07,2.04);D=(1.16,1.07,2.04)
E=(-1.31,1.90,1.05);F=(1.31,1.90,1.05)
G=(-1.48,-.42,.91);H=(1.48,-.42,.91)
faceted('V02 panoramic armored windscreen',[C,D,F,E],[(0,1,2,3)],glass,0)
faceted('V02 port side glass',[A,C,E,G],[(0,1,2,3)],glass,0)
faceted('V02 starboard side glass',[D,B,H,F],[(0,1,2,3)],glass,0)
faceted('V02 opaque brow roof',[A,B,D,C],[(0,1,2,3)],armor,.035)
for nm,pts,r in [
    ('Roof border',[A,C,D,B],.055),('Lower armored sill',[G,E,F,H],.075),
    ('Port windshield perimeter',[C,E],.045),('Starboard windshield perimeter',[D,F],.045),
    ('Aft cockpit frame',[G,A,B,H],.062)]:
    tube('V02 '+nm,pts,r,steel,8)
for side in [-1,1]:
    # Armor along the cheek leaves the forward central window free.
    plate('V02 armored cockpit cheek',[(side*1.26,-.40),(side*1.61,-.55),
          (side*1.75,1.15),(side*1.26,2.10)],.76,.16,armor)
    tube('V02 window gasket',[(side*1.37,-.40,2.12),(side*1.17,1.08,2.01),
         (side*1.31,1.89,1.04)],.014,black,8)

# Long low foredeck with layered bow plates; deliberately below eye level.
for side in [-1,1]:
    plate('V02 bow deck armor',[(side*.055,1.9),(side*1.27,1.9),
          (side*.82,2.65),(side*.16,3.72),(side*.055,3.72)],.60,.075,armor)
    plate('V02 bow identification stripe',[(side*.50,2.30),(side*.66,2.30),
          (side*.32,3.22),(side*.21,3.22)],.682,.007,orange)
    rod('V02 bow floodlight housing',(side*.78,2.50,.53),(side*.78,2.76,.53),.13,black,vertices=24)
    rod('V02 bow floodlight lens',(side*.78,2.765,.53),(side*.78,2.78,.53),.096,white,vertices=24)
    ring('V02 floodlight rim',(side*.78,2.785,.53),.121,.121,edge,.014,32)
    bolt(side*1.02,2.06,.685);bolt(side*.45,2.95,.685)
box('V02 sonar slit',(0,3.73,.34),(.22,.09,.09),black,.018)

# Sponsons run along the lower hull and house the two aft pump-jets.
for side in [-1,1]:
    spon=hull('V02 armored propulsion sponson',[
        (-5.65,.43,-.18,.63,.88),(-4.85,.56,-.28,.83,1.04),
        (-2.1,.57,-.31,.86,1.04),(.45,.48,-.22,.69,.91),
        (1.30,.20,.02,.40,.60)],armor)
    spon.location.x=side*1.96
    for yy in [-4.48,-3.25,-2.02]:
        # recessed outer belt, segmented protection and flank ventilation
        box('V02 side armor block',(side*2.49,yy,.42),(.11,1.04,.49),steel,.055)
        box('V02 inset flank seam',(side*2.554,yy,.42),(.015,.75,.15),black,.015)
        for j in range(5):
            box('V02 flank cooling louvre',(side*2.57,yy-.28+j*.14,.42),(.025,.045,.13),edge,.008,rot=(.14,0,0))
    # Heavy inboard bridge supporting the yaw bearing of each external gun.
    plate('V02 turret structural bridge',[(side*1.16,-.3),(side*2.50,-.3),
          (side*2.50,.92),(side*1.28,1.0)],.82,.18,steel)
    for xx in [1.72,2.38]:
        for yy in [-.12,.73]:bolt(side*xx,yy,1.02)
    # A narrow maintenance strip reads at distance without decorative neon flooding.
    box('V02 sponson service deck',(side*1.96,-2.35,1.05),(.65,3.6,.075),steel,.04)
    for yy in [-3.60,-2.50,-1.40]:
        box('V02 sponson access hatch',(side*1.96,yy,1.098),(.52,.80,.035),armor,.04)
        for xx in [1.76,2.16]:bolt(side*xx,yy+.28,1.12)
        box('V02 hatch latch',(side*1.96,yy-.22,1.13),(.15,.045,.025),edge,.009)
    # Rear horizontal planes are aft of the player and weapon field.
    plate('V02 stern dive plane',[(side*1.15,-4.48),(side*3.05,-5.13),
          (side*2.94,-5.79),(side*1.24,-5.44)],.43,.10,steel)
    plate('V02 dive plane marking',[(side*2.50,-5.02),(side*2.72,-5.10),
          (side*2.66,-5.67),(side*2.44,-5.61)],.543,.006,orange)
    blade('V02 upper stern stabilizer',[(side*.86,-4.45,1.50),(side*.86,-5.20,2.75),
          (side*.86,-5.72,2.72),(side*.86,-5.60,1.23)],.11,armor)
    tube('V02 stabilizer leading edge',[(side*.86,-4.45,1.50),(side*.86,-5.20,2.75)],.027,edge,8)
    # Open annular pump-jet: visible blades, no rocket exhaust or capped nozzle.
    x=side*1.96;z=.37
    ring('V02 pumpjet heavy outer lip',(x,-5.76,z),.55,.55,steel,.12,64)
    ring('V02 pumpjet titanium throat',(x,-5.80,z),.435,.435,edge,.045,64)
    ring('V02 pumpjet inner ring',(x,-5.53,z),.445,.445,black,.08,64)
    rod('V02 pumpjet rotor hub',(x,-5.46,z),(x,-5.84,z),.14,steel,r2=.10,vertices=32)
    for j in range(7):
        a=j*2*pi/7
        points=[(x+.13*cos(a),-5.66,z+.13*sin(a)),
                (x+.25*cos(a+.14),-5.69,z+.25*sin(a+.14)),
                (x+.43*cos(a+.40),-5.66,z+.43*sin(a+.40)),
                (x+.43*cos(a+.75),-5.63,z+.43*sin(a+.75)),
                (x+.20*cos(a+.50),-5.62,z+.20*sin(a+.50))]
        faceted('V02 curved pumpjet impeller',points,[tuple(range(5))],edge,.007)
    # Identification panels on the outer flank.
    box('V02 flank id plate',(side*2.49,-.87,.40),(.08,.56,.45),orange,.025)
    side_text('07',side,(side*2.535,-.87,.34),.22)
    box('V02 navigation recess',(side*2.44,.55,.71),(.10,.25,.12),black,.025)
    box('V02 navigation light',(side*2.499,.55,.71),(.018,.16,.04),red if side<0 else green,.005)
    tube('V02 hydraulic armored conduit',[(side*1.56,-1.25,1.0),(side*1.75,-.85,1.08),
         (side*1.96,-.40,1.05)],.040,black,12)

# Raised dorsal service spine, sloped deck plates, vents and low sensor fairing.
hull('V02 dorsal armored spine',[
    (-4.55,.33,1.65,1.87,2.10),(-3.75,.62,1.80,2.05,2.28),
    (-2.10,.65,2.01,2.22,2.38),(-1.18,.40,2.05,2.22,2.32)],armor)
for side in [-1,1]:
    for yy,zz in [(-3.48,1.95),(-2.42,2.12),(-1.4,2.20)]:
        p=box('V02 sloped dorsal plate',(side*.85,yy,zz),(.64,.88,.075),armor,.045,rot=(0,side*.29,0))
        for dy in [-.29,.29]:bolt(side*.77,yy+dy,zz+.085)
    box('V02 engine cooling vent',(side*.72,-4.40,1.74),(.42,.74,.055),black,.025,rot=(.16,0,0))
    for i in range(7):box('V02 engine grille rib',(side*.72,-4.70+i*.095,1.77+i*.015),(.37,.028,.025),edge,.006)
box('V02 pressure hatch seal',(0,-2.5,2.40),(.89,1.0,.07),black,.12)
box('V02 pressure hatch',(0,-2.5,2.45),(.80,.91,.07),steel,.10)
for x in [-.30,.30]:
    for y in [-2.84,-2.16]:bolt(x,y,2.49)
for x in [-.19,.19]:rod('V02 hatch handle leg',(x,-2.5,2.49),(x,-2.5,2.56),.018,edge)
rod('V02 hatch handle',(-.19,-2.5,2.56),(.19,-2.5,2.56),.018,edge)
hull('V02 sensor armored base',[(-4.1,.17,2.08,2.38,2.55),(-3.45,.25,2.15,2.44,2.62),
      (-3.00,.12,2.24,2.50,2.62)],steel)
rod('V02 compact sonar mast',(0,-3.57,2.58),(0,-3.57,3.12),.075,edge,vertices=16)
box('V02 sonar head',(0,-3.57,3.13),(.52,.44,.19),steel,.07)
box('V02 sonar receiver',(0,-3.335,3.13),(.32,.02,.08),black,.016)
for x in [-.11,.11]:box('V02 sonar indicator',(x,-3.32,3.13),(.045,.012,.035),cyan,.005)
for side in [-1,1]:
    side_text('DS-07',side,(side*1.48,-1.38,1.48),.21)
    side_text('DEEP GUARD',side,(side*1.49,-1.38,1.25),.065)
ship['asset_notes']='V02 combat-submersible silhouette, long armored stern, twin aft pumpjets, panoramic recessed windshield. Interior and fixed pilot position retained. Review materials only.'

# Replace the toy-like ringed cannon with an armored pressure cannon.
COL=gun
base=empty('Turret_ROOT',(0,0,0))
rod('V02 fixed turret stem',(0,0,-.18),(0,0,.02),.24,steel,vertices=32)
rod('V02 yaw bearing',(0,0,-.02),(0,0,.13),.38,edge,vertices=48)
ring('V02 bearing service gasket',(0,0,.06),.10,.10,black,.01)
yaw=empty('Yaw_PIVOT',(0,0,.11));parent_keep(yaw,base)
stage=set(COL.objects)
box('V02 armored yaw housing',(0,0,.23),(.76,.80,.28),armor,.08)
for side in [-1,1]:
    box('V02 elevation fork',(side*.32,.02,.43),(.15,.62,.46),steel,.06)
    rod('V02 elevation bearing',(side*.29,0,.51),(side*.44,0,.51),.19,edge,vertices=32)
    rod('V02 elevation cap',(side*.44,0,.51),(side*.457,0,.51),.13,black,vertices=24)
    for j in range(6):
        a=j*2*pi/6
        rod('V02 cap fastener',(side*.459,.15*cos(a),.51+.15*sin(a)),
            (side*.472,.15*cos(a),.51+.15*sin(a)),.018,edge,vertices=6)
for o in set(COL.objects)-stage:parent_keep(o,yaw)
pitch=empty('Pitch_PIVOT',(0,0,.51));parent_keep(pitch,yaw)
stage=set(COL.objects)
box('V02 cannon receiver',(0,.13,.52),(.49,1.13,.42),steel,.065)
box('V02 receiver top plate',(0,.02,.755),(.55,.83,.08),armor,.03)
box('V02 breech service end',(0,-.48,.52),(.43,.11,.32),edge,.035)
for side in [-1,1]:
    box('V02 receiver recessed flank',(side*.256,.18,.52),(.02,.69,.20),black,.014)
    for i in range(5):box('V02 receiver rib',(side*.275,-.05+i*.115,.52),(.03,.045,.18),armor,.006)
    box('V02 cannon identity',(side*.27,-.19,.65),(.015,.16,.07),orange,.007)
for o in set(COL.objects)-stage:parent_keep(o,pitch)
recoil=empty('Recoil_SLIDER',(0,.50,.52));parent_keep(recoil,pitch)
stage=set(COL.objects)
rod('V02 cannon pressure barrel',(0,.55,.52),(0,2.05,.52),.13,edge,vertices=32)
for side in [-1,1]:
    box('V02 barrel armored rail',(side*.145,1.12,.52),(.10,1.13,.28),steel,.035)
    box('V02 rail inset',(side*.202,1.15,.52),(.012,.78,.11),black,.006)
    box('V02 rail charge line',(side*.211,1.15,.52),(.009,.58,.018),cyan,.004)
for y in [.72,1.30,1.72]:
    box('V02 barrel upper bridge',(0,y,.69),(.38,.12,.07),armor,.018)
    box('V02 barrel lower bridge',(0,y,.35),(.38,.12,.07),armor,.018)
rod('V02 faceted muzzle shroud',(0,1.82,.52),(0,2.17,.52),.225,steel,vertices=8)
rod('V02 muzzle rim',(0,2.17,.52),(0,2.20,.52),.205,edge,vertices=8)
rod('V02 muzzle inner aperture',(0,2.205,.52),(0,2.212,.52),.147,black,vertices=32)
ring('V02 restrained muzzle emitter',(0,2.215,.52),.088,.088,cyan,.009,32)
for o in set(COL.objects)-stage:parent_keep(o,recoil)
for o in list(COL.objects):
    if o!=base and o.parent is None:parent_keep(o,base)
gun['pivot_notes']='V02 pressure cannon. Yaw_PIVOT Z, Pitch_PIVOT X, Recoil_SLIDER local Y. Two instances of one model. Motion and collision limits still require Unity setup.'

# New sources get UVs; previous source geometry and animations are unchanged.
new_meshes=[o for o in set(bpy.data.objects)-before if o.type=='MESH']
for o in new_meshes:
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.025)
    bpy.ops.object.mode_set(mode='OBJECT');o.select_set(False)

# Update the existing presentation instances; no edits to the v01 file on disk.
for sc in bpy.data.scenes:
    for o in sc.objects:
        if o.type=='EMPTY' and o.instance_type=='COLLECTION' and o.instance_collection==gun:
            if sc.name=='09_TURRET_DETAIL':o.location=(0,0,.0)
            elif sc.name=='06_THE_DEPTHS':o.location=((1 if o.location.x>0 else -1)*2.0*.75,-1+.30*.75,1.4+1.04*.75);o.scale=(.75,)*3
            elif sc.name=='07_OCEAN_MENU_LOOK':o.location=((1 if o.location.x>0 else -1)*2.0,.30,1.04-.02)
            else:o.location=((1 if o.location.x>0 else -1)*2.0,.30,1.04)
        if sc.name=='06_THE_DEPTHS' and o.type=='EMPTY' and o.instance_collection==ship:o.scale=(.75,)*3
    if sc.name.startswith(('01_','10_')):
        for o in sc.objects:
            if o.type=='LIGHT':o.data.energy*=1.6;o.location.y-=1.0

def reposition(name,loc,target,lens):
    sc=bpy.data.scenes[name];o=sc.camera;o.location=loc
    o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();o.data.lens=lens
    sc.render.resolution_x=1680;sc.render.resolution_y=1050
    return sc

reposition('01_SUBMERSIBLE',(12.8,11.0,8.1),(0,-1.6,1.0),49)
reposition('10_HULL_REAR',(-11.8,-14.8,7.3),(0,-2.0,1.0),52)
reposition('09_TURRET_DETAIL',(3.1,4.4,2.7),(0,.82,.53),57)
reposition('07_OCEAN_MENU_LOOK',(12,12,5.6),(0,-1.4,.7),48)
sc=bpy.data.scenes['02_COCKPIT']
for o in sc.objects:
    if o.type=='LIGHT' and 'searchlight' in o.name:
        o.location=((1 if o.location.x>0 else -1)*.78,2.80,.53)
sc.render.resolution_x=1680;sc.render.resolution_y=1000

sc=setup_scene('11_COMBAT_PROFILE');instance(ship,'Combat submarine side profile')
for s in [-1,1]:instance(gun,'Combat profile turret',(s*2.0,.30,1.04))
studio(sc,30);camera(sc,(14,3.8,5.9),(0,-1.4,1.0),50,ortho=12.8)
sc.render.resolution_x=1680;sc.render.resolution_y=1050
sc=setup_scene('12_COMBAT_TOP');instance(ship,'Combat submarine plan view')
for s in [-1,1]:instance(gun,'Combat top turret',(s*2.0,.30,1.04))
studio(sc,30);camera(sc,(0,-1.5,22),(0,-1.5,0),50,ortho=12)
sc.render.resolution_x=1300;sc.render.resolution_y=1300

for sc in bpy.data.scenes:
    sc.unit_settings.system='METRIC'
    if sc.camera:sc.render.filepath=str(RENDERS/(sc.name+'.png'))
prefs=bpy.context.preferences.addons['cycles'].preferences
prefs.compute_device_type='OPTIX';prefs.get_devices()
for d in prefs.devices:d.use=d.type=='OPTIX'
bpy.context.window.scene=bpy.data.scenes['01_SUBMERSIBLE']
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_perspective='CAMERA'
            area.spaces.active.shading.type='MATERIAL'
            area.spaces.active.overlay.show_overlays=False
            area.spaces.active.region_3d.view_camera_zoom=-5
library['README']='V02: combat vessel redesign. v01 is preserved separately. Choose scenes 01,02,09,10,11,12 for vessel review. Enemies and environment unchanged. Blender preview, not Unity or VR verification.'
manifest={'version':'v02','status':'visual review, awaiting approval','source':INPUT.name,
          'changed':['01_SUBMERSIBLE_DS07','02_TURRET_SINGLE'],'collections':{}}
for name in ['01_SUBMERSIBLE_DS07','02_TURRET_SINGLE']:
    c=bpy.data.collections[name]
    manifest['collections'][name]={'objects':len(c.objects),'raw_mesh_triangles':sum(len(p.vertices)-2 for o in c.objects if o.type=='MESH' for p in o.data.polygons),'notes':dict(c.items())}
(OUT/'ArtReview_v02_Manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
guide=ROOT/'Docs/Blender_Combat_Vessel_v02.md'
if guide.exists():bpy.data.texts.new('V02 - Combat vessel review').write(guide.read_text(encoding='utf-8'))
bpy.ops.wm.save_as_mainfile(filepath=str(OUTPUT),compress=True)
print('V02 SAVED '+str(OUTPUT),flush=True)
if '--no-render' not in sys.argv:
    renders=['01_SUBMERSIBLE','02_COCKPIT','10_HULL_REAR','11_COMBAT_PROFILE','09_TURRET_DETAIL','07_OCEAN_MENU_LOOK','12_COMBAT_TOP','06_THE_DEPTHS']
    for name in renders:
        print('V02 RENDER '+name,flush=True)
        bpy.ops.render.render(write_still=True,scene=name)
print('V02 COMPLETE',flush=True)

"""Production cab, metres: X right, Y forward, Z up. Keeps existing game screen anchors.
Run Blender -b --python cab_premium.py -- <art folder> <preview folder>.
Rounded manufactured surfaces, real recesses, leather upholstery, hardware and UVs.
"""
import bpy, math, os, sys, json
from mathutils import Vector, Matrix
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import metro_kit as kit

OUT, PREVIEW = sys.argv[sys.argv.index('--') + 1:][:2]
os.makedirs(OUT, exist_ok=True)
os.makedirs(PREVIEW, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
m = kit.Materials('Cab', OUT)
M = {}
def material(key, color, metal=0, rough=.5, emission=None, texture=None):
    M[key] = m.add(key, color, metal, rough, emission=emission, texture=texture)
    return M[key]
material('DeskTop', (.055,.073,.085), .24,.43)
material('DeskEdge', (.025,.035,.045), .4,.3)
material('Cabinet', (.27,.29,.29), .34,.48)
material('Plate', (.028,.038,.043), .32,.45)
material('Bezel', (.011,.016,.02), .2,.3)
material('Screen', (.002,.008,.006), .02,.26)
material('Black', (.018,.021,.023), .08,.55)
material('Aluminium', (.45,.49,.51), .82,.28)
material('Ivory', (.61,.58,.48), .06,.48)
material('Seal', (.012,.014,.014), 0,.7)
material('Cyan', (.015,.3,.38), .12,.25, (.02,.65,.8,1.4))
material('SeatLeather', (.032,.037,.04), 0,.65, texture={'kind':'granite','color':[.06,.065,.07],'speck':[.035,.038,.04],'density':.2})
material('Floor', (.16,.15,.13), .05,.9, texture={'kind':'granite','color':[.22,.21,.19],'speck':[.15,.14,.12],'density':.28})
material('GaugeFace', (.75,.76,.69), 0,.6)
material('GaugeNeedle', (.65,.04,.025), .05,.4)
material('Warning', (.7,.48,.025), .1,.45)
material('Red', (.48,.025,.02), .08,.38)
material('Green', (.06,.42,.19), .1,.35)
OBJECTS=[]
def finish(obj, key, bevel=0):
    obj.data.materials.append(bpy.data.materials[M[key]])
    bpy.context.view_layer.objects.active=obj
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel:
        mod=obj.modifiers.new('Manufactured radii','BEVEL'); mod.width=bevel; mod.segments=4
        bpy.ops.object.modifier_apply(modifier=mod.name)
    for p in obj.data.polygons: p.use_smooth=True
    mod=obj.modifiers.new('Weighted surface normals','WEIGHTED_NORMAL'); mod.keep_sharp=True; mod.weight=50
    bpy.ops.object.modifier_apply(modifier=mod.name)
    # All exported components get UVs, including small hardware.
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=.015)
    bpy.ops.object.mode_set(mode='OBJECT')
    OBJECTS.append(obj)
    return obj
def box(name,loc,size,key,bevel=.01,rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o=bpy.context.object; o.name=name; o.dimensions=size
    finish(o,key,min(bevel,min(size)*.45))
    if rot: o.rotation_euler=rot
    return o
def cyl(name,loc,radius,depth,key,rot=None,vertices=32):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices,radius=radius,depth=depth,location=loc)
    o=bpy.context.object;o.name=name
    finish(o,key,min(.0025,depth*.2))
    if rot:o.rotation_euler=rot
    return o
def line(name,pts,key,radius=.003):
    curve=bpy.data.curves.new(name,'CURVE');curve.dimensions='3D';curve.bevel_depth=radius;curve.bevel_resolution=3
    spl=curve.splines.new('POLY');spl.points.add(len(pts)-1)
    for p,v in zip(spl.points,pts):p.co=(*v,1)
    o=bpy.data.objects.new(name,curve);bpy.context.collection.objects.link(o)
    bpy.context.view_layer.objects.active=o;o.select_set(True)
    bpy.ops.object.convert(target='MESH');o=bpy.context.object;finish(o,key);o.select_set(False)
    return o
def polygon(name,pts,z0,z1,key,bevel=.02):
    n=len(pts); verts=[(x,y,z) for z in (z0,z1) for x,y in pts]
    faces=[tuple(reversed(range(n))),tuple(range(n,n*2))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update()
    obj=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(obj)
    return finish(obj,key,bevel)
def screw(p,rot=None):
    o=cyl('Captive stainless screw',p,.0033,.0018,'Aluminium',rot,16)
    # The cross slot is real dark geometry, not painted flat dots.
    r=o.rotation_euler.to_matrix()
    for a in (0,math.pi/2):
        slot=box('Screw slot',Vector(p)+r@Vector((0,0,.001)),(.004,.0006,.0004),'Black',0)
        slot.rotation_euler=(r@Matrix.Rotation(a,3,'Z')).to_euler()

# Curved one-piece console with a concave knee cutout.
outline=[(-.77,.11),(-.66,.10),(-.49,.16),(-.30,.17),(-.10,.17),(-.06,.34),(.13,.34),(.29,.29),(.48,.14),(.67,.10),(.77,.15),(.79,.69),(.69,.81),(-.68,.81),(-.79,.69)]
polygon('Continuous moulded desktop',outline,.686,.744,'DeskTop',.025)
polygon('Soft front edge',outline,.655,.704,'DeskEdge',.023)
trim=[(x,y,.686) for x,y in outline[:10]]
line('Continuous cyan edge inlay',trim,'Cyan',.0025)
for sign in (-1,1):
    box('Sculpted equipment pedestal',(sign*.565,.52,.32),(.39,.49,.64),'Cabinet',.045)
    box('Recessed service hatch',(sign*.565,.268,.32),(.30,.013,.43),'DeskEdge',.014)
    box('Hatch insert',(sign*.565,.258,.32),(.28,.012,.41),'Cabinet',.012)
    box('Hatch pull',(sign*.565,.245,.45),(.075,.013,.013),'Aluminium',.004)
    for x in (-.11,.11):
        for z in (.16,.48):screw((sign*.565+x,.249,z),(math.pi/2,0,0))
    for k in range(7):box('Recessed ventilation slot',(sign*.565,.249,.20+k*.013),(.13,.004,.004),'Black',.001)
box('Footwell back bulkhead',(0,.74,.34),(.63,.08,.66),'Cabinet',.022)
box('Anti slip footrest',(0,.59,.08),(.53,.23,.045),'Black',.012, (math.radians(10),0,0))
for x in range(-5,6):box('Footrest rib',(x*.041,.59,.108),(.006,.20,.004),'Aluminium',.001)

# Three deeply recessed LCD housings. Screen coordinates deliberately unchanged.
R=Matrix.Rotation(math.radians(-40),3,'X')
N=Matrix.Rotation(math.radians(50),3,'X')
# Continuous sloped dash connects the LCDs to the desktop; no floating monitors.
cross=[(.705,.73),(.72,.797),(.944,1.093),(1.005,1.093),(1.005,.69)]
verts=[(x,y,z) for x in (-.77,.77) for y,z in cross]
n=len(cross)
faces=[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,i+n,(i+1)%n+n,(i+1)%n) for i in range(n)]
mesh=bpy.data.meshes.new('Integrated sloped dashboard');mesh.from_pydata(verts,[],faces);mesh.update()
o=bpy.data.objects.new('Integrated sloped dashboard',mesh);bpy.context.collection.objects.link(o);finish(o,'DeskTop',.017)
def sp(x,a,out=0): return Vector((x,.825+.643*a-.766*out,.945+.766*a+.643*out))
for i,x in enumerate((-.35,0,.35)):
    box('Instrument binnacle '+str(i),sp(x,0,-.026),(.341,.052,.218),'DeskTop',.019,R.to_euler())
    box('Rubber LCD gasket '+str(i),sp(x,0,.002),(.319,.009,.191),'Seal',.012,R.to_euler())
    box('LCD glass '+str(i),sp(x,0,.0045),(.300,.003,.170),'Screen',.005,R.to_euler())
    box('LCD sun visor '+str(i),sp(x,.111,.014),(.35,.055,.014),'DeskEdge',.006,R.to_euler())
    for dx in (-.157,.157):
        for dy in (-.09,.09):screw(sp(x+dx,dy,.008),N.to_euler())
    # Tiny tactile keys under the screen, outside the live text area.
    for k in range(5):box('LCD soft key',sp(x-.10+k*.05,-.105,.009),(.024,.008,.009),'Black',.003,R.to_euler())

# Original side layout, balanced about seat / central LCD X=0; all mounts flush with desktop.
# Central startup controls alone sit on a smoothly blended inclined riser.
STARTUP_P=Vector((0,.49,.805))
STARTUP_R=Matrix.Rotation(math.radians(20),3,'X')
top=[STARTUP_P+STARTUP_R@Vector((x,y,-.016)) for x,y in [(-.23,-.075),(.23,-.075),(.23,.125),(-.23,.125)]]
verts=[tuple(v) for v in top]+[(v.x,v.y,.738) for v in top]
faces=[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)]
mesh=bpy.data.meshes.new('Inclined central console');mesh.from_pydata(verts,[],faces);mesh.update()
obj=bpy.data.objects.new('Central console integrated riser',mesh);bpy.context.collection.objects.link(obj)
finish(obj,'DeskTop',.010)
box('Central console inset face',STARTUP_P+STARTUP_R@Vector((0,.025,-.0145)),(.446,.184,.005),'Plate',.004,STARTUP_R.to_euler())
for x in (-.208,.208):
    for y in (-.05,.10):screw(STARTUP_P+STARTUP_R@Vector((x,y,-.010)),STARTUP_R.to_euler())
ROW_ANGLE=math.radians(38)
ROW_DX=.11*math.cos(ROW_ANGLE)
ROW_DY=.11*math.sin(ROW_ANGLE)
MOUNTS=[('open_left',-.38-ROW_DX,.40-ROW_DY,.025),('close_left',-.38,.40,.025),('reserve',-.38+ROW_DX,.40+ROW_DY,.016),
        ('power',-.13,.49,.030),('circuits',0,.49,.030),('ready',.13,.49,.030),
        ('shock',.38-ROW_DX,.40+ROW_DY,.052),('horn',.38,.40,.035),('informant',.38+ROW_DX,.40-ROW_DY,.028)]
def inside_desk(p):
    odd=False
    for a,b in zip(outline,outline[1:]+outline[:1]):
        if ((a[1]>p[1])!=(b[1]>p[1])) and p[0] < (b[0]-a[0])*(p[1]-a[1])/(b[1]-a[1])+a[0]:odd=not odd
    return odd
for name,x,y,radius in MOUNTS:
    assert all(inside_desk((x+radius*math.cos(a),y+radius*math.sin(a))) for a in [k*math.pi/32 for k in range(64)]), name+' extends beyond the desktop'
    print('[CabFit] Flush mount inside desk:',name)
# Nonfunctional reserve toggle beside the original left door controls.
q=Vector((-.38+ROW_DX,.40+ROW_DY,.753));r=Matrix.Rotation(ROW_ANGLE,3,'Z')
cyl('Reserve toggle locknut',q,.013,.005,'Aluminium',r.to_euler(),6)
cyl('Reserve toggle seal',q+Vector((0,0,.004)),.009,.004,'Black',r.to_euler())
toggle_r=r@Matrix.Rotation(math.radians(24),3,'X')
cyl('Reserve toggle stem',q+toggle_r@Vector((0,0,.017)),.0035,.027,'Aluminium',toggle_r.to_euler(),20)
cyl('Reserve toggle grip',q+toggle_r@Vector((0,0,.031)),.005,.015,'Black',toggle_r.to_euler(),24)

# Gauge pair on the outer right cheek.
G=N
for a in (-.05,.055):
    p=sp(.655,a,.006)
    cyl('Machined gauge rim',p,.040,.013,'Aluminium',G.to_euler())
    cyl('Gauge rubber seal',p+G@Vector((0,0,.008)),.036,.004,'Black',G.to_euler())
    cyl('Ivory gauge dial',p+G@Vector((0,0,.011)),.032,.002,'GaugeFace',G.to_euler())
    for k in range(17):
        angle=math.radians(-130+k*260/16)
        q=Vector((math.sin(angle)*.027,math.cos(angle)*.027,.013))
        tick=box('Gauge graduation',p+G@q,(.001,.004,.0005),'Black',0)
        tick.rotation_euler=(G@Matrix.Rotation(-angle,3,'Z')).to_euler()
    needle=box('Gauge needle',p+G@Vector((.006,.007,.015)),(.002,.035,.001),'GaugeNeedle',.0004)
    needle.rotation_euler=(G@Matrix.Rotation(-.65,3,'Z')).to_euler()

# Left flank equipment, grille and phone handset.
box('Radio handset cradle',(-.63,.63,.772),(.10,.18,.026),'Black',.01)
for y in (.57,.68):box('Handset earpiece',(-.63,y,.802),(.064,.049,.04),'Seal',.016)
box('Handset grip',(-.63,.624,.81),(.035,.12,.023),'Black',.01)
coil=[]
for k in range(190):
    t=k/189;coil.append((-.68+.008*math.cos(t*math.pi*32),.61-t*.18,.77-.12*t+.008*math.sin(t*math.pi*32)))
line('Coiled handset lead',coil,'Black',.002)
for i in range(8):box('Speaker grille slit',(-.58+i*.014,.73,.753),(.004,.065,.003),'Black',.001)
box('Controller mounting boot',(-.19,.27,.754),(.13,.19,.025),'Seal',.012)
for i in range(5):box('Controller gaiter fold',(-.19,.27,.77+i*.006),(.10-i*.011,.14-i*.01,.008),'Black',.004)

# Real upholstered seat: contoured multi-piece pads, piping, arms and suspension.
box('Seat suspension base',(0,-.10,.15),(.36,.34,.15),'Black',.023)
for x in (-.16,.16):box('Seat rail',(x,-.09,.07),(.04,.5,.04),'Aluminium',.008)
cyl('Seat pedestal',(0,-.10,.29),.065,.20,'Aluminium')
box('Seat pan',(0,-.09,.43),(.51,.48,.10),'Black',.035)
box('Leather cushion',(0,-.09,.50),(.48,.45,.13),'SeatLeather',.055)
for x in (-.175,.175):box('Seat side bolster',(x,-.08,.55),(.12,.42,.10),'SeatLeather',.045)
back=box('Contoured backrest',(0,-.34,.83),(.46,.14,.63),'SeatLeather',.06,(math.radians(-8),0,0))
box('Headrest',(0,-.40,1.19),(.30,.13,.20),'SeatLeather',.055,(math.radians(-8),0,0))
for z in (.68,.79,.90,1.01):
    line('Stitched backrest seam',[(-.13,-.419-(z-.83)*.14,z),(.13,-.419-(z-.83)*.14,z)],'Cabinet',.0008)
for sign in (-1,1):
    box('Armrest support',(sign*.28,-.17,.63),(.03,.05,.30),'Aluminium',.009)
    box('Padded armrest',(sign*.28,-.10,.77),(.085,.33,.075),'SeatLeather',.032)

# Architectural interior around clear window openings; no glass polygon across view.
box('Cab nonslip floor',(0,.10,-.018),(1.63,1.85,.035),'Floor',.01)
box('Rear wall',(0,-.82,1.04),(1.68,.065,2.12),'Ivory',.025)
box('Ceiling liner',(0,.08,2.08),(1.68,1.86,.06),'Ivory',.025)
for sign in (-1,1):
    x=sign*.81
    box('Side lower panel',(x,.10,.43),(.06,1.84,.86),'Ivory',.023)
    box('Side upper liner',(x,.10,1.99),(.06,1.84,.20),'Ivory',.022)
    for y in (-.68,.88):
        box('Side window pillar',(x,y,1.38),(.065,.14,1.12),'Ivory',.025)
    # Aperture perimeter rubber moulding.
    pts=[(x-sign*.035,-.59,.90),(x-sign*.035,.79,.90),(x-sign*.035,.79,1.87),(x-sign*.035,-.59,1.87),(x-sign*.035,-.59,.90)]
    line('Side window rubber seal',pts,'Seal',.012)
    box('Windscreen pillar',(sign*.735,.98,1.47),(.105,.09,1.15),'Ivory',.025)
    line('Windscreen side seal',[(sign*.676,.939,.96),(sign*.676,.939,1.96)],'Seal',.013)
    box('Door grab handle',(sign*.745,-.47,1.12),(.025,.24,.025),'Aluminium',.01)
    for y in (-.58,-.36):box('Handle bracket',(sign*.77,y,1.12),(.065,.025,.025),'Aluminium',.007)
box('Windscreen upper header',(0,.98,2.0),(1.56,.09,.18),'Ivory',.025)
line('Windscreen top seal',[(-.67,.937,1.91),(.67,.937,1.91)],'Seal',.011)
line('Windscreen sill seal',[(-.68,.94,1.09),(.68,.94,1.09)],'Seal',.011)
# Wiper rests at the edge, preserving forward visibility.
line('Windscreen wiper arm',[(.57,1.003,1.1),(.61,1.003,1.43),(.48,1.003,1.64)],'Black',.006)
line('Windscreen wiper blade',[(.39,1.005,1.40),(.62,1.005,1.78)],'Seal',.009)
box('Ceiling light surround',(0,.18,2.032),(.53,.15,.022),'Aluminium',.009)
box('Ceiling light diffuser',(0,.18,2.018),(.48,.11,.014),'Ivory',.006)
# Fire extinguisher against rear left, clamps and safety hardware.
cyl('Extinguisher cylinder',(-.66,-.65,1.23),.055,.35,'Red')
box('Extinguisher safety label',(-.66,-.592,1.24),(.07,.003,.13),'GaugeFace',.004)
for z in (1.13,1.34):cyl('Extinguisher bracket',(-.66,-.65,z),.059,.014,'Black')
box('Extinguisher valve',(-.66,-.65,1.44),(.09,.025,.025),'Black',.006)

# Merge all static parts by material to keep draw calls bounded. Preserve accurate normals.
bpy.ops.object.select_all(action='DESELECT')
for obj in OBJECTS:obj.select_set(True)
bpy.context.view_layer.objects.active=OBJECTS[0]
bpy.ops.object.join();obj=bpy.context.object;obj.name='CabConsole'
# Shared materials can occupy duplicate slots after joining; remap them.
slots=list(obj.data.materials);unique=[];remap={}
for i,mat in enumerate(slots):
    if mat not in unique:unique.append(mat)
    remap[i]=unique.index(mat)
indices=[remap[p.material_index] for p in obj.data.polygons]
obj.data.materials.clear()
for mat in unique:obj.data.materials.append(mat)
for p,i in zip(obj.data.polygons,indices):p.material_index=i
tris=sum(len(p.vertices)-2 for p in obj.data.polygons)
kit.export_station('CabConsole',[obj],OUT,{'key':'CabConsole','revision':'premium-2026-11-30'},m)
os.replace(os.path.join(OUT,'station.json'),os.path.join(OUT,'console.json'))

scene=bpy.context.scene
scene.render.engine='CYCLES';scene.cycles.samples=24
scene.world=bpy.data.worlds.new('Studio');scene.world.use_nodes=True
scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.15,.19,.23,1)
scene.world.node_tree.nodes['Background'].inputs[1].default_value=.45
for loc,energy,size in [((0,-.1,2.9),170,2),((-.2,-1.7,1.8),140,2),((.4,2,2.6),260,2)]:
    d=bpy.data.lights.new('Softbox','AREA');d.energy=energy;d.shape='DISK';d.size=size
    o=bpy.data.objects.new('Softbox',d);bpy.context.collection.objects.link(o);o.location=loc
    o.rotation_euler=(Vector((0,.3,.7))-o.location).to_track_quat('-Z','Y').to_euler()
camdata=bpy.data.cameras.new('Driver preview');cam=bpy.data.objects.new('Driver preview',camdata);bpy.context.collection.objects.link(cam);scene.camera=cam
scene.render.resolution_x=1400;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
for name,loc,target,lens in [('driver',(0,-.04,1.22),(0,.61,.85),19),('overview',(.15,-.60,1.78),(0,.28,.60),22)]:
    cam.location=loc;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();camdata.lens=lens
    scene.render.filepath=os.path.join(PREVIEW,name+'.png')
    if '--no-render' not in sys.argv:bpy.ops.render.render(write_still=True)
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(os.path.dirname(__file__),'CabConsole.blend'))
print('[PremiumCab] triangles:',tris,'materials:',len(unique))

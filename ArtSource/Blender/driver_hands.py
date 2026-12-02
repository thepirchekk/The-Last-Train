"""Detailed anatomical work gloves. Metres; X right, Y forward, Z dorsal.
Four continuous meshes: left/right pointing and grip, with hollow cuffs and no sleeves.
blender -b --python driver_hands.py -- <Unity Hands folder> <preview folder>
"""
import bpy, bmesh, math, os, sys, json
import numpy as np
from mathutils import Vector
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import metro_kit as kit
args=sys.argv[sys.argv.index('--')+1:]
OUT,PREVIEW=args[:2]
if PREVIEW.lower().endswith('.png'): PREVIEW=os.path.dirname(os.path.abspath(PREVIEW))
os.makedirs(OUT,exist_ok=True);os.makedirs(PREVIEW,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
m=kit.Materials('Hands',OUT)

# Seamless colour and normal textures: suede pores and crossed cotton yarns.
def texture(key,color,cotton=False):
    n=512;rng=np.random.default_rng(524 if cotton else 118)
    y,x=np.mgrid[0:n,0:n]/n
    fine=rng.normal(0,1,(n,n))
    if cotton:
        warp=np.cos(2*np.pi*48*x);weft=np.cos(2*np.pi*48*y)
        over=np.sin(2*np.pi*24*x)*np.sin(2*np.pi*24*y)
        height=.32*warp+.32*weft+.12*over+.04*fine
        tint=.92+.07*warp+.05*weft+.018*fine
    else:
        height=.07*fine+.09*np.sin(2*np.pi*(9*x+13*y))+.05*np.sin(2*np.pi*(17*x-11*y))
        tint=.94+.045*fine+.045*np.sin(2*np.pi*(3*x+2*y))
    rgb=np.clip(np.array(color)*tint[...,None],0,1)
    dx=(np.roll(height,-1,1)-np.roll(height,1,1))*.65
    dy=(np.roll(height,-1,0)-np.roll(height,1,0))*.65
    normal=np.stack((-dx,-dy,np.ones_like(dx)),axis=-1)
    normal=normal/np.linalg.norm(normal,axis=-1,keepdims=True)*.5+.5
    for suffix,data in [('',rgb),('_N',normal)]:
        im=bpy.data.images.new('T_Hands_'+key+suffix,n,n)
        if suffix:im.colorspace_settings.name='Non-Color'
        im.pixels=np.concatenate((data,np.ones((n,n,1))),axis=-1).astype('float32').ravel()
        im.filepath_raw=os.path.join(OUT,im.name+'.png');im.file_format='PNG';im.save()
    matname=m.add(key,color,0,.85 if cotton else .72)
    mat=bpy.data.materials[matname];nodes=mat.node_tree.nodes;links=mat.node_tree.links
    tex=nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images['T_Hands_'+key]
    links.new(tex.outputs['Color'],nodes.get('Principled BSDF').inputs['Base Color'])
    nt=nodes.new('ShaderNodeTexImage');nt.image=bpy.data.images['T_Hands_'+key+'_N']
    nm=nodes.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=.35
    links.new(nt.outputs['Color'],nm.inputs['Color']);links.new(nm.outputs['Normal'],nodes.get('Principled BSDF').inputs['Normal'])
    m.specs[matname]['color']=[1,1,1];m.specs[matname]['texture']='T_Hands_'+key+'.png'
    m.specs[matname]['normal']='T_Hands_'+key+'_N.png';m.specs[matname]['normalStrength']=.35
    return mat
LEATHER=texture('Suede',(.27,.205,.045))
COTTON=texture('Cotton',(.43,.425,.38),True)
THREAD=bpy.data.materials[m.add('Stitch',(.68,.62,.40),0,.8)]
DARK=bpy.data.materials[m.add('CuffInside',(.075,.068,.05),0,.95)]
PARTS=[]

def mesh_object(name,verts,faces):
    me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update()
    obj=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(obj);PARTS.append(obj)
    return obj

def catmull(points,steps=9):
    p=[Vector(points[0])]+list(map(Vector,points))+[Vector(points[-1])];out=[]
    for i in range(1,len(p)-2):
        a,b,c,d=p[i-1:i+3]
        for j in range(steps):
            t=j/steps
            out.append(.5*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t))
    out.append(Vector(points[-1]));return out

def swept(name,points,radius):
    path=catmull(points);verts=[];faces=[];sides=16
    for j,p in enumerate(path):
        t=j/(len(path)-1)
        tangent=(path[min(j+1,len(path)-1)]-path[max(j-1,0)]).normalized()
        u=Vector((1,0,0));u=(u-tangent*u.dot(tangent)).normalized();v=tangent.cross(u).normalized()
        r=radius*(1-.24*t)
        # Soft joint bulges and narrow flex creases instead of cylindrical phalanges.
        for knot in (.37,.69):
            r+=radius*.09*math.exp(-((t-knot)/.06)**2)
            r-=radius*.045*math.exp(-((t-knot-.035)/.014)**2)
        for k in range(sides):
            a=2*math.pi*k/sides
            q=p+u*(math.cos(a)*r)+v*(math.sin(a)*r*.91)
            verts.append(tuple(q))
    # Rounded distal cap formed from shrinking rings, not overlapping spheres.
    tangent=(path[-1]-path[-2]).normalized();u=Vector((1,0,0));u=(u-tangent*u.dot(tangent)).normalized();v=tangent.cross(u).normalized()
    for j in range(1,6):
        angle=j*math.pi/12;r=radius*.76*math.cos(angle);p=path[-1]+tangent*(radius*.76*math.sin(angle))
        for k in range(sides):
            a=2*math.pi*k/sides;verts.append(tuple(p+u*math.cos(a)*r+v*math.sin(a)*r*.91))
    rings=len(verts)//sides
    for j in range(rings-1):
        for k in range(sides):faces.append((j*sides+k,j*sides+(k+1)%sides,(j+1)*sides+(k+1)%sides,(j+1)*sides+k))
    faces.extend([tuple(reversed(range(sides))),tuple(range((rings-1)*sides,rings*sides))])
    return mesh_object(name,verts,faces)

def palm():
    # Nonuniform anatomical sections: narrow wrist, thenar eminence and knuckle arch.
    profiles=[(-.084,.024,.012,.003),(-.069,.027,.014,.004),(-.049,.031,.016,.005),
              (-.026,.038,.018,.006),(-.003,.041,.018,.009),(.013,.039,.016,.010),(.023,.031,.012,.008)]
    verts=[];faces=[];sides=40
    # Interpolate the rings smoothly to avoid faceting around the knuckle ridge.
    prof=catmull([Vector(p) for p in profiles],6) if False else profiles
    for y,w,h,z in prof:
        for k in range(sides):
            a=k*2*math.pi/sides
            x=-.003+w*math.cos(a)
            # Gentle dorsal tendons and leather folds on the palm.
            dorsal=max(0,math.sin(a))
            ridge=.0014*math.cos((x+.003)*190)*math.exp(-((y+.012)/.04)**2)*dorsal
            verts.append((x,y,z+h*math.sin(a)+ridge))
    for j in range(len(prof)-1):
        for k in range(sides):faces.append((j*sides+k,j*sides+(k+1)%sides,(j+1)*sides+(k+1)%sides,(j+1)*sides+k))
    faces.extend([tuple(reversed(range(sides))),tuple(range((len(prof)-1)*sides,len(prof)*sides))])
    return mesh_object('Anatomical palm',verts,faces)

def curved(base,lengths,angles,spread=0):
    result=[Vector(base)];angle=0
    for length,delta in zip(lengths,angles):
        angle+=math.radians(delta);result.append(result[-1]+Vector((math.sin(spread)*math.cos(angle),math.cos(spread)*math.cos(angle),-math.sin(angle)))*length)
    return result

def seam(points,mat=THREAD,radius=.00034):
    data=bpy.data.curves.new('Double lockstitch','CURVE');data.dimensions='3D';data.bevel_depth=radius;data.bevel_resolution=2
    spline=data.splines.new('POLY');spline.points.add(len(points)-1)
    for p,q in zip(spline.points,points):p.co=(*q,1)
    o=bpy.data.objects.new('Tailored seam',data);bpy.context.collection.objects.link(o)
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.convert(target='MESH')
    o=bpy.context.object;o.data.materials.append(mat);PARTS.append(o)
    return o

def uv(obj):
    bm=bmesh.new();bm.from_mesh(obj.data);bm.normal_update();layer=bm.loops.layers.uv.verify()
    for f in bm.faces:
        axis=max(range(3),key=lambda a:abs(f.normal[a]))
        axes=[a for a in range(3) if a!=axis]
        for loop in f.loops:loop[layer].uv=(loop.vert.co[axes[0]]*30,loop.vert.co[axes[1]]*30)
    bm.to_mesh(obj.data);bm.free()

def on_surface(hand,p,offset=.0004):
    hit,q,normal,index=hand.ray_cast(Vector((p[0],p[1],.13)),Vector((0,0,-1)),distance=.30)
    if not hit: raise RuntimeError('Tailoring outside glove surface: '+str(p))
    return tuple(q+normal*offset)

def dorsal_panel(hand):
    # A separately tailored panel with a smooth explicit edge, not a jagged per-triangle material mask.
    outline=[(-.022,-.070,0),(.017,-.070,0),(.024,-.047,0),(.025,-.022,0),(.019,-.008,0),
             (.002,-.004,0),(-.023,-.004,0),(-.034,-.019,0),(-.031,-.045,0)]
    loop=catmull(outline[-1:]+outline+outline[:2],6)[6:-6]
    if (loop[-1]-loop[0]).length<1e-5:loop=loop[:-1]
    center=Vector((-.004,-.038,0));verts=[];faces=[];n=len(loop)
    for j in range(1,10):
        for p in loop:verts.append(on_surface(hand,center+(p-center)*(j/9)))
    for j in range(8):
        for k in range(n):faces.append((j*n+k,(j+1)*n+k,(j+1)*n+(k+1)%n,j*n+(k+1)%n))
    faces.append(tuple(range(n)))
    cloth=mesh_object('Tailored cotton dorsal panel',verts,faces);cloth.data.materials.append(COTTON);uv(cloth)
    for scale in (.95,.89):
        seam([on_surface(hand,center+(p-center)*scale,.0009) for p in loop],THREAD,.00022)

def cuff():
    # Open oval cuff with a rolled lip and dark visible inside; no arm mesh.
    verts=[];faces=[];sides=48
    profiles=[(-.078,.026,.016),(-.093,.030,.019),(-.108,.032,.020),(-.109,.028,.016),(-.092,.025,.014),(-.078,.022,.012)]
    for y,w,h in profiles:
        for k in range(sides):
            a=2*math.pi*k/sides
            ripple=.0007*math.sin(7*a)
            verts.append((w*math.cos(a)+ripple,y,.004+h*math.sin(a)))
    for j in range(len(profiles)):
        for k in range(sides):faces.append((j*sides+k,j*sides+(k+1)%sides,((j+1)%len(profiles))*sides+(k+1)%sides,((j+1)%len(profiles))*sides+k))
    o=mesh_object('Short open glove cuff',verts,faces)
    o.data.materials.append(COTTON);o.data.materials.append(DARK)
    for p in o.data.polygons:p.material_index=1 if p.index//sides in (3,4) else 0
    sub=o.modifiers.new('Soft folded cuff','SUBSURF');sub.levels=1
    bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=sub.name)
    seam([(math.cos(a)*.030,-.103,.004+math.sin(a)*.0185) for a in np.linspace(0,2*math.pi,100)],COTTON,.0011)
    seam([(math.cos(a)*.0285,-.094,.004+math.sin(a)*.017) for a in np.linspace(0,2*math.pi,100)])
    uv(o)

def build(pose):
    PARTS.clear();palm()
    finger_paths={}
    fingers=[('Index',.025,.014,.0103,(.033,.025,.022)),('Middle',.003,.018,.0105,(.035,.025,.022)),
             ('Ring',-.018,.013,.0099,(.033,.023,.021)),('Little',-.037,.003,.0089,(.027,.020,.018))]
    for name,x,y,r,lengths in fingers:
        if pose=='Point' and name=='Index':path=[(x,y,.012),(.025,.047,.009),(.0245,.073,.002),(.024,.094,-.004)]
        else:path=curved((x,y,.011),lengths,(48,80,55), math.radians(-4 if name=='Little' else 0))
        finger_paths[name]=catmull(path);swept(name+' shaped finger',path,r)
    if pose=='Point':thumb=[(.030,-.049,-.002),(.047,-.029,-.007),(.051,-.005,-.020),(.035,.014,-.028)]
    else:thumb=[(.030,-.044,-.002),(.041,-.019,-.012),(.033,.010,-.030),(.009,.018,-.037)]
    swept('Thenar pad and thumb web',[(.012,-.058,-.003),(.025,-.044,-.006),(.032,-.027,-.010)],.017)
    swept('Opposable thumb and thenar web',thumb,.0127)
    # Join skin volumes and remesh once, producing a continuous silhouette at the finger webs.
    bpy.ops.object.select_all(action='DESELECT')
    for o in PARTS:o.select_set(True)
    bpy.context.view_layer.objects.active=PARTS[0];bpy.ops.object.join();hand=bpy.context.object
    bm=bmesh.new();bm.from_mesh(hand.data);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(hand.data);bm.free()
    mod=hand.modifiers.new('Unified glove topology','REMESH');mod.mode='VOXEL';mod.voxel_size=.00105
    bpy.ops.object.modifier_apply(modifier=mod.name)
    smooth=hand.modifiers.new('Soft glove forms','SMOOTH');smooth.factor=.42;smooth.iterations=3
    bpy.ops.object.modifier_apply(modifier=smooth.name)
    dec=hand.modifiers.new('VR topology','DECIMATE');dec.ratio=.38;bpy.ops.object.modifier_apply(modifier=dec.name)
    hand.data.materials.clear();hand.data.materials.append(LEATHER)
    for face in hand.data.polygons:
        face.material_index=0
        face.use_smooth=True
    uv(hand)
    PARTS.clear();PARTS.append(hand)
    cuff()
    dorsal_panel(hand)
    # Leather creases on the flexing fingers follow the joints rather than bands of rigid cylinders.
    for name,path in finger_paths.items():
        if pose=='Point' and name=='Index':
            for t in (.38,.66):
                p=path[int(t*(len(path)-1))]
                seam([on_surface(hand,(p.x+dx,p.y+.0005*math.cos(dx*220),0),.00025) for dx in np.linspace(-.006,.006,10)],LEATHER,.00035)
            for side in (-1,1):
                stitch=[]
                for p in path[7:-4]:
                    stitch.append(on_surface(hand,(p.x+side*.0055,p.y,0),.0004))
                seam(stitch,THREAD,.00016)
    bpy.ops.object.select_all(action='DESELECT')
    for o in PARTS:o.select_set(True)
    bpy.context.view_layer.objects.active=hand;bpy.ops.object.join();hand=bpy.context.object
    hand.name='HandLeft_'+pose
    for face in hand.data.polygons:face.use_smooth=True
    # Collapse duplicate material slots after sewing joins.
    old=list(hand.data.materials);unique=[];indices=[]
    for mat in old:
        if mat not in unique:unique.append(mat)
        indices.append(unique.index(mat))
    ids=[indices[p.material_index] for p in hand.data.polygons]
    hand.data.materials.clear()
    for mat in unique:hand.data.materials.append(mat)
    for p,i in zip(hand.data.polygons,ids):p.material_index=i
    return hand

def mirror(obj):
    o=obj.copy();o.data=obj.data.copy();bpy.context.collection.objects.link(o);o.scale.x=-1
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(o.data);bm.free()
    o.name=obj.name.replace('Left','Right');return o

point=build('Point');fist=build('Fist');objects=[point,fist,mirror(point),mirror(fist)]
kit.export_station('DriverHands',objects,OUT,{'key':'DriverHands','revision':'anatomical-gloves-2026-11-30','indexTip':[.024,-.004,.094]},m)
os.replace(os.path.join(OUT,'station.json'),os.path.join(OUT,'hands.json'))
for o in objects:print('[Glove]',o.name,sum(len(p.vertices)-2 for p in o.data.polygons),'triangles')
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=32
scene.world=bpy.data.worlds.new('Studio');scene.world.use_nodes=True
scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.25,.28,.30,1)
scene.world.node_tree.nodes['Background'].inputs[1].default_value=.6
for loc,energy,size in [((.18,-.05,.30),13,.30),((-.2,.18,.1),8,.22),((0,-.25,-.12),7,.25)]:
    data=bpy.data.lights.new('Softbox','AREA');data.energy=energy;data.shape='DISK';data.size=size
    ob=bpy.data.objects.new('Softbox',data);bpy.context.collection.objects.link(ob);ob.location=loc
    ob.rotation_euler=(-ob.location).to_track_quat('-Z','Y').to_euler()
cam=bpy.data.objects.new('Camera',bpy.data.cameras.new('Camera'));bpy.context.collection.objects.link(cam);scene.camera=cam;cam.data.lens=55
scene.render.resolution_x=1200;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
for name,pose,loc,target in [('point',point,(.18,.21,.24),(0,-.005,0)),('fist',fist,(.18,.17,.17),(0,-.025,-.012)),('palm',point,(-.16,.18,-.22),(0,-.005,0))]:
    for o in objects:o.hide_render=o!=pose
    cam.location=loc;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
    scene.render.filepath=os.path.join(PREVIEW,name+'.png');bpy.ops.render.render(write_still=True)
for o in objects:o.hide_render=o.name.startswith('HandRight') or o.name.endswith('Fist')
bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=os.path.join(os.path.dirname(__file__),'DriverHands.blend'))

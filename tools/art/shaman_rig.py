"""Bind three original studies to the TribalFigure skeleton and two hinged cloth panels."""
from pathlib import Path
from math import sin, cos, radians
from mathutils import Vector, Matrix
import bpy
import sys
import json
import struct

sys.path.insert(0, str(Path(__file__).parent))
import pigment as art

# (joint, parent, right, up, forward). Keep the order in TribalFigure.Joint.
BONES = [
    ('Hip', None, 0,487,0),('Chest','Hip',0,624,0),('Head','Chest',0,815,8),
    ('LeftArm','Chest',-147,758,0),('LeftElbow','LeftArm',-191,601,-16),('LeftHand','LeftElbow',-203,468,15),
    ('RightArm','Chest',147,758,0),('RightElbow','RightArm',191,601,-16),('RightHand','RightElbow',203,468,15),
    ('LeftLeg','Hip',-71,469,0),('LeftKnee','LeftLeg',-89,279,22),('LeftFoot','LeftKnee',-101,79,-6),
    ('RightLeg','Hip',71,469,0),('RightKnee','RightLeg',89,279,22),('RightFoot','RightKnee',101,79,-6),
    ('RightEquipment','RightHand',203,455,33),
    ('FrontDrape','Hip',0,398,112),('BackDrape','Hip',0,398,-110),
    ('FrontHem','FrontDrape',0,285,136),('BackHem','BackDrape',0,285,-132),
    ('FanLeft','Head',-62,953,-69),('FanTop','Head',0,995,-69),
    ('FanRight','Head',62,953,-69),('LocksLeft','Head',-69,925,-40),('LocksRight','Head',69,925,-40)
]
REST = {name: Vector((x,h,z)) for name,parent,x,h,z in BONES}
INDEX = {bone[0]:i for i,bone in enumerate(BONES)}
MAX_VERTICES = 65535
# The game cache contains one interleaved vertex buffer, indices and the
# original compressed albedo. All three characters use a single draw call.
VERTEX = struct.Struct('<3f3f2f4B4B4B')


def fade(x,low,high):
    a=art.clamp((x-low)/(high-low))
    return a*a*(3-2*a)


def normalize(weights):
    items=sorted(((k,v) for k,v in weights.items() if v>0.0002), key=lambda pair:(-pair[1],pair[0]))[:4]
    total=sum(v for k,v in items)
    return {k:v/total for k,v in items}


def rig():
    arm=bpy.data.armatures.new("Shaman")
    rig=bpy.data.objects.new('Performance rig',arm)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active=rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    for name,parent,x,h,z in BONES:
        bone=arm.edit_bones.new(name)
        bone.head=art.xyz((x,h,z))
        bone.tail=art.xyz((x,h+(165 if name=='Head' else 75),z))
        if parent:
            bone.parent=arm.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')
    arm.display_type='STICK'
    rig.select_set(False)
    return rig


def bind(obj,armature,weights):
    obj.parent=armature
    groups={n:obj.vertex_groups.new(name=n) for n in INDEX if any(n in w for w in weights)}
    for i,weight in enumerate(weights):
        for name,value in weight.items():
            groups[name].add([i],value,'REPLACE')
    modifier=obj.modifiers.new('Follow skeleton',type='ARMATURE')
    modifier.object=armature


def pack_weights(vertex,obj):
    pairs=sorted(((INDEX[obj.vertex_groups[g.group].name],g.weight) for g in vertex.groups),key=lambda p:-p[1])
    if not 1<=len(pairs)<=4: raise ValueError("Weights are missing or over budget")
    pairs.extend([(0,0)]*(4-len(pairs)))
    ids=[b for b,w in pairs]
    weights=[round(w*255) for b,w in pairs]
    weights[0]+=255-sum(weights)
    return [bone if weight else 0 for bone,weight in zip(ids,weights)],weights


def serialize(path,parts,albedo,expressions=None):
    # Cache the imported geometry once, independent of importer availability on the player's PC.
    # Retain true split normals on UV boundaries. The UV seams share identical skin weights.
    vertices={}
    indices=[]
    for obj in parts:
        data=obj.data
        data.calc_loop_triangles()
        colors=data.color_attributes.get('Pigment')
        uv=data.uv_layers.active
        finish=art.finish(obj) if colors else 0
        weights=[pack_weights(v,obj) for v in data.vertices]
        for tri in data.loop_triangles:
            for loop in tri.loops:
                i=data.loops[loop].vertex_index
                x,y,z=data.vertices[i].co
                a,b,c=data.corner_normals[loop].vector
                px=(x,z,-y)
                normal=Vector((a,c,-b))
                # Some very small imported faces have near-zero custom normals.
                # Avoid invalid lighting, including on standalone GLB imports.
                if normal.length_squared<1e-10:
                    normal=Vector((0,1,0))
                normal.normalize()
                nx=tuple(normal)
                if colors:
                    def encode(q):
                        return round(255*art.clamp(q*12.92 if q<.0031308 else 1.055*(max(q,0)**(1/2.4))-.055))
                    colour=[encode(q) for q in colors.data[i].color[:3]]+[0 if obj.get("light") else 255]
                    tex=art.swatch(finish,px)
                else:
                    colour=[255,255,255,0]
                    tex=uv.data[loop].uv[:]
                ids,skin=weights[i]
                value=VERTEX.pack(*px,*nx,*tex,*colour,*ids,*skin)
                index=vertices.setdefault(value,len(vertices))
                if expressions is not None and index>=expressions.vertex_count:
                    expressions.capture(obj,i,index)
                indices.append(index)
    if len(vertices)>MAX_VERTICES:
        raise ValueError('More than 65535 vertices')
    with path.open('wb') as out:
        out.write(struct.pack('<4sIII',b'RED1',len(vertices),len(indices),len(albedo)))
        out.writelines(vertices)
        out.write(struct.pack('<'+str(len(indices))+'H',*indices))
        out.write(albedo)
    print("Baked",path.name,len(vertices),"vertices",len(indices)//3,"triangles",path.stat().st_size,"bytes")


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    art.MATERIALS.clear()
    art.PARTS.clear()


def unwrap(path):
    data=path.read_bytes()
    size,=struct.unpack_from('<I',data,12)
    doc=json.loads(data[20:20+size])
    image,=doc['images']
    view=doc['bufferViews'][image['bufferView']]
    offset=size+28+view.get('byteOffset',0)
    pixels=data[offset:offset+view['byteLength']]
    if not pixels.startswith((b'\x89PNG',b'\xff\xd8')):
        raise ValueError("Expected a single embedded PNG or JPEG albedo")
    return pixels


def height(h):
    # Map the neutral A pose to the existing shaman's hips, rib, chin and crown.
    anchors=[(0,3),(74,79),(366,279),(584,469),(656,526),(714,583),
             (846,758),(907,815),(1260,1126)]
    for (a,x),(b,y) in zip(anchors,anchors[1:]):
        if h<=b: return x+(y-x)*(h-a)/(b-a)
    return anchors[-1][1]


def fit_arm(p,tripo):
    x,h,d=p
    side='Right' if x>=0 else 'Left'
    source=Vector((abs(x),h,d))
    shoulder=Vector((118,846,0))
    elbow=Vector((203,718,-5))
    wrist=Vector((287,594,25 if tripo else 8))
    def segment(a,b,i,j):
        axis=b-a
        t=(source-a).dot(axis)/axis.length_squared
        target=REST[j]-REST[i]
        rel=axis.rotation_difference(target)@(source-a-t*axis)
        return REST[i]+target*t+rel,t
    up,s=segment(shoulder,elbow,'RightArm','RightElbow')
    low,t=segment(elbow,wrist,'RightElbow','RightHand')
    lower=fade(s,.72,1.23)
    hand=fade(t,.80,1.09)
    q=up.lerp(low,lower)
    # A relaxed, almost open left hand. Curl the right fingers below the grip.
    if t>.98:
        w=fade(t,.98,1.66)
        q.y+=max(0,t-1)*49
        q.x+=w*16
        q.z+=w*23
        if x>0:
            q.z=art.blend(q.z,50+6*art.clamp(q.z/56),w)
            q.x=art.blend(q.x,203+(q.x-213)*.52,w)
            if q.y<447:
                theta=min(2.86,(447-q.y)*.047)
                radius=21+.38*(q.z-53)
                q.y=447-radius*sin(theta)
                q.z=34+radius*cos(theta)
    if x<0: q.x*=-1
    return q,{side+'Arm':1-lower,side+'Elbow':lower*(1-hand),side+'Hand':lower*hand}


def loose_panels(data,coords):
    # Identify the free cloth by connected surface below the waistband.
    # Joining by height or distance alone also pulls on the legs and hem.
    keys=[tuple(round(c,1) for c in p) for p in coords]
    linked={p:set() for p in keys if 200<p[1]<490 and abs(p[0])<85}
    queue=[]
    for e in data.edges:
        a,b=(keys[i] for i in e.vertices)
        if a in linked and b in linked:
            linked[a].add(b)
            linked[b].add(a)
    queue=[p for p in linked if p[1]<317 and abs(p[2])>60 and abs(p[0])<64]
    reached=set()
    while queue:
        current=queue.pop()
        if current in reached: continue
        reached.add(current)
        queue.extend(linked[current]-reached)
    return [key in reached for key in keys]


def crown_weights(x,h,d,head=1,locks=False):
    strength=head
    if locks:
        follow=strength*fade(h,939,771)
        side=fade(x,-57,57)
        motion={"LocksLeft":follow*(1-side),"LocksRight":follow*side}
    else:
        radius=(x*x+(h-936)**2)**.5
        follow=strength*fade(radius,90,203)
        top=fade(abs(x),163,52)*fade(h,944,1026)
        motion={"FanTop":follow*top,("FanLeft" if x<0 else "FanRight"):follow*(1-top)}
    return normalize(dict(motion,Chest=1-head,Head=head-follow))


def fit_point(x,h,d,tripo,panel_member):
    d+=9 if tripo else 12
    a=abs(x)
    s=1 if x>0 else -1
    side='Right' if x>0 else 'Left'
    q=Vector((x,height(h),d))
    if h>=856:
        # Bind the mask to the skull. Only the back locks and outer quills yield.
        back=fade(d,-39,-93)
        head=max(fade(h,866-17*back,924-27*back),fade(h,867,892)*fade(a,124,156))
        q.x*=1+.089*head
        q.z+=9*head
        if h>925: head=1
        if q.y>=960 or (abs(q.x)>114 and q.y>804):
            weights=crown_weights(*q,head)
        elif q.z < -13 or abs(q.x)>80 and q.z<33:
            weights=crown_weights(*q,head,True)
        else:
            weights=normalize({'Head':head,'Chest':1-head})
    elif h>=581:
        chest=fade(h,620,744)
        q.x*=1+.12*chest
        q.z+=4*chest
        weights=normalize({'Chest':chest,'Hip':1-chest})
    else:
        foot=fade(h,119,54)
        knee=fade(h,426,314)
        pelvis=fade(h,480,567)
        cloth=fade(h,430,551)*(.42+.56*max(fade(abs(d),46,81),fade(a,115,154)))
        pelvis=max(pelvis,cloth)
        if tripo and not panel_member and d>18:
            # Anchor the underlayer to the pelvis. It should not overtake the
            # outside of the wrap as a leg lifts and the fold rolls upward.
            pelvis=max(pelvis,.91*fade(h,427,481)*fade(d,78,67)*fade(a,42,72))
        weights=normalize({'Hip':pelvis,side+'Leg':(1-pelvis)*(1-knee),
                     side+'Knee':(1-pelvis)*knee*(1-foot),side+'Foot':foot})
        # Long panels lie over the centre seam. Keep an independent pivot on
        # each side so stepping forward and leading with the knee opens the cloth.
        panel=fade(h,493,407) if panel_member else 0
        if panel>0:
            weights={k:v*(1-panel) for k,v in weights.items()}
            prefix='Front' if d>0 else 'Back'
            tip=fade(q.y,341,233)
            weights[prefix+'Drape']=panel*(1-tip)
            weights[prefix+'Hem']=panel*tip
            weights=normalize(weights)
            q.z+=(1 if d>0 else -1)*panel*10
        bias=art.blend(39,12,fade(h,116,365))*fade(h,494,412)
        q.x-=s*bias*(1-panel)*fade(a,57,87)
        if panel_member:
            q.z+=(-1 if d<0 else 1)*7*fade(h,473,376)
        q.z+=(1-panel)*fade(a,52,81)*(14*fade(h,478,344)-19*foot)
        if tripo and not panel_member and d>0:
            # The inner thigh shell sits only a few millimetres inside
            # the wrap in this surface. Give the overlapping layers depth.
            wrap=fade(h,403,453)*fade(h,536,492)*fade(a,45,74)*fade(a,145,105)
            q.z+=wrap*fade(d,18,43)*(18*fade(d,68,80)-11)
        q.z=art.blend(q.z,(q.z+6)*.78-6,foot)
        # Match the rounded toe of the common sandal. This is the load-bearing
        # point when kneeling. The generated feet otherwise float at full tilt.
        toe=foot*fade(q.z,12,103 if tripo else 98)
        q.z+=toe*(10.5 if tripo else 16.3)
        q.y+=toe*toe*fade(q.y,36,10)*(4.7 if tripo else 5.8)
    near=fade(a,103+100*fade(h,741,528),134+100*fade(h,741,528))*fade(h,406,428)*fade(h,892,830)
    if h>780: near*=fade(d,-89,-47)*fade(d,96,60)
    if near>0:
        arm,binds=fit_arm((x,h,d),tripo)
        q=q.lerp(arm,near)
        weights=normalize({k:art.blend(weights.get(k,0),binds.get(k,0),near) for k in weights.keys()|binds.keys()})
    return q,weights


def imported(path,armature):
    bpy.ops.import_scene.gltf(filepath=str(path),import_pack_images=True)
    obj,=[o for o in bpy.context.selected_objects if o.type=='MESH']
    tripo=path.stem=='tripo'
    obj.name='Tripo' if tripo else 'Higgsfield'
    bpy.context.view_layer.update()
    obj.data.transform(Matrix.Rotation(radians(-90 if tripo else 0),4,'Z') @ obj.matrix_world)
    obj.matrix_world=Matrix.Identity(4)
    data=obj.data
    floor=min(v.co.z for v in data.vertices)
    scale=1260/(max(v.co.z for v in data.vertices)-floor)
    groups={}
    weights=[]
    coords=[(v.co.x*scale,(v.co.z-floor)*scale,-v.co.y*scale) for v in data.vertices]
    loose=loose_panels(data,coords)
    for v in data.vertices:
        groups.setdefault(tuple(round(c,5) for c in v.co),[]).append(v.index)
        fitted,w=fit_point(*coords[v.index],tripo,loose[v.index])
        v.co=art.xyz(fitted)
        weights.append(w)
    # Blend over the shoulder seam, welding only coincident samples logically.
    # UVs stay split, so the generated albedos survive the change of rest pose.
    chains=[set() for _ in weights]
    for edge in data.edges:
        i,j=edge.vertices
        chains[i].add(j)
        chains[j].add(i)
    seam=[idx for idx in groups.values() if .366<data.vertices[idx[0]].co.z<.85]
    for step in range(4):
        updated=weights.copy()
        for idx in seam:
            adjacent=set().union(*(chains[i] for i in idx))
            if not adjacent: continue
            mix={k:v*.53 for k,v in weights[idx[0]].items()}
            for j in sorted(adjacent):
                for k,v in weights[j].items():
                    mix[k]=mix.get(k,0)+.47*v/len(adjacent)
            w=normalize(mix)
            for i in idx: updated[i]=w
        weights=updated
    data.update()
    normals=[Vector((0,0,0)) for _ in weights]
    for poly in data.polygons:
        n=poly.normal*max(poly.area,1e-9)
        for idx in poly.vertices: normals[idx]+=n
        poly.use_smooth=True
    for idx in groups.values():
        n=sum((normals[i] for i in idx),Vector()).normalized()
        for i in idx: normals[i]=n
    data.normals_split_custom_set_from_vertices(normals)
    data.update()
    bind(obj,armature,weights)
    return obj

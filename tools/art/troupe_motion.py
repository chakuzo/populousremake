"""Put a sampled Unity performance back on the editable, single-axis Blender rig.

The capture is a list of takes with a fixed 30 fps sample rate. It is optional
and only needed for the editable motion reel, never for the game build.
"""
from io import BytesIO
from math import isfinite
from struct import Struct, unpack
import bpy
from mathutils import Quaternion, Vector
from shaman_glb import Glb, build_mesh, build_skin
import shaman_rig as rig
from bake_shamans import studio

SAMPLE=Struct('<10f')


def read_takes(path):
    stream=BytesIO(path.read_bytes())
    def string():
        # BinaryWriter writes byte-prefixed UTF8 identifiers. Names in this
        # bounded clip format are all ASCII and shorter than 128 characters.
        length=stream.read(1)[0]
        if not 1<=length<128: raise ValueError('Invalid clip name')
        return stream.read(length).decode('ascii')
    takes={}
    count=unpack('<i',stream.read(4))[0]
    multi=count==-2
    if multi:count=unpack('<i',stream.read(4))[0]
    if not 1<=count<=1024: raise ValueError('Invalid clip count')
    for _ in range(count):
        role=string()
        clip=string()
        frames,n=unpack('<ii',stream.read(8))
        if not 2<=frames<=4096 or not 15<=n<=(25 if role=='Shaman' else 20):
            raise ValueError('Invalid clip dimensions')
        records=[]
        for _ in range(frames):
            values=[]
            for k in range(n):
                v=SAMPLE.unpack(stream.read(SAMPLE.size))
                if not all(isfinite(x) for x in v) or abs(sum(x*x for x in v[3:7])-1)>.001:
                    raise ValueError(f'Invalid pose in {role} {clip}')
                values.append(v)
            face=unpack('<6f',stream.read(24)) if multi else unpack('<f',stream.read(4))+(0.,)*5
            if not all(isfinite(v) and 0<=v<=1.001 for v in face):raise ValueError('Invalid expression')
            records.append((values,face))
        takes.setdefault(role,[]).append((clip,records))
    if stream.read(1): raise ValueError('Trailing performance data')
    return takes


def add_animation(doc,name,records):
    samplers,channels=[],[]
    times=doc.array([(i/30,) for i in range(len(records))],'f','SCALAR',bounds=True)
    for j in range(len(rig.BONES)):
        for prop,a,b in [('translation',0,3),('rotation',3,7),('scale',7,10)]:
            values=[record[0][j][a:b] for record in records]
            if prop=='rotation':
                for i in range(1,len(values)):
                    if sum(x*y for x,y in zip(values[i-1],values[i]))<0:
                        values[i]=tuple(-v for v in values[i])
            if j and prop=='translation' and all(v==values[0] for v in values):
                if max(abs(x-y) for x,y in zip(values[0],doc.data['nodes'][j]['translation']))<1e-5:continue
            if prop=='scale' and all(v==(1.,1.,1.) for v in values):continue
            channels.append(dict(sampler=len(samplers),target=dict(node=j,path=prop)))
            data=doc.array(values,str(b-a)+'f','VEC'+str(b-a))
            samplers.append(dict(input=times,output=data,interpolation='LINEAR'))
    weights=[(v,) for pose in records for v in pose[1]]
    data=doc.array(weights,'f','SCALAR')
    channels.append(dict(sampler=len(samplers),target=dict(node=len(rig.BONES),path='weights')))
    samplers.append(dict(input=times,output=data,interpolation='LINEAR'))
    doc.data['animations'].append(dict(name=name,samplers=samplers,channels=channels))


def key_pose(arm,pose,frame):
    values,weights=pose
    if len(values)!=len(rig.BONES):raise ValueError('Performance uses another rig')
    for row,(name,parent,x,y,z) in zip(values,rig.BONES):
        joint=arm.pose.bones[name]
        # The bone's local Y points up. World axes only change on the armature.
        pos=Vector(row[:3])-rig.REST[name]*.001
        if parent:pos+=rig.REST[parent]*.001
        q=Quaternion((row[6],*row[3:6]))
        joint.rotation_mode='QUATERNION'
        if q.dot(joint.rotation_quaternion)<0:q=-q
        joint.rotation_quaternion=q
        joint.keyframe_insert(data_path='rotation_quaternion',frame=frame)
        if not parent or name.endswith('Equipment'):
            joint.location=pos
            joint.keyframe_insert(data_path='location',frame=frame)
        if name.endswith('Equipment'):
            joint.scale=Vector(row[7:])
            joint.keyframe_insert(data_path='scale',frame=frame)


def save(arm,dest,role,takes,expressions):
    scene=bpy.context.scene
    studio(scene)
    scene.render.fps=30
    scene.frame_start=1
    first=1
    glb=Glb()
    glb.data['asset']['generator']='Populous Remake'
    build_skin(glb,rig.BONES,role)
    glb.data['skins'][0]['name']=role
    build_mesh(glb,dest.with_suffix('.bytes'),rig.VERTEX)
    expressions.targets(glb)
    for name,records in takes:
        scene.timeline_markers.new(name,frame=first)
        for t,pose in enumerate(records):
            key_pose(arm,pose,first+t)
            expressions.pose(pose[1],first+t)
        first+=len(records)+5
        add_animation(glb,name,records)
    if takes:
        scene.frame_end=first-6
        scene.frame_set(1)
        arm.animation_data.action.name=role+' | game poses'
    else:
        del glb.data['animations']
        for i,b in enumerate(rig.BONES):
            if b[0].endswith('Equipment') and role in ('Preacher','Spy','Brave','Wayfarer'):
                glb.data['nodes'][i]['scale']=[0,0,0]
                arm.pose.bones[b[0]].scale=(0,0,0)
    # Show the resting outfit in viewers that do not autoplay a selected clip.
    if takes:
        for node,value in zip(glb.data['nodes'],takes[0][1][0][0]):
            node.update(translation=value[:3],rotation=value[3:7],scale=value[7:])
    glb.save(dest.with_suffix('.glb'))
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type!='VIEW_3D':continue
            view=area.spaces.active
            view.region_3d.view_distance=1.91
            view.region_3d.view_location=(0,0,.555)
            view.region_3d.view_rotation=Vector((-.32,.92,-.15)).to_track_quat('-Z','Y')
            view.shading.type='MATERIAL'
            view.overlay.show_overlays=False
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=arm
    bpy.ops.wm.save_as_mainfile(filepath=str(dest.with_suffix('.blend')),compress=True)
    print("Saved",role,len(takes),"clips",scene.frame_end,"frames")

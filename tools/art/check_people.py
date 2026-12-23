"""Validate the follower models without Unity, Blender or game data."""
from pathlib import Path
from io import BytesIO
from troupe_expression import KEYS
import sys
import json
import math
from struct import Struct, unpack_from

ROLES=('Brave','Warrior','Firewarrior','Preacher','Spy','Wayfarer')
VERTEX=Struct('<3f3f2f4B4B4B')


def require(value,note):
    if not value:raise ValueError(note)


def check_mesh(path):
    data=path.read_bytes()
    name=path.stem
    magic,n,m,paint=unpack_from('<4sIII',data)
    joints=18 if name=='Preacher' else 19
    require(magic==b'RED1' and 0<n<65536 and m%3==0 and m>3 and paint==0,'Bad header')
    end=16+n*VERTEX.size
    require(end+2*m==len(data),'Incorrect payload')
    points=list(VERTEX.iter_unpack(data[16:end]))
    used=set()
    for v in points:
        require(all(math.isfinite(x) for x in v[:8]),'Invalid number')
        require(.999<sum(x*x for x in v[3:6])<1.001,'Invalid normal')
        require(sum(v[16:20])==255 and v[16]>0 and max(v[12:16])<joints,'Incorrect skinning')
        tag=math.floor(v[6])
        require(1<=tag<=9 and .05<v[6]-tag<.95,'Invalid surface coordinates')
        used.update(i for i,w in zip(v[12:16],v[16:20]) if w)
    require(min(v[1] for v in points)>0 and max(v[1] for v in points)<1.3,'Check figure scale')
    require(set(range(15))|{joints-1,joints-2} <= used,'Missing limb controls')
    require(max(unpack_from('<%dH'%m,data,end))<n,'Bad index')
    f=BytesIO((path.parent/'Expressions'/path.name).read_bytes())
    require(Struct('<4sIH').unpack(f.read(10))==(b'FCE1',n,len(KEYS)),'Facial mesh mismatch')
    for shape in KEYS:
        require(f.read(f.read(1)[0]).decode('ascii')==shape,'Wrong expression order')
        entries=Struct('<H').unpack(f.read(2))[0]
        items=Struct('<H3f').iter_unpack(f.read(14*entries))
        ids=set()
        for i,x,y,z in items:
            require(i<n and i not in ids and 0<x*x+y*y+z*z<.0025,'Bad face offset')
            ids.add(i)
        require(len(ids)==entries and entries>0,'Empty expression')
    require(not f.read(1),'Unexpected facial data')
    return n,m//3,joints


def check_portable(path,n,triangles,joints):
    data=path.read_bytes()
    magic,version,size,docsize,kind=unpack_from('<4s4I',data)
    require((magic,version,size,kind)==(b'glTF',2,len(data),0x4e4f534a),'Bad GLB header')
    info=json.loads(data[20:20+docsize])
    binary,kind=unpack_from('<II',data,20+docsize)
    require(28+docsize+binary==len(data) and kind==0x004e4942,'Bad BIN chunk')
    require(len(info['skins'][0]['joints'])==joints,'Incorrect skeleton')
    require('textures' not in info and 'images' not in info,'The cast is vertex painted')
    p=info['meshes'][0]['primitives'][0]
    attrs=info['accessors']
    for key in ('POSITION','JOINTS_0','WEIGHTS_0','COLOR_0','NORMAL'):
        require(attrs[p['attributes'][key]]['count']==n,'Vertex stream length')
    parts=info['meshes'][0]['primitives']
    require(sum(attrs[part['indices']]['count'] for part in parts)==triangles*3,'Triangle count')
    require({'Cloth','Skin','Eyes'}<={m['name'] for m in info['materials']},'Missing costume surfaces')
    for part in parts:
        require(part['attributes']==p['attributes'] and part['targets']==p['targets'],'Shape keys lost from a material')
    mesh=info['meshes'][0]
    require(mesh['extras']['targetNames']==list(KEYS) and len(p['targets'])==len(KEYS),'Lost expression targets')
    for target in p['targets']:
        require(attrs[target['POSITION']]['count']==n,'Mismatched morph target')
    clips=set()
    for take in info.get('animations',[]):
        require(take['name'] not in clips,'Duplicate clip')
        clips.add(take['name'])
        rotations=set()
        face=False
        for track in take['channels']:
            keys=take['samplers'][track['sampler']]
            factor=1
            if track['target']['path']=='weights':
                face=True
                factor=len(KEYS)
            require(attrs[keys['input']]['count']*factor==attrs[keys['output']]['count'],'Missing keys')
            if track['target']['path']=='rotation':rotations.add(track['target']['node'])
        require(face and rotations==set(range(joints)),'Missing animation curves')
    if clips:
        require({'Walk','Run','Rest'}<=clips,'Missing locomotion')
    return len(clips)


if __name__=='__main__':
    folder=Path(sys.argv[1]) if len(sys.argv)>1 else Path(__file__).resolve().parents[2]/'game/Assets/Populous/Resources/People'
    for role in ROLES:
        stats=check_mesh(folder/(role+'.bytes'))
        glb=folder/(role+'.glb')
        clips=check_portable(glb,*stats) if glb.exists() else 0
        print(f'{role:14s} {stats[0]} vertices, {stats[1]} triangles, {stats[2]} joints, {clips} portable clips')

"""Author a small set of facial shape keys for the islanders.

Distances below are in the same millimetres as troupe_faces. The Unity
cache stores deltas only for affected vertices in the final split mesh.
"""
from struct import pack

KEYS=('Speak','Blink','Focus','Surprise','Look left','Look right')
IRIS=('Iris','Amber','Pupil','Glint')
LIDS=('Eyelid','Liner','Eyes')+IRIS
FEATURES=LIDS+('Brow','Orbit','Lip','Chin','Smile','Jaw','Beard')


def shape(part,key,x,y,z):
    u=abs(x)
    outside=min(1,max(0,(u-12)/46))
    inside=1-outside
    corner=min(1,u/27)
    if key=='Blink':
        # The top lid travels farther than the lower lid. Keep the inked
        # lash on the surface as iris and sclera roll behind the socket.
        if part in LIDS:
            lash=887+outside*5
            if part in ('Eyelid','Liner'):
                return 0,(lash-y)*.84,1.1
            return 0,(lash-y)*.955,-14
        if part in ('Orbit','Brow'):
            return 0,-2*inside,0
    if key in ('Look left','Look right') and part in IRIS:
        step=-4 if key=='Look right' else 4
        du=step if x>0 else -step
        return step,0,-du*(.255+.0164*(u-33)+.0082*du)
    if key=='Focus':
        if part in ('Brow','Orbit'):
            return -2 if x>0 else 2,2-10*inside,1.8
        if part=='Liner':
            return 0,-2.1*inside,2.6
        if part in ('Lip','Smile','Chin'):
            return 0,1-corner*5,0
    if key=='Surprise':
        if part in ('Brow','Orbit'):
            return 0,3+5*inside,-1.2
        if part in ('Lip','Smile'):
            return x*-.15,-1.6*corner,0
    if key=='Speak':
        if part=='Beard':
            return 0,-8.5,-3.2
        if part=='Jaw':
            lift=min(1,max(0,(862-y)/27))*min(1,max(0,(z+2)/79))
            return 0,-10*lift,-4*lift
        if part=='Lip':
            return 0,2-corner*2,1
        if part=='Smile':
            # Let the existing crease form the dark opening. Taper both ends.
            return 0,(y-846)*2.1*(1-corner)-4.6,0
        if part=='Chin':
            return 0,-10+3*corner,-1.5
    return 0,0,0


class Expressions:
    def __init__(self,objects):
        self.frames={name:{} for name in KEYS}
        self.vertex_count=0
        self.blocks=[]
        for obj in objects:
            label=obj.name.split('.')[0]
            if obj['part']!='Head' or label not in FEATURES:
                continue
            obj.shape_key_add(name='Basis')
            for key in KEYS:
                offsets=[]
                for v in obj.data.vertices:
                    x,y,z=v.co
                    a,b,c=shape(label,key,x*1000,z*1000,-y*1000)
                    offsets.append((a*.001,-c*.001,b*.001))
                if not any(any(p) for p in offsets):
                    continue
                frame=obj.shape_key_add(name=key,from_mix=False)
                self.blocks.append((KEYS.index(key),frame))
                for v,p in zip(frame.data,offsets):
                    v.co.x+=p[0]
                    v.co.y+=p[1]
                    v.co.z+=p[2]

    def capture(self,obj,i,index):
        self.vertex_count=max(self.vertex_count,index+1)
        shapes=obj.data.shape_keys
        if shapes is None:return
        keys=shapes.key_blocks
        for key in list(keys)[1:]:
            d=key.data[i].co-keys[0].data[i].co
            if d.length_squared>1.e-15:
                self.frames[key.name][index]=(d.x,d.z,-d.y)

    def write(self,path):
        path.parent.mkdir(parents=True,exist_ok=True)
        with path.open('wb') as f:
            f.write(pack('<4sIH',b'FCE1',self.vertex_count,len(self.frames)))
            for name,stream in self.frames.items():
                f.write(pack('<B',len(name))+name.encode('ascii')+pack('<H',len(stream)))
                for i,v in stream.items():
                    f.write(pack('<H3f',i,*v))

    def targets(self,glb):
        mesh=glb.data['meshes'][0]
        mesh['weights']=[0.]*len(KEYS)
        mesh['extras']={'targetNames':list(KEYS)}
        result=[]
        for primitive in mesh['primitives']:primitive['targets']=result
        for entries in self.frames.values():
            deltas=[(0.,0.,0.)]*self.vertex_count
            for i,v in entries.items():deltas[i]=v
            result.append({'POSITION':glb.array(deltas,'3f','VEC3',target=34962,bounds=True)})

    def pose(self,weights,index):
        for i,block in self.blocks:
            block.value=weights[i]
            block.keyframe_insert(data_path='value',frame=index)

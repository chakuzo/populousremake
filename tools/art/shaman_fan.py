"""Bake the spring response of the feather fan and long hair into each clip."""
from math import exp, sin, pi, tanh, radians
from mathutils import Vector, Quaternion
from shaman_grip import skeleton


def follow(name,poses,fps):
    if name=="Pray":return poses
    count=len(poses)-1
    frames=[skeleton(root,angles) for root,angles in poses[:-1]]
    # Measure acceleration at the free end in the head's local basis.
    # Accelerating along the shaft cannot drive its bend.
    def solve(joint,u,arm,damping,spring,limit,drag):
        tip=Vector(arm)
        length=tip.length
        axis=tip.normalized()
        ends=[p[joint]+r['Head']@tip for p,r in frames]
        forces=[]
        for i,(p,r) in enumerate(frames):
            back=ends[i-1]
            next_pos=ends[(i+1)%count]
            change=(next_pos+back-ends[i]*2)*(fps*fps)
            drift=(next_pos-back)*(.5*fps)
            air=r['Head'].inverted()@(change+drift*drag)
            if name in ('Walk','Run'):
                speed=2.12 if name=='Run' else .78
                air+=r['Head'].inverted()@Vector((0,0,drag*speed))
            forces.append(air.cross(axis)*(.42/length))
        angle=Vector()
        velocity=Vector()
        step=1/(fps*4)
        limit=radians(limit)
        # Pre-roll over whole cycles to carry inertia across the loop seam.
        for lap in range(3):
            for i,target in enumerate(forces):
                for sub in range(4):
                    f=forces[i-1].lerp(target,(sub+1)*.25)
                    velocity+=(f-angle*spring)*step
                    velocity*=exp(-damping*step)
                    angle+=velocity*step
                if lap==2:
                    lean=angle.copy()
                    if name=='Idle':
                        lean.x+=.011*sin(4*pi*i/count+u)
                        lean.z+=u*.008*sin(2*pi*i/count+u)
                    amount=limit*tanh(lean.length/limit)
                    q=Quaternion(lean.normalized(),amount) if amount>1e-6 else Quaternion()
                    poses[i][1][joint]=q
        poses[-1][1][joint]=poses[0][1][joint].copy()

    for side in (-1,1):
        key='Left' if side<0 else 'Right'
        solve('Fan'+key,side,(.167*side,.048,-.014),21,506,4.5,3.3)
        solve('Locks'+key,side,(.028*side,-.136,-.018),14,246,8.6,3.6)
    solve('FanTop',.12,(0,.135,-.009),18,402,5.1,3.8)
    return poses

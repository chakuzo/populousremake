"""Find a clear swing for the staff while baking an authored performance.

Solve all frames together so the hand does not twitch between competing
clearances. Angles are in the local frame of the shaft. Neither hand position
nor leg IK changes. This only runs in the Blender exporter.
"""
from math import radians, sin, cos
from mathutils import Quaternion, Vector
import numpy as np
from shaman_rig import BONES, REST


def skeleton(root,angles):
    p,r={},{}
    for b,parent,*_ in BONES:
        if parent:
            p[b]=p[parent]+r[parent]@((REST[b]-REST[parent])*.001)
            r[b]=r[parent]@angles[b]
        else:
            p[b]=root
            r[b]=angles[b]
    return p,r


def guards(p,r):
    # Spheres along the moving skeleton. Include the radius of the staff
    # and a little room for the high cuffs, the skirt, and the fan.
    def joint(b,rad,offset=(0,0,0)):
        return p[b]+r[b]@Vector(offset),rad
    yield joint('Hip',.178,(0,-.022,0))
    yield joint('Hip',.065,(.123,-.035,.04))
    yield joint('FrontDrape',.087,(0,-.070,.004))
    yield joint('FrontHem',.077,(0,-.035,.004))
    yield joint('Chest',.154)
    yield joint('Chest',.158,(0,.084,0))
    yield joint('Head',.134,(0,.052,0))
    for x in (-.139,.139):
        yield joint('Head',.145,(x,.096,-.049))
        yield joint('Head',.049,(1.77*x,.139,-.071))
    yield joint('Head',.139,(0,.188,-.056))
    for side in ('Left','Right'):
        knee=p[side+'Knee']
        yield p[side+'Leg'].lerp(knee,.55),.09
        yield knee,.076
        yield knee.lerp(p[side+'Foot'],.48),.076
        yield knee.lerp(p[side+'Foot'],.79),.069
        yield joint(side+'Foot',.081,(0,-.026,.054))
    # Outer edge of the pleated half-skirt follows the right thigh.
    yield joint('RightLeg',.057,(.084,-.109,0))
    yield joint('RightArm',.071)
    elbow=p['RightElbow']
    for w in (.28,.6,.88):
        yield p['RightArm'].lerp(elbow,w),.065
    for w in (0,.23,.48,.67):
        yield elbow.lerp(p['RightHand'],w),.064


def cost(root,angles,candidates):
    p,r=skeleton(root,angles)
    start=p['RightEquipment']
    directions=candidates @ np.array(r['RightEquipment'].to_matrix()).T
    heel=start.y-.35*directions[:,1]
    tip=start.y+.475*directions[:,1]
    intrusion=np.maximum(.008-np.minimum(heel,tip),0)
    offsets,radius=zip(*guards(p,r))
    v=np.array(offsets)-np.array(start)
    dot=directions@v.T
    d=np.clip(dot,-.35,.475)
    distance=np.sqrt(np.maximum(np.sum(v*v,axis=1)+d*(d-2*dot),0))
    # The gold clasp projects beyond the shaft on either side.
    clasp=np.clip((d-.336)*.79,0,.064)
    overlap=np.maximum(np.array(radius)+clasp-distance,0)
    # A ground intersection or an inch through a sleeve is worse than
    # leaning the staff twenty degrees away from the authored curve.
    return (16*intrusion**2+np.sum(overlap**2,axis=1))*2400


def clear_staff(frames):
    # Candidate directions within a cone around the artist's path.
    angles=np.array([(x,y) for x in range(-10,11) for y in range(-10,11)
                     if x*x+y*y<=100],dtype=float)*radians(5)
    magnitudes=np.linalg.norm(angles,axis=1)
    candidates=np.column_stack((angles[:,0]*np.sinc(magnitudes/np.pi),
                                np.cos(magnitudes),angles[:,1]*np.sinc(magnitudes/np.pi)))
    step=3.45*np.sum((angles[:,None]-angles[None,:])**2,axis=2)
    losses=np.square(magnitudes)+np.array([cost(root,m,candidates) for root,m in frames])
    # The first and last poses coincide. Match their corrections too.
    start=np.argmin(losses[0]+losses[1]+losses[-2])
    best=step[start]
    back=[]
    for loss in losses[1:-1]:
        prev=best+step
        back.append(prev.argmin(axis=1))
        best=loss+prev.min(axis=1)
    i=(best+step[start]).argmin()
    path=[start,i]
    for source in reversed(back[1:]):
        i=source[i]
        path.append(i)
    path.append(start)
    path=np.array(angles[path[::-1]])
    # Ease sub-grid angles using a circular binomial filter.
    a=path[:-1]
    a=(np.roll(a,2,0)+4*np.roll(a,1,0)+6*a+4*np.roll(a,-1,0)+np.roll(a,-2,0))/16
    for (_,m),(x,z) in zip(frames,np.vstack((a,a[0]))):
        angle=(x*x+z*z)**.5
        if angle>1e-5:
            m['RightEquipment']=m['RightEquipment']@Quaternion((z,0,-x),angle)
    return frames

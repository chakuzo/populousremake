"""Opening performance, in the same right / up / forward frame as the spell rig.

The court wakes on turn 14. The first capstone starts to rise on turn 37
and the last on turn 52. A normal order can end the ceremony at any frame.
"""
from math import sin, cos, pi
from mathutils import Vector, Quaternion
from shaman_rig import INDEX
from shaman_rites import REST, sample

# Turn, hips (millimetres, yaw), spine, head, two arms and staff direction.
# Focus on the crystal, gather low, raise it, unfurl, turn, then land.
SCORE=(
    REST,
    (3.6,(15,444,18,-7), (16,-11,-6), (5,19,8), (-19,4,20,-63), (-19,5,-15,-43), (2,-13,-21)),
    (7.8,(27,398,36,8), (22,11,-7), (-18,-7,2), (-34,11,28,-61), (-31,12,-9,-81), (19,-12,-19)),
    (10.7,(12,424,9,13), (7,13,6), (-23,-8,-4), (-56,13,29,-61), (-46,-3,-25,-55), (0,2,-9)),
    (13.6,(-18,471,-16,3), (-12,6,10), (-19,11,-6), (-112,12,36,-32), (-29,-12,-57,-19), (-14,-5,-13)),
    (16.4,(-15,465,-20,-2), (-14,-2,7), (-15,1,2), (-121,20,30,-28), (-45,-13,-69,-33), (-9,-7,-20)),
    (21.3,(11,438,13,-11), (-4,-20,-2), (-4,14,7), (-76,16,40,-23), (-66,5,-73,-22), (21,-15,-33)),
    (25.8,(31,407,34,-6), (15,-3,-9), (-8,12,4), (-47,6,19,-42), (-27,19,-29,-45), (38,-26,-6)),
    (30.4,(-29,425,-34,17), (5,24,6), (-12,-43,-8), (-27,12,56,-59), (-53,3,-16,-43), (0,23,-44)),
    (33.2,(-3,394,-32,9), (-3,19,4), (-5,-40,-7), (-54,28,56,-54), (-35,2,-42,-36), (-11,31,-49)),
    (36.5,(8,403,3,-4), (3,-3,-7), (-8,-27,2), (-78,9,42,-36), (-18,0,-63,-24), (28,10,-39)),
    (40.7,(8,423,6,-7), (-8,-12,-6), (-8,-22,4), (-77,18,52,-31), (-11,-4,-75,-12), (45,4,-44)),
    (44.6,(0,408,11,-9), (2,-17,-2), (-4,-15,3), (-65,23,51,-23), (13,0,-59,-26), (55,4,-34)),
    (48.1,(-6,422,-6,-5), (-6,-13,7), (1,-8,2), (-98,12,32,-32), (-20,8,-48,-21), (16,-15,-27)),
    (50.9,(12,419,19,2), (6,-6,4), (0,-5,1), (-54,15,20,-37), (-20,2,-33,-25), (9,-5,-18)),
    (51.9,(6,448,9,2), (8,-1,1), (-4,0,-2), (-21,7,14,-29), (-8,0,-21,-24), (9,-4,-14)),
    (53,*REST[1:]),
)
TURN=((0,(0,)), (30,(0,)), (33,(-11,)), (37,(-63,)), (41,(-137,)),
      (46,(-235,)), (50,(-318,)), (52,(-356,)), (53,(-360,)))


def heading(t):
    return sample(TURN,max(0,min(t,53)))[0][0]


def foot(side,t):
    # Alternate short pivot steps. Each foot holds its heading on the floor
    # through the entire time the opposite foot is in the air.
    place=0
    for n in range(0 if side<0 else 1,10,2):
        start=30.4+n*2.2
        if t<=start:break
        target=heading(start+3.3) if n<8 else -360
        u=min(1,(t-start)/2.2)
        place+=(target-place)*(3-2*u)*u*u
        if u<1:
            return place,sin(u*pi)**2
    return place,0

def founding(u,rotation,leg_ik,drape):
    t=u*53
    pelvis,spine,gaze,right,left,rod=sample(SCORE,t)
    yaw=heading(t)
    turn=rotation(0,yaw if yaw>-180 else yaw+360)
    m={key:Quaternion() for key in INDEX}
    root=Vector(pelvis[:3])*.001
    m['Hip']=hip=rotation(0,pelvis[3],0)
    m['Chest']=rotation(*spine)
    m['Head']=rotation(*gaze)
    steps={s:foot(s,t) for s in (-1,1)}
    weight=steps[-1][1]-steps[1][1]
    root.x+=.015*weight
    root.y+=.014*abs(weight)
    angles=[]
    for s,side,limb in ((1,'Right',right),(-1,'Left',left)):
        angle,lift=steps[s]
        delta=(angle-yaw+180)%360-180
        ankle=rotation(0,delta)@Vector((s*.115,.078+.058*lift,-.006+.043*s))
        angles.append(leg_ik(m,root,hip,s,ankle,9*lift))
        shin=hip@m[side+'Leg']@m[side+'Knee']
        m[side+'Foot']=shin.inverted()@rotation(0,delta+s*5)@rotation(9*lift)
        m[side+'Arm']=rotation(*limb[:3])
        m[side+'Elbow']=rotation(limb[3])
    grip=hip@m['Chest']@m['RightArm']@m['RightElbow']
    m['RightEquipment']=grip.inverted()@rotation(*rod)
    # Author the full turn on the hips so it plays identically in the
    # editable reel, the portable asset and the game.
    m['Hip']=turn@hip
    lag=.29*(heading(t-.6)-yaw)*min(1,(53-t)/1.5)
    return drape(turn@root,m,angles,0,0,0,weight,lag)

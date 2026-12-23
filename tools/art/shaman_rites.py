"""Spell performances in the Shaman's local right, up, forward frame.

Release is six simulation ticks into a ten tick cast. A bridge has an extra
recovery tick. Direct the whole body towards the target. The staff counter-
rotates through the wrist so the crystal, and not the forearm, leads the shot.
"""
from math import sin, pi
from mathutils import Vector, Quaternion
from shaman_rig import INDEX

# Key format: time, pelvis mm and yaw, spine, gaze, right shoulder and elbow,
# left shoulder and elbow, staff direction. Both elbows bend in the same plane.
REST=(0, (0,474,0,0), (3,0,0), (-3,0,0), (-6,0,8,-35), (-3,0,-8,-21), (-5,-8,-13))
PERFORMANCES={
    # Gather on the back leg then sling a fireball at shoulder height.
    'Hurl':(
        (.19,(-24,436,-38,14), (11,23,6), (-4,-28,-6), (18,9,23,-68), (-43,3,-28,-33), (-33,14,-20)),
        (.36,(-36,420,-52,24), (0,34,9), (-6,-45,-8), (-7,11,58,-91), (-58,-2,-18,-28), (-54,16,-25)),
        (.49,(4,444,6,-10), (-5,-7,0), (-3,12,0), (-46,2,49,-64), (-20,5,-55,-32), (-22,4,-26)),
        (.61,(26,424,71,-17), (14,-17,-5), (-11,22,5), (-84,22,16,-22), (25,2,-49,-13), (57,-33,12)),
        (.73,(23,402,82,-20), (22,-18,-8), (-16,29,6), (-71,22,24,-25), (36,-8,-29,-17), (88,-58,-2)),
        (.85,(16,448,24,-12), (11,-11,-3), (-6,19,1), (-39,4,33,-19), (9,-6,-15,-17), (48,-29,-14))),
    # Lift the point vertically and open the other hand to the sky.
    'Tempest':(
        (.21,(-29,410,-22,15), (23,17,8), (-20,-21,-6), (-21,8,35,-75), (-23,3,-13,-67), (19,-9,-24)),
        (.38,(-23,441,-13,6), (-9,18,12), (-13,-15,-5), (-70,24,15,-65), (-20,6,-55,-26), (-11,7,-7)),
        (.55,(13,463,-8,-8), (-19,-3,11), (-16,11,-9), (-119,23,-16,-28), (-34,0,-86,-10), (-3,3,7)),
        (.64,(21,461,5,-11), (-20,-12,9), (-8,16,-6), (-129,21,-18,-23), (-49,-2,-81,-19), (10,7,6)),
        (.76,(26,400,29,-17), (6,-21,-2), (-9,21,4), (-58,41,23,-56), (-15,-5,-60,-24), (35,-14,4)),
        (.87,(12,448,16,-6), (7,-8,-3), (-6,11,4), (-25,7,24,-32), (6,0,-24,-13), (19,-12,-11))),
    # Raise the staff, drive the heel of the shaft into the soil, recoil.
    'Fault':(
        (.19,(-28,443,-37,14), (-6,12,9), (13,-22,-6), (-25,11,36,-63), (-32,0,-29,-31), (-23,8,-22)),
        (.36,(-32,459,-17,18), (-19,23,11), (8,-31,-12), (-92,2,31,-38), (-45,0,-32,-38), (-38,9,-19)),
        (.48,(12,430,14,-5), (4,0,2), (7,2,0), (-65,0,18,-28), (-27,-11,-58,-33), (-15,-9,-9)),
        (.586,(24,360,71,-17), (28,-17,-6), (1,26,7), (-14,8,13,-29), (17,2,-42,-16), (18,-4,-10)),
        (.66,(29,364,67,-19), (27,-21,-7), (-6,29,9), (-15,7,14,-27), (24,8,-48,-10), (19,-3,-9)),
        (.81,(14,436,33,-13), (12,-9,-5), (-10,19,6), (-28,0,23,-33), (-7,5,-25,-21), (20,-5,-16))),
    # A gentler bestowal. Lead with the open palm, then reach with the gem.
    'Bless':(
        (.18,(24,450,6,-5), (9,-11,-5), (7,8,4), (-19,-11,19,-84), (-31,-4,-18,-57), (-9,-12,-5)),
        (.37,(8,457,23,5), (-1,12,3), (-7,-14,-3), (-31,8,35,-58), (-68,1,-22,-42), (3,-2,-31)),
        (.58,(-20,438,35,8), (0,14,5), (-6,-17,-5), (-65,0,37,-22), (-92,6,-11,-15), (32,-9,-13)),
        (.69,(-19,425,49,8), (9,8,2), (-9,-13,-3), (-64,-5,23,-16), (-83,0,-9,-13), (54,-15,-7)),
        (.84,(2,448,19,-7), (6,-10,-3), (-4,10,3), (-39,6,27,-33), (-36,0,-23,-31), (15,-19,-10))),
    # Conjure with an outward sweep over the crown, settling in a low lunge.
    'Summon':(
        (.16,(15,425,13,-7), (25,-12,-3), (-11,12,1), (-12,8,29,-47), (-22,-5,-25,-31), (14,0,-3)),
        (.32,(2,376,39,6), (23,18,7), (-12,-17,-4), (-17,3,60,-14), (-16,-5,-57,-21), (29,2,-61)),
        (.49,(-23,454,-10,17), (-16,29,3), (-9,-32,-11), (-38,16,90,-23), (-45,3,-87,-18), (18,13,-17)),
        (.61,(-18,454,-4,9), (-21,11,-5), (-12,-12,-5), (-94,21,33,-33), (-83,-5,-64,-38), (-8,-16,-9)),
        (.71,(11,409,38,-9), (1,-7,-3), (-13,9,3), (-73,12,35,-22), (-63,-12,-42,-23), (32,-33,-8)),
        (.82,(23,380,51,-18), (21,-17,-7), (-12,24,6), (-39,3,36,-19), (-33,0,-29,-17), (48,-38,-8))),
    # Circular windup and cross-body sweep. The leading leg takes the weight.
    'Whorl':(
        (.16,(17,438,22,-11), (13,-21,-3), (-4,24,4), (-38,-4,15,-35), (16,0,-30,-23), (44,-42,-7)),
        (.36,(-32,421,-24,21), (3,44,11), (-9,-46,-8), (-48,7,32,-34), (-55,0,-19,-16), (40,26,11)),
        (.49,(-18,428,3,9), (-5,10,5), (-7,-12,-5), (-74,7,33,-16), (-44,6,-43,-18), (46,12,-18)),
        (.62,(28,452,43,-19), (4,-25,-6), (-8,34,5), (-79,0,17,-23), (12,0,-71,-20), (67,-42,-8)),
        (.74,(38,405,32,-28), (17,-46,-13), (-9,59,10), (-47,9,31,-35), (43,3,-48,-21), (49,-55,9)),
        (.86,(16,442,19,-11), (8,-15,-5), (-8,16,3), (-22,0,18,-53), (13,6,-21,-18), (11,-31,-9)))
}


def sample(keys,u):
    # Monotone Hermite on the actual key times. Hold a turning point but
    # travel through intermediate poses without stopping on every key.
    def slope(i,j,k):
        def diff(a,b):
            return (keys[b][j][k]-keys[a][j][k])/(keys[b][0]-keys[a][0])
        if i<=0 or i>=len(keys)-1:
            return 0
        a,b=diff(i-1,i),diff(i,i+1)
        return 2*a*b/(a+b) if a*b>0 else 0

    i=next(i for i in range(len(keys)-1) if u<=keys[i+1][0])
    lo,hi=keys[i],keys[i+1]
    length=hi[0]-lo[0]
    t=(u-lo[0])/length
    w=t*t*(3-2*t)
    def channel(j,k):
        a,b=slope(i,j,k),slope(i+1,j,k)
        return lo[j][k]*(1-w)+hi[j][k]*w+length*t*(1-t)*(a*(1-t)-b*t)
    return [tuple(channel(j,k) for k in range(len(lo[j]))) for j in range(1,len(lo))]


def invoke(name,u,rotation,leg_ik):
    m={key:Quaternion() for key in INDEX}
    keys=(REST,*PERFORMANCES[name],(1,*REST[1:]))
    pelvis,spine,gaze,right,left,rod=sample(keys,u)
    air=0
    if name=='Summon':
        air=sin(pi*max(0,min(1,(u-.37)/.395)))**2
    elif name=='Tempest':
        air=.52*sin(pi*max(0,min(1,(u-.402)/.315)))**2
    root=Vector(pelvis[:3])*.001+Vector((0,.194*air,0))
    m['Hip']=hip=rotation(0,pelvis[3],0)
    m['Chest']=rotation(*spine)
    m['Head']=rotation(*gaze)
    leg_angles=[]
    for s,side,limb in ((1,'Right',right),(-1,'Left',left)):
        ankle=Vector((s*.115,.078+.225*air,-.006+.043*s-.067*air))
        leg_angles.append(leg_ik(m,root,hip,s,ankle,32*air))
        m[side+'Arm']=rotation(*limb[:3])
        m[side+'Elbow']=rotation(limb[3])
    grip=hip@m['Chest']@m['RightArm']@m['RightElbow']
    m['RightEquipment']=grip.inverted()@rotation(*rod)
    return root,m,leg_angles,air

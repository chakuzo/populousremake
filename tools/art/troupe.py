"""Character construction in the same right/up/front sketch space as the Shaman.

All distances here are millimetres. The skins have one draw surface, including
all of the moving accessories. Blue fabric is the runtime team dye channel.
"""
from math import sin, cos, pi, exp, sqrt
from mathutils import Vector
from pigment import (PARTS, RAMPS, loft, egg, cord, sweep, surface, mesh,
                     side_name, blend, clamp, linear, tint)
import shaman_rig as rig
from shaman_rig import fade, normalize
from reed_crown import PAINT


SPREAD = dict(Brave=150, Warrior=181, Firewarrior=165, Preacher=165, Spy=165, Wayfarer=150)
WEIGHT = dict(Brave=1., Warrior=1.22, Firewarrior=1.08, Preacher=1.04, Spy=.98, Wayfarer=1.02)
BASE_RIG = tuple(rig.BONES[:15])
SIDES = (-1, 1)
TAU = 2*pi


def prepare(role):
    rig.reset()
    spread=SPREAD[role]
    pattern=PAINT.copy()
    pattern.update({
        "Night": ('15131d','252a39','484f6a'),
        "Royal": ('0d1833','254989','678fcb'),
        "Ray": ('172641','4c77a4','b5d3e6'),
        "Ink": ('080713','1d1423','342337'),
        "Chestnut": ('27121a','53272a','a05845'),
        "Metal": ('4d2d19','ac733e','f0bc6e'),
        "Ember": ('a3220e','ff690d','fff479'),
        "Coal": ('240e12','9f2117','ee5630'),
        "Page": ('573535','b99259','fff5c0'),
        "Olive": ('232020','525227','95a752'),
        "Hide": ('24111b','6f3322','c07a43'),
        "Brown": ('33211e','754d26','c19753'),
        "Sea": ('1f3433','79a698','edffef'),
        "Ivory": ('633524','c69a63','fff7d1'),
        "Teeth": ('886051','eac8a4','ffffed'),
        "Skin": ('462022','ad6345','ebae7b'),
        "Flax": ('71604d','dfd5b7','fffbed'),
        "Scarlet": ('501427','a42c26','ff9450'),
        "Snow": ('966049','eedfc1','fffde6'),
        "Paint": ('e14512','ffad33','ffffbd')
    })
    if role=="Warrior": pattern["Skin"]=('48212a','995238','da9969')
    if role=="Spy": pattern["Skin"]=('381523','8b3720','da7939')
    if role=="Preacher": pattern["Skin"]=('501c1c','a25432','ec9759')
    if role=="Wayfarer": pattern["Skin"]=('471923','975137','d47d42')
    RAMPS.update({key:tuple(map(linear,paint)) for key,paint in pattern.items()})
    # Preserve the joint order. Different shoulder widths move the entire arm.
    bones=[]
    for j,parent,x,h,z in BASE_RIG:
        if j.endswith(("Arm","Elbow","Hand")):
            x+=(spread-147)*(1 if x>0 else -1)
        bones.append((j,parent,x,h,z))
    if role=="Preacher":
        bones.append(("RightEquipment","LeftHand",-spread-56,468,15))
    else:
        for side in (1,-1):
            bones.append((side_name(side,"Equipment"),side_name(side,"Hand"),(spread+56)*side,468,15))
    # Two secondary grip joints relax from a fist to an open, splayed hand.
    for side in (1,-1):
        bones.append((side_name(side,"Digits"),side_name(side,"Hand"),(spread+56)*side,425,17))
    rig.BONES[:]=bones
    rig.INDEX.clear()
    rig.REST.clear()
    for i,(name,parent,x,h,z) in enumerate(bones):
        rig.INDEX[name]=i
        rig.REST[name]=Vector((x,h,z))
    arm=rig.rig()
    arm.name=role+" | controls"
    arm.data.name=role+" | skeleton"
    return arm


def gem(label,joint,paint,centre,w,h,d,t=.69,spin=0):
    x,y,z=centre
    corners=[(x+w*cos(spin+i*pi*.5),y+h*sin(spin+i*pi*.5),z) for i in range(4)]
    points=corners+[(x,y,z+d),(x,y,z-abs(d))]
    faces=[(i,(i+1)%4,4) for i in range(4)]+[((i+1)%4,i,5) for i in range(4)]
    mesh(label,joint,paint,points,faces,[t-.12,t+.18,t,t-.23,t+.21,t-.36],False)


def signet(joint,centre,size,side=1,paint="Metal"):
    x,y,z=centre
    gem("Setting",joint,"Bark",(x,y,z),size*1.11,size*1.08,5*side,.56)
    gem("Hammered edge",joint,paint,(x,y,z+4*side),size,size,6*side,.71)
    gem("Inset",joint,"Night",(x,y,z+9*side),size*.645,size*.66,4*side,.61)
    gem("Fire of the sun",joint,"Ray",(x,y,z+12*side),size*.39,size*.4,4*side,.8)


def stud(label,joint,paint,centre,r,shade=.64):
    egg(label,joint,paint,centre,(r,r,r),shade,n=8,bands=4)


def simple_band(label,joint,paint,base,h,w,d,value):
    x,y,z=base
    loft(label,joint,paint,[
        (y-h,w-2,d-2,x,z,value-.18),(y-h+3,w,d,x,z,value-.06),
        (y+h-3,w,d,x,z,value+.11),(y+h,w-3,d-3,x,z,value-.13)],13)


def strip(label,joint,paint,path,tone=.61,steps=2,axis=(0,0,1)):
    return sweep(label,joint,paint,[(*p,tone+.06*sin(i*1.7)) for i,p in enumerate(path)],
                 steps=steps,n=8,axis=axis)


def vane(label,joint,paint,start,end,w,bend=0,lean=0,style=0):
    """A folded plume, notched and picked out along the central quill."""
    a,b=Vector(start),Vector(end)
    delta=b-a
    out=Vector((0,0,1))
    side=out.cross(delta).normalized()
    def place(t,s):
        u=a+delta*t+out*(sin(pi*t)*bend)+side*lean*t*t
        width=w*(.33+.72*sin(pi*t)**.66)*(1 if t<.94 else .06)
        return tuple(u+side*s*width-out*(.17*w*abs(s)))
    rows=(0,.2,.42,.62,.71,.84,.93,1.)
    points,colors,faces=[],[],[]
    for i,t in enumerate(rows):
        for k in (-1,0,1):
            cut=1-.29*(k==(1 if style%2==0 else -1) and i in (3,6))
            points.append(place(t,k*cut))
            colors.append(.23+.52*t+.07*k+.1*(k==0)-.3*(i==6 and k!=0))
        if i>0:
            p=i*3
            for k in (p,p+1):
                faces.append((k-3,k-2,k+1,k))
    mesh(label,joint,paint,points,faces,colors)
    strip("Reed",joint,"OchreLight" if style%2==0 else paint,[
        (*place(0,0),2.1,1.5),(*place(.54,0),1.65,1.4),(*place(.89,0),.5,.38)],.73)


def weights(label,joint,v):
    x,y,z=v.co.x*1000,v.co.z*1000,-v.co.y*1000
    side='Right' if x>0 else 'Left'
    if label=="Leg" or label=="Breeches":
        knee=fade(y,313,249)
        hip=fade(y,386,477)
        heel=fade(y,116,60)
        return normalize({joint:1-knee-hip,side+'Knee':knee-heel,'Hip':hip,side+'Foot':heel})
    if label in ("Wrap","Waist fringe","Tassel","Skirt trim"):
        # Match the upper leg's falloff under the belt. If the middle
        # of the wrap stays with the pelvis, the advancing thigh cuts
        # straight through it. Blend the two steps only near the seam.
        cloth=.975*fade(y,480,390)
        across=fade(x,-53,53)
        return normalize({'Hip':1-cloth,'RightLeg':cloth*across,'LeftLeg':cloth*(1-across)})
    if label in ("Robe","Cassock hem"):
        # The hem splits at the foot. Send each lobe with its own calf,
        # while the shared front stays above a raised knee.
        across=fade(x,-64,64)
        follow=fade(y,474,327)
        kneel=fade(y,333,185)*.91
        return normalize({'Hip':1-follow,'RightLeg':follow*(1-kneel)*across,
            'LeftLeg':follow*(1-kneel)*(1-across),'RightKnee':kneel*follow*across,
            'LeftKnee':kneel*follow*(1-across)})
    if label=="Arm":
        bend=fade(y,644,564)
        wrist=fade(y,486,452)
        return normalize({joint:1-bend,side+'Elbow':bend-wrist,side+'Hand':wrist})
    if label=="Neck":
        t=fade(y,790,848)
        return normalize({'Chest':1-t,'Head':t})
    if label in ("Torso","Tunic","Diagonal sash","Overcoat","Cape piping"):
        t=fade(y,521,640)
        return normalize({'Hip':1-t,'Chest':t})
    return {joint:1.0}


def fit(armature,body):
    if body:rig.bind(body[0],armature,body[1])
    for obj in PARTS:
        if body and obj==body[0]:continue
        label=obj.name.split('.')[0]
        rig.bind(obj,armature,[weights(label,obj["part"],v) for v in obj.data.vertices])
    return PARTS

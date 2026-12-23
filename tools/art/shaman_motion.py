"""Shared procedural shaman poses. Coordinates are right, up, forward in metres.

Bake the same local joint transforms to the reviewer's animation reel and the
standalone Unity trial. Each clip includes its final pose for interpolation.
"""
import struct
from functools import lru_cache
from shaman_grip import clear_staff
from shaman_rites import PERFORMANCES, invoke
from shaman_dawn import founding
from math import sin, cos, pi, radians, sqrt
from mathutils import Euler, Quaternion, Vector
from shaman_rig import BONES, INDEX, REST, fade

FPS=30
CLIPS=(('Idle',150),('Walk',26),('Run',18),('Cast',43),('Pray',90))+tuple((name,40) for name in PERFORMANCES)+(('Founding',133),)
TAU=2*pi


def rotation(x=0,y=0,z=0):
    return Euler((radians(x),radians(y),radians(z)),'XYZ').to_quaternion()


def gait(u,sign,speed):
    # Full stride, not a single step. The ankle travels backwards at exactly
    # ground speed under load. Walk has double support, run has a flight phase.
    t=(u+(0 if sign>0 else .5))%1
    stance=.54-.24*speed
    stride=.69+.59*speed
    start=stride*stance*.5
    if t<=stance:
        return start-stride*t,0,0
    v=(t-stance)/(1-stance)
    s=sin(pi*v)
    # Heel leads up behind the knee, lags the passing leg, then extends.
    travel=stride*(v*v*(3-2*v)-v*(1-stance))
    z=-start+travel-(.031+.028*speed)*s*s*(1-v)
    height=(.084+.102*speed)*s**2*(1+.42*cos(pi*v))
    # Foot pitches down on toe-off. Lift the ankle for the rolling forefoot
    # before returning to a flat sole, with mild dorsiflexion on approach.
    roll=(17+30*speed)*sin(2*pi*v)*s*(1.5+.8*cos(pi*v))
    roll=max(0,roll)+.37*min(0,roll)
    toe=max(0,roll)*pi/180
    height=max(height,.078*(cos(toe)-1)+.117*sin(toe))
    return z,height,roll


def leg_ik(orientation,root,hip,s,ankle,pitch):
    side='Right' if s>0 else 'Left'
    leg,knee,foot=[side+joint for joint in ('Leg','Knee','Foot')]
    thigh=(REST[knee]-REST[leg])*.001
    shin=(REST[foot]-REST[knee])*.001
    origin=root+hip@((REST[leg]-REST['Hip'])*.001)
    delta=ankle-origin
    axis=delta.normalized()
    link=min(delta.length,thigh.length+shin.length-1e-5)
    along=(link**2+thigh.length_squared-shin.length_squared)/(2*link)
    ahead=Vector((s*.11,0,1))
    bend=(ahead-axis*axis.dot(ahead)).normalized()
    upper=along*axis+bend*sqrt(max(0,thigh.length_squared-along*along))
    lower=axis*link-upper
    thigh_q=thigh.rotation_difference(upper)
    shin_q=shin.rotation_difference(lower)
    orientation[leg]=hip.inverted()@thigh_q
    orientation[knee]=thigh_q.inverted()@shin_q
    orientation[foot]=shin_q.inverted()@rotation(pitch,s*5)
    return -max(-1,min(1,upper.z/upper.length))*56


def pose(name,u):
    if name=='Founding':
        return founding(u,rotation,leg_ik,drape)
    if name in PERFORMANCES:
        root,m,legs,leap=invoke(name,u,rotation,leg_ik)
        return drape(root,m,legs,leap,0,0,0,0)
    m={key:Quaternion() for key in INDEX}
    def arc(a,b,c,d):
        return fade(u,a,b)*fade(u,d,c)
    if name=='Pray':
        # Still vigil. Sink onto the right knee, with the rear toes under
        # the heel and the forward sole flat. The staff stays outside the
        # bent leg and the free hand rests above the leading knee.
        root=Vector((.012,.224,-.050))
        hip=m["Hip"]=rotation(0,0,0)
        chest=m["Chest"]=rotation(10,-6,-2)
        m["Head"]=rotation(13,7,1)
        leg_ik(m,root,hip,1,Vector((.126,.123,-.175)),78)
        leg_ik(m,root,hip,-1,Vector((-.113,.078,.172)),0)
        m["LeftArm"]=rotation(-31,-4,-8)
        m["LeftElbow"]=rotation(-29)
        m["RightArm"]=rotation(-30,10,22)
        m["RightElbow"]=rotation(-74)
        grip=hip@chest@m["RightArm"]@m["RightElbow"]
        m["RightEquipment"]=grip.inverted()@rotation(-4,-5,-8)
        m["FrontDrape"]=rotation(-67,-29,-4)
        m["FrontHem"]=rotation(46)
        m["BackDrape"]=rotation(57)
        m["BackHem"]=rotation(25)
        return root,m
    casting=name=='Cast'
    moving=name in ('Walk','Run')
    run=1 if name=='Run' else 0
    idle=name=='Idle'
    breathe=sin(2*TAU*u) if idle else 0
    sway=sin(TAU*u) if idle else 0
    wave=arc(.112,.277,.35,.625) if idle else 0
    beckon=arc(.275,.44,.48,.736) if idle else 0
    turn=arc(.52,.73,.78,.96) if idle else 0
    gather=arc(0,.20,.24,.44) if casting else 0
    release=arc(.24,.445,.525,.785) if casting else 0
    follow=arc(.46,.67,.715,.96) if casting else 0
    leap=sin(pi*max(0,min(1,(u-.265)/.40)))**2 if casting else 0
    # Pelvis advances on the leading leg. The ribcage counter-rotates to
    # balance the arms. Keep the shoulder of the staff free of the crown.
    z=TAU*(u-.025)
    weight=sin(z+.40*run) if moving else 0
    stride=cos(z) if moving else 0
    swing=cos(z-.28) if moving else 0
    if moving:
        up=.429+.034*sin(TAU*u)**2-.008*sin(2*TAU*u)
        if run:
            up=.397+.068*sin(TAU*(u-.15))**2-.005*sin(2*TAU*(u-.15))
        root=Vector(((.023-.011*run)*weight,up,0))
    else:
        root=Vector((.016*sway-.028*gather+.025*release,
                     .474+.005*breathe-.006*wave-.069*gather-.014*release-.073*follow+.176*leap,
                     -.037*gather+.051*release+.031*follow+.009*beckon))
    m["Hip"]=hip=rotation(0,-(9+3*run)*stride+9*gather-10*release+3*sway,2*weight)
    m["Chest"]=rotation(3+2*breathe+4*moving+10*run+19*gather-20*release+25*follow+3*beckon,
                         (18+6*run)*swing+23*gather-10*release+11*wave-20*beckon,-5*weight+6*gather-6*release-3*sway)
    chest=hip@m["Chest"]
    m["Head"]=rotation(-3-1.5*breathe-4*moving-6*run-10*gather+2*release-12*follow-4*wave,
                       -9*swing-21*gather+23*release+14*turn-4*sway+13*wave-10*beckon,2*weight+4*sway)
    leg_angles=[]
    for s,side in ((1,'Right'),(-1,'Left')):
        if moving:
            advance,lift,roll=gait(u,s,run)
            ankle=Vector((.106*s,.078+lift,advance-.006))
        else:
            ankle=Vector((s*.115,.078+.183*leap,-.006+.043*s-.045*leap))
            roll=27*leap
        leg_angles.append(leg_ik(m,root,hip,s,ankle,roll))
        if s>0:
            arm=rotation(-6+(21+10*run)*swing-29*gather-37*release-16*follow-47*wave-6*beckon,
                         9*gather+15*wave+8*beckon+32*release+20*follow+4*run,8+1.8*breathe+12*gather+54*release+29*follow+36*wave-7*beckon+2*run*(1+stride))
            elbow=rotation(-35-6*stride-32*gather-17*release-17*follow-24*run-27*beckon-7*wave)
        else:
            arm=rotation(-3-(28+17*run)*swing-26*gather+13*release-18*follow+6*wave,
                         6*release,-8+1.6*breathe-12*gather-55*release-11*follow-7*beckon)
            elbow=rotation(-21-8*swing-38*gather-17*release-35*run-5*wave)
        m[side+'Arm']=arm
        m[side+'Elbow']=elbow
        if s>0:
            grip=chest@arm@elbow
            shaft=rotation(-5+11*stride-26*gather+24*release+48*follow-24*wave+60*beckon+8*turn,
                           -8-18*release+21*wave,-13+5*stride+2*run-5*run*stride-8*gather+13*release+21*follow-29*wave+37*beckon)
            m['RightEquipment']=grip.inverted()@shaft
    lag=sin(2*TAU*u-.7)*(5+3*run) if moving else 1.3*breathe
    return drape(root,m,leg_angles,leap,run,stride,weight,lag)


def drape(root,m,leg_angles,leap,run,stride,weight,lag):
    front=max(-94,min(-2,min(leg_angles)+2))-3*run-6*leap
    rear=min(48,max(2,max(leg_angles)-5))+6*run+5*leap
    m['FrontDrape']=rotation(front,3*stride,-3*weight)
    m['BackDrape']=rotation(rear,-2*stride,-2*weight)
    m['FrontHem']=rotation(-.34*front+lag-7*leap,0,1.4*weight)
    m['BackHem']=rotation(-.29*rear-lag+9*leap,0,2*weight)
    for joint in BONES[20:]:
        m[joint[0]]=Quaternion()
    return root,m


@lru_cache(None)
def performance(name,count):
    from shaman_fan import follow
    poses=clear_staff([pose(name,i/count) for i in range(count+1)])
    return follow(name,poses,FPS)


def apply(armature,pose,key=None):
    root,m=pose
    hip=armature.pose.bones["Hip"]
    hip.location=root-REST["Hip"]*.001
    if key is not None: hip.keyframe_insert(data_path="location",frame=key)
    for name,q in m.items():
        bone=armature.pose.bones[name]
        bone.rotation_mode='QUATERNION'
        if bone.rotation_quaternion.dot(q)<0: q=-q
        bone.rotation_quaternion=q
        if key is not None: bone.keyframe_insert(data_path="rotation_quaternion",frame=key)


def export_motion(path):
    with path.open('wb') as fp:
        fp.write(struct.pack('<4s3I',b'ACT1',len(BONES),len(CLIPS),FPS))
        for name,count in CLIPS:
            fp.write(struct.pack('<I',count))
            for root,m in performance(name,count):
                fp.write(struct.pack('<3f',*root))
                for joint in INDEX:
                    q=m[joint]
                    fp.write(struct.pack('<4f',q.x,q.y,q.z,q.w))

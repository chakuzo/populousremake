"""Hand attachments. Their pivots and scale changes are driven by the animation rig."""
from troupe import *


def props(role):
    if role=='Warrior':
        dawn()
        sunwheel()
    elif role=='Preacher':
        scripture()
    elif role=='Firewarrior':
        for side in SIDES:
            palm(side_name(side,"Equipment"),1.)
    elif role in ('Spy','Brave'):
        x,h,z=rig.REST['LeftEquipment']
        egg('Tinder','LeftEquipment','Coal',(x,h+24,z+9),(48,34,42))
        simple_band('Lid','LeftEquipment','Metal',(x,h+37,z+8),7,46,41,.68)
        x,h,z=rig.REST['RightEquipment']
        strip('Taper','RightEquipment','Brown',[(x,h-65,z,10,10),(x,h+53,z,19,19)],.58)
        simple_band('Taper','RightEquipment','Metal',(x,h+45,z),8,24,24,.61)
        palm('RightEquipment',.68)


def palm(joint,size):
    x,h,z=rig.REST[joint]
    # Teardrop core, spiral shell of split flame tips. Fixed to the palm but
    # always upright and turning in the breeze, even when the forearm twists.
    def make(paint,rows):
        f=loft('Palm light',joint,paint,[
            (h+39+y*size,r*size,r*size,x+u*size,z+v*size,t) for y,r,u,v,t in rows],11)
        f['light']=True
    make('Ember',[(-25,12,0,0,.41),(6,46,0,0,.69),(31,48,3,2,.96),(64,32,13,0,.93),
                  (95,21,8,0,.77),(143,2,-16,6,.47)])
    for k in range(3):
        a=k*2*pi/3
        def at(y,r,u,offset,t):
            return y,r,u*sin(a+offset),u*cos(a+offset),t
        make('Ember',[at(-13,4,16,-.22,.63),at(16,10,42,-.10,.94),
                      at(40,14,39,.19,.74),at(76+k*5,10,38,.37,.57),at(92+k*11,1,52,.52,.33)])


def dawn():
    joint="RightEquipment"
    x,h,z=rig.REST[joint]
    rows=[(-43,-72,11),(0,0,13),(33,48,20),(44,72,16)]
    strip('Dawn',joint,'Night',[(x,h+y,z+t,r,r) for y,t,r in rows],.68,axis=(1,0,0))
    egg('Dawn',joint,'Metal',(x,h-43,z-72),(24,22,20),.73,n=9,bands=5)
    strip('Arc',joint,'Metal',[(x,h+y,z+t,16,15) for y,t in ((-33,136),(-18,87),(28,58),(65,37),(105,44))],.73,axis=(1,0,0))
    # Swept silhouette with a narrow warm edge and a turquoise fuller.
    rows=[(34,58,39),(47,96,57),(48,148,43),(61,231,47),(86,282,40),(125,333,22),(169,364,1)]
    def stripe(ink,u,v,a,b,t):
        points,tones,faces=[],[],[]
        for i,(y,k,w) in enumerate(rows):
            for j,dx in ((u,a),(v,b)):
                points.append((x+dx*min(1,w/25),h+y+j*w,z+k))
                tones.append(t+.075*sin(i*2.3)+.15*i/7)
            q=2*i
            if i: faces.append((q-2,q-1,q+1,q))
        mesh('Dawn',joint,ink,points,faces,tones)
    for side in SIDES:
        stripe('Ivory',-1,-.56,0,side*9,.84)
        stripe('Sea',-.56,.09,side*9,side*14,.51)
        stripe('Royal',.09,.48,side*14,side*11,.63)
        stripe('Metal',.48,1,side*11,0,.64)
        stud('Finial',joint,'Ray',(x+side*14,h+34,z+56),12,.74)


def sunwheel():
    joint="LeftEquipment"
    x,h,z=rig.REST[joint]
    centre=Vector((x-68,h-4,z+66))
    f=Vector((-.79,0,.61))
    r=Vector((.61,0,.79))
    def at(row,u,k):
        radius,depth,tone=row
        a=TAU*u
        flare=1+.046*cos(8*a)
        p=centre+f*depth+r*(radius*flare*cos(a))+Vector((0,radius*sin(a)*1.12*flare,0))
        return p,tone+.052*sin(2*a)+.064*sin(a)
    def rim(ink,rows):
        surface('Eclipse',joint,ink,rows,31,at,caps=False)
    rim('Hide',[(2,-25,.14),(99,-17,.49),(126,-4,.62),(135,23,.57)])
    rim('Royal',[(131,22,.27),(107,37,.64),(77,49,.77),(25,57,.43),(1,66,.28)])
    rim('Metal',[(127,-6,.26),(133,3,.58),(136,24,.88),(128,32,.68),(116,36,.8),(113,27,.31)])
    rim('Metal',[(53,51,.48),(49,59,.83),(38,65,.67),(32,63,.37)])
    rim('Ray',[(32,63,.46),(24,75,.76),(1,86,.97)])
    for i in range(8):
        a=i/8
        p=at((68,60,.53),a,0)[0]
        q=at((109,43,.44),a,0)[0]
        mark=(p+q)*.5
        strip('Sun ray',joint,'Metal',[(*p,3,2),(*mark,9,6),(*q,2,1)],.69,axis=f)
        stud('Boss',joint,'Ivory',at((121,35,0),a+.0625,0)[0],5,.78)


def scripture():
    joint="RightEquipment"
    x,h,z=rig.REST[joint]
    for s in SIDES:
        def point(u,y,v):
            return (x+s*u,h+y+.27*u,z+v)
        for ink,w,d,b,t,val in [('Hide',201,123,-13,-3,.53),('Metal',197,121,-6,-2,.74),
                                 ('Page',190,112,-1,12,.72),('Ivory',188,111,12,16,.82)]:
            points=[point(u,y,v) for y in (b,t) for u,v in ((0,-d),(w,-d),(w,d),(0,d))]
            faces=[(0,3,2,1),(4,5,6,7)]+[(k,(k+1)%4,(k+1)%4+4,k+4) for k in range(4)]
            mesh("Sermon",joint,ink,points,faces,[val-.21]*4+[val-.15,val,val+.06,val-.11],False)
        for k in range(7):
            v=k*22-68
            cord('Ink',joint,'Chestnut',[point(32,17,v),point(142+(k%3)*8,17,v)],2.7,.49,steps=1)
        for u in (8,179):
            cord("Page border",joint,"Metal",[point(u,18,-109),point(u,18,109)],3,.62,axis=(0,1,0))
    cord('Spine',joint,'Night',[(x,h-10,z-122),(x,h-10,z+122)],16,.61,axis=(0,1,0))
    strip('Bookmark',joint,'Royal',[(x-19,h+23,z+50,12,1),(x-19,h+25,z+119,12,2),
                                    (x-21,h-29,z+133,11,2),(x-29,h-80,z+119,8,2)],.66,axis=(0,1,0))

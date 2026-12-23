"""Continuous skin from both cuffs to the clavicles.

All profiles use the sketch coordinate system of pigment.loft. The two openings
in the rib cage have exactly as many edges as a cross section of the arm.
Each section turns from horizontal at the biceps to vertical on the chest.
"""
from math import cos, pi, sin
from pigment import mesh, blend, loft, spline
from shaman_rig import bind, fade, normalize


def section(rows,h):
    for low,high in zip(rows,rows[1:]):
        if low[0]<=h<=high[0]:
            t=(h-low[0])/(high[0]-low[0])
            return tuple(blend(a,b,t) for a,b in zip(low,high))
    raise ValueError("Missing contour at "+str(h))


def band(label,joint,paint,arm,low,high,thickness=6,brightness=.56):
    """A cuff with sloped sides, sized along a moving arm rather than a cylinder."""
    bevel=min((high-low)*.28,3.1)
    anchors=[low,low+bevel]+[p[0] for p in arm if low+bevel+1<p[0]<high-bevel-1]+[high-bevel,high]
    pieces=[]
    for h in anchors:
        _,w,d,x,z,_=section(arm,h)
        f=(h-low)/(high-low)
        rounded=min(1.,min(high-h,h-low)/bevel)
        space=thickness-1.8*(1-rounded)
        t=brightness-.28*(1-rounded)+.17*(f-.5)
        pieces.append((h,w+space,d+space,x,z,t))
    loft(label,joint,paint,pieces,26)


def sculpt(trunk,neck,arms,span,bulk,carve,hero=False):
    points,tones,faces,skin=[],[],[],[]
    ribs=24
    radius=36*bulk if hero else 44*bulk
    reach=span-radius
    openings=[698,714,731,748,764,777,787]
    # A recess on each side, four edges wide, six edges tall.
    around=2*(4+len(openings)-1)

    def add(x,h,z,t,shoulder=0.):
        points.append((x,h,z))
        tones.append(t)
        side='Right' if x>0 else 'Left'
        if shoulder:
            bend=fade(h,642,565)
            wrist=fade(h,477,454)
            weights={'Chest':1-shoulder,side+'Arm':shoulder-bend,
                     side+'Elbow':bend-wrist,side+'Hand':wrist}
        else:
            chest=fade(h,520,637)
            head=fade(h,798,843)
            weights={'Hip':1-chest,'Chest':chest-head,'Head':head}
        skin.append(normalize(weights))
        return len(points)-1

    def bridge(lower,upper):
        assert len(upper)==len(lower)
        for i in range(len(upper)):
            j=(i+1)%len(upper)
            if None not in (lower[i],lower[j],upper[i],upper[j]):
                faces.append((lower[i],lower[j],upper[j],upper[i]))

    def arc(row,angle):
        h,w,d,cx,cz,t=row
        return cx+w*sin(angle),h,cz+d*cos(angle),t+.074*cos(angle+.57)+.023*cos(3*angle+.33)

    # Keep the painter's contours on the sternum but narrow each side
    # just below the armpit, leaving room for the triceps to sweep back.
    lower=[row for row in trunk if row[0]<openings[0]]
    shoulder=[section(trunk,h) for h in openings]
    collar=[section(neck,795)]+[row for row in neck if row[0]>795]
    rings=[]
    for k,row in enumerate(lower+shoulder+collar):
        ring=[]
        cross=k-len(lower)
        for i in range(ribs):
            lateral=abs(i%12-6)
            if 0<cross<len(shoulder)-1 and lateral<2:
                ring.append(None)
                continue
            a=i*2*pi/ribs
            x,h,z,t=arc(row,a)
            if cross<len(shoulder):
                (x,h,z),t=carve(x,h,z,a,k,t)
                v=fade(h,594,690)*fade(h,790,700)
                w=fade(abs(sin(a)),.36,.99)
                x=blend(x,max(0,min(1,(reach-10)/row[1]))*x,v*w)
                # Sculpt the collarbone and depression at the base of the neck.
                if z>0 and h>700:
                    ridge=fade(h,742,761)*fade(h,780,761)*fade(abs(x),0,37)
                    t+=.071*ridge
                    z+=2.5*ridge
                t-=.11*fade(abs(x),reach*.63,reach)*v
            ring.append(add(x,h,z,t))
        if rings: bridge(rings[-1],ring)
        else: faces.append(tuple(reversed(ring)))
        rings.append(ring)
    faces.append(tuple(rings[-1]))

    for side in (-1,1):
        begin=6 if side>0 else 18
        def edge(j,k):
            return rings[len(lower)+k][begin+j*side]
        # From the middle of the front crease, up and over the shoulder
        # and down the back, then across the bottom under the armpit.
        rim=([edge(-2,i) for i in range(3,6)]+
             [edge(i,6) for i in range(-2,2)]+
             [edge(2,i) for i in range(6,0,-1)]+
             [edge(i,0) for i in range(2,-2,-1)]+
             [edge(-2,i) for i in range(3)])
        assert len(rim)==around
        if side<0:rim=[rim[0]]+rim[:0:-1]
        prev=None
        for row in arms[side]:
            if row[0]>690:break
            ring=[]
            for i in range(around):
                a=i*2*pi/around
                x,h,z,t=arc(row,a)
                if not hero:t+=.041*sin(3*a+h*.006)+side*.071*sin(a)
                ring.append(add(x,h,z,t,1))
            if prev: bridge(prev,ring)
            else: faces.append(tuple(reversed(ring)))
            prev=ring

        depth=(50 if hero else 60)*bulk
        cap=[]
        for j in range(4):
            ring=[]
            for i in range(around):
                a=i*2*pi/around
                top=side*sin(a)
                outer=(top+1)*.5
                x=(span+16+radius*1.11*top,span+12+radius*1.04*top,
                   span+6+radius*.77*top,span-10+radius*.46*top)[j]
                y=(701+3*top,724+15*top,745+34*top,748+43*top)[j]
                z=(.93,1.,1.055,.99)[j]*depth*cos(a)
                t=(.43,.46,.49,.49)[j]+(.12,.2,.22,.17)[j]*outer+.07*cos(a)
                influence=(1,.86+.13*outer,.52+.26*outer,.18+.24*outer)[j]
                if j==3:
                    # The deltoid sweeps into the trapezius. Meet the narrower
                    # shoulder line without disturbing the high point of the cap.
                    px,ph,pz=points[rim[i]]
                    x=blend(x,abs(px),.26)
                    z=blend(z,pz,.36)
                    y=blend(y,ph,.23)+3*outer
                ring.append((side*x,y,z,t,influence))
            cap.append(ring)
        # Two extra edge loops keep the highlight round when the arm lifts.
        paths=[spline(list(rail),2) for rail in zip(*cap)]
        for rail in zip(*paths):
            ring=[add(*vertex) for vertex in rail]
            bridge(prev,ring)
            prev=ring
        bridge(prev,rim)
    actor=mesh("Upper body","Chest","Skin",points,faces,tones)
    # A single shared edge loop across each attachment is important. A
    # duplicate position with two weights would split under a raised arm.
    if len(actor.data.vertices)-len(actor.data.edges)+len(actor.data.polygons)!=2:
        raise ValueError("Open shoulder seam")
    return actor,skin


def fit(body,armature):
    obj,skin=body
    bind(obj,armature,skin)

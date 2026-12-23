"""Profiles and headpieces for all six inhabitants, built around the live eye line."""
from math import sin, cos, sqrt, pi
from troupe import (loft, egg, cord, strip, stud, signet, gem, vane, simple_band, sweep,
                    surface, mesh, clamp, SIDES, TAU, side_name, WEIGHT, SPREAD)


def eye(role,s,w):
    # Concentric curved patches share one convex profile. Their corners
    # turn around the cheek, keeping both irises readable in three-quarter view.
    h=dict(Brave=8.15,Warrior=6.6,Firewarrior=8.25,Preacher=7.2,Spy=6.1,Wayfarer=9.2)[role]
    tilt=2.55 if role in ('Warrior','Spy') else 1.7 if role=='Firewarrior' else .5
    root='Head'
    def patch(label,hue,wide,tall,tone,extra,n=18,d=0,raise_y=0):
        vertices=[]
        brightness=[]
        faces=[]
        for k,r in enumerate((0,.44,.8,1.)):
            for j in range(n if k else 1):
                angle=j*TAU/n
                U,V=cos(angle)*r,sin(angle)*r
                a=U*wide+d
                # Clip the upper iris to the lid, as in a softly shaded
                # almond eye. Leave a little white only at the bottom.
                line=891+tilt*a/20
                v=raise_y+V*tall*(1-.44*U*U)
                if label in ('Iris','Amber','Pupil'):
                    cap=(h-1.1)*sqrt(max(.02,1-(a/18.8)**2))*(1-.41*(a/18.8)**2)
                    if v>cap:v=cap+.11*(v-cap)
                y=line+v+.61*r*r
                z=92.8-.255*a-.0082*a*a+extra-(y-891)**2*.016
                vertices.append((s*w*(33+a),y,z))
                brightness.append(tone+(-.11*V if hue=='Teeth' else -.125*V)-.14*r**3)
            if not k:continue
            base=1+(k-1)*n
            for j in range(n):
                i=base+j
                tail=base+(j+1)%n
                indices=(0,i,tail) if k==1 else (i-n,i,tail,tail-n)
                faces.append(indices if s>0 else tuple(reversed(indices)))
        mesh(label,root,hue,vertices,faces,brightness)
    patch("Eyelid","Ink",21.8,h+1.45,.18,.6,22,0,.9)
    patch("Eyes","Teeth",18.9,h-.34,.87,1.47,22)
    patch("Iris","Ink",9.7,h+1.66,.22,2.64,18,-.88,2.32)
    patch("Amber","Brown",8.24,h+.43,.55,3.18,18,-.88,2.45)
    patch("Pupil","Ink",5.75,h-1.86,.13,3.8,16,-.88,2.0)
    patch("Glint","Light",1.74,1.75,1.,4.65,10,-.88-3.7*s,min(3.4,h*.43))
    # The top line ends in a small hook. Keep a light stroke below it
    # on the outer cheek instead of ringing the entire eye in black.
    strip("Liner",root,"Ink",[(s*w*x,y,z,a,b) for x,y,z,a,b in
        [(15,893-tilt,97,.55,1.2),(24,890+h,96,1.45,2.4),(35,891.4+h,94,2.3,3),
         (46,889+h+tilt*.61,89,1.86,2.6),(55,894+tilt,82,1.1,1.8),(58,895+tilt,79,.39,1)]],.16)


def face(role):
    warrior=role=="Warrior"
    priest=role=="Preacher"
    spy=role=="Spy"
    wild=role=="Wayfarer"
    fire=role=="Firewarrior"
    w=1.09 if warrior else .955 if fire else 1.04 if priest else 1.
    bone="Head"
    def cheeks(x,y,z,a,k,t):
        f=max(0,cos(a))
        features=sin(2*a)**2
        base=max(0,min(1,(887-y)/58))
        width=1+base*(.09 if warrior else -.13 if fire or spy else .035 if role=="Brave" else -.045)
        chin=-6 if priest else 3 if role=="Brave" else -2 if fire else 0
        return ((x*w*width,y+chin*base*base,z+f**.72*features*((8 if priest else 10) if k in (4,5,6) else 5)),
                t-.13*features*f*(k in (3,7,8))+.045*f*features*(k in (5,6)))
    loft("Jaw",bone,"Skin",[
        (811,23,32,0,37,.17),(819,42,49,0,36,.33),(830,63 if warrior else 51,63,0,28,.45),
        (844,75 if warrior else 66,73,0,18,.49),(858,74,76,0,17,.52),
        (870,80,83,0,8,.53),(885,88,87,0,3,.64),(895,89,89,0,1,.43),
        (905,88,92,0,1,.42),(914,88,94,0,1,.61),(934,86,92,0,1,.64),
        (967,82,85,0,0,.63),(988,64,71,0,-3,.69),(1001,43,55,0,-4,.73),
        (1009,22,30,0,-4,.65),(1013,5,8,0,-5,.45)],32,cheeks)
    if spy:
        hood()
    if not spy:
        nose=1.21 if warrior else .83 if fire else 1.07 if priest else .93
        depth=3 if priest else -2 if wild or fire else 0
        loft("Nose",bone,"Skin",[(862,nose*10,10,0,93,.28),(866,nose*17,14,0,96,.41),
            (872,nose*14,19+depth,0,98,.64),(879,nose*12,15,0,98,.74),
            (888,nose*10,13,0,94,.62),(910,9,9,0,91,.47)],14)
        for s in SIDES:
            egg("Nostril",bone,"Chestnut",(8.65*nose*s,866,109),(2.9,1.4,1.2),.17,8,4)
        l,r=(0,-2) if warrior else (-1,-1) if priest else (2,6) if fire else (6,4) if wild else (3,5)
        strip("Lip",bone,"Cheek",[(-27,847+l,90,1.5,2),(-9,850,95,2.8,4),(0,848,97,3,3),
                                (10,850,95,3,4),(26,847+r,90,1.4,2)],.38)
        strip("Smile",bone,"Horsehair",[(-27,846+l,91,.92,2),(-10,846,96,2,4),(0,846,97,1.6,4),
                                (11,846,96,2,4),(26,846+r,91,.88,2)],.14)
        strip("Chin",bone,"Cheek",[(-21,843+l,92,1.4,2),(0,841,95,3.8,4),(21,843+r,92,1.6,2)],.56)
        for s in SIDES:
            egg("Ear",bone,"Skin",(86*w*s,877,2),(16,27,17),.5,10,5,s*5)
            egg("Lobe",bone,"Cheek",(92*w*s,877,12),(8,17,10),.38,8,4,s*6)
            if wild:continue
            stud("Stud",bone,"Honey",(91*w*s,859,14),7,.73)
            if warrior or role=="Firewarrior":continue
            cord("Earring",bone,"Metal",[(92*w*s,860,14),(104*w*s,840,15),
                (92*w*s,820,16),(80*w*s,840,15),(92*w*s,860,14)],4,.8,steps=1)
    for s in SIDES:
        x=33*s*w
        def curve(label,paint,path,t):
            strip(label,bone,paint,[(u*s*w,y,z,a,b) for u,y,z,a,b in path],t)
        eye(role,s,w)
        stress=5 if warrior or spy else -2 if priest else 1 if fire else -1
        curve("Orbit","Skin",[(6,910-stress,94,5,3),(26,913-stress,91,10,9),
                              (46,919,80,10,9),(67,914,64,4,4)],.6)
        thick=7.4 if warrior else 6.2 if priest or wild else 5.45
        shade="Snow" if priest else "Chestnut" if wild else "Horsehair"
        curve("Brow",shade,[(10,911-stress,102,1.65,2.8),(26,912-stress,99,thick,6.6),
                            (46,915+(2 if fire and s>0 else 0),91,thick*.86,5),
                            (61,912,76,3.3,4),(68,908,64,1.3,3)],.68 if priest else .28)
        if fire:
            curve("Kindle","Coal",[(23,872,95,1.3,3),(39,869,89,4.8,5),(62,876,72,3.3,4),(81,887,37,1.3,4)],.63)
            curve("Flare","Honey",[(39,877,90,1,2),(53,879,82,2.3,3),(72,887,54,.7,2)],.85)
            stud("Sunmark",bone,"Honey",(s*24,862,94),2.86,.94)
        elif wild:
            for j in range(5):
                u=23+j*8
                stud("Freckle",bone,"Chestnut",(u*s,878-7*(j%2),98-.006*u*u-2*(j>2)),1.7,.35)
        if warrior:
            curve("Warpaint","Royal",[(21,875,94,3,4),(40,874,87,6,5),(73,884,63,8,6),(93,895,24,6,4)],.68)
            curve("Warpaint","Ray",[(39,860,88,2,3),(60,869,77,2,3),(78,876,59,3,3)],.74)
        if priest:
            curve("Age","Chestnut",[(43,881,86,.6,1),(51,881,78,2,2),(64,886,70,1.1,1)],.64)
            curve("Faith","Snow",[(0,928,96,3,3),(18,943,96,5,5),(38,939,89,5,5),(77,925,51,5,6),(86,915,24,4,3)],.94)
            curve("Faith","Snow",[(1,945,97,3,3),(21,955,94,3,4),(41,950,88,3,3),(76,936,52,3,3)],.92)
    if priest:
        # A beard and swept white sideburns give the teacher his own
        # silhouette. Leave clearance at the mouth during speech.
        for s in SIDES:
            strip("Whiskers",bone,"Page",[(s*83,924,36,7,8),(s*89,892,28,12,9),
                (s*78,858,34,11,10),(s*62,839,50,14,11),(s*43,825,66,11,11),
                (s*23,814,75,5,5)],.84)
        for j in range(-3,4):
            strip("Beard",bone,"Snow" if not j%2 else "Page",[(j*11,830,90-1.4*j*j,8,6),
                (j*10,819,94-1.5*j*j,10,9),(j*7,804+abs(j),96-j*j,9,7),
                (j*5,779+3*j*j,88-j*j,1.2,2.5)],.64+.054*j)
        gem("Benediction",bone,"Snow",(0,965,86),10,14,6,.96)
    elif not spy:
        hair(role,w)


def hair(role,w):
    wild=role=="Wayfarer"
    warrior=role=="Warrior"
    brave=role=="Brave"
    fire=role=="Firewarrior"
    joint="Head"
    hue="Chestnut" if wild else "Horsehair"
    def line(x,y,z,a,i,t):
        q=clamp((1003-y)/68)
        lock=sin(a*12-i*.67)
        return (x*w+lock*3,y-(1-cos(a))*q*50+lock*3,z-3*lock),t+.096*lock
    loft("Hair",joint,hue,[(937,85,92,0,1,.17),(945,95,99,0,-1,.37),(969,102,105,0,-4,.4),
        (990,94,98,0,-12,.54),(1013,70,75,0,-20,.44),(1029,20,38,0,-36,.37)],32,line)
    for s in SIDES:
        strip("Side hair",joint,hue,[(s*73*w,890,57,5,5),(s*84*w,918,47,13,12),
            (s*80*w,949,60,14,16),(s*53*w,973,73,17,14),(s*2,999+(s>0)*2,76+(s>0)*3,15,11)],.45,3)
    if not wild:
        def round_head(x,y,z,a,i,t):
            return (x*w,y-14*(1-cos(a))+sin(3*a+1)*3,z),t
        loft("Headband",joint,"Metal" if warrior else "Royal",[(927,92,97,0,0,.38),(932,99,103,0,0,.79),
            (943,100,103,0,0,.6),(951,101,106,0,0,.75),(963,100,105,0,0,.57),
            (967,96,98,0,0,.38)],26,round_head)
    if warrior:
        for s in SIDES:
            # The broad crown is now reserved for the shaman.
            sweep("White horn",joint,"Ivory",[(s*68,943,1,29,29,.42),
                (s*116,961,5,32,28,.73),(s*155,992,-4,21,18,.86),
                (s*173,1031,-27,10,11,.95),(s*167,1055,-38,2,1,.82)],3,10,stripes=.89)
            egg("Horn base",joint,"Hide",(s*91,947,4),(22,34,36),.55,10,6,-6*s)
            egg("Binding",joint,"Metal",(s*107,956,6),(8,33,35),.76,9,5,-5*s)
        signet("Head",(0,956,107),15)
        egg("Hair knot",joint,hue,(0,947,-92),(56,48,50),.42,14,7)
        return
    if wild:
        for i in range(-3,4):
            strip("Tail",joint,hue,[(i*12,969,-72,21,18),(i*18,920,-94,23,27),
               (i*18,875,-89,25,28),(i*19-6,822,-80,26,27),(i*17-20,789+12*cos(i),-83,4,6)],.48+.088*cos(i*3),2)
    if brave:
        egg("Knot",joint,hue,(3,1034,-56),(52,55,55),.46,18,8,14)
        simple_band("Hair tie",joint,"Honey",(0,1006,-53),10,58,62,.72)
        for i in (-1,0,1):
            strip("Braid",joint,hue,[(i*21-38,1007,-11,8,9),(i*21-36,1046,-4,16,16),
                (i*21-18,1081,-34,18,18),(i*21+11,1077,-97,18,16),(i*21+16,1041,-115,6,8)],.58,3)
    if wild:
        for i in range(10):
            a=i*TAU/10
            strip("Locks",joint,hue,[(69*sin(a),969,68*cos(a),28,26),(83*sin(a),1006,70*cos(a)-24,32,25),
                (91*sin(a),1022+17*cos(a*3.2),70*cos(a)-75,21,21),
                (107*sin(a),1040+26*cos(a*2),70*cos(a)-99,2,2)],.47+.07*sin(a*3))
    if fire:
        for i in range(13):
            a=i*.19-.67
            vane("Scarlet crest",joint,"Scarlet",(-3+7*cos(i*2),954+52*cos(a),-78*sin(a)),
                 (14*sin(i*1.3),992+110*cos(a),-167*sin(a)-22),24,16,17,i)
        gem("Flare pin",joint,"Metal",(2,945,107),13,16,8,.84)



def hood():
    # The hood is open in front, with a rolled gold edge framing the eyes.
    rows=[
        (0,168,126,751,0),(1,139,132,827,0),(2,117,127,918,0),
        (3,101,123,995,0),(4,83,113,1027,-3),(5,37,55,1049,-13),
        (6,11,32,1049,-31)]
    def at(row,u,k):
        i,w,d,y,z=row
        a0=(.66,.76,.69,.19,.0,.0,0)[i]
        a=a0+(TAU-2*a0)*u
        f=cos(a)
        fold=cos(a*9+i*.93)
        height=(0,4,0,-26,-21,-13,0)[i]
        p=((w+fold*3)*sin(a),y+height*f,z+(d+fold*2)*f)
        c=(.27,.46,.54,.47,.54,.53,.42)[i]+.061*fold
        return p,c
    surface("Hood","Head","Royal",rows,29,at,closed=False,caps=False)
    for s in SIDES:
        def path(lift):
            return [(104*s,773,99+lift,7,5),(91*s,852,94+lift,7,5),(79*s,912,96+lift,7,6),
                (67*s,938,104+lift,7,5),(36*s,950,118+lift,7,5),(0,961,132+lift,7,5)]
        strip("Hood trim","Head","Metal",path(0),.71,steps=3)
        strip("Welt","Head","Night",[(x,y+10,z,12,8) for x,y,z,w,d in path(-5)],.47,3)
        for i in (1,2,3):
            u=i/4
            gem("Hood pattern","Head","Metal",(s*(14+70*u),988-u*49,124-47*u*u),7,10,3,.69)
        # Roll the unlit inside inwards so the collar is solid from above.
        strip("Lining","Head","Ink",[(s*81,815,84,20,21),(s*85,880,69,20,35),
            (s*68,929,76,22,37),(s*44,946,77,23,38),(0,957,87,19,43)],.41)
    def wrap(x,y,z,a,k,t):
        return (x,y+max(0,cos(a))**4*(3*k)+4*sin(a*2+k*.39),z),t
    loft("Veil","Head","Night",[(788,64,65,0,11,.25),(805,78,81,0,15,.5),
        (830,91,93,0,11,.58),(839,92,96,0,9,.48),(858,92,100,0,9,.72),
        (862,91,96,0,10,.66),(865,88,93,0,9,.45)],21,wrap)
    for i in range(3):
        strip("Scarf","Chest","Royal" if i<2 else "Night",[
            (-124,782-i*15,66,20,18),(-87,778-i*22,113,23,19),
            (8,754-i*21,135,24,21),(101,751-i*18,109,22,19),(148,787-i*11,72,19,21)],.6-i*.08)
    signet("Chest",(-74,746,139),21)

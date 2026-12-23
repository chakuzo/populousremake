"""Weighted forearms, hands, torsos and footwear shared by the settlement cast."""
import upper_body
from math import sin, cos, sqrt, pi
from troupe import (loft, egg, cord, strip, stud, signet, gem, simple_band, sweep,
                    clamp, SIDES, TAU, side_name, WEIGHT, SPREAD)


def frame(role):
    w=WEIGHT[role]
    wide=SPREAD[role]
    fighter=role=="Warrior"
    spy=role=="Spy"
    priest=role=="Preacher"
    gatherer=role=="Wayfarer"
    cloth="Olive" if gatherer else "Night"
    chest=159*w
    def chest_shape(x,h,z,a,i,t):
        f=max(0,cos(a))
        return (x,h,z+5*f),t-.12*max(0,cos(a*3))**5*f
    # The belt covers the gradient between the ribcage and the pelvis.
    trunk=[
        (427,110,75,0,0,.31),(448,133,89,0,-2,.37),(478,142,89,0,-4,.45),
        (503,128*w,85,0,0,.34),(523,113*w,78,0,0,.26),(545,108*w,72,0,0,.50),
        (572,106*w,79,0,2,.56),(615,119*w,82,0,2,.52),(650,133*w,92,0,0,.53),
        (671,147*w,98*w,0,3,.56),(706,chest,112*w,0,5,.63),
        (733,chest+3,104*w,0,8,.62),(756,chest-3,99*w,0,7,.56),
        (771,wide-10,86*w,0,4,.6),(785,113*w,71*w,0,-4,.56),
        (799,76*w,58*w,0,-5,.49),(809,53,48,0,-8,.26)
    ]
    neck=56*w
    column=[(747,98*w,65,0,2,.45),(791,neck+7,55,0,0,.52),
        (802,neck,52*w,0,3,.25),(829,neck-6,47*w,0,1,.25),
        (854,50*w,45*w,0,6,.48)]
    contours={}
    for side in SIDES:
        contours[side]=arm(role,side,wide,w)
        legs(role,side,w)
    if spy or priest:
        loft("Torso","Chest",cloth,trunk,22,chest_shape)
        loft("Neck","Chest","Skin",column,16)
        return None
    return upper_body.sculpt(trunk,column,contours,wide,1.27 if fighter else w,chest_shape)


def arm(role,s,span,w):
    right=s>0
    upper=side_name(s,'Arm')
    elbow=side_name(s,'Elbow')
    hand=side_name(s,'Hand')
    muscular=role in ("Warrior","Firewarrior")
    spy=role=="Spy"
    wild=role=="Wayfarer"
    warrior=role=="Warrior"
    w=1.27 if warrior else w
    # The heads of the bicep and the forearm taper into opposite sides of
    # the elbow. All skin through that hinge is one continuous surface.
    rows=[(454,22,23,56,17,.34),(476,25,23,56,15,.59),(489,26,26,55,10,.36),
        (510,29,34,54,6,.54),(533,36,39,52,1,.63),(555,41,44,49,-5,.68),
        (571,38,41,47,-8,.61),(591,34,35,45,-15,.46),(601,33,34,44,-17,.49),
        (613,36,36,41,-13,.48),(628,40,43,37,-8,.57),(655,48,51,30,1,.64),
        (683,49,53,22,1,.57),(706,49,49,15,0,.52),(723,48,54,13,0,.48),
        (750,54,63,9,2,.62),(770,50,57,4,4,.7),(786,34,42,1,0,.63),(791,14,23,-3,0,.44)]
    def amount(x,h,z,a,k,t):
        return (x,h,z),t+.041*sin(3*a+h*.006)+s*.071*sin(a)
    contour=[(y,a*w,b*w,s*(span+x),z,t) for y,a,b,x,z,t in rows]
    if spy or role=="Preacher":
        loft("Arm",upper,"Skin" if not spy else "Night",contour,14,amount)
    # Paired bands accent the large changes in silhouette mid-swing.
    if muscular:
        upper_body.band("Shoulder band",upper,"Royal",contour,659,697,6,.58)
        for centre in (663,693):
            upper_body.band("Edge",upper,"Metal",contour,centre-4,centre+4,8.5,.72)
    if spy or role=="Preacher":
        loft("Sleeve",upper,"Night" if spy else "Flax",[
            (656,53*w,58*w,s*(span+32),-3,.31),
            (667,58*w,61*w,s*(span+30),0,.54),(688,57*w,65*w,s*(span+20),1,.68),
            (739,68*w,76*w,s*(span+8),0,.51),(769,62*w,74*w,s*(span+1),0,.7),
            (788,42*w,57*w,s*(span-6),0,.63),(794,23*w,45*w,s*(span-9),2,.4)],14)
        simple_band("Sleeve piping",upper,"Royal" if role=="Preacher" else "Metal",
                    (s*(span+30),667,0),7,62*w,64*w,.68)
    if not wild:
        guard="Hide" if role!="Preacher" else "Flax"
        high=553 if muscular else 530
        upper_body.band("Cuff",elbow,guard,contour,478,high+3,6)
        for centre in (485,high-3):
            upper_body.band("Cuff trim",elbow,"Metal",contour,centre-5,centre+5,9,.74)
        if muscular:
            gem("Wrist plate",elbow,"Honey",((span+52)*s,519,47*w),15,28,7,.68)
    # The inner finger arc is a small secondary pivot. The wider terminal
    # profile lets a raised open hand read at normal gameplay distance.
    x=(span+56)*s
    egg("Palm",hand,"Skin",(x,448,18),(31*w,32*w,23*w),.57,12,6)
    grip=side_name(s,'Digits')
    for k in range(4):
        v=k-1.5
        y=[387,382,385,390][k]
        x0=x+s*(v*14-2)
        x1=x+s*(v*19-3)
        sweep("Finger",grip,"Skin",[(x0,432,18,9*w,12,.41),(x0,421,16,9*w,11,.57),
              (x+s*(v*16-2),402,18,7.6*w,10,.64),(x1,y+4,23,6.8*w,8,.56),
              (x1,y,26,4.8*w,5,.46)],steps=1,n=8)
    strip("Thumb",hand,"Skin",[
        (x-10*s,465,24,12*w,13*w),(x-21*s,450,39,14*w,14*w),
        (x-15*s,441,49,12*w,11*w),(x-9*s,441,50,5*w,6*w)],.61)
    return contour


def legs(role,s,w):
    leg=side_name(s,'Leg')
    shin=side_name(s,'Knee')
    foot=side_name(s,'Foot')
    spy=role=="Spy"
    heavy=role=="Warrior"
    wild=role=="Wayfarer"
    k=1+(w-1)*.49
    profile=[(64,26,29,101,-6,.31),(87,29,32,101,-7,.49),(118,29,32,99,-2,.41),
        (153,33,40,97,2,.51),(180,40,45,96,3,.6),(208,44,49,93,6,.59),(223,42,47,92,9,.52),
        (249,39,42,91,17,.46),(269,40,42,89,23,.55),(281,40,45,89,23,.62),
        (299,43,48,87,19,.47),(315,44,51,85,18,.49),(342,51,61,82,12,.58),
        (373,55,68,78,3,.52),(392,58,70,75,2,.41),(408,55,62,72,-1,.36),
        (453,57,59,71,-1,.31),(478,51,56,68,-3,.29)]
    loft("Leg",leg,"Night" if spy else "Skin",[(y,a*k,b*k,z*s,c,t) for y,a,b,z,c,t in profile],16)
    cloth="Olive" if wild else "Night" if spy or heavy else "Bark"
    loft("Breeches",leg,cloth,[(340,52*k,64*k,82*s,12,.24),(346,57*k,67*k,82*s,10,.45),
        (364,60*k,70*k,78*s,9,.56),(379,63*k,74*k,78*s,6,.41),
        (392,62*k,77*k,76*s,2,.64),(427,66*k,78*k,74*s,0,.44),(472,62*k,70*k,70*s,0,.31)],15)
    if not wild:
        boot="Night" if spy else "Hide"
        top=223 if heavy or spy else 175
        loft("Gaiter",shin,boot,[(82,31*k,33*k,101*s,-6,.22),(91,36*k,36*k,100*s,-4,.45),
             (124,35*k,41*k,99*s,0,.58),(147,39*k,43*k,98*s,0,.41),
             (top-17,46*k,52*k,96*s,4,.65),(top-5,47*k,54*k,95*s,5,.64),
             (top,46*k,52*k,95*s,5,.38)],14)
        simple_band("Gaiter band",shin,"Metal",(s*95,top-8,4),7,49*k,56*k,.76)
        simple_band("Ankle binding",shin,"Hide" if heavy else "Metal",(s*100,97,-5),8,38*k,40*k,.61)
        if heavy:
            gem("Gaiter shield",shin,"Metal",(s*96,159,49),31,54,14,.63)
            gem("Blue enamel",shin,"Royal",(s*96,160,60),18,36,9,.71)
        else:
            for q in (-1,1):
                cord("Leg ties",shin,"OchreLight" if role=="Preacher" else "Brown",[
                    (s*99-31*q,110,18),(s*98,133,43),(s*95+38*q,top-16,39)],5,.6,7)
    if not wild:
        loft("Sole",foot,"Sole",[(3,43,86,101*s,26,.34),(7,48,89,101*s,26,.42),
            (16,48,91,101*s,26,.63),(24,45,87,101*s,26,.41)],15)
    shoe="Hide" if not wild else "Skin"
    loft("Heel",foot,shoe,[(4 if wild else 15,42,84,101*s,24,.32),
        (23,46,88,101*s,24,.46),(33,46,82,101*s,21,.57),(44,40,62,101*s,0,.66),
        (62,36,48,101*s,-3,.53),(80,31,37,101*s,-8,.47)],14)
    if wild:
        for j in range(4):
            egg("Toes",foot,"Skin",(s*(77+17*j),21,95-j*j*1.31),(10-j*.49,11,13),.6,8,4)
    else:
        for y,z,rad in ((38,56,47),(69,5,36)):
            strip("Sandal",foot,"Brown" if heavy or spy else "OchreLight",[
                (101*s-rad,18,z-8,6,11),(101*s-rad,y,z,6,11),(101*s,y+12,z+10,8,13),
                (101*s+rad,y,z,6,10),(101*s+rad,18,z-8,6,11)],.61,axis=(0,0,1))

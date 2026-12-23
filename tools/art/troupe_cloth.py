"""Folded cloth, sashes and role-specific ornaments."""
from math import sin, cos, pi, sqrt
from troupe import (loft, egg, cord, strip, stud, signet, gem, simple_band, sweep,
                    surface, mesh, clamp, SIDES, TAU, side_name, WEIGHT, SPREAD)


def clothes(role):
    s=WEIGHT[role]
    warrior=role=="Warrior"
    spy=role=="Spy"
    elder=role=="Preacher"
    wild=role=="Wayfarer"
    fire=role=="Firewarrior"
    height=312 if elder else 336 if not wild else 396
    w=1+(s-1)*.52
    fabric="Olive" if wild else "Night" if spy else "Flax" if elder else "Royal"
    accent="Brown" if wild or warrior else "Flax" if elder else "Ray"
    def fold(x,y,z,a,i,t):
        f=sin(a*12+.4*sin(3*a)+y*.007)
        weight=clamp((480-y)/114)
        # Round the folds out over the sides of the thighs, keeping the
        # woven edge on top of the cloth even in a long walking stride.
        drape=clamp((475-y)/63)
        return (x*(1+weight*f*.027+.038*drape),y+weight*(6*f+12*cos(3*a+.9)),
                z*(1+.064*drape)+f*5*weight),t+.12*f*weight
    loft("Wrap","Hip",fabric,[
        (height,159*w,105*w,0,2,.29),(height+8,161*w,107*w,0,3,.60),
        (height+20,159*w,109*w,0,3,.55),((height+468)/2+9,158*w,106*w,0,4,.49),
        (451,158*w,110*w,0,3,.66),(459,158*w,109*w,0,3,.52),
        (468,154*w,109*w,0,3,.71),(485,149*w,104*w,0,2,.32),(500,145*w,101*w,0,2,.37)
    ],33,fold)
    loft("Skirt trim","Hip",accent,[(height+7,162*w,110*w,0,4,.41),(height+15,163*w,112*w,0,4,.71),
        (height+19,162*w,111*w,0,4,.84)],33,fold)
    loft("Waistband","Hip","Hide" if not spy else "Ink",[
        (481,151*w,107*w,0,3,.27),(488,154*w,111*w,0,2,.58),
        (499,152*w,110*w,0,1,.51),(515,144*w,104*w,0,2,.58),
        (529,139*w,96*w,0,1,.52),(533,128*w,88*w,0,1,.26)],21)
    simple_band("Belt braid","Hip",accent,(0,505,2),6,153*w,113*w,.64)
    signet("Hip",(0,506,114*w),25,paint=accent)
    for side in SIDES:
        # Cloth tails are bound to both hips near the hem.
        # The rear flap lies between calf and heel in the deepest kneel.
        # Cut it just inside the folded knee on the longer robes.
        if elder or role=="Brave":continue
        rear=25 if warrior else 41
        low=height-65 if side>0 else height-rear
        for y,t,b,pigment in [(low,484,1.0,"Hide" if wild else "Night"),
                               (low+12,480,.91,"Olive" if wild else "Ray" if not warrior else "Royal")]:
            strip("Waist fringe","Hip",pigment,[
                (0,t,side*(112*w+5*b),49*w*b,6),
                (4,433,side*(113*w+7+10*b),51*w*b,9),
                (-3,(430+low)/2,side*(119*w+6+9*b),49*w*b,8),
                (7,y,side*(125*w+8+9*b),55*w*b,6)],.62,3)
        if not wild:
            gem("Tassel","Hip",accent,(7,low+39,side*(125*w+24)),19,17,4,.74)
            for u in (-1,1):
                strip("Skirt trim","Hip",accent,[
                    (u*44,473,side*(110*w+10),2.5,2.5),(u*46+3,423,side*(114*w+20),2.5,2.5),
                    (u*44-2,(413+low)/2,side*(121*w+18),2.5,2.5),(u*46+6,low+17,side*(126*w+18),2.5,2.5)],.75)
            gem("Hip stud","Hip","Metal",(side*87*w,503,100*w),10,12,5)
    if wild:
        for i in range(7):
            a=i*TAU/7
            x,z=sin(a),cos(a)
            strip("Leaf necklace","Chest","Olive",[(x*73,791,z*72,14,15),
                (x*139,773,z*101,26,24),(x*166,707-25*z,z*125,2,2)],.61)
        return
    if spy:
        cloak()
    if elder or spy:
        loft("Tunic","Chest","Night" if spy else "Flax",[
            (524,139*s,105*s,0,0,.32),(546,133*s,99*s,0,0,.52),
            (554,138*s,98*s,0,0,.69),(587,121*s,95*s,0,0,.44),
            (673,154*s,113*s,0,5,.57),(713,174*s,125*s,0,6,.54),
            (755,174*s,117*s,0,7,.48),(780,149*s,92*s,0,5,.67),(804,79*s,72*s,0,0,.51)
        ],19)
    if elder:
        robes(w)
    elif warrior:
        collar(role,9,"Ivory")
    elif fire:
        collar(role,7,"Brown")


def robes(w):
    # Two pleated lower panels meet the belt, narrowing just above the ankle.
    # The blue mantle marks ownership even when the sleeves are foreshortened.
    def pleats(x,h,z,a,i,t):
        lift=clamp((446-h)/265)
        ripple=sin(a*13-.008*h)
        return ((x+lift*ripple*6,h+lift*(9*cos(4*a)+6*ripple),z+6*lift*ripple),t+.084*ripple)
    loft("Robe","Hip","Flax",[(119,191*w,136,0,1,.41),(126,196*w,137,0,1,.6),
         (166,194*w,133,0,4,.64),(231,181*w,131,0,2,.55),(304,177*w,126,0,3,.61),
         (362,169*w,119,0,4,.58),(422,160*w,118,0,3,.57),(466,154*w,116,0,2,.35),
         (494,149*w,106,0,2,.32)],43,pleats)
    for y in (136,152):
        loft("Cassock hem","Hip","Brown",[(y,198*w,140,0,1,.39),
             (y+2,198*w,140,0,1,.57),(y+6,197*w,139,0,1,.72)],43,pleats)
    def shoulder(x,h,z,a,k,t):
        fall=cos(a)*cos(a)
        return (x,h-fall*(65-10*k)+3*sin(a*6),z),t+.052*sin(9*a+.08*h)
    loft("Mantle","Chest","Royal",[(738,194,148,0,2,.33),(744,196,151,0,4,.54),
         (762,190,150,0,5,.68),(766,183,143,0,4,.44),(791,174,136,0,0,.71),
         (802,131,115,0,0,.58),(812,98,99,0,0,.7),(807,79,81,0,0,.36)],35,shoulder)
    loft("Mantle edging","Chest","Ray",[(739,195,150,0,2,.36),(744,199,154,0,3,.72),
         (752,194,151,0,4,.63)],35,shoulder)
    signet("Chest",(0,701,159),21)
    for k in SIDES:
        x=195*k
        loft("Cassock cuff",side_name(k,"Elbow"),"Flax",[(469,48,51,x+24*k,13,.43),
             (475,51,53,x+24*k,12,.72),(496,49,51,x+22*k,12,.57),
             (548,47,50,x+15*k,8,.65),(590,46,49,x+10*k,-3,.51),
             (626,42,46,x+8*k,-9,.59)],16)


def collar(role,count,hue):
    w=WEIGHT[role]
    def where(t):
        a=(t-.5)*2.53
        return (w*132*sin(a),802-96*cos(a),w*145*cos(a)+7)
    cord("Neck lace","Chest","Honey",[where(i/count) for i in range(count+1)],10,.58)
    for s in SIDES:
        cord("Neck lace","Chest","Hide",[where(0 if s<0 else 1),(s*107,790,27),(s*73,789,-11)],11,.49)
    for i in range(count):
        x,y,z=where((i+.5)/count)
        if role=="Preacher":
            z+=11
        strip("Breastplate","Chest",hue,[(x*.89,y+19,z*.95,11,7),(x,y,z,15,12),
            (x*1.05,y-17,z*1.017,14,7),(x*1.07,y-22,z*1.02,8,5)],.76,steps=1)
        stud("Inlay","Chest","OchreLight",(x*.93,y+7,z+7),4,.85)


def cloak():
    # Open in front. It hangs off the shoulders and sweeps away from the heels.
    def at(row,t,k):
        y,a,w,d,offset,tone=row
        u=a+(TAU-2*a)*t
        pleat=cos(10*u+.003*y)
        return ((w+5*pleat)*sin(u),y-18*cos(u),offset+(d+9*pleat)*cos(u)),tone+.11*pleat
    rows=[(366,1.79,197,169,-53,.27),(394,1.67,201,167,-49,.51),
          (452,1.53,193,147,-43,.44),(618,1.29,176,123,-32,.49),
          (718,.83,198,127,-11,.65),(756,.45,211,132,0,.44),(792,.13,149,98,0,.74)]
    surface("Overcoat","Chest","Night",rows,33,at,closed=False,caps=False)
    for t in (0,1):
        cord("Overcoat","Chest","Honey",[at(row,t,0)[0] for row in rows],4,.77)
    cord("Cape piping","Chest","Royal",[at(rows[1],k/15,1)[0] for k in range(16)],6,.74,axis=(0,1,0))
    signet("Chest",(0,658,-152),42,side=-1)

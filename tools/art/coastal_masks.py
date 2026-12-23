"""Shaman masks. In Blender 4.5, with the same rig and motion as bake_shamans:

  blender -b --factory-startup --disable-autoexec --python-exit-code 1 \
    --python coastal_masks.py -- DEST [--cache-only] [Azure Rust ...]

Position in the cloth maker's frame, in mm (right, up, forward). The colour of
the wrap and details is baked, so the charcoal face and the blue/white plumage
survive without filtering skin tones or shifting the colour of the staff.
"""
from math import sin, cos, pi
from pathlib import Path
import sys

import bpy
sys.path.insert(0, str(Path(__file__).parent))
import bake_shamans as bake
import pigment as art
import reed_crown as cloth
import shaman_rig as rig
import upper_body
from pigment import egg, loft, sweep, cord
from reed_crown import tablet

# The first four coats are deployed in the four-way match. The other four
# belong to the second set. Share the rig, never a blanket colour multiplier.
DYES = {
    "Azure": ("0c1947", "2158b7", "729ff5"),
    "Rust": ("430e1b", "b42b24", "ff8250"),
    "Sun": ("753609", "e7a315", "fff09a"),
    "Jade": ("07352d", "168748", "93dd58"),
    "Tide": ("073438", "158d8d", "8ae2d4"),
    "Iris": ("310e40", "90257e", "ee80e4"),
    "Ash": ("10111b", "2f3039", "7d8390"),
    "Ember": ("63210f", "d6631f", "ffc767"),
}
HEAD = "Head"


def panel(name, paint, pts, d=19, t=.57, crown=3.4, edge=2.6):
    return tablet(name, paint, pts, d, edge, t, facet=crown)


def bead(x, y, z, r, hue="Honey", rise=1):
    egg("Cabochon", HEAD, hue, (x, y, z), (r, r*rise, r*.86), .75, 9, 6)


def quill(side, base, tip, w, tint, bend=0, rake=-24):
    # A raised shaft and curved vanes sharing one closed elliptical surface.
    # These respond to acceleration through the three secondary crown bones.
    x, y, z = base
    a, b, c = tip
    path = []
    for u, v, tone in [(0, .24, .29), (.26, .86, .52), (.52, 1, .69),
                       (.76, .86, .8), (.92, .49, .69), (1, .04, .46)]:
        p = sin(pi*u)
        path.append((side*(x+(a-x)*u+bend*p), y+(b-y)*u, z+(c-z)*u+rake*p,
                     v*w, v*6.8, tone))
    sweep("Flight", HEAD, tint, path, 2, 8, stripes=1.6)
    cord("Dyed root", HEAD, "OchreLight" if tint == "Honey" else tint,
         [(x, y, z+6*r/6.8) for x, y, z, w, r, t in path[:-1]], 1.9, .87, 5)


def visor(paint, shape, trim, lower, *, line=0, oval=False, width=1):
    """The sockets are recesses in a complete volume, readable in profile."""
    cloth.wrapped_hair()
    loft("Visor", HEAD, paint, [(y, w*width, d, 0, 25, shade)
         for y, w, d, shade in shape], 22, smooth=oval)
    for s in (-1, 1):
        def block(title, ink, points, dep=22, light=.6):
            panel(title, ink, [(x*s*width, y, z) for x, y, z in points], dep, light)
        block("Side band", lower, [(55,965,79),(88,963,50),(89,900,48),
              (64,870,82),(55,886,91)], 55, .53)
        block("Socket", "Burnt", [(3,932,116),(57,938+line,99),(72,924+line,87),
              (62,891+line,95),(12,883,116)], 39, .21)
        block("Deep shade", "Void", [(8,923,122),(57,931+line,106),(66,920+line,96),
              (54,902+line,105),(12,896,123)], 13, .06)
        block("Brow", trim, [(3,952,137),(58,961+line,108),(80,944+line,90),
              (76,930+line,94),(54,934+line,110),(7,921,137)], 39, .68)
        block("Cheek", lower, [(8,896,123),(56,901+line,105),(74,911+line,90),
              (73,886+line,84),(50,850,86),(12,851,118)], 34, .56)
        block("Eye rim", trim, [(6,897,128),(53,902+line,108),(70,916+line,95),
              (68,903+line,98),(51,893+line,110),(7,888,127)], 11, .63)
    panel("Bridge", trim, [(0,952,135),(10,937,129),(14,897,130),(22,867,133),
          (1,859,145),(-22,867,133),(-14,897,130),(-10,937,129)], 41, .64, 9)
    panel("Under lip", "Burnt", [(-39,855,110),(0,858,117),(39,855,110),
          (31,827,105),(-31,827,105)], 18, .27)
    for i, y in enumerate([853, 833]):
        r = 33-i*5
        panel("Carved lip", lower, [(-r,y+6,118),(0,y+5,126),(r,y+6,118),
              (r-4,y-5,117),(0,y-5,123),(4-r,y-5,117)], 22, .63, 3, 1.4)


def azure():
    cloth.masked_head()
    # Fewer, broader flights. White shoulders and blue ends preserve the
    # silhouette down to a few pixels without a hovering badge.
    egg("Fan mounting", HEAD, "Dye", (0,945,-76), (133,119,28), .42, 21, 10)
    for i in range(-15, 16):
        s = 1 if i >= 0 else -1
        a = abs(i)*.146
        x, y = sin(a), cos(a)
        reach = (216+29*x*x+6*cos(i*4.7)) * (1 if i%2 == 0 else .91)
        quill(s, (50*x,940+53*y,-83), (x*reach,941+reach*y,-73+10*cos(2*i)),
              21, "Sky" if i%2 == 0 else "Dye", 4*x)
        quill(s, (61*x,940+55*y,-47), (x*reach*.82,940+reach*.8*y,-26),
              17, "Light" if i%4 else "Sky", 2*x, -4)
    panel("Crown stone", "Jade", [(0,985,131),(22,959,127),(0,936,132),
          (-22,959,127)], 19, .8, 6)


def rust():
    visor("Dye", [(802,21,50,.36),(822,44,72,.5),(906,82,82,.58),
          (962,90,82,.74),(1000,67,66,.68),(1017,17,22,.72)], "Dye", "Dye", line=13)
    for s in (-1,1):
        # The large swept ox horns and two shorter side prongs form a single arc.
        for a in range(3):
            q = (0,-1,1)[a]
            path = ([(59,966,3,31),(113,981,-4,31),(174,1004,-10,24),
                     (221,1044,-2,16),(252,1096,21,2)] if not a else
                    [(74,927+q*19,18,23),(125,922+q*30,6,19),
                     (178,920+q*39,18,14),(221,927+q*72,48,1.5)])
            sweep("Reef horn",HEAD,"Ivory",[(s*x,y,z,r,r*.92,.44+.151*i)
                  for i,(x,y,z,r) in enumerate(path)], 4, 11, stripes=1.2)
            x,y,z,r=path[1]
            egg("Horn sleeve",HEAD,"Burnt",(s*x,y,z),(15,r+1,r+2),.51,10,7,s*-5)
            egg("Horn binding",HEAD,"Honey",(s*(x+6),y,z),(6,r+2,r+3),.69,10,7,s*-4)
        panel("Red crest", "Dye", [(0,947,120),(s*70,957,91),(s*60,993,64),
              (0,1019,70)], 24, .74, 5)
        panel("Inlaid tear", "Honey", [(s*28,884,117),(s*60,890,104),
              (s*33,859,113)], 15, .61)
    bead(0,970,115,13,"Honey",1.34)


def sun():
    visor("Ochre", [(807,12,52,.3),(819,49,75,.56),(866,79,82,.48),
          (935,95,83,.58),(982,81,75,.65),(1007,51,50,.76),(1013,22,27,.64)],
          "Jade","Honey",oval=True,width=1.04)
    for i in range(-4,5):
        a=i*pi/7.7
        x, y=sin(a),cos(a)
        d=210 if i%2==0 else 174
        sweep("Sun ray",HEAD,"Honey",[(x*78,923+76*y,2,22,24,.28),
            (x*127,923+127*y,5,21,17,.63),(x*(d-20),923+(d-20)*y,15,10,12,.79),
            (x*d,923+d*y,18,14,14,.88)],2,9)
        bead(x*d,923+d*y,19,24 if i%2==0 else 19,"Carving")
        bead(x*d,923+d*y,37,12,"OchreLight")
    for i in range(15):
        a=pi*(i-7)/13
        bead(111*sin(a),927+111*cos(a),35,15,"Honey")
    bead(0,973,109,22,"OchreLight")
    bead(0,973,129,12,"Jade")


def jade():
    visor("Bark", [(792,18,57,.27),(829,42,71,.42),(875,65,78,.48),
          (945,84,83,.68),(991,65,63,.71),(1027,34,48,.72),(1048,9,12,.73)],
          "Ochre","Bark",width=.91)
    for s in (-1,1):
        panel("Mahogany cheek","Bark", [(s*12,889,129),(s*57,900,106),(s*67,881,85),
              (s*47,820,96),(0,785,100),(0,822,113)], 33, .66)
        cord("Lime lacquer",HEAD,"Dye",[(s*73,909,87),(s*49,844,104),
              (s*10,793,107)],5.3,.88)
        quill(s,(68,923,-15),(148,784,-61),27,"Dye",16,-7)
    # A high, narrow crest that remains legible when turned away from camera.
    for i in range(8):
        z=83-30*i
        h=1050+147*sin(.36*i+.34)
        x=7*sin(2*i)
        quill(1,(x,960,45-16*i),(x,h,z),39 if i%2==0 else 32,
              "Dye" if i%2 else "Leaf",9*sin(i),-21)
    panel("Front keel","Leaf", [(0,1115,76),(22,1014,109),(14,972,120),
          (0,944,133),(-14,972,120),(-22,1014,109)],27,.68,7)

def tide():
    visor("Bark",[(798,53,69,.4),(819,73,78,.52),(930,86,77,.51),
          (997,88,67,.62),(1016,78,54,.71)],"Sea","Bark",width=1.16)
    for s in (-1,1):
        for j in range(8):
            y=814+31*j
            quill(s,(64,884+j*11,-20),(181+30*sin(j*.48),y+(j-3)*13,
                  -19+j*4),21,"Sea" if j%2 else "Sky",1,-17)
        for i in range(2):
            x=35+60*i
            h=1187-53*i
            sweep("Carved prong",HEAD,"Bark",[(s*x,947,35,34,27,.47),
                  (s*x,1012,32,25,24,.67),(s*(x+8),h-77,19,16,19,.57),
                  (s*(x+3),h-42,15,13,17,.67),(s*(x+9),h,9,4,8,.79)],
                  3,8,stripes=1.6)
        panel("Wooden tablet","Bark",[(0,953,129),(s*91,975,85),(s*102,1047,64),
              (s*24,1021,86),(0,1029,100)],35,.57,4)
    for k in range(2):
        y=860-41*k
        panel("Square jaw","Bark",[(-76,y+10,115),(0,y+12,146),(76,y+10,115),
              (75,y-15,113),(0,y-17,139),(-75,y-15,113)],42,.64,3.7)
    panel("Tide stone","Sea",[(-10,985,124),(10,985,124),(11,898,140),
          (22,873,146),(0,866,156),(-22,873,146),(-11,898,140)],20,.72,6)


def iris():
    visor("Trim", [(778,16,60,.28),(815,43,69,.49),(877,70,80,.46),
          (944,90,88,.64),(984,88,81,.68),(1012,60,68,.71),(1024,15,42,.69)],
          "Dye","Trim",line=-3,width=1.06)
    for s in (-1,1):
        # Alternating annular growth ridges move with the rigid horn.
        arc=[(s*x,y,z,r,r*.86,t) for x,y,z,r,t in [
            (48,977,-30,39,.31),(86,1034,-23,48,.48),(144,1073,-28,44,.62),
            (186,1053,-14,37,.45),(214,985,2,32,.54),(244,926,20,21,.43),
            (282,914,44,14,.64),(307,935,62,7,.75),(319,965,60,1.2,.35)]]
        sweep("Ram's curl",HEAD,"Horsehair",arc,5,12,stripes=1.85)
        points=art.spline(arc,5)
        for k in range(4,len(points)-3,4):
            ridge=[(*points[j][:3],points[j][3]*size,points[j][4]*size,shade)
                   for j,size,shade in [(k-1,.96,.32),(k,1.07,.66),(k+1,.99,.46)]]
            sweep("Horn ridge",HEAD,"Horsehair" if k!=32 else "Honey",ridge,1,12)
        panel("Folded veil","Trim",[(0,879,142),(s*77,887,95),(s*60,808,91),
              (0,767,111)],47,.47,6)
        for i in range(3):bead(s*(22+26*i),966+3*i,119-11*i,9)
        cord("Drop",HEAD,"Honey",[(s*232,946,21),(s*233,860,28)],3.5)
        bead(s*233,860,28,9,"Honey",1.83)
    panel("Long nose","Dye",[(0,968,152),(22,921,141),(27,862,152),
          (0,851,160),(-27,862,152),(-22,921,141)],31,.74,6)
    bead(0,980,116,13,"Jade",1.3)


def ash():
    visor("Ochre", [(797,31,58,.48),(809,65,72,.53),(860,88,76,.52),
          (945,109,80,.58),(999,83,73,.71),(1030,53,49,.64),(1046,22,25,.67)],
          "Ochre","Ochre",oval=True,width=1.08)
    for s in (-1,1):
        # Distinct dark layered halo behind the rounded, lighter mask.
        for i in range(6):
            a=.08+i*.381
            x,y=sin(a),cos(a)
            sweep("Braided mantle",HEAD,"Horsehair",[(s*x*72,919+y*77,-63,39,47,.27),
                  (s*x*125,919+y*123,-53,37,43,.48),
                  (s*x*137,919+y*146,-30,34,27,.54),
                  (s*x*119,919+y*135,19,28,18,.64)], 3, 11, stripes=2.35)
        egg("Malar relief",HEAD,"Ochre",(s*58,868,86),(31,27,23),.64,12,9,s*5)
        cord("Ear hoop",HEAD,"Honey",[(s*112,903,33),(s*137,881,54),
             (s*142,843,50),(s*127,819,34),(s*113,842,4),(s*112,903,33)],4.7,.74)
        bead(s*128,805,37,11,"OchreLight",2.1)
    for w,h in [(11,65),(39,11)]:
        panel("Gold inlay","OchreLight",[(-w,1003+h,115),(w,1003+h,115),
              (w,1003-h,129),(-w,1003-h,129)],35,.83,4)


def ember():
    visor("Carving", [(787,22,51,.29),(823,57,68,.56),(949,93,84,.59),
          (990,83,67,.66),(1025,61,56,.72),(1046,17,33,.82)],"Honey","Carving")
    for s in (-1,1):
        for i in range(7):
            # Chased metal vanes fan out and slope towards the sky.
            y=944+i*19
            x=146+i*11
            sweep("Bronze vane",HEAD,"Honey",[(s*65,899+i*12,5,18,18,.32),
                  (s*(x-42),y-17,-11,24,15,.56),(s*x,y+21+10*i,-23,20,10,.76),
                  (s*(x+16),y+61+13*i,-19,1,2,.91)],3,8,stripes=1.2)
            cord("Chased ridge",HEAD,"OchreLight",[(s*67,906+i*12,22),
                 (s*(x-42),y-14,3),(s*x,y+26+10*i,-13)],3,.84)
        for i in range(3):
            y=874-i*29
            r=77-10*i
            panel("Vent","Void",[(s*16,y+8,133),(s*r,y+15,103),
                  (s*(r-4),y-2,104),(s*16,y-9,132)],22,.11,1)
            cord("Vent trim",HEAD,"Honey",[(s*16,y+9,136),(s*r,y+16,107)],3.4)
    panel("Brass ridge","Honey",[(0,1055,74),(15,1027,111),(15,963,144),
          (16,812,151),(0,787,130),(-16,812,151),(-15,963,144),(-15,1027,111)],
          65,.72,8)
    for i in range(4):
        bead(0,982-i*46,142+min(i*11,18),10,"Dye",1.3)


def wrap(name):
    """An overlapping sash cinches the waist and crosses one shoulder. Folds
    descend in two layers into separate weighted flaps, clear of the knees."""
    s=-1 if name in {"Rust","Jade","Iris","Ember"} else 1
    # Carry the crest colour into a second, lighter woven tone. Avoid a common
    # blue edging on the other seven outfits.
    def weave(x,h,z,a,k,t):
        q=sin(2*a+.1*h)
        return (x+2*q*sin(a),h+s*9*sin(a+.58),z+2*q*cos(a)), t+.042*q+.03*cos(9*a+.07*h)
    loft("Waist wrap","Chest","Dye",[(502,119,93,0,3,.28),(534,110,90,0,4,.44),
        (552,109,88,0,1,.57),(558,103,85,0,2,.45),(575,112,89,0,2,.52),
        (590,112,91,0,3,.38),(617,117,95,0,3,.49),(635,117,96,0,3,.31)],40,weave)
    def ribbon(label,path,direction=1):
        values=art.spline(path,3)
        def fold(row,u,k):
            x,h,z,w,d=row
            a=2*u-1
            f=.5*cos(5*pi*u+.16*k)+.5*sin(3*pi*u-.12*k)
            # The cloth rolls inward on both edges, with an overlapping fold
            # across the chest instead of a completely flat coloured stripe.
            return ((x+a*w)*s,h-a*d,z+direction*(5*f+8*(1-a*a))), .51+.11*f+.09*a+.031*cos(7*u*pi+.4*k)
        obj=art.surface(label,"Chest","Dye",values,16,fold,closed=False,caps=False,flip=s*direction>0)
        for edge in (0,1):
            r=art.spline([fold(v,edge,k)[0] for k,v in enumerate(values)],1)
            cord("Sash selvedge","Chest","OchreLight" if edge==1 else "Trim",r,2.6,.66,n=6,steps=1)
        return obj
    front=[(-81,555,69,19,24),(-58,596,99,22,27),(-23,635,116,28,22),
           (13,679,126,29,17),(53,733,106,27,15),(79,775,65,24,7),
           (90,790,27,23,3),(91,794,0,23,2)]
    ribbon("Cross sash",front)
    ribbon("Sash back",[(-77,557,-72,21,21),(-43,607,-95,26,24),(1,663,-101,28,24),
          (51,721,-83,29,18),(79,767,-50,25,10),(88,787,-25,23,5),front[-1]],-1)
    for y,r in [(515,125),(535,120)]:
        loft("Braid","Hip","Bark",[(y-11,r+2,107,0,0,.28),(y-7,r+5,107,0,0,.57),
             (y+6,r+3,105,0,0,.68),(y+9,r-1,99,0,0,.37)],43,weave)
    egg("Brooch","Chest","Honey",(68*s,748,105),(18,19,9),.62,12,7)
    egg("Brooch stone","Chest","Jade",(68*s,748,112),(12,13,6),.79,10,6)

    def cut(x,h,z,a,k,t):
        tilt=sin(a)*s
        waves=sin(a*13+.018*h)
        stretch=(1-art.clamp((h-272)/210))
        lift=(19*tilt+8*waves)*stretch
        return (x+3*waves*sin(a),h+lift,z+4*waves*cos(a)),t+.075*waves+.033*sin(a*19+.02*h)
    loft("Wrap skirt","Hip","Dye",[(273,157,122,0,0,.24),(277,164,126,0,0,.54),
         (305,162,130,0,0,.52),(345,160,127,0,0,.49),(387,159,120,0,0,.5),
         (432,150,113,0,0,.53),(469,139,105,0,0,.44),(510,123,93,0,0,.31)],48,cut)
    loft("Fold piping","Hip","Sky",[(283,164,128,0,0,.28),(287,165,129,0,0,.74),
         (292,165,130,0,0,.63),(296,164,129,0,0,.37)],48,cut)
    # Use the original drape joints. Generous overlapping folds hide the
    # parting of the split skirt as the legs separate in a fast stride.
    for side in (-1,1):
        joint="FrontDrape" if side==1 else "BackDrape"
        rows=[0,.17,.37,.52,.74,.91,.937,.952,.982,1]
        def drape(t,u,i):
            a=u*2-1
            wave=cos(u*pi*7.4+.1*i)
            w=art.blend(91,112,t)
            x=a*w+s*art.blend(-22,21,t)
            h=art.blend(510,210,t)-a*s*(18+33*t)+5*t*wave
            z=art.blend(116,157,sin(t*2.1)**.92)-30*a*a+wave*4
            return (x,h,z*side), .51+.081*wave+.037*sin(21*u-4*t)-.27*(t<.14)
        art.surface("Wrapped panel",joint,"Dye",rows,29,drape,closed=False,caps=False,flip=side>0)
        for edge in (0,1):
            route=[drape(t,edge,i)[0] for i,t in enumerate(rows)]
            cord("Panel piping",joint,"Sky",route,3,.55,n=5,steps=1)
        for t in (.91,.971):
            cord("Panel border",joint,"Sky",[drape(t,j/24,6)[0] for j in range(25)],
                 2.8,.75,n=5,steps=1)
    # A tucked knot, offset from the crossing and from the staff.
    egg("Belt knot","Hip","Bark",(-s*98,507,79),(32,24,25),.67,11,8,6)
    for k in (-1,1):
        sweep("Belt toggle","Hip","Honey",[(-s*102,508,83,6,7,.7),
             (-s*119+8*k,475,103,7,6,.38),(-s*113+9*k,455+k*13,112,6,5,.78)],2,8)


def garment_weights(label,part,v):
    if label in {"Waist wrap","Cross sash","Sash selvedge","Sash back"}:
        t=rig.fade(v.co.z*1000,520,637)
        return rig.normalize({"Hip":1-t,"Chest":t})
    return cloth.weights(label,part,v)


def mask(name):
    dye=DYES[name]
    ramps=dict(cloth.PAINT, Dye=dye, Trim=("100f1b",dye[0],dye[1]),
               Sky=("114288","469cdb","d9faff"), Leaf=("0b4129","66b83a","dbf886"),
               Sea=("155955","36b9b6","b6fcde"))
    if name=="Tide":ramps["Sky"]=("146876","85ddd4","f0f8db")
    for k,palette in ramps.items():
        art.RAMPS[k]=tuple(map(art.linear,palette))
    {"Azure":azure, "Rust":rust, "Sun":sun, "Jade":jade, "Tide":tide,
     "Iris":iris, "Ash":ash, "Ember":ember}[name]()


def make(name):
    rig.reset()
    arm=rig.rig()
    mask(name)
    dye=DYES[name]
    art.RAMPS["Sky"]=(art.linear(dye[0]),art.linear(dye[2]),art.linear("fff5c9"))
    body=cloth.clothing(cloth.arms())
    wrap(name)
    cloth.legs()
    upper_body.fit(body,arm)
    cloth.staff()
    for obj in art.PARTS:
        if obj==body[0]:continue
        label=obj.name.split('.')[0]
        rig.bind(obj,arm,[garment_weights(label,obj["part"],v) for v in obj.data.vertices])
    bpy.context.view_layer.update()
    art.shade(art.PARTS,.048)
    return arm


if __name__=="__main__":
    args=sys.argv[sys.argv.index('--')+1:]
    dest=Path(args[0]).resolve()
    dest.mkdir(parents=True,exist_ok=True)
    if "--cache-only" not in args:
        bake.motion.export_motion(dest/"Motion.bytes")
    names=[s for s in args[1:] if s!="--cache-only"] or list(DYES)
    for name in names:
        arm=make(name)
        path=dest/("Coast"+name)
        rig.serialize(path.with_suffix('.bytes'),art.PARTS,b'')
        if "--cache-only" not in args:
            bake.save(arm,path)

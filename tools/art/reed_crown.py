"""Vertex-painted game figure based on the supplied mask studies.

The numeric section profiles use millimetres in TribalFigure's right / up /
forward basis. Facial surfaces, layered fan, weave, hands and footwear are
built locally. The feather fan, carved mask, clothing, jewellery and staff have no image dependencies.
"""
from math import sin, cos, exp, pi, radians
from mathutils import Vector
import pigment as art
import upper_body
from pigment import (PARTS, loft, egg, cord, sweep, surface, mesh,
                     side_name, blend, clamp, linear)
from shaman_rig import bind, normalize, fade, crown_weights

# Colour ramps run from shadow through midtone to painted highlight, in sRGB.
PAINT = {
    "Skin": ('542027', 'b25b30', 'f2a056'),
    "Cheek": ('803c2d', 'bd653c', 'ed9875'),
    "Light": ('aa7652', 'ede1c1', 'fff7e2'),
    "Ochre": ('5b2c1c', 'c0833f', 'f6c574'),
    "OchreLight": ('6f491f', 'd2ab61', 'fff2bd'),
    "Bark": ('21171c', '5a3828', 'a46c49'),
    "Sole": ('211319', '452e29', '7e5137'),
    "Horsehair": ('100e19', '2d2225', '5c4338'),
    "Dye": ('0e0b27', '1c2f78', '405fb1'),
    "Sky": ('142654', '4976a4', '96cef5'),
    "Trim": ('0b0b21', '211947', '4a367e'),
    "Ivory": ('754d50', 'cba56e', 'fff5d2'),
    "Honey": ('772e0a', 'db8425', 'ffd679'),
    "Carving": ('65270a', 'c16c1a', 'ffbc43'),
    "Burnt": ('211217', '461f10', '88502b'),
    "Tip": ('231619', '412b25', '895031'),
    "Plume": ('944615', 'efb969', 'fff5bf'),
    "Void": ('0c0910', '171121', '3c2b32'),
    "Jade": ('0c5350', '179d84', '85ffd9'),
}


def legs():
    for s in (-1,1):
        leg=side_name(s,'Leg')
        shin=side_name(s,'Knee')
        foot=side_name(s,'Foot')
        # A continuous section through the knee avoids overlapping joints.
        def knee(x,h,z,a,k,t):
            ridge=exp(-((h-280)/17)**2)*max(0,cos(a))**3
            return (x,h,z+3*ridge),t+.056*ridge
        body=loft("Leg",leg,"Skin",[
            (71,25.11,25.11,101*s,-6,.23),(86,27.9,29.76,101*s,-6,.48),
            (105,27.9,31.62,100*s,-4,.41),(154,32.55,37.2,99*s,-1,.44),
            (172,35.34,42.78,97*s,1,.54),(199,40.92,50.22,95*s,4,.59),(219,42.78,51.15,92*s,11,.60),
            (235,39.99,46.5,91*s,16,.56),(252,37.2,40.92,90*s,19,.47),(265,39.06,40.92,89*s,22,.43),
            (279,39.99,42.78,89*s,23,.56),(293,40.92,44.64,88*s,21,.58),
            (310,42.78,50.22,87*s,18,.58),(335,47.43,58.59,85*s,12,.58),
            (362,52.08,63.24,81*s,6,.54),(382,53.01,64.17,77*s,3,.44),
            (404,52.08,60.45,70*s,0,.29),(421,49.29,53.94,65*s,0,.25),
            (449,39.99,39.99,59*s,0,.22),(467,30.69,29.76,55*s,0,.22)],20,knee)
        # A dark lining behind the loose wrap also covers the raised thigh
        # during the highest part of the run.
        for v,ink in zip(body.data.vertices,body.data.color_attributes['Pigment'].data):
            if v.co.z>=.360:
                ink.color=art.tint("Trim",.41+v.co.y*.36)
        loft("Anklet",shin,"Ochre",[
            (104,30.36,32.2,101*s,-4,.24),(110,33.12,34.96,100*s,-3,.53),(134,34.96,37.72,100*s,-1,.61),
            (153,36.8,41.4,99*s,0,.45),(161,38.64,45.08,98*s,0,.73),(165,36.8,42.32,98*s,0,.39)],15)
        for h,x,r,d in [(111,101,36,39),(156,99,41.4,47)]:
            loft("Anklet edge",shin,"OchreLight",[(h-4,r-1,d-1,x*s,-2,.27),
                (h,r,d,x*s,-2,.6),(h+4,r,d,x*s,-2,.87),(h+5,r-1,d-1,x*s,-2,.54)],14)
        # Open sandals, dark sole with a separate toe block and crossed straps.
        def shoe(x,h,z,a,j,t):
            return (x+4*s*clamp(z/80),h+2*clamp(z/100),z),t
        loft("Sandal",foot,"Sole",[(3,41,82,101*s,26,.18),(6,46,89,101*s,26,.41),
             (12,47,91,101*s,26,.68),(17,46,89,101*s,26,.56),(21,44,84,101*s,26,.39)],18,shoe)
        loft("Foot",foot,"Skin",[(17,39,79,101*s,27,.37),(25,43,79,101*s,26,.58),
            (33,41,67,101*s,18,.65),(44,38,58,101*s,10,.48),
            (61,33,45,101*s,-1,.4),(76,30,34,101*s,-5,.53),(93,27,31,101*s,-6,.41)],16,shoe)
        for j in range(5):
            egg("Toe",foot,"Skin",((76+14*j)*s,27,96-1.4*j*j),
                (10-j*.5,9.5-j*.7,12),.63,8,5)
        for y,z,w,h in [(35,47,42,18),(63,0,34,18)]:
            sweep("Sandal strap",foot,"Bark",[
                (s*(101-w),19,z-10,7,10,.24),(s*(101-w),y,z-4,8,10,.43),
                (s*(101-w*.6),y+h*.67,z+6,7,11,.52),(104*s,y+h,z+11,7,11,.67),
                (s*(101+w*.6),y+h*.68,z+6,7,12,.53),(s*(101+w),y,z-4,8,11,.48),
                (s*(101+w),19,z-10,7,10,.28)],2,8,axis=(0,0,1))
        loft("Heel tie",foot,"Bark",[(52,34,43,101*s,-3,.31),(61,36,44,101*s,-3,.6),
            (71,33,41,101*s,-4,.75),(74,32,37,101*s,-4,.35)],14)


def arms():
    contours={}
    for s in (-1,1):
        arm=side_name(s,'Arm')
        elbow=side_name(s,'Elbow')
        hand=side_name(s,'Hand')
        contours[s]=[
            (452,20.16,22.68,203*s,16,.34),(473,23.52,26.04,203*s,14,.59),
            (488,23.52,26.88,202*s,12,.46),(515,26.88,34.44,201*s,5,.53),
            (535,28.56,36.12,199*s,-1,.58),(554,31.08,37.8,197*s,-6,.59),
            (571,31.92,36.96,195*s,-10,.56),(583,29.4,35.28,194*s,-14,.53),
            (596,28.56,31.92,192*s,-15,.48),(605,28.56,32.76,190*s,-15,.49),
            (621,29.4,34.44,187*s,-13,.51),(640,32.76,39.48,182*s,-9,.52),
            (655,35.28,42.84,178*s,-6,.55),(684,39.48,47.04,172*s,-2,.52),
            (703,40.2,47,163*s,0,.54)]
        upper_body.band("Arm tie",arm,"Bark",contours[s],654,697,5.1)
        upper_body.band("Arm tie seam",arm,"Honey",contours[s],667,686,7.4,.71)
        upper_body.band("Bracelet",elbow,"Bark",contours[s],477,525,5.8)
        upper_body.band("Bracelet wrap",elbow,"Honey",contours[s],504,515,8.3,.72)
        upper_body.band("Bracelet edge",elbow,"Honey",contours[s],481,486,7.8,.65)
        # Close the staff hand and relax the other.
        egg("Palm",hand,"Skin",(205*s,448,17),(27,37,31),.55,13,7)
        for j in range(4):
            y=461-11*j
            path=[(215*s,y,27,10,11,.41),(221*s,y-6,40,9,10,.62),
                  (210*s,y-10,52,8,9,.65),((196+j)*s,y-9,51,7.5,8,.55),
                  ((191+j)*s,y-8,44,5,5,.53)]
            if s<0:
                # Separate the free fingertips, leave a soft bend at each knuckle.
                x=-(210+(j-1.5)*10)
                length=(39,44,40,32)[j]
                path=[(x,449,27-9*j,8,8,.49),(x+1,438,33-9*j,8,7,.62),
                      (x+4,428,37-9*j,7,7,.60),(x+12,451-length,36-9*j,6,6,.56),
                      (x+15,447-length,32-9*j,4,4,.44)]
            sweep("Finger",hand,"Skin",path,2,8,axis=(0,1,0))
        sweep("Thumb",hand,"Skin",[(196*s,462,26,13,14,.5),(183*s,458,39,12,13,.62),
              (180*s,448,49,10,9,.62),(182*s,442,52,6,7,.61)],2,9,axis=(0,1,0))
    return contours


def weights(name,part,v):
    x,h,z=v.co.x*1000,v.co.z*1000,-v.co.y*1000
    side='Right' if x>0 else 'Left'
    if name in ("Flight","Dyed root"):
        return crown_weights(x,h,z)
    if name in ("Lock","Curl","Hair clasp"):
        return crown_weights(x,h,z,locks=True)
    if name=="Leg":
        knee=fade(h,316,249)
        hip=fade(h,390,465)
        foot=fade(h,105,69)
        return normalize({part:1-knee-hip,side+'Knee':knee-foot,'Hip':hip,side+'Foot':foot})
    if name in ("Wrap skirt","Folded skirt","Fold piping"):
        # Carry the outer folds over the thigh as it rises in a run. The
        # centre seam shares both legs and the belt stays fixed to the hips.
        cloth=.94*fade(h,476,343)
        across=fade(x,-72,72)
        return normalize({'Hip':1-cloth,'RightLeg':cloth*across,'LeftLeg':cloth*(1-across)})
    if part in ("FrontDrape","BackDrape"):
        t=fade(h,437,365)
        tip=fade(h,341,233)
        return normalize({'Hip':1-t,part:t*(1-tip),part.replace("Drape","Hem"):t*tip})
    return {part:1.0}


def tablet(name,paint_name,outline,depth,bevel=2.1,light=.57,part="Head",facet=0):
    """Carve an inset front plane and narrow chamfer on a shaped wooden piece."""
    points=[Vector(p) for p in outline]
    if sum(a.x*b.y-a.y*b.x for a,b in zip(points,points[1:]+points[:1]))<0:
        points.reverse()
    polished=part=="Head" and paint_name not in {"Bark","Burnt","Void","Jade"}
    if polished:
        softened=[]
        for i,p in enumerate(points):
            a,b=points[i-1]-p,points[(i+1)%len(points)]-p
            # Two narrow planes across each corner catch a moving key.
            softened.extend([p+a*min(.13,bevel*1.23/a.length),p+(a.normalized()+b.normalized())*bevel*.23,
                             p+b*min(.13,bevel*1.23/b.length)])
        points=softened
    n=len(points)
    center=sum(points,Vector())/n
    widths=[(p-center).length for p in points]
    inner=min(.34,bevel/max(1,min(widths)))
    vertices,tones,faces=[],[],[]
    def layer(rise,inset,glow,lift=0.):
        first=len(vertices)
        for p in points:
            x,y,z=p.lerp(center,inset)
            vertices.append((x,y,z+rise))
            brush=.128*(y-center.y)/max(7.,max(widths))+.024*sin(4.8*x+3.74*y)
            tones.append(glow+brush+lift*(y-center.y)/max(8.,max(widths)))
        if first==0:faces.append(tuple(reversed(range(n))))
        else:
            for k in range(n):
                j=(k+1)%n
                faces.append((first-n+k,first-n+j,first+j,first+k))
    layer(-depth,.064,light*.22)
    layer(-bevel*1.6,0,light*.49)
    if polished:
        layer(-bevel*.52,inner*.32,light+.075,.116)
    layer(0,inner,light)
    if polished:
        layer(facet*.37,inner+.16,light-.016)
        layer(facet*.77,.59,light+.03)
    last=len(vertices)
    vertices.append((center.x,center.y,center.z+facet))
    tones.append(light+.071)
    faces.extend((last-n+k,last-n+(k+1)%n,last) for k in range(n))
    obj=mesh(name,part,paint_name,vertices,faces,tones,polished)
    if polished:
        # Keep the edge at the front of the carving crisp but leave
        # continuous light across the slightly convex front surface.
        for edge in obj.data.edges:
            if all(n<=i<2*n for i in edge.vertices):edge.use_edge_sharp=True
    return obj


def masked_head():
    h='Head'
    # A hollow-looking visor. The face behind the fixed mask never shows.
    loft("Mask core",h,"Bark",[(807,28,34,0,29,.16),(815,48,55,0,20,.25),
         (840,60,66,0,19,.36),(885,78,75,0,12,.41),(934,82,86,0,9,.34),
         (966,78,81,0,5,.52),(992,68,67,0,5,.21)],21)
    # The mask has a broad forehead above two deep recessed openings.
    for side in (-1,1):
        def piece(label,colour,poly,depth,bevel=2,t=.55,facet=0):
            return tablet(label,colour,[(x*side,y,z) for x,y,z in poly],depth,bevel,t,facet=facet)
        piece("Forehead","Carving",[(0,994,103),(54,990,92),(78,981,72),(82,948,60),
            (76,931,57),(12,918,102),(0,916,104)],34,2.9,.633,3.8)
        piece("Temple block","Carving",[(64,946,72),(81,942,48),(84,892,42),(76,868,58),
            (62,893,75)],38,3,.46,3)
        piece("Eye well","Burnt",[(4,928,105),(69,940,77),(71,895,78),
            (15,885,108)],34,2,.18)
        piece("Eye slit","Void",[(10,917,110),(66,931,82),(64,902,83),(14,895,111)],
              9,1,.25,-1)
        piece("Brow","Honey",[(4,937,124),(74,955,90),(81,949,83),(79,930,88),
            (13,910,122),(4,913,124)],28,3.3,.67,2.8)
        piece("Lower rim","Carving",[(12,895,116),(69,905,83),(76,898,77),(73,888,78),
            (12,885,111)],18,1.8,.67,1)
        piece("Cheek","Carving",[(12,887,111),(67,898,82),(81,895,60),
             (74,871,66),(55,830,65),(36,819,85),(17,865,108)],37,3,.63,7)
        piece("Cheek plane","Honey",[(23,867,112),(43,844,98),(42,817,89),
            (24,809,94),(17,848,111)],25,2,.59,2.7)
        piece("Setting","Burnt",[(31,880,117),(73,888,84),(58,847,92)],26,1.4,.29,1)
        piece("Painted triangle","Jade",[(34,878,119),(70,884,89),(57,852,100)],
            12,1.7,.63,3.3)
        piece("Chin guard","Carving",[(0,854,104),(36,859,98),(43,818,88),
            (26,808,91),(0,804,99)],45,2,.34,1)
        egg("Ear",h,"Skin",(side*82,894,18),(10,24,14),.49,10,7,side*2)
    tablet("Nose","Honey",[(-9,934,121),(9,934,121),(10,898,124),
        (20,860,129),(0,855,141),(-20,860,129),(-10,898,124)],29,2.3,.65,facet=12)
    for s in (-1,1):
        tablet("Nostril plane","Carving",[(s*11,874,125),(s*19,873,107),
            (s*22,857,116),(s*5,857,133)],18,2,.55,facet=2)
    tablet("Brow setting","Burnt",[(-36,959,108),(0,991,114),(36,959,108),
        (0,927,121)],28,2,.43,facet=4)
    tablet("Brow bevel","Honey",[(-34,959,109),(0,989,116),(34,959,109),
        (0,929,122)],17,2,.76,facet=4)
    tablet("Brow inlay","Jade",[(-30,959,114),(0,985,120),(30,959,114),
        (0,933,125)],12,2.3,.67,facet=10)
    tablet("Dark carving","Burnt",[(-42,857,108),(42,857,108),(35,818,107),(-35,818,107)],22,2,.51)
    for label,y,width,z,k in [("Upper block",846,42,124,.66),("Lower block",827,39,120,.61),("Chin",811,27,111,.51)]:
        tablet(label,"Honey",[(-width,y+7,z-7),(0,y+8,z),(width,y+7,z-7),(width-2,y-7,z-6),
             (0,y-7,z+1),(-width+2,y-7,z-6)],19,2.1,k,facet=2.1)
    for side in (-1,1):
        for j in range(3):
            y=955+4*j
            egg("Brow stud",h,"Honey",(side*(49+8*j),y,99-5.9*j),
                (2.84,2.84,4.5),.81,9,5)
    wrapped_hair()


def wrapped_hair():
    h='Head'
    # Heavy shoulder-length dark locks, parting down both sides of the mask.
    egg("Hair mass",h,"Horsehair",(0,915,-38),(90,95,71),.39,21,12)
    for i in range(13):
        a=(i-6)*pi/12
        x=sin(a); z=-cos(a)
        s=1 if i>6 else -1
        y=758+19*abs(x)+3*cos(2*i)
        sweep("Lock",h,"Horsehair",[
            (62*x,976,60*z+1,19,21,.24),(77*x,936,69*z+4,18,25,.44),
            (84*x,877,77*z+3,21,23,.58),(92*x,830,83*z-9,21,28,.44),
            (98*x,789,84*z-24,25,32,.54),(95*x,y+9,78*z-26,22,24,.43),
            (86*x+s*3,y,71*z-22,14,13,.38),(79*x,y-9,65*z-25,3,4,.21)],
            2,9,axis=(x,0,z),stripes=1.3)
    # A few loose locks frame the outside of the jaw. Each clasp has the
    # weight of its own curl rather than sliding with the neck.
    for side in (-1,1):
        sweep("Curl",h,"Horsehair",[
            (76*side,953,10,16,16,.32),(89*side,919,19,13,19,.51),
            (95*side,874,15,14,16,.61),(91*side,846,19,12,15,.43),
            (94*side,816,10,9,13,.56),(97*side,789,-5,9,9,.52),
            (95*side,777,-15,3,3,.32)],3,10,stripes=1.1)
        for y in (842,832):
            x=side*(92 if y==842 else 93)
            loft("Hair clasp",h,"Honey",[(y-4,12,16,x,15,.39),(y-3,14,18,x,16,.69),
                (y+2,15,19,x,16,.79),(y+4,12,17,x,15,.47)],14)
    loft("Wrapped cap",h,"Dye",[(950,92,94,0,-1,.23),(973,91,96,0,-5,.46),
         (990,80,89,0,-9,.55),(1005,68,78,0,-12,.69),
         (1015,42,62,0,-16,.63),(1019,16,34,0,-16,.50)],23)
    for band in range(3):
        def banding(x,y,z,a,k,t):
            return (x,y+43*cos(a)-3*cos(2*a)+sin(2*a+.4)*4,z-9*max(cos(a),0)),t+.04*cos(5*a)
        y,r=948+band*13,96-band*6
        loft("Head binding",h,"Dye",[(y-7,r-2,r+3,0,-4,.19),(y-4,r+1,r+6,0,-4,.45),
             (y+4,r+1,r+6,0,-4,.62),(y+8,r-2,r+3,0,-4,.42)],26,banding)


def fan():
    # Layer narrow quills into a broad fan with a curved, shallow side profile.
    # A continuous shadow-coloured mounting disc covers the roots from the rear.
    h="Head"
    egg("Fan backing",h,"Trim",(0,938,-73),(110,98,22),.42,22,11)
    for i in range(-21,22):
        a=radians(i*6.7)
        x,y=sin(a),cos(a)
        tangent=Vector((y,-x,0))
        cx=Vector((0,936,-69))
        reach=190+60*x*x+6*sin(i*1.71)
        # Slightly alternating rake makes the vane overlap visible in profile.
        tip=cx+Vector((x*reach,y*(190+13*x*x+5*sin(3*i)),13+11*sin(i*1.97)-21*x*x))
        start=cx+Vector((72*x,68*y,0))
        def q(t,s,w):
            p=start.lerp(tip,t)+tangent*(s+7*sin(t*pi)*x)
            p.z+=w-15*sin(t*pi)+3*cos(2*i)
            return tuple(p)
        def flight(layer,base,colour,reverse=False):
            rows=[(.015,.23,.28),(.26,.81,.42),(.46,1,.61),(.6,1,.78),(.72,.94,.84),
                  (.756,.87,.82),(.78,.84,.77),(.88,.71,.67),(.957,.43,.40),(1,.02,.22)]
            def vane(row,u,k):
                t,width,tone=row
                f=(u-.5)*2
                length=t*layer
                if k==5 and layer>.6 and i%4 and f*(1 if i%2 else -1)>.86:
                    width*=.6
                raised=1-abs(f)
                d=(.9+raised*5+raised**8*2.1)*width
                # Paint the shaft directly into the ridge. A separate hairline
                # cylinder would drop in and out of the vane as it deforms.
                tone+=.073*raised+.095*f+.042*sin(i*4)
                if layer>.6:
                    tone+=raised**12*.224
                    tone-=.08*abs(f)**4
                return q(length+.04*raised*sin(t*pi),f*width*(18 if layer>.6 else 14),
                         base+(d if not reverse else -d)+f*4.1),tone
            obj=surface("Flight" if layer>.6 else "Dyed root",h,colour,rows,9 if layer>.6 else 7,vane,
                        closed=False,caps=False,smooth=True,flip=reverse)
            if layer>.6:
                count=len(obj.data.vertices)//len(rows)
                cols=obj.data.color_attributes['Pigment']
                for v,e in zip(obj.data.vertices,cols.data):
                    k=v.index//count
                    if k>=8:
                        e.color=art.tint("Tip",.57-(k-8)*.33-.21*abs((v.index%count)/(count-1)-.5))
        flight(1,0,'Plume' if i%3 else 'OchreLight')
        flight(1,0,'Plume',True)
        flight(.351,8,'Dye')
        flight(.34,-7,'Trim',True)


def clothing(contours):
    j="Chest"
    neck=[(733,59,52,0,-2,.32),(769,47,45,0,0,.56),
        (793,39,40,0,4,.55),(823,42,43,0,6,.36),(846,43,43,0,5,.23)]
    def anatomy(x,h,z,a,i,t):
        if z>0:
            hollow=exp(-(x/6)**2-((h-553)/5.2)**2)
            z-=4*hollow
            t-=.34*hollow+.042*cos(x*.09)*sin(pi*i/9)
        return (x,h,z),t+.023*cos(a*6)
    trunk=[(448,106,77,0,0,.19),(492,112,81,0,-1,.34),
        (517,106,75,0,2,.42),(540,96,72,0,5,.58),(552,91,70,0,5,.48),
        (574,89,71,0,7,.64),(591,93,72,0,6,.52),
        (606,98,76,0,4,.5),(631,104,77,0,4,.18),(675,104,83,0,3,.24),
        (706,118,86,0,5,.38),(730,134,81,0,3,.5),(751,146,74,0,1,.59),
        (766,140,68,0,1,.67),(776,117,58,0,0,.61),(786,74,46,0,0,.53),
        (795,44,38,0,1,.42)]
    body=upper_body.sculpt(trunk,neck,contours,147,1,anatomy,hero=True)
    # A continuous dyed upper edge follows the neck, then falls to meet
    # the ribs below each arm. The turn-under stays behind the piping.
    path=art.spline([(0,726,105),(18,734,104),(38,746,96),(54,758,85),
        (67,773,67),(75,784,47),(84,782,46),(94,759,61),(105,728,62),
        (114,710,54),(118,701,39),(119,694,22),(118,691,0),
        (117,696,-21),(114,703,-38),(108,714,-52),(98,722,-61),
        (86,729,-68),(71,735,-77),(52,741,-83),(34,746,-86),(0,749,-88)],2)
    path=path+[(-x,y,z) for x,y,z in reversed(path[1:-1])]
    def weave(row,u,k):
        i=round(len(path)*u)%len(path)
        a=i*2*pi/len(path)
        height,width,depth,amount,t=row
        x=width*sin(a)
        z=depth*cos(a)+6
        z+=9*exp(-((height-674)/37)**2)*max(cos(a),0)
        h=height+4*cos(a*2)
        if amount>0:
            px,py,pz=path[i]
            f=sin(pi*amount)
            h=blend(h,py,amount)
            z=blend(z,pz,amount)+4*f*cos(a)
            x=blend(x,px,amount)+3*f*sin(a)
            if amount>1:
                h-=9
                x*=.89
                z*=.83
        return (x,h,z),t+.025*sin(9*a+.6*k)+.018*cos(13*a-1.3*k)
    surface("Halter",j,"Dye",[
        (597,102,80,0,.17),(602,110,85,0,.42),(624,113,87,0,.47),
        (637,119,93,0,.53),(652,126,98,0,.5),(673,130,101,0,.55),
        (680,129,102,.23,.6),(681,128,100,.57,.66),(681,124,100,.81,.6),
        (681,124,100,.94,.49),(681,124,100,1,.6),(681,124,100,1.01,.25)],
        round(len(path)/.77),weave,caps=False)
    cord("Neck binding",j,"Trim",path+[path[0]],3.9,.62,8,1,axis=(0,1,0))
    cord("Braided edge",j,"Honey",[(x*1.021,y-1,z*1.027) for x,y,z in path+[path[0]]],
         2.4,.66,8,1,axis=(0,1,0))
    def lower(x,h,z,a,k,t):
        return (x,h+4*cos(a*2),z+1.8*max(0,cos(a))),t+.036*cos(12*a)
    loft("Hem",j,"Trim",[(596,102,81,0,5,.22),(600,108,86,0,5,.48),
        (614,116,90,0,5,.59),(619,115,89,0,6,.35)],42,lower)
    loft("Hem line",j,"Honey",[(609,115,91,0,6,.39),(611,117,92,0,6,.74),
        (614,117,92,0,6,.65),(616,115,91,0,6,.43)],42,lower)
    # The chest motif follows the forward slope of the halter.
    points=[(0,727,111),(54,681,116),(0,635,109),(-54,681,116),
            (0,705,123),(27,681,126),(0,657,121),(-27,681,126)]
    mesh("Loom motif",j,"Honey",points,[((k+1)%4,k,4+k,4+(k+1)%4) for k in range(4)],
         [.77,.56,.49,.71,.81,.72,.47,.68],False)
    tablet("Loom centre","Honey",[(0,694,122),(11,681,125),(0,669,125),(-11,681,125)],4,1,.59,j,1)
    # Ivory teeth lie along the same curve as the braided necklace.
    def necklace(u):
        return 78*sin(u),740+47*(1-cos(u))**.81,103*cos(u)+12+17*sin(u)**2
    cord("Neck cord",j,"Bark",[necklace(i*.142) for i in range(-11,12)],5,.67,8)
    for side in (-1,1):
        for k in range(1,7):
            angle=k*.23
            x,y,z=necklace(angle*side)
            x+=side*1.5
            sweep("Tooth",j,"Ivory",[(x,y+1,z,5,4,.35),(x*1.08,y-3,z+5,8,7,.68),
                  (x*1.13,y-12,z+10,6,6,.91),(x*1.09,y-22,z+12,3,3,.76),
                  (x*1.06,y-26,z+14,.5,.8,.49)],2,8)
            egg("Knot",j,"Honey",(x*1.03,y+1,z+1),(6,4,6),.52,8,4)
    tablet("Pendant rim","Honey",[(0,750,114),(16,732,117),(0,707,122),(-16,732,117)],12,2,.68,j,4)
    tablet("Pendant","Jade",[(0,746,120),(11,732,123),(0,713,126),(-11,732,123)],10,1.1,.76,j,7)
    return body


def skirt():
    j="Hip"
    def shape(x,h,z,a,k,t):
        p=cos(11*a+.007*h)
        box=1+.065*fade(h,496,423)*sin(2*a)**2
        return (x*box+sin(a)*p,h,z*box+cos(a)*p),t+.059*p
    loft("Wrap skirt",j,"Dye",[(356,158,113,0,0,.24),(364,162,116,0,0,.38),
        (380,159,115,0,0,.5),(419,151,110,0,0,.55),(462,137,95,0,0,.41),
        (498,120,83,0,0,.32),(516,109,74,0,0,.46)],28,shape)
    for i in range(2):
        def hem(x,h,z,a,k,t):
            fold=abs(cos(a))**1.45
            lift=fold*(78-13*i)*[1,1,.93,.39,.05][k]
            x,h,z=shape(x,h+lift,z,a,k,t)[0]
            return (x,h,z),t+.065*cos(9*a+.8*k)
        r=171-i*6
        h=346+i*76
        loft("Folded skirt",j,"Trim" if i==0 else "Dye",[
             (h,r,119,0,0,.21),(h+5,r+2,121,0,0,.45),(h+20,r,120,0,0,.62),
             (h+53,r-11,111,0,0,.57),(h+84,r-36,99,0,0,.46)],29,hem)
        loft("Fold piping",j,"Sky" if i else "Dye",[
             (h+8,r+3,123,0,0,.31),(h+11,r+4,124,0,0,.62),(h+18,r+2,123,0,0,.56)],29,hem)
    for f in (-1,1):
        part="FrontDrape" if f>0 else "BackDrape"
        def front(v,u,k):
            t,y=v
            dist=blend(115,158,t**.68)+11*sin(t*pi)-28*fade(t,.53,1)
            return ((2*u-1)*58,blend(506,185,t),f*(dist+3*cos(3*pi*u)-3*abs(2*u-1))),y+.065*sin(5*pi*u+.2*k)
        values=[(0,.21),(.09,.43),(.19,.59),(.33,.51),(.51,.54),(.76,.53),
                (.89,.50),(.91,.68),(.95,.61),(.96,.44),(1,.28)]
        obj=surface("Panel",part,"Dye",values,22,front,closed=False,caps=False,flip=f>0)
        count=len(obj.data.vertices)//len(values)
        for v,col in zip(obj.data.vertices,obj.data.color_attributes['Pigment'].data):
            i,k=divmod(v.index,count)
            if (i in (7,8) and k not in (0,count-1)) or (i<9 and k in (1,2,count-2,count-3)):
                col.color=art.tint("Sky",.63+.075*cos(k*.8))
        for edge in [0,1]:
            cord("Edge tape",part,"Trim",[front((t,0),edge,0)[0] for t in (0,.25,.5,.75,1)],1.68,.71,n=6)
    def braid(x,y,z,a,i,t):
        return (x,y-7*cos(a*2),z),t+.103*math_saw(a*32+i*2.)+.067*math_saw(32*a-i*2.)
    loft("Belt",j,"Bark",[(491,128,101,0,0,.21),(496,129,104,0,0,.36),
        (503,126,101,0,0,.52),(510,123,98,0,0,.55),(517,120,95,0,0,.63),
        (524,117,91,0,0,.53),(531,112,88,0,0,.75),(535,110,86,0,0,.43)],97,braid)
    tablet("Clasp","Honey",[(-29,531,116),(29,531,116),(29,480,131),(-29,480,131)],16,3.5,.73,j)
    tablet("Clasp enamel","Dye",[(-14,517,124),(14,517,124),(14,494,132),(-14,494,132)],4,1.8,.41,j)


def math_saw(q):
    return abs((q/pi)%2-1)-.5


def staff():
    j="RightEquipment"
    x,z=203,33
    loft("Heartwood",j,"Bark",[(105,6,6,x,z,.23),(115,13,13,x,z,.59),
         (308,13,12,x,z,.63),(417,12,13,x,z,.38),(570,13,14,x,z,.47),
         (767,16,15,x,z,.58),(795,19,18,x,z,.42),(839,20,18,x,z,.44)],12)
    loft("Ferrule",j,"Honey",[(104,6,6,x,z,.27),(118,14,14,x,z,.67),
         (127,17,17,x,z,.82),(148,12,12,x,z,.37),(152,14,14,x,z,.58)],9)
    for y,r in [(161,15),(413,14),(482,15),(530,17),(757,19),(774,21),(818,25)]:
        loft("Staff band",j,"Honey",[(y-6,r-1,r-1,x,z,.26),(y-3,r,r,x,z,.54),
             (y+5,r,r,x,z,.86),(y+8,r-1,r-1,x,z,.42)],11)
    loft("Collar",j,"Jade",[(779,18,18,x,z,.21),(794,20,20,x,z,.77),
         (809,19,18,x,z,.41),(815,17,17,x,z,.32)],10)
    for s in (-1,1):
        sweep("Sun clasp",j,"Honey",[(x,819,z,14,15,.41),(x+38*s,841,z,15,12,.59),
            (x+55*s,881,z,11,8,.74),(x+45*s,916,z,2,2,.97)],3,8)
        sweep("Laurel",j,"Carving",[(x+22*s,830,z,8,8,.46),(x+48*s,851,z,10,7,.74),
            (x+69*s,891,z,1,1,.95)],3,7)
        egg("Inlaid greenstone",j,"Jade",(x+42*s,849,z+9),(7,13,6),.78,7,4,-24*s)
    loft("Water stone",j,"Jade",[(828,6,6,x,z,.22),(869,34,33,x,z,.5),
         (885,35,33,x,z,.85),(930,3,3,x,z,.96)],7,smooth=False)
    for s in (-1,1):
        egg("Glint",j,"Light",(x-10,886,z+28*s),(5,11,3),.97,7,4,-19)


def sculpt(armature,name):
    for key,colours in PAINT.items():
        art.RAMPS[key]=tuple(map(linear,colours))
    body=None
    if name=='blender':
        masked_head()
        fan()
        body=clothing(arms())
        skirt()
        legs()
        upper_body.fit(body,armature)
    staff()
    for obj in PARTS:
        if body and obj==body[0]:continue
        label=obj.name.split('.')[0]
        bind(obj,armature,[weights(label,obj['part'],v) for v in obj.data.vertices])
    return PARTS

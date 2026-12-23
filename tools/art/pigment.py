"""Geometry and vertex pigment helpers for our illustrated Blender actors."""
from math import sin, cos, pi, sqrt

import bpy
from finishes import FINISH, ROUGHNESS, METALNESS, FABRIC, FEATHER, EYE
from mathutils import Vector

TAU = pi * 2
MATERIALS = {}
PARTS = []


def xyz(p):
    return Vector((p[0], -p[2], p[1])) / 1000


def blend(a, b, t):
    return a * (1-t) + b * t


def clamp(x):
    return min(1, max(0, x))


def linear(rgb):
    def decode(v):
        return v / 12.92 if v < .04045 else ((v+.055)/1.055)**2.4
    return Vector(tuple(decode(int(rgb[i:i+2], 16)/255) for i in (0, 2, 4)))


RAMPS = {}


def tint(paint, tone):
    lo, med, hi = RAMPS[paint]
    t = clamp(tone)*2
    c = blend(lo, med, t) if t <= 1 else blend(med, hi, t-1)
    return (*c, 1)


def finish(obj):
    label=obj.name.split('.')[0]
    if label in ('Eyes','Iris','Pupil','Amber','Glint'):return EYE
    if label in ('Flight','Dyed root'):return FEATHER
    return FINISH.get(obj['paint'],FABRIC)


def swatch(finish,point):
    # Local coordinates stay with the pigment as the skeleton bends. A
    # tile is two metres across, enough even for the end of the fan.
    x,h,z=point
    if finish==FEATHER:
        # Use radial coordinates for finer strokes along each vane.
        return finish+.5+x*.7,h-.936
    return finish+.5+.50*x-.19*z,h+.15*z


def material(name):
    if name in MATERIALS:
        return MATERIALS[name]
    mat = bpy.data.materials.new("Paint - " + name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    surface = nodes.get('Principled BSDF')
    paint = nodes.new('ShaderNodeVertexColor')
    paint.layer_name = "Pigment"
    paint.location = (-360, 180)
    mat.node_tree.links.new(paint.outputs['Color'], surface.inputs['Base Color'])
    finish = FINISH.get(name,FABRIC)
    surface.inputs['Roughness'].default_value = ROUGHNESS[finish]
    surface.inputs['Metallic'].default_value = METALNESS.get(finish,0)
    if name=="Light":
        mat.node_tree.links.new(paint.outputs['Color'], surface.inputs['Emission Color'])
        surface.inputs['Emission Strength'].default_value = .09
    mat.diffuse_color = tint(name,.60)
    MATERIALS[name] = mat
    return mat


def mesh(label, joint, paint, points, faces, tones, smooth=True):
    data = bpy.data.meshes.new(label)
    data.from_pydata([xyz(p) for p in points], [], faces)
    data.update()
    obj = bpy.data.objects.new(label, data)
    bpy.context.collection.objects.link(obj)
    data.materials.append(material(paint))
    attribute = data.color_attributes.new(name="Pigment", type='FLOAT_COLOR', domain='POINT')
    for item, value in zip(attribute.data, tones):
        item.color = tint(paint,value)
    for poly in data.polygons:
        poly.use_smooth = smooth
    obj['part'] = joint
    obj['paint'] = paint
    PARTS.append(obj)
    return obj


def surface(label, joint, paint, rows, n, at, *, closed=True, caps=True, smooth=True, flip=False):
    # Reduce cross sections without collapsing the narrow fittings.
    n = max(6, round(n*.77))
    points, tones, faces = [], [], []
    for k, row in enumerate(rows):
        for i in range(n):
            a = i / (n if closed else n-1)
            p, c = at(row, a, k)
            points.append(p)
            tones.append(c)
            if k and (closed or i<n-1):
                j = (i+1)%n
                faces.append(((k-1)*n+i,(k-1)*n+j,k*n+j,k*n+i))
    if caps and closed:
        faces.append(tuple(reversed(range(n))))
        start = len(points)-n
        faces.append(tuple(range(start, start+n)))
    if flip:
        faces = [tuple(reversed(f)) for f in faces]
    return mesh(label, joint, paint, points, faces, tones, smooth)


def loft(label, joint, paint, rows, n=16, warp=None, smooth=True):
    # (vertical position, half width, half depth, lateral centre, forward centre, tone)
    def at(row, u, k):
        h, w, d, cx, cz, t = row
        a = u*TAU
        p = (cx+w*sin(a), h, cz+d*cos(a))
        shade = t+.08*cos(a+.57)+.024*cos(3*a+.33)
        return warp(*p,a,k,shade) if warp else (p, shade)
    return surface(label,joint,paint,rows,n,at,smooth=smooth)


def egg(label,joint,paint,center,rad,shade=.51,n=12,bands=7,tilt=0):
    x,h,z = center
    a,b,c = rad
    rows=[]
    for i in range(bands+1):
        r = (i/bands-.5)*3.045
        rows.append((h+b*sin(r),a*cos(r),c*cos(r),x+tilt*sin(r),z,shade+.20*sin(r)))
    return loft(label,joint,paint,rows,n)


def spline(points, steps):
    ps=[Vector(p) for p in points]
    result=[]
    for i in range(len(ps)-1):
        a,b,c,d = ps[max(0,i-1)],ps[i],ps[i+1],ps[min(i+2,len(ps)-1)]
        for j in range(steps):
            t = j/steps
            result.append(tuple(b+.5*((c-a)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t)))
    return result+[tuple(ps[-1])]


def sweep(label,joint,paint,path,steps=3,n=8,axis=(0,0,1),stripes=0):
    # Each knot stores x, height, front, half width, half depth and pigment.
    points = spline(path,steps)
    tangents=[]
    for i in range(len(points)):
        delta = Vector(points[min(i+1,len(points)-1)][:3])-Vector(points[max(0,i-1)][:3])
        tangents.append(delta.normalized())
    frames=[]
    b=Vector(axis)
    for t in tangents:
        a=b.cross(t).normalized()
        b=t.cross(a).normalized()
        frames.append((a,b))
    def at(row,u,k):
        x,h,z,w,d,c = row
        v,f = frames[k]
        a=TAU*u
        r=1+stripes*.036*sin(3*a+k*.11)
        p=Vector((x,h,z))+v*(cos(a)*w*r)+f*(sin(a)*d*r)
        return tuple(p), c+.095*sin(a-.4)+stripes*(.057*sin(3*a+.77)+.065*cos(5*a))
    return surface(label,joint,paint,points,n,at)


def cord(label,joint,paint,path,radius,shade=.61,n=6,steps=2,axis=(0,0,1)):
    return sweep(label,joint,paint,[(*p,radius,radius,shade) for p in path],steps,n,axis)


def shade(parts,distance=.074):
    from mathutils.bvhtree import BVHTree
    # Use a small hemisphere in bind space to pick out folds and socket depth.
    # Retractable props do not cast a permanent shadow through the torso.
    pieces=[obj for obj in parts if not obj['part'].endswith('Equipment')]
    coords=[]
    polys=[]
    for obj in pieces:
        base=len(coords)
        data=obj.data
        data.calc_loop_triangles()
        coords.extend(v.co for v in data.vertices)
        polys.extend(tuple(base+i for i in tri.vertices) for tri in data.loop_triangles)
    tree=BVHTree.FromPolygons(coords,polys,all_triangles=True)
    horizon=[]
    for k in range(12):
        h=sqrt((k+.5)/12)
        r=sqrt(1-h*h)
        a=k*2.4
        horizon.append(Vector((r*sin(a),r*cos(a),h)))
    for obj in pieces:
        data=obj.data
        pigment=data.color_attributes['Pigment']
        for v,rgba in zip(data.vertices,pigment.data):
            n=v.normal
            origin=v.co+n*.0017
            rotation=n.to_track_quat('Z','Y')
            shade=0.
            for sample in horizon:
                point,normal,face,d=tree.ray_cast(origin,rotation@sample,distance)
                if d is not None: shade+=1-d/distance
            r,g,b,a=rgba.color
            f=min(1,shade/11)
            rgba.color=(r*(1-.51*f),g*(1-.55*f),b*(1-.41*f),a)


def side_name(s,part):
    return ("Left" if s<0 else "Right")+part

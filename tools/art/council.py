"""Render the eight original headdresses at rest in lobby palette order.
Blender 4.5 -b --factory-startup --python council.py -- CoastMasks.png 192
Add --portraits for CoastLeaders.png with the shoulders in frame.
"""
from math import radians
from pathlib import Path
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0,str(Path(__file__).parent))
import coastal_masks as costumes
import pigment as art
import shaman_rig as rig

TRIBES = ("Azure","Rust","Sun","Jade","Iris","Ember","Tide","Ash")


def frame_bust(index,top):
    # Crop the meshes in the camera plane so no part of an arm can
    # intrude into the adjacent tribe's tile. The rim light is shared.
    width=max(abs(v.co.x) for obj in art.PARTS for v in obj.data.vertices if v.co.z>.78)
    size=max(top-.595,.498,2.15*width)
    pose=Matrix.Rotation(radians(10),4,'Z')
    center=top+.021-size/2
    for obj in art.PARTS:
        mesh=obj.data
        mesh.transform(pose)
        if not any(v.co.z>center-size/2 for v in mesh.vertices):
            obj.hide_render=True
            continue
        bm=bmesh.new()
        bm.from_mesh(mesh)
        for plane,normal in [((0,0,center-.498*size),(0,0,-1)),
                             ((-.498*size,0,0),(-1,0,0)),
                             ((.498*size,0,0),(1,0,0))]:
            bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],
                                   plane_co=plane,plane_no=normal,clear_outer=True)
        bm.to_mesh(mesh)
        bm.free()
        obj.scale=(1/size,)*3
        obj.location=(index%4-1.5,0,.5-index//4-center/size)


def assemble(portraits):
    for i,name in enumerate(TRIBES):
        art.PARTS.clear()
        costumes.mask(name)
        if portraits:
            dye=costumes.DYES[name]
            art.RAMPS["Sky"]=tuple(map(art.linear,(dye[0],dye[2],"fff5c9")))
            costumes.cloth.clothing(costumes.cloth.arms())
            costumes.wrap(name)
        art.shade(art.PARTS,.045)
        vertices=[v.co for part in art.PARTS for v in part.data.vertices]
        left,right=[fn(p.x for p in vertices) for fn in (min,max)]
        foot,top=[fn(p.z for p in vertices) for fn in (min,max)]
        if portraits:
            frame_bust(i,top)
            continue
        scale=.92/max(right-left,top-foot)
        offset=Vector((i%4-1.5-scale*(right+left)/2,0,.5-i//4-scale*(foot+top)/2))
        for obj in art.PARTS:
            obj.scale=(scale,)*3
            obj.location=offset


def studio(scene,portraits):
    def place(data,position):
        obj=bpy.data.objects.new(data.name,data)
        scene.collection.objects.link(obj)
        obj.location=position
        obj.rotation_euler=(-obj.location).to_track_quat('-Z','Y').to_euler()
        return obj

    camera=bpy.data.cameras.new("Mask board")
    camera.type='ORTHO'
    camera.ortho_scale=4
    scene.camera=place(camera,(0,-7,0))
    for name,position,color,energy in [
            ("Key",(-1.4,-2.7,3.2),(1,.86,.66),3.45),
            ("Fill",(1.8,-2.8,1.1),(.63,.79,1),1.5),
            ("Glint",(-.4,-4,.3),(1,.91,.77),.86),
            ("Edge",(.8,1.6,2.25),(.64,.79,1),5.15)]:
        sun=bpy.data.lights.new(name,'SUN')
        sun.energy,sun.color,sun.angle=energy,color,radians(19)
        place(sun,position)
    scene.world=bpy.data.worlds.new("Studio")
    scene.world.color=(.115,.138,.185)
    scene.render.engine='CYCLES'
    scene.cycles.samples=32
    scene.cycles.use_denoising=True
    scene.cycles.seed=617
    scene.view_settings.view_transform='Standard'
    scene.view_settings.exposure=-.32 if portraits else -.20


def render(path,side,portraits):
    rig.reset()
    scene=bpy.context.scene
    assemble(portraits)
    studio(scene,portraits)
    target=scene.render
    target.resolution_x=side*4
    target.resolution_y=side*2
    target.resolution_percentage=100
    target.film_transparent=True
    target.image_settings.file_format='PNG'
    target.image_settings.color_mode='RGBA'
    target.filepath=str(path.resolve())
    bpy.ops.render.render(write_still=True)


if __name__=="__main__":
    args=sys.argv[sys.argv.index("--")+1:]
    render(Path(args[0]),int(args[1]) if len(args)>1 else 192,'--portraits' in args)

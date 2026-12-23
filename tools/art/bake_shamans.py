"""Offline, with Blender 4.5.

  blender -b --factory-startup --disable-autoexec --python bake_shamans.py -- SOURCE DEST

For the two independently generated surfaces put the raw, unrigged GLBs in
SOURCE as tripo.glb and meshy.glb. Add 'blender' after DEST to bake the fully
local sculpt alone. DEST receives three playable caches, three editable projects,
three animated GLBs and one common motion table. No runtime add-ons required.
"""
from pathlib import Path
import sys
import bpy
from mathutils import Vector

sys.path.insert(0,str(Path(__file__).parent))
import shaman_rig as rig
import shaman_motion as motion
import reed_crown
from shaman_glb import write_glb

NAMES={'blender':'Blender','tripo':'Tripo','meshy':'Higgsfield'}


def make(folder,name):
    rig.reset()
    arm=rig.rig()
    src=folder/(name+'.glb')
    objects=[] if name=='blender' else [rig.imported(src,arm)]
    objects+=reed_crown.sculpt(arm,name)
    bpy.context.view_layer.update()
    if name=="blender":reed_crown.art.shade(objects,.048)
    return arm,objects,b'' if name=='blender' else rig.unwrap(src)


def studio(scene):
    # The rig can be selected independently of these review-only objects.
    review=bpy.data.collections.new("Review camera and lights")
    scene.collection.children.link(review)
    target=Vector((0,0,.6))

    def place(data,position):
        item=bpy.data.objects.new(data.name,data)
        review.objects.link(item)
        item.location=position
        item.rotation_euler=(target-item.location).to_track_quat('-Z','Y').to_euler()
        return item

    cam=bpy.data.cameras.new("Full figure")
    cam.type='ORTHO'
    cam.ortho_scale=1.56
    scene.camera=place(cam,(1.86,-5.52,1.53))
    for label,position,color,energy,size in [
            ("Key",(-2,-2.5,3.2),(1,.87,.67),250,2.3),
            ("Fill",(1.8,-2,1.5),(.61,.78,1),86,2.8),
            ("Rim",(1.2,1.7,2.2),(.65,.78,1),198,1.5)]:
        light=bpy.data.lights.new(label,type='AREA')
        light.energy,light.color,light.size=energy,color,size
        light.shape='DISK'
        place(light,position)
    scene.render.engine='CYCLES'
    scene.cycles.samples=24
    scene.cycles.use_denoising=True
    scene.render.resolution_x=1200
    scene.render.resolution_y=1200
    scene.render.resolution_percentage=100
    scene.view_settings.view_transform='Standard'
    scene.view_settings.exposure=-.12
    scene.world=bpy.data.worlds.new("Twilight")
    scene.world.color=(.022,.034,.062)


def save(arm,dest):
    scene=bpy.context.scene
    studio(scene)
    scene.render.fps=motion.FPS
    scene.frame_start=1
    frame=1
    for clip,count in motion.CLIPS:
        scene.timeline_markers.new(clip,frame=frame)
        for sample in motion.performance(clip,count):
            motion.apply(arm,sample,frame)
            frame+=1
        frame+=6
    scene.frame_end=frame-7
    scene.frame_set(1)
    arm.animation_data.action.name="Shaman - locomotion, prayer and seven spell gestures"
    bpy.context.preferences.filepaths.save_version=0
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type!='VIEW_3D': continue
            view=area.spaces.active
            view.region_3d.view_distance=2.06
            view.region_3d.view_location=(0,0,.55)
            view.region_3d.view_rotation=Vector((-.32,.92,-.15)).to_track_quat('-Z','Y')
            view.shading.type='MATERIAL'
            view.overlay.show_overlays=False
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=arm
    bpy.ops.file.pack_all()
    bpy.ops.wm.save_as_mainfile(filepath=str(dest.with_suffix('.blend')))
    write_glb(dest,rig.BONES,rig.VERTEX,motion.CLIPS)
    print("Saved",dest.name,"frames",scene.frame_end)


if __name__=='__main__':
    args=sys.argv[sys.argv.index('--')+1:]
    source,dest=[Path(arg).resolve() for arg in args[:2]]
    dest.mkdir(parents=True,exist_ok=True)
    motion.export_motion(dest/'Motion.bytes')
    cache='--cache-only' in args
    for name in [a for a in args[2:] if a in NAMES] or NAMES.keys():
        arm,parts,pixels=make(source,name)
        path=dest/NAMES[name]
        rig.serialize(path.with_suffix('.bytes'),parts,pixels)
        if not cache:
            save(arm,path)

"""Run with Blender 4.5 in background mode. Example:
blender -b --factory-startup --python-exit-code 1 --python bake_people.py -- OUTPUT --cache-only
"""
import argparse
from pathlib import Path
import sys
import bpy

sys.path.insert(0, str(Path(__file__).parent))
import troupe
from pigment import shade
from troupe import rig
from troupe_body import frame
from troupe_faces import face
from troupe_expression import Expressions
from troupe_cloth import clothes
from troupe_tools import props


def build(role,destination,cache_only,takes):
    arm=troupe.prepare(role)
    body=frame(role)
    face(role)
    clothes(role)
    props(role)
    objects=troupe.fit(arm,body)
    bpy.context.view_layer.update()
    shade(objects)
    expressions=Expressions(objects)
    rig.serialize(destination/(role+'.bytes'),objects,b'',expressions)
    expressions.write(destination/'Expressions'/(role+'.bytes'))
    if not cache_only:
        from troupe_motion import save
        save(arm,destination/role,role,takes,expressions)


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('output',type=Path)
    parser.add_argument('--motion',type=Path,help='Optional capture of in-game animation')
    parser.add_argument('--cache-only',action='store_true')
    parser.add_argument('--roles',choices=list(troupe.SPREAD),nargs='+',default=list(troupe.SPREAD))
    args=parser.parse_args(sys.argv[sys.argv.index('--')+1:])
    destination=args.output.resolve()
    destination.mkdir(parents=True,exist_ok=True)
    takes={}
    if args.motion:
        from troupe_motion import read_takes
        takes=read_takes(args.motion)
    for role in args.roles:
        build(role,destination,args.cache_only,takes.get(role,[]))

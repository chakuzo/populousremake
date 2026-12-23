"""Check the exported trial meshes and foot contacts with stock Python 3."""

import math
import struct
import sys
from pathlib import Path

CACHE = Path(__file__).resolve().parents[2] / 'game/Assets/Populous/Resources/ShamanSculpt'
JOINTS = 25
COASTAL = ('Azure', 'Rust', 'Sun', 'Jade', 'Tide', 'Iris', 'Ash', 'Ember')
VERTEX = struct.Struct('<3f3f2f4B4B4B')
FRAME = struct.Struct('<' + str(3 + JOINTS*4) + 'f')
CLIPS = ('Idle', 'Walk', 'Run', 'Cast', 'Pray', 'Hurl', 'Tempest', 'Fault', 'Bless', 'Summon', 'Whorl', 'Founding')


def require(condition, message):
    if not condition:
        raise ValueError(message)


def mesh(path):
    with path.open('rb') as f:
        magic, nv, ni, size = struct.unpack('<4sIII', f.read(16))
        require(magic == b'RED1' and 0 < nv <= 65535 and ni and ni % 3 == 0, path)
        require(path.stat().st_size == 16 + nv*VERTEX.size + ni*2 + size, path)
        joints = set()
        finishes = set()
        for p in VERTEX.iter_unpack(f.read(nv * VERTEX.size)):
            require(all(map(math.isfinite, p[:8])), 'Invalid position, normal or UV')
            require(abs(math.hypot(*p[3:6]) - 1) < 1e-4, 'Invalid normal')
            require(sum(p[16:]) == 255, 'Missing skin weights')
            require(p[11] == 255 or (size and p[11] == 0), 'Missing paint')
            if p[11]:
                finish=math.floor(p[6])
                require(1<=finish<=9 and .05<p[6]-finish<.95,'Invalid pigment coordinates')
                finishes.add(finish)
            joints.update(i for i, w in zip(p[12:16], p[16:]) if w)
        rigid = path.stem.startswith('Coast') and path.stem[5:] not in {'Azure','Tide','Jade'}
        if not size:
            required={1,2,3,4,5,8} if rigid else {1,2,3,4,5,6,8}
            require(required <= finishes,'Missing costume finish')
        # Rigid crests must not bend with the loose feather bones. The jade
        # crest is tall enough for the top spring, its side feathers are short.
        expected=set(range(JOINTS))
        if rigid:
            expected.difference_update((20,21,22))
        require(joints == expected, f'{path} has a different skeleton: {joints ^ expected}')
        require(max(i for i, in struct.iter_unpack('<H', f.read(ni*2))) < nv, 'Bad vertex index')
        if size:
            require(f.read(8).startswith((b'\x89PNG', b'\xff\xd8')), 'Unexpected image format')
        print(f'{path.stem} has {nv} vertices, {ni//3} triangles and {len(joints)} joints.')


def add(a, b):
    return tuple(x+y for x, y in zip(a, b))


def rotate(q, v):
    x, y, z, w = q
    a, b, c = v
    u, r, s = 2*(y*c-z*b), 2*(z*a-x*c), 2*(x*b-y*a)
    return a+w*u+y*s-z*r, b+w*r+z*u-x*s, c+w*s+x*r-y*u


def ankle_point(root, angles, side):
    thigh = 12 if side > 0 else 9
    shin = rotate(angles[thigh+1], (.012*side, -.200, -.028))
    leg = rotate(angles[thigh], add((.018*side, -.190, .022), shin))
    return add(root, rotate(angles[0], add((.071*side, -.018, 0), leg)))


def plant_error(root, angles, side, stride, contact, phase):
    # In stance the ankle moves backwards by exactly the travelling distance.
    ankle = ankle_point(root, angles, side)
    target = (.106*side, .078, stride*(contact/2-phase)-.006)
    return math.dist(ankle, target)


def motions(path):
    worst = 0
    samples = 0
    swivel = support = 0
    with path.open('rb') as f:
        header = struct.unpack('<4sIII', f.read(16))
        require(header == (b'ACT1', JOINTS, len(CLIPS), 30), 'Wrong motion table')
        for name in CLIPS:
            count, = struct.unpack('<I', f.read(4))
            require(1 <= count <= 900, 'Invalid frame count')
            swept=[0.]*5
            for frame in range(count+1):
                raw = FRAME.unpack(f.read(FRAME.size))
                samples += 1
                root = raw[:3]
                angles = [raw[i:i+4] for i in range(3, len(raw), 4)]
                require(all(map(math.isfinite, raw)), 'Invalid transform')
                require(all(abs(math.hypot(*q)-1) < 1e-5 for q in angles), 'Invalid quaternion')
                if not frame:
                    start = raw
                for j,angle in enumerate(angles[20:]):
                    a=math.degrees(math.asin(min(math.hypot(*angle[:3]),1)))*2
                    require(a<=(5.12 if j<3 else 8.62),'Headwear exceeded travel limit')
                    swept[j]=max(swept[j],a)
                if name == 'Founding':
                    feet = [ankle_point(root, angles, s) for s in (-1,1)]
                    look = rotate(angles[0], (0,0,1))
                    bearing = math.atan2(look[0],look[2])
                    if frame:
                        swivel += math.remainder(bearing-heading, math.tau)
                        support = max(support, min(math.dist(p,q) for p,q in zip(last_feet,feet)))
                    last_feet, heading = feet, bearing
                if name == 'Pray':
                    require(math.dist(start,raw) < 1e-6,'Shaman needs to hold her prayer pose')
                    require(abs(ankle_point(root,angles,-1)[1]-.078)<.001,'Front foot not planted')
                    knee=add(root,rotate(angles[0],add((.071,-.018,0),rotate(angles[12],(.018,-.19,.022)))))
                    require(.02<knee[1]<.074,'Back knee not on the ground')
                if frame == count:
                    require(math.dist(start, raw) < 1e-5, f'{name} does not return to its starting pose')
                if name not in ('Walk', 'Run'):
                    continue
                stride, contact = (.69, .54) if name == 'Walk' else (1.28, .30)
                for side in (-1, 1):
                    phase = (frame / count + (.5 if side < 0 else 0)) % 1
                    if phase <= contact:
                        worst = max(worst, plant_error(root, angles, side, stride, contact, phase))
            if name=='Pray':
                require(max(swept)==0,'Headwear must rest in the prayer pose')
            elif name in ('Run','Walk','Cast','Founding'):
                require(min(swept)>.1,'Missing secondary animation')
            print(f'{name} has {count} intervals at 30 fps.')
        require(not f.read(1), 'Extra motion data')
    require(abs(swivel + math.tau) < .0002, "The founding turn does not make a full circle")
    require(support < .006, "Both feet slide during the founding turn")
    print(f'Largest displacement of the supporting ankle during the ceremony {support*1000:.2f} mm.')
    require(worst < .0002, f'Ankle drifts by {worst*1000:.3f} mm during stance')
    print(f'Checked {samples} poses. Largest stance error {worst*1000:.5f} mm.')


if __name__ == '__main__':
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else CACHE
    for actor in ('Blender', 'Tripo', 'Higgsfield'):
        mesh(folder / (actor + '.bytes'))
    if folder == CACHE or any(folder.glob('Coast*.bytes')):
        for name in COASTAL:
            mesh(folder / f'Coast{name}.bytes')
    motions(folder / 'Motion.bytes')

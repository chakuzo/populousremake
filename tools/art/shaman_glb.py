"""Write one portable skinned mesh with the Shaman's named animation clips.

Blender keeps the individual editable parts and one marked timeline. This export
uses the exact quantized weights, embedded paint and samples the player reads.
The engine data already uses +Y up, +Z forward, with rest poses in metres.
"""
from io import BytesIO
from finishes import ROUGHNESS, METALNESS, NAMES
from json import dumps
from struct import Struct, pack, unpack


class Glb:
    def __init__(self):
        self.bin = bytearray()
        self.data = dict(asset=dict(version='2.0', generator='Shaman Trial'),
                         scene=0, scenes=[], nodes=[], meshes=[], skins=[], materials=[],
                         animations=[], bufferViews=[], accessors=[])

    def view(self, raw, target=None):
        self.bin.extend(b'\0' * (-len(self.bin) % 4))
        desc = dict(buffer=0, byteOffset=len(self.bin), byteLength=len(raw))
        if target:
            desc['target'] = target
        index = len(self.data['bufferViews'])
        self.data['bufferViews'].append(desc)
        self.bin.extend(raw)
        return index

    def array(self, rows, fmt, kind, *, bounds=False, normalized=False, target=None):
        row = Struct('<' + fmt)
        encoded = b''.join(row.pack(*r) for r in rows)
        desc = dict(bufferView=self.view(encoded, target), type=kind, count=len(rows),
                    componentType={'f': 5126, 'H': 5123, 'B': 5121}[fmt[-1]])
        if bounds:
            desc['min'] = list(map(min, zip(*rows)))
            desc['max'] = list(map(max, zip(*rows)))
        if normalized:
            desc['normalized'] = True
        index = len(self.data['accessors'])
        self.data['accessors'].append(desc)
        return index

    def save(self, path):
        self.data['buffers'] = [dict(byteLength=len(self.bin))]
        header = dumps(self.data, ensure_ascii=False, separators=(',', ':'), allow_nan=False).encode()
        header += b' ' * (-len(header) % 4)
        self.bin.extend(b'\0' * (-len(self.bin) % 4))
        with path.open('wb') as f:
            f.write(pack('<4sIIII', b'glTF', 2, 28 + len(header) + len(self.bin), len(header), 0x4e4f534a))
            f.write(header)
            f.write(pack('<II', len(self.bin), 0x004e4942))
            f.write(self.bin)


def build_skin(doc, bones, name):
    nodes = doc.data['nodes']
    ids = {b[0]: i for i, b in enumerate(bones)}
    inverse = []
    for key, parent, x, y, z in bones:
        translation = [x * .001, y * .001, z * .001]
        inverse.append((1,0,0,0, 0,1,0,0, 0,0,1,0, *(-p for p in translation),1))
        if parent is not None:
            ancestor = ids[parent]
            nodes[ancestor].setdefault('children', []).append(ids[key])
            translation = [p - q*.001 for p, q in zip(translation, bones[ancestor][2:])]
        nodes.append(dict(name=key, translation=translation))
    doc.data['skins'] = [dict(name='Shaman', skeleton=0, joints=list(range(len(bones))),
                              inverseBindMatrices=doc.array(inverse, '16f', 'MAT4'))]
    doc.data['scenes'] = [dict(name=name, nodes=[0, len(nodes)])]
    nodes.append(dict(name=name, mesh=0, skin=0))


def linear(channel):
    v = channel / 255
    return round((v/12.92 if v <= .04045 else ((v+.055)/1.055)**2.4)*65535)


def build_mesh(doc, path, vertex):
    with path.open('rb') as f:
        magic, nv, ni, size = unpack('<4sIII', f.read(16))
        if magic != b'RED1':
            raise ValueError('Unsupported mesh file')
        verts = list(vertex.iter_unpack(f.read(nv * vertex.size)))
        faces = list(Struct('<3H').iter_unpack(f.read(ni * 2)))
        image = f.read(size)
    if image:
        mime = 'image/png' if image.startswith(b'\x89PNG') else 'image/jpeg'
        doc.data['images'] = [dict(mimeType=mime, bufferView=doc.view(image))]
        doc.data['textures'] = [dict(source=0)]
    primitives = []
    for painted in (False, True):
        # The handmade study uses only the second group. The generated
        # studies use a UV surface followed by the vertex-painted staff.
        ids = {i: j for j, i in enumerate(i for i, v in enumerate(verts) if bool(v[11] or not image) == painted)}
        if not ids:
            continue
        points = [verts[i] for i in ids]
        # Share the full vertex streams across material sections. This
        # preserves shape key indices, joint order and the painted colours.
        regions = {}
        for tri in faces:
            if tri[0] not in ids:
                continue
            kind = int(verts[tri[0]][6]) if painted else 0
            if painted and any(int(verts[i][6]) != kind for i in tri):
                raise ValueError('Triangle straddles two costume materials')
            regions.setdefault(kind, []).extend((ids[i],) for i in tri)

        def attr(values, fmt, kind, **opts):
            return doc.array(values, fmt, kind, target=34962, **opts)

        attrs = dict(POSITION=attr([p[:3] for p in points], '3f', 'VEC3', bounds=True),
                     NORMAL=attr([p[3:6] for p in points], '3f', 'VEC3'),
                     JOINTS_0=attr([p[12:16] for p in points], '4B', 'VEC4'),
                     WEIGHTS_0=attr([p[16:20] for p in points], '4B', 'VEC4', normalized=True))
        if painted:
            attrs['COLOR_0'] = attr([(*map(linear, v[8:11]), 65535) for v in points],
                                    '4H', 'VEC4', normalized=True)
        else:
            attrs['TEXCOORD_0'] = attr([(v[6], 1-v[7]) for v in points], '2f', 'VEC2')
        for kind, indices in sorted(regions.items()):
            surface = dict(metallicFactor=METALNESS.get(kind, 0), roughnessFactor=ROUGHNESS.get(kind,.78))
            if not painted:
                surface['baseColorTexture'] = dict(index=0)
            mat = len(doc.data['materials'])
            doc.data['materials'].append(dict(name=NAMES[kind], doubleSided=True, pbrMetallicRoughness=surface))
            primitives.append(dict(attributes=attrs, material=mat,
                                   indices=doc.array(indices, 'H', 'SCALAR', target=34963)))
    doc.data['meshes'].append(dict(name=path.stem, primitives=primitives))


def build_clips(doc, path, clips, joint_count):
    samples = BytesIO(path.read_bytes())
    magic, bones, count, fps = unpack('<4sIII', samples.read(16))
    if (magic, bones, count) != (b'ACT1', joint_count, len(clips)):
        raise ValueError('Unexpected motion file')
    sample = Struct('<' + str(3+4*bones) + 'f')
    for name, intervals in clips:
        if unpack('<I', samples.read(4))[0] != intervals:
            raise ValueError('Unexpected animation duration')
        frames = [sample.unpack(samples.read(sample.size)) for _ in range(intervals+1)]
        times = doc.array([(i/fps,) for i in range(len(frames))], 'f', 'SCALAR', bounds=True)
        samplers, channels = [], []

        def channel(index, prop, data, fmt, kind):
            channels.append(dict(sampler=len(samplers), target=dict(node=index, path=prop)))
            samplers.append(dict(input=times, output=doc.array(data, fmt, kind), interpolation='LINEAR'))

        channel(0, 'translation', [frame[:3] for frame in frames], '3f', 'VEC3')
        for joint in range(bones):
            start = 3 + 4*joint
            rotations = [frame[start:start+4] for frame in frames]
            for i, q in enumerate(rotations[1:], 1):
                if sum(x*y for x, y in zip(rotations[i-1], q)) < 0:
                    rotations[i] = tuple(-v for v in q)
            channel(joint, 'rotation', rotations, '4f', 'VEC4')
        doc.data['animations'].append(dict(name=name, samplers=samplers, channels=channels))


def write_glb(dest, bones, vertex, clips):
    doc = Glb()
    build_skin(doc, bones, dest.stem)
    build_mesh(doc, dest.with_suffix('.bytes'), vertex)
    build_clips(doc, dest.with_name('Motion.bytes'), clips, len(bones))
    doc.save(dest.with_suffix('.glb'))

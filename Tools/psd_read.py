"""Minimal PSD reader (8-bit RGB, raw/RLE/zip) and compositor, for art painted outside GIMP (openCanvas, Photoshop, Krita...).

read(path) -> (W, H, nodes)   the layer tree, top first; each node:
    dict(name, visible, opacity 0..1, blend (4-letter PSD key), clip, offset (x, y), pixels RGBA uint8 array or None,
         mask (H, W) uint8 array or None, children (list for a group, else None))
composite(path, skip=lambda name: False) -> RGBA uint8 array (H, W, 4)
    The visible layers on a transparent canvas: groups, layer masks, clipping to the layer below, opacity, and the blend
    modes normal, multiply, screen, add (linear dodge) and overlay. Other blend modes are drawn as normal, and adjustment
    layers are left out; both print a note. skip also drops a whole group by its name.
    A PSD without layers (flattened) uses its merged image.
"""
import struct, zlib
import numpy as np

ADJUSTMENT = {b'SoCo', b'GdFl', b'PtFl', b'brit', b'levl', b'curv', b'expA', b'vibA', b'hue ', b'hue2', b'blnc', b'blwh',
              b'phfl', b'mixr', b'clrL', b'nvrt', b'post', b'thrs', b'grdm', b'selc'}
BLEND = {
    b'norm': lambda b, s: s,
    b'mul ': lambda b, s: b * s,
    b'scrn': lambda b, s: b + s - b * s,
    b'lddg': lambda b, s: np.minimum(b + s, 1),
    b'over': lambda b, s: np.where(b <= 0.5, 2 * b * s, 1 - 2 * (1 - b) * (1 - s)),
}


def _unpack_bits(d, n):
    out, q = bytearray(), 0
    while len(out) < n and q < len(d):
        c = d[q]; q += 1
        if c < 128: out += d[q:q + c + 1]; q += c + 1
        elif c > 128: out += d[q:q + 1] * (257 - c); q += 1
    if len(out) < n: raise ValueError('truncated PSD pixel data (was the file still being saved?)')
    return bytes(out[:n])


def _plane(d, w, h):
    """one layer channel: 2-byte compression, then the pixels"""
    if w <= 0 or h <= 0: return np.zeros((max(h, 0), max(w, 0)), np.uint8)
    comp, body = struct.unpack('>H', d[:2])[0], d[2:]
    if comp == 1:
        sizes = struct.unpack('>%dH' % h, body[:2 * h]); q, rows = 2 * h, []
        for s in sizes: rows.append(_unpack_bits(body[q:q + s], w)); q += s
        raw = b''.join(rows)
    elif comp in (2, 3): raw = zlib.decompress(body)
    elif comp == 0: raw = body
    else: raise ValueError('unsupported PSD compression %d' % comp)
    if len(raw) < w * h: raise ValueError('truncated PSD pixel data (was the file still being saved?)')
    a = np.frombuffer(raw[:w * h], np.uint8).reshape(h, w)
    return np.cumsum(a, axis=1, dtype=np.uint8) if comp == 3 else a   # 3 = zip, each row stored as differences


def _merged(d, p, nch, W, H):
    comp = struct.unpack('>H', d[p:p + 2])[0]; p += 2
    if comp == 1:
        sizes = struct.unpack('>%dH' % (nch * H), d[p:p + 2 * nch * H]); p += 2 * nch * H
        rows = []
        for s in sizes: rows.append(_unpack_bits(d[p:p + s], W)); p += s
        raw = b''.join(rows)
    elif comp == 0: raw = d[p:p + nch * W * H]
    else: raise ValueError('unsupported PSD compression %d' % comp)
    px = np.moveaxis(np.frombuffer(raw, np.uint8).reshape(nch, H, W), 0, -1)
    return px[..., :4].copy() if nch >= 4 else np.concatenate([px[..., :3], np.full((H, W, 1), 255, np.uint8)], -1)


def _blocks(d, q, end):
    """tagged blocks of a layer: {key: data}"""
    out = {}
    while q + 12 <= end:
        if d[q:q + 4] not in (b'8BIM', b'8B64'): q += 1; continue   # padding, which differs between programs
        key, n = d[q + 4:q + 8], struct.unpack('>I', d[q + 8:q + 12])[0]
        out[key] = d[q + 12:q + 12 + n]; q += 12 + n
    return out


def read(path):
    with open(path, 'rb') as f: d = f.read()
    if d[:4] != b'8BPS': raise ValueError('not a PSD file: ' + path)
    ver, nch, H, W, depth, mode = struct.unpack('>H6xHIIHH', d[4:26])
    if ver != 1: raise ValueError('%s: large document format (PSB) is not supported, save as PSD' % path)
    if depth != 8 or mode != 3: raise ValueError('%s: only 8-bit RGB is supported, save it as 8 bits/channel RGB' % path)
    p = 26
    for _ in range(2): p += 4 + struct.unpack('>I', d[p:p + 4])[0]   # colour table, image resources
    n = struct.unpack('>I', d[p:p + 4])[0]; p += 4
    after = p + n
    size = struct.unpack('>I', d[p:p + 4])[0] if n >= 4 else 0
    count = abs(struct.unpack('>h', d[p + 4:p + 6])[0]) if size else 0
    if not count:
        return W, H, [dict(name='merged image', visible=True, opacity=1.0, blend=b'norm', clip=False, offset=(0, 0),
                           pixels=_merged(d, after, nch, W, H), mask=None, children=None)]
    p += 6
    recs = []
    for _ in range(count):
        t, l, b, r, nc = struct.unpack('>iiiiH', d[p:p + 18]); p += 18
        chans = [struct.unpack('>hI', d[p + 6 * i:p + 6 * i + 6]) for i in range(nc)]; p += 6 * nc
        blend, op, clip, flags, extra = d[p + 4:p + 8], d[p + 8], d[p + 9], d[p + 10], struct.unpack('>I', d[p + 12:p + 16])[0]
        p += 16; end = p + extra
        mn = struct.unpack('>I', d[p:p + 4])[0]
        mask = struct.unpack('>iiiiBB', d[p + 4:p + 22]) if mn >= 18 else None   # top, left, bottom, right, outside, flags
        q = p + 4 + mn
        q += 4 + struct.unpack('>I', d[q:q + 4])[0]                              # blending ranges
        nl = d[q]; name = d[q + 1:q + 1 + nl].decode('utf-8', 'replace'); q += (nl + 4) // 4 * 4
        tags = _blocks(d, q, end); p = end
        if b'luni' in tags:
            u = tags[b'luni']; k = struct.unpack('>I', u[:4])[0]
            name = u[4:4 + 2 * k].decode('utf-16-be', 'replace').rstrip('\0')
        sect = tags.get(b'lsct') or tags.get(b'lsdk') or b''
        kind = struct.unpack('>I', sect[:4])[0] if len(sect) >= 4 else 0          # 1, 2 = group, 3 = its lower end
        if kind in (1, 2) and len(sect) >= 12: blend = sect[8:12]
        fill = tags[b'iOpa'][0] / 255.0 if tags.get(b'iOpa') else 1.0
        recs.append(dict(name=name, visible=not flags & 2, opacity=op / 255.0 * fill, blend=blend, clip=clip != 0, offset=(l, t),
                         pixels=None, mask=None, children=None, rect=(t, l, b, r), chans=chans, minfo=mask, kind=kind,
                         adjustment=bool(ADJUSTMENT & set(tags))))
    for L in recs:
        t, l, b, r = L.pop('rect'); w, h = r - l, b - t
        planes, m = {}, L.pop('minfo')
        for cid, n in L.pop('chans'):
            c = d[p:p + n]; p += n
            if cid == -2 and m:
                if m[5] & 2: continue                                            # the mask is switched off
                full = np.full((H, W), m[4], np.uint8)
                mt, ml, mb, mr = m[:4]
                y0, x0, y1, x1 = max(mt, 0), max(ml, 0), min(mb, H), min(mr, W)
                if y0 < y1 and x0 < x1: full[y0:y1, x0:x1] = _plane(c, mr - ml, mb - mt)[y0 - mt:y1 - mt, x0 - ml:x1 - ml]
                L['mask'] = full
            elif -1 <= cid <= 2: planes[cid] = c
        if not L['kind'] and not L['adjustment'] and w > 0 and h > 0 and {0, 1, 2} <= set(planes):
            alpha = _plane(planes[-1], w, h) if -1 in planes else np.full((h, w), 255, np.uint8)
            L['pixels'] = np.stack([_plane(planes[i], w, h) for i in (0, 1, 2)] + [alpha], -1)
    # records are stored bottom first; a group is its closing marker, its layers, then the group's own record
    root, stack = [], []
    for L in reversed(recs):
        kind = L.pop('kind')
        if kind == 3:
            if stack: stack.pop()
            continue
        (stack[-1]['children'] if stack else root).append(L)
        if kind in (1, 2): L['children'] = []; stack.append(L)
    return W, H, root


def _over(out, rgb, a, blend):
    """draw (rgb, a) on out (float RGBA, changed in place)"""
    db, ab = out[..., :3], out[..., 3:4]
    oa = a + ab * (1 - a)
    if blend != b'norm': rgb = (1 - ab) * rgb + ab * BLEND[blend](db, rgb)
    out[..., :3] = np.where(oa > 0, (rgb * a + db * ab * (1 - a)) / np.maximum(oa, 1e-6), 0)
    out[..., 3:4] = oa


def composite(path, skip=lambda name: False):
    W, H, root = read(path)
    notes = []

    def mode(L):
        if L['blend'] in BLEND: return L['blend']
        if L['blend'] != b'pass': notes.append('blend mode "%s" of layer "%s" is drawn as normal' % (L['blend'].decode('latin-1').strip(), L['name']))
        return b'norm'

    def shown(L): return L['visible'] and not skip(L['name'])

    def image(L):
        """the layer or group alone on the canvas, its mask applied (not its opacity)"""
        im = np.zeros((H, W, 4), np.float32)
        if L['children'] is not None: draw(L['children'], im)
        elif L['pixels'] is not None:
            (ox, oy), (h, w) = L['offset'], L['pixels'].shape[:2]
            x0, y0, x1, y1 = max(ox, 0), max(oy, 0), min(ox + w, W), min(oy + h, H)
            if x0 < x1 and y0 < y1: im[y0:y1, x0:x1] = L['pixels'][y0 - oy:y1 - oy, x0 - ox:x1 - ox] / np.float32(255)
        elif L.get('adjustment'): notes.append('adjustment/fill layer "%s" is left out: merge it into the layer below' % L['name'])
        if L['mask'] is not None: im[..., 3] *= L['mask'] / np.float32(255)
        return im

    def draw(nodes, out):
        i = len(nodes) - 1
        while i >= 0:                                   # bottom to top
            base, clipped = nodes[i], []
            i -= 1
            while i >= 0 and nodes[i]['clip']: clipped.append(nodes[i]); i -= 1
            if not shown(base): continue                # layers clipped to a hidden layer are hidden too
            clipped = [L for L in clipped if shown(L)]
            if base['blend'] == b'pass' and base['opacity'] == 1 and base['mask'] is None and not clipped:
                draw(base['children'], out); continue   # pass-through group: its layers blend with what is below it
            im = image(base)
            if clipped:
                inner = im.copy(); inner[..., 3] = 1    # painted on the base's colours, cut to the base's outline
                for L in clipped:
                    c = image(L); _over(inner, c[..., :3], c[..., 3:4] * L['opacity'], mode(L))
                im[..., :3] = inner[..., :3]
            _over(out, im[..., :3], im[..., 3:4] * base['opacity'], mode(base))

    out = np.zeros((H, W, 4), np.float32)
    draw(root, out)
    for n in dict.fromkeys(notes): print('PSD note: %s' % n)
    return (np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8)

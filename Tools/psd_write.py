"""Minimal layered PSD writer (8-bit RGB, RLE), for files that are painted on in openCanvas, Photoshop...; psd_read reads them back.

write(path, layers)   layers top first: dict(name, pixels RGBA uint8 array (H, W, 4), all the size of the canvas, opacity 0..1)
"""
import os, struct
import numpy as np


def _pack_row(row):
    """PackBits of one row (uint8 array)"""
    edges = np.flatnonzero(row[1:] != row[:-1]) + 1
    starts = [0, *edges.tolist()]; ends = [*edges.tolist(), len(row)]
    raw, out, lit = row.tobytes(), bytearray(), 0            # lit: where the bytes not written yet begin
    def literal(a, b):
        while a < b:
            n = min(128, b - a); out.append(n - 1); out.extend(raw[a:a + n]); a += n
    for a, b in zip(starts, ends):
        if b - a < 3: continue
        literal(lit, a)
        while b - a > 1:
            n = min(128, b - a); out.append(257 - n); out.append(raw[a]); a += n
        lit = a
    literal(lit, len(row))
    return bytes(out)


def _rle(plane):
    """(row lengths, packed rows)"""
    seen, rows = {}, []
    for r in plane:
        k = r.tobytes()
        if k not in seen: seen[k] = _pack_row(r)
        rows.append(seen[k])
    return struct.pack('>%dH' % len(rows), *map(len, rows)), b''.join(rows)


def _name(name):
    p = name.encode('ascii', 'replace')[:255]
    p = bytes([len(p)]) + p
    u = struct.pack('>I', len(name)) + name.encode('utf-16-be')
    u += b'\0' * (-len(u) % 4)
    return p + b'\0' * (-len(p) % 4) + b'8BIMluni' + struct.pack('>I', len(u)) + u


def write(path, layers):
    H, W = layers[0]['pixels'].shape[:2]
    recs, chans = b'', []
    merged = np.zeros((H, W, 4), np.float32)
    for i, l in enumerate(reversed(layers)):                 # stored bottom first
        px, op = l['pixels'], l.get('opacity', 1.0)
        if px.shape != (H, W, 4): raise ValueError('%s: every layer must have the size of the canvas' % l['name'])
        a = px[..., 3:4] / np.float32(255) * op
        oa = a + merged[..., 3:4] * (1 - a)
        merged[..., :3] = np.where(oa > 0, (px[..., :3] * a + merged[..., :3] * merged[..., 3:4] * (1 - a)) / np.maximum(oa, 1e-6), 0)
        merged[..., 3:4] = oa
        info = b''
        for cid, k in ((-1, 3), (0, 0), (1, 1), (2, 2)):
            data = struct.pack('>H', 1) + b''.join(_rle(px[..., k]))
            info += struct.pack('>hI', cid, len(data)); chans.append(data)
        extra = struct.pack('>II', 0, 0) + _name(l['name']) + b'8BIMlyid' + struct.pack('>II', 4, i + 1)
        recs += struct.pack('>iiiiH', 0, 0, H, W, 4) + info + b'8BIMnorm' + bytes([int(op * 255 + 0.5), 0, 0, 0]) + struct.pack('>I', len(extra)) + extra
    body = struct.pack('>h', -len(layers)) + recs + b''.join(chans)
    body += b'\0' * (-len(body) % 4)
    merged[..., 3] *= 255
    flat = (merged + 0.5).clip(0, 255).astype(np.uint8)
    packed = [_rle(flat[..., k]) for k in range(4)]
    with open(path + '.tmp', 'wb') as f:
        f.write(b'8BPS' + struct.pack('>H6xHIIHH', 1, 4, H, W, 8, 3) + struct.pack('>II', 0, 0))
        f.write(struct.pack('>II', len(body) + 8, len(body)) + body + struct.pack('>I', 0))
        f.write(struct.pack('>H', 1) + b''.join(p[0] for p in packed) + b''.join(p[1] for p in packed))
    os.replace(path + '.tmp', path)

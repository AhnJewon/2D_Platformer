"""One painted art file, whichever program made it: <name>.xcf (GIMP) or <name>.psd (openCanvas, Photoshop, Krita...).

find(folder, name) -> path or None
    When both exist, the one saved last is used. "Saved last" is not read from the file times alone, because a fresh git
    clone gives every file a new time: <folder>/saved_last.json (committed) keeps which file was used and what both held.
    The file whose content changed since then wins (both changed: the newer one; first time a PSD appears: the PSD).
composite(path, cutout=True) -> RGBA uint8 array: the visible layers except REF*
    cutout: a PSD that covers the whole canvas is an error (ValueError). It nearly always means the paper/background
    layer was left visible, and it would go into the game as a solid rectangle.
"""
import hashlib, json, os
import psd_read, xcf_read

EXTS = ('.xcf', '.psd')
RECORD = 'saved_last.json'


def is_ref(name): return name.strip().upper().startswith('REF')


def _hash(path):
    with open(path, 'rb') as f: return hashlib.sha1(f.read()).hexdigest()


def find(folder, name):
    files = {e: os.path.join(folder, name + e) for e in EXTS}
    have = [e for e in EXTS if os.path.exists(files[e])]
    if len(have) < 2: return files[have[0]] if have else None
    rec = os.path.join(folder, RECORD)
    doc = {}
    if os.path.exists(rec):
        with open(rec, encoding='utf-8') as f: doc = json.load(f)
    old, now = doc.get(name), {e: _hash(files[e]) for e in EXTS}
    if old is None: use = '.psd'
    else:
        changed = [e for e in EXTS if now[e] != old.get(e)]
        use = max(changed, key=lambda e: os.path.getmtime(files[e])) if changed else old['use']
    new = dict(use=use, **now)
    if new != old:
        doc[name] = new
        with open(rec, 'w', encoding='utf-8') as f: json.dump(doc, f, indent=1, sort_keys=True)
        print('%s: using %s (saved last); the other file is ignored until you save it' % (name, name + use))
    return files[use]


def composite(path, cutout=True):
    if not path.lower().endswith('.psd'): return xcf_read.composite(path, skip=is_ref)
    px = psd_read.composite(path, skip=is_ref)
    if cutout and (px[..., 3] == 255).all():
        raise ValueError('%s fills the whole canvas: hide the paper/background layer (or name it REF) and save again' % os.path.basename(path))
    return px

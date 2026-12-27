"""Split a character's art into rig parts from a GIMP or PSD masking file, for a NEW character's rig.

  CHARACTER=Android uv run --no-project --with numpy --with pillow --with scipy python Tools/masks_to_parts.py \
      ArtSource/Characters/Android/Source/sources/source_transparent.xcf --order front_arm_lower,front_elbow,...

The file (.xcf, or .psd from openCanvas etc.) holds the untouched art layer (the one named --source, default
source_transparent.png) and one painted mask layer per part (any colour, any opacity; the layer name is the part name).
Only the file named on the command line is read. Not parts, left out with a note: empty layers, layers named REF*, and a
layer that fills the whole canvas (a paper layer). Writes ArtSource/Characters/<Name>/Rig/:
  layers/ (L00.png... full-canvas part PNGs + layers.json), layer_order.json (--order, top first), layer_bounds.json,
  parts_source.json (Rig/Parts as the source). Without --order the file's layer stack is the draw order. Existing files are not overwritten unless --force.

How the pixels are split (the art is never repainted: every part pixel is an art pixel)
 - Each mask is cleaned: pixels outside the art are dropped, 1-2 px brush strays are removed by an opening, and
   islands smaller than 3% of the mask's biggest island (or 30 px) are dropped.
 - Every art pixel goes to the part whose mask is strongest there; art pixels no mask covers go to the nearest part
   (an unpainted area more than a few px thick goes whole to one part, and is reported).
 - Each part also keeps a margin of up to --pad px of its own mask beyond that border, so joints do not open a gap
   when the parts rotate. The margin pixels are the same art pixels, so the rest pose is unchanged.
"""
import argparse, json, os, sys
import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'Tools'))
import project_paths as P
import art_file, psd_read, xcf_read


def clean(m, art):
    m = m & art
    m = ndimage.binary_opening(m, iterations=1) | (m & ndimage.binary_erosion(m, iterations=1))
    lab, n = ndimage.label(m)
    if n == 0: return m
    sizes = ndimage.sum(m, lab, range(1, n + 1))
    keep = np.zeros(n + 1, bool)
    keep[1:] = sizes >= max(30, 0.03 * sizes.max())
    return keep[lab]


def read_layers(path):
    """(W, H, layers) of an .xcf or .psd, groups flattened; the layers as xcf_read gives them"""
    if not path.lower().endswith('.psd'): return xcf_read.read_layers(path)
    W, H, root = psd_read.read(path)
    out = []
    def walk(nodes):
        for l in nodes:
            if l['children'] is not None: walk(l['children']); continue
            out.append(dict(name=l['name'], group=False, offset=l['offset'],
                            pixels=l['pixels'] if l['pixels'] is not None else np.zeros((0, 0, 4), np.uint8)))
    walk(root)
    return W, H, out


def main(argv=None):
    ap = argparse.ArgumentParser()
    ap.add_argument('xcf')
    ap.add_argument('--source', default='source_transparent.png')
    ap.add_argument('--order', help='part names, top (front) first, comma separated; without it: the layer stack of the file')
    ap.add_argument('--pad', type=int, default=4)
    ap.add_argument('--force', action='store_true')
    a = ap.parse_args(argv)

    rig = P.rig_dir()
    out = os.path.join(rig, 'layers')
    if os.path.exists(os.path.join(out, 'layers.json')) and not a.force:
        raise SystemExit('%s already exists (use --force to rebuild; this loses nothing in Unity until the PSB is rebuilt)' % P.rel(out))
    W, H, L = read_layers(os.path.join(ROOT, a.xcf))
    by = {l['name']: l for l in L}
    if a.source not in by: raise SystemExit('no art layer named %s' % a.source)

    def full(l):
        img = np.zeros((H, W, 4), np.uint8)
        ox, oy = l['offset']; p = l['pixels']; h, w = p.shape[:2]
        x0, y0, x1, y1 = max(ox, 0), max(oy, 0), min(ox + w, W), min(oy + h, H)
        img[y0:y1, x0:x1] = p[y0 - oy:y1 - oy, x0 - ox:x1 - ox]
        return img

    art = full(by[a.source])
    # near-invisible background residue (alpha <= 8, not touching the figure) is dropped, not split into parts
    strong = art[..., 3] > 8
    residue = (art[..., 3] > 0) & ~strong & ~ndimage.binary_dilation(strong, iterations=3)
    art[residue] = 0
    art_a = art[..., 3] > 0
    order = [s.strip() for s in (a.order or '').split(',') if s.strip()]
    names, skipped = [], []
    for l in L:
        if l['name'] == a.source or l['pixels'] is None or l['group']: continue
        al = full(l)[..., 3]
        why = 'REF' if art_file.is_ref(l['name']) else 'empty' if not al.any() else 'fills the canvas' if (al == 255).all() else None
        if why: skipped.append(l['name']); print('not a part (%s): %s' % (why, l['name']))
        else: names.append(l['name'])
    twice = sorted({n for n in names if names.count(n) > 1})
    if twice: raise SystemExit('more than one layer is named: %s' % twice)
    order = [n for n in order if n not in skipped] if order else list(names)
    if set(order) != set(names):
        raise SystemExit('--order does not match the mask layers\n  missing from --order: %s\n  not in the file: %s'
                         % (sorted(set(names) - set(order)), sorted(set(order) - set(names))))

    strength = np.zeros((len(order), H, W), np.float32)
    raw = {}
    for i, n in enumerate(order):
        al = full(by[n])[..., 3]
        raw[n] = (al > 0) & art_a
        m = clean(al > 0, art_a)
        # ties go to the part listed first (front-most), by a tiny bias
        strength[i] = np.where(m, al.astype(np.float32) + (len(order) - i) * 1e-3, 0)
    label = np.argmax(strength, 0)
    covered = strength.max(0) > 0
    # art pixels no mask covers: nearest covered pixel's part
    _, (iy, ix) = ndimage.distance_transform_edt(~covered, return_indices=True)
    label = np.where(covered, label, label[iy, ix])
    gaps = art_a & ~covered
    uncovered = int(gaps.sum())
    # a gap thicker than a brush slip is one drawn thing: it goes whole to the part nearest to most of it, not in slices
    lab, n = ndimage.label(gaps, np.ones((3, 3)))
    thick = np.unique(lab[ndimage.binary_erosion(gaps, iterations=2)])
    for k in thick[thick > 0]:
        m = lab == k
        label[m] = np.bincount(label[m]).argmax()
        ys, xs = np.nonzero(m)
        print('unpainted area of %d px at x %d-%d, y %d-%d: given to %s' % (m.sum(), xs.min(), xs.max(), ys.min(), ys.max(), order[label[m][0]]))

    os.makedirs(out, exist_ok=True)
    layers, bounds = [], {}
    for i, n in enumerate(order):
        own = (label == i) & art_a
        near = ndimage.binary_dilation(own, iterations=a.pad)
        m = own | (near & raw[n])
        img = art.copy(); img[..., 3] = np.where(m, art[..., 3], 0)
        fn = 'L%02d.png' % i
        im = Image.fromarray(img, 'RGBA'); im.save(os.path.join(out, fn))
        bb = list(im.getbbox()) if im.getbbox() else None
        layers.append(dict(index=i, name=n + '.png', visible=True, group=False, file=fn, bbox=bb))
        bounds[n] = bb
        print('%-18s %6d px  bbox %s' % (n, int(m.sum()), bb))
    json.dump(dict(canvas=[W, H], layers=layers), open(os.path.join(out, 'layers.json'), 'w', encoding='utf-8'), indent=1)
    json.dump({'_note': 'Top-to-bottom draw order (front first). Names without .png.', 'order': order},
              open(os.path.join(rig, 'layer_order.json'), 'w', encoding='utf-8'), indent=1)
    json.dump({'_note': 'Locked layer rects [x0, y0, x1, y1] in canvas pixels (y down); update_parts.py grows them.',
               'bounds': bounds}, open(os.path.join(rig, 'layer_bounds.json'), 'w', encoding='utf-8'), indent=1)
    src = os.path.join(rig, 'parts_source.json')
    if not os.path.exists(src):
        json.dump({'_note': 'Inputs for Tools/update_parts.py, relative to the project root.', 'source': 'parts',
                   'parts': P.rel(os.path.join(rig, 'Parts')), 'pngs': P.rel(out)},
                  open(src, 'w', encoding='utf-8'), indent=1)

    # every art pixel must be in some part, at its full art alpha (parts only ever copy art pixels)
    got = np.zeros((H, W), np.uint8)
    for l in layers:
        got = np.maximum(got, np.asarray(Image.open(os.path.join(out, l['file'])))[..., 3])
    print('background residue dropped: %d px; art pixels no mask covered (given to the nearest part): %d'
          % (int(residue.sum()), uncovered))
    print('art pixels missing from every part: %d' % int((got != art[..., 3]).sum()))


if __name__ == '__main__':
    main()

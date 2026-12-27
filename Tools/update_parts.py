"""Re-import repainted character parts into Assets/Characters/Officer/Player.psb WITHOUT touching the rig.

  uv run --no-project --with numpy --with pillow python Tools/update_parts.py            # use ArtSource/Characters/Officer/Rig/parts_source.json
  ... update_parts.py --source parts                                                      # ArtSource/Characters/Officer/Rig/Parts/<part>.xcf|.psd|.png (default)
  ... update_parts.py --source xcf  --xcf  ArtSource/Characters/Officer/Source/parts_canvas/UNASSIGNED_review_needed.xcf
  ... update_parts.py --source pngs --pngs ArtSource/Characters/Officer/Source/parts_canvas          # <part>.png, full 832x1216 canvas
Run it from the project folder. Another character: set CHARACTER=<Name> (paths below are the Officer's). Relative paths are resolved against the project root.
  ... update_parts.py --dry-run                                                           # report only, change nothing

What it does
 1. Reads the parts: one file per part in ArtSource/Characters/Officer/Rig/Parts (<part>.xcf or .psd: visible layers except REF*, or <part>.png),
    or the master XCF's layers, or one full-canvas PNG per part. For continuous sync use Tools/watch_parts.py.
 2. Draw order: ArtSource/Characters/Officer/Rig/layer_order.json (top = front). Editing only the order also rebuilds the PSB;
    Unity then re-sorts the sprites and keeps the rig.
    Checks the part names match ArtSource/Characters/Officer/Rig/layer_order.json (a new/renamed/removed part needs a rig change: it stops).
 3. Backs up Player.psb and Player.psb.meta (the meta holds your bones/mesh/weights) to ArtSource/backups/<time>/.
 4. Writes the new layer PNGs to ArtSource/Characters/Officer/Rig/layers and rebuilds Player.psb with the SAME layer names, order and
    locked rects (ArtSource/Characters/Officer/Rig/layer_bounds.json), then asks the open Unity Editor to reimport it.
Unity matches layers by name, so each sprite keeps its bones, mesh and weights.
If a part was painted OUTSIDE its locked rect, the rect grows: the script enlarges that sprite and shifts its existing
mesh/bones so your skinning stays in place, then rebuilds that sprite's mesh over the new pixels with weights copied
from the nearest old vertex (PlayerRigBuilder.RefitGrownParts / RemeshPart). A hand-made mesh topology is replaced.
"""
import argparse, datetime, json, os, shutil, subprocess, sys, tempfile
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'Tools'))
import project_paths as P
import art_file
ART = P.rig_dir()            # ArtSource/Characters/<Name>/Rig
PSB = P.psb()
TOOLS = os.path.join(ROOT, 'Tools')
REIMPORT_CS = 'Tools/reimport_player.cs'  # relative to the project root


def load(p): return json.load(open(p, encoding='utf-8'))
def stem(n): return os.path.splitext(n)[0]


CACHE = os.path.join(P.ART, '.parts_cache', P.CHARACTER)  # decoded part XCFs/PSDs, keyed by file mtime/size (not committed)


def part_image(folder, n):
    """<n>.xcf or <n>.psd (visible layers except REF*, composited) or <n>.png from folder, as a PIL RGBA image."""
    x, p = art_file.find(folder, n), os.path.join(folder, n + '.png')
    if x:
        st = os.stat(x)
        key = '%s%d_%d' % ('psd_' if x.endswith('.psd') else '', st.st_mtime_ns, st.st_size)
        cached = os.path.join(CACHE, n + '.' + key + '.png')
        if os.path.exists(cached): return Image.open(cached).convert('RGBA')
        try: im = Image.fromarray(art_file.composite(x), 'RGBA')
        except ValueError as e: raise SystemExit(str(e))
        os.makedirs(CACHE, exist_ok=True)
        for old in os.listdir(CACHE):
            if old.startswith(n + '.'): os.remove(os.path.join(CACHE, old))
        im.save(cached)
        return im
    if os.path.exists(p): return Image.open(p).convert('RGBA')
    raise SystemExit('missing part file: %s(.xcf|.psd|.png)' % os.path.join(folder, n))


def read_parts(folder, names, out):
    layers, canvas = [], None
    for i, n in enumerate(names):
        im = part_image(folder, n)
        if canvas is None: canvas = list(im.size)
        if list(im.size) != canvas: raise SystemExit('%s is %s, expected the full canvas %s' % (n, im.size, canvas))
        fn = 'L%02d.png' % i
        im.save(os.path.join(out, fn))
        layers.append(dict(index=i, name=n + '.png', visible=True, group=False, file=fn, bbox=list(im.getbbox()) if im.getbbox() else None))
    json.dump(dict(canvas=canvas, layers=layers), open(os.path.join(out, 'layers.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)


def parts_of(layers_dir):
    m = load(os.path.join(layers_dir, 'layers.json'))
    return {stem(l['name']): l for l in m['layers'] if l.get('file') and l['visible'] and l.get('bbox')}


def order_xcf(cfg):
    x = cfg.get('order_xcf')
    return os.path.join(ROOT, x) if x else None


def sync_order_from_xcf(cfg):
    """parts_source.json "order_xcf": a GIMP file whose layer stack (top = front) sets the draw order. It wins when it was
    saved after layer_order.json (so the Unity menu or a hand edit of the JSON still work until the XCF is saved again)."""
    x = order_xcf(cfg)
    if not x or not os.path.exists(x): return
    of = os.path.join(ART, 'layer_order.json')
    if os.path.exists(of) and os.path.getmtime(x) <= os.path.getmtime(of): return
    sys.path.insert(0, TOOLS)
    import xcf_read
    doc = load(of)
    names = [n[:-4] if n.lower().endswith('.png') else n for n in xcf_read.layer_order(x)]
    if sorted(names) != sorted(doc['order']):
        print('order XCF %s ignored: its layers differ from layer_order.json\n  only in the XCF: %s\n  missing from the XCF: %s'
              % (P.rel(x), sorted(set(names) - set(doc['order'])), sorted(set(doc['order']) - set(names))))
        return
    if names != doc['order']:
        doc['order'] = names
        json.dump(doc, open(of, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
        print('draw order taken from', P.rel(x))
    else:
        os.utime(of)  # same order: mark the XCF as read


def main(argv=None):
    ap = argparse.ArgumentParser()
    ap.add_argument('--source', choices=['parts', 'xcf', 'pngs'])
    ap.add_argument('--parts'); ap.add_argument('--xcf'); ap.add_argument('--pngs')
    ap.add_argument('--dry-run', action='store_true')
    ap.add_argument('--no-unity', action='store_true', help='do not ask the Editor to reimport')
    a = ap.parse_args(argv)

    cfg_path = os.path.join(ART, 'parts_source.json')
    cfg = load(cfg_path) if os.path.exists(cfg_path) else {}
    source = a.source or cfg.get('source', 'xcf')
    sync_order_from_xcf(cfg)
    order = load(os.path.join(ART, 'layer_order.json'))['order']

    staging = tempfile.mkdtemp(prefix='parts_', dir=ART)
    try:
        if source == 'xcf':
            xcf = a.xcf or cfg.get('xcf')
            xcf = xcf and os.path.join(ROOT, xcf)
            if not xcf or not os.path.exists(xcf): raise SystemExit('XCF not found: %s' % xcf)
            subprocess.run([sys.executable, '-I', os.path.join(TOOLS, 'xcf_extract.py'), xcf, staging], check=True, stdout=subprocess.DEVNULL)
        else:
            folder = (a.parts or cfg.get('parts')) if source == 'parts' else (a.pngs or cfg.get('pngs'))
            folder = folder and os.path.join(ROOT, folder)
            if not folder or not os.path.isdir(folder): raise SystemExit('parts folder not found: %s' % folder)
            read_parts(folder, order, staging)

        new, old = parts_of(staging), parts_of(os.path.join(ART, 'layers'))
        if set(new) != set(order):
            raise SystemExit('Part names differ from %s\n  new parts: %s\n  missing parts: %s\n'
                             'Adding/renaming/removing a part needs a rig change (bone_layout.json + layer_order.json).'
                             % (P.rel(os.path.join(ART, 'layer_order.json')), sorted(set(new) - set(order)), sorted(set(order) - set(new))))

        bounds_doc = load(os.path.join(ART, 'layer_bounds.json'))
        bounds = bounds_doc['bounds']
        changed, grown, added = [], [], []
        for n in order:
            nb = new[n]['bbox']
            if n not in old:  # a part that was just added to layer_order.json
                added.append(n); changed.append((n, -1)); bounds[n] = list(nb)
                continue
            A = np.asarray(Image.open(os.path.join(staging, new[n]['file'])).convert('RGBA'), np.int16)
            B = np.asarray(Image.open(os.path.join(ART, 'layers', old[n]['file'])).convert('RGBA'), np.int16)
            diff = int(((np.abs(A - B).max(2) > 2) & ((A[..., 3] > 0) | (B[..., 3] > 0))).sum())
            if diff: changed.append((n, diff))
            lb = bounds[n]
            if nb[0] < lb[0] or nb[1] < lb[1] or nb[2] > lb[2] or nb[3] > lb[3]:
                bounds[n] = [min(nb[0], lb[0]), min(nb[1], lb[1]), max(nb[2], lb[2]), max(nb[3], lb[3])]
                grown.append((n, lb, bounds[n]))
            elif ((A[..., 3] > 8) & (B[..., 3] <= 8)).any():
                # painted where the part was empty (e.g. filling a hidden area): the rect is unchanged but the old mesh
                # does not cover the new pixels, which would not show. Refit with no growth = rebuild the mesh.
                grown.append((n, lb, lb))

        # draw order: layers.json lists the layers in the order the PSB was last built with
        old_order = [stem(l['name']) for l in load(os.path.join(ART, 'layers', 'layers.json'))['layers'] if l.get('file')]
        reordered = old_order != order
        print('source:', source)
        print('changed parts:', ', '.join(('%s (NEW)' % c[0]) if c[1] < 0 else ('%s (%d px)' % c) for c in changed) if changed else 'none')
        removed = sorted(set(old) - set(order))
        if removed: print('removed parts:', ', '.join(removed))
        if reordered: print('draw order changed (layer_order.json): front to back', ' > '.join(order))
        for n, lb, nb in grown:
            if nb == lb: print('NEW AREA    %s : painted outside its old outline, its mesh is rebuilt (weights from the nearest old vertex)' % n)
            else: print('RECT GROWN  %s %s -> %s : its mesh is rebuilt over the new area (weights from the nearest old vertex)' % (n, lb, nb))
        if not changed and not removed and not reordered:
            print('Nothing to update.'); return
        if a.dry_run:
            print('dry run: nothing written'); return

        stamp = datetime.datetime.now().strftime('%Y%m%d-%H%M%S')
        bdir = os.path.join(P.BACKUPS, P.CHARACTER, stamp)
        os.makedirs(bdir, exist_ok=True)
        for f in (PSB, PSB + '.meta'): shutil.copy2(f, bdir)
        print('backup:', os.path.relpath(bdir, ROOT))
        keep = 20  # the watcher syncs on every save, so only the newest backups are kept
        for old in sorted(os.listdir(os.path.join(P.BACKUPS, P.CHARACTER)))[:-keep]:
            shutil.rmtree(os.path.join(P.BACKUPS, P.CHARACTER, old), ignore_errors=True)

        shutil.rmtree(os.path.join(ART, 'layers'))
        shutil.copytree(staging, os.path.join(ART, 'layers'))
        if grown or added: json.dump(bounds_doc, open(os.path.join(ART, 'layer_bounds.json'), 'w', encoding='utf-8'), indent=1)

        subprocess.run([sys.executable, '-I', os.path.join(TOOLS, 'build_psb.py'), os.path.join(ART, 'layers'), PSB,
                        '--order', os.path.join(ART, 'layer_order.json'), '--bounds', os.path.join(ART, 'layer_bounds.json')], check=True)

        refit = os.path.join(ART, 'pending_refit.json')
        if grown:
            parts = [dict(name=n, growLeft=lb[0] - nb[0], growBottom=nb[3] - lb[3], width=nb[2] - nb[0], height=nb[3] - nb[1])
                     for n, lb, nb in grown]
            if os.path.exists(refit):  # an earlier save Unity has not fitted yet: add its growth
                old = {p['name']: p for p in load(refit)['parts']}
                for p in parts:
                    q = old.pop(p['name'], None)
                    if q: p['growLeft'] += q['growLeft']; p['growBottom'] += q['growBottom']
                parts += old.values()
            json.dump(dict(parts=parts), open(refit + '.tmp', 'w', encoding='utf-8'), indent=1)
            os.replace(refit + '.tmp', refit)  # the Editor may be looking for it
        if added:  # new sprites have no skinning yet: bind them to the bones listed in bone_layout.json
            layout = load(os.path.join(ART, 'bone_layout.json'))['parts']
            missing = [n for n in added if n not in layout]
            if missing: raise SystemExit('add %s to "parts" in %s first' % (missing, P.rel(os.path.join(ART, 'bone_layout.json'))))
            json.dump(dict(parts=[dict(name=n, bones=layout[n]) for n in added]),
                      open(os.path.join(ART, 'pending_skin.json'), 'w', encoding='utf-8'), indent=1)

        if a.no_unity:
            print('Unity: skipped (--no-unity)')
        else:
            unity = shutil.which('unity')
            # the script names the Officer's PSB and rig folder; point it at this character's
            cs = open(os.path.join(ROOT, REIMPORT_CS), encoding='utf-8').read()
            cs = cs.replace('Assets/Characters/Officer/Player.psb', P.psb_rel()).replace('"Characters", "Officer"', '"Characters", "%s"' % P.CHARACTER)
            cs_file = os.path.join(staging, 'reimport.cs')
            open(cs_file, 'w', encoding='utf-8').write(cs)
            r = subprocess.run([unity, 'command', 'script', 'eval', '--project-path', ROOT, '--timeout', '300',
                                '--caller', 'plugin', '--skill', 'unity-cli', '--file', cs_file],
                               capture_output=True, text=True, encoding='utf-8', errors='replace') if unity else None
            if r is not None and 'reimported' in r.stdout:
                print('Unity:', r.stdout.strip().strip('"').replace('\\n', '\n'))
            else:
                print('Unity: Editor not reachable. Unity reimports the PSB when it next opens/gets focus.')
        if os.path.exists(refit) or os.path.exists(os.path.join(ART, 'pending_skin.json')):
            print('PENDING: grown/new parts are not fitted yet. The open Unity Editor does it within a few seconds (Tools > Art Sync), or run:\n'
                  '  unity command script eval --project-path "%s" --file Tools/reimport_player.cs' % ROOT)
    finally:
        shutil.rmtree(staging, ignore_errors=True)


if __name__ == '__main__':
    main()

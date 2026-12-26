"""Palette swap: a recoloured copy of a rigged character that shares its rig (bones, meshes, weights).

  uv run --no-project --with numpy --with pillow --with scipy python Tools/make_palette_swap.py AndroidElite

Each swap is listed in SWAPS below: the base character and the recipe. The script
  1. recolours the base's PSB layers (ArtSource/Characters/<Base>/Rig/layers) into ArtSource/Characters/<Swap>/Rig/layers,
  2. builds Assets/Characters/<Swap>/<Swap>.psb from them with the base's layer order and bounds,
  3. copies the base's PSB import settings (<Base>.psb.meta: skeleton, sprite meshes, weights) under the swap's own guid,
  4. the first time only, copies the base's prefab as <Swap>.prefab, pointed at the swap's PSB
     (later runs leave the prefab alone: its animations and AI are set up separately; --prefab makes it again).
Run it again after repainting the base (or after changing the recipe): the swap follows the base's art and rig.
(The Art Sync watcher of the base character does this by itself, see Tools/watch_parts.py.)

Hand fixes: the swap's layers are rewritten on every run, so paint fixes in a touch-up file instead:
  python Tools/make_palette_swap.py AndroidElite --touchup front_arm_lower
makes ArtSource/Characters/<Swap>/Rig/Touchup/<part>.xcf: an empty "paint" layer over the recoloured part (REF layer).
Whatever is painted there is laid over the recoloured part on every run, only where the part is (its outline stays).
The recolour itself: neutral colours (white shell, hair, eye whites, grey joints) are remapped to a new value range;
saturated colours (red blades, irises) are kept; on the `keep_glints` layers the white glints on the red blades are kept too.
"""
import json, os, re, shutil, subprocess, sys, uuid
import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TOOLS = os.path.join(ROOT, 'Tools')
sys.path.insert(0, TOOLS)
import project_paths as P
import art_file

SWAPS = {
    # elite Android: charcoal-black body, the red blades and eyes unchanged
    'AndroidElite': dict(base='Android', recipe='charcoal', keep_glints=['front_arm_lower', 'rear_arm_lower']),
}


def charcoal(rgba, keep_glints):
    a = rgba.astype(np.float32) / 255.
    rgb = a[..., :3]
    mx, mn = rgb.max(-1), rgb.min(-1)
    sat = np.where(mx > 1e-4, (mx - mn) / np.maximum(mx, 1e-4), 0)
    L = rgb @ np.array([0.299, 0.587, 0.114])
    w = np.clip(1 - (sat - 0.18) / 0.17, 0, 1)          # 1 = neutral (recolour), 0 = saturated (keep)
    if keep_glints:
        # the glints on the blade are a pinkish white (red > blue); the fingers touching the blade are a neutral white
        # and get recoloured like the rest of the hand
        red = (sat > 0.45) & (rgb[..., 0] > 0.45) & (a[..., 3] > 0.3)
        glint = ndimage.binary_dilation(red, iterations=7) & (L > 0.5) & (rgb[..., 0] - rgb[..., 2] > 0.1) & (sat > 0.1)
        w = np.where(glint, 0, w)
    # value curve: the light shell 0.55..1 -> charcoal 0.09..0.29 (+ glossy tops up to ~0.5); darks 0..0.55 -> 0.015..0.09
    hi = np.clip((L - 0.55) / 0.45, 0, 1)
    newL = np.where(L >= 0.55, 0.09 + 0.20 * hi ** 1.2 + 0.20 * np.clip((L - 0.9) / 0.1, 0, 1), 0.015 + 0.075 * (L / 0.55))
    g = np.clip(newL[..., None] * np.array([0.96, 0.98, 1.05]), 0, 1)   # a slightly cool charcoal
    a[..., :3] = rgb * (1 - w[..., None]) + g * w[..., None]
    return (a * 255 + 0.5).astype(np.uint8)


RECIPES = {'charcoal': charcoal}


def touchup_dir(name): return os.path.join(P.rig_dir(name), 'Touchup')


def touchup(name, stem, im):
    """lay Touchup/<part>.xcf (or .psd, .png) over the recoloured part, inside the part's own alpha"""
    for f in (art_file.find(touchup_dir(name), stem), os.path.join(touchup_dir(name), stem + '.png')):
        if not f or not os.path.exists(f): continue
        if f.endswith('.png'): paint = np.asarray(Image.open(f).convert('RGBA'))
        else:
            try: paint = art_file.composite(f)
            except ValueError as e: raise SystemExit(str(e))
        if paint.shape[:2] != im.shape[:2]: raise SystemExit('%s is not the canvas size %s' % (P.rel(f), im.shape[1::-1]))
        pa = paint[..., 3:4].astype(np.float32) / 255.
        out = im.copy()
        out[..., :3] = (im[..., :3] * (1 - pa) + paint[..., :3] * pa + 0.5).astype(np.uint8)
        return out
    return im


def make_touchup(name, parts):
    import gimp_run, tempfile
    os.makedirs(touchup_dir(name), exist_ok=True)
    meta = json.load(open(os.path.join(P.rig_dir(name), 'layers', 'layers.json'), encoding='utf-8'))
    files = {os.path.splitext(l['name'])[0]: l['file'] for l in meta['layers'] if l.get('file')}
    tmp = tempfile.mkdtemp(prefix='touchup_')
    try:
        jobs = []
        for n in parts:
            if n not in files: raise SystemExit('no part %s (parts: %s)' % (n, ', '.join(sorted(files))))
            out = os.path.join(touchup_dir(name), n + '.xcf')
            if os.path.exists(out): print('exists:', P.rel(out)); continue
            jobs.append(dict(name=n, out=out, ref=os.path.join(P.rig_dir(name), 'layers', files[n]), w=meta['canvas'][0], h=meta['canvas'][1]))
        if not jobs: return
        json.dump(jobs, open(os.path.join(tmp, 'jobs.json'), 'w', encoding='utf-8'))
        os.environ['PARTS_TMP'] = tmp
        gimp_run.run('make_touchup_files')
        for j in jobs: print('made' if os.path.exists(j['out']) else 'FAILED', P.rel(j['out']), '- paint on the "paint" layer and save')
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


def reimport(name):
    """ask the open Unity Editor to reimport the swap's PSB (it would also do so when it next gets focus)"""
    unity = shutil.which('unity')
    if not unity: return
    rel = P.rel(os.path.join(P.assets_dir(name), name + '.psb'))
    r = subprocess.run([unity, 'command', 'script', 'eval', '--project-path', ROOT, '--timeout', '300', '--caller', 'plugin', '--skill', 'unity-cli',
                        'UnityEditor.AssetDatabase.Refresh(); UnityEditor.AssetDatabase.ImportAsset("%s", UnityEditor.ImportAssetOptions.ForceUpdate); return "reimported %s";' % (rel, rel)],
                       capture_output=True, text=True, encoding='utf-8', errors='replace')
    print('Unity:', r.stdout.strip().strip('"') if 'reimported' in (r.stdout or '') else 'Editor not reachable (it reimports when it next gets focus)')


def guid_of(meta):
    m = re.search(r'^guid: ([0-9a-f]{32})', open(meta, encoding='utf-8').read(), re.M)
    return m.group(1) if m else None


def main(argv):
    if '--touchup' in argv:
        i = argv.index('--touchup'); name = argv[0] if i > 0 else list(SWAPS)[0]
        make_touchup(name, argv[i + 1:]); return
    names = [a for a in argv if not a.startswith('--')] or list(SWAPS)
    for name in names:
        cfg = SWAPS[name]; base = cfg['base']
        src = os.path.join(P.rig_dir(base), 'layers')
        dst_rig = P.rig_dir(name); dst = os.path.join(dst_rig, 'layers')
        os.makedirs(dst, exist_ok=True)
        meta = json.load(open(os.path.join(src, 'layers.json'), encoding='utf-8'))
        fn = RECIPES[cfg['recipe']]
        for l in meta['layers']:
            if not l.get('file'): continue
            stem = os.path.splitext(l['name'])[0]
            im = np.asarray(Image.open(os.path.join(src, l['file'])).convert('RGBA'))
            im = touchup(name, stem, fn(im, stem in cfg.get('keep_glints', [])))
            Image.fromarray(im, 'RGBA').save(os.path.join(dst, l['file']))
        shutil.copy2(os.path.join(src, 'layers.json'), dst)
        for f in ('layer_order.json', 'layer_bounds.json'):
            shutil.copy2(os.path.join(P.rig_dir(base), f), dst_rig)
        json.dump(dict(_note='Made by Tools/make_palette_swap.py from %s: repaint the base, then run the script again.' % base,
                       base=base, recipe=cfg['recipe']), open(os.path.join(dst_rig, 'palette_swap.json'), 'w', encoding='utf-8'), indent=1)

        out_dir = P.assets_dir(name); os.makedirs(out_dir, exist_ok=True)
        psb = os.path.join(out_dir, name + '.psb')
        subprocess.run([sys.executable, '-I', os.path.join(TOOLS, 'build_psb.py'), dst, psb,
                        '--order', os.path.join(dst_rig, 'layer_order.json'), '--bounds', os.path.join(dst_rig, 'layer_bounds.json')], check=True)
        # the base's import settings (skeleton, meshes, weights; same sprite ids), under the swap's own guid
        base_meta = P.psb(base) + '.meta'
        guid = guid_of(psb + '.meta') if os.path.exists(psb + '.meta') else uuid.uuid4().hex
        text = re.sub(r'^guid: [0-9a-f]{32}', 'guid: ' + guid, open(base_meta, encoding='utf-8').read(), count=1, flags=re.M)
        open(psb + '.meta', 'w', encoding='utf-8', newline='\n').write(text)
        print('wrote', P.rel(psb), '(rig from', P.rel(P.psb(base)) + ')')
        if '--no-unity' not in argv: reimport(name)

        prefab = os.path.join(out_dir, name + '.prefab')
        if not os.path.exists(prefab) or '--prefab' in argv:
            base_guid = guid_of(base_meta)
            p = open(os.path.join(ROOT, P.prefab_rel(base)), encoding='utf-8').read().replace(base_guid, guid)
            open(prefab, 'w', encoding='utf-8', newline='\n').write(p)
            if os.path.exists(prefab + '.meta'):
                pass
            else:
                open(prefab + '.meta', 'w', encoding='utf-8', newline='\n').write(
                    'fileFormatVersion: 2\nguid: %s\nPrefabImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' % uuid.uuid4().hex)
            print('wrote', P.rel(prefab), '(a copy of the base prefab; set up its own animations later)')


if __name__ == '__main__':
    main(sys.argv[1:])

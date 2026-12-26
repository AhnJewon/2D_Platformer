"""Watch ArtSource/Characters/<CHARACTER>/Rig/Parts (default Officer) and every Sprites/ set, and push every saved part into Unity automatically (keeps the rig).

Usually started from Unity: Tools > Art Sync (Assets/Editor/ArtSyncWindow.cs) picks what to watch and can start with
the Editor. By hand:
  uv run --no-project --with numpy --with pillow --with scipy python Tools/watch_parts.py --character Officer   (Ctrl+C to stop)

Save a part in GIMP (Ctrl+S on ArtSource/Characters/Officer/Rig/Parts/<part>.xcf, or overwrite <part>.png) and, about a second later,
Tools/update_parts.py runs: Player.psb is rebuilt and the open Unity Editor reimports it.
A <part>.psd saved there by another program (openCanvas...) works the same; if both exist, the one saved last is used
(Tools/art_file.py). This also goes for the sprite, eye swap and touch-up files below.
Layers named REF... inside a part file are ignored, so keep the reference layer visible while painting.
Also watches ArtSource/Characters/Officer/Sprites (hand poses, sabre, slash, dummy; made by Tools/make_sprite_files.py): a saved sprite
XCF runs Tools/update_sprites.py for that sprite only.
The hand-made eye swap in the Officer's Rig/Parts (18_eye_main_without_pupil.xcf, 18_constricted_pupil.xcf) is not a rig
part: saving it runs Tools/update_eye_swap.py instead.
Palette swaps of the watched character (Tools/make_palette_swap.py, e.g. AndroidElite of the Android) follow it: they are
rebuilt after each sync of the base, and when a touch-up file (ArtSource/Characters/<Swap>/Rig/Touchup/*.xcf) is saved.
"""
import os, sys, time, traceback

# Options (the Unity window Tools > Art Sync starts this for you; see Assets/Editor/ArtSyncWindow.cs):
#   --character <Name>   whose Rig/Parts to watch (default: the CHARACTER environment variable, else Officer)
#   --no-parts           do not watch a character's parts (sprites only)
#   --no-sprites         do not watch the Sprites/ sets
#   --sets a,b           only these sprite sets (paths relative to the project, e.g. ArtSource/Weapons/Sprites)
#   --log <file>         also write everything printed to this file (the Unity window shows it)
ARGS = sys.argv[1:]
def _opt(name):
    return ARGS[ARGS.index(name) + 1] if name in ARGS and ARGS.index(name) + 1 < len(ARGS) else None
if _opt('--character'): os.environ['CHARACTER'] = _opt('--character')   # before project_paths is imported

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'Tools'))


class _Tee:
    # print to the console and append to the log file
    def __init__(self, path, stream):
        self.f = open(path, 'a', encoding='utf-8', buffering=1); self.s = stream
    def write(self, x):
        try: self.s.write(x)
        except Exception: pass
        self.f.write(x)
    def flush(self):
        try: self.s.flush()
        except Exception: pass
        self.f.flush()


if _opt('--log'):
    os.makedirs(os.path.dirname(os.path.abspath(_opt('--log'))), exist_ok=True)
    sys.stdout = _Tee(_opt('--log'), sys.stdout); sys.stderr = _Tee(_opt('--log'), sys.stderr)

import art_file
import update_parts
import update_sprites
import update_eye_swap
import make_palette_swap

SETTLE = 1.0   # seconds a file must stay unchanged before syncing (GIMP writes in several steps)
POLL = 0.5


_missing = set()


def snapshot(folder):
    """files in folder; a folder that is gone (moved or renamed while watching) counts as empty, with one warning"""
    out = {}
    try:
        names = os.listdir(folder)
    except OSError:
        if folder not in _missing:
            _missing.add(folder)
            print('folder not found, skipping (restart the watcher if it moved):', os.path.relpath(folder, ROOT), flush=True)
        return out
    _missing.discard(folder)
    for f in names:
        if f.lower().endswith(art_file.EXTS + ('.png',)):
            try:
                st = os.stat(os.path.join(folder, f)); out[f] = (st.st_mtime_ns, st.st_size)
            except OSError:
                pass
    return out


def note_unknown(files, names, what):
    """a PSD saved under a name that is no part or sprite would be ignored without a word"""
    for f in sorted(files):
        n, ext = os.path.splitext(os.path.basename(f))
        if ext.lower() == '.psd' and n not in names:
            print('%s is ignored: no %s is called "%s" (use the same name as its .xcf)' % (os.path.basename(f), what, n), flush=True)


def main():
    parts_on = '--no-parts' not in ARGS
    cfg = update_parts.load(os.path.join(update_parts.ART, 'parts_source.json')) if parts_on else {}
    folder = os.path.join(ROOT, cfg.get('parts', update_parts.P.rel(os.path.join(update_parts.ART, 'Parts')))) if parts_on else None
    if parts_on:
        print('[%s] watching %s - save a part (XCF or PSD) to sync it to Unity' % (update_parts.P.CHARACTER, os.path.relpath(folder, ROOT)), flush=True)
    sets = [] if '--no-sprites' in ARGS else update_sprites.PP.sprite_sets()
    if _opt('--sets'):
        want = {os.path.normcase(os.path.join(ROOT, p.strip())) for p in _opt('--sets').split(',') if p.strip()}
        sets = [d for d in sets if os.path.normcase(d) in want]
    for d in sets: print('watching', os.path.relpath(d, ROOT), flush=True)
    def snap_sets(): return {os.path.join(d, f): v for d in sets for f, v in snapshot(d).items()}
    order_file = os.path.join(update_parts.ART, 'layer_order.json')
    ox = update_parts.order_xcf(cfg) if parts_on else None
    def order_stamp():
        out = {}
        if not parts_on: return out
        for key, f in (('layer_order.json', order_file), ('order XCF', ox)):
            try: st = os.stat(f); out[key] = (st.st_mtime_ns, st.st_size)
            except (OSError, TypeError): pass
        return out
    if ox: print('watching', os.path.relpath(ox, ROOT), '(draw order: GIMP layer stack)', flush=True)
    if parts_on: print('watching', os.path.relpath(order_file, ROOT), '(draw order)', flush=True)
    def snap_parts(): return {**(snapshot(folder) if parts_on else {}), **order_stamp()}
    swaps = [n for n, c in make_palette_swap.SWAPS.items() if c['base'] == update_parts.P.CHARACTER] if parts_on else []
    tdirs = [make_palette_swap.touchup_dir(n) for n in swaps]
    for n in swaps: print('palette swap %s follows; watching %s' % (n, os.path.relpath(make_palette_swap.touchup_dir(n), ROOT)), flush=True)
    # a Touchup folder may not exist yet: it is picked up as soon as the first touch-up file is made
    def snap_touch(): return {os.path.join(d, f): v for d in tdirs if os.path.isdir(d) for f, v in snapshot(d).items() if f.lower().endswith(art_file.EXTS)}
    def run_swaps():
        if not swaps: return
        try:
            make_palette_swap.main(swaps)
        except (Exception, SystemExit):
            traceback.print_exc()
        sys.stdout.flush()
    last = snap_parts()
    last_s = snap_sets()
    last_t = snap_touch()
    pending, pending_s, pending_t, changed_at = set(), set(), set(), 0.0
    while True:
        time.sleep(POLL)
        now = snap_parts()
        now_s = snap_sets()
        now_t = snap_touch()
        diff = {f for f in set(now) | set(last) if now.get(f) != last.get(f)}
        diff_s = {f for f in set(now_s) | set(last_s) if now_s.get(f) != last_s.get(f) and f.lower().endswith(art_file.EXTS)}
        diff_t = {f for f in set(now_t) | set(last_t) if now_t.get(f) != last_t.get(f)}
        last, last_s, last_t = now, now_s, now_t
        if diff or diff_s or diff_t:
            pending |= diff; pending_s |= diff_s; pending_t |= diff_t; changed_at = time.time()
            continue
        if pending_t and not pending and time.time() - changed_at >= SETTLE:
            print('\n[%s] touch-up changed: %s' % (time.strftime('%H:%M:%S'), ', '.join(sorted(os.path.basename(f) for f in pending_t))), flush=True)
            pending_t = set()
            run_swaps()
        if pending_s and time.time() - changed_at >= SETTLE:
            names = sorted(os.path.splitext(os.path.basename(f))[0] for f in pending_s)
            print('\n[%s] sprites changed: %s' % (time.strftime('%H:%M:%S'), ', '.join(names)), flush=True)
            note_unknown(pending_s, [n for d in sets for n in update_parts.load(os.path.join(d, 'sprites.json'))], 'sprite')
            pending_s = set()
            try:
                update_sprites.main(names)
            except Exception:
                traceback.print_exc()
            sys.stdout.flush()
        eye = {f for f in pending if f in update_eye_swap.WATCHED}
        if eye and time.time() - changed_at >= SETTLE:
            print('\n[%s] eye swap changed: %s' % (time.strftime('%H:%M:%S'), ', '.join(sorted(eye))), flush=True)
            pending -= eye
            try:
                update_eye_swap.main([])
            except Exception:
                traceback.print_exc()
            sys.stdout.flush()
        if pending and time.time() - changed_at >= SETTLE:
            print('\n[%s] changed: %s' % (time.strftime('%H:%M:%S'), ', '.join(sorted(pending))), flush=True)
            note_unknown(pending, update_parts.load(order_file)['order'], 'part')
            pending = set()
            ok = True
            try:
                update_parts.main(['--source', 'parts'])
            except SystemExit as e:
                if e.code not in (None, 0): print('update stopped:', e.code, flush=True); ok = False
            except Exception:
                traceback.print_exc(); ok = False
            sys.stdout.flush()
            if ok: pending_t = set(); run_swaps()   # the swaps follow the repainted base


if __name__ == '__main__':
    try:
        main()
    except KeyboardInterrupt:
        print('\nstopped')

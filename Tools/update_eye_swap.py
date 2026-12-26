"""Export the hand-made eye swap (the user's GIMP files in ArtSource/Characters/Officer/Rig/Parts) to face sprites:

  18_eye_main_without_pupil.xcf  -> Assets/Characters/Officer/Face/Eye_NoPupil.png   (the eye with no pupil)
  18_constricted_pupil.xcf       -> Assets/Characters/Officer/Face/Pupil_Constricted.png  (the pinpoint pupil alone)

Either can also be a .psd (Tools/art_file.py). Both are full-canvas documents (832x1216, the rig's canvas); the visible layers except REF* are composited and cropped
to the same 200x200 box as Eye_Hurt, so the pivot (the centre of the rig's eye rect) puts them exactly over the drawn
eye. The two sprites are entered in ArtSource/Characters/Officer/Sprites/sprites.json for the import settings
(Assets/Editor/WeaponSpriteImport.cs). PlayerHurt shows them in a death scene (PlayerDeath.WideEyes): the eye replaces
18_eye_main and the pupil trembles on top. Tools/watch_parts.py runs this when either file is saved.
These files are not rig parts: update_parts.py only reads the parts named in layer_order.json, so they do not affect it.

  uv run --no-project --with numpy --with pillow python Tools/update_eye_swap.py [--no-unity]
"""
import json, os, shutil, subprocess, sys
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'Tools'))
import art_file

PARTS = os.path.join(ROOT, 'ArtSource', 'Characters', 'Officer', 'Rig', 'Parts')
SPRITES = os.path.join(ROOT, 'ArtSource', 'Characters', 'Officer', 'Sprites', 'sprites.json')
CROP = (400, 120, 600, 320)          # canvas px, the same box as Eye_Hurt (Tools/make_face_files.py)
PIVOT = [90.5, 98.5]                 # centre of the rig eye rect (452, 190, 529, 247) inside the crop
FILES = {'Eye_NoPupil': '18_eye_main_without_pupil', 'Pupil_Constricted': '18_constricted_pupil'}
WATCHED = {n + e for n in FILES.values() for e in art_file.EXTS}


def main(argv=None):
    argv = list(sys.argv[1:] if argv is None else argv)
    meta = json.load(open(SPRITES, encoding='utf-8'))
    done = []
    for name, fn in FILES.items():
        src = art_file.find(PARTS, fn)
        if not src: print('missing', fn); continue
        try: px = art_file.composite(src)
        except ValueError as e: print('%s: not updated. %s' % (name, e)); continue
        im = Image.fromarray(px, 'RGBA').crop(CROP)
        dst = 'Assets/Characters/Officer/Face/%s.png' % name
        im.save(os.path.join(ROOT, dst))
        meta[name] = dict(dst=dst, ppu=400, pivot=PIVOT, size=[CROP[2] - CROP[0], CROP[3] - CROP[1]], flags=[],
                          source='ArtSource/Characters/Officer/Rig/Parts/' + os.path.basename(src))
        done.append(dst)
        print('wrote', dst)
    json.dump(meta, open(SPRITES, 'w', encoding='utf-8'), indent=1)
    if not done or '--no-unity' in argv: return 0
    unity = shutil.which('unity')
    if not unity: print('Unity CLI not found: the Editor reimports on focus'); return 0
    code = ('foreach (var p in new[]{%s}) UnityEditor.AssetDatabase.ImportAsset(p, UnityEditor.ImportAssetOptions.ForceUpdate); '
            'return "reimported";') % ','.join('"%s"' % d for d in done)
    r = subprocess.run([unity, 'command', 'script', 'eval', '--project-path', ROOT, '--caller', 'plugin', '--skill', 'unity-cli', code],
                       capture_output=True, text=True, encoding='utf-8', errors='replace')
    print('Unity:', 'reimported' if 'reimported' in r.stdout else 'Editor not reachable (reimports on focus)')
    return 0


if __name__ == '__main__':
    sys.exit(main())

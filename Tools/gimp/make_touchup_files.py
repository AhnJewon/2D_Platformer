# GIMP 3 batch script (run by Tools/make_palette_swap.py --touchup <part>): a touch-up file for one part of a
# palette swap, ArtSource/Characters/<Swap>/Rig/Touchup/<part>.xcf.
# Layers: "paint" (empty, on top: paint the fixes here) over a locked "REF ..." layer showing the recoloured part.
# The script lays the paint over the recoloured part, only where the part is (the outline never changes).
# Existing files are never overwritten.
import json, os
from gi.repository import Gimp, Gio

tmp = os.environ['PARTS_TMP']
for job in json.load(open(os.path.join(tmp, 'jobs.json'), encoding='utf-8')):
    out = job['out']
    if os.path.exists(out): continue
    img = Gimp.Image.new(job['w'], job['h'], Gimp.ImageBaseType.RGB)
    ref = Gimp.file_load_layer(Gimp.RunMode.NONINTERACTIVE, img, Gio.File.new_for_path(job['ref']))
    img.insert_layer(ref, None, 0)
    ref.set_name('REF recoloured part (ignored)')
    ref.set_lock_content(True)
    ref.set_lock_position(True)
    paint = Gimp.Layer.new(img, 'paint', job['w'], job['h'], Gimp.ImageType.RGBA_IMAGE, 100.0, Gimp.LayerMode.NORMAL)
    img.insert_layer(paint, None, 0)
    paint.fill(Gimp.FillType.TRANSPARENT)
    img.set_selected_layers([paint])
    img.clean_all()
    Gimp.file_save(Gimp.RunMode.NONINTERACTIVE, img, Gio.File.new_for_path(out), None)
    img.delete()

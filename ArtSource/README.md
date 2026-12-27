# ArtSource layout

All paths for the tools are defined in `Tools/project_paths.py`.

```
ArtSource/
  Characters/<Name>/          one folder per character (the first is Officer)
    Rig/                      what the rigged character (Player.psb) is built from
      Parts/*.xcf or *.psd    one file per part (GIMP, or openCanvas/Photoshop); save to sync (Tools > Art Sync in Unity)
      layers/                 PSB layer PNGs (written by Tools/update_parts.py)
      layer_order.json, layer_bounds.json, bone_layout.json, parts_source.json, guides/
    Sprites/                  loose sprites of this character: hand poses, expressions (<name>.xcf + sprites.json)
    Source/                   NovelAI originals and intermediates (original art, part splits, slide art, hands, face)
  Weapons/  Sprites/ + Source/    weapon art and effects (shared by every character)
  Props/    Sprites/ + Source/    training dummy, items
  References/                 motion and game references (shared)
  backups/                    automatic backups (not committed)
```

Unity side: `Assets/Characters/<Name>/` (Player.psb, Player.prefab, Animations, Hands, Face, Slide), `Assets/Weapons/`,
`Assets/Props/`.

Sprite XCFs keep the untouched NovelAI original as the layer and the cut-out as a layer mask. `REF` layers are
references and are ignored by the sync. Each `sprites.json` gives the destination PNG, px/unit and pivot. The Unity
importer (`Assets/Editor/WeaponSpriteImport.cs`) reads them from every `Sprites/` folder.

## Syncing saves into Unity: Tools > Art Sync

The Unity window **Tools > Art Sync** runs the watcher (`Tools/watch_parts.py`) for you, with no terminal or
environment variables:
- **Characters**: whose `Rig/Parts` to watch (every character with a `Rig/Parts` folder is listed).
- **Sprite sets**: which `Sprites/` folders to watch (Officer hands and faces, weapons and effects, props).
- **Start with Unity**: start the watchers when the Editor opens. They always stop when the Editor quits.
- **Start / Restart / Stop**, the state of each watcher and its log (logs are in `Library/ArtSync/`).

The selection is saved per project. After changing it, press Restart.
With **Watch new folders automatically** on (the default), a new character (`Characters/<Name>/Rig/Parts` with
`Rig/parts_source.json`) or sprite set (a `Sprites/` folder with `sprites.json`) is ticked within a few seconds, and is
watched at once if the watchers are running. A folder you untick stays unticked.
To run a watcher by hand instead: `uv run --no-project --with numpy --with pillow --with scipy python Tools/watch_parts.py
--character <Name>` (options: `--no-parts`, `--no-sprites`, `--sets a,b`, `--log <file>`).

## Painting in another program (PSD)

Art Sync also takes PSD files, e.g. from openCanvas 7. Save `<name>.psd` next to `<name>.xcf`, with the same name
(`08_skirt.xcf` -> `08_skirt.psd`). It works for rig parts, sprites and palette swap touch-ups.
- **Canvas**: the same size as the XCF (832x1216 for the Officer's parts), 8-bit RGB.
- **Hide the paper/background layer**, or name it `REF`. A PSD that fills the whole canvas is refused, except for effects
  drawn on black.
- **Both files exist**: the one saved last is used. `saved_last.json` in that folder remembers which; commit it with the art.
- Kept: layers, groups, layer masks, clipping, opacity, and the normal, multiply, screen, add and overlay blend modes.
  Other blend modes are drawn as normal and adjustment layers are left out (the Art Sync log says so): merge them first.
- New-rig mask files can be PSD too: give the .psd to `Tools/masks_to_parts.py`. It reads the file you name, whichever was
  saved last, so paint in one of the two only. The draw order file (`order_xcf`) is still GIMP only.

## New characters

A new character gets its own `Characters/<Name>/` with the same sub-folders. Run the one-off tools with `CHARACTER=<Name>`.
Its rig is `Assets/Characters/<Name>/<Name>.psb` + `<Name>.prefab` (only the player's is `Player.psb`). Steps for a new rig
(the Android enemy was made this way):
1. Paint one mask layer per part over the art in a GIMP file or a PSD (layer name = part name).
2. `Tools/masks_to_parts.py <xcf or psd>` (draw order = the layer stack, or `--order <front-first part list>`) writes `Rig/layers`, `layer_order.json`, `layer_bounds.json`.
3. Write `Rig/bone_layout.json` (bones in canvas pixels + which bone each part rides on).
4. `Tools/build_psb.py` makes the PSB, `Tools/make_part_files.py` makes `Rig/Parts/*.xcf` for repainting
   (`--psd`: PSD files for openCanvas, as the Sniper has).
5. In Unity: `PlayerRigBuilder.BuildDraftFor("<Name>")` builds bones, meshes, weights and the prefab.
Draw order (top = front) lives in `Rig/layer_order.json`. It can also be set from a GIMP layer stack (`order_xcf` in
`Rig/parts_source.json`, the Android's is `Assets/Characters/Android/Android.xcf`) or from Unity (Order in Layer in the
prefab, then Tools > Player Rig > Save Draw Order To layer_order.json). Whichever was saved last wins.
After that, repaint parts in `Rig/Parts` like the player's: tick the character in Tools > Art Sync.

## Palette swaps

A recoloured copy of a character that shares its rig: `Tools/make_palette_swap.py <Swap>` (listed in `SWAPS` there).
`AndroidElite` is the Android in charcoal black, with the red blades and eyes kept. The script writes
`Characters/<Swap>/Rig/layers` and `Assets/Characters/<Swap>/<Swap>.psb`, with the base's bones and weights. The first time
only, it also writes `<Swap>.prefab`. The base's Art Sync watcher rebuilds the swap after every sync of the base.
Don't paint the swap's layers by hand: every rebuild overwrites them. Paint hand fixes in a touch-up file instead:
`Tools/make_palette_swap.py AndroidElite --touchup <part>` makes `Characters/<Swap>/Rig/Touchup/<part>.xcf`, an empty
`paint` layer over the recoloured part. What you paint there is laid over the part on every rebuild, only inside the
part's outline. Saving it syncs to Unity like a rig part (watched by the base character's watcher in Art Sync).

# Sniper (straight-line ranged enemy): reference

Real references only (user rule: no AI images as pose references). Collected 2026-12-26.

## Holding the rifle
- Standing position, Shooting Sports USA
  (https://www.ssusa.org/articles/2020/1/13/our-top-5-tips-to-master-standing-position): feet a bit wider than the
  shoulders, near leg almost vertical, support elbow under the rifle, the rifle high in the shoulder so the head stays
  upright or tips slightly forward.
- Rifle stance, Guns.com (https://www.guns.com/news/proper-grip-and-stance-for-ar-15-rifles): lean slightly FORWARD into
  the rifle, support arm out along the handguard but not locked, the rifle comes up to the face and not the head down.

Used: chest -6, waist -2, head -4 (forward), legs apart (`AndroidClips.SniperAttackClip`); butt at the near shoulder, both
elbows bent and hanging down (`SniperRig`). The target-shooting back bend is not used: she fires a heavy rifle and walks.

## The shot as a telegraph
- Donkey Kong Country 3, "Krak Shot Krok": the crosshair follows the player, flashes for about a second before the shot
  and stops moving as he fires. Shinobi III, Hydra: the aim locks on, then fires; it needs line of sight.
  (both described at https://tvtropes.org/pmwiki/pmwiki.php/Main/CrosshairAware)

Used (`SniperShot`): 0-0.8 s a thin laser follows the player (his waist, so that a jump clears a level line); at 0.8 s the line freezes, the visor flashes and the laser
turns bright; at 1.2 s one bolt flies exactly along it; then 0.75 s of recovery. She shoots only with a clear line.

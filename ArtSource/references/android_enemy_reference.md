# Android enemy (melee grunt) animation references

Rig: `Assets/Characters/Android/Android.prefab` (bones hand-tuned in the Skinning Editor; do NOT rerun
`PlayerRigBuilder.BuildDraftFor("Android")`). The blade is part of each forearm sprite (`front_arm_lower`, `rear_arm_lower`).

Needed: **Idle**, **Walk** (patrol and chase, one cycle at two speeds) and **Attack** (forearm-blade thrust). Hurt can be
script-driven (flash + knockback, like `PlayerHurt`). Death can be script-driven too (parts fall apart).

## Attack: pull back, then a forward-up thrust (user sketch, 2026-11-27)
User sketch (`images/1.png`):
- **Wind-up:** the upper arm is pulled back behind the body. The elbow is bent and the forearm/blade lies roughly level
  under it, pointing forward.
- **Thrust:** the whole arm straightens forward and diagonally up. The blade leads, with a red trail along the path.

### Real motion
- **Fencing lunge:**
  - The armed arm starts first, then the rear leg extends explosively.
  - The arm is fully extended before the front foot lands.
  - The pointing arm and the lunge are two semi-independent parts (controlled + ballistic).
  - Sources: https://static.fie.org/uploads/24/124021-LUNGE%20PERFORMANCE%20AND%20ITS%20DETERMINANTS.pdf,
    https://dkp1500.github.io/website-darrenpollock/theLunge.html, https://en.wikipedia.org/wiki/Lunge_(fencing)
- **Karate reverse punch (gyaku-zuki):**
  - The pelvis rotates first, passing power up through the trunk, shoulder and arm, with the hips at the same height.
  - The other arm pulls back (hikite) and adds to the strike. Both arms and the pelvis stop together at the end.
  - Leaning forward instead of rotating is a common fault.
  - Sources: https://en.wikipedia.org/wiki/Gyaku-zuki, https://www.mdpi.com/2075-4663/13/7/218,
    https://ojs.ub.uni-konstanz.de/cpa/article/view/1805
- **Spear / javelin:** the hips drive straight forward ahead of the upper body. A blocked or stiff hip kills the thrust.
  - Sources: https://www.thomas-roehler.de/?p=2096,
    https://evolve-mma.com/blog/the-ultimate-guide-to-the-muay-thai-spear-knee/

### Games
- **Hollow Knight:**
  - Hornet's lunge: she dashes forward with the needle held in front. Players dash over it, then punish the short
    recovery. https://hollowknight.wiki/w/Hornet_Protector, https://rogueranker.com/hornet-hollow-knight/
  - The Mantis Traitor's long forward lunge is meant to be baited, then punished from behind.
    https://hollowknight.wiki/w/Mantis_Traitor
- **Telegraph length:**
  - A grenade enemy's telegraph was set to about 30 frames (0.5 s at 60 fps), copied from Ninja Gaiden Shadow, so new
    players can read it. https://bitassembly.itch.io/fillyastray/devlog/90500/making-a-new-enemy-part-1
  - Lunging enemies that flash red before the lunge read well. https://itch.io/post/14414505
  - A telegraph is decorative if the player can kill the enemy before it resolves.
    https://saschb2b.github.io/game-mechanics/concepts/enemy-intent-telegraph
- **Attack anatomy:**
  - Phases: anticipation → active → follow-through → return.
    https://gamedeveloper.com/design/enemy-attacks-and-telegraphing
  - The actual thrust lasts no more than about 6 frames. https://aztez.com/blog/2014/01/06/anatomy-of-a-successful-attack/
  - Hold the full-extension frame to sell the commitment. Skip smears on a thrust because they distract from the forward
    line. https://www.slynyrd.com/blog/2025/5/23/pixelblog-56-top-down-character-attack-animation
  - For the player, long anticipation feels like input lag (https://slynyrd.com/blog/2018/9/8/pixelblog-9-melee-attacks).
    For an enemy it is the point.

### Pose references (game sprites)
- Marvel vs. Capcom 2, Wolverine (SuperCombo Wiki sprite frames with hitboxes):
  https://srk.shib.live/w/Marvel_vs_Capcom_2/Wolverine_-_Claw
  - `5MP_01`: lunge thrust. Rear leg straight, front knee deeply bent, torso far forward, arm straight and level.
  - `DP_P_01`: both claws driven forward together, arms straight and parallel, body almost horizontal.
- What made the first version look awkward next to them:
  - Bent elbows with the forearms angled up (a zigzag arm, short reach).
  - A short stance with the hips upright, bending only at the chest.
  - The head pulled up against the lean.

### Plan (both arms attack; 60 fps frame counts)

| Phase | Time | Pose |
|---|---|---|
| Wind-up (telegraph) | 0.45 s (27 f), ease-in | Both upper arms pulled back and down behind the body (-140° world), forearm and blade nearly level, pointing forward (-12°). Chest leans back only 4–6°: a bigger lean read as falling backwards in the first render. Both knees bend (crouch), hip shifts back. Hold 0.36–0.45 s with a red flash on the blade = the readable "about to strike". |
| Thrust (active) | 0.10 s (6 f), sharp | Both arms pull back and thrust together (user). Rebuilt after the user found the bent-elbow version awkward, following the MvC2 Wolverine thrusts (below): ONE line of action from the rear foot through hips, spine and head out along both arms. Elbows fully straight, both blades level and parallel (+3° / -1°). Forward lean ~50° (pelvis -20°, waist -14°, chest -16°), head goes forward with the torso (neck +14°, head +10°). Deep lunge: front thigh -35°, shin near vertical (-95°), rear leg straight back (-125°), both feet on the floor. The clip stays in place (hip shift 0.22 u only); the AI moves the body ~0.6 u forward during 0.45–0.55 s. Hitbox on along the blades only from 0.45 to 0.67 s. |
| Hold | 0.12 s (7 f) | Full extension held; the trail fades. |
| Recovery | 0.40 s (24 f), ease-out | Back to the idle pose. This is the punish window. |

The total is about 1.07 s. Cooldown before the next attack: 1.2–1.8 s (AI).

## Idle
- Breathing: the chest rises, then the shoulders and head follow with a small delay.
  - Inhale slower than exhale; tiny amplitude; 2–4 s loop; first and last keys identical.
  - https://www.animationmentor.com/?p=87282, https://mocaponline.com/blogs/mocap-news/idle-animation-game-dev-guide,
    https://wiki.secondlife.com/wiki/Animating_Breathing_and_Other_Subtle_Motion
- Android: the motion is mechanical and minimal.
  - Chest ±1.5°, head ±1°, blades hang still.
  - A 3 s loop. Later, an occasional small head tilt as a "scan".

## Walk
- Side-view key poses: contact → down → passing → up, then the same with the legs swapped; 8 keys per cycle.
  - https://www.adobe.com/creativecloud/animation/discover/animation-walk-cycle, https://publish.obsidian.md/mister-chad/animation/walk+cycle
- Passing pose: keep the upper body orientation from contact; only the body height changes.
  - https://www.pluralsight.com/blog/tutorials/12-steps-walk-cycle-animation
- Faster cycles (12–16 frames per step) read as urgency: the same cycle sped up for the chase.
- Android (user, 2026-11-27): a poised high-heel walk with narrow steps ("도도하게").
  - High heels shorten the stride and add stance knee flexion.
    https://pmc.ncbi.nlm.nih.gov/articles/PMC10291901/,
    https://smithengineering.queensu.ca/mme/faculty/deluzio/jam/files/Esenyel.pdf,
    https://pubmed.ncbi.nlm.nih.gov/40608665/
  - Runway posture: shoulders back, head straight with eyes level, pulled up from the crown; some models lean back
    slightly. https://www.masterclass.com/articles/runway-walk,
    https://www.backstage.com/magazine/article/how-to-walk-like-a-model-76019/
  - Applied: hip swing 55 % of the player's walk, a soft stance knee and a low swing knee, chest upright and 2° back,
    chin up 5°, arm swing ±4°, pelvis rock ±1.5°.
  - 1.0 s per cycle; the AI sets the walk rate from the measured foot speed.

## Thrust effect (VFX) references
User found the NAI cone burst (0d7ff8) unconvincing and asked how other games draw attack effects (2026-11-27).

Guilty Gear -Strive- frames (Dustloop wiki):
- https://www.dustloop.com/w/GGST/Leo_Whitefang (f.S, 5H)
- https://www.dustloop.com/w/GGST/Ramlethal_Valentine (fS, 5H, Dauro)

Earlier: MvC2 Wolverine claw thrusts, https://srk.shib.live/w/Marvel_vs_Capcom_2/Wolverine_-_Claw

What they do:
- **The effect follows the weapon.** A tapered white smear hugs the blade and its path, thick near the edge and
  thinning to a point (Leo f.S, Ramlethal fS). It lasts only the active frames.
- **A thrust gets thin lines, not a filled shape.** Ramlethal 5H has one or two long, hairline-thin streaks shooting
  past the tip along the thrust line. Leo 5H has no effect at all: the pose and the long straight weapon sell it.
- **The impact is a separate flash.** A star or cross-shaped burst with sparks appears at the contact point only on
  hit (Ramlethal Dauro). It is not drawn on a whiff.
- The colors stay close to white with a light tint, so the effect reads against the character. The character's own
  red is not repeated as a big fill.
- Pixel-art packs and critiques say the same: exaggerate the pull-back, use one smear or streak for speed, and keep a
  small spark at the tip. https://community.aseprite.org/t/first-32x32-attack-animations/10492,
  https://pixeljoint.com/pixelart/96561.htm, https://pimen.itch.io/battle-vfx-slashes-and-thrusts

### Applied (2026-11-27)
The user pointed out that the GGST blades are grey, so their effects are white; ours has red blades, so the effects
are in the red family. Art is NAI V4.5 on black (`from_black`), in `Assets/Weapons/` (`ArtSource/Weapons/Sprites/*.xcf`).
The component is `Assets/Scripts/Enemies/Android/AndroidAttackFX.cs` (timing: `AndroidThrust.cs`).

| Effect | Art | Timing |
|---|---|---|
| Smear on each blade | `ThrustSmear` (fccb8f) | 0.46–0.60 s; the point sits 0.12 u past each tip |
| Hairline streaks | `ThrustLines` (de526d) | Shoot out to 0.9 u past the tips by 0.53 s, hold, fade by 0.72 s |
| Afterimages | rig copies | Unchanged |

The cone burst (0d7ff8) was dropped. A hit spark (63686d) was tried and dropped too: the user said it is not needed.

## Player death by the Android: finisher (user design, 2026-11-27)
Code: `Assets/Scripts/Enemies/Android/AndroidExecution.cs` (the Android) and `Assets/Scripts/Death/PlayerDeath.cs` (the player's body). A
thrust that would kill the player plays the finisher instead of the normal hit.

Sequence:
1. **Impale:** a hit-stop; the belly is pinned on both blades.
2. **Lift:** the blades go straight up and lift him right over the Android's head. He turns from upright to lying
   belly-down across the blades, head hanging on one side and legs on the other.
3. **Struggle:** legs kick out of phase, arms flail, the head thrashes, all weakening; blood drips. While he
   struggles:
   - every kick shakes the screen;
   - a red vignette (URP) closes in;
   - the camera zooms in;
   - all three build up until the cut.
4. **Cut:** the arms whip forward and down with a red arc (`Assets/Weapons/ExecSlash.png`, NAI V4.5). He is cut in
   two where the torso meets the skirt:
   - the torso, arms and head fall to one side;
   - the skirt, legs and lower coat fall to the other.
5. **End:** slow motion, then a fade, and the level restarts.

References:
- Mortal Kombat II, Baraka's "Blade Lift" fatality: a forearm blade into the stomach, the victim lifted overhead,
  the other blade cuts. https://giantbomb.com/wiki/Characters/Baraka, https://gamingbolt.com/the-most-brutal-mortal-kombat-fatalities-of-all-time/47
- Helpless kicking of characters held off the ground. https://www.tvtropes.org/pmwiki/pmwiki.php/Main/HelplessKicking
- Stagger the head, arms and torso; add drag. https://www.animationmentor.com/?p=89314
- Waist-split deaths in games, done as two physics halves.
  https://tvtropes.org/pmwiki/pmwiki.php/HalfTheManHeUsedToBe/VideoGames, https://itch.io/post/228832

Each mob type gets its own finisher component; `PlayerDeath` only knows the body.

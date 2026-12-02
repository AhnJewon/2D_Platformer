# Android Elite: dash slash references

The elite (`Assets/Characters/AndroidElite`, a palette swap of the Android with its own animations) attacks with a
**dash slash**: a fast rush forward that passes the target while cutting with the forearm blades.
Its clips live in `Assets/Characters/AndroidElite/Animations/` (copies of the Android's, to be replaced).

These are text references gathered on 2026-11-30. Several sprite and wiki sites block automated reading
(SuperCombo / srk.shib.live, Dustloop, the Hollow Knight wikis), so frame-by-frame pose checks are still to be done by
eye from the links below.

## Real motion
- **Kendo nuki-dō:** the defender slips past a head strike, cutting the torso while moving past the opponent.
  - In kata No. 7 the defender steps to the right while cutting the opponent's dō.
    https://www.kendo-guide.com/kendo_techniques.html
  - In the related gyaku-dō the striker ducks a little, but must not drop too low.
    https://www.kendo-guide.com/validity-of-cuts-without-going-forwards-or-backwards-comments.html
  - Footwork is sliding (suri-ashi) and the feet must not drag. https://www.kendo-guide.com/footwork.html
- **Iaido / battōjutsu draw-cut:** a full-body turn drives one fast horizontal cut, and the hand path is detailed.
  https://qingsongch.myblog.arts.ac.uk/?p=399, https://en.wikipedia.org/wiki/Iaijutsu

## Games
- **Guilty Gear, Chipp Zanuff, Alpha Blade:** he rushes forward low, slashes the legs with his gauntlet blade, and passes
  through to the far side. Its follow-up (Alpha Plus) is a second strike with the back to the screen.
  https://guiltygear.wiki.gg/wiki/Chipp_Zanuff/Commands
  - Sprite thumbnails: https://guiltygear.wiki.gg/images/thumb/GGST_Alpha_Blade.png/120px-GGST_Alpha_Blade.png,
    https://guiltygear.wiki.gg/images/thumb/GGXrd_Alpha_Blade.png/120px-GGXrd_Alpha_Blade.png
  - Frame data: https://www.dustloop.com/w/GGST/Chipp_Zanuff (could not be read automatically)
  - A forearm-blade character, the closest match to the Android's arm blades.
- **Hollow Knight, Mantis Lords (charge):**
  - A Lord drops onto the platform, pauses briefly, then charges across the whole arena with her lance.
  - Counterplay: jump over the charge or pogo off the lance. Stay out of the corners.
  - https://hollowknight.wiki.fextralife.com/Mantis+Lords, https://rogueranker.com/mantis-lords-hollow-knight/
- **Hollow Knight, Dash Slash (Nail Art):** a charged, long-range dash attack whose hitbox reaches a little behind the
  Knight as well as in front. https://hollowknight.wiki/w/Dash_Slash, https://hollowknight.wiki.fextralife.com/Dash+Slash
- **Mega Man X, Zero:** the dash slash cancels the slash animation into a dash.
  https://strategywiki.org/wiki/Mega_Man_X5/Special_Weapons, https://tasvideos.org/GameResources/PSX/MegaManX
  - Sprite sheets: https://www.spriters-resource.com/snes/mmx/sheet/1225
- **Marvel vs. Capcom 2, Wolverine:** Berserker Slash and Berserker Barrage are forward claw rushes. The sprite frames
  with hitboxes are at https://srk.shib.live/w/Marvel_vs_Capcom_2/Wolverine_-_Claw (open in a browser).

## Design of a dash attack (enemy side)
- **Three phases:** anticipation, attack and recovery, each with its own job.
  https://www.gamedeveloper.com/game-platforms/anatomy-of-an-enemy-attack-in-dark-souls-3
- **Pattern for a charging enemy:**
  - Freeze and show a clear commit.
  - Dash in a direction locked at the wind-up (no steering mid-dash).
  - Sit inert and vulnerable, then wait out a cooldown.
  - Clear the damage flash when the recovery starts, so the player sees the punish window.
  - https://starship-survivors-wiki.pages.dev/gameplay/concepts/telegraphed-attack-pattern
- **The player's loop:** watch the wind-up, dash out of the line (or jump over it), hit during the recovery, and leave
  before the next swing. The player's own dash recovery must be shorter than the enemy's downtime.
  https://allthings.how/?p=201555, https://itch.io/post/15469719
- **Honour the telegraph:** a wind-up the player can kill through is decorative.
  https://saschb2b.github.io/game-mechanics/concepts/enemy-intent-telegraph
- **Fakeouts** should reward reading, not punish reacting. https://www.wayline.io/blog/the-art-of-the-fakeout-combat-design

## Proposal for the elite (to confirm with the user's sketch)
1. **Wind-up, about 0.5 s:**
   - She crouches low with the weight on the rear leg and the torso leaning forward.
   - Both blades are drawn back behind the body, pointing back and down, like a sheathed draw.
   - The direction is locked here. A red glint on the blades is the telegraph.
2. **Dash, about 0.15–0.2 s:**
   - She covers about 4–5 units low (as in Alpha Blade) and passes through the player.
   - The player is never pushed, the same rule as the player's dash through mobs.
   - The blades cut forward as she passes: front blade high, rear blade low, crossing in an X. The hitbox covers the
     body length, as in Dash Slash (in front and a little behind).
   - A long red smear follows the path. The player's slide and dash afterimages can be reused.
3. **Follow-through, held about 0.1 s:**
   - She ends past the player with the arms fully extended, outward and behind.
   - The heels skid to a stop.
4. **Recovery, about 0.7 s:**
   - She straightens up, turns around and returns to guard.
   - This is the punish window, so she takes full damage from behind.

Open questions for the user:
- Is the slash an X cross, one blade after the other, or both blades held forward (a spear rush)?
- Does she stop past the player, or turn and dash back once?

## Applied (2026-11-30)
The first try, an X guard from the user's sketch (`images/elite_dash_sketch.png`), looked awkward in motion: the crossed
arms and the bent legs. The user then posed the start in the Skinning Editor (`images/elite_point_pose.webp`):
- She stands tall like the idle.
- The far arm points straight out with the blade level. The near arm hangs, its blade along the leg.

The raise and the strike each pass within a few frames, so the in-betweens never read. The ending is the single-stroke
battle ending: the winner stands composed past the opponent
(https://tvtropes.org/pmwiki/pmwiki.php/Main/SingleStrokebattle).

| time (s) | pose |
|---|---|
| 0 → 0.30 | the far arm comes up straight, blade level, pointing at the target. Chin up, legs as in the idle. |
| 0.30 → 0.62 | held (the telegraph) |
| 0.62 → 0.68 | the blade flicks up overhead (0.06 s) as she launches with a slight lean |
| 0.68 → 0.92 | the rush, `EliteDash.Travel`: fast out, easing into a glide, through the player to 1.9 u past him (2.5–6 u). The body hit is checked over 0.69–0.88. |
| 0.68 → 0.74 | the blade comes down through her line (0.06 s) |
| 0.86 | through: the blade swept down and behind, the body upright |
| 1.12 → 1.7 | poise: the idle stance, chest open, chin up. Punish window. |

Code:
- Clip: `AndroidClips.GenerateEliteAttack` (Tools > Android > Generate Elite Dash Slash Clip).
- Timing: `EliteDash`.
- AI: `AndroidEnemy.dashSlash` (dashRange 4.6, dashDamage 22).
- Pass-through: `MobBodies.Passing`.
- A red `TrailRenderer` on the cutting blade during the rush.

Playground: the right ground is now x 6.5–32.5 (the right wall moved to x 33), and the elite stands at x 27. The flat
stretch past the low ceiling (x 17.3–32.5) is long enough for the dash.

## Revised (2026-11-30, second pass)
The user pasted the Skinning Editor copy of their start pose. Compared with the bind pose it is: chest -11.7, head +4.2,
far arm upper +71.4 / lower +8.3, near arm upper +25.8 / lower +6.7, front leg upper +31.9 / lower -52.4 / foot -11.4,
rear leg upper +2.4 / lower -11 / foot +8.3 (local degrees). `AndroidClips.UserStart` keys exactly these. The first
version only matched the arms.

- **Both arms** go up together and come down together.
- **The rush is a fencing flèche / lunge:** the torso leans hard forward, the lead thigh comes up near horizontal, and
  the rear leg drives and trails straight. She lands in a long lunge with the rear foot dragging, then rises into the
  idle stance.
  - Flèche: https://en.wikipedia.org/wiki/Fl%C3%A8che (lean forward, the rear leg starts the attack)
  - Lunge mechanics, rear foot drag: https://static.fie.org/uploads/24/124021-LUNGE%20PERFORMANCE%20AND%20ITS%20DETERMINANTS.pdf
- **The middle is sold by effects** (smear and afterimage practice: https://en.wikipedia.org/wiki/Smear_frame).
  `EliteDashFX` draws dark red frozen copies of the rig every 0.02 s, speed lines, a dust kick at take-off and a skid
  puff on landing.
  - The blade TrailRenderers were dropped: at this speed the blades turn so far per frame that they drew jagged
    polygons.
- **The clip is locked to the rush clock:** `anim.Play` uses the attack time. The cross-faded trigger ran about 0.1 s
  late, so she slid across before her arms moved.
- **Timing changes:** Cut is now 0.72. Travel is a quadratic ease-out, so the lunge pose shows while she covers the
  ground.

## Revised (2026-11-30, third pass): red motion blur, eye glint
The user rejected the second pass:
- The lunge pose looked cheap.
- Fencing is a different swordsmanship, and game references were expected.

The flèche/lunge links and the frozen afterimages above are **replaced**. What is in the game now:

- **No rush pose.**
  - She holds the user's start pose. At `DashStart` the rig is hidden (`EliteDashFX`, `AndroidEnemy.IsBlurred`) and a
    red motion-blur streak crosses in a straight line through the player.
  - The streak has a body-height band and a thin bright core at blade height. Its bright head leads.
  - After the blur it lingers about 0.22 s, its tail pulling in toward her.
  - She reappears standing upright, both blades swept down behind.
  - Game references for this:
    - the pass-through rush of Chipp's Alpha Blade (above);
    - the single-stroke ending, where the winner stands composed past the opponent.
- **She ends well past him.**
  - `dashOvershoot` is 3.2 (it was 1.9) and `dashMax` is 7.5.
  - The cut knocks the player back the way she came (`-facing`), so the two end about 4 u apart, back to back.
- **The telegraph is an eye glint, on both Androids** (`AndroidGlint`, user's request).
  - At `AndroidEnemy.GlintAt` the `eyes` sprite turns hot red-white, a red glow blooms and a star (Kenney `star_06`)
    pops over the eyes and fades.
  - Elite: at 0.32 s, about 0.36 s before the rush.
  - Regular Android: at `glintTime` 0.12 s, about 0.33 s before the thrust.
- **Fixes along the way:**
  - The streak texture used `Mathf.SmoothStep` as if it were GLSL `smoothstep`. Unity's version interpolates between
    its first two arguments, so the alpha came out near 0 and nothing showed. `EliteDashFX.Edge` is the real one now.
  - `anim.Play` is skipped when the Animator has no controller.

## Execution: the elite's finisher (2026-11-30)
This is the user's design. When her rush would kill the player (`AndroidEnemy.BodySlash`), `EliteExecution` takes over:

1. **Pass 1:** the killing rush carries on through him. A red cut line flashes at his near shoulder, and a beat
   later (0.15 s) the near arm falls off with the gun.
2. **Pass 2:** with no wind-up she blurs straight back through him. The cut line flashes, then the far arm falls.
   Between and after the passes he sways armless, wide eyes trembling, and the stumps drip.
3. **Wind-up:**
   - She turns to him and raises her blades into the user's start pose, and her eyes flash (`AndroidGlint.Flash`).
     It is the cue he learned to dodge, now with nothing to dodge with.
   - The red vignette closes in, up to 0.38, and the camera zooms to 0.7.
4. **Pass 3:**
   - The last rush, then slow motion (0.35). She stands composed past him, her back to him. A cut line flashes
     across his neck.
   - A beat later the head slides off along the cut with the cap and hair. Blood fountains from the neck, his
     knees give and the body falls forward.
   - The scene fades and the level restarts.

References:
- **The delayed cut ("You Are Already Dead"):** the blow lands, and the result shows a beat later.
  https://tvtropes.org/pmwiki/pmwiki.php/Main/YouAreAlreadyDead, https://tvtropes.org/pmwiki/pmwiki.php/Main/DiagonalCut
- **The single-stroke ending** (above).
- **Limb by limb, then the head:** Time Killers' finishers are limb removal and decapitation.
  https://giantbomb.com/wiki/Concepts/Finishing_Move

Code:
- `PlayerDeath.Sever` cuts off any bone subtree (the arm at the shoulder, the head) as its own physics piece. Like
  `SplitAtWaist`, each sprite goes with the side that carries most of its weight, and plain sprites on the cut bones
  go along: the gun and hand drawings on the hand, the eye swaps on the head.
- `PlayerDeath.Collapse` drops the rest of the body as one piece.
- `PlayerDeath.Ground` keeps the feet on the floor while the knees bend.
- `AndroidEnemy`:
  - `ExecBlur` and `ExecRush` let the finisher drive `EliteDashFX`.
  - `SetFacing` sets which way she faces.
  - `Reach` stops a rush at walls and drops.
- Dodging (dash or slide, `PlayerHurt.Untouchable`) never triggers the finisher.

# Combat Animation & Impact Feel

Vector-only hero attack animations, server timing alignment, and client-side impact feedback ([ADR-005](../adr/ADR-005-data-driven-sprite-animation-and-combat-vfx-pipeline.md)). The server stays authoritative; nothing here delays ticks, inputs, or hits.

## 1. Timing: Clips Follow the Server (`HeroAttackTiming`)

Every attack splits into **anticipation** (≤120 ms, shorter than monster telegraphs), **active** (overlaps `[1 tick, 1 tick + 150 ms]` at 20/30 Hz), and **recovery**:

| Attack | Anticipation | Active | Recovery | Total |
| :--- | ---: | ---: | ---: | ---: |
| Jab / Hook (bare hands, combo 1–2) | 50 / 70 ms | 80 / 90 ms | 170 / 180 ms | 300 / 340 ms |
| Slash / Backhand / Thrust (sword, combo 1–3) | 70 / 70 / 60 ms | 100 / 100 / 80 ms | 190 / 190 / 220 ms | 360 ms |
| Overhead (axe, pickaxe, building) | 110 ms | 90 ms | 220 ms | 420 ms |
| Bow / Staff cast | 100 / 90 ms | 60 / 80 ms | 200 / 210 ms | 360 / 380 ms |

## 2. Poses & Per-Weapon Combos

- **Pose-to-pose keyframes**: `Start` (`inOut`) → `Anticipation` (`out` snap into strike) → Contact (squash `scaleY≈0.94`, `scaleX≈1.05`, `out`) → `Follow-through` (head/cape lag 1 key, `inOut`) → `Recovery` (`inOut`).
- **Combos**: Bare hands alternate jab/hook; 1H weapons cycle forehand/backhand/thrust within 0.9 s; axes/pickaxes use overhead; bows draw/hold/release; staves raise and push.
- **Attachment & Commit**: Held item angle = arm angle + wrist curve; rig shifts up to 2.5 units toward aim during active window across all 8 facings. Without an attack the item takes the rest pose its art names (`heldRest`) ([character bodies](character-bodies.md) §3); an attack leaves it in 40 ms, contact frames and timing unchanged.
- **Locomotion**: the hero's walk and run have 8 keys (contact, down, pass, up for each foot); feet lift 2.6 units walking and 4 running, a run leans 12° where the lean can be seen (profile). How a body moves otherwise is in §2.1.

### 2.1 How a body moves

([ADR-179](../adr/ADR-179-bodies-that-move-well.md)) Every hero and monster rig names a **build** (`person`, `giant`, `beast`, `crawler`, `flyer`, `swimmer`, `ooze`) that says which bones are its legs, how it takes its weight and which two small acts it does (`resources/art/builds/`).

| What | How |
| :--- | :--- |
| Setting off, pulling up | A dip of one art pixel and a lean of 5° into the way (0.12 s), 4° back on stopping (0.18 s); a giant takes 1.6 times as long, a flyer does not dip. |
| Turning round | One 66 ms picture from the front between east and west; a heading keeps its view until 8° past the edge. A strike, work or hit faces at once. |
| Feet | The stride is set for the patrol pace and scales with the drawn height. |
| Chase | Above 1.3 times the patrol pace: a gallop where the rig has a `run` clip (frost wolf, thornback boar, shade panther), otherwise a walk 1.4 times wider with a lean. |
| Waiting | Breathing varies up to 12 % by figure; after 4 s (hero 6 s) one of the build's two acts, then 5-11 s of rest. |

| Noticing | A calm monster that sets off at a player, or strikes, throws its head up for 0.35 s. |
| Giving up | One that hunted and turns away shakes its head once and keeps it low (0.7 s). |
| Weary | Below 30 % health (not a boss) head and shoulders hang, the breath is quicker, the step dips. |
| Hit | It gives way from the side of the blow and shows it for 280 ms; the white of the hit lasts 160 ms. |
| Killed | It goes down onto the side away from the blow and lies with its limbs spread, at full size. |
| A glad pet | Two hops: fed, a new level, or after a fight. |

**Reduce Motion:** no weight, turn picture, small acts, notice, give-up or glad; a hit shoves nothing and a killed one
stays as struck. **Low:** no small acts.

## 3. Impact Feel, Trails & Performance

- **§3.4 Impact**:
  - **Hit-stop (`HitStop`)**: 50–90 ms client-only pose freeze on attacker (`50 + up to 40 ms` by damage share); target flash holds; simulation/cooldown keep running.
  - **Screen shake (`TraumaShake`)**: Trauma `[0,1]` decays at `2.5/s`; offset = `trauma² × 3` units on world view only. Disabled completely when `Screen Shake on Hits` is off. A critical hit also pushes the view 4 units along the swing and a kill 6 (30 ms out, 120 ms back); a normal hit does not, and `Reduce Motion` stops the push.
  - **Hit flash**: 120 ms white tint on target only; `Reduce Hit Flashes` scales to 35%.
  - **Particles**: Directional bursts from a fixed 256-particle pool, coloured by what was struck: flesh, wood, stone, bone, slime, spectral, ember or chitin (`impactMaterial` in each monster rig; `Reduce Flashes` leaves the bright glints out of all but flesh).
  - **Others' hits**: a hit by anyone else on a monster throws a half-size burst only (no hit-stop, shake or flash), at most 8 a frame and only on screen.
  - **Kills**: 1.6× the burst, and a stain for 6 s (at most 24, the oldest replaced). The `Low` preset shows no allies' bursts and no stains.
  - **Presentation timing**: Local hero hit feedback waits up to 120 ms until `HeroAttackPose.ImpactFraction`, then plays together; never obscures monster telegraphs.
- **§3.5 Trail**: Sampled along the weapon tip from the strike to now (18 points, 10 on Low; no history buffers), painted in pixels. Three bands across: the outer quarter white at alpha 240 (gold at forge +1..+5, cyan at +6 and up), the middle in the item accent at 190, the inner in the accent darkened to 55% at 100. Alpha and width fall towards the tail, which ends in one block. Axes and pickaxes swing it 1.5 times as thick. After the strike it breaks into dashes over 90 ms. Bare hands draw a 14-unit speed wedge and, for 66 ms from contact, a four-point star at the knuckles.
- **§3.6 Performance**: Zero steady-state allocations (`stackalloc` poses, trails and grids, fixed structs) inside the existing `GeometryBatch`: no new pass, no new draw call.

### 3.7 Pixel effects (ADR-051)

Skills, monster attacks, releases and projectiles are rectangles of whole art pixels on the world grid. One art pixel is `GeometryBatch.MinLineThickness`; without it (Low, or pixel art off) the grid is 1.5 units.

- Painters live in `Effects/Skills`, one per skill kind, and write through `PixelSurface`; shapes come from `PixelShapes`.
- Effects move at 15 steps a second in three values: core, middle and a dark rim. Releases and monster attacks step the same way, and another player's action lasts as long as your own (`ActionDurations`). Each skill starts with motes in its own colour closing on the hand for two steps, about 133 ms.
- A cast or swing paints at most 150 rectangles. A shape that would not fit what is left is painted on blocks twice as large instead of being cut off.
- Low halves the motes, uses 10 trail samples and two bands, and drops the core colour.
- Effects longer than their action play faster and end with it.
- The lightning bolt ends where the cast lands, which is also where its sheet impact stands (`SkillVfx.ImpactDistance`).
- The aegis is six small outlined shields on a flattened ring round the waist; the far half is painted before the figure.
- A released bow leaves a short straight streak and three specks of string dust. The volley shows this release only: the arrows that fly are the ones the server sent.
- Fire, frost, storm, venom, dark, arcane, earth, water, life and plain each have one rim, middle and core (`ElementInks`). A danger zone, a strike's burst and casting hands take the element of the attack's sheet (`SheetElements`); with no sheet, or a plain impact, a zone keeps the colour of its way of striking.

A monster's strike bursts where it falls for 240 ms (`StrikeBursts` picks, `StrikeBurstRenderer` draws): a ring of broken ground as wide as a slam, round the feet and under the bodies; a spell at the caster's hands; the bow's release for a rig with `attack_bow`. A swing and a leap are seen in the pose and the sheet. The warning sheets of elite and stronger monsters show for a spell, a leap and a slam that has a strike sheet ([ADR-158](../adr/ADR-158-a-blow-is-told-before-it-lands.md)).

Each way of striking has its own pose: a spell gathers inward and holds still, a shot points at its target, a slam lifts the whole body.

### 3.8 Sheet effects

With pixel art on, `VfxPixelSnap` fits the sheets to the same grid: a sheet pixel covers a whole number of art pixels, the sheet stands on a whole pixel and turns in quarter turns, and sheets with frames of 96 px or more are halved once when they load (the most frequent colour of each 2x2 block). Without pixel art they are drawn as they are.

`Reduce Hit Flashes` draws additive sheets at 45% alpha.

### 3.9 Combat numbers and plates

Everything over the world is measured in layout units of the HUD's UI scale and lands on whole window pixels (`OverlayScale`), in the HUD's own fonts.

Numbers come from a fixed ring of 48 (`CombatTextFeed`). Hits of one kind on one target within 120 ms add up and pop again. Each pops from 1.7 to 0.95 to 1.0 times its size and lives 0.95 s, fading over the last 250 ms. There are three baked sizes (`CombatNumberSize`), so a settled number is drawn texel on pixel.

| Kind | Colour | Size | Motion |
| :--- | :--- | ---: | :--- |
| Dealt | `#FFF4E0` | 24 | arcs up, left and right in turn |
| Taken | `#FF5A5A` | 24 | falls |
| Critical | `#FACC15` | 40 | holds 180 ms on a six-ray star, then rises |
| Heal | `#4ADE80` | 24 | `+`, straight up |
| Experience and status pulses | `#C084FC`, the effect's | 16 | rises slowly |

A number starts beside the head of whoever was hit, at the edge of the figure or of its plate on the side it drifts to; a critical stands over the plate (`NumberStarts`). `Reduce Flashes` drops the star; on `Low` it does not grow. `Reduce Motion` drops the pop and the arcs and leaves a plain rise.

One table (`PlateRule`) says what stands over a head; the night (ADR-068) and the arrival (ADR-134) are asked before it. Near is 160 units, anyone has a plate within 380.

| Who | Within reach | Near | Locked or under the pointer |
| :--- | :--- | :--- | :--- |
| Normal monster | nothing; hurt: small bar; attacked in the last 2 s: name and bar | | level, name, bar |
| Veteran | one diamond; hurt or attacking: name and bar too | | level, name, bar |
| Elite to boss | diamonds and name; bar while hurt or attacking | | level, name, bar |
| Player | guild tag and name; bar while hurt | the title row | title row and bar |
| Pet | bar while hurt | name in the caption size | name and bar |
| Villager | the quest's goal sign, when they are the goal | name | name |
| The hero | title and name at rest | | |

In a fight nothing stands over the hero: a monster is locked, or the hero gave one a blow or took one from it in the last 6 s (`FightMemory`); other people's blows and the pointer over a monster are no fight. The level is grey, white, orange or red by the monster's strength against the hero, and a guild's tag is muted. Within a smith's reach the title row says which key opens the forge. Each row has a soft shade only as wide as itself.

One painter (`BarPainter`) draws health, the wear of trees and rocks and building: rim, track, a fill lit on top and closed by a shade below, and what was just lost in brass until it runs out. Heights are 8 (the target's, with quarter marks), 5 and 4 units. A monster is `HpFill` at any health, players and pets `#60A880`, building ember and taking down `#BC4C52`. The rim of an attacker is `#BC4C52` for as long as the blow lasts. A site's bar stands under its label, over the night.

One solver (`NameplatePlacement`) places plates and heaps of loot names: the locked target, the living plates by distance, loot, leaving plates. A free place has 4 units of air. It tries its own place, a step aside of exactly what is needed (at most a third of its width, to the nearer side), one row up, two, and below the feet; a place on the face of another player, villager or elite monster comes after all that cover none. It keeps its place until that is taken or a better one has been free for 0.4 s, follows a neighbour without a glide while aside, and glides to another place in 120 ms (`Reduce Motion` jumps). With no free place it is not drawn, except the locked target's and the hero's. Plates fade over 150 ms; one that loses its place goes at once.

The `plates_fight` scenario with `CARBON_CAPTURE_FRAMES=240` records them in a fight.

### 3.10 What is struck gives way

The blow is shown when the blade arrives, not when its packet does: a struck prop, the hero's kill and the number of a tool blow wait out the rest of the swing (`ContactQueue`): the wait follows the swing as drawn up to its impact key, not a timer of its own, so nothing shows early however long the frames are. A wait has an end of its own (`MaxHeldSeconds`): if its release is lost, the tree leaves and the drop shows. Everything below is cosmetic and moves in whole art cells.

**A body that is hit** gives way with its build's `hurt_front` or `hurt_back` ([ADR-179](../adr/ADR-179-bodies-that-move-well.md) D8): peak at 40 ms, held to 110 ms, back at 280 ms. A monster is also pushed 4 units away from the blow (a boss 1.6; while it attacks only its bones flinch, at 30 %).

**A dead monster** ends as a body (`MonsterDeathTimeline`): a collapse or a topple goes down onto the side away from the blow (`fallen_back`, `fallen_front`) and lies at full size with its limbs spread, a splat is 1.6 wide and 0.3 high, a wraith leaves in four steps of alpha. It keeps its shadow and its depth in water, then 10 to 14 squares in the colours of its material rise from it. An ordinary monster takes 900 ms, an elite 1.2 s and a boss 2.6 s with three bursts. Its loot shows when it lies down and can be picked up before.

**A felled tree** cracks and leans 5 degrees, topples to 88 degrees in seven steps at 15 pictures a second and lands at 600 ms (young trees at 400 ms) with dust, leaves, the sound of the break and a small shake; it lies 133 ms and leaves in two alpha steps. It falls away from the hero, never onto a wall while the other side is free, and its logs show at the thud. A bush, cactus or mushroom is pressed to 40 % height in 80 ms. A rock stands for 66 ms and breaks into 5 to 7 outlined chunks.

**A struck prop** is thrown two cells away from the blow and swings one back (the crown a cell further, 30 ms later), a rock jolts one cell and a bush is squeezed (`PropStrikeMotion`). Damaged, it leans up to 6 degrees to its own side and shows an axe notch or cracks in three stages. Chips have the three largest colours of its art (`PropChipColors`); walls throw chips of wood, stone or metal and sound like it.

**Reduce Motion:** nothing falls, hops or is pushed; a body or a tree stays where it was struck and fades in the last 200 ms of its time, and no chips fly. **Low:** the stump and the drops appear at once, without a falling prop, leaf or rubble; deaths keep the old 550 ms without squares. **Reduce Hit Flashes** softens the white to 35 % and holds the glint of ore steady.

### 3.11 How a monster arrives

A monster born in sight (ADR-134) is played in over the time the server holds it still: 0.6 s, a boss 2 s. Its rig names the way under `arrival`; each way is one `IArrivalWay` class in `Desktop.VectorArt/Animation/Poses/Arrivals`, a pure function of the seconds, the species and the ground.

| `arrival` | What is seen |
| :--- | :--- |
| `rise` | A heap of turf and soil grows and breaks, the figure pushes up from a fifth of its height, clods fly (drops and foam over water). |
| `leap` | It comes down an arc from the side away from the nearest player and lands with a squash and a ring of dust; a flyer (`flies`) comes from above and does not land. |
| `gather` | Squares of its body colour draw in along a spiral and the figure fills from the feet up. |
| `burn` | A ring of pixel flame opens; a dark shape stands in it and takes on its colours. |

A boss is told first (0.6 s of a shadow growing on the ground, its rim dithered, and jumping pebbles), straightens at 1.4 s with a thump, and roars at 1.5 s, when its health bar comes in; the view leans up to 72 units towards it. Under 70 % and 45 % of its health it rears once, and a ring in its rage colour runs out. The world boss is told from ten minutes ahead by a cracked ring that widens, motes and jumping pebbles, and at the end light from the cracks. All arrivals and phases share 120 squares a frame.

**Reduce Motion:** no hop, lean or trembling; the figure fades in over the same time inside a ring. **Reduce Hit Flashes:** flames and light do not flicker. **Low:** the figure's motion and a ring on the ground, no flying squares.

### 3.12 Shots

A shot is told by its form, its element and its side (`World/Shots`, [ADR-164](../adr/ADR-164-shots-and-spells-one-can-tell-apart.md)). One that can hurt you, a monster's or your opponent's, has a red leading edge and a broken tail; any other a dark outline and a whole tail. The server says which with each shot ([ADR-169](../adr/ADR-169-what-others-see-of-you.md) D9). Numbers below 10 are heroes'.

| Number | Thrown by | Form | Element | Size |
| :--- | :--- | :--- | :--- | :--- |
| 1 | Hunting bows | Arrow | Plain | Normal |
| 2 | Arcane and crystal staves | Orb | Arcane | Normal |
| 3 | Crystal and stormcaller bows | Arrow | Storm | Normal |
| 4 | Venom volley | Arrow | Venom | Normal |
| 6 | Shaman staves | Orb | Dark | Normal |
| 10 | Skeleton archer | Bone arrow | Plain | Normal |
| 11 | Gnoll trapper | Bolt | Plain | Normal |
| 12 | Dune scorpion, crypt spider | Venom drop | Venom | Normal |
| 13 | Crypt spider | Thread | Plain | Normal |
| 14 | Orc shaman, abyss gazer | Orb | Dark | Normal |
| 15 | Ash wraith | Flames | Fire | Normal |
| 16 | Bloom moth | Pollen | Venom | Small |
| 17 | Storm harpy | Feather | Storm | Normal |
| 18 | Dust djinn | Curling wave | Earth | Normal |
| 19 | Reef siren | Crest | Water | Normal |
| 20 | Crimson overlord | Fireball | Fire | Heavy |
| 21 | Glacial titan | Splinter | Frost | Heavy |
| 22 | Elder rootwarden | Thorn | Earth | Heavy |
| 23 | Tempest roc | Great feather | Storm | Heavy |
| 24 | Sun scarab pharaoh | Great drop | Venom | Heavy |

A shot of an element lights the ground in its colour, and a hostile plain shot gives a faint warm light; a friendly plain arrow gives none. A number without a row flies as number 1 or 11. Where a shot is gone, it bursts in its element for about 0.2 s. A shot is at most 40 rectangles (a heavy one 60) and a burst 40. With Reduce Flashes a shot has no pulse, white peak or light; with Reduce Motion it holds one picture and its burst is one fading picture; Low has no lights and half the tail and parts.

A status on a body grows in over 0.1 s and leaves over 0.2 s. A blow throws chips on whole art pixels that fade in steps; a hit on the hero throws a burst half the size of the hero's own hit, and a pulse of damage throws none. A potion's heal lets four leaves rise for 0.4 s.

## 4. Tooling

- `tools/screenshots/filmstrip.sh [out_dir]` → renders the `hero_attacks` sheet offline along with skill and `anim_*` filmstrip pages (transitions, locomotion, walk cycles, hurt, death, jump, secondary motion).
- Clip switches cross-fade, hits and moods add their build's gestures and capes and tails spring on top of the clip; the rig fields are in [ADR-063](../adr/ADR-063-rig-animation-layering-model.md), the layer order in [ADR-179](../adr/ADR-179-bodies-that-move-well.md).
- `cast_day`, `cast_night` and `cast_badge` scenarios learn a skill from a scroll and cast it on open ground (a town refuses both).
- `combat_fists` / `combat_sword` scenarios with `CARBON_FRAME_STATS=1200` measure steady-state CPU/alloc/draws.

## 5. Acts: hands at work (ADR-135)

What a player does with their hands, drawn for themself and for others. The lengths are `PlayerActDurations`; the contact is when chips, drops, seeds and sound start.

| Act | Length | What is read at a glance | Contact |
| :--- | ---: | :--- | ---: |
| `reach` | 0.30 s | a step of the arm forward, the hand on the leaf or lid | 0.12 s |
| `hammer` | 0.42 s | up, down | 0.18 s |
| `fell` | 0.48 s | both hands, from the side | 0.22 s |
| `till` | 0.55 s | the hoe swings over the shoulder and pulls back | 0.25 s |
| `sow` | 0.45 s | the hand goes to the belt and casts in a half circle | 0.20 s |
| `pour` | 0.80 s | the can tilts, water falls for 0.45 s | 0.20 s |
| `pluck` | 0.40 s | bend, take, the thing goes to the bag | 0.17 s |
| `dig` | 0.70 s, repeats | spade down with the foot, throw aside | 0.24 s |
| `kneel` | 1.2 s | down on one knee, head bowed, up again | 0.42 s |
| `drink` | 0.60 s | head back | 0.21 s |
| `eat` | 0.56 s | the hand at the mouth | 0.20 s |

- Contacts are `ActPicture.ContactFraction`, and every clip marks the same point as `windupEnd`.
- Cells come from a fixed pool (`ActCells`, at most 40 an act) and fly only above Low and without Reduce Motion. The hammer is heard at its contact, and another player's is placed in the world and quieter.
- `reach`, `sow`, `pluck`, `eat` and `drink` keep the legs walking (on foot and wading only). Every other act ends once its actor walks away and does not come back (`ActRun`). A dig is four strokes, about the three seconds the server digs.
- Mending is two quick strokes with the contact at 0.13 s, for oneself only: the wire tells others a hammer, and they see one stroke.
- Cells are drawn over the figures and props, under the roofs; facing north they rise beside the figure.
- In a boat, on a mount and in water only `eat`, `drink` and `reach` are drawn.
- Film strips: `tools/screenshots/filmstrip.sh` writes `acts_*`; the `act_*` scenarios of `capture.sh` show the work in the world.

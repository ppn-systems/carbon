# Combat Animation & Impact Feel

Vector-only hero attack animations, server timing alignment, and client-side impact feedback ([ADR-005](../adr/ADR-005-data-driven-sprite-animation-and-combat-vfx-pipeline.md)). The server stays authoritative; nothing here delays ticks, inputs, or hits.

## 1. Timing: Clips Follow the Server (`HeroAttackTiming`)

Every attack splits into **anticipation** (at most `HeroAttackTiming.MaxAnticipationSeconds`, shorter than monster telegraphs), **active** (its contact overlaps the window from one tick to one tick plus `HeroAttackTiming.MaxContactSeconds`, at any tick rate) and **recovery**. The lengths of each `HeroAttackStyle` are in `HeroAttackTiming.For`: bare hands, sword, overhead (axe, pickaxe, building), bow and staff each have their own rhythm.

## 2. Poses & Per-Weapon Combos

- **Pose-to-pose keyframes**: `Start` (`inOut`) → `Anticipation` (`out` snap into strike) → Contact (a squash, `out`) → `Follow-through` (head/cape lag 1 key, `inOut`) → `Recovery` (`inOut`).
- **Combos**: Bare hands alternate jab/hook; 1H weapons cycle forehand/backhand/thrust while the next swing starts within `AttackComboCounter.WindowSeconds`; axes/pickaxes use overhead; bows draw/hold/release; staves raise and push.
- **Attachment & Commit**: Held item angle = arm angle + wrist curve; the rig shifts toward the aim during the active window (`HeroAttackTiming.LeanAt`), in all 8 facings. Without an attack the item takes the rest pose its art names (`heldRest`) ([character bodies](character-bodies.md) §3); an attack leaves it over `HeldRest.BlendSeconds`, with contact frames and timing unchanged.
- **Locomotion**: the hero's walk and run have keys for contact, down, pass and up of each foot; a run lifts the feet higher and leans where the lean can be seen (profile), in `base_hero.cvg.json:animations.run`. How a body moves otherwise is in §2.1.

### 2.1 How a body moves

([ADR-179](../adr/ADR-179-bodies-that-move-well.md)) Every hero and monster rig names a **build** (`person`, `giant`, `beast`, `crawler`, `flyer`, `swimmer`, `ooze`) that says which bones are its legs, how it takes its weight and which two small acts it does (`resources/art/builds/`).

| What | How |
| :--- | :--- |
| Setting off, pulling up | A dip and a lean into the way, and a small lean back on stopping. The `weight` of the build sets how long and how far: a giant takes longer, a flyer does not dip. |
| Turning round | One short picture from the front between east and west (`Turning.BetweenSeconds`); a heading keeps its view a little past the edge. A strike, work or hit faces at once. |
| Feet | The stride is set for the patrol pace and scales with the drawn height. |
| Chase | Above `Stride.RunStrideRatio` times the patrol pace: a gallop where the rig has a `run` clip, otherwise a walk `Stride.RunWidth` times wider with a lean. |
| Waiting | Breathing differs from figure to figure; after `Waiting.WaitSeconds` (the hero `Waiting.HeroWaitSeconds`) one of the build's two acts, then a rest, and again. |
| Noticing | A calm monster that sets off at a player, or strikes, throws its head up (`Mood.NoticeSeconds`). |
| Giving up | One that hunted and turns away shakes its head once and keeps it low (`Mood.GiveUpSeconds`). |
| Weary | Below `Mood.WearyShare` of its health (not a boss) head and shoulders hang, the breath is quicker, the step dips. |
| Hit | It gives way from the side of the blow (`MonsterHurtPose.Duration`); the white of the hit lasts `HurtWindow.Seconds`. |
| Killed | It goes down onto the side away from the blow and lies with its limbs spread, at full size. |
| A glad pet | Two hops: fed, a new level, or after a fight. |

**Reduce Motion:** no weight, turn picture, small acts, notice, give-up or glad; a hit shoves nothing and a killed one
stays as struck. **Low:** no small acts.

## 3. Impact Feel, Trails & Performance

- **§3.4 Impact**:
  - **Hit-stop (`HitStop`)**: a client-only pose freeze on the attacker, from `HitStop.MinSeconds` up to `HitStop.MaxSeconds` by damage share; target flash holds; simulation/cooldown keep running.
  - **Screen shake (`TraumaShake`)**: Trauma `[0,1]` decays at `TraumaShake.DecayPerSecond`; the offset is trauma² times `TraumaShake.MaxOffset`, on the world view only. Disabled completely when `Screen Shake on Hits` is off. A critical hit also pushes the view along the swing (`ImpactPresenter.StrongPush`), and a kill further (`ImpactPresenter.KillPush`); a normal hit does not, and `Reduce Motion` stops the push.
  - **Hit flash**: a white tint on the target only (`ImpactPresenter.FlashSeconds`); `Reduce Hit Flashes` weakens it (`ImpactFeelOptions.ReducedFlashScale`).
  - **Particles**: Directional bursts from a fixed pool (`DebrisParticleEmitter.MaxDebrisParticles`), coloured by what was struck: flesh, wood, stone, bone, slime, spectral, ember or chitin (`impactMaterial` in each monster rig; `Reduce Flashes` leaves the bright glints out of all but flesh).
  - **Others' hits**: a hit by anyone else on a monster throws a smaller burst only (`ImpactPresenter.OtherBurstScale`; no hit-stop, shake or flash), only on screen and at most `ImpactPresenter.MaxOtherBursts` a frame.
  - **Kills**: a bigger burst (`ImpactPresenter.KillBurstScale`) and a stain for `ImpactStains.Seconds` (a fixed number of them, the oldest replaced). The `Low` preset shows no allies' bursts and no stains.
  - **Presentation timing**: Local hero hit feedback waits until the swing reaches `HeroAttackPose.ImpactFraction`, then plays together; never obscures monster telegraphs.
- **§3.5 Trail**: Sampled along the weapon tip from the strike to now (`WeaponTrailRenderer.Samples` points, `WeaponTrailRenderer.LowSamples` on Low; no history buffers), painted in pixels. Three bands across: the outer quarter white at alpha 240 (gold on a forged weapon, cyan from forge +6 up), the middle in the item accent at 190, the inner in the accent darkened to 55% at 100. Alpha and width fall towards the tail, which ends in one block. Axes and pickaxes swing it 1.5 times as thick. After the strike it breaks into dashes over `WeaponTrailRenderer.FadeSeconds`. Bare hands draw a short speed wedge and, for `WeaponTrailRenderer.StarSeconds` from contact, a four-point star at the knuckles.
- **§3.6 Performance**: Zero steady-state allocations (`stackalloc` poses, trails and grids, fixed structs) inside the existing `GeometryBatch`: no new pass, no new draw call.

### 3.7 Pixel effects (ADR-051)

Skills, monster attacks, releases and projectiles are rectangles of whole art pixels on the world grid. One art pixel is `GeometryBatch.MinLineThickness`; without it (Low, or pixel art off) the grid is `PixelSurface.LowCell`.

- Painters live in `Effects/Skills`, one per skill kind, and write through `PixelSurface`; shapes come from `PixelShapes`.
- Effects move at `CastFrame.StepsPerSecond` steps a second in three values: core, middle and a dark rim. Releases and monster attacks step the same way, and another player's action lasts as long as your own (`ActionDurations`). Each skill starts with motes in its own colour closing on the hand (`CastMotesPainter.Seconds`).
- A cast or swing paints at most `PixelSurface.MaxQuads` rectangles. A shape that would not fit what is left is painted on blocks twice as large instead of being cut off.
- Low halves the motes, uses fewer trail samples and two bands, and drops the core colour.
- Effects longer than their action play faster and end with it.
- The lightning bolt ends where the cast lands, which is also where its sheet impact stands (`SkillVfx.ImpactDistance`).
- The aegis is a ring of small outlined shields flattened round the waist; the far half is painted before the figure.
- A released bow leaves a short straight streak and a few specks of string dust. The volley shows this release only: the arrows that fly are the ones the server sent.
- Each `Element` has one rim, middle and core (`ElementInks`). A danger zone, a strike's burst and casting hands take the element of the attack's sheet (`SheetElements`); with no sheet, or a plain impact, a zone keeps the colour of its way of striking.

A monster's strike bursts where it falls for `StrikeBursts.Seconds` (`StrikeBursts` picks, `StrikeBurstRenderer` draws): a ring of broken ground as wide as a slam, round the feet and under the bodies; a spell at the caster's hands; the bow's release for a rig with `attack_bow`. A swing and a leap are seen in the pose and the sheet. The warning sheets of elite and stronger monsters show for a spell, a leap and a slam that has a strike sheet ([ADR-158](../adr/ADR-158-a-blow-is-told-before-it-lands.md)).

Each way of striking has its own pose: a spell gathers inward and holds still, a shot points at its target, a slam lifts the whole body.

### 3.8 Sheet effects

With pixel art on, `VfxPixelSnap` fits the sheets to the same grid: a sheet pixel covers a whole number of art pixels, the sheet stands on a whole pixel and turns in quarter turns, and sheets with frames of `VfxPixelSnap.HalvedFrom` pixels or more are halved once when they load (the most frequent colour of each 2x2 block). Without pixel art they are drawn as they are.

`Reduce Hit Flashes` draws additive sheets fainter (`VfxPresentation.ReducedAdditiveOpacity`).

### 3.9 Combat numbers and plates

Everything over the world is measured in layout units of the HUD's UI scale and lands on whole window pixels (`OverlayScale`), in the HUD's own fonts.

Numbers come from a fixed ring (`CombatTextFeed.Capacity`). Hits of one kind on one target within `CombatTextFeed.MergeSeconds` add up and pop again. Each pops, a little past its size and back (`CombatTextMotion.Pop`), lives `CombatTextFeed.LifeSeconds` and fades over the last `CombatTextMotion.FadeSeconds`. The sizes are baked (`CombatNumberSize`, `GameFontLoader.LoadNumberFonts`), so a settled number is drawn texel on pixel.

| Kind | Colour | Size | Motion |
| :--- | :--- | ---: | :--- |
| Dealt | `UiPalette.CombatDamage` | Medium | arcs up, left and right in turn |
| Taken | `UiPalette.CombatTaken` | Medium | falls |
| Critical | `UiPalette.CombatCritical` | Large | holds on a six-ray star (`CombatTextMotion.StillSeconds`), then rises |
| Heal | `UiPalette.CombatHeal` | Medium | `+`, straight up |
| Experience and status pulses | `UiPalette.CombatXp`, or the effect's | Small | rises slowly |

A number starts beside the head of whoever was hit, at the edge of the figure or of its plate on the side it drifts to; a critical stands over the plate (`NumberStarts`). `Reduce Flashes` drops the star; on `Low` it does not grow. `Reduce Motion` drops the pop and the arcs and leaves a plain rise.

One table (`PlateRule`) says what stands over a head; the night (ADR-068) and the arrival (ADR-134) are asked before it. Near is `PlateRule.SaysMoreWithin`, within reach is `PlateRule.ShownWithin`.

| Who | Within reach | Near | Locked or under the pointer |
| :--- | :--- | :--- | :--- |
| Normal monster | nothing; hurt: small bar; attacked lately (`NameplateMemories.NameLingerSeconds`): name and bar | | level, name, bar |
| Veteran | one diamond; hurt or attacking: name and bar too | | level, name, bar |
| Elite to boss | diamonds and name; bar while hurt or attacking | | level, name, bar |
| Player | guild tag and name; bar while hurt | the title row | title row and bar |
| Pet | bar while hurt | name in the caption size | name and bar |
| Villager | the quest's goal sign, when they are the goal | name | name |
| The hero | title and name at rest | | |

In a fight nothing stands over the hero: a monster is locked, or the hero gave one a blow or took one from it within `FightMemory.Seconds`; other people's blows and the pointer over a monster are no fight. The level is grey, white, orange or red by the monster's strength against the hero, and a guild's tag is muted. Within a smith's reach the title row says which key opens the forge. Each row has a soft shade only as wide as itself.

One painter (`BarPainter`) draws health, the wear of trees and rocks and building: rim, track, a fill lit on top and closed by a shade below, and what was just lost in brass until it runs out. The target's bar is the tallest and has quarter marks (`PlateWriter`). A monster is `UiPalette.HpFill` at any health, players and pets `UiPalette.ConfirmBorder`, building `UiPalette.Ember` and taking down `UiPalette.DangerBorder`. The rim of an attacker is `UiPalette.DangerBorder` for as long as the blow lasts. A site's bar stands under its label, over the night.

One solver (`NameplatePlacement`) places plates and heaps of loot names: the locked target, the living plates by distance, loot, leaving plates. A free place has `PlateRoom.Air` of room around it. It tries its own place, a step aside of exactly what is needed (at most a third of its width, to the nearer side), one row up, two, and below the feet; a place on the face of another player, villager or elite monster comes after all that cover none. It keeps its place until that is taken or a better one has been free for `PlateSeat.BetterSeconds`, follows a neighbour without a glide while aside, and glides to another place in `PlateGlide.Seconds` (`Reduce Motion` jumps). With no free place it is not drawn, except the locked target's and the hero's. Plates fade over `NameplateMemories.FadeSeconds`; one that loses its place goes at once.

The `plates_fight` scenario with `CARBON_CAPTURE_FRAMES=240` records them in a fight.

### 3.10 What is struck gives way

The blow is shown when the blade arrives, not when its packet does: a struck prop, the hero's kill and the number of a tool blow wait out the rest of the swing (`ContactQueue`): the wait follows the swing as drawn up to its impact key, not a timer of its own, so nothing shows early however long the frames are. A wait has an end of its own (`MaxHeldSeconds`): if its release is lost, the tree leaves and the drop shows. Everything below is cosmetic and moves in whole art cells.

**A body that is hit** gives way with its build's `hurt_front` or `hurt_back` ([ADR-179](../adr/ADR-179-bodies-that-move-well.md) D8): it peaks at `MonsterHurtPose.PeakTime`, holds to `MonsterHurtPose.HeldUntil` and is back at `MonsterHurtPose.Duration`. A monster is also pushed away from the blow (`MonsterHurtPose.PeakOffset`, a boss less; while it attacks only its bones flinch, weaker: `MonsterHurtPose.MidSwingAmplitude`).

**A dead monster** ends as a body (`MonsterDeathTimeline`): a collapse or a topple goes down onto the side away from the blow (`fallen_back`, `fallen_front`) and lies at full size with its limbs spread, a splat is 1.6 wide and 0.3 high, a wraith leaves in four steps of alpha. It keeps its shadow and its depth in water, then 10 to 14 squares in the colours of its material rise from it. An ordinary monster takes `DyingMonsterView.OrdinaryDeathSeconds`, an elite `DyingMonsterView.EliteDeathSeconds` and a boss `DyingMonsterView.BossDeathSeconds` with bursts. Its loot shows when it lies down and can be picked up before.

**A felled tree** (`PropFallPose`) cracks and leans, topples in `PropFallPose.ToppleSteps` steps at `PropFallPose.Pictures` pictures a second and lands (a young tree sooner) with dust, leaves, the sound of the break and a small shake; it lies a moment and leaves in two alpha steps. It falls away from the hero, never onto a wall while the other side is free, and its logs show at the thud. A bush, cactus or mushroom is pressed flat. A rock stands a moment and breaks into outlined chunks.

**A struck prop** is thrown two cells away from the blow and swings one back (the crown a cell further, `PropStrikeMotion.CrownDelaySeconds` later), a rock jolts one cell and a bush is squeezed (`PropStrikeMotion`). Damaged, it leans a little to its own side and shows an axe notch or cracks in three stages. Chips have the three largest colours of its art (`PropChipColors`); walls throw chips of wood, stone or metal and sound like it.

**Reduce Motion:** nothing falls, hops or is pushed; a body or a tree stays where it was struck and fades at the end of its time, and no chips fly. **Low:** the stump and the drops appear at once, without a falling prop, leaf or rubble; deaths are short and throw no squares. **Reduce Hit Flashes** softens the white and holds the glint of ore steady.

### 3.11 How a monster arrives

A monster born in sight (ADR-134) is played in over the time the server holds it still (`MonsterArrival.Seconds`, a boss `MonsterArrival.BossSeconds`). Its rig names the way under `arrival`; each way is one `IArrivalWay` class in `Desktop.VectorArt/Animation/Poses/Arrivals`, a pure function of the seconds, the species and the ground.

| `arrival` | What is seen |
| :--- | :--- |
| `rise` | A heap of turf and soil grows and breaks, the figure pushes up from a part of its height, clods fly (drops and foam over water). |
| `leap` | It comes down an arc from the side away from the nearest player and lands with a squash and a ring of dust; a flyer (`flies`) comes from above and does not land. |
| `gather` | Squares of its body colour draw in along a spiral and the figure fills from the feet up. |
| `burn` | A ring of pixel flame opens; a dark shape stands in it and takes on its colours. |

A boss is told first (a shadow growing on the ground, its rim dithered, and jumping pebbles, for `ArrivalBeats.TellSeconds`), straightens with a thump at `ArrivalBeats.ThumpSeconds` and roars at `ArrivalBeats.RoarSeconds`, when its health bar comes in; the view leans towards it (`BossEntranceLean.LeanUnits`). Under `BossPhase.SecondPhaseFraction` and `BossEnrage.HealthFraction` of its health it rears once, and a ring in its rage colour runs out. The world boss is told ahead of time (`world_boss.json:announceSeconds`) by a cracked ring that widens, motes and jumping pebbles, and at the end light from the cracks. All arrivals and phases share one budget of squares a frame (`SpectacleCells.Budget`).

**Reduce Motion:** no hop, lean or trembling; the figure fades in over the same time inside a ring. **Reduce Hit Flashes:** flames and light do not flicker. **Low:** the figure's motion and a ring on the ground, no flying squares.

### 3.12 Shots

A shot is told by its form, its element and its side (`World/Shots`, [ADR-164](../adr/ADR-164-shots-and-spells-one-can-tell-apart.md)). One that can hurt you, a monster's or your opponent's, has a red leading edge and a broken tail; any other a dark outline and a whole tail. The server says which with each shot ([ADR-169](../adr/ADR-169-what-others-see-of-you.md) D9). Numbers below 10 are heroes'.

`ShotTable` has one row per shot number: its form, element, size and artwork. Numbers from `ShotSide.FirstMonsterNumber` up are monsters'.

A shot of an element lights the ground in its colour, and a hostile plain shot gives a faint warm light; a friendly plain arrow gives none. A number without a row flies as the plain hero arrow or the plain monster bolt. Where a shot is gone, it bursts in its element (`ShotBurstPainter.Seconds`). A shot and its burst each keep to a rectangle budget (`ShotTests`), a heavy shot a larger one. With Reduce Flashes a shot has no pulse, white peak or light; with Reduce Motion it holds one picture and its burst is one fading picture; Low has no lights and half the tail and parts.

A status on a body grows in over `BodySigns.GrowSeconds` and leaves over `BodySigns.LeaveSeconds`. A blow throws chips on whole art pixels that fade in steps; a hit on the hero throws a burst half the size of the hero's own hit, and a pulse of damage throws none. A potion's heal lets leaves rise by the drinker (`PotionLeaves.Seconds`).

## 4. Tooling

- `tools/screenshots/filmstrip.sh [out_dir]` → renders the `hero_attacks` sheet offline along with skill and `anim_*` filmstrip pages (transitions, locomotion, walk cycles, hurt, death, jump, secondary motion).
- Clip switches cross-fade, hits and moods add their build's gestures and capes and tails spring on top of the clip; the rig fields are in [ADR-063](../adr/ADR-063-rig-animation-layering-model.md), the layer order in [ADR-179](../adr/ADR-179-bodies-that-move-well.md).
- `cast_day`, `cast_night` and `cast_badge` scenarios learn a skill from a scroll and cast it on open ground (a town refuses both).
- `combat_fists` / `combat_sword` scenarios with `CARBON_FRAME_STATS=1200` measure steady-state CPU/alloc/draws.

## 5. Acts: hands at work (ADR-135)

What a player does with their hands, drawn for themself and for others. The lengths are `PlayerActDurations`; the contact is when chips, drops, seeds and sound start.

| Act | What is read at a glance |
| :--- | :--- |
| `reach` | a step of the arm forward, the hand on the leaf or lid |
| `hammer` | up, down |
| `fell` | both hands, from the side |
| `till` | the hoe swings over the shoulder and pulls back |
| `sow` | the hand goes to the belt and casts in a half circle |
| `pour` | the can tilts, water falls |
| `pluck` | bend, take, the thing goes to the bag |
| `dig` | spade down with the foot, throw aside; repeats |
| `kneel` | down on one knee, head bowed, up again |
| `drink` | head back |
| `eat` | the hand at the mouth |

- Contacts are `ActPicture.ContactFraction`, and every clip marks the same point as `windupEnd`.
- Cells come from a fixed pool (`ActCells`, at most `ActCells.MostPerAct` an act) and fly only above Low and without Reduce Motion. The hammer is heard at its contact, and another player's is placed in the world and quieter.
- `reach`, `sow`, `pluck`, `eat` and `drink` keep the legs walking (on foot and wading only). Every other act ends once its actor walks away and does not come back (`ActRun`). A dig is several strokes (`ActPicture.Strokes`), about as long as the server digs.
- Mending is two quick strokes of its own clip, with an earlier contact (`ActPicture.ContactFraction`), for oneself only: the wire tells others a hammer, and they see one stroke.
- Cells are drawn over the figures and props, under the roofs; facing north they rise beside the figure.
- In a boat, on a mount and in water only `eat`, `drink` and `reach` are drawn.
- Film strips: `tools/screenshots/filmstrip.sh` writes `acts_*`; the `act_*` scenarios of `capture.sh` show the work in the world.

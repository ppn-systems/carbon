# Declarative vector art (`resources/art/`)

The 2D art of characters, monsters, NPCs, items, props, biomes, structures and the things of houses is drawn as JSON (`.cvg.json`). The game
uses no raster image (`.png`, `.jpg`). The art is compiled into lookup tables at start, then baked into the terrain or
drawn through `GeometryBatch`.

## Layout

- `catalog.cvg.json`: maps the ids of `characters`, `monsters`, `npcs`, `items`, `props`, `biomes`, `structures` and
  `houses` to their files. The list of ids lives only here.
- `characters/base_hero.cvg.json`: the one base rig for players (`supportsModularHuman`, tag `role`).
  - The attack clips (`jab`, `hook`, `slash_fore`, `slash_back`, `thrust`, `overhead`, `bow_shot`, `staff_cast`) put
    their keyframes on the windup, active and recovery bounds of `HeroAttackTiming` (`phaseMarks`), see
    `docs/art/combat-animation.md`. A keyframe may set `ease` for the motion that leaves it: `linear`, `in`, `out`,
    `inOut` (the default, a smoothstep), `back` (overshoots, then stops on the key) or `hold` (keeps the pose until the
    next key).
  - A clip may set `blendIn` in seconds: the pose of the clip before it fades out over that time
    (`CompiledVectorAnimation.DefaultLoopBlendInSeconds` and `DefaultOneShotBlendInSeconds` when unset). An attack cut
    before its active phase ends switches at once, with no blend ([ADR-063](../../docs/adr/ADR-063-rig-animation-layering-model.md)).
  - The `walk` clip (and `run`, if there is one) sets `strideLength`: the world units the actor covers in one loop. The
    step follows the distance covered, so feet do not slide when the actor is slowed, wading or fast. Set it for the
    patrol speed and scale it with the drawn height. When it is missing, and when an actor runs, `Stride` holds the
    numbers.
  - A player or monster rig names its `"build"`: `person`, `giant`, `beast`, `crawler`, `flyer`, `swimmer` or `ooze`
    (the `builds/*.cvg.json` files, listed under `builds` in `catalog.cvg.json`). A build says which bones are legs
    (`legs`), how a step lifts and stops (`weight`) and two small acts for standing idle (`acts`, `gestures`: added
    clips; a clip of the same name in the rig wins). A missing or unknown word refuses the pack with the file name.
    Villagers are `person` by default ([ADR-179](../../docs/adr/ADR-179-bodies-that-move-well.md)).
  - A clip that attacks with a weapon may set `wrist`: the angles of the weapon against the arm, in degrees, at the apex,
    cock, impact, follow-through and settle keys. A pickaxe uses `overhead_pick` with the time marks of `overhead`.
  - Every build declares all eight additive `gestures`, or the pack is refused: `hurt_front` and `hurt_back` (struck from
    the front or from behind; the peak is the first key of the hit's course), `fallen_front` and `fallen_back` (falling when
    killed; `root.rotDeg` is how far the body tips, and the game rests the trunk in the middle of its shadow), `notice`, `give_up`
    (the last key is the lowered head that is kept), `weary` (loops) and `glad` (a happy pet). A far leg of a beast turns
    about the leg drawn in the side view (ADR-179).
  - `"secondary": { "cape": {...}, "tail": {...} }` on the rig puts a spring on the `cape` or `tail` bone (`stiffness`,
    `damping`, `velocityGain`, whose sign picks the side it swings to): it trails the movement and swings on at a stop.
  - A monster rig may set `deathStyle`: `collapse` (the default, the legs give and it lies down), `splat` (flattens into a
    puddle), `dissolve` (thins and rises) or `topple` (breaks at the knees, then falls faster and faster).
  - A monster rig may set `phasePalettes` with the keys `phase2` and `rage`: each changes colours of names in `palette`
    when the boss enters that phase (`eye` changes the night glow too). Shapes with the `tag` `phase2` show from phase 2,
    `rage` shapes only in rage, `intact` shapes hide in rage; another tag makes the rig fail to load. Low quality only
    changes colours. A third key, `fallen`, is worn by the dead: swap there what burns or glows, and no eye glow is painted
    (a dead boss keeps its rage look). The rank of a monster shows on its body (ink outline, horns, loose pieces), not as a ring around it.
  - A monster rig has one clip for each way it attacks ([ADR-158](../../docs/adr/ADR-158-a-blow-is-told-before-it-lands.md)):
    `attack` (or `meleeClip`) for a swing, `attack_slam` for a stomp, `attack_bow` or `attack_cast` for a shot,
    `attack_spell` for a spell, `attack_leap` for a pounce. No shipped monster may lack one; a mod rig that lacks one uses
    `attack`.
  - A monster rig may set `meleeClip` (the melee clip, `attack` by default) and `windupTremble` (how far it shakes at the
    end of the windup, in world units).
  - A monster that walks in lava may set `lavaDraught`, the share of its height under the surface as it swims there: put
    the line at the top of its legs or above, for nothing under it is seen. Without it, it wades as a person does.
  - A character rig may set `skillClips`: a map from the kind of skill action (lower_snake, such as `spin_slash` or
    `volley_shot`) to a clip name. A skill that is not in the map uses the shared `slash` or `cast` clip.
- `monsters/*.cvg.json`: each monster of the catalogue with the `idle`, `walk` and `attack` clips. A species that can be
  tamed also has `rest` (sitting or lying; `rest_side` for the side view when it differs) and `shake`.
- `npcs/*.cvg.json`: one rig for each NPC of `resources/config/npcs.json` (by `archetypeId`), with `idle` and `walk` only.
  After dark a rig's `afterDark` (added `shapes`, and `lights` in place of the usual ones) changes its outfit: a guard
  carries a lantern, shapes with the `tag` `day` are put away. Shapes with the `tag` `spark` are not drawn at low quality.
  A bust leaves out the legs, the `spark` shapes and shapes with the `tag` `beside` (a thing on the ground next to the
  person, such as an anvil).
  - A person's rig may set `look` (`skin`, `skinShadow`, `hair`, `hairHighlight`, `iris` as `#RRGGBB`; `hairPart` and
    `eyeStyle` as option indexes of the race; `hairLine` in design units): the game draws the face, with blinking, and the
    hair as for a player. Shapes on the `headgear` bone are drawn last.
  - A rig with `animationsFrom` borrows the clips of another file and may add its own, which win.
  - In `idle`, a tool sits on the `aura` or `tail` bone or in the hand, and the first key puts it in the hand
    (`ReduceMotion` holds the first pose).
- `items/*.cvg.json`: items, tools, weapons, materials and gear.
- `props/*.cvg.json`: trees, bushes, cacti, mushrooms, ore veins, crystals and shrines (`groundShapes`, `canopyShapes`,
  `remnantShapes`, `paletteVariants`, `light`). The origin `(0, 0)` is at the foot of the prop.
- `biomes/*.cvg.json`: the `displayName`, the colours of ground, minimap and cliff (`cliffBase`, `cliffStrata`,
  `cliffShadow`) and the `detailVariants` of the ground in tile space `[0..32]`. The `surface` block describes the
  continuous colour field of the ground (`pattern`: `patches`, `dunes`, `strata`, `drifts`, `peat`, `rock`, `water`;
  `colors`, `accent`, `variation`, `grain`) and its `decals`, scattered in each tile (`chance`, `maxCount`, `placement` =
  `any`, `dry` or `shore`, `jitter`, `variants`; `field` = `flora`, `litter` or `drift` gathers them in patches by a noise
  field). A shape with `bend: true` sways its top in the wind. All of it is baked into the chunk mesh.
- `structures/*.cvg.json`: the built structures, in tile space `[0..32]`, with `openShapes` for an open door. A drawing
  may give each facing: `shapes` is the face seen from the south; `northShapes`, `eastShapes` and `westShapes` are the
  faces seen from the other sides (all three or none). The facing is where the front looks: `StructureRotation.North`
  draws the south face, `East` (a quarter turn clockwise) the west face, `South` the north face, `West` the east face.
  `northShapes` are drawn on the base footprint, `eastShapes` and `westShapes` on the footprint with width and height
  swapped. A drawing with its own faces is never rotated; one without is rotated by its record. Contact shadows, the
  placement ghost and building sites use the same drawing. A shape with `hangs: true` is hanging cloth and what lies on
  it: the line it hangs from (the highest point of the `hangs` shapes) stays still and the wind pushes the hem east. Under
  a roof and in a cave the cloth is still.
  - A structure may set `traces`: marks it leaves on the ground around it (scale, shavings, an ash ring, straw, coal
    dust). At most 12 `rect` shapes with `shade: 0` and no outline, at most 3 colours, no further than one tile from the
    footprint. Each tile draws only the part that falls in it. There are none on water, from a wreck, or through a wall
    from under a roof into the open. Low quality draws none.
- `houses/*.cvg.json`: the things of a house, listed under `houses` in `catalog.cvg.json` (`id`, `file`); a mod pack
  replaces one by giving the same `id`. `on` is `wall` (the front, a box at most 48 wide and 30 high, its foot at
  `y = 30`) or `deck` (a flat clay roof, at most 21 × 15); `homes` holds `home`, `smithy` or `shop`; `walls` holds
  `plaster`, `stone` or `clay`. Only `rect` shapes with `shade: 0` and no outline, at most 14 (one shape is one quad);
  anything else refuses the pack with the name of the thing. No kind of wall thing hangs twice on one house.

## Rules and checks

1. Every `polygon` is convex and has 3 to 12 corners.
2. The JSON types are source generated for Native AOT through `CvgJsonContext`.
3. `dotnet test tests/desktop/Carbon.Desktop.Tests/Carbon.Desktop.Tests.csproj` loads every file and checks that no
   raster image was found.

## Item icons (`items/`)

An icon is drawn in the design box `[-10..10]` (`VectorRigRenderer.DrawItemIcon`) in a sharp pixel-art style: a strong
silhouette, clear light and dark, a narrow palette for each material and flat highlights and shadows with no gradient.

1. **Outline:** each main part has `outlineColor` `#0F172A` and `outlineThickness` `1.0`. Highlights, shadows and small
   details have none.
2. **Light from the top left:** each main part is one base polygon, one highlight (the base with 25 more points of HSL
   lightness, top left, inset about 0.75 so the outline stays) and one shadow (25 points darker, bottom right; less on a
   very dark base so it does not merge with the outline). A lying part takes light from the top, a standing part from the
   left.
3. **Metal:** a metal blade has a white `line` (`#FFFFFF`, `0.7` thick) along its sharp edge.
4. **Gems and crystals:** add a small white specular dot (an `ellipse` of radius about 0.4 to 0.6, no outline) at the top
   left.
5. **Size:** the longer side of the fill's bounding box takes at least 87% of the design box, and an icon that is not held
   is centred on `(0, 0)`. A widget draws the icon large enough to take at least 65% of its cell (`ItemCell.IconSide`,
   `HotbarWidget.IconSize`). All fill stays in the box; `ItemArtShapeTests` measures it. A weapon, tool or armour has at
   least 6 shapes, a material or food at least 4.
6. **Never change when you redraw:** `itemId`, `id`, `gripX`, `gripY`, `restAngleDeg`, `worldScale` and `heldVisible` (a
   held weapon sits in the hand at its grip point).
7. **One shape for each thing:** ingots, ores, seeds and skill scrolls stay apart when filled black (copper is a cast
   ingot, flat on top and narrower below; iron a trapezoid; gold a stack; steel a long bevelled bar; a seed shows its
   crop; a scroll shows its skill mark). Two files do not share geometry. The shape says what the thing is:
   `ItemArtShapeTests` fills each icon black as the game draws it and refuses two that look nearly the same. A gem shows
   its grade by the number of stones.
8. **Compact and readable:** `ItemArtShapeTests` limits the shapes of a file and the corners of a polygon. A `ring` has no
   outline, so put a wider dark ring (`#0F172A`) under it.
9. **Forged gear:** do not paint the colour of an enhancement level into the file. `ForgeSheen` changes only metal (the
   saturation of `ItemArtTint.MetalSaturation`) by its base luminance, so keep three clear levels: shade below
   `ItemArtTint.ShadeBelow`, highlight from `ItemArtTint.LightFrom`, base between them
   (`docs/gameplay/enhancement.md` §4).

| Material | Base | Highlight | Shadow |
| :--- | :--- | :--- | :--- |
| wood | `#9A6232` | `#D3A278` | `#55361C` |
| iron | `#94A3B8` | `#E1E5EB` | `#52637B` |
| copper | `#D97236` | `#EDBDA1` | `#7D3D18` |
| crystal | `#22D3EE` | `#98EBF7` | `#0B7A8B` |
| demon | `#B91C1C` | `#E96C6C` | `#660F0F` |
| bone | `#E6DCC2` | `#FFFFFF` | `#C1A868` |
| leather | `#8B5A34` | `#CB9A74` | `#4C321D` |
| cloth | `#D9CBB0` | `#FFFFFF` | `#B0925A` |

Skill icons are not here: each kind of skill animation has a pixel grid in
`app/Carbon.App.Hud/Character/Skills/SkillIconPixels.cs`.

An item cell (`app/Carbon.App.Hud/ItemCells/ItemCell.cs`) draws no background by tier: the rarity is a bar at the
foot of the cell. `tests/desktop/Carbon.Desktop.Tests/ItemArtQualityTests.cs` checks the number of shapes, the cover of
the bounding box and the grip and scale against a baseline.

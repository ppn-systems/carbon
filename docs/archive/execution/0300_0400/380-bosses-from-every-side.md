# 380 — Bosses that read from every side

> **Type:** `feat`
> **Scope:** bosses that read from every side
> **Depends on:** nothing
> **Declared paths:** `resources/art/monsters/`, `desktop/Carbon.Desktop.VectorArt/`, `tests/desktop/`, `docs/art/`

## Context

The owner asks: find what is not drawn beautifully yet and make it more beautiful and more detailed. The pictures below were seen at master f1ee48c04 on the sheets that `tools/screenshots/filmstrip.sh` writes (page and pixel box in brackets) and enlarged four to eight times.

## Decisions

- **D0, the measure.** Every rule of [look.md](../art/look.md) holds: one grid, light from the upper left, shade by hue, at most three values and an outline, silhouette first. The numbers below are a start, not a law: draw, look at it enlarged beside its neighbours, and change it until it is beautiful. What is already good stays as it is.
- Hit boxes, sizes in the world, anchors of hands and effects, names and ids do not change. No new draw call a frame, no allocation a frame, and the frame budgets hold.

### D1, Crimson Overlord and Glacial Titan have no side view: IDLE E is the front view with the eyes removed

- **Seen:** sheets/bosses_showcase_3.png 180,250,310,385 (Overlord E) and 175,575,310,710 (Titan E); crop middle, middle. crimson_overlord.cvg.json and glacial_titan.cvg.json have zero shapes with facing side
- **Why:** These are lair bosses. Walking east or west they face the camera as a blind block, with a symmetric body, both arms, both horns and both pauldrons. Every other boss turns its head at least.
- **Do:** Move head, chest and pauldron front detail to facing south and add facing side sets. Body: a torso about 14 art px wide instead of 24, leaning 2 px forward. Head: profile with the jaw jutting 3 px east, one 3x2 eye (Overlord ember, Titan cyan), one horn or crest sweeping back. Near arm drawn over the torso, far arm a 3 px sliver behind. Wing or back spikes trail west. Chest gem becomes a 3x6 sliver on the leading edge. crimson_demon.cvg.json, orc_warlord.cvg.json and orc_shaman.cvg.json also lack side shapes and should follow.

### D2, Boss back views still show the chest: gem, jaw plate and belly patch on the back

- **Seen:** sheets/bosses_showcase_3.png 345,250,465,385 (Overlord N: chest diamond and mouth plate) and 345,575,465,710 (Titan N: chest gem); sheets/bosses_showcase_2.png 345,590,455,710 (Warchief N: cream belly patch). crimson_overlord.cvg.json shapes 16 and 38 are facing any
- **Why:** A player behind the boss cannot tell that it has turned away, which matters when reading its attacks.
- **Do:** Set the front-only shapes to notNorth or south (Overlord gem, obsidian breastplate and mouth plate; Titan gem and chest facet; Warchief body $muzzle polygon). Add north shapes. Overlord: two wing roots and a 2 px lava spine of 4 broken segments. Titan: a ridge of 3 ice shards down the spine, the middle one 4x9, lit on the upper left face. Warchief: a fur mane in $spot (3 ragged tufts from the neck to mid back) and a diagonal leather strap holding the banner.

### D3, Gnoll heads do not read: a hanging dark sack in front view, a square orange block eye in profile

- **Seen:** sheets/bosses_showcase_2.png 30,590,130,690 (front) and 195,590,300,690 (side); sheets/monsters_showcase_round4.png 880,100,1010,190,
- **Why:** Three species share the head. From the front the muzzle is a long dark trapezoid to the chest that reads as a beard or a hole, with no fangs on the warchief. From the side the eye is a 2x2 art-unit rect in a black box, stuck on the muzzle root, and the legs look folded under as if sitting.
- **Do:** Front: shorten the muzzle polygon to end at y -18.4 instead of -15.4, make it $muzzle tan with a lit left half, a 3x2 nose at its tip and two 1x2 white fangs, so that the dark mouth is only 1 px. Side: replace the rect eye with a slanted 3x1 wedge plus a brow line, give the muzzle a lower jaw with a 1 px gap. Add two round spots in $spot on the shoulders for a hyena read. Legs: two clear bent legs with 2 px of ground visible between the feet.

### D4, Tidecaller Hydra heads are robot faces in front and red-striped balls behind

- **Seen:** sheets/bosses_showcase_2.png 30,360,145,480 (front) and 350,360,460,480 (back)
- **Why:** A boss whose identity is three heads has no jaws, snouts or brows. Front eyes are pairs of green bars like a barcode. The back view is three plain spheres with a red bar, like fishing floats, and the red fins hover beside them detached.
- **Do:** Front: heads as wedges, wide at the brow (10 units) and narrowing to a 6-unit snout, two slanted 2x1 green eyes under a dark brow, a 2 px open mouth with 4 white teeth. Back: a skull tapering upward with a 3-spine crest in red rooted on the outline, two horn stubs and a row of 1 px scale highlights on the upper left. Attach the side frills with a 2 px membrane base.

### D5, Sun Scarab Pharaoh's legs float off the body, and its back view matches the front

- **Seen:** sheets/bosses_showcase_2.png 25,170,145,265 and 345,135,465,265 sun_scarab_pharaoh.cvg.json shapes 1,3,5: thighs in $shell, nearly the background value
- **Why:** Only the bright shins show, so six detached sticks hover round a ball. N and S differ only by the two square eyes, and the shell reads as flat bands with no carapace form.
- **Do:** Draw the thighs in $leg (one value lighter than the shell) at thickness 4, starting 2 units inside the body, with a 2x2 gold knee joint and a hooked 2 px foot. South: add mandibles and a dark under-face. North: full elytra with a centre seam, 3 short gold hieroglyph ticks on each half and a lit $sheen crescent on the upper left only; no head collar points.

## Definition of done

- [ ] Before and after of every picture, enlarged at least six times, in the pull request: each reads in solid black, from every side it can be seen from, and in motion.
- [ ] Nobody can tell from the style which pictures are new: beside their neighbours they are neither poorer nor louder.
- [ ] Tests that hold what could break again (a view that is missing, a shape on the wrong side, something over a face), red without the change.
- [ ] look.md says what is new as a rule, in a sentence each, where there is one.

## Verification

```bash
tools/ci/verify.sh --merge-master
```

## Out of scope

Other species (381), attack poses and zones, health, damage and size. Faults you find: list them in the pull request, do not repair them.

# 382 — What a hero carries

> **Type:** `feat`
> **Scope:** what a hero carries
> **Depends on:** nothing
> **Declared paths:** `desktop/Carbon.Desktop.VectorArt/`, `desktop/Carbon.Desktop.Rendering/World/Shots/`, `resources/art/items/`, `tools/assets/`, `tests/desktop/`, `docs/art/`

## Context

The owner asks: find what is not drawn beautifully yet and make it more beautiful and more detailed. The pictures below were seen at master f1ee48c04 on the sheets that `tools/screenshots/filmstrip.sh` writes (page and pixel box in brackets) and enlarged four to eight times.

## Decisions

- **D0, the measure.** Every rule of [look.md](../../../art/look.md) holds: one grid, light from the upper left, shade by hue, at most three values and an outline, silhouette first. The numbers below are a start, not a law: draw, look at it enlarged beside its neighbours, and change it until it is beautiful. What is already good stays as it is.
- Hit boxes, sizes in the world, anchors of hands and effects, names and ids do not change. No new draw call a frame, no allocation a frame, and the frame budgets hold.

### D1, A tool carried on the shoulder is painted across the cheek in side view

- **Seen:** sheets/item_held.png 0,0,576,277 (also 576,280,720,415); desktop/Carbon.Desktop.VectorArt/Rendering/VectorRigRenderer.cs
- **Why:** Axes, picks and hammers, seen every time one walks, cut through the face. The head skin is drawn first, then the tool over it, then the eye and hair on top, so the blade is wedged between eye and hairline. It looks like a wound or a mask. HeldRest promises that a shoulder weapon lies under the head.
- **Do:** In VectorRigRenderer, call RigPass.DrawHead after HeldItemRenderer.Draw for HeldRestStyle.Shoulder as well as Rod (when underHead). Check the sword on the back from behind, where the same order applies. Add a sheet check or test that no tool pixel lies inside the head ellipse. The tool head may then need 2 art pixels more reach behind the hair so it stays readable.

### D2, Arrows read as bones or dumbbells

- **Seen:** sheets/shots_1.png 0,0,860,75 and 0,356,860,495
- **Why:** A plain arrow has a white steel head (226,232,240) and white feathers (241,241,236) of the same forked shape, so both ends match and the direction is unreadable in horizontal and vertical flight. On the diagonals it looks like a bone. The bone arrow (row 10) ends in a cream blob like a spoon.
- **Do:** ShotArtwork.Arrow: make the head a solid, one-sided-lit triangle 5 px wide and 4 px long with a sharp 1 px tip. Make the fletching two swept-back vanes that open backward with a notch, visibly narrower than the head. ShotPalette: plain head mid steel #9AA8BC with one #E2E8F0 pixel on the upper left, plain feathers tan #C9A46A (not red, which means a monster's edge). BoneArrow: replace the diagonal blob with a barbed point of 2 px steps and a dark core pixel.

### D3, Seed items look like the harvested food, or like bread

- **Seen:** sheets/item_families_3.png 0,158,1252,264 (wheat_seed to moonflower_seed) lower row
- **Why:** Each seed is the whole grown crop sitting on a lump of soil. tomato_seed reads as a tomato, pumpkin_seed as pumpkins, and potato_seed as a loaf on bread. In a bag at game size a player cannot tell seed from produce.
- **Do:** One shared silhouette for all six: a tied cloth pouch 14x15 art px (#C9A877, shade #8A6A4A, lit upper left, 2 px cord at the neck), with 3 loose seeds of 2x2 px spilling at the lower right. A 6x6 emblem of the crop on the pouch face tells which. The seed colour and shape differ by crop (flat cream for pumpkin, gold grain for wheat, eyed tuber pieces for potato).

### D4, Several item icons read as other objects

- **Seen:** sheets/item_families_3.png 262,34,490,78 (rope) and 0,158,236,202 (reroll_scroll); item_families_4.png 0,282,236,324 (cooked_meat); item_families_2.png 0,654,236,696 (shade_pelt) and 770,282,998,324 (lurker_hide)
- **Why:** rope is a magnifying glass (concentric rings and a straight handle). cooked_meat is a pan or a second magnifier, a round disc on a thin stick. reroll_scroll is an X of pegs with no paper. shade_pelt is a purple cat creature with eyes and a tail. lurker_hide is a bug or a cactus with fins.
- **Do:** rope: a flattened coil of 3 offset loops 3 px thick with diagonal twist ticks every 3 px, a wrap band, and a loose frayed end. cooked_meat: a drumstick, teardrop meat tapering into a 4 px bone with two knobs. reroll_scroll: an upright open scroll like the other scrolls, with two curved arrows chasing in a ring as its seal. shade_pelt and lurker_hide: follow the wolf_pelt silhouette (spread skin, four leg flaps, neck notch, no face and no eyes), purple with smoky tatters for shade, olive with a ridge of scutes for lurker.

### D5, Every armour set has the same flat trapezoid cape from behind

- **Seen:** sheets/hero_armour.png 143,42,212,168, 570,42,638,168, 782,42,850,168, 996,42,1066,168, 1210,42,1278,168; desktop/Carbon.Desktop.VectorArt/Characters/CapeRenderer.cs
- **Why:** The back view is what a player sees when walking north, and it is one smooth sheet with two straight stripes and a gold bar. Leather, fire, sky and royal sets differ only in hue, while their fronts are rich. The silhouettes match too.
- **Do:** Keep the CapeRenderer polygons and add a per-chest-style hem and trim: leather a ragged hem of 3 notches 2 px deep and a stitched seam; scale a scalloped hem in 3 px scales; cuirass a 1 px gold border and a 5x5 diamond crest; robe a 2 px gold hem band and a star crest; iron a split swallowtail. Make the folds taper (1 px at the shoulders, 3 px at the hem) instead of parallel strips, and put one warm lit edge down the left side. All fills only, with no new draw calls.

### D6, Cropped hair from behind is a blank dark egg

- **Seen:** sheets/acts_human_female_back_1.png 140,245,215,350; desktop/Carbon.Desktop.VectorArt/Characters/HairModels.cs
- **Why:** The default head walking north is one flat oval with a single highlight: no crown, strands or nape. The long and bob styles already have strand detail, so this one looks unfinished.
- **Do:** Add to s_cropBackOver: a shade band along the lower right 3 px wide; a stepped nape with 3 short locks of 2 to 3 px in a broken lower edge; a crown whorl of two 1x4 px Second-tone strokes; two small ears in skin at the sides (1x2 px). Give s_spikyBackOver the same locks.

### D7, At the top of a hammer or repair swing the sleeve and fist cover the eye

- **Seen:** sheets/acts_base_hero_side_1.png 420,250,480,350 (and 0.00/0.14 of repair 140,340,340,465); VectorRigRenderer.cs
- **Why:** In these frames the hero has no face: a grey vertical sleeve and a skin square sit where the eye is. It reads as a broken neck or a head turned away, and flickers during a repeated act.
- **Do:** In the side view, have RigPoser shift the raised front hand back and up so its path passes behind the ear (at least 3 art px clear of the eye), or draw the raised upper arm before the face and hair and only the forearm and fist after it. Verify on the acts sheets.

### D8, The gripping hand is a square cube beside a round free hand

- **Seen:** sheets/acts_human_female_front_1.png 270,245,380,340; desktop/Carbon.Desktop.VectorArt/Rendering/HeldItemRenderer.cs
- **Why:** Every held item gets a hard 3x3 block with a flat bottom stripe, while the other hand is a rounded ball. The two hands of one figure are in different styles.
- **Do:** In DrawFist use a rounded 4x4: fill two crossed rects (4x2 and 2x4) with corners left as ink, one lit pixel at the upper left, the shade on the bottom and right, and one 1 px ink notch across the grip side to suggest a thumb. Same number of quads plus two, no new draw call.

### D9, Gem faces carry interface symbols: pause, minus, plus

- **Seen:** sheets/gems.png 28,60,860,148
- **Why:** Emerald looks like a pause button, sapphire like a remove button, topaz like an add button and garnet like a face with two eyes. In the forge's gem tab these can be taken for controls, and they make the stones look like badges. The outlines already separate most kinds.
- **Do:** Replace the glyphs with cut patterns that stay distinct without colour: emerald a step cut (two nested rectangles and 4 corner facet lines), sapphire an oval brilliant (6 spokes), topaz a cross-facet with diagonal edges rather than a plus, garnet a cabochon with one crescent highlight. Make the sapphire outline a true oval so it differs from the emerald octagon. Apply to all three levels.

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

Item values, recipes, names; the faces and beds of 379. Faults you find: list them in the pull request, do not repair them.

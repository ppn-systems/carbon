# 381 — Beasts that look like themselves

> **Type:** `feat`
> **Scope:** beasts that look like themselves
> **Depends on:** nothing
> **Declared paths:** `resources/art/monsters/`, `resources/art/mounts/`, `tests/desktop/`, `docs/art/`

## Context

The owner asks: find what is not drawn beautifully yet and make it more beautiful and more detailed. The pictures below were seen at master f1ee48c04 on the sheets that `tools/screenshots/filmstrip.sh` writes (page and pixel box in brackets) and enlarged four to eight times.

## Decisions

- **D0, the measure.** Every rule of [look.md](../../../art/look.md) holds: one grid, light from the upper left, shade by hue, at most three values and an outline, silhouette first. The numbers below are a start, not a law: draw, look at it enlarged beside its neighbours, and change it until it is beautiful. What is already good stays as it is.
- Hit boxes, sizes in the world, anchors of hands and effects, names and ids do not change. No new draw call a frame, no allocation a frame, and the frame budgets hold.

### D1, The horse seen from the front has a pig's face

- **Seen:** sheets/mounts_horse.png 25,205,95,285 top row. brown_horse_front.cvg.json shape 25 (snout ellipse rx 3.9 ry 3.0) with nostrils 26 and 27
- **Why:** A round pink-tan disc with two large nostrils, under a short wide head inside a round red body, reads as a pig. It is the horse the player looks at whenever he rides south.
- **Do:** Make the head long and narrow: brow 10 units wide at y -25, tapering to 5.6 at y -11.5. Snout ellipse rx 2.6 ry 2.2 centred at y -12 in $muzzle dark brown, with only a lighter 2 px crescent on top. Nostrils become two 1x1 slits set at the outer edges. Keep the white blaze running down to the snout. Add a 3-point forelock in $mane between the ears. Shrink the chest ellipse rx from 8.4 to 7 and draw the red as a 2 px breast strap, not a bowl.

### D2, Skeleton Archer has no readable skull: the hood covers it and the face is a dark visor with a grey block

- **Seen:** sheets/monsters_showcase.png 375,100,430,180 third figure. skeleton_archer.cvg.json: hood polygon 38 spans y -30.5 to -23.2 over a skull of y -28.8 to -18.4; eyes 27-30 are painted before the skull 31 and never show
- **Why:** It is an early common monster and the only skeleton archer, yet it reads as a masked robot with two red cherries on a green hat. The bone stalker nearby shows a far clearer skull.
- **Do:** Raise the hood so that its lower edge is at y -26.5 and frames the skull sides (two 2 px drapes). Show a round bone-white cranium, two 3x3 black sockets with a 1 px glow, a 1 px nose triangle and a tooth row of alternating 1 px bone and outline on the jaw. Delete the dead shapes 27-30. Replace the two red hood balls (40, 41) with one fletched arrow tip or a torn notch in the hood.

### D3, Dune Scorpion front-view tail is a stack of loose beads

- **Seen:** sheets/monsters_showcase.png 540,420,580,475 right figure; sheets/underground_dwellers.png 600,80,680,160. dune_scorpion.cvg.json shapes 41-49: ellipses 3.8-4.2 units apart with radii about 2.3
- **Why:** Outlined balls with gaps look like a juggler's stack or a snowman, not a tail arching over the back, and there is no stinger hook.
- **Do:** Move the segments so that they overlap by 1.5 units (spacing about 2.8), shrink them upward from rx 3.4 to 2.2, and bend the top two 2 units toward the right so that the arch reads. End with a venom bulb and a 4 px curved stinger pointing down and forward in $primaryLight with a dark tip.

### D4, Sand Wyrm and Dust Djinn look like other creatures: an anglerfish and a cat in a robe

- **Seen:** sheets/monsters_showcase_round4.png 280,415,420,515 (wyrm, same outline as Abyss Eel at sheets/water_creatures.png 735,130,940,265) and 45,410,125,500 (djinn)
- **Why:** A desert wyrm with a tail fin and a glowing lure is a fish. The djinn is the Ash Wraith in yellow, pointed cat ears included. Neither silhouette tells the species, against the silhouette-first rule.
- **Do:** Wyrm: remove the lure and tail fin; end in a blunt tapered tail; open a round maw with a ring of 6 teeth at the head, add sand-plate ridges and a 3-4 cell sand mound where the body leaves the ground. Djinn: no ears; a wrapped turban with a 2 px gem, two bare crossed arms, and a lower body that narrows into a 3-step dust spiral with 4 loose sand cells.

### D5, Wolf, hound and boar turns: tail worn as a sash behind, raised like a waving paw in front

- **Seen:** sheets/pets_rest.png 335,165,375,230 and 335,390,375,465 (hound and wolf from behind), 335,295,385,350 (boar from behind); sheets/pets_glad.png 40,395,90,465 (front)
- **Why:** From behind, the tail is a diagonal bar across the back with a white tip, and the back has no spine or haunches. The boar is a barrel with a strap and a green button. From the front the tail sticks out at elbow height like a hand. These are pets the player watches all the time.
- **Do:** North: hang the tail from the rump centre straight down between the hind legs, 3 units wide, bushy with a pale tip; add two rounded haunches with a 1 px dark cleft and a lit upper left shoulder. Front: tuck the tail behind the hip so that only a 3 px tip shows low down. Boar north: short curled tail, two ham rounds, and a bristle ridge running up the spine in place of the flat stripe.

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

The bosses and gnolls of 380, gaits and poses, new species. Faults you find: list them in the pull request, do not repair them.

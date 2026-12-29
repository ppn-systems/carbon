# 384 — Sky, water and the deep

> **Type:** `feat`
> **Scope:** sky, water and the deep
> **Depends on:** nothing
> **Declared paths:** `desktop/Carbon.Desktop.Rendering/World/`, `desktop/Carbon.Desktop.Rendering/Water/`, `tests/desktop/`, `docs/art/`

## Context

The owner asks: find what is not drawn beautifully yet and make it more beautiful and more detailed. The pictures below were seen at master f1ee48c04 on the sheets that `tools/screenshots/filmstrip.sh` writes (page and pixel box in brackets) and enlarged four to eight times.

## Decisions

- **D0, the measure.** Every rule of [look.md](../../../art/look.md) holds: one grid, light from the upper left, shade by hue, at most three values and an outline, silhouette first. The numbers below are a start, not a law: draw, look at it enlarged beside its neighbours, and change it until it is beautiful. What is already good stays as it is.
- Hit boxes, sizes in the world, anchors of hands and effects, names and ids do not change. No new draw call a frame, no allocation a frame, and the frame budgets hold.

### D1, Flight cloud bank breaks into loose crescents and floating bars

- **Seen:** flight_bank_060.png box 0,300,640,720
- **Why:** This fills the whole screen at the start of every flight. The lower rows show only shadow slivers, hooks and straight bars with no cloud around them; it reads as a rendering fault. In CloudBank.Half a 'deep' cluster is painted with lit = body on a body-coloured background, so only its under-tone edges remain.
- **Do:** For deep clusters use two visible in-between tones: cap = 50% body/lit, belly = 50% body/under, with under only as a 1-cell base. Stop the flat base bar from extending past the cloud's lumps: trim 2-4 cells at each end and scallop it, so no straight slab is longer than about 20 cells.

### D2, Casting north puts the float, splash and line on top of the angler's head

- **Seen:** fishing.png box 525,325,920,385 (wait, nibble, bite
- **Why:** The float sits on the hair like a hat and at the bite the water rings and fish shadow cover the head. Something farther from the camera is drawn over the figure, and the tell for the bite gets lost in the dark hair.
- **Do:** The draw call is made from LocalActorPresenter and RemoteActorPresenter, which are busy, so solve it in the fishing files: when the water lies north of the fisher and within the figure's width, raise the drawn float point to at least 6 art pixels above the head top and clip water rings and shadow below that line. The line then runs from the rod tip up past the head.

### D3, Balloon passenger is buried in the basket with the burner flame on their head

- **Seen:** flight_day_down_07.png box 595,390,700,500; flight_night_up_07.png 590,395,700,520
- **Why:** In the game's showpiece view the flame overlaps the helmet and plume, ropes run beside the face, and only the top of a head shows above the rim, so the passenger reads as a grey lump being set on fire. There are 17 art rows between BurnerRow (-30) and RimRow (-13).
- **Do:** Lengthen the ropes by 8-10 art rows: move envelope, skirt and burner up (SkirtRow -36 to -45, BurnerRow -30 to -39, the other envelope rows alike), and check the pennant and camera framing still fit.

### D4, Cave landmarks: giant ribs read as chevrons on a signboard, the thin fall as a barred window

- **Seen:** underground.png box 394,60,562,112 and 770,52,830,114
- **Why:** Both sit in a ruler-straight black rectangle. The ribs are five identical '(' marks under nine square caps. The fall is straight equal bars with a flat lip and flat foot. Neither says bone or water.
- **Do:** Ribs: ragged hollow edge (steps of 2-4 cells), a continuous 3-cell spine with knuckles, ribs in mirrored pairs bowing left and right from the spine, shrinking to the tail, thickness 3 tapering to 1; add a skull end of 14x10. Fall: irregular rock notch for the lip, threads of uneven width that widen downward with broken white dashes, a foam mound of 3 rounded lumps and 4 spray cells, a shallow oval pool below.

### D5, Sailing boat seen north and south: mast and sail look like a signpost standing beside the boat

- **Seen:** boats_sail.png box 140,380,280,720
- **Why:** The mast runs down the gunwale edge with no step or stays, the boom and nearly all the sail hang outboard over water, and the sail keeps the side-view shape, so it does not read as part of the hull. The rowing boat beside it is convincing.
- **Do:** In the front and back views: move the mast inboard by about a quarter of the beam and end it in a 5x3 mast step on a thwart; make the sail a near-symmetric square-ish belly centred on the mast with a yard top and bottom; in the back view draw it narrow enough (or behind the sailor) to keep the head clear; add two one-pixel stays from masthead to the gunwales.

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

Rules and times of fishing, flight and sailing; the crops and ores of 383. Faults you find: list them in the pull request, do not repair them.

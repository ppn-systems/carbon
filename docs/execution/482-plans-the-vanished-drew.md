# Prompt 482: plans the vanished drew

Taken out of prompt 480 (`feat/480-ruins-that-were-once-built`) so that plans and walls are made at the same time. This branch begins on 480's first push (`2671d3d0c`). The pull request opens after 480 is in `master`.

## Goal

The ruins of the underworld stop being symmetric boxes: three homes, three camps, three small temples and two great temples, each a shape of its own, each also mirrored.

## Findings and decisions

Those of [480](480-ruins-that-were-once-built.md) hold: its ideas, its kinds 90 to 96, its sketches, its rules for the great temple, its tests on plans. This prompt does step 3 of its order of work; 480 keeps the walls, the floors and the stone's new looks.

- The first push of 480 already mirrors positions and anchors wide pieces. What `RuinPlan` says of focus and opening is interim: make both true for every plan, as the floor paints its path and its rings from them. Keep the shape of that type; 480 reads it.
- A great temple has its bowl's place, the middle, empty. Kneeling figures stand at the corners of the court, outside 6 tiles of the middle, and nothing solid stands on the two axes through the middle inside the court: the keeper sees and walks there.
- Every wall tile directly south of a tall piece, and every chest, stone, cache or fire in the two tiles north of one, is a fault of the plan. Gate pillars are exempt from the first half, as the ways place them.
- No torch, rug, chair, vase or roof pillar.

## Tasks

1. The eleven plans, from 480's sketches, changed where they read badly, and focus and opening for each.
2. Gate pillars where a way cuts the ring of a great temple, at most one pair a way.
3. The tests that 480 lists for plans, places, reach, gaps, mirror and order of chunks.
4. `docs/world/underworld-ruins.md`: what each kind of ruin is now.
5. Two pictures a plan, one seen from above and one in the game, with whatever walls and pieces the branch has; look at each and change the plan where two look alike.

## Declared paths

`engine/Carbon.Maps/Underworld/**`, `engine/Carbon.Maps/Landmarks/Places/**`, `tests/engine/**`, `tests/server/**`, `docs/world/underworld-ruins.md`, `docs/screenshots/482-plans-the-vanished-drew/**`, `docs/execution/482-plans-the-vanished-drew.md`, `tools/screenshots/scenarios.txt`.

## Out of scope

Everything under `app/` and `contracts/`, `structures.json`, art files (480 and 481).

## Definition of done

- [ ] The tests pass, and fail with their change taken out. The tests of 462 keep holding, also in number: more than twenty of each small kind where they look.
- [ ] No plan puts a piece within 6 tiles of the middle of a great temple; the level walk outside stays 4 tiles wide.
- [ ] Every ruin keeps at least one chest or cache and one carved stone, on a thousand sites of two seeds.
- [ ] The time to lay out a ruin is stated, before and after.
- [ ] `CI OK` is green.

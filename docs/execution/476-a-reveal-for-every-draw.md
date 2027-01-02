# Prompt 476: a reveal for every draw

Decided by [ADR-230](../adr/ADR-230-a-bag-to-open.md) D6 and D7. Runs beside prompt 474, which makes the bags on `feat/455-a-tower-without-a-top` (pull request #1019). This branch begins on that one; its pull request opens when #1019 is merged.

## Goal

Opening a bag is a moment to look forward to: a screen in the middle that rolls, slows, and shows what was won. The next feature that draws something gets the same screen by handing it a few values.

## Findings

- `app/Carbon.App.Hud/Economy/LuckyWheel/` (`LuckyWheelSpin`, `LuckyWheelShowcase`), `Crafting/Gems/GemMotion` with `CombineMoment`, and `ItemCells/Stage/ThingStageMotion` with `StageMoment` already hold the motion of a spin, of a gem made, and of a thing put on show. Use what fits before writing new curves.
- Item pictures with the frame of their rarity are drawn by the cells in `app/Carbon.App.Hud/ItemCells`.
- `style.ReduceMotion` is asked by every stage.
- Sounds follow the picture through classes such as `LuckyWheelSounds`.

## Decisions already made

- The order: the bag comes up in the middle on a darkened edge (the world stays visible), shakes three times harder and harder, and bursts. One reel for each thing drawn then runs through pictures, slows and stops with a small overshoot, from the left, the best last. Then its light, by rarity: none for common, a soft ring, rays, rays with sparks for the highest. Name and number stand under each.
- It lasts about 2.5 seconds for one thing and at most 4.5 for the most. A press ends the rolling at once and shows everything; a second press, the usual close key or walking away closes it. Left alone it fades after a few seconds.
- With several bags in the hand the next can be opened from the open reveal, and the new one begins at once.
- With reduced motion nothing rolls or shakes: the things fade in.
- Random choice of the pictures that roll past is for the eye alone and uses no world seed.
- A new draw while one is shown waits for it, or ends its rolling when it comes from the same source.

## Tasks

1. `app/`: the reveal as a part of its own in `app/Carbon.App.Hud/Reveal/`, one type for each job: what is shown, the time line (pure, tested without a window), the painter, the sounds. It takes a value with the source picture, the title, the things won and the pictures to roll past. It names no bag, tower or wheel.
2. Wire: `ItemBagOpenedEvent` (`0x5940`) in `contracts/Carbon.Contracts.Items`, leased and bounded, sent by the server when a bag is opened. The gained-item notices of the same opening stay quiet while the reveal tells them.
3. The client hands the event to the reveal.
4. Sounds from what exists in `resources/audio`, one each for shake, burst, tick of the reel, stop, and the stop of a rare thing; new ones only if nothing fits.
5. Pictures: a filmstrip of one opening of a common and one of the rarest draw, in both languages, and the whole at the smallest window and a wide one. Look at them, improve twice. A page `docs/art/reveal.md` shows them and says in a few lines how a feature uses the reveal.

## Tests

- The time line: every reel ends on the thing the server named, in the stated order and within the stated time; a press at any moment ends on the same picture; reduced motion never rolls.
- The pictures rolling past never come after the stop, and an empty list of them still works.
- Drawing a frame of the reveal allocates nothing in steady state.
- The event is sent once for an opening and never for a refused one; the contents are in the hero's bag when it is sent.
- The hero can walk while it is shown, and a press that closes it does not strike in the world.

## Declared paths

`contracts/Carbon.Contracts.Items/**`, `server/Carbon.Application/World/{Actions,Replication,Hosting}/**`, `server/Carbon.Application/Networking/**`, `server/Carbon.Abstractions/**`, `app/Carbon.App.Abstractions/**`, `app/Carbon.App.Hud/{Reveal,Composition,Elements,ItemCells,Common}/**`, `app/Carbon.App.Networking/**`, `app/Carbon.App.Audio/**`, `app/Carbon.App/{Gameplay,Scenes,CaptureHooks}/**`, `resources/audio/**`, `resources/localization/**`, `tools/screenshots/**`, `docs/art/**`, `docs/screenshots/476-a-reveal-for-every-draw/**`, `docs/execution/476-a-reveal-for-every-draw.md`, `tests/**`.

## Out of scope

Moving the lucky wheel or the gems onto the reveal. What a bag holds, and how it is opened on the server: prompt 474.

## Definition of done

- [ ] The tests above pass and fail with their change taken out.
- [ ] `git grep -niE "bag|tower|wheel" -- app/Carbon.App.Hud/Reveal` finds nothing but words in comments that explain why.
- [ ] The pictures are in the pull request in both languages, and `docs/art/reveal.md` shows them.
- [ ] `CI OK` is green.

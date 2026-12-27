# ADR-179: Bodies That Move Well

- **Date**: 2026-12-27
- **Status**: Accepted (by the owner's delegation of prompt 340)
- **Scope**: `desktop/Carbon.Desktop.Rendering` (World/Actors), `desktop/Carbon.Desktop.VectorArt`, `resources/art`. Client presentation only.
- **Amends**: [ADR-063](ADR-063-rig-animation-layering-model.md) D1, D2, D4, D5 and D7

## Context

Figures popped from standing to striding, mirrored in one frame when they turned, slid when their stride did not match
their legs, walked at a chase, and stood like statues while they waited. The motion state of a figure was spread over
`ActorAnimationTracker` and its callers, so each caller answered a different part of how to draw the same body.

## Decision

- **D1 — Builds.** A *build* is what bodies of one shape share: which bones are legs, how they take their weight, and
  their small acts. There are seven: `person`, `giant`, `beast`, `crawler`, `flyer`, `swimmer`, `ooze`
  (`resources/art/builds/*.cvg.json`, listed under `builds` in `catalog.cvg.json`). Every hero and monster rig names one
  with `build`; a missing or unknown word refuses the art with the file's name, for mods too, and so does a bone a build
  mistypes. A villager is a `person`
  without saying so. A build's gestures are additive clips; a rig's own clip of the same name wins. Their offsets scale
  with `designHeight`. No class or switch knows a species.
- **D2 — One answer per figure and frame.** `FigureAnimator` gives the drawn direction, and `Pose` turns what a figure
  is about (`FigureMoment`) into the clip, its time and the layers (`FigureFrame`). Both presenters only draw that;
  mounts and a fallen body ask it for the parts they need. Its memory is parts with one duty each (cross-fade,
  stride, springs, turning, weight, waiting), kept under one id and forgotten together.
- **D3 — Weight.** Setting off sinks one art pixel and leans 5 degrees into the way over 0.12 s; pulling up leans 4
  degrees back over 0.18 s. From the front or back only the dip shows. A giant takes 1.6 times as long and a flyer leans
  without dipping. A turn between east and west passes through one picture from the front (from behind when the new way
  goes up) for 66 ms. A heading keeps its view until it is 8 degrees past the boundary. A strike, a wind-up, work,
  fishing and a hit face at once; aim, light and trail keep the server's answer.
- **D4 — Feet hold.** `strideLength` is set for the patrol pace (0.6 of the speed in `monsters.json`) and scaled by
  drawn height over the height the clip was made for, so a small pet takes small steps. A legged rig covers at most 3.2
  times twice the sweep of its feet in a loop at no more than 2.6 loops a second; the hero keeps its cadence and covers
  at most 4.2 times. Flight, swimming and hopping are judged by eye.
- **D5 — A chase runs.** Above 1.3 times its patrol pace a monster or pet runs (the speed comes from
  `IWorldCombatView.Monsters`); a hero above 1.3 times the walk clip's speed. The frost wolf, thornback boar and shade
  panther have a gallop `run` clip; others walk with stride and leg swing 1.4 times wider and lean.
- **D7 — Waiting.** Each figure breathes up to 12 % faster or slower, by its id. After 4 s standing (a hero 6 s) it
  does one of its build's two small acts, then rests 5 to 11 s; id and clock choose, so neighbours rarely move in the
  same second. A step, a blow or an act ends it within 0.1 s. Villagers and mounts keep what they have.
- **Settings.** Reduce Motion: no weight, no turn picture and no small acts. Low: no small acts.

Layers apply in this order: base clip, cross-fade, leg swing, small act, hurt, sink, springs, lean.

**Why added clips, not one file per species:** a species file repeats what bodies of one shape share and drifts from it;
a clip added to the build's set reaches every species at once.

**Why moods are read, not sent:** whether a figure waits, turns or chases follows from what the client already sees
(position, velocity, what it does), so there is no wire change.

## Alternatives Considered

- **A species table in code** — a new monster would need code; a build word in its rig does not.
- **IK or foot planting** — invisible at 20-30 px and breaks the fixed bone set (ADR-063).
- **Random waits** — captures would differ run to run; id and clock give variety that repeats.

## Consequences

- No wire, server or save change.
- Art that names no build is refused; a mod's monster rig must add `build`.
- No new draw call and no vertex added by a pose: poses move shapes.
- `RigDetailTests` keyframe baselines were re-captured for the retuned walks and the gallops.

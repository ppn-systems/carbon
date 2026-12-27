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
- **D6 — Moods.** A monster's mood is read on the client from what is seen of it (`Sighting`: gait, health, whether it
  strikes, where the nearest living player is) by a pure rule (`Mood`). *Notice* (0.35 s): after half a second of calm in
  view it runs at a player within 400 units, or starts a strike; the head comes up while the legs run on. *Give up*
  (0.7 s): after a second of hunting it goes away from the nearest player for half a second and has not struck for 2.5 s;
  the head shakes once, sinks and stays low until it stands or hunts again. *Weary*: a living monster below 30 % health
  that is not a boss carries head and shoulders low, breathes half as fast again and dips deeper in its step; a strike
  lifts it, and it returns a second later. A weary one shows no give-up, so a fleeing wounded one reads as hurt. There is
  no mood for searching.
- **D7 — Waiting.** Each figure breathes up to 12 % faster or slower, by its id. After 4 s standing (a hero 6 s) it
  does one of its build's two small acts, then rests 5 to 11 s; id and clock choose, so neighbours rarely move in the
  same second. A step, a blow or an act ends it within 0.1 s. Villagers and mounts keep what they have.
- **D8 — A hit moves the body that is hit.** Each build has `hurt_front` and `hurt_back`; the side is where the blow came
  from, known for the hero's own blows and taken as the front otherwise. A monster not in a strike is also shoved away
  from it. The pose peaks at 40 ms, holds to 110 ms and is back at 280 ms, so it is still seen after the white of the hit
  (160 ms). A blow under 5 % of health moves half as far, a boss 40 %, a strike under way 30 %. The legs give way: one
  foot back, an ooze dents on the struck side, a flyer drops and catches itself.
- **D9 — A body falls and lies.** `fallen_front` and `fallen_back`, by the side of the killing blow, replace the sinking
  to a third of its height and the tipped standing picture. A collapse loses its legs first; a topple breaks at the
  knees and gathers speed. The body is seen from the side, keeps its size and lies with its limbs spread;
  `BodySettling` rests the trunk or head in the middle of the
  contact shadow (a limb or a tail may lie a little lower; auras, capes and floating bits hold nothing up) and centres it, so one gesture serves every rig of a build.
  A person's weapon lies on the ground line past the head, and the headgear turns about the head's pivot so that a head
  thrown back keeps its hat. Splat
  and dissolve are unchanged, and so is every moment of the death timeline.
- **D10 — A pet is glad.** `glad` (0.9 s, two hops) when the player's own pet is fed or gains a level, and when a fight it
  took part in is over while it stands. At most once in 20 s; a step ends it. A level gives the pet a new body, so the
  gladness waits for the body the pet view names. `PetSettling` decides it from the view; the pet session is unchanged.
- **D11 — Settings.** Reduce Motion: no weight, turn picture, small acts, notice, give-up or glad; a hit bends the body
  without a shove, and a killed one stays as it was struck. Weariness is a stance and stays. Low: no small acts.
  Reduce Flashes changes none of this.

Layers apply in this order: base clip, cross-fade, leg swing, small act, weary stance, mood, sink, hurt, springs, lean,
jump, fall. In the side view the hurt, stance, mood and fall gestures turn a leg about the leg drawn there
(`SideJoints`): a rig has one pivot a bone, and a flung far leg of a beast would otherwise leave its body.

**Why added clips, not one file per species:** a species file repeats what bodies of one shape share and drifts from it;
a clip added to the build's set reaches every species at once.

**Why moods are read, not sent:** whether a figure waits, turns, chases, has noticed or gives up follows from what the
client already sees (position, velocity, health, what it does), so there is no wire change. The server's intent is not
told: a mood is what a watcher could tell, and a wrong guess costs a gesture and nothing else.

**Why one fall a build, not a ragdoll:** an authored pose reads in solid black at 20 px and draws no vertex more.

## Alternatives Considered

- **A species table in code** — a new monster would need code; a build word in its rig does not.
- **IK or foot planting** — invisible at 20-30 px and breaks the fixed bone set (ADR-063).
- **Random waits** — captures would differ run to run; id and clock give variety that repeats.

## Consequences

- No wire, server or save change.
- Art that names no build is refused; a mod's monster rig must add `build`.
- No new draw call and no vertex added by a pose: poses move shapes.
  Measured with part 2: the draws and bytes a frame of the four smoke scenes are those of before it, and composing and
  drawing 60 moving figures takes the same 0.3 to 0.4 ms (median, software renderer).
- A mod's build needs the eight gestures `hurt_front`, `hurt_back`, `fallen_front`, `fallen_back`, `notice`, `give_up`,
  `weary` and `glad`, or the art is refused. A rig's own `hurt` clip is no longer read.
- `RigDetailTests` keyframe baselines were re-captured for the retuned walks and the gallops.

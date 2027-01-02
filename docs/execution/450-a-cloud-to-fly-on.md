# 450 — Whoever flies rides a cloud

> **Type:** feat
> **Scope:** `app/rendering`
> **Depends on:** none. Runs beside 443, 444 and 446 to 449.
> **Declared paths:**
> - `app/Carbon.App.Rendering/**`
> - `tools/screenshots/**`
> - `tests/desktop/**`
> - `docs/art/look.md`, `docs/art/character-bodies.md`
> - `docs/screenshots/450-a-cloud-to-fly-on/**`

## Context

The owner: flying looks like walking on air. A flyer (ADR-078, double press of the jump key in creative mode) shall ride a small cloud under the feet instead.

## Findings

- Verified: `LocalActorPresenter` keeps the clip that `ActorClipResolver.ResolveCharacterClip` gives while `isFlying`, so a moving flyer plays the walk clip; `FigureAnimator` only leans it (`moment.Flying`, 0.09) and leaves the legs swinging. Nothing is drawn under the feet but the shadow.
- Verified: a flyer stands at the constant height `CreativeColliders.FlightVisualHeight` (14), with a bob added in `ActorFooting.TryLocal`.
- Verified: the server sends `VisualHeight` of every player, so a flyer arrives as a `RemoteEntityView.JumpHeight` of exactly that constant. `RemoteFigurePresenter` takes it for a jump that never lands. A real jump is an arc to 26 and does not rest at any height.
- Verified: clouds of the sky are painted in cells (`World/Sky/Clouds`: `CloudCluster`, `CloudBase`, `CloudTones`), with the rules of `docs/art/look.md`, "A cloud's base".

## Tasks

1. **The pose.** A flyer stands on the cloud: the idle clip with a lean into the movement that grows with the speed, and no walking legs. Acts, blows, eating and casting keep their clips over it, with the legs standing.
2. **The cloud.** A puff in the art pixels of the figures, a little wider than the stance, scalloped below, lit from the upper left as every cloud here. The soles sink a pixel or two into its top: a part is drawn behind the figure and a lip in front of the feet. It bobs with the figure, and the shadow on the ground is the cloud's.
   Added by the owner while it ran ("make the cloud prettier and give it more animation"):
   - A cloud with volume: several overlapping puffs of different sizes, at least four tones (a bright rim at the upper left, lit body, shade, deep shade under the base), a clear silhouette and curled ends, in the manner of the cloud a hero of legend rides. Different from a flat disc at first sight.
   - It takes the light of the place: cooler by night, warm at dusk, as the sky's clouds do.
   - A few variants of the shape, chosen per figure, so that two flyers side by side do not look stamped.
3. **Its motion.** It gathers from a few wisps when flight starts and comes apart into them when it ends. In flight it stretches against the direction of travel, lags a little on a turn and leaves a few wisps that fade; standing still, it breathes slowly.
   Added by the owner, each with its own named lengths:
   - Take-off: wisps spiral in, the cloud swells under the feet a little too far and settles, and a soft ring of mist runs out over the ground. The figure dips and rises with it.
   - Hover: the puffs swell and sink one after another, and a small curl turns slowly at the ends.
   - Flight: the front rounds up, the back draws out into a tail of two or three curling streams, and small puffs break off, shrink and fade. At sprint speed the tail is longer and there are more of them.
   - A turn: the cloud banks and swings round behind the figure with a little overshoot. A stop: the tail catches up and bumps gently into the cloud.
   - The figure: knees give a little on take-off and landing, hair and cape follow the wind of the flight, arms a little out for balance at speed.
   - Landing: the cloud flattens under the feet and bursts into a few puffs that roll away and fade.
   - From the coordinator on the first pictures: put the addition into motion and depth rather than size. Puffs roll slowly over each other, a brighter rim on the lit side, a puff on a sharp turn, on a stop and on landing, a softer stretch at full speed; gathering and parting keep their blue underside, so they show on snow; at night the cloud keeps a little of the moon.
   - `ReduceMotion` and `Low` stay as task 5 says. Everything stays in the art pixels of the figures and within the allocation test; the cloud never hides the legs above the ankle or makes the hero hard to read in a fight.
4. **Everybody.** Another player who flies is drawn the same way. Flight of a remote player is read from the height that rests at `FlightVisualHeight`, in one named place; a jump never shows a cloud, not for one frame, and a flyer never shows the tuck of a jump.
5. **Settings.** `ReduceMotion`: a still cloud that fades in and out, with no wisps and no stretch. `Low`: fewer cells and no wisps.
6. Tests for tasks 1, 4 and 5, for the start and end of the cloud, and for no allocation while several flyers are drawn. A capture or sheet of a hero and a remote player flying, still and in all eight directions, by day, by night and over water. Describe the cloud in `docs/art/look.md`.

## Constraints

- Drawing only: speed, height, collision, the server and the wire stay as they are. No new bit, field or packet.
- Look at the captures before you call it done. The feet must touch the cloud in every direction, for each race, and the cloud must read as a cloud at the resting zoom on grass, on snow and by night.
- Wrong results to avoid: a white ellipse, a cloud drawn over the knees, a cloud that stays behind after landing, death or a change of world, and one under a rider, a sailor or somebody who looks on.
- The state of the motion is bounded, kept per figure as the tracks beside it are, and freed when the figure is gone.
- Every length, time and colour has a name in one place. Use the cloud tones and cells there are before you make new ones.
- Nothing is made for other kinds of flight that do not exist.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] A test shows that no flyer, own or remote, moving or still, gets the walk clip or swinging legs, and that it fails when task 1 is reverted.
- [ ] A test runs a whole remote jump at several frame rates without a cloud, and a remote flight with one from start to end.
- [ ] The captures are in `docs/screenshots/450-a-cloud-to-fly-on/` and the PR shows them, before and after.
- [ ] The allocation test passes, and every Verification command ends with 0 warnings and 0 errors.

## Verification

Run one `dotnet` command at a time.

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Sounds, flight outside creative mode, clouds to collect or buy.
- The flight between worlds and the clouds of the sky.

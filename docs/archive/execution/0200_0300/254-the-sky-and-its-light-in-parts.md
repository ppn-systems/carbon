# 254 — The sky and its light, in parts

> **Type:** refactor
> **Scope:** desktop
> **Depends on:** 212
> **ADR:** none (ADR-051, ADR-068 and ADR-111 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/**`
> - `desktop/Carbon.Desktop.Rendering/World/WorldLightingPass.cs`
> - `desktop/Carbon.Desktop.Rendering/World/WorldEffectsPass.cs`
> - `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer.cs` (its calls into the sky only)
> - `desktop/Carbon.Desktop.Rendering/World/SkyCloudRenderer.cs` (its calls into the sky only)
> - `tests/desktop/Carbon.Desktop.Tests/**`

## Context

`Atmosphere` (730 lines) is what every pass of the world asks when it wants to know anything about the sky, and it also draws a good part of it. In one class stand:

- the hour and its advance, the animation clock;
- what the server said last about weather, moon and night event;
- the rule that turns hour, moon, event, rain, thunder and night vision into the light of the scene: keyframes, colours, thresholds;
- the targets of that rule and their easing (eight pairs of fields `_targetX` and `X`, eased and snapped by hand in two places);
- the thunderstorm: when it flashes and how the flash dies;
- which player settings weaken it (`ReduceFlashes`, `ReduceMotion`), set from outside, and `_rich`, set as a side effect of `DrawGroundLife` and read by two other draw calls that must come after it;
- the drawing: cloud shadows, the ambient rectangle, the quads of lights in two strengths, the life on the ground, rain, snow and splashes, the flash, the wilds;
- the hero's lantern, twice: `CollectPlayerLantern` without a profile is called by tests or by nobody.

Nobody can test the rule of the light without the clocks and the drawing, and `DrawOverlay` takes a `player` it throws away.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, the rule of the light is a pure function.** Hour, moon, event, rain, thunder, night vision and kind of world go in; one value with ambient light, light under a clear sky, night depth, moon, blood moon, warning, rain and thunder comes out. The dungeon is one case of it, not a branch of the update. The colours and keyframes stand beside it and nowhere else.
- **D2, that value eases as a whole.** One operation eases the shown value toward the wanted one, one takes it over at once; the eight pairs of fields go. The quicker rise of the light during a flash stays as it is.
- **D3, the parts.** The clock of the day, the thunderstorm, the sky as the scene reads it (shown light, gloom, darkness, depth, tint, strike), the quads of the lamps, the hero's lantern, and what lives and falls in the sky (ground, overhead, cloud shadows) are classes of their own. A pass takes the part it asks and not the whole.
- **D4, no order hidden in a field.** Quality and the player's settings reach each draw call as an argument or through one value made once per frame; no draw call leaves something for a later one.
- **D5, no name `Atmosphere` for a rest.** If a class remains that only composes the parts for the scene renderer, it holds no rule and forwards nothing that a pass can ask the part itself.
- **D6, the picture stays the same to the last pixel.** Values, order of draw calls, number of draw calls, vertices.

## Tasks

1. Before the split, on the old code: a table test of the light over 24 hours × the moon phases × clear, rain, thunder × event none, warning, active × night vision × dungeon, written as a fingerprint; a test of easing over 200 uneven frames with changes of weather in between; one of the lightning's times over ten minutes. They must pass before and after with the same numbers.
2. D1 and D2, then the thunderstorm and the clock.
3. The drawing parts and the callers (D3, D4). Unused parameters and overloads that only tests call go; tests ask the part they mean.
4. Captures before and after at noon, dusk, full moon, new moon, rain at night, thunder, snow, a blood moon and in a dungeon, High and Low, compared pixel by pixel. Where a scenario moves by itself, compare a still one (`StillWorld`) or say why not.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; a class takes in its constructor only what it calls; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- No allocation per frame, no new draw call; `CARBON_FRAME_STATS=600` before and after for noon and for rain at night: CPU p50 not more than 2 % higher.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type touched under `Atmospherics/` has more than 250 lines.
- [ ] The fingerprints of task 1 did not change.
- [ ] The pull request shows types and lines before and after, the frame figures, the result of the pixel comparison and what was not run.
- [ ] No existing assertion got weaker; the pull request lists each changed test with its reason.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- A different look of sky, light or weather; `SkyCloudRenderer` itself (prompt 249 replaces it); the server's weather. Faults you find: list them in the pull request, do not repair them.

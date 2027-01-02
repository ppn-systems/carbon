# 488 — Firelight that keeps its colour

> **Type:** fix
> **Scope:** app/rendering
> **Depends on:** none. Prompts 460 to 492 run beside this one; put new tests in new files where you can.
> **Declared paths:**
> - `app/Carbon.App.Rendering/PostProcessing/**`
> - `app/Carbon.App.Rendering/Atmospherics/LampQuads.cs`
> - `docs/adr/ADR-041-world-light-map-and-single-post-pass.md`
> - `docs/screenshots/488-firelight-that-keeps-its-colour/**`
> - `tests/desktop/Carbon.Desktop.Tests/FireLightTests.cs`
> - `tests/desktop/Carbon.Desktop.Tests/Recorded/postpass.txt`
> - `tests/desktop/Carbon.Desktop.Tests/LightHue*Tests.cs`
> - `docs/execution/488-firelight-that-keeps-its-colour.md`

## Context

Where two or three fires overlap, the ground at night turns into a flat yellow sheet with a greenish white patch (`docs/screenshots/908/inn_peaks_night.png`). A porch with torches should look warm.

## Findings

- Verified: `WorldLightingPass.Draw` adds all lights into a map that stores half the light, so each channel clips at 2.0 by itself. One full lamp reaches about 1.4 (`LampQuads.LampShare` 0.70): two clip red first, then green, and the hue drifts.
- Verified: the shoulder of `CompositeShader` works on luminance after that clip and keeps the wrong hue.
- Verified: `overbright()` reads the same map, and today's clip limits the bloom.

## Tasks

1. Give the map headroom through one scale shared by the lamp quads, the clear colour and the shader.
2. Limit light by its strongest channel with the hue kept, beginning no lower than the highest light one full lamp reaches, for the bloom too.
3. Clear the map to black and add the ambient in the shader, as more headroom would store a dark ambient too coarsely.
4. Tests: two torches and a campfire on grey paving keep the red to green ratio of one fire within a few percent; night paving is never brighter than the same at noon; far from a light but with the map in use the ambient of the underworld gives the same pixels as before.
5. Before and after pictures of the inn on the peaks and on the mesa at night, a home with three fires, and a mine. Look at them at full size against `docs/art/look.md`.

## Constraints

- No new pass or draw call, no float target (ADR-041). `LampShare` stays, as `WorldLightingPass.LampFalloff` divides by it.
- One light alone may change by at most 2/255. Nothing gets brighter anywhere, the underworld least of all.
- If gradients band in the dark, use less headroom.
- A dated note in ADR-041.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The pictures are in the PR and show warm light without a white or green patch.
- [ ] Each new test fails when its change is taken out.
- [ ] `CI OK` is green.

## Verification

```bash
dotnet test tests/desktop/Carbon.Desktop.Tests -c Release --filter "FullyQualifiedName~FireLight"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- `Composition/**`, `StationLights`, `World/**`, the Low preset, the art of flames.

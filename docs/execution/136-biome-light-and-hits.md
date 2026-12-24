# 136 — Biomes differ in light and air, hits look like what they strike

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/**`
> - `desktop/**`
> - `resources/art/monsters/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

All biomes share one light, every monster bleeds the same, and only the own hits are seen.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Findings

- **Reduce Flashes does not affect the thunderstorm lightning.** Verified by reading: Atmosphere.cs sets the flash to 0.85 every 4.2-9 s during Thunder. It drives the ambient jump and a full-screen rectangle with alpha up to about 98. ScaleFlash is used only in WorldActorRenderer.cs and :367. The label is 'Reduce Flashes' (en.ini [combat_feel]), although the ImpactFeelOptions doc comment speaks only of hit flashes. The claim about large VFX sheets is unproven, and menu motion is a separate feature.
  Fix to start from: Give Atmosphere the ReduceFlashes flag (from WorldSceneRenderer's Feel). When it is on, scale _lightningFlash with ScaleFlash for both the overlay and the ambient. Leave the VFX and menu-motion work out.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

Client only, no wire change, no ADR. Three parts, each with captures before and after and frame figures as docs/art/graphics-quality.md asks. Limits: at most +0.3 ms per frame on the reference scene, no allocation, no extra full-screen pass.

Part 1, biomes.
- A table per biome group multiplies the result of TimeOfDayGrading: gain, lift, saturation, ambient tint, haze colour and density. Values stay subtle: gain within 0.92 to 1.08, saturation within 0.85 to 1.12.
- Swamp: green, desaturated, ground haze from 04:00 to 08:00 and at night. Desert and mesa: warm, light heat haze at noon. Tundra and alpine: cold blue, higher gain. Ashland: red-brown, dark, ember haze. Forest: deep green. Plains: neutral, the reference.
- Cross-fade over about 2 s with the same border smoothing the audio uses, so walking along a border does not flicker.
- Haze is drifting soft quads in the existing geometry batch, at most 40 on screen, drawn below actors. It never hides monsters, loot or telegraphs: maximum opacity 0.18.
- Forest and plains get a light particle layer (leaves, pollen) from the existing pool. Night stays as dark as ADR-068 sets it.
- Test: every BiomeKind has an entry and values are inside the limits.

Part 2, hits.
- Add ImpactMaterial Bone, Slime, Spectral, Ember, Chitin beside Flesh, Wood and Stone (golems use Stone, treants Wood). Set it by a field in the monster art file; a test requires it for every monster.
- ImpactPresenter.cs spawns particles only for the local attacker. Add a burst at half size when others hit a monster, without hit-stop, shake or flash, at most 8 a frame and only on screen.
- A kill throws 1.6x of the same material and leaves a stain for 6 s, at most 24 stains, oldest replaced. No blood colour change: keep the present Flesh palette.
- Respect 'reduce flashes' and graphics quality (Low: no allies' bursts, no stains).

Part 3, lightning.
- On a landed strike, raise the ambient light for 120 ms, at most +35%, less with distance and none beyond 40 tiles, at most once in 1.5 s. Camera shake within 12 tiles through TraumaShake (0.35 at the strike, falling to 0).
- 'Reduce flashes' turns the brightening off; the screen shake setting scales the shake.
- Thunder sounds are in sound-voice.

## Tasks

1. Fix every finding at its cause. If one turns out wrong, prove it in the PR with path and line instead.
2. Build every part of the decisions, in their order.
3. Update the documents that describe the changed behaviour, and both languages for each new text.

## Constraints

- No path, field or fallback stays for older versions, saves or configs.
- Server-only data (drop rates, spawn tables, the gameplay secret) never reaches a client.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.

## Definition of done

- [ ] Each finding has a test that fails without its fix, or a proof that it cannot happen.
- [ ] Each rule and limit in the decisions has a test that fails when it is broken; what no test can show (look, sound) is described with captures or figures.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Sounds (prompt 130), name plates and corpses (prompt 120).

# 130 — Creatures, thunder and danger can be heard

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Audio/**`
> - `desktop/Carbon.Desktop.Hud/Banners/**`
> - `desktop/**`
> - `resources/audio/**`
> - `tools/audio/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

Fights and storms are nearly silent, and music restarts at every biome edge.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Findings

- **Music and ambience restart and switch at every biome edge and river.** Verified by reading: WorldSoundProbe.cs takes the single tile under the hero, and WorldSoundDirector.UpdateBeds switches the same frame with no hold. StreamDeck.Play compares only the active cue. On A, B, A it calls StopLane on the fading A lane and reopens the file from the start. ShallowWater maps to amb_beach and temperate music (WorldSoundCues.cs), and inland water takes that biome (HydrologyStage SetWater). Exploration music changes only between biome groups, not at every biome edge.
  Fix to start from: In UpdateBeds, require a new biome to hold for about 2 s before changing the exploration music and ambience, and ignore ShallowWater while the last land biome is known and the hero is not at sea. Reviving a still-fading lane in StreamDeck is a small second step.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

Client only, no wire change, no ADR.

Creature families: beast, undead, slime, insect, stone, flying, humanoid, caster/spirit. One table maps every monster archetype to a family; a test fails when a monster in monsters.json has no family.

Clips: per family one windup, one strike, two hurt and one death, synthesised in tools/audio/build_audio_assets.py and mastered like the rest, mono, under 1.2 s. Bosses use their family pitched down plus the existing boss cues. Keep the added size under 3 MB.

Director (WorldSoundDirector.UpdateRemotes):
- Detect the edge of RemoteEntityView.Attack phase (none to windup, windup to release) and of AttackAnimRemaining for other players.
- Fixed arrays keyed by network id, as the projectile tracking does; no allocation.
- Limits: at most 6 creature voices at once, nearest first; 250 ms between voices of the same actor; nothing beyond the present hearing range.
- Do not play the sounds of actors already mid-attack when they first come into view.
- Fix OnImpact: when the one hit is another player, play a player hurt sound, not combat_monster_hurt.

Thunder: 2 near cracks and 1 distant roll. Play on each landed strike, delayed by distance (1 s per 20 tiles, capped at 3 s) and quieter with distance. Within 12 tiles use the crack. This replaces combat_projectile_impact at line 271. The sky flash and camera shake belong to visual-atmosphere.

Low health: starts below 25% health, stops above 30%, on death and in menus. The red edge pulses once a second, twice a second below 10%. The heartbeat loop follows the same rate; music and ambience go down by 4 dB. With 'reduce flashes' on, the edge is steady and faint. Hit, blind, poison and slow vignettes keep priority.

Tests: director tests for each edge, the cooldown, the voice limit, the heartbeat thresholds. Update docs/audio.md. State in the PR that nobody listened to the clips, and attach loudness and spectrum figures instead.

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

- Lightning light and shake (prompt 136).

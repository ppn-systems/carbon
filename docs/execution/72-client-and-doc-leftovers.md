# 72 — Fix the fallen pose in rifts, long names beside titles, the skill tooltip and stale docs

> **Type:** fix
> **Scope:** `desktop/hud`, `docs`
> **Depends on:** none; 76 and 78 refactor other client files in parallel
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/**`, `desktop/Carbon.Desktop.Networking/Commerce/RiftSession.cs`, `desktop/Carbon.Desktop.Abstractions/World/**`
> - `desktop/Carbon.Desktop.Hud/Targeting/**`, `desktop/Carbon.Desktop.Hud/Character/**`, `desktop/Carbon.Desktop.Hud/Tooltips/**`
> - `resources/localization/*.ini`
> - `docs/economy.md`, `docs/villages-and-traders.md`, `docs/rifts.md`, `docs/achievements.md`
> - `tools/screenshots/**`, `docs/screenshots/**`
> - `tests/desktop/**`

## Context

Small client defects left from the last features, and two documents that no longer match the game.

## Findings

- Verified: `WorldActorRenderer` plays the downed clip for the local player only when `LocalDeath` is set. A death in a rift sends no death screen, so the own character stands while `RiftView.DownMask` says it is down.
- Verified: `PlayerTargetWidget.FitTitle` gives the title what is left beside the name; a name of 20 wide letters leaves nothing.
- Verified: `SkillTooltipBuilder` still builds the older tooltip look, while item tooltips use the night glass style.
- Suspected: `docs/villages-and-traders.md` misses item 385 in the wandering trader's wares, and hours per tier in `docs/economy.md` differ from what `GearEconomyTests` computes today.

## Tasks

1. The own character lies down in a rift while it waits to be raised, and stands again when raised, also after a reconnect.
2. A title is always readable on the target frame and the player card, whatever the name, at 1280x720.
3. Skill tooltips use the same style, order and spacing as item tooltips, in the skill window and in the skill bar.
4. Both documents state what config and tests give today.
5. Tests for the pose state and the title layout, and real client captures in Vietnamese of the pose, a long name with a title, and a skill tooltip.

## Constraints

- No per-frame allocation: no capturing lambda and no string built each frame.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests pass, and the PR says which was seen failing without the change.
- [ ] The PR shows the three captures.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Changing `HudOverlayRenderer`, `HudInput` or `MultiplayerSession` (prompts 76 and 78).

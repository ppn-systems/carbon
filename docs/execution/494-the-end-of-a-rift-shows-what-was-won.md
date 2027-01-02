# 494 — The end of a rift shows what was won

> **Type:** feat
> **Scope:** app/hud
> **Depends on:** none. Prompts 460 to 495 run beside this one; put new tests in new files where you can.
> **Declared paths:**
> - `app/Carbon.App.Hud/Activities/Rift/**`
> - `resources/localization/en.ini`, `resources/localization/vi.ini` (lines `rift.*` only)
> - `tests/desktop/Carbon.Desktop.Tests/Rift*Tests.cs`
> - `docs/screenshots/gameplay/rift-result.png`
> - `docs/screenshots/494-the-end-of-a-rift-shows-what-was-won/**`
> - `docs/execution/494-the-end-of-a-rift-shows-what-was-won.md`

## Context

Clearing a rift is its reward moment, and the window that tells it is a large dark sheet with two short lines and a button (`docs/screenshots/gameplay/rift-result.png`).

## Findings

- Verified: `RiftWindowLayout` keeps its panel of 520 by 440 for the result; `RiftModalWidget.DrawResult` draws a heading, one line, one row of rewards and the button.
- Verified: at the end `RiftView` still holds the tier, the modifiers and the members of the run, as `RiftSession.Apply` changes only the end reason and the rewards.
- Verified: `BestTier` and `RewardsToday` are not refreshed at `Ended`. They are the values from before the run, so `Tier > BestTier` says "new best", and only when `HasProgress` is true. How many rewards are left today is not known: do not show it.

## Tasks

1. A page of its own for the result: the sign of the rift, the tier, "new best" when it is one, the two modifiers beaten, the rewards as cells with their names and counts, the company, the button. The panel is only as tall as its content.
2. The rewards arrive one after another, never all at once: each is a moment of its own. A key or a click shows the rest at once. Use the easing and the timing the HUD already has; with reduced motion they stand there from the start.
3. A run that failed keeps its plain page: the reason, "nothing lost", the button, in a panel that fits.
4. Push still pictures first, with `[skip ci]`, and send the coordinator their names before you animate: a clear with two items and gold, a new best, rewards mailed, a clear without a reward, a failed run, for one member and for five.
5. Tests: no gap over 40 px and nothing overlapping for 0, 1 and 2 items, with and without gold, mailed or not, for 1 to 5 members, in both languages; "new best" only when it is known; the cells' order and the skip; nothing allocated per frame.

## Constraints

- Follow `docs/art/hud-ui.md` and `docs/art/look.md`: the HUD's own panel, buttons and tones. No glow, no new colour, no new sound.
- The client shows what the server sent and works out no reward.
- No change of the wire or of `RiftView`.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The pictures are in the PR, looked at in full size against the two art documents.
- [ ] `docs/screenshots/gameplay/rift-result.png` is taken again with the scenario `rift_result`.
- [ ] Each new test fails when its change is taken out.
- [ ] `CI OK` is green.

## Verification

```bash
dotnet test tests/desktop/Carbon.Desktop.Tests -c Release --filter "FullyQualifiedName~Rift"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- The reveal window of the tower's pouch (ADR-230), the offer, the run card, balance.

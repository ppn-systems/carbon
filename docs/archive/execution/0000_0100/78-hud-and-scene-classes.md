# 78 — Split the HUD hub and the large scenes by responsibility

> **Type:** refactor
> **Scope:** `desktop/hud`, `desktop/scenes`
> **Depends on:** none; 72 edits single widgets and 76 the session in parallel
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/**` except `Targeting/**`, `Character/**` and `Tooltips/**`
> - `desktop/Carbon.Desktop/**`
> - `desktop/Carbon.Desktop.Abstractions/**`
> - `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer.cs` and new files beside it
> - `tests/desktop/**`, `tests/architecture/**`

## Context

ADR-111 D1, D3, D6 and D7 decide the shape; read it first. Every new window today adds a case to `HudOverlayRenderer`, `HudInput`, `HudModalDispatcher`, `HudUiState` and `WorldGameplayScene`: five places for one feature, so neither the single responsibility nor the open/closed principle holds.

## Findings

- Verified: `HudOverlayRenderer` (1,284 lines) switches over `HudElement` in separate skin, geometry and text passes. A `case` that fell through there once drew the death veil over every world.
- Verified: `HudInput` is 6 partial files with 2,176 lines, `WorldGameplayScene` 1,071, `WorldSceneRenderer` 1,044, `SingleplayerWorldScene` 1,086, `ServerJoinScene` 1,193, `LuckyWheelModalWidget` 1,269.

## Tasks

1. A HUD element or window is added in one place: it brings its own drawing for each pass, its pointer and key handling and its open state, and is registered once. `HudComposition` keeps the order.
2. `HudOverlayRenderer` and `HudInput` lose their per-feature switches and partial files.
3. The scenes and the widget listed above are split where they hold several responsibilities; leave a long file that does one thing.
4. A test proves that every element is registered once, is drawn in the order of `HudComposition`, and that no pass falls through to another.

## Constraints

- No behaviour change (ADR-111 D7): the same packets in the same order, the same saved records, the same tick order, no new lock and no new allocation in the tick or frame. A defect found on the way is listed in the PR, not fixed in it.
- Wrong result: a new class that receives `AuthoritativeWorld`, `WorldDirectory` or `MultiplayerSession` or `HudOverlayRenderer`, or a wide interface that mirrors one of them, and reaches back through it. That moves text, not responsibility.
- One commit per extracted feature, each building with its tests green, so the review can follow it. Move code first and change it only where the new boundary needs it.
- Draw order, batch flushes and draw calls stay as they are. Pixels stay as they are: compare captures of the main HUD and of at least twelve windows before and after, and explain any difference.
- No reflection and no per-frame allocation: registration is explicit (Native AOT).
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The PR names the places a new window touches before and after.
- [ ] The PR has a table of class and lines before and after, and the result of the capture comparison.
- [ ] The frame test shows no allocation, as before.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New looks, new windows, keyboard changes.

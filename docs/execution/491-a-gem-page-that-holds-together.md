# 491 — A gem page that holds together

> **Type:** feat
> **Scope:** app/hud
> **Depends on:** none. Prompts 460 to 492 run beside this one; put new tests in new files where you can.
> **Declared paths:**
> - `app/Carbon.App.Hud/Crafting/Gems/**`
> - `app/Carbon.App.Hud/Crafting/Drilling/DrillPaneView.cs`
> - `app/Carbon.App/Gameplay/Automation/ForgeDrillAutomation.cs`
> - `tools/screenshots/Carbon.ScreenshotTool/Drivers/CombineCaptureDriver.cs`
> - `docs/screenshots/491-a-gem-page-that-holds-together/**`
> - `tests/desktop/Carbon.Desktop.Tests/ForgeWindowPlaces.cs`
> - `tests/desktop/Carbon.Desktop.Tests/ForgeWindowRecordTests.cs`
> - `tests/desktop/Carbon.Desktop.Tests/MakingWindowTextTests.cs`
> - `tests/desktop/Carbon.Desktop.Tests/WindowFocusControlsTests.cs`
> - `tests/desktop/Carbon.Desktop.Tests/ChangedControlTests.cs`
> - `tests/desktop/Carbon.Desktop.Tests/GemShelf*Tests.cs`
> - `docs/execution/491-a-gem-page-that-holds-together.md`

## Context

The Gems and Combine tabs look scattered: words begin at different left edges with wide gaps (`docs/screenshots/998/sheet_en_1920x1080.png`). The owner judges screens strictly.

## Findings

- Verified: in `SocketLayout`, `KindWordRect` starts after a fixed six columns and `EffectRect` after a fixed five levels, whatever is carried, so their left edges can never meet.
- Verified: on Combine the levels are centred over a title that stands left, and the arrow is tiny. `DrillPaneView` uses the same layout.

## Tasks

1. All words of the shelf share one left edge; rows follow what the bag holds (`CombineBag`); the Combine button stands beside the shelf.
2. Combine: title and levels on one line, and an arrow one sees at once from which gems to which.
3. Tests for 1, 2 and 12 kinds: one left edge, at most 24 px from the last cell to its words, nothing overlaps or leaves the page; the longest texts fit in both languages.
4. Pictures at 960 by 540 and 1920 by 1080, both languages, before and after. Improve twice, push with `[skip ci]` and send the coordinator their names; go on without waiting.

## Constraints

- Follow `docs/art/hud-ui.md` and `docs/art/look.md`. No change of rules, prices or requests.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] With one gem and with twelve the page reads at a glance, as the pictures show.
- [ ] Each new test fails when its change is taken out.
- [ ] `CI OK` is green.

## Verification

```bash
dotnet test tests/desktop/Carbon.Desktop.Tests -c Release --filter "FullyQualifiedName~ForgeWindowRecord"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- The other tabs of the forge, the art of gems.

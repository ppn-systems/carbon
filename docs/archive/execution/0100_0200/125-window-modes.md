# 125 — Fullscreen, borderless, frame cap and a remembered window

> **Type:** feat
> **Scope:** `graphics`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `graphics/Carbon.Graphics.Windowing/**`
> - `desktop/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

The game cannot fill the screen and forgets its size.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

No ADR: no new dependency and no wire change.

Part 1, window.
- Add a runtime display-mode setter to IGameWindow/GameWindow. Modes: Windowed (default 1280x720), Borderless (covers the whole current monitor, not a maximised window as today), Fullscreen.
- F11 and Alt+Enter toggle between Windowed and the last full mode.
- Settings rows: Window mode, VSync on/off, frame cap (60, 120, 144, unlimited; used only with VSync off).
- settings.ini stores the mode and the last windowed size, clamped to the monitor and at least 960x540. CARBON_WINDOW_SIZE overrides both, because the screenshot tool uses it.
- After a change, framebuffers, UI scale and mouse coordinates must be right. Test the settings round trip and the mode decision without a real window.

## Tasks

1. Build every part of the decisions, in their order.
2. Update the documents that describe the changed behaviour, and both languages for each new text.

## Constraints

- No path, field or fallback stays for older versions, saves or configs.
- Server-only data (drop rates, spawn tables, the gameplay secret) never reaches a client.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.

## Definition of done

- [ ] Each rule and limit in the decisions has a test that fails when it is broken; what no test can show (look, sound) is described with captures or figures.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Key rebinding (prompt 126), gamepad.

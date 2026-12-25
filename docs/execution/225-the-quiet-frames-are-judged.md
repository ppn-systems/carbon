# 225 — The frame guard judges the quiet frames

> **Type:** test
> **Scope:** tools
> **Depends on:** 189
> **ADR:** none
> **Declared paths:**
> - `tools/screenshots/check_frame_stats.py`
> - `tools/screenshots/frame-budgets.json`
> - `tools/screenshots/smoke_scenes.txt`
> - `tools/screenshots/README.md`

## Context

`check_frame_stats.py` judges the last full window of 120 frames. Whether a scene stays inside its 200 bytes per frame depends on when something happens once. The run of master 77d3d8a5 (51723128294) failed with 513 bytes in `lush_plains`, and nothing in that merge touches the client. The figures of the two windows after the loading one:

| Run | lush_plains | smoke_night |
|---|---|---|
| 51716165496 | 510, 128 | 189, 96 |
| 51718766985 | 528, 198 | 67, 0 |
| 51720925059 | 531, 178 | 510, 114 |
| 51721979914 | 516, 121 | 83, 0 |
| 51723128294 | 207, **513** | 509, 109 |

One event of about 61 kB falls into the second window or into the third. `smoke_fight` has one of about 2.7 MB in one of its windows. An allocation that every frame makes stands in every window; an event stands in one.

Every open pull request can fail by this, so this prompt is small and goes first.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- Bytes: the quietest full window of the world scene counts, without the first one, which holds the loading. Draw calls and vertices: the last window, as today.
- At least four windows must stand after the first; fewer is a failure with a message of its own, so that nobody shortens a scene without noticing. `CARBON_FRAME_STATS` of the four scenes goes up as far as that needs, and no further.
- The budgets for bytes are measured again: the highest of ten runs on this rule plus a fifth, rounded up to the next ten, and never above today's 200. The others stay.
- The self-test covers: one loud window among quiet ones passes; an allocation in every window fails; a loud first window is ignored; too few windows fail.
- The README says the rule in at most four sentences.

## Tasks

1. The self-test cases, red on the old rule, then the rule.
2. Ten runs of `smoke.sh`, the budgets, a table of the figures in the pull request.
3. Find the source of the event of 61 kB (`lush_plains` and `smoke_night`, High, not at Low) and of the 2.7 MB in `smoke_fight` by measuring, name file and method in the pull request, and change nothing there. Stop after half an hour if it does not show itself.

## Constraints

- The job "Debug build and drawn frame" takes at most 30 seconds longer than today; say the figure.
- Zero warnings, no new dependency.
- Stay strictly inside `Declared paths`.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The self-test cases were red on the old rule; the pull request shows the messages.
- [ ] A closure captured per frame in the world scene (put in for the try, not committed) makes the check fail.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
python3 -I tools/screenshots/check_frame_stats.py --self-test
tools/screenshots/smoke.sh artifacts/smoke
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

The full gate need not run: no code of the game changes.

## Out of scope

- Fixing the two sources; the coordinator places that.
- `capture.sh` and `smoke.sh` (prompt 224).

# 252 — Nothing is left lying about

> **Type:** fix
> **Scope:** engine, server, tools
> **Depends on:** 210 (landed); 164 part 2b touches `PlayerDamageService`
> **ADR:** none (ADR-114 for the sites)
> **Declared paths:**
> - `engine/Carbon.Maps/Generators/SitePrewarmer.cs`, `engine/Carbon.Maps/Landmarks/SiteCache.cs` and the two resolvers that hold one
> - `engine/Carbon.Configuration/Files/FileReplacement.cs`
> - `desktop/Carbon.Desktop.Abstractions/Configuration/PlayerIniFile.cs` (its call of the sweep only)
> - `server/Carbon.Application/World/Combat/PlayerDamageService.cs`
> - `tools/screenshots/capture.sh`, `tools/screenshots/capture_test.sh`
> - `tests/engine/**`, `tests/server/Carbon.Host.Tests/**`

## Context

Four small leftovers, checked on master `d07c5f99f`; read the chain again before you change it.

1. **A site is asked for only once.** `SitePrewarmer.Request` returns at once while the wanted rectangles are the same. The caches of sites and cave cells drop their oldest at 2,048. A wanted cell that others pushed out is never asked for again, so the next chunk computes it while it loads, which ADR-114 forbids: a hitch on a long-running, widely explored server.
2. **A crash leaves `<name>.<guid>.tmp`.** `FileReplacement` writes beside its target and removes the file only in `Dispose`. Only `PlayerIniFile` sweeps such leftovers; worlds, maps, caches and mod lists never do.
3. **A branch nobody reaches.** `PlayerDamageService.Apply` heals and moves an entity to the spawn when something died that is no player (`killed && victim is null`). No caller in the server and no test gets there.
4. **The names of failed captures are lost.** When every scenario of `capture.sh` fails, `contact_sheet.py` finds no picture, returns 1 and `set -e` ends the script before the line `[capture] failed: …`.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1.** A request looks whether each wanted cell is there, allocates nothing, and queues what is missing and not queued yet. The early return goes, or it knows that something was dropped since; choose by measurement of the tick.
- **D2.** `FileReplacement` owns the sweep: when it opens a target it removes leftovers of that target older than one day. A younger one may be another process at work and stays. The sign-in file keeps its stricter rule, that no leftover may survive.
- **D3.** `Apply` takes a player, never null; a blow at something that is no player is refused and changes nothing. The branch goes.
- **D4.** The summary is printed before the sheet is made, and the script still ends with an error.

## Tasks

1. Tests first, red on the old code: a wanted site that is dropped and asked for again; an old and a young leftover beside a target; a blow at an entity with health that is no player; a capture run whose only scenario fails names it (`capture_test.sh`).
2. The four fixes.

## Constraints

- Domain-driven design, SOLID, one responsibility per class (ADR-111). No partial file as a split. No compatibility with older versions.
- No allocation on the tick; the world's content does not change by one bit.
- Beside this prompt run 164 part 2b (`PlayerDamageService`), 247 (lakes and rooms in `Carbon.Maps`) and 230 (`capture.sh`): keep edits in shared files small.
- Stay strictly inside `Declared paths`. A small edit outside that a rename or a guard demands is named in the pull request; anything larger is a blocker issue.
- While you work, every pushed commit ends its subject with `[skip ci]`; only the last one has none.

## Definition of done

- Every fault above has a test that is red on the old code, listed in the pull request with its fix.
- The cost of `SitePrewarmer.Request` per tick before and after, measured.
- The full gate is green after merging `origin/master`.

## Verification

```bash
dotnet test tests/engine/Carbon.Maps.Tests -c Release
dotnet test tests/engine/Carbon.Configuration.Tests -c Release
bash tools/screenshots/capture_test.sh
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The sizes of the caches and the rectangles that are wanted.
- `ModPackBuilder`, a developer's tool.

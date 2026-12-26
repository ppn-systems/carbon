# 117 — The server image builds, its world stays the same, the last save is retried

> **Type:** fix
> **Scope:** `deploy`
> **Depends on:** none
> **ADR:** ADR-128
> **Declared paths:**
> - `deploy/**`
> - `server/Carbon.Host/**`
> - `server/Carbon.Infrastructure/**`
> - `server/Carbon.Infrastructure.Config/**`
> - `server/Carbon.Abstractions/**`
> - `.github/workflows/**`
> - `.dockerignore`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

An operator cannot build the image, can ruin a world with a typing error, and is told that all is well when the last save failed.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Findings

- **The server Docker image does not build, and its SQLite default could not run if it did.** Verified by reading: Dockerfile.host:5-9 copies only resources/config, while Carbon.Maps.csproj embeds resources/maps/skyhaven.json, so the build must fail; Carbon.Host.csproj also references the uncopied app_icon.ico. The runtime stage copies only the binary and config, and the compose file gives carbon-host no volume. The missing libe_sqlite3.so is inferred from SQLitePCLRaw.bundle_e_sqlite3 without static linking. Compose uses Postgres, so SQLite matters only for a bare docker run. Not run. Also unverified: the sdk:10.0 build image is likely newer in glibc than the debian:bookworm-slim runtime, which could stop the AOT binary from starting.
  Fix to start from: Copy resources/maps and resources/ui/app_icon.ico in the build stage, copy all of /app/publish to the runtime stage, and use a runtime base that matches the build image's distro. Add a data volume for carbon-host and a CI step that builds the image and runs --verify-boot in it.
- **A mistyped or changed world seed silently lays the saved buildings and chests onto different terrain.** Verified by reading: HostRuntimeOptions.cs applies CARBON_WORLD_SEED, TICK_RATE, TCP_PORT and UDP_PORT only when TryParse succeeds, with no else (WS_PORT at about :262 is the same). CARBON_DB_PROVIDER at :216-230 throws instead. Nothing under server/Carbon.Infrastructure/Persistence stores the seed or frequency (grep found none). ChunkWorld2D.cs rejects a delta only on generator version. Program.cs passes options.WorldSeed and Frequency to the non-town worlds. I found no guard or ADR that wants this. It needs an operator error or change, and the compose file pins the seed, so it is major rather than blocking.
  Fix to start from: Throw on a non-empty but malformed numeric CARBON_ variable. Store seed and frequency in the database on first boot and refuse to start on a mismatch. Tile size comes from worlds.json and can be stored in the same row. A distinct exit code is optional.
- **A failed final save is tried once, then the server exits with code 0.** Verified by reading: WorldTickRunner.cs calls FlushDirtyPersistenceAsync once and only logs a failure. outcome stays Stopped (0) and is returned at :151. WorldSaveService.FlushAsync rethrows the store failures and WorldPersistenceFlusher.CompleteLocked requeues the failed rows, so a second call would pick them up. No retry exists in the persistence layer (grep for retry found none). Social saves already retry (SocialService DrainSavesAsync(retry: true)). The periodic flush every 10 s limits the loss when the outage is short and recent.
  Fix to start from: Retry the final flush a few times with a short backoff, bounded well inside the 30 s stop_grace_period. If it still fails, return a new non-zero WorldTickStopReason. Counting the lost rows is optional.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

- The database keeps the seed, the frequency and the tile size of its world, written on first boot. A start with others stops with its own exit code and a message that names both values; nothing is changed.
- The final save is tried up to four times within 15 seconds. If it still fails the exit code is not 0 and the log says how many characters and chunks were not saved.
- A CI job builds the image and starts it with `--verify-boot`, only when `deploy/`, `server/`, `engine/`, `contracts/` or `resources/` change. If no Docker is available where you work, check the file list of the build stage by hand and let that job prove it.

## Tasks

1. Fix every finding at its cause. If one turns out wrong, prove it in the PR with path and line instead.
2. Build every part of the decisions, in their order.
3. Update the documents that describe the changed behaviour, and both languages for each new text.
4. Write ADR-128 before the code it covers and mark it Accepted (the owner delegated the decision).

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
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Status, stop with notice and backup (prompt 118).

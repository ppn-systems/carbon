# 118 — Status, stop with notice and backup

> **Type:** feat
> **Scope:** `server`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `server/**`
> - `deploy/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

Somebody who runs the server for 200 players cannot see how it is doing, cannot warn players and has no backup.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

Three parts in this order. No new dependency, listener or wire change. If load-bots needs a layer edge that the architecture tests refuse, stop and write the ADR for it.

Part 1, status.
- Time StepFixedTick and each flush with Stopwatch timestamps into fixed fields; the tick stays without allocation. An overrun is a tick longer than the interval (33 ms at 30 Hz).
- Every 60 s one information line: players, connections, tick average, p99 and maximum, overruns, ticks lost against the wall clock, last good save age, pending saves, memory.
- A warning at most once a minute when overruns pass 5% in that minute or when saves have failed for 60 s.
- /status for owner and console prints the same numbers. UTC timestamps on every log line. CARBON_LOG_LEVEL (default Information).
- Write a heartbeat file at most once every 5 s, off the tick thread but driven by the tick counter. The compose healthcheck fails when it is older than 30 s, and works in the shipped image without extra tools.

Part 2, /stop.
- '/stop' stays immediate; '/stop <seconds>' takes 10 to 3600; '/stop cancel'. Announce at 600, 300, 120, 60, 30, 10 and 5 s through the /say broadcast, in both vi and en.
- In the last 60 s refuse new sign-ins and new tower, rift, war, duel and defence entries. Use existing refusal codes.
- SIGTERM: CARBON_STOP_NOTICE_SECONDS, default 0, at most 15, so it stays inside stop_grace_period 30 s.

Part 3, /backup.
- SQLite: run a flush, then VACUUM INTO a new UTC-stamped file in CARBON_BACKUP_DIR, off the tick, one at a time. Write to a temporary name and rename. CARBON_BACKUP_INTERVAL_MINUTES (default 0 = off), CARBON_BACKUP_KEEP (default 14); delete only files matching its own name pattern.
- Local worlds are held in memory and saved whole: check that path separately.
- PostgreSQL: /backup answers that pg_dump is needed. Document a pg_dump schedule and add an optional compose profile.
- Document restore for both, including that the gameplay secret is in the database and the world seed must match. A test restores a copy and passes --verify-boot.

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
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Load bots (prompt 119), the Docker image and the seed check (prompt 117).

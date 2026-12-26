# 153 — Many players behind one address

> **Type:** fix
> **Scope:** `server`, `desktop`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `server/Carbon.Host/**`
> - `server/Carbon.Infrastructure/Security/**`
> - `server/Carbon.Infrastructure/Configuration/**`
> - `server/Carbon.Handlers/**`
> - `desktop/Carbon.Desktop.Networking/Session/**`
> - `resources/localization/**`
> - `tests/**`
> - `docs/**`

## Context

Players in one house, one internet cafe or behind one mobile operator reach the server from the same address. The server does not know that this is normal. A `server.ini` written by a fresh host on 2026-12-24 holds these limits per address, all of them defaults of the network packages that Carbon never set:

- `[TokenBucket]`: 64 tokens, 32 per second, `Partition = Endpoint` (one bucket per address), 30 s hard lockout after 5 soft violations in 8 s. By the package's documentation a packet without a limit attribute takes from this bucket. `EntityHandlers.HandleMoveInputAsync` and `HandleAttackInputAsync` have none, and a walking client sends one move input per tick, 30 per second.
- The same partition key applies to every `[PacketRateLimit]` attribute: the limit of one opcode is shared by all players of one address.
- `[ConnectionQuota]`: at most 10 connections from one address, 10 attempts in 5 s, 50 connections from one /24, then a ban of 5 minutes that grows. Loopback is exempt, so no local test sees this.

Issue 475 has the evidence for the first one: with the shipped limits four bots on one address fail. When the budget is empty during the handshake, the server answers with a directive (`FAIL`, `RATE_LIMITED`, `RETRY`); the client waits on for the challenge and fails about 30 s later with a text that says nothing about the cause.

Issue 477: `Startup.SeedDefaultNetworkOptions` loads `SecurityOptions` before it looks for the section, so `Pbkdf2PasswordHasher.DefaultIterations` (20 000) never reaches a fresh `server.ini`; real servers run with the package's 310 000.

## Decisions

The owner's coordinator decided the following. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

- Measure before changing: 1, 2, 4 and 12 clients on one address that walk and attack for 60 s with the shipped limits. Report who is throttled, locked out or refused. The load bots of PR 478 (`--shipped-rate-limits`) do this; build them from that branch in a worktree outside the repository when the PR is not merged yet.
- Limits per player, not per address: `Partition = Connection`. `EndpointAggregateMultiplier` is a soft cap only; choose it so that 32 players behind one address never meet it, and say why.
- The general bucket must hold what one honest client can send at its worst moment (30 moves a second, attacks, hotbar, dialogs at once) with a factor of two to spare. Give the numbers from the measurement, not from a guess.
- Connections: 64 from one address, 64 attempts in 5 s, 1,024 from one /24, 512 attempts in 5 s from it. The burst rule, the proof of work and the bans stay. A reconnect of all 32 players of one address within 5 s, after a server restart, is not refused and bans nobody.
- What protects accounts stays per address, because it is kept by `LoginRateLimiter` and not by the packet limits: show with a test that many connections from one address do not get more password attempts or registrations than one.
- Every limit that Carbon depends on is seeded in one place, in a class of its own beside `Startup`, and appears in the server settings page (PR 478 adds that page; when it is not on master yet, write the section under the title "Limits per client address" and merge later). An operator's own values are not overwritten.
- A refused handshake ends at once on the client: read the directive during the handshake and show, in both languages, that the server is busy or that too many players share this connection, with the seconds to wait when the server names them; then the normal reconnect goes on. If the SDK gives no way to see the directive during its handshake, say so with the evidence and shorten the handshake timeout to 8 s with that text.
- Password hashing: 310 000 iterations is what servers run and what stays. Delete `DefaultIterations`, the seeding of it and the parameterless constructor's special case. Tests pass a low count explicitly. The number of iterations is not stored with a hash, so changing it locks every account out: the settings page and the comment in the file say that.
- Measure one sign-in at 310 000 on the test machine and make sure that hashing never runs on the world tick or on a network thread that other players need. If it does, move it to the thread pool behind a limit of two at a time per processor and show that by a test.

## Tasks

1. Measure and write the figures into the PR.
2. Build the decisions, one commit each.
3. Add a test with the real network stack in which 12 connections from one address walk and attack for several seconds with the seeded limits and none is refused. The same test fails with the old limits. Loopback must not hide the quota: prove the quota values by a test of the seeded options, or by a non-loopback address of the machine.
4. Update the documents and both languages.

## Constraints

- One responsibility per class; no new partial file of a large type. A rule or number stands in one place.
- No path, field, fallback or setting stays for an older version.
- Do not rebuild what the network package does; its source is not here, its XML documentation is in the NuGet cache.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without is allowed and listed in the PR; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The figures before and after for 1, 2, 4 and 12 clients on one address are in the PR.
- [ ] Each rule a test can show has one that fails when it is broken.
- [ ] The PR closes issues 475 and 477 and says what differs from this prompt.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The registration limit per address, which PR 478 makes a setting.
- Issue 476 (an enter-world request without an answer), which gets its own prompt.

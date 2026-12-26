# 104 — Operator commands do what they say and cannot stop the server

> **Type:** fix
> **Scope:** `server`
> **Depends on:** 95 and 96
> **Declared paths:**
> - `server/Carbon.Application/Commands/**`, `server/Carbon.Application/Identity/**`, `server/Carbon.Application/Permissions/**`
> - `server/Carbon.Application/World/Admin/**`, `server/Carbon.Application/World/Bouts/**`, `server/Carbon.Application/World/Duels/**`, `server/Carbon.Application/World/War/**`
> - `server/Carbon.Application/World/Hosting/**`, `server/Carbon.Application/World/AuthoritativeWorld*.cs`, `server/Carbon.Application/World/WorldDirectory*.cs`
> - `server/Carbon.Abstractions/**`, `server/Carbon.Handlers/Identity/**`, `server/Carbon.Host/**`
> - `engine/Carbon.Simulation/Spatial/**`, `tests/engine/**`
> - `tests/server/**`, `tests/shared/**`
> - `docs/duels.md`, `docs/guild-war.md`, `docs/weather.md`, `docs/architecture.md` (only what a task makes untrue)

## Context

A third audit read the operator commands and the bouts; a second reader confirmed each finding, by reading only. Reproduce each in a test first. Prompts 99 (sign-in and saves) and 103 (rights, arrivals) work in `WorldDirectory`, `AuthoritativeWorld` and the identity handlers at the same time: keep edits narrow there.

## Findings

1. Verified: `/tp` and `/summon` take any finite number. A tile near 2,147,483,648 saturates the cell bounds in `SpatialHashGrid2D.UpdateBounds`; its `<=` loops wrap and never end. The tick stands still and memory grows until the process dies.
2. Verified: `/kick` only closes the connection. `SessionTransport` signs in again after about a second and the player is back. A moderator has `/kick` but no `/ban` (`roles.json`).
3. Verified: `LifecycleCommands` drops the `Ok` of `IServerLifecyclePort.ReloadConfig` and always answers that the config was reloaded. Roles are taken over before the config is read, so a rejected reload still changes them. A `roles.json` with broken JSON throws past the filter and reads as a syntax error of the command.
4. Verified: `/tp`, `/spawn` and `/zone` on a duellist end the duel as a loss for them. `docs/duels.md` says that an admin command cancels it with no winner.
5. Verified: `/heal`, `/effect`, `/god` and `/gamemode` on a guild war fighter ask for their way home and then change the fighter. The values from before the war replace that on the way, so the command did nothing and took them out of the war. `/feed` is lost the same way.
6. Verified: `/effect` ends the duel or the war before it looks up the key, so a typing error costs the bout.
7. Verified: `/time`, `/weather`, `/moon` and `/event` from the console go to `DefaultWorld`, which is Skyhaven. Nothing changes where it matters.
8. Verified: a player in creative or god mode can duel, and one in creative mode can fight in a guild war. Their health is filled each tick.

## Tasks

1. A command refuses a tile more than 1,000,000 from the origin, with an answer that names the value, and changes nothing. No position can keep the tick from ending, whoever sets it.
2. A kicked account cannot sign in for 60 seconds, with a password or a remembered token. The normal client then stops trying by itself. The mark lives in memory only; bans stay as they are.
3. `/reload` takes roles and config or neither, and answers success only when it did. A failure names what was refused.
4. `/tp`, `/spawn` and `/zone` cancel the duel of the moved player with no winner, then move them. Portals and waystones stay as they are.
5. `/heal`, `/feed`, `/effect`, `/god` and `/gamemode` on a war fighter are refused as unavailable. The fighter stays in the war and nothing changes.
6. A command that is refused for its arguments leaves duel and war alone.
7. From the console the four commands, queries too, act on the Overworld. A player's command acts on the world they stand in, as today.
8. Nobody in creative or god mode enters a duel, on either side, nor signs up for a war or is taken to one. A player in a duel who gets one of the two modes leaves it as in task 4.

## Constraints

- No wire or config change: answer with the codes that `CommandFeedbackCode` has.
- What a duellist and a war fighter get back afterwards does not change (`docs/duels.md`, ADR-097 D5).
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Each task has a test that fails without its change; the PR lists them.
- [ ] The test of task 1 has a time limit and covers `/tp`, `/summon`, relative tiles, both signs, and the grid itself with a huge, an infinite and a NaN position.
- [ ] A loopback test kicks a signed-in client and shows that its automatic sign-in is refused and stops.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Server.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Telling the kicked player the reason: it needs a wire change.
- New commands and new roles.

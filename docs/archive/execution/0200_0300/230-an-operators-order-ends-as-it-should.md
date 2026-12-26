# 230 — An operator's order ends as it should

> **Type:** fix
> **Scope:** contracts, server, desktop
> **Depends on:** 214 (landed)
> **ADR:** ADR-137 (new, part of this change; accepted on the owner's delegation), a note in ADR-065
> **Declared paths:**
> - `contracts/Carbon.Contracts.Social/CommandFeedbackCode.cs`
> - `server/Carbon.Abstractions/Permissions/**`
> - `server/Carbon.Abstractions/Commands/**`
> - `server/Carbon.Application/Commands/**` (not the three `ModScript*` files: prompt 229)
> - `server/Carbon.Application/Permissions/**`
> - `server/Carbon.Application/World/Admin/WorldAdminCombatService.cs`
> - `server/Carbon.Application/World/Creative/CreativeModeService.cs`
> - `server/Carbon.Handlers/Commands/CommandHandlers.cs`
> - `server/Carbon.Host/Startup.cs`, `server/Carbon.Host/Program.cs` (the owners' accounts at start)
> - `server/Carbon.Host/Identity/**` (new)
> - `desktop/Carbon.Desktop.Hud/Chat/Autocomplete/CommandFeedbackFormatter.cs`
> - `resources/localization/en.ini`
> - `resources/localization/vi.ini`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/contracts/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `docs/adr/ADR-065-slash-commands-and-rbac.md`
> - `docs/adr/ADR-137-an-owner-is-never-a-stranger.md`
> - `docs/server-settings.md`

## Context

Read in master at 9a318591, nothing was built for this prompt. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

- **`/stop` may not stop.** `LifecycleCommands.ExecuteStopAsync` saves first and asks for the shutdown afterwards. When that save throws, nobody asks for the shutdown. The stop itself saves everything again, with four tries in 15 seconds (`WorldTickRunner`).
- **A failure is called a typing error.** `CommandDispatcher.ExecuteAsync` answers every exception with `InvalidSyntax` and the usage line. An operator whose database is full reads that they mistyped `/save`.
- **Long orders are cut off.** `CommandHandlers` runs a command under the packet's limit of 5 seconds. A `/save` or `/backup` that takes longer is cancelled, the exception passes the dispatcher, and no answer comes at all. `/ban` can stop between the ban and closing the connections.
- **A ban that only half happens.** `/ban` writes the flag, then deletes the remembered sign-ins, and only then expels the player and closes the connections. When the token store throws, the banned player plays on.
- **Rank rules with holes.** ADR-065 says nobody grants a role equal to their own; `CommandCaller.CanAssign` asks `>=`, and a test pins that. `/unmute` and `/unban` ask for no rank, so a muted moderator frees themselves. God mode stays when the role that allowed it is taken (`/deop`, `/role`, the singleplayer switch): only the game mode is reset.
- **The wrong account.** `/op`, `/role` and `/ban` take "account or player" and try an online hero first. The server does not ask that a hero bears the account's name, so `/op friend` can promote the stranger whose hero is called `friend`.
- **Whoever registers the owner's name first is the owner.** `CARBON_OWNER_ACCOUNTS` lists names. A listed name without an account can be registered by any client, and each new database (ADR-119) opens that moment again. Nothing warns.
- **`/tp` to a player in another world** forgets why the journey was refused (tower, rift, war) and answers "player not found".

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, `/stop` only stops.** It asks for the shutdown at once; the shutdown saves. The answer comes before the connections close.
- **D2, a failure has its own words.** A new feedback code `Failed` (next free number) says that the command could not be carried out and that the server's log has the reason; `InvalidSyntax` is only for what the binder refuses. The log line names command, caller and exception as today.
- **D3, an order runs to its end.** Once a command has begun, the packet's limit no longer cancels it: the handler takes the packet, starts the command, and the answer follows when it is done, as long as the connection lives. One order per connection at a time; a second one meanwhile is refused with the text for "too fast". `/save` and `/backup` say at once that they have begun when they take longer than two seconds. The end of the server still ends them.
- **D4, ban first, tidy up second.** Flag, then expel and disconnect, then the tokens; each step runs even when another fails, and the answer names a step that failed. `PasswordChangeService` keeps its own order here (prompt 190 changes that class); note it in the pull request.
- **D5, one rule of rank.** Whoever changes somebody's standing (mute, unmute, kick, ban, unban, role, op, deop) must outrank both the target and the role they hand out; strictly, on both sides. The console outranks all. The rule stands in one place, and every command of this list asks it. Every privilege a role carries ends with the role: god mode, creative mode and flight go in the same step, in singleplayer's switch too.
- **D6, an account is an account.** These commands look for an account of that name first; an online hero counts only when no account bears it, and the answer always names the account it changed. When both exist and are not the same account, the answer says so and changes nothing; `@` selectors go on to mean heroes.
- **D7, an owner is never a stranger (ADR-137).** At the start the server creates each listed owner account that does not exist yet, with a random password from the secure source (at least 24 characters), and writes that password into a file `owner-<name>.txt` beside its `server.ini`, readable for its own user only. The log names the file, never the password. The owner signs in with it and changes it under Settings, Account. A listed name that already has an account stays as it is; the log lists the owners at every start. Singleplayer creates nothing.
- **D8, `/tp` says why.** A refused journey gives its own reason.

## Tasks

1. Tests first, red on the old code, one for each point above. The rank rule gets a table: caller's rank, target's rank, role handed out, command, answer.
2. D1 to D4, D5 and D6, D7, D8, each in its own commit. Texts in both languages; ADR-137 with the alternatives (first come, first served as today; a warning only; a claim code).
3. `docs/server-settings.md`: how the owner gets their account, and what a stop does.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; a class takes in its constructor only what it calls; more partial files are not a split. No compatibility with older versions.
- No new package and no new packet; the new enum value is covered by ADR-137. Zero warnings, no suppression.
- The start of a command stays on the packet's thread without extra allocation in steady state beyond what a command costs today; the tick is not touched.
- Prompt 229 may run beside this one and owns the config reload, mod scripts and `HostCommandComposition`. 190 changes `AuthService`, `PasswordChangeService` and the hasher: use its `IPasswordHasher.Hash` once it is on master.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, an allowlist, a fixture) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The tests of task 1 were red on the old code; the pull request shows their messages.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] By hand, with the host running on an empty database and `CARBON_OWNER_ACCOUNTS` set: the file appears once, the account signs in through the live test harness, `/stop` ends the server with exit code 0. The log lines stand in the pull request, without the password.
- [ ] No text of the server is prose: codes and arguments only (ADR-023).
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/server/Carbon.Host.Tests/Carbon.Host.Tests.csproj -c Release --filter "FullyQualifiedName~Command|FullyQualifiedName~Role|FullyQualifiedName~Moderation|FullyQualifiedName~Owner|FullyQualifiedName~Password"
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New commands, new roles, two-step confirmation of orders.
- Faults you find on the way: fix them only when this change needs it, else list them in the pull request.

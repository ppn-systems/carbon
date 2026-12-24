# 124 — Protection after standing up, and no escape by quitting

> **Type:** feat
> **Scope:** `server`
> **Depends on:** none
> **ADR:** ADR-124
> **Declared paths:**
> - `server/**`
> - `engine/Carbon.Combat/**`
> - `resources/config/status_effects.json`
> - `resources/art/**`
> - `desktop/**`
> - `contracts/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

A paid revive can be followed by death at once, and quitting saves a player who is about to die.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

Three parts. ADR-124 covers the first two (it amends ADR-031 and ADR-097). 

Part 2, protection. Use one tick deadline on PlayerState (ProtectedUntilTick) and one IsProtected check, not a second god mode.
- Paid revive: 5 s. War stand-up: 4 s.
- Blocks monster hits, monster and player projectiles, status procs, cavern traps, lightning and war hits. Drowning and self-inflicted effects stay.
- Ends at once when the player attacks, casts, throws or starts capturing a flag. Monsters do not target a protected player.
- Show it with a new buff status 'protected' in status_effects.json, icon as vector art. War Stand() clears effects, so apply it afterwards.
- The free respawn goes to the sanctuary and needs none.
- Test a hit during the window, after it, and after an early end.

Part 3, combat linger.
- If IsInCombat (existing 6 s window) is true when the stream closes or Logout arrives, keep the entity in the world for 10 s, without input and able to be hit, then run the present RemovePlayerLocked path.
- If it dies in that time, the normal death rules apply (gold drops) and the saved character is dead.
- A sign-in of the same character during the linger takes over that same entity and PlayerState: no second copy and no reload from the store. Another character of the account waits for or ends the linger.
- Trade is cancelled at once. Duels, war, tower, rift, creative and god mode, /kick, /ban, world transfer and server shutdown remove immediately, as today.
- Tests: die in the linger, reconnect in the linger (health and bag kept), linger ends, shutdown during the linger saves once.

## Tasks

1. Build every part of the decisions, in their order.
2. Update the documents that describe the changed behaviour, and both languages for each new text.
3. Write ADR-124 before the code it covers and mark it Accepted (the owner delegated the decision).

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
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Guild war rules (prompt 114), monster behaviour (prompt 115).

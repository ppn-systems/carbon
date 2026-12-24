# 114 — Make guild wars end fairly and fill their places

> **Type:** fix
> **Scope:** `server`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `server/Carbon.Application/World/War/**`
> - `server/Carbon.Application/World/**`
> - `engine/Carbon.Combat/**`
> - `desktop/Carbon.Desktop.Hud/**`
> - `desktop/Carbon.Desktop.Networking/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

A war leaves places empty, lets a side win that is gone, and keeps hurting players after the attacker left.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Findings

- **War deploy never calls up reserves, and left-out members get no word.** Verified by reading: GuildWarService.Clock.cs moves only the first a or b sign-ups and never refills. A busy or dead player is skipped at WorldDirectory.GuildWar.cs (readiness is WarfieldService.cs) and only that player is refused (ArrivalFailedLocked). Start (Clock.cs) then ends NotEnough or trims. Send covers only fighters while Deploying and Fighting (Clock.cs), so members not picked or trimmed get no status. Neither ADR-097 nor docs/guild-war.md asks for this. It only bites when a guild signs up more than its fielded size. I did not check what the client panel does once statuses stop.
  Fix to start from: At Deploy, drop sign-ups that are not free for war before calling FieldedSizes. The readiness check locks other worlds, so it must run off the battlefield lock. Moving the next reserve from ArrivalFailed is an alternative if it keeps the size limit. Send each left-out or trimmed member one notice. Test with more sign-ups than places and one picked member busy.
- **A war goes on after one whole side has left, and the empty side can still win renown.** Verified by reading: Fight cancels only when both Counts are 0 (Clock.cs). Finish (Clock.cs) takes winner and renown from the score alone, and Won is raised only for fighters still on the field. docs/guild-war.md and ADR-097 cover only the case where nobody is left. The abandoned side's flags stay owned until an enemy takes them, so the remaining side can still catch up on score. The defect is that they must play out the clock and may not catch up.
  Fix to start from: In Fight, when one side has no fighter that is not Leaving and the other has some, finish after a short grace with the present side as Winner and the renown computed for it as the winner. Cancelling is the alternative if the owner prefers. Update docs/guild-war.md and ADR-097, and test that a leading side that leaves does not win.
- **Damage over time from a fighter who left the war hits about 6 times harder.** Verified by reading: BoutService.SettleBoutPulseLocked scales only when fighter.IsOpponent(pulse.Caster), and byEnemy uses the same test. GuildWarSide.Remove drops the leaver from that list. RemoveLocked (GuildWarService.cs) does not clear effects the leaver cast, and pulses keep their Caster. Burning and bleeding are lethal percent effects in status_effects.json, so the full percent lands against 0.17 of it. The window is only the remaining 5-6 s.
  Fix to start from: In GuildWarService.RemoveLocked, remove from every remaining opposing fighter the effects whose Caster is the departing entity (this needs a small remove-by-caster on StatusEffectBuffer), and mark health or visuals dirty as needed. Test that burning then removing the caster causes no further health loss.
- **War challenges have no cooldown and cannot be withdrawn.** Verified by reading: Challenge (GuildWarService.cs) keeps no per-pair cooldown and enqueues an offer to every online officer each time. Decline is accepted only from side 1 (GuildWarService.cs) and Leave only in SignUp. ChatService.Offer (ChatService.cs) does not dedupe by kind. Only the per-connection packet limit throttles it. This is a missing rule that no ADR asks for, a nuisance and not a broken state.
  Fix to start from: Allow Decline from an officer of side 0 while Challenged, ending the match, and show that button for outgoing challenges. Keep an in-memory per-pair cooldown after decline, expiry or cancel, refused with Busy. No wire change.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

- When one side has nobody left on the field, the war ends after 30 seconds and the side that is present wins, with the renown of a normal win. A fighter who returns within that time stops the countdown. If both are empty it is cancelled, as today.
- The cooldown between the same two guilds after a declined, expired or withdrawn challenge is 10 minutes.

## Tasks

1. Fix every finding at its cause. If one turns out wrong, prove it in the PR with path and line instead.
2. Build every part of the decisions, in their order.
3. Update the documents that describe the changed behaviour, and both languages for each new text.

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

- Protection after standing up in a war (prompt 124).

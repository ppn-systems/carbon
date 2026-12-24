# 70 — Keep gold at the wallet cap, hide mail blocks, share only with those present

> **Type:** fix
> **Scope:** `server/world`, `social`
> **Depends on:** none; 71 to 78 run in parallel
> **Declared paths:**
> - `contracts/Carbon.Contracts.Items/**`
> - `engine/Carbon.Economy/**`
> - `server/Carbon.Application/Mail/**`, `server/Carbon.Application/Auction/**`
> - `server/Carbon.Application/World/Mail/**`, `server/Carbon.Application/World/Auction/**`, `server/Carbon.Application/World/Storage/GuildVaultWorldService.cs`
> - `server/Carbon.Application/World/Persistence/HeldCharacterSettlement*.cs`
> - `server/Carbon.Application/World/Parties/**`, `server/Carbon.Application/World/AuthoritativeWorld.Parties.cs`, `server/Carbon.Application/World/AuthoritativeWorld.Creatures.cs`, `server/Carbon.Application/World/AuthoritativeWorld.CombatAndSkills.cs`
>   - `server/Carbon.Application/World/AuthoritativeWorld.cs` (one call in `TryEnterWorld`, issue #382), `server/Carbon.Application/World/Commerce/EconomyService.cs` (drop owner in `TryRollLoot`, issue #383)
> - `desktop/Carbon.Desktop.Hud/Mail/**`, `resources/localization/*.ini`
> - `docs/mail.md`, `docs/party.md`, `docs/economy.md`, `docs/auction-house.md`
> - `tests/**`

## Context

Three known defects around gold and rewards (ADR-086, ADR-101, ADR-110).

## Findings

- Verified: `HeldCharacterSettlement.Settle` calls `Wallet.TryCredit` after the database commit. The cap was checked when the request was prepared; when the wallet grew in between, the whole credit is refused and the gold is gone from memory although the saved record has it. The next save then overwrites the record.
- Suspected: the same happens when a failed commit gives back what was taken (gold sent, fee, price, guild donation), because the wallet can fill while the request is held.
- Verified: `MailService.CheckRecipientAsync` answers `MailResultCode.Blocked`, so a sender learns who blocked them.
- Verified: `CollectPartyShareLocked` adds the acting player without checking that they are alive and in range. An effect that kills for a dead or distant caster gives them a share, against ADR-101 D3.

## Tasks

1. Gold that a held request will bring in or give back always fits when it settles, for mail, auction house and guild vault, online, offline and after a transfer to another world. Other income that would eat that room meanwhile is refused as at the cap today.
2. A blocked sender gets the same answer as a sender whose recipient has a full inbox, with a text that fits both, in Vietnamese and English. The server never sends `Blocked`; keep the value in the enum, documented as unused.
3. A share of a kill goes only to members alive and in range, the killer included. A killer outside gets no share, and the others share as if the killer were not there. When nobody qualifies, the killer is rewarded as a lone player is today. A player without a party gets exactly what they get today.
4. Tests for each: the wallet reaching the cap between prepare and settle, for a commit and for a failure, in each of the three services, with memory and saved record equal after the next flush; both mail refusals byte for byte equal; the killer dead, too far, and alone.

## Constraints

- Never credit past the cap and never pay a remainder on the ground. Wrong result: catching the failed credit and retrying later, which a restart loses.
- `WorldCommandKind`, opcodes and migrations stay as they are.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 4 pass, and the PR says which was seen failing without the change.
- [ ] `docs/mail.md` and `docs/party.md` describe the new behaviour.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Rewards that are dropped at the cap by design (tower, rift, world boss).
- Extracting classes from `AuthoritativeWorld` (prompts 77 and later).

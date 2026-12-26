# 69 — Add mail

> **Type:** feat
> **Scope:** `social`, `server`, `desktop`
> **Depends on:** none
> **Declared paths:**
> - `contracts/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/**`
> - `docs/mail.md`, `docs/README.md`, `docs/economy.md`, `docs/social.md`
> - `tools/balance-sim/**`, `docs/balance/**`
> - `tools/screenshots/**`, `docs/screenshots/**`
> - `tests/**`

## Context

ADR-110 decides the feature; read it first. Reserved: opcodes `0x4094`, `0x4095`, `0x4096`, `0x4098`, `0x4099`; `StructureKind` 58; `SystemNoticeKind` 104 to 107; `WorldCommandKind` 123 to 129; `CurrencyReason` 30 and 32; migration `0045_mail`.

## Findings

- Verified: the auction house (ADR-086, `SqlAuctionStore`, `AuctionWorldService`, `LostAnswerCommit`, `AuthoritativeWorld.IsBagLocked`) moves items and gold between a bag and the database in one commit, on SQLite and PostgreSQL, and copes with a lost answer; follow it.
- Verified: chat has the filter, mutes and block lists (ADR-058).
- Suspected: the auction claim box and mail can share reading and writing of a stored item.

## Tasks

1. Mail works as ADR-110 D1 to D8 describe.
2. The mail window lists, reads, writes and claims; a HUD icon shows unread mail.
3. Tests that prove: items keep upgrade, enchants, gems and durability through send, claim and return; a failure at each step of send, claim and return neither copies nor loses items or gold, on both SQL stores, and on a real PostgreSQL if the package can be installed; two claims at once; full bag; the limits of a day and of an inbox under concurrent sends; block, mute, unknown and own name; expiry and return once, with the server down at that moment; postage in the ledger; no mail text or name reaches the log.

## Constraints

- ADR-110 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: a character renamed, deleted or offline making goods vanish, or a claim retried after a lost answer paying twice.
- Take only the numbers reserved above. If one is taken or retired on `master`, open a blocker issue.
- Other prompts (60 to 69) run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, NPC, item, structure and locale files, schema migrators) to the lines that hook it in, and merge `master` before the gate.
- The world tick allocates nothing in steady state, and packets are leased (ADR-043).
- Every player text exists in Vietnamese and English. New windows use the night glass style and work with keyboard and mouse.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of the last task pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows real client captures, in Vietnamese, of: the inbox, writing a letter with items, claiming.
- [ ] `docs/mail.md` describes the feature and is linked from `docs/README.md`.
- [ ] The balance report has 0 critical violations and no new warning.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Payment on delivery, mail to a guild, system mail.

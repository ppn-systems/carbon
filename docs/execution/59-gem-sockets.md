# 59 — Add gem sockets

> **Type:** feat
> **Scope:** `items`, `server`, `desktop`
> **Depends on:** ADR-093 and ADR-099; 53 (auction house) must be in `master` before the final gate
> **Declared paths:**
> - `contracts/**`
> - `engine/Carbon.Items/**`, `engine/Carbon.Economy/**`, `engine/Carbon.Progression/**`, `engine/Carbon.Combat/**`, `engine/Carbon.Maps/**`, `engine/Carbon.Primitives/**`
> - `server/**`
> - `desktop/**`
> - `resources/config/**`, `resources/art/**`, `resources/localization/*.ini`
> - `docs/gem-sockets.md`, `docs/enchanting.md`, `docs/economy.md`, `docs/README.md`, `docs/balance/**`
> - `tests/**`, `tools/balance-sim/**`

## Context

ADR-093, amended by ADR-099, decides the feature and its numbers: items 388 to 402, opcode `0x40A4`, `CurrencyReason` 24, migration `0039_gem_sockets`. Read both first.

## Findings

- Verified: `ItemSlot` ends in `ItemEnchantments Enchantments`; `IsStackable` decides stacking there and again in `StoredItemSlot`.
- Verified: an item's per-instance fields are copied by hand at each border. Those that carry `EnchantLines` today are `InventoryBinaryCodec`, `ChunkDeltaCodec`, `StoredItemSlot`, `SqlGuildVaultStore`, and the packets `InventorySlotItem`, `InventorySlotChanged`, `ChestStatus`, `PlayerTradeStatus` and `GuildVaultStatus`. The auction house (prompt 53) and base defence (prompt 54) add more. Search for the field instead of trusting this list.
- Verified: `EnchantItemRequest` and its command path are the model for an action at the forge, `EnchantProfile` and `CharacterStatCalculator` are where enchantments and `ItemSetBonus` are summed.
- Verified: `AuthoritativeWorld.IsBagLocked` must refuse actions while a trade, duel or vault commit holds the bag.
- Verified: free numbers for this prompt are `WorldCommandKind` 90 and `SystemNoticeKind` 76. Take no others.

## Tasks

1. Items carry their gems through every container, packet, codec and table, and old saves still load.
2. Insert, remove, cut and combine work at the forge as the ADRs describe, and the ten bonuses apply to stats and combat.
3. The forge window has a socket tab in the night-glass style of `docs/art/hud-ui.md`. Tooltips show sockets and gems, and the cost is visible before the player confirms.
4. Tests that prove:
   - a socketed item keeps its gems through chest, trade, guild vault, auction, ground drop, death, relogin and restart, in one test per border;
   - bag and chunk data written by format version 1 load unchanged;
   - a socketed item never stacks, and two gems of one kind and level do;
   - insert, remove, cut and combine conserve items and gold on success and on every refusal: wrong slot, wrong item, full or empty socket, full bag, no gold, locked bag, no forge;
   - each bonus adds to the same enchantment and set bonus instead of multiplying, and existing caps hold;
   - a full set of level 3 gems raises neither kill speed nor survival by more than 8 % in the balance simulation.

## Constraints

- The ADRs win over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: gems lost or copied because one border still builds an item without the new field. Add a guard test that fails when a new packet or codec carries `EnchantLines` without sockets.
- If a value of ADR-093 D2 breaks the 8 % limit, open a blocker issue with the measured numbers.
- Start from `master` now and merge it again when the orchestrator says the auction house is in; its table and packets then need the field too.
- Other prompts run in parallel. Put new code in new files and limit edits to shared files to the lines that hook it in.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 4 pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows real client captures of the socket tab and an item tooltip, in Vietnamese, linked by commit and removed in the next commit.
- [ ] `docs/gem-sockets.md` describes the feature.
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

- Gems in accessories and tools, buying sockets, and selling gems at vendors.

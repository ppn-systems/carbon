# Prompt #15 — Equipment level requirements (weapons, armour, tools, accessories)

## Findings & Evidence
- Verified: no item has a level requirement. `ItemArchetype` (`engine/Carbon.Items/Definitions/ItemArchetype.cs:38-66`) has no level field; `grep requiredLevel` over `engine/`, `server/`, `contracts/`, `resources/config/` returns nothing; `items.json` gear entries carry only `tier`.
- Verified: equipping is validated only by slot kind — `PlayerInventoryLayout.TryMoveOrEquipSlot` → `CanAcceptSlotItem` (`engine/Carbon.Items/Catalog/PlayerInventoryLayout.cs:124-147`); no player level is consulted.
- Verified: player level cap 99 (`resources/config/progression.json:3`); monster level bands L1–8 / 8–25 / 25–50 / 50–80 (`resources/config/spawning.json` `level.bands`).
- Owner request: "gear needs a new required level to wear, not OP".

> Scope: `engine/Carbon.Items/`, `engine/Carbon.Configuration/` (item JSON loading), `server/Carbon.Application/World/` (equip/move handling), `desktop/Carbon.Desktop.Rendering/Hud/` (tooltip + slot tint), `resources/config/items.json`, `resources/localization/`, `docs/progression.md`, `tests/`.

=== PROMPT START ===

# ROLE
Gameplay Systems Engineer (items/progression), server-authoritative.

# GOAL
Every equippable item (weapon, armour, tool, accessory) has a `requiredLevel`; the server refuses to equip it below that level, the client shows it clearly, and the values follow one tier→level table so progression is paced and nothing is OP early.

# TASKS
1. Add `ushort RequiredLevel = 1` to `ItemArchetype` and parse optional `requiredLevel` from `items.json` (default 1; validate 1..99, fail fast otherwise).
2. Tier→level table (document it in `docs/progression.md`, encode as data in `items.json`, not code): tier 1 → L1, tier 2 → L8, tier 3 → L20, tier 4 → L35, tier 5 → L55, tier 6 → L75. Tools use the same table. Set `requiredLevel` on every existing equippable item accordingly (items with odd tiers/one-offs: pick by stats and note in PR).
3. Server enforcement: when a move/equip would put an item into an equipment slot (weapon, armour 36..39, accessory, tool/hotbar-active if the hand slot is the equip slot), reject with the existing failure `OpStatus` if `player.Level < RequiredLevel`. Already-equipped items above level (e.g. after this change, or from loot) are NOT auto-unequipped, but contribute **no stats** while under-levelled (document; test it). Find the real equip path in `server/Carbon.Application/World/` and the engine rule; keep the engine rule pure by passing the player level in.
4. Client: tooltip line "Requires Level N" (red when unmet), and a red tint/lock on the slot icon when unmet; the client-side prediction must reject the same move so it does not flicker. Localize en/vi.
5. Tests:
   - `TryEquip_BelowRequiredLevel_IsRejected`
   - `TryEquip_AtRequiredLevel_Succeeds`
   - `EquippedUnderLevelItem_GivesNoStats`
   - `Items_EveryEquippable_HasRequiredLevelMatchingTierTable`
   - `ItemCatalog_RequiredLevelOutOfRange_FailsFast`

# CONSTRAINTS
- No wire-protocol change if avoidable: required level is static catalog data both sides already load. If a packet change is truly needed, bump `WireProtocol.Version` and add an ADR (ADR-039 allows no back-compat before release).
- Zero allocations on equip/stat hot paths. Layer rules per AGENTS.md (engine stays pure).
- Coordinate with concurrent content prompts (#12 adds materials to `items.json`): touch only equippable entries; on merge conflicts merge origin/master, never force-push.
- Follow `csharp-style`, `carbon-handlers`, `testing-style`, `review-gates`. Zero warnings. Never ask; never use send_message/send_later; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] `RequiredLevel` parsed and set on all equippables per table; table in `docs/progression.md`.
- [ ] 5 named tests pass.
- [ ] `dotnet build`/`dotnet test` for `tests/Carbon.Engine.Tests.slnx`, `tests/Carbon.Server.Tests.slnx`, `tests/Carbon.Desktop.Tests.slnx` (Release) → 0 warnings, no new failures.
- [ ] Commit `[exec/15]`; draft PR to `master`.

=== PROMPT END ===

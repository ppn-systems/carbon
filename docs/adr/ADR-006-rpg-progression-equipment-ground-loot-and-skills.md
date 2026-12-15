# ADR-006: RPG Progression, 40-Slot Minecraft-Style Equipment, Ground Loot & Active Skills

- **Status**: Accepted (40-slot layout expanded to 42 slots by [ADR-020](ADR-020-inventory-commands-and-accessory-slots.md); `AppearancePreset` superseded by [ADR-042](ADR-042-data-driven-races-body-types-and-character-looks.md); Level/XP & 3 fixed skills superseded by [ADR-080](ADR-080-power-potential-progression-and-timed-skill-mastery.md))
- **Date**: 2026-11-26
- **Scope**: `contracts/`, `engine/Carbon.Items/`, `server/`, `desktop/`, `resources/art/`

## Context

To transform Carbon from a prototype fixed-class sandbox into a complete MMORPG loop:
1. Characters should share one modular base adventurer rig customized by hair style, hair color, face style, and skin tone (bit-packed into `byte AppearancePreset`), with equipped Head/Chest/Legs/Feet armor visibly layered onto the rig bones.
2. Players need a 40-slot Minecraft-style inventory (`0..8` hotbar, `9..35` 3x9 backpack, `36..39` armor slots), item enhancement (`+0..+10`), ground loot drops on mob/prop defeat (`EntityKind.LootDrop`), Level/XP progression, Stamina & Mana pools with 3 active skills, and chunk-scoped prop durability bars.

## Decision

1. **40-Slot Unified Inventory**: `PlayerInventoryLayout` partitions `InventoryContainer(40)` into `0..8` Hotbar, `9..35` Backpack, and `36..39` Armor (`Head`, `Chest`, `Legs`, `Feet`), keeping `InventoryBinaryCodec` backward-compatible with legacy 27-slot blobs.
2. **Item Enhancement Encoding**: Upgrade levels `+0..+10` are stored in `ItemSlot.InstanceId & 0xFFUL` (`ItemEnhancementPolicy`) and replicated over the wire via append-only `[SerializeOrder]` fields without breaking older codecs.
3. **Ground Loot Entities**: `AuthoritativeWorld` spawns authoritative `EntityKind.LootDrop` entities with `LootDropComponent` and `LootExpirationSystem` instead of auto-depositing drops directly into inventories; players pick up loot automatically at close range (`<= 30px`) or on `[E]` press (`EntityPickupLoot`).
4. **Customization & Armor Layering**: 4 two-bit appearance traits (hair style, hair color, face style, skin tone) pack into `byte AppearancePreset` (subsequently superseded by [ADR-042](ADR-042-data-driven-races-body-types-and-character-looks.md)). `VectorRigRenderer` draws `base_hero.cvg.json` plus procedural hair/face and armor overlays directly onto skeleton bone pivots.
5. **Progression & Persistence**: SQLite and PostgreSQL schemas receive idempotent migration `0002_rpg_progression` adding `experience`, `current_mana`, `max_mana`, `current_stamina`, and `max_stamina`.

# Forge Enhancement (+0..+10)

Server-authoritative gear enhancement at a Forge Anvil or Master Blacksmith ([ADR-024](adr/ADR-024-forge-enhancement-outcomes.md)). Each level adds **+12% stats** and **+10% max durability** (`ItemEnhancementPolicy`). Rules live in [`resources/config/enhancement.json`](../resources/config/enhancement.json) (synced per ADR-014).

## 1. Outcomes & Protection Scrolls

| Attempt | Success | No change | Drop −1 | Destroyed | Gold (common) |
| :--- | ---: | ---: | ---: | ---: | ---: |
| +0 → +4 | 100% → 70% | 0% → 30% | 0% | 0% | 20 → 200 |
| +5 → +7 | 60% → 40% | 25% → 30% | 15% → 30% | 0% | 320 → 800 |
| +8 → +10 | 30% → 20% | 30% | 30% → 35% | 10% → 15% | 1,200 → 2,000 |

- **Gold fee** = row gold × rarity% (`100 / 150 / 250 / 400 / 700`), charged on every attempt.
- **Protection scrolls**: `forge_ward_scroll` (205, vendor 90g) turns Drop −1 → No change; `blessed_forge_scroll` (206, alchemy 420g) turns Drop −1 or Destroyed → No change. Refused on levels where they have no effect.
- **Expected cost (+0→+10, common)**: ~78.4 attempts / 50,358g / 1.93 destroyed unblessed; ~20.3 attempts / 18,049g / 14.5 scrolls blessed (`ForgeEnhancerTests` Monte Carlo within 6%).

## 2. Server & Desktop Flow

1. Client sends `0x4005` (`SlotIndex`, `ProtectionItemId`), queued via ADR-017.
2. `ForgeEnhancer.TryEnhance` validates forge reach, materials, scroll, and gold atomically, then rolls via `ForgeEnhancer.CreateRandom` using the ADR-026 secret key.
3. Writes slot + wallet (`CurrencyReason.Enhancement`), sends `EnhancementResult` (`0x4031`), and broadcasts `EnhancementAnnouncement` (`0x4032`) on +7+ success or destruction.
4. Client (`ForgeAnvilModalWidget`, `[U]`, + `ForgeEnhancementVfx`) plays charge-up and outcome VFX from `LastForgeOutcome` only.

## 3. Enchanting

The forge window's **Enchant** tab adds random utility lines with scrolls and gold, a separate axis from +N: see
[Enchanting](enchanting.md) ([ADR-052](adr/ADR-052-enchanting.md)).

# ADR-026: Server-Secret Gameplay Entropy with Rotating Epoch Keys

- **Date**: 2026-11-27
- **Status**: Accepted
- **Scope**: `engine/Carbon.Primitives`, `engine/Carbon.Economy`, `engine/Carbon.Items`, `engine/Carbon.Survival`, `engine/Carbon.Creatures`, `server/Carbon.Application`, `server/Carbon.Abstractions`, `server/Carbon.Infrastructure`, `server/Carbon.Host`
- **Amends**: [ADR-024](ADR-024-forge-enhancement-outcomes.md) D2 and [ADR-025](ADR-025-villages-from-real-structures-and-trader-npcs.md) trader stock seeding.

## Context

The public world seed (`MapWorldInfo.Seed`, `CharacterEnterWorld.WorldSeed`), `ServerTick`, network IDs, and nonces are all observable by clients so they can generate matching terrain. Previously, forge enhancement, loot drops, trader stock, food poisoning, monster spawns, crit/evasion rolls, and legacy monster drops used either the world seed or unkeyed public counters. Any client could therefore predict gameplay outcomes in advance.

## Decision

- **D1 — `GameplayKey` PRF**: 128-bit key struct in `engine/Carbon.Primitives/Random/GameplayKey.cs` using SipHash-2-4 over `domain ‖ a ‖ b ‖ c`. Pure, allocation-free, AOT-safe, `ToString` redacted, constructible only via `FromBytes`; `GameplayDomain` assigns an 8-byte tag per roll kind.
- **D2 — Keyed rolls only**: All gameplay rolls (`ForgeEnhancer`, `LootRoller`, `TraderStockRoller`/`TraderBook`, `CombatRoll` with tick + actorId + nonce, `FoodPoisoningRoll`, `EatActionSystem`, `MonsterSpawnerSystem`, and legacy monster drops) take `GameplayKey` or `IGameplayEntropy` (`KeyAt(tick)`), never a seed.
- **D3 — `GameplayEntropy` service**: Server-only (`server/Carbon.Application/World/Entropy`), holding a CSPRNG 128-bit secret (never logged or sent).
  - `KeyAt(tick) = secret.Derive(Epoch, ⌊tick / epochTicks⌋, bootSalt)`, where `epochTicks = tickRate × 600` (configurable via `CARBON_GAMEPLAY_EPOCH_SECONDS`).
  - `bootSalt` is 64 random bits per process (configurable via `CARBON_GAMEPLAY_BOOT_SALT` for replays) so tick-0 restarts do not replay streams.
  - `TraderStockKey = secret.Derive(TraderStock, 0)` (no boot salt or tick epoch; rotates only with restock epoch per ADR-025 D13).
  - `AuthoritativeWorld` defaults to `CreateEphemeral()` if omitted; never falls back to the world seed.
- **D5 — Terrain unchanged**: `ProceduralWorldGenerator` and `Carbon.Maps` keep using the public world seed (`GeneratorVersion` unchanged).
- **D6 — Architecture guards**: `GameplayEntropyGuardTests` enforce via Roslyn that no non-`Carbon.Maps` roll/RNG API accepts a seed, no contract references `Carbon.Primitives` or exposes secret/entropy/subkey/boot-salt names, and `Carbon.Abstractions` / `Carbon.Handlers` expose no `GameplayKey` or `IGameplayEntropy`.

## Persistence & Config

- **D4 — Migration `0008_gameplay_secret`** (SQLite & PostgreSQL): single-row table `gameplay_secret(id = 1, secret, created_at_utc)`.
- `IGameplaySecretStore.GetOrCreateAsync` inserts a fresh CSPRNG secret if missing and reads it back.
- Env overrides: `CARBON_GAMEPLAY_SECRET` (32 hex chars, bypasses store; malformed value fails boot without echoing), `CARBON_GAMEPLAY_BOOT_SALT`, `CARBON_GAMEPLAY_EPOCH_SECONDS`.
- **Wire**: No packet or opcode changes.

## Note (prompt 229)

The `chance` of mod script rules is a roll like the others: `ModScriptRolls` draws it from `KeyAt(tick)` under `GameplayDomain.ModScript`, with a count of draws so that equal events roll apart.

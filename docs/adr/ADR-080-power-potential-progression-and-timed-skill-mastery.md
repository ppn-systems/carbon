# ADR-080: Power (SM) + Potential (TN) Progression, 7-Rank Timed Skill Mastery, Diamond Tome Shop & Unlimited Monster Scaling

- **Status**: Accepted
- **Date**: 2026-12-14
- **Deciders**: Carbon Core Architecture

## Context

Carbon previously used a fixed 1..99 player level + EXP curve, 5 composite primary attributes (`Vitality`, `Wisdom`, `Power`, `Agility`, `Dexterity`) where each point granted 2–4 mixed stats, level-gated equipment/recipes, 5-rank skills directly upgradable inside `[E]`, and monster level/multiplier caps (`MaxLevel = 100`, `hp/damage/armor` capped at `40/25/10x`, kill XP capped at `4,000`).

To support open-ended, unlimited progression with direct 1-to-1 stat control, long-term timed skill mastery, a Diamond-only fast-learn Tome Shop, and unbounded monster scaling into deep world coordinates:
1. Replace player `Level` and `Experience` with uncapped 64-bit **`Power` (`SM`)** and **`Potential` (`TN`)** earned proportionally on every damaging hit and kill.
2. Replace the 5 composite attributes with **9 direct attributes** (6 unlimited core stats: `MaxHealth`, `MaxMana`, `Attack`, `SpellPower`, `Defense`, `MagicResist` + 3 capped special stats: `MaxStamina`, `Critical`, `Agility` with `MaxSteps = 20`) with per-attribute escalating `TN` cost curves (`AttributeCostsConfig`, `UInt128` overflow-safe) and cap-aware batch allocation UX (`+1` / `+10` / `+100` for core stats, `+1` / `+5` / `remaining` for capped special stats).
3. Remove player equip/craft level locks so gear progression is driven by materials, stats, and exploration rather than arbitrary level gates.
4. Expand all 15 skills (9 active + 6 passive) to **7 ranks (`Cấp 1..7`)**, disable direct skill upgrading in `[E]`, introduce timed NPC skill training at `NpcCapabilities.SkillMaster` (`scroll_merchant`) with Diamond speed-up, and convert `scroll_merchant` into a **Diamond-only** (`CurrencyKind.Diamond`) Tome Shop selling all 15 skill scrolls (stackable to `999`) for instant multi-scroll rank-ups (`1, 3, 7, 15, 30, 60, 100` scrolls).
5. Uncap monster scaling up to `ushort.MaxValue` (`65,535`) with `1e9` HP/damage/armor curves and proportional uncapped `SM + TN` rewards.
6. Per pre-release protocol rules (`ADR-039` / `ADR-073`), no legacy character save migration is performed and `WireProtocol.Version` remains `1`.

## Decision

### 1. Wire Protocol & Contracts
- **`PrimaryAttributeId`** (`Carbon.Contracts.Entities`): Redefined to 9 direct attributes: `MaxHealth = 0`, `MaxMana = 1`, `Attack = 2`, `SpellPower = 3`, `Defense = 4`, `MagicResist = 5`, plus capped special attributes `MaxStamina = 6`, `Critical = 7`, `Agility = 8`.
- **`EntityAllocatePoint`** (`0x1204`): Widens `Amount` from `byte` to `ushort` to support `+10` / `+100` / `+1000` batch allocations in one packet. Server rejects `PointAllocationKind.Skill` with `OpStatus.Forbidden`.
- **`SkillTrainingRequest`** (`EntityOpCode.SkillTrainingRequest = 0x1209`): New C2S packet carrying `(ulong NpcNetworkId, ushort SkillId, SkillTrainingOp Operation)` where `SkillTrainingOp : byte { Start = 0, SkipWithDiamonds = 1, Cancel = 2 }`.
- **Player Progression Sync**:
  - `PlayerStatsSync` (`0x1235`), `CharacterEnterWorld` (`0x0111`), and `CharacterSummary` replace `Level`/`Experience`/`XpToNextLevel`/`LeveledUp`/`UnspentStatPoints`/`UnspentSkillPoints` with `ulong Power`, `ulong Potential`, `ushort TrainingSkillId`, `byte TrainingTargetRank`, and `long TrainingFinishUtcMs`.
  - `EntitySpawn` (`0x1230`) retains `ushort Level` for monsters/NPCs and adds `ulong Power` for remote players. `EntityEquipmentChanged` (`0x1234`) replaces player `ushort Level` with `ulong Power`.
  - `Carbon.Contracts.Social` packets (`FriendList`, `FriendPresence`, `GuildInfo`, `GuildDirectorySync`, `GuildApplicationsSync`) carry `ulong` `Power` / `TotalPower` / `AveragePower` fields.
- **Economy & Bounties**:
  - `TraderStock` (`0x4043`) adds `byte Currency` (`CurrencyKind`).
  - `BountyContractEntry` and `BountyStatusSync` (`0x4061`) replace `RewardXp`/`RewardXps` with `RewardPotential`/`RewardPotentials`, add `RewardDiamonds`/`RewardDiamondCounts`, and add `DailyTurnsUsed`/`MaxDailyTurns` for the 8-tier repeatable daily bounty board.
  - `CurrencyReason` adds `SkillTrainingSkip = 18`.

### 2. Persistence & Progression Math
- `CharacterRecord` and SQLite/PostgreSQL `characters` tables store `power` (default `100`) and `potential` (default `0`), removing player `level` and `experience`.
- `CharacterProgressionState` stores `uint[16]` attribute step counts, `TrainingSkillId`, `TrainingTargetRank`, and `TrainingFinishUtcMs`. `CharacterProgressionBinaryCodec` uses `FormatVersion = 2` with 4-byte `uint` attribute entries and the active training header fields.
- `ProgressionConfig` computes per-step and batch `UInt128` escalating `TN` costs, stage-equivalent power thresholds (`GetEquivalentStage(ulong power)` for anti-farm gray-mob checks and loot/death formulas), and uncapped `ulong` hit/kill `SM + TN` rewards.

### 3. Skill Master NPC, Timed Training & Diamond Tome Shop
- `NpcCapabilities.SkillMaster = 1 << 5` is assigned to `scroll_merchant` (`209`) in Skyhaven and all villages.
- Only one skill may train per character at a time; offline wall-clock time (`TrainingFinishUtcMs`) advances while disconnected and auto-completes on login or server tick.
- `TraderProfile.Currency` defaults to `CurrencyKind.Gold` and is set to `CurrencyKind.Diamond` for `scroll_merchant`, stocking all 15 skill scrolls (`maxStack: 999`) with buyback disabled.
- Using skill scrolls in `PlayerActionService.TryUseSkillScroll` checks `Power >= RequiredPower(nextRank)` (unless Creative), forbids overwriting a skill currently in timed training, consumes `1 / 3 / 7 / 15 / 30 / 60 / 100` scrolls across bag+hotbar slots, and grants `+1` rank immediately.

### 4. Unlimited Monster Scaling
- `resources/config/spawning.json` raises `level.maxLevel` to `65535` and `hp`/`damage`/`armor` `maxMultiplier` to `1000000000` (keeping `speed.maxMultiplier` at `1.3`).
- `MonsterDefinition.IsSpawnableAt` and `LootEntry.AllowsLevel` treat `MaxLevel >= 100` as open-ended so apex monsters and endgame loot scale cleanly up to level `65,535`.
- Note (prompt 231): the level `100` is `MonsterDefinition.OpenEndedLevel`, and only the definition reads it. Spawn tables ask `IsSpawnableAt`, so their pick follows the rule too; before, they compared with `maxLevel` themselves and every table was empty above level `100`. Every land table holds a species at every level.

## Consequences
- Zero hot-path heap allocations (`ExperiencePoolState`, `ProgressionConfig`, and `TickSkillTraining` remain allocation-free).
- Full server authority over `SM`, `TN`, skill training timers, Diamond skip costs, and multi-scroll consumption.
- Clean 1-to-1 localization parity across `en.ini` and `vi.ini` and updated `Carbon.BalanceSim` coverage.

## Dark Fantasy Power Realms & HUD Refinements
- Added 12 Dark Fantasy Power Realms (`powerRealms` in `resources/config/progression.json`, modeled by `PowerRealmConfig` and `PowerRealmTierConfig`) from `Forsaken Stray` (`0` SM) to `Abyssal Elder God` (`200,000,000,000+` SM), paired with `PowerRealmPalette`. Each realm tier also gates attribute allocation caps (`maxCoreSteps`: `25..1500` escalating to unlimited `0` at Tier 12; `maxSpecialSteps`: `2..20` up to the hard `20`-step cap).
- Overhead player nameplates and target cards display `[Realm Title] Name` (toggleable via `UiSettings.ShowRealmTitles` / Settings -> `Realm Titles`), while hiding SM/XP clutter from the outer hotbar vitals cluster and displaying exact comma-formatted SM/TN numbers inside `[E]`.
- Level-up banners, sound cues, and chat notices fire strictly on `PowerRealms.CrossedRealm` breakthroughs.
- Extracted `SkillTrainingService` (server) and `AttributeUpgradePopupWidget` (desktop top-overlay pass) for strict SRP.
- 2026-12-26: kills above stage 155 pay more, see [ADR-186](ADR-186-the-long-way-up.md).
- 2026-12-28: in singleplayer worlds, monster kills shorten a running skill training, see [prompt 369](../archive/execution/0300_0400/369-fighting-teaches.md).

# Carbon

> **A 2.5D open-world MMORPG** — procedurally generated worlds, real-time multiplayer combat, survival needs, player-built towns, and uncapped classless progression.

<p align="center">
  <b>English</b> · <a href="README.vi.md">Tiếng Việt</a> · <a href="docs/README.md">Documentation</a> · <a href="ARCHITECTURE.md">Architecture</a> · <a href="CONTRIBUTING.md">Contributing</a> · <a href="LICENSE">Apache-2.0 License</a>
</p>

<div align="center">

![River Village in Carbon](docs/screenshots/readme/world-en.png)

</div>

Carbon is a persistent multiplayer RPG built in .NET 10 where every world is generated deterministically from a seed. You start with nothing — no class, no level cap, and no gear level locks — and carve your own path through exploration, combat, crafting, building, and trade.

**Explore:** [World](#-living-procedural-world) · [Combat & Bosses](#-combat-monsters-and-end-game) · [Progression](#-classless-progression-and-companions) · [Gear & Homestead](#-gear-crafting-and-homestead) · [Multiplayer](#-multiplayer-social-and-modding)

---

## 🌍 Living Procedural World

Every world shares the same seeded terrain generator on both server and client across **16 biomes** — from Lush Plains, Blossom Woods, and Red Mesa to Frozen Tundra, Volcanic Ashland, and Deep Ocean.

- **Terrain & Caverns:** Mountains, erosion valleys, flowing rivers with bridges, mountain roads, and dark multi-chamber underground caverns with boss crypts and floor traps.
- **Villages & Skyhaven:** Regional [villages](docs/world/villages-and-traders.md) built from real interiors with entrance signs and restocking no-arbitrage traders, plus the floating Skyhaven Sanctuary hub and [airship travel](docs/world/travel-and-shrines.md).
- **Day/Night & Weather:** A 10-minute day/night cycle with warm dynamic lighting at night, plus rain puddles, snow, lightning, and [weather shelter](docs/world/weather.md) mechanics.
- **Oceans, Mounts & World Map:** Wading, swimming, and diving depth tiers, [sailing boats](docs/world/boats.md), [mounts](docs/world/mounts.md), waystones, and an interactive World Map `[M]`.

<div align="center">

![Lantern-Lit Village Stall at Night](docs/screenshots/readme/night-en.png)

</div>

---

## 💥 Combat, Monsters and End-Game

Every swing, projectile, and spell is **server-authoritative** across a three-phase loop from windup to active strike and recovery, featuring melee combos, AoE spells, stamina stagger, hit-stop feedback, and status effects.

- **45 Creature Species:** Land, cavern, and ocean [monsters](docs/gameplay/monsters.md) with [tactical pack AI](docs/gameplay/monster-ai.md), kiting, night aggression, and elite mini-bosses.
- **World Bosses, Tower & Rifts:** Nine regional and abyssal lair bosses, a scheduled server-wide [World Boss](docs/gameplay/world-boss.md) every two hours, a 30-floor solo [Challenge Tower](docs/gameplay/challenge-tower.md), and timed [Party Rifts](docs/gameplay/rifts.md) with random modifiers.

<div align="center">

![Glacial Titan World Boss Encounter](docs/screenshots/readme/combat-en.png)

</div>

---

## 🧙 Classless Progression and Companions

- **Uncapped Power & Potential:** Start classless with no level cap and no equipment level locks. Ascend through [12 Dark Fantasy Power Realms](docs/gameplay/progression.md), spend `TN` directly across 9 attributes, and respec `100%` anytime with a *Marrow-Cleansing Elixir*.
- **7-Rank Timed Skill Mastery:** Train 15 active and passive skills over real time — even offline — at the Skill Master, or master ranks instantly with skill tomes.
- **Quests, Codex & Pets:** Complete a [55-quest story chain](docs/gameplay/quests.md) `[L]`, take 8-tier daily bounties, unlock drop tables and [40 achievements / 15 titles](docs/gameplay/achievements.md) in the `[J]` Codex, and tame [pets](docs/gameplay/pets.md) that fight beside you.

<div align="center">

![Character Sheet and Potential Upgrade Preview](docs/screenshots/readme/character-en.png)

</div>

---

## 🎒 Gear, Crafting and Homestead

- **6 Gear Tiers & The Forge:** Collect Wood → Legendary gear across a 42-slot inventory and 27/54-slot chests; [enhance to `+10`](docs/gameplay/enhancement.md), roll [enchantments](docs/gameplay/enchanting.md), [socket gems](docs/gameplay/gem-sockets.md), and repair durability.
- **Building & Base Defence:** Place blueprints and [build persistent homes](docs/world/building.md), furnaces, forges, stoves, alchemy tables, and beds outside villages — then sound the war horn for [base defence](docs/world/base-defence.md) against 5 siege waves.
- **Survival, Farming, Fishing & Economy:** Manage real-time [hunger, rest, and mood](docs/world/survival-needs.md); [farm 6 crops](docs/world/farming.md), [fish](docs/world/fishing.md), hunt treasure maps, and trade in an inflation-controlled [Gold & Diamond economy](docs/gameplay/economy.md).

<div align="center">

![Blacksmith Forge with Enhance, Enchant and Gems Tabs](docs/screenshots/readme/forge-en.png)

</div>

---

## 🌐 Multiplayer, Social and Modding

- **Parties, Guilds & PvP:** Five-player [parties](docs/social/party.md) with shared rewards, 50-member [guilds](docs/social/social.md) with officer ranks and vaults, scheduled [Guild Wars](docs/social/guild-war.md), and zero-loss [1v1 Duels](docs/social/duels.md).
- **Commerce, Chat & Festivals:** Live two-sided [player trading](docs/social/trade.md), [Auction House](docs/social/auction-house.md), item and gold [Mail](docs/social/mail.md), bilingual multi-channel chat, and lunar-calendar [Seasonal Events](docs/social/seasons.md).
- **Community Modding:** AOT-safe config, vector art, audio, and localization [mod packs](docs/modding/README.md) synced automatically from server to client.

<div align="center">

![Social Hub and Guild Management](docs/screenshots/social/guild-en.png)

</div>

---

Explore the [documentation index](docs/README.md), [system architecture](ARCHITECTURE.md), and [contributing guide](CONTRIBUTING.md). Licensed under [Apache-2.0](LICENSE).

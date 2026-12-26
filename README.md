# Carbon

> **A 2.5D open-world MMORPG** — procedurally generated worlds, real-time multiplayer combat, survival needs, player-built towns, and uncapped classless progression.

<p align="center">
  <b>English</b> · <a href="README.vi.md">Tiếng Việt</a> · <a href="docs/README.md">Documentation</a> · <a href="ARCHITECTURE.md">Architecture</a> · <a href="CONTRIBUTING.md">Contributing</a> · <a href="LICENSE">Apache-2.0 License</a>
</p>

<div align="center">

![River Village in Carbon](docs/screenshots/readme_world_en.png)

</div>

Carbon is a persistent multiplayer RPG built in .NET 10 where every world is generated deterministically from a seed. You start with nothing — no class, no level cap, and no gear level locks — and carve your own path through exploration, combat, crafting, building, and trade.

**Explore:** [World](#-living-procedural-world) · [Combat & Bosses](#-combat-monsters-and-end-game) · [Progression](#-classless-progression-and-companions) · [Gear & Homestead](#-gear-crafting-and-homestead) · [Multiplayer](#-multiplayer-social-and-modding)

---

## 🌍 Living Procedural World

Every world shares the same seeded terrain generator on both server and client across **16 biomes** — from Lush Plains, Blossom Woods, and Red Mesa to Frozen Tundra, Volcanic Ashland, and Deep Ocean.

- **Terrain & Caverns:** Mountains, erosion valleys, flowing rivers with bridges, mountain roads, and dark multi-chamber underground caverns with boss crypts and floor traps.
- **Villages & Skyhaven:** Regional [villages](docs/villages-and-traders.md) built from real interiors with entrance signs and restocking no-arbitrage traders, plus the floating Skyhaven Sanctuary hub and [airship travel](docs/travel-and-shrines.md).
- **Day/Night & Weather:** A 10-minute day/night cycle with warm dynamic lighting at night, plus rain puddles, snow, lightning, and [weather shelter](docs/weather.md) mechanics.
- **Oceans, Mounts & World Map:** Wading, swimming, and diving depth tiers, [sailing boats](docs/boats.md), [mounts](docs/mounts.md), waystones, and an interactive World Map `[M]`.

<div align="center">

![Lantern-Lit Village Stall at Night](docs/screenshots/readme_night_en.png)

</div>

---

## 💥 Combat, Monsters and End-Game

Every swing, projectile, and spell is **server-authoritative** across a three-phase loop from windup to active strike and recovery, featuring melee combos, AoE spells, stamina stagger, hit-stop feedback, and status effects.

- **45 Creature Species:** Land, cavern, and ocean [monsters](docs/monsters.md) with [tactical pack AI](docs/monster-ai.md), kiting, night aggression, and elite mini-bosses.
- **World Bosses, Tower & Rifts:** Nine regional and abyssal lair bosses, a scheduled server-wide [World Boss](docs/world-boss.md) every two hours, a 30-floor solo [Challenge Tower](docs/challenge-tower.md), and timed [Party Rifts](docs/rifts.md) with random modifiers.

<div align="center">

![Glacial Titan World Boss Encounter](docs/screenshots/readme_combat_en.png)

</div>

---

## 🧙 Classless Progression and Companions

- **Uncapped Power & Potential:** Start classless with no level cap and no equipment level locks. Ascend through [12 Dark Fantasy Power Realms](docs/progression.md), spend `TN` directly across 9 attributes, and respec `100%` anytime with a *Marrow-Cleansing Elixir*.
- **7-Rank Timed Skill Mastery:** Train 15 active and passive skills over real time — even offline — at the Skill Master, or master ranks instantly with skill tomes.
- **Quests, Codex & Pets:** Complete a [55-quest story chain](docs/quests.md) `[L]`, take 8-tier daily bounties, unlock drop tables and [40 achievements / 15 titles](docs/achievements.md) in the `[J]` Codex, and tame [pets](docs/pets.md) that fight beside you.

<div align="center">

![Character Sheet and Potential Upgrade Preview](docs/screenshots/readme_character_en.png)

</div>

---

## 🎒 Gear, Crafting and Homestead

- **6 Gear Tiers & The Forge:** Collect Wood → Legendary gear across a 42-slot inventory and 27/54-slot chests; [enhance to `+10`](docs/enhancement.md), roll [enchantments](docs/enchanting.md), [socket gems](docs/gem-sockets.md), and repair durability.
- **Building & Base Defence:** Place blueprints and [build persistent homes](docs/building.md), furnaces, forges, stoves, alchemy tables, and beds outside villages — then sound the war horn for [base defence](docs/base-defence.md) against 5 siege waves.
- **Survival, Farming, Fishing & Economy:** Manage real-time [hunger, rest, and mood](docs/survival-needs.md); [farm 6 crops](docs/farming.md), [fish](docs/fishing.md), hunt treasure maps, and trade in an inflation-controlled [Gold & Diamond economy](docs/economy.md).

<div align="center">

![Blacksmith Forge with Enhance, Enchant and Gems Tabs](docs/screenshots/readme_forge_en.png)

</div>

---

## 🌐 Multiplayer, Social and Modding

- **Parties, Guilds & PvP:** Five-player [parties](docs/party.md) with shared rewards, 50-member [guilds](docs/social.md) with officer ranks and vaults, scheduled [Guild Wars](docs/guild-war.md), and zero-loss [1v1 Duels](docs/duels.md).
- **Commerce, Chat & Festivals:** Live two-sided [player trading](docs/trade.md), [Auction House](docs/auction-house.md), item and gold [Mail](docs/mail.md), bilingual multi-channel chat, and lunar-calendar [Seasonal Events](docs/seasons.md).
- **Community Modding:** AOT-safe config, vector art, audio, and localization [mod packs](docs/modding/README.md) synced automatically from server to client.

<div align="center">

![Social Hub and Guild Management](docs/screenshots/social_guild.png)

</div>

---

Explore the [documentation index](docs/README.md), [system architecture](ARCHITECTURE.md), and [contributing guide](CONTRIBUTING.md). Licensed under [Apache-2.0](LICENSE).

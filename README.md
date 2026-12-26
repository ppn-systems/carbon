# Carbon

> **A 2.5D open-world MMORPG** — procedurally generated worlds, real-time multiplayer combat, survival needs, player-built towns, and uncapped classless progression.

<p align="center">
  <b>English</b> · <a href="README.vi.md">Tiếng Việt</a> · <a href="docs/README.md">Documentation</a> · <a href="ARCHITECTURE.md">Architecture</a> · <a href="CONTRIBUTING.md">Contributing</a> · <a href="LICENSE">License (Apache-2.0)</a>
</p>

<div align="center">

![River Village in Carbon](docs/screenshots/readme_world_en.png)

</div>

Carbon is a persistent multiplayer RPG built in .NET 10 (Native AOT server + Silk.NET OpenGL client) where every world is generated deterministically from a seed. You start with nothing — no class, no level cap, and no gear level locks — and carve your own path through exploration, combat, crafting, building, and trade.

**Explore:** [World](#-living-procedural-world) · [Combat & Bosses](#-combat-monsters-and-end-game) · [Progression](#-classless-progression-and-companions) · [Gear & Homestead](#-gear-crafting-and-homestead) · [Multiplayer](#-multiplayer-social-and-modding) · [Play Locally](#-play-locally)

---

## 🌍 Living Procedural World

Every world shares the same seeded terrain generator on both server and client across **16 biomes** — from Lush Plains, Blossom Woods, and Red Mesa to Frozen Tundra, Volcanic Ashland, and Deep Ocean.

- **Terrain & Caverns:** Mountains, erosion valleys, flowing rivers with bridges, mountain roads, and dark multi-chamber underground caverns with boss crypts and floor traps.
- **Villages & Skyhaven:** Regional villages built from real interiors with entrance signs and restocking no-arbitrage traders, plus the floating **Skyhaven Sanctuary** hub and airship travel ([villages](docs/villages-and-traders.md), [travel](docs/travel-and-shrines.md)).
- **Day/Night & Weather:** A 10-minute day/night cycle with warm dynamic lighting at night, plus rain puddles, snow, lightning, and shelter mechanics ([weather](docs/weather.md)).
- **Oceans, Mounts & World Map:** Wading, swimming, and diving depth tiers, **sailing boats**, **mounts**, waystones, and an interactive **World Map `[M]`** ([boats](docs/boats.md), [mounts](docs/mounts.md)).

<div align="center">

![Lantern-Lit Village Stall at Night](docs/screenshots/readme_night_en.png)

</div>

---

## 💥 Combat, Monsters and End-Game

Every swing, projectile, and spell is **server-authoritative** across a three-phase loop (**Windup → Active → Recovery**) with melee combos, AoE spells, stamina stagger, hit-stop feedback, and status effects.

- **45 Creature Species:** Land, cavern, and ocean ecosystems with tactical pack AI, kiting, night aggression, and elite mini-bosses ([monsters](docs/monsters.md), [monster AI](docs/monster-ai.md)).
- **World Bosses, Tower & Rifts:** 9 regional and abyssal lair bosses, a scheduled server-wide **World Boss** every two hours, a 30-floor solo **Challenge Tower**, and timed **Party Rifts** with random modifiers ([world boss](docs/world-boss.md), [challenge tower](docs/challenge-tower.md), [rifts](docs/rifts.md)).

<div align="center">

![Carbon Monster Rigs and Attack Showcase](docs/screenshots/monsters_showcase.png)

![World Bosses Animation and Enrage](docs/screenshots/bosses_showcase.png)

</div>

---

## 🧙 Classless Progression and Companions

- **Uncapped Power (`SM`) & Potential (`TN`):** Start classless with no level cap and no equipment level locks. Ascend through **12 Dark Fantasy Power Realms**, spend `TN` directly across **9 attributes**, and respec `100%` anytime with a *Marrow-Cleansing Elixir* ([progression](docs/progression.md)).
- **7-Rank Timed Skill Mastery:** Train 15 active and passive skills over real time (including offline) at the Skill Master, or master ranks instantly with skill tomes.
- **Quests, Codex & Pets:** Complete a **55-quest story chain** `[L]`, take 8-tier daily bounties, unlock drop tables and **40 achievements / 15 titles** in the `[J]` Codex, and tame **pets** that fight beside you ([quests](docs/quests.md), [achievements](docs/achievements.md), [pets](docs/pets.md)).

<div align="center">

![Character Sheet and Potential Upgrade Preview](docs/screenshots/readme_character_en.png)

</div>

---

## 🎒 Gear, Crafting and Homestead

<div align="center">

![Carbon Item Catalog](docs/screenshots/items_showcase.png)

</div>

- **6 Gear Tiers & The Forge:** Collect Wood → Legendary gear across a 42-slot inventory and 27/54-slot chests; enhance to **`+10`**, roll **enchantments**, socket **gems**, and repair durability ([enhancement](docs/enhancement.md), [enchanting](docs/enchanting.md), [gem sockets](docs/gem-sockets.md)).
- **Building & Base Defence:** Place blueprints and build persistent homes, furnaces, forges, stoves, alchemy tables, and beds outside villages — then sound the war horn to defend against **5 siege waves** ([building](docs/building.md), [base defence](docs/base-defence.md)).
- **Survival, Farming, Fishing & Economy:** Manage real-time **Hunger, Rest, and Mood**; farm 6 crops, fish, hunt **treasure maps**, and trade in an inflation-controlled **Gold & Diamond** economy ([survival](docs/survival-needs.md), [farming](docs/farming.md), [fishing](docs/fishing.md), [economy](docs/economy.md)).

<div align="center">

![Blacksmith Forge with Enhance, Enchant and Gems Tabs](docs/screenshots/readme_forge_en.png)

</div>

---

## 🌐 Multiplayer, Social and Modding

- **Parties, Guilds & PvP:** 5-player parties with shared rewards, 50-member guilds with officer ranks and vaults, scheduled **Guild Wars**, and zero-loss **1v1 Duels** ([party](docs/party.md), [social](docs/social.md), [guild war](docs/guild-war.md), [duels](docs/duels.md)).
- **Commerce, Chat & Festivals:** Live two-sided **player trading**, **Auction House**, item/gold **Mail**, bilingual multi-channel chat, and lunar-calendar **Seasonal Events** ([trade](docs/trade.md), [auction house](docs/auction-house.md), [mail](docs/mail.md), [seasons](docs/seasons.md)).
- **Community Modding:** AOT-safe config, vector art, audio, and localization packs (`.cpack`) synced from server to client ([modding guide](docs/modding/README.md)).

<div align="center">

![Social Hub and Guild Management](docs/screenshots/social_guild.png)

</div>

---

## 🚀 Play Locally

**Prerequisites:** [.NET 10 SDK](https://dotnet.microsoft.com/download) and an OpenGL 3.3-capable desktop GPU.

```bash
# Launch the Desktop client (supports offline Singleplayer out of the box and Multiplayer servers)
dotnet run --project desktop/Carbon.Desktop -c Release
```

To host a dedicated multiplayer server (SQLite by default, or PostgreSQL via Docker Compose):

```bash
dotnet run --project server/Carbon.Host -c Release
# or: docker compose -f deploy/docker-compose.yml up --build
```

See [docs/server-operations.md](docs/server-operations.md), [ARCHITECTURE.md](ARCHITECTURE.md), and [CONTRIBUTING.md](CONTRIBUTING.md) for architecture, persistence, and contribution details. Licensed under [Apache-2.0](LICENSE).

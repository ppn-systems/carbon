# Carbon Documentation Index

Active design specifications, architecture decision records, balance reports, and modding guides for Carbon. For high-level repository architecture and module boundaries, start with [`ARCHITECTURE.md`](../ARCHITECTURE.md) and [`AGENTS.md`](../AGENTS.md).

## Gameplay & Combat (`gameplay/`)

- [progression.md](gameplay/progression.md) — Uncapped 64-bit Power (`SM`) & Potential (`TN`), Power Realms, direct attributes, derived stats, and timed skill mastery ([ADR-080](adr/ADR-080-power-potential-progression-and-timed-skill-mastery.md)).
- [economy.md](gameplay/economy.md) — Gold & Diamond faucets/sinks, loot rolls, station crafting, gear tiers, and grind curves.
- [smelting.md](gameplay/smelting.md) — Time-based furnace smelting, fuel units, and the ore-to-ingot ladder ([ADR-053](adr/ADR-053-smelting-furnace.md)).
- [enhancement.md](gameplay/enhancement.md) — Forge enhancement odds, catalysts, protection scrolls, and sheen visuals ([ADR-024](adr/ADR-024-forge-enhancement-outcomes.md)).
- [enchanting.md](gameplay/enchanting.md) — Enchantment pool, category budgets, scrolls, and exponential gold sink ([ADR-052](adr/ADR-052-enchanting.md)).
- [gem-sockets.md](gameplay/gem-sockets.md) — Sockets on weapons and armour, gems and their levels, forge actions ([ADR-093](adr/ADR-093-gem-sockets.md)).
- [world-rules.md](gameplay/world-rules.md) — Difficulty, rates and festival of a singleplayer world ([ADR-202](adr/ADR-202-rules-of-ones-own-world.md)).
- [monsters.md](gameplay/monsters.md) — Land, water, and cavern creatures, world and crypt bosses, attack timelines, and level scaling.
- [monster-ai.md](gameplay/monster-ai.md) — Deterministic tactical AI state machine, kiting, melee surrounding, and pack aggro.
- [world-boss.md](gameplay/world-boss.md) — The scheduled boss and the horn of a singleplayer world: schedule, scaling, who is rewarded and what the client shows ([ADR-102](adr/ADR-102-scheduled-world-boss.md), [ADR-201](adr/ADR-201-a-horn-for-the-world-boss.md)).
- [challenge-tower.md](gameplay/challenge-tower.md) — Solo floors without a top, each paying once, and arenas ([ADR-095](adr/ADR-095-challenge-tower.md), [ADR-225](adr/ADR-225-a-tower-without-a-top.md)).
- [rifts.md](gameplay/rifts.md) — Timed runs, alone or in a party, with random rules and a daily gold reward ([ADR-106](adr/ADR-106-party-rifts.md), [ADR-189](adr/ADR-189-a-rift-for-one.md)).
- [quests.md](gameplay/quests.md) — The quest chain: what counts, rewards and the quest book ([ADR-107](adr/ADR-107-quest-chain.md), [ADR-121](adr/ADR-121-quest-chapters-6-to-10.md)).
- [achievements.md](gameplay/achievements.md) — Achievements, titles, the codex tab and how progress is counted ([ADR-108](adr/ADR-108-achievements-and-titles.md)).
- [pets.md](gameplay/pets.md) — Taming, caring for and fighting beside a pet ([ADR-104](adr/ADR-104-pets.md)).
- [death-and-leaving.md](gameplay/death-and-leaving.md) — Protection after standing up and staying in the world when quitting a fight ([ADR-124](adr/ADR-124-fair-fights.md)).
- [resting.md](gameplay/resting.md) — Lying down in a bed and sitting, what others see and what ends a rest ([ADR-206](adr/ADR-206-asleep-in-the-bed.md)).

## World, Homestead & Survival (`world/`)

- [villages-and-traders.md](world/villages-and-traders.md) — Procedural faction settlements, deterministic restocking traders, and village blacksmiths.
- [travel-and-shrines.md](world/travel-and-shrines.md) — Waystones, crypt chests and shrines.
- [weather.md](world/weather.md) — Changing weather, rain effects, lightning and shelter ([ADR-091](adr/ADR-091-weather-with-gameplay-effect.md)).
- [survival-needs.md](world/survival-needs.md) — Hunger, food spoilage, rest/beds, mood modifiers, and starvation rules.
- [building.md](world/building.md) — Tile construction lifecycle, Builder's Hammer, smart autotiling, room bonuses, and permissions.
- [base-defence.md](world/base-defence.md) — Guard post, war horn, monster waves, rebuilding and the victory reward ([ADR-096](adr/ADR-096-base-defence-waves.md)).
- [farming.md](world/farming.md) — Farm plots, crops, water and rain, cooking and the gold limit ([ADR-103](adr/ADR-103-farming.md)).
- [fishing.md](world/fishing.md) — Rods, fish, bite timing, the contest, cooking and the gold limit ([ADR-083](adr/ADR-083-fishing.md), [ADR-208](adr/ADR-208-a-fish-that-fights.md)).
- [boats.md](world/boats.md) — Held boats: speed on water, what is refused on board, wear and prediction ([ADR-094](adr/ADR-094-boats.md)).
- [mounts.md](world/mounts.md) — Held mounts: speeds, being thrown by a hit, where no one rides ([ADR-105](adr/ADR-105-mounts.md)).
- [mines.md](world/mines.md) — Cave entrances, the five kinds of mine, traps, crypt chests and miner's caches ([ADR-194](adr/ADR-194-mines-worth-the-way-down.md)).
- [gloam-stalker.md](world/gloam-stalker.md) — The creature that follows a lone player under the mines ([ADR-231](adr/ADR-231-the-one-that-follows.md)).
- [underworld.md](world/underworld.md) — The shafts under the mines, the four regions below and the ways back up ([ADR-227](adr/ADR-227-a-world-under-the-mines.md)).
- [outposts.md](world/outposts.md) — Camps and ruins held by monsters: garrison, war banner and what stays freed ([ADR-205](adr/ADR-205-land-one-wins-back.md)).
- [treasure.md](world/treasure.md) — Treasure maps: the circle, digging, guards, drops and value ([ADR-088](adr/ADR-088-treasure-maps.md)).

## Multiplayer, Social & Commerce (`social/`)

- [chat.md](social/chat.md) — Always-on chat panel, channels, Diamond World fee, rate-limit mutes, and `ISystemNoticeService` ([ADR-058](adr/ADR-058-chat.md)).
- [social.md](social/social.md) — Social & Guild Hub, Friends, Guild ranks, Guild Directory, and presence metadata ([ADR-060](adr/ADR-060-friends-guilds.md), [ADR-066](adr/ADR-066-social-hub-guild-directory-and-presence-metadata.md)).
- [local-network.md](social/local-network.md) — Opening an own world to friends, how they find it and what to do when they cannot ([ADR-203](adr/ADR-203-friends-on-the-same-network.md)).
- [party.md](social/party.md) — Parties: invites, shared Power, gold and drops, the party frame and `/p` ([ADR-101](adr/ADR-101-party.md)).
- [trade.md](social/trade.md) — Atomic face-to-face player-to-player item and gold trading ([ADR-059](adr/ADR-059-p2p-trade.md)).
- [auction-house.md](social/auction-house.md) — Buy-now listings, fee and tax, and the claim box ([ADR-086](adr/ADR-086-auction-house.md)).
- [mail.md](social/mail.md) — Letters with items and gold, postage, limits and the return of unclaimed letters ([ADR-110](adr/ADR-110-mail.md)).
- [duels.md](social/duels.md) — Consensual duels that cost the loser nothing ([ADR-084](adr/ADR-084-consensual-duels.md)).
- [guild-war.md](social/guild-war.md) — Scheduled wars between two guilds for renown ([ADR-097](adr/ADR-097-guild-war.md)).
- [seasons.md](social/seasons.md) — Vietnamese-calendar events: tokens, the festival shop, decorations and fireworks ([ADR-109](adr/ADR-109-seasonal-events.md)).

## Technical, Operations & Art (`technical/`, `art/`, `balance/`, `modding/`)

- [architecture.md](technical/architecture.md) — How the server world is composed from feature classes ([ADR-111](adr/ADR-111-world-features-as-classes.md)).
- [persistence.md](technical/persistence.md) — SQLite and PostgreSQL, backup and restore, and how to run the store tests on PostgreSQL.
- [performance.md](technical/performance.md) — How to measure the server tick and the client frame, current numbers, and next candidates.
- [server-operations.md](technical/server-operations.md) — Status, health check and stopping a dedicated server.
- [server-settings.md](technical/server-settings.md) — `server.ini`: limits per client address, password hashing and config reload.
- [client-diagnostics.md](technical/client-diagnostics.md) — The client's log file, ping display and debug panel.
- [audio.md](technical/audio.md) — OpenAL Soft client audio engine, buses, voice pool, ducking, and LUFS mastering ([ADR-057](adr/ADR-057-audio.md)).
- Art & UI guides (`art/`): [character-bodies.md](art/character-bodies.md) · [combat-animation.md](art/combat-animation.md) · [graphics-quality.md](art/graphics-quality.md) · [hud-ui.md](art/hud-ui.md) · [look.md](art/look.md) · [menu-ui.md](art/menu-ui.md).
- [balance/README.md](balance/README.md) & [balance/balance-report.md](balance/balance-report.md) — Whole-game `Carbon.BalanceSim` simulation across the Power Realms and gear tiers.
- [modding/README.md](modding/README.md) ([Tiếng Việt](modding/README.vi.md)) — AOT-safe community modding platform, server resource sync, and `Carbon.ModTool`.

## Decisions, Prompts & Archive

- [`adr/`](adr/) — Sequential Architecture Decision Records, one file per decision.
- [`execution/`](execution/) — Numbered execution prompts.
- [`archive/`](archive/README.md) — Completed execution prompts (`execution/`), historical audit snapshots ([2026-11-audits.md](archive/2026-11-audits.md), [2026-12-ui-audit.md](archive/2026-12-ui-audit.md)), and index of superseded ADR clauses. Never implement from archive.

# Gameplay configuration

Every gameplay config document lives here as `<name>.json`, one document per domain
(`progression.json` (level curve, attributes, power realms, skill training durations and singleplayer kill training speed-up, [progression](../../docs/gameplay/progression.md)), `items.json`, `monsters.json`, `loot.json`, `recipes.json`, `needs.json`, `structures.json`, `crafting_fees.json` (station fees, synced to clients so they can show them, [ADR-115](../../docs/adr/ADR-115-synced-crafting-fees.md)), `economy.json` (server-only; its `auction` block: fee, tax and limits, [auction house](../../docs/social/auction-house.md); `designTargets.wayUp`: the hours of the last Power Realms and the limits of a stage, read by the balance simulation only, [ADR-186](../../docs/adr/ADR-186-the-long-way-up.md)),
`mines.json` (the kinds of mine, built into server and client, so an edit needs a new build, [mines](../../docs/world/mines.md)),
`enhancement.json` (forge outcomes, [enhancement](../../docs/gameplay/enhancement.md)), `repair.json` (repair
materials, fees and durability warning shares, [ADR-028](../../docs/adr/ADR-028-material-repair-per-item.md), [ADR-035](../../docs/adr/ADR-035-items-break-at-zero-durability.md)), `stamina.json` (action costs,
sprint and regen, [ADR-033](../../docs/adr/ADR-033-hardcore-stamina.md)), `props.json` (what each breakable prop drops (`harvest`), and how long harvested flora and
spawn forage take to come back; stone and ore never do, [ADR-040](../../docs/adr/ADR-040-tree-regrowth-stages-saplings-and-permanent-stone.md)), `quests.json` (the quest chain and its rewards, [quests](../../docs/gameplay/quests.md)), `races.json` (playable races, their body types,
appearance options and stat changes; append-only, [ADR-042](../../docs/adr/ADR-042-data-driven-races-body-types-and-character-looks.md)), `item_sets.json` (armor set members and bonuses,
[ADR-087](../../docs/adr/ADR-087-armour-set-bonuses.md)), `gems.json` (sockets per tier, drilling chances, gold and bit, gem values, the item of each gem and level, forge fees and gems per cut,
[ADR-093](../../docs/adr/ADR-093-gem-sockets.md), [ADR-197](../../docs/adr/ADR-197-strike-until-it-rises.md), [ADR-198](../../docs/adr/ADR-198-more-gems.md)), `fishing.json` (server-only fish table, rod timings and contest: the `zone` of each rod as a share of the track, the `difficulty` and `temperament` of each fish, and the rates of the `fight` block, [ADR-083](../../docs/adr/ADR-083-fishing.md), [ADR-208](../../docs/adr/ADR-208-a-fish-that-fights.md)), `tower.json` (server-only challenge tower floors, waves and weekly rewards, [ADR-095](../../docs/adr/ADR-095-challenge-tower.md)), `village_chests.json` (server-only pools, chances and gear odds of village and shrine chests, [ADR-072](../../docs/adr/ADR-072-storage-chests-and-house-furnishing.md)), `rift.json` (server-only party rift rooms, clock and rewards, [ADR-106](../../docs/adr/ADR-106-party-rifts.md)), `seasons.json` (server-only event calendar and token drop, [ADR-109](../../docs/adr/ADR-109-seasonal-events.md)), `festival.json` (festival keeper, goods, prices, costume and Skyhaven decorations), `world_boss.json` (server-only world boss schedule, health, horn, qualifying and reward rules, [ADR-102](../../docs/adr/ADR-102-scheduled-world-boss.md), [ADR-201](../../docs/adr/ADR-201-a-horn-for-the-world-boss.md)), `pets.json` (server-only taming, growth, combat and food numbers of pets, [ADR-104](../../docs/adr/ADR-104-pets.md)), `farming.json` (crops, water time, plot limit and tools, synced to clients, [ADR-103](../../docs/adr/ADR-103-farming.md)), `farming_odds.json` (server-only harvest yield and bonus seed), `outposts.json` (server-only garrisons of the outposts, [outposts](../../docs/world/outposts.md)), `weather.json` (server-only weather shares, rain effects and lightning, [ADR-091](../../docs/adr/ADR-091-weather-with-gameplay-effect.md)), ...).

- The host loads this folder at start (`CARBON_CONFIG_DIR` overrides it), builds its own domains from it, hashes each
  synced document and sends clients a manifest. Clients download only the documents whose cached hash differs.
- The host reloads a changed file while it runs (`CARBON_CONFIG_HOT_RELOAD=0` turns that off): the server tables and the
  manifest switch together, signed-in clients fetch only the changed documents, and an invalid edit changes nothing.
  Which files need a restart is in
  [server settings](../../docs/technical/server-settings.md#reloading-the-config-while-the-server-runs).
- Clients never ship or hardcode these files. They cache them (`CARBON_CONFIG_CACHE`) and read them from
  `IWorldSession.GameConfig` (`ConfigCatalog`) after sync.
- Names: `[a-z0-9_-]`, max 64 characters. Content: strict JSON (no comments, no trailing commas, no duplicate keys).
- Each domain owns its own file. CI (`ResourcesConfigTests`) rejects invalid JSON or names.

See [ADR-014](../../docs/adr/ADR-014-server-authoritative-config.md).

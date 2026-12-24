# Carbon

> **A 2.5D open-world MMORPG** — procedurally generated worlds, real-time multiplayer combat, survival needs, village economies, and deep character progression.

<p align="center">
  <b>English</b> · <a href="README.vi.md">Tiếng Việt</a> · <a href="CONTRIBUTING.md">Contributing</a> · <a href="LICENSE">License (Apache-2.0)</a>
</p>

<div align="center">

![Monsters Showcase](docs/screenshots/monsters_showcase.png)

</div>

---

## About the Game

Carbon is an open-world multiplayer RPG where every world is procedurally generated from a seed. Biomes stretch from lush plains and ancient forests to frozen tundra and volcanic ashlands. You start with nothing — no class, no gear — and carve your own path through exploration, combat, crafting, and trade. The world keeps running whether you are logged in or not.

**Explore:** [Living World](#-a-living-procedurally-generated-world) · [Combat](#%EF%B8%8F-combat) · [Monsters](#-monsters) · [Character](#-character--progression) · [Items & Gear](#-items--equipment) · [Survival](#-survival-needs) · [Villages](#-villages--traders) · [Building](#-player-building) · [Economy](#-economy) · [Day/Night](#-day--night-cycle) · [Water](#-water--swimming) · [Multiplayer](#-multiplayer) · [Play Locally](#-play-locally)

---

## 🌍 A Living, Procedurally Generated World

Every Carbon world is seeded. Mountains, rivers, biomes, villages, ruins, and mine shafts are placed by the same generator on every machine, so the map you explore is always the same for a given seed.

**Biomes:** Lush Plains · Ancient Forest · Blossom Woods · Tropical Jungle · Misty Swamp · Savanna · Dune Desert · Red Mesa · Beach Sand · Rocky Coast · Frozen Tundra · Alpine Peaks · Volcanic Ashland · Shallow Water · Deep Ocean · Subterranean Caverns

**World features:**
- Rugged terrain with mountains, ridges, erosion valleys, and coastal lowlands
- Rivers that flow naturally from highlands to the sea
- Roads that bridge across rivers and wind through mountain passes
- Villages, Skyhaven Sanctuary hub, ancient ruins, bandit camps, watchtowers, and boss arenas
- Procedural cave entrances leading into dark multi-chamber underground caverns with boss crypts, guarded chests, and floor traps
- Waystones, home recall scrolls, dynamic handheld/wall torches, and an in-game `[J]` Bestiary & World Atlas Codex
- Ore deposits that respawn over time
- Cliffs, ramps, and elevation tiers with smooth terrain transitions

---

## ⚔️ Combat

Every hit, swing, and spell is resolved fairly — the server decides the outcome and both players see the same result.

<div align="center">

![Hero Attack Filmstrips](docs/screenshots/hero_attacks.png)

![Hero Impact and Hit-Stop](docs/screenshots/hero_impact.png)

</div>

**Weapons:** bare hands, axes, swords (+0 to +10 enhancement), pickaxes, bows, staffs  
**Mechanics:**
- Three-phase attack loop: **Windup → Active → Recovery**
- Melee with cone hit areas, ranged projectiles, AoE spells
- Hit-stop feedback, swing VFX trails, impact particles
- Combo chains — sword swings shift between forehand, backhand, and thrust
- **Stamina** drains on attacks and sprinting; full stamina depletion causes a stagger
- Crits scale with Critical mastery; attack speed, move speed, and evasion scale with Agility
- Status effects: Poisoned, Slowed, Stunned, Burning, Frostbite, Bleeding, Blindness, Weakness, Drowning, plus Alchemy wards & meals (Night Vision, Dungeon Ward, Hearty Meal)

---

## 👾 Monsters

<div align="center">

![Monsters Day/Night/Elite](docs/screenshots/monsters_day_night_elite.png)

![Region and Biome Monsters](docs/screenshots/monsters_showcase_round4.png)

</div>

Monsters are fully animated, each with their own attack patterns, biome habitats, and **elite variants** that act as powerful mini-bosses. At night, all monsters gain glowing eyes, aura effects, a wider detection range, and increased aggression.

| Monster | Attack Style | Elite / Pack |
| :--- | :--- | :--- |
| Wild Slime | Melee, Leap, Poison Spell | Slime King (Elite) |
| Frost Wolf | Leap pounce | Orc Warlord (Elite) |
| Skeleton Archer | Ranged bow shot | — |
| Rock Golem | Heavy slam cone | — |
| Ash Wraith | Eruption spell | — |
| Orc Shaman | Hex cone, projectile bolt | — |
| Crimson Demon | Leap slam | — |
| Death Knight | Healing frost nova, cleave | Slime-pack ally |
| **Biome Signatures** | **Thornback Boar, Moss Warden, Bog Lurker, Dune Scorpion, Shade Panther, Bloom Moth, Cinder Salamander, Storm Harpy** | Biome-native abilities & drops |
| **Region & Pack Creatures** | **Tide Reaver, Sand Crawler, Stalker Hound, Gnoll Raider & Trapper, Dust Djinn, Sand Wyrm, Tundra Yeti, Reef Siren** | Pack hunting, kiting & ambushes |

<div align="center">

![Monster Attack Phase Timelines](docs/screenshots/monsters_attack_phases.png)

</div>

Monsters hunt in packs, call for nearby allies, return to their territory if you run, and flee when near death. They scale up in level and power the further you venture from the starting area.

### Underwater World

<div align="center">

![Water Creatures](docs/screenshots/water_creatures.png)

</div>

Wading into the ocean reveals a layered ecosystem: Shore Crabs on the beach, Piranha Slimes in shallow water, Drift Jellies in the medium depths, Abyss Eels in the deep, and the **Abyss Leviathan** — a telegraphed boss with three distinct attack patterns that guards its lair in the ocean abyss.

On land, eight world bosses guard lairs across Carbon's regions: the **Crimson Overlord** (volcanic ashlands & red mesa), **Glacial Titan** (frozen tundra & alpine peaks), **Elder Rootwarden** (ancient forests), **Mire Matriarch** (swamps & jungles), **Tempest Roc** (alpine peaks), plus the phased bosses **Sun Scarab Pharaoh** (dune desert), **Tidecaller Hydra** (coastal plains), and **Gnoll Warchief** (savanna). Each features telegraphed attacks, an enrage aura below 45% HP, and unique high-tier loot ([docs/monsters.md](docs/monsters.md) §2.1).

<div align="center">

![World Bosses](docs/screenshots/bosses_showcase.png)

![Phased Bosses](docs/screenshots/bosses_showcase_2.png)

![Land Lair Bosses](docs/screenshots/bosses_showcase_3.png)

![Boss Attack Patterns](docs/screenshots/boss_attack_phases.png)

</div>

---

## 🧙 Character & Progression

You start classless with no fixed level cap and no equipment level locks. Every damaging strike and monster kill awards uncapped **Power (`SM`)** and **Potential (`TN`)**:

- **12 Dark Fantasy Power Realms:** Progress from *Forsaken Stray* (`0 SM`) through *Abysswalker* and *Dreadlord of Dusk* up to *Abyssal Elder God* (`200B+ SM`), unlocking higher attribute step caps and overhead realm titles.
- **9 Direct Attributes:** Spend Potential (`TN`) directly on the exact stats your build wants — 6 uncapped core attributes plus 3 capped special attributes (`20` steps max):

| Attribute | Category | Effect per Step |
| :--- | :--- | :--- |
| **Max Health / Max Mana** | Core | `+24` Max HP / `+20` Max MP |
| **Attack / Spell Power** | Core | `+3%` Physical Attack / `+3%` Spell Power |
| **Defense / Magic Resist** | Core | `+2.0` Physical Defense / `+2.0` Magic Resist |
| **Max Stamina** | Special (20 max) | `+10` Max Stamina |
| **Critical** | Special (20 max) | `+1%` Crit Chance, `+3%` Crit Damage |
| **Agility** | Special (20 max) | `+1%` Attack Speed, `+0.75%` Move Speed, `+2.0` Evasion |

- **100% Potential Respec (`Marrow-Cleansing Elixir`):** Brew at an Alchemy Bench, loot from subterranean Boss Crypts and World Bosses, or acquire at the Diamond Tome Shop to reset all 9 attributes and refund `100%` of spent Potential (`TN`) directly from your hotbar or the Character Sheet `[C]` confirmation modal while keeping Power (`SM`) and learned skills intact.
- **7-Rank Timed Skill Mastery & Tome Shop:** Train all 15 active and passive skills from Rank 1 to Rank 7 (`Cấp 1–7`) over real time (including offline) at the **Skill Master NPC**, or master them instantly using stackable skill tomes from the Diamond Tome Shop.
- **Daily Bounties & `[J]` Codex:** Take on 8-tier repeatable daily bounty contracts at settlement bounty boards, and track all 45 monster species (with 3 knowledge tiers & drop tables), 16 biomes, and discovered items in your `[J]` Codex.

### Profile & Character Look

<div align="center">

![Hero Body Types](docs/screenshots/hero_bodies.png)

</div>

Customize your hero name, race, body type, hair style, hair color, eye color, and skin tone right from the Title Screen profile studio — then jump straight into Singleplayer worlds (Survival or Creative Mode) or Multiplayer servers without intermediate roster screens. Armor visually layers on top of your character in the world.

---

## 🎒 Items & Equipment

<div align="center">

![Item Catalog](docs/screenshots/items_showcase.png)
![Item Catalog, page 2](docs/screenshots/items_showcase_2.png)
![Item Catalog, page 3](docs/screenshots/items_showcase_3.png)
![Item Catalog, page 4](docs/screenshots/items_showcase_4.png)

</div>

The 42-slot inventory (hotbar + backpack + 4 armor slots + 2 accessory slots), paired with 27-slot single and 54-slot double storage chests, holds everything from raw resources to legendary gear with no arbitrary player level gates. Items drop from monsters on the ground and are picked up automatically when you walk close.

**Equipment tiers:** Wood → Stone → Copper → Iron → Crystal → Legendary  
**Enhancement & Enchanting:** Every weapon and armor piece can be upgraded to **+10** at a forge (with escalating cost and risk — high-level failures can downgrade or destroy the item) and infused with **runes** for specialized combat bonuses. Upgraded weapons emit distinct elemental glows directly on your character.  
**Durability:** Gear wears down in combat. Items break permanently at zero durability; a blacksmith or repair station can restore them using materials.  
**Favourites:** `Alt`+click an item in the bag to mark it with a star, saved per character on the client. Adding materials to the trade basket and storing matching items in a chest skip favourites; dropping, destroying or selling one by hand asks first.  
**Pinned recipes and sources:** pin up to 3 recipes in the crafting window to follow materials and fee under the quest tracker. Item tooltips and missing-material rows say where each raw material is found; clicking a crafted ingredient opens its recipe.

<div align="center">

![Blacksmith Forge Enchanting](docs/screenshots/enchanting_panel.png)

![Enhanced Weapon Glows and Armor Sets](docs/screenshots/forge_enchant_held.png)

![Hotbar and Gear Durability](docs/screenshots/hotbar_durability.png)

</div>

---

## 🌾 Survival Needs

Carbon is not a pure combat RPG. Your character has three survival needs that run in real time:

| Need | Drain | Effect when empty |
| :--- | :--- | :--- |
| **Hunger** | 1 food unit / min at rest, up to ×2.5 while swimming | Starving: damage over time, death in 10 minutes |
| **Rest** | Drains while active, refills while sitting or sleeping | Tired: reduced stamina cap and regen |
| **Mood** | Affected by hunger, rest, and status effects | Low mood penalizes all regeneration |

Eating food (cooked meat, bread, arcane pie, roast meat) restores hunger and grants **Well Fed** buffs that temporarily boost stats.

---

## 🏘️ Villages & Traders

Procedurally generated villages dot the world, each built from real structures — walls, doors, floors, roofs, and furnished interiors. Each village type (Temperate, Desert, Snow, Swamp) uses a matching material palette. Inside you'll find:

- **Market Stall** — general goods trader with rotating stock
- **Smithy** — buys and sells weapons, armor, tools; offers blacksmith repair
- **Store** — crafting materials and consumables
- **Houses** — with furniture, beds, and workbenches

Trader stock restocks on its own schedule. Prices follow a **no-arbitrage economy**: buying from one vendor and reselling to another always loses gold. Village buildings are faction-owned and cannot be demolished by players.

---

## 🔨 Player Building

Place, build, and deconstruct your own structures anywhere in the open world (outside village territory).

```
Blueprint → deliver materials → Frame → apply construction work → Complete
```

**Available structures:** Wood/Sandstone/Stone walls, doors, floors, pillars, forges, furnaces, workbenches, stoves, alchemy tables, beds, and more.

<div align="center">

![Furnace Smelting UI](docs/screenshots/furnace_window_en.png)

</div>

Structures are persistent in the world and visible to all nearby players. Only the owner (or a permitted player) can demolish. Deconstructing returns 75% of materials; a structure destroyed in combat drops 25%.

**Tree regrowth:** Cut trees leave stumps that grow through sapling → young tree → mature tree over time. Saplings can be planted to start a grove.

---

## 💰 Economy

Two currencies: **Gold** (soft, from monster drops and vendor sales) and **Diamonds** (hard, from elite kills, boss kills, and deep-zone ore veins).

Gold rewards grow with your level but not proportionally, so high-level content stays meaningful without making lower-level gold worthless. Four natural sinks — vendor markups, repair fees, crafting station fees, and consumables — keep the economy from inflating over time.

Crafting at a station lets you turn raw materials into equipment, food, and structure kits. Crafting always costs more than the output is worth at a vendor (intentionally), so the value comes from gear that isn't available for sale.

---

## 🌙 Day / Night Cycle

The world clock runs in real time. A full day takes 10 minutes. At night:
- Ambient light shifts to deep blue; lanterns, campfires, and lit furnaces cast warm pools of light
- Monsters gain eye glow, aura overlays, +25% detection range, and increased aggression
- Certain creature types spawn exclusively at night
- The sky fills with stars and a moon cycle

Rain weather also overlays the world, changing the atmosphere and draining stamina faster.

<div align="center">

![Lit Furnace at Night](docs/screenshots/furnace_lit_night.png)

</div>

---

## 🌊 Water & Swimming

Walking into the ocean transitions through three depth tiers:

| Tier | Behavior |
| :--- | :--- |
| **Wading** | Normal movement, slightly slower |
| **Swimming** | Stroke animation, 2.5× hunger drain |
| **Diving** | Underwater visibility, **Drowning** status builds |

Deep water past the continental shelf leads to the abyss — pitch dark, with only the Abyss Leviathan for company.

---

## 🌐 Multiplayer

Carbon is a persistent online world. All players share the same map and can see, fight alongside, chat, form guilds, or trade with each other in real time.

- **Direct Player Trading:** Swap gear, materials, and gold safely through a live two-sided trade window with lock & confirmation
- **Friends & Guilds:** Add friends, form guilds (up to 50 members) with officer ranks, whispers, and shared guild chat
- **Multi-Channel Chat:** World, Nearby, Private Messages (PM), Guild, and System channels with full English & Vietnamese support
- **Smooth & Persistent World:** Low-latency updates with proximity loading (Spatial AoI) and graceful reconnection right back to where you left off

<div align="center">

![Guild and Friends HUD](docs/screenshots/social_guild.png)

![Player-to-Player Trade Window](docs/screenshots/player_trade_window.png)

![In-Game World Chat](docs/screenshots/chat_panel_active.png)

</div>

---

## 🤝 Contributing & License

Want to help build Carbon (code, pixel art, audio, localization, game design, or playtesting)? Read the [Contributing Guide](CONTRIBUTING.md) to get started.

Licensed under the [Apache License, Version 2.0](LICENSE).

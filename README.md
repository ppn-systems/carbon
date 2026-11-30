# Carbon

> **A 2.5D open-world MMORPG** built from the ground up — procedurally generated worlds, real-time multiplayer combat, survival needs, village economies, and deep character progression.

<div align="center">

![Monsters Showcase](docs/screenshots/monsters_showcase.png)

</div>

---

## About the Game

Carbon is an open-world multiplayer RPG where every world is procedurally generated from a seed, biomes stretch from lush plains and ancient forests to frozen tundra and volcanic ashlands, and the world is alive whether you are online or not. You start with nothing — no class, no gear — and carve your own path through exploration, combat, crafting, and trade.

The world runs on a dedicated server and renders on a 2.5D client built on OpenGL, with smooth animations, spell VFX, and a day/night cycle that shifts monster behavior and atmosphere.

---

## 🌍 A Living, Procedurally Generated World

Every Carbon world is seeded. Mountains, rivers, biomes, villages, ruins, and mine shafts are placed by the same generator on both server and client, so the map you explore is always the same for a given seed.

**Biomes:** Lush Plains · Ancient Forest · Blossom Woods · Tropical Jungle · Misty Swamp · Savanna · Dune Desert · Red Mesa · Beach Sand · Frozen Tundra · Alpine Peaks · Volcanic Ashland · Shallow Water · Deep Ocean

**World features:**
- Multi-noise terrain with real erosion, domain warp, and ridge mountains
- Rivers routed along water gradients (zero heap allocation)
- A* roads bridging across rivers and over mountain passes
- Villages, ancient ruins, bandit camps, watchtowers, boss arenas
- Ore deposits that respawn on a server tick schedule
- Cliffs, ramps, and elevation tiers with autotiled terrain transitions

---

## ⚔️ Combat

Combat is authoritative on the server. Every swing, spell, and projectile is validated before the result reaches any client.

<div align="center">

![Hero Attack Filmstrips](docs/screenshots/hero_attacks.png)

</div>

**Weapons:** bare hands, axes, swords (+0 to +10 enhancement), pickaxes, bows, staffs
**Mechanics:**
- Three-phase attack loop: **Windup → Active → Recovery**
- Melee with cone hit-boxes, ranged projectiles, AoE spells
- Hit-stop feedback, swing VFX trails, impact particles
- Combo chains that change clip (slash_fore → slash_back → thrust)
- **Stamina** drains on attacks and sprinting; full stamina depletion causes a stagger
- Server-authoritative crits (depends on DEX stat), evasion (depends on AGI stat)
- Status effects: Poisoned, Slowed, Stunned, Burning, Frostbite, Bleeding, Blindness, Weakness, Drowning

---

## 👾 Monsters

<div align="center">

![Monsters Day/Night/Elite](docs/screenshots/monsters_day_night_elite.png)

</div>

Monsters have fully animated rigs, archetype-specific attack patterns, and **elite variants** that spawn mini-bosses with enhanced abilities. At night, all monsters gain glowing eyes, aura effects, heightened aggro range, and increased aggression.

| Monster | Attack Style | Elite Variant |
| :--- | :--- | :--- |
| Wild Slime | Melee, Leap, Poison Spell | Slime King |
| Frost Wolf | Leap pounce | Orc Warlord |
| Skeleton Archer | Ranged bow shot | — |
| Rock Golem | Heavy slam cone | — |
| Ash Wraith | Eruption spell | — |
| Orc Shaman | Hex cone, projectile bolt | — |
| Crimson Demon | Leap slam | — |

Monsters pack together, assist nearby allies, leash back to their patrol point, flee at low health, and scale up in level and power the further you venture from the starting area.

### Underwater World

<div align="center">

![Water Creatures](docs/screenshots/water_creatures.png)

</div>

Wading into the ocean reveals a layered ecosystem: Shore Crabs on the beach, Piranha Slimes in shallow water, Drift Jellies in the medium depths, Abyss Eels in the deep, and the **Abyss Leviathan** — a telegraphed boss with three distinct attack patterns that guards its lair in the ocean abyss.

<div align="center">

![Boss Attack Patterns](docs/screenshots/boss_attack_phases.png)

</div>

---

## 🧙 Character & Progression

You start classless. Every character earns **attribute points** each level and allocates them freely into five stats. No permanent class gate — your build is defined by how you spend your points and what you equip.

**Five attributes:**

| Attribute | Role |
| :--- | :--- |
| **Vitality (VIT)** | Max HP, defense, HP regen |
| **Wisdom (WIS)** | Max MP, spell power, magic resist, MP regen |
| **Power (POW)** | Physical attack, stamina |
| **Agility (AGI)** | Move speed, evasion, attack speed, stamina |
| **Dexterity (DEX)** | Crit chance, crit damage, attack speed |

Level 1→10 takes roughly an hour. Level 1→99 is a ~100-hour journey, balanced to keep every build (tank, skirmisher, caster, pure offense) viable at every stage.

### Character Creator

<div align="center">

![Hero Body Types](docs/screenshots/hero_bodies.png)

</div>

Choose your body type, hair style, hair color, eye color, and skin tone. Armor visually layers on top of your character rig — equipped helmet, chestplate, leggings, and boots all render on the character.

---

## 🎒 Items & Equipment

<div align="center">

![Item Catalog](docs/screenshots/items_showcase.png)

</div>

The 40-slot inventory (hotbar + backpack + 4 armor slots) holds everything from raw resources to legendary gear. Items drop from monsters on the ground as loot entities and are picked up automatically at close range.

**Equipment tiers:** Wood → Stone → Copper → Iron → Crystal → Legendary  
**Enhancement:** Every weapon and armor piece can be upgraded to **+10** at a forge, with escalating cost and risk — a failed enhancement at high levels can downgrade or destroy the item.  
**Durability:** Gear wears down in combat. Items break permanently at zero durability; a blacksmith or repair station can restore them using materials.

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

Procedurally generated villages populate the world using the **same RimWorld-style building system** as player construction. Village buildings are real structures with walls, doors, floors, roofs, and interiors — not just painted sprites.

Each village type (Temperate, Desert, Snow, Swamp) uses a matching material palette. Inside you'll find:

- **Market Stall** — general goods trader with rotating stock
- **Smithy** — buys and sells weapons, armor, tools; offers blacksmith repair
- **Store** — crafting materials and consumables
- **Houses** — with furniture, beds, and workbenches

Trader stock restocks on a server schedule. Prices follow a **no-arbitrage economy**: buying from one vendor and reselling to another always loses gold. Village buildings are faction-owned and cannot be demolished by players.

---

## 🔨 Player Building

Place, build, and deconstruct your own structures anywhere in the open world (outside village territory).

```
Blueprint → deliver materials → Frame → apply construction work → Complete
```

**Available structures:** Wood/Sandstone/Stone walls, doors, floors, pillars, forges, workbenches, stoves, alchemy tables, beds, and more.

Structures persist in chunk deltas and replicate to all players in range. Only the owner (or a permitted player) can demolish. Deconstructing returns 75% of materials; a structure destroyed in combat drops 25%.

**Tree regrowth:** Cut trees leave stumps that grow through sapling → young tree → mature tree over time. Saplings can be planted to start a grove.

---

## 💰 Economy

Two currencies: **Gold** (soft, from monster drops and vendor sales) and **Diamonds** (hard, from elite kills, boss kills, and deep-zone ore veins).

Gold income grows sub-linearly with level (EVE/RuneScape-style damping), and four gold sinks — vendor markups, repair fees, crafting station fees, and consumable prices — keep the economy balanced. A simulation test checks the inflation slope on every CI run.

Crafting at a station lets you turn raw materials into equipment, food, and structure kits. Crafting always costs more than the output is worth at a vendor (intentionally), so the value comes from gear that isn't available for sale.

---

## 🌙 Day / Night Cycle

The world clock ticks in real time. A full day takes 10 minutes by default. At night:
- Ambient light shifts to deep blue with a world light map post-process pass
- Monsters gain eye glow, aura overlays, +25% aggro range, and increased leash range
- Certain creature types spawn exclusively at night
- The sky renders stars and a moon cycle

Rain weather also overlays the world, affecting atmosphere and stamina drain rates.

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

Carbon is built for persistent online play. The server runs at a fixed tick rate and is fully authoritative over all game state: positions, inventory, gold, stat allocation, loot rolls, and structure placement.

- **Dual transport:** TCP for reliable game state (login, chat, inventory), UDP for fast position and animation updates
- **Area-of-Interest grid:** Only players in range receive chunk and entity updates
- **0-RTT reconnect:** A disconnected client re-authenticates and re-enters the world without loading a new session
- **Localization:** English and Vietnamese (UTF-8, bitmap font with full Latin and Vietnamese glyph sets)

---

## Getting Started

**Prerequisites:** .NET SDK 10.0.402 or later.

```bash
# Build everything
dotnet build Carbon.slnx -c Release

# Run the dedicated server
dotnet run --project server/Carbon.Host -c Release

# Run the desktop client (connects to localhost by default)
dotnet run --project desktop/Carbon.Desktop -c Release

# Run all tests
dotnet test Carbon.slnx -c Release
```

For the automated screenshot tool (Linux, requires Mesa + xvfb):

```bash
tools/screenshots/capture.sh               # all scenarios
tools/screenshots/capture.sh /tmp/shots '^lush_plains$'
```

> **Current status:** `contracts/`, `engine/`, `graphics/`, `server/`, `desktop/`, and `resources/` are implemented and tested. `analyzer/` (Roslyn source generators) and `wasm/` (WebAssembly browser client) are planned targets.

# Carbon — Architecture

> Technical reference for contributors. Describes the layer model, module responsibilities, networking protocol, data flow, and key design decisions.

---

## 1. Layer Model

Carbon enforces strict one-way dependencies between five layers. A higher layer may depend on lower ones; the reverse is forbidden and enforced by `tests/Carbon.Architecture.Tests` (Roslyn architecture guards).

```
contracts/          ← shared wire types, opcodes, DTOs
    ↓
engine/             ← game simulation: ECS, physics, world generation, gameplay
    ↓
graphics/           ← client-only 2.5D rendering (OpenGL, Silk.NET)
    ↓
server/ + desktop/  ← runtimes (never reference each other)
```

```mermaid
flowchart LR
    contracts["contracts/\nCarbon.Contracts.*"]
    engine["engine/\nCarbon.Engine.*"]
    graphics["graphics/\nCarbon.Graphics.*"]
    server["server/\nCarbon.Host"]
    desktop["desktop/\nCarbon.Desktop"]
    wasm["wasm/ (planned)"]

    contracts --> engine
    contracts --> server
    contracts --> desktop
    contracts --> wasm
    engine --> server
    engine --> desktop
    graphics --> desktop
    graphics --> wasm
```

> [!IMPORTANT]
> `graphics/` must never be referenced by `server/`. `contracts/` depends on nothing.

---

## 2. Solution Map

| Folder | Solution | Projects |
| :--- | :--- | :--- |
| `contracts/` | `Carbon.Contracts.slnx` | `Carbon.Contracts.Common`, `Carbon.Contracts.Config`, `Carbon.Contracts.Identity`, `Carbon.Contracts.Entities`, `Carbon.Contracts.Items`, `Carbon.Contracts.Maps`, `Carbon.Contracts.Social` |
| `engine/` | `Carbon.Engine.slnx` | `Carbon.Primitives`, `Carbon.Physics`, `Carbon.Simulation`, `Carbon.Maps`, `Carbon.Combat`, `Carbon.AI`, `Carbon.Creatures`, `Carbon.Items`, `Carbon.Progression`, `Carbon.Economy`, `Carbon.Survival`, `Carbon.Prediction`, `Carbon.Data`, `Carbon.Configuration`, `Carbon.Social` |
| `graphics/` | `Carbon.Graphics.slnx` | `Carbon.Graphics.Animation`, `Carbon.Graphics.Assets`, `Carbon.Graphics.Audio`, `Carbon.Graphics.Batching`, `Carbon.Graphics.Fonts`, `Carbon.Graphics.OpenGL`, `Carbon.Graphics.Scenes`, `Carbon.Graphics.Ui`, `Carbon.Graphics.Windowing` |
| `server/` | `Carbon.Host.slnx` + `Carbon.Server.slnx` | `Carbon.Abstractions`, `Carbon.Application`, `Carbon.Infrastructure`, `Carbon.Infrastructure.Config`, `Carbon.Handlers`, `Carbon.Host` |
| `desktop/` | `Carbon.Desktop.slnx` | `Carbon.Desktop.Abstractions`, `Carbon.Desktop.Audio`, `Carbon.Desktop.Hud`, `Carbon.Desktop.Networking`, `Carbon.Desktop.Rendering`, `Carbon.Desktop.Ui`, `Carbon.Desktop.VectorArt`, `Carbon.Desktop` |

---

## 3. Engine Modules

The engine runs on both server and client. No OpenGL, no Silk.NET, no network SDK — pure game logic.

```mermaid
flowchart TD
    prim["Carbon.Primitives\nFixed-point math, random,\nbuffers, hashing"]
    phys["Carbon.Physics\nContacts, raycast, narrowphase,\nobstacles, separation"]
    sim["Carbon.Simulation\nECS clock, spatial AoI,\nevent bus, networking types,\nworld state"]
    maps["Carbon.Maps\nProceduralWorldGenerator v12,\nbiomes, rivers, roads, villages,\nchunk streaming, buildings"]
    combat["Carbon.Combat\nAttack phases, hitboxes, damage,\nstatuses, cooldowns, stats"]
    ai["Carbon.AI\nNavigation, tactics, threat,\npack behavior, pathfinding"]
    creatures["Carbon.Creatures\nMonster definitions, spawning,\nelite variants, scaling"]
    items["Carbon.Items\nInventory, crafting, enhancement,\nequipment, item catalog"]
    prog["Carbon.Progression\nUncapped SM/TN, 12 Power Realms,\n9 direct attributes, 7-rank skills"]
    economy["Carbon.Economy\nWallet, loot, vendor, crafting fees,\nloot tables, gold/diamond curves"]
    survival["Carbon.Survival\nHunger, rest, mood, food,\nmalnutrition, starvation"]
    prediction["Carbon.Prediction\nClient-side state reconciliation,\nremote entity interpolation"]
    data["Carbon.Data\nAbstractions, registry, serialization"]
    config["Carbon.Configuration\nConfig catalog, caching, hot reload"]
    social["Carbon.Social\nGuilds, ranks and rights,\nfriendship, leaderboard"]

    prim --> sim
    prim --> phys
    phys --> sim
    sim --> maps
    sim --> combat
    sim --> ai
    combat --> creatures
    ai --> creatures
    maps --> creatures
    items --> prog
    items --> economy
    data --> items
    data --> prog
    config --> items
    config --> prog
    config --> economy
    survival --> sim
    prediction --> sim
    social --> combat
    social --> economy
```

### World Generation

`ProceduralWorldGenerator` runs on **both server and client** from the same seed, producing identical terrain. Key pillars:

| Pillar | Technique |
| :--- | :--- |
| **Geology** | Domain-warped continentalness + erosion + Musgrave ridge noise → elevation; Whittaker biome resolver |
| **Hydrology** | Zero-alloc river routing with `ArrayPool<T>`, cell-16 grid, gradient-descent flow, deep ocean / shallow water split |
| **Roads & Bridges** | A* on 4×4 tile grid avoiding deep water, bridging rivers, connecting villages to mines at multiple elevations |
| **MMORPG Progression** | Zone tier from origin distance: ore density, harvest tier (0–3), POI density, mob scaling |

---

## 4. Server Architecture

The server is a **5-layer Clean Architecture** targeting **Native AOT** (no reflection, no Entity Framework).

```mermaid
flowchart TD
    host["Carbon.Host\nComposition root, PeriodicTimer\nworld tick, Nalix.Hosting"]
    handlers["Carbon.Handlers\nStateless packet handlers\n(one class per feature)"]
    app["Carbon.Application\nAuthoritativeWorld, AccountSignIn,\nSpatialAoiTracker, all gameplay\nservices"]
    infra["Carbon.Infrastructure\nSQLite + PostgreSQL, pure ADO.NET,\nPBKDF2 auth, database schema"]
    abstractions["Carbon.Abstractions\nIAccountStore, ICharacterStore,\nIChunkDeltaRepository, IWorldSessionGateway"]

    host --> handlers
    host --> infra
    handlers --> app
    handlers --> abstractions
    app --> abstractions
    infra --> abstractions
```

> [!NOTE]
> `Carbon.Handlers` never depends on `Carbon.Infrastructure`. All database access goes through `Carbon.Abstractions` interfaces, injected at startup in `Carbon.Host`.

### Fixed-Tick Loop

The game world ticks at a fixed rate via `PeriodicTimer` in `Carbon.Host`. Each tick:

1. Drain the tick queue (player commands buffered since the last tick)
2. Run AI systems (navigation, threat, attack decisions)
3. Run physics (contacts, separation, raycasts)
4. Run gameplay systems (combat, survival needs, loot expiration, spawning, economy)
5. Collect AoI deltas per connected player
6. Send `EntityDeltaBatch` over UDP, `MapChunkDelta` over TCP

All outbound packets are pooled via `PacketFactory<T>.Acquire()` → `PacketScope<T>`, backed by `ObjectPoolManager.Shared` (zero allocation on the hot path).

### Database (Dual Driver, Zero ORM)

| Provider | Use case | Key detail |
| :--- | :--- | :--- |
| SQLite (default) | Development, local servers, CI | WAL mode, parameterized SQL |
| PostgreSQL | Production multi-player | `NpgsqlSlimDataSourceBuilder`, `NpgsqlBatch` for bulk upserts, ordinal reads |

One schema text serves both providers (`DatabaseSchema`, [ADR-167](docs/adr/ADR-167-one-schema-text-for-both-databases.md)). It is built on an empty database at startup, and a database of another schema version is refused ([ADR-119](docs/adr/ADR-119-no-readers-for-old-data.md)). No EF Core, no reflection.

---

## 5. Networking Protocol

Dual-transport: reliable ordered **TCP** for game state, low-latency **Nalix Datagram Protocol (NDP)** over **UDP** for real-time movement and combat.

```mermaid
sequenceDiagram
    participant C as Desktop Client
    participant T as TCP Listener (57207)
    participant U as UDP Listener (57208)
    participant W as WebSocket (57206)

    C->>T: X25519 ECDH handshake
    T-->>C: Session key (AEAD)
    C->>T: AuthLogin / AuthRegister
    T-->>C: CharacterList
    C->>T: CharacterSelect → CharacterEnterWorld
    T-->>C: MapChunkDelta, EntitySpawn, InventorySync
    C->>U: DatagramTicket (from TCP) + ChaCha20-Poly1305
    U-->>C: EntityDeltaBatch (30 Hz)
    C->>U: EntityMoveInput (UnreliableSequenced)
    C->>U: EntityAttackInput (ReliableUnordered)
    U-->>C: CombatHit (ReliableUnordered)
```

| Channel | Packet types | Delivery |
| :--- | :--- | :--- |
| TCP | Auth, Character, Inventory, Chunk, Spawn/Despawn, Structures | Reliable Ordered |
| UDP ch 1 | `EntityMoveInput` (C→S), `EntityDeltaBatch` (S→C) | UnreliableSequenced |
| UDP ch 0 | `EntityAttackInput` (C→S) | ReliableUnordered |
| UDP ch 2 | `CombatHit` (S→C) | ReliableUnordered |

**UDP fallback:** if the client detects UDP is blocked by a firewall, it transparently falls back to TCP-only mode without interrupting gameplay.

**Session mapping:** `ISessionTransportRegistry` unifies TCP and UDP connections under one logical session ID. Closing the TCP connection automatically closes paired UDP connections; a UDP drop alone does not kick the player.

### Opcode Ranges

| Range | Contract |
| :--- | :--- |
| `0x00F0–0x00FF` | Common (ping, error) |
| `0x0100–0x01FF` | Identity (profile probe, register, login, direct world entry) |
| `0x1100–0x11FF` | Maps (chunk requests, deltas, structures, portals) |
| `0x1200–0x12FF` | Entities (move, spawn, delta batch, attack, combat, skill training, creative flight) |
| `0x4000–0x40FF` | Items (inventory sync, crafting, trade, repair, forge, chests, bounties, codex) |
| `0x5000–0x50FF` | Social (multi-channel chat, friends, guilds, slash commands) |

---

## 6. Client Architecture

```mermaid
flowchart TD
    prog["Carbon.Desktop\nProgram.cs (composition root)\nSceneDirector, GameWindow"]
    net["Carbon.Desktop.Networking\nMultiplayerSession\nTCP + UDP + config sync"]
    rend["Carbon.Desktop.Rendering\nWorldSceneRenderer\nTerrain, props, entities, VFX,\nHUD, panels, fonts"]
    abs["Carbon.Desktop.Abstractions\nDesktopOptions, IWorldSession\nSnapshot types"]
    gfxOpenGL["Carbon.Graphics.OpenGL\nDevice, shaders, textures, buffers"]
    gfxBatch["Carbon.Graphics.Batching\nSpriteBatch, GeometryBatch\nCamera2D, depth sort"]
    gfxFonts["Carbon.Graphics.Fonts\nBitmapFont, TrueType atlas,\nUnicode layout"]
    gfxAnim["Carbon.Graphics.Animation\nAtlas clips, controllers,\ndirection mapping"]
    gfxScenes["Carbon.Graphics.Scenes\nSceneDirector, scene lifecycle"]
    gfxUI["Carbon.Graphics.Ui\nNine-slice panels, modal widgets"]
    gfxWin["Carbon.Graphics.Windowing\nSilk.NET GameWindow wrapper"]

    prog --> net
    prog --> rend
    prog --> gfxScenes
    net --> abs
    rend --> gfxOpenGL
    rend --> gfxBatch
    rend --> gfxFonts
    rend --> gfxAnim
    rend --> gfxUI
    gfxBatch --> gfxOpenGL
    gfxFonts --> gfxOpenGL
    gfxScenes --> gfxWin
    gfxWin --> gfxOpenGL
```

### Render Pipeline

Each frame:

1. **World terrain baker** — rasterizes terrain tiles and cliff edges into geometry batches per visible chunk
2. **Prop renderer** — vector art props sorted by Y depth
3. **Entity renderer** — vector rig renderer draws characters, monsters, and NPCs with animation clips
4. **VFX layer** — particle emitters, attack telegraphs, impact effects, spell trails
5. **Light map** (high quality) — ambient + point light pass rendered to an offscreen FBO, composited with multiply blend
6. **Post-process** — single pass: colour grading, bloom (high quality), day/night tint
7. **HUD** — hotbar, health/mana/stamina bars, minimap, status effect icons
8. **Modal UI** — nine-slice panels for inventory, character sheet, crafting, trade, settings

### The world frame

`WorldSceneRenderer` keeps the GPU resources, opens and ends the batches and calls the passes in `Rendering/World/Passes`. `FrameClocks` moves everything that has a clock, then `FrameComposer` makes one `WorldFrame` that every pass reads and none writes. `PropsInView` and `FiguresInView` collect what is in view before the scene's batch begins.

`HudOverlayRenderer` owns the HUD in parts and lends them by name: `HudElements` names every element with the order each pass takes it, `HudWindows` registers the windows in the order they are drawn, `HudFrameStepper` advances a frame and `HudFramePainter` draws it. `WorldGameplayScene` orders a frame's input; the classes of `Scenes/InWorld` leave the world (`WorldExit`), carry the session's changes to the renderers (`SessionFeeds`), build the features between players (`PlayerFeatures`), keep the windows in step with the server (`WindowSync`), offer the way out of a lost session (`LostSessionMenu`), follow the hero (`HeroFollow`), sound the scene (`SceneSound`) and draw the frame (`WorldPicture`). Where the camera starts and what a zoom preset means are `CameraStart` and `ZoomPreset` in `Rendering/Camera`.

The order of drawing: terrain meshes; in one geometry batch the land, shadows and remnants, the building aids, arenas and moments on the ground, wakes, houses, festival decorations and the ground under figures, then everything that stands by `DepthOrder`, building sites, tree crowns, effects in the air and the weather; sprite effects, lighting and additive effects; the house mask, lightning and fireworks in batches of their own when there is something; the screen overlays.

### Client-Side Prediction

`Carbon.Prediction` runs the same `Carbon.Physics` and movement code that the server runs. Player position is predicted locally on input and reconciled with the authoritative server snapshot on each `EntityDeltaBatch`. Remote entities are interpolated from the last two received snapshots.

---

## 7. Game Data & Configuration

All gameplay tuning lives in `resources/config/*.json` — no hardcoded constants in business logic.

| File | Owns |
| :--- | :--- |
| `items.json` | Item catalog, base prices, durability, rarity |
| `monsters.json` | Monster definitions, stats, attacks, behaviors |
| `spawning.json` | Spawn tables by biome, dungeon tuning, and unlimited monster scaling (`65,535`) |
| `progression.json` | Uncapped SM/TN rewards, 9 direct attributes, TN cost curves, 12 Power Realms, 7-rank skill training |
| `skills.json` | 15 active & passive skill definitions across 7 mastery ranks |
| `economy.json` | Currency caps, gold/diamond curves, vendor spread |
| `traders.json` | Village trader & Diamond Tome Shop stock profiles |
| `loot.json` | Loot tables per monster family |
| `recipes.json` | Crafting, smelting, cooking, and alchemy recipes |
| `enchantments.json` | Weapon/armor rune lines, category budgets, and scroll grades |
| `food.json` | Food nutrition values, freshness, buffs |
| `needs.json` | Hunger/rest/mood drain rates and thresholds |
| `enhancement.json` | Forge probability tables by tier and level |
| `repair.json` | Repair material costs, blacksmith fees |
| `structures.json` | Building footprints, HP, material costs, tool tiers |
| `races.json` | Races, body types, appearance options |
| `status_effects.json` | Status effect durations, damage, stacking rules |
| `worlds.json` | World seeds, generator version |

**Hot reload (ADR-014):** Most config files hot-reload on a running server without a restart. A file that fails validation rejects the whole reload — the old tables keep running. `structures.json`, `monsters.json`, and `spawning.json` require a restart.

**Server-authoritative config (ADR-014):** The server signs a manifest of all synced config files. Clients accept only the server's version; a client with a different build-time copy is overwritten on connect.

**Art (`.cvg.json`):** Vector art is defined as bone-rigged CVG files and compiled at startup by `CarbonVectorArtLibrary`. Each entity archetype maps to a compiled rig. No external asset pipeline is required.

---

## 8. Spatial Area-of-Interest

The world is divided into chunks. The server tracks each player's current chunk and the surrounding ring of chunks in `SpatialAoiTracker`. Only entities and chunk updates within a player's AoI are replicated.

- **Chunk streaming:** `ChunkHandlers` sends `MapChunkDelta` on chunk entry. Delta diffs (structures, props, build sites) are replicated on change.
- **Entity AoI:** `EntityDeltaBatch` contains only the entities in the receiver's visible grid cells.
- **Loot protection (ADR-019):** Loot drops are tagged with the killer's player ID and are visible only to that player for a grace window, then become public.

---

## 9. Key Design Decisions (ADR Index)

| ADR | Decision |
| :--- | :--- |
| ADR-002 | World generator v12: multi-noise geology, zero-alloc rivers, A* roads |
| ADR-003 | Native AOT server, Clean Architecture 5-layer, dual DB provider |
| ADR-004 | TCP + NDP/UDP dual transport, ChaCha20-Poly1305 session auth |
| ADR-005 | Data-driven sprite animation and VFX pipeline (`.cvg.json`) |
| ADR-006 | 40-slot inventory, item enhancement +0..+10, ground loot entities |
| ADR-011 | Construction sites in chunk delta (blueprint → frame → complete) |
| ADR-014 | Server-authoritative config with hot reload and client sync |
| ADR-017 | Tick-queued world commands (all player actions buffered, applied at tick boundary) |
| ADR-021 | Data-driven character progression (5 attributes, XP curve, crit/evasion) |
| ADR-024 | Forge enhancement outcomes (charge, success, nochange, downgrade, destroyed) |
| ADR-025 | Villages from real structures + trader NPCs with restocking economy |
| ADR-026 | Server-secret gameplay entropy (deterministic loot seeded per kill, never from world seed) |
| ADR-029 | Server-authoritative status effects (poison, slow, stun, burn, etc.) |
| ADR-031 | Player death: downed state, respawn, gold drop |
| ADR-032 | Water depth tiers, swimming, diving, underwater creatures + Abyss boss |
| ADR-033 | Hardcore stamina (drains on attacks and sprinting, stagger on depletion) |
| ADR-035 | Items break at zero durability (permanent destruction) |
| ADR-040 | Tree regrowth stages: stump → sapling → young → mature |
| ADR-041 | World light map and single post-process pass (colour grading, bloom) |
| ADR-042 | Data-driven races, body types, character appearance |
| ADR-043 | Pooled outbound packets (`PacketFactory<T>` → `PacketScope<T>`) |
| ADR-046 | Phased construction upgrades, roofs, doors, and permissions |
| ADR-049 | Entity jump and cliff traversal |
| ADR-050 | Multi-world zones, Skyhaven, portals |
| ADR-064 | Offline singleplayer sidecar worlds and multiplayer server browser |
| ADR-065 | Authoritative slash commands, RBAC permissions, and live autocomplete |
| ADR-066 | Social hub, 50-member guilds, directory, and presence metadata |
| ADR-068 | Lunar cycle, nighttime darkness, and Blood Moon events |
| ADR-069 | Community modding platform, server asset sync, and hot-reload (ADR-069..071) |
| ADR-072 | 27/54-slot storage chests and house furnishing |
| ADR-074 | Profile-first hero skin and direct world/server entry (ADR-074..075) |
| ADR-076 | Procedural cave entrances, underground caverns, boss crypts, alchemy, bounties, and waystones (ADR-076..077) |
| ADR-078 | Creative Mode catalog, flight/no-clip, and singleplayer cheat-lock |
| ADR-079 | Server-push `[J]` Bestiary, World Atlas, and Item Compendium Codex |
| ADR-080 | Uncapped Power (`SM`) & Potential (`TN`), 12 Dark Fantasy Power Realms, 9 direct attributes, and 7-rank timed skills |
| ADR-081 | Tier-scaled weapon combat wear (#281), band-averaged upgrade calibration (#285), and Potential Attribute Respec (`marrow_cleansing_elixir`, `0x120A`) |
| ADR-082 | Lucky Wheel (`lucky_wheel.json` + server-only `lucky_wheel_odds.json`), Fortune Teller NPC (`210`), 16-wedge multi-tier prize pool, and `0x40F0`/`0x40F1` spin protocol |
| ADR-083 | Fishing by water tier and hour, server-only `fishing.json`, `0x40F8–0x40FF` |
| ADR-084 | Consensual duels that end at 1 HP and cost nothing, `0x120B`/`0x123D` |
| ADR-085 | Guild vault and five guild levels paid with donated gold, migration `0034` |
| ADR-086 | Buyout auction house with offline sales and a claim box, NPC `211`, migration `0035` |
| ADR-140 | `engine/Carbon.Social`: guild and friend rules shared by server and client |
| ADR-142 | An item may wear and not be repaired: `notRepairable` in `repair.json` |
| ADR-147 | One question at a time: a trade request is refused as `Busy` while a duel invitation waits |

---

## 10. Testing Strategy

| Suite | What it covers |
| :--- | :--- |
| `Carbon.Architecture.Tests` | Layer dependency graph (Roslyn); no cross-layer leaks |
| `Carbon.Contracts.Tests` | Codec round-trips, opcode uniqueness, field ordering |
| `Carbon.Engine.Tests` (17 suites) | ECS, physics, map generation (golden hashes), combat, AI, economy balance simulation, survival, crafting, guild and friend rules |
| `Carbon.Graphics.Tests` (8 suites) | Batching correctness, font layout, animation clips, OpenGL state machine |
| `Carbon.Host.Tests` | Server packet handlers, auth flow, infrastructure config |
| `Carbon.Desktop.Tests` | Scene flow, snapshot interpolation, UI widget coverage |

**Zero-warning policy:** `TreatWarningsAsErrors` is set project-wide. CI builds and runs every suite on every pull request and rejects any PR that breaks a test or adds a warning.

**Economy CI guard:** `EconomyBalanceSimulatorTests` runs a deterministic 1,000-kill simulation at 25 representative levels and asserts gold/hour, diamond/hour, sink share, and inflation slope stay within design bands. A balance regression breaks CI before it reaches the game.

---

## 11. Performance Principles

- **Zero allocation on hot paths.** Game tick loops and packet dispatch use struct components, `Span<T>`, and `ArrayPool<T>`. No closures, no LINQ, no boxing on the tick thread.
- **Native AOT.** The server publishes with `PublishAot=true`. No JIT, no reflection at runtime.
- **Pooled packets.** Every outbound packet is a `PacketScope<T>` from `ObjectPoolManager.Shared`. The pool is configured at startup and auto-wired by `PacketRegistry.Configure(...)`.
- **Spatial hashing.** The AoI grid uses integer cell keys; lookup and insertion are O(1) with no GC pressure.
- **Chunk streaming.** Only visible chunks are resident on the client. Chunks outside the AoI ring are evicted.
- **GPU batching.** `SpriteBatch` and `GeometryBatch` accumulate all draw calls for a frame into one or two GPU draw calls per layer, sorted by texture and depth.

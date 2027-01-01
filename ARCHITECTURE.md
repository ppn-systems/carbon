# Carbon Architecture

> Diagram-first technical reference for Carbon. Detailed specs live in [`docs/`](docs/README.md) and [`docs/adr/`](docs/adr/).

---

## 1. Layer & Solution Map

```mermaid
flowchart LR
    nalix["Nalix.* (Transport, Crypto, Packet Pool)"]
    contracts["contracts/"]
    engine["engine/"]
    graphics["graphics/"]
    server["server/"]
    app["app/"]
    desktop["desktop/"]

    nalix --> contracts
    nalix --> server
    nalix --> app
    nalix --> desktop
    contracts --> engine
    contracts --> server
    contracts --> app
    contracts --> desktop
    engine --> server
    engine --> app
    engine --> desktop
    graphics --> app
    graphics --> desktop
    app --> desktop
```

| Layer | Solution | Projects |
| :--- | :--- | :--- |
| `contracts/` | `contracts/Carbon.Contracts.slnx` | `Carbon.Contracts.Adventures`, `Carbon.Contracts.Common`, `Carbon.Contracts.Config`, `Carbon.Contracts.Entities`, `Carbon.Contracts.Identity`, `Carbon.Contracts.Items`, `Carbon.Contracts.Maps`, `Carbon.Contracts.Social` |
| `engine/` | `engine/Carbon.Engine.slnx` | `Carbon.Primitives`, `Carbon.Physics`, `Carbon.Simulation`, `Carbon.Maps`, `Carbon.Combat`, `Carbon.AI`, `Carbon.Creatures`, `Carbon.Items`, `Carbon.Progression`, `Carbon.Economy`, `Carbon.Survival`, `Carbon.Prediction`, `Carbon.Data`, `Carbon.Configuration`, `Carbon.Social` |
| `graphics/` | `graphics/Carbon.Graphics.slnx` | `Carbon.Graphics.Animation`, `Carbon.Graphics.Assets`, `Carbon.Graphics.Audio`, `Carbon.Graphics.Batching`, `Carbon.Graphics.Fonts`, `Carbon.Graphics.OpenGL`, `Carbon.Graphics.Scenes`, `Carbon.Graphics.Ui`, `Carbon.Graphics.Windowing`, `Carbon.Graphics.Windowing.Silk` |
| `server/` | `server/Carbon.Host.slnx` | `Carbon.Abstractions`, `Carbon.Application`, `Carbon.Handlers`, `Carbon.Host` |
| `app/` | `app/Carbon.App.slnx` | `Carbon.App`, `Carbon.App.Abstractions`, `Carbon.App.Audio`, `Carbon.App.Hud`, `Carbon.App.Networking`, `Carbon.App.Rendering`, `Carbon.App.Ui`, `Carbon.App.VectorArt` |
| `desktop/` | `desktop/Carbon.Desktop.slnx` | `Carbon.Desktop` |

- `contracts/` depends on no other layer; inside it, only `Carbon.Contracts.Common` is referenced by other contracts.
- `graphics/` may reference `contracts/` and `engine/`, and no graphics project does. `server/` never references `graphics/`, `app/` or `desktop/`.
- `app/` may reference `contracts/`, `engine/` and `graphics/`; `desktop/` may reference those and `app/`.
- `LayerDependencyTests` reads the project files and the built assemblies, and fails when a layer boundary is crossed.

---

## 2. Shared Engine Graph

```mermaid
flowchart TD
    subgraph Foundation["Foundation"]
        prim["Carbon.Primitives"]
        phys["Carbon.Physics"]
        data["Carbon.Data"]
        cfg["Carbon.Configuration"]
        social["Carbon.Social"]
    end

    subgraph WorldSim["World & Simulation"]
        sim["Carbon.Simulation"]
        maps["Carbon.Maps"]
        pred["Carbon.Prediction"]
    end

    subgraph CombatAI["Combat & AI"]
        combat["Carbon.Combat"]
        ai["Carbon.AI"]
        creatures["Carbon.Creatures"]
    end

    subgraph ProgressionEco["Items, Survival & Economy"]
        items["Carbon.Items"]
        surv["Carbon.Survival"]
        prog["Carbon.Progression"]
        econ["Carbon.Economy"]
    end

    prim --> cfg
    data --> cfg
    prim --> sim
    phys --> sim
    prim --> maps
    phys --> maps
    sim --> pred
    sim --> combat
    social --> combat
    sim --> ai
    maps --> ai
    combat --> creatures
    ai --> creatures
    maps --> creatures
    sim --> items
    maps --> items
    data --> items
    sim --> surv
    combat --> surv
    items --> surv
    items --> prog
    data --> prog
    items --> econ
    prog --> econ
    social --> econ
    cfg --> econ
```

- Pure deterministic logic shared by server and client with no OpenGL, Silk.NET, or network SDK dependency.
- `ProceduralWorldGenerator` derives identical terrain, biomes, rivers, caves, and POIs on server and client from the world seed.
- `Carbon.Prediction` reconciles local movement against server snapshots, colliding through `Carbon.Physics`, and interpolates remote entities.

---

## 3. Server Clean Architecture

```mermaid
flowchart TD
    host["Carbon.Host (Composition, Launch, Config, Modding & Tick Host)"]
    handlers["Carbon.Handlers (Stateless Packet Handlers)"]
    app["Carbon.Application (WorldDirectory, AuthoritativeWorld, CarbonDatabase)"]
    abs["Carbon.Abstractions (Records, Ports & Session Gateways)"]

    host --> handlers
    host --> app
    host --> abs
    handlers --> abs
    app --> abs
```

- Native AOT (`PublishAot=true`, zero reflection, zero EF Core); `WorldDirectory` hosts multi-world instances (`AuthoritativeWorld` composed via `WorldFeatures` — see [`docs/technical/architecture.md`](docs/technical/architecture.md)).
- `CarbonDatabase` uses `Nalix.Database` (`[Table]` structs + `DatabasePartition` WAL + LZ4 snapshots) — see [`docs/technical/persistence.md`](docs/technical/persistence.md).
- Authoritative JSON config (`resources/config/*.json`) and `.cpack` mod packs support signed client sync and atomic hot-reload — see [`docs/technical/server-operations.md`](docs/technical/server-operations.md), [`docs/technical/server-settings.md`](docs/technical/server-settings.md), and [`docs/modding/README.md`](docs/modding/README.md).

---

## 4. Authoritative Tick & Zero-Alloc Pipeline

```mermaid
flowchart LR
    subgraph Locked["Locked Phase (WorldTickOrder under world gate)"]
        clock["Clock & Bounds"] --> queues["Move & Command Queues"] --> worldsys["World & Social Systems"] --> simai["Simulation, AI & Combat"] --> arenas["Arenas, Bosses & Regrowth"] --> aoi["Area of Interest (player-observation)"] --> swap["Swap Outbound Buffers"]
    end

    subgraph Unlocked["Unlocked Phase (Network Dispatch)"]
        swap --> pool["PacketFactory.Acquire()"] --> wire["TCP State & UDP Deltas"]
    end
```

- Zero steady-state allocations on tick and packet-dispatch hot paths; outbound packets are leased from `PacketFactory<T>` via `PacketScope<T>`.
- The order of the steps is one list, `WorldTickOrder`. What each observer is told of is staged under the lock; sending happens after it.
- The server is authoritative: the client sends intent, and drops and combat rolls use a server secret, never the public world seed ([ADR-026](docs/adr/ADR-026-server-secret-gameplay-entropy.md)).

---

## 5. Dual-Transport Protocol & Runtime Modes

```mermaid
flowchart LR
    subgraph Multiplayer["Dedicated Multiplayer"]
        dc1["Carbon.Desktop"] <-->|"TCP 57207 + UDP 57208"| host1["Carbon.Host (Nalix.Database)"]
    end

    subgraph Singleplayer["Offline Singleplayer Sidecar"]
        dc2["Carbon.Desktop"] -->|"LocalServerRun"| host2["Local Carbon.Host (127.0.0.1 + Nalix.Database)"]
    end
```

```mermaid
sequenceDiagram
    participant C as Desktop Client
    participant T as TCP 57207
    participant U as UDP 57208

    C->>T: X25519 ECDH handshake
    T-->>C: Session key (AEAD)
    C->>T: Config manifest & .cpack mod sync (0x1000-0x1FFF)
    C->>T: CheckProfileStatus, then SignIn, RegisterAccount or SignInWithToken
    C->>T: SelectCharacter
    T-->>C: SelectCharacterReply
    T-->>C: FetchMapChunkReply, EntityEnteredViewEvent, Inventory & HUD sync
    C->>U: DatagramTicket + ChaCha20-Poly1305
    C->>U: MoveCharacter (UnreliableSequenced)
    C->>U: PerformAttack (ReliableUnordered)
    U-->>C: EntityDeltaBatchEvent & CombatHitEvent (TCP fallback if UDP blocked)
```

The host can also listen on WebSocket (port 57206); the desktop client does not use it.

| Range | Contract | Scope |
| :--- | :--- | :--- |
| `0x0100–0x01FF` | `Carbon.Contracts.Common` | The result every module shares |
| `0x1000–0x1FFF` | `Carbon.Contracts.Config` | Signed config manifests and `.cpack` mod asset sync |
| `0x2000–0x2FFF` | `Carbon.Contracts.Identity` | Profile probe, auth, remember-me tokens, character entry |
| `0x3000–0x3FFF` | `Carbon.Contracts.Maps` | Chunk streaming, deltas, structures, portals |
| `0x4000–0x4FFF` | `Carbon.Contracts.Entities` | Movement, spawns, delta batches, combat, skills, duels |
| `0x5000–0x5FFF` | `Carbon.Contracts.Items` | Inventory, crafting, forge, repair, chests, auctions, mail |
| `0x6000–0x6FFF` | `Carbon.Contracts.Adventures` | Bounties, quests, codex, achievements, fishing, rifts, towers, world boss |
| `0x7000–0x7FFF` | `Carbon.Contracts.Social` | Multi-channel chat, friends, guilds, guild war |

---

## 6. Desktop Client & Frame Pipeline

```mermaid
flowchart TD
    prog["Carbon.Desktop (Program, Window & ProcessLocalWorld)"]
    game["Carbon.App (ComposedGame & Scenes)"]
    hud["Carbon.App.Hud (HudOverlayRenderer)"]
    rend["Carbon.App.Rendering (WorldSceneRenderer)"]
    net["Carbon.App.Networking (MultiplayerSession)"]
    ui["Carbon.App.Ui (Night Glass Windows)"]
    vec["Carbon.App.VectorArt (VectorArtLibrary)"]
    aud["Carbon.App.Audio"]
    dabs["Carbon.App.Abstractions"]

    gscenes["Carbon.Graphics.Scenes"]
    gwin["Carbon.Graphics.Windowing"]
    gwins["Carbon.Graphics.Windowing.Silk"]
    gui["Carbon.Graphics.Ui"]
    gfonts["Carbon.Graphics.Fonts"]
    ganim["Carbon.Graphics.Animation"]
    gbatch["Carbon.Graphics.Batching"]
    ggl["Carbon.Graphics.OpenGL"]
    gassets["Carbon.Graphics.Assets"]
    gaud["Carbon.Graphics.Audio"]

    prog --> game
    prog --> net
    prog --> gwins
    game --> hud
    game --> rend
    game --> net
    game --> ui
    game --> vec
    game --> aud
    game --> gscenes
    hud --> rend
    hud --> ui
    hud --> vec
    rend --> ui
    rend --> vec
    ui --> vec
    net --> dabs
    vec --> ganim
    rend --> ggl
    ui --> gui
    aud --> gaud
    gscenes --> gwin
    gwins --> gwin
    gwins --> ggl
    gwin --> ggl
    ganim --> gbatch
    gfonts --> gbatch
    gui --> gbatch
    gbatch --> ggl
    rend --> gassets
```

```mermaid
flowchart LR
    clocks["FrameClocks"] --> composer["FrameComposer (WorldFrame)"] --> terrain["TerrainMeshPass"] --> geom["GeometryBatch (Land, ShadowPass, HousesPass, StandingPass, CanopyPass, WeatherPass)"] --> vfx["SpriteVfxPass"] --> post["Lightmap FBO & Post-Process"] --> hudpass["HudOverlayRenderer (Night Glass HUD)"]
```

- Bone-rigged `.cvg.json` vector assets are compiled at startup by `VectorArtLibrary`.
- Rendering quality tiers, HUD layout, and audio specifications live in [`docs/art/graphics-quality.md`](docs/art/graphics-quality.md), [`docs/art/hud-ui.md`](docs/art/hud-ui.md), and [`docs/technical/audio.md`](docs/technical/audio.md).

---

## 7. Verification & CI Gates

```mermaid
flowchart LR
    scope["Scope & Tree-Dedup (tools/ci/scope.py)"] --> analyze["Analyze (core + client, TreatWarningsAsErrors)"]
    scope --> docker["Docker Native AOT (--verify-boot)"]
    scope --> build["Build Once (layer and test solutions)"]
    scope --> dbghost["Build Debug Host"]
    scope --> dbgtest["Test Debug Build (Client + Debug Overrides)"]
    build --> fast["Test Fast Suites (Contracts, Engine Core, Graphics, Server Config, Load Bots)"]
    build --> arch["Test Architecture"]
    build --> emaps["Sharded Engine Maps (2 jobs)"]
    build --> desktop["Sharded Desktop (3 jobs)"]
    build --> live["Two Live Loopback Clients"]
    build --> host["Sharded Server (5 jobs)"]
    build --> pg["PostgreSQL 17 Stores"]
    build --> smoke["Headless Xvfb GL Smoke (2 shards, tools/screenshots/smoke.sh)"]
    dbghost --> smoke
    analyze --> ok["CI OK"]
    docker --> ok
    dbgtest --> ok
    fast --> ok
    arch --> ok
    emaps --> ok
    desktop --> ok
    live --> ok
    host --> ok
    pg --> ok
    smoke --> ok
```

- Architecture Decision Records live in [`docs/adr/`](docs/adr/); historical prompts and retired audits live in [`docs/archive/`](docs/archive/README.md).
- Full gameplay, world, social, and technical documentation index: [`docs/README.md`](docs/README.md).

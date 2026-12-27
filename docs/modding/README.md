# Carbon Community Modding Guide

Carbon supports Native-AOT-safe community mod packs without requiring external C# compilers, `.dll` plugins, or reflection.
See [ADR-069](../adr/ADR-069-community-modding-platform.md) for architecture details and [`examples/mods/crimson_relics/`](../../examples/mods/crimson_relics/) for a complete reference mod.

## 1. Installing Mods

Place unpacked mod folders or `.zip` / `.cpack` archives into a `mods/` directory:

- **Dedicated server**: auto-detects `<app>/mods`, `./mods`, or `<repo>/mods`, or set explicitly via `CARBON_MODS_DIR=/path/to/mods` or `--mods-dir /path/to/mods`.
- **Desktop client & singleplayer**: auto-detects `<app>/mods` or `./mods`, or set `CARBON_MODS_DIR=/path/to/mods` (forwarded automatically to local singleplayer hosts).
- **Disable without deleting**: create `mods/mods.json`:

```json
{
  "disabledMods": ["mod_id_to_skip"]
}
```

  A pack is on when it is not in `disabledMods` and either its `mod.json` leaves it on or `loadOrder` names it. So a pack that ships with `"enabled": false` is switched on by naming it in `loadOrder`, which is what choosing it on the Mods page does, and what a server admin does by hand.

## 2. Mod Pack Structure

```text
mods/
  my_mod/                     # or my_mod.zip / my_mod.cpack
    mod.json                  # required manifest
    pack.png                  # optional pack icon (64x64 RGBA PNG, <= 256 KiB)
    config/                   # Tier 1: gameplay data overlays (server-authoritative, synced to clients)
      items.json
      food.json
      recipes.json
      repair.json
      monsters.json
      spawning.json
      loot.json
      status_effects.json
      skills.json
      npcs.json
      worlds.json
    assets/                   # Tier 2: client resource overlays (art, audio, vfx, i18n)
      art/
        catalog.cvg.json
        items/*.cvg.json
        mounts/catalog.cvg.json
        mounts/*.cvg.json
        boats/catalog.cvg.json
        boats/*.cvg.json
      audio/
        audio.json
        sfx/*.ogg
      vfx/
        vfx.json
        sheets/*.png
      localization/
        en.ini
        vi.ini
    scripts/                  # Tier 3: sandboxed declarative event/command rules
      *.script.json
```

### `mod.json`

```json
{
  "id": "my_mod",
  "name": "My Mod",
  "version": "1.0.0",
  "carbonApiVersion": "1.0",
  "authors": ["AuthorName"],
  "description": "Short summary shown by /mods",
  "loadOrder": 100,
  "dependencies": [],
  "enabled": true
}
```

- `id` must match `[a-z0-9_]{2,48}`.
- Optional `pack.png` provides a custom pack icon in the **Mods & Resource Packs** UI (recommended 64×64 RGBA PNG, max `256 KiB`; falls back to a procedural isometric cube emblem when omitted).
- Archives (`.zip` / `.cpack`) enforce zip-slip path traversal rejection, a `32 MiB` uncompressed limit, a `512` entry limit, and a safe file-extension whitelist (`.json`, `.ini`, `.ogg`, `.png`, `.txt`, `.md`).
- Load order resolves dependencies topologically, breaking ties by ascending `loadOrder` and `id` (later mods override earlier ones). Missing dependencies or `carbonApiVersion` mismatches highlight an amber warning badge on the pack card. A client leaves out a pack that is broken (its manifest, archive, localization tables or vector art), shares its id with another, or needs a missing, disabled or cyclic dependency, together with the packs that need it, and names the reason on the Mods page; the others load. A server refuses to start instead.

## 3. Tier 1 — Gameplay Config Overlays (`config/*.json`)

Mod config files merge deterministically onto shipped `resources/config/*.json` files via `ConfigJsonMerger`:

- **Objects**: recursive property merge. Setting a key to `null` removes it. `"$replace": true` replaces the object wholesale.
- **Keyed arrays**: an element with the same key is changed in place, a new key is appended, and `{"<key>": ..., "$remove": true}` deletes it. The keys:
  - `id`: `items`, `skills`, `recipes`, `races`, `monsters`, loot `tables`, trader `profiles`, `families`, `enchants`, `structures`, lucky wheel `wedges` (`code` in `lucky_wheel_odds.json`);
  - `itemId`: the `food` array; `item`: recipe `fuels`; `monster`: `landBossLairs` and the `entries` of a spawn table;
  - `key`: status `effects`; `monster` and `effect` together: `monsterProcs`;
  - `archetypeId`: `npcs`; `worldId`: `worlds`; `biome`: `spawnTables`; `tier`: `waterSpawnTables`.
- **Every other array is appended** to the one of the base game, also a recipe's `ingredients` or a trader's `entries`. To replace it, say `"$replace": true` in the object around it and write that object whole, for example the whole recipe.
- **`npcs.json` changes existing people** (name, level, radius, capabilities). It places no new ones: an added `archetypeId` appears nowhere in the world.
- **Append helper**: `{"$append": [...]}` appends elements to a base array.
- **No `null` in a list**, and none where a value is needed: the file is refused. The `null` that removes a key (above) is the only one.
- **`roles.json` is the server operator's own**: an overlay of it is left out, and the server log says so.
- Server-syncable documents (such as `items.json`, `food.json`, `recipes.json`, `status_effects.json`, `skills.json`, `npcs.json`, `worlds.json`) are synced automatically to connecting clients with zero version drift.
- **Skill ids**: an active skill (every `effectKind` but passive mastery, `6`) needs an id from `1` to `109`, the range a cast can be sent with. The shipped skills use the low numbers, so number a mod's skills down from `109`. Loading `skills.json` fails on a higher id and names the skill.

## 4. Tier 2 — Client Resource Packs (`assets/*`)

- **Vector Art (`assets/art/`)**: Provide `catalog.cvg.json` and `.cvg.json` blueprints; new high IDs (e.g. item `9101`) or overrides apply seamlessly over shipped art.
  A monster rig must name how it arrives: `"arrival": "rise" | "leap" | "gather" | "burn"` (add `"flies": true` for a flyer, whose leap comes from above). A missing or unknown word refuses the pack with the file's name.
  A hero or monster rig must also name its build: `"build": "person" | "giant" | "beast" | "crawler" | "flyer" | "swimmer" | "ooze"`, which gives it its weight, turns, small acts, hit poses, fall and moods (`hurt_front`, `hurt_back`, `fallen_front`, `fallen_back`, `notice`, `give_up`, `weary`, `glad`) from the base art (ADR-179). A clip of the same name in the rig replaces the build's; a rig's `hurt` clip is no longer read. A missing or unknown word refuses the pack with the file's name.
- **Localization (`assets/localization/<lang>.ini`)**: Keys override or extend base `<lang>.ini` tables (`en.ini`, `vi.ini`, etc.).
- **Audio (`assets/audio/`)**: `audio.json` merges new or overridden cues by `id`; `.ogg` files resolve from the highest-priority mod first.
- **VFX (`assets/vfx/`)**: Sprite sheets or `vfx.json` clip definitions override or extend base VFX clips cleanly.

### Adding a mount

A mount is an item and a picture of an animal; no code changes.

1. In `config/items.json`, add an item with a `mountSpeed` from `1` to `3` (walking is `1`).
2. Write `assets/art/mounts/catalog.cvg.json` with one entry. It may be the only catalogue of the pack, and an `itemId` the game already has replaces that animal.

```json
{
  "schemaVersion": 1,
  "mounts": [
    {
      "itemId": 9201,
      "id": "red_horse",
      "title": "Red Horse",
      "accentColor": "#8B2D2D",
      "file": "mounts/red_horse.cvg.json",
      "frontFile": "mounts/red_horse_front.cvg.json",
      "seat": { "south": { "x": 0, "y": -22 }, "side": { "x": 0, "y": -22 }, "north": { "x": 0, "y": -22 } },
      "shadowRadius": 13
    }
  ]
}
```

3. Draw two rigs. `file` is painted before the rider, `frontFile` after them (from the side the neck, mane and head; from the front the chest, neck and head; from the back the rump and tail).
   - `frontFile` names `file` in `animationsFrom`, and both have the same `bonePivots`.
   - `file` has the clips `idle`, `walk`, `run` and `rest` (grazing or panting); a mount without `idle`, `walk` or `run` is refused. `walk` and `run` carry a `strideLength`; give `run` the landings at 0, 0.12, 0.30 and 0.42 of its cycle (hind pair, then front pair).
   - `seat` is where the rider's hips rest, per view, above the animal's feet (`y` below zero).
   - Bones: `legLeft`, `legRight` (hind), `armBack`, `armFront` (front legs), `body`, `head`, `tail`, `headgear` (ears), `aura` (eyes), `cape` (tongue).
   - Keep every polygon convex. The shipped animals use at most 26 shapes from the side for both rigs together.

`resources/art/mounts/` holds the shipped horse, wolf and stag to copy from.

### Adding a boat

A boat is an item and a picture of a hull; no code changes.

1. In `config/items.json`, add an item with a `boatSpeed` above `0` (walking is `1`; the shipped boats are `1.2` and `1.6`).
2. Write `assets/art/boats/catalog.cvg.json` with one entry under `boats`. An entry has the fields of a mount (`itemId`, `id`, `title`, `accentColor`, `file`, `frontFile`, `seat`, `shadowRadius`) and:
   - `drive`: `oars` or `sail`;
   - `length` and `beam` in world units, which size the wake and the light on the water;
   - for `oars`, `blades`: the points where the blades leave the water, per view (`side`, `south`, `north`).
3. Draw the two rigs as for a mount. With `oars`, `file` has the clips `row_side`, `row_front` and `row_back`; with `sail` it has `fill`, from a slack sail to a full one.

An item with `boatSpeed` and no entry still floats, but is drawn without a boat. An entry whose file is missing or lacks a clip is refused, and the pack with it. `resources/art/boats/` holds the shipped boats to copy from.

An item's art may add `iconShapes`, drawn only in its icon; `heldRest: "rod"` carries it as a fishing rod.

## 5. Tier 3 — Sandboxed Declarative Scripts (`scripts/*.script.json`)

- **Events**: `on_world_start`, `on_player_join`, `on_command`, `on_monster_killed`, `on_night_start`, `on_blood_moon_start`.
- **Conditions**: `minLevel`, `worldId`, `isNight`, `isBloodMoon`, `monsterId`, `chance`. `monsterId` is the `id` of the monster in `monsters.json` (`frost_wolf`), not its loot table.
- **Actions**: `announce`, `reply`, `grant_item`, `grant_gold`, `grant_xp`, `apply_effect`, `summon_monster`, `set_weather`, `set_night_event`.
- **Security**: Built-in server slash commands, such as `/op`, `/ban` or `/stop`, cannot be shadowed or overridden by mod scripts, and every event trigger is capped at `64` action steps.
- **A command belongs to one mod.** Two mods that declare the same command name are refused at load, with both names.
- **One rule, one right.** `requiredPermission` is asked for each `on_command` rule when the command runs; a rule without one is for everyone who may run `/mods`. The rules the caller may not run are left out, and the command is refused only when none is left. It is listed for whoever may run at least one of its rules.
- **`chance` cannot be foretold**: it is rolled from the server's secret, and two equal events roll apart.
- Run `/mods` in chat or server console to inspect active mods, and `/reload` to take over changed config overlays, scripts, and synced client resource packs. A `/reload` takes everything or nothing: a broken file or script is named in the answer and the server keeps what it had. Files that need a restart are listed in [server settings](../technical/server-settings.md#reloading-the-config-while-the-server-runs).

## 6. Server-to-Client Resource Pack Sync & In-Game Manager

- On login or `/reload`, the server sends a `ModAssetManifestChangedEvent` and streams only missing `assets/{art,audio,vfx,localization}` blobs into `cache/server-packs/<hash>` with a live download progress banner and cleans session packs up automatically on disconnect (see [ADR-071](../adr/ADR-071-mod-asset-sync-hot-reload-and-client-settings.md)).
- Manage local packs cleanly through the 2-column **Mods & Resource Packs** (available ↔ selected) screen from Options Hub or the in-game pause menu.

## 7. Validation & Packaging CLI (`Carbon.ModTool`)

Validate a directory or `.zip`/`.cpack` archive, or build a sandbox-verified `.cpack`:

```bash
dotnet run --project tools/mod-tool/Carbon.ModTool -- validate mods/my_mod
dotnet run --project tools/mod-tool/Carbon.ModTool -- pack mods/my_mod --out dist/my_mod-1.0.0.cpack
```

# World screenshot review

`capture.sh` renders a fixed list of world scenarios (every biome, day/night, rain, macro view, wading,
monsters, the character panel) with the real online client against a throwaway local server, and lays the results out on a
labelled contact sheet. Use it to review terrain, props, lighting and actor art before and after a change.

```bash
tools/screenshots/capture.sh [--lang <code>] [out_dir] [name_regex]

tools/screenshots/capture.sh                                  # all scenarios -> artifacts/screenshots/
tools/screenshots/capture.sh --lang vi /tmp/shots-vi          # same scenarios with the Vietnamese UI
tools/screenshots/capture.sh /tmp/shots '^(dune_desert|red_mesa)$'
SKIP_BUILD=1 tools/screenshots/capture.sh /tmp/shots night    # reuse the last build
```

Output: one `<scenario>.png` per scenario (`WIDTH`x`HEIGHT`, default 1280x720; the client window follows via `CARBON_WINDOW_SIZE`, which opens a window of that size whatever `settings.ini` says and writes nothing back) and `contact_sheet.png`. The client log lines tagged
`[Focus]`, `[Biome]` and `[Terrain]` (chunk bake time and vertex count) are echoed per scenario.

## How it works

For every scenario the script:

1. starts `Carbon.Host` (Debug build) on SQLite in a temporary directory, seeded with `CARBON_SEED`
   (default `1337`), on free-ish local ports;
2. runs `Carbon.Desktop` (Release build) under `xvfb-run` with Mesa software GL, auto-login (a fresh account
   and character per scenario), `CARBON_AUTO_EXIT=1` and `CARBON_SCREENSHOT_PATH`;
3. stops the server, then converts the BMP captures to PNG and builds the contact sheet
   (`contact_sheet.py`, `python3 -I` with Pillow).

The script has one part for each job: `server.sh` (starting, watching and stopping the server), `companion.sh` (the
table of companion kinds) and `evidence.sh` (what a failed scenario leaves). `tools/screenshots/capture.sh --self-test`
(`capture_test.sh`) plays the server and the clients with stand-ins, so it needs no build and no display; CI and
`tools/ci/verify.sh` run it.

Requirements: the .NET SDK (`$HOME/.dotnet` is added to `PATH`), `xvfb-run`, Mesa (`libgl1-mesa-dri`), and
`python3` with Pillow. Neither `capture.sh` nor `filmstrip.sh` needs a system GLFW: both take the one the Ultz.Native.GLFW NuGet
package puts under the client's `runtimes/<rid>/native/` (`client_libs.sh`).

## A scenario that fails

The script first asks whether the server still lives. If it is gone, it prints the exit code or signal and the last 60
lines of the server's log, before what the client says. Beside where the picture would be it leaves
`<name>.server.log`, `<name>.client.log` and `<name>.companion.log`; a scenario that succeeds leaves none, and old ones
of the same name are removed before the run.

The Debug server runs with the runtime's crash report on (`DOTNET_DbgEnableMiniDump=1`, `DOTNET_DbgMiniDumpType=1`,
`DOTNET_EnableCrashReport=1`). A server that dies of a signal or an unhandled exception leaves
`<name>.crashreport.json` (the stacks of all threads). The dump itself (`<name>.dmp`) is kept only with `KEEP_DUMP=1`:
it is a copy of the process's memory, so share it with care.

## A scene that is not reached

A scenario that does not show what it names saves no picture. The client prints
`[Scene] MISSING <scenario>: <reason>`, `capture.sh` echoes it and exits with a failure. This covers a menu screen that
never appears (60 s), a window, fight or subject that never came, a preview or scene name the client does not have, and a
menu scenario that entered the world instead. `filmstrip.sh` is not a scenario and is not checked.

## Scenarios

`scenarios.txt` holds one scenario per line: `name | server env | client env`. Keep a name to 18 characters or fewer: the client logs in as `shots_<name>`, usernames are at most 24 characters, and a longer name stalls before login with no capture.

| Server variable (Debug host only) | Meaning |
| :--- | :--- |
| `CARBON_DEBUG_SPAWN_BIOME=<BiomeKind>` | Every character enters at the nearest representative tile of the biome (`BiomeLocator`: ±10-tile interior; `ShallowWater` is framed wading by a shore). |
| `CARBON_DEBUG_SPAWN_TILE=x,y` | Every character enters at this world tile (wins over the biome). Also works in the hand-crafted Skyhaven hub (ADR-050), where biome and POI searches do not apply. |
| `CARBON_DEBUG_SPAWN_POI=<PointOfInterestKind>` | Every character enters just south of the well of the nearest point of interest of that type (e.g. `DesertVillage`; searched 12 sites out). A village type may name a building after a colon (`RiverVillage:Smithy`, `:Store`, `:Stall`, `:House`) to stand in front of it, and add `:inside` to stand one step through its front door (`RiverVillage:House:inside`). Villages default to the market stall. Combine with `CARBON_WORLD_SEED` in the server env for a seed that has one. |
| `CARBON_DEBUG_STATUS_EFFECTS=key:ms:stacks;...` | Every character enters the world with these status effects (ADR-029), e.g. `poisoned:110000:2;slowed:90000:1`. Prefix `v1;` to give each entry a level (ADR-036): `v1;poisoned:110000:2:3`. Durations are not clamped, so short effects last long enough to capture. |
| `CARBON_DEBUG_SPAWN_WORLD=<worldId>` | The world the spawn overrides apply to and every character enters (`skyhaven` or `overworld`). New characters start in the Skyhaven hub (ADR-050), so `SPAWN_BIOME`, `SPAWN_POI` and `SPAWN_OFFSET` imply `overworld`; give it with `SPAWN_TILE` for an overworld tile (a tile alone stays in the hub). |
| `CARBON_DEBUG_SPAWN_OFFSET=dx,dy` | Offset in tiles added to the resolved spawn (e.g. far from the starter area). |
| `CARBON_DEBUG_START_HOUR=h` | The world clock starts at hour `h` (0..24); clients follow the server clock. |
| `CARBON_DEBUG_START_LEVEL=n` | Characters enter the world at level `n` or higher (shots of mid-level UI such as the character panel). |
| `CARBON_DEBUG_FORGE_KIT=1` | New characters start with a +8 iron sword, enhancement materials, protection scrolls and 50,000 gold (forge review). |
| `CARBON_DEBUG_STARTER_ITEMS=id[xQty][+Level],...` | New characters also get these items (e.g. `3+10,4x40`: a +10 iron sword and 40 logs), to review enhanced gear. |
| `CARBON_DEBUG_ARMOR_FX=level:lines` | New characters start wearing iron armour at forge `level` (0..10) with `lines` (0..4) defense enchant lines on each piece (ADR-055). `0:0` wears nothing, and any level above 0 changes how the armour is drawn; for plain iron use `CARBON_DEBUG_STARTER_ITEMS=17,18,19,20` with `CARBON_EQUIP_ARMOR=1`. |
| `CARBON_DEBUG_RIFT_CLEAR=n` | Every rift run empties its first `n` rooms by itself (ADR-106 boss and result shots). The client side is `CARBON_RIFT=open` or `agree` and `CARBON_RIFT_SHOT=offer`, `room`, `boss` or `result`; `CARBON_COMPANION_RIFT=agree` gives the party companion the second. |
| `CARBON_DEBUG_PETS=1` | New characters start with three grown pets, one of them out (ADR-104 review); pair it with `CARBON_CAPTURE_MODAL=pets` or `CARBON_CAPTURE_SUBJECT=petfight`. |
| `CARBON_DEBUG_PLANTED_GROVE=1` | A grove of planted saplings and young trees (every other tile of a 7 × 3 patch) starts just south of the spawn (ADR-040 planting review). |
| `CARBON_DEBUG_SEASON=tet\|hung_kings\|mid_autumn\|halloween\|christmas` | The event is forced on, whatever the date (ADR-109); the `season_*` scenarios use it, `season_shop` with `CARBON_CAPTURE_MODAL=festival`. |
| `CARBON_DEBUG_FURNACE=1` | A burning furnace loaded with copper ore, coal and two finished ingots starts two tiles east of the spawn (ADR-053 furnace review). |
| `CARBON_DEBUG_FARM=1` | A field of farm plots starts north of the spawn, one column per crop and one row per stage, the ripe row next to the player (ADR-103 review). |
| `CARBON_DEBUG_MEETING=1` | The elder and the fortune teller stand two tiles apart, six tiles and more west of the spawn, so that they look at each other (prompt 293 review). |
| `CARBON_DEBUG_LODE_STAGE=1..4` | The motherlode within 24 tiles of the spawn starts with that many stages broken (ADR-194). |
| `CARBON_DEBUG_TREE_STAGES=1` | The trees nearest the spawn (out to 14 tiles) start at stump, sapling, young and mature in turn and do not grow on (ADR-040 stage art review). |
| `CARBON_DEBUG_WORN_GEAR=1` or `=p1,p2,...` | Gear from the other Debug kits starts worn to 40 % durability (blacksmith repair review; new characters otherwise start with nothing, ADR-030). A list of percents wears the durable items in slot order to those shares of their maximum, the last one repeating (durability warning review, ADR-035). |

These overrides are compiled into Debug builds of the host only (`DebugVariables`);
Release builds ignore the variables, a wrong value stops the start, and nothing is ever taken from a client. The host logs a warning when
they are active.

| Client variable | Meaning |
| :--- | :--- |
| `CARBON_FOCUS_BIOME=<BiomeKind>` | Start the camera on the biome's representative tile (pair it with the server spawn override, since the camera follows the player). |
| `CARBON_FOCUS_TILE=x,y` | Start the camera on a tile. |
| `CARBON_WEATHER=rain\|clear` | Force the weather. |
| `CARBON_WEATHER_PAST=<rain s>,<since s>` | Arrive on land that had this much ordinary rain and then this long without it: wet ground, puddles, fresh snow. Read at the first word about the weather (the `wet_*` and `snow_fresh*` scenarios). |
| `CARBON_MACRO_VIEW=1` | Zoomed-out overview. |
| `CARBON_AUTO_WALK=x,y[,seconds]` | Walk in a constant direction (actors in motion, wakes); with `seconds`, stand after that long. |
| `CARBON_AUTO_ATTACK=s` | Hold hotbar slot 1 and swing the primary action due east every `s` seconds without moving (combat frame stats; the `combat_*` scenarios). It sends real swings, so the server stays authoritative. |
| `CARBON_CAPTURE_FRAMES=n` | Also capture `n` consecutive frames after the main capture. |
| `CARBON_CAPTURE_MODAL=<window>` | Open a window before the capture and wait until it has settled: `settings` or `controls` (the Settings window), `inventory`, `character`, `skills` or `crafting` (a player-window tab), `map` or `map_legend` (the World Map), `build`, `build_station` or `build_furniture` (the build palette), `repair`, `craft_bench`, `craft_cook` or `craft_brew` (the crafting window of a station), `quests` or `elder`; `chest`, `chest_double`, `auction`, `auction_search` or `sale_warning` are placed or staged with ordinary requests. A window that does not open fails the scenario. |
| `CARBON_CAPTURE_MOUSE=x,y` | Pin the cursor at window pixel `x,y` so hover states (e.g. the stat preview) render. |
| `CARBON_CAPTURE_VOYAGE=<plan>` | The boats: `rest:x,y` sails that way and lies still, `turn` sails east and captures the turn north, `board` walks from the land into the water. The capture waits for the moment (the `boat_*` and `rod_rest_*` scenarios). |
| `CARBON_CAPTURE_FLY=1` | Take off in Creative Mode with `/gamemode creative` and hold the capture until the flight has gone on for a second (the `fly_*` scenarios). The account has to be in `CARBON_OWNER_ACCOUNTS`. `CARBON_COMPANION_FLY=1` logs in a second client that does the same, after walking as `CARBON_COMPANION_WALK=x,y,seconds` says. Let it still be walking as it takes off: the server sends a flyer's height only with its movement, so one that stood still is drawn on the ground. |
| `CARBON_CAPTURE_FISHING=<moment>,<place>` | `cast`, `wait`, `nibble`, `bite`, `fight`, `fightdown`, `fightnear`, `fightloss` (a contest at its start, with the fish swimming down, near the catch and near the loss; the `fish_fight*` and `others_fight` scenarios), `lift`, `catch`, `empty` or `gotaway`, from the `shore` or `shallow` water: the client walks to a stand clear of monsters, casts with the first hotbar item and holds the capture until that moment of the cast's story (the `fish_*` scenarios). `see_wait`, `see_fight`, `see_catch`, `see_gotaway` or `see_late` casts nothing: the client stands two tiles inland of the water and waits for another's cast to reach that moment (the `others_fish_*` scenarios). `,again` after the place fishes over and over, for the client that is watched. |
| `CARBON_CAPTURE_SUBJECT=monster\|monster:<ids>\|boss\|windup\|petfight\|swim\|dive\|fallen\|companion\|arrival\|arrival_boss` | Hold the capture (up to 900 frames, 6000 for `fallen`) until a monster (`boss`: a boss) is in the middle of the screen, a pet fights one (`windup`: a monster far enough into its wind-up that its aim is locked, ADR-158), the player swims or dives, or has lain fallen in a rift for two seconds (`rift_fallen`), or another player is on screen (`companion`, with `CARBON_COMPANION=1`). `monster`, `windup` and `petfight` also walk the player toward the nearest monster, since monsters spawn at least 12 tiles away. `arrival` waits for a monster that is arriving, `arrival_boss` (up to 6000 frames) for a boss; each frame of the series moves its arrival by 1/15 s. `monster:<ids>` (archetype ids, comma separated) waits for one of those species, up to 3000 frames, and walks to the nearest of them; the spawner chooses by weight and by level, which grows with the distance from spawn, so a run can still miss a species. A subject that never comes fails the scenario. |
| `CARBON_SINGLEPLAYER=1` (server words) | A singleplayer server, for what only such a world has (the `horn_*` scenarios): give it `CARBON_SINGLEPLAYER_SECRET`, and the client words `CARBON_USERNAME=local CARBON_PASSWORD=<that secret>`. |
| `CARBON_CRAFTING_SEARCH=<text>` | With `CARBON_CAPTURE_MODAL=crafting`: fill the recipe search, so the first match is selected. |
| `CARBON_CAPTURE_SCENE=start\|language\|options\|profile\|singleplayer\|server\|login\|register` | Capture a menu screen instead of the world (ADR-074, ADR-075). Every value needs `CARBON_AUTO_LOGIN=0` in the scenario. `start` is the first screen and `language`, `options`, `profile` (hero name and skin; `CARBON_CHARACTER_BODY` picks the body), `singleplayer` and `server` open from it. `login` and `register` are the join gate of the capture server: `login` first registers the profile name and signs out again. The script gives each scenario its own `CARBON_ACCOUNT_FILE`, so captures never read or write your remembered account. Run with `BASE_PORT=57207` to see the shipped server name instead of "Custom server". |
| `CARBON_FORGE_PREVIEW=<kind>[:s]` | Open the forge window and play one enhancement effect (`charge`, `success`, `nochange`, `downgrade`, `destroyed`), frozen at `s` seconds when given. Visual only: nothing is sent, the server alone rolls outcomes. The `forge_*` scenarios use it. |
| `CARBON_FORGE_SERIES=<attempts>` | Pick the chip of that many attempts on the open forge window and press the button, through the same clicks a player makes, so the server strikes a real series; with `CARBON_FORGE_SERIES_ASK=1` it presses once. The capture waits for the answer. The `forge_series_*` scenarios use it. |
| `CARBON_ENCHANT_PREVIEW=<n>[:tooltip]` | Open the forge window on its Enchant tab and send `n` (1..4) REAL Minor-scroll enchants for the selected item, one at a time; the server validates, spends and rolls each (ADR-052). With `:tooltip`, then hover the item in the inventory. Needs a forge in reach and scrolls (the `enchant_*` scenarios). |
| `CARBON_MENU_MOTION=0` | Hold the title scene still (reduced motion; docs/art/menu-ui.md rule 8). Menu captures wait until the whole picture is painted. |
| `CARBON_CAPTURE_PING=ms\|none` | The ping the HUD line shows (42 when not given); `none` is a link with no number yet. |
| `CARBON_GL_PROFILE=es\|core` | The OpenGL the client draws with: `es` is OpenGL ES 3.0, what a phone has; 3.3 core, what the PC has, when not given (ADR-221 D6). It may be set for the whole run, `CARBON_GL_PROFILE=es tools/screenshots/capture.sh`. The `[Screenshot]` line of the client log names the context that drew. |
| `CARBON_CAPTURE_DEBUG=1` | Draw the debug panel over sample facts and log lines. |
| `CARBON_CAPTURE_SUMMON=id:dx:dy:count,...` | At frame 90 send `/summon` for each entry beside the hero, so the births are seen; the account must own the capture server (`CARBON_OWNER_ACCOUNTS`). Several commands at once hit the chat limit: use one species with a count. |
| `CARBON_UI_PREVIEW=<state>` | Open a UI state for review: `chat-quiet` (the closed chat with fresh lines and the unread chip), `chat-whisper`, `chat-answers`, `chat-menu`, `offers`, `social-answer`, `war-offer`, `invite-cards` (a trade request and a party invitation beside a companion's duel challenge), `war-flags` (a war on the first arena with one flag of each holder), `duel-outside` (a fight against the player in view with the local player just past the ring), `party-confirm` or `party-away` (one member disconnected; sample whisper, answer, invitation, war challenge and party states; `party-confirm` clicks a Kick button once, which only asks), `toasts` (a stack of five toasts beside the right-hand cards), `toasts-long` (five of the longest notices), `bounty-done` (a finished and an open contract on the longest-named beast), `pinned-column` (three recipes pinned, so the column meets the hotbar), `chat-limit` (a chat line eight letters short of the limit), `inventory`, or `inventory-tooltip:N`, `inventory-split:N`, `inventory-destroy:N` for slot `N`, `status-hover:N` / `status-details:N` for the N-th status effect icon (ADR-029), `achievements` (the codex achievements tab), `achievement-banner` (the earned banner held), `title:<id>` (shows that title once earned; `CARBON_COMPANION_TITLE=<id>` does this for the companion), `death` (the ADR-031 death screen for a sample slime kill, with the player drawn downed), `paused` (a paused local world, ADR-199: the pages of a local world and a picture that stands, over a server that runs on), `level-up` (the level-up banner held for the current level), `offline`, `reconnecting` or `signed-out` (the server link banner in that state; the session stays connected), or `item-break:N` (the ADR-035 break toast for the item in slot `N`, with its shatter shards replayed every 0.4 s). `quest-story:letter|scene|choice|confirm` (a quest of the tool's own with a scene and a choice, in the tool's own words), `loot-row` (one drop per rarity, a forged one, one reserved for another player and a pile of gold, south of the player), `vitals-low` (22 of 100 health), `skills-cooldown` (six skills on the bar, all cooling), `skill-cast` (one of them cast; add `CARBON_CAPTURE_FRAMES=1` so the effect runs at a fixed step). Visual only; nothing is sent to the server, except the cast of `skill-cast`, which it refuses. `boss-omen` shows the signs of a world boss due in `CARBON_OMEN_SECONDS` (default 40) up and right of the hero. `boss-phase` puts a boss beside the hero and drops it to two fifths of its health at the shot. `sleep:<state>` (ADR-200) rests the hero and tells it what a server would push: `offered`, `hunted`, `bloodmoon`, `timefrozen`, `dozing` or `morning`. A name outside this list fails the scenario. |
| `CARBON_OPEN_FURNACE=1` | Open the nearest furnace's window once its state arrives (ADR-053). The `furnace_window` scenario uses it with `CARBON_DEBUG_FURNACE=1`. |
| `CARBON_PLAYER_TRADE=target\|invite\|request\|accept` | Drive player-to-player trade by itself (ADR-059): `target` targets the nearest player (the player target frame) and leaves incoming requests on screen, `invite` does the same and waits for one, `request` also asks them to trade, `accept` accepts requests; once a trade opens, `request` and `accept` offer their first bag stacks and some gold, then lock. Every step is a real request the server checks. The capture waits for the target frame (`target`), also for the request notice (`invite`), or for both offers locked (`accept`). |
| `CARBON_MAIL=send\|inbox\|write\|claim` | Drive mail by itself (ADR-110), next to a mailbox: `send` mails the nearest player two bag stacks and some gold, `inbox` opens the first letter received, `claim` also claims it, `write` fills in a new letter to the nearest player without sending it. Every step is a real request. The capture waits for the state the mode names. |
| `CARBON_DEBUG_BEDS=<n\|e\|s\|w,...>` | Stand one bed per letter beside the spawn, its head to that side (server debug kit, the `bed_*` scenarios). `CARBON_AUTO_REST=1` presses the rest key once after two seconds, `CARBON_CAPTURE_REST=self\|other\|both` holds the capture until the player, another player or both rest, and `CARBON_COMPANION_REST=1` logs in a second client that lies down where it stands. |
| `CARBON_COMPANION_MAIL=<mode>` | Like `CARBON_COMPANION_TRADE`, with `CARBON_MAIL=<mode>` (the `mail_*` scenarios). |
| `CARBON_COMPANION=1` | Log a second client into the same world at the same spawn, named `COMPANION_CHARACTER` (default `bartholomewvale`). It walks east, or in the `CARBON_COMPANION_WALK=x,y` direction, until something stops it, so pick a spawn with an obstacle where it should stand (the `armour_fx_*` scenarios). Read by `capture.sh`, as is `CARBON_COMPANION_WALK`. The script variable `COMPANION_ENV`, when set, adds those client env words to every companion, over its own (`CARBON_AUTO_WALK=0,0` replaces the walk). `CARBON_COMPANION_VOYAGE=<plan>` replaces the walk with a voyage of its own (`boat_pair`). |
| `CARBON_DUEL=invite\|accept\|forfeit\|counting\|invited\|won\|yield` | Drive a duel by itself (ADR-084): challenge the nearest player, accept, or accept and give up; `invited` only waits for a challenge, `counting` accepts and captures the countdown, `won` accepts and captures the ending, `yield` challenges and then gives up. The capture of `accept` waits for the fight. |
| `CARBON_COMPANION_DUEL=<mode>` | Log a second client into the same world with `CARBON_DUEL=<mode>` (the `duel_ring` scenario). Read by `capture.sh`. |
| `CARBON_CAPTURE_TRAVEL=<worldId>` | Board the airship balloon next to the player with the real request of the interact key and capture the flight to that world (`airship_flight`); set `CARBON_CAPTURE_FRAMES` so the flight runs at a fixed step. |
| `CARBON_CAPTURE_TOWER=<floor>` | Ask the Keeper of the tower for a floor with a real request and capture it from inside the arena (`tower_floor`, `tower_boss`, `tower_window`). |
| `CARBON_CAPTURE_COMBINE=<kind>[:all]` | Open the combine page of the forge and press `Combine` (or `Combine all` with `:all`) of that gem kind with a real request; the capture waits for the new gem, and `CARBON_CAPTURE_FRAMES` films it (`gems_combining`). |
| `CARBON_CAPTURE_DREAD=<kind>:<dx>:<dy>:<age>:<step>` | Pin a sign of the underworld (`eyes`, `shape`, `lanternSinks`, `glowcapsDark`, `ripple`, `lateReflection`) `dx,dy` tiles from the hero, at `age` seconds at the shot; each frame of `CARBON_CAPTURE_FRAMES` adds `step`, so the frames are a strip. |
| `CARBON_CAPTURE_SETTLE=<frames>` | Wait `frames` more frames after the capture is due, for what eases in after arriving (the torches of an arena). |
| `CARBON_CAPTURE_JOURNEY=<how>[:frames]` | Prepare a journey with a real request and capture it `frames` frames after the server began it (default 30): `recall` reads the scroll held in hotbar slot 1 (`CARBON_DEBUG_STARTER_ITEMS=362`), `balloon` boards the balloon next to the player. Set `CARBON_CAPTURE_FRAMES` so it runs at a fixed step. |
| `wild_balloon_*` | Not a variable: the balloon moored out in the country at `-569,381` of seed 1337 (ADR-187 D10), its camp by day, at dusk and by night, its mark on the World Map and the boarding. |
| `CARBON_CAPTURE_PET_FEED=1` | Feed the pet that is out with what lies in the first hotbar slot (`CARBON_DEBUG_STARTER_ITEMS=121`) and capture once it has eaten; the server refuses while the pet is full, so it is asked again every 120 frames (`pet_is_fed`). |
| `CARBON_CAPTURE_FLIGHT_FRAME=<n>` | With `CARBON_CAPTURE_TRAVEL`: the first capture waits `n` frames after arrival (default 14, the middle). `0` with `CARBON_CAPTURE_FRAMES=32` films the whole flight (the `flight_*` scenarios). |
| `CARBON_CAPTURE_REDUCE_MOTION=1` | Turn Reduce Motion on for the capture (`flight_down_still`). |
| `CARBON_CAPTURE_DREAD_LEVEL=<0..1>` | Hold the dread the underworld's interface reads at this level (the `deep_*` scenarios); above ground it changes nothing. |
| `CARBON_CAPTURE_DEEP_ARRIVAL=<seconds>` | Hold the name of the land below at this age of its arrival, so that a still shows it. |
| `CARBON_CAPTURE_DEATH_AGE=<seconds>` | With `CARBON_UI_PREVIEW=death`: hold the fall at this age, so that a still shows the veil closing. |
| `CARBON_EQUIP_ARMOR=1` | Equip the iron armour in the bag with real inventory requests before the capture (the companion does too), then wait for the pickup notices to fade. The `armour_fx_plain` scenario uses it. |
| `CARBON_CAPTURE_STEPS=furnace-take\|craft:<recipeId>\|bag-full` | Send real requests before the capture so its notice shows: take ingots and ore out of the open furnace (with `CARBON_OPEN_FURNACE=1`), ask for a recipe, or drop the first bag stack and take the worn helmet off into its place. The `notice_*` scenarios use it. |
| `CARBON_CAPTURE_ACT=<work>[:frames][*]` | Do `till`, `sow`, `water`, `build`, `fell`, `door` or `place.<StructureKind>` (place that piece on the tile to the east with the hammer in slot 0) with ordinary requests and capture `frames` after the last one; `*` keeps at it and `-north` after the work does it northwards. The hotbar holds hoe, seeds, can and hammer (`CARBON_DEBUG_STARTER_ITEMS=407,408x20,406,219,...`). `CARBON_COMPANION_ACT=<work>*` logs in a second client that does it beside the player (the `act_*` scenarios). |
| `CARBON_CAPTURE_CAST=<skillId>` | Use the skill scroll in the first hotbar slot (give it with `CARBON_DEBUG_STARTER_ITEMS`), cast that skill due east and capture from the cast on. The `cast_*` scenarios use it. |
| `CARBON_COMPANION_JOURNEY=<how>` | Log in a second client with `CARBON_CAPTURE_JOURNEY=<how>`; `recall-seen` waits for the player to be in view. The captured client takes `CARBON_CAPTURE_JOURNEY=watch[:frames]` (from the companion\'s preparation) or `gone[:frames]` (from its leaving). |
| `CARBON_COMPANION_TRADE=<mode>` | Log a second client into the same world, standing next to the player, with `CARBON_PLAYER_TRADE=<mode>` and the character name `COMPANION_CHARACTER` (default `bartholomewvale`, long enough to scroll in the request notice); give the player another `CARBON_CHARACTER` (the `p2p_*` scenarios). |
| `CARBON_COMPANION_FISHING=<moment>,<place>` | Log a second client into the same world that fishes over and over until the capture is taken, with `CARBON_CAPTURE_FISHING=<moment>,<place>,again`; `catch` reels its bites in, anything else lets them go. `CARBON_COMPANION_HEAD_START=<s>` logs it in that long before the player's client, instead of 6 s. A scenario with a companion keeps its name to 16 characters: the companion signs in as `shots_<name>_b`. |
| `CARBON_COMPANION_PARTY=<mode>` | Log a second client with `CARBON_PARTY=<mode>` (`invite:Name` or `accept`), so two real clients form a party (the `party_*` scenarios). The player's client takes `CARBON_PARTY=accept` and `CARBON_PARTY_SHOT` (`invite` holds the capture until the offer arrives, any other value until the party has formed). |
| `CARBON_OPEN_TRADER=1` | Open the nearest trader's window once its stock arrives. The `trade_*` scenarios use it. |
| `CARBON_TRADE_PREVIEW=basket` | With `CARBON_OPEN_TRADER=1`: stage every sellable bag stack in the "To sell" basket and two stock rows in the cart (ADR-025 D18). Visual only: nothing is sent until Sell or Buy is pressed. The `trade_basket` scenario uses it. |
| `CARBON_OPEN_REPAIR=blacksmith\|station` | Open the repair window (ADR-028) at the blacksmith or at a player station. The `repair_*` scenarios use it. |
| `CARBON_REPAIR_PREVIEW=work\|success[:s]` | Play the repair animation in that window (`work`: hammering, `success`: the bar filled and flashing), frozen at `s` seconds when given. Visual only: nothing is sent. |
| `CARBON_GRAPHICS_QUALITY=low\|medium\|high` | Force the graphics quality preset (ADR-041), over the saved setting and the GPU default. Under xvfb the GPU is llvmpipe, so the default is Low; pass `high` to review the light map, grading and bloom. Cosmetic only. |

`--lang <code>` (or `CARBON_LANG`) sets the client language for every scenario; the code must have a file in
`resources/localization/` (`<code>.ini`, ADR-023). Capture `en` and `vi` into separate output directories to compare them.

Script knobs: `SKIP_BUILD=1`, `SERVER_ARTIFACTS` (artifacts tree of the Debug host, default `artifacts/`), `COMPANION_HEAD_START` (seconds the companion gets before the captured client starts, default 6), `GRAPHICS_QUALITY` (adds `CARBON_GRAPHICS_QUALITY` to every scenario), `CARBON_SEED`, `BASE_PORT` (TCP; UDP is `BASE_PORT+1`; by default between 20000 and 27996, by the process id), `KEEP_DUMP=1` (keep the dump of a server that crashed), `KEEP_LOGS=1` (keep the logs of a scenario that succeeds too), `WIDTH`/`HEIGHT`,
`CLIENT_TIMEOUT`, `SERVER_BOOT_TIMEOUT`, `SCENARIOS` (alternative scenario file).

## HUD before/after

The HUD set covers the minimap and clock outdoors by day and night and in a village, an open trader, the inventory with
items and a tooltip, durability bars, chat, the character panel, social, the death screen, status effects, the forge and
the player-trade notice. Capture it from the base commit and from your branch, in both languages, into separate
directories, then compare the contact sheets side by side:

```bash
HUD='^(hud_day|hud_night|hud_village|trade_merchant|trade_blacksmith|inventory_open|inventory_tooltip|durability_bars|durability_tooltip|chat_active|chat_idle|stats_panel|stats_panel_hover|social_friends|social_guild|death_screen|status_strip|status_details|status_wrap|forge_success|p2p_req)$'
git switch --detach <base>
tools/screenshots/capture.sh            /tmp/hud/before/en "$HUD"
SKIP_BUILD=1 tools/screenshots/capture.sh --lang vi /tmp/hud/before/vi "$HUD"
git switch <your-branch>
tools/screenshots/capture.sh            /tmp/hud/after/en "$HUD"
SKIP_BUILD=1 tools/screenshots/capture.sh --lang vi /tmp/hud/after/vi "$HUD"
```

Run two captures at once only with different `BASE_PORT` values. A scene that lands in the Skyhaven plaza at `0, 0` on the
minimap when it should not means its spawn override did not apply; check the host log line `DEBUG world overrides active`.

## Hero attack filmstrips

`CARBON_UI_PREVIEW=inventory-destroy:N` asks to destroy the stack of slot `N`, and `focus:N` presses Tab `N` times.
The showcase also writes `item_cells.png`, every mark of an item cell in its three sizes. `gems.png` shows every gem kind by level, enlarged and at the size of a bag cell; the gem icons are written by `tools/assets/gem_art.py`.

`tools/screenshots/filmstrip.sh [out_dir]` runs the offline art showcase (`Carbon.ScreenshotTool --showcase`, no server) under
xvfb. It writes its pages as PNG, including `hero_attacks.png`: one row per hero attack, sampled through the swing at
world scale x2, with the same clip mapping, rig renderer and swing VFX as the world. `hero_impact.png` runs the real impact presenter for a
whiff and a hit at a slime: the slime flashes only when the blade arrives, and the hit-stop frames are outlined in red. Run it on two commits to compare
attack animation before and after (`docs/art/combat-animation.md`). `duel_ring_film.png` steps the duel's ring from the countdown to its end and a war flag through a change of hands. `SKIP_BUILD=1` reuses the last Release build.

`underground.png` shows the baked landmarks, seals and walls under the ground, `underground_arrival.png` the first second
in a cave and an arena and the toxic floor, and `underground_dwellers.png` every dweller of the cavern on each floor and
in solid black.

`flight_cloud_body0.png` and `flight_cloud_body1.png` show each human body on its cloud, still and in all eight directions, over
grass, snow, night and water; `flight_cloud_moments.png` shows the cloud gathering, parting, with Reduce Motion and on Low; and
`flight_cloud_film_{takeoff,hover,flight,turn,landing}.png` show each motion frame by frame.

`stall_facings.png` shows the market stall in its four facings, placed above and as a placement ghost below, which a scripted
session cannot hold turned.

The airship's pages: `balloon.png` shows the balloon moored and flying, with and without the burner and in solid black;
`flight_bank_*.png` the closing clouds at 0, 60, 120 and 250 ms; `flight_<night_up|night_down|dusk_down|rain_up>_NN.png`
film the flight at hours and in weather a scripted session cannot reach, every 200 ms, with nobody aboard. The hero in the
basket, the plate and the world behind come from the `flight_*` scenarios of `capture.sh`.

### Adding a sheet

A sheet is one class in `Carbon.ScreenshotTool/Sheets/` that implements `IShowcaseSheet`, plus one line in `Sheets/SheetList.cs`,
which lists every sheet in drawing order. It gets a `SheetSurface` (batches, font, art, item tables) and:

- clears to its own background with `surface.Clear(...)` before it draws; the device keeps the last colour set, so a sheet
  that sets none would take the one the sheet before it left;
- saves its own files with `surface.Save("name.bmp")`;
- takes shared colours from `SheetColours`, and draws the animation pages over `Sheets/Animation/AnimationGrid`.

The runner (`ArtShowcaseRunner`) only opens the window, loads and checks the art and walks the list.

### Adding a preview

A `CARBON_UI_PREVIEW` value is one class in `Carbon.ScreenshotTool/Previews/` that extends `UiPreview`, plus one line in
`Previews/PreviewList.cs`; a name that ends with a colon takes an argument (`inventory-tooltip:N`). The class keeps its own
state and overrides only what it has: `Apply` (what it shows each frame, and where the pointer goes), `Update`,
`IsCaptureWaiting`, `PinInput` and `Failure`. Extend `OncePreview` for a state staged once, `SamplePreview` for one pushed
into the session as the server would. A preview that shows nothing says so in `Failure`, and no picture is saved. A name the
list does not know fails the scenario.

### Adding a driver

Something that plays the player or holds the capture is one class in `Carbon.ScreenshotTool/Drivers/` that extends
`CaptureDriver`, plus one line in `Drivers/DriverList.cs`. It overrides only what it has: `Update`, `AfterRender`, `Steer`,
`Mouse`, `IsCaptureWaiting` and `Failure`. Updates and steering run down the list and the wait is asked up it, so the order of
the lines matters. A word only this tool reads is read in `ToolWords`; the client's own are `DesktopOptions`.

## Smoke test

`tools/screenshots/smoke.sh [--shard I/J] [out_dir]` captures the scenes of `smoke_scenes.txt` (a plain and a village at night at High,
two clients in Skyhaven at Low, a duel at High) and fails when a capture is missing, when one colour covers more than 98%
of its pixels (`check_frame.py`), when the companion client of a scene never appears, or when a frame costs more than
`frame-budgets.json` allows (`check_frame_stats.py`). It also runs the tool with `--shaders`, once for each
`CARBON_GL_PROFILE`, which compiles and links every program of the game with the driver. No pixel is compared with a reference. CI runs it across two shards in
the job "Debug build and drawn frame" when contracts, graphics, server, desktop or `tools/screenshots` change, after **Build
Debug host** builds the host in Debug (`SERVER_ARTIFACTS` when running `capture.sh` with a separate Debug tree) while
**Test Debug build** verifies the Debug client and `WorldDebugOverridesTests`; the PNGs are kept, with the logs and the
crash report of a failed scene, as the run's `smoke-captures-1` and `smoke-captures-2` artifacts for 7 days.

### Frame budgets

`frame-budgets.json` holds for each smoke scene the draw calls, vertices and managed bytes of a frame. Bytes are those of
the quietest of at least four full 120-frame `[FrameStats]` windows after the one that holds the loading, so an event that
happens once does not count and an allocation of every frame does; draw calls and vertices are the last window's. A budget
for draws or vertices is the highest of the measured runs plus a fifth, rounded up; the budget for bytes is the same small number in every
scene, since a quiet frame allocates nothing.
When the check fails, spend less,
or raise the budget in the same pull request and say why. Milliseconds are printed and never judged. The scenes force the
Christmas event, so the date does not change their figures. Nor
does the hour: the world boss is announced by the wall clock, and `smoke.sh` gives the servers a copy of `resources/config`
whose boss period never comes due, so its card is in no scene.

## Pictures of a pull request

`publish.sh` puts pictures in the folder of the pull request's number on the branch `screenshots`, which starts no CI, and prints the markdown to paste into the pull request. A picture published again under the same name replaces the one there; earlier links keep showing the old one.

```bash
tools/screenshots/publish.sh 123 /tmp/shots/night.png /tmp/shots/dune_desert.png
```

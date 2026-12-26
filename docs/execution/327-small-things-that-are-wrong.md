# 327 — Small things that are wrong

> **Type:** fix
> **Scope:** engine, server, tools (balance simulation), desktop, resources
> **Depends on:** pull request 1: 199 part 4, 206, 318 (they change the same callers and `docs/balance`). Pull request 2: 319 (it writes the language files and the guild page)
> **ADR:** none (ADR-019, ADR-021 D4, ADR-041, ADR-048, ADR-057 and ADR-111 keep their rules; ADR-141 gets a dated line for D9)
> **Declared paths, pull request 1 (engine and server):**
> - `server/Carbon.Application/World/Construction/**`, `server/Carbon.Application/World/**/InventoryService.cs`, `server/Carbon.Application/World/Loot/GroundLootService.cs`, `server/Carbon.Application/World/Commerce/EconomyService.cs`
> - `engine/Carbon.Combat/Attacks/AttackStrikes.cs`, `engine/Carbon.Combat/Hitboxes/HitboxQuery.cs`
> - `engine/Carbon.Creatures/Definitions/MonsterDefinition.cs`, `engine/Carbon.Progression/**` (one new file)
> - `server/Carbon.Application/World/Progression/CharacterProgressionService.cs`, `tools/balance-sim/Carbon.BalanceSim/CombatModel.cs`, `docs/balance/**`
> - `tests/engine/{Carbon.Combat.Tests,Carbon.Creatures.Tests,Carbon.Progression.Tests}/**`, `tests/server/Carbon.Host.Tests/**`, `tests/tools/Carbon.BalanceSim.Tests/**`
> - `docs/{building,economy}.md`
> - Caller edits only: `server/Carbon.Application/World/Players/{ConnectionRelease,LingerDetach,PlayerDepartureService,DepartureCleanup}.cs`, `server/Carbon.Application/World/Death/PlayerDeathService.cs`, `server/Carbon.Application/World/{Combat/MonsterRewardService,Combat/MonsterBlowReader,Seasons/SeasonService,Treasure/TreasureLoot}.cs`, `server/Carbon.Application/World/Hosting/Composition/**`
>
> **Declared paths, pull request 2 (desktop):**
> - `desktop/Carbon.Desktop.VectorArt/Characters/{ArmourStyle,LegArmorModels,HeadArmorModels,TorsoArmorModels}.cs`, `resources/art/items/{crystal_leggings,stormscale_legguards}.cvg.json` (the style only)
> - `desktop/Carbon.Desktop.Audio/{BossVoice,HearthVoice,Surroundings,AudioCueIds}.cs`, `desktop/Carbon.Desktop/Gameplay/Audio/WorldSoundProbe.cs`, `resources/audio/audio.json`
> - `desktop/Carbon.Desktop.Abstractions/Configuration/{DisplaySettings,HeroStore,PlayerGroupFile}.cs`, `desktop/Carbon.Desktop.Hud/Settings/**`, `desktop/Carbon.Desktop/Scenes/Profile/**`
> - `desktop/Carbon.Desktop.Abstractions/Localization/**`, `desktop/Carbon.Desktop.Hud/Social/SocialTimeFormatter.cs`, `resources/localization/{en,vi,locales}.ini`
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/architecture/Carbon.Architecture.Tests/**`, `tools/screenshots/scenarios.txt`
> - `docs/audio.md`, `docs/art/{graphics-quality,character-bodies}.md`, `docs/adr/ADR-141-one-way-to-write-a-number.md`, `docs/screenshots/327-small-things-that-are-wrong/**`
> - Caller edits only: `desktop/Carbon.Desktop.Rendering/World/{WorldSceneRenderer,Weathering/SnowLand}.cs`, `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`, `desktop/Carbon.Desktop.Hud/{Elements/HudSurface,Windows/SettingsWindow}.cs`, `desktop/Carbon.Desktop/Menu/Joining/JoinRunner.cs`, `tools/screenshots/Carbon.ScreenshotTool/CaptureListSamples.cs`

## Context

Eleven faults, each followed through the code on master ac4b4c292. They were read, not run. They have nothing in common but their size.

Server and engine:

- **A house that pulses for ever.** `BuildOrders.Start` tells the players near when a builder leaves a piece half taken down for other work. A builder who dies, loses the link or leaves the world does not go that way: `PlayerDeathService` and `LingerDetach` call `BuildJob.Clear`, and a departure calls nothing. The last word others heard is "being taken down". `ConstructionMarkerBook` keeps such a marker until the server says `Removed`, so the wall keeps its frame and its bar until they change the world.
- **Loot lies in the rock.** A kill throws its stacks and piles by fixed offsets of up to 15 units, a bonus roll by up to 14 more, a dug up treasure in a ring of 18; the token of a festival and a treasure map have offsets of their own. A tile is 32 wide. Beside rock or a wall a stack is drawn inside it, and the pickup refuses it for want of a clear line. The gold of the dead had the same fault: `EconomyService.DropDeathGold` now asks `TileWalkabilityGrid.CanStep`, alone.
- **The seventeenth in the ring.** An attack strikes at most 16 (`AttackHitList.Capacity`). `AttackStrikes` collects up to 32 and strikes the first 16 in the order of the spatial grid; `HitboxQuery.QueryArc` stops at 32 in that order too. In a crowded fight the one beside the boss may stand unhurt while one at the edge is struck.
- **The report judges a bolt otherwise than the game.** On the server the bolts of a monster that also has a spell are magical (`ResolveMonsterDamageKind`, ADR-021 D4). `CombatModel.IncomingDamagePerSecond` counts every bolt as physical. Eleven monsters have both, `ash_wraith`, `orc_shaman` and five bosses among them; their `ttd_s` in `docs/balance` is not what a player meets.

Desktop:

- **Boss music that flickers.** `BossVoice` calls a wounded boss engaged below 640 units and no longer at 640. A fighter who steps to and fro there changes the music with each step.
- **Rain under a roof, and snow that rains.** `HearthVoice` plays `rain_loop` wherever it rains outside a dungeon, as loud in a house as in the field. In a snow land the picture shows snow (`Precipitation.SnowShare`), and the ear hears the same rain.
- **A new player never gets the quality of their machine.** ADR-041 picks Low, Medium or High from the graphics chip. `DisplaySettings` starts with High instead of auto, so nobody gets that choice unless they write `auto` into the file: a laptop starts on High. The row of the settings goes round Low, Medium, High and has no way back to auto.
- **A name that was not saved.** `PlayerGroupFile` writes "not saved" to the console and says nothing to its caller. Name and look seem saved, the page closes, and the next start shows the old ones. The server list, the packs and the sign-in tell the player when this happens.
- **DEF, HP and MP in English.** The card says Defense, Health and Mana; the hint below it says "Heavy DEF & HP" (27 lines `*.hint`), and so do `tooltip.bonus_hp`, `bonus_mp`, `restores` and the lines of enchantments and sets. 319 leaves these out by name. The Vietnamese lines are whole words already.
- **The founding day of a guild** is written `2026-12-26` in every language.
- **Three leggings, one cut.** Prompt 310 gave crystal, chitin and stormscale leggings an icon each. Worn, all three have the style `greaves` and differ by colour alone.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, whoever stops working says so.** One method in `Construction` ends all work of a builder: it tells the end of a piece half taken down as `BuildOrders.Start` does, and empties the job. Death, the lost link and every way out of the world lead to it; `BuildJob.Clear` is called by nobody else. `ConnectionRelease` is passed by a lost link and by every departure, and has four parameters; it is given only the number of the connection, and at a departure the player is no longer in the registry, so its two callers hand it the player. The step of the builders already sees who is dead. The end is told while the piece still stands and nobody else is taking it down; with a second builder on the same piece the bar stays. What was worked off stays, as today.
- **D2, what is thrown lies where one could step.** The rule of the gold of the dead moves into `GroundLootService`, once: a claimed stack or pile is given the place it is thrown from and the throw, and lies at the first when a swimmer on the ground could not step to the second. Kills with their bonus rolls and the worn piece (`SpawnKillDrop`), the reward of a defence, treasure, map, token and the gold of the dead go through it; `EconomyService` loses its grid. A bonus roll is judged from the body, not from its own offset. `CanStep` knows only the next tile: a throw that reaches farther lies at the body. What is laid at the feet (a catch, a reward for a full bag) has no throw and keeps its way in. Chest, furnace and props throw at most 6 units from the middle of their own tile and stay. No draw, sum, claim or order changes.
  - The stack a player throws out of the bag (`InventoryService`, 28 units ahead, no look at the ground) asks the same class; it gets a test of its own.
- **D3, the nearest are struck.** When more stand in the area than the attack can still strike, the nearest to its middle are struck, for an arc and a circle, also with more than 32 in it. Two at the same distance go by entity. With no more than there is room for, order and result are as today, so no recorded run changes. The number 16 stays. No allocation. `AttackStrikes` chooses; `QueryArc` also serves the hero's swings and skills, whose order and number do not change.
- **D4, one rule for the kind of a monster's blow.** A definition says whether its monster casts; one pure function in `engine/Carbon.Progression` makes a `DamageKind` of that and the `AttackKind`. Server and simulation call it, and the simulation's own line goes. `docs/balance` is written again; only values that hang on damage taken may move. A critical violation is a blocker issue, not a reason to change a number of the game.
- **D5, a boss lets go later than it takes hold**: engaged below 640 as today, and until 800 once it is. Roar, phases and death keep their distances.
- **D6, one hears what falls and where one stands.** Under a roof (`Roofs.IsRoofedAt` at the hero's tile) the rain is a second cue, `rain_roof_loop`: the same file, volume 0.2 instead of 0.55. Where the hero stands in a snow land nothing is heard of the snow. `Surroundings` says which of the three it is; `SnowLand` stays the one that knows the lands. Thunder stays as it is.
- **D7, auto is the start and a choice.** `DisplaySettings` starts with auto; the row goes round Auto, Low, Medium, High. On auto it says "Auto" / "Tự động", nothing more. A file that says `high` keeps it. What only served to show auto as another word goes, if no one else reads it. The software driver of a capture is Low on auto: capture with `GRAPHICS_QUALITY=high`, but for the row.
- **D8, a hero that was not saved is told.** `HeroStore.Save` of a profile answers whether the file was written; a store kept in memory only answers yes. If not, the page stays open and the name field says it, with one new text: "Your hero could not be saved on this computer." / "Không lưu được nhân vật trên máy này." The hero stays in memory, so leaving the page still plays with it. A name asked for while joining is used and the join goes on; it says nothing new. Favourites, pins and trainings stay silent.
- **D9, a day is written as the language writes it.** `locales.ini` gives each language a `date`, required like `group`: `en` `yyyy-MM-dd`, `vi` `dd/MM/yyyy`. The owner of written time in `Localization` writes it, `SocialTimeFormatter` calls it, and its line leaves the list of `NumberWritingTests`.
  - `singleplayer.date_format` goes: the list of worlds writes the day by the same rule and adds the hour.
- **D10, an English item says whole words**: defense, health, mana, stamina, in every line an item card or its summary can show. "Heavy DEF & HP" becomes "High defense and health". `actionHint` in `items.json` is only read for an item without a line and stays.
- **D11, three cuts of leggings.** Chitin keeps `greaves`. Two new leg styles follow the icons: for crystal a split skirt with a faceted hem, for stormscale an apron of scales. Each is told from the others in solid black at game size, seen from front, side and back, and moves with its leg.
- **D12, nothing else changes**: no packet, opcode, status value, stored row or number of the game.

## Tasks

1. The tests first, each red on today's code for the reason named above; keep the output of that run for the pull request. The names say what holds:
   - A_builder_who_dies_ends_the_bar_of_the_others; the same for a lost link, for signing out and for a journey; With_two_builders_the_bar_stays; one take-down begun again goes on from where it was
   - No_loot_lies_where_the_dead_could_not_have_stepped: many kills, with bonus rolls, beside rock, a wall and a cliff, at each edge of a tile; a treasure and a token there; on open ground every place exactly as before; the assertions of `DeathGoldDropTests` unchanged (only how it builds the two services)
   - The_nearest_sixteen_are_struck: 20 and 40 in a circle and in an arc, added in three orders; with 16 the order of today
   - The_simulation_and_the_server_agree_on_every_attack_of_every_monster
   - The_boss_music_does_not_change_between_630_and_650; it ends beyond 800 and when the boss is dead or gone
   - Rain_is_softer_under_a_roof, Snow_is_not_heard_as_rain, one step out of the door brings the rain back
   - A_new_player_gets_the_quality_of_the_chip; the four steps of the row and the file after each
   - A_profile_that_cannot_be_written_keeps_the_page_open, with a folder in the place of the file
   - A_founding_day_follows_the_language; a language without `date` is refused by name
   - No_line_of_an_item_has_an_abbreviation, over the values of both languages
   - `Legs_EveryStyle_HasItsOwnOutline` with the two new styles, and crystal, chitin and stormscale have one each
2. Pull request 1: D1 to D4, one commit each with its tests, then the balance files and the two documents.
3. Pull request 2: D5 to D11, one commit each with its tests, then the documents. Captures before and after, Vietnamese client, 1280x720: the three leggings on a hero from three sides, the row on auto, the name that was not saved, a guild page.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation. A constructor you touch has at most seven parameters, or no more than before if it has more today.
- 0 bytes on the tick and in the frame in steady state. No new draw call; the two leg styles have no more parts than `Plate` and `Wrap`.
- Nobody is told of drop rates or of who else is struck: D2 and D3 stay on the server.
- Zero warnings, no suppression, no new package, project or project reference.
- If one of the eleven turns out not to be a fault, leave it out and say why; the others go on.
- Two branches from fresh `master`; pull request 2 does not wait for pull request 1.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every test of task 1 that names a fault failed before its fix and passes after it; the pull request lists those that were green before.
- [ ] `git grep -n "Build\.Clear()" -- server` finds nothing outside `World/Construction`.
- [ ] `git grep -n "SwimmerOnTheGround" -- server` finds one class.
- [ ] `git grep -nE "\b(DEF|HP|MP|ST)\b" -- resources/localization/en.ini` finds no line that an item card can show; the rest is listed with its reason.
- [ ] Existing assertions changed only where they pinned a fault: the quality a new player starts with and its round, the hints; each is named in the pull request.
- [ ] `git diff origin/master --stat -- contracts resources/config` is empty.
- [ ] `docs/balance` is written by the tool; the pull request shows `ttd_s` before and after for the eleven monsters.
- [ ] Each pull request names its faults, what the player sees or hears now, and what was not run. Whether the rain under a roof is soft enough was not heard: say so.

## Verification

```bash
# pull request 1
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release
dotnet test tests/tools/Carbon.BalanceSim.Tests -c Release
# pull request 2
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
# both
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- A bed of sound for caves, which have the one of the volcano: it needs a new recording and an ear.
- How many targets an attack strikes, and that a hero's own swing or skill reaches 32.
- How a monster leans when it runs (322), the words of the sheet and of the skills (319), boots and other worn pieces, the day in the shop of a festival.
- The quality of the menus, and old settings files that say `high` though nobody chose it.
- Faults you find beside these: list them in the pull request, do not repair them.

# 345 — The client between network and screen, in parts

> **Type:** refactor, and two small faults of the player's own screen
> **Scope:** desktop, engine (one rule and one question), server (one caller)
> **Depends on:** 317; 339 part 1 for the server caller of D4 only
> **ADR:** none (ADR-111 D6 and D8 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Networking/Player/{ActionSession,MovementSession,LocomotionSession,LocalAvatar,LocalActionState,GrowthSession,OwnActs,InventoryBag}.cs`, new files beside them
> - `desktop/Carbon.Desktop.Networking/World/ZoneWorldSession.cs`, new files beside it
> - `desktop/Carbon.Desktop.Networking/Session/{MultiplayerSession*,SessionFeedback,ChangedChunks,IWorldInboxSink}.cs`, new files beside them
> - `desktop/Carbon.Desktop.Abstractions/World/**` (the interfaces of the session, new ones beside them), `desktop/Carbon.Desktop.Abstractions/Configuration/IServerModAssetSource.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/{HudWindow,HudServerWindow,HudWindowRegistry,PlayerTradeWindow}.cs`
> - `engine/Carbon.Simulation/ECS/Systems/**` (one new file), `engine/Carbon.Maps/Generators/WorldGeneratorFactory.cs`
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/engine/**`, `tests/architecture/Carbon.Architecture.Tests/{MultiplayerSessionPartsTests,ServerAuthorityTests}.cs`
> - Documents that name a moved thing: `ARCHITECTURE.md`, `docs/world/villages-and-traders.md`, `tools/audit/README.md`; and `resources/localization/{en,vi}.ini` (the three words of `ConnectionLabel`)
> - Caller edits only: `server/Carbon.Application/World/Players/PlayerMovementStep.cs`, `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`, `desktop/Carbon.Desktop/Scenes/InWorld/**`, `desktop/Carbon.Desktop.Networking/World/{WorldArrival,WorldJourney}.cs`, and the readers of a moved member in `desktop/Carbon.Desktop/**`, `desktop/Carbon.Desktop.Hud/**`, `desktop/Carbon.Desktop.Rendering/**` (`CombatFeedbackTracker` too), `tools/{load-bots,screenshots}/**`

## Context

Earlier prompts took features, sign-in, reconnect and the way into a world out of the session. What is left:

- **`ActionSession`** (458 lines, 17 constructor parameters) is four acts: using the item in the hand, casting a skill, the harvest key, picking up. Each has its own refusals in its own order. "The slot in the hand" is read four times, the aim is made a direction twice, the locked target is read and the attack sent twice.
- It also works out which chunk a blow may change (`out invalidatedChunk`, `out modifiedChunk`), with two rules of reach and the build reach for it. **Every caller throws the answer away**: the game, the load bots, the screenshot tool. Only `ClientReachTests` asks the two rules.
- **`MovementSession`** (11 parameters, one method of about 130 lines) replays the server's correction, works out the speed, records the ticks, sends the input. The speed formula stands twice, here and in the server's `PlayerMovementStep`: walk, sprint or flight, times stats, needs and statuses; a saddle multiplies the walk.
- **`ZoneWorldSession`** (473 lines, 12 parameters) keeps the generators, builds the world, streams the chunks around the player, fetches their changes, and applies the news of props and pieces. It lists by hand the kinds of world that are not procedural, which `WorldGeneratorFactory` knows.
- **`MultiplayerSession`** (892 lines and four partial files) builds about 75 parts, forwards 109 read members and 28 requests, receives the world's inbox only to pass it on, and has two rules of its own: the automatic sign-in (`InitializeAsync`) and creative flight (`TrySetCreativeFlight`). `ConnectionLabel` and `LocalPlayerClass` have no reader outside tests; `ModAssetSyncProgress` and `ServerModAssetSyncProgress` say the same thing.

Two faults a player meets:

- **A window outlives a death.** The death screen closes the windows, but the frame ends before `WindowSync.Step`. Only the furnace is told at once. The chest, the guild vault, the trader, the auction, the mail and the trade between players let go only after the respawn, and a view that arrives after the close, the furnace's too, waits until then as well.
- **A harvest is never over.** `LocalAvatar.HarvestTarget` is set by the harvest key and never cleared. After one harvest, another player's blow on that tile at any later time, or on the same tile numbers in another world, tells the hero that their own tool is too weak.

Looked at, and they stay whole: `WorldGameplayScene` (since 316 it composes its parts and orders one frame), `WorldEntry`, `WorldArrival`, `WorldJourney`, `ChunkRingStreamer`, `ChunkDeltaRequests`, `PropNews`, `PieceNews`, `SessionPartings`. `CombatFeedbackTracker` belongs to 317, `MenuFlow` and `DesktopOptions` to 329.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Three pull requests, in this order.

**Pull request 1, the two faults**

- **D1, the dead hold no window.** `HudWindow` gets one method, "let go of what the server holds open", empty by default. `HudServerWindow` dismisses its view if there is one and shows nothing; `PlayerTradeWindow` cancels an open trade. `HudWindowRegistry` calls it for all its windows, and the death screen does so in every frame, in place of the furnace line. Do not call `Sync` there: it would open a window behind the death screen. A view is dismissed once: a trade stays until the server answers, so its window remembers which one it cancelled. A frame without a view sends and allocates nothing.
- **D2, a harvest has one answer**, as a swing has (`RecordSwing`, `TryAnswerSwing`): the tile and the time are kept, the first news of the tile within the same 2 seconds uses them up, and leaving a world forgets them, on a sign-out and on a journey, which keeps the avatar today. If that takes a line in the list of partings, `CharacterChangeTests` gets it too. The other way to the notice, a prop within `ToolReach`, stays as it is. `HarvestTarget` goes.

**Pull request 2, what the hero does**

- **D3, one class per act**, in `Player/`:

  | Class | Does | Takes |
  | :--- | :--- | :--- |
  | `HeldItemRules` | the item in the hand; why it cannot be used now, with the notice; the wait after a potion | world, local, bag, items, foods, skills, feedback |
  | `AimedAttack` | direction of an aim, locked target, the attack packet, the swing on record | world, avatar, target, commands |
  | `HandAction` | the primary action, in today's order of refusals | outbox, locomotion, `HeldItemRules`, fishing, world, acts, `AimedAttack` |
  | `SkillCastRules` | whether a skill may be cast, with the notice; its price and its waits | world, local, status effects, skills, feedback |
  | `SkillCast` | the cast: price, pose, effect, packet | outbox, locomotion, `SkillCastRules`, acts, `AimedAttack`, feedback |
  | `Gathering` | the harvest key with its search, and picking up | outbox, locomotion, `HeldItemRules`, world, avatar, acts, commands |

  `OwnActs` turns the hero towards an aim and reads the held item for a pose itself. `ActionSession` goes. The chunk result goes from `IGameplayController` and all callers, and with it both reach rules, the build reach handed in, and their cases in `ClientReachTests`; the cases about the anvil stay.
- **D4, one rule of pace.** A pure `HeroPace` beside `MovementSystem` in the engine gives the speed from flying, sprinting, the mount's multiplier and the three scales, in today's order of multiplication, so that no bit changes. Client and server call it; the client twice, on foot and in the saddle, and the ridden speed stays 0 without a mount. If 339 part 1 has not landed, leave the server's copy, and say so in the pull request.
- **D5, a step in parts**: `CorrectionReplay` (the reconciler, the server's correction, the change of saddle that comes with new effects), `PaceForecast` (stats, needs, statuses, mount and hull into the speeds of the next tick, and the mana that grows meanwhile), `MovementInput` (what is sent and when, with the keep-alive of 2.5 seconds). `MovementSession` keeps the order of one step, the jump and the tick count.

**Pull request 3, the map and the session**

- **D6, the zone in parts**, in `World/`: `ZoneGenerators` (one generator per seed and catalog; whether a kind is procedural is asked of `WorldGeneratorFactory`), `ChunkDeltaFetch` (four at a time, the checks of the generation, the farm plots, the pieces to ask for again), `ChunkSurroundings` (the ring, the cave portals, what is missing around the player), `MapNews` (a `SessionFeature`: news of props and pieces from packet to world, and the hero's own blows). `ZoneWorldSession` keeps building the world on entry and recentring it.
- **D7, a view comes from its owner**, as the sky and the needs do since 326. Three interfaces, one property each: the hero's **growth** with its requests (`GrowthSession`), the hero's **pose** (`LocalActionState`), and what waits to be **shown** (`SessionFeedback`: the five drains of `ICombatEventFeed` and the notices). The two drains of changed chunks become one property. The members they replace go from the interfaces in the same commit. Vitals, purse, position and the creative flag stay where they are.
- **D8, the session only connects, lives and forwards** (ADR-111 D6). A class of its own is the `IWorldInboxSink` and takes arrival, journey, `MapNews` and construction. `AutomaticSignIn` signs in, registers, makes the starter hero and enters. The request for creative flight is a small class beside `LocomotionSession`, which has nine parameters already. `SessionComposition` builds the parts, by area if it would pass 250 lines, and a second class lists the partings; only `MultiplayerSession` and that list take it, and the architecture test refuses a feature that does. `ConnectionLabel` with its words, `LocalPlayerClass` and `ServerModAssetSyncProgress` go; `MenuScene` reads the other. A test that asked them asks `LinkState`, or the hero's growth for the class.
- **D9, nothing else a player sees or the server receives changes**: packets and their order, notices, waits, the predicted position, the order of subscriptions and of the partings. Only names in the lists of the tests follow a class that moved.

## Tasks

1. Pull request 1: tests that fail today, in the manner of `WorldGameplaySceneInputTests.Death.cs`: a death with each server window open, a view that arrives while dead, a trade between two, and ten dead frames with one close sent. For D2: the answer, a second blow by somebody else, an answer after 2 seconds, the same tile in another world. Then D1 and D2.
2. Pull request 2, before the split, on the old code: a new recorded run of the hero's own acts in `RecordedRun/`, through the scripted server. Written down after each step: packets in order with their fields, notices, pose, waits, mana, stamina, position. It covers
   - the primary action with a bare hand, a tool, a bow, a staff, a potion, a respec elixir, a piece to build and a rod at water and on land, and each refusal, where two apply also which one wins;
   - a skill with each of its refusals; the harvest key with and without a prop; picking up;
   - walking, sprinting until exhausted, a jump, flight, a saddle and being thrown from it, a boat, a slow and a stun, a small and a large correction, and standing still past the keep-alive.

   Keep it. Then D3, D4 with table tests against numbers taken from the old formula, D5; each part its own commit that deletes the old code.
3. Pull request 3, on the old code: extend the existing recorded runs where they lack a prop and a piece changed by another player, a piece in a chunk not loaded, a chunk answer after the world was left, more than four chunks at once, a reconnect in the same zone, and an automatic sign-in with and without an account and a hero. Then D6, D7, D8.
4. Measure bytes per frame before and after with the frame allocation tests, and add one for walking, turning and standing still for ten seconds; a swing and a cast may allocate what they do today, and no more.

## Constraints

- Since #764 `docs/` is sorted into `gameplay`, `world`, `social` and `technical`, and finished prompts lie in `docs/archive/execution/`.
- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member beside a new property, no `Obsolete`, no interface with one implementation unless a test's double needs it.
- At most seven constructor parameters in every class made or split here, and no bag of dependencies to get below it.
- A frame allocates nothing in steady state, and the pieces of D3 to D6 are not slower.
- The world's lock is held where it is held today and there is no new one; a method that expects it ends in `Locked`.
- No packet, field, opcode or stored form changes. Client and server predict the same speed: the parity tests pass with unchanged numbers.
- Neighbours: 330 part 2 owns `Replication/**`, 335 the reach of stations, 337 `FireworkShow`, 338 `EnvironmentSession`, 340 the pets. Where one has landed, start from it; where not, change only your lines. Merge master before the last commit and search again for the old names.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

Each pull request answers for its own decisions.

- [ ] 1: every new test of task 1 fails without its change, and `git grep -n "HarvestTarget" -- '*.cs'` finds nothing.
- [ ] 2: `git grep -nwE "ActionSession|IsPlacementInReach|IsToolStrikeInReach|invalidatedChunk|modifiedChunk" -- '*.cs'` finds nothing.
- [ ] 2 and 3: no type that was split, and none it was split into, has more than 250 lines or more than seven constructor parameters. `MultiplayerSession` is the exception in lines: at most 700 over all its files (about 1,230 today), and its list of partial files is shorter.
- [ ] 3: in `MultiplayerSessionPartsTests` the read members went from 109 to at most 91 and the requests from 28 to at most 24.
- [ ] 3: `git grep -nwE "ConnectionLabel|LocalPlayerClass" -- '*.cs'` finds nothing, and `SessionSubscriptionTests` passes unchanged but for `MapNews` in place of `ZoneWorldSession` in its two lines.
- [ ] The recorded runs are the same before and after, but for the name `ActionSession` in `JoinRecording.txt` and `CharacterChangeTests`; the pull request names the commit each was recorded on.
- [ ] The frame allocation tests pass, with 0 bytes where they say 0 today.
- [ ] The pull request shows types, lines and parameters before and after, and what was not run. No existing assertion got weaker; the only ones removed are those of the members that went.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
# 2 and 3
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
# 2, when the server calls the rule of pace
dotnet test tests/Carbon.Host.Tests.slnx -c Release
# all
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The classes listed as staying or owned elsewhere, the menus, `DesktopOptions`, the overlays, the replica of others, other rules of reach, waits or speed, what the server does with a viewer who dies. Faults you find: list them in the pull request, do not repair them.

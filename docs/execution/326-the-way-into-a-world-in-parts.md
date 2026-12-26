# 326 — The way into a world, in parts

> **Type:** refactor (and two small faults, D3 and D7)
> **Scope:** desktop
> **Depends on:** part 1: 315 part 2; part 2: part 1, 169, 316 (both change the HUD files that read the sky and the needs)
> **ADR:** none (ADR-012, ADR-111 D6, ADR-129, ADR-136 and ADR-138 keep their rules)
> **Declared paths:**
> - Part 1: `desktop/Carbon.Desktop.Networking/World/WorldEntrySession.cs` and new files beside it, `Session/{SessionFeature,SessionFeatures,SessionFeedback,MultiplayerSession*}.cs` and new files beside them
> - Part 1: `desktop/Carbon.Desktop.Networking/Player/{LocalPlayerState,PendingCorrection}.cs` and new files beside them, `Crafting/**`, `Social/**`
> - Part 1: `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer.cs`, `World/Passes/SpriteVfxPass.cs`, `World/Props/GrassBend.cs`, `Effects/SpriteVfxLayer.cs`, `Atmospherics/FoliageTrampleCache.cs`, `Feedback/{CombatFeedbackTracker,CombatTextFeed,DebrisParticleEmitter}.cs` (one way to forget, D7)
> - Part 1, caller edits only: `desktop/Carbon.Desktop.Networking/**` (the hooks of the features go, D2; who reads the hero's state names the part it reads, D5)
> - Part 2: `desktop/Carbon.Desktop.Abstractions/World/{IWorldTerrainView,IWorldCombatView,IWorldInventoryView,ItemUseRules}.cs` and three new interfaces beside them, `desktop/Carbon.Desktop.Networking/Replication/EnvironmentSession.cs`, `Session/MultiplayerSession*.cs`, `Player/**` (the needs and the waits of part 1)
> - Part 2, caller edits only: the files under `desktop/Carbon.Desktop.Hud`, `desktop/Carbon.Desktop.Rendering`, `desktop/Carbon.Desktop` and `tools/` that read a member D8 moves
> - Both: `tests/desktop/Carbon.Desktop.Tests/**`, `tests/architecture/Carbon.Architecture.Tests/MultiplayerSessionPartsTests.cs`

## Context

**`WorldEntrySession` (452 lines, 25 constructor parameters)** is three ways into a world: the first entry, the return after a lost link, and the journey to another zone. Each asks or is told, forgets the old world and takes the new one, and each forgets by hand. The rest stands in `MultiplayerSession.ClearWorldState` and `OnConnectionLost`, in 75 overrides of three hooks in 34 classes (most say `=> this.Reset()` twice), and in a table of `CharacterChangeTests`. Nobody can read in one place who is emptied when. What the code does today with what is not a feature, and with the features it calls by name:

| What is kept | Entry, before the question | Entry, after the answer | Return, before / after | Journey, at the packet / in the frame | Link lost | Sign-out |
| :-- | :-- | :-- | :-- | :-- | :-- | :-- |
| figures, deaths, target | all | all but the figures | as entry | all / all but the figures | all | all |
| number of the wallet message, needs | yes | - | yes / - | - | - | yes |
| purse | yes | - | - | - | - | yes |
| titles, progress | yes | - | yes / - | - | yes | yes |
| status effects | yes | - | - | - | yes | yes |
| generation, chunk requests, changed chunks | - | yes | - / yes | generation / requests, chunks | - | yes |
| numbers, impacts, broken items, notices | - | yes | - | - | - | yes |
| sheets of effects still to be drawn | - | - | - | - | - | - |
| bag | - | yes | - / asked for again | - | - | yes |
| pose, anvil, wheel | - | yes | - | - | yes | yes |
| predicted ticks | - | yes | - / yes | - | - | yes |
| correction still to replay | - | yes | - / yes | - / yes | - | yes |
| chest | - | - | - | - / closed, watch forgotten | yes | yes |
| tower run | - | - | - | unless it leads into the tower / - | yes | yes |

- **The question** (`CharacterSelect`) is filled at two places, once with the look and once without a word about it. The fallback `"skyhaven"` for a world without a name stands at six places in two classes. `PendingCorrection` has two ways to be forgotten that nobody can tell apart from outside.
- **Order.** The server sends figures, titles, effects, wallet and needs before it answers. Issue #410 and `EnterWorld_AnEffectPushedBeforeTheReply_IsStillShownAfterEntering` moved four things in front of the question, one by one. The rest is still emptied after the answer: a notice, a skill's wait or a blow that came meanwhile is lost (the waits heal with the next regular stats push).

**`LocalPlayerState` (444 lines)** is everything the server says of the hero: vitals, purse with its message number, needs, growth and training, the waits of skills, look, traits. Twelve classes take all of it, besides `MultiplayerSession`. `ApplyStatsSync` alone has 130 lines, most of them the rule that joins predicted waits with told ones. The starting values stand three times (initialisers, `Reset`, `ForgetWalletNumberAndNeeds`), training twice (three fields here, three in `CharacterProgressionState`). `Defense`, `Malnutrition` and `Mood` are written and read by nobody; `SetRegenStateForTesting` is for one test. "Is this a creative hero" is written as a bit test about a dozen times in this project, "power is at least 100" nine times in four classes.

**`ForgeSession` (402 lines)** sends three requests that share all but the packet and what is done with the answer; it also is what the last upgrade and the last enchant gave. `LastSucceeded` is read by tests only. **`SocialSession` (395 lines)** is five books in one snapshot (friends, guild, applications, directory, blocked) with a sixth for the tags, and over twenty times "the column's value, or a default when the column is short".

**`MultiplayerSession` (873 lines)** still passes on what others keep, member by member: `IWorldReadModel` counts 127. The sky (8 members, kept by `EnvironmentSession`), the needs (9) and the waits of skills (3) each belong to one owner and are read by some 15 files outside tests.

Two faults (by reading; show each in task 2):

- **The old world is drawn in the new one.** A journey drops none of the numbers, impacts and sheets that wait for the frame. A sign-out leaves the sheets, and the next hero's first frame draws them. In the renderer `EnsureWorldBound` resets loot, stains, marks and rings, but not the numbers, shards, health trails and picked target of `CombatFeedbackTracker`, not the running sheets of `SpriteVfxLayer` (a delayed one can still start), and not the bent grass, which is kept by tile.
- **What is told before the answer is thrown away** (above).

Looked for and not a fault: status effects are emptied before the question; the comfort of a room and the preview of a placement forget their world since 315 part 2; ticks predicted before a journey are dropped by the first acknowledged tick after it.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, two pull requests** from two branches, `[exec/326]` part 1 (D2 to D7, D9, D10) and part 2 (D8 to D10). Each is complete by itself and the work of one session, whose first message names the part; without one, do the first that is not on master.
- **D2, one list says who forgets when.** It stands where `MultiplayerSession` names every feature today, one line each: who, at which partings, and which method. The partings are a closed set: the link is lost, the same hero asks again, a hero asks to enter, the hero goes to another world (which one is told, for the tower) in its two halves, at the packet and in the frame, signed out. Figures, purse, needs, bag, pose, prediction, queues and the world itself are lines of it like the features. `SessionFeature` loses its three hooks and the features their overrides; `ClearWorldState`, `OnConnectionLost` and the three ways in only name a parting. The order stays, and so does what runs under the world's lock: features first and without it, then the rest in one hold. The table above and `s_clearedBy` are the content; a cell changes only where D3 and D7 say so. What belongs to the link and not to a hero (the server's config and mods) forgets at sign-out alone.
- **D3, forget, ask, take.** Whatever a way in forgets is forgotten before the question goes out; after the answer nothing is emptied that a push can have filled meanwhile. After it stay only what needs the answer: the own figure leaves the others, the generation moves, and a world, a clock and a prediction begin. The purse is not shown empty on a return, and the old bag stays on screen until the new one is there.
- **D4, the way in is four classes**: the question (one filling of `CharacterSelect`, the wait, the answer) for entry and return; the arrival, which takes `CharacterEnterWorld` into avatar, clock, hero and world, at once or through the inbox; the journey, which takes `WorldZoneTransfer` and its frame half; and the entry itself, which waits for the config, asks, arrives, fills the bag and gives one outcome. Why an entry failed is a value; one method turns it into the texts of today. A world without a name gets its name at one place.
- **D5, the hero in parts**: vitals, purse, needs, waits of skills (told, predicted, joined, counted down), and growth with training kept once. Each has its starting state once, takes its share of a packet itself, and is what a reader is given. Creative and the least power are asked of one place each. What nobody reads goes; the test sends a packet. `LocalPlayerState` goes, or only hands a packet to its parts.
- **D6, anvil and people**: the three requests of the anvil share one sending; the last results are a class of their own that the panel and the reset use. `SocialSession` becomes the requests and the books: friends, guild with its applications and directory, tags. The snapshot the HUD reads stays one record with one revision. A short column is read by one method.
- **D7, what is drawn goes with its world.** A journey drops the numbers, impacts, broken items and sheets of the world left and keeps those that arrive after the packet; notices stay. An entry and a sign-out drop all of them. `EnsureWorldBound` clears the tracker (not the eased bars of the hero), the sheets and the grass. A return into the same world clears none of these.
- **D8, views come from their owner.** Sky, needs and waits of skills each get one interface, implemented by the class that keeps them and handed out by one property; the 20 members leave `IWorldTerrainView` and `IWorldCombatView`. `IsCreativeBuildMode` goes: `IsLocalPlayerCreative` says the same; it is in `IWorldCombatView`, so `BuildSnapshot` and `BuildInspectorStrip`, which take only the bag's view, are given the answer by their caller. The other members stay for a later prompt.
- **D9, narrow constructors**: at most seven parameters for each class written here, five for a method, and no parameter object made only to get under the number. The constructor of `MultiplayerSession` composes and has no rule.
- **D10, nothing else changes**: wire, texts, waits (15 s for an entry, 5 s for a request), the order of what is sent, threads and locks.
- **D11, a blow told between the journey and the next frame is shown.** The old world's marks are dropped when the journey is taken, before anything of the new world can be told, and not a second time in the frame.

## Tasks

1. Part 1, before the split, on the old code, commit a recorded run in the way of `tests/desktop/Carbon.Desktop.Tests/RecordedRun/`, with a scripted server like `ScriptedBagServer` that says each push before and after its answer. The script: an entry; an entry refused, busy and never answered, then a second hero on the same link; a journey out, home, into the tower and out of it; a lost link, a return into the same world and into another; a sign-out and another hero. Before each step everything in the table and every feature of `CharacterChangeTests` is filled. Written down after each: what is still kept, notices, queues, what was sent, and the text of a failure.
2. One test for each fault that fails on the old code: a notice and a skill's wait told before the answer; a queued sheet after a sign-out; a number and a delayed sheet after a journey, in the session and in the renderer without a device (`WorldSceneRendererHeadlessTests`); and a blow of the new world that comes between the packet and the frame is still shown.
3. Part 1: D2 first, with a test that reads the list (each parting × each line) in place of `s_clearedBy`, then D3, D7, D4, D5, D6. Each its own commit that deletes the old code, with tests of the new class without a session where it needs none. The join of told and predicted waits gets a table test before it moves: grace running or not × lock told or not × a potion's wait longer or shorter than the told one.
4. Part 2: record what `RecordingWorldSession` and `SubstituteWorldSession` answer for the 20 members, then one owner after the other.
5. Measure before and after with `AllocationProbe`: a frame with four waits running, a stats push, a friend's presence among 50 friends. Bytes are equal or lower.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split. These rules are the client's alone and stay in `desktop/`.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation except the three that the HUD's doubles implement (D8).
- Members that expect the world's lock say so (`Locked`); no second lock. The frame allocates nothing in steady state.
- `CharacterChangeTests` and `SessionSubscriptionTests` name every session: new ones get their line, and which class takes a packet first does not change. What a test reads by reflection follows.
- Neighbour: 317 changes how `CombatFeedbackTracker` and `CombatTextFeed` keep the numbers; start from its result if it has landed, and add only the one way to forget. 325 changes `SpriteVfxLayer`, `SpriteVfxPass`, `DebrisParticleEmitter`, `CombatFeedbackTracker`, `WorldSceneRenderer` and `CombatHitSession`: the same holds, and its memory of shots gets its line.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

Part 1 answers for the lines about the way in, the hero, the anvil and people; part 2 for the views.

- [ ] No type this prompt writes or splits, `MultiplayerSession` excepted, has more than 250 lines or a constructor with more than seven parameters.
- [ ] `git grep -nE "override void On(ConnectionLost|WorldLeft|ZoneLeft)" desktop/Carbon.Desktop.Networking` finds nothing, and no class outside the list and its lines empties what another keeps.
- [ ] `git grep -n "PacketFactory<CharacterSelect>" desktop` finds one place.
- [ ] `git grep -nwE "Malnutrition|SetRegenStateForTesting|LastSucceeded" desktop/Carbon.Desktop.Networking` finds nothing.
- [ ] `WorldReadModelMembers` in `MultiplayerSessionPartsTests` is at least 17 lower after part 2, and `GameplayControllerMembers` is not higher.
- [ ] The recorded run did not change but for the lines of D3 and D7, each in the commit that makes it so.
- [ ] The tests of task 2 failed before the repair and pass after it.
- [ ] The figures of task 5, the list of D2 as a table, types and lines before and after, and what was not run are in the pull request. No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The connection and its waits (274, 320), `ZoneWorldSession`, `ActionSession`, `LocomotionSession` and `MovementSession` beyond their calls; the vitals, purse, growth and pose as views of their own (some 60 files read them); the camera under the settings window; an entry whose bag never came, which leaves the hero in the world while the menu shows an error; the server. Faults you find: list them in the pull request, do not repair them.

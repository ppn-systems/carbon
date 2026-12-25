# 192 — A server that forgets nothing: eleven faults in friends, chat, chests, furnaces, building and harvest

> **Type:** fix
> **Scope:** `server`, `engine`, `desktop`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `server/Carbon.Application/Social/**`
> - `server/Carbon.Application/Chat/**`
> - `server/Carbon.Application/World/Admin/**`
> - `server/Carbon.Application/World/Construction/**`
> - `server/Carbon.Application/World/Storage/**`
> - `server/Carbon.Application/World/Smelting/**`
> - `server/Carbon.Application/World/Treasure/**`
> - `server/Carbon.Application/World/Codex/WorldCodexCoordinator.cs`
> - `server/Carbon.Infrastructure/Configuration/HostRuntimeOptions.cs`
> - `engine/Carbon.Progression/Config/ProgressionConfig.cs`
> - `engine/Carbon.Maps/Settlements/VillageMaterializer.cs`
> - `engine/Carbon.Maps/Caverns/CavePortalMaterializer.cs`
> - `desktop/Carbon.Desktop.Networking/Smelting/**`
> - `desktop/Carbon.Desktop.Networking/Storage/**`
> - `desktop/Carbon.Desktop/Gameplay/Smelting/**`
> - `tests/**`

## Context

Readers of the last round found these faults on master by reading; nobody has run them. Each has a way to show it. Check each statement, write the failing test first, and drop a statement that proves wrong, saying why in the pull request. They are small and have nothing to do with each other: one commit each.

1. **An old connection takes the new one off the list.** `SocialService.OnPlayerLeft` removes the character from `ById` and `ByName` without asking whether the entry still belongs to that connection. `WorldDirectory.TryEnterWorld` ends an older session of the same character without a report; `LeaveWorld` reports it when the old connection closes later. From then on friends and guild see the player offline, and a friend request or an invitation answers that they are not there.
2. **Blocks and mutes are lost.** `ChatService` saves them before the stored list was loaded: `IsModerationLoaded` is written and never read. A block made before `LoadModerationAsync` ended, or after it failed, saves a row with only that block; an unblock made before finds nothing, and the load brings the block back.
3. **A guest keeps looking into the chest.** `ChestService.BroadcastStatus` and `RefreshTileViewersLocked` send the contents to every viewer without asking the right again; `FurnaceService` does ask. The owner takes a guest's right back and moves an item: the guest receives the new contents, and `IsOpenByAnother` keeps the chest out of the owner's crafting until the guest closes the window.
4. **A furnace that is gone stays open.** `FurnaceService.SweepDemolishedLocked` tells nobody, and `FurnaceSession.OnStatus` ignores the status of the packet. A opens a furnace, B breaks it: the window stays with the old contents and every move is refused.
5. **A big rug loses two corners.** `ConstructionService.MarkFootprintDirty` marks the chunk of the anchor and of the opposite corner. A structure of two by two tiles over the corner of four chunks loses the other two at a restart, and after a demolition they come back.
6. **A tree hides itself.** `TileReach.HasLineOfSight` takes the direction from the middle of the prop's collision and the aim point from its foot. Straight south of a tree, within two tiles, the ray ends behind the trunk: `OutOfRange`.
7. **The treasure hunt of the last visit.** `TreasureService.LoadTreasureAsync` removes the marker of whichever load is running. Enter, leave, enter again while the store is slow: a map is accepted before the stored hunt was read and overwrites it.
8. **The administrator repairs too little.** `WorldAdminInventoryService` fills up to `def.MaxDurability`; everybody else asks `ItemEnhancementPolicy.GetEffectiveMaxDurability`. A weapon at +10 ends at two thirds.
9. **A member without a last visit.** An applicant who is accepted while offline sits in the member list with last online 0 (`GuildApplicationCommands`).
10. **Two variables are thrown away.** Started with only the flag `--singleplayer`, `CARBON_SINGLEPLAYER_ALLOW_CHEATS` and `CARBON_SINGLEPLAYER_DEFAULT_GAMEMODE` do nothing, because `HostRuntimeOptions` applies them before the flag is read.
11. **A config that breaks later.** `ProgressionConfig.Validate` never looks at `SkillTraining`: a file with `"skillTraining": null` loads, also while the server runs, and the first skill scroll throws. In the same way a `structures.json` without a kind that a village or a cave builds is accepted: the server places the shipped tile, the client leaves it out, and the wall is solid but not to be seen.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **An entry leaves only with its own connection** (1). The same question is asked wherever a list is keyed by character and cleaned by connection; look for its brothers in the same folders and name them.
- **Nothing is saved before it was loaded** (2). A change made early is kept and put on top of the stored list when that arrives, an unblock too. A load that failed is tried again, with a pause between tries; until one succeeds the player is protected by what is in memory and nothing is written. No message of the chat waits for the load.
- **The right is asked at every push** (3), as the furnace does. Who has lost it gets the answer that closes the window, and is no viewer any more. Crafting from chests sees the chest again at once.
- **Gone is told** (4): viewers get `NotFound` with the tile, as for a chest, and the client closes the window for every status that says the furnace cannot be used. The contents fall out as today.
- **Every tile marks its chunk** (5), once per chunk.
- **One point** (6): direction and aim start from the same middle. The test stands on all eight sides of a tree, a rock and a bush.
- **A marker belongs to its load** (7): a load removes only its own.
- **One maximum** (8) and **one time** (9): the time of the character row when there is one, otherwise the time of the application.
- **First the flags, then the variables that depend on them** (10); a flag wins over a variable, as documented in `docs/server-settings.md`.
- **A config is refused when it is read** (11), with the name of the missing section or kind and of the file; a reload keeps the old one.
- `WorldCodexCoordinator` reads the time from its `TimeProvider` in the three places that still ask the machine.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). A rule stands in one place; no forwarding member, no fallback for an older version.
- No allocation on the tick or per push in steady state; the allocation tests stay as they are.
- Zero warnings and no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- Open branches: prompt 137 edits `ChatService` and the account store, prompt 157 edits `FurnaceService` and `WorldCodexCoordinator`, prompt 133 edits `HostStartupBindings`. Keep your edits there small; you merge master at the end.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Eleven points: each has a test that failed before its fix, or a line that says why the statement was wrong. The pull request holds the table.
- [ ] No test sleeps: a store that waits is a double the test lets go.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Splitting the services named above; prompts of their own follow.
- The cached account and its ban (prompt 190), chests in the stored chunk and the numbers of a prop that a chunk brings to the client (prompt 181).
- Rewards and a full wallet (prompt 191).

# 168 — A player action touches its feature and not the core

> **Type:** refactor
> **Scope:** `server`, `tests`, `.claude/skills`
> **Depends on:** 165 (merged)
> **ADR:** none (amends ADR-111 with a dated line)
> **Declared paths:**
> - `server/Carbon.Handlers/**`
> - `server/Carbon.Host/Startup.cs`
> - `server/Carbon.Host/Composition/HostStartupBindings.cs`
> - `server/Carbon.Host/Composition/WorldPorts.cs`
> - `server/Carbon.Host/Lifecycle/SingleplayerControlChannel.cs`
> - `server/Carbon.Abstractions/World/**`
> - `server/Carbon.Application/World/**`
> - `server/Carbon.Application/Commands/BuiltInCommandDependencies.cs`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/architecture/Carbon.Architecture.Tests/**`
> - `.claude/skills/carbon-handlers/**`

## Context

A player's action still passes the whole world: `WorldDirectory` holds six nested routers with about 60 one-line forwards, `ItemHandlers` has seven files and maps the packets of fifteen features, and `IWorldCommandTarget` lists every command of every feature. Two mappings of the same handler class went unnoticed.

The plan was made by reading the source of master `b80c4452` and of the open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- Tests first: one table with permission, rate limit, timeout and encryption of every client opcode, and one test that says each handler class is mapped exactly once. MailHandlers is mapped twice in HostStartupBindings today (lines 84 and 94); the second line goes.
- `IConnectionPort<out TPort>` (server/Carbon.Abstractions/World) has the one method For(connectionId) and gives the feature's port in the world of that connection. `ConnectionPort<TPort>` implements it with WorldSessions and a typed selector over WorldFeatures. WorldPorts (server/Carbon.Host/Composition) creates one per port. There is no lookup by type and no reflection.
- Each feature gets a port named as IWorldTradeService is: IWorldInventoryService, IWorldForgeService, IWorldCreativeService, IWorldFishingService, IWorldTreasureService, IWorldQuestService, IWorldSeasonService, IWorldLuckyWheelService, IWorldProgressionService, IWorldSurvivalService, IWorldPetService, IWorldBuildingService, IWorldHarvestService, IWorldFarmingService, IWorldChunkService and IWorldShrineService. The feature's own class implements it.
- One command queue stays (ADR-017). WorldCommandExecutor keeps its four gates (dead, bag frozen, bag locked, dueling) as one table by WorldCommandKind and hands the command to an array of IWorldCommandHandler, which the feature classes implement. IWorldCommandTarget goes.
- Fishing goes first as the pilot, in a commit of its own. Then one commit per feature.
- ItemHandlers (7 files) becomes InventoryHandlers, CreativeHandlers, ForgeHandlers, TraderHandlers, FurnaceHandlers, ChestHandlers, PlayerTradeHandlers, BountyHandlers, LuckyWheelHandlers, TowerHandlers, RiftHandlers, FishingHandlers, TreasureHandlers, QuestHandlers and SeasonHandlers in server/Carbon.Handlers/<Area>. EntityHandlers (3 files) and MapHandlers split in the same way. Attributes are copied unchanged; each class has one MapHandlers line and takes only the ports it calls.
- Deleted: IAuthoritativeWorld, IWorldMapService, IWorldEntityCommandService, the six nested routers of WorldDirectory with its about 60 one-line forwards, the rest of AuthoritativeWorld.Features.cs, and the run-time casts `world as IWorldGuildWarService` and `world is IAchievementService`. BuiltInCommandDependencies and SingleplayerControlChannel take what they use.
- Startup.Build takes the WorldDirectory and creates WorldPorts itself, so that Program.cs, which belongs to prompt 171, does not change.
- The Try... methods that only tests call leave AuthoritativeWorld and become extension methods with the same names in the test class WorldActions, so the tests keep their text.
- Answers, status codes, the order of checks and the rate limits stay identical. The skill carbon-handlers describes the new way: contract, port, command, handler, one line.

## Tasks

1. The opcode table and the test of the single mapping, green on the old code (the second `MailHandlers` line goes first if prompt 133 has not removed it).
2. `IConnectionPort`, `ConnectionPort`, `WorldPorts`; fishing as the pilot.
3. One commit per feature: port, handler class, command.
4. The gates of the command executor as one table; `IWorldCommandTarget` goes.
5. The leftovers named under Deleted; the skill.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. OpcodeWiringTests, HandlerContextTests, ServerAuthorityTests, WorldPortTests, MutationReplyFilterTests, WorldCommandExecutorTests, the text of the scripted run, and the opcode table that is written first.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: What prompt 171 owns: server/Carbon.Host/Networking/**, Program.cs, HostCommandComposition.cs, HostModdingComposition.cs, server/Carbon.Abstractions/World/Sinks/** and World/Replication/OutboundTickBuffer.cs. contracts/** does not change.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named under Decisions as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round (prompts 159 to 172). Faults you find on the way: fix them only when this change needs it, else list them in the pull request.

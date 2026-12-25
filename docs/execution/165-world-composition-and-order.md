# 165 — The world is a lock, a composition and two ordered lists

> **Type:** refactor
> **Scope:** `server`, `tests`, `.claude/skills`
> **Depends on:** 164, 170 (merged)
> **ADR:** none (ADR-130 of prompt 164 covers it; add a dated line where the result differs)
> **Declared paths:**
> - `server/Carbon.Application/World/**`
> - `server/Carbon.Host/Program.cs`
> - `server/Carbon.Host/Configuration/ServerGameConfig.cs`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/shared/TestWorld.cs`
> - `tests/architecture/Carbon.Architecture.Tests/WorldCompositionTests.cs`
> - `.claude/skills/carbon-repo-navigation/**`
> - `.claude/skills/carbon-handlers/**`
> - `.claude/skills/carbon-engine-ecs/**`

## Context

After prompt 164 each need of a feature has an owner, but the world still builds everything in a constructor of 484 lines, runs its tick as one long method in which the order of about 48 steps is only implied, and carries the rules of night, cavern hazard, regeneration, bounds and despawn in `AuthoritativeWorld.TickAndAoi.cs`. What several worlds share hangs on them through nullable setters and `Attach…` calls, so that a world exists in a half-finished state.

The plan was made by reading the source of master `b80c4452` and of the open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **Delivery: three pull requests**, one after the other, each by one session on one branch. (1) The order of a tick: `WorldTickOrderTests`, `WorldTickOrder`, the rules of `TickAndAoi` in classes of their own, and entry and exit. (2) What worlds share: `SharedWorldState`, `WorldLoader`, `WorldShutdown`, what is left of the many ways to hand over game data. (3) `WorldComposition`, `WorldFeatures` and the skills. The first message of your session names your part. Other branches edit the constructor of `AuthoritativeWorld` while part 1 runs: touch only the lines there that part 1 needs.
- The prompt is older than the parts of 164, 178, 222, 234, 260, 262, 266, 287 and 290 that are on master now: names, line counts and numbers below may have moved, and some of it may be done. Read first, then list in the pull request what was done already.
- Write WorldTickOrderTests first: the names of all steps of a tick in the order of today, those under the lock and those after it, as a list in the test. The scripted run pins what the steps do.
- WorldComposition (World/Hosting) takes the body of the 484-line constructor in the same order, one private method per area: terrain and simulation, players and saves, items and stations, combat, arenas, world events. AuthoritativeWorld receives the finished parts and builds nothing.
- WorldFeatures (World/Hosting) has one get-only property per feature service and no method. A guard forbids the type inside the feature folders, so that it cannot become a service locator. Only the composition, the tick order and the ports of prompt 168 see it.
- SharedWorldState is made in Program.cs before the first world and holds what several worlds share: build rights, cooldowns, rift payouts, codex cache, season switch, character writes, cave entrances, bounty service and progress, lifecycle observer. Services that need the directory themselves (notices, presence, parties, system mail, achievements, war) are `Late<T>` slots in it. The Shared... properties of AuthoritativeWorldDependencies, the nullable setters and the Attach... methods go. The small parts WorldDirectory.SystemMail, .Achievements, .Parties and .WorldBoss (20 to 40 lines each) dissolve into it and into WorldSessions.
- WorldTickOrder (World/Hosting) holds two arrays of `WorldStep(string Name, WorldStepAction Run)`, about 48 steps in the order of today, built once. StepFixedTick only loops over them. A new feature adds one line at its place.
- The rules in AuthoritativeWorld.TickAndAoi.cs become classes with one job each in the folder of their feature: WorldBounds, PlayerMovementStep, HealthRegeneration, CavernHazardStep, NightState, MonsterWatch, DespawnStep and PlayerObservationStep. The partial file goes.
- PlayerAdmissionService and PlayerDepartureService (World/Players) take entry and exit. The snapshot for the save is the fixed point: what happens before it today happens before it afterwards, and the war step stays behind it (ADR-097).
- WorldLoader takes the start from the store. WorldShutdown takes the end: waiting requests fail, last save. WorldDirectory calls both.
- Both positional ApplyGameData overloads (AuthoritativeWorld and WorldDirectory) go; Program.cs, the config reload and the tests pass one WorldCatalogSnapshot. The call right after construction in Program.cs goes once a test proves that a world built with all tables is the same without it (the call also renews the bounty policy).
- The skills carbon-repo-navigation, carbon-handlers and carbon-engine-ecs say how a feature is added: a class in World/<Feature>, one line in WorldComposition, one property in WorldFeatures, one step if it ticks. The tick allocates nothing more: cached delegates, concrete enumerators.
- `IChatBlockList` gets a slot of its own in the composition: today `AuthoritativeWorld` gets it by casting the notice service.

- No class made here has more than 200 lines or more than seven constructor parameters, but for `WorldComposition`, whose length is the list of features; there each area is a class of its own if the whole passes 400 lines.
- What reads or writes the bounty contracts for all worlds (`BountyStore`) belongs to the directory's shared state, not to one world (part 2).

## Tasks

1. `WorldTickOrderTests` on the old code, beside the scripted run of prompt 159.
2. `WorldComposition`, then `WorldFeatures` with its guard.
3. `SharedWorldState`; the setters and `Attach…` calls go.
4. `WorldTickOrder`, then the rules of `TickAndAoi` one class per commit.
5. `PlayerAdmissionService`, `PlayerDepartureService`, `WorldLoader`, `WorldShutdown`.
6. One `ApplyGameData`; the skills.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. WorldTickOrderTests (written first), the text of the scripted run, ServerTickAllocationTests, AuthoritativeWorldMultiplayerTests for entry and exit, SaveAtomicityTests, ConfigHotReloadDomainsTests.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: server/Carbon.Handlers/**, server/Carbon.Host/Networking/**, server/Carbon.Host/Startup.cs, contracts/**, and every rule inside a feature class.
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

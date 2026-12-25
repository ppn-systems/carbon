# 159 — The scripted run plays every feature of the world before the world is taken apart

> **Type:** test
> **Scope:** `tests`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `tests/server/Carbon.Host.Tests/WorldMessageStreamTests*.cs`
> - `tests/server/Carbon.Host.Tests/ScriptedRun/**`
> - `tests/server/Carbon.Host.Tests/WorldProbe.cs`
> - `tests/server/Carbon.Host.Tests/Carbon.Host.Tests.csproj`
> - `tests/desktop/Carbon.Desktop.Tests/Carbon.Desktop.Tests.csproj`
> - `tests/shared/TestWorld.cs`

## Context

`AuthoritativeWorld` (4,781 lines, 46 narrow interfaces on one class, a constructor of 484 lines) is taken apart in prompts 164, 165 and 168. The only pin that sees a wrong order, a lost message or a changed number across the whole world is the scripted run of `WorldMessageStreamTests`, which writes every message of a played day to a text. Today the run never opens a furnace, a shop, an auction, a vault, a letter, a trade, a bounty board, a codex, a mount, a boat, a portal or a cave, and it never loses a connection, reloads a table, fails a save or shuts down. A refactor of those parts would be blind.

The plan was made by reading the source of master `b80c4452` and of the open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- Only tests change, and no golden text is stored, because every feature branch changes messages. WorldMessageStreamTests keeps comparing two runs of one build. A refactor compares the file that CARBON_TRANSCRIPT_OUT writes before and after its commits. This prompt makes that text cover the whole world, since prompts 164, 165, 168 and 170 have no better pin.
- Add what the run does not reach today (checked: none of its five files names these features): furnace, village trader, auction house, guild vault, mail, player trade (done, offer changed, no space), bounty board, codex, mount, boat, portal and cave, respec, a lost connection that lingers and comes back, a hot reload of every table, a save whose store fails, and a shutdown with requests still waiting.
- Each new scene is a class in tests/server/Carbon.Host.Tests/ScriptedRun/: MarketScene, HomeScene, JourneyScene and LifecycleScene. It takes the transcript, the clock and the economy, and adds the marks that prove it reached its goal to the list the test demands. The nested partial class Run does not grow, and its existing scenes stay as they are.
- Vault, auction, mail, party and achievements send through other sinks than the world. A new class ServiceTranscriptSink (same folder) implements those five interfaces and writes through TranscriptSink.Note. TranscriptSink.cs itself is not edited, because 123 and 135 edit it.
- The text starts with what creation order decides: for every kind of world the registered simulation systems in run order, and for the hub the network id and archetype of every NPC.
- TestWorld (tests/shared, namespace Carbon.Testing, linked by the Host and Desktop test projects) builds a world from AuthoritativeWorldDependencies with the defaults that tests need. WorldProbe (Carbon.Host.Tests) is the only place that reads a private field of the world by name. The scripted run uses both; the other tests move to them in prompt 164.
- Nothing waits for real time: the clock of the test drives everything. The pull request gives the run time before and after, and shows that the text changes when two steps of the tick are swapped on purpose.

## Tasks

1. Read `WorldMessageStreamTests*.cs` and note the run time of the test on this machine.
2. `TestWorld` and `WorldProbe`, then the scripted run on top of them, with the same text as before.
3. The four scenes and `ServiceTranscriptSink`, one commit each, each with its marks.
4. The header of the text: systems in run order for every kind of world, NPCs of the hub.
5. Show that the text catches a change: swap two steps of the tick, move one message, change one price; give the first differing line of each in the pull request, then undo it.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- The run itself: two equal texts and every mark reached. The architecture suite stays green.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: Every production file. TranscriptSink.cs, AuthoritativeWorldMultiplayerTests.cs, tests/Directory.Build.props and the fixtures of other tests, which open branches hold. PlayerTrade*, Achievement* and LuckyWheel* tests belong to prompt 161, ConfigHotReloadDomainsTests to prompt 160.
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

# 171 — One sink class for each outbound interface

> **Type:** refactor
> **Scope:** `server`, `tests`
> **Depends on:** 165 (merged)
> **ADR:** none
> **Declared paths:**
> - `server/Carbon.Host/Networking/**`
> - `server/Carbon.Host/Program.cs`
> - `server/Carbon.Host/Composition/HostCommandComposition.cs`
> - `server/Carbon.Host/Composition/HostModdingComposition.cs`
> - `server/Carbon.Abstractions/World/Sinks/**`
> - `server/Carbon.Application/World/Replication/OutboundTickBuffer.cs`
> - `server/Carbon.Application/World/AuthoritativeWorldDependencies.cs`
> - `server/Carbon.Application/World/Hosting/WorldComposition.cs`
> - `tests/server/Carbon.Host.Tests/*Sink*.cs`
> - `tests/server/Carbon.Host.Tests/PacketResetCoverageTests.cs`
> - `tests/server/Carbon.Host.Tests/PacketPoolTests.cs`
> - `tests/shared/TestWorld.cs`

## Context

`WorldOutboundSink` implements 17 interfaces in 24 partial files over one set of buffers. Every service that sends one packet depends on the record of all of them, five copies write the item columns, and every test double implements the wide interface again.

The plan was made by reading the source of master `b80c4452` and of the open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- First a test that sends every server packet through the sink and compares its bytes with a stored text. It is the pin of this prompt, because the scripted run ends at the interface of the sink.
- StreamSender (server/Carbon.Host/Networking) takes what WorldOutboundSink.cs shares today: find the transport of a connection, collect targets, send to one, send to many, the buffers.
- Each outbound interface gets one sealed class in server/Carbon.Host/Networking/Sinks with the name of the interface, for example ChestOutboundSink. The 24 files of WorldOutboundSink go.
- The record WorldSinks replaces IWorldOutboundSink (17 interfaces): one property per sink, made in Program.cs. A service takes the one sink it calls and never the record.
- ItemColumns (Networking/Columns) is the one writer of item columns and replaces five copies.
- OutboundTickBuffer.Dispatch takes WorldSinks and keeps the order of its 41 kinds.
- Dead code goes: AttachHub with `_hub` (only RealOutboundSinkTests and PacketPoolTests call it; the hub comes from SessionTransportRegistry) and the short overloads of SendCombatHit and SendSkillCastBroadcast, which only forward.
- One TestSinks replaces the separate test implementations of the wide interface (transcript, null, status, recording, lock probe) as far as they do the same. PacketResetCoverageTests reads the folder Sinks.
- Last commit, once prompt 168 is merged, because it edits the same feature classes: IPlayerStateSink is split. Fishing, quest, treasure, defence, rift, tower, season, shrine and lightning get an interface each; stats, slots, oxygen, stamina, death and the durability alert stay in it.
- Every packet is still leased from PacketFactory (ADR-043). Nothing new is allocated, and packets and their order stay identical.
- The last commit waits for prompt 168. When everything else is ready, deliver it as the pull request and make the split a second one from `refactor/171-outbound-sink-classes-2`.

## Tasks

1. The byte test over every server packet, green on the old code.
2. `StreamSender`, then one sink class per interface, one commit each.
3. `WorldSinks`, `ItemColumns`, `OutboundTickBuffer`.
4. Dead code and the test doubles.
5. The split of `IPlayerStateSink`, after prompt 168 is merged.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. The byte test (written first), RealOutboundSinkTests, PacketPoolTests, PacketResetCoverageTests, EntityDeltaDatagramTests, ServerTickAllocationTests, the text of the scripted run.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: server/Carbon.Handlers/**, HostStartupBindings.cs, Startup.cs and the feature classes (prompt 168), except for the last commit. WorldComposition.cs is the one file both prompts may touch: change only the lines that pass a sink. contracts/** does not change.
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

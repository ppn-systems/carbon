# 166 — A client feature is one class, one interface and one entry in a list

> **Type:** refactor
> **Scope:** `desktop`, `tests`
> **Depends on:** 161, 118, 123, 131, 133, 135, 137, 148, 151, 153, 157, 158, 173, 232 (merged)
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Networking/**`
> - `desktop/Carbon.Desktop.Abstractions/Session/**`
> - `desktop/Carbon.Desktop.Abstractions/World/**`
> - `desktop/Carbon.Desktop.Hud/**`
> - `desktop/Carbon.Desktop/**`
> - `desktop/Carbon.Desktop.Rendering/**`
> - `desktop/Carbon.Desktop.Audio/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tests/architecture/Carbon.Architecture.Tests/MultiplayerSessionPartsTests.cs`

## Context

The client session is an object of about 1,300 lines in three files with about 70 TCP and 7 UDP subscriptions in one list, two methods that clear a hand-kept set of features, and two wide interfaces with about 30 default bodies that hide what nobody implements. A new feature touches five files and is easily forgotten in one of them: that is how codex, bounty and water state survived a reconnect.

The plan was made by reading an older master (`b80c4452`); since then 177, 216, 217, 223, 232 and 241 to 253 changed session classes, and `MutationRequests` came; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- Tests first, because nothing pins this today: one table that says, for every session class, what is cleared when the connection is lost, the world is left, the zone changes and a new config arrives; and one list of the subscriptions per packet kind in their order.
- SessionFeature (internal abstract, desktop/Carbon.Desktop.Networking/Session) has the members Subscribe, SubscribeDatagrams, OnConnectionLost, OnWorldLeft, OnZoneLeft and OnConfigApplied, all empty by default. Every feature session derives from it and carries its own lines.
- SessionFeatures is the one ordered list of them. It replaces about 70 TCP and 7 UDP subscription lines, DropServerViews and ResetZoneFeatures. The order stays: config and mod assets first, chat before achievements (both hear SystemNotice), and the calls that run under `_world.Gate` today still do.
- The closed generic call On<T> stays in the code of each feature: Native AOT needs it and OpcodeWiringTests reads it. There is no list of types and no reflection.
- PacketOutbox (Session/) knows the ready connection and has the one SendAsync<TPacket>. It replaces nine identical private copies (auction, chest, trader, chat, player trade, mail, furnace, guild vault, social) and the closures `() => this.IsReady ? _connection.Tcp : null`. A feature that also checks IsReady today keeps that check. ItemSlotColumns becomes the one reader of item columns.
- Second pull request by the same developer: every feature gets one interface in desktop/Carbon.Desktop.Abstractions/World/<Area>, which its session class implements itself, as trading, mail, auction and storage do today: IFishingSession, ITreasureSession, IFarmingSession, ISeasonSession, IRiftSession, ITowerSession, IWorldBossSession, IDefenceSession, ILightningSession, IPetSession, IForgeSession, ILuckyWheelSession, IQuestSession, IDeathSession, ICodexSession and ITravelSession. The views IWorldQuestView, IWorldPetView, IWorldCodexView, IWorldBountyView and IWorldAchievementView merge into them.
- IWorldSession has one get-only property per interface, and IGameplayController and IWorldReadModel lose those members. The about 30 default bodies in the two interfaces (`=> false`, `=> default`) go, because they hide that nobody implements a member. HUD and scene callers change in the same pull request.
- MultiplayerSession.Packets.cs and MultiplayerSession.Features.cs go, and MultiplayerSessionPartsTests shrinks with them. Connection, sign-in, config and the forwards for movement, inventory, growth and building stay, because 125 files read these through IWorldReadModel. The guard counts the members of both interfaces and only lets them shrink.
- A feature session never takes MultiplayerSession; a guard says so. Forwards that only tests call (OnRiftStatus, OnTowerStatus and others) go, and the tests call the session class.
- SessionTransport, WorldEntrySession, ZoneWorldSession, MovementSession and InventorySession have one job each and stay. Sessions that are never cleared today are listed in the pull request as faults and not changed here.
- Two pull requests in a row from two branches; this branch carries the first. Each is reviewed once and leaves the gate green.
- Prompt 173 has already added the missing resets for codex, bounty and water and a table test for them: extend that table, do not write a second one.

## Tasks

1. The two tables of the first decision, green on the old code; faults they show are listed, not changed.
2. `SessionFeature`, `SessionFeatures`, `PacketOutbox`; one commit per group of features.
3. Pull request 1 ends here.
4. Pull request 2 from `refactor/166-client-session-features-2`, made from master after the first is merged: one interface per feature, the views merge into them, the default bodies go, callers change.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. MultiplayerSessionPartsTests, OpcodeWiringTests, LoginFlowTests, KickedReconnectTests, MultiplayerSessionTests and the live two-client tests of branch 133. Write first: the reset table and the subscription order.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: Outside the networking and abstractions projects only the calls change. The menu scenes belong to prompt 204, which runs beside this one. Packets, send order, texts and pixels do not change.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named under Decisions as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round (prompts 159 to 172). Faults you find on the way: fix them only when this change needs it, else list them in the pull request.

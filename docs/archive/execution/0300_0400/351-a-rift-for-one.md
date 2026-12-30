# 351 — A rift for one

> **Type:** feat
> **Scope:** engine, server, desktop, contracts (one enum value), resources, tools
> **Depends on:** nothing. At work beside you: 338 (weather, desktop rendering) and 342 part 2 (blows, deaths and rewards in the server's combat). Merge master when you begin and before the gate.
> **ADR:** ADR-189, "A rift for one" (you write it, first commit; amends ADR-106 D1, D2, D4 and D7)
> **Parts:** one pull request, branch `feat/351-a-rift-for-one`
> **Declared paths:**
> - `engine/Carbon.Items/Rift/**`, `engine/Carbon.Maps/Rift/**`
> - `server/Carbon.Application/World/Rift/**`, `server/Carbon.Application/World/Hosting/Composition/Rift*.cs`, `server/Carbon.Abstractions/World/**` (rift only), `server/Carbon.Handlers/{Rift,Items}/Rift*.cs`
> - `contracts/Carbon.Contracts.Items/Rift*.cs`, `contracts/Carbon.Contracts.Items/S2C/RiftStatus.cs` (comments, retiring a value)
> - `desktop/Carbon.Desktop.Hud/Rift/**`, `desktop/Carbon.Desktop.Hud/Windows/RiftWindow.cs`, `desktop/Carbon.Desktop.Hud/Elements/RiftRunElement.cs`, `desktop/Carbon.Desktop.Abstractions/World/Rift*`, `desktop/Carbon.Desktop.Networking/Commerce/RiftSession.cs`, `desktop/Carbon.Desktop/Gameplay/Rifts/**`
> - `resources/config/rift.json`, `resources/localization/{en,vi}.ini`
> - `tools/balance-sim/**`, `tools/screenshots/**`, `docs/balance/**`
> - `tests/**`
> - `docs/adr/ADR-189-*.md`, `docs/adr/README.md`, one dated line in ADR-106, `docs/gameplay/{rifts,quests}.md`, `docs/screenshots/351-a-rift-for-one/**`

## Context

The owner stood alone before the Rift Keeper, chose tier 1 and pressed "Mở vết nứt". The answer was "Chỉ đội trưởng mới mở được vết nứt." They said: one person should be able to go too.

What the code does today:

- `RiftOpening.OpenAsync` needs a led party (`TryGetLedParty`) and at least `RiftRules.MinMembers` = 2 in Skyhaven. The same constant is read in `RiftOffer.Judge`, `RiftSetOut`, `RiftAdmission.BeginRift` and in the simulator's `RiftRewardModel`.
- An offer and a run are known by a `long partyId`. `RiftAttendance.ConnectionOf`, `RiftVerdicts`, `RiftReplies.FindLocked` and `RiftDepartures` ask the party roster about it, and a run ends when its party is gone.
- The one who opens agrees by opening. With a party that is harmless: the rules show while the others answer. Alone the run would begin before the two rules were seen, against ADR-106 D5.
- `RiftRules.HealthFor(1)` is 1, `HealthFor(2)` is 1.6. One person therefore needs 1.25 times as long as each of two. The simulator holds two members at 95 % of the 900 s clock (critical `rift-clock`), and some tiers lie near that line, so one person would not make it.
- There are eight zones. That was enough for parties, not when everybody may go alone.
- The window shows two lines, a stepper and a large empty middle. That one may not open a rift is learnt only by pressing.

## Decisions

- **D1 — Who may open.** Someone in no party opens a rift for themselves. The leader of a party opens for those of the party who are in Skyhaven, as now; when nobody else of the party is there, it is a rift for one. A member who does not lead still may not open; the reason says that they can leave the party to go alone.
- **D2 — See the rules first.** In a rift for one, opening does not agree. The window shows the tier, both rules and two buttons, "Vào vết nứt" / "Enter the rift" and "Để sau" / "Not now". Nothing starts by itself: when the 30 seconds run out the offer is over. A refused pair is held for ten minutes, as now.
- **D3 — A party stays a party.** Where two or more were asked, at least two must agree, as now; the leader is never sent in alone because the others declined.
- **D4 — Whose rift it is.** An offer and a run belong to a *group*: a party, or one character. Make this one small value type in the domain and let it replace the bare `partyId` in the rift's classes. No made-up party numbers, no negative ids, no `partyId == 0` checks spread about. A rift for one does not end because of anything that happens to a party: who joins one during the run stays in their own run, and nobody can be added to it. If someone joins a party while their own offer still waits, that offer is over.
- **D5 — As hard for one as for each of two.** The health of the monsters for one person is lower than 1, so that one person needs about as long as each of two do; start at 0.8 (1.6 ÷ 2) and set it by the simulator. The clock, the penalty of a death, the rooms, the two rules and the number of monsters stay. If the simulator shows that the blows of a whole room are too much for one (tier 1 must be done within the clock with its deaths), give one person a single factor on the damage of monsters too, and say so in the ADR. Two to four members keep today's numbers exactly.
- **D6 — The simulator holds it.** `RiftRewardModel` measures every tier for one and for two members, with the same limits for both, and the balance report shows both. `rift-clock` names how many members it was measured for.
- **D7 — The same reward.** One person gets what each member of a party gets: gold, shards, first clear, best tier, achievements and quest progress, within the same five rewards a day. A party stays the better way: it is quicker and forgives a death.
- **D8 — Room for all.** 32 zones instead of 8. An empty zone costs nothing in a tick, a save or a start; show it with a measurement. The search for a member runs over runs under way, not over all zones, if it is on a path of every tick.
- **D9 — Leaving and coming back.** As in a party: sixty seconds to come back while the clock goes on; after that, or when they leave, the run is over and its zone is free at once.
- **D10 — The window says it before one presses.** Use the empty middle of the first page:
  - who goes: the hero alone, or the leader and the members in Skyhaven, each with a sign (pixel glyphs of the house, no letters as icons), and "Đi một mình" / "Going alone" when it is one;
  - what is won at the chosen tier: the shards as an item cell, and what the first clear adds when the tier is above the best;
  - what waits: three rooms, a boss, 15 minutes, as signs with numbers.
  - A member who does not lead sees the button off and the reason above it at once. The client reads this from the party it already knows; the server still decides.
  - Gold per tier and the monsters of a band are server-only data and are not shown.
  - The confirmation for one has no list of members: the two rules get the room.
- **D11 — Words.** `rift.how`, `rift_keeper.kind`, `found.rift`, both `together_rift_*` quest texts and `error.not_leader` in both languages say that one to four can go. `RiftError.NotEnoughMembers` has no use left: retire it by the rules of `carbon-packets`, with its text.

## Tasks

1. ADR-189, its line in the index and the dated line in ADR-106.
2. The group type and the rules in `engine/`, with tests that run without a server.
3. Opening, agreeing, setting out and beginning for one. Then the 32 zones.
4. The simulator, the numbers and the balance report.
5. The window and the words.
6. Captures: `rift_alone` (first page), `rift_alone_offer`, `rift_alone_room`, and the first page for a member who does not lead. Look at them at full size beside the other windows and improve them.
7. `docs/gameplay/rifts.md`: title, opening, tiers, rules for one; `docs/gameplay/quests.md` where it speaks of rifts.

## Constraints

- The server decides everything; the tick and the frame allocate nothing in steady state.
- ADR-111: constructors of at most seven parameters, rules in `engine/`, one class one duty.
- No compatibility with older versions.
- `Recordings/rift-offers.txt` may change only where D1 to D4 say so; name each changed line's reason in the pull request.

## Definition of done

Tests that fail without the change:

- Someone in no party opens, sees both rules, enters, clears four rooms and is paid once; best tier, shards and quest move.
- The run for one does not start before they agree; when time runs out it is over and the pair is held.
- A leader whose companions are elsewhere goes alone; a leader with a companion in Skyhaven who declines does not.
- A member who does not lead is refused.
- Joining a party during a run for one changes nothing; joining one while the offer waits ends it. A party that breaks up still ends its own run.
- Disconnect and return within 60 s; not returning frees the zone.
- 32 runs at once, the 33rd is told that all are in use.
- Monster health for one, and today's values for two, three and four.
- The simulator reports a clock too short for one.
- The window: what it shows for one, for a leader with companions and for a member; the button off; keyboard focus; no allocation in a steady frame; both languages fit.

## Verification

- `dotnet test tests/Carbon.Architecture.Tests.slnx -c Release`, the suites of engine, server, desktop and the balance simulator.
- The balance report regenerated, with no critical finding.
- `tools/ci/verify.sh --merge-master` once at the end.

## Out of scope

- The Challenge Tower, new rules, bosses or tiers, matchmaking, a choice to go alone while companions stand beside one.

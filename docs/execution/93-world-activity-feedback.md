# 93 — Make farming, bounties, rifts, building rights and the way out of Skyhaven clear

> **Type:** feat
> **Scope:** `desktop/hud`, `desktop`
> **Depends on:** none; 86 edits the explored map, and 88 and 90 other windows in parallel
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/{Bounties,Tower,Rift,Bosses,Quests}/**`, `desktop/Carbon.Desktop.Hud/Elements/{RiftRunElement,TowerRunElement}.cs`, `desktop/Carbon.Desktop.Hud/Targeting/InteractionPromptWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Minimap/**` (only markers, not `ExploredMapArchive`)
> - `desktop/Carbon.Desktop.Hud/Settings/**` and `desktop/Carbon.Desktop/Scenes/WorldModalInputRouter.cs` (only the entry that leaves a run)
> - `desktop/Carbon.Desktop/Gameplay/{Bounties,Rifts,Interaction,Input}/**`, `desktop/Carbon.Desktop/Input/**`
> - `desktop/Carbon.Desktop.Networking/{World,Bounties,Player}/**`, `desktop/Carbon.Desktop.Abstractions/**`
> - `server/Carbon.Application/World/Bounties/**` (only the push at the day change)
> - `resources/localization/*.ini`, `docs/farming.md`, `docs/building.md`, `docs/quests.md`, `docs/world-boss.md`
> - `tests/**`, `tools/screenshots/**`, `docs/screenshots/**`

## Context

An audit walked through every existing feature as a player, and a second reader tried to refute each finding. These were left standing. Paths and members are from `master` at `6a1dc9de`. Read ADR-050, ADR-077, ADR-103 and ADR-107 first.

## Findings

- Verified: a new player starts in Skyhaven, where the first quest cannot be done, and nothing says that the balloon south of the plaza leads out. The map has no mark for it.
- Verified: a growing plot tells nothing, not even that it stopped growing for lack of water.
- Verified: tending up to 64 plots takes one key press per plot and action.
- Verified: `BuildingSession.TryUpdateBuildPermission` works end to end and nothing calls it, so nobody can let a friend build, open chests or farm.
- Verified: the bounty Accept button becomes Abandon in place, and one more click spends a daily turn. A finished bounty is lost at the change of the game day, every 10 minutes, without a word, and the tracker keeps showing it.
- Verified: one click on Leave ends a rift or tower run.
- Verified: whether the world boss reward is earned shows only by colour.

## Tasks

1. Mark the balloon on the minimap and the world map in both worlds, and let the first quest texts say where it is and which key boards it. Goals and rewards stay.
2. An aimed or nearest plot shows the time to harvest, the water left, or that it has stopped and why, in minutes.
3. Holding the key repeats the same action on the next plot in reach, never clearing, within the rate limit, and stops at a refusal.
4. `/trust <name>` and `/untrust <name>` in chat, with an answer for each status. Add them to the command help.
5. Abandon asks once. The board and the tracker show the time left in the game day and that unclaimed rewards are lost with it; at the change the server pushes the fresh board. The daily rule stays (ADR-077 D4).
6. Leaving a run asks once, and the Esc menu offers it for the keyboard.
7. The boss panel says whether the reward is earned.

## Constraints

- The server decides; the client checks first only to explain. Balance numbers, prices, odds and rewards stay as they are.
- Every text in `vi.ini` and `en.ini`, short, stating a fact. New controls look like their siblings, work with mouse and keyboard, and take part in `CollectFocus`.
- No per-frame allocation: no capturing lambda and no string built each frame.
- Look up a feature's ADR before changing how it works. A finding that turns out wrong is reported and not "fixed".
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Tests cover each task, and the PR says which were seen failing without the change.
- [ ] The PR shows real client captures in Vietnamese of what changed on screen, at 1280x720.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Who may open a player's door.
- New packets.

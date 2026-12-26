# 131 — The map shows the quest, the lost gold and a friend's ping

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** none
> **ADR:** ADR-122
> **Declared paths:**
> - `desktop/**`
> - `engine/Carbon.Maps/**`
> - `engine/Carbon.Progression/Quests/**`
> - `resources/config/quests.json`
> - `contracts/**`
> - `server/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

The player is told what to do but not where.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

Three parts. ADR-122 covers the two wire changes (it amends ADR-031 D12 and ADR-038 D7).

Part 1, death.
- PlayerDeath gets GoldDropped (long) and LootLifetimeSeconds (ushort). The server snapshot already carries GoldDropped; the lifetime is economy.json deathPenalty (300 s, protected for the owner 120 s).
- Death screen: 'You dropped N gold. It disappears in 5:00', counting down. Say nothing for 0 gold or a duel.
- After respawn, track the death marker automatically with the countdown in the navigation banner. Clear it on arrival within 3 tiles or on expiry. A pin the player already tracks comes back afterwards.
- Another world than the one of the death: name the world, no arrow.

Part 2, quest markers, client only.
- spawning.json is server-only and must stay so. Add an optional 'guide' list of biome names to Kill and Boss quests in quests.json, written by hand; a test on the server side checks that the monster really spawns or has its lair in one of them.
- For Reach and guided goals, search the public terrain generator for the nearest tile of a listed biome: off the frame, spiral of 16-tile steps, at most 2000 tiles, cancelled when the quest or world changes, result cached per quest. Search again only after the player moved 200 tiles or stands in the area with the goal unfinished.
- into_dark marks the nearest cave entrance (positions are derivable). Boss goals mark the biome only; do not reveal lair tiles.
- Show it on minimap, world map and as an edge arrow, with a distance. Label it as an area, not a point. In Skyhaven, for an Overworld goal, mark the portal.

Part 3, party pings.
- C2S ping with tile and kind (go, danger, loot). The server checks same party and same world and at most 3 per 5 s, then relays it to members.
- Shown for 15 s with the sender's name, one per sender, on the minimap, world map and as an edge arrow, with an existing UI sound. Blocked players are not shown.
- Input: middle click on either map and Alt+click in the world.

Stays out: sharing saved pins, guild pings.

- Prompt 129 adds quests at the same time: mark goals by their kind, so that new quests need only their guide list.

## Tasks

1. Build every part of the decisions, in their order.
2. Update the documents that describe the changed behaviour, and both languages for each new text.
3. Write ADR-122 before the code it covers and mark it Accepted (the owner delegated the decision).

## Constraints

- No path, field or fallback stays for older versions, saves or configs.
- Server-only data (drop rates, spawn tables, the gameplay secret) never reaches a client.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.

## Definition of done

- [ ] Each rule and limit in the decisions has a test that fails when it is broken; what no test can show (look, sound) is described with captures or figures.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- What the decisions leave out, and the monster spawner of prompt 110.

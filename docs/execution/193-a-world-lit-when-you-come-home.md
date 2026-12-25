# 193 — A world lit when you come home: the client shows, offers and predicts what is

> **Type:** fix
> **Scope:** `desktop`, `engine`, `server`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/Structures/VisibleStructureEffectIndex.cs`
> - `desktop/Carbon.Desktop.Rendering/World/SkyCloudRenderer.cs`
> - `desktop/Carbon.Desktop/Gameplay/Interaction/**`
> - `desktop/Carbon.Desktop/Gameplay/Audio/WorldSoundProbe.cs`
> - `desktop/Carbon.Desktop.Abstractions/World/**`
> - `desktop/Carbon.Desktop.Networking/Replication/RemoteEntitySession.cs`
> - `desktop/Carbon.Desktop.Networking/Player/**`
> - `engine/Carbon.Maps/Building/**`
> - `engine/Carbon.Maps/Streaming/ChunkStreamer.cs`
> - `engine/Carbon.Maps/Streaming/ChunkWorld2D.cs`
> - `engine/Carbon.Items/**`
> - `engine/Carbon.Progression/**`
> - `resources/config/progression.json`
> - `server/Carbon.Application/World/Shrines/**`
> - `tests/**`
> - `docs/audio.md`

## Context

Readers of the last round found places where the client shows, offers or predicts something that is not so. All were found by reading master `251f5e3d`; nobody has played them. Check each statement, write the failing test first, and drop a statement that proves wrong, saying why in the pull request.

1. **Torches are dark when you come home.** `VisibleStructureEffectIndex` keeps the places of campfires, furnaces, torches, waystones, balloons and cave mouths, and builds them anew only when `Buildings.Revision` changes. It reads `ActiveChunks`, and loading or dropping a chunk does not change that revision. Go more than seven chunks away from a base, let any structure change (a door is enough), walk back: no flame, no light and no smoke until the next structure changes.
2. **The rock teeth under the sky island dance.** `SkyCloudRenderer.DrawFloatingIslandUnderside` divides a run of edge tiles from the first column it can see. One step sideways moves the first column, and with it the shape of every tooth (58 % of the one-tile steps in a stand-alone copy of the loop).
3. **The key hint promises what the server refuses.** The client offers the bounty board, the waystone, the airship, the cave mouth and the mailbox within 175 pixels (`StationReach.NpcPx`), and the shrine too. The server allows 144 pixels at the first four, three tiles at the mailbox and `placementReachTiles` (128 pixels) at the shrine, each with a number of its own. Stand five tiles away: the hint is there, the press does nothing or answers with an error.
4. **Most drinks sound like a meal.** `WorldSoundProbe.IsDrink` looks for the letters potion, water, tea, juice or milk in the item's code. Of the 13 consumables tagged `potion` three match; tonics, elixirs, scrolls, maps and the war horn play "eat". `ActionSession.IsDrink` is a second rule for the same question.
5. **The mana bar jumps.** The server adds 1.5 % of the maximum mana to the regeneration in `PlayerState.RegenerateMana`; the client predicts, and the character window shows, the 6 per second without it. The bar runs behind and jumps with every correction. No document names the 1.5 %.
6. **People strike at every pulse of a poison.** `RemoteEntitySession` starts a swing of the attacker for every `CombatHit`. A pulse of a status effect names its caster, and the victim itself when there is none: somebody who drowns swings the sword once a second, and somebody who poisoned a wolf strikes the air while walking away. An archer draws the bow a second time when the arrow lands, because the cast already started the swing.
7. **A shrine asks the clock of the PC.** Whether it is used is judged with `DateTimeOffset.UtcNow` in the renderer and in `ShrineInteraction`. A PC that runs a day ahead shows a ready shrine the server refuses.
8. **A potion after a scroll is played and does nothing.** After a skill scroll, a treat or a treasure map the server ignores the next consumable for 0.75 to 1.5 seconds. The client learns of it only with the next stats, so a potion used at once plays its drink, starts its wait on the client and heals nothing.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **The index follows what it reads** (1): the structures and the set of active chunks. The streamer counts a revision when that set changes; the index compares both. No scan in a frame where neither changed.
- **A tooth has its place in the world** (2): where one begins and ends depends on the column and the row only, never on what is in view. The look stays; look at two captures one tile apart.
- **One reach per thing, in the engine** (3), read by the server's check, the client's hint and the window that closes when one walks away. It stands beside `StationReach`, names the structure or the prop and answers with the distance and how it is measured. The numbers are those of the server today; the tests hold the table. Each of the server's private numbers goes.
- **One rule for what is drunk** (4), beside the item rules of the engine: a consumable tagged `potion`, and no letters of a code. Sound and prediction ask it. Scrolls, maps and treats have a sound of their own only if `audio.json` already holds one that fits; otherwise they play none.
- **Regeneration is one number** (5): `manaRegenMaxManaFraction` stands in `progression.json` beside `healthRegenMaxHealthFraction`, with the value the server uses today, and is part of `DerivedCharacterStats.ManaRegenPerSecond`. Server, prediction and window read that one; the default `6f` of the client's method goes. Run the balance tool before and after and say whether a report changed.
- **A swing starts once, for a strike** (6). A hit that comes from a status effect starts none and turns nobody; a hit whose cast was announced starts none either. The numbers and the flash of the hit stay.
- **The server says when the day turns** (7): on the first tick of a new UTC day it sends the empty list to everybody whose list is of another day. The client asks no clock; a shrine is used when it is in the list.
- **The same wait on both sides** (8): the engine says how long the next consumable waits after each kind of use; server and client read it, and the client starts it when it sends.

## Tasks

1. One commit per point, the test first.
2. Captures: a base at night after coming home (staged with the streamer, in one test or scenario), the south rim of the sky island twice, one tile apart. At most four JPEG of 200 KB under `docs/screenshots/a-world-lit-when-you-come-home/`.
3. `docs/audio.md` says what is heard for a drink, a meal, a scroll and a map.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). A rule stands in one place; no forwarding member, no fallback for an older version.
- No allocation per frame or per tick; add the probe where a loop is new.
- Zero warnings and no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (the server's callers of a reach, `PlayerState.cs`, `WorldSceneRenderer.cs`, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- Open branches: prompts 146 and 173 edit `RemoteEntitySession.cs`, 146 `WorldSceneRenderer.cs`, 157 `ActionSession.cs` and `PlayerState.cs`, 183 `WorldSoundProbe.cs`, 191 `WorldBountyCoordinator.cs`. Keep your edits there to the lines you need; you merge master at the end.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Eight points: each has a test that failed before its fix, or a line that says why the statement was wrong. The pull request holds the table.
- [ ] `grep -rn "NpcPx\|4\.5f" server desktop --include=*.cs` shows no reach of a thing that stands in the table of the engine.
- [ ] `grep -rn "UtcNow" desktop --include=*.cs | grep -i shrine` finds nothing.
- [ ] The pull request lists what differs from this prompt and what was not run (nobody listened to the sounds).
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Roofs, doors and the furnace loop (prompt 183), Reduce Motion and rain (prompt 184).
- What a chunk brings to the client about props (prompt 181).
- Any new number of balance.

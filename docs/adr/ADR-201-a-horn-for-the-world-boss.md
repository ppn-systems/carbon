# ADR-201: A horn for the world boss

- **Date**: 2026-12-28
- **Status**: Accepted (by delegation of the owner, prompt 373)
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`
- **Amends**: [ADR-102](ADR-102-scheduled-world-boss.md) D1, D3

## Context

A scheduled boss appears at fixed hours of real time. Someone who plays a singleplayer world an hour at a time has to happen to be there, and the quest that waits for a boss holds every quest after it. The boss's health is set for a crowd.

## Decision

- **D1, a horn.** `titan_horn` is made at the forge (`recipes.json`) from materials of the middle stages. The gold fee and the materials together are worth at least about a boss share's materials and, at the stage of the quest, the whole share, so calling is no source of gold.
- **D2, singleplayer only.** An entry of a config document with `"singleplayerOnly": true` is left out of what a public server reads and serves. The item and its recipe carry it, so a server and its clients do not have them. The removal is a rewrite of the merged documents (`GameConfigStore.Load`), after mod overlays and again at each reload; what the shipped file marks stays out whatever a mod says of it. The world refuses the horn as well when it is not a singleplayer one.
- **D3, blowing it.** It is used as any consumable, so no packet is new. It works in the overworld, away from villages. The spot is looked for as for a scheduled turn; when it is found the boss is announced `world_boss.json:calledAnnounceSeconds` ahead. The horn is taken only when the boss appears, so a world closed or paused in between loses neither; with no horn or no blower then, or a locked bag, no boss comes and a notice says why. The horn stays when no spot is found, when a boss is announced or there, and within `world_boss.json:callHoldBackSeconds` of a scheduled one. New notices 112 to 118 say what happened.
- **D4, one kind of boss.** A turn is numbered by the second its boss appears, scheduled or called, so numbers only rise and no two turns share a claim. The species is drawn with the secret key and is never the one shown last. A scheduled turn that a called boss stands in the way of appears after it, with at least the warning of a called boss.
- **D5, alone.** In a singleplayer world `world_boss.json:aloneHealthMultiplier` takes the place of `world_boss.json:healthMultiplier`. The health added for each further fighter stays. By the combat model of the balance simulation, a hero of level 40 to 69 alone needs five to eight minutes of blows for a boss so sized, well inside the fight's time (`world_boss.json:durationSeconds`).
- **D6, the quest.** Where the item tables hold the horn, the boss quest and its goal name it.

## Alternatives considered

- **An altar in the world.** Rejected: a journey to it is the same wait in another form, and new world content.
- **A shorter period in singleplayer.** Rejected: it still asks the player to be there at the moment.
- **Hiding the recipe in the client.** Rejected: every list would need the same rule; a server that does not have the entry needs none.

## Consequences

- A singleplayer world can have a boss whenever the player pays for one; the timetable stays.
- A new document mark exists that any list entry can carry.
- A mod cannot give a public server a shipped marked entry back, by its id or its code.

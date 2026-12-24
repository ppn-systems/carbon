# 135 — Choose a waystone, refill the crypt, pray at shrines

> **Type:** feat
> **Scope:** `server`
> **Depends on:** none
> **ADR:** ADR-126
> **Declared paths:**
> - `server/Carbon.Application/World/**`
> - `contracts/**`
> - `server/**`
> - `desktop/**`
> - `engine/Carbon.Maps/**`
> - `resources/config/**`
> - `resources/art/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

A waystone sends the player to the next one in turn, and crypts and shrines are used once or never.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

Three parts under ADR-126 (it amends ADR-077).

Part 1, crypt refill.
- Confirmed: the chest is seeded only when CavePortalMaterializer first places it.
- When a crypt_warden dies, reseed the chest it guards if the chest is empty and at least 2 h (config) passed since the last fill. Save the UTC time of the last fill with the chest.
- Refuse deposits into a CryptChest, so junk cannot block a refill. A chest with items left is not touched.
- Loot and map roll use the gameplay entropy key with the fill time in it, so two fills differ.
- Hook the death only; do not change lairs or respawn times (feat/110 works there). One notice to players within 30 tiles.

Part 2, waystones.
- Using a waystone sends a list request. The server answers with the owned waystones of all worlds (at most 32), the home bed and Skyhaven: id, name, kind, world, tile, biome.
- The window sorts by world, then distance, shows distance and bearing, and works with keyboard. The client picks an id; the server checks again reach to the waystone used, ownership, that the target still stands, and every rule the cycle checks today (combat, bouts, treasure).
- Names: up to 24 characters, checked by the rules and filter that character or pet names use, stored with the structure, only the owner may rename.
- Delete WaystoneNext and the cycle code; no fallback. WaystoneHome stays for the recall scroll.

Part 3, shrines.
- The prop AncientShrine exists and does nothing. Pressing interact within reach prays for 2 s, interrupted by movement or damage.
- One blessing for 10 minutes by biome group: forest = harvest yield +15%, plains and savanna = move speed x1.06, cold and mountain = stamina regeneration x1.3, swamp and dark = night vision. One blessing at a time.
- Each character may use one shrine once per UTC day and at most 3 shrines a day. Store only the day and the tile list of that day in the character row.
- The server finds the prop from its own terrain. Reuse a refusal code when it was already used today, and let the shrine dim on the client for that player.
- An achievement for distinct shrines is left out because it would need an ever-growing list.

Stays out: new site generation, monsters, public waystones of other players.

## Tasks

1. Build every part of the decisions, in their order.
2. Update the documents that describe the changed behaviour, and both languages for each new text.
3. Write ADR-126 before the code it covers and mark it Accepted (the owner delegated the decision).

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

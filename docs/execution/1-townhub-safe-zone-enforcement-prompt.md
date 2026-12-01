# Prompt #1 — Enforce Skyhaven (TownHub) safe-zone rules: no combat, no building, no harvesting

## Findings & Evidence
- ADR-050 D1 (`docs/adr/ADR-050-multi-world-zones-skyhaven-and-portals.md`) declares `TownHub = 0` as **safe / no-combat / no-build**.
- Verified: the only TownHub-specific gameplay gates in `server/Carbon.Application/World/AuthoritativeWorld.cs` are creature spawning (`:200-205`, `SafeZoneRadius = 1_000_000f`), hub NPC spawning (`:272`), and spawn-position validation (`:683`, `:699`).
- Verified: `AuthoritativeWorld.EnqueueAttackInput` (`AuthoritativeWorld.cs:863`) accepts attack input in any `WorldKind` — no TownHub check.
- Verified: `TryPlaceStructure` (`AuthoritativeWorld.WorldPropsAndBuilding.cs:233`) and `TryPlaceStructureBatch` (`:271`) never inspect `this.WorldKind`.
- Verified: `TryHarvestProp` (`AuthoritativeWorld.WorldPropsAndBuilding.cs:89`) never inspects `this.WorldKind`, so players can break Skyhaven citadel props.
- Suspected: other mutation paths (`UsePlaceable` in `AuthoritativeWorld.CombatAndSkills.cs:281`, skill casts) also lack the gate — executor must grep and confirm.

> Scope: `server/Carbon.Application/World/`, `tests/server/`

=== PROMPT START ===

# ROLE
Server Gameplay Engineer (Carbon authoritative world).

# GOAL
Make the server reject combat, structure placement, and prop harvesting in any world whose `WorldKind == WorldKind.TownHub`, exactly as ADR-050 D1 promises. Overworld behaviour must not change.

# TASKS
1. Add one private predicate on `AuthoritativeWorld` (e.g. `bool IsSafeZoneWorld => this.WorldKind == WorldKind.TownHub;`). No new config, no new wire fields.
2. `EnqueueAttackInput` (`AuthoritativeWorld.cs:863`): when safe zone, return `OpStatus.Forbidden` and do NOT set `HasPendingAttack`.
3. `TryPlaceStructure` and `TryPlaceStructureBatch` (`AuthoritativeWorld.WorldPropsAndBuilding.cs:233,271`): when safe zone, return `new WorldMutationOutcome(OpStatus.Forbidden, 0)` before any mutation.
4. `TryHarvestProp` (`AuthoritativeWorld.WorldPropsAndBuilding.cs:89`): when safe zone, return `Forbidden` before touching the prop.
5. Grep `server/Carbon.Application/World/` for other player-initiated world mutations (`UsePlaceable`, skill casts that damage). Gate any that damage entities or mutate tiles the same way; list each one you gated or deliberately skipped in the PR body.
6. Add xUnit tests in `tests/server/Carbon.Host.Tests/` (follow existing `WorldDirectoryTransferTests.cs` setup for building a TownHub world) named:
   - `EnqueueAttackInput_InTownHub_ReturnsForbidden`
   - `TryPlaceStructure_InTownHub_ReturnsForbidden`
   - `TryPlaceStructureBatch_InTownHub_ReturnsForbidden`
   - `TryHarvestProp_InTownHub_ReturnsForbidden`
   - `EnqueueAttackInput_InOverworld_ReturnsOk` (regression guard)

# CONSTRAINTS
- Do NOT modify files outside `server/Carbon.Application/World/` and `tests/server/`.
- No wire protocol change, no `WireProtocol.Version` bump, no new packets, no ADR needed (this implements ADR-050 as written).
- Zero allocations added on the tick path — a field/enum compare only.
- Follow `csharp-style`, `testing-style`, `review-gates` skills. Zero warnings.
- Do not ask questions; if blocked, open a GitHub issue describing the blocker and continue with what is possible.

# DEFINITION OF DONE (DOD)
- [ ] All 5 named tests exist and pass.
- [ ] In a TownHub world, after `EnqueueAttackInput`, the player's `HasPendingAttack` is still `false`.
- [ ] `grep -n "WorldKind.TownHub" server/Carbon.Application/World/AuthoritativeWorld.WorldPropsAndBuilding.cs` (or the predicate name) returns ≥ 1 hit.
- [ ] `dotnet build tests/Carbon.Server.Tests.slnx -c Release` succeeds with 0 warnings, 0 errors.
- [ ] `dotnet test tests/Carbon.Server.Tests.slnx -c Release` passes with no new failures.
- [ ] Commit message prefixed `[exec/1]`, conventional-commit style; draft PR opened against `master`.

=== PROMPT END ===

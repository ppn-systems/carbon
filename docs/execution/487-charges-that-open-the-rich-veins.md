# 487 — Charges that open the rich veins

> **Type:** fix
> **Scope:** server/world
> **Depends on:** none. Prompts 460 to 492 run beside this one; put new tests in new files where you can.
> **Declared paths:**
> - `server/Carbon.Application/World/Blasts/BlastRocks.cs`
> - `tests/server/Carbon.Host.Tests/ChargeWorldTests.cs`
> - `tests/server/Carbon.Host.Tests/BlastRocks*Tests.cs`
> - `docs/execution/487-charges-that-open-the-rich-veins.md`

## Context

A charge set beside a slagheart vein burns for nothing. ADR-228 D6 lets a charge break every ore of its tier.

## Findings

- Verified: `BlastRocks.IsStone` is a fixed list without `PearlClam`, `GeodeBoulder`, `ResonantVein` and `SlagheartVein`.
- Verified: all four are `Mineral` with durability and tier 820/1, 1800/3, 1800/3 and 2300/4; the charges do 900/1, 1900/3 and 2400/4.
- Decided while it ran: three are added and `GeodeBoulder` waits. An iron charge at geodes would pay above the income limit; the owner decides.
- Found in review: `BlastRocks.Find` did not ask `HiddenChambers.Hides`, so a charge broke what stands behind a cracked wall (ADR-228 D11).
- Verified: the charge row of the balance simulation walks the surface's veins only and cannot see this change.

## Tasks

1. Add `PearlClam`, `ResonantVein` and `SlagheartVein`. `GeodeBoulder` waits for the owner.
2. A guard: every `Mineral` kind of harvest tier 1 or more is in the list or a named exception, so the next vein is not forgotten.
3. Tests: each of the four breaks with its fitting charge and its yield lies there; with a weaker charge it stands.
4. A charge leaves what stands behind a standing cracked wall, with tests. The wall itself still breaks with iron and ember.

## Constraints

- `GlowcapBed` stays out (a plant), `StarfallVein` stays out (D6). No number changes.
- State for each kind in the PR what its yield sells for against what the charge costs, beside the best charge row of today. If one pays better, say so first in your report: the owner decides.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The table of yield and cost is in the PR.
- [ ] Each new test fails when its change is taken out.
- [ ] `CI OK` is green.

## Verification

```bash
dotnet test tests/server/Carbon.Host.Tests -c Release --filter "FullyQualifiedName~ChargeWorld"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- `tools/balance-sim/**`, prices, yields.

# 49 — Make the weather change by itself and matter

> **Type:** feat
> **Scope:** `server/world`, `desktop`
> **Depends on:** ADR-091 (carbon#339) and 38 (carbon#334), both merged
> **Declared paths:**
> - `contracts/Carbon.Contracts.Maps/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/config/**`, `resources/localization/*.ini`
> - `docs/weather.md`, `docs/fishing.md`, `docs/README.md`
> - `tests/**`

## Context

ADR-091 decides the feature; read it first. Opcode `0x1136` is `LightningWarning`.

## Findings

- Verified: `WorldEnvironmentState` holds the weather, `SetWeather` is called only by the admin path, and `WorldEnvironmentSync` already carries weather and rain intensity. The client draws rain and thunder (`Atmosphere`).
- Verified: `WorldEnvironmentState.DeterministicUnitFloat` rolls the blood moon from the world seed. Do not copy it for the weather: ADR-091 D2 wants the secret key.
- Verified: `status_effects.json` marks `burning` with `extinguishedByWater`. `FishingTableTests` holds the gold limit of fishing.
- Suspected: roof and room data is computed for the client view or on demand. The outdoor check needs a cheap answer on the tick.

## Tasks

1. The weather changes and acts as ADR-091 D1 to D6 describe. An admin's `/weather` wins until the period ends.
2. The client shows the lightning warning ring and the strike, with an existing thunder or impact sound.
3. Tests that prove: the shares of D1 over many periods; no storm straight after a storm; the same period gives the same weather after a restart; the schedule does not follow from the world seed; each rain effect applies outdoors and not under a roof, in a village, in Skyhaven or in a cavern as the ADR says; a strike warns 1.5 s ahead, misses who leaves the ring, stops at 1 HP, damages no structure and pays nothing; the fishing gold limit holds in rain; ticks in a storm do not allocate in steady state.

## Constraints

- ADR-091 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: sending a strike's position to players who cannot see it, or the next weather to anyone.
- Wrong result to avoid: walking every player's room or roof on every tick.
- Other prompts run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, item and locale files) to the lines that hook it in, and merge `master` before the gate.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 3 pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows real client captures of a warning ring and of a strike.
- [ ] `docs/weather.md` describes the feature and is linked from `docs/README.md`.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Snow, weather by region, and crops reacting to rain.

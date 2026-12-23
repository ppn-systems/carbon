# 62 — Add farming

> **Type:** feat
> **Scope:** `maps`, `items`, `server/world`, `desktop`
> **Depends on:** none
> **Declared paths:**
> - `contracts/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/**`
> - `docs/farming.md`, `docs/README.md`, `docs/survival-needs.md`, `docs/economy.md`
> - `tools/balance-sim/**`, `docs/balance/**`
> - `tools/screenshots/**`, `docs/screenshots/**`
> - `tests/**`

## Context

ADR-103 decides the feature; read it first. Reserved: opcodes `0x110D`, `0x1138`; `StructureKind` 49; items 406 to 425; recipes 207 to 214; `SystemNoticeKind` 88 and 89; `WorldCommandKind` 104 to 107; migration `0040_farm_plots`.

## Findings

- Verified: structures are built, permitted, demolished and saved through the construction services and `ChunkDelta`; `wheat` (126) exists in items, recipes and traders.
- Verified: the weather period and its pick are a function of UTC and the secret key (ADR-091), so past rain can be computed.
- Verified: saplings (ADR-040) show growth stages drawn on the client.
- Suspected: `WorldEnvironmentState` can be overridden by `/weather`; decide what a plot sees then and document it.

## Tasks

1. Farming works as ADR-103 D1 to D9 describe, with stage drawings for all six crops.
2. New foods and one potion use the crops; the provisioner sells seeds.
3. Tests that prove: growth across offline time, dry time, rain, roof and restart, checked against a fixed clock; the limit of 64 plots also with concurrent builds; permissions for owner, guild and stranger; harvest exactly once under repeated requests and a full bag; a demolished plot leaves no record and no crop is duplicated by a failed save; both SQL stores; plots reach a player who arrives later; gold of 64 plots under 40 % of hunting; no trader arbitrage; no per-tick cost for idle plots.

## Constraints

- ADR-103 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: a plot that is simulated every tick, or crops that vanish when chunk and plot records are saved apart.
- Take only the numbers reserved above. If one is taken or retired on `master`, open a blocker issue.
- Other prompts (60 to 69) run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, NPC, item, structure and locale files, schema migrators) to the lines that hook it in, and merge `master` before the gate.
- The world tick allocates nothing in steady state, and packets are leased (ADR-043).
- Every player text exists in Vietnamese and English. New windows use the night glass style and work with keyboard and mouse.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of the last task pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows real client captures, in Vietnamese, of: a field with crops at several stages in sun and in rain, the plot prompt.
- [ ] `docs/farming.md` describes the feature and is linked from `docs/README.md`.
- [ ] The balance report has 0 critical violations and no new warning.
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

- Animals, sprinklers, fertiliser, crop quality.

# 451 — What looks like a stump can be dug up

> **Type:** fix
> **Scope:** `resources/art`
> **Depends on:** none. Runs beside every open prompt.
> **Declared paths:**
> - `resources/art/props/**`
> - `app/Carbon.App.VectorArt/**`
> - `tests/desktop/**`
> - `tools/screenshots/**`
> - `docs/art/look.md`
> - `docs/screenshots/451-no-false-stumps/**`

## Context

The owner felled a dead tree in the swamp and could not chop what was left of it.

## Findings

- Verified: a tree (`MapProp.IsTree`) leaves `TreeGrowthStage.Stump`, a prop that stands, blocks and can be dug up (ADR-040 D1). `MapPropKind.DeadTree` is no such tree: struck down it is destroyed at once and comes back whole after `regrowSeconds`.
- Verified: what is left of a destroyed prop is only a picture, `remnantShapes`, drawn by `VectorPropRenderer.DrawDestroyedRemnant`. That of `dead_tree.cvg.json` is a sawn stump with bark and rings, in the way the stumps of the real trees are drawn. So it looks like a thing to strike, and nothing is there.
- Suspected: other remnants mislead in the same way. `cactus.cvg.json` is the first to look at.

## Tasks

1. The dead tree leaves a few flat chips and splinters on the ground and no stump.
2. Look at the remnant of every prop that is not a tree, as a picture at the resting zoom. Where one reads as a thing that still stands, make it flat litter as well. Leave the others as they are, and say in the PR what you saw for each.
3. A test over the whole catalogue: the remnant of a prop that is not a tree stays flat on the ground, by a measure of its height that the stumps of all real trees exceed.

## Constraints

- The rules stay: the dead tree becomes no growing tree, and its durability, yield and time do not change.
- The stumps of real trees do not change.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The test of task 3 fails with the old `dead_tree.cvg.json` and passes now.
- [ ] Pictures of the felled dead tree before and after, beside the stump of a willow, are in `docs/screenshots/451-no-false-stumps/` and in the PR.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

Run one `dotnet` command at a time.

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Growth, harvest and drops of any prop.
- The fall of a tree and the marks of a blow.

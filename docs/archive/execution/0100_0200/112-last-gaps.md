# 112 — Last gaps after the merges of 95 to 111

> **Type:** fix
> **Scope:** `server/world`, `server/persistence`, `client/world`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `server/Carbon.Application/World/**`
> - `desktop/Carbon.Desktop.Networking/**`, `desktop/Carbon.Desktop/Scenes/**`, `desktop/Carbon.Desktop.Rendering/World/**`
> - `tests/**`
> - `.claude/skills/testing-style/SKILL.md`

## Context

A last check of the merged master, by reading only, found two places where merged changes miss each other. Three more were left open in the PRs.

- Verified: `BaseDefenceService.ReturnOwedHornsLocked` puts an owed war horn in the bag and clears its mark in the chunk without `MarkExchanged`; `TryStartDefenceLocked` sets the mark while the bag pays, also without it. A crash between two saves doubles or loses the horn.
- Verified: after a structure push the client asks for the chunk again (`RequestChangedStructureChunks`), and the import puts the chunk in `DirtyChunks`, so nine terrain meshes are baked again where prompt 107 had reduced it to the meshes the tile touches.
- Suspected: the single-record save of a zone change (`SaveSingleCharacterAsync`) can land after a later flush that holds a newer state, and a save still running in the world a character left can land after a newer one of the new world.
- Suspected: when a player picks up the drop of a prop another player felled, their bag is not marked as an exchange with the chunk.
- Suspected: `WorldBountyCoordinator` disposes a hydrate lock another caller may still wait on.

## Tasks

1. Mark both horn moves as exchanges.
2. After an answer to `RequestChangedStructureChunks` bake only the meshes that a changed tile can affect, also when the answer holds a change at a chunk border that no push told of.
3. Prove each suspicion with a test that fails, or say in the PR with path and line why it cannot happen. Fix the proven ones: an older state of a character never replaces a newer one in the store.
4. The skill `testing-style` says that PostgreSQL has no live test; the store tests run on it when `CARBON_TEST_POSTGRES` is set. Correct the sentence.

## Constraints

- Bake exactly what is needed: the picture after push and answer equals a full rebuild.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] A test stops the store after each write around the return of a horn and finds exactly one after reload; a second does so for a blown horn.
- [ ] A test counts the baked meshes across push, request and answer.
- [ ] Every suspicion is answered with a test or a proof.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New save architecture, and the monster spawner of prompt 110.

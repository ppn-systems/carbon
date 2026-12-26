# 83 — Second dead-code pass and duplicate rules outside the server

> **Type:** refactor
> **Scope:** `desktop`, `graphics`, `engine`, `contracts`
> **Depends on:** 75, 76, 78; 79, 80 and 82 run in parallel in `server/`
> **Declared paths:**
> - `desktop/**`, `graphics/**`, `engine/**`
> - `contracts/**` (unused helpers and comments only)
> - `resources/localization/*.ini`, `resources/art/**`
> - `tools/audit/**`
> - `docs/**` where a document names something removed or moved
> - `tests/desktop/**`, `tests/graphics/**`, `tests/engine/**`, `tests/contracts/**`, `tests/architecture/**`

## Context

Prompt 75 removed what nothing references and left the rest to a second pass (ppn-systems/carbon#381). Prompts 76 and 78 have now split the client session, the HUD and the scenes. This prompt finishes the client, engine, graphics and contracts; the server follows once its own split is merged.

## Findings

- Verified: `tools/audit/DeadCode` still lists hundreds of members that only tests use and some that nothing does.
- Verified: `IWorldCombatView.CanUpgradeSkill` always returns `false` in `MultiplayerSession`, and nothing calls it; `CharacterProgressionPolicy.CanUpgradeSkill` ignores its `playerLevel`. `LocomotionSession.MakeLocalPlayerSwimmer` is called only by a test. `ChunkDelta.RemoveDefenceMark` has no caller.
- Verified: `AccountRules.MaxUsername`, `MinCharacterName` and `IsUsernameChar` are not applied by any form, although the class exists to show a mistake before sending.
- Verified: `LevelUpBannerElement.DrawGeometry` draws the bounty tracker a second time, kept on purpose by prompt 78.
- Verified: in the Controls page of the settings window the "Done / Menu" buttons cover the `F12` screenshot row.
- Verified: `find_duplicate_rules.py bodies` lists identical bodies in two or more files, among them `CreateCachedTextArray`, `BagItem`, `IsNear`, `TryTakeReply`, `DrawCount`, `DrawStructureIcon`, `Clock`, `RequireRange`, the two lair `Mix` functions and the day wrap in `WorldClock` and `WorldProgression`. `walkup` lists five finders of the resources folder.

## Tasks

1. Go through every `DeadCode` candidate in these four layers and delete what no product code uses, with the tests that only test it. A member a test needs to look inside a class stays if it is small and `internal`; say how many stayed.
2. Give each duplicated rule one home: the lowest layer that may own it, in a type named after what it does. Two bodies that only look alike and may change apart stay; list them.
3. Apply the user name rules in the join form, with the messages in both languages, or delete them if the server's answer already tells the player the same. Say which.
4. Fix the double geometry of the bounty tracker and the covered `F12` row; show the row in a capture.
5. Run the tools again and explain what is left by group.

## Constraints

- Never reuse or delete an opcode, a packet or a persisted enum value.
- Apart from tasks 3 and 4 nothing the player sees or the server receives changes.
- Wrong result: a `Common`, `Shared` or `Helper` type that collects unrelated methods, or one shared method with a flag for each caller.
- Keep commits apart: deletions, duplicates by subject, the two fixes.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The PR has a table per layer: candidates before, removed, kept by reason, lines removed.
- [ ] The PR lists each duplicate with its new home, or why it stays.
- [ ] Tests that fail without the fix cover task 4's double drawing and task 3 if the rules are applied.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `server/**`, including `DuelService.MaxInvitesPerMinute` (the server pass, after prompts 79, 80 and 82).
- Renames for style only.

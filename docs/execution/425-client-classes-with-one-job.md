# 425 — Client classes with one job

> **Type:** refactor
> **Scope:** `desktop`
> **Depends on:** 422 (merged). Prompt 424 runs beside this one in `Carbon.Desktop.Hud`; whoever comes second merges `master`
> **Declared paths:**
> - `desktop/Carbon.Desktop/Menu/`, `desktop/Carbon.Desktop/Gameplay/`, `desktop/Carbon.Desktop/Scenes/`, `desktop/Carbon.Desktop/DesktopApplication.cs`
> - `desktop/Carbon.Desktop.VectorArt/Biomes/`, `desktop/Carbon.Desktop.VectorArt/Compilation/World/`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/Roofs/`, `desktop/Carbon.Desktop.Rendering/World/Actors/`
> - `desktop/Carbon.Desktop.Networking/Player/`, `desktop/Carbon.Desktop.Networking/Session/SessionHero.cs`
> - `tests/desktop/`, `tests/architecture/Carbon.Architecture.Tests/`
> - `desktop/`, `tools/`: only `using` lines, names and calls that a change forces
> - `docs/`: only a moved path in a document that names it
> - `docs/execution/425-client-classes-with-one-job.md`, `docs/archive/execution/0400_0500/`

## Context

`ConstructorSizeTests` holds the classes of `engine/` and `server/` at seven constructor parameters. `desktop/` and `graphics/` are not held, so a client class may gather jobs unseen.

## Findings

- Reported by a text scan of constructors in `desktop/` and `graphics/`; the guard's own measure decides. Over seven: `MenuFlow` 17, `CompiledBiomeArt` 12, `RoofRenderer` 9, `RemoteActorPresenter` 9, `HudButtonPresses` 8, `GrowthSession` 8. None in `graphics/`.
- Verified: `MenuFlow` is handed whole to the menu screens and what they use. Beside its 17 parts it carries six members that are set later (`Window`, `Capture`, `Overlay`, `Nearby`, `OpenLogFolder`, `GraphicsChip`), plays the menu music, ends sign-ins and resolves the quality in use.
- Verified: `CompiledBiomeArt` only carries values: who the biome is, its ground, three colours of the cliff, its details and its surface.
- Verified: `RemoteActorPresenter` is 413 lines and draws players, monsters, mounts, boats and what they hold. `HudButtonPresses` asks each part of the HUD in turn whether a click was its own; that order is behaviour.

## Tasks

1. Extend `ConstructorSizeTests` to `desktop/` and `graphics/`; what is over the limit joins the list in this commit only.
2. Split each listed client class by the jobs it holds, one class per commit, and remove its line in the same commit.
3. For `MenuFlow`, group what belongs to one question (for example the servers and their probe with the remembered accounts, the local worlds and their host, the window with sound and quality), and hand each screen and helper the groups it uses, not the whole flow, where that is at most seven parameters.

## Constraints

- What a player sees, hears and sends stays the same: no pixel, text, order of packets or of drawing, and no golden image written again.
- The plausible wrong result: a bag of parameters under a new name (`MenuServices`, `ActorDrawContext`) that callers reach through. A new type has a question it answers, or values that mean one thing together.
- Another: the order of clicks in `HudButtonPresses`, of layers in the two renderers, of the subscriptions in `GrowthSession` or of disposal in `MenuFlow` changes. Where no test holds such an order, write it first and see it pass on the old code.
- The members of `MenuFlow` that are set later keep the moment they are set at: a screen must not keep an earlier `null`.
- A frame allocates nothing new and gets no new interface call per drawn tile or actor.
- The six server classes on the list and `ItemRules` stay as they are.
- `WideSessionPortAllowlist.txt` gains no entry; a new file does not take `IWorldSession` or `IWorldReadModel`. The areas of a project stay without pairs (ADR-220).
- Every pushed commit builds `Carbon.slnx`.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The guard measures `desktop/` and `graphics/`, and fails on a new class with eight parameters there.
- [ ] Each client class is off the list, or the pull request gives the reason why it stays.
- [ ] The pull request names the jobs of each split class and where each went.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other files that take the whole session: they stay on their list for the next prompt.
- Faults you find on the way: list them in the pull request, do not repair them.

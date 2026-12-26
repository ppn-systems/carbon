# 173 — The client's windows and sessions say what is true

> **Type:** fix
> **Scope:** `desktop`, `engine`
> **Depends on:** 121, 123, 131, 135, 138 (approved; this branch starts from a merge of them)
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Networking/**`
> - `desktop/Carbon.Desktop/Gameplay/Input/WindowReach.cs`
> - `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`
> - `desktop/Carbon.Desktop/Scenes/ServerJoinScene.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/TradeWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/ForgeWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Trade/**`
> - `desktop/Carbon.Desktop.Hud/Crafting/ForgeOutcomeStyle.cs`
> - `desktop/Carbon.Desktop.Hud/Social/SocialConfirmDialog.cs`
> - `desktop/Carbon.Desktop.Hud/Social/Tabs/**`
> - `desktop/Carbon.Desktop.Hud/Character/AttributeUpgradePopupWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Build/BuildPaletteWidget.cs`
> - `engine/Carbon.Items/Catalog/ItemRules.cs`
> - `server/Carbon.Application/World/Construction/BuildingService.cs`
> - `tests/**`
> - `docs/**`

## Context

An audit read the client's sessions and windows and found faults a player meets: a creative player without a hammer is told that the tool is missing, a treasure cannot be dug in a singleplayer world, the last hero's codex and bounties show after the character is changed, the rift window opens by itself on entering a world again, a wrong password loses the stored sign-in, the keyboard focus walks over buttons that are not there, and a perishable in the bag or an open trade window allocates on every frame.

All of it was found by reading, nothing was run. Reproduce each point with a test that fails first. What does not reproduce is not changed; list it in the pull request with the reason.

This branch starts from a merge of master with the approved branches 115, 118, 119, 121, 123, 129, 131, 135, 138, 142, 145, 151 and 152. They reach master as squash merges while you work. When you merge `origin/master`, your version is right wherever it already holds their change; `git diff <your head before the merge>` afterwards shows only what is new on master.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **Who may build without a tool** is one rule in the engine: `ItemRules` answers whether a player may place a structure of a kind and tool tier, from the slots, the selected slot and whether the player is creative (creative: yes; the kit in the hand is its own tool; else a build tool of the tier). `BuildingService`, `BuildingSession` (single and batch) and the palette ask it; their copies go. Today the batch call does not know the kit in the hand, and neither call knows creative mode.
- **Perishables** cost nothing per frame. `InventorySession` counts the seconds since it last published, and the two methods that hand slots out take them off a perishable stack (never below the smallest value they use today). `PublishLocked` folds the seconds into the container first, so that a server update of one slot does not lose them. The container is no longer written per frame.
- **Treasure in singleplayer**: a click on Dig and on Give up works in every world, and the question before giving up is asked there too. ADR-088 names no limit.
- **Season**: every read, change and write of the season happens under one lock. An exchange answer changes only the message of the season that asked; when the season was replaced or reset meanwhile, the answer is dropped.
- **Clock of the world**: an environment packet never sets the interpolation clock back while the same world runs, the same rule as for entity deltas and under the same lock. Entering another world starts from that world's time.
- **Rift window**: it opens by itself only for an offer or a result that arrives while the world is shown. `WindowReach` starts from the prompt number the session has at that moment.
- **Timers**: the action timers and `Forge.TickLocked` run under the world lock their name promises.
- **Another hero**: codex, bounty and water sessions have a `Reset` and stand in the same list as the others that are dropped when a world is left. One test names every session that holds values of a character and proves that each is empty after a character change; a new session that is missing there fails the test.
- **Focus follows the screen**: `ForgeWindow` and `TradeWindow` offer the keyboard exactly the controls that are drawn and enabled, from the same rectangles the click uses: the enchantment lines and the action button on the Enchant tab, "no scroll" on the Enhance tab, Repair and Enhance only for a trader that shows them.
- **Nothing is allocated per frame in an open window**: the trade window, the five social tabs and the attribute question keep their texts and pass no lambda that captures. `WindowAllocationTests` draws each of these windows with real content and measures 0 bytes after the first frames.
- **Texts belong to an instance**: the static text caches of the trade window, `ForgeOutcomeStyle` and the social question become fields of the widget that draws them, and `ClientStaticStateTests` refuses a static `CachedText` or `CachedLabel` anywhere in the client.
- **Signing in**: the stored sign-in of a server is deleted and revoked only after the password sign-in has succeeded. After a refused "Continue as X" the card shows the name and the mode (sign in or register) that belong together, by a new probe when the name changes.

Prompt 161 works in `ForgeAnvilModalWidget`, `EnchantingPanel` and `LuckyWheel/**`; prompt 172 will rewrite the menu lists, the mods page and `ServerSelectScene`; prompt 169 will make E and a click choose alike. Leave their faults to them.

## Tasks

1. The failing tests, one per decision, in the order above; each with its fix as one commit.
2. Read every other caller of the types you changed for the same fault.
3. Update the documents that describe the changed behaviour (`docs/building.md`, `docs/treasure*.md` or their neighbours), if they say otherwise.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule that server and client both need stands once, in the engine. No new wide interface and no partial file.
- No old name, path or behaviour is kept beside the new one.
- Packets, server answers and pixels stay the same, apart from what a decision names.
- Zero warnings, no new package, nothing allocated on a hot path.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision has a test that failed before the fix, or a line in the pull request why the fault does not exist.
- [ ] `WindowAllocationTests`, `ClientStaticStateTests` and the new table of sessions cover the windows and sessions named here.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The split of sessions and windows into features (prompts 166, 167 and 169), the look of any window (prompts 138 to 158 and the window parts after them).

# 92 — Make potions, scrolls and skill training say what happens

> **Type:** fix
> **Scope:** `desktop/networking`, `desktop/hud`
> **Depends on:** none; 88 edits other methods of the same session files and 89 other windows in parallel
> **Declared paths:**
> - `desktop/Carbon.Desktop.Networking/Player/**` (only consumables, skills, training and riding)
> - `desktop/Carbon.Desktop.Hud/{Character,Vitals,Elements}/**`, `desktop/Carbon.Desktop.Hud/Windows/SkillMasterWindow.cs`
> - `desktop/Carbon.Desktop/Gameplay/Input/**`, `desktop/Carbon.Desktop.Abstractions/**`
> - `server/Carbon.Application/World/Actions/PlayerActionService.cs` and one shared constant in `engine/` or `contracts/` (only the potion cooldown)
> - `resources/localization/*.ini`, `docs/progression.md`, `docs/survival-needs.md`
> - `tests/**`, `tools/screenshots/**`, `docs/screenshots/**`

## Context

An audit walked through every existing feature as a player, and a second reader tried to refute each finding. These were left standing. Paths and members are from `master` at `6a1dc9de`. Read ADR-015, ADR-030, ADR-042 and ADR-080 first.

## Findings

- Verified: `ActionSession.TryTriggerPrimaryAction` refuses a scroll of a skill already learned, though the server and the skill tooltip offer the next rank for it. The feature cannot be reached.
- Verified: a scroll whose requirement is not met does nothing, and the race refusal reads "Lv. 1".
- Verified: potions and food are refused without a word, and the client's check for "vitals full" tests hunger for every item.
- Verified: the server ignores a second potion within 1.5 seconds while the client plays the drink again.
- Verified: training of 30 minutes to 7 days ends without a notice.
- Verified: the Skill Master window stays open when the player walks away, then fails silently, and hides the diamonds it spends.
- Verified: cancelling a training takes one click and loses all the potential spent.
- Verified: skill keys do nothing while riding or aboard a boat, without a word.

## Tasks

1. A scroll raises a learned skill as ADR-080 says. Correct the item texts that call it single use. Prove it end to end against the server's rule.
2. Before sending, the client names the first unmet requirement in the server's order.
3. Food says "too full" or "still eating"; a potion is refused only when it would change nothing. The threshold comes from the synced config.
4. The potion cooldown is one shared constant, shown on the hotbar, and a click during it neither plays nor sends.
5. A finished training is announced once, also at the next login, and a cancelled one is not.
6. The Skill Master window closes out of reach, shows the diamonds, greys what cannot be paid and shows refusals.
7. Cancelling, and finishing with diamonds, ask once and name what is lost or spent.
8. A fresh key press while riding says that skills cannot be used.

## Constraints

- The server decides; the client checks first only to explain. Balance numbers, prices, odds and rewards stay as they are.
- Every text in `vi.ini` and `en.ini`, short, stating a fact. New controls look like their siblings, work with mouse and keyboard, and take part in `CollectFocus`.
- No per-frame allocation: no capturing lambda and no string built each frame.
- Look up a feature's ADR before changing how it works. A finding that turns out wrong is reported and not "fixed".
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Tests cover each task, and the PR says which were seen failing without the change.
- [ ] The PR shows real client captures in Vietnamese of what changed on screen, at 1280x720.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Costs, durations and skill numbers.

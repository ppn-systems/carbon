# 94 — Make the menus, language choice and sign-in clear

> **Type:** fix
> **Scope:** `desktop`
> **Depends on:** 86 for `ExploredMapArchive`; 87 edits other scenes and 93 the Esc menu in parallel
> **Declared paths:**
> - `desktop/Carbon.Desktop/Scenes/{BootSplashScene,LanguageScene,StartScene,ServerSelectScene,ServerJoinScene,ServerJoinView,SingleplayerWorldScene,MenuSettingsScene,WorldModalInputRouter}.cs`, `desktop/Carbon.Desktop/Menu/MenuFlow.cs`, `desktop/Carbon.Desktop.Ui/Menu/Forms/ServerJoinFocus.cs`
> - `desktop/Carbon.Desktop.Hud/Settings/**`, `desktop/Carbon.Desktop.Hud/WorldExplorationTracker.cs`, `desktop/Carbon.Desktop.Hud/Minimap/ExploredMapArchive.cs` (only the file name)
> - `desktop/Carbon.Desktop.Networking/{Identity,Servers}/**`, `desktop/Carbon.Desktop.Abstractions/**`
> - `docs/adr/ADR-116-explored-map-per-server.md`, `docs/art/menu-ui.md`, `docs/README.md`
> - `resources/localization/*.ini`
> - `tests/desktop/**`, `tools/screenshots/**`, `docs/screenshots/**`

## Context

An audit walked through every existing feature as a player, and a second reader tried to refute each finding. These were left standing. Paths and members are from `master` at `6a1dc9de`. Read ADR-023, ADR-037, ADR-074, ADR-075 and ADR-116 first.

## Findings

- Verified: the first start is in English and never asks; Vietnamese hides behind a globe without a label.
- Verified: `MenuFlow.SignOutAsync` has no caller, so a remembered login cannot be ended (ADR-037 D4).
- Verified: everybody starts with the name "adventurer" and can register it, or is asked for a stranger's password.
- Verified: after five wrong passwords the game says the account is banned.
- Verified: pins, death marks and the explored map are shared by all servers with the same world seed, which is the default.
- Verified: settings, server list and single player worlds have buttons the keyboard cannot reach, and deleting a server does not ask.

## Tasks

1. The language screen opens once, before the title, when no language was ever saved. Automatic login, captures and `CARBON_LANG` skip it.
2. A Sign out button in the Esc menu on a server. It forgets the login and returns to the title.
3. Joining with the default name says to choose a name first and puts the focus there.
4. The text for a locked sign-in says to wait a few minutes, or ask the server's admin.
5. ADR-116 D1 to D3 hold.
6. Every button of these scenes can be reached with Tab and used with Enter, Enter retries after an error, and deleting a server asks once.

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
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Wire changes in sign-in.

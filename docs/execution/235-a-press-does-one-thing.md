# 235 — A press does one thing

> **Type:** fix
> **Scope:** contracts, server, desktop
> **Depends on:** nothing that is not on master
> **ADR:** a note in ADR-031 and in ADR-122 (the price of a revival travels with the news of the death)
> **Declared paths:**
> - `contracts/Carbon.Contracts.Entities/S2C/PlayerDeath.cs`
> - `contracts/Carbon.Contracts.Entities/**` (only what the new field needs)
> - `server/Carbon.Application/World/Death/**`
> - `server/Carbon.Application/World/Replication/Messages/OutboundPlayerDeath.cs`
> - `server/Carbon.Abstractions/World/Snapshots/PlayerDeathSnapshot.cs`
> - `server/Carbon.Host/Networking/WorldOutboundSink.PlayerState.cs` (only the death)
> - `desktop/Carbon.Desktop/Gameplay/Input/WorldInteractionInput.cs`
> - `desktop/Carbon.Desktop/Gameplay/Input/DeathScreenInput.cs`
> - `desktop/Carbon.Desktop/Gameplay/Input/GameplayHotkeyRouter.cs`
> - `desktop/Carbon.Desktop/Gameplay/Input/PressOwner.cs` (new, name free)
> - `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`
> - `desktop/Carbon.Desktop.Abstractions/World/Construction/BuildPaletteState.cs`
> - `desktop/Carbon.Desktop.Abstractions/World/**` (only the view of a death)
> - `desktop/Carbon.Desktop.Networking/Player/DeathSession.cs`
> - `desktop/Carbon.Desktop.Networking/Session/MultiplayerSession*.cs` (only the change of world)
> - `desktop/Carbon.Desktop.Hud/Banners/DeathScreenWidget.cs`
> - `desktop/Carbon.Desktop.Hud/HudOverlayRenderer.cs` (only the visibility of menu and connection banner)
> - `resources/localization/en.ini`
> - `resources/localization/vi.ini`
> - `tests/contracts/**`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `docs/art/hud-ui.md`
> - `docs/adr/ADR-031*`, `docs/adr/ADR-122*`

## Context

Read in master at b49c71c9; check each statement before you act on it.

- **A click works twice.** Windows and HUD buttons take only the frame in which the mouse button goes down. On the next frame the window is closed and the button is still down, and the branch for a held attack in `WorldInteractionInput.Handle` strikes at the pointer. Closing a window, choosing a chat tab or pressing Accept ends in a swing or a shot, costs stamina and mana, makes a resting hero stand up and ends the protection after a revival.
- **The death screen answers what was meant for the fight.** It takes the first press of the first frame. At 1280x720 its two buttons lie just below the hero, where a fighter is clicking; "Revive here" spends the diamond without a question. A player who dies while typing sends the hero to the sanctuary with the Enter meant for the line.
- **A death screen that nobody can leave.** `/heal` on a dead player and every change of world by an operator make the hero alive on the server. The client keeps its death screen; each request to stand up is refused with `Forbidden`, because the hero lives, and nothing is shown. An answer that comes after the client's five seconds ends the same way.
- **A silent death.** The scene ends its frame early for the death screen and for the pause menu, before the only step of the sound. The death cry and the death music that `docs/audio.md` promises are never heard, and the fight music goes on.
- **F1 hides what must be seen.** With the HUD hidden, Esc opens a pause menu that is not drawn and blocks other keys, and a lost connection shows no banner.
- **Shift and M.** Running and pressing M hides the minimap for good instead of opening the map. `docs/art/hud-ui.md` says that Shift changes no binding.
- **The wrong tool stays in the hand.** Looking at the orders tab arms Demolish; a click on another tab shows walls while Demolish is still active. A drag begun before a window opened is finished later from its old start.
- **The price is a guess.** The server's `inPlaceReviveDiamonds` can be any number; the client always says one diamond and lights the button from one on.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, a press has one owner.** Whoever takes the press keeps it until the button is up: a held attack repeats only a press that struck in the world. The rule stands in one small class that knows presses and releases, not windows; mouse button and any key bound to the attack follow it. A press that began in the world and is still held when a window closes again goes on.
- **D2, the death screen listens after half a second.** Only a press that begins at least 0.5 s after the screen has come counts, for both buttons and for Enter; until then the buttons look asleep. `docs/art/hud-ui.md` changes with it.
- **D3, standing is no error.** The server answers a request to stand up from a hero who stands with `Ok`, moves nobody and takes nothing. The client ends the death on that answer, and on a change of world.
- **D4, the sound runs in every frame** in which the world is shown, under the death screen and the pause menu too.
- **D5, what must be seen is seen.** Opening the pause menu and a connection that is not online bring the hidden HUD back, as the death screen does.
- **D6, M opens the map** with or without Shift. The switch for the minimap stays on the settings page.
- **D7, a tab chooses, it does not arm.** Changing to a build tab puts an order tool away; the orders tab arms nothing until a tool is chosen. A drag ends without building when a window takes the input.
- **D8, the price travels with the news.** `PlayerDeath` carries the price of a revival; text, light of the button and the hint about missing diamonds use it. A free revival says so. Whatever `carbon-packets` asks for a changed packet is done with it.

## Tasks

1. Tests first, red on the old code, one for each point above. D1 as a table over whole frames: press on a window's cross, on a HUD button, on the world; held; a window opening and closing in between.
2. D1 to D8, each in its own commit. A scene test proves that the sound step sees the frame of a death.
3. Captures of the death screen, asleep and awake, at 1280x720 and 1920x1080 in both languages.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). No compatibility with older versions.
- The frame allocates nothing in steady state; the client sends intent and never decides who lives.
- 172, 175, 176, 177 and 178 are about to land and touch `WorldGameplayScene`, `DeathScreenWidget` and one line of `WorldInteractionInput`: keep your changes there small and take master's version of theirs at the last merge.
- Beside this prompt run 164 part 2 (`PlayerDeathService`), 226 and 230. Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, an allowlist, a fixture) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The tests of task 1 were red on the old code; the pull request shows their messages.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] A live test (`tests/desktop/Carbon.Desktop.Tests/Live/`): a hero dies, the operator heals them, the player presses the button and plays on.
- [ ] No window, HUD button or offer strikes in the world; list how you found them all.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/server/Carbon.Host.Tests/Carbon.Host.Tests.csproj -c Release --filter "FullyQualifiedName~Death|FullyQualifiedName~Respawn|FullyQualifiedName~Admin"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The look of the death screen beyond the sleeping buttons, a question before a diamond is spent, gamepads.
- Faults you find on the way: fix them only when this change needs it, else list them in the pull request.

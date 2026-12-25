# 250 — What is over is gone

> **Type:** fix
> **Scope:** desktop
> **Depends on:** none (235 lands about the same time)
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop/Gameplay/Duels/DuelInteraction.cs`
> - `desktop/Carbon.Desktop/Gameplay/PlayerTrade/PlayerTradeInteraction.cs`
> - `desktop/Carbon.Desktop.Abstractions/Chat/**`, `desktop/Carbon.Desktop.Hud/Chat/ChatPanelState.cs`
> - `desktop/Carbon.Desktop/Gameplay/Input/WorldInteractionInput.cs` (the creative pick only)
> - `desktop/Carbon.Desktop.Abstractions/World/Construction/BuildPaletteState.cs`
> - `desktop/Carbon.Desktop.Abstractions/Events/WorldVfxEvent.cs`
> - `desktop/Carbon.Desktop.Networking/Replication/RemoteEntitySession.cs`
> - `desktop/Carbon.Desktop.Rendering/Effects/**`
> - `desktop/Carbon.Desktop.Networking/Identity/SignInSession.cs`
> - `tests/desktop/**`

## Context

Four places where the client goes on showing something that has ended, or gives up on something that has not. All were checked on master `d07c5f99f`; read the chain again before you change it.

1. **An answered invitation stays open in the chat.** The server mirrors a duel or trade invitation as a chat line with Accept and Decline, alive for 20 s. Answered on the card, the line keeps its two buttons until the time is over. `PartyInteraction` and `GuildWarInteraction` call `Chat.CloseOffers(kind)`; `DuelInteraction` and `PlayerTradeInteraction` never do.
2. **A killed caster's warning stays.** An elite's windup lays two sheets on the ground (`RemoteEntitySession`, `SymbolWarningSmall` and `ChargeUpSmall`) that know nothing of their caster. When it dies the charge ring stays for up to 1.3 s. The warning sign has no length of its own and stays its 4 s even when the caster lives and struck long ago. The drawn attack zone does go with the monster.
3. **The palette shows Orders while a wall is in the hand.** In creative a middle click on a structure sets `IsOpen`, `ToolMode` and `SelectedStructure` one by one (`WorldInteractionInput.TryPickCreativeBlock`) and forgets the tab, the category and the drawing mode, which `BuildPaletteState.SelectStructure` sets.
4. **The client gives up before the server does.** `SignInSession` waits 5 s for sign-in, registration and the remembered sign-in, then tears the connection down and says "Server unreachable". The server works on such a request for up to 10 s and hashes passwords in a queue. On a busy server a registration therefore succeeds unseen, and the next try hears that the account exists.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, an answer closes the line.** When an invitation is no longer open, by an answer on the card, a refusal, its end or the other side taking it back, its chat line loses its buttons. With several trade invitations only the line of that sender closes; `ChatPanelState` gets the sender as an argument if it needs one, never a second list of offers.
- **D2, a warning belongs to its caster.** Such a sheet carries the caster's id and goes in the frame in which the caster is gone or dead. Both sheets end with the windup. A sheet without a caster behaves as today.
- **D3, one door into the palette.** The pick calls `SelectStructure`; nobody outside `BuildPaletteState` sets its fields one by one. Look for other such callers and send them through the same door.
- **D4, the client waits longer than the server works.** One constant in `SignInSession` for the three requests: 12 s. The waiting screen still shows that something runs, and Escape or Cancel, where it exists today, still answers at once.

## Tasks

1. Tests first, red on the old code: for D1 the invitation line, the state after the answer and one frame, once per kind, and two trade invitations of which one is answered; for D2 both sheets of a caster that leaves, one that dies and one that lives past the windup; for D3 the orders tab selected and a wall picked; for D4 a server that answers after 6 s signs in and registers (use the test clock, do not wait in real time if the code allows it).
2. The four fixes.
3. A list in the pull request of every other sheet or offer you found that outlives its reason, not fixed.

## Constraints

- Domain-driven design, SOLID, one responsibility per class (ADR-111). No partial file as a split. No compatibility with older versions.
- Nothing allocates per frame in steady state. No wire change, no change on the server.
- Beside this prompt run 176 (trade windows), 177, 178, 235 (`WorldInteractionInput`), 223 (`RemoteEntitySession`) and 179 (clock and waiting helpers of the tests): keep edits in shared files small.
- Stay strictly inside `Declared paths`. A small edit outside that a rename or a guard demands is named in the pull request; anything larger is a blocker issue.
- While you work, every pushed commit ends its subject with `[skip ci]`; only the last one has none.

## Definition of done

- Every fault above has a test that is red on the old code, listed in the pull request with its fix.
- The full gate is green after merging `origin/master`.

## Verification

```bash
dotnet test tests/desktop/Carbon.Desktop.Tests -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Which window a click or a key opens (prompt 169), what the props of a creative pick are (prompt 239).
- The look of the warning sheets and of the invitation card.

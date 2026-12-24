# 101 — Keep the client running and in step when a file, a sign-in or the connection fails

> **Type:** fix
> **Scope:** `client`
> **Depends on:** 86 to 94
> **Declared paths:**
> - `desktop/**`, `tests/desktop/**`
> - `engine/Carbon.Configuration/Modding/**`, `tests/engine/Carbon.Configuration.Tests/**`
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `docs/modding/README.md`, `docs/duels.md`, `docs/architecture.md` (only what a task makes untrue)

## Context

An audit read the menus, the join screen and the reconnect path; a second reader confirmed each finding, by reading only. Reproduce each in a test first. Nothing catches an exception around the window loop, so one thrown in a scene closes the game. Prompts 97, 98 and 102 edit `desktop/` at the same time: keep edits narrow outside the named types.

## Findings

1. Verified: `ModDiscovery.Discover` throws for a missing or disabled dependency, a broken `mod.json`, an archive without one, or two packs with one id. `ModAssetRoots.Discover` runs before the window opens and nothing catches it. The Mods page writes `mods.json` first, so the game then closes at every start. `docs/modding/README.md` promises a warning badge.
2. Verified: a server list, world folder or remembered sign-in that cannot be written closes the game (`FileUserServerStore.Save`, `FileLocalWorldStore`, both `FileRememberedAccountStore.Clear`).
3. Verified: Refresh on the Mods page drops unsaved choices without a word.
4. Verified: when a sign-in with the remembered token fails for another reason than a refused token, `ServerJoinScene` stays on "Connecting..." with an error line, no Retry and no Enter.
5. Verified: Back or Escape while the world is being entered leaves the character in the world on the open connection. It can be attacked, and joining again says the name is online.
6. Verified: `MultiplayerSession` keeps the death screen and the duel over a lost connection. The server brings the character back alive, refuses Respawn, and the death screen takes every key: the player has to kill the client.
7. Verified: after a reconnect `WorldEntrySession.RebuildWorldForRejoin` looks at the seed only. A player whom the server put into another world (out of a guild war, a tower or a rift) gets the old map, though `CharacterEnterWorld` names the new one.
8. Verified: `GuildWarSession` has no reset, so the last war notice is shown again to the next character that enters.
9. Verified: with the HUD hidden (F1), the party, war, duel, player trade and treasure buttons still take clicks. One of them gives up a duel, another leaves a war.

## Tasks

1. No file that cannot be read or written closes the game. The player is told in the screen they are in, and the list shows what is really there.
2. A pack that is broken, or that needs a missing or disabled one, is left out together with the packs that need it; the others load. The Mods page names the reason. The server still refuses to start.
3. Refresh keeps unsaved choices for the packs that are still there.
4. Every failure on the join screen offers Retry and Back.
5. Leaving the join screen ends a session that has signed in or is entering.
6. After a reconnect the client shows the world and the state the server says, and nothing of the lost session that the server does not send again. Check every session type that `MultiplayerSession` owns, and list them in the PR.
7. A new sign-in starts without notices of the last one.
8. A hidden HUD takes no click; the click goes to the world.

## Constraints

- No wire or server change.
- Do not add a general catch around the window loop: a fault nobody expected should still be seen.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Each task has a test that fails without its change; the PR lists them.
- [ ] A test starts the client's pack loading with each broken pack of finding 1 beside a sound one: the sound one loads.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Toasts, chat offers and refusal texts: prompt 97. Item cards and confirmations: prompt 98.
- Window and card layout: prompt 102.

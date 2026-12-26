# 194 — Settings that survive: one bad line costs one line, music goes on, the menu knows where it is

> **Type:** fix
> **Scope:** `desktop`, `engine`
> **Depends on:** 158 (on master)
> **ADR:** none
> **Declared paths:**
> - `engine/Carbon.Configuration/Ini/**`
> - `desktop/Carbon.Desktop.Abstractions/Configuration/**`
> - `desktop/Carbon.Desktop.Abstractions/Identity/**`
> - `desktop/Carbon.Desktop.Audio/**`
> - `desktop/Carbon.Desktop.Networking/Identity/**`
> - `desktop/Carbon.Desktop/Menu/**`
> - `desktop/Carbon.Desktop/Scenes/WorldLoadingScene.cs`
> - `desktop/Carbon.Desktop/Scenes/ServerSelectScene.cs`
> - `desktop/Carbon.Desktop/Scenes/ServerJoinScene.cs`
> - `resources/localization/*.ini`
> - `tests/engine/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `docs/audio.md`

## Context

Readers of the last round found these faults by reading master `251f5e3d`. Check each statement, write the failing test first, and drop a statement that proves wrong, saying why in the pull request.

1. **One bad line and every saved sign-in is gone.** `FileRememberedAccountStore.LoadAll` clears the whole list on an IO error, one malformed line or one `expires` out of range. The next `Save` writes the new account alone over the file: the sign-ins of all other servers are lost. `Clear(host, port)` finds nothing in that state and leaves the token on the disk without a word.
2. **One bad line and every setting is the default.** `UiSettingsStore.LoadOrDefault` answers defaults for a file it cannot read, and the next `Save` writes them over it. `SaveWindow`, in the same class, refuses exactly this, and `FileUserServerStore` keeps a copy: three files of the player, three behaviours.
3. **Silence after an audio mod.** `GameAudio.ReloadOverlays` replaces the whole `AudioEngine`, and nothing starts the music and the ambience again. Leave a server with an audio mod: the title is silent. In the world it stays silent until the biome, day and night or combat changes, because `WorldSoundDirector.UpdateBeds` acts only on a change. The loops the director holds (campfire, furnace, rain) belong to the engine that is gone.
4. **The stopped world stays selected.** `WorldLoadingScene` sets `MenuFlow.SelectedServer` to the address of the local world; `ReturnToTitleAsync` clears `IsSingleplayer` and `ActiveLocalWorld` but not that. In the server list no card is marked, Direct connect is filled with the dead address, and Join opens the join screen of a world that has stopped.
5. **A change of mods can be dropped.** `OnServerModAssetsChanged` writes the reference and then a flag; `PollModAssetRefresh` clears the flag and then takes the reference. With two changes before one poll, a poll between the two writes of the second takes the reference; the next poll finds the flag set and nothing there, and applies an empty set.
6. **A taken name is recognised by its words.** `MenuFlow` and `ServerJoinScene` compare the message with `GameText.Get("auth.name_taken")` and `GameText.Get("auth.username_exists")`. When the language changes between answer and comparison, the player gets a plain error instead of the card to choose another name.
7. **Tests read the player's own folder.** `MenuFlow.ApplyEffectiveModAssets` calls `UiSettings.LoadOrDefault()` and passes by the settings loader it was given.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **One reader and writer for the player's own files** (accounts, settings, servers). It reads what can be read: a line it does not understand is skipped and reported with file and line number, never with its content, because one of the files holds tokens. Before a file with such lines is written for the first time, a copy goes beside it as `.bak`. A file that could not be opened at all is not written over: the save fails, says so, and is tried again at the next change. It writes to a temporary file and moves it. The three stores keep only what their own content means. The strict reader of the server's configuration stays strict.
- **A bad entry costs that entry.** An account with an impossible date is dropped, the others stay.
- **Signing out is never silent.** When the saved sign-in could not be removed from the disk, the menu says so in words a player understands.
- **What plays goes on.** `GameAudio` knows the music, the ambience and the loops that run and starts them in the new engine, at their place as far as the backend allows, otherwise from their beginning with a short fade. Nobody outside `Carbon.Desktop.Audio` learns that the engine changed, and no handle of the old one is used again.
- **The menu remembers the server the player chose**, not the world that ran on this machine: a local world never becomes `SelectedServer`, it has a place of its own.
- **One exchange** (5): the reference alone, nothing there means nothing new.
- **An answer is typed** (6): sign-in, registration and the choice of a character name return what happened as a value; the words are made where they are shown.
- **The given loader is asked** (7).

## Tasks

1. One commit per point, the test first; the shared file class before the three stores.
2. The race of point 5 is shown with a double that polls between the two writes, not with threads and sleeps.
3. `docs/audio.md` says what happens to music and loops when the mods change.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). A rule stands in one place; no forwarding member, no fallback for an older version.
- A token, a password or a line that may hold one never reaches a log or an error text; there is a test for it.
- On Linux and macOS the account file stays readable by its owner only, the copy too.
- No allocation per frame; the audio tests keep their probes.
- Zero warnings, no suppression, no new package.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- Open branches: prompts 137, 154 and 175 edit `MenuFlow.cs`, 173 and 175 `ServerJoinScene.cs`, 183 `WorldSoundDirector.cs` and `WorldSoundFrame.cs`. Keep your edits there small; you merge master at the end.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Seven points: each has a test that failed before its fix, or a line that says why the statement was wrong. The pull request holds the table.
- [ ] A file with one broken line in the middle keeps every other account, setting and server after a save, and its `.bak` is the old file byte for byte.
- [ ] `grep -rn "string.Equals(.*GameText" desktop --include=*.cs` finds no comparison of an answer with a text.
- [ ] The pull request lists what differs from this prompt and what was not run (nobody listened to the music).
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The layout of the menus (prompts 172 and 175), the account on the server (prompts 137 and 190).
- New settings, a new format, encrypting the token.

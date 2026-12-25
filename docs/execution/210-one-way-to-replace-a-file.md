# 210 — One way to replace a file, one home folder, and signing out leaves nothing

> **Type:** refactor
> **Scope:** engine, desktop
> **Depends on:** 173, 194
> **ADR:** none (follows ADR-064 and ADR-111)
> **Declared paths:**
> - `engine/Carbon.Configuration/Files/**`
> - `engine/Carbon.Configuration/Caching/FileConfigCacheStore.cs`
> - `engine/Carbon.Configuration/Modding/ModToggleStore.cs`
> - `engine/Carbon.Configuration/Modding/Assets/ModAssetBlobCache.cs`
> - `desktop/Carbon.Desktop.Abstractions/Configuration/**`
> - `desktop/Carbon.Desktop.Abstractions/Identity/FileRememberedAccountStore.cs`
> - `desktop/Carbon.Desktop.Abstractions/Singleplayer/FileLocalWorldStore.cs`
> - `desktop/Carbon.Desktop.Hud/Minimap/ExploredMapArchive.cs`
> - `desktop/Carbon.Desktop.Hud/Minimap/ExploredMapSnapshot.cs`
> - `tests/engine/Carbon.Configuration.Tests/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`

## Context

The client replaces files of the player in six places, and each writes a file beside the old one and moves it into place by its own code: `PlayerIniFile.Replace` (prompt 194), `FileLocalWorldStore.WriteMetadata`, `ExploredMapSnapshot.Write`, `FileConfigCacheStore.Write`, `ModAssetBlobCache.SaveVerified` and `ModToggleStore.Save`. The last three hold the same loop of 16 or 24 tries, because Windows refuses to replace a file that another client moves at the same moment; the first three have no such loop, and two of them leave their `.tmp` file behind when the write fails.

The folder for all of it is worked out seven times: five methods of `DesktopOptions`, `UiSettingsStore` and `ExploredMapArchive`. Only the last asks with `SpecialFolderOption.DoNotVerify`. On Linux without `~/.local/share` the other six get an empty string, so `Carbon/account.ini` with the sign-in token, the worlds and the settings are written into the folder the client was started from, and are not found again once the real folder exists (read, not reproduced).

Prompt 194 left two gaps. Signing out of a server whose section could not be read earlier returns before it touches `account.ini.bak`, so the token can stay there. The loop that finds the lines of an unusable entry stands in `FileRememberedAccountStore` and in `FileUserServerStore`, and so does the one that makes a section name unique.

The plan was made by reading master with the approved head of prompt 194; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- `FileReplacement` (new, `engine/Carbon.Configuration/Files`, public, disposable) is the one way to replace a file: `Open(path, mode)` makes the folder and a file beside the target with a name of its own (`<name>.<guid>.tmp`), `Stream` takes the content, `Commit()` closes it, sets the permissions and moves it into place with the retries of today (24 tries, the first four yield, then up to 10 ms). `Dispose` without `Commit` deletes the file beside the target. A failure reaches the caller as `IOException` or `UnauthorizedAccessException`; nothing is swallowed in it.
- `FileReplacement.RemoveLeftovers(path)` deletes files beside the target that a crash left (`<name>.*.tmp`). `PlayerIniFile.Delete`, `Overwrite` and `DeleteCopy` call it, so that no token outlives a sign-out.
- All six places use it. What each does with a failure stays: the map save answers `false`, the caches and the mod list let the error through, the world list throws.
- `PlayerDataFolder` (new, `Carbon.Desktop.Abstractions/Configuration`) knows the one folder: `Of(params ReadOnlySpan<string> parts)` under `LocalApplicationData/Carbon`, asked once with `DoNotVerify`. The five methods of `DesktopOptions`, `UiSettingsStore` and `ExploredMapArchive` call it. No search in the folder the client was started from, no moving of old files.
- Signing out of a server always drops the copy: `FileRememberedAccountStore.Clear(host, port)` calls `DeleteCopy` before it can return. An unusable entry of another server in that copy is lost with it; that is meant, a token must not stay.
- `IniEntries` (new, beside `PlayerIniFile`) holds the two loops of the stores once: the first line of every section with a given prefix that a given test calls unusable, and the section name that is not taken yet.
- `SqliteBackup` of the server keeps its own way: it never replaces a file.

## Tasks

1. Tests first on the old code: a client started with a data folder that does not exist writes nothing into its working folder (red today); a sign-out leaves no byte of the token in any file of the folder, with a broken section, with a copy, and with a file that a crash left (red today); a write that fails leaves the old file and no file beside it, for each of the six places.
2. `FileReplacement` with its own tests (two writers at once, a target that is open elsewhere, a full folder, permissions on Linux and macOS), then the six places, one commit each for engine and desktop.
3. `PlayerDataFolder`, then `IniEntries` and the sign-out.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; a class takes in its constructor only what it calls; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. Today: `FileSystemConfigCacheStorageTests`, `ModAssetSyncTests`, `ModAssetStoreTests`, `ModToggleAndReloadableScriptTests`, `ModPackFailureTests`, `ExploredMapSaveTests`, `ExploredMapPerServerTests`, `LocalWorldStoreTests`, `LocalWorldTests`, `PlayerFileTests`, `ClientFileFailureTests`, `ClientIniFileTests`, `UserServerStoreTests`, `LoginFlowTests`, `WindowPreferencesTests`.
- The map is saved while the game runs: its write stays on its task, streams through `DeflateStream` and allocates no buffer of the size of the map.
- No token and no line of a player's file reaches a log.
- Zero warnings, no suppression, no new package, no new project or layer edge.
- Keep out: `MenuFlow`, `SignInWording` and the scenes (prompt 204), `SettingsWindow` (prompt 178), the server.
- Beside this prompt may run: every other prompt of this list.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists; say which were red on the old code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] `git grep -nE "File\.Move\(|\.tmp\"" -- desktop engine` shows only `FileReplacement`.
- [ ] The pull request shows a table of the places before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/engine/Carbon.Configuration.Tests/Carbon.Configuration.Tests.csproj -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.

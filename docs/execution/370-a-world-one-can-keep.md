# 370 — A world one can keep: backup, and the save folder

> **Type:** `feat`
> **Scope:** the list of local worlds, and what happens when one is left
> **Depends on:** nothing
> **ADR:** none
> **Declared paths:** `desktop/Carbon.Desktop.Abstractions/`, `desktop/Carbon.Desktop.Networking/Singleplayer/`, `desktop/Carbon.Desktop/`, `resources/localization/`, `tests/desktop/`, `tests/architecture/`, `tools/screenshots/`, `docs/`

## Context

A local world is a folder with `world.ini` and `world.db` (`FileLocalWorldStore`). Nothing in the client copies it, and nothing opens the folder. The server has `/backup`, but it needs a running world with cheats and copies only the database.

Traps found in the code:

- SQLite runs with a write-ahead log and pooled connections, and nothing empties the log when the host ends. `world.db-wal` can hold saved data. **A copy of `world.ini` and `world.db` alone can lose the last minutes.**
- The host goes on saving for up to 40 seconds after it was asked to stop. `LocalWorldLock.IsHeld` says whether it still has the file.
- Deleting a world deletes its folder with everything in it, and `<world>/backups` already belongs to the server's `/backup`.
- Closing the application stops the host without passing `MenuFlow.ReturnToTitleAsync` (`DesktopApplication`, `LocalWorld.DisposeAsync`).
- `desktop/` may not reference SQLite (`LayerDependencyTests`). `System.IO.Compression` is already in use and needs no package.

## Decisions

- **D1, what a backup is.** One zip with `world.ini`, `world.db` and, when it is there, `world.db-wal`, inside a folder with the world's id, so that unpacking it in the folder of the worlds brings the world back. No lock file, no `-shm`, no logs.
- **D2, where.** `world-backups/<world id>/` beside the folder of the worlds, not inside it, so that deleting a world keeps its backups. The name holds the UTC time and says whether it was made by hand or by itself.
- **D3, by hand.** "Sao lưu" on the world list copies the chosen world and says where it lies. It is refused in plain words while the world is in use.
- **D4, by itself.** After a world was left and **saved** (`LocalWorldSave.Saved`), by the menu or by closing the application, one is made; the newest five of these stay. A world that was not saved, was killed or never started makes none and pushes none out. Those made by hand are never removed by the game.
- **D5, the folder.** "Mở thư mục" opens the chosen world's folder, like `PackFolder.Open`.
- **D6, never half.** Written under a temporary name and renamed when complete, away from the frame. A failure is one line in the status and never keeps a player from leaving.

## Tasks

1. A class for the backup in `Carbon.Desktop.Abstractions/Singleplayer` with its tests, then the two buttons (`WorldFooter`, `WorldStop`, keyboard ring), then the one after leaving.
2. Look at the page at 1280×720 and 2560×1440 in both languages.
3. Say in `docs/technical/persistence.md` how a backup is made and brought back.

## Definition of done

- [ ] A test makes a world whose last rows stand only in the write-ahead log, backs it up, unpacks it elsewhere and finds the rows.
- [ ] Tests: refused while locked; none after a stop that did not save; the sixth automatic one removes the oldest automatic one and none made by hand; a failed copy leaves no file.
- [ ] A test holds that closing the application makes one too, and that leaving does so only once.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
```

```bash
tools/ci/verify.sh --merge-master
```

## Out of scope

A button that restores, backups on servers, cloud copies, the explored map and pins (they lie outside the world's folder).

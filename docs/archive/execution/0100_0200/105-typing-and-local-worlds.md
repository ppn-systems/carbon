# 105 — Vietnamese typing works, and a local world opens once

> **Type:** fix
> **Scope:** `client`
> **Depends on:** 91
> **Declared paths:**
> - `graphics/Carbon.Graphics.Windowing/**`, `graphics/Carbon.Graphics.Audio/**`, `tests/graphics/**`
> - `desktop/**`, `tests/desktop/**`
> - `server/Carbon.Host/**`, `tests/server/Carbon.Host.Tests/**` (only the world lock)
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `docs/audio.md`, `docs/chat.md`, `docs/architecture.md` (only what a task makes untrue)

## Context

A third audit read the input path, single player and long sessions; a second reader confirmed each finding, by reading only. Reproduce each in a test first. Prompts 97 (messages), 98 (shared rules), 101 (menus, reconnect) and 102 (window layout) edit `desktop/` at the same time: keep edits narrow outside the named types.

## Findings

1. Verified in the code order: Unikey and EVKey, which most Vietnamese players use, write "đ" by sending Backspace and then the letter. `InputState` raises `CharacterReceived` as events arrive, but keeps Backspace as one flag that the text fields read later in the frame. The letter is added first and then deleted, and several Backspaces of one frame delete once. Every text field has this: `MenuScene` and the scenes that override `OnBackspace`, `ChatInput`, `WorldModalInputRouter`, `AuctionInteraction` and `MailInteraction`. `docs/chat.md` promises that any input method works.
2. Verified: nothing keeps two game windows from opening the same local world. `LocalWorld` starts a second host on the same file; each keeps the character in memory and writes all of it, so items double or vanish.
3. Verified: a player who dies while the chat line is open cannot respawn with Enter or close the line with Escape. `WorldGameplayScene` leaves both keys to the text field, and the death screen returns before the chat reads them.
4. Verified: the way into and out of a guild war plays the airship scene and its sound, because `warfield` is a `TownHub`. `WorldExplorationTracker` and `WorldSoundDirector` leave out the tower and the rift only.
5. Verified: the output list in the audio settings shows "OpenAL Soft" instead of the devices. `OpenAlAudioBackend` reads the basic list (`0x1005`), not the one with all devices (`0x1013`, `ALC_ENUMERATE_ALL_EXT`).
6. Verified: while the window is minimised the scene updates and does not draw. The lists in `SessionFeedback` (hits, effects, impacts, broken items) are emptied by drawing only, so they grow without limit, and everything appears at once afterwards.

## Tasks

1. Every text field gets typed letters and Backspaces in the order they were sent, however many arrive in one frame. Holding Backspace repeats as today, and one press deletes one letter.
2. A local world is open in one host at a time. The second host ends before it touches the database, and its window says that the world is already open. Leaving a world, or a game that crashed, does not lock it: a new start waits some seconds for the old host to finish saving. Deleting a world that is open elsewhere is refused with the same words.
3. Dying closes the chat line. Enter respawns at once and Escape works.
4. Journeys to and from the war look and sound like those to the tower.
5. The list shows the real devices with readable names; the chosen one opens, and a saved name that is gone falls back to the default. Where the extension is missing the basic list stays.
6. Each list of `SessionFeedback` has a limit and drops the oldest. After a long time minimised the game shows what is current, not the backlog.

## Constraints

- No wire or config change. The frame allocates nothing new in steady state.
- The world lock is an open file that the system frees when the process ends, not a file whose presence counts.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Each task has a test that fails without its change; the PR lists them.
- [ ] The test of task 1 drives `InputState` with the events of Unikey for "đường" (letters, single and double Backspaces inside one frame) and reads the text of a menu field, the chat line, a letter and an auction search.
- [ ] The test of task 2 starts two hosts on one world file and shows that the second leaves with its own exit code and the database unchanged.
- [ ] The PR says that Unikey itself and a real sound device were not tried.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The composition window of an input method.
- Forge and crafting windows: prompt 102.

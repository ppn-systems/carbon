# 259 — The chat panel in parts

> **Type:** refactor
> **Scope:** `desktop`, `tests`
> **Depends on:** 139, 214, 235, 236, 250 (merged)
> **ADR:** none (follows ADR-111)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Chat/**`
> - `desktop/Carbon.Desktop.Hud/Elements/ChatElement.cs`, `ChatRefusalWatch.cs`
> - `desktop/Carbon.Desktop.Hud/HudUiState.cs`, `HudOverlayRenderer.cs` (only the lines about chat)
> - `desktop/Carbon.Desktop.Hud/Social/SocialFrame.cs`, `SocialModalWidget.cs`, `Tabs/SocialInvitesTab.cs` (only the calls)
> - `desktop/Carbon.Desktop/Gameplay/Input/ChatInput.cs`
> - `tools/screenshots/Carbon.ScreenshotTool/ScreenshotAids.cs` (only the chat)
> - documents that name a class that moves
> - `tests/desktop/**`

## Context

Read on master 0e37b64be; nothing was built for this prompt. Check each statement before you act on it. Where the code differs, keep the intent and say so in the pull request.

`desktop/Carbon.Desktop.Hud/Chat/ChatPanelState.cs` (573 lines) holds seven things: the line being typed (letters, composed Vietnamese, limit, backspace by grapheme); which channel and which person a line goes to, with the reply target and the rule that a typed whisper stays a whisper; the shown tab and its scrolling; the box that opens and closes; the arrival and fading of lines; the open offers with their end; the menu on a sender's name; and the fee of the world channel with its flash. Setters are public where one class writes them.

`desktop/Carbon.Desktop.Hud/Chat/ChatPanelWidget.cs` (630 lines) feeds the session's lines in, handles keys, carries out twenty kinds of commands in one `switch`, answers clicks, lays out and draws the box, the scroll bar and the name menu. `Submit` and `HandleClick` take up to five optional delegates and sessions that their caller strings together. The entries of the name menu are spelled three times: as the numbers 0 to 5 at a click, as a text key at drawing, and as 6 or 7 in `MenuItemCount`. The wish to report is "the last one". A `null` session silently does nothing.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

**D1. The state in parts**, each owning its rule and testable alone. A proposal: `ChatDraft` (the letters, their composing, the limit), `ChatAddress` (channel, whisper target, reply target, what a tab or a command does to them), `ChatOffers` (open offers, closing by kind and sender, expiry), `ChatBox` (hover, opening, closing, fade of the lines), `ChatNameMenu` (whom it is about, where, which entries). `ChatPanelState` puts them together and keeps only what concerns several of them, such as "a person is chosen in the menu, so a whisper begins". The names are a proposal; one task each is not.

**D2. No forwarding members.** Callers ask the part. A setter that only one class uses is not public.

**D3. A typed line is carried out by one class**, `ChatSubmission` or the like: it decides whether the line goes, stays (no fee, too long, nobody to whisper to) or is a command. What a command does to friends, guild, duel, war and party goes through one small interface of the HUD, given once at construction (`IChatActions`, or the sessions that exist, whichever leaves fewer parts). No optional delegates in `Submit` or `HandleClick`, and no `long.MaxValue` for "does not matter".

**D4. The name menu is a list of entries.** Each entry is one value with its text key, whether it is dangerous, and what it does. Drawing, hit test and click read the same list, so the numbers go. The entry to invite to a guild appears only for whom it does today, at the same place.

**D5. The widget only draws and routes.** The name menu, the box with its frame and scroll bar, and the intake of new lines are classes of their own beside `ChatTabStrip`, `ChatInputBox`, `ChatQuietLines` and `ChatUnreadChip`, which exist. The shared `UiScrollBar` replaces the hand drawn thumb only if the pixels stay the same; otherwise leave the thumb and say so.

**D6. Everything a player sees and does stays the same:** texts, colours, places, timing, order of the keys, what a click falls through to. Pictures of the chat are pixel identical.

## Tasks

1. Record first, on the old code: for each kind of command what the sessions receive and what the state is afterwards (the refused, too long and unaddressed lines included), and each entry of the menu with and without the right to invite. These tests stay green to the end; if they must name a moved member, only that name changes.
2. D1 with D2. 3. D3 and D4. 4. D5.
5. Unit tests of the new parts at their own size. Existing tests move to the part they prove; none is dropped without its rule standing elsewhere.
6. Captures before and after of the chat closed, open, typing, a whisper, an offer, the menu, completion and the refusal of a fee, in both languages.

## Constraints

- The drawn frame does not allocate more than before; the allocation tests of the windows and of the quiet frame hold.
- `ChatPanelState.cs` is also touched by 232 (PR 566) and 179 (PR 517), which land before you: merge often, and bring their edits to the part that now owns the rule.
- No text key changes.

## Definition of done

- All decisions hold; no class of the chat panel is above about 200 lines and no method has optional session arguments.
- The recording of task 1 is unchanged; the captures are identical.

## Verification

`tools/ci/verify.sh --merge-master`; the Desktop suite; captures compared byte by byte (say which scenario is not deterministic on master already).

## Out of scope

- A caret that moves in the line, selecting text, localized names in the completion. The look of the chat. The server's chat. `ChatCommand` and the command catalog of prompt 214. The autocomplete classes, except where they ask the state.

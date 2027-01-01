# 447 — A quest window that tells a story and asks

> **Type:** feat
> **Scope:** `app/hud`, `app/networking`
> **Depends on:** 445 (names in the HUD) and 446 (choices, scenes, speakers), both merged
> **Declared paths:**
> - `app/**`
> - `resources/localization/**`
> - `tools/screenshots/**`
> - `tests/desktop/**`, `tests/architecture/**`
> - `docs/gameplay/quests.md`, `docs/art/hud-ui.md`
> - `docs/screenshots/447-a-window-that-tells/**`

## Context

Second part of ADR-223: what the player sees. 446 gave a quest a `speaker`, a `scene`, a `recommendedLevel` and a `choice`, and the character four answers. The words of the story come in the next prompts; this one is tested with words of its own.

## Findings

- Verified: the book is `QuestModalWidget` with `QuestLetter` (words), `QuestStage` (picture) and `QuestFooter` (reward and buttons). `SpeakerHead` draws a portrait, today only of the person talked to. A letter has one text, `quest.<id>.text`, which also holds the keys to press. Only the count of finished quests is known for old letters.
- Verified: `WindowKeyboardContractTests` holds the keyboard contract of every window, and the window tests hold its allocations.

## Tasks

1. **A letter has parts** (D8): `text` when it is offered, `waiting` while the goal is open, `done` when it can be handed in, and `hint` for keys and places, set apart from the words. `waiting`, `done` and `hint` are optional; without one the letter shows `text` or nothing. Words longer than their space scroll.
2. **Who speaks** (D8): the portrait and the name of the quest's `speaker` stand beside the words in every part.
3. **Variants** (D6): a key may have a form for an answer already given: `quest.<id>.<part>.<choice>_<1|2>`. The one place that picks the words takes the form that fits the character's answers, and the plain key otherwise. With several fitting forms the latest choice wins.
4. **Scenes** (D9): a quest with a `scene` shows it once, when it is handed in and the server agreed, before its stamp: pages `scene.<id>.<n>.text` with `scene.<id>.<n>.speaker`, one key for the next page and one to pass over. The opening scene shows when the first quest is taken. A scene never holds the hero: moving, a hit or closing the window ends it. Every seen scene can be read again in the book.
5. **Choices** (D5): a quest with a `choice` shows both options with what each leads to, and asks once more before it is sent. Closing the window chooses nothing. The server's refusal is shown, and the letter stays.
6. **The level** (D10): the letter names the recommended level, marked when the hero is below it.
7. **The book** shows at a finished quest with a choice what was answered.
8. Tests for each task, screenshots of a letter, a scene and a choice in both languages at the smallest and a usual window size, and the two documents brought up to date.

## Constraints

- A scene seen is known by the client from the chain's count and the running hand-in; nothing new is saved or sent.
- Drawing allocates nothing in steady state, and the keyboard contract holds for the new controls.
- No words in code; every key in both languages. Test words live in the tests, not in the shipped files.
- The answers and words stay where they are decided: the client asks `QuestChainRules`, it repeats no rule.
- No new window type if the book can hold it; no mod or setting for scenes.
- Nothing keeps an old form of the letter.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] A test walks a quest with a scene and a choice from offer to stamp with the keyboard alone, and another with the mouse.
- [ ] A test shows that closing at the question sends nothing and that a refusal keeps the letter.
- [ ] A test shows a variant for an answer, the plain words without one, and the latest of two.
- [ ] The screenshots show no cut or overlapping text.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

Run one `dotnet` command at a time.

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The story's words, and setting `choice` or `scene` in `quests.json`.
- Words of people outside the quest window; titles and the ending letter.

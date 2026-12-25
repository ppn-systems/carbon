# 214 — A command is described once

> **Type:** refactor
> **Scope:** `contracts`, `server`, `desktop`
> **Depends on:** 137
> **ADR:** ADR-132 (write it first; the owner has delegated the decision, status Accepted)
> **Declared paths:**
> - `contracts/Carbon.Contracts.Social/**`
> - `server/Carbon.Abstractions/Commands/**`
> - `server/Carbon.Application/Commands/**`
> - `server/Carbon.Application/World/Admin/WorldLandmarkLocator.cs`
> - `engine/Carbon.Maps/**` (one new list of place names)
> - `desktop/Carbon.Desktop.Abstractions/Chat/**`
> - `desktop/Carbon.Desktop.Hud/Chat/Autocomplete/**`
> - `resources/localization/**`
> - `tests/contracts/**`, `tests/server/Carbon.Host.Tests/**`, `tests/desktop/Carbon.Desktop.Tests/**`
> - `docs/adr/ADR-132-a-command-is-described-once.md`

## Context

What a chat command takes is written down in three places. Read on master 75a2d963 with prompt 137; nothing was built for this prompt. Check each statement before you act on it. Where the code differs, keep the intent and say so in the pull request.

- **The descriptor** of the server has a text such as `/effect [player] <clear|effect> [seconds] [level]`. It is sent to the client, which only shows it.
- **The body** of each command repeats the text (about sixty more copies in `Commands/BuiltIn`, some of them different: `/summon` is `[x y] [count]` in one and `[count]` in the other) and reads its arguments by hand: is the first word a player or already the item, is the second a number, what does the console have to add. `give`, `enchant`, `gold`, `xp`, `level` hold the same thirty lines each.
- **The client** has its own table by the names of the verbs (`CommandSuggestionProvider`, 575 lines): which argument of `time`, `tp`, `give`, `effect` … takes what. The table has fallen behind. `/gamemode`, `/moon`, `/season`, `/event`, `/stop` and `/report` complete nothing. `/role` offers six fixed names, whatever the server's `roles.json` holds.

A mod's command has no shape: its description travels in the place of the syntax.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **`CommandShape`** (new, `Carbon.Contracts.Social/Commands`) is the one description: one or more forms, each a list of arguments. An argument is required or optional and takes words, one kind, or both (`clear` or an effect). `CommandArgumentKind` names the kinds: one player, several players (selectors), an account, an item, a monster, an effect, an enchantment, a world, a place, a coordinate, a number, text to the end of the line. More only where a command of today needs it.
- It has one written form, in which a word and a kind cannot be confused, and that is what `CommandTreeSync` carries in the third part of an entry. `CommandTreeWireCodec` reads and writes it; the text for people is derived from it. The packet and its opcode stay. ADR-132 states the grammar and that both ends change together.
- **The server reads arguments in one place.** `CommandBinder` lays the typed words against the forms and gives the body a `CommandArguments` with what was asked for by name; which form fits is decided there (a selector or the name of a player who is online is a player, a number is a number, as today). Usage, a word too many, a number out of its range and "the console must name a player" are answered there, with the feedback codes of today. A body holds no usage text and does not look at `Args`.
- **Words have one table.** The words of a time of day, a weather, a moon phase, a season, a night event and a switch come from the type that reads them, so a shape cannot offer a word that the server refuses. The names of the roles come from the server's role catalog when the tree is built, and a reload sends the tree again. Place names come from one list in `Carbon.Maps`, which `/locate` and the client read.
- **The client knows no verb of the server.** `CommandCompletion` finds the argument that is being typed in the forms that still fit; a source per kind gives its values (players, items, monsters, effects, enchantments, worlds, places). The commands of the client itself (`LocalChatCommandCatalog`) get a shape each, and `ExpectsPlayerFirstArg` goes.
- The line above the field shows the forms that still fit, with the names of the kinds in the player's language (en and vi) and the argument that is being typed in the accent colour of the skin.
- `ChatAutocompleteController` keeps the selection and the scrolling; what can be offered moves into a class of its own.
- A mod's command shows its description and completes nothing. No new entry in the mod interface.
- Permissions, names, aliases, feedback texts, rate limit and audit log stay as they are.

## Tasks

1. ADR-132. Then tests on the old code: every built-in command with the forms it accepts today and what it answers to a missing, a wrong and a surplus word, from a player and from the console (a table, so that the new code runs against the same one).
2. `CommandShape` and its codec with tests (round trip of every built-in command; a text that is damaged gives no shape and no exception).
3. The binder and the bodies, one file of `BuiltIn` after the other.
4. The client: completion, sources, the line above the field; a capture of the open list for four commands in `docs/screenshots/a-command-described-once/`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). A class takes in its constructor only what it calls; more partial files are not a split. No forwarding member, no `Obsolete`, no fallback for an older client or server.
- A command does what it did. Where a surplus word was ignored until now it is refused; list these commands in the pull request.
- The completion runs while a player types: no work in a frame in which neither the text nor a source has changed, as today.
- Text that comes from another player or from a mod never gets into the grammar unescaped.
- Existing guards hold, among them `CommandDispatcherTests` and the tests of the suggestions; a test may change its way in, not what it asserts.
- Keep out: `ChatPanelWidget`, `ChatPanelState` (prompts 175 and 190 work near them), the world's own command queue (`World/Commands`), `WorldAdminCombatService`.
- Zero warnings, no suppression, no new package, no new project or layer edge.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists; say which rows of the table changed and why.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] `git grep -nE '"/[a-z]+ ' -- server/Carbon.Application/Commands` shows nothing; no name of a server command stands in `desktop/`.
- [ ] A test proves that every word a built-in shape offers is accepted by the command that offers it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release --filter "FullyQualifiedName~Command"
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.

# 346 — Documents that hold

> **Type:** docs
> **Scope:** docs, architecture tests, audit tool
> **Depends on:** nothing by content, but start it late, after most other running prompts in `docs/execution` have merged: many of them edit single documents. Merge `master` before each document and keep their sentences.
> **ADR:** none (the rules go into the documentation skill)
> **Declared paths:**
> - Part 1: `README.md`, `README.vi.md`, `ARCHITECTURE.md`, `AGENTS.md`, `CONTRIBUTING.md`, `.claude/skills/**`, `docs/README.md`, `docs/technical/{architecture,server-operations,server-settings,persistence,performance}.md`, `docs/modding/**`, `docs/screenshots/**` (deletions only), `resources/{art,config,localization}/README.md`, `tools/**/README.md`, `.github/**/*.md`, and the documents of part 2 only as task 3 needs (what the guard reports)
> - Part 1 also: any source file, for the path of a document in a comment or message only
> - Part 1: `tests/architecture/Carbon.Architecture.Tests/**` (new files), `tools/audit/stale_doc_refs.py`, `tools/audit/screenshot_scenarios.py`
> - Part 2: `docs/{gameplay,world,social}/*.md`, `docs/technical/audio.md`, `docs/art/*.md`, `docs/balance/README.md`

## Context

The living documents are the 91 tracked `*.md` files outside `docs/execution`, `docs/archive` and `docs/adr`, 6,970 lines. Measured on `c4b323d4c`:

- **Nobody runs the audit.** `python3 -I tools/audit/stale_doc_refs.py` reports 12 missing paths and 4 missing symbols. Prompt 180 had brought the paths to 0. No CI step calls it, missing symbols do not fail it, and 10 of the 12 paths are false alarms (generated pictures, paths inside a mod pack); the other two stand in ADRs.
- **It looks at little.** It does not read `ARCHITECTURE.md`, `README.vi.md`, `CONTRIBUTING.md` or the READMEs of `resources/` and `tools/`; of `Type.Member` it checks only the type; it skips links, anchors, config keys and fenced blocks. `screenshot_scenarios.py` calls 33 variables unread and does not look in `tests/` and the C# of `tools/`, where most of them are read.
- **Numbers are copied.** Most copies agree with `resources/config` today, but each change of a config needs a second one by hand that no test asks for. Both root READMEs and `ARCHITECTURE.md` were rewritten in that commit and already hold false statements.
- **Pictures hold today.** Each of the 38 files in `docs/screenshots` is shown by a living document, and nothing keeps it so.

About 35 documents were read against code and config. Copied numbers were compared; not every sentence was.

| Result | Documents |
| :--- | :--- |
| No false statement found | rifts, seasons, duels, world-boss, challenge-tower, farming, fishing, pets, mounts, boats, weather, party, server-operations, server-settings, guild-war, base-defence, quests, treasure, achievements, auction-house, mail, building |
| False or gone | see below |

| Kind | Count | Examples |
| :--- | ---: | :--- |
| Name of a type, member, key or packet that is gone | 8 | `docs/gameplay/monsters.md:110` `RigOverlayPainter.IsRankMarked` (it is in `RigRankLook`); `resources/art/README.md:26` key `cliffHighlight`, `:41` two members of `InventoryModalLayout`; `resources/localization/README.md:13` `BiomeName`; `resources/config/README.md:13` `ConfigRepository`; `tools/screenshots/README.md:66` `PointOfInterestType` (`PointOfInterestKind`); `docs/gameplay/enhancement.md:82` `LastForgeOutcome` |
| Files that are gone | 2 | the migrations in `docs/world/survival-needs.md:30` (ADR-119 ended migrations) |
| Dead link or anchor | 2 | `docs/technical/persistence.md:47` (ADR-026 has another file name); `docs/gameplay/smelting.md:82` (economy has no 6.1) |
| Link to a document that does not say it | 2 | `README.md:26` airship travel (`docs/world/travel-and-shrines.md` has none); `ARCHITECTURE.md:151` the secret of drops and rolls (it is in ADR-026, not in `performance.md`) |
| Wrong number | 10 | `docs/gameplay/economy.md:11,33` say a trivial monster gives 20 % of the gold; `economy.json` has `lowLevelChancePercent` 10 and `lowLevelMultiplierPercent` 5, so one kill in ten pays a twentieth. `README.md:57`, `README.vi.md:57` and `docs/README.md:19` say 40 achievements and 15 titles (46, 17), `docs/README.md:11` 29 enchantments (30). `resources/art/README.md:25-27` says 24 props, 14 biomes and 8 structures (35, 16, 61). `README.vi.md:69` gives the bag 42 cells (36, the rest is worn gear) |
| Wrong rule, code | 4 | `docs/gameplay/smelting.md:16` opens the furnace with **E** (interacting is `F`, `E` is the inventory); `docs/gameplay/monsters.md:15` names the wrong section of progression (the rewards are in 1); `resources/config/README.md:18` three files that need a restart (`ServerGameConfig.RestartRequiredDocuments` has twelve); `README.md:40` and `README.vi.md:40` a stagger or stun at empty stamina (exhaustion only refuses actions, ADR-033) |
| Wrong rule, `ARCHITECTURE.md` | 8 | `:22,25` edges from `contracts/` and `engine/` to `graphics/` (allowed, but no graphics project has one); `:39` no dependency inside `contracts/` (four projects use `Carbon.Contracts.Common`); `:40` layer rules by Roslyn at build time (`LayerDependencyTests` reads project files and assemblies when the tests run); `:146` the area of interest filtered after the lock (`AoiReplicator` runs in the locked step `player-observation`); `:160` a WebSocket between desktop and server (the desktop has none); `:178` `CharacterSelect` sent by the server (the client sends it); `:188` ping in the common range (it holds `MutationResult` alone); `:264` one build of `Carbon.slnx` (that is the job Analyze; `build-all` builds the solutions of the layers) |
| History in a living document | many | `docs/technical/performance.md` (433 lines) is mostly before and after of single pull requests |

The counts are what was found, not all there is. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, a number has one home.** A living document does not repeat a number that stands in `resources/config` or in a constant. It names the key and says what it means and why: "a trivial monster pays rarely and little (`economy.json:gold.lowLevelChancePercent`)". A table that lists the rows of a config goes; one sentence says what kinds of rows there are and which file has them. Three kinds of number stay: one that is itself the rule and stands nowhere else, one in an example that is marked as an example, and one in a file a tool writes. Counts of things ("40 achievements", "15 projects") go, in both root READMEs too: a front page says what there is, not how many.
- **D2, one form for each reference**, in backticks: a repository path from the root; `Type` or `Type.Member`; `file.json:key.path` for a config key; `CARBON_NAME`; `/command`; a packet as `Name` (`0x0000`). A key of the keyboard is named by its action, `GameAction.Interact`, with the default letter only in the key section of `docs/art/hud-ui.md`. What is not in this repository (a generated picture, a path in a mod pack, a word of the interface) is not written in one of these forms: a fenced block, a placeholder in `<...>` or plain text does it.
- **D3, one guard in the architecture suite**, `LivingDocumentTests`, over every tracked `*.md` outside `docs/execution`, `docs/archive` and `docs/adr`, the two root READMEs included. It fails with file, line and what to write instead when:
  - a relative link or its anchor leads nowhere, or a path that begins with a tracked top-level folder does not exist;
  - a type or member is declared neither in the sources nor in an assembly the suite references; packet names in `mermaid` blocks count too;
  - a config key is not in the shipped file, a `CARBON_*` name is not in any source or script, a command is not registered, or a packet's opcode is not the one in `contracts/`;
  - a document in Vietnamese beside an English one (`X.vi.md`, `X.md`) has other headings by number and level, or names other files, types, keys, variables or commands. A file and its twin in the other language (`Y.md` and `Y.vi.md`, `y-en.png` and `y-vi.png`) count as the same;
  - a picture in `docs/screenshots` is shown by no living document. The remedy is to show it or to delete it; pictures that prove a change belong in the pull request.
   - a tracked `*.cs`, `*.py`, `*.sh`, `*.yml` or `*.ini` file names a path under `docs/` that does not exist. About 24 comments and messages do since the documents moved (`git grep -n "docs/[a-z-]*\.md"`); they get the new path and nothing else of the code changes. An example path in a test of a tool (`tools/ci/scope.py`) takes one that exists.
- **D4, no list of exceptions.** There is no allowlist, no file left out by name and no comment that silences it. A false alarm is ended by D2's form or by a better rule. An older record that must stay as it is belongs in the archive.
- **D5, the old check goes.** What the guard covers is deleted from `stale_doc_refs.py` in the same commit; `--instructions` keeps only what the guard does not do (front matter, files in commands, the skill table), and the history section stays a report. It also takes the dead paths in ADRs, which today count as an error: a record keeps them. The "documented but unread" column of `screenshot_scenarios.py` goes as well.
- **D6, documents do not start CI.** `paths-ignore` stays. Every code change runs the guard, and so does the daily run. `review-gates` and `AGENTS.md` say in one line that a pull request of documents alone runs the architecture suite by hand.
- **D7, what goes:** the migration names; lists of test classes and of class names that a search gives (`docs/technical/architecture.md:11`, `docs/world/villages-and-traders.md` section 4); in `ARCHITECTURE.md` the numbers of projects; in `docs/technical/performance.md` every measurement "before" and "what changed". What stays there: how to measure, the budgets, the latest numbers with commit and machine, and the candidates still open.
- **D8, a fact stands in one document.** Which files need a restart: `docs/technical/server-settings.md`. The keys: `docs/art/hud-ui.md`. Gold and its sinks: `docs/gameplay/economy.md`. Others link. `ARCHITECTURE.md` keeps its form, diagrams first, with layers, tick, transport and authority, and no rule of gameplay.
- **D9, language.** `resources/art/README.md` is Vietnamese and becomes English like the other READMEs. `README.vi.md` and `docs/modding/README.vi.md` stay, and each changes in the same commit as its original.
- **D10, the document is corrected, never the code.** Where the two disagree and the code looks wrong, the document says what the code does and the pull request lists the doubt.

## Tasks

Two pull requests. Every correction is read in the code first, not taken from the table above.

**Part 1, the guard and the documents about the machine**

1. The guard of D3, each rule with a test over a small text that breaks it and one that keeps it, and one that fails when no document was read. Run it on the untouched documents and put the whole list in the pull request.
2. The documents, one commit each: `ARCHITECTURE.md` (first, most errors), `README.md` with `README.vi.md`, `docs/README.md`, architecture, server-operations, server-settings, persistence, performance, both modding files, the READMEs of `resources/` and `tools/`, `CONTRIBUTING.md`, `AGENTS.md`, the skills.
3. In documents of part 2 correct only what the guard reports, so that it is green when part 1 merges.
4. D5, D6, and in `carbon-docs-style` the rules of D1, D2, D8 and the pictures in at most eight lines; its line "Update the ADR index" goes, since there is no index any more. Read `agent-instructions` first.

**Part 2, the documents about the game**, each read whole against its code and config, in this order:

5. Known to be wrong: economy, smelting, monsters, survival-needs, enhancement, enchanting (with its table of gold per hour, which a tool or test computes).
6. Copies of config: progression, villages-and-traders, gem-sockets, fishing, farming, rifts, challenge-tower, achievements, weather, pets, treasure, building, base-defence, guild-war, world-boss.
7. Only partly read so far: monster-ai, chat, social, trade, travel-and-shrines, audio, death-and-leaving, and `docs/art/*.md`.
8. The rest, for D1, D2 and D8.

## Constraints

- A record is not touched: `docs/execution`, `docs/archive`, `docs/adr`. A living document may link to one. Generated reports are written only by their tool.
- A sentence that says why stays, also when its number goes. Do not make a document shorter by dropping a rule a player or operator needs, and do not add new sections.
- Simple English and short sentences; no history ("now", "was", "no longer").
- The guard reads files and never the network, sorts what it reports, and takes at most 5 seconds. One class per kind of reference, each with one responsibility (ADR-111); use `RepositoryLayout` and `Violations`.
- No change of code outside tests and the two tools, no text of the game, no config.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a link, an allowlist that names a document) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] `LivingDocumentTests` is green, has no exception, and fails for each rule when one reference is broken by hand; the pull request shows one such failure per rule.
- [ ] Each statement of the tables in Context is corrected or gone.
- [ ] The pull request has a table of every corrected statement: document and line, what it said, what it says or "removed", and the file and line of code or config that shows it. Statements changed only in form (D2) are counted, not listed.
- [ ] It also names, per document, "read whole" or "guard only"; after part 2 no living document is "guard only".
- [ ] Every file in `docs/screenshots` is shown by a living document.
- [ ] No table in a living document repeats the rows of a file in `resources/config`.
- [ ] The number of lines of the living documents before and after stands in the pull request.
- [ ] No existing assertion got weaker.

## Verification

```bash
python3 -I tools/audit/stale_doc_refs.py --instructions
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Code comments and log lines beyond the paths of D3, ADRs, the text of the game, new documents, pictures or translations, starting CI for documents. Faults you find in code: list them in the pull request, do not repair them.

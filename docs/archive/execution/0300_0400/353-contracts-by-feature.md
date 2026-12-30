# 353 — Contracts by feature

> **Type:** refactor
> **Scope:** contracts, server, desktop, tools, tests
> **Depends on:** nothing. 340 part 2 (figures in `desktop/`), 347 part 2 (houses in `desktop/`) and 346 (documents, `LivingDocumentTests`) are at work; they add few lines that name a contract.
> **ADR:** ADR-190 (new, written in part 1, extended by the later parts). It amends ADR-038 (opcode numbers are never reused) and ADR-070 (bands).
> **Parts:** five pull requests, each merged before the next begins, except that 3 and 4 may run side by side.
> 1. `refactor/353-contracts-by-feature`: folders, modules, numbers, the manifests
> 2. `refactor/353-2-names-that-say-direction`: names
> 3. `refactor/353-3-bounds-of-requests`: bounds of what a client sends
> 4. `refactor/353-4-rows-instead-of-columns`: rows
> 5. `refactor/353-5-one-packet-per-verb`: verbs
>
> **Declared paths:**
> - `contracts/**`
> - Caller edits: `engine/**`, `server/**`, `desktop/**`, `tools/**`, `tests/**`
> - `docs/adr/ADR-190-*.md`, `docs/adr/README.md` and any index of ADRs, one dated pointer line in ADR-038 and ADR-070
> - `docs/{gameplay,world,social,technical}/**` (only lines that name a packet, an opcode or a contract file)
> - `.claude/skills/{carbon-packets,carbon-handlers,carbon-repo-navigation}/SKILL.md`, `AGENTS.md` (only if a line becomes wrong)
> - `tools/ci/test-seconds.json` and `tools/ci/scope.py` (names of what moved)

## Context

The owner wants `contracts/` to be in the order of their repository `ppn-systems/nx` (public, same Nalix 14.4.5). What nx does and carbon does not:

| | nx | carbon today |
|:--|:--|:--|
| Folders | `<Module>/<Feature>/` holds the feature's enums, limits and rows, with `C2S/` and `S2C/` inside it; the module's root holds the opcode class only | `C2S/`, `S2C/` and 5 to 41 loose types at each module's root |
| Modules | one per bounded context | `Items` holds auctions, mail, quests, bounties, rifts, towers, fishing and seasons beside items |
| Opcodes | bands of 0x1000; a request is even, its reply is the request + 1, a push sits in the upper half | bands of 0x100, pairs scattered, retired holes, `0x00F0` inside the band of the package |
| Names | S2C ends in `Reply` or `Event`; C2S does not | 6 endings (`Status`, `Sync`, `Result`, `Changed`, `Page`, ...), 88 of 90 S2C names without either |
| Requests | every `string` and array of a C2S packet has `Max<Property>` and the packet implements `IPacketValidatable`, which the dispatcher runs before the handler | no packet implements it; limits stand in handlers and services |
| Lists | an array of `<Thing>Wire` rows | columns in step: `MailPage` has 14 arrays, `GuildDirectorySync` 13, `AuctionPage` 12 |
| Verbs | one packet per verb | `GuildCommand` with 13 actions and four texts of which most verbs use one; about 20 such packets |
| Review | golden files: every packet, row and enum in one text | nothing shows a change of the wire at a glance |

nx may be read at https://github.com/ppn-systems/nx (`contracts/`, `tests/contracts/Nx.Contracts.Tests/`, `.agents/skills/wire-and-handlers/SKILL.md`) if the session reaches it; this prompt is enough without it. Do not copy what fits nx only (organization ids, `Guid` ids, presigned URLs, group names).

There is no compatibility with older clients, servers or saves. A type that is stored, not only sent, is the exception to look at: before you change a value of an enum, find out whether a store or a mod keeps it. Moving it is free; its values stay.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, folders (part 1).** `contracts/Carbon.Contracts.<Module>/<Feature>/{C2S,S2C}`; the namespace is the folder and the direction is its last segment. The root of a module holds its `*OpCode` class and nothing else, except a type three or more of its features use. `MutationResult` stays at the root of `Common`. Modules and features (a start; correct it where the code shows better, and put every type where its feature is):
  - `Common`: only what two modules share. `Wire/` (`WireProtocol`, later `WireBounds`), the rest by feature or moved to the module that owns it.
  - `Config`: `Documents`, `ModAssets`.
  - `Identity`: `SignIn`, `Tokens`, `Passwords`, `Profiles`, `Characters`.
  - `Maps`: `Chunks`, `Building`, `Doors`, `Harvesting`, `Farming`, `Travel` (portals, waystones, zone transfer, journeys), `Shrines`, `Environment` (weather, moon, seasons' status, lightning, night events).
  - `Entities`: `Movement`, `Presence` (spawn, delta, despawn, equipment), `Attacks`, `Skills`, `Vitals` (stats, stamina, oxygen, status effects, rest, wallet), `Growth` (points, respec, training), `Death`, `Duels`, `Pets`.
  - `Items`: `Inventory`, `Creative`, `Crafting`, `Smelting`, `Storage`, `Forge` (enhancing, enchanting, sockets, repair), `Traders`, `Exchange` (trade between players), `Auctions`, `Mail`.
  - `Adventures` (new project): `Bounties`, `Quests`, `Codex`, `Achievements`, `Fishing`, `Treasure`, `Seasons` (the exchange), `LuckyWheel`, `Rifts`, `Towers`, `Defence`, `WorldBosses`.
  - `Social`: `Chat`, `Commands`, `Notices`, `Friends`, `Parties`, `Guilds`, `GuildVault`, `GuildWars`.
  A module project depends on `Common` only, as today. If a type is needed by two modules, it is `Common`'s.
- **D2, numbers (part 1).** Bands: `Common` `0x0100-0x01FF`, `Config` `0x1000`, `Identity` `0x2000`, `Maps` `0x3000`, `Entities` `0x4000`, `Items` `0x5000`, `Adventures` `0x6000`, `Social` `0x7000`, each 0x1000 wide; `0x0000-0x00FF` belongs to Nalix. Inside a band a feature has its own block of 0x20 or more, with room. A request is even; the packet that answers only it is the request + 1; what is pushed, or both answers and is pushed, starts at the band + `0x800`, in the same order of features. Constants stand under one heading per feature, each with one sentence. All numbers are given anew this once and the notes on retired numbers go: ADR-190 says so. From then on ADR-038's rule holds again: a retired number stays as a comment.
- **D3, golden files (part 1).** In `tests/contracts/Carbon.Contracts.Tests`: `wire-manifest.v1.txt` (one line per packet, by opcode: number, full name, `order:name:type` of each field) and `wire-dto-manifest.v1.txt` (rows and every public enum with its values and underlying type). The test prints the lines that differ; `CARBON_WRITE_WIRE_GOLDEN=1` writes the files. With it `ContractNamespaceTests` (D1 as a rule: folder = namespace, no packet outside `<Feature>.C2S/.S2C`, module root) and the rules of D2 (band, even, +1, upper half). Guards that say the same less well go: `RetiredOpCodeTests`, `MapOpCodeCoverageTests` where covered. A round-trip test whose packet changed stays.
- **D4, projects (part 1).** What every contract project repeats stands once in `contracts/Directory.Build.props`; a project file keeps its references.
- **D5, names (part 2).** An S2C packet ends in `Reply` (it answers one request and is never pushed) or `Event` (everything else), and the rest says what it is: `MailPage` → `ListMailReply`, `CombatHit` → `CombatHitEvent`, `GuildTagSync` → `GuildTagsChangedEvent`. A C2S packet is a verb with its object and has no `Request`, `Command`, `Reply` or `Event` at the end: `ChestOpenRequest` → `OpenChest`, `AuthLogin` → `SignIn`. The opcode constant, the packet and its file have one name. A row ends in `Wire`. Handler methods, senders, tests and documents follow the new name. A packet that part 5 splits keeps its name until then, in a list of exceptions in the guard that part 5 empties.
- **D6, bounds (part 3).** `Common/Wire/WireBounds` (within a length, within UTF-8 bytes, within a count, items within both; no allocation). Every `string` and array of a C2S packet, and of a row inside one, has `public const int Max<Property>` (`Max<Property>ItemLength` for texts in an array), taken from the feature's limits class where one exists so the number stands once, and the packet implements `IPacketValidatable`. Null fails. A byte field with an enum's meaning becomes the enum. A handler or service no longer checks what the packet has checked (null, length, count); it still checks what only the world knows (ownership, reach, an enum value outside the enum, a sum). `c2s-bounds.v1.txt` is the third golden file, with a test that runs every bound at its maximum, one above and null. Find out what the dispatcher answers when `Validate` says no, and make sure the client's waiting request ends with a refusal the player can read and does not wait for its timeout; test it over a real connection.
- **D7, rows (part 4).** Arrays in step become one array of a row type (`MailLetterWire` with its `ItemStackWire[]`). One `ItemStackWire` serves mail, auctions, trade, chests, traders and the inventory where the fields are the same. Flags in a byte become `bool` or a flags enum, a byte with an enum's meaning becomes the enum, a time is `...AtUnixMs`. Columns stay only where the packet goes out on the tick or in bulk and a test holds its allocation or size (`EntityDeltaBatch`, `MapChunkDelta`, `PartyVitals` and what else you find): a list in the guard names each with its reason. Measure size and allocation of the five largest lists before and after. A new guard, `ContractUsageTests`, says that every field of an S2C packet or row is read by client code and every field of a C2S packet by server code; a field nobody reads goes. Extend `tools/audit/WireAudit` instead if it already does this.
- **D8, verbs (part 5).** A C2S packet with an action enum becomes one packet per verb with exactly the fields that verb needs: `GuildCommand` → `FoundGuild`, `InviteToGuild`, `LeaveGuild`, `KickGuildMember`, ... The action enum goes, unless the world's own command uses it, and then it lives with the world, not on the wire. Each verb has its handler method, its own line in `OpcodeTable.txt` and an answer. The budget of a player does not grow by the split: the limits of the verbs together stay near that of the packet they replace, or share one group if the package offers it; say which. A packet whose "action" is a value (a point kind, a crop, a rest mode) is no verb and stays. Two packets with the same fields and the same handling on both sides (`AcceptDuel`, `DeclineDuel`) may be one with a `bool`. Where 5 grows over some 200 files, ask the coordinator to divide it by module.

## Tasks

1. Part 1. Write ADR-190 first: the table above in short, D1 to D8, what it amends. Then move with a script (`git mv`, namespace, usings, solution files), build, and only then change numbers. No field, order, enum value or name changes in this part, so the golden files of part 1 hold the wire as it was, with new numbers and namespaces. In the pull request give the map old → new of namespaces, so that others at work can follow; put it in a file of the scratch folder too and send its path with your report.
2. Part 2, by script again, with the map of names in the pull request.
3. Parts 3 to 5 as decided, each with its golden files changed in the same commit as the packet.
4. In every part: bring the documents and the three skills to what is true then (`python3 -I tools/audit/stale_doc_refs.py --instructions`). `carbon-packets` gets the rules of D1 to D8 in as few lines as they need.

## Constraints

- No behaviour of the game changes, but for a request that was cut or ignored and is now refused by its bound.
- `WireProtocol.Version` stays as ADR-073 set it.
- Usings are written out; no global using, no alias, no type forwarding and no old name kept beside a new one.
- Rows allocate; the tick, the dispatch and the frame do not (ADR-043, the allocation tests). Every packet sent is leased, and a leased packet has every field set.
- History of a moved file is kept: the move and the edits that change much of the file are separate commits.
- Domain-driven design, SOLID and one responsibility per class (ADR-111). Zero warnings, no suppression, no new package. Native AOT stays free of warnings.
- Your part may be overtaken by a pull request that adds a packet or a using. Merge `origin/master` often, and once more just before the last push.

## Definition of done

- The table in Context holds the left column for carbon, and a guard keeps each line of it.
- The five pull requests are merged, ADR-190 is accepted and describes what stands.
- `git grep -nE "Carbon\.Contracts\.[A-Za-z]+\.(C2S|S2C)"` finds nothing after part 1.

## Verification

- `dotnet test tests/Carbon.Contracts.Tests.slnx -c Release`, the suites of the layers touched, `tests/Carbon.Architecture.Tests.slnx`, and `tools/ci/verify.sh --merge-master` once at the end of each part.
- Part 1 and 2: prove that nothing but numbers and names changed: compare the manifests of the state before and after with the two maps applied, and give the result.
- The end-to-end tests that connect a client to a server pass in every part.

## Out of scope

- New features, new fields, a change of the handshake, encryption, sessions or limits of connections.
- Splitting services in `server/` or `engine/` beyond what a changed packet needs.
- The order of `docs/` (346) and the looks of `desktop/` (340, 347).

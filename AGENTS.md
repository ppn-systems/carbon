# Carbon — instructions for agents

Carbon is a multiplayer RPG: a dedicated server (.NET 10, Native AOT) that owns the world, a desktop client (Silk.NET, OpenGL), and an engine both share. Networking, handshake and packet serialization come from the Nalix packages, whose source is not in this repository.

This file is loaded in every session. It holds the rules the code cannot tell you and says which skill to read for which work. For everything else the code, the tests and CI are the truth. If an instruction disagrees with them, follow the code and correct the instruction in the same PR. This does not apply to the core rules below or to accepted ADRs: when code breaks one of those, the code is wrong. Report it.

## Directory map

```
carbon/
├── contracts/    # Wire packets, opcodes and shared enums, one project per module
├── engine/       # Simulation shared by server and client: ECS, physics, maps, combat, items, economy
├── server/       # Authoritative world, packet handlers, persistence, host process
├── graphics/     # Client-only, game-agnostic rendering, windowing and audio (Carbon.Graphics.*)
├── app/          # The client: screens, menus, input, HUD, rendering, audio, session with the server
├── desktop/      # The PC executable: start, command line, window, console, local server
├── resources/    # Gameplay config, localization, maps, vector art, audio
├── tests/        # xUnit suites per layer and the architecture guards
├── tools/        # CI gate, audits, balance simulation, benchmarks, screenshots, mod tool
├── docs/         # Gameplay documents, ADRs, execution prompts, archive
├── deploy/       # Dockerfile and compose file for the server
├── library/      # Prebuilt assemblies, read-only
├── examples/     # Sample mods
├── script/       # PowerShell launchers for server and client
├── analyzer/     # Placeholder, no projects yet
└── wasm/         # Placeholder for a browser client, no code yet
```

## Core rules

Tests and ADRs cite these numbers.

1. **Never commit to `master`.** Work on a branch and deliver through a pull request, one concern each.
2. **Zero warnings.** Warnings are errors, and analyzers run in the build. Fix the cause; do not suppress it.
3. **Layer boundaries.**
   - `contracts/` depends on nothing.
   - `engine/` depends only on `contracts/`.
   - `graphics/` depends only on `contracts/` and `engine/`, and `server/` never references it.
   - `server/` consumes `contracts/` and `engine/`.
   - `app/` consumes `contracts/`, `engine/` and `graphics/`, and `server/` never references it.
   - `desktop/` and `wasm/` consume `contracts/`, `engine/`, `graphics/` and `app/`.
4. **No allocations on hot paths.** The world tick, packet dispatch and the client frame do not allocate in steady state. Every packet sent is leased from `PacketFactory<T>.Acquire()` (ADR-043).
5. **No blind architecture changes.** A new dependency, a change to the data stores, a new layer edge or a wire protocol change needs an ADR in `docs/adr/` first.
6. **Names say what things are.** Namespace equals project root plus folder path; no `Manager`, `Helper` or `Util` types; camelCase JSON, lower_snake ids. Details are in `csharp-style`.
7. **No speculative code.** Implement what was asked, edit surgically, and verify with tests.
8. **The server is authoritative.** The client sends intent and shows results. World state changes only on the tick, gameplay rolls never use the public world seed (ADR-026), and server-only data such as drop rates never reaches a client.

## Build and test

- Run one `dotnet` command at a time, in Release. All projects write to one shared `artifacts/` tree, so parallel runs corrupt each other.
- In a cloud session `dotnet` may be at `~/.dotnet` and not on `PATH`.

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

- GitHub CI proves a change: it runs every suite, the analyzers and Debug on the pull request. Locally run only what you need to work: the test classes your change touches, and that solution once before the pull request, since most repository rules fail there and the message names the remedy. The steps are in `review-gates`.
- A PR that touches only `docs/` or `*.md` starts no CI run: run that solution by hand. For changes to this file or a skill, run `python3 -I tools/audit/stale_doc_refs.py --instructions`.

## Before you report work as done

- Every command you report was run in this session, and you give its result. Say what the environment could not run.
- A test you added fails when your change is reverted.
- The diff holds only the task's files, and no secret.

## Skills

Skills are in `.claude/skills/<name>/SKILL.md`. Read the ones whose row matches before you start that work; they hold the rules no test enforces.

| Work | Skill |
| :--- | :--- |
| Finding code, choosing the project for new code, persistence and schema changes | `carbon-repo-navigation` |
| Any C# edit: conventions, naming, packages, new projects | `csharp-style` |
| A packet, opcode or anything under `contracts/` | `carbon-packets` |
| A packet handler, world command, reply or push | `carbon-handlers` |
| Transports, sessions, reconnect, limits, client session code | `carbon-network` |
| Components, systems, world generation, gameplay config, rendering | `carbon-engine-ecs` |
| Hot paths, allocation budgets, benchmarks, Native AOT | `performance-aot` |
| Writing, changing or running tests; guards and allowlists | `testing-style` |
| Documentation and ADRs | `carbon-docs-style` |
| Before a commit, push or PR; red CI | `review-gates` |
| Checking whether something is forbidden | `do-not-do` |
| Avoiding overcomplication and hidden assumptions | `karpathy-guidelines` |
| A small fix without a prompt ("sửa luôn") | `direct-fix` |
| Writing a numbered prompt | `prompt-author` |
| Executing a numbered prompt | `prompt-execute` |
| Reviewing a prompt's PR | `prompt-review` |
| Coordinating executor and reviewer sessions | `prompt-orchestrate` |
| Editing this file or a skill | `agent-instructions` |

# Contributing to Carbon

Thank you for considering contributing to **Carbon**! Whether you are fixing a bug, implementing a gameplay system, creating pixel art or audio assets, improving localization, or playtesting, every contribution helps shape the world.

---

## Table of Contents

- [Development Environment](#development-environment)
- [How to Contribute](#how-to-contribute)
- [Commit Convention](#commit-convention)
- [Coding Standards & Architecture](#coding-standards--architecture)
- [Pull Request Process](#pull-request-process)
- [CI Quality Gates](#ci-quality-gates)
- [Issue Reporting](#issue-reporting)
- [Community](#community)

---

## Development Environment

### Prerequisites

| Tool | Version |
| :--- | :--- |
| [.NET SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | The version in [`global.json`](global.json), or a later feature band |
| IDE | [Visual Studio](https://visualstudio.microsoft.com/) / [VS Code](https://code.visualstudio.com/) / [Rider](https://www.jetbrains.com/rider/) |
| [Git](https://git-scm.com/) | Latest |

### Getting Started

1. **Fork** the repository on GitHub.

2. **Clone** your fork locally:

   ```bash
   git clone https://github.com/<your-username>/carbon.git
   cd carbon
   ```

3. **Add upstream** remote:

   ```bash
   git remote add upstream https://github.com/ppn-systems/carbon.git
   ```

4. **Create a branch** for your work (never commit directly to `master`):

   ```bash
   git checkout -b feature/your-feature-name
   ```

5. **Build and test** the solution to verify everything compiles cleanly:

   ```bash
   dotnet build Carbon.slnx -c Release
   dotnet test Carbon.slnx -c Release
   ```

6. **Run locally** (optional):

   ```bash
   # Terminal 1 — Dedicated server
   dotnet run --project server/Carbon.Host -c Release

   # Terminal 2 — Desktop client (connects to localhost by default)
   dotnet run --project desktop/Carbon.Desktop -c Release
   ```

---

## How to Contribute

### Workflow

1. Sync with upstream: `git pull upstream master`
2. Create a feature or fix branch (`feature/<name>` or `fix/<name>`).
3. Make your changes and verify with `dotnet build` / `dotnet test`.
4. Commit with a [conventional message](#commit-convention).
5. Push to your fork and open a Pull Request against `master`.

### Types of Contributions

| Type | Examples |
| :--- | :--- |
| **Gameplay & Engine** | New monsters, combat mechanics, crafting recipes, survival systems, WASM client |
| **Bug Fixes** | Simulation fixes, desyncs, rendering glitches, UI bugs |
| **Art & Audio** | Vector art, animations, VFX, sound effects (`resources/`) |
| **Localization** | English / Vietnamese translations and text polish (`resources/`) |
| **Tests** | Unit tests, deterministic simulation tick tests, architecture guards (`tests/`) |
| **Documentation** | Guides, protocol docs, ADRs (`docs/`) |

---

## Commit Convention

We follow the [Conventional Commits](https://www.conventionalcommits.org/) specification.

### Format

```text
<type>(optional-scope): <short description>

[optional body]

[optional footer]
```

### Commit Types

| Type | Purpose |
| :--- | :--- |
| `feat` | A new feature or gameplay addition |
| `fix` | A bug fix |
| `refactor` | Code change without changing behavior |
| `perf` | Performance or allocation optimization |
| `docs` | Documentation only |
| `test` | Adding or updating tests |
| `build` | Build system or dependencies |
| `ci` | CI/CD pipeline changes |
| `chore` | Maintenance tasks |
| `style` | Formatting or non-functional cleanup |
| `revert` | Revert a previous commit |

### Examples

```text
feat(combat): add frostbite slow decay on warm campfires
fix(world): prevent ore veins from spawning inside village doors
docs(readme): add Vietnamese translation and item catalog page 4
test(engine): add deterministic tick coverage for stamina regeneration
```

---

## Coding Standards & Architecture

Carbon enforces strict compile-time and test-time rules so the codebase stays fast and maintainable. Full agent/contributor rules are documented in [`AGENTS.md`](AGENTS.md) and [`ARCHITECTURE.md`](ARCHITECTURE.md).

### Core Rules

- **Zero Warning Policy**: All projects compile with `TreatWarningsAsErrors`. Fix all warnings before pushing.
- **Layer Boundaries** (enforced by architecture tests):
  - `contracts/` depends on nothing.
  - `engine/` depends **only** on `contracts/`.
  - `graphics/` depends **only** on `contracts/` and `engine/` (never referenced by `server/`).
  - `server/` consumes `contracts/` and `engine/`.
  - `app/` consumes `contracts/`, `engine/`, and `graphics/` (never referenced by `server/`).
  - `desktop/` and `wasm/` consume `contracts/`, `engine/`, `graphics/`, and `app/`.
- **Zero-Allocation Hot Paths**: Tick loops and packet dispatching must avoid heap allocations (`struct` components, `Span<T>`, pooled packets via `PacketFactory<T>.Acquire()`).
- **Naming Conventions** (enforced by `NamingConventionTests`):
  - Namespace matches `<ProjectRoot>.<FolderPath>`.
  - Avoid generic `*Manager`, `*Helper`, `*Utils` names.
  - Interfaces start with `I`; task-returning methods end with `Async`.
  - JSON properties use `camelCase`; IDs use `lower_snake_case`.
- **Architecture Changes**: Breaking wire protocol changes, new frameworks, or database shifts require an Architecture Decision Record (ADR) in `docs/adr/`.
- **Formatting**: Follow [`.editorconfig`](.editorconfig) (4 spaces, file-scoped namespaces, nullable enabled).

---

## Pull Request Process

1. Keep PRs focused on a single feature, fix, or asset batch.
2. Ensure `dotnet build Carbon.slnx -c Release` succeeds with **0 warnings and 0 errors**.
3. Ensure `dotnet test Carbon.slnx -c Release` passes all tests.
4. Update documentation or localization if your change affects player-facing behavior.
5. A maintainer will review your PR and merge it into `master` once approved.

---

## CI Quality Gates

Pull requests to `master` are validated by the CI workflow (`.github/workflows/ci.yml`):

| Job | Description |
| :--- | :--- |
| **Build once** | The layer and test solutions in `Release` with `TreatWarningsAsErrors`, without analyzers, for the test jobs |
| **Build Debug host** | `Carbon.Host` in `Debug`, in parallel with **Build once** so `smoke` starts without waiting for client or test builds |
| **Test Debug build** | `Carbon.Desktop` in `Debug` and the `Debug` override tests, in parallel with **Build once** |
| **Lint workflow YAML** | The workflow files under `.github/` |
| **Analyze** | Every layer and test solution in `Release` with the analyzers, split across parallel `core` and `client` jobs |
| **Test fast suites** | Contracts, engine core, graphics, server configuration and `tests/Carbon.LoadBots.Tests.slnx`, one after another; the job names each suite that failed |
| **Test architecture** | The repository architecture and living-document guards (`tests/Carbon.Architecture.Tests.slnx`) |
| **Test engine** | The map suite split across two `test-engine-maps` shards (with the rest of `tests/Carbon.Engine.Tests.slnx` in **Test fast suites**) |
| **Test desktop** | The desktop suite split across three jobs of several processes |
| **Test two live clients** | Two live clients over loopback on a quiet runner |
| **Test server** | The server suite in five jobs of several processes |
| **Test PostgreSQL stores** | The PostgreSQL cases of the store tests |
| **Debug build and drawn frame** | The headless scenes of `tools/screenshots/smoke.sh` against the `Debug` server across two shards |
| **Build the server image** | `deploy/Dockerfile.host`, started with `--verify-boot` |
| **CI OK** | The one verdict of all of the above |

A job runs only when the changed paths need it (`tools/ci/scope.py`), on a pull request and on a push to `master` alike. Every suite runs once a day, on a manual run, and whenever the changes cannot be told. A push to `master` skips the tests when a green run already verified the same tree.

---

## Issue Reporting

When opening an issue, please include:

1. A clear, descriptive title.
2. Steps to reproduce (for bugs) or gameplay context (for feature proposals).
3. Expected vs. actual behavior.
4. Environment details (OS, .NET SDK version).
5. Relevant logs or screenshots.

---

## Community

- [GitHub Issues](https://github.com/ppn-systems/carbon/issues)
- [GitHub Discussions](https://github.com/ppn-systems/carbon/discussions)

---

<p align="center">
  ❤️ Thank you for contributing to Carbon!
</p>

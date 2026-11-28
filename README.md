# Carbon

Carbon is a high-performance, modular C# / .NET MMORPG engine and server-client framework designed for low latency, cross-platform gameplay (Desktop & WebAssembly).

## Project Structure

```
carbon/
├── analyzer/     # Roslyn analyzers & source generators (planned, empty)
├── contracts/    # Shared networking protocols, DTOs, opcodes (Carbon.Contracts.*)
├── deploy/       # Dockerfiles and compose setup for dedicated server deployment
├── desktop/      # Cross-platform desktop client runner (Carbon.Desktop)
├── docs/         # Architecture specifications, ADRs, audits, and system design
├── engine/       # Core simulation & gameplay framework (Primitives, Physics, Data, Maps, Simulation, Items, Combat, Creatures, AI, Prediction, Survival, Economy)
├── graphics/     # Client-only 2.5D rendering modules (Carbon.Graphics.*: OpenGL, batching, fonts, scenes, UI)
├── library/      # Pre-built managed assemblies and dependencies
├── resources/    # Game configurations, schemas, maps, vector art (.cvg.json), and localization
├── server/       # Dedicated game server, gateway multiplexer, persistence, world simulation, and auth
├── tests/        # xUnit test suites across all layers and Roslyn architecture guards
├── tools/        # Asset, audit, and CI verification scripts
└── wasm/         # WebAssembly client target for browser execution (planned, empty)
```

## Getting Started

**Prerequisites:** .NET SDK 10.0.402 or a later 10.0 feature band (see `global.json`).

Build and test the entire workspace:

```bash
dotnet build Carbon.slnx -c Release
dotnet test Carbon.slnx -c Release
```

Or build and test individual layers:

```bash
dotnet build contracts/Carbon.Contracts.slnx -c Release
dotnet build engine/Carbon.Engine.slnx -c Release
dotnet build graphics/Carbon.Graphics.slnx -c Release
dotnet build server/Carbon.Host.slnx -c Release
dotnet build server/Carbon.Server.slnx -c Release
dotnet build desktop/Carbon.Desktop.slnx -c Release

dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Server.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
```

Run the native desktop sandbox viewer:

```bash
dotnet run --project desktop/Carbon.Desktop -c Release
```

The build treats warnings as errors (`TreatWarningsAsErrors`). CI (`.github/workflows/ci.yml`) builds all layers and runs all test suites on every pull request.

> **Current Status:** `contracts/`, `engine/`, `graphics/`, `server/`, `desktop/`, `resources/`, and `deploy/` are implemented. `analyzer/` and `wasm/` are planned targets.

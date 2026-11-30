# Carbon Codebase Audit — Round 1 (Nov 2026)

- **Baseline**: `6d6dfac` (79k lines C#, 31 product projects, 15 test projects); status updated at `ec35f41`.
- **Guards**: Enforced in `tests/architecture/Carbon.Architecture.Tests` (`LayerDependencyTests`, `ServerAuthorityTests`, `EngineDesignTests`, `NamingConventionTests`).

## Summary & Status

- **Layer boundaries**: Compliant across all `.csproj` references (minor debt: `LB-1` unused `Carbon.AI`/`Carbon.Combat` refs in `Carbon.Desktop.Networking`, `LB-3` `MapChunkDelta` in `IWorldMapService`).
- **Fixed since `6d6dfac`**:
  - `TS-1` (tick-queued handlers via ADR-017), `TS-2` (client main-thread inbox), `TS-3` (in-flight save visibility).
  - `SA-8` (harvest cooldown & LoS), `SA-9` (structure ownership & permissions), `SA-10` (chunk request radius), `SA-13` (server-secret RNG via ADR-026).
  - `SOLID-1` (`AuthoritativeWorld` split into 14 services), `ECS-2`/`ECS-3` (CC flags + ADR-044 pooled attachments), `SEC-1`/`SEC-2` (auth throttling + off-thread hashing).
- **Remaining open debt**:
  - `SA-1..SA-7` (desktop allowlisted uses of engine balance tables in `ServerAuthorityTests` — migrate to `IGameConfigSource` / synced configs).
  - `HP-1` / `HP-2` (per-send `Task` in `WorldOutboundSink`, full record build on dirty mark).

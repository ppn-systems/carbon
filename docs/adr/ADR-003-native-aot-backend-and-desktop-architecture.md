# ADR-003: Kiến trúc Backend Native AOT thuần DB & Desktop Client phân tầng

- **Date**: 2026-11-26
- **Status**: Accepted
- **Scope**: `contracts/`, `server/`, `desktop/`, `tests/`

## Context

Sau khi hoàn thiện `engine/` và WorldGen v12 (ADR-002), dự án cần một Dedicated Server chạy `Native AOT` không phụ thuộc EF Core/reflection, đồng thời tách `desktop/` khỏi một file `Program.cs` đơn lẻ để hỗ trợ cả offline lẫn `Nalix.SDK` multiplayer.

## Decision

- **5 tầng trong `server/Carbon.Host.slnx`** (không dùng tên `Carbon.Server`):
  - `Carbon.Abstractions`: interfaces persistence (`IAccountStore`, `ICharacterStore`, `IChunkDeltaStore`), `IAuthoritativeWorld`, `IWorldOutboundSink`; chỉ phụ thuộc `Carbon.Contracts.*` và `Carbon.Engine`.
  - `Carbon.Application`: `AuthService`, `SpatialAoiTracker`, `AuthoritativeWorld` (Fixed-Tick & deferred delta persistence); chỉ phụ thuộc `Carbon.Abstractions`.
  - `Carbon.Infrastructure`: DB thuần ADO.NET (`Postgres` & `Sqlite`), `Pbkdf2PasswordHasher`, SQL migrator nhúng; phụ thuộc `Carbon.Abstractions`, `Npgsql`, `Microsoft.Data.Sqlite`.
  - `Carbon.Handlers`: stateless packet handlers (`IdentityHandlers`, `MapHandlers`, `EntityHandlers`, `ItemHandlers`); tuyệt đối không phụ thuộc `Carbon.Infrastructure`.
  - `Carbon.Host`: composition root (`Program.cs`, `Startup.cs`), `PeriodicTimer` world tick runner, outbound sink, bật `PublishAot=true`.
- **Dual Pure Native AOT Database (Zero EF Core):**
  - `CARBON_DB_PROVIDER=postgres`: `NpgsqlSlimDataSourceBuilder`, SQL tham số hóa `const string`, `NpgsqlBatch` (`ON CONFLICT DO UPDATE`), đọc theo ordinal.
  - `CARBON_DB_PROVIDER=sqlite` (mặc định local/test): `Microsoft.Data.Sqlite` chế độ `WAL` và `SqliteSchemaMigrator` (`schema_migrations`).
- **Tách `desktop/` thành 4 projects:** `Carbon.Desktop.Abstractions` (không phụ thuộc OpenGL/Silk.NET), `Carbon.Desktop.Networking` (`MultiplayerSession`), `Carbon.Desktop.Rendering` (OpenGL 2.5D: `ChunkTerrainRenderer`, `Atmosphere`, `WorldSceneRenderer`, `CameraRig2D`), và `Carbon.Desktop` (`WorldGameplayScene`).

## Wire & Config

| Contract Assembly | OpCode Band | Scope |
| :--- | :--- | :--- |
| `Carbon.Contracts.Common` | `0x00F0–0x00FF` | `OpStatus`, `MutationResult`, `SharedOpCode` |
| `Carbon.Contracts.Identity` | `0x0100–0x01FF` | Auth, character roster/select, `CharacterEnterWorld` |
| `Carbon.Contracts.Maps` | `0x1100–0x11FF` | Map requests, `MapChunkDelta`, AoI pushes |
| `Carbon.Contracts.Entities` | `0x1200–0x12FF` | Move/attack inputs, spawn/despawn, `EntityDeltaBatch`, `CombatHit` |
| `Carbon.Contracts.Items` | `0x4000–0x40FF` | Inventory sync/mutations, hotbar, crafting |

- Tất cả contract assembly bật `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>` và tham chiếu `Nalix.Abstractions` + `Nalix.Codec`. Bảo vệ ranh giới bằng `ProtocolContractGuardTests` và `ServerLayerArchitectureTests`.

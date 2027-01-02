# ADR-003: Kiến trúc Backend Native AOT thuần DB & Desktop Client phân tầng

- **Date**: 2026-11-26
- **Status**: Accepted
- **Scope**: `contracts/`, `server/`, `desktop/`, `tests/`
- **Amended by**: [ADR-221](ADR-221-the-app-apart-from-the-machine.md), which moves the client's libraries to `app/`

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

## Addendum (2026-12-07) — Phân tách `desktop/` thành 8 project DAG + tách công cụ chụp ảnh

Để tránh `Carbon.Desktop.Rendering` phình thành monolith (>51k LOC) và loại bỏ code công cụ chụp ảnh/showcase khỏi `Carbon.exe` phát hành, tầng `desktop/` (giữ nguyên prefix `Carbon.Desktop.*`) được tách thành DAG 8 project một chiều (bảo vệ bởi `LayerDependencyTests.DesktopProjects_ShouldRespectIntraLayerDirectionAndGraphicsBoundary`):

- `Carbon.Desktop.Abstractions`: state, DTO, contracts (bao gồm config & audio contracts dùng chung); graphics-free.
- `Carbon.Desktop.Networking`: `MultiplayerSession`, `Nalix.SDK`, replication & singleplayer sidecar; graphics-free.
- `Carbon.Desktop.Audio`: `GameAudio`, `WorldSoundDirector`, `AudioCueIds`; chỉ phụ thuộc `Abstractions` + `Carbon.Graphics.Audio`.
- `Carbon.Desktop.VectorArt`: toàn bộ `.cvg` loader, compiler, rig/prop/biome/item vector renderers; chỉ phụ thuộc `Abstractions`.
- `Carbon.Desktop.Ui`: `UiSkin/`, `Fonts/`, và shared `Menu/Widgets`, `Menu/Forms`, `Menu/Server`.
- `Carbon.Desktop.Rendering`: world 2.5D, `Atmospherics/`, `Effects/`, `Feedback/`, `PostProcessing/`, `Camera/`, `Overlays/`, `Water/`.
- `Carbon.Desktop.Hud`: in-game `HudOverlayRenderer` & toàn bộ HUD widgets/modals (`Inventory/`, `Crafting/`, `Character/`, `Minimap/`, `Chat/`, `Social/`, `Trade/`, `Repair/`, `Smelting/`, `Water/`).
- `Carbon.Desktop`: composition root (`Program`, `DesktopApplication`), `Scenes/`, `Gameplay/`, `Input/`, `Diagnostics/`, `MenuFlow`/`Backdrop`, và interface `CaptureHooks/` (`ICaptureSession`) không phụ thuộc tool.
- Công cụ vệ tinh [`tools/screenshots/Carbon.ScreenshotTool`](../../tools/screenshots/Carbon.ScreenshotTool/Carbon.ScreenshotTool.csproj) đảm nhiệm cả `--showcase` (`filmstrip.sh`) và automated in-game capture (`capture.sh`).

## Ghi chú (2027-01-02) — Đồng hồ tick không còn dùng `PeriodicTimer`

`PeriodicTimer` cắt chu kỳ 1/30 s còn 33 ms (đo được 30,30 tick/s), không bù tick bị mất và chạy tiếp trên thread pool dùng chung. `WorldTickRunner` nay:

- đặt hạn tick n tại start + n/rate trên đồng hồ đơn điệu của `TimeProvider`;
- chạy vòng lặp trên một thread riêng, chờ bằng wait handle của token dừng nên không cần thread pool;
- sau một lần khựng, chạy bù tối đa 5 tick, bỏ phần còn lại và đếm vào `TickReport.Lost`; world đang tạm dừng không tích nợ.

Chạy bù không phát lại input: tick đầu nhận mọi input đang chờ, các tick sau để thân vật trôi tiếp, nên client vẫn có thể bị chỉnh vị trí sau một lần khựng. Trên Windows từng tick có thể lệch theo độ phân giải timer của hệ điều hành, tốc độ trung bình vẫn đúng.

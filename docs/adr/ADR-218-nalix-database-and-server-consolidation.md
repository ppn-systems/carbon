# ADR-218: Nalix.Database 14.4.6 và tinh gọn tầng Server

- **Date**: 2026-12-30
- **Status**: Accepted
- **Scope**: `server`, `desktop`, `deploy`, `tests`, `tools`, `docs`
- **Amends**: [ADR-003](ADR-003-native-aot-backend-and-desktop-architecture.md), [ADR-119](ADR-119-no-readers-for-old-data.md), [ADR-167](ADR-167-one-schema-text-for-both-databases.md), [ADR-175](ADR-175-what-a-server-keeps-and-how-it-ends.md)

## Context

Sau [ADR-167](ADR-167-one-schema-text-for-both-databases.md), tầng persistence vẫn phải gánh đồng thời hai hệ cơ sở dữ liệu SQLite và PostgreSQL qua ADO.NET (`Microsoft.Data.Sqlite`, `SQLitePCLRaw.bundle_e_sqlite3`, `Npgsql`), tầng `IMemoryCache` đọc-ghi, cơ chế khóa thao tác và hỏi lại kết quả qua mạng (`SqlCommitStore`, `LostAnswerCommit`, `mail_boxes`, `mail_operations`, các cột `*_op`), 28 `I*Store` interface, 25 `Sql*Store` class, và 14 `InMemory*Store` test doubles. Đồng thời `server/Carbon.Infrastructure` và `server/Carbon.Infrastructure.Config` chỉ phục vụ duy nhất `Carbon.Host`, khiến cấu hình và khởi động bị phân tán qua ba project.

Hệ sinh thái Nalix đã phát hành `Nalix.Database` và `Nalix.Database.Abstractions` (`14.4.6`) hỗ trợ Native AOT, source-generated row codecs/indexes, MVCC snapshot, group-commit WAL trên `DatabasePartition`, và LZ4 checkpoint snapshot.

## Decision

- **D1 — Thay toàn bộ SQLite + PostgreSQL + MemoryCache bằng `Nalix.Database 14.4.6`.**
  - Nâng toàn bộ gói `Nalix.*` lên `14.4.6` và thêm `Nalix.Database` + `Nalix.Database.Abstractions` (`14.4.6`).
  - Xóa `Npgsql`, `Microsoft.Data.Sqlite`, `SQLitePCLRaw.bundle_e_sqlite3`, `Microsoft.Extensions.Caching.Memory` và enum `DatabaseProvider`.
  - Không hỗ trợ đọc dữ liệu SQLite/PostgreSQL cũ ([ADR-119](ADR-119-no-readers-for-old-data.md)).

- **D2 — `CarbonDatabase` đặt trực tiếp trong `Carbon.Application/Data/`.**
  - Thay toàn bộ 28 `I*Store`, 25 `Sql*Store`, 14 `InMemory*Store`, `Persistence/Caching/*`, `SqlCommitStore`, `LostAnswerCommit`, `mail_boxes`, `mail_operations` và các cột `*_op` bằng `CarbonDatabase` (`CarbonDatabaseContext` + 29 `internal partial struct` `[Table]` đặt theo domain tại `Data/Tables/<Domain>/<Entity>.cs` + 25 concrete stores tại `Data/Stores/<Domain>/<Entity>Store.cs` + `DatabasePartition`).
  - Unit test dùng trực tiếp `CarbonDatabase.CreateInMemory()` (`UseVolatileMemory()`), không viết test double giả lập store.
  - Ranh giới off-tick vẫn giữ nguyên: world tick không ghi đĩa trực tiếp; mọi ghi đều đi qua `DatabasePartition` / background flusher.

- **D3 — Một biến cấu hình thư mục dữ liệu `CARBON_DB_DIR`.**
  - Bỏ `CARBON_DB_PROVIDER` và `CARBON_DB_CONNECTION`. Dùng `CARBON_DB_DIR` (mặc định `carbon_db`, trong Docker là `/data/db`).
  - Singleplayer lưu mỗi thế giới thành `<worldDir>/world.ini`, `<worldDir>/world.lock`, và thư mục `<worldDir>/db/`.

- **D4 — Online backup bằng `CreateSnapshot` và từ chối thư mục sai bằng `DatabaseGuard`.**
  - `DatabaseBackup` gọi `DatabaseDataSource.CreateSnapshot(pruneWalSegments: true)` và chép nguyên tử file snapshot LZ4 thành `carbon-backup-<UTC>.snap` (chạy đồng nhất trên cả dedicated Docker lẫn local host).
  - `DatabaseGuard` từ chối thư mục lạ (có file nhưng không phải `Nalix.Database`) hoặc khác `SchemaVersion` với exit code 4 (`SchemaVersionException`), không ghi đè hay sửa bất kỳ byte nào.

- **D5 — Gom `Carbon.Infrastructure` và `Carbon.Infrastructure.Config` vào `Carbon.Host`.**
  - Tầng `server/` còn 4 project: `Carbon.Abstractions`, `Carbon.Application`, `Carbon.Handlers`, `Carbon.Host`.
  - Trong `Carbon.Host`: `Launch/` (từ `Carbon.Infrastructure/Configuration` + `OperationsOptions`), `Configuration/` (`GameConfigStore`, `Snapshots/`, `Streaming/`, `Reload/`), `Modding/` (`ModAsset*`), `Security/` (`Pbkdf2PasswordHasher`).
  - Gộp `tests/server/Carbon.Infrastructure.Config.Tests` vào `tests/server/Carbon.Host.Tests/Configuration/`, và xóa `server/Carbon.Server.slnx`, `tests/Carbon.Server.Tests.slnx`, `tools/ci/postgres_tests.py`.

## Alternatives considered

- **Giữ SQLite + PostgreSQL và thêm `DatabaseProvider.Nalix` chạy song song.** Bỏ: tiếp tục phải bảo trì toàn bộ tầng SQL, caching và hai bộ store.
- **Giữ 28 `I*Store` làm lớp bọc quanh `Nalix.Database`.** Bỏ: giữ lại hàng nghìn dòng boilerplate và test doubles không cần thiết khi `Nalix.Database` đã có `UseVolatileMemory()`.

## Consequences

- Không tương thích ngược với file `world.db`, `carbon_world.db` hay database PostgreSQL của các bản trước.
- Bỏ hoàn toàn container `postgres` và `postgres-backup` khỏi `deploy/docker-compose.yml` và job `test-postgres` khỏi CI.
- Mọi layer ngoài `server/` (`contracts/`, `engine/`, `graphics/`, `desktop/`) tiếp tục không tham chiếu `Nalix.Database`.

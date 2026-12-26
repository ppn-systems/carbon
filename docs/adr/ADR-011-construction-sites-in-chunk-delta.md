# ADR-011: Construction sites và quyền sở hữu công trình trong chunk delta

- **Date**: 2026-11-26
- **Status**: Accepted
- **Scope**: `contracts/Carbon.Contracts.Maps`, `engine/Carbon.Maps`, `server/`, `desktop/`

## Context

Xây dựng theo blueprint/frame (`docs/world/building.md`) cần lưu blueprint/frame đang xây dở, owner để kiểm tra quyền deconstruct, anchor offset cho công trình nhiều ô, và sàn bên dưới đồ đạc. Theo ADR-001 D2, `ChunkDelta` (`engine/Carbon.Maps/Streaming/ChunkDelta.cs`) là đơn vị duy nhất cho persist và sync nên phải chứa các trạng thái này.

## Decision

- **D1 — `ChunkDelta` format v3:** Sau `Structures` thêm hai section sắp theo local index (writer ghi v3; reader vẫn đọc v1/v2):
  - `Sites` (theo anchor tile): type, rotation, stage, width, height, owner (`ulong`), work done, và vật liệu đã giao.
  - `StructureRecords` (theo từng ô): owner, offset tới anchor, rotation, sàn bên dưới.
- **D2 / D2b — `MapChunkDelta` & `MapStructurePlace`:** `MapChunkDelta` thêm mảng song song `Site*` và `Record*` ở `SerializeOrder` 18–29 (không gửi vật liệu đã giao); `MapStructurePlace` thêm `Rotation` (`byte`, `SerializeOrder(3)`).
- **D3 — `ConstructionLedger` (`engine/Carbon.Maps/Building/Construction/ConstructionLedger.cs`):** Giữ sites/records trong RAM và ghi vào `ChunkDelta` qua callback từ `ChunkWorld2D` (`ApplyChunk` khi `ImportDelta`).
- **D4 — Enum wire:** Giữ dạng `byte`; thêm `StructureType` 9–15 và `StructureCategory.Furniture = 6`.

## Wire & Config

- **D3b — Push `MapConstructionChanged` (S2C `0x1133`, AoI broadcast):** `TileX`, `TileY`, `StructureType`, `Rotation`, `Stage` (`ConstructionStage` 1 Blueprint, 2 Frame, 3 Complete, 4 Removed), `Size` (`width | (height << 4)`), `Progress` (`[0, 1]`), `IsDeconstruction`. Server gửi khi đặt blueprint, đổi stage, mỗi bước 10% tiến độ, và khi xóa/hoàn thành; client lưu tạm vào `ConstructionMarkerBook` + `ConstructionLedger` để preview đặt công trình.

> 2026-12-26: `ConstructionLedger` tách thành `SiteBook` và `RecordBook` (`engine/Carbon.Maps/Building/Construction/`), `ImportDelta` gọi `ChunkBuildingImport`; đọc D3 và D3b theo tên mới.

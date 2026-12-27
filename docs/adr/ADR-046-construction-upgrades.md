# ADR-046: Nâng cấp hệ thống xây dựng theo từng giai đoạn (Phases 1–3)

- **Status**: Accepted
- **Amended by**: [ADR-125](ADR-125-sprinklers-and-bedroom-rest.md) — the bedroom bonus is a rest bonus (D4); [ADR-136](ADR-136-what-a-player-builds-stays-theirs.md) — who may modify a structure; [ADR-192](ADR-192-a-floor-under-what-stands.md) — a floor under what stands
- **Supersedes / Extends**: [ADR-011](ADR-011-construction-sites-in-chunk-delta.md), [ADR-025](ADR-025-villages-from-real-structures-and-trader-npcs.md)

## Context

Hệ thống xây dựng trước đây thiếu xoay công trình, kéo chuột xây hàng loạt, thay thế tại chỗ (cửa đè tường, nâng cấp tường/sàn không rớt mái), sửa chữa/đóng gói, vùng bỏ mái (`NoRoof`), cầu/công sự/bẫy, tự động hóa cửa, thưởng `RoomRole` và lưu trữ phân quyền xây dựng (`build_permissions`).

## Decision

- **D2 — Dữ liệu `structures.json` & `StructureType`**:
  - Thêm thuộc tính tùy chọn: `interactionOffset` (`[dx, dy]`), `supportOverlayRadius` (`6` cho `RoofPillar`), `replaceGroup` & `canPlaceOverWall` (Wall <-> Wall, Wall -> Door, Floor <-> Floor), `minifiable`, `passability` (`Standable`/`SlowPassThrough`/`Impassable`), `coverFraction`, `trapDamage`, `isBridge`, `doorOpenTicks`.
  - Thêm `StructureType` `21..24`: `WoodBridge` (`21`), `WoodFence` (`22`), `Barricade` (`23`), `SpikeTrap` (`24`).
- **D4 — Tự động hóa, Phòng chức năng & Quái**:
  - `DoorState.HoldOpen = 2` bỏ qua tự đóng; `DoorAutomationService` tự mở/đóng cửa cho người chơi có quyền.
  - `RoomRoleClassifier` (zero-alloc) phân loại `Bedroom`, `Workshop`, `Kitchen`, `Storeroom` để cộng thưởng nghỉ ngơi/craft XP/hồi phục.
  - Overlap gồm cả quái; quái bị chặn có thể phá công trình người chơi (bỏ qua `ProtectedSettlement`) và kích hoạt `SpikeTrap`.

## Wire & Persistence

- **D1 — Wire (`Carbon.Contracts.Maps`, dải `0x1100–0x11FF`)**:
  - `MapStructurePlace` (`0x1104`) thêm `Rotation` (`byte`, `SerializeOrder(3)`).
  - Mới (C2S): `MapStructurePlaceBatch = 0x1107` (tối đa 32 blueprint), `MapStructureRepair = 0x1108`, `MapStructureUninstall = 0x1109`, `MapBuildPermissionUpdate = 0x110A`, `MapRoofToggle = 0x110B`.
- **D3 — Persistence (`ChunkDelta` v7 & DB)**:
  - `ChunkDelta` v7 (tương thích ngược v4–v6) thêm `IsReplacement` trên `ConstructionSite` và `NoRoofIndices` (`MapChunkDelta.NoRoofIndices`).
  - SQLite & Postgres thêm bảng `build_permissions (owner_id, guest_id)` qua `IBuildPermissionRepository`.

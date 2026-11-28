# ADR-046: Nâng cấp hệ thống xây dựng kiểu RimWorld (Phases 1–3)

- **Status**: Accepted
- **Supersedes / Extends**: [ADR-011](ADR-011-construction-sites-in-chunk-delta.md), [ADR-025](ADR-025-villages-from-real-structures-and-trader-npcs.md)

## Context

Hệ thống xây dựng hiện tại (`docs/building.md`) đã có vòng đời `Blueprint -> Frame -> Complete`, `BuildingService`, `ConstructionLedger`, tường autotiling và `RoofRenderer`. Sau khi đối chiếu với mô hình xây dựng của RimWorld, còn các khoảng trống về trải nghiệm, chiều sâu sinh tồn và tích hợp nhiều người chơi:

1. **Xoay công trình & kéo chuột xây hàng loạt**: [MapStructurePlace](../../contracts/Carbon.Contracts.Maps/C2S/MapStructurePlace.cs) thiếu trường `Rotation`; client chỉ đặt được từng ô đơn qua hotbar thay vì palette kiến trúc và kéo chuột vẽ tường/sàn.
2. **Thay thế tại chỗ & bảo trì**: Chưa thể đặt cửa đè lên tường hoặc nâng cấp tường gỗ sang đá mà không làm hở nhà/rớt mái; cửa đóng mở hoàn toàn thủ công; chưa có sửa chữa tại chỗ (`Repair`) và đóng gói di chuyển đồ (`Uninstall`).
3. **Chiều sâu thế giới & MMO**: Chưa khai thác `RoomRole` vào gameplay, chưa xây được cầu trên nước nông, chưa có hàng rào/công sự/bẫy và tương tác quái công thành, chưa có vùng bỏ mái (`NoRoof`), và quyền xây dựng chung (`BuildPermissionTable`) mới chỉ nằm trong RAM.

## Decision

### D1 — Hợp đồng mạng (`Carbon.Contracts.Maps`)
- `MapStructurePlace` (`0x1104`) bổ sung `Rotation` (`byte`, `SerializeOrder(3)`).
- Bổ sung các C2S opcode trong dải `0x1100–0x11FF`:
  - `MapStructurePlaceBatch = 0x1107`: đặt tối đa 32 blueprint cùng loại & hướng xoay trong một lượt kéo chuột.
  - `MapStructureRepair = 0x1108`: bắt đầu / tiếp tục công việc sửa chữa công trình.
  - `MapStructureUninstall = 0x1109`: tháo đóng gói công trình `Minifiable` trả về item kit gốc.
  - `MapBuildPermissionUpdate = 0x110A`: cấp hoặc thu hồi quyền xây dựng / mở cửa cho người chơi khác theo tên nhân vật.
  - `MapRoofToggle = 0x110B`: đánh dấu hoặc bỏ đánh dấu vùng `NoRoof` trên ô xây dựng.

### D2 — Mở rộng dữ liệu `structures.json` & `StructureType`
- Thêm các thuộc tính tùy chọn (tương thích ngược) trong `structures.json`:
  - `interactionOffset`: `[dx, dy]` ô đứng thao tác cho workstation.
  - `supportOverlayRadius`: bán kính hiển thị vòng đỡ mái (ví dụ `6` cho `RoofPillar`).
  - `replaceGroup` & `canPlaceOverWall`: quy tắc thay thế tại chỗ (Wall <-> Wall, Wall -> Door, Floor <-> Floor).
  - `minifiable`: cho phép tháo đóng gói thành kit.
  - `passability` (`Standable` / `SlowPassThrough` / `Impassable`), `coverFraction`, `trapDamage`, `isBridge`, `doorOpenTicks`.
- Thêm `StructureType` `21..24`: `WoodBridge` (`21`), `WoodFence` (`22`), `Barricade` (`23`), `SpikeTrap` (`24`).

### D3 — Trạng thái cửa, `ChunkDelta` v4, & Persist phân quyền
- `DoorState` thêm `HoldOpen = 2` (giữ mở cố định, bỏ qua tự đóng).
- `ChunkDelta` nâng định dạng nhị phân lên **v4** (vẫn đọc đầy đủ v1, v2, v3):
  - Ghi thêm cờ `IsReplacement` trên mỗi `ConstructionSite`.
  - Ghi thêm danh sách `NoRoofIndices` trong chunk.
- `MapChunkDelta` bổ sung cột `NoRoofIndices` (`ReadOnlyMemory<ushort>`).
- Thêm bảng `build_permissions (owner_id, guest_id)` ở cả SQLite và Postgres thông qua `IBuildPermissionRepository`.

### D4 — Tự động hóa, Phòng chức năng, & Tương tác Quái
- `DoorAutomationService`: mở cửa tự động khi người chơi có quyền lại gần và đóng lại sau trễ khi ô cửa trống (không áp dụng cho `HoldOpen`).
- `RoomRoleClassifier`: phân loại `Bedroom`, `Workshop`, `Kitchen`, `Storeroom` không cấp phát bộ nhớ trên server để cộng thưởng nghỉ ngơi / craft XP / hồi phục bữa ăn.
- Kiểm tra entity overlap gồm cả quái; quái bị chặn khi truy đuổi có thể phá công trình người chơi (luôn bỏ qua công trình faction làng `ProtectedSettlement`), và kích hoạt `SpikeTrap`.

## Consequences
- Người chơi có trải nghiệm xây dựng liền mạch chuẩn RimWorld (Architect Palette phím `B`, xoay `R`, kéo chuột vẽ tường/sàn, thay tường không mất mái, cửa tự động, phòng chức năng, cầu/bẫy và chia sẻ quyền xây dựng lâu dài).
- Tuân thủ ADR-039: client và server dùng chung layout packet v4; reader của `ChunkDelta` giữ tương thích ngược với dữ liệu v1–v3 đang lưu trong SQLite/Postgres.

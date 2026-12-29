# ADR-094: Thuyền

- **Date**: 2026-12-23
- **Status**: Accepted
- **Amended by**: [ADR-211](ADR-211-what-the-sea-took.md) (D3: breath comes back slowly on board above Deep and Abyss water)
- **Builds on**: [ADR-032](ADR-032-water-depth-tiers-swimming-diving-and-underwater-life.md)
- **Scope**: `engine/`, `server/`, `desktop/`, `resources/`

## Context

Bơi qua biển chậm (tốc độ 0,4–0,5), tốn thể lực và oxy, nên người chơi tránh biển. Chủ dự án chọn làm thuyền và giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Thuyền là món đồ cầm tay** (mã 403 thuyền gỗ, 404 thuyền buồm). Đang chọn thuyền trên thanh nhanh và đứng ở ô nước từ `Shallow` trở lên thì ở trên thuyền. Đổi sang món khác thì xuống nước ngay tại chỗ.
- **D2 — Tốc độ.** So với đi bộ: thuyền gỗ **1,2**, thuyền buồm **1,6**, ở mọi độ sâu. Không chạy nhanh hay nhảy được trên thuyền.
- **D3 — Trên thuyền** không tốn thể lực, không tốn oxy, không đánh hay dùng kỹ năng. Ăn uống được.
- **D4 — Hao mòn.** Trúng đòn làm thuyền mất 5 độ bền; mỗi phút di chuyển mất 1. Hỏng thì vỡ theo [ADR-035](ADR-035-items-break-at-zero-durability.md). Độ bền 120 và 300.
- **D5 — Dự đoán.** Tốc độ suy từ món đang cầm và độ sâu, là thứ cả client và server đều biết, nên dự đoán di chuyển không cần gói mới.
- **D6 — Người khác thấy thuyền** nhờ mã món cầm tay đã được đồng bộ (`EquippedWeaponId`). Không opcode, không migration, `WireProtocol.Version` giữ **1**.
- **D7 — Chế tạo.** Thuyền gỗ từ gỗ và dây thừng ở bàn chế tạo, thuyền buồm thêm vải và thỏi thép. Công thức 204–205.

## Alternatives considered

- **Thuyền là một thực thể trên mặt nước.** Bỏ: cần lưu, chủ sở hữu, chống trộm và dọn thuyền bỏ quên.
- **Chở nhiều người.** Hoãn: cần gắn người vào thực thể khác trong mô phỏng và dự đoán.

## Consequences

- Muốn câu cá giữa biển phải đổi sang cần câu, tức là xuống nước; đây là chủ ý.
- Các đảo và vùng biển sâu trở nên dễ tới, nên quái biển phải đủ nguy hiểm để giữ ý nghĩa.

# ADR-105: Thú cưỡi

- **Date**: 2026-12-23
- **Status**: Accepted
- **Builds on**: [ADR-029](ADR-029-server-authoritative-status-effects.md), [ADR-033](ADR-033-hardcore-stamina.md), [ADR-094](ADR-094-boats.md)
- **Scope**: `engine/`, `server/`, `desktop/`, `resources/`

## Context

Thế giới rộng nhưng trên bộ chỉ có chạy tốn thể lực và trụ dịch chuyển. Chủ dự án chọn làm và giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Thú cưỡi là món đồ cầm tay** như thuyền (ADR-094): mã 440 ngựa nâu, 441 sói xám, 442 nai rừng. Đang chọn trên thanh nhanh và đứng trên cạn thì đang cưỡi.
- **D2 — Tốc độ.** So với đi bộ: **1,85**, **2,0**, **2,15**; chạy nhanh hiện là 1,67. Địa hình làm chậm vẫn áp dụng.
- **D3 — Trên lưng.** Không tốn thể lực, không chạy nhanh, không đánh, không dùng kỹ năng, không thu hoạch. Nhảy, nhặt đồ và ăn được.
- **D4 — Trúng đòn thì ngã.** Trạng thái mới `unsaddled` (mã 21) trong **6 giây**: tốc độ về bình thường. Cưỡi không phải cách chạy thoát trận đánh.
- **D5 — Nơi không cưỡi được.** Trong nước, hang, hầm ngục, tháp, bang chiến, đấu tay đôi.
- **D6 — Dự đoán.** Tốc độ suy từ món cầm tay, địa hình và trạng thái đã đồng bộ, nên không cần gói mới. Người khác thấy nhờ `EquippedWeaponId`. Không opcode, không migration, `WireProtocol.Version` giữ **1**.
- **D7 — Có bằng cách nào.** Ngựa: mua ở thương nhân, **5.000** vàng. Sói: chế tạo từ da sói và thép (công thức 215). Nai: chế tạo từ nguyên liệu trùm rừng (công thức 216). Độ bền 300, 500, 800; mòn 1 mỗi phút cưỡi, sửa được.

## Alternatives considered

- **Thú cưỡi là thực thể đứng ngoài đời.** Bỏ: cùng lý do với thuyền trong ADR-094.
- **Đánh trên lưng thú.** Hoãn: phải cân bằng lại toàn bộ vũ khí tầm xa.

## Consequences

- Trụ dịch chuyển vẫn nhanh hơn trên đường dài.

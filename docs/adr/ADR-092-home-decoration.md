# ADR-092: Trang trí nhà và điểm ấm cúng

- **Date**: 2026-12-23
- **Status**: Accepted
- **Builds on**: [ADR-046](ADR-046-construction-upgrades.md), [ADR-072](ADR-072-storage-chests-and-house-furnishing.md)
- **Scope**: `contracts/Carbon.Contracts.Maps/`, `engine/`, `server/`, `desktop/`, `resources/`

## Context

Nhà hiện chỉ cần tường, giường và trạm chế tạo. Người chơi không có lý do làm nhà đẹp. Chủ dự án chọn làm trang trí nhà và giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Mười hai món mới** (`StructureKind` 36–47): thảm nhỏ, thảm lớn, ghế, ghế dài, tranh, cờ treo, chậu cây, bình hoa, lò sưởi, đèn chùm, giá treo vũ khí, bể cá. Xây, xoay, đóng gói và phân quyền như nội thất sẵn có.
- **D2 — Điểm ấm cúng.** Mỗi món có điểm từ 1 đến 5; bàn, kệ và đuốc sẵn có cũng được 1 điểm. Trong một phòng kín, món trùng loại thứ hai được nửa điểm, từ món thứ ba không được điểm.
- **D3 — Ba mức.** 8 điểm *ấm*, 16 điểm *ấm cúng*, 28 điểm *sang trọng*. Ngủ hoặc ngồi trong phòng hồi nhu cầu nghỉ nhanh hơn **5 / 10 / 15 %**, và tâm trạng **+2 / +4 / +6** khi đang ở trong phòng.
- **D4 — Không cộng sức mạnh.** Không tăng máu, sát thương, SM hay vàng.
- **D5 — Chỗ tiêu nguyên liệu.** Món nhiều điểm cần vải, ngọc trai, nguyên liệu bậc 3 trở lên. Không bán ở thương nhân.
- **D6 — Giao diện.** Khi bước vào phòng của mình, biểu tượng phòng sẵn có hiện thêm mức ấm cúng.
- **D7 — Lưu trữ và gói tin.** Dùng `ChunkDelta` và các gói xây dựng sẵn có. Điểm được tính từ phòng, không lưu. Không migration, `WireProtocol.Version` giữ **1**.

## Alternatives considered

- **Cộng chỉ số chiến đấu theo nhà.** Bỏ: ép mọi người trang trí để không yếu hơn.
- **Trưng vật phẩm thật trên giá.** Hoãn: cần lưu vật phẩm trong công trình, dễ sinh lỗi nhân đôi.

## Consequences

- Phòng phải tính lại điểm khi đặt hoặc dỡ món, không phải mỗi tick.

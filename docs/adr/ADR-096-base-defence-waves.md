# ADR-096: Thủ nhà theo đợt

- **Date**: 2026-12-23
- **Status**: Accepted
- **Builds on**: [ADR-046](ADR-046-construction-upgrades.md)
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`

## Context

Tường, rào và bẫy chông đã có, và quái phá được công trình khi bị chặn, nhưng hiếm khi nhà cần được bảo vệ. Chủ dự án chọn làm thủ nhà và giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Tự nguyện.** Người chơi xây **cột canh** (`StructureKind` 48) trong nhà mình rồi dùng **tù và chiến** (mã 405, công thức 206) cạnh nó để bắt đầu. Không ai bị tấn công khi không tự gọi.
- **D2 — Năm đợt.** Mỗi đợt 6 đến 14 quái, đợt cuối có một tinh anh. Đợt sau tới khi hết quái hoặc sau **90 giây**. Quái tới từ 20–30 ô và nhắm vào cột canh.
- **D3 — Kết quả.** Cột canh còn đứng sau đợt 5 thì thắng. Cột đổ, hoặc không còn người chơi có quyền nào trong 40 ô suốt 30 giây, thì thua.
- **D4 — Hư hại.** Trong trận, quái phá công trình như bình thường. Trận kết thúc thì mọi công trình bị phá **trong trận** được dựng lại với **50 %** độ bền, trừ bẫy và cột canh. Rương không bao giờ bị phá trong trận.
- **D5 — Cấp quái** theo cấp cao nhất của những người có quyền đang ở gần lúc bắt đầu. Quái trong trận không cho phần thưởng riêng.
- **D6 — Phần thưởng.** Thắng thì cột canh bung nguyên liệu xây dựng, vàng và cơ hội `rough_gem`, giá trị khoảng **20 phút** săn quái, chia theo quyền nhặt của người gọi. Bảng nằm trong `loot.json` chỉ ở server.
- **D7 — Giới hạn.** Mỗi khu đất một trận một lúc, cách nhau **2 giờ**; tối đa 8 trận cùng lúc trong một world. Tù và chỉ bị trừ khi trận bắt đầu.
- **D8 — Gói tin.** S2C `DefenceStatus` (`0x40A8`: đợt, quái còn lại, độ bền cột, thời gian, kết quả). Không migration: server khởi động lại giữa trận thì trận bị hủy, công trình dựng lại theo D4 và trả lại tù và. Phần cần cho việc này nằm trong `ChunkDelta`.
- **D9.** Vàng ghi sổ bằng `CurrencyReason.Defence = 26`. `WireProtocol.Version` giữ **1**.

## Alternatives considered

- **Đột kích ngẫu nhiên.** Bỏ: phá nhà người đang offline hoặc đang bận là lý do bỏ game.
- **Không hư hại gì.** Bỏ: tường và bẫy mất ý nghĩa.

## Consequences

- Cần ghi lại công trình bị phá trong trận và khôi phục đúng một lần, kể cả khi server sập.

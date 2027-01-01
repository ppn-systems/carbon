# ADR-121: Nhiệm vụ chương 6 đến 10

- **Date**: 2026-12-24
- **Status**: Accepted
- **Amended by**: [ADR-223](ADR-223-a-story-with-a-reason.md) (Proposed: D1, D2)
- **Amends**: [ADR-107](ADR-107-quest-chain.md) D1, D3, D5, D7, D8; [ADR-106](ADR-106-party-rifts.md) D6
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`

## Context

Chuỗi nhiệm vụ dừng ở trùm đầu tiên. Bản lưu chỉ ghi số nhiệm vụ đã xong, nên mod thay chuỗi làm mọi nhân vật nhảy sang nhiệm vụ khác.

## Decision

- **D1 — Mười chương, 55 nhiệm vụ.** Thêm 30 nhiệm vụ, mỗi chương sáu: 6 "Tinh thông" (cấp 15–30: ngọc khảm, phù phép, ruộng, thú nuôi), 7 "Tòa tháp" (25–45: tầng 5, 10, 15), 8 "Cùng nhau" (35–55: khe nứt tầng 1 và 5, trùm thế giới, thủ nhà), 9 "Miền xa" (50–65: trùm theo tên, đồ bậc 5), 10 "Bão" (65–80: đồ bậc 6, tầng tháp 30, cấp 80). Chuỗi vẫn thẳng. Nhiệm vụ cần nhóm có một nhiệm vụ làm một mình đứng ngay trước. `alchemist` chuyển xuống sau `bone_hunt`.
- **D2 — Sáu loại mục tiêu mới.** `TowerFloor = 12`, `RiftTier = 13`, `WorldBoss = 14`, `Socket = 15`, `Harvest = 16` (thu hoạch ở ô ruộng của mình), `Tame = 17`. `TowerFloor` và `RiftTier` đọc thành tích tốt nhất đã lưu, tính ngay như cảnh giới; các loại khác chỉ tính sau khi nhận. Khe nứt vẫn không cho tiến độ nhiệm vụ nào khác (ADR-106 D6), trừ `RiftTier`.
- **D3 — Bỏ qua.** `QuestAction.Skip = 4` bỏ qua nhiệm vụ hiện tại khi nó là `RiftTier` hoặc `WorldBoss` (cần người khác). Không trả thưởng gì. `WireProtocol.Version` không đổi.
- **D4 — Thưởng.** Vàng mỗi nhiệm vụ không quá 20 phút săn ở cấp của nó. Vàng và TN của 30 nhiệm vụ mới cộng lại bằng khoảng **15 giờ** săn (khoảng 10 phút vàng và 20 phút TN mỗi nhiệm vụ); đồ kèm chỉ là vật tiêu hao và nguyên liệu.
- **D5 — Lưu theo id.** Dòng nhân vật lưu thêm `quest_id`: id của nhiệm vụ hiện tại, rỗng khi hết chuỗi. Khi vào thế giới, vị trí trong chuỗi lấy theo id. Id không còn thì nhân vật bắt đầu lại nhiệm vụ đang đứng ở số đã xong: chưa nhận, tiến độ 0. Lược đồ tăng phiên bản (ADR-119 D3).

## Alternatives considered

- **Cho khe nứt một người.** Bỏ: đổi luật khe nứt chỉ để chuỗi nhiệm vụ qua được.
- **Phân nhánh quanh nhiệm vụ nhóm.** Hoãn (ADR-107): nút bỏ qua đủ dùng.
- **Lưu thành tích tháp và khe nứt trong dòng nhân vật.** Bỏ: hai bảng tiến độ đã có.

## Consequences

- Cơ sở dữ liệu tạo trước thay đổi này phải tạo mới.
- Nhân vật đã xong 25 nhiệm vụ thấy nhiệm vụ 26 đang chờ nhận.
- Sắp lại chuỗi giữ nhân vật ở đúng nhiệm vụ; nhiệm vụ chèn vào phía trước coi như đã xong, nhiệm vụ chuyển ra sau phải làm lại.

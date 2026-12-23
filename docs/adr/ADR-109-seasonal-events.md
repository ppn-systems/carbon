# ADR-109: Sự kiện theo mùa

- **Date**: 2026-12-23
- **Status**: Accepted
- **Builds on**: [ADR-089](ADR-089-wandering-trader.md), [ADR-092](ADR-092-home-decoration.md)
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`

## Context

Thế giới giống nhau quanh năm. Chủ dự án chọn làm và giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Năm sự kiện.** Tết Nguyên đán, Trung thu, Halloween, Giáng sinh, và Giỗ Tổ Hùng Vương. `resources/config/seasons.json` ghi ngày bắt đầu và kết thúc theo giờ Việt Nam cho 2026–2031, vì ngày âm lịch được ghi sẵn chứ không tính. Tết từ 7 ngày trước tới 10 ngày sau mùng Một; các sự kiện khác **14 ngày**.
- **D2 — Token.** Trong sự kiện, quái cùng cấp có **8 %** rơi thêm token của sự kiện (mã 460–464), tung bằng khóa bí mật. Token giữ lại được cho năm sau, không bán cho NPC.
- **D3 — Cửa hàng lễ hội.** NPC `festival_keeper` (mã **216**) chỉ đứng ở Skyhaven trong sự kiện, đổi token lấy đồ trang trí, món ăn lễ và pháo hoa (mã 465–489, công trình 50–57). Không món nào mạnh hơn đồ thường cùng loại. Mua hết hàng một sự kiện cần khoảng **10 giờ** chơi.
- **D4 — Không khí.** Skyhaven treo đồ trang trí của sự kiện, có một loài quái khoác áo lễ hội, và một dòng báo khi vào game.
- **D5 — Pháo hoa** là món dùng một lần, chỉ để ngắm, người xung quanh cùng thấy; giãn cách 3 giây mỗi người.
- **D6 — Bật tay.** Quản trị viên có lệnh bật hoặc tắt sự kiện để thử. Giờ lấy từ đồng hồ của server.
- **D7 — Gói tin.** S2C `SeasonStatus` (`0x1139`: sự kiện, giờ hết). C2S `SeasonExchange` (`0x4076`). Không migration, `WireProtocol.Version` giữ **1**.

## Alternatives considered

- **Tính âm lịch trong code.** Bỏ: năm năm một lần ghi thêm ngày rẻ hơn và không sai.
- **Token hết hạn.** Bỏ: phạt người lỡ sự kiện.

## Consequences

- Cuối 2031 phải thêm ngày mới; một test báo trước khi còn dưới 12 tháng.

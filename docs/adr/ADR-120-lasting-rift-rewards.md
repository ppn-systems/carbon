# ADR-120: Phần thưởng lâu dài của vết nứt

- **Date**: 2026-12-24
- **Status**: Accepted (chủ dự án giao cho phiên điều phối quyết)
- **Amends**: [ADR-106](ADR-106-party-rifts.md) D6, [ADR-110](ADR-110-mail.md) (thư của hệ thống)
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`

## Context

Vết nứt chỉ trả vàng, tương đương đi săn, nên không có lý do riêng để quay lại hay leo bậc.

## Decision

- **D1 — Nguyên liệu.** `rift_shard`, không có giá bán. Một lượt được trả (trong **5** lượt mỗi ngày của ADR-106 D6) cho thêm `1 + bậc / 5` mảnh (chia nguyên).
- **D2 — Lần đầu qua một bậc.** Bậc cao hơn `best_tier` đang lưu: thêm **3** mảnh, và **1** `enchant_scroll_ancient` ở bậc **5, 10, 15, 20**. Trả cả khi đã hết 5 lượt trong ngày hoặc ví đầy. Xét và nâng `best_tier` trong một bước, nên chỉ trả một lần.
- **D3 — Nơi nhận.** Vào túi. Túi không đủ chỗ cho tất cả, túi đang khóa (giao dịch, một thao tác đang lưu) hoặc nhân vật đang mất kết nối thì **tất cả** đi qua thư (ADR-110): thư hệ thống, không cước, không tính hạn mức gửi hay sức chứa hòm, hạn như thư thường. Thư không mang tên người gửi (client hiện "Người Gác Vết Nứt"); hết hạn mà chưa nhận thì "trả lại" đúng một lần cho chính người đó như mọi thư có đồ.
- **D4 — Thứ tự lưu.** Trong một đợt lưu, dòng `rift_progress` (đếm lượt trả, bậc cao nhất) được ghi **trước**, rồi mới tới túi và thư; thư chỉ gửi khi dòng đã ghi được. Máy chủ dừng giữa hai lần ghi thì mất phần thưởng đó, không trả hai lần. Ghi dòng lỗi thì được ghi lại ở mọi đợt lưu sau và bộ nhớ vẫn coi bậc đã phá; như vàng ở ADR-106, chỉ khi việc ghi dòng lỗi **và** máy chủ dừng trước lần ghi lại, trong khi túi đã lưu, lần thưởng đầu mới có thể lặp lại. Thư gửi lỗi được gửi lại ở đợt lưu sau, khi máy chủ còn chạy.
- **D5 — Công thức** (alchemy, ai cũng làm được): **12** mảnh → 1 `enchant_scroll_ancient`; **8** → 3 `rough_gem`; **15** → 1 `bronze_drum`; **40** → 1 ngọc bậc III (mỗi màu một công thức).
- **D6 — Cân bằng.** Giá trị mảnh của một lượt (cách đổi được giá bán cao nhất) không quá **60 %** vàng của lượt đó; bộ mô phỏng cân bằng kiểm.
- **D7 — Gói tin.** `RiftStatus` thêm số mảnh, số cuộn và cờ "đã gửi qua thư". `WireProtocol.Version` giữ **1**.
- **D8 — Thành tựu.** `RiftTier = 21` (bậc cao nhất: 5, 12, 20) và `WorldBossWins = 22` (lần hạ trùm thế giới được tính công: 1, 10, 50); bước cuối có danh hiệu.

Bổ sung (2026-12-25), cho lượt được trả ở D1–D2: ví đầy không làm mất vàng. Vàng chờ như của thành viên vắng mặt và được trả ngay khi ví có chỗ (mất nếu máy chủ khởi động lại); lượt vẫn tính, một trong 5 lượt trong ngày đã dùng, mảnh vẫn đến, người chơi được báo một lần.

## Alternatives considered

- **Ghi túi và `best_tier` trong một transaction.** Bỏ: mọi đường ghi nhân vật (lưu định kỳ, chuyển world, thư, đấu giá) sẽ phải mang theo dòng vết nứt; thứ tự ghi đã đủ để không trả hai lần.
- **Luôn gửi qua thư.** Bỏ: phải ra hòm thư sau mỗi lượt.

## Consequences

- `IMailStore` có thêm thao tác gửi thư hệ thống.
- ADR-110 cho phép vết nứt gửi thưởng qua thư; tính năng khác vẫn cần ADR riêng.

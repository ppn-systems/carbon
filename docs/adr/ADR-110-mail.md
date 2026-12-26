# ADR-110: Hòm thư

- **Date**: 2026-12-23
- **Status**: Accepted
- **Builds on**: [ADR-058](ADR-058-chat.md), [ADR-085](ADR-085-guild-vault-and-levels.md), [ADR-086](ADR-086-auction-house.md)
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`
- **Amended**: 2026-12-26, [ADR-175](ADR-175-what-a-server-keeps-and-how-it-ends.md) D6: an operation of the mail is deleted 7 days after it was made (D8).
- **Amended**: 2026-12-26, [ADR-182](ADR-182-goods-change-hands-in-one-way.md): D6 is kept by one way through the world for all three.

## Context

Không có cách nào gửi đồ hay lời nhắn cho người đang offline. Chủ dự án chọn làm và giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Hòm thư.** Đứng ở hòm thư (công trình `Mailbox = 58`, không tự dựng được) trong Skyhaven để gửi và nhận. Biểu tượng trên màn hình báo có thư mới ở bất cứ đâu.
- **D2 — Một lá thư.** Người nhận theo tên nhân vật, lời nhắn tối đa **200** ký tự qua bộ lọc và luật cấm chat, tối đa **4** ô đồ và vàng. Thư tới ngay.
- **D3 — Cước.** **20** vàng, thêm **30** cho mỗi ô đồ, thêm **2 %** số vàng gửi kèm; bị hủy khỏi kinh tế (`CurrencyReason.MailPostage = 30`). Vàng gửi kèm ghi sổ `CurrencyReason.Mail = 32` với nhân vật kia là đối ứng.
- **D4 — Giới hạn.** 20 thư gửi mỗi ngày, 50 thư trong hòm người nhận. Người chặn mình thì từ chối. Không gửi cho chính mình.
- **D5 — Hạn.** Thư có đồ mà **30 ngày** không nhận thì trả về người gửi; người gửi có thêm 30 ngày, sau đó mất. Thư không đồ xóa sau 30 ngày. Nhận hết đồ thì mới xóa được thư.
- **D6 — An toàn.** Gửi, nhận và trả là một giao dịch database có mã thao tác, dùng `SqlCommitStore` như kho bang và nhà đấu giá: không nhân đôi, không mất đồ khi lỗi hay tắt server.
- **D7 — Gói tin.** C2S `MailQuery` (`0x4094`), `MailSend` (`0x4095`), `MailCommand` (`0x4096`: nhận, xóa, đọc). S2C `MailPage` (`0x4098`) và `MailNotice` (`0x4099`). `WireProtocol.Version` giữ **1**.
- **D8 — Lưu trữ (migration `0045_mail`).** Thư, đồ đính kèm nguyên trạng (cường hóa, phù phép, ngọc, độ bền), vàng, hạn.

## Alternatives considered

- **Thu tiền khi nhận.** Bỏ: nhà đấu giá đã làm việc bán hàng.
- **Mở thư ở bất cứ đâu.** Bỏ: thành túi đồ di động miễn phí.

## Consequences

- Tính năng khác có thể gửi thưởng qua thư sau này, nhưng ADR này chưa cho phép.

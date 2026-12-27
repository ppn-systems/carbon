# ADR-086: Nhà đấu giá mua ngay, bán được khi offline

- **Date**: 2026-12-23
- **Status**: Accepted
- **Builds on**: [ADR-012](ADR-012-server-authoritative-wallet-persistence-and-sync.md), [ADR-059](ADR-059-p2p-trade.md), [ADR-085](ADR-085-guild-vault-and-levels.md) D5
- **Scope**: `contracts/Carbon.Contracts.Items/`, `engine/Carbon.Economy/`, `server/`, `desktop/`, `resources/config/`, `resources/localization/`
- **Amended**: 2026-12-26, [ADR-175](ADR-175-what-a-server-keeps-and-how-it-ends.md) D6: closed listings and collected claims are deleted after 7 days.
- **Amended**: 2026-12-26, [ADR-182](ADR-182-goods-change-hands-in-one-way.md): D7 is kept by one way through the world for all three.

## Context

Người chơi chỉ trao đổi được khi đứng cạnh nhau (ADR-059). Chủ dự án muốn bán đồ cả khi offline. Game chưa có hộp thư, nên tiền và đồ trả về cần một nơi chờ nhận.

## Decision

- **D1 — Chỉ mua ngay.** Người bán đặt giá cho cả chồng; người mua trả đúng giá đó. Không đấu giá tăng dần trong bản này.
- **D2 — Nơi giao dịch.** NPC mới `auctioneer` (id `211`, `NpcCapabilities.Auction`) ở Skyhaven. Đăng bán, mua và nhận đều phải đứng cạnh NPC.
- **D3 — Giới hạn.** Mỗi nhân vật tối đa **10** món đang bán, mỗi món **48 giờ**. Giá từ 1 đến 100.000.000 vàng.
- **D4 — Phí là chỗ tiêu vàng.** Phí đăng **2 %** giá, tối thiểu 1 vàng, không hoàn. Thuế **5 %** khi bán được. Hai mức nằm trong `economy.json`. Ghi sổ bằng `CurrencyReason.AuctionFee = 21`, tiền hàng bằng `AuctionSale = 22`.
- **D5 — Ký gửi.** Đăng bán chuyển món đồ từ túi vào sàn. Món đồ giữ nguyên cấp rèn, độ bền và phù phép. Đồ ăn có thể ôi không đăng được.
- **D6 — Ô chờ nhận.** Tiền bán được, đồ hết hạn và đồ hủy bán nằm trong ô chờ nhận của nhân vật, không hết hạn. Người chơi nhận tại NPC. Không có hộp thư.
- **D7 — Không nhân đôi, không mất.** Mỗi món có trạng thái `Active → Sold | Expired | Cancelled` và chỉ đổi một lần. Đăng, mua, hủy và nhận đều ghi món hàng, ô chờ và túi hoặc ví của nhân vật liên quan trong **một transaction database**. Hai người mua cùng lúc: đúng một người được.
- **D8 — Tra cứu.** Tìm theo tên, loại, bậc; sắp theo giá hoặc giờ hết hạn; 20 dòng mỗi trang. Tra cứu chạy ngoài khóa world trên bản đọc riêng. Tên người bán hiện công khai.
- **D9 — Chống lạm dụng.** Không mua được hàng của chính tài khoản mình. Mọi giao dịch thành công ghi một dòng nhật ký như ADR-059 D8.
- **D10 — Gói tin (`0x4060–0x406F`).** C2S `AuctionQuery` (`0x4060`), `AuctionCreate` (`0x4061`), `AuctionCommand` (`0x4062`: Buy, Cancel, Claim). S2C `AuctionPage` (`0x4068`), `AuctionOwnStatus` (`0x4069`: hàng của mình và ô chờ nhận), `AuctionResult` (`0x406A`). `WireProtocol.Version` giữ **1**.
- **D11 — Lưu trữ (migration `0035_auction_house`, SQLite và PostgreSQL).** Bảng `auction_listings` và `auction_claims`.

## Alternatives considered

- **Đấu giá tăng dần.** Hoãn: cần giữ tiền của nhiều người đặt và hoàn tiền khi bị vượt giá. Có thể thêm sau trên cùng bảng.
- **Trả tiền thẳng vào ví người bán offline.** Bỏ: phải sửa hàng nhân vật không ở trong world và dễ đụng lúc họ đăng nhập.
- **Mở được từ mọi nơi.** Bỏ: giảm lý do quay về Skyhaven và bỏ qua thương nhân làng.

## Consequences

- Giá đồ do người chơi định, nên đồ hiếm lưu thông nhanh hơn mô phỏng cân bằng giả định. `tools/balance-sim` không mô phỏng chợ.
- Triển khai sau prompt 34 (chỗ tiêu vàng đầu game) và sau ADR-085, để dùng lại cách ghi một transaction.

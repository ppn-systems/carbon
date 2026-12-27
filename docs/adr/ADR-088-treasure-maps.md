# ADR-088: Bản đồ kho báu

- **Date**: 2026-12-23
- **Status**: Accepted
- **Scope**: `contracts/Carbon.Contracts.Items/`, `engine/Carbon.Items/`, `engine/Carbon.Economy/`, `server/`, `desktop/`, `resources/config/`, `resources/localization/`

## Context

Thế giới rất rộng nhưng sau khi có đủ mỏ và làng quen, người chơi ít lý do đi xa. Câu cá ([ADR-083](ADR-083-fishing.md)) cần một món hiếm đáng chờ. Chủ dự án muốn có bản đồ dẫn tới kho báu có quái canh.

## Decision

- **D1 — Vòng chơi.** Dùng bản đồ thì nó biến mất và mở một cuộc săn. Bản đồ thế giới hiện vòng tròn bán kính **24 ô** có kho báu bên trong. Người chơi tới nơi, đào tại chỗ đứng trong **3 giây**; server trả lời *xa*, *gần* hoặc *rất gần*. Đào cách kho báu tối đa **1,5 ô** thì trúng.
- **D2 — Quái canh.** Khi trúng, **2–4** quái hợp cấp khu vực xuất hiện. Hạ hết thì kho báu bung ra đất với quyền nhặt của người đào ([ADR-019](ADR-019-ground-currency-pickups-and-kill-loot-protection.md)). Quái canh không cho vàng, đồ hay kinh nghiệm riêng, để không cày được bằng cách đào lại.
- **D3 — Thất bại không mất cuộc săn.** Chết hoặc đi xa quá 5 phút thì quái canh biến mất; đào lại sẽ gọi quái mới.
- **D4 — Một cuộc săn mỗi nhân vật.** Đang săn thì không dùng được bản đồ khác. Bỏ cuộc được bất cứ lúc nào và mất cuộc săn đó.
- **D5 — Vị trí.** Server chọn bằng khóa bí mật ([ADR-026](ADR-026-server-secret-gameplay-entropy.md)), domain `GameplayDomain.Treasure`, trên đất khô đi tới được ở Overworld, cách người chơi **300–1200 ô**, ngoài làng và ngoài công trình của người chơi. Client chỉ nhận tâm vòng tròn đã làm lệch, không bao giờ nhận vị trí thật.
- **D6 — Vật phẩm (mã 385–387).** Bản đồ cũ, bản đồ bạc và bản đồ cổ, cho các bậc 1–2, 3–4 và 5–6. Nguồn: quái tinh anh, boss, rương hầm mộ và câu cá. Giao dịch được giữa người chơi.
- **D7 — Phần thưởng.** `resources/config/treasure.json` nằm trong `Program.ServerOnlyDocuments`: vàng, nguyên liệu, cuộn phù phép và đôi khi bản đồ bậc kế tiếp. Giá trị trung bình của một kho báu bằng khoảng **30 phút** săn quái cùng bậc; tỉ lệ rơi nhắm tới một bản đồ mỗi **2 giờ** chơi. Có test kiểm cả hai.
- **D8 — Gói tin (`0x4070–0x4077`).** C2S `TreasureDig` (`0x4070`: đào hoặc bỏ cuộc). S2C `TreasureStatus` (`0x4074`: vòng tròn, kết quả đào, trạng thái). Dùng bản đồ đi qua lệnh dùng vật phẩm sẵn có. `WireProtocol.Version` giữ **1**.
- **D9 — Lưu trữ.** Migration `0036_treasure_hunt`: một dòng mỗi nhân vật (bậc, world, ô kho báu, tâm vòng tròn). Quái canh không lưu. Vàng dùng `CurrencyReason.Treasure = 23`. Ngày 2026-12-27: nhân vật rời world khi cuộc săn chưa lưu được thì không world nào lưu túi của họ cho tới khi cuộc săn đã lưu (sổ nợ lưu của ADR-103 D9).

## Alternatives considered

- **Gắn vị trí vào từng bản đồ.** Bỏ: vật phẩm không có chỗ lưu dữ liệu riêng, và bản đồ cùng loại sẽ không xếp chồng được.
- **Thêm xẻng.** Bỏ: thêm một công cụ chỉ cho một việc, chiếm ô túi.
- **Gửi vị trí thật rồi để client ẩn.** Bỏ: client sửa đổi sẽ đi thẳng tới kho báu.

## Consequences

- Người chơi có lý do đi xa, và câu cá có phần thưởng hiếm.
- Khu vực gần rìa vòng tròn có thể nằm trên nước hoặc núi; kho báu luôn ở ô đi tới được.
- Kho báu là nguồn vàng mới, tính trong trần của D7.

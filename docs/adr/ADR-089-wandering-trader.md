# ADR-089: Thương nhân lang thang

- **Date**: 2026-12-23
- **Status**: Proposed
- **Scope**: `engine/Carbon.Economy/`, `contracts/Carbon.Contracts.Social/`, `server/`, `desktop/`, `resources/config/`, `resources/localization/`

## Context

Làng nào cũng có những thương nhân cố định với hàng đổi theo giờ ([ADR-025](ADR-025-villages-from-real-structures-and-trader-npcs.md)). Khi đã quen, người chơi ít có bất ngờ, và giữa game cần thêm chỗ tiêu vàng. Chủ dự án muốn có thương nhân ghé làng bất chợt, bán đồ hiếm trong thời gian ngắn.

## Decision

- **D1 — Chuyến ghé.** Mỗi làng, mỗi khoảng **2 giờ** thực có **15 %** khả năng được ghé. Thương nhân đứng cạnh giếng làng **30 phút** rồi rời đi. Skyhaven không được ghé.
- **D2 — Lịch bí mật.** Lịch tính từ khóa bí mật của server ([ADR-026](ADR-026-server-secret-gameplay-entropy.md)), tên làng và đồng hồ thực, nên giữ nguyên sau khi server khởi động lại. Client không tính trước được.
- **D3 — Báo tin.** Người chơi trong bán kính **400 ô** quanh làng nhận thông báo khi thương nhân tới và khi còn 5 phút. Ai vào vùng này giữa chuyến ghé được báo một lần. Bản đồ nhỏ hiện biểu tượng riêng.
- **D4 — Hàng hóa.** Hồ sơ `wanderer` trong `traders.json`: 5 ô hàng, mỗi ô **1–3** món, giá gấp **2–3 lần** giá gốc, chỉ nhận vàng. Bán cuộn phù phép nhỏ, cuộn tẩy, thỏi và nguyên liệu hiếm, cây giống và bản đồ kho báu cũ ([ADR-088](ADR-088-treasure-maps.md)). Không bán vũ khí, giáp hay thứ chỉ có từ boss.
- **D5 — Chỉ bán, không mua.** Người chơi không bán đồ cho thương nhân này, để không thành nguồn vàng. Hồ sơ thương nhân dùng vàng được phép đặt tỉ lệ mua lại bằng 0.
- **D6 — Kho chung.** Mọi người chơi mua từ cùng một kho như thương nhân thường; số đã bán lưu trong `trader_stock`. Hết hàng thì hết tới chuyến sau.
- **D7 — Rời đi an toàn.** Hết giờ thì cửa sổ mua bán đang mở đóng lại, và lệnh mua tới sau bị từ chối mà không mất vàng.
- **D8 — NPC và gói tin.** NPC mã **212**. Dùng lại gói mua bán sẵn có; thêm giá trị vào `SystemNoticeKind`. Không opcode mới, không migration. `WireProtocol.Version` giữ **1**.

## Alternatives considered

- **Thông báo toàn server.** Bỏ: phần lớn người chơi ở quá xa để tới kịp, nên chỉ gây ồn.
- **Hàng riêng cho từng người.** Bỏ: mất cảm giác tranh thủ và cần lưu trữ mới.
- **Nhận kim cương.** Bỏ: mục tiêu là thêm chỗ tiêu vàng.

## Consequences

- Người tới trước có thể mua hết; số lượng ít mỗi ô là chủ ý.
- Làng phải thêm và bớt NPC khi đang được tải; hiện mỗi làng chỉ tạo NPC một lần.

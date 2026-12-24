# ADR-124: Che chở sau khi đứng dậy, và thoát game không còn là lối thoát

- **Date**: 2026-12-24
- **Status**: Accepted
- **Amends**: [ADR-031](ADR-031-player-death-state-respawn-and-gold-drop.md) D2, D6; [ADR-097](ADR-097-guild-war.md) D5
- **Scope**: `server/`, `engine/Carbon.Combat`, `engine/Carbon.AI`, `engine/Carbon.Simulation`, `resources/`, `desktop/`

## Context

Người vừa trả kim cương để sống lại tại chỗ có thể chết ngay lập tức, và thoát game lưu lại một nhân vật sắp chết như chưa có gì. Người điều phối được chủ dự án giao quyền đã quyết định phần dưới.

## Decision

- **D1 — Che chở bằng một mốc tick.** `PlayerState.ProtectedUntilTick` và một phép kiểm `IsProtected`, không phải chế độ god thứ hai. Sống lại tại chỗ (trả kim cương): **5 giây**. Đứng dậy trong bang chiến, kể cả lúc mở trận: **4 giây**. Hồi sinh miễn phí về thánh địa không cần.
- **D2 — Chặn gì.** Đòn và đạn của quái, đạn và đòn của người chơi trong bang chiến, hiệu ứng kèm theo đòn, bẫy trong hang và sét. Chết đuối và những gì tự gây ra vẫn tính.
- **D3 — Hết sớm** khi người đó đánh, dùng kỹ năng, ném, hoặc đứng vào một cờ chưa thuộc phe mình để chiếm.
- **D4 — Quái không nhắm** người đang được che chở (component `UntargetableComponent` trong engine). Người chơi thấy trạng thái buff `protected` trong `status_effects.json`, biểu tượng vector.
- **D5 — Nán lại khi còn giao chiến.** Nếu `IsInCombat` (cửa sổ 6 giây sẵn có) đúng lúc kết nối đóng hoặc lúc đăng xuất, nhân vật ở lại thế giới **10 giây**, không nhận lệnh, vẫn bị đánh, rồi rời đi theo đường cũ. Chết trong lúc đó theo luật chết thường (rơi vàng), và rời đi ngay với 0 HP trong bản lưu; lần vào sau hồi sinh ở thánh địa (ADR-031 D6).
- **D6 — Vào lại.** Chọn lại đúng nhân vật trong lúc nán lại thì nhận lại chính entity và trạng thái đó, không tạo bản thứ hai, không đọc lại kho lưu. Chọn nhân vật khác của cùng tài khoản bị từ chối (`Conflict`) đến khi hết nán lại.
- **D7 — Trao đổi bị hủy ngay;** không ai mời trao đổi, mời đấu hay đưa vào bang chiến một người đang nán lại.
- **D8 — Rời đi ngay như trước:** đấu tay đôi, bang chiến, tower, rift, creative, god mode, đã chết, `/kick`, `/ban`, chuyển thế giới và tắt server. Lúc tắt server mọi người đang nán lại rời đi trước lần lưu cuối.

## Alternatives considered

- **Bật god mode trong vài giây.** Bỏ: god mode hồi đầy máu mỗi tick và che cả những gì phải tính (chết đuối).
- **Nhân vật khác kết thúc việc nán lại.** Bỏ: chỉ cần đổi nhân vật là thoát được trận đánh.
- **Cộng thời gian che chở vào `economy.json`.** Bỏ: hai số này là luật trận đánh, nằm cạnh luật bang chiến trong `Carbon.Combat`.

## Consequences

- Không đổi giao thức hay lược đồ lưu trữ. Máy chủ đang chạy chỉ cần `status_effects.json` mới.
- Mất kết nối ngoài ý muốn giữa trận cũng nán lại; vào lại trong 10 giây thì tiếp tục đúng chỗ.
